using System;
using System.Collections.Generic;
using UnityEngine;

public enum EquipmentQuality
{
    Damaged = 0,
    Poor = 1,
    Qualified = 2,
    Fine = 3,
    Excellent = 4,
    Epic = 5,
    Legendary = 6,
    Mythic = 7,
    Holy = 8
}

public enum EquipmentProcessingOption
{
    None = 0,
    Polish = 1,
    Socket = 2,
    Engrave = 3,
    GemCraft = 4,
    Enchant = 5,
    RemoveGem = 6
}

public static class EquipmentProcessingRules
{
    public const int DefaultProcessingPoints = 0;
    public const float Chance = 0.5f; // 凹槽升级的基础概率
    public const EquipmentQuality PolishLimit = EquipmentQuality.Excellent;
    public static EquipmentQuality LimitFor(GameCharacter worker) => worker?.master==ArtisanMaster.Bruen ? EquipmentQuality.Epic : PolishLimit;
    public static int PolishPercent(GameCharacter worker, EquipmentQuality quality)
    {
        int chance = quality switch
        {
            EquipmentQuality.Damaged => 80,
            EquipmentQuality.Poor => 65,
            EquipmentQuality.Qualified => 45,
            EquipmentQuality.Fine => 25,
            EquipmentQuality.Excellent when worker?.master==ArtisanMaster.Bruen => 8,
            _ => 0
        };
        if (chance == 0 || worker == null) return 0;
        var nodes = ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing)
            .branches.Find(b => b.id == "craftsmanship").nodes;
        for (int i = nodes.Count - 1; i >= 0; i--)
            if (worker.GetSkillLevel(nodes[i].id, SkillType.Production) > 0)
                return chance + 2 * i + (worker.master==ArtisanMaster.Bruen ? 7 : 0)
                    + ArtisanGrowth.PolishPerLevel * ArtisanGrowth.Skill(worker, ArtisanGrowth.Polish);
        return 0;
    }

    public const float InitialSocketChance = 0.25f;
    public const float SocketingDurationSeconds = 10f;
    public const int MaxSocketLevel = 5;
    // 符文槽上限为7；魔力值上限为20。
    public const int MaxRuneSlotCount = 7;
    public const int MaxMagicValue = 20;
    // 刻印随机收益区间（含端点）。
    public const int EngraveMinMagic = 1;
    public const int EngraveMaxMagic = 5;
    public static int RuneSlots(int rank, BlueprintTraits traits) =>
        Mathf.Min(MaxRuneSlotCount, EquipmentQualityRules.ClampRank(rank) + 1 + (traits.Level(BlueprintTrait.魔法) >= 0 ? 1 : 0));

    public static int RollInitialSocketLevel()
    {
        return UnityEngine.Random.value < InitialSocketChance ? 1 : 0;
    }

    public static int RollInitialProcessingPoints()
    {
        // The generation hook is kept separate so a random range can replace
        // the temporary fixed value without changing equipment construction.
        return DefaultProcessingPoints;
    }

    public static string Label(EquipmentProcessingOption option)
    {
        return option switch
        {
            EquipmentProcessingOption.Polish => "精锻",
            EquipmentProcessingOption.Socket => "凹槽升级",
            EquipmentProcessingOption.Engrave => "刻印",
            EquipmentProcessingOption.GemCraft => "宝石加工",
            EquipmentProcessingOption.Enchant => "附魔",
            EquipmentProcessingOption.RemoveGem => "拆下宝石",
            _ => "加工"
        };
    }
}

public sealed class EquipmentRefinementRequirement
{
    public ProcessingSupplyKind kind;
    public int level;
    public int amount;

    public string ItemId => ProcessingSupplyRules.ItemId(kind, level);
    public string DisplayName => ItemRegistry.Find(ItemId)?.displayName ??
        $"{level}级{ProcessingSupplyRules.KindLabel(kind)}";

    public EquipmentRefinementRequirement(ProcessingSupplyKind supplyKind, int supplyLevel)
    {
        kind = supplyKind;
        level = Mathf.Clamp(supplyLevel, ProcessingSupplyRules.MinLevel,
            ProcessingSupplyRules.MaxLevel);
        amount = 1;
    }
}

/// <summary>按装备类型和位阶生成精锻时固定消耗的加工道具。</summary>
public static class EquipmentRefinementRules
{
    private static readonly Dictionary<string,
        (ProcessingSupplyKind primary, ProcessingSupplyKind secondary)> suppliesByCategory = new()
    {
        { "匕首", (ProcessingSupplyKind.Whetstone, ProcessingSupplyKind.BladeOil) },
        { "剑", (ProcessingSupplyKind.Whetstone, ProcessingSupplyKind.TemperingGrease) },
        { "战斧", (ProcessingSupplyKind.Whetstone, ProcessingSupplyKind.Charcoal) },
        { "战锤", (ProcessingSupplyKind.TemperingGrease, ProcessingSupplyKind.Charcoal) },
        { "长矛", (ProcessingSupplyKind.Whetstone, ProcessingSupplyKind.Beeswax) },
        { "弓", (ProcessingSupplyKind.Sandpaper, ProcessingSupplyKind.Beeswax) },
        { "弩", (ProcessingSupplyKind.BladeOil, ProcessingSupplyKind.Sandpaper) },
        { "火枪", (ProcessingSupplyKind.BladeOil, ProcessingSupplyKind.PicklingSolution) },
        { "大炮", (ProcessingSupplyKind.Charcoal, ProcessingSupplyKind.PicklingSolution) },
        { "法杖", (ProcessingSupplyKind.Sandpaper, ProcessingSupplyKind.Beeswax) },
        { "战兽爪牙", (ProcessingSupplyKind.BladeOil, ProcessingSupplyKind.Whetstone) },
        { "帽子", (ProcessingSupplyKind.Beeswax, ProcessingSupplyKind.Sandpaper) },
        { "头盔", (ProcessingSupplyKind.TemperingGrease, ProcessingSupplyKind.PicklingSolution) },
        { "法袍", (ProcessingSupplyKind.Beeswax, ProcessingSupplyKind.Borax) },
        { "皮甲", (ProcessingSupplyKind.Beeswax, ProcessingSupplyKind.Sandpaper) },
        { "铠甲", (ProcessingSupplyKind.TemperingGrease, ProcessingSupplyKind.Borax) },
        { "装甲", (ProcessingSupplyKind.PicklingSolution, ProcessingSupplyKind.Charcoal) },
        { "鞋子", (ProcessingSupplyKind.Beeswax, ProcessingSupplyKind.Sandpaper) },
        { "战靴", (ProcessingSupplyKind.BladeOil, ProcessingSupplyKind.Beeswax) },
        { "手套", (ProcessingSupplyKind.Beeswax, ProcessingSupplyKind.BladeOil) },
        { "护手", (ProcessingSupplyKind.TemperingGrease, ProcessingSupplyKind.Borax) },
        { "战兽护甲", (ProcessingSupplyKind.Beeswax, ProcessingSupplyKind.BladeOil) },
        { "盾牌", (ProcessingSupplyKind.Sandpaper, ProcessingSupplyKind.BladeOil) },
        { "强化石", (ProcessingSupplyKind.Sandpaper, ProcessingSupplyKind.Borax) },
        { "护身符", (ProcessingSupplyKind.Sandpaper, ProcessingSupplyKind.Beeswax) },
        { "戒指", (ProcessingSupplyKind.Borax, ProcessingSupplyKind.PicklingSolution) },
        { "技能卷轴", (ProcessingSupplyKind.Charcoal, ProcessingSupplyKind.Beeswax) },
        { "药剂", (ProcessingSupplyKind.Charcoal, ProcessingSupplyKind.PicklingSolution) },
        { "科学部件", (ProcessingSupplyKind.PicklingSolution, ProcessingSupplyKind.Borax) }
    };

    public static IReadOnlyList<EquipmentRefinementRequirement> GetRequirements(
        EquipmentItem equipment)
    {
        if (equipment == null) return Array.Empty<EquipmentRefinementRequirement>();
        return GetRequirements(equipment.category, equipment.type, equipment.rank,equipment.quality==EquipmentQuality.Excellent);
    }

    public static IReadOnlyList<EquipmentRefinementRequirement> GetRequirements(
        string category, EquipmentType type, int equipmentRank,bool epic=false)
    {
        var pair = GetSupplyPair(category, type);
        int rank = EquipmentQualityRules.ClampRank(equipmentRank);
        int primaryLevel = rank switch
        {
            1 or 2 => 1,
            3 or 4 => 2,
            5 or 6 => 3,
            _ => 4
        };
        var requirements = new List<EquipmentRefinementRequirement>
        {
            new EquipmentRefinementRequirement(pair.primary, primaryLevel){amount=epic?2:1}
        };
        if (rank > 1)
        {
            int secondaryLevel = rank switch
            {
                2 or 3 => 1,
                4 or 5 => 2,
                6 => 3,
                _ => 4
            };
            requirements.Add(new EquipmentRefinementRequirement(pair.secondary, secondaryLevel));
        }
        return requirements;
    }

    public static bool HasRequiredSupplies(EquipmentItem equipment, InventorySystem inventory,
        out string message)
    {
        if (equipment == null || inventory == null)
        {
            message = "没有可精锻的装备或背包。";
            return false;
        }
        foreach (EquipmentRefinementRequirement requirement in GetRequirements(equipment))
        {
            int quantity = inventory.GetConsumableQuantity(requirement.ItemId);
            if (quantity >= requirement.amount) continue;
            message = $"缺少{requirement.DisplayName}（{quantity}/{requirement.amount}）。";
            return false;
        }
        message = string.Empty;
        return true;
    }

    public static string FormatRequirements(EquipmentItem equipment, InventorySystem inventory = null)
    {
        var parts = new List<string>();
        foreach (EquipmentRefinementRequirement requirement in GetRequirements(equipment))
        {
            string quantity = inventory == null
                ? $"×{requirement.amount}"
                : $"{inventory.GetConsumableQuantity(requirement.ItemId)}/{requirement.amount}";
            parts.Add($"{requirement.DisplayName} {quantity}");
        }
        return string.Join("，", parts);
    }

    private static (ProcessingSupplyKind primary, ProcessingSupplyKind secondary) GetSupplyPair(
        string category, EquipmentType type)
    {
        if (!string.IsNullOrWhiteSpace(category) &&
            suppliesByCategory.TryGetValue(category, out var pair)) return pair;
        return type switch
        {
            EquipmentType.Armor => (ProcessingSupplyKind.TemperingGrease,
                ProcessingSupplyKind.Borax),
            EquipmentType.Helmet => (ProcessingSupplyKind.TemperingGrease,
                ProcessingSupplyKind.PicklingSolution),
            EquipmentType.Shield => (ProcessingSupplyKind.Sandpaper,
                ProcessingSupplyKind.BladeOil),
            EquipmentType.Accessory => (ProcessingSupplyKind.Sandpaper,
                ProcessingSupplyKind.Beeswax),
            EquipmentType.Unassigned => (ProcessingSupplyKind.PicklingSolution,
                ProcessingSupplyKind.Borax),
            _ => (ProcessingSupplyKind.Whetstone, ProcessingSupplyKind.BladeOil)
        };
    }
}

/// <summary>
/// Runtime equipment rules. Equipment quality is deliberately separate from
/// ItemQuality, which is the three-level quality system used by raw materials.
/// </summary>
public static class EquipmentQualityRules
{
    public const int MinRank = 1;
    public const int MaxRank = 7;
    public const int ArmamentStep = 20;
    public const EquipmentQuality DefaultQuality = EquipmentQuality.Qualified;

    private static readonly string[] labels =
    {
        "破损", "劣质", "合格", "优质", "精良", "史诗", "传说", "神话", "圣灵"
    };

    // The first five factors retain the old market progression at the nearest
    // equivalent quality; the four added tiers continue the same curve.
    private static readonly float[] priceMultipliers =
    {
        1.20f, 1.40f, 1.60f, 1.80f, 2.20f, 2.80f, 3.60f, 4.60f, 5.80f
    };

    private static readonly float[] attributeMultipliers =
    {
        0.70f, 0.85f, 1.00f, 1.20f, 1.40f, 1.60f, 1.80f, 2.10f, 2.50f
    };

    // 从破损到圣灵，合格为普通基准档。
    private static readonly float[] breakageRates =
    {
        0.10f, 0.08f, 0.06f, 0.05f, 0.04f, 0.03f, 0.02f, 0.01f, 0.005f
    };

    public static float BreakageRate(EquipmentQuality quality) =>
        breakageRates[(int)ClampQuality(quality)];

    public static EquipmentQuality ClampQuality(EquipmentQuality quality)
    {
        return (EquipmentQuality)Mathf.Clamp((int)quality, 0, labels.Length - 1);
    }

    public static int ClampRank(int rank)
    {
        return Mathf.Clamp(rank, MinRank, MaxRank);
    }

    public static string Label(EquipmentQuality quality)
    {
        return labels[(int)ClampQuality(quality)];
    }

    public static float PriceMultiplier(EquipmentQuality quality)
    {
        return priceMultipliers[(int)ClampQuality(quality)];
    }

    public static int Price(int value, EquipmentQuality quality, float saleBonus) =>
        Mathf.Max(1, Mathf.RoundToInt(value * PriceMultiplier(quality) * (1f + saleBonus)));

    public static float AttributeMultiplier(EquipmentQuality quality)
    {
        return attributeMultipliers[(int)ClampQuality(quality)];
    }

    public static EquipmentQuality DefaultBaselineQuality(int rank)
    {
        return ClampRank(rank) switch
        {
            1 => EquipmentQuality.Poor,
            2 => EquipmentQuality.Qualified,
            3 => EquipmentQuality.Qualified,
            4 => EquipmentQuality.Fine,
            5 => EquipmentQuality.Excellent,
            6 => EquipmentQuality.Excellent,
            _ => EquipmentQuality.Epic
        };
    }

    /// <summary>
    /// Calculates a slot's contribution from one item. A one-tier or one-quality
    /// difference is exactly 20 percentage points, as specified by units.txt.
    /// </summary>
    public static float CalculateArmamentPercent(int itemRank, EquipmentQuality quality,
        int baselineRank, EquipmentQuality baselineQuality)
    {
        int rankDelta = Mathf.Clamp(itemRank, MinRank, MaxRank) -
            Mathf.Clamp(baselineRank, MinRank, MaxRank);
        int qualityDelta = (int)ClampQuality(quality) - (int)ClampQuality(baselineQuality);
        return Mathf.Max(0f, 100f + (rankDelta + qualityDelta) * ArmamentStep);
    }
}

public enum BlueprintTrack { Material, Quality, Commerce, FirstTrait, SecondTrait, ThirdTrait }

/// <summary>每次制造保留入队时的升级等级，后续升级不会影响在制装备。</summary>
[Serializable]
public struct BlueprintUpgrades
{
    public int material;
    public int quality;
    public int commerce;
    public BlueprintTraits traits;
    internal bool Researched => material==3 && quality==3 && commerce==3;
    public int TrackCount => 3 + traits.Count;
    public int Progress => material + quality + commerce + traits.firstLevel + traits.secondLevel + traits.thirdLevel;

    public BlueprintUpgrades(int material, int quality, int commerce)
    {
        traits = default;
        this.material = Mathf.Clamp(material, 0, 3);
        this.quality = Mathf.Clamp(quality, 0, 3);
        this.commerce = Mathf.Clamp(commerce, 0, 3);
    }

    public int Level(BlueprintTrack track) => track switch
    {
        BlueprintTrack.Material => material,
        BlueprintTrack.Quality => quality,
        BlueprintTrack.Commerce => commerce,
        BlueprintTrack.FirstTrait when traits.Count >= 1 => traits.firstLevel,
        BlueprintTrack.SecondTrait when traits.Count >= 2 => traits.secondLevel,
        BlueprintTrack.ThirdTrait when traits.Count == 3 => traits.thirdLevel,
        _ => -1
    };

    public float DurationFactor => ((material >= 1 ? 80 : 100) - traits.Capacity) / 100f;
    public float AttributeBonus => quality >= 2 ? 0.1f : 0f;
    public float SaleBonus => commerce >= 1 ? 0.15f : 0f;
    public int RequiredAmount(int amount,int extra=0)
    {
        if(amount<=0) return amount;
        int percent=Math.Max(20,100+extra-(material>=2?20:0)-traits.Materials);
        return Math.Max(1,extra>0 ? (int)(((long)amount*percent+99)/100) : Mathf.RoundToInt(amount*percent/100f));
    }
    public float ScoreBonus => quality >= 3 ? 0.5f : 0f;
    public bool PromoteLowGrades => commerce >= 2;

    public void ApplyTo(EquipmentItem item, float pointRoll)
    {
        item.traits = traits;
        item.RefreshRuneSlots();
        if (traits.Level(BlueprintTrait.潜力) >= 0)
            traits.ApplyPotential(item, UnityEngine.Random.Range(0, 100), UnityEngine.Random.Range(0, 100));
        item.reducedBreakage = material >= 3;
        if (quality >= 1 && pointRoll < 0.25f) item.processingPoints++;
        if (quality >= 2) item.attributeBonus = AttributeBonus;
        if (commerce >= 1) item.saleBonus = SaleBonus;
    }

    public bool DoubleOutput(float roll) => commerce >= 3 && roll < 0.1f;
}

/// <summary>已学习的图纸及每张图纸独立累计的熟练度和升级进度。</summary>
public sealed partial class BlueprintProficiencyTracker
{
    public const string SaveKey = "Craft.BlueprintProficiency";
    public const int MasteryLimit = 100;
    public const int GemMasteryLimit = 30;
    public EquipmentCollection Collection { get; } = new();

    private readonly HashSet<string> unlockedBlueprints = new();
    private readonly Dictionary<string, float> masteryPoints = new();
    private readonly Dictionary<string, BlueprintUpgrades> upgrades = new();
    private readonly bool persistChanges;
    // 保留旧世界存档中的字段，读档时将待学习图纸迁入共享的已解锁集合。
    private readonly Dictionary<string, int> copies = new();

    internal void LearnLegacyCopies()
    {
        foreach (var pair in copies)
        {
            string id = EquipmentRegistry.CanonicalId(pair.Key);
            if (pair.Value > 0 && IsKnownBlueprint(id)) unlockedBlueprints.Add(id);
        }
        copies.Clear();
    }

    internal int LearnedCount => unlockedBlueprints.Count;

    // 同阶装备和宝石图纸共用一个分母。满 30% 确立阶段，零星越阶图纸只折算部分进度。
    internal double DevelopmentStage()
    {
        Span<int> total = stackalloc int[8];
        Span<int> known = stackalloc int[8];
        total.Clear();
        known.Clear();
        foreach (var d in EquipmentRegistry.Definitions)
        {
            total[d.rank]++;
            if (unlockedBlueprints.Contains(d.id)) known[d.rank]++;
        }
        foreach (var d in GemRegistry.Definitions)
        {
            total[d.rank]++;
            if (unlockedBlueprints.Contains(d.id)) known[d.rank]++;
        }
        int anchor = 1;
        for (int tier = 2; tier <= 7; tier++)
            if (total[tier] > 0 && known[tier] * 10 >= total[tier] * 3) anchor = tier;
        double stage = anchor;
        for (int tier = anchor + 1; tier <= 7; tier++)
            if (total[tier] > 0)
                stage = Math.Max(stage, anchor + (tier - anchor) * (known[tier] * 10d / (total[tier] * 3)));
        return stage;
    }
    public bool HasBlueprint(string id) => IsUnlocked(id);

    public bool Grant(string id, int amount = 1) =>
        amount > 0 && !string.IsNullOrWhiteSpace(id) && (IsUnlocked(id) || Unlock(id));

    public BlueprintUpgrades GetUpgrades(string id)
    {
        if (id == null) return default;
        id = EquipmentRegistry.CanonicalId(id);
        upgrades.TryGetValue(id, out var levels);
        // 旧档有通用等级，没有特性。为新订单补上固定类型。
        if (levels.traits.Count == 0) levels.traits = BlueprintCatalog.For(id);
        levels.traits.armyMaster=ArmyMaster?.Invoke()==true;
        return levels;
    }

    public bool TryUpgrade(string id, BlueprintTrack track, int level, InventorySystem inventory) =>
        UpgradeNode(id,track,level,inventory,false);

    internal bool TryUpgradeFree(string id, BlueprintTrack track, int level) =>
        UpgradeNode(id,track,level,null,true);

    private bool UpgradeNode(string id, BlueprintTrack track, int level, InventorySystem inventory, bool free)
    {
        if (track < BlueprintTrack.Material || track > BlueprintTrack.ThirdTrait) return false;
        id = EquipmentRegistry.CanonicalId(id);
        EquipmentDefinition definition = EquipmentRegistry.Find(id);
        if (definition == null || !IsUnlocked(id)) return false;
        BlueprintUpgrades current = GetUpgrades(id);
        if ((int)track >= current.TrackCount || level < 1 || level > 3 || level != current.Level(track) + 1) return false;
        int cost = EquipmentBlueprintItemRules.ScrollCost(definition.rank);
        if (!free && (inventory == null ||
            !inventory.TryConsumeItem(EquipmentBlueprintItemRules.ScrollId, cost, out _))) return false;

        switch (track)
        {
            case BlueprintTrack.Material: current.material = level; break;
            case BlueprintTrack.Quality: current.quality = level; break;
            case BlueprintTrack.Commerce: current.commerce = level; break;
            case BlueprintTrack.FirstTrait: current.traits.firstLevel = level; break;
            case BlueprintTrack.SecondTrait: current.traits.secondLevel = level; break;
            case BlueprintTrack.ThirdTrait: current.traits.thirdLevel = level; break;
        }
        upgrades[id] = current;
        Save();
        return true;
    }

