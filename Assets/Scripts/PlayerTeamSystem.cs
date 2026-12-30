using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using UnityEngine;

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
    // 基地派出的部队共享全局工匠的寻宝专长。读档时重新绑定，不复制人物。
    internal System.Func<GameCharacter> WorkshopArtisan;
    public string Name => IsBase ? "基地" : $"队伍{Number}";
    public CharacterPartySystem Characters { get; } = new(null);
    public PartySystem Units { get; } = new(false);
    public int CombatCapacity { get; internal set; } = 5;
    public int HeroCapacity { get; internal set; } = 1;
    public int CraftsmanCapacity { get; internal set; } = 1;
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
public sealed partial class PlayerTeamSystem
{
    private readonly List<PlayerTeam> teams = new();
    private readonly Vector2Int spawnTile;
    public IReadOnlyList<PlayerTeam> Teams => teams;
    public PlayerTeam Base => teams.Count > 0 && teams[0].IsBase ? teams[0] : null;
    public PlayerTeam FirstTeam => TeamCount == 0 ? Base : teams[Base == null ? 0 : 1];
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
    public GlobalTechnology TechnologyTree { get; } = new();
    [System.NonSerialized] internal bool garrisonOnly;
    public int TeamCapacity => garrisonOnly ? 0 : TechnologyTree[Technology.Teams];
    private bool fullTeamTest;

    private PlayerTeam CreateFieldTeam(int number, Vector2Int tile, Vector2 position)
    {
        var team = new PlayerTeam(number, tile, position);
        if (fullTeamTest)
        {
            team.CombatCapacity = WarbandLimits.Combat;
            team.HeroCapacity = WarbandLimits.Heroes;
            team.CraftsmanCapacity = WarbandLimits.Craftsmen;
        }
        return team;
    }

    private PlayerTeamSystem(Vector2Int tile)
    {
        spawnTile = tile;
    }

