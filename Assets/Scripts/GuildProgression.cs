using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static GuildGoal;

internal sealed partial class GuildLeague
{
    // 每万份装备订单中要求的最低品质。神话、圣灵额外受进度门槛约束。
    private static readonly int[,] grades =
    {
        // 优质 精良  史诗  传说 神话 圣灵
        {8000,1900, 100,   0, 0,0},
        {7100,2600, 300,   0, 0,0},
        {6000,3300, 650,  50, 0,0},
        {5000,3900,1000, 100, 0,0},
        {4000,4300,1450, 250, 0,0},
        {3300,4400,1800, 490,10,0},
        {2500,4500,2200, 770,25,5}
    };
    internal EquipmentQuality OrderQuality(GuildOffice g,int tier,int roll)
    {
        int index=0;
        while (index<5 && roll>=grades[tier-1,index]) roll-=grades[tier-1,index++];
        if (index==5 && (day<450 || forge<7 || g.Level<3)) index=3;
        if (index==4 && (forge<6 || g.Level<2)) index=3;
        return EquipmentQuality.Fine+index;
    }

    private EquipmentDefinition[] Plans(Guild kind,int rank,int count,bool categories,GuildOffice office=null)
    {
        bool Preferred(EquipmentDefinition d) => kind switch
        {
            Guild.Mine=>d.category is "锤" or "斧" or "头盔",
            Guild.Forest=>d.category is "弓" or "弩" or "匕首",
            Guild.Jewel or Guild.Magic=>d.type==EquipmentType.Accessory || d.category=="法杖",
            Guild.Knight or Guild.Lord=>d.type is EquipmentType.Armor or EquipmentType.Shield or EquipmentType.Weapon,
            Guild.Explorer=>d.type is EquipmentType.Helmet or EquipmentType.Weapon,
            _=>true
        };
        var list=EquipmentRegistry.Definitions.Where(d=>d.rank==rank).ToList();
        var result=new List<EquipmentDefinition>();
        while (result.Count<count && list.Count>0)
        {
            var available=list;
            if (office!=null)
            {
                var unique=list.Where(d=>!office.board.Any(t=>t.Gear && t.spec.recipes?.Contains(d.id)==true)).ToList();
                if(unique.Count>0) available=unique;
            }
            if (hasPlan!=null && rng.Next(4)!=0 && available.Any(has)) available=available.FindAll(has);
            var preferred=available.FindAll(Preferred);
            if (preferred.Count>0 && rng.Next(4)!=0) available=preferred;
            var pick=available[rng.Next(available.Count)];
            result.Add(pick);
            list.RemoveAll(d=>d.id==pick.id || categories && d.category==pick.category);
        }
        return result.ToArray();
        bool has(EquipmentDefinition d) => hasPlan(d.id);
    }

    private void SpecifyGear(GuildOrder t,GuildOffice g)
    {
        var quality=OrderQuality(g,t.tier,rng.Next(10000));
        if (t.grade>=2 && quality<EquipmentQuality.Excellent) quality=EquipmentQuality.Excellent;
        t.spec.quality=quality;
        t.minRank=quality==EquipmentQuality.Holy || t.grade>=3 || rng.Next(100)<35 ? t.tier : Math.Max(1,t.tier-1);
        var item=Plans(g.kind,t.minRank,1,false,g)[0];
        t.spec.recipes=new[]{item.id};
        int amount=2+t.grade+(t.tier-1)/2;
        t.target=quality switch {
            EquipmentQuality.Fine=>amount, EquipmentQuality.Excellent=>Math.Max(1,amount-1),
            EquipmentQuality.Epic=>Math.Min(3,1+t.tier/3), _=>1
        };
        // 高品质稀有交货订单使用与难度相符的期限和贡献。
        int grade=Math.Max(t.grade,quality switch {
            EquipmentQuality.Epic=>2, EquipmentQuality.Legendary=>3,
            EquipmentQuality.Mythic or EquipmentQuality.Holy=>4, _=>0
        });
        grade=Math.Min(grade,Math.Min(g.Level+1,(t.tier+1)/2));
        if(grade>t.grade)
        {
            t.grade=grade;
            t.fame=NewOrder(t.goal,t.title,grade,t.tier).fame;
        }
        t.text=$"交付 {item.rank}阶「{item.displayName}」×{t.target}，至少{EquipmentQualityRules.Label(quality)}品质";
    }

