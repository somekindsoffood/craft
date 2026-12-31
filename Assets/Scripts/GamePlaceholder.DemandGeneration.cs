using System;
using System.Collections.Generic;
using System.Linq;
using Q=EquipmentQuality;
using static GuildProduct;
using S=ShopSign;
using N=ShopNotice;

public sealed partial class GamePlaceholder
{
    private static int DemandRoll(Random rng,params int[] weights)
    {
        int k=rng.Next(weights.Sum());
        for(int i=0;i<weights.Length;i++) if((k-=weights[i])<0) return i;
        return 0;
    }

    private static int UnitCount(Visitor v,Random rng) => 1+(v.type switch {
        VisitorType.Hero=>v.hero.rank switch {
            1=>DemandRoll(rng,0,85,15),2=>DemandRoll(rng,0,65,30,5),
            3=>DemandRoll(rng,0,40,40,15,5),_=>DemandRoll(rng,0,20,35,30,15)},
        VisitorType.Lord=>v.style<2?DemandRoll(rng,15,35,35,15):DemandRoll(rng,0,15,30,35,20),
        VisitorType.Guild=>v.style switch {
            0=>DemandRoll(rng,35,45,20),1=>DemandRoll(rng,15,40,30,15),
            2=>DemandRoll(rng,5,25,40,25,5),_=>DemandRoll(rng,0,10,35,35,20)},
        _=>v.style switch {0=>DemandRoll(rng,65,30,5),1=>DemandRoll(rng,40,40,18,2),_=>DemandRoll(rng,20,40,30,10)}
    });

    private static int ExtraCount(Visitor v,Random rng) => v.type switch {
        VisitorType.Hero=>DemandRoll(rng,0,v.hero.rank<=2?80:55,v.hero.rank<=2?20:45),
        VisitorType.Lord=>DemandRoll(rng,20,50,30),
        VisitorType.Guild=>v.style<2?DemandRoll(rng,30,50,20):DemandRoll(rng,15,45,40),
        _=>v.style switch {0=>DemandRoll(rng,65,30,5),1=>DemandRoll(rng,45,45,10),_=>DemandRoll(rng,25,50,25)}
    };

    private static DemandKind DemandType(Visitor v,Random rng)
    {
        var offer=v.deal.offer;
        int Pick(int buy,int sale,int service)
        {
            int a=offer.sign switch {S.万货商行=>82,S.精工修造=>80,S.七曜珠宝 or S.星环秘坊=>90,_=>100};
            int b=offer.sign==S.万货商行?170:100;
            int c=(offer.sign==S.精工修造?184:100)+40*offer[N.来料加工];
            return DemandRoll(rng,buy*a,sale*b,service*c);
        }
        return (DemandKind)(v.office?.kind switch {
        Guild.Mine=>Pick(40,50,10),Guild.Forest=>Pick(45,45,10),
        Guild.Forge=>Pick(45,20,35),Guild.Jewel=>Pick(30,35,35),
        Guild.Magic=>Pick(30,30,40),Guild.Knight=>Pick(65,10,25),
        Guild.Explorer=>Pick(40,45,15),Guild.Lord=>Pick(70,15,15),
        _=>v.hero!=null?Pick(45,20,35):v.style switch {
            0=>Pick(75,20,5),1=>Pick(65,20,15),_=>Pick(55,20,25)}
    });
    }

    private EquipmentDefinition ShopPlan(Visitor v,List<EquipmentDefinition> pool,Func<EquipmentDefinition,int> weight,Random rng)
    {
        var offer=v.deal.offer;
        var board=visitors.board;
        bool display=board.exhibits.Count>0 && rng.Next(100)>=40;
        var stock=offer[N.库存清仓]==0?null:inventory.GetItems()
            .Where(x=>x.equipment!=null && !x.equipment.isBroken && !x.equipment.isLocked)
            .Select(x=>x.equipment.definitionId).ToHashSet();
        return WeightedVisit(pool,p=>
        {
            int add=display?board.GearAppeal(p,KnownTraits(p.id)):0;
            if(stock?.Contains(p.id)==true) add+=60*offer[N.库存清仓];
            if(KnownTraits(p.id).Level(BlueprintTrait.制式)>=0) add+=40*offer[N.军备供应];
            return weight(p)*(100+add);
        },rng);
    }

