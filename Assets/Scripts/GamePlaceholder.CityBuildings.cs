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
        if (building.level > 0 && building.Plan.Artwork is SiteKind source) return SiteArtwork(source);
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
            string name = i == 0 ? "城内招募建筑" : i == 1 ? (DistrictMode ? "地区建筑" : "城外建筑") : "建筑奇观";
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
        string status = DistrictMode ? $"{DistrictStatus(city)}    ·    领主选址，每项工程占一格" : $"繁荣度 {city.prosperity}    城外名额 {CityBuilding.Used(city)} / {CityBuilding.Limit(city)}    每 400 点增加 1 个，军营和奇观不计";
        GUI.Label(new Rect(rect.x + 20, rect.y + 148, rect.width - 40, 24), status, smallStyle);
        var project = city.project;
        if (project == null)
            GUI.Label(new Rect(rect.x + 20, rect.y + 176, rect.width - 40, 36), "由城市领主规划建设，目前没有在办工程", smallStyle);
        else
        {
            RegisterArt(new Rect(rect.x + 20, rect.y + 169, 42, 42), ConstructionIcon);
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
            ResetHallPage(2);
            selectedMission = missionManager.GetAccepted(city).Find(m => m.project == project) ??
                missionManager.GetAvailable(city).Find(m => m.project == project);
            missionNotice = null;
            return true;
        }

        var area = new Rect(rect.x + 20, rect.y + 218, rect.width - 40, rect.height - 238);
        var buildings = city.buildings.FindAll(b => b.Plan.Wonder == wonders);
        float w = area.width - 20;
        const float row = 86;
        int plans = System.Array.FindAll(CityBuildingPlan.All,p=>p.Wonder==wonders && p.Available(DistrictMode)).Length;
        externalScroll = GUI.BeginScrollView(area, externalScroll,
            new Rect(0, 0, w, row * (buildings.Count + plans) + 66));
        float y = 0;
        GUI.Label(new Rect(0, y, w, 25), $"本城已建成  ·  {buildings.Count}", labelStyle);
        y += 32;
        foreach (var b in buildings)
        {
            partySkin.Panel(new Rect(0, y, w, row - 5), true);
            RegisterArt(new Rect(10, y + 8, 62, 62), b);
            GUI.Label(new Rect(84, y + 7, w - 94, 25), $"{b.Name}    ({b.x}, {b.y})    {BuildingStatus(b)}", labelStyle);
            GUI.Label(new Rect(84, y + 37, w - 94, 36), BuildingService(b.Plan,b.level), smallStyle);
            if (DistrictMode && b.kind==CityBuildingKind.SiteMercenaryCamp)
            {
                var unit=MercenaryOffer(b);
                if(unit==null) GUI.Label(new Rect(w-180,y+30,164,30),"本回合已招募",smallStyle);
                else
                {
                    GUI.DrawTexture(new Rect(w-394,y+12,54,54),GetUnitPortrait(unit),ScaleMode.ScaleToFit);
                    GUI.Label(new Rect(w-335,y+22,184,32),$"{unit.rank}阶 {unit.displayName} ×{unit.formationCount}",smallStyle);
                    bool enabled=GUI.enabled;
                    int price=unit.RecruitmentCost*unit.formationCount;
                    GUI.enabled=enabled && gold>=price;
                    if (GUI.Button(new Rect(w-152,y+20,142,39),$"招募 {price:N0} 金币",mapInfoButtonStyle)) notice=HireMercenaries(b);
                    GUI.enabled=enabled;
                }
            }
            if (DistrictMode && b.Plan.Wonder && GUI.Button(new Rect(w-100,y+5,90,30),"查看",mapInfoButtonStyle))
            {
                visitingBuilding=b;
                serviceNotice=null;
                serviceScroll=Vector2.zero;
            }
            y += row;
        }
        GUI.Label(new Rect(0, y, w, 25), wonders ? "全世界奇观  ·  每种仅一座" : "建筑与升级路线", labelStyle);
        y += 32;
        foreach (var plan in CityBuildingPlan.All)
        {
            if (plan.Wonder != wonders || !plan.Available(DistrictMode)) continue;
            string restriction = CityBuilding.Restriction(world, city, plan);
            string rule = restriction ?? (DistrictMode ? $"可建空地 {VacantPlots(city,plan)} 格" : plan.UsesSlot ? "占用 1 个名额" : "不占名额");
            if(DistrictMode && plan.kind==CityBuildingKind.Guild) rule="仅玩家可在领地中修建 · 唯一";
            GUI.Label(new Rect(0, y, w, 24), $"{string.Join(" → ", plan.names)}    ·    {rule}", labelStyle);
            GUI.Label(new Rect(0, y + 25, w, 22), BuildingService(plan), smallStyle);
            GUI.Label(new Rect(0, y + 47, w, 25), $"地形  {plan.TerrainText(DistrictMode)}", smallStyle);
            GUI.DrawTexture(new Rect(0, y + row - 6, w, 1), navigationDividerTexture);
            y += row;
        }
        GUI.EndScrollView();
        return true;
    }

    private string BuildingService(CityBuildingPlan plan,int level=1)
    {
        if(!DistrictMode) return plan.service;
        return plan.kind switch
        {
            CityBuildingKind.Guild => $"玩家唯一 · 基地地下城刷新率 {DungeonChance(level)}%",
            CityBuildingKind.BorderPost => $"第二支巡逻队 {SecondPatrolChance(level)}% · 精英巡逻队 {ElitePatrolChance(level)}%",
            CityBuildingKind.FrontierFort => $"普通营地 +{5*level}、精英营地 +{2*level} 个百分点",
            CityBuildingKind.MerchantFair => $"本地区双方产业主副产量 +{10*level}%",
            CityBuildingKind.GeologyHall => $"新资源点有 {10*level}% 概率提升一级丰度",
            CityBuildingKind.Manor => $"金币维护费降低 {5*level}%",
            CityBuildingKind.Hospice => $"回合恢复 · 英雄 {30+10*level}% · 士兵 {30+5*level}%",
            CityBuildingKind.StarTower or CityBuildingKind.Academy =>
                $"每回合 {ScrollChance(plan.kind,level)}% 获得{ItemRegistry.Find(ScrollFor(plan.kind)).displayName} ×1",
            CityBuildingKind.SiteMercenaryCamp => $"每回合随机佣兵 · 满编的 {20+20*level}–{40+20*level}%",
            CityBuildingKind.Barracks => "本城各兵种每日招募量 +15%",
            CityBuildingKind.SiteWatchtower or CityBuildingKind.SiteBlueprint => "本城未占领资源点上限 +1",
            _ => plan.service
        };
    }

    private string BuildingStatus(CityBuilding b)
    {
        if (b.marker?.construction is CityProject work) return work.Status(WorldDays);
        if (b.Plan.Industry) return $"{b.level} 级    每 {CitySupply.MaterialPeriod} 回合供货";
        if (DistrictMode && (b.Plan.DistrictOnly || b.kind == CityBuildingKind.Barracks)) return "已投用";
        if (b.kind == CityBuildingKind.Barracks)
            return b.garrison == null ? "等待调防" : $"驻军  {b.garrison.displayName} ×{b.garrison.formationCount}";
        if (b.Plan.Wonder) return "全局唯一";
        if (b.Plan.Economy) return $"{b.level} 级    繁荣度 +{b.Plan.Prosperity(b.level)}";
        if (DistrictMode && b.Plan.Production) return $"{b.level} 级    每 {CitySupply.MaterialPeriod} 天补货";
        if (b.Plan.Production) return $"{b.level} 级    每日补货 {b.level * 3} 批";
        return "本城唯一";
    }

    private void DrawBuildingVisit(Rect screen, CityBuilding b)
    {
        float w = Mathf.Min(764, screen.width - 40), h = Mathf.Min(520, screen.height - 40);
        GUI.DrawTexture(screen, settingsOverlayTexture);
        GUI.BeginGroup(new Rect(screen.center.x - w / 2, screen.center.y - h / 2, w, h));
        partySkin.Panel(new Rect(0, 0, w, h));
        RegisterArt(new Rect(24, 18, 78, 78), b);
        DrawMarkerBanner(new Rect(24, 18, 78, 78), LocationFaction(b.marker));
        GUI.Label(new Rect(117, 20, w - 250, 34), b.Name, headingStyle);
        GUI.Label(new Rect(117, 57, w - 140, 26), $"{b.city.name}    ·    {BuildingStatus(b)}", smallStyle);
        bool close = GUI.Button(new Rect(w - 112, 18, 92, 36), "关闭", mapInfoButtonStyle);
        GUI.DrawTexture(new Rect(22, 103, w - 44, 1), navigationDividerTexture);
        GUI.Label(new Rect(26, 115, w - 52, 30), BuildingService(b.Plan,b.level), labelStyle);
        if (b.Plan.Wonder) DrawCityWonder(b, w, h);
        if (b.kind is CityBuildingKind.Furnace or CityBuildingKind.Mirror or CityBuildingKind.Anvil)
            DrawBuildingService(b, w, h);
        else if (b.garrison != null)
            GUI.DrawTexture(new Rect(25, 164, 124, 124), GetUnitPortrait(b.garrison), ScaleMode.ScaleToFit);
        GUI.EndGroup();
        if (close)
        {
            if (DistrictMode) visitingBuilding=null;
            else CloseCityInterface();
        }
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
        Rect view = new Rect(24, 186, w - 48, h - 300);
        serviceScroll = GUI.BeginScrollView(view, serviceScroll, new Rect(0, 0, view.width - 20, options.Count * 68));
        float y = 0;
        bool enabled = GUI.enabled;
        foreach (var item in options)
        {
            DrawGoodsIcon(new Rect(3,y+4,54,54),item);
            GUI.Label(new Rect(66, y + 3, w - 286, 26), item.displayName, labelStyle);
            string detail = furnace ? $"{item.item.rank}阶   普通 ×{item.quantity}" :
                item.equipment != null ? $"{item.equipment.rank}阶   {item.equipment.QualityLabel}   强化点 {item.equipment.processingPoints}" :
                RawGemRules.AttributeText(item.item);
            GUI.Label(new Rect(66, y + 32, w - 286, 24), detail, smallStyle);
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

    }
}
