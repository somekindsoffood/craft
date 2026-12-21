using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;
using static HeroArt;

public enum HeroSkillKind { Active, Attribute, Reactive }

public sealed class HeroSkillDefinition
{
    public readonly HeroArt art;
    public readonly HeroSkillKind kind;
    public readonly int tier, chance, cooldown;
    public readonly string factor, group, owner, id;
    private readonly string description;
    private readonly int[] values;
    public bool Signature => owner != null;
    // null 为普通技能，空字符串为通用装备大师，其他值匹配装备的 category。
    public readonly string category;
    public bool IsMastery => category != null;
    public bool ScaleChance => factor == "施放概率" || factor == "触发概率";
    public string KindLabel => kind == HeroSkillKind.Active ? "主动" :
        kind == HeroSkillKind.Attribute ? "属性" : "触发被动";

    internal HeroSkillDefinition(HeroArt art, HeroSkillKind kind, int tier, int chance, int cooldown,
        string factor, string group, string owner, string description, params int[] values)
    {
        this.art = art;
        this.kind = kind;
        this.tier = tier;
        this.chance = chance;
        this.cooldown = cooldown;
        this.factor = factor;
        this.group = group;
        if (group == "装备专长")
            category = art == 装备大师 ? "" : art.ToString().Replace("类装备大师", "");
        this.owner = owner;
        this.description = description;
        this.values = values;
        id = "hero3_" + art;
    }

    public int Value(int rank) => values.Length == 0 ? 0 : values[Mathf.Clamp(rank - tier, 0, values.Length - 1)];
    public float Chance(int morale, float penalty = 0, int bonus = 0) => morale <= 0 || chance == 0 ? 0 :
        Mathf.Clamp(chance * (ScaleChance ? HeroSkills.MoraleScale(morale) : 1f) + bonus - penalty, 0f, 95f);
    public int Cooldown(int reduction) => Mathf.Max(0, cooldown - reduction);

    public string Detail(int rank, DecorationBonus resonance = null, int activeBonus = 0)
    {
        string roll = chance == 0 ? "" : $"  {Chance(100, bonus: (resonance?.skillChance ?? 0) + (kind == HeroSkillKind.Active ? activeBonus : 0)):0.#}%";
        if (kind == HeroSkillKind.Active) roll += $"  CD {Cooldown(resonance?.cooldownReduction ?? 0)}";
        string morale = kind == HeroSkillKind.Attribute ? "常驻，不受士气影响" : $"士气影响{factor}";
        return $"{(Signature ? "专属" : group)} · {KindLabel}{roll}  {morale}\n" +
            string.Format(description, Value(rank));
    }

    public GameSkill Create(int rank) => new GameSkill(id, art.ToString(), SkillType.Combat,
        Signature ? 1 : Mathf.Clamp(rank - tier + 1, 1, 5 - tier));
}

public static partial class HeroSkills
{
    private sealed class Pool
    {
        public HeroSkillDefinition signature;
        public string primary, secondary;
    }

    private static readonly Dictionary<string, Pool> careers = new();
    private static readonly Dictionary<string, string> previous = new();
    private static readonly Dictionary<string, HeroSkillDefinition> byId = new();
    private static readonly Dictionary<HeroArt, HeroSkillDefinition> byArt = new();
    private static readonly List<HeroSkillDefinition> randomPool = new();
    private static readonly int[,] typeWeights = { { 25, 45, 30 }, { 30, 30, 40 }, { 35, 20, 45 } };
    private static readonly int[] limits = { 1, 2, 2 };
    public static IEnumerable<HeroSkillDefinition> All => byId.Values;
    public static int CareerCount => careers.Count;

    static HeroSkills()
    {
        RegisterAll();
        RegisterMasteries();
        foreach (var p in ProfessionRegistry.Professions)
            if (p.tier > 0)
                foreach (string next in p.promotionIds) previous.Add(next, p.id);
    }
    private static void Register(HeroSkillDefinition def)
    {
        byArt.Add(def.art, def);
        byId.Add(def.id, def);
    }
    private static void RandomSkill(HeroArt art, HeroSkillKind kind, int tier, int chance, int cd,
        string factor, string group, string text, params int[] values)
    {
        var def = new HeroSkillDefinition(art, kind, tier, chance, cd, factor, group, null, text, values);
        Register(def);
        randomPool.Add(def);
    }
    private static void Career(string id, string main, string secondary, HeroArt art, HeroSkillKind kind,
        int tier, int chance, int cd, string factor, string text)
    {
        var def = new HeroSkillDefinition(art, kind, tier, chance, cd, factor, null, id, text);
        Register(def);
        careers.Add(id, new Pool { signature = def, primary = main, secondary = secondary });
    }

