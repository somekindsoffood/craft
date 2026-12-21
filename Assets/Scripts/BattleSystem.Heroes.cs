using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using A = BattleActor;
using static HeroArt;

public static partial class HeroSkills
{
    internal static void ApplyAttributes(BattleActor a, int rank)
    {
        int attack = 0, physical = 0, magic = 0, hp = 0, shield = 0, morale = 0, guard = 0, pierce = 0;
        foreach (var skill in a.skills)
        {
            var d = Find(skill.id);
            if (d == null || d.kind != HeroSkillKind.Attribute) continue;
            int v = d.Value(rank);
            switch (d.art)
            {
                case 坚壁: physical += v; magic += v; break;
                case 铁卫: guard += v; break;
                case 武艺: attack += v; break;
                case 破军: case 专注: a.attackEfficiency += v; break;
                case 疾驰: pierce += v; break;
                case 轻骑: a.speed += v; pierce += 10; break;
                case 威仪: morale += v; break;
                case 军纪: morale += 8; a.maxRecoveryRate += v; break;
                case 通灵: magic += v; a.maxRecoveryRate += 8; break;
                case 仁心: a.maxRecoveryRate += v; break;
                case 安康: hp += v; magic += 8; break;
                case 鹰眼: a.criticalChance += v; break;
                case 强弦: attack += v; a.speed += 2; break;
                case 先机: a.speed += v; break;
                case 暗刃: case 校准: a.criticalDamage += v; break;
                case 轻盈: a.rangedDamageReduction += v; break;
                case 静心: morale += v; a.speed += 2; break;
                case 野性: hp += v; break;
                case 兽皮: a.meleeDamageReduction += v; break;
                case 铸甲: shield += v; break;
                case 精钢: physical += v; a.physicalDamageReduction += 8; break;
                case 稳架:
                    a.meleeCounterEfficiency += v; a.rangedCounterEfficiency += v;
                    physical += 10; magic += 10; break;
            }
        }
        a.attackPower += Mathf.RoundToInt(a.attackPower * attack / 100f);
        a.magicPower += Mathf.RoundToInt(a.magicPower * attack / 100f);
        a.physicalDefense += Mathf.RoundToInt(a.physicalDefense * physical / 100f);
        a.magicDefense += Mathf.RoundToInt(a.magicDefense * magic / 100f);
        a.guardEfficiency += Mathf.RoundToInt(a.guardEfficiency * guard / 100f);
        a.breakthroughEfficiency += Mathf.RoundToInt(a.breakthroughEfficiency * pierce / 100f);
        a.maxMorale += morale;
        if (a.morale > 0) a.morale += morale;
        int bonus = Mathf.RoundToInt(a.maxHealth * hp / 100f);
        if (a.health == a.maxHealth) a.health += bonus;
        a.maxHealth += bonus;
        a.shield += Mathf.RoundToInt(a.maxHealth * shield / 100f);
    }
}

