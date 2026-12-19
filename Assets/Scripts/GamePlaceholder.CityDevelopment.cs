using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class CityDevelopmentSave
{
    public int x, y, remaining;
    [System.Runtime.Serialization.OptionalField] public float nextRemoteOrder;
    [System.Runtime.Serialization.OptionalField] public List<MarketGood> regularStock;
    [System.Runtime.Serialization.OptionalField] public string ownerId;
    [System.Runtime.Serialization.OptionalField] public List<string> recruitment;
    [System.Runtime.Serialization.OptionalField] public string recruitmentSite;
    [System.Runtime.Serialization.OptionalField] public float recruitmentFinishDay, recruitmentDuration;
    [System.Runtime.Serialization.OptionalField] public Dictionary<string, int> playerRecruits;
    [System.Runtime.Serialization.OptionalField] public int supplyBalance, serial;
    [System.Runtime.Serialization.OptionalField] public List<MarketGood> miningGoods;
    [System.Runtime.Serialization.OptionalField] public List<MarketGood> battleGoods;
    [System.Runtime.Serialization.OptionalField] public int nextMaterialDay;
    [System.Runtime.Serialization.OptionalField] public List<MarketGood> materialGoods;
    public long funds;
    public CityProject project;
    public List<CityBuilding> buildings;
}

public sealed partial class GamePlaceholder
{
    private float previousBuildingDays;
    private float WorldDays => previousBuildingDays + SiteTime;
    private int BuildingDay => Mathf.FloorToInt(WorldDays);
    private int ConstructionReduction => CityProject.Reduction(activeTeam, playerTeams?.TechnologyTree);
    private List<CityDevelopmentSave> savedCities;

    private void SaveCities(PlayerTeamSystem.Snapshot snapshot)
    {
        snapshot.buildingDays = previousBuildingDays + SiteTime;
        snapshot.cities = new();
        snapshot.npcWorld = CaptureNpcWorld();
        foreach (var city in world.regionCities)
        {
            int remaining = city.project == null ? 0 : city.project.deadline - BuildingDay;
            foreach (var m in missionManager.Accepted)
                if (m.project != null && m.project == city.project) remaining = m.expiresDay - Mathf.FloorToInt(SiteTime);
            var recruitment = new List<string>();
            var system = GetOrCreateCityBuildingSystem(city);
            foreach (var def in RecruitmentBuildingRegistry.FindByRace(city.race))
                if (system.IsBuilt(def.id)) recruitment.Add(def.id);
            snapshot.cities.Add(new CityDevelopmentSave
            {
                x = city.tile.x, y = city.tile.y, buildings = city.buildings,
                ownerId = city.ownerFactionId, recruitment = recruitment, supplyBalance = city.supplyBalance,
                playerRecruits = system.CaptureRecruits(BuildingDay),
                recruitmentSite = system.Construction?.id, recruitmentFinishDay = system.FinishDay,
                recruitmentDuration = system.Duration,
                serial = cityPatrolSerials.TryGetValue(city, out int serial) ? serial : 1,
                nextMaterialDay = city.nextMaterialDay, nextRemoteOrder = city.nextRemoteOrder,
                regularStock = city.marketRefreshDay < 0 ? null :
                    city.marketGoods.FindAll(g => !g.BatchMaterial && !g.fromMine && !g.fromBattle),
                materialGoods = city.marketGoods.FindAll(g => g.BatchMaterial),
                miningGoods = city.marketGoods.FindAll(g => g.fromMine),
                battleGoods = city.marketGoods.FindAll(g => g.fromBattle),
                funds = FactionRegistry.Find(city.ownerFactionId).treasury,
                project = city.project, remaining = Math.Max(0, remaining)
            });
        }
    }

