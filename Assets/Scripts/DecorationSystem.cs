using System;
using System.Collections.Generic;
using UnityEngine;

public enum DecorationRace
{
    Human = 0,
    Elf = 1,
    Dwarf = 2
}

/// <summary>装饰共鸣属于整套装备，独立于单件装备的品质、强化和装备大师倍率。</summary>
public sealed class DecorationBonus
{
    public readonly EquipmentCombatStats stats = new();
    public int healthPercent, attackPercent, defensePercent, shieldPercent;
    public int attackCount, meleeCounterCount, rangedCounterCount;
    public int skillChance, cooldownReduction;

    public void Add(DecorationBonus other)
    {
        if (other == null) return;
        stats.Add(other.stats);
        healthPercent += other.healthPercent;
        attackPercent += other.attackPercent;
        defensePercent += other.defensePercent;
        shieldPercent += other.shieldPercent;
        attackCount += other.attackCount;
        meleeCounterCount += other.meleeCounterCount;
        rangedCounterCount += other.rangedCounterCount;
        skillChance += other.skillChance;
        cooldownReduction += other.cooldownReduction;
    }

    // 各套装的同类比例先相加，每项只对英雄裸属性取整一次。比例护盾在开战时结算。
    public void ApplyTo(EquipmentCombatStats total, GameCharacter hero)
    {
        total.Add(stats);
        total.health += Mathf.RoundToInt(hero.maxHealth * healthPercent / 100f);
        total.attackPower += Mathf.RoundToInt(hero.attackPower * attackPercent / 100f);
        total.magicPower += Mathf.RoundToInt(hero.magicPower * attackPercent / 100f);
        total.physicalDefense += Mathf.RoundToInt(hero.physicalDefense * defensePercent / 100f);
        total.magicDefense += Mathf.RoundToInt(hero.magicDefense * defensePercent / 100f);
    }

    public string Describe()
    {
        var parts = stats.FormatParts();
        if (healthPercent > 0) parts.Add($"基础生命上限+{healthPercent}%");
        if (attackPercent > 0) parts.Add($"基础双攻+{attackPercent}%");
        if (defensePercent > 0) parts.Add($"基础双防+{defensePercent}%");
        if (shieldPercent > 0) parts.Add($"护盾+生命上限的{shieldPercent}%");
        if (attackCount > 0) parts.Add($"普通攻击次数+{attackCount}");
        if (meleeCounterCount > 0) parts.Add($"近战反击次数+{meleeCounterCount}");
        if (rangedCounterCount > 0) parts.Add($"远程反击次数+{rangedCounterCount}");
        if (skillChance > 0) parts.Add($"技能触发率+{skillChance}个百分点");
        if (cooldownReduction > 0) parts.Add($"主动技能冷却−{cooldownReduction}回合");
        return string.Join("、", parts);
    }
}

/// <summary>一种可装饰到装备上的种族风格及其 2/4/6 件共鸣加成。</summary>
public sealed class DecorationStyle
{
    public string id;
    public DecorationRace race;
    public int rank;
    public string displayName;
    public string motif;
    public DecorationBonus resonance2;
    public DecorationBonus resonance4;
    public DecorationBonus resonance6;

    public void AppendBonuses(List<string> lines)
    {
        lines.Add($"2件  {resonance2.Describe()}");
        lines.Add($"4件  {resonance4.Describe()}");
        lines.Add($"6件  {resonance6.Describe()}");
    }

    public DecorationBonus ResonanceFor(int equippedCount)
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
        AddStyle("deco_human_1", DecorationRace.Human, 1, "守望者的誓约", "守望者、钢铁与朴素誓言",
            new() { stats = { physicalDefense = 2 } },
            new() { stats = { physicalDefense = 4, shield = 12 } },
            new() { stats = { physicalDefense = 6, shield = 24, meleeDamageReduction = 3 } });

        AddStyle("deco_human_2", DecorationRace.Human, 2, "狮鹫的凯旋", "狮鹫纹章、冲锋与凯旋",
            new() { stats = { speed = 1 } },
            new() { stats = { speed = 2, attackEfficiency = 6 } },
            new() { stats = { speed = 3, attackEfficiency = 12, breakthroughEfficiency = 25, criticalChance = 3 } });

        AddStyle("deco_human_3", DecorationRace.Human, 3, "银锤的审判", "银锤、异端审判与神圣誓约",
            new() { stats = { morale = 4 }, healthPercent = 4 },
            new() { stats = { morale = 7, guardEfficiency = 25 }, healthPercent = 5 },
            new() { stats = { morale = 12, guardEfficiency = 45, physicalDamageReduction = 6 }, healthPercent = 6 });

