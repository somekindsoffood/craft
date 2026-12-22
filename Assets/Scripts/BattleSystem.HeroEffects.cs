using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using A = BattleActor;
using static HeroArt;

public sealed partial class BattleSystem
{
    private void RemoveEffect(A t, Effect e)
    {
        if (H(t).effects.Remove(e) && e.layers != null) t.SkillShield -= e.layers.Sum();
    }
    private void CopyBoon(A a, A t, Effect e)
    {
        if (!t.IsActive) return;
        if (e.layers != null) Shield(a, t, e.art, 0, e.layers.Sum());
        else
        {
            var copy = Give(a, t, e.art, e.type, e.value, e.uses);
            copy.members = e.members;
            copy.triggered = e.triggered;
        }
    }
    private void OnCollapse(A t, bool routed)
    {
        H(t).effects.Clear();
        t.SkillShield = 0;
        foreach (var p in Allies(t))
        {
            if (!routed && p.position == t.position && Proc(p, 补位)) Add(p, 90 * K(p));
            if (routed && Proc(p, 整队))
                foreach (var x in Pick(Allies(p).Where(x => x != p), 3, x => x.morale)) Cheer(x, 16 * K(p));
        }
    }

    private void StartEffects(A t)
    {
        foreach (var e in H(t).effects.ToArray())
        {
            if (!t.IsActive || !H(t).effects.Contains(e)) continue;
            switch (e.type)
            {
                case Fx.Burn:
                case Fx.Poison:
                    if (--e.uses <= 0) RemoveEffect(t, e);
                    Deal(e.owner, t, Int(e.value), e.art.ToString(), false);
                    break;
                case Fx.Hot:
                    RemoveEffect(t, e);
                    if (Mend(e.owner, t, e.value) > 0 && e.art == 春回 && !e.triggered) { Clean(t); Cheer(t, 10); }
                    break;
                case Fx.Retry:
                    RemoveEffect(t, e);
                    foreach (var x in Hurt(t, 2)) Mend(t, x, 15);
                    break;
                case Fx.Moon:
                    RemoveEffect(t, e);
                    if (e.members[0].IsActive) Extra(t, e.members[0], 95);
                    else Shield(t, t, e.art, 20);
                    break;
            }
        }
    }
    private void EndEffects(A a)
    {
        var s = H(a);
        if (Proc(a, 守势反击)) Give(a, a, 守势反击, Fx.Stance);
        if (Has(a, 包扎))
            foreach (var x in Hurt(a, 1, false, true)) if (Proc(a, 包扎)) Mend(a, x, V(a, 包扎));
        s.effects.RemoveAll(e => e.actionEnd > 0 && e.actionEnd <= s.actions);
    }
    private void ExpireEffects()
    {
        foreach (var a in actors)
            if (Has(a, 曙光) && H(a).Count(曙光) == 0)
            {
                H(a).counts[曙光] = 1;
                foreach (var x in Hurt(a)) Mend(a, x, 10 * K(a));
            }
        foreach (var t in actors)
            foreach (var e in H(t).effects.ToArray())
                if (e.end <= Round)
                {
                    RemoveEffect(t, e);
                    if (e.art == 连环爆燃) Extra(e.owner, t, 45);
                }
    }
    private bool sharingHeal;
    private void HealingEffects(A t, int actual)
    {
        if (sharingHeal) return;
        sharingHeal = true;
        try
        {
            foreach (var a in Allies(t))
            {
                if (Proc(a, 安抚)) Cheer(t, V(a, 安抚) * K(a));
                if (a != t && a.position == t.position && Proc(a, 共生)) Heal(a, a, Int(actual * V(a, 共生) * K(a) / 100));
                if (Proc(a, 曙光))
                {
                    Shield(a, t, 曙光, 12 * K(a));
                    foreach (var x in Pick(Nearest(a), 1, x => -Power(x))) Extra(a, x, 75);
                }
            }
            var owner = H(t).Get(Fx.Link, 千枝同生)?.owner;
            if (owner != null && Proc(owner, 千枝同生))
                foreach (var x in Allies(t))
                    if (x != t && H(x).Get(Fx.Link, 千枝同生)?.owner == owner) Heal(owner, x, Int(actual * .35f));
        }
        finally { sharingHeal = false; }
    }
    private int SkillBase(A a, A t, float percent, bool crit, bool force, out bool critical)
    {
        float scale = Mathf.Max(0, a.EffectiveAttackEfficiency - H(a).Sum(Fx.Weaken)) * percent / 10000;
        return CalculateDamage(a, t, scale, out critical, true, 0, true, crit, force);
    }
    private void Dot(A a, A t, HeroArt h, float pct, bool settle = false)
    {
        if (!t.IsActive) return;
        var type = h == 淬毒 ? Fx.Poison : Fx.Burn;
        var old = H(t).effects.Find(x => x.type == type);
        int ticks = h == 淬毒 ? 3 : 2;
        int damage = SkillBase(a, t, pct, false, false, out _);
        if (old != null)
        {
            RemoveEffect(t, old);
            if (settle)
            {
                for (int i = 0; i < old.uses && t.IsActive; i++) Deal(old.owner, t, Int(old.value), "灼烧", false);
            }
            else if (old.value > damage) { damage = Int(old.value); h = old.art; a = old.owner; }
        }
        Give(a, t, h, type, damage, ticks, ticks);
    }
    private void Extra(A a, A t, float pct, A owner = null)
    {
        if (!a.IsActive || !t.IsActive || pct <= 0) return;
        int damage = SkillBase(a, t, pct, false, false, out _);
        if (owner != null && owner != a)
            damage = Mathf.Min(damage, SkillBase(owner, t, 150, false, false, out _));
        Deal(a, t, damage, "追加", false, attack: true);
    }
    private bool HeroHit(A a, A t, float pct, bool direct, bool force = false, bool overload = false)
    {
        if (!a.IsActive || !t.IsActive) return false;
        pct *= 1 + H(a).Sum(Fx.Charge, true) / 100;
        int damage = SkillBase(a, t, pct, direct, force, out bool crit);
        if (overload) damage += Mathf.Min(damage / 2, t.TotalShield / 3);
        Deal(a, t, damage, crit ? "主动暴击" : "主动", direct, attack: true);
        CriticalEffects(a, t, crit, true);
        return crit;
    }
    private void Deal(A a, A t, int damage, string label, bool direct, bool transfer = false, bool attack = false)
    {
        if (!t.IsActive || damage <= 0) return;
        int hp = t.health, shields = t.TotalShield;
        damage = TraitDamage(a, t, damage, Round, false, transfer);
        if (!transfer) damage = Protect(a, t, damage, false, direct);
        if (damage > 0 && attack) WearGuard(a, t);
        string stack = t.TakeDamage(damage, random, out int absorbed);
        ApplyMoraleLoss(t, CalculateMoraleLoss(t, Mathf.Min(damage, t.maxHealth)), label);
        Emit(BattleEventType.SkillTriggered, a, t,
            $"{ActorLabel(a)} 的{label}伤害命中 {ActorLabel(t)}，造成 {damage} 点伤害，护盾吸收 {absorbed} 点{stack}。", damage);
        if (!t.IsAlive) HandleDefeat(t, a);
        AfterDamage(a, t, hp, shields, direct);
    }
    private void AfterDamage(A a, A t, int hp, int shields, bool direct)
    {
        if (!t.IsActive) return;
        bool wasHit = hp > t.health || shields > t.TotalShield;
        bool crossedHalf = hp * 2 > t.maxHealth && t.health * 2 <= t.maxHealth;
        var s = H(t);
        if (shields > 0 && t.TotalShield == 0 || crossedHalf)
            foreach (var p in Row(t)) if (Proc(p, 余温)) Cheer(p, V(p, 余温) * K(p));
        foreach (var e in s.effects.ToArray())
        {
            if (e.layers == null || e.layers.Any(x => x > 0)) continue;
            RemoveEffect(t, e);
            if (e.art == 秘钢复锻) { Cheer(t, 12); t.ActiveGuard += Int(Guard(e.owner) * .5f); }
            if (e.art == 不灭秘钢 && !e.triggered)
            {
                Shield(e.owner, t, e.art, 0, Int(e.value / 2));
                var next = s.Get(Fx.Shield, e.art);
                if (next != null) next.triggered = true;
                Give(e.owner, t, e.art, Fx.Defense, 25);
            }
            if (e.art == 枝冠庇护 && Proc(e.owner, 枝冠庇护, 2)) Mend(e.owner, t, 10);
        }
        Rage(t);
        if (!direct) return;
        if (wasHit)
        {
            GemReactions(t, GemTrigger.受击);
            if (crossedHalf)
                GemReactions(t, GemTrigger.危急);
        }
        if (Has(t, 山心不动)) s.mountain = Mathf.Min(3, s.mountain + 1);
        if (s.hits == 1) Steam(t, false);
        if (s.hits == 2 && Has(t, 岩脊)) { Add(t, 80); Extra(t, a, 60); }
        foreach (var e in s.effects.Where(e => e.type == Fx.Reflect).ToArray())
        {
            RemoveEffect(t, e);
            Extra(e.owner, a, e.value);
            if (e.art == 护符回路 && Life(t) < .5f) Mend(e.owner, t, 8);
        }
    }
    private void Rage(A a)
    {
        var s = H(a);
        if (!s.Has(战意沸腾) && !s.Has(沸血战歌)) return;
        int layers = Mathf.Min(3, (a.maxHealth - a.health) * 5 / a.maxHealth);
        while (s.stacks.Count > layers) s.stacks.RemoveAt(s.stacks.Count - 1);
        while (s.stacks.Count < layers) s.stacks.Add(K(a) * (s.Has(沸血战歌) ? 15 : 12));
        if (s.Has(沸血战歌) && Life(a) < .3f && !s.saved)
        {
            s.saved = true;
            Shield(a, a, 沸血战歌, 25); Cheer(a, 25);
        }
    }

