using System;
using System.Collections.Generic;
using UnityEngine;
using static EquipmentQuality;

public enum UnitRace
{
    Human,
    Elf,
    Dwarf,
    Beast,
    Undead,
    Construct
}

public enum AttackMethod
{
    Melee,
    Ranged,
    Mixed
}

public enum AttackType
{
    Physical,
    Magic,
    Mixed
}

public enum UnitPosition
{
    Front,
    Middle,
    Back
}

public enum EquipmentType
{
    Unassigned,
    Weapon,
    Armor,
    Helmet,
    Shield,
    Accessory
}

[Serializable]
public sealed class UnitEquipmentSlot
{
    public EquipmentType type;
    // rank is the documented baseline rank that grants 100% armament.
    public int rank;
    public int minRank = EquipmentQualityRules.MinRank;
    public int maxRank = EquipmentQualityRules.MaxRank;
    public EquipmentQuality minimumQuality = EquipmentQuality.Damaged;
    public EquipmentQuality fullArmamentQuality = EquipmentQuality.Poor;
    public int equippedQuantity;
    public float armamentPercent;
    // Sum of each equipped item's armament contribution. This preserves mixed
    // qualities/ranks submitted to a formation instead of treating all items as the best one.
    public float equippedArmamentTotal;
    // 编队只保留累计数值，英雄保留完整装备实例以便换装。
    public EquipmentCombatStats equippedCombatStatTotal = new();
    // 按武装贡献和精炼进度合计，保留封顶差异，不保存已消耗的物品实例。
    [Serializable]
    private sealed class RefiningGroup
    {
        public float quantity, initial, bonus;
        public EquipmentCombatStats original;
        public RefiningGroup Copy() => new() { quantity = quantity, initial = initial,
            bonus = bonus, original = original.Copy() };
    }
    [System.Runtime.Serialization.OptionalField] private List<RefiningGroup> refining;
    public EquipmentItem equippedItem;
    public List<string> allowedNames = new();

    public static EquipmentType CategoryType(string category) => category switch
    {
        "匕首" or "剑" or "战斧" or "战锤" or "长矛" or "弓" or "弩" or "火枪" or "大炮" or "法杖" or "战兽爪牙" => EquipmentType.Weapon,
        "皮甲" or "法袍" or "铠甲" or "装甲" or "鞋子" or "战靴" or "手套" or "护手" or "战兽护甲" => EquipmentType.Armor,
        "戒指" or "护身符" or "强化石" or "药剂" or "技能卷轴" or "科学部件" => EquipmentType.Accessory,
        "帽子" or "头盔" => EquipmentType.Helmet,
        "盾牌" => EquipmentType.Shield,
        _ => EquipmentType.Unassigned
    };

    public string CategoryLabel => allowedNames?.Count > 0 ? string.Join(" / ", allowedNames) : TypeLabel;

    public string TypeLabel => type switch
    {
        EquipmentType.Unassigned => "未设置",
        EquipmentType.Weapon => "武器",
        EquipmentType.Armor => "护甲",
        EquipmentType.Helmet => "头盔",
        EquipmentType.Shield => "盾牌",
        EquipmentType.Accessory => "饰品",
        _ => type.ToString()
    };

    public UnitEquipmentSlot(EquipmentType slotType = EquipmentType.Unassigned, int slotRank = 0)
    {
        type = slotType;
        rank = slotRank <= 0 && slotType == EquipmentType.Unassigned
            ? 0
            : EquipmentQualityRules.ClampRank(slotRank);
        minRank = EquipmentQualityRules.MinRank;
        maxRank = EquipmentQualityRules.MaxRank;
        fullArmamentQuality = EquipmentQualityRules.DefaultBaselineQuality(Mathf.Max(1, rank));
    }

    public UnitEquipmentSlot(EquipmentType slotType, int slotRank, params string[] names)
        : this(slotType, slotRank)
    {
        if (names != null)
        {
            foreach (string name in names)
            {
                if (!string.IsNullOrWhiteSpace(name) && !allowedNames.Contains(name))
                {
                    allowedNames.Add(name);
                }
            }
        }
    }

    public UnitEquipmentSlot(EquipmentType slotType, int baselineRank, int allowedMinRank,
        int allowedMaxRank, EquipmentQuality requiredQuality, EquipmentQuality baselineQuality,
        params string[] names) : this(slotType, baselineRank, names)
    {
        minRank = Mathf.Clamp(allowedMinRank, EquipmentQualityRules.MinRank, EquipmentQualityRules.MaxRank);
        maxRank = Mathf.Clamp(allowedMaxRank, minRank, EquipmentQualityRules.MaxRank);
        minimumQuality = EquipmentQualityRules.ClampQuality(requiredQuality);
        fullArmamentQuality = EquipmentQualityRules.ClampQuality(baselineQuality);
    }

    public int Remaining(int unitCount) => Mathf.Max(0, unitCount - equippedQuantity);

    public float Contribution(EquipmentItem item) => EquipmentQualityRules.CalculateArmamentPercent(
        item.rank, item.quality, rank, fullArmamentQuality);

    // 英雄装备可以取回。换装时重新计算，避免沿用上一件的加成。
    internal void SetHeroItem(EquipmentItem item)
    {
        equippedItem = item;
        equippedQuantity = item == null ? 0 : 1;
        equippedArmamentTotal = armamentPercent = item == null ? 0f : Contribution(item);
        equippedCombatStatTotal = item?.CombatStats ?? new EquipmentCombatStats();
    }

    public bool SetEquipmentStack(EquipmentItem item, int quantity, int unitCount)
    {
        if (unitCount != 1 || quantity != 1 || !Accepts(item)) return false;
        SetHeroItem(item);
        return true;
    }

    public int AddEquipmentStack(EquipmentItem item, int quantity, int unitCount)
    {
        int added = Mathf.Min(quantity, Remaining(unitCount));
        if (added <= 0 || !Accepts(item)) return 0;
        EnsureRefiningGroups();
        float contribution = Contribution(item);
        var group = refining.Find(g => g.initial == contribution && g.bonus == 0);
        if (group == null)
        {
            group = new RefiningGroup { initial = contribution, original = new EquipmentCombatStats() };
            refining.Add(group);
        }
        group.quantity += added;
        var original = item.CombatStats;
        original.Add(item.RuneCombatStats, -1);
        original.Add(item.ResonanceCombatStats, -1);
        group.original.Add(original, added);
        equippedQuantity += added;
        equippedArmamentTotal += contribution * added;
        equippedCombatStatTotal ??= new EquipmentCombatStats();
        equippedCombatStatTotal.Add(item.CombatStats, added);
        armamentPercent = equippedArmamentTotal / unitCount;
        return added;
    }

    private void EnsureRefiningGroups()
    {
        if (refining != null) return;
        refining = new List<RefiningGroup>();
        // 旧存档没有分组信息，只能按原栏位平均贡献迁移。
        if (equippedQuantity > 0)
            refining.Add(new RefiningGroup { quantity = equippedQuantity,
                initial = equippedArmamentTotal / equippedQuantity,
                original = equippedCombatStatTotal?.Copy() ?? new EquipmentCombatStats() });
    }

    public float RefinementGain(int count, bool apply = false)
    {
        if (count <= 0 || equippedQuantity <= 0) return 0;
        EnsureRefiningGroups();
        float gain = 0;
        foreach (var group in refining)
        {
            float delta = Mathf.Clamp(200f - group.initial - group.bonus, 0, 30f);
            gain += delta * group.quantity;
            if (apply) group.bonus += delta;
        }
        if (apply)
        {
            equippedArmamentTotal = Mathf.Min(200f * equippedQuantity, equippedArmamentTotal + gain);
            armamentPercent = equippedArmamentTotal / count;
        }
        return gain / count;
    }

    public void NormalizeFormation(int unitCount)
    {
        // 旧版存档可能带有用于展示的代表装备。读取一次后仅保留汇总。
        equippedCombatStatTotal ??= new EquipmentCombatStats();
        if (equippedItem != null)
        {
            if (equippedCombatStatTotal.IsEmpty) equippedCombatStatTotal.Add(equippedItem.CombatStats, equippedQuantity);
            if (equippedArmamentTotal <= 0f) equippedArmamentTotal = Contribution(equippedItem) * equippedQuantity;
            equippedItem = null;
        }
        if (equippedQuantity > unitCount && equippedQuantity > 0)
        {
            float ratio = Mathf.Max(0, unitCount) / (float)equippedQuantity;
            if (refining != null)
            {
                foreach (var group in refining)
                {
                    group.quantity *= ratio;
                    group.original = group.original.Scaled(ratio);
                }
                if (unitCount == 0) refining.Clear();
            }
            equippedArmamentTotal *= ratio;
            equippedCombatStatTotal = equippedCombatStatTotal.Scaled(ratio);
            equippedQuantity = Mathf.Max(0, unitCount);
        }
        armamentPercent = unitCount > 0 ? equippedArmamentTotal / unitCount : 0f;
    }

    public EquipmentCombatStats GetWeightedCombatStats(int unitCount)
    {
        return unitCount <= 0
            ? new EquipmentCombatStats()
            : GetCombatStatTotal(unitCount).DividedBy(unitCount);
    }

    public EquipmentCombatStats GetCombatStatTotal(int unitCount = -1)
    {
        if (equippedQuantity <= 0) return new EquipmentCombatStats();
        equippedCombatStatTotal ??= new EquipmentCombatStats();
        if (equippedCombatStatTotal.IsEmpty && equippedItem != null)
        {
            equippedCombatStatTotal.Add(equippedItem.CombatStats, equippedQuantity);
        }

        var total = equippedCombatStatTotal.Copy();
        if (refining != null)
            foreach (var group in refining)
                if (group.bonus > 0) total.Add(group.original.Scaled(group.bonus / 100f));
        return unitCount >= 0 && equippedQuantity > unitCount
            ? total.Scaled(unitCount / (float)equippedQuantity) : total;
    }

    public bool Accepts(EquipmentItem item)
    {
        if (item == null || type == EquipmentType.Unassigned || item.type != type) return false;
        if (item.rank < minRank || item.rank > maxRank || item.quality < minimumQuality) return false;
        return allowedNames == null || allowedNames.Count == 0 || allowedNames.Contains(item.category);
    }

    internal void RestoreIssued(UnitEquipmentSlot saved)
    {
        equippedQuantity = saved.equippedQuantity;
        equippedArmamentTotal = saved.equippedArmamentTotal;
        equippedCombatStatTotal = saved.equippedCombatStatTotal?.Copy() ?? new EquipmentCombatStats();
        refining = saved.refining?.ConvertAll(group => group.Copy());
    }

