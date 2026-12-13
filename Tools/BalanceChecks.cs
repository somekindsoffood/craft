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

    private static void Chests()
    {
        var random = new System.Random(84);
        for (int i=1;i<=7;i++)
        foreach (ChestType type in Enum.GetValues(typeof(ChestType)))
        foreach (ChestSize size in Enum.GetValues(typeof(ChestSize)))
        {
            var bag = new InventorySystem(1,false);
            var chest=TreasureChest.Create(type,size,i);
            Check(bag.AddItem(chest),"give");
            var stored=bag.GetItems()[0];
            Check(TreasureChest.Open(bag,stored,random,out var result),result);
            Check(result.Split('、').Length==TreasureChest.Draws(size) && bag.GetItems().Count>0,result);
            Check(!TreasureChest.Open(bag,stored,random,out _),"duplicate");
        }
        Console.WriteLine("105 chest variants");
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
        Chests();
        Orders();
        Economy();
        Simulate();
        Console.WriteLine($"PASS {checks} checks");
    }
}
