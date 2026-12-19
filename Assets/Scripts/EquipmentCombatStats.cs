using System;
using System.Collections.Generic;
using UnityEngine;

public enum EquipmentCombatStatType
{
    Health,
    Morale,
    AttackPower,
    MagicPower,
    PhysicalDefense,
    MagicDefense,
    Shield,
    Speed,
    AttackEfficiency,
    MeleeCounterEfficiency,
    RangedCounterEfficiency,
    BreakthroughEfficiency,
    GuardEfficiency,
    MaxRecoveryRate,
    PhysicalDamageReduction,
    MagicDamageReduction,
    MeleeDamageReduction,
    RangedDamageReduction,
    EnemyMorale,
    CriticalChance,
    CriticalDamage,
    ShieldPercent
}

[Serializable]
public sealed class EquipmentCombatStatRoll
{
    public EquipmentCombatStatType type;
    public int value;

    public EquipmentCombatStatRoll(EquipmentCombatStatType statType, int statValue)
    {
        type = statType;
        value = Mathf.Max(0, statValue);
    }

    public EquipmentCombatStatRoll Copy()
    {
        return new EquipmentCombatStatRoll(type, value);
    }
}

[Serializable]
public sealed class EquipmentCombatStats
{
    public int health;
    public int morale;
    public int attackPower;
    public int magicPower;
    public int physicalDefense;
    public int magicDefense;
    public int shield;
    [System.Runtime.Serialization.OptionalField] public int shieldPercent;
    public int speed;
    public int attackEfficiency;
    public int meleeCounterEfficiency;
    public int rangedCounterEfficiency;
    public int breakthroughEfficiency;
    public int guardEfficiency;
    // 保留已配发装备的旧存档字段名。存储值为最大回复率加成（百分点）。
    [SerializeField] private int injuryRate;
    public int maxRecoveryRate { get => injuryRate; set => injuryRate = value; }
    public int physicalDamageReduction;
    public int magicDamageReduction;
    public int meleeDamageReduction;
    public int rangedDamageReduction;
    [System.Runtime.Serialization.OptionalField] public int criticalChance;
    [System.Runtime.Serialization.OptionalField] public int criticalDamage;
    // 装饰共鸣仍可提供敌方士气压制。
    public int enemyMorale;

    public bool IsEmpty =>
        health == 0 && morale == 0 && attackPower == 0 && magicPower == 0 &&
        physicalDefense == 0 && magicDefense == 0 && shield == 0 && shieldPercent == 0 && speed == 0 &&
        attackEfficiency == 0 && meleeCounterEfficiency == 0 &&
        rangedCounterEfficiency == 0 && breakthroughEfficiency == 0 &&
        guardEfficiency == 0 && maxRecoveryRate == 0 && physicalDamageReduction == 0 &&
        magicDamageReduction == 0 && meleeDamageReduction == 0 &&
        rangedDamageReduction == 0 && enemyMorale == 0 &&
        criticalChance == 0 && criticalDamage == 0;

    public EquipmentCombatStats Copy()
    {
        return (EquipmentCombatStats)MemberwiseClone();
    }

    public void Add(EquipmentCombatStats other, int multiplier = 1)
    {
        if (other == null || multiplier == 0) return;
        health += other.health * multiplier;
        morale += other.morale * multiplier;
        attackPower += other.attackPower * multiplier;
        magicPower += other.magicPower * multiplier;
        physicalDefense += other.physicalDefense * multiplier;
        magicDefense += other.magicDefense * multiplier;
        shield += other.shield * multiplier;
        shieldPercent += other.shieldPercent * multiplier;
        speed += other.speed * multiplier;
        attackEfficiency += other.attackEfficiency * multiplier;
        meleeCounterEfficiency += other.meleeCounterEfficiency * multiplier;
        rangedCounterEfficiency += other.rangedCounterEfficiency * multiplier;
        breakthroughEfficiency += other.breakthroughEfficiency * multiplier;
        guardEfficiency += other.guardEfficiency * multiplier;
        maxRecoveryRate += other.maxRecoveryRate * multiplier;
        physicalDamageReduction += other.physicalDamageReduction * multiplier;
        magicDamageReduction += other.magicDamageReduction * multiplier;
        meleeDamageReduction += other.meleeDamageReduction * multiplier;
        rangedDamageReduction += other.rangedDamageReduction * multiplier;
        enemyMorale += other.enemyMorale * multiplier;
        criticalChance += other.criticalChance * multiplier;
        criticalDamage += other.criticalDamage * multiplier;
    }

