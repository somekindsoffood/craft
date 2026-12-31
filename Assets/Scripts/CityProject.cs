using System;
using System.Collections.Generic;
using UnityEngine;

// 每城最多一个在办工程，立项时由国库预留金币。
// 旧存档保留 accepted 和 deadline 字段。新工程由城市直接开工。
[Serializable]
public sealed class CityProject
{
    public static int DaysForRank(int rank) => rank switch
    {
        <= 1 => 3, 2 => 4, 3 => 5, 4 => 6, 5 => 7, 6 => 9, _ => 10
    };
    public int Duration => Plan.Estate ? DaysForRank(level) : Plan.Wonder ? 10 : level == 3 ? 7 : level == 2 ? 5 : 3;
    public const int TechReduction = 10;
    [System.Runtime.Serialization.OptionalField] public float started, durationDays;
    public bool Building => durationDays > 0;
    public bool Due(float now) => Building && now >= started + durationDays;
    public float Progress(float now) => Building ? Mathf.Clamp01((now - started) / durationDays) : 0;
    public string Status(float now)
    {
        return Building ? $"领主施工中 · 剩余 {Math.Max(0, started + durationDays - now):0.##} / {durationDays:0.##} 天" : "等待领主开工";
    }

    public static int Reduction(PlayerTeam team, GlobalTechnology tree, GameCharacter artisan = null)
    {
        int reduction = (tree?[Technology.Construction] ?? 0) * TechReduction;
        int bonus = TraitPool.WorkBonus(artisan ?? team?.Characters.SelectedCraftsman, TraitId.建筑师);
        return reduction + (100 - reduction) * bonus / 100;
    }

    public static float AdjustedDays(int days, int reduction) =>
        days * (100 - Mathf.Clamp(reduction, 0, 64)) / 100f;
    public CityBuildingKind kind;
    public int x, y, level, deadline;
    public bool accepted;
    [NonSerialized] public int acceptedDays;
    [NonSerialized] public WorldLocation city;
    [NonSerialized] public WorldLocation site;
    public Vector2Int Tile => new(x, y);
    public CityBuildingPlan Plan => CityBuildingPlan.All[(int)kind];
    public CityBuilding Upgrade => level == 1 ? null : city.buildings.Find(b => b.Tile == Tile);
    public string Title => (level > 1 ? "升级" : "兴建") + Plan.names[level - 1];
    public int Fee => Plan.Price(level);
    public int Budget => Fee;

    internal void MarkSite(GeneratedWorld world)
    {
        if (site != null) return;
        site = Upgrade?.marker;
        if (site == null)
        {
            site = new WorldLocation { type = WorldLocationType.CityBuilding, tile = Tile,
                ownerFactionId = city.ownerFactionId, race = city.race };
            world.locations.Add(site);
        }
        site.name = Title + " · 施工中";
        site.construction = this;
    }

    public void ClearSite(GeneratedWorld world)
    {
        if (site == null) return;
        site.construction = null;
        if (site.building == null) world.locations.Remove(site);
        else site.name = site.building.Name;
        site = null;
    }

    public bool Valid(GeneratedWorld world)
    {
        var existing = Upgrade;
        if (level > 1 && (existing == null || existing.level != level - 1)) return false;
        return CityBuilding.Restriction(world, city, Plan, existing) == null &&
            (existing != null || CityBuilding.CanPlace(world, city, Plan, Tile, site));
    }

    public bool Start(GeneratedWorld world, float now)
    {
        if (Building || city.project != this || !Valid(world)) return false;
        started = now;
        durationDays = Duration;
        MarkSite(world);
        return true;
    }

    public CityBuilding Complete(GeneratedWorld world, float now, out string message)
    {
        message = "工程未到期或已经变更";
        if (!Due(now) || city.project != this || !Valid(world)) return null;
        var owner = FactionRegistry.Find(city.ownerFactionId);
        if (owner == null) return null;
        var result = CityBuilding.Build(world, city, Plan, Tile, Upgrade, out message, site);
        if (result == null) return null;
        ClearSite(world);
        city.project = null;
        message = $"{city.name}已建成{result.Name}";
        return result;
    }

