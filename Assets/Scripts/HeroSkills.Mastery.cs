using System;
using System.Collections.Generic;
using static HeroArt;

public static partial class HeroSkills
{
    public const int MasteryWeight = 25;
    private static readonly Dictionary<string, List<HeroSkillDefinition>> equipmentPools = new();
    private static readonly Dictionary<string, HeroSkillDefinition> masteries = new();

    private static void RegisterMasteries()
    {
        void Add(HeroArt art, string text, params int[] values)
        {
            var definition = new HeroSkillDefinition(art, HeroSkillKind.Attribute, 2, 0, 0,
                "无", "装备专长", null, text, values);
            Register(definition);
            masteries.Add(definition.category, definition);
        }
        Add(装备大师, "所有已穿戴装备提供的属性+{0}%。与专项大师互斥。", 15, 20, 25);
        foreach (var entry in EquipmentSpecializationRules.Definitions)
        {
            var art = (HeroArt)Enum.Parse(typeof(HeroArt), entry.category + "类装备大师");
            Add(art, entry.category + "类装备提供的属性+{0}%。与其他装备大师互斥。", 60, 80, 100);
        }
    }

    private static List<HeroSkillDefinition> EquipmentPool(string job)
    {
        if (equipmentPools.TryGetValue(job, out var result)) return result;
        result = new List<HeroSkillDefinition> { Get(装备大师) };
        foreach (var name in CharacterRegistry.HeroLoadout(job).Split(' ', '|'))
        {
            var skill = masteries[name];
            if (!result.Contains(skill)) result.Add(skill);
        }
        equipmentPools.Add(job, result);
        return result;
    }

    public static HeroSkillDefinition Mastery(GameCharacter hero)
    {
        if (hero == null || hero.HasProductionProfession || hero.skills == null) return null;
        foreach (var skill in hero.skills)
        {
            var d = Find(skill?.id);
            if (d != null && d.IsMastery && hero.rank >= d.tier) return d;
        }
        return null;
    }
}
