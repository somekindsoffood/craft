using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using A = BattleActor;
using static HeroArt;

public sealed partial class BattleSystem
{
    private void NextBreak(A a, HeroArt h, float value)
    {
        var other = actionOrder.Skip(actionIndex).FirstOrDefault(x => x.team == a.team && x.IsActive);
        if (other != null) Give(a, other, h, Fx.Break, value, 1, 0);
    }
    private void OnBreak(A a, UnitPosition row, bool passed, bool active, ref int power)
    {
        var s = H(a);
        s.blocked = !passed;
        if (!active && !passed && Proc(a, 冲力)) power += Int(power * V(a, 冲力) / 100f);
        if (!active && passed && Proc(a, 开路)) NextBreak(a, 开路, K(a) * V(a, 开路));
        foreach (var p in actors)
        {
            if (p.team == a.team || !p.IsActive || p.position != row) continue;
            if (!passed && Proc(p, 王旗不倒, 2)) Shield(p, Low(p, 1, true)[0], 王旗不倒, 8);
            if (passed && Proc(p, 深根)) Give(p, a, 深根, Fx.Slow, 4);
            if (passed && s.protector == null && Proc(p, 不落壁垒)) s.protector = p;
        }
    }
    private void Steam(A a, bool action)
    {
        var s = H(a);
        var h = s.Has(活塞冲程) ? 活塞冲程 : s.Has(安全阀) ? 安全阀 : s.Has(全速运转) ? 全速运转 : None;
        if (h == None || !a.IsActive || h == 活塞冲程 && !action) return;
        s.steam += action && h == 全速运转 ? 2 : 1;
        int cost = h == 活塞冲程 ? 2 : h == 安全阀 ? 3 : 4;
        if (s.steam < cost || !Nearest(a).Any()) return;
        s.steam -= cost;
        Announce(a, h);
        var front = Nearest(a).ToArray();
        if (h == 活塞冲程) Extra(a, Pick(Nearest(a), 1, x => -x.ActiveGuard)[0], 115 * K(a));
        if (h == 安全阀) foreach (var t in Low(a, 2, true)) Shield(a, t, h, 15 * K(a));
        if (h == 全速运转) foreach (var t in Pick(Nearest(a), 2)) Extra(a, t, 125 * K(a));
        foreach (var unit in front) Cut(unit, h == 活塞冲程 ? 20 : h == 安全阀 ? 25 : 35);
    }
    private void OnGuard(A a)
    {
        var s = H(a);
        float k = K(a);
        if (Has(a, 深根) && s.stacks.Count < 3) s.stacks.Add(15 * k);
        if (Has(a, 森林长城) && s.stacks.Count < 3) s.stacks.Add(18);
        float pct = 100;
        if (Has(a, 王旗不倒)) pct += 75 * k;
        if (Has(a, 不落壁垒)) pct += 100 * k;
        if (Has(a, 铁靴)) pct += 50 * k;
        if (Has(a, 山心不动) && s.mountain > 0)
        {
            pct += 40 * s.mountain;
            Give(a, a, 山心不动, Fx.Bonus, 35 * k * s.mountain, 1, 0);
            s.mountain = 0;
        }
        Add(a, pct * Mathf.Max(0, 1 - s.Sum(Fx.CutGuard, true) / 100));
        if (s.actions % 2 == 0 && Has(a, 蓄能)) Give(a, a, 蓄能, Fx.Charge, V(a, 蓄能) * k, 1, int.MaxValue - Round);
        if (Has(a, 树皮守势))
        {
            var t = Low(a, 1, true)[0];
            Give(a, t, 树皮守势, Fx.Resist, 30 * k); Give(a, t, 树皮守势, Fx.Binding);
        }
        if (Has(a, 风中旗) || Has(a, 银庭号令))
        {
            var h = Has(a, 风中旗) ? 风中旗 : 银庭号令;
            var selected = Pick(Row(a).Where(x => H(x).acted != Round), 2, Life);
            foreach (var x in selected) Give(a, x, h, Fx.Bonus, k * (h == 风中旗 ? 40 : 55), 1, 0);
            if (h == 风中旗 && selected.Length < 2) Give(a, a, h, Fx.Resist, (2 - selected.Length) * 15 * k);
            if (h == 银庭号令)
            {
                foreach (var x in Pick(Row(a).Where(x => x != a && H(x).acted == Round), 2, x => x.RoundSpeed)) Give(a, x, h, Fx.Speed, 4);
                Shield(a, a, h, 12);
            }
        }
        if (Has(a, 枝冠庇护)) foreach (var x in Low(a, 2, true)) Shield(a, x, 枝冠庇护, 8 * k);
        if (Has(a, 肩并肩)) foreach (var x in Pick(Row(a).Where(x => x != a), 2, Life)) Give(a, x, 肩并肩, Fx.Resist, 25 * k);
        if (Has(a, 夹层护甲))
        {
            var low = Low(a, 2, true);
            if (low[0].TotalShield == 0) Shield(a, low[0], 夹层护甲, 15 * k);
            else foreach (var x in low) { Shield(a, x, 夹层护甲, 10 * k); Give(a, x, 夹层护甲, Fx.Resist, 20); }
        }
        Steam(a, true);
    }