public sealed partial class BattleSystem
{
    // 只在有英雄技能的对局建立，编队也能接收效果。所有时长和触发次数只属于本场。
    // 从 Vulnerable 开始为可净化的负面状态，其前为正面状态。
    private enum Fx
    {
        Shield, Resist, Defense, Bonus, Attack, Crit, Break, Speed, Hot, Reflect,
        Seal, Binding, AntiCrit, Counter, Moon, Link, Charge, Retry, Stance,
        Vulnerable, Armor, Silence, Slow, Blind, Weaken, CutGuard, CutBreak, CutAttack,
        BlockHeal, Burn, Poison, Mark, Thorn, Fear
    }
    private sealed class Effect
    {
        public HeroArt art;
        public Fx type;
        public A owner;
        public float value;
        public int uses, end, actionEnd;
        public bool transferred, triggered;
        // 队尾是 0，前线为当前存活数减一。复活者回到耗尽护盾的索引。
        public int[] layers;
        public List<A> members;
        public bool Debuff => type >= Fx.Vulnerable;
    }
    private sealed class HeroState
    {
        public readonly Dictionary<HeroArt, int> learned = new(), ready = new(), counts = new();
        public readonly List<Effect> effects = new();
        public readonly HashSet<(HeroArt, int)> applied = new();
        public readonly List<float> stacks = new();
        public int acted, actions, steam, sword, mountain, hits, lastStance;
        public bool saved, spring, autumn, dodgeCounter, blocked;
        public A duel, protector;
        public int guardBefore;
        public bool Has(HeroArt h) => learned.ContainsKey(h);
        public int Count(HeroArt h) => counts.GetValueOrDefault(h);
        public Effect Get(Fx f, HeroArt h) => effects.Find(e => e.type == f && e.art == h);
        public bool Any(Fx f) => effects.Exists(e => e.type == f);
        public float Sum(Fx f, bool consume = false)
        {
            float value = 0;
            for (int i = effects.Count - 1; i >= 0; --i)
            {
                var e = effects[i];
                if (e.type != f) continue;
                value += e.value;
                if (consume && --e.uses <= 0) effects.RemoveAt(i);
            }
            return value;
        }
    }
    private HeroState[] heroStates;
    private HeroState H(A a) => heroStates[a.runtimeId];
    private static float K(A a) => HeroSkills.MoraleScale(a.morale);
    private static float Life(A a) => a.health / (float)a.maxHealth;
    private static int Power(A a) => a.attackType == AttackType.Magic ? a.EffectiveMagicPower : a.EffectiveAttackPower;
    private static int Int(float f) => Mathf.RoundToInt(f);
    private bool Has(A a, HeroArt art) => a.IsActive && a.morale > 0 && H(a).Has(art);
    private int V(A a, HeroArt art) => H(a).learned[art];
    private void Announce(A a, HeroArt art) =>
        Emit(BattleEventType.SkillTriggered, a, null, $"{ActorLabel(a)} 发动「{art}」。", 0);

    private bool Proc(A a, HeroArt art, int limit = 1, bool countSuccess = false)
    {
        if (!Has(a, art)) return false;
        var s = H(a);
        if (s.Count(art) >= limit) return false;
        var d = HeroSkills.Get(art);
        bool ok = d.chance == 0 || random.NextDouble() * 100 < d.Chance(a.morale, bonus: a.skillChanceBonus);
        if (ok || !countSuccess) s.counts[art] = s.Count(art) + 1;
        if (ok) Announce(a, art);
        return ok;
    }
    public string HeroSkillStatus(A a)
    {
        if (heroStates == null || a == null || !a.IsActive || !a.isCharacter || !actors.Contains(a)) return "";
        var s = H(a);
        string result = "";
        float penalty = Mathf.Min(40, s.Sum(Fx.Silence));
        void Append(HeroArt art, float chance)
        {
            int next = s.ready.GetValueOrDefault(art);
            int skipped = next - Mathf.Max(1, Round + (s.acted == Round ? 1 : 0));
            string status = skipped > 0 ? $"冷却 {skipped} 轮" : (s.acted == Round && Round > 0 ? "下轮就绪" : "就绪");
            result += $"\n{art}   {chance:0.#}%   {status}";
        }
        foreach (var skill in a.skills)
        {
            var d = HeroSkills.Find(skill.id);
            if (d?.kind == HeroSkillKind.Active)
                Append(d.art, d.Chance(a.morale, penalty, a.ActiveChanceBonus));
        }
        if (a.gemSkills != null)
            foreach (var gem in a.gemSkills)
                if (gem.Ability.kind == HeroSkillKind.Active)
                    Append(gem.Ability.art, gem.Chance(a.morale, a.ActiveChanceBonus, penalty));
        return result;
    }

    internal void RestoreShieldHandlers()
    {
        if (heroStates != null)
            foreach (var actor in actors) actor.AbsorbSkillShield = Absorb;
    }

    private void SetupHeroes()
    {
        heroStates = null;
        if (!RightWarband.DungeonRule.HasValue && !actors.Exists(a => a.isCharacter && (a.skills.Exists(s => HeroSkills.Find(s.id) != null) ||
            a.gemSkills?.Exists(g => g.Ability.kind != HeroSkillKind.Attribute) == true))) return;
        heroStates = new HeroState[actors.Count];
        foreach (var a in actors)
        {
            a.AbsorbSkillShield = Absorb;
            var s = heroStates[a.runtimeId] = new HeroState();
            if (!a.isCharacter) continue;
            foreach (var skill in a.skills)
            {
                var d = HeroSkills.Find(skill.id);
                if (d != null) s.learned[d.art] = d.Value(d.tier + skill.level - 1);
            }
        }
    }

