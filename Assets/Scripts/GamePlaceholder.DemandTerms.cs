using System;
using System.Collections.Generic;
using System.Linq;
using Q=EquipmentQuality;
using static ExtraKind;

public sealed partial class GamePlaceholder
{
    private static GuildLot RepeatLot(GuildLot lot)
    {
        var result=new GuildLot{tier=lot.tier,product=lot.product,price=lot.price};
        foreach(var x in lot.goods)
        {
            if(x.equipment!=null) result.goods.Add(x.equipment.Duplicate().ToInventoryItem());
            else
            {
                var item=x.item.Copy();
                item.instanceId=Guid.NewGuid().ToString("N");
                result.goods.Add(item.ToInventoryItem(x.quantity));
            }
        }
        return result;
    }

    private VisitExtra RollExtra(Visitor v,VisitUnit u,Random rng,int stage,VisitExtra replace=null)
    {
        var o=u.order;
        var l=u.Line;
        var pool=new List<(VisitExtra term,int weight)>();
        var board=visitors.board;
        var preference=board.Preference;
        bool display=board.exhibits.Count>0 && rng.Next(100)>=40;
        bool Has(ExtraKind a,ExtraKind b)=>u.extras.Any(x=>x!=replace && x.kind>=a && x.kind<=b);
        void Add(ExtraKind k,int w,int percent,string text,int target=0,string id=null,int cost=0)
        {
            if(k!=提质 && Has(k,k)) return;
            var x=new VisitExtra{kind=k,label=text,id=id,target=target,grade=Math.Clamp(percent/15,0,4)};
            x.coins=Math.Max(1,VisitUnit.Round(u.value*percent/100d+cost));
            var pair=KnownTraits(l?.id);
            if((k>=镶宝石 && k<=宝石成色 && pair.Level(BlueprintTrait.闪耀)>=0) ||
                (k>=镶符文 && k<=特殊共鸣 && pair.Level(BlueprintTrait.魔法)>=0) ||
                (k>=装饰 && k<=指定风格 && pair.Level(BlueprintTrait.时尚)>=0)) w*=2;
            pool.Add((x,w*v.deal.ExtraWeight(k)*(v.deal.offer.TermRate(k)+preference.For(k))));
        }
        T Pick<T>(IEnumerable<T> source) {var a=source.ToArray();return a[rng.Next(a.Length)];}
        T Featured<T>(IEnumerable<T> candidates,Func<T,EquipmentItem,int> match,int points,Func<T,int> strength)
        {
            var choices=candidates.ToList();
            T Draw()=>display?WeightedVisit(choices,item=>100+board.Appeal(e=>match(item,e)),rng):choices[rng.Next(choices.Count)];
            var first=Draw();
            if(choices.Count<2 || !ShopBoard.DisplayPreference.Roll(points,rng)) return first;
            var second=Draw();
            return strength(second)>strength(first)?second:first;
        }
        if(u.Selling)
        {
            if(Today==u.arrival)
                Add(现购,25,5,"到访回合成交 · 省 5%");
            if(u.drawing==null && u.Sale.product is not (GuildProduct.Plan or GuildProduct.Chest))
                Add(加购,30,10,"再买一份同款 · 九折");
            Add(搭售,25,20,"搭配商品 · 八折");
        }
        else
        {
            bool equipment=l.Gear!=null;
            int steps=u.extras.Count(x=>x.kind==提质 && x!=replace);
            if(u.kind==DemandKind.采购 && (equipment || l.materialQuality>=0))
            {
                int cap=o.type==VisitorType.Soldier?(int)Q.Excellent:stage<6?(int)Q.Legendary:Today<450?(int)Q.Mythic:8;
                if(equipment?(int)l.quality+steps<cap && AllowQualityExtra(l,steps,rng):ItemQualityRules.Score(l.materialQuality)+steps<2)
                    Add(提质,25,10,"品质提升");
            }
            if(u.kind==DemandKind.采购 && (!equipment || l.amount<ShopBoard.LimitCount(l,20)))
            {
                int percent=rng.Next(33)<8?100:25*rng.Next(1,4);
                int qty=Math.Max(1,VisitUnit.Round(l.amount*percent/100d));
                if(equipment)qty=Math.Min(qty,ShopBoard.LimitCount(l,20)-l.amount);
                Add(追加,33,percent==100?10:5,$"另交同规格 ×{qty}",qty,cost:VisitUnit.Round(u.value*qty/(double)l.amount));
            }
            if(o.duration>1 && !Has(加急,加急))
            {
                int time=o.duration>=3 && rng.Next(28)<8?rng.Next(2,Math.Min(4,o.duration)):1;
                Add(加急,28,time>1?20:10,$"提前 {time} 回合交齐",time);
            }
            if(equipment)
            {
                int levelRoll=board.FinishLevel(o,l,rng);
                bool finish=levelRoll>0;
                if(finish && !Has(镶宝石,宝石成色) && VisitSkill("gem",o.tier))
                {
                    int min=l.finish==FinishRequest.Gem?l.level:1;
                    int level=Math.Max(min,levelRoll==2?Math.Min(5,1+stage/2):1);
                    var gem=Featured(GemRegistry.Definitions.Where(g=>g.rank>=min && g.rank<=level),
                        (g,e)=>ShopBoard.GemSeries(e.SocketedGem?.definitionId)==ShopBoard.GemSeries(g.id)?10:0,preference.gem,g=>g.rank);
                    int b=o.office?.kind==Guild.Jewel?3:1;
                    if(l.finish!=FinishRequest.Gem || level>min) Add(镶宝石,12*b,15,$"宝石 ≥{level} 阶",level,cost:gem.value*l.amount);
                    Add(指定宝石,8*b,30,"镶嵌 "+gem.displayName,id:gem.id,cost:gem.value*l.amount);
                    int axis=rng.Next(3),rollColor=rng.Next(1,5);
                    if(ShopBoard.DisplayPreference.Roll(preference.gem,rng)) rollColor=Math.Max(rollColor,rng.Next(1,5));
                    int stat=70+20*stage+rollColor*10;
                    Add(宝石成色,6*b,35,"宝石"+new[]{"质量","光泽","花纹"}[axis]+" ≥"+stat,stat,cost:gem.value*l.amount);
                    pool.Last().term.axis=axis;
                }
                if(finish && !Has(镶符文,特殊共鸣) && VisitSkill("runes",o.tier))
                {
                    int n=Math.Max(l.MinRuneMagic,levelRoll==2?Math.Min(4,1+stage/2):1), b=o.office?.kind==Guild.Magic?3:1;
                    var rune=Featured(RuneRegistry.Definitions.Where(r=>r.magic>=l.MinRuneMagic && r.magic<=n),
                        (r,e)=>e.socketedRunes.Any(t=>RuneRegistry.Find(t.definitionId)?.runeType==r.runeType)?10:0,preference.rune,r=>r.magic);
                    int slots=EquipmentProcessingRules.RuneSlots(l.Gear.rank,blacksmithWorkshop.BlueprintProficiency.GetUpgrades(l.Gear.id).traits);
                    int count=Math.Min(n,slots);
                    if(l.finish!=FinishRequest.Rune || count>l.level) Add(镶符文,12*b,15,$"镶嵌符文 ≥{count} 枚",count,cost:40*count*l.amount);
                    Add(指定符文,8*b,25,"符文 · "+rune.displayName,id:rune.id,cost:rune.value*l.amount);
                    foreach(var group in RuneResonanceRules.Levels.Where(r=>levelRoll==2 && r.requiredCount<=Math.Min(stage,slots) && (!r.Special || stage>=5))
                        .GroupBy(r=>r.Special?特殊共鸣:r.Origin?起源共鸣:类型共鸣))
                    {
                        var r=Featured(group,(res,e)=>e.ActiveResonances.Any(a=>a.GroupLabel==res.GroupLabel)?18:0,preference.rune,res=>res.requiredCount);
                        Add(group.Key,(r.Special?2:6)*b,r.Special?80:40,group.Key+" · "+r.Condition,r.requiredCount,r.GroupLabel,80*r.requiredCount*l.amount);
                    }
                }
                if(finish && !Has(装饰,指定风格) && VisitSkill("art",o.tier))
                {
                    int min=l.finish==FinishRequest.Decoration?l.level:1;
                    int max=levelRoll==2?Math.Max(min,blacksmithWorkshop.Ingenuity+1):min;
                    var style=Featured(DecorationRegistry.Styles.Where(s=>s.rank>=min && s.rank<=max),
                        (s,e)=>e.decorationStyleId==s.id?15:0,preference.decor,s=>s.rank);
                    if(l.finish!=FinishRequest.Decoration) Add(装饰,12,15,"任意装饰");
                    Add(种族,8,20,DecorationRegistry.RaceLabel(style.race)+"装饰",(int)style.race);
                    if(max>min) Add(高阶风格,5,40,"装饰 ≥"+max+" 阶",max);
                    Add(指定风格,3,65,"风格 · "+style.displayName,id:style.id);
                }
            }
        }
        if(replace==null && pool.Count==0 && !u.Selling)
        {
            // 来料服务只有加急可选时，第二个时间档从第一个目标继续提前。
            int step=u.extras.Where(e=>e.kind==加急).Sum(e=>e.target)+1;
            o.duration=Math.Min(5,Math.Max(o.duration,step+1));
            pool.Add((new VisitExtra{kind=加急,target=1,coins=Math.Max(1,u.value/10)},1));
        }
        if(replace!=null)
        {
            pool.RemoveAll(p=>p.term.kind==replace.kind);
            if(pool.Count==0) return null;
            if(pool.Any(p=>Math.Abs(p.term.grade-replace.grade)<=1))
                pool.RemoveAll(p=>Math.Abs(p.term.grade-replace.grade)>1);
        }
        if(pool.Count==0) return null;
        var x=WeightedVisit(pool,t=>t.weight,rng).term;
        if(x.kind==追加) x.amount=x.target;
        if(u.Selling)
        {
            if(x.kind==加购 || x.kind==搭售)
            {
                x.offer=x.kind==加购?RepeatLot(u.Sale):VisitorLot(o,
                    u.Sale.product==GuildProduct.Kit?GuildProduct.Decor:GuildProduct.Kit,rng,true);
                x.coins=VisitUnit.Round(x.offer.price*(x.kind==加购?.1:.2));
                x.offer.price=Math.Max(1,x.offer.price-x.coins);
            }
            return x;
        }
        int reward=x.kind==加急?10*v.deal.offer[ShopNotice.承接急单]:
            x.kind>=装饰 && x.kind<=指定风格 && v.deal.offer.sign==ShopSign.金丝华庭?18:0;
        x.coins=VisitUnit.Round(x.coins*(v.deal.ExtraRate(x.kind)+reward)/100d);
        int roll=rng.Next(100);
        if(roll==0 || roll<=12 && x.grade>=1)
        {
            var p=roll==0?GuildProduct.Relic:Pick(new[]{GuildProduct.Kit,GuildProduct.Decor,GuildProduct.Stone,GuildProduct.Rune,
                GuildProduct.Raw,GuildProduct.Star,GuildProduct.Chest,GuildProduct.Plan});
            x.prize.Add(VisitorLot(o,p,rng,false).goods[0]);
            x.prize[0].quantity=1;
        }
        if(o.office!=null && rng.Next(3)==0) x.credit=Math.Max(1,o.Points/4);
        return x;
    }

