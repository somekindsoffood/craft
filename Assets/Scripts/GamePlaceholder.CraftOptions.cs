using UnityEngine;

public sealed partial class GamePlaceholder
{
    private const float RelicChoiceHeight = 44f;
    private readonly int[] relicStock = new int[CraftRelic.MaxTier + 1];
    private readonly int[,] relicVariantStock = new int[CraftRelic.MaxTier + 1, CraftRelic.VariantsPerTier];

    // 整页共享库存数，避免每张图纸都重复扫描仓库。
    private void RefreshRelicStock()
    {
        for (int tier = 1; tier <= CraftRelic.MaxTier; tier++)
        {
            relicStock[tier] = 0;
            for (int i = 0; i < CraftRelic.VariantsPerTier; i++)
            {
                int count = inventory.GetConsumableQuantity(CraftRelic.Id(tier, i));
                relicVariantStock[tier, i] = count;
                relicStock[tier] += count;
            }
        }
    }

    private void DrawCraftOptions(Rect area, string blueprintId)
    {
        var options = blacksmithWorkshop.OptionsFor(blueprintId);
        bool precise = GUI.Toggle(new Rect(area.x, area.y, area.width, 22),
            options.precise, "精密制造 +1  ·  用料 ×1.5  工时 ×2");
        var relic = options.relic;
        GUI.Label(new Rect(area.x, area.y + 21, area.width, 20),
            relic == null ? "圣遗物 · 可选一件" : $"{relic.displayName}  +{options.RelicScore:0.##}  ·  再点同阶取消", smallStyle);
        const int columns = 3;
        float width = (area.width - 8f) / columns;
        bool enabled = GUI.enabled;
        for (int tier = 1; tier <= CraftRelic.MaxTier; tier++)
        {
            var cell = new Rect(area.x + (tier - 1) % columns * (width + 4f),
                area.y + 42 + (tier - 1) / columns * 43, width, 40);
            int held = relicStock[tier];
            bool selected = relic?.tier == tier;
            GUI.enabled = enabled && (held > 0 || selected);
            GUI.DrawTexture(cell, selected ? navigationActiveTexture : navigationTexture);
            GUI.Label(new Rect(cell.x, cell.y, width, 20), $"+{CraftRelic.Score(tier):0.##}", mapLabelStyle);
            GUI.Label(new Rect(cell.x, cell.y + 18, width, 20), $"{tier}阶 ×{held}", mapLabelStyle);
            if (!GUI.Button(cell, GUIContent.none, GUIStyle.none)) continue;
            relic = null;
            if (selected) continue;
            for (int i = 0; i < CraftRelic.VariantsPerTier; i++)
            {
                if (relicVariantStock[tier, i] <= 0) continue;
                relic = CraftRelic.Get(tier, i);
                break;
            }
        }
        GUI.enabled = enabled;

        float top = area.yMax - RelicChoiceHeight;
        if (relic == null)
            GUI.Label(new Rect(area.x, top, area.width, 28), "选中位阶后，可指定消耗的圣遗物", smallStyle);
        else
        {
            for (int i = 0; i < CraftRelic.VariantsPerTier; i++)
            {
                var choice = CraftRelic.Get(relic.tier, i);
                int count = relicVariantStock[relic.tier, i];
                var cell = new Rect(area.x + i * (width + 4f), top, width, 40);
                GUI.enabled = enabled && count > 0;
                GUI.DrawTexture(cell, choice == relic ? navigationActiveTexture : navigationTexture);
                GUI.Label(new Rect(cell.x, top, width, 20), choice.displayName, mapLabelStyle);
                GUI.Label(new Rect(cell.x, top + 18, width, 20), $"{choice.RaceLabel} ×{count}", mapLabelStyle);
                if (GUI.Button(cell, GUIContent.none, GUIStyle.none)) relic = choice;
            }
            GUI.enabled = enabled;
        }
        if (precise != options.precise || relic != options.relic)
            blacksmithWorkshop.SetOptions(blueprintId, new CraftOptions(precise, relic));
    }

    private GameCharacter BlueprintSkills(EquipmentDefinition recipe)
    {
        if (!BlacksmithFunctionRules.TryGetBlueprintFunction(recipe, out var function) ||
            blacksmithWorkshop.GetUnlockedWorkerSlots(function) == 0) return null;
        return settings.IsTestScenario ? selectedCraftsman : blacksmithWorkshop.StationSkills(function);
    }

    private void CraftFromBlueprint(EquipmentDefinition definition, GameCharacter crafter)
    {
        if (!settings.IsTestScenario)
        {
            if (playerTeams.BaseCity == null) craftNotice = "请先设立基地并为铁匠铺分配工匠。";
            else if (BlacksmithFunctionRules.TryGetBlueprintFunction(definition, out var function))
                blacksmithWorkshop.TryEnqueueBlueprint(function, definition, inventory, out craftNotice);
            return;
        }

        // 测试图纸页保留直接结算入口，实际计时可在铁匠铺验证。
        var options = blacksmithWorkshop.OptionsFor(definition.id);
        if (!EquipmentCraftingSystem.TryCraft(definition.id, inventory, crafter,
            blacksmithWorkshop.BlueprintProficiency, out _, out craftNotice, options, craftBlessing)) return;
        blacksmithWorkshop.SetOptions(definition.id, new CraftOptions(options.precise, 0));
        GrantProductionExperience(crafter, ArtisanGrowth.CraftExperience(definition.rank));
    }
}
