using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using UnityEngine;

public enum TeamTechnology { Teams, Combat, Heroes, Craftsmen }

// 兵牌保留原始成员引用，同兵种的不同编队可以单独调动。
public readonly struct TeamMember : IEquatable<TeamMember>
{
    public readonly GameCharacter Character;
    public readonly GameUnit Unit;
    public TeamMember(GameCharacter character) { Character = character; Unit = null; }
    public TeamMember(GameUnit unit) { Unit = unit; Character = null; }
    public bool Present => Character != null || Unit != null;
    public CharacterRole? Role => Character?.Role;
    public string Name => Character?.displayName ?? Unit?.displayName;

    public bool Equals(TeamMember other) => Character == other.Character && Unit == other.Unit;
    public override bool Equals(object obj) => obj is TeamMember other && Equals(other);
    public override int GetHashCode() => Character?.GetHashCode() ?? Unit?.GetHashCode() ?? 0;

    public bool BelongsTo(PlayerTeam team)
    {
        if (Character != null)
        {
            foreach (var member in team.Characters.Members)
                if (member == Character) return true;
        }
        else if (Unit != null)
        {
            foreach (var unit in team.Units.Members)
                if (unit == Unit) return true;
        }
        return false;
    }

    internal void RemoveFrom(PlayerTeam team)
    {
        if (Character != null) team.Characters.Remove(Character);
        else team.Units.Remove(Unit);
    }

    internal void AddTo(PlayerTeam team)
    {
        if (Character != null)
        {
            team.Characters.Add(Character);
            team.Characters.Select(team.Characters.Members.Count - 1);
        }
        else
        {
            team.Units.AddUnit(Unit);
            team.Units.Select(team.Units.Members.Count - 1);
        }
    }
}

public enum ContextActionType
{
    None, MoveOnly, ViewLocation, EnterCity, Gather, ScoutLocation, EnterLocation,
    ViewWarband, ScoutCamp, AttackCamp, AttackWarband
}

/// <summary>基地和每支队伍独立持有成员。行军、到达指令和遭遇只属于下达指令的队伍。</summary>
public sealed class PlayerTeam
{
    public InventorySystem Bag { get; internal set; }
    public int Number { get; }
    public bool IsBase => Number == 0;
    public string Name => IsBase ? "基地" : $"队伍{Number}";
    public CharacterPartySystem Characters { get; } = new(null);
    public PartySystem Units { get; } = new(false);
    public int CombatCount => Units.Members.Count + Characters.HeroCount;
    public bool IsDeployed => !IsBase && CombatCount + Characters.CraftsmanCount > 0;
    public bool CanFight
    {
        get
        {
            if (IsBase) return false;
            foreach (GameCharacter character in Characters.Members)
                if (character.CanFight) return true;
            foreach (GameUnit unit in Units.Members)
                if (unit.formationCount > 0 && unit.IsAlive && !unit.IsInjured) return true;
            return false;
        }
    }

    public Vector2Int currentTile;
    public Vector2 displayPos;
    public List<Vector2Int> movePath;
    public Vector2Int moveFromTile;
    public Vector2Int moveToTile;
    public Vector2 stepFromPos;
    public Vector2 stepToPos;
    public float stepStartTime;
    public float stepDurationSeconds;
    public bool isMoving;
    public WorldLocation pendingLocationInteraction;
    public MapWarband pendingWarbandInteraction;
    public ContextActionType pendingContextAction;
    public CampInstance campEncounterCooldown;
    public MapWarband huntEncounterCooldown;
    public WorldLocation playerGatheringLocation;
    public BattleEncounter encounter;

    internal PlayerTeam(int number, Vector2Int tile, Vector2 position)
    {
        if (number > 0) Bag = InventorySystem.FieldBag();
        Number = number;
        currentTile = tile;
        displayPos = position;
    }

    public void ClearOrder()
    {
        pendingLocationInteraction = null;
        pendingWarbandInteraction = null;
        pendingContextAction = ContextActionType.None;
    }

    public void CancelMovement()
    {
        movePath?.Clear();
        isMoving = false;
        ClearOrder();
    }

