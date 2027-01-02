using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Q=EquipmentQuality;

public sealed partial class GamePlaceholder
{
    private readonly struct GuestChoice
    {
        public readonly string text,tip;
        public readonly Seal sign;
        public readonly int cost,coins;
        public readonly bool accent;
        public readonly Action run;
        public GuestChoice(string text,Seal sign,Action run,string tip,int cost,bool accent,int coins)
        {
            this.text=text;
            this.sign=sign;
            this.run=run;
            this.tip=tip;
            this.cost=cost;
            this.coins=coins;
            this.accent=accent;
        }
    }

    private void PreviousGuestChoices()
    {
        if(demandMode is "品质" or "跳过条件") demandPopup=false;
        demandMode="";
    }

    // 直接绑定本行，切换、滚动和多笔同名委托都不依赖上一次点开的菜单。
    private bool DrawDeliveryActions(Rect row,Visitor v,int index)
    {
        var u=v.deal.units[index];
        var order=u.order;
        float y=row.yMax-51;
        if(u.closed)
        {
            GUI.Label(new Rect(row.x,y,row.width,40),UnitStatus(u),guestStatus??=PartySkin.Label(16,PaperInk,true,true));
            return false;
        }
        if(u.kind==DemandKind.加工 && !u.Active)
        {
            var accept=AtCenter(new Vector2(row.center.x,y+20),164,40);
            if(!ChoiceBubble(accept,new GuestChoice("接取委托",Seal.Commission,null,TermTip(u,null),0,true,0),u.Editable))
                return false;
            demandPopup=false;
            VisitFeedback(AcceptUnit(v,u));
            return true;
        }
        bool gear=u.Line.Gear!=null;
        float width=Mathf.Min(156,(row.width-30-(gear?84:0))*.5f);
        float quickWidth=row.width>400?192:width;
        float x=row.center.x-(width+8+quickWidth+(gear?84:0))*.5f;
        var manual=new Rect(x,y,width,40);
        var quick=new Rect(manual.xMax+8,y,quickWidth,40);
        Mark(Hint.Manual,manual);
        Mark(Hint.Deliver,quick);
        if(ChoiceBubble(manual,new GuestChoice("手动交付",Seal.Reserve,null,
            $"已交 {u.Line.delivered}/{u.Line.amount} · 打开背包选择交付物品",0,false,0),true))
        {
            demandPopup=false;
            demandMode="";
            demandIndex=index;
            OpenVisitDelivery(order);
            return true;
        }
        void Show(string mode)
        {
            demandIndex=index;
            demandPopup=true;
            demandMode=mode;
            craftTip=null;
            visitMessage="";
        }
        var batch=PreviewVisit(order,visitCap,allowFinished,previewStock:visitorStock);
        bool ready=batch.Ready && (!u.Design || MatchingDesign(u)!=null);
        var earned=ready?Earnable(u,batch).ToList():null;
        int quote=ready?UnitQuote(v,u,earned):0;
        string tip=quick.Contains(Event.current.mousePosition)?DemandSummary(u,batch)+
            (ready?$"\n结算 {quote:N0} 金币":gear?"\n可检查品质上限和加工品保护，或手动交付。":""):null;
        if(ChoiceBubble(quick,new GuestChoice("一键交付",Seal.Requisition,null,tip,0,true,quickWidth>=190?quote:0),ready))
        {
            if(v.hero!=null && !u.done && earned.Count<u.extras.Count(e=>e.kind!=ExtraKind.追加))
                Show("跳过条件");
            else
            {
                demandPopup=false;
                demandMode="";
                VisitFeedback(SubmitUnit(v,u,visitCap,allowFinished));
            }
            return true;
        }
        if(!gear) return false;
        var cap=new Rect(quick.xMax+8,y+2,36,36);
        var protect=new Rect(cap.xMax+4,cap.y,36,36);
        bool open=demandPopup && demandIndex==index && demandMode=="品质";
        if(VisitDeliveryOptions(cap,protect,open))
        {
            if(open) PreviousGuestChoices();
            else Show("品质");
            return true;
        }
        return false;
    }
    private GUIStyle guestStatus;

    private Rect DrawUnitActions(Visitor v,VisitUnit u,DealLayout layout)
    {
        var choices=GuestChoices(v,u);
        Rect menu=layout.Choices(demandIndex,choices.Count,visitScroll.y);
        for(int i=0;i<choices.Count;i++)
        {
            Rect button=new Rect(menu.x,menu.y+53*i,menu.width,46);
            if(choices[i].text=="讲价") Mark(Hint.Bargain,button);
            if(choices[i].text=="接取委托") Mark(Hint.Accept,button);
            if(demandMode=="讲价" && i==0) Mark(Hint.Price,button);
            if(ChoiceBubble(button,choices[i]))
            {
                craftTip=null;
                choices[i].run();
                return menu;
            }
        }
        if(choices.Any(c=>c.cost>0))
            DrawSharedCharge(new Rect(menu.x+22,menu.yMax+5,154,30),true);
        return menu;
    }

