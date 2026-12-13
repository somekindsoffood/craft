using System;
using System.Collections.Generic;
using UnityEngine;

public enum DecorationRace
{
    Human = 0,
    Elf = 1,
    Dwarf = 2
}

/// <summary>一种可装饰到装备上的种族风格及其 2/4/6 件共鸣加成。</summary>
public sealed class DecorationStyle
{
    public string id;
    public DecorationRace race;
    public int rank;
    public string displayName;
    public string motif;
    public EquipmentCombatStats resonance2 = new();
    public EquipmentCombatStats resonance4 = new();
    public EquipmentCombatStats resonance6 = new();

    public EquipmentCombatStats ResonanceFor(int equippedCount)
    {
        if (equippedCount >= 6) return resonance6;
        if (equippedCount >= 4) return resonance4;
        if (equippedCount >= 2) return resonance2;
        return null;
    }
}

public static class DecorationRegistry
{
    private static readonly List<DecorationStyle> styles = new();

    static DecorationRegistry()
    {
        RegisterHumanStyles();
        RegisterElfStyles();
        RegisterDwarfStyles();
    }

    public static IReadOnlyList<DecorationStyle> Styles => styles;

    public static string RaceLabel(DecorationRace race)
    {
        return race switch
        {
            DecorationRace.Human => "人类",
            DecorationRace.Elf => "精灵",
            DecorationRace.Dwarf => "矮人",
            _ => race.ToString()
        };
    }

    public static List<DecorationStyle> StylesFor(DecorationRace race)
    {
        var result = new List<DecorationStyle>();
        foreach (DecorationStyle style in styles)
        {
            if (style.race == race) result.Add(style);
        }
        return result;
    }

    public static DecorationStyle Find(string styleId)
    {
        if (string.IsNullOrWhiteSpace(styleId)) return null;
        foreach (DecorationStyle style in styles)
        {
            if (style.id == styleId) return style;
        }
        return null;
    }

    /// <summary>
    /// 以装备当前位阶为上限，向下最多 3 阶，从目标种族中随机抽取一种风格。
    /// 例如 5 阶装备抽取 2-5 阶，2 阶装备抽取 1-2 阶，1 阶装备固定 1 阶。
    /// </summary>
    public static DecorationStyle Roll(DecorationRace race, int equipmentRank)
    {
        int maxRank = Mathf.Clamp(equipmentRank,
            EquipmentQualityRules.MinRank, EquipmentQualityRules.MaxRank);
        int minRank = Mathf.Max(EquipmentQualityRules.MinRank, maxRank - 3);
        var candidates = new List<DecorationStyle>();
        foreach (DecorationStyle style in styles)
        {
            if (style.race == race && style.rank >= minRank && style.rank <= maxRank)
            {
                candidates.Add(style);
            }
        }
        if (candidates.Count == 0) return null;
        return candidates[UnityEngine.Random.Range(0, candidates.Count)];
    }

    /// <summary>按同风格装备件数结算共鸣，每个风格只取达到的最高层级。</summary>
    public static EquipmentCombatStats EvaluateResonance(
        IEnumerable<DecorationStyle> equippedStyles)
    {
        var result = new EquipmentCombatStats();
        if (equippedStyles == null) return result;

        var counts = new Dictionary<string, int>();
        var styleById = new Dictionary<string, DecorationStyle>();
        foreach (DecorationStyle style in equippedStyles)
        {
            if (style == null || string.IsNullOrWhiteSpace(style.id)) continue;
            counts.TryGetValue(style.id, out int count);
            counts[style.id] = count + 1;
            styleById[style.id] = style;
        }

        foreach (KeyValuePair<string, int> pair in counts)
        {
            if (pair.Value < 2) continue;
            styleById.TryGetValue(pair.Key, out DecorationStyle style);
            if (style == null) continue;
            EquipmentCombatStats bonus = style.ResonanceFor(pair.Value);
            if (bonus != null) result.Add(bonus);
        }
        return result;
    }

