using System;
using System.Collections.Generic;
using UnityEngine;

public enum SkillType
{
    Combat,
    Production
}

public enum BattleSkillTriggerTiming
{
    None,
    RoundStart,
    ActionStart,
    ActionEnd,
    RoundEnd
}

public enum BattleSkillEffect
{
    None,
    MaxHealthPercent,          // 生命值上限 +effectValue%
    SpeedBonus,                // 速度 +effectValue
    MoraleBonus,               // 士气 +effectValue
    AttackPercent,             // 物理攻击 +effectValue%
    AttackFromMagic,           // 获得魔攻 effectValue% 的物理攻击
    MagicDefenseFromDefense,   // 获得物防 effectValue% 的魔防
    ShieldPercent,             // 护盾 = 生命值 effectValue%
    PhysicalReduction,         // 物理减伤 +effectValue
    MagicReduction,            // 魔法减伤 +effectValue
    MeleeReduction,            // 近战减伤 +effectValue
    RangedReduction,           // 远程减伤 +effectValue
    MeleeCounterCount,         // 近战反击次数 +effectValue
    MeleeCounterEfficiency,    // 近战反击效率 +effectValue
    RangedCounterCount,        // 远程反击次数 +effectValue
    RangedCounterEfficiency,   // 远程反击效率 +effectValue
    MeleeAttackCount,          // 近战攻击次数 +effectValue
    RangedAttackCount,         // 远程攻击次数 +effectValue
    BreakthroughEfficiency,    // 突破效率 +effectValue
    GuardEfficiency,           // 守护效率 +effectValue
    MaxRecoveryRateBonus,           // 最大回复率 +effectValue
    MoraleDamageOnAttack,      // 攻击时额外削减目标士气 effectValue
    SkillDamage,               // 技能伤害（伤害系数 damageCoefficient）
    FieldMedicine,
    GroupRecovery,
    Healing,
    CriticalChance,
    CriticalDamage,
    MagicPercent,
    FormationStrike, FormationAim, FormationArc
}

public enum ProductionSkillTreeType
{
    Forging,
    Processing,
    Gathering,
    Construction
}

[Serializable]
public sealed class ProductionSkillTreeNode
{
    public string id;
    public string displayName;
    public ProductionSkillTreeType tree;
    public string branchId;
    public int tier;
    public string prerequisiteId;
    public bool IsSpeed => ArtisanGrowth.IsSpeedBranch(branchId);
    public bool IsBase => branchId is "forging" or "crafting" or "science" or "magic"
        or "craftsmanship" or "gem" or "runes" or "art";

    public string TierLabel => branchId == "equipment_specialization"
        ? "最高10级"
        : $"阶位 {tier}";

    public ProductionSkillTreeNode(string nodeId, string name, ProductionSkillTreeType treeType,
        string branch, int nodeTier, string prerequisite)
    {
        id = nodeId;
        displayName = name;
        tree = treeType;
        branchId = branch;
        tier = Mathf.Max(1, nodeTier);
        prerequisiteId = prerequisite;
    }
}

public sealed class EquipmentSpecializationDefinition
{
    public string category;
    public string skillId;
    public string displayName;

    public EquipmentSpecializationDefinition(string equipmentCategory, string id)
    {
        category = equipmentCategory;
        skillId = id;
        displayName = $"{equipmentCategory}专精";
    }
}

public static class EquipmentSpecializationRules
{
    public const int MaxLevel = 10;
    public const float ScorePerLevel = 0.25f;
    public const float MaxScore = 1.5f;
    private const string SkillPrefix = "production_forging_equipment_specialization_";

