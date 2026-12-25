using UnityEngine;

public sealed partial class GamePlaceholder
{
    private enum ShopOverlay { None, Progress, Orders, Collection }

    private Texture2D workshopInterior, counterArt, bellArt;
    private Texture2D stationArt, masterArt, stationBackArt, masterBackArt;
    private ShopOverlay shopOverlay;
    private Visitor selectedRequest;
    private bool autoSell; // 仅兼容旧存档
    private GUIStyle shopNameStyle, shopCaptionStyle;
    private string shopNotice;
    private float shopNoticeUntil;
    private bool shopFromShortcut;

    private void OpenBaseBlacksmith()
    {
        WorldLocation city = playerTeams.BaseCity ??
            world.locations.Find(location => location.IsSettlement && IsPlayerAtLocation(location));
        if (city == null)
        {
            notice = "尚未设置基地。请先让队伍进入城市，点击「设为基地」。";
            return;
        }
        PrepareCityView(city);
        EnterBlacksmith(true);
    }

    private void EnterBlacksmith(bool fromShortcut)
    {
        CraftAudio.Play(Cue.Forge);
        shopFromShortcut = fromShortcut;
        shopOverlay = ShopOverlay.None;
        selectedRequest = null;
        selectedBlacksmithFunction = -1;
        blacksmithInterfaceOpen = true;
    }

    // 科技页共用地图的底部导航。只有直接关闭时才返回原店铺。
    private WorldLocation researchShop;
    private bool researchShopShortcut;

    private void OpenWorkshopResearch()
    {
        var origin = cityInterfaceLocation;
        bool shortcut = shopFromShortcut;
        CloseCityInterface();
        SetActiveBottomTab(TechnologyTab);
        researchShop = origin;
        researchShopShortcut = shortcut;
        technologyGroup = 1;
        counterResearch = false;
        technologyScroll = Vector2.zero;
    }

    private void LeaveBlacksmith()
    {
        // 快捷入口只访问铁匠铺，关闭时不能从异地进入基地的市场等建筑。
        if (shopFromShortcut)
        {
            CloseCityInterface();
            return;
        }
        blacksmithInterfaceOpen = false;
        selectedBlacksmithFunction = -1;
        activeBuildingIndex = -1;
    }

    private void SetBaseHere()
    {
        bool firstBase = playerTeams.Base == null;
        if (!playerTeams.SetBaseCity(cityInterfaceLocation, TileCenter(cityInterfaceLocation.tile))) return;
        playerTeams.Base.Bag = inventory;
        foreach (var team in playerTeams.Teams)
            if (!team.IsBase && playerTeams.AtBase(team)) team.Bag.DepositAll(inventory);
        if (firstBase && lowerTeam == null) lowerTeam = playerTeams.Base;
        SavePlayerTeams();
        shopNotice = $"基地已设在{cityInterfaceLocation.name}";
        shopNoticeUntil = Time.unscaledTime + 4f;
    }

    private static readonly Color32 Brass = new(207, 155, 78, 255);
    private static readonly Color32 LitBrass = new(255, 222, 143, 255);
    private static readonly Color32 Walnut = new(40, 22, 14, 235);