    public BlueprintProficiencyTracker(bool persist = true)
    {
        persistChanges = persist;
        if (persistChanges) Load();
    }

    public bool IsUnlocked(string blueprintId)
    {
        return !string.IsNullOrWhiteSpace(blueprintId) && unlockedBlueprints.Contains(EquipmentRegistry.CanonicalId(blueprintId));
    }

    public bool Unlock(string blueprintId)
    {
        blueprintId = EquipmentRegistry.CanonicalId(blueprintId);
        if (string.IsNullOrWhiteSpace(blueprintId) || !IsKnownBlueprint(blueprintId) ||
            !unlockedBlueprints.Add(blueprintId)) return false;
        designs?.Offer(EquipmentRegistry.Find(blueprintId));
        Save();
        return true;
    }

    public int UnlockAllBlueprints()
    {
        int unlockedCount = 0;
        foreach (EquipmentDefinition definition in EquipmentRegistry.Definitions)
        {
            if (definition != null && unlockedBlueprints.Add(definition.id)) { unlockedCount++; designs?.Offer(definition); }
        }
        foreach (GemDefinition definition in GemRegistry.Definitions)
        {
            if (definition != null && unlockedBlueprints.Add(definition.id)) unlockedCount++;
        }
        if (unlockedCount > 0) Save();
        return unlockedCount;
    }

    public float GetMasteryPoints(string blueprintId)
    {
        if (string.IsNullOrWhiteSpace(blueprintId)) return 0f;
        return masteryPoints.TryGetValue(blueprintId, out float points) ? points : 0f;
    }

    public float GetProficiencyScore(string blueprintId)
    {
        EquipmentDefinition definition = EquipmentRegistry.Find(blueprintId);
        if (definition != null)
            return EquipmentCraftQualityRules.CalculateProficiencyScore(
                GetMasteryPoints(blueprintId), definition);
        GemDefinition gem = GemRegistry.Find(blueprintId);
        return gem == null ? 0f : CalculateGemProficiencyScore(
            GetMasteryPoints(blueprintId), gem);
    }

    public string GetProgressLabel(string blueprintId)
    {
        EquipmentDefinition definition = EquipmentRegistry.Find(blueprintId);
        float points = GetMasteryPoints(blueprintId);
        float target;
        float score;
        if (definition != null)
        {
            target = EquipmentCraftQualityRules.GetMasteryPointTarget(definition);
            score = EquipmentCraftQualityRules.CalculateProficiencyScore(points, definition);
        }
        else
        {
            GemDefinition gem = GemRegistry.Find(blueprintId);
            if (gem == null) return "无图纸";
            target = GetGemMasteryPointTarget(gem);
            score = CalculateGemProficiencyScore(points, gem);
        }
        return $"{EquipmentCraftQualityRules.ProficiencyLabel(score)} " +
            $"{Mathf.Min(points, target):0.##}/{target:0.#}点（{EquipmentCraftQualityRules.FormatScore(score)}）";
    }

    public float RegisterCraft(string blueprintId, EquipmentQuality resultQuality, bool doubleOutput = false) =>
        RegisterCraft(blueprintId, resultQuality, doubleOutput ? 2 : 1);

    internal float RegisterCraft(string blueprintId, EquipmentQuality resultQuality, int copies)
    {
        var definition = EquipmentRegistry.Find(blueprintId);
        if (definition == null || !IsUnlocked(blueprintId)) return 0f;
        resultQuality = EquipmentQualityRules.ClampQuality(resultQuality);
        Collection.Record(definition, resultQuality, copies);
        float gained = AddMastery(blueprintId, EquipmentCraftQualityRules.GetMasteryPointsForQuality(resultQuality));
        Save();
        return gained;
    }

    public float RegisterCraft(string blueprintId, ItemQuality resultQuality)
    {
        if (!IsUnlocked(blueprintId) || GemRegistry.Find(blueprintId) == null) return 0f;
        // 宝石使用独立的材料品质，优质和完美分别对应中、高两档。
        float gained = AddMastery(blueprintId, resultQuality switch
        {
            ItemQuality.Perfect => 3,
            ItemQuality.Fine => 2,
            _ => 1
        });
        Save();
        return gained;
    }

    private float AddMastery(string id, float amount)
    {
        float before = GetMasteryPoints(id);
        // 制作和旧存档导入都从这里写入，避免满级后继续累计点数。
        var gem = GemRegistry.Find(id);
        float limit = gem == null ? MasteryLimit : GetGemMasteryPointTarget(gem);
        float after = Mathf.Min(limit, before + amount);
        masteryPoints[id] = after;
        return after - before;
    }

    public static void ClearSavedProgress()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();
    }

    private void Load()
    {
        Deserialize(PlayerPrefs.GetString(SaveKey, string.Empty));
    }

    internal void Deserialize(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return;
        var seen = new HashSet<string>();
        foreach (string record in json.Split(';'))
        {
            if (string.IsNullOrWhiteSpace(record)) continue;
            string[] fields = record.Split('|');
            if (fields.Length < 3) continue;
            bool unlocked = fields[1] == "1" ||
                (fields.Length >= 8 && int.TryParse(fields[7], out int count) && count > 0);
            if (!float.TryParse(fields[2], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out float points)) continue;
            // 两个历史猎弓编号可同时存在。按原编号去重后合并，避免重复累计同一条存档。
            if (!seen.Add(fields[0])) continue;
            string blueprintId = EquipmentRegistry.CanonicalId(fields[0]);
            if (!IsKnownBlueprint(blueprintId)) continue;
            if (unlocked) unlockedBlueprints.Add(blueprintId);
            // 老存档只有前三列，默认三条线均未升级。
            if (unlocked && fields.Length >= 6 && EquipmentRegistry.Find(blueprintId) != null &&
                int.TryParse(fields[3], out int material) && int.TryParse(fields[4], out int quality) &&
                int.TryParse(fields[5], out int commerce))
            {
                var previous = GetUpgrades(blueprintId);
                var restored = new BlueprintUpgrades(Mathf.Max(previous.material, material),
                    Mathf.Max(previous.quality, quality), Mathf.Max(previous.commerce, commerce))
                    { traits = previous.traits };
                if(fields.Length>10 && int.TryParse(fields[10],out int extra) && extra is >=1 and <=9 &&
                    restored.traits.Count==BlueprintCatalog.For(blueprintId).Count &&
                    (extra!=(int)BlueprintTrait.英雄 || EquipmentRegistry.Find(blueprintId).rank>=3))
                    restored.traits.Append((BlueprintTrait)extra);
                if(restored.traits.Count==3 && fields.Length>11 && int.TryParse(fields[11],out int third))
                    restored.traits.thirdLevel=Mathf.Clamp(third,0,3);
                if (restored.traits.Count > 0 && fields.Length > 8 && int.TryParse(fields[8], out int first))
                    restored.traits.firstLevel = Mathf.Clamp(first, previous.traits.firstLevel, 3);
                if (restored.traits.Count > 1 && fields.Length > 9 && int.TryParse(fields[9], out int second))
                    restored.traits.secondLevel = Mathf.Clamp(second, previous.traits.secondLevel, 3);
                upgrades[blueprintId] = restored;
            }
            // 前六列兼容已有图纸进度。旧记录不能从熟练度反推各品质数量。
            if (unlocked && fields.Length >= 7)
                Collection.LoadCounts(EquipmentRegistry.Find(blueprintId), fields[6]);
            if (points > 0f) AddMastery(blueprintId, points);
        }
    }

    private void Save()
    {
        if (!persistChanges) return;
        WriteSave(Serialize());
    }

    internal string Serialize()
    {
        var records = new List<string>();
        var ids = new HashSet<string>(unlockedBlueprints);
        ids.UnionWith(masteryPoints.Keys);
        foreach (string id in ids)
        {
            string points = GetMasteryPoints(id).ToString(System.Globalization.CultureInfo.InvariantCulture);
            BlueprintUpgrades levels = GetUpgrades(id);
            string counts = Collection.SaveCounts(id);
            records.Add($"{id}|{(IsUnlocked(id) ? 1 : 0)}|{points}|{levels.material}|{levels.quality}|{levels.commerce}" +
                (counts.Length > 0 ? counts : "|") + $"|0|{levels.traits.firstLevel}|{levels.traits.secondLevel}|{(int)levels.traits.At(BlueprintCatalog.For(id).Count)}|{levels.traits.thirdLevel}");
        }
        return string.Join(";", records);
    }

    private static void WriteSave(string data)
    {
        PlayerPrefs.SetString(SaveKey, data);
        PlayerPrefs.Save();
    }

    private static bool IsKnownBlueprint(string blueprintId)
    {
        return EquipmentRegistry.Find(blueprintId) != null || GemRegistry.Find(blueprintId) != null;
    }

    internal static float GetGemMasteryPointTarget(GemDefinition definition) => GemMasteryLimit;

    private static float CalculateGemProficiencyScore(float points, GemDefinition definition)
    {
        return Mathf.Clamp01(points / Mathf.Max(1f, GetGemMasteryPointTarget(definition)));
    }
}

/// <summary>装备打造品质评分、概率和高品质材料门槛。</summary>
public static class EquipmentCraftQualityRules
{
    public const int MinScore = -1;
    public const int MaxScore = 12;

    // 行对应评分 -1..12，列对应破损..圣灵，所有数值均为百分比。
    private static readonly float[][] probabilityRows =
    {
        new[] { 90f, 9f, 1f, 0f, 0f, 0f, 0f, 0f, 0f },
        new[] { 60f, 27f, 11f, 2f, 0f, 0f, 0f, 0f, 0f },
        new[] { 43f, 32f, 19f, 6f, 0f, 0f, 0f, 0f, 0f },
        new[] { 26f, 34f, 28f, 11f, 1f, 0f, 0f, 0f, 0f },
        new[] { 12f, 26f, 34f, 22f, 6f, 0f, 0f, 0f, 0f },
        new[] { 3f, 15f, 45f, 28f, 8f, 1f, 0f, 0f, 0f },
        new[] { 0f, 4f, 24f, 42f, 24f, 5f, 1f, 0f, 0f },
        new[] { 0f, 0f, 10f, 32f, 39f, 15.5f, 3f, 0.5f, 0f },
        new[] { 0f, 0f, 2f, 16f, 43f, 32f, 6f, 1f, 0f },
        new[] { 0f, 0f, 0f, 6f, 31f, 53f, 8f, 1.7f, 0.3f },
        new[] { 0f, 0f, 0f, 0f, 18f, 62f, 15f, 4.2f, 0.8f },
        new[] { 0f, 0f, 0f, 0f, 8f, 62f, 21f, 7.5f, 1.5f },
        new[] { 0f, 0f, 0f, 0f, 4f, 55f, 27f, 11f, 3f },
        new[] { 0f, 0f, 0f, 0f, 2f, 46f, 32f, 15f, 5f }
    };

    public static float CalculateMaterialScore(IReadOnlyList<InventoryItem> consumedMaterials)
    {
        if (consumedMaterials == null || consumedMaterials.Count == 0) return 0f;

        float weightedScore = 0f;
        float totalWeight = 0f;
        foreach (InventoryItem consumed in consumedMaterials)
        {
            if (consumed?.item == null || consumed.quantity <= 0) continue;
            ItemDefinition definition = ItemRegistry.Find(consumed.item.definitionId);
            int baseValue = Mathf.Max(1, definition?.value ?? consumed.item.value);
            float weight = baseValue * consumed.quantity;
            weightedScore += weight * ItemQualityRules.Score(consumed.item.quality);
            totalWeight += weight;
        }

        return totalWeight <= 0f ? 0f : weightedScore / totalWeight;
    }

    public static EquipmentCraftQualityPreview Evaluate(EquipmentDefinition definition,
        GameCharacter worker, BlueprintProficiencyTracker tracker, float materialScore,
        CraftOptions options, float forgeBonus)
    {
        float points = tracker.GetMasteryPoints(definition.id);
        var score = new EquipmentCraftQualityPreview
        {
            worker = worker,
            materialScore = materialScore,
            proficiencyScore = CalculateProficiencyScore(points, definition),
            specializationScore = EquipmentSpecializationRules.CalculateScore(worker, definition),
            upgradeScore = tracker.GetUpgrades(definition.id).ScoreBonus,
            precisionBonus = options.precise ? 1f : 0f,
            blessingBonus = forgeBonus,
            relicBonus = options.RelicScore(definition.rank),
            collectionBonus = tracker.Collection.ForRank(definition.rank).ScoreBonus
        };
        bool master=score.proficiencyScore>=1f;
        score.researchScore=master && tracker.GetUpgrades(definition.id).Researched ? .5f : 0;
        score.toolScore=options.plan?.ToolScore(materialScore>=2f,master,forgeBonus) ?? 0;
        score.totalScore = Mathf.Clamp(score.researchScore + score.toolScore + materialScore + score.proficiencyScore +
            score.specializationScore + score.upgradeScore + score.precisionBonus +
            score.blessingBonus + score.relicBonus + score.collectionBonus, MinScore, MaxScore);
        return score;
    }

    public static float GetMasteryPointTarget(EquipmentDefinition definition) => BlueprintProficiencyTracker.MasteryLimit;

    public static float CalculateProficiencyScore(float masteryPoints,
        EquipmentDefinition definition)
    {
        float target = GetMasteryPointTarget(definition);
        if (target <= 0f) return 0f;
        float progress = Mathf.Clamp01(masteryPoints / target);
        return Mathf.Floor(progress * 4f + 0.0001f) * 0.25f;
    }

    public static string ProficiencyLabel(float proficiencyScore)
    {
        if (proficiencyScore >= 1f) return "大师";
        if (proficiencyScore >= 0.75f) return "精通";
        if (proficiencyScore >= 0.5f) return "熟练";
        if (proficiencyScore >= 0.25f) return "入门";
        return "陌生";
    }

    public static float GetMasteryPointsForQuality(EquipmentQuality quality)
    {
        return EquipmentQualityRules.ClampQuality(quality) switch
        {
            EquipmentQuality.Mythic or EquipmentQuality.Holy => 3f,
            EquipmentQuality.Excellent or EquipmentQuality.Epic or EquipmentQuality.Legendary => 2f,
            _ => 1f
        };
    }

    public static string FormatScore(float score)
    {
        return score >= 0f ? $"+{score:0.####}" : score.ToString("0.####");
    }

    // 先分别收拢整数行两端，再插值。只重新分配已有概率，不解锁新品质。
    private static float[] FocusedRow(float[] row, int focus)
    {
        if (focus<=0) return row;
        int low=Array.FindIndex(row,p=>p>0), high=Array.FindLastIndex(row,p=>p>0);
        if (high-low<2) return row;
        int edge=high-low>=4 ? 2 : 1;
        float center=0, removed=0, fraction=Mathf.Min(85,focus)*.01f;
        var result=(float[])row.Clone();
        for(int i=low;i<=high;i++)
        {
            if(i<low+edge || i>high-edge)
            {
                removed+=row[i]*fraction;
                result[i]*=1-fraction;
            }
            else center+=row[i];
        }
        for(int i=low+edge;i<=high-edge;i++) result[i]*=1+removed/center;
        return result;
    }

    public static float[] GetEffectiveProbabilities(float score, float materialScore,
        float proficiencyScore, bool promoteLowGrades = false, int focus = 0)
    {
        float clampedScore = Mathf.Clamp(score, MinScore, MaxScore);
        int lowerScore = Mathf.FloorToInt(clampedScore);
        int upperScore = Mathf.CeilToInt(clampedScore);
        float interpolation = clampedScore - lowerScore;
        var lowRow=FocusedRow(probabilityRows[lowerScore-MinScore],focus);
        var highRow=lowerScore==upperScore ? lowRow : FocusedRow(probabilityRows[upperScore-MinScore],focus);
        float[] probabilities = new float[9];
        for (int qualityIndex = 0; qualityIndex < probabilities.Length; qualityIndex++)
        {
            float lower = lowRow[qualityIndex];
            float upper = highRow[qualityIndex];
            float probability = Mathf.Lerp(lower, upper, interpolation);
            int allowedIndex = qualityIndex;
            while (allowedIndex > (int)EquipmentQuality.Epic &&
                   !IsQualityAllowed((EquipmentQuality)allowedIndex, materialScore, proficiencyScore))
            {
                allowedIndex--;
            }
            probabilities[allowedIndex] += probability;
        }
        if (promoteLowGrades)
        {
            // 门槛处理后的有效档位连续。倒序转移原概率，保证每件最多晋升一次。
            int low = Array.FindIndex(probabilities, p => p > 0f);
            int high = Array.FindLastIndex(probabilities, p => p > 0f);
            for (int i = Mathf.Min(low + 2, high - 1); i >= low && low >= 0; i--)
            {
                float moved = probabilities[i] * (i == low ? 1f : i == low + 1 ? 0.5f : 0.25f);
                probabilities[i] -= moved;
                probabilities[i + 1] += moved;
            }
        }
        return probabilities;
    }

    public static EquipmentQuality RollQuality(float score, float materialScore,
        float proficiencyScore)
    {
        return RollQuality(score, materialScore, proficiencyScore, UnityEngine.Random.value);
    }

    public static EquipmentQuality RollQuality(float score, float materialScore,
        float proficiencyScore, float roll01, bool promoteLowGrades = false, int focus = 0)
    {
        float[] probabilities = GetEffectiveProbabilities(score, materialScore, proficiencyScore,
            promoteLowGrades,focus);
        float roll = Mathf.Clamp01(roll01) * 100f;
        float cumulative = 0f;
        int lastAvailableQuality = (int)EquipmentQuality.Damaged;
        for (int qualityIndex = 0; qualityIndex < probabilities.Length; qualityIndex++)
        {
            if (probabilities[qualityIndex] > 0f) lastAvailableQuality = qualityIndex;
            cumulative += probabilities[qualityIndex];
            if (roll < cumulative) return (EquipmentQuality)qualityIndex;
        }
        return (EquipmentQuality)lastAvailableQuality;
    }

    private static bool IsQualityAllowed(EquipmentQuality quality, float materialScore,
        float proficiencyScore)
    {
        return quality switch
        {
            EquipmentQuality.Legendary => materialScore >= 1f,
            EquipmentQuality.Mythic => materialScore >= 2f,
            EquipmentQuality.Holy => materialScore >= 2f && proficiencyScore >= 1f,
            _ => true
        };
    }
}

[Serializable]
public sealed class EquipmentCraftRequirement
{
    public string id;
    public string displayName;
    public bool isTool;
    public int level;
    public ToolCapability toolCapability;

    public string KindLabel => isTool ? "工具" : "技能";

    public string ToolCapabilityLabel => toolCapability switch
    {
        ToolCapability.Building => "建筑",
        ToolCapability.ItemCrafting => "物品",
        ToolCapability.EquipmentCrafting => "装备",
        ToolCapability.BlacksmithForging => "锻造",
        ToolCapability.BlacksmithCrafting => "制作",
        ToolCapability.BlacksmithProcessing => "加工",
        ToolCapability.BlacksmithSocketing => "科学",
        ToolCapability.BlacksmithEnchanting => "魔法",
        ToolCapability.BlacksmithDecoration => "装饰",
        _ => "通用"
    };

    public EquipmentCraftRequirement(string requirementId, string name, bool tool, int requiredLevel = 1,
        ToolCapability requiredCapability = ToolCapability.None)
    {
        id = requirementId;
        displayName = name;
        isTool = tool;
        level = Mathf.Max(1, requiredLevel);
        toolCapability = tool ? requiredCapability : ToolCapability.None;
    }
}

public static class EquipmentCraftRequirementCatalog
{
    private const string ResourcePath = "Data/equipment_craft_requirements";
    private static readonly Dictionary<string, List<EquipmentCraftRequirement>> requirementsByEquipment = new();
    private static bool loaded;

    public static void Apply(EquipmentDefinition definition)
    {
        if (definition == null) return;
        EnsureLoaded();
        if (!requirementsByEquipment.TryGetValue(
            Key(definition.category, definition.displayName, definition.rank),
            out List<EquipmentCraftRequirement> requirements))
        {
            return;
        }

        definition.craftRequirements ??= new List<EquipmentCraftRequirement>();
        definition.craftRequirements.RemoveAll(requirement =>
            requirement != null && !requirement.isTool);
        foreach (EquipmentCraftRequirement requirement in requirements)
        {
            definition.craftRequirements.Add(new EquipmentCraftRequirement(
                requirement.id, requirement.displayName, false, requirement.level));
        }
    }

