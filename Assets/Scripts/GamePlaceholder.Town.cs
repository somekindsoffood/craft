using UnityEngine;

public sealed partial class GamePlaceholder
{
    private readonly Texture2D[] townPaintings = new Texture2D[3];
    private GUIStyle sceneName;
    private Material sceneOutline;

    private static readonly int[] TownEntrances = { 0, 2, 1, 3, 4, 5 };

    private static void DrawCutout(Rect rect, Texture2D sheet, Rect source)
    {
        if (!sheet) return;
        var uv = new Rect(source.x / sheet.width, 1f - source.yMax / sheet.height,
            source.width / sheet.width, source.height / sheet.height);
        GUI.DrawTextureWithTexCoords(rect, sheet, uv);
    }

    // 非矩形区域只在轮廓内或铭牌上接受按下操作，拖出时仍让 IMGUI 释放按钮。
    private static bool ClickPart(Rect hit, bool hover)
    {
        bool enabled = GUI.enabled;
        if (Event.current.type == EventType.MouseDown && !hover) GUI.enabled = false;
        bool clicked = GUI.Button(hit, GUIContent.none, GUIStyle.none);
        GUI.enabled = enabled;
        return clicked && hover;
    }

    private void DrawBellShadow(Rect rect)
    {
        // 接触阴影紧贴底部，投影随左上方的光源向右延伸。
        void Shadow(float x, float y, float w, float h, Color tint)
        {
            GUI.DrawTexture(new Rect(rect.x + x * rect.width, rect.y + y * rect.height,
                w * rect.width, h * rect.height), navigationGlowTexture,
                ScaleMode.StretchToFill, true, 0, tint, 0, 0);
        }
        Shadow(-.19f, .59f, 1.55f, .56f, new Color(.16f,.10f,.14f,.83f));
        Shadow(-.16f, .76f, 1.24f, .32f, new Color(.11f,.06f,.04f,.94f));
    }

    private void ScenePlaque(Rect rect, string caption, bool hover, int level = 0)
    {
        sceneName ??= new GUIStyle(labelStyle)
        {
            alignment = TextAnchor.MiddleCenter, wordWrap = false, fontStyle = FontStyle.Bold,
            normal = { textColor = new Color32(255, 238, 196, 255) }
        };
        sceneName.fontSize = Mathf.RoundToInt(rect.height * .51f);
        Color edge = hover || level >= 3 ? LitBrass : Brass;
        ShopFill(ShopInset(rect, -1.5f), Walnut, 8);
        ShopFill(rect, edge, 7);
        ShopFill(ShopInset(rect, hover ? 2 : 1.25f), hover ? new Color32(31, 96, 93, 255) :
            new Color32(46, 31, 27, 246), 6);
        float dot = rect.height * .12f;
        for (int i = 0; i < 2; i++)
            ShopFill(new Rect(i == 0 ? rect.x + dot * 2 : rect.xMax - dot * 3,
                rect.center.y - dot * .5f, dot, dot), edge, dot);
        GUI.Label(rect, caption, sceneName);
        for (int i = 0; i < level; i++)
            ShopFill(new Rect(rect.center.x + (i - level * .5f) * 11 + 1, rect.yMax - 3, 9, 4), LitBrass, 2);
    }

    private const int EstatePage = 6, AdventurePage = 7, BattlePage = 8;
    private static readonly PartySkin.Emblem[] TownSymbols =
    {
        PartySkin.Emblem.Banner, PartySkin.Emblem.Forge, PartySkin.Emblem.Book,
        PartySkin.Emblem.Swords, PartySkin.Emblem.Gem, PartySkin.Emblem.Build,
        PartySkin.Emblem.Harvest, PartySkin.Emblem.Orb, PartySkin.Emblem.Shield
    };
    private const float TownRailWidth = 82;
    private int LessonBuilding => LessonTab == BlacksmithShortcut ? 1 : Building;

