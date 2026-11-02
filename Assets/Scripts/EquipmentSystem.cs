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

/// <summary>
/// Runtime equipment rules. Equipment quality is deliberately separate from
/// ItemQuality, which is the five-level quality system used by raw materials.
/// </summary>
public static class EquipmentQualityRules
{
    public const int MinRank = 1;
    public const int MaxRank = 7;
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
        return Mathf.Clamp(100f + (rankDelta + qualityDelta) * 20f, 0f, 200f);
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
        ToolCapability.BlacksmithSocketing => "镶嵌",
        ToolCapability.BlacksmithEnchanting => "附魔",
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
    public int runeFragments = 0;
    public int decorationPart = 0;
    public int enhancementPart = 0;
    public int craftTimeSeconds = 0;
    public Color color;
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
    public int runeFragments;
    public int decorationPart;
    public int enhancementPart;
    public int forgingLevel;
    public int craftingLevel;
    public int processingLevel;
    public int enchantmentLevel;
    public int decorationLevel;
    public Color color;

    public string QualityLabel => EquipmentQualityRules.Label(quality);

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
        socketCount = definition.socketCount;
        socketedCount = 0;
        runeFragments = definition.runeFragments;
        decorationPart = definition.decorationPart;
        enhancementPart = definition.enhancementPart;
        color = definition.color;
    }

    public EquipmentItem Copy()
    {
        return (EquipmentItem)MemberwiseClone();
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
    private static readonly List<EquipmentDefinition> definitions = new();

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
        foreach (EquipmentDefinition existing in definitions)
        {
            if (existing.id == definition.id) return false;
        }

        definition.rank = EquipmentQualityRules.ClampRank(definition.rank);
        definition.quality = EquipmentQualityRules.ClampQuality(definition.quality);
        definition.value = Mathf.Max(0, definition.value);

        // 若未显式设置制造时间，则按材料总价值 ÷ 10 计算
        if (definition.craftTimeSeconds <= 0)
        {
            int totalMaterialValue = 0;
            foreach (EquipmentMaterialRequirement material in definition.materialRequirements)
            {
                ItemDefinition item = ItemRegistry.Find(material.id);
                if (item != null)
                {
                    totalMaterialValue += item.value * material.amount;
                }
            }
            definition.craftTimeSeconds = totalMaterialValue > 0
                ? Mathf.Max(1, totalMaterialValue / 10)
                : 0;
        }

        definitions.Add(definition);
        return true;
    }

    public static EquipmentDefinition Find(string definitionId)
    {
        foreach (EquipmentDefinition definition in definitions)
        {
            if (definition.id == definitionId) return definition;
        }

        return null;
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
            materialRequirements = new List<EquipmentMaterialRequirement>
            {
                new("iron_ore_001", "铁矿", 6),
                Material("松木", 1),
                Material("生鞣兽皮", 1)
            }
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
            materialRequirements = new List<EquipmentMaterialRequirement>
            {
                new("iron_ore_001", "铁矿", 5),
                Material("橡木", 1),
                Material("生鞣兽皮", 1)
            }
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
            materialRequirements = new List<EquipmentMaterialRequirement>
            {
                Material("生鞣兽皮", 8),
                new("iron_ore_001", "铁矿", 1),
                Material("铜矿", 1)
            }
        };
    }

    private static EquipmentDefinition CreateHunterBow()
    {
        return new EquipmentDefinition
        {
            id = "hunter_bow_001",
            displayName = "猎弓",
            category = "弓",
            type = EquipmentType.Weapon,
            rank = 1,
            quality = EquipmentQualityRules.DefaultQuality,
            value = 90,
            color = new Color(0.45f, 0.30f, 0.14f),
            craftRequirements = new List<EquipmentCraftRequirement>(),
            materialRequirements = new List<EquipmentMaterialRequirement>
            {
                Material("橡木", 7),
                Material("野鼬绒", 1),
                Material("碎兽骨", 1)
            }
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
            Material("锡矿", 5), Material("桦木", 1), Material("尖狼牙", 1)));
        Register(DocumentedEquipment("doc_dagger_03", "蛇牙", "匕首", EquipmentType.Weapon, 3, 380, weapon,
            Material("秘银矿", 6), Material("白蜡木", 1), Material("白鹿软革", 1),
            Material("盘羊角", 1), Material("夜狼毛皮", 1)));
        Register(DocumentedEquipment("doc_dagger_04", "影缝", "匕首", EquipmentType.Weapon, 4, 640, weapon,
            Material("精金矿", 5), Material("铁木", 1), Material("岩熊厚革", 1), Material("龙鳞骨", 1)));
        Register(DocumentedEquipment("doc_dagger_05", "血蔷薇", "匕首", EquipmentType.Weapon, 5, 1120, weapon,
            Material("星陨铁", 4), Material("月桂木", 1), Material("猛犸巨骨", 1), Material("翼龙翼膜", 1)));
        Register(DocumentedEquipment("doc_dagger_06", "无面者", "匕首", EquipmentType.Weapon, 6, 3040, weapon,
            Material("寒霜精铁", 6), Material("寒霜白木", 1), Material("梦魇之革", 1),
            Material("利维坦骸骨", 1), Material("翼龙翼膜", 1)));
        Register(DocumentedEquipment("doc_dagger_07", "千面之刃", "匕首", EquipmentType.Weapon, 7, 6400, weapon,
            Material("永恒精金", 6), Material("时光古木", 1), Material("芬里尔之皮", 1),
            Material("贝希摩斯之骨", 1), Material("利维坦骸骨", 2)));

        Register(DocumentedEquipment("doc_leather_02", "硬皮甲", "皮甲", EquipmentType.Armor, 2, 200, armor,
            Material("夜狼毛皮", 8), Material("青铜矿", 1), Material("锡矿", 1)));
        Register(DocumentedEquipment("doc_leather_03", "游侠轻甲", "皮甲", EquipmentType.Armor, 3, 380, armor,
            Material("白鹿软革", 7), Material("秘银矿", 1), Material("黑铁矿", 1), Material("青铜矿", 1)));
        Register(DocumentedEquipment("doc_leather_04", "影行甲", "皮甲", EquipmentType.Armor, 4, 640, armor,
            Material("岩熊厚革", 6), Material("精金矿", 1), Material("月银矿", 1)));
        Register(DocumentedEquipment("doc_leather_05", "龙皮甲", "皮甲", EquipmentType.Armor, 5, 1120, armor,
            Material("翼龙翼膜", 5), Material("龙血铁", 1), Material("星陨铁", 1)));
        Register(DocumentedEquipment("doc_leather_06", "魅影甲", "皮甲", EquipmentType.Armor, 6, 2240, armor,
            Material("梦魇之革", 5), Material("寒霜精铁", 1), Material("山之心", 1)));
        Register(DocumentedEquipment("doc_leather_07", "无影甲", "皮甲", EquipmentType.Armor, 7, 3840, armor,
            Material("芬里尔之皮", 3), Material("永恒精金", 1), Material("坍缩之核", 1),
            Material("贝希摩斯之骨", 1)));

        Register(DocumentedEquipment("doc_ring_01", "铜环", "戒指", EquipmentType.Accessory, 1, 100, accessory,
            Material("铁矿", 8), Material("魔晶碎片", 1), Material("野鼬绒", 1)));
        Register(DocumentedEquipment("doc_ring_02", "银戒", "戒指", EquipmentType.Accessory, 2, 180, accessory,
            Material("青铜矿", 7), Material("元素石", 1), Material("银狐绒", 1)));
        Register(DocumentedEquipment("doc_ring_03", "宝石戒", "戒指", EquipmentType.Accessory, 3, 380, accessory,
            Material("秘银矿", 6), Material("魔力结晶", 1), Material("霜隼羽", 1),
            Material("幽蓝冷焰", 1), Material("林间低语", 1)));
        Register(DocumentedEquipment("doc_ring_04", "月辉戒", "戒指", EquipmentType.Accessory, 4, 780, accessory,
            Material("月银矿", 6), Material("星辉魔石", 1), Material("雪狮鬃", 1),
            Material("誓约余烬", 1), Material("林间低语", 1), Material("幽蓝冷焰", 1)));
        Register(DocumentedEquipment("doc_ring_05", "龙戒", "戒指", EquipmentType.Accessory, 5, 1440, accessory,
            Material("星陨铁", 5), Material("龙息魔石", 1), Material("狮鹫羽", 1),
            Material("星坠之忆", 1), Material("誓约余烬", 2)));
        Register(DocumentedEquipment("doc_ring_06", "命运之戒", "戒指", EquipmentType.Accessory, 6, 3200, accessory,
            Material("山之心", 6), Material("深渊魔石", 1), Material("梦魇鬃", 1),
            Material("古龙之梦", 1), Material("星坠之忆", 2)));
        Register(DocumentedEquipment("doc_ring_07", "无界之戒", "戒指", EquipmentType.Accessory, 7, 4160, accessory,
            Material("坍缩之核", 3), Material("混沌魔石", 1), Material("不死鸟羽", 1),
            Material("万象回响", 1), Material("古龙之梦", 1)));
    }
}