    public void Add(EquipmentCombatStatType type, int value)
    {
        switch (type)
        {
            case EquipmentCombatStatType.Health: health += value; break;
            case EquipmentCombatStatType.Morale: morale += value; break;
            case EquipmentCombatStatType.AttackPower: attackPower += value; break;
            case EquipmentCombatStatType.MagicPower: magicPower += value; break;
            case EquipmentCombatStatType.PhysicalDefense: physicalDefense += value; break;
            case EquipmentCombatStatType.MagicDefense: magicDefense += value; break;
            case EquipmentCombatStatType.Shield: shield += value; break;
            case EquipmentCombatStatType.ShieldPercent: shieldPercent += value; break;
            case EquipmentCombatStatType.Speed: speed += value; break;
            case EquipmentCombatStatType.AttackEfficiency: attackEfficiency += value; break;
            case EquipmentCombatStatType.MeleeCounterEfficiency: meleeCounterEfficiency += value; break;
            case EquipmentCombatStatType.RangedCounterEfficiency: rangedCounterEfficiency += value; break;
            case EquipmentCombatStatType.BreakthroughEfficiency: breakthroughEfficiency += value; break;
            case EquipmentCombatStatType.GuardEfficiency: guardEfficiency += value; break;
            case EquipmentCombatStatType.MaxRecoveryRate: maxRecoveryRate += value; break;
            case EquipmentCombatStatType.PhysicalDamageReduction: physicalDamageReduction += value; break;
            case EquipmentCombatStatType.MagicDamageReduction: magicDamageReduction += value; break;
            case EquipmentCombatStatType.MeleeDamageReduction: meleeDamageReduction += value; break;
            case EquipmentCombatStatType.RangedDamageReduction: rangedDamageReduction += value; break;
            case EquipmentCombatStatType.EnemyMorale: enemyMorale += value; break;
            case EquipmentCombatStatType.CriticalChance: criticalChance += value; break;
            case EquipmentCombatStatType.CriticalDamage: criticalDamage += value; break;
        }
    }

    public EquipmentCombatStats Scaled(float multiplier)
    {
        return new EquipmentCombatStats
        {
            health = ScaleValue(health, multiplier),
            morale = ScaleValue(morale, multiplier),
            attackPower = ScaleValue(attackPower, multiplier),
            magicPower = ScaleValue(magicPower, multiplier),
            physicalDefense = ScaleValue(physicalDefense, multiplier),
            magicDefense = ScaleValue(magicDefense, multiplier),
            shield = ScaleValue(shield, multiplier),
            shieldPercent = ScaleValue(shieldPercent, multiplier),
            speed = ScaleValue(speed, multiplier),
            attackEfficiency = ScaleValue(attackEfficiency, multiplier),
            meleeCounterEfficiency = ScaleValue(meleeCounterEfficiency, multiplier),
            rangedCounterEfficiency = ScaleValue(rangedCounterEfficiency, multiplier),
            breakthroughEfficiency = ScaleValue(breakthroughEfficiency, multiplier),
            guardEfficiency = ScaleValue(guardEfficiency, multiplier),
            maxRecoveryRate = ScaleValue(maxRecoveryRate, multiplier),
            physicalDamageReduction = ScaleValue(physicalDamageReduction, multiplier),
            magicDamageReduction = ScaleValue(magicDamageReduction, multiplier),
            meleeDamageReduction = ScaleValue(meleeDamageReduction, multiplier),
            rangedDamageReduction = ScaleValue(rangedDamageReduction, multiplier),
            enemyMorale = ScaleValue(enemyMorale, multiplier),
            criticalChance = ScaleValue(criticalChance, multiplier),
            criticalDamage = ScaleValue(criticalDamage, multiplier)
        };
    }

