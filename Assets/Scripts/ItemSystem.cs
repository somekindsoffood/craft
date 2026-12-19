using System;
using System.Collections.Generic;
using UnityEngine;

[Flags]
public enum ToolCapability
{
    None = 0,
    Building = 1 << 0,
    ItemCrafting = 1 << 1,
    EquipmentCrafting = 1 << 2,
    BlacksmithForging = 1 << 3,
    BlacksmithCrafting = 1 << 4,
    BlacksmithProcessing = 1 << 5,
    BlacksmithSocketing = 1 << 6,
    BlacksmithEnchanting = 1 << 7,
    BlacksmithDecoration = 1 << 8
}

public enum ItemQuality
{
    None = -2, // 原石和特殊道具不参加通用品质判定。
    Impure = -1,
    Normal = 0,
    Fine = 1,
    Pure = 2,
    Perfect = 3
}

public static class ItemQualityRules
{
    private static readonly ItemQuality[] qualities =
    {
        ItemQuality.Impure,
        ItemQuality.Normal,
        ItemQuality.Fine,
        ItemQuality.Pure,
        ItemQuality.Perfect
    };

    public const int AllMask = (1 << 5) - 1;
    public static IReadOnlyList<ItemQuality> Qualities => qualities;

    public static int Bit(ItemQuality quality)
    {
        int index = (int)quality - (int)ItemQuality.Impure;
        return index >= 0 && index < qualities.Length ? 1 << index : 0;
    }

    public static bool Includes(int mask, ItemQuality quality)
    {
        return (mask & Bit(quality)) != 0;
    }

    public static string Label(ItemQuality quality)
    {
        return quality switch
        {
            ItemQuality.None => string.Empty,
            ItemQuality.Impure => "杂质",
            ItemQuality.Normal => "普通",
            ItemQuality.Fine => "优良",
            ItemQuality.Pure => "纯粹",
            ItemQuality.Perfect => "完美",
            _ => quality.ToString()
        };
    }
}

public enum ItemType
{
    Mineral,
    Wood,
    Metal,
    Leather,
    Bone,
    MagicStone,
    Fur,
    Blood,
    Soul,
    Cloth,
    Food,
    Potion,
    Tool,
    BuildingMaterial,
    Miscellaneous,
    ProcessingSupply,
    RawGem,
    Gem,
    Rune,
    Decoration,
    Special
}

[Serializable]
public sealed class RawGemAttributes
{
    /// <summary>原石内部质量指标，不等同于 ItemQuality。</summary>
    public int quality;
    /// <summary>原石的光泽指标。</summary>
    public int luster;
    /// <summary>原石的花纹指标。</summary>
    public int pattern;

    public RawGemAttributes Copy()
    {
        return new RawGemAttributes
        {
            quality = quality,
            luster = luster,
            pattern = pattern
        };
    }
}

[Serializable]
public sealed class GemAttributes
{
    public int quality;
    public int luster;
    public int pattern;
    // 为兼容存档保留字段名。此数值为成品要求的最低凹槽等级。
    public int sourceStoneCount;

    public GemAttributes Copy()
    {
        return new GemAttributes
        {
            quality = quality,
            luster = luster,
            pattern = pattern,
            sourceStoneCount = sourceStoneCount
        };
    }

    public string Format() => $"质量：{quality}，光泽：{luster}，花纹：{pattern}，所需凹槽：{sourceStoneCount}级";
}

/// <summary>原石的公共规则与展示文本，供后续切割、镶嵌系统复用。</summary>
public static class RawGemRules
{
    public const int SeriesCount = 7;
    public const int Count = SeriesCount * 3;
    public const int MinAttributeValue = 10;
    public const int MaxAttributeValue = 300;

    public static RawGemAttributes CreateRandomAttributes()
    {
        return new RawGemAttributes
        {
            quality = UnityEngine.Random.Range(MinAttributeValue, MaxAttributeValue + 1),
            luster = UnityEngine.Random.Range(MinAttributeValue, MaxAttributeValue + 1),
            pattern = UnityEngine.Random.Range(MinAttributeValue, MaxAttributeValue + 1)
        };
    }

    public static string AttributeText(GameItem item)
    {
        if (item?.rawGemAttributes == null) return string.Empty;
        return $"质量：{item.rawGemAttributes.quality}，" +
               $"光泽：{item.rawGemAttributes.luster}，" +
               $"花纹：{item.rawGemAttributes.pattern}";
    }
}

[Serializable]
public sealed class GemMaterialRequirement
{
    public string definitionId;
    public string displayName;
    public int amount;

    public readonly string label;

    public GemMaterialRequirement(string definitionId, string name, int requiredAmount, int rank, bool raw)
    {
        this.definitionId = definitionId;
        displayName = name;
        label = $"{rank}阶{(raw ? "原石" : "宝石")} · {name}";
        amount = Mathf.Max(1, requiredAmount);
    }
}

[Serializable]
public sealed class GemSkillRequirement
{
    public string id;
    public string displayName;
    public int level;

    public GemSkillRequirement(string skillId, string name, int requiredLevel)
    {
        id = skillId;
        displayName = name;
        level = Mathf.Max(1, requiredLevel);
    }
}

[Serializable]
public sealed class GemDefinition
{
    public string id;
    public string displayName;
    public int rank;
    public int value;
    public int craftTimeSeconds;
    public Color color;
    public List<GemMaterialRequirement> materialRequirements = new();
    public List<GemSkillRequirement> skillRequirements = new();

    public int RequiredSocketLevel => rank;
    public GemAbility ability;
    public int totalSeconds;
    public int totalMaterialValue;
    public int totalOperations;
    public readonly Dictionary<string, int> rawMaterials = new();
}

public static class GemRegistry
{
    private static readonly List<GemDefinition> definitions = new();

