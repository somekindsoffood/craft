// 逻辑回归入口。独立编译，引用游戏程序集和 UnityEngine.CoreModule。
using System;
using System.Collections.Generic;
using UnityEngine;

public static class BalanceChecks
{
    private static int checks;
    private static void Check(bool passed, string message)
    {
        if (!passed) throw new Exception(message);
        checks++;
    }

    private static GameUnit Militia(int rate)
    {
        GameUnit u = UnitRegistry.CreateInstance("human_militia");
        u.maxRecoveryRate = rate;
        u.maxHealth = u.health = 10;
        return u;
    }

    private static void Fight()
    {
        int three = 0;
        foreach (var unit in UnitRegistry.Units)
        {
            Check(unit.skills.Count >= 1 && unit.skills.Count <= 3, unit.id);
            if (unit.skills.Count == 3) three++;
            Check(unit.maxMorale == 100 && unit.maxRecoveryRate == 50, unit.id);
            foreach (var skill in unit.skills)
            {
                Check(!unit.IsSkillUnlocked(skill), "naked " + unit.id);
                var full = unit.Copy();
                foreach (var slot in full.equipmentSlots) slot.armamentPercent = 100;
                Check(full.IsSkillUnlocked(skill) && full.SkillValue(skill) > skill.effectValue, "full " + unit.id);
            }
        }
        Console.WriteLine($"skills {UnitRegistry.Units.Count} formations, {three} with 3");
        var hero = new GameCharacter { id = "test", displayName = "英雄", maxHealth = 200, health = 135,
            attackPower = 10000, criticalChance = 100, attackRange = 3, attackEfficiency = 100 };
        using var a = new GameWarband("a", "A");
        using var b = new GameWarband("b", "B");
        Check(a.AddCharacter(hero), "hero");
        Check(a.AddUnit(Militia(50), 1, 1), "other");
        Check(b.AddUnit(Militia(60), 1000, 1000), "stack");
        Check(b.AddUnit(Militia(0)), "other");
        using var fight = new BattleSystem(a,b,null,111);
        fight.Start();
        var h = fight.Actors[0];
        Check(h.health == 135 && h.StartingHealth == 135, "start hp");
        h.health = 85;
        Check(fight.Heal(h,h,200)==50 && h.health==135,"entry cap");
        h.health = 5;
        Check(fight.Heal(h,h,200)==50 && fight.Heal(h,h,1)==0,"cumulative cap");
        h.health = 135;
        var u = fight.Actors[2];
        new BattleSkillContext(fight,h,null,BattleSkillTriggerTiming.ActionStart).DealSkillDamage(u);
        Check(u.health==0 && u.WoundedCount > 540 && u.WoundedCount < 660, "wounds 60%");
        int dead = u.DeadCount;
        Check(fight.Heal(h,u,100)==0,"opponent");
        Check(fight.Heal(fight.Actors[3],u,99999)==10*(1000-dead) && u.DeadCount==dead && u.WoundedCount==0,"dead not revived");
        Check(fight.Heal(fight.Actors[3],u,99999)==0,"no duplicate");
        Check(fight.Events[fight.Events.Count - 2].description.Contains("暴击") ||
            new List<BattleEvent>(fight.Events).Exists(e=>e.description.Contains("暴击")), "crit");
        Console.WriteLine($"1000 casualties, wounded {1000-dead}, dead {dead}");
        h.morale = 50;
        Check(h.ProcChance(60)==30,"morale");
    }