    public PlayerTeamSystem(Vector2Int tile, Vector2 position, CharacterPartySystem characters,
        PartySystem units, bool baseOnly = false) : this(tile)
    {
        teams.Add(new PlayerTeam(0, tile, position));
        if (baseOnly)
        {
            foreach (var character in characters.Members) Base.Characters.Add(character);
            foreach (var unit in units.Members) Base.Units.AddUnit(unit);
            Base.Characters.SelectRole(Base.Characters.HeroCount > 0 ? CharacterRole.Hero : CharacterRole.Craftsman);
            return;
        }
        var first = CreateFieldTeam(1, tile, position);
        teams.Add(first);
        foreach (var character in characters.Members) RosterWithRoom(first, character.Role).Characters.Add(character);
        foreach (var unit in units.Members) RosterWithRoom(first, null).Units.AddUnit(unit);
        foreach (var team in teams)
            team.Characters.SelectRole(team.Characters.HeroCount > 0
                ? CharacterRole.Hero : CharacterRole.Craftsman);
    }

#if UNITY_EDITOR
    public static PlayerTeamSystem CreateTeamTest(Vector2Int tile, Vector2 position)
    {
        // 先开放全部名额，再编入成员。出生时没有基地，第二至第四支队伍按需组建。
        var system = new PlayerTeamSystem(tile) { fullTeamTest = true };
        system.TechnologyTree.Maximize(Technology.Teams);
        var team = system.CreateFieldTeam(1, tile, position);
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

#endif
    public const string SaveKey = "Craft.PlayerTeams";

    [Serializable]
    public sealed class Snapshot
    {
        public int combat, heroes, craftsmen, activeNumber, gold;
        [System.Runtime.Serialization.OptionalField] public int[] technology;
        [System.Runtime.Serialization.OptionalField] public string[] stationWorkers;
        [System.Runtime.Serialization.OptionalField] public List<CityDevelopmentSave> cities;
        [System.Runtime.Serialization.OptionalField] public float buildingDays;
        [System.Runtime.Serialization.OptionalField] public NpcWorldSave npcWorld;
        [System.Runtime.Serialization.OptionalField] public CampaignProgress campaign;
        [System.Runtime.Serialization.OptionalField] public CraftBlessing blessing;
        [System.Runtime.Serialization.OptionalField] public string blueprintProgress;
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
            var snapshot = (Snapshot)new DataContractJsonSerializer(typeof(Snapshot)).ReadObject(stream);
            snapshot?.RestoreGemSockets();
            return snapshot;
        }

        private void RestoreGemSockets()
        {
            void Restore(List<InventoryItem> items, List<GameCharacter> people)
            {
                // 加入退还物时不再枚举新增的背包格。
                int original = items.Count;
                for (int i = 0; i < original; i++) items[i]?.equipment?.RestoreGemSocket(items);
                if (people == null) return;
                foreach (var person in people)
                    if (person?.equipmentSlots != null)
                        foreach (var slot in person.equipmentSlots) slot?.equippedItem?.RestoreGemSocket(items);
            }
            var warehouse = bag ?? new List<InventoryItem>();
            Restore(warehouse, null);
            if (rosters != null)
                for (int i = 0; i < rosters.Count; i++)
                {
                    var roster = rosters[i];
                    if (roster == null) continue;
                    if (i == 0) Restore(warehouse, roster.people);
                    else Restore(roster.supplies ??= new List<InventoryItem>(), roster.people);
                }
            if (warehouse.Count > 0) bag = warehouse;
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
        [System.Runtime.Serialization.OptionalField] public int combat, heroes, craftsmen;
    }

    public Snapshot Capture(int activeNumber, int gold)
    {
        var save = new Snapshot
        {
            technology = TechnologyTree.Capture(),
            activeNumber = activeNumber, gold = gold, hasBaseCity = BaseCity != null, teamCapacity = TeamCapacity
        };
        foreach (PlayerTeam team in teams)
        {
            save.rosters.Add(new Roster
            {
                tile = team.currentTile,
                combat = team.CombatCapacity, heroes = team.HeroCapacity, craftsmen = team.CraftsmanCapacity,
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
        if (save?.rosters == null || save.rosters.Count < (save.campaign?.tutorial?.step <= Lesson.Team ? 1 : 2) ||
            save.rosters.Exists(r => r?.people == null || r.units == null)) return false;
        int limit = GlobalTechnology.Limit(Technology.Teams);
        // 旧存档可能已有第五队。其背包快照包含待领取物品，一并转回基地。
        if (save.rosters.Count > limit + 1)
        {
            if (save.rosters.Count != 6) return false;
            Roster fifth = save.rosters[5];
            save.rosters[0].people.AddRange(fifth.people);
            save.rosters[0].units.AddRange(fifth.units);
            if (fifth.supplies?.Count > 0)
                (save.bag ??= new List<InventoryItem>()).AddRange(fifth.supplies);
            save.rosters.RemoveAt(5);
            if (save.activeNumber == 5) save.activeNumber = 1;
        }
        TechnologyTree.Restore(save);
        save.blessing?.BindTechnology(TechnologyTree);
        BaseCity = null;
        foreach (var old in teams) if (!old.IsBase) old.Bag?.Dispose();
        teams.Clear();
        foreach (Roster roster in save.rosters)
        {
            Vector2Int tile = teams.Count == 0 ? spawnTile : roster.tile;
            var team = new PlayerTeam(teams.Count, tile, center(tile));
            teams.Add(team);
            // 先恢复该队科技，再校验成员，避免满编旧队被误调回基地。
            if (!team.IsBase)
            {
                team.CombatCapacity = GlobalTechnology.LoadCapacity(Technology.Combat, roster.combat, save);
                team.HeroCapacity = GlobalTechnology.LoadCapacity(Technology.Heroes, roster.heroes, save);
                team.CraftsmanCapacity = GlobalTechnology.LoadCapacity(Technology.Craftsmen, roster.craftsmen, save);
                team.Bag.RestoreCapacity(roster.bagCapacity);
            }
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

    public void TickBaseRecovery(float seconds)
    {
        if (BaseCity == null || seconds <= 0) return;
        foreach (PlayerTeam team in teams)
        {
            if (!AtBase(team)) continue;
            foreach (GameCharacter person in team.Characters.Members)
                person.TickBaseRecovery(seconds);
        }
    }

    // 驻基地时直接使用仓库中的装备，按物品实例从原处扣除，不要求行囊有空位。
    internal InventorySystem EquipmentWarehouse(PlayerTeam team) =>
        AtBase(team) && Base.Bag != team.Bag ? Base.Bag : null;

    internal List<InventoryItem> EquipmentStock(PlayerTeam team)
    {
        var stock = team.Bag.GetItems();
        var warehouse = EquipmentWarehouse(team);
        if (warehouse != null) stock.AddRange(warehouse.GetItems());
        return stock;
    }

    internal bool EquipFromStock(PlayerTeam team, TeamMember member, int index, IReadOnlyList<InventoryItem> items)
    {
        if (team?.Bag == null || team.encounter != null || !member.BelongsTo(team) || items == null || items.Count == 0)
            return false;
        var warehouse = EquipmentWarehouse(team);
        if (member.Unit != null) return team.Bag.TrySupplyFormation(member.Unit, index, items, warehouse);
        var source = warehouse?.ContainsItem(items[0]) == true ? warehouse : team.Bag;
        return items.Count == 1 && source.TryChangeHeroEquipment(member.Character, index, items[0]);
    }

    // 空栏位索引表示整张兵牌。
    public int QuickEquip(PlayerTeam team, TeamMember member, int? slotIndex, int minArmament, int maxArmament, bool highFirst)
    {
        if (!AtBase(team) || team.Bag == null || !member.BelongsTo(team) ||
            (member.Unit == null && member.Role != CharacterRole.Hero)) return 0;
        var slots = member.Unit?.equipmentSlots ?? member.Character.equipmentSlots;
        if (slotIndex < 0 || slotIndex >= slots.Count) return 0;

        // 同一件装备在不同栏位的基准可能不同，按实际配发的单件贡献筛选。
        bool Fits(UnitEquipmentSlot slot, EquipmentItem item)
        {
            if (!slot.Accepts(item)) return false;
            float value = slot.Contribution(item);
            return value >= minArmament && value <= maxArmament;
        }
        var eligible = EquipmentStock(team).Where(entry => entry.quantity == 1 &&
            entry.equipment != null && !entry.equipment.isLocked && !entry.equipment.isBroken);
        var stock = (highFirst
            ? eligible.OrderByDescending(e => e.equipment.quality).ThenByDescending(e => e.equipment.rank)
            : eligible.OrderBy(e => e.equipment.quality).ThenBy(e => e.equipment.rank)).ToList();

        int count = 0;
        // 先处理选择较少的装备栏，避免通用栏抢走专用栏唯一可用的装备。
        var indices = Enumerable.Range(0, slots.Count).Where(i => !slotIndex.HasValue || i == slotIndex)
            .OrderBy(i => stock.Count(e => Fits(slots[i], e.equipment)));
        foreach (int i in indices)
        {
            if (stock.Count == 0) break;
            var slot = slots[i];
            var matches = stock.Where(e => Fits(slot, e.equipment));
            if (member.Unit != null)
            {
                var batch = matches.Take(slot.Remaining(member.Unit.formationCount)).ToList();
                if (batch.Count == 0 || !EquipFromStock(team, member, i, batch)) continue;
                count += batch.Count;
                foreach (var item in batch) stock.Remove(item);
                continue;
            }

            var old = slot.equippedItem;
            if (old != null && (old.isBroken || old.isLocked)) continue;
            // 先排除降级和同档替换，再按所选顺序找第一件可升级的装备。
            var next = matches.FirstOrDefault(e => old == null ||
                ((e.equipment.rank > old.rank || (e.equipment.rank == old.rank && e.equipment.quality > old.quality))
                && slot.Contribution(e.equipment) >= slot.Contribution(old)));
            if (next == null || !EquipFromStock(team, member, i, new[] { next })) continue;
            stock.Remove(next);
            count++;
        }
        return count;
    }

    public bool TryRepairEquipment(PlayerTeam team, GameCharacter hero, int index, ref int gold)
    {
        if (!AtBase(team) || hero?.Role != CharacterRole.Hero || !new TeamMember(hero).BelongsTo(team) ||
            index < 0 || index >= hero.EquipmentSlotCount) return false;
        var slot = hero.equipmentSlots[index];
        var item = slot.equippedItem;
        if (item == null || !item.isBroken || gold < item.RepairCost) return false;
        gold -= item.RepairCost;
        item.isBroken = false;
        slot.SetHeroItem(item);
        return true;
    }

    public bool CanCreateTeam(PlayerTeam commander) => TeamCount < TeamCapacity &&
        AtBase(commander) && (!commander.IsBase || TeamCount == 0);

    public PlayerTeam CreateTeam(PlayerTeam commander)
    {
        if (!CanCreateTeam(commander)) return null;
        var team = CreateFieldTeam(TeamCount + 1, Base.currentTile, Base.displayPos);
        teams.Add(team);
        return team;
    }

    // 正数为净调入，负数为净调出。英雄同时占用战斗和英雄名额。
    private string CapacityError(PlayerTeam target, int combat, int heroes, int workers)
    {
        if (target == null || !teams.Contains(target)) return "队伍尚未解锁。";
        if (target.IsBase) return null;
        if (target.encounter != null) return "交战中的队伍暂时不能调整编制。";
        if (target.Characters.CraftsmanCount + workers > target.CraftsmanCapacity) return $"{target.Name}工匠名额不足。";
        if (target.Characters.HeroCount + heroes > target.HeroCapacity) return $"{target.Name}英雄名额不足。";
        if (target.CombatCount + combat > target.CombatCapacity) return $"{target.Name}战斗名额不足。";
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
        if (BaseCity == null || unit == null || unit.TotalUnitCount <= 0) return null;
        foreach (var current in teams)
            if (current.Units.Members.Contains(unit)) return null;
        PlayerTeam target = AtBase(preferred) ? preferred : Base;
        int added = Reinforce(target, unit,OnAssignment);
        if (unit.TotalUnitCount > 0 && !target.Units.Members.Contains(unit))
        {
            Reinforce(Base, unit,OnAssignment);
            if (added == 0) return Base;
        }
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
