using UnityEngine;
using static TraitId;

public sealed partial class BattleActor
{
    internal CharacterTrait trait;
    internal bool luckUsed;
    internal int calmCredit;
    internal int ActiveChanceBonus => skillChanceBonus + trait.Bonus(灵感);
    internal float TypeReduction(bool magic) => Mathf.Clamp(
        (magic ? magicDamageReduction : physicalDamageReduction) + (trait.id == 坚韧 ? trait.Value : 0), 0, 100);

    private void ApplyTrait(GameCharacter source)
    {
        trait = source.trait;
        if (trait.id == None) return;
        float value = trait.Value;
        int points = Mathf.RoundToInt(value);
        int Scale(int basis) => Mathf.RoundToInt(basis * value / 100);
        switch (trait.id)
        {
            case 天生神力:
                if (attackType == AttackType.Magic) magicPower += Scale(source.magicPower);
                else attackPower += Scale(source.attackPower);
                break;
            case 强健:
                int hp = Scale(source.maxHealth);
                if (health > 0) health += hp;
                maxHealth += hp;
                unitMaxHealth = maxHealth;
                break;
            case 钢筋铁骨: physicalDefense += Scale(source.physicalDefense); break;
            case 魔力亲和: magicDefense += Scale(source.magicDefense); break;
            case 敏捷: speed += points; break;
            case 勇武: attackEfficiency += Scale(source.attackEfficiency); break;
            case 精准: criticalChance += points; break;
            case 残忍: criticalDamage += points; break;
            case 顽强: maxRecoveryRate += points; break;
            case 先锋: breakthroughEfficiency += Scale(source.breakthroughEfficiency); break;
            case 壁垒: guardEfficiency += Scale(source.guardEfficiency); break;
            case 斗志昂扬: BoostMorale(points); break;
            case 铁卫: shield += Scale(source.maxHealth); break;
        }
    }

    internal void BoostMorale(int points)
    {
        if (morale > 0) morale += points;
        maxMorale += points;
    }

    // 按百分之一点累积抵扣，避免每轮扣 2 点时小比例减免永远被取整掉。
    internal int MoraleCost(int amount)
    {
        if (trait.id != 冷静) return amount;
        calmCredit += amount * trait.Points;
        amount -= calmCredit / 100;
        calmCredit %= 100;
        return amount;
    }
}

public sealed partial class BattleSystem
{
    private void ApplyTeamTraits(BattleTeam team)
    {
        int rally = 0, command = 0, protection = 0;
        foreach (var a in actors)
        {
            if (a.team != team || !a.IsActive || !a.isCharacter) continue;
            rally = Mathf.Max(rally, a.trait.Bonus(领袖));
            command = Mathf.Max(command, a.trait.Bonus(统帅));
            protection = Mathf.Max(protection, a.trait.Bonus(庇护者));
        }
        foreach (var a in actors)
        {
            if (a.team != team || !a.IsActive) continue;
            a.BoostMorale(rally);
            if (a.isCharacter) continue;
            a.attackEfficiency += Mathf.RoundToInt(a.attackEfficiency * command / 100f);
            a.physicalDamageReduction = Mathf.Min(100, a.physicalDamageReduction + protection);
            a.magicDamageReduction = Mathf.Min(100, a.magicDamageReduction + protection);
        }
    }

    internal static int TraitDamage(BattleActor a, BattleActor t, int amount, int round, bool counter, bool transfer = false)
    {
        bool apply = !transfer && (a.trait.id switch
        {
            复仇心 => counter,
            迅猛 => round <= 2,
            善战 => round >= 3,
            狂战 => a.health < a.maxHealth * .5f,
            猎杀者 => t.health * 10L < t.maxHealth * 3L,
            巨人杀手 => !t.isCharacter,
            决斗者 => t.isCharacter,
            _ => false
        });
        float factor = apply ? 1 + a.trait.Value / 100 : 1;
        if (t.trait.id == 不屈 && t.health * 5L < t.maxHealth * 2L) factor *= 1 - t.trait.Value / 100;
        return Mathf.RoundToInt(amount * factor);
    }
}