        AddStyle("deco_human_4", DecorationRace.Human, 4, "王冠的遗产", "王冠、军功与统率",
            new() { stats = { morale = 5, attackPower = 2 } },
            new() { stats = { morale = 9, attackPower = 5, enemyMorale = -3 } },
            new() { stats = { morale = 15, attackPower = 8, enemyMorale = -6, criticalChance = 5 } });

        AddStyle("deco_human_5", DecorationRace.Human, 5, "帝国的壁垒", "帝国军阵、攻防壁垒",
            new() { defensePercent = 7 },
            new() { defensePercent = 10, attackPercent = 6 },
            new() { stats = { attackEfficiency = 15 }, defensePercent = 14, attackPercent = 10, shieldPercent = 6 });

        AddStyle("deco_human_6", DecorationRace.Human, 6, "圣堂的荣光", "圣堂、圣火与神性荣光",
            new() { stats = { magicPower = 6, shield = 18 } },
            new() { stats = { magicPower = 10, shield = 30 }, shieldPercent = 6 },
            new() { stats = { magicPower = 16, shield = 40, magicDamageReduction = 8, criticalChance = 6 }, shieldPercent = 12 });

        AddStyle("deco_human_7", DecorationRace.Human, 7, "神选的降临", "神选者、至高降临",
            new() { stats = { morale = 5 }, healthPercent = 9 },
            new() { stats = { morale = 10, guardEfficiency = 50 }, healthPercent = 15, attackPercent = 4 },
            new() { stats = { morale = 15, guardEfficiency = 70, enemyMorale = -6 }, healthPercent = 20, attackPercent = 8, skillChance = 8 });

        AddStyle("deco_elf_1", DecorationRace.Elf, 1, "初叶的呢喃", "初春新叶、生机",
            new() { healthPercent = 3 },
            new() { stats = { morale = 4 }, healthPercent = 5 },
            new() { stats = { morale = 7, maxRecoveryRate = 6 }, healthPercent = 8 });

        AddStyle("deco_elf_2", DecorationRace.Elf, 2, "藤蔓的拥抱", "缠绕藤棘、拥抱守护",
            new() { stats = { guardEfficiency = 15, physicalDefense = 2 } },
            new() { stats = { guardEfficiency = 25, physicalDefense = 4 } },
            new() { stats = { guardEfficiency = 40, physicalDefense = 7, meleeCounterEfficiency = 12, shield = 18 } });

        AddStyle("deco_elf_3", DecorationRace.Elf, 3, "林歌的旋律", "林间低语、旋律与士气",
            new() { stats = { magicPower = 4 } },
            new() { stats = { magicPower = 7, morale = 6 } },
            new() { stats = { magicPower = 10, morale = 10, magicDamageReduction = 5, criticalChance = 4 } });

        AddStyle("deco_elf_4", DecorationRace.Elf, 4, "月华的洗礼", "月光洗礼、魔法防御",
            new() { stats = { magicDefense = 4, speed = 1 } },
            new() { stats = { magicDefense = 8, speed = 2 }, shieldPercent = 4 },
            new() { stats = { magicDefense = 12, speed = 3, magicDamageReduction = 6 }, shieldPercent = 8 });

        AddStyle("deco_elf_5", DecorationRace.Elf, 5, "星辉的凝视", "群星凝视、远程",
            new() { stats = { criticalChance = 5, rangedDamageReduction = 3 } },
            new() { stats = { criticalChance = 8, rangedCounterEfficiency = 14, rangedDamageReduction = 5 } },
            new() { stats = { criticalChance = 10, rangedCounterEfficiency = 24, rangedDamageReduction = 6 }, rangedCounterCount = 1 });

        AddStyle("deco_elf_6", DecorationRace.Elf, 6, "古树的记忆", "千年古树、坚韧记忆",
            new() { healthPercent = 7, defensePercent = 4 },
            new() { healthPercent = 12, defensePercent = 8, shieldPercent = 5 },
            new() { stats = { physicalDamageReduction = 6 }, healthPercent = 18, defensePercent = 14, shieldPercent = 10 });

        AddStyle("deco_elf_7", DecorationRace.Elf, 7, "世界树的冠冕", "世界树脉络、万象冠冕",
            new() { stats = { magicPower = 4 }, healthPercent = 9 },
            new() { stats = { magicPower = 10, maxRecoveryRate = 8 }, healthPercent = 15 },
            new() { stats = { magicPower = 16, maxRecoveryRate = 12, magicDamageReduction = 6 }, healthPercent = 20, cooldownReduction = 1 });