    private static void Economy()
    {
        EquipmentCraftQualityPreview initial = null;
        foreach (int points in new[] { 0, 5000 })
        {
            var p = new CampaignProgress { activity = points * 0.6, elapsedSeconds = points * 36 };
            var bag = new InventorySystem(3, false);
            var smith = new BlacksmithWorkshopSystem(false)
            {
                Trials = new HolyTrialProgress(), CraftCompleted = p.CompleteCraft
            };
            const BlacksmithFunction station = BlacksmithFunction.Forging;
            var worker = CharacterRegistry.CreateInstance("character_004");
            worker.LearnProfessionSkills();
            Check(worker.GetSkillLevel("production_forging_forging_7", SkillType.Production) == 0,
                "development taught a skill");
            Check(smith.AssignWorker(station, worker, out var msg), msg);
            var recipe = EconomyRules.OrderRecipe(7);
            Check(recipe != null && !smith.BlueprintProficiency.IsUnlocked(recipe.id), "free recipe");
            smith.BlueprintProficiency.Unlock(recipe.id);
            string tool = BlacksmithFunctionRules.ToolId(station, 7);
            EconomyRules.Give(bag, ItemRegistry.CreateInstance(tool).ToInventoryItem());
            Check(smith.SelectTool(station, tool, bag, out msg), msg);
            foreach (var req in recipe.materialRequirements)
            {
                var material = ItemRegistry.CreateInstance(req.id);
                material.SetQuality(ItemQuality.Perfect);
                EconomyRules.Give(bag, material.ToInventoryItem(7 * req.amount));
            }
            Check(!smith.TryEnqueueBlueprint(station, recipe, bag, out msg), "missing skills");
            worker.AddProductionExperience(20000);
            Check(worker.GetSkillLevel("production_forging_forging_7", SkillType.Production) > 0,
                "personal promotion");
            Check(smith.TryGetBlueprintQualityPreview(station, recipe, bag, ItemQualityRules.AllMask, true,
                out var novice, out msg) && novice.holyBonus == 0, "before mastery " + msg);
            for (int i = 0; i < 40; i++)
                smith.BlueprintProficiency.RegisterCraft(recipe.id, EquipmentQuality.Fine);
            Check(smith.TryGetBlueprintQualityPreview(station, recipe, bag, ItemQualityRules.AllMask, true,
                out var preview, out msg), msg);
            Check(preview.holyBonus == 4.5f && preview.probabilities[8] > 0, "natural holy");
            initial ??= preview;
            Check(initial.totalScore == preview.totalScore, "development changed quality");
            for (int i = 0; i < 9; i++)
                Check(initial.probabilities[i] == preview.probabilities[i], "development changed probability");
            for (int i = 0; i < 6 && !smith.Trials.completed; i++)
            {
                Check(smith.TryEnqueueBlueprint(station, recipe, bag, out msg), msg);
                var job = smith.GetQueue(station)[0];
                Check(job.qualityScore == preview.totalScore && job.durationSeconds == 480, "queue");
                smith.Tick(500, bag);
            }
            Check(smith.Trials.completed && bag.GetItems().Exists(
                item => item.equipment?.quality == EquipmentQuality.Holy), "holy");
            Check(p.strongestCraft == 7 && p.Points > points, "observer");
            var save = new PlayerTeamSystem.Snapshot
                { campaign = p, holyTrials = smith.Trials, bag = bag.GetItems() };
            save.rosters.Add(new PlayerTeamSystem.Roster
                { people = new List<GameCharacter>{worker}, units = new List<GameUnit>{Militia(0)} });
            var restored = PlayerTeamSystem.Snapshot.Deserialize(save.Serialize());
            Check(restored.holyTrials.completed && restored.holyTrials.attempts == smith.Trials.attempts &&
                restored.bag.Count == bag.GetItems().Count && restored.rosters[0].units[0].maxRecoveryRate == 0,
                "save");
            Console.WriteLine($"development={points}, T7 score={preview.totalScore}, trials={smith.Trials.attempts}");
        }
    }

    private static InventoryItem KeyFor(InventoryItem chest)
    {
        foreach (var recipe in EquipmentRegistry.Definitions)
            if (recipe.category == chest.key.category && recipe.rank == chest.key.rank)
            {
                var gear = recipe.CreateInstance();
                gear.SetQuality(chest.key.quality);
                return gear.ToInventoryItem();
            }
        throw new Exception("invalid key");
    }