    public void StopGathering()
    {
        var state = playerGatheringLocation?.gathering;
        if (state != null)
        {
            state.occupied = false;
            state.cycleElapsedSeconds = 0f;
        }
        playerGatheringLocation = null;
    }
}

/// <summary>所有外勤队伍共享编制科技，基地不参与容量计算。</summary>
public sealed class PlayerTeamSystem
{
    private readonly List<PlayerTeam> teams = new();
    private readonly Vector2Int spawnTile;
    public IReadOnlyList<PlayerTeam> Teams => teams;
    public PlayerTeam Base => teams.Count > 0 && teams[0].IsBase ? teams[0] : null;
    public PlayerTeam FirstTeam => teams[Base == null ? 0 : 1];
    public WorldLocation BaseCity { get; private set; }

    public bool SetBaseCity(WorldLocation city, Vector2 center)
    {
        if (city == null || !city.IsSettlement || city == BaseCity) return false;
        BaseCity = city;
        if (Base == null) teams.Insert(0, new PlayerTeam(0, city.tile, center));
        // 空队伍也从新基地出发。已出发的队伍保留各自的位置和指令。
        foreach (PlayerTeam team in teams)
        {
            if (team.IsDeployed) continue;
            team.currentTile = city.tile;
            team.displayPos = center;
        }
        return true;
    }
    public int TeamCount => teams.Count - (Base == null ? 0 : 1);
    public int TeamCapacity { get; private set; } = 1;
    public int CombatCapacity { get; private set; } = 5;
    public int HeroCapacity { get; private set; } = 1;
    public int CraftsmanCapacity { get; private set; } = 1;

    private PlayerTeamSystem(Vector2Int tile)
    {
        spawnTile = tile;
    }

    public PlayerTeamSystem(Vector2Int tile, Vector2 position, CharacterPartySystem characters,
        PartySystem units) : this(tile)
    {
        teams.Add(new PlayerTeam(0, tile, position));
        var first = new PlayerTeam(1, tile, position);
        teams.Add(first);
        foreach (var character in characters.Members) RosterWithRoom(first, character.Role).Characters.Add(character);
        foreach (var unit in units.Members) RosterWithRoom(first, null).Units.AddUnit(unit);
        foreach (var team in teams)
            team.Characters.SelectRole(team.Characters.HeroCount > 0
                ? CharacterRole.Hero : CharacterRole.Craftsman);
    }

    public static PlayerTeamSystem CreateTeamTest(Vector2Int tile, Vector2 position)
    {
        // 先开放全部名额，再编入成员。出生时没有基地，第二至第五支队伍按需组建。
        var system = new PlayerTeamSystem(tile)
        {
            TeamCapacity = Limit(TeamTechnology.Teams),
            CombatCapacity = Limit(TeamTechnology.Combat),
            HeroCapacity = Limit(TeamTechnology.Heroes),
            CraftsmanCapacity = Limit(TeamTechnology.Craftsmen)
        };
        var team = new PlayerTeam(1, tile, position);
        system.teams.Add(team);
        var people = new CharacterPartySystem();
        people.Add(CharacterRegistry.CreateCraftsman("team_test_elf", UnitRace.Elf));
        people.Add(CharacterRegistry.CreateCraftsman("team_test_dwarf", UnitRace.Dwarf));
        foreach (GameCharacter person in people.Members) team.Characters.Add(person);
        team.Characters.SelectRole(CharacterRole.Hero);

        var units = new PartySystem();
        foreach (string id in new[] { "elf_scout", "elf_huntress", "dwarf_miner" })
        {
            GameUnit unit = UnitRegistry.CreateInstance(id);
            unit.formationCount = unit.maxFormationCount;
            units.AddUnit(unit);
        }
        foreach (GameUnit unit in units.Members) team.Units.AddUnit(unit);
        return system;
    }

    public const string SaveKey = "Craft.PlayerTeams";

    [Serializable]
    public sealed class Snapshot
    {
        public int combat, heroes, craftsmen, activeNumber, gold;
        [System.Runtime.Serialization.OptionalField] public List<CityDevelopmentSave> cities;
        [System.Runtime.Serialization.OptionalField] public float buildingDays;
        [System.Runtime.Serialization.OptionalField] public CampaignProgress campaign;
        [System.Runtime.Serialization.OptionalField] public CraftBlessing blessing;
        [System.Runtime.Serialization.OptionalField] public List<InventoryItem> bag;
        [System.Runtime.Serialization.OptionalField] public int teamCapacity;
        [System.Runtime.Serialization.OptionalField] public bool hasBaseCity;
        [System.Runtime.Serialization.OptionalField] public List<int> exploredTiles;
        public List<Roster> rosters = new();