    private Random InteractionRoll(VisitDeal d,int cost)
    {
        var rng=new Random(d.seed);
        d.seed=rng.Next();
        visitors.charge-=cost;
        return rng;
    }
    private bool CanInteract(Visitor v,VisitUnit u,int cost)=>Present(v,u) && u.Editable && visitors.charge>=cost;
    private int NegotiationBonus => ArtisanGrowth.NegotiationBonus(blacksmithWorkshop.Artisan);
    private static int BargainRate(bool sale,int i)=>i==3 && !sale?50:10*(i+1);
    private string Bargain(Visitor v,VisitUnit u,int i)
    {
        if(u.haggled || i<0 || i>3 || !CanInteract(v,u,v.deal.BargainCost(u,i))) return "无法再讲价";
        u.haggled=true;
        var rng=InteractionRoll(v.deal,v.deal.BargainCost(u,i));
        bool win=rng.Next(100)<v.deal.BargainChance(u.Selling,i,NegotiationBonus);
        int rate=win?BargainRate(u.Selling,i):i>=2 && rng.Next(100)<(i==2?30:50)?-5*(i-1):0;
        u.adjustment=u.Selling?-rate:rate;
        return (win?"讲价成功":rate==0?"对方坚持原价":"讲价失败，对方反价")+" · 现价 "+u.Price+" 金币";
    }

