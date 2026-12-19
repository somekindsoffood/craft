using System.Collections.Generic;
using System.Linq;
using A = BattleActor;
using static HeroArt;

public sealed partial class BattleSystem
{
    private static bool HasGemActive(A a) =>
        a.gemSkills?.Exists(g => g.Ability.kind == HeroSkillKind.Active) == true;

    private bool MoraleMissing(A a) => Allies(a).Any(t => t.morale < t.maxMorale);
    private void RallyGems(A a, int amount)
    {
        foreach (var t in Pick(Allies(a).Where(t => t.morale < t.maxMorale), 2, t => t.morale))
            Cheer(t, amount);
    }

    private void TryGemActives(A a)
    {
        if (a.gemSkills == null) return;
        var s = H(a);
        foreach (var gem in a.gemSkills)
        {
            var d = gem.Ability;
            if (d.kind != HeroSkillKind.Active || s.ready.GetValueOrDefault(d.art) > Round) continue;
            if (!a.IsActive || !actors.Exists(t => t.team != a.team && t.IsActive)) break;
            if ((d.art == 归春 || d.art == 生息) && !Allies(a).Any(t => t.RecoverableHealth > 0)) continue;
            if (d.art == 星火 && !MoraleMissing(a)) continue;
            if (random.NextDouble() * 100 >= gem.Chance(a.morale, a.skillChanceBonus, NextActivePenalty(a))) continue;
            s.ready[d.art] = Round + 1 + d.Cooldown(a.activeCooldownReduction);
            Announce(a, d.art);
            CastGem(a, d.art, gem.value, gem.secondary);
        }
    }

    private void CastGem(A a, HeroArt h, int v, int extra)
    {
        switch (h)
        {
            case 日冕:
            case 焚日:
                var focus = Pick(Nearest(a), 1, Life)[0];
                HeroHit(a, focus, v, true);
                if (!a.IsActive || !focus.IsActive) break;
                if (h == 焚日) Dot(a, focus, h, extra, true);
                else if (Life(focus) < .5f) Extra(a, focus, extra);
                break;
            case 凝冰:
            case 冬幕:
            case 王命:
                foreach (var ally in Low(a, h == 王命 ? 3 : h == 冬幕 ? 2 : 1))
                {
                    Shield(a, ally, h, v);
                    if (h == 冬幕) Give(a, ally, h, Fx.Resist, extra);
                    if (h == 王命) Give(a, ally, h, Fx.Bonus, extra);
                }
                break;
            case 归春:
            case 生息:
                foreach (var ally in Hurt(a, h == 生息 ? 2 : 1, true))
                {
                    Mend(a, ally, v);
                    if (h == 生息) Cheer(ally, extra);
                }
                break;
            case 授勋: Shield(a, a, h, v); Add(a, extra); break;
            case 星火: RallyGems(a, v); break;
            case 幽光:
            case 吞光:
                HeroHit(a, Pick(Nearest(a))[0], v, true);
                if (a.IsActive && h == 吞光) Mend(a, a, extra);
                break;
            case 霜封:
            case 长眠:
                foreach (var target in Pick(Nearest(a), h == 长眠 ? 3 : 2))
                {
                    if (!a.IsActive) break;
                    HeroHit(a, target, v, true);
                    if (!a.IsActive || !target.IsActive) continue;
                    if (h == 霜封)
                    {
                        Give(a, target, h, Fx.Slow, extra);
                        Give(a, target, h, Fx.BlockHeal);
                    }
                    else
                    {
                        ApplyMoraleLoss(target, extra, "长眠");
                        if (target.morale < 60) Give(a, target, h, Fx.Fear, 40);
                    }
                }
                break;
            case 溯时: RewindGem(a, v, extra); break;
        }
    }

    // 按还需跳过的整轮选择一个技能。已行动者最早下轮施放，不能让溯时互相重置。
    private void RewindGem(A a, int shield, int reduction)
    {
        A target = null;
        HeroArt chosen = HeroArt.None;
        int longest = 0;
        foreach (var ally in Allies(a))
        {
            if (!ally.isCharacter) continue;
            var state = H(ally);
            foreach (var pair in state.ready)
            {
                int remaining = pair.Value - Round - (state.acted == Round ? 1 : 0);
                if (pair.Key == 溯时 || remaining <= longest) continue;
                target = ally;
                chosen = pair.Key;
                longest = remaining;
            }
        }
        if (target != null)
        {
            int delta = System.Math.Min(longest, reduction);
            H(target).ready[chosen] -= delta;
            Emit(BattleEventType.SkillTriggered, a, target,
                $"{ActorLabel(target)} 的「{chosen}」冷却缩短 {delta} 回合。", 0);
        }
        else target = Low(a)[0];
        Clean(target);
        Shield(a, target, 溯时, shield);
    }

    // counts 与其他英雄技能共用每轮重置点。没有有效目标时不消耗机会，失败也不重复投点。
    private void GemReactions(A a, GemTrigger trigger, A target = null)
    {
        if (a?.gemSkills == null || !a.IsActive || a.morale <= 0) return;
        var state = H(a);
        foreach (var gem in a.gemSkills)
        {
            if (!a.IsActive) break;
            var d = gem.Ability;
            var h = d.art;
            if (d.trigger != trigger || state.Count(h) > 0) continue;
            if ((trigger == GemTrigger.暴击 || trigger == GemTrigger.反击 || h == 梦魇) && target?.IsActive != true) continue;
            if (h == 甘露 && (Life(a) * 100 >= gem.secondary || a.RecoverableHealth <= 0)) continue;
            if (h == 振心 && !MoraleMissing(a)) continue;
            if (h == 月轮 && !Row(target).Any(x => x != target)) continue;
            if (h == 裂隙 && GetRowGuard(target.team, target.position) <= 0) continue;
            state.counts[h] = 1;
            if (random.NextDouble() * 100 >= gem.Chance(a.morale, a.skillChanceBonus)) continue;
            int v = gem.value;
            Announce(a, h);
            switch (h)
            {
                case 吻火:
                case 映月: Extra(a, target, v); break;
                case 霜衣: Shield(a, a, h, v); break;
                case 甘露: Mend(a, a, v); break;
                case 梦种:
                    Clean(a);
                    Shield(a, a, h, v);
                    Give(a, a, h, Fx.Hot, gem.secondary);
                    break;
                case 梦魇: ApplyMoraleLoss(target, v, "梦魇"); break;
                case 暮舞:
                    Extra(a, target, v);
                    if (a.IsActive) Give(a, target, h, Fx.Silence, gem.secondary);
                    break;
                case 振心: RallyGems(a, v); break;
                case 月轮: foreach (var x in Others(target)) Extra(a, x, v); break;
                case 潮返:
                    Extra(a, target, v);
                    foreach (var x in Others(target, 2)) Extra(a, x, gem.secondary);
                    break;
                case 裂隙: Cut(target, v); break;
            }
        }
    }
}