        public string Serialize()
        {
            using var stream = new MemoryStream();
            new DataContractJsonSerializer(typeof(Snapshot)).WriteObject(stream, this);
            return Encoding.UTF8.GetString(stream.ToArray());
        }

        public static Snapshot Deserialize(string json)
        {
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
            return (Snapshot)new DataContractJsonSerializer(typeof(Snapshot)).ReadObject(stream);
        }
    }

    [Serializable]
    public sealed class Roster
    {
        public Vector2Int tile;
        public List<GameCharacter> people;
        public List<GameUnit> units;
        [System.Runtime.Serialization.OptionalField] public List<InventoryItem> supplies;
        [System.Runtime.Serialization.OptionalField] public int bagCapacity;
    }

    public Snapshot Capture(int activeNumber, int gold)
    {
        var save = new Snapshot
        {
            combat = CombatCapacity, heroes = HeroCapacity, craftsmen = CraftsmanCapacity,
            activeNumber = activeNumber, gold = gold, hasBaseCity = BaseCity != null, teamCapacity = TeamCapacity
        };
        foreach (PlayerTeam team in teams)
        {
            save.rosters.Add(new Roster
            {
                tile = team.currentTile,
                bagCapacity = team.IsBase ? 0 : team.Bag.Capacity,
                supplies = team.IsBase ? null : team.Bag.GetItems(),
                people = new List<GameCharacter>(team.Characters.Members),
                units = new List<GameUnit>(team.Units.Members)
            });
            if (!team.IsBase) save.rosters[save.rosters.Count - 1].supplies.AddRange(team.Bag.Pending);
        }
        return save;
    }

    // 只恢复已到达的地块，不保存旧世界的路径、采集点或战斗对象引用。
    public bool Restore(Snapshot save, Func<Vector2Int, Vector2> center, List<WorldLocation> locations = null)
    {
        if (save?.rosters == null || save.rosters.Count < 2 ||
            save.rosters.Count > Limit(TeamTechnology.Teams) + 1 ||
            save.rosters.Exists(r => r?.people == null || r.units == null)) return false;
        CombatCapacity = Mathf.Clamp(save.combat, 5, Limit(TeamTechnology.Combat));
        HeroCapacity = Mathf.Clamp(save.heroes, 1, Limit(TeamTechnology.Heroes));
        CraftsmanCapacity = Mathf.Clamp(save.craftsmen, 1, Limit(TeamTechnology.Craftsmen));
        TeamCapacity = Mathf.Clamp(save.teamCapacity, save.rosters.Count - 1, Limit(TeamTechnology.Teams));
        BaseCity = null;
        foreach (var old in teams) if (!old.IsBase) old.Bag?.Dispose();
        teams.Clear();
        foreach (Roster roster in save.rosters)
        {
            Vector2Int tile = teams.Count == 0 ? spawnTile : roster.tile;
            var team = new PlayerTeam(teams.Count, tile, center(tile));
            teams.Add(team);
            if (!team.IsBase) team.Bag.RestoreCapacity(roster.bagCapacity);
            if (!team.IsBase && roster.supplies != null)
                foreach (var entry in roster.supplies) team.Bag.Receive(entry);
            foreach (GameCharacter person in roster.people)
            {
                if (person == null) continue;
                CharacterNameRegistry.Reserve(person.displayName);
                RosterWithRoom(team, person.Role).Characters.Add(person);
            }
            foreach (GameUnit unit in roster.units)
            {
                if (unit == null) continue;
                UnitRegistry.RestoreEquipmentRules(unit);
                RosterWithRoom(team, null).Units.AddUnit(unit);
            }
            team.Characters.SelectRole(team.Characters.HeroCount > 0
                ? CharacterRole.Hero : CharacterRole.Craftsman);
        }
        if (save.hasBaseCity)
        {
            Vector2Int tile = save.rosters[0].tile;
            WorldLocation city = locations?.Find(location => location.IsSettlement && location.tile == tile);
            if (city != null) SetBaseCity(city, center(tile));
        }
        return true;
    }

