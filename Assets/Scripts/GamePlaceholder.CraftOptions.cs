using UnityEngine;

public sealed partial class GamePlaceholder
{
    private const float CraftOptionsHeight = 78;
    private string relicPickerRecipe;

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
            else relicPickerRecipe=blueprintId;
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
        GUI.Label(new Rect(panel.x+22, panel.y+14, panel.width-140, 32), $"选择圣遗物  ·  {rank} 阶装备", partySkin.heading);
        if (partySkin.Button(new Rect(panel.xMax-100, panel.y+14, 78, 32), "关闭"))
        {
            relicPickerRecipe = null;
            return;
        }
        GUI.Label(new Rect(panel.x+22, panel.y+49, panel.width-44, 24), "每件消耗 1 个。基础 +1，遗物每升一阶 +0.5，装备每升一阶 −0.25，最终加分 0～1.5。", partySkin.hint);
        int shown = 0;
        float w = (panel.width - 56) / 3;
        for (int tier = 1; tier <= CraftRelic.MaxTier; tier++)
        for (int i = 0; i < CraftRelic.VariantsPerTier; i++)
        {
            var choice = CraftRelic.Get(tier, i);
            int count = inventory.GetConsumableQuantity(choice.id);
            if (count <= 0 || CraftRelic.Score(tier,rank) <= 0) continue;
            var cell = new Rect(panel.x+22 + shown%3 * (w+6), panel.y+82 + shown/3 * 62, w, 56);
            shown++;
            partySkin.Tile(cell, choice == options.relic, cell.Contains(Event.current.mousePosition));
            partySkin.Relic(new Rect(cell.x+4, cell.y+4, 48, 48), choice);
            GUI.Label(new Rect(cell.x+56, cell.y+5, w-58, 22), $"{choice.displayName} ×{count}", partySkin.body);
            GUI.Label(new Rect(cell.x+56, cell.y+28, w-58, 22), $"{tier}阶 {choice.RaceLabel}   +{CraftRelic.Score(tier,rank):0.##}", partySkin.hint);
            if (GUI.Button(cell, GUIContent.none, GUIStyle.none)) { Select(choice); return; }
        }
        if (shown == 0) GUI.Label(panel, "仓库中暂无可用的圣遗物", partySkin.strong);
        if (partySkin.Button(new Rect(panel.center.x-74, panel.yMax-53, 148, 36), "不使用圣遗物"))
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

    private int DrawBatchButtons(Rect area,string label,bool canMake,int available)
    {
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && canMake && available>0;
        int quantity=0;
        if(!canMake && label!="+1") partySkin.Button(area,label);
        else
        {
            if(partySkin.Button(BatchCell(area,0),"+1",true,true)) quantity=1;
            if(partySkin.Button(BatchCell(area,1),"+5",true,true)) quantity=Mathf.Min(5,available);
            if(partySkin.Button(BatchCell(area,2),"+10",true,true)) quantity=Mathf.Min(10,available);
        }
        GUI.enabled=enabled;
        return quantity;
    }

    private void DrawCraftOrders(Rect row, EquipmentDefinition definition, bool learned, GameCharacter skills)
    {
        var options = blacksmithWorkshop.OptionsFor(definition.id);
        int available = BlacksmithWorkshopSystem.GetMaterialCraftableCount(definition, inventory,
            ItemQualityRules.AllMask, blacksmithWorkshop.BlueprintProficiency.GetUpgrades(definition.id), options);
        var button = new Rect(row.x, row.y, Mathf.Min(row.width, 260), row.height);
        int quantity = DrawBatchButtons(button, learned ? "打造装备" : "未获得图纸",
            learned && skills?.CanWork == true, available);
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
