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
        demandMode=demandMode is "品质" or "跳过条件" ? "交付" : "";
    }

    private Rect DrawUnitActions(Visitor v,VisitUnit u,DealLayout layout)
    {
        var choices=GuestChoices(v,u);
        bool group=demandMode=="交付" && !u.closed && u.Line?.Gear!=null;
        Rect menu=layout.Choices(demandIndex,choices.Count,group,visitScroll.y);
        if(group)
        {
            var frame=new Rect(menu.x,menu.y,menu.width,160);
            ChoiceGroup(frame);
        }
        for(int i=0;i<choices.Count;i++)
        {
            Rect button=group && i<3 ? new Rect(menu.x+8,menu.y+8+49*i,menu.width-16,45):
                new Rect(menu.x,menu.y+53*i+(group?9:0),menu.width,46);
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
            HallGlyph(new Rect(r.x+10,r.y+8,30,30),c.sign);
            var label=new Rect(r.x+41,r.y,r.width-(c.cost>0?112:51),r.height);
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
                Add(EquipmentQualityRules.Label(grade),Seal.Rank,()=>{visitCap=grade;Go("交付");},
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
            if(u.kind==DemandKind.加工 && u.Active && !u.done) warning+="未归还的来料需按价值的 120% 赔付。";
            if(v.hero!=null) warning+="放弃后无法招募该英雄。";
            if(u.Active && !u.done && v.office!=null) warning+="声望 −"+VisitPenalty(o);
            Add("确认放弃本项",Seal.Penalty,()=>Report(DropUnit(v,u)),warning);
            Back();
            return choices;
        }
        if(demandMode=="交付")
        {
            var batch=PreviewVisit(o,visitCap,allowFinished);
            var earned=Earnable(u,batch).ToList();
            string summary=$"已交 {u.Line.delivered}/{u.Line.amount} · "+DemandSummary(u,batch);
            void Deliver()
            {
                if(v.hero!=null && !u.done && earned.Count<u.extras.Count(x=>x.kind!=ExtraKind.追加))
                    Go("跳过条件");
                else HandIn();
            }
            Add("一键交付",Seal.Requisition,batch.Ready?Deliver:null,summary,accent:true,
                coins:batch.Ready?UnitQuote(v,u,earned):0);
            if(u.Line.Gear!=null)
            {
                Add("上限 · "+EquipmentQualityRules.Label(visitCap),Seal.Rank,()=>Go("品质"),"设置一键交付的品质上限");
                Add(allowFinished?"允许额外加工":"保护额外加工",Seal.Equipment,()=>allowFinished=!allowFinished,
                    "切换一键交付时是否允许交出带有额外加工的装备。",accent:!allowFinished);
            }
            Add("手动选择",Seal.Reserve,()=>OpenVisitDelivery(o),summary);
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
        else
        {
            if(!u.Active && !u.done)
                Add("接取委托",Seal.Commission,()=>Report(AcceptUnit(v,u)),
                    $"第 {Today+o.duration} 回合结束前交付\n"+TermTip(u,null),accent:true);
            if(u.Active || u.kind!=DemandKind.加工)
            {
                if(u.Design)
                {
                    var design=MatchingDesign(u);
                    Add("交付设计图",Seal.Contract,design==null?null:HandIn,
                        design?.title??"需要同族未使用的设计图",accent:true);
                }
                else Add("交付",Seal.Requisition,()=>Go("交付"),
                    $"已交 {u.Line.delivered}/{u.Line.amount} · 一键交付或手动选取",accent:u.Active || u.done);
            }
        }
        if(u.Editable)
        {
            if(!u.haggled) Add("讲价",Seal.Gold,()=>Go("讲价"),"选择讲价幅度，查看充能消耗和失败风险。");
            if(u.extras.Exists(x=>!x.changed)) Add("协商",Seal.Contract,()=>Go("协商"),"选择一项附加需求进行更换。");
            if(d.CanRefresh(u))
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