    // 只允许已抵达基地的队伍调整编制。中途取消行军时，currentTile 仍可能指向出发地。
    public bool AtBase(PlayerTeam team) =>
        BaseCity != null && team != null && teams.Contains(team) && team.encounter == null &&
        !team.isMoving && team.currentTile == BaseCity.tile && team.displayPos == Base.displayPos;

    public bool CanCreateTeam(PlayerTeam commander) => TeamCount < TeamCapacity &&
        AtBase(commander) && !commander.IsBase;

    public PlayerTeam CreateTeam(PlayerTeam commander)
    {
        if (!CanCreateTeam(commander)) return null;
        var team = new PlayerTeam(TeamCount + 1, Base.currentTile, Base.displayPos);
        teams.Add(team);
        return team;
    }

    public static int Limit(TeamTechnology tech) => tech switch
    {
        TeamTechnology.Teams => 5,
        TeamTechnology.Combat => WarbandLimits.Combat,
        TeamTechnology.Heroes => WarbandLimits.Heroes,
        TeamTechnology.Craftsmen => WarbandLimits.Craftsmen,
        _ => 0
    };

    public int Capacity(TeamTechnology tech) => tech switch
    {
        TeamTechnology.Teams => TeamCapacity,
        TeamTechnology.Combat => CombatCapacity,
        TeamTechnology.Heroes => HeroCapacity,
        TeamTechnology.Craftsmen => CraftsmanCapacity,
        _ => 0
    };

    public int ResearchCost(TeamTechnology tech) => tech switch
    {
        TeamTechnology.Teams => 200 * TeamCapacity,
        TeamTechnology.Combat => 50 * (CombatCapacity - 4),
        TeamTechnology.Heroes => 150 * HeroCapacity,
        TeamTechnology.Craftsmen => 100 * CraftsmanCapacity,
        _ => 0
    };

    public bool Research(TeamTechnology tech, ref int gold)
    {
        int cost = ResearchCost(tech);
        if (Capacity(tech) >= Limit(tech) || gold < cost) return false;
        switch (tech)
        {
            case TeamTechnology.Teams: TeamCapacity++; break;
            case TeamTechnology.Combat: CombatCapacity++; break;
            case TeamTechnology.Heroes: HeroCapacity++; break;
            case TeamTechnology.Craftsmen: CraftsmanCapacity++; break;
            default: return false;
        }
        gold -= cost;
        return true;
    }

    // 正数为净调入，负数为净调出。英雄同时占用战斗和英雄名额。
    private string CapacityError(PlayerTeam target, int combat, int heroes, int workers)
    {
        if (target == null || !teams.Contains(target)) return "队伍尚未解锁。";
        if (target.IsBase) return null;
        if (target.encounter != null) return "交战中的队伍暂时不能调整编制。";
        if (target.Characters.CraftsmanCount + workers > CraftsmanCapacity) return $"{target.Name}工匠名额不足。";
        if (target.Characters.HeroCount + heroes > HeroCapacity) return $"{target.Name}英雄名额不足。";
        if (target.CombatCount + combat > CombatCapacity) return $"{target.Name}战斗名额不足。";
        return null;
    }

    private PlayerTeam RosterWithRoom(PlayerTeam preferred, CharacterRole? role)
    {
        bool worker = role == CharacterRole.Craftsman;
        return CapacityError(preferred, worker ? 0 : 1, role == CharacterRole.Hero ? 1 : 0, worker ? 1 : 0)
            == null ? preferred : Base;
    }

    // 外城招募只送回基地，不能直接增补外勤队伍。
    public PlayerTeam RecruitTarget(PlayerTeam preferred, CharacterRole? role) =>
        BaseCity == null ? null : AtBase(preferred) ? RosterWithRoom(preferred, role) : Base;

    public PlayerTeam Recruit(PlayerTeam preferred, GameCharacter character)
    {
        PlayerTeam target = RecruitTarget(preferred, character.Role);
        target?.Characters.Add(character);
        return target;
    }

