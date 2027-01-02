using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using SlotGrid = InventorySystem.SlotGrid;

public sealed partial class GamePlaceholder
{
    private InventoryItem workshopHover;

    // 库存只在点击时返回选项，实际扣料、装备卸下和产能仍由工坊入队逻辑处理。
    private InventoryItem WorkshopGrid(Rect view, List<InventoryItem> stock, ref Vector2 scroll,
        Func<InventoryItem,bool> selected, string empty,
        Action<InventoryItem,Rect,bool> extra=null,int side=0,bool onDesk=false,bool multi=false)
    {
        if(!onDesk) partySkin.StockPainting(view,.26f,side:side);
        if (stock.Count==0)
        {
            scroll=Vector2.zero;
            if(onDesk) GUI.Label(PartySkin.Inset(view,20),empty,WorkshopCards.Notice);
            else partySkin.Empty(view,empty);
            return null;
        }
        float rest=(view.height-8)%SlotGrid.RowPitch;
        if(rest>0 && rest<36 && view.height>=SlotGrid.RowPitch+8)
        {
            view.y+=rest*.5f;
            view.height-=rest;
        }
        var layout=EnchantGrid(view,stock.Count,out Rect content);
        scroll.y=Mathf.Clamp(scroll.y,0,Math.Max(0,content.height-view.height));
        bool inside=GUI.enabled && view.Contains(Event.current.mousePosition);
        InventoryItem clicked=null;
        scroll=GUI.BeginScrollView(view,scroll,content);
        for(int i=0;i<layout.Count;i++)
        {
            var whole=layout.Cell(i/layout.columns,i%layout.columns);
            // 格子间距的一半落在下一排开头，避免视口恰好整行时露出两像素边框。
            if(whole.yMax<scroll.y || whole.y>=scroll.y+view.height-2) continue;
            var art=SlotGrid.Art(whole);
            if(i>=stock.Count)
            {
                StockLedger.Slot(art,empty:true);
                continue;
            }
            var item=stock[i];
            bool chosen=selected(item);
            bool hover=inside && whole.Contains(Event.current.mousePosition);
            inventory.DrawStockSlot(partySkin,whole,item,hover,chosen,dark:onDesk,showKind:false);
            if(hover) workshopHover=item;
            extra?.Invoke(item,art,hover);
            if(chosen && multi) PartySkin.SelectionMark(art);
            if(LessonPolish(item.equipment)) Mark(Hint.Blank,art);
            if(GUI.Button(whole,GUIContent.none,GUIStyle.none)) clicked=item;
        }
        GUI.EndScrollView();
        return clicked;
    }

    private const float WorkshopItemSide=104;

    private static SlotGrid EnchantGrid(Rect view,int count,out Rect content)
    {
        // 只有溢出时才扣除滚动条的宽度。首尾两列始终贴齐可用区域的内边距。
        var width=Mathf.Floor(view.width);
        int columns=Mathf.Max(1,Mathf.FloorToInt((width-8)/SlotGrid.ColumnPitch));
        int rows=Math.Max(1,(count+columns-1)/columns);
        if(rows*SlotGrid.RowPitch+8>view.height)
        {
            width-=18;
            columns=Mathf.Max(1,Mathf.FloorToInt((width-8)/SlotGrid.ColumnPitch));
            rows=Math.Max(1,(count+columns-1)/columns);
        }
        content=new Rect(0,0,width,rows*SlotGrid.RowPitch+8);
        return new SlotGrid(content,columns,rows,SlotGrid.ItemSide);
    }

    private void DrawMagicStats(Rect line,int mana,int maxMana,int slots,int maxSlots)
    {
        float width=Mathf.Min(115,line.width*.5f);
        float size=Mathf.Min(29,line.height);
        void Stat(bool socket,int value,int total)
        {
            var box=new Rect(line.x+(socket?width:0),line.y,width,line.height);
            var icon=new Rect(box.x,box.center.y-size/2,size,size);
            ItemIconAtlas.MagicStat(icon,socket);
            string label=$"{value} / {total}";
            GUI.Label(new Rect(icon.xMax+3,box.y,width-size-3,box.height),label,partySkin.section);
            if(GUI.enabled && box.Contains(Event.current.mousePosition))
                craftTip=$"{(socket?"空闲刻印槽":"可用魔力")}    {value} / {total}";
        }
        Stat(false,mana,maxMana);
        Stat(true,slots,maxSlots);
    }

