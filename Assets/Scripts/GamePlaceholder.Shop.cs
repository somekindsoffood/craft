using UnityEngine;

public sealed partial class GamePlaceholder
{
    private enum ShopOverlay { None, Progress, Listings, Collection }

    private Texture2D workshopInterior, counterArt, bellArt;
    private Texture2D stationArt, masterArt, stationBackArt, masterBackArt;
    private ShopOverlay shopOverlay;
    private BlacksmithCounter.Request selectedRequest;
    private GUIStyle shopNameStyle, shopCaptionStyle;
    private string shopNotice;
    private float shopNoticeUntil;
    private bool shopFromShortcut;

    private static void AddSaleTestItems(InventorySystem bag)
    {
        // 同款装备各自持有独立实例，开局不替玩家上架。
        const int perRank = 12;
        const int copies = 3;
        bag.EnsureFreeSlots(perRank * copies * (EquipmentQualityRules.MaxRank - EquipmentQualityRules.MinRank + 1));
        var choices = new System.Collections.Generic.List<EquipmentDefinition>();
        for (int rank = EquipmentQualityRules.MinRank; rank <= EquipmentQualityRules.MaxRank; rank++)
        {
            choices.Clear();
            foreach (EquipmentDefinition definition in EquipmentRegistry.Definitions)
                if (definition.rank == rank) choices.Add(definition);
            int count = Mathf.Min(choices.Count, perRank);
            for (int i = 0; i < count; i++)
            {
                var definition = choices[(2 * i + 1) * choices.Count / (2 * count)];
                for (int copy = 0; copy < copies; copy++)
                {
                    var equipment = definition.CreateInstance();
                    equipment.SetQuality((EquipmentQuality)((rank + i) % ((int)EquipmentQuality.Holy + 1)));
                    if (!bag.AddItem(equipment.ToInventoryItem()))
                        throw new System.InvalidOperationException("出售测试背包空间不足");
                }
            }
        }
    }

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
        CloseBlacksmithPickers();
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
        shopNoticeUntil = worldTimeSeconds + 4f;
    }

    private static readonly Color32 Brass = new(207, 155, 78, 255);
    private static readonly Color32 LitBrass = new(255, 222, 143, 255);
    private static readonly Color32 Walnut = new(40, 22, 14, 235);

    private void DrawBlacksmithShop(Rect screen)
    {
        if (screen.width <= 0 || screen.height <= 0) return;
        if (selectedRequest != null && inventory.Counter[selectedRequest.SlotIndex] != selectedRequest)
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
            else if (selectedRequest != null) DrawCustomerRequest(view, selectedRequest);
        }
        finally
        {
            GUI.enabled = enabled;
            GUI.matrix = previous;
        }

        // 背包提示框使用屏幕坐标，恢复原始矩阵后再绘制。
        if (shopOverlay == ShopOverlay.Listings)
        {
            Rect panel = DrawPartyPage(screen, "待售装备");
            if (inventory.Draw(panel, partySkin, true)) shopOverlay = ShopOverlay.None;
            else inventory.DrawTooltipOverlay();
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
        if (GUI.Button(new Rect(590, 17, 122, 32), "贸易大厅", mapInfoButtonStyle)) OpenTradeHall();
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
            moving ? "铁匠铺随基地搬迁，保留工艺进度、待售装备和顾客需求。"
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
            int level = blacksmithWorkshop.GetUnlockedWorkerSlots(function);
            if (level == 0) continue;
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
            int level = blacksmithWorkshop.GetUnlockedWorkerSlots(function);
            if (level == 0) continue;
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
            GUI.Label(hint, $"{name}  ·  {level} 级    工匠  {workers}", shopNameStyle);
        }
        ScenePlaque(plaque, queue.Count == 0 ? name : $"{name}  ×{queue.Count}", hover, level);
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
            selectedBlacksmithFunction = (int)function;
            selectedBlacksmithProcessingOption = function == BlacksmithFunction.Processing
                ? EquipmentProcessingOption.Polish : EquipmentProcessingOption.None;
        }
    }

    private void DrawSalesCounter(Rect view)
    {
        BlacksmithCounter counter = inventory.Counter;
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
            $"待售 {counter.ListedCount} 件     ·     顾客 {counter.WaitingCount}/{counter.OpenSlots}     ·     {gold} 金币", shopNameStyle);
        float half = (width - 12f) / 2f;
        if (NeedsListing) Guide(new Rect(left,mid-27,half,36),"打开待售装备列表。");
        if (GUI.Button(new Rect(left, mid - 27f, half, 36f), "选择待售装备", mapInfoButtonStyle))
        {
            inventory.OpenAtFirstPage(InventoryCategory.Equipment);
            shopOverlay = ShopOverlay.Listings;
        }
        if (GUI.Button(new Rect(left + half + 12f, mid - 27f, half, 36f), "工艺进度", mapInfoButtonStyle))
            shopOverlay = ShopOverlay.Progress;
        string status = counter.ListedCount == 0 ? "先标记待售装备，顾客就会前来选购" :
            counter.WaitingCount == 0 ? "等待顾客光临" : "点击肖像或装备查看顾客需求";
        if (craftBlessing.AbundanceSeconds > 0f)
            status = $"丰饶 {BlessingTime(craftBlessing.AbundanceSeconds)}    ·    来访速度 ×1.5    ·    出价 +{craftBlessing.SaleBonus}%";
        if (worldTimeSeconds < shopNoticeUntil) status = shopNotice;
        GUI.Label(new Rect(left, mid + 20f, width-114, 26f), status, shopCaptionStyle);
        if (!Teaching && GUI.Button(new Rect(left+width-112,mid+15,112,33),
            autoSell ? "自动出售 · 开" : "自动出售 · 关", mapInfoButtonStyle)) autoSell = !autoSell;

        for (int i = 0; i < counter.OpenSlots; i++)
        {
            float x = center + (i - counter.OpenSlots * .5f) * step;
            Rect slot = new Rect(x + 4, top, step - 8, 122);
            DrawSalesSlot(slot, counter[i], i);
        }
    }

    private void DrawSalesSlot(Rect slot, BlacksmithCounter.Request request, int index)
    {
        Rect target = slot;
        target.yMin -= 26;
        target.yMax = slot.yMax + 20;
        bool hover = GUI.enabled && request != null && target.Contains(Event.current.mousePosition);
        Color trim = hover ? LitBrass : Brass;
        Rect label = new Rect(slot.center.x - 45, slot.yMax - 8, 90, 28);
        ScenePlaque(label, request == null ? $"柜台 {index + 1}" : "查看出价", hover);
        if (request == null)
        {
            bellArt ??= Resources.Load<Texture2D>("UI/Town/Bells");
            Rect bell = new Rect(slot.center.x - 48, slot.y - 26, 96, 96);
            DrawBellShadow(bell);
            GUI.DrawTexture(bell, bellArt, ScaleMode.ScaleToFit);
            return;
        }
        if (hover) GUI.DrawTexture(ShopInset(slot, -30), navigationGlowTexture);
        var (portrait, badge) = CustomerLayout(slot, request.Age);
        GUI.DrawTexture(portrait, GetUnitPortrait(request.Customer), ScaleMode.ScaleToFit, true);
        if (badge.width > 10f) DrawRequestBlueprint(badge, request.Item.equipment, trim);
        if (Step == Lesson.Sell && !NeedsListing) Guide(target,$"查看顾客出价，已成交 {LessonState.count}/3。");
        if (GUI.Button(target, GUIContent.none, GUIStyle.none)) selectedRequest = request;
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

    private void DrawRequestBlueprint(Rect badge, EquipmentItem equipment, Color trim)
    {
        if (Event.current.type != EventType.Repaint) return;
        ShopFill(ShopInset(badge, -2f), Walnut, 7f);
        ShopFill(badge, trim, 6f);
        var slot = ShopInset(badge, 2f);
        ShopFill(slot, PartySkin.Cream, 4f);
        inventory.DrawEquipmentSlot(partySkin, slot, equipment, RequestEquipmentIcon(equipment));
    }

    private void DrawCustomerRequest(Rect view, BlacksmithCounter.Request request)
    {
        Rect panel = new Rect(view.center.x - 310f, view.center.y - 159f, 620f, 318f);
        partySkin.Panel(panel);
        GUI.Label(new Rect(panel.x + 26f, panel.y + 16f, 410f, 34f),
            $"顾客需求   ·   {request.SlotIndex + 1} 号柜台", headingStyle);
        if (PageCloseButton(panel))
        {
            selectedRequest = null;
            return;
        }

        InventoryItem item = request.Item;
        EquipmentItem equipment = item.equipment;
        GUI.DrawTexture(new Rect(panel.x + 26f, panel.y + 58f, 130f, 155f),
            GetUnitPortrait(request.Customer), ScaleMode.ScaleToFit, true);
        GUI.Label(new Rect(panel.x + 16f, panel.y + 214f, 150f, 26f),
            request.Customer.displayName, partySkin.strong);
        DrawRequestBlueprint(new Rect(panel.x + 180f, panel.y + 78f, 84f, 84f), equipment, Brass);
        float x = panel.x + 286f;
        GUI.Label(new Rect(x, panel.y + 74f, 310f, 32f), equipment.DecoratedName, labelStyle);
        GUI.Label(new Rect(x, panel.y + 108f, 310f, 26f),
            $"{equipment.rank} 阶    ·    {equipment.QualityLabel}    ·    1 件", labelStyle);
        GUI.Label(new Rect(x, panel.y + 142f, 310f, 30f), $"出价  {request.Price} 金币", labelStyle);
        GUI.Label(new Rect(panel.x + 180f, panel.y + 188f, 412f, 50f),
            string.Join("    ", equipment.CombatStats.FormatParts()), smallStyle);

        if (Step == Lesson.Sell) Guide(new Rect(panel.x+354,panel.yMax-64,238,40),"确认出售，收取金币。",10);
        if (GUI.Button(new Rect(panel.x + 180f, panel.yMax - 64f, 158f, 40f), "拒绝", mapInfoButtonStyle))
            ResolveCustomerRequest(request, false);
        else if (GUI.Button(new Rect(panel.x + 354f, panel.yMax - 64f, 238f, 40f),
            $"确认出售    +{request.Price} 金币", mapInfoButtonStyle))
            ResolveCustomerRequest(request, true);
    }

    private bool autoSell;
    private void AutoSellCustomers()
    {
        var counter = inventory.Counter;
        for (int i=0; i<counter.OpenSlots; i++)
        {
            var request = counter[i];
            if (request == null || request.Age < 5f) continue;
            var previous = selectedRequest;
            ResolveCustomerRequest(request, true);
            if (previous != request) selectedRequest = previous;
        }
    }

    private void ResolveCustomerRequest(BlacksmithCounter.Request request, bool sell)
    {
        BlacksmithCounter counter = inventory.Counter;
        if (!sell)
            counter.Dismiss(request);
        else
        {
            if (counter.TrySell(request, out int price))
            {
                if (Step == Lesson.Sell && request.Item.equipment?.definitionId == Sword) LessonState.count++;
                EarnGold(price);
                CraftAudio.Play(Cue.Sold);
                shopNotice = "交易完成";
            }
            else shopNotice = "这件装备已不在待售列表中";
            shopNoticeUntil = worldTimeSeconds + 4f;
        }
        selectedRequest = counter.NextWaitingAfter(request.SlotIndex);
    }
}