    private static void EnsureLoaded()
    {
        if (loaded) return;
        loaded = true;
        TextAsset data = Resources.Load<TextAsset>(ResourcePath);
        if (data == null)
        {
            Debug.LogWarning($"找不到装备技能需求数据：Resources/{ResourcePath}。");
            return;
        }

        string[] lines = data.text.Split('\n');
        for (int lineIndex = 1; lineIndex < lines.Length; lineIndex++)
        {
            string line = lines[lineIndex].TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(line)) continue;
            string[] columns = line.Split('\t');
            if (columns.Length < 5 || (columns.Length - 3) % 2 != 0 ||
                !int.TryParse(columns[2], out int rank))
            {
                Debug.LogWarning($"装备技能需求数据第 {lineIndex + 1} 行格式无效。");
                continue;
            }

            var requirements = new List<EquipmentCraftRequirement>();
            for (int column = 3; column + 1 < columns.Length; column += 2)
            {
                if (string.IsNullOrWhiteSpace(columns[column]) ||
                    string.IsNullOrWhiteSpace(columns[column + 1]))
                {
                    continue;
                }
                requirements.Add(new EquipmentCraftRequirement(
                    columns[column], columns[column + 1], false));
            }

            requirementsByEquipment[Key(columns[0], columns[1], rank)] = requirements;
        }
    }

    private static string Key(string category, string displayName, int rank)
    {
        return $"{category}\u001f{displayName}\u001f{rank}";
    }
}

[Serializable]
public sealed class EquipmentMaterialRequirement
{
    public string id;
    public string displayName;
    public int amount;

    public EquipmentMaterialRequirement(string materialId, string name, int requiredAmount)
    {
        id = materialId;
        displayName = name;
        amount = Mathf.Max(1, requiredAmount);
    }
}

[Serializable]
public sealed class EquipmentDefinition
{
    public string id;
    public string displayName;
    public string category;
    public EquipmentType type;
    public int rank;
    public EquipmentQuality quality = EquipmentQualityRules.DefaultQuality;
    public int value = 0;
    public int socketCount = 0;
    public int magicValue = 0;
    public int magicCapacity = 0;
    public int runeSlotCount = 0;
    public int runeSlotUsed = 0;
    public int runeFragments = 0;
    public int decorationPart = 0;
    public int craftTimeSeconds = 0;
    public Color color;
    public EquipmentCombatStats baseCombatStats = new();
    public List<EquipmentCraftRequirement> craftRequirements = new();
    public List<EquipmentMaterialRequirement> materialRequirements = new();

    public string QualityLabel => EquipmentQualityRules.Label(quality);

    public string TypeLabel => !string.IsNullOrWhiteSpace(category) ? category : type switch
    {
        EquipmentType.Weapon => "武器",
        EquipmentType.Armor => "护甲",
        EquipmentType.Helmet => "头盔",
        EquipmentType.Shield => "盾牌",
        EquipmentType.Accessory => "饰品",
        _ => "未设置"
    };

    public EquipmentItem CreateInstance()
    {
        return new EquipmentItem(this);
    }
}

[Serializable]
public sealed class EquipmentItem
{
    public const int DefaultProcessingPoints = EquipmentProcessingRules.DefaultProcessingPoints;

    [System.Runtime.Serialization.OptionalField] public bool playerCrafted;
    public string instanceId;
    public string definitionId;
    public string displayName;
    public string category;
    public EquipmentType type;
    public int rank;
    public EquipmentQuality quality;
    public int value;
    public int socketCount;
    public int socketedCount;
    [System.Runtime.Serialization.OptionalField] public bool skyAnvilUsed;
    public int processingPoints = DefaultProcessingPoints;
    [System.Runtime.Serialization.OptionalField] public int decorationPoints;
    public bool reducedBreakage;
    public float BreakageRate => EquipmentQualityRules.BreakageRate(quality) *
        (reducedBreakage ? 0.8f : 1f);
    [System.Runtime.Serialization.OptionalField] public BlueprintTraits traits;
    [System.Runtime.Serialization.OptionalField] public ProcessMark processMarks;
    public int ProcessBodyBonus => ((processMarks&ProcessMark.Steel)!=0 ? 5 : 0) +
        ((processMarks&ProcessMark.Crown)!=0 ? 10 : 0);
    public float attributeBonus;
    public float saleBonus;
    public float AttributeMultiplier => BodyMultiplier(false);
    private float BodyMultiplier(bool hero) =>
        (EquipmentQualityRules.AttributeMultiplier(quality) + attributeBonus) *
        (1f + (ProcessBodyBonus + traits.Practical + (hero ? traits.Hero(quality) : 0)) / 100f);
    public int HolyBonus => traits.HolyBonus(quality);
    public int GemBoost => traits.Shine + HolyBonus +
        ((processMarks&ProcessMark.Crown)!=0 ? 10 : 0) + ((processMarks&ProcessMark.Setting)!=0 ? 15 : 0);
    [System.Runtime.Serialization.OptionalField] internal MagicPlan runeTools;
    [System.Runtime.Serialization.OptionalField] internal ForgeInputs forgeInputs;
    [System.Runtime.Serialization.OptionalField] internal int styleBonus;
    public int DecorationBoost => traits.Style + HolyBonus / 2 + styleBonus;
    public int RepairCost => EquipmentQualityRules.Price(value, quality, saleBonus);
    public int SalePrice => EquipmentQualityRules.Price(value, quality, saleBonus + traits.Premium(this) / 100f);
    public int magicValue;
    public int magicCapacity;
    public int runeSlotCount;
    public int runeSlotUsed;
    public int runeFragments;
    public int decorationPart;
    public int craftTimeSeconds;
    public int forgingLevel;
    public int craftingLevel;
    public int processingLevel;
    public int enchantmentLevel;
    public int decorationLevel;
    public string decorationStyleId = string.Empty;
    public int decorationStyleRank = 0;
    public Color color;
    public EquipmentCombatStats baseCombatStats = new();
    // 品质“破损”仍可使用，战斗损坏是单独的实例状态。
    [System.Runtime.Serialization.OptionalField] public bool isBroken;
    [System.Runtime.Serialization.OptionalField] public bool isLocked;
    [System.Runtime.Serialization.OptionalField] private bool percentageHealth = true;
    [System.Runtime.Serialization.OptionalField] private bool currentEfficiency = true;
    // 旧档用列表存储多颗宝石，迁移后最多保留一颗。
    public List<GameItem> socketedGems = new();
    public List<BoundGemSkill> GemSkills
    {
        get
        {
            var result = new List<BoundGemSkill>();
            if (!isBroken) BoundGemSkill.Collect(this, result);
            return result;
        }
    }
    // 已镶嵌的符文实例；符文槽占用与已使用魔力都由它推导。
    public List<GameItem> socketedRunes = new();

    [System.Runtime.Serialization.OnDeserialized]
    private void RestoreEquipment(System.Runtime.Serialization.StreamingContext context)
    {
        definitionId = EquipmentRegistry.CanonicalId(definitionId);
        displayName = EquipmentRegistry.RestoreName(definitionId, displayName);
        RestoreEfficiency();
        // 旧存档的符文消耗可能不同，以现有定义重算，保留刻印所得容量。
        if (socketedRunes == null || socketedRunes.Count == 0) return;
        runeSlotUsed = socketedRunes.Count;
        magicValue = RuneMagicCost;
    }

    // 旧存档超出新上限的已嵌符文仍有效，回收后空位立即按新规则收回。
    internal void RefreshRuneSlots()
    {
        runeSlotUsed = socketedRunes?.Count ?? 0;
        runeSlotCount = Mathf.Max(runeSlotUsed, EquipmentProcessingRules.RuneSlots(rank, traits));
    }

    internal void RestoreEfficiency()
    {
        RefreshRuneSlots();
        if (DecorationStyle is { } style) decorationLevel = decorationStyleRank = style.rank;
        if (percentageHealth && currentEfficiency) return;
        var definition = EquipmentRegistry.Find(definitionId);
        if (definition != null)
        {
            if (!percentageHealth || baseCombatStats == null) baseCombatStats = definition.baseCombatStats.Copy();
            else
            {
                baseCombatStats.attackEfficiency = definition.baseCombatStats.attackEfficiency;
                baseCombatStats.guardEfficiency = definition.baseCombatStats.guardEfficiency;
                baseCombatStats.breakthroughEfficiency = definition.baseCombatStats.breakthroughEfficiency;
            }
        }
        percentageHealth = currentEfficiency = true;
    }

    // 沿用旧存档字段 socketCount，含义为唯一宝石凹槽的等级。0 级未开启。
    public int SocketLevel => Mathf.Clamp(socketCount, 0, EquipmentProcessingRules.MaxSocketLevel);
    public GameItem SocketedGem
    {
        get
        {
            GameItem best = null;
            if (socketedGems != null)
                foreach (var gem in socketedGems)
                    if (gem != null && (best == null || gem.rank > best.rank)) best = gem;
            return best;
        }
    }
    public string SocketLabel => SocketLevel == 0 ? "宝石凹槽未开启" :
        $"宝石凹槽 {SocketLevel}级 · {SocketedGem?.displayName ?? "空"}";
    public int GetUsedSocketCount() => SocketedGem == null ? 0 : 1;

    // 旧档同阶保留原顺序第一颗，其余原实例退回原队。重复读取不会重复退还。
    public void RestoreGemSocket(List<InventoryItem> returns)
    {
        socketCount = SocketLevel;
        var keep = SocketedGem;
        socketedCount = keep == null ? 0 : 1;
        if (socketedGems == null || socketedGems.Count <= 1) return;
        foreach (var gem in socketedGems)
            if (gem != null && gem != keep) returns.Add(gem.ToInventoryItem());
        socketedGems.Clear();
        if (keep != null) socketedGems.Add(keep);
    }

    public string QualityLabel => EquipmentQualityRules.Label(quality);
    public DecorationStyle DecorationStyle => DecorationRegistry.Find(decorationStyleId);
    public string DecorationStyleLabel => DecorationStyle?.displayName ?? "无";
    // 原名仍用于装备目录匹配。只在显示时根据当前装饰拼接前缀。
    public string DecoratedName => DecorationStyle is DecorationStyle style
        ? $"{style.displayName}·{displayName}" : displayName;
    public void SetDecorationStyle(DecorationStyle style)
    {
        styleBonus=0;
        if (style == null)
        {
            decorationStyleId = string.Empty;
            decorationLevel = decorationStyleRank = 0;
            return;
        }
        decorationStyleId = style.id;
        decorationStyleRank = style.rank;
        decorationLevel = style.rank;
    }

    public EquipmentCombatStats CombatStats => CalculateStats(false);
    public EquipmentCombatStats HeroStats => CalculateStats(true);

    private EquipmentCombatStats CalculateStats(bool hero)
    {
        if (isBroken) return new EquipmentCombatStats();
        var result = (baseCombatStats ?? new EquipmentCombatStats()).Scaled(BodyMultiplier(hero));
        int extra = hero ? HolyBonus : 0;
        result.Add(RuneStats(false, extra, hero));
        result.Add(RuneStats(true, extra));
        return result;
    }

    public EquipmentCombatStats RuneCombatStats => RuneStats(false, 0);
    public EquipmentCombatStats ResonanceCombatStats => RuneStats(true, 0);

    private EquipmentCombatStats RuneStats(bool resonance, int extra, bool hero = false)
    {
        if (isBroken || socketedRunes == null || socketedRunes.Count == 0) return new EquipmentCombatStats();
        if(runeTools!=null) return runeTools.Bonuses(this,resonance,traits.Magic+extra,hero);
        var result = resonance ? RuneResonanceRules.SumBonuses(ActiveResonances) : new EquipmentCombatStats();
        if (!resonance)
            foreach (GameItem rune in socketedRunes)
                if (rune?.runeAttributes is RuneDefinition def)
                    result.Add(hero ? def.HeroBonuses : def.Bonuses);
        int boost = traits.Magic + extra;
        return boost == 0 ? result : result.Scaled(1f + boost / 100f);
    }

    /// <summary>符文已占用的已使用魔力总和。</summary>
    public int RuneMagicCost
    {
        get
        {
            return RuneSocketSystem.MagicAfter(this,null,runeTools);
        }
    }

    /// <summary>剩余可镶嵌符文的可使用魔力。</summary>
    public int FreeMagicCapacity => Mathf.Max(0, magicCapacity - magicValue);

    /// <summary>当前各组生效的最高档符文共鸣。</summary>
    public List<RuneResonanceLevel> ActiveResonances =>
        isBroken ? new List<RuneResonanceLevel>() : RuneResonanceRules.Evaluate(socketedRunes);

    public EquipmentItem(EquipmentDefinition definition)
    {
        instanceId = Guid.NewGuid().ToString("N");
        definitionId = definition.id;
        displayName = definition.displayName;
        category = definition.category;
        type = definition.type;
        rank = EquipmentQualityRules.ClampRank(definition.rank);
        quality = EquipmentQualityRules.ClampQuality(definition.quality);
        value = definition.value;
        // 装备定义默认凹槽为0；制造实例有小概率在生成时开启1级宝石凹槽。
        socketCount = Mathf.Clamp(Mathf.Max(0, definition.socketCount) +
            EquipmentProcessingRules.RollInitialSocketLevel(), 0,
            EquipmentProcessingRules.MaxSocketLevel);
        socketedCount = 0;
        processingPoints = EquipmentProcessingRules.RollInitialProcessingPoints();
        magicValue = Mathf.Clamp(Mathf.Max(0, definition.magicValue), 0,
            EquipmentProcessingRules.MaxMagicValue);
        magicCapacity = Mathf.Clamp(definition.magicCapacity, 0, EquipmentProcessingRules.MaxMagicValue);
        RefreshRuneSlots();
        runeFragments = definition.runeFragments;
        decorationPart = definition.decorationPart;
        craftTimeSeconds = definition.craftTimeSeconds > 0
            ? definition.craftTimeSeconds
            : Mathf.Max(1, definition.value / 10);
        color = definition.color;
        baseCombatStats = definition.baseCombatStats == null || definition.baseCombatStats.IsEmpty
            ? EquipmentCombatStatsCatalog.Find(category, displayName, rank)
            : definition.baseCombatStats.Copy();
        socketedGems = new List<GameItem>();
        socketedRunes = new List<GameItem>();
    }

    public EquipmentItem Copy()
    {
        var copy = (EquipmentItem)MemberwiseClone();
        copy.baseCombatStats = baseCombatStats?.Copy() ?? new EquipmentCombatStats();
        copy.socketedGems = new List<GameItem>();
        copy.socketCount = Mathf.Clamp(copy.socketCount, 0,
            EquipmentProcessingRules.MaxSocketLevel);
        copy.RefreshRuneSlots();
        if (socketedGems != null)
        {
            foreach (GameItem gem in socketedGems)
            {
                if (gem != null) copy.socketedGems.Add(gem.Copy());
            }
        }
        copy.socketedCount = copy.GetUsedSocketCount();
        copy.socketedRunes = new List<GameItem>();
        if (socketedRunes != null)
        {
            foreach (GameItem rune in socketedRunes)
            {
                if (rune != null) copy.socketedRunes.Add(rune.Copy());
            }
        }
        return copy;
    }

    public EquipmentItem Duplicate()
    {
        EquipmentItem copy = Copy();
        copy.instanceId = Guid.NewGuid().ToString("N");
        return copy;
    }

    public void SetQuality(EquipmentQuality equipmentQuality)
    {
        quality = EquipmentQualityRules.ClampQuality(equipmentQuality);
    }

    public InventoryItem ToInventoryItem()
    {
        return new InventoryItem(
            $"equipment_{instanceId}",
            displayName,
            1,
            color,
            this);
    }
}

public static class EquipmentRegistry
{
    internal const string HunterBowId = "hunter_bow_001";
    internal const string LegacyHunterBowId = "doc_bow_hunter";
    internal static string CanonicalId(string id) => id == LegacyHunterBowId ? HunterBowId : id;

    // 同名的加工材料仍叫磨刀石，只迁移原强化石的旧名称。
    internal static string RestoreName(string id, string savedName) =>
        id == "doc_accessory_324" && savedName == "磨刀石" ? "青燧石" : savedName;

    private static readonly List<EquipmentDefinition> definitions = new();
    private static readonly Dictionary<string,EquipmentDefinition> byId = new();

    static EquipmentRegistry()
    {
        Register(CreateRustyDagger());
        Register(CreateIronSword());
        Register(CreateLeatherArmor());
        Register(CreateHunterBow());
        RegisterDocumentedRankCoverage();
    }

    public static IReadOnlyList<EquipmentDefinition> Definitions => definitions;

    public static bool Register(EquipmentDefinition definition)
    {
        if (definition == null || string.IsNullOrWhiteSpace(definition.id)) return false;
        definition.rank = EquipmentQualityRules.ClampRank(definition.rank);
        foreach (EquipmentDefinition existing in definitions)
        {
            if (existing.id == definition.id || (existing.rank == definition.rank &&
                existing.category == definition.category && existing.displayName == definition.displayName))
                return false;
        }

        definition.quality = EquipmentQualityRules.ClampQuality(definition.quality);
        definition.value = Mathf.Max(0, definition.value);
        definition.magicValue = Mathf.Clamp(Mathf.Max(0, definition.magicValue), 0,
            EquipmentProcessingRules.MaxMagicValue);
        definition.magicCapacity = Mathf.Clamp(definition.magicCapacity, 0, EquipmentProcessingRules.MaxMagicValue);
        if (definition.baseCombatStats == null || definition.baseCombatStats.IsEmpty)
        {
            definition.baseCombatStats = EquipmentCombatStatsCatalog.Find(
                definition.category, definition.displayName, definition.rank);
        }
        EquipmentCraftRequirementCatalog.Apply(definition);

        definition.craftTimeSeconds = EconomyRules.ForgeSeconds(definition.rank);

        definitions.Add(definition);
        byId.Add(definition.id, definition);
        return true;
    }

    public static EquipmentDefinition Find(string definitionId)
    {
        return definitionId!=null && byId.TryGetValue(definitionId,out var definition) ? definition : null;
    }

    public static EquipmentItem Craft(string definitionId)
    {
        EquipmentDefinition definition = Find(definitionId);
        return definition?.CreateInstance();
    }

    private static EquipmentDefinition CreateRustyDagger()
    {
        return new EquipmentDefinition
        {
            id = "rusty_dagger_001",
            displayName = "锈刃小刀",
            category = "匕首",
            type = EquipmentType.Weapon,
            rank = 1,
            quality = EquipmentQualityRules.DefaultQuality,
            value = 80,
            color = new Color(0.60f, 0.55f, 0.50f),
            craftRequirements = new List<EquipmentCraftRequirement>(),
            materialRequirements = new List<EquipmentMaterialRequirement> { Material("铁矿", 8) }
        };
    }

    private static EquipmentDefinition CreateIronSword()
    {
        return new EquipmentDefinition
        {
            id = "iron_sword_001",
            displayName = "铁剑",
            category = "剑",
            type = EquipmentType.Weapon,
            rank = 1,
            quality = EquipmentQualityRules.DefaultQuality,
            value = 70,
            color = new Color(0.68f, 0.70f, 0.66f),
            craftRequirements = new List<EquipmentCraftRequirement>(),
            materialRequirements = new List<EquipmentMaterialRequirement> { Material("铁矿", 7) }
        };
    }

    private static EquipmentDefinition CreateLeatherArmor()
    {
        return new EquipmentDefinition
        {
            id = "leather_armor_001",
            displayName = "生皮甲",
            category = "皮甲",
            type = EquipmentType.Armor,
            rank = 1,
            quality = EquipmentQualityRules.DefaultQuality,
            value = 100,
            color = new Color(0.55f, 0.34f, 0.20f),
            craftRequirements = new List<EquipmentCraftRequirement>(),
            materialRequirements = new List<EquipmentMaterialRequirement> { Material("生鞣兽皮", 10) }
        };
    }

    private static EquipmentDefinition CreateHunterBow()
    {
        return new EquipmentDefinition
        {
            id = HunterBowId,
            displayName = "猎弓",
            category = "弓",
            type = EquipmentType.Weapon,
            rank = 1,
            quality = EquipmentQualityRules.DefaultQuality,
            value = 90,
            color = new Color(0.45f, 0.30f, 0.14f),
            craftRequirements = new List<EquipmentCraftRequirement>(),
            materialRequirements = new List<EquipmentMaterialRequirement> { Material("橡木", 8), Material("野鼬绒", 1) }
        };
    }

    private static EquipmentMaterialRequirement Material(string name, int amount)
    {
        return new EquipmentMaterialRequirement(ItemRegistry.GetMaterialId(name), name, amount);
    }

    private static EquipmentDefinition DocumentedEquipment(string id, string name, string category,
        EquipmentType type, int rank, int value, Color color, params EquipmentMaterialRequirement[] materials)
    {
        return new EquipmentDefinition
        {
            id = id,
            displayName = name,
            category = category,
            type = type,
            rank = rank,
            quality = EquipmentQualityRules.DefaultQuality,
            value = value,
            color = color,
            craftRequirements = new List<EquipmentCraftRequirement>(),
            materialRequirements = new List<EquipmentMaterialRequirement>(materials)
        };
    }

