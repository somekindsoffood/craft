using System.Collections.Generic;
using UnityEngine;

public enum GemTrigger { 属性, 主动, 首击, 暴击, 反击, 击杀, 受击, 低血, 危急 }

/// <summary>配置按 gem_1 至 gem_35 排列。@ 表示主效果，# 表示副效果。</summary>
public sealed class GemAbility
{
    public readonly HeroArt art;
    public readonly GemTrigger trigger;
    public readonly EquipmentCombatStatType stat, secondaryStat;
    public readonly int min, max, chance, maxChance, cooldown, secondaryMin, secondaryMax;
    readonly string effect;
    public HeroSkillKind kind => trigger == GemTrigger.属性 ? HeroSkillKind.Attribute :
        trigger == GemTrigger.主动 ? HeroSkillKind.Active : HeroSkillKind.Reactive;

    GemAbility(HeroArt art, int min, int max, string effect, EquipmentCombatStatType stat,
        int secondaryMin = 0, int secondaryMax = 0, EquipmentCombatStatType secondaryStat = default)
        : this(art, min, max, effect, GemTrigger.属性, 0, 0, 0, secondaryMin, secondaryMax)
    {
        this.stat = stat;
        this.secondaryStat = secondaryStat;
    }

    GemAbility(HeroArt art, int min, int max, string effect, GemTrigger trigger, int chance,
        int maxChance, int cooldown, int secondaryMin = 0, int secondaryMax = 0)
    {
        this.art = art;
        this.trigger = trigger;
        this.min = min;
        this.max = max;
        this.effect = effect;
        this.chance = chance;
        this.maxChance = maxChance;
        this.cooldown = cooldown;
        this.secondaryMin = secondaryMin;
        this.secondaryMax = secondaryMax;
    }

    static readonly GemAbility[] catalog =
    {
        new(HeroArt.炽刃, 3, 5, "物攻+@", EquipmentCombatStatType.AttackPower), // 余烬
        new(HeroArt.吻火, 38, 70, "追加@%伤害", GemTrigger.暴击, 40, 60, 0), // 绯红之吻
        new(HeroArt.绽焰, 6, 12, "攻击效率+@%", EquipmentCombatStatType.AttackEfficiency), // 玫瑰葬礼
        new(HeroArt.日冕, 75, 130, "前排生命比例最低者受@%伤害，低于半血再追加#%", GemTrigger.主动, 30, 45, 1, 15, 35), // 落日加冕
        new(HeroArt.焚日, 100, 165, "前排生命比例最低者受@%伤害，结清灼烧后重燃，每次#%，持续两次行动", GemTrigger.主动, 30, 45, 2, 18, 36), // 太阳的最后一滴血
        new(HeroArt.霜衣, 4, 7, "自身获得@%护盾", GemTrigger.受击, 35, 50, 0), // 初雪
        new(HeroArt.凝冰, 7, 12, "生命比例最低的友军获得@%护盾", GemTrigger.主动, 35, 50, 1), // 冰川之泪
        new(HeroArt.冰墙, 12, 32, "初始护盾增加@点及生命上限的#%", EquipmentCombatStatType.Shield,
            3, 7, EquipmentCombatStatType.ShieldPercent), // 冬日回廊
        new(HeroArt.冬幕, 7, 14, "生命比例最低的两名友军各获@%护盾，下次受伤减免#%", GemTrigger.主动, 32, 47, 1, 8, 18), // 寂静王庭
        new(HeroArt.霜封, 60, 105, "前排最多两人各受@%伤害，下轮减速#点并阻断下一次治疗", GemTrigger.主动, 35, 50, 2, 3, 7), // 永冬女王的叹息
        new(HeroArt.萌芽, 16, 32, "生命上限+@", EquipmentCombatStatType.Health), // 新芽
        new(HeroArt.甘露, 6, 11, "行动时自身生命低于#%则恢复@%生命", GemTrigger.低血, 45, 70, 0, 40, 65), // 林间晨露
        new(HeroArt.归春, 6, 11, "治疗生命比例最低的伤员@%生命", GemTrigger.主动, 32, 48, 1), // 翡翠摇篮
        new(HeroArt.生息, 8, 15, "治疗最多两名伤员各@%生命并恢复#士气", GemTrigger.主动, 35, 50, 1, 4, 10), // 万物颂歌
        new(HeroArt.梦种, 12, 24, "自身直接受击降至半血或以下，净化一项并获@%护盾，下次行动开始恢复#%生命", GemTrigger.危急, 55, 85, 0, 8, 16), // 世界树的第一场梦
        new(HeroArt.幽光, 40, 70, "随机前排单体受@%伤害", GemTrigger.主动, 32, 47, 0), // 薄暮
        new(HeroArt.梦魇, 5, 10, "目标士气−@", GemTrigger.首击, 35, 50, 0), // 紫罗兰之夜
        new(HeroArt.暗妆, 5, 12, "暴击伤害+@%", EquipmentCombatStatType.CriticalDamage), // 无声假面
        new(HeroArt.暮舞, 30, 60, "追加@%伤害，目标下次主动概率降低#个百分点", GemTrigger.暴击, 40, 60, 0, 10, 22), // 黄昏舞会
        new(HeroArt.长眠, 40, 75, "前排最多三人各受@%伤害并削减#士气，士气低于60者下次普攻伤害倍率降低40个百分点", GemTrigger.主动, 30, 45, 2, 6, 14), // 众神沉睡的黄昏
        new(HeroArt.晨铠, 3, 5, "物防+@", EquipmentCombatStatType.PhysicalDefense), // 晨曦
        new(HeroArt.振心, 9, 17, "士气未满的友军中最低的两名各恢复@士气", GemTrigger.击杀, 65, 90, 0), // 金色誓言
        new(HeroArt.坚垒, 36, 72, "守护效率+@", EquipmentCombatStatType.GuardEfficiency), // 黎明圣像
        new(HeroArt.授勋, 9, 18, "自身获得@%护盾，额外获得自身守护效率的#%", GemTrigger.主动, 32, 48, 1, 65, 125), // 荣耀冠冕
        new(HeroArt.王命, 9, 17, "生命比例最低的三名友军各获@%护盾，下次普攻各追加#%伤害", GemTrigger.主动, 35, 50, 2, 30, 65), // 诸王失落的太阳
        new(HeroArt.银芒, 2, 4, "暴击率+@%", EquipmentCombatStatType.CriticalChance), // 银弦
        new(HeroArt.月轮, 40, 75, "对目标同排另一人追加@%伤害", GemTrigger.首击, 37, 53, 0), // 月下独舞
        new(HeroArt.映月, 25, 50, "对反击目标追加@%伤害", GemTrigger.反击, 35, 55, 0), // 镜湖倒影
        new(HeroArt.双弦, 16, 30, "远程反击效率+@%、暴击率+#%", EquipmentCombatStatType.RangedCounterEfficiency, 2, 5, EquipmentCombatStatType.CriticalChance), // 白夜协奏曲
        new(HeroArt.潮返, 50, 95, "对反击目标追加@%伤害，再对同一目标追加#%伤害", GemTrigger.反击, 45, 70, 0, 25, 55), // 月亮遗忘的海洋
        new(HeroArt.裂隙, 16, 30, "削减目标个人@%累计守护", GemTrigger.首击, 35, 55, 0), // 暗涌
        new(HeroArt.破界, 30, 55, "突破效率+@", EquipmentCombatStatType.BreakthroughEfficiency), // 深渊凝视
        new(HeroArt.星火, 6, 12, "士气最低的两名未满士气友军各恢复@士气", GemTrigger.主动, 35, 55, 1), // 群星残响
        new(HeroArt.吞光, 80, 145, "随机前排单体受@%伤害，自身恢复#%生命", GemTrigger.主动, 28, 43, 1, 4, 9), // 寂灭轮回
        new(HeroArt.溯时, 8, 16, "冷却最久的友军净化一项、获得@%护盾，除溯时外相应主动冷却减少#回合", GemTrigger.主动, 30, 45, 2, 1, 2), // 时间尽头的花园
    };

