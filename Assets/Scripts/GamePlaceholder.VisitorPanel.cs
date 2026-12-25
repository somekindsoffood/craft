using System;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private EquipmentQuality visitCap;
    private bool allowFinished;
    private string visitorRecipe, visitMessage;
    private Vector2 visitScroll, bookScroll, visitorHeroScroll;
    private int visitFilter;
    private static readonly string[] visitTabs={"全部","普通","行会","英雄","领主府","可交付","即将到期"};
    private void InspectVisit(Visitor v)
    {
        selectedRequest=v;
        visitCap=EquipmentQuality.Holy;
        allowFinished=false;
        visitorHeroScroll=visitScroll=Vector2.zero;
        visitMessage="";
    }
    private void VisitorPortrait(Rect r,Visitor v)
    {
        if(v.office!=null) DrawOfficer(r,v.office);
        else if(v.hero!=null) GUI.DrawTexture(r,HeroPortrait(v.hero),ScaleMode.ScaleToFit);
        else
        {
            var unit=UnitRegistry.Units.FirstOrDefault(x=>x.id==v.soldierId);
            if(unit!=null) GUI.DrawTexture(r,GetUnitPortraitVariant(unit,v.style==0?"_low":v.style==2?"_high":""),ScaleMode.ScaleToFit);
        }
    }
    private void VisitFeedback(string message)
    {
        visitMessage=message;
        if(visitors.accepted.Contains(selectedRequest) || visitors.Waiting(selectedRequest)) return;
        selectedRequest=null;
        shopNotice=message;
        shopNoticeUntil=Time.unscaledTime+5;
    }
    private void DrawVisitBook(Rect view)
    {
        var box=new Rect(view.center.x-488,view.center.y-300,976,600);
        partySkin.Panel(box);
        if(PageCloseButton(box)) {shopOverlay=ShopOverlay.None;return;}
        GUI.BeginGroup(box);
        GUI.Label(new Rect(24,13,185,36),"铁匠铺 · 委托簿",headingStyle);
        string Limit(VisitorType t)=>$"{VisitCount(t)}/{VisitLimit(t)}";
        GUI.Label(new Rect(220,16,660,28),$"普通 {Limit(VisitorType.Soldier)}     英雄 {Limit(VisitorType.Hero)}     行会与领主府（含大厅） {Limit(VisitorType.Guild)}",partySkin.body);
        for(int i=0;i<visitTabs.Length;i++)
            if(partySkin.Button(new Rect(24+132*i,59,126,34),visitTabs[i],visitFilter==i))
            {visitFilter=i;bookScroll=Vector2.zero;}
        var rows=visitors.accepted.Where(x=>visitFilter switch {
            0=>true,5=>VisitReady(x),6=>x.due<=Today+2,_=>(int)x.type==visitFilter-1
        }).OrderBy(x=>x.due).ToArray();
        bookScroll=GUI.BeginScrollView(new Rect(21,105,934,436),bookScroll,new Rect(0,0,908,Math.Max(90,rows.Length*76)));
        if(rows.Length==0) GUI.Label(new Rect(12,16,880,38),"暂无对应委托。点击柜台的访客肖像洽谈。",partySkin.body);
        for(int i=0;i<rows.Length;i++)
        {
            var v=rows[i];
            float y=76*i;
            var row=new Rect(0,y,908,71);
            bool ready=VisitReady(v);
            partySkin.Tile(row,ready,row.Contains(Event.current.mousePosition));
            VisitorPortrait(new Rect(5,y+2,65,65),v);
            GUI.Label(new Rect(80,y+7,615,27),v.Title+"   ·   "+GuildOffice.Grades[v.grade],partySkin.strong);
            GUI.Label(new Rect(80,y+34,620,28),string.Join("  ",v.lines.Select(l=>$"{l.Gear?.displayName ?? l.Label} {l.delivered}/{l.amount}")),partySkin.body);
            GUI.Label(new Rect(701,y+6,199,55),$"第 {v.due} 回合截止\n"+(ready?"可以交付":"查看详情"),partySkin.body);
            if(GUI.Button(row,GUIContent.none,GUIStyle.none)) InspectVisit(v);
        }
        GUI.EndScrollView();
        GUI.Label(new Rect(24,551,910,34),string.IsNullOrEmpty(shopNotice)||Time.unscaledTime>=shopNoticeUntil?
            "点击订单查看交付清单。限期含截止回合，放弃或逾期将退回暂存物品。":shopNotice,partySkin.hint);
        GUI.EndGroup();
    }

    private void DrawVisit(Rect view,Visitor v)
    {
        var box=new Rect(view.center.x-526,view.center.y-326,1052,652);
        partySkin.Panel(box);
        if(PageCloseButton(box)) {selectedRequest=null;return;}
        GUI.BeginGroup(box);
        bool waiting=visitors.Waiting(v);
        bool buying=v.lines.Count>0;
        var batch=PreviewVisit(v,visitCap,allowFinished);
        var wrap=new GUIStyle(partySkin.body){wordWrap=true,alignment=TextAnchor.UpperLeft,clipping=TextClipping.Clip};
        GUI.Label(new Rect(24,14,720,38),v.Title+"   ·   "+(waiting?v.Action:"已接委托"),headingStyle);
        GUI.Label(new Rect(756,17,237,30),waiting?$"停留 {v.staysUntil-Today+1} 回合（含今天）":$"第 {v.due} 回合结束前交付",partySkin.strong);
        partySkin.Panel(new Rect(21,61,275,458),true);
        VisitorPortrait(new Rect(64,71,190,178),v);
        GUI.Label(new Rect(37,258,247,96),v.story,wrap);
        if(v.hero is GameCharacter h)
        {
            var details=$"Lv.{h.level}  生命 {h.maxHealth}   速度 {h.speed}\n攻击 {h.attackPower}  双防 {h.physicalDefense}/{h.magicDefense}\n{h.trait.Label}  {h.trait.Effect}\n"+
                string.Join("\n",h.skills.Select(x=>x.DisplayLabel+"  "+HeroSkills.Find(x.id)?.Detail(h.rank,null,h.trait.Bonus(TraitId.灵感))));
            float size=wrap.CalcHeight(new GUIContent(details),226)+10;
            visitorHeroScroll=GUI.BeginScrollView(new Rect(35,344,250,164),visitorHeroScroll,new Rect(0,0,226,size));
            GUI.Label(new Rect(0,0,226,size),details,wrap);
            GUI.EndScrollView();
        }
        else if(v.office!=null)
            GUI.Label(new Rect(37,362,244,144),$"{GuildOfficers[(int)v.office.kind]}\n{GuildOffice.Ranks[v.office.Level]}  ·  声望 {v.office.Fame}\n贡献点 {v.office.credit:N0}\n违约扣 {VisitPenalty(v)} 声望",wrap);
        else GUI.Label(new Rect(37,372,244,116),"普通采购只验收款式和最低品质。\n无需加工，默认保护镶嵌及装饰装备。",wrap);

        float height=buying?244+v.lines.Count*58+batch.picks.Count*25+v.prize.Count*42:20;
        height+=v.wares.Sum(x=>Math.Max(72,10+52*x.goods.Count));
        visitScroll=GUI.BeginScrollView(new Rect(310,61,721,458),visitScroll,new Rect(0,0,694,height+80));
        float y=4;
        void Text(string s,bool strong=false,float h=28)
        {
            GUI.Label(new Rect(7,y,680,h),s,strong?partySkin.strong:partySkin.body);
            y+=h;
        }
        if(buying)
        {
            Text($"{GuildOffice.Grades[v.grade]}委托    ·    接单后 {v.duration} 回合    ·    报价 {v.rate}%    ·    交齐结算",true);
            foreach(var l in v.lines)
            {
                var icon=new Rect(7,y+3,48,48);
                partySkin.Tile(icon,false,false);
                DrawResource(ShopInset(icon,3),l.id);
                GUI.Label(new Rect(66,y,540,26),l.Label,partySkin.strong);
                GUI.Label(new Rect(66,y+26,510,26),$"已交 {l.delivered}/{l.amount}     本次交付 {batch.Count(l)}",partySkin.body);
                if(l.Gear is EquipmentDefinition gear && inventory.Blueprints.HasBlueprint(l.id) &&
                    BlacksmithFunctionRules.TryGetBlueprintFunction(gear,out var station) &&
                    partySkin.Button(new Rect(568,y+8,110,35),"去制造"))
                {
                    visitorRecipe=l.id;
                    selectedBlacksmithFunction=(int)station;
                    selectedBlacksmithProcessingOption=EquipmentProcessingOption.None;
                    lastWorkshop=(int)station;
                    workshopCategory=gear.category;
                    favoritesOnly=suppliesOnly=sortByStock=false;
                    blacksmithOperationScroll=Vector2.zero;
                    selectedRequest=null;
                    shopOverlay=ShopOverlay.None;
                }
                y+=58;
            }
            DrawResource(new Rect(7,y,27,27),CoinId);
            GUI.Label(new Rect(40,y,645,29),(batch.Ready?$"货款 {batch.quote:N0} 金币":$"已配货 {batch.quote:N0} 金币 · 还缺 {batch.missing} 件")+
                (v.office!=null?$"    贡献点 +{craftBlessing.VisitorReward(v.Points)}    声望 +{craftBlessing.VisitorReward(v.fame)}":""),partySkin.strong);
            y+=32;
            if(craftBlessing.OrdersLeft>0)
                Text($"丰饶 ×{craftBlessing.VisitorMultiplier:0.#} · 以上已含加成，余 {craftBlessing.OrdersLeft} 单 · 本单不充能");
            else
            {
                int value=batch.Ready?batch.orderValue:VisitorValue(v,v.lines.Sum(x=>x.amount*x.itemValue),false);
                const BlessingKind kind=BlessingKind.Abundance;
                int room=craftBlessing.CapacityFor(kind)-craftBlessing.ChargeFor(kind);
                double charge=Math.Min(room,CraftBlessing.VisitorCharge(value)*craftBlessing.ChargeRate(kind));
                Text(room==0?"丰饶已满 · 可先开启赐福，再交付订单":$"丰饶预计充能 +{charge:0.##} · 按交齐时整单价值计算，储满为止");
            }
            if(!batch.Ready) Text($"按需求估价 {VisitorCash(v,v.lines.Sum(x=>x.amount*x.itemValue),false):N0} 金币，最终按交付物品与成交时赐福结算");
            if(v.hero!=null) Text("招募后英雄穿戴交付装备，支付两成基础货款。选择全款则英雄离开并结算谢礼。");
            foreach(var x in v.prize)
            {
                GuildIcon(new Rect(8,y,38,38),x);
                double units=x.quantity*craftBlessing.VisitorMultiplier;
                string extra=units>(int)units?"  ·  50% 再得 1 件":"";
                string desc=Describe(x,(int)units);
                if(BlueprintOffer.Find(x.item?.definitionId) is BlueprintOffer plan)
                {
                    bool learned=inventory.Blueprints.HasBlueprint(plan.id);
                    int scrolls=((int)units-(learned?0:1))*3;
                    desc=(learned?"":x.displayName)+(scrolls>0?$"  升星卷轴 ×{scrolls}":"");
                    if(extra!="") extra="  ·  50% 再得 3 张升星卷轴";
                }
                GUI.Label(new Rect(55,y,635,37),"谢礼  "+desc+extra,partySkin.body);
                y+=42;
            }
        }
        if(v.wares.Count>0)
        {
            Text($"随身商品    ·    持有 {gold:N0} 金币    ·    请在接单或交货前购买",true);
            foreach(var lot in v.wares)
            {
                float rowHeight=Math.Max(72,10+52*lot.goods.Count);
                for(int i=0;i<lot.goods.Count;i++)
                {
                    var product=lot.goods[i];
                    GuildIcon(new Rect(8,y+52*i,48,48),product);
                    GUI.Label(new Rect(68,y+52*i,474,50),Describe(product,product.quantity),wrap);
                }
                if(!lot.sold && !lot.OwnedPlan(inventory))
                {
                    if(partySkin.Button(new Rect(548,y+6,133,39),$"买入 {lot.price:N0}"))
                        VisitFeedback(BuyVisitorLot(v,lot));
                }
                else GUI.Label(new Rect(548,y+6,133,39),lot.sold?"已购买":"已学习",partySkin.body);
                y+=rowHeight;
            }
        }
        if(batch.picks.Count>0)
        {
            Text("本次扣除明细 · 低品质优先",true);
            foreach(var pick in batch.picks)
            {
                var x=pick.item;
                GuildIcon(new Rect(8,y,23,23),x);
                GUI.Label(new Rect(39,y,650,25),Describe(x,pick.count)+(x.equipment is EquipmentItem e ?
                    $"  宝石 {e.socketedGems.Count}  符文 {e.socketedRunes.Count}  装饰 {e.DecorationStyleLabel}":""),partySkin.body);
                y+=25;
            }
        }
        GUI.EndScrollView();
        if(v.lines.Any(x=>x.Gear!=null))
        {
            if(partySkin.Button(new Rect(311,525,200,32),"最高交付 · "+EquipmentQualityRules.Label(visitCap)))
                visitCap=visitCap==EquipmentQuality.Poor?EquipmentQuality.Holy:visitCap-1;
            if(partySkin.Button(new Rect(517,525,242,32),allowFinished?"允许额外加工品":"保护额外加工品",allowFinished)) allowFinished=!allowFinished;
            GUI.Label(new Rect(770,525,263,32),"排除上锁、损坏与穿戴中装备",partySkin.hint);
        }
        GUI.Label(new Rect(26,564,1000,29),visitMessage.Length>0?visitMessage:
            waiting && buying?$"接单容量 {VisitCount(v.type)}/{VisitLimit(v.type)}    接单后访客离开，空柜台下回合补充。可直接交齐，不占名额。":
            waiting?"付费后商品直接送入基地仓库。":"放弃或超期会退回暂存物品。交齐即发奖。",partySkin.hint);
        if(partySkin.Button(new Rect(24,599,130,36),waiting?"谢绝访客":"放弃委托"))
        {
            if(!waiting && visitMessage!="再次点击确认放弃") visitMessage="再次点击确认放弃";
            else {CancelVisit(v); VisitFeedback(waiting?"访客已离开":"已放弃，暂存物品已退回");}
        }
        if(waiting && buying && partySkin.Button(new Rect(169,599,146,36),"接受委托"))
        {
            if(AcceptVisit(v)) { selectedRequest=null;shopOverlay=ShopOverlay.Orders;visitFilter=0;bookScroll=Vector2.zero; }
            else visitMessage="该类委托已满，可在备齐后直接交付。";
        }
        if(v.hero!=null && batch.Ready && buying && partySkin.Button(new Rect(495,599,268,36),$"交付并招募 · 收取 {batch.recruitQuote:N0} 金币"))
            VisitFeedback(DeliverVisit(v,visitCap,allowFinished,true));
        if(buying && partySkin.Button(new Rect(772,599,255,36),batch.Ready?"交付并收取全款":waiting?"备齐可直接交付":"部分交付"))
            VisitFeedback(DeliverVisit(v,visitCap,allowFinished,false));
        GUI.EndGroup();
    }
}