    private static void Gems()
    {
        GemBlueprintItemRules.EnsureRegistered();
        const BlacksmithFunction station = BlacksmithFunction.Processing;
        var shop = new BlacksmithWorkshopSystem(false);
        var bag = new InventorySystem(1, false);
        bag.SetWarehouse();
        var worker = CharacterRegistry.CreateInstance("character_004");
        for (int i = 1; i <= 5; i++)
        {
            var skill = SkillRegistry.CreateInstance("production_processing_gem_" + i);
            skill.level = i;
            worker.AddSkill(skill);
            bag.Receive(ItemRegistry.CreateInstance(BlacksmithFunctionRules.ToolId(station,i)).ToInventoryItem());
        }
        Check(shop.AssignWorker(station,worker,out var msg), msg);
        Check(GemRegistry.Definitions.Count == 35, "gem count");
        int[] rawCounts = new int[4];
        foreach (var d in ItemRegistry.Definitions)
        {
            if (d.type != ItemType.RawGem) continue;
            var item = d.CreateInstance();
            item.SetQuality(ItemQuality.Perfect);
            Check(item.quality == ItemQuality.None && item.QualityLabel == "" && !item.IsStackable &&
                item.value == d.value && item.rawGemAttributes.quality >= 10 && item.rawGemAttributes.quality <= 300,
                "raw gem quality " + d.id);
            rawCounts[d.rank]++;
        }
        Check(rawCounts[1] == 7 && rawCounts[2] == 7 && rawCounts[3] == 7, "raw gem tiers");

        // 每行按炎心、霜蓝、森语、暮紫、曜金、月影、虚空排列。
        int[,] costs = { {70,65,75,55,60,80,50}, {350,325,375,275,300,400,250},
            {2100,2090,2125,2050,2100,2080,2100}, {2450,2480,2430,2460,2510,2545,2480},
            {3000,3015,2000,2950,4200,2945,2900} };
        int[,] seconds = { {45,45,45,45,45,45,45}, {60,60,60,60,60,60,60},
            {135,180,135,195,195,120,255}, {285,375,405,435,390,315,450},
            {540,465,570,525,480,450,555} };
        int elapsed = 0, steps = 0;
        void Craft(GemDefinition d)
        {
            foreach (var part in d.materialRequirements)
            {
                var sub = GemRegistry.Find(part.definitionId);
                if (sub == null) continue;
                Check(sub.rank < d.rank, "recipe cycle");
                for (int i = 0; i < part.amount; i++) Craft(sub);
            }
            string tool = BlacksmithFunctionRules.ToolId(station,d.rank);
            Check(shop.SelectTool(station,tool,bag,out string reason), reason);
            Check(shop.TryEnqueueGemBlueprint(d,bag,out reason), d.displayName + reason);
            var job = shop.GetQueue(station)[0];
            Check(job.durationSeconds == d.craftTimeSeconds, "same-tier duration");
            var consumed = new List<InventoryItem>(job.consumedMaterials);
            Check(shop.TryCancelJob(station,job.id,bag,out reason), reason);
            foreach (var entry in consumed) Check(bag.GetItems().Contains(entry), "refund instance");
            Check(shop.TryEnqueueGemBlueprint(d,bag,out reason), reason);
            elapsed += d.craftTimeSeconds;
            steps++;
            shop.Tick(d.craftTimeSeconds,bag);
            Check(shop.GetQueue(station).Count == 0 && bag.HasItem(d.id), "missing gem " + d.id);
        }

        foreach (var d in GemRegistry.Definitions) shop.BlueprintProficiency.Unlock(d.id);
        foreach (var d in GemRegistry.Definitions)
        {
            elapsed = steps = 0;
            int series = (int.Parse(d.id.Substring(4)) - 1) / 5;
            int cost = 0, count = 0;
            Check(!shop.TryEnqueueGemBlueprint(d,bag,out _), "free gem");
            foreach (var part in d.rawMaterials)
            for (int i = 0; i < part.Value; i++)
            {
                var raw = ItemRegistry.CreateInstance(part.Key);
                cost += raw.value;
                count++;
                raw.rawGemAttributes.quality = 221;
                raw.rawGemAttributes.luster = 122;
                raw.rawGemAttributes.pattern = 100;
                bag.Receive(raw.ToInventoryItem());
            }
            Craft(d);
            var result = bag.FindItem(d.id);
            var attrs = result.item.gemAttributes;
            Check(attrs.quality == 221 && attrs.luster == 122 && attrs.pattern == 100 &&
                attrs.sourceStoneCount == d.rank, "inheritance or sockets " + d.id);
            Check(steps == d.totalOperations && steps <= 7 && count <= 6 &&
                cost == costs[d.rank-1,series] && cost == d.totalMaterialValue &&
                elapsed == seconds[d.rank-1,series] && elapsed == d.totalSeconds, "budget " + d.id);
            Check(bag.RemoveItem(result) && bag.Used == 5, "ingredients left over");
        }
        var building = ItemRegistry.CreateInstance(ItemRegistry.GetMaterialId("黑曜石")).ToInventoryItem();
        bag.Receive(building);
        Check(!bag.TryTakeGemMaterials(GemRegistry.Find("gem_31"), out _) &&
            bag.GetItems().Contains(building), "same-name building material");
        var first = GemRegistry.CreateInstance("gem_23",null).ToInventoryItem();
        bag.Receive(first);
        Check(!bag.TryTakeGemMaterials(GemRegistry.Find("gem_25"), out _) &&
            bag.GetItems().Contains(first), "only one of two gems available");
        Check(!GemCraftingSystem.TryCreate(GemRegistry.Find("gem_25"), new[] { first, first },
            null, out _,out _), "reused gem");
        var rawInput = ItemRegistry.CreateInstance("raw_gem_15");
        rawInput.rawGemAttributes = new RawGemAttributes { quality = 70, luster = 80, pattern = 210 };
        var cut = GemRegistry.CreateInstance("gem_2",
            new GemAttributes { quality = 190, luster = 260, pattern = 180 });
        Check(GemCraftingSystem.TryCreate(GemRegistry.Find("gem_3"),
            new[] { rawInput.ToInventoryItem(), cut.ToInventoryItem() }, null, out var resultGem, out _) &&
            resultGem.gemAttributes.quality == 130 && resultGem.gemAttributes.luster == 170 &&
            resultGem.gemAttributes.pattern == 195, "mixed gem attributes");
        var legacy = ItemRegistry.CreateInstance("raw_gem_1").ToInventoryItem();
        legacy.displayName = legacy.item.displayName = "炎心原石";
        legacy.item.quality = ItemQuality.Perfect;
        var oldGem = GemRegistry.CreateInstance("gem_5",null).ToInventoryItem();
        oldGem.displayName = oldGem.item.displayName = "炎界耀晶";
        var oldPlan = ItemRegistry.CreateInstance("gem_blueprint_gem_5").ToInventoryItem();
        oldPlan.displayName = oldPlan.item.displayName = "图纸：炎界耀晶";
        var save = new PlayerTeamSystem.Snapshot {bag = new List<InventoryItem>{legacy,oldGem,oldPlan}};
        var restored = PlayerTeamSystem.Snapshot.Deserialize(save.Serialize()).bag;
        Check(restored[0].displayName == "赤榴石" && restored[0].item.quality == ItemQuality.None &&
            restored[0].item.instanceId == legacy.item.instanceId && restored[1].displayName == "太阳的最后一滴血" &&
            restored[2].displayName == "图纸：太阳的最后一滴血", "legacy gem names");
        Console.WriteLine("21 stones, 35 recipes, full workshop chains and saved gem migration");
    }