    private void VisitTownBuilding(int index)
    {
        // 共用城镇入口，切换时清理上一栋建筑的临时选择，保留排队和交易进度。
        aidChoice=null;
        var city = cityInterfaceLocation;
        PrepareCityView(city);
        lordPage = 0;
        oathMessage = null;
        confirmOath = false;
        loanRecipient = null;
        if (index != 1) CraftAudio.Play(index switch
        {
            2 => Cue.Lord, 3 => Cue.Drill, 4 => Cue.Market, _ => Cue.Build
        });
        tradeHallOpen = false;
        shopOverlay = ShopOverlay.None;
        selectedRequest = null;
        selectedMission = null;
        selectedRecruitmentBuildingIndex = -1;
        activeBuildingIndex = index;
        if (index == 1) EnterBlacksmith(false);
    }

    private void DrawTownPage()
    {
        bool rail = visitingBuilding == null &&
            selectedRequest == null && shopOverlay == ShopOverlay.None;
        float scale = Mathf.Min(GameUi.Width / 1280f, GameUi.Height / 720f);
        float top = Mathf.Max(96, 92 * scale);
        int entrances = (DistrictMode ? BuildingNames.Length : 6) - 1;
        // 商店底部保留顾客柜台空间。其余城市页面可利用整条侧栏。
        float bottom = blacksmithInterfaceOpen ? GameUi.Height * .74f : GameUi.Height - 20;
        float step = Mathf.Min(75, (bottom - top - 8) / entrances);
        var strip = new Rect(6, top, TownRailWidth - 10, step * entrances + 8);
        bool enabled = GUI.enabled;
        if (rail && Event.current.isMouse && strip.Contains(Event.current.mousePosition)) GUI.enabled = false;
        if (tradeHallOpen) DrawTradeHall();
        else if (blacksmithInterfaceOpen) DrawBlacksmithInterface();
        else DrawCityInterface();
        GUI.enabled = enabled;
        if (!rail || !cityInterfaceOpen) return;

        // 远程访问基地铁匠铺时仍须抵达城市才能使用其它建筑。
        bool local = IsPlayerAtLocation(cityInterfaceLocation) && !activeTeam.isMoving;
        int current = tradeHallOpen ? -1 : blacksmithInterfaceOpen ? 1 : activeBuildingIndex;
        ShopFill(strip, Walnut, 9);
        for (int i = 1; i <= entrances; i++)
        {
            var cell = new Rect(strip.x + 4, strip.y + 5 + (i-1) * step, strip.width - 8, step - 3);
            bool available = local || i == 1 && cityInterfaceLocation == playerTeams.BaseCity;
            bool hover = cell.Contains(Event.current.mousePosition);
            bool chosen = current == i;
            ShopFill(cell, chosen ? LitBrass : hover && available ? Brass : new Color32(119,86,55,255), 6);
            ShopFill(ShopInset(cell, chosen ? 2 : 1), chosen || hover && available
                ? PartySkin.Teal : new Color32(54,42,34,255), 5);
            float size = Mathf.Min(48, cell.height - 18);
            Color old = GUI.color;
            if (!available) GUI.color = new Color(1,1,1,.48f);
            partySkin.DrawEmblem(new Rect(cell.center.x - size / 2, cell.y + 1, size, size), TownSymbols[i]);
            GUI.Label(new Rect(cell.x, cell.yMax - 19, cell.width, 18), BuildingNames[i], partySkin.level);
            GUI.color = old;
            if (Teaching && LessonBuilding == i && !chosen && available)
                Guide(cell, "点击左侧「" + BuildingNames[i] + "」，直接切换建筑。", 15);
            if (hover && !available)
                ScenePlaque(new Rect(strip.xMax + 6, cell.center.y - 15, 190, 30), "队伍抵达城市后可用", false);
            if (GUI.Button(cell, GUIContent.none, GUIStyle.none) && available && !chosen)
            {
                VisitTownBuilding(i);
                return;
            }
        }
    }

