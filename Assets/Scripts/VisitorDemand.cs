using System;
using System.Collections.Generic;
using System.Linq;
using Q=EquipmentQuality;

internal enum DemandKind { 采购, 出售, 加工 }
internal enum ServiceKind { 无, 精锻, 凹槽, 刻印, 扩槽, 镶嵌, 换宝石, 附魔, 装饰, 宝石加工, 风格设计 }
internal enum ExtraKind
{
    追加, 提质, 加急, 镶宝石, 指定宝石, 宝石成色, 镶符文, 指定符文, 类型共鸣, 起源共鸣, 特殊共鸣,
    装饰, 种族, 高阶风格, 指定风格, 图纸特性, 加购, 搭售, 现购, 抵价, 贡献
}

internal sealed class VisitExtra
{
    internal ExtraKind kind;
    internal int target, amount, coins, credit, grade, axis;
    internal string id, label;
    internal bool changed, earned, include;
    internal List<InventoryItem> prize=new();
    internal GuildLot offer;
    internal bool Accepts(InventoryItem item,VisitorLine line,int step)
    {
        var e=item.equipment;
        if(kind==ExtraKind.提质)
            return e!=null ? (int)e.quality>=(int)line.quality+step :
                item.item!=null && ItemQualityRules.Score(item.item.quality)>=ItemQualityRules.Score(line.materialQuality)+step;
        if(e==null) return false;
        var gem=e.SocketedGem;
        var stats=gem?.gemAttributes;
        return kind switch {
            ExtraKind.镶宝石=>gem!=null && gem.rank>=target,
            ExtraKind.指定宝石=>gem?.definitionId==id,
            ExtraKind.宝石成色=>stats!=null && (axis==0?stats.quality:axis==1?stats.luster:stats.pattern)>=target,
            ExtraKind.镶符文=>e.socketedRunes.Count>=target,
            ExtraKind.指定符文=>e.socketedRunes.Exists(x=>x.definitionId==id),
            ExtraKind.类型共鸣 or ExtraKind.起源共鸣 or ExtraKind.特殊共鸣=>
                e.ActiveResonances.Exists(l=>l.GroupLabel==id && l.requiredCount>=target),
            ExtraKind.装饰=>e.DecorationStyle!=null,
            ExtraKind.种族=>e.DecorationStyle?.race==(DecorationRace)target,
            ExtraKind.高阶风格=>e.DecorationStyle?.rank>=target,
            ExtraKind.指定风格=>e.decorationStyleId==id,
            ExtraKind.图纸特性=>e.traits.Level((BlueprintTrait)target)>=0,
            _=>false
        };
    }
}

internal sealed class VisitUnit
{
    internal Visitor order;
    internal DemandKind kind;
    internal List<VisitExtra> extras=new();
    internal List<VisitUnit> offers;
    internal List<InventoryItem> supplied=new();
    internal GuildLot more;
    internal DecorationDesign drawing;
    internal int arrival, value, adjustment, paid, sequence, comboCredit;
    internal double comboCharge;
    internal double blessing;
    internal bool done, closed, haggled, pitched, asked, repeated;
    internal VisitorLine Line => order.lines.Count==0?null:order.lines[0];
    internal bool Selling => kind==DemandKind.出售;
    internal GuildLot Sale => Selling?order.wares[0]:null;
    internal bool Open => !closed && !done;
    internal bool Active => !closed && order.due>0;
    internal bool Editable => Open && !Active && offers==null;
    internal bool Design=>Line?.service==ServiceKind.风格设计;
    internal int Count => extras.Count(x=>x.earned);
    internal bool Perfect => done && Count==extras.Count;
    internal int Pending => done && !closed?extras.Where(x=>!x.earned && x.kind==ExtraKind.追加).Sum(x=>x.amount):0;
    internal int Price => Math.Max(1,Round(value*(100+adjustment)/100d));
    internal static int Round(double n)=>(int)Math.Min(int.MaxValue,Math.Round(n,MidpointRounding.AwayFromZero));
    // 按本项报价计算，排除讲价、连单、丰饶及分批交付引起的数量变化。
    internal int InteractionTier=>Math.Clamp(Selling?Sale.tier:
        Line?.service==ServiceKind.宝石加工?GemRegistry.Find(Line.id)?.rank??order.tier:order.tier,1,7);
    internal int InteractionDifficulty=>2*(InteractionTier-1)+2*order.grade+
        Math.Min(20,Round(2*Math.Log(1+Math.Max(0,value)/100d,2)));
    internal int BaseCharge=>12+InteractionDifficulty/2;
    internal int ExtraCharge(VisitExtra x)=>6+InteractionDifficulty/4+x.grade;
    internal int Step(VisitExtra extra)
    {
        int n=0;
        foreach(var x in extras)
        {
            if(x.kind==extra.kind) n++;
            if(x==extra) break;
        }
        return n;
    }
    internal int Days(VisitExtra x)=>extras.TakeWhile(e=>e!=x).Where(e=>e.kind==ExtraKind.加急).Sum(e=>e.target)+x.target;
    // 提质奖励按相邻两档差价计。协商后重算剩余的档位与报价。
    internal void RepriceQuality(VisitDeal deal)
    {
        var l=Line;
        foreach(var x in extras.Where(t=>t.kind==ExtraKind.提质))
        {
            int n=Step(x);
            int PriceAt(int step)
            {
                if(l.Gear!=null) return Round(EquipmentQualityRules.Price(l.Gear.value,l.quality+step,0)*
                    ShopBoard.Premium(l.quality+step));
                var q=ItemQualityRules.Qualities[ItemQualityRules.Score(l.materialQuality)+step];
                return Round(ItemRegistry.Find(l.id).value*GameItem.QualityValueMultiplier(q));
            }
            x.coins=Math.Max(1,Round(((PriceAt(n)-PriceAt(n-1))*l.amount*order.rate*.012+value*.1)*deal.ExtraRate(x.kind)/100d));
        }
    }
    internal string Label(VisitExtra x)
    {
        if(x.kind==ExtraKind.加急) return "提前 "+Days(x)+" 回合交齐";
        if(x.kind==ExtraKind.提质)
        {
            int n=Step(x);
            string quality=Line.Gear!=null?EquipmentQualityRules.Label((Q)((int)Line.quality+n)):
                ItemQualityRules.Label(ItemQualityRules.Qualities[Math.Min(2,ItemQualityRules.Score(Line.materialQuality)+n)]);
            return $"品质 +{n} · {quality}";
        }
        return x.label;
    }
    internal string Caption => Selling ? drawing?.title??Sale.Label : Line.Label+" ×"+Line.amount;
}