    // 对每座城市只遍历一次可达空地，保留各类建筑最近的合法选址。
    public static CityProject Choose(GeneratedWorld world, WorldLocation city, int day, System.Random rng,
        IEnumerable<Vector2Int> reachable, long funds, int desiredPosts = 1)
    {
        if (city.project != null) return null;
        var sites = new Dictionary<CityBuildingKind, Vector2Int>();
        bool districts=ProceduralWorldGenerator.HasDistricts(world);
        var candidates = new List<CityBuildingPlan>();
        foreach (var plan in CityBuildingPlan.All)
        {
            if (districts && plan.kind==CityBuildingKind.Guild) continue;
            if (districts && plan.Facility && CityBuilding.Has(city,plan.kind)) continue;
            if (!plan.Available(districts) || CityBuilding.Restriction(world, city, plan) != null) continue;
            if (plan.Wonder && world.regionCities.Exists(c => c.project?.kind == plan.kind)) continue;
            if (plan.kind == CityBuildingKind.Barracks && city.buildings.FindAll(b => b.kind == plan.kind).Count >= desiredPosts) continue;
            candidates.Add(plan);
        }
        if (candidates.Count > 0)
        {
            foreach (var tile in reachable)
            {
                if (!CityBuilding.InRegion(world, city, tile)) continue;
                var feature=LandIndustry.Feature(world,tile);
                foreach (var plan in candidates)
                {
                    if (!LandIndustry.Allows(world,plan,tile)) continue;
                    if (!districts && plan.kind!=CityBuildingKind.Barracks && NpcPolicy.Distance(city.tile,tile)>5) continue;
                    if (feature!=null && LandIndustry.RequiresFeature(feature.Value) && plan.kind!=feature) continue;
                    if (feature==plan.kind || !sites.ContainsKey(plan.kind)) sites[plan.kind]=tile;
                }
                if (!districts && sites.Count==candidates.Count) break;
            }
        }

        CityProject best = null;
        int score = -1;
        void Consider(CityBuildingPlan plan, Vector2Int tile, int level, int priority)
        {
            var project = new CityProject { city = city, kind = plan.kind, x = tile.x, y = tile.y,
                level = level };
            project.deadline = -1;
            if (project.Budget > funds || !project.Valid(world)) return;
            int value = priority + rng.Next(30) + NpcPolicy.Construction(city, plan);
            if (value <= score) return;
            score = value;
            best = project;
        }

        bool economy = city.buildings.Exists(b => b.Plan.Economy);
        bool production = city.buildings.Exists(b => b.Plan.Production);
        foreach (var p in candidates)
        {
            if (!sites.TryGetValue(p.kind, out var tile)) continue;
            int priority = p.Economy && !economy ? 120 :
                p.Production && !production ? 95 : p.Wonder ? 72 :
                p.kind == CityBuildingKind.Guild ? 60 :
                p.kind == CityBuildingKind.Barracks ? 47 :
                CityBuilding.Has(city, p.kind) ? 25 : 40;
            if (districts && p.Facility && LandIndustry.Feature(world,tile)==p.kind) priority+=44;
            if (districts && p.Industry)
            {
                if (LandIndustry.Feature(world,tile)==p.kind) priority += 32;
                if (city.buildings.FindAll(b=>b.Plan.Industry).Count < 2) priority += 35;
            }
            Consider(p, tile, 1, priority);
        }
        foreach (var b in city.buildings)
            if (!(districts && b.kind==CityBuildingKind.Guild) && b.Plan.Available(districts) && CityBuilding.Restriction(world, city, b.Plan, b) == null)
                Consider(b.Plan, b.Tile, b.level + 1, b.Plan.Economy ? 58 : b.Plan.Industry ? 54 : 42);
        return best;
    }
}
