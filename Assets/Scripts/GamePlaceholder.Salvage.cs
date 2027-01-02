using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private enum ForgePage { Craft, Equipment, Gem, Rune }
    private ForgePage forgePage;
    private EquipmentItem recoveryTarget;
    private bool salvageOpen=>forgePage!=ForgePage.Craft;
    private readonly HashSet<InventoryItem> salvageSelected=new();
    private readonly List<InventoryItem> salvageVisible=new();
    private InventoryItem salvageAnchor;
    private Vector2 salvageScroll, salvagePreviewScroll;
    private EquipmentQuality salvageLimit=EquipmentQuality.Qualified;
    private string salvageCategory;
    private enum RecoveryFilter { None, Rank, Quality }
    private RecoveryFilter recoveryFilter;
    private int recoveryRank = EquipmentQualityRules.MaxRank;
    private EquipmentQuality recoveryQuality = EquipmentQuality.Holy;
    private readonly bool[] salvageGuards={true,true,true,true};
    private static readonly string[] guardLabels={"史诗及以上","镶嵌物","加工与装饰","任务装备"};

    private void ResetSalvage(ForgePage page=ForgePage.Craft)
    {
        shelfFavorites=null;
        forgePage=page;
        salvageCategory=null;
        salvageScroll=Vector2.zero;
        salvageLimit=EquipmentQuality.Qualified;
        ResetRecoveryFilters();
        Array.Fill(salvageGuards,true);
        ClearSalvageChoice();
    }

    private void ClearSalvageChoice()
    {
        recoveryTarget=null;
        salvageSelected.Clear();
        salvageAnchor=null;
        salvagePreviewScroll=Vector2.zero;
    }

    private bool CanShowSalvage(InventoryItem stack)
    {
        if(!EquipmentSalvage.Eligible(stack)) return false;
        var gear=stack.equipment;
        return (!salvageGuards[0] || gear.quality<EquipmentQuality.Epic) &&
            (!salvageGuards[1] || gear.socketedGems.Count==0 && gear.socketedRunes.Count==0) &&
            (!salvageGuards[2] || !EquipmentSalvage.Modified(gear)) &&
            (!salvageGuards[3] || !NeededGear(gear));
    }

    private void DrawSalvage(WorkshopLayout layout)
    {
        GUI.Label(layout.actions,forgePage==ForgePage.Equipment ?
            "左键选择，Shift 连选。回收会销毁装备。" :
            forgePage==ForgePage.Gem ? "装备会保留。完好取出的宝石返回仓库，损坏的宝石消失。" :
            "保留装备和宝石，取下全部符文。每枚独立判定，成功转为同阶魔力残片。",partySkin.hint);
        if(EquipmentCategories(layout.types,ref salvageCategory))
        {
            ClearSalvageChoice();
            salvageScroll=Vector2.zero;
        }
        layout.SplitEquipment(out var left,out var preview);
        if(!WorkshopCards.Desk) partySkin.Panel(left,true);
        if(!WorkshopCards.Desk) partySkin.Panel(preview,true);
        if(forgePage==ForgePage.Equipment)
        {
            DrawSalvageChoices(PartySkin.Inset(left,11));
            DrawSalvagePreview(PartySkin.Inset(preview,14));
        }
        else DrawSocketRecovery(PartySkin.Inset(left,11),PartySkin.Inset(preview,14));
    }

    private void RefreshSalvageStock()
    {
        salvageVisible.Clear();
        foreach(var item in inventory.GetItems())
            if(item.equipment is EquipmentItem e && (salvageCategory==null || e.category==salvageCategory) &&
                CanShowSalvage(item)) salvageVisible.Add(item);
        salvageSelected.RemoveWhere(x=>!salvageVisible.Contains(x));
        if(salvageAnchor!=null && !salvageVisible.Contains(salvageAnchor)) salvageAnchor=null;
    }

    private void ResetRecoveryFilters()
    {
        recoveryFilter=RecoveryFilter.None;
        recoveryRank=EquipmentQualityRules.MaxRank;
        recoveryQuality=EquipmentQuality.Holy;
    }

    // 上限针对承载镶嵌物的装备。符文仍按整件装备回收，不筛掉其中某一枚。
    private bool RecoveryVisible(InventoryItem item,bool gems)
    {
        var gear=item.equipment;
        if(item.quantity!=1 || gear.isLocked || gear.rank>recoveryRank || gear.quality>recoveryQuality) return false;
        return gems ? gear.SocketedGem!=null : gear.socketedRunes is { Count: >0 } &&
            gear.socketedRunes.All(r=>r?.runeAttributes!=null);
    }

    // 选项展开在原来的标题行里，物品网格不移动。
    private void DrawRecoveryFilters(Rect row,string partName,int count)
    {
        if(recoveryFilter==RecoveryFilter.None)
        {
            bool rank=recoveryRank<EquipmentQualityRules.MaxRank, quality=recoveryQuality<EquipmentQuality.Holy;
            GUI.Label(new Rect(row.x,row.y,row.width-394,row.height),$"已镶嵌{partName}的装备    {count} 件",
                WorkshopCards.Desk?WorkshopCards.Legend:partySkin.section);
            var ranks=new Rect(row.xMax-390,row.y,146,row.height);
            var qualities=new Rect(row.xMax-238,row.y,158,row.height);
            if(WorkshopChoice(ranks,rank?$"位阶 · {recoveryRank}阶及以下":"位阶 · 全部",rank))
                recoveryFilter=RecoveryFilter.Rank;
            if(WorkshopChoice(qualities,quality?$"品质 · {EquipmentQualityRules.Label(recoveryQuality)}及以下":"品质 · 全部",quality))
                recoveryFilter=RecoveryFilter.Quality;
            if(GUI.enabled && (ranks.Contains(Event.current.mousePosition) || qualities.Contains(Event.current.mousePosition)))
                craftTip="按装备位阶和品质筛选，包含选中的上限。";
            if(!WorkshopChoice(new Rect(row.xMax-74,row.y,74,row.height),"重置")) return;
            ResetRecoveryFilters();
        }
        else
        {
            bool rank=recoveryFilter==RecoveryFilter.Rank;
            if(WorkshopChoice(new Rect(row.x,row.y,112,row.height),rank?"‹ 位阶上限":"‹ 品质上限"))
            {
                recoveryFilter=RecoveryFilter.None;
                return;
            }
            int max=rank ? EquipmentQualityRules.MaxRank : (int)EquipmentQuality.Holy;
            int selected=rank ? recoveryRank : (int)recoveryQuality;
            // 最高档等价于全部。其余选项按档位从低到高排列。
            int min=rank ? EquipmentQualityRules.MinRank : (int)EquipmentQuality.Damaged;
            float step=(row.width-118)/(max-min+1);
            for(int i=0;i<=max-min;i++)
            {
                int value=i==0 ? max : min+i-1;
                string label=i==0 ? "全部" : rank ? value+"阶" : EquipmentQualityRules.Label((EquipmentQuality)value);
                var cell=new Rect(row.x+118+step*i,row.y,step-4,row.height);
                if(GUI.enabled && cell.Contains(Event.current.mousePosition))
                    craftTip=i==0?"取消这项上限":$"仅显示{label}及以下的装备";
                if(!WorkshopChoice(cell,label,selected==value)) continue;
                if(rank) recoveryRank=value;
                else recoveryQuality=(EquipmentQuality)value;
                recoveryFilter=RecoveryFilter.None;
                break;
            }
            if(recoveryFilter!=RecoveryFilter.None) return;
        }
        salvageScroll=Vector2.zero;
        blacksmithNotice=null;
    }

    private void DrawSocketRecovery(Rect stock,Rect pane)
    {
        bool gems=forgePage==ForgePage.Gem;
        string partName=gems?"宝石":"符文";
        var targets=GetBlacksmithEquipmentItems(salvageCategory);
        targets.RemoveAll(i=>!RecoveryVisible(i,gems));
        var current=targets.Find(i=>i.equipment==recoveryTarget)??targets.FirstOrDefault();
        DrawRecoveryFilters(new Rect(stock.x,stock.y,stock.width,32),partName,targets.Count);
        var grid=new Rect(stock.x,stock.y+42,stock.width,stock.height-42);
        var clicked=WorkshopGrid(grid,targets,ref salvageScroll,i=>i==current,
            $"没有符合条件且未锁定的{partName}装备。",onDesk:WorkshopCards.Desk);
        if(clicked!=null) current=clicked;
        if(current==null)
        {
            ClearSalvageChoice();
            EmptyDetail(pane,$"选择装备查看{partName}及损坏概率。");
            return;
        }
        var gear=current.equipment;
        var parts=gems ? new List<GameItem>{gear.SocketedGem} : gear.socketedRunes;
        if(recoveryTarget!=gear)
        {
            ClearSalvageChoice();
            recoveryTarget=gear;
        }
        DetailPortrait(pane,EquipmentRegistry.Find(gear.definitionId),null,gear);
        var cost=DetailIdentity(pane,WorkshopName(gear),gems ? $"宝石凹槽 {gear.SocketLevel} 级" :
            $"符文 {gear.runeSlotUsed}/{gear.runeSlotCount}   魔力 {gear.magicValue}/{gear.magicCapacity}",105,CostSide);
        CapacityCost(cost,EquipmentSalvage.Capacity(gear.rank));
        pane.yMin+=CostHeaderHeight;
        GUI.Label(new Rect(pane.x,pane.y+4,pane.width,28),gems?"宝石回收":$"全部回收  ·  {parts.Count} 枚符文",partySkin.section);
        int columns=gems ? 1 : 2;
        int rows=gems ? 1 : (EquipmentProcessingRules.MaxRuneSlotCount+columns-1)/columns;
        float pitch=Mathf.Min(57,(pane.height-87)/rows);
        float width=pane.width/columns;
        for(int i=0;i<parts.Count;i++)
        {
            var part=parts[i];
            var row=new Rect(pane.x+i%columns*width,pane.y+34+i/columns*pitch,width,pitch);
            float side=Mathf.Min(48,pitch-3);
            var art=new Rect(row.x,row.center.y-side*.5f,side,side);
            DrawWorkshopResource(art,part.definitionId);
            int chance=EquipmentSalvage.Intact(part);
            float x=art.xMax+4;
            GUI.Label(new Rect(x,row.center.y-19,row.xMax-x,19),$"{part.rank}阶 {part.displayName}",partySkin.small);
            GUI.Label(new Rect(x,row.center.y,row.xMax-x,19),$"损坏 {100-chance}%",partySkin.small);
            if(GUI.enabled && row.Contains(Event.current.mousePosition))
                craftTip=part.displayName+"\n"+(part.runeAttributes?.BonusText??part.gemAttributes?.Format());
        }
        var button=ForgeButtons(pane);
        string tip=$"加入{partName}回收队列，回收 {parts.Count} 枚{partName}";
        if(FindWorn(gear).slot!=null) tip+="\n入队时会卸下这件装备。";
        if(OrderButton(button,gems ? OrderArt.RecoverGem : OrderArt.RecoverRune,tip,1) &&
            blacksmithWorkshop.QueueSocketRecovery(gear,gems,inventory,out blacksmithNotice))
            ClearSalvageChoice();
    }

    private void DrawSalvageChoices(Rect view)
    {
        GUI.Label(new Rect(view.x,view.y,70,32),"保护",WorkshopCards.Desk?WorkshopCards.Legend:partySkin.section);
        float w=(view.width-68)/4;
        for(int i=0;i<4;i++)
        {
            if(!WorkshopChoice(new Rect(view.x+62+w*i,view.y,w-5,32),
                (salvageGuards[i]?"已开 · ":"已关 · ")+guardLabels[i],salvageGuards[i])) continue;
            salvageGuards[i]=!salvageGuards[i];
            blacksmithNotice=null;
        }
        RefreshSalvageStock();
        float bar=view.yMax-34;
        var grid=new Rect(view.x,view.y+42,view.width,bar-view.y-50);
        bool range=Event.current.shift;
        var picked=WorkshopGrid(grid,salvageVisible,ref salvageScroll,salvageSelected.Contains,
            "仓库里没有符合筛选条件的装备",(item,art,hover)=>
            {
                var gear=item.equipment;
                if(!hover) return;
                var odds=EquipmentSalvage.Rates(gear);
                craftTip=$"{gear.DecoratedName} · {gear.rank} 阶{gear.QualityLabel}\n"+
                    $"回收率 {odds.rate}%    锻造产能 {EquipmentSalvage.Capacity(gear.rank)}\n"+
                    $"普通 {odds.normal}%   优质 {100-odds.normal-odds.perfect}%   完美 {odds.perfect}%\n"+
                    $"加工品 {EquipmentSalvage.SupplyChance(gear.quality)}%  ·  {(gear.DecorationStyle!=null?"同族装饰耗材约 40%":"无装饰风格")}\n"+
                    $"已嵌宝石 {gear.socketedGems.Count}  ·  已嵌符文 {gear.socketedRunes.Count}  ·  圣遗物 {odds.relic}%";
            },onDesk:WorkshopCards.Desk,multi:true);
        if(picked!=null)
        {
            int i=salvageVisible.IndexOf(picked);
            bool selected=salvageSelected.Contains(picked);
            int anchor=range ? salvageVisible.IndexOf(salvageAnchor) : -1;
            if(anchor<0) anchor=i;
            for(int j=Math.Min(anchor,i);j<=Math.Max(anchor,i);j++)
            {
                var choice=salvageVisible[j];
                if(selected) salvageSelected.Remove(choice);
                else salvageSelected.Add(choice);
            }
            salvageAnchor=picked;
            salvagePreviewScroll=Vector2.zero;
            blacksmithNotice=null;
        }
        GUI.Label(new Rect(view.x,bar,106,32),"批量品质上限",WorkshopCards.Desk?WorkshopCards.Notice:partySkin.caption);
        if(WorkshopChoice(new Rect(view.x+106,bar,34,32),"‹"))
        {
            salvageLimit=(EquipmentQuality)(((int)salvageLimit+8)%9);
        }
        GUI.Label(new Rect(view.x+143,bar,72,32),EquipmentQualityRules.Label(salvageLimit),WorkshopCards.Desk?WorkshopCards.Notice:partySkin.center);
        if(WorkshopChoice(new Rect(view.x+218,bar,34,32),"›"))
        {
            salvageLimit=(EquipmentQuality)(((int)salvageLimit+1)%9);
        }
        if(WorkshopChoice(new Rect(view.x+262,bar,168,32),"选中该品质及以下",true))
        {
            ClearSalvageChoice();
            foreach(var stack in salvageVisible)
                if(stack.equipment.quality<=salvageLimit) salvageSelected.Add(stack);
            blacksmithNotice=salvageSelected.Count==0?"没有符合条件且未受保护的装备。":null;
        }
        GUI.Label(new Rect(view.x+440,bar,view.width-563,32),$"可见 {salvageVisible.Count} 件",WorkshopCards.Desk?WorkshopCards.Notice:partySkin.caption);
        if(WorkshopChoice(new Rect(view.xMax-115,bar,115,32),"清空选择")) ClearSalvageChoice();
    }

    private void DrawSalvagePreview(Rect pane)
    {
        var items=salvageVisible.Where(salvageSelected.Contains).ToList();
        int cost=items.Sum(x=>EquipmentSalvage.Capacity(x.equipment.rank));
        // 名称、位阶与产能跟随当前焦点，回收产物按全部已选装备合计。
        var gear=items.Count==0 ? null :
            (salvageAnchor!=null && salvageSelected.Contains(salvageAnchor)?salvageAnchor:items[0]).equipment;
        var icon=DetailFrame(pane);
        if(gear!=null) DetailPortrait(pane,EquipmentRegistry.Find(gear.definitionId),null,gear);
        else if(Event.current.type==EventType.Repaint)
        {
            var tint=GUI.color;
            StockLedger.Slot(icon,empty:true);
            var empty=PartySkin.Inset(icon,icon.width*.15f);
            GUI.color*=new Color(1,1,1,.43f);
            ForgeOperationIcon(empty,1);
            GUI.color=tint;
        }
        var line=DetailIdentity(pane,gear!=null?WorkshopName(gear):"装备回收",
            gear!=null?$"{gear.rank}阶 {gear.QualityLabel} {gear.category}":"未选择",186,CostSide);
        CapacityCost(new Rect(line.x,line.y,110,CostSide),cost);
        GUI.Label(new Rect(line.x+110,line.y,76,CostSide),$"已选 {items.Count} 件",partySkin.center);
        var action=ForgeButtons(pane);
        var area=Rect.MinMaxRect(pane.x,pane.y+CostHeaderHeight+5,pane.xMax,action.y-62);
        if(items.Count>0) DrawSalvageDrops(area,items);
        else GUI.Label(area,"选择仓库中的装备\n查看材料期望数量和镶嵌物保留概率",partySkin.center);
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && items.Count>0;
        GUI.Label(new Rect(pane.x,pane.yMax-100,pane.width,52),
            $"每件需{BlacksmithWorkshopSystem.SecondsPerItem:0}秒，完工后装备消失。\n按实际耗材回收，镶嵌物可能损坏。",partySkin.hint);
        if(OrderButton(action,OrderArt.Salvage,"加入装备回收队列",items.Count) &&
            blacksmithWorkshop.QueueSalvage(items,inventory,out blacksmithNotice))
            ClearSalvageChoice();
        GUI.enabled=enabled;
    }

    private void DrawSalvageDrops(Rect area,List<InventoryItem> items)
    {
        var material=new Dictionary<string,float>();
        var supplies=new Dictionary<string,float>();
        var decor=new Dictionary<string,int>();
        var attached=new Dictionary<string,(GameItem item,int n)>();
        var relics=new Dictionary<(int rank,int chance),int>();
        float normal=0,fine=0,perfect=0;
        foreach(var stack in items)
        {
            var e=stack.equipment;
            var odds=EquipmentSalvage.Rates(e);
            foreach(var p in EquipmentSalvage.Materials(e))
            {
                float n=(float)p.numerator/p.denominator;
                material.TryGetValue(p.id,out float prior);
                material[p.id]=prior+n;
                normal+=n*odds.normal/100;
                perfect+=n*odds.perfect/100;
                fine+=n*(100-odds.normal-odds.perfect)/100;
            }
            var parts=EquipmentSalvage.Supplies(e);
            foreach(var p in parts)
            {
                supplies.TryGetValue(p.ItemId,out float prior);
                supplies[p.ItemId]=prior+EquipmentSalvage.SupplyChance(e.quality)/(100f*parts.Count);
            }
            foreach(var (item,countOut) in EquipmentSalvage.Decorations(e))
            {
                decor.TryGetValue(item.id,out int prior);
                decor[item.id]=prior+countOut;
            }
            foreach(var part in e.socketedGems.Concat(e.socketedRunes))
            {
                attached.TryGetValue(part.definitionId,out var prior);
                attached[part.definitionId]=(part,prior.n+1);
            }
            if(odds.relic==0) continue;
            var key=(e.rank,odds.relic);
            relics.TryGetValue(key,out int count);
            relics[key]=count+1;
        }
        float width=area.width-19;
        int rows=material.Count+attached.Count+relics.Count+supplies.Count+decor.Count;
        salvagePreviewScroll=GUI.BeginScrollView(area,salvagePreviewScroll,new Rect(0,0,width,Math.Max(area.height,Math.Max(1,rows)*45+58)));
        GUI.Label(new Rect(0,0,width,26),"预计原材料",partySkin.section);
        GUI.Label(new Rect(0,25,width,24),$"普通 {normal:0.##}   优质 {fine:0.##}   完美 {perfect:0.##}",partySkin.small);
        float y=53;
        void Row(string id,string name,string text)
        {
            DrawWorkshopResource(new Rect(0,y+2,40,40),id);
            var span=Mathf.Min(width*.51f,partySkin.small.CalcSize(new GUIContent(text)).x+6);
            GUI.Label(new Rect(46,y,width-50-span,44),name,partySkin.body);
            GUI.Label(new Rect(width-span,y,span,44),text,partySkin.small);
            y+=45;
        }
        foreach(var pair in material)
            Row(pair.Key,ItemRegistry.Find(pair.Key).displayName,$"预计 ×{pair.Value:0.##}");
        foreach(var pair in supplies)
            Row(pair.Key,ItemRegistry.Find(pair.Key).displayName,items.Count==1 ?
                $"加工品 · {pair.Value*100:0.#}%" : $"加工品 · 预计 ×{pair.Value:0.###}");
        foreach(var pair in decor)
            Row(pair.Key,ItemRegistry.Find(pair.Key).displayName,$"装饰耗材 ×{pair.Value}");
        foreach(var (item,count) in attached.Values)
        {
            if(item.runeAttributes is RuneDefinition rune)
            {
                Row(item.definitionId,$"{rune.rank}阶魔力残片 ×{count}",$"每枚转化 {EquipmentSalvage.Intact(item)}%");
            }
            else Row(item.definitionId,item.displayName+" ×"+count,$"每枚保留 {EquipmentSalvage.Intact(item)}%");
        }
        foreach(var pair in relics)
        {
            int lo=EquipmentSalvage.RelicTier(pair.Key.rank,0), hi=EquipmentSalvage.RelicTier(pair.Key.rank,99);
            Row(CraftRelic.Id(hi),(lo==hi?$"{lo}":$"{lo}–{hi}")+" 阶圣遗物",$"{pair.Value} 件各 {pair.Key.chance}%");
        }
        if(rows==0) GUI.Label(new Rect(0,y,width,32),"该批没有可回收产物。",partySkin.body);
        GUI.EndScrollView();
    }
}