    public EquipmentCombatStats DividedBy(int divisor)
    {
        return divisor <= 0 ? new EquipmentCombatStats() : Scaled(1f / divisor);
    }

    public List<string> FormatParts()
    {
        var parts = new List<string>();
        AddPart(parts, "生命力", health);
        AddPart(parts, "士气", morale);
        AddPart(parts, "攻击力", attackPower);
        AddPart(parts, "魔攻力", magicPower);
        AddPart(parts, "物防", physicalDefense);
        AddPart(parts, "魔防", magicDefense);
        AddPart(parts, "护盾", shield);
        AddPart(parts, "初始护盾按生命上限", shieldPercent, "%");
        AddPart(parts, "速度", speed);
        AddPart(parts, "攻击效率", attackEfficiency, "%");
        AddPart(parts, "近战反击效率", meleeCounterEfficiency, "%");
        AddPart(parts, "远程反击效率", rangedCounterEfficiency, "%");
        AddPart(parts, "突破效率", breakthroughEfficiency, "%");
        AddPart(parts, "守护效率", guardEfficiency, "%");
        AddPart(parts, "最大回复率", maxRecoveryRate, "%");
        AddPart(parts, "物理减伤", physicalDamageReduction, "%");
        AddPart(parts, "魔法减伤", magicDamageReduction, "%");
        AddPart(parts, "近战减伤", meleeDamageReduction, "%");
        AddPart(parts, "远程减伤", rangedDamageReduction, "%");
        AddPart(parts, "暴击率", criticalChance, "%");
        AddPart(parts, "暴击伤害", criticalDamage, "%");
        AddPart(parts, "敌方士气", enemyMorale);
        return parts;
    }

    public string Format()
    {
        List<string> parts = FormatParts();
        return parts.Count == 0 ? "无" : string.Join("，", parts);
    }

    private static int ScaleValue(int value, float multiplier)
    {
        if (value == 0 || multiplier <= 0f) return 0;
        return Mathf.FloorToInt(value * multiplier + 0.5f);
    }

    private static void AddPart(List<string> parts, string label, int value, string suffix = "")
    {
        if (value == 0) return;
        parts.Add($"{label}{value:+0;-0}{suffix}");
    }
}

public static class EquipmentCombatStatsCatalog
{
    private const string ResourcePath = "Data/equipment_combat_stats";
    private static readonly Dictionary<string, EquipmentCombatStats> statsByEquipment = new();
    private static bool loaded;

    public static EquipmentCombatStats Find(string category, string displayName, int rank)
    {
        EnsureLoaded();
        string key = Key(category, displayName, rank);
        return statsByEquipment.TryGetValue(key, out EquipmentCombatStats stats)
            ? stats.Copy()
            : new EquipmentCombatStats();
    }

