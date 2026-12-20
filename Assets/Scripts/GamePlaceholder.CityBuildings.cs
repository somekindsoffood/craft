using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private int constructionTab;
    private Vector2 externalScroll, serviceScroll;
    private CityBuilding visitingBuilding;
    private string serviceNotice;
    private readonly Dictionary<(CityBuildingKind, int), Texture2D> cityBuildingIcons = new();
    private static readonly CityBuilding ConstructionIcon = new() { level = 0 };

    private Texture2D BuildingIcon(CityBuilding building)
    {
        if (building.marker?.construction != null || building.level == 0) building = ConstructionIcon;
        var art = LocationLayer(WorldLocationType.CityBuilding, building.level == 0 ? -1 : (int)building.kind);
        if (art != null) return art;
        var key = (building.kind, building.level);
        if (!cityBuildingIcons.TryGetValue(key, out var icon))
        {
            icon = new Texture2D(48, 48, TextureFormat.RGBA32, true)
            {
                name = building.level == 0 ? "施工工地" : building.Name,
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            icon.SetPixels32(SiteIcons.Pixels(default, building.Plan, building.level));
            icon.Apply(true, true);
            cityBuildingIcons.Add(key, icon);
        }
        return icon;
    }

    private bool DrawConstructionTabs(Rect rect)
    {
        float width = (rect.width - 52f) / 3f;
        for (int i = 0; i < 3; i++)
        {
            string name = i == 0 ? "城内招募建筑" : i == 1 ? "城外建筑" : "建筑奇观";
            Rect tab = new(rect.x + 20f + i * (width + 6f), rect.y + 104f, width, 35f);
            if (DrawCatalogSelection(tab, name, constructionTab == i, true) && constructionTab != i)
            {
                constructionTab = i;
                externalScroll = Vector2.zero;
            }
        }
        if (constructionTab == 0) return false;

        var city = cityInterfaceLocation;
        bool wonders = constructionTab == 2;
        string status = $"繁荣度 {city.prosperity}    城外名额 {CityBuilding.Used(city)} / {CityBuilding.Limit(city)}    每 400 点增加 1 个，军营和奇观不计";
        GUI.Label(new Rect(rect.x + 20, rect.y + 148, rect.width - 40, 24), status, smallStyle);
        var project = city.project;
        if (project == null)
            GUI.Label(new Rect(rect.x + 20, rect.y + 176, rect.width - 40, 36), "由城市领主规划建设，目前没有在办工程", smallStyle);
        else
        {
            GUI.DrawTexture(new Rect(rect.x + 20, rect.y + 169, 42, 42), BuildingIcon(ConstructionIcon));
            GUI.Label(new Rect(rect.x + 68, rect.y + 170, rect.width - 242, 24),
                $"{project.Title}  ({project.x}, {project.y})  ·  {project.Status(WorldDays)}", smallStyle);
            if (project.Building)
                DrawProgressBar(new Rect(rect.x + 68, rect.y + 199, rect.width - 246, 6), project.Progress(WorldDays));
            else
                GUI.Label(new Rect(rect.x + 68, rect.y + 193, rect.width - 242, 22), project.Requirements, smallStyle);
        }
        if (project != null && (project.accepted || !project.Building && project.deadline >= BuildingDay) &&
            GUI.Button(new Rect(rect.xMax - 166, rect.y + 174, 146, 32), "前往领主大厅", mapInfoButtonStyle))
        {
            activeBuildingIndex = 2;
            selectedMission = missionManager.GetAccepted(city).Find(m => m.project == project) ??
                missionManager.GetAvailable(city).Find(m => m.project == project);
            missionNotice = null;
            return true;
        }

        var area = new Rect(rect.x + 20, rect.y + 218, rect.width - 40, rect.height - 238);
        var buildings = city.buildings.FindAll(b => b.Plan.Wonder == wonders);
        float w = area.width - 20;
        const float row = 86;
        int plans = wonders ? 6 : 10;
        externalScroll = GUI.BeginScrollView(area, externalScroll,
            new Rect(0, 0, w, row * (buildings.Count + plans) + 66));
        float y = 0;
        GUI.Label(new Rect(0, y, w, 25), $"本城已建成  ·  {buildings.Count}", labelStyle);
        y += 32;
        foreach (var b in buildings)
        {
            partySkin.Panel(new Rect(0, y, w, row - 5), true);
            GUI.DrawTexture(new Rect(10, y + 8, 62, 62), BuildingIcon(b));
            GUI.Label(new Rect(84, y + 7, w - 94, 25), $"{b.Name}    ({b.x}, {b.y})    {BuildingStatus(b)}", labelStyle);
            GUI.Label(new Rect(84, y + 37, w - 94, 36), b.Plan.service, smallStyle);
            y += row;
        }
        GUI.Label(new Rect(0, y, w, 25), wonders ? "全世界奇观  ·  每种仅一座" : "建筑与升级路线", labelStyle);
        y += 32;
        foreach (var plan in CityBuildingPlan.All)
        {
            if (plan.Wonder != wonders) continue;
            string restriction = CityBuilding.Restriction(world, city, plan);
            string rule = restriction ?? (plan.UsesSlot ? "占用 1 个名额" : "不占名额");
            GUI.Label(new Rect(0, y, w, 24), $"{string.Join(" → ", plan.names)}    ·    {rule}", labelStyle);
            GUI.Label(new Rect(0, y + 25, w, 22), plan.service, smallStyle);
            GUI.Label(new Rect(0, y + 47, w, 25), $"地形  {plan.TerrainLabel}", smallStyle);
            GUI.DrawTexture(new Rect(0, y + row - 6, w, 1), navigationDividerTexture);
            y += row;
        }
        GUI.EndScrollView();
        return true;
    }

    private string BuildingStatus(CityBuilding b)
    {
        if (b.marker?.construction is CityProject work) return work.Status(WorldDays);
        if (b.kind == CityBuildingKind.Barracks)
            return b.garrison == null ? "等待调防" : $"驻军  {b.garrison.displayName} ×{b.garrison.formationCount}";
        if (b.Plan.Wonder) return "全局唯一";
        if (b.Plan.Economy) return $"{b.level} 级    繁荣度 +{b.Plan.Prosperity(b.level)}";
        if (b.Plan.Production) return $"{b.level} 级    每日补货 {b.level * 3} 批";
        return "本城唯一";
    }

    private void DrawBuildingVisit(Rect screen, CityBuilding b)
    {
        float w = Mathf.Min(764, screen.width - 40), h = Mathf.Min(520, screen.height - 40);
        GUI.DrawTexture(screen, settingsOverlayTexture);
        GUI.BeginGroup(new Rect(screen.center.x - w / 2, screen.center.y - h / 2, w, h));
        partySkin.Panel(new Rect(0, 0, w, h));
        GUI.DrawTexture(new Rect(24, 18, 78, 78), BuildingIcon(b));
        DrawMarkerBanner(new Rect(24, 18, 78, 78), LocationFaction(b.marker));
        GUI.Label(new Rect(117, 20, w - 250, 34), b.Name, headingStyle);
        GUI.Label(new Rect(117, 57, w - 140, 26), $"{b.city.name}    ·    {BuildingStatus(b)}", smallStyle);
        bool close = GUI.Button(new Rect(w - 112, 18, 92, 36), "关闭", mapInfoButtonStyle);
        GUI.DrawTexture(new Rect(22, 103, w - 44, 1), navigationDividerTexture);
        GUI.Label(new Rect(26, 115, w - 52, 30), b.Plan.service, labelStyle);
        if (b.kind is CityBuildingKind.Arena or CityBuildingKind.Auction)
            GUI.Label(new Rect(26, 167, w - 52, 36), "场馆已建成，活动暂未开放。", smallStyle);
        else if (b.kind is CityBuildingKind.Furnace or CityBuildingKind.Mirror or CityBuildingKind.Anvil)
            DrawBuildingService(b, w, h);
        else if (b.garrison != null)
            GUI.DrawTexture(new Rect(25, 164, 124, 124), GetUnitPortrait(b.garrison), ScaleMode.ScaleToFit);
        GUI.EndGroup();
        if (close) CloseCityInterface();
    }

    private void DrawBuildingService(CityBuilding b, float w, float h)
    {
        bool furnace = b.kind == CityBuildingKind.Furnace;
        bool ready = !furnace || BuildingDay >= b.nextDay;
        string hint = !ready ? $"再过 {b.nextDay - BuildingDay} 天可用" :
            furnace ? $"每 {CityWonderService.FurnaceInterval} 天一次，一批最多 {CityWonderService.FurnaceBatch} 个" :
            b.kind == CityBuildingKind.Mirror ? "每项属性上限 300" : "强化后可在铁匠铺使用";
        GUI.Label(new Rect(26, 148, w - 52, 27), $"{activeTeam.Name}背包    ·    {hint}", smallStyle);
        var options = TeamBag.GetItems().FindAll(item => CityWonderService.Eligible(b, item));
        if (options.Count == 0) GUI.Label(new Rect(26, 200, w - 52, 30), "当前队伍没有符合条件的物品。", smallStyle);
        Rect view = new Rect(24, 186, w - 48, h - 246);
        serviceScroll = GUI.BeginScrollView(view, serviceScroll, new Rect(0, 0, view.width - 20, options.Count * 68));
        float y = 0;
        bool enabled = GUI.enabled;
        foreach (var item in options)
        {
            GUI.Label(new Rect(6, y + 3, w - 220, 26), item.displayName, labelStyle);
            string detail = furnace ? $"{item.item.rank}阶   普通 ×{item.quantity}" :
                item.equipment != null ? $"{item.equipment.rank}阶   {item.equipment.QualityLabel}   强化点 {item.equipment.processingPoints}" :
                RawGemRules.AttributeText(item.item);
            GUI.Label(new Rect(6, y + 32, w - 220, 24), detail, smallStyle);
            GUI.enabled = enabled && ready;
            string action = furnace ? $"精炼 ×{Mathf.Min(CityWonderService.FurnaceBatch, item.quantity)}" :
                item.equipment != null ? "增加强化点" : "照鉴原石";
            if (GUI.Button(new Rect(view.width - 155, y + 9, 130, 40), action, mapInfoButtonStyle))
            {
                serviceNotice = CityWonderService.Apply(b, BuildingDay, TeamBag, item, gatheringRandom);
                SavePlayerTeams();
            }
            GUI.enabled = enabled;
            GUI.DrawTexture(new Rect(0, y + 64, view.width - 20, 1), navigationDividerTexture);
            y += 68;
        }
        GUI.EndScrollView();
        GUI.Label(new Rect(26, h - 48, w - 52, 32), serviceNotice ?? "", labelStyle);
    }
}
