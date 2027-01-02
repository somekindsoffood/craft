using System;
using System.Collections.Generic;
using System.Linq;
using Random=System.Random;
using static GuildProduct;

public sealed partial class GamePlaceholder
{
    private static readonly GuildProduct[][] tradeGoods={
        new[]{Ore,Crystal,GuildProduct.Kit}, new[]{Hide,Fur,Bone,Blood,Decor},new[]{GuildProduct.Kit,Star,Plan},
        new[]{Raw,Stone},new[]{Rune,Crystal,Soul},new[]{Gear,Plan,GuildProduct.Kit},
        new[]{Chest,Raw,Stone},new[]{GuildProduct.Kit,Ore,Timber,Gear,Plan}
    };
    private GuildLot VisitorLot(Visitor v,GuildProduct p,Random rng,bool sale)
    {
        var issuer=v.office ?? new GuildOffice{kind=Guild.Explorer};
        int tier=v.tier;
        if(p==Plan)
        {
            var missing=EquipmentRegistry.Definitions.Where(d=>d.rank<=tier && !inventory.Blueprints.HasBlueprint(d.id)).ToList();
            if(missing.Count==0) p=GuildProduct.Kit;
            else tier=missing.Max(d=>d.rank);
        }
        var lot=GuildSupply.Roll(issuer,0,inventory,rng,sale,-1,p,tier);
        if(p==Plan && lot.OwnedPlan(inventory)) return VisitorLot(v,GuildProduct.Kit,rng,sale);
        return lot;
    }

    // 宝箱和部分特殊物品的交易区标价为零。按位阶设置底价。
    private static int VisitorPriceFloor(GuildLot lot)=>lot.product switch {
        Chest=>GuildOffice.Scale(TreasureChest.SizeLabel(lot.goods[0].item.definitionId)=="小型"?350:650,lot.tier),
        Relic=>GuildOffice.Scale(600,lot.tier),
        Plan or GemPlan or Star=>lot.goods.Sum(x=>GuildBranch.Value(x)*x.quantity), _=>1
    };

    private void StockVisitor(Visitor v,Random rng,ShopOffer offer)
    {
        var pool=v.office!=null ? tradeGoods[(int)v.office.kind] :
            v.hero!=null ? new[]{Raw,Stone,Rune,Gear,Chest} :
            v.style==0 ? new[]{Ore,Timber,Hide,Gear} :
            v.style==1 ? new[]{Ore,Fur,GuildProduct.Kit,Raw} : new[]{Bone,Blood,GuildProduct.Kit,Rune,Stone};
        int n=v.office!=null ? rng.Next(2,6) : rng.Next(1,v.style==0 && v.hero==null?3:4);
        if(During(SeasonEvent.Trade)) n++;
        for(int i=0;i<n;i++)
        {
            int raw=offer[ShopNotice.收购原料],rare=offer[ShopNotice.收购珍品];
            var p=WeightedVisit(pool,x=>100+(x<GuildProduct.Building?50*raw:x is Raw or Stone or Chest?40*rare:0),rng);
            bool relic=v.hero!=null || v.style>=2;
            int special=During(SeasonEvent.Trade)?12:5;
            if(relic && rare>0) special=VisitUnit.Round(special*(1+.4*rare));
            if(rng.Next(100)<special) p=relic?Relic:Plan;
            var lot=VisitorLot(v,p,rng,true);
            if(lot.product==Plan && v.wares.Any(x=>x.product==Plan && x.goods[0].item.definitionId==lot.goods[0].item.definitionId)) continue;
            int rate=v.office!=null?rng.Next(85,111):v.hero!=null?rng.Next(90,131):
                v.style==0?rng.Next(70,96):v.style==1?rng.Next(80,111):rng.Next(95,121);
            if(lot.product is Relic or Chest or Plan) rate=Math.Max(100,rate);
            int floor=VisitorPriceFloor(lot);
            lot.price=Math.Max(floor,lot.price*rate/100);
            v.wares.Add(lot);
        }
    }