    private static void EnsureLoaded()
    {
        if (loaded) return;
        loaded = true;
        TextAsset data = Resources.Load<TextAsset>(ResourcePath);
        if (data == null)
        {
            Debug.LogWarning($"找不到装备战斗属性数据：Resources/{ResourcePath}。");
            return;
        }

        string[] lines = data.text.Split('\n');
        for (int lineIndex = 1; lineIndex < lines.Length; lineIndex++)
        {
            string line = lines[lineIndex].TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(line)) continue;
            string[] columns = line.Split('\t');
            if (columns.Length < 21 || !int.TryParse(columns[2], out int rank)) continue;
            var stats = new EquipmentCombatStats
            {
                health = Parse(columns[3]),
                morale = Parse(columns[4]),
                attackPower = Parse(columns[5]),
                magicPower = Parse(columns[6]),
                physicalDefense = Parse(columns[7]),
                magicDefense = Parse(columns[8]),
                shield = Parse(columns[9]),
                speed = Parse(columns[10]),
                attackEfficiency = Parse(columns[11]),
                meleeCounterEfficiency = Parse(columns[12]),
                rangedCounterEfficiency = Parse(columns[13]),
                breakthroughEfficiency = Parse(columns[14]),
                guardEfficiency = Parse(columns[15]),
                maxRecoveryRate = Parse(columns[16]),
                physicalDamageReduction = Parse(columns[17]),
                magicDamageReduction = Parse(columns[18]),
                meleeDamageReduction = Parse(columns[19]),
                rangedDamageReduction = Parse(columns[20])
            };
            statsByEquipment[Key(columns[0], columns[1], rank)] = stats;
        }
    }

    private static int Parse(string value)
    {
        return int.TryParse(value, out int parsed) ? Mathf.Max(0, parsed) : 0;
    }

    private static string Key(string category, string displayName, int rank)
    {
        return $"{category}\u001f{displayName}\u001f{rank}";
    }
}

