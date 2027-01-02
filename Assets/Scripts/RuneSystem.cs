using System;
using System.Collections.Generic;
using UnityEngine;

public enum RuneType
{
    Battle,
    Destruction,
    Guardian,
    Life,
    Curse,
    Element,
    Arcane
}

public enum RuneOrigin
{
    Creation,
    Nature,
    Earth,
    Chaos,
    Underworld,
    Void,
    StarSea
}

public static class RuneRules
{
    public static string TypeLabel(RuneType type) => type switch
    {
        RuneType.Battle => "战斗",
        RuneType.Destruction => "毁灭",
        RuneType.Guardian => "守护",
        RuneType.Life => "生命",
        RuneType.Curse => "诅咒",
        RuneType.Element => "元素",
        RuneType.Arcane => "诡秘",
        _ => "未知"
    };

    public static string OriginLabel(RuneOrigin origin) => origin switch
    {
        RuneOrigin.Creation => "创世",
        RuneOrigin.Nature => "自然",
        RuneOrigin.Earth => "大地",
        RuneOrigin.Chaos => "混沌",
        RuneOrigin.Underworld => "冥界",
        RuneOrigin.Void => "虚空",
        RuneOrigin.StarSea => "星海",
        _ => "未知"
    };
}

// 符文没有随机属性。实例只保留物品 ID，基础加成与提示文字共用同一份定义。
public sealed class RuneDefinition
{
    public readonly string id;
    public readonly string displayName;
    public readonly RuneType runeType;
    public readonly RuneOrigin origin;
    public readonly int magic;
    public int value => magic * 40;
    public int rank => magic; // 原始魔力决定符文位阶，工具折扣不改变位阶。
    private readonly EquipmentCombatStats bonuses;
    internal EquipmentCombatStats Bonuses => bonuses;
    public string BonusText { get; }
    internal EquipmentCombatStats HeroBonuses { get; }
    internal string HeroBonusText { get; }
    public string TypeThresholds { get; }
    public string OriginThresholds { get; }

    internal RuneDefinition(string id, string name, RuneType type, RuneOrigin origin,
        int magic, EquipmentCombatStats bonuses, EquipmentCombatStats heroBonuses)
    {
        this.id = id;
        displayName = name;
        runeType = type;
        this.origin = origin;
        this.magic = magic;
        this.bonuses = bonuses;
        BonusText = bonuses.Format();
        HeroBonuses = heroBonuses ?? bonuses;
        HeroBonusText = HeroBonuses.Format();
        TypeThresholds = RuneResonanceRules.Thresholds(type);
        OriginThresholds = RuneResonanceRules.Thresholds(origin);
    }

    public void ApplyTo(EquipmentCombatStats stats) => stats.Add(bonuses);

    public void AppendTooltipLines(List<string> lines)
    {
        lines.Add($"类型：{RuneRules.TypeLabel(runeType)}    共鸣 {TypeThresholds}");
        lines.Add($"起源：{RuneRules.OriginLabel(origin)}    共鸣 {OriginThresholds}");
        lines.Add($"魔力消耗：{magic}");
        lines.Add($"加成：{BonusText}");
        if (HeroBonusText != BonusText) lines.Add($"英雄穿戴：{HeroBonusText}");
    }

    public GameItem CreateInstance() => new(new ItemDefinition
    {
        id = id,
        displayName = displayName,
        type = ItemType.Rune,
        rank = rank,
        quality = ItemQuality.Normal,
        value = value,
        isConsumable = false,
        canStack = false
    });
}

public static class RuneRegistry
{
    private static readonly List<RuneDefinition> definitions = new();
    private static readonly Dictionary<string, RuneDefinition> byId = new();
    public static IReadOnlyList<RuneDefinition> Definitions => definitions;
    public static RuneDefinition Find(string id) =>
        id != null && byId.TryGetValue(id, out var definition) ? definition : null;

