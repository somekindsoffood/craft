using UnityEngine;

// 累计经验决定等级。可用点数由等级和已学技能推导，读档、复制、跨级都不会重复发点。
public static class ArtisanGrowth
{
    public const int MaxLevel = 40;
    public static int ExperienceForLevel(int level)
    {
        level = Mathf.Clamp(level,1,MaxLevel);
        return 25*(level-1)*(level+2);
    }
    internal static int CraftExperience(int rank,GameCharacter smith,BlueprintTraits traits)
    {
        int bonus=smith?.trait.Bonus(TraitId.好学)??0;
        if(traits.armyMaster && (traits.Level(BlueprintTrait.制式)>=0 || traits.Level(BlueprintTrait.简易)>=0)) bonus+=15;
        return (CraftExperience(rank)*(100+bonus)+50)/100;
    }
    public static int CraftExperience(int rank) => Mathf.Clamp(rank, 1, 7) * 10;
    public const string Branch = "artisan_talents", TreasureBranch = "artisan_treasure_line";
    public const int PointsPerLevel = 2;
    public const string ForgeCapacity = "artisan_forge_capacity";
    public const string ProcessingCapacity = "artisan_processing_capacity", MagicCapacity = "artisan_magic_capacity";
    public const string BusinessBranch = "artisan_business", Steward = "artisan_steward", Negotiation = "artisan_negotiation";
    public const int CapacityPerRank = 50;
    public static bool IsCapacity(string id) => id is ForgeCapacity or ProcessingCapacity or MagicCapacity;
    public static int YieldPercent(int level) => level switch { 1 => 8, 2 => 16, >= 3 => 25, _ => 0 };
    public const string Ingenuity = "artisan_ingenuity";
    public const string Reinforce = "artisan_reinforce", Socket = "artisan_socket", Mana = "artisan_mana",
        Decoration = "artisan_decoration";
    public const string Polish = "artisan_polish", Cutting = "artisan_cutting", Finishing = "artisan_finishing",
        RuneRank = "artisan_rune_rank", Affinity = "artisan_affinity", Engraving = "artisan_engraving",
        Drafting = "artisan_drafting", Focus = "artisan_focus";
    internal const int PolishPerLevel = 4, CuttingPerLevel = 2, FinishingPerLevel = 20,
        RuneRankPerLevel = 3, AffinityPerLevel = 5, EngravingPerLevel = 15, FocusPerLevel = 5;

    public static bool IsProcessingTalent(ProductionSkillTreeNode node) =>
        node?.tree == ProductionSkillTreeType.Processing && node.branchId == Branch;

    public static ProductionSkillTreeNode Prerequisite(ProductionSkillTreeNode node, int target)
    {
        var first = ProductionSkillTreeRegistry.FindNode(node.prerequisiteId);
        if (!IsCapacity(node.id) && !IsProcessingTalent(node) && node.id != Ingenuity) return first;
        int tier = IsCapacity(node.id) ? Mathf.Clamp(target, 1, 5) : Mathf.Clamp(target, 1, 3) * 2 - 1;
        return ProductionSkillTreeRegistry.Find(first.tree).branches.Find(b => b.id == first.branchId).nodes[tier - 1];
    }

    // 旧档按保留的等级重新计算已用点数。多次读档不会重复发点。
    internal static void RestoreTalents(GameCharacter person)
    {
        if (person.skills == null) return;
        for (int i = person.skills.Count - 1; i >= 0; i--)
        {
            var skill = person.skills[i];
            if (skill == null || skill.type != SkillType.Production) continue;
            if (RetiredSpeed(skill.id) || skill.id is "artisan_rune_slot" or "artisan_quality_guard" or
                "artisan_quality_cushion" or "artisan_luster_guard" or "artisan_luster_cushion" or
                "artisan_pattern_guard" or "artisan_pattern_cushion")
                person.skills.RemoveAt(i);
            else if (ProductionSkillTreeRegistry.FindNode(skill.id) is { } node &&
                     (IsProcessingTalent(node) || node.tree == ProductionSkillTreeType.Gathering))
                skill.level = Mathf.Min(skill.level, SkillCap(skill.id));
        }
    }

    // 兼容两版已移除的加速技能 ID。旧节点不再占用技能点。
    public static bool RetiredSpeed(string id)
    {
        if (id == null) return false;
        int split=id.LastIndexOf('_');
        if (split==id.Length-2 && id[split+1]>='1' && id[split+1]<='5') id=id.Substring(0,split);
        return id is Forging or Crafting or Science or Magic;
    }
    public static bool IsTalentBranch(string id) => id is Branch or TreasureBranch or BusinessBranch or Ingenuity;
    public const string Forging = "artisan_forging", Crafting = "artisan_crafting",
        Science = "artisan_science", Magic = "artisan_magic", Precision = "artisan_precision",
        OreWood = "artisan_ore_wood", Hides = "artisan_hides", BoneBlood = "artisan_bone_blood",
        MagicSoul = "artisan_magic_soul", Treasure = "artisan_treasure", Salvage = "artisan_salvage";