    private void ShopQuote(Visitor v,VisitUnit u,Random rng,int stage)
    {
        var o=u.order;
        var offer=v.deal.offer;
        var sign=offer.sign;
        if(u.kind==DemandKind.加工)
        {
            if(sign==S.精工修造) o.rate=VisitUnit.Round(o.rate*1.10);
            return;
        }
        o.rate=VisitUnit.Round(o.rate*(100+(sign==S.珍品阁?14:0)+3*offer[N.精品专售])/100d);
        var l=u.Line;
        if(l.Gear==null) return;
        int quality=20*offer[N.精品专售]+(sign==S.珍品阁?55:sign==S.皇家御造 && v.type==VisitorType.Lord?35:0);
        void Reroll(bool lower)
        {
            var roll=o.hero!=null?Visitor.HeroQuality(o.hero.rank,rng.Next(10000)):o.office!=null?
                guilds.OrderQuality(o.office,o.tier,rng.Next(10000)):Visitor.Minimum(o.style,rng.Next(100));
            if(stage<6 && roll>Q.Legendary || Today<450 && roll==Q.Holy) roll=Q.Legendary;
            if(lower?roll<l.quality:roll>l.quality) l.quality=roll;
            l.itemValue=EquipmentQualityRules.Price(l.Gear.value,l.quality,0);
        }
        if(ShopBoard.DisplayPreference.Roll(visitors.board.Preference.gear,rng)) Reroll(false);
        if(sign==S.平价铁铺 || quality>0 && rng.Next(100)<quality) Reroll(sign==S.平价铁铺);
        if(o.hero!=null) return;
        if(o.office!=null && l.quality>=Q.Epic) {l.amount=1;return;}
        int quantity=100+15*offer[N.大宗订单]+(sign==S.平价铁铺?35:sign==S.珍品阁?-20:
            sign==S.百炼军械 && v.type==VisitorType.Soldier?21:0);
        l.amount=Math.Max(1,VisitUnit.Round(l.amount*quantity/100d));
        if(l.finish!=FinishRequest.Plain) l.amount=Math.Min(2,l.amount);
    }

    private EquipmentDefinition[] IntroEquipment(Random rng)
    {
        var stock=inventory.GetItems().Where(i=>i.equipment is { isBroken:false, isLocked:false } e &&
            e.quality>=Q.Poor && e.decorationStyleRank==0 && e.socketedGems.Count==0 && e.socketedRunes.Count==0)
            .Select(i=>i.equipment.definitionId).ToHashSet();
        return EquipmentRegistry.Definitions.Where(d=>d.rank==1)
            .OrderByDescending(d=>stock.Contains(d.id))
            .ThenByDescending(d=>SupplyPriority(d))
            .ThenByDescending(d=>BlacksmithWorkshopSystem.GetMaterialCraftableCount(d,inventory)>0)
            .ThenBy(d=>d.materialRequirements.Sum(m=>m.amount))
            .ThenBy(_=>rng.Next()).Take(2).ToArray();
    }

    private void BuildDemands(Visitor v,Random rng,int stage,bool intro=false)
    {
        var d=v.deal;
        var starter= intro ? IntroEquipment(rng) : null;
        int n=intro ? 2 : UnitCount(v,rng);
        if(!intro && n<5 && d.offer[N.薄利多销]>0 && rng.Next(100)<10*d.offer[N.薄利多销]) n++;
        int reference=EquipmentRegistry.Definitions.Where(x=>x.rank==v.tier).Select(x=>x.value).DefaultIfEmpty(100).Max();
        int scale=v.type switch {VisitorType.Lord=>14,VisitorType.Soldier=>7,VisitorType.Guild=>6,_=>4};
        d.budget=VisitUnit.Round(reference*scale*new[]{1,1.45,1.85,2.2,2.5}[n-1]*rng.Next(85,201)/100d);
        if(d.Has(GuestNature.富有)) d.budget=VisitUnit.Round(d.budget*1.6);
        if(d.Has(GuestNature.拮据)) d.budget=VisitUnit.Round(d.budget*.7);
        var template=v.lines.FirstOrDefault();
        v.lines.Clear();
        int ExpectedCost(VisitUnit u)=>u.value+u.extras.Sum(x=>x.offer?.price??x.coins);
        int spent=0;
        for(int i=0;i<n;i++)
        {
            if(intro)
            {
                var gear=starter[i];
                var line=new VisitorLine{id=gear.id,amount=1,quality=Q.Poor,itemValue=EquipmentQualityRules.Price(gear.value,Q.Poor,0)};
                d.units.Add(MakeUnit(v,DemandKind.采购,rng,stage,0,line,intro:true));
                continue;
            }
            int extras=ExtraCount(v,rng);
            var kind=i==0 && (v.hero!=null || v.type==VisitorType.Lord) ? DemandKind.采购:DemandType(v,rng);
            var u=MakeUnit(v,kind,rng,stage,extras,i==0?template:null);
            if(i>0 && spent+ExpectedCost(u)>d.budget && rng.Next(100)<65)
            {
                var alt=MakeUnit(v,kind,rng,stage,extras);
                if(ExpectedCost(alt)<ExpectedCost(u)) u=alt;
            }
            spent+=ExpectedCost(u);
            d.units.Add(u);
        }
        v.grade=d.units.Max(u=>u.order.grade);
        v.duration=d.units.Max(u=>u.order.duration);
        v.name??=v.hero?.displayName??"巡逻兵";
        if(!intro) v.story=DealStory(v);
        RollGuestGift(v,rng);
        SyncDeal(v);
    }

