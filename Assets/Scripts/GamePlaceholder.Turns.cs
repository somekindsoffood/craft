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
        smith.skills.RemoveAll(s=>s!=null && s.type==SkillType.Production && ArtisanGrowth.RetiredSpeed(s.id));
        if(!legacy && !resuming && !districtShowcase && !VisitorShowcase && settings.testScenario!=TeamShowcaseId && openingMaster!=ArtisanMaster.None)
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

    private void DrawNextTurn()
    {
        var rect=NextTurnRect;
        bool enabled=GUI.enabled;
        bool fighting=battleEncounters.Count>0;
        GUI.enabled=enabled && !fighting && !nextTurnRequested && !MapOverlayOpen;
        if(ledger.lastDay>0 && partySkin.Button(new Rect(rect.x-103,rect.y+4,96,42),"结算报告")) reportOpen=true;
        if (partySkin.Button(rect,fighting?"交战中":$"下一回合   ·   第 {Today+1} 天",true))
            nextTurnRequested=true;
        GUI.enabled=enabled;
    }

    private bool BeginNextTurn()
    {
        if (pendingPactDay!=0 || battleEncounters.Count>0 || decision!=null || MapOverlayOpen ||
            activeBottomTab>=0 || skipExitSave) return false;
        if(DistrictMode)
        {
            var history=missionManager.lordPower??=new();
            history.Add(LordPower());
            if(history.Count>10)history.RemoveAt(0);
        }
        BeginTurnSummary();
        ClearMapSelection();
        inventory.CollectPending();
        blacksmithWorkshop.FinishDay(inventory);
        selectedRequest=null;
        blacksmithWorkshop.CollectFinished(inventory);
        CompleteTurn();
        return true;
    }

    private void CompleteTurn()
    {
        pendingPactDay=0;
        confirmSettlement=false;
        float day=CityEconomy.GameDayDurationSeconds;
        float end=(Mathf.FloorToInt(SiteTime)+1)*day;
        if(DistrictMode) RunDistrictOrders();
        if(DistrictMode) RecoverGarrison();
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
        craftBlessing.FinishDay();
        if(DistrictMode) PublishDistrictEvents(false);
        RefreshVisitors();
        UpdateExploration();
        FinishTurnSummary();
        // 今日订单只能用今日实际入库的装备。结算报告封账后才重置三组工艺的次日产能。
        blacksmithWorkshop.BeginDay();
        SavePlayerTeams();
    }

}
