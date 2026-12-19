using UnityEngine;

public sealed partial class GamePlaceholder
{
    private enum ShopOverlay { None, Progress, Listings, Collection }

    private Texture2D workshopInterior;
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
        OpenCityInterface(city);
        EnterBlacksmith(true);
    }

    private void EnterBlacksmith(bool fromShortcut)
    {
        shopFromShortcut = fromShortcut;
        shopOverlay = ShopOverlay.None;
        selectedRequest = null;
        selectedBlacksmithFunction = -1;
        blacksmithInterfaceOpen = true;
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
        if (firstBase && lowerTeam == null) lowerTeam = playerTeams.Base;
        SavePlayerTeams();
        shopNotice = $"基地已设在{cityInterfaceLocation.name}";
        shopNoticeUntil = worldTimeSeconds + 4f;
    }

    // 以原画一半的分辨率标出每个设施的可交互范围。铭牌放在设施上沿。
    private static readonly Rect[] Workstations =
    {
        new Rect(249, 207, 220, 301), // 锻炉和铁砧
        new Rect(510, 196, 273, 178), // 木工台
        new Rect(830, 176, 174, 284), // 砂轮
        new Rect(28, 290, 220, 250),  // 镶嵌仪
        new Rect(536, 375, 220, 166), // 魔法书
        new Rect(1005, 261, 222, 267) // 王冠
    };

    private static readonly Color32 Brass = new(207, 155, 78, 255);
    private static readonly Color32 LitBrass = new(255, 222, 143, 255);
    private static readonly Color32 Walnut = new(40, 22, 14, 235);

    private void DrawBlacksmithShop(Rect screen)
    {
        if (screen.width <= 0 || screen.height <= 0) return;
        if (selectedRequest != null && inventory.Counter[selectedRequest.SlotIndex] != selectedRequest)
            selectedRequest = null;
        workshopInterior ??= Resources.Load<Texture2D>("UI/BlacksmithWorkshop");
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
            if (inventory.Draw(panel, true)) shopOverlay = ShopOverlay.None;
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
        // 宽屏可裁掉部分屋梁，设施和交互区域始终使用同一变换。
        float sx = view.width / 1280f;
        float sy = Mathf.Clamp(sx, view.height / 720f, view.height / 625f);
        float top = view.height - sy * 720f;
        Rect art = new Rect(0f, top, view.width, 720f * sy);
        if (workshopInterior != null) GUI.DrawTexture(art, workshopInterior);
        else GUI.DrawTexture(view, panelTexture);

        GUI.Label(new Rect(32f, 17f, 150f, 36f), "铁匠铺", headingStyle);
        if (cityInterfaceLocation != playerTeams.BaseCity)
        {
            DrawBaseChoice(view);
            return;
        }
        DrawCraftBlessing(new Rect(184f, 17f, 265f, 32f));
        if (GUI.Button(new Rect(464, 17, 112, 32), "收藏室", mapInfoButtonStyle))
            shopOverlay = ShopOverlay.Collection;
        if (GUI.Button(new Rect(590, 17, 122, 32), "贸易大厅", mapInfoButtonStyle)) OpenTradeHall();
        GUI.Label(new Rect(34f, 54f, 275f, 24f), $"基地 · {cityInterfaceLocation.name}", labelStyle);
        if (PageCloseButton(view))
        {
            LeaveBlacksmith();
            return;
        }

        for (int i = 0; i < Workstations.Length; i++)
        {
            Rect bounds = Workstations[i];
            Rect area = new Rect(bounds.x * sx, top + bounds.y * sy, bounds.width * sx, bounds.height * sy);
            DrawWorkstation(view, area, (BlacksmithFunction)i);
        }
        DrawSalesCounter(view);
    }

    private void DrawBaseChoice(Rect view)
    {
        ShopFill(view, new Color(0f, 0f, 0f, 0.48f));
        Rect panel = new Rect(view.center.x - 280f, view.center.y - 124f, 560f, 248f);
        FantasyUITheme.DrawPanel(panel);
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
            moving ? $"{playerTeams.BaseCity.name}   →   {city}" : $"将{city}设为基地？", shopNameStyle);
        GUI.Label(new Rect(panel.x + 26f, panel.y + 110f, 508f, 40f),
            moving ? "铁匠铺随基地搬迁，保留工艺进度、待售装备和顾客需求。"
                   : "设为基地后，可从地图左下角随时进入这间铁匠铺。", labelStyle);
        if (GUI.Button(new Rect(panel.center.x - 100f, panel.yMax - 72f, 200f, 44f),
            moving ? "搬迁至此" : "设为基地", mapInfoButtonStyle)) SetBaseHere();
    }

    private void DrawWorkstation(Rect view, Rect area, BlacksmithFunction function)
    {
        bool hover = GUI.enabled && area.Contains(Event.current.mousePosition);
        var queue = blacksmithWorkshop.GetQueue(function);
        string name = BlacksmithFunctionRules.Label(function);
        bool locked = blacksmithWorkshop.GetUnlockedWorkerSlots(function) == 0;
        Rect plaque = new Rect(area.center.x - 55f, area.y, 110f, 34f);
        if (hover)
        {
            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.32f);
            GUI.DrawTexture(ShopInset(area, -32f), navigationGlowTexture);
            GUI.color = previous;
            plaque = ShopInset(plaque, -3f);
            string workers = BuildBlacksmithWorkerNames(blacksmithWorkshop.GetWorkers(function));
            Rect hint = new Rect(view.center.x - 360f, 22f, 720f, 28f);
            ShopFill(ShopInset(hint, -4f), Walnut, 12f);
            GUI.Label(hint,
                locked ? $"{name}工位尚未解锁  ·  {blacksmithWorkshop.TechnologyTree.ResearchCost(GlobalTechnology.Station(function)):N0} 金币  ·  点击前往科技" :
                    $"{name}    ·    工匠  {workers}", shopNameStyle);
            ShopFill(ShopInset(plaque, -5f), new Color(1f, 0.65f, 0.16f, 0.23f), 16f);
        }

        Color trim = hover ? LitBrass : Brass;
        ShopFill(ShopInset(plaque, -2f), new Color(0.06f, 0.03f, 0.01f, 0.8f), 12f);
        ShopFill(plaque, trim, 10f);
        ShopFill(ShopInset(plaque, 1.5f), hover ? new Color32(103, 53, 20, 255) : Walnut, 9f);
        ShopFill(new Rect(plaque.x + 10f, plaque.center.y - 2f, 4f, 4f), trim, 2f);
        ShopFill(new Rect(plaque.xMax - 14f, plaque.center.y - 2f, 4f, 4f), trim, 2f);
        GUI.Label(plaque, locked ? $"{name} · 锁定" : queue.Count == 0 ? name : $"{name}  ×{queue.Count}", shopNameStyle);
        if (queue.Count > 0)
            DrawProgressBar(new Rect(plaque.x + 10f, plaque.yMax - 4f, plaque.width - 20f, 4f), queue[0].Progress);
        if (GUI.Button(area, GUIContent.none, GUIStyle.none))
        {
            if (locked)
            {
                CloseCityInterface();
                SetActiveBottomTab(TechnologyTab);
                technologyGroup = 1;
                counterResearch = false;
                technologyScroll = new Vector2(0, (int)function * ResearchRowHeight);
                return;
            }
            selectedBlacksmithFunction = (int)function;
            selectedBlacksmithProcessingOption = function == BlacksmithFunction.Processing
                ? EquipmentProcessingOption.Polish : EquipmentProcessingOption.None;
        }
    }

    private void DrawSalesCounter(Rect view)
    {
        BlacksmithCounter counter = inventory.Counter;
        float step = view.width * 0.56f / BlacksmithCounter.Capacity;
        float right = view.width * 0.96f;
        float top = view.height * 0.79f;
        float left = view.width * 0.056f;
        float width = right - step * BlacksmithCounter.Capacity - left - 18f;
        float mid = (top + view.yMax) * 0.5f;
        GUI.Label(new Rect(left, mid - 65f, width, 30f),
            $"待售 {counter.ListedCount} 件     ·     顾客 {counter.WaitingCount}/{counter.OpenSlots}     ·     {gold} 金币", shopNameStyle);
        float half = (width - 12f) / 2f;
        if (GUI.Button(new Rect(left, mid - 27f, half, 36f), "选择待售装备", mapInfoButtonStyle))
        {
            inventory.OpenAtFirstPage();
            shopOverlay = ShopOverlay.Listings;
        }
        if (GUI.Button(new Rect(left + half + 12f, mid - 27f, half, 36f), "工艺进度", mapInfoButtonStyle))
            shopOverlay = ShopOverlay.Progress;
        string status = counter.ListedCount == 0 ? "先标记待售装备，顾客就会前来选购" :
            counter.WaitingCount == 0 ? "等待顾客光临" : "点击肖像或图纸查看顾客需求";
        if (craftBlessing.AbundanceSeconds > 0f)
            status = $"丰饶 {BlessingTime(craftBlessing.AbundanceSeconds)}    ·    来访速度 ×1.5    ·    出价 +{craftBlessing.SaleBonus}%";
        if (worldTimeSeconds < shopNoticeUntil) status = shopNotice;
        GUI.Label(new Rect(left, mid + 20f, width, 26f), status, shopCaptionStyle);

        for (int i = 0; i < BlacksmithCounter.Capacity; i++)
        {
            Rect slot = new Rect(right - (i + 1) * step + 4f, top, step - 8f, view.yMax - top - 16f);
            DrawSalesSlot(slot, counter[i], i);
        }
    }

    private void DrawSalesSlot(Rect slot, BlacksmithCounter.Request request, int index)
    {
        Rect target = slot;
        target.yMin -= 26f;
        bool hover = GUI.enabled && request != null && target.Contains(Event.current.mousePosition);
        Color trim = hover ? LitBrass : Brass;
        ShopFill(ShopInset(slot, -2f), new Color32(24, 11, 6, 235), 9f);
        ShopFill(slot, trim, 7f);
        Rect inside = ShopInset(slot, 2f);
        if (workshopInterior != null)
            GUI.DrawTextureWithTexCoords(inside, workshopInterior,
                new Rect(0.18f + index * 0.09f, 0.18f, 0.09f, 0.05f), false);
        ShopFill(inside, new Color(0.08f, 0.035f, 0.015f, hover ? 0.24f : 0.55f), 6f);
        if (index >= inventory.Counter.OpenSlots)
        {
            ShopFill(inside, new Color(0.03f, 0.02f, 0.01f, 0.72f), 6f);
            GUI.Label(inside, "科技解锁", shopCaptionStyle);
            return;
        }
        if (request == null)
        {
            float edge = slot.yMax - 48f;
            ShopFill(new Rect(inside.x, edge, inside.width, 2f), trim);
            GUI.Label(new Rect(inside.x, slot.y, inside.width, edge - slot.y),
                $"—  {index + 1}  —", shopNameStyle);
            GUI.Label(new Rect(inside.x, edge, inside.width, 46f), "等候顾客", shopCaptionStyle);
            return;
        }

        var (portrait, badge) = CustomerLayout(slot, request.Age);
        DrawUnitPortrait(portrait, request.Customer);
        if (badge.width > 10f) DrawRequestBlueprint(badge, request.Item.equipment, trim);
        if (GUI.Button(target, GUIContent.none, GUIStyle.none)) selectedRequest = request;
    }

    private static (Rect portrait, Rect badge) CustomerLayout(Rect slot, float age)
    {
        float aspect = CatalogPortraitUV.width / CatalogPortraitUV.height;
        float height = Mathf.Min(slot.height - 6f, (slot.width - 10f) / aspect);
        float bottom = slot.center.y + height * 0.5f;
        float h = height * Mathf.SmoothStep(0.55f, 1f, age / 0.32f);
        float w = h * aspect;
        Rect portrait = new Rect(slot.center.x - w * 0.5f - 3f, bottom - h, w, h);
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
        Rect paper = ShopInset(badge, 2f);
        ShopFill(paper, new Color32(27, 65, 87, 255), 4f);
        Color grid = new Color32(154, 219, 237, 43);
        for (int i = 1; i < 4; i++)
        {
            float offset = paper.width * i / 4f;
            ShopFill(new Rect(paper.x + offset, paper.y, 1f, paper.height), grid);
            ShopFill(new Rect(paper.x, paper.y + offset, paper.width, 1f), grid);
        }
        GUI.DrawTexture(ShopInset(paper, 1f), RequestEquipmentIcon(equipment), ScaleMode.ScaleToFit, true);
    }

    private void DrawCustomerRequest(Rect view, BlacksmithCounter.Request request)
    {
        Rect panel = new Rect(view.center.x - 310f, view.center.y - 159f, 620f, 318f);
        FantasyUITheme.DrawPanel(panel);
        GUI.Label(new Rect(panel.x + 26f, panel.y + 16f, 410f, 34f),
            $"顾客需求   ·   {request.SlotIndex + 1} 号柜台", headingStyle);
        if (PageCloseButton(panel))
        {
            selectedRequest = null;
            return;
        }

        InventoryItem item = request.Item;
        EquipmentItem equipment = item.equipment;
        DrawUnitPortrait(new Rect(panel.x + 26f, panel.y + 58f, 130f, 155f), request.Customer);
        GUI.Label(new Rect(panel.x + 16f, panel.y + 214f, 150f, 26f),
            request.Customer.displayName, shopNameStyle);
        GUI.DrawTexture(new Rect(panel.x + 180f, panel.y + 78f, 84f, 84f),
            RequestEquipmentIcon(equipment), ScaleMode.ScaleToFit);
        float x = panel.x + 286f;
        GUI.Label(new Rect(x, panel.y + 74f, 310f, 32f), item.displayName, labelStyle);
        GUI.Label(new Rect(x, panel.y + 108f, 310f, 26f),
            $"{equipment.rank} 阶    ·    {equipment.QualityLabel}    ·    1 件", labelStyle);
        GUI.Label(new Rect(x, panel.y + 142f, 310f, 30f), $"出价  {request.Price} 金币", labelStyle);
        GUI.Label(new Rect(panel.x + 180f, panel.y + 188f, 412f, 50f),
            string.Join("    ", equipment.CombatStats.FormatParts()), smallStyle);

        if (GUI.Button(new Rect(panel.x + 180f, panel.yMax - 64f, 158f, 40f), "拒绝", mapInfoButtonStyle))
            ResolveCustomerRequest(request, false);
        else if (GUI.Button(new Rect(panel.x + 354f, panel.yMax - 64f, 238f, 40f),
            $"确认出售    +{request.Price} 金币", mapInfoButtonStyle))
            ResolveCustomerRequest(request, true);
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
                gold += price;
                selectedInventoryItemIndex = -1;
                shopNotice = "交易完成";
            }
            else shopNotice = "这件装备已不在待售列表中";
            shopNoticeUntil = worldTimeSeconds + 4f;
        }
        selectedRequest = counter.NextWaitingAfter(request.SlotIndex);
    }
}
