using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

internal sealed class TurnLedger
{
    internal int openingGold, sales, noticeFees, maintenance, products, stock, soldiers, healing, lastDay;
    internal bool initialized;
    internal long income;
    internal TurnReceipt previous;
    internal List<string> summary=new();
    internal List<CityAid> aid=new();
    // 任务可以在回合结束前完成。保留本回合出勤记录，读档后仍按同一规则结算。
    internal List<GameCharacter> deployed=new();
}

internal enum AidKind { Attack, Defend, Arms, Funds, Hero }
internal sealed class CityAid
{
    internal DistrictOrder order;
    internal int pledgedDay;
    internal AidKind kind;
    internal bool defense;
    internal int price;
    internal DistrictOrder contingent; // 战役支援的混编援军。普通协作仍使用单一席位。
    internal GameUnit soldiers;
    internal GameCharacter hero;
    internal InventoryItem equipment;
}

public sealed partial class GamePlaceholder
{
    private TurnLedger ledger=new();
    private bool reportOpen, presentTurn;
    private Vector2 summaryScroll;
    private int shopRentPaid,shopTaxPaid,counterPaid;
    private int ShopRent => Today<=3 ? 0 : 50;
    private int CounterFee => new[]{0,0,0,30,80,160,300}[inventory.Counter.OpenSlots];
    private int ShopTax => Today<=3 ? 0 : Math.Min(new[]{100,250,500,1000,2000}[blacksmithWorkshop.ForgeLevel/10],(int)(ledger.sales*.08));
    // 摇铃前锁定本回合公告效果和费用。未摇铃时在回合结束补结，摇铃后换帖留到下回合。
    private void SettleNotices()
    {
        if(visitors.lastBellDay==Today) return;
        var board=visitors.board;
        ledger.noticeFees+=board.PayNotices(Today,ref gold);
        foreach(var n in board.notices)
            if(n.Due(Today)) progression.log.Add($"金币不足，公告「{n.kind}」本回合暂停，未扣费。");
    }

    private void SettleShop()
    {
        int Pay(int cost)
        {
            int paid=Math.Min(gold,cost);
            gold-=paid;
            return paid;
        }
        shopRentPaid=Pay(ShopRent);
        shopTaxPaid=Pay(ShopTax);
        counterPaid=Pay(CounterFee);
        SettleNotices();
    }

    private static int HealFormation(GameUnit u,int hospice=0)
    {
        if(u.injuredCount<=0) return 0;
        int n=Math.Min(u.injuredCount,((6+hospice)*u.TotalUnitCount+19)/20);
        u.injuredCount-=n;
        u.formationCount+=n;
        u.isInjured=false;
        u.health=u.maxHealth;
        u.Normalize();
        return n;
    }

    private void MarkDeployed(GameCharacter hero)
    {
        if(hero!=null && !ledger.deployed.Contains(hero)) ledger.deployed.Add(hero);
    }

    private void MarkActiveAssignments()
    {
        foreach(var hero in playerTeams.Base.Characters.Members)
            if(AssignedHero(hero)) MarkDeployed(hero);
    }

    private void SaveHeroWounds(GameCharacter hero,BattleActor actor)
    {
        MarkDeployed(hero);
        if(!actor.IsAlive) hero.MarkDefeated();
        else if(actor.health<actor.StartingHealth)
            hero.health=Math.Max(1,hero.health-Mathf.CeilToInt(hero.maxHealth*
                ((actor.StartingHealth-actor.health)/(float)Math.Max(1,actor.maxHealth))));
    }

    private void RecoverGarrison()
    {
        int hospice=BaseLevel(CityBuildingKind.Hospice);
        foreach(var unit in playerTeams.Base.Units.Members) ledger.soldiers+=HealFormation(unit,hospice);
        foreach(var hero in playerTeams.Base.Characters.Members)
            if(!ledger.deployed.Contains(hero) && !AssignedHero(hero))
                ledger.healing+=hero.RecoverTurn(hospice);
        ledger.deployed.Clear();
    }