    /// <summary>
    /// Keeps every market equipment category populated at all seven ranks.
    /// Names, values and recipes are selected directly from docs/equipments.txt.
    /// </summary>
    private static void RegisterDocumentedRankCoverage()
    {
        Color weapon = new(0.62f, 0.64f, 0.68f);
        Color armor = new(0.48f, 0.34f, 0.22f);
        Color accessory = new(0.68f, 0.58f, 0.30f);

        Register(DocumentedEquipment("doc_dagger_02", "猎鹿匕首", "匕首", EquipmentType.Weapon, 2, 140, weapon,
            Material("铜矿", 12), Material("松木", 2)));
        Register(DocumentedEquipment("doc_dagger_01_bone", "兽骨短匕", "匕首", EquipmentType.Weapon, 1, 80, weapon,
            Material("碎兽骨", 7), Material("橡木", 1)));
        Register(DocumentedEquipment("doc_dagger_04_mist", "雾影短匕", "匕首", EquipmentType.Weapon, 2, 200, weapon,
            Material("铁矿", 10), Material("生鞣兽皮", 10)));
        Register(DocumentedEquipment("doc_dagger_03_crow", "寒鸦之喙", "匕首", EquipmentType.Weapon, 3, 250, weapon,
            Material("白鹿软革", 5), Material("铁矿", 3), Material("橡木", 2)));
        Register(DocumentedEquipment("doc_dagger_03", "蛇牙", "匕首", EquipmentType.Weapon, 3, 380, weapon,
            Material("秘银矿", 8), Material("盘羊角", 1), Material("生鞣兽皮", 2)));
        Register(DocumentedEquipment("doc_dagger_04_throat", "断喉", "匕首", EquipmentType.Weapon, 4, 760, weapon,
            Material("黑铁矿", 2), Material("紫杉木", 2), Material("盘羊角", 12), Material("碎兽骨", 4), Material("白鹿软革", 2)));
        Register(DocumentedEquipment("doc_dagger_04", "影缝", "匕首", EquipmentType.Weapon, 4, 640, weapon,
            Material("黑铁矿", 10), Material("紫杉木", 2), Material("白鹿软革", 2), Material("盘羊角", 2)));
        Register(DocumentedEquipment("doc_dagger_05_owl", "夜枭之眼", "匕首", EquipmentType.Weapon, 5, 1320, weapon,
            Material("秘银矿", 2), Material("白蜡木", 2), Material("猛犸巨骨", 6), Material("翼龙翼膜", 1), Material("盘羊角", 1)));
        Register(DocumentedEquipment("doc_dagger_05", "血蔷薇", "匕首", EquipmentType.Weapon, 5, 1120, weapon,
            Material("星陨铁", 4), Material("月桂木", 1), Material("猛犸巨骨", 1), Material("翼龙翼膜", 1)));
        Register(DocumentedEquipment("doc_dagger_06_skinner", "剥皮者", "匕首", EquipmentType.Weapon, 6, 3200, weapon,
            Material("龙血铁", 2), Material("龙骨木", 2), Material("翼龙翼膜", 13), Material("猛犸巨骨", 3)));
        Register(DocumentedEquipment("doc_dagger_06", "无面者", "匕首", EquipmentType.Weapon, 6, 3040, weapon,
            Material("星陨铁", 11), Material("龙骨木", 2), Material("翼龙翼膜", 4), Material("猛犸巨骨", 2)));
        Register(DocumentedEquipment("doc_dagger_07_moonfall", "月陨", "匕首", EquipmentType.Weapon, 7, 6080, weapon,
            Material("龙血铁", 4), Material("月桂木", 2), Material("贝希摩斯之骨", 7), Material("芬里尔之皮", 1)));
        Register(DocumentedEquipment("doc_dagger_07", "千面之刃", "匕首", EquipmentType.Weapon, 7, 6400, weapon,
            Material("永恒精金", 6), Material("时光古木", 1), Material("芬里尔之皮", 1), Material("贝希摩斯之骨", 1), Material("猛犸巨骨", 4)));

        Register(DocumentedEquipment("doc_sword_01_short", "短剑", "剑", EquipmentType.Weapon, 1, 70, weapon,
            Material("铜矿", 7)));
        Register(DocumentedEquipment("doc_sword_02", "阔剑", "剑", EquipmentType.Weapon, 2, 160, weapon,
            Material("铜矿", 14), Material("橡木", 2)));
        Register(DocumentedEquipment("doc_sword_02_long", "长剑", "剑", EquipmentType.Weapon, 2, 120, weapon,
            Material("铁矿", 6), Material("橡木", 6)));
        Register(DocumentedEquipment("doc_sword_03", "霜纹剑", "剑", EquipmentType.Weapon, 3, 320, weapon,
            Material("黑铁矿", 6), Material("紫杉木", 1), Material("白蜡木", 1)));
        Register(DocumentedEquipment("doc_sword_03_saber", "斩马刀", "剑", EquipmentType.Weapon, 3, 280, weapon,
            Material("黑铁矿", 6), Material("铁矿", 2), Material("松木", 2)));
        Register(DocumentedEquipment("doc_sword_04", "晨曦之刃", "剑", EquipmentType.Weapon, 4, 800, weapon,
            Material("黑铁矿", 16), Material("白蜡木", 2), Material("紫杉木", 2)));
        Register(DocumentedEquipment("doc_sword_04_dusk", "暮色之剑", "剑", EquipmentType.Weapon, 4, 760, weapon,
            Material("秘银矿", 3), Material("白蜡木", 16)));
        Register(DocumentedEquipment("doc_sword_05", "龙焰之剑", "剑", EquipmentType.Weapon, 5, 1520, weapon,
            Material("龙血铁", 7), Material("月桂木", 1), Material("龙骨木", 1), Material("白鹿软革", 2)));
        Register(DocumentedEquipment("doc_sword_05_lionheart", "狮心剑", "剑", EquipmentType.Weapon, 5, 1520, weapon,
            Material("秘银矿", 2), Material("龙骨木", 8), Material("月桂木", 1)));
        Register(DocumentedEquipment("doc_sword_06", "灰烬使者", "剑", EquipmentType.Weapon, 6, 3200, weapon,
            Material("星陨铁", 16), Material("龙骨木", 2), Material("月桂木", 2)));
        Register(DocumentedEquipment("doc_sword_06_oath", "誓约胜利之剑", "剑", EquipmentType.Weapon, 6, 3120, weapon,
            Material("星陨铁", 2), Material("龙骨木", 15), Material("紫杉木", 2), Material("月桂木", 2)));
        Register(DocumentedEquipment("doc_sword_07", "王者之剑", "剑", EquipmentType.Weapon, 7, 5120, weapon,
            Material("坍缩之核", 5), Material("不朽古木", 1), Material("时光古木", 1), Material("翼龙翼膜", 4)));
        Register(DocumentedEquipment("doc_sword_07_ragnarok", "诸神黄昏", "剑", EquipmentType.Weapon, 7, 4800, weapon,
            Material("龙血铁", 2), Material("不朽古木", 5), Material("芬里尔之皮", 1), Material("时光古木", 1)));

        Register(DocumentedEquipment("doc_leather_02", "硬皮甲", "皮甲", EquipmentType.Armor, 2, 200, armor,
            Material("生鞣兽皮", 18), Material("铁矿", 2)));
        Register(DocumentedEquipment("doc_leather_03", "游侠轻甲", "皮甲", EquipmentType.Armor, 3, 380, armor,
            Material("白鹿软革", 8), Material("秘银矿", 1), Material("铁矿", 2)));
        Register(DocumentedEquipment("doc_leather_04", "影行甲", "皮甲", EquipmentType.Armor, 4, 640, armor,
            Material("白鹿软革", 12), Material("黑铁矿", 2), Material("秘银矿", 2)));
        Register(DocumentedEquipment("doc_leather_05", "龙皮甲", "皮甲", EquipmentType.Armor, 5, 1120, armor,
            Material("翼龙翼膜", 5), Material("龙血铁", 1), Material("星陨铁", 1)));
        Register(DocumentedEquipment("doc_leather_06", "魅影甲", "皮甲", EquipmentType.Armor, 6, 2240, armor,
            Material("翼龙翼膜", 10), Material("星陨铁", 2), Material("龙血铁", 2)));
        Register(DocumentedEquipment("doc_leather_07", "无影甲", "皮甲", EquipmentType.Armor, 7, 3840, armor,
            Material("芬里尔之皮", 3), Material("永恒精金", 1), Material("坍缩之核", 1), Material("贝希摩斯之骨", 1)));

        Register(DocumentedEquipment("doc_ring_01", "铜环", "戒指", EquipmentType.Accessory, 1, 100, accessory,
            Material("铜矿", 10)));
        Register(DocumentedEquipment("doc_accessory_352", "铁指环", "戒指", EquipmentType.Accessory, 1, 90, accessory,
            Material("铁矿", 9)));
        Register(DocumentedEquipment("doc_ring_02", "银戒", "戒指", EquipmentType.Accessory, 2, 180, accessory,
            Material("铁矿", 16), Material("魔晶碎片", 2)));
        Register(DocumentedEquipment("doc_accessory_354", "金戒", "戒指", EquipmentType.Accessory, 2, 200, accessory,
            Material("铜矿", 12), Material("魔晶碎片", 8)));
        Register(DocumentedEquipment("doc_ring_03", "宝石戒", "戒指", EquipmentType.Accessory, 3, 380, accessory,
            Material("秘银矿", 8), Material("魔力结晶", 1), Material("荧火残灵", 2)));
        Register(DocumentedEquipment("doc_accessory_356", "蛇戒", "戒指", EquipmentType.Accessory, 3, 330, accessory,
            Material("幽蓝冷焰", 7), Material("铜矿", 3), Material("魔晶碎片", 2)));
        Register(DocumentedEquipment("doc_ring_04", "月辉戒", "戒指", EquipmentType.Accessory, 4, 780, accessory,
            Material("秘银矿", 11), Material("魔力结晶", 2), Material("霜隼羽", 2), Material("幽蓝冷焰", 4), Material("荧火残灵", 2)));
        Register(DocumentedEquipment("doc_accessory_358", "星痕戒", "戒指", EquipmentType.Accessory, 4, 580, accessory,
            Material("黑铁矿", 3), Material("魔力结晶", 2), Material("霜隼羽", 1), Material("幽蓝冷焰", 8), Material("荧火残灵", 2)));
        Register(DocumentedEquipment("doc_ring_05", "龙戒", "戒指", EquipmentType.Accessory, 5, 1440, accessory,
            Material("星陨铁", 5), Material("龙息魔石", 1), Material("狮鹫羽", 1), Material("星坠之忆", 1), Material("幽蓝冷焰", 4)));
        Register(DocumentedEquipment("doc_accessory_360", "黑曜戒", "戒指", EquipmentType.Accessory, 5, 1600, accessory,
            Material("黑铁矿", 1), Material("魔力结晶", 1), Material("霜隼羽", 1), Material("星坠之忆", 9), Material("幽蓝冷焰", 1)));
        Register(DocumentedEquipment("doc_ring_06", "命运之戒", "戒指", EquipmentType.Accessory, 6, 3200, accessory,
            Material("龙血铁", 11), Material("龙息魔石", 2), Material("狮鹫羽", 2), Material("星坠之忆", 5)));
        Register(DocumentedEquipment("doc_accessory_362", "吸魂戒", "戒指", EquipmentType.Accessory, 6, 3040, accessory,
            Material("龙血铁", 3), Material("龙息魔石", 2), Material("狮鹫羽", 1), Material("星坠之忆", 13)));
        Register(DocumentedEquipment("doc_ring_07", "无界之戒", "戒指", EquipmentType.Accessory, 7, 4160, accessory,
            Material("坍缩之核", 3), Material("混沌魔石", 1), Material("不死鸟羽", 1), Material("万象回响", 1), Material("星坠之忆", 2)));
        Register(DocumentedEquipment("doc_accessory_364", "混沌之戒", "戒指", EquipmentType.Accessory, 7, 4160, accessory,
            Material("星陨铁", 3), Material("龙息魔石", 1), Material("狮鹫羽", 1), Material("万象回响", 5), Material("星坠之忆", 1)));
        RegisterDocumentedArmorCoverage();
        RegisterDocumentedSpecialWeaponCoverage();
        RegisterDocumentedAccessories(accessory);
    }

