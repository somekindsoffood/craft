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

    private readonly GearBrowser catalogEquipmentFilter = new();
    private readonly List<EquipmentDefinition> catalogPlans = new();
    private string catalogEquipmentType;
    private EquipmentDefinition catalogGear;
    private Vector2 catalogGearScroll;

    private void ResetCatalogEquipment()
    {
        catalogEquipmentFilter.Reset();
        catalogEquipmentType = null;
        catalogGear = null;
        catalogGearScroll = catalogScroll = Vector2.zero;
        catalogPage = -1;
    }

    private void FilterCatalogEquipment()
    {
        catalogPage = encyclopediaConcept;
        filteredQuery = catalogQuery;
        catalogScroll = Vector2.zero;
        catalogPlans.Clear();
        string query = catalogQuery.Trim();
        // 成品条件须由同一件库存装备满足，不能拼合多件同款的品质、强化点和镶嵌状态。
        HashSet<string> matchingStock = null;
        if (catalogEquipmentFilter.RequiresStock)
        {
            matchingStock = new HashSet<string>();
            foreach (var stack in inventory.GetItems())
                if (stack.equipment is EquipmentItem item && catalogEquipmentFilter.Matches(item))
                    matchingStock.Add(item.definitionId);
        }
        foreach (var plan in EquipmentRegistry.Definitions)
        {
            if (catalogEquipmentType != null && plan.category != catalogEquipmentType) continue;
            if (matchingStock != null)
            {
                if (!matchingStock.Contains(plan.id)) continue;
            }
            else if (catalogEquipmentFilter.Filtering && !catalogEquipmentFilter.MatchesPlan(
                plan.rank, taskPlans.ContainsKey(plan.id), slot=>FitsPlan(slot,plan))) continue;
            if (query.Length > 0 && !plan.displayName.Contains(query) && !plan.TypeLabel.Contains(query) &&
                !$"{plan.rank} 阶   ·   价值 {plan.value:N0}   ·   基础产能消耗 {FormatCraftDuration(plan.craftTimeSeconds)}".Contains(query) &&
                !KnownTraits(plan.id).Label.Contains(query)) continue;
            catalogPlans.Add(plan);
        }
        catalogPlans.Sort(CompareBlueprints);
        if (catalogGear==null || !catalogPlans.Contains(catalogGear))
        {
            catalogGear=catalogPlans.Count==0 ? null : catalogPlans[0];
            catalogGearScroll=Vector2.zero;
        }
    }

    private string CatalogSearch(Rect search)
    {
        GUI.Label(new Rect(search.x - 94, search.y, 94, 32), "关键词搜索", partySkin.center);
        partySkin.Panel(search, true);
        string query = GUI.TextField(PartySkin.Inset(search, 6), catalogQuery, 36, partySkin.search);
        if (partySkin.Button(new Rect(search.xMax + 6, search.y, 54, 32), "清空")) query = "";
        return query;
    }

    private void DrawEquipmentCatalog(Rect rect)
    {
        var filter = catalogEquipmentFilter;
        if (filter.open)
        {
            partySkin.Panel(rect);
            filter.Draw(rect, partySkin, partySkin.control, catalog:true);
            return;
        }
        string previous = catalogEquipmentType;
        float width = rect.width - 126;
        float height = InventorySystem.EquipmentFilterRows(width)*36+8;
        partySkin.Panel(new Rect(rect.x,rect.y,rect.width,height));
        InventorySystem.DrawEquipmentFilters(rect.x+10,rect.y+4,width,
            ref catalogEquipmentType,EquipmentTypeButton,partySkin);
        if (GUI.Button(new Rect(rect.xMax-112,rect.y+6,102,32),filter.Filtering ? "筛选中 · 规则" : "筛选与规则",partySkin.control))
        {
            GUI.FocusControl(null);
            filter.rosters=playerTeams;
            filter.needed=NeededGear;
            filter.open=true;
            catalogPage=-1;
            return;
        }
        rect.yMin+=height+6;
        var gallery=new Rect(rect.x,rect.y,BlueprintGalleryWidth(rect.width),rect.height);
        partySkin.Panel(gallery);
        catalogQuery=CatalogSearch(new Rect(gallery.xMax-292,gallery.y+5,216,32));
        if (previous!=catalogEquipmentType || catalogPage!=encyclopediaConcept || catalogQuery!=filteredQuery)
            FilterCatalogEquipment();
        string title = filter.RequiresStock ? "匹配库存" : "装备图纸";
        GUI.Label(new Rect(gallery.x+16,gallery.y+9,gallery.width-410,24),
            $"{title}    ·    {catalogPlans.Count} 项",partySkin.section);
        var detail=Rect.MinMaxRect(gallery.xMax+12,rect.y,rect.xMax,rect.yMax);
        partySkin.Panel(detail);
        if (catalogGear==null)
        {
            GUI.Label(gallery,"没有符合条件的装备",partySkin.center);
            partySkin.Empty(PartySkin.Inset(detail,8),"请调整筛选条件或搜索关键词");
            return;
        }
        DrawRecipeCards(gallery,catalogPlans,null,catalog:true);
        DrawEquipmentBlueprintPreview(detail,catalogGear,catalog:true);
    }

    private void DrawCatalogCards(Rect rect)
    {
        partySkin.Panel(rect);
        string query = CatalogSearch(new Rect(rect.xMax - 292, rect.y + 12, 216, 32));
        if (catalogPage != encyclopediaConcept || query != filteredQuery)
        {
            catalogQuery = query;
            FilterCatalog();
        }
        GUI.Label(new Rect(rect.x + 18, rect.y + 12, rect.width - 404, 32),
            $"{EncyclopediaConcepts[catalogPage]}目录    {catalogEntries.Count} 项", partySkin.section);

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
                case CityBuilding building:
                    RegisterArt(art, building);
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
                    else DrawResource(art,item.id);
                    break;
            }
            GUI.Label(new Rect(art.xMax + 10, card.y + 9, card.width - 105, 34), name, partySkin.section);
            GUI.Label(new Rect(art.xMax + 10, card.y + 42, card.width - 105, 52), detail, partySkin.notes);
        }
        GUI.EndScrollView();
    }
}
