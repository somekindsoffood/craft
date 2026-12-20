using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    // 仅保存绘制数据，不向城镇、营地、传送门或任务系统注册额外实体。
    private List<(Vector2Int tile, string name, Texture2D art, CityBuilding building)> siteSamples;
    private static readonly string[] SiteAreaNames = { "出生区", "草地", "沙漠", "雪地" };
    private const int SiteSpan = WorldGenerationSettings.SiteIslandStep;

    private void PrepareSiteSamples()
    {
        siteSamples = new();
        int slot = 0;
        void Add(string name, Texture2D art, CityBuilding building = null)
        {
            int col = 3 + 2 * (slot % 10);
            int row = 18 - 2 * (slot / 10);
            for (int area = 1; area < SiteAreaNames.Length; area++)
                siteSamples.Add((new Vector2Int(area * SiteSpan + col, row), name, art, building));
            slot++;
        }

        // 排列只取决于地点种类，不随本局随机摆放、刷新或交易内容改变。
        foreach (var kind in AdventureSite.Kinds)
            foreach (var location in adventureSites)
                if (location.site.kind == kind)
                    Add(location.name, siteLayers[kind]);

        foreach (var race in new[] { SettlementRace.Human, SettlementRace.Elf, SettlementRace.Dwarf })
            Add(new WorldLocation { race = race }.RaceLabel + "城市", CityLayer(race));
        foreach (var race in new[] { UnitRace.Human, UnitRace.Elf, UnitRace.Dwarf })
            Add(new CampDefinition { race = race }.RaceLabel + "营地", LocationLayer(WorldLocationType.Camp, (int)race));
        Add("废墟", LocationLayer(WorldLocationType.Ruins));
        Add("要塞", LocationLayer(WorldLocationType.Fortress));
        Add("古代遗址", LocationLayer(WorldLocationType.AncientSite));
        Add("施工工地", BuildingIcon(ConstructionIcon));
        foreach (GatheringResourceType type in System.Enum.GetValues(typeof(GatheringResourceType)))
            Add(GatheringLocationSystem.ResourceLabel(type) + "采集点", LocationLayer(WorldLocationType.Gathering, (int)type));
        foreach (var plan in CityBuildingPlan.All)
            for (int level = 1; level <= plan.names.Length; level++)
            {
                var building = new CityBuilding { kind = plan.kind, level = level };
                Add(building.Name, BuildingIcon(building), building);
            }
    }

    private bool OverSiteSamples(Vector2 mouse, Rect viewport) => siteSamples != null &&
        ScreenToMapPoint(mouse, GetMapRect(viewport)).x >= SiteSpan * ProceduralWorldGenerator.HexHorizontalStep;

    private void DrawSiteSamples(Rect mapRect, Rect viewport, float width, float height, bool overview)
    {
        string tooltip = null;
        Vector2 mouse = Event.current.mousePosition;
        foreach (var sample in siteSamples)
        {
            Vector2 point = TileToMapPoint(sample.tile, mapRect);
            var rect = new Rect(point.x - width * 0.5f, point.y - height * 0.5f, width, height);
            if (!rect.Overlaps(viewport)) continue;
            GUI.DrawTexture(rect, sample.art, ScaleMode.StretchToFill, true);
            if (sample.building != null) DrawBuildingLevel(rect, sample.building);
            if (!overview && InsideSiteTile(mouse - point, mapRect))
                tooltip = SiteAreaNames[sample.tile.x / SiteSpan] + "  ·  " + sample.name;
        }
        if (tooltip == null || MapOverlayOpen || activeBottomTab >= 0) return;
        var label = new Rect(Mathf.Clamp(mouse.x - 125f, 5f, viewport.width - 255f), mouse.y + 18f, 250f, 30f);
        partySkin.Banner(label);
        GUI.Label(label, tooltip, mapLabelStyle);
    }

    private static Rect SiteToolbar(Rect view)
    {
        float left = GetSettingsButtonRect(view).xMax + 10f;
        float right = GetBlessingRect(view).xMin - 8f;
        float y = 50f;
        if (right - left < 224f)
        {
            right = view.xMax - 12f;
            y = GetBlessingRect(view).yMax + 4f;
        }
        float width = Mathf.Min(336f, right - left);
        return new Rect(Mathf.Clamp(view.center.x - width * 0.5f, left, right - width), y, width, 32f);
    }

    private void DrawSiteToolbar(Rect view)
    {
        Rect bar = SiteToolbar(view);
        float step = bar.width / SiteAreaNames.Length;
        float center = ScreenToMapPoint(view.center, GetMapRect(view)).x;
        int current = Mathf.Clamp(Mathf.RoundToInt((center - ProceduralWorldGenerator.HexRadius -
            12 * ProceduralWorldGenerator.HexHorizontalStep) / (SiteSpan * ProceduralWorldGenerator.HexHorizontalStep)),
            0, SiteAreaNames.Length - 1);
        for (int i = 0; i < SiteAreaNames.Length; i++)
        {
            var button = new Rect(bar.x + step * i, bar.y, step - 4f, bar.height);
            if (partySkin.Button(button, SiteAreaNames[i], i == current)) FocusSiteArea(i, view);
        }
    }

    private void FocusSiteArea(int area, Rect view)
    {
        ClearMapSelection();
        if (area == 0)
        {
            zoom = DefaultZoom;
            CenterOnPlayer(view);
            return;
        }
        // 切换时让首尾两排都避开时间栏和底部导航，随后仍可滚轮缩放、右键平移。
        float top = SiteToolbar(view).yMax + 8f;
        float bottom = GetBottomBarRect(view).y;
        float scale = Mathf.Min((view.width - 160f) / 900f, (bottom - top) / 560f);
        zoom = Mathf.Clamp(scale * world.texture.width / (view.width * GetWorldScreenSpan()), MinZoom, MaxZoom);
        pan = Vector2.zero;
        var center = new Vector2(area * SiteSpan + 12, 11.5f);
        Vector2 target = new Vector2(view.width * 0.5f, (top + bottom) * 0.5f);
        pan = ClampPan(target - TileToMapPoint(center, GetMapRect(view)), view);
    }
}