    static GemRegistry()
    {
        // 旧版 gem_1…gem_35 按系列连续编号，保留已学图纸、熟练度和存档引用。
        string[] colors = { "#d15a3f", "#5e9fd1", "#5fa66b", "#9767b7", "#d1a34f", "#7794d1", "#765c9e" };
        var stones = new Dictionary<string, ItemDefinition>();
        foreach (var item in ItemRegistry.Definitions)
            if (item.type == ItemType.RawGem) stones.Add(item.displayName, item);
        var gems = new Dictionary<string, GemDefinition>();

        // 按阶录入。配方名称仅在注册时解析，背包和队列均按物品 ID 匹配。
        void Add(int number, string name, int seconds, params (string name, int count)[] inputs)
        {
            int rawIndex = (number - 1) / 5, rank = (number - 1) % 5 + 1;
            ColorUtility.TryParseHtmlString(colors[rawIndex], out Color baseColor);
            var gem = new GemDefinition
            {
                id = $"gem_{number}", displayName = name, rank = rank, ability = GemAbility.ForNumber(number),
                value = 80 * rank, craftTimeSeconds = seconds,
                totalSeconds = seconds, totalOperations = 1,
                color = Color.Lerp(baseColor, Color.white, (rank - 1) * 0.06f)
            };
            gem.skillRequirements.Add(new GemSkillRequirement("production_processing_gem_" + rank,
                GemSkillRules.Name(rank), rank));
            void CountStone(string id, int quantity)
            {
                gem.rawMaterials.TryGetValue(id, out int previous);
                gem.rawMaterials[id] = previous + quantity;
            }
            foreach (var (ingredient, amount) in inputs)
            {
                string id;
                int inputRank;
                if (stones.TryGetValue(ingredient, out var raw))
                {
                    id = raw.id;
                    inputRank = raw.rank;
                    CountStone(id, amount);
                    gem.totalMaterialValue += raw.value * amount;
                }
                else if (gems.TryGetValue(ingredient, out var part) && part.rank < rank)
                {
                    id = part.id;
                    inputRank = part.rank;
                    foreach (var stone in part.rawMaterials) CountStone(stone.Key, stone.Value * amount);
                    gem.totalMaterialValue += part.totalMaterialValue * amount;
                    gem.totalSeconds += part.totalSeconds * amount;
                    gem.totalOperations += part.totalOperations * amount;
                }
                else throw new InvalidOperationException($"{name} 的材料未定义或位阶不合法：{ingredient}");
                if (amount < 1 || gem.materialRequirements.Exists(m => m.definitionId == id))
                    throw new InvalidOperationException($"{name} 的材料数量无效或重复：{ingredient}");
                gem.materialRequirements.Add(new GemMaterialRequirement(id, ingredient, amount, inputRank, raw != null));
            }
            gems.Add(name, gem);
            definitions.Add(gem);
        }

        // 1阶
        Add(1, "余烬", 45, ("赤榴石", 1));
        Add(6, "初雪", 45, ("蓝方石", 1));
        Add(11, "新芽", 45, ("孔雀石", 1));
        Add(16, "薄暮", 45, ("紫水晶", 1));
        Add(21, "晨曦", 45, ("黄玉", 1));
        Add(26, "银弦", 45, ("白欧泊", 1));
        Add(31, "暗涌", 45, ("黑曜石", 1));

        // 2阶
        Add(2, "绯红之吻", 60, ("龙血玛瑙", 1));
        Add(7, "冰川之泪", 60, ("极地海蓝宝", 1));
        Add(12, "林间晨露", 60, ("精灵翡翠", 1));
        Add(17, "紫罗兰之夜", 60, ("暮光萤石", 1));
        Add(22, "金色誓言", 60, ("太阳石", 1));
        Add(27, "月下独舞", 60, ("银月长石", 1));
        Add(32, "深渊凝视", 60, ("深渊墨晶", 1));

        // 3阶
        Add(3, "玫瑰葬礼", 75, ("凤凰泪", 1), ("绯红之吻", 1));
        Add(8, "冬日回廊", 75, ("永冻之心", 1), ("初雪", 1), ("月下独舞", 1));
        Add(13, "翡翠摇篮", 75, ("生命琥珀", 1), ("深渊凝视", 1));
        Add(18, "无声假面", 75, ("幻梦紫珀", 1), ("紫罗兰之夜", 1), ("月下独舞", 1));
        Add(23, "黎明圣像", 75, ("神血金刚石", 1), ("金色誓言", 2));
        Add(28, "镜湖倒影", 75, ("星海珍珠", 1), ("银弦", 1));
        Add(33, "群星残响", 75, ("虚空之瞳", 1), ("深渊凝视", 2), ("绯红之吻", 1));

        // 4阶
        Add(4, "落日加冕", 90, ("玫瑰葬礼", 1), ("绯红之吻", 1));
        Add(9, "寂静王庭", 90, ("冬日回廊", 1), ("冰川之泪", 1), ("初雪", 1));
        Add(14, "万物颂歌", 90, ("翡翠摇篮", 1), ("新芽", 3), ("银弦", 1));
        Add(19, "黄昏舞会", 90, ("无声假面", 1), ("金色誓言", 1), ("薄暮", 2));
        Add(24, "荣耀冠冕", 90, ("黎明圣像", 1), ("绯红之吻", 1), ("晨曦", 1));
        Add(29, "白夜协奏曲", 90, ("镜湖倒影", 1), ("月下独舞", 1), ("初雪", 1));
        Add(34, "寂灭轮回", 90, ("群星残响", 1), ("冰川之泪", 1), ("薄暮", 1));

        // 5阶
        Add(5, "太阳的最后一滴血", 135, ("落日加冕", 1), ("金色誓言", 1), ("深渊凝视", 1));
        Add(10, "永冬女王的叹息", 105, ("冬日回廊", 1), ("冰川之泪", 2), ("紫罗兰之夜", 1));
        Add(15, "世界树的第一场梦", 225, ("林间晨露", 3), ("月下独舞", 2), ("新芽", 1));
        Add(20, "众神沉睡的黄昏", 150, ("无声假面", 1), ("绯红之吻", 1), ("金色誓言", 1), ("深渊凝视", 1));
        Add(25, "诸王失落的太阳", 90, ("黎明圣像", 2));
        Add(30, "月亮遗忘的海洋", 75, ("白夜协奏曲", 1), ("月下独舞", 1));
        Add(35, "时间尽头的花园", 180, ("群星残响", 1), ("月下独舞", 2));
        definitions.Sort((a, b) => int.Parse(a.id.Substring(4)).CompareTo(int.Parse(b.id.Substring(4))));
    }

    public static IReadOnlyList<GemDefinition> Definitions => definitions;

    public static GemDefinition Find(string id)
    {
        foreach (GemDefinition definition in definitions)
        {
            if (definition.id == id) return definition;
        }
        return null;
    }

    public static GameItem CreateInstance(string id, GemAttributes attributes)
    {
        GemDefinition definition = Find(id);
        if (definition == null) return null;
        var item = new GameItem(new ItemDefinition
        {
            id = definition.id,
            displayName = definition.displayName,
            type = ItemType.Gem,
            rank = definition.rank,
            quality = ItemQuality.Normal,
            value = definition.value,
            isConsumable = false,
            canStack = false
        });
        item.gemAttributes = attributes?.Copy() ?? new GemAttributes
        {
            quality = RawGemRules.MinAttributeValue,
            luster = RawGemRules.MinAttributeValue,
            pattern = RawGemRules.MinAttributeValue
        };
        item.gemAttributes.sourceStoneCount = definition.RequiredSocketLevel;
        return item;
    }
}

