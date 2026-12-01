using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>酒馆招募类型：英雄侧重战斗，工匠制造类技能较强。</summary>
public enum RecruitKind
{
    Hero,
    Craftsman
}

/// <summary>酒馆中的一个可招募候选人。</summary>
[Serializable]
public sealed class TavernRecruit
{
    public RecruitKind kind;
    public GameCharacter character;
    public int cost;

    public string TypeLabel => kind == RecruitKind.Hero ? "英雄" : "工匠";

    /// <summary>主要技能摘要：英雄显示战斗技能，工匠显示制造技能（含等级）。</summary>
    public string SkillSummary
    {
        get
        {
            if (character == null) return "无";
            return kind == RecruitKind.Craftsman
                ? character.ProductionSkillText
                : character.CombatSkillText;
        }
    }
}

/// <summary>
/// 酒馆招募系统：为某座城市生成并管理可招募的英雄与工匠。
/// 英雄使用城市种族 1-3 阶战斗职业；工匠以基础战斗模板为底，附加较强的制造类技能。
/// </summary>
public sealed class TavernRecruitmentSystem
{
    private static int idCounter;

    private readonly List<TavernRecruit> recruits = new();
    private readonly HashSet<string> usedIds = new();
    private readonly System.Random rng = new();

    public SettlementRace CityRace { get; private set; }

    public IReadOnlyList<TavernRecruit> Recruits => recruits;

    public TavernRecruitmentSystem(SettlementRace race)
    {
        CityRace = race;
        Refresh();
    }

    /// <summary>重新生成一批候选人（2-3 名英雄 + 2-3 名工匠）。</summary>
    public void Refresh()
    {
        recruits.Clear();
        int heroCount = 2 + rng.Next(2);
        int craftsmanCount = 2 + rng.Next(2);
        for (int index = 0; index < heroCount; index++) AddHero();
        for (int index = 0; index < craftsmanCount; index++) AddCraftsman();
    }

    /// <summary>招募成功后从酒馆移除候选人（金币扣除由调用方处理）。</summary>
    public bool Recruit(TavernRecruit recruit)
    {
        if (recruit == null || !recruits.Contains(recruit)) return false;
        recruits.Remove(recruit);
        return true;
    }

    private void AddHero()
    {
        ProfessionDefinition profession = PickHeroProfession();
        if (profession == null) return;
        int level = 1 + rng.Next(5);
        GameCharacter character = CreateBaseCharacter(profession.id, profession.name, profession.tier, level);
        if (character == null) return;
        int cost = 200 + profession.tier * 300 + (level - 1) * 120;
        recruits.Add(new TavernRecruit { kind = RecruitKind.Hero, character = character, cost = cost });
    }

    private void AddCraftsman()
    {
        UnitRace race = ToUnitRace(CityRace);
        string baseId = ProfessionRegistry.NomadId(race);
        if (string.IsNullOrWhiteSpace(baseId)) return;
        GameCharacter character = CreateBaseCharacter(baseId, "游民", 0, 1 + rng.Next(3));
        if (character == null) return;
        character.AssignProductionProfession("production_apprentice");

        int cost = 300;
        var branches = new List<ProductionSkillTreeBranch>();
        foreach (ProductionSkillTreePage page in ProductionSkillTreeRegistry.Pages)
        {
            foreach (ProductionSkillTreeBranch branch in page.branches)
            {
                branches.Add(branch);
            }
        }

        int added = 0;
        while (added < 3 && branches.Count > 0)
        {
            int branchIndex = rng.Next(branches.Count);
            ProductionSkillTreeBranch branch = branches[branchIndex];
            branches.RemoveAt(branchIndex);
            if (branch == null || branch.nodes.Count == 0) continue;

            int maxStart = branch.id == "equipment_specialization"
                ? 0
                : Mathf.Max(0, branch.nodes.Count - 3);
            int nodeIndex = maxStart + rng.Next(branch.nodes.Count - maxStart);
            ProductionSkillTreeNode node = branch.nodes[Mathf.Min(nodeIndex, branch.nodes.Count - 1)];
            int targetLevel = 1 + rng.Next(2);
            if (!AddProductionSkillWithPrerequisites(character, branch, node, targetLevel)) continue;
            cost += (node.tier + targetLevel) * 50;
            added++;
        }

        recruits.Add(new TavernRecruit { kind = RecruitKind.Craftsman, character = character, cost = cost });
    }