    private void VisitorRewards(Visitor v,Random rng,ShopOffer offer)
    {
        int chance=v.office!=null ? new[]{15,30,50,75,100}[v.grade] :
            v.hero!=null ? v.hero.rank*10+5 : new[]{10,25,45}[v.style];
        if(rng.Next(100)>=chance) return;
        int roll=rng.Next(100);
        GuildProduct p;
        if(v.office!=null)
        {
            var pool=tradeGoods[(int)v.office.kind];
            if(roll>=80 && roll<90)
            {
                v.prize.Add(ItemRegistry.CreateInstance(v.office.Seal).ToInventoryItem());
                return;
            }
            if(v.office.kind==Guild.Explorer && roll<20)
            {
                v.prize.Add(ItemRegistry.CreateInstance(ItemRegistry.EventPriorityScroll).ToInventoryItem());
                return;
            }
            p=roll>=95?Plan:roll>=90?Star:roll>=60?pool[pool.Length-1]:pool[rng.Next(pool.Length)];
        }
        else if(v.hero!=null) p=roll<30?Ore:roll<50?GuildProduct.Kit:roll<65?Stone:roll<80?Rune:roll<90?Chest:roll<95?Plan:Relic;
        else p=roll<35?(GuildProduct)rng.Next(8):roll<55?GuildProduct.Kit:roll<70?Decor:roll<80?Raw:
                roll<88?Star:roll<93?Rune:roll<97?Chest:roll<99?Plan:v.style==0?Ore:Relic;
        if(offer.sign==ShopSign.冒险者之家 && rng.Next(100)<14) p=Chest;
        var prize=VisitorLot(v,p,rng,false);
        foreach(var x in prize.goods)
        {
            if(v.type==VisitorType.Soldier && x.quantity>1) x.quantity=Math.Max(1,x.quantity/4);
            v.prize.Add(x);
        }
    }

    private string BuyVisitorLot(Visitor v,GuildLot lot)
    {
        if((!visitors.Waiting(v) && !visitors.accepted.Contains(v)) || !v.wares.Contains(lot) ||
            lot.sold || lot.OwnedPlan(inventory)) return "商品已售出或已学习";
        if(gold<lot.price) return "金币不足";
        if(!inventory.CanStoreBatch(lot.goods.Where(x=>BlueprintOffer.Find(x.item?.definitionId)==null))) return "基地仓库空间不足，未扣款";
        lot.sold=true;
        gold-=lot.price;
        foreach(var x in lot.goods)
        {
            if(BlueprintOffer.Find(x.item?.definitionId) is BlueprintOffer plan) inventory.Blueprints.Grant(plan.id);
            else if(TreasureChest.IsChest(x.item?.definitionId)) TreasureChest.Award(inventory,x,craftBlessing);
            else inventory.Receive(x);
        }
        if(v.lines.Count==0 && v.wares.All(x=>x.sold)) visitors.Remove(v);
        return "商品已送至基地仓库";
    }

    private int VisitLimit(VisitorType type) => type switch {
        VisitorType.Soldier=>4+(inventory.Counter.OpenSlots-1)*8/5,
        VisitorType.Hero=>2+(inventory.Counter.OpenSlots-1)/2,
        _=>guilds.Capacity
    };
    private int VisitCount(VisitorType type) => type is VisitorType.Guild or VisitorType.Lord ?
        guilds.Active:visitors.accepted.Count(x=>x.type==type);

    private bool AcceptVisit(Visitor v)
    {
        if(v.deal!=null || !visitors.Waiting(v) || v.lines.Count==0 || VisitCount(v.type)>=VisitLimit(v.type)) return false;
        v.due=Today+v.duration;
        visitors.accepted.Add(v);
        return true;
    }
    private static int VisitPenalty(Visitor v) => v.office==null?0:v.type==VisitorType.Lord?Math.Min(10,3+v.grade*2):Math.Min(8,2+v.grade*2);
    private void CancelVisit(Visitor v,bool expired=false)
    {
        if(v.deal!=null || v.Complete || !visitors.Remove(v) || v.due==0) return;
        foreach(var x in v.held) inventory.Receive(x);
        v.held.Clear();
        int penalty=VisitPenalty(v);
        if(v.office?.lord!=null) v.office.lord.LoseReputation(penalty);
        else if(v.office!=null) v.office.reputation=Math.Max(0,v.office.reputation-penalty);
        if(expired) AlertPlayer($"{v.Title} 的委托已过期，已提交物品退回基地"+(penalty>0?$"，声望 −{penalty}":""));
    }

