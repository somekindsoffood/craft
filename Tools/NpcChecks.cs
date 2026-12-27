// 复制到独立测试工程 Assets/Editor，用 Unity -executeMethod NpcChecks.Run 运行。
using System;
using System.Reflection;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

public static class NpcChecks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException(label);
    }

    private sealed class DropExtras : System.Random
    {
        public override double NextDouble() => 0;
    }

    public static void Run()
    {
        CheckConstruction();
        CheckUpgrades();
        Simulate(CityEconomy.NormalModeDayDurationSeconds);
    }

    private static void CheckConstruction()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var root = new GameObject("Construction");
        root.SetActive(false);
        var game = root.AddComponent<GamePlaceholder>();
        void Set(string key, object value) => typeof(GamePlaceholder).GetField(key, flags).SetValue(game, value);
        object Call(string key, params object[] args) => typeof(GamePlaceholder).GetMethod(key, flags).Invoke(game, args);
        void Day(float day) => Set("worldTimeSeconds", day * CityEconomy.GameDayDurationSeconds);
        int Cash() => (int)typeof(GamePlaceholder).GetField("gold", flags).GetValue(game);
        var settings = new WorldGenerationSettings { terrainVersion = 2, mapSize = 0, settlementCount = 12 };
        Set("settings", settings);
        var teams = new PlayerTeamSystem(default, Vector2.zero, new CharacterPartySystem(), new PartySystem());
        Set("playerTeams", teams);
        Set("activeTeam", teams.FirstTeam);
        Set("gold", 0);
        var builder = teams.FirstTeam.Characters.Members.First(person => person.HasProductionProfession);
        // 单测仅计算技能和科技，排除随机建筑师特质的额外减时。
        foreach (var member in teams.FirstTeam.Characters.Members)
            if (member.CanWork) member.trait = new CharacterTrait(TraitId.巧手);
        builder.AddProductionExperience(540);
        for (int rank = 1; rank <= 2; rank++)
            Check(ArtisanGrowth.Train(builder, RecruitmentBuildingSystem.BuildSkillId(rank)),
                "construction training");
        var tree = teams.TechnologyTree;
        int budget = 70000;
        Check(CityProject.Reduction(null, tree) == 0 && tree.Research(Technology.Construction, ref budget) &&
            tree.Research(Technology.Construction, ref budget) && budget == 0, "construction technology");
        Check(CityProject.Reduction(teams.FirstTeam, tree) == 30, "two skill tiers plus two tech levels");
        var world = ProceduralWorldGenerator.GenerateLayout(settings);
        Set("world", world);
        FactionRegistry.SetupWorldFactions(world, new System.Random(1));
        var mm = new MissionManager(world, new(), null, 44);
        Set("missionManager", mm);
        var town = world.regionCities[0];
        var other = world.regionCities[1];
        var rng = new System.Random(8);
        CityProject Offer(WorldLocation city)
        {
            var plots = Enumerable.Range(0, world.width * world.height)
                .Select(i => new Vector2Int(i % world.width, i / world.width));
            city.project = CityProject.Choose(world, city, 0, rng, plots, 999999);
            mm.PublishProject(city.project, 0, CityProject.TenderDays - 1);
            return city.project;
        }
        var project = Offer(town);
        var unattended = Offer(other);
        var order = mm.GetAvailable(town).Single(m => m.project == project);
        Check(mm.Accept(order), "accept tender");
        Day(4);
        Call("TickCityDevelopment", 4);
        mm.ProcessThroughDay(4);
        Check(!unattended.Building && mm.GetAvailable(other).Any(m => m.project == unattended), "five day window");
        Day(5);
        Call("TickCityDevelopment", 5);
        mm.ProcessThroughDay(5);
        Check(!project.Building && unattended.Building && unattended.started == 5 &&
            !mm.GetAvailable(other).Any(m => m.project == unattended), "untaken project starts on day five");
        var bag = teams.FirstTeam.Bag;
        bag.Receive(project.First.CreateInstance().ToInventoryItem(project.Amount));
        bag.Receive(project.Second.CreateInstance().ToInventoryItem(project.Amount));
        Set("cityInterfaceLocation", town);
        Day(5.25f);
        Set("cityInterfaceOpen", true);
        Set("activeBuildingIndex", 2);
        Call("OpenDelivery", order);
        var chosen = (Dictionary<InventoryItem,int>)typeof(GamePlaceholder).GetField("deliveryItems",flags).GetValue(game);
        foreach (var entry in bag.GetItems())
            if ((bool)Call("DeliveryCandidate", entry)) chosen[entry] = project.Amount;
        Call("ConfirmDelivery");
        Check(project.Building && project.durationDays == project.Days(30) && Cash() == 0 &&
            bag.GetQuantity(project.First.id) == 0 && project.site.construction == project, "delivery starts work");
        var school = (RecruitmentBuildingSystem)Call("GetOrCreateCityBuildingSystem", town);
        var plans = RecruitmentBuildingRegistry.FindByRace(town.race);
        var def = plans.First(b => b.rank == 4);
        foreach (var previous in plans.Where(b => b.rank == def.rank - 1).Take(2)) school.ForceBuild(previous.id);
        Check(school.StartConstruction(def, 5.25f, 30), "parallel recruitment building");
        Day(6.25f);
        var snapshot = teams.Capture(1, 0);
        Call("SaveCities", snapshot);
        var save = PlayerTeamSystem.Snapshot.Deserialize(snapshot.Serialize());
        var next = ProceduralWorldGenerator.GenerateLayout(settings);
        Set("world", next);
        FactionRegistry.SetupWorldFactions(next, new System.Random(1));
        Set("previousBuildingDays", save.buildingDays);
        Set("savedCities", save.cities);
        Set("savedNpcWorld", save.npcWorld);
        Call("RestoreCities");
        var restored = next.regionCities[0];
        Set("cityInterfaceLocation", next.regionCities[1]);
        mm = new MissionManager(next, new(), null, 44);
        Set("missionManager", mm);
        Call("StartCityDevelopment");
        var loaded = (RecruitmentBuildingSystem)Call("GetOrCreateCityBuildingSystem", restored);
        Check(loaded.Construction == def && loaded.FinishDay == school.FinishDay && !loaded.IsBuilt(def.id), "saved training site");
        Check(mm.Accepted.Count == 1 && mm.Accepted[0].project == restored.project &&
            restored.project.site.construction == restored.project && restored.project.started == project.started &&
            !mm.GetAvailable(next.regionCities[1]).Any(m => m.project != null), "resume active sites without relisting");
        Day(project.started + project.durationDays - 6.01f);
        Call("TickPlayerProjects");
        Check(Cash() == 0 && restored.project != null, "no early settlement");
        Day(project.started + project.durationDays - 5.99f);
        Call("TickPlayerProjects");
        Call("TickPlayerProjects");
        Check(Cash() == order.reward.gold && mm.Accepted.Count == 0 && restored.project == null &&
            FactionRegistry.Find(restored.ownerFactionId).PlayerReputation == order.reward.reputation &&
            FactionRegistry.Find(next.regionCities[1].ownerFactionId).PlayerReputation == 0, "settled once at publisher");
        Day(10);
        Call("TickPlayerProjects");
        Check(loaded.IsBuilt(def.id), "complete saved training site");
    }

    // 独立的单城经济用例。固定预算，避免用长期模拟中的随机占城结果判断换编规则。
    public static void CheckUpgrades()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var root = new GameObject("NPC upgrades");
        root.SetActive(false);
        var game = root.AddComponent<GamePlaceholder>();
        var city = new WorldLocation { type = WorldLocationType.City, name = "试验城", prosperity = 1000 };
        var world = new GeneratedWorld { locations = new() { city }, regionCities = new() { city } };
        FactionRegistry.SetupWorldFactions(world, new System.Random(1));
        var owner = FactionRegistry.Find(city.ownerFactionId);
        typeof(GamePlaceholder).GetField("world", flags).SetValue(game, world);
        var forces = (List<MapWarband>)typeof(GamePlaceholder).GetField("mapWarbands", flags).GetValue(game);
        var band = new MapWarband(null, owner, city.tile, "驻军") { homeLocation = city, isGarrison = true };
        forces.Add(band);
        var old = UnitRegistry.CreateInstance("human_militia");
        band.TryAddUnit(old);
        var sword = EquipmentRegistry.Find("iron_sword_001").CreateInstance();
        sword.SetQuality(EquipmentQuality.Poor);
        Check(old.EquipEquipment(0, sword, old.formationCount), "issue test weapons");
        var eligible = new List<RecruitmentBuildingDefinition>();
        void Upgrade() => typeof(GamePlaceholder).GetMethod("UpgradeForces", flags)
            .Invoke(game, new object[] { owner, forces, eligible, new System.Random(1) });
        int reserve = NpcPolicy.UpgradeReserveDays * CityEconomy.CalculateDailyIncome(city.prosperity);
        float initial = old.TotalArmamentPercent;
        owner.treasury = reserve;
        Upgrade();
        Check(owner.treasury == reserve && old.TotalArmamentPercent == initial, "reserve");
        int price = AdventureSite.RefinementPrice(old);
        owner.treasury = reserve + price;
        Upgrade();
        Check(old.TotalArmamentPercent > initial && owner.treasury == reserve, "paid refinement");
        owner.treasury = reserve + 100000;
        for (int i = 0; i < 10; i++) Upgrade();
        Check(old.equipmentSlots[0].armamentPercent == 200, "refinement cap");
        long cappedCash = owner.treasury;
        Upgrade();
        Check(cappedCash == owner.treasury, "no charge at cap");
        var next = RecruitmentBuildingRegistry.FindByRace(city.race).Single(d => d.unitId == "human_battle_angel");
        eligible.Add(next);
        var replacement = UnitRegistry.CreateInstance(next.unitId);
        int minimum = (replacement.maxFormationCount + 1) / 2;
        int cost = minimum * replacement.RecruitmentCost;
        owner.treasury = reserve + cost - 1;
        Upgrade();
        Check(band.Members[0] == old && owner.treasury == reserve + cost - 1, "insufficient reserve");
        owner.treasury++;
        old.injuredCount++;
        Upgrade();
        Check(band.Members[0] == old, "wounded protected");
        old.injuredCount--;
        var mm = new MissionManager(world, forces, null, 56, 0);
        typeof(GamePlaceholder).GetField("missionManager", flags).SetValue(game, mm);
        var orders = (List<MissionInstance>)typeof(MissionManager).GetField("accepted", flags).GetValue(mm);
        orders.Add(new MissionInstance { targetUnit = old, publisher = city, type = MissionType.GarrisonEquipment });
        Upgrade();
        Check(band.Members[0] == old, "accepted order protected");
        orders.Clear();
        city.prosperity = 100;
        Upgrade();
        Check(band.Members[0] == old, "upkeep cap");
        city.prosperity = 1000;
        Upgrade();
        Check(band.FormationCount == 1 && band.Members[0].rank == 7 &&
            band.Members[0].formationCount == minimum && band.Members[0].TotalArmamentPercent == 0 &&
            owner.treasury == reserve, "paid half-strength replacement with no inherited gear");
        Debug.Log("NPC upgrade checks passed");
    }

    public static void Fast() => Simulate(CityEconomy.FastModeDayDurationSeconds);

    private static void Simulate(float daySeconds)
    {
        CityEconomy.GameDayDurationSeconds = daySeconds;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var root = new GameObject("NPC checks");
        root.SetActive(false);
        var game = root.AddComponent<GamePlaceholder>();
        void Set(string name, object value) => typeof(GamePlaceholder).GetField(name, flags).SetValue(game, value);
        T Get<T>(string name) => (T)typeof(GamePlaceholder).GetField(name, flags).GetValue(game);
        object Call(string name, params object[] args) => typeof(GamePlaceholder).GetMethod(name, flags).Invoke(game, args);
        var settings = new WorldGenerationSettings { terrainVersion = 2, mapSize = 0, settlementCount = 12 };
        var world = ProceduralWorldGenerator.GenerateLayout(settings);
        var start = world.regionCities[0].tile;
        Set("settings", settings);
        Set("world", world);
        var teams = new PlayerTeamSystem(start, Vector2.zero, new CharacterPartySystem(), new PartySystem());
        Set("playerTeams", teams);
        Set("activeTeam", teams.FirstTeam);
        Set("campaign", new CampaignProgress());
        Set("blacksmithWorkshop", new BlacksmithWorkshopSystem(false));
        Set("patrolRandom", new System.Random(72));
        Set("gatheringRandom", new System.Random(55));
        Call("SetupFactionsAndWarbands", start);
        var bands = Get<List<MapWarband>>("mapWarbands");
        Check(bands.All(a => a.isGarrison && a.FormationCount == 8), "initial guards only");
        var cm = new CampManager(world, bands, 11);
        cm.InitializeStartingCamps(0);
        Set("campManager", cm);
        Set("inventory", new InventorySystem(2, false));
        Call("InitializeSites");
        var mm = new MissionManager(world, bands, cm, 44, 0, c => (int)Call("LocalCityStrength", c));
        Set("missionManager", mm);
        Call("StartCityDevelopment");
        var city = world.regionCities[0];
        var owner = FactionRegistry.Find(city.ownerFactionId);
        teams.SetBaseCity(city, Vector2.zero);
        var soldier = UnitRegistry.CreateInstance("human_militia");
        soldier.formationCount = 3;
        soldier.injuredCount = 1;
        teams.Base.Units.AddUnit(soldier);
        long bill = teams.Teams.Sum(t => t.Units.Members.Sum(u => (long)u.RecruitmentCost * u.TotalUnitCount)
            + t.Characters.Members.Where(h => h.Role == CharacterRole.Hero).Sum(h => TavernRecruitmentSystem.HeroCost(h)));
        Set("gold", 50000);
        long cash = owner.treasury;
        long cost = bands.Where(a => a.faction == owner).Sum(a => NpcPolicy.Payroll(a.Members, a.Characters));
        Call("ChargeMaintenance");
        Check(Get<int>("gold") == 50000 - bill / 40 && owner.treasury == Math.Max(0, cash - cost / 40), "upkeep");
        Check(CityEconomy.CalculateDailyIncome(1000) == 3600 && CityEconomy.CalculateDailyIncome(7000) == 25200, "90% daily revenue");
        var drops = new GatheringResult { success = true };
        drops.drops.Add(new GatheringDropStack { definitionId = "sample", quantity = 3, totalValue = 33 });
        cash = owner.treasury;
        Call("SupplyFromMine", city, drops);
        Call("SupplyFromMine", city, drops);
        Check(owner.treasury - cash == 30 && city.marketGoods.Single(g => g.fromMine).quantity == 3, "mine split");
        Check(!NpcPolicy.CanChallenge(89, 100) && NpcPolicy.CanChallenge(90, 100), "combat threshold");
        int maxField = 0, maxHeroes = 0, occupied = 0;
        bool war = false, bought = false, truce = false;
        for (int day = 0; day <= 100; day++)
        {
            Get<CampaignProgress>("campaign").elapsedSeconds = day * CityEconomy.GameDayDurationSeconds;
            Set("worldTimeSeconds", day * CityEconomy.GameDayDurationSeconds);
            Call("TickSites");
            Call("TickDailyFactionIncome");
            Call("TickFactionRecruitment");
            Call("TickCityPatrols");
            if (day==1)
            {
                var opening = bands.Where(a=>a.isFieldArmy).ToList();
                Check(world.regionCities.All(c=>opening.Count(a=>a.homeLocation==c)==2), "two first-day field armies per city");
                Debug.Log($"RESULT day1 cities={world.regionCities.Count} armies={opening.Count} formations={opening.Sum(a=>a.FormationCount)} soldiers={opening.Sum(a=>a.TotalUnits)}");
            }
            int steps = (int)(daySeconds / 3);
            for (int step = 0; step < steps; step++)
            {
                Set("worldTimeSeconds", (day + step / (float)steps) * CityEconomy.GameDayDurationSeconds);
                Call("TickNpcMovement");
                Call("TickGatheringSessions", CityEconomy.GameDayDurationSeconds / steps);
            }
            cm.ProcessThroughDay(day, true);
            mm.ProcessThroughDay(day);
            maxField = Math.Max(maxField, world.regionCities.Max(c => bands.Count(a => a.isFieldArmy && a.homeLocation == c)));
            maxHeroes = Math.Max(maxHeroes, bands.Where(a => a.faction.ActiveCity).Max(a => a.HeroCount));
            Check(maxField <= 4 && maxHeroes <= 3 && bands.All(a => a.CombatCount <= 20), "capacity");
            Check(bands.All(a => !a.faction.defeated), "orphaned army");
            var claims = Get<Dictionary<WorldLocation,MapWarband>>("patrolGatherers");
            occupied = Math.Max(occupied, claims.Count);
            Check(claims.All(p => p.Key.gathering.occupied && p.Value.tile == p.Key.tile && bands.Contains(p.Value)), "mine owner");
            bought |= bands.Any(a => a.faction.ActiveCity && a.Members.Any(u => u.TotalArmamentPercent > 0));
            var links = Get<List<NpcConflict>>("conflicts");
            war |= links.Any(l => l.atWar);
            truce |= links.Any(l => !l.atWar);
            foreach (var l in links)
                Check(FactionRegistry.Find(l.first).IsEnemy(l.second) == l.atWar &&
                    FactionRegistry.Find(l.second).IsEnemy(l.first) == l.atWar, "symmetry");
        }
        Check(occupied > 0 && war && bought && maxHeroes == 3 && maxField > 0, "development");
        Debug.Log($"NPC_CHECK maxArmies={maxField} maxHeroes={maxHeroes} occupied={occupied} truce={truce}");
        // 用确定的兵力差测试真实战斗、占点、营地移除与建筑优先级。
        var live = world.regionCities.GroupBy(c => c.ownerFactionId).OrderBy(g => g.Count()).ToList();
        Check(live.Count >= 2, "test needs at least two factions");
        var target = live[0].First();
        var old = FactionRegistry.Find(target.ownerFactionId);
        var source = live[1].First();
        var winner = FactionRegistry.Find(source.ownerFactionId);
        var invader = new MapWarband(null, FactionRegistry.Player, target.tile, "入侵者")
            { isFieldArmy = true, homeLocation = source };
        invader.TryAddUnit(UnitRegistry.CreateInstance("human_militia"));
        foreach (var army in bands.Where(a => a.tile == target.tile).ToList()) Call("RemoveForce", army);
        Call("ConquerCity", invader, target);
        Check(target.ownerFactionId == old.id, "player conquest");
        invader.faction = winner;
        bands.Add(invader);
        var wars = Get<List<NpcConflict>>("conflicts");
        var link = wars.Find(c => c.Includes(winner.id) && c.Includes(old.id));
        if (link == null)
        {
            link = new NpcConflict { first = winner.id, second = old.id };
            wars.Add(link);
        }
        Call("SetWar", link, true);
        var elite = invader.Members[0];
        elite.attackPower = 10000;
        elite.formationCount = 5;
        elite.attackTargetCount = 10;
        elite.attackCount = 4;
        elite.speed = 999;
        elite.health = elite.maxHealth = 10000;
        elite.attackRange = 3;
        var camp = cm.Camps.Where(c => !bands.Any(a => a != c.warband && a.tile == c.warband.tile))
            .OrderBy(c => NpcPolicy.Power(c.warband)).First();
        Call("RefreshCityMarket", source);
        int initial = source.marketGoods.Count;
        Set("npcLootRandom", new DropExtras());
        invader.tile = camp.warband.tile;
        Call("ResolveArrival", invader);
        Check(!cm.Camps.Contains(camp) && !bands.Contains(camp.warband), "clear camp");
        var listed = source.marketGoods.Skip(initial).ToList();
        Check(listed.Count > 0 && listed.All(g => g.fromBattle && !g.isRelief && g.price > 0) &&
            listed.Any(g => g.soldEquipment != null), "army victory stocks home market");
        // 交换攻守方向，正式野战队战败也应获得补偿，守方获得真实可买的战利品。
        var raider = new MapWarband(null, old, invader.tile, "突袭队") { isFieldArmy = true, homeLocation = target };
        raider.TryAddUnit(UnitRegistry.CreateInstance("human_militia"));
        bands.Add(raider);
        long beforeRaid = old.treasury;
        int beforeDefense = source.marketGoods.Count;
        Check(!(bool)Call("FightNpc", raider, invader) && source.marketGoods.Count > beforeDefense &&
            old.treasury > beforeRaid && target.marketGoods.Any(g => g.isRelief), "defender victory");
        var sale = listed.First(g => g.soldEquipment != null);
        // 模拟后获胜方可能恰好是基地城。此处和后续材料购买均测试队伍收货。
        Set("tradeFromField", true);
        Set("cityInterfaceLocation", source);
        Set("gold", sale.price);
        Call("BuyMarketGood", sale);
        Check(!source.marketGoods.Contains(sale) && teams.FirstTeam.Bag.GetItems().Any(it =>
            it.equipment == sale.soldEquipment) && Get<int>("gold") == 0, "buy battle gear");
        Set("cityInterfaceLocation", null);
        var deposit = world.locations.First(s => s.gathering != null && !s.gathering.occupied &&
            bands.All(a => a.tile != s.tile));
        var worker = new MapWarband(null, old, deposit.tile, "采集队") { isPatrolSquad = true, homeLocation = target };
        worker.TryAddUnit(UnitRegistry.CreateInstance("human_militia"));
        bands.Add(worker);
        worker.objective = deposit;
        Call("ResolveArrival", worker);
        var mines = Get<Dictionary<WorldLocation, MapWarband>>("patrolGatherers");
        Check(mines[deposit] == worker, "claim");
        long beforePatrol = old.treasury;
        int patrolStock = target.marketGoods.Count;
        invader.tile = deposit.tile;
        invader.objective = deposit;
        Call("ResolveArrival", invader);
        Check(!bands.Contains(worker) && mines[deposit] == invader, "capture mine");
        Check(old.treasury == beforePatrol && target.marketGoods.Count == patrolStock, "patrol no relief");
        Call("ReleaseMine", invader);
        Check(!deposit.gathering.occupied && !mines.ContainsKey(deposit), "release mine");
        var vacant = (from y in Enumerable.Range(0, world.height)
                      from x in Enumerable.Range(0, world.width)
                      let tile = new Vector2Int(x, y)
                      where NpcPolicy.Distance(tile, target.tile) <= 3 && !bands.Any(a => a.tile == tile)
                        && CityBuilding.CanPlace(world, target, CityBuildingPlan.All[(int)CityBuildingKind.Barracks], tile)
                      select tile).Take(2).ToArray();
        var post = new CityBuilding { x = vacant[0].x, y = vacant[0].y, kind = CityBuildingKind.Barracks };
        Check(post.Attach(world, target), "post");
        invader.tile = vacant[1];
        foreach (var enemy in bands.Where(a => winner.IsEnemy(a.faction.id) && a.Mobile &&
                     NpcPolicy.Distance(a.tile, source.tile) <= 5).ToList()) Call("RemoveForce", enemy);
        // 隔离回城补员的优先级，仅检查进攻目标。
        for (int i = 1; i < 14; i++) invader.TryAddUnit(UnitRegistry.CreateInstance("human_militia"));
        Call("PlanMarch", invader);
        Check(invader.objective?.building?.kind == CityBuildingKind.Barracks, "strategic priority");
        invader.tile = post.Tile;
        invader.objective = post.marker;
        Call("ResolveArrival", invader);
        Check(!target.buildings.Contains(post) && !world.locations.Contains(post.marker), "destroy post");
        invader.tile = target.tile;
        var defeated = new MapWarband(null, old, target.tile, "城防") { isGarrison = true, homeLocation = target };
        defeated.TryAddUnit(UnitRegistry.CreateInstance("human_militia"));
        bands.Add(defeated);
        long beforeLoss = old.treasury;
        Call("RefreshCityMarket", target);
        int relief = target.marketGoods.Count(g => g.isRelief);
        Check((bool)Call("FightNpc", invader, defeated) && old.treasury - beforeLoss ==
            Math.Max(1, CityEconomy.CalculateDailyIncome(target.prosperity)/10) &&
            target.marketGoods.Count(g => g.isRelief) == relief + 1, "defender loss grants gold and material");
        Call("ConquerCity", invader, target);
        int mobilize = winner.mobilizeDay;
        Check(mobilize >= NpcPolicy.ConsolidationDays, "consolidate after conquest");
        Check(!target.marketGoods.Any(g => g.isRelief), "conqueror does not inherit relief");
        Check(target.ownerFactionId == winner.id && invader.isGarrison && !invader.isFieldArmy, "transfer");
        Check(old.defeated == (live[0].Count() == 1) && !FactionRegistry.Wild.defeated && !FactionRegistry.Player.defeated, "extinction");
        Check(!winner.IsEnemy(old.id) && !old.IsEnemy(winner.id), "peace");
        // 富裕且一直在后方补充人员的城市也不能建立第五支野战队。
        target.prosperity = 7000;
        winner.treasury = 10000000;
        for (int i = 0; i < 35; i++) Call("RecruitForCity", winner, target, 500f, 1, new System.Random(i));
        Check((int)Call("FieldCount", target) == 4, "four field armies");
        // 实际购买和售罄存档。这里沿用同一座经历过战争的城市，检查战利品与材料分开保存。
        Set("cityInterfaceLocation", source);
        var lot = source.marketGoods.First(g => g.BatchMaterial);
        int Quantity() => teams.FirstTeam.Bag.GetQuantity(lot.definitionId, (ItemQuality)lot.quality);
        int owned = Quantity();
        Set("gold", lot.price - 1);
        Call("BuyMarketGood", lot);
        Check(Quantity() == owned && source.marketGoods.Contains(lot) && Get<int>("gold") == lot.price - 1, "not enough gold");
        Set("gold", lot.price * 2);
        Call("BuyMarketGood", lot);
        Call("BuyMarketGood", lot);
        Check(Quantity() == owned + lot.quantity && Get<int>("gold") == lot.price &&
            !source.marketGoods.Contains(lot), "buy full lot once at listed price and quality");
        source.marketGoods.RemoveAll(g => g.BatchMaterial);
        int restockDay = source.nextMaterialDay;
        var unsold = target.marketGoods.Where(g => g.BatchMaterial).ToArray();
        Check(unsold.Length >= 9, "unsold lots before save");
        int stock = source.marketGoods.Count(g => g.fromBattle);
        Check(stock > 0, "battle supply before save");
        FactionRegistry.Find(source.ownerFactionId).GainReputation(221);
        var recruitDef = RecruitmentBuildingRegistry.FindByRace(source.race).First(b => b.rank == 1);
        var school = (RecruitmentBuildingSystem)Call("GetOrCreateCityBuildingSystem", source);
        school.ForceBuild(recruitDef.id);
        Set("gold", 50000);
        Check(((string)Call("RecruitSoldiers", recruitDef, 2)).StartsWith("已招募"), "recruit before save");
        source.nextRemoteOrder = 333.5f;
        int shelf = source.marketGoods.Count;
        var snapshot = teams.Capture(1, 0);
        Call("SaveCities", snapshot);
        string json = snapshot.Serialize();
        var saved = PlayerTeamSystem.Snapshot.Deserialize(json);
        int count = bands.Count(a => a.faction.ActiveCity);
        var owners = world.regionCities.Select(c => c.ownerFactionId).ToList();
        var next = ProceduralWorldGenerator.GenerateLayout(settings);
        Set("world", next);
        bands.Clear();
        Get<Dictionary<WorldLocation,MapWarband>>("patrolGatherers").Clear();
        Get<List<NpcConflict>>("conflicts").Clear();
        Set("savedCities", saved.cities);
        Set("savedNpcWorld", saved.npcWorld);
        Set("previousBuildingDays", saved.buildingDays);
        Call("SetupFactionsAndWarbands", start);
        Call("RestoreCities");
        Check(next.regionCities.Select(c => c.ownerFactionId).SequenceEqual(owners), "restored ownership");
        Check(FactionRegistry.Find(winner.id).mobilizeDay == mobilize, "restored consolidation");
        Check(count == bands.Count && bands.All(a => a.faction.id == a.homeLocation.ownerFactionId), "restored armies");
        Check(next.locations.Count(s => s.gathering != null) == saved.npcWorld.mines.Count, "restored mines");
        Check(next.regionCities.Single(c => c.tile == source.tile).marketGoods.Count(g => g.fromBattle) == stock,
            "battle supplies survive save and load");
        var loaded = next.regionCities.Single(c => c.tile == source.tile);
        var restoredSchool = (RecruitmentBuildingSystem)Call("GetOrCreateCityBuildingSystem", loaded);
        var quota = restoredSchool.PlayerQuota(UnitRegistry.CreateInstance(recruitDef.unitId),
            Standing.Trusted, loaded.militaryTradition, Mathf.FloorToInt(saved.buildingDays));
        Check(restoredSchool.IsBuilt(recruitDef.id) && quota.limit - quota.remaining == 2, "restored recruitment count");
        var other = next.regionCities.Single(c => c.tile == target.tile);
        Call("RefreshCityMarket", loaded);
        Call("RefreshCityMarket", other);
        Check(FactionRegistry.Find(loaded.ownerFactionId).PlayerReputation == 221 &&
            loaded.nextRemoteOrder == 333.5f && loaded.marketGoods.Count == shelf, "restored reputation, remote cooldown and shelves");
        Check(loaded.nextMaterialDay == restockDay && !loaded.marketGoods.Any(g => g.BatchMaterial), "sold out through reload");
        string Key(MarketGood good) => $"{good.materialSource}/{good.definitionId}/{good.quantity}/{good.quality}/{good.price}";
        Check(other.marketGoods.Where(g => g.BatchMaterial).Select(Key).SequenceEqual(unsold.Select(Key)), "restore exact stock");
        Get<CampaignProgress>("campaign").strongestCraft = 7;
        for (int i = 1; i <= 3; i++)
        {
            Set("worldTimeSeconds", i * daySeconds);
            Call("RefreshCityMarket", loaded);
            bool due = Mathf.FloorToInt(saved.buildingDays) + i >= restockDay;
            Check(loaded.marketGoods.Any(g => g.BatchMaterial) == due, "regional schedule");
        }
        var batch = loaded.marketGoods.Where(g => g.BatchMaterial).ToArray();
        Check(batch.Length >= 9 && batch.All(g => g.rank is 3 or 4) && loaded.nextMaterialDay == restockDay + 3,
            "new tier and three day period");
        Call("RefreshCityMarket", loaded);
        Check(loaded.marketGoods.Where(g => g.BatchMaterial).SequenceEqual(batch), "no reroll on re-entry");
        Debug.Log($"NPC_CHECK PASS savedBytes={json.Length} forces={count}");
    }
}
