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
    // Sum before formation weighting. Mixed equipment remains exact even when
    // equippedItem only points to the strongest representative item for display.
    public EquipmentCombatStats equippedCombatStatTotal = new();
    public EquipmentItem equippedItem;
    public List<string> allowedNames = new();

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

    public float CalculateArmamentPercent(EquipmentItem item, int unitCount)
    {
        equippedQuantity = Mathf.Clamp(equippedQuantity, 0, Mathf.Max(0, unitCount));
        if (item == null || equippedQuantity <= 0 || !Accepts(item))
        {
            equippedItem = null;
            equippedArmamentTotal = 0f;
            equippedCombatStatTotal = new EquipmentCombatStats();
            armamentPercent = 0f;
            return armamentPercent;
        }

        equippedItem = item;
        float itemPercent = EquipmentQualityRules.CalculateArmamentPercent(
            item.rank, item.quality, rank, fullArmamentQuality);
        if (equippedArmamentTotal <= 0f)
        {
            equippedArmamentTotal = itemPercent * equippedQuantity;
        }
        equippedCombatStatTotal ??= new EquipmentCombatStats();
        if (equippedCombatStatTotal.IsEmpty)
        {
            equippedCombatStatTotal.Add(item.CombatStats, equippedQuantity);
        }
        armamentPercent = equippedArmamentTotal / Mathf.Max(1, unitCount);
        return armamentPercent;
    }

    public bool SetEquipmentStack(EquipmentItem item, int quantity, int unitCount)
    {
        if (item == null || !Accepts(item)) return false;
        int accepted = Mathf.Clamp(quantity, 0, Mathf.Max(0, unitCount));
        equippedItem = item;
        equippedQuantity = accepted;
        equippedArmamentTotal = 0f;
        equippedCombatStatTotal = new EquipmentCombatStats();
        if (accepted > 0) equippedCombatStatTotal.Add(item.CombatStats, accepted);
        CalculateArmamentPercent(item, unitCount);
        return true;
    }

    public int AddEquipmentStack(EquipmentItem item, int quantity, int unitCount)
    {
        if (item == null || quantity <= 0 || !Accepts(item)) return 0;
        int capacity = Mathf.Max(0, unitCount - equippedQuantity);
        int added = Mathf.Clamp(quantity, 0, capacity);
        if (added <= 0) return 0;

        equippedCombatStatTotal ??= new EquipmentCombatStats();
        if (equippedCombatStatTotal.IsEmpty && equippedItem != null && equippedQuantity > 0)
        {
            equippedCombatStatTotal.Add(equippedItem.CombatStats, equippedQuantity);
        }

        float existingTotal = equippedArmamentTotal > 0f
            ? equippedArmamentTotal
            : armamentPercent * Mathf.Max(1, unitCount);
        float addedPerItem = EquipmentQualityRules.CalculateArmamentPercent(
            item.rank, item.quality, rank, fullArmamentQuality);
        if (equippedItem == null || EquipmentScore(item) > EquipmentScore(equippedItem))
        {
            equippedItem = item;
        }
        equippedQuantity += added;
        equippedArmamentTotal = existingTotal + addedPerItem * added;
        equippedCombatStatTotal.Add(item.CombatStats, added);
        CalculateArmamentPercent(equippedItem, unitCount);
        return added;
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

        if (unitCount >= 0 && equippedQuantity > unitCount)
        {
            return equippedCombatStatTotal.Scaled(unitCount / (float)equippedQuantity);
        }
        return equippedCombatStatTotal.Copy();
    }

    public bool Accepts(EquipmentItem item)
    {
        if (item == null || type == EquipmentType.Unassigned || item.type != type) return false;
        if (item.rank < minRank || item.rank > maxRank || item.quality < minimumQuality) return false;
        if (allowedNames == null || allowedNames.Count == 0) return true;
        foreach (string name in allowedNames)
        {
            if (!string.IsNullOrWhiteSpace(name) &&
                (name == item.category ||
                 (!string.IsNullOrWhiteSpace(item.displayName) && item.displayName.Contains(name)))) return true;
        }
        return false;
    }

    public UnitEquipmentSlot Copy()
    {
        var copy = new UnitEquipmentSlot(type, rank);
        copy.minRank = minRank;
        copy.maxRank = maxRank;
        copy.minimumQuality = minimumQuality;
        copy.fullArmamentQuality = fullArmamentQuality;
        copy.equippedQuantity = equippedQuantity;
        copy.armamentPercent = armamentPercent;
        copy.equippedArmamentTotal = equippedArmamentTotal;
        copy.equippedCombatStatTotal = equippedCombatStatTotal?.Copy() ?? new EquipmentCombatStats();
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

    private static int EquipmentScore(EquipmentItem item)
    {
        return item == null ? -1 : item.rank * 10 + (int)item.quality;
    }
}

[Serializable]
public sealed class GameUnit
{
    public string id;
    public string displayName;
    public int rank;
    public UnitRace race;