    // 旧档保留已接取的计数、门槛、报酬和时限。尚未指定装备的交货单在迁移时明确品名。
    internal void Migrate(GuildOrder t,GuildOffice g)
    {
        t.spec=new GuildRequirements{legacy=true};
        if(t.Gear)
        {
            var item=Plans(g.kind,t.minRank,1,false,g)[0];
            t.spec.recipes=new[]{item.id};
            t.spec.quality=t.goal==FineArms ? EquipmentQuality.Excellent : EquipmentQuality.Fine;
            t.text=$"交付 {item.rank}阶「{item.displayName}」×{t.target}，至少{EquipmentQualityRules.Label(t.spec.quality)}品质";
        }
    }

    private void Configure(GuildOrder t,Guild kind)
    {
        int tier=t.tier,d=t.grade,b=(tier-1)/2;
        int level=d>=3 ? tier : Math.Max(1,tier-1);
        var spec=t.spec;
        t.minRank=level;
        if(t.Delivery)
        {
            if(t.goal!=Masonry) t.minRank=ItemRegistry.MaterialTier(level);
            int n=t.Minimum==ItemQuality.Perfect ? 10+3*b : t.Minimum==ItemQuality.Pure ? 20+5*b :
                t.goal==Masonry ? 20+5*b : 30+10*d+10*b;
            t.target=n*t.Products.Length;
            t.text=$"交付 ≥{t.minRank}阶、{ItemQualityRules.Label(t.Minimum)}以上 "+
                string.Join("、",t.Products.Select(p=>GuildSupply.Labels[(int)p]+" ×"+n));
            return;
        }
        spec.targetKind=(kind,t.goal) switch {
            (Guild.Forest,Hunt) when d==4=>GuildTarget.Beast,
            (Guild.Knight,Slayer)=>GuildTarget.Dragon,
            (Guild.Knight,Champion)=>GuildTarget.Champion,
            (Guild.Lord,Camps)=>GuildTarget.Raiders,
            (Guild.Lord,Elite)=>GuildTarget.Vanguard,
            (Guild.Lord,Victories)=>GuildTarget.Army,
            _=>GuildTarget.None
        };
        if(spec.targetKind!=GuildTarget.None)
        {
            t.target=1;
            t.minRank=tier;
            t.text=$"击败 {tier} 阶{GuildHunt.Name(spec.targetKind)}，接取后在地图生成专属目标";
            return;
        }
        if (t.goal is Variety or Forged or Excellent or Precision or Repeat or Crafts or Epic or Points or Legendary or Troops)
        {
            var plans=Plans(kind,level,t.goal==Variety ? 2 : t.goal==Crafts ? 3+b : 1,t.goal==Crafts);
            spec.recipes=plans.Select(item=>item.id).ToArray();
            spec.pieces=2+b;
            spec.quality=t.goal switch {
                Excellent=>EquipmentQuality.Excellent, Epic=>EquipmentQuality.Epic, Legendary=>EquipmentQuality.Legendary,
                Troops=>EquipmentQuality.Fine, _=>tier>=6 ? EquipmentQuality.Fine : EquipmentQuality.Damaged
            };
            t.target=t.goal switch {
                Variety or Crafts=>plans.Length, Forged=>6+2*b, Excellent=>3+b, Precision=>4+b,
                Repeat=>8+2*b, Epic=>d-1+b/2, Points=>2+b, Legendary=>1, Troops=>6+2*b, _=>1
            };
            string amount=t.goal==Variety ? $"每种 {spec.pieces} 件" : t.goal==Crafts ? "每种 1 件" : $"×{t.target}";
            string extra=t.goal==Points ? "，初始强化点≥5" : "";
            if(spec.quality>EquipmentQuality.Damaged) extra+="，至少"+EquipmentQualityRules.Label(spec.quality);
            t.text=(t.goal==Precision ? "精密制造 " : "制造 ")+level+"阶 "+
                string.Join("、",plans.Select(x=>x.displayName))+" "+amount+extra;
            return;
        }
        spec.gemRank=Math.Min(4,1+b);
        spec.stat=t.goal switch { Luster=>180+10*b, Pattern=>200+10*b, Clarity=>220+10*b,
            Flawless=>150+10*b, Masterpiece=>640+20*b,_=>0 };
        (t.target,t.text)=t.goal switch {
            MineSites=>(2,"在不同地块采集矿物或魔石"), Exhausted=>(1+d+b/2,"采空矿物或魔石资源点"),
            Rescue=>(1+b/2,"击退资源点袭击"), MagicMining=>(40+20*b,"采集魔石"),
            HiddenSeam=>(140+30*b,"确认隐藏资源或累计采集矿物与魔石"), MineralsFound=>(180+50*b,"累计采集矿物与魔石"),
            NatureHunt=>(2+b,"战胜野怪或清剿营地"), Logging=>(50+20*b,"采集木材"),
            Hunt=>(1+b/2,"击败勘探站或猎人小屋标记的野兽"), Camps=>(d+1+b/2,"清剿野怪营地"),
            Kills=>(90+30*b,"战胜敌军，累计击倒普通士兵"), Elite=>(2+b/2,"清剿精英营地"),
            Styled=>(3+b,"完成装备装饰"),
            RawTypes=>(2+b,"合成时消耗不同种原石"), Cut=>(2+b,"合成宝石"),
            Luster=>(1+b/2,$"合成光泽 ≥{spec.stat} 的宝石"), Pattern=>(1+b/2,$"合成花纹 ≥{spec.stat} 的宝石"),
            Clarity=>(1,$"合成质量 ≥{spec.stat} 的宝石"), Socket=>(2+b,"为不同装备镶嵌宝石"),
            Series=>(4+b,"合成不同系列宝石"), Flawless=>(1+b/2,$"合成三项均 ≥{spec.stat} 的宝石"),
            GrandCut=>(2,"合成 4 阶以上宝石"), Masterpiece=>(1,$"合成三项合计 ≥{spec.stat} 的宝石"),
            RuneStudy=>(2+b,"镶嵌不同符文"), Origin=>(3+b,"累计镶嵌同起源符文"), Vessel=>(2+b,"为不同装备刻印符文槽"),
            Resonance=>(1+b/2,"为不同装备附魔后达成共鸣"), DualResonance=>(1,"附魔后同件装备同时达成 2 组共鸣"),
            Ancient=>(3+b,"镶嵌魔力 ≥3 的符文"), Armed=>(2+b,"为不同装备附魔至至少 3 枚符文"),
            Six=>(1,"附魔后同件装备有 6 种同类型或同起源符文"), Ritual=>(2,"附魔后不同装备同时达成 3 组共鸣"),
            Wins=>(3+b,"赢得战斗"), Matched=>(2+b/2,"战胜开战战力不低于己方的敌军"),
            Inferior=>(2+b/2,"以更少编队战胜敌军"), Victories=>(9+2*b,"赢得战斗"),
            Sites=>(3+b,"在不同地点成功交互"), Survey=>(3+b,"与不同种类地点交互"), Floors=>(3+b,"赢得地下城楼层战斗"),
            Clear=>(1+b/2,"通关地下城"), Journey=>(2+b/2,"在不同城市辖区成功访问地点"),
            Opened=>(3+b,"在基地开启宝箱"), Themes=>(2,"通关不同主题地下城"),
            Deep=>(2,"通关至少 6 层的地下城"), Abyss=>(1,"通关 7 层地下城"),
            _=>throw new InvalidOperationException(t.title)
        };
        if(t.goal is Wins or Matched or Inferior or Victories or NatureHunt or Elite or Camps or Kills)
        {
            spec.minPower=GuildHunt.MinimumPower(level,d);
            t.text+=$"（敌方≥{level}阶、战力≥{spec.minPower:N0}）";
        }
        if(t.goal is MineSites or Exhausted or MagicMining or HiddenSeam or MineralsFound or Logging)
        {
            t.minRank=ItemRegistry.MaterialTier(level);
            t.text+=$"（资源点≥{t.minRank}阶）";
        }
        if(t.goal is Cut or Luster or Pattern or Clarity or Series or Flawless or Masterpiece)
            t.text+=$"（宝石≥{spec.gemRank}阶）";
        if(t.goal is Socket or Styled or Vessel or Resonance or DualResonance or Armed or Six or Ritual)
            t.text+=$"（装备≥{level}阶）";
    }
}