    private static readonly EquipmentSpecializationDefinition[] definitions =
    {
        new("匕首", $"{SkillPrefix}dagger"),
        new("剑", $"{SkillPrefix}sword"),
        new("战斧", $"{SkillPrefix}battle_axe"),
        new("战锤", $"{SkillPrefix}warhammer"),
        new("长矛", $"{SkillPrefix}spear"),
        new("弓", $"{SkillPrefix}bow"),
        new("弩", $"{SkillPrefix}crossbow"),
        new("火枪", $"{SkillPrefix}firearm"),
        new("大炮", $"{SkillPrefix}cannon"),
        new("法杖", $"{SkillPrefix}staff"),
        new("战兽爪牙", $"{SkillPrefix}beast_claw"),
        new("帽子", $"{SkillPrefix}hat"),
        new("头盔", $"{SkillPrefix}helmet"),
        new("法袍", $"{SkillPrefix}robe"),
        new("皮甲", $"{SkillPrefix}leather_armor"),
        new("铠甲", $"{SkillPrefix}plate_armor"),
        new("装甲", $"{SkillPrefix}powered_armor"),
        new("鞋子", $"{SkillPrefix}shoes"),
        new("战靴", $"{SkillPrefix}battle_boots"),
        new("手套", $"{SkillPrefix}gloves"),
        new("护手", $"{SkillPrefix}gauntlets"),
        new("战兽护甲", $"{SkillPrefix}beast_armor"),
        new("盾牌", $"{SkillPrefix}shield"),
        new("强化石", $"{SkillPrefix}enhancement_stone"),
        new("护身符", $"{SkillPrefix}amulet"),
        new("戒指", $"{SkillPrefix}ring"),
        new("技能卷轴", $"{SkillPrefix}skill_scroll"),
        new("药剂", $"{SkillPrefix}potion"),
        new("科学部件", $"{SkillPrefix}science_component")
    };

    private static readonly Dictionary<string, int> legacyIndexByCategory = new()
    {
        { "法袍", 1 }, { "皮甲", 1 }, { "铠甲", 1 }, { "装甲", 1 },
        { "战兽护甲", 1 }, { "盾牌", 1 },
        { "帽子", 2 }, { "头盔", 2 },
        { "鞋子", 3 }, { "战靴", 3 },
        { "手套", 4 }, { "护手", 4 },
        { "匕首", 5 }, { "剑", 5 }, { "战斧", 5 }, { "战锤", 5 },
        { "战兽爪牙", 5 }, { "长矛", 6 }, { "弓", 7 }, { "弩", 7 },
        { "火枪", 8 }, { "大炮", 9 }, { "强化石", 9 }, { "科学部件", 9 },
        { "法杖", 10 }, { "护身符", 11 }, { "戒指", 11 },
        { "药剂", 12 }, { "技能卷轴", 13 }
    };

    public static IReadOnlyList<EquipmentSpecializationDefinition> Definitions => definitions;

    public static bool IsSpecializationSkill(string skillId)
    {
        return !string.IsNullOrWhiteSpace(skillId) &&
            skillId.StartsWith(SkillPrefix, StringComparison.Ordinal);
    }

    public static int ClampLevel(int level)
    {
        return Mathf.Clamp(level, 1, MaxLevel);
    }

    public static string SkillIdForCategory(string category)
    {
        if (string.IsNullOrWhiteSpace(category)) return string.Empty;
        foreach (EquipmentSpecializationDefinition definition in definitions)
        {
            if (definition.category == category) return definition.skillId;
        }
        return string.Empty;
    }

    public static float CalculateScore(GameCharacter worker, EquipmentDefinition definition)
    {
        if (worker == null || definition == null) return 0f;
        string skillId = SkillIdForCategory(definition.category);
        if (string.IsNullOrEmpty(skillId)) return 0f;
        int level = worker.GetSkillLevel(skillId, SkillType.Production);
        if (legacyIndexByCategory.TryGetValue(definition.category, out int legacyIndex))
        {
            level = Mathf.Max(level, worker.GetSkillLevel(
                $"{SkillPrefix}{legacyIndex}", SkillType.Production));
        }
        return CalculateScore(level, definition.rank);
    }