    public int health;
    public int maxHealth;
    public int morale;
    public int maxMorale;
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
    public int injuryRate = 50;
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
            int previousQuantity = Mathf.Max(0, slot.equippedQuantity);
            int clampedQuantity = Mathf.Clamp(previousQuantity, 0, formationCount);
            if (clampedQuantity < previousQuantity && previousQuantity > 0)
            {
                float retainedRatio = clampedQuantity / (float)previousQuantity;
                slot.equippedArmamentTotal *= retainedRatio;
                slot.equippedCombatStatTotal = slot.equippedCombatStatTotal?.Scaled(retainedRatio) ??
                    new EquipmentCombatStats();
            }
            slot.equippedQuantity = clampedQuantity;
            slot.CalculateArmamentPercent(slot.equippedItem, formationCount);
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
        return slot != null && slot.SetEquipmentStack(item, quantity, formationCount);
    }

    public bool IsSkillUnlocked(GameSkill skill)
    {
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
        int morale, AttackMethod method, AttackType attackType, int attackPower,
        int magicPower, int physicalDefense, int magicDefense, int shield, int speed,
        int physicalReduction, int magicReduction, int meleeReduction, int rangedReduction,
        int attackEfficiency, int meleeCounterCount, int meleeCounterEfficiency,
        int rangedCounterCount, int rangedCounterEfficiency, int breakthrough,
        int guardEfficiency, UnitPosition position, int attackRange, int injuryRate,
        Color color, (string skillId, string unlockDesc)[] skills,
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
            morale = morale,
            maxMorale = morale,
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
            injuryRate = injuryRate,
            accentColor = color
        };
        unit.maxFormationCount = MaxFormationCounts.TryGetValue(id, out int maxCount)
            ? Mathf.Max(1, maxCount)
            : 1;
        unit.formationCount = unit.maxFormationCount;
        unit.skills = new List<GameSkill>();
        if (skills != null)
        {
            foreach ((string skillId, string unlockDesc) in skills)
            {
                GameSkill skill = SkillRegistry.CreateInstance(skillId);
                if (skill != null)
                {
                    skill.unlockDescription = unlockDesc;
                    unit.skills.Add(skill);
                }
            }
        }
        unit.Normalize();
        return unit;
    }

    private static void AddSlots(GameUnit unit, params (EquipmentType type, int rank)[] slots)
    {
        unit.equipmentSlots = new List<UnitEquipmentSlot>();
        foreach ((EquipmentType type, int rank) slot in slots)
        {
            unit.equipmentSlots.Add(new UnitEquipmentSlot(slot.type, slot.rank));
        }
    }

    public static IReadOnlyList<GameUnit> Units => registeredUnits;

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
        GameUnit unit = CreateUnit("human_militia", "武装民兵", 1, 80, 30,
            AttackMethod.Melee, AttackType.Physical, 15, 0, 13, 13, 0, 5,
            0, 0, 0, 0, 100, 1, 50, 0, 0, 10, 13,
            UnitPosition.Front, 1, 50, new Color(0.65f, 0.55f, 0.45f),
            new (string skillId, string unlockDesc)[]
            {
                ("survival_1", "总武装度达到60%"),
                ("survival_2", "总武装度达到100%")
            });
        AddSlots(unit, (EquipmentType.Weapon, 1), (EquipmentType.Helmet, 1));
        unit.recruitmentCost = 150;
        return unit;
    }

    private static GameUnit CreateSkirmisher()
    {
        GameUnit unit = CreateUnit("human_skirmisher", "游猎散兵", 1, 70, 32,
            AttackMethod.Melee, AttackType.Physical, 16, 0, 12, 3, 0, 7,
            0, 0, 0, 0, 100, 1, 50, 0, 0, 15, 10,
            UnitPosition.Front, 1, 50, new Color(0.55f, 0.62f, 0.45f),
            new (string skillId, string unlockDesc)[]
            {
                ("swift_1", "装备2武装度达到80%"),
                ("swift_2", "装备2武装度达到100%")
            });
        AddSlots(unit, (EquipmentType.Weapon, 1), (EquipmentType.Accessory, 1));
        unit.recruitmentCost = 130;
        return unit;
    }

    private static GameUnit CreateThug()
    {
        GameUnit unit = CreateUnit("human_thug", "黑帮打手", 1, 90, 36,
            AttackMethod.Melee, AttackType.Physical, 20, 0, 12, 8, 0, 5,
            0, 0, 0, 0, 100, 1, 80, 0, 0, 13, 13,
            UnitPosition.Front, 1, 50, new Color(0.5f, 0.45f, 0.5f),
            new (string skillId, string unlockDesc)[]
            {
                ("morale_strike_1", "装备1武装度达到60%"),
                ("morale_strike_2", "装备1武装度达到100%")
            });
        AddSlots(unit, (EquipmentType.Weapon, 1), (EquipmentType.Armor, 1));
        unit.recruitmentCost = 160;
        return unit;
    }

    private static GameUnit CreateGuard()
    {
        GameUnit unit = CreateUnit("guard_001", "护卫", 2, 100, 40,
            AttackMethod.Melee, AttackType.Physical, 20, 0, 20, 10, 0, 6,
            10, 0, 0, 0, 100, 1, 50, 0, 0, 5, 20,
            UnitPosition.Front, 1, 50, new Color(0.84f, 0.66f, 0.28f),
            new (string skillId, string unlockDesc)[]
            {
                ("ally_guard_1", "总武装度达到60%"),
                ("ally_guard_2", "总武装度达到80%"),
                ("ally_guard_3", "总武装度达到100%")
            });
        AddSlots(unit, (EquipmentType.Weapon, 2), (EquipmentType.Armor, 2));
        unit.recruitmentCost = 300;
        return unit;
    }

    private static GameUnit CreateArcher()
    {
        GameUnit unit = CreateUnit("archer_001", "弓箭手", 2, 60, 35,
            AttackMethod.Ranged, AttackType.Physical, 18, 0, 6, 4, 0, 6,
            0, 0, 0, 0, 100, 1, 30, 0, 0, 8, 12,
            UnitPosition.Middle, 2, 50, new Color(0.46f, 0.67f, 0.42f),
            new (string skillId, string unlockDesc)[]
            {
                ("ranged_counter_1", "装备1武装度达到80%"),
                ("ranged_first_strike", "总武装度达到120%")
            });
        AddSlots(unit, (EquipmentType.Weapon, 2), (EquipmentType.Accessory, 2));
        unit.recruitmentCost = 200;
        return unit;
    }

    private static GameUnit CreateLegionInfantry()
    {
        GameUnit unit = CreateUnit("human_legion_infantry", "军团步兵", 2, 120, 40,
            AttackMethod.Melee, AttackType.Physical, 28, 0, 18, 14, 0, 5,
            5, 0, 0, 0, 100, 1, 50, 0, 0, 16, 20,
            UnitPosition.Front, 1, 50, new Color(0.7f, 0.35f, 0.3f),
            new (string skillId, string unlockDesc)[]
            {
                ("morale_boost_1", "总武装度达到40%"),
                ("morale_boost_2", "总武装度达到60%"),
                ("bravery_1", "总武装度达到80%"),
                ("bravery_2", "总武装度达到100%")
            });
        AddSlots(unit, (EquipmentType.Weapon, 2), (EquipmentType.Armor, 2), (EquipmentType.Shield, 2));
        unit.recruitmentCost = 340;
        return unit;
    }

    private static GameUnit CreatePikeman()
    {
        GameUnit unit = CreateUnit("human_pikeman", "长枪方阵", 3, 180, 42,
            AttackMethod.Melee, AttackType.Physical, 26, 0, 30, 10, 0, 4,
            0, 0, 0, 0, 100, 2, 100, 0, 0, 8, 23,
            UnitPosition.Front, 1, 50, new Color(0.55f, 0.58f, 0.68f),
            new (string skillId, string unlockDesc)[]
            {
                ("shield_1", "总武装度达到60%"),
                ("shield_2", "总武装度达到100%")
            });
        AddSlots(unit, (EquipmentType.Weapon, 3), (EquipmentType.Accessory, 2), (EquipmentType.Accessory, 2));
        unit.recruitmentCost = 680;
        return unit;
    }

    private static GameUnit CreateRanger()
    {
        GameUnit unit = CreateUnit("human_ranger", "游骑兵", 3, 150, 40,
            AttackMethod.Ranged, AttackType.Physical, 30, 0, 16, 10, 0, 10,
            0, 0, 0, 0, 110, 1, 50, 0, 0, 30, 15,
            UnitPosition.Middle, 3, 50, new Color(0.48f, 0.55f, 0.35f),
            new (string skillId, string unlockDesc)[]
            {
                ("ranged_reduction_1", "装备1武装度达到80%"),
                ("survival_2", "总武装度达到60%")
            });
        AddSlots(unit, (EquipmentType.Weapon, 3), (EquipmentType.Armor, 2));
        unit.recruitmentCost = 560;
        return unit;
    }

    private static GameUnit CreateMusketeer()
    {
        GameUnit unit = CreateUnit("human_musketeer", "火枪手", 3, 130, 42,
            AttackMethod.Ranged, AttackType.Physical, 34, 0, 14, 8, 0, 6,
            0, 0, 0, 0, 120, 0, 0, 0, 0, 30, 17,
            UnitPosition.Back, 2, 50, new Color(0.4f, 0.45f, 0.5f),
            new (string skillId, string unlockDesc)[]
            {
                ("ranged_attack_1", "装备1武装度达到120%"),
                ("escape_1", "总武装度达到60%"),
                ("escape_2", "总武装度达到100%")
            });
        AddSlots(unit, (EquipmentType.Weapon, 3), (EquipmentType.Armor, 2), (EquipmentType.Weapon, 1));
        unit.recruitmentCost = 520;
        return unit;
    }

    private static GameUnit CreateCrusader()
    {
        GameUnit unit = CreateUnit("human_crusader", "十字军", 4, 220, 50,
            AttackMethod.Melee, AttackType.Physical, 38, 0, 30, 16, 0, 6,
            0, 0, 10, 0, 115, 1, 50, 0, 0, 33, 30,
            UnitPosition.Front, 1, 50, new Color(0.75f, 0.75f, 0.75f),
            new (string skillId, string unlockDesc)[]
            {
                ("bravery_1", "总武装度达到30%"),
                ("bravery_2", "总武装度达到60%"),
                ("bravery_3", "总武装度达到90%"),
                ("melee_attack_1", "总武装度达到120%")
            });
        AddSlots(unit, (EquipmentType.Weapon, 4), (EquipmentType.Armor, 4), (EquipmentType.Accessory, 3));
        unit.recruitmentCost = 1200;
        return unit;
    }

    private static GameUnit CreateCatapult()
    {
        GameUnit unit = CreateUnit("human_catapult", "投石车", 4, 200, 35,
            AttackMethod.Ranged, AttackType.Physical, 44, 0, 18, 18, 20, 3,
            0, 0, 0, 0, 115, 0, 0, 0, 0, 30, 23,
            UnitPosition.Back, 3, 60, new Color(0.5f, 0.45f, 0.4f),
            new (string skillId, string unlockDesc)[]
            {
                ("scatter_1", "装备1武装度达到100%")
            });
        AddSlots(unit, (EquipmentType.Weapon, 4), (EquipmentType.Armor, 3), (EquipmentType.Accessory, 3));
        unit.recruitmentCost = 1120;
        return unit;
    }

    private static GameUnit CreateRoyalGriffin()
    {
        GameUnit unit = CreateUnit("human_royal_griffin", "皇家狮鹫", 4, 240, 55,
            AttackMethod.Melee, AttackType.Physical, 40, 8, 30, 35, 0, 14,
            0, 0, 0, 0, 120, 1, 50, 0, 0, 50, 30,
            UnitPosition.Middle, 1, 50, new Color(0.85f, 0.8f, 0.5f),
            new (string skillId, string unlockDesc)[]
            {
                ("thunder_hammer_1", "装备1武装度达到100%"),
                ("dive_1", "装备2武装度达到60%"),
                ("dive_2", "装备2武装度达到100%")
            });
        AddSlots(unit, (EquipmentType.Weapon, 4), (EquipmentType.Accessory, 3), (EquipmentType.Armor, 4));
        unit.recruitmentCost = 1440;
        return unit;
    }

    private static GameUnit CreatePriest()
    {
        GameUnit unit = CreateUnit("human_priest", "神圣祭司", 5, 260, 45,
            AttackMethod.Ranged, AttackType.Magic, 10, 48, 25, 34, 5, 5,
            0, 5, 0, 0, 120, 0, 0, 1, 50, 30, 27,
            UnitPosition.Back, 3, 65, new Color(0.9f, 0.9f, 0.75f),
            new (string skillId, string unlockDesc)[]
            {
                ("battlefield_aid_1", "总武装度达到0%"),
                ("battlefield_aid_2", "总武装度达到25%"),
                ("battlefield_aid_3", "总武装度达到50%"),
                ("battlefield_aid_4", "总武装度达到75%")
            });
        AddSlots(unit, (EquipmentType.Weapon, 5), (EquipmentType.Armor, 5), (EquipmentType.Accessory, 4));
        unit.recruitmentCost = 2720;
        return unit;
    }

    private static GameUnit CreateSpellblade()
    {
        GameUnit unit = CreateUnit("human_spellblade", "魔剑士", 5, 300, 48,
            AttackMethod.Melee, AttackType.Mixed, 40, 30, 36, 40, 0, 8,
            0, 0, 0, 0, 100, 1, 50, 0, 0, 45, 30,
            UnitPosition.Front, 1, 60, new Color(0.4f, 0.55f, 0.85f),
            new (string skillId, string unlockDesc)[]
            {
                ("magic_blade_1", "装备1武装度达到50%"),
                ("magic_blade_2", "装备1武装度达到100%"),
                ("steel_circuit_1", "装备2武装度达到50%"),
                ("steel_circuit_2", "装备2武装度达到100%")
            });
        AddSlots(unit, (EquipmentType.Weapon, 5), (EquipmentType.Accessory, 4), (EquipmentType.Helmet, 4));
        unit.recruitmentCost = 3040;
        return unit;
    }

    private static GameUnit CreateShadowAssassin()
    {
        GameUnit unit = CreateUnit("human_shadow_assassin", "暗影刺客", 5, 240, 44,
            AttackMethod.Melee, AttackType.Physical, 50, 0, 30, 25, 0, 11,
            0, 0, 0, 0, 125, 1, 50, 0, 0, 50, 20,
            UnitPosition.Front, 1, 50, new Color(0.25f, 0.25f, 0.3f),
            new (string skillId, string unlockDesc)[]
            {
                ("hidden_1", "装备2武装度达到40%"),
                ("hidden_2", "装备2武装度达到80%"),
                ("execute_1", "总武装度达到0%"),
                ("hit_and_run_1", "总武装度达到60%")
            });
        AddSlots(unit, (EquipmentType.Weapon, 4), (EquipmentType.Accessory, 4), (EquipmentType.Accessory, 4), (EquipmentType.Accessory, 4));
        unit.recruitmentCost = 2240;
        return unit;
    }

    private static GameUnit CreateTemplarKnight()
    {
        GameUnit unit = CreateUnit("human_templar_knight", "圣殿骑士", 6, 400, 55,
            AttackMethod.Melee, AttackType.Physical, 58, 10, 45, 26, 0, 10,
            8, 0, 0, 10, 125, 1, 70, 0, 0, 80, 60,
            UnitPosition.Middle, 1, 50, new Color(0.85f, 0.8f, 0.6f),
            new (string skillId, string unlockDesc)[]
            {
                ("glory_1", "装备1武装度达到40%"),
                ("charge_1", "装备2武装度达到40%"),
                ("glory_2", "装备1武装度达到80%"),
                ("charge_2", "装备2武装度达到80%"),
                ("trample_1", "总武装度达到70%"),
                ("trample_2", "总武装度达到110%")
            });
        AddSlots(unit, (EquipmentType.Weapon, 5), (EquipmentType.Weapon, 5), (EquipmentType.Armor, 5),
            (EquipmentType.Armor, 5), (EquipmentType.Helmet, 5));
        unit.recruitmentCost = 5440;
        return unit;
    }

    private static GameUnit CreateArtilleryMage()
    {
        GameUnit unit = CreateUnit("human_artillery_mage", "魔法炮兵", 6, 360, 42,
            AttackMethod.Ranged, AttackType.Magic, 15, 58, 20, 36, 5, 4,
            0, 20, 0, 0, 130, 0, 0, 1, 100, 100, 60,
            UnitPosition.Back, 3, 50, new Color(0.5f, 0.35f, 0.75f),
            new (string skillId, string unlockDesc)[]
            {
                ("resistance_break_1", "总武装度达到40%"),
                ("resistance_break_2", "总武装度达到60%")
            });
        AddSlots(unit, (EquipmentType.Weapon, 5), (EquipmentType.Accessory, 5), (EquipmentType.Accessory, 5));
        unit.recruitmentCost = 5120;
        return unit;
    }

    private static GameUnit CreateChampionSwordsman()
    {
        GameUnit unit = CreateUnit("human_champion_swordsman", "冠军剑士", 6, 350, 55,
            AttackMethod.Melee, AttackType.Physical, 62, 0, 56, 45, 50, 9,
            0, 0, 0, 0, 125, 2, 60, 0, 0, 70, 70,
            UnitPosition.Front, 1, 50, new Color(0.6f, 0.5f, 0.85f),
            new (string skillId, string unlockDesc)[]
            {
                ("wind_blade_1", "装备1武装度达到30%"),
                ("melee_counter_eff_2", "装备4武装度达到50%"),
                ("sword_master_1", "总武装度达到0%"),
                ("physical_reduction_1", "总武装度达到40%"),
                ("magic_reduction_1", "总武装度达到40%")
            });
        AddSlots(unit, (EquipmentType.Weapon, 5), (EquipmentType.Weapon, 5), (EquipmentType.Armor, 5),
            (EquipmentType.Accessory, 5));
        unit.recruitmentCost = 5440;
        return unit;
    }

    private static GameUnit CreateBattleAngel()
    {
        GameUnit unit = CreateUnit("human_battle_angel", "战斗天使", 7, 1000, 60,
            AttackMethod.Melee, AttackType.Physical, 80, 30, 80, 80, 0, 20,
            10, 10, 0, 0, 150, 1, 80, 0, 0, 300, 250,
            UnitPosition.Front, 1, 50, new Color(0.95f, 0.9f, 0.7f),
            new (string skillId, string unlockDesc)[]
            {
                ("divine_light_1", "总武装度达到0%"),
                ("divine_light_2", "总武装度达到50%"),
                ("revive_1", "总武装度达到50%"),
                ("revive_2", "总武装度达到100%")
            });
        AddSlots(unit, (EquipmentType.Weapon, 6), (EquipmentType.Shield, 6), (EquipmentType.Armor, 6),
            (EquipmentType.Accessory, 6));
        unit.recruitmentCost = 10880;
        return unit;
    }

    private static GameUnit CreateArcaneGuardian()
    {
        GameUnit unit = CreateUnit("human_arcane_guardian", "秘法守护者", 7, 850, 52,
            AttackMethod.Ranged, AttackType.Magic, 25, 85, 35, 70, 100, 8,
            0, 15, 0, 0, 140, 0, 0, 1, 70, 110, 90,
            UnitPosition.Back, 3, 50, new Color(0.45f, 0.4f, 0.9f),
            new (string skillId, string unlockDesc)[]
            {
                ("magic_interference_1", "装备1武装度达到0%"),
                ("magic_interference_2", "装备1武装度达到50%"),
                ("cannot_attack_1", "总武装度达到40%"),
                ("arcane_blast_1", "总武装度达到40%")
            });
        AddSlots(unit, (EquipmentType.Weapon, 6), (EquipmentType.Accessory, 6), (EquipmentType.Armor, 6),
            (EquipmentType.Accessory, 6));
        unit.recruitmentCost = 10240;
        return unit;
    }

    private static GameUnit CreateDragonKnight()
    {
        GameUnit unit = CreateUnit("human_dragon_knight", "龙骑士", 7, 1200, 50,
            AttackMethod.Melee, AttackType.Physical, 75, 20, 90, 100, 0, 12,
            5, 5, 5, 5, 145, 1, 65, 0, 0, 280, 200,
            UnitPosition.Front, 1, 50, new Color(0.75f, 0.2f, 0.2f),
            new (string skillId, string unlockDesc)[]
            {
                ("dragon_roar_1", "装备2武装度达到70%"),
                ("corrosive_breath_1", "总武装度达到30%"),
                ("ice_breath_1", "总武装度达到70%")
            });
        AddSlots(unit, (EquipmentType.Weapon, 6), (EquipmentType.Accessory, 6), (EquipmentType.Helmet, 6),
            (EquipmentType.Armor, 6), (EquipmentType.Accessory, 6));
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
            70, 32, AttackMethod.Melee, AttackType.Physical, 16, 0, 12, 8, 0, 8,
            UnitPosition.Front, 1, new Color(0.45f, 0.7f, 0.4f),
            (EquipmentType.Weapon, 1), (EquipmentType.Helmet, 1));
        return unit;
    }

    private static GameUnit CreateElfSprite()
    {
        GameUnit unit = CreateRacialUnit("elf_sprite", "小精灵", 1, UnitRace.Elf, 130,
            50, 30, AttackMethod.Ranged, AttackType.Magic, 8, 14, 8, 10, 0, 6,
            UnitPosition.Back, 2, new Color(0.6f, 0.85f, 0.55f),
            (EquipmentType.Accessory, 1));
        return unit;
    }

    private static GameUnit CreateElfFairy()
    {
        GameUnit unit = CreateRacialUnit("elf_fairy", "妖精少女", 1, UnitRace.Elf, 140,
            60, 34, AttackMethod.Melee, AttackType.Physical, 15, 0, 10, 14, 0, 6,
            UnitPosition.Front, 1, new Color(0.7f, 0.5f, 0.8f),
            (EquipmentType.Armor, 1), (EquipmentType.Accessory, 1));
        return unit;
    }

    private static GameUnit CreateElfYoungWarrior()
    {
        GameUnit unit = CreateRacialUnit("elf_young_warrior", "精灵青年战士", 2, UnitRace.Elf, 320,
            100, 40, AttackMethod.Ranged, AttackType.Physical, 22, 0, 14, 10, 0, 9,
            UnitPosition.Middle, 2, new Color(0.45f, 0.65f, 0.45f),
            (EquipmentType.Weapon, 2), (EquipmentType.Weapon, 1));
        return unit;
    }

    private static GameUnit CreateElfForestWolf()
    {
        GameUnit unit = CreateRacialUnit("elf_forest_wolf", "森林狼", 2, UnitRace.Elf, 300,
            90, 38, AttackMethod.Melee, AttackType.Physical, 24, 0, 16, 8, 0, 12,
            UnitPosition.Front, 1, new Color(0.4f, 0.55f, 0.5f),
            (EquipmentType.Weapon, 2), (EquipmentType.Armor, 2));
        return unit;
    }

    private static GameUnit CreateElfCharmWitch()
    {
        GameUnit unit = CreateRacialUnit("elf_charm_witch", "魅惑魔女", 2, UnitRace.Elf, 300,
            80, 36, AttackMethod.Mixed, AttackType.Magic, 12, 22, 10, 18, 0, 6,
            UnitPosition.Middle, 2, new Color(0.65f, 0.45f, 0.75f),
            (EquipmentType.Weapon, 2), (EquipmentType.Accessory, 2));
        return unit;
    }

    private static GameUnit CreateElfCentaur()
    {
        GameUnit unit = CreateRacialUnit("elf_centaur", "半人马战士", 3, UnitRace.Elf, 680,
            160, 42, AttackMethod.Melee, AttackType.Physical, 30, 0, 24, 12, 0, 11,
            UnitPosition.Front, 1, new Color(0.5f, 0.6f, 0.4f),
            (EquipmentType.Weapon, 3), (EquipmentType.Armor, 2), (EquipmentType.Armor, 2));
        return unit;
    }

    private static GameUnit CreateElfWarrior()
    {
        GameUnit unit = CreateRacialUnit("elf_warrior", "精灵战士", 3, UnitRace.Elf, 600,
            140, 42, AttackMethod.Ranged, AttackType.Physical, 32, 0, 18, 14, 0, 9,
            UnitPosition.Middle, 2, new Color(0.4f, 0.6f, 0.5f),
            (EquipmentType.Weapon, 3), (EquipmentType.Weapon, 2), (EquipmentType.Helmet, 2), (EquipmentType.Armor, 2));
        return unit;
    }

    private static GameUnit CreateElfHuntress()
    {
        GameUnit unit = CreateRacialUnit("elf_huntress", "女猎手", 3, UnitRace.Elf, 560,
            130, 40, AttackMethod.Ranged, AttackType.Physical, 30, 0, 16, 12, 0, 10,
            UnitPosition.Back, 3, new Color(0.55f, 0.5f, 0.4f),
            (EquipmentType.Helmet, 3), (EquipmentType.Armor, 2), (EquipmentType.Armor, 2));
        return unit;
    }

    private static GameUnit CreateElfTreant()
    {
        GameUnit unit = CreateRacialUnit("elf_treant", "树精卫士", 4, UnitRace.Elf, 1440,
            240, 48, AttackMethod.Melee, AttackType.Physical, 38, 0, 32, 20, 0, 5,
            UnitPosition.Front, 1, new Color(0.45f, 0.55f, 0.35f),
            (EquipmentType.Armor, 4), (EquipmentType.Armor, 4));
        return unit;
    }

    private static GameUnit CreateElfRavenProphet()
    {
        GameUnit unit = CreateRacialUnit("elf_raven_prophet", "渡鸦先知", 4, UnitRace.Elf, 1280,
            200, 44, AttackMethod.Ranged, AttackType.Magic, 10, 44, 18, 30, 0, 7,
            UnitPosition.Back, 3, new Color(0.3f, 0.4f, 0.5f),
            (EquipmentType.Weapon, 4), (EquipmentType.Armor, 3), (EquipmentType.Accessory, 3));
        return unit;
    }

    private static GameUnit CreateElfNatureSpirit()
    {
        GameUnit unit = CreateRacialUnit("elf_nature_spirit", "自然之灵", 4, UnitRace.Elf, 1200,
            180, 46, AttackMethod.Mixed, AttackType.Physical, 34, 10, 22, 26, 0, 9,
            UnitPosition.Middle, 2, new Color(0.5f, 0.7f, 0.45f),
            (EquipmentType.Weapon, 4), (EquipmentType.Accessory, 3), (EquipmentType.Accessory, 3));
        return unit;
    }

    private static GameUnit CreateElfWarDancer()
    {
        GameUnit unit = CreateRacialUnit("elf_war_dancer", "精灵战舞者", 5, UnitRace.Elf, 2720,
            280, 50, AttackMethod.Melee, AttackType.Physical, 44, 0, 28, 24, 0, 13,
            UnitPosition.Front, 1, new Color(0.6f, 0.4f, 0.7f),
            (EquipmentType.Weapon, 5), (EquipmentType.Helmet, 4), (EquipmentType.Armor, 4), (EquipmentType.Accessory, 4));
        return unit;
    }

    private static GameUnit CreateElfElementalist()
    {
        GameUnit unit = CreateRacialUnit("elf_elementalist", "元素融合者", 5, UnitRace.Elf, 2880,
            260, 46, AttackMethod.Mixed, AttackType.Magic, 30, 46, 26, 34, 0, 7,
            UnitPosition.Middle, 2, new Color(0.4f, 0.55f, 0.9f),
            (EquipmentType.Weapon, 5), (EquipmentType.Armor, 4), (EquipmentType.Accessory, 4), (EquipmentType.Accessory, 4));
        return unit;
    }

    private static GameUnit CreateElfStagKnight()
    {
        GameUnit unit = CreateRacialUnit("elf_stag_knight", "巨鹿骑士", 5, UnitRace.Elf, 2880,
            300, 50, AttackMethod.Melee, AttackType.Physical, 46, 0, 30, 22, 0, 11,
            UnitPosition.Front, 1, new Color(0.7f, 0.65f, 0.4f),
            (EquipmentType.Weapon, 5), (EquipmentType.Helmet, 4), (EquipmentType.Shield, 4), (EquipmentType.Accessory, 4));
        return unit;
    }

    private static GameUnit CreateElfMountainGiant()
    {
        GameUnit unit = CreateRacialUnit("elf_mountain_giant", "山岭巨人", 6, UnitRace.Elf, 5760,
            420, 54, AttackMethod.Melee, AttackType.Physical, 56, 0, 46, 30, 0, 5,
            UnitPosition.Front, 1, new Color(0.55f, 0.5f, 0.45f),
            (EquipmentType.Weapon, 6), (EquipmentType.Armor, 5), (EquipmentType.Accessory, 5));
        return unit;
    }

    private static GameUnit CreateElfWindGuardian()
    {
        GameUnit unit = CreateRacialUnit("elf_wind_guardian", "逐风守护者", 6, UnitRace.Elf, 5440,
            380, 52, AttackMethod.Mixed, AttackType.Physical, 52, 10, 34, 36, 0, 14,
            UnitPosition.Middle, 2, new Color(0.55f, 0.75f, 0.6f),
            (EquipmentType.Weapon, 5), (EquipmentType.Armor, 5), (EquipmentType.Helmet, 5), (EquipmentType.Armor, 5));
        return unit;
    }

    private static GameUnit CreateElfUnicorn()
    {
        GameUnit unit = CreateRacialUnit("elf_unicorn", "独角神兽", 6, UnitRace.Elf, 5120,
            360, 52, AttackMethod.Melee, AttackType.Physical, 54, 0, 32, 44, 0, 13,
            UnitPosition.Middle, 1, new Color(0.9f, 0.9f, 0.95f),
            (EquipmentType.Weapon, 5), (EquipmentType.Armor, 5), (EquipmentType.Armor, 5), (EquipmentType.Accessory, 5));
        return unit;
    }

    private static GameUnit CreateElfAncientTreant()
    {
        GameUnit unit = CreateRacialUnit("elf_ancient_treant", "远古树灵", 7, UnitRace.Elf, 10240,
            950, 58, AttackMethod.Melee, AttackType.Physical, 76, 0, 80, 60, 0, 5,
            UnitPosition.Front, 1, new Color(0.4f, 0.5f, 0.3f),
            (EquipmentType.Weapon, 7), (EquipmentType.Armor, 7), (EquipmentType.Accessory, 6), (EquipmentType.Accessory, 6));
        return unit;
    }

    private static GameUnit CreateElfMoonDragon()
    {
        GameUnit unit = CreateRacialUnit("elf_moon_dragon", "月龙", 7, UnitRace.Elf, 11520,
            1100, 56, AttackMethod.Mixed, AttackType.Magic, 60, 50, 60, 80, 0, 12,
            UnitPosition.Front, 1, new Color(0.7f, 0.8f, 0.9f),
            (EquipmentType.Weapon, 6), (EquipmentType.Armor, 6), (EquipmentType.Accessory, 6), (EquipmentType.Armor, 6));
        return unit;
    }

    private static GameUnit CreateElfDreamGuardian()
    {
        GameUnit unit = CreateRacialUnit("elf_dream_guardian", "梦境守护者", 7, UnitRace.Elf, 10880,
            1000, 58, AttackMethod.Ranged, AttackType.Magic, 20, 84, 50, 90, 0, 8,
            UnitPosition.Back, 3, new Color(0.6f, 0.6f, 0.95f),
            (EquipmentType.Weapon, 7), (EquipmentType.Armor, 7), (EquipmentType.Helmet, 7), (EquipmentType.Accessory, 7));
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
            90, 34, AttackMethod.Melee, AttackType.Physical, 18, 0, 16, 8, 0, 4,
            UnitPosition.Front, 1, new Color(0.6f, 0.5f, 0.35f),
            (EquipmentType.Weapon, 1), (EquipmentType.Helmet, 1));
        return unit;
    }

    private static GameUnit CreateDwarfProbeRobot()
    {
        GameUnit unit = CreateRacialUnit("dwarf_probe_robot", "探矿机器人", 1, UnitRace.Dwarf, 160,
            70, 40, AttackMethod.Ranged, AttackType.Physical, 14, 0, 14, 10, 0, 6,
            UnitPosition.Back, 2, new Color(0.55f, 0.55f, 0.6f),
            (EquipmentType.Armor, 1), (EquipmentType.Accessory, 1));
        return unit;
    }

    private static GameUnit CreateDwarfHound()
    {
        GameUnit unit = CreateRacialUnit("dwarf_hound", "狩猎狗狗", 1, UnitRace.Dwarf, 160,
            80, 36, AttackMethod.Melee, AttackType.Physical, 17, 0, 12, 6, 0, 9,
            UnitPosition.Front, 1, new Color(0.5f, 0.45f, 0.3f),
            (EquipmentType.Weapon, 1), (EquipmentType.Armor, 1));
        return unit;
    }

    private static GameUnit CreateDwarfWarrior()
    {
        GameUnit unit = CreateRacialUnit("dwarf_warrior", "矮人战士", 2, UnitRace.Dwarf, 400,
            130, 42, AttackMethod.Melee, AttackType.Physical, 26, 0, 24, 12, 0, 5,
            UnitPosition.Front, 1, new Color(0.55f, 0.4f, 0.3f),
            (EquipmentType.Weapon, 2), (EquipmentType.Armor, 2));
        return unit;
    }

    private static GameUnit CreateDwarfGunner()
    {
        GameUnit unit = CreateRacialUnit("dwarf_gunner", "矮人火力专家", 2, UnitRace.Dwarf, 340,
            100, 40, AttackMethod.Ranged, AttackType.Physical, 30, 0, 14, 10, 0, 5,
            UnitPosition.Back, 3, new Color(0.5f, 0.45f, 0.4f),
            (EquipmentType.Weapon, 2), (EquipmentType.Helmet, 1));
        return unit;
    }

    private static GameUnit CreateDwarfMineCart()
    {
        GameUnit unit = CreateRacialUnit("dwarf_mine_cart", "矮人战斗矿车", 2, UnitRace.Dwarf, 440,
            140, 40, AttackMethod.Melee, AttackType.Physical, 28, 0, 28, 14, 0, 6,
            UnitPosition.Front, 1, new Color(0.5f, 0.5f, 0.45f),
            (EquipmentType.Weapon, 2), (EquipmentType.Armor, 2), (EquipmentType.Shield, 2));
        return unit;
    }

    private static GameUnit CreateDwarfSpider()
    {
        GameUnit unit = CreateRacialUnit("dwarf_spider", "机器八爪蜘蛛", 3, UnitRace.Dwarf, 720,
            180, 42, AttackMethod.Ranged, AttackType.Physical, 32, 0, 22, 18, 0, 8,
            UnitPosition.Middle, 2, new Color(0.45f, 0.5f, 0.55f),
            (EquipmentType.Weapon, 3), (EquipmentType.Armor, 2), (EquipmentType.Accessory, 2));
        return unit;
    }

    private static GameUnit CreateDwarfCannon()
    {
        GameUnit unit = CreateRacialUnit("dwarf_cannon", "矮人加农炮", 3, UnitRace.Dwarf, 800,
            200, 40, AttackMethod.Ranged, AttackType.Physical, 42, 0, 20, 16, 0, 3,
            UnitPosition.Back, 3, new Color(0.4f, 0.42f, 0.45f),
            (EquipmentType.Weapon, 3), (EquipmentType.Armor, 2), (EquipmentType.Accessory, 2));
        return unit;
    }

    private static GameUnit CreateDwarfBalloon()
    {
        GameUnit unit = CreateRacialUnit("dwarf_balloon", "飞天热气球", 3, UnitRace.Dwarf, 680,
            160, 40, AttackMethod.Ranged, AttackType.Physical, 30, 0, 16, 20, 0, 7,
            UnitPosition.Back, 3, new Color(0.6f, 0.55f, 0.5f),
            (EquipmentType.Helmet, 2), (EquipmentType.Accessory, 2), (EquipmentType.Accessory, 2));
        return unit;
    }

    private static GameUnit CreateDwarfLongbeard()
    {
        GameUnit unit = CreateRacialUnit("dwarf_longbeard", "矮人长须战士", 4, UnitRace.Dwarf, 1520,
            260, 48, AttackMethod.Melee, AttackType.Physical, 40, 0, 36, 20, 0, 5,
            UnitPosition.Front, 1, new Color(0.55f, 0.45f, 0.35f),
            (EquipmentType.Weapon, 4), (EquipmentType.Helmet, 3), (EquipmentType.Armor, 3));
        return unit;
    }

    private static GameUnit CreateDwarfDemolitionist()
    {
        GameUnit unit = CreateRacialUnit("dwarf_demolitionist", "矮人爆破大师", 4, UnitRace.Dwarf, 1360,
            220, 44, AttackMethod.Ranged, AttackType.Physical, 46, 0, 22, 18, 0, 5,
            UnitPosition.Back, 3, new Color(0.55f, 0.4f, 0.3f),
            (EquipmentType.Weapon, 4), (EquipmentType.Helmet, 3), (EquipmentType.Accessory, 3));
        return unit;
    }

    private static GameUnit CreateDwarfRuneWarrior()
    {
        GameUnit unit = CreateRacialUnit("dwarf_rune_warrior", "矮人符文战士", 4, UnitRace.Dwarf, 1520,
            240, 46, AttackMethod.Mixed, AttackType.Physical, 40, 16, 30, 30, 0, 5,
            UnitPosition.Front, 1, new Color(0.45f, 0.5f, 0.65f),
            (EquipmentType.Weapon, 4), (EquipmentType.Armor, 3), (EquipmentType.Accessory, 3), (EquipmentType.Accessory, 3));
        return unit;
    }

    private static GameUnit CreateDwarfGiantButcher()
    {
        GameUnit unit = CreateRacialUnit("dwarf_giant_butcher", "巨人屠夫", 5, UnitRace.Dwarf, 3040,
            320, 50, AttackMethod.Melee, AttackType.Physical, 50, 0, 36, 20, 0, 6,
            UnitPosition.Front, 1, new Color(0.6f, 0.35f, 0.3f),
            (EquipmentType.Weapon, 5), (EquipmentType.Armor, 4), (EquipmentType.Accessory, 4));
        return unit;
    }

    private static GameUnit CreateDwarfFirework()
    {
        GameUnit unit = CreateRacialUnit("dwarf_firework", "矮人烟花炮", 5, UnitRace.Dwarf, 2720,
            280, 46, AttackMethod.Ranged, AttackType.Physical, 48, 0, 26, 20, 0, 5,
            UnitPosition.Back, 3, new Color(0.7f, 0.5f, 0.3f),
            (EquipmentType.Weapon, 5), (EquipmentType.Weapon, 5), (EquipmentType.Armor, 4), (EquipmentType.Accessory, 4));
        return unit;
    }

    private static GameUnit CreateDwarfNanobot()
    {
        GameUnit unit = CreateRacialUnit("dwarf_nanobot", "修理纳米机器人", 5, UnitRace.Dwarf, 2720,
            260, 50, AttackMethod.Melee, AttackType.Physical, 44, 0, 30, 26, 0, 8,
            UnitPosition.Middle, 1, new Color(0.4f, 0.6f, 0.6f),
            (EquipmentType.Weapon, 4), (EquipmentType.Armor, 4), (EquipmentType.Accessory, 4), (EquipmentType.Accessory, 4));
        return unit;
    }

    private static GameUnit CreateDwarfSteamTank()
    {
        GameUnit unit = CreateRacialUnit("dwarf_steam_tank", "蒸汽坦克", 6, UnitRace.Dwarf, 5760,
            420, 52, AttackMethod.Ranged, AttackType.Physical, 54, 0, 46, 28, 0, 4,
            UnitPosition.Back, 3, new Color(0.45f, 0.45f, 0.5f),
            (EquipmentType.Weapon, 6), (EquipmentType.Weapon, 5), (EquipmentType.Armor, 5), (EquipmentType.Accessory, 5));
        return unit;
    }

    private static GameUnit CreateDwarfHammerer()
    {
        GameUnit unit = CreateRacialUnit("dwarf_hammerer", "矮人铸锤者", 6, UnitRace.Dwarf, 5760,
            400, 54, AttackMethod.Melee, AttackType.Physical, 58, 0, 44, 30, 0, 5,
            UnitPosition.Front, 1, new Color(0.5f, 0.45f, 0.4f),
            (EquipmentType.Weapon, 6), (EquipmentType.Armor, 5), (EquipmentType.Shield, 5), (EquipmentType.Accessory, 5));
        return unit;
    }

    private static GameUnit CreateDwarfSteelRam()
    {
        GameUnit unit = CreateRacialUnit("dwarf_steel_ram", "矮人钢羊骑兵", 6, UnitRace.Dwarf, 5440,
            380, 52, AttackMethod.Melee, AttackType.Physical, 60, 0, 40, 26, 0, 9,
            UnitPosition.Middle, 1, new Color(0.55f, 0.5f, 0.45f),
            (EquipmentType.Weapon, 6), (EquipmentType.Armor, 5), (EquipmentType.Helmet, 5), (EquipmentType.Armor, 5));
        return unit;
    }

    private static GameUnit CreateDwarfAirship()
    {
        GameUnit unit = CreateRacialUnit("dwarf_airship", "雷霆空艇", 7, UnitRace.Dwarf, 10240,
            1000, 56, AttackMethod.Ranged, AttackType.Physical, 72, 0, 60, 50, 0, 6,
            UnitPosition.Back, 3, new Color(0.5f, 0.55f, 0.7f),
            (EquipmentType.Weapon, 7), (EquipmentType.Weapon, 6), (EquipmentType.Accessory, 6), (EquipmentType.Accessory, 6));
        return unit;
    }

    private static GameUnit CreateDwarfAlchemyGiant()
    {
        GameUnit unit = CreateRacialUnit("dwarf_alchemy_giant", "混沌炼金巨怪", 7, UnitRace.Dwarf, 11520,
            1100, 54, AttackMethod.Mixed, AttackType.Physical, 70, 30, 66, 56, 0, 5,
            UnitPosition.Front, 1, new Color(0.55f, 0.5f, 0.6f),
            (EquipmentType.Weapon, 7), (EquipmentType.Accessory, 6), (EquipmentType.Accessory, 6), (EquipmentType.Accessory, 6));
        return unit;
    }

    private static GameUnit CreateDwarfWarMountain()
    {
        GameUnit unit = CreateRacialUnit("dwarf_war_mountain", "战争山脉", 7, UnitRace.Dwarf, 16000,
            1600, 60, AttackMethod.Mixed, AttackType.Physical, 78, 20, 80, 60, 0, 3,
            UnitPosition.Front, 1, new Color(0.45f, 0.42f, 0.4f),
            (EquipmentType.Weapon, 7), (EquipmentType.Weapon, 6), (EquipmentType.Armor, 6),
            (EquipmentType.Armor, 6), (EquipmentType.Accessory, 6));
        return unit;
    }

    private static GameUnit CreateRacialUnit(string id, string name, int rank, UnitRace race,
        int cost, int health, int morale, AttackMethod method, AttackType attackType,
        int attackPower, int magicPower, int physicalDefense, int magicDefense,
        int shield, int speed, UnitPosition position, int attackRange,
        Color color, params (EquipmentType type, int slotRank)[] slots)
    {
        GameUnit unit = CreateUnit(id, name, rank, health, morale, method, attackType,
            attackPower, magicPower, physicalDefense, magicDefense, shield, speed,
            0, 0, 0, 0, 100, 1, 50, 0, 0, 0, 100,
            position, attackRange, 50, color,
            new (string skillId, string unlockDesc)[0], race, cost);
        unit.equipmentSlots = new List<UnitEquipmentSlot>();
        foreach ((EquipmentType type, int slotRank) slot in slots)
        {
            unit.equipmentSlots.Add(new UnitEquipmentSlot(slot.type, slot.slotRank));
        }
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

    public PartySystem()
    {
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

    /// <summary>招募一个单位编队加入战队。若已有同名单位，则补充数量至满编。</summary>
    public bool AddUnit(GameUnit unit)
    {
        if (unit == null) return false;

        foreach (GameUnit member in members)
        {
            if (member != null && member.id == unit.id)
            {
                // 已存在同名单位：补充到满编
                member.formationCount = Mathf.Max(1, member.maxFormationCount);
                member.injuredCount = 0;
                return true;
            }
        }

        members.Add(unit);
        return true;
    }
}