    public UnitEquipmentSlot Copy()
    {
        var copy = new UnitEquipmentSlot(type, rank);
        copy.minRank = minRank;
        copy.maxRank = maxRank;
        copy.minimumQuality = minimumQuality;
        copy.fullArmamentQuality = fullArmamentQuality;
        copy.RestoreIssued(this);
        copy.armamentPercent = armamentPercent;
        copy.equippedItem = equippedItem?.Copy();
        if (allowedNames != null)
        {
            foreach (string name in allowedNames)
            {
                if (!copy.allowedNames.Contains(name)) copy.allowedNames.Add(name);
            }
        }
        return copy;
    }

}

[Serializable]
public sealed class GameUnit
{
    // 兵种 ID 可以相同，战损按玩家编队实例区分。
    internal string PlayerFormationKey { get; set; }
    public string id;
    public string displayName;
    public int rank;
    public UnitRace race;

    public int health;
    public int maxHealth;
    public int morale = 100;
    public int maxMorale = 100;
    public int attackPower;
    public int magicPower;
    public int physicalDefense;
    public int magicDefense;
    public int shield;
    public int physicalDamageReduction = 0;
    public int magicDamageReduction = 0;
    public int meleeDamageReduction = 0;
    public int rangedDamageReduction = 0;

    public AttackMethod attackMethod;
    public AttackType attackType;
    public int attackCount = 1;
    public int attackTargetCount = 1;
    public int attackEfficiency = 100;

    public int meleeCounterCount = 1;
    public int meleeCounterTargetCount = 1;
    public int meleeCounterEfficiency = 50;
    public int rangedCounterCount = 0;
    public int rangedCounterTargetCount = 0;
    public int rangedCounterEfficiency = 0;

    public int breakthroughEfficiency = 0;
    public int guardEfficiency = 100;
    public UnitPosition position;
    public int attackRange = 1;
    public int speed = 10;
    [System.Runtime.Serialization.OptionalField] public int maxRecoveryRate = 50;
    [System.Runtime.Serialization.OptionalField] public int criticalChance = 5;
    [System.Runtime.Serialization.OptionalField] public int criticalDamage = 150;

    [System.Runtime.Serialization.OnDeserialized]
    private void RestoreCombatDefaults(System.Runtime.Serialization.StreamingContext context)
    {
        // 旧档缺少暴击伤害，不能把缺失字段当作玩家主动设置的 0% 回复率。
        if (criticalDamage != 0) return;
        morale = maxMorale = 100;
        maxRecoveryRate = 50;
        criticalChance = 5;
        criticalDamage = 150;
    }
    public int formationCount = 1;   // 编队数量（可战斗）
    public int injuredCount;         // 负伤数量（进入城市后可回复）
    public int maxFormationCount = 1; // 最大编队数量（满编）
    public int recruitmentCost;      // 单个单位招募价格（未设置时按位阶自动推导）
    public bool isInjured;
    public Color accentColor;
    public List<GameSkill> skills = new();
    public List<UnitEquipmentSlot> equipmentSlots = new();

    public bool IsAlive => health > 0;
    public bool IsInjured => isInjured;
    public int CombatPower
    {
        get
        {
            EquipmentCombatStats equipment = GetEquipmentCombatStats();
            return Mathf.Max(0,
                maxHealth + equipment.health + maxMorale + equipment.morale +
                attackPower + equipment.attackPower + magicPower + equipment.magicPower +
                physicalDefense + equipment.physicalDefense +
                magicDefense + equipment.magicDefense + shield + equipment.shield);
        }
    }
    /// <summary>
    /// 单个单位的招募价格。若未显式指定，则按位阶自动推导：
    /// 基准价格约为对应位阶装备材料价值的 2 倍（80→160→320→640→1280→2560→5120）。
    /// </summary>
    public int RecruitmentCost => recruitmentCost > 0
        ? recruitmentCost
        : rank switch
        {
            1 => 160,
            2 => 320,
            3 => 640,
            4 => 1280,
            5 => 2560,
            6 => 5120,
            7 => 10240,
            _ => 160
        };
    public int EquipmentSlotCount => equipmentSlots.Count;
    public EquipmentCombatStats GetEquipmentCombatStats(int unitCount = -1)
    {
        int count = unitCount < 0 ? formationCount : unitCount;
        var result = new EquipmentCombatStats();
        if (equipmentSlots == null || count <= 0) return result;
        foreach (UnitEquipmentSlot slot in equipmentSlots)
        {
            if (slot != null) result.Add(slot.GetCombatStatTotal(count));
        }
        return result.DividedBy(count);
    }
    public float TotalArmamentPercent
    {
        get
        {
            if (equipmentSlots == null || equipmentSlots.Count == 0) return 0f;
            float total = 0f;
            int count = 0;
            foreach (UnitEquipmentSlot slot in equipmentSlots)
            {
                if (slot == null) continue;
                total += slot.armamentPercent;
                count++;
            }
            return count == 0 ? 0f : total / count;
        }
    }
    /// <summary>现有总人数（可战斗 + 负伤）。</summary>
    public int TotalUnitCount => Mathf.Max(0, formationCount) + Mathf.Max(0, injuredCount);
    public string RaceLabel => race switch
    {
        UnitRace.Human => "人类",
        UnitRace.Elf => "精灵",
        UnitRace.Dwarf => "矮人",
        UnitRace.Beast => "兽族",
        UnitRace.Undead => "亡灵",
        UnitRace.Construct => "构装体",
        _ => race.ToString()
    };
    public string AttackMethodLabel => attackMethod switch
    {
        AttackMethod.Melee => "近战",
        AttackMethod.Ranged => "远程",
        AttackMethod.Mixed => "混合",
        _ => attackMethod.ToString()
    };
    public string AttackTypeLabel => attackType switch
    {
        AttackType.Physical => "物理",
        AttackType.Magic => "魔法",
        AttackType.Mixed => "混合",
        _ => attackType.ToString()
    };
    public string PositionLabel => position switch
    {
        UnitPosition.Front => "前",
        UnitPosition.Middle => "中",
        UnitPosition.Back => "后",
        _ => position.ToString()
    };
    public string CombatSkillText => SkillRegistry.Format(skills, SkillType.Combat);

    public void Normalize()
    {
        attackRange = Mathf.Clamp(attackRange, 1, 3);
        speed = Mathf.Max(0, speed);
        physicalDamageReduction = Mathf.Max(0, physicalDamageReduction);
        magicDamageReduction = Mathf.Max(0, magicDamageReduction);
        meleeDamageReduction = Mathf.Max(0, meleeDamageReduction);
        rangedDamageReduction = Mathf.Max(0, rangedDamageReduction);
        health = Mathf.Clamp(health, 0, maxHealth);
        maxRecoveryRate = Mathf.Clamp(maxRecoveryRate, 0, 100);
        criticalChance = Mathf.Clamp(criticalChance, 0, 100);
        criticalDamage = Mathf.Max(100, criticalDamage);
        morale = Mathf.Clamp(morale, 0, maxMorale);
        equipmentSlots ??= new List<UnitEquipmentSlot>();
        skills ??= new List<GameSkill>();
        for (int index = skills.Count - 1; index >= 0; index--)
        {
            GameSkill skill = skills[index];
            if (skill == null || skill.type != SkillType.Combat)
            {
                skills.RemoveAt(index);
                continue;
            }

            skill.level = Mathf.Max(1, skill.level);
        }

        foreach (UnitEquipmentSlot slot in equipmentSlots)
        {
            if (slot == null) continue;
            slot.rank = slot.type == EquipmentType.Unassigned && slot.rank <= 0
                ? 0
                : EquipmentQualityRules.ClampRank(slot.rank);
            slot.minRank = Mathf.Clamp(slot.minRank, EquipmentQualityRules.MinRank, EquipmentQualityRules.MaxRank);
            slot.maxRank = Mathf.Clamp(slot.maxRank, slot.minRank, EquipmentQualityRules.MaxRank);
            slot.minimumQuality = EquipmentQualityRules.ClampQuality(slot.minimumQuality);
            slot.fullArmamentQuality = EquipmentQualityRules.ClampQuality(slot.fullArmamentQuality);
            slot.NormalizeFormation(formationCount);
        }
    }

    public void SetEquipmentSlotCount(int count)
    {
        count = Mathf.Max(0, count);
        while (equipmentSlots.Count < count)
        {
            equipmentSlots.Add(new UnitEquipmentSlot());
        }

        if (equipmentSlots.Count > count)
        {
            equipmentSlots.RemoveRange(count, equipmentSlots.Count - count);
        }
    }

    public bool SetEquipmentSlot(int index, EquipmentType type, int slotRank)
    {
        if (index < 0 || index >= equipmentSlots.Count)
        {
            return false;
        }

        equipmentSlots[index] = new UnitEquipmentSlot(type, slotRank);
        return true;
    }

    public bool EquipEquipment(int slotIndex, EquipmentItem item, int quantity)
    {
        if (slotIndex < 0 || slotIndex >= equipmentSlots.Count || item == null) return false;
        UnitEquipmentSlot slot = equipmentSlots[slotIndex];
        return slot != null && quantity > 0 && quantity <= slot.Remaining(formationCount) &&
            slot.AddEquipmentStack(item, quantity, formationCount) == quantity;
    }

    private float SkillArmament(GameSkill skill) => skill.armamentSlot == 0 ? TotalArmamentPercent :
        skill.armamentSlot <= equipmentSlots.Count ? equipmentSlots[skill.armamentSlot - 1]?.armamentPercent ?? 0f : 0f;

    public string SkillEffectLabel(GameSkill skill)
    {
        string value = $"{SkillValue(skill)}→{Mathf.RoundToInt(skill.effectValue * 1.5f)}";
        return skill.effect switch
        {
            BattleSkillEffect.Healing => $"回合末治疗一队 {value}%（基础概率55%）",
            BattleSkillEffect.GroupRecovery => $"第3回合末治疗三队 {value}%",
            BattleSkillEffect.MoraleDamageOnAttack => $"削减少量士气 {value}（基础概率60%）",
            BattleSkillEffect.MoraleBonus => $"士气 +{value}",
            BattleSkillEffect.MaxHealthPercent => $"生命 +{value}%",
            BattleSkillEffect.MagicPercent => $"魔攻 +{value}%",
            BattleSkillEffect.PhysicalReduction => $"物理减伤 +{value}%",
            BattleSkillEffect.MagicReduction => $"魔法减伤 +{value}%",
            BattleSkillEffect.RangedReduction => $"远程减伤 +{value}%",
            BattleSkillEffect.ShieldPercent => $"护盾占生命 {value}%",
            BattleSkillEffect.AttackPercent => $"攻击 +{value}%",
            BattleSkillEffect.MeleeCounterEfficiency => $"近战反击效率 +{value}%",
            BattleSkillEffect.CriticalChance => $"暴击率 +{value}%",
            BattleSkillEffect.CriticalDamage => $"暴击伤害 +{value}%",
            BattleSkillEffect.MaxRecoveryRateBonus => $"最大回复率 +{value}%",
            _ => skill.displayName
        };
    }

