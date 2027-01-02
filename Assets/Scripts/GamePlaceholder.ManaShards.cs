using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private bool randomRuneOrder;
    private BlacksmithJob requestedRune,previewOrder;
    private int selectedRune, clickedRune=-1;
    private EquipmentItem[] runePreviews;
    private EquipmentItem runeTarget;
    private string runeFeedback;

    // 日结摘要优先。暂缓只关闭弹窗，订单和候选保留在待选列表中。
    private BlacksmithJob RunePrompt
    {
        get
        {
            if(blacksmithWorkshop==null || gameSettingsOpen || battleViewOpen || reportOpen || pendingPactDay!=0) return null;
            return requestedRune?.AwaitingRune==true ? requestedRune : null;
        }
    }

    private void DeferRune(BlacksmithJob job)
    {
        requestedRune=null;
        clickedRune=-1;
        craftTip=null;
    }

    private void ResumeRune(BlacksmithJob job)
    {
        craftTip=null;
        requestedRune=job;
    }

    private EquipmentItem shardPickerGear;
    private string shardTargetId,shardPickerHint;
    private readonly List<InventoryItem> selectedShards=new(),draftShards=new();
    private bool shardFilterInitialized;

    private void ResetShardSelection()
    {
        randomRuneOrder=false;
        selectedShards.Clear();
        shardTargetId=null;
        CloseShardPicker(false);
    }

    private void OpenShardPicker(EquipmentItem gear)
    {
        if(!shardFilterInitialized && !ShardShowcase) sampleTier=sampleCapacity=sampleAffinityLevel=0;
        shardFilterInitialized=true;
        shardPickerGear=gear;
        draftShards.Clear();
        draftShards.AddRange(selectedShards);
        shardPickerHint=null;
        blacksmithRuneScroll=Vector2.zero;
        craftTip=null;
    }

    private void CloseShardPicker(bool commit)
    {
        if(commit)
        {
            selectedShards.Clear();
            selectedShards.AddRange(draftShards);
        }
        draftShards.Clear();
        shardPickerGear=null;
        craftTip=shardPickerHint=null;
        workshopHover=null;
    }

    private void DrawShardPicker(Rect screen)
    {
        var gear=shardPickerGear;
        var plan=blacksmithWorkshop.MagicFor(gear);
        int limit=ManaShard.BatchLimit(gear,plan);
        var area=AtCenter(screen.center,1150,Mathf.Min(760,screen.height-36));
        DrawTray(area,TrayArt.Shards,112,146);
        var box=PartySkin.Inset(area,32);
        if(CloseWorkshopDialog(new Rect(area.xMax-72,area.y+23,44,44))) { CloseShardPicker(false);return; }
        GUI.Label(new Rect(box.x+4,box.y-4,box.width-325,34),"选择魔力残片    ·    "+WorkshopName(gear),partySkin.heading);
        DrawMagicStats(new Rect(box.xMax-296,box.y-4,236,32),ManaShard.FreeMagic(gear,plan),
            gear.magicCapacity,gear.runeSlotCount-gear.runeSlotUsed,gear.runeSlotCount);
        DrawSampleShardFilters(new Rect(box.x-10,box.y+34,box.width+12,36));
        var view=Rect.MinMaxRect(box.x,area.y+126,box.xMax,area.yMax-158);
        var items=inventory.GetItems().Where(i=>i?.item?.type==ItemType.ManaShard && i.quantity>0 &&
            SampleShardMatches(i.item)).OrderByDescending(i=>i.item.rank)
            .ThenByDescending(i=>ManaShard.Find(i.item.definitionId).capacity)
            .ThenByDescending(i=>ManaShard.Find(i.item.definitionId).affinityLevel)
            .ThenBy(i=>ManaShard.Find(i.item.definitionId).affinity).ToList();
        var clicked=WorkshopGrid(PartySkin.Inset(view,1),items,ref blacksmithRuneScroll,draftShards.Contains,
            "没有符合筛选条件的魔力残片。",onDesk:WorkshopCards.Desk,multi:true);
        if(clicked!=null)
        {
            if(draftShards.Count>=limit) shardPickerHint="已达到空槽或魔力限制，请先移除一枚。";
            else if(draftShards.Count(i=>i==clicked)>=clicked.quantity) shardPickerHint="这一叠残片已全部选中。";
            else {draftShards.Add(clicked);shardPickerHint=null;}
        }
        float y=view.yMax+29;
        GUI.Label(new Rect(box.x,y,129,56),$"已选   {draftShards.Count} / {limit}",partySkin.section);
        for(int i=0;i<limit;i++)
        {
            var slot=new Rect(box.x+126+i*66,y,57,57);
            if(i>=draftShards.Count)
            {
                StockLedger.Slot(slot,empty:true);
                continue;
            }
            if(DrawPickedShard(slot,draftShards[i])) {draftShards.RemoveAt(i);shardPickerHint=null;break;}
        }
        GUI.Label(new Rect(box.x,box.yMax-34,box.width-364,30),
            shardPickerHint??"每次点击添加一枚，可重复选择。点击下方已选残片可移除。",partySkin.body);
        if(OrderButton(new Rect(box.xMax-217,y+16,217,58),OrderArt.Confirm,"确认选择的残片",0,"确认选择"))
            CloseShardPicker(true);
    }

    private bool DrawPickedShard(Rect slot,InventoryItem entry)
    {
        bool hover=GUI.enabled && slot.Contains(Event.current.mousePosition);
        StockLedger.Slot(slot,hover:hover);
        inventory.DrawStockItem(partySkin,slot,entry,showAmount:false,caption:false,showKind:false);
        if(hover) workshopHover=entry;
        return GUI.Button(slot,GUIContent.none,GUIStyle.none);
    }

    // 入队会临时从背包取出装备，撤回也会触发背包排序。刻印页只更新内容，保持本次看到的顺序。
    private readonly Dictionary<string,int> engravingPositions=new();

    private List<InventoryItem> EngravingTargets()
    {
        var items=GetBlacksmithEquipmentItems();
        items.RemoveAll(i=>i.equipment.processingPoints<=0 || i.equipment.magicCapacity>=EquipmentProcessingRules.MaxMagicValue);
        foreach(var job in blacksmithWorkshop.GetQueue(BlacksmithFunction.Enchanting))
            if(job.pendingEngrave && (workshopCategory==null || job.equipment.category==workshopCategory))
                items.Add(job.equipment.ToInventoryItem());
        foreach(var item in items)
            if(!engravingPositions.ContainsKey(item.id))
                engravingPositions.Add(item.id,engravingPositions.Count);
        items.Sort((a,b)=>engravingPositions[a.id].CompareTo(engravingPositions[b.id]));
        return items;
    }

    // 三种工艺共用相同的装备网格和右栏，切换时不改变筛选、装备和队列的坐标。
    private void DrawMagicOperation(WorkshopLayout layout,BlacksmithFunction function)
    {
        bool enchant=IsEnchantMode(function),engrave=IsEngraveMode(function);
        layout.SplitEquipment(out var left,out var right);
        var shop=blacksmithWorkshop;
        EquipmentItem gear;
        if(enchant) gear=DrawBlacksmithEnchantEquipmentList(left);
        else
        {
            var items=engrave ? EngravingTargets() : GetBlacksmithEquipmentItems();
            var selected=items.Find(i=>i.id==selectedBlacksmithEquipmentItemId)??items.FirstOrDefault();
            if(!WorkshopCards.Desk) partySkin.Panel(left,true);
            var clicked=WorkshopGrid(PartySkin.Inset(left,1),items,ref blacksmithOperationScroll,i=>i==selected,
                engrave?"没有可刻印的装备。需要加工点和未满的魔力上限。":"没有符合筛选条件的装备。",side:-1,onDesk:WorkshopCards.Desk);
            if(clicked!=null){selected=clicked;blacksmithNotice=null;}
            selectedBlacksmithEquipmentItemId=selected?.id;
            gear=selected?.equipment;
        }

        bool decorate=function==BlacksmithFunction.Decoration;
        if(!WorkshopCards.Desk) partySkin.Panel(right,true);
        var box=PartySkin.Inset(right,14);
        string reason="请选择装备。";
        bool ready=gear!=null && shop.CanProcessEquipment(function,gear,inventory,out reason);
        float cost=gear==null ? 0 : shop.ProcessingDuration(function,gear,selectedBlacksmithProcessingOption);
        int orders=enchant && gear?.instanceId==shardTargetId ? Mathf.Max(1,selectedShards.Count) : 1;
        if(gear!=null) DrawMagicTarget(box,gear,decorate,cost*orders);
        else EmptyDetail(new Rect(box.x,box.y,box.width,122),reason);
        if(decorate)
        {
            if(gear!=null) DrawDecorationOrder(box,gear,ready,reason,cost);
            return;
        }
        box.yMin+=CostHeaderHeight+45;
        if(enchant) DrawShardOperation(box,gear,ready,reason);
        else DrawEngravingOrder(box,gear,ready,reason);
    }

    private Rect DrawWorkshopGear(Rect box,EquipmentItem gear,bool decorate,float cost)
    {
        DetailPortrait(box,EquipmentRegistry.Find(gear.definitionId),null,gear);
        const float orb=36, capacity=107;
        string kind=$"{gear.rank}阶 {gear.QualityLabel}"+(decorate?" ":"\n")+gear.category;
        var row=DetailIdentity(box,WorkshopName(gear),kind,decorate ? 143 : orb+capacity+76,decorate ? 30 : CostSide);
        int points=decorate ? gear.decorationPoints : gear.processingPoints;
        var pointCell=AtCenter(new Vector2(row.x+orb*.5f,row.center.y),30,30);
        partySkin.DrawPointOrb(pointCell,points,decorate);
        if(GUI.enabled && pointCell.Contains(Event.current.mousePosition))
            craftTip=(decorate?"装饰点  ":"加工点  ")+points;
        row.xMin+=orb;
        if(!decorate)
        {
            CapacityCost(new Rect(row.x,row.y,capacity,CostSide),cost);
            row.xMin+=capacity;
        }
        return AtCenter(row.center,row.width,26);
    }

    private void DrawMagicTarget(Rect box,EquipmentItem gear,bool decorate,float cost)
    {
        var line=DrawWorkshopGear(box,gear,decorate,cost);
        if(decorate)
        {
            GUI.Label(line,gear.DecorationStyleLabel,partySkin.center);
            return;
        }
        ItemIconAtlas.MagicStat(new Rect(line.x,line.y,26,26),false);
        int free=Math.Max(0,ManaShard.FreeMagic(gear,blacksmithWorkshop.MagicFor(gear)));
        GUI.Label(new Rect(line.x+26,line.y,line.width-26,26),$"{free}/{gear.magicCapacity}",partySkin.center);
        if(GUI.enabled && line.Contains(Event.current.mousePosition)) craftTip=$"可用魔力  {free} / {gear.magicCapacity}";
        var row=new Rect(box.x,box.y+CostHeaderHeight+2,box.width,40);
        var rune=partySkin.DrawRuneSlots(row,gear,GetItemIcon,compact:true);
        if(rune!=null)
        {
            var lines=new List<string>{rune.displayName};
            rune.runeAttributes.AppendTooltipLines(lines);
            craftTip=string.Join("\n",lines);
        }
        else if(GUI.enabled && row.Contains(Event.current.mousePosition))
            craftTip=$"符文槽位   {gear.runeSlotUsed} / {gear.runeSlotCount}";
    }

    private void DrawEngravingOrder(Rect box,EquipmentItem gear,bool ready,string reason)
    {
        var shop=blacksmithWorkshop;
        const BlacksmithFunction station=BlacksmithFunction.Enchanting;
        BlacksmithJob draft=null;
        int total=0;
        float needed=0;
        foreach(var job in shop.GetQueue(station))
        {
            if(!job.pendingEngrave) continue;
            if(job.equipment==gear) draft=job;
            total+=job.engravingsLeft;
            needed+=job.durationSeconds*job.engravingsLeft;
        }
        int pending=draft?.engravingsLeft??0;
        float x=box.x,w=box.width,bottom=box.yMax;
        var caption=new Rect(x,box.y+3,w,30);
        GUI.Label(caption,"刻印次数",partySkin.heading);
        if(gear!=null && GUI.enabled && caption.Contains(Event.current.mousePosition))
            craftTip=shop.MagicFor(gear).Tooltip();
        var counts=new Rect(box.xMax-177,box.y+37,177,44);
        CapacityCost(new Rect(x,counts.y,counts.x-x-10,counts.height),needed);
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && pending>0;
        if(OrderButton(BatchCell(counts,0),OrderArt.Engrave,"取消一次刻印",-1))
            shop.TryCancelJob(station,draft.id,inventory,out blacksmithNotice);
        GUI.enabled=enabled;
        GUI.Label(BatchCell(counts,1),pending.ToString(),partySkin.strong);
        GUI.enabled=enabled && ready && pending<gear.processingPoints;
        if(OrderButton(BatchCell(counts,2),OrderArt.Engrave,"添加一次刻印") &&
           shop.StageEngraving(gear,inventory,out blacksmithNotice) && draft==null)
        {
            // 同一叠的第一件入队时会拆出独立实例，后续加减仍然指向这件。
            string queued=shop.GetQueue(station).Last().equipment.ToInventoryItem().id;
            if(queued!=selectedBlacksmithEquipmentItemId && engravingPositions.TryGetValue(selectedBlacksmithEquipmentItemId,out int oldIndex))
            {
                engravingPositions[queued]=oldIndex;
                engravingPositions[selectedBlacksmithEquipmentItemId]=engravingPositions.Count-1;
            }
            selectedBlacksmithEquipmentItemId=queued;
        }
        GUI.enabled=enabled;
        if(!ready && gear!=null)
            GUI.Label(new Rect(x,counts.yMax+4,w,bottom-counts.yMax-54),reason,partySkin.hint);
        GUI.enabled=enabled && total>0;
        if(OrderButton(new Rect(x,bottom-49,w,49),OrderArt.Confirm,"确认刻印并加入队列",0,"确认刻印"))
        {
            shop.ConfirmEngravings(inventory,timed:true);
            engravingPositions.Clear();
            selectedBlacksmithEquipmentItemId=null;
            blacksmithNotice=$"已确认 {total} 次刻印。";
        }
        GUI.enabled=enabled;
    }

    private void DrawShardOperation(Rect box,EquipmentItem gear,bool ready,string reason)
    {
        if(shardTargetId!=gear?.instanceId)
        {
            selectedShards.Clear();
            shardTargetId=gear?.instanceId;
        }
        var shop=blacksmithWorkshop;
        var plan=shop.MagicFor(gear);
        int limit=ManaShard.BatchLimit(gear,plan);
        if(ready) ready=ManaShard.CanEnchant(gear,plan,out reason);
        float x=box.x,w=box.width,bottom=box.yMax;
        GUI.Label(new Rect(x,box.y,w,30),$"魔力残片   {selectedShards.Count} / {limit}",partySkin.heading);
        var action=new Rect(x,bottom-49,w,49);
        // 最多七枚残片加一个入口，按附魔顺序从左向右填满后换行。
        int count=selectedShards.Count+1;
        int columns=Math.Min(4,count);
        float pitch=Mathf.Min(60,(w-12)/4);
        float rowHeight=Mathf.Min(pitch,(box.height-90)/2);
        float slotSide=Mathf.Min(pitch,rowHeight)-4;
        bool enabled=GUI.enabled;
        for(int i=0;i<count;i++)
        {
            int row=i/columns;
            float column=i%columns-(columns-1)*.5f;
            var center=new Vector2(box.center.x+column*pitch,box.y+33+(row+.5f)*rowHeight);
            var slot=AtCenter(center,slotSide,slotSide);
            if(i<selectedShards.Count)
            {
                if(DrawPickedShard(slot,selectedShards[i])) {selectedShards.RemoveAt(i);break;}
                if(GUI.enabled && slot.Contains(Event.current.mousePosition) && ready)
                {
                    var shard=ManaShard.Find(selectedShards[i].item.definitionId);
                    craftTip=shard.Label+"\n"+(i==0 ?
                        new ManaShard.Pool(shard,gear,plan,selectedShards.Count-1).Odds(shard) :
                        "实际概率将根据之前所选符文的魔力消耗计算。")+"\n点击移除这枚残片。";
                }
                continue;
            }
            GUI.enabled=enabled && ready && limit>0;
            float size=Mathf.Min(OrderIconSide(action),slotSide);
            slot=AtCenter(center,size+4,size+4);
            bool over=GUI.enabled && slot.Contains(Event.current.mousePosition);
            DrawInlay(AtCenter(center,over?size+4:size,over?size+4:size),6);
            if(over) craftTip="添加魔力残片";
            if(GUI.Button(slot,GUIContent.none,GUIStyle.none)) OpenShardPicker(gear);
            GUI.enabled=enabled;
        }
        if(!ready)
            GUI.Label(new Rect(x,bottom-112,w,56),reason,partySkin.hint);
        GUI.enabled=enabled && ready;
        var dice=AtCenter(action.center+Vector2.right*Mathf.Min(78,w*.5f-28),50,50);
        if(WorkshopBadge(dice,0,randomRuneOrder ? "随机选符文 · 已开启，本单所有残片自动选择" : "随机选符文 · 已关闭，完工后手动选择",randomRuneOrder))
            randomRuneOrder=!randomRuneOrder;
        GUI.enabled=enabled && ready && selectedShards.Count>0 && selectedShards.Count<=limit;
        if(OrderButton(action,OrderArt.Enchant,"加入附魔队列",Mathf.Max(1,selectedShards.Count)) &&
            shop.TryEnqueue(BlacksmithFunction.Enchanting,gear,inventory,EquipmentProcessingOption.Enchant,
                selectedShards.Select(i=>i.item).ToList(),out blacksmithNotice,randomRunes:randomRuneOrder))
        {
            ResetShardSelection();
            selectedBlacksmithEquipmentItemId=null;
        }
        GUI.enabled=enabled;
    }

    private GUIStyle runeName,runeText,runeAccent;
    private void DrawRuneChoice(BlacksmithJob job)
    {
        if(previewOrder!=job)
        {
            previewOrder=job;
            selectedRune=0;
            clickedRune=-1;
            runeFeedback=null;
            runePreviews=new EquipmentItem[job.runeChoices.Length];
            runeTarget=job.EnchantPreview();
            for(int i=0;i<runePreviews.Length;i++)
            {
                var copy=runeTarget.Copy();
                var rune=RuneRegistry.Find(job.runeChoices[i]).CreateInstance();
                if(RuneSocketSystem.TrySocketRunesDirect(copy,new[]{rune},out _,job.magicPlan)) runePreviews[i]=copy;
            }
        }
        var view=new Rect(0,0,GameUi.Width,GameUi.Height);
        PartySkin.Fill(view,new Color(.03f,.025f,.06f,.68f));
        int n=job.runeChoices.Length,columns=Math.Min(n,3);
        bool desk=WorkshopCards.Desk;
        var panel=AtCenter(view.center,Math.Max(860,columns*361+70),n>3?674:510);
        DrawTray(panel,TrayArt.Runes,122,181);
        float left=panel.x+36,top=panel.y+30;
        runeName??=PartySkin.Label(18,new Color32(255,221,148,255),true);
        runeText??=PartySkin.Label(15,new Color32(255,239,214,255),true,false,true);
        runeAccent??=PartySkin.Label(15,new Color32(158,245,194,255),true);
        var gear=runeTarget;
        var targetSlot=new Rect(left,top,76,76);
        StockLedger.Slot(targetSlot);
        inventory.DrawEquipmentSlot(partySkin,targetSlot,gear,GetEquipmentIcon(EquipmentRegistry.Find(gear.definitionId)),showKind:false);
        GUI.Label(new Rect(left+94,top+2,panel.width-180,32),"选择附魔符文   ·   "+gear.DecoratedName+(job.ShardCount>1?$"    {job.runes.Count+1} / {job.ShardCount}":""),partySkin.heading);
        GUI.Label(new Rect(left+94,top+40,panel.width-384,28),job.Shard.Label+$"    ·    共待选 {blacksmithWorkshop.PendingRuneCount} 枚",partySkin.body);
        DrawMagicStats(new Rect(panel.xMax-266,top+39,232,29),ManaShard.FreeMagic(gear,job.magicPlan),
            gear.magicCapacity,gear.runeSlotCount-gear.runeSlotUsed,gear.runeSlotCount);
        float span=Mathf.Min(446,(panel.width-60)/columns);
        for(int i=0;i<n;i++)
        {
            int row=i/columns, count=Math.Min(n-row*columns,columns);
            var card=new Rect(panel.center.x+(i%columns-count*.5f)*span+6,top+123+row*164,span-12,145);
            bool hover=card.Contains(Event.current.mousePosition);
            var rune=RuneRegistry.Find(job.runeChoices[i]);
            var preview=runePreviews[i];
            if(!desk) partySkin.Tile(card,false,hover,preview!=null);
            if(i==selectedRune) WorkshopCards.Selection(card);
            else if(hover && preview!=null) partySkin.Glow(card.center,card.width,new Color(1,.83f,.46f,.16f));
            var art=new Rect(card.x+11,card.y+12,76,76);
            GUI.DrawTexture(art,GetItemIcon(rune.id),ScaleMode.ScaleToFit);

            float x=card.x+94,w=card.width-102;
            GUI.Label(new Rect(x,card.y+10,w,26),$"{rune.displayName}    {rune.rank}阶",desk?runeName:partySkin.heading);
            GUI.Label(new Rect(x,card.y+39,w-61,23),$"{RuneRules.TypeLabel(rune.runeType)} · {RuneRules.OriginLabel(rune.origin)}",desk?runeText:partySkin.body);
            var costIcon=new Rect(x+w-60,card.y+35,25,25);
            ItemIconAtlas.MagicStat(costIcon,false);
            GUI.Label(new Rect(costIcon.xMax+3,costIcon.y,30,25),rune.magic.ToString(),desk?runeName:partySkin.strong);
            GUI.Label(new Rect(x,card.y+62,w,24),job.Shard.Matches(rune)?"倾向契合":"",desk?runeAccent:partySkin.section);
            GUI.Label(new Rect(card.x+16,card.y+88,card.width-32,49),rune.HeroBonusText == rune.BonusText ? rune.BonusText : "英雄 "+rune.HeroBonusText,desk?runeText:partySkin.body);
            if(hover)
            {
                var lines=new List<string>{rune.displayName};
                rune.AppendTooltipLines(lines);
                if(preview!=null) lines.Add("英雄属性变化    "+preview.HeroStats.CompareToGear(gear.HeroStats));
                craftTip=string.Join("\n",lines);
            }
            var ev=Event.current;
            if(hover && preview!=null && GUI.enabled && ev.type==EventType.MouseDown && ev.button==0 &&
                ev.clickCount>=2 && clickedRune==i)
            {
                ev.Use();
                ConfirmRune(job,i);
                return;
            }
            if(preview!=null && GUI.Button(card,GUIContent.none,GUIStyle.none))
            {
                selectedRune=clickedRune=i;
                runeFeedback=null;
            }
        }
        var after=runePreviews[selectedRune];
        float y=panel.yMax-166;
        if(after!=null)
        {
            var levels=after.ActiveResonances;
            GUI.Label(new Rect(left,y,80,30),"附魔后",partySkin.section);
            DrawMagicStats(new Rect(left+84,y,236,30),after.magicCapacity-after.magicValue,after.magicCapacity,
                after.runeSlotCount-after.runeSlotUsed,after.runeSlotCount);
            var resonance=new Rect(left,y+31,panel.width-72,42);
            GUI.Label(resonance,levels.Count==0?"尚未激活共鸣":"附魔后共鸣    "+string.Join("  ·  ",levels.Select(l=>l.Condition)),partySkin.body);
            if(resonance.Contains(Event.current.mousePosition) && levels.Count>0)
                craftTip="附魔后共鸣\n"+string.Join("\n",levels.Select(l=>l.DisplayText));
        }
        GUI.Label(new Rect(left,panel.yMax-82,panel.width-495,48),runeFeedback??"双击符文可直接确认，选完后装备入库。",partySkin.hint);
        if(WorkshopChoice(new Rect(panel.xMax-427,panel.yMax-80,138,44),"稍后选择"))
            DeferRune(job);
        if(after!=null && OrderButton(new Rect(panel.xMax-282,panel.yMax-87,254,56),OrderArt.ChooseRune,
            "确认选中的符文",0,job.runes.Count+1<job.ShardCount?"确认并选择下一枚":"确认附魔并收获"))
        {
            ConfirmRune(job,selectedRune);
        }
    }

    private void ConfirmRune(BlacksmithJob job,int index)
    {
        clickedRune=-1;
        if(!blacksmithWorkshop.ChooseRune(job,index,inventory,out runeFeedback)) return;
        requestedRune=blacksmithWorkshop.PendingEnchant;
        previewOrder=null;
        runeTarget=null;
        runePreviews=null;
        blacksmithNotice=runeFeedback;
        craftTip=null;
        SavePlayerTeams();
    }
}