    /// <summary>Registers the armor categories documented in docs/equipments.txt so their blueprints and icons are usable in-game.</summary>
    private static void RegisterDocumentedArmorCoverage()
    {
        Color armor = new(0.48f, 0.34f, 0.22f);
        Register(DocumentedEquipment("doc_armor_155", "布帽", "帽子", EquipmentType.Helmet, 1, 100, armor, Material("野鼬绒", 10)));
        Register(DocumentedEquipment("doc_armor_156", "草帽", "帽子", EquipmentType.Helmet, 1, 70, armor, Material("野鼬绒", 7)));
        Register(DocumentedEquipment("doc_armor_157", "皮帽", "帽子", EquipmentType.Helmet, 2, 140, armor, Material("野鼬绒", 9), Material("荧火残灵", 5)));
        Register(DocumentedEquipment("doc_armor_158", "风帽", "帽子", EquipmentType.Helmet, 2, 130, armor, Material("野鼬绒", 3), Material("荧火残灵", 10)));
        Register(DocumentedEquipment("doc_armor_159", "旅者兜帽", "帽子", EquipmentType.Helmet, 3, 290, armor, Material("霜隼羽", 5), Material("幽蓝冷焰", 1), Material("荧火残灵", 5)));
        Register(DocumentedEquipment("doc_armor_160", "猎鹿帽", "帽子", EquipmentType.Helmet, 3, 300, armor, Material("野鼬绒", 4), Material("幽蓝冷焰", 6), Material("荧火残灵", 2)));
        Register(DocumentedEquipment("doc_armor_161", "巫师尖帽", "帽子", EquipmentType.Helmet, 4, 600, armor, Material("霜隼羽", 11), Material("幽蓝冷焰", 4)));
        Register(DocumentedEquipment("doc_armor_162", "暗影兜帽", "帽子", EquipmentType.Helmet, 4, 520, armor, Material("霜隼羽", 3), Material("幽蓝冷焰", 10)));
        Register(DocumentedEquipment("doc_armor_163", "星织兜帽", "帽子", EquipmentType.Helmet, 5, 1200, armor, Material("狮鹫羽", 6), Material("星坠之忆", 1), Material("幽蓝冷焰", 2)));
        Register(DocumentedEquipment("doc_armor_164", "夜行帽", "帽子", EquipmentType.Helmet, 5, 1400, armor, Material("霜隼羽", 4), Material("星坠之忆", 7), Material("幽蓝冷焰", 3)));
        Register(DocumentedEquipment("doc_armor_165", "智者之冠", "帽子", EquipmentType.Helmet, 6, 3200, armor, Material("狮鹫羽", 15), Material("星坠之忆", 5)));
        Register(DocumentedEquipment("doc_armor_166", "鸦羽帽", "帽子", EquipmentType.Helmet, 6, 2400, armor, Material("狮鹫羽", 3), Material("星坠之忆", 11), Material("幽蓝冷焰", 4)));
        Register(DocumentedEquipment("doc_armor_167", "无面兜帽", "帽子", EquipmentType.Helmet, 7, 6080, armor, Material("不死鸟羽", 7), Material("万象回响", 1), Material("星坠之忆", 2), Material("芬里尔之皮", 1)));
        Register(DocumentedEquipment("doc_armor_168", "命运之帽", "帽子", EquipmentType.Helmet, 7, 6400, armor, Material("狮鹫羽", 3), Material("万象回响", 9), Material("星坠之忆", 1)));
        Register(DocumentedEquipment("doc_armor_169", "皮盔", "头盔", EquipmentType.Helmet, 1, 70, armor, Material("生鞣兽皮", 6), Material("碎兽骨", 1)));
        Register(DocumentedEquipment("doc_armor_170", "铁盔", "头盔", EquipmentType.Helmet, 1, 80, armor, Material("铁矿", 8)));
        Register(DocumentedEquipment("doc_armor_171", "锁子盔", "头盔", EquipmentType.Helmet, 2, 180, armor, Material("铜矿", 16), Material("生鞣兽皮", 2)));
        Register(DocumentedEquipment("doc_armor_172", "半面盔", "头盔", EquipmentType.Helmet, 2, 180, armor, Material("铁矿", 9), Material("生鞣兽皮", 9)));
        Register(DocumentedEquipment("doc_armor_173", "覆面盔", "头盔", EquipmentType.Helmet, 3, 370, armor, Material("黑铁矿", 7), Material("盘羊角", 1), Material("生鞣兽皮", 5)));
        Register(DocumentedEquipment("doc_armor_174", "骑士盔", "头盔", EquipmentType.Helmet, 3, 320, armor, Material("白鹿软革", 7), Material("铁矿", 3), Material("碎兽骨", 1)));
        Register(DocumentedEquipment("doc_armor_175", "龙鳞盔", "头盔", EquipmentType.Helmet, 4, 640, armor, Material("秘银矿", 9), Material("盘羊角", 2), Material("白鹿软革", 5)));
        Register(DocumentedEquipment("doc_armor_176", "黑铁盔", "头盔", EquipmentType.Helmet, 4, 640, armor, Material("秘银矿", 3), Material("盘羊角", 2), Material("白鹿软革", 11)));
        Register(DocumentedEquipment("doc_armor_177", "狮鹫盔", "头盔", EquipmentType.Helmet, 5, 1520, armor, Material("星陨铁", 7), Material("猛犸巨骨", 1), Material("翼龙翼膜", 1), Material("白鹿软革", 2)));
        Register(DocumentedEquipment("doc_armor_178", "霜盔", "头盔", EquipmentType.Helmet, 5, 1400, armor, Material("黑铁矿", 3), Material("盘羊角", 2), Material("翼龙翼膜", 7), Material("白鹿软革", 2)));
        Register(DocumentedEquipment("doc_armor_179", "血誓盔", "头盔", EquipmentType.Helmet, 6, 3200, armor, Material("龙血铁", 13), Material("猛犸巨骨", 2), Material("翼龙翼膜", 4), Material("白鹿软革", 4)));
        Register(DocumentedEquipment("doc_armor_180", "梦魇盔", "头盔", EquipmentType.Helmet, 6, 3200, armor, Material("龙血铁", 3), Material("猛犸巨骨", 2), Material("翼龙翼膜", 15)));
        Register(DocumentedEquipment("doc_armor_181", "不死者之盔", "头盔", EquipmentType.Helmet, 7, 6080, armor, Material("坍缩之核", 7), Material("贝希摩斯之骨", 1), Material("芬里尔之皮", 1), Material("翼龙翼膜", 2)));
        Register(DocumentedEquipment("doc_armor_182", "皇帝盔", "头盔", EquipmentType.Helmet, 7, 6080, armor, Material("星陨铁", 2), Material("猛犸巨骨", 2), Material("芬里尔之皮", 8), Material("翼龙翼膜", 2)));
        Register(DocumentedEquipment("doc_armor_183", "学徒袍", "法袍", EquipmentType.Armor, 1, 80, armor, Material("野鼬绒", 7), Material("荧火残灵", 1)));
        Register(DocumentedEquipment("doc_armor_184", "粗布袍", "法袍", EquipmentType.Armor, 1, 70, armor, Material("野鼬绒", 7)));
        Register(DocumentedEquipment("doc_armor_185", "元素长袍", "法袍", EquipmentType.Armor, 2, 200, armor, Material("野鼬绒", 18), Material("魔晶碎片", 2)));
        Register(DocumentedEquipment("doc_armor_186", "旅者袍", "法袍", EquipmentType.Armor, 2, 140, armor, Material("野鼬绒", 2), Material("荧火残灵", 12)));
        Register(DocumentedEquipment("doc_armor_187", "贤者长袍", "法袍", EquipmentType.Armor, 3, 280, armor, Material("霜隼羽", 5), Material("幽蓝冷焰", 1), Material("荧火残灵", 4)));
        Register(DocumentedEquipment("doc_armor_188", "月光袍", "法袍", EquipmentType.Armor, 3, 390, armor, Material("野鼬绒", 4), Material("幽蓝冷焰", 8), Material("荧火残灵", 3)));
        Register(DocumentedEquipment("doc_armor_189", "星辉袍", "法袍", EquipmentType.Armor, 4, 760, armor, Material("霜隼羽", 15), Material("幽蓝冷焰", 4)));
        Register(DocumentedEquipment("doc_armor_190", "暗影袍", "法袍", EquipmentType.Armor, 4, 780, armor, Material("霜隼羽", 2), Material("幽蓝冷焰", 15), Material("荧火残灵", 2), Material("魔力结晶", 2)));
        Register(DocumentedEquipment("doc_armor_191", "巫师袍", "法袍", EquipmentType.Armor, 5, 1280, armor, Material("狮鹫羽", 6), Material("星坠之忆", 1), Material("龙息魔石", 1)));
        Register(DocumentedEquipment("doc_armor_192", "虚空织袍", "法袍", EquipmentType.Armor, 5, 1520, armor, Material("霜隼羽", 4), Material("星坠之忆", 8), Material("幽蓝冷焰", 2)));
        Register(DocumentedEquipment("doc_armor_193", "时空袍", "法袍", EquipmentType.Armor, 6, 3040, armor, Material("狮鹫羽", 13), Material("星坠之忆", 6)));
        Register(DocumentedEquipment("doc_armor_194", "深渊袍", "法袍", EquipmentType.Armor, 6, 2240, armor, Material("狮鹫羽", 3), Material("星坠之忆", 9), Material("龙息魔石", 2)));
        Register(DocumentedEquipment("doc_armor_195", "世界织袍", "法袍", EquipmentType.Armor, 7, 5760, armor, Material("不死鸟羽", 7), Material("混沌魔石", 1), Material("万象回响", 1)));
        Register(DocumentedEquipment("doc_armor_196", "寂灭袍", "法袍", EquipmentType.Armor, 7, 5440, armor, Material("狮鹫羽", 2), Material("万象回响", 7), Material("混沌魔石", 1)));
        Register(DocumentedEquipment("doc_armor_198", "软革甲", "皮甲", EquipmentType.Armor, 1, 70, armor, Material("生鞣兽皮", 7)));
        Register(DocumentedEquipment("doc_armor_200", "猎装", "皮甲", EquipmentType.Armor, 2, 140, armor, Material("生鞣兽皮", 12), Material("铜矿", 2)));
        Register(DocumentedEquipment("doc_armor_202", "蛇皮甲", "皮甲", EquipmentType.Armor, 3, 380, armor, Material("生鞣兽皮", 2), Material("黑铁矿", 8), Material("秘银矿", 1)));
        Register(DocumentedEquipment("doc_armor_204", "夜行皮甲", "皮甲", EquipmentType.Armor, 4, 560, armor, Material("白鹿软革", 3), Material("秘银矿", 9), Material("黑铁矿", 2)));
        Register(DocumentedEquipment("doc_armor_206", "梦魇皮甲", "皮甲", EquipmentType.Armor, 5, 1520, armor, Material("白鹿软革", 2), Material("星陨铁", 8), Material("龙血铁", 1)));
        Register(DocumentedEquipment("doc_armor_208", "噬魂皮甲", "皮甲", EquipmentType.Armor, 6, 2560, armor, Material("翼龙翼膜", 2), Material("龙血铁", 11), Material("星陨铁", 2), Material("黑铁矿", 4)));
        Register(DocumentedEquipment("doc_armor_210", "混沌皮甲", "皮甲", EquipmentType.Armor, 7, 5760, armor, Material("翼龙翼膜", 4), Material("永恒精金", 7), Material("坍缩之核", 1)));
        Register(DocumentedEquipment("doc_armor_211", "铁片甲", "铠甲", EquipmentType.Armor, 1, 70, armor, Material("铁矿", 7)));
        Register(DocumentedEquipment("doc_armor_212", "链甲", "铠甲", EquipmentType.Armor, 1, 90, armor, Material("铜矿", 9)));
        Register(DocumentedEquipment("doc_armor_213", "锁子甲", "铠甲", EquipmentType.Armor, 2, 140, armor, Material("铜矿", 12), Material("碎兽骨", 2)));
        Register(DocumentedEquipment("doc_armor_214", "半身板甲", "铠甲", EquipmentType.Armor, 2, 160, armor, Material("铁矿", 14), Material("生鞣兽皮", 2)));
        Register(DocumentedEquipment("doc_armor_215", "全身板甲", "铠甲", EquipmentType.Armor, 3, 240, armor, Material("黑铁矿", 4), Material("魔力结晶", 1), Material("盘羊角", 1)));
        Register(DocumentedEquipment("doc_armor_216", "骑士甲", "铠甲", EquipmentType.Armor, 3, 380, armor, Material("铜矿", 4), Material("魔力结晶", 8), Material("魔晶碎片", 2)));
        Register(DocumentedEquipment("doc_armor_217", "龙鳞甲", "铠甲", EquipmentType.Armor, 4, 560, armor, Material("秘银矿", 10), Material("魔力结晶", 2), Material("盘羊角", 2)));
        Register(DocumentedEquipment("doc_armor_218", "霜铁甲", "铠甲", EquipmentType.Armor, 4, 560, armor, Material("秘银矿", 2), Material("魔力结晶", 12)));
        Register(DocumentedEquipment("doc_armor_219", "秘银铠甲", "铠甲", EquipmentType.Armor, 5, 1600, armor, Material("龙血铁", 8), Material("龙息魔石", 1), Material("猛犸巨骨", 1)));
        Register(DocumentedEquipment("doc_armor_220", "黑曜甲", "铠甲", EquipmentType.Armor, 5, 1200, armor, Material("秘银矿", 4), Material("龙息魔石", 6), Material("魔力结晶", 2)));
        Register(DocumentedEquipment("doc_armor_221", "血誓铠甲", "铠甲", EquipmentType.Armor, 6, 3200, armor, Material("星陨铁", 15), Material("龙息魔石", 5)));
        Register(DocumentedEquipment("doc_armor_222", "堕落者甲", "铠甲", EquipmentType.Armor, 6, 2080, armor, Material("星陨铁", 3), Material("龙息魔石", 10)));
        Register(DocumentedEquipment("doc_armor_223", "皇帝铠甲", "铠甲", EquipmentType.Armor, 7, 5120, armor, Material("永恒精金", 5), Material("混沌魔石", 1), Material("贝希摩斯之骨", 1), Material("芬里尔之皮", 1)));
        Register(DocumentedEquipment("doc_armor_224", "不死战甲", "铠甲", EquipmentType.Armor, 7, 4160, armor, Material("龙血铁", 2), Material("混沌魔石", 5), Material("贝希摩斯之骨", 1)));
        Register(DocumentedEquipment("doc_armor_225", "铁板甲", "装甲", EquipmentType.Armor, 1, 90, armor, Material("铁矿", 9)));
        Register(DocumentedEquipment("doc_armor_226", "重装甲", "装甲", EquipmentType.Armor, 1, 60, armor, Material("铁矿", 5), Material("生鞣兽皮", 1)));
        Register(DocumentedEquipment("doc_armor_227", "攻城甲", "装甲", EquipmentType.Armor, 2, 200, armor, Material("铁矿", 18), Material("生鞣兽皮", 2)));
        Register(DocumentedEquipment("doc_armor_228", "堡垒甲", "装甲", EquipmentType.Armor, 2, 170, armor, Material("铁矿", 9), Material("碎兽骨", 8)));
        Register(DocumentedEquipment("doc_armor_229", "壁垒甲", "装甲", EquipmentType.Armor, 3, 360, armor, Material("黑铁矿", 7), Material("白鹿软革", 1), Material("盘羊角", 1)));
        Register(DocumentedEquipment("doc_armor_230", "巨人甲", "装甲", EquipmentType.Armor, 3, 370, armor, Material("盘羊角", 8), Material("铜矿", 3), Material("生鞣兽皮", 2)));
        Register(DocumentedEquipment("doc_armor_231", "魔像甲", "装甲", EquipmentType.Armor, 4, 460, armor, Material("黑铁矿", 5), Material("白鹿软革", 2), Material("魔力结晶", 2), Material("盘羊角", 2), Material("魔晶碎片", 2)));
        Register(DocumentedEquipment("doc_armor_232", "黑曜装甲", "装甲", EquipmentType.Armor, 4, 600, armor, Material("秘银矿", 2), Material("白鹿软革", 2), Material("魔力结晶", 10), Material("盘羊角", 1)));
        Register(DocumentedEquipment("doc_armor_233", "龙钢甲", "装甲", EquipmentType.Armor, 5, 1280, armor, Material("星陨铁", 5), Material("翼龙翼膜", 1), Material("猛犸巨骨", 1), Material("龙息魔石", 1)));
        Register(DocumentedEquipment("doc_armor_234", "泰坦甲", "装甲", EquipmentType.Armor, 5, 1600, armor, Material("秘银矿", 2), Material("白鹿软革", 2), Material("龙息魔石", 7), Material("猛犸巨骨", 2)));
        Register(DocumentedEquipment("doc_armor_235", "深渊装甲", "装甲", EquipmentType.Armor, 6, 3040, armor, Material("星陨铁", 11), Material("翼龙翼膜", 2), Material("龙息魔石", 4), Material("猛犸巨骨", 2)));
        Register(DocumentedEquipment("doc_armor_236", "霜巨人甲", "装甲", EquipmentType.Armor, 6, 3040, armor, Material("龙血铁", 3), Material("翼龙翼膜", 2), Material("龙息魔石", 12), Material("猛犸巨骨", 2)));
        Register(DocumentedEquipment("doc_armor_237", "灭世装甲", "装甲", EquipmentType.Armor, 7, 5440, armor, Material("永恒精金", 5), Material("芬里尔之皮", 1), Material("混沌魔石", 1), Material("贝希摩斯之骨", 1), Material("龙息魔石", 2)));
        Register(DocumentedEquipment("doc_armor_238", "世界之甲", "装甲", EquipmentType.Armor, 7, 5440, armor, Material("龙血铁", 4), Material("翼龙翼膜", 2), Material("混沌魔石", 6), Material("贝希摩斯之骨", 1)));
        Register(DocumentedEquipment("doc_armor_239", "布鞋", "鞋子", EquipmentType.Armor, 1, 100, armor, Material("野鼬绒", 10)));
        Register(DocumentedEquipment("doc_armor_240", "草鞋", "鞋子", EquipmentType.Armor, 1, 70, armor, Material("生鞣兽皮", 7)));
        Register(DocumentedEquipment("doc_armor_241", "皮靴", "鞋子", EquipmentType.Armor, 2, 180, armor, Material("生鞣兽皮", 16), Material("野鼬绒", 2)));
        Register(DocumentedEquipment("doc_armor_242", "旅者靴", "鞋子", EquipmentType.Armor, 2, 130, armor, Material("生鞣兽皮", 3), Material("野鼬绒", 10)));
        Register(DocumentedEquipment("doc_armor_243", "游侠靴", "鞋子", EquipmentType.Armor, 3, 360, armor, Material("白鹿软革", 7), Material("霜隼羽", 1), Material("野鼬绒", 4)));
        Register(DocumentedEquipment("doc_armor_244", "软底靴", "鞋子", EquipmentType.Armor, 3, 360, armor, Material("生鞣兽皮", 2), Material("霜隼羽", 8), Material("野鼬绒", 2)));
        Register(DocumentedEquipment("doc_armor_245", "影靴", "鞋子", EquipmentType.Armor, 4, 740, armor, Material("白鹿软革", 13), Material("霜隼羽", 5), Material("野鼬绒", 2)));
        Register(DocumentedEquipment("doc_armor_246", "夜行靴", "鞋子", EquipmentType.Armor, 4, 780, armor, Material("白鹿软革", 3), Material("霜隼羽", 16), Material("野鼬绒", 2)));
        Register(DocumentedEquipment("doc_armor_247", "疾风靴", "鞋子", EquipmentType.Armor, 5, 1440, armor, Material("翼龙翼膜", 7), Material("狮鹫羽", 1), Material("霜隼羽", 4)));
        Register(DocumentedEquipment("doc_armor_248", "风行者之靴", "鞋子", EquipmentType.Armor, 5, 1280, armor, Material("白鹿软革", 2), Material("狮鹫羽", 7), Material("霜隼羽", 2)));
        Register(DocumentedEquipment("doc_armor_249", "无影靴", "鞋子", EquipmentType.Armor, 6, 2880, armor, Material("翼龙翼膜", 13), Material("狮鹫羽", 4), Material("黑铁矿", 4)));
        Register(DocumentedEquipment("doc_armor_250", "逐星靴", "鞋子", EquipmentType.Armor, 6, 3040, armor, Material("翼龙翼膜", 3), Material("狮鹫羽", 16)));
        Register(DocumentedEquipment("doc_armor_251", "瞬息靴", "鞋子", EquipmentType.Armor, 7, 6400, armor, Material("芬里尔之皮", 7), Material("不死鸟羽", 1), Material("坍缩之核", 1), Material("永恒精金", 1)));
        Register(DocumentedEquipment("doc_armor_252", "虚空之靴", "鞋子", EquipmentType.Armor, 7, 5120, armor, Material("翼龙翼膜", 4), Material("不死鸟羽", 5), Material("坍缩之核", 1), Material("永恒精金", 1)));
        Register(DocumentedEquipment("doc_armor_253", "铁靴", "战靴", EquipmentType.Armor, 1, 80, armor, Material("铁矿", 8)));
        Register(DocumentedEquipment("doc_armor_254", "钉靴", "战靴", EquipmentType.Armor, 1, 60, armor, Material("生鞣兽皮", 5), Material("铁矿", 1)));
        Register(DocumentedEquipment("doc_armor_255", "重靴", "战靴", EquipmentType.Armor, 2, 180, armor, Material("生鞣兽皮", 16), Material("铜矿", 2)));
        Register(DocumentedEquipment("doc_armor_256", "骑士靴", "战靴", EquipmentType.Armor, 2, 120, armor, Material("铁矿", 10), Material("生鞣兽皮", 2)));
        Register(DocumentedEquipment("doc_armor_257", "壁垒战靴", "战靴", EquipmentType.Armor, 3, 380, armor, Material("白鹿软革", 8), Material("黑铁矿", 1), Material("野鼬绒", 2)));
        Register(DocumentedEquipment("doc_armor_258", "马刺靴", "战靴", EquipmentType.Armor, 3, 280, armor, Material("霜隼羽", 6), Material("生鞣兽皮", 3), Material("铁矿", 1)));
        Register(DocumentedEquipment("doc_armor_259", "雷音靴", "战靴", EquipmentType.Armor, 4, 520, armor, Material("白鹿软革", 7), Material("秘银矿", 2), Material("霜隼羽", 4)));
        Register(DocumentedEquipment("doc_armor_260", "岩靴", "战靴", EquipmentType.Armor, 4, 480, armor, Material("白鹿软革", 3), Material("秘银矿", 1), Material("霜隼羽", 8)));
        Register(DocumentedEquipment("doc_armor_261", "龙爪靴", "战靴", EquipmentType.Armor, 5, 1200, armor, Material("翼龙翼膜", 5), Material("龙血铁", 1), Material("狮鹫羽", 1), Material("霜隼羽", 2)));
        Register(DocumentedEquipment("doc_armor_262", "践踏者", "战靴", EquipmentType.Armor, 5, 1040, armor, Material("白鹿软革", 2), Material("黑铁矿", 2), Material("狮鹫羽", 5), Material("霜隼羽", 2)));
        Register(DocumentedEquipment("doc_armor_263", "梦魇蹄铁", "战靴", EquipmentType.Armor, 6, 2720, armor, Material("翼龙翼膜", 11), Material("龙血铁", 2), Material("狮鹫羽", 4)));
        Register(DocumentedEquipment("doc_armor_264", "碎地靴", "战靴", EquipmentType.Armor, 6, 2720, armor, Material("翼龙翼膜", 2), Material("星陨铁", 2), Material("狮鹫羽", 13)));
        Register(DocumentedEquipment("doc_armor_265", "泰坦战靴", "战靴", EquipmentType.Armor, 7, 5440, armor, Material("芬里尔之皮", 5), Material("坍缩之核", 1), Material("不死鸟羽", 1), Material("狮鹫羽", 2), Material("贝希摩斯之骨", 1)));
        Register(DocumentedEquipment("doc_armor_266", "灭世之靴", "战靴", EquipmentType.Armor, 7, 5120, armor, Material("翼龙翼膜", 2), Material("星陨铁", 1), Material("不死鸟羽", 7), Material("狮鹫羽", 1)));
        Register(DocumentedEquipment("doc_armor_267", "布手套", "手套", EquipmentType.Armor, 1, 60, armor, Material("野鼬绒", 6)));
        Register(DocumentedEquipment("doc_armor_268", "粗皮手套", "手套", EquipmentType.Armor, 1, 100, armor, Material("生鞣兽皮", 10)));
        Register(DocumentedEquipment("doc_armor_269", "锁子手套", "手套", EquipmentType.Armor, 2, 120, armor, Material("铁矿", 6), Material("生鞣兽皮", 6)));
        Register(DocumentedEquipment("doc_armor_270", "猎手套", "手套", EquipmentType.Armor, 2, 130, armor, Material("生鞣兽皮", 7), Material("铜矿", 6)));
        Register(DocumentedEquipment("doc_armor_271", "箭手手套", "手套", EquipmentType.Armor, 3, 360, armor, Material("白鹿软革", 7), Material("幽蓝冷焰", 1), Material("秘银矿", 1)));
        Register(DocumentedEquipment("doc_armor_272", "精工手套", "手套", EquipmentType.Armor, 3, 380, armor, Material("黑铁矿", 8), Material("生鞣兽皮", 4), Material("荧火残灵", 2)));
        Register(DocumentedEquipment("doc_armor_273", "影织手套", "手套", EquipmentType.Armor, 4, 520, armor, Material("白鹿软革", 6), Material("幽蓝冷焰", 2), Material("黑铁矿", 2), Material("秘银矿", 2), Material("铁矿", 4)));
        Register(DocumentedEquipment("doc_armor_274", "法师手套", "手套", EquipmentType.Armor, 4, 800, armor, Material("白鹿软革", 8), Material("幽蓝冷焰", 8), Material("黑铁矿", 3), Material("秘银矿", 1)));
        Register(DocumentedEquipment("doc_armor_275", "龙鳞手套", "手套", EquipmentType.Armor, 5, 960, armor, Material("翼龙翼膜", 3), Material("星坠之忆", 1), Material("星陨铁", 1), Material("龙血铁", 1)));
        Register(DocumentedEquipment("doc_armor_276", "疾风手套", "手套", EquipmentType.Armor, 5, 1600, armor, Material("白鹿软革", 2), Material("幽蓝冷焰", 2), Material("龙血铁", 7), Material("星陨铁", 2)));
        Register(DocumentedEquipment("doc_armor_277", "无影手套", "手套", EquipmentType.Armor, 6, 2240, armor, Material("翼龙翼膜", 8), Material("星坠之忆", 2), Material("龙血铁", 2), Material("星陨铁", 2)));
        Register(DocumentedEquipment("doc_armor_278", "吸魂手套", "手套", EquipmentType.Armor, 6, 2240, armor, Material("翼龙翼膜", 2), Material("星坠之忆", 2), Material("狮鹫羽", 9), Material("星陨铁", 1)));
        Register(DocumentedEquipment("doc_armor_279", "命运手套", "手套", EquipmentType.Armor, 7, 6400, armor, Material("芬里尔之皮", 6), Material("万象回响", 1), Material("不死鸟羽", 1), Material("永恒精金", 1), Material("坍缩之核", 1)));
        Register(DocumentedEquipment("doc_armor_280", "混沌手套", "手套", EquipmentType.Armor, 7, 4480, armor, Material("翼龙翼膜", 2), Material("星坠之忆", 2), Material("不死鸟羽", 5), Material("永恒精金", 1)));
        Register(DocumentedEquipment("doc_armor_281", "铁护手", "护手", EquipmentType.Armor, 1, 80, armor, Material("铁矿", 8)));
        Register(DocumentedEquipment("doc_armor_282", "链甲护手", "护手", EquipmentType.Armor, 1, 70, armor, Material("铜矿", 7)));
        Register(DocumentedEquipment("doc_armor_283", "重护手", "护手", EquipmentType.Armor, 2, 170, armor, Material("铜矿", 13), Material("碎兽骨", 4)));
        Register(DocumentedEquipment("doc_armor_284", "尖刺护手", "护手", EquipmentType.Armor, 2, 180, armor, Material("铜矿", 2), Material("碎兽骨", 16)));
        Register(DocumentedEquipment("doc_armor_285", "壁垒护手", "护手", EquipmentType.Armor, 3, 360, armor, Material("黑铁矿", 7), Material("盘羊角", 1), Material("碎兽骨", 4)));
        Register(DocumentedEquipment("doc_armor_286", "骑士护手", "护手", EquipmentType.Armor, 3, 340, armor, Material("铁矿", 4), Material("盘羊角", 7), Material("碎兽骨", 2)));
        Register(DocumentedEquipment("doc_armor_287", "雷音护手", "护手", EquipmentType.Armor, 4, 560, armor, Material("秘银矿", 9), Material("盘羊角", 5)));
        Register(DocumentedEquipment("doc_armor_288", "岩拳", "护手", EquipmentType.Armor, 4, 560, armor, Material("秘银矿", 2), Material("盘羊角", 12)));
        Register(DocumentedEquipment("doc_armor_289", "龙爪护手", "护手", EquipmentType.Armor, 5, 1400, armor, Material("星陨铁", 7), Material("猛犸巨骨", 1), Material("盘羊角", 3)));
        Register(DocumentedEquipment("doc_armor_290", "碎骨者", "护手", EquipmentType.Armor, 5, 1360, armor, Material("黑铁矿", 4), Material("猛犸巨骨", 7), Material("盘羊角", 2)));
        Register(DocumentedEquipment("doc_armor_291", "梦魇之握", "护手", EquipmentType.Armor, 6, 3120, armor, Material("龙血铁", 15), Material("猛犸巨骨", 4), Material("盘羊角", 2)));
        Register(DocumentedEquipment("doc_armor_292", "山岳护手", "护手", EquipmentType.Armor, 6, 2560, armor, Material("龙血铁", 2), Material("猛犸巨骨", 14)));
        Register(DocumentedEquipment("doc_armor_293", "泰坦之拳", "护手", EquipmentType.Armor, 7, 5120, armor, Material("坍缩之核", 6), Material("贝希摩斯之骨", 1), Material("芬里尔之皮", 1)));
        Register(DocumentedEquipment("doc_armor_294", "灭世护手", "护手", EquipmentType.Armor, 7, 4480, armor, Material("龙血铁", 4), Material("贝希摩斯之骨", 5), Material("芬里尔之皮", 1)));
        Register(DocumentedEquipment("doc_armor_295", "兽皮甲", "战兽护甲", EquipmentType.Armor, 1, 70, armor, Material("生鞣兽皮", 7)));
        Register(DocumentedEquipment("doc_armor_296", "骨甲", "战兽护甲", EquipmentType.Armor, 1, 90, armor, Material("碎兽骨", 9)));
        Register(DocumentedEquipment("doc_armor_297", "硬革兽甲", "战兽护甲", EquipmentType.Armor, 2, 180, armor, Material("生鞣兽皮", 16), Material("铜矿", 2)));
        Register(DocumentedEquipment("doc_armor_298", "鳞甲", "战兽护甲", EquipmentType.Armor, 2, 130, armor, Material("铜矿", 11), Material("生鞣兽皮", 2)));
        Register(DocumentedEquipment("doc_armor_299", "合金兽甲", "战兽护甲", EquipmentType.Armor, 3, 320, armor, Material("白鹿软革", 6), Material("秘银矿", 1), Material("黑铁矿", 1)));
        Register(DocumentedEquipment("doc_armor_300", "刺甲", "战兽护甲", EquipmentType.Armor, 3, 260, armor, Material("生鞣兽皮", 2), Material("魔力结晶", 5), Material("秘银矿", 1)));
        Register(DocumentedEquipment("doc_armor_301", "魔鳞甲", "战兽护甲", EquipmentType.Armor, 4, 800, armor, Material("白鹿软革", 14), Material("黑铁矿", 2), Material("秘银矿", 2), Material("魔力结晶", 2)));
        Register(DocumentedEquipment("doc_armor_302", "霜狼甲", "战兽护甲", EquipmentType.Armor, 4, 680, armor, Material("白鹿软革", 2), Material("秘银矿", 13), Material("黑铁矿", 2)));
        Register(DocumentedEquipment("doc_armor_303", "龙兽甲", "战兽护甲", EquipmentType.Armor, 5, 1640, armor, Material("翼龙翼膜", 7), Material("龙血铁", 2), Material("星陨铁", 1), Material("黑铁矿", 1)));
        Register(DocumentedEquipment("doc_armor_304", "梦魇鞍甲", "战兽护甲", EquipmentType.Armor, 5, 1440, armor, Material("白鹿软革", 4), Material("龙血铁", 7), Material("星陨铁", 1)));
        Register(DocumentedEquipment("doc_armor_305", "利维坦甲", "战兽护甲", EquipmentType.Armor, 6, 2880, armor, Material("翼龙翼膜", 14), Material("星陨铁", 2), Material("龙血铁", 2)));
        Register(DocumentedEquipment("doc_armor_306", "芬里尔甲", "战兽护甲", EquipmentType.Armor, 6, 2720, armor, Material("翼龙翼膜", 2), Material("星陨铁", 13), Material("龙息魔石", 2)));
        Register(DocumentedEquipment("doc_armor_307", "巨龙甲", "战兽护甲", EquipmentType.Armor, 7, 4480, armor, Material("芬里尔之皮", 5), Material("永恒精金", 1), Material("坍缩之核", 1)));
        Register(DocumentedEquipment("doc_armor_308", "贝希摩斯甲", "战兽护甲", EquipmentType.Armor, 7, 5120, armor, Material("翼龙翼膜", 4), Material("混沌魔石", 5), Material("坍缩之核", 1), Material("永恒精金", 1)));
        Register(DocumentedEquipment("doc_armor_309", "木盾", "盾牌", EquipmentType.Shield, 1, 60, armor, Material("橡木", 6)));
        Register(DocumentedEquipment("doc_armor_310", "柳条盾", "盾牌", EquipmentType.Shield, 1, 90, armor, Material("松木", 9)));
        Register(DocumentedEquipment("doc_armor_311", "圆盾", "盾牌", EquipmentType.Shield, 2, 140, armor, Material("橡木", 12), Material("铜矿", 2)));
        Register(DocumentedEquipment("doc_armor_312", "铁盾", "盾牌", EquipmentType.Shield, 2, 180, armor, Material("铁矿", 10), Material("橡木", 8)));
        Register(DocumentedEquipment("doc_armor_313", "骑士盾", "盾牌", EquipmentType.Shield, 3, 400, armor, Material("紫杉木", 8), Material("秘银矿", 1), Material("生鞣兽皮", 4)));
        Register(DocumentedEquipment("doc_armor_314", "塔盾", "盾牌", EquipmentType.Shield, 3, 240, armor, Material("白鹿软革", 5), Material("松木", 3), Material("铁矿", 1)));
        Register(DocumentedEquipment("doc_armor_315", "龙鳞盾", "盾牌", EquipmentType.Shield, 4, 500, armor, Material("白蜡木", 3), Material("黑铁矿", 2), Material("盘羊角", 2), Material("白鹿软革", 5), Material("生鞣兽皮", 2)));
        Register(DocumentedEquipment("doc_armor_316", "黑铁盾", "盾牌", EquipmentType.Shield, 4, 540, armor, Material("白蜡木", 3), Material("黑铁矿", 2), Material("盘羊角", 1), Material("白鹿软革", 7), Material("生鞣兽皮", 2)));
        Register(DocumentedEquipment("doc_armor_317", "秘银盾", "盾牌", EquipmentType.Shield, 5, 1600, armor, Material("月桂木", 6), Material("龙血铁", 1), Material("猛犸巨骨", 1), Material("翼龙翼膜", 1), Material("白鹿软革", 4)));
        Register(DocumentedEquipment("doc_armor_318", "壁垒盾", "盾牌", EquipmentType.Shield, 5, 1280, armor, Material("紫杉木", 1), Material("秘银矿", 1), Material("盘羊角", 1), Material("翼龙翼膜", 7), Material("白鹿软革", 1)));
        Register(DocumentedEquipment("doc_armor_319", "血誓盾", "盾牌", EquipmentType.Shield, 6, 2480, armor, Material("龙骨木", 7), Material("星陨铁", 2), Material("猛犸巨骨", 2), Material("翼龙翼膜", 4), Material("白鹿软革", 2)));
        Register(DocumentedEquipment("doc_armor_320", "梦魇盾", "盾牌", EquipmentType.Shield, 6, 2800, armor, Material("龙骨木", 3), Material("星陨铁", 2), Material("猛犸巨骨", 1), Material("翼龙翼膜", 11), Material("白鹿软革", 2)));
        Register(DocumentedEquipment("doc_armor_321", "皇帝盾", "盾牌", EquipmentType.Shield, 7, 5440, armor, Material("时光古木", 5), Material("坍缩之核", 1), Material("贝希摩斯之骨", 1), Material("芬里尔之皮", 1), Material("翼龙翼膜", 2)));
        Register(DocumentedEquipment("doc_armor_322", "不死者之盾", "盾牌", EquipmentType.Shield, 7, 5440, armor, Material("月桂木", 3), Material("龙血铁", 1), Material("猛犸巨骨", 1), Material("芬里尔之皮", 7), Material("翼龙翼膜", 1)));
    }