    public static float CalculateScore(int level, int equipmentRank)
    {
        level = Mathf.Clamp(level, 0, MaxLevel);
        int rank = EquipmentQualityRules.ClampRank(equipmentRank);
        float score = 0f;
        for (int currentLevel = 1; currentLevel <= level; currentLevel++)
        {
            int maximumAffectedRank = currentLevel switch
            {
                1 => 2,
                2 => 4,
                3 => 5,
                4 => 6,
                _ => 7
            };
            if (rank <= maximumAffectedRank) score += ScorePerLevel;
        }
        return Mathf.Min(MaxScore, score);
    }
}

[Serializable]
public sealed class ProductionSkillTreeBranch
{
    public string id;
    public string displayName;
    public List<ProductionSkillTreeNode> nodes = new();

    public ProductionSkillTreeBranch(string branchId, string name)
    {
        id = branchId;
        displayName = name;
    }
}

[Serializable]
public sealed class ProductionSkillTreePage
{
    public ProductionSkillTreeType type;
    public string displayName;
    public List<ProductionSkillTreeBranch> branches = new();

    public ProductionSkillTreePage(ProductionSkillTreeType treeType, string name)
    {
        type = treeType;
        displayName = name;
    }
}

public static class ProductionSkillTreeRegistry
{
    private static readonly List<ProductionSkillTreePage> pages = new();
    private static readonly Dictionary<string, ProductionSkillTreeNode> nodes = new();

    static ProductionSkillTreeRegistry()
    {
        pages.Add(CreateForgingPage());
        pages.Add(CreateProcessingPage());
        pages.Add(CreateGatheringPage());
        pages.Add(CreateSingleBranchPage(
            ProductionSkillTreeType.Construction, "建造", "建造",
            new[] { "洞穴居所", "树屋村落", "砖石城市", "钢铁要塞", "宏伟都市", "恢宏圣地", "地上天国" },
            "production_construction"));
        foreach (var page in pages)
            foreach (var branch in page.branches)
                foreach (var node in branch.nodes)
                    nodes.Add(node.id, node);
    }

    public static IReadOnlyList<ProductionSkillTreePage> Pages => pages;

    public static ProductionSkillTreePage Find(ProductionSkillTreeType type)
    {
        foreach (ProductionSkillTreePage page in pages)
        {
            if (page.type == type) return page;
        }

        return null;
    }

    public static ProductionSkillTreeNode FindNode(string nodeId) =>
        nodeId != null && nodes.TryGetValue(nodeId, out var node) ? node : null;

    // 只折叠同一工艺链的前置阶位，提速的解锁条件不能隐藏对应工艺。
    public static void CollectLowerTiers(IReadOnlyList<GameSkill> learned, HashSet<string> lowerTiers)
    {
        lowerTiers.Clear();
        foreach (var skill in learned)
        {
            if (skill == null || skill.type != SkillType.Production || skill.level <= 0) continue;
            var node = FindNode(skill.id);
            while (node != null && node.tier > 1)
            {
                var previous = FindNode(node.prerequisiteId);
                if (previous == null || previous.tree != node.tree || previous.branchId != node.branchId ||
                    previous.tier >= node.tier || !lowerTiers.Add(previous.id)) break;
                node = previous;
            }
        }
    }

