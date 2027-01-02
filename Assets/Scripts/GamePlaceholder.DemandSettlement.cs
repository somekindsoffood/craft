using System;
using System.Collections.Generic;
using System.Linq;
using Q=EquipmentQuality;

public sealed partial class GamePlaceholder
{
    private bool Present(Visitor v,VisitUnit u)=>v.deal!=null && !v.deal.finished && v.deal.units.Contains(u) &&
        !u.closed && (visitors.Waiting(v) || visitors.accepted.Contains(v)) && Today<=(u.Active?u.order.due:v.staysUntil);

    // 柜台、行会和工艺筛选仍共用同一个访客名额。只把进行中的明细投影给旧界面。
    private void SyncDeal(Visitor v)
    {
        var d=v.deal;
        var active=d.units.Where(u=>u.Active).ToArray();
        v.due=active.Select(u=>u.order.due).DefaultIfEmpty().Min();
        v.lines=(active.Length>0?active.AsEnumerable():d.units.Where(u=>!u.closed))
            .Where(u=>!u.Selling).Select(u=>u.Line).ToList();
        if(active.Length==0) visitors.accepted.Remove(v);
        else if(!visitors.accepted.Contains(v)) visitors.accepted.Add(v);
        if(!v.AwaitingRecruitment && d.units.All(u=>u.closed))
        {
            d.finished=true;
            visitors.Remove(v);
        }
    }

    private string AcceptUnit(Visitor v,VisitUnit u)
    {
        if(!Present(v,u) || !u.Editable || u.Selling) return "该项不可接取";
        if(!visitors.accepted.Contains(v) && VisitCount(v.type)>=VisitLimit(v.type)) return "同类委托名额已满";
        if(u.supplied.Count!=0)
        {
            if(visitors.serviceDebt>0) return "请先偿清来料欠款";
            if(!inventory.CanStoreBatch(u.supplied)) return "基地仓库没有足够空间容纳来料";
            foreach(var x in u.supplied)
            {
                var copy=x.equipment!=null?x.equipment.Duplicate().ToInventoryItem():x.item.Copy().ToInventoryItem(x.quantity);
                if(copy.equipment!=null) x.equipment.instanceId=copy.equipment.instanceId;
                inventory.Receive(copy);
            }
        }
        u.order.due=Today+u.order.duration;
        SyncDeal(v);
        return $"已接取 · 第 {u.order.due} 回合结束前交付"+(u.supplied.Count>0?"，来料已入库":"");
    }

    private string DropUnit(Visitor v,VisitUnit u)
    {
        if(u.closed || !v.deal.units.Contains(u)) return "";
        int penalty=0,cost=0;
        if(u.Active && !u.done)
        {
            foreach(var item in u.order.held) inventory.Receive(item);
            u.order.held.Clear();
            penalty=VisitPenalty(u.order);
            if(v.office?.lord!=null) v.office.lord.LoseReputation(penalty);
            else if(v.office!=null) v.office.reputation=Math.Max(0,v.office.reputation-penalty);
            // 只收回原来料，避免擅自拿走同名的其他装备。
            foreach(var supply in u.supplied)
            {
                int left=supply.quantity;
                foreach(var item in inventory.GetItems().Where(i=>supply.equipment!=null?
                    i.equipment!=null && !i.equipment.isLocked && i.equipment.instanceId==supply.equipment.instanceId:
                    i.item!=null && i.item.definitionId==supply.item.definitionId &&
                    (i.item.IsStackable && i.item.quality==supply.item.quality || i.item.instanceId==supply.item.instanceId)).ToList())
                {
                    int n=Math.Min(left,item.quantity);
                    if(inventory.TryRemoveItemQuantity(item,n)) left-=n;
                    if(left==0) break;
                }
                cost+=VisitUnit.Round(left*GuildBranch.Value(supply)*1.2);
            }
            int paid=Math.Min(Math.Max(gold,0),cost);
            gold-=paid;
            visitors.serviceDebt+=cost-paid;
        }
        string reputation=visitors.board.SettleReputation(u,false);
        u.closed=true;
        SyncDeal(v);
        return (u.done?"保留已得报酬":"需求已结束")+(penalty>0?$" · 声望 −{penalty}":"")+(cost>0?$" · 缺失来料赔付 {cost}":"")+reputation;
    }