    static RuneRegistry()
    {
        // 保留旧版 28 个物品 ID。对应的新符文魔力不高于旧值，旧装备读档后仍能容纳。
        // 第二组数值为英雄穿戴时的完整加成。普通军备沿用第一组，避免改变已配发的汇总。
        Add("rune_battle_attack", "渡鸦", RuneType.Battle, RuneOrigin.Creation, 1,
            new() { attackPower = 1 }, new() { attackPower = 2 });
        Add("rune_battle_fang", "龙牙", RuneType.Battle, RuneOrigin.Earth, 1,
            new() { meleeCounterEfficiency = 3 }, new() { meleeCounterEfficiency = 5 });
        Add("rune_battle_eff", "双狼", RuneType.Battle, RuneOrigin.Creation, 2,
            new() { attackEfficiency = 4 }, new() { attackEfficiency = 5 });
        Add("rune_battle_break", "神驹", RuneType.Battle, RuneOrigin.Creation, 2,
            new() { morale = 3, attackEfficiency = 2, breakthroughEfficiency = 10 }, new() { morale = 4, attackEfficiency = 3, breakthroughEfficiency = 12 });
        Add("rune_battle_lionheart", "狮心", RuneType.Battle, RuneOrigin.Earth, 2,
            new() { attackPower = 1, morale = 3 }, new() { attackPower = 2, morale = 3 });
        Add("rune_battle_counter", "女武神", RuneType.Battle, RuneOrigin.Creation, 3,
            new() { attackPower = 2, meleeCounterEfficiency = 3 });
        Add("rune_battle_thor", "雷神", RuneType.Battle, RuneOrigin.Creation, 4,
            new() { attackPower = 3, attackEfficiency = 2 });
        Add("rune_battle_death_knight", "死骑", RuneType.Battle, RuneOrigin.Underworld, 4,
            new() { attackPower = 2, meleeCounterEfficiency = 6 });

        Add("rune_destruction_counter", "龙息", RuneType.Destruction, RuneOrigin.Chaos, 2,
            new() { criticalDamage = 6 }, new() { criticalDamage = 8 });
        Add("rune_destruction_break", "赤翼", RuneType.Destruction, RuneOrigin.Chaos, 3,
            new() { attackPower = 1, criticalChance = 2, breakthroughEfficiency = 14 });
        Add("rune_destruction_hound", "冥犬", RuneType.Destruction, RuneOrigin.Underworld, 3,
            new() { attackPower = 2, criticalDamage = 3 });
        Add("rune_destruction_eff", "吞星", RuneType.Destruction, RuneOrigin.Void, 3,
            new() { criticalChance = 1, criticalDamage = 6 });
        Add("rune_destruction_doom", "劫火", RuneType.Destruction, RuneOrigin.Chaos, 4,
            new() { criticalChance = 2, criticalDamage = 6 });
        Add("rune_destruction_attack", "烈阳", RuneType.Destruction, RuneOrigin.Chaos, 4,
            new() { attackPower = 2, criticalDamage = 6 });

        Add("rune_guardian_guard", "荆冠", RuneType.Guardian, RuneOrigin.Nature, 1,
            new() { physicalDefense = 1, guardEfficiency = 6 }, new() { physicalDefense = 1, guardEfficiency = 10, shield = 3 });
        Add("rune_guardian_bridge", "虹桥", RuneType.Guardian, RuneOrigin.Creation, 2,
            new() { physicalDefense = 1, magicDefense = 1, guardEfficiency = 12 }, new() { physicalDefense = 1, magicDefense = 1, guardEfficiency = 16 });
        Add("rune_guardian_pdef", "逆鳞", RuneType.Guardian, RuneOrigin.Earth, 2,
            new() { physicalDefense = 2 }, new() { physicalDefense = 3 });
        Add("rune_guardian_shield", "日盾", RuneType.Guardian, RuneOrigin.Earth, 2,
            new() { shield = 8 }, new() { shield = 11 });
        Add("rune_guardian_mdef", "天幕", RuneType.Guardian, RuneOrigin.StarSea, 2,
            new() { magicDefense = 2 }, new() { magicDefense = 3 });
        Add("rune_guardian_treant", "树灵", RuneType.Guardian, RuneOrigin.Earth, 3,
            new() { physicalDefense = 2, health = 6 });
        Add("rune_guardian_laurel", "月桂", RuneType.Guardian, RuneOrigin.StarSea, 3,
            new() { magicDefense = 2, shield = 4 });

        Add("rune_life_deer", "白鹿", RuneType.Life, RuneOrigin.Nature, 1,
            new() { health = 6 }, new() { health = 10 });
        Add("rune_life_shield", "金羽", RuneType.Life, RuneOrigin.StarSea, 1,
            new() { shield = 4 }, new() { shield = 7 });
        Add("rune_life_morale", "玉兔", RuneType.Life, RuneOrigin.StarSea, 1,
            new() { morale = 3 }, new() { morale = 5 });
        Add("rune_life_injury", "甘露", RuneType.Life, RuneOrigin.Nature, 2,
            new() { health = 6, maxRecoveryRate = 1 }, new() { health = 10, maxRecoveryRate = 1 });
        Add("rune_life_apple", "金苹果", RuneType.Life, RuneOrigin.Creation, 3,
            new() { health = 12, morale = 3 });
        Add("rune_life_health", "神树", RuneType.Life, RuneOrigin.Nature, 4,
            new() { health = 12, maxRecoveryRate = 2 });

        Add("rune_curse_enemy_morale", "鬼火", RuneType.Curse, RuneOrigin.Underworld, 1,
            new() { criticalDamage = 3 }, new() { criticalDamage = 5 });
        Add("rune_curse_bell", "丧钟", RuneType.Curse, RuneOrigin.Underworld, 2,
            new() { magicPower = 1, criticalDamage = 3 }, new() { magicPower = 2, criticalDamage = 3 });
        Add("rune_curse_ranged", "梦魇", RuneType.Curse, RuneOrigin.Void, 2,
            new() { magicPower = 1, criticalChance = 1 }, new() { magicPower = 2, criticalChance = 1 });
        Add("rune_curse_death", "死印", RuneType.Curse, RuneOrigin.Underworld, 3,
            new() { magicPower = 2, criticalDamage = 3 });
        Add("rune_curse_moon", "血月", RuneType.Curse, RuneOrigin.Void, 4,
            new() { magicPower = 1, criticalDamage = 9 });
        Add("rune_curse_magic", "永夜", RuneType.Curse, RuneOrigin.Void, 4,
            new() { magicPower = 2, criticalChance = 2 });

        Add("rune_element_morale", "流星", RuneType.Element, RuneOrigin.StarSea, 1,
            new() { magicPower = 1 }, new() { magicPower = 2 });
        Add("rune_element_magic", "霜龙", RuneType.Element, RuneOrigin.Void, 3,
            new() { magicPower = 1, magicDefense = 2 });
        Add("rune_element_storm", "岚神", RuneType.Element, RuneOrigin.Nature, 3,
            new() { magicPower = 1, attackEfficiency = 4 });
        Add("rune_element_mpower", "金乌", RuneType.Element, RuneOrigin.Chaos, 3,
            new() { magicPower = 3 });
        Add("rune_element_shield", "寒露", RuneType.Element, RuneOrigin.Nature, 3,
            new() { magicPower = 1, shield = 8 });
        Add("rune_element_orb", "龙珠", RuneType.Element, RuneOrigin.Earth, 4,
            new() { magicPower = 2, shield = 8 });
        Add("rune_element_river", "天河", RuneType.Element, RuneOrigin.StarSea, 4,
            new() { magicPower = 3, magicDamageReduction = 1 });

        Add("rune_arcane_guard", "摆渡人", RuneType.Arcane, RuneOrigin.Underworld, 1,
            new() { magicDefense = 1 }, new() { magicDefense = 2 });
        Add("rune_arcane_faceless", "无面", RuneType.Arcane, RuneOrigin.Void, 1,
            new() { rangedCounterEfficiency = 3 }, new() { rangedCounterEfficiency = 5 });
        Add("rune_arcane_injury", "月镜", RuneType.Arcane, RuneOrigin.StarSea, 2,
            new() { rangedDamageReduction = 1, shield = 4 }, new() { rangedDamageReduction = 1, shield = 7 });
        Add("rune_arcane_break", "织命", RuneType.Arcane, RuneOrigin.StarSea, 3,
            new() { attackEfficiency = 2, rangedDamageReduction = 2 });
        Add("rune_arcane_eff", "诡神", RuneType.Arcane, RuneOrigin.Chaos, 4,
            new() { attackEfficiency = 4, criticalChance = 2 });
    }