    private static ProductionSkillTreePage CreateForgingPage()
    {
        var page = new ProductionSkillTreePage(ProductionSkillTreeType.Forging, "锻造");
        void AddCraft(string branchId, string name, string[] tiers, string speedId, string[] speedNames)
        {
            var craft = CreateBranch(page.type, branchId, name, tiers, null);
            page.branches.Add(craft);
            var speed = new ProductionSkillTreeBranch(speedId, name);
            for (int i = 0; i < speedNames.Length; i++)
                speed.nodes.Add(new ProductionSkillTreeNode(ArtisanGrowth.SpeedId(speedId, i + 1),
                    speedNames[i], page.type, speedId, i + 1, craft.nodes[i].id));
            page.branches.Add(speed);
        }
        AddCraft("forging", "锻造",
            new[] { "简单锻造", "基础锻造", "熟练锻造", "精品锻造", "大师锻造", "传说锻造", "神明锻造" },
            ArtisanGrowth.Forging, new[] { "快锤", "连锻", "炉火正盛", "疾风落锤", "雷霆铸造" });
        AddCraft("crafting", "制作",
            new[] { "简单制作", "基础制作", "熟练制作", "精品制作", "大师制作", "传说制作", "神明制作" },
            ArtisanGrowth.Crafting, new[] { "巧手", "飞针", "穿梭引线", "流云织锦", "天衣无缝" });
        AddCraft("science", "科学",
            new[] { "简单科学", "基础科学", "进阶科学", "深奥科学", "前沿科学", "未来科学", "无尽科学" },
            ArtisanGrowth.Science, new[] { "校准", "联动", "精密传动", "飞轮增速", "永动机芯" });
        AddCraft("magic", "魔法",
            new[] { "简单魔法", "基础魔法", "进阶魔法", "资深魔法", "大师魔法", "奥义魔法", "起源魔法" },
            ArtisanGrowth.Magic, new[] { "凝神", "速咏", "魔力共鸣", "双重咏唱", "时光加速" });
        page.branches.Add(CreateEquipmentSpecializationBranch());
        return page;
    }

    private static ProductionSkillTreeBranch CreateEquipmentSpecializationBranch()
    {
        var branch = new ProductionSkillTreeBranch("equipment_specialization", "装备专精");
        foreach (EquipmentSpecializationDefinition definition in
                 EquipmentSpecializationRules.Definitions)
        {
            branch.nodes.Add(new ProductionSkillTreeNode(definition.skillId,
                definition.displayName, ProductionSkillTreeType.Forging,
                branch.id, 1, null));
        }
        return branch;
    }

    private static ProductionSkillTreePage CreateProcessingPage()
    {
        var page = new ProductionSkillTreePage(ProductionSkillTreeType.Processing, "加工");
        var processing = CreateBranch(page.type, "craftsmanship",
            "加工",
            new[] { "绿皮工艺", "野人工艺", "人类工艺", "精灵工艺", "矮人工艺", "半神工艺", "创世工艺" },
            "production_processing");
        page.branches.Add(processing);
        var extras = new ProductionSkillTreeBranch(ArtisanGrowth.Branch, "加工专长");
        void AddTalent(string id, string name) => extras.nodes.Add(
            new ProductionSkillTreeNode(id, name, page.type, extras.id, 1, processing.nodes[0].id));
        AddTalent(ArtisanGrowth.Precision, "精工");
        AddTalent(ArtisanGrowth.Reinforce, "千锤百炼");
        AddTalent(ArtisanGrowth.Socket, "精密开槽");
        AddTalent(ArtisanGrowth.Mana, "魔力灌注");
        AddTalent(ArtisanGrowth.RuneSlot, "符文刻槽");
        AddTalent(ArtisanGrowth.Decoration, "巧饰留白");
        page.branches.Add(extras);
        // 宝石技能链与 docs/characters.txt 保持一致：单条 1-7 阶分支。
        var gem = CreateBranch(page.type, "gem", "宝石",
            new[] { "宝石鉴定", "宝石镶嵌", "宝石加工", "精细宝石雕刻", "大师宝石创意", "宝石能量构造", "无限宝石" },
            "production_processing_gem_1");
        page.branches.Add(gem);
        var care = new ProductionSkillTreeBranch(ArtisanGrowth.GemCare, gem.displayName);
        string[] names = { "辨瑕", "稳固晶体", "护光", "精细抛光", "循纹", "修补纹理" };
        for (int i = 0; i < names.Length; i++)
            care.nodes.Add(new ProductionSkillTreeNode(ArtisanGrowth.GemSkillIds[i], names[i],
                page.type, care.id, i + 1, gem.nodes[i].id));
        page.branches.Add(care);
        page.branches.Add(CreateBranch(ProductionSkillTreeType.Processing, "runes", "附魔",
            new[] { "原始宗教符号", "信徒的符文", "祭祀的符文", "维京人的力量", "远古的启迪", "英灵的刻痕", "天启幻梦" },
            null));
        page.branches.Add(CreateBranch(ProductionSkillTreeType.Processing, "art", "装饰",
            new[] { "直白艺术", "野性艺术", "狂热艺术", "抽象艺术", "混沌艺术", "灵魂艺术", "终焉艺术" },
            null));
        return page;
    }

