using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class GameCharacter
{
    public string id;
    public string displayName;
    public int rank;
    public UnitRace race;
    public int level = 1;
    public int experience = 0;
    public string profession = "无职业";
    public string professionId = "";
    public string productionProfession = "";
    public string productionProfessionId = "";
    public int productionExperience;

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
    public bool isInjured;

    public List<UnitEquipmentSlot> equipmentSlots = new();
    public List<GameSkill> skills = new();
    public Color accentColor;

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
    public int EquipmentSlotCount => equipmentSlots.Count;
    public EquipmentCombatStats GetEquipmentCombatStats()
    {
        var result = new EquipmentCombatStats();
        if (equipmentSlots == null) return result;
        foreach (UnitEquipmentSlot slot in equipmentSlots)
        {
            if (slot != null) result.Add(slot.GetWeightedCombatStats(1));
        }
        return result;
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
    public bool HasProductionProfession =>
        !string.IsNullOrWhiteSpace(productionProfessionId) ||
        !string.IsNullOrWhiteSpace(productionProfession);
    public int ProductionProfessionTier
    {
        get
        {
            ProductionProfessionDefinition definition =
                ProductionProfessionRegistry.Find(productionProfessionId) ??
                ProductionProfessionRegistry.FindByName(productionProfession);
            return definition?.tier ?? 0;
        }
    }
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
    public string ProductionSkillText => SkillRegistry.Format(skills, SkillType.Production);

    public void Normalize()
    {
        level = Mathf.Max(1, level);
        experience = Mathf.Max(0, experience);
        productionExperience = Mathf.Max(0, productionExperience);
        if (string.IsNullOrWhiteSpace(profession)) profession = "无职业";
        ProductionProfessionDefinition productionDefinition =
            ProductionProfessionRegistry.Find(productionProfessionId) ??
            ProductionProfessionRegistry.FindByName(productionProfession);
        if (productionDefinition == null)
        {
            productionProfession = "";
            productionProfessionId = "";
        }
        else
        {
            productionProfession = productionDefinition.name;
            productionProfessionId = productionDefinition.id;
        }
        health = Mathf.Clamp(health, 0, Mathf.Max(0, maxHealth));
        morale = Mathf.Clamp(morale, 0, Mathf.Max(0, maxMorale));
        attackCount = Mathf.Max(0, attackCount);
        attackTargetCount = Mathf.Max(0, attackTargetCount);
        attackEfficiency = Mathf.Max(0, attackEfficiency);
        meleeCounterCount = Mathf.Max(0, meleeCounterCount);
        meleeCounterTargetCount = Mathf.Max(0, meleeCounterTargetCount);
        meleeCounterEfficiency = Mathf.Max(0, meleeCounterEfficiency);
        rangedCounterCount = Mathf.Max(0, rangedCounterCount);
        rangedCounterTargetCount = Mathf.Max(0, rangedCounterTargetCount);
        rangedCounterEfficiency = Mathf.Max(0, rangedCounterEfficiency);
        attackRange = Mathf.Clamp(attackRange, 1, 3);
        speed = Mathf.Max(0, speed);
        physicalDamageReduction = Mathf.Max(0, physicalDamageReduction);
        magicDamageReduction = Mathf.Max(0, magicDamageReduction);
        meleeDamageReduction = Mathf.Max(0, meleeDamageReduction);
        rangedDamageReduction = Mathf.Max(0, rangedDamageReduction);
        breakthroughEfficiency = Mathf.Max(0, breakthroughEfficiency);
        guardEfficiency = Mathf.Max(0, guardEfficiency);
        injuryRate = Mathf.Clamp(injuryRate, 0, 100);
        equipmentSlots ??= new List<UnitEquipmentSlot>();
        skills ??= new List<GameSkill>();
        for (int index = skills.Count - 1; index >= 0; index--)
        {
            GameSkill skill = skills[index];
            if (skill == null)
            {
                skills.RemoveAt(index);
                continue;
            }

            skill.level = EquipmentSpecializationRules.IsSpecializationSkill(skill.id)
                ? EquipmentSpecializationRules.ClampLevel(skill.level)
                : Mathf.Max(1, skill.level);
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
            slot.equippedQuantity = Mathf.Clamp(slot.equippedQuantity, 0, 1);
            slot.CalculateArmamentPercent(slot.equippedItem, 1);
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

    public bool EquipEquipment(int slotIndex, EquipmentItem item, int quantity = 1)
    {
        if (slotIndex < 0 || slotIndex >= equipmentSlots.Count || item == null) return false;
        UnitEquipmentSlot slot = equipmentSlots[slotIndex];
        return slot != null && slot.SetEquipmentStack(item, quantity, 1);
    }

    public bool IsSkillUnlocked(GameSkill skill)
    {
        if (skill == null || string.IsNullOrWhiteSpace(skill.unlockDescription)) return true;
        string requirement = skill.unlockDescription;
        int threshold = NumberAfter(requirement, "达到");
        if (requirement.Contains("总武装度")) return TotalArmamentPercent >= threshold;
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

    public GameCharacter Copy()
    {
        var copy = (GameCharacter)MemberwiseClone();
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
        if (skill == null)
        {
            return false;
        }

        if (skill.type == SkillType.Production)
        {
            ProductionSkillTreeNode node = ProductionSkillTreeRegistry.FindNode(skill.id);
            if (node != null && !string.IsNullOrWhiteSpace(node.prerequisiteId) &&
                GetSkillLevel(node.prerequisiteId, SkillType.Production) <= 0)
            {
                return false;
            }
        }

        skills ??= new List<GameSkill>();
        GameSkill copy = skill.Copy();
        if (EquipmentSpecializationRules.IsSpecializationSkill(copy.id))
        {
            copy.level = EquipmentSpecializationRules.ClampLevel(copy.level);
        }
        skills.Add(copy);
        return true;
    }

    public int GetSkillLevel(string skillId, SkillType skillType)
    {
        if (string.IsNullOrWhiteSpace(skillId) || skills == null) return 0;

        int highestLevel = 0;
        foreach (GameSkill skill in skills)
        {
            if (skill != null && skill.id == skillId && skill.type == skillType)
            {
                highestLevel = Mathf.Max(highestLevel, skill.level);
            }
        }

        return EquipmentSpecializationRules.IsSpecializationSkill(skillId)
            ? Mathf.Min(highestLevel, EquipmentSpecializationRules.MaxLevel)
            : highestLevel;
    }

    public bool AssignProductionProfession(string productionProfessionDefinitionId)
    {
        ProductionProfessionDefinition definition =
            ProductionProfessionRegistry.Find(productionProfessionDefinitionId);
        if (definition == null) return false;
        bool firstProductionProfession = !HasProductionProfession;
        if (firstProductionProfession && !CharacterRegistry.ApplyNomadCombatProfession(this))
        {
            return false;
        }
        productionProfessionId = definition.id;
        productionProfession = definition.name;
        return true;
    }

    public bool PromoteProductionProfession(string promotionId)
    {
        ProductionProfessionDefinition current =
            ProductionProfessionRegistry.Find(productionProfessionId);
        if (current == null || string.IsNullOrWhiteSpace(promotionId)) return false;
        foreach (string candidateId in current.promotionIds)
        {
            if (candidateId == promotionId) return AssignProductionProfession(promotionId);
        }
        return false;
    }

    public bool AddProductionExperience(int amount)
    {
        if (!HasProductionProfession || amount <= 0) return false;
        productionExperience += amount;
        bool promoted = false;
        while (true)
        {
            List<ProductionProfessionDefinition> promotions =
                ProductionProfessionRegistry.FindPromotions(productionProfessionId);
            if (promotions.Count == 0) break;
            ProductionProfessionDefinition next = promotions[0];
            if (productionExperience < next.requiredExperience) break;
            if (!PromoteProductionProfession(next.id)) break;
            promoted = true;
        }
        return promoted;
    }
}

/// <summary>人物战斗定位：近战 / 法系 / 远程。</summary>
public enum CharacterArchetype
{
    Melee,
    Magic,
    Ranged
}

/// <summary>角色使用的西幻风格名字池。名字与职业分离，避免人物列表只显示职业名称。</summary>
public static class CharacterNameRegistry
{
    private static readonly HashSet<string> usedNames = new();
    private static readonly System.Random fallbackRandom = new();

    private static readonly string[] humanNames =
    {
        "Aldric", "Elowen", "Garrick", "Seraphine", "Kaelen", "Mirelle", "Roland", "Isolde",
        "Edric", "Liora", "Bastian", "Mariel", "Corvin", "Aveline", "Darian", "Rosalind",
        "Theron", "Celia", "Lucan", "Vivienne", "Orrin", "Nerissa", "Gideon", "Selene",
        "Alaric", "Briony", "Cedric", "Evelyn", "Finnian", "Helena", "Leofric", "Mara"
    };

    private static readonly string[] elfNames =
    {
        "Aelith", "Elarion", "Sylvara", "Thalion", "Lethiel", "Faelar", "Nimue", "Caelith",
        "Eirwen", "Lorandel", "Mireth", "Arianwen", "Vaelis", "Ithilwen", "Rhovan", "Selenya",
        "Aerandir", "Elaness", "Thalindra", "Orophin", "Nuala", "Caladrel", "Yavanna", "Elenwe",
        "Faenor", "Luthien", "Arannis", "Galadwen", "Erevan", "Saelith", "Nimriel", "Tauriel"
    };

    private static readonly string[] dwarfNames =
    {
        "Tharok", "Brynja", "Dorin", "Hilda", "Rurik", "Astrid", "Korgan", "Sigrun",
        "Brom", "Freya", "Garrun", "Yrsa", "Torvald", "Ingrid", "Magnar", "Dagny",
        "Hakon", "Ragna", "Baldor", "Gudrun", "Eirik", "Thyra", "Oskar", "Svala",
        "Grimnar", "Kelda", "Viggo", "Solveig", "Orm", "Brunhild", "Sten", "Alva"
    };

    public static string Next(UnitRace race, System.Random random = null)
    {
        random ??= fallbackRandom;
        string[] pool = race switch
        {
            UnitRace.Elf => elfNames,
            UnitRace.Dwarf => dwarfNames,
            _ => humanNames
        };
        for (int attempt = 0; attempt < pool.Length * 2; attempt++)
        {
            string candidate = pool[random.Next(pool.Length)];
            if (usedNames.Add(candidate)) return candidate;
        }

        string fallback;
        do
        {
            fallback = pool[random.Next(pool.Length)] + " " + random.Next(10, 100);
        } while (!usedNames.Add(fallback));
        return fallback;
    }
}

/// <summary>人物各阶战斗属性模板（对应 characters.txt 人物各阶战斗属性）。</summary>
public sealed class CharacterStatTemplate
{
    public int health;
    public int morale;
    public int attackPower;
    public int magicPower;
    public int physicalDefense;
    public int magicDefense;
    public int shield;
    public int speed;
    public int attackEfficiency;
    public int meleeCounterCount;
    public int meleeCounterEfficiency;
    public int rangedCounterCount;
    public int rangedCounterEfficiency;
    public int breakthroughEfficiency;
    public int guardEfficiency;
    public AttackMethod attackMethod;
    public AttackType attackType;
    public UnitPosition position;
    public int attackRange;
    public int injuryRate;
    public List<string> skillIds = new();
}

public static class CharacterRegistry
{
    private static readonly List<GameCharacter> registeredCharacters = new();
    private static readonly Dictionary<(CharacterArchetype, int), CharacterStatTemplate> templates = new();
    private static readonly Dictionary<string, CharacterStatTemplate> professionTemplates = new();
    private static readonly Dictionary<string, List<UnitEquipmentSlot>> equipmentRequirements = new();

    static CharacterRegistry()
    {
        RegisterTemplates();
        RegisterEquipmentRequirements();
        Register(CreateInitialCharacter());
        Register(CreateMageApprenticeCharacter());
        Register(CreateRangerCharacter());
        Register(CreateCraftsmanCharacter());
    }

    private static void RegisterTemplates()
    {
        RegisterProfessionTemplate("human_nomad", NomadTemplate());
        RegisterProfessionTemplate("elf_nomad", NomadTemplate());
        RegisterProfessionTemplate("dwarf_nomad", NomadTemplate());

        RegisterTemplate(CharacterArchetype.Melee, 1,
            Template(200, 46, 32, 0, 26, 12, 0, 6, 105, 1, 60, 0, 0, 12, 25,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1, 50,
                "combat_basic_training", "survival_1", "bravery_1"));
        RegisterTemplate(CharacterArchetype.Magic, 1,
            Template(165, 44, 12, 40, 16, 26, 0, 5, 115, 0, 0, 1, 50, 25, 20,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3, 50,
                "combat_basic_training", "arcane_blast_1", "escape_1"));
        RegisterTemplate(CharacterArchetype.Ranged, 1,
            Template(180, 45, 36, 0, 18, 12, 0, 9, 115, 0, 0, 1, 50, 30, 18,
                AttackMethod.Ranged, AttackType.Physical, UnitPosition.Middle, 3, 50,
                "combat_basic_training", "ranged_attack_1", "swift_1"));

        RegisterTemplate(CharacterArchetype.Melee, 2,
            Template(255, 56, 44, 0, 34, 18, 0, 8, 120, 1, 60, 0, 0, 38, 35,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1, 50,
                "bravery_2", "shield_1", "charge_1"));
        RegisterTemplate(CharacterArchetype.Magic, 2,
            Template(210, 48, 15, 55, 22, 40, 8, 5, 120, 0, 0, 1, 60, 45, 30,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3, 50,
                "magic_blade_1", "battlefield_aid_1", "magic_reduction_1"));
        RegisterTemplate(CharacterArchetype.Ranged, 2,
            Template(220, 52, 50, 0, 22, 16, 0, 12, 125, 0, 0, 1, 50, 50, 22,
                AttackMethod.Ranged, AttackType.Physical, UnitPosition.Middle, 3, 50,
                "hidden_1", "melee_counter_eff_1", "ranged_first_strike"));

        RegisterTemplate(CharacterArchetype.Melee, 3,
            Template(330, 55, 48, 8, 42, 34, 0, 9, 115, 1, 60, 0, 0, 52, 38,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1, 50,
                "glory_1", "melee_counter_eff_2", "sword_master_1"));
        RegisterTemplate(CharacterArchetype.Magic, 3,
            Template(285, 50, 14, 62, 26, 46, 8, 5, 125, 0, 0, 1, 60, 55, 32,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3, 50,
                "magic_blade_2", "resistance_break_1", "battlefield_aid_2"));
        RegisterTemplate(CharacterArchetype.Ranged, 3,
            Template(290, 50, 58, 0, 34, 28, 0, 13, 130, 1, 50, 0, 0, 60, 25,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Middle, 3, 50,
                "execute_1", "hidden_2", "wind_blade_1"));

        RegisterTemplate(CharacterArchetype.Melee, 4,
            Template(460, 62, 66, 12, 52, 30, 0, 11, 130, 2, 70, 0, 0, 92, 65,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1, 50,
                "glory_2", "trample_1", "physical_reduction_1"));
        RegisterTemplate(CharacterArchetype.Magic, 4,
            Template(410, 55, 18, 70, 24, 46, 10, 6, 135, 0, 0, 1, 100, 110, 60,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3, 50,
                "resistance_break_2", "battlefield_aid_3", "magic_reduction_1"));
        RegisterTemplate(CharacterArchetype.Ranged, 4,
            Template(400, 58, 72, 0, 40, 34, 0, 14, 135, 1, 60, 0, 0, 90, 55,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Middle, 3, 50,
                "execute_1", "hit_and_run_1", "wind_blade_1"));

        // 人类 3 阶职业独立属性（同一 2 阶转职而来的职业各有不同侧重）
        RegisterProfessionTemplate("human_legion_commander",
            Template(340, 58, 44, 6, 46, 36, 0, 8, 115, 1, 60, 0, 0, 50, 50,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1, 50,
                "glory_1", "morale_boost_1", "ally_guard_2"));
        RegisterProfessionTemplate("human_duel_master",
            Template(310, 54, 54, 0, 38, 26, 0, 11, 120, 1, 70, 0, 0, 48, 30,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1, 50,
                "sword_master_1", "melee_counter_eff_2", "swift_2"));
        RegisterProfessionTemplate("human_shock_knight",
            Template(325, 55, 52, 0, 40, 30, 10, 10, 120, 1, 60, 0, 0, 68, 32,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1, 50,
                "charge_1", "glory_1", "bravery_3"));
        RegisterProfessionTemplate("human_beast_knight",
            Template(360, 52, 50, 4, 48, 40, 20, 7, 110, 1, 60, 0, 0, 45, 44,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1, 50,
                "trample_1", "survival_2", "shield_1"));
        RegisterProfessionTemplate("human_elemental_mage",
            Template(275, 50, 12, 66, 24, 44, 6, 5, 125, 0, 0, 1, 60, 65, 30,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3, 50,
                "arcane_blast_1", "magic_blade_2", "resistance_break_1"));
        RegisterProfessionTemplate("human_arcane_mage",
            Template(290, 48, 10, 60, 26, 52, 12, 6, 125, 0, 0, 1, 60, 48, 34,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3, 50,
                "magic_interference_2", "magic_reduction_1", "escape_2"));
        RegisterProfessionTemplate("human_archbishop",
            Template(300, 56, 8, 58, 28, 50, 8, 5, 120, 0, 0, 1, 60, 42, 52,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3, 50,
                "battlefield_aid_2", "divine_light_1", "morale_boost_1"));
        RegisterProfessionTemplate("human_saint",
            Template(285, 56, 10, 64, 24, 46, 6, 6, 125, 0, 0, 1, 60, 55, 36,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3, 50,
                "divine_light_2", "morale_strike_1", "battlefield_aid_1"));
        RegisterProfessionTemplate("human_monster_hunter",
            Template(300, 50, 60, 0, 30, 24, 0, 12, 130, 0, 0, 1, 60, 56, 22,
                AttackMethod.Ranged, AttackType.Physical, UnitPosition.Middle, 3, 50,
                "execute_1", "ranged_attack_1", "swift_2"));
        RegisterProfessionTemplate("human_royal_guard",
            Template(340, 52, 44, 0, 48, 38, 10, 8, 115, 1, 60, 0, 0, 40, 56,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1, 50,
                "ally_guard_2", "shield_2", "survival_2"));
        RegisterProfessionTemplate("human_phantom_thief",
            Template(275, 48, 52, 0, 28, 24, 0, 14, 130, 1, 50, 0, 0, 62, 18,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Middle, 1, 50,
                "hidden_2", "execute_1", "swift_2"));
        RegisterProfessionTemplate("human_death_master",
            Template(280, 50, 58, 0, 30, 26, 0, 13, 130, 1, 50, 0, 0, 60, 20,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Middle, 1, 50,
                "execute_1", "hidden_2", "wind_blade_1"));

        // 人类 4 阶职业独立属性（对应 3 阶各职业的 4 阶转职各有不同侧重）
        RegisterProfessionTemplate("human_empire_marshal",
            Template(470, 66, 62, 10, 54, 34, 0, 10, 130, 2, 70, 0, 0, 88, 78,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1, 50,
                "glory_2", "morale_boost_2", "ally_guard_3"));
        RegisterProfessionTemplate("human_hero",
            Template(440, 60, 72, 0, 46, 28, 0, 13, 135, 2, 80, 0, 0, 85, 55,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1, 50,
                "sword_master_1", "glory_2", "melee_counter_eff_2"));
        RegisterProfessionTemplate("human_templar_knight",
            Template(480, 62, 60, 12, 56, 36, 20, 9, 125, 1, 70, 0, 0, 70, 70,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1, 50,
                "shield_2", "physical_reduction_1", "divine_light_1"));
        RegisterProfessionTemplate("human_dragon_knight",
            Template(520, 60, 66, 8, 52, 30, 10, 10, 125, 2, 70, 0, 0, 80, 60,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1, 50,
                "trample_2", "survival_2", "charge_1"));
        RegisterProfessionTemplate("human_flame_archmage",
            Template(400, 55, 16, 76, 24, 44, 8, 6, 135, 0, 0, 1, 100, 115, 55,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3, 50,
                "magic_blade_2", "resistance_break_2", "arcane_blast_1"));
        RegisterProfessionTemplate("human_grand_archmage",
            Template(415, 55, 14, 70, 26, 52, 14, 6, 135, 0, 0, 1, 100, 95, 62,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3, 50,
                "magic_interference_2", "magic_reduction_1", "escape_2"));
        RegisterProfessionTemplate("human_pope",
            Template(420, 60, 10, 66, 28, 50, 10, 5, 130, 0, 0, 1, 100, 80, 80,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3, 50,
                "revive_1", "battlefield_aid_4", "morale_boost_2"));
        RegisterProfessionTemplate("human_proxy",
            Template(405, 60, 12, 72, 24, 48, 8, 6, 135, 0, 0, 1, 100, 105, 60,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3, 50,
                "divine_light_2", "morale_strike_2", "battlefield_aid_3"));
        RegisterProfessionTemplate("human_dragonslayer",
            Template(410, 58, 74, 0, 38, 30, 0, 13, 135, 0, 0, 1, 70, 88, 45,
                AttackMethod.Ranged, AttackType.Physical, UnitPosition.Middle, 3, 50,
                "execute_1", "ranged_attack_1", "swift_2"));
        RegisterProfessionTemplate("human_empire_wall",
            Template(500, 58, 56, 0, 62, 44, 30, 7, 120, 2, 60, 0, 0, 60, 85,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1, 50,
                "ally_guard_3", "shield_2", "survival_2"));
        RegisterProfessionTemplate("human_ethereal_thief",
            Template(390, 56, 68, 0, 34, 28, 0, 16, 135, 1, 60, 0, 0, 95, 35,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Middle, 1, 50,
                "hidden_2", "hit_and_run_1", "swift_2"));
        RegisterProfessionTemplate("human_death",
            Template(400, 58, 76, 0, 38, 30, 0, 14, 140, 1, 70, 0, 0, 90, 40,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Middle, 1, 50,
                "execute_1", "hit_and_run_1", "wind_blade_1"));
    }

    /// <summary>人类职业装备需求（对应 characters.txt 人物装备需求：武器1-2件、防具3-4件、饰品1-2件）。</summary>
    private static void RegisterEquipmentRequirements()
    {
        RegisterEquipmentRequirement("human_nomad", NomadEquipment());
        RegisterEquipmentRequirement("elf_nomad", NomadEquipment());
        RegisterEquipmentRequirement("dwarf_nomad", NomadEquipment());

        RegisterEquipmentRequirement("human_warrior", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 1, "剑", "战斧", "长矛"),
                EquipmentSlot(EquipmentType.Helmet, 1, "头盔"),
                EquipmentSlot(EquipmentType.Armor, 1, "铠甲"),
                EquipmentSlot(EquipmentType.Armor, 1, "护手"),
                EquipmentSlot(EquipmentType.Armor, 1, "战靴"),
                EquipmentSlot(EquipmentType.Accessory, 1, "强化石", "护身符")
            ));
        RegisterEquipmentRequirement("human_elite_swordsman", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 2, "剑", "战斧", "长矛"),
                EquipmentSlot(EquipmentType.Helmet, 2, "头盔"),
                EquipmentSlot(EquipmentType.Armor, 2, "铠甲"),
                EquipmentSlot(EquipmentType.Armor, 2, "护手"),
                EquipmentSlot(EquipmentType.Armor, 2, "战靴"),
                EquipmentSlot(EquipmentType.Accessory, 2, "强化石", "护身符")
            ));
        RegisterEquipmentRequirement("human_knight", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 2, "长矛", "剑", "战锤"),
                EquipmentSlot(EquipmentType.Helmet, 2, "头盔"),
                EquipmentSlot(EquipmentType.Armor, 2, "铠甲"),
                EquipmentSlot(EquipmentType.Shield, 2, "盾牌"),
                EquipmentSlot(EquipmentType.Armor, 2, "战靴"),
                EquipmentSlot(EquipmentType.Accessory, 2, "护身符", "戒指")
            ));
        RegisterEquipmentRequirement("human_legion_commander", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 3, "剑", "战斧", "长矛"),
                EquipmentSlot(EquipmentType.Helmet, 3, "头盔"),
                EquipmentSlot(EquipmentType.Armor, 3, "铠甲"),
                EquipmentSlot(EquipmentType.Armor, 3, "护手"),
                EquipmentSlot(EquipmentType.Armor, 3, "战靴"),
                EquipmentSlot(EquipmentType.Accessory, 3, "强化石", "护身符")
            ));
        RegisterEquipmentRequirement("human_duel_master", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 3, "剑"),
                EquipmentSlot(EquipmentType.Weapon, 3, "剑"),
                EquipmentSlot(EquipmentType.Helmet, 3, "头盔"),
                EquipmentSlot(EquipmentType.Armor, 3, "皮甲"),
                EquipmentSlot(EquipmentType.Armor, 3, "战靴"),
                EquipmentSlot(EquipmentType.Accessory, 3, "强化石", "戒指")
            ));
        RegisterEquipmentRequirement("human_shock_knight", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 3, "长矛", "剑", "战锤"),
                EquipmentSlot(EquipmentType.Helmet, 3, "头盔"),
                EquipmentSlot(EquipmentType.Armor, 3, "铠甲"),
                EquipmentSlot(EquipmentType.Shield, 3, "盾牌"),
                EquipmentSlot(EquipmentType.Armor, 3, "战靴"),
                EquipmentSlot(EquipmentType.Accessory, 3, "护身符", "强化石")
            ));
        RegisterEquipmentRequirement("human_beast_knight", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 3, "战兽爪牙", "长矛"),
                EquipmentSlot(EquipmentType.Helmet, 3, "头盔"),
                EquipmentSlot(EquipmentType.Armor, 3, "战兽护甲"),
                EquipmentSlot(EquipmentType.Armor, 3, "护手"),
                EquipmentSlot(EquipmentType.Armor, 3, "战靴"),
                EquipmentSlot(EquipmentType.Accessory, 3, "护身符")
            ));
        RegisterEquipmentRequirement("human_empire_marshal", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 4, "剑", "战斧", "长矛"),
                EquipmentSlot(EquipmentType.Helmet, 4, "头盔"),
                EquipmentSlot(EquipmentType.Armor, 4, "铠甲"),
                EquipmentSlot(EquipmentType.Armor, 4, "护手"),
                EquipmentSlot(EquipmentType.Armor, 4, "战靴"),
                EquipmentSlot(EquipmentType.Accessory, 4, "强化石", "护身符")
            ));
        RegisterEquipmentRequirement("human_hero", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 4, "剑"),
                EquipmentSlot(EquipmentType.Weapon, 4, "剑"),
                EquipmentSlot(EquipmentType.Helmet, 4, "头盔"),
                EquipmentSlot(EquipmentType.Armor, 4, "皮甲"),
                EquipmentSlot(EquipmentType.Armor, 4, "战靴"),
                EquipmentSlot(EquipmentType.Accessory, 4, "强化石", "戒指")
            ));
        RegisterEquipmentRequirement("human_templar_knight", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 4, "长矛", "剑", "战锤"),
                EquipmentSlot(EquipmentType.Helmet, 4, "头盔"),
                EquipmentSlot(EquipmentType.Armor, 4, "铠甲"),
                EquipmentSlot(EquipmentType.Shield, 4, "盾牌"),
                EquipmentSlot(EquipmentType.Armor, 4, "战靴"),
                EquipmentSlot(EquipmentType.Accessory, 4, "护身符", "强化石")
            ));
        RegisterEquipmentRequirement("human_dragon_knight", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 4, "战兽爪牙", "长矛"),
                EquipmentSlot(EquipmentType.Helmet, 4, "头盔"),
                EquipmentSlot(EquipmentType.Armor, 4, "战兽护甲"),
                EquipmentSlot(EquipmentType.Armor, 4, "护手"),
                EquipmentSlot(EquipmentType.Armor, 4, "战靴"),
                EquipmentSlot(EquipmentType.Accessory, 4, "护身符")
            ));
        RegisterEquipmentRequirement("human_mage_apprentice", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 1, "法杖", "匕首"),
                EquipmentSlot(EquipmentType.Helmet, 1, "帽子"),
                EquipmentSlot(EquipmentType.Armor, 1, "法袍"),
                EquipmentSlot(EquipmentType.Armor, 1, "手套"),
                EquipmentSlot(EquipmentType.Armor, 1, "鞋子"),
                EquipmentSlot(EquipmentType.Accessory, 1, "强化石", "护身符")
            ));
        RegisterEquipmentRequirement("human_mage", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 2, "法杖", "匕首"),
                EquipmentSlot(EquipmentType.Helmet, 2, "帽子"),
                EquipmentSlot(EquipmentType.Armor, 2, "法袍"),
                EquipmentSlot(EquipmentType.Armor, 2, "手套"),
                EquipmentSlot(EquipmentType.Armor, 2, "鞋子"),
                EquipmentSlot(EquipmentType.Accessory, 2, "强化石", "护身符")
            ));
        RegisterEquipmentRequirement("human_priest", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 2, "法杖", "战锤"),
                EquipmentSlot(EquipmentType.Helmet, 2, "帽子"),
                EquipmentSlot(EquipmentType.Armor, 2, "法袍"),
                EquipmentSlot(EquipmentType.Armor, 2, "手套"),
                EquipmentSlot(EquipmentType.Armor, 2, "鞋子"),
                EquipmentSlot(EquipmentType.Accessory, 2, "护身符", "技能卷轴")
            ));
        RegisterEquipmentRequirement("human_elemental_mage", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 3, "法杖", "匕首"),
                EquipmentSlot(EquipmentType.Helmet, 3, "帽子"),
                EquipmentSlot(EquipmentType.Armor, 3, "法袍"),
                EquipmentSlot(EquipmentType.Armor, 3, "手套"),
                EquipmentSlot(EquipmentType.Armor, 3, "鞋子"),
                EquipmentSlot(EquipmentType.Accessory, 3, "强化石", "护身符")
            ));
        RegisterEquipmentRequirement("human_arcane_mage", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 3, "法杖", "匕首"),
                EquipmentSlot(EquipmentType.Helmet, 3, "帽子"),
                EquipmentSlot(EquipmentType.Armor, 3, "法袍"),
                EquipmentSlot(EquipmentType.Armor, 3, "手套"),
                EquipmentSlot(EquipmentType.Armor, 3, "鞋子"),
                EquipmentSlot(EquipmentType.Accessory, 3, "强化石", "戒指")
            ));
        RegisterEquipmentRequirement("human_archbishop", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 3, "法杖", "战锤"),
                EquipmentSlot(EquipmentType.Helmet, 3, "帽子"),
                EquipmentSlot(EquipmentType.Armor, 3, "法袍"),
                EquipmentSlot(EquipmentType.Armor, 3, "手套"),
                EquipmentSlot(EquipmentType.Armor, 3, "鞋子"),
                EquipmentSlot(EquipmentType.Accessory, 3, "护身符", "技能卷轴")
            ));
        RegisterEquipmentRequirement("human_saint", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 3, "法杖", "战锤"),
                EquipmentSlot(EquipmentType.Helmet, 3, "帽子"),
                EquipmentSlot(EquipmentType.Armor, 3, "法袍"),
                EquipmentSlot(EquipmentType.Armor, 3, "手套"),
                EquipmentSlot(EquipmentType.Armor, 3, "鞋子"),
                EquipmentSlot(EquipmentType.Accessory, 3, "护身符", "戒指")
            ));
        RegisterEquipmentRequirement("human_flame_archmage", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 4, "法杖", "匕首"),
                EquipmentSlot(EquipmentType.Helmet, 4, "帽子"),
                EquipmentSlot(EquipmentType.Armor, 4, "法袍"),
                EquipmentSlot(EquipmentType.Armor, 4, "手套"),
                EquipmentSlot(EquipmentType.Armor, 4, "鞋子"),
                EquipmentSlot(EquipmentType.Accessory, 4, "强化石", "护身符")
            ));
        RegisterEquipmentRequirement("human_grand_archmage", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 4, "法杖", "匕首"),
                EquipmentSlot(EquipmentType.Helmet, 4, "帽子"),
                EquipmentSlot(EquipmentType.Armor, 4, "法袍"),
                EquipmentSlot(EquipmentType.Armor, 4, "手套"),
                EquipmentSlot(EquipmentType.Armor, 4, "鞋子"),
                EquipmentSlot(EquipmentType.Accessory, 4, "强化石", "戒指")
            ));
        RegisterEquipmentRequirement("human_pope", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 4, "法杖", "战锤"),
                EquipmentSlot(EquipmentType.Helmet, 4, "帽子"),
                EquipmentSlot(EquipmentType.Armor, 4, "法袍"),
                EquipmentSlot(EquipmentType.Armor, 4, "手套"),
                EquipmentSlot(EquipmentType.Armor, 4, "鞋子"),
                EquipmentSlot(EquipmentType.Accessory, 4, "护身符", "技能卷轴")
            ));
        RegisterEquipmentRequirement("human_proxy", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 4, "法杖", "战锤"),
                EquipmentSlot(EquipmentType.Helmet, 4, "帽子"),
                EquipmentSlot(EquipmentType.Armor, 4, "法袍"),
                EquipmentSlot(EquipmentType.Armor, 4, "手套"),
                EquipmentSlot(EquipmentType.Armor, 4, "鞋子"),
                EquipmentSlot(EquipmentType.Accessory, 4, "护身符", "戒指")
            ));
        RegisterEquipmentRequirement("human_ranger", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 1, "弓", "弩"),
                EquipmentSlot(EquipmentType.Helmet, 1, "帽子"),
                EquipmentSlot(EquipmentType.Armor, 1, "皮甲"),
                EquipmentSlot(EquipmentType.Armor, 1, "手套"),
                EquipmentSlot(EquipmentType.Armor, 1, "鞋子"),
                EquipmentSlot(EquipmentType.Accessory, 1, "强化石", "戒指")
            ));
        RegisterEquipmentRequirement("human_sharpshooter", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 2, "弓", "弩"),
                EquipmentSlot(EquipmentType.Helmet, 2, "帽子"),
                EquipmentSlot(EquipmentType.Armor, 2, "皮甲"),
                EquipmentSlot(EquipmentType.Armor, 2, "手套"),
                EquipmentSlot(EquipmentType.Armor, 2, "鞋子"),
                EquipmentSlot(EquipmentType.Accessory, 2, "强化石", "戒指")
            ));
        RegisterEquipmentRequirement("human_stalker", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 2, "匕首"),
                EquipmentSlot(EquipmentType.Weapon, 2, "匕首"),
                EquipmentSlot(EquipmentType.Helmet, 2, "帽子"),
                EquipmentSlot(EquipmentType.Armor, 2, "皮甲"),
                EquipmentSlot(EquipmentType.Armor, 2, "鞋子"),
                EquipmentSlot(EquipmentType.Accessory, 2, "戒指", "药剂")
            ));
        RegisterEquipmentRequirement("human_monster_hunter", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 3, "弓", "弩", "火枪"),
                EquipmentSlot(EquipmentType.Helmet, 3, "帽子"),
                EquipmentSlot(EquipmentType.Armor, 3, "皮甲"),
                EquipmentSlot(EquipmentType.Armor, 3, "手套"),
                EquipmentSlot(EquipmentType.Armor, 3, "鞋子"),
                EquipmentSlot(EquipmentType.Accessory, 3, "强化石", "戒指")
            ));
        RegisterEquipmentRequirement("human_royal_guard", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 3, "剑", "长矛", "战锤"),
                EquipmentSlot(EquipmentType.Helmet, 3, "头盔"),
                EquipmentSlot(EquipmentType.Armor, 3, "铠甲"),
                EquipmentSlot(EquipmentType.Shield, 3, "盾牌"),
                EquipmentSlot(EquipmentType.Armor, 3, "战靴"),
                EquipmentSlot(EquipmentType.Accessory, 3, "护身符")
            ));
        RegisterEquipmentRequirement("human_phantom_thief", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 3, "匕首"),
                EquipmentSlot(EquipmentType.Weapon, 3, "匕首"),
                EquipmentSlot(EquipmentType.Helmet, 3, "帽子"),
                EquipmentSlot(EquipmentType.Armor, 3, "皮甲"),
                EquipmentSlot(EquipmentType.Armor, 3, "鞋子"),
                EquipmentSlot(EquipmentType.Accessory, 3, "戒指", "药剂")
            ));
        RegisterEquipmentRequirement("human_death_master", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 3, "匕首"),
                EquipmentSlot(EquipmentType.Weapon, 3, "匕首"),
                EquipmentSlot(EquipmentType.Helmet, 3, "帽子"),
                EquipmentSlot(EquipmentType.Armor, 3, "皮甲"),
                EquipmentSlot(EquipmentType.Armor, 3, "鞋子"),
                EquipmentSlot(EquipmentType.Accessory, 3, "戒指", "药剂")
            ));
        RegisterEquipmentRequirement("human_dragonslayer", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 4, "弓", "弩", "火枪"),
                EquipmentSlot(EquipmentType.Helmet, 4, "帽子"),
                EquipmentSlot(EquipmentType.Armor, 4, "皮甲"),
                EquipmentSlot(EquipmentType.Armor, 4, "手套"),
                EquipmentSlot(EquipmentType.Armor, 4, "鞋子"),
                EquipmentSlot(EquipmentType.Accessory, 4, "强化石", "戒指")
            ));
        RegisterEquipmentRequirement("human_empire_wall", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 4, "剑", "长矛", "战锤"),
                EquipmentSlot(EquipmentType.Helmet, 4, "头盔"),
                EquipmentSlot(EquipmentType.Armor, 4, "铠甲"),
                EquipmentSlot(EquipmentType.Shield, 4, "盾牌"),
                EquipmentSlot(EquipmentType.Armor, 4, "战靴"),
                EquipmentSlot(EquipmentType.Accessory, 4, "护身符")
            ));
        RegisterEquipmentRequirement("human_ethereal_thief", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 4, "匕首"),
                EquipmentSlot(EquipmentType.Weapon, 4, "匕首"),
                EquipmentSlot(EquipmentType.Helmet, 4, "帽子"),
                EquipmentSlot(EquipmentType.Armor, 4, "皮甲"),
                EquipmentSlot(EquipmentType.Armor, 4, "鞋子"),
                EquipmentSlot(EquipmentType.Accessory, 4, "戒指", "药剂")
            ));
        RegisterEquipmentRequirement("human_death", Requirement(
                EquipmentSlot(EquipmentType.Weapon, 4, "匕首"),
                EquipmentSlot(EquipmentType.Weapon, 4, "匕首"),
                EquipmentSlot(EquipmentType.Helmet, 4, "帽子"),
                EquipmentSlot(EquipmentType.Armor, 4, "皮甲"),
                EquipmentSlot(EquipmentType.Armor, 4, "鞋子"),
                EquipmentSlot(EquipmentType.Accessory, 4, "戒指", "药剂")
            ));
    }

    private static void RegisterEquipmentRequirement(string professionId, List<UnitEquipmentSlot> slots)
    {
        if (string.IsNullOrWhiteSpace(professionId) || slots == null) return;
        equipmentRequirements[professionId] = slots;
    }

    private static List<UnitEquipmentSlot> Requirement(params UnitEquipmentSlot[] slots)
    {
        var list = new List<UnitEquipmentSlot>();
        if (slots != null)
        {
            foreach (UnitEquipmentSlot slot in slots)
            {
                if (slot != null) list.Add(slot);
            }
        }
        return list;
    }

    private static UnitEquipmentSlot EquipmentSlot(EquipmentType type, int rank, params string[] names)
    {
        return new UnitEquipmentSlot(type, rank, names);
    }

    private static List<UnitEquipmentSlot> NomadEquipment()
    {
        return Requirement(
            EquipmentSlot(EquipmentType.Weapon, 0, "匕首", "短棍"),
            EquipmentSlot(EquipmentType.Armor, 0, "布衣"));
    }

    /// <summary>按职业应用装备需求：生成对应栏位（武器1-2件、防具3-4件、饰品1-2件）。</summary>
    public static bool ApplyProfessionEquipment(GameCharacter character, string professionId)
    {
        if (character == null || string.IsNullOrWhiteSpace(professionId)) return false;
        if (!equipmentRequirements.TryGetValue(professionId, out List<UnitEquipmentSlot> slots) || slots == null)
        {
            return false;
        }

        character.equipmentSlots = new List<UnitEquipmentSlot>();
        foreach (UnitEquipmentSlot slot in slots)
        {
            character.equipmentSlots.Add(slot.Copy());
        }

        return true;
    }
    private static void RegisterTemplate(CharacterArchetype archetype, int tier, CharacterStatTemplate template)
    {
        templates[(archetype, Mathf.Clamp(tier, 1, 4))] = template;
    }

    private static void RegisterProfessionTemplate(string professionId, CharacterStatTemplate template)
    {
        if (string.IsNullOrWhiteSpace(professionId) || template == null) return;
        professionTemplates[professionId] = template;
    }

    private static CharacterStatTemplate Template(int health, int morale, int attackPower, int magicPower,
        int physicalDefense, int magicDefense, int shield, int speed, int attackEfficiency,
        int meleeCounterCount, int meleeCounterEfficiency, int rangedCounterCount,
        int rangedCounterEfficiency, int breakthroughEfficiency, int guardEfficiency,
        AttackMethod attackMethod, AttackType attackType, UnitPosition position, int attackRange,
        int injuryRate, params string[] skillIds)
    {
        var template = new CharacterStatTemplate
        {
            health = health,
            morale = morale,
            attackPower = attackPower,
            magicPower = magicPower,
            physicalDefense = physicalDefense,
            magicDefense = magicDefense,
            shield = shield,
            speed = speed,
            attackEfficiency = attackEfficiency,
            meleeCounterCount = meleeCounterCount,
            meleeCounterEfficiency = meleeCounterEfficiency,
            rangedCounterCount = rangedCounterCount,
            rangedCounterEfficiency = rangedCounterEfficiency,
            breakthroughEfficiency = breakthroughEfficiency,
            guardEfficiency = guardEfficiency,
            attackMethod = attackMethod,
            attackType = attackType,
            position = position,
            attackRange = attackRange,
            injuryRate = injuryRate,
            skillIds = new List<string>(skillIds ?? Array.Empty<string>())
        };
        return template;
    }

    private static CharacterStatTemplate NomadTemplate()
    {
        return Template(90, 28, 10, 0, 6, 4, 0, 5, 75,
            1, 25, 0, 0, 5, 10,
            AttackMethod.Melee, AttackType.Physical, UnitPosition.Back, 1, 65);
    }

    /// <summary>按职业应用对应的人物战斗属性模板（优先职业专属模板，其次按阶位/系兜底）。</summary>
    public static bool ApplyProfessionStats(GameCharacter character, string professionId)
    {
        if (character == null || string.IsNullOrWhiteSpace(professionId)) return false;
        CharacterArchetype archetype = GetArchetype(professionId);
        int tier = 1;
        ProfessionDefinition profession = ProfessionRegistry.Find(professionId);
        if (profession != null) tier = Mathf.Clamp(profession.tier, 0, 4);
        CharacterStatTemplate template = professionTemplates.TryGetValue(professionId, out CharacterStatTemplate specific)
            ? specific
            : templates.TryGetValue((archetype, tier), out CharacterStatTemplate fallback)
                ? fallback
                : null;
        if (template == null) return false;

        character.maxHealth = template.health;
        character.health = template.health;
        character.maxMorale = template.morale;
        character.morale = template.morale;
        character.attackPower = template.attackPower;
        character.magicPower = template.magicPower;
        character.physicalDefense = template.physicalDefense;
        character.magicDefense = template.magicDefense;
        character.shield = template.shield;
        character.speed = template.speed;
        character.attackEfficiency = template.attackEfficiency;
        character.meleeCounterCount = template.meleeCounterCount;
        character.meleeCounterEfficiency = template.meleeCounterEfficiency;
        character.rangedCounterCount = template.rangedCounterCount;
        character.rangedCounterEfficiency = template.rangedCounterEfficiency;
        character.breakthroughEfficiency = template.breakthroughEfficiency;
        character.guardEfficiency = template.guardEfficiency;
        character.attackMethod = template.attackMethod;
        character.attackType = template.attackType;
        character.position = template.position;
        character.attackRange = template.attackRange;
        character.injuryRate = template.injuryRate;
        character.physicalDamageReduction = 0;
        character.magicDamageReduction = 0;
        character.meleeDamageReduction = 0;
        character.rangedDamageReduction = 0;

        character.skills = new List<GameSkill>();
        foreach (string skillId in template.skillIds)
        {
            GameSkill skill = SkillRegistry.CreateInstance(skillId);
            if (skill != null) character.skills.Add(skill);
        }
        character.Normalize();
        return true;
    }

    public static bool ApplyNomadCombatProfession(GameCharacter character)
    {
        if (character == null) return false;
        string nomadId = ProfessionRegistry.NomadId(character.race);
        ProfessionDefinition nomad = ProfessionRegistry.Find(nomadId);
        if (nomad == null || nomad.race != character.race) return false;

        var productionSkills = new List<GameSkill>();
        if (character.skills != null)
        {
            foreach (GameSkill skill in character.skills)
            {
                if (skill != null && skill.type == SkillType.Production)
                {
                    productionSkills.Add(skill.Copy());
                }
            }
        }

        character.professionId = nomad.id;
        character.profession = nomad.name;
        character.rank = 0;
        ApplyProfessionEquipment(character, nomad.id);
        ApplyProfessionStats(character, nomad.id);
        foreach (GameSkill skill in productionSkills) character.skills.Add(skill);
        return true;
    }

    private static CharacterArchetype GetArchetype(string professionId)
    {
        if (string.IsNullOrWhiteSpace(professionId)) return CharacterArchetype.Melee;
        string id = professionId;
        if (id.StartsWith("human_mage") || id.EndsWith("_mage") ||
            id.StartsWith("human_priest") ||
            id.StartsWith("human_archbishop") || id.StartsWith("human_saint") ||
            id.StartsWith("human_pope") || id.StartsWith("human_proxy") ||
            id.StartsWith("human_flame_archmage") || id.StartsWith("human_grand_archmage"))
        {
            return CharacterArchetype.Magic;
        }
        if (id.StartsWith("human_ranger") || id.StartsWith("human_sharpshooter") ||
            id.StartsWith("human_stalker") || id.StartsWith("human_monster_hunter") ||
            id.StartsWith("human_dragonslayer"))
        {
            return CharacterArchetype.Ranged;
        }
        if (id.StartsWith("elf_chanter") || id.StartsWith("elf_druid") ||
            id.StartsWith("elf_nature_mage") || id.StartsWith("elf_soul_druid") ||
            id.StartsWith("elf_beast_druid") || id.StartsWith("elf_life_shepherd") ||
            id.StartsWith("elf_thorn_herald") || id.StartsWith("elf_dream_walker") ||
            id.StartsWith("elf_forest_calamity") || id.StartsWith("elf_song_of_life") ||
            id.StartsWith("elf_thorn_king") || id.StartsWith("elf_tree_guardian") ||
            id.StartsWith("elf_tree_elder"))
        {
            return CharacterArchetype.Magic;
        }
        if (id.StartsWith("elf_ranger") || id.StartsWith("elf_windstrider") ||
            id.StartsWith("elf_windwalker") || id.StartsWith("elf_wind_god_archer"))
        {
            return CharacterArchetype.Ranged;
        }
        if (id.StartsWith("elf_"))
        {
            return CharacterArchetype.Melee;
        }
        return CharacterArchetype.Melee;
    }

    public static IReadOnlyList<GameCharacter> Characters => registeredCharacters;

    public static bool Register(GameCharacter character)
    {
        if (character == null || string.IsNullOrWhiteSpace(character.id))
        {
            return false;
        }

        foreach (GameCharacter registered in registeredCharacters)
        {
            if (registered.id == character.id)
            {
                return false;
            }
        }

        character.Normalize();
        registeredCharacters.Add(character);
        return true;
    }

    public static GameCharacter CreateInstance(string characterId)
    {
        foreach (GameCharacter character in registeredCharacters)
        {
            if (character.id == characterId)
            {
                GameCharacter instance = character.Copy();
                instance.displayName = CharacterNameRegistry.Next(instance.race);
                return instance;
            }
        }

        return null;
    }

    /// <summary>
    /// 为精英 Camp 按种族和英雄阶位创建一名独立人物实例。
    /// 运行时职业表是英雄数据的唯一来源；若指定阶位没有职业，则回退到该种族可用的最高阶职业。
    /// </summary>
    public static GameCharacter CreateRandomProfessionInstance(UnitRace race, int tier,
        System.Random random, string instanceId = null)
    {
        tier = Mathf.Clamp(tier, 1, 4);
        random ??= new System.Random();
        var exact = new List<ProfessionDefinition>();
        var fallback = new List<ProfessionDefinition>();
        int bestTier = 0;
        foreach (ProfessionDefinition profession in ProfessionRegistry.Professions)
        {
            if (profession == null || profession.race != race) continue;
            if (profession.tier == tier) exact.Add(profession);
            if (profession.tier <= tier && profession.tier >= bestTier)
            {
                if (profession.tier > bestTier)
                {
                    fallback.Clear();
                    bestTier = profession.tier;
                }
                fallback.Add(profession);
            }
        }

        List<ProfessionDefinition> pool = exact.Count > 0 ? exact : fallback;
        if (pool.Count == 0) return null;
        ProfessionDefinition chosen = pool[random.Next(pool.Count)];
        return CreateProfessionInstance(chosen.id, race, instanceId);
    }

    public static GameCharacter CreateProfessionInstance(string professionId, UnitRace race,
        string instanceId = null)
    {
        ProfessionDefinition chosen = ProfessionRegistry.Find(professionId);
        if (chosen == null || chosen.race != race) return null;
        var character = new GameCharacter
        {
            id = string.IsNullOrWhiteSpace(instanceId)
                ? $"camp_hero_{Guid.NewGuid():N}"
                : instanceId,
            displayName = CharacterNameRegistry.Next(race),
            rank = chosen.tier,
            race = race,
            level = Mathf.Max(1, chosen.tier * 5),
            profession = chosen.name,
            professionId = chosen.id,
            accentColor = race switch
            {
                UnitRace.Elf => new Color(0.38f, 0.72f, 0.46f),
                UnitRace.Dwarf => new Color(0.72f, 0.48f, 0.26f),
                _ => new Color(0.58f, 0.66f, 0.78f)
            }
        };
        ApplyProfessionEquipment(character, chosen.id);
        ApplyProfessionStats(character, chosen.id);
        character.Normalize();
        return character;
    }

    private static GameCharacter CreateInitialCharacter()
    {
        return CreateRacialCharacter(
            "character_001", CharacterNameRegistry.Next(UnitRace.Human), UnitRace.Human,
            "战士", "human_warrior",
            new Color(0.47f, 0.73f, 0.65f));
    }

    private static GameCharacter CreateMageApprenticeCharacter()
    {
        return CreateRacialCharacter(
            "character_002", CharacterNameRegistry.Next(UnitRace.Human), UnitRace.Human,
            "法师学徒", "human_mage_apprentice",
            new Color(0.45f, 0.62f, 0.86f));
    }

    private static GameCharacter CreateRangerCharacter()
    {
        return CreateRacialCharacter(
            "character_003", CharacterNameRegistry.Next(UnitRace.Human), UnitRace.Human,
            "游侠", "human_ranger",
            new Color(0.55f, 0.78f, 0.42f));
    }

    private static GameCharacter CreateCraftsmanCharacter()
    {
        GameCharacter character = CreateRacialCharacter(
            "character_004", CharacterNameRegistry.Next(UnitRace.Human), UnitRace.Human,
            "游民", ProfessionRegistry.NomadId(UnitRace.Human),
            new Color(0.82f, 0.58f, 0.28f));
        if (character == null) return null;
        character.AssignProductionProfession("production_apprentice");

        AddProductionSkillsThroughTier(character, ProductionSkillTreeType.Forging, "crafting", 3, 3);
        AddProductionSkillsThroughTier(character, ProductionSkillTreeType.Forging, "forging", 2, 2);
        AddProductionSkillsThroughTier(character, ProductionSkillTreeType.Processing, "craftsmanship", 3, 3);
        AddProductionSkillsThroughTier(character, ProductionSkillTreeType.Gathering, "mining", 2, 2);
        AddProductionSkillsThroughTier(character, ProductionSkillTreeType.Gathering, "biological", 2, 2);
        AddProductionSkillsThroughTier(character, ProductionSkillTreeType.Construction, "construction", 2, 2);
        character.Normalize();
        return character;
    }

    private static void AddProductionSkillsThroughTier(GameCharacter character,
        ProductionSkillTreeType tree, string branchId, int tier, int level)
    {
        ProductionSkillTreePage page = ProductionSkillTreeRegistry.Find(tree);
        if (page == null) return;
        foreach (ProductionSkillTreeBranch branch in page.branches)
        {
            if (branch.id != branchId) continue;
            foreach (ProductionSkillTreeNode node in branch.nodes)
            {
                if (node.tier > tier) break;
                int skillLevel = node.tier == tier ? level : 1;
                GameSkill skill = SkillRegistry.CreateInstance(node.id, skillLevel);
                if (skill != null) character.AddSkill(skill);
            }
            return;
        }
    }

    private static GameCharacter CreateRacialCharacter(string id, string displayName, UnitRace race,
        string profession, string professionId, Color accentColor)
    {
        ProfessionDefinition definition = ProfessionRegistry.Find(professionId);
        var character = new GameCharacter
        {
            id = id,
            displayName = string.IsNullOrWhiteSpace(displayName) ? CharacterNameRegistry.Next(race) : displayName,
            rank = definition?.tier ?? 0,
            race = race,
            level = 1,
            experience = 0,
            profession = profession,
            professionId = professionId,
            accentColor = accentColor
        };
        if (!ApplyProfessionEquipment(character, professionId))
        {
            character.equipmentSlots = new List<UnitEquipmentSlot>
            {
                new(EquipmentType.Weapon, 1),
                new(EquipmentType.Armor, 1),
                new(EquipmentType.Helmet, 1),
                new(EquipmentType.Accessory, 1)
            };
        }
        ApplyProfessionStats(character, professionId);
        character.Normalize();
        return character;
    }
}

