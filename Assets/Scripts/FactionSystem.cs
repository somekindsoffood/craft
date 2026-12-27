using System;
using System.Collections.Generic;
using UnityEngine;

public enum FactionRelation
{
    Neutral,
    Ally,
    Enemy
}

[Serializable]
public sealed class Faction
{
    public string id;
    public string displayName;
    public Color color;
    public bool isPlayer;
    public bool isEvil;
    public long treasury;
    public bool isCityFaction, defeated;
    public NpcStyle style;
    public int upkeepRemainder;
    [System.Runtime.Serialization.OptionalField] internal int mobilizeDay;
    public int PlayerReputation { get; private set; }
    public Standing PlayerStanding => !ActiveCity ? Standing.Stranger :
        PlayerReputation >= 500 ? Standing.Respected : PlayerReputation >= 200 ? Standing.Trusted :
        PlayerReputation >= 50 ? Standing.Friendly : Standing.Stranger;
    public string StandingLabel => PlayerStanding switch
    {
        Standing.Respected => "尊敬", Standing.Trusted => "信赖",
        Standing.Friendly => "友善", _ => "陌生"
    };
    public int StandingTarget => PlayerStanding switch
    {
        Standing.Stranger => 50, Standing.Friendly => 200, Standing.Trusted => 500, _ => 1000
    };
    public string StandingText => $"{StandingLabel} · 声望 {PlayerReputation}/{StandingTarget}";
    public int GainReputation(int amount)
    {
        if (!ActiveCity) return 0;
        int gain = Mathf.Clamp(amount, 0, 1000 - PlayerReputation);
        PlayerReputation += gain;
        return gain;
    }

    internal int LoseReputation(int amount)
    {
        int lost = Mathf.Clamp(amount,0,PlayerReputation);
        PlayerReputation -= lost;
        return lost;
    }

    public bool ActiveCity => isCityFaction && !defeated;
    public string StyleLabel => NpcPolicy.Label(style);
    internal void ResetRelations() => relations.Clear();
    private readonly Dictionary<string, FactionRelation> relations = new();

    public Faction(string factionId, string name, Color factionColor, bool player = false, bool evil = false)
    {
        id = factionId;
        displayName = name;
        color = factionColor;
        isPlayer = player;
        isEvil = evil;
    }

    public void SetRelation(string otherFactionId, FactionRelation relation)
    {
        if (string.IsNullOrWhiteSpace(otherFactionId) || otherFactionId == id) return;
        relations[otherFactionId] = relation;
    }

    public FactionRelation GetRelation(string otherFactionId)
    {
        if (otherFactionId == id) return FactionRelation.Ally;
        return relations.TryGetValue(otherFactionId, out FactionRelation relation)
            ? relation
            : FactionRelation.Neutral;
    }

    public bool IsEnemy(string otherFactionId)
    {
        return GetRelation(otherFactionId) == FactionRelation.Enemy;
    }

    public void AddTreasury(int amount)
    {
        if (amount > 0) treasury += amount;
    }
}

/// <summary>
/// 地图上的一个战队：隶属于某个势力，占据某个地块，携带若干战斗编队。
/// </summary>
[Serializable]
public sealed class MapWarband
{
    public string id;
    public Faction faction;
    public Vector2Int tile;
    public string displayName;
    [SerializeField] private List<GameUnit> members = new();
    [SerializeField] private List<GameCharacter> characters = new();
    public IReadOnlyList<GameUnit> Members => members;
    public IReadOnlyList<GameCharacter> Characters => characters;
    public bool isCamp;
    [NonSerialized] public CampInstance camp;
    [NonSerialized] public AdventureSite huntOrigin;

    // 巡逻小队：由城市驻军派出，在城周随机游荡
    public bool isPatrolSquad;
    public bool isFieldArmy;
    public bool Mobile => isPatrolSquad || isFieldArmy;
    [NonSerialized] public WorldLocation objective;
    [NonSerialized] public MapWarband pursuit;
    public int idleUntilDay;
    public bool isGarrison;
    public WorldLocation homeLocation;
    public List<Vector2Int> patrolPath = new();
    public Vector2Int patrolFromTile;
    public Vector2Int patrolToTile;
    public float patrolStepStart;
    public bool patrolStepActive;
    public float patrolIdleUntil;

    // 移动：所有战队统一使用平滑插值移动，仅每格耗时（速度）不同
    public Vector2 displayPosition;
    public float moveSecondsPerTile = 3f;

