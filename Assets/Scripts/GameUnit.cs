using System;
using System.Collections.Generic;
using UnityEngine;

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
    Ranged
}

public enum AttackType
{
    Physical,
    Magic
}

internal static class AttackRules
{
    // 旧档中数值 2 对应已取消的混合方式或类型。注册兵种读档时再以模板为准。
    public static void Normalize(ref AttackMethod method, ref AttackType type, int range, int attack, int magic)
    {
        if (method != AttackMethod.Melee && method != AttackMethod.Ranged)
            method = range > 1 ? AttackMethod.Ranged : AttackMethod.Melee;
        if (type != AttackType.Physical && type != AttackType.Magic)
            type = magic > attack ? AttackType.Magic : AttackType.Physical;
    }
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
public sealed partial class UnitEquipmentSlot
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
    // 按武装贡献和精炼进度合计，保留各组增量，不保存已消耗的物品实例。
    [Serializable]
    private sealed class RefiningGroup
    {
        public float quantity, initial, bonus;
        public EquipmentCombatStats original;
        [System.Runtime.Serialization.OptionalField] public EquipmentCombatStats runes;
        [System.Runtime.Serialization.OptionalField] public int rate;
        [System.Runtime.Serialization.OptionalField] public long wear;

        public void Resize(int count)
        {
            if (quantity != count && count > 0 && quantity > 0)
            {
                original = original.Scaled(count / quantity);
                runes = runes.Scaled(count / quantity);
            }
            quantity = count;
        }

        public RefiningGroup Copy() => new() { quantity = quantity, initial = initial,
            bonus = bonus, original = original.Copy(), runes = runes?.Copy(), rate = rate, wear = wear };
    }
    [System.Runtime.Serialization.OptionalField] private List<RefiningGroup> refining;
    [System.Runtime.Serialization.OptionalField] private bool currentEfficiency = true;

    internal void RestoreEfficiency()
    {
        if (currentEfficiency) return;
        currentEfficiency = true;
        if (equippedQuantity <= 0) return;
        if (equippedItem != null)
        {
            equippedItem.RestoreEfficiency();
            equippedCombatStatTotal = equippedItem.CombatStats.Scaled(equippedQuantity);
            return;
        }
        // 普通兵编队只保存汇总，不能还原单件装备或旧符文名称。
        EnsureRefiningGroups();
        foreach (var group in refining)
        {
            group.original.attackEfficiency *= 4;
            group.original.guardEfficiency *= 10;
            group.original.breakthroughEfficiency *= 10;
            if (group.runes != null) group.runes.attackEfficiency *= 2;
        }
        Recount(equippedQuantity);
    }