    private static void RegisterDocumentedSpecialWeaponCoverage()
    {
        Color battleaxeColor = new(0.56f, 0.38f, 0.18f);
        Color warhammerColor = new(0.42f, 0.44f, 0.48f);
        Color spearColor = new(0.48f, 0.56f, 0.62f);
        Color bowColor = new(0.46f, 0.28f, 0.14f);
        Color crossbowColor = new(0.30f, 0.24f, 0.18f);
        Color musketColor = new(0.30f, 0.32f, 0.34f);
        Color cannonColor = new(0.22f, 0.25f, 0.28f);
        Color staffColor = new(0.40f, 0.24f, 0.58f);
        Color beastColor = new(0.58f, 0.42f, 0.24f);

        Register(DocumentedEquipment("doc_battleaxe_woodcutter", "伐木斧", "战斧", EquipmentType.Weapon, 1, 100, battleaxeColor, Material("铁矿", 9), Material("橡木", 1)));
        Register(DocumentedEquipment("doc_battleaxe_hatchet", "单手斧", "战斧", EquipmentType.Weapon, 1, 80, battleaxeColor, Material("铜矿", 8)));
        Register(DocumentedEquipment("doc_battleaxe_war", "战斧", "战斧", EquipmentType.Weapon, 2, 200, battleaxeColor, Material("铁矿", 18), Material("松木", 2)));
        Register(DocumentedEquipment("doc_battleaxe_wavebreaker", "断浪斧", "战斧", EquipmentType.Weapon, 2, 160, battleaxeColor, Material("铁矿", 14), Material("橡木", 2)));
        Register(DocumentedEquipment("doc_battleaxe_rocksplitter", "裂岩斧", "战斧", EquipmentType.Weapon, 3, 400, battleaxeColor, Material("秘银矿", 8), Material("白蜡木", 1), Material("生鞣兽皮", 4)));
        Register(DocumentedEquipment("doc_battleaxe_mountain", "劈山斧", "战斧", EquipmentType.Weapon, 3, 380, battleaxeColor, Material("黑铁矿", 8), Material("橡木", 3), Material("生鞣兽皮", 3)));
        Register(DocumentedEquipment("doc_battleaxe_bloodthirst", "嗜血斧", "战斧", EquipmentType.Weapon, 4, 780, battleaxeColor, Material("黑铁矿", 13), Material("紫杉木", 2), Material("白鹿软革", 4), Material("生鞣兽皮", 2)));
        Register(DocumentedEquipment("doc_battleaxe_fury", "狂怒之斧", "战斧", EquipmentType.Weapon, 4, 520, battleaxeColor, Material("黑铁矿", 2), Material("紫杉木", 1), Material("白鹿软革", 10)));
        Register(DocumentedEquipment("doc_battleaxe_skullcrusher", "碎颅者", "战斧", EquipmentType.Weapon, 5, 1200, battleaxeColor, Material("星陨铁", 5), Material("龙骨木", 1), Material("翼龙翼膜", 1), Material("白鹿软革", 2)));
        Register(DocumentedEquipment("doc_battleaxe_northern", "北境之斧", "战斧", EquipmentType.Weapon, 5, 1440, battleaxeColor, Material("秘银矿", 2), Material("白蜡木", 1), Material("翼龙翼膜", 8), Material("白鹿软革", 1)));
        Register(DocumentedEquipment("doc_battleaxe_bloodfang", "血牙", "战斧", EquipmentType.Weapon, 6, 3040, battleaxeColor, Material("龙血铁", 13), Material("龙骨木", 2), Material("翼龙翼膜", 4)));
        Register(DocumentedEquipment("doc_battleaxe_calamity", "灾厄之斧", "战斧", EquipmentType.Weapon, 6, 2800, battleaxeColor, Material("龙血铁", 2), Material("月桂木", 2), Material("翼龙翼膜", 13), Material("白鹿软革", 2)));
        Register(DocumentedEquipment("doc_battleaxe_skyswallow", "吞天者", "战斧", EquipmentType.Weapon, 7, 4160, battleaxeColor, Material("永恒精金", 4), Material("不朽古木", 1), Material("芬里尔之皮", 1), Material("翼龙翼膜", 2)));
        Register(DocumentedEquipment("doc_battleaxe_worldrend", "裂世者", "战斧", EquipmentType.Weapon, 7, 6560, battleaxeColor, Material("星陨铁", 2), Material("月桂木", 1), Material("芬里尔之皮", 9), Material("翼龙翼膜", 2)));
        Register(DocumentedEquipment("doc_warhammer_stone", "石槌", "战锤", EquipmentType.Weapon, 1, 60, warhammerColor, Material("碎兽骨", 6)));
        Register(DocumentedEquipment("doc_warhammer_mace", "钉头锤", "战锤", EquipmentType.Weapon, 1, 90, warhammerColor, Material("铁矿", 9)));
        Register(DocumentedEquipment("doc_warhammer_iron", "铁锤", "战锤", EquipmentType.Weapon, 2, 200, warhammerColor, Material("铁矿", 18), Material("松木", 2)));
        Register(DocumentedEquipment("doc_warhammer_gatebreaker", "破城锤", "战锤", EquipmentType.Weapon, 2, 120, warhammerColor, Material("铁矿", 9), Material("橡木", 3)));
        Register(DocumentedEquipment("doc_warhammer_landslide", "山崩", "战锤", EquipmentType.Weapon, 3, 310, warhammerColor, Material("黑铁矿", 6), Material("紫杉木", 1), Material("碎兽骨", 3)));
        Register(DocumentedEquipment("doc_warhammer_earthsplitter", "裂地", "战锤", EquipmentType.Weapon, 3, 270, warhammerColor, Material("黑铁矿", 5), Material("铜矿", 5), Material("橡木", 2)));
        Register(DocumentedEquipment("doc_warhammer_thunder", "雷音", "战锤", EquipmentType.Weapon, 4, 760, warhammerColor, Material("秘银矿", 11), Material("紫杉木", 2), Material("白鹿软革", 2), Material("盘羊角", 4)));
        Register(DocumentedEquipment("doc_warhammer_starbreaker", "碎星", "战锤", EquipmentType.Weapon, 4, 660, warhammerColor, Material("秘银矿", 3), Material("白蜡木", 2), Material("白鹿软革", 2), Material("盘羊角", 9), Material("碎兽骨", 2)));
        Register(DocumentedEquipment("doc_warhammer_mountainshaker", "撼岳", "战锤", EquipmentType.Weapon, 5, 1200, warhammerColor, Material("龙血铁", 4), Material("龙骨木", 1), Material("翼龙翼膜", 1), Material("猛犸巨骨", 1), Material("盘羊角", 2)));
        Register(DocumentedEquipment("doc_warhammer_heavypressure", "重压", "战锤", EquipmentType.Weapon, 5, 1080, warhammerColor, Material("黑铁矿", 2), Material("白蜡木", 2), Material("白鹿软革", 2), Material("猛犸巨骨", 5), Material("盘羊角", 1)));
        Register(DocumentedEquipment("doc_warhammer_titan", "泰坦之握", "战锤", EquipmentType.Weapon, 6, 3040, warhammerColor, Material("星陨铁", 11), Material("月桂木", 2), Material("翼龙翼膜", 2), Material("猛犸巨骨", 4)));
        Register(DocumentedEquipment("doc_warhammer_heartshatter", "碎心之锤", "战锤", EquipmentType.Weapon, 6, 2240, warhammerColor, Material("星陨铁", 3), Material("月桂木", 2), Material("翼龙翼膜", 1), Material("猛犸巨骨", 7), Material("盘羊角", 4)));
        Register(DocumentedEquipment("doc_warhammer_doomfall", "灭顶之锤", "战锤", EquipmentType.Weapon, 7, 4800, warhammerColor, Material("坍缩之核", 4), Material("不朽古木", 1), Material("芬里尔之皮", 1), Material("贝希摩斯之骨", 1), Material("猛犸巨骨", 2)));
        Register(DocumentedEquipment("doc_warhammer_starfall", "星陨", "战锤", EquipmentType.Weapon, 7, 5280, warhammerColor, Material("龙血铁", 2), Material("龙骨木", 1), Material("翼龙翼膜", 1), Material("贝希摩斯之骨", 7), Material("猛犸巨骨", 1)));
        Register(DocumentedEquipment("doc_spear_wood", "木矛", "长矛", EquipmentType.Weapon, 1, 100, spearColor, Material("松木", 10)));
        Register(DocumentedEquipment("doc_spear_harpoon", "鱼叉", "长矛", EquipmentType.Weapon, 1, 70, spearColor, Material("橡木", 7)));
        Register(DocumentedEquipment("doc_spear_hunter", "猎矛", "长矛", EquipmentType.Weapon, 2, 140, spearColor, Material("橡木", 12), Material("铜矿", 2)));
        Register(DocumentedEquipment("doc_spear_short", "短枪", "长矛", EquipmentType.Weapon, 2, 160, spearColor, Material("橡木", 9), Material("铁矿", 7)));
        Register(DocumentedEquipment("doc_spear_cavalry", "骑枪", "长矛", EquipmentType.Weapon, 3, 260, spearColor, Material("白蜡木", 5), Material("秘银矿", 1), Material("碎兽骨", 2)));
        Register(DocumentedEquipment("doc_spear_dragontooth", "龙牙枪", "长矛", EquipmentType.Weapon, 3, 290, spearColor, Material("白蜡木", 6), Material("铁矿", 3), Material("碎兽骨", 2)));
        Register(DocumentedEquipment("doc_spear_skyripper", "裂空", "长矛", EquipmentType.Weapon, 4, 760, spearColor, Material("紫杉木", 13), Material("黑铁矿", 2), Material("盘羊角", 4)));
        Register(DocumentedEquipment("doc_spear_soulseal", "镇魂", "长矛", EquipmentType.Weapon, 4, 820, spearColor, Material("紫杉木", 3), Material("黑铁矿", 2), Material("盘羊角", 15), Material("碎兽骨", 2)));
        Register(DocumentedEquipment("doc_spear_dragonslayer", "屠龙长枪", "长矛", EquipmentType.Weapon, 5, 1600, spearColor, Material("月桂木", 7), Material("龙血铁", 1), Material("猛犸巨骨", 1), Material("盘羊角", 4)));
        Register(DocumentedEquipment("doc_spear_griffin", "狮鹫枪", "长矛", EquipmentType.Weapon, 5, 1280, spearColor, Material("白蜡木", 2), Material("秘银矿", 1), Material("猛犸巨骨", 7), Material("盘羊角", 1)));
        Register(DocumentedEquipment("doc_spear_frost", "寒霜长枪", "长矛", EquipmentType.Weapon, 6, 2400, spearColor, Material("月桂木", 10), Material("龙血铁", 2), Material("猛犸巨骨", 2), Material("盘羊角", 4)));
        Register(DocumentedEquipment("doc_spear_unbreakable", "不毁之枪", "长矛", EquipmentType.Weapon, 6, 3200, spearColor, Material("龙骨木", 3), Material("星陨铁", 2), Material("猛犸巨骨", 15)));
        Register(DocumentedEquipment("doc_spear_gungnir", "冈尼尔", "长矛", EquipmentType.Weapon, 7, 6080, spearColor, Material("时光古木", 7), Material("永恒精金", 1), Material("贝希摩斯之骨", 1), Material("猛犸巨骨", 2)));
        Register(DocumentedEquipment("doc_spear_eternal", "永恒之枪", "长矛", EquipmentType.Weapon, 7, 5280, spearColor, Material("龙骨木", 2), Material("星陨铁", 1), Material("贝希摩斯之骨", 7), Material("猛犸巨骨", 2)));
        Register(DocumentedEquipment("doc_bow_short", "短弓", "弓", EquipmentType.Weapon, 1, 60, bowColor, Material("松木", 6)));
        Register(DocumentedEquipment("doc_bow_long", "长弓", "弓", EquipmentType.Weapon, 2, 140, bowColor, Material("橡木", 9), Material("野鼬绒", 5)));
        Register(DocumentedEquipment("doc_bow_birch", "桦木弓", "弓", EquipmentType.Weapon, 2, 140, bowColor, Material("橡木", 2), Material("野鼬绒", 12)));
        Register(DocumentedEquipment("doc_bow_horn", "角弓", "弓", EquipmentType.Weapon, 3, 280, bowColor, Material("白蜡木", 5), Material("霜隼羽", 1), Material("野鼬绒", 4)));
        Register(DocumentedEquipment("doc_bow_war", "战弓", "弓", EquipmentType.Weapon, 3, 320, bowColor, Material("松木", 2), Material("霜隼羽", 7), Material("野鼬绒", 2)));
        Register(DocumentedEquipment("doc_bow_cloudpiercer", "穿云", "弓", EquipmentType.Weapon, 4, 680, bowColor, Material("紫杉木", 13), Material("霜隼羽", 4)));
        Register(DocumentedEquipment("doc_bow_windchaser", "追风", "弓", EquipmentType.Weapon, 4, 680, bowColor, Material("紫杉木", 3), Material("霜隼羽", 14)));
        Register(DocumentedEquipment("doc_bow_moonfall", "落月", "弓", EquipmentType.Weapon, 5, 1360, bowColor, Material("龙骨木", 7), Material("狮鹫羽", 1), Material("霜隼羽", 2)));
        Register(DocumentedEquipment("doc_bow_frost", "寒霜", "弓", EquipmentType.Weapon, 5, 1520, bowColor, Material("白蜡木", 4), Material("狮鹫羽", 8), Material("霜隼羽", 2)));
        Register(DocumentedEquipment("doc_bow_armybreaker", "破军", "弓", EquipmentType.Weapon, 6, 2240, bowColor, Material("龙骨木", 9), Material("狮鹫羽", 5)));
        Register(DocumentedEquipment("doc_bow_sunpiercer", "贯日", "弓", EquipmentType.Weapon, 6, 2800, bowColor, Material("月桂木", 3), Material("狮鹫羽", 14), Material("霜隼羽", 2)));
        Register(DocumentedEquipment("doc_bow_elvenking", "精灵王之弓", "弓", EquipmentType.Weapon, 7, 6240, bowColor, Material("时光古木", 7), Material("不死鸟羽", 2), Material("狮鹫羽", 3)));
        Register(DocumentedEquipment("doc_bow_starchaser", "逐星", "弓", EquipmentType.Weapon, 7, 6080, bowColor, Material("月桂木", 4), Material("不死鸟羽", 8), Material("狮鹫羽", 2)));
        Register(DocumentedEquipment("doc_crossbow_hand", "手弩", "弩", EquipmentType.Weapon, 1, 80, crossbowColor, Material("松木", 8)));
        Register(DocumentedEquipment("doc_crossbow_hunter", "猎弩", "弩", EquipmentType.Weapon, 1, 80, crossbowColor, Material("松木", 7), Material("铜矿", 1)));
        Register(DocumentedEquipment("doc_crossbow_repeating", "连弩", "弩", EquipmentType.Weapon, 2, 120, crossbowColor, Material("橡木", 10), Material("铜矿", 2)));
        Register(DocumentedEquipment("doc_crossbow_heavy", "重弩", "弩", EquipmentType.Weapon, 2, 200, crossbowColor, Material("铁矿", 12), Material("橡木", 8)));
        Register(DocumentedEquipment("doc_crossbow_armorpiercer", "破甲弩", "弩", EquipmentType.Weapon, 3, 380, crossbowColor, Material("紫杉木", 8), Material("黑铁矿", 1), Material("碎兽骨", 2)));
        Register(DocumentedEquipment("doc_crossbow_power", "劲弩", "弩", EquipmentType.Weapon, 3, 340, crossbowColor, Material("紫杉木", 7), Material("松木", 4), Material("铁矿", 2)));
        Register(DocumentedEquipment("doc_crossbow_soulchaser", "追魂", "弩", EquipmentType.Weapon, 4, 820, crossbowColor, Material("白蜡木", 14), Material("黑铁矿", 2), Material("魔力结晶", 2), Material("生鞣兽皮", 2), Material("盘羊角", 2)));
        Register(DocumentedEquipment("doc_crossbow_rainstorm", "暴雨", "弩", EquipmentType.Weapon, 4, 760, crossbowColor, Material("白蜡木", 3), Material("秘银矿", 2), Material("魔力结晶", 2), Material("白鹿软革", 11), Material("盘羊角", 1)));
        Register(DocumentedEquipment("doc_crossbow_citylink", "连城", "弩", EquipmentType.Weapon, 5, 1600, crossbowColor, Material("龙骨木", 6), Material("龙血铁", 1), Material("龙息魔石", 1), Material("翼龙翼膜", 1), Material("白鹿软革", 4)));
        Register(DocumentedEquipment("doc_crossbow_stonesplitter", "裂石", "弩", EquipmentType.Weapon, 5, 1560, crossbowColor, Material("紫杉木", 2), Material("秘银矿", 2), Material("魔力结晶", 2), Material("盘羊角", 1), Material("猛犸巨骨", 7), Material("翼龙翼膜", 1)));
        Register(DocumentedEquipment("doc_crossbow_soullock", "锁魂", "弩", EquipmentType.Weapon, 6, 3200, crossbowColor, Material("月桂木", 12), Material("星陨铁", 2), Material("龙息魔石", 2), Material("翼龙翼膜", 2), Material("猛犸巨骨", 2)));
        Register(DocumentedEquipment("doc_crossbow_eagleeye", "鹰眼", "弩", EquipmentType.Weapon, 6, 2080, crossbowColor, Material("月桂木", 2), Material("星陨铁", 2), Material("龙息魔石", 2), Material("翼龙翼膜", 6), Material("猛犸巨骨", 1)));
        Register(DocumentedEquipment("doc_crossbow_dragonslayer", "屠龙弩", "弩", EquipmentType.Weapon, 7, 4480, crossbowColor, Material("不朽古木", 3), Material("坍缩之核", 1), Material("混沌魔石", 1), Material("贝希摩斯之骨", 1), Material("芬里尔之皮", 1)));
        Register(DocumentedEquipment("doc_crossbow_shadow", "暗影弩", "弩", EquipmentType.Weapon, 7, 4480, crossbowColor, Material("龙骨木", 2), Material("龙血铁", 1), Material("龙息魔石", 1), Material("贝希摩斯之骨", 5), Material("芬里尔之皮", 1)));
        Register(DocumentedEquipment("doc_musket_flint", "燧石短铳", "火枪", EquipmentType.Weapon, 1, 80, musketColor, Material("铜矿", 7), Material("橡木", 1)));
        Register(DocumentedEquipment("doc_musket_bird", "鸟铳", "火枪", EquipmentType.Weapon, 1, 100, musketColor, Material("铁矿", 10)));
        Register(DocumentedEquipment("doc_musket_long", "长火铳", "火枪", EquipmentType.Weapon, 2, 120, musketColor, Material("铜矿", 10), Material("松木", 2)));
        Register(DocumentedEquipment("doc_musket_double", "双管枪", "火枪", EquipmentType.Weapon, 2, 170, musketColor, Material("铁矿", 9), Material("魔晶碎片", 8)));
        Register(DocumentedEquipment("doc_musket_demonhunter", "猎魔枪", "火枪", EquipmentType.Weapon, 3, 260, musketColor, Material("黑铁矿", 5), Material("魔力结晶", 1), Material("魔晶碎片", 2)));
        Register(DocumentedEquipment("doc_musket_repeating", "连珠枪", "火枪", EquipmentType.Weapon, 3, 280, musketColor, Material("魔力结晶", 6), Material("铁矿", 3), Material("松木", 1)));
        Register(DocumentedEquipment("doc_musket_burst", "爆裂", "火枪", EquipmentType.Weapon, 4, 520, musketColor, Material("黑铁矿", 7), Material("紫杉木", 2), Material("魔力结晶", 4)));
        Register(DocumentedEquipment("doc_musket_thunder", "雷霆", "火枪", EquipmentType.Weapon, 4, 720, musketColor, Material("秘银矿", 3), Material("白蜡木", 2), Material("魔力结晶", 13)));
        Register(DocumentedEquipment("doc_musket_dragonbreath", "龙息", "火枪", EquipmentType.Weapon, 5, 1480, musketColor, Material("星陨铁", 6), Material("龙骨木", 1), Material("龙息魔石", 1), Material("魔力结晶", 5)));
        Register(DocumentedEquipment("doc_musket_annihilation", "湮灭", "火枪", EquipmentType.Weapon, 5, 1360, musketColor, Material("秘银矿", 2), Material("白蜡木", 2), Material("龙息魔石", 7), Material("魔力结晶", 2)));
        Register(DocumentedEquipment("doc_musket_silverbullet", "银弹", "火枪", EquipmentType.Weapon, 6, 2080, musketColor, Material("星陨铁", 7), Material("龙骨木", 2), Material("龙息魔石", 4)));
        Register(DocumentedEquipment("doc_musket_deathwhisper", "死亡低语", "火枪", EquipmentType.Weapon, 6, 2720, musketColor, Material("龙血铁", 2), Material("月桂木", 2), Material("龙息魔石", 13)));
        Register(DocumentedEquipment("doc_musket_endtimes", "终焉", "火枪", EquipmentType.Weapon, 7, 4160, musketColor, Material("坍缩之核", 4), Material("不朽古木", 1), Material("混沌魔石", 1), Material("龙息魔石", 2)));
        Register(DocumentedEquipment("doc_musket_judgment", "审判", "火枪", EquipmentType.Weapon, 7, 5600, musketColor, Material("龙血铁", 2), Material("月桂木", 2), Material("混沌魔石", 7), Material("龙息魔石", 3)));
        Register(DocumentedEquipment("doc_cannon_mortar", "石臼炮", "大炮", EquipmentType.Weapon, 1, 60, cannonColor, Material("铜矿", 6)));
        Register(DocumentedEquipment("doc_cannon_swivel", "回旋炮", "大炮", EquipmentType.Weapon, 1, 80, cannonColor, Material("铁矿", 8)));
        Register(DocumentedEquipment("doc_cannon_iron", "铁炮", "大炮", EquipmentType.Weapon, 2, 140, cannonColor, Material("铁矿", 12), Material("橡木", 2)));
        Register(DocumentedEquipment("doc_cannon_long", "长管炮", "大炮", EquipmentType.Weapon, 2, 130, cannonColor, Material("铁矿", 7), Material("魔晶碎片", 6)));
        Register(DocumentedEquipment("doc_cannon_siege", "攻城炮", "大炮", EquipmentType.Weapon, 3, 350, cannonColor, Material("黑铁矿", 7), Material("魔力结晶", 1), Material("魔晶碎片", 3)));
        Register(DocumentedEquipment("doc_cannon_howitzer", "榴弹炮", "大炮", EquipmentType.Weapon, 3, 400, cannonColor, Material("魔力结晶", 8), Material("铁矿", 5), Material("魔晶碎片", 3)));
        Register(DocumentedEquipment("doc_cannon_thunder", "雷霆", "大炮", EquipmentType.Weapon, 4, 680, cannonColor, Material("黑铁矿", 11), Material("紫杉木", 2), Material("魔力结晶", 4)));
        Register(DocumentedEquipment("doc_cannon_landslide", "山崩", "大炮", EquipmentType.Weapon, 4, 800, cannonColor, Material("秘银矿", 2), Material("白蜡木", 2), Material("魔力结晶", 15), Material("魔晶碎片", 4)));
        Register(DocumentedEquipment("doc_cannon_dragonroar", "龙吼", "大炮", EquipmentType.Weapon, 5, 1120, cannonColor, Material("龙血铁", 4), Material("月桂木", 1), Material("龙息魔石", 1), Material("魔力结晶", 4)));
        Register(DocumentedEquipment("doc_cannon_earthsplitter", "裂地", "大炮", EquipmentType.Weapon, 5, 1480, cannonColor, Material("秘银矿", 2), Material("白蜡木", 1), Material("龙息魔石", 8), Material("魔力结晶", 2)));
        Register(DocumentedEquipment("doc_cannon_sunset", "落日", "大炮", EquipmentType.Weapon, 6, 2400, cannonColor, Material("龙血铁", 9), Material("龙骨木", 2), Material("龙息魔石", 4)));
        Register(DocumentedEquipment("doc_cannon_divinepunishment", "天罚", "大炮", EquipmentType.Weapon, 6, 2160, cannonColor, Material("星陨铁", 3), Material("龙骨木", 2), Material("龙息魔石", 8), Material("魔力结晶", 2)));
        Register(DocumentedEquipment("doc_cannon_doomsbell", "末日钟", "大炮", EquipmentType.Weapon, 7, 4160, cannonColor, Material("永恒精金", 4), Material("时光古木", 1), Material("混沌魔石", 1), Material("龙息魔石", 2)));
        Register(DocumentedEquipment("doc_cannon_requiem", "安魂曲", "大炮", EquipmentType.Weapon, 7, 5760, cannonColor, Material("星陨铁", 2), Material("月桂木", 1), Material("混沌魔石", 8), Material("龙息魔石", 1)));
        Register(DocumentedEquipment("doc_staff_apprentice", "学徒杖", "法杖", EquipmentType.Weapon, 1, 90, staffColor, Material("松木", 8), Material("魔晶碎片", 1)));
        Register(DocumentedEquipment("doc_staff_wood", "木杖", "法杖", EquipmentType.Weapon, 1, 70, staffColor, Material("橡木", 7)));
        Register(DocumentedEquipment("doc_staff_oak", "橡木法杖", "法杖", EquipmentType.Weapon, 2, 180, staffColor, Material("橡木", 16), Material("魔晶碎片", 2)));
        Register(DocumentedEquipment("doc_staff_elemental", "元素杖", "法杖", EquipmentType.Weapon, 2, 120, staffColor, Material("魔晶碎片", 6), Material("橡木", 6)));
        Register(DocumentedEquipment("doc_staff_crystal", "水晶杖", "法杖", EquipmentType.Weapon, 3, 250, staffColor, Material("紫杉木", 5), Material("魔力结晶", 1), Material("荧火残灵", 1)));
        Register(DocumentedEquipment("doc_staff_sage", "贤者杖", "法杖", EquipmentType.Weapon, 3, 310, staffColor, Material("幽蓝冷焰", 6), Material("橡木", 5), Material("魔晶碎片", 2)));
        Register(DocumentedEquipment("doc_staff_moonlight", "月辉", "法杖", EquipmentType.Weapon, 4, 660, staffColor, Material("紫杉木", 7), Material("魔力结晶", 2), Material("狮王之血", 2), Material("幽蓝冷焰", 5), Material("荧火残灵", 2)));
        Register(DocumentedEquipment("doc_staff_starspeech", "星语", "法杖", EquipmentType.Weapon, 4, 700, staffColor, Material("白蜡木", 2), Material("魔力结晶", 2), Material("狮王之血", 1), Material("幽蓝冷焰", 12), Material("荧火残灵", 2)));
        Register(DocumentedEquipment("doc_staff_voodoo", "巫毒", "法杖", EquipmentType.Weapon, 5, 1160, staffColor, Material("龙骨木", 3), Material("龙息魔石", 1), Material("狮鹫之血", 1), Material("星坠之忆", 1), Material("幽蓝冷焰", 5)));
        Register(DocumentedEquipment("doc_staff_chaos", "混沌", "法杖", EquipmentType.Weapon, 5, 1360, staffColor, Material("白蜡木", 3), Material("魔力结晶", 1), Material("狮王之血", 1), Material("星坠之忆", 7), Material("幽蓝冷焰", 1)));
        Register(DocumentedEquipment("doc_staff_myriad", "万象", "法杖", EquipmentType.Weapon, 6, 3200, staffColor, Material("龙骨木", 11), Material("龙息魔石", 2), Material("狮鹫之血", 2), Material("星坠之忆", 5)));
        Register(DocumentedEquipment("doc_staff_silence", "幽寂", "法杖", EquipmentType.Weapon, 6, 3200, staffColor, Material("月桂木", 2), Material("龙息魔石", 2), Material("狮鹫之血", 1), Material("星坠之忆", 15)));
        Register(DocumentedEquipment("doc_staff_archmage", "大法师之杖", "法杖", EquipmentType.Weapon, 7, 6400, staffColor, Material("不朽古木", 6), Material("混沌魔石", 1), Material("泰坦之血", 1), Material("万象回响", 1), Material("星坠之忆", 4)));
        Register(DocumentedEquipment("doc_staff_world", "世界之杖", "法杖", EquipmentType.Weapon, 7, 6400, staffColor, Material("月桂木", 1), Material("龙息魔石", 1), Material("狮鹫之血", 1), Material("万象回响", 9), Material("星坠之忆", 1)));
        Register(DocumentedEquipment("doc_beast_boar", "野猪獠牙", "战兽爪牙", EquipmentType.Weapon, 1, 100, beastColor, Material("碎兽骨", 10)));
        Register(DocumentedEquipment("doc_beast_wolf", "狼牙", "战兽爪牙", EquipmentType.Weapon, 1, 90, beastColor, Material("碎兽骨", 9)));
        Register(DocumentedEquipment("doc_beast_bear", "熊爪", "战兽爪牙", EquipmentType.Weapon, 2, 200, beastColor, Material("碎兽骨", 18), Material("兽血", 2)));
        Register(DocumentedEquipment("doc_beast_eagle", "鹰喙", "战兽爪牙", EquipmentType.Weapon, 2, 140, beastColor, Material("碎兽骨", 12), Material("荧火残灵", 2)));
        Register(DocumentedEquipment("doc_beast_lion", "狮鬃", "战兽爪牙", EquipmentType.Weapon, 3, 380, beastColor, Material("盘羊角", 8), Material("狮王之血", 1), Material("兽血", 2)));
        Register(DocumentedEquipment("doc_beast_python", "蟒牙", "战兽爪牙", EquipmentType.Weapon, 3, 380, beastColor, Material("碎兽骨", 2), Material("狮王之血", 7), Material("幽蓝冷焰", 2)));
        Register(DocumentedEquipment("doc_beast_frostwolf", "霜狼獠牙", "战兽爪牙", EquipmentType.Weapon, 4, 760, beastColor, Material("盘羊角", 13), Material("狮王之血", 6)));
        Register(DocumentedEquipment("doc_beast_crocodile", "岩鳄之颚", "战兽爪牙", EquipmentType.Weapon, 4, 800, beastColor, Material("盘羊角", 4), Material("狮王之血", 14), Material("幽蓝冷焰", 2)));
        Register(DocumentedEquipment("doc_beast_wyvern", "翼龙爪", "战兽爪牙", EquipmentType.Weapon, 5, 1040, beastColor, Material("猛犸巨骨", 4), Material("狮鹫之血", 1), Material("狮王之血", 2), Material("星坠之忆", 1)));
        Register(DocumentedEquipment("doc_beast_nightmare", "梦魇獠牙", "战兽爪牙", EquipmentType.Weapon, 5, 1440, beastColor, Material("盘羊角", 1), Material("狮鹫之血", 8), Material("狮王之血", 3)));
        Register(DocumentedEquipment("doc_beast_leviathan", "利维坦之齿", "战兽爪牙", EquipmentType.Weapon, 6, 3200, beastColor, Material("猛犸巨骨", 16), Material("狮鹫之血", 2), Material("星坠之忆", 2)));
        Register(DocumentedEquipment("doc_beast_fenrir", "芬里尔爪", "战兽爪牙", EquipmentType.Weapon, 6, 2400, beastColor, Material("猛犸巨骨", 3), Material("狮鹫之血", 12)));
        Register(DocumentedEquipment("doc_beast_dragon", "巨龙獠牙", "战兽爪牙", EquipmentType.Weapon, 7, 5760, beastColor, Material("贝希摩斯之骨", 7), Material("泰坦之血", 1), Material("万象回响", 1)));
        Register(DocumentedEquipment("doc_beast_behemoth", "贝希摩斯之颚", "战兽爪牙", EquipmentType.Weapon, 7, 4160, beastColor, Material("猛犸巨骨", 2), Material("泰坦之血", 5), Material("万象回响", 1)));
    }