public static class EquipmentRandomAttributeRules
{
    private static readonly Dictionary<string, EquipmentCombatStatType[]> Pools = new()
    {
        { "匕首", Pool(EquipmentCombatStatType.PhysicalDefense, EquipmentCombatStatType.GuardEfficiency, EquipmentCombatStatType.BreakthroughEfficiency, EquipmentCombatStatType.MeleeCounterEfficiency, EquipmentCombatStatType.AttackEfficiency) },
        { "剑", Pool(EquipmentCombatStatType.PhysicalDefense, EquipmentCombatStatType.Speed, EquipmentCombatStatType.GuardEfficiency, EquipmentCombatStatType.Morale, EquipmentCombatStatType.PhysicalDamageReduction) },
        { "战斧", Pool(EquipmentCombatStatType.PhysicalDefense, EquipmentCombatStatType.Speed, EquipmentCombatStatType.Morale, EquipmentCombatStatType.MeleeCounterEfficiency, EquipmentCombatStatType.AttackEfficiency) },
        { "战锤", Pool(EquipmentCombatStatType.Morale, EquipmentCombatStatType.GuardEfficiency, EquipmentCombatStatType.BreakthroughEfficiency, EquipmentCombatStatType.MeleeCounterEfficiency, EquipmentCombatStatType.PhysicalDamageReduction) },
        { "长矛", Pool(EquipmentCombatStatType.PhysicalDefense, EquipmentCombatStatType.Speed, EquipmentCombatStatType.BreakthroughEfficiency, EquipmentCombatStatType.MeleeCounterEfficiency, EquipmentCombatStatType.PhysicalDamageReduction) },
        { "弓", Pool(EquipmentCombatStatType.PhysicalDefense, EquipmentCombatStatType.Morale, EquipmentCombatStatType.BreakthroughEfficiency, EquipmentCombatStatType.RangedCounterEfficiency, EquipmentCombatStatType.AttackEfficiency) },
        { "弩", Pool(EquipmentCombatStatType.PhysicalDefense, EquipmentCombatStatType.Speed, EquipmentCombatStatType.GuardEfficiency, EquipmentCombatStatType.RangedCounterEfficiency, EquipmentCombatStatType.AttackEfficiency) },
        { "火枪", Pool(EquipmentCombatStatType.PhysicalDefense, EquipmentCombatStatType.Speed, EquipmentCombatStatType.Morale, EquipmentCombatStatType.BreakthroughEfficiency, EquipmentCombatStatType.AttackEfficiency) },
        { "大炮", Pool(EquipmentCombatStatType.PhysicalDefense, EquipmentCombatStatType.Morale, EquipmentCombatStatType.BreakthroughEfficiency, EquipmentCombatStatType.AttackEfficiency, EquipmentCombatStatType.PhysicalDamageReduction) },
        { "法杖", Pool(EquipmentCombatStatType.Shield, EquipmentCombatStatType.Morale, EquipmentCombatStatType.GuardEfficiency, EquipmentCombatStatType.AttackEfficiency, EquipmentCombatStatType.MagicDamageReduction) },
        { "战兽爪牙", Pool(EquipmentCombatStatType.Health, EquipmentCombatStatType.Speed, EquipmentCombatStatType.Morale, EquipmentCombatStatType.BreakthroughEfficiency, EquipmentCombatStatType.PhysicalDefense) },
        { "帽子", Pool(EquipmentCombatStatType.Health, EquipmentCombatStatType.Shield, EquipmentCombatStatType.GuardEfficiency, EquipmentCombatStatType.MaxRecoveryRate, EquipmentCombatStatType.MagicDamageReduction) },
        { "头盔", Pool(EquipmentCombatStatType.Morale, EquipmentCombatStatType.Shield, EquipmentCombatStatType.GuardEfficiency, EquipmentCombatStatType.MaxRecoveryRate, EquipmentCombatStatType.PhysicalDamageReduction) },
        { "法袍", Pool(EquipmentCombatStatType.Health, EquipmentCombatStatType.MagicPower, EquipmentCombatStatType.Morale, EquipmentCombatStatType.GuardEfficiency, EquipmentCombatStatType.MagicDamageReduction) },
        { "皮甲", Pool(EquipmentCombatStatType.PhysicalDefense, EquipmentCombatStatType.Morale, EquipmentCombatStatType.GuardEfficiency, EquipmentCombatStatType.MaxRecoveryRate, EquipmentCombatStatType.RangedDamageReduction) },
        { "铠甲", Pool(EquipmentCombatStatType.Morale, EquipmentCombatStatType.Shield, EquipmentCombatStatType.GuardEfficiency, EquipmentCombatStatType.MeleeCounterEfficiency, EquipmentCombatStatType.MeleeDamageReduction) },
        { "装甲", Pool(EquipmentCombatStatType.Health, EquipmentCombatStatType.Shield, EquipmentCombatStatType.Morale, EquipmentCombatStatType.GuardEfficiency, EquipmentCombatStatType.PhysicalDamageReduction) },
        { "鞋子", Pool(EquipmentCombatStatType.Shield, EquipmentCombatStatType.Morale, EquipmentCombatStatType.GuardEfficiency, EquipmentCombatStatType.MaxRecoveryRate, EquipmentCombatStatType.RangedDamageReduction) },
        { "战靴", Pool(EquipmentCombatStatType.PhysicalDefense, EquipmentCombatStatType.Speed, EquipmentCombatStatType.Morale, EquipmentCombatStatType.MeleeCounterEfficiency, EquipmentCombatStatType.MeleeDamageReduction) },
        { "手套", Pool(EquipmentCombatStatType.AttackPower, EquipmentCombatStatType.PhysicalDefense, EquipmentCombatStatType.Morale, EquipmentCombatStatType.GuardEfficiency, EquipmentCombatStatType.AttackEfficiency) },
        { "护手", Pool(EquipmentCombatStatType.Health, EquipmentCombatStatType.Speed, EquipmentCombatStatType.GuardEfficiency, EquipmentCombatStatType.BreakthroughEfficiency, EquipmentCombatStatType.PhysicalDamageReduction) },
        { "战兽护甲", Pool(EquipmentCombatStatType.Morale, EquipmentCombatStatType.Shield, EquipmentCombatStatType.GuardEfficiency, EquipmentCombatStatType.MaxRecoveryRate, EquipmentCombatStatType.MeleeDamageReduction) },
        { "盾牌", Pool(EquipmentCombatStatType.Health, EquipmentCombatStatType.PhysicalDefense, EquipmentCombatStatType.MagicDefense, EquipmentCombatStatType.MeleeCounterEfficiency, EquipmentCombatStatType.PhysicalDamageReduction) },
        { "强化石", Pool(EquipmentCombatStatType.PhysicalDefense, EquipmentCombatStatType.Speed, EquipmentCombatStatType.Morale, EquipmentCombatStatType.MeleeCounterEfficiency, EquipmentCombatStatType.AttackEfficiency) },
        { "护身符", Pool(EquipmentCombatStatType.Health, EquipmentCombatStatType.MagicDefense, EquipmentCombatStatType.GuardEfficiency, EquipmentCombatStatType.MaxRecoveryRate, EquipmentCombatStatType.MagicDamageReduction) },
        { "技能卷轴", Pool(EquipmentCombatStatType.Health, EquipmentCombatStatType.MagicDefense, EquipmentCombatStatType.Shield, EquipmentCombatStatType.GuardEfficiency, EquipmentCombatStatType.MagicDamageReduction) },
        { "药剂", Pool(EquipmentCombatStatType.Morale, EquipmentCombatStatType.Shield, EquipmentCombatStatType.GuardEfficiency, EquipmentCombatStatType.MaxRecoveryRate, EquipmentCombatStatType.MeleeDamageReduction) },
        { "科学部件", Pool(EquipmentCombatStatType.Health, EquipmentCombatStatType.Shield, EquipmentCombatStatType.Morale, EquipmentCombatStatType.GuardEfficiency, EquipmentCombatStatType.PhysicalDamageReduction) }
    };

