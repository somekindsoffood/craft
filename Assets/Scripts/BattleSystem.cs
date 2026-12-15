using System;
using System.Collections.Generic;
using UnityEngine;

public enum BattleTeam
{
    Left,
    Right
}

public enum BattlePhase
{
    NotStarted,
    RoundStart,
    ActionStart,
    Action,
    ActionEnd,
    BuffTick,
    RoundEnd,
    BuffResolution,
    WaitingForNextRound,
    Finished
}

public enum BattleStatus
{
    NotStarted,
    Running,
    LeftVictory,
    RightVictory,
    Draw
}

public enum BattleEventType
{
    BattleStarted,
    RoundStarted,
    SkillTriggered,
    ActionStarted,
    AttackMissed,
    AttackHit,
    CounterAttack,
    MoraleChanged,
    Routed,
    UnitDefeated,
    ActionEnded,
    BuffTicked,
    RoundEnded,
    BuffExpired,
    BattleEnded,
    Healed
}

[Serializable]
public sealed class BattleRules
{
    public int maxRounds = 1000;
    public float moraleDamageRatio = 0.25f;
    public int minimumDamage = 1;
    public int roundEndMoraleLoss = 2;
    public int collapseMoraleLoss = 2;
    public int collapseRandomTargetCount = 5;
    public int collapseSamePositionTargetCount = 2;

    public void Normalize()
    {
        maxRounds = Mathf.Max(1, maxRounds);
        moraleDamageRatio = Mathf.Max(0f, moraleDamageRatio);
        minimumDamage = Mathf.Max(0, minimumDamage);
        roundEndMoraleLoss = Mathf.Max(0, roundEndMoraleLoss);
        collapseMoraleLoss = Mathf.Max(0, collapseMoraleLoss);
        collapseRandomTargetCount = Mathf.Max(0, collapseRandomTargetCount);
        collapseSamePositionTargetCount = Mathf.Max(0, collapseSamePositionTargetCount);
    }
}

[Serializable]
public sealed class BattleBuff
{
    public string id;
    public string displayName;
    public int remainingRounds;
    public int attackPowerModifier;
    public int magicPowerModifier;
    public int physicalDefenseModifier;
    public int magicDefenseModifier;
    public int speedModifier;
    public int attackEfficiencyModifier;

    public bool IsExpired => remainingRounds <= 0;

    public BattleBuff(string buffId, string name, int duration)
    {
        id = string.IsNullOrWhiteSpace(buffId) ? Guid.NewGuid().ToString("N") : buffId;
        displayName = string.IsNullOrWhiteSpace(name) ? "未命名效果" : name;
        remainingRounds = Mathf.Max(0, duration);
    }

    public BattleBuff Copy()
    {
        return new BattleBuff(id, displayName, remainingRounds)
        {
            attackPowerModifier = attackPowerModifier,
            magicPowerModifier = magicPowerModifier,
            physicalDefenseModifier = physicalDefenseModifier,
            magicDefenseModifier = magicDefenseModifier,
            speedModifier = speedModifier,
            attackEfficiencyModifier = attackEfficiencyModifier
        };
    }
}

[Serializable]
public sealed class BattleActor
{
    public int runtimeId;
    // 同兵种的多支编队可能共用兵种 ID，保留各自的来源以匹配实时兵力。
    public WarbandEntry SourceFormation { get; internal set; }
    public BattleTeam team;
    public string sourceId;
    public string displayName;
    public string sideName;
    public bool isCharacter;

    public int health;
    public int maxHealth;
    public int morale;
    public int maxMorale;
    public int attackPower;
    public int magicPower;
    public int physicalDefense;
    public int magicDefense;
    public int shield;
    public int physicalDamageReduction;
    public int magicDamageReduction;
    public int meleeDamageReduction;
    public int rangedDamageReduction;
    public AttackMethod attackMethod;
    public AttackType attackType;
    public int attackCount;
    public int attackTargetCount;
    public int attackEfficiency;
    public int meleeCounterCount;
    public int meleeCounterTargetCount;
    public int meleeCounterEfficiency;
    public int rangedCounterCount;
    public int rangedCounterTargetCount;
    public int rangedCounterEfficiency;
    public int breakthroughEfficiency;
    public int guardEfficiency;
    public UnitPosition position;
    public int attackRange;
    public int speed;
    public int maxRecoveryRate = 50;
    public int criticalChance = 5;
    public int criticalDamage = 150;
    public int StartingHealth { get; private set; }
    public int RecoveredHealth { get; private set; }
    public int WoundedCount { get; private set; }
    public int DeadCount => isCharacter ? 0 : stackCount - RemainingStackCount - WoundedCount;
    public int RecoverableHealth
    {
        get
        {
            if (IsRouted || morale <= 0 || (isCharacter && !IsAlive)) return 0;
            int cap = isCharacter
                ? (int)((long)maxHealth * maxRecoveryRate / 100) - RecoveredHealth
                : (RemainingStackCount + WoundedCount) * unitMaxHealth - health;
            return Mathf.Max(0, Mathf.Min(cap, StartingHealth - health));
        }
    }

    internal string TakeHealthDamage(int amount, System.Random rng)
    {
        int before = RemainingStackCount;
        health = Mathf.Max(0, health - Mathf.Max(0, amount));
        int lost = before - RemainingStackCount;
        if (isCharacter || lost <= 0) return "";
        int wounded = 0;
        for (int i = 0; i < lost; i++)
            if (rng.Next(100) < maxRecoveryRate) wounded++;
        WoundedCount += wounded;
        return $"，负伤 {wounded}，阵亡 {lost - wounded}，剩余 {RemainingStackCount}";
    }

    internal int Recover(int requested)
    {
        int gain = Mathf.Min(requested, RecoverableHealth);
        if (gain <= 0) return 0;
        int before = RemainingStackCount;
        health += gain;
        RecoveredHealth += gain;
        if (!isCharacter) WoundedCount -= RemainingStackCount - before;
        return gain;
    }

    // 士气 100 时围绕正常伤害浮动，低士气压低下限，高士气提高上限。
    public float MoraleFactor => Mathf.Clamp(morale, 0, 150) / 100f;
    public float ProcChance(float baseline) => Mathf.Clamp(baseline * MoraleFactor, 0f, 100f);

    public bool isInjured;
    // 负值表示开战时压制敌方士气（来自装饰共鸣）。
    public int enemyMorale;

    // 英雄无敌式堆叠：一个编队作为一个单位堆叠行动
    public int stackCount = 1;       // 编队初始数量
    public int unitMaxHealth = 1;    // 单体最大生命（用于计算剩余数量）

    public List<GameSkill> skills = new();
    public List<BattleBuff> buffs = new();
    public int meleeCounterRemaining;
    public int rangedCounterRemaining;

    public bool IsAlive => health > 0;
    public bool IsInjured => isInjured;
    public bool isRouted;
    public bool collapseEffectTriggered;
    public bool IsRouted => isRouted;
    public bool IsActive => IsAlive && !isRouted;

