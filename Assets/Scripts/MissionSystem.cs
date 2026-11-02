using System;
using System.Collections.Generic;
using UnityEngine;

public enum MissionType
{
    ClearCamp,
    ClearTeam,
    GarrisonEquipment,
    HeroEquipment
}

public enum MissionSettlementMode
{
    Proportional,
    AllRequired
}

public enum MissionState
{
    Available,
    Accepted,
    ReadyToTurnIn
}

[Serializable]
public sealed class MissionReward
{
    public int gold;
    public int reputation;
    public int experience;
    public string extraSummary;

    public MissionReward CopyScaled(float ratio)
    {
        ratio = Mathf.Clamp01(ratio);
        return new MissionReward
        {
            gold = Mathf.Max(0, Mathf.FloorToInt(gold * ratio)),
            reputation = Mathf.Max(0, Mathf.FloorToInt(reputation * ratio)),
            experience = Mathf.Max(0, Mathf.FloorToInt(experience * ratio)),
            extraSummary = ratio >= 0.999f ? extraSummary : string.Empty
        };
    }

    public string Summary()
    {
        var values = new List<string>();
        if (gold > 0) values.Add($"{gold}金币");
        if (reputation > 0) values.Add($"{reputation}声望");
        if (experience > 0) values.Add($"{experience}经验");
        if (!string.IsNullOrWhiteSpace(extraSummary)) values.Add(extraSummary);
        return values.Count == 0 ? "无" : string.Join("、", values);
    }
}

[Serializable]
public sealed class MissionInstance
{
    public string id;
    public WorldLocation publisher;
    public MissionType type;
    public MissionSettlementMode settlementMode;
    public MissionState state;
    public string title;
    public string targetId;
    public string targetName;
    public Vector2Int targetTile;
    public int rank;
    public int requestedQuantity;
    public int submittedQuantity;
    public EquipmentType equipmentType;
    public string equipmentCategory;
    public int requestedRank;
    public EquipmentQuality minimumQuality;
    public EquipmentQuality requestedQuality;
    public GameUnit targetUnit;
    public GameCharacter targetHero;
    public int targetSlotIndex = -1;
    public CampInstance targetCamp;
    public MapWarband targetWarband;
    public MissionReward reward = new();
    public int failureGoldPenalty;
    public int abandonGoldPenalty;
    public int createdDay;
    public int expiresDay;

    public bool IsAccepted => state != MissionState.Available;
    public bool IsComplete => settlementMode == MissionSettlementMode.Proportional
        ? submittedQuantity > 0
        : submittedQuantity >= requestedQuantity;
    public float CompletionRatio => requestedQuantity <= 0
        ? 1f
        : Mathf.Clamp01(submittedQuantity / (float)requestedQuantity);

    public string TypeLabel => type switch
    {
        MissionType.ClearCamp => "清理 Camp",
        MissionType.ClearTeam => "清理野外 Team",
        MissionType.GarrisonEquipment => "交付驻军装备",
        MissionType.HeroEquipment => "交付英雄装备",
        _ => "任务"
    };

    public string ProgressLabel => type == MissionType.GarrisonEquipment || type == MissionType.HeroEquipment
        ? $"进度：{submittedQuantity}/{requestedQuantity}"
        : IsComplete ? "目标已完成" : "目标未完成";

    public string RequirementLabel
    {
        get
        {
            if (type == MissionType.GarrisonEquipment || type == MissionType.HeroEquipment)
            {
                string quality = EquipmentQualityRules.Label(minimumQuality);
                string requested = EquipmentQualityRules.Label(requestedQuality);
                string category = string.IsNullOrWhiteSpace(equipmentCategory)
                    ? EquipmentTypeLabel(equipmentType)
                    : equipmentCategory;
                return $"需求：{requestedRank}阶 {quality}以上{category} × {requestedQuantity}" +
                       (requestedQuality > minimumQuality ? $"（目标品质：{requested}，更高品质也可提交）" : "");
            }
            return $"目标：{targetName}  坐标：{targetTile.x},{targetTile.y}";
        }
    }

    public static string EquipmentTypeLabel(EquipmentType type)
    {
        return type switch
        {
            EquipmentType.Weapon => "武器",
            EquipmentType.Armor => "护甲",
            EquipmentType.Helmet => "头盔",
            EquipmentType.Shield => "盾牌",
            EquipmentType.Accessory => "饰品",
            _ => "装备"
        };
    }
}

