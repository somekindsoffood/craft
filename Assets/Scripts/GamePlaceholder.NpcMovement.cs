using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private readonly List<MapWarband> movingForces = new();

    private void StopMarch(MapWarband force)
    {
        force.objective = null;
        force.pursuit = null;
        force.patrolStepActive = false;
        force.patrolPath.Clear();
        force.displayPosition = TileCenter(force.tile);
        force.patrolIdleUntil = worldTimeSeconds + 3;
    }

    private void ReleaseMine(MapWarband force)
    {
        WorldLocation mine = null;
        foreach (var pair in patrolGatherers)
            if (pair.Value == force) { mine = pair.Key; break; }
        if (mine == null) return;
        mine.gathering.occupied = false;
        mine.gathering.cycleElapsedSeconds = 0;
        patrolGatherers.Remove(mine);
    }

    private bool MineAvailable(MapWarband force, WorldLocation mine)
    {
        if (mine.playerOnly || mine.gathering == null || mine.gathering.IsDepleted || mine.gathering.Expired || mine.events?.Fighting == true ||
            mine.events != null && mine.events.Pending != LocationEventKind.None) return false;
        if (!mine.gathering.occupied) return true;
        return patrolGatherers.TryGetValue(mine, out var other) && force.faction.IsEnemy(other.faction.id);
    }

    private bool MarchValid(MapWarband force)
    {
        if (force.pursuit != null)
            return !ReservedCamp(force.pursuit) && mapWarbands.Contains(force.pursuit) && force.faction.IsEnemy(force.pursuit.faction.id) &&
                force.pursuit.CanFight;
        var goal = force.objective;
        if (goal == null || goal == force.homeLocation) return true;
        if (!world.locations.Contains(goal)) return false;
        return goal.gathering != null ? MineAvailable(force, goal) : force.faction.IsEnemy(goal.ownerFactionId);
    }

    private void TickNpcMovement()
    {
        // 战斗、占领和灭亡都可能在本次推进中移除其它队伍。
        movingForces.Clear();
        foreach (var force in mapWarbands)
            if (force.Mobile && (force.faction.ActiveCity || force.homeLocation?.camp != null) && force.idleUntilDay <= BuildingDay &&
                !patrolGatherers.ContainsValue(force) && worldTimeSeconds >= force.patrolIdleUntil)
                movingForces.Add(force);

        foreach (var force in movingForces)
        {
            if (!mapWarbands.Contains(force) || !force.Mobile || !force.CanFight) continue;
            if (!force.patrolStepActive)
            {
                if (force.homeLocation?.camp != null) WanderNearCamp(force);
                else PlanMarch(force);
                continue;
            }
            float t = Mathf.Clamp01((worldTimeSeconds - force.patrolStepStart) / force.moveSecondsPerTile);
            force.displayPosition = Vector2.Lerp(TileCenter(force.patrolFromTile), TileCenter(force.patrolToTile), t);
            if (t < 1) continue;
            force.tile = force.patrolToTile;
            force.patrolStepActive = false;
            if (force.homeLocation?.camp != null)
            {
                force.patrolIdleUntil = worldTimeSeconds + 4f;
                continue;
            }
            if (!MarchValid(force)) { StopMarch(force); continue; }
            if (mapWarbands.Exists(a => a.tile == force.tile && a.faction.IsEnemy(force.faction.id) && a.CanFight))
                ResolveArrival(force);
            else if (force.pursuit != null && (force.patrolPath.Count == 0 ||
                NpcPolicy.Distance(force.patrolPath[^1], force.pursuit.tile) > 3))
            {
                var target = force.pursuit;
                if (NpcPolicy.Distance(force.homeLocation.tile, target.tile) > (force.isPatrolSquad ? 6 : 18) ||
                    !March(force, target.tile, null, target)) StopMarch(force);
            }
            else if (force.patrolPath.Count == 0) ResolveArrival(force);
            else PatrolBeginStep(force);
        }
    }

    private long Opposition(Faction owner, Vector2Int tile)
    {
        long sum = 0;
        foreach (var enemy in mapWarbands)
            if (enemy.tile == tile && owner.IsEnemy(enemy.faction.id)) sum += NpcPolicy.Power(enemy);
        return sum;
    }

    private void PlanMarch(MapWarband force)
    {
        var home = force.homeLocation;
        var owner = force.faction;
        long power = NpcPolicy.Power(force);
        var options = new List<(int score, Vector2Int tile, WorldLocation site, MapWarband enemy)>();
        void Add(int priority, Vector2Int tile, WorldLocation site, MapWarband enemy)
        {
            int distance = NpcPolicy.Distance(force.tile, tile);
            if (force.isPatrolSquad && NpcPolicy.Distance(home.tile, tile) > 6) return;
            options.Add((priority - distance, tile, site, enemy));
        }

        if (force.isFieldArmy && force.tile != home.tile && force.FormationCount < 14 &&
            GetCityGarrisonTeamCount(home) >= 12) Add(1150, home.tile, home, null);
        foreach (var enemy in mapWarbands)
        {
            if (ReservedCamp(enemy) || !owner.IsEnemy(enemy.faction.id) || !enemy.CanFight || enemy.isGarrison) continue;
            int range = NpcPolicy.Distance(home.tile, enemy.tile);
            if (enemy.faction == FactionRegistry.Wild && range > 18) continue;
            if (!enemy.isCamp && range > 10 && NpcPolicy.Distance(force.tile, enemy.tile) > 6) continue;
            int priority = range <= 5 && enemy.faction.ActiveCity ? 1300 :
                enemy.isCamp ? 610 : enemy.faction.ActiveCity ? 820 : 590;
            Add(priority, enemy.tile, null, enemy);
        }
        foreach (var site in world.locations)
        {
            if (site.gathering != null)
            {
                if (NpcPolicy.Distance(home.tile, site.tile) > NpcPolicy.MiningRadius || !MineAvailable(force, site)) continue;
                int priority = site.gathering.occupied ? 850 : force.isPatrolSquad ? 550 : 390;
                Add(priority + site.gathering.Definition.EncounterRank * 3, site.tile, site, null);
            }
            else if (force.isFieldArmy && !string.IsNullOrEmpty(site.ownerFactionId) && owner.IsEnemy(site.ownerFactionId))
            {
                if (site.IsSettlement) Add(710, site.tile, site, null);
                else if (site.building != null && !site.building.Plan.Wonder)
                    Add(site.building.kind == CityBuildingKind.Barracks ? 1050 : 780, site.tile, site, null);
            }
        }
        options.Sort((a, b) => b.score.CompareTo(a.score));
        foreach (var option in options)
        {
            if (!NpcPolicy.CanChallenge(power, Opposition(owner, option.tile))) continue;
            if (option.site?.gathering != null && mapWarbands.Exists(a => a.faction == owner && a.objective == option.site)) continue;
            if (March(force, option.tile, option.site, option.enemy)) return;
        }

        var destination = force.isPatrolSquad ? PickPatrolTarget(home.tile) : home.tile;
        if (destination != force.tile && March(force, destination, null, null)) return;
        force.patrolIdleUntil = worldTimeSeconds + 8;
    }

    private bool March(MapWarband force, Vector2Int tile, WorldLocation site, MapWarband enemy)
    {
        var path = FindPath(force.tile, tile);
        if (path == null) return false;
        force.objective = site;
        force.pursuit = enemy;
        force.patrolPath = path;
        if (path.Count == 0) ResolveArrival(force);
        else PatrolBeginStep(force);
        return true;
    }

    private void ResolveArrival(MapWarband force)
    {
        var site = force.objective;
        StopMarch(force);
        var enemy = mapWarbands.Find(a => a.tile == force.tile && !ReservedCamp(a) && force.faction.IsEnemy(a.faction.id) && a.CanFight);
        if (enemy != null)
        {
            if (!NpcPolicy.CanChallenge(NpcPolicy.Power(force), Opposition(force.faction, force.tile)))
            {
                if (force.tile != force.homeLocation.tile) March(force, force.homeLocation.tile, force.homeLocation, null);
                return;
            }
            if (!FightNpc(force, enemy) || Opposition(force.faction, force.tile) > 0) return;
        }
        if (site == null || site.tile != force.tile || !world.locations.Contains(site)) return;
        if (site.gathering != null && !site.gathering.occupied && MineAvailable(force, site))
        {
            site.gathering.occupied = true;
            site.gathering.cycleElapsedSeconds = 0;
            patrolGatherers[site] = force;
        }
        else if (force.isFieldArmy && force.faction.IsEnemy(site.ownerFactionId ?? ""))
        {
            if (site.IsSettlement) ConquerCity(force, site);
            else if (site.building != null) DestroyBuilding(site.building);
        }
    }
}