    // 在野怪营地和临时地点生成前恢复占地，避免读档时把新地点刷在建筑或工地上。
    private void RestoreCities()
    {
        if (savedCities == null) return;
        bool restoreNpc = RestoreNpcWorld();
        foreach (var data in savedCities)
        {
            var city = world.regionCities.Find(c => c.tile.x == data.x && c.tile.y == data.y);
            if (city == null) continue;
            if (restoreNpc)
            {
                city.supplyBalance = data.supplyBalance;
                city.nextRemoteOrder = data.nextRemoteOrder;
                if (data.regularStock != null)
                {
                    city.marketGoods.Clear();
                    city.marketGoods.AddRange(data.regularStock);
                    city.marketRefreshDay = 0;
                }
                // 空列表表示本批已售罄。旧档缺字段则按当前世界日生成首批。
                if (data.materialGoods != null)
                {
                    city.nextMaterialDay = data.nextMaterialDay;
                    city.marketGoods.AddRange(data.materialGoods);
                }
                cityPatrolSerials[city] = data.serial;
                var system = GetOrCreateCityBuildingSystem(city);
                foreach (var id in data.recruitment) system.ForceBuild(id);
                system.RestoreRecruits(data.playerRecruits, BuildingDay);
                system.RestoreConstruction(data.recruitmentSite, data.recruitmentFinishDay, data.recruitmentDuration, WorldDays);
            }
            var owner = FactionRegistry.Find(city.ownerFactionId);
            owner.treasury = data.funds;
            foreach (var b in data.buildings)
            {
                if (!b.Attach(world, city)) continue;
                if (b.kind == CityBuildingKind.Barracks && b.garrison != null)
                {
                    UnitRegistry.RestoreEquipmentRules(b.garrison);
                    Station(b, b.garrison);
                }
            }
            if (restoreNpc && (data.miningGoods?.Count > 0 || data.battleGoods?.Count > 0))
            {
                RefreshCityMarket(city);
                if (data.miningGoods != null) city.marketGoods.AddRange(data.miningGoods);
                if (data.battleGoods != null) city.marketGoods.AddRange(data.battleGoods);
            }
            if (data.project == null) continue;
            if (data.project.accepted) data.project.acceptedDays = data.remaining;
            data.project.city = city;
            if (!data.project.Valid(world)) { owner.treasury += data.project.Budget; continue; }
            city.project = data.project;
            if (city.project.Building) city.project.MarkSite(world);
            else if (!city.project.accepted && city.project.deadline >= 0)
                city.project.deadline = BuildingDay + data.remaining;
        }
        savedCities = null;
        savedNpcWorld = null;
    }

    private void StartCityDevelopment()
    {
        if (settings.IsTestScenario) return;
        foreach (var city in world.regionCities)
        {
            if (city.project != null)
            {
                if (!city.project.accepted && (city.project.Building || city.project.deadline < 0)) continue;
                int remaining = city.project.accepted ? city.project.acceptedDays : city.project.deadline - BuildingDay;
                missionManager.PublishProject(city.project, 0, remaining);
            }
            else if (previousBuildingDays == 0) PlanCityProject(city, 0);
        }
    }

    private IEnumerable<Vector2Int> CityPlots(WorldLocation city)
    {
        foreach (var entry in SiteTiles(city.tile, 12, minimumDistance: 1)) yield return entry.tile;
    }

    private void PlanCityProject(WorldLocation city, int day)
    {
        var owner = FactionRegistry.Find(city.ownerFactionId);
        if (owner == null || owner.isPlayer || city.project != null) return;
        var rng = new System.Random(settings.seed ^ city.tile.x * 12377 ^ city.tile.y * 937 ^ BuildingDay * 7919);
        // 仅影响 NPC 选址优先级。军营始终不参与城外名额校验。
        int posts = 1 + GetCityGarrisonTeamCount(city) / 10;
        var p = CityProject.Choose(world, city, BuildingDay, rng, CityPlots(city), owner.treasury, posts);
        if (p == null) return;
        owner.treasury -= p.Budget;
        city.project = p;
        if (rng.Next(3) == 0)
            missionManager.PublishProject(p, day, CityProject.TenderDays - 1);
        else if (!p.Start(world, BuildingDay, null, 0, out _))
            CancelProject(p);
    }

