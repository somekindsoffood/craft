using UnityEngine;

public sealed partial class GamePlaceholder
{
    private enum ShopOverlay { None, Progress, Orders, Collection, Blessings, Board, Rewards, Master, EndTurn }

    private Texture2D workshopInterior, counterArt, bellArt;
    private Texture2D stationArt;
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
        forgeToolsOpen = false;
        ResetGemTarget();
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

    private static float ShopViewScale(float width,float height) => Mathf.Min(width/1280f,height/720f);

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
        float scale = ShopViewScale(screen.width,screen.height);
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
            int dialog = selectedRequest != null ? -1 : (int)shopOverlay;
            using var entrance = shopEntrance.BeginPanelMotion(
                dialog == 0 ? PanelKind.Closed : PanelKind.ShopDialog, dialog, view);
            if (shopOverlay == ShopOverlay.Master) DrawActionDialog(view);
            else if (shopOverlay == ShopOverlay.EndTurn) DrawShopTurnConfirm(view);
            else if (shopOverlay == ShopOverlay.Blessings) DrawBlessingPanel(view,true);
            else if (shopOverlay == ShopOverlay.Progress)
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
            else if (shopOverlay==ShopOverlay.Rewards) DrawRewardChoices(view);
            else if (shopOverlay==ShopOverlay.Board) DrawShopBoard(view);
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

