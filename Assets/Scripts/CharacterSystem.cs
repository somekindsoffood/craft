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
    [System.Runtime.Serialization.OptionalField] internal int heroBalanceVersion;
    [System.Runtime.Serialization.OptionalField] public int heroRecruitPrice;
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
    public int meleeCounterTargetCount => 1;
    public int meleeCounterEfficiency = 50;
    public int rangedCounterCount = 0;
    public int rangedCounterTargetCount => 1;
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
        // 英雄保留装备实例，旧存档中的装备汇总需要按当前符文定义刷新。
        if (equipmentSlots != null)
            foreach (var slot in equipmentSlots)
                if (slot?.equippedItem?.socketedRunes?.Count > 0) slot.SetHeroItem(slot.equippedItem);

        CharacterRegistry.RefreshHeroStats(this);
        HeroSkills.Restore(this);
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
    public int CombatPower => CanFight
        ? BattleActor.FromCharacter(this, BattleTeam.Left, 0).EstimateCombatPower()
        : 0;
    public int EquipmentSlotCount => equipmentSlots.Count;
    // 宝石能力随穿戴变化，不写入职业技能列表或占用技能抽取名额。
    public List<BoundGemSkill> GemSkills
    {
        get
        {
            var result = new List<BoundGemSkill>();
            if (!HasProductionProfession && equipmentSlots != null)
                foreach (var slot in equipmentSlots) BoundGemSkill.Collect(slot?.equippedItem, result);
            return result;
        }
    }

    public EquipmentCombatStats GetEquipmentCombatStats() => GetEquipmentCombatStats(out _);

    public EquipmentCombatStats GetEquipmentCombatStats(out DecorationBonus resonance) =>
        GetEquipmentCombatStats(out resonance, GemSkills);

    internal EquipmentCombatStats GetEquipmentCombatStats(out DecorationBonus resonance, List<BoundGemSkill> gems)
    {
        resonance = DecorationRegistry.EvaluateResonance(equipmentSlots);
        var result = new EquipmentCombatStats();
        if (equipmentSlots == null) return result;
        foreach (var slot in equipmentSlots)
            if (slot != null) result.Add(slot.GetWeightedCombatStats(1));
        result.Add(EquipmentMasteryBonus());
        resonance.ApplyTo(result, this);
        foreach (var skill in gems)
            if (skill.Ability.kind == HeroSkillKind.Attribute)
            {
                result.Add(skill.Ability.stat, skill.value);
                if (skill.secondary > 0) result.Add(skill.Ability.secondaryStat, skill.secondary);
            }
        return result;
    }

    // 同类别的多件装备先合计，再按属性各取整一次。跨装备装饰共鸣不属于某件装备。
    public EquipmentCombatStats EquipmentMasteryBonus()
    {
        var mastery = HeroSkills.Mastery(this);
        if (mastery == null || equipmentSlots == null) return null;
        var mastered = new EquipmentCombatStats();
        foreach (var slot in equipmentSlots)
            if (slot?.equippedItem != null && (mastery.art == HeroArt.装备大师 ||
                slot.equippedItem.category == mastery.category))
                mastered.Add(slot.GetWeightedCombatStats(1));
        return mastered.Scaled(mastery.Value(rank) / 100f);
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
    public string ProductionSkillText => SkillRegistry.Format(skills, SkillType.Production);

    public void Normalize()
    {
        AttackRules.Normalize(ref attackMethod, ref attackType, attackRange, attackPower, magicPower);
        level = Mathf.Max(1, level);
        experience = Mathf.Max(0, experience);
        productionExperience = Mathf.Max(0, productionExperience);
        if (!ProductionProfessionRegistry.Matches(productionProfessionId, productionProfession))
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
            productionProfession = ProductionProfessionRegistry.Name;
            productionProfessionId = ProductionProfessionRegistry.Id;
            level = ArtisanGrowth.Level(productionExperience);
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
        meleeCounterEfficiency = Mathf.Max(0, meleeCounterEfficiency);
        rangedCounterCount = Mathf.Max(0, rangedCounterCount);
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
            // 旧版通用提速、增产节点退出技能树，点数由剩余技能自动重算。
            if (skill == null || skill.type != RoleSkillType || skill.id is "artisan_craft" or "artisan_speed" or "artisan_yield" ||
                skill.id?.StartsWith("production_gathering", StringComparison.Ordinal) == true)
            {
                skills.RemoveAt(index);
                continue;
            }

            // 旧存档允许提前点满提速。保留已解锁的等级，超出部分自动退回可用点数。
            if (skill.type == SkillType.Production && ProductionSkillTreeRegistry.FindNode(skill.id)?.speedPrerequisites != null)
            {
                int cap = ArtisanGrowth.UnlockedCap(this, skill.id);
                if (cap == 0)
                {
                    skills.RemoveAt(index);
                    continue;
                }
                skill.level = Mathf.Min(skill.level, cap);
            }
            skill.level = EquipmentSpecializationRules.IsSpecializationSkill(skill.id)
                ? EquipmentSpecializationRules.ClampLevel(skill.level)
                : Mathf.Max(1, skill.level);
        }

        CharacterRegistry.RefreshHeroStats(this);
        HeroSkills.Restore(this);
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

        var d = HeroSkills.Find(skill.id);
        if (d != null && d.IsMastery && (HeroSkills.Mastery(this) != null ||
            !System.Linq.Enumerable.Contains(HeroSkills.Candidates(professionId), d))) return false;

        if (skill.type == SkillType.Production)
        {
            ProductionSkillTreeNode node = ProductionSkillTreeRegistry.FindNode(skill.id);
            if (node?.speedPrerequisites != null && skill.level > ArtisanGrowth.UnlockedCap(this, skill.id))
                return false;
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
        if (!ProductionProfessionRegistry.Matches(productionProfessionDefinitionId, null)) return false;
        if (!string.IsNullOrWhiteSpace(professionId) ||
            (!string.IsNullOrWhiteSpace(profession) && profession != "无职业")) return false;
        productionProfessionId = ProductionProfessionRegistry.Id;
        productionProfession = ProductionProfessionRegistry.Name;
        Normalize();
        return true;
    }

    // 等级补齐制造和成品加工资格，不消耗技能点，保留招募时的专精。
    public void LearnProfessionSkills()
    {
        if (!HasProductionProfession) return;
        int tier = ArtisanGrowth.RecipeRank(level);
        var page = ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Forging);
        foreach (var branch in page.branches)
        {
            if (branch.id == "equipment_specialization" || ArtisanGrowth.IsTalentBranch(branch.id)) continue;
            foreach (var node in branch.nodes)
                if (node.tier <= tier && GetSkillLevel(node.id, SkillType.Production) == 0)
                    AddSkill(SkillRegistry.CreateInstance(node.id));
        }
        LearnProcessingSkills(tier);
    }

    internal void LearnProcessingSkills(int tier, params string[] branches)
    {
        if (!HasProductionProfession) return;
        foreach (var branch in ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing).branches)
        {
            if (ArtisanGrowth.IsTalentBranch(branch.id)) continue;
            if (branches.Length > 0 && Array.IndexOf(branches, branch.id) < 0) continue;
            foreach (var node in branch.nodes)
            {
                if (node.tier > tier) break;
                if (GetSkillLevel(node.id, SkillType.Production) == 0)
                    AddSkill(SkillRegistry.CreateInstance(node.id, node.tier));
            }
        }
    }

    public bool AddProductionExperience(int amount)
    {
        if (!HasProductionProfession || amount <= 0) return false;
        int previous = level;
        productionExperience = (int)Math.Min(int.MaxValue, (long)productionExperience + amount);
        level = ArtisanGrowth.Level(productionExperience);
        if (level <= previous) return false;
        LearnProfessionSkills();
        return true;
    }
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

        for (int attempt = 0; attempt < 64; attempt++)
        {
            string candidate = pool[random.Next(pool.Length)] + " " + random.Next(10, 100);
            if (usedNames.Add(candidate)) return candidate;
        }

        // 长局反复招募可能用尽所有两位数字后缀。保留旧名字，改用可延伸的序号。
        string prefix = pool[random.Next(pool.Length)] + " ";
        int suffix = 100;
        while (!usedNames.Add(prefix + suffix)) suffix++;
        return prefix + suffix;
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
}