    private static DecorationStyle AddStyle(string id, DecorationRace race, int rank,
        string displayName, string motif)
    {
        var style = new DecorationStyle
        {
            id = id,
            race = race,
            rank = rank,
            displayName = displayName,
            motif = motif
        };
        styles.Add(style);
        return style;
    }

    private static void Add(EquipmentCombatStats stats, EquipmentCombatStatType type, int value)
    {
        stats.Add(type, value);
    }

    private static void RegisterHumanStyles()
    {
        DecorationStyle style;

        style = AddStyle("deco_human_1", DecorationRace.Human, 1, "守望者的誓约", "守望者、钢铁与朴素誓言");
        Add(style.resonance2, EquipmentCombatStatType.PhysicalDefense, 2);
        Add(style.resonance4, EquipmentCombatStatType.PhysicalDefense, 5);
        Add(style.resonance4, EquipmentCombatStatType.Shield, 3);
        Add(style.resonance6, EquipmentCombatStatType.PhysicalDefense, 8);
        Add(style.resonance6, EquipmentCombatStatType.Shield, 6);
        Add(style.resonance6, EquipmentCombatStatType.MeleeDamageReduction, 5);

        style = AddStyle("deco_human_2", DecorationRace.Human, 2, "狮鹫的凯旋", "狮鹫纹章、冲锋与凯旋");
        Add(style.resonance2, EquipmentCombatStatType.Speed, 2);
        Add(style.resonance4, EquipmentCombatStatType.Speed, 4);
        Add(style.resonance4, EquipmentCombatStatType.AttackEfficiency, 3);
        Add(style.resonance6, EquipmentCombatStatType.Speed, 6);
        Add(style.resonance6, EquipmentCombatStatType.AttackEfficiency, 5);
        Add(style.resonance6, EquipmentCombatStatType.BreakthroughEfficiency, 5);

        style = AddStyle("deco_human_3", DecorationRace.Human, 3, "银锤的审判", "银锤、异端审判与神圣誓约");
        Add(style.resonance2, EquipmentCombatStatType.Morale, 3);
        Add(style.resonance4, EquipmentCombatStatType.Morale, 6);
        Add(style.resonance4, EquipmentCombatStatType.GuardEfficiency, 4);
        Add(style.resonance6, EquipmentCombatStatType.Morale, 10);
        Add(style.resonance6, EquipmentCombatStatType.GuardEfficiency, 8);
        Add(style.resonance6, EquipmentCombatStatType.PhysicalDamageReduction, 5);

        style = AddStyle("deco_human_4", DecorationRace.Human, 4, "王冠的遗产", "王冠、军功与统率");
        Add(style.resonance2, EquipmentCombatStatType.Morale, 2);
        Add(style.resonance2, EquipmentCombatStatType.AttackPower, 1);
        Add(style.resonance4, EquipmentCombatStatType.Morale, 5);
        Add(style.resonance4, EquipmentCombatStatType.AttackPower, 3);
        Add(style.resonance6, EquipmentCombatStatType.Morale, 8);
        Add(style.resonance6, EquipmentCombatStatType.AttackPower, 5);
        Add(style.resonance6, EquipmentCombatStatType.EnemyMorale, -4);

        style = AddStyle("deco_human_5", DecorationRace.Human, 5, "帝国的壁垒", "帝国军阵、攻防壁垒");
        Add(style.resonance2, EquipmentCombatStatType.AttackPower, 3);
        Add(style.resonance4, EquipmentCombatStatType.AttackPower, 6);
        Add(style.resonance4, EquipmentCombatStatType.PhysicalDefense, 4);
        Add(style.resonance6, EquipmentCombatStatType.AttackPower, 10);
        Add(style.resonance6, EquipmentCombatStatType.PhysicalDefense, 6);
        Add(style.resonance6, EquipmentCombatStatType.AttackEfficiency, 5);

        style = AddStyle("deco_human_6", DecorationRace.Human, 6, "圣堂的荣光", "圣堂、圣火与神性荣光");
        Add(style.resonance2, EquipmentCombatStatType.MagicPower, 3);
        Add(style.resonance4, EquipmentCombatStatType.MagicPower, 6);
        Add(style.resonance4, EquipmentCombatStatType.Shield, 4);
        Add(style.resonance6, EquipmentCombatStatType.MagicPower, 10);
        Add(style.resonance6, EquipmentCombatStatType.Shield, 8);
        Add(style.resonance6, EquipmentCombatStatType.MagicDamageReduction, 5);

        style = AddStyle("deco_human_7", DecorationRace.Human, 7, "神选的降临", "神选者、至高降临");
        Add(style.resonance2, EquipmentCombatStatType.Health, 8);
        Add(style.resonance4, EquipmentCombatStatType.Health, 15);
        Add(style.resonance4, EquipmentCombatStatType.GuardEfficiency, 6);
        Add(style.resonance6, EquipmentCombatStatType.Health, 25);
        Add(style.resonance6, EquipmentCombatStatType.GuardEfficiency, 10);
        Add(style.resonance6, EquipmentCombatStatType.EnemyMorale, -6);
    }

