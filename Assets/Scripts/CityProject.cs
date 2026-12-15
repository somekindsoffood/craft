using System;
using System.Collections.Generic;
using UnityEngine;

// 每城最多一个在办工程，开工时由国库预留施工费和采购预算。
// 任务刷新只替换普通委托，工程在 NPC 完工、协建交付或撤项时撤榜。
[Serializable]
public sealed class CityProject
{
    public CityBuildingKind kind;
    public int x, y, level, deadline;
    public bool accepted;
    [NonSerialized] public int acceptedDays;
    [NonSerialized] public WorldLocation city;
    public Vector2Int Tile => new(x, y);
    public CityBuildingPlan Plan => CityBuildingPlan.All[(int)kind];
    public CityBuilding Upgrade => level == 1 ? null : city.buildings.Find(b => b.Tile == Tile);
    public string Title => (level > 1 ? "升级" : "兴建") + Plan.names[level - 1];
    public int Rank => Plan.Wonder ? 4 : level;
    public int Amount => Plan.Wonder ? 10 : 2 + level;
    public int Fee => Plan.Price(level);
    public int MaterialValue => (First.value + Second.value) * Amount;
    public int Reward => MaterialValue * 2 + Fee / 2;
    public int Budget => Fee + Reward;
    public string Requirements => $"{First.displayName} ×{Amount}   {Second.displayName} ×{Amount}";
    public ItemDefinition First => Material(0);
    public ItemDefinition Second => Material(1);

    private ItemDefinition Material(int offset)
    {
        int index = ((int)kind + offset) % 3;
        foreach (var def in ItemRegistry.Definitions)
            if (def.type == ItemType.BuildingMaterial && def.rank == Rank && index-- == 0) return def;
        throw new InvalidOperationException($"缺少 {Rank} 阶建材");
    }

    public bool Valid(GeneratedWorld world)
    {
        var existing = Upgrade;
        if (level > 1 && (existing == null || existing.level != level - 1)) return false;
        return CityBuilding.Restriction(world, city, Plan, existing) == null &&
            (existing != null || CityBuilding.CanPlace(world, city, Plan, Tile));
    }

    // 施工物料可由玩家带入，也可由 NPC 从本城市场采购。缺少的批次在市场补货时由建材商补足。
    public void StockMarket()
    {
        foreach (var def in new[] { First, Second })
        {
            if (city.marketGoods.Exists(g => g.definitionId == def.id && g.quantity == Amount &&
                g.quality == (int)ItemQuality.Normal && g.price == def.value * Amount)) continue;
            city.marketGoods.Add(new MarketGood { definitionId = def.id, displayName = def.displayName,
                rank = Rank, quantity = Amount, quality = (int)ItemQuality.Normal, price = def.value * Amount });
        }
    }

    public CityBuilding Complete(GeneratedWorld world, InventorySystem bag, out string message)
    {
        message = "工程已经变更";
        if (city.project != this || !Valid(world)) return null;
        var owner = FactionRegistry.Find(city.ownerFactionId);
        if (owner == null) return null;
        if (bag != null)
        {
            if (!accepted || bag.GetConsumableQuantity(First.id) < Amount || bag.GetConsumableQuantity(Second.id) < Amount)
            {
                message = $"需携带 {Requirements}";
                return null;
            }
        }
        else
        {
            if (accepted) return null;
            StockMarket();
        }
        var result = CityBuilding.Build(world, city, Plan, Tile, Upgrade, out message);
        if (result == null) return null;
        if (bag != null)
        {
            bag.TryConsumeItem(First.id, Amount);
            bag.TryConsumeItem(Second.id, Amount);
        }
        else
        {
            foreach (var def in new[] { First, Second })
            {
                int index = city.marketGoods.FindIndex(g => g.definitionId == def.id && g.quantity == Amount &&
                    g.quality == (int)ItemQuality.Normal && g.price == def.value * Amount);
                city.marketGoods.RemoveAt(index);
            }
            owner.treasury += Reward - MaterialValue;
        }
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
        var candidates = new List<CityBuildingPlan>();
        foreach (var plan in CityBuildingPlan.All)
        {
            if (CityBuilding.Restriction(world, city, plan) != null) continue;
            if (plan.Wonder && world.regionCities.Exists(c => c.project?.kind == plan.kind)) continue;
            if (plan.kind == CityBuildingKind.Barracks && city.buildings.FindAll(b => b.kind == plan.kind).Count >= desiredPosts) continue;
            candidates.Add(plan);
        }
        if (candidates.Count > 0)
        {
            foreach (var tile in reachable)
            {
                if (!CityBuilding.InRegion(world, city, tile)) continue;
                var terrain = world.terrain[tile.y * world.width + tile.x];
                foreach (var plan in candidates)
                    if (plan.terrain.Allows(terrain)) sites.TryAdd(plan.kind, tile);
                if (sites.Count == candidates.Count) break;
            }
        }

        CityProject best = null;
        int score = -1;
        void Consider(CityBuildingPlan plan, Vector2Int tile, int level, int priority)
        {
            var project = new CityProject { city = city, kind = plan.kind, x = tile.x, y = tile.y,
                level = level, deadline = day + 3 };
            if (project.Budget > funds || !project.Valid(world)) return;
            int value = priority + rng.Next(30);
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
            Consider(p, tile, 1, priority);
        }
        foreach (var b in city.buildings)
            if (CityBuilding.Restriction(world, city, b.Plan, b) == null)
                Consider(b.Plan, b.Tile, b.level + 1, b.Plan.Economy ? 58 : 42);
        return best;
    }
}