    private void DrawBlacksmithShop(Rect screen)
    {
        if (screen.width <= 0 || screen.height <= 0) return;
        if (selectedRequest != null && !visitors.Waiting(selectedRequest) && !visitors.accepted.Contains(selectedRequest))
            selectedRequest = null;
        workshopInterior ??= Resources.Load<Texture2D>("UI/Town/shopBG");
        shopNameStyle ??= new GUIStyle(labelStyle)
        {
            fontSize = 17, alignment = TextAnchor.MiddleCenter, wordWrap = false,
            normal = { textColor = new Color32(255, 234, 193, 255) }
        };
        shopCaptionStyle ??= new GUIStyle(shopNameStyle) { fontSize = 13, clipping = TextClipping.Clip };
        float scale = Mathf.Min(screen.width / 1280f, screen.height / 720f);
        Rect view = new Rect(Vector2.zero, screen.size / scale);
        Matrix4x4 previous = GUI.matrix;
        bool enabled = GUI.enabled;
        GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), Vector2.zero);
        try
        {
            GUI.enabled = enabled && shopOverlay == ShopOverlay.None && selectedRequest == null;
            DrawWorkshopInterior(view);
            GUI.enabled = enabled;
            if (shopOverlay != ShopOverlay.None || selectedRequest != null)
                ShopFill(view, new Color(0f, 0f, 0f, 0.62f));
            if (shopOverlay == ShopOverlay.Progress)
            {
                Rect panel = new Rect(view.center.x - 550f, view.center.y - 227f, 1100f, 454f);
                DrawBlacksmithProgressOverview(panel);
                if (PageCloseButton(panel)) shopOverlay = ShopOverlay.None;
            }
            else if (shopOverlay == ShopOverlay.Collection)
            {
                var panel = new Rect(view.center.x - 600, view.center.y - 334, 1200, 668);
                if (!DrawEquipmentCollection(panel)) shopOverlay = ShopOverlay.None;
            }
            else if (selectedRequest != null) DrawVisit(view,selectedRequest);
            else if (shopOverlay == ShopOverlay.Orders) DrawVisitBook(view);
        }
        finally
        {
            GUI.enabled = enabled;
            GUI.matrix = previous;
        }
    }

    private static void ShopFill(Rect rect, Color color, float radius = 0f)
    {
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
            color, 0f, radius);
    }

    private static Rect ShopInset(Rect rect, float inset) =>
        new Rect(rect.x + inset, rect.y + inset, rect.width - 2f * inset, rect.height - 2f * inset);

    private void DrawWorkshopInterior(Rect view)
    {
        GUI.DrawTexture(view, workshopInterior, ScaleMode.StretchToFill);

        bool atBase = cityInterfaceLocation == playerTeams.BaseCity;
        if (atBase) DrawWorkstations(view);

        partySkin.Banner(new Rect(20, 12, 434, 72));
        GUI.Label(new Rect(32f, 17f, 150f, 36f), "铁匠铺", partySkin.title);
        if (!atBase)
        {
            DrawBaseChoice(view);
            return;
        }
        DrawCraftBlessing(new Rect(184f, 17f, 265f, 32f));
        if (GUI.Button(new Rect(464, 17, 112, 32), "收藏室", mapInfoButtonStyle))
            shopOverlay = ShopOverlay.Collection;
        if (!DistrictMode && GUI.Button(new Rect(590, 17, 122, 32), "贸易大厅", mapInfoButtonStyle)) OpenTradeHall();
        if (GUI.Button(new Rect(726, 17, 122, 32), "行会大厅", mapInfoButtonStyle)) OpenGuildHall();
        if (GUI.Button(new Rect(862, 17, 122, 32), "工艺科技", mapInfoButtonStyle))
        {
            OpenWorkshopResearch();
            return;
        }
        GUI.Label(new Rect(34f, 54f, 275f, 24f), $"基地 · {cityInterfaceLocation.name}", partySkin.subtitle);
        if (Teaching && LessonTab != BlacksmithShortcut) Guide(new Rect(view.xMax-112,12,92,32),"离开铁匠铺。");
        if (Step == Lesson.Sell && !NeedsListing) Guide(default,"请在柜台等待顾客到访，肖像出现后点击查看出价。",2);
        if (PageCloseButton(view))
        {
            LeaveBlacksmith();
            return;
        }

        DrawSalesCounter(view);
    }

    private void DrawBaseChoice(Rect view)
    {
        ShopFill(view, new Color(0f, 0f, 0f, 0.48f));
        Rect panel = new Rect(view.center.x - 280f, view.center.y - 124f, 560f, 248f);
        partySkin.Panel(panel);
        if (PageCloseButton(panel))
        {
            LeaveBlacksmith();
            return;
        }
        bool moving = playerTeams.BaseCity != null;
        GUI.Label(new Rect(panel.x + 26f, panel.y + 16f, 380f, 34f),
            moving ? "搬迁基地" : "选择基地", headingStyle);
        string city = cityInterfaceLocation.name;
        GUI.Label(new Rect(panel.x + 26f, panel.y + 68f, 508f, 36f),
            moving ? $"{playerTeams.BaseCity.name}   →   {city}" : $"将{city}设为基地？", partySkin.strong);
        GUI.Label(new Rect(panel.x + 26f, panel.y + 110f, 508f, 40f),
            moving ? "铁匠铺随基地搬迁，保留工艺进度、到访顾客和已接委托。"
                   : "设为基地后，可从地图左下角随时进入这间铁匠铺。", labelStyle);
        if (GUI.Button(new Rect(panel.center.x - 100f, panel.yMax - 72f, 200f, 44f),
            moving ? "搬迁至此" : "设为基地", mapInfoButtonStyle)) SetBaseHere();
    }

    private void DrawWorkstations(Rect view)
    {
        int hovered = HoveredWorkstation(view);
        for (int i = 0; i < Workstations[0].Length; i++)
        {
            var function = (BlacksmithFunction)i;
            int level = 1 + blacksmithWorkshop.TechnologyTree[GlobalTechnology.Station(function)];
            DrawWorkstation(view, function, level, hovered == i);
        }
    }

    private static Rect StationCanvas(Rect view, BlacksmithFunction function)
    {
        // 以书页上缘为中心等比缩小魔法台，给柜台和铃铛留出空隙。
        if (function != BlacksmithFunction.Enchanting) return view;
        const float scale = .78f;
        Vector2 anchor = new(view.width * .504f, view.height * .545f);
        return new Rect(view.position + anchor * (1 - scale), view.size * scale);
    }

    private int HoveredWorkstation(Rect view)
    {
        // 由近到远命中一次，科学台挡住炉座时只响应科学台。
        if (!GUI.enabled) return -1;
        Vector2 mouse = Event.current.mousePosition;
        for (int i = Workstations[0].Length - 1; i >= 0; i--)
        {
            var function = (BlacksmithFunction)i;
            int level = 1 + blacksmithWorkshop.TechnologyTree[GlobalTechnology.Station(function)];
            var part = Workstations[level >= 2 ? 1 : 0][i];
            var canvas = StationCanvas(view, function);
            if (part.Label(canvas, 108, 31).Contains(mouse) || part.Contains(canvas, mouse)) return i;
        }
        return -1;
    }

    private Texture2D StationPainting(BlacksmithFunction function, bool upgraded)
    {
        // 后排使用没有前排遮挡的底稿，各自升级时不夹带相邻工位。
        if (function is BlacksmithFunction.Forging or BlacksmithFunction.Crafting or BlacksmithFunction.Processing)
            return upgraded
                ? (masterBackArt ??= Resources.Load<Texture2D>("UI/Town/MasterBack"))
                : (stationBackArt ??= Resources.Load<Texture2D>("UI/Town/StationsBack"));
        return upgraded
            ? (masterArt ??= Resources.Load<Texture2D>("UI/Town/Master"))
            : (stationArt ??= Resources.Load<Texture2D>("UI/Town/Stations"));
    }

    private void DrawWorkstation(Rect view, BlacksmithFunction function, int level, bool hover)
    {
        var queue = blacksmithWorkshop.GetQueue(function);
        string name = BlacksmithFunctionRules.Label(function);
        bool upgraded = level >= 2;
        var part = Workstations[upgraded ? 1 : 0][(int)function];
        Rect canvas = StationCanvas(view, function);
        Rect hit = part.Area(canvas);
        Rect plaque = part.Label(canvas, 108, 31);
        Rect button = Rect.MinMaxRect(Mathf.Min(hit.xMin, plaque.xMin), Mathf.Min(hit.yMin, plaque.yMin),
            Mathf.Max(hit.xMax, plaque.xMax), Mathf.Max(hit.yMax, plaque.yMax));
        if (Event.current.type == EventType.Repaint)
        {
            // 地面投影单独绘制，不扩大交互轮廓，也不会从原画中带出其他物件。
            var shadow = new Rect(hit.xMin - hit.width * .12f, hit.yMax - hit.width * .28f,
                hit.width * 1.65f, hit.width * .4f);
            GUI.DrawTexture(shadow, navigationGlowTexture, ScaleMode.StretchToFill, true, 0,
                new Color(.14f, .08f, .13f, .8f), 0, 0);
            part.Draw(canvas, StationPainting(function, upgraded), SceneMaterial, hover, true);
        }
        if (hover && !Teaching)
        {
            string workers = BuildBlacksmithWorkerNames(blacksmithWorkshop.GetWorkers(function));
            Rect hint = new Rect(view.center.x - 330, 90, 660, 28);
            partySkin.Banner(ShopInset(hint, -4));
            GUI.Label(hint, $"{name}  ·  日产能 {blacksmithWorkshop.DailyCapacity(function)}    待产 {blacksmithWorkshop.WorkRemaining(function):0.#}    工匠 {workers}", shopNameStyle);
        }
        ScenePlaque(plaque, queue.Count == 0 ? name : $"{name}  ×{queue.Count}", hover, level);
        var badge=new Rect(plaque.center.x-43,plaque.yMax+1,86,27);
        partySkin.Banner(badge);
        partySkin.DrawEmblem(new Rect(badge.x+4,badge.y+2,23,23),CapacityIcon(function));
        GUI.Label(new Rect(badge.x+29,badge.y,54,26),blacksmithWorkshop.DailyCapacity(function).ToString(),partySkin.bright);
        foreach (var worker in blacksmithWorkshop.GetWorkers(function))
            if (worker!=null && ArtisanGrowth.Points(worker)>0)
            {
                SkillMark(new Rect(plaque.xMax-6,plaque.y-6,21,21),worker);
                break;
            }
        if (queue.Count > 0)
            DrawProgressBar(new Rect(plaque.x + 10f, plaque.yMax - 4f, plaque.width - 20f, 4f), queue[0].Progress);
        if (Teaching && LessonTab == BlacksmithShortcut && Step is not (Lesson.List or Lesson.Sell) && function == LessonStation)
            Guide(hit, "进入" + name + "工作台。");
        if (ClickPart(button, hover))
        {
            visitorRecipe=null;
            selectedBlacksmithFunction = (int)function;
            selectedBlacksmithProcessingOption = function == BlacksmithFunction.Processing
                ? EquipmentProcessingOption.Polish : EquipmentProcessingOption.None;
        }
    }

    private void DrawSalesCounter(Rect view)
    {
        BlacksmithCounter counter = inventory.Counter;
        visitorStock=inventory.GetItems();
        counterArt ??= Resources.Load<Texture2D>("UI/Town/Counters");
        var desk = new Rect(-view.width * .046f, view.height * .747f, view.width * 1.092f, view.height * .29f);
        DrawCutout(desk, counterArt, new Rect(22, counter.OpenSlots >= 3 ? 588 : 130, 1492, 331));
        float step = Mathf.Min(136, view.width * .59f / BlacksmithCounter.Capacity);
        float center = view.width * .657f;
        float top = desk.y + 6;
        float left = view.width * .027f;
        float width = view.width * .319f;
        float mid = (top + view.yMax) * .5f + 16;
        ShopFill(new Rect(left - 10, mid - 67, width + 20, 122), Walnut, 10);
        GUI.Label(new Rect(left, mid - 65f, width, 30f),
            $"访客 {System.Array.FindAll(visitors.slots,v=>v!=null).Length}/{counter.OpenSlots}     ·     委托 {visitors.accepted.Count}     ·     {gold:N0} 金币", shopNameStyle);
        float half = (width - 12f) / 2f;
        if (GUI.Button(new Rect(left, mid - 27f, half, 36f), $"委托簿  ·  可交付 {visitors.accepted.FindAll(VisitReady).Count}", mapInfoButtonStyle))
            shopOverlay=ShopOverlay.Orders;
        if (GUI.Button(new Rect(left + half + 12f, mid - 27f, half, 36f), "工艺进度", mapInfoButtonStyle))
            shopOverlay = ShopOverlay.Progress;
        string status = craftBlessing.OrdersLeft>0 ? $"丰饶 · 奖励 ×{craftBlessing.VisitorMultiplier:0.#} · 余 {craftBlessing.OrdersLeft} 单" : "点击肖像洽谈 · 空柜台下回合补充";
        if (Time.unscaledTime < shopNoticeUntil) status = shopNotice;
        GUI.Label(new Rect(left, mid + 20f, width, 26f), status, shopCaptionStyle);

        for (int i = 0; i < counter.OpenSlots; i++)
        {
            float x = center + (i - counter.OpenSlots * .5f) * step;
            Rect slot = new Rect(x + 4, top, step - 8, 122);
            DrawSalesSlot(slot, visitors.slots[i], i);
        }
    }

    private void DrawSalesSlot(Rect slot, Visitor request, int index)
    {
        Rect target = slot;
        target.yMin -= 26;
        target.yMax = slot.yMax + 20;
        bool hover = GUI.enabled && request != null && target.Contains(Event.current.mousePosition);
        Color trim = hover ? LitBrass : Brass;
        Rect label = new Rect(slot.center.x - 56, slot.yMax - 8, 112, 28);
        ScenePlaque(label, request == null ? $"柜台 {index + 1}" : $"{request.Action} · {request.staysUntil-Today+1}", hover);
        if (request == null)
        {
            bellArt ??= Resources.Load<Texture2D>("UI/Town/Bells");
            Rect bell = new Rect(slot.center.x - 48, slot.y - 26, 96, 96);
            DrawBellShadow(bell);
            GUI.DrawTexture(bell, bellArt, ScaleMode.ScaleToFit);
            return;
        }
        if (hover) GUI.DrawTexture(ShopInset(slot, -30), navigationGlowTexture);
        var (portrait, badge) = CustomerLayout(slot, 1);
        if(VisitReady(request))
            ShopFill(ShopInset(portrait,-3),new Color(.2f,.72f,.34f,.5f),48);
        VisitorPortrait(portrait,request);
        var tag=new Rect(portrait.x-4,portrait.y-12,48,22);
        ShopFill(tag,Walnut,5);
        GUI.Label(tag,request.hero!=null?"英雄":request.office!=null?(request.office.lord==null?"行会":"领主"):Visitor.Styles[request.style],shopCaptionStyle);
        ShopFill(badge,Walnut,9);
        if(request.lines.Count>0) DrawResource(ShopInset(badge,3),request.lines[0].id);
        else DrawResource(ShopInset(badge,3),CoinId);
        if (GUI.Button(target, GUIContent.none, GUIStyle.none)) InspectVisit(request);
    }

    private static (Rect portrait, Rect badge) CustomerLayout(Rect slot, float age)
    {
        float height = Mathf.Min(slot.height - 6f, slot.width - 10f);
        float bottom = slot.center.y + height * 0.5f;
        float h = height * Mathf.SmoothStep(0.55f, 1f, age / 0.32f);
        Rect portrait = new Rect(slot.center.x - h * 0.5f - 3f, bottom - h, h, h);
        // 图纸稍晚于肖像弹出，固定在肖像右上方，保持在本柜位的点击区域内。
        float size = Mathf.Min(48f, height * 0.34f) * Mathf.SmoothStep(0f, 1f, (age - 0.12f) / 0.2f);
        float right = Mathf.Min(slot.xMax - 2f, portrait.xMax + 8f);
        Rect badge = new Rect(right - size, portrait.y - 14f, size, size);
        return (portrait, badge);
    }

    private Texture2D RequestEquipmentIcon(EquipmentItem equipment)
    {
        EquipmentDefinition definition = EquipmentRegistry.Find(equipment.definitionId);
        if (definition != null) return GetEquipmentIcon(definition);
        // 部分加工测试装备使用独立编号，按名称匹配图纸。
        foreach (EquipmentDefinition candidate in EquipmentRegistry.Definitions)
            if (candidate.displayName == equipment.displayName && candidate.type == equipment.type)
                return GetEquipmentIcon(candidate);
        return rightNavigationIcons[0];
    }

}
