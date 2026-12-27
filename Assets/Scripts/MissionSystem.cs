using System;
using System.Collections.Generic;
using UnityEngine;

public enum MissionType
{
    ClearCamp,
    ClearTeam,
    GarrisonEquipment,
    HeroEquipment,
    CraftOrder,
    SiteVisit,
    GuildGather,
    GuildTrade,
    Construction,
    DistrictAid,
    DistrictVictory,
    DistrictHarvest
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
    public WorldLocation targetLocation;
    public string recipeId;
    public CityProject project;
    public bool IsDistrict => type is MissionType.DistrictAid or MissionType.DistrictVictory or MissionType.DistrictHarvest;
    public bool IsDelivery => type is MissionType.GarrisonEquipment or MissionType.HeroEquipment or MissionType.CraftOrder;
    public MissionReward reward = new();
    public int failureGoldPenalty;
    public int abandonGoldPenalty;
    public int createdDay;
    public int expiresDay;

    public bool IsAccepted => state != MissionState.Available;
    public bool IsComplete => submittedQuantity >= requestedQuantity;
    public float CompletionRatio => requestedQuantity <= 0
        ? 1f
        : Mathf.Clamp01(submittedQuantity / (float)requestedQuantity);

    public string TypeLabel => type switch
    {
        MissionType.DistrictAid => "领地 · 支援驻军",
        MissionType.DistrictVictory => "领地 · 清剿威胁",
        MissionType.DistrictHarvest => "领地 · 采集物资",
        MissionType.Construction => "城建官 · 协助建设",
        MissionType.GuildGather => "冒险者公会 · 采集调查",
        MissionType.GuildTrade => "冒险者公会 · 采购委托",
        MissionType.SiteVisit => "领主使者 · 地点委托",
        MissionType.CraftOrder => "军需官 · 打造订单",
        MissionType.ClearCamp => "守备官 · 清理营地",
        MissionType.ClearTeam => "守备官 · 清理野外战队",
        MissionType.GarrisonEquipment => "交付驻军装备",
        MissionType.HeroEquipment => "交付英雄装备",
        _ => "任务"
    };

    public string ProgressLabel => project != null ? (project.Building ? "施工中，完工自动结算" :
        project.accepted ? "等待交付建材" : "等待接取") : IsDelivery || type is MissionType.GuildGather or MissionType.GuildTrade
        ? $"进度：{submittedQuantity}/{requestedQuantity}"
        : IsComplete ? "目标已完成" : "目标未完成";