    private static void RegisterElfStyles()
    {
        DecorationStyle style;

        style = AddStyle("deco_elf_1", DecorationRace.Elf, 1, "初叶的呢喃", "初春新叶、生机");
        Add(style.resonance2, EquipmentCombatStatType.Health, 6);
        Add(style.resonance4, EquipmentCombatStatType.Health, 12);
        Add(style.resonance4, EquipmentCombatStatType.Morale, 4);
        Add(style.resonance6, EquipmentCombatStatType.Health, 20);
        Add(style.resonance6, EquipmentCombatStatType.Morale, 8);
        Add(style.resonance6, EquipmentCombatStatType.MaxRecoveryRate, 6);

        style = AddStyle("deco_elf_2", DecorationRace.Elf, 2, "藤蔓的拥抱", "缠绕藤棘、拥抱守护");
        Add(style.resonance2, EquipmentCombatStatType.GuardEfficiency, 3);
        Add(style.resonance4, EquipmentCombatStatType.GuardEfficiency, 6);
        Add(style.resonance4, EquipmentCombatStatType.PhysicalDefense, 4);
        Add(style.resonance6, EquipmentCombatStatType.GuardEfficiency, 10);
        Add(style.resonance6, EquipmentCombatStatType.PhysicalDefense, 7);
        Add(style.resonance6, EquipmentCombatStatType.MeleeCounterEfficiency, 5);

        style = AddStyle("deco_elf_3", DecorationRace.Elf, 3, "林歌的旋律", "林间低语、旋律与士气");
        Add(style.resonance2, EquipmentCombatStatType.Morale, 3);
        Add(style.resonance4, EquipmentCombatStatType.Morale, 6);
        Add(style.resonance4, EquipmentCombatStatType.MagicPower, 3);
        Add(style.resonance6, EquipmentCombatStatType.Morale, 10);
        Add(style.resonance6, EquipmentCombatStatType.MagicPower, 6);
        Add(style.resonance6, EquipmentCombatStatType.MagicDamageReduction, 5);

        style = AddStyle("deco_elf_4", DecorationRace.Elf, 4, "月华的洗礼", "月光洗礼、魔法防御");
        Add(style.resonance2, EquipmentCombatStatType.MagicDefense, 3);
        Add(style.resonance4, EquipmentCombatStatType.MagicDefense, 6);
        Add(style.resonance4, EquipmentCombatStatType.Speed, 3);
        Add(style.resonance6, EquipmentCombatStatType.MagicDefense, 10);
        Add(style.resonance6, EquipmentCombatStatType.Speed, 5);
        Add(style.resonance6, EquipmentCombatStatType.MagicDamageReduction, 5);

        style = AddStyle("deco_elf_5", DecorationRace.Elf, 5, "星辉的凝视", "群星凝视、远程");
        Add(style.resonance2, EquipmentCombatStatType.RangedCounterEfficiency, 4);
        Add(style.resonance4, EquipmentCombatStatType.RangedCounterEfficiency, 8);
        Add(style.resonance4, EquipmentCombatStatType.AttackEfficiency, 3);
        Add(style.resonance6, EquipmentCombatStatType.RangedCounterEfficiency, 12);
        Add(style.resonance6, EquipmentCombatStatType.AttackEfficiency, 6);
        Add(style.resonance6, EquipmentCombatStatType.RangedDamageReduction, 5);

        style = AddStyle("deco_elf_6", DecorationRace.Elf, 6, "古树的记忆", "千年古树、坚韧记忆");
        Add(style.resonance2, EquipmentCombatStatType.PhysicalDefense, 3);
        Add(style.resonance4, EquipmentCombatStatType.PhysicalDefense, 6);
        Add(style.resonance4, EquipmentCombatStatType.Shield, 4);
        Add(style.resonance6, EquipmentCombatStatType.PhysicalDefense, 10);
        Add(style.resonance6, EquipmentCombatStatType.Shield, 8);
        Add(style.resonance6, EquipmentCombatStatType.PhysicalDamageReduction, 5);

        style = AddStyle("deco_elf_7", DecorationRace.Elf, 7, "世界树的冠冕", "世界树脉络、万象冠冕");
        Add(style.resonance2, EquipmentCombatStatType.Health, 10);
        Add(style.resonance2, EquipmentCombatStatType.Morale, 3);
        Add(style.resonance4, EquipmentCombatStatType.Health, 18);
        Add(style.resonance4, EquipmentCombatStatType.Morale, 6);
        Add(style.resonance4, EquipmentCombatStatType.MagicPower, 4);
        Add(style.resonance6, EquipmentCombatStatType.Health, 30);
        Add(style.resonance6, EquipmentCombatStatType.Morale, 10);
        Add(style.resonance6, EquipmentCombatStatType.MagicPower, 8);
        Add(style.resonance6, EquipmentCombatStatType.MagicDamageReduction, 6);
    }