    public EquipmentItem equippedItem;
    public EquipmentItem ActiveItem => equippedItem?.isBroken == false ? equippedItem : null;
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
        item.rank, item.quality, rank, fullArmamentQuality) + item.traits.Armament;

    // 英雄装备可以取回。换装时重新计算，避免沿用上一件的加成。
    internal void SetHeroItem(EquipmentItem item)
    {
        equippedItem = item;
        equippedQuantity = item == null ? 0 : 1;
        equippedArmamentTotal = armamentPercent = ActiveItem == null ? 0f : Contribution(item);
        equippedCombatStatTotal = item?.CombatStats ?? new EquipmentCombatStats();
    }

    internal bool RollHeroBreakage(int rounds, double roll)
    {
        var item = ActiveItem;
        if (item == null || rounds <= 0 || roll >= Math.Min(1d, Mathf.RoundToInt(item.BreakageRate * 10000) * (double)rounds / 50000)) return false;
        item.isBroken = true;
        SetHeroItem(item);
        return true;
    }

    public bool SetEquipmentStack(EquipmentItem item, int quantity, int unitCount)
    {
        if (unitCount != 1 || quantity != 1 || !Accepts(item) || item.isBroken) return false;
        SetHeroItem(item);
        return true;
    }

    public int AddEquipmentStack(EquipmentItem item, int quantity, int unitCount)
    {
        int added = Mathf.Min(quantity, Remaining(unitCount));
        if (added <= 0 || !Accepts(item) || item.isBroken) return 0;
        EnsureRefiningGroups();
        float contribution = Contribution(item);
        int rate = Mathf.RoundToInt(item.BreakageRate * 10000);
        var group = refining.Find(g => g.initial == contribution && g.bonus == 0 && g.rate == rate);
        if (group == null)
        {
            group = new RefiningGroup { initial = contribution, rate = rate,
                original = new EquipmentCombatStats(), runes = new EquipmentCombatStats() };
            refining.Add(group);
        }
        group.quantity += added;
        var runes = item.RuneCombatStats;
        runes.Add(item.ResonanceCombatStats);
        group.runes.Add(runes, added);
        var original = item.CombatStats;
        original.Add(runes, -1);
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
        if (refining == null)
        {
            refining = new List<RefiningGroup>();
            if (equippedQuantity > 0)
                refining.Add(new RefiningGroup { quantity = equippedQuantity,
                    initial = equippedArmamentTotal / equippedQuantity,
                    original = equippedCombatStatTotal?.Copy() ?? new EquipmentCombatStats() });
        }
        if (refining.Count == 0 || refining[0].rate > 0) return;

        // 旧档没有破损率，无法从武装度反推品质。按合格处理，保留已有汇总。
        var unassigned = equippedCombatStatTotal.Copy();
        foreach (var g in refining) unassigned.Add(g.original, -1);
        int remaining = equippedQuantity;
        float cumulative = 0;
        foreach (var g in refining)
        {
            g.rate = Mathf.RoundToInt(EquipmentQualityRules.BreakageRate(EquipmentQuality.Qualified) * 10000);
            cumulative += g.quantity;
            g.quantity = Mathf.Clamp(Mathf.RoundToInt(cumulative) - (equippedQuantity - remaining), 0, remaining);
            g.runes = remaining > 0 ? unassigned.Scaled(g.quantity / remaining) : new EquipmentCombatStats();
            unassigned.Add(g.runes, -1);
            remaining -= (int)g.quantity;
        }
        refining.RemoveAll(g => g.quantity <= 0);
    }

    private void Recount(int unitCount)
    {
        equippedArmamentTotal = 0;
        equippedCombatStatTotal = new EquipmentCombatStats();
        equippedQuantity = 0;
        long carry = 0;
        foreach (var g in refining)
        {
            if (g.quantity <= 0) { carry += g.wear; continue; }
            equippedQuantity += (int)g.quantity;
            equippedArmamentTotal += (g.initial + g.bonus) * g.quantity;
            equippedCombatStatTotal.Add(g.original);
            equippedCombatStatTotal.Add(g.runes);
        }
        refining.RemoveAll(g => g.quantity <= 0);
        if (refining.Count > 0) refining[0].wear += carry;
        armamentPercent = unitCount > 0 ? equippedArmamentTotal / unitCount : 0;
    }

    // 每件对应 5 回合 × 10000 个基点。整场按开战时的件数计算，余数在本栏跨场累计。
    internal int ApplyWear(int rounds, int unitCount)
    {
        if (rounds <= 0 || equippedQuantity == 0 || equippedItem != null) return 0;
        EnsureRefiningGroups();
        const long perItem = 50000;
        long sum = 0;
        foreach (var g in refining)
        {
            g.wear += Math.Min(perItem, (long)g.rate * rounds) * (int)g.quantity;
            sum += g.wear;
        }
        int lost = (int)Math.Min(equippedQuantity, sum / perItem);
        if (lost <= 0) return 0;

        // 混装时先扣累计损耗最大的组，计入取整差值，防止低破损率装备被等比例扣除。
        var losses = new int[refining.Count];
        for (int i = 0; i < lost; i++)
        {
            int target = -1;
            for (int j = 0; j < refining.Count; j++)
            {
                var g = refining[j];
                if (g.quantity > losses[j] && (target < 0 || g.wear > refining[target].wear)) target = j;
            }
            refining[target].wear -= perItem;
            losses[target]++;
        }
        for (int j = 0; j < refining.Count; j++)
            if (losses[j] > 0) refining[j].Resize((int)refining[j].quantity - losses[j]);
        Recount(unitCount);
        return lost;
    }

    public float RefinementGain(int count, bool apply = false)
    {
        if (count <= 0 || equippedQuantity <= 0) return 0;
        EnsureRefiningGroups();
        float gain = 0;
        foreach (var group in refining)
        {
            const float delta = 30f;
            gain += delta * group.quantity;
            if (apply) group.bonus += delta;
        }
        if (apply)
        {
            equippedArmamentTotal += gain;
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
            EnsureRefiningGroups();
            int before = 0, after = 0;
            foreach (var group in refining)
            {
                before += (int)group.quantity;
                int kept = Mathf.RoundToInt(before * (float)Mathf.Max(0, unitCount) / equippedQuantity);
                group.Resize(kept - after);
                after = kept;
            }
            Recount(unitCount);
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
        if (equippedQuantity <= 0 || (saved.rank == rank && saved.fullArmamentQuality == fullArmamentQuality))
            return;

        // 旧档未保存原物品，按贡献组平移基准，保留已精炼的增量。
        EnsureRefiningGroups();
        int steps = saved.rank - rank + (int)saved.fullArmamentQuality - (int)fullArmamentQuality;
        equippedArmamentTotal = 0;
        foreach (var group in refining)
        {
            group.initial = Mathf.Max(0f, group.initial + steps * EquipmentQualityRules.ArmamentStep);
            equippedArmamentTotal += group.quantity * (group.initial + group.bonus);
        }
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
    internal bool OnLoan => PlayerFormationKey?.StartsWith("loan:",StringComparison.Ordinal) == true;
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
    public int meleeCounterEfficiency = 50;
    public int rangedCounterCount = 0;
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
        AttackRules.Normalize(ref attackMethod, ref attackType, attackRange, attackPower, magicPower);
        if (equipmentSlots != null)
            foreach (var slot in equipmentSlots) slot?.RestoreEfficiency();
        UnitRegistry.RefreshFormationLimit(this);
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
    [NonSerialized] internal int restoredFormationLimit;
    public int recruitmentCost;      // 单个单位招募价格（未设置时按位阶自动推导）
    public bool isInjured;
    public Color accentColor;
    public List<GameSkill> skills = new();
    public List<UnitEquipmentSlot> equipmentSlots = new();

    public bool IsAlive => health > 0;
    public bool IsInjured => isInjured;
    public int CombatPower => EstimateFormationPower(1);

    public int EstimateFormationPower(int count, int sameTypeCount = 0)
    {
        if (count <= 0 || !IsAlive || IsInjured) return 0;
        return BattleActor.FromUnitStack(this, BattleTeam.Left, 0, count).EstimateCombatPower(sameTypeCount);
    }

    // 地图、出征预览和 NPC 决策均按实际参战的同兵种总数估算。
    internal static long EstimateGroupPower(IReadOnlyList<GameUnit> units)
    {
        if (units.Count == 0) return 0;
        var counts = new Dictionary<string, int>();
        foreach (var u in units)
        {
            if (!u.IsAlive || u.IsInjured || u.formationCount <= 0 || string.IsNullOrEmpty(u.id)) continue;
            counts.TryGetValue(u.id, out int count);
            counts[u.id] = count + u.formationCount;
        }
        long power = 0;
        foreach (var u in units)
        {
            int count = 0;
            if (!string.IsNullOrEmpty(u.id)) counts.TryGetValue(u.id, out count);
            power += u.EstimateFormationPower(u.formationCount, count);
        }
        return power;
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
        return result.ResolveHealth(maxHealth, count);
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
        _ => attackMethod.ToString()
    };
    public string AttackTypeLabel => attackType switch
    {
        AttackType.Physical => "物理",
        AttackType.Magic => "魔法",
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
        AttackRules.Normalize(ref attackMethod, ref attackType, attackRange, attackPower, magicPower);
        // 读档时保留旧编队超额士兵和伤员。阵亡造成的空缺只能补到新版上限。
        if (restoredFormationLimit > 0)
            maxFormationCount = Mathf.Max(restoredFormationLimit, TotalUnitCount);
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
        int current = SkillValue(skill);
        int full = FullSkillValue(skill);
        string value = current < full ? $"{current}→{full}" : current.ToString();
        if (skill.armamentExtraValue > 0 && current < full + skill.armamentExtraValue)
            value += $"→{full + skill.armamentExtraValue}";
        string kind = skill.FormationActive ? $"主动 {skill.FormationChance}% · 冷却{skill.FormationCooldown}回合 · " : "被动 · ";
        return kind + (skill.effect switch
        {
            BattleSkillEffect.FormationStrike => $"首次打击伤害 +{value}%",
            BattleSkillEffect.FormationAim => $"首次打击暴击率 +{value}个百分点",
            BattleSkillEffect.FormationArc => $"溅射另一目标 {value}%伤害，单目标减半",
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
        });
    }

    private static int FullSkillValue(GameSkill skill) => skill.armamentFullValue > 0
        ? skill.armamentFullValue : Mathf.RoundToInt(skill.effectValue * 1.5f);

    public int SkillValue(GameSkill skill)
    {
        if (skill.armamentThreshold == 0) return skill.effectValue;
        float armament = SkillArmament(skill);
        if (armament < skill.armamentThreshold) return 0;
        int full = FullSkillValue(skill);
        if (armament >= 100f)
            return full + Mathf.RoundToInt(skill.armamentExtraValue * Mathf.InverseLerp(100f, 140f, armament));
        float progress = Mathf.InverseLerp(skill.armamentThreshold, 100f, armament);
        return Mathf.RoundToInt(Mathf.Lerp(skill.effectValue, full, progress));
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

    // 基准人数与攻击效率同时用作旧档迁移的标尺。实际满编上限统一由 FormationLimit 计算。
    private static readonly Dictionary<string, (int count, int efficiency)> Formations = new()
    {
        ["human_militia"] = (32, 105),
        ["human_skirmisher"] = (32, 105),
        ["human_thug"] = (30, 100),
        ["guard_001"] = (23, 100),
        ["archer_001"] = (25, 115),
        ["human_legion_infantry"] = (21, 105),
        ["human_pikeman"] = (16, 100),
        ["human_ranger"] = (12, 110),
        ["human_musketeer"] = (15, 120),
        ["human_crusader"] = (13, 120),
        ["human_catapult"] = (10, 135),
        ["human_royal_griffin"] = (11, 145),
        ["human_priest"] = (10, 135),
        ["human_spellblade"] = (11, 145),
        ["human_shadow_assassin"] = (9, 145),
        ["human_templar_knight"] = (6, 165),
        ["human_artillery_mage"] = (8, 155),
        ["human_champion_swordsman"] = (6, 145),
        ["human_battle_angel"] = (3, 165),
        ["human_arcane_guardian"] = (3, 150),
        ["human_dragon_knight"] = (3, 125),

        // 精灵
        ["elf_scout"] = (32, 110),
        ["elf_sprite"] = (35, 100),
        ["elf_fairy"] = (34, 100),
        ["elf_young_warrior"] = (19, 100),
        ["elf_forest_wolf"] = (19, 105),
        ["elf_charm_witch"] = (22, 125),
        ["elf_centaur"] = (13, 100),
        ["elf_warrior"] = (13, 110),
        ["elf_huntress"] = (12, 105),
        ["elf_treant"] = (11, 110),
        ["elf_raven_prophet"] = (11, 115),
        ["elf_nature_spirit"] = (12, 125),
        ["elf_war_dancer"] = (9, 125),
        ["elf_elementalist"] = (9, 145),
        ["elf_stag_knight"] = (9, 135),
        ["elf_mountain_giant"] = (8, 135),
        ["elf_wind_guardian"] = (7, 140),
        ["elf_unicorn"] = (8, 130),
        ["elf_ancient_treant"] = (4, 145),
        ["elf_moon_dragon"] = (4, 150),
        ["elf_dream_guardian"] = (4, 130),

        // 矮人
        ["dwarf_miner"] = (26, 100),
        ["dwarf_probe_robot"] = (32, 100),
        ["dwarf_hound"] = (29, 100),
        ["dwarf_warrior"] = (17, 100),
        ["dwarf_gunner"] = (18, 115),
        ["dwarf_mine_cart"] = (16, 100),
        ["dwarf_spider"] = (12, 105),
        ["dwarf_cannon"] = (11, 120),
        ["dwarf_balloon"] = (12, 100),
        ["dwarf_longbeard"] = (11, 120),
        ["dwarf_demolitionist"] = (10, 135),
        ["dwarf_rune_warrior"] = (12, 120),
        ["dwarf_giant_butcher"] = (9, 125),
        ["dwarf_firework"] = (9, 140),
        ["dwarf_nanobot"] = (10, 130),
        ["dwarf_steam_tank"] = (7, 160),
        ["dwarf_hammerer"] = (8, 150),
        ["dwarf_steel_ram"] = (7, 155),
        ["dwarf_airship"] = (3, 165),
        ["dwarf_alchemy_giant"] = (4, 120),
        ["dwarf_war_mountain"] = (3, 140)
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

    private static int FormationLimit(int rank, int count) => rank >= 3 ? count + 1 : count;

    // 高阶多一人相当于额外增加 13%～33% 兵力。适当降低单兵生命和攻击效率。
    private static float EliteScale(int rank, int count) => rank switch
    {
        6 => .94f,
        7 => count == 3 ? .8f : .85f,
        _ => 1f
    };

    // 仅迁移旧上限的编队，保留实际人数、伤员和已配发装备。
    internal static void RefreshFormationLimit(GameUnit unit)
    {
        if (unit.rank < 3 || unit.id == null || !Formations.TryGetValue(unit.id, out var old)
            || unit.maxFormationCount != old.count) return;
        float scale = EliteScale(unit.rank, old.count);
        if (scale != 1f)
        {
            int oldLife = Mathf.Max(1, unit.maxHealth);
            unit.maxHealth = Mathf.Max(1, Mathf.RoundToInt(oldLife * scale));
            if (unit.health > 0)
                unit.health = Mathf.Clamp(Mathf.RoundToInt(unit.health * (float)unit.maxHealth / oldLife), 1, unit.maxHealth);
            unit.attackEfficiency += Mathf.RoundToInt(old.efficiency * scale) - old.efficiency;
        }
        unit.restoredFormationLimit = FormationLimit(unit.rank, old.count);
        unit.maxFormationCount = Mathf.Max(unit.restoredFormationLimit, unit.TotalUnitCount);
    }

    private static GameUnit CreateUnit(string id, string name, int rank, int health,
        AttackMethod method, AttackType attackType, int attackPower,
        int magicPower, int physicalDefense, int magicDefense, int shield, int speed,
        int physicalReduction, int magicReduction, int meleeReduction, int rangedReduction,
        int meleeCounterCount, int meleeCounterEfficiency,
        int rangedCounterCount, int rangedCounterEfficiency, int breakthrough,
        int guardEfficiency, UnitPosition position, int attackRange,
        Color color,
        UnitRace unitRace = UnitRace.Human, int recruitCost = 0)
    {
        var formation = Formations[id];
        float scale = EliteScale(rank, formation.count);
        health = Mathf.RoundToInt(health * scale);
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
            attackEfficiency = Mathf.RoundToInt(formation.efficiency * scale),
            meleeCounterCount = meleeCounterCount,
            meleeCounterEfficiency = meleeCounterEfficiency,
            rangedCounterCount = rangedCounterCount,
            rangedCounterEfficiency = rangedCounterEfficiency,
            breakthroughEfficiency = breakthrough,
            guardEfficiency = guardEfficiency,
            position = position,
            attackRange = attackRange,
            accentColor = color
        };
        unit.maxFormationCount = FormationLimit(rank, formation.count);
        unit.formationCount = unit.maxFormationCount;
        unit.Normalize();
        return unit;
    }

    // 普通编队每栏只指定一个类别，英雄仍使用职业配装规则。
    private static List<UnitEquipmentSlot> FormationSlots(int rank, params string[] categories)
    {
        int expected = rank switch { 1 => 2, 2 => 3, 3 or 4 => 4, 5 or 6 => 5, 7 => 6, _ => 0 };
        if (categories.Length != expected)
            throw new ArgumentException($"{rank}阶编队需要 {expected} 个装备栏", nameof(categories));

        var slots = new List<UnitEquipmentSlot>(expected);
        foreach (string category in categories)
        {
            var type = UnitEquipmentSlot.CategoryType(category);
            if (type == EquipmentType.Unassigned || slots.Exists(s => s.allowedNames.Contains(category)))
                throw new ArgumentException($"未知或重复的编队装备类别 {category}", nameof(categories));
            slots.Add(new UnitEquipmentSlot(type, rank, rank - 2, rank + 2,
                EquipmentQuality.Damaged, EquipmentQuality.Fine, category));
        }
        return slots;
    }

    public static IReadOnlyList<GameUnit> Units => registeredUnits;

    // 优先保留同类别的已配发装备。旧版只有汇总，取消的类别按原顺序转到剩余新栏。
    internal static void RefreshFormationSkills(GameUnit unit)
    {
        var template = registeredUnits.Find(candidate => candidate.id == unit.id);
        if (template == null || !Formations.TryGetValue(unit.id, out var original)) return;
        unit.attackEfficiency += template.attackEfficiency - Mathf.RoundToInt(original.efficiency * EliteScale(template.rank, original.count));
        unit.skills = template.skills.ConvertAll(skill => skill.Copy());
    }

    public static void RestoreEquipmentRules(GameUnit unit)
    {
        unit.Normalize();
        GameUnit template = registeredUnits.Find(candidate => candidate.id == unit.id);
        if (template == null) return;
        unit.restoredFormationLimit = template.maxFormationCount;
        unit.maxFormationCount = Mathf.Max(template.maxFormationCount, unit.TotalUnitCount);
        unit.attackEfficiency = template.attackEfficiency;
        unit.breakthroughEfficiency = template.breakthroughEfficiency;
        unit.guardEfficiency = template.guardEfficiency;
        unit.attackPower = template.attackPower;
        unit.magicPower = template.magicPower;
        unit.physicalDefense = template.physicalDefense;
        unit.magicDefense = template.magicDefense;
        unit.speed = template.speed;
        unit.position = template.position;
        unit.attackMethod = template.attackMethod;
        unit.attackType = template.attackType;
        unit.meleeCounterEfficiency = template.meleeCounterEfficiency;
        unit.rangedCounterCount = template.rangedCounterCount;
        unit.rangedCounterEfficiency = template.rangedCounterEfficiency;
        unit.rangedDamageReduction = template.rangedDamageReduction;
        unit.skills = template.skills.ConvertAll(skill => skill.Copy());
        var pending = unit.equipmentSlots.FindAll(s => s != null && s.equippedQuantity > 0);
        unit.equipmentSlots = template.equipmentSlots.ConvertAll(s => s.Copy());
        foreach (var slot in unit.equipmentSlots)
        {
            var match = pending.Find(s => s.allowedNames?.Contains(slot.allowedNames[0]) == true);
            if (match == null) continue;
            slot.RestoreIssued(match);
            pending.Remove(match);
        }
        foreach (var slot in unit.equipmentSlots)
        {
            if (slot.equippedQuantity == 0 && pending.Count > 0)
            {
                slot.RestoreIssued(pending[0]);
                pending.RemoveAt(0);
            }
            slot.NormalizeFormation(unit.formationCount);
        }
    }

    // 兵种只在注册模板时平衡一次，读档直接复制模板的攻击效率和技能。
    private static void AssignFormationSkills(GameUnit unit)
    {
        int tierBonus = unit.rank - 1;
        int standard = 7 + tierBonus;
        int support = 9 + tierBonus;
        void Add(string name, BattleSkillEffect effect, int full, int slot, int gate)
        {
            string requirement = slot == 0 ? "总武装度" : unit.equipmentSlots[slot-1].CategoryLabel + "武装度";
            unit.skills.Add(new GameSkill($"formation_{unit.id}_{unit.skills.Count}", name, SkillType.Combat)
            {
                effect = effect, effectValue = Mathf.Max(1, Mathf.RoundToInt(full * .35f)),
                armamentFullValue = full, armamentExtraValue = Mathf.Max(2, Mathf.RoundToInt(full * .4f)),
                battleTriggerTiming = effect is BattleSkillEffect.Healing or BattleSkillEffect.GroupRecovery
                    ? BattleSkillTriggerTiming.RoundEnd : BattleSkillTriggerTiming.None,
                armamentSlot = slot, armamentThreshold = gate,
                unlockDescription = $"{requirement}{gate}%解锁，100%基准，140%满效"
            });
        }
        int weapon = Mathf.Max(1, unit.equipmentSlots.FindIndex(slot => slot.type == EquipmentType.Weapon) + 1);
        int armor = unit.equipmentSlots.FindIndex(slot => slot.type == EquipmentType.Armor || slot.type == EquipmentType.Shield) + 1;
        if (armor == 0) armor = unit.EquipmentSlotCount;
        switch (unit.id)
        {
            case "human_skirmisher": case "human_crusader": case "human_champion_swordsman":
            case "human_dragon_knight": case "elf_centaur": case "elf_war_dancer": case "elf_stag_knight":
            case "dwarf_mine_cart": case "dwarf_giant_butcher": case "dwarf_hammerer": case "dwarf_steel_ram":
                Add("破阵猛击", BattleSkillEffect.FormationStrike, 24 + 3 * tierBonus, weapon, 40);
                break;
            case "archer_001": case "human_musketeer": case "human_ranger": case "elf_huntress":
            case "elf_wind_guardian": case "dwarf_gunner": case "dwarf_airship":
                Add("锁定要害", BattleSkillEffect.FormationAim, 16 + 2 * tierBonus, weapon, 40);
                break;
            case "human_catapult": case "human_artillery_mage": case "elf_sprite": case "elf_elementalist":
            case "elf_moon_dragon": case "dwarf_cannon": case "dwarf_firework": case "dwarf_war_mountain":
                Add("迸裂冲击", BattleSkillEffect.FormationArc, 28 + 3 * tierBonus, 0, 40);
                break;
            case "human_priest": case "elf_fairy": case "elf_nature_spirit": case "dwarf_nanobot":
                Add("战地治疗", BattleSkillEffect.Healing, support, weapon, 35);
                break;
            case "human_battle_angel": case "elf_dream_guardian":
                Add("群体复苏", BattleSkillEffect.GroupRecovery, 13, 0, 40);
                break;
            case "human_thug": case "elf_charm_witch": case "dwarf_demolitionist":
                Add("威慑", BattleSkillEffect.MoraleDamageOnAttack, 4 + tierBonus / 2, weapon, 40);
                break;
            case "elf_scout": case "elf_forest_wolf": case "dwarf_hound": case "human_shadow_assassin":
                Add("猎手直觉", BattleSkillEffect.CriticalChance, standard, weapon, 40);
                break;
            case "human_militia": case "dwarf_miner": case "elf_treant": case "dwarf_steam_tank":
                Add("坚韧", BattleSkillEffect.MaxHealthPercent, standard, 0, 25);
                break;
            default:
                if (unit.attackType == AttackType.Magic)
                    Add("凝神", BattleSkillEffect.MagicPercent, standard, weapon, 40);
                else if (unit.attackMethod == AttackMethod.Ranged)
                    Add("瞄准", BattleSkillEffect.CriticalChance, standard, weapon, 40);
                else if (unit.physicalDefense >= unit.attackPower)
                    Add("结阵", BattleSkillEffect.PhysicalReduction, standard, armor, 40);
                else
                    Add("强击", BattleSkillEffect.AttackPercent, standard, weapon, 40);
                break;
        }
        switch (unit.id)
        {
            case "human_pikeman": case "elf_treant": case "dwarf_steam_tank":
                Add("护体", BattleSkillEffect.ShieldPercent, standard, armor, 60);
                break;
            case "human_priest": case "elf_nature_spirit": case "dwarf_nanobot":
                Add("救护", BattleSkillEffect.MaxRecoveryRateBonus, support, 0, 60);
                break;
            case "human_dragon_knight": case "elf_moon_dragon": case "dwarf_war_mountain":
                Add("不屈", BattleSkillEffect.MagicReduction, standard, armor, 60);
                break;
            default: return;
        }
        unit.attackEfficiency -= 5;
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
            0, 0, 0, 0, 1, 50, 0, 0, 10, 13,
            UnitPosition.Front, 1, new Color(0.65f, 0.55f, 0.45f));
        unit.equipmentSlots = FormationSlots(unit.rank, "剑", "帽子");
        unit.recruitmentCost = 150;
        return unit;
    }

    private static GameUnit CreateSkirmisher()
    {
        GameUnit unit = CreateUnit("human_skirmisher", "游猎散兵", 1, 70,
            AttackMethod.Melee, AttackType.Physical, 16, 0, 12, 3, 0, 7,
            0, 0, 0, 0, 1, 50, 0, 0, 15, 10,
            UnitPosition.Front, 1, new Color(0.55f, 0.62f, 0.45f));
        unit.equipmentSlots = FormationSlots(unit.rank, "匕首", "鞋子");
        unit.recruitmentCost = 130;
        return unit;
    }

    private static GameUnit CreateThug()
    {
        GameUnit unit = CreateUnit("human_thug", "黑帮打手", 1, 90,
            AttackMethod.Melee, AttackType.Physical, 20, 0, 12, 8, 0, 5,
            0, 0, 0, 0, 1, 80, 0, 0, 13, 13,
            UnitPosition.Front, 1, new Color(0.5f, 0.45f, 0.5f));
        unit.equipmentSlots = FormationSlots(unit.rank, "战锤", "皮甲");
        unit.recruitmentCost = 160;
        return unit;
    }

    private static GameUnit CreateGuard()
    {
        GameUnit unit = CreateUnit("guard_001", "护卫", 2, 100,
            AttackMethod.Melee, AttackType.Physical, 20, 0, 20, 10, 0, 6,
            10, 0, 0, 0, 1, 50, 0, 0, 5, 20,
            UnitPosition.Front, 1, new Color(0.84f, 0.66f, 0.28f));
        unit.equipmentSlots = FormationSlots(unit.rank, "长矛", "铠甲", "盾牌");
        unit.recruitmentCost = 300;
        return unit;
    }

    private static GameUnit CreateArcher()
    {
        GameUnit unit = CreateUnit("archer_001", "弓箭手", 2, 60,
            AttackMethod.Ranged, AttackType.Physical, 18, 0, 6, 4, 0, 6,
            0, 0, 0, 0, 1, 30, 0, 0, 8, 12,
            UnitPosition.Middle, 2, new Color(0.46f, 0.67f, 0.42f));
        unit.equipmentSlots = FormationSlots(unit.rank, "弓", "护身符", "手套");
        unit.recruitmentCost = 200;
        return unit;
    }

    private static GameUnit CreateLegionInfantry()
    {
        GameUnit unit = CreateUnit("human_legion_infantry", "军团步兵", 2, 120,
            AttackMethod.Melee, AttackType.Physical, 28, 0, 18, 14, 0, 5,
            5, 0, 0, 0, 1, 50, 0, 0, 16, 20,
            UnitPosition.Front, 1, new Color(0.7f, 0.35f, 0.3f));
        unit.equipmentSlots = FormationSlots(unit.rank, "剑", "铠甲", "盾牌");
        unit.recruitmentCost = 340;
        return unit;
    }

    private static GameUnit CreatePikeman()
    {
        GameUnit unit = CreateUnit("human_pikeman", "长枪方阵", 3, 180,
            AttackMethod.Melee, AttackType.Physical, 26, 0, 30, 10, 0, 4,
            0, 0, 0, 0, 2, 100, 0, 0, 8, 23,
            UnitPosition.Front, 1, new Color(0.55f, 0.58f, 0.68f));
        unit.equipmentSlots = FormationSlots(unit.rank, "长矛", "护手", "头盔", "战靴");
        unit.recruitmentCost = 680;
        return unit;
    }

    private static GameUnit CreateRanger()
    {
        GameUnit unit = CreateUnit("human_ranger", "游骑兵", 3, 150,
            AttackMethod.Ranged, AttackType.Physical, 30, 0, 16, 10, 0, 10,
            0, 0, 0, 0, 1, 50, 0, 0, 30, 15,
            UnitPosition.Middle, 3, new Color(0.48f, 0.55f, 0.35f));
        unit.equipmentSlots = FormationSlots(unit.rank, "弓", "长矛", "战兽护甲", "皮甲");
        unit.recruitmentCost = 560;
        return unit;
    }

    private static GameUnit CreateMusketeer()
    {
        GameUnit unit = CreateUnit("human_musketeer", "火枪手", 3, 130,
            AttackMethod.Ranged, AttackType.Physical, 34, 0, 14, 8, 0, 6,
            0, 0, 0, 0, 0, 0, 0, 0, 30, 17,
            UnitPosition.Back, 2, new Color(0.4f, 0.45f, 0.5f));
        unit.equipmentSlots = FormationSlots(unit.rank, "火枪", "皮甲", "护手", "帽子");
        unit.recruitmentCost = 520;
        return unit;
    }

    private static GameUnit CreateCrusader()
    {
        GameUnit unit = CreateUnit("human_crusader", "十字军", 4, 220,
            AttackMethod.Melee, AttackType.Physical, 38, 0, 30, 16, 0, 6,
            0, 0, 10, 0, 1, 50, 0, 0, 33, 30,
            UnitPosition.Front, 1, new Color(0.75f, 0.75f, 0.75f));
        unit.equipmentSlots = FormationSlots(unit.rank, "战锤", "铠甲", "盾牌", "战靴");
        unit.recruitmentCost = 1200;
        return unit;
    }

    private static GameUnit CreateCatapult()
    {
        GameUnit unit = CreateUnit("human_catapult", "投石车", 4, 200,
            AttackMethod.Ranged, AttackType.Physical, 44, 0, 18, 18, 20, 3,
            0, 0, 0, 0, 0, 0, 0, 0, 30, 23,
            UnitPosition.Back, 3, new Color(0.5f, 0.45f, 0.4f));
        unit.equipmentSlots = FormationSlots(unit.rank, "大炮", "装甲", "科学部件", "弩");
        unit.recruitmentCost = 1120;
        return unit;
    }

    private static GameUnit CreateRoyalGriffin()
    {
        GameUnit unit = CreateUnit("human_royal_griffin", "皇家狮鹫", 4, 240,
            AttackMethod.Melee, AttackType.Physical, 40, 8, 30, 35, 0, 14,
            0, 0, 0, 0, 1, 50, 0, 0, 50, 30,
            UnitPosition.Middle, 1, new Color(0.85f, 0.8f, 0.5f));
        unit.equipmentSlots = FormationSlots(unit.rank, "战兽爪牙", "战兽护甲", "护身符", "头盔");
        unit.recruitmentCost = 1440;
        return unit;
    }

    private static GameUnit CreatePriest()
    {
        GameUnit unit = CreateUnit("human_priest", "神圣祭司", 5, 260,
            AttackMethod.Ranged, AttackType.Magic, 10, 48, 25, 34, 5, 5,
            0, 5, 0, 0, 0, 0, 1, 50, 30, 27,
            UnitPosition.Back, 3, new Color(0.9f, 0.9f, 0.75f));
        unit.equipmentSlots = FormationSlots(unit.rank, "法杖", "法袍", "戒指", "帽子", "药剂");
        unit.recruitmentCost = 2720;
        return unit;
    }

    private static GameUnit CreateSpellblade()
    {
        GameUnit unit = CreateUnit("human_spellblade", "魔剑士", 5, 300,
            AttackMethod.Melee, AttackType.Physical, 40, 30, 36, 40, 0, 8,
            0, 0, 0, 0, 1, 50, 0, 0, 45, 30,
            UnitPosition.Front, 1, new Color(0.4f, 0.55f, 0.85f));
        unit.equipmentSlots = FormationSlots(unit.rank, "剑", "强化石", "帽子", "技能卷轴", "手套");
        unit.recruitmentCost = 3040;
        return unit;
    }

    private static GameUnit CreateShadowAssassin()
    {
        GameUnit unit = CreateUnit("human_shadow_assassin", "暗影刺客", 5, 240,
            AttackMethod.Melee, AttackType.Physical, 50, 0, 30, 25, 0, 11,
            0, 0, 0, 0, 1, 50, 0, 0, 50, 20,
            UnitPosition.Front, 1, new Color(0.25f, 0.25f, 0.3f));
        unit.equipmentSlots = FormationSlots(unit.rank, "匕首", "鞋子", "药剂", "皮甲", "弩");
        unit.recruitmentCost = 2240;
        return unit;
    }

    private static GameUnit CreateTemplarKnight()
    {
        GameUnit unit = CreateUnit("human_templar_knight", "圣殿骑士", 6, 400,
            AttackMethod.Melee, AttackType.Physical, 58, 10, 45, 26, 0, 10,
            8, 0, 0, 10, 1, 70, 0, 0, 80, 60,
            UnitPosition.Middle, 1, new Color(0.85f, 0.8f, 0.6f));
        unit.equipmentSlots = FormationSlots(unit.rank, "长矛", "盾牌", "铠甲", "剑", "护手");
        unit.recruitmentCost = 5440;
        return unit;
    }

    private static GameUnit CreateArtilleryMage()
    {
        GameUnit unit = CreateUnit("human_artillery_mage", "魔法炮兵", 6, 360,
            AttackMethod.Ranged, AttackType.Magic, 15, 58, 20, 36, 5, 4,
            0, 20, 0, 0, 0, 0, 1, 100, 100, 60,
            UnitPosition.Back, 3, new Color(0.5f, 0.35f, 0.75f));
        unit.equipmentSlots = FormationSlots(unit.rank, "法杖", "大炮", "手套", "技能卷轴", "法袍");
        unit.recruitmentCost = 5120;
        return unit;
    }

    private static GameUnit CreateChampionSwordsman()
    {
        GameUnit unit = CreateUnit("human_champion_swordsman", "冠军剑士", 6, 350,
            AttackMethod.Melee, AttackType.Physical, 62, 0, 56, 45, 50, 9,
            0, 0, 0, 0, 2, 60, 0, 0, 70, 70,
            UnitPosition.Front, 1, new Color(0.6f, 0.5f, 0.85f));
        unit.equipmentSlots = FormationSlots(unit.rank, "剑", "匕首", "皮甲", "战靴", "头盔");
        unit.recruitmentCost = 5440;
        return unit;
    }

    private static GameUnit CreateBattleAngel()
    {
        GameUnit unit = CreateUnit("human_battle_angel", "战斗天使", 7, 1000,
            AttackMethod.Melee, AttackType.Physical, 80, 30, 80, 80, 0, 20,
            10, 10, 0, 0, 1, 80, 0, 0, 300, 250,
            UnitPosition.Front, 1, new Color(0.95f, 0.9f, 0.7f));
        unit.equipmentSlots = FormationSlots(unit.rank, "剑", "盾牌", "法袍", "护身符", "护手", "战靴");
        unit.recruitmentCost = 10880;
        return unit;
    }

    private static GameUnit CreateArcaneGuardian()
    {
        GameUnit unit = CreateUnit("human_arcane_guardian", "秘法守护者", 7, 850,
            AttackMethod.Ranged, AttackType.Magic, 25, 85, 35, 70, 100, 8,
            0, 15, 0, 0, 0, 0, 1, 70, 110, 90,
            UnitPosition.Back, 3, new Color(0.45f, 0.4f, 0.9f));
        unit.equipmentSlots = FormationSlots(unit.rank, "法杖", "技能卷轴", "法袍", "戒指", "手套", "鞋子");
        unit.recruitmentCost = 10240;
        return unit;
    }

    private static GameUnit CreateDragonKnight()
    {
        GameUnit unit = CreateUnit("human_dragon_knight", "龙骑士", 7, 1200,
            AttackMethod.Melee, AttackType.Physical, 75, 20, 90, 100, 0, 12,
            5, 5, 5, 5, 1, 65, 0, 0, 280, 200,
            UnitPosition.Front, 1, new Color(0.75f, 0.2f, 0.2f));
        unit.equipmentSlots = FormationSlots(unit.rank, "长矛", "战兽爪牙", "头盔", "铠甲", "战靴", "战兽护甲");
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
            70, AttackMethod.Melee, AttackType.Physical, 18, 0, 12, 8, 0, 8,
            17, 10, UnitPosition.Front, 1, new Color(0.45f, 0.7f, 0.4f),
            "匕首", "药剂");
        return unit;
    }

    private static GameUnit CreateElfSprite()
    {
        GameUnit unit = CreateRacialUnit("elf_sprite", "小精灵", 1, UnitRace.Elf, 130,
            50, AttackMethod.Ranged, AttackType.Magic, 8, 14, 8, 10, 0, 6,
            12, 8, UnitPosition.Back, 2, new Color(0.6f, 0.85f, 0.55f),
            "法杖", "戒指");
        return unit;
    }

    private static GameUnit CreateElfFairy()
    {
        GameUnit unit = CreateRacialUnit("elf_fairy", "妖精少女", 1, UnitRace.Elf, 140,
            60, AttackMethod.Melee, AttackType.Physical, 15, 0, 10, 14, 0, 6,
            8, 13, UnitPosition.Front, 1, new Color(0.7f, 0.5f, 0.8f),
            "匕首", "护身符");
        return unit;
    }

    private static GameUnit CreateElfYoungWarrior()
    {
        GameUnit unit = CreateRacialUnit("elf_young_warrior", "精灵青年战士", 2, UnitRace.Elf, 320,
            100, AttackMethod.Ranged, AttackType.Physical, 22, 0, 14, 10, 0, 9,
            18, 11, UnitPosition.Middle, 2, new Color(0.45f, 0.65f, 0.45f),
            "弓", "匕首", "鞋子");
        return unit;
    }

    private static GameUnit CreateElfForestWolf()
    {
        GameUnit unit = CreateRacialUnit("elf_forest_wolf", "森林狼", 2, UnitRace.Elf, 300,
            90, AttackMethod.Melee, AttackType.Physical, 24, 0, 16, 8, 0, 12,
            25, 14, UnitPosition.Front, 1, new Color(0.4f, 0.55f, 0.5f),
            "战兽爪牙", "战兽护甲", "药剂");
        return unit;
    }

    private static GameUnit CreateElfCharmWitch()
    {
        GameUnit unit = CreateRacialUnit("elf_charm_witch", "魅惑魔女", 2, UnitRace.Elf, 300,
            80, AttackMethod.Ranged, AttackType.Magic, 12, 22, 10, 18, 0, 6,
            16, 13, UnitPosition.Middle, 2, new Color(0.65f, 0.45f, 0.75f),
            "法杖", "技能卷轴", "法袍");
        return unit;
    }

    private static GameUnit CreateElfCentaur()
    {
        GameUnit unit = CreateRacialUnit("elf_centaur", "半人马战士", 3, UnitRace.Elf, 680,
            160, AttackMethod.Melee, AttackType.Physical, 30, 0, 24, 12, 0, 11,
            28, 22, UnitPosition.Front, 1, new Color(0.5f, 0.6f, 0.4f),
            "战斧", "弓", "皮甲", "战靴");
        return unit;
    }

    private static GameUnit CreateElfWarrior()
    {
        GameUnit unit = CreateRacialUnit("elf_warrior", "精灵战士", 3, UnitRace.Elf, 600,
            140, AttackMethod.Ranged, AttackType.Physical, 37, 0, 18, 14, 0, 9,
            27, 16, UnitPosition.Middle, 2, new Color(0.4f, 0.6f, 0.5f),
            "弓", "剑", "帽子", "皮甲");
        return unit;
    }

    private static GameUnit CreateElfHuntress()
    {
        GameUnit unit = CreateRacialUnit("elf_huntress", "女猎手", 3, UnitRace.Elf, 560,
            130, AttackMethod.Ranged, AttackType.Physical, 30, 0, 16, 12, 0, 10,
            36, 13, UnitPosition.Back, 3, new Color(0.55f, 0.5f, 0.4f),
            "弩", "皮甲", "手套", "匕首");
        return unit;
    }

    private static GameUnit CreateElfTreant()
    {
        GameUnit unit = CreateRacialUnit("elf_treant", "树精卫士", 4, UnitRace.Elf, 1440,
            240, AttackMethod.Melee, AttackType.Physical, 38, 0, 32, 20, 0, 5,
            14, 48, UnitPosition.Front, 1, new Color(0.45f, 0.55f, 0.35f),
            "战锤", "盾牌", "铠甲", "战斧");
        unit.meleeCounterEfficiency = 65;
        return unit;
    }

    private static GameUnit CreateElfRavenProphet()
    {
        GameUnit unit = CreateRacialUnit("elf_raven_prophet", "渡鸦先知", 4, UnitRace.Elf, 1280,
            200, AttackMethod.Ranged, AttackType.Magic, 10, 44, 18, 30, 0, 7,
            34, 23, UnitPosition.Back, 3, new Color(0.3f, 0.4f, 0.5f),
            "法杖", "法袍", "戒指", "帽子");
        return unit;
    }

    private static GameUnit CreateElfNatureSpirit()
    {
        GameUnit unit = CreateRacialUnit("elf_nature_spirit", "自然之灵", 4, UnitRace.Elf, 1200,
            180, AttackMethod.Ranged, AttackType.Physical, 39, 10, 22, 26, 0, 9,
            24, 30, UnitPosition.Middle, 2, new Color(0.5f, 0.7f, 0.45f),
            "战兽爪牙", "护身符", "药剂", "强化石");
        return unit;
    }

    private static GameUnit CreateElfWarDancer()
    {
        GameUnit unit = CreateRacialUnit("elf_war_dancer", "精灵战舞者", 5, UnitRace.Elf, 2720,
            280, AttackMethod.Melee, AttackType.Physical, 50, 0, 28, 24, 0, 13,
            65, 24, UnitPosition.Front, 1, new Color(0.6f, 0.4f, 0.7f),
            "剑", "弓", "鞋子", "匕首", "手套");
        return unit;
    }

    private static GameUnit CreateElfElementalist()
    {
        GameUnit unit = CreateRacialUnit("elf_elementalist", "元素融合者", 5, UnitRace.Elf, 2880,
            260, AttackMethod.Ranged, AttackType.Magic, 30, 46, 26, 34, 0, 7,
            50, 30, UnitPosition.Middle, 2, new Color(0.4f, 0.55f, 0.9f),
            "法杖", "法袍", "戒指", "技能卷轴", "手套");
        return unit;
    }

    private static GameUnit CreateElfStagKnight()
    {
        GameUnit unit = CreateRacialUnit("elf_stag_knight", "巨鹿骑士", 5, UnitRace.Elf, 2880,
            300, AttackMethod.Melee, AttackType.Physical, 50, 0, 30, 22, 0, 11,
            46, 46, UnitPosition.Front, 1, new Color(0.7f, 0.65f, 0.4f),
            "长矛", "头盔", "盾牌", "战兽护甲", "弓");
        return unit;
    }

    private static GameUnit CreateElfMountainGiant()
    {
        GameUnit unit = CreateRacialUnit("elf_mountain_giant", "山岭巨人", 6, UnitRace.Elf, 5760,
            420, AttackMethod.Melee, AttackType.Physical, 56, 0, 46, 30, 0, 5,
            40, 100, UnitPosition.Front, 1, new Color(0.55f, 0.5f, 0.45f),
            "战锤", "装甲", "强化石", "头盔", "长矛");
        unit.rangedDamageReduction = 15;
        return unit;
    }

    private static GameUnit CreateElfWindGuardian()
    {
        GameUnit unit = CreateRacialUnit("elf_wind_guardian", "逐风守护者", 6, UnitRace.Elf, 5440,
            380, AttackMethod.Ranged, AttackType.Physical, 52, 10, 38, 36, 0, 14,
            110, 52, UnitPosition.Middle, 2, new Color(0.55f, 0.75f, 0.6f),
            "剑", "弓", "皮甲", "护手", "鞋子");
        return unit;
    }

    private static GameUnit CreateElfUnicorn()
    {
        GameUnit unit = CreateRacialUnit("elf_unicorn", "独角神兽", 6, UnitRace.Elf, 5120,
            360, AttackMethod.Melee, AttackType.Physical, 54, 0, 32, 44, 0, 13,
            70, 66, UnitPosition.Front, 1, new Color(0.9f, 0.9f, 0.95f),
            "战兽爪牙", "战兽护甲", "戒指", "护身符", "药剂");
        return unit;
    }

    private static GameUnit CreateElfAncientTreant()
    {
        GameUnit unit = CreateRacialUnit("elf_ancient_treant", "远古树灵", 7, UnitRace.Elf, 10240,
            950, AttackMethod.Melee, AttackType.Physical, 76, 0, 80, 60, 0, 5,
            80, 300, UnitPosition.Front, 1, new Color(0.4f, 0.5f, 0.3f),
            "战锤", "强化石", "戒指", "技能卷轴", "盾牌", "护身符");
        unit.meleeCounterEfficiency = 65;
        return unit;
    }

    private static GameUnit CreateElfMoonDragon()
    {
        GameUnit unit = CreateRacialUnit("elf_moon_dragon", "月龙", 7, UnitRace.Elf, 11520,
            1100, AttackMethod.Melee, AttackType.Magic, 60, 56, 60, 80, 0, 12,
            290, 180, UnitPosition.Front, 1, new Color(0.7f, 0.8f, 0.9f),
            "法杖", "战兽护甲", "护身符", "戒指", "技能卷轴", "战兽爪牙");
        return unit;
    }

    private static GameUnit CreateElfDreamGuardian()
    {
        GameUnit unit = CreateRacialUnit("elf_dream_guardian", "梦境守护者", 7, UnitRace.Elf, 10880,
            1000, AttackMethod.Ranged, AttackType.Magic, 20, 84, 50, 90, 0, 8,
            120, 105, UnitPosition.Back, 3, new Color(0.6f, 0.6f, 0.95f),
            "法杖", "法袍", "帽子", "戒指", "技能卷轴", "鞋子");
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
            8, 18, UnitPosition.Front, 1, new Color(0.6f, 0.5f, 0.35f),
            "战斧", "头盔");
        unit.meleeCounterEfficiency = 65;
        return unit;
    }

    private static GameUnit CreateDwarfProbeRobot()
    {
        GameUnit unit = CreateRacialUnit("dwarf_probe_robot", "探矿机器人", 1, UnitRace.Dwarf, 160,
            70, AttackMethod.Ranged, AttackType.Physical, 14, 0, 14, 10, 0, 6,
            12, 12, UnitPosition.Back, 2, new Color(0.55f, 0.55f, 0.6f),
            "弩", "科学部件");
        return unit;
    }

    private static GameUnit CreateDwarfHound()
    {
        GameUnit unit = CreateRacialUnit("dwarf_hound", "狩猎狗狗", 1, UnitRace.Dwarf, 160,
            80, AttackMethod.Melee, AttackType.Physical, 17, 0, 12, 6, 0, 9,
            18, 9, UnitPosition.Front, 1, new Color(0.5f, 0.45f, 0.3f),
            "战兽爪牙", "战兽护甲");
        return unit;
    }

    private static GameUnit CreateDwarfWarrior()
    {
        GameUnit unit = CreateRacialUnit("dwarf_warrior", "矮人战士", 2, UnitRace.Dwarf, 400,
            130, AttackMethod.Melee, AttackType.Physical, 26, 0, 24, 12, 0, 5,
            9, 26, UnitPosition.Front, 1, new Color(0.55f, 0.4f, 0.3f),
            "战锤", "铠甲", "战靴");
        return unit;
    }

    private static GameUnit CreateDwarfGunner()
    {
        GameUnit unit = CreateRacialUnit("dwarf_gunner", "矮人火力专家", 2, UnitRace.Dwarf, 340,
            100, AttackMethod.Ranged, AttackType.Physical, 30, 0, 14, 10, 0, 5,
            21, 14, UnitPosition.Back, 3, new Color(0.5f, 0.45f, 0.4f),
            "火枪", "强化石", "手套");
        return unit;
    }

    private static GameUnit CreateDwarfMineCart()
    {
        GameUnit unit = CreateRacialUnit("dwarf_mine_cart", "矮人战斗矿车", 2, UnitRace.Dwarf, 440,
            140, AttackMethod.Melee, AttackType.Physical, 28, 0, 28, 14, 0, 6,
            18, 24, UnitPosition.Front, 1, new Color(0.5f, 0.5f, 0.45f),
            "长矛", "装甲", "弩");
        return unit;
    }

    private static GameUnit CreateDwarfSpider()
    {
        GameUnit unit = CreateRacialUnit("dwarf_spider", "机器八爪蜘蛛", 3, UnitRace.Dwarf, 720,
            180, AttackMethod.Ranged, AttackType.Physical, 32, 0, 22, 18, 0, 12,
            30, 22, UnitPosition.Middle, 2, new Color(0.45f, 0.5f, 0.55f),
            "火枪", "弩", "科学部件", "装甲");
        return unit;
    }

    private static GameUnit CreateDwarfCannon()
    {
        GameUnit unit = CreateRacialUnit("dwarf_cannon", "矮人加农炮", 3, UnitRace.Dwarf, 800,
            200, AttackMethod.Ranged, AttackType.Physical, 42, 0, 20, 24, 0, 3,
            32, 20, UnitPosition.Back, 3, new Color(0.4f, 0.42f, 0.45f),
            "大炮", "装甲", "科学部件", "强化石");
        return unit;
    }

    private static GameUnit CreateDwarfBalloon()
    {
        GameUnit unit = CreateRacialUnit("dwarf_balloon", "飞天热气球", 3, UnitRace.Dwarf, 680,
            160, AttackMethod.Ranged, AttackType.Physical, 30, 0, 16, 20, 0, 7,
            28, 18, UnitPosition.Back, 3, new Color(0.6f, 0.55f, 0.5f),
            "火枪", "大炮", "帽子", "弓");
        unit.rangedCounterCount = 1;
        unit.rangedCounterEfficiency = 50;
        return unit;
    }

    private static GameUnit CreateDwarfLongbeard()
    {
        GameUnit unit = CreateRacialUnit("dwarf_longbeard", "矮人长须战士", 4, UnitRace.Dwarf, 1520,
            260, AttackMethod.Melee, AttackType.Physical, 40, 0, 36, 20, 0, 5,
            18, 52, UnitPosition.Front, 1, new Color(0.55f, 0.45f, 0.35f),
            "战斧", "头盔", "铠甲", "护手");
        return unit;
    }

    private static GameUnit CreateDwarfDemolitionist()
    {
        GameUnit unit = CreateRacialUnit("dwarf_demolitionist", "矮人爆破大师", 4, UnitRace.Dwarf, 1360,
            220, AttackMethod.Ranged, AttackType.Physical, 46, 0, 22, 18, 0, 5,
            44, 25, UnitPosition.Back, 3, new Color(0.55f, 0.4f, 0.3f),
            "大炮", "火枪", "鞋子", "药剂");
        return unit;
    }

    private static GameUnit CreateDwarfRuneWarrior()
    {
        GameUnit unit = CreateRacialUnit("dwarf_rune_warrior", "矮人符文战士", 4, UnitRace.Dwarf, 1520,
            240, AttackMethod.Melee, AttackType.Physical, 40, 16, 30, 30, 0, 5,
            31, 39, UnitPosition.Front, 1, new Color(0.45f, 0.5f, 0.65f),
            "战斧", "战靴", "法袍", "技能卷轴");
        return unit;
    }

    private static GameUnit CreateDwarfGiantButcher()
    {
        GameUnit unit = CreateRacialUnit("dwarf_giant_butcher", "巨人屠夫", 5, UnitRace.Dwarf, 3040,
            320, AttackMethod.Melee, AttackType.Physical, 59, 0, 36, 20, 0, 6,
            53, 32, UnitPosition.Front, 1, new Color(0.6f, 0.35f, 0.3f),
            "战斧", "鞋子", "护手", "匕首", "弩");
        return unit;
    }

    private static GameUnit CreateDwarfFirework()
    {
        GameUnit unit = CreateRacialUnit("dwarf_firework", "矮人烟花炮", 5, UnitRace.Dwarf, 2720,
            280, AttackMethod.Ranged, AttackType.Physical, 56, 0, 26, 20, 0, 5,
            48, 31, UnitPosition.Back, 3, new Color(0.7f, 0.5f, 0.3f),
            "大炮", "火枪", "装甲", "科学部件", "强化石");
        return unit;
    }

    private static GameUnit CreateDwarfNanobot()
    {
        GameUnit unit = CreateRacialUnit("dwarf_nanobot", "修理纳米机器人", 5, UnitRace.Dwarf, 2720,
            260, AttackMethod.Melee, AttackType.Physical, 44, 0, 30, 26, 0, 8,
            24, 41, UnitPosition.Middle, 1, new Color(0.4f, 0.6f, 0.6f),
            "战兽爪牙", "护手", "科学部件", "药剂", "战锤");
        return unit;
    }

    private static GameUnit CreateDwarfSteamTank()
    {
        GameUnit unit = CreateRacialUnit("dwarf_steam_tank", "蒸汽坦克", 6, UnitRace.Dwarf, 5760,
            420, AttackMethod.Ranged, AttackType.Physical, 54, 0, 46, 28, 0, 4,
            72, 88, UnitPosition.Back, 3, new Color(0.45f, 0.45f, 0.5f),
            "大炮", "火枪", "装甲", "科学部件", "弩");
        return unit;
    }

    private static GameUnit CreateDwarfHammerer()
    {
        GameUnit unit = CreateRacialUnit("dwarf_hammerer", "矮人铸锤者", 6, UnitRace.Dwarf, 5760,
            400, AttackMethod.Melee, AttackType.Physical, 58, 0, 44, 30, 0, 5,
            55, 95, UnitPosition.Front, 1, new Color(0.5f, 0.45f, 0.4f),
            "战锤", "帽子", "盾牌", "强化石", "手套");
        unit.meleeCounterEfficiency = 65;
        return unit;
    }

    private static GameUnit CreateDwarfSteelRam()
    {
        GameUnit unit = CreateRacialUnit("dwarf_steel_ram", "矮人钢羊骑兵", 6, UnitRace.Dwarf, 5440,
            380, AttackMethod.Melee, AttackType.Physical, 60, 0, 40, 26, 0, 9,
            98, 62, UnitPosition.Middle, 1, new Color(0.55f, 0.5f, 0.45f),
            "战斧", "战兽护甲", "头盔", "战靴", "火枪");
        return unit;
    }

    private static GameUnit CreateDwarfAirship()
    {
        GameUnit unit = CreateRacialUnit("dwarf_airship", "雷霆空艇", 7, UnitRace.Dwarf, 10240,
            1000, AttackMethod.Ranged, AttackType.Physical, 78, 0, 60, 50, 0, 6,
            155, 116, UnitPosition.Back, 3, new Color(0.5f, 0.55f, 0.7f),
            "大炮", "火枪", "科学部件", "弩", "装甲", "强化石");
        unit.rangedCounterCount = 1;
        unit.rangedCounterEfficiency = 25;
        return unit;
    }

    private static GameUnit CreateDwarfAlchemyGiant()
    {
        GameUnit unit = CreateRacialUnit("dwarf_alchemy_giant", "混沌炼金巨怪", 7, UnitRace.Dwarf, 11520,
            1100, AttackMethod.Melee, AttackType.Physical, 70, 30, 66, 56, 0, 5,
            150, 206, UnitPosition.Front, 1, new Color(0.55f, 0.5f, 0.6f),
            "战斧", "铠甲", "药剂", "护身符", "战兽爪牙", "护手");
        return unit;
    }

    private static GameUnit CreateDwarfWarMountain()
    {
        GameUnit unit = CreateRacialUnit("dwarf_war_mountain", "战争山脉", 7, UnitRace.Dwarf, 16000,
            1600, AttackMethod.Melee, AttackType.Physical, 78, 20, 80, 48, 0, 3,
            115, 320, UnitPosition.Front, 1, new Color(0.45f, 0.42f, 0.4f),
            "大炮", "战斧", "装甲", "长矛", "科学部件", "战锤");
        return unit;
    }

    private static GameUnit CreateRacialUnit(string id, string name, int rank, UnitRace race,
        int cost, int health, AttackMethod method, AttackType attackType,
        int attackPower, int magicPower, int physicalDefense, int magicDefense,
        int shield, int speed, int breakthrough, int guard, UnitPosition position, int attackRange,
        Color color, params string[] categories)
    {
        GameUnit unit = CreateUnit(id, name, rank, health, method, attackType,
            attackPower, magicPower, physicalDefense, magicDefense, shield, speed,
            0, 0, 0, 0, 1, 50, 0, 0, breakthrough, guard,
            position, attackRange, color,
            race, cost);
        unit.equipmentSlots = FormationSlots(unit.rank, categories);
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

// 固有兵种定位只作用于对局，不占用武装技能栏，不改变英雄或基础面板。
internal enum TroopRole { None, Shield, Pike, Raider, Charger, Marksman, Siege, Duelist, Mystic, Support }

internal static class TroopTactics
{
    internal static TroopRole Role(string id) => id switch
    {
        "guard_001" or "human_legion_infantry" or "human_arcane_guardian" or "elf_treant" or
        "elf_mountain_giant" or "elf_ancient_treant" or "dwarf_warrior" or "dwarf_steam_tank" or
        "dwarf_war_mountain" => TroopRole.Shield,
        "human_militia" or "human_pikeman" or "elf_young_warrior" or "elf_centaur" or
        "dwarf_miner" or "dwarf_longbeard" => TroopRole.Pike,
        "human_skirmisher" or "human_shadow_assassin" or "elf_scout" or "elf_forest_wolf" or
        "elf_war_dancer" or "dwarf_hound" or "dwarf_spider" => TroopRole.Raider,
        "human_ranger" or "human_royal_griffin" or "human_templar_knight" or "human_dragon_knight" or
        "elf_stag_knight" or "elf_unicorn" or "dwarf_mine_cart" or "dwarf_steel_ram" => TroopRole.Charger,
        "archer_001" or "human_musketeer" or "elf_huntress" or "elf_wind_guardian" or
        "dwarf_gunner" or "dwarf_balloon" or "dwarf_airship" => TroopRole.Marksman,
        "human_catapult" or "human_artillery_mage" or "elf_elementalist" or "dwarf_cannon" or
        "dwarf_demolitionist" or "dwarf_firework" or "dwarf_giant_butcher" => TroopRole.Siege,
        "human_thug" or "human_crusader" or "human_champion_swordsman" or "elf_warrior" or
        "dwarf_hammerer" or "dwarf_rune_warrior" => TroopRole.Duelist,
        "human_spellblade" or "elf_sprite" or "elf_charm_witch" or "elf_raven_prophet" or
        "elf_moon_dragon" or "dwarf_alchemy_giant" => TroopRole.Mystic,
        "human_priest" or "human_battle_angel" or "elf_fairy" or "elf_nature_spirit" or
        "elf_dream_guardian" or "dwarf_probe_robot" or "dwarf_nanobot" => TroopRole.Support,
        _ => TroopRole.None
    };

    internal static string Description(TroopRole role) => role switch
    {
        TroopRole.Shield => "重卫 · 受到远程攻击伤害 −15%",
        TroopRole.Pike => "拒马 · 对冲锋兵伤害 +20%",
        TroopRole.Raider => "突袭 · 对中后排伤害 +15%",
        TroopRole.Charger => "冲锋 · 前两回合对非拒马单位伤害 +12%",
        TroopRole.Marksman => "追猎 · 对生命低于一半的敌人伤害 +15%",
        TroopRole.Siege => "破壁 · 对重卫伤害 +20%",
        TroopRole.Duelist => "缠斗 · 第三回合起对近战伤害 +12%",
        TroopRole.Mystic => "破魔 · 对魔法攻击单位伤害 +15%",
        TroopRole.Support => "庇护 · 生命低于一半时受到攻击伤害 −12%",
        _ => ""
    };

    internal static float DamageFactor(BattleActor source, BattleActor target, int round)
    {
        var defender = target.Role;
        float attack = source.Role switch
        {
            TroopRole.Pike when defender == TroopRole.Charger => 1.20f,
            TroopRole.Raider when target.position != UnitPosition.Front => 1.15f,
            TroopRole.Charger when round <= 2 && defender != TroopRole.Pike => 1.12f,
            TroopRole.Marksman when target.health * 2 < target.maxHealth => 1.15f,
            TroopRole.Siege when defender == TroopRole.Shield => 1.20f,
            TroopRole.Duelist when round >= 3 && target.attackMethod == AttackMethod.Melee => 1.12f,
            TroopRole.Mystic when target.attackType == AttackType.Magic => 1.15f,
            _ => 1f
        };
        if (defender == TroopRole.Shield && source.attackMethod == AttackMethod.Ranged) return attack * .85f;
        if (defender == TroopRole.Support && target.health * 2 < target.maxHealth) return attack * .88f;
        return attack;
    }
}
