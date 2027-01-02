using System;
using B=BlueprintTrait;
using P=GuestNature;
using G=GuildProduct;

internal enum GuestNature
{
    无, 慷慨, 吝啬, 急躁, 耐心, 豪爽, 固执, 善变, 务实, 虚荣, 收藏家, 挑剔, 节俭, 富有, 拮据, 好奇, 识货, 神秘, 讲究排场
}

internal sealed partial class VisitDeal
{
    internal GuestNature firstNature, secondNature;
    internal int firstBonus, bargainDiscount;
    internal ShopOffer offer=new();
    internal int BaseCredit(Visitor order)=>offer.sign==ShopSign.皇家御造 && order.type==VisitorType.Lord
        ? VisitUnit.Round(order.Points*1.1):order.Points;
    internal int charge; // 仅读取旧存档，实际余额在 VisitorBook。
    internal bool Has(P p)=>p!=P.无 && (p==firstNature || p==secondNature);
    internal string CharacterLabel=>secondNature==P.无?firstNature.ToString():firstNature+" · "+secondNature;
    internal static bool Compatible(P a,P b)
    {
        if(a==b) return false;
        if(a>b) return Compatible(b,a);
        return (a,b) switch {
            (P.慷慨,P.吝啬 or P.拮据 or P.节俭) or (P.急躁,P.耐心) or (P.富有,P.拮据)
            or (P.豪爽,P.固执) or (P.吝啬,P.豪爽) or (P.固执,P.善变)
            or (P.务实,P.虚荣 or P.讲究排场) or (P.虚荣,P.节俭)
            or (P.节俭,P.讲究排场) =>false, _=>true
        };
    }
    internal static VisitDeal Create(Random rng,int arrival)
    {
        P Roll()=>(P)rng.Next(1,(int)P.讲究排场+1);
        var d=new VisitDeal{arrival=arrival,seed=rng.Next(),rareRoll=rng.Next(100),firstNature=Roll()};
        if(rng.Next(100)<35)
        {
            do d.secondNature=Roll(); while(!Compatible(d.firstNature,d.secondNature));
        }
        return d;
    }
    internal int BargainCost(VisitUnit u,int i)=>Math.Max(1,VisitUnit.Round((10+i*6+u.InteractionDifficulty)*(100-bargainDiscount)/100d));
    internal int SwapCost(VisitUnit u,VisitExtra x)=>15+u.InteractionDifficulty+5*x.grade+(Has(P.固执)?15:0);
    internal int AskCost(VisitUnit u)=>17+u.InteractionDifficulty;
    internal int RefreshCost(VisitUnit u)=>24+u.InteractionDifficulty+4*u.extras.Count-(Has(P.好奇)?10:0);
    internal int BargainChance(bool sale,int i,int bonus=0)
    {
        int chance=(sale?new[]{95,75,45,25}:new[]{95,75,50,25})[i];
        chance=Math.Clamp(chance+(Has(P.慷慨)?10:0)-(Has(P.吝啬)?i>=2?20:10:0),5,100);
        return Math.Min(100,VisitUnit.Round(chance*(100+bonus)/100d));
    }
    internal static string Effect(P p)=>p switch {
        P.慷慨=>"采购与加工报价 +15%，更愿意接受讲价",
        P.吝啬=>"报价 −10%，尤其不愿接受大幅讲价",
        P.急躁=>"停留少 1 回合，加急报酬翻倍",
        P.耐心=>"停留与执行各多 1 回合，执行仍最多 5 回合",
        P.豪爽=>"本访客首项成交时全局充能 +25",
        P.固执=>"更换附加条件多消耗 15 充能",
        P.善变=>"每项多一次推荐机会",
        P.务实=>"偏爱简易、制式、实用装备",
        P.虚荣=>"偏爱奢华、时尚装备，相关采购报价 +20%",
        P.收藏家=>"偏爱双特性装备",
        P.挑剔=>"更看重品质，提质额外报酬 +50%",
        P.节俭=>"倾向低一阶，偏爱简易装备和追加采购",
        P.富有=>"总预算 +60%",
        P.拮据=>"总预算 −30%",
        P.好奇=>"推荐商品少消耗 10 充能",
        P.识货=>"宝石成色与符文共鸣报酬 +30%",
        P.神秘=>"隐藏基础实物谢礼，完美谢礼稀有概率 +10 个百分点",
        P.讲究排场=>"偏爱时尚、奢华装备，装饰条件报酬 +30%",
        _=>"沿用原订单条件"
    };