    private static void RegisterDwarfStyles()
    {
        DecorationStyle style;

        style = AddStyle("deco_dwarf_1", DecorationRace.Dwarf, 1, "矿脉的呼唤", "深岩矿层、耐久");
        Add(style.resonance2, EquipmentCombatStatType.Health, 6);
        Add(style.resonance4, EquipmentCombatStatType.Health, 12);
        Add(style.resonance4, EquipmentCombatStatType.PhysicalDefense, 3);
        Add(style.resonance6, EquipmentCombatStatType.Health, 20);
        Add(style.resonance6, EquipmentCombatStatType.PhysicalDefense, 6);
        Add(style.resonance6, EquipmentCombatStatType.MeleeDamageReduction, 5);

        style = AddStyle("deco_dwarf_2", DecorationRace.Dwarf, 2, "熔炉的余烬", "铁砧火星、攻击");
        Add(style.resonance2, EquipmentCombatStatType.AttackPower, 3);
        Add(style.resonance4, EquipmentCombatStatType.AttackPower, 6);
        Add(style.resonance4, EquipmentCombatStatType.AttackEfficiency, 3);
        Add(style.resonance6, EquipmentCombatStatType.AttackPower, 10);
        Add(style.resonance6, EquipmentCombatStatType.AttackEfficiency, 6);
        Add(style.resonance6, EquipmentCombatStatType.BreakthroughEfficiency, 5);

        style = AddStyle("deco_dwarf_3", DecorationRace.Dwarf, 3, "山岳的壁垒", "群山石门、坚韧");
        Add(style.resonance2, EquipmentCombatStatType.PhysicalDefense, 3);
        Add(style.resonance4, EquipmentCombatStatType.PhysicalDefense, 6);
        Add(style.resonance4, EquipmentCombatStatType.Shield, 4);
        Add(style.resonance6, EquipmentCombatStatType.PhysicalDefense, 10);
        Add(style.resonance6, EquipmentCombatStatType.Shield, 8);
        Add(style.resonance6, EquipmentCombatStatType.MeleeDamageReduction, 5);

        style = AddStyle("deco_dwarf_4", DecorationRace.Dwarf, 4, "符文的回响", "符文刻痕、魔法");
        Add(style.resonance2, EquipmentCombatStatType.MagicPower, 3);
        Add(style.resonance4, EquipmentCombatStatType.MagicPower, 6);
        Add(style.resonance4, EquipmentCombatStatType.MagicDefense, 3);
        Add(style.resonance6, EquipmentCombatStatType.MagicPower, 10);
        Add(style.resonance6, EquipmentCombatStatType.MagicDefense, 6);
        Add(style.resonance6, EquipmentCombatStatType.MagicDamageReduction, 5);

        style = AddStyle("deco_dwarf_5", DecorationRace.Dwarf, 5, "雷鸣的裁决", "雷暴铁砧、速度与反击");
        Add(style.resonance2, EquipmentCombatStatType.Speed, 3);
        Add(style.resonance4, EquipmentCombatStatType.Speed, 5);
        Add(style.resonance4, EquipmentCombatStatType.MeleeCounterEfficiency, 5);
        Add(style.resonance6, EquipmentCombatStatType.Speed, 8);
        Add(style.resonance6, EquipmentCombatStatType.MeleeCounterEfficiency, 10);
        Add(style.resonance6, EquipmentCombatStatType.AttackEfficiency, 5);

        style = AddStyle("deco_dwarf_6", DecorationRace.Dwarf, 6, "龙火的誓言", "熔岩龙火、爆发");
        Add(style.resonance2, EquipmentCombatStatType.AttackPower, 4);
        Add(style.resonance2, EquipmentCombatStatType.Morale, 2);
        Add(style.resonance4, EquipmentCombatStatType.AttackPower, 8);
        Add(style.resonance4, EquipmentCombatStatType.Morale, 4);
        Add(style.resonance4, EquipmentCombatStatType.BreakthroughEfficiency, 5);
        Add(style.resonance6, EquipmentCombatStatType.AttackPower, 14);
        Add(style.resonance6, EquipmentCombatStatType.Morale, 8);
        Add(style.resonance6, EquipmentCombatStatType.BreakthroughEfficiency, 10);
        Add(style.resonance6, EquipmentCombatStatType.EnemyMorale, -4);

        style = AddStyle("deco_dwarf_7", DecorationRace.Dwarf, 7, "始祖的权柄", "创世熔炉、至高防御");
        Add(style.resonance2, EquipmentCombatStatType.PhysicalDefense, 4);
        Add(style.resonance2, EquipmentCombatStatType.Health, 8);
        Add(style.resonance4, EquipmentCombatStatType.PhysicalDefense, 8);
        Add(style.resonance4, EquipmentCombatStatType.Health, 16);
        Add(style.resonance4, EquipmentCombatStatType.GuardEfficiency, 5);
        Add(style.resonance6, EquipmentCombatStatType.PhysicalDefense, 14);
        Add(style.resonance6, EquipmentCombatStatType.Health, 28);
        Add(style.resonance6, EquipmentCombatStatType.GuardEfficiency, 10);
        Add(style.resonance6, EquipmentCombatStatType.PhysicalDamageReduction, 6);
    }
}

