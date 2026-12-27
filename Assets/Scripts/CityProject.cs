using System;
using System.Collections.Generic;
using UnityEngine;

// 每城最多一个在办工程，立项时由国库预留施工费和采购预算。
// 任务刷新只替换普通委托，工程在 NPC 完工、协建交付或撤项时撤榜。
[Serializable]
public sealed class CityProject
{
    public static int DaysForRank(int rank) => rank switch
    {
        <= 1 => 3, 2 => 4, 3 => 5, 4 => 6, 5 => 7, 6 => 9, _ => 10
    };
    public int Duration => Plan.Estate ? DaysForRank(level) : Plan.Wonder ? 10 : level == 3 ? 7 : level == 2 ? 5 : 3;
    public const int TenderDays = 5;
    public const int SkillReduction = 5, TechReduction = 10;
    [System.Runtime.Serialization.OptionalField] public float started, durationDays;
    public bool Building => durationDays > 0;
    public bool Due(float now) => Building && now >= started + durationDays;
    public float Progress(float now) => Building ? Mathf.Clamp01((now - started) / durationDays) : 0;
    public string Status(float now)
    {
        if (Building) return $"{(accepted ? "玩家" : "领主")}施工中 · 剩余 {Math.Max(0, started + durationDays - now):0.##} / {durationDays:0.##} 天";
        if (accepted) return "已接取 · 等待交付建材";
        return deadline < 0 ? "等待领主开工" : $"招标中 · 剩余 {Math.Max(0, deadline + 1 - (int)now)} 天";
    }

    public static int Reduction(PlayerTeam team, GlobalTechnology tree, GameCharacter artisan = null)
    {
        int highest = 0;
        void CountSkill(GameCharacter person)
        {
            if (person?.CanWork != true) return;
            for (int rank = 7; rank > highest; rank--)
                if (person.GetSkillLevel(RecruitmentBuildingSystem.BuildSkillId(rank), SkillType.Production) > 0)
                {
                    highest = rank;
                    break;
                }
        }
        if (artisan != null) CountSkill(artisan);
        else if (team != null)
            foreach (var person in team.Characters.Members) CountSkill(person);
        int reduction = highest * SkillReduction + (tree?[Technology.Construction] ?? 0) * TechReduction;
        int bonus = TraitPool.WorkBonus(artisan ?? team?.Characters.SelectedCraftsman, TraitId.建筑师);
        return reduction + (100 - reduction) * bonus / 100;
    }

    public static float AdjustedDays(int days, int reduction) =>
        days * (100 - Mathf.Clamp(reduction, 0, 64)) / 100f;
    public float Days(int reduction) => AdjustedDays(Duration, reduction);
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
    public int Rank => Plan.Wonder ? 4 : level;
    public int Amount => Plan.Wonder ? 10 : 2 + level;
    public int Fee => Plan.Price(level);
    public int MaterialValue => (First.value + Second.value) * Amount;
    public int Reward => MaterialValue * 3 + Fee;
    public int Budget => Fee + Reward;
    public string Requirements => $"{First.displayName} ×{Amount}   {Second.displayName} ×{Amount}";
    public ItemDefinition First => Material(0);
    public ItemDefinition Second => Material(1);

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
            (existing != null || CityBuilding.CanPlace(world, city, Plan, Tile, site));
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

    public bool Start(GeneratedWorld world, float now, InventorySystem bag, int reduction, out string message,
        IReadOnlyDictionary<InventoryItem, int> selection = null)
    {
        message = "工程已经变更";
        if (Building || city.project != this || accepted != (bag != null) || !Valid(world)) return false;
        if (bag != null && selection != null)
        {
            // 先校验两种材料的全部选中堆叠，再按实例扣除，不能由同名库存代付。
            message = $"请选齐 {Requirements}";
            string first = First.id, second = Second.id;
            int a = Amount, b = Amount;
            foreach (var pair in selection)
            {
                var entry = pair.Key;
                if (entry?.item?.IsConsumableItem != true || !bag.ContainsItem(entry) ||
                    pair.Value < 1 || entry.quantity < pair.Value) return false;
                if (entry.item.definitionId == first) a -= pair.Value;
                else if (entry.item.definitionId == second) b -= pair.Value;
                else return false;
            }
            if (a != 0 || b != 0) return false;
            foreach (var pair in selection) bag.TryRemoveItemQuantity(pair.Key, pair.Value);
        }
        else if (bag != null)
        {
            if (bag.GetConsumableQuantity(First.id) < Amount || bag.GetConsumableQuantity(Second.id) < Amount)
            {
                message = $"需携带 {Requirements}";
                return false;
            }
            bag.TryConsumeItem(First.id, Amount);
            bag.TryConsumeItem(Second.id, Amount);
        }
        started = now;
        durationDays = bag == null ? Duration : Days(reduction);
        MarkSite(world);
        message = $"已开工，工期 {durationDays:0.##} 天，完工后自动结算。";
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
        if (!accepted)
        {
            StockMarket();
            foreach (var def in new[] { First, Second })
            {
                int index = city.marketGoods.FindIndex(g => g.definitionId == def.id && g.quantity == Amount &&
                    g.quality == (int)ItemQuality.Normal && g.price == def.value * Amount);
                city.marketGoods.RemoveAt(index);
            }
            owner.treasury += Reward - MaterialValue;
        }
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
            project.deadline = day + TenderDays - 1;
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