    private static int RecentIndex(List<string> recent,string id)
    {
        int i=recent.IndexOf(id);
        return i<0 ? int.MaxValue : i;
    }

    private bool CanEnchantAtWorkshop(InventoryItem item)=>
        ManaShard.CanEnchant(item.equipment,blacksmithWorkshop.MagicFor(item.equipment),out _) &&
        blacksmithWorkshop.CanProcessEquipment(BlacksmithFunction.Enchanting,item.equipment,inventory,out _);

    private List<InventoryItem> EnchantTargets(List<InventoryItem> items)
    {
        // 新成品即使正好耗尽魔力也保留在最前，便于查看结果。下一次操作优先选仍有空间的装备。
        items.RemoveAll(item=>!recentEnchantments.Contains(item.equipment.instanceId) && !CanEnchantAtWorkshop(item));
        return items.OrderBy(item=>RecentIndex(recentEnchantments,item.equipment.instanceId))
            .ThenByDescending(item=>ShardShowcase ? item.equipment.magicCapacity : 0).ToList();
    }

    private EquipmentItem DrawBlacksmithEnchantEquipmentList(Rect rect)
    {
        if(!WorkshopCards.Desk) partySkin.Panel(rect,true);
        var all=GetBlacksmithEquipmentItems();
        int total=all.Count;
        var items=EnchantTargets(all);
        bool Available(InventoryItem i)=>!recentEnchantments.Contains(i.equipment.instanceId) || CanEnchantAtWorkshop(i);
        var current=items.Find(x=>x.id==selectedBlacksmithEquipmentItemId)??items.Find(Available)??items.FirstOrDefault();
        var clicked=WorkshopGrid(PartySkin.Inset(rect,1),items,
            ref blacksmithEnchantEquipmentScroll,item=>item==current,
            total==0?"没有符合筛选的装备。":"请选择有空槽的装备，刻印提升魔力并学习对应阶位的附魔技能。",side:-1,onDesk:WorkshopCards.Desk);
        if(clicked!=null) { current=clicked; blacksmithNotice=null; }
        selectedBlacksmithEquipmentItemId=current?.id;
        return current?.equipment;
    }