    public int SkillValue(GameSkill skill)
    {
        if (skill.armamentThreshold == 0) return skill.effectValue;
        float progress = Mathf.InverseLerp(skill.armamentThreshold, 100f, SkillArmament(skill));
        return Mathf.RoundToInt(skill.effectValue * (1f + 0.5f * progress));
    }

    public bool IsSkillUnlocked(GameSkill skill)
    {
        if (skill != null && skill.armamentThreshold > 0) return SkillArmament(skill) >= skill.armamentThreshold;
        if (skill == null || string.IsNullOrWhiteSpace(skill.unlockDescription)) return true;
        string requirement = skill.unlockDescription;
        int threshold = NumberAfter(requirement, "达到");

        if (requirement.Contains("总武装度"))
        {
            return TotalArmamentPercent >= threshold;
        }

        int equipmentMarker = requirement.IndexOf("装备", StringComparison.Ordinal);
        int armamentMarker = requirement.IndexOf("武装度", StringComparison.Ordinal);
        if (equipmentMarker >= 0 && armamentMarker > equipmentMarker)
        {
            int slotNumber = FirstNumber(requirement, equipmentMarker + 2, armamentMarker);
            int slotIndex = slotNumber - 1;
            return slotIndex >= 0 && slotIndex < equipmentSlots.Count &&
                equipmentSlots[slotIndex] != null &&
                equipmentSlots[slotIndex].armamentPercent >= threshold;
        }

        return true;
    }

    private static int FirstNumber(string value, int start, int end)
    {
        int result = 0;
        bool found = false;
        for (int index = Mathf.Max(0, start); index < Mathf.Min(value.Length, end); index++)
        {
            if (!char.IsDigit(value[index]))
            {
                if (found) break;
                continue;
            }
            found = true;
            result = result * 10 + value[index] - '0';
        }
        return found ? result : -1;
    }

    private static int NumberAfter(string value, string marker)
    {
        int markerIndex = value.IndexOf(marker, StringComparison.Ordinal);
        if (markerIndex < 0) return 0;
        int result = 0;
        bool found = false;
        for (int index = markerIndex + marker.Length; index < value.Length; index++)
        {
            if (!char.IsDigit(value[index]))
            {
                if (found) break;
                continue;
            }
            found = true;
            result = result * 10 + value[index] - '0';
        }
        return found ? result : 0;
    }

    public GameUnit Copy()
    {
        var copy = (GameUnit)MemberwiseClone();
        copy.skills = new List<GameSkill>(skills.Count);
        foreach (GameSkill skill in skills)
        {
            if (skill != null) copy.skills.Add(skill.Copy());
        }

        copy.equipmentSlots = new List<UnitEquipmentSlot>(equipmentSlots.Count);
        foreach (UnitEquipmentSlot slot in equipmentSlots)
        {
            copy.equipmentSlots.Add(slot?.Copy() ?? new UnitEquipmentSlot());
        }
        copy.Normalize();
        return copy;
    }

    public bool AddSkill(GameSkill skill)
    {
        if (skill == null || skill.type != SkillType.Combat)
        {
            return false;
        }

        skills ??= new List<GameSkill>();
        skills.Add(skill.Copy());
        return true;
    }
}

public static class UnitRegistry
{
    private static readonly List<GameUnit> registeredUnits = new();

    static UnitRegistry()
    {
        RegisterHumanUnits();
        RegisterElfUnits();
        RegisterDwarfUnits();
    }

    /// <summary>各单位的最大编队数量（对照 docs/units.txt「最大编队数量」字段）。</summary>
    private static readonly Dictionary<string, int> MaxFormationCounts = new()
    {
        { "human_militia", 30 },
        { "human_skirmisher", 30 },
        { "human_thug", 30 },
        { "guard_001", 25 },
        { "archer_001", 22 },
        { "human_legion_infantry", 20 },
        { "human_pikeman", 20 },
        { "human_ranger", 15 },
        { "human_musketeer", 16 },
        { "human_crusader", 14 },
        { "human_catapult", 12 },
        { "human_royal_griffin", 10 },
        { "human_priest", 10 },
        { "human_spellblade", 10 },
        { "human_shadow_assassin", 8 },
        { "human_templar_knight", 6 },
        { "human_artillery_mage", 4 },
        { "human_champion_swordsman", 6 },
        { "human_battle_angel", 2 },
        { "human_arcane_guardian", 3 },
        { "human_dragon_knight", 2 },

        // 精灵
        { "elf_scout", 30 },
        { "elf_sprite", 40 },
        { "elf_fairy", 30 },
        { "elf_young_warrior", 20 },
        { "elf_forest_wolf", 30 },
        { "elf_charm_witch", 22 },
        { "elf_centaur", 15 },
        { "elf_warrior", 16 },
        { "elf_huntress", 15 },
        { "elf_treant", 10 },
        { "elf_raven_prophet", 13 },
        { "elf_nature_spirit", 12 },
        { "elf_war_dancer", 9 },
        { "elf_elementalist", 8 },
        { "elf_stag_knight", 8 },
        { "elf_mountain_giant", 4 },
        { "elf_wind_guardian", 5 },
        { "elf_unicorn", 6 },
        { "elf_ancient_treant", 2 },
        { "elf_moon_dragon", 2 },
        { "elf_dream_guardian", 2 },

        // 矮人
        { "dwarf_miner", 25 },
        { "dwarf_probe_robot", 40 },
        { "dwarf_hound", 30 },
        { "dwarf_warrior", 20 },
        { "dwarf_gunner", 17 },
        { "dwarf_mine_cart", 18 },
        { "dwarf_spider", 14 },
        { "dwarf_cannon", 12 },
        { "dwarf_balloon", 18 },
        { "dwarf_longbeard", 12 },
        { "dwarf_demolitionist", 10 },
        { "dwarf_rune_warrior", 12 },
        { "dwarf_giant_butcher", 8 },
        { "dwarf_firework", 8 },
        { "dwarf_nanobot", 10 },
        { "dwarf_steam_tank", 5 },
        { "dwarf_hammerer", 6 },
        { "dwarf_steel_ram", 4 },
        { "dwarf_airship", 2 },
        { "dwarf_alchemy_giant", 4 },
        { "dwarf_war_mountain", 1 }
    };

    private static void RegisterHumanUnits()
    {
        Register(CreateMilitia());          // case1 武装民兵
        Register(CreateSkirmisher());       // case2 游猎散兵
        Register(CreateThug());             // case3 黑帮打手
        Register(CreateGuard());            // case4 护卫
        Register(CreateArcher());           // case5 弓箭手
        Register(CreateLegionInfantry());   // case6 军团步兵
        Register(CreatePikeman());          // case7 长枪方阵
        Register(CreateRanger());           // case8 游骑兵
        Register(CreateMusketeer());        // case9 火枪手
        Register(CreateCrusader());         // case10 十字军
        Register(CreateCatapult());         // case11 投石车
        Register(CreateRoyalGriffin());     // case12 皇家狮鹫
        Register(CreatePriest());           // case13 神圣祭司
        Register(CreateSpellblade());       // case14 魔剑士
        Register(CreateShadowAssassin());   // case15 暗影刺客
        Register(CreateTemplarKnight());    // case16 圣殿骑士
        Register(CreateArtilleryMage());    // case17 魔法炮兵
        Register(CreateChampionSwordsman()); // case18 冠军剑士
        Register(CreateBattleAngel());      // case19 战斗天使
        Register(CreateArcaneGuardian());   // case20 秘法守护者
        Register(CreateDragonKnight());     // case21 龙骑士
    }

    private static GameUnit CreateUnit(string id, string name, int rank, int health,
        AttackMethod method, AttackType attackType, int attackPower,
        int magicPower, int physicalDefense, int magicDefense, int shield, int speed,
        int physicalReduction, int magicReduction, int meleeReduction, int rangedReduction,
        int attackEfficiency, int meleeCounterCount, int meleeCounterEfficiency,
        int rangedCounterCount, int rangedCounterEfficiency, int breakthrough,
        int guardEfficiency, UnitPosition position, int attackRange,
        Color color,
        UnitRace unitRace = UnitRace.Human, int recruitCost = 0)
    {
        var unit = new GameUnit
        {
            id = id,
            displayName = name,
            rank = rank,
            race = unitRace,
            recruitmentCost = recruitCost,
            health = health,
            maxHealth = health,
            attackPower = attackPower,
            magicPower = magicPower,
            physicalDefense = physicalDefense,
            magicDefense = magicDefense,
            shield = shield,
            speed = speed,
            physicalDamageReduction = physicalReduction,
            magicDamageReduction = magicReduction,
            meleeDamageReduction = meleeReduction,
            rangedDamageReduction = rangedReduction,
            attackMethod = method,
            attackType = attackType,
            attackCount = 1,
            attackTargetCount = 1,
            attackEfficiency = attackEfficiency,
            meleeCounterCount = meleeCounterCount,
            meleeCounterTargetCount = 1,
            meleeCounterEfficiency = meleeCounterEfficiency,
            rangedCounterCount = rangedCounterCount,
            rangedCounterTargetCount = rangedCounterCount > 0 ? 1 : 0,
            rangedCounterEfficiency = rangedCounterEfficiency,
            breakthroughEfficiency = breakthrough,
            guardEfficiency = guardEfficiency,
            position = position,
            attackRange = attackRange,
            accentColor = color
        };
        unit.maxFormationCount = MaxFormationCounts.TryGetValue(id, out int maxCount)
            ? Mathf.Max(1, maxCount)
            : 1;
        unit.formationCount = unit.maxFormationCount;
        unit.Normalize();
        return unit;
    }

    // docs/units.txt 每栏依次给出满武装位阶、可用位阶范围、最低品质、满武装品质和类别。
    private static UnitEquipmentSlot Slot(int rank, int min, int max, EquipmentQuality minimum,
        EquipmentQuality baseline, params string[] categories) =>
        new UnitEquipmentSlot(UnitEquipmentSlot.CategoryType(categories[0]), rank, min, max,
            minimum, baseline, categories);

    public static IReadOnlyList<GameUnit> Units => registeredUnits;