    internal static bool Prefers(Guild g,B t)=>g switch {
        Guild.Mine=>t is B.简易 or B.实用,
        Guild.Forest=>t is B.实用 or B.时尚,
        Guild.Forge=>t==B.潜力,
        Guild.Jewel=>t==B.闪耀,
        Guild.Magic=>t==B.魔法,
        Guild.Knight=>t is B.制式 or B.英雄,
        Guild.Explorer=>t is B.实用 or B.闪耀,
        Guild.Lord=>t is B.制式 or B.奢华,
        _=>false
    };
    internal int Affinity(Visitor v,B trait)
    {
        if(trait==B.普通) return 0;
        bool work=v.office!=null?Prefers(v.office.kind,trait):
            v.hero!=null?trait==B.英雄:v.style switch {
                0=>trait==B.简易,1=>trait==B.制式,_=>trait==B.实用};
        bool personal=(Has(P.务实) && trait is B.简易 or B.制式 or B.实用) ||
            ((Has(P.虚荣) || Has(P.讲究排场)) && trait is B.奢华 or B.时尚) ||
            (Has(P.节俭) && trait==B.简易) || (Has(P.识货) && trait is B.魔法 or B.闪耀);
        return (work?3:0)+(personal?4:0);
    }
    internal int PlanWeight(Visitor v,EquipmentDefinition plan,BlueprintTraits? current=null)
    {
        var pair=current??BlueprintCatalog.For(plan.id);
        return 2+Affinity(v,pair.first)+Affinity(v,pair.second)+(pair.Count>2?Affinity(v,pair.third):0)+(pair.Count>=2 && Has(P.收藏家)?6:0);
    }
    internal int ExtraRate(ExtraKind kind)=>kind switch {
        ExtraKind.加急 when Has(P.急躁)=>200,
        ExtraKind.提质 when Has(P.挑剔)=>150,
        ExtraKind.宝石成色 or ExtraKind.类型共鸣 or ExtraKind.起源共鸣 or ExtraKind.特殊共鸣 when Has(P.识货)=>130,
        ExtraKind.装饰 or ExtraKind.种族 or ExtraKind.高阶风格 or ExtraKind.指定风格 when Has(P.讲究排场)=>130,
        _=>100
    };
    internal int ExtraWeight(ExtraKind kind)=>kind switch {
        ExtraKind.提质 when Has(P.挑剔)=>3,
        ExtraKind.追加 when Has(P.节俭)=>3,
        _=>ExtraRate(kind)>100?2:1
    };
}

public sealed partial class GamePlaceholder
{
    private static G[] GuestGiftPool(Visitor v)=>v.office?.kind switch {
        Guild.Mine=>new[]{G.Ore,G.Crystal,G.Kit},
        Guild.Forest=>new[]{G.Hide,G.Fur,G.Bone,G.Blood,G.Decor},
        Guild.Forge=>new[]{G.Plan,G.Kit,G.Star},
        Guild.Jewel=>new[]{G.Stone,G.Raw,G.GemPlan},
        Guild.Magic=>new[]{G.Rune,G.Crystal,G.Soul},
        Guild.Knight=>new[]{G.Gear,G.Relic,G.Plan},
        Guild.Explorer=>new[]{G.Chest,G.Raw,G.Stone},
        Guild.Lord=>v.style>=2?new[]{G.Relic,G.Chest,G.Plan}:new[]{G.Gear,G.Kit,G.Star},
        _=>v.hero!=null?new[]{G.Relic,G.Stone,G.Rune}:v.style==2?
            new[]{G.Gear,G.Kit,G.Star}:new[]{G.Ore,G.Hide,G.Kit}
    };

    private static G[] NatureGifts(P p)=>p switch {
        P.慷慨 or P.豪爽=>new[]{G.Chest,G.Star},
        P.急躁 or P.善变=>new[]{G.Star,G.Kit},
        P.耐心 or P.固执 or P.收藏家=>new[]{G.Plan,G.GemPlan},
        P.吝啬 or P.务实 or P.节俭 or P.拮据=>new[]{G.Kit,G.Ore},
        P.虚荣 or P.讲究排场=>new[]{G.Decor,G.Stone},
        P.挑剔 or P.富有=>new[]{G.Gear,G.Relic},
        P.好奇 or P.识货=>new[]{G.Raw,G.Rune},
        _=>new[]{G.Relic,G.Rune}
    };

    private void RollGuestGift(Visitor v,Random rng)
    {
        var d=v.deal;
        if(!d.HasGiftTier) return;
        if(d.rareRoll<d.RareChance) RollRareGoods(v,rng);
        LockGuestGift(v,rng);
    }

    private void LockGuestGift(Visitor v,Random rng)
    {
        var d=v.deal;
        if(!d.HasGiftTier || d.lockedGift!=null) return;
        var gift=d.lockedGift=new GuestGift();
        int value=0,points=0;
        foreach(var u in d.units)
        {
            if(u.Selling) continue;
            value+=u.Price;
            foreach(var term in u.extras) value+=term.coins;
            if(v.office!=null) points+=d.BaseCredit(u.order);
            gift.charge=VisitDeal.GiftCharge;
        }
        gift.coins=VisitUnit.Round(value*(VisitDeal.GiftGoldPercent/100d));
        gift.credit=VisitUnit.Round(points*(VisitDeal.GiftCreditPercent/100d));
        var odds=PerfectLootChances(v);
        void Part(bool main,int chance)
        {
            if(chance<=0 || rng.Next(100)>=chance) return;
            var part=WorkshopLoot.RollPart(inventory,main,v.tier,GuildBias(v.office?.kind??Guild.Explorer),rng,out int tier);
            if(part!=null) gift.parts.Add(part.id);
            else gift.scrolls+=WorkshopLoot.ScrollCount(main,tier);
        }
        Part(true,odds.tool);
        Part(false,odds.module);
    }

    private void RollRareGoods(Visitor v,Random rng)
    {
        var d=v.deal;
        var nature=d.secondNature!=P.无 && rng.Next(2)==0?d.secondNature:d.firstNature;
        bool personal=rng.Next(4)==0;
        var pool=personal?NatureGifts(nature):GuestGiftPool(v);
        var kind=pool[rng.Next(pool.Length)];
        if(!personal && v.office?.kind==Guild.Explorer && rng.Next(4)==0)
        {
            d.gift.Add(ItemRegistry.CreateInstance(ItemRegistry.EventPriorityScroll).ToInventoryItem());
            return;
        }
        var lot=VisitorLot(v,kind,rng,false);
        if(lot.OwnedPlan(inventory)) lot=VisitorLot(v,G.Stone,rng,false);
        foreach(var entry in lot.goods)
        {
            if(kind<=G.Building) entry.item.SetQuality(ItemQuality.Perfect);
            if(kind==G.Gear && entry.equipment!=null) entry.equipment.SetQuality(EquipmentQuality.Epic);
            d.gift.Add(entry);
        }
    }
}
