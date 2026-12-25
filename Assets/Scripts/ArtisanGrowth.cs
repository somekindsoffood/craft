using UnityEngine;

// 累计经验决定等级。可用点数由等级和已学技能推导，读档、复制、跨级都不会重复发点。
public static class ArtisanGrowth
{
    private static readonly int[] thresholds =
    {
        0, 90, 200, 350, 540, 760, 1000, 1250, 1500, 1750,
        2010, 2280, 2550, 2890, 3260, 3650, 4070, 4520, 5000, 5490,
        5990, 6500, 7020, 7550, 8100, 8670, 9260, 9870, 10500, 11160,
        11860, 12600, 13380, 14200, 15060, 15960, 16900, 17890, 18920, 20000
    };
    public static int MaxLevel => thresholds.Length;
    public static int ExperienceForLevel(int level) => thresholds[Mathf.Clamp(level, 1, MaxLevel) - 1];
    public static int CraftExperience(int rank) => Mathf.Clamp(rank, 1, 7) * 10;
    public const string Branch = "artisan_talents", TreasureBranch = "artisan_treasure_line";
    public const int LevelsPerTier = 2;
    public const string GemCare = "artisan_gem_care";
    public const string Reinforce = "artisan_reinforce", Socket = "artisan_socket", Mana = "artisan_mana",
        RuneSlot = "artisan_rune_slot", Decoration = "artisan_decoration";
    public static bool IsProcessingTalent(ProductionSkillTreeNode node) =>
        node?.tree == ProductionSkillTreeType.Processing && node.branchId == Branch;

