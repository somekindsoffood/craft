// 复制到独立测试工程 Assets/Editor 后通过 -executeMethod CityBuildingChecks.Run 执行。
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using K = CityBuildingKind;

public static class CityBuildingChecks
{
    private static int checks;
    private static void Check(bool ok, string what)
    {
        if (!ok) throw new Exception(what);
        checks++;
    }

    private static GeneratedWorld World(int prosperity = 1000)
    {
        var a = new WorldLocation { name = "东城", tile = new(0, 0), prosperity = prosperity };
        var b = new WorldLocation { name = "西城", tile = new(79, 0), prosperity = prosperity };
        var w = new GeneratedWorld { width = 80, height = 1, regionOwner = new int[80],
            terrain = Enumerable.Repeat(TerrainType.Plains, 80).ToArray(), locations = new() { a, b },
            regionCities = new() { a, b } };
        for (int i = 40; i < 80; i++) w.regionOwner[i] = 1;
        FactionRegistry.SetupWorldFactions(w, new System.Random(7));
        return w;
    }

    private static void MarketBatches()
    {
        var city = new WorldLocation { type = WorldLocationType.City, prosperity = 1000 };
        var mine = new CityBuilding { city = city, kind = K.Mine };
        city.buildings.Add(mine);
        city.buildings.Add(new CityBuilding { city = city, kind = K.Exchange });
        var delivery = new MarketGood { fromMine = true, definitionId = "iron_ore_001", quantity = 1 };
        city.marketGoods.Add(delivery);
        CitySupply.RefreshMaterials(city, 0, 1, 5, 7);
        Check(city.nextMaterialDay == 2 && city.marketGoods.Count == 24, "initial stock with wonder");
        var lots = city.marketGoods.Where(g => g.BatchMaterial).ToList();
        Check(lots.Select(g => ItemRegistry.Find(g.definitionId).type).Distinct().Count() == 8, "eight categories");
        foreach (var def in ItemRegistry.Definitions.Where(d => CitySupply.Basic(d.type) && d.rank == 3))
            Check(lots.Any(g => g.definitionId == def.id && g.quantity >= 10), "staple " + def.id);
        Check(lots.All(g => g.rank >= 2 && g.rank <= 3), "highest craft");
        Check(lots.Count(g => g.materialSource == mine.Name && g.quantity == 8) == 2, "mine supply");
        Check(lots.Count(g => g.materialSource == "万国商会") == 2, "exchange supply");
        city.marketGoods.RemoveAll(g => g.BatchMaterial);
        mine.level = 2;
        CitySupply.RefreshMaterials(city, 1, 1, 7, 7);
        Check(city.marketGoods.Count == 1 && city.marketGoods[0] == delivery, "sold out until batch");
        CitySupply.RefreshMaterials(city, 2, 1, 7, 7);
        Check(city.nextMaterialDay == 5 && city.marketGoods.Count(g => g.materialSource == mine.Name && g.quantity == 12) == 2,
            "upgrade applies once on next batch");
        city.prosperity = 7000;
        mine.level = 3;
        city.buildings.Add(new CityBuilding { city = city, kind = K.Mine, level = 3 });
        CitySupply.RefreshMaterials(city, 5, 1, 1, 7);
        Check(city.marketGoods.Count == 32 && city.marketGoods.Contains(delivery), "repeated buildings, no stale stock");
        Check(city.marketGoods.Count(g => g.materialSource == mine.Name && g.quantity == 16) == 4, "tier 3");
        foreach (var g in city.marketGoods.Where(g => g.BatchMaterial))
        {
            Check(g.rank >= 3 && g.rank <= 4 && g.quantity is >= 6 and <= 16, "clamp and quantity");
            Check(ItemQualityRules.Qualities.Contains((ItemQuality)g.quality), "quality");
            var item = ItemRegistry.CreateInstance(g.definitionId);
            item.SetQuality((ItemQuality)g.quality);
            Check(g.price == Mathf.RoundToInt(item.value * g.quantity * (g.materialSource == mine.Name ? 1.2f : 1.35f)),
                "lot price");
        }
    }