public static class GemSkillRules
{
    // 加工技能树「宝石」链条，与 docs/characters.txt 一致。
    private static readonly string[] tierNames =
    {
        "宝石鉴定", "宝石镶嵌", "宝石加工", "精细宝石雕刻",
        "大师宝石创意", "宝石能量构造", "无限宝石"
    };

    public static string Name(int level) => tierNames[Mathf.Clamp(level, 1, tierNames.Length) - 1];
}

public static class GemBlueprintItemRules
{
    public const string ItemIdPrefix = "gem_blueprint_";

    public static string GetItemId(string gemDefinitionId) =>
        string.IsNullOrWhiteSpace(gemDefinitionId) ? string.Empty : ItemIdPrefix + gemDefinitionId;

    public static bool TryGetGemDefinitionId(string itemId, out string gemDefinitionId)
    {
        gemDefinitionId = null;
        if (string.IsNullOrWhiteSpace(itemId) || !itemId.StartsWith(ItemIdPrefix, StringComparison.Ordinal))
            return false;
        gemDefinitionId = itemId.Substring(ItemIdPrefix.Length);
        return GemRegistry.Find(gemDefinitionId) != null;
    }

    public static bool IsBlueprintItem(string itemId) => TryGetGemDefinitionId(itemId, out _);

    public static void EnsureRegistered()
    {
        foreach (GemDefinition definition in GemRegistry.Definitions)
        {
            ItemRegistry.Register(new ItemDefinition
            {
                id = GetItemId(definition.id),
                displayName = $"图纸：{definition.displayName}",
                type = ItemType.Miscellaneous,
                rank = definition.rank,
                quality = ItemQuality.Normal,
                value = Mathf.Max(20, Mathf.RoundToInt(definition.value * 0.3f)),
                isConsumable = true
            });
        }
    }
}

public readonly struct GemCutRisk
{
    public readonly int tier;
    public int Chance => 34 - 4 * tier;
    public int MinLoss => 9 - tier;
    public int MaxLoss => 3 * MinLoss;
    public string Label => $"宝石{tier}阶 · 每项{Chance}%损耗{MinLoss}–{MaxLoss}点";

    public GemCutRisk(GameCharacter worker)
    {
        tier = 1;
        if (worker == null) return;
        for (int i = 7; i >= 1; i--)
        {
            int level = worker.GetSkillLevel("production_processing_gem_" + i, SkillType.Production);
            if (level >= i) { tier = i; break; }
        }
    }

    public int Roll(int original, Func<int, int, int> range) => range(0, 100) < Chance
        ? Mathf.Max(RawGemRules.MinAttributeValue, original - range(MinLoss, MaxLoss + 1))
        : original;
}

public static class GemCraftingSystem
{
    public static bool TryCreate(GemDefinition definition, IReadOnlyList<InventoryItem> consumed,
        GameCharacter worker, out GameItem gem, out string message, Func<int, int, int> range = null)
    {
        gem = null;
        message = "宝石配方与投入材料不符。";
        if (definition == null || consumed == null || consumed.Count == 0) return false;
        var remaining = new Dictionary<string, int>();
        var instances = new HashSet<string>();
        foreach (var requirement in definition.materialRequirements)
            remaining.Add(requirement.definitionId, requirement.amount);

        float quality = 0f, luster = 0f, pattern = 0f;
        int count = 0;
        foreach (InventoryItem entry in consumed)
        {
            var item = entry?.item;
            if (item == null || entry.quantity != 1 || string.IsNullOrEmpty(item.definitionId) ||
                !instances.Add(item.instanceId) || !remaining.TryGetValue(item.definitionId, out int left) || left < 1) return false;
            remaining[item.definitionId] = left - 1;
            if (item.type == ItemType.RawGem && item.rawGemAttributes != null)
            {
                quality += item.rawGemAttributes.quality;
                luster += item.rawGemAttributes.luster;
                pattern += item.rawGemAttributes.pattern;
            }
            else if (item.type == ItemType.Gem && item.gemAttributes != null)
            {
                quality += item.gemAttributes.quality;
                luster += item.gemAttributes.luster;
                pattern += item.gemAttributes.pattern;
            }
            else return false;
            count++;
        }
        foreach (int left in remaining.Values) if (left != 0) return false;

        float skillBonus = GetSkillBonus(definition, worker);
        var attributes = new GemAttributes
        {
            quality = Mathf.Clamp(Mathf.RoundToInt(quality / count + skillBonus),
                RawGemRules.MinAttributeValue, RawGemRules.MaxAttributeValue),
            luster = Mathf.Clamp(Mathf.RoundToInt(luster / count + skillBonus),
                RawGemRules.MinAttributeValue, RawGemRules.MaxAttributeValue),
            pattern = Mathf.Clamp(Mathf.RoundToInt(pattern / count + skillBonus),
                RawGemRules.MinAttributeValue, RawGemRules.MaxAttributeValue),
            sourceStoneCount = definition.RequiredSocketLevel
        };
        // 每次合成都只对最终的三个数值分别判定一次，不按投入物数量重复判定。
        var risk = new GemCutRisk(worker);
        range ??= UnityEngine.Random.Range;
        var losses = new List<string>();
        int Cut(string label, int original)
        {
            int final = risk.Roll(original, range);
            if (final < original) losses.Add($"{label}−{original - final}");
            return final;
        }
        attributes.quality = Cut("质量", attributes.quality);
        attributes.luster = Cut("光泽", attributes.luster);
        attributes.pattern = Cut("花纹", attributes.pattern);
        gem = GemRegistry.CreateInstance(definition.id, attributes);
        if (gem == null)
        {
            message = "无法创建宝石成品。";
            return false;
        }
        gem.SetGemAttributes(attributes);
        string loss = losses.Count == 0 ? "无损耗" : "加工损耗 " + string.Join("、", losses);
        message = $"获得{definition.displayName}（质量{attributes.quality}，光泽{attributes.luster}，花纹{attributes.pattern}）。{loss}。";
        return true;
    }

    public static bool CanSocketGem(EquipmentItem equipment, InventoryItem gemItem,
        out string message)
    {
        message = string.Empty;
        if (equipment == null || gemItem?.item == null || gemItem.item.type != ItemType.Gem ||
            gemItem.item.gemAttributes == null || gemItem.quantity <= 0)
        {
            message = "请选择装备和宝石。";
            return false;
        }

        if (equipment.SocketedGem != null)
        {
            message = "每件装备只能镶嵌一颗宝石，请先拆下原宝石。";
            return false;
        }
        var gem = GemRegistry.Find(gemItem.item.definitionId);
        if (gem == null || equipment.SocketLevel < gem.rank)
        {
            message = gem == null ? "未知宝石。" : $"需要{gem.rank}级宝石凹槽，当前{equipment.SocketLevel}级。";
            return false;
        }
        return true;
    }