    private static void Chests()
    {
        var random = new System.Random(84);
        var field = InventorySystem.FieldBag();
        var warehouse = new InventorySystem(2, false);
        warehouse.SetWarehouse();
        warehouse.EnableBlacksmithCounter();
        int[] min = {3,4,8,12}, max = {3,7,11,16};
        for (int i = 1; i <= 7; i++)
        for (int theme = 0; theme < 3; theme++)
        foreach (ChestSize size in Enum.GetValues(typeof(ChestSize)))
        {
            var chest = TreasureChest.Create(theme, size, i, random);
            var key = KeyFor(chest);
            Check(field.AddItem(chest) && field.AddItem(key), "give");
            Check(!TreasureChest.Open(field, chest, key, random, out _), "field open");
            Check(field.TransferTo(warehouse, chest), "deposit");
            Check(!TreasureChest.Open(warehouse, chest, key, random, out _), "wrong bag");
            Check(field.TransferTo(warehouse, key), "deposit equipment");
            key.equipment.SetQuality(EquipmentQuality.Damaged);
            Check(!TreasureChest.Open(warehouse, chest, key, random, out _), "bad key");
            key.equipment.SetQuality(chest.key.quality);
            warehouse.Counter.SetListed(key, true);
            Check(!TreasureChest.Open(warehouse, chest, key, random, out _), "listed key");
            warehouse.Counter.SetListed(key, false);
            key.equipment.rank--;
            Check(!TreasureChest.Open(warehouse, chest, key, random, out _), "too low rank");
            key.equipment.rank++;
            key.equipment.category = "unmatched";
            Check(!TreasureChest.Open(warehouse, chest, key, random, out _), "wrong category");
            key.equipment.category = chest.key.category;
            if (theme == 1) key.equipment.rank++;
            if (theme == 2) key.equipment.SetQuality(EquipmentQuality.Legendary);
            Check(TreasureChest.Open(warehouse, chest, key, random, out var result), result);
            int n = result.Split('、').Length;
            Check(n >= min[(int)size] && n <= max[(int)size] && !warehouse.GetItems().Contains(key), result);
            Check(!TreasureChest.Open(warehouse, chest, key, random, out _), "duplicate");
        }
        int legendary = 0, six = 0;
        for (int i = 1; i <= 7; i++)
        for (int j = 0; j < 500; j++)
        {
            var req = TreasureChest.RollKey(i, (ChestSize)(j % 4), random);
            Check(req.rank >= 1 && req.rank <= (i == 7 ? 6 : 5) &&
                req.quality >= EquipmentQuality.Qualified && req.quality <=
                (i == 7 ? EquipmentQuality.Legendary : EquipmentQuality.Epic), "key bounds");
            if (req.rank == 6) six++;
            if (req.quality == EquipmentQuality.Legendary) legendary++;
        }
        Check(six > 0 && legendary > 0, "missing rare keys");
        var legacy = ItemRegistry.CreateInstance("chest_Dungeon_Large_7").ToInventoryItem(3);
        field.Receive(legacy);
        Check(field.Used == 3 && field.GetItems().TrueForAll(x => x.key != null), "legacy chest");
        for (int i = field.Used; i < field.Capacity; i++)
            field.Receive(TreasureChest.Create(0, ChestSize.Small, 1, random));
        field.Receive(TreasureChest.Create(0, ChestSize.Large, 3, random));
        Check(field.Pending.Count == 1 && field.Capacity == 10 && field.Used == 10 &&
            !field.HasFreeSlot && !field.AddItemToEnd(TreasureChest.Create(0, ChestSize.Small, 1, random)), "overflow");
        int cash = 99;
        Check(!field.Expand(ref cash) && cash == 99, "upgrade without funds");
        cash = 5000;
        for (int step = 1; step <= 9; step++)
        {
            Check(field.ExpansionCost == step * 100 && field.Expand(ref cash) &&
                field.Capacity == (step + 1) * 10 && field.Pending.Count == 0, "expand");
            while (field.Used < field.Capacity)
                Check(field.AddItem(TreasureChest.Create(0, ChestSize.Small, 1, random)), "expanded slots");
        }
        Check(cash == 500 && !field.Expand(ref cash) && cash == 500 && !warehouse.Expand(ref cash), "max capacity");
        field.DepositAll(warehouse);
        Check(field.Pending.Count == 0 && field.Used == 0, "deposit all");
        var teamSystem = PlayerTeamSystem.CreateTeamTest(new Vector2Int(),new Vector2());
        var home = new WorldLocation {type = WorldLocationType.City, name = "home"};
        teamSystem.SetBaseCity(home, new Vector2());
        var second = teamSystem.CreateTeam(teamSystem.FirstTeam);
        Check(second != null && second.Bag != teamSystem.FirstTeam.Bag, "independent");
        var special = TreasureChest.Create(1, ChestSize.Huge, 7, random);
        Check(second.Bag.Expand(ref cash) && second.Bag.Capacity == 20 && teamSystem.FirstTeam.Bag.Capacity == 10,
            "independent capacity");
        second.Bag.Receive(special);
        var save = PlayerTeamSystem.Snapshot.Deserialize(teamSystem.Capture(1,0).Serialize());
        Check(teamSystem.Restore(save, _ => new Vector2(), new List<WorldLocation>{home}) &&
            teamSystem.FirstTeam.Bag.Used == 0 && teamSystem.FirstTeam.Bag.Capacity == 10 &&
            teamSystem.Teams[2].Bag.Capacity == 20 && teamSystem.Teams[2].Bag.GetItems()[0].key.Label == special.key.Label,
            "restored key");
        Console.WriteLine($"84 chests, 3500 key rolls, T7 legendary={legendary} rank6={six}");
    }