internal sealed partial class VisitDeal
{
    // 旧档中的次数由 WorldArchive 一次性换算为充能。
    internal int arrival, seed, interactions, budget, rareRoll;
    internal bool finished, rewardPaid;
    internal List<InventoryItem> gift=new();
    internal List<VisitUnit> units=new();
    internal int Total=>units.Sum(u=>1+u.extras.Count);
    internal int Bases=>units.Count(u=>u.done);
    internal int Extras=>units.Sum(u=>u.Count);
    internal int Combo=>Bases+Extras;
    internal bool Perfect=>units.All(u=>u.Perfect);
    internal const int GiftMinimum=6;
    // 旧单移除过时条件后，已承诺的谢礼仍可领取。
    internal bool HasGiftTier=>Total>=GiftMinimum || lockedGift!=null;
    internal GuestGift lockedGift;
    internal bool GiftEligible=>HasGiftTier && Perfect;
    internal bool ShowGift(int today)
    {
        if(!GiftPossible || rewardPaid || lockedGift==null) return false;
        foreach(var u in units)
        {
            if(u.closed) continue;
            foreach(var x in u.extras)
            {
                if(x.earned) continue;
                if(u.Active && x.kind==ExtraKind.加急 && today>u.order.due-u.Days(x)) return false;
                if(x.kind==ExtraKind.现购 && today>u.arrival && x.changed && !CanRefresh(u)) return false;
            }
        }
        return lockedGift.coins>0 || lockedGift.credit>0 || lockedGift.charge>0 ||
            gift.Count>0 || lockedGift.parts.Count>0 || lockedGift.scrolls>0;
    }
    internal bool CanRefresh(VisitUnit u)=>!u.pitched || Has(GuestNature.善变) && !u.repeated;
    // 基础交付后只有追加条件能再补交，其他未满足的条件会失去完美资格。
    internal bool GiftPossible=>HasGiftTier && units.All(u=>u.closed ? u.Perfect :
        !u.done || u.extras.All(x=>x.earned || x.kind==ExtraKind.追加));
    internal const int GiftGoldPercent=15, GiftCreditPercent=20;
    internal const int GiftCharge=10;
    internal int RareChance
    {
        get
        {
            int count=Total;
            if(count<GiftMinimum) return 0;
            int chance=count==GiftMinimum?10:15+VisitUnit.Round((count-7)*6.25);
            return Math.Min(80,chance+(Has(GuestNature.神秘)?10:0));
        }
    }

    // 按完成总数查表。每项基础和附加各占一档，最多 5 × 3 项。
    private static readonly (int gold,int credit,int charge)[] ComboBonuses=
    {
        (0,0,0),   (2,1,3),   (4,2,6),   (7,3,10),  (10,4,15),
        (14,5,20), (18,6,26), (22,8,33), (26,10,40),(31,12,48),
        (36,14,57),(41,16,67),(47,19,77),(53,22,88),(60,25,100)
    };
    private static (int gold,int credit,int charge) ComboBonus(int combo)=>
        ComboBonuses[Math.Clamp(combo,1,ComboBonuses.Length)-1];
    internal static int CoinPercent(int combo)=>ComboBonus(combo).gold;
    internal static int ComboCreditPercent(int combo)=>ComboBonus(combo).credit;
    internal static int ComboChargePercent(int combo)=>ComboBonus(combo).charge;
}

// 到店时固定数额和工坊部件。原有的随机实物清单仍保存在 VisitDeal.gift。
internal sealed class GuestGift
{
    internal int coins,credit,charge,scrolls;
    internal List<ForgeId> parts=new();
}