/// <summary>装饰品实例携带的种族与装饰值。</summary>
[Serializable]
public sealed class DecorationItemAttributes
{
    public DecorationRace race;
    public int decorationValue;

    public string RaceLabel => DecorationRegistry.RaceLabel(race);

    public DecorationItemAttributes Copy()
    {
        return new DecorationItemAttributes
        {
            race = race,
            decorationValue = decorationValue
        };
    }
}

public static class DecorationItemRegistry
{
    public const int MaxStack = 200;

    private static readonly int[] decorationValues = { 3, 8, 20, 50 };

    public static void EnsureRegistered()
    {
        RegisterRace(DecorationRace.Human,
            new[] { "亚麻饰带", "银线饰边", "鎏金纹章", "圣辉冠饰" });
        RegisterRace(DecorationRace.Elf,
            new[] { "嫩叶饰片", "藤蔓饰条", "月华饰坠", "星辉冠羽" });
        RegisterRace(DecorationRace.Dwarf,
            new[] { "铜铆饰钉", "铁艺饰扣", "符文饰牌", "秘银徽章" });
    }

    private static void RegisterRace(DecorationRace race, string[] names)
    {
        for (int index = 0; index < names.Length; index++)
        {
            ItemRegistry.Register(new ItemDefinition
            {
                id = $"deco_item_{(int)race}_{index + 1}",
                displayName = names[index],
                type = ItemType.Decoration,
                rank = index + 1,
                quality = ItemQuality.Normal,
                value = decorationValues[index] * 10,
                isConsumable = true,
                canStack = true,
                maxStack = MaxStack,
                decorationAttributes = new DecorationItemAttributes
                {
                    race = race,
                    decorationValue = decorationValues[index]
                }
            });
        }
    }