    // 普攻与主动可以引发受击反应。转移、持续与追加伤害不递归引发反扑。
    private int Protect(A a, A t, int damage, bool normal, bool direct)
    {
        var s = H(t);
        // 追加或持续伤害只结算伤害倍率，不触发也不消耗会反扑的受击效果。
        float resist = 0;
        foreach (var e in s.effects.Where(e => e.type == Fx.Resist).ToArray())
        {
            if (!direct && (s.Get(Fx.Reflect, e.art) != null || s.Get(Fx.Binding, e.art) != null)) continue;
            resist += e.value;
            RemoveEffect(t, e);
        }
        float vulnerability = s.Sum(Fx.Vulnerable, true);
        if (Has(t, 肩并肩)) resist += Mathf.Min(24, 8 * (Row(t).Count() - 1));
        if (direct)
        {
            s.hits++;
            if (s.hits <= 2)
            {
                if (Has(t, 岩脊)) resist += 25 * K(t);
                if (Has(t, 山心不动)) resist += 35;
            }
            if (Proc(t, 铁靴)) { resist += 25; Give(t, a, 铁靴, Fx.CutBreak, 40); }
            var guard = H(a).protector;
            H(a).protector = null;
            if (guard != null && guard.IsActive)
            {
                Deal(a, guard, Int(damage * .5f * .35f), "代承", false, true);
                damage = Int(damage * .5f);
            }
            foreach (var p in Row(t))
            {
                if (p != t && Life(t) < .6f && Proc(p, 巨兽护行))
                {
                    Deal(a, p, Int(damage * .2f), "代承", false, true);
                    damage = Int(damage * .6f);
                    if (p.IsActive) Give(p, t, 巨兽护行, Fx.Reflect, 85 * K(p));
                }
                if (normal && Proc(p, 铁壁相接, 2))
                {
                    resist += 35 * K(p);
                    if (H(a).blocked && !H(p).saved)
                    {
                        H(p).saved = true;
                        foreach (var x in Low(p, 3, true)) Shield(p, x, 铁壁相接, 8);
                    }
                }
            }
        }
        if (normal)
        {
            if (Proc(t, 撑盾)) resist += V(t, 撑盾);
            if (Proc(t, 出鞘)) { resist += 25; s.sword = Mathf.Min(2, s.sword + 1); }
            if (s.lastStance != Round && s.Sum(Fx.Stance, true) > 0)
            {
                s.lastStance = Round;
                resist += 30;
                Give(t, t, 守势反击, Fx.Reflect, 65 * K(t));
            }
            if (Proc(t, 叶刃))
            {
                resist += 25 * K(t);
                if (s.acted == Round) Give(t, t, 叶刃, Fx.Reflect, 60);
                else Give(t, t, 叶刃, Fx.Speed, 3);
            }
            if (Proc(t, 磐石))
            {
                resist += 30 * K(t);
                if (t.ActiveGuard > 0)
                    Give(t, t, 磐石, Fx.Counter, 60);
                else Shield(t, t, 磐石, 10);
            }
        }
        if (direct && s.Sum(Fx.Binding, true) > 0) Give(t, a, 树皮守势, Fx.Slow, 3);
        return Mathf.CeilToInt(damage * (1 + vulnerability / 100) * (1 - Mathf.Min(60, resist) / 100));
    }
}
