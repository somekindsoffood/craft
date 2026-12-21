using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

// 世界时间在读档时从当日小数部分继续，计时均保存为相对天数。
[Serializable]
public sealed class WildSave
{
    public int[] untilResource, untilCamp;
    public int serial, formationSerial;
    public List<Outpost> camps = new();

    [Serializable]
    public sealed class Outpost
    {
        public string id, bandId;
        public Vector2Int tile;
        public int region, rank, age, sinceReinforcement, sinceDefeat;
        public UnitRace race;
        public bool elite;
        public List<GameUnit> units;
        public List<GameCharacter> heroes;
    }
}

public sealed partial class CampManager
{
    public event Action<WorldLocation> ResourceExpired;
    internal Func<SeasonEvent> EventToday;
    public Func<int> CraftRank { get; set; }
    private readonly Random fieldRandom;
    private int[] nextResource, nextCamp;
    private List<Vector2Int>[] regionLand;

    private void IndexLand()
    {
        regionLand = new List<Vector2Int>[world.regionCities.Count];
        for (int j = 0; j < regionLand.Length; j++) regionLand[j] = new();
        for (int i = 0; i < world.regionOwner.Length; i++)
        {
            int region = world.regionOwner[i];
            if (region < 0 || ProceduralWorldGenerator.IsWater(world.terrain[i])) continue;
            regionLand[region].Add(new Vector2Int(i % world.width, i / world.width));
        }
    }

    private static int StabilityBand(int stability) => Mathf.Clamp((stability - 1) / 20, 0, 4);
    private int CampDelay(int region) =>
        fieldRandom.Next(2, 8) + 2 * StabilityBand(world.regionCities[region]?.stability ?? 50);

    private void PlanRefresh(int day)
    {
        int count = world.regionCities.Count;
        nextResource = new int[count];
        nextCamp = new int[count];
        for (int region = 0; region < count; region++)
        {
            nextResource[region] = day + fieldRandom.Next(2, 7);
            nextCamp[region] = day + CampDelay(region);
        }
    }

    private void RefreshRegions(int day)
    {
        // 先腾出过期点的名额。跨日战斗及已在进行的最后一轮由采集系统收尾。
        for (int i = world.locations.Count - 1; i >= 0; i--)
        {
            var site = world.locations[i];
            var state = site.gathering;
            if (state == null) continue;
            state.ageDays++;
            if (!state.Expired || site.events?.Fighting == true) continue;
            if (state.occupied && state.cycleElapsedSeconds > 0 && !state.IsDepleted &&
                (site.events == null || site.events.Pending == LocationEventKind.None)) continue;
            world.locations.RemoveAt(i);
            ResourceExpired?.Invoke(site);
        }

        if (nextCamp == null) PlanRefresh(day - 1);
        for (int region = 0; region < world.regionCities.Count; region++)
        {
            var city = world.regionCities[region];
            if (city == null) continue;
            if (day >= nextResource[region])
            {
                int count = RefreshResources(region, city);
                nextResource[region] = day + (count < 2 ? fieldRandom.Next(1, 4) : fieldRandom.Next(2, 7));
            }
            if (EventToday?.Invoke() == SeasonEvent.Beasts && day%3==0 &&
                CountRegionCamps(region) < 7-StabilityBand(city.stability))
                TryCreateCamp(region, day, false);
            if (day < nextCamp[region]) continue;
            if (CountRegionCamps(region) < 5 - StabilityBand(city.stability))
                TryCreateCamp(region, day, false);
            nextCamp[region] = day + CampDelay(region);
        }
    }

    private int RefreshResources(int region, WorldLocation city)
    {
        if (world.regionOwner == null) return 0;
        int count = 0, mask = 0;
        foreach (var location in world.locations)
        {
            if (location.gathering == null || world.regionOwner[location.tile.y * world.width + location.tile.x] != region) continue;
            count++;
            mask |= 1 << (int)location.gathering.Definition.resourceType;
        }
        int cap = Mathf.Min(GatheringLocationSystem.RegionCapacity, 4 + Mathf.Clamp(city.prosperity / 1000, 1, 7) / 2);
        if (count >= cap) return count;
        int tier = ItemRegistry.MaterialTier(CraftRank?.Invoke() ?? 1);
        int roll = fieldRandom.Next(100);
        int rank = Mathf.Clamp(tier + (roll < 25 ? -1 : roll < 85 ? 0 : 1), 1, ItemRegistry.MaterialTiers);
        // 优先让野战队能开采新点，避免远端低阶资源长期占满名额。
        if (regionLand == null) IndexLand();
        if (TryPlaceResource(region, city, rank, mask, true) || TryPlaceResource(region, city, rank, mask, false))
            return count + 1;
        return count;
    }