    private static ProductionSkillTreePage CreateGatheringPage()
    {
        var page = new ProductionSkillTreePage(ProductionSkillTreeType.Gathering, "采集");
        page.branches.Add(ArtisanGrowth.GatheringTalents());
        page.branches.Add(ArtisanGrowth.TreasureLine());
        return page;
    }

    private static ProductionSkillTreePage CreateSingleBranchPage(ProductionSkillTreeType type,
        string pageName, string branchName, string[] nodeNames, string firstSkillId)
    {
        var page = new ProductionSkillTreePage(type, pageName);
        page.branches.Add(CreateBranch(type, type.ToString().ToLowerInvariant(), branchName,
            nodeNames, firstSkillId));
        return page;
    }

    private static ProductionSkillTreeBranch CreateBranch(ProductionSkillTreeType type,
        string branchId, string branchName, string[] nodeNames, string firstSkillId,
        bool linkPrerequisites = true)
    {
        var branch = new ProductionSkillTreeBranch(branchId, branchName);
        string previousId = null;
        string treeId = type.ToString().ToLowerInvariant();
        for (int index = 0; index < nodeNames.Length; index++)
        {
            int tier = index + 1;
            string nodeId = tier == 1 && !string.IsNullOrWhiteSpace(firstSkillId)
                ? firstSkillId
                : $"production_{treeId}_{branchId}_{tier}";
            var node = new ProductionSkillTreeNode(nodeId, nodeNames[index], type, branchId,
                tier, linkPrerequisites ? previousId : null);
            branch.nodes.Add(node);
            previousId = nodeId;
        }

        return branch;
    }
}

[Serializable]
public sealed class GameSkill
{
    public string id;
    public string displayName;
    public SkillType type;
    public int level = 1;
    // 基础技能、专精和建造可能是旧档或测试场景赠送的，只记录实际投入的点数。
    [System.Runtime.Serialization.OptionalField] public int trainingPoints;
    public BattleSkillTriggerTiming battleTriggerTiming = BattleSkillTriggerTiming.None;
    public bool preventsMoraleLoss;
    public float damageCoefficient = 1f;
    public BattleSkillEffect effect = BattleSkillEffect.None;
    public int effectValue;
    public int effectDuration;   // 0 = 永久被动
    public bool preventsCounter;
    public bool preventsAttack;
    [System.Runtime.Serialization.OptionalField] public int armamentSlot; // 0 为总武装度，其余从 1 开始。
    [System.Runtime.Serialization.OptionalField] public int armamentThreshold;
    [System.Runtime.Serialization.OptionalField] public int armamentFullValue; // 100% 武装度时的效果
    [System.Runtime.Serialization.OptionalField] public int armamentExtraValue; // 100% 至 140% 的额外增量
    public string unlockDescription;   // 武装度前置说明，如"装备1武装度达到40%"

    public bool FormationActive => effect is BattleSkillEffect.FormationStrike or BattleSkillEffect.FormationAim or BattleSkillEffect.FormationArc;
    public int FormationChance => effect == BattleSkillEffect.FormationAim ? 40 : 35;
    public int FormationCooldown => effect == BattleSkillEffect.FormationAim ? 0 : 1;
    public string TypeLabel => type == SkillType.Combat ? "战斗技能" : "生产技能";
    public string DisplayLabel => $"{displayName}  Lv.{level}";