    private Effect Give(A a, A t, HeroArt h, Fx f, float value = 1, int uses = 1, int duration = 1)
    {
        if (t == null || !t.IsActive) return null;
        var s = H(t);
        var old = s.Get(f, h);
        if (old != null && old.value > value)
        {
            old.end = Round + duration;
            old.uses = Mathf.Max(uses, old.uses);
            if (old.actionEnd > 0) old.actionEnd = s.actions + 1;
            return old;
        }
        if (old != null) s.effects.Remove(old);
        var effect = new Effect { owner = a, art = h, type = f, value = value, uses = uses, end = Round + duration };
        if (f == Fx.Defense || f == Fx.Armor || f == Fx.Weaken) effect.actionEnd = s.actions + 1;
        s.effects.Add(effect);
        return effect;
    }
    private void Clean(A t)
    {
        var s = H(t);
        var e = s.effects.Find(x => x.Debuff);
        if (e != null) s.effects.RemoveAll(x => x.Debuff && x.art == e.art);
    }
    private bool Bad(A t) => H(t).effects.Exists(e => e.Debuff);
    private IEnumerable<A> Allies(A a) => actors.Where(t => t.team == a.team && t.IsActive);
    private IEnumerable<A> Row(A a) => Allies(a).Where(t => t.position == a.position);
    private IEnumerable<A> Nearest(A a)
    {
        var targets = actors.Where(t => t.IsActive && t.team != a.team).ToList();
        if (targets.Count == 0) return targets;
        int row = targets.Min(t => (int)t.position);
        return targets.Where(t => (int)t.position == row);
    }
    private A[] Pick(IEnumerable<A> pool, int n = 1, Func<A, float> score = null) =>
        (score == null ? pool.OrderBy(t => random.Next()) :
            pool.OrderBy(score).ThenBy(t => random.Next())).Take(n).ToArray();
    private A[] Low(A a, int n = 1, bool row = false) => Pick(row ? Row(a) : Allies(a), n, Life);
    private A[] Hurt(A a, int n = 1, bool ratio = false, bool wounded = false, A except = null) =>
        Pick(actors.Where(t => t.team == a.team && t != except && t.RecoverableHealth > 0 &&
            (!wounded || t.WoundedCount > 0)), n, t => ratio ? Life(t) : -t.RecoverableHealth);
    private A[] Others(A t, int n = 1) => Pick(Row(t).Where(x => x != t), n);
    private static int Amount(A a, A t, float pct) => Int(Mathf.Min(t.maxHealth, a.maxHealth * 1.5f) * pct / 100);
    private int Mend(A a, A t, float pct) => Heal(a, t, Amount(a, t, pct));
    private void Cheer(A t, float value)
    {
        if (!t.IsActive || t.morale <= 0) return;
        int gain = Mathf.Min(t.maxMorale - t.morale, Int(value));
        if (gain <= 0) return;
        t.morale += gain;
        Emit(BattleEventType.MoraleChanged, t, t, $"{ActorLabel(t)} 恢复 {gain} 士气。", gain);
    }
    private void Shield(A a, A t, HeroArt h, float pct, int raw = -1)
    {
        if (!t.IsActive || t.RemainingStackCount <= 0) return;
        int count = t.RemainingStackCount;
        var old = H(t).Get(Fx.Shield, h);
        int previous = old?.layers.Sum() ?? 0;
        int cap = Mathf.FloorToInt(t.maxHealth * .35f) - t.SkillShield + previous;
        int each = Mathf.Min(cap, raw < 0 ? Amount(a, t, pct) : raw) / count;
        if (old != null && previous >= each * count) { old.end = Round + 1; return; }
        if (each <= 0) return;
        if (old != null) H(t).effects.Remove(old);
        var e = Give(a, t, h, Fx.Shield, each * count);
        e.layers = Enumerable.Repeat(each, count).ToArray();
        t.SkillShield += each * count - previous;
    }
    private int Absorb(A t, int i, int amount)
    {
        int left = amount;
        foreach (var e in H(t).effects)
        {
            if (e.layers == null || i >= e.layers.Length) continue;
            int used = Mathf.Min(e.layers[i], left);
            e.layers[i] -= used;
            left -= used;
            if (left == 0) break;
        }
        return amount - left;
    }
    private float Guard(A a) => a.guardEfficiency * (1 + H(a).stacks.Count *
        (H(a).Has(深根) ? .15f : H(a).Has(森林长城) ? .2f : 0));
    private void Add(A a, float percent) => a.ActiveGuard += Int(Guard(a) * percent / 100);
    private void Cut(A enemy, float pct, A receiver = null)
    {
        int total = GetRowGuard(enemy.team, enemy.position);
        Spend(enemy.team, enemy.position, total, Mathf.FloorToInt(total * pct / 100), receiver);
    }
    private void Spend(BattleTeam side, UnitPosition row, int total, int cost, A receiver = null)
    {
        if (total <= 0 || cost <= 0) return;
        ScaleRowGuard(side, row, Mathf.Max(0, total - cost), total);
        if (receiver != null) receiver.ActiveGuard += Mathf.Min(cost, total);
        if (heroStates == null || cost < total) return;
        foreach (var p in actors)
            if (p.team == side && p.position == row && H(p).stacks.Count > 0 && Proc(p, 森林长城))
            {
                Add(p, 80 * K(p));
                H(p).stacks.RemoveAt(0);
            }
    }
    // 仅地下城守军带有主题。速度修正在本轮掷速前生效，战斗结束不写回人物。
    private void ApplyDungeonRound()
    {
        if (RightWarband.DungeonRule is not DungeonTheme theme || theme == DungeonTheme.Blackforge ||
            (theme != DungeonTheme.Arena && Round % 2 != 0)) return;
        var source = actors.Find(t => t.team == BattleTeam.Right && t.IsActive);
        if (source == null) return;
        var invaders = actors.Where(t => t.team == BattleTeam.Left && t.IsActive && t.isCharacter);
        void Report(A target) => Emit(BattleEventType.SkillTriggered, source, target, DungeonThemes.Rule(theme), 0);
        switch (theme)
        {
            case DungeonTheme.Frost:
                Report(source);
                foreach (var hero in invaders) Give(source, hero, HeroArt.None, Fx.Blind, duration: 0);
                foreach (var guard in Allies(source)) Shield(guard, guard, HeroArt.None, 5);
                break;
            case DungeonTheme.Forest:
                Report(source);
                foreach (var hero in invaders)
                    if (source.IsActive) Deal(source, hero, Int(hero.maxHealth * .04f), "毒雾", false);
                break;
            case DungeonTheme.Sanctum:
                var patient = Allies(source).Where(t => t.RecoverableHealth > 0).OrderBy(Life).FirstOrDefault();
                if (patient == null) break;
                Report(patient);
                Mend(patient, patient, 12);
                break;
            case DungeonTheme.Arena:
                foreach (var guard in Allies(source))
                    if (Life(guard) < .5f)
                    {
                        Report(guard);
                        Give(guard, guard, HeroArt.None, Fx.Attack, 40, duration: 0);
                    }
                break;
            case DungeonTheme.Void:
                Report(source);
                foreach (var hero in invaders) Give(source, hero, HeroArt.None, Fx.Silence, 25, duration: 0);
                break;
        }
    }

    private int HeroSpeed(A a)
    {
        var s = H(a);
        s.counts.Clear();
        s.applied.Clear();
        if (s.Has(铁壁相接)) s.saved = false;
        foreach (var mark in s.effects)
            if (mark.type == Fx.Mark && (mark.art == 永续刻印 || mark.art == 万兽奔行))
            {
                mark.members.Clear();
                if (mark.art == 万兽奔行) mark.uses = 3;
            }
        s.dodgeCounter = false;
        s.hits = 0;
        float speed = a.EffectiveSpeed + s.Sum(Fx.Speed, true) - s.Sum(Fx.Slow, true);
        if (s.Sum(Fx.Blind, true) > 0) speed *= .5f;
        return Mathf.Max(1, Int(speed));
    }
}
