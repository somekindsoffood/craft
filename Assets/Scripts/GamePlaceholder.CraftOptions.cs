using UnityEngine;

public sealed partial class GamePlaceholder
{
    private const float CraftOptionsHeight = 78;
    private string relicPickerRecipe;

    private void DrawCraftOptions(Rect area, string blueprintId)
    {
        var options = blacksmithWorkshop.OptionsFor(blueprintId);
        bool precise = GUI.Toggle(new Rect(area.x, area.y, area.width, 22),
            options.precise, "精密制造 +1  ·  用料 ×1.5  工时 ×2", settingsToggleStyle);
        if (precise != options.precise)
            blacksmithWorkshop.SetOptions(blueprintId, new CraftOptions(precise, options.relic));

        var relic = options.relic;
        var slot = new Rect(area.x, area.y + 28, 48, 48);
        var row = new Rect(slot.x, slot.y, area.width, slot.height);
        partySkin.Tile(slot, relic != null, GUI.enabled && row.Contains(Event.current.mousePosition));
        if (relic == null) GUI.Label(slot, "＋", partySkin.strong);
        else partySkin.Relic(PartySkin.Inset(slot, 2), relic);
        GUI.Label(new Rect(slot.xMax + 9, slot.y + 2, area.width - 57, 22),
            relic == null ? "圣遗物" : relic.displayName, labelStyle);
        GUI.Label(new Rect(slot.xMax + 9, slot.y + 24, area.width - 57, 21),
            relic == null ? "点击选择 · 可不使用" : $"{relic.Label}   +{options.RelicScore:0.##}", smallStyle);
        if (GUI.Button(row, GUIContent.none, GUIStyle.none)) relicPickerRecipe = blueprintId;
    }

    private void DrawRelicPicker(Rect panel)
    {
        var options = blacksmithWorkshop.OptionsFor(relicPickerRecipe);
        void Select(CraftRelic relic)
        {
            blacksmithWorkshop.SetOptions(relicPickerRecipe, new CraftOptions(options.precise, relic));
            relicPickerRecipe = null;
        }
        GUI.Label(new Rect(panel.x+22, panel.y+14, panel.width-140, 32), "选择圣遗物", partySkin.heading);
        if (partySkin.Button(new Rect(panel.xMax-100, panel.y+14, 78, 32), "关闭"))
        {
            relicPickerRecipe = null;
            return;
        }
        GUI.Label(new Rect(panel.x+22, panel.y+49, panel.width-44, 24), "选择后将在加入队列时消耗一件。", partySkin.hint);
        int shown = 0;
        float w = (panel.width - 56) / 3;
        for (int tier = 1; tier <= CraftRelic.MaxTier; tier++)
        for (int i = 0; i < CraftRelic.VariantsPerTier; i++)
        {
            var choice = CraftRelic.Get(tier, i);
            int count = inventory.GetConsumableQuantity(choice.id);
            if (count <= 0) continue;
            var cell = new Rect(panel.x+22 + shown%3 * (w+6), panel.y+82 + shown/3 * 62, w, 56);
            shown++;
            partySkin.Tile(cell, choice == options.relic, cell.Contains(Event.current.mousePosition));
            partySkin.Relic(new Rect(cell.x+4, cell.y+4, 48, 48), choice);
            GUI.Label(new Rect(cell.x+56, cell.y+5, w-58, 22), $"{choice.displayName} ×{count}", partySkin.body);
            GUI.Label(new Rect(cell.x+56, cell.y+28, w-58, 22), $"{tier}阶 {choice.RaceLabel}   +{CraftRelic.Score(tier):0.##}", partySkin.hint);
            if (GUI.Button(cell, GUIContent.none, GUIStyle.none)) { Select(choice); return; }
        }
        if (shown == 0) GUI.Label(panel, "仓库中暂无可用的圣遗物", partySkin.strong);
        if (partySkin.Button(new Rect(panel.center.x-74, panel.yMax-53, 148, 36), "不使用圣遗物"))
            Select(null);
    }

    private GameCharacter BlueprintSkills(EquipmentDefinition recipe)
    {
        if (!BlacksmithFunctionRules.TryGetBlueprintFunction(recipe, out var function) ||
            blacksmithWorkshop.GetUnlockedWorkerSlots(function) == 0) return null;
        return settings.IsTestScenario ? selectedCraftsman : blacksmithWorkshop.StationSkills(function);
    }

    private int DrawBatchButtons(Rect single, string label, bool canMake, int available)
    {
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && canMake;
        int quantity = GUI.Button(single, label, buttonStyle) ? 1 : 0;
        if (canMake)
        {
            var ten = new Rect(single.x - 62, single.y, 56, single.height);
            var five = new Rect(single.x - 124, single.y, 56, single.height);
            GUI.enabled = enabled && available >= 5;
            if (partySkin.Button(five, "×5")) quantity = 5;
            GUI.enabled = enabled && available >= 10;
            if (partySkin.Button(ten, "×10")) quantity = 10;
        }
        GUI.enabled = enabled;
        return quantity;
    }

    private void DrawCraftOrders(Rect row, EquipmentDefinition definition, bool learned, GameCharacter skills)
    {
        var options = blacksmithWorkshop.OptionsFor(definition.id);
        int available = BlacksmithWorkshopSystem.GetMaterialCraftableCount(definition, inventory,
            ItemQualityRules.AllMask, blacksmithWorkshop.BlueprintProficiency.GetUpgrades(definition.id), options);
        var button = new Rect(row.x + 124, row.y, Mathf.Min(row.width - 124, 130), row.height);
        int quantity = DrawBatchButtons(button, learned ? "打造装备" : "未学习图纸",
            learned && skills?.CanWork == true, available);
        if (quantity > 0) CraftFromBlueprint(definition, selectedCraftsman, quantity);
    }

    private void CraftFromBlueprint(EquipmentDefinition definition, GameCharacter crafter, int quantity)
    {
        if (!settings.IsTestScenario)
        {
            if (playerTeams.BaseCity == null) craftNotice = "请先设立基地并为铁匠铺分配工匠。";
            else if (BlacksmithFunctionRules.TryGetBlueprintFunction(definition, out var function))
                blacksmithWorkshop.TryEnqueueBlueprint(function, definition, inventory,
                    ItemQualityRules.AllMask, false, out craftNotice, quantity);
            return;
        }

        // 测试图纸页保留直接结算入口，实际计时可在铁匠铺验证。
        var options = blacksmithWorkshop.OptionsFor(definition.id);
        for (int i = 0; i < quantity; i++)
        {
            if (!EquipmentCraftingSystem.TryCraft(definition.id, inventory, crafter,
                blacksmithWorkshop.BlueprintProficiency, out _, out craftNotice, options, craftBlessing)) return;
            GrantProductionExperience(crafter, ArtisanGrowth.CraftExperience(definition.rank));
        }
        blacksmithWorkshop.SetOptions(definition.id, new CraftOptions(options.precise, 0));
        if (quantity > 1) craftNotice = $"已制造 {definition.displayName} ×{quantity}。";
    }
}