    private static readonly int[] AttackValues = { 7, 9, 12, 16, 19, 24, 30 };
    private static readonly int[] HealthValues = { 30, 40, 55, 75, 100, 130, 180 };
    private static readonly int[] DefenseValues = { 4, 5, 7, 10, 13, 17, 24 };
    private static readonly int[] ShieldValues = { 10, 14, 18, 24, 32, 42, 55 };
    private static readonly int[] MoraleValues = { 6, 7, 8, 9, 10, 11, 12 };
    private static readonly int[] SpeedValues = { 2, 2, 3, 3, 4, 4, 5 };
    private static readonly int[] EfficiencyValues = { 3, 4, 5, 6, 8, 10, 12 };
    private static readonly int[] ReductionValues = { 1, 1, 1, 1, 2, 2, 3 };

    public static int AttributeCount(EquipmentQuality quality)
    {
        return Mathf.Clamp((int)EquipmentQualityRules.ClampQuality(quality) - (int)EquipmentQuality.Epic, 0, 3);
    }

    public static void EnsureRolls(EquipmentItem item)
    {
        if (item == null) return;
        item.randomCombatStats ??= new List<EquipmentCombatStatRoll>();
        int targetCount = AttributeCount(item.quality);
        if (item.randomCombatStats.Count > targetCount)
        {
            item.randomCombatStats.RemoveRange(targetCount, item.randomCombatStats.Count - targetCount);
        }

        while (item.randomCombatStats.Count < targetCount)
        {
            List<EquipmentCombatStatType> candidates = CandidatePool(item);
            foreach (EquipmentCombatStatRoll existing in item.randomCombatStats)
            {
                candidates.Remove(existing.type);
            }
            if (candidates.Count == 0) break;

            int rollIndex = item.randomCombatStats.Count;
            var random = new System.Random(StableHash($"{item.instanceId}|{item.category}|{rollIndex}"));
            EquipmentCombatStatType selected = WeightedSelect(candidates, random);
            (int minimum, int maximum) = Range(selected, item.rank);
            item.randomCombatStats.Add(new EquipmentCombatStatRoll(
                selected, random.Next(minimum, maximum + 1)));
        }
    }

    private static List<EquipmentCombatStatType> CandidatePool(EquipmentItem item)
    {
        if (item.category == "戒指")
        {
            EquipmentCombatStatType otherAttack = item.baseCombatStats != null &&
                item.baseCombatStats.magicPower > 0
                ? EquipmentCombatStatType.AttackPower
                : EquipmentCombatStatType.MagicPower;
            return new List<EquipmentCombatStatType>
            {
                otherAttack,
                EquipmentCombatStatType.PhysicalDefense,
                EquipmentCombatStatType.MagicDefense,
                EquipmentCombatStatType.BreakthroughEfficiency,
                EquipmentCombatStatType.AttackEfficiency
            };
        }

        return Pools.TryGetValue(item.category ?? string.Empty, out EquipmentCombatStatType[] pool)
            ? new List<EquipmentCombatStatType>(pool)
            : new List<EquipmentCombatStatType>();
    }

