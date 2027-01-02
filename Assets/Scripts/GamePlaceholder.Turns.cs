using System;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    // 世界内部存已结束的天数，第一天开始时为 0。pendingPactDay 仅兼容已完成生产、正等待交付的旧存档。
    private int pendingPactDay;
    private bool nextTurnRequested, confirmSettlement;
    private Vector2 pactDeliveryScroll;
    private bool DistrictMode => settings?.Districts == true;
    private int Today => BuildingDay + 1;
    private Rect NextTurnRect => new(rightNavigationRect.xMax-202, rightNavigationRect.y-64, 202, 50);

    private void PrepareTurnWorld(bool legacy, bool resuming=false)
    {
        settings.tutorial=false;
        playerTeams.garrisonOnly=DistrictMode;
        if(DistrictMode) playerTeams.OnAssignment=AssignedUnit;
        if (campaign != null) campaign.tutorial=null;
        missionManager?.RetireTutorialOrder(lessonOrder);
        lessonOrder=null;
        tavernSystems.Clear();
        if (legacy)
        {
            pendingPactDay=0;
            playerTeams.TechnologyTree.MigrateStationLevels();
            craftBlessing.ConvertLegacyDurations();
            worldTimeSeconds=Mathf.FloorToInt(SiteTime)*CityEconomy.GameDayDurationSeconds;
        }
        // 地区地图以出生城市为基地。旧档按出生位置取最近的城市。原有基地和所属势力不变。
        if (playerTeams.BaseCity==null)
        {
            var city=world.regionCities.Where(c=>c!=null && c.IsSettlement)
                .OrderBy(c=>NpcPolicy.Distance(activeTeam.currentTile,c.tile)).FirstOrDefault();
            if (city!=null) playerTeams.SetBaseCity(city,TileCenter(city.tile));
        }
        if (playerTeams.Base!=null) playerTeams.Base.Bag=inventory;
        foreach(var team in playerTeams.Teams)
        {
            team.CancelMovement();
            if ((!resuming || legacy) && playerTeams.BaseCity!=null && team.encounter==null)
            {
                team.StopGathering();
                team.currentTile=playerTeams.BaseCity.tile;
            }
            team.displayPos=TileCenter(team.currentTile);
        }
        var artisans=playerTeams.Teams.SelectMany(t=>t.Characters.Members)
            .Where(c=>c.HasProductionProfession).ToList();
        // 新档由铁匠铺单独保存工匠。旧版工位和队伍可能指向同一个人。
        var saved=blacksmithWorkshop.Artisan;
        if (saved!=null && saved.HasProductionProfession && !artisans.Contains(saved)) artisans.Add(saved);
        var smith=artisans.FirstOrDefault(c=>c.id=="character_004") ??
            artisans.FirstOrDefault(c=>c.id==SmithId) ?? artisans.FirstOrDefault();
        if (smith==null)
        {
            smith=CharacterRegistry.CreateInstance("character_004");
            ArtisanGrowth.Train(smith,"production_forging_forging_1");
        }
        // 合并旧档的多名工匠，不丢已学的高阶技能，不重复消耗原角色的技能点。
        foreach (var other in artisans)
        {
            if (other==smith) continue;
            smith.productionExperience=Math.Max(smith.productionExperience,other.productionExperience);
            foreach (var skill in other.skills.Where(s=>s!=null && s.type==SkillType.Production))
            {
                var known=smith.skills.Find(s=>s.id==skill.id);
                if (known!=null) known.level=Math.Max(known.level,skill.level);
                else
                {
                    var copy=skill.Copy();
                    copy.trainingPoints=0;
                    smith.skills.Add(copy);
                }
            }

        }
        foreach(var team in playerTeams.Teams)
        {
            foreach(var worker in artisans) team.Characters.Remove(worker);
            team.Characters.SelectRole(CharacterRole.Hero);
        }
        if (artisans.Count>1) smith.Normalize();
        playerTeams.TechnologyTree.MergeStationLevels();
        ArtisanGrowth.RestoreTalents(smith);
        if(!legacy && !resuming && !districtShowcase && !InventoryShowcase && openingMaster!=ArtisanMaster.None)
            MasterRoster.Apply(smith,openingMaster);
        openingMaster=ArtisanMaster.None;
        blacksmithWorkshop.BindArtisan(smith);
        MigrateShop(smith);
        if(playerTeams.Base!=null) playerTeams.Base.WorkshopArtisan=()=>blacksmithWorkshop.Artisan;
        inventory.UseArtisanScroll=()=>
        {
            if (!inventory.TryConsumeItem(ItemRegistry.ArtisanScroll,1)) return;
            smith.scrollSkillPoints++;
            notice=$"{smith.displayName} 获得 1 点工匠技能点，当前可用 {ArtisanGrowth.Points(smith)} 点。";
        };
    }

    private Texture2D workshopAlerts;
    private static readonly RectInt[] workshopBadgeSprites={
        new(17,17,598,598),new(628,17,598,598),new(17,616,598,598),new(628,616,598,598)
    };
    private bool WorkshopBadge(Rect r,int artwork,string hint,bool? active=null,int count=0)
    {
        bool hover=GUI.enabled && r.Contains(Event.current.mousePosition);
        if(hover) craftTip=hint;
        if(Event.current.type==EventType.Repaint)
        {
            var previous=GUI.color;
            if(hover || active!=false)
                partySkin.Glow(r.center,r.width*1.55f,new Color(1,.74f,.18f,hover?1:.58f));
            if(active==false && !hover) GUI.color*=new Color(.82f,.78f,.75f,.93f);
            if(artwork<0)
            {
                PartySkin.Fill(r,PartySkin.Gold,r.width*.5f);
                PartySkin.Fill(PartySkin.Inset(r,2),new Color32(27,66,63,255),r.width*.5f-2);
                DrawOrderArt(PartySkin.Inset(r,4),OrderArt.Execute);
            }
            else
            {
                workshopAlerts??=Resources.Load<Texture2D>("UI/WorkshopAlerts");
                RailArt(r,workshopAlerts,1254,1254,workshopBadgeSprites[artwork]);
            }
            GUI.color=previous;
            if(active==true) PartySkin.CheckMark(AtCenter(r.max-Vector2.one*7,38,38));
            if(count>1 || artwork==1 && count==1) partySkin.OutlinedValue(r.max-Vector2.one*6,20,count.ToString(),PartySkin.Cream);
        }
        return GUI.Button(r,GUIContent.none,GUIStyle.none);
    }

    private static Rect NoticeSlot(Rect turn,int index) =>
        new(turn.xMax-59,turn.y-64-index*62,56,56);

    private bool OverTurnNotices(Vector2 point)
    {
        if(blacksmithWorkshop==null || point.x<NextTurnRect.xMax-59 || point.y>=NextTurnRect.y) return false;
        int count=(blacksmithWorkshop.PendingEnchant!=null ? 1 : 0) +
            (BlacksmithFunctionRules.Stations.Any(blacksmithWorkshop.NeedsStart) ? 1 : 0);
        for(int i=0;i<count;i++) if(NoticeSlot(NextTurnRect,i).Contains(point)) return true;
        return false;
    }

    private void DrawRuneNotice(Rect rect)
    {
        int count=blacksmithWorkshop.PendingRuneCount;
        if(count>0 && WorkshopBadge(rect,1,$"附魔完成 · {blacksmithWorkshop.PendingRuneOrders} 件装备，待选 {count} 枚符文",count:count))
            ResumeRune(blacksmithWorkshop.PendingEnchant);
    }

    private void DrawTurnNotices(Rect turn,bool shop)
    {
        int n=0,waiting=0,packed=0;
        foreach(var station in BlacksmithFunctionRules.Stations)
        {
            if(blacksmithWorkshop.NeedsStart(station)) waiting++;
            foreach(var order in blacksmithWorkshop.GetQueue(station))
                if(!order.pendingEngrave && order.Progress>=1) packed++;
        }
        if(blacksmithWorkshop.PendingEnchant!=null) DrawRuneNotice(NoticeSlot(turn,n++));
        if(waiting>0 && WorkshopBadge(NoticeSlot(turn,n++),-1,$"执行待开工的队列 · {waiting} 个工位",count:waiting))
        {
            foreach(var station in BlacksmithFunctionRules.Stations)
                if(blacksmithWorkshop.NeedsStart(station)) blacksmithWorkshop.StartQueue(station);
            craftTip=null;
        }
        if(!shop) return;
        if(packed>0 && WorkshopBadge(NoticeSlot(turn,n++),2,"仓库已满 · 打开背包腾出空间",count:packed))
            OpenCityTool(CityTool.Bag);
        if(progression.choices.Count>0 && WorkshopBadge(NoticeSlot(turn,n),3,"领取成长奖励",count:progression.choices.Count))
            shopOverlay=ShopOverlay.Rewards;
    }

    private void DrawNextTurn()
    {
        var rect=NextTurnRect;
        if(!MapOverlayOpen) DrawTurnNotices(rect,false);
        bool enabled=GUI.enabled;
        bool fighting=battleEncounters.Count>0;
        GUI.enabled=enabled && !fighting && !nextTurnRequested && !MapOverlayOpen;
        if(ledger.lastDay>0 && partySkin.Button(new Rect(rect.x-103,rect.y+4,96,42),"结算报告")) reportOpen=true;
        if (partySkin.Button(rect,fighting?"交战中":$"下一回合   ·   第 {Today+1} 天",true))
            nextTurnRequested=true;
        GUI.enabled=enabled;
    }

    // 只放行基地铁匠铺的默认页面，工艺、访客和其他城内弹窗仍然拦截换回合。
    private bool AtShopTurn => cityInterfaceOpen && blacksmithInterfaceOpen &&
        cityInterfaceLocation==playerTeams.BaseCity && !tradeHallOpen && cityTool==CityTool.None &&
        selectedBlacksmithFunction<0 && !blueprintUpgradeOpen && selectedRequest==null &&
        shopOverlay is ShopOverlay.None or ShopOverlay.EndTurn;
    private bool CanAdvanceDay => pendingPactDay==0 && battleEncounters.Count==0 && decision==null &&
        !NonCityOverlayOpen && (!cityInterfaceOpen || AtShopTurn) && activeBottomTab<0 &&
        !reportOpen && RunePrompt==null && !CompletionOpen;

    private void DrawShopTurnButton(Rect view)
    {
        var button=new Rect(view.xMax-166,view.yMax-72,149,54);
        Mark(Hint.Day,button);
        if(shopOverlay==ShopOverlay.None) DrawTurnNotices(button,true);
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && !nextTurnRequested && CanAdvanceDay;
        bool hover=GUI.enabled && button.Contains(Event.current.mousePosition);
        if(hover) craftTip=$"结束第 {Today} 天，结算工艺与领地事务。";
        DrawChoiceBackground(button,GUI.enabled,hover);
        var label=PartySkin.Inset(button,7);
        if(GUI.enabled)
        {
            HallGlyph(new Rect(button.x+14,button.center.y-17,34,34),Seal.Time);
            label.xMin+=34;
            DrawRibbonName(label,"下一回合");
        }
        else GUI.Label(label,battleEncounters.Count>0?"交战中":"下一回合",partySkin.strong);
        if(GUI.Button(button,GUIContent.none,GUIStyle.none))
        {
            craftTip=null;
            shopOverlay=ShopOverlay.EndTurn;
        }
        GUI.enabled=enabled;
    }

    private void DrawShopTurnConfirm(Rect view)
    {
        var panel=AtCenter(view.center,500,246);
        StockLedger.Board(panel,panel.y+78,panel.yMax-81);
        HallGlyph(new Rect(panel.x+34,panel.y+15,48,48),Seal.Time);
        GUI.Label(new Rect(panel.x+96,panel.y+19,325,40),$"结束第 {Today} 天？",partySkin.heading);
        GUI.Label(new Rect(panel.x+35,panel.y+90,440,30),"将使用剩余产能处理队列，随后结算本回合。",partySkin.body);
        int left=visitors.RingsLeft(Today);
        GUI.Label(new Rect(panel.x+35,panel.y+122,440,28),left>0 ?
            $"还有 {left} 次摇铃机会未使用，剩余次数不会累积。" : "下一回合将恢复摇铃次数。",partySkin.body);
        if(WorkshopCards.CloseButton(LedgerCloseArea(panel,78)) ||
           WorkshopChoice(new Rect(panel.x+41,panel.yMax-63,185,42),"取消"))
        {
            shopOverlay=ShopOverlay.None;
            return;
        }
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && CanAdvanceDay && !nextTurnRequested;
        Mark(Hint.Confirm,new Rect(panel.xMax-226,panel.yMax-63,185,42));
        if(WorkshopChoice(new Rect(panel.xMax-226,panel.yMax-63,185,42),$"进入第 {Today+1} 天",true))
        {
            shopOverlay=ShopOverlay.None;
            nextTurnRequested=true;
        }
        GUI.enabled=enabled;
    }

    // 进度只跨过已经完成的结算节点。报告和交互等进度条收完才开放。
    private float handoffTime;
    private int handoffFrom;
    private bool handoffSettled;
    private GUIStyle handoffLabel;

    private void AdvanceHandoff(float seconds)
    {
        handoffTime+=Mathf.Min(seconds,.09f);
        if(!handoffSettled && handoffTime>=.28f)
        {
            presentTurn=true;
            handoffSettled=BeginNextTurn();
            if(!handoffSettled) { presentTurn=false;handoffFrom=0; }
        }
        if(handoffTime>=.94f) handoffFrom=0;
    }

    private void PaintHandoff(Rect view)
    {
        if(Event.current.type!=EventType.Repaint) return;
        EnsureStyles();
        bool enabled=GUI.enabled;
        GUI.enabled=false;
        try { DrawGameplay(); }
        finally { GUI.enabled=enabled; }
        DrawHandoffBar(view);
    }
    private void DrawHandoffBar(Rect view)
    {
        PartySkin.Fill(view,new Color32(8,19,20,178));
        float t=handoffSettled ? Mathf.SmoothStep(.35f,1,(handoffTime-.28f)/.52f) :
            Mathf.SmoothStep(.025f,.35f,handoffTime/.28f);
        var frame=AtCenter(view.center,560,148);
        PartySkin.Fill(PartySkin.Inset(frame,-5),new Color32(22,14,10,220),23);
        PartySkin.Fill(frame,Trim,19);
        PartySkin.Fill(PartySkin.Inset(frame,3),JadeInk,16);
        var channel=new Rect(frame.x+44,frame.y+79,frame.width-88,19);
        PartySkin.Fill(PartySkin.Inset(channel,-3),new Color32(140,99,55,255),12);
        PartySkin.Fill(channel,new Color32(7,20,21,255),10);
        var fill=PartySkin.Inset(channel,2);
        fill.width*=t;
        PartySkin.Fill(fill,new Color32(37,165,122,255),8);
        PartySkin.Fill(new Rect(fill.x,fill.y,fill.width,7),new Color32(109,235,174,255),5);
        partySkin.Glow(new Vector2(fill.xMax,fill.center.y),74,new Color(1,.86f,.35f,.95f));
        for(int i=0;i<=4;i++)
        {
            var pos=new Vector2(channel.x+channel.width*i/4,channel.center.y);
            BubbleDiamond(pos,17,new Color32(98,67,33,255));
            BubbleDiamond(pos,12,t>=i/4f?new Color32(255,235,149,255):new Color32(80,89,74,255));
        }
        handoffLabel??=PartySkin.Label(24,new Color32(255,229,173,255),true,true);
        GUI.Label(new Rect(frame.x,frame.y+18,frame.width,43),$"第 {handoffFrom} 天     ◆     第 {handoffFrom+1} 天",handoffLabel);
        HallGlyph(new Rect(frame.x+60,frame.y+16,48,48),Seal.Time);
        GUI.Label(new Rect(frame.xMax-115,frame.y+23,79,35),Mathf.FloorToInt(100*t)+"%",WorkshopCards.Notice);
        GUI.Label(new Rect(frame.x,frame.y+106,frame.width,30),
            !handoffSettled?"清点工艺与库存":t<.84f?"整理领地与商铺账目":"新的一天开始了",WorkshopCards.Notice);
    }

    private bool BeginNextTurn()
    {
        if (!CanAdvanceDay || skipExitSave) return false;
        inventory.CollectPending();
        FinishWorkshopDay();
        SettleTurnAfterProduction();
        return true;
    }

    private void SettleTurnAfterProduction()
    {
        if(DistrictMode)
        {
            var history=missionManager.lordPower??=new();
            history.Add(LordPower());
            if(history.Count>10)history.RemoveAt(0);
        }
        BeginTurnSummary();
        ClearMapSelection();
        selectedRequest=null;
        blacksmithWorkshop.CollectFinished(inventory);
        CompleteTurn();
    }

    private void CompleteTurn()
    {
        pendingPactDay=0;
        confirmSettlement=false;
        float day=CityEconomy.GameDayDurationSeconds;
        float end=(Mathf.FloorToInt(SiteTime)+1)*day;
        if(DistrictMode)
        {
            // 驻军行动可能先结束派遣，结算前记录参战名单。
            MarkActiveAssignments();
            RunDistrictOrders();
            RecoverGarrison();
        }
        else playerTeams.TickBaseRecovery(day);
        if (campaign!=null) campaign.elapsedSeconds+=CityEconomy.NormalModeDayDurationSeconds;
        // 旧地图沿用已有行为和移动间隔。仅在交接回合期间推进，避免每个回合只迈一步。
        if (!DistrictMode)
        {
            float start=worldTimeSeconds;
            for (int i=0;i<Mathf.CeilToInt(end-start);i++)
            {
                worldTimeSeconds=start+i;
                TickNpcMovement();
            }
        }
        SettleShop();
        worldTimeSeconds=end;
        AdvanceIndustries();
        UpdateGuilds();
        TickCalendar();
        TickSites();
        TickConvoys(day);
        TickPlayerProjects();
        TickDailyFactionIncome();
        TickFactionRecruitment();
        if (!DistrictMode) { TickCityPatrols(); DispatchScouts(); }
        foreach (var team in playerTeams.Teams) StopPlayerGatheringIfUnavailable(team);
        TickGatheringSessions(day);
        int dayIndex=Mathf.FloorToInt(SiteTime);
        if (!DistrictMode) campManager?.ProcessThroughDay(dayIndex,true);
        missionManager?.ProcessThroughDay(dayIndex);
        int penalty=missionManager?.ConsumePendingGoldPenalty() ?? 0;
        if (penalty>0)
        {
            gold=Math.Max(0,gold-penalty);
            notice=$"任务过期，支付违约金 {penalty} 金币。";
        }
        foreach (var team in playerTeams.Teams)
            if (team.IsDeployed && team.encounter==null) ResolveWarbandEncounters(team);
        if(DistrictMode)
        {
            PublishDistrictEvents(false);
            // 跨回合任务即使今天稍后撤回，也已占用了新回合。
            MarkActiveAssignments();
        }
        RefreshVisitors();
        UpdateExploration();
        FinishTurnSummary();
        // 今日订单只能用今日实际入库的装备。结算报告封账后才重置三组工艺的次日产能。
        blacksmithWorkshop.BeginDay();
        UnlockLessonBench();
        WelcomeLessonHero();
        SavePlayerTeams();
    }

}