    /// <summary>剩余堆叠数量（按剩余生命与单体生命比例向上取整）。</summary>
    public int RemainingStackCount => Mathf.Clamp(
        Mathf.CeilToInt(health / (float)Mathf.Max(1, unitMaxHealth)), 0, Mathf.Max(1, stackCount));
    public string AttackMethodLabel => attackMethod switch
    {
        AttackMethod.Melee => "近战",
        AttackMethod.Ranged => "远程",
        AttackMethod.Mixed => "混合",
        _ => attackMethod.ToString()
    };
    /// <summary>用于日志的阵营标签，如「我方」「敌方」。</summary>
    public string SideLabel => string.IsNullOrWhiteSpace(sideName)
        ? (team == BattleTeam.Left ? "我方" : "敌方")
        : sideName;
    public string AttackTypeLabel => attackType switch
    {
        AttackType.Physical => "物理",
        AttackType.Magic => "魔法",
        AttackType.Mixed => "混合",
        _ => attackType.ToString()
    };
    public bool PreventsMoraleLoss
    {
        get
        {
            foreach (GameSkill skill in skills)
            {
                if (skill != null && skill.type == SkillType.Combat && skill.preventsMoraleLoss)
                {
                    return true;
                }
            }

            return false;
        }
    }
    // 入场攻击力已按初始人数求和。损失和救回士兵时同步缩放，英雄始终按单人计算。
    private int ActivePower(int fullPower) => isCharacter || stackCount <= 1 ? fullPower :
        Mathf.RoundToInt(fullPower * (RemainingStackCount / (float)stackCount));
    public int EffectiveAttackPower => Mathf.Max(0, ActivePower(attackPower) + GetBuffModifier(BuffModifier.AttackPower));
    public int EffectiveMagicPower => Mathf.Max(0, ActivePower(magicPower) + GetBuffModifier(BuffModifier.MagicPower));
    public int EffectivePhysicalDefense => Mathf.Max(0,
        physicalDefense + GetBuffModifier(BuffModifier.PhysicalDefense));
    public int EffectiveMagicDefense => Mathf.Max(0,
        magicDefense + GetBuffModifier(BuffModifier.MagicDefense));
    public int EffectiveSpeed => Mathf.Max(0, speed + GetBuffModifier(BuffModifier.Speed));
    public int EffectiveAttackEfficiency => Mathf.Max(0,
        attackEfficiency + GetBuffModifier(BuffModifier.AttackEfficiency));

    public bool PreventsCounter
    {
        get
        {
            foreach (GameSkill skill in skills)
            {
                if (skill != null && skill.type == SkillType.Combat && skill.preventsCounter)
                {
                    return true;
                }
            }

            return false;
        }
    }