/// <summary>
/// 城市领主大厅任务运行时管理器。普通任务只保留可接取和进行中的实例；
/// 放弃、过期或完成后直接移除，未来需要历史记录时可在此增加独立存储。
/// </summary>
public sealed class MissionManager
{
    public const int ClearCampWeight = 10;
    public const int ClearTeamWeight = 15;
    public const int GarrisonEquipmentWeight = 35;
    public const int HeroEquipmentWeight = 15;
    public const int MissionsPerCity = 8;

    private readonly GeneratedWorld world;
    private readonly List<MapWarband> warbands;
    private readonly CampManager campManager;
    private readonly System.Random random;
    private readonly Dictionary<WorldLocation, List<MissionInstance>> available = new();
    private readonly List<MissionInstance> accepted = new();
    private readonly HashSet<CampInstance> playerEngagedCamps = new();
    private readonly HashSet<MapWarband> playerEngagedWarbands = new();
    private int lastProcessedDay = -1;
    private int nextRefreshDay;
    private int serial;
    private int pendingGoldPenalty;

    public MissionManager(GeneratedWorld generatedWorld, List<MapWarband> mapWarbands,
        CampManager camps, int seed, int currentDay = 0)
    {
        world = generatedWorld;
        warbands = mapWarbands;
        campManager = camps;
        random = new System.Random(seed ^ unchecked((int)0x39a7f121));
        lastProcessedDay = currentDay;
        RefreshAll(currentDay);
        nextRefreshDay = currentDay + RollRefreshInterval();
    }

    public IReadOnlyList<MissionInstance> Accepted => accepted;

    public bool IsAccepted(MissionInstance mission) => mission != null && accepted.Contains(mission);

    public int ConsumePendingGoldPenalty()
    {
        int result = pendingGoldPenalty;
        pendingGoldPenalty = 0;
        return result;
    }

    public List<MissionInstance> GetAccepted(WorldLocation city)
    {
        ValidateTargets();
        var result = new List<MissionInstance>();
        foreach (MissionInstance mission in accepted)
        {
            if (mission != null && mission.publisher == city) result.Add(mission);
        }
        return result;
    }

    public List<MissionInstance> GetAccepted()
    {
        ValidateTargets();
        return new List<MissionInstance>(accepted);
    }

    public List<MissionInstance> GetAvailable(WorldLocation city)
    {
        if (city == null) return new List<MissionInstance>();
        ValidateTargets();
        if (!available.TryGetValue(city, out List<MissionInstance> missions))
        {
            missions = new List<MissionInstance>();
            available[city] = missions;
        }
        RemoveInvalidMissions(missions);
        return missions;
    }

    public void ProcessThroughDay(int currentDay)
    {
        if (currentDay < lastProcessedDay) return;
        while (lastProcessedDay < currentDay)
        {
            lastProcessedDay++;
            ExpireMissions(lastProcessedDay);
            if (lastProcessedDay >= nextRefreshDay)
            {
                RefreshAll(lastProcessedDay);
                nextRefreshDay = lastProcessedDay + RollRefreshInterval();
            }
        }
        ValidateTargets();
    }

    /// <summary>每帧或每次打开任务页调用，保证任务不会保留失效的 Camp/Team 引用。</summary>
    public void ValidateTargets()
    {
        for (int index = accepted.Count - 1; index >= 0; index--)
        {
            MissionInstance mission = accepted[index];
            if (mission == null || mission.state == MissionState.ReadyToTurnIn) continue;
            if (!IsTargetValid(mission)) accepted.RemoveAt(index);
        }

        foreach (List<MissionInstance> missions in available.Values)
        {
            missions.RemoveAll(mission => mission == null || !IsTargetValid(mission));
        }
    }

    public bool IsTargetValid(MissionInstance mission)
    {
        if (mission == null) return false;
        if (mission.type == MissionType.ClearCamp)
        {
            if (mission.targetCamp == null || mission.targetCamp.warband == null) return false;
            if (string.IsNullOrWhiteSpace(mission.targetId) || mission.targetCamp.id != mission.targetId)
                return false;
            mission.targetTile = mission.targetCamp.warband.tile;

            // A player encounter temporarily removes the source warband from the
            // world list. Keep that target valid until the encounter is settled,
            // but otherwise require both registries to contain the same live
            // object. This prevents a stale CampInstance from keeping a mission
            // alive after its map warband was destroyed by another faction.
            if (playerEngagedCamps.Contains(mission.targetCamp)) return true;
            if (campManager?.Camps == null || !ContainsCamp(mission.targetCamp)) return false;
            if (warbands == null || !warbands.Contains(mission.targetCamp.warband)) return false;
            return HasLivingWarband(mission.targetCamp.warband);
        }

        if (mission.type == MissionType.ClearTeam)
        {
            if (mission.targetWarband == null) return false;
            if (string.IsNullOrWhiteSpace(mission.targetId) || mission.targetWarband.id != mission.targetId)
                return false;
            if (playerEngagedWarbands.Contains(mission.targetWarband)) return true;
            if (warbands == null || !warbands.Contains(mission.targetWarband)) return false;
            mission.targetTile = mission.targetWarband.tile;
            return HasLivingWarband(mission.targetWarband);
        }

        if (mission.type == MissionType.GarrisonEquipment)
        {
            return mission.targetUnit != null && mission.targetUnit.equipmentSlots != null &&
                   mission.targetSlotIndex >= 0 && mission.targetSlotIndex < mission.targetUnit.equipmentSlots.Count;
        }

        return mission.type == MissionType.HeroEquipment && mission.targetHero != null &&
               mission.targetHero.equipmentSlots != null && mission.targetSlotIndex >= 0 &&
               mission.targetSlotIndex < mission.targetHero.equipmentSlots.Count;
    }