    private static void Locations()
    {
        var random = new System.Random(88);
        for (int rank = 1; rank <= 7; rank++)
        {
            int sum = 0, n = 0;
            foreach (var unit in UnitRegistry.Units)
                if (unit.rank == rank) { sum += unit.maxFormationCount * unit.RecruitmentCost; n++; }
            Check(n == 9, "units");
            int gold = EconomyRules.WatermillGold(rank, random);
            Check(gold >= sum * 0.135 / n - 1 && gold <= sum * 0.165 / n + 1, "watermill");
        }
        int[] counts = new int[5];
        var bag = InventorySystem.FieldBag();
        for (int seed = 0; seed < 300; seed++)
        {
            var state = GatheringLocationSystem.CreateState(GatheringLocationSystem.Definitions[seed % 56],
                GatheringRichness.Treasure, random);
            var ev = new LocationEventState(seed, state, state.Definition.rank);
            var seen = new HashSet<LocationEventKind>();
            int rounds = 0;
            while (!state.IsDepleted && ++rounds < 90)
            {
                GatheringLocationSystem.CompleteGatheringCycle(state, random);
                ev.Check(state);
                if (ev.Pending == LocationEventKind.None) continue;
                Check(seen.Add(ev.Pending) && !state.inExtraSeam && !state.IsDepleted, "repeated event");
                counts[(int)ev.Pending]++;
                if (ev.Pending == LocationEventKind.Attack)
                {
                    using var attackers = ev.BuildGuards();
                    Check(attackers.CombatFormations.Count > 0, "empty raid");
                    ev.Fighting = true;
                    ev.Resolve(true, state, bag);
                }
                else
                {
                    var choice = ev.Pending;
                    ev.Check(state);
                    Check(choice == ev.Pending && !ev.Fighting, "wait");
                    ev.Decide(state,bag,true);
                }
            }
            Check(rounds < 90 && state.IsDepleted, "seam depletion");
        }
        for (int k = 1; k <= 3; k++) Check(counts[k] > 0, "event");
        for (int rank = 1; rank <= 7; rank++)
        {
            var ev = new LocationEventState(0, null, rank);
            for (int seed = 1; seed < 100 && ev.Pending != LocationEventKind.GuardedCache; seed++)
                ev = new LocationEventState(seed, null, rank);
            var loot = InventorySystem.FieldBag();
            ev.Decide(null, loot, true);
            Check(ev.Pending == LocationEventKind.GuardedCache && !ev.Fighting && loot.Used == 0,
                "guarded cache waits for a challenge");
            using var enemy = ev.BuildGuards();
            foreach (var entry in enemy.CombatFormations)
                Check(entry.unit.rank <= rank && UnitRegistry.CreateInstance(entry.unit.id) != null,
                    "guard must be from units");
            ev.Fighting = true;
            ev.Resolve(false, null, loot);
            Check(!ev.Fighting && !ev.Finished && loot.Used == 0, "lost challenge");
            using var team = new GameWarband("p", "P");
            team.AddCharacter(new GameCharacter { id = "p", displayName = "英雄", maxHealth = 10000000,
                health = 10000000, attackPower = 10000000, attackRange = 3, attackEfficiency = 100 });
            using var battle = new BattleSystem(team,enemy,null,rank);
            ev.Fighting = true;
            var status = battle.RunToCompletion();
            ev.Resolve(status == BattleStatus.LeftVictory, null, loot);
            Check(ev.Finished && loot.Used == 1 && ev.Resolve(true,null,loot) == "" && loot.Used == 1,
                "guarded cache must pay once after victory: " + status);
        }
        Console.WriteLine($"300 sites: raids {counts[1]}, seams {counts[2]}, caches {counts[3]}");
    }