    /// <summary>同名技能分组名称（去掉末尾等级数字），例如"生存1"与"生存2"都属于"生存"。</summary>
    public string BaseName
    {
        get
        {
            if (string.IsNullOrEmpty(displayName)) return displayName;
            int end = displayName.Length;
            while (end > 0 && char.IsDigit(displayName[end - 1])) end--;
            return end == 0 ? displayName : displayName.Substring(0, end);
        }
    }

    public GameSkill(string skillId, string name, SkillType skillType, int skillLevel = 1,
        BattleSkillTriggerTiming triggerTiming = BattleSkillTriggerTiming.None)
    {
        id = skillId;
        displayName = name;
        type = skillType;
        level = Mathf.Max(1, skillLevel);
        battleTriggerTiming = triggerTiming;
    }

    public GameSkill Copy()
    {
        return new GameSkill(id, displayName, type, level, battleTriggerTiming)
        {
            trainingPoints = trainingPoints,
            preventsMoraleLoss = preventsMoraleLoss,
            damageCoefficient = damageCoefficient,
            effect = effect,
            effectValue = effectValue,
            effectDuration = effectDuration,
            preventsCounter = preventsCounter,
            preventsAttack = preventsAttack,
            armamentSlot = armamentSlot,
            armamentThreshold = armamentThreshold,
            armamentFullValue = armamentFullValue,
            armamentExtraValue = armamentExtraValue,
            unlockDescription = unlockDescription
        };
    }

    public override string ToString()
    {
        return DisplayLabel;
    }
}

public static class SkillRegistry
{
    private static readonly List<GameSkill> definitions = new();

    static SkillRegistry()
    {
        RegisterCombat("combat_basic_training", "基础训练");
        RegisterCombat("combat_guard", "守护");
        RegisterCombat("combat_melee_counter", "近战反击");
        RegisterCombat("combat_ranged_counter", "远程反击");
        Register(new GameSkill("production_construction", "建造", SkillType.Production));

        RegisterHumanCombatSkills();
        foreach (var skill in HeroSkills.All) Register(skill.Create(skill.tier));

        foreach (ProductionSkillTreePage page in ProductionSkillTreeRegistry.Pages)
        {
            foreach (ProductionSkillTreeBranch branch in page.branches)
            {
                foreach (ProductionSkillTreeNode node in branch.nodes)
                {
                    Register(new GameSkill(node.id, node.displayName, SkillType.Production));
                }
            }
        }
    }

    public static IReadOnlyList<GameSkill> Definitions => definitions;

    public static bool Register(GameSkill skill)
    {
        if (skill == null || string.IsNullOrWhiteSpace(skill.id))
        {
            return false;
        }

        foreach (GameSkill definition in definitions)
        {
            if (definition.id == skill.id)
            {
                return false;
            }
        }

        skill.level = EquipmentSpecializationRules.IsSpecializationSkill(skill.id)
            ? EquipmentSpecializationRules.ClampLevel(skill.level)
            : Mathf.Max(1, skill.level);
        definitions.Add(skill);
        return true;
    }

    public static GameSkill CreateInstance(string skillId, int level = 1)
    {
        var heroSkill = HeroSkills.Find(skillId);
        if (heroSkill != null) return heroSkill.Create(heroSkill.tier + Mathf.Clamp(level, 1, 3) - 1);
        foreach (GameSkill definition in definitions)
        {
            if (definition.id != skillId) continue;

            GameSkill instance = definition.Copy();
            instance.level = EquipmentSpecializationRules.IsSpecializationSkill(instance.id)
                ? EquipmentSpecializationRules.ClampLevel(level)
                : Mathf.Max(1, level);
            return instance;
        }

        return null;
    }

    private static void RegisterCombat(string skillId, string name,
        BattleSkillEffect effect = BattleSkillEffect.None, int value = 0,
        BattleSkillTriggerTiming timing = BattleSkillTriggerTiming.None,
        float damageCoefficient = 1f, int duration = 0,
        bool preventsCounter = false, bool preventsAttack = false)
    {
        Register(new GameSkill(skillId, name, SkillType.Combat)
        {
            battleTriggerTiming = timing,
            effect = effect,
            effectValue = value,
            effectDuration = duration,
            damageCoefficient = damageCoefficient,
            preventsCounter = preventsCounter,
            preventsAttack = preventsAttack
        });
    }