    private bool TryPlaceResource(int region, WorldLocation city, int rank, int mask, bool nearby)
    {
        var byTerrain = new Dictionary<TerrainType, List<Vector2Int>>();
        int distance = GatheringLocationSystem.CityDistance(rank);
        foreach (var tile in regionLand[region])
        {
            if ((tile - city.tile).sqrMagnitude < distance * distance) continue;
            if ((NpcPolicy.Distance(tile, city.tile) <= NpcPolicy.MiningRadius) != nearby) continue;
            var terrain = world.terrain[tile.y * world.width + tile.x];
            if (!byTerrain.TryGetValue(terrain, out var list))
                byTerrain.Add(terrain, list = new List<Vector2Int>());
            list.Add(tile);
        }

        var choices = new List<(GatheringLocationDefinition def, int weight, int tiles)>();
        int sum = 0;
        foreach (var def in GatheringLocationSystem.Definitions)
        {
            if (def.rank != rank) continue;
            int tiles = 0;
            foreach (var pair in byTerrain)
                if (def.allowedTerrain.Allows(pair.Key)) tiles += pair.Value.Count;
            if (tiles == 0) continue;
            int affinity = def.resourceType is GatheringResourceType.Mineral or GatheringResourceType.MagicStone
                ? city.mineralDiscovery : city.ecologyRichness;
            int weight = (50 + affinity) * ((mask & (1 << (int)def.resourceType)) == 0 ? 2 : 1);
            if (EventToday?.Invoke()==SeasonEvent.Mana && def.resourceType is GatheringResourceType.Soul or GatheringResourceType.MagicStone) weight *= 4;
            if (EventToday?.Invoke()==SeasonEvent.Veins && def.resourceType==GatheringResourceType.Mineral) weight *= 4;
            sum += weight;
            choices.Add((def, weight, tiles));
        }
        for (int attempt = 0; attempt < 16 && sum > 0; attempt++)
        {
            int ticket = fieldRandom.Next(sum);
            foreach (var choice in choices)
            {
                if ((ticket -= choice.weight) >= 0) continue;
                int index = fieldRandom.Next(choice.tiles);
                foreach (var pair in byTerrain)
                {
                    if (!choice.def.allowedTerrain.Allows(pair.Key)) continue;
                    if (index >= pair.Value.Count) { index -= pair.Value.Count; continue; }
                    var tile = pair.Value[index];
                    if (!ResourceSpace(tile)) break;
                    world.locations.Add(new WorldLocation
                    {
                        type = WorldLocationType.Gathering, name = choice.def.displayName, tile = tile,
                        gathering = GatheringLocationSystem.CreateState(choice.def,
                            EventToday?.Invoke()==SeasonEvent.Veins && choice.def.resourceType==GatheringResourceType.Mineral
                                ? (fieldRandom.Next(4)==0 ? GatheringRichness.Treasure : GatheringRichness.Rich)
                                : GatheringLocationSystem.RollRichness(fieldRandom), fieldRandom)
                    });
                    return true;
                }
                break;
            }
        }
        return false;
    }

    private bool ResourceSpace(Vector2Int tile)
    {
        foreach (var loc in world.locations)
            if ((loc.tile - tile).sqrMagnitude < 9 || loc.project?.Tile == tile) return false;
        foreach (var band in mapWarbands) if (band.tile == tile) return false;
        return IsPlayerTile?.Invoke(tile) != true;
    }

    public WildSave CaptureWild()
    {
        if (nextCamp == null) return null;
        var save = new WildSave
        {
            untilResource = Array.ConvertAll(nextResource, day => day - lastProcessedDay),
            untilCamp = Array.ConvertAll(nextCamp, day => day - lastProcessedDay),
            serial = serial, formationSerial = formationSerial
        };
        foreach (var camp in camps)
        {
            save.camps.Add(new WildSave.Outpost
            {
                id = camp.id, bandId = camp.warband.id, region = camp.regionIndex, tile = camp.warband.tile,
                rank = camp.definition.rank, race = camp.definition.race, elite = camp.isElite,
                age = camp.AgeAt(lastProcessedDay), sinceReinforcement = lastProcessedDay - camp.lastReinforcementDay,
                sinceDefeat = lastProcessedDay - camp.highestRankDefeatedDay,
                units = new(camp.warband.Members), heroes = new(camp.warband.Characters)
            });
        }
        return save;
    }

    public bool RestoreWild(WildSave save)
    {
        if (startingCampsInitialized || save?.untilCamp?.Length != world.regionCities.Count ||
            save.untilResource?.Length != world.regionCities.Count || save.camps == null) return false;
        startingCampsInitialized = true;
        lastProcessedDay = 0;
        nextResource = (int[])save.untilResource.Clone();
        nextCamp = (int[])save.untilCamp.Clone();
        foreach (var camp in save.camps)
            if (camp.region >= 0 && camp.region < nextCamp.Length)
                CreateCamp(camp.tile, camp.region, 0, camp.rank, camp);
        serial = save.serial;
        formationSerial = save.formationSerial;
        return true;
    }
}