    private void ModifyAttack(A a, A t, bool counter, ref float scale, ref int crit)
    {
        var s = H(a);
        if (counter)
        {
            scale *= 1 + (s.Sum(Fx.Counter, true) + (s.duel == t ? 80 : 0)) / 100;
            return;
        }
        float boost = s.Sum(Fx.Attack, true) + s.Sum(Fx.Charge, true) - s.Sum(Fx.Fear, true);
        crit += Int(s.Sum(Fx.Crit, true));
        if (s.Has(战意沸腾) || s.Has(沸血战歌))
        {
            Rage(a);
            boost += s.stacks.Sum();
            crit += s.stacks.Count * (s.Has(沸血战歌) ? 6 : 5);
        }
        var sign = H(t).Get(Fx.Mark, 林间路标);
        if (sign != null && sign.owner != a)
        {
            boost += sign.value;
            Give(sign.owner, a, 林间路标, Fx.Speed, 2);
            RemoveEffect(t, sign);
        }
        scale *= Mathf.Max(0, 1 + boost / 100);
        if (a.EffectiveAttackEfficiency > 0)
            scale *= Mathf.Max(0, 1 - s.Sum(Fx.Weaken) / a.EffectiveAttackEfficiency);
    }
    private void CriticalEffects(A a, A t, bool critical, bool active)
    {
        if (critical) GemReactions(a, GemTrigger.暴击, t);
        if ((critical || active) && Proc(a, 回响)) Extra(a, t, V(a, 回响));
        if (critical && Proc(a, 破绽))
        {
            Give(a, t, 破绽, Fx.Vulnerable, 20);
            Mark(a, t, 破绽, 45 * K(a));
        }
    }
    private void Mark(A a, A t, HeroArt h, float pct, int n = 1)
    {
        var e = Give(a, t, h, Fx.Mark, pct, n);
        if (e != null) e.members = new List<A>();
    }
    private void Detonate(A a, A t)
    {
        foreach (var e in H(t).effects.Where(x => x.type == Fx.Mark).ToArray())
        {
            A p = e.owner;
            if (!t.IsActive || !a.IsActive || e.art == 林间路标) continue;
            if (a == p && e.art != 永续刻印 && e.art != 连环爆燃) continue;
            if (e.members.Contains(a)) continue;
            if (e.art == 连环刻印 && !Proc(p, 连环刻印, 2)) continue;
            e.members.Add(a);
            if (--e.uses <= 0) RemoveEffect(t, e);
            switch (e.art)
            {
                case 余烬引线:
                case 连环爆燃:
                    Extra(p, t, e.value);
                    if (e.art == 余烬引线) foreach (var x in Others(t)) Extra(p, x, 85);
                    break;
                case 群猎:
                case 万兽奔行:
                    Extra(p, t, e.value);
                    if (e.uses == 0 && e.art == 群猎) Give(p, t, 群猎, Fx.Vulnerable, 20);
                    if (e.uses == 0 && e.art == 万兽奔行) foreach (var member in e.members) Cheer(member, 10);
                    break;
                case 连环刻印:
                    Extra(p, t, e.value);
                    if (!e.transferred)
                        foreach (var x in Others(t))
                        {
                            Mark(p, x, e.art, e.value);
                            H(x).Get(Fx.Mark, e.art).transferred = true;
                        }
                    break;
                case 永续刻印:
                    Extra(p, t, e.value);
                    if (e.uses == 0) Give(p, t, e.art, Fx.CutGuard, 50);
                    break;
                default:
                    Extra(a, t, e.value, p);
                    if (e.art == 狩猎信号 && e.uses == 0) Cheer(a, 8);
                    break;
            }
        }
    }
    private void FollowUps(A a, A t, bool critical)
    {
        var s = H(a);
        foreach (var e in s.effects.Where(e => e.type == Fx.Bonus || e.type == Fx.Seal || e.type == Fx.Thorn).ToArray())
        {
            if (--e.uses == 0) RemoveEffect(a, e);
            if (e.type == Fx.Thorn) { Extra(e.owner, a, e.value); continue; }
            Extra(a, t, e.value, e.owner);
            if (e.art == 封印刻痕) Give(e.owner, t, e.art, Fx.Silence, 20);
            if (e.art == 传世之作 && critical && !e.triggered)
            {
                e.triggered = true;
                foreach (var x in Others(t)) Extra(a, x, 55, e.owner);
            }
            if (e.art == 共振铭文 && e.members.Count == 3 &&
                e.members.All(x => x.IsActive && H(x).Get(Fx.Seal, 共振铭文) == null))
                foreach (var x in e.members) Shield(e.owner, x, e.art, 10);
        }
    }
    private void AfterAttack(A a, A t, bool counter, bool first, bool crit, bool bad, int loss)
    {
        var s = H(a);
        if (counter && Has(a, 出鞘)) s.sword = Mathf.Min(2, s.sword + 1);
        if ((first || counter) && Has(a, 百战之刃) && ++s.sword >= 3 && Proc(a, 百战之刃))
        { s.sword = 0; Extra(a, t, 145 * K(a)); Shield(a, a, 百战之刃, 15); }
        if (counter)
        {
            if (crit) GemReactions(a, GemTrigger.暴击, t);
            GemReactions(a, GemTrigger.反击, t);
            return;
        }
        if (Proc(t, 还手)) Extra(t, a, V(t, 还手) * K(t));
        if (!a.IsActive) return;
        Detonate(a, t);
        FollowUps(a, t, crit);
        CriticalEffects(a, t, crit, false);
        if (!a.IsActive) return;
        if (bad && t.IsActive)
            foreach (var p in Allies(a))
                if (p != a && Proc(p, 协猎)) Extra(p, t, V(p, 协猎));
        if (t.IsActive && Proc(a, 追击, 2, true)) Extra(a, t, V(a, 追击));
        if (Has(a, 连发) && Proc(a, 连发, 2, true)) foreach (var x in Others(t)) Extra(a, x, V(a, 连发));
        foreach (var h in new[] { 灼痕, 淬毒 })
        {
            if (!Has(a, h) || !t.IsActive) continue;
            var key = (h, t.runtimeId);
            if (s.applied.Contains(key) || !Proc(a, h, int.MaxValue, true)) continue;
            s.applied.Add(key);
            Dot(a, t, h, V(a, h));
        }
        if (!first) return;
        GemReactions(a, GemTrigger.首击, t);
        if (!a.IsActive) return;
        float k = K(a);
        if (Proc(a, 策应)) foreach (var x in Others(a)) Give(a, x, 策应, Fx.Attack, V(a, 策应));
        if (Proc(a, 淬锋)) foreach (var x in Others(a)) Give(a, x, 淬锋, Fx.Crit, V(a, 淬锋));
        if (Proc(a, 弱点)) Give(a, t, 弱点, Fx.Vulnerable, V(a, 弱点));
        if (Proc(a, 噤声)) Give(a, t, 噤声, Fx.Silence, V(a, 噤声));
        if (Proc(a, 缠绕)) Give(a, t, 缠绕, Fx.Slow, V(a, 缠绕));
        if (Has(a, 嗜血)) Heal(a, a, Int(Mathf.Min(a.maxHealth * .1f, loss * .25f * k)));
        if (Has(a, 出鞘)) { while (s.sword > 0) { s.sword--; Extra(a, t, 45 * k); } }
        if (Has(a, 独斗)) { if (s.duel == t) Extra(a, t, 65 * k); s.duel = t; }
        if (Has(a, 狩猎信号)) Mark(a, t, 狩猎信号, 35 * k, 2);
        if (Has(a, 巨物猎手))
        {
            Mark(a, t, 巨物猎手, 45 * k);
            if (t.StartingHealth > a.StartingHealth) Extra(a, t, 55 * k);
        }
        if (Has(a, 屠龙印))
        {
            Extra(a, t, 65 * k);
            if (t.StartingHealth > a.StartingHealth) Extra(a, t, 35);
            Mark(a, t, 屠龙印, 40, 2);
        }
        if (Has(a, 顺风))
        {
            if (H(t).acted != Round)
            {
                Extra(a, t, 55 * k);
                foreach (var x in Pick(Allies(a).Where(x => H(x).acted != Round))) Give(a, x, 顺风, Fx.Speed, 3);
            }
            else Give(a, a, 顺风, Fx.Speed, 3);
        }
        if (Has(a, 嫩枝与刺))
        {
            var x = Low(a)[0];
            Give(a, x, 嫩枝与刺, Fx.Resist, 20); Give(a, x, 嫩枝与刺, Fx.Reflect, 75 * k);
        }
        if (Has(a, 群猎)) Mark(a, t, 群猎, 55 * k, 2);
        if (Has(a, 万兽奔行)) Mark(a, t, 万兽奔行, 55 * k, 3);
        if (Has(a, 连环刻印)) Mark(a, t, 连环刻印, 75 * k);
        if (Has(a, 永续刻印)) Mark(a, t, 永续刻印, 65 * k, 3);
        if (Has(a, 火花四溅))
        {
            var x = Pick(Row(a).Where(x => x != a), 1, x => -Power(x)).FirstOrDefault() ?? a;
            Give(a, x, 火花四溅, Fx.Bonus, 45 * k); Give(a, a, 火花四溅, Fx.Crit, 15);
        }
    }
}
