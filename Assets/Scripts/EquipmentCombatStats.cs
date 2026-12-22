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
public sealed class EquipmentCombatStats
{
    public int health; // 符文等独立来源的固定生命值
    [System.Runtime.Serialization.OptionalField] public int healthPercent;

    // 在编队均摊、英雄专精等加成汇总后，只对原始生命上限计算一次。
    internal EquipmentCombatStats ResolveHealth(int baseHealth, int count = 1)
    {
        int bonus = (int)(((long)healthPercent * baseHealth + 50L * count) / (100L * count));
        var stats = count == 1 ? this : DividedBy(count);
        stats.health += bonus;
        stats.healthPercent = 0;
        return stats;
    }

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
        health == 0 && healthPercent == 0 && morale == 0 && attackPower == 0 && magicPower == 0 &&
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
        healthPercent += other.healthPercent * multiplier;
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
            healthPercent = ScaleValue(healthPercent, multiplier),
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

    internal string CompareToGear(EquipmentCombatStats baseline)
    {
        var change = Copy();
        change.Add(baseline, -1);
        return change.IsEmpty ? "属性相同" : string.Join("   ", change.FormatParts());
    }

    public List<string> FormatParts()
    {
        var parts = new List<string>();
        AddPart(parts, "生命上限", healthPercent, "%");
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
        AddPart(parts, "突破效率", breakthroughEfficiency);
        AddPart(parts, "守护效率", guardEfficiency);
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
                healthPercent = Parse(columns[3]),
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