    private void DrawSocketOrder(Rect box,EquipmentItem gear,bool ready,string reason,Rect action)
    {
        bool occupied=gear.SocketedGem!=null;
        bool available=!occupied && gear.SocketLevel>0;
        if(socketGem!=null && !inventory.GetItems().Contains(socketGem)) socketGem=null;
        var chosen=occupied ? gear.SocketedGem.ToInventoryItem() : socketGem;
        if(occupied){ready=false;reason="已镶嵌宝石，请先到锻造工艺回收。";}
        else if(!available){ready=false;reason="请先升级装备的宝石凹槽。";}
        else if(ready) ready=GemCraftingSystem.CanSocketGem(gear,socketGem,out reason);

        // 从操作区往上为提示、属性和名称依次留位。错误和镶嵌加成共用同一行。
        bool warning=!ready && (!available || socketGem!=null);
        string message=warning ? reason : chosen!=null && blacksmithWorkshop.ProcessingFor(gear,EquipmentProcessingOption.None,true).setting
            ? "宝石三维 +15%" : null;
        float bottom=action.y-40;
        if(!string.IsNullOrEmpty(message))
        {
            var style=warning ? partySkin.caption : partySkin.strong;
            var content=new GUIContent(message);
            if(style.CalcSize(content).x>box.width) style=partySkin.hint;
            GUI.Label(new Rect(box.x,bottom+2,box.width,34),content,style);
        }
        float space=SlotGrid.CaptionHeight+38;
        float size=Mathf.Clamp(bottom-box.y-space-6,0,SlotGrid.ItemSide);
        var slot=AtCenter(new Vector2(box.center.x,(box.y+bottom-space)*.5f),size,size);
        bool hover=GUI.enabled && slot.Contains(Event.current.mousePosition);
        if(chosen!=null)
        {
            StockLedger.Slot(slot,hover:available && hover);
            inventory.DrawStockItem(partySkin,slot,chosen,showAmount:false,caption:false,showKind:false);
            if(hover) workshopHover=chosen;
            var name=new Rect(box.x,slot.yMax+2,box.width,SlotGrid.CaptionHeight);
            partySkin.ItemCaption(name,chosen.displayName);
            DrawGemStats(new Rect(box.x,name.yMax+3,box.width,32),chosen.item);
        }
        else
        {
            float side=available && hover ? 58 : 54;
            var tint=GUI.color;
            if(!available) GUI.color*=new Color(1,1,1,.38f);
            DrawInlay(AtCenter(slot.center,side,side),6);
            GUI.color=tint;
            if(available && hover) craftTip="选择宝石";
        }
        if(available && GUI.Button(slot,GUIContent.none,GUIStyle.none))
        {
            gemDialogGear=gear;
            gemDraft=socketGem;
            gemChoiceScroll=Vector2.zero;
            blacksmithNotice=null;
        }
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && ready;
        if(OrderButton(action,OrderArt.SetGem,"镶嵌宝石") &&
            blacksmithWorkshop.TryEnqueueGemSocket(gear,socketGem,inventory,out blacksmithNotice))
        {
            socketGem=null;
            selectedBlacksmithEquipmentItemId=null;
        }
        GUI.enabled=enabled;
    }

    private static Rect WorkshopCost(Rect panel)=>new(panel.xMax-180,panel.center.y-15,85,30);
    private static Rect WorkshopAction(Rect panel)=>new(panel.xMax-94,panel.center.y-28,82,56);
    private static Rect WorkshopTarget(Rect panel)=>new(panel.x+13,panel.center.y-36,72,72);

    private InventoryItem socketGem;
    private EquipmentItem socketTarget;