    public static GemAbility ForNumber(int number) => catalog[number - 1];
    // 计算和图纸说明共用权重。先合并整数权重，最后只对技能数值取整一次。
    readonly struct Weights
    {
        readonly int quality, luster, pattern;

        public Weights(int quality, int luster, int pattern)
        {
            this.quality = quality;
            this.luster = luster;
            this.pattern = pattern;
        }

        public int Interpolate(int lo, int hi, GemAttributes attributes, int boost)
        {
            if (lo == hi) return lo;
            const int min = RawGemRules.MinAttributeValue, max = RawGemRules.MaxAttributeValue;
            // 300 仍对应基础技能上限，后续加工及装备增幅可沿用同一斜率突破。
            int sum = quality * Effective(attributes.quality, boost)
                    + luster * Effective(attributes.luster, boost)
                    + pattern * Effective(attributes.pattern, boost);
            float t = (sum - 100 * min) / (100f * (max - min));
            return Mathf.RoundToInt(Mathf.LerpUnclamped(lo, hi, t));
        }

        public override string ToString() => $"{quality}% / {luster}% / {pattern}%";
    }

    Weights PrimaryWeights => trigger != GemTrigger.属性
        ? (secondaryMax > 0 ? new Weights(60, 20, 20) : new Weights(45, 15, 40))
        : secondaryMax > 0 ? new Weights(55, 35, 10) : art switch
        {
            HeroArt.银芒 or HeroArt.绽焰 or HeroArt.暗妆 => new Weights(30, 40, 30),
            HeroArt.坚垒 or HeroArt.破界 => new Weights(30, 30, 40),
            _ => new Weights(40, 30, 30)
        };

