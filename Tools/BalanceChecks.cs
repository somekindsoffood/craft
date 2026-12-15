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

    private static void Blessings()
    {
        var b = new CraftBlessing();
        var teams = PlayerTeamSystem.CreateTeamTest(Vector2Int.zero, Vector2.zero);
        var team = teams.FirstTeam;
        Check(!b.TryActivateBattle(team) && !b.TryActivateLuck() && !b.TryActivateAbundance(), "empty meters");
        b.AddCharge(BlessingKind.Battle, 100);
        Check(!b.TryActivate() && !b.TryActivateLuck() && !b.TryActivateAbundance(), "battle only");
        b.AddCharge(BlessingKind.Forge, 100);
        b.AddCharge(BlessingKind.Luck, 100);
        b.AddCharge(BlessingKind.Abundance, 100);
        Check(!b.TryActivateBattle(teams.Base) && !b.TryActivateBattle(null) && b.TryActivateBattle(team)
            && b.ChargeFor(BlessingKind.Battle) == 0 && b.CanActivate, "only battle meter spent");
        b.AddCharge(BlessingKind.Battle, 100);
        Check(!b.TryActivateBattle(team) && b.TryActivateLuck() && b.RewardBonus == 5
            && b.ChargeFor(BlessingKind.Luck) == 0, "single pending battle");
        b.Tick(24.5f);
        b.AddCharge(BlessingKind.Luck, 100);
        Check(!b.TryActivateLuck() && b.TryActivateAbundance() && b.ChargeFor(BlessingKind.Abundance) == 0
            && b.TryActivate() && b.Charge == 0 && b.Available == 5, "four concurrent blessings");
        b.AddCharge(BlessingKind.Abundance, 23);
        b.AddCharge(BlessingKind.Forge, 57);
        b.Tick(10);
        var snapshot = new PlayerTeamSystem.Snapshot { blessing = b };
        b = PlayerTeamSystem.Snapshot.Deserialize(snapshot.Serialize()).blessing;
        Check(b.LuckSeconds == 85.5f && b.AbundanceSeconds == 110 && b.BattleTeamNumber == team.Number
            && b.Available == 5 && b.Charge == 57 && b.ChargeFor(BlessingKind.Abundance) == 23
            && b.IsFull(BlessingKind.Luck) && b.IsFull(BlessingKind.Battle), "independent meters survive save");
        using var a = new GameWarband("left", "A");
        using var enemy = new GameWarband("right", "B");
        var hero = new GameCharacter {id="test", displayName="英雄", criticalChance=96, criticalDamage=160};
        var unit = Militia(50);
        Check(a.AddCharacter(hero) && a.AddUnit(unit) && enemy.AddUnit(Militia(50)), "blessed team");
        using var battle = new BattleSystem(a,enemy,null,758);
        battle.Start();
        b.ApplyToBattle(team.Number + 1, battle);
        Check(b.BattleTeamNumber == team.Number && battle.Actors[1].criticalChance == 5, "wrong team");
        b.ApplyToBattle(team.Number, battle);
        b.ApplyToBattle(team.Number, battle);
        Check(b.BattleTeamNumber == 0 && battle.Actors[0].criticalChance == 100 &&
            battle.Actors[0].criticalDamage == 180 && battle.Actors[1].criticalChance == 20 &&
            battle.Actors[1].criticalDamage == 170 && battle.Actors[2].criticalChance == 5 &&
            battle.Actors[2].criticalDamage == 150 && unit.criticalChance == 5 && hero.criticalDamage == 160,
            "one battle, heroes and stacks, no permanent changes");

        var bag = new InventorySystem(1,false);
        bag.EnableBlacksmithCounter();
        var counter = bag.Counter;
        counter.Blessing = b;
        for (int i = 0; i < BlacksmithCounter.Capacity; i++)
            bag.AddItem(EquipmentRegistry.Definitions[i].CreateInstance().ToInventoryItem());
        foreach (var item in bag.GetItems()) counter.SetListed(item,true);
        counter.Tick(10);
        Check(counter.WaitingCount == 6, "all six slots ready within ten seconds");
        int basePrice = counter[0].Item.equipment.SalePrice;
        int quote = counter[0].Price;
        Check(quote == Mathf.RoundToInt(basePrice * 1.2f) && counter.TrySell(counter[0], out int sale)
            && sale == quote, "blessed price and payout");
        b.Tick(85.5f);
        Check(b.RewardBonus == 0 && b.AbundanceSeconds == 24.5f, "independent expiration");
        b.Tick(25);
        Check(b.AbundanceSeconds == 0 && counter[1].Price == counter[1].Item.equipment.SalePrice, "pending offer after expiry");
        bag.Dispose();

        var node = GatheringLocationSystem.CreateState(GatheringLocationSystem.Definitions[0],
            GatheringRichness.Treasure, new System.Random(12));
        int extraSeams = 0, extraBoxes = 0;
        for (int seed = 0; seed < 2000; seed++)
        {
            var normal = new LocationEventState(seed,node,1);
            var lucky = new LocationEventState(seed,node,1);
            node.miningProgress = 0.39f;
            normal.Check(node);
            lucky.Check(node,5);
            if (normal.Pending != lucky.Pending) throw new Exception("luck changed attack probability");
            if (normal.Pending != LocationEventKind.None) continue;
            node.miningProgress = 0.69f;
            normal.Check(node);
            lucky.Check(node,5);
            if (normal.Pending != LocationEventKind.None) continue;
            if (lucky.Pending == LocationEventKind.Seam)
            {
                extraSeams++;
                normal.Check(node,5);
                if (normal.Pending != LocationEventKind.None) throw new Exception("luck rerolled a past seam");
                continue;
            }
            node.miningProgress = 0.95f;
            normal.Check(node);
            lucky.Check(node,5);
            if (normal.Pending == LocationEventKind.None && lucky.Pending == LocationEventKind.Cache) extraBoxes++;
        }
        Check(extraSeams > 0 && extraBoxes > 0, "lucky discovery events");
    }

    private static void DynamicAttackRange()
    {
        const UnitPosition front = UnitPosition.Front, middle = UnitPosition.Middle, back = UnitPosition.Back;
        foreach (var method in new[] { AttackMethod.Melee, AttackMethod.Ranged, AttackMethod.Mixed })
        {
            // 逆序加入敌人，确保射程取决于站位，与编队顺序无关。
            using var left = new GameWarband("left", "A");
            using var right = new GameWarband("right", "B");
            left.AddCharacter(new GameCharacter { id = "range", displayName = "测试英雄", speed = 300,
                maxHealth = 1000, health = 1000, attackPower = 100000, attackEfficiency = 100 });
            foreach (var row in new[] { back, middle, front })
            {
                var unit = Militia(50);
                unit.position = row;
                right.AddUnit(unit, 1, 1);
            }
            using var battle = new BattleSystem(left, right, null, 142);
            battle.Start();
            var hero = battle.Actors[0];
            hero.attackMethod = method;
            hero.attackRange = 1;
            hero.attackCount = method == AttackMethod.Ranged ? 1 : 3;
            hero.attackTargetCount = method == AttackMethod.Ranged ? 3 : 1;
            var hits = new List<UnitPosition>();
            battle.EventRaised += e =>
            {
                if (e.type == BattleEventType.AttackHit && e.sourceTeam == BattleTeam.Left)
                    hits.Add(battle.Actors[e.targetId].position);
            };
            battle.ExecuteRound();
            Check(battle.Status == BattleStatus.LeftVictory && hits.Count == 3 &&
                hits[0] == front && hits[1] == middle && hits[2] == back, "dynamic consecutive hits " + method);
        }

        // 同一场战斗内切换溃逃状态，验证空排与恢复后重新计入射程。
        using var a = new GameWarband("a", "A");
        using var b = new GameWarband("b", "B");
        a.AddUnit(Militia(50), 1, 1);
        foreach (var row in new[] { front, middle, back })
        {
            var unit = Militia(50);
            unit.position = row;
            b.AddUnit(unit, 1000, 1000);
        }
        using var fight = new BattleSystem(a, b, new BattleRules { roundEndMoraleLoss = 0 }, 123);
        fight.Start();
        foreach (var actor in fight.Actors)
            actor.attackCount = actor.meleeCounterCount = actor.rangedCounterCount = 0;
        var attacker = fight.Actors[0];
        attacker.attackCount = 20;
        attacker.attackTargetCount = 1;
        var reached = new HashSet<UnitPosition>();
        fight.EventRaised += e =>
        {
            if (e.type == BattleEventType.AttackHit && e.sourceTeam == BattleTeam.Left)
                reached.Add(fight.Actors[e.targetId].position);
        };
        void CheckRange(int range, params UnitPosition[] expected)
        {
            reached.Clear();
            attacker.attackRange = range;
            fight.ExecuteRound();
            Check(reached.SetEquals(expected), $"range {range}, round {fight.Round}: {string.Join(",", reached)}");
        }
        CheckRange(2, front, middle);
        fight.Actors[2].isRouted = true;
        CheckRange(1, front);
        CheckRange(2, front, back);
        fight.Actors[1].isRouted = true;
        CheckRange(1, back);
        fight.Actors[2].isRouted = false;
        CheckRange(1, middle);
        CheckRange(2, middle, back);
        fight.Actors[1].isRouted = false;
        CheckRange(3, front, middle, back);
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
                CraftCompleted = p.CompleteCraft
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
                out var novice, out msg) && novice.proficiencyScore == 0, "before mastery " + msg);
            for (int i = 0; i < 40; i++)
                smith.BlueprintProficiency.RegisterCraft(recipe.id, EquipmentQuality.Fine);
            Check(smith.TryGetBlueprintQualityPreview(station, recipe, bag, ItemQualityRules.AllMask, true,
                out var preview, out msg), msg);
            Check(Mathf.Approximately(preview.totalScore, 4f + preview.specializationScore + preview.collectionBonus) &&
                preview.probabilities[8] == 0, "no trial bonus");
            initial ??= preview;
            Check(initial.totalScore == preview.totalScore, "development changed quality");
            Check(preview.collectionBonus > 0 && preview.collectionBonus < 0.01f, "single quality progress");
            for (int i = 0; i < 9; i++)
                Check(initial.probabilities[i] == preview.probabilities[i], "development changed probability");
            for (int i = 0; i < 7; i++)
            {
                Check(smith.TryEnqueueBlueprint(station, recipe, bag, out msg), msg);
                var job = smith.GetQueue(station)[0];
                Check(Mathf.Approximately(job.qualityScore, 4f + preview.specializationScore +
                    smith.BlueprintProficiency.Collection.ForRank(7).ScoreBonus) && job.durationSeconds == 480, "queue");
                smith.Tick(500, bag);
            }
            Check(bag.GetItems().FindAll(item => item.equipment != null).Count == 7 &&
                !bag.GetItems().Exists(item => item.equipment?.quality == EquipmentQuality.Holy),
                "seventh rank, no forced holy");
            Check(p.strongestCraft == 7 && p.Points > points, "observer");
            var save = new PlayerTeamSystem.Snapshot
                { campaign = p, blessing = smith.Blessing, bag = bag.GetItems() };
            save.rosters.Add(new PlayerTeamSystem.Roster
                { people = new List<GameCharacter>{worker}, units = new List<GameUnit>{Militia(0)} });
            var restored = PlayerTeamSystem.Snapshot.Deserialize(save.Serialize());
            Check(restored.blessing.Available == 0 &&
                restored.bag.Count == bag.GetItems().Count && restored.rosters[0].units[0].maxRecoveryRate == 0,
                "save");
            Console.WriteLine($"development={points}, T7 score={preview.totalScore}, no guarantee");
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

    // 指定位阶和通用奖励的百分位，避免依赖罕见的随机命中。
    private sealed class ChestRolls : System.Random
    {
        private readonly int[] rolls;
        private readonly int quality;
        private readonly bool upper;
        private int index;
        public int Variant { get; set; }
        public ChestRolls(int quality, bool upper, params int[] rolls) : base(503)
        {
            this.quality = quality;
            this.upper = upper;
            this.rolls = rolls;
        }
        public override int Next(int maxValue) => maxValue switch
        {
            100 => rolls[index++ % rolls.Length],
            10000 => quality,
            3 => Variant,
            _ => 0
        };
        public override int Next(int minValue, int maxValue) => upper ? maxValue - 1 : minValue;
    }

    private static void ChestRewards()
    {
        List<InventoryItem> Open(int tier, System.Random rng, bool learned = false)
        {
            var bag = new InventorySystem(1, false) { BlueprintIsUnlocked = _ => learned };
            bag.SetWarehouse();
            var chest = ItemRegistry.CreateInstance($"chest_Arsenal_Small_{tier}").ToInventoryItem();
            TreasureChest.EnsureKey(chest, new System.Random(75));
            var key = KeyFor(chest);
            bag.Receive(chest);
            bag.Receive(key);
            Check(TreasureChest.Open(bag, chest, key, rng, out var message) && bag.Pending.Count == 0, message);
            var result = bag.GetItems();
            bag.Dispose();
            return result;
        }

        int[] rankRolls = { 19, 20, 80 };
        int[,] rareStarts = { {9580,9880,9985}, {9720,9920,9990}, {9860,9960,9995} };
        for (int i = 0; i < 3; i++)
        for (int q = 0; q < 3; q++)
        for (int delta = -1; delta <= 0; delta++)
        {
            var gear = Open(4,new ChestRolls(rareStarts[i,q]+delta,false,rankRolls[i],12,99));
            Check(gear.Count == 3 && gear.TrueForAll(x => x.equipment.rank == i+3 &&
                (int)x.equipment.quality == (int)EquipmentQuality.Legendary+q+delta &&
                x.equipment.processingPoints == (i == 0 ? 4 : 5)), "relative quality threshold");
        }
        // 旧军械箱只有通用抽。最后两个百分位各出一件，同种遗物合并入库。
        Check(!Open(4, new ChestRolls(0,false,50,97)).Exists(x => x.item.type == ItemType.Special),
            "relic lower boundary");
        for (int tier = 1; tier <= 7; tier++)
        for (int variant = 0; variant < CraftRelic.VariantsPerTier; variant++)
        {
            var drops = Open(tier, new ChestRolls(0,false,50,98) { Variant = variant });
            var expected = CraftRelic.Get(Math.Min(tier, CraftRelic.MaxTier), variant);
            Check(drops.Count == 1 && drops[0].quantity == 3 && drops[0].item.type == ItemType.Special &&
                drops[0].item.definitionId == expected.id && drops[0].item.quality == ItemQuality.None, "chest relic");
        }
        Check(Open(5, new ChestRolls(0,false,19,99))[0].item.rank == 4 &&
            Open(5, new ChestRolls(0,false,80,99))[0].item.rank == 6, "chest relic rank spread");

        int[] low = {40,55,70,90,110,130,150}, high = {90,110,135,155,180,200,220};
        for (int tier = 1; tier <= 7; tier++)
        {
            var minimum = Open(tier,new ChestRolls(0,false,50,12,0));
            Check(minimum.TrueForAll(x => x.equipment.quality == EquipmentQuality.Fine &&
                x.equipment.rank == tier), "gear floor");
            foreach (bool upper in new[] {false,true})
            {
                int stat = upper ? high[tier-1] : low[tier-1];
                var gems = Open(tier,new ChestRolls(0,upper,50,78,99));
                Check(gems.Count == 3 && gems.TrueForAll(x => x.item.gemAttributes.quality == stat &&
                    x.item.gemAttributes.luster == stat && x.item.gemAttributes.pattern == stat &&
                    x.item.gemAttributes.sourceStoneCount == x.item.rank), "chest gem range");
            }
            var raw = Open(tier,new ChestRolls(0,true,50,79,99),true);
            Check(raw.Count == 3 && raw.TrueForAll(x => x.quantity == 1 && x.item.type == ItemType.RawGem &&
                x.item.quality == ItemQuality.None && x.item.rawGemAttributes.quality == 125+tier*25),
                "learned gem blueprint fallback");
            var supplies = Open(tier,new ChestRolls(0,false,50,85));
            var recipe = System.Linq.Enumerable.First(EquipmentRegistry.Definitions,d => d.rank == tier);
            var requirements = EquipmentRefinementRules.GetRequirements(recipe.CreateInstance());
            Check(supplies.Count == requirements.Count, "refinement kit");
            foreach (var part in requirements)
                Check(supplies.Exists(x => x.item.definitionId == part.ItemId && x.quantity == 30*part.amount),
                    "ten complete refinements per draw");
        }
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
            string[] rows = result.Split('、');
            int n = rows.Length;
            int themed = size == ChestSize.Huge ? 3 : size == ChestSize.Large ? 2 : 1;
            for (int j = 0; j < n; j++)
                Check(rows[j].Contains(j < themed ? "主题抽" : "通用抽") && !rows[j].Contains("金币"), rows[j]);
            Check(n >= min[(int)size] && n <= max[(int)size] && !warehouse.GetItems().Contains(key), result);
            Check(!TreasureChest.Open(warehouse, chest, key, random, out _), "duplicate");

            var tooltip = new List<string>();
            TreasureChest.Describe(chest, tooltip);
            Check(tooltip.Exists(line => line.Contains("圣遗物")), "relic weight in chest tooltip");
            // 固定 99，通用抽必出人类圣遗物，主题抽仍按自身候选结算。
            var relic = CraftRelic.Get(Math.Min(i + 1, CraftRelic.MaxTier));
            int before = warehouse.GetConsumableQuantity(relic.id);
            warehouse.Receive(chest);
            warehouse.Receive(key);
            Check(TreasureChest.Open(warehouse, chest, key, new ChestRolls(0,false,99), out var forced) &&
                warehouse.GetConsumableQuantity(relic.id) == before + min[(int)size] - themed &&
                forced.Contains(relic.Label) && forced.Contains(relic.displayName), "relic common draws only");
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

    private sealed class CyclePercentiles : System.Random
    {
        private int next;
        public override int Next(int maxValue) => maxValue == 100 ? next++ % 100 : 0;
    }

    private static void SoulGathering()
    {
        foreach (var site in GatheringLocationSystem.Definitions)
        {
            if (site.resourceType != GatheringResourceType.Soul) continue;
            // 贫瘠点一轮开采 100 个基础单位。每个单位依次抽类型、阶位和品质，
            // 类型抽取每次前进 3 格，恰好覆盖 0–99 的所有百分位。
            var state = new GatheringLocationState { definitionId = site.id,
                richness = GatheringRichness.Barren, maxReserve = 1000, remainingReserve = 1000 };
            var result = GatheringLocationSystem.CompleteGatheringCycle(state, new CyclePercentiles());
            int Count(ItemType type)
            {
                int total = 0;
                foreach (var drop in result.drops)
                    if (ItemRegistry.Find(drop.definitionId).type == type) total += drop.quantity;
                return total;
            }
            Check(result.totalQuantity == 100 && Count(ItemType.Soul) == 55 &&
                Count(ItemType.MagicStone) == 18 && Count(ItemType.Blood) == 14 &&
                Count(ItemType.Leather) == 13, $"soul gathering rank {site.rank}");
        }
    }

    private static void SiteServices()
    {
        int permanent = 0, temporary = 0, wonders = 0;
        foreach (var kind in AdventureSite.Kinds)
        {
            if (AdventureSite.IsWonder(kind)) wonders += AdventureSite.WonderCount(kind);
            else if (AdventureSite.IsPermanent(kind)) permanent++;
            else temporary++;
            foreach (int rank in new[] {1, 7})
            {
                var site = new AdventureSite(kind, 0, 52, () => 3, null, () => rank);
                if (!site.IsMerchant || kind == SiteKind.Caravan) continue;
                Check(site.offers.Count == 6, "merchant inventory");
                foreach (var offer in site.offers)
                {
                    var item = offer.item;
                    int r = item.equipment?.rank ?? item.item.rank;
                    if (item.item?.definitionId == EquipmentBlueprintItemRules.ScrollId) continue;
                    if (item.item?.type == ItemType.RawGem) Check(rank == 1 ? r == 1 : r >= 2, "raw tier");
                    else if (item.item?.type == ItemType.Gem || GemBlueprintItemRules.IsBlueprintItem(item.item?.definitionId))
                        Check(rank == 1 ? r <= 2 : r >= 4, "gem tier");
                    else Check(r >= rank-2 && r <= rank+1, $"stock {kind} {rank}/{r}");
                }
            }
        }
        Check(permanent == 9 && temporary == 12 && wonders == 4, "site counts");
        var settings = new WorldGenerationSettings();
        Check(!settings.FogOfWarEnabled, "new world defaults to visible");
        settings.fogOfWar = true;
        Check(settings.FogOfWarEnabled, "normal world can enable fog");
        for (int scenario = WorldGenerationSettings.ResourceGatheringTest;
            scenario <= WorldGenerationSettings.SiteTest; scenario++)
        {
            settings.testScenario = scenario;
            Check(!settings.FogOfWarEnabled, "no fog in test " + scenario);
        }
        settings.testScenario = WorldGenerationSettings.NoTestScenario;
        Check(settings.FogOfWarEnabled, "test leaves world fog selection intact");
        var explored = new MapExploration(24,24);
        Check(explored.Reveal(new Vector2Int(12,12),5) == 91 &&
            explored.Reveal(new Vector2Int(12,12),5) == 0, "watchtower range");
        Check(new MapExploration(24,24).Reveal(new Vector2Int(11,12),5) == 91, "odd column range");
        var unit = UnitRegistry.CreateInstance("human_militia");
        unit.formationCount = 10;
        var forge = new AdventureSite(SiteKind.Refinery,0,8);
        int cash = 0;
        Check(!forge.Refine(unit,0,ref cash), "empty armament");
        var sword = EquipmentRegistry.Find("iron_sword_001").CreateInstance();
        sword.SetQuality(EquipmentQuality.Poor);
        sword.baseCombatStats = new EquipmentCombatStats {attackPower = 100};
        sword.randomCombatStats.Clear();
        var slot = unit.equipmentSlots[0];
        Check(slot.AddEquipmentStack(sword,5,10) == 5 && unit.TotalArmamentPercent == 25, "half slot");
        int attack = unit.GetEquipmentCombatStats().attackPower;
        Check(!forge.Refine(unit,0,ref cash) && unit.TotalArmamentPercent == 25, "unpaid refine");
        cash = 100000;
        Check(forge.Refine(unit,0,ref cash) && slot.equippedQuantity == 5 &&
            unit.TotalArmamentPercent == 32.5f && unit.GetEquipmentCombatStats().attackPower > attack, "refine stats");
        var snapshot = new PlayerTeamSystem.Snapshot();
        snapshot.rosters.Add(new PlayerTeamSystem.Roster {units = new List<GameUnit> {unit}});
        var copy = PlayerTeamSystem.Snapshot.Deserialize(snapshot.Serialize()).rosters[0].units[0];
        UnitRegistry.RestoreEquipmentRules(copy);
        Check(copy.TotalArmamentPercent == 32.5f && copy.GetEquipmentCombatStats().attackPower ==
            unit.GetEquipmentCombatStats().attackPower, "refinement save");
        Check(copy.equipmentSlots[0].AddEquipmentStack(sword,5,10) == 5 &&
            copy.TotalArmamentPercent == 57.5f, "new gear unaffected");
        for (int i = 0; i < 4; i++) Check(forge.Refine(copy,0,ref cash), "repeat");
        Check(copy.TotalArmamentPercent == 100 && copy.equipmentSlots[0].armamentPercent == 200 &&
            !forge.Refine(copy,0,ref cash), "cap");
        var temple = new AdventureSite(SiteKind.Monastery,0,25);
        unit.injuredCount = 2;
        Check(temple.Treat(new TeamMember(unit),ref cash) && unit.formationCount == 12 &&
            unit.injuredCount == 0 && !temple.Treat(new TeamMember(unit),ref cash), "soldier treatment");
        var hero = new GameCharacter {isInjured = true, health = 0, maxHealth = 100, rank = 1};
        Check(temple.Treat(new TeamMember(hero),ref cash) && hero.CanFight && hero.health == 100, "hero treatment");
        var bag = InventorySystem.FieldBag();
        var materials = new HashSet<GatheringResourceType>();
        foreach (var kind in new[] { SiteKind.Survey, SiteKind.Hunter })
        {
            var site = new AdventureSite(kind,0,56);
            for (int i = 0; i < 35; i++)
            {
                var target = site.StartHunt(Vector2Int.zero, i%7+1);
                Check(target.CanFight && site.StartHunt(Vector2Int.zero,1) == null, "one target");
                Check(site.FinishHunt(target,bag) != null && site.FinishHunt(target,bag) == null, "one prize");
                materials.Add(site.HuntMaterial);
            }
        }
        Check(materials.Count == 8, "all resource families");
        var warehouse = new InventorySystem(1,false);
        warehouse.SetWarehouse();
        bag.DepositAll(warehouse);
        Check(bag.Pending.Count == 0 && bag.Used == 0 && warehouse.Used > 0, "post shipment");
        var team = PlayerTeamSystem.CreateTeamTest(Vector2Int.zero,Vector2.zero).FirstTeam;
        var depths = new HashSet<int>();
        bool missed = false, received = false;
        foreach (var person in team.Characters.Members)
            if (person.CanFight) { person.attackPower = 1000000; person.health = person.maxHealth = 1000000; }
        for (int seed = 0; seed < 100 && depths.Count < 7; seed++)
        {
            var dungeon = new AdventureSite(SiteKind.Dungeon,0,seed);
            if (!depths.Add(dungeon.stages.Count)) continue;
            while (dungeon.CurrentStage != null)
            {
                var stage = dungeon.CurrentStage;
                Check(dungeon.BeginStage(team,team.currentTile,0,null,out var msg),msg);
                using var encounter = dungeon.DungeonBattle;
                Check(encounter.LeftFormationCount == team.Characters.HeroCount, "only heroes");
                encounter.resultStatus = encounter.Battle.RunToCompletion();
                encounter.finished = true;
                Check(encounter.resultStatus == BattleStatus.LeftVictory, "heroes victory");
                int before = cash;
                Check(dungeon.ResolveStage(encounter,bag,ref cash) != null &&
                    dungeon.ResolveStage(encounter,bag,ref cash) == null, "one stage resolution");
                Check(cash-before == (stage.awarded == true ? stage.gold : 0), "stage payment");
                if (dungeon.CurrentStage == null) Check(stage.awarded == true, "final always");
                else if (stage.awarded == true) received = true;
                else missed = true;
            }
        }
        Check(depths.Count == 7 && missed && received, "dungeon depth and partial rewards");
        Console.WriteLine("Location services, refinement, fog, hunts, 1-7 dungeon layers passed");
    }

    private static void LocationTerrainChecks()
    {
        foreach (SiteKind kind in Enum.GetValues(typeof(SiteKind)))
        {
            var allowed = AdventureSite.TerrainFor(kind);
            Check(allowed != LocationTerrain.None && (allowed & ~LocationTerrain.AllLand) == 0, kind.ToString());
        }
        foreach (var point in GatheringLocationSystem.Definitions)
            Check(point.allowedTerrain != LocationTerrain.None &&
                (point.allowedTerrain & ~LocationTerrain.AllLand) == 0, point.id);

        // 唯一可用格为指定的地形，检查实际营地生成及登记，而非仅检查配置。
        foreach (TerrainType terrain in Enum.GetValues(typeof(TerrainType)))
        {
            var city = new WorldLocation { type = WorldLocationType.City, tile = Vector2Int.zero };
            var world = new GeneratedWorld
            {
                width = 8, height = 1, terrain = new TerrainType[8], regionOwner = new int[8],
                locations = new List<WorldLocation> { city }, regionCities = new List<WorldLocation> { city }
            };
            world.terrain[0] = TerrainType.Plains;
            world.terrain[7] = terrain;
            var bands = new List<MapWarband>();
            var camps = new CampManager(world, bands, 187);
            camps.InitializeStartingCamps(6);
            if (ProceduralWorldGenerator.IsWater(terrain))
            {
                Check(camps.Camps.Count == 0, "water " + terrain);
                continue;
            }
            Check(camps.Camps.Count == 1 && bands.Count == 1 && world.locations.Count == 2, "spawn " + terrain);
            var camp = camps.Camps[0];
            var location = world.locations[1];
            Check(location.IsTemporary && location.camp == camp && location.CanExistOn(terrain)
                && location.tile == camp.warband.tile && location.tile.x == 7, "camp location " + terrain);
            if (terrain == TerrainType.Mountains)
            {
                Check(camps.ClearCamp(camp, null, 8) != null && camps.ClearCamp(camp, null, 9) == null,
                    "clear camp once");
            }
            else
            {
                camps.ProcessThroughDay(35, false);
                Check(camps.Camps.Count == 1 && camp.lastReinforcementDay == 33, "camp day 29");
                var missions = new MissionManager(world, bands, camps, 75, 34, _ => camp.definition.rank);
                var order = missions.GetAvailable(city).Find(m => m.targetCamp == camp);
                Check(order != null && order.expiresDay == 35 && missions.Accept(order), "camp deadline");
                order.failureGoldPenalty = 100;
                camp.isEngaged = terrain == TerrainType.SnowMountains || terrain == TerrainType.Hills;
                if (camp.isEngaged)
                {
                    missions.MarkPlayerEngagement(camp.warband);
                    bands.Remove(camp.warband);
                }
                camps.ProcessThroughDay(36, false);
                missions.ProcessThroughDay(36);
                Check(missions.ConsumePendingGoldPenalty() == 0, "camp expired without penalty");
                if (camp.isEngaged)
                {
                    Check(camps.Camps.Count == 1 && missions.IsAccepted(order), "preserve camp in battle");
                    if (terrain == TerrainType.Hills)
                    {
                        Check(camps.ClearCamp(camp, null, 36) != null, "camp victory");
                        missions.NotifyCampCleared(camp);
                        Check(order.state == MissionState.ReadyToTurnIn && order.expiresDay >= 41,
                            "camp delivery after expiry");
                    }
                    else
                    {
                        missions.EndPlayerEngagement(camp.warband);
                        camps.RestoreAfterBattle(camp, null, 36);
                        missions.ValidateTargets();
                        Check(!missions.IsAccepted(order), "expired after loss");
                    }
                }
                else Check(!missions.IsAccepted(order), "expired camp mission");
            }
            Check(camps.Camps.Count == 0 && bands.Count == 0 && world.locations.Count == 1,
                "camp removal " + terrain);
        }
    }

    private static void Locations()
    {
        SoulGathering();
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
        foreach (var (minutes, gathering) in new[] { (24, 0), (16, 8), (24, 8), (32, 8) })
        {
            float hours = TimeToLegend(minutes, gathering) / (60f * minutes);
            Console.WriteLine($"forge {minutes} gather {gathering} min/h T7={hours:0.00}h");
        }
    }

    private static void CollectionChecks()
    {
        var tracker = new BlueprintProficiencyTracker(false);
        var collection = tracker.Collection;
        var one = collection.ForRank(1);
        int[] points = { 3, 3, 4, 4, 5, 5, 6, 6, 7 };
        Check(EquipmentCollection.PointsPerBlueprint == 43 && CraftRelic.MaxTier == 6, "collection constants");
        var keys = new HashSet<(int, string, string)>();
        foreach (var recipe in EquipmentRegistry.Definitions)
            Check(keys.Add((recipe.rank, recipe.category, recipe.displayName)), "duplicate " + recipe.displayName);
        var bow = EquipmentRegistry.Find("hunter_bow_001");
        Check(bow != null && bow.displayName == "猎弓" && EquipmentRegistry.Find("doc_bow_hunter") == null,
            "only one hunter bow definition");
        var gear = bow.CreateInstance();
        gear.definitionId = "doc_bow_hunter";
        var plan = ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.GetItemId(bow.id));
        plan.definitionId = "blueprint_doc_bow_hunter";
        var snapshot = new PlayerTeamSystem.Snapshot
            { bag = new List<InventoryItem> { gear.ToInventoryItem(), plan.ToInventoryItem(3) } };
        var restored = PlayerTeamSystem.Snapshot.Deserialize(snapshot.Serialize()).bag;
        Check(restored[0].equipment.definitionId == bow.id && restored[0].equipment.instanceId == gear.instanceId &&
            restored[1].item.definitionId == EquipmentBlueprintItemRules.GetItemId(bow.id) &&
            restored[1].quantity == 3, "legacy bow and paper");
        for (int rank = 1; rank <= 7; rank++)
        {
            var tier = collection.ForRank(rank);
            int expected = 0;
            foreach (var recipe in EquipmentRegistry.Definitions) if (recipe.rank == rank) expected++;
            Check(tier.TotalPoints == 43 * expected && tier.Completion == 0 && tier.Produced == 0,
                "include unlearned recipes " + rank);
        }
        string first = one.Blueprints[0].id;
        tracker.Unlock(first);
        int total = 0;
        for (int i=0; i<points.Length; i++)
        {
            var quality = (EquipmentQuality)i;
            float gained = tracker.RegisterCraft(first, quality, true);
            total += points[i];
            Check(gained == EquipmentCraftQualityRules.GetMasteryPointsForQuality(quality) &&
                collection.Count(first,quality) == 2 && one.Points == total, "double counts once for points");
            tracker.RegisterCraft(first, quality);
            Check(one.Points == total && collection.Count(first,quality) == 3, "repeat quality");
        }
        Check(collection.Total(first) == 27 && one.Produced == 27 && one.Points == 43 &&
            Mathf.Approximately(one.ScoreBonus, 43f/one.TotalPoints), "linear progression");
        tracker.UnlockAllBlueprints();
        tracker.RegisterCraft(GemRegistry.Definitions[0].id, ItemQuality.Perfect);
        Check(one.Points == 43 && one.Produced == 27, "gem excluded");
        for (int i=1; i<one.Blueprints.Count; i++)
        {
            for (int q=0; q<points.Length; q++)
                tracker.RegisterCraft(one.Blueprints[i].id, (EquipmentQuality)q);
            if (i == one.Blueprints.Count / 2)
                Check(one.Completion >= 0.5f && one.ScoreBonus == 0.5f, "50 percent cap");
        }
        Check(one.Completion == 1 && one.ScoreBonus == 0.5f && collection.ForRank(2).ScoreBonus == 0,
            "progress continues after cap, independent ranks");
    }

    private static void CraftModifiers()
    {
        var smith = new BlacksmithWorkshopSystem(false);
        var bag = new InventorySystem(3, false);
        var tracker = smith.BlueprintProficiency;
        var recipe = EquipmentRegistry.Find("iron_sword_001");
        const BlacksmithFunction station = BlacksmithFunction.Forging;
        var worker = CharacterRegistry.CreateInstance("character_004");
        worker.LearnProfessionSkills();
        Check(smith.AssignWorker(station, worker, out var msg), msg);
        tracker.Unlock(recipe.id);
        string tool = BlacksmithFunctionRules.ToolId(station, 1);
        EconomyRules.Give(bag, ItemRegistry.CreateInstance(tool).ToInventoryItem());
        Check(smith.SelectTool(station, tool, bag, out msg), msg);
        foreach (var part in recipe.materialRequirements)
        {
            var item = ItemRegistry.CreateInstance(part.id);
            item.SetQuality(ItemQuality.Perfect);
            EconomyRules.Give(bag, item.ToInventoryItem(50));
        }
        EquipmentCraftQualityPreview Preview()
        {
            Check(smith.TryGetBlueprintQualityPreview(station, recipe, bag,
                ItemQualityRules.Bit(ItemQuality.Perfect), true, out var preview, out var reason), reason);
            return preview;
        }
        float start = Preview().totalScore;
        worker.AddProductionExperience(20000);
        Check(Preview().totalScore == start, "exceeding manufacture requirements has no bonus");
        worker.AddSkill(SkillRegistry.CreateInstance(EquipmentSpecializationRules.SkillIdForCategory("弓"),10));
        Check(Preview().totalScore == start, "wrong specialization");
        worker.AddSkill(SkillRegistry.CreateInstance(EquipmentSpecializationRules.SkillIdForCategory("剑"),10));
        Check(Preview().specializationScore == 1.5f, "matching specialization");
        for (int i = 0; i < 12; i++) tracker.RegisterCraft(recipe.id, EquipmentQuality.Qualified);
        EconomyRules.Give(bag, ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.GetItemId(recipe.id)).ToInventoryItem(8));
        EconomyRules.Give(bag, ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId).ToInventoryItem(40));
        for (int i=1; i<=3; i++)
        {
            Check(tracker.TryUpgrade(recipe.id, BlueprintTrack.Quality, i, bag), "quality upgrade");
            Check(tracker.TryUpgrade(recipe.id, BlueprintTrack.Commerce, i, bag), "commerce upgrade");
            if (i<3) Check(tracker.TryUpgrade(recipe.id, BlueprintTrack.Material, i, bag), "materials");
        }
        var rank = tracker.Collection.ForRank(recipe.rank);
        Check(Mathf.Approximately(Preview().totalScore, 6 + rank.ScoreBonus) &&
            Preview().probabilities[8] == 0, "base with collection");
        var exact = new CraftOptions(true, 0);
        Check(exact.RequiredAmount(tracker.GetUpgrades(recipe.id), 4) == 5, "discount then round up");
        smith.SetOptions(recipe.id, exact);
        Check(Mathf.Approximately(Preview().totalScore, 7 + rank.ScoreBonus) &&
            Preview().probabilities[8] > 0, "precision plus first collection points");
        string legacySave = new PlayerTeamSystem.Snapshot().Serialize()
            .Replace("\"blessing\":null", "\"blessing\":{\"enabled\":false,\"remaining\":0}");
        var legacy = PlayerTeamSystem.Snapshot.Deserialize(legacySave).blessing;
        Check(legacy.Charge == 0 && !legacy.Active && legacy.ForgeBonus == 0.5f, "legacy save starts with basic forge");
        var migrated = PlayerTeamSystem.Snapshot.Deserialize(legacySave.Replace("\"enabled\":false", "\"charge\":72")).blessing;
        Check(migrated.Charge == 72 && migrated.ChargeFor(BlessingKind.Battle) == 0
            && migrated.ChargeFor(BlessingKind.Abundance) == 0 && migrated.ChargeFor(BlessingKind.Luck) == 0,
            "legacy charge belongs to forge");
        var blessing = smith.Blessing;
        blessing.AddCharge(-1);
        Check(blessing.Charge == 0 && !blessing.TryActivate(), "empty blessing");
        blessing.AddCharge(99);
        Check(!blessing.TryActivate() && blessing.Charge == 99 && !blessing.Active, "insufficient charge");
        var charging = new PlayerTeamSystem.Snapshot { blessing = blessing };
        Check(PlayerTeamSystem.Snapshot.Deserialize(charging.Serialize()).blessing.Charge == 99, "charge saved");
        blessing.AddCharge(int.MaxValue);
        Check(blessing.Charge == 100 && blessing.CanActivate && !blessing.Active &&
            Mathf.Approximately(Preview().totalScore, 7 + rank.ScoreBonus), "full charge waits for activation");
        for (int tier=1; tier<=4; tier++)
        {
            float chance = EquipmentCraftQualityRules.GetEffectiveProbabilities(
                7f + 0.25f*tier, 3, 1, true)[8];
            Check(Mathf.Approximately(chance, 0.075f*tier), "fractional holy chance");
        }
        Check(blessing.TryActivate() && blessing.Charge == 0 && blessing.Available == 5 &&
            !blessing.TryActivate() && Mathf.Approximately(Preview().totalScore, 7.5f + rank.ScoreBonus), "activate blessing");
        Check(smith.TryEnqueueBlueprint(station, recipe, bag, out msg), msg);
        var locked = smith.GetQueue(station)[0];
        float lockedScore = locked.qualityScore;
        foreach (var other in rank.Blueprints)
        {
            if (other.id == recipe.id) continue;
            tracker.Unlock(other.id);
            for (int q = 0; q < 9; q++) tracker.RegisterCraft(other.id, (EquipmentQuality)q);
            if (rank.ScoreBonus == 0.5f) break;
        }
        Check(rank.ScoreBonus == 0.5f && locked.qualityScore == lockedScore &&
            locked.qualityScore < 8f, "collection cannot change a queued craft");
        Check(smith.TryCancelJob(station, locked.id, bag, out msg), msg);
        Check(Preview().totalScore == 8f, "collection applies to other blueprints at same rank");
        for (int i=0; i<6; i++)
        {
            Check(smith.TryEnqueueBlueprint(station, recipe, bag, out msg), msg);
            var queued = smith.GetQueue(station)[i];
            Check(queued.blessed == (i < 5) && queued.qualityScore == (i < 5 ? 8f : 7.5f),
                "only first five jobs blessed");
        }
        Check(blessing.Reserved == 5 && blessing.Available == 0 && Preview().totalScore == 7.5f, "cannot overbook");
        Check(smith.TryCancelJob(station, smith.GetQueue(station)[0].id, bag, out msg) &&
            blessing.Available == 1 && !smith.GetQueue(station)[4].blessed, "cancel does not rescore old jobs");
        for (int i=4; i>=0; i--)
            Check(smith.TryCancelJob(station, smith.GetQueue(station)[i].id, bag, out msg), msg);
        Check(blessing.Available == 5 && blessing.Reserved == 0, "all uses refunded");
        var names = new HashSet<string>();
        var races = new[] {UnitRace.Human, UnitRace.Elf, UnitRace.Dwarf};
        var merchant = new AdventureSite(SiteKind.Wanderer, 0, 123);
        for (int i=1; i<=CraftRelic.MaxTier; i++)
        for (int variant=0; variant<CraftRelic.VariantsPerTier; variant++)
        {
            var relic = CraftRelic.Get(i, variant);
            var sample = ItemRegistry.CreateInstance(relic.id).ToInventoryItem();
            Check(relic.tier == i && CraftRelic.Find(relic.id) == relic &&
                sample.item.rank == i && sample.item.IsStackable && sample.displayName == relic.displayName &&
                names.Add(sample.displayName) && !string.IsNullOrEmpty(relic.lore), "unique named relic");
            sample.item.SetQuality(ItemQuality.Perfect);
            Check(relic.race == races[variant] && sample.item.type == ItemType.Special &&
                sample.equipment == null && sample.item.quality == ItemQuality.None &&
                sample.item.value == EconomyRules.RewardValue(i) &&
                merchant.Quote(sample) == Mathf.RoundToInt(relic.Value * 0.55f), "relic race, type and trade value");
            var old = ItemRegistry.CreateInstance(variant == 0 ? "craft_relic_" + i : relic.id).ToInventoryItem(10);
            old.displayName = old.item.displayName = $"圣遗物 · {i}级";
            old.item.type = ItemType.Miscellaneous;
            old.item.quality = ItemQuality.Normal;
            old.item.value = 0;
            var snapshot = new PlayerTeamSystem.Snapshot { bag = new List<InventoryItem> { old } };
            var loaded = PlayerTeamSystem.Snapshot.Deserialize(snapshot.Serialize()).bag[0];
            Check(loaded.quantity == 10 && loaded.displayName == relic.displayName &&
                loaded.item.displayName == relic.displayName && loaded.item.type == ItemType.Special &&
                loaded.item.quality == ItemQuality.None && loaded.item.value == relic.Value, "legacy relic stack");
            smith.SetOptions(recipe.id, new CraftOptions(true, relic));
            Check(!smith.TryEnqueueBlueprint(station, recipe, bag, out msg) &&
                blessing.Available == 5 && bag.GetQuantity("iron_ore_001") == 50, "missing relic");
            EconomyRules.Give(bag, sample);
            var preview = Preview();
            Check(preview.totalScore == 8f + 0.25f*i && preview.materialScore == 3, "relic score");
            if (i==6) Check(Mathf.Approximately(preview.probabilities[8], 1.15f), "basic forge holy chance");
            Check(smith.CanEnqueueBlueprint(station, recipe, bag, ItemQualityRules.AllMask,
                out int count, out msg) && count == 1, "stock limited by relic");
            Check(smith.TryEnqueueBlueprint(station, recipe, bag, ItemQualityRules.Bit(ItemQuality.Perfect),
                true, out msg), msg);
            var job = smith.GetQueue(station)[0];
            Check(job.durationSeconds == 40 && job.qualityScore == preview.totalScore &&
                job.blessed && job.options.relic == relic && smith.OptionsFor(recipe.id).relicTier == 0,
                "queue matches preview");
            Check(bag.GetQuantity("iron_ore_001") == 44 && bag.GetQuantity(relic.id) == 0 &&
                blessing.Available == 4 && Preview().totalScore == 8f, "precision, reserved");
            var save = new PlayerTeamSystem.Snapshot { blessing = smith.Blessing };
            var restored = PlayerTeamSystem.Snapshot.Deserialize(save.Serialize()).blessing;
            Check(restored.Available == 5 && restored.Active && blessing.Available == 4, "released on load");
            Check(smith.TryEnqueueBlueprint(station, recipe, bag, out msg) &&
                smith.GetQueue(station)[1].blessed && blessing.Available == 3, "second reservation");
            Check(smith.TryCancelJob(station, smith.GetQueue(station)[1].id, bag, out msg), msg);
            if (variant > 0)
                Check(bag.GetQuantity(CraftRelic.Id(i)) == 1, "preserve other relics in the same tier");
            if (i < CraftRelic.MaxTier || variant < CraftRelic.VariantsPerTier - 1)
            {
                Check(smith.TryCancelJob(station, job.id, bag, out msg) && blessing.Available == 5 &&
                    bag.GetQuantity("iron_ore_001") == 50 && bag.GetQuantity(relic.id) == 1,
                    "refund materials and relic and blessing");
            }
            else
            {
                Check(blessing.TryUpgradeForge() && !blessing.TryUpgradeForge() &&
                    blessing.ForgeBonus == 1f && blessing.Available == 4 && job.qualityScore == 9.5f,
                    "upgrade leaves queued score and reservations unchanged");
                Check(smith.TryCancelJob(station, job.id, bag, out msg), msg);
                smith.SetOptions(recipe.id, new CraftOptions(true, relic));
                var upgraded = Preview();
                Check(upgraded.blessingBonus == 1f && upgraded.totalScore == 10f &&
                    Mathf.Approximately(upgraded.probabilities[8], 1.5f), "upgraded forge reaches score ten");
                Check(smith.TryEnqueueBlueprint(station, recipe, bag, out msg), msg);
                var upgradedJob = smith.GetQueue(station)[0];
                smith.SetOptions(recipe.id, default);
                smith.Tick(41,bag);
                Check(smith.GetQueue(station).Count == 0 && bag.GetQuantity(relic.id) == 0 &&
                    blessing.Available == 4 && blessing.Reserved == 0 && upgradedJob.qualityScore == 10f,
                    "finalize upgraded task");
                Check(tracker.Collection.Total(recipe.id) == 12 + (upgradedJob.doubleOutput ? 2 : 1),
                    "queue records only stored output, never cancelled jobs");
            }
        }
        blessing.AddCharge(100);
        Check(!blessing.TryActivate() && blessing.Charge == 100, "second charge cannot overwrite active batch");
        var resumed = PlayerTeamSystem.Snapshot.Deserialize(charging.Serialize()).blessing;
        Check(resumed.ForgeUpgraded && resumed.Charge == 100 && resumed.Available == 4 && !resumed.CanActivate, "charge and uses saved independently");
        Check(EquipmentCraftingSystem.TryCraft(recipe.id, bag, worker, tracker, out _, out msg,
            new CraftOptions(true, 3), smith.Blessing), msg);
        Check(bag.GetQuantity(CraftRelic.Id(3)) == 0 && bag.GetQuantity("iron_ore_001") == 38 &&
            blessing.Available == 3 && msg.Contains(EquipmentCraftQualityRules.FormatScore(9.25f)), "upgraded direct craft");
        for (int i=2; i>=0; i--)
            Check(EquipmentCraftingSystem.TryCraft(recipe.id, bag, worker, tracker, out _, out msg,
                default, blessing) && blessing.Available == i, "blessing exhaustion");
        Check(blessing.CanActivate && !blessing.Active, "next charge ready, activation manual");
        Check(Preview().totalScore == 6.5f, "only permanent bonus");
        Check(tracker.Collection.Total(recipe.id) == 12 + bag.GetItems().FindAll(e =>
            e.equipment?.definitionId == recipe.id).Count, "test page counts all actual outputs");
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
            .Replace("\"blessing\":null", "\"holyTrials\":{\"attempts\":5,\"completed\":false}");
        Check(PlayerTeamSystem.Snapshot.Deserialize(old).blessing == null, "ignore old trials");
    }

    public static void Main()
    {
        EquipmentBlueprintItemRules.EnsureRegistered();
        Fight();
        DynamicAttackRange();
        Blessings();
        RecoveryEdges();
        ProgressEdges();
        Gems();
        Chests();
        ChestRewards();
        Locations();
        LocationTerrainChecks();
        SiteServices();
        Orders();
        Economy();
        CollectionChecks();
        CraftModifiers();
        Simulate();
        Console.WriteLine($"PASS {checks} checks");
    }
}