    public static int SkillCap(string id)
    {
        var node = ProductionSkillTreeRegistry.FindNode(id);
        if (node == null) return 0;
        if (IsCapacity(id)) return 5;
        if (id == Ingenuity || IsProcessingTalent(node) || node.tree == ProductionSkillTreeType.Gathering) return 3;
        if (node.IsBase) return 1;
        return node.branchId switch
        {
            "equipment_specialization" => EquipmentSpecializationRules.MaxLevel,
            _ => 0
        };
    }

    public static int Level(int xp)
    {
        int level = 1;
        while (level < MaxLevel && xp >= ExperienceForLevel(level+1)) level++;
        return level;
    }

    public static string Progress(GameCharacter worker)
    {
        int xp = worker.productionExperience, level = Level(xp);
        return level == MaxLevel ? "已满级" : $"经验 {xp - ExperienceForLevel(level)} / {ExperienceForLevel(level+1) - ExperienceForLevel(level)}";
    }

    private static readonly int[] unlockAt = {1,5,10,15,21,27,33};
    public static int RecipeRank(int level)
    {
        int rank=1;
        while(rank<unlockAt.Length && level>=unlockAt[rank]) rank++;
        return rank;
    }
    public static int TierLevel(int tier) => unlockAt[Mathf.Clamp(tier,1,7)-1];