    private static EquipmentCombatStatType WeightedSelect(
        List<EquipmentCombatStatType> candidates, System.Random random)
    {
        int totalWeight = 0;
        foreach (EquipmentCombatStatType candidate in candidates) totalWeight += Weight(candidate);
        int roll = random.Next(Mathf.Max(1, totalWeight));
        foreach (EquipmentCombatStatType candidate in candidates)
        {
            roll -= Weight(candidate);
            if (roll < 0) return candidate;
        }
        return candidates[candidates.Count - 1];
    }

    private static int Weight(EquipmentCombatStatType type)
    {
        switch (type)
        {
            case EquipmentCombatStatType.AttackEfficiency:
                return 10;
            case EquipmentCombatStatType.PhysicalDamageReduction:
            case EquipmentCombatStatType.MagicDamageReduction:
            case EquipmentCombatStatType.MeleeDamageReduction:
            case EquipmentCombatStatType.RangedDamageReduction:
                return 5;
            case EquipmentCombatStatType.Speed:
            case EquipmentCombatStatType.MeleeCounterEfficiency:
            case EquipmentCombatStatType.RangedCounterEfficiency:
            case EquipmentCombatStatType.BreakthroughEfficiency:
            case EquipmentCombatStatType.GuardEfficiency:
            case EquipmentCombatStatType.MaxRecoveryRate:
                return 60;
            default:
                return 100;
        }
    }

    private static (int minimum, int maximum) Range(EquipmentCombatStatType type, int rank)
    {
        int index = EquipmentQualityRules.ClampRank(rank) - 1;
        int maximum = StandardValues(type)[index];
        if (IsReduction(type)) return (1, maximum);
        return (Mathf.Max(1, Mathf.CeilToInt(maximum * 0.4f)), maximum);
    }

    private static int[] StandardValues(EquipmentCombatStatType type)
    {
        switch (type)
        {
            case EquipmentCombatStatType.Health:
                return HealthValues;
            case EquipmentCombatStatType.AttackPower:
            case EquipmentCombatStatType.MagicPower:
                return AttackValues;
            case EquipmentCombatStatType.PhysicalDefense:
            case EquipmentCombatStatType.MagicDefense:
                return DefenseValues;
            case EquipmentCombatStatType.Shield:
                return ShieldValues;
            case EquipmentCombatStatType.Morale:
                return MoraleValues;
            case EquipmentCombatStatType.Speed:
                return SpeedValues;
            case EquipmentCombatStatType.PhysicalDamageReduction:
            case EquipmentCombatStatType.MagicDamageReduction:
            case EquipmentCombatStatType.MeleeDamageReduction:
            case EquipmentCombatStatType.RangedDamageReduction:
                return ReductionValues;
            default:
                return EfficiencyValues;
        }
    }

    private static bool IsReduction(EquipmentCombatStatType type)
    {
        return type == EquipmentCombatStatType.PhysicalDamageReduction ||
            type == EquipmentCombatStatType.MagicDamageReduction ||
            type == EquipmentCombatStatType.MeleeDamageReduction ||
            type == EquipmentCombatStatType.RangedDamageReduction;
    }

    private static int StableHash(string value)
    {
        unchecked
        {
            uint hash = 2166136261;
            foreach (char character in value ?? string.Empty)
            {
                hash ^= character;
                hash *= 16777619;
            }
            return (int)hash;
        }
    }

    private static EquipmentCombatStatType[] Pool(params EquipmentCombatStatType[] values)
    {
        return values;
    }
}