    // 读档时按当前兵种重新取栏位限制，旧档中的已配发数量和累计加成按栏位继承。
    public static void RestoreEquipmentRules(GameUnit unit)
    {
        unit.Normalize();
        GameUnit template = registeredUnits.Find(candidate => candidate.id == unit.id);
        if (template == null) return;
        unit.skills = template.skills.ConvertAll(skill => skill.Copy());
        var saved = unit.equipmentSlots;
        unit.equipmentSlots = new List<UnitEquipmentSlot>(template.EquipmentSlotCount);
        for (int i = 0; i < template.EquipmentSlotCount; i++)
        {
            var slot = template.equipmentSlots[i].Copy();
            if (i < saved.Count && saved[i] != null)
            {
                slot.RestoreIssued(saved[i]);
                slot.NormalizeFormation(unit.formationCount);
            }
            unit.equipmentSlots.Add(slot);
        }
    }

    // 每个技能只有一条曲线，同名等级不会重复累加。数值是刚激活时的强度。
    private static void AssignFormationSkills(GameUnit unit)
    {
        void Add(string name, BattleSkillEffect effect, int value, int slot, int gate)
        {
            string requirement = slot == 0 ? "总武装度" : $"装备{slot}武装度";
            unit.skills.Add(new GameSkill($"formation_{unit.id}_{unit.skills.Count}", name, SkillType.Combat)
            {
                effect = effect, effectValue = value,
                battleTriggerTiming = effect is BattleSkillEffect.Healing or BattleSkillEffect.GroupRecovery
                    ? BattleSkillTriggerTiming.RoundEnd : BattleSkillTriggerTiming.None,
                armamentSlot = slot, armamentThreshold = gate,
                unlockDescription = $"{requirement}达到{gate}%"
            });
        }
        int weapon = Mathf.Max(1, unit.equipmentSlots.FindIndex(slot => slot.type == EquipmentType.Weapon) + 1);
        int armor = unit.equipmentSlots.FindIndex(slot => slot.type == EquipmentType.Armor || slot.type == EquipmentType.Shield) + 1;
        if (armor == 0) armor = unit.EquipmentSlotCount;
        switch (unit.id)
        {
            case "human_priest": case "elf_fairy": case "elf_nature_spirit": case "dwarf_nanobot":
                Add("战地治疗", BattleSkillEffect.Healing, 6, weapon, 35);
                break;
            case "human_battle_angel": case "elf_dream_guardian":
                Add("群体复苏", BattleSkillEffect.GroupRecovery, 10, 0, 40);
                break;
            case "human_thug": case "elf_charm_witch": case "dwarf_demolitionist":
                Add("威慑", BattleSkillEffect.MoraleDamageOnAttack, 2, weapon, 40);
                break;
            case "elf_scout": case "elf_forest_wolf": case "dwarf_hound": case "human_shadow_assassin":
                Add("猎手直觉", BattleSkillEffect.CriticalChance, 4, weapon, 40);
                break;
            case "human_militia": case "dwarf_miner": case "elf_treant": case "dwarf_steam_tank":
                Add("坚韧", BattleSkillEffect.MaxHealthPercent, 4, 0, 25);
                break;
            default:
                if (unit.attackType == AttackType.Magic)
                    Add("凝神", BattleSkillEffect.MagicPercent, 4, weapon, 40);
                else if (unit.attackMethod == AttackMethod.Ranged)
                    Add("瞄准", BattleSkillEffect.CriticalChance, 4, weapon, 40);
                else if (unit.physicalDefense >= unit.attackPower)
                    Add("结阵", BattleSkillEffect.PhysicalReduction, 4, armor, 40);
                else
                    Add("强击", BattleSkillEffect.AttackPercent, 4, weapon, 40);
                break;
        }
        if (unit.rank == 1) return;
        if (unit.skills[0].armamentSlot == 0)
            Add("护体", BattleSkillEffect.ShieldPercent, 4, armor, 70);
        else if (unit.skills[0].effect == BattleSkillEffect.Healing)
            Add("救护", BattleSkillEffect.MaxRecoveryRateBonus, 6, 0, 60);
        else if (unit.attackMethod == AttackMethod.Ranged)
            Add("要害打击", BattleSkillEffect.CriticalDamage, 12, 0, 60);
        else if (unit.race == UnitRace.Elf)
            Add("灵巧", BattleSkillEffect.RangedReduction, 4, 0, 60);
        else if (unit.race == UnitRace.Dwarf)
            Add("坚守", BattleSkillEffect.MoraleBonus, 4, 0, 60);
        else
            Add("格挡反击", BattleSkillEffect.MeleeCounterEfficiency, 6, 0, 60);
        if (unit.id is "human_dragon_knight" or "elf_moon_dragon" or "dwarf_war_mountain")
            Add("不屈", BattleSkillEffect.MagicReduction, 4, 0, 85);
    }

    public static bool Register(GameUnit unit)
    {
        if (unit == null || string.IsNullOrWhiteSpace(unit.id))
        {
            return false;
        }

        foreach (GameUnit registered in registeredUnits)
        {
            if (registered.id == unit.id)
            {
                return false;
            }
        }

        if (unit.skills.Count == 0 && unit.equipmentSlots.Count > 0) AssignFormationSkills(unit);
        unit.Normalize();
        registeredUnits.Add(unit);
        return true;
    }

    public static GameUnit CreateInstance(string unitId)
    {
        foreach (GameUnit unit in registeredUnits)
        {
            if (unit.id == unitId)
            {
                return unit.Copy();
            }
        }

        return null;
    }

    private static GameUnit CreateMilitia()
    {
        GameUnit unit = CreateUnit("human_militia", "武装民兵", 1, 80,
            AttackMethod.Melee, AttackType.Physical, 15, 0, 13, 13, 0, 5,
            0, 0, 0, 0, 100, 1, 50, 0, 0, 10, 13,
            UnitPosition.Front, 1, new Color(0.65f, 0.55f, 0.45f));
        unit.equipmentSlots = new List<UnitEquipmentSlot>
        {
            Slot(1, 1, 1, Damaged, Poor, "剑", "长矛"),
            Slot(1, 1, 1, Damaged, Poor, "帽子")
        };
        unit.recruitmentCost = 150;
        return unit;
    }

    private static GameUnit CreateSkirmisher()
    {
        GameUnit unit = CreateUnit("human_skirmisher", "游猎散兵", 1, 70,
            AttackMethod.Melee, AttackType.Physical, 16, 0, 12, 3, 0, 7,
            0, 0, 0, 0, 100, 1, 50, 0, 0, 15, 10,
            UnitPosition.Front, 1, new Color(0.55f, 0.62f, 0.45f));
        unit.equipmentSlots = new List<UnitEquipmentSlot>
        {
            Slot(1, 1, 1, Damaged, Poor, "手套"),
            Slot(1, 1, 1, Damaged, Poor, "鞋子")
        };
        unit.recruitmentCost = 130;
        return unit;
    }

    private static GameUnit CreateThug()
    {
        GameUnit unit = CreateUnit("human_thug", "黑帮打手", 1, 90,
            AttackMethod.Melee, AttackType.Physical, 20, 0, 12, 8, 0, 5,
            0, 0, 0, 0, 100, 1, 80, 0, 0, 13, 13,
            UnitPosition.Front, 1, new Color(0.5f, 0.45f, 0.5f));
        unit.equipmentSlots = new List<UnitEquipmentSlot>
        {
            Slot(1, 1, 2, Damaged, Poor, "手套", "护手"),
            Slot(1, 1, 2, Damaged, Poor, "皮甲")
        };
        unit.recruitmentCost = 160;
        return unit;
    }

    private static GameUnit CreateGuard()
    {
        GameUnit unit = CreateUnit("guard_001", "护卫", 2, 100,
            AttackMethod.Melee, AttackType.Physical, 20, 0, 20, 10, 0, 6,
            10, 0, 0, 0, 100, 1, 50, 0, 0, 5, 20,
            UnitPosition.Front, 1, new Color(0.84f, 0.66f, 0.28f));
        unit.equipmentSlots = new List<UnitEquipmentSlot>
        {
            Slot(2, 1, 2, Damaged, Poor, "长矛"),
            Slot(2, 1, 2, Damaged, Qualified, "铠甲")
        };
        unit.recruitmentCost = 300;
        return unit;
    }

    private static GameUnit CreateArcher()
    {
        GameUnit unit = CreateUnit("archer_001", "弓箭手", 2, 60,
            AttackMethod.Ranged, AttackType.Physical, 18, 0, 6, 4, 0, 6,
            0, 0, 0, 0, 100, 1, 30, 0, 0, 8, 12,
            UnitPosition.Middle, 2, new Color(0.46f, 0.67f, 0.42f));
        unit.equipmentSlots = new List<UnitEquipmentSlot>
        {
            Slot(2, 1, 2, Damaged, Fine, "弓", "弩"),
            Slot(2, 1, 2, Damaged, Poor, "护身符")
        };
        unit.recruitmentCost = 200;
        return unit;
    }

    private static GameUnit CreateLegionInfantry()
    {
        GameUnit unit = CreateUnit("human_legion_infantry", "军团步兵", 2, 120,
            AttackMethod.Melee, AttackType.Physical, 28, 0, 18, 14, 0, 5,
            5, 0, 0, 0, 100, 1, 50, 0, 0, 16, 20,
            UnitPosition.Front, 1, new Color(0.7f, 0.35f, 0.3f));
        unit.equipmentSlots = new List<UnitEquipmentSlot>
        {
            Slot(2, 2, 3, Damaged, Qualified, "剑", "长矛"),
            Slot(2, 2, 2, Damaged, Qualified, "皮甲", "铠甲"),
            Slot(2, 1, 3, Damaged, Qualified, "盾牌")
        };
        unit.recruitmentCost = 340;
        return unit;
    }

    private static GameUnit CreatePikeman()
    {
        GameUnit unit = CreateUnit("human_pikeman", "长枪方阵", 3, 180,
            AttackMethod.Melee, AttackType.Physical, 26, 0, 30, 10, 0, 4,
            0, 0, 0, 0, 100, 2, 100, 0, 0, 8, 23,
            UnitPosition.Front, 1, new Color(0.55f, 0.58f, 0.68f));
        unit.equipmentSlots = new List<UnitEquipmentSlot>
        {
            Slot(3, 2, 3, Poor, Qualified, "长矛"),
            Slot(2, 2, 3, Damaged, Poor, "护手"),
            Slot(2, 1, 3, Damaged, Poor, "药剂")
        };
        unit.recruitmentCost = 680;
        return unit;
    }

    private static GameUnit CreateRanger()
    {
        GameUnit unit = CreateUnit("human_ranger", "游骑兵", 3, 150,
            AttackMethod.Ranged, AttackType.Physical, 30, 0, 16, 10, 0, 10,
            0, 0, 0, 0, 110, 1, 50, 0, 0, 30, 15,
            UnitPosition.Middle, 3, new Color(0.48f, 0.55f, 0.35f));
        unit.equipmentSlots = new List<UnitEquipmentSlot>
        {
            Slot(3, 2, 3, Damaged, Qualified, "弓"),
            Slot(2, 2, 3, Damaged, Qualified, "战兽护甲")
        };
        unit.recruitmentCost = 560;
        return unit;
    }