    private void DrawTown(Rect screen)
    {
        var race = cityInterfaceLocation.race;
        var painting = townPaintings[(int)race] ??= Resources.Load<Texture2D>("UI/Town/" + race);
        GUI.DrawTexture(screen, painting, ScaleMode.StretchToFill);
        float scale = Mathf.Min(screen.width / 1280, screen.height / 720);
        bool inside = activeBuildingIndex >= 0;
        int focus = -1;
        var lots = TownLots[(int)race];
        for (int cell = 0; cell < lots.Length && !inside; cell++)
        {
            int index = TownEntrances[cell];
            if (index == 0) continue;
            var part = lots[cell];
            Rect plaque = part.Label(screen, 116 * scale, 30 * scale);
            Rect hit = part.Area(screen);
            hit.yMax = Mathf.Max(hit.yMax, plaque.yMax);
            var mouse = Event.current.mousePosition;
            bool hover = GUI.enabled && (plaque.Contains(mouse) || part.Contains(screen, mouse));
            if (hover)
            {
                focus = index;
                part.Draw(screen, painting, SceneMaterial, true, false);
            }
            ScenePlaque(plaque, BuildingNames[index], hover);
            if (Building == index) Guide(hit, "进入" + BuildingNames[index] + "。");
            if (ClickPart(hit, hover))
            {
                VisitTownBuilding(index);
                return;
            }
        }

        if (inside) ShopFill(screen, new Color(.02f,.05f,.06f,.65f));
        var title = new Rect(18, 12, Mathf.Min(416, screen.width - (inside || cityInterfaceLocation == playerTeams.BaseCity ? 435 : 305)), 70);
        partySkin.Banner(title);
        DrawFactionBanner(new Rect(34, 22, 35, 48), LocationFaction(cityInterfaceLocation));
        GUI.Label(new Rect(82, 16, title.width-74, 31), cityInterfaceLocation.name, partySkin.title);
        GUI.Label(new Rect(82, 49, title.width-74, 24),
            focus >= 0 ? BuildingDescriptions[focus] : $"{cityInterfaceLocation.RaceLabel}  ·  {LocationFaction(cityInterfaceLocation)?.StandingText}  ·  {gold:N0} 金币", partySkin.subtitle);
        Rect baseAction = new Rect(screen.xMax - 268, 20, 118, 40);
        if (playerTeams.BaseCity == null)
        {
            if (GUI.Button(baseAction, "设为基地", mapInfoButtonStyle)) SetBaseHere();
        }
        else if (cityInterfaceLocation == playerTeams.BaseCity)
        {
            if (GUI.Button(new Rect(baseAction.x - (DistrictMode ? 0 : 128),20,118,40), "行会大厅", mapInfoButtonStyle)) OpenGuildHall();
            if (!DistrictMode && GUI.Button(baseAction, "贸易大厅", mapInfoButtonStyle)) OpenTradeHall();
        }
        else if (GUI.Button(baseAction, "行会分会", mapInfoButtonStyle))
        {
            OpenGuildHall();
            SelectOffice(guilds.Lord(LocationFaction(cityInterfaceLocation)) ?? guilds.offices[0],2);
        }
        Rect exit = new Rect(screen.xMax - 140, 20, 118, 40);
        if (Teaching && LessonBuilding < 0) Guide(exit, "离开城市，继续下一步。");
        if (GUI.Button(exit, "离开城市", mapInfoButtonStyle))
        {
            CloseCityInterface();
            return;
        }
        if (!inside) return;

        Rect back = new Rect(screen.xMax - 396, 20, 118, 40);
        if (GUI.Button(back, "返回城镇", mapInfoButtonStyle))
        {
            activeBuildingIndex = -1;
            return;
        }
        DrawBuildingDetail(new Rect(TownRailWidth + 8, 92, screen.width - TownRailWidth - 36, screen.height - 120));
    }
}