    private bool ContainsCamp(CampInstance target)
    {
        if (target == null || campManager?.Camps == null) return false;
        foreach (CampInstance camp in campManager.Camps)
        {
            if (camp == target) return true;
        }

        return false;
    }

    private static bool HasLivingWarband(MapWarband warband)
    {
        if (warband == null) return false;

        if (warband.members != null)
        {
            foreach (GameUnit unit in warband.members)
            {
                if (unit != null && unit.formationCount > 0) return true;
            }
        }

        if (warband.characters != null)
        {
            foreach (GameCharacter hero in warband.characters)
            {
                if (hero != null && hero.IsAlive) return true;
            }
        }

        return false;
    }

    public void MarkPlayerEngagement(MapWarband warband)
    {
        if (warband == null) return;
        playerEngagedWarbands.Add(warband);
        if (warband.camp != null) playerEngagedCamps.Add(warband.camp);
    }

    public void EndPlayerEngagement(MapWarband warband)
    {
        if (warband == null) return;
        playerEngagedWarbands.Remove(warband);
        if (warband.camp != null) playerEngagedCamps.Remove(warband.camp);
    }

    public bool Accept(MissionInstance mission)
    {
        if (mission == null || mission.state != MissionState.Available) return false;
        if (accepted.Count >= 8) return false;
        int cityCount = 0;
        foreach (MissionInstance active in accepted)
        {
            if (active?.publisher == mission.publisher) cityCount++;
        }
        if (cityCount >= 4) return false;
        List<MissionInstance> list = GetAvailable(mission.publisher);
        if (!list.Remove(mission)) return false;
        mission.state = MissionState.Accepted;
        accepted.Add(mission);
        return true;
    }

    public bool Abandon(MissionInstance mission, out MissionReward penalty)
    {
        penalty = null;
        if (mission == null || !accepted.Remove(mission)) return false;
        penalty = new MissionReward { gold = Mathf.Max(0, mission.abandonGoldPenalty) };
        return true;
    }

    public bool SubmitEquipment(MissionInstance mission, EquipmentItem equipment, int quantity,
        InventorySystem inventory, out string message)
    {
        message = string.Empty;
        if (mission == null || equipment == null || inventory == null ||
            !accepted.Contains(mission) || mission.state == MissionState.ReadyToTurnIn)
        {
            message = "任务当前不能提交装备。";
            return false;
        }

        quantity = Mathf.Clamp(quantity, 1, mission.requestedQuantity - mission.submittedQuantity);
        if (quantity <= 0)
        {
            message = "任务需求已经满足。";
            return false;
        }

        if (equipment.type != mission.equipmentType ||
            (!string.IsNullOrWhiteSpace(mission.equipmentCategory) &&
             equipment.category != mission.equipmentCategory &&
             !equipment.displayName.Contains(mission.equipmentCategory)) ||
            equipment.rank != mission.requestedRank ||
            equipment.quality < mission.minimumQuality)
        {
            string category = string.IsNullOrWhiteSpace(mission.equipmentCategory)
                ? MissionInstance.EquipmentTypeLabel(mission.equipmentType)
                : mission.equipmentCategory;
            message = $"需要{mission.requestedRank}阶{EquipmentQualityRules.Label(mission.minimumQuality)}以上的" +
                      category + "，更高品质可以提交。";
            return false;
        }

        InventoryItem inventoryItem = FindEquipmentInventoryItem(inventory, equipment);
        if (inventoryItem == null || inventoryItem.quantity < quantity)
        {
            message = "背包中没有足够数量的该装备。";
            return false;
        }

        if (!inventory.TryRemoveItemQuantity(inventoryItem, quantity))
        {
            message = "无法从背包扣除装备。";
            return false;
        }

        if (mission.targetUnit != null)
        {
            ApplyUnitEquipment(mission.targetUnit, mission.targetSlotIndex, equipment, quantity);
        }
        else if (mission.targetHero != null)
        {
            ApplyHeroEquipment(mission.targetHero, mission.targetSlotIndex, equipment);
        }
        else
        {
            message = "任务目标已经失效，装备已退回。";
            inventory.AddItemToEnd(new InventoryItem(
                $"equipment_{equipment.instanceId}_return", equipment.displayName, quantity,
                equipment.color, equipment.Copy()));
            return false;
        }

        mission.submittedQuantity += quantity;
        if (mission.submittedQuantity >= mission.requestedQuantity)
        {
            mission.submittedQuantity = mission.requestedQuantity;
            mission.state = MissionState.ReadyToTurnIn;
        }
        message = $"已提交 {quantity} 件装备。{mission.ProgressLabel}";
        return true;
    }