    private static GameUnit CreateMusketeer()
    {
        GameUnit unit = CreateUnit("human_musketeer", "火枪手", 3, 130,
            AttackMethod.Ranged, AttackType.Physical, 34, 0, 14, 8, 0, 6,
            0, 0, 0, 0, 120, 0, 0, 0, 0, 30, 17,
            UnitPosition.Back, 2, new Color(0.4f, 0.45f, 0.5f));
        unit.equipmentSlots = new List<UnitEquipmentSlot>
        {
            Slot(3, 2, 3, Poor, Qualified, "火枪"),
            Slot(2, 2, 3, Damaged, Qualified, "皮甲"),
            Slot(1, 1, 3, Damaged, Qualified, "匕首")
        };
        unit.recruitmentCost = 520;
        return unit;
    }

    private static GameUnit CreateCrusader()
    {
        GameUnit unit = CreateUnit("human_crusader", "十字军", 4, 220,
            AttackMethod.Melee, AttackType.Physical, 38, 0, 30, 16, 0, 6,
            0, 0, 10, 0, 115, 1, 50, 0, 0, 33, 30,
            UnitPosition.Front, 1, new Color(0.75f, 0.75f, 0.75f));
        unit.equipmentSlots = new List<UnitEquipmentSlot>
        {
            Slot(3, 3, 4, Poor, Fine, "剑", "战斧"),
            Slot(3, 3, 4, Poor, Fine, "铠甲", "皮甲"),
            Slot(3, 3, 4, Poor, Fine, "战靴")
        };
        unit.recruitmentCost = 1200;
        return unit;
    }

    private static GameUnit CreateCatapult()
    {
        GameUnit unit = CreateUnit("human_catapult", "投石车", 4, 200,
            AttackMethod.Ranged, AttackType.Physical, 44, 0, 18, 18, 20, 3,
            0, 0, 0, 0, 115, 0, 0, 0, 0, 30, 23,
            UnitPosition.Back, 3, new Color(0.5f, 0.45f, 0.4f));
        unit.equipmentSlots = new List<UnitEquipmentSlot>
        {
            Slot(3, 2, 4, Damaged, Qualified, "大炮"),
            Slot(3, 2, 4, Damaged, Qualified, "装甲"),
            Slot(3, 2, 4, Damaged, Qualified, "科学部件")
        };
        unit.recruitmentCost = 1120;
        return unit;
    }

    private static GameUnit CreateRoyalGriffin()
    {
        GameUnit unit = CreateUnit("human_royal_griffin", "皇家狮鹫", 4, 240,
            AttackMethod.Melee, AttackType.Physical, 40, 8, 30, 35, 0, 14,
            0, 0, 0, 0, 120, 1, 50, 0, 0, 50, 30,
            UnitPosition.Middle, 1, new Color(0.85f, 0.8f, 0.5f));
        unit.equipmentSlots = new List<UnitEquipmentSlot>
        {
            Slot(3, 3, 4, Poor, Excellent, "战锤", "法杖"),
            Slot(3, 2, 4, Poor, Fine, "战兽爪牙"),
            Slot(3, 3, 4, Poor, Qualified, "战兽护甲")
        };
        unit.recruitmentCost = 1440;
        return unit;
    }

    private static GameUnit CreatePriest()
    {
        GameUnit unit = CreateUnit("human_priest", "神圣祭司", 5, 260,
            AttackMethod.Ranged, AttackType.Magic, 10, 48, 25, 34, 5, 5,
            0, 5, 0, 0, 120, 0, 0, 1, 50, 30, 27,
            UnitPosition.Back, 3, new Color(0.9f, 0.9f, 0.75f));
        unit.equipmentSlots = new List<UnitEquipmentSlot>
        {
            Slot(4, 3, 5, Poor, Excellent, "法杖"),
            Slot(4, 3, 5, Poor, Fine, "法袍"),
            Slot(4, 3, 5, Poor, Fine, "戒指")
        };
        unit.recruitmentCost = 2720;
        return unit;
    }

    private static GameUnit CreateSpellblade()
    {
        GameUnit unit = CreateUnit("human_spellblade", "魔剑士", 5, 300,
            AttackMethod.Melee, AttackType.Mixed, 40, 30, 36, 40, 0, 8,
            0, 0, 0, 0, 100, 1, 50, 0, 0, 45, 30,
            UnitPosition.Front, 1, new Color(0.4f, 0.55f, 0.85f));
        unit.equipmentSlots = new List<UnitEquipmentSlot>
        {
            Slot(5, 4, 6, Qualified, Excellent, "剑"),
            Slot(4, 3, 5, Poor, Fine, "强化石"),
            Slot(4, 3, 5, Poor, Fine, "头盔")
        };
        unit.recruitmentCost = 3040;
        return unit;
    }

    private static GameUnit CreateShadowAssassin()
    {
        GameUnit unit = CreateUnit("human_shadow_assassin", "暗影刺客", 5, 240,
            AttackMethod.Melee, AttackType.Physical, 50, 0, 30, 25, 0, 11,
            0, 0, 0, 0, 125, 1, 50, 0, 0, 50, 20,
            UnitPosition.Front, 1, new Color(0.25f, 0.25f, 0.3f));
        unit.equipmentSlots = new List<UnitEquipmentSlot>
        {
            Slot(4, 3, 6, Qualified, Fine, "匕首"),
            Slot(4, 4, 6, Qualified, Excellent, "鞋子"),
            Slot(4, 3, 5, Poor, Fine, "药剂"),
            Slot(4, 3, 5, Poor, Fine, "技能卷轴")
        };
        unit.recruitmentCost = 2240;
        return unit;
    }

    private static GameUnit CreateTemplarKnight()
    {
        GameUnit unit = CreateUnit("human_templar_knight", "圣殿骑士", 6, 400,
            AttackMethod.Melee, AttackType.Physical, 58, 10, 45, 26, 0, 10,
            8, 0, 0, 10, 125, 1, 70, 0, 0, 80, 60,
            UnitPosition.Middle, 1, new Color(0.85f, 0.8f, 0.6f));
        unit.equipmentSlots = new List<UnitEquipmentSlot>
        {
            Slot(5, 4, 6, Qualified, Excellent, "剑"),
            Slot(5, 4, 6, Qualified, Excellent, "长矛"),
            Slot(5, 4, 6, Qualified, Excellent, "铠甲"),
            Slot(5, 4, 6, Qualified, Excellent, "战兽护甲"),
            Slot(5, 4, 6, Qualified, Excellent, "头盔")
        };
        unit.recruitmentCost = 5440;
        return unit;
    }

    private static GameUnit CreateArtilleryMage()
    {
        GameUnit unit = CreateUnit("human_artillery_mage", "魔法炮兵", 6, 360,
            AttackMethod.Ranged, AttackType.Magic, 15, 58, 20, 36, 5, 4,
            0, 20, 0, 0, 130, 0, 0, 1, 100, 100, 60,
            UnitPosition.Back, 3, new Color(0.5f, 0.35f, 0.75f));
        unit.equipmentSlots = new List<UnitEquipmentSlot>
        {
            Slot(5, 4, 6, Qualified, Excellent, "大炮"),
            Slot(5, 4, 6, Qualified, Excellent, "强化石"),
            Slot(5, 4, 6, Qualified, Excellent, "科学部件")
        };
        unit.recruitmentCost = 5120;
        return unit;
    }

    private static GameUnit CreateChampionSwordsman()
    {
        GameUnit unit = CreateUnit("human_champion_swordsman", "冠军剑士", 6, 350,
            AttackMethod.Melee, AttackType.Physical, 62, 0, 56, 45, 50, 9,
            0, 0, 0, 0, 125, 2, 60, 0, 0, 70, 70,
            UnitPosition.Front, 1, new Color(0.6f, 0.5f, 0.85f));
        unit.equipmentSlots = new List<UnitEquipmentSlot>
        {
            Slot(5, 4, 6, Qualified, Excellent, "剑"),
            Slot(5, 4, 6, Qualified, Excellent, "手套"),
            Slot(5, 4, 6, Qualified, Excellent, "皮甲"),
            Slot(5, 4, 6, Qualified, Excellent, "鞋子")
        };
        unit.recruitmentCost = 5440;
        return unit;
    }

    private static GameUnit CreateBattleAngel()
    {
        GameUnit unit = CreateUnit("human_battle_angel", "战斗天使", 7, 1000,
            AttackMethod.Melee, AttackType.Physical, 80, 30, 80, 80, 0, 20,
            10, 10, 0, 0, 150, 1, 80, 0, 0, 300, 250,
            UnitPosition.Front, 1, new Color(0.95f, 0.9f, 0.7f));
        unit.equipmentSlots = new List<UnitEquipmentSlot>
        {
            Slot(6, 5, 7, Fine, Epic, "剑", "战锤"),
            Slot(6, 5, 7, Fine, Epic, "盾牌"),
            Slot(6, 5, 7, Fine, Epic, "铠甲"),
            Slot(6, 5, 7, Fine, Epic, "护身符")
        };
        unit.recruitmentCost = 10880;
        return unit;
    }

    private static GameUnit CreateArcaneGuardian()
    {
        GameUnit unit = CreateUnit("human_arcane_guardian", "秘法守护者", 7, 850,
            AttackMethod.Ranged, AttackType.Magic, 25, 85, 35, 70, 100, 8,
            0, 15, 0, 0, 140, 0, 0, 1, 70, 110, 90,
            UnitPosition.Back, 3, new Color(0.45f, 0.4f, 0.9f));
        unit.equipmentSlots = new List<UnitEquipmentSlot>
        {
            Slot(6, 5, 7, Fine, Epic, "法杖"),
            Slot(6, 5, 7, Fine, Epic, "技能卷轴"),
            Slot(6, 5, 7, Fine, Epic, "法袍"),
            Slot(6, 5, 7, Fine, Epic, "戒指")
        };
        unit.recruitmentCost = 10240;
        return unit;
    }

    private static GameUnit CreateDragonKnight()
    {
        GameUnit unit = CreateUnit("human_dragon_knight", "龙骑士", 7, 1200,
            AttackMethod.Melee, AttackType.Physical, 75, 20, 90, 100, 0, 12,
            5, 5, 5, 5, 145, 1, 65, 0, 0, 280, 200,
            UnitPosition.Front, 1, new Color(0.75f, 0.2f, 0.2f));
        unit.equipmentSlots = new List<UnitEquipmentSlot>
        {
            Slot(6, 5, 7, Fine, Epic, "剑", "长矛"),
            Slot(6, 4, 7, Fine, Epic, "战兽爪牙"),
            Slot(6, 4, 7, Fine, Epic, "头盔"),
            Slot(6, 4, 7, Fine, Epic, "铠甲"),
            Slot(6, 4, 7, Fine, Epic, "战靴")
        };
        unit.recruitmentCost = 12160;
        return unit;
    }