    private void TickCityDevelopment(int day)
    {
        foreach (var city in world.regionCities)
        {
            GetOrCreateCityBuildingSystem(city).FinishConstruction(BuildingDay);
            foreach (var b in city.buildings)
                if (b.kind == CityBuildingKind.Barracks) FillBarracks(b);
            var project = city.project;
            if (project == null)
            {
                if ((city.tile.x + city.tile.y + BuildingDay) % 3 == 0) PlanCityProject(city, day);
                continue;
            }
            if (project.accepted) continue;
            if (project.Due(WorldDays)) FinishProject(project, day, null);
            else if (!project.Building && BuildingDay > project.deadline &&
                     !project.Start(world, BuildingDay, null, 0, out _)) CancelProject(project);
        }
    }

    private void CancelProject(CityProject project)
    {
        if (project.site != null && selectedLocation == project.site) ClearMapSelection();
        project.ClearSite(world);
        FactionRegistry.Find(project.city.ownerFactionId).treasury += project.Budget;
        project.city.project = null;
    }

    // 玩家可在任意时刻交料，减时后的工期精确到游戏日的小数部分。
    private void TickPlayerProjects()
    {
        foreach (var system in cityBuildingSystems.Values)
            if (system.Construction != null) system.FinishConstruction(WorldDays);
        if (missionManager == null) return;
        for (int i = missionManager.Accepted.Count - 1; i >= 0; i--)
        {
            var mission = missionManager.Accepted[i];
            if (mission.project?.Due(WorldDays) == true && mission.publisher.project == mission.project)
                FinishProject(mission.project, Mathf.FloorToInt(SiteTime), mission);
        }
    }

    private void FinishProject(CityProject project, int day, MissionInstance mission)
    {
        var completed = project.Complete(world, WorldDays, out var message);
        if (completed == null)
        {
            CancelProject(project);
            return;
        }
        BuildingCompleted(completed, day);
        if (mission == null) return;
        mission.submittedQuantity = 1;
        mission.state = MissionState.ReadyToTurnIn;
        if (!missionManager.TrySettle(mission, out var reward, out _)) return;
        campaign?.Deliver(mission.rank, 1);
        GrantMissionReward(reward, mission.publisher);
        notice = $"{message}，获得 {reward.Summary()}";
        if (selectedMission == mission) selectedMission = null;
        if (selectedActiveMission == mission) selectedActiveMission = null;
    }

    private void BuildingCompleted(CityBuilding building, int day)
    {
        if (building.kind == CityBuildingKind.Barracks) FillBarracks(building);
        if (building.kind == CityBuildingKind.Guild) missionManager.AddGuildOrders(building.city, day);
        if (building.city.marketRefreshDay == day)
            SupplyBuilding(building, new System.Random(settings.seed ^ BuildingDay ^ building.x * 751 ^ building.y),
                building.level - 1);
    }

    private void DeliverProject(MissionInstance mission)
    {
        if (TeamBag == null || !missionManager.IsAccepted(mission) || mission.publisher != cityInterfaceLocation) return;
        if (!mission.project.Start(world, WorldDays, TeamBag, ConstructionReduction, out missionNotice)) return;
        mission.expiresDay = Mathf.CeilToInt(SiteTime + mission.project.durationDays);
    }

    private void Station(CityBuilding b, GameUnit unit)
    {
        var guard = new MapWarband($"barracks_{b.x}_{b.y}", FactionRegistry.Find(b.city.ownerFactionId),
            b.Tile, b.city.name + "军营驻军") { isGarrison = true, homeLocation = b.marker };
        guard.TryAddUnit(unit);
        mapWarbands.Add(guard);
        b.garrison = unit;
    }

    private void FillBarracks(CityBuilding b)
    {
        var owner = FactionRegistry.Find(b.city.ownerFactionId);
        if (FindCityGarrison(owner, b.marker) != null ||
            battleEncounters.Exists(e => e.SourceWarband?.homeLocation == b.marker)) return;
        var source = FindCityGarrison(owner, b.city);
        if (source == null || source.FormationCount < 2) return;
        for (int i = source.FormationCount - 1; i >= 0; i--)
        {
            var unit = source.Members[i];
            if (unit.formationCount <= 0 || missionManager.HasOrder(unit)) continue;
            source.RemoveUnitAt(i);
            Station(b, unit);
            return;
        }
    }
}