    private static void Add(string id, string name, RuneType type, RuneOrigin origin,
        int magic, EquipmentCombatStats bonuses, EquipmentCombatStats heroBonuses = null)
    {
        var definition = new RuneDefinition(id, name, type, origin, magic, bonuses, heroBonuses);
        byId.Add(id, definition);
        definitions.Add(definition);
    }
}

public sealed class RuneResonanceLevel
{
    public string GroupLabel { get; }
    public int requiredCount { get; }
    public string Condition { get; }
    public string EffectText { get; }
    public string DisplayText => $"{Condition}  {EffectText}";
    private readonly EquipmentCombatStats bonuses;
    internal EquipmentCombatStats Bonuses => bonuses;

    internal bool Special { get; }
    internal bool Origin { get; set; }
    internal int IconIndex { get; set; }
    internal RuneResonanceLevel(string group, int count, EquipmentCombatStats stats, bool special = false)
    {
        GroupLabel = group;
        Special = special;
        requiredCount = count;
        Condition = special ? group : $"{group}（{count}）";
        bonuses = stats;
        EffectText = stats.Format();
    }

    public void ApplyTo(EquipmentCombatStats stats) => stats.Add(bonuses);
}

public static class RuneResonanceRules
{
    private static readonly List<RuneResonanceLevel> levels = new();
    public static IReadOnlyList<RuneResonanceLevel> Levels => levels;
    private static readonly Dictionary<RuneType, RuneResonanceLevel[]> typeGroups = new();
    private static readonly Dictionary<RuneOrigin, RuneResonanceLevel[]> originGroups = new();
    private static readonly RuneResonanceLevel creationSet, chaosSet, allOrigins;
    private static readonly RuneResonanceLevel offensePair, defensePair, allTypes;