    Weights SecondaryWeights => trigger == GemTrigger.属性 ? new Weights(10, 35, 55) : new Weights(20, 20, 60);
    Weights ChanceWeights => secondaryMax > 0 ? new Weights(20, 60, 20) : new Weights(15, 65, 20);

    internal static int Effective(int value, int boost) =>
        Mathf.RoundToInt(Mathf.Max(value, RawGemRules.MinAttributeValue) *
            (100 + boost) / 100f);

    public BoundGemSkill Bind(GemDefinition gem, GemAttributes attributes, int boost = 0)
    {
        int value = PrimaryWeights.Interpolate(min, max, attributes, boost);
        int secondary = SecondaryWeights.Interpolate(secondaryMin, secondaryMax, attributes, boost);
        int rate = ChanceWeights.Interpolate(chance, maxChance, attributes, boost);
        // 比较实际生效的主副效果与触发率，不将不同宝石的最优属性拼在一起。
        float strength = rate * (value / (float)max + (secondaryMax > 0 ? secondary / (float)secondaryMax : 0f));
        return new BoundGemSkill(gem, value, secondary, rate, strength);
    }

    public string ScalingLabel => $"权重（质量 / 光泽 / 花纹）\n主效果  {PrimaryWeights}"
        + (secondaryMax > 0 ? $"\n副效果  {SecondaryWeights}" : "")
        + (trigger != GemTrigger.属性 ? $"\n触发率  {ChanceWeights}" : "");

    public int Cooldown(int reduction) => Mathf.Max(0, cooldown - reduction);

    public string Describe(BoundGemSkill? skill = null, DecorationBonus sets = null, int activeBonus = 0)
    {
        var parts=DescriptionParts(skill,sets,activeBonus);
        return $"{art} · {parts.condition} · {parts.bonus}";
    }

    internal (string condition,string bonus) DescriptionParts(BoundGemSkill? skill=null,DecorationBonus sets=null,int activeBonus=0)
    {
        string primary = skill?.value.ToString() ?? $"{min}–{max}";
        string extra = skill?.secondary.ToString() ?? $"{secondaryMin}–{secondaryMax}";
        string label = trigger switch
        {
            GemTrigger.属性 => "属性",
            GemTrigger.主动 => "主动",
            GemTrigger.首击 => "被动·首次普攻",
            GemTrigger.低血 => "被动·行动前",
            GemTrigger.危急 => "被动·半血时",
            _ => "被动·" + trigger
        };
        if (trigger != GemTrigger.属性)
        {
            string probability = skill.HasValue ? skill.Value.Chance(100, (sets?.skillChance ?? 0) + (trigger == GemTrigger.主动 ? activeBonus : 0)).ToString("0.#") : $"{chance}–{maxChance}";
            label += $" {probability}%";
            if (trigger == GemTrigger.主动) label += $" CD {Cooldown(sets?.cooldownReduction ?? 0)}";
        }
        return (label,effect.Replace("@",primary).Replace("#",extra));
    }
}

public readonly struct BoundGemSkill
{
    public readonly GemDefinition gem;
    public readonly int value, secondary, rate, count;
    readonly float strength;
    public GemAbility Ability => gem.ability;

    internal BoundGemSkill(GemDefinition gem, int value, int secondary, int rate, float strength, int count = 1)
    {
        this.gem = gem;
        this.value = value;
        this.secondary = secondary;
        this.rate = rate;
        this.strength = strength;
        this.count = count;
    }

    public float Chance(int morale, int bonus = 0, float penalty = 0) => morale <= 0 || rate == 0 ? 0 :
        Mathf.Clamp(rate * HeroSkills.MoraleScale(morale) + bonus - penalty, 0f, 95f);

    public string Describe(DecorationBonus sets = null, int activeBonus = 0) =>
        gem.displayName + (count > 1 ? $" ×{count}" : "") + " · " + Ability.Describe(this, sets, activeBonus);

    public static string DescribeItem(GameItem item, int boost = 0)
    {
        if (item?.gemAttributes == null) return "";
        var gem = GemRegistry.Find(item.definitionId);
        return gem == null ? "" : gem.ability.Describe(gem.ability.Bind(gem, item.gemAttributes, boost));
    }

    public static void Collect(EquipmentItem equipment, List<BoundGemSkill> result)
    {
        var item = equipment?.SocketedGem;
        if (item?.gemAttributes == null || item.type != ItemType.Gem) return;
        var gem = GemRegistry.Find(item.definitionId);
        if (gem == null || gem.rank > equipment.SocketLevel) return;
        var current = gem.ability.Bind(gem, item.gemAttributes, equipment.GemBoost);
        int i = 0;
        while (i < result.Count && result[i].Ability.art != gem.ability.art) i++;
        if (i == result.Count) result.Add(current);
        else
        {
            var old = result[i];
            if (gem.ability.kind == HeroSkillKind.Attribute)
                result[i] = new BoundGemSkill(gem, old.value + current.value, old.secondary + current.secondary, 0, 0, old.count + 1);
            else if (current.strength > old.strength)
                result[i] = current;
        }
    }
}
