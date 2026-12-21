using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using A = BattleActor;
using static HeroArt;

public sealed partial class BattleSystem
{
    private void HeroAction(A a)
    {
        var s = H(a);
        s.actions++;
        s.acted = Round;
        GemReactions(a, GemTrigger.低血);
        OnGuard(a);
        // 专属、随机、宝石按序独立判定。只有实际投点才会消耗「下次主动」减益。
        foreach (var skill in a.skills)
        {
            if (!a.IsActive || !actors.Exists(x => x.team != a.team && x.IsActive)) break;
            var d = HeroSkills.Find(skill.id);
            if (d == null || d.kind != HeroSkillKind.Active || s.ready.GetValueOrDefault(d.art) > Round) continue;
            var h = d.art;
            if (!ValidSupport(a, h)) continue;
            if (h == 合击令 && !Allies(a).Any(x => x != a)) continue;
            if (random.NextDouble() * 100 >= d.Chance(a.morale, NextActivePenalty(a), a.ActiveChanceBonus)) continue;
            s.ready[h] = Round + 1 + d.Cooldown(a.activeCooldownReduction);
            Announce(a, h);
            Cast(a, h);
        }
        TryGemActives(a);
    }

    private float NextActivePenalty(A a) => Mathf.Min(40, H(a).Sum(Fx.Silence, true));

    private bool ValidSupport(A a, HeroArt h)
    {
        bool CanHeal() => actors.Exists(x => x.team == a.team && x.RecoverableHealth > 0);
        switch (h)
        {
            case 四季轮转: return !H(a).spring || CanHeal();
            case 急救: case 萌生: case 回春: case 春回: return CanHeal();
            case 济众: case 祈愿: return CanHeal() || Allies(a).Any(Bad);
            case 生者之约: return CanHeal() || Allies(a).Any(x => Bad(x) || x.morale < x.maxMorale);
            case 抚慰: return CanHeal() || Allies(a).Any(x => x.morale < x.maxMorale || Life(x) < .5f);
            default: return true;
        }
    }

    private void ReduceCd(A a, HeroArt h)
    {
        var ready = H(a).ready;
        if (ready.TryGetValue(h, out int n)) ready[h] = Mathf.Max(Round + 1, n - 1);
    }