    static RuneResonanceRules()
    {
        AddType(RuneType.Battle,
            (2, new() { attackPower = 2 }),
            (4, new() { attackPower = 4, attackEfficiency = 4 }),
            (6, new() { attackPower = 7, attackEfficiency = 8, meleeCounterEfficiency = 6 }));
        AddType(RuneType.Destruction,
            (2, new() { criticalChance = 2 }),
            (4, new() { criticalChance = 4, criticalDamage = 9 }),
            (5, new() { criticalChance = 6, criticalDamage = 15 }));
        AddType(RuneType.Guardian,
            (2, new() { physicalDefense = 1, magicDefense = 1 }),
            (3, new() { physicalDefense = 2, magicDefense = 2, shield = 4 }),
            (4, new() { physicalDefense = 3, magicDefense = 3, shield = 8 }));
        AddType(RuneType.Life,
            (2, new() { health = 12 }),
            (4, new() { health = 30, maxRecoveryRate = 2 }));
        AddType(RuneType.Curse,
            (3, new() { magicPower = 2, criticalDamage = 6 }),
            (6, new() { magicPower = 7, criticalChance = 3, criticalDamage = 18 }));
        AddType(RuneType.Element,
            (2, new() { magicPower = 2 }),
            (4, new() { magicPower = 4, shield = 8 }),
            (6, new() { magicPower = 7, shield = 16, magicDamageReduction = 2 }));
        AddType(RuneType.Arcane,
            (3, new() { attackEfficiency = 4, rangedDamageReduction = 2, rangedCounterEfficiency = 3 }));

        AddOrigin(RuneOrigin.Creation,
            (4, new() { attackPower = 3, health = 12, morale = 6 }),
            (6, new() { attackPower = 5, health = 24, morale = 9, magicDefense = 2 }));
        AddOrigin(RuneOrigin.Nature,
            (2, new() { health = 6, shield = 4 }),
            (3, new() { health = 12, shield = 8 }),
            (5, new() { health = 24, shield = 12, maxRecoveryRate = 3 }));
        AddOrigin(RuneOrigin.Earth,
            (2, new() { physicalDefense = 2 }),
            (4, new() { physicalDefense = 4, physicalDamageReduction = 2, shield = 4 }));
        AddOrigin(RuneOrigin.Chaos,
            (3, new() { criticalDamage = 9, criticalChance = 1 }),
            (6, new() { criticalDamage = 18, criticalChance = 4, attackEfficiency = 6 }));
        AddOrigin(RuneOrigin.Underworld,
            (2, new() { criticalChance = 1, health = 6 }),
            (3, new() { criticalChance = 2, health = 12 }),
            (4, new() { criticalChance = 3, health = 18, maxRecoveryRate = 1 }));
        AddOrigin(RuneOrigin.Void,
            (4, new() { magicDamageReduction = 4, rangedDamageReduction = 2, magicDefense = 3 }));
        AddOrigin(RuneOrigin.StarSea,
            (2, new() { shield = 8 }),
            (4, new() { shield = 16, magicPower = 2, morale = 3 }),
            (5, new() { shield = 24, magicPower = 3, morale = 6 }));

        creationSet = AddSpecial(0, "创世＋自然＋大地＋星海", 4,
            new() { health = 12, physicalDefense = 1, magicDefense = 1 });
        chaosSet = AddSpecial(1, "混沌＋冥界＋虚空＋星海", 4,
            new() { criticalDamage = 6, attackEfficiency = 4 });
        allOrigins = AddSpecial(2, "七起源各1种", 7,
            new() { health = 18, physicalDefense = 2, magicDefense = 2, criticalDamage = 9, attackEfficiency = 6 });
        offensePair = AddSpecial(3, "战斗×2＋毁灭×2", 4,
            new() { attackPower = 2, criticalChance = 2 });
        defensePair = AddSpecial(4, "守护×2＋生命×2", 4,
            new() { shield = 8, physicalDamageReduction = 1, magicDamageReduction = 1 });
        allTypes = AddSpecial(5, "七类型各1种", 7,
            new() { attackPower = 3, magicPower = 3, criticalChance = 2, morale = 6, maxRecoveryRate = 2 });
    }