    public bool CanSettle(MissionInstance mission)
    {
        if (mission == null || !accepted.Contains(mission)) return false;
        return mission.settlementMode == MissionSettlementMode.Proportional
            ? mission.submittedQuantity > 0
            : mission.IsComplete;
    }

    public bool TrySettle(MissionInstance mission, out MissionReward reward, out string message)
    {
        reward = null;
        message = string.Empty;
        if (mission == null || !accepted.Contains(mission))
        {
            message = "任务不存在或已从任务列表移除。";
            return false;
        }

        if (!CanSettle(mission))
        {
            message = mission.settlementMode == MissionSettlementMode.Proportional
                ? "按比例结算任务至少需要提交一件装备。"
                : "该任务必须全部完成后才能结算。";
            return false;
        }

        reward = mission.settlementMode == MissionSettlementMode.Proportional
            ? mission.reward.CopyScaled(mission.CompletionRatio)
            : mission.reward;
        accepted.Remove(mission);
        return true;
    }

    public void NotifyCampCleared(CampInstance camp)
    {
        if (camp == null) return;
        playerEngagedCamps.Remove(camp);
        if (camp.warband != null) playerEngagedWarbands.Remove(camp.warband);
        foreach (List<MissionInstance> missions in available.Values)
        {
            missions.RemoveAll(mission => mission?.targetCamp == camp);
        }
        for (int i = accepted.Count - 1; i >= 0; i--)
        {
            MissionInstance mission = accepted[i];
            if (mission.type == MissionType.ClearCamp && mission.targetCamp == camp)
            {
                mission.submittedQuantity = 1;
                mission.state = MissionState.ReadyToTurnIn;
            }
        }
    }

    public void NotifyWarbandCleared(MapWarband warband)
    {
        if (warband == null) return;
        playerEngagedWarbands.Remove(warband);
        foreach (List<MissionInstance> missions in available.Values)
        {
            missions.RemoveAll(mission => mission?.targetWarband == warband);
        }
        for (int i = accepted.Count - 1; i >= 0; i--)
        {
            MissionInstance mission = accepted[i];
            if (mission.type == MissionType.ClearTeam && mission.targetWarband == warband)
            {
                mission.submittedQuantity = 1;
                mission.state = MissionState.ReadyToTurnIn;
            }
        }
    }

    /// <summary>非玩家击败目标时调用；普通任务直接终止，不生成历史记录。</summary>
    public void NotifyExternalCampDefeated(CampInstance camp)
    {
        if (camp == null) return;
        playerEngagedCamps.Remove(camp);
        if (camp.warband != null) playerEngagedWarbands.Remove(camp.warband);
        RemoveMissionsForTarget(camp);
    }

    /// <summary>非玩家击败目标时调用；普通任务直接终止，不生成历史记录。</summary>
    public void NotifyExternalWarbandDefeated(MapWarband warband)
    {
        if (warband == null) return;
        playerEngagedWarbands.Remove(warband);
        RemoveMissionsForTarget(warband);
    }

    private void RemoveMissionsForTarget(CampInstance camp)
    {
        foreach (List<MissionInstance> missions in available.Values)
            missions.RemoveAll(mission => mission?.targetCamp == camp);
        accepted.RemoveAll(mission => mission?.targetCamp == camp);
    }

    private void RemoveMissionsForTarget(MapWarband warband)
    {
        foreach (List<MissionInstance> missions in available.Values)
            missions.RemoveAll(mission => mission?.targetWarband == warband);
        accepted.RemoveAll(mission => mission?.targetWarband == warband);
    }

    private int RollRefreshInterval() => random.Next(2, 4);