    private static void ChoiceGroup(Rect frame)
    {
        PartySkin.Fill(frame,BubbleEdge,23);
        PartySkin.Fill(PartySkin.Inset(frame,2),Brass,21);
        PartySkin.Fill(PartySkin.Inset(frame,4),new Color32(87,57,36,255),19);
    }

    private bool ChoiceBubble(Rect r,GuestChoice c) =>
        ChoiceBubble(r,c,c.run!=null && visitors.charge>=c.cost);

    private bool ChoiceBubble(Rect r,GuestChoice c,bool available)
    {
        choiceLabel??=PartySkin.Label(17,PaperInk,true,true);
        choiceAccent??=PartySkin.Label(17,new Color32(25,72,44,255),true,true);
        bool hover=GUI.enabled && r.Contains(Event.current.mousePosition);
        var color=c.accent?new Color32(180,240,170,255):BubblePaper;
        if(!available) color=new Color32(179,176,169,255);
        else if(hover) color=c.accent?new Color32(210,255,190,255):new Color32(255,224,150,255);
        if(hover)
        {
            craftTip=c.tip;
            if(c.cost>0)
                craftTip+=available?$"\n互动后剩余 {visitors.charge-c.cost} / {visitors.Capacity} 充能":
                    $"\n还缺 {c.cost-visitors.charge} 互动充能";
        }
        PartySkin.Fill(new Rect(r.x+1,r.y+3,r.width,r.height),BubbleEdge,23);
        PartySkin.Fill(r,!available?Color.gray:hover?LitBrass:Brass,23);
        PartySkin.Fill(PartySkin.Inset(r,2),color,21);
        var style=c.accent && available?choiceAccent:choiceLabel;
        if(c.coins>0)
        {
            string amount=c.coins.ToString("N0");
            style.fontSize=c.text.Length+amount.Length>10?14:16;
            float title=style.CalcSize(new GUIContent(c.text)).x;
            float figure=style.CalcSize(new GUIContent(amount)).x;
            float x=r.center.x-(title+figure+36)/2;
            GUI.Label(new Rect(x,r.y,title+2,r.height),c.text,style);
            HallGlyph(new Rect(x+title+5,r.center.y-13,26,26),Seal.Gold);
            GUI.Label(new Rect(x+title+34,r.y,figure+2,r.height),amount,style);
        }
        else
        {
            bool compact=r.width<140;
            float side=compact?22:30;
            HallGlyph(new Rect(r.x+(compact?6:10),r.center.y-side/2,side,side),c.sign);
            var label=new Rect(r.x+(compact?29:41),r.y,r.width-(compact?36:c.cost>0?112:51),r.height);
            style.fontSize=Mathf.Clamp(Mathf.FloorToInt(label.width/Math.Max(1,c.text.Length)),13,17);
            GUI.Label(label,c.text,style);
            if(c.cost>0) ChargeMark(r.xMax-72,r.y+10,-c.cost);
        }
        return available && GUI.Button(r,GUIContent.none,GUIStyle.none);
    }

