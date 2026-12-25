using System;
using System.Collections.Generic;
using UnityEngine;
using static TraitId;

// 编号写入存档。新特质只追加，工匠与英雄分别编号。
public enum TraitId
{
    None = 0,
    天生神力 = 1, 强健, 钢筋铁骨, 魔力亲和, 坚韧, 敏捷, 勇武, 精准, 残忍, 顽强,
    先锋, 壁垒, 复仇心, 斗志昂扬, 冷静, 迅猛, 善战, 铁卫,
    嗜血, 狂战, 不屈, 猎杀者, 巨人杀手, 决斗者, 灵感, 幸运儿,
    领袖, 统帅, 庇护者, 天才,
    炉火纯青 = 101, 巧手, 奇思妙想, 魔力共鸣, 勤勉, 精益求精, 节俭,
    精雕细琢, 宝石巧匠, 火眼金睛, 开孔能手, 符文通晓, 艺术家,
    山林之子, 老猎手, 屠夫, 灵媒, 吃苦耐劳, 寻矿者,
    寻宝者, 拾荒者, 建筑师, 好学, 老练
}

[Serializable]
public struct CharacterTrait
{
    public TraitId id;
    public int level;
    public CharacterTrait(TraitId id, int level = 0)
    {
        this.id = id;
        this.level = id == None || id >= 炉火纯青 ? 0 : Mathf.Clamp(level, 1, 3);
    }
    public string Label => id == None ? "" : id + (level switch {1=>" Ⅰ",2=>" Ⅱ",3=>" Ⅲ",_=>""});
    public float Value => TraitPool.All.TryGetValue(id, out var d) ? d.At(level) : 0;
    public int Points => Mathf.RoundToInt(Value);
    public string Effect => TraitPool.All.TryGetValue(id, out var d) ? d.Describe(level) : "";
    public int Bonus(TraitId match) => id == match ? Points : 0;
    public int Experience(int amount) => id is 天才 or 好学
        ? (int)Math.Min(int.MaxValue, amount + ((long)amount * Points + 50) / 100)
        : amount;
}

public static class TraitPool
{
    public readonly struct Definition
    {
        public readonly string text;
        private readonly float first, second, third;
        public Definition(string text, float first, float second = 0, float third = 0)
        {
            this.text = text;
            this.first = first;
            this.second = second;
            this.third = third;
        }
        public float At(int level) => level == 3 ? third : level == 2 ? second : first;
        public string Describe(int level) => text.Replace("#", At(level).ToString("0.#"));
        public string Summary => third == 0 ? Describe(0) : text.Replace("#",$"{first:0.#}/{second:0.#}/{third:0.#}");
    }

    public static readonly IReadOnlyDictionary<TraitId,Definition> All = new Dictionary<TraitId,Definition>
    {
        [天生神力] = new("基础主攻击力 +#%",5,7.5f,10),
        [强健] = new("基础生命 +#%",8,12,16),
        [钢筋铁骨] = new("基础物理防御 +#%",10,15,20),
        [魔力亲和] = new("基础魔法防御 +#%",10,15,20),
        [坚韧] = new("物理、魔法减伤各 +# 个百分点",3,4.5f,6),
        [敏捷] = new("速度 +#",1,2,3),
        [勇武] = new("基础攻击效率提高 #%",6,9,12),
        [精准] = new("暴击率 +# 个百分点",4,6,8),
        [残忍] = new("暴击伤害 +# 个百分点",15,25,35),
        [顽强] = new("最大回复率 +# 个百分点",10,15,20),
        [先锋] = new("基础突破效率提高 #%",15,25,35),
        [壁垒] = new("基础守护效率提高 #%",20,30,40),
        [复仇心] = new("反击伤害 +#%",15,25,35),
        [斗志昂扬] = new("初始士气 +#",10,15,20),
        [冷静] = new("士气损失减少 #%",20,30,40),
        [迅猛] = new("前两回合伤害 +#%",8,12,16),
        [善战] = new("第 3 回合起伤害 +#%",6,9,12),
        [铁卫] = new("开战获得基础生命 #% 的护盾",6,9,12),
        [嗜血] = new("普攻实际扣血的 #% 转化为治疗",3,5,7),
        [狂战] = new("生命低于 50% 时伤害 +#%",10,15,20),
        [不屈] = new("生命低于 40% 时受伤减少 #%",10,15,20),
        [猎杀者] = new("对生命低于 30% 的目标伤害 +#%",12,18,24),
        [巨人杀手] = new("对普通编队伤害 +#%",5,8,11),
        [决斗者] = new("对英雄伤害 +#%",8,12,16),
        [灵感] = new("职业及宝石主动触发率 +# 个百分点",3,5,7),
        [幸运儿] = new("每场首次致命伤有 #% 概率保留 1 点生命",15,25,35),
        [领袖] = new("全队初始士气 +#，同名取最高",4,6,8),
        [统帅] = new("己方普通编队攻击效率提高 #%，同名取最高",3,5,7),
        [庇护者] = new("己方普通编队双减伤 +# 个百分点，同名取最高",2,3,4),
        [天才] = new("平分后个人战斗经验 +#%",15,25,35),
        [炉火纯青] = new("锻造装备产能消耗 −#%",15),
        [巧手] = new("制作装备产能消耗 −#%",15),
        [奇思妙想] = new("科学制造装备产能消耗 −#%",15),
        [魔力共鸣] = new("魔法制造装备产能消耗 −#%",15),
        [勤勉] = new("所有装备制造产能消耗 −#%",8),
        [精益求精] = new("精密制造产能消耗 −#%",15),
        [节俭] = new("制造装备有 #% 概率返还一半基础材料",20),
        [精雕细琢] = new("精锻、升级凹槽和刻印产能消耗 −#%",20),
        [宝石巧匠] = new("合成及镶嵌宝石产能消耗 −#%",25),
        [火眼金睛] = new("宝石三项损耗概率相对降低 #%",30),
        [开孔能手] = new("凹槽升级成功率 +# 个百分点",10),
        [符文通晓] = new("刻印和符文附魔产能消耗 −#%",25),
        [艺术家] = new("装饰所需装饰值 −#%",15),
        [山林之子] = new("矿物、木材采集额外产量 +#%",20),
        [老猎手] = new("皮革、毛皮采集额外产量 +#%",20),
        [屠夫] = new("骨骼、血液采集额外产量 +#%",20),
        [灵媒] = new("魔石、灵魂采集额外产量 +#%",20),
        [吃苦耐劳] = new("所有资源采集耗时 −#%",12),
        [寻矿者] = new("隐藏矿脉发现概率相对提高 #%",50),
        [寻宝者] = new("已有战斗掉箱率相对增加 #%，同名不叠加",20),
        [拾荒者] = new("常规战利品数量 +#%，同名不叠加",15),
        [建筑师] = new("本人负责的城市工程耗时额外减少 #%",20),
        [好学] = new("制造、采集、建造经验 +#%",25),
        [老练] = new("永久额外获得 # 个技能点",3)
    };

