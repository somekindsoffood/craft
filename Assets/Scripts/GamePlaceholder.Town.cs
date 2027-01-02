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

    private const int EstatePage = 6, AdventurePage = 7, GuildPage = 8;
    private const int CityInfoSlot = 9, TeamInfoSlot = 10;
    private static readonly int[] DistrictRail = { 1, 2, AdventurePage, EstatePage, CityInfoSlot, TeamInfoSlot, 3, 4, GuildPage };
    private static readonly int[] LegacyRail = { 1, 2, CityInfoSlot, TeamInfoSlot, 3, 4, GuildPage };
    private Texture2D guildHallIcon;
    private static readonly PartySkin.Emblem[] TownSymbols =
    {
        PartySkin.Emblem.Banner, PartySkin.Emblem.Forge, PartySkin.Emblem.Book,
        PartySkin.Emblem.Swords, PartySkin.Emblem.Gem, PartySkin.Emblem.Build,
        PartySkin.Emblem.Harvest, PartySkin.Emblem.Shield
    };
    private const float TownRailWidth = 82;
    private bool estateConstruction;
    private int LessonBuilding => LessonTab == BlacksmithShortcut ? 1 : Building;

    private void VisitTownBuilding(int index)
    {
        if(LessonBuildingLocked(index)) return;
        // 共用城镇入口，切换时清理上一栋建筑的临时选择，保留排队和交易进度。
        var city = cityInterfaceLocation;
        CloseLordChoice();
        PrepareCityView(city);
        if (index == 2) ResetHallPage(Teaching && LessonBuilding == 2 ? 2 : lordPage);
        if (index == 2 && DistrictMode && city == playerTeams.BaseCity)
            SyncLordMissions(districtEvents.At(city));
        if (index != 1) CraftAudio.Play(index switch
        {
            2 => Cue.Lord, 3 => Cue.Drill, 4 => Cue.Market, _ => Cue.Build
        });
        tradeHallOpen = false;
        shopOverlay = ShopOverlay.None;
        selectedRequest = null;
        selectedMission = null;
        selectedRecruitmentBuildingIndex = -1;
        trainingUnit = null;
        trainingHero = null;
        recruitQuantity = 1;
        activeBuildingIndex = index;
        if (index == CityInfoSlot) ResetRegister();
        if (index == TeamInfoSlot) SelectRosterTeam(Learning ? playerTeams.Base : activeTeam);
        if (index == 1) EnterBlacksmith(false);
        if (index == EstatePage) ResetHoldingView();
    }

    private float TownRailStep => Mathf.Min(75, Mathf.Floor((GameUi.Height - 32 - (ShowTownTrade ? 37 : 0)) / (TownPages.Length + 2)));
    private int[] TownPages => DistrictMode ? DistrictRail : LegacyRail;
    private bool ShowTownTrade => !DistrictMode && cityInterfaceLocation != null && cityInterfaceLocation == playerTeams.BaseCity;
    private bool ShowTownRail => (activeBuildingIndex!=EstatePage || harvestReceipt==null) && (activeBuildingIndex != TeamInfoSlot || equipmentSlotIndex < 0) && visitingBuilding == null && selectedRequest == null && shopOverlay == ShopOverlay.None &&
        !(tradeHallOpen && guildHall && (guildConfirm!=null || showGuildPrivileges));
    private Rect TownRailCell(int slot) => new Rect(10, 17 + slot * TownRailStep +
        (ShowTownTrade && slot >= TownPages.Length ? 37 : 0), TownRailWidth - 18, TownRailStep - 3);

    private void DrawTownPage()
    {
        bool rail = ShowTownRail;
        var pages = TownPages;
        int count = pages.Length + 2;
        bool trade = ShowTownTrade;
        var strip = new Rect(6, 12, TownRailWidth - 10, TownRailStep * count + 8 + (trade?37:0));
        bool enabled = GUI.enabled;
        if (rail && Event.current.isMouse && strip.Contains(Event.current.mousePosition)) GUI.enabled = false;
        using (EnterTownPage())
        {
            if (cityTool != CityTool.None)
            {
                PartySkin.Fill(new Rect(0,0,TownRailWidth,GameUi.Height),PartySkin.Dark);
                DrawCityTool(new Rect(TownRailWidth,0,GameUi.Width-TownRailWidth,GameUi.Height));
            }
            else if (tradeHallOpen) DrawTradeHall();
            else if (blacksmithInterfaceOpen) DrawBlacksmithInterface();
            else DrawCityInterface();
        }
        GUI.enabled = enabled;
        if (!rail || !cityInterfaceOpen) return;

        // 远程访问基地铁匠铺时仍须抵达城市才能使用其它建筑。
        bool local = IsPlayerAtLocation(cityInterfaceLocation) && !activeTeam.isMoving;
        int current = tradeHallOpen ? (guildHall ? GuildPage : -1) : blacksmithInterfaceOpen ? 1 : activeBuildingIndex;
        ShopFill(strip,Color.Lerp(PartySkin.Dark,Color.black,.47f),9);
        bool home = cityInterfaceLocation == playerTeams.BaseCity;
        for (int slot = 0; slot < count; slot++)
        {
            bool utility = slot >= pages.Length;
            bool library = slot == pages.Length;
            int i = utility ? -1 : pages[slot];
            var cell = TownRailCell(slot);
            bool available = utility || (local || home && (i==1 || i==GuildPage || i==TeamInfoSlot || i==CityInfoSlot)) &&
                (i!=GuildPage || playerTeams.BaseCity!=null);
            bool locked=!utility && LessonBuildingLocked(i);
            available &= !locked;
            bool hover = cell.Contains(Event.current.mousePosition);
            bool chosen = utility ? library && cityTool == CityTool.Encyclopedia :
                cityTool == CityTool.None && current == i;
            ShopFill(cell,chosen ? PartySkin.Gold : hover && available ? PartySkin.Rule : Color.Lerp(PartySkin.Rule,PartySkin.Dark,.49f),6);
            ShopFill(ShopInset(cell, chosen ? 2 : 1), chosen || hover && available
                ? PartySkin.Teal : Color.Lerp(PartySkin.Dark,Color.black,.28f),5);
            float size = Mathf.Min(48, cell.height - 20);
            Color old = GUI.color;
            if (!available) GUI.color = new Color(1,1,1,.48f);
            var art=new Rect(cell.center.x-size/2,cell.y+1,size,size);
            if (utility) AtelierGlyph(art, library ? AtelierIcon.Library : AtelierIcon.System);
            else if (i == CityInfoSlot || i == TeamInfoSlot) HallGlyph(art, i == CityInfoSlot ? Seal.City : Seal.Team);
            else if(i==GuildPage)
            {
                guildHallIcon ??= Resources.Load<Texture2D>("UI/Town/GuildHall");
                GUI.DrawTexture(art,guildHallIcon,ScaleMode.ScaleToFit);
            }
            else partySkin.DrawEmblem(art,TownSymbols[i]);
            string caption=utility ? (library ? "百科" : "系统") : i==CityInfoSlot ? "城市" : i==TeamInfoSlot ? "队伍" : i==GuildPage ? (home?"行会大厅":"行会分会") : BuildingNames[i];
            GUI.Label(new Rect(cell.x, cell.yMax - 19, cell.width, 18), caption, partySkin.level);
            GUI.color = old;
            if(locked) LessonLock(art);
            if(!utility && i==1) Mark(Hint.Home,cell);
            if(!utility && i==TeamInfoSlot && available) Mark(Hint.Team,cell);
            if(!utility && i==AdventurePage && available) Mark(Hint.District,cell);
            if(!utility && i==4 && available) Mark(Hint.Market,cell);
            if(!utility && i==2 && available) Mark(Hint.Hall,cell);
            if (!utility && Teaching && LessonBuilding == i && current != i && available)
                Guide(cell, "点击左侧「" + caption + "」，直接切换建筑。", 15);
            if (hover && !available)
                ScenePlaque(new Rect(strip.xMax + 6, cell.center.y - 15, 190, 30), locked?"完成引导后开放":"队伍抵达城市后可用", false);
            if (GUI.Button(cell, GUIContent.none, GUIStyle.none) && available && !chosen)
            {
                if (utility)
                {
                    if (library) OpenCityTool(CityTool.Encyclopedia);
                    else OpenGameSettings();
                    return;
                }
                CloseCityTool();
                if(i==GuildPage)
                {
                    OpenGuildHall();
                    if(!home) VisitGuildCounter(guilds.Lord(LocationFaction(cityInterfaceLocation)) ?? guilds.offices[0]);
                }
                else VisitTownBuilding(i);
                return;
            }
        }
        if (trade && partySkin.Button(new Rect(strip.x+4,strip.y+5+pages.Length*TownRailStep,strip.width-8,33),"贸易"))
        {
            CloseCityTool();
            if(!tradeHallOpen || guildHall) OpenTradeHall();
        }
    }

    private void DrawTown(Rect screen)
    {
        var race = cityInterfaceLocation.race;
        var painting = townPaintings[(int)race] ??= Resources.Load<Texture2D>("UI/Town/" + race);
        GUI.DrawTexture(screen, painting, ScaleMode.StretchToFill);
        float scale = Mathf.Min(screen.width / 1280, screen.height / 720);
        bool inside = activeBuildingIndex >= 0;
        var lots = TownLots[(int)race];
        for (int cell = 0; cell < lots.Length && !inside; cell++)
        {
            int index = TownEntrances[cell];
            if (index == 0 || DistrictMode && index == 5) continue;
            var part = lots[cell];
            Rect plaque = part.Label(screen, 116 * scale, 30 * scale);
            Rect hit = part.Area(screen);
            hit.yMax = Mathf.Max(hit.yMax, plaque.yMax);
            var mouse = Event.current.mousePosition;
            bool hover = GUI.enabled && (plaque.Contains(mouse) || part.Contains(screen, mouse));
            if (hover)
            {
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
        if (!inside)
        {
            if(playerTeams.BaseCity==null && WorkshopChoice(new Rect(screen.center.x-73,screen.yMax-68,146,42),
                "设为基地")) SetBaseHere();
            return;
        }
        DrawBuildingDetail(new Rect(TownRailWidth+8,12,screen.width-TownRailWidth-26,screen.height-24));
    }
}