    private bool AllowQualityExtra(VisitorLine line,int steps,Random rng)
    {
        var next=line.quality+steps+1;
        int chance=next switch {
            Q.Fine=>55,Q.Excellent=>12+visitors.board.precision/12,
            Q.Epic=>3+visitors.board.precision/40,>=Q.Legendary=>1,_=>100};
        if(line.Gear.rank>=5)chance=Math.Max(1,chance/3);
        return rng.Next(100)<chance;
    }

    private string Negotiate(Visitor v,VisitUnit u,VisitExtra x)
    {
        int cost=v.deal.SwapCost(u,x);
        if(!CanInteract(v,u,cost) || !u.extras.Contains(x) || x.changed) return "无法再次协商";
        var rng=new Random(v.deal.seed);
        rng.Next();
        var alt=RollExtra(v,u,rng,guilds.forge,x);
        if(alt==null) return "暂无其他适用条件，未消耗充能";
        InteractionRoll(v.deal,cost);
        alt.changed=true;
        u.extras[u.extras.IndexOf(x)]=alt;
        u.RepriceQuality(v.deal);
        return "已改为 "+u.Label(alt);
    }

    private string Recommend(Visitor v,VisitUnit u)
    {
        var d=v.deal;
        int cost=d.RefreshCost(u);
        if(!CanInteract(v,u,cost) || !d.CanRefresh(u)) return "本项无法再推荐商品";
        var rng=new Random(d.seed);
        rng.Next();
        for(int i=0;i<10;i++)
        {
            var alt=MakeUnit(v,u.kind,rng,Math.Max(1,guilds.forge),u.extras.Count);
            if(alt.kind!=u.kind || alt.extras.Count!=u.extras.Count || alt.Caption==u.Caption) continue;
            InteractionRoll(d,cost);
            alt.pitched=true;
            alt.repeated=u.pitched;
            alt.haggled=u.haggled;
            alt.adjustment=u.adjustment;
            alt.asked=u.asked;
            alt.more=u.more;
            for(int j=0;j<alt.extras.Count;j++) alt.extras[j].changed=u.extras[j].changed;
            d.units[d.units.IndexOf(u)]=alt;
            v.grade=d.units.Max(a=>a.order.grade);
            v.duration=d.units.Max(a=>a.order.duration);
            SyncDeal(v);
            return "推荐成功，需求已刷新为 "+alt.Caption;
        }
        return "暂无其他适用需求，未消耗充能";
    }
    private string AskForGoods(Visitor v,VisitUnit u)
    {
        if(!CanInteract(v,u,v.deal.AskCost(u)) || !u.Selling || u.asked) return "无法再次求购";
        u.asked=true;
        var rng=InteractionRoll(v.deal,v.deal.AskCost(u));
        int k=rng.Next(100);
        if(k<25) return "访客没有更多存货";
        if(k<60 && u.drawing==null && u.Sale.product is not (GuildProduct.Plan or GuildProduct.Chest))
            u.more=RepeatLot(u.Sale);
        else
        {
            var o=new Visitor{tier=Math.Min(7,u.order.tier+(k>=85?1:0)),office=v.office};
            u.more=VisitorLot(o,k>=97?GuildProduct.Relic:u.Sale.product,rng,true);
            u.more.price=Math.Max(u.more.price,VisitorPriceFloor(u.more));
        }
        return "还有一份货物可单独购买，不计入委托。";
    }
}