    public static int GetDecorationValue(InventorySystem inventory, DecorationRace race)
    {
        if (inventory == null) return 0;
        int total = 0;
        foreach (InventoryItem item in inventory.GetItems())
        {
            DecorationItemAttributes attributes = item?.item?.decorationAttributes;
            if (attributes == null || attributes.race != race) continue;
            total += Mathf.Max(0, item.quantity) * Mathf.Max(0, attributes.decorationValue);
        }
        return total;
    }

    /// <summary>按装饰值从高到低扣除，满足需求即止；多出部分计入消耗、不返还。</summary>
    public static bool TryConsumeDecorationValue(InventorySystem inventory, DecorationRace race,
        int requiredValue, out List<InventoryItem> consumedItems, out string message)
    {
        consumedItems = new List<InventoryItem>();
        message = string.Empty;
        if (inventory == null)
        {
            message = "背包不可用。";
            return false;
        }
        if (requiredValue <= 0) return true;

        int totalValue = GetDecorationValue(inventory, race);
        if (totalValue < requiredValue)
        {
            message = $"装饰值不足：需要 {requiredValue}，当前" +
                $"{DecorationRegistry.RaceLabel(race)}装饰品合计 {totalValue}。";
            return false;
        }

        var candidates = new List<InventoryItem>();
        foreach (InventoryItem item in inventory.GetItems())
        {
            DecorationItemAttributes attributes = item?.item?.decorationAttributes;
            if (attributes == null || attributes.race != race || item.quantity <= 0) continue;
            candidates.Add(item);
        }
        candidates.Sort((left, right) =>
            right.item.decorationAttributes.decorationValue.CompareTo(
                left.item.decorationAttributes.decorationValue));

        int remaining = requiredValue;
        foreach (InventoryItem candidate in candidates)
        {
            if (remaining <= 0) break;
            int perValue = Mathf.Max(1, candidate.item.decorationAttributes.decorationValue);
            int needed = (remaining + perValue - 1) / perValue;
            int removed = Mathf.Min(needed, candidate.quantity);
            if (removed <= 0) continue;

            GameItem consumedItem = candidate.item.Copy();
            consumedItem.instanceId = Guid.NewGuid().ToString("N");
            consumedItems.Add(new InventoryItem(
                $"item_{consumedItem.instanceId}", candidate.displayName,
                removed, candidate.color, consumedItem));
            if (!inventory.TryRemoveItemQuantity(candidate, removed))
            {
                message = "扣除装饰品失败。";
                return false;
            }
            remaining -= removed * perValue;
        }

        if (remaining > 0)
        {
            message = "装饰值不足。";
            return false;
        }
        return true;
    }
}