    private static void Orders()
    {
        var city = new WorldLocation{name="城",type=WorldLocationType.City, ownerFactionId="town"};
        var loc = new WorldLocation{name="矿",type=WorldLocationType.Adventure,site=new AdventureSite(SiteKind.Mine,0,88)};
        var world = new GeneratedWorld{locations=new List<WorldLocation>{city,loc}};
        var manager = new MissionManager(world,new List<MapWarband>(),null,10,0,_ => 1);
        var advanced = new MissionManager(world,new List<MapWarband>(),null,10,0,_ => 7);
        var highOrder = advanced.GetAvailable(city).Find(m=>m.type==MissionType.CraftOrder);
        Check(highOrder?.requestedRank == 7 && highOrder.reward.gold >= EconomyRules.RewardValue(7),
            "local orders");
        var order=manager.GetAvailable(city).Find(m=>m.type==MissionType.CraftOrder);
        Check(manager.Accept(order),"craft accept");
        var bag=new InventorySystem(1,false);
        var gear=EquipmentRegistry.Find(order.recipeId).CreateInstance();
        gear.SetQuality(EquipmentQuality.Fine);
        bag.AddItem(gear.ToInventoryItem());
        Check(!manager.SubmitEquipment(order,gear,1,bag,out _),"purchased gear");
        var purchased = gear;
        gear = gear.Duplicate();
        gear.playerCrafted=true;
        bag.AddItem(gear.ToInventoryItem());
        Check(manager.SubmitEquipment(order,gear,1,bag,out var msg),msg);
        Check(bag.GetItems().Exists(item=>item.equipment == purchased),"correct instance");
        Check(manager.TrySettle(order,out _,out _),"craft settle");
        var visit=manager.GetAvailable(city).Find(m=>m.type==MissionType.SiteVisit);
        Check(manager.Accept(visit),"visit accept");
        manager.NotifySiteAction(new AdventureSite(SiteKind.Mine,0,88));
        Check(!manager.CanSettle(visit),"wrong site");
        manager.NotifySiteAction(loc.site);
        world.locations.Remove(loc);
        manager.ValidateTargets();
        Check(manager.TrySettle(visit,out _,out _) && !manager.TrySettle(visit,out _,out _),"visit settle");
    }