    public static ProductionSkillTreeNode Prerequisite(ProductionSkillTreeNode node, int target)
    {
        if (IsProcessingTalent(node))
            return ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing)
                .branches.Find(b => b.id == "craftsmanship").nodes[Mathf.Clamp(target, 1, 5) - 1];
        return ProductionSkillTreeRegistry.FindNode(node.prerequisiteId);
    }
    public static readonly string[] GemSkillIds =
    {
        "artisan_quality_guard", "artisan_quality_cushion", "artisan_luster_guard",
        "artisan_luster_cushion", "artisan_pattern_guard", "artisan_pattern_cushion"
    };
    public static bool IsSpeedBranch(string id) => id is Forging or Crafting or Science or Magic;
    public static string SpeedId(string branch, int tier) => $"{branch}_{tier}";
    public static bool IsTalentBranch(string id) => id is Branch or TreasureBranch or GemCare || IsSpeedBranch(id);
    public const string Forging = "artisan_forging", Crafting = "artisan_crafting",
        Science = "artisan_science", Magic = "artisan_magic", Precision = "artisan_precision",
        OreWood = "artisan_ore_wood", Hides = "artisan_hides", BoneBlood = "artisan_bone_blood",
        MagicSoul = "artisan_magic_soul", Treasure = "artisan_treasure", Salvage = "artisan_salvage";

    public static int SkillCap(string id)
    {
        var node = ProductionSkillTreeRegistry.FindNode(id);
        if (node == null) return 0;
        if (node.IsSpeed || node.branchId == GemCare) return LevelsPerTier;
        if (node.IsBase || node.tree == ProductionSkillTreeType.Construction) return 1;
        return node.branchId switch
        {
            "equipment_specialization" => EquipmentSpecializationRules.MaxLevel,
            TreasureBranch => 10,
            Branch => 5,
            _ => 0
        };
    }

    public static int Level(int xp)
    {
        int level = 1;
        while (level < MaxLevel && xp >= thresholds[level]) level++;
        return level;
    }

    public static string Progress(GameCharacter worker)
    {
        int xp = worker.productionExperience, level = Level(xp);
        return level == MaxLevel ? "已满级" : $"经验 {xp - thresholds[level - 1]} / {thresholds[level] - thresholds[level - 1]}";
    }

    public static int RecipeRank(int level) => Mathf.Clamp(1 + (level - 1) / 4, 1, 7);
    public static int TierLevel(int tier) => 1 + 4 * (tier - 1);

    public static int RequiredLevel(ProductionSkillTreeNode node, int target)
    {
        if (node.IsBase || node.tree == ProductionSkillTreeType.Construction) return TierLevel(node.tier);
        if (node.branchId is "equipment_specialization" or TreasureBranch) return target * 2;
        if (node.tree == ProductionSkillTreeType.Gathering) return target * 4;
        var parent = Prerequisite(node, target);
        return parent == null ? 1 : TierLevel(parent.tier);
    }

    public static int HighestBaseTier(GameCharacter worker)
    {
        int highest = 0;
        foreach (var skill in worker.skills)
        {
            if (skill == null || skill.type != SkillType.Production || skill.level <= 0) continue;
            var node = ProductionSkillTreeRegistry.FindNode(skill.id);
            if (node?.IsBase == true) highest = Mathf.Max(highest, node.tier);
        }
        return highest;
    }

    public static ProductionSkillTreeBranch GatheringTalents()
    {
        var branch = new ProductionSkillTreeBranch(Branch, "采集专长");
        void Add(string id, string name) =>
            branch.nodes.Add(new ProductionSkillTreeNode(id, name, ProductionSkillTreeType.Gathering, Branch, 1, null));
        Add(OreWood, "矿木采集");
        Add(Hides, "皮毛采集");
        Add(BoneBlood, "骨血采集");
        Add(MagicSoul, "魔魂采集");
        return branch;
    }

    public static ProductionSkillTreeBranch TreasureLine()
    {
        var line = new ProductionSkillTreeBranch(TreasureBranch, "寻宝");
        line.nodes.Add(new ProductionSkillTreeNode(Treasure, "寻宝", ProductionSkillTreeType.Gathering, TreasureBranch, 1, null));
        line.nodes.Add(new ProductionSkillTreeNode(Salvage, "战利品搜集", ProductionSkillTreeType.Gathering, TreasureBranch, 1, null));
        return line;
    }

    private static string GatheringEffect(string types, int level) =>
        $"{types} · 耗时 −{4 * level}%  产量 +{5 * level}%";

    public static string Effect(string id, int level)
    {
        var node = ProductionSkillTreeRegistry.FindNode(id);
        if (node == null) return null;
        if (node.branchId == GemCare)
        {
            string attribute = GemCutRisk.AttributeName((node.tier - 1) / 2);
            return node.tier % 2 == 1 ? $"{attribute}损耗概率降低 {level} 个百分点" : $"{attribute}损耗减少 {level} 点";
        }
        if (IsProcessingTalent(node) && id != Precision)
            return $"打造时有 {100 - CraftBonusRules.Chance(id, level, 0)}% 概率额外获得{CraftBonusRules.Label(id)}，最多 +{CraftBonusRules.Maximum(id, level)}";
        if (node.branchId == "equipment_specialization") return "提高对应装备的打造品质";
        if (node.tree == ProductionSkillTreeType.Construction)
            return $"协建工期减少 {node.tier * CityProject.SkillReduction}%";
        return (node.IsSpeed ? node.branchId : id) switch
        {
            Forging => $"锻造类装备产能消耗 −{3 * level}%",
            Crafting => $"制作类装备产能消耗 −{3 * level}%",
            Science => $"科学类装备产能消耗 −{3 * level}%",
            Magic => $"魔法类装备产能消耗 −{3 * level}%",
            Precision => $"精密制造及所有加工产能消耗 −{5 * level}%",
            OreWood => GatheringEffect("矿物、木材", level),
            Hides => GatheringEffect("皮革、毛皮", level),
            BoneBlood => GatheringEffect("骨骼、血液", level),
            MagicSoul => GatheringEffect("魔石、灵魂", level),
            Salvage => $"战利品数量 +{3 * level}%（不含宝箱和圣遗物）",
            Treasure => $"战后掉箱率 ×{1 + .03f * level:0.00}（仅已有掉落）",
            _ => null
        };
    }

    public static int UnlockedCap(GameCharacter worker, string id)
    {
        if (worker?.HasProductionProfession != true) return 0;
        var node = ProductionSkillTreeRegistry.FindNode(id);
        int cap = SkillCap(id);
        if (cap == 0) return 0;
        if (IsProcessingTalent(node))
        {
            int unlocked = 0;
            while (unlocked < cap && worker.level >= TierLevel(unlocked + 1) &&
                worker.GetSkillLevel(Prerequisite(node, unlocked + 1).id, SkillType.Production) > 0) unlocked++;
            return unlocked;
        }
        if (node.prerequisiteId != null && worker.GetSkillLevel(node.prerequisiteId, SkillType.Production) == 0)
            return 0;
        if (node.IsSpeed && node.tier > 1 &&
            worker.GetSkillLevel(SpeedId(node.branchId, node.tier - 1), SkillType.Production) < LevelsPerTier) return 0;
        if (node.branchId == "equipment_specialization") cap = Mathf.Min(cap, HighestBaseTier(worker) * 2);
        while (cap > 0 && worker.level < RequiredLevel(node, cap)) cap--;
        return cap;
    }

    private static int Skill(GameCharacter worker, string id) => worker?.CanWork == true
        ? Mathf.Clamp(worker.GetSkillLevel(id, SkillType.Production), 0, SkillCap(id)) : 0;

    public static int Points(GameCharacter worker)
    {
        if (worker?.HasProductionProfession != true) return 0;
        int left = Level(worker.productionExperience) + worker.scrollSkillPoints + worker.trait.Bonus(TraitId.老练);
        foreach (var skill in worker.skills)
        {
            if (skill == null || skill.type != SkillType.Production) continue;
            var node = ProductionSkillTreeRegistry.FindNode(skill.id);
            if (node == null) continue;
            left -= IsTalentBranch(node.branchId) ? skill.level : skill.trainingPoints;
        }
        return Mathf.Max(0, left);
    }

    public static bool Train(GameCharacter worker, string id)
    {
        if (worker?.CanWork != true || Points(worker) == 0 ||
            worker.GetSkillLevel(id, SkillType.Production) >= UnlockedCap(worker, id)) return false;
        var node = ProductionSkillTreeRegistry.FindNode(id);
        var skill = worker.skills.Find(s => s.id == id);
        if (skill == null)
        {
            // 加工配方以节点的阶位作为技能等级，学习这个节点依然只花一点。
            int level = node.IsBase && node.tree == ProductionSkillTreeType.Processing ? node.tier : 1;
            var learned = SkillRegistry.CreateInstance(id, level);
            if (!IsTalentBranch(node.branchId)) learned.trainingPoints = 1;
            return worker.AddSkill(learned);
        }
        skill.level++;
        if (!IsTalentBranch(node.branchId)) skill.trainingPoints++;
        return true;
    }

    // 旧档每种工艺只有一项 10 级提速。按原来的次序分配给各个 2 级节点。
    public static void SplitLegacySpeed(GameCharacter worker, GameSkill legacy)
    {
        int remaining = legacy.level;
        for (int i = 1; i <= 5 && remaining > 0; i++)
        {
            string id = SpeedId(legacy.id, i);
            var node = ProductionSkillTreeRegistry.FindNode(id);
            if (worker.GetSkillLevel(node.prerequisiteId, SkillType.Production) == 0) break;
            int level = Mathf.Min(remaining, LevelsPerTier);
            var existing = worker.skills.Find(s => s?.id == id);
            if (existing == null) worker.skills.Add(SkillRegistry.CreateInstance(id, level));
            else existing.level = Mathf.Max(existing.level, level);
            remaining -= level;
        }
    }

    public static int TotalSpeed(GameCharacter worker, string branch)
    {
        int total = 0;
        if (!IsSpeedBranch(branch)) return 0;
        var line = ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Forging).branches.Find(b => b.id == branch);
        foreach (var node in line.nodes) total += Skill(worker, node.id);
        return total;
    }

    public static float ProcessingFactor(GameCharacter worker) => 1f - .05f * Skill(worker, Precision);

    // 图纸第一项制造前置决定工位，辅助前置不重复提供提速。
    public static float CraftFactor(GameCharacter worker, BlacksmithFunction station, bool precise)
    {
        string skill = station switch
        {
            BlacksmithFunction.Forging => Forging,
            BlacksmithFunction.Crafting => Crafting,
            BlacksmithFunction.Socketing => Science,
            BlacksmithFunction.Enchanting => Magic,
            _ => null
        };
        if (skill == null) return 1f;
        return (1f - .03f * TotalSpeed(worker, skill)) * (precise ? ProcessingFactor(worker) : 1f);
    }

    private static string GatheringSkill(GatheringResourceType resource) => resource switch
    {
        GatheringResourceType.Mineral or GatheringResourceType.Wood => OreWood,
        GatheringResourceType.Leather or GatheringResourceType.Fur => Hides,
        GatheringResourceType.Bone or GatheringResourceType.Blood => BoneBlood,
        GatheringResourceType.MagicStone or GatheringResourceType.Soul => MagicSoul,
        _ => null
    };

    public static float GatherFactor(GameCharacter worker, GatheringResourceType resource) =>
        (1f - .04f * Skill(worker, GatheringSkill(resource))) * (1f - TraitPool.WorkBonus(worker, TraitId.吃苦耐劳) / 100f);
    public static int ExtraPercent(GameCharacter worker, GatheringResourceType resource) =>
        5 * Skill(worker, GatheringSkill(resource)) + TraitPool.WorkBonus(worker, GatheringSkill(resource) switch
        {
            OreWood => TraitId.山林之子, Hides => TraitId.老猎手, BoneBlood => TraitId.屠夫,
            MagicSoul => TraitId.灵媒, _ => TraitId.None
        });

    private static int TeamBonus(PlayerTeam team, TraitId id)
    {
        if (team == null || team.IsBase) return 0;
        foreach (var worker in team.Characters.Members)
            if (worker.CanWork && worker.trait.id == id) return worker.trait.Points;
        return 0;
    }

    private static int BestInTeam(PlayerTeam team, string id)
    {
        if (team == null || team.IsBase) return 0;
        int best = 0;
        foreach (var person in team.Characters.Members)
            best = Mathf.Max(best, Skill(person, id));
        return best;
    }

    public static int LootPercent(PlayerTeam team) => 3 * BestInTeam(team, Salvage) + TeamBonus(team, TraitId.拾荒者);

    // 百分率保留小数，避免将 8% × 1.03 的结果取整。
    public static double ChestChance(int chance, PlayerTeam team) =>
        System.Math.Min(100d, chance * (100 + 3 * BestInTeam(team, Treasure) + TeamBonus(team, TraitId.寻宝者)) / 100d);
}