    private void ExpireDemands(Visitor v)
    {
        if(v.AwaitingRecruitment) return;
        foreach(var u in v.deal.units.Where(u=>!u.closed))
        {
            if(u.Active)
            {
                if(Today>u.order.due) AlertPlayer(v.Title+" · "+u.Caption+" 到期，"+DropUnit(v,u));
            }
            else if(Today>v.staysUntil || v.office?.lord!=null && !Welcomes(v.office)) DropUnit(v,u);
        }
    }

    private DecorationDesign MatchingDesign(VisitUnit u)=>inventory.Designs
        .Where(x=>(int)x.race==u.Line.target && x.uses==x.initialUses).OrderBy(x=>x.uses).FirstOrDefault();

    private bool Meets(VisitUnit u,VisitExtra x,IEnumerable<InventoryItem> goods)
    {
        if(x.kind==ExtraKind.加急) return Today<=(u.Active?u.order.due:Today+u.order.duration)-u.Days(x);
        if(x.kind==ExtraKind.追加) return u.done;
        return goods.All(i=>x.Accepts(i,u.Line,u.Step(x)));
    }

    private IEnumerable<VisitExtra> Earnable(VisitUnit u,DeliveryBatch b)
    {
        if(!b.Ready) return Enumerable.Empty<VisitExtra>();
        var goods=u.order.held.Concat(b.picks.Select(p=>p.item));
        return u.extras.Where(x=>!x.earned && (u.done==(x.kind==ExtraKind.追加)) && Meets(u,x,goods));
    }

    private int UnitQuote(Visitor v,VisitUnit u,IEnumerable<VisitExtra> earned)
    {
        int raw=u.done?0:u.Price;
        int combo=v.deal.Combo+(u.done?0:1);
        foreach(var x in earned)
        {
            raw+=x.coins;
            combo++;
        }
        return VisitUnit.Round(raw*(1+VisitDeal.CoinPercent(combo)*.01)*(u.done?u.blessing:craftBlessing.VisitorMultiplier));
    }