    private static void Construction()
    {
        int[] days = { 3, 4, 5, 6, 7, 9, 10 };
        var defs = RecruitmentBuildingRegistry.FindByRace(SettlementRace.Human);
        var manual = new RecruitmentBuildingSystem(SettlementRace.Human);
        var worker = CharacterRegistry.CreateInstance("character_004");
        Check(ArtisanGrowth.Train(worker, RecruitmentBuildingSystem.BuildSkillId(1)),
            "manual construction training");
        var materials = InventorySystem.FieldBag();
        var first = defs.First(b => b.rank == 1);
        foreach (var need in first.materials)
            materials.Receive(ItemRegistry.Find(need.materialId).CreateInstance().ToInventoryItem(need.amount));
        Check(manual.Build(first.id, materials, worker, 0.5f, 30) && !manual.IsBuilt(first.id) &&
            Mathf.Approximately(manual.FinishDay, 2.6f), "timed manual construction");
        manual.FinishConstruction(2.6f);
        Check(manual.IsBuilt(first.id) && first.materials.All(m => materials.GetQuantity(m.materialId) == 0),
            "manual materials consumed");
        worker.AddProductionExperience(ArtisanGrowth.ExperienceForLevel(8));
        Check(ArtisanGrowth.Train(worker, RecruitmentBuildingSystem.BuildSkillId(2)), "second rank training");
        var guard = defs.First(b => b.rank == 2);
        foreach (var need in guard.materials)
            materials.Receive(ItemRegistry.Find(need.materialId).CreateInstance().ToInventoryItem(need.amount));
        Check(!manual.Build(guard.id, materials, worker, 3, 0) && manual.Construction == null &&
            guard.materials.All(m => materials.GetQuantity(m.materialId) == m.amount), "blocked rank consumes nothing");
        manual.ForceBuild(defs.Last(b => b.rank == 1).id);
        Check(manual.Build(guard.id, materials, worker, 3, 0), "same materials and skill after unlock");
        foreach (var race in new[] { SettlementRace.Human, SettlementRace.Elf, SettlementRace.Dwarf })
        {
            var training = new RecruitmentBuildingSystem(race);
            var buildings = RecruitmentBuildingRegistry.FindByRace(race);
            for (int rank = 1; rank <= 7; rank++)
            {
                var tier = buildings.Where(b => b.rank == rank).ToArray();
                var next = buildings.FirstOrDefault(b => b.rank == rank + 1);
                int startDay = rank * 30;
                Check(tier.Length >= 2 && tier.All(b => training.CanBuild(b)), $"unlocked {race} {rank}");
                if (next != null)
                    Check(!training.CanBuild(next) && !training.StartConstruction(next, startDay), "cannot skip a rank");
                foreach (var def in tier.Take(2))
                {
                    int finish = startDay + days[rank - 1];
                    Check(training.StartConstruction(def, startDay) && training.FinishDay == finish, "duration " + rank);
                    Check(!training.CanBuild(def) && !training.StartConstruction(tier.Last(), startDay), "busy");
                    training.FinishConstruction(finish - 1);
                    Check(!training.IsBuilt(def.id) && (next == null || !training.CanBuild(next)), "unfinished site does not count");
                    training.FinishConstruction(finish);
                    Check(training.IsBuilt(def.id) && training.Construction == null, "finished barracks");
                    if (next != null && def == tier[0])
                    {
                        training.ForceBuild(def.id);
                        Check(training.BuiltAtRank(rank) == 1 && !training.StartConstruction(next, finish), "one distinct building");
                    }
                    startDay = finish;
                }
                Check(training.BuiltAtRank(rank) == 2 && (next == null || training.CanBuild(next)), "second completion unlocks next");
            }
            var other = new RecruitmentBuildingSystem(race);
            Check(!other.CanBuild(buildings.First(b => b.rank == 2)), "different cities progress independently");
        }
        var world = World(2000);
        var town = world.regionCities[0];
        int start = 11;
        foreach (var entry in new[] { (K.Farm,1,3), (K.Farm,2,5), (K.Farm,3,7), (K.Exchange,1,10) })
        {
            int x = entry.Item1 == K.Farm ? 1 : 2;
            var work = town.project = new CityProject { city = town, kind = entry.Item1, level = entry.Item2, x = x };
            work.deadline = start + work.Duration - 1;
            int prosperity = town.prosperity;
            var old = work.Upgrade;
            Check(work.Start(world, start, null, 0, out _), "start project");
            var site = work.site;
            Check(work.Valid(world) && work.durationDays == entry.Item3 && work.Progress(start) == 0, "valid site");
            Check(site.construction == work && site.building == old && town.prosperity == prosperity &&
                world.locations.Count(l => l.tile == site.tile) == 1, "no unfinished bonus or duplicate site");
            Check(work.Progress(start + entry.Item3 - 1) < 1 && work.Progress(start + entry.Item3) == 1, "progress");
            Check(work.Complete(world, start + entry.Item3 - 1, out _) == null, "reject early completion");
            var result = work.Complete(world, start + entry.Item3, out _);
            Check(result != null && result.marker == site && result.level == entry.Item2 &&
                site.construction == null && site.name == result.Name && town.project == null, "site conversion");
            start += entry.Item3;
        }
        Check(town.prosperity == 2700 && town.buildings.Count == 2, "net prosperity after upgrades");
    }