    private static void AddType(RuneType type, params (int count, EquipmentCombatStats stats)[] tiers) =>
        typeGroups.Add(type, BuildGroup(RuneRules.TypeLabel(type), tiers, (int)type));

    private static void AddOrigin(RuneOrigin origin, params (int count, EquipmentCombatStats stats)[] tiers)
    {
        var group=BuildGroup(RuneRules.OriginLabel(origin),tiers,ManaShard.OriginAffinity(origin));
        foreach(var level in group) level.Origin=true;
        originGroups.Add(origin,group);
    }

    public static string Thresholds(RuneType type) => Thresholds(typeGroups[type]);
    public static string Thresholds(RuneOrigin origin) => Thresholds(originGroups[origin]);
    private static string Thresholds(RuneResonanceLevel[] group) =>
        string.Join("/", Array.ConvertAll(group, level => level.requiredCount));

    private static RuneResonanceLevel[] BuildGroup(string label, (int count, EquipmentCombatStats stats)[] tiers,int icon)
    {
        var group = new RuneResonanceLevel[tiers.Length];
        for (int i = 0; i < tiers.Length; i++)
            group[i] = new RuneResonanceLevel(label, tiers[i].count, tiers[i].stats){IconIndex=icon};
        levels.AddRange(group);
        return group;
    }

    private static RuneResonanceLevel AddSpecial(int icon,string label, int count, EquipmentCombatStats bonuses)
    {
        var level = new RuneResonanceLevel(label, count, bonuses, true){IconIndex=ManaShard.Affinities+icon};
        levels.Add(level);
        return level;
    }

    private static void AddHighest(List<RuneResonanceLevel> active, RuneResonanceLevel[] group, int count)
    {
        RuneResonanceLevel best = null;
        foreach (var tier in group)
            if (tier.requiredCount <= count && (best == null || tier.requiredCount > best.requiredCount))
                best = tier;
        if (best != null) active.Add(best);
    }