    public static HeroSkillDefinition Find(string id) => id != null && byId.TryGetValue(id, out var d) ? d : null;
    public static HeroSkillDefinition Get(HeroArt art) => byArt[art];
    public static float MoraleScale(int morale) => morale <= 0 ? 0 : 0.5f + Mathf.Min(morale, 150) / 200f;
    public static HeroSkillDefinition Signature(string job) =>
        job != null && careers.TryGetValue(job, out var pool) ? pool.signature : null;

    public static IEnumerable<HeroSkillDefinition> Candidates(string job)
    {
        if (!careers.TryGetValue(job, out var p)) yield break;
        foreach (var s in randomPool)
            if (s.tier <= p.signature.tier && (s.group == p.primary || s.group == p.secondary))
                yield return s;
        if (p.signature.tier >= 2)
            foreach (var m in EquipmentPool(job)) yield return m;
    }

    private static HeroSkillDefinition Draw(string job, List<HeroSkillDefinition> known, Random rng)
    {
        var p = careers[job];
        int tier = p.signature.tier;
        var bag = new List<HeroSkillDefinition>();
        var used = new int[3];
        var weights = new int[3];
        foreach (var s in known) used[(int)s.kind]++;
        // 先按原职业池决定技能类型。装备大师单独分配属性池权重，避免穿戴类别多的职业占优。
        foreach (var s in randomPool)
        {
            if (s.tier > tier || s.group != p.primary && s.group != p.secondary) continue;
            int t = (int)s.kind;
            if (known.Contains(s) || used[t] >= limits[t]) continue;
            weights[t] = typeWeights[tier - 2, t];
            bag.Add(s);
            if (s.group == p.primary) bag.Add(s);
        }
        int pick = rng.Next(weights[0] + weights[1] + weights[2]);
        int type = pick < weights[0] ? 0 : pick < weights[0] + weights[1] ? 1 : 2;
        if (type == (int)HeroSkillKind.Attribute && !known.Exists(x => x.IsMastery) && rng.Next(100) < MasteryWeight)
        {
            var options = EquipmentPool(job);
            return options.Count == 1 || rng.Next(3) == 0 ? options[0] : options[rng.Next(1, options.Count)];
        }
        bag.RemoveAll(s => (int)s.kind != type);
        if (tier > 2 && bag.Exists(s => s.tier == tier) && rng.Next(100) < 60)
            bag.RemoveAll(s => s.tier != tier);
        return bag[rng.Next(bag.Count)];
    }

    // skills[0] 为当前专属，之后按取得顺序保存随机技能。迁移旧档时用稳定种子，避免反复读档重抽。
    public static void Assign(GameCharacter h, string job, Random random = null)
    {
        var signature = Signature(job);
        if (signature == null || h == null || h.HasProductionProfession) return;
        h.skills ??= new List<GameSkill>();
        if (random == null)
        {
            int seed = 17;
            foreach (char c in h.id + "|" + h.displayName + "|" + job) seed = unchecked(seed * 31 + c);
            random = new Random(seed);
        }
        int rank = signature.tier;
        var path = new string[rank];
        path[rank - 1] = job;
        for (int i = rank - 1; i > 0; i--) path[i - 1] = previous[path[i]];
        var known = new List<HeroSkillDefinition>();

        for (int i = 1; i < rank; i++)
        {
            // 直接招募高阶英雄与逐阶转职遵循相同的沿途规则。
            for (int j = 0; j < known.Count; j++)
                if (known[j].IsMastery && !EquipmentPool(path[i]).Contains(known[j]))
                    known[j] = Get(装备大师);
            var old = i < h.skills.Count ? Find(h.skills[i]?.id) : null;
            if (old == null || old.Signature || known.Contains(old) ||
                old.IsMastery && known.Exists(x => x.IsMastery) ||
                known.FindAll(k => k.kind == old.kind).Count >= limits[(int)old.kind] ||
                !System.Linq.Enumerable.Contains(Candidates(path[i]), old))
                old = Draw(path[i], known, random);
            known.Add(old);
        }
        h.skills = new List<GameSkill> { signature.Create(rank) };
        foreach (var d in known) h.skills.Add(d.Create(rank));
    }

    public static void Restore(GameCharacter hero)
    {
        if (hero.HasProductionProfession) return;
        var sig = Signature(hero.professionId);
        if (sig == null) return;
        if (hero.skills == null) hero.skills = new List<GameSkill>();
        if (hero.skills.Count == sig.tier && hero.skills[0]?.id == sig.id && hero.skills[0].level == 1)
        {
            bool valid = true, hasMastery = false;
            for (int i = 1; i < hero.skills.Count; i++)
            {
                var d = Find(hero.skills[i]?.id);
                if (d != null && d.IsMastery)
                {
                    if (hasMastery || !EquipmentPool(hero.professionId).Contains(d)) valid = false;
                    hasMastery = true;
                }
                if (d == null || d.Signature || hero.skills[i].level != sig.tier - d.tier + 1) valid = false;
            }
            if (valid) return;
        }
        Assign(hero, hero.professionId);
    }
}