    private string SubmitUnit(Visitor v,VisitUnit u,Q cap,bool extras,Dictionary<InventoryItem,int> selected=null)
    {
        if(!Present(v,u) || u.Selling || u.offers!=null || u.kind==DemandKind.加工 && !u.Active) return "请先确认委托";
        var o=u.order;
        if(u.Design && selected==null && u.Line.Left>0)
        {
            var item=inventory.FindDesign(MatchingDesign(u));
            if(item==null) return "需要未使用的同族设计图";
            selected=new Dictionary<InventoryItem,int>{{item,1}};
        }
        var b=PreviewVisit(o,cap,extras,selected);
        if(selected!=null && (selected.Count==0 || selected.Values.Any(n=>n<=0) ||
            b.picks.Sum(p=>p.count)!=selected.Values.Sum())) return "库存已变化，请重新选择";
        if(!b.Ready && (!u.Active || u.done || b.picks.Count==0)) return "交付不足，可先接取再分批提交";
        var earned=Earnable(u,b).ToList();
        foreach(var p in b.picks)
        {
            var item=p.item;
            var detached=item.equipment!=null?item.equipment.ToInventoryItem():item.item.Copy().ToInventoryItem(p.count);
            if(detached.item!=null && item.quantity>p.count) detached.item.instanceId=Guid.NewGuid().ToString("N");
            if(!inventory.TryRemoveItemQuantity(item,p.count)) return "库存已变化";
            o.held.Add(detached);
            p.line.delivered+=p.count;
        }
        if(!b.Ready) return "已暂存本批物品，交齐时按整批判定";
        var d=v.deal;
        bool extraOnly=u.done;
        int cash=UnitQuote(v,u,earned);
        string reputation=visitors.board.SettleReputation(u,true,earned);
        if(!extraOnly)
        {
            u.blessing=craftBlessing.VisitorMultiplier;
            u.sequence=d.Bases+1;
            u.done=true;
        }
        foreach(var x in earned) x.earned=true;
        u.paid+=cash;
        EarnGold(cash);
        ledger.sales+=cash;
        int recharge=visitors.Gain(d,u,!extraOnly,earned,NegotiationBonus);
        string result=$"金币 +{cash:N0} · 附加完成 {earned.Count} · 互动充能 +{recharge}"+reputation;
        if(!extraOnly && v.deal.Has(GuestNature.神秘))
            foreach(var gift in o.prize) result+=" · "+gift.displayName;
        if(o.office!=null)
        {
            int points=VisitUnit.Round(((extraOnly?0:d.BaseCredit(o))+earned.Sum(x=>x.credit))*u.blessing);
            int fame=extraOnly?0:b.fame;
            o.office.credit+=points;
            if(o.office.lord!=null)
            {
                o.office.lord.GainReputation(fame);
                var pending=new int[7*Fealty.Grades];
                foreach(var x in o.held)
                    if(x.equipment is EquipmentItem e) pending[(e.rank-1)*Fealty.Grades+(int)e.quality]++;
                for(int rank=1;rank<=7;rank++) IssueRank(rank,pending,o.office.lord);
            }
            else o.office.reputation=Math.Min(1000,o.office.reputation+fame);
            o.office.Promote(inventory);
            result+=$" · 贡献 +{points} · 声望 +{fame}";
        }
        o.held.Clear();
        if(!extraOnly) foreach(var x in o.prize) AwardVisitorPrize(x,u.blessing);
        foreach(var e in earned) foreach(var x in e.prize) AwardVisitorPrize(x,u.blessing);
        int before=craftBlessing.ChargeFor(BlessingKind.Abundance);
        if(!extraOnly) craftBlessing.CompleteVisitor(VisitUnit.Round((u.Price+earned.Sum(x=>x.coins))/1.2));
        if(!extraOnly) result+=VisitLoot(v,false);
        result+=DealBonus(v,u,!extraOnly);
        CraftAudio.Play(Cue.CommissionReward);
        int gain=craftBlessing.ChargeFor(BlessingKind.Abundance)-before;
        if(gain>0) result+=" · 丰饶 +"+gain;
        if(!extraOnly && u.Pending>0)
        {
            u.Line.amount+=u.Pending;
            result+=" · 还可追加交付";
        }
        else u.closed=true;
        if(!extraOnly) LessonSubmitted(v,u);
        SyncDeal(v);
        var reward=(extraOnly?null:o.prize.FirstOrDefault())??earned.SelectMany(e=>e.prize).FirstOrDefault();
        CommissionPaid(cash,u.Line.id,v,u,reward?.equipment?.definitionId??reward?.item?.definitionId);
        return result;
    }

    private string DealBonus(Visitor v,VisitUnit u,bool first=true)
    {
        var d=v.deal;
        string result="";
        if(!u.Selling)
        {
            int k=d.Combo;
            // 追加交货只补发本项连单增益的差额，不重复领取前一档或再扣一次赐福。
            double bonus=VisitDeal.ComboChargePercent(k)/100d;
            // 旧存档已按较高的旧档位发过奖励，追加时不倒扣。
            double charge=Math.Max(u.comboCharge,craftBlessing.VisitorCharge(VisitUnit.Round(u.Price/1.2))*bonus);
            if(u.blessing<=1 && craftBlessing.OrdersLeft==0)
                craftBlessing.AddCharge(BlessingKind.Abundance,charge-u.comboCharge);
            u.comboCharge=charge;
            if(v.office!=null && k>=2)
            {
                int credit=VisitUnit.Round(d.BaseCredit(u.order)*(VisitDeal.ComboCreditPercent(k)/100d));
                if(credit>u.comboCredit)
                {
                    v.office.credit+=credit-u.comboCredit;
                    result+=" · 连单贡献 +"+(credit-u.comboCredit);
                    u.comboCredit=credit;
                }
            }
        }
        if(first && d.Bases==d.units.Count && d.units.Any(x=>!x.Selling))
        {
            int chance=v.type switch {VisitorType.Hero=>15,VisitorType.Guild=>10,VisitorType.Lord=>v.style>=2?15:8,_=>v.style>=2?6:3};
            result+=ExtraLoot("访客整单",v.tier,chance,0,0);
        }
        if(d.GiftEligible && !d.rewardPaid)
        {
            d.rewardPaid=true;
            result+=VisitLoot(v,true);
            var gift=d.lockedGift;
            EarnGold(gift.coins);
            ledger.sales+=gift.coins;
            if(v.office!=null) v.office.credit+=gift.credit;
            if(gift.charge>0 && u.blessing<=1 && craftBlessing.OrdersLeft==0)
                craftBlessing.AddCharge(BlessingKind.Abundance,gift.charge);
            result+=$" · 完美谢礼 +{gift.coins} 金币";
            foreach(var item in d.gift) {AwardVisitorPrize(item,1);result+=" · "+item.displayName;}
            if(gift.scrolls>0) result+=NoteLoot("完美谢礼",WorkshopLoot.Scrolls(inventory,gift.scrolls));
            foreach(var id in gift.parts)
                result+=NoteLoot("完美谢礼",WorkshopLoot.GrantPart(inventory,ForgePart.Get(id)));
        }
        return result;
    }

