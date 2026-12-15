using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class CityDevelopmentSave
{
    public int x, y, remaining;
    public long funds;
    public CityProject project;
    public List<CityBuilding> buildings;
}

public sealed partial class GamePlaceholder
{
    private float previousBuildingDays;
    private int BuildingDay => Mathf.FloorToInt(previousBuildingDays + SiteTime);
    private List<CityDevelopmentSave> savedCities;

    private void SaveCities(PlayerTeamSystem.Snapshot snapshot)
    {
        snapshot.buildingDays = previousBuildingDays + SiteTime;
        snapshot.cities = new();
        foreach (var city in world.regionCities)
        {
            int remaining = city.project == null ? 0 : city.project.deadline - BuildingDay;
            foreach (var m in missionManager.Accepted)
                if (m.project != null && m.project == city.project) remaining = m.expiresDay - Mathf.FloorToInt(SiteTime);
            snapshot.cities.Add(new CityDevelopmentSave
            {
                x = city.tile.x, y = city.tile.y, buildings = city.buildings,
                funds = FactionRegistry.Find(city.ownerFactionId).treasury,
                project = city.project, remaining = Math.Max(0, remaining)
            });
        }
    }

    // 在野怪营地和临时地点生成前恢复占地，避免读档时把新地点刷在建筑或工地上。
    private void RestoreCities()
    {
        if (savedCities == null) return;
        foreach (var data in savedCities)
        {
            var city = world.regionCities.Find(c => c.tile.x == data.x && c.tile.y == data.y);
            if (city == null) continue;
            var owner = FactionRegistry.Find(city.ownerFactionId);
            owner.treasury = data.funds;
            foreach (var b in data.buildings)
            {
                if (!b.Attach(world, city)) continue;
                if (b.kind == CityBuildingKind.Barracks && b.garrison != null) Station(b, b.garrison);
            }
            if (data.project == null) continue;
            if (data.project.accepted) data.project.acceptedDays = data.remaining;
            data.project.city = city;
            if (!data.project.Valid(world)) { owner.treasury += data.project.Budget; continue; }
            city.project = data.project;
            if (!city.project.accepted) city.project.deadline = BuildingDay + data.remaining;
        }
        savedCities = null;
    }

    private void StartCityDevelopment()
    {
        if (settings.IsTestScenario) return;
        foreach (var city in world.regionCities)
        {
            if (city.project != null)
            {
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
        p.StockMarket();
        missionManager.PublishProject(p, day, p.deadline - BuildingDay);
    }

    private void TickCityDevelopment(int day)
    {
        foreach (var city in world.regionCities)
        {
            foreach (var b in city.buildings)
                if (b.kind == CityBuildingKind.Barracks) FillBarracks(b);
            var project = city.project;
            if (project == null)
            {
                if ((city.tile.x + city.tile.y + BuildingDay) % 3 == 0) PlanCityProject(city, day);
                continue;
            }
            if (project.accepted || BuildingDay <= project.deadline) continue;
            var completed = project.Complete(world, null, out _);
            if (completed == null)
            {
                FactionRegistry.Find(city.ownerFactionId).treasury += project.Budget;
                city.project = null;
                continue;
            }
            BuildingCompleted(completed, day);
        }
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
        var building = mission.project.Complete(world, TeamBag, out missionNotice);
        if (building == null) return;
        mission.submittedQuantity = 1;
        mission.state = MissionState.ReadyToTurnIn;
        BuildingCompleted(building, Mathf.FloorToInt(SiteTime));
        if (!missionManager.TrySettle(mission, out var reward, out _)) return;
        campaign?.Deliver(mission.rank, 1);
        ApplyMissionReward(reward);
        missionNotice += $"，获得 {reward.Summary()}";
        selectedMission = null;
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