    // ==================== 精灵 ====================

    private static void RegisterElfUnits()
    {
        Register(CreateElfScout());
        Register(CreateElfSprite());
        Register(CreateElfFairy());
        Register(CreateElfYoungWarrior());
        Register(CreateElfForestWolf());
        Register(CreateElfCharmWitch());
        Register(CreateElfCentaur());
        Register(CreateElfWarrior());
        Register(CreateElfHuntress());
        Register(CreateElfTreant());
        Register(CreateElfRavenProphet());
        Register(CreateElfNatureSpirit());
        Register(CreateElfWarDancer());
        Register(CreateElfElementalist());
        Register(CreateElfStagKnight());
        Register(CreateElfMountainGiant());
        Register(CreateElfWindGuardian());
        Register(CreateElfUnicorn());
        Register(CreateElfAncientTreant());
        Register(CreateElfMoonDragon());
        Register(CreateElfDreamGuardian());
    }

    private static GameUnit CreateElfScout()
    {
        GameUnit unit = CreateRacialUnit("elf_scout", "精灵斥候", 1, UnitRace.Elf, 150,
            70, AttackMethod.Melee, AttackType.Physical, 16, 0, 12, 8, 0, 8,
            UnitPosition.Front, 1, new Color(0.45f, 0.7f, 0.4f),
            Slot(1, 1, 1, Damaged, Poor, "匕首"),
            Slot(1, 1, 1, Damaged, Poor, "鞋子"));
        return unit;
    }

    private static GameUnit CreateElfSprite()
    {
        GameUnit unit = CreateRacialUnit("elf_sprite", "小精灵", 1, UnitRace.Elf, 130,
            50, AttackMethod.Ranged, AttackType.Magic, 8, 14, 8, 10, 0, 6,
            UnitPosition.Back, 2, new Color(0.6f, 0.85f, 0.55f),
            Slot(1, 1, 1, Damaged, Poor, "强化石"));
        return unit;
    }

    private static GameUnit CreateElfFairy()
    {
        GameUnit unit = CreateRacialUnit("elf_fairy", "妖精少女", 1, UnitRace.Elf, 140,
            60, AttackMethod.Melee, AttackType.Physical, 15, 0, 10, 14, 0, 6,
            UnitPosition.Front, 1, new Color(0.7f, 0.5f, 0.8f),
            Slot(1, 1, 1, Damaged, Poor, "手套"),
            Slot(1, 1, 1, Damaged, Poor, "护身符"));
        return unit;
    }

    private static GameUnit CreateElfYoungWarrior()
    {
        GameUnit unit = CreateRacialUnit("elf_young_warrior", "精灵青年战士", 2, UnitRace.Elf, 320,
            100, AttackMethod.Ranged, AttackType.Physical, 22, 0, 14, 10, 0, 9,
            UnitPosition.Middle, 2, new Color(0.45f, 0.65f, 0.45f),
            Slot(2, 1, 3, Poor, Qualified, "弓"),
            Slot(1, 1, 2, Damaged, Qualified, "匕首"));
        return unit;
    }

    private static GameUnit CreateElfForestWolf()
    {
        GameUnit unit = CreateRacialUnit("elf_forest_wolf", "森林狼", 2, UnitRace.Elf, 300,
            90, AttackMethod.Melee, AttackType.Physical, 24, 0, 16, 8, 0, 12,
            UnitPosition.Front, 1, new Color(0.4f, 0.55f, 0.5f),
            Slot(1, 1, 2, Damaged, Qualified, "战兽爪牙"),
            Slot(1, 1, 2, Damaged, Qualified, "战兽护甲"));
        return unit;
    }

    private static GameUnit CreateElfCharmWitch()
    {
        GameUnit unit = CreateRacialUnit("elf_charm_witch", "魅惑魔女", 2, UnitRace.Elf, 300,
            80, AttackMethod.Mixed, AttackType.Magic, 12, 22, 10, 18, 0, 6,
            UnitPosition.Middle, 2, new Color(0.65f, 0.45f, 0.75f),
            Slot(1, 1, 2, Damaged, Qualified, "长矛"),
            Slot(1, 1, 2, Damaged, Qualified, "技能卷轴"));
        return unit;
    }

    private static GameUnit CreateElfCentaur()
    {
        GameUnit unit = CreateRacialUnit("elf_centaur", "半人马战士", 3, UnitRace.Elf, 680,
            160, AttackMethod.Melee, AttackType.Physical, 30, 0, 24, 12, 0, 11,
            UnitPosition.Front, 1, new Color(0.5f, 0.6f, 0.4f),
            Slot(2, 1, 3, Damaged, Qualified, "战斧", "长矛"),
            Slot(2, 1, 3, Damaged, Qualified, "鞋子"),
            Slot(2, 1, 3, Damaged, Qualified, "皮甲"));
        return unit;
    }

    private static GameUnit CreateElfWarrior()
    {
        GameUnit unit = CreateRacialUnit("elf_warrior", "精灵战士", 3, UnitRace.Elf, 600,
            140, AttackMethod.Ranged, AttackType.Physical, 32, 0, 18, 14, 0, 9,
            UnitPosition.Middle, 2, new Color(0.4f, 0.6f, 0.5f),
            Slot(3, 2, 4, Qualified, Fine, "弓"),
            Slot(2, 1, 3, Poor, Qualified, "剑"),
            Slot(2, 1, 3, Poor, Qualified, "帽子"),
            Slot(2, 1, 3, Poor, Qualified, "皮甲"));
        return unit;
    }

    private static GameUnit CreateElfHuntress()
    {
        GameUnit unit = CreateRacialUnit("elf_huntress", "女猎手", 3, UnitRace.Elf, 560,
            130, AttackMethod.Ranged, AttackType.Physical, 30, 0, 16, 12, 0, 10,
            UnitPosition.Back, 3, new Color(0.55f, 0.5f, 0.4f),
            Slot(2, 1, 3, Damaged, Qualified, "头盔"),
            Slot(2, 1, 3, Damaged, Qualified, "皮甲"),
            Slot(2, 1, 3, Damaged, Qualified, "战兽护甲"));
        return unit;
    }

    private static GameUnit CreateElfTreant()
    {
        GameUnit unit = CreateRacialUnit("elf_treant", "树精卫士", 4, UnitRace.Elf, 1440,
            240, AttackMethod.Melee, AttackType.Physical, 38, 0, 32, 20, 0, 5,
            UnitPosition.Front, 1, new Color(0.45f, 0.55f, 0.35f),
            Slot(4, 2, 5, Qualified, Fine, "护手"),
            Slot(4, 2, 5, Qualified, Fine, "装甲"));
        return unit;
    }

    private static GameUnit CreateElfRavenProphet()
    {
        GameUnit unit = CreateRacialUnit("elf_raven_prophet", "渡鸦先知", 4, UnitRace.Elf, 1280,
            200, AttackMethod.Ranged, AttackType.Magic, 10, 44, 18, 30, 0, 7,
            UnitPosition.Back, 3, new Color(0.3f, 0.4f, 0.5f),
            Slot(3, 2, 4, Poor, Fine, "法杖"),
            Slot(3, 2, 4, Poor, Fine, "法袍"),
            Slot(3, 2, 4, Poor, Fine, "戒指"));
        return unit;
    }

    private static GameUnit CreateElfNatureSpirit()
    {
        GameUnit unit = CreateRacialUnit("elf_nature_spirit", "自然之灵", 4, UnitRace.Elf, 1200,
            180, AttackMethod.Mixed, AttackType.Physical, 34, 10, 22, 26, 0, 9,
            UnitPosition.Middle, 2, new Color(0.5f, 0.7f, 0.45f),
            Slot(3, 2, 4, Poor, Fine, "战兽爪牙"),
            Slot(3, 2, 4, Poor, Fine, "护身符"),
            Slot(3, 2, 4, Poor, Fine, "药剂"));
        return unit;
    }

    private static GameUnit CreateElfWarDancer()
    {
        GameUnit unit = CreateRacialUnit("elf_war_dancer", "精灵战舞者", 5, UnitRace.Elf, 2720,
            280, AttackMethod.Melee, AttackType.Physical, 44, 0, 28, 24, 0, 13,
            UnitPosition.Front, 1, new Color(0.6f, 0.4f, 0.7f),
            Slot(4, 3, 5, Poor, Fine, "剑"),
            Slot(4, 3, 5, Poor, Fine, "帽子"),
            Slot(4, 3, 5, Poor, Fine, "鞋子"),
            Slot(4, 3, 5, Poor, Fine, "技能卷轴"));
        return unit;
    }

    private static GameUnit CreateElfElementalist()
    {
        GameUnit unit = CreateRacialUnit("elf_elementalist", "元素融合者", 5, UnitRace.Elf, 2880,
            260, AttackMethod.Mixed, AttackType.Magic, 30, 46, 26, 34, 0, 7,
            UnitPosition.Middle, 2, new Color(0.4f, 0.55f, 0.9f),
            Slot(4, 3, 5, Poor, Fine, "战斧"),
            Slot(4, 3, 5, Poor, Fine, "铠甲"),
            Slot(4, 3, 6, Qualified, Fine, "强化石"),
            Slot(4, 3, 5, Poor, Fine, "科学部件"));
        return unit;
    }

    private static GameUnit CreateElfStagKnight()
    {
        GameUnit unit = CreateRacialUnit("elf_stag_knight", "巨鹿骑士", 5, UnitRace.Elf, 2880,
            300, AttackMethod.Melee, AttackType.Physical, 46, 0, 30, 22, 0, 11,
            UnitPosition.Front, 1, new Color(0.7f, 0.65f, 0.4f),
            Slot(4, 3, 5, Poor, Fine, "长矛"),
            Slot(4, 3, 5, Poor, Fine, "头盔"),
            Slot(4, 3, 5, Poor, Fine, "盾牌"),
            Slot(4, 3, 6, Qualified, Fine, "护身符"));
        return unit;
    }

    private static GameUnit CreateElfMountainGiant()
    {
        GameUnit unit = CreateRacialUnit("elf_mountain_giant", "山岭巨人", 6, UnitRace.Elf, 5760,
            420, AttackMethod.Melee, AttackType.Physical, 56, 0, 46, 30, 0, 5,
            UnitPosition.Front, 1, new Color(0.55f, 0.5f, 0.45f),
            Slot(5, 4, 6, Qualified, Excellent, "战锤"),
            Slot(5, 4, 6, Qualified, Excellent, "装甲"),
            Slot(5, 4, 6, Qualified, Excellent, "强化石"));
        return unit;
    }