    public bool IsPlayer => faction != null && faction.isPlayer;
    public int FormationCount => members.Count;
    public int HeroCount
    {
        get
        {
            int count = 0;
            foreach (GameCharacter member in characters)
                if (member.Role == CharacterRole.Hero) count++;
            return count;
        }
    }
    public int CraftsmanCount => characters.Count - HeroCount;
    public int CombatCount => FormationCount + HeroCount;
    public int FreeCombatSlots => Mathf.Max(0, WarbandLimits.Combat - CombatCount);

    public bool CanFight
    {
        get
        {
            foreach (GameUnit unit in members)
                if (unit.formationCount > 0 && unit.IsAlive && !unit.IsInjured) return true;
            foreach (GameCharacter character in characters)
                if (character.CanFight) return true;
            return false;
        }
    }

    public bool TryAddUnit(GameUnit unit)
    {
        if (unit == null || FreeCombatSlots == 0 || members.Contains(unit)) return false;
        members.Add(unit);
        return true;
    }

    public bool TryAddCharacter(GameCharacter character)
    {
        if (character == null || characters.Contains(character)) return false;
        if (character.Role == CharacterRole.Hero)
        {
            if (HeroCount >= WarbandLimits.Heroes || FreeCombatSlots == 0) return false;
        }
        else if (CraftsmanCount >= WarbandLimits.Craftsmen) return false;

        characters.Add(character);
        return true;
    }

    // 原位换编，保持队伍容量和编队顺序，军营存档也引用新的守军。
    internal void ReplaceUnitAt(int index, GameUnit replacement)
    {
        members[index] = replacement;
        if (homeLocation?.building is CityBuilding post) post.garrison = replacement;
    }

    internal void RemoveUnitAt(int index) => members.RemoveAt(index);
    internal void RemoveCharacterAt(int index) => characters.RemoveAt(index);
    internal void SortUnitsByRank() => members.Sort((left, right) =>
        (left?.rank ?? 0).CompareTo(right?.rank ?? 0));

    public int TotalUnits
    {
        get
        {
            int total = 0;
            foreach (GameUnit unit in members)
            {
                if (unit != null) total += Mathf.Max(1, unit.formationCount);
            }

            return total;
        }
    }

    public MapWarband(string warbandId, Faction warbandFaction, Vector2Int warbandTile, string name)
    {
        id = string.IsNullOrWhiteSpace(warbandId) ? Guid.NewGuid().ToString("N") : warbandId;
        faction = warbandFaction;
        tile = warbandTile;
        displayName = string.IsNullOrWhiteSpace(name) ? "未命名战队" : name;
    }
}

public static class FactionRegistry
{
    private static readonly List<Faction> factions = new();

    // 图集按行排列。前三面专属旗分别属于玩家、暗影教团、野怪。
    // 颜色按旗布采样，城市优先挑接近原势力色的空闲旗。存档保留了势力的创建顺序及原色。
    private static readonly int[] cloth =
    {
        0x0C4748, 0x231615, 0x6C2107, 0x7A2211, 0x335118, 0x35426F,
        0x5E1E1B, 0x044129, 0x232E40, 0x582558, 0x7C5510, 0x0E4852,
        0x771219, 0x3B3B0C, 0x022A6A, 0x613630, 0xDEC297, 0x974E13,
        0x455233, 0x373534, 0x812625, 0x204727, 0x343265, 0xCC9016,
        0x1D365B, 0x46213A, 0x204E28, 0xA46A48, 0xC98404, 0x362D1F,
        0x7D3B3F, 0x113615, 0x075C68, 0x431D4B, 0x4480A9, 0x58311A,
        0x9E3702, 0x2D481B, 0x0B2D66, 0x211E1D, 0x772919, 0x4D255B,
        0x143262, 0x173C1A, 0x933816, 0x5B3A70, 0x2F300B, 0x221F4C,
        0x601111, 0x5A6940, 0x6B404B, 0x2C4482, 0x484541, 0x81330E,
        0x9A7CA4, 0x1A4E4F, 0xC24506, 0x2B2D3B, 0xBF947D, 0x41511D,
        0xD29A18, 0x9A3E45, 0x37405A, 0x2A451F, 0x6F4453, 0x3D1E5B,
        0x89320D, 0x4F4E4F, 0x445D4B, 0x762D1C, 0x33767F, 0x3E3834
    };
    private static readonly Dictionary<string, int> cityFlags = new();

    private static void AssignCityFlag(Faction faction)
    {
        Color.RGBToHSV(faction.color, out float hue, out float saturation, out _);
        int choice = 3;
        float best = float.MaxValue;
        for (int i = 3; i < cloth.Length; i++)
        {
            if (cityFlags.ContainsValue(i)) continue;
            int rgb = cloth[i];
            Color flag = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            Color.RGBToHSV(flag, out float h, out float s, out _);
            float dh = Mathf.Abs(hue - h);
            float difference = Mathf.Min(dh, 1f - dh) * saturation + .23f * Mathf.Abs(saturation - s);
            if (difference >= best) continue;
            best = difference;
            choice = i;
        }
        cityFlags[faction.id] = choice;
    }

