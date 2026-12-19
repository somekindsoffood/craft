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
    public static int CraftExperience(int rank) => Mathf.Clamp(rank, 1, 7) * 10;
    public const string Branch = "artisan_talents", TreasureBranch = "artisan_treasure_line";
    public const int LevelsPerTier = 2;
    public static bool IsTalentBranch(string id) =>
        id is Branch or TreasureBranch or Forging or Crafting or Science or Magic;
    public const string Forging = "artisan_forging", Crafting = "artisan_crafting",
        Science = "artisan_science", Magic = "artisan_magic", Precision = "artisan_precision",
        OreWood = "artisan_ore_wood", Hides = "artisan_hides", BoneBlood = "artisan_bone_blood",
        MagicSoul = "artisan_magic_soul", Treasure = "artisan_treasure", Salvage = "artisan_salvage";

    public static int SkillCap(string id) => id switch
    {
        Forging or Crafting or Science or Magic or Treasure or Salvage => 10,
        Precision or OreWood or Hides or BoneBlood or MagicSoul => 5,
        _ => 0
    };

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

    // 保留原先的开工经验门槛 0、200、1000、2550、5000、10500、20000。
    public static int RecipeRank(int level) => level >= 40 ? 7 : level >= 29 ? 6 :
        level >= 19 ? 5 : level >= 13 ? 4 : level >= 7 ? 3 : level >= 3 ? 2 : 1;

    public static ProductionSkillTreeBranch Talents(ProductionSkillTreeType tree)
    {
        var branch = new ProductionSkillTreeBranch(Branch, tree == ProductionSkillTreeType.Processing ? "技能加点" : "采集专长");
        void Add(string id, string name) =>
            branch.nodes.Add(new ProductionSkillTreeNode(id, name, tree, Branch, 1, null));
        if (tree == ProductionSkillTreeType.Processing)
            Add(Precision, "精工");
        else
        {
            Add(OreWood, "矿木采集");
            Add(Hides, "皮毛采集");
            Add(BoneBlood, "骨血采集");
            Add(MagicSoul, "魔魂采集");
        }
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

    public static string Effect(string id, int level) => id switch
    {
        Forging => $"锻造类装备耗时 −{3 * level}%",
        Crafting => $"制作类装备耗时 −{3 * level}%",
        Science => $"科学类装备耗时 −{3 * level}%",
        Magic => $"魔法类装备耗时 −{3 * level}%",
        Precision => $"精密制造耗时额外 −{5 * level}%",
        OreWood => GatheringEffect("矿物、木材", level),
        Hides => GatheringEffect("皮革、毛皮", level),
        BoneBlood => GatheringEffect("骨骼、血液", level),
        MagicSoul => GatheringEffect("魔石、灵魂", level),
        Salvage => $"战利品数量 +{3 * level}%（不含宝箱和圣遗物）",
        Treasure => $"战后掉箱率 ×{1 + .03f * level:0.00}（仅已有掉落）",
        _ => null
    };

    public static int UnlockedCap(GameCharacter worker, string id)
    {
        if (worker?.HasProductionProfession != true) return 0;
        var requirements = ProductionSkillTreeRegistry.FindNode(id)?.speedPrerequisites;
        if (requirements == null) return SkillCap(id);
        int tiers = 0;
        while (tiers < requirements.Length &&
            worker.GetSkillLevel(requirements[tiers], SkillType.Production) > 0) tiers++;
        return tiers * LevelsPerTier;
    }

    private static int Skill(GameCharacter worker, string id) => worker?.CanWork == true
        ? Mathf.Clamp(worker.GetSkillLevel(id, SkillType.Production), 0, UnlockedCap(worker, id)) : 0;

    public static int Points(GameCharacter worker)
    {
        if (worker?.HasProductionProfession != true) return 0;
        int left = Level(worker.productionExperience) - 1;
        foreach (var skill in worker.skills)
            if (skill != null && SkillCap(skill.id) > 0)
                left -= skill.level;
        return Mathf.Max(0, left);
    }

    public static bool Train(GameCharacter worker, string id)
    {
        if (worker?.CanWork != true || !IsTalentBranch(ProductionSkillTreeRegistry.FindNode(id)?.branchId) ||
            Points(worker) == 0 || worker.GetSkillLevel(id, SkillType.Production) >= UnlockedCap(worker, id)) return false;
        var skill = worker.skills.Find(s => s.id == id);
        if (skill == null) return worker.AddSkill(SkillRegistry.CreateInstance(id));
        skill.level++;
        return true;
    }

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
        return (1f - .03f * Skill(worker, skill)) * (precise ? 1f - .05f * Skill(worker, Precision) : 1f);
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
        1f - .04f * Skill(worker, GatheringSkill(resource));
    public static int ExtraPercent(GameCharacter worker, GatheringResourceType resource) =>
        5 * Skill(worker, GatheringSkill(resource));

    private static int BestInTeam(PlayerTeam team, string id)
    {
        if (team == null || team.IsBase) return 0;
        int best = 0;
        foreach (var person in team.Characters.Members)
            best = Mathf.Max(best, Skill(person, id));
        return best;
    }

    public static int LootPercent(PlayerTeam team) => 3 * BestInTeam(team, Salvage);

    // 百分率保留小数，避免将 8% × 1.03 的结果取整。
    public static double ChestChance(int chance, PlayerTeam team) =>
        System.Math.Min(100d, chance * (100 + 3 * BestInTeam(team, Treasure)) / 100d);
}
