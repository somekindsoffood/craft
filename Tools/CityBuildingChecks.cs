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

    public static void Run()
    {
        EquipmentBlueprintItemRules.EnsureRegistered();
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
            w.terrain[cell] = Enumerable.Range(0,14).Select(i => (TerrainType)i).First(t => plan.terrain.Allows(t));
            var b = Build(plan.kind, cell);
            Check(b != null && b.marker.CanExistOn(w.terrain[cell]), plan.names[0]);
            if (plan.Production)
            {
                Check(Build(plan.kind, cell, b) == b && Build(plan.kind, cell, b) == b, "production upgrade");
                for (int tier = 1; tier <= 7; tier++)
                {
                    city.marketGoods.Clear();
                    CitySupply.Restock(b, tier, 1, rng);
                    Check(city.marketGoods.Count == 9, "stock " + b.Name + " " + tier);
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
        Check(project.Complete(w, null, out _) == null && manager.IsAccepted(order), "reserved");
        bag.Receive(project.First.CreateInstance().ToInventoryItem(project.Amount));
        Check(project.Complete(w, bag, out _) == null && bag.GetQuantity(project.First.id) == project.Amount, "atomic");
        bag.Receive(project.Second.CreateInstance().ToInventoryItem(project.Amount));
        Check(project.Complete(w, bag, out _) != null && bag.GetQuantity(project.First.id) == 0 &&
            project.Complete(w, bag, out _) == null, "deliver once");
        project = city.project = CityProject.Choose(w, city, 10, rng, tiles, 5000);
        manager.PublishProject(project, 10, 3);
        order = manager.GetAvailable(city).First(m => m.project == project);
        Check(manager.Accept(order) && manager.Abandon(order, out _) && !project.accepted, "abandon");
        Check(project.Complete(w, null, out _) != null && city.project == null, "npc completion");
        project = city.project = CityProject.Choose(w, city, 10, rng, tiles, 5000);
        manager.PublishProject(project, 10, 3);
        order = manager.GetAvailable(city).First(m => m.project == project);
        Check(manager.Accept(order), "accept for expiry");
        manager.ProcessThroughDay(order.expiresDay + 1);
        Check(!project.accepted && !manager.IsAccepted(order), "release expired project");
        Check(project.Complete(w, null, out _) != null, "automatic construction after expiry");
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