    private void Cast(A a, HeroArt h)
    {
        var s = H(a);
        float k = K(a);
        int v = V(a, h);
        A t;
        bool passed = false;
        A Main(float boost = 1)
        {
            var pool = new List<A>();
            passed = CollectTargetsInRange(a, pool, true, boost);
            return pool[random.Next(pool.Count)];
        }
        bool Hit(A x, float pct, bool force = false) => HeroHit(a, x, pct, true, force);
        void Buff(A x, Fx f, float value = 1, int uses = 1) => Give(a, x, h, f, value, uses);
        void Ward(A x, float pct) => Shield(a, x, h, pct);
        void Sweep(A primary, float p, params float[] splash)
        {
            var extra = Others(primary, splash.Length);
            Hit(primary, p);
            for (int i = 0; i < extra.Length; i++) Hit(extra[i], splash[i]);
        }
        void FrontCut(int pct) => Cut(Nearest(a).First(), pct);
        switch (h)
        {
            case 护阵: Ward(Low(a, 1, true)[0], v); Add(a, 40); break;
            case 援壁: foreach (var x in Low(a, 2, true)) Buff(x, Fx.Resist, v); break;
            case 奋击: Hit(Main(), k * v); break;
            case 连招: t = Main(); Hit(t, k * v); Hit(t, k * v); break;
            case 破阵: FrontCut(v); Hit(Main(), 75); break;
            case 奔雷: Hit(Main(), 135 * k); if (passed) Ward(a, 10); break;
            case 鼓舞:
                foreach (var x in Pick(Allies(a), 2, x => x.morale)) { Cheer(x, k * v); Buff(x, Fx.Attack, 15); }
                break;
            case 合击令:
                t = Main();
                foreach (var x in Pick(Allies(a).Where(x => x != a), 2, x => -Power(x))) Extra(x, t, v, a);
                break;
            case 奥术弹: t = Main(); Hit(t, v * k); Buff(t, Fx.Silence, 10); break;
            case 星落: case 双星: Sweep(Main(), k * v, k * v); break;
            case 急救: foreach (var x in Hurt(a)) Mend(a, x, v * k); break;
            case 济众:
                {
                    var targets = Hurt(a, 3, true);
                    foreach (var x in targets) Mend(a, x, 11 * k);
                    t = targets.FirstOrDefault() ?? Pick(Allies(a).Where(Bad), 1, Life).FirstOrDefault();
                    if (t != null) Clean(t);
                    break;
                }
            case 穿透: Sweep(Main(), v, 35); break;
            case 偷袭: s.dodgeCounter = true; Hit(Main(), v); break;
            case 劫取: t = Main(); Hit(t, 105); Cut(t, v * k, a); break;
            case 回春: foreach (var x in Hurt(a, 1, true)) { Mend(a, x, v * k); Buff(x, Fx.Speed, 2); } break;
            case 月露: foreach (var x in Low(a, 2)) { Ward(x, 14 * k); Clean(x); } break;
            case 扑击: t = Main(); bool bad = Bad(t); Hit(t, v * k); if (bad) Extra(a, t, 30); break;
            case 震吼:
                foreach (var x in Pick(Nearest(a), 3)) { ApplyMoraleLoss(x, Int(k * v), "震吼"); Buff(x, Fx.Fear, 15); }
                break;
            case 加固: t = Low(a)[0]; Ward(t, v * k); Buff(t, Fx.Resist, 15); break;
            case 重铸: foreach (var x in Low(a, 2, true)) { Ward(x, v); Buff(x, Fx.Bonus, 35); } break;
            case 震荡: t = Main(); Hit(t, v); Buff(t, Fx.CutGuard, 30); break;
            case 超载: Sweep(Main(), 150 * k, 50); break;
            case 奥术跃火:
            case 分流:
                {
                    t = Main();
                    var other = Others(t).FirstOrDefault();
                    Hit(t, h == 分流 ? 110 : 95 * k);
                    if (other != null) Hit(other, h == 分流 ? 70 : 65);
                    else if (h == 分流) Buff(t, Fx.Vulnerable, 25);
                    else Extra(a, t, 35);
                    break;
                }
            case 导引箭:
            case 林间路标:
            case 余烬引线:
                t = Main(); Hit(t, h == 导引箭 ? 80 : h == 林间路标 ? 100 : 135 * k);
                Mark(a, t, h, h == 导引箭 ? 65 : h == 林间路标 ? 25 : 85); break;
            case 骑盾冲阵: FrontCut(35); Hit(Main(), 135); if (passed) Ward(a, 15); break;
            case 抚慰:
            case 复苏短歌:
                t = Hurt(a, 1, h == 复苏短歌).FirstOrDefault() ??
                    Pick(Allies(a), 1, x => x.morale - x.maxMorale)[0];
                Mend(a, t, (h == 抚慰 ? 22 : 17) * k); Cheer(t, h == 抚慰 ? 12 : 10);
                if (h == 复苏短歌) Buff(t, Fx.Hot, 7);
                else if (Life(t) < .5f) Ward(t, 10);
                break;
            case 暗影步: t = Main(); Hit(t, 115); if (passed) Buff(t, Fx.Weaken, 35); s.dodgeCounter = true; break;
            case 集结号:
                Add(a, 100);
                foreach (var x in Low(a, 3, true)) { Cheer(x, 18); Buff(x, Fx.Bonus, 50); }
                break;
            case 贯阵: FrontCut(45); Hit(Main(), 155); if (passed) NextBreak(a, h, 60); break;
            case 三重焰: t = Main(); Sweep(t, 115 * k, 90, 80); Dot(a, t, h, 30); break;
            case 法力逆流:
                t = Pick(Nearest(a), 1, x => -x.breakthroughEfficiency)[0]; Hit(t, 140); Buff(t, Fx.Silence, 30);
                foreach (var art in s.learned.Keys)
                    if (!HeroSkills.Get(art).Signature && HeroSkills.Get(art).kind == HeroSkillKind.Active) ReduceCd(a, art);
                break;
            case 祈愿:
            case 生者之约:
                {
                    bool rescue = h == 生者之约;
                    var first = rescue ? Hurt(a, 1, false, true).FirstOrDefault() : null;
                    var targets = new List<A>();
                    if (first != null) targets.Add(first);
                    targets.AddRange(Hurt(a, (rescue ? 3 : 2) - targets.Count, false, false, first));
                    targets.AddRange(Pick(Allies(a).Where(x => !targets.Contains(x) && (Bad(x) || rescue)), (rescue ? 3 : 2) - targets.Count, Life));
                    foreach (var x in targets)
                    {
                        int before = x.WoundedCount;
                        Mend(a, x, rescue ? (x == targets[0] ? 35 * k : 20) : 23 * k);
                        Clean(x);
                        if (rescue || before > x.WoundedCount) Cheer(x, rescue ? 15 : 12);
                    }
                    break;
                }
            case 窃机:
            case 偷天:
                {
                    t = Main();
                    var boon = H(t).effects.Find(e => !e.Debuff && e.type != Fx.Charge && e.type != Fx.Link && e.type != Fx.Moon);
                    var parts = boon == null ? Array.Empty<Effect>() : H(t).effects.Where(e => !e.Debuff && e.art == boon.art).ToArray();
                    Hit(t, h == 窃机 ? 125 : 165 * k);
                    if (h == 窃机)
                    {
                        if (boon == null) Cut(t, 20, a);
                        else foreach (var part in parts) { RemoveEffect(t, part); CopyBoon(a, a, part); }
                    }
                    else
                    {
                        Cut(t, 30, a);
                        foreach (var x in Low(a, 2, true)) if (boon == null) Ward(x, 12); else foreach (var part in parts) CopyBoon(a, x, part);
                    }
                    break;
                }
            case 无声终结:
            case 收魂:
                t = Main();
                bool execute = Life(t) < .4f;
                Hit(t, k * (h == 收魂 ? (execute ? 270 : 145) : (execute ? 235 : 125)));
                if (execute && h == 无声终结) Buff(t, Fx.BlockHeal);
                if (!t.IsAlive)
                {
                    if (h == 无声终结) Cheer(a, 15);
                    else { foreach (var x in Pick(Row(t), 1, Life)) Extra(a, x, 120); ReduceCd(a, h); }
                }
                break;
            case 全军齐步:
                foreach (var row in Allies(a).GroupBy(x => x.position))
                { t = Pick(row, 1, x => -Power(x))[0]; Cheer(t, 24); Buff(t, Fx.Bonus, 70 * k); }
                Add(a, 150); break;
            case 誓约冲锋:
                FrontCut(50); Hit(Main(), 175 * k);
                foreach (var x in Hurt(a, 2, true)) { Mend(a, x, 15); if (passed) Ward(x, 10); }
                break;
            case 龙翼掩护:
                Sweep(Main(), 175 * k, 100, 80); Ward(a, 15);
                foreach (var x in Pick(Row(a).Where(x => x != a), 1, Life)) Ward(x, 15);
                break;
            case 燎原:
            case 震雷:
            case 兽潮:
            case 连环爆燃:
            case 长风无阻:
                {
                    t = Main(h == 长风无阻 ? 2 : 1);
                    int i = 0;
                    bool early = false;
                    foreach (var x in new[] { t }.Concat(Others(t, 2)))
                    {
                        bool armor = H(x).Any(Fx.Armor), debuff = Bad(x);
                        float power = h switch
                        {
                            燎原 => i == 0 ? 135 * k : i == 1 ? 110 : 105,
                            震雷 => i == 0 ? 175 * k : 80,
                            兽潮 => i == 0 ? 160 * k : 90,
                            长风无阻 => i == 0 ? 170 * k : 85,
                            _ => 95 * k
                        };
                        early |= H(x).acted != Round;
                        Hit(x, power);
                        if (h == 燎原) Dot(a, x, h, 35, true);
                        if (h == 震雷) { Buff(x, Fx.Armor, 25); if (armor) Extra(a, x, 55); }
                        if (h == 兽潮 && debuff) Extra(a, x, 55);
                        if (h == 连环爆燃) Mark(a, x, h, 90);
                        i++;
                    }
                    if (h == 长风无阻 && early) ReduceCd(a, h);
                    break;
                }
            case 禁魔回响:
                int suppressed = 0;
                foreach (var x in Pick(Nearest(a), 2))
                {
                    Hit(x, 125);
                    if (!x.IsActive || (!HasGemActive(x) && !H(x).learned.Keys.Any(z => HeroSkills.Get(z).kind == HeroSkillKind.Active))) continue;
                    if (H(x).Sum(Fx.Silence) < 40) Ward(a, 8 * (++suppressed));
                    Buff(x, Fx.Silence, 35);
                }
                break;
            case 晨星裁决:
                int healed = Hurt(a, 2).Count(x => Mend(a, x, 18) > 0);
                t = Main(); Hit(t, 140 * k); for (int i = 0; i < healed; i++) Extra(a, t, 40);
                break;
            case 回旋舞: t = Main(); Sweep(t, 110 * k, 65); if (H(t).acted != Round) Buff(a, Fx.Resist, 35); break;
            case 林兽呼应:
            case 野性化身:
                t = Main(); bool sick = Bad(t); Hit(t, h == 林兽呼应 ? 105 : 155);
                if (h == 林兽呼应) { Extra(a, t, 65); if (sick) Ward(a, 10); }
                else { Buff(a, Fx.Bonus, 45, 2); if (sick) Mend(a, a, 8); }
                break;
            case 四季轮转:
                var injured = Hurt(a, 2);
                if (!s.autumn && injured.Length > 0) { foreach (var x in injured) Mend(a, x, 14); s.autumn = true; s.spring = false; }
                else { t = Main(); Hit(t, 150); Buff(t, Fx.Slow, 4); s.autumn = false; s.spring = true; }
                break;
            case 双月连舞: t = Main(); bool crit = Hit(t, 80 * k); if (Hit(t, 80 * k, crit)) Ward(a, 10); break;
            case 林间穿行:
                t = Main(1.8f); Hit(t, 135);
                if (passed) { foreach (var x in Others(a)) Buff(x, Fx.Speed, 4); } else Cut(t, 20);
                break;
            case 逆风连矢: t = Main(); Hit(t, 110 * k); Buff(t, Fx.Slow, 3); if (a.RoundSpeed > t.RoundSpeed) Extra(a, t, 90); break;
            case 月轮突袭: t = Main(); Hit(t, 160); if (passed) { Buff(t, Fx.CutAttack); Buff(t, Fx.Slow, 4); } break;
            case 入梦:
            case 梦醒:
                if (h == 入梦) foreach (var x in Hurt(a, 1, true)) Mend(a, x, 22);
                else Buff(a, Fx.Retry);
                foreach (var x in Pick(Nearest(a), h == 入梦 ? 1 : 2, x => -x.RoundSpeed))
                { if (h == 入梦) Buff(x, Fx.Silence, 25); else Hit(x, 110); Buff(x, Fx.Blind); }
                break;
            case 萌生:
            case 春回:
                foreach (var x in Hurt(a, 3))
                {
                    int actual = Mend(a, x, (h == 萌生 ? 14 : 18) * k);
                    Buff(x, Fx.Hot, h == 萌生 ? 8 : 10);
                    if (h == 萌生 && Life(x) < .5f) Ward(x, 6);
                    if (h == 春回 && actual > 0) { Clean(x); Cheer(x, 10); H(x).Get(Fx.Hot, h).triggered = true; }
                }
                break;
            case 缠枝:
            case 棘冠:
                foreach (var x in Pick(Nearest(a), h == 缠枝 ? 2 : 3))
                {
                    Hit(x, h == 缠枝 ? 95 : 100); Buff(x, Fx.CutGuard, 50);
                    if (h == 棘冠) Buff(x, Fx.Thorn, 55);
                    else if (H(x).acted != Round) Buff(x, Fx.Slow, 3);
                }
                break;
            case 月华落刃:
                t = Main();
                int count = 0;
                for (int i = 0; i < 2; i++)
                    if (Hit(t, 105 * k))
                    {
                        var other = Others(t).FirstOrDefault();
                        if (other != null) Extra(a, other, 55); else Ward(a, 10 * (++count));
                    }
                break;
            case 净白疾驰:
                foreach (var x in Pick(Allies(a).Where(Bad), 2, Life)) Clean(x);
                Hit(Main(2), 170); if (passed) foreach (var x in Hurt(a, 2, true)) Mend(a, x, 16);
                break;
            case 银月回锋:
                t = Main(); Hit(t, 180 * k);
                if (a.IsActive) Give(a, a, h, Fx.Moon, 95).members = new List<A> { t };
                break;
            case 千枝同生:
                foreach (var x in Low(a, 3, true)) { Ward(x, 15 * k); Buff(x, Fx.Link); }
                break;
            case 战地淬火: Buff(Pick(Row(a), 1, x => -Power(x))[0], Fx.Bonus, 35 * k, 2); Ward(a, 10); break;
            case 过载试作:
            case 魔导分流:
                t = Main(); bool shielded = t.TotalShield > 0;
                if (h == 过载试作)
                { HeroHit(a, t, 120, true, false, shielded); if (!shielded) Buff(t, Fx.Slow, 2); }
                else { Hit(t, 125); if (shielded) Extra(a, t, 70); else if (a.IsActive) Ward(Low(a, 1, true)[0], 15); }
                break;
            case 回炉:
            case 秘钢复锻:
            case 不灭秘钢:
            case 神甲合拢:
                foreach (var x in Low(a, h == 神甲合拢 ? 3 : 2, h == 神甲合拢))
                {
                    if (h == 回炉 && x.TotalShield > 0) Buff(x, Fx.Defense, 20);
                    if (h == 神甲合拢) Buff(x, Fx.AntiCrit);
                    Ward(x, k * (h == 回炉 ? 12 : h == 不灭秘钢 ? 22 : 18));
                }
                break;
            case 护符回路: t = Low(a)[0]; Buff(t, Fx.Resist, 35); Buff(t, Fx.Reflect, 80); break;
            case 烈酒上涌: Cheer(a, 25); Hit(Main(), 140 * k); if (Life(a) < .5f) Ward(a, 20); break;
            case 裂甲连击:
                t = Main(); bool cracked = H(t).Any(Fx.Armor);
                Hit(t, 75); Buff(t, Fx.Armor, 25); Hit(t, 100 * k + (cracked ? 45 : 0)); break;
            case 封印刻痕:
            case 共振铭文:
                var group = Low(a, h == 封印刻痕 ? 2 : 3).ToList();
                foreach (var x in group) Give(a, x, h, Fx.Seal, h == 封印刻痕 ? 55 : 50).members = group;
                if (h == 封印刻痕) Ward(a, 12);
                break;
            case 名匠点火:
            case 传世之作:
                foreach (var x in Pick(Allies(a), 2, x => -Power(x)))
                { Buff(x, Fx.Bonus, h == 名匠点火 ? 35 : 45, 2); if (h == 名匠点火) Buff(x, Fx.Crit, 20); }
                break;
            case 以太转换:
                t = Main(); int lost = 0;
                foreach (var x in new[] { t }.Concat(Others(t))) { int hp = x.health; Hit(x, 145 * k); lost += hp - x.health; }
                if (a.IsActive) { var x = Low(a)[0]; Shield(a, x, h, 0, Mathf.Min(Amount(a, x, 25), Int(lost * .35f))); }
                break;
            default: throw new InvalidOperationException("未注册主动技能 " + h);
        }
    }
}