    private static readonly Dictionary<HeroRole, TraitId[]> preferred = new()
    {
        [HeroRole.坦克] = new[]{强健,钢筋铁骨,坚韧,壁垒,铁卫,不屈},
        [HeroRole.输出] = new[]{天生神力,勇武,残忍,嗜血,狂战,善战},
        [HeroRole.刺客] = new[]{敏捷,精准,先锋,迅猛,猎杀者,决斗者},
        [HeroRole.射手] = new[]{精准,残忍,勇武,先锋,猎杀者},
        [HeroRole.法师] = new[]{魔力亲和,天生神力,灵感,迅猛,善战},
        [HeroRole.治疗] = new[]{顽强,敏捷,灵感,冷静,强健,庇护者},
        [HeroRole.指挥] = new[]{领袖,统帅,庇护者,斗志昂扬,冷静,壁垒}
    };

    private static int Weight(GameCharacter c, TraitId t, TraitId[] pool)
    {
        if (t == 复仇心 && c.meleeCounterCount * c.meleeCounterEfficiency + c.rangedCounterCount * c.rangedCounterEfficiency == 0 ||
            t == 先锋 && c.breakthroughEfficiency == 0 || t == 壁垒 && c.guardEfficiency == 0 ||
            t == 天才 && c.rank >= 4 && c.level >= HeroGrowth.MaxLevel) return 0;
        return pool != null && Array.IndexOf(pool,t) >= 0 ? 3 : 1;
    }

    public static CharacterTrait Roll(GameCharacter c, System.Random rng)
    {
        if (c.HasProductionProfession) return new CharacterTrait((TraitId)rng.Next((int)炉火纯青, (int)老练 + 1));
        var pool = HeroBalance.TryRole(c.professionId, out var role) ? preferred[role] : null;
        int sum = 0;
        for (var t = 天生神力; t <= 天才; t++) sum += Weight(c,t,pool);
        int pick = rng.Next(sum);
        int roll = rng.Next(100);
        for (var t = 天生神力; t <= 天才; t++)
            if ((pick -= Weight(c,t,pool)) < 0) return new CharacterTrait(t,roll < 60 ? 1 : roll < 90 ? 2 : 3);
        throw new InvalidOperationException("英雄特质池为空");
    }

    public static void Ensure(GameCharacter c, System.Random rng = null)
    {
        if (string.IsNullOrEmpty(c.id)) return; // 临时技能汇总和装备预览没有人物身份。
        if (All.ContainsKey(c.trait.id) && (c.trait.id >= 炉火纯青) == c.HasProductionProfession) return;
        if (rng == null)
        {
            int seed = 17;
            foreach (char ch in c.id + "|" + c.displayName + "|" + c.race) seed = unchecked(seed * 31 + ch);
            rng = new System.Random(seed);
        }
        c.trait = Roll(c,rng);
    }

    public static int WorkBonus(GameCharacter c, TraitId t) => c?.CanWork == true ? c.trait.Bonus(t) : 0;
}