    public static int RequiredLevel(ProductionSkillTreeNode node, int target)
    {
        if (node.IsBase) return TierLevel(node.tier);
        if (node.branchId == TreasureBranch) return target;
        if (node.branchId == "equipment_specialization" || node.tree == ProductionSkillTreeType.Gathering) return target * 2;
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

    public static ProductionSkillTreeBranch BusinessLine()
    {
        var line = new ProductionSkillTreeBranch(BusinessBranch, "经营");
        line.nodes.Add(new ProductionSkillTreeNode(Steward, "领地经营", ProductionSkillTreeType.Gathering, BusinessBranch, 1, null));
        line.nodes.Add(new ProductionSkillTreeNode(Negotiation, "商谈技巧", ProductionSkillTreeType.Gathering, BusinessBranch, 1, null));
        return line;
    }

    private static string GatheringEffect(string types, int level) =>
        $"{types} · 采集数量 +{YieldPercent(level)}%";

    public static string Effect(string id, int level)
    {
        var node = ProductionSkillTreeRegistry.FindNode(id);
        if (node == null) return null;
        if (id is Reinforce or Socket or Mana or Decoration)
            return $"打造时有机会额外获得{CraftBonusRules.Label(id)}，最多 +{CraftBonusRules.Maximum(id,level)}";
        if (node.branchId == "equipment_specialization") return "提高该类各阶装备的制造品质";
        return id switch
        {
            Ingenuity when level==0 => $"二阶风格基础概率 {DecorationOdds.NoviceRankTwo}%，失败率 {DecorationOdds.Failure(0)}%",
            Ingenuity => $"可获得 1–{DecorationOdds.MaxStyleRank(level)} 阶风格，失败率 {DecorationOdds.Failure(level)}%" + (level == 3 ? "，每种 1/9" : ""),
            ForgeCapacity => $"每回合锻造产能 +{CapacityPerRank * level} 点",
            ProcessingCapacity => $"每回合加工产能 +{CapacityPerRank * level} 点",
            MagicCapacity => $"每回合魔法产能 +{CapacityPerRank * level} 点",
            Steward => $"领地生产建筑的主产物和副产物数量 +{YieldPercent(level)}%",
            Negotiation => $"讲价成功率与成交互动充能均相对提高 {YieldPercent(level)}%",
            Precision => $"精密制造及所有加工产能消耗 −{5 * CraftBonusRules.EffectRank(level)}%",
            Polish => $"精锻提升品质的成功率 +{PolishPerLevel * level} 个百分点，仍受品质上限限制",
            Cutting => $"原石每项完美切割率 +{CuttingPerLevel * level} 个百分点，整颗损毁率不变",
            Finishing => $"打磨、抛光、雕刻的额外提升触发率 {GemCraftingSystem.FinishChance + FinishingPerLevel * level}%",
            RuneRank => $"每格抽到三、四阶符文的总概率 +{RuneRankPerLevel * level} 个百分点，受可用魔力限制",
            Affinity => $"每格抽到残片对应倾向的概率 +{AffinityPerLevel * level} 个百分点",
            Engraving => $"刻印时有 {EngravingPerLevel * level}% 概率额外增加 1 点魔力上限",
            Drafting => $"单风格 +{level} 个百分点，多风格共 +{DecorationDesign.DraftingTotal(level,2):0.##} 个百分点，平均分配",
            Focus => $"制作单风格设计图的概率 +{FocusPerLevel * level} 个百分点",
            OreWood => GatheringEffect("矿物、木材", level),
            Hides => GatheringEffect("皮革、毛皮", level),
            BoneBlood => GatheringEffect("骨骼、血液", level),
            MagicSoul => GatheringEffect("魔石、灵魂", level),
            Salvage => $"战利品数量 +{10 * level}%（不含宝箱和圣遗物）",
            Treasure => $"战后掉箱率 ×{1 + .10f * level:0.00}（仅已有掉落）",
            _ => null
        };
    }

    public static int UnlockedCap(GameCharacter worker, string id)
    {
        if (worker?.HasProductionProfession != true) return 0;
        var node = ProductionSkillTreeRegistry.FindNode(id);
        int cap = SkillCap(id);
        if (cap == 0) return 0;
        if (IsProcessingTalent(node) || id == Ingenuity || IsCapacity(id))
        {
            int unlocked = 0;
            while (unlocked < cap && worker.level >= RequiredLevel(node, unlocked + 1) &&
                worker.GetSkillLevel(Prerequisite(node, unlocked + 1).id, SkillType.Production) > 0) unlocked++;
            return unlocked;
        }
        if (node.prerequisiteId != null && worker.GetSkillLevel(node.prerequisiteId, SkillType.Production) == 0)
            return 0;
        if (node.branchId == "equipment_specialization") cap = Mathf.Min(cap, HighestBaseTier(worker) * 2);
        while (cap > 0 && worker.level < RequiredLevel(node, cap)) cap--;
        return cap;
    }

    internal static int Skill(GameCharacter worker, string id) => worker?.CanWork == true
        ? Mathf.Clamp(worker.GetSkillLevel(id, SkillType.Production), 0, SkillCap(id)) : 0;

    public static int Points(GameCharacter worker)
    {
        if (worker?.HasProductionProfession != true) return 0;
        int left = 1 + (Level(worker.productionExperience) - 1) * PointsPerLevel + worker.scrollSkillPoints + worker.trait.Bonus(TraitId.老练);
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

    public static int CapacityBonus(GameCharacter worker, BlacksmithFunction station) => station switch
    {
        BlacksmithFunction.Forging => CapacityPerRank * Skill(worker, ForgeCapacity),
        BlacksmithFunction.Processing => CapacityPerRank * Skill(worker, ProcessingCapacity),
        BlacksmithFunction.Enchanting => CapacityPerRank * Skill(worker, MagicCapacity),
        _ => 0
    };

    internal static int IndustryBonus(GameCharacter worker) => YieldPercent(Skill(worker, Steward));
    internal static int NegotiationBonus(GameCharacter worker) => YieldPercent(Skill(worker, Negotiation));

    public static float ProcessingFactor(GameCharacter worker) =>
        1f - .05f * CraftBonusRules.EffectRank(Skill(worker, Precision));

    private static string GatheringSkill(GatheringResourceType resource) => resource switch
    {
        GatheringResourceType.Mineral or GatheringResourceType.Wood => OreWood,
        GatheringResourceType.Leather or GatheringResourceType.Fur => Hides,
        GatheringResourceType.Bone or GatheringResourceType.Blood => BoneBlood,
        GatheringResourceType.MagicStone or GatheringResourceType.Soul => MagicSoul,
        _ => null
    };

    public static float GatherFactor(GameCharacter worker, GatheringResourceType resource) =>
        1f - TraitPool.WorkBonus(worker, TraitId.吃苦耐劳) / 100f;
    public static int ExtraPercent(GameCharacter worker, GatheringResourceType resource) =>
        YieldPercent(Skill(worker, GatheringSkill(resource))) + TraitPool.WorkBonus(worker, GatheringSkill(resource) switch
        {
            OreWood => TraitId.山林之子, Hides => TraitId.老猎手, BoneBlood => TraitId.屠夫,
            MagicSoul => TraitId.灵媒, _ => TraitId.None
        });

    private static int TeamBonus(PlayerTeam team, TraitId id)
    {
        if (team == null) return 0;
        if (team.IsBase) return TraitPool.WorkBonus(team.WorkshopArtisan?.Invoke(), id);
        foreach (var worker in team.Characters.Members)
            if (worker.CanWork && worker.trait.id == id) return worker.trait.Points;
        return 0;
    }

    private static int BestInTeam(PlayerTeam team, string id)
    {
        if (team == null) return 0;
        if (team.IsBase) return Skill(team.WorkshopArtisan?.Invoke(), id);
        int best = 0;
        foreach (var person in team.Characters.Members)
            best = Mathf.Max(best, Skill(person, id));
        return best;
    }

    public static int LootPercent(PlayerTeam team) => 10 * BestInTeam(team, Salvage) + TeamBonus(team, TraitId.拾荒者);

    // 百分率保留小数，避免将 8% × 1.10 的结果取整。
    public static double ChestChance(int chance, PlayerTeam team) =>
        System.Math.Min(100d, chance * (100 + 10 * BestInTeam(team, Treasure) + TeamBonus(team, TraitId.寻宝者)) / 100d);
}