    private void RefreshAll(int currentDay)
    {
        if (world?.locations == null) return;
        foreach (WorldLocation city in world.locations)
        {
            if (city == null || !city.IsSettlement) continue;
            RefreshCity(city, currentDay);
        }
    }

    private void RefreshCity(WorldLocation city, int currentDay)
    {
        if (!available.TryGetValue(city, out List<MissionInstance> missions))
        {
            missions = new List<MissionInstance>();
            available[city] = missions;
        }

        // 刷新只替换仍未接受的任务；已接受任务不受大厅刷新影响。
        missions.RemoveAll(mission => mission == null || mission.state == MissionState.Available);
        int attempts = 0;
        while (missions.Count < MissionsPerCity && attempts++ < MissionsPerCity * 8)
        {
            MissionInstance mission = CreateWeightedMission(city, currentDay, missions);
            if (mission == null) break;
            missions.Add(mission);
        }
    }

    private MissionInstance CreateWeightedMission(WorldLocation city, int currentDay,
        List<MissionInstance> existing)
    {
        var candidates = new List<MissionCandidate>();
        AddCampCandidates(city, currentDay, existing, candidates);
        AddTeamCandidates(city, currentDay, existing, candidates);
        AddGarrisonCandidates(city, currentDay, existing, candidates);
        AddHeroCandidates(city, currentDay, existing, candidates);
        if (candidates.Count == 0) return null;

        var availableTypes = new List<MissionType>();
        foreach (MissionCandidate candidate in candidates)
        {
            if (!availableTypes.Contains(candidate.type)) availableTypes.Add(candidate.type);
        }

        int totalWeight = 0;
        foreach (MissionType type in availableTypes) totalWeight += WeightFor(type);
        if (totalWeight <= 0) return null;
        int roll = random.Next(totalWeight);
        MissionType selectedType = availableTypes[0];
        foreach (MissionType type in availableTypes)
        {
            roll -= WeightFor(type);
            if (roll < 0)
            {
                selectedType = type;
                break;
            }
        }

        var matching = new List<MissionCandidate>();
        foreach (MissionCandidate candidate in candidates)
        {
            if (candidate.type == selectedType) matching.Add(candidate);
        }
        return matching.Count == 0 ? null : matching[random.Next(matching.Count)].factory();
    }

    private void AddCampCandidates(WorldLocation city, int day, List<MissionInstance> existing,
        List<MissionCandidate> candidates)
    {
        if (campManager?.Camps == null || warbands == null) return;
        foreach (CampInstance camp in campManager.Camps)
        {
            if (camp?.warband == null || !HasLivingWarband(camp.warband) ||
                !warbands.Contains(camp.warband) || IsDuplicateTarget(existing, camp) || IsCampReserved(camp)) continue;
            if (HexDistance(city.tile, camp.warband.tile) > 16) continue;
            CampInstance captured = camp;
            candidates.Add(new MissionCandidate(MissionType.ClearCamp,
                () => CreateCampMission(city, captured, day)));
        }
    }

    private void AddTeamCandidates(WorldLocation city, int day, List<MissionInstance> existing,
        List<MissionCandidate> candidates)
    {
        if (warbands == null) return;
        foreach (MapWarband warband in warbands)
        {
            if (warband == null || warband.isCamp || warband.isPatrolSquad || warband.isGarrison ||
                warband.faction == null || warband.faction.isPlayer || IsDuplicateTarget(existing, warband) ||
                IsWarbandReserved(warband) || !HasLivingWarband(warband)) continue;
            if (HexDistance(city.tile, warband.tile) > 16) continue;
            MapWarband captured = warband;
            candidates.Add(new MissionCandidate(MissionType.ClearTeam,
                () => CreateTeamMission(city, captured, day)));
        }
    }

    private void AddGarrisonCandidates(WorldLocation city, int day, List<MissionInstance> existing,
        List<MissionCandidate> candidates)
    {
        Faction owner = FactionRegistry.Find(city.ownerFactionId);
        if (owner == null || warbands == null) return;
        foreach (MapWarband warband in warbands)
        {
            if (warband == null || warband.faction != owner || warband.tile != city.tile ||
                warband.isPatrolSquad || warband.isCamp) continue;
            foreach (GameUnit unit in warband.members)
            {
                if (unit?.equipmentSlots == null || unit.formationCount <= 0) continue;
                for (int slotIndex = 0; slotIndex < unit.equipmentSlots.Count; slotIndex++)
                {
                    UnitEquipmentSlot slot = unit.equipmentSlots[slotIndex];
                    if (slot == null || slot.type == EquipmentType.Unassigned) continue;
                    int missing = Mathf.Max(0, unit.formationCount - slot.equippedQuantity);
                    if (missing <= 0 || IsDuplicateTarget(existing, unit, slotIndex)) continue;
                    GameUnit capturedUnit = unit;
                    int capturedSlot = slotIndex;
                    candidates.Add(new MissionCandidate(MissionType.GarrisonEquipment,
                        () => CreateGarrisonMission(city, capturedUnit, capturedSlot, missing, day)));
                }
            }
        }
    }