    private static GameUnit CreateElfWindGuardian()
    {
        GameUnit unit = CreateRacialUnit("elf_wind_guardian", "逐风守护者", 6, UnitRace.Elf, 5440,
            380, AttackMethod.Mixed, AttackType.Physical, 52, 10, 34, 36, 0, 14,
            UnitPosition.Middle, 2, new Color(0.55f, 0.75f, 0.6f),
            Slot(5, 4, 6, Qualified, Excellent, "剑"),
            Slot(5, 4, 6, Qualified, Excellent, "手套"),
            Slot(5, 4, 6, Qualified, Excellent, "帽子"),
            Slot(5, 4, 6, Qualified, Excellent, "皮甲"));
        return unit;
    }

    private static GameUnit CreateElfUnicorn()
    {
        GameUnit unit = CreateRacialUnit("elf_unicorn", "独角神兽", 6, UnitRace.Elf, 5120,
            360, AttackMethod.Melee, AttackType.Physical, 54, 0, 32, 44, 0, 13,
            UnitPosition.Middle, 1, new Color(0.9f, 0.9f, 0.95f),
            Slot(5, 4, 6, Qualified, Excellent, "战兽爪牙"),
            Slot(5, 4, 6, Qualified, Excellent, "战兽护甲"),
            Slot(5, 4, 6, Qualified, Excellent, "鞋子"),
            Slot(5, 4, 6, Qualified, Excellent, "护身符"));
        return unit;
    }

    private static GameUnit CreateElfAncientTreant()
    {
        GameUnit unit = CreateRacialUnit("elf_ancient_treant", "远古树灵", 7, UnitRace.Elf, 10240,
            950, AttackMethod.Melee, AttackType.Physical, 76, 0, 80, 60, 0, 5,
            UnitPosition.Front, 1, new Color(0.4f, 0.5f, 0.3f),
            Slot(6, 5, 7, Fine, Epic, "战锤"),
            Slot(6, 5, 7, Fine, Epic, "装甲"),
            Slot(6, 5, 7, Fine, Epic, "戒指"),
            Slot(6, 5, 7, Fine, Epic, "技能卷轴"));
        return unit;
    }

    private static GameUnit CreateElfMoonDragon()
    {
        GameUnit unit = CreateRacialUnit("elf_moon_dragon", "月龙", 7, UnitRace.Elf, 11520,
            1100, AttackMethod.Mixed, AttackType.Magic, 60, 50, 60, 80, 0, 12,
            UnitPosition.Front, 1, new Color(0.7f, 0.8f, 0.9f),
            Slot(6, 5, 7, Fine, Epic, "战兽爪牙"),
            Slot(6, 5, 7, Fine, Epic, "战兽护甲"),
            Slot(6, 5, 7, Fine, Epic, "护身符"),
            Slot(6, 5, 7, Fine, Epic, "护手"));
        return unit;
    }

    private static GameUnit CreateElfDreamGuardian()
    {
        GameUnit unit = CreateRacialUnit("elf_dream_guardian", "梦境守护者", 7, UnitRace.Elf, 10880,
            1000, AttackMethod.Ranged, AttackType.Magic, 20, 84, 50, 90, 0, 8,
            UnitPosition.Back, 3, new Color(0.6f, 0.6f, 0.95f),
            Slot(6, 5, 7, Fine, Epic, "法杖"),
            Slot(6, 5, 7, Fine, Epic, "法袍"),
            Slot(6, 5, 7, Fine, Epic, "帽子"),
            Slot(6, 5, 7, Fine, Epic, "戒指"));
        return unit;
    }

    // ==================== 矮人 ====================

    private static void RegisterDwarfUnits()
    {
        Register(CreateDwarfMiner());
        Register(CreateDwarfProbeRobot());
        Register(CreateDwarfHound());
        Register(CreateDwarfWarrior());
        Register(CreateDwarfGunner());
        Register(CreateDwarfMineCart());
        Register(CreateDwarfSpider());
        Register(CreateDwarfCannon());
        Register(CreateDwarfBalloon());
        Register(CreateDwarfLongbeard());
        Register(CreateDwarfDemolitionist());
        Register(CreateDwarfRuneWarrior());
        Register(CreateDwarfGiantButcher());
        Register(CreateDwarfFirework());
        Register(CreateDwarfNanobot());
        Register(CreateDwarfSteamTank());
        Register(CreateDwarfHammerer());
        Register(CreateDwarfSteelRam());
        Register(CreateDwarfAirship());
        Register(CreateDwarfAlchemyGiant());
        Register(CreateDwarfWarMountain());
    }

    private static GameUnit CreateDwarfMiner()
    {
        GameUnit unit = CreateRacialUnit("dwarf_miner", "矮人矿工", 1, UnitRace.Dwarf, 180,
            90, AttackMethod.Melee, AttackType.Physical, 18, 0, 16, 8, 0, 4,
            UnitPosition.Front, 1, new Color(0.6f, 0.5f, 0.35f),
            Slot(1, 1, 2, Damaged, Poor, "战斧"),
            Slot(1, 1, 2, Damaged, Poor, "头盔"));
        return unit;
    }

    private static GameUnit CreateDwarfProbeRobot()
    {
        GameUnit unit = CreateRacialUnit("dwarf_probe_robot", "探矿机器人", 1, UnitRace.Dwarf, 160,
            70, AttackMethod.Ranged, AttackType.Physical, 14, 0, 14, 10, 0, 6,
            UnitPosition.Back, 2, new Color(0.55f, 0.55f, 0.6f),
            Slot(1, 1, 2, Damaged, Poor, "护手"),
            Slot(1, 1, 2, Damaged, Poor, "科学部件"));
        return unit;
    }

    private static GameUnit CreateDwarfHound()
    {
        GameUnit unit = CreateRacialUnit("dwarf_hound", "狩猎狗狗", 1, UnitRace.Dwarf, 160,
            80, AttackMethod.Melee, AttackType.Physical, 17, 0, 12, 6, 0, 9,
            UnitPosition.Front, 1, new Color(0.5f, 0.45f, 0.3f),
            Slot(1, 1, 2, Damaged, Poor, "战兽爪牙"),
            Slot(1, 1, 2, Damaged, Poor, "战兽护甲"));
        return unit;
    }

    private static GameUnit CreateDwarfWarrior()
    {
        GameUnit unit = CreateRacialUnit("dwarf_warrior", "矮人战士", 2, UnitRace.Dwarf, 400,
            130, AttackMethod.Melee, AttackType.Physical, 26, 0, 24, 12, 0, 5,
            UnitPosition.Front, 1, new Color(0.55f, 0.4f, 0.3f),
            Slot(1, 1, 3, Damaged, Qualified, "战斧"),
            Slot(1, 1, 3, Damaged, Qualified, "铠甲"));
        return unit;
    }

    private static GameUnit CreateDwarfGunner()
    {
        GameUnit unit = CreateRacialUnit("dwarf_gunner", "矮人火力专家", 2, UnitRace.Dwarf, 340,
            100, AttackMethod.Ranged, AttackType.Physical, 30, 0, 14, 10, 0, 5,
            UnitPosition.Back, 3, new Color(0.5f, 0.45f, 0.4f),
            Slot(1, 1, 3, Damaged, Qualified, "弩", "火枪"),
            Slot(1, 1, 3, Damaged, Qualified, "帽子"));
        return unit;
    }

    private static GameUnit CreateDwarfMineCart()
    {
        GameUnit unit = CreateRacialUnit("dwarf_mine_cart", "矮人战斗矿车", 2, UnitRace.Dwarf, 440,
            140, AttackMethod.Melee, AttackType.Physical, 28, 0, 28, 14, 0, 6,
            UnitPosition.Front, 1, new Color(0.5f, 0.5f, 0.45f),
            Slot(1, 1, 3, Damaged, Qualified, "长矛"),
            Slot(1, 1, 3, Damaged, Qualified, "装甲"),
            Slot(1, 1, 3, Damaged, Qualified, "盾牌"));
        return unit;
    }

    private static GameUnit CreateDwarfSpider()
    {
        GameUnit unit = CreateRacialUnit("dwarf_spider", "机器八爪蜘蛛", 3, UnitRace.Dwarf, 720,
            180, AttackMethod.Ranged, AttackType.Physical, 32, 0, 22, 18, 0, 8,
            UnitPosition.Middle, 2, new Color(0.45f, 0.5f, 0.55f),
            Slot(2, 1, 4, Damaged, Qualified, "火枪"),
            Slot(2, 1, 4, Damaged, Qualified, "战靴"),
            Slot(2, 1, 4, Damaged, Qualified, "科学部件"));
        return unit;
    }

    private static GameUnit CreateDwarfCannon()
    {
        GameUnit unit = CreateRacialUnit("dwarf_cannon", "矮人加农炮", 3, UnitRace.Dwarf, 800,
            200, AttackMethod.Ranged, AttackType.Physical, 42, 0, 20, 16, 0, 3,
            UnitPosition.Back, 3, new Color(0.4f, 0.42f, 0.45f),
            Slot(2, 1, 4, Damaged, Qualified, "大炮"),
            Slot(2, 1, 4, Damaged, Qualified, "装甲"),
            Slot(2, 1, 4, Damaged, Qualified, "科学部件"));
        return unit;
    }

    private static GameUnit CreateDwarfBalloon()
    {
        GameUnit unit = CreateRacialUnit("dwarf_balloon", "飞天热气球", 3, UnitRace.Dwarf, 680,
            160, AttackMethod.Ranged, AttackType.Physical, 30, 0, 16, 20, 0, 7,
            UnitPosition.Back, 3, new Color(0.6f, 0.55f, 0.5f),
            Slot(2, 1, 4, Damaged, Qualified, "帽子"),
            Slot(2, 1, 4, Damaged, Qualified, "强化石"),
            Slot(2, 1, 4, Damaged, Qualified, "科学部件"));
        return unit;
    }

    private static GameUnit CreateDwarfLongbeard()
    {
        GameUnit unit = CreateRacialUnit("dwarf_longbeard", "矮人长须战士", 4, UnitRace.Dwarf, 1520,
            260, AttackMethod.Melee, AttackType.Physical, 40, 0, 36, 20, 0, 5,
            UnitPosition.Front, 1, new Color(0.55f, 0.45f, 0.35f),
            Slot(3, 2, 5, Poor, Fine, "战斧"),
            Slot(3, 2, 5, Poor, Fine, "头盔"),
            Slot(3, 2, 5, Poor, Fine, "铠甲"));
        return unit;
    }