    // 预览和交付共用同一批次，先算完整清单，柜台即时交付不允许只扣一部分。
    private sealed class DeliveryBatch
    {
        internal List<(VisitorLine line,InventoryItem item,int count)> picks=new();
        internal int missing;
        internal int quote, orderValue, fame;
        internal bool Ready => missing==0;
        internal int Count(VisitorLine line)=>picks.Where(x=>x.line==line).Sum(x=>x.count);
    }
    // 绿色标识和委托簿计数只查数量，完整的逐件排序只在打开订单时进行。
    // 每张订单由不重复的图纸或一个物品组成。
    private bool VisitLineReady(VisitorLine line)
    {
        int left=line.Left;
        if(left<=0) return true;
        foreach(var x in visitorStock ?? inventory.GetItems())
        {
            if(Learning && line==apprentice.guests[2]?.deal?.units[0].Line &&
                !LessonItemAllowed(apprentice.guests[2].deal.units[0].order,x)) continue;
            if(line.Matches(x,EquipmentQuality.Holy,true)) left-=x.quantity;
            if(left<=0) return true;
        }
        return false;
    }

    private bool VisitReady(Visitor v) => v.deal==null?v.lines.Count>0 && v.lines.TrueForAll(VisitLineReady):
        v.AwaitingRecruitment || v.deal.units.Any(u=>!u.closed && !u.Selling &&
            (u.Design?MatchingDesign(u)!=null:VisitLineReady(u.Line)));
    private List<InventoryItem> visitorStock;
    private DeliveryBatch PreviewVisit(Visitor v,EquipmentQuality cap=EquipmentQuality.Holy,bool extras=false,
        Dictionary<InventoryItem,int> selected=null,List<InventoryItem> previewStock=null)
    {
        var batch=new DeliveryBatch();
        var taken=new Dictionary<InventoryItem,int>();
        // 同屏委托共用本次柜台绘制的库存，确认提交时仍重新读取背包。
        var stock=previewStock??inventory.GetItems();
        // 委托报价由要求的品质和总数量确定，不随库存、分批交付或手选高品质物品变化。
        int sum=v.lines.Sum(line=>line.amount*(line.itemValue>0 ? line.itemValue :
            line.Gear is EquipmentDefinition d ? EquipmentQualityRules.Price(d.value,line.quality,0) :
            Math.Max(2,ItemRegistry.Find(line.id)?.value??0)));
        foreach(var line in v.lines)
        {
            int left=line.Left;
            if(left<=0) continue;
            foreach(var x in stock.Where(x=>line.Matches(x,cap,extras) && LessonItemAllowed(v,x))
                .OrderByDescending(x=>PreferLessonFine(v) && x.equipment?.quality>=EquipmentQuality.Fine)
                .ThenBy(x=>x.equipment!=null?(int)x.equipment.quality:(int)x.item.quality).ThenBy(GuildBranch.Value))
            {
                taken.TryGetValue(x,out int used);
                int available=x.quantity;
                if(selected!=null && (!selected.TryGetValue(x,out available) || available>x.quantity)) continue;
                int n=Math.Min(available-used,left);
                if(n<=0) continue;
                batch.picks.Add((line,x,n));
                taken[x]=used+n;
                left-=n;
                if(left==0) break;
            }
            batch.missing+=left;
        }
        batch.orderValue=VisitorValue(v,sum);
        batch.quote=VisitorCash(batch.orderValue);
        if(v.office!=null && (v.office.lord==null || v.office.lord.ActiveCity))
            batch.fame=Math.Min(craftBlessing.VisitorReward(v.fame),Math.Max(0,1000-v.office.Fame));
        return batch;
    }
    private static int VisitorValue(Visitor v,int value) =>
        Math.Max(1,(int)Math.Round((double)value*v.rate/100));
    // 在原金币结算结果上增加 20%，按整单四舍五入。贡献、声望和丰饶充能仍按原值。
    private int VisitorCash(int baseValue)
    {
        long original=craftBlessing.VisitorReward(baseValue);
        return (int)Math.Min(int.MaxValue,(original*6+2)/5);
    }

