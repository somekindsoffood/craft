using System;
using System.Collections.Generic;
using UnityEngine;

// 只存稳定 ID 和坐标，避免把整张地图的交叉引用写入队伍存档。
[Serializable]
public sealed class NpcWorldSave
{
    public int seed, playerRemainder;
    [System.Runtime.Serialization.OptionalField] public int playerFraction; // 旧档以 1024 为分母
    [System.Runtime.Serialization.OptionalField] public int playerHundredths;
    [System.Runtime.Serialization.OptionalField] public List<MapIntel> intel;
    [System.Runtime.Serialization.OptionalField] public List<TradeConvoy> shipments;
    [System.Runtime.Serialization.OptionalField] public WildSave wild;
    public List<NpcConflict> conflicts;
    public List<Army> armies = new();
    public List<Mine> mines = new();
    public List<Realm> realms = new();

    [Serializable]
    public sealed class Realm
    {
        public string id;
        public int remainder;
        [System.Runtime.Serialization.OptionalField] public int reputation;
        [System.Runtime.Serialization.OptionalField] public int mobilizeDay;
        public NpcStyle style;
    }

    [Serializable]
    public sealed class Army
    {
        public string id, name;
        public Vector2Int home, tile;
        public bool patrol, field;
        public int idleUntil;
        public List<GameUnit> units;
        public List<GameCharacter> heroes;
    }

    [Serializable]
    public sealed class Mine
    {
        public Vector2Int tile;
        public GatheringLocationState state;
        [System.Runtime.Serialization.OptionalField] public bool playerOnly;
        public string army;
    }
}

public sealed partial class GamePlaceholder
{
    private NpcWorldSave savedNpcWorld;
    private WildSave savedWild;

    private NpcWorldSave CaptureNpcWorld()
    {
        var data = new NpcWorldSave { shipments = convoys, seed = settings.seed, wild = campManager?.CaptureWild(), conflicts = conflicts, playerRemainder = playerUpkeepRemainder, playerHundredths = playerUpkeepHundredths };
        if (exploration != null) data.intel = new List<MapIntel>(lastSeen.Values);
        foreach (var f in FactionRegistry.Factions)
            if (f.ActiveCity) data.realms.Add(new NpcWorldSave.Realm { id = f.id, reputation = f.PlayerReputation, remainder = f.upkeepRemainder, mobilizeDay = f.mobilizeDay, style = f.style });
        foreach (var a in mapWarbands)
        {
            // 军营的驻军随建筑保存。
            if (!a.faction.ActiveCity || a.homeLocation?.IsSettlement != true) continue;
            data.armies.Add(new NpcWorldSave.Army
            {
                id = a.id, name = a.displayName, home = a.homeLocation.tile, tile = a.tile,
                patrol = a.isPatrolSquad, field = a.isFieldArmy, idleUntil = a.idleUntilDay,
                units = new(a.Members), heroes = new(a.Characters)
            });
        }
        foreach (var site in world.locations)
            if (site.gathering != null)
                data.mines.Add(new NpcWorldSave.Mine { tile = site.tile, state = site.gathering, playerOnly = site.playerOnly,
                    army = patrolGatherers.TryGetValue(site, out var army) ? army.id : null });
        return data;
    }

    private bool RestoreNpcWorld()
    {
        var data = savedNpcWorld;
        if (data == null || data.seed != settings.seed || savedCities.Count != world.regionCities.Count ||
            savedCities.Exists(c => FactionRegistry.Find(c.ownerId)?.ActiveCity != true ||
                !world.regionCities.Exists(city => city.tile.x == c.x && city.tile.y == c.y))) return false;

        if (exploration != null && data.intel != null)
            foreach (var entry in data.intel) lastSeen[entry.tile] = entry;
        convoys.Clear();
        if (data.shipments != null) convoys.AddRange(data.shipments);
        playerUpkeepRemainder = data.playerRemainder;
        playerUpkeepHundredths = data.playerHundredths + GlobalTechnology.LegacyPayrollFraction(data.playerFraction);
        worldTimeSeconds = (previousBuildingDays - Mathf.Floor(previousBuildingDays)) * CityEconomy.GameDayDurationSeconds;
        previousBuildingDays = Mathf.Floor(previousBuildingDays);
        foreach (var city in world.regionCities)
            city.ownerFactionId = savedCities.Find(c => c.x == city.tile.x && c.y == city.tile.y).ownerId;
        foreach (var f in FactionRegistry.Factions)
            if (f.isCityFaction) f.defeated = !world.regionCities.Exists(c => c.ownerFactionId == f.id);
        foreach (var realm in data.realms)
        {
            var f = FactionRegistry.Find(realm.id);
            f.upkeepRemainder = realm.remainder;
            f.mobilizeDay = realm.mobilizeDay;
            f.style = realm.style;
            f.GainReputation(realm.reputation);
        }
        conflicts.AddRange(data.conflicts);
        foreach (var link in conflicts)
        {
            if (!link.atWar) continue;
            FactionRegistry.Find(link.first).SetRelation(link.second, FactionRelation.Enemy);
            FactionRegistry.Find(link.second).SetRelation(link.first, FactionRelation.Enemy);
        }
        mapWarbands.RemoveAll(a => a.faction.isCityFaction);
        lastPatrolDay = BuildingDay;
        foreach (var army in data.armies)
        {
            var home = world.regionCities.Find(c => c.tile == army.home);
            if (home == null || !IsPassable(army.tile)) continue;
            var a = new MapWarband(army.id, FactionRegistry.Find(home.ownerFactionId), army.tile, army.name)
            {
                isPatrolSquad = army.patrol, isFieldArmy = army.field, isGarrison = !army.field && !army.patrol,
                homeLocation = home, displayPosition = TileCenter(army.tile), idleUntilDay = army.idleUntil,
                moveSecondsPerTile = army.patrol ? 4f : 3f
            };
            foreach (var unit in army.units)
            {
                if (unit == null) continue;
                UnitRegistry.RestoreEquipmentRules(unit);
                a.TryAddUnit(unit);
            }
            foreach (var hero in army.heroes) a.TryAddCharacter(hero);
            mapWarbands.Add(a);
        }
        savedWild = data.wild;
        // 读档按现存点完整重建。初始地图无法推断新生点的坐标、种类和已采进度。
        world.locations.RemoveAll(l => l.gathering != null);
        foreach (var mine in data.mines)
        {
            var def = mine.state?.Definition;
            if (def == null || mine.state.IsDepleted) continue;
            var site = new WorldLocation
            {
                type = WorldLocationType.Gathering, name = def.displayName, tile = mine.tile, gathering = mine.state, playerOnly = mine.playerOnly
            };
            world.locations.Add(site);
            var worker = mapWarbands.Find(a => a.id == mine.army && a.tile == mine.tile);
            site.gathering.occupied = worker != null;
            if (worker != null) patrolGatherers[site] = worker;
        }
        return true;
    }
}