    private bool VisitSkill(string branch,int rank)
    {
        var tree=ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing).branches.Find(x=>x.id==branch);
        return tree!=null && blacksmithWorkshop.Artisan?.GetSkillLevel(tree.nodes[rank-1].id,SkillType.Production)>0;
    }

    private VisitUnit MakeUnit(Visitor v,DemandKind kind,Random rng,int stage,int count,
        VisitorLine first=null,bool intro=false)
    {
        var o=new Visitor{type=v.type,name=v.name,office=v.office,hero=v.hero,tier=v.tier,style=v.style,
            staysUntil=v.staysUntil,rate=v.rate,soldierId=v.soldierId};
        var u=new VisitUnit{kind=kind,order=o,arrival=v.deal.arrival};
        if(u.Selling)
        {
            StockVisitor(o,rng,v.deal.offer);
            var sale=o.wares.FirstOrDefault(l=>!v.deal.units.Any(a=>a.Line!=null && l.goods.Any(x=>
                (x.equipment?.definitionId??x.item?.definitionId)==a.Line.id)))??o.wares[0];
            o.wares.Clear();
            if(sale.product==Plan && (v.hero!=null || v.deal.units.Exists(a=>a.Sale?.product==Plan)))
                sale=VisitorLot(o,Star,rng,true);
            sale.price=Math.Max(VisitorPriceFloor(sale),sale.price);
            o.wares.Add(sale);
            if(stage>=3 && rng.Next(100)<(v.office?.kind==Guild.Forge?15:4))
            {
                u.drawing=DecorationDesign.Create((DecorationRace)rng.Next(3),blacksmithWorkshop.Designs);
                sale.product=GuildProduct.Decor;
                sale.goods.Clear();
                sale.price=GuildOffice.Scale(75*u.drawing.uses,o.tier);
            }
            u.value=sale.price;
            o.duration=1;
        }
        else
        {
            if(first!=null) o.lines.Add(first);
            else if(kind!=DemandKind.采购 || !RequestFinishedGoods(o,rng,inventory,stage))
            {
                var slots=UnitRegistry.Units.FirstOrDefault(x=>x.id==v.soldierId)?.equipmentSlots;
                var used=v.deal.units.Select(x=>x.Line?.id).ToHashSet();
                var plans=EquipmentRegistry.Definitions.Where(x=>x.rank<=stage && (slots==null ||
                    slots.Any(s=>FitsPlan(s,x)))).ToArray();
                if(plans.Length==0) plans=EquipmentRegistry.Definitions.Where(x=>x.rank==1).ToArray();
                var known=plans.Where(x=>inventory.Blueprints.HasBlueprint(x.id)).ToArray();
                if(known.Length>0) plans=known;
                var unique=plans.Where(x=>!used.Contains(x.id)).ToArray();
                if(unique.Length>0) plans=unique;
                int distance=plans.Min(x=>Math.Abs(v.tier-x.rank));
                var plan=ShopPlan(v,plans.Where(x=>Math.Abs(v.tier-x.rank)==distance).ToList(),
                    x=>v.deal.PlanWeight(v,x,KnownTraits(x.id))*(v.office!=null && Favours(v.office.kind,x.category)?3:1),rng);
                var l=new VisitorLine{id=plan.id,amount=1};
                if(o.hero!=null) l.quality=Visitor.HeroQuality(o.hero.rank,rng.Next(10000));
                else if(o.office!=null)
                {
                    l.quality=guilds.OrderQuality(o.office,plan.rank,rng.Next(10000));
                    l.amount=l.quality>=Q.Epic?1:o.type==VisitorType.Lord?rng.Next(5,11+5*o.style):rng.Next(1,4+o.style);
                }
                else {l.quality=Visitor.Minimum(o.style,rng.Next(100));l.amount=Visitor.Quantity(plan.rank,rng);}
                if(stage<6 && l.quality>Q.Legendary || Today<450 && l.quality==Q.Holy) l.quality=Q.Legendary;
                o.tier=plan.rank;
                if(kind==DemandKind.采购 && o.type!=VisitorType.Soldier) AddFinish(l,o,stage,During(SeasonEvent.Festival),rng,v.deal.offer);
                l.itemValue=EquipmentQualityRules.Price(plan.value,l.quality,0);
                o.lines.Add(l);
            }
            if(kind==DemandKind.加工 && !PrepareService(u,rng,stage,v.deal.offer)) u.kind=DemandKind.采购;
            var line=u.Line;
            var traits=KnownTraits(line.id);
            if(u.kind==DemandKind.采购 && v.deal.Has(GuestNature.虚荣) &&
                (traits.Level(BlueprintTrait.时尚)>=0 || traits.Level(BlueprintTrait.奢华)>=0))
                o.rate=VisitUnit.Round(o.rate*1.2);
            if(!intro) ShopQuote(v,u,rng,stage);
            int sum=line.itemValue*line.amount;
            if(u.kind==DemandKind.加工)
                sum=Math.Max(GuildOffice.Scale(35,o.tier),sum-u.supplied.Sum(x=>GuildBranch.Value(x)*x.quantity)
                    +sum*(15+5*rng.Next(6))/100);
            double increase=u.kind==DemandKind.加工 ? 1.10 : v.type switch
            {
                VisitorType.Hero=>1.15, VisitorType.Lord=>1.12, VisitorType.Guild=>1.08,
                _=>1.08+.02*v.style
            };
            u.value=VisitUnit.Round(VisitorValue(o,sum)*1.2*increase);
            int grade=(o.tier-1)/3+(line.amount>=5?1:0)+(line.amount>=10?1:0)
                +Math.Max(0,(int)line.quality-(int)Q.Fine)+(line.finish!=FinishRequest.Plain || u.kind==DemandKind.加工?1:0);
            o.grade=Math.Min(4,Math.Max(o.style,grade));
            o.duration=Math.Min(5,1+grade+(count==2?1:0));
            if(u.kind==DemandKind.加工) o.duration=Math.Max(2,o.duration);
            if(v.deal.Has(GuestNature.耐心)) o.duration=Math.Min(5,o.duration+1);
            if(intro)
            {
                o.duration=4;
                u.extras.Add(new VisitExtra{kind=ExtraKind.加急,label="提前 1 回合交齐",target=1,coins=Math.Max(1,u.value/10)});
            }
            o.fame=new[]{3,6,10,16,25}[o.grade];
            VisitorRewards(o,rng,v.deal.offer);
        }
        for(int i=0;i<count;i++)
        {
            var term=RollExtra(v,u,rng,stage);
            if(term!=null) u.extras.Add(term);
        }
        u.RepriceQuality(v.deal);
        return u;
    }

    private bool PrepareService(VisitUnit u,Random rng,int stage,ShopOffer offer)
    {
        var o=u.order;
        var l=u.Line;
        int rank=o.tier;
        var choices=new List<ServiceKind>();
        void Add(ServiceKind k,Guild g) {choices.Add(k);if(o.office?.kind==g) choices.AddRange(Enumerable.Repeat(k,4));}
        if(VisitSkill("craftsmanship",rank)) {Add(ServiceKind.精锻,Guild.Forge);Add(ServiceKind.凹槽,Guild.Jewel);}
        if(VisitSkill("runes",rank)) {Add(ServiceKind.刻印,Guild.Magic);Add(ServiceKind.扩槽,Guild.Magic);Add(ServiceKind.附魔,Guild.Magic);}
        if(VisitSkill("gem",rank)) {Add(ServiceKind.镶嵌,Guild.Jewel);if(stage>=3) Add(ServiceKind.换宝石,Guild.Jewel);}
        if(VisitSkill("art",rank)) Add(ServiceKind.装饰,Guild.Forest);
        var gems=GemRegistry.Definitions.Where(x=>x.rank<=Math.Min(5,stage) && VisitSkill("gem",x.rank) && inventory.Blueprints.HasBlueprint(x.id)).ToArray();
        if(gems.Length>0) Add(ServiceKind.宝石加工,Guild.Jewel);
        if(blacksmithWorkshop.CanDesign) Add(ServiceKind.风格设计,Guild.Forest);
        if(choices.Count==0) return false;
        l.service=WeightedVisit(choices,offer.ServiceRate,rng);
        l.amount=1;
        if(l.service==ServiceKind.风格设计)
        {
            l.target=rng.Next(3);
            l.id=$"deco_item_{l.target}_4";
            l.requestedName=DecorationRegistry.RaceLabel((DecorationRace)l.target)+"风格设计图";
            l.materialQuality=ItemQuality.None;
            var mat=ItemRegistry.CreateInstance(l.id);
            l.itemValue=Math.Max(80,mat.value);
            u.supplied.Add(mat.ToInventoryItem());
            return true;
        }
        if(l.service==ServiceKind.宝石加工)
        {
            var gem=gems[rng.Next(gems.Length)];
            if(ShopBoard.DisplayPreference.Roll(visitors.board.Preference.gem,rng))
            {
                var other=gems[rng.Next(gems.Length)];
                if(other.rank>gem.rank) gem=other;
            }
            l.id=gem.id;l.itemValue=gem.value;l.requestedName=gem.displayName;l.materialQuality=ItemQuality.None;
            foreach(var m in gem.materialRequirements)
            for(int i=0;i<m.amount;i++) u.supplied.Add((GemRegistry.Find(m.definitionId)!=null?
                GemRegistry.CreateInstance(m.definitionId,null):ItemRegistry.CreateInstance(m.definitionId)).ToInventoryItem());
            return true;
        }
        var e=l.Gear.CreateInstance();
        l.quality=(Q)Math.Clamp((int)l.quality,2,4);
        e.SetQuality(l.quality);
        e.processingPoints=3;
        switch(l.service)
        {
            case ServiceKind.精锻:
                if(l.quality<Q.Fine) l.quality=Q.Fine;
                e.SetQuality(l.quality-1);break;
            case ServiceKind.凹槽:l.target=Math.Min(5,1+stage/2);e.socketCount=l.target-1;break;
            case ServiceKind.刻印:l.target=Math.Min(20,stage+2);e.magicCapacity=l.target-1;break;
            case ServiceKind.扩槽:l.target=Math.Min(7,1+stage/2);e.runeSlotCount=l.target-1;break;
            case ServiceKind.镶嵌:case ServiceKind.换宝石:
                l.finish=FinishRequest.Gem;l.level=1+stage/3;e.socketCount=l.level;
                if(l.service==ServiceKind.换宝石)
                {e.socketedGems.Add(GemRegistry.CreateInstance(GemRegistry.Definitions.First(g=>g.rank==1).id,null));e.socketedCount=1;}
                break;
            case ServiceKind.附魔:l.finish=FinishRequest.Rune;l.level=1;e.runeSlotCount=2;e.magicCapacity=6;break;
            case ServiceKind.装饰:l.finish=FinishRequest.Decoration;e.decorationPoints=2;break;
        }
        l.itemValue=EquipmentQualityRules.Price(l.Gear.value,l.quality,0);
        // 通用军备服务允许小批量，宝石与风格仍逐件验收。
        if(o.hero==null && l.service is ServiceKind.精锻 or ServiceKind.凹槽 or ServiceKind.刻印 or ServiceKind.扩槽)
            l.amount=rng.Next(1,rank<=3?4:3);
        u.supplied.Add(e.ToInventoryItem());
        for(int i=1;i<l.amount;i++) u.supplied.Add(e.Duplicate().ToInventoryItem());
        return true;
    }
}
