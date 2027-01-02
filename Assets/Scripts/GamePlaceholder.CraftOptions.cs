using UnityEngine;

public sealed partial class GamePlaceholder
{
    private const float CraftOptionsHeight = 78;
    private string relicPickerRecipe;
    private Vector2 relicScroll;

    private static string PrecisionText(CraftOptions opt) =>
        opt.plan?.noPrecision==true ? "当前配置禁用精密制造" :
        opt.plan?.Moon==true ? "精密制造 +1  ·  用料 +20%  产能消耗 +40%" : "精密制造 +1  ·  用料 +50%  产能消耗 +100%";

    private void DrawCraftOptions(Rect area, string blueprintId)
    {
        var options = blacksmithWorkshop.OptionsFor(blueprintId);
        var preciseArea=new Rect(area.x,area.y,area.width,24);
        if(IconToggle(new Rect(area.x,area.y,24,24),options.precise,"精密制造",r=>BenchGlyph(r,6),preciseArea) && (options.precise || options.plan?.noPrecision!=true))
            blacksmithWorkshop.SetOptions(blueprintId, new CraftOptions(!options.precise, options.relic));
        GUI.Label(new Rect(area.x+30,area.y,area.width-30,24),PrecisionText(options),smallStyle);

        var relic = options.relic;
        var slot = new Rect(area.x, area.y + 28, 48, 48);
        var row = new Rect(slot.x, slot.y, area.width, slot.height);
        if(IconToggle(slot,relic!=null,relic?.displayName??"添加圣遗物",r=>{
            if(relic==null) BenchGlyph(r,7);
            else partySkin.Relic(r,relic);
        },row))
        {
            if(options.plan?.noRelic==true) blacksmithWorkshop.SetOptions(blueprintId,new CraftOptions(options.precise,0));
            else { relicScroll=Vector2.zero; relicPickerRecipe=blueprintId; }
        }
        GUI.Label(new Rect(slot.xMax + 9, slot.y + 2, area.width - 57, 22),
            relic == null ? "圣遗物" : relic.displayName, labelStyle);
        GUI.Label(new Rect(slot.xMax + 9, slot.y + 24, area.width - 57, 21),
            options.plan?.noRelic==true ? (relic==null?"当前配置禁用圣遗物":"点击移除圣遗物") : relic == null ? "点击选择 · 可不使用" : $"{relic.Label}   +{options.RelicScore(EquipmentRegistry.Find(blueprintId).rank):0.##}", smallStyle);
    }

    private void DrawRelicPicker(Rect panel)
    {
        var options = blacksmithWorkshop.OptionsFor(relicPickerRecipe);
        int rank = EquipmentRegistry.Find(relicPickerRecipe).rank;
        void Select(CraftRelic relic)
        {
            blacksmithWorkshop.SetOptions(relicPickerRecipe, new CraftOptions(options.precise, relic));
            relicPickerRecipe = null;
        }
        DrawTray(panel,TrayArt.Relics,99,93);
        GUI.Label(new Rect(panel.x+32,panel.y+23,panel.width-135,32),$"选择圣遗物  ·  {rank} 阶装备",partySkin.heading);
        if(CloseWorkshopDialog(new Rect(panel.xMax-71,panel.y+24,42,42)))
        {
            relicPickerRecipe=null;
            return;
        }
        GUI.Label(new Rect(panel.x+32,panel.y+58,panel.width-64,25),
            "每件消耗 1 个。基础 +1，遗物每升一阶 +0.5，装备每升一阶 −0.25，最终加分 0～1.5。",partySkin.hint);
        var choices=inventory.GetItems().FindAll(entry=>CraftRelic.Find(entry.item?.definitionId) is CraftRelic relic &&
            CraftRelic.Score(relic.tier,rank)>0 && inventory.GetConsumableQuantity(relic.id)>0);
        var view=new Rect(panel.x+36,panel.y+116,panel.width-72,panel.height-228);
        var picked=WorkshopGrid(view,choices,ref relicScroll,entry=>entry.item.definitionId==options.relic?.id,
            "仓库中暂无可用的圣遗物",(entry,art,hover)=>
            {
                if(!hover) return;
                var relic=CraftRelic.Find(entry.item.definitionId);
                craftTip=$"{relic.displayName}    ·    {relic.tier}阶 {relic.RaceLabel}\n品质评分 +{CraftRelic.Score(relic.tier,rank):0.##}\n{relic.Effect}";
            },onDesk:WorkshopCards.Desk);
        if(picked!=null) { Select(CraftRelic.Find(picked.item.definitionId)); return; }
        GUI.Label(new Rect(panel.x+32,panel.yMax-77,panel.width-292,45),options.relic?.displayName??"未选择圣遗物",partySkin.section);
        if (partySkin.Button(new Rect(panel.xMax-204,panel.yMax-74,168,42),"不使用圣遗物"))
            Select(null);
    }

    private GameCharacter BlueprintSkills(EquipmentDefinition recipe)
    {
        return BlacksmithFunctionRules.TryGetBlueprintFunction(recipe, out var function)
            ? blacksmithWorkshop.StationSkills(function) : null;
    }

    private static Rect BatchCell(Rect area,int index)
    {
        float width=(area.width-12)/3;
        return new Rect(area.x+index*(width+6),area.y,width,area.height);
    }

    private void DrawCraftOrders(Rect row, EquipmentDefinition definition, bool learned, GameCharacter skills)
    {
        var options = blacksmithWorkshop.OptionsFor(definition.id);
        int available = BlacksmithWorkshopSystem.GetMaterialCraftableCount(definition, inventory,
            ItemQualityRules.AllMask, blacksmithWorkshop.BlueprintProficiency.GetUpgrades(definition.id), options);
        var button = new Rect(row.x, row.y, Mathf.Min(row.width, 260), row.height);
        int quantity = DrawForgeActions(button,learned && skills?.CanWork == true,available);
        if (button.Contains(Event.current.mousePosition)) craftTip=learned ? "打造装备" : "未获得图纸";
        if (quantity > 0) CraftFromBlueprint(definition, quantity);
    }

    private void CraftFromBlueprint(EquipmentDefinition definition, int quantity)
    {
        if (playerTeams.BaseCity == null) craftNotice = "请先设立基地。";
        else if (BlacksmithFunctionRules.TryGetBlueprintFunction(definition, out var function))
            blacksmithWorkshop.TryEnqueueBlueprint(function, definition, inventory,
                ItemQualityRules.AllMask, false, out craftNotice, quantity);
    }
}