    private int SaleCost(VisitUnit u)=>Math.Max(1,u.Price-u.extras.Where(x=>x.kind==ExtraKind.现购 && Today==u.arrival || x.kind==ExtraKind.抵价 && x.include)
        .Sum(x=>x.coins))+u.extras.Where(x=>x.offer!=null && x.include).Sum(x=>x.offer.price);

    private string PurchaseUnit(Visitor v,VisitUnit u,bool more=false)
    {
        if(!Present(v,u) || !u.Editable || !u.Selling) return "商品已失效";
        var lots=new List<GuildLot>{more?u.more:u.Sale};
        if(!more) lots.AddRange(u.extras.Where(x=>x.offer!=null && x.include).Select(x=>x.offer));
        if(lots.Any(l=>l==null || l.sold || l.OwnedPlan(inventory))) return "商品已售或已学习";
        int cost=more?u.more.price:SaleCost(u);
        if(gold<cost) return "金币不足";
        var goods=lots.SelectMany(l=>l.goods).ToList();
        if(!more && u.drawing!=null) goods.Add(u.drawing.AsItem());
        if(!inventory.CanStoreBatch(goods.Where(i=>BlueprintOffer.Find(i.item?.definitionId)==null))) return "基地空间不足";
        var barter=more?null:u.extras.Find(x=>x.kind==ExtraKind.抵价 && x.include);
        if(barter!=null && !inventory.TryConsumeItem(barter.id,barter.amount,ItemQualityRules.Bit(ItemQuality.Normal),false,out _))
            return "抵价所需普通材料不足";
        gold-=cost;
        foreach(var item in goods)
        {
            if(BlueprintOffer.Find(item.item?.definitionId) is BlueprintOffer p) inventory.Blueprints.Grant(p.id);
            else if(TreasureChest.IsChest(item.item?.definitionId)) TreasureChest.Award(inventory,item,craftBlessing);
            else inventory.Receive(item);
        }
        foreach(var lot in lots) lot.sold=true;
        if(more) return "求购物品已送达";
        u.done=u.closed=true;
        u.sequence=v.deal.Bases;
        foreach(var x in u.extras)
        {
            x.earned=x.offer!=null || x.kind==ExtraKind.抵价?x.include:x.kind!=ExtraKind.现购 || Today==u.arrival;
            if(x.earned && x.credit>0) v.office.credit+=x.credit;
        }
        var result=$"购入成功 · −{cost} 金币 · 互动充能 +{visitors.Gain(v.deal,u,true,u.extras.Where(x=>x.earned),NegotiationBonus)}"+DealBonus(v,u);
        SyncDeal(v);
        return result;
    }

    private string ResolveGuest(Visitor v,bool recruit)
    {
        if(!v.AwaitingRecruitment || v.deal==null || v.deal.finished ||
            (!visitors.Waiting(v) && !visitors.accepted.Contains(v))) return "尚未满足全部条件";
        if(recruit && playerTeams.Recruit(playerTeams.Base,v.hero)==null) return "无法招募，请检查基地";
        if(recruit) visitors.introHeroes=VisitorBook.IntroLimit;
        if(recruit && LessonGuest(v)) apprentice.hero=v.hero;
        v.deal.finished=true;
        visitors.Remove(v);
        return recruit?v.hero.displayName+" 加入驻军":"英雄已离开，报酬已保留";
    }
}