public static class EquipmentCraftingSystem
{
    public static bool TryCraft(string definitionId, InventorySystem inventory,
        out EquipmentItem equipment, out string message)
    {
        return TryCraft(definitionId, inventory, null, out equipment, out message);
    }

    public static bool TryCraft(string definitionId, InventorySystem inventory, GameCharacter crafter,
        out EquipmentItem equipment, out string message)
    {
        equipment = null;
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

        foreach (EquipmentCraftRequirement requirement in definition.craftRequirements)
        {
            if (requirement == null) continue;

            if (requirement.isTool)
            {
                if (!inventory.HasTool(requirement.id, requirement.toolCapability))
                {
                    string capability = requirement.toolCapability == ToolCapability.None
                        ? ""
                        : $"（用途：{requirement.ToolCapabilityLabel}）";
                    message = $"缺少工具：{requirement.displayName}{capability}。工具不会被消耗。";
                    return false;
                }

                continue;
            }

            if (crafter == null)
            {
                message = $"需要人物技能：{requirement.displayName} Lv.{requirement.level}。";
                return false;
            }

            int skillLevel = crafter.GetSkillLevel(requirement.id, SkillType.Production);
            if (skillLevel < requirement.level)
            {
                message = $"人物缺少技能：{requirement.displayName} Lv.{requirement.level}。";
                return false;
            }
        }

        foreach (EquipmentMaterialRequirement material in definition.materialRequirements)
        {
            if (material == null) continue;
            if (!inventory.HasConsumableItem(material.id, material.amount))
            {
                message = $"原材料不足：{material.displayName}（需要 {material.amount}）。";
                return false;
            }
        }

        if (!inventory.HasFreeSlot)
        {
            message = "背包没有空余格子。";
            return false;
        }

        foreach (EquipmentMaterialRequirement material in definition.materialRequirements)
        {
            if (material == null) continue;
            if (!inventory.TryConsumeItem(material.id, material.amount))
            {
                message = $"无法消耗原材料：{material.displayName}。";
                return false;
            }
        }

        equipment = definition.CreateInstance();
        if (!inventory.AddItem(equipment.ToInventoryItem()))
        {
            equipment = null;
            message = "背包没有空余格子。";
            return false;
        }

        message = $"已打造：{definition.displayName}。工具保留，原材料已消耗。";
        return true;
    }
}
