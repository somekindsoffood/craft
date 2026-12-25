using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private HashSet<string> favoritePlans = new(), watchedPlans = new();
    private readonly HashSet<string> demand = new();
    private string workshopCategory, craftTip;
    private bool favoritesOnly, suppliesOnly, sortByStock;
    private int lastWorkshop = -1;

    private void RefreshDemand()
    {
        demand.Clear();
        foreach (var id in watchedPlans)
        {
            if (EquipmentRegistry.Find(id) is EquipmentDefinition d)
                foreach (var p in d.materialRequirements) demand.Add(p.id);
            else if (GemRegistry.Find(id) is GemDefinition g)
                foreach (var p in g.materialRequirements) demand.Add(p.definitionId);
        }
    }
    private bool TrackedSite(GatheringLocationDefinition site)
    {
        if (site == null || demand.Count == 0) return false;
        foreach (string id in demand)
            if (ItemRegistry.Find(id) is ItemDefinition def && GatheringLocationSystem.Supplies(site,def)) return true;
        return false;
    }
    private void DemandMark(Rect area, string id)
    {
        if (Event.current.type!=EventType.Repaint || id==null || !demand.Contains(id)) return;
        var r=new Rect(area.x+2,area.y+2,18,18);
        DrawPin(r);
        if (r.Contains(Event.current.mousePosition)) craftTip="已追踪的图纸需要此材料";
    }
    private void DrawPin(Rect r,bool active=true)
    {
        PartySkin.Fill(r,active ? PartySkin.Teal : new Color32(159,147,124,255),5);
        PartySkin.Fill(new Rect(r.center.x-4,r.y+3,8,8),active ? PartySkin.Gold : PartySkin.Cream,4);
        PartySkin.Fill(new Rect(r.center.x-1,r.y+9,2,r.height-12),PartySkin.Cream,1);
    }
    private void RecipeMarks(Rect card,string id)
    {
        var fav = new Rect(card.xMax-56,card.y+5,24,24);
        var pin = new Rect(card.xMax-29,card.y+5,24,24);
        if (Mini(fav,"★",favoritePlans.Contains(id),"收藏图纸 · 在工坊中优先显示"))
        {
            if (!favoritePlans.Add(id)) favoritePlans.Remove(id);
        }
        if (Mini(pin,"",watchedPlans.Contains(id),"显示材料 · 在库存、货架和采集点标记所需材料"))
        {
            if (!watchedPlans.Add(id)) watchedPlans.Remove(id);
            RefreshDemand();
        }
        DrawPin(PartySkin.Inset(pin,3),watchedPlans.Contains(id));
    }
    private bool Mini(Rect r,string symbol,bool selected,string description)
    {
        bool hover=r.Contains(Event.current.mousePosition);
        partySkin.Tile(r,selected,hover);
        if (selected) PartySkin.Fill(new Rect(r.x+2,r.yMax-3,r.width-4,3),PartySkin.Gold,1);
        if (symbol.Length>0) GUI.Label(r,symbol,selected?partySkin.onJade:partySkin.strong);
        if (hover) craftTip=description+(selected?"（已开启）":"");
        return GUI.Button(r,GUIContent.none,GUIStyle.none);
    }
    private GUIStyle recipeTipStyle;
    private void DrawRecipeTip()
    {
        if (Event.current.type!=EventType.Repaint || string.IsNullOrEmpty(craftTip) || gameSettingsOpen) return;
        recipeTipStyle ??= PartySkin.Label(15,PartySkin.Cream,false,false,true);
        recipeTipStyle.richText = true;
        var content=new GUIContent(craftTip);
        float w=Mathf.Clamp(recipeTipStyle.CalcSize(content).x+30,152,382);
        float h=recipeTipStyle.CalcHeight(content,w-24)+22;
        var p=Event.current.mousePosition;
        float x=p.x+18+w>GameUi.Width?p.x-w-18:p.x+18;
        Rect r=new Rect(Mathf.Max(x,4),Mathf.Clamp(p.y+15,4,GameUi.Height-h-4),w,h);
        PartySkin.Fill(r,new Color32(23,42,46,250),7);
        GUI.Label(PartySkin.Inset(r,11),content,recipeTipStyle);
    }
    private void CraftFilters(ref Rect rect, BlacksmithFunction station, bool gems,
        List<EquipmentDefinition> gear,List<GemDefinition> stones)
    {
        int key=gems ? -2 : (int)station;
        if (key!=lastWorkshop || Teaching)
        {
            workshopCategory=null;
            if (Teaching) favoritesOnly=suppliesOnly=sortByStock=false;
            lastWorkshop=key;
        }
        var area=rect;
        if (!gems) DrawCraftBlessing(new Rect(area.x+3,area.y+1,242,30));
        float x=area.xMax-300;
        bool Change(float offset,string label,ref bool flag)
        {
            if (!partySkin.Button(new Rect(x+offset,area.y+1,96,29),label,flag)) return false;
            flag=!flag;
            return true;
        }
        if (Change(0,"只看收藏",ref favoritesOnly) || Change(100,"材料充足",ref suppliesOnly) ||
            Change(200,sortByStock?"数量 ↓":"按可制数",ref sortByStock)) blacksmithOperationScroll=Vector2.zero;
        rect.yMin+=34;
        if (!gems)
        {
            var types=EquipmentSpecializationRules.Definitions;
            int count=types.Count+1;
            float pitch=Mathf.Min(36,area.width/count);
            for (int i=0;i<count;i++)
            {
                string type=i==0?null:types[i-1].category;
                Rect r=new(area.x+i*pitch,rect.y,pitch,28);
                if (Mini(r,"",type==workshopCategory,type??"全部装备"))
                {
                    workshopCategory=type;
                    blacksmithOperationScroll=Vector2.zero;
                }
                float size=Mathf.Min(24,pitch-2);
                partySkin.EquipmentFilterIcon(new Rect(r.center-Vector2.one*size/2,Vector2.one*size),i);
            }
            rect.yMin+=30;
        }
        void Sort<T>(List<T> list,Func<T,string> id,Func<T,int> amount)
        {
            if (Teaching) return;
            if (favoritesOnly) list.RemoveAll(d=>!favoritePlans.Contains(id(d)));
            if (!suppliesOnly && !sortByStock && favoritePlans.Count==0) return;
            var ordered=list.Select(d=>(d,n:suppliesOnly||sortByStock?amount(d):0))
                .Where(v=>!suppliesOnly || v.n>0).OrderByDescending(v=>favoritePlans.Contains(id(v.d)))
                .ThenByDescending(v=>sortByStock?v.n:0).Select(v=>v.d).ToList();
            list.Clear();list.AddRange(ordered);
        }
        if (gems) Sort(stones,g=>g.id,g=>BlacksmithWorkshopSystem.GetGemMaterialCraftableCount(g,inventory));
        else
        {
            if (workshopCategory!=null) gear.RemoveAll(d=>d.category!=workshopCategory);
            Sort(gear,d=>d.id,d=>BlacksmithWorkshopSystem.GetMaterialCraftableCount(d,inventory,
                GetBlacksmithMaterialQualityMask(d.id),blacksmithWorkshop.BlueprintProficiency.GetUpgrades(d.id),
                blacksmithWorkshop.OptionsFor(d.id)));
        }
    }

    private void MaterialRow(Rect area,List<(string id,string name,int held,int amount)> parts)
    {
        float step=Mathf.Min(67,area.width/Mathf.Max(1,parts.Count));
        float x=area.center.x-step*parts.Count*.5f;
        foreach (var p in parts)
        {
            var r=new Rect(x,area.y,step-2,area.height);
            var icon=new Rect(r.center.x-16,area.y,32,32);
            DrawResource(icon,p.id);
            var badge=new Rect(r.center.x+3,r.yMax-18,Mathf.Min(31,step*.55f),17);
            PartySkin.Fill(badge,p.held<p.amount?new Color32(172,49,32,255):PartySkin.Teal,4);
            GUI.Label(badge,p.amount.ToString(),partySkin.level);
            if (r.Contains(Event.current.mousePosition)) craftTip=$"{p.name}    持有 {p.held} / 需要 {p.amount}";
            x+=step;
        }
    }
    private void CraftIcons(Rect area,string id,int mask)
    {
        float pitch=Mathf.Min(31,area.width/8);
        Rect Cell(int i)=>new(area.center.x+(i-4)*pitch,area.y,pitch-2,26);
        int index=0;
        foreach (var q in ItemQualityRules.Qualities)
        {
            var cell=Cell(index++);
            var bit=ItemQualityRules.Bit(q);
            bool on=(mask&bit)!=0;
            if (Mini(cell,"",on,"允许使用"+ItemQualityRules.Label(q)+"原料"))
                blacksmithMaterialQualityMasks[id]=mask^bit;
            PartySkin.Fill(new Rect(cell.center.x-6,cell.y+6,12,12),on?MaterialQualityColor(q):Color.gray,6);
            if(!on) GUI.Label(cell,"×",partySkin.strong);
        }
        if (Mini(Cell(5),"↑",blacksmithPreferHighQualityMaterials.Contains(id),"优先使用高品质原料"))
            if (!blacksmithPreferHighQualityMaterials.Add(id)) blacksmithPreferHighQualityMaterials.Remove(id);
        var opt=blacksmithWorkshop.OptionsFor(id);
        if (Mini(Cell(6),"◎",opt.precise,"精密制造 · 用料增加一半，产能消耗翻倍"))
            blacksmithWorkshop.SetOptions(id,new CraftOptions(!opt.precise,opt.relic));
        if (Mini(Cell(7),opt.relic==null?"◆":"",opt.relic!=null,opt.relic?.displayName??"添加圣遗物"))
            relicPickerRecipe=id;
        if (opt.relic!=null) partySkin.Relic(PartySkin.Inset(Cell(7),2),opt.relic);
    }

    private Rect RecipeImage(Rect card,Texture2D icon,string name,int rank,int available)
    {
        var area=new Rect(card.x+6,card.y+5,card.width-12,card.height-145);
        if (icon!=null) GUI.DrawTexture(area,icon,ScaleMode.ScaleToFit);
        GUI.Label(new Rect(card.x+8,card.y+5,54,24),rank+"阶",partySkin.small);
        GUI.Label(new Rect(card.x+3,area.yMax,card.width-6,24),
            name+"  ·  可制 "+available,partySkin.strong);
        return area;
    }
}
