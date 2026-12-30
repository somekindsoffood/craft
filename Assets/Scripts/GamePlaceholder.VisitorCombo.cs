using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private GUIStyle comboCount,comboDigit;

    private GUIStyle rewardAmount;

    // 悬浮只读取已锁定的奖励，不在绘制或交付时重抽。
    private void DrawComboRewards(Rect row,Visitor v,float anchor,int step,bool gift)
    {
        if(Event.current.type!=EventType.Repaint) return;
        craftTip=null;
        var d=v.deal;
        var entries=new List<(Action<Rect> draw,string amount)>();
        void Add(Seal seal,int n,bool percent=false)
        {
            if(n==0 && !percent) return;
            entries.Add((r=>HallGlyph(r,seal),percent?$"+{n}%":n.ToString("N0")));
        }
        void Charge(int n,bool percent=false)
        {
            if(n>0) entries.Add((r=>DrawBlessingIcon(r,BlessingKind.Abundance),percent?$"+{n}%":$"+{n}"));
        }
        void Scrolls(int count) => entries.Add((r=>DrawResource(r,EquipmentBlueprintItemRules.ScrollId),"×"+count));
        if(!gift)
        {
            if(d.units.Any(x=>!x.Selling))
            {
                Add(Seal.Gold,VisitDeal.CoinPercent(step),true);
                if(v.office!=null && step>1) Add(Seal.Credit,VisitDeal.ComboCreditPercent(step),true);
                Charge(VisitDeal.ComboChargePercent(step),true);
            }
        }
        else if(d.lockedGift is GuestGift prize)
        {
            Add(Seal.Gold,prize.coins);
            Add(Seal.Credit,prize.credit);
            Charge(prize.charge);
            if(prize.scrolls>0) Scrolls(prize.scrolls);
            foreach(var item in d.gift)
            {
                var plan=BlueprintOffer.Find(item.item?.definitionId);
                if(plan!=null && inventory.Blueprints.HasBlueprint(plan.id)) Scrolls(3*item.quantity);
                else entries.Add((r=>GuildIcon(r,item),"×"+item.quantity));
            }
            foreach(var id in prize.parts)
            {
                var part=ForgePart.Get(id);
                if(blacksmithWorkshop.RackFor(part.Station).owned.Contains(id))
                    Scrolls(WorkshopLoot.ScrollCount(part.Main,part.tier));
                else entries.Add((r=>{
                    if(part.Main) DrawBenchIcon(r,part.Station);
                    else WorkshopGlyph(r,3);
                },new[]{"","Ⅰ","Ⅱ","Ⅲ","Ⅳ"}[part.tier]));
            }
        }
        if(entries.Count==0) return;
        const int width=68,height=76;
        float w=entries.Count*width+14;
        float x=Mathf.Clamp(anchor-w/2,row.x,row.xMax-w);
        var box=new Rect(x,row.y-height-7,w,height);
        PartySkin.Fill(box,BubbleEdge,16);
        PartySkin.Fill(PartySkin.Inset(box,2),Brass,14);
        PartySkin.Fill(PartySkin.Inset(box,4),Walnut,12);
        rewardAmount??=PartySkin.Label(15,PartySkin.Cream,true,true);
        for(int i=0;i<entries.Count;i++)
        {
            var (draw,amount)=entries[i];
            float center=x+7+(i+.5f)*width;
            draw(AtCenter(new Vector2(center,amount==""?box.center.y:box.y+28),40,40));
            GUI.Label(new Rect(center-width/2,box.y+47,width,21),amount,rewardAmount);
        }
    }

    private void DrawDealProgress(Rect r,Visitor v)
    {
        var d=v.deal;
        int combo=d.Combo,total=d.Total;
        if(total==0) return;
        comboCount??=PartySkin.Label(17,PartySkin.Cream,true,true);
        comboDigit??=PartySkin.Label(14,PartySkin.Cream,true,true);
        var mouse=Event.current.mousePosition;
        bool hover=GUI.enabled && r.Contains(mouse);
        var gold=new Color32(252,198,102,255);
        PartySkin.Fill(r,Brass,r.height/2);
        PartySkin.Fill(PartySkin.Inset(r,2),new Color32(48,29,20,250),r.height/2-2);
        GUI.Label(new Rect(r.x+5,r.y,130,r.height),$"Combo  {combo}/{total}",comboCount);
        bool showGift=d.ShowGift(Today);
        float left=r.x+139;
        float span=(r.width-(showGift?201:157))/total;
        int step=Math.Min(total,combo+1);
        for(int i=0;i<total;i++)
        {
            var cell=new Rect(left+i*span,r.y,span,r.height);
            bool over=hover && cell.Contains(mouse);
            bool reached=i<combo;
            Rect bar=new Rect(cell.x+1.5f,r.y+10,span-3,30);
            PartySkin.Fill(bar,over?PartySkin.Cream:reached?gold:new Color32(151,106,67,255),7);
            PartySkin.Fill(PartySkin.Inset(bar,over?3:1.5f),reached?new Color32(38,122,90,255):new Color32(89,57,37,255),6);
            GUI.Label(bar,(i+1).ToString(),comboDigit);
            if(over) step=i+1;
        }
        var gift=new Rect(r.xMax-54,r.y,50,50);
        bool overGift=showGift && hover && mouse.x>=gift.x;
        if(showGift)
        {
            partySkin.Glow(gift.center,68,new Color(1,.69f,.12f,overGift?.85f:.5f));
            DrawWrappedGift(gift);
        }
        if(hover) DrawComboRewards(r,v,overGift?gift.center.x:mouse.x,step,overGift);
    }

    private static void DrawWrappedGift(Rect box)
    {
        if(Event.current.type!=EventType.Repaint) return;
        Color paper=new Color32(190,45,42,255);
        Color ribbon=new Color32(255,212,102,255);
        void Part(float x,float y,float w,float h,Color color,float radius=1) =>
            PartySkin.Fill(new Rect(box.x+x,box.y+y,w,h),color,radius);
        for(int x=10;x<=24;x+=14)
        {
            Part(x,6,16,12,ribbon,6);
            Part(x+3,9,10,6,paper,3);
        }
        Part(7,19,36,25,BubbleEdge,4);
        Part(9,21,32,21,paper,3);
        Part(5,14,40,12,BubbleEdge,3);
        Part(6,15,38,8,paper,2);
        Part(6,22,38,2,ribbon);
        Part(21,14,8,28,ribbon);
        Part(20,11,10,7,ribbon,3);
    }
}