    private void AwardVisitorPrize(InventoryItem x,double? multiplier=null)
    {
        int count=VisitUnit.Round((multiplier??craftBlessing.VisitorMultiplier)*x.quantity);
        if(BlueprintOffer.Find(x.item?.definitionId) is BlueprintOffer plan)
        {
            if(!inventory.Blueprints.HasBlueprint(plan.id))
            {
                inventory.Blueprints.Grant(plan.id);
                count--;
            }
            if(count>0) inventory.Receive(ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId).ToInventoryItem(count*3));
        }
        else if(x.equipment!=null)
        {
            for(int i=0;i<count;i++) inventory.Receive(i==0?x:x.equipment.Duplicate().ToInventoryItem());
        }
        else if(TreasureChest.IsChest(x.item?.definitionId))
        {
            for(int i=0;i<count;i++)
                TreasureChest.Award(inventory,i==0?x:ItemRegistry.CreateInstance(x.item.definitionId).ToInventoryItem(),craftBlessing);
        }
        else if(x.item.IsStackable) inventory.Receive(x.item.ToInventoryItem(count));
        else
        {
            for(int i=0;i<count;i++)
            {
                var item=x.item.Copy();
                if(i>0) item.instanceId=Guid.NewGuid().ToString("N");
                inventory.Receive(item.ToInventoryItem());
            }
        }
    }

    private string DeliverVisit(Visitor v,EquipmentQuality cap,bool extras,bool? recruit=null,
        Dictionary<InventoryItem,int> selected=null)
    {
        bool accepted=visitors.accepted.Contains(v);
        if(v.deal!=null || (!accepted && !visitors.Waiting(v)) || v.lines.Count==0) return "订单已失效";
        var batch=PreviewVisit(v,cap,extras,selected);
        // 必须逐件验证手选数量，不能用另一件同款自动补足。
        if(selected!=null && (selected.Count==0 || selected.Values.Any(n=>n<=0) ||
            batch.picks.Sum(p=>p.count)!=selected.Values.Sum())) return "选择已变化，请重新确认";
        bool join=recruit==true;
        if(!batch.Ready && (!accepted || join || batch.picks.Count==0)) return "可交付物品不足";
        if(join && (v.hero==null || playerTeams.Base==null)) return "无法招募";
        foreach(var pick in batch.picks)
        {
            var x=pick.item;
            var detached=x.equipment!=null ? x.equipment.ToInventoryItem() : x.item.Copy().ToInventoryItem(pick.count);
            if(detached.item!=null && x.quantity>pick.count)
                detached.item.instanceId=Guid.NewGuid().ToString("N");
            if(!inventory.TryRemoveItemQuantity(x,pick.count)) return "库存变化，请重新确认";
            v.held.Add(detached);
            pick.line.delivered+=pick.count;
        }
        if(!v.Complete) return "已暂存本批物品。";
        // 实物已交齐，确认前由柜台保管。读档或重开窗口时由订单本身恢复选择。
        if(v.AwaitingRecruitment && !recruit.HasValue) return "";
        return SettleVisit(v,batch,join);
    }

    private string SettleVisit(Visitor v,DeliveryBatch batch,bool recruit)
    {
        if(!v.Complete || (!visitors.accepted.Contains(v) && !visitors.Waiting(v))) return "订单已失效";
        if(recruit)
        {
            if(v.hero==null) return "无法招募";
            if(playerTeams.Recruit(playerTeams.Base,v.hero)==null) return "无法招募，请检查基地";
            visitors.introHeroes=VisitorBook.IntroLimit;

        }
        visitors.Remove(v);
        CraftAudio.Play(Cue.CommissionReward);
        int amount=batch.quote;
        CommissionPaid(amount,v.lines.Count>0?v.lines[0].id:null,v);
        EarnGold(amount);
        ledger.sales+=amount;
        string result=(recruit?v.hero.displayName+" 已加入驻军，":"")+$"金币 +{amount:N0}";
        if(craftBlessing.OrdersLeft>0) result+=$"  丰饶 ×{craftBlessing.VisitorMultiplier:0.#}";
        if(v.office!=null)
        {
            int credit=craftBlessing.VisitorReward(v.Points), fame=batch.fame;
            v.office.credit+=credit;
            if(v.office.lord!=null)
            {
                v.office.lord.GainReputation(fame);
                var pending=new int[7*Fealty.Grades];
                foreach(var x in v.held)
                    if(x.equipment is EquipmentItem e) pending[(e.rank-1)*Fealty.Grades+(int)e.quality]++;
                for(int rank=1;rank<=7;rank++) IssueRank(rank,pending,v.office.lord);
            }
            else v.office.reputation=Math.Min(1000,v.office.reputation+fame);
            v.office.Promote(inventory);
            result+=$"  贡献点 +{credit}  声望 +{fame}";
        }
        foreach(var x in v.prize) AwardVisitorPrize(x);
        int before=craftBlessing.ChargeFor(BlessingKind.Abundance);
        craftBlessing.CompleteVisitor(batch.orderValue);
        int charge=craftBlessing.ChargeFor(BlessingKind.Abundance)-before;
        if(charge>0) result+=$"  丰饶 +{charge}";
        return result;
    }
}