    private static bool AddProductionSkillWithPrerequisites(GameCharacter character,
        ProductionSkillTreeBranch branch, ProductionSkillTreeNode target, int targetLevel)
    {
        if (character == null || branch == null || target == null) return false;
        foreach (ProductionSkillTreeNode node in branch.nodes)
        {
            if (node.tier > target.tier) break;
            if (node.id != target.id && string.IsNullOrEmpty(target.prerequisiteId)) continue;
            if (character.GetSkillLevel(node.id, SkillType.Production) > 0) continue;
            GameSkill skill = SkillRegistry.CreateInstance(node.id,
                node.id == target.id ? targetLevel : 1);
            if (skill == null || !character.AddSkill(skill)) return false;
        }
        return character.GetSkillLevel(target.id, SkillType.Production) > 0;
    }

    private ProfessionDefinition PickHeroProfession()
    {
        UnitRace race = ToUnitRace(CityRace);
        var weighted = new List<ProfessionDefinition>();
        foreach (ProfessionDefinition profession in ProfessionRegistry.Professions)
        {
            if (profession.race != race || profession.tier < 1 || profession.tier > 3) continue;
            int weight = profession.tier == 1 ? 50 : profession.tier == 2 ? 35 : 15;
            for (int index = 0; index < weight; index++) weighted.Add(profession);
        }

        if (weighted.Count == 0) return null;
        return weighted[rng.Next(weighted.Count)];
    }

    private GameCharacter CreateBaseCharacter(string professionId, string displayProfession,
        int tier, int level)
    {
        ProfessionDefinition profession = ProfessionRegistry.Find(professionId);
        if (profession == null) return null;
        var character = new GameCharacter
        {
            id = NextId(),
            displayName = NextName(),
            rank = Mathf.Clamp(tier, 0, 4),
            race = ToUnitRace(CityRace),
            level = Mathf.Max(1, level),
            experience = 0,
            profession = string.IsNullOrWhiteSpace(displayProfession)
                ? profession.name
                : displayProfession,
            professionId = profession.id,
            accentColor = new Color(0.35f + (float)rng.NextDouble() * 0.5f,
                0.35f + (float)rng.NextDouble() * 0.5f,
                0.35f + (float)rng.NextDouble() * 0.5f)
        };
        CharacterRegistry.ApplyProfessionEquipment(character, professionId);
        if (character.equipmentSlots.Count == 0)
        {
            int equipmentRank = Mathf.Max(0, tier);
            character.equipmentSlots = new List<UnitEquipmentSlot>
            {
                new(EquipmentType.Weapon, equipmentRank),
                new(EquipmentType.Armor, equipmentRank)
            };
        }
        CharacterRegistry.ApplyProfessionStats(character, professionId);
        character.level = Mathf.Max(1, level);
        character.Normalize();
        return character;
    }

    private string NextId()
    {
        string id;
        do
        {
            id = "tavern_" + (++idCounter);
        } while (usedIds.Contains(id));
        usedIds.Add(id);
        return id;
    }

    private string NextName()
    {
        return CharacterNameRegistry.Next(ToUnitRace(CityRace), rng);
    }

    private static UnitRace ToUnitRace(SettlementRace race)
    {
        return race switch
        {
            SettlementRace.Elf => UnitRace.Elf,
            SettlementRace.Dwarf => UnitRace.Dwarf,
            _ => UnitRace.Human
        };
    }

}