    private static float GetSkillBonus(GemDefinition definition, GameCharacter worker)
    {
        if (definition?.skillRequirements == null || worker == null) return 0f;
        float bonus = 0f;
        int count = 0;
        foreach (GemSkillRequirement requirement in definition.skillRequirements)
        {
            if (requirement == null) continue;
            bonus += Mathf.Max(0, worker.GetSkillLevel(requirement.id, SkillType.Production) - requirement.level) * 2f;
            count++;
        }
        return count == 0 ? 0f : Mathf.Clamp(bonus / count, 0f, 20f);
    }

}

public enum ProcessingSupplyKind
{
    None,
    Whetstone,
    BladeOil,
    Sandpaper,
    Borax,
    TemperingGrease,
    Beeswax,
    Charcoal,
    PicklingSolution
}

/// <summary>加工道具等级与可加工装备位阶的统一映射。</summary>
public static class ProcessingSupplyRules
{
    public const int MinLevel = 1;
    public const int MaxLevel = 4;

    public static int MinEquipmentRank(int level)
    {
        return Mathf.Clamp(level, MinLevel, MaxLevel) switch
        {
            1 => 1,
            2 => 3,
            3 => 5,
            _ => 7
        };
    }

    public static int MaxEquipmentRank(int level)
    {
        return Mathf.Clamp(level, MinLevel, MaxLevel) switch
        {
            1 => 2,
            2 => 4,
            3 => 6,
            _ => 7
        };
    }

    public static bool SupportsEquipmentRank(int supplyLevel, int equipmentRank)
    {
        return equipmentRank >= MinEquipmentRank(supplyLevel) &&
            equipmentRank <= MaxEquipmentRank(supplyLevel);
    }

    public static bool SupportsEquipmentRank(GameItem item, int equipmentRank)
    {
        return item != null && item.type == ItemType.ProcessingSupply &&
            SupportsEquipmentRank(item.rank, equipmentRank);
    }

    public static string EquipmentRankLabel(int level)
    {
        int min = MinEquipmentRank(level);
        int max = MaxEquipmentRank(level);
        return min == max ? $"{min}阶" : $"{min}-{max}阶";
    }

    public static string KindLabel(ProcessingSupplyKind kind)
    {
        return kind switch
        {
            ProcessingSupplyKind.Whetstone => "磨刀石",
            ProcessingSupplyKind.BladeOil => "护刀油",
            ProcessingSupplyKind.Sandpaper => "磨砂纸",
            ProcessingSupplyKind.Borax => "硼砂",
            ProcessingSupplyKind.TemperingGrease => "回火脂",
            ProcessingSupplyKind.Beeswax => "蜂蜡",
            ProcessingSupplyKind.Charcoal => "木炭",
            ProcessingSupplyKind.PicklingSolution => "酸洗药液",
            _ => "未分类"
        };
    }

    public static string ItemId(ProcessingSupplyKind kind, int level)
    {
        string family = kind switch
        {
            ProcessingSupplyKind.Whetstone => "whetstone",
            ProcessingSupplyKind.BladeOil => "blade_oil",
            ProcessingSupplyKind.Sandpaper => "sandpaper",
            ProcessingSupplyKind.Borax => "borax",
            ProcessingSupplyKind.TemperingGrease => "tempering_grease",
            ProcessingSupplyKind.Beeswax => "beeswax",
            ProcessingSupplyKind.Charcoal => "charcoal",
            ProcessingSupplyKind.PicklingSolution => "pickling_solution",
            _ => string.Empty
        };
        return string.IsNullOrEmpty(family)
            ? string.Empty
            : $"processing_supply_{family}_{Mathf.Clamp(level, MinLevel, MaxLevel)}";
    }
}

/// <summary>稳定映射装备定义与玩家可获得、可学习的图纸物品。</summary>
public static class EquipmentBlueprintItemRules
{
    public const string ItemIdPrefix = "blueprint_";
    public const string ScrollId = "star_upgrade_scroll";
    public static int ScrollCost(int rank) => 5 * EquipmentQualityRules.ClampRank(rank);

    public static string GetItemId(string equipmentDefinitionId)
    {
        return string.IsNullOrWhiteSpace(equipmentDefinitionId)
            ? string.Empty
            : ItemIdPrefix + equipmentDefinitionId;
    }

    public static bool TryGetEquipmentDefinitionId(string itemId, out string equipmentDefinitionId)
    {
        equipmentDefinitionId = null;
        if (string.IsNullOrWhiteSpace(itemId) || !itemId.StartsWith(ItemIdPrefix,
            StringComparison.Ordinal)) return false;
        equipmentDefinitionId = itemId.Substring(ItemIdPrefix.Length);
        return !string.IsNullOrWhiteSpace(equipmentDefinitionId);
    }

    public static bool IsBlueprintItem(string itemId)
    {
        return TryGetEquipmentDefinitionId(itemId, out _);
    }

    /// <summary>在装备定义完成注册后调用，避免静态注册过程的循环依赖。</summary>
    public static void EnsureRegistered()
    {
        foreach (EquipmentDefinition equipment in EquipmentRegistry.Definitions)
        {
            if (equipment == null) continue;
            string id = GetItemId(equipment.id);
            ItemRegistry.Register(new ItemDefinition
            {
                id = id,
                displayName = $"图纸：{equipment.displayName}",
                type = ItemType.Miscellaneous,
                rank = equipment.rank,
                quality = ItemQuality.Normal,
                value = Mathf.Max(20, Mathf.RoundToInt(equipment.value * 0.3f)),
                isConsumable = true
            });
        }
    }
}

[Serializable]
public sealed class ItemDefinition
{
    public string id;
    public string displayName;
    public ItemType type;
    public int rank;
    public ItemQuality quality = ItemQuality.Normal;
    public int value;
    public bool isConsumable = true;
    public bool canStack = true;
    public ToolCapability toolCapabilities = ToolCapability.None;
    public ProcessingSupplyKind processingSupplyKind = ProcessingSupplyKind.None;
    public RawGemAttributes rawGemAttributes;
    public int maxStack = 0;
    public DecorationItemAttributes decorationAttributes;

    public bool IsTool => type == ItemType.Tool;
    public bool IsConsumableItem => !IsTool && isConsumable;
    public bool IsStackable => IsConsumableItem && canStack;

