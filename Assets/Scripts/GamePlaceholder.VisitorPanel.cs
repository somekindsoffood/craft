using System;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private EquipmentQuality visitCap;
    private bool allowFinished,showVisitCap,showVisitorWares,visitHeroDetails;
    private GUIStyle visitItemTitle;
    private string visitorRecipe, visitMessage;
    private Vector2 visitScroll, bookScroll, visitorHeroScroll;
    private int visitFilter;
    private static readonly string[] visitTabs={"全部","普通","行会","英雄","领主府","可交付","即将到期"};
    private void InspectVisit(Visitor v)
    {
        demandPopup=false;
        selectedRequest=v;
        demandIndex=Math.Max(0,v.deal?.units.FindIndex(x=>!x.closed)??0);
        demandMode="";
        visitCap=EquipmentQuality.Excellent;
        selectedWare=null;
        allowFinished=showVisitCap=showVisitorWares=visitHeroDetails=false;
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
    private void VisitorSign(Rect box,Visitor v)
    {
        var (symbol,label)=v.type switch
        {
            VisitorType.Hero => (Seal.Allegiance,"英雄"),
            VisitorType.Guild => (Seal.Contract,"行会"),
            VisitorType.Lord => (Seal.Crown,"领主府"),
            _ => (Seal.Militia,"士兵")
        };
        HallGlyph(PartySkin.Inset(box,box.width*.035f),symbol);
        if(GUI.enabled && box.Contains(Event.current.mousePosition)) craftTip=label+"来访";
    }

    private static string VisitFeedbackCaption(string message) =>
        message?.StartsWith("金币 +",StringComparison.Ordinal)==true ? message.Substring(3) : message;

    private void DrawVisitFeedback(Rect rect,string message,GUIStyle style)
    {
        string text=VisitFeedbackCaption(message);
        if(text!=message)
        {
            float width=Mathf.Min(rect.width-28,style.CalcSize(new GUIContent(text)).x+4);
            float left=rect.center.x-(width+28)/2;
            HallGlyph(new Rect(left,rect.center.y-12,24,24),Seal.Gold);
            rect.x=left+28;
            rect.width=width;
        }
        GUI.Label(rect,text,style);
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
        StockLedger.Board(box,box.y+101,box.yMax-56);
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
        bookScroll=GUI.BeginScrollView(new Rect(21,108,934,431),bookScroll,new Rect(0,0,908,Math.Max(90,rows.Length*76)));
        if(rows.Length==0) GUI.Label(new Rect(12,16,880,38),"暂无对应委托。点击柜台的访客肖像洽谈。",partySkin.body);
        for(int i=0;i<rows.Length;i++)
        {
            var v=rows[i];
            float y=76*i;
            var row=new Rect(0,y,908,71);
            bool ready=VisitReady(v);
            if(i>0) StockLedger.Seam(0,y-3,row.width);
            if(ready || row.Contains(Event.current.mousePosition))
                PartySkin.Fill(row,ready?new Color32(65,148,86,34):new Color32(183,128,58,30),5);
            VisitorPortrait(new Rect(5,y+2,65,65),v);
            VisitorSign(new Rect(2,y+2,31,31),v);
            GUI.Label(new Rect(80,y+7,615,27),v.Title+"   ·   "+GuildOffice.Grades[v.grade],partySkin.strong);
            VisitProgress(new Rect(80,y+34,616,28),v);
            GUI.Label(new Rect(701,y+6,199,55),v.AwaitingRecruitment?"待选择是否招募":$"第 {v.due} 回合截止\n"+(ready?"可以交付":"查看详情"),partySkin.body);
            if(GUI.Button(row,GUIContent.none,GUIStyle.none)) InspectVisit(v);
        }
        GUI.EndScrollView();
        DrawVisitFeedback(new Rect(24,551,910,34),string.IsNullOrEmpty(shopNotice)||Time.unscaledTime>=shopNoticeUntil?
            "点击订单查看交付清单。限期含截止回合，放弃或逾期将退回暂存物品。":shopNotice,partySkin.hint);
        GUI.EndGroup();
    }

    private void VisitProgress(Rect row,Visitor visitor,DeliveryBatch selection=null)
    {
        float width=row.width/Mathf.Max(1,visitor.lines.Count);
        foreach(var line in visitor.lines)
        {
            int submitted=line.delivered+(selection?.Count(line)??0);
            bool ready=selection==null ? VisitLineReady(line) : submitted>=line.amount;
            string name=line.Gear?.displayName ?? line.requestedName ?? line.ItemName;
            var label=new GUIContent($"{name} {submitted}/{line.amount}");
            float w=Mathf.Min(width-25,partySkin.body.CalcSize(label).x+3);
            GUI.Label(new Rect(row.x,row.y,w,row.height),label,partySkin.body);
            if(ready) RequirementCheck(new Rect(row.x+w,row.y,18,row.height));
            row.x+=width;
        }
    }

    private void DrawVisitItem(Rect slot,VisitorLine line)
    {
        if (Event.current.type!=EventType.Repaint) return;
        if (line.Gear!=null) partySkin.DrawQuality(slot,line.quality,line.id,background:false);
        else if (line.materialQuality>=ItemQuality.Normal)
            partySkin.Glow(slot.center,slot.width*1.35f,MaterialQualityColor(line.materialQuality));
        DrawResource(slot,line.id);
        if(VisitLineReady(line)) RequirementCheck(slot);
        if (GUI.enabled && slot.Contains(Event.current.mousePosition)) craftTip=$"{line.Label}  ×{line.Left}";
    }

    private void DrawVisit(Rect view,Visitor v)
    {
        if(v.deal!=null) {DrawDeal(view,v);return;}
        var box=AtCenter(view.center,988,572);
        StockLedger.Board(box,box.y+54,box.yMax-66);
        StockLedger.Divider(box.x+304,box.y+58,box.yMax-97);
        if(PageCloseButton(box)) {BackFromVisit();return;}
        GUI.BeginGroup(box);
        bool waiting=visitors.Waiting(v);
        bool buying=v.lines.Count>0;
        bool selling=v.wares.Count>0;
        bool wares=selling && (showVisitorWares || !buying);
        if(wares) showVisitCap=false;
        var limit=new Rect(864,510,46,42);
        var menu=new Rect(378,426,590,76);
        var e=Event.current;
        if(showVisitCap && e.type==EventType.MouseDown && !menu.Contains(e.mousePosition) && !limit.Contains(e.mousePosition))
        {
            showVisitCap=false;
            e.Use();
        }
        var batch=PreviewVisit(v,visitCap,allowFinished);
        DrawVisitPortrait(v);
        if(v.hero!=null && (visitHeroDetails || v.AwaitingRecruitment))
        {
            GUI.Label(new Rect(26,11,650,39),visitHeroDetails?"英雄详情":"委托已完成",partySkin.heading);
            if(visitHeroDetails) DrawVisitHeroDetails(v);
            else DrawRecruitChoice(v,batch);
            GUI.EndGroup();
            return;
        }
        GUI.Label(new Rect(26,11,416,39),v.hero!=null?"英雄来访":v.Title,partySkin.heading);
        if(selling && buying)
        {
            if(partySkin.Button(new Rect(458,12,111,34),"委托",!wares)) showVisitorWares=false;
            if(partySkin.Button(new Rect(576,12,118,34),"随身商品",wares)) showVisitorWares=true;
        }
        int left=v.TurnsLeft(Today);
        GUI.Label(new Rect(725,11,53,38),waiting?"停留":"期限",partySkin.center);
        DrawSandglass(new Vector2(811,30),31,left,!waiting && left<=1);
        if (GUI.enabled && new Rect(721,10,122,40).Contains(Event.current.mousePosition))
            craftTip=waiting?$"还会停留 {left} 回合（含今天）":$"第 {v.due} 回合结束前交付";
        if(wares) DrawVisitWares(v);
        else if(buying)
        {
            DrawVisitRequests(v);
            DrawVisitRewards(new Rect(312,348,656,127),v,batch);
        }
        DrawVisitFeedback(new Rect(26,478,927,31),visitMessage,partySkin.hint);
        if(partySkin.Button(new Rect(20,510,126,42),waiting?"谢绝访客":"放弃委托"))
        {
            if(!waiting && !visitMessage.StartsWith("再次点击确认放弃")) visitMessage="再次点击确认放弃"+(v.office==null?"":$"，声望 −{VisitPenalty(v)}");
            else {CancelVisit(v); VisitFeedback(waiting?"访客已离开":"已放弃，暂存物品已退回");}
        }
        if(!wares && buying) DrawVisitActions(v,waiting,batch,limit,menu);
        GUI.EndGroup();
    }

    private void BackFromVisit()
    {
        if(visitHeroDetails) visitHeroDetails=false;
        else if(demandPopup && demandMode!="") PreviousGuestChoices();
        else if(demandPopup) demandPopup=false;
        else if(showVisitCap) showVisitCap=false;
        else if(showVisitorWares && selectedRequest.lines.Count>0) showVisitorWares=false;
        else selectedRequest=null;
    }

    private void DrawVisitPortrait(Visitor v)
    {
        if(v.hero is not GameCharacter h)
        {
            VisitorPortrait(AtCenter(new Vector2(159,166),197,197),v);
            VisitorSign(new Rect(33,70,56,56),v);
            PartySkin.Fill(new Rect(43,272,232,1),PartySkin.Rule);
            GUI.Label(new Rect(42,281,234,185),v.story,new GUIStyle(partySkin.body){wordWrap=true,alignment=TextAnchor.UpperLeft});
            return;
        }

        var face=new Rect(48,68,222,222);
        if(GUI.enabled && face.Contains(Event.current.mousePosition))
        {
            partySkin.Glow(face.center,254,new Color(.96f,.72f,.32f,.55f));
            craftTip=visitHeroDetails?"返回委托":"查看英雄详情";
        }
        VisitorPortrait(face,v);
        VisitorSign(new Rect(33,70,56,56),v);
        if(GUI.Button(face,GUIContent.none,GUIStyle.none))
        {
            visitHeroDetails=!visitHeroDetails;
            visitorHeroScroll=Vector2.zero;
            craftTip=null;
        }
        visitItemTitle??=PartySkin.Label(20,PartySkin.Teal,true,true);
        GUI.Label(new Rect(26,294,266,34),h.displayName,visitItemTitle);
        IconText(new Rect(45,330,148,38),Seal.Requisition,h.profession,"职业");
        IconText(new Rect(198,330,80,38),Seal.Experience,h.level.ToString(),"等级");
        PartySkin.Fill(new Rect(43,376,232,1),PartySkin.Rule);
        var talent = new Rect(49,391,222,62);
        string trait=string.IsNullOrEmpty(h.trait.Label)?"无天赋":h.trait.Label;
        if(h.trait.id!=TraitId.None)
            DrawTraitIcon(new Rect(talent.x,talent.y+4,54,54),h.trait.id,h.trait.level);
        GUI.Label(new Rect(talent.x+60,talent.y,162,62),trait,partySkin.section);
        if(GUI.enabled && talent.Contains(Event.current.mousePosition)) craftTip="天赋 · "+trait+"\n"+h.trait.Effect;
    }

    private void DrawVisitHeroDetails(Visitor v)
    {
        var h=v.hero;
        // 气泡式访客没有委托簿的整页底图，展开英雄详情时需自带底板。
        if(v.deal!=null)
        {
            StockLedger.Board(new Rect(306,8,672,562),63,490);
            GUI.Label(new Rect(334,18,595,40),h.displayName+"    ·    英雄详情",partySkin.heading);
        }
        var values=HeroCombatValues(h);
        float statsHeight=34*Mathf.CeilToInt(values.Length/3f);
        const float width=595;
        var wrap=new GUIStyle(partySkin.body){wordWrap=true,alignment=TextAnchor.UpperLeft};
        string trait=string.IsNullOrEmpty(h.trait.Effect)?"暂无天赋":h.trait.Label+"    "+h.trait.Effect;
        float skillY=46+wrap.CalcHeight(new GUIContent(trait),width);
        float statY=skillY+CharacterSkillRows(h,skillY,width,false)+16;
        float storyY=statY+statsHeight+52;
        float total=storyY+wrap.CalcHeight(new GUIContent(v.story),width)+8;
        visitorHeroScroll=GUI.BeginScrollView(new Rect(332,72,623,388),visitorHeroScroll,new Rect(0,0,width,total));
        GUI.Label(new Rect(0,0,width,28),"天赋",partySkin.section);
        GUI.Label(new Rect(0,32,width,skillY-32),trait,wrap);
        CharacterSkillRows(h,skillY,width,true);
        GUI.Label(new Rect(0,statY,width,28),"战斗属性",partySkin.section);
        for(int i=0;i<values.Length;i++)
            StatValue(new Rect(i%3*width/3,statY+32+i/3*34,width/3-4,34),values[i].label,values[i].value);
        GUI.Label(new Rect(0,storyY,width,total-storyY),v.story,wrap);
        GUI.EndScrollView();
        if(partySkin.Button(new Rect(792,510,174,42),v.AwaitingRecruitment?"返回招募选择":"返回委托",true))
            visitHeroDetails=false;
    }

    private void DrawRecruitChoice(Visitor v,DeliveryBatch batch)
    {
        GUI.Label(new Rect(320,60,640,36),$"{v.hero.displayName} 已收到全部装备，是否邀请加入驻军？",partySkin.heading);
        DrawVisitRewards(new Rect(312,108,656,132),v,batch,false,"招募英雄");
        DrawVisitRewards(new Rect(312,312,656,132),v,batch,false,"不招募");
        GUI.Label(new Rect(330,246,425,41),"领取全部奖励，英雄空装加入基地。",partySkin.body);
        GUI.Label(new Rect(330,450,425,41),"领取全额货款及所示谢礼，英雄离开。",partySkin.body);
        if(partySkin.Button(new Rect(786,245,174,43),"招募英雄",true,true))
            VisitFeedback(SettleVisit(v,batch,true));
        else if(partySkin.Button(new Rect(786,449,174,43),"不招募"))
            VisitFeedback(SettleVisit(v,batch,false));
        GUI.Label(new Rect(320,509,640,36),string.IsNullOrEmpty(visitMessage)?"关闭后可回到柜台继续选择。":visitMessage,partySkin.hint);
    }

    private void OpenGuestRecipe(VisitorLine line,BlacksmithFunction station,EquipmentDefinition gear)
    {
        ResetSalvage();
        steadyForgePlans=null;
        visitorRecipe=line.id;
        selectedForgePlan=gear.id;
        taskFilter=taskPlans.ContainsKey(line.id);
        recentFilter=false;
        selectedBlacksmithFunction=(int)station;
        selectedBlacksmithProcessingOption=EquipmentProcessingOption.None;
        lastWorkshop=(int)station;
        workshopCategory=gear.category;
        favoritesOnly=suppliesOnly=sortByStock=false;
        blacksmithOperationScroll=Vector2.zero;
        selectedRequest=null;
        shopOverlay=ShopOverlay.None;
    }

    private void DrawVisitRequests(Visitor v)
    {
        GUI.Label(new Rect(335,68,140,32),"需求",partySkin.heading);
        GUI.Label(new Rect(747,69,196,30),v.due>0?$"第 {v.due} 回合截止":$"接单后 {v.duration} 回合内交付",partySkin.center);
        PartySkin.Fill(new Rect(335,103,610,1),PartySkin.Rule);
        int count=v.lines.Count;
        bool single=count==1;
        for(int i=0;i<count;i++)
        {
            var line=v.lines[i];
            float size=single?202:count==2?139:103;
            float x=single?365:326+i%2*315;
            float cy=count<=2?218:163+i/2*108;
            DrawVisitItem(new Rect(x,cy-size*.5f,size,size),line);
            float textX=x+size+(single?22:6);
            float w=single?309:304-size;
            visitItemTitle??=PartySkin.Label(20,PartySkin.Teal,true,true);
            var label=single?visitItemTitle:partySkin.strong;
            string number=line.delivered==0 ? $"×{line.amount}" : $"{line.delivered}/{line.amount}";
            GUI.Label(new Rect(textX,cy-(single?69:50),w,single?43:31),$"{line.ItemName}   {number}",label);
            GUI.Label(new Rect(textX,cy-(single?28:20),w,31),line.Requirement,partySkin.center);
            var action=AtCenter(new Vector2(textX+w*.5f,cy+(single?42:31)),single?158:115,single?40:30);
            if(line.Left==0) GUI.Label(action,"已交齐",partySkin.strong);
            else if(line.Gear is EquipmentDefinition gear && inventory.Blueprints.HasBlueprint(line.id) &&
                BlacksmithFunctionRules.TryGetBlueprintFunction(gear,out var station) &&
                partySkin.Button(action,"去制造"))
            {
                OpenGuestRecipe(line,station,gear);
            }
        }
    }

    private GuildLot selectedWare;

    private void DrawVisitWares(Visitor v)
    {
        GUI.Label(new Rect(335,68,310,32),"随身商品",partySkin.heading);
        DrawPlotMark(new Rect(808,67,34,34),PlotMark.Coins);
        GUI.Label(new Rect(845,68,102,32),gold.ToString("N0"),partySkin.strong);
        var lots=v.wares.Where(l=>l.goods.Count>0 && !l.OwnedPlan(inventory)).ToList();
        if(!lots.Contains(selectedWare)) selectedWare=null;
        const int columns=5;
        float height=Mathf.Max(1,Mathf.CeilToInt(lots.Count/(float)columns))*InventorySystem.SlotGrid.RowPitch+8;
        var content=new Rect(0,0,columns*InventorySystem.SlotGrid.ColumnPitch+8,height);
        visitScroll=GUI.BeginScrollView(new Rect(316,103,648,302),visitScroll,content);
        var grid=new InventorySystem.SlotGrid(content);
        for(int i=0;i<lots.Count;i++)
        {
            var lot=lots[i];
            var cell=grid.Cell(i/grid.columns,i%grid.columns);
            var art=InventorySystem.SlotGrid.Art(cell);
            bool hover=art.Contains(Event.current.mousePosition);
            partySkin.Tile(art,lot==selectedWare,hover,!lot.sold);
            if(Event.current.type==EventType.Repaint)
            {
                DrawShelfGoods(cell,art,lot,false);
                if(lot.sold) partySkin.OutlinedValue(art.center,22,"已购买",CountdownInk);
                else
                {
                    if(lot==selectedWare) PartySkin.SelectionMark(art);
                    ItemPrice(art,lot.price.ToString("N0"));
                }
            }
            if(hover) craftTip=Bundle(lot);
            if(!lot.sold && GUI.Button(art,GUIContent.none,GUIStyle.none)) selectedWare=lot;
        }
        GUI.EndScrollView();
        if(selectedWare==null)
            GUI.Label(new Rect(335,416,600,36),"选择商品后确认买入。",partySkin.hint);
        else
        {
            TradeAmount(new Rect(651,417,155,36),selectedWare.price,"合计");
            if(partySkin.Button(new Rect(812,415,134,39),"确认买入",true))
            {
                VisitFeedback(BuyVisitorLot(v,selectedWare));
                if(selectedWare.sold) selectedWare=null;
            }
        }
    }

    private void DrawVisitRewards(Rect panel,Visitor v,DeliveryBatch batch,bool recruit=false,string title="奖励")
    {
        StockLedger.Seam(panel.x,panel.y,panel.width);
        GUI.Label(new Rect(panel.x+23,panel.y+7,140,31),title,partySkin.heading);
        float step=Mathf.Min(104,(panel.width-46)/(2+(v.office!=null?2:0)+(recruit?0:v.prize.Count*2)));
        float x=panel.x+23+step*.5f;
        void Reward(Action<Rect> draw,string amount,string tip)
        {
            var area=AtCenter(new Vector2(x,panel.y+77),step,83);
            float size=Mathf.Min(step-3,52);
            draw(AtCenter(new Vector2(x,panel.y+61),size,size));
            GUI.Label(AtCenter(new Vector2(x,panel.y+103),step+2,24),amount,partySkin.center);
            if(GUI.enabled && !showVisitCap && area.Contains(Event.current.mousePosition)) craftTip=tip;
            x+=step;
        }

        Reward(r=>DrawPlotMark(r,PlotMark.Coins),$"+{batch.quote:N0}","委托固定货款 · 按要求品质计价");
        if(v.office!=null)
        {
            Reward(DrawGuildCoin,$"+{craftBlessing.VisitorReward(v.Points):N0}",v.office.Name+"贡献点");
            Reward(r=>HallGlyph(r,Seal.Standing),$"+{batch.fame}",v.office.Name+"声望");
        }
        const BlessingKind god=BlessingKind.Abundance;
        int room=craftBlessing.CapacityFor(god)-craftBlessing.ChargeFor(god);
        int charge=craftBlessing.PreviewVisitorCharge(batch.orderValue);
        Reward(r=>DrawBlessingIcon(r,god),$"+{charge}",
            craftBlessing.OrdersLeft>0?"丰饶赐福生效中，本单不充能":room<=0?"丰饶之神充能已满":"丰饶之神充能");
        if(recruit) return;
        foreach(var item in v.prize)
        {
            int count=craftBlessing.VisitorReward(item.quantity);
            if(BlueprintOffer.Find(item.item?.definitionId) is BlueprintOffer plan)
            {
                if(!inventory.Blueprints.HasBlueprint(plan.id))
                {
                    Reward(r=>GuildIcon(r,item),"×1",item.displayName);
                    count--;
                }
                if(count>0) Reward(r=>DrawResource(r,EquipmentBlueprintItemRules.ScrollId),$"×{count*3:N0}","重复图纸折算为升星卷轴");
            }
            else Reward(r=>GuildIcon(r,item),$"×{count:N0}",Describe(item,count));
        }
    }

    private void DrawVisitActions(Visitor v,bool waiting,DeliveryBatch batch,Rect limit,Rect menu)
    {
        if(waiting && partySkin.Button(new Rect(154,510,134,42),"接受委托",true))
        {
            if(AcceptVisit(v)) { selectedRequest=null;shopOverlay=ShopOverlay.None; }
            else visitMessage="该类委托已满，可在备齐后直接交付。";
        }
        if(v.hero!=null) GUI.Label(new Rect(298,510,267,42),"交齐后可选择是否招募",partySkin.center);
        if(partySkin.Button(new Rect(570,510,132,42),"手动交付",true)) OpenVisitDelivery(v);
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && batch.Ready;
        bool deliver=partySkin.Button(new Rect(711,510,144,42),"一键交付",true,true);
        GUI.enabled=enabled;
        if(deliver) VisitFeedback(DeliverVisit(v,visitCap,allowFinished));
        if(!v.lines.Any(l=>l.Gear!=null)) return;
        var protect=new Rect(918,510,46,42);
        if(VisitDeliveryOptions(limit,protect,showVisitCap)) showVisitCap=!showVisitCap;
        if(!showVisitCap) return;
        partySkin.Panel(menu);
        for(int i=0;i<9;i++)
        {
            var q=(EquipmentQuality)i;
            var option=new Rect(menu.x+11+i*63,menu.y+13,59,47);
            if(partySkin.Button(option,EquipmentQualityRules.Label(q),q==visitCap))
            {
                visitCap=q;
                showVisitCap=false;
                visitMessage="";
            }
            PartySkin.Fill(new Rect(option.x+7,option.yMax-8,option.width-14,4),PartySkin.QualityHue(q),2);
        }
    }

    private bool VisitDeliveryOptions(Rect limit,Rect protect,bool open)
    {
        bool clicked=Mini(limit,"",open,"一键交付最高品质 · "+EquipmentQualityRules.Label(visitCap));
        partySkin.DrawEmblem(PartySkin.Inset(limit,6),PartySkin.Emblem.Gem);
        PartySkin.Fill(new Rect(limit.x+5,limit.yMax-7,limit.width-10,4),PartySkin.QualityHue(visitCap),2);
        if(Mini(protect,"",!allowFinished,"保护额外加工品"+(allowFinished?"（已关闭）":"")+"\n避免自动交出额外镶嵌、附魔或装饰的装备。"))
        {
            allowFinished=!allowFinished;
            visitMessage="";
        }
        var color=GUI.color;
        if(allowFinished) GUI.color*=new Color(.58f,.58f,.58f,.66f);
        partySkin.DrawEmblem(PartySkin.Inset(protect,5),PartySkin.Emblem.Shield);
        GUI.color=color;
        return clicked;
    }
}