    public bool PreventsAttack
    {
        get
        {
            foreach (GameSkill skill in skills)
            {
                if (skill != null && skill.type == SkillType.Combat && skill.preventsAttack)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>计算被动技能对某项基础属性的数值增益（不受限、可叠加）。</summary>
    public int GetPassiveAttributeBonus(BattleSkillEffect effect)
    {
        int total = 0;
        foreach (GameSkill skill in skills)
        {
            if (skill == null || skill.type != SkillType.Combat || skill.effect != effect) continue;
            total += skill.effectValue;
        }

        return total;
    }

    public int EffectiveMaxHealth => Mathf.Max(1, maxHealth +
        Mathf.RoundToInt(maxHealth * GetPassiveAttributeBonus(BattleSkillEffect.MaxHealthPercent) / 100f));
    public int EffectiveMoraleBonus => GetPassiveAttributeBonus(BattleSkillEffect.MoraleBonus);
    public int EffectiveAttackBonus => Mathf.RoundToInt(attackPower *
        GetPassiveAttributeBonus(BattleSkillEffect.AttackPercent) / 100f);
    public int EffectiveAttackFromMagic => Mathf.RoundToInt(magicPower *
        GetPassiveAttributeBonus(BattleSkillEffect.AttackFromMagic) / 100f);
    public int EffectiveMagicDefenseFromDefense => Mathf.RoundToInt(physicalDefense *
        GetPassiveAttributeBonus(BattleSkillEffect.MagicDefenseFromDefense) / 100f);
    public int EffectiveShieldBonus => Mathf.RoundToInt(maxHealth *
        GetPassiveAttributeBonus(BattleSkillEffect.ShieldPercent) / 100f);
    public int EffectivePhysicalReductionBonus =>
        GetPassiveAttributeBonus(BattleSkillEffect.PhysicalReduction);
    public int EffectiveMagicReductionBonus =>
        GetPassiveAttributeBonus(BattleSkillEffect.MagicReduction);
    public int EffectiveMeleeReductionBonus =>
        GetPassiveAttributeBonus(BattleSkillEffect.MeleeReduction);
    public int EffectiveRangedReductionBonus =>
        GetPassiveAttributeBonus(BattleSkillEffect.RangedReduction);
    public int EffectiveMeleeCounterCountBonus =>
        GetPassiveAttributeBonus(BattleSkillEffect.MeleeCounterCount);
    public int EffectiveMeleeCounterEfficiencyBonus =>
        GetPassiveAttributeBonus(BattleSkillEffect.MeleeCounterEfficiency);
    public int EffectiveRangedCounterCountBonus =>
        GetPassiveAttributeBonus(BattleSkillEffect.RangedCounterCount);
    public int EffectiveRangedCounterEfficiencyBonus =>
        GetPassiveAttributeBonus(BattleSkillEffect.RangedCounterEfficiency);
    public int EffectiveMeleeAttackCountBonus =>
        GetPassiveAttributeBonus(BattleSkillEffect.MeleeAttackCount);
    public int EffectiveRangedAttackCountBonus =>
        GetPassiveAttributeBonus(BattleSkillEffect.RangedAttackCount);
    public int EffectiveBreakthroughBonus =>
        GetPassiveAttributeBonus(BattleSkillEffect.BreakthroughEfficiency);
    public int EffectiveGuardBonus =>
        GetPassiveAttributeBonus(BattleSkillEffect.GuardEfficiency);
    public int EffectiveSpeedBonus =>
        GetPassiveAttributeBonus(BattleSkillEffect.SpeedBonus);
    public int EffectiveMaxRecoveryRateBonus =>
        GetPassiveAttributeBonus(BattleSkillEffect.MaxRecoveryRateBonus);
    public int EffectiveMoraleDamageOnAttack =>
        GetPassiveAttributeBonus(BattleSkillEffect.MoraleDamageOnAttack);

    public void ResetRoundCounters()
    {
        meleeCounterRemaining = Mathf.Max(0, meleeCounterCount + EffectiveMeleeCounterCountBonus);
        rangedCounterRemaining = Mathf.Max(0, rangedCounterCount + EffectiveRangedCounterCountBonus);
    }

    /// <summary>将永久被动技能（effectDuration=0 的数值型效果）结算进基础属性。</summary>
    public void ApplyPermanentPassives()
    {
        int missing = maxHealth - health;
        int bonus = GetPassiveAttributeBonus(BattleSkillEffect.MaxHealthPercent);
        if (isCharacter)
        {
            maxHealth = EffectiveMaxHealth;
            unitMaxHealth = maxHealth;
        }
        else
        {
            unitMaxHealth += Mathf.RoundToInt(unitMaxHealth * bonus / 100f);
            maxHealth = unitMaxHealth * stackCount;
        }
        if (!isCharacter || missing == 0)
            health = health <= 0 ? 0 : Mathf.Clamp(maxHealth - missing, 0, maxHealth);
        StartingHealth = health;
        maxRecoveryRate = Mathf.Clamp(maxRecoveryRate + EffectiveMaxRecoveryRateBonus, 0, 100);
        int moraleBonus = EffectiveMoraleBonus;
        maxMorale += moraleBonus;
        morale = Mathf.Clamp(morale + moraleBonus, 0, maxMorale);
        attackPower += EffectiveAttackBonus + EffectiveAttackFromMagic;
        magicPower += Mathf.RoundToInt(magicPower * GetPassiveAttributeBonus(BattleSkillEffect.MagicPercent) / 100f);
        criticalChance = Mathf.Clamp(criticalChance + GetPassiveAttributeBonus(BattleSkillEffect.CriticalChance), 0, 100);
        criticalDamage += GetPassiveAttributeBonus(BattleSkillEffect.CriticalDamage);
        magicDefense += EffectiveMagicDefenseFromDefense;
        shield += EffectiveShieldBonus;
        physicalDamageReduction = Mathf.Clamp(physicalDamageReduction + EffectivePhysicalReductionBonus, 0, 100);
        magicDamageReduction = Mathf.Clamp(magicDamageReduction + EffectiveMagicReductionBonus, 0, 100);
        meleeDamageReduction = Mathf.Clamp(meleeDamageReduction + EffectiveMeleeReductionBonus, 0, 100);
        rangedDamageReduction = Mathf.Clamp(rangedDamageReduction + EffectiveRangedReductionBonus, 0, 100);
        breakthroughEfficiency += EffectiveBreakthroughBonus;
        guardEfficiency += EffectiveGuardBonus;
        speed += EffectiveSpeedBonus;
    }

    public void AddBuff(BattleBuff buff)
    {
        if (buff != null) buffs.Add(buff);
    }

    public void TickBuffs()
    {
        foreach (BattleBuff buff in buffs)
        {
            if (buff != null) buff.remainingRounds--;
        }
    }

    public List<BattleBuff> RemoveExpiredBuffs()
    {
        var expired = new List<BattleBuff>();
        for (int index = buffs.Count - 1; index >= 0; index--)
        {
            BattleBuff buff = buffs[index];
            if (buff == null || buff.IsExpired)
            {
                if (buff != null) expired.Add(buff);
                buffs.RemoveAt(index);
            }
        }

        return expired;
    }

    private int GetBuffModifier(BuffModifier modifier)
    {
        int value = 0;
        foreach (BattleBuff buff in buffs)
        {
            if (buff == null || buff.IsExpired) continue;

            value += modifier switch
            {
                BuffModifier.AttackPower => buff.attackPowerModifier,
                BuffModifier.MagicPower => buff.magicPowerModifier,
                BuffModifier.PhysicalDefense => buff.physicalDefenseModifier,
                BuffModifier.MagicDefense => buff.magicDefenseModifier,
                BuffModifier.Speed => buff.speedModifier,
                BuffModifier.AttackEfficiency => buff.attackEfficiencyModifier,
                _ => 0
            };
        }

        return value;
    }

    public static BattleActor FromCharacter(GameCharacter source, BattleTeam team, int id)
    {
        if (source == null || source.HasProductionProfession) return null;
        EquipmentCombatStats equipment = source.GetEquipmentCombatStats();
        int effectiveMaxHealth = source.maxHealth + equipment.health;
        int effectiveMaxMorale = source.maxMorale + equipment.morale;

        var actor = new BattleActor
        {
            runtimeId = id,
            team = team,
            sourceId = source.id,
            displayName = source.displayName,
            isCharacter = true,
            unitMaxHealth = effectiveMaxHealth,
            health = EffectiveCurrentHealth(source.health, source.maxHealth, equipment.health),
            maxHealth = effectiveMaxHealth,
            morale = Mathf.Clamp(source.morale + equipment.morale, 0, effectiveMaxMorale),
            maxMorale = effectiveMaxMorale,
            attackPower = source.attackPower + equipment.attackPower,
            magicPower = source.magicPower + equipment.magicPower,
            physicalDefense = source.physicalDefense + equipment.physicalDefense,
            magicDefense = source.magicDefense + equipment.magicDefense,
            shield = source.shield + equipment.shield,
            physicalDamageReduction = source.physicalDamageReduction + equipment.physicalDamageReduction,
            magicDamageReduction = source.magicDamageReduction + equipment.magicDamageReduction,
            meleeDamageReduction = source.meleeDamageReduction + equipment.meleeDamageReduction,
            rangedDamageReduction = source.rangedDamageReduction + equipment.rangedDamageReduction,
            attackMethod = source.attackMethod,
            attackType = source.attackType,
            attackCount = source.attackCount,
            attackTargetCount = source.attackTargetCount,
            attackEfficiency = source.attackEfficiency + equipment.attackEfficiency,
            meleeCounterCount = source.meleeCounterCount,
            meleeCounterTargetCount = source.meleeCounterTargetCount,
            meleeCounterEfficiency = source.meleeCounterEfficiency + equipment.meleeCounterEfficiency,
            rangedCounterCount = source.rangedCounterCount,
            rangedCounterTargetCount = source.rangedCounterTargetCount,
            rangedCounterEfficiency = source.rangedCounterEfficiency + equipment.rangedCounterEfficiency,
            breakthroughEfficiency = source.breakthroughEfficiency + equipment.breakthroughEfficiency,
            guardEfficiency = source.guardEfficiency + equipment.guardEfficiency,
            position = source.position,
            attackRange = source.attackRange,
            speed = source.speed + equipment.speed,
            maxRecoveryRate = Mathf.Clamp(source.maxRecoveryRate + equipment.maxRecoveryRate, 0, 100),
            criticalChance = source.criticalChance + equipment.criticalChance,
            criticalDamage = source.criticalDamage + equipment.criticalDamage,
            isInjured = source.isInjured,
            isRouted = false,
            collapseEffectTriggered = false,
            enemyMorale = equipment.enemyMorale
        };
        CopyUnlockedSkills(source, actor.skills);
        actor.ApplyPermanentPassives();
        actor.ResetRoundCounters();
        return actor;
    }

    public static BattleActor FromUnit(GameUnit source, BattleTeam team, int id)
    {
        return FromUnitStack(source, team, id, 1);
    }

    /// <summary>
    /// 将一个编队作为一个堆叠单位（英雄无敌式）：
    /// 攻击力与生命值随编队数量缩放，防御不叠加。
    /// </summary>
    public static BattleActor FromUnitStack(GameUnit source, BattleTeam team, int id, int stackCount)
    {
        if (source == null) return null;

        int count = Mathf.Max(1, stackCount);
        EquipmentCombatStats equipment = source.GetEquipmentCombatStats(
            Mathf.Max(1, source.formationCount));
        int effectiveUnitMaxHealth = source.maxHealth + equipment.health;
        int effectiveUnitHealth = EffectiveCurrentHealth(source.health, source.maxHealth, equipment.health);
        var actor = new BattleActor
        {
            runtimeId = id,
            team = team,
            sourceId = source.PlayerFormationKey ?? source.id,
            displayName = source.displayName,
            isCharacter = false,
            health = effectiveUnitHealth + effectiveUnitMaxHealth * (count - 1),
            maxHealth = effectiveUnitMaxHealth * count,
            unitMaxHealth = effectiveUnitMaxHealth,
            stackCount = count,
            morale = Mathf.Clamp(source.morale + equipment.morale, 0,
                source.maxMorale + equipment.morale),
            maxMorale = source.maxMorale + equipment.morale,
            attackPower = (source.attackPower + equipment.attackPower) * count,
            magicPower = (source.magicPower + equipment.magicPower) * count,
            physicalDefense = source.physicalDefense + equipment.physicalDefense,
            magicDefense = source.magicDefense + equipment.magicDefense,
            shield = source.shield + equipment.shield,
            physicalDamageReduction = source.physicalDamageReduction + equipment.physicalDamageReduction,
            magicDamageReduction = source.magicDamageReduction + equipment.magicDamageReduction,
            meleeDamageReduction = source.meleeDamageReduction + equipment.meleeDamageReduction,
            rangedDamageReduction = source.rangedDamageReduction + equipment.rangedDamageReduction,
            attackMethod = source.attackMethod,
            attackType = source.attackType,
            attackCount = source.attackCount,
            attackTargetCount = source.attackTargetCount,
            attackEfficiency = source.attackEfficiency + equipment.attackEfficiency,
            meleeCounterCount = source.meleeCounterCount,
            meleeCounterTargetCount = source.meleeCounterTargetCount,
            meleeCounterEfficiency = source.meleeCounterEfficiency + equipment.meleeCounterEfficiency,
            rangedCounterCount = source.rangedCounterCount,
            rangedCounterTargetCount = source.rangedCounterTargetCount,
            rangedCounterEfficiency = source.rangedCounterEfficiency + equipment.rangedCounterEfficiency,
            breakthroughEfficiency = source.breakthroughEfficiency + equipment.breakthroughEfficiency,
            guardEfficiency = source.guardEfficiency + equipment.guardEfficiency,
            position = source.position,
            attackRange = source.attackRange,
            speed = source.speed + equipment.speed,
            maxRecoveryRate = Mathf.Clamp(source.maxRecoveryRate + equipment.maxRecoveryRate, 0, 100),
            criticalChance = source.criticalChance + equipment.criticalChance,
            criticalDamage = source.criticalDamage + equipment.criticalDamage,
            isInjured = source.isInjured,
            isRouted = false,
            collapseEffectTriggered = false,
            enemyMorale = equipment.enemyMorale
        };
        CopyUnlockedSkills(source, actor.skills);
        actor.ApplyPermanentPassives();
        actor.ResetRoundCounters();
        return actor;
    }

    private static int EffectiveCurrentHealth(int currentHealth, int baseMaxHealth, int equipmentHealth)
    {
        if (currentHealth <= 0) return 0;
        return Mathf.Clamp(currentHealth + equipmentHealth, 0, baseMaxHealth + equipmentHealth);
    }

    private static void CopyUnlockedSkills(GameUnit source, List<GameSkill> target)
    {
        if (source?.skills == null) return;
        foreach (GameSkill skill in source.skills)
        {
            if (skill == null || !source.IsSkillUnlocked(skill)) continue;
            GameSkill copy = skill.Copy();
            copy.effectValue = source.SkillValue(skill);
            target.Add(copy);
        }
    }

    private static void CopyUnlockedSkills(GameCharacter source, List<GameSkill> target)
    {
        if (source?.skills == null) return;
        foreach (GameSkill skill in source.skills)
        {
            if (skill == null || !source.IsSkillUnlocked(skill)) continue;
            // 旧版快照中这两类技能只保存了名称和 ID。
            GameSkill current = skill.effect == BattleSkillEffect.None &&
                (skill.id?.StartsWith("revive_") == true || skill.id?.StartsWith("battlefield_aid_") == true)
                ? SkillRegistry.CreateInstance(skill.id, skill.level) : null;
            target.Add(current ?? skill.Copy());
        }
    }

    private enum BuffModifier
    {
        AttackPower,
        MagicPower,
        PhysicalDefense,
        MagicDefense,
        Speed,
        AttackEfficiency
    }
}

[Serializable]
public sealed class BattleEvent
{
    public int round;
    public BattlePhase phase;
    public BattleEventType type;
    [NonSerialized] public BattleTeam? sourceTeam;
    [NonSerialized] public BattleTeam? targetTeam;
    public string sourceName;
    public string targetName;
    public int sourceId;
    public int targetId;
    public string description;
    public int value;
}

public sealed class BattleSkillContext
{
    public BattleSystem Battle { get; }
    public BattleActor Source { get; }
    public GameSkill Skill { get; }
    public BattleSkillTriggerTiming Timing { get; }

    public BattleSkillContext(BattleSystem battle, BattleActor source, GameSkill skill,
        BattleSkillTriggerTiming timing)
    {
        Battle = battle;
        Source = source;
        Skill = skill;
        Timing = timing;
    }

    public void AddBuff(BattleBuff buff)
    {
        Source?.AddBuff(buff);
    }

    /// <summary>
    /// 技能伤害结算：基础伤害 = 攻击力² /（攻击力 + 防御力）× 2
    /// 技能伤害 = 基础伤害 × 技能伤害系数
    /// 最终伤害 = 技能伤害 ×（1 - 物理/魔法减伤）×（1 - 近战/远程减伤）
    /// </summary>
    public int DealSkillDamage(BattleActor target)
    {
        if (Battle == null || Source == null || target == null)
        {
            return 0;
        }

        return Battle.ApplySkillDamage(Source, target, Skill?.damageCoefficient ?? 1f);
    }
}

public sealed class BattleSystem : IDisposable
{
    private readonly List<BattleActor> actors = new();
    private readonly List<BattleEvent> events = new();
    private readonly BattleRules rules;
    private readonly System.Random random;
    private bool started;
    private List<BattleActor> actionOrder = new();
    private int actionIndex;

    public GameWarband LeftWarband { get; }
    public GameWarband RightWarband { get; }
    public IReadOnlyList<BattleActor> Actors => actors;
    public IReadOnlyList<BattleEvent> Events => events;
    public BattleRules Rules => rules;
    public int Round { get; private set; }
    public BattlePhase Phase { get; private set; } = BattlePhase.NotStarted;
    public BattleStatus Status { get; private set; } = BattleStatus.NotStarted;
    public BattleActor CurrentActor { get; private set; }

    public event Action<BattleEvent> EventRaised;
    public event Action<BattleSkillContext> SkillTriggered;

    public BattleSystem(GameWarband left, GameWarband right, BattleRules battleRules = null,
        int? randomSeed = null)
    {
        LeftWarband = left;
        RightWarband = right;
        rules = battleRules ?? new BattleRules();
        rules.Normalize();
        random = randomSeed.HasValue ? new System.Random(randomSeed.Value) : new System.Random();
    }

    public bool Start()
    {
        if (started || LeftWarband == null || RightWarband == null ||
            LeftWarband == RightWarband)
        {
            return false;
        }

        actors.Clear();
        events.Clear();
        Round = 0;
        Phase = BattlePhase.RoundStart;
        Status = BattleStatus.Running;
        started = true;

        AddWarbandActors(LeftWarband, BattleTeam.Left);
        AddWarbandActors(RightWarband, BattleTeam.Right);
        Emit(BattleEventType.BattleStarted, null, null, "战斗开始。", 0);
        foreach (BattleActor ally in actors)
        {
            if ((ally.SourceFormation.unit?.race ?? ally.SourceFormation.character.race) != UnitRace.Human) continue;
            int aid = 0;
            foreach (BattleActor healer in actors)
                if (healer.team == ally.team && healer.IsActive)
                    aid = Mathf.Max(aid, healer.GetPassiveAttributeBonus(BattleSkillEffect.FieldMedicine));
            ally.maxRecoveryRate = Mathf.Min(100, ally.maxRecoveryRate + aid);
        }
        ApplyEnemyMoralePressure();
        ResolveInitialMoraleState();
        ResolveBattleStatus();
        return true;
    }

    public bool ExecuteRound()
    {
        if (!BeginRound())
        {
            return false;
        }

        while (Status == BattleStatus.Running && Phase != BattlePhase.WaitingForNextRound)
        {
            if (!AdvanceOneAction())
            {
                break;
            }
        }

        return true;
    }

    /// <summary>
    /// 开始新的一回合：回合计数 +1，重置反击次数，触发回合开始技能。
    /// </summary>
    public bool BeginRound()
    {
        if (!started || Status != BattleStatus.Running)
        {
            return false;
        }

        if (Round >= rules.maxRounds)
        {
            Finish(BattleStatus.Draw, "达到最大回合数，战斗结束。");
            return false;
        }

        Round++;
        Phase = BattlePhase.RoundStart;
        Emit(BattleEventType.RoundStarted, null, null, $"第 {Round} 回合开始。", 0);
        foreach (BattleActor actor in actors)
        {
            if (actor.IsActive) actor.ResetRoundCounters();
        }

        TriggerSkills(GetActiveActorsBySpeed(), BattleSkillTriggerTiming.RoundStart);
        if (ResolveBattleStatus()) return false;

        Phase = BattlePhase.Action;
        actionOrder = GetActiveActorsBySpeed();
        actionIndex = 0;
        return true;
    }

    /// <summary>
    /// 推进一个单位的完整行动（行动开始 → 攻击 → 行动结束 → Buff 结算）。
    /// 当所有单位行动完毕后，执行回合结束阶段（回合结束技能、士气损失、Buff 移除）。
    /// </summary>
    public bool AdvanceOneAction()
    {
        if (!started || Status != BattleStatus.Running)
        {
            return false;
        }

        CurrentActor = null;

        // 依次执行尚未行动的单位
        while (actionIndex < actionOrder.Count)
        {
            BattleActor actor = actionOrder[actionIndex];
            actionIndex++;
            if (!actor.IsActive)
            {
                continue;
            }

            CurrentActor = actor;
            Phase = BattlePhase.ActionStart;
            Emit(BattleEventType.ActionStarted, actor, null,
                $"{ActorLabel(actor)} 开始行动（速度 {actor.EffectiveSpeed}，攻击方式 {actor.AttackMethodLabel}，攻击类型 {actor.AttackTypeLabel}）。", 0);
            TriggerSkills(new List<BattleActor> { actor }, BattleSkillTriggerTiming.ActionStart);

            if (actor.IsActive)
            {
                Phase = BattlePhase.Action;
                PerformAttack(actor);
            }

            if (Status != BattleStatus.Running)
            {
                CurrentActor = null;
                return true;
            }

            Phase = BattlePhase.ActionEnd;
            TriggerSkills(new List<BattleActor> { actor }, BattleSkillTriggerTiming.ActionEnd);

            Phase = BattlePhase.BuffTick;
            actor.TickBuffs();
            Emit(BattleEventType.BuffTicked, actor, null,
                $"{ActorLabel(actor)} 的 Buff 持续回合减少。", 0);
            ResolveBattleStatus();
            CurrentActor = null;
            return Status == BattleStatus.Running;
        }

        // 所有单位行动完毕，进入回合结束阶段
        if (Status != BattleStatus.Running)
        {
            return true;
        }

        Phase = BattlePhase.RoundEnd;
        TriggerSkills(GetActiveActorsBySpeed(), BattleSkillTriggerTiming.RoundEnd);
        ApplyRoundEndMoraleLoss();

        Phase = BattlePhase.BuffResolution;
        foreach (BattleActor actor in actors)
        {
            foreach (BattleBuff expired in actor.RemoveExpiredBuffs())
            {
                Emit(BattleEventType.BuffExpired, actor, null,
                    $"{ActorLabel(actor)} 的 Buff「{expired.displayName}」消失。", 0);
            }
        }

        Emit(BattleEventType.RoundEnded, null, null, $"第 {Round} 回合结束。", 0);
        if (ResolveBattleStatus()) return true;
        Phase = BattlePhase.WaitingForNextRound;
        return true;
    }

    public BattleStatus RunToCompletion()
    {
        if (!started && !Start()) return BattleStatus.Draw;
        while (Status == BattleStatus.Running)
        {
            if (!ExecuteRound()) break;
        }

        return Status;
    }

    public void Dispose()
    {
        actors.Clear();
        events.Clear();
    }

    /// <summary>获取某团队所有单位（含已溃逃但未阵亡的单位，用于阵型显示）。</summary>
    public List<BattleActor> GetActorsByTeam(BattleTeam team)
    {
        var result = new List<BattleActor>();
        foreach (BattleActor actor in actors)
        {
            if (actor.team == team) result.Add(actor);
        }

        return result;
    }

    public List<BattleActor> GetFrontLine(BattleTeam team)
    {
        return GetLine(team, UnitPosition.Front);
    }

    public List<BattleActor> GetMiddleLine(BattleTeam team)
    {
        return GetLine(team, UnitPosition.Middle);
    }

    public List<BattleActor> GetBackLine(BattleTeam team)
    {
        return GetLine(team, UnitPosition.Back);
    }

    private List<BattleActor> GetLine(BattleTeam team, UnitPosition position)
    {
        var result = new List<BattleActor>();
        foreach (BattleActor actor in actors)
        {
            if (actor.team == team && actor.position == position) result.Add(actor);
        }

        return result;
    }

    private void AddWarbandActors(GameWarband warband, BattleTeam team)
    {
        foreach (WarbandEntry entry in warband.CombatFormations)
        {
            if (entry == null) continue;

            if (entry.IsCharacter)
            {
                BattleActor actor = BattleActor.FromCharacter(entry.character, team, actors.Count);
                if (actor != null)
                {
                    actor.SourceFormation = entry;
                    actor.sideName = warband.displayName;
                    actors.Add(actor);
                }
            }
            else if (entry.IsUnit)
            {
                // 英雄无敌式堆叠：一个编队作为一个单位（数量 = quantity）
                BattleActor actor = BattleActor.FromUnitStack(entry.unit, team, actors.Count,
                    Mathf.Max(1, entry.quantity));
                if (actor != null)
                {
                    actor.SourceFormation = entry;
                    actor.sideName = warband.displayName;
                    actors.Add(actor);
                }
            }
        }
    }

    private void PerformAttack(BattleActor attacker)
    {
        if (attacker.PreventsAttack)
        {
            Emit(BattleEventType.AttackMissed, attacker, null,
                $"{ActorLabel(attacker)} 无法发动普通攻击（不可攻击）。", 0);
            return;
        }

        int attackCount = Mathf.Max(0, attacker.attackCount +
            (attacker.attackMethod == AttackMethod.Melee
                ? attacker.EffectiveMeleeAttackCountBonus
                : attacker.EffectiveRangedAttackCountBonus));
        int targetCount = Mathf.Max(1, attacker.attackTargetCount);
        Emit(BattleEventType.ActionStarted, attacker, null,
            $"{ActorLabel(attacker)} 发动攻击：攻击 {attackCount} 次，每次 {targetCount} 个目标，射程 {attacker.attackRange}。", 0);
        var candidates = new List<BattleActor>();
        for (int attackIndex = 0; attackIndex < attackCount; attackIndex++)
        {
            for (int targetIndex = 0; targetIndex < targetCount; targetIndex++)
            {
                // 上一次命中可能已清空一排，连击和多目标攻击都要重新选取。
                CollectTargetsInRange(attacker, candidates);
                if (candidates.Count == 0)
                {
                    Emit(BattleEventType.AttackMissed, attacker, null,
                        $"{ActorLabel(attacker)} 没有射程内的敌方目标。", 0);
                    return;
                }

                BattleActor target = candidates[random.Next(candidates.Count)];
                int damage = ApplyDamage(attacker, target,
                    Mathf.Max(0f, attacker.EffectiveAttackEfficiency) / 100f, false);
                if (damage > 0 && target.IsActive && !attacker.PreventsCounter)
                {
                    TryCounter(target, attacker);
                }

                if (!attacker.IsActive) return;

                if (ResolveBattleStatus()) return;
            }
        }
    }

    private void TryCounter(BattleActor defender, BattleActor attacker)
    {
        if (defender == null || attacker == null || !defender.IsActive || !attacker.IsActive)
        {
            return;
        }

        bool useMelee = attacker.attackMethod == AttackMethod.Melee ||
            (attacker.attackMethod == AttackMethod.Mixed && defender.meleeCounterRemaining > 0);
        int efficiency;
        if (useMelee)
        {
            int counterCount = defender.meleeCounterCount + defender.EffectiveMeleeCounterCountBonus;
            if (defender.meleeCounterRemaining <= 0) return;
            defender.meleeCounterRemaining--;
            efficiency = defender.meleeCounterEfficiency + defender.EffectiveMeleeCounterEfficiencyBonus;
        }
        else
        {
            if (defender.rangedCounterRemaining <= 0) return;
            defender.rangedCounterRemaining--;
            efficiency = defender.rangedCounterEfficiency + defender.EffectiveRangedCounterEfficiencyBonus;
        }

        if (efficiency <= 0) return;
        string counterType = useMelee ? "近战反击" : "远程反击";
        Emit(BattleEventType.CounterAttack, defender, attacker,
            $"{ActorLabel(defender)} 对 {ActorLabel(attacker)} 发动{counterType}（反击效率 {efficiency}%）。", 0);
        int damage = ApplyDamage(defender, attacker,
            Mathf.Max(0f, defender.EffectiveAttackEfficiency) / 100f * efficiency / 100f,
            true);
    }

    private int ApplyDamage(BattleActor attacker, BattleActor target, float efficiencyScale,
        bool isCounter)
    {
        if (attacker == null || target == null || !attacker.IsActive || !target.IsActive)
        {
            return 0;
        }

        int damage = CalculateDamage(attacker, target, efficiencyScale, out bool critical);
        if (damage <= 0)
        {
            Emit(BattleEventType.AttackMissed, attacker, target,
                $"{ActorLabel(attacker)} 未能突破 {ActorLabel(target)} 的防御（未造成伤害）。", 0);
            return 0;
        }

        bool wasAlive = target.IsAlive;
        int shieldDamage = Mathf.Min(target.shield, damage);
        target.shield -= shieldDamage;
        int healthDamage = damage - shieldDamage;
        string stackText = target.TakeHealthDamage(healthDamage, random);
        int moraleDamage = CalculateMoraleLoss(target, Mathf.Min(damage, target.maxHealth));
        int actualMoraleDamage = ApplyMoraleLoss(target, moraleDamage, "受到伤害");

        // 士气打击：攻击时额外削减敌方士气
        int moraleStrike = isCounter ? 0 : attacker.EffectiveMoraleDamageOnAttack;
        if (moraleStrike > 0 && target.IsActive && RollSkill(attacker, 60))
        {
            int strikeLoss = ApplyMoraleLoss(target, moraleStrike, "士气打击");
            if (strikeLoss > 0)
            {
                actualMoraleDamage += strikeLoss;
            }
        }

        BattleEventType eventType = isCounter ? BattleEventType.CounterAttack : BattleEventType.AttackHit;
        string attackMethodText = attacker.attackMethod switch
        {
            AttackMethod.Melee => "近战攻击",
            AttackMethod.Ranged => "远程攻击",
            _ => "混合攻击"
        };
        string attackTypeText = attacker.attackType switch
        {
            AttackType.Physical => "物理",
            AttackType.Magic => "魔法",
            _ => "混合"
        };
        string actionText = isCounter ? "反击" : attackMethodText;
        string shieldText = shieldDamage > 0 ? $"，消耗护盾 {shieldDamage}" : string.Empty;
        string moraleDescription = actualMoraleDamage > 0
            ? $"，士气减少 {actualMoraleDamage}"
            : string.Empty;
        if (critical) actionText += "（暴击）";
        Emit(eventType, attacker, target,
            $"{ActorLabel(attacker)} {actionText} {ActorLabel(target)}：{attackTypeText}伤害 {damage} 点（剩余生命 {target.health}）{shieldText}{stackText}{moraleDescription}。",
            damage);

        if (wasAlive && !target.IsAlive)
        {
            HandleDefeat(target, attacker);
        }

        return damage;
    }

    /// <summary>
    /// 士气损失按受到伤害占最大生命值的比例计算，
    /// 避免堆叠编队的高额伤害导致士气瞬间归零。
    /// moraleDamageRatio 表示每损失 100% 最大生命值所损失的士气。
    /// </summary>
    private int CalculateMoraleLoss(BattleActor target, int damage)
    {
        if (target == null || target.maxHealth <= 0 || damage <= 0) return 0;
        float healthFraction = damage / (float)target.maxHealth;
        return Mathf.CeilToInt(healthFraction * rules.moraleDamageRatio * 100f);
    }

    private void ApplyRoundEndMoraleLoss()
    {
        if (rules.roundEndMoraleLoss <= 0) return;

        foreach (BattleActor actor in new List<BattleActor>(actors))
        {
            if (actor.IsActive)
            {
                ApplyMoraleLoss(actor, rules.roundEndMoraleLoss, "回合结束");
            }
        }
    }

    private int ApplyMoraleLoss(BattleActor actor, int amount, string reason)
    {
        if (actor == null || actor.IsRouted)
        {
            return 0;
        }

        if (actor.morale <= 0)
        {
            if (actor.IsAlive) RouteActor(actor);
            return 0;
        }

        if (amount <= 0 || actor.PreventsMoraleLoss)
        {
            return 0;
        }

        int previousMorale = actor.morale;
        actor.morale = Mathf.Clamp(actor.morale - amount, 0, actor.maxMorale);
        int actualLoss = previousMorale - actor.morale;
        if (actualLoss > 0)
        {
            Emit(BattleEventType.MoraleChanged, actor, null,
                $"{ActorLabel(actor)} 因{reason}士气减少 {actualLoss}，当前士气 {actor.morale}/{actor.maxMorale}。",
                -actualLoss);
        }

        if (actor.IsAlive && actor.morale <= 0)
        {
            RouteActor(actor);
        }

        return actualLoss;
    }

    private void RouteActor(BattleActor actor)
    {
        if (actor == null || !actor.IsAlive || actor.IsRouted || actor.morale > 0)
        {
            return;
        }

        actor.isRouted = true;
        actor.meleeCounterRemaining = 0;
        actor.rangedCounterRemaining = 0;
        Emit(BattleEventType.Routed, actor, null,
            $"{ActorLabel(actor)} 士气归零，溃逃。", 0);
        TriggerCollapseEffect(actor);
    }

    private void HandleDefeat(BattleActor defeated, BattleActor source)
    {
        if (defeated == null || defeated.IsAlive)
        {
            return;
        }

        Emit(BattleEventType.UnitDefeated, source, defeated,
            source != null
                ? $"{ActorLabel(source)} 消灭了 {ActorLabel(defeated)}。"
                : $"{ActorLabel(defeated)} 被消灭。", 0);
        TriggerCollapseEffect(defeated);
    }

    private void TriggerCollapseEffect(BattleActor collapsedActor)
    {
        if (collapsedActor == null || collapsedActor.collapseEffectTriggered)
        {
            return;
        }

        collapsedActor.collapseEffectTriggered = true;
        ApplyCollapseMoraleShock(collapsedActor);
    }

    private void ApplyCollapseMoraleShock(BattleActor collapsedActor)
    {
        if (collapsedActor == null || rules.collapseMoraleLoss <= 0)
        {
            return;
        }

        var randomTargets = GetMoraleTargets(collapsedActor);
        var affectedTargets = new List<BattleActor>();
        SelectRandomTargets(randomTargets, rules.collapseRandomTargetCount, affectedTargets);

        var samePositionTargets = GetMoraleTargets(collapsedActor);
        samePositionTargets.RemoveAll(target => target.position != collapsedActor.position ||
            affectedTargets.Contains(target));
        SelectRandomTargets(samePositionTargets, rules.collapseSamePositionTargetCount, affectedTargets);

        foreach (BattleActor target in affectedTargets)
        {
            ApplyMoraleLoss(target, rules.collapseMoraleLoss,
                $"{ActorLabel(collapsedActor)} 溃逃或被消灭的冲击");
        }
    }

    private List<BattleActor> GetMoraleTargets(BattleActor source)
    {
        var targets = new List<BattleActor>();
        foreach (BattleActor actor in actors)
        {
            if (actor.team == source.team && actor != source && actor.IsActive)
            {
                targets.Add(actor);
            }
        }

        return targets;
    }

    private void SelectRandomTargets(List<BattleActor> candidates, int count,
        List<BattleActor> selected)
    {
        count = Mathf.Max(0, count);
        while (count-- > 0 && candidates.Count > 0)
        {
            int index = random.Next(candidates.Count);
            selected.Add(candidates[index]);
            candidates.RemoveAt(index);
        }
    }

    private bool RollSkill(BattleActor actor, float chance) =>
        random.NextDouble() * 100 < actor.ProcChance(chance);

    private int CalculateDamage(BattleActor attacker, BattleActor target, float efficiencyScale,
        out bool critical, bool skill = false)
    {
        // 攻击伤害结算：基础伤害 = 攻击力² /（攻击力 + 防御力）× 2
        // 最终伤害 = 基础伤害 × 攻击效率 × (1 - 物理/魔法减伤) × (1 - 近战/远程减伤)
        int attack;
        int defense;
        int typeReduction;
        switch (attacker.attackType)
        {
            case AttackType.Magic:
                attack = attacker.EffectiveMagicPower;
                defense = target.EffectiveMagicDefense;
                typeReduction = target.magicDamageReduction;
                break;
            case AttackType.Mixed:
            {
                int physicalAttack = attacker.EffectiveAttackPower;
                int magicAttack = attacker.EffectiveMagicPower;
                int physicalDefense = target.EffectivePhysicalDefense;
                int magicDefense = target.EffectiveMagicDefense;
                float physicalDamage = ComputeBaseDamage(physicalAttack, physicalDefense);
                float magicDamage = ComputeBaseDamage(magicAttack, magicDefense);
                attack = physicalDamage >= magicDamage ? physicalAttack : magicAttack;
                defense = physicalDamage >= magicDamage ? physicalDefense : magicDefense;
                typeReduction = physicalDamage >= magicDamage
                    ? target.physicalDamageReduction
                    : target.magicDamageReduction;
                break;
            }
            default:
                attack = attacker.EffectiveAttackPower;
                defense = target.EffectivePhysicalDefense;
                typeReduction = target.physicalDamageReduction;
                break;
        }

        // 近战/远程减伤按攻击方式选取
        int methodReduction = attacker.attackMethod switch
        {
            AttackMethod.Melee => target.meleeDamageReduction,
            AttackMethod.Ranged => target.rangedDamageReduction,
            _ => Mathf.Min(target.meleeDamageReduction, target.rangedDamageReduction)
        };

        float baseDamage = ComputeBaseDamage(attack, defense);
        float finalDamage = baseDamage;
        finalDamage *= Mathf.Max(0f, efficiencyScale);
        finalDamage *= 1f - Mathf.Clamp(typeReduction, 0, 100) / 100f;
        finalDamage *= 1f - Mathf.Clamp(methodReduction, 0, 100) / 100f;

        float morale = attacker.MoraleFactor;
        float low = 0.9f - 0.4f * Mathf.Max(0, 1f - morale);
        float high = 1.1f + 0.2f * (morale - 1f);
        finalDamage *= Mathf.Lerp(low, high, (float)random.NextDouble());
        critical = finalDamage > 0 && random.Next(100) < attacker.criticalChance;
        if (critical) finalDamage *= Mathf.Max(100, attacker.criticalDamage) / 100f;
        int result = Mathf.CeilToInt(finalDamage);
        return result <= 0 && !skill ? rules.minimumDamage : result;
    }

    private static float ComputeBaseDamage(int attack, int defense)
    {
        if (attack <= 0) return 0f;
        int safeDefense = Mathf.Max(0, defense);
        return attack * (float)attack / (attack + safeDefense) * 2f;
    }

    internal int ApplySkillDamage(BattleActor attacker, BattleActor target, float damageCoefficient)
    {
        if (attacker == null || target == null || !attacker.IsActive || !target.IsActive)
        {
            return 0;
        }

        int damage = CalculateDamage(attacker, target, damageCoefficient, out bool critical, true);
        if (damage <= 0)
        {
            return 0;
        }

        bool wasAlive = target.IsAlive;
        int shieldDamage = Mathf.Min(target.shield, damage);
        target.shield -= shieldDamage;
        int healthDamage = damage - shieldDamage;
        string stackText = target.TakeHealthDamage(healthDamage, random);
        int moraleDamage = CalculateMoraleLoss(target, Mathf.Min(damage, target.maxHealth));
        ApplyMoraleLoss(target, moraleDamage, "受到技能伤害");
        string skillAttackTypeText = attacker.attackType switch
        {
            AttackType.Physical => "物理",
            AttackType.Magic => "魔法",
            _ => "混合"
        };
        Emit(BattleEventType.SkillTriggered, attacker, target,
            $"{ActorLabel(attacker)} 对 {ActorLabel(target)} 发动技能{(critical ? "（暴击）" : "")}，造成 {skillAttackTypeText}伤害 {damage} 点（剩余生命 {target.health}）{stackText}。", damage);

        if (wasAlive && !target.IsAlive)
        {
            HandleDefeat(target, attacker);
        }

        return damage;
    }

    private void CollectTargetsInRange(BattleActor attacker, List<BattleActor> targets)
    {
        targets.Clear();
        int range = Mathf.Clamp(attacker.attackRange, 1, 3);
        // 原站位仍用于技能和阵型显示。只有存在可战斗敌人的排才占用一格射程。
        bool hasFront = false, hasMiddle = false;
        if (range < 3)
        {
            foreach (BattleActor enemy in actors)
            {
                if (!enemy.IsActive || enemy.team == attacker.team) continue;
                if (enemy.position == UnitPosition.Front) hasFront = true;
                if (enemy.position == UnitPosition.Middle) hasMiddle = true;
                if (hasFront && hasMiddle) break;
            }
        }

        int middleDistance = hasFront ? 2 : 1;
        int backDistance = middleDistance + (hasMiddle ? 1 : 0);
        foreach (BattleActor candidate in actors)
        {
            if (!candidate.IsActive || candidate.team == attacker.team) continue;
            if (candidate.position == UnitPosition.Middle && middleDistance > range) continue;
            if (candidate.position == UnitPosition.Back && backDistance > range) continue;
            targets.Add(candidate);
        }
    }

    private List<BattleActor> GetActiveActorsBySpeed()
    {
        var result = new List<BattleActor>();
        foreach (BattleActor actor in actors)
        {
            if (actor.IsActive) result.Add(actor);
        }

        result.Sort((left, right) =>
        {
            int speedResult = right.EffectiveSpeed.CompareTo(left.EffectiveSpeed);
            return speedResult != 0 ? speedResult : left.runtimeId.CompareTo(right.runtimeId);
        });
        return result;
    }

    public int Heal(BattleActor source, BattleActor target, int requested)
    {
        if (Status != BattleStatus.Running || source == null || !source.IsActive || target == null ||
            source.team != target.team || !actors.Contains(source) || !actors.Contains(target)) return 0;
        int before = target.WoundedCount;
        int actual = target.Recover(requested);
        if (actual > 0)
        {
            string extra = target.isCharacter ? $"累计回复 {target.RecoveredHealth}" :
                $"复活 {before - target.WoundedCount}，剩余负伤 {target.WoundedCount}";
            Emit(BattleEventType.Healed, source, target,
                $"{ActorLabel(source)} 治疗 {ActorLabel(target)}，回复 {actual} 点生命，{extra}。", actual);
        }
        return actual;
    }

    private bool TryHealAllies(BattleActor actor, GameSkill skill)
    {
        bool group = skill.effect == BattleSkillEffect.GroupRecovery;
        if (group && Round != 3) return false;
        var candidates = actors.FindAll(other => other.team == actor.team && other.RecoverableHealth > 0);
        if (candidates.Count == 0 || (!group && !RollSkill(actor, 55))) return false;
        var targets = new List<BattleActor>();
        SelectRandomTargets(candidates, group ? (skill.effectValue >= 30 ? 4 : 3) : 1, targets);
        int strength = actor.isCharacter ? actor.maxHealth : actor.unitMaxHealth * actor.RemainingStackCount;
        foreach (BattleActor target in targets)
            Heal(actor, target, Mathf.Max(1, strength * skill.effectValue / 100));
        return true;
    }

    private void TriggerSkills(List<BattleActor> orderedActors, BattleSkillTriggerTiming timing)
    {
        foreach (BattleActor actor in orderedActors)
        {
            if (!actor.IsActive) continue;
            var skills = new List<GameSkill>(actor.skills);
            foreach (GameSkill skill in skills)
            {
                if (skill == null || skill.type != SkillType.Combat ||
                    skill.battleTriggerTiming != timing)
                {
                    continue;
                }

                if ((skill.effect == BattleSkillEffect.GroupRecovery || skill.effect == BattleSkillEffect.Healing) &&
                    !TryHealAllies(actor, skill)) continue;
                Phase = timing switch
                {
                    BattleSkillTriggerTiming.RoundStart => BattlePhase.RoundStart,
                    BattleSkillTriggerTiming.ActionStart => BattlePhase.ActionStart,
                    BattleSkillTriggerTiming.ActionEnd => BattlePhase.ActionEnd,
                    BattleSkillTriggerTiming.RoundEnd => BattlePhase.RoundEnd,
                    _ => Phase
                };
                Emit(BattleEventType.SkillTriggered, actor, null,
                    $"{ActorLabel(actor)} 触发技能「{skill.displayName}」（{SkillTimingLabel(timing)}）。", 0);
                SkillTriggered?.Invoke(new BattleSkillContext(this, actor, skill, timing));
            }
        }
    }

    private static string SkillTimingLabel(BattleSkillTriggerTiming timing)
    {
        return timing switch
        {
            BattleSkillTriggerTiming.RoundStart => "回合开始",
            BattleSkillTriggerTiming.ActionStart => "行动开始",
            BattleSkillTriggerTiming.ActionEnd => "行动结束",
            BattleSkillTriggerTiming.RoundEnd => "回合结束",
            _ => "被动"
        };
    }

    private bool ResolveBattleStatus()
    {
        bool leftAlive = HasLivingActor(BattleTeam.Left);
        bool rightAlive = HasLivingActor(BattleTeam.Right);
        if (leftAlive && rightAlive) return false;

        if (leftAlive)
        {
            Finish(BattleStatus.LeftVictory, $"{LeftWarband?.displayName}（我方）获胜。");
        }
        else if (rightAlive)
        {
            Finish(BattleStatus.RightVictory, $"{RightWarband?.displayName}（敌方）获胜。");
        }
        else
        {
            Finish(BattleStatus.Draw, "双方战队同时失去战斗能力。");
        }

        return true;
    }

    /// <summary>生成带阵营标签的单位名，例如「武装民兵(我方)」。</summary>
    private static string ActorLabel(BattleActor actor)
    {
        return actor == null ? "未知单位" : $"{actor.displayName}({actor.SideLabel})";
    }

    private bool HasLivingActor(BattleTeam team)
    {
        foreach (BattleActor actor in actors)
        {
            if (actor.team == team && actor.IsActive) return true;
        }

        return false;
    }

    /// <summary>开战瞬间结算装饰共鸣的“敌方士气”压制：一方全体压制值叠加后扣减对方士气。</summary>
    private void ApplyEnemyMoralePressure()
    {
        if (actors.Count == 0) return;
        var pressure = new Dictionary<BattleTeam, int>();
        foreach (BattleActor actor in actors)
        {
            if (actor.IsActive) pressure[actor.team] = pressure.GetValueOrDefault(actor.team) + actor.enemyMorale;
        }

        foreach (BattleActor actor in actors)
        {
            if (!actor.IsActive) continue;
            BattleTeam opposing = actor.team == BattleTeam.Left ? BattleTeam.Right : BattleTeam.Left;
            int reduction = -pressure.GetValueOrDefault(opposing);
            if (reduction <= 0) continue;
            int previous = actor.morale;
            actor.morale = Mathf.Clamp(actor.morale - reduction, 0, actor.maxMorale);
            int actualLoss = previous - actor.morale;
            if (actualLoss <= 0) continue;
            Emit(BattleEventType.MoraleChanged, actor, null,
                $"{ActorLabel(actor)} 受敌方压制，士气减少 {actualLoss}，当前士气 {actor.morale}/{actor.maxMorale}。",
                actualLoss);
        }
    }

    private void ResolveInitialMoraleState()
    {
        foreach (BattleActor actor in new List<BattleActor>(actors))
        {
            if (actor.IsAlive && !actor.IsRouted && actor.morale <= 0)
            {
                RouteActor(actor);
            }
        }
    }

    private void Finish(BattleStatus result, string description)
    {
        Status = result;
        Phase = BattlePhase.Finished;
        Emit(BattleEventType.BattleEnded, null, null, description, 0);
    }

    private void Emit(BattleEventType type, BattleActor source, BattleActor target,
        string description, int value)
    {
        var battleEvent = new BattleEvent
        {
            round = Round,
            phase = Phase,
            type = type,
            sourceTeam = source?.team,
            targetTeam = target?.team,
            sourceName = source?.displayName,
            targetName = target?.displayName,
            sourceId = source?.runtimeId ?? -1,
            targetId = target?.runtimeId ?? -1,
            description = description,
            value = value
        };
        events.Add(battleEvent);
        EventRaised?.Invoke(battleEvent);
    }
}