    // 首层只放可以对这笔订单执行的动作。具体档位、交付限制和二次确认沿用同一组气泡。
    private List<GuestChoice> GuestChoices(Visitor v,VisitUnit u)
    {
        var d=v.deal;
        var o=u.order;
        var choices=new List<GuestChoice>(8);
        void Add(string label,Seal sign,Action run,string tip=null,int cost=0,bool accent=false,int coins=0)
            =>choices.Add(new GuestChoice(label,sign,run,tip,cost,accent,coins));
        void Go(string mode) { demandMode=mode;visitMessage=""; }
        void Report(string text)
        {
            demandMode="";
            if(u.closed || u.Active) demandPopup=false;
            VisitFeedback(text);
        }
        void HandIn()=>Report(SubmitUnit(v,u,visitCap,allowFinished));
        void Back()=>Add("返回",Seal.Route,PreviousGuestChoices);

        if(u.closed)
        {
            Add(UnitStatus(u),Seal.Commission,()=>demandPopup=false,
                u.done && !u.Selling?"已得金币 "+u.paid:"点击收起");
            return choices;
        }
        if(demandMode=="讲价")
        {
            for(int i=0;i<4;i++)
            {
                int k=i,rate=BargainRate(u.Selling,k);
                string offer=(u.Selling?"降":"涨")+rate+"%";
                string risk=k<2?"失败时价格不变":$"失败时可能被反价 {(k==2?5:10)}%";
                Add(offer,Seal.Gold,()=>Report(Bargain(v,u,k)),
                    $"基础货款{offer}\n{risk}",d.BargainCost(u,k));
            }
            Back();
            return choices;
        }
        if(demandMode=="协商")
        {
            for(int i=0;i<u.extras.Count;i++)
            {
                var x=u.extras[i];
                if(x.changed) continue;
                Add("更换附加"+(i+1),Seal.Contract,()=>Report(Negotiate(v,u,x)),
                    u.Label(x)+"\n限更换一次，没有可用条件时不扣充能。",d.SwapCost(u,x));
            }
            Back();
            return choices;
        }
        if(demandMode=="品质")
        {
            for(int i=0;i<9;i++)
            {
                var grade=(Q)i;
                Add(EquipmentQualityRules.Label(grade),Seal.Rank,()=>{visitCap=grade;PreviousGuestChoices();},
                    "一键交付时允许使用的最高品质",accent:visitCap==grade);
            }
            Back();
            return choices;
        }
        if(demandMode=="跳过条件")
        {
            Add("放弃招募并交付",Seal.Penalty,HandIn,
                "交付后无法招募该英雄，保留已完成的奖励。\n"+DemandSummary(u,PreviewVisit(o,visitCap,allowFinished)));
            Back();
            return choices;
        }
        if(demandMode=="结束")
        {
            string warning="已发报酬保留，暂存物品退还。";
            if(!u.done && u.Line?.Gear!=null) warning+="\n影响该项基础要求对应的店铺口碑。";
            if(u.kind==DemandKind.加工 && u.Active && !u.done) warning+="未归还的来料需按价值的 120% 赔付。";
            if(v.hero!=null) warning+="放弃后无法招募该英雄。";
            if(u.Active && !u.done && v.office!=null) warning+="声望 −"+VisitPenalty(o);
            Add("确认放弃本项",Seal.Penalty,()=>Report(DropUnit(v,u)),warning);
            Back();
            return choices;
        }
        if(u.Selling)
        {
            Add("买入 "+SaleCost(u)+" 金币",Seal.Market,()=>Report(PurchaseUnit(v,u)),
                TermTip(u,null)+$"\n共需 {SaleCost(u)} 金币 · 持有 {gold:N0} 金币",accent:true);
            foreach(var x in u.extras)
            {
                if(x.offer==null && x.kind!=ExtraKind.抵价) continue;
                string tag=x.offer==null?"抵价 "+x.coins:x.kind+" "+x.offer.price;
                Add((x.include?"取消":"")+tag,Seal.Reserve,()=>x.include=!x.include,TermTip(u,x),accent:x.include);
            }
            if(u.more!=null && !u.more.sold)
                Add("另购 "+u.more.price+" 金币",Seal.Chest,()=>Report(PurchaseUnit(v,u,true)),
                    "单独购买求购物品\n"+Bundle(u.more));
        }
        else if(!u.Active && !u.done)
            Add("接取委托",Seal.Commission,()=>Report(AcceptUnit(v,u)),
                $"第 {Today+o.duration} 回合结束前交付\n"+TermTip(u,null),accent:true);
        if(u.Editable)
        {
            if(!u.haggled) Add("讲价",Seal.Gold,()=>Go("讲价"),"选择讲价幅度，查看充能消耗和失败风险。");
            if(!LessonGuest(v) && u.extras.Exists(x=>!x.changed)) Add("协商",Seal.Contract,()=>Go("协商"),"选择一项附加需求进行更换。");
            if(!LessonGuest(v) && d.CanRefresh(u))
                Add("推荐商品",Seal.Loot,()=>Report(Recommend(v,u)),"刷新本项及附加需求。",d.RefreshCost(u));
            if(u.Selling && !u.asked)
                Add("求购",Seal.Market,()=>Report(AskForGoods(v,u)),"询问访客是否还有其他货物。",d.AskCost(u));
        }
        if(!u.Selling && (u.Active || u.kind!=DemandKind.加工) && u.Line.Gear is EquipmentDefinition gear &&
            inventory.Blueprints.HasBlueprint(gear.id) &&
            BlacksmithFunctionRules.TryGetBlueprintFunction(gear,out var station))
            Add("去制造",Seal.Training,()=>OpenGuestRecipe(u.Line,station,gear),gear.displayName);
        if(visitors.serviceDebt>0)
            Add("偿还欠款",Seal.Levy,()=>
            {
                int paid=Math.Min(gold,visitors.serviceDebt);
                gold-=paid;
                visitors.serviceDebt-=paid;
                visitMessage=$"已偿还 {paid} 金币，剩余欠款 {visitors.serviceDebt} 金币。";
            },"偿还来料欠款 "+visitors.serviceDebt+" 金币");
        Add(u.done?"放弃追加":u.Active?"放弃此项":"谢绝此项",Seal.Penalty,()=>Go("结束"));
        return choices;
    }
}
