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

    internal DecorationBonus Boosted(float factor)
    {
        if (factor == 1f) return this;
        // 件数、次数和四阶六件套特殊能力均不参与倍率。不可写回共享套装定义。
        var result = new DecorationBonus
        {
            healthPercent = Mathf.RoundToInt(healthPercent * factor),
            attackPercent = Mathf.RoundToInt(attackPercent * factor),
            defensePercent = Mathf.RoundToInt(defensePercent * factor),
            shieldPercent = Mathf.RoundToInt(shieldPercent * factor),
            attackCount = attackCount, meleeCounterCount = meleeCounterCount,
            rangedCounterCount = rangedCounterCount, skillChance = skillChance,
            cooldownReduction = cooldownReduction
        };
        result.stats.Add(stats.Scaled(factor));
        return result;
    }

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
    internal int crest;
    internal string[] designTitles;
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
        AddStyle("deco_human_1", DecorationRace.Human, 1, "守望者的誓约", "物理防御", 0,
            "城垛银线|誓约纹章|长夜守望|铁卫盾谱",
            new() { stats = { physicalDefense = 3 } },
            new() { stats = { physicalDefense = 5, shield = 15 } },
            new() { stats = { physicalDefense = 8, shield = 30, meleeDamageReduction = 4 } });

        AddStyle("deco_human_2", DecorationRace.Human, 1, "狮鹫的凯旋", "速度与突破", 1,
            "金翼冲阵|狮鹫扬旗|破云长翎|凯旋行列",
            new() { stats = { speed = 1, breakthroughEfficiency = 10 } },
            new() { stats = { speed = 2, breakthroughEfficiency = 20 } },
            new() { stats = { speed = 3, breakthroughEfficiency = 40, criticalChance = 4 } });

        AddStyle("deco_human_8", DecorationRace.Human, 1, "远征者的勋章", "攻击效率", 2,
            "远征绶带|长路铜章|万里征尘|边塞军徽",
            new() { stats = { attackEfficiency = 6 } },
            new() { stats = { attackEfficiency = 12, attackPower = 3 } },
            new() { stats = { attackEfficiency = 20, attackPower = 6, morale = 6 } });

        AddStyle("deco_human_3", DecorationRace.Human, 2, "银锤的审判", "守护与物理减伤", 2,
            "银锤判词|法槌刻印|白银律令|裁决天平",
            new() { stats = { guardEfficiency = 25 }, healthPercent = 3 },
            new() { stats = { guardEfficiency = 45, physicalDamageReduction = 3 }, healthPercent = 6 },
            new() { stats = { guardEfficiency = 75, physicalDamageReduction = 7 }, healthPercent = 10 });

        AddStyle("deco_human_4", DecorationRace.Human, 2, "王冠的遗产", "士气压制", 3,
            "传世金冠|王庭礼制|紫绶王印|加冕长卷",
            new() { stats = { morale = 5, attackPower = 3 } },
            new() { stats = { morale = 10, attackPower = 6, enemyMorale = -4 } },
            new() { stats = { morale = 16, attackPower = 10, enemyMorale = -8, criticalChance = 5 } });

        AddStyle("deco_human_5", DecorationRace.Human, 3, "帝国的壁垒", "综合攻防", 4,
            "盾墙列阵|帝国方阵|铁壁连城|不落雄关",
            new() { defensePercent = 7 },
            new() { defensePercent = 11, attackPercent = 7 },
            new() { stats = { attackEfficiency = 18 }, defensePercent = 16, attackPercent = 12, shieldPercent = 8 });

        AddStyle("deco_human_6", DecorationRace.Human, 3, "圣堂的荣光", "魔攻与护盾", 5,
            "彩窗流光|圣堂穹顶|晨钟金缕|白焰圣坛",
            new() { stats = { magicPower = 7, shield = 20 } },
            new() { stats = { magicPower = 12, shield = 35 }, shieldPercent = 6 },
            new() { stats = { magicPower = 18, shield = 50, magicDamageReduction = 8 }, shieldPercent = 12 });

        AddStyle("deco_human_7", DecorationRace.Human, 4, "神选的降临", "技能触发", 6,
            "天启金箔|神选印记|光临圣座|垂天羽冠",
            new() { stats = { morale = 5 }, healthPercent = 9 },
            new() { stats = { morale = 10, guardEfficiency = 50 }, healthPercent = 15, attackPercent = 5 },
            new() { stats = { morale = 15, guardEfficiency = 80 }, healthPercent = 20, attackPercent = 10, skillChance = 8 });

        AddStyle("deco_human_9", DecorationRace.Human, 4, "征服者的桂冠", "突破与持续输出", 4,
            "黄金月桂|万邦来朝|征服者战歌|常胜冠冕",
            new() { stats = { breakthroughEfficiency = 30 }, attackPercent = 8 },
            new() { stats = { breakthroughEfficiency = 60, attackEfficiency = 20 }, attackPercent = 14 },
            new() { stats = { breakthroughEfficiency = 100, attackEfficiency = 35, criticalChance = 12, criticalDamage = 25 }, attackPercent = 22 });

        AddStyle("deco_elf_1", DecorationRace.Elf, 1, "初叶的呢喃", "生命回复", 0,
            "新芽小调|春枝细语|薄绿初绽|嫩叶脉络",
            new() { healthPercent = 4 },
            new() { stats = { morale = 4 }, healthPercent = 7 },
            new() { stats = { morale = 8, maxRecoveryRate = 8 }, healthPercent = 10 });

        AddStyle("deco_elf_2", DecorationRace.Elf, 1, "藤蔓的拥抱", "守护", 1,
            "青藤绕盾|荆棘结环|缠枝花纹|蔓生之庭",
            new() { stats = { guardEfficiency = 20 } },
            new() { stats = { guardEfficiency = 35, physicalDefense = 4 } },
            new() { stats = { guardEfficiency = 55, physicalDefense = 7, meleeCounterEfficiency = 15 } });

        AddStyle("deco_elf_8", DecorationRace.Elf, 1, "晨露的微光", "速度与魔攻", 2,
            "晨露凝珠|曦光折影|薄雾微明|朝露银丝",
            new() { stats = { speed = 1, magicPower = 2 } },
            new() { stats = { speed = 2, magicPower = 5 } },
            new() { stats = { speed = 3, magicPower = 8, attackEfficiency = 10 } });

        AddStyle("deco_elf_3", DecorationRace.Elf, 2, "林歌的旋律", "魔攻与士气", 2,
            "林间和声|风过琴弦|青荫长歌|鸣泉谱",
            new() { stats = { magicPower = 5, morale = 3 } },
            new() { stats = { magicPower = 9, morale = 7, criticalChance = 3 } },
            new() { stats = { magicPower = 14, morale = 12, criticalChance = 6, magicDamageReduction = 5 } });

        AddStyle("deco_elf_4", DecorationRace.Elf, 2, "月华的洗礼", "魔法防御", 3,
            "月轮银辉|弦月清泉|满月湖心|月白涟漪",
            new() { stats = { magicDefense = 5, speed = 1 } },
            new() { stats = { magicDefense = 9, speed = 2 }, shieldPercent = 5 },
            new() { stats = { magicDefense = 14, speed = 3, magicDamageReduction = 7 }, shieldPercent = 10 });

        AddStyle("deco_elf_5", DecorationRace.Elf, 3, "星辉的凝视", "远程反击", 4,
            "猎星长弓|流矢星图|星眸夜巡|天弦一线",
            new() { stats = { criticalChance = 5, rangedDamageReduction = 3 } },
            new() { stats = { criticalChance = 8, rangedCounterEfficiency = 20, rangedDamageReduction = 5 } },
            new() { stats = { criticalChance = 12, rangedCounterEfficiency = 35, rangedDamageReduction = 8 }, rangedCounterCount = 1 });

        AddStyle("deco_elf_6", DecorationRace.Elf, 3, "古树的记忆", "生命与防御", 5,
            "千年轮纹|年轮秘藏|深根盘石|古木回忆",
            new() { healthPercent = 8, defensePercent = 4 },
            new() { healthPercent = 14, defensePercent = 9, shieldPercent = 6 },
            new() { stats = { physicalDamageReduction = 6 }, healthPercent = 22, defensePercent = 15, shieldPercent = 12 });

        AddStyle("deco_elf_7", DecorationRace.Elf, 4, "世界树的冠冕", "技能冷却", 6,
            "万枝同辉|翠冠擎天|世界树颂|常青天穹",
            new() { stats = { magicPower = 6 }, healthPercent = 9 },
            new() { stats = { magicPower = 12, maxRecoveryRate = 10 }, healthPercent = 15 },
            new() { stats = { magicPower = 20, maxRecoveryRate = 15, magicDamageReduction = 8 }, healthPercent = 20, cooldownReduction = 1 });

        AddStyle("deco_elf_9", DecorationRace.Elf, 4, "永夜的星轨", "先手与暴击", 4,
            "永夜星盘|群星巡天|极夜流光|银河长弧",
            new() { stats = { speed = 3, criticalChance = 5 } },
            new() { stats = { speed = 5, criticalChance = 10, breakthroughEfficiency = 55, criticalDamage = 15 } },
            new() { stats = { speed = 8, criticalChance = 18, breakthroughEfficiency = 95, criticalDamage = 45, attackEfficiency = 25 } });

        AddStyle("deco_dwarf_1", DecorationRace.Dwarf, 1, "矿脉的呼唤", "生命与物防", 0,
            "岩层剖纹|深井回音|石心矿脉|赤铜断面",
            new() { healthPercent = 4 },
            new() { stats = { physicalDefense = 3 }, healthPercent = 7 },
            new() { stats = { physicalDefense = 6, meleeDamageReduction = 3 }, healthPercent = 11 });

        AddStyle("deco_dwarf_2", DecorationRace.Dwarf, 1, "熔炉的余烬", "攻击与暴伤", 1,
            "炉火余辉|炭星飞溅|余烬烙印|赤焰淬锋",
            new() { stats = { attackPower = 3 } },
            new() { stats = { attackPower = 6, criticalDamage = 10 } },
            new() { stats = { attackPower = 9, criticalDamage = 20, criticalChance = 4 } });

        AddStyle("deco_dwarf_8", DecorationRace.Dwarf, 1, "铁砧的回声", "近战反击", 2,
            "铁砧三响|锤痕交叠|钢铁回声|百锻重纹",
            new() { stats = { meleeCounterEfficiency = 10 } },
            new() { stats = { meleeCounterEfficiency = 18, physicalDefense = 3 } },
            new() { stats = { meleeCounterEfficiency = 28, physicalDefense = 6, guardEfficiency = 30 } });

        AddStyle("deco_dwarf_3", DecorationRace.Dwarf, 2, "山岳的壁垒", "护盾与近战减伤", 2,
            "群山石门|重岩巨垒|断崖高墙|磐石封关",
            new() { stats = { physicalDefense = 5, shield = 10 } },
            new() { stats = { physicalDefense = 9, shield = 25 }, shieldPercent = 4 },
            new() { stats = { physicalDefense = 13, shield = 40, meleeDamageReduction = 6 }, shieldPercent = 8 });

        AddStyle("deco_dwarf_4", DecorationRace.Dwarf, 2, "符文的回响", "魔法攻防", 3,
            "秘银铭辞|符石环刻|古语刻痕|回音碑拓",
            new() { stats = { magicPower = 5, magicDefense = 3 } },
            new() { stats = { magicPower = 9, magicDefense = 6, criticalDamage = 12 } },
            new() { stats = { magicPower = 14, magicDefense = 10, criticalDamage = 22, magicDamageReduction = 6 } });

        AddStyle("deco_dwarf_5", DecorationRace.Dwarf, 3, "雷鸣的裁决", "近战反击次数", 4,
            "霹雳战锤|雷霆裂痕|风暴铜鼓|奔雷回击",
            new() { stats = { speed = 2, attackEfficiency = 8 } },
            new() { stats = { speed = 3, attackEfficiency = 15, meleeCounterEfficiency = 20 } },
            new() { stats = { speed = 4, attackEfficiency = 22, meleeCounterEfficiency = 35 }, meleeCounterCount = 1 });

        AddStyle("deco_dwarf_6", DecorationRace.Dwarf, 3, "龙火的誓言", "暴击爆发", 5,
            "龙息赤金|熔岩鳞片|火龙盟誓|焚山烈焰",
            new() { stats = { criticalDamage = 10 }, attackPercent = 7 },
            new() { stats = { criticalDamage = 22, criticalChance = 6 }, attackPercent = 12 },
            new() { stats = { criticalDamage = 35, criticalChance = 12, breakthroughEfficiency = 50 }, attackPercent = 18 });

        AddStyle("deco_dwarf_7", DecorationRace.Dwarf, 4, "始祖的权柄", "普通攻击次数", 6,
            "先祖王印|初代神锤|开山大典|众王石刻",
            new() { defensePercent = 7, healthPercent = 5 },
            new() { defensePercent = 12, healthPercent = 10, shieldPercent = 6 },
            new() { defensePercent = 16, healthPercent = 14, shieldPercent = 8, attackCount = 1 });

        AddStyle("deco_dwarf_9", DecorationRace.Dwarf, 4, "永铸的王座", "极限防御", 4,
            "黑钢王座|永铸金身|不朽山王|铁王厅堂",
            new() { stats = { guardEfficiency = 35 }, defensePercent = 9 },
            new() { stats = { guardEfficiency = 75 }, defensePercent = 16, shieldPercent = 10 },
            new() { stats = { guardEfficiency = 130, physicalDamageReduction = 10, magicDamageReduction = 10 }, defensePercent = 25, shieldPercent = 20 });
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

    private static void AddStyle(string id, DecorationRace race, int rank, string name, string motif, int crest, string titles,
        DecorationBonus two, DecorationBonus four, DecorationBonus six)
    {
        // 低阶套装让两件即可形成战斗收益，随套装完善收窄增幅，保留高阶套装的优势。
        float boost = rank == 1 ? .5f : rank == 2 ? .25f : 0f;
        styles.Add(new DecorationStyle
        {
            id = id, race = race, rank = rank, displayName = name, motif = motif,
            crest = crest, designTitles = titles.Split('|'),
            resonance2 = two.Boosted(1f + boost),
            resonance4 = four.Boosted(1f + boost * .6f),
            resonance6 = six.Boosted(1f + boost * .3f)
        });
    }

    // 装备通过风格 ID 取得注册表中的唯一实例。面板和战斗使用相同的计数。
    public static DecorationBonus EvaluateResonance(IEnumerable<UnitEquipmentSlot> slots,
        List<string> summary = null)
    {
        var result = new DecorationBonus();
        if (slots == null) return result;
        var counts = new Dictionary<DecorationStyle, (int pieces, int boost)>();
        foreach (var slot in slots)
        {
            var style = slot?.ActiveItem?.DecorationStyle;
            if (style == null) continue;
            counts.TryGetValue(style, out var group);
            counts[style] = (group.pieces + 1, group.boost + slot.ActiveItem.DecorationBoost);
        }

        foreach (var pair in counts)
        {
            int count = pair.Value.pieces;
            var bonus = pair.Key.ResonanceFor(count)?.Boosted(1f + pair.Value.boost / (100f * count));
            result.Add(bonus);
            summary?.Add($"{pair.Key.displayName} · {count}/6 件  " +
                (bonus == null ? "未激活" : $"{count / 2 * 2}件共鸣  {bonus.Describe()}"));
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
    public const int MaxStack = InventorySystem.SupplyStackLimit;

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