    // 仅在本件装备内去重。同一枚符文同时计入类型、起源和特殊组合。
    public static List<RuneResonanceLevel> Evaluate(IReadOnlyList<GameItem> socketedRunes,
        IReadOnlyList<GameItem> pending = null)
    {
        var result = new List<RuneResonanceLevel>();
        if ((socketedRunes?.Count ?? 0) + (pending?.Count ?? 0) < 2) return result;
        var seen = new HashSet<string>();
        var types = new Dictionary<RuneType, int>();
        var origins = new Dictionary<RuneOrigin, int>();
        void CountRunes(IReadOnlyList<GameItem> items)
        {
            if (items == null) return;
            foreach (GameItem item in items)
            {
                RuneDefinition rune = item?.runeAttributes;
                if (rune == null || !seen.Add(rune.id)) continue;
                types[rune.runeType] = types.GetValueOrDefault(rune.runeType) + 1;
                origins[rune.origin] = origins.GetValueOrDefault(rune.origin) + 1;
            }
        }
        CountRunes(socketedRunes);
        CountRunes(pending);

        foreach (var pair in typeGroups)
            AddHighest(result, pair.Value, types.GetValueOrDefault(pair.Key));
        foreach (var pair in originGroups)
            AddHighest(result, pair.Value, origins.GetValueOrDefault(pair.Key));

        // 两条四起源路线共享星海，同时满足时必定已集齐七起源。
        if (origins.Count == originGroups.Count)
            result.Add(allOrigins);
        else if (origins.ContainsKey(RuneOrigin.StarSea))
        {
            if (origins.ContainsKey(RuneOrigin.Creation) && origins.ContainsKey(RuneOrigin.Nature) &&
                origins.ContainsKey(RuneOrigin.Earth)) result.Add(creationSet);
            if (origins.ContainsKey(RuneOrigin.Chaos) && origins.ContainsKey(RuneOrigin.Underworld) &&
                origins.ContainsKey(RuneOrigin.Void)) result.Add(chaosSet);
        }

        if (types.Count == typeGroups.Count) result.Add(allTypes);
        if (types.GetValueOrDefault(RuneType.Battle) >= 2 && types.GetValueOrDefault(RuneType.Destruction) >= 2)
            result.Add(offensePair);
        if (types.GetValueOrDefault(RuneType.Guardian) >= 2 && types.GetValueOrDefault(RuneType.Life) >= 2)
            result.Add(defensePair);
        return result;
    }

    // 与共鸣计算一致，同名符文只计一次。数量相同优先组合共鸣，再按图集顺序稳定选择。
    internal static RuneResonanceLevel Dominant(IReadOnlyList<GameItem> runes)
    {
        RuneResonanceLevel best=null;
        int high=0;
        var unique=new HashSet<RuneDefinition>();
        foreach(var part in runes)
            if(part?.runeAttributes is RuneDefinition r) unique.Add(r);
        foreach(var level in Evaluate(runes))
        {
            int n=level.Special ? level.requiredCount : 0;
            if(!level.Special)
                foreach(var rune in unique)
                    if((level.Origin ? ManaShard.OriginAffinity(rune.origin) : (int)rune.runeType)==level.IconIndex) n++;
            if(best==null || n>high || n==high && (level.Special!=best.Special ? level.Special : level.IconIndex<best.IconIndex))
            {
                best=level;
                high=n;
            }
        }
        return best;
    }

    public static EquipmentCombatStats SumBonuses(IReadOnlyList<RuneResonanceLevel> active)
    {
        var stats = new EquipmentCombatStats();
        if (active != null)
            foreach (var level in active) level?.ApplyTo(stats);
        return stats;
    }
}

/// <summary>符文镶嵌规则：占据 1 个符文槽并消耗等量的已使用魔力。</summary>
public static class RuneSocketSystem
{
    public static bool CanSocketRune(EquipmentItem equipment, GameItem rune, out string message)
    {
        message = string.Empty;
        if (equipment == null || rune == null || rune.runeAttributes == null)
        {
            message = "请选择装备和符文。";
            return false;
        }
        if (equipment.runeSlotUsed >= equipment.runeSlotCount)
        {
            message = $"符文槽不足：{equipment.runeSlotUsed}/{equipment.runeSlotCount}。";
            return false;
        }
        int cost = MagicAfter(equipment,new[]{rune},equipment.runeTools)-equipment.magicValue;
        if (equipment.magicValue + cost > equipment.magicCapacity)
        {
            message = $"可用魔力不足：需要{cost}点，剩余" +
                $"{Mathf.Max(0, equipment.magicCapacity - equipment.magicValue)}点。";
            return false;
        }
        return true;
    }

    public static bool TrySocketRune(EquipmentItem equipment, InventoryItem runeItem,
        InventorySystem inventory, out string message)
    {
        if (runeItem?.item == null || runeItem.item.type != ItemType.Rune || inventory == null)
        {
            message = "请选择装备和符文。";
            return false;
        }
        if (!CanSocketRune(equipment, runeItem.item, out message)) return false;
        if (!inventory.TryRemoveItemQuantity(runeItem, 1))
        {
            message = "符文已经不在背包中。";
            return false;
        }

        if (!TrySocketRuneDirect(equipment, runeItem.item, out message)) return false;
        message = $"已将{runeItem.item.displayName}镶嵌到{equipment.DecoratedName}。";
        return true;
    }

