using UnityEngine;

public static class HeroGrowth
{
    public const int MaxLevel = 10;
    private static readonly int[] TierFactors = { 0, 1, 2, 4, 7 };
    private static readonly int[] EnemyWeights = { 0, 1, 2, 4, 7, 11, 16, 24 };

    public static int Required(int tier, int level) =>
        tier > 0 && tier < TierFactors.Length && level >= 1 && level < MaxLevel
            ? (50 + 10 * level) * TierFactors[tier] : 0;

    public static string Progress(GameCharacter hero) => hero.level >= MaxLevel
        ? (hero.rank < 4 ? "已满级 · 可转职" : "已满级")
        : $"{hero.experience}/{Required(hero.rank, hero.level)}";

    // 只计战斗结束时仍倒下的敌人。先合计再开方，拆分编队或反复复活不会增加经验。
    public static int VictoryExperience(BattleSystem battle, out int defeated,BattleTeam foes=BattleTeam.Right)
    {
        defeated = 0;
        int weight = 0;
        foreach (var actor in battle.Actors)
        {
            if (actor.team != foes || actor.StartingHealth <= 0) continue;
            int lost = actor.stackCount - actor.RemainingStackCount;
            if (lost <= 0) continue;
            var entry = actor.SourceFormation;
            int tier = actor.isCharacter ? entry.character.rank + 3 : entry.unit.rank;
            defeated += lost;
            weight += lost * EnemyWeights[Mathf.Clamp(tier, 1, 7)];
        }
        return Mathf.RoundToInt(13f * Mathf.Sqrt(weight));
    }

    // 余数优先补给进度较低的参战者，避免长期由同一名英雄多拿。
    public static int CompareProgress(GameCharacter a, GameCharacter b)
    {
        if (a.rank != b.rank) return a.rank.CompareTo(b.rank);
        if (a.level != b.level) return a.level.CompareTo(b.level);
        return a.experience.CompareTo(b.experience);
    }

    // 每级增加当前职业 1 级基础生命与攻击效率的 2%。按累计差值取整，逐级和跨级成长相同。
    internal static void ApplyGrowth(GameCharacter hero, int points, CharacterStatTemplate template)
    {
        if (points <= 0) return;
        int after = hero.level - 1, before = after - points;
        int GainFrom(int current, int? baseline)
        {
            int initial = baseline ?? Mathf.RoundToInt(current * 50f / (50 + before));
            return Mathf.RoundToInt(initial * after / 50f) - Mathf.RoundToInt(initial * before / 50f);
        }
        int life = GainFrom(hero.maxHealth, template?.health);
        hero.maxHealth += life;
        if (hero.health > 0) hero.health += life;
        hero.attackEfficiency += GainFrom(hero.attackEfficiency, template?.attackEfficiency);
        if (hero.attackType == AttackType.Magic) hero.magicPower += points;
        else hero.attackPower += points;
        hero.physicalDefense += points;
        hero.magicDefense += points;
    }

    public static int Gain(GameCharacter hero, int amount)
    {
        if (amount <= 0 || hero == null || hero.HasProductionProfession || hero.rank < 1 ||
            hero.rank > 4 || hero.level < 1 || hero.level >= MaxLevel) return 0;
        int start = hero.level;
        int remaining = amount;
        while (hero.level < MaxLevel)
        {
            int needed = Required(hero.rank, hero.level) - hero.experience;
            if (remaining < needed)
            {
                hero.experience += remaining;
                remaining = 0;
                break;
            }
            remaining -= needed;
            hero.level++;
            hero.experience = 0;
        }
        ApplyGrowth(hero, hero.level - start, CharacterRegistry.GrowthBase(hero.professionId));
        return amount - remaining;
    }
}
