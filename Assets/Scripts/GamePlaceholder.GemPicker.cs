using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private GemDefinition gemPicker;
    private GemPick gemPick;
    private List<InventoryItem> chosenStones;
    private int stoneSlot;
    private Vector2 stoneScroll;

    private void OpenGemPicker(GemDefinition gem)
    {
        stoneSlot=0;
        stoneScroll=Vector2.zero;
        blacksmithNotice=null;
        gemPicker=gem;
        inventory.SelectGemMaterials(gem,gemPick,null,out chosenStones);
    }

    private string GemPreview(GemDefinition recipe,IReadOnlyList<InventoryItem> manual)
    {
        var plan=blacksmithWorkshop.GemPlan(recipe.rank);
        var skills=blacksmithWorkshop.StationSkills(BlacksmithFunction.Processing);
        if(!inventory.SelectGemMaterials(recipe,gemPick,manual,out var selected) ||
            !GemCraftingSystem.Preview(recipe,selected,skills,plan,out var mix))
            return "原料不足或已移动，请重新选料";
        return $"{plan.main} · 损耗前\n"+mix.Description;
    }

    private static string StoneStats(InventoryItem stone) =>
        $"质量 {GemMix.Value(stone.item,0)}     光泽 {GemMix.Value(stone.item,1)}     花纹 {GemMix.Value(stone.item,2)}";

    private void DrawGemPicker(Rect area)
    {
        var recipe=gemPicker;
        var slots=recipe.materialRequirements.SelectMany(part=>Enumerable.Repeat(part,part.amount)).ToArray();
        var left=new Rect(area.x,area.y,area.width*.49f,area.height);
        var right=new Rect(left.xMax+14,area.y,area.xMax-left.xMax-14,area.height);
        partySkin.Panel(left,true);
        partySkin.Panel(right,true);
        float x=left.x+18,y=left.y+12,w=left.width-36;
        DrawResource(new Rect(x,y,46,46),recipe.id);
        GUI.Label(new Rect(x+55,y,w-60,28),recipe.displayName+"   ·   合成选料",partySkin.heading);
        GUI.Label(new Rect(x+55,y+27,w-60,23),"自动排序应用于后续批量合成，手动替换仅用于本单。",partySkin.body);
        var modes=(GemPick[])Enum.GetValues(typeof(GemPick));
        float col=w/modes.Length;
        for(int i=0;i<modes.Length;i++)
            if(partySkin.Button(new Rect(x+i*col,y+62,col-4,31),modes[i].ToString(),gemPick==modes[i]))
            {gemPick=modes[i];OpenGemPicker(recipe);}
        GUI.Label(new Rect(x,y+100,w,25),"选择左侧原料，再点击右侧库存替换。已选原料可交换位置。",partySkin.strong);
        for(int i=0;i<slots.Length;i++)
        {
            Rect tile=new Rect(x,y+132+i*53,w,48);
            partySkin.Tile(tile,i==stoneSlot,tile.Contains(Event.current.mousePosition));
            DrawResource(new Rect(tile.x+5,tile.y+4,40,40),slots[i].definitionId);
            GUI.Label(new Rect(tile.x+54,tile.y+9,185,28),slots[i].displayName,partySkin.strong);
            GUI.Label(new Rect(tile.x+244,tile.y+9,w-252,28),i<chosenStones.Count?StoneStats(chosenStones[i]):"缺少原料",partySkin.body);
            if(GUI.Button(tile,GUIContent.none,GUIStyle.none)){stoneSlot=i;stoneScroll=Vector2.zero;}
        }
        var shop=blacksmithWorkshop;
        float bottom=left.yMax;
        GUI.Label(new Rect(x,bottom-232,w,125),GemPreview(recipe,chosenStones),partySkin.body);
        bool can=shop.CanEnqueueGemBlueprint(recipe,inventory,out _,out var reason);
        GUI.Label(new Rect(x,bottom-105,w,35),blacksmithNotice??(can?FormatCraftDuration(shop.GetGemBlueprintDurationSeconds(recipe,inventory)):reason),partySkin.strong);
        if(partySkin.Button(new Rect(x,bottom-60,145,38),"返回配方")) gemPicker=null;
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && can && chosenStones.Count==slots.Length;
        if(partySkin.Button(new Rect(left.xMax-228,bottom-60,210,38),"按当前选料合成  +1",true,true) &&
            shop.TryEnqueueGemBlueprint(recipe,inventory,out blacksmithNotice,1,gemPick,chosenStones)) gemPicker=null;
        GUI.enabled=enabled;

        var current=slots[stoneSlot];
        GUI.Label(new Rect(right.x+18,right.y+15,right.width-36,38),current.label+"    ·    基地库存",partySkin.heading);
        var stock=inventory.GetItems().Where(e=>e.item?.definitionId==current.definitionId && GemMix.Valid(e.item)).ToList();
        var view=PartySkin.Inset(right,14);
        view.yMin+=49;
        float width=view.width-20;
        stoneScroll=GUI.BeginScrollView(view,stoneScroll,new Rect(0,0,width,stock.Count*59));
        if(stock.Count==0) GUI.Label(new Rect(10,0,width-20,38),"仓库中没有这种原料。",partySkin.body);
        for(int i=0;i<stock.Count;i++)
        {
            var entry=stock[i];
            int used=chosenStones.IndexOf(entry);
            Rect r=new Rect(0,i*59,width,54);
            if(r.yMax<stoneScroll.y || r.y>stoneScroll.y+view.height) continue;
            partySkin.Tile(r,used>=0,r.Contains(Event.current.mousePosition));
            DrawResource(new Rect(7,r.y+5,44,44),current.definitionId);
            GUI.Label(new Rect(62,r.y+12,width-206,28),StoneStats(entry),partySkin.strong);
            GUI.enabled=enabled && chosenStones.Count==slots.Length && used!=stoneSlot;
            if(partySkin.Button(new Rect(width-133,r.y+10,120,34),used<0?"替换":used==stoneSlot?"当前原料":$"交换第 {used+1} 项"))
            {
                if(used>=0) chosenStones[used]=chosenStones[stoneSlot];
                chosenStones[stoneSlot]=entry;
                blacksmithNotice=null;
            }
            GUI.enabled=enabled;
        }
        GUI.EndScrollView();
    }
}