    public string RequirementLabel
    {
        get
        {
            if (type == MissionType.Construction)
                return project.Building ? $"建材已交付，施工共需 {project.durationDays:0.##} 天，完工自动结算。" :
                    $"本城出资 {project.Fee} 金币，自备建材开工，基础工期 {project.Duration} 天\n{project.Requirements}";
            if (IsDistrict || type is MissionType.GuildGather or MissionType.GuildTrade) return targetName;
            if (type == MissionType.CraftOrder)
                return $"亲手打造 {requestedRank}阶「{targetName}」×{requestedQuantity}，至少{EquipmentQualityRules.Label(minimumQuality)}品质";
            if (IsDelivery)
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
    public const int ClearCampWeight = 45;
    public const int ClearTeamWeight = 15;
    public const int GarrisonEquipmentWeight = 35;
    public const int HeroEquipmentWeight = 15;
    public const int MissionsPerCity = 8;
    private const int OpeningMissions = 3;

    private readonly GeneratedWorld world;
    private readonly List<MapWarband> warbands;
    private readonly CampManager campManager;
    private readonly System.Random random;
    private readonly Dictionary<WorldLocation, List<MissionInstance>> available = new();
    private readonly List<MissionInstance> accepted = new();
    private readonly HashSet<CampInstance> playerEngagedCamps = new();
    private readonly HashSet<MapWarband> playerEngagedWarbands = new();
    private int lastProcessedDay = -1;
    internal Func<WorldLocation, int> localTier;
    private int Tier(WorldLocation city) => Mathf.Clamp(localTier?.Invoke(city) ?? 1, 1, 7);
    private readonly bool openingBoard;
    private bool Opening => openingBoard && lastProcessedDay == 0;
    private int nextRefreshDay;
    private int serial;
    private int pendingGoldPenalty;

    public MissionManager(GeneratedWorld generatedWorld, List<MapWarband> mapWarbands,
        CampManager camps, int seed, int currentDay = 0,
        Func<WorldLocation, int> cityTier = null, bool openingBoard = true)
    {
        this.openingBoard = openingBoard;
        localTier = cityTier;
        world = generatedWorld;
        warbands = mapWarbands;
        campManager = camps;
        random = new System.Random(seed ^ unchecked((int)0x39a7f121));
        lastProcessedDay = currentDay;
        RefreshAll(currentDay);
        nextRefreshDay = currentDay + RollRefreshInterval();
    }

    public IReadOnlyList<MissionInstance> Accepted => accepted;

    internal void RetireTutorialOrder(MissionInstance order) => WithdrawOrder(order);

    internal void WithdrawOrder(MissionInstance order)
    {
        if (order == null) return;
        accepted.Remove(order);
        foreach (var list in available.Values) list.Remove(order);
    }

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

    internal MissionInstance DistrictOrderFor(WorldLocation city, string target, bool acceptedOnly)
    {
        bool Match(MissionInstance m) => m.IsDistrict && m.publisher == city && !m.IsComplete && m.targetId == target;
        var active = accepted.Find(Match);
        return active != null || acceptedOnly || !available.TryGetValue(city, out var offers)
            ? active : offers.Find(Match);
    }

    public void ProcessThroughDay(int currentDay)
    {
        if (currentDay < lastProcessedDay) return;
        while (lastProcessedDay < currentDay)
        {
            lastProcessedDay++;
            offered.Clear();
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
        if (mission.IsDistrict) return mission.publisher != null && !string.IsNullOrEmpty(mission.targetId);
        if (mission.type == MissionType.Construction)
            return mission.project != null && mission.publisher.project == mission.project &&
                (!mission.project.Building || mission.project.accepted && mission.IsAccepted);
        if (mission.type is MissionType.GuildGather or MissionType.GuildTrade)
            return mission.publisher != null && CityBuilding.Has(mission.publisher, CityBuildingKind.Guild);
        if (mission.type == MissionType.CraftOrder) return EquipmentRegistry.Find(mission.recipeId) != null;
        if (mission.type == MissionType.SiteVisit)
        {
            var site = mission.targetLocation?.site;
            if (site == null || !world.locations.Contains(mission.targetLocation)) return false;
            if (site.kind == SiteKind.Dungeon) return site.CanProgress || site.DungeonBattle != null;
            if (site.IsRecruitment) return site.AvailableRecruits > 0;
            return site.Permanent || site.BuysItems || site.offers.Exists(offer => !offer.sold);
        }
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
            return mission.targetCamp.warband.CanFight;
        }

        if (mission.type == MissionType.ClearTeam)
        {
            if (mission.targetWarband == null) return false;
            if (string.IsNullOrWhiteSpace(mission.targetId) || mission.targetWarband.id != mission.targetId)
                return false;
            if (playerEngagedWarbands.Contains(mission.targetWarband)) return true;
            if (warbands == null || !warbands.Contains(mission.targetWarband)) return false;
            mission.targetTile = mission.targetWarband.tile;
            return mission.targetWarband.CanFight;
        }

        if (mission.type == MissionType.GarrisonEquipment)
        {
            var unit = mission.targetUnit;
            return unit?.equipmentSlots != null && mission.targetSlotIndex >= 0 &&
                mission.targetSlotIndex < unit.equipmentSlots.Count &&
                unit.equipmentSlots[mission.targetSlotIndex].Remaining(unit.formationCount) >=
                    mission.requestedQuantity - mission.submittedQuantity;
        }

        return mission.type == MissionType.HeroEquipment && mission.targetHero != null &&
               mission.targetHero.equipmentSlots != null && mission.targetSlotIndex >= 0 &&
               mission.targetSlotIndex < mission.targetHero.equipmentSlots.Count &&
               mission.targetHero.equipmentSlots[mission.targetSlotIndex].equippedQuantity == 0;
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
        if (accepted.Count >= 8 || !IsTargetValid(mission)) return false;
        if (mission.targetLocation != null && accepted.Exists(m => m.targetLocation == mission.targetLocation))
            return false;
        int cityCount = 0;
        foreach (MissionInstance active in accepted)
        {
            if (active?.publisher == mission.publisher) cityCount++;
        }
        if (cityCount >= 4) return false;
        List<MissionInstance> list = GetAvailable(mission.publisher);
        if (!list.Remove(mission)) return false;
        mission.state = MissionState.Accepted;
        if (mission.project != null)
        {
            mission.project.accepted = true;
            mission.expiresDay = Math.Max(mission.expiresDay, lastProcessedDay + 12);
        }
        accepted.Add(mission);
        if (mission.targetLocation != null)
            foreach (var other in available.Values) other.RemoveAll(m => m.targetLocation == mission.targetLocation);
        return true;
    }

    public bool Abandon(MissionInstance mission, out MissionReward penalty)
    {
        penalty = null;
        if (mission == null || mission.project?.Building == true || !accepted.Remove(mission)) return false;
        if (mission.project != null)
        {
            mission.project.accepted = false;
            mission.project.deadline = -1;
        }
        penalty = new MissionReward { gold = Mathf.Max(0, mission.abandonGoldPenalty) };
        return true;
    }

    internal static bool MatchesDelivery(MissionInstance mission, EquipmentItem gear)
    {
        if (gear == null || gear.isLocked || gear.isBroken || !mission.IsDelivery) return false;
        var slots = mission.targetUnit?.equipmentSlots ?? mission.targetHero?.equipmentSlots;
        if (slots != null && (mission.targetSlotIndex < 0 || mission.targetSlotIndex >= slots.Count ||
            !slots[mission.targetSlotIndex].Accepts(gear))) return false;
        if (mission.type == MissionType.CraftOrder && (!gear.playerCrafted || gear.definitionId != mission.recipeId))
            return false;
        return gear.type == mission.equipmentType && gear.rank == mission.requestedRank &&
            gear.quality >= mission.minimumQuality && (string.IsNullOrWhiteSpace(mission.equipmentCategory) ||
            gear.category == mission.equipmentCategory);
    }

    public bool SubmitEquipment(MissionInstance mission, EquipmentItem equipment, int quantity,
        InventorySystem inventory, out string message)
    {
        message = string.Empty;
        if (mission == null || !mission.IsDelivery || equipment == null || inventory == null ||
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

        if (mission.type == MissionType.CraftOrder && (!equipment.playerCrafted || equipment.definitionId != mission.recipeId))
        {
            message = "请交付由玩家工坊打造的指定装备。";
            return false;
        }
        if (!MatchesDelivery(mission, equipment))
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

        equipment = inventoryItem.equipment;
        if (!MatchesDelivery(mission, equipment))
        {
            message = "背包中的装备不符合任务要求。";
            return false;
        }
        if (!IsTargetValid(mission))
        {
            message = "任务目标已经失效。";
            return false;
        }
        if (mission.targetUnit != null)
        {
            var slot = mission.targetUnit.equipmentSlots[mission.targetSlotIndex];
            if (!slot.Accepts(equipment) || slot.Remaining(mission.targetUnit.formationCount) < quantity)
            {
                message = "驻军栏位无法接收这批装备。";
                return false;
            }
        }
        if (mission.targetHero != null)
        {
            var slot = mission.targetHero.equipmentSlots[mission.targetSlotIndex];
            if (!slot.Accepts(equipment) || slot.equippedQuantity > 0)
            {
                message = "英雄栏位无法接收该装备。";
                return false;
            }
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
        else if (mission.type != MissionType.CraftOrder)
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
        return mission.IsComplete;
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
            message = "该任务必须全部完成后才能结算。";
            return false;
        }

        reward = mission.reward;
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
                if (mission.expiresDay == camp.ExpiresDay - 1)
                    mission.expiresDay = Mathf.Max(mission.expiresDay, lastProcessedDay + 5);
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
        missions.RemoveAll(mission => mission == null || (mission.state == MissionState.Available && !mission.IsDistrict && mission.project == null && mission.expiresDay != int.MaxValue));
        if (localTier != null)
        {
            int tier = Tier(city);
            var recipe = EconomyRules.OrderRecipe(tier);
            if (!ProceduralWorldGenerator.HasDistricts(world) && recipe != null && !accepted.Exists(m => m.publisher == city && m.type == MissionType.CraftOrder))
            {
                int batch = Mathf.Max(3, 6 - tier / 2);
                EquipmentQuality quality = tier <= 2 ? EquipmentQuality.Poor : tier <= 5 ? EquipmentQuality.Qualified : EquipmentQuality.Fine;
                missions.Add(new MissionInstance
                {
                    id = NextId(), publisher = city, type = MissionType.CraftOrder, rank = tier,
                    title = $"军需官征订「{recipe.displayName}」", targetName = recipe.displayName,
                    recipeId = recipe.id, equipmentType = recipe.type, equipmentCategory = recipe.category,
                    requestedRank = tier, minimumQuality = quality, requestedQuality = quality,
                    requestedQuantity = batch, settlementMode = MissionSettlementMode.AllRequired,
                    createdDay = currentDay, expiresDay = currentDay + 10 + tier * 2 + batch,
                    reward = new MissionReward { gold = batch * Mathf.Max(EconomyRules.RewardValue(tier),
                        Mathf.RoundToInt(recipe.value * 1.85f)), reputation = 20 * tier, experience = 48 * tier }
                });
            }
            AddSiteOrders(city, currentDay, missions);
        }
        // 附近存在适级营地时保留一个清剿任务，其余位置按权重补齐。
        if (localTier != null)
        {
            var camps = new List<MissionCandidate>();
            AddCampCandidates(city, currentDay, missions, camps);
            if (camps.Count > 0) missions.Add(camps[random.Next(camps.Count)].factory());
        }
        int attempts = 0;
        int capacity = Opening ? OpeningMissions : MissionsPerCity + (missions.Exists(m => m.project != null) ? 1 : 0);
        while (missions.Count < capacity && attempts++ < MissionsPerCity * 8)
        {
            MissionInstance mission = CreateWeightedMission(city, currentDay, missions);
            if (mission == null) break;
            missions.Add(mission);
        }
        AddGuildOrders(city, currentDay);
    }

    public void PublishProject(CityProject project, int day, int duration)
    {
        if (!available.ContainsKey(project.city)) return;
        var mission = new MissionInstance
        {
            id = NextId(), publisher = project.city, project = project, type = MissionType.Construction,
            rank = project.Rank, title = project.Title, requestedQuantity = 1, targetTile = project.Tile,
            createdDay = day, expiresDay = day + duration, settlementMode = MissionSettlementMode.AllRequired,
            reward = new MissionReward { gold = project.Reward, reputation = 8 * project.Rank, experience = 16 * project.Rank }
        };
        if (project.accepted)
        {
            mission.state = MissionState.Accepted;
            accepted.Add(mission);
        }
        else PostPriorityOrder(mission);
    }

    // 教学与建设招标也计入开局名额。只替换尚未接取的普通委托，优先替换同类。
    public void PostPriorityOrder(MissionInstance order)
    {
        var list = available[order.publisher];
        if (Opening && list.Count >= OpeningMissions)
        {
            bool Ordinary(MissionInstance m) => !m.IsDistrict && m.project == null && m.expiresDay != int.MaxValue;
            int replace = list.FindLastIndex(m => Ordinary(m) && m.type == order.type);
            if (replace < 0) replace = list.FindLastIndex(Ordinary);
            if (replace >= 0) list.RemoveAt(replace);
        }
        list.Insert(0, order);
    }

    public void AddGuildOrders(WorldLocation city, int day)
    {
        if (!CityBuilding.Has(city, CityBuildingKind.Guild) || !available.TryGetValue(city, out var list)) return;
        int rank = Tier(city);
        void Add(MissionType type, string title, string detail, int count)
        {
            if (list.Exists(m => m.type == type) || accepted.Exists(m => m.publisher == city && m.type == type)) return;
            var order = new MissionInstance
            {
                id = NextId(), publisher = city, type = type, rank = rank,
                title = title, targetName = detail, requestedQuantity = count,
                settlementMode = MissionSettlementMode.AllRequired, createdDay = day, expiresDay = day + 14,
                reward = new MissionReward { gold = 2 * EconomyRules.RewardValue(rank), reputation = rank * 4, experience = rank * 8 }
            };
            if (Opening) PostPriorityOrder(order);
            else list.Add(order);
        }
        if (!ProceduralWorldGenerator.HasDistricts(world)) Add(MissionType.GuildGather, "公会 · 野外采样", "在任意采集点成功采集 3 次", 3);
        Add(MissionType.GuildTrade, "公会 · 补充物资", "在本城交易区购买 2 批基础材料", 2);
    }

    public void GuildProgress(MissionType type, WorldLocation city = null)
    {
        foreach (var m in accepted)
        {
            if (m.state != MissionState.Accepted || m.type != type) continue;
            if (type == MissionType.GuildTrade && city != m.publisher) continue;
            if (++m.submittedQuantity >= m.requestedQuantity) m.state = MissionState.ReadyToTurnIn;
        }
    }

    private void AddSiteOrders(WorldLocation city, int day, List<MissionInstance> missions)
    {
        var options = new List<WorldLocation>();
        foreach (var location in world.locations)
        {
            var site = location?.site;
            if (site == null || (!site.IsYield && !site.IsMerchant && !site.IsRecruitment && site.kind != SiteKind.Dungeon) ||
                HexDistance(city.tile, location.tile) > 16 ||
                site.Expires <= day + 1 || site.ReadyAt > day + 5 && site.Permanent && !site.IsRecruitment ||
                site.IsRecruitment && site.AvailableRecruits == 0 ||
                site.kind == SiteKind.Dungeon && !site.CanProgress ||
                accepted.Exists(m => m.targetLocation == location)) continue;
            if (!site.Permanent && !site.IsRecruitment && site.kind != SiteKind.Dungeon &&
                !site.BuysItems && !site.offers.Exists(offer => !offer.sold)) continue;
            options.Add(location);
        }

        int tier = Tier(city);
        for (int n = 0; n < (Opening ? 1 : 2) && options.Count > 0; n++)
        {
            int index = random.Next(options.Count);
            var location = options[index];
            options.RemoveAt(index);
            var site = location.site;
            bool dungeon = site.kind == SiteKind.Dungeon;
            string action = dungeon ? "攻克一层" : site.IsRecruitment ? "招募一队" :
                site.Permanent ? "领取产出" : "完成一次交易";
            int rank = dungeon ? site.DungeonRank : tier;
            missions.Add(new MissionInstance
            {
                id = NextId(), publisher = city, type = MissionType.SiteVisit,
                targetLocation = location, targetTile = location.tile, targetName = location.name,
                title = $"{site.Name} · {action}", rank = rank, requestedQuantity = 1,
                settlementMode = MissionSettlementMode.AllRequired, createdDay = day,
                expiresDay = Mathf.Min(day + 10, site.Expires - 1),
                reward = new MissionReward { gold = 2 * EconomyRules.RewardValue(rank) * (dungeon ? 2 : 1),
                    reputation = rank * (dungeon ? 12 : 4), experience = rank * (dungeon ? 24 : 8) }
            });
        }
    }

    public void NotifySiteAction(AdventureSite site)
    {
        if (site == null) return;
        foreach (var mission in accepted)
        {
            if (mission.state != MissionState.Accepted || mission.targetLocation?.site != site) continue;
            mission.submittedQuantity = 1;
            mission.state = MissionState.ReadyToTurnIn;
            mission.expiresDay = Mathf.Max(mission.expiresDay, lastProcessedDay + 5);
        }
    }

    public bool HasOrder(GameUnit unit) => accepted.Exists(m => m.targetUnit == unit);

    public bool Reserved(GameUnit unit, GameCharacter hero, int slot) =>
        accepted.Exists(m => (unit != null ? m.targetUnit == unit : m.targetHero == hero) && m.targetSlotIndex == slot) ||
        offered.Contains((unit, hero, slot));

    // 本轮刚发出的采购单，自动采购不能立即填满同一栏位。
    private readonly HashSet<(GameUnit, GameCharacter, int)> offered = new();

    internal void RetirePurchases()
    {
        foreach(var list in available.Values)
            list.RemoveAll(m=>m.state==MissionState.Available && m.IsDelivery);
    }

    public void OfferEquipment(WorldLocation city, int day)
    {
        if (ProceduralWorldGenerator.HasDistricts(world) || !available.TryGetValue(city, out var list) ||
            list.Exists(m => m.type is MissionType.GarrisonEquipment or MissionType.HeroEquipment)) return;
        var options = new List<MissionCandidate>();
        AddGarrisonCandidates(city, day, list, options);
        AddHeroCandidates(city, day, list, options);
        if (options.Count == 0) return;
        var order = options[random.Next(options.Count)].factory();
        offered.Add((order.targetUnit, order.targetHero, order.targetSlotIndex));
        list.Add(order);
    }

    public void LostTarget(GameUnit unit, GameCharacter hero)
    {
        bool Lost(MissionInstance m) => m.state != MissionState.ReadyToTurnIn &&
            (unit != null ? m.targetUnit == unit : hero != null && m.targetHero == hero);
        accepted.RemoveAll(Lost);
        foreach (var list in available.Values) list.RemoveAll(Lost);
    }

    private MissionInstance CreateWeightedMission(WorldLocation city, int currentDay,
        List<MissionInstance> existing)
    {
        var candidates = new List<MissionCandidate>();
        AddCampCandidates(city, currentDay, existing, candidates);
        AddTeamCandidates(city, currentDay, existing, candidates);
        if (!ProceduralWorldGenerator.HasDistricts(world))
        {
            AddGarrisonCandidates(city, currentDay, existing, candidates);
            AddHeroCandidates(city, currentDay, existing, candidates);
        }
        if (candidates.Count == 0) return null;

        var availableTypes = new List<MissionType>();
        foreach (MissionCandidate candidate in candidates)
        {
            if (!availableTypes.Contains(candidate.type)) availableTypes.Add(candidate.type);
        }

        var style = FactionRegistry.Find(city.ownerFactionId)?.style ?? NpcStyle.Balanced;
        int totalWeight = 0;
        foreach (MissionType type in availableTypes) totalWeight += WeightFor(type) * NpcPolicy.OrderWeight(style, type);
        if (totalWeight <= 0) return null;
        int roll = random.Next(totalWeight);
        MissionType selectedType = availableTypes[0];
        foreach (MissionType type in availableTypes)
        {
            roll -= WeightFor(type) * NpcPolicy.OrderWeight(style, type);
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
        int tier = Tier(city);
        foreach (CampInstance camp in campManager.Camps)
        {
            if (camp?.warband == null || camp.ExpiresDay <= day + 1 || !camp.warband.CanFight ||
                !warbands.Contains(camp.warband) || IsDuplicateTarget(existing, camp) || IsCampReserved(camp)) continue;
            if (HexDistance(city.tile, camp.warband.tile) > 16) continue;
            if (localTier != null && Mathf.Abs(camp.definition.rank - tier) > 1) continue;
            CampInstance captured = camp;
            candidates.Add(new MissionCandidate(MissionType.ClearCamp,
                () => CreateCampMission(city, captured, day)));
        }
    }

    private void AddTeamCandidates(WorldLocation city, int day, List<MissionInstance> existing,
        List<MissionCandidate> candidates)
    {
        if (warbands == null) return;
        int tier = Tier(city);
        foreach (MapWarband warband in warbands)
        {
            if (warband == null || GuildHunt.Private(warband) || warband.isCamp || warband.isPatrolSquad || warband.isGarrison ||
                warband.faction == null || !warband.faction.IsEnemy(FactionRegistry.PlayerFactionId) || IsDuplicateTarget(existing, warband) ||
                IsWarbandReserved(warband) || !warband.CanFight) continue;
            if (HexDistance(city.tile, warband.tile) > 16) continue;
            if (localTier != null && warband.Members.Count > 0)
            {
                int peak = 1;
                foreach (var member in warband.Members) peak = Mathf.Max(peak, member.rank);
                if (Mathf.Abs(peak - tier) > 1) continue;
            }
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
        int tier = Tier(city);
        foreach (MapWarband warband in warbands)
        {
            if (warband == null || warband.faction != owner || (warband.isFieldArmy ? warband.homeLocation != city : warband.tile != city.tile) ||
                warband.isPatrolSquad || warband.isCamp) continue;
            foreach (GameUnit unit in warband.Members)
            {
                if (unit?.equipmentSlots == null || unit.formationCount <= 0) continue;
                for (int slotIndex = 0; slotIndex < unit.equipmentSlots.Count; slotIndex++)
                {
                    UnitEquipmentSlot slot = unit.equipmentSlots[slotIndex];
                    if (slot == null || slot.type == EquipmentType.Unassigned) continue;
                    if (localTier != null && (slot.rank > tier || slot.rank < tier - 1)) continue;
                    int missing = Mathf.Max(0, unit.formationCount - slot.equippedQuantity);
                    if (localTier != null) missing = Mathf.Min(missing, Mathf.Max(4, 8 - tier));
                    if (missing < 3) continue;
                    if (IsDuplicateTarget(existing, unit, slotIndex) ||
                        IsDuplicateTarget(accepted, unit, slotIndex)) continue;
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
        int tier = Tier(city);
        foreach (MapWarband warband in warbands)
        {
            if (warband == null || warband.faction != owner || (warband.isFieldArmy ? warband.homeLocation != city : warband.tile != city.tile) ||
                warband.isPatrolSquad || warband.isCamp) continue;
            foreach (GameCharacter hero in warband.Characters)
            {
                if (hero?.Role != CharacterRole.Hero || hero.equipmentSlots == null) continue;
                for (int slotIndex = 0; slotIndex < hero.equipmentSlots.Count; slotIndex++)
                {
                    UnitEquipmentSlot slot = hero.equipmentSlots[slotIndex];
                    if (slot == null || slot.rank < 2 || slot.type == EquipmentType.Unassigned || slot.equippedQuantity > 0 ||
                        IsDuplicateTarget(existing, hero, slotIndex) || IsDuplicateTarget(accepted, hero, slotIndex)) continue;
                    if (localTier != null && (slot.rank > tier || slot.rank < tier - 1)) continue;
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
            expiresDay = Mathf.Min(camp.ExpiresDay - 1,
                day + 9 + Mathf.Clamp(HexDistance(city.tile, camp.warband.tile) / 3, 0, 5)),
            reward = new MissionReward
            {
                gold = 2 * EconomyRules.RewardValue(rank) * (camp.isElite ? 3 : 2),
                reputation = rank * (camp.isElite ? 15 : 10), experience = rank * 20
            }
        };
    }

    private MissionInstance CreateTeamMission(WorldLocation city, MapWarband warband, int day)
    {
        int rank = 1;
        foreach (GameUnit unit in warband.Members) rank = Mathf.Max(rank, unit?.rank ?? 1);
        return new MissionInstance
        {
            id = NextId(), publisher = city, type = MissionType.ClearTeam,
            settlementMode = MissionSettlementMode.AllRequired, state = MissionState.Available,
            title = $"击败{warband.displayName}", targetId = warband.id, targetName = warband.displayName,
            targetTile = warband.tile, targetWarband = warband, rank = rank, requestedQuantity = 1,
            createdDay = day, expiresDay = day + 7 + Mathf.Clamp(HexDistance(city.tile, warband.tile) / 3, 0, 5),
            reward = new MissionReward
            {
                gold = 4 * EconomyRules.RewardValue(rank), reputation = rank * 8, experience = rank * 16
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
        if (localTier != null)
            requiredQuality = (EquipmentQuality)Mathf.Max((int)slot.minimumQuality,
                Mathf.Min((int)requiredQuality, 1 + Tier(city) / 2));
        return new MissionInstance
        {
            id = NextId(), publisher = city, type = MissionType.GarrisonEquipment,
            settlementMode = MissionSettlementMode.AllRequired, state = MissionState.Available,
            title = $"为{unit.displayName}编队提供装备", targetId = unit.id,
            targetName = unit.displayName, targetTile = city.tile, rank = unit.rank,
            requestedQuantity = quantity, targetUnit = unit, targetSlotIndex = slotIndex,
            equipmentType = slot.type, equipmentCategory = ResolveCategory(definition, slot),
            requestedRank = slot.rank, minimumQuality = requiredQuality,
            requestedQuality = requiredQuality, createdDay = day, expiresDay = day + 7,
            reward = new MissionReward
            {
                gold = Mathf.Max(EconomyRules.RewardValue(slot.rank) * quantity, Mathf.RoundToInt(value * quantity * 1.85f)),
                reputation = Mathf.Max(1, Mathf.RoundToInt(value * quantity / 25f)),
                experience = Mathf.Max(1, unit.rank * 10 * quantity)
            }
        };
    }

    private MissionInstance CreateHeroMission(WorldLocation city, GameCharacter hero, int slotIndex, int day)
    {
        UnitEquipmentSlot slot = hero.equipmentSlots[slotIndex];
        EquipmentQuality requested = localTier == null ? RollHeroQuality() :
            (EquipmentQuality)Mathf.Max((int)slot.minimumQuality, 1 + Tier(city) / 2);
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
                gold = Mathf.Max(3 * EconomyRules.RewardValue(slot.rank), Mathf.RoundToInt(value * EquipmentQualityRules.PriceMultiplier(requested) * 2f)),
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

    internal static EquipmentDefinition FindEquipment(EquipmentType type, int rank, List<string> allowedNames)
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
                if (definition.category == name) return definition;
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
            if (ReferenceEquals(item.equipment, equipment) ||
                (!string.IsNullOrEmpty(equipment.instanceId) && item.equipment.instanceId == equipment.instanceId))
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
        slot?.AddEquipmentStack(equipment, quantity, unit.formationCount);
    }

    private static void ApplyHeroEquipment(GameCharacter hero, int slotIndex, EquipmentItem equipment)
    {
        if (hero?.equipmentSlots == null || slotIndex < 0 || slotIndex >= hero.equipmentSlots.Count) return;
        UnitEquipmentSlot slot = hero.equipmentSlots[slotIndex];
        slot?.SetEquipmentStack(equipment.Copy(), 1, 1);
    }

    private void ExpireMissions(int day)
    {
        for (int i = accepted.Count - 1; i >= 0; i--)
        {
            MissionInstance mission = accepted[i];
            if (mission == null || day <= mission.expiresDay || mission.project?.Building == true) continue;
            // 战斗跨过营地到期日时保留本次结算，不因自然撤离处罚玩家。
            if (mission.type == MissionType.ClearCamp && mission.state == MissionState.Accepted &&
                mission.targetCamp != null && day >= mission.targetCamp.ExpiresDay)
            {
                if (playerEngagedCamps.Contains(mission.targetCamp)) continue;
                accepted.RemoveAt(i);
                continue;
            }
            if (mission.project != null)
            {
                mission.project.accepted = false;
                mission.project.deadline = -1;
            }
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