    public string ToolCapabilityLabel
    {
        get
        {
            if (!IsTool || toolCapabilities == ToolCapability.None) return "无";

            var labels = new List<string>();
            if ((toolCapabilities & ToolCapability.Building) != 0) labels.Add("建筑");
            if ((toolCapabilities & ToolCapability.ItemCrafting) != 0) labels.Add("物品");
            if ((toolCapabilities & ToolCapability.EquipmentCrafting) != 0) labels.Add("装备");
            if ((toolCapabilities & ToolCapability.BlacksmithForging) != 0) labels.Add("锻造");
            if ((toolCapabilities & ToolCapability.BlacksmithCrafting) != 0) labels.Add("制作");
            if ((toolCapabilities & ToolCapability.BlacksmithProcessing) != 0) labels.Add("加工");
            if ((toolCapabilities & ToolCapability.BlacksmithSocketing) != 0) labels.Add("科学");
            if ((toolCapabilities & ToolCapability.BlacksmithEnchanting) != 0) labels.Add("魔法");
            if ((toolCapabilities & ToolCapability.BlacksmithDecoration) != 0) labels.Add("装饰");
            return string.Join("、", labels);
        }
    }

    public bool Supports(ToolCapability capability)
    {
        return IsTool && capability != ToolCapability.None &&
            (toolCapabilities & capability) == capability;
    }

    public string TypeLabel => type switch
    {
        ItemType.Mineral => "矿物",
        ItemType.Wood => "木材",
        ItemType.Metal => "金属",
        ItemType.Leather => "皮革",
        ItemType.Bone => "骨质",
        ItemType.MagicStone => "魔石",
        ItemType.Fur => "毛绒",
        ItemType.Blood => "血液",
        ItemType.Soul => "灵魂",
        ItemType.Cloth => "布料",
        ItemType.Food => "食物",
        ItemType.Potion => "药剂",
        ItemType.Tool => "工具",
        ItemType.BuildingMaterial => "建材",
        ItemType.Miscellaneous => "杂项",
        ItemType.ProcessingSupply => "加工道具",
        ItemType.RawGem => "原石",
        ItemType.Gem => "宝石",
        ItemType.Rune => "符文",
        ItemType.Decoration => "装饰品",
        ItemType.Special => "特殊道具",
        _ => type.ToString()
    };

    public string QualityLabel => type is ItemType.RawGem or ItemType.Special ? string.Empty : quality switch
    {
        ItemQuality.Impure => "杂质",
        ItemQuality.Normal => "普通",
        ItemQuality.Fine => "优良",
        ItemQuality.Pure => "纯粹",
        ItemQuality.Perfect => "完美",
        _ => quality.ToString()
    };

    public GameItem CreateInstance()
    {
        return new GameItem(this);
    }
}

[Serializable]
public sealed class GameItem
{
    [System.Runtime.Serialization.OptionalField] public bool mirrorUsed;
    public string instanceId;
    public string definitionId;
    public string displayName;
    public ItemType type;
    public int rank;
    public ItemQuality quality;
    public int value;
    public bool isConsumable;
    public bool canStack;
    public ToolCapability toolCapabilities;
    public ProcessingSupplyKind processingSupplyKind;
    public RawGemAttributes rawGemAttributes;
    public int maxStack;
    public DecorationItemAttributes decorationAttributes;
    public GemAttributes gemAttributes;
    public RuneDefinition runeAttributes => type == ItemType.Rune ? RuneRegistry.Find(definitionId) : null;

    public string TypeLabel => type switch
    {
        ItemType.Mineral => "矿物",
        ItemType.Wood => "木材",
        ItemType.Metal => "金属",
        ItemType.Leather => "皮革",
        ItemType.Bone => "骨质",
        ItemType.MagicStone => "魔石",
        ItemType.Fur => "毛绒",
        ItemType.Blood => "血液",
        ItemType.Soul => "灵魂",
        ItemType.Cloth => "布料",
        ItemType.Food => "食物",
        ItemType.Potion => "药剂",
        ItemType.Tool => "工具",
        ItemType.BuildingMaterial => "建材",
        ItemType.Miscellaneous => "杂项",
        ItemType.ProcessingSupply => "加工道具",
        ItemType.RawGem => "原石",
        ItemType.Gem => "宝石",
        ItemType.Rune => "符文",
        ItemType.Decoration => "装饰品",
        ItemType.Special => "特殊道具",
        _ => type.ToString()
    };

    public bool IsTool => type == ItemType.Tool;
    public bool IsConsumableItem => !IsTool && isConsumable;
    public bool IsStackable => IsConsumableItem && canStack;

    public string ToolCapabilityLabel
    {
        get
        {
            if (!IsTool || toolCapabilities == ToolCapability.None) return "无";

            var labels = new List<string>();
            if ((toolCapabilities & ToolCapability.Building) != 0) labels.Add("建筑");
            if ((toolCapabilities & ToolCapability.ItemCrafting) != 0) labels.Add("物品");
            if ((toolCapabilities & ToolCapability.EquipmentCrafting) != 0) labels.Add("装备");
            if ((toolCapabilities & ToolCapability.BlacksmithForging) != 0) labels.Add("锻造");
            if ((toolCapabilities & ToolCapability.BlacksmithCrafting) != 0) labels.Add("制作");
            if ((toolCapabilities & ToolCapability.BlacksmithProcessing) != 0) labels.Add("加工");
            if ((toolCapabilities & ToolCapability.BlacksmithSocketing) != 0) labels.Add("科学");
            if ((toolCapabilities & ToolCapability.BlacksmithEnchanting) != 0) labels.Add("魔法");
            if ((toolCapabilities & ToolCapability.BlacksmithDecoration) != 0) labels.Add("装饰");
            return string.Join("、", labels);
        }
    }

    public bool Supports(ToolCapability capability)
    {
        return IsTool && capability != ToolCapability.None &&
            (toolCapabilities & capability) == capability;
    }

    public string QualityLabel => type is ItemType.RawGem or ItemType.Special ? string.Empty : quality switch
    {
        ItemQuality.Impure => "杂质",
        ItemQuality.Normal => "普通",
        ItemQuality.Fine => "优良",
        ItemQuality.Pure => "纯粹",
        ItemQuality.Perfect => "完美",
        _ => quality.ToString()
    };