public sealed class CharacterPartySystem
{
    private static readonly string[] StartingCharacterIds =
    {
        "character_004", // 制作学徒（战斗职业为游民）
        "character_001", // 战士
        "character_002", // 法师学徒
        "character_003"  // 游侠
    };

    private readonly List<GameCharacter> members = new();

    public IReadOnlyList<GameCharacter> Members => members;
    public int SelectedIndex { get; private set; }
    public GameCharacter SelectedCharacter => members.Count == 0 ? null : members[SelectedIndex];

    public int AliveCount
    {
        get
        {
            int count = 0;
            foreach (GameCharacter member in members)
            {
                if (member.IsAlive) count++;
            }

            return count;
        }
    }

    public CharacterPartySystem()
        : this(StartingCharacterIds)
    {
    }

    public CharacterPartySystem(IEnumerable<string> startingCharacterIds)
    {
        if (startingCharacterIds == null) return;
        foreach (string characterId in startingCharacterIds)
        {
            GameCharacter character = CharacterRegistry.CreateInstance(characterId);
            if (character != null)
            {
                members.Add(character);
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

    /// <summary>将招募的人物加入队伍。</summary>
    public bool Add(GameCharacter character)
    {
        if (character == null) return false;
        members.Add(character);
        return true;
    }
}