public static class CharacterRegistry
{
    private static readonly List<GameCharacter> registeredCharacters = new();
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

        foreach (var p in ProfessionRegistry.Professions)
            if (p.tier > 0) RegisterProfessionTemplate(p.id, HeroBalance.Build(p));
    }

    internal static string HeroLoadout(string professionId) => professionId switch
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

    private static void RegisterProfessionTemplate(string professionId, CharacterStatTemplate template)
    {
        if (string.IsNullOrWhiteSpace(professionId) || template == null) return;
        professionTemplates[professionId] = template;
    }

    private static CharacterStatTemplate Template(int health, int attackPower, int magicPower,
        int physicalDefense, int magicDefense, int shield, int speed, int attackEfficiency,
        int meleeCounterCount, int meleeCounterEfficiency, int rangedCounterCount,
        int rangedCounterEfficiency, int breakthroughEfficiency, int guardEfficiency,
        AttackMethod attackMethod, AttackType attackType, UnitPosition position, int attackRange)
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
            attackRange = attackRange
        };
        return template;
    }

    private static CharacterStatTemplate NomadTemplate()
    {
        return Template(90, 10, 0, 6, 4, 0, 5, 75,
            1, 25, 0, 0, 5, 10,
            AttackMethod.Melee, AttackType.Physical, UnitPosition.Back, 1);
    }

    public static bool TryPromoteHero(GameCharacter hero, string nextId, out string message, System.Random random = null)
    {
        message = "无法转入该职业。";
        if (hero == null || hero.HasProductionProfession) return false;
        var current = ProfessionRegistry.Find(hero.professionId);
        var next = ProfessionRegistry.Find(nextId);
        if (current == null || next == null || current.race != next.race || hero.race != next.race ||
            next.tier != current.tier + 1 || !current.promotionIds.Contains(nextId)) return false;
        if (current.tier > 0 && hero.level < HeroGrowth.MaxLevel)
        {
            message = $"当前职业达到 {HeroGrowth.MaxLevel} 级后才能转职。";
            return false;
        }
        var previousMastery = HeroSkills.Mastery(hero);
        var preview = new GameCharacter();
        ApplyProfessionEquipment(preview, nextId);
        foreach (var slot in hero.equipmentSlots)
        {
            var item = slot?.equippedItem;
            if (item == null) continue;
            var target = preview.equipmentSlots.Find(x => x.equippedItem == null && x.Accepts(item));
            if (target == null)
            {
                message = $"请先卸下与{next.name}不兼容的装备（{slot.CategoryLabel}）。";
                return false;
            }
            target.SetHeroItem(item);
        }
        int missing = hero.maxHealth - hero.health, morale = hero.morale;
        bool alive = hero.health > 0;
        hero.equipmentSlots = preview.equipmentSlots;
        hero.rank = next.tier;
        hero.level = 1;
        hero.experience = 0;
        hero.professionId = next.id;
        hero.profession = next.name;
        ApplyProfessionStats(hero, next.id, random);
        hero.health = alive ? Mathf.Clamp(hero.maxHealth - missing, 1, hero.maxHealth) : 0;
        hero.morale = Mathf.Min(morale, hero.maxMorale);
        message = $"{hero.displayName} 已转职为{next.name}，获得「{hero.skills[0].displayName}」" +
            (next.tier > 1 ? $"和「{hero.skills[hero.skills.Count - 1].displayName}」。" : "。");
        if (previousMastery != null && previousMastery != HeroSkills.Mastery(hero))
            message += $"「{previousMastery.art}」已转为通用装备大师。";
        return true;
    }

    // 仅迁移已登记职业的旧存档。保留生命比例、战损、士气、装备和原技能，不触发重新抽取。
    internal static void RefreshHeroStats(GameCharacter h)
    {
        if (h.heroBalanceVersion >= HeroBalance.Version || h.HasProductionProfession ||
            string.IsNullOrEmpty(h.professionId) || !professionTemplates.TryGetValue(h.professionId, out var template)) return;
        int hp = h.health, maxHp = Mathf.Max(1, h.maxHealth), morale = h.morale;
        ApplyBase(h, template);
        h.health = hp <= 0 ? 0 : Mathf.Clamp(Mathf.RoundToInt(hp * (float)h.maxHealth / maxHp), 1, h.maxHealth);
        h.morale = Mathf.Clamp(morale, 0, h.maxMorale);
    }

    private static void ApplyBase(GameCharacter character, CharacterStatTemplate template)
    {
        character.heroBalanceVersion = HeroBalance.Version;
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
        character.physicalDamageReduction = HeroBalance.Reduction;
        character.magicDamageReduction = HeroBalance.Reduction;
        character.meleeDamageReduction = 0;
        character.rangedDamageReduction = 0;
        if (character.rank > 0)
        {
            character.level = Mathf.Clamp(character.level, 1, HeroGrowth.MaxLevel);
            character.experience = Mathf.Clamp(character.experience, 0,
                Mathf.Max(0, HeroGrowth.Required(character.rank, character.level) - 1));
            HeroGrowth.ApplyGrowth(character, character.level - 1);
        }
    }

    public static bool ApplyProfessionStats(GameCharacter character, string professionId, System.Random random = null)
    {
        if (character == null || character.HasProductionProfession || string.IsNullOrWhiteSpace(professionId) ||
            !professionTemplates.TryGetValue(professionId, out var template)) return false;
        ApplyBase(character, template);
        if (HeroSkills.Signature(professionId) != null) HeroSkills.Assign(character, professionId, random);
        else character.skills.Clear();
        character.Normalize();
        return true;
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
        return CreateProfessionInstance(chosen.id, race, instanceId, random);
    }

    public static GameCharacter CreateProfessionInstance(string professionId, UnitRace race,
        string instanceId = null, System.Random random = null)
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
            level = 1,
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
        ApplyProfessionStats(character, chosen.id, random);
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
        if (!character.AssignProductionProfession(ProductionProfessionRegistry.Id)) return null;
        character.LearnProcessingSkills(1);
        return character;
    }

    private static GameCharacter CreateCraftsmanCharacter()
    {
        GameCharacter character = CreateCraftsman("character_004", UnitRace.Human);
        if (character == null) return null;

        AddProductionSkillsThroughTier(character, ProductionSkillTreeType.Forging, "crafting", 3, 3);
        AddProductionSkillsThroughTier(character, ProductionSkillTreeType.Forging, "forging", 2, 2);
        AddProductionSkillsThroughTier(character, ProductionSkillTreeType.Processing, "craftsmanship", 3, 3);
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
        "character_004", // 工匠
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
