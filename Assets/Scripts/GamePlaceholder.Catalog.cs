using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    // 只读目录从注册表取值，不创建随机装备实例，也不改变图纸学习状态。
    private readonly List<(string title, string detail, object entry)> catalogEntries = new();
    private Vector2 catalogScroll;
    private string catalogQuery = "";
    private int catalogPage = -1;
    private string filteredQuery;

    private void FilterCatalog()
    {
        catalogEntries.Clear();
        catalogPage = encyclopediaConcept;
        filteredQuery = catalogQuery;
        catalogScroll = Vector2.zero;
        string query = catalogQuery.Trim();
        void Add(string title, string detail, object entry)
        {
            if (query.Length == 0 || title.Contains(query) || detail.Contains(query))
                catalogEntries.Add((title, detail, entry));
        }

        switch (catalogPage)
        {
            case 1:
                foreach (var item in EquipmentRegistry.Definitions)
                    Add(item.displayName, $"{item.TypeLabel}   ·   {item.rank} 阶   ·   价值 {item.value:N0}\n基础产能消耗  {FormatCraftDuration(item.craftTimeSeconds)}", item);
                break;
            case 2:
                foreach (var skill in SkillRegistry.Definitions)
                {
                    var node = ProductionSkillTreeRegistry.FindNode(skill.id);
                    string effect = node == null ? skill.unlockDescription : ArtisanGrowth.Effect(skill.id, 1);
                    string category = node?.IsBase == true ? $"{node.tier} 阶基础工艺" : skill.TypeLabel;
                    Add(skill.displayName, string.IsNullOrEmpty(effect) ? category : $"{category}   ·   {effect}", skill);
                }
                break;
            case 3:
                foreach (var plan in CityBuildingPlan.All)
                    if (plan.Available(DistrictMode)) Add(string.Join(" → ", plan.names), BuildingService(plan), new CityBuilding { kind = plan.kind });
                break;
            case 4:
                foreach (UnitRace race in System.Enum.GetValues(typeof(UnitRace)))
                {
                    foreach (var unit in UnitRegistry.Units)
                    {
                        if (unit.race != race) continue;
                        Add(unit.RaceLabel, $"收录 {CountRegisteredUnits(race)} 种单位    查看单位 ›", unit);
                        break;
                    }
                }
                break;
            case 6:
                foreach (var pair in TraitPool.All)
                    Add($"{pair.Key}  ·  {(pair.Key >= TraitId.炉火纯青 ? "工匠" : "英雄 Ⅰ / Ⅱ / Ⅲ")}",
                        pair.Value.Summary, pair.Key);
                break;
            case 5:
                foreach (var item in ItemRegistry.Definitions)
                {
                    if (TreasureChest.IsLegacyChest(item.id)) continue;
                    var relic = CraftRelic.Find(item.id);
                    string detail = relic != null ? $"{relic.Label}\n{relic.Effect}" :
                        $"{item.TypeLabel}   ·   {item.rank} 阶   ·   价值 {item.value:N0}";
                    Add(item.displayName, detail, item);
                }
                break;
        }
    }

    private void DrawCatalogCards(Rect rect)
    {
        partySkin.Panel(rect);
        Rect search = new Rect(rect.xMax - 292, rect.y + 12, 216, 32);
        partySkin.Panel(search, true);
        string query = GUI.TextField(PartySkin.Inset(search, 6), catalogQuery, 36, partySkin.search);
        if (partySkin.Button(new Rect(search.xMax + 6, search.y, 54, 32), "清空")) query = "";
        if (catalogPage != encyclopediaConcept || query != filteredQuery)
        {
            catalogQuery = query;
            FilterCatalog();
        }
        GUI.Label(new Rect(rect.x + 18, rect.y + 12, rect.width - 404, 32),
            $"{EncyclopediaConcepts[catalogPage]}目录    {catalogEntries.Count} 项", partySkin.section);
        GUI.Label(new Rect(search.x - 94, search.y, 94, 32), "关键词搜索", partySkin.center);

        Rect viewport = PartySkin.Inset(rect, 12);
        viewport.yMin += 42;
        if (catalogEntries.Count == 0)
        {
            partySkin.Empty(viewport, "没有符合条件的条目");
            return;
        }
        int columns = Mathf.Max(1, Mathf.FloorToInt((viewport.width - 18) / (catalogPage is 3 or 6 ? 455f : 360f)));
        float width = (viewport.width - 18) / columns;
        const float height = 110;
        Rect content = new Rect(0, 0, viewport.width - 18, Mathf.CeilToInt(catalogEntries.Count / (float)columns) * height);
        catalogScroll = GUI.BeginScrollView(viewport, catalogScroll, content);
        int start = Mathf.Max(0, Mathf.FloorToInt(catalogScroll.y / height) * columns);
        int end = Mathf.Min(catalogEntries.Count, Mathf.CeilToInt((catalogScroll.y + viewport.height) / height) * columns);
        for (int i = start; i < end; i++)
        {
            var (name, detail, entry) = catalogEntries[i];
            Rect card = new Rect(i % columns * width + 3, i / columns * height, width - 6, height - 7);
            partySkin.Tile(card, false, entry is GameUnit && card.Contains(Event.current.mousePosition));
            Rect art = new Rect(card.x + 9, card.center.y - 37, 74, 74);
            switch (entry)
            {
                case TraitId trait:
                    DrawTraitIcon(PartySkin.Inset(art, 5), trait, trait >= TraitId.炉火纯青 ? 0 : 1);
                    break;
                case EquipmentDefinition gear:
                    GUI.DrawTexture(art, GetEquipmentIcon(gear), ScaleMode.ScaleToFit);
                    break;
                case CityBuilding building:
                    GUI.DrawTexture(art, BuildingIcon(building), ScaleMode.ScaleToFit);
                    break;
                case GameSkill skill:
                    var node = ProductionSkillTreeRegistry.FindNode(skill.id);
                    if (node != null) DrawProductionIcon(art, node, 1);
                    else partySkin.Skill(art, skill);
                    break;
                case GameUnit unit:
                    DrawUnitPortrait(PartySkin.Inset(art, 3), unit, "");
                    if (GUI.Button(card, GUIContent.none, GUIStyle.none))
                    {
                        encyclopediaConcept = 0;
                        catalogRaceExpanded = true;
                        SelectCatalogUnit(unit);
                        unitCatalogListScroll = Vector2.zero;
                        foreach (UnitRace race in System.Enum.GetValues(typeof(UnitRace)))
                        {
                            if (race == unit.race) break;
                            if (CountRegisteredUnits(race) > 0) unitCatalogListScroll.y += 42;
                        }
                    }
                    break;
                case ItemDefinition item:
                    if (CraftRelic.Find(item.id) is CraftRelic relic) partySkin.Relic(art, relic);
                    else if (!inventory.TryDrawItemIcon(art, item.id)) partySkin.ItemEmblem(art, item.type);
                    break;
            }
            GUI.Label(new Rect(art.xMax + 10, card.y + 9, card.width - 105, 34), name, partySkin.section);
            GUI.Label(new Rect(art.xMax + 10, card.y + 42, card.width - 105, 52), detail, partySkin.notes);
        }
        GUI.EndScrollView();
    }
}