    internal static int BannerIndex(Faction faction)
    {
        if (faction.id == PlayerFactionId) return 0;
        if (faction.id == EvilFactionId) return 1;
        if (faction.id == WildFactionId) return 2;
        if (cityFlags.TryGetValue(faction.id, out int index)) return index;
        // 行会悬赏偶尔借用城市的旗号，不能因此占用另一面城市旗帜。
        foreach (var city in factions)
            if (city.isCityFaction && city.displayName == faction.displayName && city.color == faction.color &&
                cityFlags.TryGetValue(city.id, out index)) return index;
        return 2;
    }

    public const string PlayerFactionId = "faction_player";
    public const string EvilFactionId = "faction_evil";
    public const string WildFactionId = "faction_wild";

    public static IReadOnlyList<Faction> Factions => factions;

    public static Faction Player { get; private set; }
    public static Faction Evil { get; private set; }
    public static Faction Wild { get; private set; }

    static FactionRegistry()
    {
        // 玩家是独立势力
        Player = new Faction(PlayerFactionId, "开拓者", new Color(0.47f, 0.73f, 0.65f), player: true);
        // 与所有势力敌对的邪恶势力
        Evil = new Faction(EvilFactionId, "暗影教团", new Color(0.78f, 0.22f, 0.22f), evil: true);
        Wild = new Faction(WildFactionId, "野怪", new Color(0.66f, 0.31f, 0.18f), evil: true);
        factions.Add(Player);
        factions.Add(Evil);
        factions.Add(Wild);
    }

    internal static void RestoreFactions(List<Faction> saved)
    {
        factions.Clear();
        factions.AddRange(saved);
        cityFlags.Clear();
        foreach (var faction in factions)
            if (faction.isCityFaction) AssignCityFlag(faction);
        Player = Find(PlayerFactionId);
        Evil = Find(EvilFactionId);
        Wild = Find(WildFactionId);
    }

    public static Faction Find(string factionId)
    {
        foreach (Faction faction in factions)
        {
            if (faction.id == factionId) return faction;
        }

        return null;
    }

    public static Faction CreateCityFaction(string cityName, Color color)
    {
        var faction = new Faction($"faction_city_{factions.Count}",
            string.IsNullOrWhiteSpace(cityName) ? $"城市势力 {factions.Count}" : $"{cityName}领",
            color);
        faction.isCityFaction = true;
        AssignCityFlag(faction);
        factions.Add(faction);
        return faction;
    }

    /// <summary>
    /// 为每个城市创建一个独立势力：
    /// 1. 每个城市、区域和城市势力一一对应；
    /// 2. 邪恶势力与所有势力敌对，玩家与城市势力默认中立。
    /// </summary>
    public static void SetupWorldFactions(GeneratedWorld world, System.Random random)
    {
        if (world == null || world.locations == null) return;

        IReadOnlyList<WorldLocation> locations = world.locations;

        factions.RemoveAll(f => f.isCityFaction);
        cityFlags.Clear();
        foreach (var f in factions) f.ResetRelations();
        foreach (WorldLocation location in locations)
        {
            if (location == null || location.type != WorldLocationType.City) continue;
            Faction faction = CreateCityFaction(location.name, new Color(
                (float)(0.3 + random.NextDouble() * 0.7),
                (float)(0.3 + random.NextDouble() * 0.7),
                (float)(0.3 + random.NextDouble() * 0.7)));
            // 初始国库：按繁荣度给予启动资金，保证开局即可招募士兵
            faction.treasury = 300 + location.prosperity * 3;
            location.ownerFactionId = faction.id;
            faction.style = (NpcStyle)((location.tile.x * 31 + location.tile.y * 17 + factions.Count) % 6);
        }

        // 邪恶势力与所有势力（含玩家）敌对
        foreach (Faction faction in factions)
        {
            if (faction == Evil || faction == Wild) continue;
            Evil.SetRelation(faction.id, FactionRelation.Enemy);
            faction.SetRelation(EvilFactionId, FactionRelation.Enemy);
        }

        // Camp 属于野怪阵营，与所有城市势力和玩家敌对，但不与暗影教团互相卷入战斗。
        foreach (Faction faction in factions)
        {
            if (faction == Wild || faction == Evil) continue;
            Wild.SetRelation(faction.id, FactionRelation.Enemy);
            faction.SetRelation(WildFactionId, FactionRelation.Enemy);
        }
    }
}