    public GameItem(ItemDefinition definition)
    {
        instanceId = Guid.NewGuid().ToString("N");
        definitionId = definition.id;
        displayName = definition.displayName;
        type = definition.type;
        rank = definition.rank;
        quality = type == ItemType.RawGem ? ItemQuality.None : definition.quality;
        value = Mathf.Max(0, definition.value);
        isConsumable = definition.IsConsumableItem;
        canStack = definition.canStack;
        toolCapabilities = definition.IsTool ? definition.toolCapabilities : ToolCapability.None;
        processingSupplyKind = definition.type == ItemType.ProcessingSupply
            ? definition.processingSupplyKind
            : ProcessingSupplyKind.None;
        rawGemAttributes = definition.type == ItemType.RawGem
            ? RawGemRules.CreateRandomAttributes()
            : null;
        maxStack = definition.maxStack;
        decorationAttributes = definition.decorationAttributes?.Copy();
        gemAttributes = null;
    }

    // 原石、宝石和符文沿用旧 ID。更新旧存档中的名称与规则，保留实例和三项随机属性。
    [System.Runtime.Serialization.OnDeserialized]
    private void RestoreItemDefinition(System.Runtime.Serialization.StreamingContext context)
    {
        if (definitionId == EquipmentBlueprintItemRules.ItemIdPrefix + EquipmentRegistry.LegacyHunterBowId)
            definitionId = EquipmentBlueprintItemRules.GetItemId(EquipmentRegistry.HunterBowId);
        if (CitySupply.Basic(type) && ItemRegistry.Find(definitionId) is ItemDefinition material)
        {
            definitionId = material.id;
            displayName = material.displayName;
            rank = material.rank;
            SetQuality(quality);
        }
        else if (CraftRelic.Find(definitionId) is CraftRelic relic)
        {
            displayName = relic.displayName;
            type = ItemType.Special;
            rank = relic.tier;
            quality = ItemQuality.None;
            value = relic.Value;
        }
        else if (runeAttributes is RuneDefinition rune)
        {
            displayName = rune.displayName;
            value = rune.value;
            rank = rune.rank;
        }
        else if (type == ItemType.RawGem && ItemRegistry.Find(definitionId) is ItemDefinition raw)
        {
            displayName = raw.displayName;
            rank = raw.rank;
            quality = ItemQuality.None;
            value = raw.value;
        }
        else if (type == ItemType.Gem && GemRegistry.Find(definitionId) is GemDefinition gem)
        {
            displayName = gem.displayName;
            rank = gem.rank;
            if (gemAttributes != null) gemAttributes.sourceStoneCount = gem.RequiredSocketLevel;
        }
        else if (GemBlueprintItemRules.TryGetGemDefinitionId(definitionId, out var id))
            displayName = $"图纸：{GemRegistry.Find(id).displayName}";
    }

    public GameItem Copy()
    {
        GameItem copy = (GameItem)MemberwiseClone();
        copy.rawGemAttributes = rawGemAttributes?.Copy();
        copy.decorationAttributes = decorationAttributes?.Copy();
        copy.gemAttributes = gemAttributes?.Copy();
        return copy;
    }

    public void SetGemAttributes(GemAttributes attributes)
    {
        gemAttributes = attributes?.Copy();
        if (gemAttributes == null) return;
        int baseValue = ItemRegistry.Find(definitionId)?.value ?? value;
        value = Mathf.Max(1, Mathf.RoundToInt(baseValue * Mathf.Clamp(
            (gemAttributes.quality + gemAttributes.luster + gemAttributes.pattern) / 300f,
            0.5f, 3f)));
        isConsumable = false;
        canStack = false;
    }

    public void SetQuality(ItemQuality itemQuality)
    {
        if (type is ItemType.RawGem or ItemType.Special) return;
        quality = itemQuality;
        int baseValue = ItemRegistry.Find(definitionId)?.value ?? value;
        value = Mathf.Max(1, Mathf.RoundToInt(baseValue * QualityValueMultiplier(itemQuality)));
    }

    public static float QualityValueMultiplier(ItemQuality itemQuality)
    {
        return itemQuality switch
        {
            ItemQuality.Impure => 0.8f,
            ItemQuality.Normal => 1f,
            ItemQuality.Fine => 1.3f,
            ItemQuality.Pure => 1.6f,
            ItemQuality.Perfect => 2f,
            _ => 1f
        };
    }

    public InventoryItem ToInventoryItem(int quantity = 1)
    {
        return new InventoryItem(
            $"item_{instanceId}",
            displayName,
            Mathf.Max(1, quantity),
            GetDisplayColor(type),
            this);
    }

    private static Color GetDisplayColor(ItemType itemType)
    {
        return itemType switch
        {
            ItemType.Mineral => new Color(0.55f, 0.60f, 0.64f),
            ItemType.Wood => new Color(0.48f, 0.30f, 0.14f),
            ItemType.Metal => new Color(0.68f, 0.70f, 0.66f),
            ItemType.Leather => new Color(0.55f, 0.34f, 0.20f),
            ItemType.Bone => new Color(0.78f, 0.75f, 0.64f),
            ItemType.MagicStone => new Color(0.42f, 0.58f, 0.76f),
            ItemType.Fur => new Color(0.66f, 0.62f, 0.55f),
            ItemType.Blood => new Color(0.62f, 0.16f, 0.17f),
            ItemType.Soul => new Color(0.48f, 0.68f, 0.74f),
            ItemType.Food => new Color(0.75f, 0.51f, 0.25f),
            ItemType.Potion => new Color(0.74f, 0.25f, 0.34f),
            ItemType.Tool => new Color(0.55f, 0.43f, 0.25f),
            ItemType.BuildingMaterial => new Color(0.58f, 0.50f, 0.42f),
            ItemType.ProcessingSupply => new Color(0.60f, 0.55f, 0.38f),
            ItemType.RawGem => new Color(0.48f, 0.70f, 0.78f),
            ItemType.Gem => new Color(0.72f, 0.42f, 0.78f),
            ItemType.Decoration => new Color(0.86f, 0.72f, 0.38f),
            _ => new Color(0.65f, 0.65f, 0.60f)
        };
    }
}

public static class ItemRegistry
{
    private static readonly List<ItemDefinition> definitions = new();

    private static readonly Dictionary<string, string> legacyMaterials = new();

    // 装备、怪物和营地仍为七阶。采集点和材料使用四阶，只在系统边界换算。
    public const int MaterialTiers = 4;
    public static int MaterialTier(int equipmentRank) => (Mathf.Clamp(equipmentRank, 1, 7) + 1) / 2;
    public static int EquipmentTier(int materialRank) => Mathf.Clamp(materialRank, 1, MaterialTiers) * 2 - 1;