    private static void RegisterHumanCombatSkills()
    {
        // 生命力
        RegisterCombat("survival_1", "生存1", BattleSkillEffect.MaxHealthPercent, 5);
        RegisterCombat("survival_2", "生存2", BattleSkillEffect.MaxHealthPercent, 10);
        RegisterCombat("trample_1", "践踏1");
        RegisterCombat("trample_2", "践踏2");
        RegisterCombat("revive_1", "群体复活1", BattleSkillEffect.GroupRecovery, 20, BattleSkillTriggerTiming.RoundEnd);
        RegisterCombat("revive_2", "群体复活2", BattleSkillEffect.GroupRecovery, 30, BattleSkillTriggerTiming.RoundEnd);

        // 士气
        RegisterCombat("morale_boost_1", "士气高昂1", BattleSkillEffect.MoraleBonus, 4);
        RegisterCombat("morale_boost_2", "士气高昂2", BattleSkillEffect.MoraleBonus, 8);
        RegisterCombat("divine_light_1", "沐浴神光1", BattleSkillEffect.MoraleBonus, 6);
        RegisterCombat("divine_light_2", "沐浴神光2", BattleSkillEffect.MoraleBonus, 6);
        RegisterCombat("morale_strike_1", "士气打击1", BattleSkillEffect.MoraleDamageOnAttack, 3);
        RegisterCombat("morale_strike_2", "士气打击2", BattleSkillEffect.MoraleDamageOnAttack, 6);

        // 攻击力
        RegisterCombat("bravery_1", "英勇无畏1", BattleSkillEffect.AttackPercent, 10);
        RegisterCombat("bravery_2", "英勇无畏2", BattleSkillEffect.AttackPercent, 20);
        RegisterCombat("bravery_3", "英勇无畏3", BattleSkillEffect.AttackPercent, 30);
        RegisterCombat("magic_blade_1", "魔刃具现1", BattleSkillEffect.AttackFromMagic, 25);
        RegisterCombat("magic_blade_2", "魔刃具现2", BattleSkillEffect.AttackFromMagic, 50);
        RegisterCombat("sword_master_1", "剑术大师1");

        // 魔攻力
        RegisterCombat("thunder_hammer_1", "雷霆战锤1");
        RegisterCombat("arcane_blast_1", "奥术爆炸1", BattleSkillEffect.SkillDamage, 0,
            BattleSkillTriggerTiming.RoundStart, 1.0f);

        // 魔防
        RegisterCombat("steel_circuit_1", "钢铁魔术回路1", BattleSkillEffect.MagicDefenseFromDefense, 25);
        RegisterCombat("steel_circuit_2", "钢铁魔术回路2", BattleSkillEffect.MagicDefenseFromDefense, 50);
        RegisterCombat("magic_interference_1", "魔力干涉1");
        RegisterCombat("magic_interference_2", "魔力干涉2");

        // 护盾
        RegisterCombat("shield_1", "护盾1", BattleSkillEffect.ShieldPercent, 5);
        RegisterCombat("shield_2", "护盾2", BattleSkillEffect.ShieldPercent, 10);

        // 速度
        RegisterCombat("swift_1", "迅捷1", BattleSkillEffect.SpeedBonus, 1);
        RegisterCombat("swift_2", "迅捷2", BattleSkillEffect.SpeedBonus, 2);

        // 物理减伤
        RegisterCombat("physical_reduction_1", "物理减伤1", BattleSkillEffect.PhysicalReduction, 10);
        RegisterCombat("resistance_break_1", "物抗削弱1");
        RegisterCombat("resistance_break_2", "物抗削弱2");

        // 魔法减伤
        RegisterCombat("magic_reduction_1", "魔法减伤1", BattleSkillEffect.MagicReduction, 10);

        // 远程减伤
        RegisterCombat("ranged_reduction_1", "远程减伤1", BattleSkillEffect.RangedReduction, 10);

        // 攻击次数
        RegisterCombat("melee_attack_1", "近战攻击1", BattleSkillEffect.MeleeAttackCount, 1);
        RegisterCombat("ranged_attack_1", "远程攻击1", BattleSkillEffect.RangedAttackCount, 1);
        RegisterCombat("ice_breath_1", "寒冰龙息1");

        // 近战反击次数
        RegisterCombat("melee_counter_count_1", "近战反击1", BattleSkillEffect.MeleeCounterCount, 1);

        // 近战反击效率
        RegisterCombat("melee_counter_eff_1", "近战反击效率1", BattleSkillEffect.MeleeCounterEfficiency, 10);
        RegisterCombat("melee_counter_eff_2", "近战反击效率2", BattleSkillEffect.MeleeCounterEfficiency, 20);

        // 远程反击次数
        RegisterCombat("ranged_counter_1", "远程反击1", BattleSkillEffect.RangedCounterCount, 1);

        // 突破效率
        RegisterCombat("glory_1", "荣光1", BattleSkillEffect.BreakthroughEfficiency, 20);
        RegisterCombat("glory_2", "荣光2", BattleSkillEffect.BreakthroughEfficiency, 40);

        // 守护效率
        RegisterCombat("ally_guard_1", "友军援护1", BattleSkillEffect.GuardEfficiency, 20);
        RegisterCombat("ally_guard_2", "友军援护2", BattleSkillEffect.GuardEfficiency, 40);
        RegisterCombat("ally_guard_3", "友军援护3", BattleSkillEffect.GuardEfficiency, 60);

        // 最大回复率
        RegisterCombat("escape_1", "逃脱1", BattleSkillEffect.MaxRecoveryRateBonus, 10);
        RegisterCombat("escape_2", "逃脱2", BattleSkillEffect.MaxRecoveryRateBonus, 20);
        RegisterCombat("battlefield_aid_1", "战场急救1", BattleSkillEffect.FieldMedicine, 5);
        RegisterCombat("battlefield_aid_2", "战场急救2", BattleSkillEffect.FieldMedicine, 10);
        RegisterCombat("battlefield_aid_3", "战场急救3", BattleSkillEffect.FieldMedicine, 15);
        RegisterCombat("battlefield_aid_4", "战场急救4", BattleSkillEffect.FieldMedicine, 20);

        // 特殊
        RegisterCombat("ranged_first_strike", "远程先攻");
        RegisterCombat("charge_1", "冲锋1");
        RegisterCombat("charge_2", "冲锋2");
        RegisterCombat("hidden_1", "隐匿1");
        RegisterCombat("hidden_2", "隐匿2");
        RegisterCombat("execute_1", "斩首1");
        RegisterCombat("hit_and_run_1", "一击脱离1");
        RegisterCombat("wind_blade_1", "疾风剑豪1", BattleSkillEffect.None, 0,
            BattleSkillTriggerTiming.None, 1f, 0, preventsCounter: true);
        RegisterCombat("cannot_attack_1", "不可攻击1", BattleSkillEffect.None, 0,
            BattleSkillTriggerTiming.None, 1f, 0, preventsAttack: true);
        RegisterCombat("dive_1", "俯冲突袭1");
        RegisterCombat("dive_2", "俯冲突袭2");
        RegisterCombat("dragon_roar_1", "龙咆哮1");
        RegisterCombat("corrosive_breath_1", "腐蚀龙息1");
        RegisterCombat("scatter_1", "散射1");
    }

    public static string Format(IReadOnlyList<GameSkill> skills, SkillType type)
    {
        if (skills == null) return "无";

        var labels = new List<string>();
        foreach (GameSkill skill in skills)
        {
            if (skill != null && skill.type == type)
            {
                labels.Add(skill.DisplayLabel);
            }
        }

        return labels.Count == 0 ? "无" : string.Join("  /  ", labels);
    }
}
