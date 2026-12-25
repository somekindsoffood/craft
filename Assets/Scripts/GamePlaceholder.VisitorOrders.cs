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
        new[]{Chest,Raw,Stone},new[]{GuildProduct.Building,Ore,Timber,Gear,Plan}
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

    private void StockVisitor(Visitor v,Random rng)
    {
        var pool=v.office!=null ? tradeGoods[(int)v.office.kind] :
            v.hero!=null ? new[]{Raw,Stone,Rune,Gear,Chest} :
            v.style==0 ? new[]{Ore,Timber,Hide,Gear} :
            v.style==1 ? new[]{Ore,Fur,GuildProduct.Kit,Raw} : new[]{Bone,Blood,GuildProduct.Kit,Rune,Stone};
        int n=v.office!=null ? rng.Next(2,6) : rng.Next(1,v.style==0 && v.hero==null?3:4);
        if(During(SeasonEvent.Trade)) n++;
        for(int i=0;i<n;i++)
        {
            var p=pool[rng.Next(pool.Length)];
            if(rng.Next(100)<(During(SeasonEvent.Trade)?12:5)) p=v.hero!=null || v.style>=2?Relic:Plan;
            var lot=VisitorLot(v,p,rng,true);
            if(lot.product==Plan && v.wares.Any(x=>x.product==Plan && x.goods[0].item.definitionId==lot.goods[0].item.definitionId)) continue;
            int rate=v.office!=null?rng.Next(85,111):v.hero!=null?rng.Next(90,131):
                v.style==0?rng.Next(70,96):v.style==1?rng.Next(80,111):rng.Next(95,121);
            if(lot.product is Relic or Chest or Plan) rate=Math.Max(100,rate);
            // 宝箱和部分特殊物品的交易区标价为零。按位阶设置底价。
            int floor=lot.product switch {
                Chest=>GuildOffice.Scale(TreasureChest.SizeLabel(lot.goods[0].item.definitionId)=="小型"?350:650,lot.tier),
                Relic=>GuildOffice.Scale(600,lot.tier), Plan=>GuildOffice.Scale(100,lot.tier),
                Star=>GuildOffice.Scale(80,lot.tier), _=>1
            };
            lot.price=Math.Max(floor,lot.price*rate/100);
            v.wares.Add(lot);
        }
    }

    private void VisitorRewards(Visitor v,Random rng)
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
        var prize=VisitorLot(v,p,rng,false);
        foreach(var x in prize.goods)
        {
            if(v.type==VisitorType.Soldier && x.quantity>1) x.quantity=Math.Max(1,x.quantity/4);
            v.prize.Add(x);
        }
    }

    private string BuyVisitorLot(Visitor v,GuildLot lot)
    {
        if(!visitors.Waiting(v) || !v.wares.Contains(lot) || lot.sold || lot.OwnedPlan(inventory)) return "商品已售出或已学习";
        if(gold<lot.price) return "金币不足";
        if(!inventory.CanStoreBatch(lot.goods.Where(x=>BlueprintOffer.Find(x.item?.definitionId)==null))) return "基地仓库空间不足，未扣款";
        lot.sold=true;
        gold-=lot.price;
        foreach(var x in lot.goods)
        {
            if(BlueprintOffer.Find(x.item?.definitionId) is BlueprintOffer plan) inventory.Blueprints.Grant(plan.id);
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
        if(!visitors.Waiting(v) || v.lines.Count==0 || VisitCount(v.type)>=VisitLimit(v.type)) return false;
        visitors.Remove(v);
        v.due=Today+v.duration;
        v.wares.Clear();
        visitors.accepted.Add(v);
        return true;
    }
    private static int VisitPenalty(Visitor v) => v.office==null?0:v.type==VisitorType.Lord?Math.Min(10,3+v.grade*2):Math.Min(8,2+v.grade*2);
    private void CancelVisit(Visitor v,bool expired=false)
    {
        if(v.Complete || !visitors.Remove(v) || v.due==0) return;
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
        internal int quote, recruitQuote, orderValue;
        internal bool Ready => missing==0;
        internal int Count(VisitorLine line)=>picks.Where(x=>x.line==line).Sum(x=>x.count);
    }
    // 绿色标识和委托簿计数只查数量，完整的逐件排序只在打开订单时进行。
    // 每张订单由不重复的图纸或一个物品组成。
    private bool VisitReady(Visitor v)
    {
        if(v.lines.Count==0) return false;
        foreach(var line in v.lines)
        {
            int left=line.Left;
            foreach(var x in visitorStock)
            {
                if(left<=0) break;
                if(line.Matches(x,EquipmentQuality.Holy,false)) left-=x.quantity;
            }
            if(left>0) return false;
        }
        return true;
    }
    private List<InventoryItem> visitorStock;
    private DeliveryBatch PreviewVisit(Visitor v,EquipmentQuality cap=EquipmentQuality.Holy,bool extras=false)
    {
        var batch=new DeliveryBatch();
        var taken=new Dictionary<InventoryItem,int>();
        var stock=inventory.GetItems();
        int sum=v.held.Sum(x=>GuildBranch.Value(x)*x.quantity);
        foreach(var line in v.lines)
        {
            int left=line.Left;
            if(left<=0) continue;
            foreach(var x in stock.Where(x=>line.Matches(x,cap,extras))
                .OrderBy(x=>x.equipment!=null?(int)x.equipment.quality:(int)x.item.quality).ThenBy(GuildBranch.Value))
            {
                taken.TryGetValue(x,out int used);
                int n=Math.Min(x.quantity-used,left);
                if(n<=0) continue;
                batch.picks.Add((line,x,n));
                sum+=GuildBranch.Value(x)*n;
                taken[x]=used+n;
                left-=n;
                if(left==0) break;
            }
            batch.missing+=left;
        }
        batch.orderValue=VisitorValue(v,sum,false);
        batch.quote=craftBlessing.VisitorReward(batch.orderValue);
        batch.recruitQuote=VisitorCash(v,sum,true);
        return batch;
    }
    private static int VisitorValue(Visitor v,int value,bool recruit) =>
        Math.Max(1,(int)Math.Round((double)value*(recruit?20:v.rate)/100));
    private int VisitorCash(Visitor v,int value,bool recruit) =>
        craftBlessing.VisitorReward(VisitorValue(v,value,recruit));

    private void AwardVisitorPrize(InventoryItem x)
    {
        // 按总件数处理半件，成品和宝箱逐个入库，避免实例 ID 重复。
        double exact=x.quantity*craftBlessing.VisitorMultiplier;
        int count=(int)exact;
        if(exact>count && UnityEngine.Random.value<0.5f) count++;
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
        else if(x.key!=null)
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

    private string DeliverVisit(Visitor v,EquipmentQuality cap,bool extras,bool recruit)
    {
        bool accepted=visitors.accepted.Contains(v);
        if(!accepted && !visitors.Waiting(v) || v.lines.Count==0) return "订单已失效";
        var batch=PreviewVisit(v,cap,extras);
        if(!batch.Ready && (!accepted || recruit || batch.picks.Count==0)) return "可交付物品不足";
        if(recruit && (v.hero==null || playerTeams.Base==null)) return "无法招募";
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
        if(!v.Complete) return "已暂存本批物品，交齐后统一结算";
        if(recruit)
        {
            foreach(var line in v.lines)
                v.hero.equipmentSlots[line.heroSlot].SetHeroItem(v.held.First(x=>x.equipment.definitionId==line.id).equipment);
            if(playerTeams.Recruit(playerTeams.Base,v.hero)==null) return "无法招募，请检查基地";
        }
        visitors.Remove(v);
        int amount=recruit?batch.recruitQuote:batch.quote;
        EarnGold(amount);
        ledger.sales+=amount;
        string result=(recruit?v.hero.displayName+" 已加入驻军，":"")+$"金币 +{amount:N0}";
        if(craftBlessing.OrdersLeft>0) result+=$"  丰饶 ×{craftBlessing.VisitorMultiplier:0.#}";
        if(v.office!=null)
        {
            int credit=craftBlessing.VisitorReward(v.Points), fame=craftBlessing.VisitorReward(v.fame);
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
        if(!recruit) foreach(var x in v.prize) AwardVisitorPrize(x);
        int before=craftBlessing.ChargeFor(BlessingKind.Abundance);
        craftBlessing.CompleteVisitor(batch.orderValue);
        int charge=craftBlessing.ChargeFor(BlessingKind.Abundance)-before;
        if(charge>0) result+=$"  丰饶 +{charge}";
        return result;
    }
}