    /// <summary>批量校验：符文非空、符文槽够用、可使用魔力够用。</summary>
    public static bool CanSocketRunes(EquipmentItem equipment, IReadOnlyList<GameItem> runes,
        out string message) => CanSocketRunes(equipment,runes,out message,equipment?.runeTools);

    internal static int MagicAfter(EquipmentItem gear,IReadOnlyList<GameItem> pending,MagicPlan plan)
    {
        int total=0, discounts=plan?.Has(ForgeId.虚空容器)==true?2:0;
        void Count(IReadOnlyList<GameItem> items)
        {
            if(items==null) return;
            for(int i=0;i<items.Count;i++)
            {
                int magic=Math.Max(1,items[i]?.runeAttributes?.magic??1);
                if(magic==4 && discounts>0){discounts--;magic--;}
                total+=magic;
            }
        }
        Count(gear?.socketedRunes);
        Count(pending);
        return total;
    }

    internal static bool CanSocketRunes(EquipmentItem equipment, IReadOnlyList<GameItem> runes,
        out string message,MagicPlan plan)
    {
        message = string.Empty;
        if (equipment == null)
        {
            message = "没有选择装备。";
            return false;
        }
        int count = 0;

        if (runes != null)
        {
            foreach (GameItem rune in runes)
            {
                if (rune?.runeAttributes == null)
                {
                    message = "所选物品中有无效符文。";
                    return false;
                }
                count++;
            }
        }
        if (count == 0)
        {
            message = "请至少选择1枚符文。";
            return false;
        }
        if (equipment.runeSlotCount - equipment.runeSlotUsed < count)
        {
            message = $"符文槽不足：需要{count}个，剩余" +
                $"{Mathf.Max(0, equipment.runeSlotCount - equipment.runeSlotUsed)}个。";
            return false;
        }
        int totalMagic=MagicAfter(equipment,runes,plan);
        if (equipment.magicCapacity < totalMagic)
        {
            message = $"可用魔力不足：整件需要{totalMagic}点，上限{equipment.magicCapacity}点。";
            return false;
        }
        return true;
    }

    /// <summary>批量把符文镶嵌到装备（不经背包），供附魔结算与测试数据复用。</summary>
    public static bool TrySocketRunesDirect(EquipmentItem equipment, IReadOnlyList<GameItem> runes,
        out string message)
    {
        return TrySocketRunesDirect(equipment,runes,out message,equipment?.runeTools);
    }

    internal static bool TrySocketRunesDirect(EquipmentItem equipment,IReadOnlyList<GameItem> runes,
        out string message,MagicPlan plan)
    {
        if (!CanSocketRunes(equipment, runes, out message,plan)) return false;
        equipment.runeTools=plan;
        foreach (GameItem rune in runes) AddRune(equipment, rune);
        return true;
    }

    /// <summary>直接把一枚符文镶嵌到装备（不经过背包），供测试数据与脚本初始化复用。</summary>
    public static bool TrySocketRuneDirect(EquipmentItem equipment, GameItem rune, out string message)
    {
        if (!CanSocketRune(equipment, rune, out message)) return false;
        AddRune(equipment, rune);
        return true;
    }

    private static void AddRune(EquipmentItem equipment, GameItem rune)
    {
        equipment.socketedRunes ??= new List<GameItem>();
        equipment.socketedRunes.Add(rune.Copy());
        equipment.runeSlotUsed = equipment.socketedRunes.Count;
        equipment.magicValue = equipment.RuneMagicCost;
    }

    public static bool TryUnsocketRune(EquipmentItem equipment, GameItem rune, out string message)
    {
        message = string.Empty;
        if (equipment?.socketedRunes == null || rune == null)
        {
            message = "没有可拆除的符文。";
            return false;
        }
        int index = equipment.socketedRunes.IndexOf(rune);
        if (index < 0)
        {
            message = "该符文不在此装备上。";
            return false;
        }

        equipment.socketedRunes.RemoveAt(index);
        equipment.RefreshRuneSlots();
        if(equipment.runeSlotUsed==0) equipment.runeTools=null;
        equipment.magicValue = equipment.RuneMagicCost;
        message = $"已从{equipment.DecoratedName}拆除{rune.displayName}。";
        return true;
    }
}
