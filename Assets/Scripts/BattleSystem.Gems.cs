using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using A = BattleActor;
using static HeroArt;

public sealed partial class BattleActor
{
    // 以四次行动估算一场遭遇。只读取入场已合并的技能，不投骰、不改变冷却或实际战斗属性。
    private void EstimateGemContribution(int strikes, float attacks, ref float damage, ref float effectiveHealth)
    {
        const float turns=4f;
        float offense=0, protection=0, recovery=0;
        float crit=Mathf.Clamp01(criticalChance/100f);
        float critMultiplier=1+crit*Mathf.Max(0,criticalDamage-100)/100f;
        float counterOdds=Mathf.Clamp01(.25f*(meleeCounterRemaining+rangedCounterRemaining));
        float critOdds=1-Mathf.Pow(1-crit,Mathf.Max(0,strikes)*Mathf.Max(1,attackTargetCount)+counterOdds);
        foreach(var gem in gemSkills)
        {
            var d=gem.Ability;
            float v=gem.value/100f, s=gem.secondary/100f;
            if(d.trigger==GemTrigger.属性)
            {
                // 其他属性已在入场快照计入。原有面板公式没有守护和突破项。
                if(d.art==坚垒) protection+=v*.18f;
                if(d.art==破界) offense+=v*.25f;
                continue;
            }
            bool active=d.trigger==GemTrigger.主动;
            float p=gem.Chance(morale,active?ActiveChanceBonus:skillChanceBonus)/100f;
            float frequency=d.trigger switch
            {
                GemTrigger.主动=>p/(1+p*d.Cooldown(activeCooldownReduction)),
                GemTrigger.暴击=>p*critOdds,
                GemTrigger.反击=>p*counterOdds,
                GemTrigger.受击=>p*.75f,
                GemTrigger.击杀=>p*.25f,
                GemTrigger.危急=>p*.7f/turns,
                GemTrigger.低血=>p*s*.75f,
                GemTrigger.首击=>strikes>0?p:0f,
                _=>0f
            };
            // 直接命中的倍率折成每次行动的普攻当量。追加伤害与持续伤害不能暴击。
            float hit=frequency*v, proc=frequency/critMultiplier;
            float uses=turns*frequency;
            switch(d.art)
            {
                case 幽光: offense+=hit; break;
                case 日冕: offense+=hit+proc*s*.5f; break;
                case 焚日: offense+=hit+proc*s*1.5f; break;
                case 霜封: offense+=1.5f*hit; protection+=uses*(.02f+s*.5f); break;
                case 长眠: offense+=1.8f*hit; protection+=uses*s*.4f; break;
                case 吞光: offense+=hit; recovery+=uses*s*.7f; break;
                case 吻火: case 映月: offense+=proc*v; break;
                case 暮舞: offense+=proc*v; protection+=uses*s*.25f; break;
                case 月轮: offense+=proc*v*.5f; break;
                case 潮返: offense+=proc*(v+s); break;
                case 裂隙: offense+=frequency*v*.2f; break;
                case 梦魇: protection+=uses*v*.25f; break;
                case 振心: case 星火: protection+=uses*v*.3f; break;
                case 霜衣: case 凝冰: protection+=uses*v*.8f; break;
                case 冬幕: protection+=uses*1.5f*(v*.8f+s*.25f); break;
                case 授勋: protection+=uses*(v+s*guardEfficiency/Mathf.Max(1,maxHealth))*.8f; break;
                case 王命: protection+=uses*v*1.8f; offense+=proc*s*1.8f; break;
                case 溯时: protection+=uses*(v*.8f+.03f); offense+=frequency*gem.secondary*.08f; break;
                case 归春: recovery+=uses*v*.7f; break;
                case 甘露: recovery+=uses*v; break;
                case 生息: recovery+=uses*v*1.05f; protection+=uses*s*.3f; break;
                case 梦种: protection+=uses*(v+.03f); recovery+=uses*s*.8f; break;
            }
        }
        damage*=1+offense/Mathf.Max(1,attacks);
        effectiveHealth+=health*(protection+Mathf.Min(recovery,maxRecoveryRate/100f));
    }
}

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
            if (random.NextDouble() * 100 >= gem.Chance(a.morale, a.ActiveChanceBonus, NextActivePenalty(a))) continue;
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
            if (h == 裂隙 && target.ActiveGuard <= 0) continue;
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
                    Extra(a, target, gem.secondary);
                    break;
                case 裂隙: Cut(target, v); break;
            }
        }
    }
}