    private static void RegisterDocumentedAccessories(Color accessory)
    {
        Register(DocumentedEquipment("doc_accessory_323", "粗砾石", "强化石", EquipmentType.Accessory, 1, 90, accessory,
            Material("魔晶碎片", 9)));
        Register(DocumentedEquipment("doc_accessory_324", "青燧石", "强化石", EquipmentType.Accessory, 1, 90, accessory,
            Material("魔晶碎片", 9)));
        Register(DocumentedEquipment("doc_accessory_325", "坚硬石", "强化石", EquipmentType.Accessory, 2, 170, accessory,
            Material("魔晶碎片", 13), Material("荧火残灵", 4)));
        Register(DocumentedEquipment("doc_accessory_326", "淬火石", "强化石", EquipmentType.Accessory, 2, 140, accessory,
            Material("荧火残灵", 11), Material("魔晶碎片", 3)));
        Register(DocumentedEquipment("doc_accessory_327", "精炼石", "强化石", EquipmentType.Accessory, 3, 380, accessory,
            Material("魔力结晶", 8), Material("幽蓝冷焰", 1), Material("荧火残灵", 2)));
        Register(DocumentedEquipment("doc_accessory_328", "磨心石", "强化石", EquipmentType.Accessory, 3, 280, accessory,
            Material("幽蓝冷焰", 6), Material("魔晶碎片", 3), Material("铁矿", 1)));
        Register(DocumentedEquipment("doc_accessory_329", "元素结晶", "强化石", EquipmentType.Accessory, 4, 740, accessory,
            Material("魔力结晶", 13), Material("幽蓝冷焰", 5), Material("荧火残灵", 2)));
        Register(DocumentedEquipment("doc_accessory_330", "魔纹石", "强化石", EquipmentType.Accessory, 4, 520, accessory,
            Material("魔力结晶", 3), Material("幽蓝冷焰", 10)));
        Register(DocumentedEquipment("doc_accessory_331", "星屑石", "强化石", EquipmentType.Accessory, 5, 1520, accessory,
            Material("龙息魔石", 8), Material("星坠之忆", 1), Material("幽蓝冷焰", 2)));
        Register(DocumentedEquipment("doc_accessory_332", "龙血石", "强化石", EquipmentType.Accessory, 5, 1640, accessory,
            Material("魔力结晶", 3), Material("星坠之忆", 9), Material("幽蓝冷焰", 2)));
        Register(DocumentedEquipment("doc_accessory_333", "深渊结晶", "强化石", EquipmentType.Accessory, 6, 2880, accessory,
            Material("龙息魔石", 13), Material("星坠之忆", 5)));
        Register(DocumentedEquipment("doc_accessory_334", "时空碎片", "强化石", EquipmentType.Accessory, 6, 2880, accessory,
            Material("龙息魔石", 2), Material("星坠之忆", 16)));
        Register(DocumentedEquipment("doc_accessory_335", "世界碎片", "强化石", EquipmentType.Accessory, 7, 5120, accessory,
            Material("混沌魔石", 5), Material("万象回响", 1), Material("永恒精金", 1), Material("坍缩之核", 1)));
        Register(DocumentedEquipment("doc_accessory_336", "混沌核心", "强化石", EquipmentType.Accessory, 7, 6080, accessory,
            Material("龙息魔石", 2), Material("万象回响", 7), Material("永恒精金", 2)));
        Register(DocumentedEquipment("doc_accessory_337", "木符", "护身符", EquipmentType.Accessory, 1, 80, accessory,
            Material("松木", 8)));
        Register(DocumentedEquipment("doc_accessory_338", "骨符", "护身符", EquipmentType.Accessory, 1, 60, accessory,
            Material("碎兽骨", 5), Material("荧火残灵", 1)));
        Register(DocumentedEquipment("doc_accessory_339", "铜符", "护身符", EquipmentType.Accessory, 2, 200, accessory,
            Material("铜矿", 18), Material("荧火残灵", 2)));
        Register(DocumentedEquipment("doc_accessory_340", "护身铜牌", "护身符", EquipmentType.Accessory, 2, 160, accessory,
            Material("铜矿", 8), Material("兽血", 8)));
        Register(DocumentedEquipment("doc_accessory_341", "银符", "护身符", EquipmentType.Accessory, 3, 380, accessory,
            Material("魔力结晶", 8), Material("幽蓝冷焰", 1), Material("兽血", 2)));
        Register(DocumentedEquipment("doc_accessory_342", "月长石符", "护身符", EquipmentType.Accessory, 3, 280, accessory,
            Material("狮王之血", 6), Material("魔晶碎片", 3), Material("荧火残灵", 1)));
        Register(DocumentedEquipment("doc_accessory_343", "星辉符", "护身符", EquipmentType.Accessory, 4, 560, accessory,
            Material("魔力结晶", 7), Material("幽蓝冷焰", 2), Material("狮王之血", 4), Material("兽血", 4)));
        Register(DocumentedEquipment("doc_accessory_344", "蛇形符", "护身符", EquipmentType.Accessory, 4, 460, accessory,
            Material("魔力结晶", 3), Material("幽蓝冷焰", 2), Material("狮王之血", 6), Material("兽血", 2)));
        Register(DocumentedEquipment("doc_accessory_345", "龙鳞符", "护身符", EquipmentType.Accessory, 5, 1080, accessory,
            Material("龙息魔石", 4), Material("星坠之忆", 1), Material("狮鹫之血", 1), Material("狮王之血", 3)));
        Register(DocumentedEquipment("doc_accessory_346", "梦魇符", "护身符", EquipmentType.Accessory, 5, 1440, accessory,
            Material("魔力结晶", 2), Material("幽蓝冷焰", 1), Material("狮鹫之血", 8), Material("狮王之血", 1)));
        Register(DocumentedEquipment("doc_accessory_347", "命运之符", "护身符", EquipmentType.Accessory, 6, 3040, accessory,
            Material("龙息魔石", 13), Material("星坠之忆", 2), Material("狮鹫之血", 4)));
        Register(DocumentedEquipment("doc_accessory_348", "渡鸦符", "护身符", EquipmentType.Accessory, 6, 3200, accessory,
            Material("龙息魔石", 3), Material("星坠之忆", 2), Material("狮鹫之血", 15)));
        Register(DocumentedEquipment("doc_accessory_349", "无面符", "护身符", EquipmentType.Accessory, 7, 4640, accessory,
            Material("混沌魔石", 4), Material("万象回响", 1), Material("泰坦之血", 1), Material("狮鹫之血", 5)));
        Register(DocumentedEquipment("doc_accessory_350", "世界之符", "护身符", EquipmentType.Accessory, 7, 6080, accessory,
            Material("龙息魔石", 2), Material("星坠之忆", 2), Material("泰坦之血", 7), Material("狮鹫之血", 2), Material("不死鸟羽", 1)));
        Register(DocumentedEquipment("doc_accessory_365", "入门卷", "技能卷轴", EquipmentType.Accessory, 1, 60, accessory,
            Material("荧火残灵", 6)));
        Register(DocumentedEquipment("doc_accessory_366", "基础卷", "技能卷轴", EquipmentType.Accessory, 1, 100, accessory,
            Material("野鼬绒", 10)));
        Register(DocumentedEquipment("doc_accessory_367", "进阶卷", "技能卷轴", EquipmentType.Accessory, 2, 120, accessory,
            Material("野鼬绒", 10), Material("兽血", 2)));
        Register(DocumentedEquipment("doc_accessory_368", "速成卷", "技能卷轴", EquipmentType.Accessory, 2, 200, accessory,
            Material("野鼬绒", 10), Material("碎兽骨", 10)));
        Register(DocumentedEquipment("doc_accessory_369", "专家卷", "技能卷轴", EquipmentType.Accessory, 3, 400, accessory,
            Material("霜隼羽", 8), Material("狮王之血", 1), Material("幽蓝冷焰", 1)));
        Register(DocumentedEquipment("doc_accessory_370", "秘术卷", "技能卷轴", EquipmentType.Accessory, 3, 300, accessory,
            Material("幽蓝冷焰", 6), Material("野鼬绒", 4), Material("兽血", 2)));
        Register(DocumentedEquipment("doc_accessory_371", "大师卷", "技能卷轴", EquipmentType.Accessory, 4, 760, accessory,
            Material("霜隼羽", 12), Material("狮王之血", 2), Material("幽蓝冷焰", 2), Material("魔晶碎片", 4), Material("魔力结晶", 2)));
        Register(DocumentedEquipment("doc_accessory_372", "禁咒卷", "技能卷轴", EquipmentType.Accessory, 4, 560, accessory,
            Material("霜隼羽", 3), Material("狮王之血", 2), Material("幽蓝冷焰", 6), Material("盘羊角", 2), Material("魔力结晶", 1)));
        Register(DocumentedEquipment("doc_accessory_373", "宗师卷", "技能卷轴", EquipmentType.Accessory, 5, 1600, accessory,
            Material("狮鹫羽", 7), Material("狮鹫之血", 1), Material("星坠之忆", 1), Material("猛犸巨骨", 1)));
        Register(DocumentedEquipment("doc_accessory_374", "上古卷", "技能卷轴", EquipmentType.Accessory, 5, 1600, accessory,
            Material("霜隼羽", 2), Material("狮王之血", 2), Material("星坠之忆", 8), Material("龙息魔石", 1)));
        Register(DocumentedEquipment("doc_accessory_375", "传说卷", "技能卷轴", EquipmentType.Accessory, 6, 2560, accessory,
            Material("狮鹫羽", 10), Material("狮鹫之血", 2), Material("星坠之忆", 2), Material("猛犸巨骨", 2)));
        Register(DocumentedEquipment("doc_accessory_376", "失落卷", "技能卷轴", EquipmentType.Accessory, 6, 2400, accessory,
            Material("狮鹫羽", 3), Material("狮鹫之血", 2), Material("星坠之忆", 7), Material("猛犸巨骨", 2), Material("龙息魔石", 1)));
        Register(DocumentedEquipment("doc_accessory_377", "禁典残页", "技能卷轴", EquipmentType.Accessory, 7, 5760, accessory,
            Material("不死鸟羽", 6), Material("泰坦之血", 1), Material("万象回响", 1), Material("混沌魔石", 1)));
        Register(DocumentedEquipment("doc_accessory_378", "世界卷轴", "技能卷轴", EquipmentType.Accessory, 7, 5120, accessory,
            Material("狮鹫羽", 2), Material("狮鹫之血", 2), Material("万象回响", 5), Material("混沌魔石", 1), Material("贝希摩斯之骨", 1)));
        Register(DocumentedEquipment("doc_accessory_379", "治疗剂", "药剂", EquipmentType.Accessory, 1, 60, accessory,
            Material("兽血", 6)));
        Register(DocumentedEquipment("doc_accessory_380", "提神剂", "药剂", EquipmentType.Accessory, 1, 100, accessory,
            Material("兽血", 10)));
        Register(DocumentedEquipment("doc_accessory_381", "强效治疗", "药剂", EquipmentType.Accessory, 2, 200, accessory,
            Material("兽血", 18), Material("荧火残灵", 2)));
        Register(DocumentedEquipment("doc_accessory_382", "熊力剂", "药剂", EquipmentType.Accessory, 2, 120, accessory,
            Material("兽血", 2), Material("野鼬绒", 10)));
        Register(DocumentedEquipment("doc_accessory_383", "疾风剂", "药剂", EquipmentType.Accessory, 3, 400, accessory,
            Material("狮王之血", 8), Material("霜隼羽", 1), Material("野鼬绒", 4)));
        Register(DocumentedEquipment("doc_accessory_384", "铁肤剂", "药剂", EquipmentType.Accessory, 3, 300, accessory,
            Material("兽血", 4), Material("霜隼羽", 6), Material("野鼬绒", 2)));
        Register(DocumentedEquipment("doc_accessory_385", "龙血剂", "药剂", EquipmentType.Accessory, 4, 780, accessory,
            Material("狮王之血", 15), Material("霜隼羽", 4), Material("野鼬绒", 2)));
        Register(DocumentedEquipment("doc_accessory_386", "暗影剂", "药剂", EquipmentType.Accessory, 4, 800, accessory,
            Material("狮王之血", 5), Material("霜隼羽", 15)));
        Register(DocumentedEquipment("doc_accessory_387", "不死鸟之泪", "药剂", EquipmentType.Accessory, 5, 1520, accessory,
            Material("狮鹫之血", 7), Material("狮鹫羽", 2), Material("霜隼羽", 2)));
        Register(DocumentedEquipment("doc_accessory_388", "梦魇露", "药剂", EquipmentType.Accessory, 5, 1600, accessory,
            Material("狮王之血", 3), Material("狮鹫羽", 9), Material("霜隼羽", 1)));
        Register(DocumentedEquipment("doc_accessory_389", "不死之泉", "药剂", EquipmentType.Accessory, 6, 1920, accessory,
            Material("狮鹫之血", 8), Material("狮鹫羽", 2), Material("星坠之忆", 2)));
        Register(DocumentedEquipment("doc_accessory_390", "星尘剂", "药剂", EquipmentType.Accessory, 6, 3200, accessory,
            Material("狮鹫之血", 2), Material("狮鹫羽", 16), Material("星坠之忆", 2)));
        Register(DocumentedEquipment("doc_accessory_391", "世界树之露", "药剂", EquipmentType.Accessory, 7, 5760, accessory,
            Material("泰坦之血", 7), Material("不死鸟羽", 1), Material("万象回响", 1)));
        Register(DocumentedEquipment("doc_accessory_392", "混沌药剂", "药剂", EquipmentType.Accessory, 7, 4480, accessory,
            Material("狮鹫之血", 4), Material("不死鸟羽", 5), Material("万象回响", 1)));
        Register(DocumentedEquipment("doc_accessory_393", "木齿轮", "科学部件", EquipmentType.Accessory, 1, 80, accessory,
            Material("橡木", 8)));
        Register(DocumentedEquipment("doc_accessory_394", "简易发条", "科学部件", EquipmentType.Accessory, 1, 70, accessory,
            Material("铁矿", 6), Material("魔晶碎片", 1)));
        Register(DocumentedEquipment("doc_accessory_395", "铜齿轮", "科学部件", EquipmentType.Accessory, 2, 160, accessory,
            Material("铜矿", 14), Material("魔晶碎片", 2)));
        Register(DocumentedEquipment("doc_accessory_396", "铁连杆", "科学部件", EquipmentType.Accessory, 2, 130, accessory,
            Material("铁矿", 9), Material("魔晶碎片", 4)));
        Register(DocumentedEquipment("doc_accessory_397", "精钢齿轮", "科学部件", EquipmentType.Accessory, 3, 320, accessory,
            Material("黑铁矿", 6), Material("魔力结晶", 1), Material("白蜡木", 1)));
        Register(DocumentedEquipment("doc_accessory_398", "蒸汽阀", "科学部件", EquipmentType.Accessory, 3, 280, accessory,
            Material("秘银矿", 5), Material("铜矿", 6), Material("魔晶碎片", 2)));
        Register(DocumentedEquipment("doc_accessory_399", "魔能核心", "科学部件", EquipmentType.Accessory, 4, 640, accessory,
            Material("秘银矿", 8), Material("魔力结晶", 2), Material("幽蓝冷焰", 2), Material("白蜡木", 2), Material("紫杉木", 2)));
        Register(DocumentedEquipment("doc_accessory_400", "差分机", "科学部件", EquipmentType.Accessory, 4, 560, accessory,
            Material("秘银矿", 2), Material("魔力结晶", 2), Material("幽蓝冷焰", 1), Material("白蜡木", 3), Material("紫杉木", 6)));
        Register(DocumentedEquipment("doc_accessory_401", "星能装置", "科学部件", EquipmentType.Accessory, 5, 1600, accessory,
            Material("龙血铁", 6), Material("龙息魔石", 1), Material("星坠之忆", 1), Material("月桂木", 1), Material("龙骨木", 1)));
        Register(DocumentedEquipment("doc_accessory_402", "永动轴", "科学部件", EquipmentType.Accessory, 5, 1240, accessory,
            Material("黑铁矿", 2), Material("魔力结晶", 2), Material("幽蓝冷焰", 2), Material("龙骨木", 6), Material("紫杉木", 1)));
        Register(DocumentedEquipment("doc_accessory_403", "虚空引擎", "科学部件", EquipmentType.Accessory, 6, 2560, accessory,
            Material("星陨铁", 8), Material("龙息魔石", 2), Material("星坠之忆", 2), Material("龙骨木", 2), Material("月桂木", 2)));
        Register(DocumentedEquipment("doc_accessory_404", "时空曲轴", "科学部件", EquipmentType.Accessory, 6, 2400, accessory,
            Material("星陨铁", 3), Material("龙息魔石", 2), Material("星坠之忆", 1), Material("龙骨木", 6), Material("月桂木", 3)));
        Register(DocumentedEquipment("doc_accessory_405", "世界核心", "科学部件", EquipmentType.Accessory, 7, 5120, accessory,
            Material("永恒精金", 4), Material("混沌魔石", 1), Material("万象回响", 1), Material("不朽古木", 1), Material("时光古木", 1)));
        Register(DocumentedEquipment("doc_accessory_406", "混沌引擎", "科学部件", EquipmentType.Accessory, 7, 4960, accessory,
            Material("龙血铁", 2), Material("龙息魔石", 2), Material("星坠之忆", 2), Material("时光古木", 5), Material("不朽古木", 1), Material("月桂木", 1)));
    }
}

