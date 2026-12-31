using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private bool salvageOpen, salvageConfirm;
    private readonly GearBrowser salvageFilter=new();
    private readonly HashSet<InventoryItem> salvageSelected=new();
    private readonly List<InventoryItem> salvageVisible=new();
    private InventoryItem salvageAnchor;
    private Vector2 salvageScroll, salvagePreviewScroll;
    private EquipmentQuality salvageLimit=EquipmentQuality.Qualified;
    private string salvageCategory;
    private readonly bool[] salvageGuards={true,true,true,true};
    private static readonly string[] guardLabels={"史诗及以上","镶嵌物","加工与装饰","任务装备"};

    private void ResetSalvage()
    {
        salvageOpen=false;
        salvageFilter.Reset();
        salvageCategory=null;
        salvageScroll=Vector2.zero;
        salvageLimit=EquipmentQuality.Qualified;
        Array.Fill(salvageGuards,true);
        ClearSalvageChoice();
    }

    private void ClearSalvageChoice()
    {
        salvageSelected.Clear();
        salvageAnchor=null;
        salvagePreviewScroll=Vector2.zero;
        salvageConfirm=false;
    }

    private bool BackFromSalvage()
    {
        if(!salvageOpen || selectedBlacksmithFunction!=(int)BlacksmithFunction.Forging) return false;
        if(salvageFilter.open) salvageFilter.open=false;
        else if(salvageConfirm) salvageConfirm=false;
        else return false;
        return true;
    }

    private void ForgePages(Rect row)
    {
        bool make=partySkin.Button(new Rect(row.x,row.y,103,32),"装备制造",!salvageOpen);
        bool salvage=partySkin.Button(new Rect(row.x+108,row.y,103,32),"装备回收",salvageOpen);
        if((make && salvageOpen) || (salvage && !salvageOpen))
        {
            ResetSalvage();
            salvageOpen=salvage;
            blacksmithNotice=null;
        }
    }

    private string SalvageBlock(InventoryItem stack)
    {
        var gear=stack.equipment;
        if(gear.isLocked) return "已锁定";
        if(!EquipmentSalvage.Eligible(stack)) return "不可回收";
        if(salvageGuards[0] && gear.quality>=EquipmentQuality.Epic) return "高品质";
        if(salvageGuards[1] && (gear.socketedGems.Count>0 || gear.socketedRunes.Count>0)) return "有镶嵌";
        if(salvageGuards[2] && EquipmentSalvage.Modified(gear)) return "已加工";
        if(salvageGuards[3] && NeededGear(gear)) return "任务中";
        return null;
    }

    private void DrawSalvage(Rect area)
    {
        partySkin.Panel(area);
        if(salvageFilter.open)
        {
            salvageFilter.Draw(area,partySkin,partySkin.control);
            return;
        }
        var row=new Rect(area.x+10,area.y+8,area.width-20,32);
        ForgePages(row);
        if(!salvageOpen) return;
        GUI.Label(new Rect(row.x+232,row.y,row.width-356,32),blacksmithNotice ??
            "左键选择，Shift 连选。回收会销毁装备，宝石可先在加工台安全拆下。",partySkin.hint);
        if(partySkin.Button(new Rect(row.xMax-113,row.y,113,32),salvageFilter.Filtering?"调整筛选":"装备筛选"))
        {
            salvageFilter.rosters=playerTeams;
            salvageFilter.needed=NeededGear;
            salvageFilter.open=true;
            ClearSalvageChoice();
            salvageScroll=Vector2.zero;
            return;
        }
        var prior=salvageCategory;
        row.y+=35;
        row.y+=InventorySystem.DrawEquipmentFilters(row.x,row.y,row.width,ref salvageCategory,EquipmentTypeButton,partySkin)+6;
        if(prior!=salvageCategory) { ClearSalvageChoice(); salvageScroll=Vector2.zero; }
        var queue=new Rect(row.x,area.yMax-133,row.width,122);
        var preview=new Rect(row.xMax-403,row.y,403,queue.y-row.y-10);
        var left=new Rect(row.x,row.y,preview.x-row.x-12,preview.height);
        partySkin.Panel(left,true);
        partySkin.Panel(preview,true);
        DrawSalvageChoices(PartySkin.Inset(left,11));
        DrawSalvagePreview(PartySkin.Inset(preview,13));
        DrawBlacksmithOperationQueue(queue,BlacksmithFunction.Forging);
    }

    private void DrawSalvageChoices(Rect view)
    {
        GUI.Label(new Rect(view.x,view.y,70,32),"保护",partySkin.section);
        float w=(view.width-68)/4;
        for(int i=0;i<4;i++)
        {
            if(!partySkin.Button(new Rect(view.x+62+w*i,view.y,w-5,32),
                (salvageGuards[i]?"已开 · ":"已关 · ")+guardLabels[i],salvageGuards[i])) continue;
            salvageGuards[i]=!salvageGuards[i];
            salvageConfirm=false;
            blacksmithNotice=null;
        }
        salvageVisible.Clear();
        foreach(var item in inventory.GetItems())
            if(item.equipment is EquipmentItem e && (salvageCategory==null || e.category==salvageCategory) &&
                salvageFilter.Matches(e)) salvageVisible.Add(item);
        if(salvageSelected.RemoveWhere(x=>!inventory.ContainsItem(x) || SalvageBlock(x)!=null)>0)
            salvageConfirm=false;
        float bar=view.yMax-34;
        var grid=new Rect(view.x,view.y+42,view.width,bar-view.y-50);
        float span=grid.width-18;
        int cols=Math.Max(1,(int)(span/86));
        float step=span/cols;
        int rows=(salvageVisible.Count+cols-1)/cols;
        salvageScroll=GUI.BeginScrollView(grid,salvageScroll,new Rect(0,0,span,Math.Max(grid.height,rows*96)));
        if(rows==0) GUI.Label(new Rect(0,0,span,grid.height),"仓库里没有符合筛选条件的装备",partySkin.center);
        for(int i=0;i<salvageVisible.Count;i++)
        {
            var item=salvageVisible[i];
            var gear=item.equipment;
            var box=new Rect(i%cols*step+2,i/cols*96+1,step-5,91);
            if(box.yMax<salvageScroll.y || box.y>salvageScroll.y+grid.height) continue;
            string block=SalvageBlock(item);
            bool selected=salvageSelected.Contains(item);
            bool hover=box.Contains(Event.current.mousePosition);
            partySkin.Tile(box,selected,hover);
            var icon=new Rect(box.center.x-31,box.y+2,62,62);
            DrawGoodsIcon(icon,item);
            if(selected) RequirementCheck(icon);
            if(block!=null) PartySkin.Fill(PartySkin.Inset(box,2),new Color32(60,45,26,64),5);
            GUI.Label(new Rect(box.x,box.yMax-26,box.width,23),block ??
                (selected?"已选":gear.rank+"阶 · "+gear.QualityLabel),selected?partySkin.onGold:partySkin.center);
            if(hover)
            {
                var odds=EquipmentSalvage.Rates(gear);
                craftTip=$"{gear.DecoratedName} · {gear.rank} 阶{gear.QualityLabel}\n"+
                    $"回收率 {odds.rate}%    锻造产能 {EquipmentSalvage.Capacity(gear.rank)}\n"+
                    $"普通 {odds.normal}%   优质 {100-odds.normal-odds.perfect}%   完美 {odds.perfect}%\n"+
                    $"加工品 {EquipmentSalvage.SupplyChance(gear.quality)}%  ·  {(gear.DecorationStyle!=null?"同族装饰耗材约 40%":"无装饰风格")}\n"+
                    $"已嵌宝石 {gear.socketedGems.Count}  ·  已嵌符文 {gear.socketedRunes.Count}  ·  圣遗物 {odds.relic}%";
                if(block!=null) craftTip+="\n"+block+" · 当前受保护";
            }
            bool range=Event.current.shift;
            if(!GUI.Button(box,GUIContent.none,GUIStyle.none)) continue;
            if(block!=null) { blacksmithNotice=block+" · 当前装备不可选"; continue; }
            int anchor=range ? salvageVisible.IndexOf(salvageAnchor) : -1;
            if(anchor<0) anchor=i;
            for(int j=Math.Min(anchor,i);j<=Math.Max(anchor,i);j++)
            {
                var choice=salvageVisible[j];
                if(selected) salvageSelected.Remove(choice);
                else if(SalvageBlock(choice)==null) salvageSelected.Add(choice);
            }
            salvageAnchor=item;
            salvageConfirm=false;
            blacksmithNotice=null;
        }
        GUI.EndScrollView();
        GUI.Label(new Rect(view.x,bar,106,32),"批量品质上限",partySkin.caption);
        if(partySkin.Button(new Rect(view.x+106,bar,34,32),"‹"))
        {
            salvageLimit=(EquipmentQuality)(((int)salvageLimit+8)%9);
            salvageConfirm=false;
        }
        GUI.Label(new Rect(view.x+143,bar,72,32),EquipmentQualityRules.Label(salvageLimit),partySkin.center);
        if(partySkin.Button(new Rect(view.x+218,bar,34,32),"›"))
        {
            salvageLimit=(EquipmentQuality)(((int)salvageLimit+1)%9);
            salvageConfirm=false;
        }
        if(partySkin.Button(new Rect(view.x+262,bar,168,32),"选中该品质及以下",true))
        {
            ClearSalvageChoice();
            foreach(var stack in salvageVisible)
                if(stack.equipment.quality<=salvageLimit && SalvageBlock(stack)==null) salvageSelected.Add(stack);
            blacksmithNotice=salvageSelected.Count==0?"没有符合条件且未受保护的装备。":null;
        }
        GUI.Label(new Rect(view.x+440,bar,view.width-563,32),$"可见 {salvageVisible.Count} 件",partySkin.caption);
        if(partySkin.Button(new Rect(view.xMax-115,bar,115,32),"清空选择")) ClearSalvageChoice();
    }

    private void DrawSalvagePreview(Rect pane)
    {
        var items=salvageVisible.Where(salvageSelected.Contains).ToList();
        int cost=items.Sum(x=>EquipmentSalvage.Capacity(x.equipment.rank));
        GUI.Label(new Rect(pane.x,pane.y,pane.width,29),$"回收预览    {items.Count} 件",partySkin.heading);
        DrawBenchIcon(new Rect(pane.xMax-135,pane.y,28,28),BlacksmithFunction.Forging);
        GUI.Label(new Rect(pane.xMax-102,pane.y,102,29),$"{cost} 产能",partySkin.section);
        var area=new Rect(pane.x,pane.y+34,pane.width,pane.height-125);
        if(items.Count>0) DrawSalvageDrops(area,items);
        else GUI.Label(area,"选择仓库中的装备\n查看材料期望数量和镶嵌物保留概率",partySkin.center);
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && items.Count>0;
        GUI.Label(new Rect(pane.x,pane.yMax-86,pane.width,36),
            salvageConfirm?"完工后装备消失，损坏的宝石和符文无法找回。":"材料按实际耗材计算。免耗装备不产原料，多产平分成本。",partySkin.hint);
        if(partySkin.Button(new Rect(pane.x,pane.yMax-44,pane.width,42),
            salvageConfirm?$"确认销毁并回收 {items.Count} 件":"加入回收队列",true,salvageConfirm))
        {
            if(!salvageConfirm) salvageConfirm=true;
            else if(blacksmithWorkshop.QueueSalvage(items,inventory,out blacksmithNotice))
                ClearSalvageChoice();
        }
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
        salvagePreviewScroll=GUI.BeginScrollView(area,salvagePreviewScroll,new Rect(0,0,width,Math.Max(area.height,rows*42+58)));
        GUI.Label(new Rect(0,0,width,26),"预计原材料 · 每份独立判定品质",partySkin.section);
        GUI.Label(new Rect(0,25,width,24),$"普通 {normal:0.##}    优质 {fine:0.##}    完美 {perfect:0.##}",partySkin.body);
        float y=53;
        void Row(string id,string name,string text)
        {
            DrawResource(new Rect(0,y+1,38,38),id);
            GUI.Label(new Rect(46,y,width-190,39),name,partySkin.body);
            GUI.Label(new Rect(width-140,y,139,39),text,partySkin.caption);
            y+=42;
        }
        foreach(var pair in material)
            Row(pair.Key,ItemRegistry.Find(pair.Key).displayName,$"预计 ×{pair.Value:0.##}");
        foreach(var pair in supplies)
            Row(pair.Key,ItemRegistry.Find(pair.Key).displayName,items.Count==1 ?
                $"加工品 · {pair.Value*100:0.#}%" : $"加工品 · 预计 ×{pair.Value:0.###}");
        foreach(var pair in decor)
            Row(pair.Key,ItemRegistry.Find(pair.Key).displayName,$"装饰耗材 ×{pair.Value}");
        foreach(var (item,count) in attached.Values)
            Row(item.definitionId,item.displayName+" ×"+count,$"每枚保留 {EquipmentSalvage.Intact(item)}%");
        foreach(var pair in relics)
        {
            int lo=EquipmentSalvage.RelicTier(pair.Key.rank,0), hi=EquipmentSalvage.RelicTier(pair.Key.rank,99);
            Row(CraftRelic.Id(hi),(lo==hi?$"{lo}":$"{lo}–{hi}")+" 阶圣遗物",$"{pair.Value} 件各 {pair.Key.chance}%");
        }
        if(rows==0) GUI.Label(new Rect(0,y,width,32),"该批没有可回收产物。",partySkin.body);
        GUI.EndScrollView();
    }
}