    // 只估算单个工匠、同阶工具、材料齐全时的生产工时。不以世界发展度决定制造进度。
    private static int TimeToLegend(int minutes, int gatheringMinutes)
    {
        var rng = new System.Random(435);
        double gatheringSeconds = 0;
        GatheringLocationState mine = null;
        var worker = CharacterRegistry.CreateInstance("character_004");
        worker.LearnProfessionSkills();
        int seconds = 0;
        while (worker.ProductionProfessionTier < 4)
        {
            int rank = worker.ProductionProfessionTier * 2 - 1;
            int duration = EconomyRules.ForgeSeconds(rank);
            seconds += duration;
            int experience = rank * 10;
            gatheringSeconds += duration * (double)gatheringMinutes / minutes;
            while (gatheringSeconds >= EconomyRules.MiningSeconds(rank))
            {
                if (mine == null || mine.remainingReserve == 0 || mine.Definition.rank != rank)
                {
                    foreach (var site in GatheringLocationSystem.Definitions)
                    {
                        if (site.rank != rank || site.resourceType != GatheringResourceType.Mineral) continue;
                        mine = GatheringLocationSystem.CreateState(site, GatheringRichness.Normal, rng);
                        break;
                    }
                }
                gatheringSeconds -= EconomyRules.MiningSeconds(rank);
                experience += GatheringLocationSystem.CompleteGatheringCycle(mine, rng).reserveConsumed * rank;
            }
            worker.AddProductionExperience(experience);
            if (seconds > 100 * 3600) throw new Exception("no profession promotion");
        }
        return seconds;
    }

    private static void Simulate()
    {
        var recipe = EconomyRules.OrderRecipe(7);
        var rng = new System.Random(2917);
        var results = new List<int>();
        for (int run = 0; run < 1000; run++)
        {
            var trial = new HolyTrialProgress();
            float mastery = 0f;
            int total = 0;
            while (!trial.completed)
            {
                float prof = EquipmentCraftQualityRules.CalculateProficiencyScore(mastery, recipe);
                float material = prof < 1 ? 1f : 3f;
                float score = EquipmentCraftQualityRules.CalculateScore(material, 0, prof, 0,
                    HolyTrialProgress.ScoreBonus(7, material, prof));
                var quality = trial.Guaranteed(7, material, prof) ? EquipmentQuality.Holy :
                    EquipmentCraftQualityRules.RollQuality(score, material, prof, (float)rng.NextDouble());
                mastery += EquipmentCraftQualityRules.GetMasteryPointsForQuality(quality);
                trial.Record(new EquipmentItem(recipe) { quality = quality }, trial.Eligible(7, material, prof));
                total += EconomyRules.ForgeSeconds(7);
                if (total > 100 * EconomyRules.ForgeSeconds(7)) throw new Exception("unreachable");
            }
            results.Add(total);
        }
        results.Sort();
        foreach (var (minutes, gathering) in new[] { (24, 0), (16, 8), (24, 8), (32, 8) })
        {
            int seconds = TimeToLegend(minutes, gathering);
            float divisor = 60f * minutes;
            float Hours(int index) => (seconds + results[index]) / divisor;
            Console.WriteLine($"forge {minutes} gather {gathering} min/h T7={seconds/divisor:0.00}h " +
                $"p10={Hours(100):0.00}h p50={Hours(500):0.00}h p90={Hours(900):0.00}h");
        }
    }