public static class EquipmentCraftingSystem
{
    internal static EquipmentItem CreateOutput(EquipmentDefinition definition,
        BlueprintUpgrades upgrades, float score, float materialScore, float proficiencyScore,
        out bool doubleOutput, int[] bonusLevels, out string bonusResult, ForgePlan plan=null)
    {
        EquipmentItem result = definition.CreateInstance();
        result.playerCrafted = true;
        if (UnityEngine.Random.value < .20f) result.processingPoints++;
        result.SetQuality(EquipmentCraftQualityRules.RollQuality(score, materialScore,
            proficiencyScore, UnityEngine.Random.value, upgrades.PromoteLowGrades, plan?.focus ?? 0));
        upgrades.ApplyTo(result, upgrades.quality >= 1 ? UnityEngine.Random.value : 1f);
        doubleOutput = plan==null && upgrades.commerce >= 3 && upgrades.DoubleOutput(UnityEngine.Random.value);
        bonusResult = CraftBonusRules.Apply(result, bonusLevels);
        return result;
    }

    internal static bool StoreOutput(InventorySystem inventory, EquipmentItem result, bool doubleOutput,
        CraftBlessing blessing)
        => StoreOutput(inventory,result,doubleOutput ? 2 : 1,blessing,false);

    internal static bool StoreOutput(InventorySystem inventory, EquipmentItem result, int required,
        CraftBlessing blessing, bool incense)
    {
        if (required<1 || required>3) return false;
        if ((inventory.IsWarehouse || inventory.Limited) && inventory.Capacity - inventory.Used < required)
            return false;
        inventory.EnsureFreeSlots(required);
        var batch=new InventoryItem[required];
        for(int i=0;i<required;i++)
        {
            batch[i]=(i==0 ? result : result.Duplicate()).ToInventoryItem();
            if (inventory.AddItemToEnd(batch[i]) || inventory.AddItem(batch[i])) continue;
            for(int j=0;j<i;j++) inventory.RemoveItem(batch[j]);
            return false;
        }
        blessing?.RecordCraft(result.quality,required,incense);
        return true;
    }

    public static bool TryCraft(string definitionId, InventorySystem inventory,
        out EquipmentItem equipment, out string message)
    {
        return TryCraft(definitionId, inventory, null, null, out equipment, out message);
    }

    public static bool TryCraft(string definitionId, InventorySystem inventory, GameCharacter crafter,
        out EquipmentItem equipment, out string message)
    {
        return TryCraft(definitionId, inventory, crafter, null, out equipment, out message);
    }

    public static bool TryCraft(string definitionId, InventorySystem inventory, GameCharacter crafter,
        BlueprintProficiencyTracker proficiency, out EquipmentItem equipment, out string message,
        CraftOptions options = default, CraftBlessing blessing = null)
    {
        equipment = null;
        // 即时接口不拥有工坊队列、产能或连续生产记录，不能绕过工作台消耗。
        if (options.plan!=null)
        {
            message="装配锻造工具后请通过锻造队列下单。";
            return false;
        }
        EquipmentDefinition definition = EquipmentRegistry.Find(definitionId);
        if (definition == null)
        {
            message = "找不到装备配方。";
            return false;
        }

        if (inventory == null)
        {
            message = "没有可用背包。";
            return false;
        }

        if (proficiency == null || !proficiency.IsUnlocked(definition.id))
        {
            message = "尚未获得该装备图纸。";
            return false;
        }

        if (crafter == null || !crafter.CanWork)
        {
            message = "需要一名存活的工匠才能打造装备。";
            return false;
        }

        foreach (EquipmentCraftRequirement requirement in definition.craftRequirements)
        {
            if (requirement == null) continue;

            if (requirement.isTool) continue;
            int skillLevel = crafter.GetSkillLevel(requirement.id, SkillType.Production);
            if (skillLevel < requirement.level)
            {
                message = $"工匠缺少技能：{requirement.displayName} Lv.{requirement.level}。";
                return false;
            }
        }

        BlueprintUpgrades upgrades = proficiency.GetUpgrades(definition.id);
        foreach (EquipmentMaterialRequirement material in definition.materialRequirements)
        {
            if (material == null) continue;
            int amount = options.RequiredAmount(upgrades, material.amount);
            if (!inventory.HasConsumableItem(material.id, amount))
            {
                message = $"原材料不足：{material.displayName}（需要 {amount}）。";
                return false;
            }
        }

        if (!inventory.HasFreeSlot)
        {
            message = "背包没有空余格子。";
            return false;
        }

        var consumedMaterials = new List<InventoryItem>();
        foreach (EquipmentMaterialRequirement material in definition.materialRequirements)
        {
            if (material == null) continue;
            if (!inventory.TryConsumeItem(material.id, options.RequiredAmount(upgrades, material.amount),
                ItemQualityRules.AllMask, false, out List<InventoryItem> consumed))
            {
                RefundConsumedMaterials(consumedMaterials, inventory);
                message = $"无法消耗原材料：{material.displayName}。";
                return false;
            }
            consumedMaterials.AddRange(consumed);
        }

        float materialScore = EquipmentCraftQualityRules.CalculateMaterialScore(consumedMaterials);
        if (!options.TakeRelic(inventory, consumedMaterials))
        {
            RefundConsumedMaterials(consumedMaterials, inventory);
            message = "圣遗物不足。";
            return false;
        }
        var score = EquipmentCraftQualityRules.Evaluate(definition, crafter, proficiency,
            materialScore, options, blessing?.ActiveForgeBonus ?? 0f);
        equipment = CreateOutput(definition, upgrades, score.totalScore, materialScore,
            score.proficiencyScore, out bool doubleOutput, CraftBonusRules.Snapshot(crafter), out string bonusResult);
        equipment.forgeInputs = new ForgeInputs(consumedMaterials,doubleOutput ? 2 : 1,false);
        if (!StoreOutput(inventory, equipment, doubleOutput, blessing))
        {
            RefundConsumedMaterials(consumedMaterials, inventory);
            equipment = null;
            message = "背包没有空余格子。";
            return false;
        }

        if (blessing?.Reserve() == true) blessing.Release(true);
        bonusResult += BlacksmithWorkshopSystem.ThriftyBonus(crafter, consumedMaterials, inventory,equipment.forgeInputs);
        proficiency.RegisterCraft(definition.id, equipment.quality, doubleOutput);
        message = $"已打造：{definition.displayName}{(doubleOutput ? " ×2" : "")}（{equipment.QualityLabel}品质，" +
            $"评分 {EquipmentCraftQualityRules.FormatScore(score.totalScore)}）。原材料已消耗。{bonusResult}";
        return true;
    }

    private static void RefundConsumedMaterials(List<InventoryItem> consumedMaterials,
        InventorySystem inventory)
    {
        if (consumedMaterials == null || inventory == null) return;
        foreach (InventoryItem consumed in consumedMaterials)
        {
            if (consumed?.item == null || consumed.quantity <= 0) continue;
            inventory.EnsureCapacityFor(consumed);
            inventory.Receive(consumed);
        }
        consumedMaterials.Clear();
    }
}