    private int EstateStock()=>industries.Sum(i=>i.stock.Sum(s=>s.quantity));
    private void OpenBooks()
    {
        if(ledger.initialized) return;
        ledger.openingGold=gold;
        ledger.income=0;
        ledger.initialized=true;
    }
    private void BeginTurnSummary()
    {
        OpenBooks();
        ledger.stock=EstateStock();
        ledger.maintenance=ledger.soldiers=ledger.healing=0;
    }
    private void FinishTurnSummary()
    {
        var l=ledger;
        var board=districtEvents.At(playerTeams.BaseCity);
        l.lastDay=Today-1;
        l.previous=new TurnReceipt
        {
            opening=l.openingGold, closing=gold, sales=l.sales, maintenance=l.maintenance,
            rent=shopRentPaid, tax=shopTaxPaid, counters=counterPaid, notices=l.noticeFees,
            // 旧档的当期账本只记了访客收入，按实际余额补齐可确认的最低收入。
            income=Math.Max(Math.Max(l.income,l.sales),(long)gold-l.openingGold+l.maintenance+shopRentPaid+shopTaxPaid+counterPaid+l.noticeFees)
        };
        l.income=0;
        l.summary.Clear();
        void Line(string row)=>l.summary.Add(row);
        Line($"金币净变动    {gold-l.openingGold:+#,0;-#,0;0}       期初 {l.openingGold:N0}    →    结余 {gold:N0}");
        Line($"访客收入   +{l.sales:N0}         军队及工具维护   −{l.maintenance:N0}         其他收支   {gold-l.openingGold-l.sales+l.maintenance+shopRentPaid+shopTaxPaid+counterPaid+l.noticeFees:+#,0;-#,0;0}");
        Line($"店租与炉火   −{shopRentPaid}     商业税   −{shopTaxPaid}     柜台维护   −{counterPaid}     公告费   −{l.noticeFees}");
        foreach(string reward in progression.log) Line(reward);
        progression.log.Clear();
        if(fealty.Lord!=null) Line($"效忠势力    {fealty.Lord.displayName}          贡献点结余    {fealty.Credit:N0}");
        Line($"工坊完成   {l.products} 单         产业新增   {EstateStock()-l.stock:N0} 件         待收获   {EstateStock():N0} 件");
        if(board!=null)
        {
            Line($"伤兵归队   {l.soldiers} 人         英雄恢复   {l.healing} 生命         休养中   {playerTeams.Base.Characters.Members.Count(h=>h.IsInjured)} 人");
            foreach(var h in board.history.Where(h=>h.StartsWith("第 "+l.lastDay+" 回合 ")).Reverse())
                Line(h.Substring(h.IndexOf('·')+1).Trim());
            Line($"本城计划   {board.orders.Count} 项    当回合执行   {board.orders.Count(o=>o.Left(Today)==0)} 项    新发现资源   {board.entries.Count(e=>e.Node!=null && e.created==Today)} 处");
            foreach(var threat in Threats(board.city))
                Line($"敌军来袭    {FactionRegistry.Find(threat.lord).displayName}   ·   "+(threat.Left(Today)==0?"本回合全员守城":threat.Timing(Today)));
            foreach(var e in board.entries.Where(e=>e.dispatch!=null))
                Line($"我的派遣    {e.name}    "+(e.dispatch.Left(Today)>0?e.dispatch.Timing(Today):"已就绪，前往领地事件执行"));
            if(activities.current!=SeasonEvent.None)
                Line(WorldActivities.Events[(int)activities.current].name+" · "+CalendarEffect(activities.current)+
                    $"    还剩 {activities.ends-activities.day} 回合");
            foreach(var g in guilds.offices)
                foreach(var t in g.board.Where(t=>t.accepted && !t.Completed && t.end-guilds.day<=2))
                    Line($"委托将到期    {t.title}   ·   剩余 {t.end-guilds.day} 回合");
        }
        foreach(var v in visitors.accepted.Where(x=>x.due-Today<=2))
            if(v.deal==null) Line($"柜台委托    {v.Title}   ·   第 {v.due} 回合结束前交付");
            else foreach(var u in v.deal.units.Where(u=>u.Active && u.order.due-Today<=2))
                Line($"柜台委托    {v.Title} · {u.Line.ItemName} ×{u.Line.Left} · 第 {u.order.due} 回合截止");
        if(inventory.Pending.Count>0) Line($"仓库待领取    {inventory.Pending.Count} 组");
        l.openingGold=gold;
        l.products=l.sales=l.noticeFees=0;
        reportOpen=presentTurn;
        presentTurn=false;
        summaryScroll=Vector2.zero;
    }

    private void DrawTurnSummary()
    {
        EnsureStyles();
        if(Event.current.type==EventType.Repaint)
        {
            GUI.enabled=false;
            DrawGameplay();
            GUI.enabled=true;
        }
        PartySkin.Fill(new Rect(0,0,GameUi.Width,GameUi.Height),new Color32(10,28,31,194));
        var frame=new Rect((GameUi.Width-794)*.5f,(GameUi.Height-590)*.5f,794,590);
        partySkin.Panel(frame);
        GUI.BeginGroup(frame);
        GUI.Label(new Rect(30,15,630,44),$"第 {ledger.lastDay} 回合    ·    结算报告",partySkin.heading);
        if(PageCloseButton(new Rect(0,0,794,590))) reportOpen=false;
        float height=ledger.summary.Count*48;
        summaryScroll=GUI.BeginScrollView(new Rect(23,70,748,430),summaryScroll,new Rect(0,0,722,height));
        for(int i=0;i<ledger.summary.Count;i++)
        {
            var r=new Rect(0,i*48,720,45);
            if(i==0) partySkin.Banner(r);
            else if(i%2==0) PartySkin.Fill(r,new Color32(132,94,41,24),5);
            GUI.Label(PartySkin.Inset(r,6),ledger.summary[i],i==0?partySkin.onJade:partySkin.body);
        }
        GUI.EndScrollView();
        if(Learning && Event.current.type==EventType.Repaint)
            LeafArrow(new Rect(533,516,231,49),new Rect(0,0,794,590));
        if(partySkin.Button(new Rect(533,516,231,49),$"继续第 {Today} 回合",true)) reportOpen=false;
        GUI.EndGroup();
    }
}