    public PlayerTeam Recruit(PlayerTeam preferred, GameUnit unit)
    {
        PlayerTeam target = RecruitTarget(preferred, null);
        target?.Units.AddUnit(unit);
        return target;
    }

    public bool Transfer(PlayerTeam from, PlayerTeam to, GameCharacter character, GameUnit unit,
        out string message)
    {
        if ((character == null) == (unit == null))
        {
            message = "请选择一个成员。";
            return false;
        }
        var member = character != null ? new TeamMember(character) : new TeamMember(unit);
        return Exchange(from, to, member, default, out message);
    }

    public bool Exchange(PlayerTeam from, PlayerTeam to, TeamMember first, TeamMember second,
        out string message) => ExchangeCards(from, to, new[] { first },
            second.Present ? new[] { second } : Array.Empty<TeamMember>(), out message);

    // 以两排的最终编制校验整批兵牌，任一张失效或任一方超员时都不修改名单。
    public bool ExchangeCards(PlayerTeam from, PlayerTeam to, IReadOnlyList<TeamMember> outgoing,
        IReadOnlyList<TeamMember> incoming, out string message)
    {
        if (from == to || !teams.Contains(from) || !teams.Contains(to) ||
            outgoing == null || outgoing.Count == 0 || !outgoing[0].Present)
        {
            message = "请选择成员和不同的目标队伍。";
            return false;
        }
        incoming ??= Array.Empty<TeamMember>();
        if (from.encounter != null || to.encounter != null)
        {
            message = "交战中的队伍暂时不能调整编制。";
            return false;
        }
        if (!AtBase(from) || !AtBase(to))
        {
            message = BaseCity == null ? "请先在城市设立基地。" : "调动双方都需要驻在基地。";
            return false;
        }
        bool workers = outgoing[0].Role == CharacterRole.Craftsman;
        int heroes = 0;
        var seen = new HashSet<TeamMember>();
        string Validate(IReadOnlyList<TeamMember> cards, PlayerTeam owner, PlayerTeam other, int direction)
        {
            foreach (TeamMember card in cards)
            {
                if (!seen.Add(card) || !card.BelongsTo(owner) || card.BelongsTo(other))
                    return "兵牌重复或成员已不在原队伍。";
                if ((card.Role == CharacterRole.Craftsman) != workers)
                    return "工匠与战斗单位需分别调动。";
                if (card.Role == CharacterRole.Hero) heroes += direction;
            }
            return null;
        }

        int delta = outgoing.Count - incoming.Count;
        int combat = workers ? 0 : delta;
        int craftsmen = workers ? delta : 0;
        message = Validate(outgoing, from, to, 1) ?? Validate(incoming, to, from, -1);
        if (message != null) return false;
        message = CapacityError(to, combat, heroes, craftsmen)
            ?? CapacityError(from, -combat, -heroes, -craftsmen);
        if (message != null) return false;

        foreach (TeamMember card in outgoing) card.RemoveFrom(from);
        foreach (TeamMember card in incoming) card.RemoveFrom(to);
        foreach (TeamMember card in outgoing) card.AddTo(to);
        foreach (TeamMember card in incoming) card.AddTo(from);

        if (incoming.Count == 0)
        {
            FinalizeDeparture(from, outgoing[0]);
            message = outgoing.Count == 1 ? $"{outgoing[0].Name} 已调入{to.Name}。"
                : $"已将 {outgoing.Count} 张兵牌调入{to.Name}。";
        }
        else
        {
            message = outgoing.Count == 1 && incoming.Count == 1
                ? $"{outgoing[0].Name} 与 {incoming[0].Name} 已互换。"
                : $"{from.Name}调出 {outgoing.Count} 张，调入 {incoming.Count} 张。";
        }
        return true;
    }

    private void FinalizeDeparture(PlayerTeam from, TeamMember member)
    {
        if (member.Role == CharacterRole.Craftsman && from.Characters.CraftsmanCount == 0)
            from.StopGathering();
        if (!from.IsBase && !from.IsDeployed)
        {
            from.CancelMovement();
            from.currentTile = Base.currentTile;
            from.displayPos = Base.displayPos;
            from.campEncounterCooldown = null;
            from.huntEncounterCooldown = null;
        }
    }
}