    static ItemRegistry()
    {
        Register(new ItemDefinition
        {
            id = EquipmentBlueprintItemRules.ScrollId,
            displayName = "升星卷轴",
            type = ItemType.Miscellaneous,
            rank = 1,
            quality = ItemQuality.Normal,
            value = 20
        });
        for (int tier = 1; tier <= CraftRelic.MaxTier; tier++)
        for (int index = 0; index < CraftRelic.VariantsPerTier; index++)
        {
            var relic = CraftRelic.Get(tier, index);
            Register(new ItemDefinition
            {
                id = relic.id, displayName = relic.displayName,
                type = ItemType.Special, rank = relic.tier, quality = ItemQuality.None,
                value = relic.Value
            });
        }
        Register(CreateAnvil());
        Register(CreateWorkbench());
        Register(CreateConstructionTools());
        RegisterBlacksmithTools();
        RegisterCampMaterials();
        TreasureChest.RegisterAll();
        RegisterRawGems();
        RegisterProcessingSupplies();
        DecorationItemRegistry.EnsureRegistered();
    }

    private static void RegisterCampMaterials()
    {
        // 奇数档名称和 ID 继续使用。旧偶数档只做存档迁移，不进物品池。
        void Family(ItemType type, string[] active, string[] retired)
        {
            for (int i = 0; i < active.Length; i++)
            {
                RegisterMaterial(active[i], type, i + 1, 10 << (2 * i));
                if (i < retired.Length) legacyMaterials[GetMaterialId(retired[i])] = GetMaterialId(active[i]);
            }
        }
        Family(ItemType.Mineral, new[] { "铁矿", "黑铁矿", "龙血铁", "永恒精金" },
            new[] { "青铜矿", "精金矿", "山之心" });
        Family(ItemType.Mineral, new[] { "铜矿", "秘银矿", "星陨铁", "坍缩之核" },
            new[] { "锡矿", "月银矿", "寒霜精铁" });
        Family(ItemType.Wood, new[] { "松木", "白蜡木", "月桂木", "时光古木" },
            new[] { "桦木", "黑檀木", "精灵古木" });
        Family(ItemType.Wood, new[] { "橡木", "紫杉木", "龙骨木", "不朽古木" },
            new[] { "山毛榉木", "铁木", "寒霜白木" });
        Family(ItemType.Leather, new[] { "生鞣兽皮", "白鹿软革", "翼龙翼膜", "芬里尔之皮" },
            new[] { "夜狼毛皮", "岩熊厚革", "梦魇之革" });
        Family(ItemType.Bone, new[] { "碎兽骨", "盘羊角", "猛犸巨骨", "贝希摩斯之骨" },
            new[] { "尖狼牙", "龙鳞骨", "利维坦骸骨" });
        Family(ItemType.MagicStone, new[] { "魔晶碎片", "魔力结晶", "龙息魔石", "混沌魔石" },
            new[] { "元素石", "星辉魔石", "深渊魔石" });
        Family(ItemType.Fur, new[] { "野鼬绒", "霜隼羽", "狮鹫羽", "不死鸟羽" },
            new[] { "银狐绒", "雪狮鬃", "梦魇鬃" });
        Family(ItemType.Blood, new[] { "兽血", "狮王之血", "狮鹫之血", "泰坦之血" },
            new[] { "狼心血", "龙血", "海德拉之血" });
        Family(ItemType.Soul, new[] { "荧火残灵", "幽蓝冷焰", "星坠之忆", "万象回响" },
            new[] { "林间低语", "誓约余烬", "古龙之梦" });
        legacyMaterials["hardwood_001"] = GetMaterialId("橡木");
        legacyMaterials["leather_001"] = GetMaterialId("生鞣兽皮");

        string[][] building =
        {
            new[] { "粗石", "黏土", "茅草" }, new[] { "灰岩", "硬砖", "木方" },
            new[] { "花岗岩", "方砖", "铁栓" }, new[] { "大理石", "琉璃瓦", "铁柱" },
            new[] { "黑曜石", "彩绘玻璃", "秘银柱" }, new[] { "龙鳞瓦", "奥术石", "精金柱" },
            new[] { "天界石", "星辉瓦", "永恒柱" }
        };

        for (int rank = 1; rank <= 7; rank++)
        {
            int value = 10 << (rank - 1);
            foreach (string name in building[rank - 1]) RegisterMaterial(name, ItemType.BuildingMaterial, rank, value);
        }
    }

    private static void RegisterMaterial(string name, ItemType type, int rank, int value)
    {
        string id = GetMaterialId(name);
        Register(new ItemDefinition
        {
            id = id,
            displayName = name,
            type = type,
            rank = rank,
            quality = ItemQuality.Normal,
            value = value,
            isConsumable = true
        });
    }

    private static void RegisterRawGems()
    {
        // 前七个 ID 是旧存档中的七种原石，映射为同系列的一阶。
        string[,] names =
        {
            { "赤榴石", "蓝方石", "孔雀石", "紫水晶", "黄玉", "白欧泊", "黑曜石" },
            { "龙血玛瑙", "极地海蓝宝", "精灵翡翠", "暮光萤石", "太阳石", "银月长石", "深渊墨晶" },
            { "凤凰泪", "永冻之心", "生命琥珀", "幻梦紫珀", "神血金刚石", "星海珍珠", "虚空之瞳" },
        };
        int[] values = { 70, 65, 75, 55, 60, 80, 50 };
        int[] factors = { 1, 5, 25 };
        for (int index = 0; index < RawGemRules.Count; index++)
        {
            int tier = index / RawGemRules.SeriesCount;
            int series = index % RawGemRules.SeriesCount;
            Register(new ItemDefinition
            {
                id = $"raw_gem_{index + 1}", displayName = names[tier, series],
                type = ItemType.RawGem, rank = tier + 1, quality = ItemQuality.None,
                value = values[series] * factors[tier], isConsumable = true, canStack = false
            });
        }
    }

    private static void RegisterProcessingSupplies()
    {
        ProcessingSupplyKind[] kinds =
        {
            ProcessingSupplyKind.Whetstone,
            ProcessingSupplyKind.BladeOil,
            ProcessingSupplyKind.Sandpaper,
            ProcessingSupplyKind.Borax,
            ProcessingSupplyKind.TemperingGrease,
            ProcessingSupplyKind.Beeswax,
            ProcessingSupplyKind.Charcoal,
            ProcessingSupplyKind.PicklingSolution
        };
        string[][] names =
        {
            new[] { "开刃石", "整刃石", "细磨石", "收锋石" },
            new[] { "防潮刀油", "养护刀油", "封存刀油", "长效刀油" },
            new[] { "粗磨砂纸", "整面砂纸", "细磨砂纸", "抛光砂纸" },
            new[] { "原矿硼砂", "淘洗硼砂", "煅烧硼砂", "结晶硼砂" },
            new[] { "兽脂回火膏", "熟炼回火膏", "定温回火膏", "匀热回火膏" },
            new[] { "生蜂蜡", "滤净蜂蜡", "白蜂蜡", "硬化蜂蜡" },
            new[] { "柴炭", "窑炭", "白炭", "炉用精炭" },
            new[] { "醋洗液", "除锈液", "去鳞液", "精洗液" }
        };
        int[] values = { 10, 40, 160, 640 };

        for (int family = 0; family < kinds.Length; family++)
        {
            for (int level = ProcessingSupplyRules.MinLevel;
                level <= ProcessingSupplyRules.MaxLevel; level++)
            {
                Register(new ItemDefinition
                {
                    id = ProcessingSupplyRules.ItemId(kinds[family], level),
                    displayName = names[family][level - 1],
                    type = ItemType.ProcessingSupply,
                    rank = level,
                    quality = ItemQuality.Normal,
                    value = values[level - 1],
                    isConsumable = true,
                    processingSupplyKind = kinds[family]
                });
            }
        }
    }