    private void AddHeroCandidates(WorldLocation city, int day, List<MissionInstance> existing,
        List<MissionCandidate> candidates)
    {
        Faction owner = FactionRegistry.Find(city.ownerFactionId);
        if (owner == null || warbands == null) return;
        foreach (MapWarband warband in warbands)
        {
            if (warband == null || warband.faction != owner || warband.tile != city.tile ||
                warband.isPatrolSquad || warband.isCamp || warband.characters == null) continue;
            foreach (GameCharacter hero in warband.characters)
            {
                if (hero?.equipmentSlots == null) continue;
                for (int slotIndex = 0; slotIndex < hero.equipmentSlots.Count; slotIndex++)
                {
                    UnitEquipmentSlot slot = hero.equipmentSlots[slotIndex];
                    if (slot == null || slot.type == EquipmentType.Unassigned || slot.equippedQuantity > 0 ||
                        IsDuplicateTarget(existing, hero, slotIndex)) continue;
                    GameCharacter capturedHero = hero;
                    int capturedSlot = slotIndex;
                    candidates.Add(new MissionCandidate(MissionType.HeroEquipment,
                        () => CreateHeroMission(city, capturedHero, capturedSlot, day)));
                }
            }
        }
    }

    private MissionInstance CreateCampMission(WorldLocation city, CampInstance camp, int day)
    {
        int rank = camp.definition?.rank ?? 1;
        return new MissionInstance
        {
            id = NextId(), publisher = city, type = MissionType.ClearCamp,
            settlementMode = MissionSettlementMode.AllRequired, state = MissionState.Available,
            title = $"清理{camp.definition?.displayName ?? "野外 Camp"}", targetId = camp.id,
            targetName = camp.definition?.displayName ?? "野外 Camp", targetTile = camp.warband.tile,
            targetCamp = camp, rank = rank, requestedQuantity = 1, createdDay = day,
            expiresDay = day + 9 + Mathf.Clamp(HexDistance(city.tile, camp.warband.tile) / 3, 0, 5),
            reward = new MissionReward
            {
                gold = Mathf.Max(40, rank * 100 + (camp.isElite ? rank * 60 : 0)),
                reputation = rank * (camp.isElite ? 15 : 10), experience = rank * 20
            }
        };
    }

    private MissionInstance CreateTeamMission(WorldLocation city, MapWarband warband, int day)
    {
        int rank = 1;
        foreach (GameUnit unit in warband.members) rank = Mathf.Max(rank, unit?.rank ?? 1);
        return new MissionInstance
        {
            id = NextId(), publisher = city, type = MissionType.ClearTeam,
            settlementMode = MissionSettlementMode.AllRequired, state = MissionState.Available,
            title = $"击败{warband.displayName}", targetId = warband.id, targetName = warband.displayName,
            targetTile = warband.tile, targetWarband = warband, rank = rank, requestedQuantity = 1,
            createdDay = day, expiresDay = day + 7 + Mathf.Clamp(HexDistance(city.tile, warband.tile) / 3, 0, 5),
            reward = new MissionReward
            {
                gold = Mathf.Max(30, rank * 90), reputation = rank * 8, experience = rank * 16
            }
        };
    }

    private MissionInstance CreateGarrisonMission(WorldLocation city, GameUnit unit, int slotIndex,
        int quantity, int day)
    {
        UnitEquipmentSlot slot = unit.equipmentSlots[slotIndex];
        EquipmentDefinition definition = FindEquipment(slot.type, slot.rank, slot.allowedNames);
        int value = definition?.value ?? unit.RecruitmentCost;
        EquipmentQuality baseQuality = (EquipmentQuality)Mathf.Max(
            (int)slot.minimumQuality, (int)slot.fullArmamentQuality);
        EquipmentQuality requiredQuality = EquipmentQualityRules.ClampQuality(
            (EquipmentQuality)((int)baseQuality + random.Next(0, 3)));
        return new MissionInstance
        {
            id = NextId(), publisher = city, type = MissionType.GarrisonEquipment,
            settlementMode = MissionSettlementMode.Proportional, state = MissionState.Available,
            title = $"为{unit.displayName}编队提供装备", targetId = unit.id,
            targetName = unit.displayName, targetTile = city.tile, rank = unit.rank,
            requestedQuantity = quantity, targetUnit = unit, targetSlotIndex = slotIndex,
            equipmentType = slot.type, equipmentCategory = ResolveCategory(definition, slot),
            requestedRank = slot.rank, minimumQuality = requiredQuality,
            requestedQuality = requiredQuality, createdDay = day, expiresDay = day + 7,
            reward = new MissionReward
            {
                gold = Mathf.Max(10, Mathf.RoundToInt(value * quantity * 0.25f)),
                reputation = Mathf.Max(1, Mathf.RoundToInt(value * quantity / 50f)),
                experience = Mathf.Max(1, unit.rank * 10)
            }
        };
    }