    private void DrawProcessingOperation(WorkshopLayout layout,BlacksmithFunction function)
    {
        layout.SplitEquipment(out var list,out var detail);
        bool setting=function==BlacksmithFunction.Socketing;
        var option=selectedBlacksmithProcessingOption;
        bool polish=!setting && option==EquipmentProcessingOption.Polish;
        if(polish && rawCutOpen) { DrawStoneCutting(list,detail);return; }
        var items=GetBlacksmithEquipmentItems();
        if(!setting) items.RemoveAll(item=>!CanUseSelectedProcessingOption(item.equipment));
        var selected=items.Find(i=>i.id==selectedBlacksmithEquipmentItemId);
        if(polish && (Step==Lesson.Polish || ShopChapter==6 && selected==null))
            selected=items.Find(i=>GuaranteedPolish(i.equipment))??selected;
        if(setting) selected??=items.Find(i=>i.equipment.SocketLevel>0 && i.equipment.SocketedGem==null);
        selected??=items.FirstOrDefault();
        if(!WorkshopCards.Desk) partySkin.Panel(list,true);
        if(!WorkshopCards.Desk) partySkin.Panel(detail,true);
        var clicked=WorkshopGrid(PartySkin.Inset(list,1),items,ref blacksmithOperationScroll,i=>i==selected,
            setting?"背包中没有装备。":$"背包中没有可{OptionLabel(option)}的装备。",side:-1,onDesk:WorkshopCards.Desk);
        if(clicked!=null){selected=clicked;blacksmithNotice=null;}
        selectedBlacksmithEquipmentItemId=selected?.id;
        var equipment=selected?.equipment;
        if(socketTarget!=equipment) {socketGem=null;socketTarget=equipment;}
        if(equipment==null){EmptyDetail(detail,"请选择装备");return;}

        var box=PartySkin.Inset(detail,14);
        float cost=setting ? blacksmithWorkshop.ProcessingDuration(function,equipment) :
            blacksmithWorkshop.GetProcessingDurationSeconds(equipment,inventory,option);
        var line=DrawWorkshopGear(box,equipment,false,cost);
        gemSocketReference=equipment.instanceId;
        GUI.Label(line,$"凹槽 {equipment.SocketLevel}级",partySkin.center);
        box.yMin+=CostHeaderHeight;
        var action=new Rect(box.x,box.yMax-49,box.width,49);
        var hint=new Rect(box.x,action.y-36,box.width,35);
        bool canUse=blacksmithWorkshop.CanProcessEquipment(function,equipment,inventory,out var reason);
        if(setting)
        {
            DrawSocketOrder(box,equipment,canUse,reason,action);
            return;
        }
        if(canUse && polish) canUse=EquipmentRefinementRules.HasRequiredSupplies(equipment,inventory,out reason);
        var plan=blacksmithWorkshop.ProcessingFor(equipment,option);
        int chance=plan.Chance(blacksmithWorkshop.NextWorker(function),equipment,polish,polish && GuaranteedPolish(equipment));
        string goal=polish ? equipment.QualityLabel+"  →  "+EquipmentQualityRules.Label((EquipmentQuality)((int)equipment.quality+1)) :
            $"宝石凹槽  {equipment.SocketLevel} → {equipment.SocketLevel+1} 级";
        GUI.Label(new Rect(box.x,box.y+3,box.width,29),goal,partySkin.heading);
        GUI.Label(new Rect(box.x,box.y+32,box.width,25),$"成功率  {chance}%",partySkin.section);
        if(polish)
        {
            float y=box.y+61;
            foreach(var part in EquipmentRefinementRules.GetRequirements(equipment))
            {
                int have=inventory.GetConsumableQuantity(part.ItemId);
                string text=$"{have} / {part.amount}";
                var supply=new Rect(box.x,y,box.width*.52f,CostSide);
                MaterialCost(supply,text,part.DisplayName+"    "+text,part.ItemId);
                GUI.Label(new Rect(supply.xMax,y,box.xMax-supply.xMax,CostSide),part.DisplayName,partySkin.body);
                y+=CostSide+2;
            }
        }
        if(GUI.enabled && new Rect(box.x,box.y,box.width,58).Contains(Event.current.mousePosition))
                craftTip=$"{equipment.displayName} · {plan.main}\n成功率 {chance}%    成功后额外升一级 {plan.extra}%"+
                $"\n加工点剩余 {equipment.processingPoints}    成功保点 {plan.keepSuccess}%    失败保点 {plan.keepFailure}%"+
                (polish?$"\n整单辅料免耗 {plan.free}%":"")+
                (plan.restore>0?$"\n首次耗尽恢复 {plan.restore} 加工点":"")+
                (plan.steel && (equipment.processMarks&ProcessMark.Steel)==0?"\n精锻成功后基础属性 +5%":"")+
                (plan.needle && equipment.SocketLevel<3?"\n星纹刻针 · 跨至 3 级时触发":"")+
                (plan.royal?"\n王者印玺 · 升至 5 级后基础属性、宝石三维 +10%":"");
        if(!canUse) GUI.Label(hint,reason,partySkin.hint);
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && canUse;
        if(polish && Step==Lesson.Polish && GuaranteedPolish(equipment))
            Guide(action,$"精锻领主赠送的{equipment.displayName}（已完成 {LessonState.count}/3，成功率 100%）。");
        if(polish && LessonPolish(equipment)) Mark(Hint.PolishAction,action);
        if(OrderButton(action,polish?OrderArt.Polish:OrderArt.Drill,"进行"+OptionLabel(option)) &&
            blacksmithWorkshop.TryEnqueue(function,equipment,inventory,option,out blacksmithNotice))
            selectedBlacksmithEquipmentItemId=null;
        GUI.enabled=enabled;
    }
}