        AddStyle("deco_dwarf_1", DecorationRace.Dwarf, 1, "矿脉的呼唤", "深岩矿层、耐久",
            new() { healthPercent = 3 },
            new() { stats = { physicalDefense = 3 }, healthPercent = 5 },
            new() { stats = { physicalDefense = 5, meleeDamageReduction = 3 }, healthPercent = 8 });

        AddStyle("deco_dwarf_2", DecorationRace.Dwarf, 2, "熔炉的余烬", "铁砧火星、攻击",
            new() { stats = { attackPower = 3 } },
            new() { stats = { attackPower = 5, criticalDamage = 8 } },
            new() { stats = { attackPower = 8, criticalDamage = 15, criticalChance = 4 } });

        AddStyle("deco_dwarf_3", DecorationRace.Dwarf, 3, "山岳的壁垒", "群山石门、坚韧",
            new() { stats = { physicalDefense = 5 } },
            new() { stats = { physicalDefense = 8, shield = 20 } },
            new() { stats = { physicalDefense = 10, shield = 30, meleeDamageReduction = 5 }, shieldPercent = 4 });

        AddStyle("deco_dwarf_4", DecorationRace.Dwarf, 4, "符文的回响", "符文刻痕、魔法",
            new() { stats = { magicPower = 4, magicDefense = 2 } },
            new() { stats = { magicPower = 7, magicDefense = 5, criticalDamage = 10 } },
            new() { stats = { magicPower = 12, magicDefense = 8, criticalDamage = 20, magicDamageReduction = 5 } });

        AddStyle("deco_dwarf_5", DecorationRace.Dwarf, 5, "雷鸣的裁决", "雷暴铁砧、速度与反击",
            new() { stats = { speed = 2, attackEfficiency = 5 } },
            new() { stats = { speed = 3, meleeCounterEfficiency = 15, attackEfficiency = 8 } },
            new() { stats = { speed = 4, meleeCounterEfficiency = 25, attackEfficiency = 12 }, meleeCounterCount = 1 });

        AddStyle("deco_dwarf_6", DecorationRace.Dwarf, 6, "龙火的誓言", "熔岩龙火、爆发",
            new() { stats = { criticalDamage = 8 }, attackPercent = 6 },
            new() { stats = { criticalDamage = 18, criticalChance = 5 }, attackPercent = 10 },
            new() { stats = { criticalDamage = 30, criticalChance = 10, breakthroughEfficiency = 45 }, attackPercent = 15 });

        AddStyle("deco_dwarf_7", DecorationRace.Dwarf, 7, "始祖的权柄", "创世熔炉、至高防御",
            new() { defensePercent = 7, healthPercent = 5 },
            new() { defensePercent = 12, healthPercent = 10, shieldPercent = 6 },
            new() { defensePercent = 16, healthPercent = 14, shieldPercent = 8, attackCount = 1 });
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

    private static void AddStyle(string id, DecorationRace race, int rank, string name, string motif,
        DecorationBonus two, DecorationBonus four, DecorationBonus six)
    {
        styles.Add(new DecorationStyle
        {
            id = id, race = race, rank = rank, displayName = name, motif = motif,
            resonance2 = two, resonance4 = four, resonance6 = six
        });
    }

    // 装备通过风格 ID 取得注册表中的唯一实例。面板和战斗使用相同的计数。
    public static DecorationBonus EvaluateResonance(IEnumerable<UnitEquipmentSlot> slots,
        List<string> summary = null)
    {
        var result = new DecorationBonus();
        if (slots == null) return result;
        var counts = new Dictionary<DecorationStyle, int>();
        foreach (var slot in slots)
        {
            var style = slot?.ActiveItem?.DecorationStyle;
            if (style == null) continue;
            counts.TryGetValue(style, out int count);
            counts[style] = count + 1;
        }

        foreach (var pair in counts)
        {
            var bonus = pair.Key.ResonanceFor(pair.Value);
            result.Add(bonus);
            summary?.Add($"{pair.Key.displayName} · {pair.Value}/6 件  " +
                (bonus == null ? "未激活" : $"{pair.Value / 2 * 2}件共鸣  {bonus.Describe()}"));
        }
        return result;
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
    public const int MaxStack = InventorySystem.MaterialStackLimit;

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