        if (!atBase)
        {
            DrawBaseChoice(view);
            return;
        }
        if (Step == Lesson.Sell && !NeedsListing) Guide(default,"点击柜台旁的铃铛迎客，再点击肖像查看出价。",2);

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
        if (WorkshopChoice(new Rect(panel.center.x - 100f, panel.yMax - 72f, 200f, 44f),
            moving ? "搬迁至此" : "设为基地")) SetBaseHere();
    }

    private void DrawWorkstations(Rect view)
    {
        stationArt ??= Resources.Load<Texture2D>("UI/Town/BenchPair");
        // 以各自落脚点定位，保持桌面透视，不随宽屏拉伸。
        DrawWorkstation(view,0,.265f,.625f,.432f);
        DrawWorkstation(view,2,.79f,.616f,.353f);
        DrawWorkstation(view,1,.524f,.708f,.357f);
    }

    private void DrawWorkstation(Rect view,int column,float x,float floor,float height)
    {
        var function=BlacksmithFunctionRules.Stations[column];
        int level=1+blacksmithWorkshop.TechnologyTree[GlobalTechnology.Station(function)];
        string name=BlacksmithFunctionRules.StationTitle(function);
        float size=Mathf.Min(view.height*height,view.width*.239f);
        var hit=new Rect(view.x+view.width*x-size*.5f,view.y+view.height*floor-size,size,size);
        var plaque=AtCenter(new Vector2(hit.center.x,hit.yMax-64),190,42);
        var badge=AtCenter(new Vector2(hit.center.x,plaque.yMax+14),124,28);
        var button=Rect.MinMaxRect(Mathf.Min(hit.x,plaque.x),hit.y,Mathf.Max(hit.xMax,plaque.xMax),hit.yMax);
        // 两行分别为普通和升级工位，避开相邻格的火星及烛光。
        var source=new Rect(512*column+3,level>=2?507:2,506,level>=2?509:495);
        Vector2 mouse=Event.current.mousePosition;
        bool locked=LessonStationLocked(function);
        bool hover=!locked && GUI.enabled && (plaque.Contains(mouse) || badge.Contains(mouse) ||
            hit.Contains(mouse) && stationArt.GetPixelBilinear(
                (source.x+(mouse.x-hit.x)*source.width/size)/stationArt.width,
                1-(source.y+(mouse.y-hit.y)*source.height/size)/stationArt.height).a>(mouse.y>hit.yMax-size*.32f?.89f:.24f));
        if (Event.current.type==EventType.Repaint)
        {
            var shadow=new Rect(hit.x-size*.15f,hit.yMax-size*.27f,size*1.45f,size*.36f);
            GUI.DrawTexture(shadow,navigationGlowTexture,ScaleMode.StretchToFill,true,0,new Color(.13f,.06f,.06f,.92f),0,0);
            var material=SceneMaterial;
            var uv=new Rect(source.x/stationArt.width,1-source.yMax/stationArt.height,
                source.width/stationArt.width,source.height/stationArt.height);
            material.SetVector("_Cell",new Vector4(uv.x,uv.y,uv.width,uv.height));
            material.SetFloat("_Hover",hover?.60f:0);
            material.SetFloat("_Station",-1);
            Graphics.DrawTexture(hit,stationArt,uv,0,0,0,0,Color.white,material);
        }
        DrawStationSign(plaque,badge,column,function,name,hover);
        if(locked)
        {
            ShopFill(plaque,new Color(.08f,.05f,.03f,.6f),10);
            LessonLock(new Rect(plaque.x+2,plaque.y,44,plaque.height));
            if(GUI.enabled && plaque.Contains(mouse)) craftTip=column==1?"第六步开放精锻":"完成引导后开放";
            return;
        }
        Mark(column==0?Hint.Forge:Hint.Polish,plaque);
        if (Teaching && LessonTab == BlacksmithShortcut && Step is not (Lesson.List or Lesson.Sell or Lesson.Hammer or Lesson.Processing or Lesson.Counter) && function == LessonStation)
            Guide(hit, "进入" + name + "工作台。");
        if (ClickPart(button, hover))
        {
            visitorRecipe=null;
            steadyForgePlans=null;
            guidedForgePlan=null;
            ResetSalvage();
            if(function==BlacksmithFunction.Forging)
            {
                taskFilter=false;
                recentFilter=!Learning;
                favoritesOnly=suppliesOnly=sortByStock=false;
                workshopCategory=null;
            }
            selectedBlacksmithFunction = (int)function;
            selectedBlacksmithProcessingOption = function switch
            {
                BlacksmithFunction.Processing => EquipmentProcessingOption.Polish,
                BlacksmithFunction.Enchanting => EquipmentProcessingOption.Engrave,
                _ => EquipmentProcessingOption.None
            };
            blacksmithOperationScroll=Vector2.zero;
            ResetBlacksmithEnchantSelection();
            blacksmithNotice=null;
        }
    }

    private GUIStyle capacityNumber;
    private void DrawStationSign(Rect plaque,Rect badge,int column,BlacksmithFunction function,string name,bool hover)
    {
        if(Event.current.type!=EventType.Repaint) return;
        atelierSigns ??= Resources.Load<Texture2D>("UI/AtelierSigns");
        var source=column switch
        {
            0=>new Rect(0,122,1254,274),
            1=>new Rect(0,513,1254,247),
            _=>new Rect(0,877,1254,243)
        };
        var tint=GUI.color;
        // 工位、铭牌和产能共享命中状态，不使用 Label 自带的悬停颜色。
        GUI.color*=hover ? new Color(1.15f,1.15f,1.12f,1) : new Color(.95f,.95f,.95f,1);
        DrawCutout(plaque,atelierSigns,source);
        shopNameStyle.normal.textColor=shopNameStyle.hover.textColor=
            hover ? Color.white : new Color32(255,234,193,255);
        GUI.Label(new Rect(plaque.x+49,plaque.y+(column==0?2:0),plaque.width-71,plaque.height),name,shopNameStyle);

        capacityNumber ??= new GUIStyle(shopNameStyle){fontStyle=FontStyle.Bold,fontSize=16};
        string amount=CapacityText(function);
        float width=capacityNumber.CalcSize(new GUIContent(amount)).x+5;
        float start=badge.center.x-(width+31)*.5f;
        CapacityIcon(new Rect(start,badge.y,28,28));
        GUI.color=tint;
        var label=new Rect(start+31,badge.y,width,28);
        capacityNumber.normal.textColor=capacityNumber.hover.textColor=new Color32(39,20,12,255);
        for(int dx=-1;dx<=1;dx++)
            for(int dy=-1;dy<=1;dy++)
                if(dx!=0 || dy!=0) GUI.Label(new Rect(label.position+new Vector2(dx,dy)*1.4f,label.size),amount,capacityNumber);
        capacityNumber.normal.textColor=capacityNumber.hover.textColor=hover ? Color.white : CountdownInk;
        GUI.Label(label,amount,capacityNumber);
    }

    private void DrawSalesCounter(Rect view)
    {
        BlacksmithCounter counter = inventory.Counter;
        visitorStock=inventory.GetItems();
        counterArt ??= Resources.Load<Texture2D>("UI/Town/Counters");
        var desk = new Rect(-view.width * .046f, view.height * .747f, view.width * 1.092f, view.height * .29f);
        DrawCutout(desk, counterArt, new Rect(22, counter.OpenSlots >= 3 ? 588 : 130, 1492, 331));
        float step = Mathf.Min(146, view.width * .65f / BlacksmithCounter.Capacity);
        float center = view.width * .657f;
        float top = desk.y + 6;
        DrawShopShortcuts(view);
        DrawHangingSign(view);
        int visible=visitors.DisplaySlots(counter.OpenSlots);
        bool fullRow=visible>=6;
        // 预留回合按钮和摇铃的位置，额外访客入座也不会压住操作区。
        float right=view.xMax-183;
        step=Mathf.Min(step,(right-view.width*.332f)/visible);
        center=Mathf.Min(center,right-step*visible*.5f);
        DrawShopTurnButton(view);
        DrawVisitorBell(new Vector2(center-visible*.5f*step-60,top+(fullRow?23:visible==5?38:44)));
        if (Time.unscaledTime < shopNoticeUntil && !string.IsNullOrEmpty(shopNotice))
        {
            // 招牌下方留给短时反馈，避免技能生效提示与柜台名称重叠。
            float width=Mathf.Clamp(shopCaptionStyle.CalcSize(new GUIContent(shopNotice)).x+54,212,520);
            var toast=AtCenter(new Vector2(view.center.x,view.height*.255f),width,31);
            ShopFill(toast,Walnut,8);
            DrawVisitFeedback(toast,shopNotice,shopCaptionStyle);
        }

        for (int i = 0; i < visible; i++)
        {
            float x = center + (i - visible * .5f) * step;
            Rect slot = new Rect(x + 4, top, step - 8, 122);
            DrawSalesSlot(slot, visitors.slots[i], i);
        }
    }

    private void DrawVisitorBell(Vector2 center)
    {
        bellArt ??= Resources.Load<Texture2D>("UI/Town/Bells");
        bool ready=CanRingBell;
        var bell=AtCenter(center,92,84);
        var label=AtCenter(center+Vector2.up*52,101,26);
        var hit=Rect.MinMaxRect(label.x,bell.y,label.xMax,label.yMax);
        bool hover=GUI.enabled && hit.Contains(Event.current.mousePosition);
        DrawBellShadow(bell);
        var color=GUI.color;
        if(!ready) GUI.color*=new Color(.60f,.60f,.58f,.86f);
        else if(hover) partySkin.Glow(center,145,PartySkin.Gold);
        GUI.DrawTexture(bell,bellArt,ScaleMode.ScaleToFit);
        GUI.color=color;
        int left=visitors.RingsLeft(Today);
        partySkin.OutlinedValue(center+new Vector2(29,18),30,$"{left}/{visitors.bellLimit}",left>0?CountdownInk:new Color32(239,192,159,255));
        ScenePlaque(label,Learning && !ready && left>0 ? (ShopChapter<4?"尚未开放":"暂无新客") :
            ready?"摇铃迎客":left==0?"次数用尽":"柜台已满",ready && hover);
        if(Learning && ShopChapter<4) { LessonLock(bell); return; }
        Mark(Hint.Bell,bell);
        if(hover && Learning && !ready && left>0) craftTip="今天没有新的教学来客。";
        else if(hover) craftTip=$"本回合剩余 {left} / {visitors.bellLimit} 次    ·    每回合恢复\n"+
            (ready && IntroHeroDue?"本次摇铃必有英雄来访。柜台已满时会为英雄临时加座。":
             ready?"只为当前空柜台迎接新访客。":
             left==0?"下一回合可以再次摇铃。":"腾出柜台后可迎接新访客。");
        if(hover && ready && NoticeFeesDue>0)
            craftTip+=$"\n公告费 {NoticeFeesDue} 金币。金币不足的公告本回合暂停。";
        if(ready && GUI.Button(hit,GUIContent.none,GUIStyle.none) && RingVisitorBell()>0)
        {
            CraftAudio.Play(Cue.Customer);
            bool paused=visitors.board.Due(Today)>0;
            if(ledger.noticeFees>0 || paused)
            {
                shopNotice=$"公告费 {ledger.noticeFees} 金币"+(paused?"，金币不足的公告本回合已暂停。":"");
                shopNoticeUntil=Time.unscaledTime+4f;
            }
        }
    }

    private void DrawSalesSlot(Rect slot, Visitor request, int index)
    {
        var portrait = CustomerPortrait(slot);
        Rect target = slot;
        target.yMin = request == null ? slot.y-26 : portrait.y-17;
        target.yMax = slot.yMax + 20;
        bool hover = GUI.enabled && request != null && target.Contains(Event.current.mousePosition);
        if (request == null)
        {
            ScenePlaque(AtCenter(new Vector2(slot.center.x,slot.yMax+6),Mathf.Min(112,slot.width-3),28),$"柜台 {index + 1}",false);
            return;
        }
        if (hover) GUI.DrawTexture(ShopInset(slot, -30), navigationGlowTexture);
        if(VisitReady(request))
            partySkin.Glow(portrait.center,portrait.width*1.95f,new Color(.28f,.95f,.44f,.82f));
        VisitorPortrait(portrait,request);
        if(Learning && LessonOrderIndex>=0 && request==apprentice.guests[LessonOrderIndex]) Mark(Hint.Guest,portrait);
        float signSize=Mathf.Min(52,portrait.width*.42f);
        var sign=new Rect(portrait.x-3,portrait.y-17,signSize,signSize);
        VisitorSign(sign,request);
        int remaining=request.TurnsLeft(Today);
        if(request.AwaitingRecruitment)
            ScenePlaque(new Rect(slot.center.x-46,portrait.yMax+1,92,26),"待招募",hover);
        else DrawSandglass(new Vector2(slot.center.x,portrait.yMax+14),32,remaining,request.due>0 && remaining<=1);
        if (hover && !sign.Contains(Event.current.mousePosition)) craftTip=request.AwaitingRecruitment ? "已交齐，点击选择是否招募" : request.due>0 ? $"委托期限 · 第 {request.due} 回合结束前交付" : $"停留还剩 {remaining} 回合";
        if (GUI.Button(target, GUIContent.none, GUIStyle.none)) InspectVisit(request);
    }

    private static Rect CustomerPortrait(Rect slot)
    {
        float side = Mathf.Min(142f,slot.width+4);
        return new Rect(slot.center.x-side*.5f,slot.yMax-side-17,side,side);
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