    private static GameUnit CreateDwarfDemolitionist()
    {
        GameUnit unit = CreateRacialUnit("dwarf_demolitionist", "矮人爆破大师", 4, UnitRace.Dwarf, 1360,
            220, AttackMethod.Ranged, AttackType.Physical, 46, 0, 22, 18, 0, 5,
            UnitPosition.Back, 3, new Color(0.55f, 0.4f, 0.3f),
            Slot(3, 2, 5, Poor, Fine, "大炮"),
            Slot(3, 2, 5, Poor, Fine, "头盔"),
            Slot(3, 2, 5, Poor, Fine, "技能卷轴"));
        return unit;
    }

    private static GameUnit CreateDwarfRuneWarrior()
    {
        GameUnit unit = CreateRacialUnit("dwarf_rune_warrior", "矮人符文战士", 4, UnitRace.Dwarf, 1520,
            240, AttackMethod.Mixed, AttackType.Physical, 40, 16, 30, 30, 0, 5,
            UnitPosition.Front, 1, new Color(0.45f, 0.5f, 0.65f),
            Slot(3, 2, 5, Poor, Fine, "剑", "战斧"),
            Slot(3, 2, 5, Poor, Fine, "战靴"),
            Slot(3, 2, 5, Poor, Fine, "护身符"),
            Slot(3, 2, 5, Poor, Fine, "技能卷轴"));
        return unit;
    }

    private static GameUnit CreateDwarfGiantButcher()
    {
        GameUnit unit = CreateRacialUnit("dwarf_giant_butcher", "巨人屠夫", 5, UnitRace.Dwarf, 3040,
            320, AttackMethod.Melee, AttackType.Physical, 50, 0, 36, 20, 0, 6,
            UnitPosition.Front, 1, new Color(0.6f, 0.35f, 0.3f),
            Slot(5, 3, 6, Qualified, Excellent, "战斧"),
            Slot(4, 3, 6, Poor, Fine, "鞋子"),
            Slot(4, 3, 6, Poor, Fine, "药剂"));
        return unit;
    }

    private static GameUnit CreateDwarfFirework()
    {
        GameUnit unit = CreateRacialUnit("dwarf_firework", "矮人烟花炮", 5, UnitRace.Dwarf, 2720,
            280, AttackMethod.Ranged, AttackType.Physical, 48, 0, 26, 20, 0, 5,
            UnitPosition.Back, 3, new Color(0.7f, 0.5f, 0.3f),
            Slot(4, 3, 6, Poor, Fine, "大炮"),
            Slot(4, 3, 6, Poor, Fine, "大炮"),
            Slot(4, 3, 6, Poor, Fine, "皮甲"),
            Slot(4, 3, 6, Poor, Fine, "科学部件"));
        return unit;
    }

    private static GameUnit CreateDwarfNanobot()
    {
        GameUnit unit = CreateRacialUnit("dwarf_nanobot", "修理纳米机器人", 5, UnitRace.Dwarf, 2720,
            260, AttackMethod.Melee, AttackType.Physical, 44, 0, 30, 26, 0, 8,
            UnitPosition.Middle, 1, new Color(0.4f, 0.6f, 0.6f),
            Slot(4, 3, 6, Poor, Fine, "战兽爪牙"),
            Slot(4, 3, 6, Poor, Fine, "护手"),
            Slot(4, 3, 6, Poor, Fine, "科学部件"),
            Slot(4, 3, 6, Poor, Fine, "科学部件"));
        return unit;
    }

    private static GameUnit CreateDwarfSteamTank()
    {
        GameUnit unit = CreateRacialUnit("dwarf_steam_tank", "蒸汽坦克", 6, UnitRace.Dwarf, 5760,
            420, AttackMethod.Ranged, AttackType.Physical, 54, 0, 46, 28, 0, 4,
            UnitPosition.Back, 3, new Color(0.45f, 0.45f, 0.5f),
            Slot(5, 4, 7, Qualified, Excellent, "大炮"),
            Slot(5, 4, 7, Qualified, Excellent, "火枪"),
            Slot(5, 4, 7, Qualified, Excellent, "装甲"),
            Slot(5, 4, 7, Qualified, Excellent, "科学部件"));
        return unit;
    }

    private static GameUnit CreateDwarfHammerer()
    {
        GameUnit unit = CreateRacialUnit("dwarf_hammerer", "矮人铸锤者", 6, UnitRace.Dwarf, 5760,
            400, AttackMethod.Melee, AttackType.Physical, 58, 0, 44, 30, 0, 5,
            UnitPosition.Front, 1, new Color(0.5f, 0.45f, 0.4f),
            Slot(5, 4, 7, Qualified, Excellent, "战锤"),
            Slot(5, 4, 7, Qualified, Excellent, "铠甲"),
            Slot(5, 4, 7, Qualified, Excellent, "盾牌"),
            Slot(5, 4, 7, Qualified, Excellent, "强化石"));
        return unit;
    }

    private static GameUnit CreateDwarfSteelRam()
    {
        GameUnit unit = CreateRacialUnit("dwarf_steel_ram", "矮人钢羊骑兵", 6, UnitRace.Dwarf, 5440,
            380, AttackMethod.Melee, AttackType.Physical, 60, 0, 40, 26, 0, 9,
            UnitPosition.Middle, 1, new Color(0.55f, 0.5f, 0.45f),
            Slot(5, 4, 7, Qualified, Excellent, "战锤"),
            Slot(5, 4, 7, Qualified, Excellent, "战兽护甲"),
            Slot(5, 4, 7, Qualified, Excellent, "头盔"),
            Slot(5, 4, 7, Qualified, Excellent, "战靴"));
        return unit;
    }

    private static GameUnit CreateDwarfAirship()
    {
        GameUnit unit = CreateRacialUnit("dwarf_airship", "雷霆空艇", 7, UnitRace.Dwarf, 10240,
            1000, AttackMethod.Ranged, AttackType.Physical, 72, 0, 60, 50, 0, 6,
            UnitPosition.Back, 3, new Color(0.5f, 0.55f, 0.7f),
            Slot(6, 5, 7, Fine, Epic, "大炮"),
            Slot(6, 5, 7, Fine, Epic, "火枪"),
            Slot(6, 5, 7, Fine, Epic, "科学部件"),
            Slot(6, 5, 7, Fine, Epic, "科学部件"));
        return unit;
    }

    private static GameUnit CreateDwarfAlchemyGiant()
    {
        GameUnit unit = CreateRacialUnit("dwarf_alchemy_giant", "混沌炼金巨怪", 7, UnitRace.Dwarf, 11520,
            1100, AttackMethod.Mixed, AttackType.Physical, 70, 30, 66, 56, 0, 5,
            UnitPosition.Front, 1, new Color(0.55f, 0.5f, 0.6f),
            Slot(6, 5, 7, Fine, Epic, "剑", "战斧"),
            Slot(6, 5, 7, Fine, Epic, "强化石"),
            Slot(6, 5, 7, Fine, Epic, "强化石"),
            Slot(6, 5, 7, Fine, Epic, "护身符"));
        return unit;
    }

    private static GameUnit CreateDwarfWarMountain()
    {
        GameUnit unit = CreateRacialUnit("dwarf_war_mountain", "战争山脉", 7, UnitRace.Dwarf, 16000,
            1600, AttackMethod.Mixed, AttackType.Physical, 78, 20, 80, 60, 0, 3,
            UnitPosition.Front, 1, new Color(0.45f, 0.42f, 0.4f),
            Slot(6, 5, 7, Fine, Epic, "大炮"),
            Slot(6, 5, 7, Fine, Epic, "战斧"),
            Slot(6, 5, 7, Fine, Epic, "装甲"),
            Slot(6, 5, 7, Fine, Epic, "装甲"),
            Slot(6, 5, 7, Fine, Epic, "科学部件"));
        return unit;
    }

    private static GameUnit CreateRacialUnit(string id, string name, int rank, UnitRace race,
        int cost, int health, AttackMethod method, AttackType attackType,
        int attackPower, int magicPower, int physicalDefense, int magicDefense,
        int shield, int speed, UnitPosition position, int attackRange,
        Color color, params UnitEquipmentSlot[] slots)
    {
        GameUnit unit = CreateUnit(id, name, rank, health, method, attackType,
            attackPower, magicPower, physicalDefense, magicDefense, shield, speed,
            0, 0, 0, 0, 100, 1, 50, 0, 0, 0, 100,
            position, attackRange, color,
            race, cost);
        unit.equipmentSlots = new List<UnitEquipmentSlot>(slots);
        return unit;
    }
}

public sealed class PartySystem
{
    private readonly List<GameUnit> members = new();

    public IReadOnlyList<GameUnit> Members => members;
    public int SelectedIndex { get; private set; }
    public GameUnit SelectedUnit => members.Count == 0 ? null : members[SelectedIndex];

    public int AliveCount
    {
        get
        {
            int count = 0;
            foreach (GameUnit member in members)
            {
                if (member != null && member.formationCount > 0) count++;
            }

            return count;
        }
    }

    public PartySystem(bool includeStartingUnits = true)
    {
        if (!includeStartingUnits) return;
        // 初始战队：人类 1-7 阶兵种各一队（满编），每阶从三种类型中选取一个
        string[] initialUnitIds =
        {
            "human_militia",            // 1阶：武装民兵（近战）
            "archer_001",               // 2阶：弓箭手（远程）
            "human_pikeman",            // 3阶：长枪方阵（近战防御）
            "human_royal_griffin",      // 4阶：皇家狮鹫（近战）
            "human_priest",             // 5阶：神圣祭司（魔法治疗）
            "human_artillery_mage",     // 6阶：魔法炮兵（魔法远程）
            "human_battle_angel"        // 7阶：战斗天使（近战）
        };

        foreach (string unitId in initialUnitIds)
        {
            GameUnit unit = UnitRegistry.CreateInstance(unitId);
            if (unit != null)
            {
                unit.formationCount = Mathf.Max(1, unit.maxFormationCount);
                unit.injuredCount = 0;
                members.Add(unit);
            }
        }
    }

    public bool Select(int index)
    {
        if (index < 0 || index >= members.Count || SelectedIndex == index)
        {
            return false;
        }

        SelectedIndex = index;
        return true;
    }

    // 每个普通编队单独占用一个名额，调配时保留原有兵力、伤兵和装备。
    public bool AddUnit(GameUnit unit)
    {
        if (unit == null || members.Contains(unit)) return false;
        unit.PlayerFormationKey ??= Guid.NewGuid().ToString("N");
        members.Add(unit);
        return true;
    }

    internal bool Remove(GameUnit unit)
    {
        int index = members.IndexOf(unit);
        if (index < 0) return false;
        members.RemoveAt(index);
        if (SelectedIndex > index) SelectedIndex--;
        else if (SelectedIndex == index) SelectedIndex = Mathf.Max(0, members.Count - 1);
        return true;
    }
}