    private MissionInstance CreateHeroMission(WorldLocation city, GameCharacter hero, int slotIndex, int day)
    {
        UnitEquipmentSlot slot = hero.equipmentSlots[slotIndex];
        EquipmentQuality requested = RollHeroQuality();
        EquipmentDefinition definition = FindEquipment(slot.type, slot.rank, slot.allowedNames);
        int value = definition?.value ?? 100;
        return new MissionInstance
        {
            id = NextId(), publisher = city, type = MissionType.HeroEquipment,
            settlementMode = MissionSettlementMode.AllRequired, state = MissionState.Available,
            title = $"为英雄{hero.displayName}提供装备", targetId = hero.id,
            targetName = hero.displayName, targetTile = city.tile, rank = hero.rank,
            requestedQuantity = 1, targetHero = hero, targetSlotIndex = slotIndex,
            equipmentType = slot.type, equipmentCategory = ResolveCategory(definition, slot),
            requestedRank = slot.rank,
            minimumQuality = requested, requestedQuality = requested,
            createdDay = day, expiresDay = day + 10,
            reward = new MissionReward
            {
                gold = Mathf.Max(50, Mathf.RoundToInt(value * EquipmentQualityRules.PriceMultiplier(requested) * 0.35f)),
                reputation = Mathf.Max(5, hero.rank * 15), experience = hero.rank * 30
            }
        };
    }

    private EquipmentQuality RollHeroQuality()
    {
        // 优质、精良、史诗、传说、神话；神话权重恰好1%，绝不生成圣灵需求。
        int[] weights = { 52, 30, 12, 5, 1 };
        int roll = random.Next(100);
        for (int i = 0; i < weights.Length; i++)
        {
            roll -= weights[i];
            if (roll < 0) return (EquipmentQuality)((int)EquipmentQuality.Fine + i);
        }
        return EquipmentQuality.Fine;
    }

    private static EquipmentDefinition FindEquipment(EquipmentType type, int rank, List<string> allowedNames)
    {
        EquipmentDefinition fallback = null;
        foreach (EquipmentDefinition definition in EquipmentRegistry.Definitions)
        {
            if (definition == null || definition.type != type || definition.rank != rank) continue;
            if (fallback == null) fallback = definition;
            if (allowedNames == null || allowedNames.Count == 0) return definition;
            foreach (string name in allowedNames)
            {
                if (string.IsNullOrWhiteSpace(name)) continue;
                if (definition.category == name || definition.displayName.Contains(name)) return definition;
            }
        }
        return fallback;
    }

    private static string ResolveCategory(EquipmentDefinition definition, UnitEquipmentSlot slot)
    {
        if (definition != null && !string.IsNullOrWhiteSpace(definition.category)) return definition.category;
        if (slot?.allowedNames != null)
        {
            foreach (string name in slot.allowedNames)
            {
                if (!string.IsNullOrWhiteSpace(name)) return name;
            }
        }
        return string.Empty;
    }

    private static InventoryItem FindEquipmentInventoryItem(InventorySystem inventory, EquipmentItem equipment)
    {
        foreach (InventoryItem item in inventory.GetItems())
        {
            if (item?.equipment == null) continue;
            if (item.equipment.instanceId == equipment.instanceId ||
                (item.equipment.definitionId == equipment.definitionId && item.equipment.quality == equipment.quality))
            {
                return item;
            }
        }
        return null;
    }

