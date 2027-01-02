using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private bool designPage;
    private string designRelicId;
    private DecorationRace? designRaceFilter;
    private Vector2 designRelicScroll;
    private Vector2 designScroll;
    private DecorationDesign selectedDesign;
    private EquipmentItem designPickerGear;
    private InventoryItem designDraft;

    private void DrawRelicDesign(WorkshopLayout layout)
    {
        layout.SplitEquipment(out var left,out var right);
        if(!WorkshopCards.Desk) {partySkin.Panel(left,true);partySkin.Panel(right,true);}
        for(int i=0;i<4;i++)
        {
            DecorationRace? race=i==0 ? null : (DecorationRace)(i-1);
            var hit=layout.actions;
            hit.x+=i*StockFilters.Pitch;
            hit.width=StockFilters.Side;
            string name=race.HasValue ? DecorationRegistry.RaceLabel(race.Value)+"圣遗物" : "全部圣遗物";
            if(IconToggle(hit,designRaceFilter==race,name,r=>{
                if(race.HasValue) DesignInsignia.Scroll(r,race.Value);
                else RosterGlyph(r,RosterIcon.All);
            },onRibbon:true))
            {
                designRaceFilter=race;
                designRelicScroll=Vector2.zero;
            }
        }
        var items=inventory.GetItems().FindAll(i=>i.quantity>0 && CraftRelic.Find(i.item?.definitionId) is CraftRelic relic &&
            (!designRaceFilter.HasValue || BlacksmithWorkshopSystem.DesignRace(relic)==designRaceFilter));
        items.Sort((a,b)=>a.item.rank.CompareTo(b.item.rank)!=0 ? a.item.rank.CompareTo(b.item.rank) :
            string.CompareOrdinal(a.item.definitionId,b.item.definitionId));
        var current=items.Find(i=>i.item.definitionId==designRelicId)??items.Find(i=>
        {
            var relic=CraftRelic.Find(i.item.definitionId);
            return blacksmithWorkshop.DesignStock(inventory,BlacksmithWorkshopSystem.DesignRace(relic))>=
                BlacksmithWorkshopSystem.DesignPrice(relic);
        })??(items.Count==0 ? null : items[0]);
        current=WorkshopGrid(PartySkin.Inset(left,1),items,ref designRelicScroll,i=>current==i,
            "暂无符合条件的圣遗物",side:-1,onDesk:WorkshopCards.Desk)??current;
        designRelicId=current?.item.definitionId;
        if(current==null) {EmptyDetail(right,"请选择圣遗物");return;}
        DrawDesignDetails(PartySkin.Inset(right,14),current);
    }

    private void DrawDesignDetails(Rect box,InventoryItem current)
    {
        var shop=blacksmithWorkshop;
        var relic=CraftRelic.Find(current.item.definitionId);
        var race=BlacksmithWorkshopSystem.DesignRace(relic);
        int cost=BlacksmithWorkshopSystem.DesignPrice(relic);
        int stock=shop.DesignStock(inventory,race);
        var frame=DetailFrame(box);
        bool hover=GUI.enabled && frame.Contains(Event.current.mousePosition);
        StockLedger.Slot(frame,hover:hover);
        inventory.DrawStockItem(partySkin,frame,current,caption:false,showKind:false);
        if(hover) workshopHover=current;
        DetailIdentity(box,relic.displayName,relic.Label,0);
        float y=box.y+DetailHeight+6;
        GUI.Label(new Rect(box.x+6,y,box.width-12,42),relic.lore,partySkin.hint);
        var product=new Rect(box.center.x-104,y+47,58,58);
        DesignInsignia.Scroll(product,race);

        var button=new Rect(box.x,box.yMax-49,box.width,49);
        string reason=!shop.CanDesign ? "需要学习一阶装饰" : stock<cost ? $"还缺 {cost-stock} 点{relic.RaceLabel}装饰值" : null;
        var line=new Rect(box.x,button.y-63,box.width,CostSide);
        float labelWidth=box.xMax-product.xMax;
        GUI.Label(new Rect(product.xMax,product.y,labelWidth,reason==null?58:30),relic.RaceLabel+"风格设计图",partySkin.strong);
        if(reason!=null) GUI.Label(new Rect(product.xMax,product.y+30,labelWidth,26),reason,partySkin.hint);
        string help=$"{relic.RaceLabel}装饰值 · 持有 {stock} / 需要 {cost}（含余料 {shop.DesignRemainder(race)}）\n整件取料，多余装饰值完工后留给下次同族设计。";
        DecorationCosts(line,shop.DrawingCost,$"{stock:N0} / {cost}",help,$"deco_item_{(int)race}_4");
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && reason==null;
        if(OrderButton(button,OrderArt.Design,$"消耗 1 件{relic.displayName}和 {cost} 点{relic.RaceLabel}装饰值\n绘制 1 张{relic.RaceLabel}设计图"))
            shop.TryEnqueueDesign(inventory,relic,out blacksmithNotice);
        GUI.enabled=enabled;
    }

    private void DecorationCosts(Rect row,float capacity,string amount,string help,string material=null)
    {
        float split=Mathf.Round(row.width*.42f);
        CapacityCost(new Rect(row.x+6,row.y,split-10,CostSide),capacity);
        MaterialCost(new Rect(row.x+split,row.y,row.width-split,CostSide),amount,help,material);
    }

    private void CloseDesignPicker()
    {
        designPickerGear=null;
        designDraft=null;
        workshopHover=null;
    }

    private void DrawDesignPicker(Rect screen)
    {
        var area=AtCenter(screen.center,1010,616);
        DrawTray(area,TrayArt.Relics,88,136);
        var box=PartySkin.Inset(area,32);
        if(CloseWorkshopDialog(new Rect(area.xMax-75,area.y+25,44,44))) {CloseDesignPicker();return;}
        GUI.Label(new Rect(box.x+8,box.y-3,box.width-100,36),"选择设计图    ·    "+WorkshopName(designPickerGear),partySkin.heading);
        var sheets=inventory.GetItems().FindAll(i=>i.item?.design is DecorationDesign sheet && sheet.uses>0);
        sheets.Sort((a,b)=>b.item.design.grade.CompareTo(a.item.design.grade));
        var view=Rect.MinMaxRect(box.x,area.y+100,box.xMax,area.yMax-146);
        if(!sheets.Contains(designDraft)) designDraft=null;
        var clicked=WorkshopGrid(view,sheets,ref designScroll,i=>designDraft==i,
            "背包里没有设计图。可在「设计」页使用圣遗物绘制。",onDesk:WorkshopCards.Desk);
        if(clicked!=null) designDraft=clicked;
        var sheet=designDraft?.item?.design;
        var shop=blacksmithWorkshop;
        bool usable=sheet!=null && new DecorationOdds(sheet.race,shop.Ingenuity,sheet,shop.MagicFor(designPickerGear)).applicable;
        float y=box.yMax-84;
        if(sheet!=null)
        {
            GUI.Label(new Rect(box.x+5,y,690,32),$"《{sheet.title}》  {DecorationRegistry.RaceLabel(sheet.race)} · {sheet.Kind}    剩余 {sheet.uses}/{sheet.initialUses} 次",partySkin.section);
            for(int i=0;i<sheet.targets.Length;i++)
            {
                var style=DecorationRegistry.Find(sheet.targets[i]);
                float x=box.x+10+i*169;
                partySkin.DrawSetCrest(new Rect(x,y+37,37,33),style);
                GUI.Label(new Rect(x+41,y+35,125,37),style.displayName,style.rank>DecorationOdds.MaxStyleRank(shop.Ingenuity)?partySkin.dim:partySkin.body);
                if(GUI.enabled && new Rect(x,y+35,165,37).Contains(Event.current.mousePosition))
                    StyleTip(style);
            }
        }
        else GUI.Label(new Rect(box.x+12,y,670,72),"选择一张设计图，查看适用种族和目标风格。",partySkin.body);
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && usable;
        if(OrderButton(new Rect(box.xMax-215,y+7,215,60),OrderArt.Confirm,null,0,
            sheet!=null && !usable?"暂无可用风格":"确认选择"))
        {
            selectedDesign=sheet;
            CloseDesignPicker();
            blacksmithNotice=null;
        }
        GUI.enabled=enabled;
    }

    private void StyleTip(DecorationStyle style)
    {
        var lines=new List<string>{style.displayName+" · "+style.motif};
        style.AppendBonuses(lines);
        craftTip=string.Join("\n",lines);
    }

    private void DrawDecorationSlot(Rect area,EquipmentItem gear)
    {
        var item=inventory.FindDesign(selectedDesign);
        if(item==null || selectedDesign.uses<=0) selectedDesign=null;
        var slot=AtCenter(new Vector2(area.x+57,area.center.y),84,84);
        bool hover=GUI.enabled && slot.Contains(Event.current.mousePosition);
        StockLedger.Slot(slot,hover:hover,empty:selectedDesign==null);
        float x=slot.xMax+13;
        if(selectedDesign==null)
        {
            DrawInlay(AtCenter(slot.center,hover?58:54,hover?58:54),6);
            GUI.Label(new Rect(x,slot.y+8,area.xMax-x,32),"设计图",partySkin.heading);
            GUI.Label(new Rect(x,slot.y+39,area.xMax-x,32),"可选 · 不放时任选种族",partySkin.hint);
        }
        else
        {
            inventory.DrawStockItem(partySkin,slot,item,caption:false,showKind:false);
            GUI.Label(new Rect(x,slot.y,area.xMax-x,27),selectedDesign.title,partySkin.section);
            GUI.Label(new Rect(x,slot.y+25,area.xMax-x,23),
                $"{DecorationRegistry.RaceLabel(selectedDesign.race)} · 剩余 {selectedDesign.uses} 次",partySkin.hint);
            for(int i=0;i<selectedDesign.targets.Length;i++)
            {
                var style=DecorationRegistry.Find(selectedDesign.targets[i]);
                var crest=new Rect(x+i*38,slot.y+50,36,32);
                partySkin.DrawSetCrest(crest,style);
                if(GUI.enabled && crest.Contains(Event.current.mousePosition)) StyleTip(style);
            }
            var close=new Rect(slot.xMax-19,slot.y-9,30,30);
            if(GUI.enabled && close.Contains(Event.current.mousePosition)) {hover=false;craftTip="移除设计图";}
            if(CloseWorkshopDialog(close)) {selectedDesign=null;blacksmithNotice=null;return;}
        }
        if(hover) craftTip=selectedDesign==null?"选择设计图":"点击更换设计图";
        if(GUI.Button(slot,GUIContent.none,GUIStyle.none))
        {
            designPickerGear=gear;
            designDraft=item;
            designScroll=Vector2.zero;
        }
    }

    private void DrawDecorationOrder(Rect box,EquipmentItem gear,bool ready,string reason,float cost)
    {
        var shop=blacksmithWorkshop;
        var buttons=new Rect(box.x,box.yMax-49,box.width,49);
        var costs=new Rect(box.x,buttons.y-83,box.width,CostSide);
        var slot=Rect.MinMaxRect(box.x,box.y+DetailHeight+5,box.xMax,costs.y-27);
        DrawDecorationSlot(slot,gear);
        int required=shop.StyleCost(gear,selectedDesign);
        DecorationCosts(costs,cost,required.ToString(),"每次消耗 1 装饰点及对应种族的装饰值。\n成功替换风格，失败保留原风格。使用设计图时扣 1 次。");
        bool enabled=GUI.enabled;
        for(int i=0;i<3;i++)
        {
            var race=(DecorationRace)i;
            var part=BatchCell(buttons,i);
            int have=DecorationItemRegistry.GetDecorationValue(inventory,race);
            bool match=selectedDesign==null || selectedDesign.race==race;
            string name=DecorationRegistry.RaceLabel(race);
            string hint=!match ? "所选设计图仅适用于"+DecorationRegistry.RaceLabel(selectedDesign.race) :
                !ready ? reason : $"{name}装饰 · 装饰值 {have:N0} / {required}"+(have<required?"（不足）":"");
            var label=new Rect(part.x,part.y-29,part.width,25);
            GUI.Label(label,name,match?partySkin.center:partySkin.dim);
            if(enabled && new Rect(part.x,label.y,part.width,buttons.yMax-label.y).Contains(Event.current.mousePosition))
                craftTip=hint;
            GUI.enabled=enabled && ready && match && have>=required;
            if(OrderButton(part,OrderArt.Decorate,null,0,race:race) && match &&
               shop.TryEnqueueDecoration(gear,inventory,race,out blacksmithNotice,selectedDesign))
            {
                selectedBlacksmithEquipmentItemId=null;
                if(selectedDesign?.uses==0) selectedDesign=null;
                break;
            }
            GUI.enabled=enabled;
        }
        GUI.enabled=enabled;
        if(!ready) GUI.Label(new Rect(box.x,costs.y-23,box.width,22),reason,partySkin.center);
    }
}
