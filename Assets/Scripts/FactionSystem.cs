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

        var cityFactions = new List<Faction>();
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
            cityFactions.Add(faction);
        }

        // 每个势力之间可能发生战斗：随机使部分城市势力之间敌对
        foreach (Faction a in cityFactions)
        {
            foreach (Faction b in cityFactions)
            {
                if (a == b) continue;
                if (random.NextDouble() < 0.12)
                {
                    a.SetRelation(b.id, FactionRelation.Enemy);
                    b.SetRelation(a.id, FactionRelation.Enemy);
                }
            }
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