    private static void ApplyUnitEquipment(GameUnit unit, int slotIndex, EquipmentItem equipment, int quantity)
    {
        if (unit?.equipmentSlots == null || slotIndex < 0 || slotIndex >= unit.equipmentSlots.Count) return;
        UnitEquipmentSlot slot = unit.equipmentSlots[slotIndex];
        int total = Mathf.Clamp(slot.equippedQuantity + quantity, 0, unit.formationCount);
        float existingTotal = slot.equippedArmamentTotal > 0f
            ? slot.equippedArmamentTotal
            : slot.armamentPercent * Mathf.Max(1, unit.formationCount);
        float addedPerItem = EquipmentQualityRules.CalculateArmamentPercent(
            equipment.rank, equipment.quality, slot.rank, slot.fullArmamentQuality);
        EquipmentItem selected = slot.equippedItem;
        if (selected == null || EquipmentScore(equipment) > EquipmentScore(selected)) selected = equipment.Copy();
        slot.equippedItem = selected;
        slot.equippedQuantity = total;
        slot.equippedArmamentTotal = existingTotal + addedPerItem * quantity;
        slot.CalculateArmamentPercent(selected, unit.formationCount);
    }

    private static void ApplyHeroEquipment(GameCharacter hero, int slotIndex, EquipmentItem equipment)
    {
        if (hero?.equipmentSlots == null || slotIndex < 0 || slotIndex >= hero.equipmentSlots.Count) return;
        UnitEquipmentSlot slot = hero.equipmentSlots[slotIndex];
        slot.equippedItem = equipment.Copy();
        slot.equippedQuantity = 1;
        slot.equippedArmamentTotal = 0f;
        slot.CalculateArmamentPercent(slot.equippedItem, 1);
    }

    private static int EquipmentScore(EquipmentItem item)
    {
        return item == null ? -1 : item.rank * 10 + (int)item.quality;
    }

    private void ExpireMissions(int day)
    {
        for (int i = accepted.Count - 1; i >= 0; i--)
        {
            MissionInstance mission = accepted[i];
            if (mission == null || day <= mission.expiresDay) continue;
            pendingGoldPenalty += Mathf.Max(0, mission.failureGoldPenalty);
            accepted.RemoveAt(i);
        }

        foreach (List<MissionInstance> missions in available.Values)
        {
            missions.RemoveAll(mission => mission == null || day > mission.expiresDay);
        }
    }

    private static void RemoveInvalidMissions(List<MissionInstance> missions)
    {
        missions.RemoveAll(mission => mission == null || mission.state != MissionState.Available);
    }

    private string NextId() => $"mission_{serial++:D5}";

    private static int WeightFor(MissionType type)
    {
        return type switch
        {
            MissionType.ClearCamp => ClearCampWeight,
            MissionType.ClearTeam => ClearTeamWeight,
            MissionType.GarrisonEquipment => GarrisonEquipmentWeight,
            MissionType.HeroEquipment => HeroEquipmentWeight,
            _ => 0
        };
    }

    private static bool IsDuplicateTarget(List<MissionInstance> missions, CampInstance camp)
    {
        foreach (MissionInstance mission in missions)
            if (mission?.targetCamp == camp) return true;
        return false;
    }

    private bool IsCampReserved(CampInstance camp)
    {
        foreach (MissionInstance mission in accepted)
            if (mission?.targetCamp == camp) return true;
        foreach (List<MissionInstance> missions in available.Values)
            foreach (MissionInstance mission in missions)
                if (mission?.targetCamp == camp) return true;
        return false;
    }

    private static bool IsDuplicateTarget(List<MissionInstance> missions, MapWarband warband)
    {
        foreach (MissionInstance mission in missions)
            if (mission?.targetWarband == warband) return true;
        return false;
    }

    private bool IsWarbandReserved(MapWarband warband)
    {
        foreach (MissionInstance mission in accepted)
            if (mission?.targetWarband == warband) return true;
        foreach (List<MissionInstance> missions in available.Values)
            foreach (MissionInstance mission in missions)
                if (mission?.targetWarband == warband) return true;
        return false;
    }

    private static bool IsDuplicateTarget(List<MissionInstance> missions, GameUnit unit, int slot)
    {
        foreach (MissionInstance mission in missions)
            if (mission?.targetUnit == unit && mission.targetSlotIndex == slot) return true;
        return false;
    }

    private static bool IsDuplicateTarget(List<MissionInstance> missions, GameCharacter hero, int slot)
    {
        foreach (MissionInstance mission in missions)
            if (mission?.targetHero == hero && mission.targetSlotIndex == slot) return true;
        return false;
    }

    private static int HexDistance(Vector2Int a, Vector2Int b)
    {
        int dx = b.x - a.x;
        int dy = b.y - a.y;
        return Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
    }

    private readonly struct MissionCandidate
    {
        public readonly MissionType type;
        public readonly Func<MissionInstance> factory;

        public MissionCandidate(MissionType candidateType, Func<MissionInstance> candidateFactory)
        {
            type = candidateType;
            factory = candidateFactory;
        }
    }
}
