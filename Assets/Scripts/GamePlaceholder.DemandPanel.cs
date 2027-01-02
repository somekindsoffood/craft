using System;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private bool demandPopup;
    private int demandIndex;
    private string demandMode="";

    private string DemandSummary(VisitUnit u,DeliveryBatch batch)
    {
        if(!batch.Ready) return $"还缺 {batch.missing} 件";
        var missed=u.extras.Where(x=>!x.earned && x.kind!=ExtraKind.追加 && !Earnable(u,batch).Contains(x)).ToList();
        if(!u.done && missed.Count>0) return "将错过 · "+string.Join("、",missed.Select(u.Label));
        return u.Pending>0?"追加交付":"满足全部随单条件";
    }
    private string UnitStatus(VisitUnit u)=>u.closed?u.Perfect?"全部达成":u.done?"基础已完成":"已结束":
        u.done && !u.Active?"待追加":u.Active?(u.done?"可追加":"执行中")+" · 第 "+u.order.due+" 回合截止":
        u.Selling?"现货":$"接单后 {u.order.duration} 回合";

    // 主需求固定对齐，气泡按实际附加项延长。操作栏始终避开最宽的一行。
    private readonly struct DealLayout
    {
        public const float Width=1240, RowHeight=152, Actions=48, Gap=9;
        public const float MainWidth=302, EndPadding=12;
        private const float Footer=62, Tail=20;
        private readonly VisitDeal deal;
        public readonly Rect tracker,viewport,content;
        public readonly float height;
        public float portraitX=>157;
        public float MaxScroll=>content.height-viewport.height;

        public DealLayout(VisitDeal deal,float height)
        {
            this.deal=deal;
            this.height=height;
            float widest=CardWidth(0);
            foreach(var unit in deal.units) widest=Mathf.Max(widest,CardWidth(unit.extras.Count));
            float rows=Mathf.Max(0,deal.units.Sum(RowSize)-Gap+6);
            float visible=Mathf.Min(rows,height-Footer);
            viewport=new Rect(318,Mathf.Floor((height-visible-Footer)/2),Tail+widest+26,visible);
            content=new Rect(0,0,Tail+widest+4,rows);
            tracker=new Rect(viewport.x+Tail,viewport.yMax+8,widest,50);
        }

        private static float CardWidth(int extras)=>MainWidth+EndPadding+(extras switch {0=>0,1=>210,_=>346});

        // 行坐标相对滚动内容，操作菜单使用窗口坐标。
        private static float RowSize(VisitUnit u)=>RowHeight+Gap+(u.Selling?0:Actions);
        public Rect Row(int index)
        {
            float top=0;
            for(int i=0;i<index;i++) top+=RowSize(deal.units[i]);
            var u=deal.units[index];
            return new Rect(Tail,top,CardWidth(u.extras.Count),RowSize(u)-Gap);
        }

        public Rect Choices(int index,int count,float scroll)
        {
            float y=viewport.y+Row(index).center.y-scroll;
            float h=count*53-7;
            return new Rect(viewport.xMax+10,Mathf.Clamp(y-h/2,57,height-h-42),198,h);
        }
    }

    private static readonly Color32 PaperInk=new(73,42,24,255), PaperGold=new(184,120,49,255),
        BubbleEdge=new(81,44,21,255), BubblePaper=new(255,243,209,255),
        SalePaper=new(191,222,246,255), SaleRim=new(72,131,178,255);
    private GUIStyle guestText,guestName,guestHint,choiceLabel,choiceAccent;

    // 在当前 GUI 分组内直接绘制，避免屏幕缩放后旋转中心偏离气泡。
    private void BubbleDiamond(Vector2 center,float diameter,Color color)
    {
        if(Event.current.type==EventType.Repaint)
            GUI.DrawTexture(AtCenter(center,diameter,diameter),partySkin.DiamondMask,
                ScaleMode.StretchToFill,true,0,color,0,0);
    }

    private void SpeechPaper(Rect box,bool selected=false,bool hover=false,bool up=false,VisitUnit unit=null,
        float? pointerX=null,bool down=false,bool accepted=false)
    {
        if(Event.current.type!=EventType.Repaint) return;
        var point=pointerX.HasValue ? new Vector2(Mathf.Clamp(pointerX.Value,box.x+31,box.xMax-31),down?box.yMax-4:box.y+4) :
            up?new Vector2(box.center.x,box.y+4):new Vector2(box.x+4,box.center.y);
        Color rim=selected?new Color32(239,163,51,255):hover?LitBrass:PaperGold;
        Color fill;
        if(unit?.Selling==true)
        {
            rim=selected?new Color32(35,101,164,255):hover?new Color32(98,170,213,255):SaleRim;
            fill=selected?new Color32(165,211,245,255):hover?new Color32(218,239,255,255):SalePaper;
        }
        else if(accepted || unit?.Active==true)
        {
            rim=selected?new Color32(8,106,63,255):hover?new Color32(28,231,110,255):new Color32(16,161,80,255);
            fill=hover?new Color32(164,255,157,255):new Color32(125,246,139,255);
        }
        else fill=selected?new Color32(255,246,199,255):hover?new Color32(255,250,229,255):BubblePaper;
        PartySkin.Fill(new Rect(box.x+1,box.y+4,box.width,box.height),new Color32(20,10,4,125),26);
        void Layer(float inset,Color tint)
        {
            PartySkin.Fill(PartySkin.Inset(box,inset),tint,26-inset);
            BubbleDiamond(point,40-inset*2,tint);
        }
        Layer(0,BubbleEdge);
        Layer(2,rim);
        Layer(selected?7:accepted || unit?.Active==true?5:4,fill);
    }

    private void SelectDemand(int index)
    {
        demandPopup=!demandPopup || demandIndex!=index;
        demandIndex=index;
        demandMode=visitMessage="";
        craftTip=null;
    }

    private void DrawDeal(Rect view,Visitor v)
    {
        var d=v.deal;
        if(v.AwaitingRecruitment) demandPopup=false;
        var layout=new DealLayout(d,Mathf.Min(view.height-16,864));
        var box=AtCenter(view.center,DealLayout.Width,layout.height);
        var ev=Event.current;
        guestText??=PartySkin.Label(16,PaperInk,false,false,true);
        guestName??=PartySkin.Label(19,PartySkin.Cream,true,true);
        guestHint??=PartySkin.Label(15,PartySkin.Cream,false,true,true);
        GUI.BeginGroup(box);
        try
        {
            Mark(Hint.Close,LedgerCloseArea(new Rect(Vector2.zero,box.size),62));
            if(PageCloseButton(new Rect(Vector2.zero,box.size))) {BackFromVisit();return;}
            GuestPortrait(v,layout.portraitX,layout.height);
            if(visitHeroDetails)
            {
                GUI.BeginGroup(new Rect(layout.portraitX-156,(layout.height-600)/2,1000,600));
                DrawVisitHeroDetails(v);
                GUI.EndGroup();
                return;
            }
            if(v.AwaitingRecruitment)
            {
                var reply=AtCenter(new Vector2(layout.portraitX+496,layout.height/2),602,172);
                SpeechPaper(reply);
                GUI.Label(new Rect(reply.x+20,reply.y+15,562,64),v.hero.displayName+" 已收到全部货物，是否邀请加入驻军？\n报酬已结清，关闭后可以稍后决定。",partySkin.center);
                Mark(Hint.Join,new Rect(reply.x+83,reply.y+97,206,46));
                if(partySkin.Button(new Rect(reply.x+83,reply.y+97,206,46),"邀请加入",true)) VisitFeedback(ResolveGuest(v,true));
                else if(partySkin.Button(new Rect(reply.x+312,reply.y+97,206,46),"告别")) VisitFeedback(ResolveGuest(v,false));
                return;
            }
            bool inside=layout.viewport.Contains(ev.mousePosition);
            visitScroll.y=Mathf.Clamp(visitScroll.y,0,layout.MaxScroll);
            visitScroll=GUI.BeginScrollView(layout.viewport,visitScroll,layout.content);
            try
            {
                for(int i=0;i<d.units.Count;i++)
                {
                    Rect row=layout.Row(i);
                    if(row.yMax<=visitScroll.y || row.y>=visitScroll.y+layout.viewport.height) continue;
                    var unit=d.units[i];
                    bool hover=GUI.enabled && inside && row.Contains(ev.mousePosition);
                    SpeechPaper(row,demandPopup && demandIndex==i,hover,unit:unit);
                    var terms=new Rect(row.x,row.y,row.width,DealLayout.RowHeight);
                    DemandCard(terms,v,unit,hover);
                    if(!unit.Selling && DrawDeliveryActions(row,v,i)) return;
                    if(GUI.Button(terms,GUIContent.none,GUIStyle.none))
                    {
                        SelectDemand(i);
                        return;
                    }
                }
            }
            finally {GUI.EndScrollView();}
            if(demandPopup)
            {
                var selected=layout.Row(demandIndex);
                if(selected.yMax<=visitScroll.y || selected.y>=visitScroll.y+layout.viewport.height)
                {
                    demandPopup=false;
                    demandMode="";
                }
            }
            DrawDealProgress(layout.tracker,v);
            if(demandPopup)
            {
                var menu=DrawUnitActions(v,d.units[demandIndex],layout);
                if(GUI.enabled && ev.type==EventType.MouseDown && !inside &&
                    !menu.Contains(ev.mousePosition))
                {
                    demandPopup=false;
                    demandMode="";
                    ev.Use();
                }
            }
        }
        finally {GUI.EndGroup();}
    }

    private void GuestPortrait(Visitor v,float x,float h)
    {
        var d=v.deal;
        float y=h*.5f-255;
        var face=new Rect(x-135,y,270,270);
        partySkin.Glow(face.center,385,new Color(.94f,.6f,.19f,.46f));
        VisitorPortrait(face,v);
        VisitorSign(new Rect(face.x-5,face.y,54,54),v);
        if(GUI.enabled && face.Contains(Event.current.mousePosition))
            craftTip=v.Title+" · 停留至第 "+v.staysUntil+" 回合"+(v.hero!=null?"\n点击查看英雄详情":"");
        if(v.hero!=null && GUI.Button(face,GUIContent.none,GUIStyle.none))
        {
            demandPopup=false;
            demandMode="";
            visitHeroDetails=!visitHeroDetails;
            visitorHeroScroll=Vector2.zero;
        }
        var nature=new Rect(face.xMax-139,face.yMax-48,148,34);
        PartySkin.Fill(nature,Walnut,16);
        GUI.Label(nature,d.CharacterLabel,shopNameStyle);
        if(GUI.enabled && nature.Contains(Event.current.mousePosition))
            craftTip=d.firstNature+" · "+VisitDeal.Effect(d.firstNature)+(d.secondNature==GuestNature.无?"":"\n"+d.secondNature+" · "+VisitDeal.Effect(d.secondNature));
        if(v.hero!=null && v.hero.trait.id!=TraitId.None)
        {
            var badge=new Rect(nature.x-43,nature.y-4,42,42);
            DrawTraitIcon(badge,v.hero.trait.id,v.hero.trait.level);
            if(GUI.enabled && badge.Contains(Event.current.mousePosition)) craftTip=v.hero.trait.Label+"\n"+v.hero.trait.Effect;
        }
        var band=new Rect(x-146,face.yMax-7,292,44);
        PartySkin.Fill(band,Brass,21);
        PartySkin.Fill(PartySkin.Inset(band,2),Walnut,19);
        GUI.Label(band,v.hero?.displayName??v.Title,guestName);
        var story=new GUIContent(v.story);
        float lines=guestText.CalcHeight(story,257);
        var talk=new Rect(x-149,band.yMax+25,298,Mathf.Clamp(lines+36,89,184));
        SpeechPaper(talk,up:true);
        GUI.Label(new Rect(x-128,talk.y+18,257,talk.height-36),story,guestText);
        if(GUI.enabled && lines>148 && talk.Contains(Event.current.mousePosition)) craftTip=v.story;
        if(!string.IsNullOrEmpty(visitMessage))
        {
            var feedback=new GUIContent(VisitFeedbackCaption(visitMessage));
            float noteHeight=Mathf.Clamp(guestHint.CalcHeight(feedback,260)+16,42,80);
            var note=new Rect(x-149,talk.yMax+9,298,Mathf.Min(noteHeight,h-talk.yMax-13));
            PartySkin.Fill(note,Walnut,14);
            DrawVisitFeedback(PartySkin.Inset(note,6),visitMessage,guestHint);
            if(GUI.enabled && note.Contains(Event.current.mousePosition)) craftTip=visitMessage;
        }
    }

    private void DemandDivider(Rect row,float x,bool main,bool sale)
    {
        var color=sale?(main?SaleRim:new Color32(86,147,188,168)):
            (main?PaperGold:new Color32(207,168,104,168));
        float inset=main?13:28;
        PartySkin.Fill(new Rect(x-1,row.y+inset,main?3:1,row.height-2*inset),color,1);
        if(!main) return;
        BubbleDiamond(new Vector2(x+.5f,row.center.y),17,color);
        BubbleDiamond(new Vector2(x+.5f,row.center.y),8,sale?SalePaper:BubblePaper);
    }

    private void DemandCard(Rect row,Visitor v,VisitUnit u,bool hover)
    {
        bool timed=!u.closed && !u.Selling;
        var badge=AtCenter(new Vector2(row.x+34,row.center.y-(timed?18:0)),36,36);
        HallGlyph(badge,u.Selling?Seal.Market:u.kind==DemandKind.加工?Seal.Training:Seal.Commission);
        if(timed)
        {
            var time=new Rect(row.x+14,row.center.y+8,26,26);
            HallGlyph(time,Seal.Time);
            RewardNumber.fontSize=16;
            GUI.Label(new Rect(time.xMax,time.y,22,26),(u.Active?Math.Max(0,u.order.due-Today):u.order.duration).ToString(),RewardNumber);
        }
        if(hover)
            craftTip=(u.Selling?"访客出售":u.kind==DemandKind.加工?"来料加工":"采购委托")+" · "+UnitStatus(u)+"\n"+u.Caption;
        int n=u.extras.Count;
        float split=row.x+DealLayout.MainWidth;
        float pitch=(row.xMax-split-DealLayout.EndPadding)/Math.Max(1,n);
        for(int j=0;j<=n;j++)
        {
            var extra=j==0?null:u.extras[j-1];
            float left=j==0?row.x+52:split+(j-1)*pitch;
            float width=j==0?split-left:pitch;
            if(j>0) DemandDivider(row,left,j==1,u.Selling);
            float side=j==0?136:n==1?116:94;
            float rewards=j==0?98:n==1?94:74;
            float start=left+(width-side-rewards)*.5f;
            var icon=new Rect(start,row.center.y-side/2,side,side);
            Mark(extra==null?Hint.Main:Hint.Extra,icon);
            DrawTerm(icon,u,extra);
            DrawTermRewards(new Rect(icon.xMax+3,row.y+9,rewards-6,row.height-18),v.deal,u,extra,hover);
            if(hover && icon.Contains(Event.current.mousePosition))
                craftTip=TermTip(u,extra);
        }
    }

    private string TermTip(VisitUnit u,VisitExtra x)
    {
        if(x!=null)
            return u.Label(x)+(x.earned?" · 已完成":"")+(x.offer==null?"":"\n"+Bundle(x.offer));
        if(u.Selling)
        {
            if(u.drawing==null) return Bundle(u.Sale)+"\n购买需 "+u.Price+" 金币";
            var sketch=u.drawing;
            return sketch.title+" · "+sketch.uses+" 次\n"+string.Join("\n",sketch.targets.Select((id,i)=>
                DecorationRegistry.Find(id).displayName+" +"+sketch.StyleBoost(i).ToString("0.##")+"%"));
        }
        string info=u.Caption+"\n"+UnitStatus(u);
        if(u.Active) info+=$" · 已交 {u.Line.delivered}/{u.Line.amount}";
        var traits=KnownTraits(u.Line.id);
        if(traits.Count>0) info+="\n图纸特性 · "+traits.Label;
        if(u.supplied.Count>0) info+="\n来料 · "+string.Join("、",u.supplied.Select(p=>Describe(p,p.quantity)));
        if(craftBlessing.OrdersLeft>0) info+=$"\n丰饶 ×{craftBlessing.VisitorMultiplier:0.#} · 图标为基础报价";
        return info;
    }

    private void DrawTerm(Rect icon,VisitUnit u,VisitExtra x)
    {
        int n=1;
        if((x==null && !u.Selling) || x?.kind==ExtraKind.追加)
        {
            var line=u.Line;
            if(line.Gear!=null) partySkin.DrawQuality(icon,line.quality,line.id,background:false);
            else if(line.materialQuality>=ItemQuality.Normal)
                partySkin.Glow(icon.center,icon.width*1.3f,MaterialQualityColor(line.materialQuality));
            if(line.Gear!=null)
            {
                BlueprintArt.Draw(icon,GetEquipmentIcon(line.Gear));
                ItemKinds.Draw(icon,ItemKinds.Kind.装备);
                DemandMark(icon,line.id);
            }
            else if(u.Design) DrawResource(icon,DecorationDesign.Id((DecorationRace)line.target));
            else DrawResource(icon,line.id);
            n=x?.amount??(line.amount-(u.done?u.extras.Where(a=>a.kind==ExtraKind.追加).Sum(a=>a.amount):0));
        }
        else if(x==null && u.drawing!=null) DrawResource(icon,DecorationDesign.Id(u.drawing.race));
        else if(x==null || x.offer!=null)
        {
            var goods=(x?.offer??u.Sale).goods;
            if(goods.Count>0) GuildIcon(icon,goods[0]);
            else HallGlyph(icon,Seal.Chest);
            n=goods.Sum(g=>g.quantity);
        }
        else
        {
            n=x.amount;
            switch(x.kind)
            {
                case ExtraKind.抵价: case ExtraKind.指定宝石: case ExtraKind.指定符文: DrawResource(icon,x.id);break;
                case ExtraKind.提质: RosterGlyph(icon,RosterIcon.Rank);n=u.Step(x);break;
                case ExtraKind.加急: HallGlyph(icon,Seal.Speed);n=u.Days(x);break;
                case ExtraKind.镶宝石: case ExtraKind.宝石成色: RosterGlyph(icon,RosterIcon.Diamond);break;
                case ExtraKind.镶符文: case ExtraKind.类型共鸣: case ExtraKind.起源共鸣: case ExtraKind.特殊共鸣:
                    HallGlyph(icon,Seal.Mark);break;
                case ExtraKind.图纸特性:
                    if(u.Line.Gear!=null)
                    {
                        DrawPlanArt(icon,GetEquipmentIcon(u.Line.Gear),u.Line.id,icon);
                    }
                    else AtelierGlyph(icon,AtelierIcon.Plans);
                    break;
                case ExtraKind.现购: HallGlyph(icon,Seal.Time);break;
                case ExtraKind.贡献: DrawGuildCoin(icon);break;
                default: HallGlyph(icon,Seal.Uniform);break;
            }
        }
        StackBadge(icon,Math.Max(1,n));
        if(x?.earned??u.done) RequirementCheck(icon);
    }

    private void DrawTermRewards(Rect rect,VisitDeal d,VisitUnit u,VisitExtra x,bool hover)
    {
        bool basic=x==null;
        var gifts=basic?u.order.prize:x.prize;
        bool hidden=basic && d.Has(GuestNature.神秘) && !u.done && gifts.Count>0;
        bool paid=x?.earned??u.done;
        int coins=basic?(u.Selling?-u.Price:u.Price):x.offer!=null?-x.offer.price:x.kind==ExtraKind.贡献?0:x.coins;
        int credit=basic?(u.Selling||u.order.office==null?0:d.BaseCredit(u.order)):x.credit;
        int fame=basic && !u.Selling && u.order.office!=null?u.order.fame:0;
        int charge=paid||u.closed?0:VisitorBook.ChargeReward(
            basic?u.BaseCharge+(d.Bases==0?d.firstBonus:0):u.ExtraCharge(x),NegotiationBonus);
        int count=(coins!=0?1:0)+(credit>0?1:0)+(fame>0?1:0)+(charge>0?1:0)+(hidden?1:gifts.Count);
        if(count==0) return;
        float step=Mathf.Min(32,rect.height/count);
        float top=rect.center.y-count*step/2;
        bool over=hover && rect.Contains(Event.current.mousePosition);
        if(over) craftTip="基础报价 · 实际交付按连单和赐福结算";
        void Reward(Seal sign,int amount,string hint,InventoryItem gift=null)
        {
            if(amount==0) return;
            var cell=new Rect(rect.x,top,rect.width,step);
            top+=step;
            string label=gift!=null?"*"+amount:(sign==Seal.Interaction?"+":"")+amount;
            float size=Mathf.Clamp(Mathf.Min(step-1,rect.width-label.Length*7-2),15,27);
            var mark=new Rect(cell.x,cell.center.y-size/2,size,size);
            if(gift!=null) GuildIcon(mark,gift); else HallGlyph(mark,sign);
            var number=RewardNumber;
            number.fontSize=Mathf.Clamp((int)((rect.width-size-2)*1.55f/label.Length),10,16);
            GUI.Label(new Rect(mark.xMax+2,cell.y,rect.width-size-2,cell.height),label,number);
            if(over && cell.Contains(Event.current.mousePosition)) craftTip=gift==null?hint+"  "+label:Describe(gift,amount);
        }
        Reward(Seal.Gold,coins,coins<0?"购入花费":u.Selling?"节省金币":"金币基础报价");
        Reward(Seal.Credit,credit,"贡献");
        Reward(Seal.Standing,fame,"声望");
        if(hidden) Reward(Seal.Chest,1,"神秘谢礼");
        else foreach(var item in gifts) Reward(Seal.Loot,item.quantity,"",item);
        Reward(Seal.Interaction,charge,"完成后恢复互动充能");
    }

    private GUIStyle rewardNumber;
    private GUIStyle RewardNumber=>rewardNumber??=new GUIStyle(partySkin.small){
        alignment=TextAnchor.MiddleLeft,fontSize=14,wordWrap=false,stretchWidth=false,
        fontStyle=FontStyle.Bold,clipping=TextClipping.Clip};
}