    private static void RecoveryEdges()
    {
        foreach (int rate in new[] {0,100})
        {
            var unit=Militia(rate);
            using var left = new GameWarband("ally","ally");
            using var right = new GameWarband("opponent","opponent");
            var healer = new GameCharacter {id="healer", displayName="治疗者", health=200, maxHealth=200,
                attackCount=0, attackRange=1, position=UnitPosition.Back};
            healer.skills.Add(SkillRegistry.CreateInstance("revive_1"));
            left.AddCharacter(healer);
            left.AddUnit(unit,3,3);
            var foe = Militia(50);
            foe.attackPower=100;
            foe.attackCount=0;
            right.AddUnit(foe);
            using var battle=new BattleSystem(left,right,null,22);
            battle.Start();
            var target=battle.Actors[1];
            var strike = new BattleSkillContext(battle,battle.Actors[2],null,BattleSkillTriggerTiming.ActionStart);
            strike.DealSkillDamage(target);
            Check(!target.IsAlive && target.WoundedCount == (rate==0 ? 0 : 3),"all casualties");
            battle.ExecuteRound();
            battle.ExecuteRound();
            Check(!target.IsAlive,"early revive");
            battle.ExecuteRound();
            Check(target.WoundedCount == 0 && target.RemainingStackCount == (rate==0 ? 0 : 3),"round 3");
            if (target.IsAlive)
            {
                strike.DealSkillDamage(target);
                Check(battle.Heal(battle.Actors[0],target,1)==1 && target.WoundedCount==2,"partial");
                Check(target.EffectiveAttackPower==unit.attackPower,"living power");
                Check(battle.Heal(battle.Actors[0],target,500)==29 && target.DeadCount==0,"full again");
            }
        }
    }

    private static void ProgressEdges()
    {
        var p = new CampaignProgress{elapsedSeconds=360000};
        Check(p.Points==0,"idle");
        for (int i=0;i<7;i++)
        {
            p.elapsedSeconds = i*30000;
            p.activity = 500*i;
            Check(p.NpcStrength(7) <= p.ReferenceStrength+0.751f &&
                p.NpcStrength(1) >= p.ReferenceStrength-0.751f, "npc clamp");
        }
        var idle = new CampaignProgress { elapsedSeconds = p.elapsedSeconds };
        Check(p.NpcStrength(1) > idle.NpcStrength(1), "static NPC");
        var weak = new AdventureSite(SiteKind.Dungeon, 1, 73, () => 3, () => 1);
        var strong = new AdventureSite(SiteKind.Dungeon, 1, 73, () => 3, () => 7);
        Check(weak.DungeonRank == 3 && strong.DungeonRank == 3, "dungeon loot tier");
        for (int i = 0; i < weak.stages.Count; i++)
        {
            Check(weak.stages[i].guard.rank < strong.stages[i].guard.rank, "guard rank");
            Check(weak.stages[i].RewardLabel == strong.stages[i].RewardLabel, "dungeon rewards");
        }
        var old = new PlayerTeamSystem.Snapshot { campaign = p }.Serialize()
            .Replace("\"holyAttempts\":0", "\"holyAttempts\":4")
            .Replace("\"holyTrials\":null,", "");
        Check(PlayerTeamSystem.Snapshot.Deserialize(old).holyTrials.attempts == 4, "legacy trials");
        var trial = new HolyTrialProgress();
        Check(!trial.Guaranteed(7,3,1), "early guarantee");
        trial.attempts = 5;
        Check(trial.Guaranteed(7,2.5f,1) && !trial.Guaranteed(7,2.49f,1) &&
            !trial.Guaranteed(7,3,0.75f) && !trial.Guaranteed(6,3,1), "trial constraints");
    }

    public static void Main()
    {
        EquipmentBlueprintItemRules.EnsureRegistered();
        Fight();
        RecoveryEdges();
        ProgressEdges();
        Gems();
        Chests();
        Locations();
        Orders();
        Economy();
        Simulate();
        Console.WriteLine($"PASS {checks} checks");
    }
}
