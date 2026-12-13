using System;
using System.Collections.Generic;
using UnityEngine;

public enum CharacterRole
{
    Hero,
    Craftsman
}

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
        // 英雄保留装备实例，旧存档中的装备汇总需要按当前符文定义刷新。
        if (equipmentSlots != null)
            foreach (var slot in equipmentSlots)
                if (slot?.equippedItem?.socketedRunes?.Count > 0) slot.SetHeroItem(slot.equippedItem);

        // 旧档缺少暴击伤害，不能把缺失字段当作玩家主动设置的 0% 回复率。
        if (criticalDamage != 0) return;
        morale = maxMorale = 100;
        maxRecoveryRate = 50;
        criticalChance = 5;
        criticalDamage = 150;
    }
    public bool isInjured;

    public List<UnitEquipmentSlot> equipmentSlots = new();
    public List<GameSkill> skills = new();
    public Color accentColor;

    public CharacterRole Role => HasProductionProfession ? CharacterRole.Craftsman : CharacterRole.Hero;
    public SkillType RoleSkillType => HasProductionProfession ? SkillType.Production : SkillType.Combat;
    public bool IsAlive => health > 0;
    public bool CanWork => HasProductionProfession && IsAlive;
    public bool CanFight => Role == CharacterRole.Hero && IsAlive && !IsInjured;
    public bool IsInjured => isInjured;
    public int CombatPower
    {
        get
        {
            if (HasProductionProfession) return 0;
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
        var equippedStyles = new List<DecorationStyle>();
        foreach (UnitEquipmentSlot slot in equipmentSlots)
        {
            if (slot == null) continue;
            result.Add(slot.GetWeightedCombatStats(1));
            DecorationStyle style = slot.equippedItem?.DecorationStyle;
            if (style != null) equippedStyles.Add(style);
        }
        result.Add(DecorationRegistry.EvaluateResonance(equippedStyles));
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
        ProductionProfessionDefinition productionDefinition =
            ProductionProfessionRegistry.Find(productionProfessionId) ??
            ProductionProfessionRegistry.FindByName(productionProfession);
        if (productionDefinition == null)
        {
            if (string.IsNullOrWhiteSpace(profession)) profession = "无职业";
            productionExperience = 0;
            productionProfession = "";
            productionProfessionId = "";
        }
        else
        {
            // 旧版工匠还带有游民职业，保留生产进度并移除战斗身份。
            profession = "";
            professionId = "";
            rank = 0;
            experience = 0;
            equipmentSlots?.Clear();
            productionProfession = productionDefinition.name;
            productionProfessionId = productionDefinition.id;
        }
        health = Mathf.Clamp(health, 0, Mathf.Max(0, maxHealth));
        maxRecoveryRate = Mathf.Clamp(maxRecoveryRate, 0, 100);
        criticalChance = Mathf.Clamp(criticalChance, 0, 100);
        criticalDamage = Mathf.Max(100, criticalDamage);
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
        equipmentSlots ??= new List<UnitEquipmentSlot>();
        if (Role == CharacterRole.Hero && equipmentSlots.Count != 6)
        {
            var previous = equipmentSlots;
            CharacterRegistry.ApplyProfessionEquipment(this, professionId);
            foreach (var old in previous)
            {
                if (old?.equippedItem == null) continue;
                var match = equipmentSlots.Find(slot => slot.equippedItem == null && slot.Accepts(old.equippedItem));
                match?.SetHeroItem(old.equippedItem);
            }
        }
        skills ??= new List<GameSkill>();
        for (int index = skills.Count - 1; index >= 0; index--)
        {
            GameSkill skill = skills[index];
            if (skill == null || skill.type != RoleSkillType)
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
            if (slot.equippedItem != null) slot.SetHeroItem(slot.equippedItem);
        }
    }

    public void SetEquipmentSlotCount(int count)
    {
        count = HasProductionProfession ? 0 : Mathf.Max(0, count);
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
        if (HasProductionProfession || index < 0 || index >= equipmentSlots.Count)
        {
            return false;
        }

        equipmentSlots[index] = new UnitEquipmentSlot(type, slotRank);
        return true;
    }

    public bool EquipEquipment(int slotIndex, EquipmentItem item, int quantity = 1)
    {
        if (HasProductionProfession || slotIndex < 0 || slotIndex >= equipmentSlots.Count || item == null) return false;
        UnitEquipmentSlot slot = equipmentSlots[slotIndex];
        return slot != null && slot.SetEquipmentStack(item, quantity, 1);
    }

    public bool IsSkillUnlocked(GameSkill skill)
    {
        if (skill == null || skill.type != RoleSkillType) return false;
        if (string.IsNullOrWhiteSpace(skill.unlockDescription)) return true;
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
        if (skill == null || skill.type != RoleSkillType)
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
        if (skillType != RoleSkillType || string.IsNullOrWhiteSpace(skillId) || skills == null) return 0;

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
        if (!string.IsNullOrWhiteSpace(professionId) ||
            (!string.IsNullOrWhiteSpace(profession) && profession != "无职业")) return false;
        productionProfessionId = definition.id;
        productionProfession = definition.name;
        Normalize();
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

    // 职业晋升只补齐基础制造节点，保留招募时自带的高阶技能和专精。
    public void LearnProfessionSkills()
    {
        if (!HasProductionProfession) return;
        int tier = ProductionProfessionTier * 2 - 1;
        var page = ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Forging);
        foreach (var branch in page.branches)
        {
            if (branch.id == "equipment_specialization") continue;
            foreach (var node in branch.nodes)
                if (node.tier <= tier && GetSkillLevel(node.id, SkillType.Production) == 0)
                    AddSkill(SkillRegistry.CreateInstance(node.id));
        }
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
        if (promoted) LearnProfessionSkills();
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

    internal static void Reserve(string name)
    {
        if (!string.IsNullOrWhiteSpace(name)) usedNames.Add(name);
    }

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
    public int morale = 100;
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
    public int maxRecoveryRate = 50;
    public int criticalChance = 5;
    public int criticalDamage = 150;
    public List<string> skillIds = new();
}

public static class CharacterRegistry
{
    private static readonly List<GameCharacter> registeredCharacters = new();
    private static readonly Dictionary<(CharacterArchetype, int), CharacterStatTemplate> templates = new();
    private static readonly Dictionary<string, CharacterStatTemplate> professionTemplates = new();

    static CharacterRegistry()
    {
        RegisterTemplates();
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
            Template(200, 32, 0, 26, 12, 0, 6, 105, 1, 60, 0, 0, 12, 25,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1,
                "combat_basic_training", "survival_1", "bravery_1"));
        RegisterTemplate(CharacterArchetype.Magic, 1,
            Template(165, 12, 40, 16, 26, 0, 5, 115, 0, 0, 1, 50, 25, 20,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3,
                "combat_basic_training", "arcane_blast_1", "escape_1"));
        RegisterTemplate(CharacterArchetype.Ranged, 1,
            Template(180, 36, 0, 18, 12, 0, 9, 115, 0, 0, 1, 50, 30, 18,
                AttackMethod.Ranged, AttackType.Physical, UnitPosition.Middle, 3,
                "combat_basic_training", "ranged_attack_1", "swift_1"));

        RegisterTemplate(CharacterArchetype.Melee, 2,
            Template(255, 44, 0, 34, 18, 0, 8, 120, 1, 60, 0, 0, 38, 35,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1,
                "bravery_2", "shield_1", "charge_1"));
        RegisterTemplate(CharacterArchetype.Magic, 2,
            Template(210, 15, 55, 22, 40, 8, 5, 120, 0, 0, 1, 60, 45, 30,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3,
                "magic_blade_1", "battlefield_aid_1", "magic_reduction_1"));
        RegisterTemplate(CharacterArchetype.Ranged, 2,
            Template(220, 50, 0, 22, 16, 0, 12, 125, 0, 0, 1, 50, 50, 22,
                AttackMethod.Ranged, AttackType.Physical, UnitPosition.Middle, 3,
                "hidden_1", "melee_counter_eff_1", "ranged_first_strike"));

        RegisterTemplate(CharacterArchetype.Melee, 3,
            Template(330, 48, 8, 42, 34, 0, 9, 115, 1, 60, 0, 0, 52, 38,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1,
                "glory_1", "melee_counter_eff_2", "sword_master_1"));
        RegisterTemplate(CharacterArchetype.Magic, 3,
            Template(285, 14, 62, 26, 46, 8, 5, 125, 0, 0, 1, 60, 55, 32,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3,
                "magic_blade_2", "resistance_break_1", "battlefield_aid_2"));
        RegisterTemplate(CharacterArchetype.Ranged, 3,
            Template(290, 58, 0, 34, 28, 0, 13, 130, 1, 50, 0, 0, 60, 25,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Middle, 3,
                "execute_1", "hidden_2", "wind_blade_1"));

        RegisterTemplate(CharacterArchetype.Melee, 4,
            Template(460, 66, 12, 52, 30, 0, 11, 130, 2, 70, 0, 0, 92, 65,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1,
                "glory_2", "trample_1", "physical_reduction_1"));
        RegisterTemplate(CharacterArchetype.Magic, 4,
            Template(410, 18, 70, 24, 46, 10, 6, 135, 0, 0, 1, 100, 110, 60,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3,
                "resistance_break_2", "battlefield_aid_3", "magic_reduction_1"));
        RegisterTemplate(CharacterArchetype.Ranged, 4,
            Template(400, 72, 0, 40, 34, 0, 14, 135, 1, 60, 0, 0, 90, 55,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Middle, 3,
                "execute_1", "hit_and_run_1", "wind_blade_1"));

        // 人类 3 阶职业独立属性（同一 2 阶转职而来的职业各有不同侧重）
        RegisterProfessionTemplate("human_legion_commander",
            Template(340, 44, 6, 46, 36, 0, 8, 115, 1, 60, 0, 0, 50, 50,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1,
                "glory_1", "morale_boost_1", "ally_guard_2"));
        RegisterProfessionTemplate("human_duel_master",
            Template(310, 54, 0, 38, 26, 0, 11, 120, 1, 70, 0, 0, 48, 30,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1,
                "sword_master_1", "melee_counter_eff_2", "swift_2"));
        RegisterProfessionTemplate("human_shock_knight",
            Template(325, 52, 0, 40, 30, 10, 10, 120, 1, 60, 0, 0, 68, 32,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1,
                "charge_1", "glory_1", "bravery_3"));
        RegisterProfessionTemplate("human_beast_knight",
            Template(360, 50, 4, 48, 40, 20, 7, 110, 1, 60, 0, 0, 45, 44,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1,
                "trample_1", "survival_2", "shield_1"));
        RegisterProfessionTemplate("human_elemental_mage",
            Template(275, 12, 66, 24, 44, 6, 5, 125, 0, 0, 1, 60, 65, 30,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3,
                "arcane_blast_1", "magic_blade_2", "resistance_break_1"));
        RegisterProfessionTemplate("human_arcane_mage",
            Template(290, 10, 60, 26, 52, 12, 6, 125, 0, 0, 1, 60, 48, 34,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3,
                "magic_interference_2", "magic_reduction_1", "escape_2"));
        RegisterProfessionTemplate("human_archbishop",
            Template(300, 8, 58, 28, 50, 8, 5, 120, 0, 0, 1, 60, 42, 52,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3,
                "battlefield_aid_2", "divine_light_1", "morale_boost_1"));
        RegisterProfessionTemplate("human_saint",
            Template(285, 10, 64, 24, 46, 6, 6, 125, 0, 0, 1, 60, 55, 36,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3,
                "divine_light_2", "morale_strike_1", "battlefield_aid_1"));
        RegisterProfessionTemplate("human_monster_hunter",
            Template(300, 60, 0, 30, 24, 0, 12, 130, 0, 0, 1, 60, 56, 22,
                AttackMethod.Ranged, AttackType.Physical, UnitPosition.Middle, 3,
                "execute_1", "ranged_attack_1", "swift_2"));
        RegisterProfessionTemplate("human_royal_guard",
            Template(340, 44, 0, 48, 38, 10, 8, 115, 1, 60, 0, 0, 40, 56,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1,
                "ally_guard_2", "shield_2", "survival_2"));
        RegisterProfessionTemplate("human_phantom_thief",
            Template(275, 52, 0, 28, 24, 0, 14, 130, 1, 50, 0, 0, 62, 18,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Middle, 1,
                "hidden_2", "execute_1", "swift_2"));
        RegisterProfessionTemplate("human_death_master",
            Template(280, 58, 0, 30, 26, 0, 13, 130, 1, 50, 0, 0, 60, 20,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Middle, 1,
                "execute_1", "hidden_2", "wind_blade_1"));

        // 人类 4 阶职业独立属性（对应 3 阶各职业的 4 阶转职各有不同侧重）
        RegisterProfessionTemplate("human_empire_marshal",
            Template(470, 62, 10, 54, 34, 0, 10, 130, 2, 70, 0, 0, 88, 78,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1,
                "glory_2", "morale_boost_2", "ally_guard_3"));
        RegisterProfessionTemplate("human_hero",
            Template(440, 72, 0, 46, 28, 0, 13, 135, 2, 80, 0, 0, 85, 55,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1,
                "sword_master_1", "glory_2", "melee_counter_eff_2"));
        RegisterProfessionTemplate("human_templar_knight",
            Template(480, 60, 12, 56, 36, 20, 9, 125, 1, 70, 0, 0, 70, 70,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1,
                "shield_2", "physical_reduction_1", "divine_light_1"));
        RegisterProfessionTemplate("human_dragon_knight",
            Template(520, 66, 8, 52, 30, 10, 10, 125, 2, 70, 0, 0, 80, 60,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1,
                "trample_2", "survival_2", "charge_1"));
        RegisterProfessionTemplate("human_flame_archmage",
            Template(400, 16, 76, 24, 44, 8, 6, 135, 0, 0, 1, 100, 115, 55,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3,
                "magic_blade_2", "resistance_break_2", "arcane_blast_1"));
        RegisterProfessionTemplate("human_grand_archmage",
            Template(415, 14, 70, 26, 52, 14, 6, 135, 0, 0, 1, 100, 95, 62,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3,
                "magic_interference_2", "magic_reduction_1", "escape_2"));
        RegisterProfessionTemplate("human_pope",
            Template(420, 10, 66, 28, 50, 10, 5, 130, 0, 0, 1, 100, 80, 80,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3,
                "revive_1", "battlefield_aid_4", "morale_boost_2"));
        RegisterProfessionTemplate("human_proxy",
            Template(405, 12, 72, 24, 48, 8, 6, 135, 0, 0, 1, 100, 105, 60,
                AttackMethod.Ranged, AttackType.Magic, UnitPosition.Back, 3,
                "divine_light_2", "morale_strike_2", "battlefield_aid_3"));
        RegisterProfessionTemplate("human_dragonslayer",
            Template(410, 74, 0, 38, 30, 0, 13, 135, 0, 0, 1, 70, 88, 45,
                AttackMethod.Ranged, AttackType.Physical, UnitPosition.Middle, 3,
                "execute_1", "ranged_attack_1", "swift_2"));
        RegisterProfessionTemplate("human_empire_wall",
            Template(500, 56, 0, 62, 44, 30, 7, 120, 2, 60, 0, 0, 60, 85,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Front, 1,
                "ally_guard_3", "shield_2", "survival_2"));
        RegisterProfessionTemplate("human_ethereal_thief",
            Template(390, 68, 0, 34, 28, 0, 16, 135, 1, 60, 0, 0, 95, 35,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Middle, 1,
                "hidden_2", "hit_and_run_1", "swift_2"));
        RegisterProfessionTemplate("human_death",
            Template(400, 76, 0, 38, 30, 0, 14, 140, 1, 70, 0, 0, 90, 40,
                AttackMethod.Melee, AttackType.Physical, UnitPosition.Middle, 1,
                "execute_1", "hit_and_run_1", "wind_blade_1"));
    }

    // 空格分隔六个独立栏位，竖线分隔同一栏的可选类别。双持占两个栏位。
    private static string HeroLoadout(string professionId) => professionId switch
    {
        "human_warrior" or "human_elite_swordsman" or "human_legion_commander" or
            "human_empire_marshal" =>
            "剑|战斧|长矛 头盔 铠甲 护手 战靴 强化石|护身符",
        "human_knight" =>
            "长矛|剑|战锤 头盔 铠甲 盾牌 战靴 护身符|戒指",
        "human_duel_master" or "human_hero" =>
            "剑 剑 头盔 皮甲 战靴 强化石|戒指",
        "human_shock_knight" or "human_templar_knight" =>
            "长矛|剑|战锤 头盔 铠甲 盾牌 战靴 护身符|强化石",
        "human_beast_knight" or "human_dragon_knight" =>
            "战兽爪牙|长矛 头盔 战兽护甲 护手 战靴 护身符",
        "human_mage_apprentice" or "human_mage" or "human_elemental_mage" or
            "human_flame_archmage" =>
            "法杖|匕首 帽子 法袍 手套 鞋子 强化石|护身符",
        "human_priest" or "human_archbishop" or "human_pope" or
            "elf_life_shepherd" or "elf_song_of_life" or "dwarf_rune_apprentice" or
            "dwarf_rune_scribe" or "dwarf_rune_engraver" =>
            "法杖|战锤 帽子 法袍 手套 鞋子 护身符|技能卷轴",
        "human_arcane_mage" or "human_grand_archmage" =>
            "法杖|匕首 帽子 法袍 手套 鞋子 强化石|戒指",
        "human_saint" or "human_proxy" =>
            "法杖|战锤 帽子 法袍 手套 鞋子 护身符|戒指",
        "human_ranger" or "human_sharpshooter" or "elf_ranger" or
            "elf_windstrider" or "elf_windwalker" or "elf_wind_god_archer" =>
            "弓|弩 帽子 皮甲 手套 鞋子 强化石|戒指",
        "human_stalker" or "human_phantom_thief" or "human_death_master" or
            "human_ethereal_thief" or "human_death" =>
            "匕首 匕首 帽子 皮甲 鞋子 戒指|药剂",
        "human_monster_hunter" or "human_dragonslayer" =>
            "弓|弩|火枪 帽子 皮甲 手套 鞋子 强化石|戒指",
        "human_royal_guard" or "human_empire_wall" =>
            "剑|长矛|战锤 头盔 铠甲 盾牌 战靴 护身符",
        "elf_warrior" =>
            "剑|长矛|战斧 头盔 皮甲 护手 战靴 强化石|护身符",
        "elf_blade_dancer" or "elf_twin_moon_swordsman" or "elf_moonlight_holy_blade" =>
            "剑 剑 头盔 皮甲 鞋子 强化石|戒指",
        "elf_guardian" or "elf_ancient_tree_guard" or "elf_eternal_guardian" =>
            "剑|长矛|战斧 头盔 铠甲 盾牌 战靴 护身符",
        "elf_elf_lord" or "elf_elf_prince" =>
            "剑|长矛|战斧 头盔 铠甲 护手 战靴 强化石|护身符",
        "elf_elk_knight" or "elf_unicorn_knight" or "elf_moon_knight" or
            "elf_moon_god_knight" =>
            "长矛|剑|战锤 头盔 铠甲 盾牌 战靴 护身符",
        "elf_nature_child" or "elf_beast_lord" or "elf_forest_will" or
            "elf_beast_druid" or "elf_forest_calamity" =>
            "战兽爪牙|长矛|匕首 帽子 皮甲 护手 战靴 护身符|药剂",
        "elf_tree_guardian" or "elf_tree_elder" =>
            "法杖|战兽爪牙 帽子 皮甲 手套 鞋子 护身符|药剂",
        "elf_chanter" or "elf_nature_mage" =>
            "法杖|匕首 帽子 法袍 手套 鞋子 护身符|强化石",
        "elf_druid" or "elf_soul_druid" or "elf_dream_walker" =>
            "法杖|战兽爪牙 帽子 法袍 手套 鞋子 护身符|药剂",
        "elf_thorn_herald" or "elf_thorn_king" =>
            "法杖|战兽爪牙 帽子 皮甲 手套 战靴 护身符|戒指",
        "dwarf_warrior" or "dwarf_heavy_infantry" or "dwarf_mountain_guard" or
            "dwarf_phalanx" or "dwarf_mountain_king" or "dwarf_iron_wall" =>
            "战斧|战锤|长矛 头盔 铠甲 盾牌 战靴 强化石|护身符",
        "dwarf_blacksmith" or "dwarf_forge_master" or "dwarf_weapon_smith" or
            "dwarf_mithril_smith" or "dwarf_legendary_smith" or "dwarf_armor_smith" or
            "dwarf_mithril_forgegod" or "dwarf_artifact_smith" or "dwarf_divine_armorer" =>
            "战锤|战斧 头盔 装甲 护手 战靴 强化石|护身符",
        "dwarf_berserker" or "dwarf_ale_berserker" or "dwarf_rage_lord" =>
            "战斧 战斧 头盔 铠甲 战靴 强化石|护身符",
        "dwarf_warhammer_master" or "dwarf_thunder_hammer" =>
            "战锤 战锤 头盔 铠甲 战靴 强化石|护身符",
        "dwarf_rune_smith" or "dwarf_rune_grandmaster" =>
            "战锤|战斧|法杖 头盔 装甲 护手 战靴 护身符|技能卷轴",
        "dwarf_apprentice" or "dwarf_mechanic_apprentice" or "dwarf_steam_engineer" or
            "dwarf_powder_smith" or "dwarf_magitek_engineer" or "dwarf_steam_master" or
            "dwarf_explosion_master" or "dwarf_magitek_master" =>
            "火枪|战锤|大炮 头盔 装甲 护手 战靴 科学部件|强化石",
        _ => "匕首|剑 帽子 皮甲 手套 鞋子 戒指|护身符"
    };

    public static bool ApplyProfessionEquipment(GameCharacter character, string professionId)
    {
        if (character == null || character.HasProductionProfession) return false;
        var slots = new List<UnitEquipmentSlot>(6);
        int rank = ProfessionRegistry.Find(professionId)?.tier ?? character.rank;
        foreach (string group in HeroLoadout(professionId).Split(' '))
        {
            string[] categories = group.Split('|');
            slots.Add(new UnitEquipmentSlot(UnitEquipmentSlot.CategoryType(categories[0]), rank, categories));
        }
        character.equipmentSlots = slots;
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

    private static CharacterStatTemplate Template(int health, int attackPower, int magicPower,
        int physicalDefense, int magicDefense, int shield, int speed, int attackEfficiency,
        int meleeCounterCount, int meleeCounterEfficiency, int rangedCounterCount,
        int rangedCounterEfficiency, int breakthroughEfficiency, int guardEfficiency,
        AttackMethod attackMethod, AttackType attackType, UnitPosition position, int attackRange,
        params string[] skillIds)
    {
        var template = new CharacterStatTemplate
        {
            health = health,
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
            skillIds = new List<string>(skillIds ?? Array.Empty<string>())
        };
        return template;
    }

    private static CharacterStatTemplate NomadTemplate()
    {
        return Template(90, 10, 0, 6, 4, 0, 5, 75,
            1, 25, 0, 0, 5, 10,
            AttackMethod.Melee, AttackType.Physical, UnitPosition.Back, 1);
    }

    /// <summary>按职业应用对应的人物战斗属性模板（优先职业专属模板，其次按阶位/系兜底）。</summary>
    public static bool ApplyProfessionStats(GameCharacter character, string professionId)
    {
        if (character == null || character.HasProductionProfession || string.IsNullOrWhiteSpace(professionId)) return false;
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
        character.maxRecoveryRate = template.maxRecoveryRate;
        character.criticalChance = template.criticalChance;
        character.criticalDamage = template.criticalDamage;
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

    public static GameCharacter CreateCraftsman(string id, UnitRace race, System.Random random = null)
    {
        var character = new GameCharacter
        {
            id = id,
            displayName = CharacterNameRegistry.Next(race, random),
            race = race,
            // 工匠仅用生命值记录存活状态，不套用战斗模板。
            health = 1,
            maxHealth = 1,
            accentColor = new Color(0.82f, 0.58f, 0.28f)
        };
        return character.AssignProductionProfession("production_apprentice") ? character : null;
    }

    private static GameCharacter CreateCraftsmanCharacter()
    {
        GameCharacter character = CreateCraftsman("character_004", UnitRace.Human);
        if (character == null) return null;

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
        ApplyProfessionEquipment(character, professionId);
        ApplyProfessionStats(character, professionId);
        character.Normalize();
        return character;
    }
}

public sealed class CharacterPartySystem
{
    private static readonly string[] StartingCharacterIds =
    {
        "character_004", // 制作学徒
        "character_001", // 战士
        "character_002", // 法师学徒
        "character_003"  // 游侠
    };

    private readonly List<GameCharacter> members = new();

    public IReadOnlyList<GameCharacter> Members => members;
    private int heroIndex = -1;
    private int craftsmanIndex = -1;
    public CharacterRole SelectedRole { get; private set; }
    public int SelectedIndex => SelectedRole == CharacterRole.Hero ? heroIndex : craftsmanIndex;
    public GameCharacter SelectedCharacter => SelectedIndex < 0 ? null : members[SelectedIndex];
    public GameCharacter SelectedCraftsman => craftsmanIndex < 0 ? null : members[craftsmanIndex];
    public int HeroCount { get; private set; }
    public int CraftsmanCount => members.Count - HeroCount;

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
            Add(character);
        }
        if (HeroCount == 0) SelectedRole = CharacterRole.Craftsman;
    }

    public void SelectRole(CharacterRole role)
    {
        SelectedRole = role;
    }

    public bool Select(int index)
    {
        if (index < 0 || index >= members.Count || SelectedIndex == index)
        {
            return false;
        }

        SelectedRole = members[index].Role;
        if (SelectedRole == CharacterRole.Hero) heroIndex = index;
        else craftsmanIndex = index;
        return true;
    }

    internal bool Remove(GameCharacter member)
    {
        int index = members.IndexOf(member);
        if (index < 0) return false;
        members.RemoveAt(index);
        if (member.Role == CharacterRole.Hero) HeroCount--;
        // 另一个分类也可能因移除操作改变下标。
        heroIndex = ShiftSelection(heroIndex, CharacterRole.Hero);
        craftsmanIndex = ShiftSelection(craftsmanIndex, CharacterRole.Craftsman);
        return true;

        int ShiftSelection(int selected, CharacterRole role)
        {
            if (selected == index) return members.FindIndex(c => c.Role == role);
            return selected > index ? selected - 1 : selected;
        }
    }

    /// <summary>将招募的人物加入队伍。</summary>
    public bool Add(GameCharacter character)
    {
        if (character == null || members.Contains(character)) return false;
        character.Normalize();
        if (character.Role == CharacterRole.Hero)
        {
            if (heroIndex < 0) heroIndex = members.Count;
            HeroCount++;
        }
        else if (craftsmanIndex < 0)
        {
            craftsmanIndex = members.Count;
        }
        members.Add(character);
        return true;
    }
}