    public static void Run()
    {
        Construction();
        MarketBatches();
        var w = World();
        var city = w.regionCities[0];
        CityBuilding Build(K k, int x, CityBuilding old = null) =>
            CityBuilding.Build(w, city, CityBuildingPlan.All[(int)k], new(x, 0), old, out _);
        Check(CityBuilding.Limit(city) == 2, "1000 prosperity");
        Check(Build(K.Farm, 45) == null && Build(K.Mine, 1) == null, "bounds and terrain");
        var farm = Build(K.Farm, 1);
        Check(farm != null && Build(K.Farm, 1) == null && Build(K.Farm, 2) != null, "occupancy and repeats");
        Check(Build(K.Workshop, 3) == null, "limit");
        Check(Build(K.Barracks, 3) != null && Build(K.Barracks, 4) != null && CityBuilding.Used(city) == 2, "barracks");
        Check(Build(K.Farm, 1, farm) == farm && farm.level == 2 && CityBuilding.Limit(city) == 3, "upgrade at limit");
        Check(Build(K.Guild, 5) != null && Build(K.Farm, 1, farm) != null && Build(K.Farm, 1, farm) == null, "level cap");
        Check(Build(K.Auction, 6) != null && CityBuilding.Used(city) == 3, "wonder exempt");
        Check(Build(K.Exchange, 7) != null && Build(K.Guild, 8) == null, "guild unique");
        Check(CityBuilding.Restriction(w, w.regionCities[1], CityBuildingPlan.All[(int)K.Exchange])?.Contains(city.name) == true, "unique per world");
        var manager = new MissionManager(w, new(), null, 44);
        var missions = manager.GetAvailable(city);
        Check(missions.Count(m => m.type is MissionType.GuildGather or MissionType.GuildTrade) == 2, "guild tasks");
        var gather = missions.Find(m => m.type == MissionType.GuildGather);
        Check(manager.Accept(gather), "accept guild");
        for (int i = 0; i < 3; i++) manager.GuildProgress(MissionType.GuildGather);
        Check(manager.CanSettle(gather), "guild progress");

        w = World(8000);
        city = w.regionCities[0];
        var rng = new System.Random(91);
        int cell = 1;
        foreach (var plan in CityBuildingPlan.All)
        {
            // 本用例使用无地区的旧地图，地区专属建筑应被拒绝。
            if (plan.DistrictOnly)
            {
                Check(CityBuilding.Restriction(w, city, plan) == "仅地区地图可建", plan.names[0]);
                continue;
            }
            w.terrain[cell] = Enumerable.Range(0,14).Select(i => (TerrainType)i).First(t => plan.terrain.Allows(t));
            var b = Build(plan.kind, cell);
            Check(b != null && b.marker.CanExistOn(w.terrain[cell]), plan.names[0]);
            if (plan.Production)
            {
                Check(Build(plan.kind, cell, b) == b && Build(plan.kind, cell, b) == b, "production upgrade");
                for (int tier = 1; tier <= 7; tier++)
                {
                    city.marketGoods.Clear();
                    CitySupply.RestockExtras(b, tier, 1, rng);
                    Check(city.marketGoods.Count == 3 && city.marketGoods.All(g => !g.IsBasicMaterial), "extras " + b.Name + " " + tier);
                    Check(city.marketGoods.All(g => g.soldGem != null || ItemRegistry.Find(g.definitionId) != null), "definitions");
                }
            }
            cell++;
        }
        var bag = InventorySystem.FieldBag();
        CityBuilding Find(K kind) => city.buildings.Find(b => b.kind == kind);
        var material = ItemRegistry.CreateInstance("iron_ore_001");
        bag.Receive(material.ToInventoryItem(14));
        var furnace = Find(K.Furnace);
        CityWonderService.Apply(furnace, 1, bag, bag.GetItems()[0], rng);
        var rest = bag.GetItems().First(i => i.item.quality == ItemQuality.Normal);
        CityWonderService.Apply(furnace, 2, bag, rest, rng);
        Check(rest.quantity == 4 && bag.GetQuantity(material.definitionId, ItemQuality.Perfect) == 10, "cooldown + batch");
        var equipment = EquipmentRegistry.Definitions[0].CreateInstance();
        int points = equipment.processingPoints;
        bag.Receive(equipment.ToInventoryItem());
        var entry = bag.GetItems().First(i => i.equipment != null);
        for (int i = 0; i < 2; i++) CityWonderService.Apply(Find(K.Anvil), 1, bag, entry, rng);
        Check(entry.equipment.processingPoints == points + 1, "anvil once");
        var raw = ItemRegistry.Definitions.First(d => d.type == ItemType.RawGem).CreateInstance();
        raw.rawGemAttributes = new RawGemAttributes { quality = 300, luster = 10, pattern = 10 };
        bag.Receive(raw.ToInventoryItem());
        var stone = bag.GetItems().First(i => i.item?.type == ItemType.RawGem);
        CityWonderService.Apply(Find(K.Mirror), 1, bag, stone, rng);
        Check(stone.item.rawGemAttributes.quality == 300 && stone.item.rawGemAttributes.luster > 10 &&
            stone.item.rawGemAttributes.pattern <= 40 && !CityWonderService.Eligible(Find(K.Mirror), stone), "mirror once");
        var snapshot = new PlayerTeamSystem.Snapshot { bag = bag.GetItems(),
            cities = new() { new CityDevelopmentSave { buildings = city.buildings } } };
        Find(K.Barracks).garrison = UnitRegistry.CreateInstance("human_militia");
        var reload = PlayerTeamSystem.Snapshot.Deserialize(snapshot.Serialize());
        var loaded = World(8000);
        loaded.terrain = (TerrainType[])w.terrain.Clone();
        foreach (var building in reload.cities[0].buildings) Check(building.Attach(loaded, loaded.regionCities[0]), "restore");
        Check(loaded.regionCities[0].prosperity == city.prosperity && reload.bag.Any(i => i.item?.mirrorUsed == true)
            && reload.bag.Any(i => i.equipment?.skyAnvilUsed == true), "save");

        w = World();
        city = w.regionCities[0];
        manager = new MissionManager(w, new(), null, 44);
        var tiles = Enumerable.Range(1, 30).Select(i => new Vector2Int(i,0));
        Check(CityProject.Choose(w, city, 0, rng, tiles, 0) == null, "treasury");
        var project = city.project = CityProject.Choose(w, city, 0, rng, tiles, 5000);
        project.StockMarket();
        manager.PublishProject(project, 0, 3);
        manager.ProcessThroughDay(3);
        var order = manager.GetAvailable(city).First(m => m.project == project);
        Check(manager.Accept(order) && project.accepted, "project refresh");
        manager.ProcessThroughDay(9);
        Check(!project.Start(w, 9, null, 0, out _) && manager.IsAccepted(order), "reserved");
        bag.Receive(project.First.CreateInstance().ToInventoryItem(project.Amount));
        Check(!project.Start(w, 9, bag, 0, out _) && bag.GetQuantity(project.First.id) == project.Amount, "atomic");
        bag.Receive(project.Second.CreateInstance().ToInventoryItem(project.Amount));
        var spare = project.First.CreateInstance();
        spare.SetQuality(ItemQuality.Fine);
        bag.Receive(spare.ToInventoryItem(project.Amount));
        var selected = new Dictionary<InventoryItem, int>();
        selected.Add(bag.GetItems().First(i => i.item == spare), project.Amount);
        Check(!project.Start(w, 9.5f, bag, 25, out _, selected) &&
            bag.GetQuantity(project.First.id) == 2 * project.Amount, "incomplete selection safe");
        selected.Add(bag.GetItems().First(i => i.item?.definitionId == project.Second.id), project.Amount);
        Check(project.Start(w, 9.5f, bag, 25, out _, selected) &&
            bag.GetQuantity(project.First.id) == project.Amount &&
            bag.GetQuantity(project.First.id, ItemQuality.Fine) == 0 &&
            !project.Start(w, 9.5f, bag, 25, out _) && !manager.Abandon(order, out _), "deliver once");
        Check(project.durationDays == project.Duration * 0.75f && project.Complete(w, 10, out _) == null &&
            project.Complete(w, 9.5f + project.durationDays, out _) != null, "timed player build");
        project = city.project = CityProject.Choose(w, city, 10, rng, tiles, 5000);
        manager.PublishProject(project, 10, 3);
        order = manager.GetAvailable(city).First(m => m.project == project);
        Check(manager.Accept(order) && manager.Abandon(order, out _) && !project.accepted, "abandon");
        Check(project.Start(w, 11, null, 0, out _) && project.Complete(w, 21, out _) != null && city.project == null, "npc completion");
        project = city.project = CityProject.Choose(w, city, 10, rng, tiles, 5000);
        manager.PublishProject(project, 10, 3);
        order = manager.GetAvailable(city).First(m => m.project == project);
        Check(manager.Accept(order), "accept for expiry");
        manager.ProcessThroughDay(order.expiresDay + 1);
        Check(!project.accepted && !manager.IsAccepted(order), "release expired project");
        Check(project.Start(w, 30, null, 0, out _) && project.Complete(w, 40, out _) != null, "automatic construction after expiry");
        var full = InventorySystem.FieldBag();
        full.Receive(material.ToInventoryItem(14));
        for (int i = 1; i < full.Capacity; i++) full.Receive(EquipmentRegistry.Definitions[0].CreateInstance().ToInventoryItem());
        var ore = full.GetItems().First(e => e.item != null);
        CityWonderService.Apply(furnace, 10, full, ore, rng);
        Check(ore.quantity == 14 && furnace.nextDay == 8, "no loss or cooldown on full bag");
        full.TryRemoveItemQuantity(ore, 4);
        CityWonderService.Apply(furnace, 10, full, ore, rng);
        Check(full.GetQuantity(material.definitionId, ItemQuality.Perfect) == 10 && furnace.nextDay == 17, "reuse freed slot");
        string legacy = new PlayerTeamSystem.Snapshot().Serialize()
            .Replace("\"cities\":null,", "").Replace("\"buildingDays\":0,", "");
        Check(!legacy.Contains("cities") && !legacy.Contains("buildingDays") &&
            PlayerTeamSystem.Snapshot.Deserialize(legacy).cities == null, "legacy snapshot");
        Debug.Log($"CITY PASS {checks}");
    }
}