    public static string GetMaterialId(string displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName)) return string.Empty;
        return displayName switch
        {
            "铁矿" => "iron_ore_001",
            "粗石" => "bm_crude_stone",
            "黏土" => "bm_clay",
            "茅草" => "bm_thatch",
            "灰岩" => "bm_gray_stone",
            "硬砖" => "bm_brick",
            "木方" => "bm_wood_beam",
            "花岗岩" => "bm_granite",
            "方砖" => "bm_square_brick",
            "铁栓" => "bm_iron_bolt",
            "大理石" => "bm_marble",
            "琉璃瓦" => "bm_glazed_tile",
            "铁柱" => "bm_iron_pillar",
            "黑曜石" => "bm_obsidian",
            "彩绘玻璃" => "bm_stained_glass",
            "秘银柱" => "bm_mithril_pillar",
            "龙鳞瓦" => "bm_dragon_scale_tile",
            "奥术石" => "bm_arcane_stone",
            "精金柱" => "bm_adamant_pillar",
            "天界石" => "bm_celestial_stone",
            "星辉瓦" => "bm_starlight_tile",
            "永恒柱" => "bm_eternal_pillar",
            _ => $"material_{StableHash(displayName):x8}"
        };
    }

    private static uint StableHash(string value)
    {
        uint hash = 2166136261;
        foreach (char character in value)
        {
            hash ^= character;
            hash *= 16777619;
        }
        return hash;
    }

    public static IReadOnlyList<ItemDefinition> Definitions => definitions;

    public static bool Register(ItemDefinition definition)
    {
        if (definition == null || string.IsNullOrWhiteSpace(definition.id))
        {
            return false;
        }

        foreach (ItemDefinition existing in definitions)
        {
            if (existing.id == definition.id)
            {
                return false;
            }
        }

        definition.rank = Mathf.Max(0, definition.rank);
        definition.value = Mathf.Max(0, definition.value);
        if (definition.type == ItemType.Tool)
        {
            definition.isConsumable = false;
        }
        else
        {
            definition.toolCapabilities = ToolCapability.None;
        }
        if (definition.type != ItemType.ProcessingSupply)
        {
            definition.processingSupplyKind = ProcessingSupplyKind.None;
        }
        definitions.Add(definition);
        return true;
    }

    public static ItemDefinition Find(string itemId)
    {
        if (itemId != null && legacyMaterials.TryGetValue(itemId, out var current)) itemId = current;
        foreach (ItemDefinition definition in definitions)
        {
            if (definition.id == itemId)
            {
                return definition;
            }
        }

        return null;
    }

    public static GameItem CreateInstance(string itemId)
    {
        return Find(itemId)?.CreateInstance();
    }

    private static ItemDefinition CreateAnvil()
    {
        return new ItemDefinition
        {
            id = "tool_anvil",
            displayName = "铁砧",
            type = ItemType.Tool,
            rank = 1,
            quality = ItemQuality.Normal,
            value = 80,
            isConsumable = false,
            toolCapabilities = ToolCapability.EquipmentCrafting
        };
    }

    private static ItemDefinition CreateWorkbench()
    {
        return new ItemDefinition
        {
            id = "tool_workbench",
            displayName = "工作台",
            type = ItemType.Tool,
            rank = 1,
            quality = ItemQuality.Normal,
            value = 60,
            isConsumable = false,
            toolCapabilities = ToolCapability.ItemCrafting | ToolCapability.EquipmentCrafting
        };
    }

    private static ItemDefinition CreateConstructionTools()
    {
        return new ItemDefinition
        {
            id = "tool_construction_kit",
            displayName = "建造工具",
            type = ItemType.Tool,
            rank = 1,
            quality = ItemQuality.Normal,
            value = 45,
            isConsumable = false,
            toolCapabilities = ToolCapability.Building | ToolCapability.ItemCrafting
        };
    }

    private static void RegisterBlacksmithTools()
    {
        string[][] names =
        {
            new[] { "炭火锻炉", "风箱铁砧", "高炉锻台", "白钢熔炉", "星铁天砧", "炎龙王炉", "诸界神锻台" },
            new[] { "木工案台", "手作工坊", "齿轮作台", "自动构装台", "奥术构装台", "万象造物座", "创生构型核心" },
            new[] { "手摇砂轮", "脚踏研磨机", "水力切割台", "晶刃精磨炉", "曜晶分解阵", "时序精炼仪", "原初物质熔炉" },
            new[] { "嵌石钳台", "铜爪宝石架", "银丝镶嵌台", "晶纹嵌界仪", "天穹宝石座", "虚空万嵌炉", "星核嵌界王座" },
            new[] { "符文书桌", "刻印石板", "魔力导引柱", "秘法灌注坛", "星界咏法台", "深渊魂契碑", "万法源初祭坛" },
            new[] { "木刻案台", "铜纹雕花架", "彩釉饰面台", "琉璃幻刻台", "王庭纹章炉", "时光雕界仪", "神迹万饰圣坛" }
        };
        ToolCapability[] capabilities =
        {
            ToolCapability.BlacksmithForging,
            ToolCapability.BlacksmithCrafting,
            ToolCapability.BlacksmithProcessing,
            ToolCapability.BlacksmithSocketing,
            ToolCapability.BlacksmithEnchanting,
            ToolCapability.BlacksmithDecoration
        };

        for (int function = 0; function < names.Length; function++)
        {
            for (int rank = 1; rank <= 7; rank++)
            {
                Register(new ItemDefinition
                {
                    id = $"tool_blacksmith_{function + 1}_{rank}",
                    displayName = names[function][rank - 1],
                    type = ItemType.Tool,
                    rank = rank,
                    quality = ItemQuality.Normal,
                    value = 100 << (rank - 1),
                    isConsumable = false,
                    toolCapabilities = capabilities[function]
                });
            }
        }
    }
}
