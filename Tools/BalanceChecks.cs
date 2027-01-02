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

    private static void DivineTechnology()
    {
        var party = new PlayerTeamSystem(Vector2Int.zero, Vector2.zero, new CharacterPartySystem(), new PartySystem(false));
        var tree = party.TechnologyTree;
        var b = new CraftBlessing();
        b.BindTechnology(tree);
        int money = 840_000;
        Check(GlobalTechnology.DivineCount == 12, "three technologies per deity");
        for (int level = 1; level <= 2; level++)
        {
            for (int i = 0; i < GlobalTechnology.DivineCount; i++)
            {
                var tech = Technology.ForgeQuality + i;
                Check(tree[tech] == level - 1 && tree.ResearchCost(tech) == (level == 1 ? 20_000 : 50_000)
                    && tree.Research(tech, ref money) && tree[tech] == level, "research " + tech);
            }
            foreach (BlessingKind kind in Enum.GetValues(typeof(BlessingKind)))
                Check(b.CapacityFor(kind) == CraftBlessing.Cost(kind) * (level + 1) &&
                    b.ChargeRate(kind) == 1 + level * .25, "divine storage and speed " + kind);
            if (level == 1)
            {
                b.RecordCraft(EquipmentQuality.Excellent, 3);
                var snapshot = party.Capture(1, money);
                snapshot.blessing = b;
                var loaded = PlayerTeamSystem.Snapshot.Deserialize(snapshot.Serialize());
                Check(party.Restore(loaded, _ => Vector2.zero), "restore partial charge");
                b = loaded.blessing;
                b.RecordCraft(EquipmentQuality.Holy, 1);
                Check(b.Charge == 5 && b.ForgeBonus == 1.5f && b.ForgeUses == 8 &&
                    b.AbundanceUses == 2 && b.LuckDuration == 2 && b.DoubleChestChance == 10 &&
                    b.AbundanceMultiplier == 2.5 && b.BattleUses == 2 && b.CritChance == 20 && b.CritDamage == 30,
                    "level one effects, fractional charge survives save");
            }
        }
        Check(money == 0 && b.ForgeBonus == 2f && b.ForgeUses == 11 && b.AbundanceUses == 3 &&
            b.LuckDuration == 3 && b.DoubleChestChance == 15 && b.AbundanceMultiplier == 3 && b.BattleUses == 3 &&
            b.CritChance == 25 && b.CritDamage == 40, "level two effects");
        b.AddCharge(1000);
        Check(b.TryActivate() && b.Charge == 200 && b.Remaining == 11, "one activation from three");
        for (int i=0; i<11; i++) Check(b.Reserve(), "reserve full batch");
        b.RecordCraft(EquipmentQuality.Holy, 2);
        var sale = EquipmentRegistry.Definitions[0].CreateInstance();
        sale.SetQuality(EquipmentQuality.Holy);
        b.CompleteVisitor(160);
        Check(b.Charge == 200 && b.ChargeFor(BlessingKind.Abundance) == 6, "reserved forge blocks only forge, four base points");
        sale.SetQuality(EquipmentQuality.Fine);
        b.CompleteVisitor(40);
        Check(b.ChargeFor(BlessingKind.Abundance) == 9, "abundance tech scales order value");
        for (int i=0; i<11; i++) b.Release(true);
        Check(b.TryActivate() && b.Charge == 100, "second forge activation");
        b.AddCharge(BlessingKind.Abundance, 10000);
        b.AddCharge(BlessingKind.Luck, 10000);
        var stock = new InventorySystem(1, false);
        stock.EnableBlacksmithCounter(tree);
        stock.Counter.Blessing = b;
        var listed = sale.ToInventoryItem();
        stock.AddItem(listed);
        for (int i=2; i>=0; i--)
        {
            Check(b.TryActivateAbundance() && b.TryActivateLuck() && !b.TryActivateLuck() &&
                !b.TryActivateAbundance() && b.OrdersLeft == 3 && b.LuckTurns == 3 &&
                b.ChargeFor(BlessingKind.Abundance) == i*100 && b.ChargeFor(BlessingKind.Luck) == i*100,
                "three consecutive timed blessings, no overlap");
            Check(b.VisitorMultiplier==3, "max abundance quote");
            for (int day=0; day<3; day++) { b.FinishDay(); b.CompleteVisitor(1000); }
        }
        stock.Dispose();
        Check(!b.TryActivateAbundance() && !b.TryActivateLuck(), "timed reserves depleted");
        var team = party.FirstTeam;
        b.AddCharge(BlessingKind.Battle, 100);
        Check(b.TryActivateBattle(), "multi battle activation");
        for (int i=0; i<5; i++)
        {
            using var allies = new GameWarband("player","A");
            using var enemies = new GameWarband("enemy","B");
            var strong = Militia(0);
            strong.speed = 5000;
            strong.attackRange = 5;
            strong.health = strong.maxHealth = strong.attackPower = 1000000;
            allies.AddUnit(strong);
            enemies.AddUnit(Militia(0), 5, 5);
            using var battle = new BattleSystem(allies, enemies, null, 441);
            battle.Start();
            b.ApplyToBattle(battle);
            Check(battle.Actors[0].criticalChance == (i < 3 ? 30 : 5) &&
                battle.Actors[0].criticalDamage == (i < 3 ? 190 : 150), "battle technology effects");
            battle.Actors[1].StartingPower = i == 4 ? 10000 : 2000;
            Check(battle.RunToCompletion() == BattleStatus.LeftVictory, "meter battle");
            b.SettleBattle(battle);
            Check(b.BattlesLeft == Math.Max(0,2-i) && b.ChargeFor(BlessingKind.Battle) == (i < 3 ? 50 : i == 3 ? 95 : 170),
                "pause three matches, then 45 points and a capped 75 points");
            if (i == 0)
            {
                var snapshot = party.Capture(1, 0);
                snapshot.blessing = b;
                var loaded = PlayerTeamSystem.Snapshot.Deserialize(snapshot.Serialize());
                Check(party.Restore(loaded, _ => Vector2.zero) && loaded.blessing.BattlesLeft == 2 &&
                    loaded.blessing.InEffect(BlessingKind.Battle), "pending battles survive save");
                team = party.FirstTeam;
                b = loaded.blessing;
            }
        }
        team.Bag.Dispose();
    }

    private static void Blessings()
    {
        var b = new CraftBlessing();
        var teams = PlayerTeamSystem.CreateTeamTest(Vector2Int.zero, Vector2.zero);
        var team = teams.FirstTeam;
        Check(!b.TryActivateBattle() && !b.TryActivateLuck() && !b.TryActivateAbundance(), "empty meters");
        b.AddCharge(BlessingKind.Battle, 100);
        Check(!b.TryActivate() && !b.TryActivateLuck() && !b.TryActivateAbundance(), "battle only");
        b.AddCharge(BlessingKind.Forge, 100);
        b.AddCharge(BlessingKind.Luck, 100);
        b.AddCharge(BlessingKind.Abundance, 99);
        Check(!b.TryActivateAbundance(), "abundance costs 100");
        b.AddCharge(BlessingKind.Abundance, 1);
        Check(b.TryActivateBattle()
            && b.ChargeFor(BlessingKind.Battle) == 0 && b.CanActivate, "only battle meter spent");
        b.AddCharge(BlessingKind.Battle, 100);
        Check(!b.TryActivateBattle() && b.TryActivateLuck() && b.LuckTurns == 1
            && b.ChargeFor(BlessingKind.Luck) == 0, "single pending battle");
        b.AddCharge(BlessingKind.Luck, 100);
        Check(!b.TryActivateLuck() && b.TryActivateAbundance() && b.ChargeFor(BlessingKind.Abundance) == 0
            && b.TryActivate() && b.Charge == 0 && b.Available == 5, "four concurrent blessings");
        b.AddCharge(BlessingKind.Abundance, 23);
        b.AddCharge(BlessingKind.Forge, 57);
        var snapshot = new PlayerTeamSystem.Snapshot { blessing = b };
        b = PlayerTeamSystem.Snapshot.Deserialize(snapshot.Serialize()).blessing;
        Check(b.LuckTurns == 1 && b.OrdersLeft == 1 && b.InEffect(BlessingKind.Battle)
            && b.Available == 5 && b.Charge == 0 && b.ChargeFor(BlessingKind.Abundance) == 0
            && b.ChargeFor(BlessingKind.Luck) == 0 && b.ChargeFor(BlessingKind.Battle) == 0, "active meters paused across save");
        using var a = new GameWarband("left", "A");
        using var enemy = new GameWarband("right", "B");
        var hero = new GameCharacter {id="test", displayName="英雄", criticalChance=96, criticalDamage=160};
        var unit = Militia(50);
        Check(a.AddCharacter(hero) && a.AddUnit(unit) && enemy.AddUnit(Militia(50)), "blessed team");
        using var battle = new BattleSystem(a,enemy,null,758);
        battle.Start();
        b.ApplyToBattle(battle);
        b.ApplyToBattle(battle);
        Check(b.BattlesLeft == 1 && battle.Actors[0].criticalChance == 100 &&
            battle.Actors[0].criticalDamage == 180 && battle.Actors[1].criticalChance == 20 &&
            battle.Actors[1].criticalDamage == 170 && battle.Actors[2].criticalChance == 5 &&
            battle.Actors[2].criticalDamage == 150 && unit.criticalChance == 5 && hero.criticalDamage == 160,
            "one battle, heroes and stacks, no permanent changes");
        using var second = new GameWarband("second", "C");
        using var rival = new GameWarband("rival", "D");
        second.AddUnit(Militia(50));
        rival.AddUnit(Militia(50));
        using var concurrent = new BattleSystem(second,rival,null,759);
        concurrent.Start();
        b.ApplyToBattle(concurrent);
        Check(concurrent.Actors[0].criticalChance == 5, "last shared battle already reserved");

        var bag = new InventorySystem(1,false);
        var marketTech = new GlobalTechnology();
        marketTech.Maximize(Technology.Counter);
        bag.EnableBlacksmithCounter(marketTech);
        var counter = bag.Counter;
        counter.Blessing = b;
        for (int i = 0; i < BlacksmithCounter.Capacity; i++)
            bag.AddItem(EquipmentRegistry.Definitions[i].CreateInstance().ToInventoryItem());
        Check(counter.OpenSlots==6, "counter technology");
        battle.RunToCompletion();
        b.SettleBattle(battle);
        Check(b.BattlesLeft == 0 && b.ChargeFor(BlessingKind.Battle) == 0, "last fight cannot charge");
        Check(b.VisitorMultiplier==2 && b.ChargeFor(BlessingKind.Abundance)==0,"boosted order");
        b.FinishDay();
        Check(b.LuckTurns==0 && b.OrdersLeft==1,"only luck expires with time");
        b.CompleteVisitor(1000);
        Check(b.OrdersLeft==0 && b.ChargeFor(BlessingKind.Abundance)==0,"boost consumed");
        b.CompleteVisitor(1000);
        Check(b.ChargeFor(BlessingKind.Abundance)==10,"visitor charge");
        bag.Dispose();

        var meter = new CraftBlessing();
        var goods = new InventorySystem(1, false);
        int cash = 0;
        for (int i = 0; i < 9; i++)
        {
            var gear = EquipmentRegistry.Definitions[i].CreateInstance();
            gear.quality = (EquipmentQuality)i;
            Check(EquipmentCraftingSystem.StoreOutput(goods, gear, i == 4, meter), "store gear " + i);
            var item = goods.GetItems()[0];
            var vendor = new AdventureSite(SiteKind.Caravan, 0, 42);
            vendor.wanted.Add(gear.category);
            Check(vendor.Sell(item, 0, goods, ref cash, out _, meter) &&
                !vendor.Sell(item, 0, goods, ref cash, out _, meter) &&
                meter.ChargeFor(BlessingKind.Abundance) == 0, "non-visitor sale excluded " + i);
            foreach (var extra in goods.GetItems()) goods.RemoveItem(extra);
        }
        Check(meter.Charge == 6 && meter.ChargeFor(BlessingKind.Abundance) == 0 &&
            meter.ChargeFor(BlessingKind.Battle) == 0, "excellent threshold, double output and independent meters");
        goods.Dispose();

        var rolls = new CyclePercentiles();
        var random = new System.Random(108);
        InventoryItem Chest() => TreasureChest.Create(2, ChestSize.Huge, 7, random);
        var field = InventorySystem.FieldBag();
        var warehouse = new InventorySystem(1, false);
        warehouse.SetWarehouse();
        TreasureChest.Award(field, Chest(), b, rolls);
        Check(field.Used == 1, "expired luck cannot double or consume a roll");
        while (field.Used < field.Capacity - 1) field.Receive(Chest());
        Check(b.ChargeFor(BlessingKind.Luck) == 25, "first chest recharges after luck ends");
        b.AddCharge(BlessingKind.Luck, 75);
        Check(b.TryActivateLuck(), "new luck window");
        int doubled = 0;
        for (int i = 0; i < 100; i++)
        {
            var chest = Chest();
            int before = field.Used + field.Pending.Count;
            var label = TreasureChest.Award(field, chest, b, rolls);
            int count = field.Used + field.Pending.Count - before;
            Check(count == (i < 5 ? 2 : 1) && label.Contains("×2") == (count == 2),
                "double chest percentile " + i);
            Check(b.ChargeFor(BlessingKind.Luck) == 0, "no charge during luck, including extra chest");
            if (count != 2) continue;
            doubled++;
            var extra = field.Pending[field.Pending.Count - 1];
            Check(chest.item.definitionId == extra.item.definitionId &&
                chest.item.instanceId != extra.item.instanceId && extra.key == null && chest.key == null,
                "same chest type, independent keyless instances");
        }
        Check(doubled == 5 && field.Used == 20 && field.Pending.Count == 104, "five extra chests, no recursion");
        Check(!field.DepositAll(warehouse) && warehouse.Used == 100 &&
            field.Used + field.Pending.Count == 24, "overflow stays with party");
        warehouse.StorageLevel = t => t == Technology.WarehouseSlots ? 1 : 0;
        warehouse.UpgradeStorage();
        field.DepositAll(warehouse);
        Check(warehouse.Used == 124 && field.Pending.Count == 0, "deposit never rolls again");
        b.FinishDay();
        TreasureChest.Award(field, Chest(), b, rolls);
        Check(field.Used == 1, "luck expires at day close");
        TreasureChest.Award(field, Chest(), meter);
        field.DepositAll(warehouse);
        Check(meter.ChargeFor(BlessingKind.Luck) == 25, "one chest, no deposit charge");
        var scaled = new CraftBlessing();
        var tree = new GlobalTechnology();
        tree.Maximize(Technology.LuckCharge);
        scaled.BindTechnology(tree);
        int total=0;
        foreach (var size in new[] {ChestSize.Small, ChestSize.Medium, ChestSize.Large, ChestSize.Huge})
        {
            total+=new[] {10,15,20,25}[(int)size];
            var chest=TreasureChest.Create(0,size,1,random);
            TreasureChest.Award(field,chest,scaled);
            Check(scaled.ChargeFor(BlessingKind.Luck)==total*3/2,"size and technology "+size);
        }
        TreasureChest.Award(field,Chest(),scaled);
        Check(scaled.ChargeFor(BlessingKind.Luck)==142,"fractional luck charge carries over");
        field.Dispose();
        warehouse.Dispose();
    }

    private static void CounterTargets()
    {
        foreach (var method in new[] { AttackMethod.Melee, AttackMethod.Ranged })
        {
            using var left = new GameWarband("left", "A");
            using var right = new GameWarband("right", "B");
            left.AddUnit(Militia(50), 1, 1);
            left.AddUnit(Militia(50), 1, 1);
            right.AddUnit(Militia(50), 1, 1);
            using var battle = new BattleSystem(left, right, new BattleRules { roundEndMoraleLoss = 0 }, 42);
            Check(battle.Start() && battle.Actors.Count == 3, "counter setup");
            var bystander = battle.Actors[0];
            var attacker = battle.Actors[1];
            var defender = battle.Actors[2];
            foreach (var actor in battle.Actors)
            {
                actor.health = actor.maxHealth = 1000;
                actor.attackCount = 0;
                actor.attackPower = 50;
                actor.attackEfficiency = 100;
            }
            attacker.attackCount = attacker.attackTargetCount = 1;
            attacker.attackMethod = method;
            defender.attackTargetCount = 3;
            defender.meleeCounterCount = defender.rangedCounterCount = 1;
            defender.meleeCounterEfficiency = defender.rangedCounterEfficiency = 100;
            int hits = 0;
            battle.EventRaised += e =>
            {
                if (e.type != BattleEventType.CounterAttack || e.value <= 0) return;
                Check(e.sourceId == defender.runtimeId && e.targetId == attacker.runtimeId, "counter targets attacker");
                hits++;
            };
            battle.ExecuteRound();
            Check(hits == 1 && bystander.health == bystander.maxHealth, "single counter " + method);
        }
    }

    // 预置已有基础技能，便于单独验证非学习流程的工坊与战斗逻辑。
    public static void GrantBases(GameCharacter worker)
    {
        foreach (var page in ProductionSkillTreeRegistry.Pages)
        foreach (var branch in page.branches)
        foreach (var node in branch.nodes)
            if (node.IsBase && node.tier <= ArtisanGrowth.RecipeRank(worker.level) &&
                worker.GetSkillLevel(node.id, SkillType.Production) == 0)
                Check(worker.AddSkill(SkillRegistry.CreateInstance(node.id,
                    node.tree == ProductionSkillTreeType.Processing ? node.tier : 1)), "fixture " + node.id);
    }

    private static void ProductionSummary()
    {
        var worker = CharacterRegistry.CreateCraftsman("summary", UnitRace.Human);
        worker.level = ArtisanGrowth.MaxLevel;
        GrantBases(worker);
        var nodes = ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Forging).branches[0].nodes;
        worker.AddSkill(SkillRegistry.CreateInstance(ArtisanGrowth.OreWood));
        worker.AddSkill(SkillRegistry.CreateInstance(ArtisanGrowth.Hides));
        worker.skills.Reverse();
        var hidden = new HashSet<string>();
        ProductionSkillTreeRegistry.CollectLowerTiers(worker.skills, hidden);
        foreach (var node in nodes)
            Check(worker.GetSkillLevel(node.id, SkillType.Production) > 0 &&
                hidden.Contains(node.id) == (node.tier < 7), "summary tier " + node.tier);
        foreach (string id in new[] { ArtisanGrowth.OreWood, ArtisanGrowth.Hides })
            Check(!hidden.Contains(id) && worker.GetSkillLevel(id, SkillType.Production) > 0, "independent " + id);
        ProductionSkillTreeRegistry.CollectLowerTiers(new List<GameSkill>(), hidden);
        Check(hidden.Count == 0, "switch worker");
    }

    private static void DynamicAttackRange()
    {
        const UnitPosition front = UnitPosition.Front, middle = UnitPosition.Middle, back = UnitPosition.Back;
        foreach (var method in new[] { AttackMethod.Melee, AttackMethod.Ranged })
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
        using var fight = new BattleSystem(a, b, new BattleRules { moraleDamageRatio = 0, roundEndMoraleLoss = 0 }, 123);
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
        Check(BattleSystem.BreakthroughChance(0, 0) == 0 &&
            BattleSystem.BreakthroughChance(100, 100) == 0.4f &&
            BattleSystem.BreakthroughChance(10, 0) == 1, "breakthrough odds");
        Check(BattleSystem.BreakthroughChance(100, 200) == .125f &&
            BattleSystem.BreakthroughChance(100, 299) < .00002f, "smooth falloff to full interception");
        for (int g = 1; g <= 300; g++)
            Check(BattleSystem.BreakthroughChance(100,g) < BattleSystem.BreakthroughChance(100,g-1),
                "more guard reduces breakthrough at " + g);
        Check(BattleSystem.BreakthroughChance(100, 299) > 0 &&
            BattleSystem.BreakthroughChance(100, 300) == 0 &&
            BattleSystem.BreakthroughChance(100, 301) == 0, "triple guard threshold inclusive");
        Check(fight.Actors[1].ActiveGuard == fight.Actors[1].guardEfficiency / 2, "personal initial guard");
        attacker.speed = 300;
        attacker.breakthroughEfficiency = 4;
        CheckRange(1, front, middle);
        attacker.breakthroughEfficiency = 0;
        CheckRange(3, front);
        // 守方先行动，保证本轮的守护已计入。连击会逐步耗尽最前排守护。
        attacker.speed = 0;
        attacker.breakthroughEfficiency = 4;
        CheckRange(1, front, middle);
        CheckRange(2, front, middle);
        fight.Actors[1].guardEfficiency = 0;
        CheckRange(1, middle);
        CheckRange(3, middle, back);
        fight.Actors[1].guardEfficiency = 13;
        fight.Actors[2].isRouted = true;
        CheckRange(1, front, back);
        CheckRange(2, front, back);
        fight.Actors[1].isRouted = true;
        CheckRange(1, back);
        fight.Actors[2].isRouted = false;
        CheckRange(1, middle, back);
        CheckRange(2, middle, back);
        fight.Actors[1].isRouted = false;
        CheckRange(3, front, middle, back);
    }

    private static void PersonalGuard()
    {
        using var left = new GameWarband("left", "A");
        using var right = new GameWarband("right", "B");
        left.AddUnit(Militia(50), 1, 1);
        // 后排先入场。前排三支编队人数不同，各自独立累计守护。
        for (int i = 0; i < 4; i++)
        {
            var unit = Militia(50);
            unit.position = i == 0 ? UnitPosition.Back : UnitPosition.Front;
            unit.guardEfficiency = i == 0 ? 1000 : 198 + i;
            unit.maxHealth = unit.health = 500000;
            right.AddUnit(unit, i + 1, i + 1);
        }
        using var battle = new BattleSystem(left, right,
            new BattleRules { moraleDamageRatio = 0, roundEndMoraleLoss = 0 }, 735);
        battle.Start();
        foreach (var actor in battle.Actors)
            actor.attackCount = actor.meleeCounterCount = actor.rangedCounterCount = 0;
        var attacker = battle.Actors[0];
        var rear = battle.Actors[1];
        var tank = battle.Actors[2];
        var other = battle.Actors[3];
        Check(tank.ActiveGuard==99 && rear.ActiveGuard==500, "50% starting guard");
        battle.ExecuteRound();
        Check(tank.ActiveGuard==298 && rear.ActiveGuard==1500, "add own guard on action");
        battle.ExecuteRound();
        Check(tank.ActiveGuard==348 && rear.ActiveGuard==1750, "carry half independently");
        attacker.breakthroughEfficiency=0;
        attacker.attackRange=3;
        var pool=new List<BattleActor>();
        other.ActiveGuard=battle.Actors[4].ActiveGuard=0;
        int focused=0;
        for(int i=0;i<10000;i++)
        {
            var chosen=battle.SelectGuardedTarget(attacker,pool,out bool passed);
            Check(!passed && chosen.position==UnitPosition.Front,"no cross-row taunt");
            if (chosen==tank) focused++;
        }
        Check(focused>6600 && focused<7400, "personal weighted taunt "+focused);
        other.isRouted=battle.Actors[4].isRouted=true;
        attacker.breakthroughEfficiency=10;
        Check(battle.SelectGuardedTarget(attacker,pool,out bool blocked)==tank && !blocked, "personal block");
        tank.ActiveGuard=0;
        Check(battle.SelectGuardedTarget(attacker,pool,out bool passedBack)==rear && passedBack, "exposed rear");
        Check(BattleSystem.GuardDefenseBonus(0,0)==0 && BattleSystem.GuardDefenseBonus(0,500)==0 &&
            BattleSystem.GuardDefenseBonus(60,0)>BattleSystem.GuardDefenseBonus(60,60),"guard mitigation");
        int guardedDefense = Mathf.RoundToInt(100 * (1 + BattleSystem.GuardDefenseBonus(100,100)));
        Check(guardedDefense==123 && BattleSystem.GuardDefenseBonus(10000,0)<.5f &&
            BattleSystem.ComputeBaseDamage(100,guardedDefense,1) < 90, "guarded defense and damage");
        attacker.breakthroughEfficiency=0;
        attacker.attackCount=1;
        attacker.speed=0;
        other.isRouted=false;
        other.ActiveGuard=500;
        tank.ActiveGuard=500;
        battle.ExecuteRound();
        Check((tank.ActiveGuard==449) != (other.ActiveGuard==450), "only struck target spends guard");
        foreach (var u in UnitRegistry.Units)
            Check(TroopTactics.Role(u.id)!=TroopRole.None,"troop role "+u.id);
        BattleActor Build(string id) => new BattleActor {
            SourceFormation=WarbandEntry.ForUnit(UnitRegistry.CreateInstance(id)), health=100, maxHealth=100,
            position=UnitPosition.Front, attackMethod=AttackMethod.Melee
        };
        var pike=Build("human_pikeman");
        var charger=Build("human_ranger");
        var guard=Build("guard_001");
        var siege=Build("human_catapult");
        siege.attackMethod=AttackMethod.Ranged;
        Check(TroopTactics.DamageFactor(pike,charger,1)==1.20f &&
              TroopTactics.DamageFactor(charger,pike,1)==1f &&
              TroopTactics.DamageFactor(charger,guard,1)==1.12f &&
              TroopTactics.DamageFactor(charger,guard,3)==1f,"charge and pike");
        Check(Mathf.Approximately(TroopTactics.DamageFactor(siege,guard,1),1.02f),"siege vs shield");
        var support=Build("human_priest");
        var marksman=Build("archer_001");
        support.health=49;
        Check(Mathf.Approximately(TroopTactics.DamageFactor(marksman,support,2),1.15f*.88f),"low health roles");
        support.health=50;
        support.position=UnitPosition.Back;
        support.attackType=AttackType.Magic;
        Check(TroopTactics.DamageFactor(marksman,support,2)==1f &&
              TroopTactics.DamageFactor(Build("elf_scout"),support,2)==1.15f &&
              TroopTactics.DamageFactor(Build("human_thug"),support,3)==1.12f &&
              TroopTactics.DamageFactor(Build("elf_sprite"),support,2)==1.15f,"role thresholds");
    }

    private static void EquipmentWear()
    {
        int percentItems = 0;
        foreach (var def in EquipmentRegistry.Definitions)
        {
            var sample = def.CreateInstance();
            Check(sample.baseCombatStats.health == 0, "flat gear HP " + def.id);
            if (sample.baseCombatStats.healthPercent > 0) percentItems++;
            for (var q = EquipmentQuality.Legendary; q <= EquipmentQuality.Holy; q++)
            {
                sample.SetQuality(q);
                Check(sample.CombatStats.Format() == def.baseCombatStats.Scaled(sample.AttributeMultiplier).Format(),
                    "fixed attributes " + def.id);
            }
        }
        Check(percentItems == 154, "percentage items");

        var unit = Militia(50);
        unit.formationCount = 30;
        unit.maxHealth = unit.health = 100000;
        var sword = EquipmentRegistry.Find("iron_sword_001").CreateInstance();
        sword.SetQuality(EquipmentQuality.Damaged);
        var slot = unit.equipmentSlots[0];
        Check(slot.AddEquipmentStack(sword,30,30) == 30, "wear issue");
        var enemy = Militia(50);
        enemy.maxHealth = enemy.health = 100000;
        using (var left = new GameWarband("l","left"))
        using (var right = new GameWarband("r","right"))
        {
            left.AddUnit(unit,30,30);
            right.AddUnit(enemy,30,30);
            using var encounter = new BattleEncounter(left,right,new BattleRules { maxRounds = 10 },123,default);
            for (int step=0;step<1000 && !encounter.finished;step++) encounter.StepOnce();
            Check(encounter.finished && encounter.Round == 10 && slot.equippedQuantity == 24 &&
                slot.armamentPercent == 32 && slot.equippedCombatStatTotal.attackPower == 24 * sword.CombatStats.attackPower,
                "10 rounds cost 6 items " + encounter.Round + "/" + slot.equippedQuantity);
            encounter.StepOnce();
            Check(slot.equippedQuantity == 24 && slot.Remaining(30) == 6, "only settle once");
        }

        var mixed = Militia(50);
        mixed.formationCount = 30;
        var fine = sword.Copy();
        fine.SetQuality(EquipmentQuality.Fine);
        var m = mixed.equipmentSlots[0];
        m.AddEquipmentStack(sword,10,30);
        m.AddEquipmentStack(fine,20,30);
        m.RefinementGain(30,true);
        Check(m.ApplyWear(1,30)==0 && m.ApplyWear(1,30)==0, "fractional wear");
        var snapshot = new PlayerTeamSystem.Snapshot();
        snapshot.rosters.Add(new PlayerTeamSystem.Roster { units = new List<GameUnit>{mixed} });
        var restored = PlayerTeamSystem.Snapshot.Deserialize(snapshot.Serialize()).rosters[0].units[0];
        UnitRegistry.RestoreEquipmentRules(restored);
        m = restored.equipmentSlots[0];
        Check(m.ApplyWear(3,30)==2 && m.equippedQuantity==28 &&
            m.equippedArmamentTotal==9*70+19*130 &&
            m.equippedCombatStatTotal.attackPower == 9*sword.CombatStats.attackPower+19*fine.CombatStats.attackPower,
            "mixed quality and refinement across save");
        m.NormalizeFormation(12);
        Check(m.equippedQuantity == 12 && m.ApplyWear(1000,12)==12 && m.GetCombatStatTotal().IsEmpty &&
            m.equippedQuantity==0 && m.armamentPercent==0, "loss cap");
        fine.reducedBreakage = true;
        m.AddEquipmentStack(fine,20,20);
        Check(m.ApplyWear(5,20)==0 && m.ApplyWear(2,20)==1, "reduced breakage");

        var chest = new EquipmentItem(EquipmentRegistry.Find("iron_sword_001"));
        chest.baseCombatStats = new EquipmentCombatStats {healthPercent=12};
        var hero = new GameCharacter { id="repair",displayName="修复",maxHealth=500,health=450,rank=1 };
        hero.equipmentSlots.Add(new UnitEquipmentSlot(EquipmentType.Weapon,1));
        while (hero.equipmentSlots.Count < 6) hero.equipmentSlots.Add(new UnitEquipmentSlot());
        var h = hero.equipmentSlots[0];
        Check(hero.EquipEquipment(0,chest) && hero.GetEquipmentCombatStats().health==60 &&
            BattleActor.FromCharacter(hero,BattleTeam.Left,0).health==510, "hero percentage HP");
        unit.maxHealth = unit.health = 200;
        unit.equipmentSlots[0] = new UnitEquipmentSlot(EquipmentType.Weapon,1);
        Check(unit.EquipEquipment(0,chest,15) && unit.GetEquipmentCombatStats().health==12, "partial percentage HP");
        chest.SetQuality(EquipmentQuality.Epic);
        chest.saleBonus = .15f;
        chest.socketedRunes.Add(RuneRegistry.Find("rune_battle_attack").CreateInstance());
        chest.socketCount = 1;
        chest.socketedGems.Add(GemRegistry.CreateInstance("gem_1",new GemAttributes { quality=100,luster=100,pattern=100 }));
        h.SetHeroItem(chest);
        Check(!h.RollHeroBreakage(1,.007) && h.RollHeroBreakage(1,.005) && h.equippedItem==chest &&
            h.armamentPercent==0 && hero.GetEquipmentCombatStats().IsEmpty && hero.GemSkills.Count==0,
            "broken hero gear and sockets");
        snapshot.rosters[0].people = new List<GameCharacter> {hero};
        var savedHero = PlayerTeamSystem.Snapshot.Deserialize(snapshot.Serialize()).rosters[0].people[0];
        var savedSlot = savedHero.equipmentSlots[0];
        Check(savedSlot.equippedItem.isBroken && savedSlot.armamentPercent==0 &&
            savedHero.GetEquipmentCombatStats().IsEmpty && savedHero.GemSkills.Count==0, "broken state survives save");
        var party = new PlayerTeamSystem(default,default,new CharacterPartySystem(null),new PartySystem(false));
        var team = party.FirstTeam;
        team.Characters.Add(hero);
        int gold = chest.SalePrice;
        Check(!party.TryRepairEquipment(team,hero,0,ref gold) && gold==chest.SalePrice, "away from base");
        party.SetBaseCity(new WorldLocation {type=WorldLocationType.City,name="home"},default);
        gold--;
        Check(!party.TryRepairEquipment(team,hero,0,ref gold) && chest.isBroken, "insufficient gold");
        gold++;
        Check(party.TryRepairEquipment(team,hero,0,ref gold) && gold==0 && !chest.isBroken,"instant repair");
        Check(hero.GemSkills.Count==1 && h.armamentPercent>0 && hero.GetEquipmentCombatStats().health>0, "restore bonuses");
        Check(h.RollHeroBreakage(5,0) && !team.Bag.TryChangeHeroEquipment(hero,0,null), "no broken returns");
        var replacement = fine.ToInventoryItem();
        Check(team.Bag.AddItem(replacement) && team.Bag.TryChangeHeroEquipment(hero,0,replacement) &&
            team.Bag.Used==0 && h.equippedItem==fine, "destroy replaced gear");
    }

    private static void FormationEquipment()
    {
        int[] expected = { 0, 2, 3, 4, 4, 5, 5, 6 };
        var items = new List<EquipmentItem>();
        var usable = new HashSet<string>();
        foreach (var definition in EquipmentRegistry.Definitions)
            items.Add(definition.CreateInstance());

        foreach (var template in UnitRegistry.Units)
        {
            var unit = template.Copy();
            Check(unit.EquipmentSlotCount == expected[unit.rank], "slot count " + unit.id);
            var categories = new HashSet<string>();
            foreach (var slot in unit.equipmentSlots)
            {
                Check(slot.allowedNames.Count == 1 && categories.Add(slot.CategoryLabel), "category " + unit.id);
                Check(slot.rank == unit.rank && slot.fullArmamentQuality == EquipmentQuality.Fine &&
                    slot.minimumQuality == EquipmentQuality.Damaged, "baseline " + unit.id);
                var ranks = new HashSet<int>();
                EquipmentItem standard = null;
                foreach (var item in items)
                {
                    int delta = item.rank - unit.rank;
                    bool allowed = item.category == slot.CategoryLabel && Math.Abs(delta) <= 2;
                    Check(slot.Accepts(item) == allowed, "equip range " + unit.id + " " + item.definitionId);
                    if (!allowed) continue;
                    usable.Add(item.definitionId);
                    if (!ranks.Add(item.rank)) continue;
                    for (int q = 0; q <= (int)EquipmentQuality.Holy; q++)
                    {
                        item.SetQuality((EquipmentQuality)q);
                        Check(slot.Accepts(item) && slot.Contribution(item) ==
                            Mathf.Clamp(100 + 20 * (delta + q - (int)EquipmentQuality.Fine), 0, 200),
                            "quality " + unit.id + " " + item.category);
                    }
                    item.SetQuality(EquipmentQuality.Fine);
                    if (delta == 0) standard = item;
                }
                Check(ranks.Count == slot.maxRank - slot.minRank + 1 && standard != null,
                    "missing equipment " + unit.id + " " + slot.CategoryLabel);
                int n = unit.formationCount;
                Check(slot.AddEquipmentStack(standard, n, n) == n && slot.Remaining(n) == 0,
                    "full issue " + unit.id);
            }
            Check(unit.TotalArmamentPercent == 100, "full formation " + unit.id);
        }
        Check(usable.Count == items.Count, "every registered item fits a formation");

        // 旧档武器栏换序后应保留同类装备，并且只换算一次基准。
        var militia = UnitRegistry.CreateInstance("human_militia");
        var legacy = new UnitEquipmentSlot(EquipmentType.Weapon, 1, 1, 1,
            EquipmentQuality.Damaged, EquipmentQuality.Poor, "剑", "长矛");
        var sword = EquipmentRegistry.Find("iron_sword_001").CreateInstance();
        sword.SetQuality(EquipmentQuality.Poor);
        int count = militia.formationCount;
        Check(legacy.AddEquipmentStack(sword, count, count) == count, "legacy issue");
        legacy.RefinementGain(count, true);
        militia.equipmentSlots = new List<UnitEquipmentSlot> { new UnitEquipmentSlot(), legacy };
        UnitRegistry.RestoreEquipmentRules(militia);
        UnitRegistry.RestoreEquipmentRules(militia);
        Check(militia.equipmentSlots[0].armamentPercent == 90 && militia.TotalArmamentPercent == 45,
            "old baseline 100 + 30 becomes 60 + 30");
    }

    private static void Fight()
    {
        int doubles = 0, actives = 0, skills = 0;
        foreach (var unit in UnitRegistry.Units)
        {
            Check(unit.skills.Count >= 1 && unit.skills.Count <= 2, unit.id);
            if (unit.skills.Count == 2) doubles++;
            Check(unit.maxMorale == 100 && unit.maxRecoveryRate == 50, unit.id);
            foreach (var skill in unit.skills)
            {
                Check(!unit.IsSkillUnlocked(skill), "naked " + unit.id);
                var formation = unit.Copy();
                var copy = formation.skills.Find(s => s.id == skill.id);
                void SetArmament(int percent)
                {
                    foreach (var slot in formation.equipmentSlots) slot.armamentPercent = percent;
                }
                SetArmament(skill.armamentThreshold - 1);
                Check(!formation.IsSkillUnlocked(copy), "below gate " + unit.id);
                SetArmament(skill.armamentThreshold);
                Check(formation.IsSkillUnlocked(copy) && formation.SkillValue(copy) == skill.effectValue,
                    "unlock " + unit.id);
                SetArmament(100);
                int full = formation.SkillValue(copy);
                Check(full == skill.armamentFullValue && full > skill.effectValue, "full " + unit.id);
                skills++;
                if (skill.FormationActive) actives++;
                int maximum = full + skill.armamentExtraValue;
                SetArmament(120);
                Check(formation.SkillValue(copy) > full && formation.SkillValue(copy) < maximum, "120% " + unit.id);
                SetArmament(140);
                Check(formation.SkillValue(copy) == maximum, "140% " + unit.id);
                SetArmament(200);
                var actor = BattleActor.FromUnitStack(formation, BattleTeam.Left, 0, formation.formationCount);
                Check(formation.SkillValue(copy) == maximum &&
                    actor.skills.Exists(s => s.id == skill.id && s.effectValue == maximum),
                    "200% in battle " + unit.id);
            }
        }
        Check(skills == 72 && actives == 26 && doubles == 9, "formation skill counts");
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
        int recovered = Math.Min(6000, 10 * (1000 - dead));
        Check(fight.Heal(fight.Actors[3],u,99999) == recovered && u.DeadCount == dead &&
            u.WoundedCount == 1000 - dead - recovered / 10, "dead not revived, capped at 60%");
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
            worker.trait = new CharacterTrait(TraitId.建筑师);
            GrantBases(worker);
            Check(worker.GetSkillLevel("production_forging_forging_7", SkillType.Production) == 0,
                "development taught a skill");
            Check(smith.AssignWorker(station, worker, out var msg), msg);
            var recipe = EconomyRules.OrderRecipe(7);
            Check(recipe != null && !smith.BlueprintProficiency.IsUnlocked(recipe.id), "free recipe");
            smith.BlueprintProficiency.Unlock(recipe.id);
            foreach (var req in recipe.materialRequirements)
            {
                var material = ItemRegistry.CreateInstance(req.id);
                material.SetQuality(ItemQuality.Perfect);
                EconomyRules.Give(bag, material.ToInventoryItem(7 * req.amount));
            }
            Check(!smith.TryEnqueueBlueprint(station, recipe, bag, ItemQualityRules.AllMask, false, out msg), "missing skills");
            worker.AddProductionExperience(ArtisanGrowth.ExperienceForLevel(40));
            GrantBases(worker);
            Check(worker.GetSkillLevel("production_forging_forging_7", SkillType.Production) > 0,
                "personal promotion");
            Check(smith.TryGetBlueprintQualityPreview(station, recipe, bag, ItemQualityRules.AllMask, true,
                out var novice, out msg) && novice.proficiencyScore == 0, "before mastery " + msg);
            for (int i = 0; i < 100; i++)
                smith.BlueprintProficiency.RegisterCraft(recipe.id, EquipmentQuality.Fine);
            Check(smith.TryGetBlueprintQualityPreview(station, recipe, bag, ItemQualityRules.AllMask, true,
                out var preview, out msg), msg);
            Check(Mathf.Approximately(preview.totalScore, 3f + preview.specializationScore + preview.collectionBonus) &&
                preview.probabilities[8] == 0, "no trial bonus");
            initial ??= preview;
            Check(initial.totalScore == preview.totalScore, "development changed quality");
            Check(preview.collectionBonus > 0 && preview.collectionBonus < 0.01f, "single quality progress");
            for (int i = 0; i < 9; i++)
                Check(initial.probabilities[i] == preview.probabilities[i], "development changed probability");
            for (int i = 0; i < 7; i++)
            {
                Check(smith.TryEnqueueBlueprint(station, recipe, bag, ItemQualityRules.AllMask, false, out msg), msg);
                var job = smith.GetQueue(station)[0];
                Check(Mathf.Approximately(job.qualityScore, 3f + preview.specializationScore +
                    smith.BlueprintProficiency.Collection.ForRank(7).ScoreBonus) && job.durationSeconds == 192, "queue");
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

    private static void Gems()
    {
        const BlacksmithFunction station = BlacksmithFunction.Processing;
        var shop = new BlacksmithWorkshopSystem(false);
        var bag = new InventorySystem(1, false);
        bag.SetWarehouse();
        var worker = CharacterRegistry.CreateInstance("character_004");
        worker.trait = new CharacterTrait(TraitId.建筑师); // 此处验证无宝石工时加成的基础配方
        worker.AddProductionExperience(ArtisanGrowth.ExperienceForLevel(17));
        GrantBases(worker);
        int firstSlot = 1_000;
        Check(shop.TechnologyTree.Research(Technology.Processing, ref firstSlot), "unlock gem workshop");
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
            Check(shop.TryEnqueueGemBlueprint(d,bag,out var reason), d.displayName + reason);
            var job = shop.GetQueue(station)[0];
            Check(job.durationSeconds == d.craftTimeSeconds, "base gem duration without tools");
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
            // 每一步都可能损耗。任一原石到成品的路径长度不会超过成品阶位。
            int bound = d.rank * new GemCutRisk(worker).MaxLoss;
            Check(attrs.quality <= 221 && attrs.quality >= 221 - bound &&
                attrs.luster <= 122 && attrs.luster >= 122 - bound &&
                attrs.pattern <= 100 && attrs.pattern >= 100 - bound &&
                attrs.sourceStoneCount == d.rank, "inheritance or sockets " + d.id);
            Check(steps == d.totalOperations && steps <= 7 && count <= 6 &&
                cost == costs[d.rank-1,series] && cost == d.totalMaterialValue &&
                elapsed == seconds[d.rank-1,series] && elapsed == d.totalSeconds, "budget " + d.id);
            Check(bag.RemoveItem(result) && bag.Used == 0, "ingredients left over");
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
            new[] { rawInput.ToInventoryItem(), cut.ToInventoryItem() }, null, out var resultGem, out _, (min, max) => max - 1) &&
            resultGem.gemAttributes.quality == 130 && resultGem.gemAttributes.luster == 170 &&
            resultGem.gemAttributes.pattern == 195, "mixed gem attributes");
        var legacy = ItemRegistry.CreateInstance("raw_gem_1").ToInventoryItem();
        legacy.displayName = legacy.item.displayName = "炎心原石";
        legacy.item.quality = ItemQuality.Perfect;
        var oldGem = GemRegistry.CreateInstance("gem_5",null).ToInventoryItem();
        oldGem.displayName = oldGem.item.displayName = "炎界耀晶";
        var oldPlan = new ItemDefinition { id = "gem_blueprint_gem_5", type = ItemType.Miscellaneous, displayName = "图纸：炎界耀晶" }.CreateInstance().ToInventoryItem();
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

    private static void MaterialStacks()
    {
        var bag = InventorySystem.FieldBag();
        var ore = ItemRegistry.CreateInstance("iron_ore_001");
        Check(ore.maxStack == 200 && bag.Capacity == 20, "initial stack and field capacity");
        bag.Receive(ore.ToInventoryItem(251));
        Check(bag.Used == 1 && bag.GetQuantity(ore.definitionId) == 200 &&
            bag.Pending.Count == 1 && bag.Pending[0].quantity == 51, "single material stack");
        bag.Receive(ore.Copy().ToInventoryItem(49));
        Check(bag.Used == 1 && bag.Pending.Count == 2 && bag.Pending[1].quantity == 49, "material overflow");
        bag.Dispose();
    }

    private static void HeroBaseRecovery()
    {
        var party = PlayerTeamSystem.CreateTeamTest(default, default);
        var home = new WorldLocation {type = WorldLocationType.City, name = "home"};
        var field = party.FirstTeam;
        var worker = field.Characters.Members[0];
        var hero = field.Characters.Members[1];
        var other = field.Characters.Members[2];
        var wounded = field.Characters.Members[3];
        worker.health = 0;
        hero.MarkDefeated();
        other.MarkDefeated();
        wounded.health = 1;
        party.TickBaseRecovery(60);
        Check(hero.health == 0 && !hero.CanFight, "no recovery before founding a base");
        party.SetBaseCity(home, default);
        Check(party.Transfer(field, party.Base, other, null, out var message), message);
        party.TickBaseRecovery(30);
        Check(hero.health == hero.maxHealth / 2 && hero.IsInjured && !hero.CanFight &&
            other.health == other.maxHealth / 2 && worker.health == 0 && wounded.health == 1,
            "only downed heroes recover, in both rosters");
        field.currentTile = Vector2Int.right;
        party.TickBaseRecovery(60);
        Check(hero.BaseRecoveryRemaining == 30 && other.CanFight && other.health == other.maxHealth,
            "leaving base pauses only the field roster");
        field.currentTile = default;
        var save = PlayerTeamSystem.Snapshot.Deserialize(party.Capture(1,0).Serialize());
        Check(party.Restore(save, _ => default, new List<WorldLocation>{home}), "restore recovering party");
        field = party.FirstTeam;
        hero = field.Characters.Members[1];
        Check(party.Transfer(field, party.Base, hero, null, out message), message);
        party.TickBaseRecovery(29);
        Check(hero.BaseRecoveryRemaining == 1 && !hero.CanFight && hero.health < hero.maxHealth,
            "save and transfer keep recovery time");
        party.TickBaseRecovery(1);
        Check(hero.health == hero.maxHealth && hero.CanFight && !hero.IsInjured, "full recovery at 60s");
        hero.MarkDefeated();
        party.TickBaseRecovery(10);
        hero.FinishRecovery();
        party.TickBaseRecovery(1);
        Check(hero.CanFight && hero.health == hero.maxHealth, "treatment cancels recovery");
    }

    private static void ChestRewards()
    {
        List<InventoryItem> Open(int tier, System.Random rng, bool learned = false, bool? gemPlans = null)
        {
            var bag = new InventorySystem(1, false);
            // 三抽可能命中相同的加工或装饰材料，此处验证掉落数量，使用满级堆叠。
            bag.StorageLevel = t => t == Technology.MaterialStacks ? 10 : 0;
            if (learned) bag.Blueprints.UnlockAllBlueprints();
            bag.SetWarehouse();
            var chest = ItemRegistry.CreateInstance($"chest_Arsenal_Small_{tier}").ToInventoryItem();
            bag.Receive(chest);
            Check(TreasureChest.Open(bag, chest, rng, out var message) && bag.Pending.Count == 0, message);
            var result = bag.GetItems();
            if (gemPlans.HasValue)
            {
                int copies = 0;
                if (gemPlans.Value)
                    foreach (var gem in GemRegistry.Definitions) { if (bag.Blueprints.IsUnlocked(gem.id)) copies++; }
                else
                    foreach (var gear in EquipmentRegistry.Definitions) if (bag.Blueprints.IsUnlocked(gear.id)) copies++;
                Check(result.Count == 0 && copies == 3, $"all chest plans credited directly ({copies}) {message}");
            }
            bag.Dispose();
            return result;
        }

        Open(2, new ChestRolls(0,false,50), gemPlans:false);
        Open(2, new ChestRolls(0,false,50,66,99), gemPlans:true);
        foreach (var (roll, limit) in new[] { (0,7), (2920,5), (7920,3), (9720,1), (9920,1), (9990,1) })
        {
            var gear = Open(4, new ChestRolls(roll, true, 50,12,0));
            var ids = new HashSet<string>();
            Check(gear.Count == 3 * limit && gear.TrueForAll(x => x.quantity == 1 &&
                ids.Add(x.equipment.instanceId)), "independent gear per chest draw " + roll);
            for (int i = 0; i < gear.Count; i++)
            {
                var original = gear[i / limit * limit].equipment;
                var copy = gear[i].equipment;
                Check(copy.definitionId == original.definitionId && copy.quality == original.quality &&
                    copy.processingPoints == original.processingPoints, "identical gear in reward");
            }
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
        Check(!Open(4, new ChestRolls(0,false,50,89)).Exists(x => CraftRelic.Find(x.item.definitionId) != null),
            "relic lower boundary");
        for (int tier = 1; tier <= 7; tier++)
        for (int variant = 0; variant < CraftRelic.VariantsPerTier; variant++)
        {
            var drops = Open(tier, new ChestRolls(0,false,50,90) { Variant = variant });
            var expected = CraftRelic.Get(Math.Min(tier, CraftRelic.MaxTier), variant);
            Check(drops.Count == 1 && drops[0].quantity == 3 && drops[0].item.type == ItemType.Special &&
                drops[0].item.definitionId == expected.id && drops[0].item.quality == ItemQuality.None, "chest relic");
        }
        Check(Open(5, new ChestRolls(0,false,19,91))[0].item.rank == 4 &&
            Open(5, new ChestRolls(0,false,80,91))[0].item.rank == 5, "chest relic rank spread");

        int[] low = {40,55,70,90,110,130,150}, high = {90,110,135,155,180,200,220};
        for (int tier = 1; tier <= 7; tier++)
        {
            var minimum = Open(tier,new ChestRolls(0,false,50,12,0));
            Check(minimum.Count == 3 && minimum.TrueForAll(x => x.equipment.quality == EquipmentQuality.Fine &&
                x.equipment.rank == tier), "gear floor");
            foreach (bool upper in new[] {false,true})
            {
                var scrolls = Open(tier,new ChestRolls(0,upper,50,72));
                Check(scrolls.Count==1 && scrolls[0].item.definitionId==EquipmentBlueprintItemRules.ScrollId &&
                    scrolls[0].quantity==3*tier*(upper?8:5),"three scroll draws");
                int stat = upper ? high[tier-1] : low[tier-1];
                var gems = Open(tier,new ChestRolls(0,upper,50,65,99));
                Check(gems.Count == 3 && gems.TrueForAll(x => x.item.gemAttributes.quality == stat &&
                    x.item.gemAttributes.luster == stat && x.item.gemAttributes.pattern == stat &&
                    x.item.gemAttributes.sourceStoneCount == x.item.rank), "chest gem range");
            }
            var raw = Open(tier,new ChestRolls(0,true,50,66,99),true);
            Check(raw.Count == 3 && raw.TrueForAll(x => x.quantity == 1 && x.item.type == ItemType.RawGem &&
                x.item.quality == ItemQuality.None && x.item.rawGemAttributes.quality == 125+tier*25),
                "learned gem blueprint fallback");
            var supplies = Open(tier,new ChestRolls(0,false,50,80));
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
        int[] min = {3,4,8,12}, max = {3,7,11,16};
        for (int i = 1; i <= 7; i++)
        for (int theme = 0; theme < 3; theme++)
        foreach (ChestSize size in Enum.GetValues(typeof(ChestSize)))
        {
            // 每个箱型独立测试，避免前一个奖励池的库存占满下一个用例的仓库。
            var testBag = new InventorySystem(2, false);
            testBag.SetWarehouse();
            testBag.EnableBlacksmithCounter();
            var chest = TreasureChest.Create(theme, size, i, random);
            Check(field.AddItem(chest) && chest.key==null, "give keyless chest");
            Check(!TreasureChest.Open(field, chest, random, out _), "field open");
            Check(field.TransferTo(testBag, chest), "deposit");
            Check(TreasureChest.Open(testBag,chest,random,out var result), result);
            string[] rows = result.Split('、');
            int n = rows.Length;
            int themed = size == ChestSize.Huge ? 3 : size == ChestSize.Large ? 2 : 1;
            for (int j = 0; j < n; j++)
                Check(rows[j].Contains(j < themed ? "主题抽" : "通用抽") && !rows[j].Contains("金币"), rows[j]);
            Check(n >= min[(int)size] && n <= max[(int)size] && !testBag.GetItems().Contains(chest), result);
            Check(!TreasureChest.Open(testBag, chest, random, out _), "duplicate");

            var tooltip = new List<string>();
            TreasureChest.Describe(chest, tooltip);
            Check(tooltip.Exists(line => line.Contains("圣遗物")), "relic weight in chest tooltip");
            Check(testBag.GetItems().TrueForAll(x=>x.key==null),"keyless awards");
            testBag.Dispose();
        }
        var warehouse = new InventorySystem(2, false);
        warehouse.SetWarehouse();
        var legacy = ItemRegistry.CreateInstance("chest_Dungeon_Large_7").ToInventoryItem(3);
        field.Receive(legacy);
        Check(field.Used == 3 && field.GetItems().TrueForAll(x => TreasureChest.IsChest(x.item?.definitionId) && x.key==null), "legacy chest");
        for (int i = field.Used; i < field.Capacity; i++)
            field.Receive(TreasureChest.Create(0, ChestSize.Small, 1, random));
        field.Receive(TreasureChest.Create(0, ChestSize.Large, 3, random));
        Check(field.Pending.Count == 1 && field.Capacity == 20 && field.Used == 20 &&
            !field.HasFreeSlot && !field.AddItemToEnd(TreasureChest.Create(0, ChestSize.Small, 1, random)), "overflow");
        int cash = 99;
        Check(!field.Expand(ref cash) && cash == 99, "upgrade without funds");
        cash = 5000;
        for (int step = 1; step <= 8; step++)
        {
            Check(field.ExpansionCost == step * 100 && field.Expand(ref cash) &&
                field.Capacity == (step + 2) * 10 && field.Pending.Count == 0, "expand");
            while (field.Used < field.Capacity)
                Check(field.AddItem(TreasureChest.Create(0, ChestSize.Small, 1, random)), "expanded slots");
        }
        Check(cash == 1400 && !field.Expand(ref cash) && cash == 1400 && !warehouse.Expand(ref cash), "max capacity");
        field.DepositAll(warehouse);
        Check(field.Pending.Count == 0 && field.Used == 0, "deposit all");
        var teamSystem = PlayerTeamSystem.CreateTeamTest(new Vector2Int(),new Vector2());
        var home = new WorldLocation {type = WorldLocationType.City, name = "home"};
        teamSystem.SetBaseCity(home, new Vector2());
        var second = teamSystem.CreateTeam(teamSystem.FirstTeam);
        Check(second != null && second.Bag != teamSystem.FirstTeam.Bag, "independent");
        var special = TreasureChest.Create(1, ChestSize.Huge, 7, random);
        Check(second.Bag.Expand(ref cash) && second.Bag.Capacity == 30 && teamSystem.FirstTeam.Bag.Capacity == 20,
            "independent capacity");
        second.Bag.Receive(special);
        var save = PlayerTeamSystem.Snapshot.Deserialize(teamSystem.Capture(1,0).Serialize());
        Check(teamSystem.Restore(save, _ => new Vector2(), new List<WorldLocation>{home}) &&
            teamSystem.FirstTeam.Bag.Used == 0 && teamSystem.FirstTeam.Bag.Capacity == 20 &&
            teamSystem.Teams[2].Bag.Capacity == 30 && teamSystem.Teams[2].Bag.GetItems()[0].item.definitionId == special.item.definitionId,
            "restored chest");
        Check(teamSystem.CreateTeam(teamSystem.FirstTeam)?.Number == 3 &&
            teamSystem.CreateTeam(teamSystem.FirstTeam)?.Number == 4 &&
            teamSystem.CreateTeam(teamSystem.FirstTeam) == null &&
            !teamSystem.TechnologyTree.Research(Technology.Teams, ref cash), "four teams plus base");
        var oldTeams = teamSystem.Capture(5, 0);
        oldTeams.technology[(int)Technology.Teams] = oldTeams.teamCapacity = 5;
        var oldUnit = Militia(50);
        oldUnit.formationCount = 1;
        oldTeams.rosters.Add(new PlayerTeamSystem.Roster {
            people = new List<GameCharacter>{CharacterRegistry.CreateCraftsman("test_return", UnitRace.Elf)},
            units = new List<GameUnit>{oldUnit},
            supplies = new List<InventoryItem>{TreasureChest.Create(0, ChestSize.Small, 1, random)}
        });
        var removed = new PlayerTeam(5, Vector2Int.zero, Vector2.zero);
        removed.Units.AddUnit(oldUnit);
        oldTeams.blessing = new CraftBlessing();
        oldTeams.blessing.AddCharge(BlessingKind.Battle, 100);
        Check(oldTeams.blessing.TryActivateBattle(), "legacy fifth team blessing");
        removed.Bag.Dispose();
        var migrated = PlayerTeamSystem.Snapshot.Deserialize(oldTeams.Serialize());
        Check(teamSystem.Restore(migrated, _ => Vector2.zero) && teamSystem.TeamCapacity == 4 &&
            teamSystem.TeamCount == 4 && migrated.activeNumber == 1 && migrated.bag.Count == 1 &&
            teamSystem.Base.Characters.CraftsmanCount == 1 && teamSystem.Base.Units.Members.Count == 1 &&
            migrated.blessing.BattlesLeft == 1 && !migrated.blessing.IsFull(BlessingKind.Battle),
            "legacy fifth team, supplies returned and blessing remains global");
        Console.WriteLine($"84 keyless chests");
    }

    private sealed class CyclePercentiles : System.Random
    {
        private int next;
        public override int Next(int maxValue) => maxValue == 100 ? next++ % 100 : 0;
    }

    private sealed class GatheringPercentiles : System.Random
    {
        private int next;
        public override int Next(int maxValue)
        {
            if (maxValue != 100) return 0;
            if (next++ == 0) return 99;
            return (next - 2) / 2 % 100;
        }
    }

    private static void SoulGathering()
    {
        foreach (var site in GatheringLocationSystem.Definitions)
        {
            if (site.resourceType != GatheringResourceType.Soul) continue;
            // 首次抽取本轮品质。之后每件依次抽类型和阶位，类型覆盖全部百分位。
            var state = new GatheringLocationState { definitionId = site.id,
                richness = GatheringRichness.Barren, maxReserve = 1000, remainingReserve = 1000 };
            var result = GatheringLocationSystem.CompleteGatheringCycle(state, new GatheringPercentiles());
            Check(result.drops.TrueForAll(d => d.quality == ItemQuality.Perfect), "one quality per gathering cycle");
            var next = GatheringLocationSystem.CompleteGatheringCycle(state, new LootRolls(0));
            Check(next.drops.Count > 0 && next.drops.TrueForAll(d => d.quality == ItemQuality.Normal), "reroll next cycle");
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

    private sealed class LootRolls : System.Random
    {
        private readonly int value;
        private readonly bool forceChance;
        public LootRolls(int value, bool forceChance = false) : base(42)
        { this.value = value; this.forceChance = forceChance; }
        public override int Next(int maxValue) => value * maxValue / 100;
        public override double NextDouble() => forceChance ? 0 : value / 100d;
    }

    private static void LootScaling()
    {
        for (int rank = 1; rank <= 4; rank++)
        {
            int previous = 0;
            for (int level = 1; level <= 10; level++)
            {
                int hits = 0, score = 0;
                for (int i = 0; i < 100; i++)
                {
                    int tier = BattleLoot.HeroRelicTier(rank, level, new LootRolls(i));
                    if (tier > 0) hits++;
                    score += tier;
                    if (rank == 4 && level == 10) Check(tier == 5, "max-level guaranteed tier 5");
                }
                Check(score >= previous && hits >= 50 && (hits < 100 || rank == 4 && level == 10),
                    "hero drop progression");
                previous = score;
            }
        }
        int checkedCount = 0;
        foreach (var template in UnitRegistry.Units)
        {
            var unit = template.Copy();
            int count = 0;
            unit.formationCount = 5;
            foreach (var slot in unit.equipmentSlots)
                foreach (var recipe in EquipmentRegistry.Definitions)
                {
                    if (unit.rank != recipe.rank || slot.type != recipe.type ||
                        !slot.allowedNames.Contains(recipe.category)) continue;
                    var item = recipe.CreateInstance();
                    item.SetQuality(EquipmentQuality.Fine);
                    Check(slot.AddEquipmentStack(item, 5, 5) == 5, "loot reference gear");
                    foreach (var part in recipe.materialRequirements) count += part.amount;
                    break;
                }
            Check(unit.TotalArmamentPercent == 100, "reference fully armed");
            using var a = new GameWarband("test", "A");
            using var b = new GameWarband("defeated", "B");
            var strong = Militia(0);
            strong.speed = 5000;
            strong.attackRange = 5;
            strong.health = strong.maxHealth = strong.attackPower = 1000000;
            a.AddUnit(strong);
            b.AddUnit(unit, 5, 5);
            using var fight = new BattleSystem(a, b, null, 441);
            Check(fight.RunToCompletion() == BattleStatus.LeftVictory, "recipe battle");
            var city = new WorldLocation { type = WorldLocationType.City, ownerFactionId = "test" };
            var owner = new Faction("test","test",Color.white) { isCityFaction = true };
            var force = new MapWarband("a",owner,Vector2Int.zero,"A") { homeLocation = city, isFieldArmy = true };
            BattleLoot.SettleCity(force,BattleTeam.Left,fight,new LootRolls(0),_ => {});
            int materials = 0;
            foreach (var good in city.marketGoods)
                if (!good.isEquipment && CitySupply.Basic(ItemRegistry.Find(good.definitionId).type))
                    materials += good.quantity;
            Check(materials == count, "NPC five defeated units return one set " + unit.id);
            checkedCount++;
        }
        Console.WriteLine($"Checked five-to-one recipes for {checkedCount} unit types");

        // 同场击败满级英雄和大量普通士兵。两类遗物分开计数，材料品质使用入场武装度。
        foreach (int armament in new[] { 0, 100, 200 })
        {
            using var left = new GameWarband("army", "A");
            using var right = new GameWarband("army2", "B");
            var u = UnitRegistry.CreateInstance("human_militia");
            foreach (var slot in u.equipmentSlots)
            {
                if (armament == 0) continue;
                foreach (var def in EquipmentRegistry.Definitions)
                {
                    if (def.rank != 1 || def.category != slot.CategoryLabel) continue;
                    var item = def.CreateInstance();
                    item.SetQuality(armament == 100 ? EquipmentQuality.Fine : EquipmentQuality.Holy);
                    slot.AddEquipmentStack(item,u.formationCount,u.formationCount);
                    break;
                }
            }
            left.AddUnit(Militia(0));
            right.AddUnit(u,u.maxFormationCount,u.maxFormationCount);
            var boss = CharacterRegistry.CreateProfessionInstance("dwarf_steam_master", UnitRace.Dwarf,
                "boss", new System.Random(9));
            boss.level = 10;
            right.AddCharacter(boss);
            using var battle = new BattleEncounter(left, right, null, 33, Vector2Int.zero);
            foreach (var actor in battle.Battle.Actors)
                if (actor.team == BattleTeam.Right) actor.health = 0;
            battle.finished = true;
            battle.resultStatus = BattleStatus.LeftVictory;
            var bag = new InventorySystem(2,false);
            battle.AwardVictoryDrops(bag, new LootRolls(90, true));
            var items = bag.GetItems();
            int relics = 0;
            foreach (var drop in items)
                if (CraftRelic.Find(drop.item?.definitionId) != null) relics += drop.quantity;
            Check(relics == 4 && items.Exists(i => i.item?.definitionId == CraftRelic.Get(5,2).id),
                "one guaranteed hero relic independent of three formation relics");
            var expected = armament == 0 ? ItemQuality.Normal : ItemQuality.Fine;
            Check(items.Exists(i => i.item?.rank == 1 && CitySupply.Basic(i.item.type) &&
                i.item.quality == expected), "material quality at armament " + armament);
            bag.Dispose();
        }
    }

    private static void VictoryLoot()
    {
        Check(BattleLoot.RollPlayerShard(0,new LootRolls(0))==null,"no kills, no shard");
        for(int rank=1;rank<=7;rank++)
        {
            int hits=0;
            for(int i=0;i<100;i++)
            {
                var drop=BattleLoot.RollPlayerShard(rank,new LootRolls(i));
                if(drop==null) continue;
                Check(drop.type==ItemType.ManaShard && ManaShard.Find(drop.definitionId)!=null,"shard registry");
                hits++;
            }
            Check(hits==6+2*rank,"one independent shard roll per victory");
        }
        for (int rank = 1; rank <= 7; rank++)
        {
            using var winner = new GameWarband("winner", "A");
            using var loser = new GameWarband("loser", "B");
            var strong = Militia(0);
            strong.health = strong.maxHealth = strong.attackPower = 1000000;
            strong.speed = 5000;
            strong.attackRange = 5;
            winner.AddUnit(strong);
            GameUnit target = null;
            foreach (var unit in UnitRegistry.Units)
                if (unit.rank == rank) { target = unit.Copy(); break; }
            loser.AddUnit(target, target.maxFormationCount, target.maxFormationCount);
            using var fight = new BattleEncounter(winner, loser, null, 101 + rank, Vector2Int.zero);
            var bag = new InventorySystem(3,false);
            var rng = new LootRolls(0);
            Check(fight.AwardVictoryDrops(bag, rng) == null, "no early drops");
            for (int step = 0; step < 100 && !fight.finished; step++) fight.StepOnce();
            Check(fight.resultStatus == BattleStatus.LeftVictory, "loot battle victory");
            var team = new PlayerTeam(1, default, default);
            var scavenger = CharacterRegistry.CreateCraftsman("victory_worker", UnitRace.Human);
            scavenger.AddProductionExperience(200);
            team.Characters.Add(scavenger);
            Check(ArtisanGrowth.Train(scavenger, ArtisanGrowth.Salvage), "train post-battle loot");
            var label = fight.AwardVictoryDrops(bag, rng, team);
            Check(System.Linq.Enumerable.Any(fight.Report.logLines, line => line.Contains("战利品搜集额外获得")),
                "post-battle loot reported");
            var items = bag.GetItems();
            Check(label != null && fight.Report.logLines.Contains(label) && fight.AwardVictoryDrops(bag,rng) == null,
                "one combat payout per encounter");
            Check(items.Exists(i => i.item != null && CitySupply.Basic(i.item.type)) &&
                items.Exists(i => i.equipment?.rank == rank) && items.Exists(i => i.item?.type == ItemType.ProcessingSupply) &&
                items.Exists(i => i.item?.type == ItemType.Decoration)
                && !items.Exists(i => TreasureChest.IsChest(i.item?.definitionId)), "normal loot tier " + rank);
            Check(!items.Exists(i=>i.item?.type==ItemType.Rune) &&
                items.FindAll(i=>i.item?.type==ItemType.ManaShard).Count==1,"one shard, no loose rune");
            int relicCount = 0;
            foreach (var item in items)
                if (CraftRelic.Find(item.item?.definitionId) != null) relicCount += item.quantity;
            Check(relicCount == Math.Min(3, target.maxFormationCount), "soldier relic cap");
            team.Bag.Dispose();
            bag.Dispose();
        }
        foreach (bool win in new[] { false, true })
        {
            var hero = CharacterRegistry.CreateProfessionInstance("dwarf_steam_master", UnitRace.Dwarf,
                "engineer", new System.Random(21));
            using var bosses = new GameWarband("boss", "boss");
            using var attackers = new GameWarband("a", "a");
            hero.level = 10;
            bosses.AddCharacter(hero);
            var unit = Militia(0);
            unit.health = unit.maxHealth = unit.attackPower = 1000000;
            unit.speed = 10000;
            unit.attackRange = 5;
            attackers.AddUnit(unit);
            using var fight = new BattleEncounter(win ? attackers : bosses, win ? bosses : attackers, null, 5, Vector2Int.zero);
            for (int step = 0; step < 100 && !fight.finished; step++) fight.StepOnce();
            var bag = InventorySystem.FieldBag();
            for (int i = 0; i < bag.Capacity; i++)
                bag.Receive(TreasureChest.Create(0,ChestSize.Small,1,new System.Random(i)));
            var msg = fight.AwardVictoryDrops(bag,new LootRolls(99));
            Check((msg != null) == win && (win ? bag.Pending.Count >= 2 : bag.Pending.Count == 0), "full bag retains victory rewards");
            if (win) Check(bag.Pending[0].item.definitionId == CraftRelic.Get(5,2).id &&
                msg.Contains("待领取"), "dwarf boss relic");
            bag.Dispose();
        }
        // 怪物残队、溃逃和战后仍存活的英雄均不能触发强敌遗物。
        using var a = new GameWarband("a", "a");
        using var b = new GameWarband("b", "b");
        a.AddUnit(Militia(1));
        b.AddCharacter(CharacterRegistry.CreateProfessionInstance("dwarf_steam_engineer", UnitRace.Dwarf,
            "routed", new System.Random(5)));
        using var routed = new BattleEncounter(a, b, null, 2, Vector2Int.zero);
        routed.Battle.Actors[1].isRouted = true;
        routed.finished = true;
        routed.resultStatus = BattleStatus.Draw;
        var empty = InventorySystem.FieldBag();
        Check(routed.AwardVictoryDrops(empty, new LootRolls(0)) == null && empty.Used == 0, "draw no rewards");
        routed.resultStatus = BattleStatus.LeftVictory;
        Check(routed.AwardVictoryDrops(empty, new LootRolls(0)) != null &&
            !empty.GetItems().Exists(d => CraftRelic.Find(d.item?.definitionId) != null), "no routed hero relic");
        empty.Dispose();
        Console.WriteLine("Battle drops, defeated heroes, relics and pending rewards passed");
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
                var site = new AdventureSite(kind, 0, 52, () => 3, () => rank);
                if (!site.IsMerchant || kind == SiteKind.Caravan) continue;
                Check(site.Period == 2 && site.offers.Count >= 6, "merchant inventory");
                foreach (var offer in site.offers)
                {
                    var item = offer.item;
                    if (offer.Part != null)
                    {
                        Check(kind == SiteKind.BlackMarket && offer.price > 0, "black market part");
                        continue;
                    }
                    if (offer.blueprint is BlueprintOffer listing)
                    {
                        Check(item == null && ItemRegistry.Find(listing.listingId) == null, "plan outside inventory");
                        var full = InventorySystem.FieldBag();
                        for (int i = 0; i < full.Capacity; i++)
                            full.Receive(EquipmentRegistry.Definitions[i].CreateInstance().ToInventoryItem());
                        int funds = offer.price;
                        Check(site.Buy(offer, 0, full, ref funds, out _) && full.Blueprints.IsUnlocked(listing.id) &&
                            full.Pending.Count == 0 && funds == 0 && !site.Buy(offer, 0, full, ref funds, out _),
                            "full bag does not block blueprint purchase");
                        full.Dispose();
                        Check(listing.gem ? (rank == 1 ? listing.rank <= 2 : listing.rank >= 4) :
                            listing.rank >= rank-2 && listing.rank <= rank+1, "plan tier");
                        continue;
                    }
                    int r = item.equipment?.rank ?? item.item.rank;
                    if (item.item?.definitionId == EquipmentBlueprintItemRules.ScrollId) continue;
                    if (item.item?.type == ItemType.ProcessingSupply)
                        Check(r == ItemRegistry.MaterialTier(rank) || r == ItemRegistry.MaterialTier(rank)-1, "processing tier");
                    else if (CraftRelic.Find(item.item?.definitionId) != null)
                        Check(kind == SiteKind.BlackMarket && r <= CraftRelic.MaxTier, "black market relic");
                    else if (item.item?.type == ItemType.RawGem) Check(rank == 1 ? r == 1 : r >= 2, "raw tier");
                    else if (item.item?.type == ItemType.Gem)
                        Check(rank == 1 ? r <= 2 : r >= 4, "gem tier");
                    else if (item.item != null && CitySupply.Basic(item.item.type))
                        Check(r >= ItemRegistry.MaterialTier(rank-2) && r <= ItemRegistry.MaterialTier(rank+1), "material stock");
                    else Check(r >= rank-2 && r <= rank+1, $"stock {kind} {rank}/{r}");
                }
            }
        }
        Check(permanent == 9 && temporary == 12 && wonders == 4, "site counts");
        var settings = new WorldGenerationSettings();
        Check(!settings.FogOfWarEnabled, "new world defaults to visible");
        settings.fogOfWar = true;
        Check(settings.FogOfWarEnabled, "normal world can enable fog");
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
        sword.SetQuality(EquipmentQuality.Fine);
        sword.baseCombatStats = new EquipmentCombatStats {attackPower = 100};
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
        Check(copy.TotalArmamentPercent == 117.5f && copy.equipmentSlots[0].armamentPercent == 235 &&
            forge.Refine(copy,0,ref cash) && copy.equipmentSlots[0].armamentPercent == 265, "uncapped refinement");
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
        foreach (var c in team.Characters.Members)
            if (c.CanWork) c.trait = new CharacterTrait(TraitId.建筑师);
        var depths = new HashSet<int>();
        var outcomes = new HashSet<(bool supplies, bool chest)>();
        Check(AdventureSite.IntermediateChestChance(team) == 15 &&
            AdventureSite.IntermediateSupplyChance == 50, "independent base chances");
        int ChestCount()
        {
            var entries = bag.GetItems();
            entries.AddRange(bag.Pending);
            return entries.FindAll(e => TreasureChest.IsChest(e.item?.definitionId)).Count;
        }
        foreach (var person in team.Characters.Members)
            if (person.CanFight) { person.attackPower = 1000000; person.health = person.maxHealth = 1000000; }
        for (int seed = 0; seed < 100; seed++)
        {
            var dungeon = new AdventureSite(SiteKind.Dungeon,0,seed);
            Check(dungeon.stages.Count >= 3 && dungeon.stages.Count <= 7, "dungeon depth");
            if (!depths.Add(dungeon.stages.Count) && outcomes.Count == 4) continue;
            Check(dungeon.RecommendedHeroTier == Math.Min(4, dungeon.stages.Count - 2), "recommended tier");
            int previous = 0;
            while (dungeon.CurrentStage != null)
            {
                var stage = dungeon.CurrentStage;
                Check(stage.guardPercent > previous, "guard strength rises each floor");
                previous = stage.guardPercent;
                int groups = stage.guards.Count;
                Check(groups == 2 || groups == 3, "dungeon guard count");
                var kinds = new HashSet<string>();
                foreach (var guard in stage.guards)
                    Check(kinds.Add(guard.id) && guard.formationCount > 0 && guard.formationCount <= guard.maxFormationCount &&
                        guard.injuredCount == 0 && stage.theme == dungeon.Theme, "themed roster");
                Check(dungeon.BeginStage(team,team.currentTile,0,null,out var msg),msg);
                Check(dungeon.AttemptsUsed == 1 && dungeon.AttemptActive, "one attempt across floors");
                using var encounter = dungeon.DungeonBattle;
                Check(encounter.LeftFormationCount == team.Characters.HeroCount, "only heroes");
                Check(encounter.RightFormationCount == groups + (stage.enemyHero == null ? 0 : 1), "full defense");
                encounter.resultStatus = encounter.Battle.RunToCompletion();
                encounter.finished = true;
                Check(encounter.resultStatus == BattleStatus.LeftVictory, "heroes victory");
                int before = cash;
                int chests = ChestCount();
                string report = dungeon.ResolveStage(encounter,bag,ref cash);
                Check(report != null &&
                    dungeon.ResolveStage(encounter,bag,ref cash) == null, "one stage resolution");
                Check(cash-before == (stage.awardedSupplies == true ? stage.gold : 0), "stage payment");
                var floorBag = InventorySystem.FieldBag();
                Check(encounter.AwardVictoryDrops(floorBag, new LootRolls(99)) != null &&
                    floorBag.GetItems().Exists(d => d.item != null && CitySupply.Basic(d.item.type)) &&
                    !floorBag.GetItems().Exists(d => TreasureChest.IsChest(d.item?.definitionId)),
                    "ordinary drops independent of floor reward");
                floorBag.Dispose();
                bool chest = stage.awardedChestLabel != null;
                Check(ChestCount() - chests == (chest ? 1 : 0) &&
                    report.Contains(stage.chest.displayName) == chest, "chest delivery and report");
                if (dungeon.CurrentStage == null) Check(stage.awardedSupplies == true && chest, "final always");
                else
                {
                    Check((encounter.BonusDrops.Count > 0) == stage.awardedSupplies.Value, "floor materials follow payment");
                    outcomes.Add((stage.awardedSupplies.Value, chest));
                }
            }
            Check(!dungeon.CanProgress && !dungeon.AttemptActive &&
                !dungeon.BeginStage(team,team.currentTile,0,null,out _), "no extra run after clear");
        }
        Check(depths.Count == 5 && outcomes.Count == 4, "dungeon depth and independent rewards");
        DungeonAttemptChecks(team);
        for (int seed = 0; seed < 50; seed++)
        {
            var dungeon = new AdventureSite(SiteKind.Dungeon, 0, seed, () => 5, dungeonTheme: DungeonTheme.Blackforge);
            int n = dungeon.stages.Count;
            var boss = dungeon.stages[n - 1];
            Check(dungeon.stages[0].name == "矿道哨站" && boss.name ==
                (n == 3 ? "铆钉闸门" : n == 4 ? "升降机房" : "黑炉核心"), "route");
            Check(boss.guards.Exists(u => u.id == "dwarf_firework") == (n >= 6), "dual guns");
            if (n == 3) continue;
            using var first = boss.CreateDefenders(n);
            using var retry = boss.CreateDefenders(n);
            int last = boss.guards.Count;
            Check(first.CombatFormations.Count == last + 1 && boss.enemyHero.rank == (n == 4 ? 2 : 3),
                "blackforge leader");
            first.CombatFormations[last].character.health = 0;
            first.CombatFormations[0].unit.formationCount = 0;
            Check(retry.CombatFormations[last].character.health > 0 &&
                retry.CombatFormations[last].character.id == boss.enemyHero.id &&
                retry.CombatFormations[0].unit.formationCount > 0, "dungeon retry keeps original roster");
        }
        SalvoChecks();
        DungeonThemeChecks();
        Console.WriteLine("Location services, refinement, fog, hunts, 3-7 dungeon layers passed");
    }

    private static void DungeonThemeChecks()
    {
        var combinations = new HashSet<(DungeonTheme, int)>();
        for (int seed = 0; seed < 1000; seed++)
        {
            var site = new AdventureSite(SiteKind.Dungeon, 0, seed);
            if (!combinations.Add((site.Theme, site.stages.Count))) continue;
            Check(site.Name.Contains(DungeonThemes.Name(site.Theme)), "map theme");
            int percent = 0;
            foreach (var stage in site.stages)
            {
                Check(stage.theme == site.Theme && stage.guardPercent > percent, "floor progression");
                percent = stage.guardPercent;
                foreach (var guard in stage.guards)
                    Check(guard.formationCount > 0 && guard.formationCount <= guard.maxFormationCount, guard.id);
                using var defenders = stage.CreateDefenders(1);
                Check(defenders.DungeonRule == site.Theme && defenders.displayName.Contains(stage.name), "battle theme");
            }
            if (site.Theme == DungeonTheme.Blackforge) continue;
            using var left = new GameWarband("test", "test");
            var hero = CharacterRegistry.CreateProfessionInstance("human_warrior", UnitRace.Human, "hero", new System.Random(seed));
            hero.skills.Clear();
            hero.maxHealth = hero.health = 10000;
            hero.shield = 0;
            left.AddCharacter(hero);
            using var right = site.stages[0].CreateDefenders(1);
            using var fight = new BattleSystem(left, right, null, seed);
            fight.Start();
            foreach (var actor in fight.Actors) actor.attackCount = 0;
            fight.ExecuteRound();
            var guard1 = fight.Actors[1];
            int damaged = guard1.health = guard1.maxHealth / 3;
            int hp = fight.Actors[0].health;
            fight.BeginRound();
            Check(System.Linq.Enumerable.Any(fight.Events, e => e.description == site.ThemeRule), "round effect " + site.Theme);
            if (site.Theme == DungeonTheme.Forest) Check(fight.Actors[0].health < hp, "poison");
            if (site.Theme == DungeonTheme.Frost) Check(guard1.SkillShield > 0, "frost shield");
            if (site.Theme == DungeonTheme.Sanctum) Check(guard1.health > damaged, "sanctum heal");
        }
        Check(combinations.Count == DungeonThemes.Count * 5, "all depths for every theme");
    }

    private static void SalvoChecks()
    {
        foreach (string id in new[] { "dwarf_cannon", "dwarf_firework", "dwarf_gunner" })
        foreach (bool dungeon in new[] { true, false })
        {
            using var target = new GameWarband("target", "target");
            var dummy = Militia(0);
            dummy.maxHealth = dummy.health = 100000;
            target.AddUnit(dummy, 1, 1);
            var stage = new AdventureSite.DungeonStage();
            var gun = UnitRegistry.CreateInstance(id);
            gun.formationCount = 1;
            stage.guards.Add(gun);
            using var guns = dungeon ? stage.CreateDefenders(1) : new GameWarband("guns", "guns");
            if (!dungeon) guns.AddUnit(gun, 1, 1);
            using var fight = new BattleSystem(target, guns, null, 73);
            fight.Start();
            fight.Actors[0].attackCount = fight.Actors[0].rangedCounterCount = 0;
            fight.Actors[1].attackCount = fight.Actors[1].attackTargetCount = 1;
            int hits = 0;
            fight.EventRaised += e => { if (e.type == BattleEventType.AttackHit &&
                e.sourceTeam == BattleTeam.Right) hits++; };
            for (int round = 1; round <= 4; round++)
            {
                hits = 0;
                fight.ExecuteRound();
                bool extra = dungeon && id != "dwarf_gunner" && round % 2 == 0;
                Check(hits == (extra ? 2 : 1), $"salvo {id} {round} hits {hits}");
            }
        }
    }

    private static void DungeonAttemptChecks(PlayerTeam first)
    {
        var tile = first.currentTile;
        var second = PlayerTeamSystem.CreateTeamTest(tile, Vector2.zero).FirstTeam;
        var site = new AdventureSite(SiteKind.Dungeon, 0, 57);
        int gold = 0;
        void Play(PlayerTeam team, BattleStatus result)
        {
            Check(site.BeginStage(team, tile, 1, null, out var message), message);
            using var encounter = site.DungeonBattle;
            Check(!site.BeginStage(second, tile, 1, null, out _), "exclusive challenge");
            encounter.resultStatus = result;
            encounter.finished = true;
            Check(site.ResolveStage(encounter, team.Bag, ref gold) != null &&
                site.ResolveStage(encounter, team.Bag, ref gold) == null, "single result");
        }
        Check(!site.BeginStage(null, tile, 0, null, out _) &&
            !site.BeginStage(first, tile, site.Expires, null, out _) && site.AttemptsUsed == 0, "invalid entry");
        Play(first, BattleStatus.LeftVictory);
        var remaining = site.CurrentStage;
        int prize = gold;
        Check(!site.BeginStage(second, tile, 1, null, out _), "no mid-attempt team switch");
        Play(first, BattleStatus.Draw);
        Check(site.CurrentStage == remaining && site.AttemptsUsed == 1 && !site.AttemptActive &&
            site.CanProgress && gold == prize, "draw ends shared attempt");
        Play(second, BattleStatus.LeftVictory);
        Check(site.AttemptsUsed == 2 && site.ClearedStages == 2 && site.CanProgress,
            "continue after retry with zero spare attempts");
        Play(second, BattleStatus.RightVictory);
        Check(!site.CanProgress && !site.AttemptActive && site.AttemptsUsed == 2 &&
            !site.BeginStage(first, tile, 1, null, out _) && !site.BeginStage(second, tile, 1, null, out _),
            "both teams locked after second loss");
        site = new AdventureSite(SiteKind.Dungeon, 0, 58);
        Play(first, BattleStatus.LeftVictory);
        site.LeaveDungeon();
        Check(site.CanProgress && site.ClearedStages == 1 && !site.AttemptActive, "voluntary exit");
        Check(site.BeginStage(second, tile, 1, null, out _) && site.AttemptsUsed == 2, "re-entry");
        using var pending = site.DungeonBattle;
        site.LeaveDungeon();
        pending.finished = true;
        pending.resultStatus = BattleStatus.LeftVictory;
        site.ResolveStage(pending, second.Bag, ref gold);
        Check(!site.CanProgress && site.ClearedStages == 2 && !site.BeginStage(first, tile, 2, null, out _),
            "leaving during battle cannot restore attempt on victory");
        var replacement = new AdventureSite(SiteKind.Dungeon, site.Expires, 57);
        Check(replacement.AttemptsUsed == 0 && replacement.CanProgress && replacement.ClearedStages == 0,
            "replacement dungeon has independent progress");
    }

    private static void WildRefresh()
    {
        int[] low = { 55, 44, 33, 32 };
        int[] high = { 77, 66, 53, 51 };
        var rng = new System.Random(124);
        foreach (var def in GatheringLocationSystem.Definitions)
        {
            Check(def.reserveMin == low[def.rank-1] && def.reserveMax == high[def.rank-1], "reserve " + def.id);
            foreach (GatheringRichness richness in Enum.GetValues(typeof(GatheringRichness)))
            {
                var mine = GatheringLocationSystem.CreateState(def, richness, rng);
                int received = 0;
                for (int cycle = 0; !mine.IsDepleted && cycle < 35; cycle++)
                {
                    var result = GatheringLocationSystem.CompleteGatheringCycle(mine, rng);
                    received += result.totalQuantity;
                    Check(received == (mine.maxReserve - mine.remainingReserve) * mine.QuantityMultiplier, "yield " + def.id);
                }
                Check(mine.IsDepleted && received == mine.maxReserve * mine.QuantityMultiplier, "complete " + def.id);
            }
        }

        GeneratedWorld Region()
        {
            var city = new WorldLocation { type = WorldLocationType.City, stability = 20, prosperity = 7000 };
            var map = new GeneratedWorld
            {
                width = 48, height = 48, terrain = new TerrainType[48 * 48], regionOwner = new int[48 * 48],
                locations = new() { city }, regionCities = new() { city }
            };
            Array.Fill(map.terrain, TerrainType.Forest);
            return map;
        }
        var world = Region();
        var manager = new CampManager(world, new(), 421) { Strength = () => 7, CraftRank = () => 7 };
        manager.InitializeStartingCamps();
        var first = manager.CaptureWild();
        Check(first.untilResource[0] is >= 2 and <= 6 && first.untilCamp[0] is >= 2 and <= 7, "initial timers");
        manager.ProcessThroughDay(first.untilResource[0]-1);
        Check(!world.locations.Exists(l => l.gathering != null), "not due");
        manager.ProcessThroughDay(first.untilResource[0]);
        Check(world.locations.FindAll(l => l.gathering != null).Count == 1, "first refresh");
        var original = world.locations.Find(l => l.gathering != null);
        int expiry = first.untilResource[0] + GatheringLocationState.LifetimeDays;
        manager.ProcessThroughDay(expiry - 1);
        Check(original.gathering.RemainingDays == 1 && world.locations.Contains(original), "day 29");
        manager.ProcessThroughDay(expiry);
        Check(original.gathering.Expired && !world.locations.Contains(original), "day 30 expiry");
        manager.ProcessThroughDay(80);
        var resources = world.locations.FindAll(l => l.gathering != null);
        Check(resources.Count is > 0 and <= 7 && manager.Camps.Count is > 0 and <= 5, "regional cap");
        foreach (var site in resources)
        {
            int rank = site.gathering.Definition.rank;
            Check(rank is 3 or 4 && site.tile.magnitude >= site.gathering.Definition.MinimumCityDistance &&
                site.CanExistOn(TerrainType.Forest), "rank and terrain");
        }
        var old = manager.Camps[0];
        old.warband.Members[0].formationCount = 1;
        var save = new PlayerTeamSystem.Snapshot { npcWorld = new NpcWorldSave { wild = manager.CaptureWild() } };
        var wild = PlayerTeamSystem.Snapshot.Deserialize(save.Serialize()).npcWorld.wild;
        var copy = new CampManager(Region(), new(), 421);
        Check(copy.RestoreWild(wild) && copy.Camps.Count == manager.Camps.Count, "restore camps");
        Check(copy.Camps[0].warband.Members[0].formationCount == 1 && copy.Camps[0].ExpiresDay == old.ExpiresDay - 80
            && copy.Camps[0].id == old.id && copy.Camps[0].lastReinforcementDay == old.lastReinforcementDay - 80,
            "restore camp age and casualties");
        var timers = copy.CaptureWild();
        Check(timers.untilCamp[0] == wild.untilCamp[0] && timers.untilResource[0] == wild.untilResource[0],
            "restore regional timers");
        copy.ProcessThroughDay(30, false);
        Check(copy.Camps.Count == 0, "expiry after load");
        Check(BattleLoot.PlayerMaterialCount(1) == 1 && BattleLoot.PlayerMaterialCount(100) == 13 &&
            BattleLoot.PlayerMaterialCount(400) == 25 && BattleLoot.PlayerMaterialCount(1600) == 50, "scaled amounts");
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
            var state = GatheringLocationSystem.CreateState(GatheringLocationSystem.Definitions[seed % GatheringLocationSystem.Definitions.Count],
                GatheringRichness.Treasure, random);
            var ev = new LocationEventState(seed, state, state.Definition.EncounterRank);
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
        gear.isLocked = true;
        Check(!MissionManager.MatchesDelivery(order,gear) && !manager.SubmitEquipment(order,gear,1,bag,out _),
            "locked gear cannot be turned in");
        gear.isLocked = false;
        Check(manager.SubmitEquipment(order,gear,1,bag,out var msg),msg);
        Check(bag.GetItems().Exists(item=>item.equipment == purchased),"correct instance");
        Check(order.requestedQuantity > 1 && !manager.CanSettle(order), "ordinary order needs a batch");
        for (int i = 1; i < order.requestedQuantity; i++)
        {
            var extra = gear.Duplicate();
            Check(bag.AddItem(extra.ToInventoryItem()) && manager.SubmitEquipment(order,extra,1,bag,out msg),msg);
        }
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

    // 对照用工匠固定为建筑师，避免技能点、经验、制造和采集随机特质干扰基准。
    private static GameCharacter TestArtisan(string id, UnitRace race)
    {
        var c = CharacterRegistry.CreateCraftsman(id, race);
        c.trait = new CharacterTrait(TraitId.建筑师);
        return c;
    }

    // 只估算单个工匠、同阶工具、材料齐全时的生产工时。不以世界发展度决定制造进度。
    private static int TimeToTopRecipe(int minutes, int gatheringMinutes)
    {
        var rng = new System.Random(435);
        double gatheringSeconds = 0;
        GatheringLocationState mine = null;
        var worker = CharacterRegistry.CreateInstance("character_004");
        worker.trait = new CharacterTrait(TraitId.建筑师);
        GrantBases(worker);
        int seconds = 0;
        while (ArtisanGrowth.RecipeRank(worker.level) < 7)
        {
            int rank = ArtisanGrowth.RecipeRank(worker.level);
            int mineRank = ItemRegistry.MaterialTier(rank);
            int duration = EconomyRules.ForgeSeconds(rank);
            seconds += duration;
            int experience = ArtisanGrowth.CraftExperience(rank);
            gatheringSeconds += duration * (double)gatheringMinutes / minutes;
            while (gatheringSeconds >= EconomyRules.MiningSeconds(mineRank))
            {
                if (mine == null || mine.remainingReserve == 0 || mine.Definition.rank != mineRank)
                {
                    foreach (var site in GatheringLocationSystem.Definitions)
                    {
                        if (site.rank != mineRank || site.resourceType != GatheringResourceType.Mineral) continue;
                        mine = GatheringLocationSystem.CreateState(site, GatheringRichness.Normal, rng);
                        break;
                    }
                }
                gatheringSeconds -= EconomyRules.MiningSeconds(mineRank);
                experience += GatheringLocationSystem.CompleteGatheringCycle(mine, rng).reserveConsumed * mine.Definition.EncounterRank;
            }
            worker.AddProductionExperience(experience);
            if (seconds > 100 * 3600) throw new Exception("no artisan level up");
        }
        return seconds;
    }

    private static void Simulate()
    {
        foreach (var (minutes, gathering) in new[] { (24, 0), (16, 8), (24, 8), (32, 8) })
        {
            float hours = TimeToTopRecipe(minutes, gathering) / (60f * minutes);
            Console.WriteLine($"forge {minutes} gather {gathering} min/h T7={hours:0.00}h");
        }
    }

    private static void CollectionChecks()
    {
        var tracker = new BlueprintProficiencyTracker(false);
        var collection = tracker.Collection;
        var one = collection.ForRank(1);
        int[] points = { 3, 3, 4, 4, 5, 5, 6, 6, 7 };
        Check(EquipmentCollection.PointsPerBlueprint == 43 && CraftRelic.MaxTier == 5, "collection constants");
        var keys = new HashSet<(int, string, string)>();
        foreach (var recipe in EquipmentRegistry.Definitions)
            Check(keys.Add((recipe.rank, recipe.category, recipe.displayName)), "duplicate " + recipe.displayName);
        var bow = EquipmentRegistry.Find("hunter_bow_001");
        Check(bow != null && bow.displayName == "猎弓" && EquipmentRegistry.Find("doc_bow_hunter") == null,
            "only one hunter bow definition");
        var gear = bow.CreateInstance();
        gear.definitionId = "doc_bow_hunter";
        var plan = new ItemDefinition { id = "blueprint_doc_bow_hunter", displayName = "旧图纸", type = ItemType.Miscellaneous }.CreateInstance();
        var snapshot = new PlayerTeamSystem.Snapshot
            { bag = new List<InventoryItem> { gear.ToInventoryItem(), plan.ToInventoryItem(3) } };
        var restored = PlayerTeamSystem.Snapshot.Deserialize(snapshot.Serialize()).bag;
        Check(restored[0].equipment.definitionId == bow.id && restored[0].equipment.instanceId == gear.instanceId &&
            restored[1].item.definitionId == EquipmentBlueprintItemRules.GetItemId(bow.id) &&
            restored[1].quantity == 3, "legacy bow and paper");
        {
            var bag = new InventorySystem(1, false);
            var shared = new BlueprintProficiencyTracker(false);
            bag.Receive(restored[1]);
            bag.BindBlueprints(shared);
            bag.BindBlueprints(shared);
            Check(bag.GetItems().Count == 0 && shared.IsUnlocked(bow.id), "migrate paper and learn");
            var loaded = new BlueprintProficiencyTracker(false);
            loaded.Deserialize(shared.Serialize());
            Check(loaded.IsUnlocked(bow.id), "paper progress survives save");
            var convoy = new TradeConvoy { blueprints = new List<MarketGood> {
                new MarketGood { definitionId = GemBlueprintItemRules.GetItemId("gem_1"), quantity = 2 } } };
            convoy.cargo.Add(restored[1]);
            Check(convoy.CargoCount == 2 && !shared.IsUnlocked("gem_1"), "plans in transit");
            convoy.Deliver(bag);
            convoy.Deliver(bag);
            Check(shared.IsUnlocked("gem_1") && shared.IsUnlocked(bow.id) && bag.Used == 0,
                "legacy and new deliveries credited once");
            bag.Dispose();
        }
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

    private static void CraftSkillTiers()
    {
        var page = ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Forging);
        var precision = ProductionSkillTreeRegistry.FindNode(ArtisanGrowth.Precision);
        Check(precision.tree == ProductionSkillTreeType.Processing &&
            ArtisanGrowth.SkillCap(precision.id) == 3, "precision belongs to processing");
        string[] speeds = { ArtisanGrowth.Forging, ArtisanGrowth.Crafting, ArtisanGrowth.Science, ArtisanGrowth.Magic };
        var worker = TestArtisan("skill_tiers", UnitRace.Human);
        worker.productionExperience = ArtisanGrowth.ExperienceForLevel(40);
        worker.Normalize();
        Check(ArtisanGrowth.Points(worker) == 79 && worker.GetSkillLevel(precision.id, SkillType.Production) == 0,
            "precision must not be auto-granted");
        var processor = worker.Copy();
        var processing = ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing)
            .branches.Find(b => b.id == "craftsmanship");
        Check(!ArtisanGrowth.Train(processor, precision.id) && ArtisanGrowth.Points(processor) == 79 &&
            !processor.AddSkill(SkillRegistry.CreateInstance(precision.id)), "precision needs processing");
        var talents = ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing)
            .branches.Find(b => b.id == ArtisanGrowth.Branch);
        var basedOnProcessing=talents.nodes.FindAll(t=>!ArtisanGrowth.IsCapacity(t.id) && t.prerequisiteId==processing.nodes[0].id);
        Check(basedOnProcessing.Count == 6 && talents.nodes.Count == 15, "new workshop talents");
        for (int rank = 1; rank <= 5; ++rank)
        {
            Check(ArtisanGrowth.Train(processor, processing.nodes[rank-1].id), "base processing " + rank);
            int level=(rank+1)/2;
            foreach (var node in basedOnProcessing)
            {
                Check(ArtisanGrowth.Prerequisite(node, level) == processing.nodes[(level-1)*2] &&
                    ArtisanGrowth.UnlockedCap(processor, node.id) == level &&
                    ArtisanGrowth.Train(processor, node.id) == (rank%2==1) && !ArtisanGrowth.Train(processor, node.id),
                    "processing talent gate " + node.id + " " + rank);
            }
            Check(ArtisanGrowth.Points(processor) == 79 - rank - level * 6, "processing points");
        }
        CraftBonusChecks(processor);
        Check(page.branches.FindAll(b=>b.nodes.Count==7 && b.nodes[0].IsBase).Count==4, "four base branches");
        var smith = worker.Copy();
        var forging = page.branches.Find(b => b.id == "forging");
        Check(!ArtisanGrowth.Train(smith, ArtisanGrowth.ForgeCapacity), "requires forging");
        for (int rank = 1; rank <= 5; rank++)
        {
            Check(ArtisanGrowth.Train(smith, forging.nodes[rank - 1].id) &&
                ArtisanGrowth.Train(smith, ArtisanGrowth.ForgeCapacity) &&
                !ArtisanGrowth.Train(smith, ArtisanGrowth.ForgeCapacity) &&
                ArtisanGrowth.CapacityBonus(smith,BlacksmithFunction.Forging) == rank * 50 &&
                ArtisanGrowth.Points(smith) == 79 - rank * 2, "forge capacity rank " + rank);
        }
        foreach (var (branch, skill, station) in new[]
        {
            ("craftsmanship", ArtisanGrowth.ProcessingCapacity, BlacksmithFunction.Processing),
            ("runes", ArtisanGrowth.MagicCapacity, BlacksmithFunction.Enchanting)
        })
        {
            var artisan = worker.Copy();
            var basis = ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing).branches.Find(b => b.id == branch);
            for (int rank = 1; rank <= 5; rank++)
            {
                Check(!ArtisanGrowth.Train(artisan, skill) && ArtisanGrowth.Train(artisan, basis.nodes[rank-1].id)
                    && ArtisanGrowth.Train(artisan, skill) && ArtisanGrowth.CapacityBonus(artisan, station) == 50*rank
                    && ArtisanGrowth.CapacityBonus(artisan, BlacksmithFunction.Forging) == 0, skill + " " + rank);
            }
            Check(!ArtisanGrowth.Train(artisan, skill), "capacity capped " + skill);
        }
        var old=worker.Copy();
        foreach(var key in speeds)
        {
            old.skills.Add(new GameSkill(key, "旧版提速", SkillType.Production, 9));
            for(int i=1;i<=5;i++) old.skills.Add(new GameSkill(key+"_"+i,"旧版提速",SkillType.Production,2));
        }
        old.Normalize();
        old.Normalize();
        Check(!old.skills.Exists(s=>ArtisanGrowth.RetiredSpeed(s.id)) && ArtisanGrowth.Points(old)==79,
            "legacy speed refund once");
        ArtisanPrerequisites();
    }

    private static void CraftBonusChecks(GameCharacter worker)
    {
        foreach (string skill in CraftBonusRules.Skills)
        for (int level = 0; level <= 3; level++)
        {
            int rank = new[] {0,2,3,5}[level];
            int limit = level > 0 && skill == ArtisanGrowth.Mana ? 2 * rank + 1 : rank;
            int[] counts = new int[limit + 1];
            Check(CraftBonusRules.Maximum(skill, level) == limit, "bonus maximum");
            for (int roll = 0; roll < 100; roll++) counts[CraftBonusRules.Roll(skill, level, roll)]++;
            for (int i = 0; i <= limit; i++)
                Check(counts[i] > 0 && counts[i] == CraftBonusRules.Chance(skill, level, i), "probability " + skill);
        }
        var gear = EquipmentRegistry.Find("iron_sword_001").CreateInstance();
        Check(gear.decorationPoints == 0, "no free decoration");
        gear.socketCount = 0;
        var levels = CraftBonusRules.Snapshot(worker);
        CraftBonusRules.Apply(gear, levels, () => 0);
        Check(gear.processingPoints == 0 && gear.socketCount == 0 && gear.magicCapacity == 0 &&
            gear.runeSlotCount == EquipmentProcessingRules.RuneSlots(gear.rank,gear.traits) && gear.decorationPoints == 0, "all missed");
        CraftBonusRules.Apply(gear, levels, () => 99);
        Check(gear.processingPoints == 5 && gear.SocketLevel == 5 && gear.magicCapacity == 11 &&
            gear.magicValue == 0 && gear.runeSlotCount == EquipmentProcessingRules.RuneSlots(gear.rank,gear.traits) && gear.runeSlotUsed == 0 &&
            gear.decorationPoints == 5 && gear.Duplicate().decorationPoints == 5, "max bonuses and copy");
        CraftBonusRules.Apply(gear, levels, () => 99);
        Check(gear.socketCount == 5 && gear.magicCapacity == 20 && gear.runeSlotCount == EquipmentProcessingRules.RuneSlots(gear.rank,gear.traits), "hard limits");
        var saved = new PlayerTeamSystem.Snapshot { bag = new() { gear.ToInventoryItem() } };
        var outputs = new InventorySystem(2, false);
        Check(EquipmentCraftingSystem.StoreOutput(outputs, gear, true, null), "double output stored");
        var copies = outputs.GetItems();
        Check(copies.Count == 2 && copies[0].equipment != copies[1].equipment &&
            copies.TrueForAll(i => i.equipment.decorationPoints == gear.decorationPoints &&
                i.equipment.processingPoints == gear.processingPoints && i.equipment.SocketLevel == 5 &&
                i.equipment.magicCapacity == 20 && i.equipment.runeSlotCount == gear.runeSlotCount), "double output bonuses");
        outputs.Dispose();
        Check(PlayerTeamSystem.Snapshot.Deserialize(saved.Serialize()).bag[0].equipment.decorationPoints ==
            gear.decorationPoints, "decoration point persistence");
        Debug.Log("PASS CraftBonusChecks");
    }

    private static void ArtisanPrerequisites()
    {
        for (int lv = 1; lv <= 25; lv++)
        {
            var worker = TestArtisan("gates", UnitRace.Human);
            worker.AddProductionExperience(ArtisanGrowth.ExperienceForLevel(lv));
            Check(worker.skills.Count == 0 && ArtisanGrowth.Points(worker) == 1 + 2 * (lv-1), "manual learning");
            GrantBases(worker);
            int rank = ArtisanGrowth.RecipeRank(lv);
            int bases = 0;
            foreach (var page in ProductionSkillTreeRegistry.Pages)
            foreach (var branch in page.branches)
            foreach (var node in branch.nodes)
            {
                if (node.IsBase)
                {
                    bases++;
                    Check((worker.GetSkillLevel(node.id, SkillType.Production) > 0) == (node.tier <= rank), node.id);
                }
                if (node.branchId == "equipment_specialization")
                    Check(ArtisanGrowth.UnlockedCap(worker, node.id) == Math.Min(3, Math.Min(lv / 2, 2 * rank)), node.id);
                if (node.tree == ProductionSkillTreeType.Gathering)
                    Check(ArtisanGrowth.UnlockedCap(worker, node.id) == Math.Min(ArtisanGrowth.SkillCap(node.id),
                        lv / (branch.id == ArtisanGrowth.TreasureBranch ? 1 : 2)), node.id);
                if (node.tree == ProductionSkillTreeType.Construction)
                {
                    Check(ArtisanGrowth.UnlockedCap(worker, node.id) == (node.tier <= rank ? 1 : 0), node.id);
                    if (node.tier <= rank) Check(worker.AddSkill(SkillRegistry.CreateInstance(node.id)), "building chain");
                }
            }
            Check(bases == 56, "eight basic branches");
        }
        var master = TestArtisan("master", UnitRace.Human);
        master.AddProductionExperience(ArtisanGrowth.ExperienceForLevel(21));
        for (int tier=1; tier<=5; tier++)
            Check(ArtisanGrowth.Train(master, "production_processing_gem_" + tier), "train gem base " + tier);
        string id = EquipmentSpecializationRules.SkillIdForCategory("剑");
        for (int i=0; i<3; i++) Check(ArtisanGrowth.Train(master, id), "specialization " + i);
        Check(!ArtisanGrowth.Train(master, id) && ArtisanGrowth.Points(master.Copy()) == 33, "specialization cost");
        master.skills.RemoveAll(s => ProductionSkillTreeRegistry.FindNode(s.id)?.tier >= 2);
        Check(ArtisanGrowth.UnlockedCap(master, id) == 2, "requires second tier of any base for the final level");

        var learner = TestArtisan("learner", UnitRace.Elf);
        string first = "production_forging_forging_1", second = "production_forging_forging_2";
        Check(!ArtisanGrowth.Train(learner, second) && ArtisanGrowth.Train(learner, first) &&
            ArtisanGrowth.Points(learner) == 0, "starter point");
        learner.AddProductionExperience(450);
        Check(!ArtisanGrowth.Train(learner, second) && ArtisanGrowth.Points(learner) == 6, "tier 2 needs level 5");
        learner.AddProductionExperience(250);
        Check(ArtisanGrowth.Train(learner, second) && !ArtisanGrowth.Train(learner, second) &&
            !ArtisanGrowth.Train(learner, "production_construction") &&
            !ArtisanGrowth.Train(learner, "production_construction_construction_2") &&
            ArtisanGrowth.Points(learner) == 7, "removed construction skill costs nothing");
        var save = new PlayerTeamSystem.Snapshot();
        save.rosters.Add(new PlayerTeamSystem.Roster { people = new() { learner }, units = new() });
        var restored = PlayerTeamSystem.Snapshot.Deserialize(save.Serialize()).rosters[0].people[0];
        restored.Normalize();
        Check(ArtisanGrowth.Points(restored) == 7 && restored.skills.Count == 2, "manual skill costs on reload");

        var lapidary = TestArtisan("gem", UnitRace.Human);
        lapidary.AddProductionExperience(ArtisanGrowth.ExperienceForLevel(40));
        Check(!ArtisanGrowth.Train(lapidary, ArtisanGrowth.Cutting), "gem prerequisite");
        for (int t = 1; t <= 7; t++)
            Check(ArtisanGrowth.Train(lapidary, "production_processing_gem_" + t), "gem tier " + t);
        for (int tier = 1; tier <= 3; tier++)
        {
            Check(ArtisanGrowth.Train(lapidary, ArtisanGrowth.Cutting) &&
                ArtisanGrowth.Train(lapidary, ArtisanGrowth.Finishing) &&
                GemCraftingSystem.FinishPercent(lapidary) == 30 + tier * 20, "gem talents");
            var raw = ItemRegistry.CreateInstance("raw_gem_1");
            raw.rawGemAttributes = new RawGemAttributes {quality=100,luster=100,pattern=100};
            RawGemRules.Cut(raw,StoneCut.标准切割,(lo,hi)=>lo==0?4+tier*2:hi-1,lapidary);
            Check(raw.rawGemAttributes.quality==120 && raw.rawGemAttributes.luster==120 &&
                raw.rawGemAttributes.pattern==120,"cut bonus");
        }
        Check(!ArtisanGrowth.Train(lapidary,ArtisanGrowth.Finishing) &&
            !ArtisanGrowth.Train(lapidary,ArtisanGrowth.Cutting) && ArtisanGrowth.Points(lapidary)==66,"gem cap");
    }

    private static void GatheringAndLootSkills()
    {
        var pairs = new[]
        {
            (ArtisanGrowth.OreWood, GatheringResourceType.Mineral, GatheringResourceType.Wood),
            (ArtisanGrowth.Hides, GatheringResourceType.Leather, GatheringResourceType.Fur),
            (ArtisanGrowth.BoneBlood, GatheringResourceType.Bone, GatheringResourceType.Blood),
            (ArtisanGrowth.MagicSoul, GatheringResourceType.MagicStone, GatheringResourceType.Soul)
        };
        foreach (var (skill, first, second) in pairs)
        {
            var worker = TestArtisan(skill, UnitRace.Human);
            worker.AddProductionExperience(ArtisanGrowth.ExperienceForLevel(40));
            for (int level = 1; level <= 3; level++)
            {
                Check(ArtisanGrowth.Train(worker, skill), "train " + skill);
                foreach (var site in GatheringLocationSystem.Definitions)
                {
                    int effective = site.resourceType == first || site.resourceType == second ? level : 0;
                    Check(Mathf.Approximately(GatheringLocationSystem.CycleSeconds(site, worker),
                        EconomyRules.MiningSeconds(site.rank)) &&
                        ArtisanGrowth.ExtraPercent(worker, site.resourceType) == new[] { 0,8,16,25 }[effective], "gather pair " + site.id);
                }
            }
            Check(!ArtisanGrowth.Train(worker, skill), "gather cap");
        }
        var team = new PlayerTeam(1, default, default);
        var finder = TestArtisan("salvager", UnitRace.Human);
        finder.AddProductionExperience(ArtisanGrowth.ExperienceForLevel(40));
        team.Characters.Add(finder);
        for (int level = 1; level <= 3; level++)
        {
            int bonus = new[] { 0,8,16,25 }[level];
            Check(ArtisanGrowth.Train(finder, ArtisanGrowth.Salvage) &&
                ArtisanGrowth.LootPercent(team) == 10 * level, "salvage level");
            Check(ArtisanGrowth.Train(finder, ArtisanGrowth.Steward) && ArtisanGrowth.IndustryBonus(finder)==bonus &&
                ArtisanGrowth.Train(finder, ArtisanGrowth.Negotiation) && ArtisanGrowth.NegotiationBonus(finder)==bonus,
                "enterprise level " + level);
        }
        var secondFinder = TestArtisan("second", UnitRace.Elf);
        secondFinder.AddProductionExperience(ArtisanGrowth.ExperienceForLevel(40));
        team.Characters.Add(secondFinder);
        Check(ArtisanGrowth.Train(secondFinder, ArtisanGrowth.Salvage) && !ArtisanGrowth.Train(finder, ArtisanGrowth.Salvage) &&
            ArtisanGrowth.LootPercent(team) == 30 && ArtisanGrowth.ChestChance(10, team) == 10, "independent salvage");
        var gear = EquipmentRegistry.Find("iron_sword_001").CreateInstance();
        var drops = new List<InventoryItem> {
            ItemRegistry.CreateInstance("iron_ore_001").ToInventoryItem(10),
            CitySupply.Pick(ItemType.ProcessingSupply,1,new System.Random(3)).ToInventoryItem(2),
            CitySupply.Pick(ItemType.Decoration,1,new System.Random(4)).ToInventoryItem(1),
            ItemRegistry.CreateInstance(CraftRelic.Get(5).id).ToInventoryItem(),
            TreasureChest.Create(0, ChestSize.Small, 1, new System.Random(1)),
            gear.ToInventoryItem()
        };
        Check(BattleLoot.AddSpoils(drops, null, new LootRolls(0)) == 0, "no salvage outside team");
        Check(BattleLoot.AddSpoils(drops, team, new LootRolls(29)) == 6 && drops.Count == 7 &&
            drops[0].quantity == 13 && drops[1].quantity == 3 && drops[2].quantity == 2 &&
            drops[3].quantity == 1 && drops[4].quantity == 1 && drops[5].quantity == 1 &&
            drops[6].equipment.instanceId != gear.instanceId, "regular loot only");
        Check(BattleLoot.AddSpoils(new List<InventoryItem>{gear.ToInventoryItem()}, team,
            new LootRolls(30)) == 0, "equipment bonus boundary");
        team.Bag.Dispose();
    }

    private static void ProcessingSkills()
    {
        var stations = new[] { BlacksmithFunction.Processing, BlacksmithFunction.Socketing,
            BlacksmithFunction.Enchanting, BlacksmithFunction.Decoration };
        int[] gates = { 0, 700, 2700, 5950, 11500, 18850, 28000 };
        var shop = new BlacksmithWorkshopSystem(false);
        var artisans = new Dictionary<BlacksmithFunction, GameCharacter>();
        var specialists = new Dictionary<BlacksmithFunction, GameCharacter>();
        var bag = new InventorySystem(1, false);
        bag.SetWarehouse();
        var gear = EquipmentRegistry.Find("iron_sword_001").CreateInstance();
        gear.socketCount = 2;
        gear.processingPoints = 3;
        gear.decorationPoints = 1;
        bag.Receive(gear.ToInventoryItem());
        foreach (var station in stations)
        {
            var artisan = TestArtisan("processor_" + station, UnitRace.Human);
            artisans.Add(station, artisan);
            var tech=GlobalTechnology.Station(station);
            if (BlacksmithFunctionRules.Station(station)==station)
            {
                Check(shop.DailyCapacity(station)==100, "initial capacity " + station);
                int firstSlot = 1_000;
                Check(shop.TechnologyTree.Research(tech, ref firstSlot) && firstSlot==0,"capacity research " + station);
            }
            Check(shop.DailyCapacity(station)==220 && shop.AssignWorker(station, artisan, out _), "shared capacity " + station);
        }
        for (int tier = 1; tier <= 7; tier++)
        {
            foreach (var artisan in artisans.Values)
            {
                artisan.AddProductionExperience(gates[tier-1] - artisan.productionExperience);
                GrantBases(artisan);
            }
            for (int rank = 1; rank <= 7; rank++)
            {
                gear.rank = rank;
                foreach (var station in stations)
                    Check(shop.CanProcessEquipment(station, gear, bag, out _) == (rank <= tier),
                        $"{station} skill {tier} vs equipment {rank}");
            }
        }
        foreach (var artisan in artisans.Values)
            Check(ArtisanGrowth.Points(artisan) == 65, "fixture grants preserve points");

        // 只有加工分支达到七阶。其余分支不能借用该技能，也不能提前扣料。
        foreach (var station in stations)
        {
            var specialist = TestArtisan("specialist_" + station, UnitRace.Human);
            specialists.Add(station, specialist);
            specialist.productionExperience = ArtisanGrowth.ExperienceForLevel(33);
            specialist.Normalize();
            specialist.LearnProcessingSkills(7, "craftsmanship");
            Check(shop.ReplaceWorker(station, 0, specialist, out var msg), msg);
            Check(shop.CanProcessEquipment(station, gear, bag, out _) == (station == BlacksmithFunction.Processing),
                "independent skill " + station);
        }
        var gem = GemRegistry.CreateInstance("gem_2", null);
        gem.gemAttributes.quality = 177;
        bag.Receive(gem.ToInventoryItem());
        InventoryItem Stone() => bag.GetItems().Find(i => i.item?.instanceId == gem.instanceId);
        var socket = BlacksmithFunction.Socketing;
        var decorate = BlacksmithFunction.Decoration;
        var enchant = BlacksmithFunction.Enchanting;
        var trim = $"deco_item_{(int)DecorationRace.Human}_4";
        bag.Receive(ItemRegistry.CreateInstance(trim).ToInventoryItem(14));
        Check(!shop.TryEnqueueGemSocket(gear, Stone(), bag, out var reason) && reason.Contains("7阶宝石") &&
            Stone() != null, "target rank gates gem socketing");
        Check(!shop.TryEnqueueDecoration(gear, bag, DecorationRace.Human, out reason) &&
            reason.Contains("7阶装饰") && bag.GetQuantity(trim) == 14, "no decoration charge");
        Check(!shop.TryEnqueue(enchant, gear, bag, EquipmentProcessingOption.Engrave, out reason) &&
            reason.Contains("7阶附魔") && gear.processingPoints == 3, "engraving requires enchant skill");
        foreach (var station in stations)
        {
            int budget = 5_000;
            if(BlacksmithFunctionRules.Station(station)==station)
                Check(shop.TechnologyTree.Research(GlobalTechnology.Station(station), ref budget), "research slot");
            Check(shop.AssignWorker(station, artisans[station], out reason), reason);
        }
        var blueprint = GemRegistry.Find("gem_1");
        float gemDuration = shop.GetGemBlueprintDurationSeconds(blueprint, bag);
        float trimDuration = shop.ProcessingDuration(decorate, gear);
        float socketDuration = shop.ProcessingDuration(socket, gear);
        float engraveDuration = shop.GetProcessingDurationSeconds(gear, bag, EquipmentProcessingOption.Engrave);
        foreach (var artisan in artisans.Values)
            for (int i = 0; i < 3; i++) Check(ArtisanGrowth.Train(artisan, ArtisanGrowth.Precision), "precision");
        Check(Mathf.Approximately(shop.GetGemBlueprintDurationSeconds(blueprint, bag), gemDuration * .75f) &&
            shop.GetProcessingDurationSeconds(gear, bag, EquipmentProcessingOption.Socket) == 7.5f &&
            Mathf.Approximately(shop.GetProcessingDurationSeconds(gear, bag, EquipmentProcessingOption.Engrave), engraveDuration * .75f) &&
            Mathf.Approximately(shop.GetProcessingDurationSeconds(gear, bag, EquipmentProcessingOption.Enchant), engraveDuration * .75f),
            "precision across stations");
        Check(shop.TryEnqueueDecoration(gear, bag, DecorationRace.Human, out reason), reason);
        var job = shop.GetQueue(decorate)[0];
        Check(job.worker == specialists[decorate] && bag.GetQuantity(trim) == 0 && gear.decorationPoints == 1 &&
            Mathf.Approximately(job.durationSeconds, trimDuration * .75f), "qualified decorator");
        Check(shop.TryCancelJob(decorate, job.id, bag, out reason) && gear.decorationPoints == 1, reason);
        specialists[decorate].AddSkill(SkillRegistry.CreateInstance(ArtisanGrowth.Ingenuity, 3));
        Check(shop.TryEnqueueDecoration(gear, bag, DecorationRace.Human, out reason), reason);
        shop.Tick(1000, bag);
        Check(gear.decorationPoints == 0 && gear.processingPoints == 3 && gear.DecorationStyle != null, "decoration charge");
        bag.Receive(ItemRegistry.CreateInstance(trim).ToInventoryItem(14));
        Check(!shop.TryEnqueueDecoration(gear, bag, DecorationRace.Human, out reason) && reason.Contains("装饰点") &&
            bag.GetQuantity(trim) == 14, "zero points blocked before materials");
        gear.socketCount = 1;
        Check(!shop.TryEnqueueGemSocket(gear, Stone(), bag, out reason) && Stone() != null, "gem slots");
        gear.socketCount = 2;
        Check(shop.TryEnqueueGemSocket(gear, Stone(), bag, out reason), reason);
        job = shop.GetQueue(socket)[0];
        Check(job.worker == specialists[socket] && Stone() == null && Mathf.Approximately(job.durationSeconds, socketDuration * .75f), "qualified gem worker");
        Check(shop.TryCancelJob(socket, job.id, bag, out reason) && Stone()?.item.gemAttributes.quality == 177 &&
            gear.GetUsedSocketCount() == 0, "gem refund");
        Check(shop.TryEnqueueGemSocket(gear, Stone(), bag, out reason), reason);
        int originalValue = gear.value;
        shop.Tick(1000f, bag);
        Check(gear.GetUsedSocketCount() == 1 && gear.socketedGems[0].instanceId == gem.instanceId &&
            gear.value == originalValue && gear.processingPoints == 3 && Stone() == null &&
            bag.GetItems().Exists(i => i.equipment == gear),
            "socket gem with original attributes");
        gear.socketCount = 5;
        var another = GemRegistry.CreateInstance("gem_1", null).ToInventoryItem();
        bag.Receive(another);
        Check(!shop.TryEnqueueGemSocket(gear, another, bag, out reason) &&
            gear.socketedGems.Count == 1 && gear.SocketLevel == 5, "only one gem even in max socket");
        Check(!shop.TryEnqueue(BlacksmithFunction.Processing, gear, bag, EquipmentProcessingOption.Socket, out reason)
            && gear.processingPoints == 3 && bag.GetItems().Exists(i => i.equipment == gear), "max socket no charge");
        Check(shop.AssignWorker(BlacksmithFunction.Forging, TestArtisan("salvager", UnitRace.Human), out reason), reason);
        Check(shop.TryRemoveGem(gear, bag, out reason) && Stone() == null, "removal queued");
        var recovery = shop.GetQueue(BlacksmithFunction.Forging).Single();
        shop.FinishDay(bag);
        Check((recovery.salvageDrops.Count == 0 ? Stone() == null : Stone()?.item.gemAttributes.quality == 177) &&
            gear.SocketLevel == 5 && gear.SocketedGem == null && !shop.TryRemoveGem(gear, bag, out _), "remove once");
        if (Stone() == null) bag.Receive(gem.ToInventoryItem()); // 下一步单独测试重新镶嵌。
        Check(shop.TryEnqueueGemSocket(gear, Stone(), bag, out reason), reason);
        shop.Tick(1000, bag);
        Check(gear.SocketedGem?.instanceId == gem.instanceId && gear.GetUsedSocketCount() == 1, "resocket gem");
        var socketTest = EquipmentRegistry.Find("iron_sword_001").CreateInstance();
        socketTest.socketCount = 0;
        socketTest.processingPoints = 1;
        bag.Receive(socketTest.ToInventoryItem());
        Check(!GemCraftingSystem.CanSocketGem(socketTest, another, out _) &&
            shop.TryEnqueue(BlacksmithFunction.Processing, socketTest, bag, EquipmentProcessingOption.Socket, out reason),
            "upgrade socket");
        int initialPoints = socketTest.processingPoints;
        shop.Tick(1000, bag);
        Check(socketTest.processingPoints == initialPoints - 1 && socketTest.SocketLevel <= 1 &&
            socketTest.SocketedGem == null, "socket charge");
        var other = EquipmentRegistry.Find("iron_sword_001").CreateInstance();
        other.rank = 7;
        other.processingPoints = 1;
        bag.Receive(other.ToInventoryItem());
        foreach (var target in new[] { gear, other })
            Check(shop.TryEnqueue(enchant, target, bag, EquipmentProcessingOption.Engrave, out reason), reason);
        shop.Tick(1f, bag);
        var queue = shop.GetQueue(enchant);
        Check(queue[0].elapsedSeconds == 1 && queue[1].elapsedSeconds == 0, "enchanting in queue order");
        shop.FinishDay(bag);
        Check(queue.Count==0 && gear.processingPoints==2 && other.processingPoints==0,"daily engraving");
        bag.Dispose();
    }

    private static void ArtisansAndMaterials()
    {
        var ids = new HashSet<string>();
        var ranks = new int[5];
        foreach (var item in ItemRegistry.Definitions)
        {
            if (!CitySupply.Basic(item.type)) continue;
            Check(item.rank is >= 1 and <= 4 && ids.Add(item.id), "basic material " + item.id);
            ranks[item.rank]++;
        }
        for (int rank = 1; rank <= 4; rank++) Check(ranks[rank] == 10, "ten materials in tier");
        var used = new HashSet<string>();
        var minCost = new int[8];
        var maxCost = new int[8];
        foreach (var recipe in EquipmentRegistry.Definitions)
        {
            var seen = new HashSet<string>();
            int tier = ItemRegistry.MaterialTier(recipe.rank);
            int highest = 0, baseCost = 0;
            foreach (var part in recipe.materialRequirements)
            {
                var def = ItemRegistry.Find(part.id);
                Check(ids.Contains(part.id) && seen.Add(part.id) && def.displayName == part.displayName &&
                    part.amount > 0 && def.rank >= tier - 1, "recipe " + recipe.id + "/" + part.displayName);
                highest = Math.Max(highest, def.rank);
                baseCost += def.value * part.amount;
                used.Add(part.id);
            }
            Check(highest == tier, "recipe tier " + recipe.id);
            Check(baseCost == recipe.value, $"recipe cost {recipe.id}: {baseCost} vs {recipe.value}");
            int rank = recipe.rank;
            if (minCost[rank] == 0 || baseCost < minCost[rank]) minCost[rank] = baseCost;
            maxCost[rank] = Math.Max(maxCost[rank], baseCost);
        }
        for (int rank = 2; rank <= 7; rank++)
            Check(minCost[rank] > maxCost[rank - 1], "overlapping recipe costs at rank " + rank);
        Check(used.SetEquals(ids) && GatheringLocationSystem.Definitions.Count == 32, "material coverage");
        for (int i = 1; i <= 56; i++)
        {
            var mine = GatheringLocationSystem.Find($"gathering_{i:00}");
            Check(mine.rank == ItemRegistry.MaterialTier((i-1)%7+1) && (int)mine.resourceType == (i-1)/7, "legacy mine");
        }
        var worker = TestArtisan("test_worker", UnitRace.Human);
        GrantBases(worker);
        Check(worker.level == 1 && !ArtisanGrowth.Train(worker, ArtisanGrowth.Forging) &&
            !ArtisanGrowth.Train(CharacterRegistry.CreateInstance("character_001"), ArtisanGrowth.Forging), "cannot train");
        int[] gates = { 0, 700, 2700, 5950, 11500, 18850, 28000 };
        for (int r = 1; r <= gates.Length; r++)
        {
            Check(ArtisanGrowth.CraftExperience(r) == 10*r &&
                ArtisanGrowth.RecipeRank(ArtisanGrowth.Level(gates[r-1])) == r &&
                (r == 1 || ArtisanGrowth.RecipeRank(ArtisanGrowth.Level(gates[r-1]-1)) == r-1), "recipe gate " + r);
        }
        worker.AddProductionExperience(99);
        Check(worker.level == 1 && worker.AddProductionExperience(1) && worker.level == 2 &&
            ArtisanGrowth.Points(worker) == 3, "level threshold");
        var team = new PlayerTeam(1, default, default);
        team.Characters.Add(worker);
        Check(ArtisanGrowth.Train(worker, ArtisanGrowth.Treasure) && ArtisanGrowth.ChestChance(8,team) == 8.8 &&
            ArtisanGrowth.ChestChance(10,team) == 11 && AdventureSite.IntermediateChestChance(team) == 16.5, "treasure level one");
        worker.AddProductionExperience(ArtisanGrowth.ExperienceForLevel(40)-100);
        GrantBases(worker);
        Check(worker.level == 40 && worker.productionProfession == "工匠" && ArtisanGrowth.Points(worker) == 78 &&
            worker.GetSkillLevel("production_forging_forging_7", SkillType.Production) > 0, "multi-level");
        foreach (string skill in new[] { ArtisanGrowth.OreWood, ArtisanGrowth.Hides, ArtisanGrowth.Treasure })
        {
            int cap = ArtisanGrowth.SkillCap(skill);
            for (int i = worker.GetSkillLevel(skill, SkillType.Production); i < cap; i++)
                Check(ArtisanGrowth.Train(worker, skill), "train " + skill);
            Check(!ArtisanGrowth.Train(worker, skill), "cap " + skill);
        }
        Check(ArtisanGrowth.Points(worker)==70, "points");
        Check(Mathf.Approximately(GatheringLocationSystem.CycleSeconds(GatheringLocationSystem.Find("gathering_07"), worker),75), "unmodified gathering interval");
        var state = new GatheringLocationState { definitionId = "gathering_07", maxReserve = 400, remainingReserve = 400 };
        var result = GatheringLocationSystem.CompleteGatheringCycle(state, new System.Random(6), worker: worker);
        int value = 0;
        foreach (var drop in result.drops) value += drop.totalValue;
        Check(result.reserveConsumed == 40 && state.remainingReserve == 360 && result.totalQuantity == 50 &&
            value == result.totalValue, "extra yield without reserve consumption");
        team.Characters.Add(worker.Copy());
        Check(ArtisanGrowth.ChestChance(8, team) == 10.4 && ArtisanGrowth.ChestChance(0, team) == 0 &&
            ArtisanGrowth.ChestChance(10, team) == 13 && ArtisanGrowth.ChestChance(35, team) == 45.5 &&
            AdventureSite.IntermediateChestChance(team) == 19.5 && ArtisanGrowth.ChestChance(100, team) == 100,
            "treasure eligibility and no stacking");
        var legacy = TestArtisan("legacy", UnitRace.Human);
        legacy.productionExperience = ArtisanGrowth.ExperienceForLevel(19);
        legacy.skills.Add(new GameSkill("artisan_craft", "巧手", SkillType.Production, 5));
        legacy.skills.Add(SkillRegistry.CreateInstance(ArtisanGrowth.Treasure, 4));
        legacy.skills.Add(new GameSkill("artisan_speed", "疾采", SkillType.Production, 5));
        legacy.skills.Add(new GameSkill("artisan_yield", "丰收", SkillType.Production, 3));
        legacy.skills.Add(SkillRegistry.CreateInstance(ArtisanGrowth.Precision,3));
        legacy.Normalize();
        Check(legacy.level == 19 && ArtisanGrowth.Points(legacy) == 31 &&
            legacy.GetSkillLevel(ArtisanGrowth.Treasure, SkillType.Production) == 3 &&
            legacy.GetSkillLevel("artisan_craft", SkillType.Production) == 0 && !legacy.skills.Exists(sk => sk.id is "artisan_speed" or "artisan_yield"), "old speed points refunded");
        var itemOld = ItemRegistry.CreateInstance("iron_ore_001");
        itemOld.SetQuality(ItemQuality.Perfect);
        itemOld.definitionId = ItemRegistry.GetMaterialId("青铜矿");
        itemOld.displayName = "青铜矿";
        itemOld.rank = 2;
        worker.productionProfessionId = "production_legend";
        worker.productionProfession = "传奇制作师";
        var save = new PlayerTeamSystem.Snapshot { bag = new() { itemOld.ToInventoryItem(23) } };
        save.rosters.Add(new PlayerTeamSystem.Roster { people = new() { worker }, units = new() });
        var restored = PlayerTeamSystem.Snapshot.Deserialize(save.Serialize());
        var stack = restored.bag[0];
        Check(stack.displayName == "铁矿" && stack.item.definitionId == "iron_ore_001" &&
            stack.item.rank == 1 && stack.item.quality == ItemQuality.Perfect && stack.quantity == 23, "legacy stack");
        var person = restored.rosters[0].people[0];
        person.Normalize();
        Check(person.productionProfession == "工匠" && person.level == 40 && ArtisanGrowth.Points(person) == 70 &&
            ArtisanGrowth.ExtraPercent(person, GatheringResourceType.Wood) == 25, "worker save");

        var smith = new BlacksmithWorkshopSystem(false);
        var inventory = new InventorySystem(2, false);
        var d = EquipmentRegistry.Find("iron_sword_001");
        var crafter = TestArtisan("smith", UnitRace.Human);
        crafter.AddProductionExperience(ArtisanGrowth.ExperienceForLevel(40));
        GrantBases(crafter);
        for (int i = 0; i < 3; i++) Check(ArtisanGrowth.Train(crafter, ArtisanGrowth.Precision), "precision");
        const BlacksmithFunction station = BlacksmithFunction.Forging;
        Check(smith.AssignWorker(station, crafter, out var msg), msg);
        smith.BlueprintProficiency.Unlock(d.id);
        foreach (var part in d.materialRequirements)
            EconomyRules.Give(inventory,ItemRegistry.CreateInstance(part.id).ToInventoryItem(50));
        Check(Mathf.Approximately(smith.GetBlueprintDurationSeconds(station,d,inventory), 10), "ordinary duration");
        smith.SetOptions(d.id,new CraftOptions(true,0));
        float duration = smith.GetBlueprintDurationSeconds(station,d,inventory);
        Check(ArtisanGrowth.Train(crafter, ArtisanGrowth.Reinforce), "reinforcement");
        Check(smith.TryEnqueueBlueprint(station,d,inventory,ItemQualityRules.AllMask,false,out msg), msg);
        Check(ArtisanGrowth.Train(crafter, ArtisanGrowth.Reinforce) &&
            smith.GetQueue(station)[0].bonusLevels[0] == 1, "bonus snapshot at enqueue");
        Check(Mathf.Approximately(duration, 20*.75f) && duration == smith.GetQueue(station)[0].durationSeconds,
            "precise duration matches preview");
        int gained = 0;
        smith.CraftExperience = (who, xp) => { Check(who == crafter, "actual worker"); gained += xp; };
        smith.Tick(100, inventory);
        Check(gained == 10, "one award per completed blueprint");
    }

    private static void CraftModifiers()
    {
        Check(ItemQualityRules.Qualities.Count == 3, "three material grades");
        int starter=0, paired=0;
        foreach (var gear in EquipmentRegistry.Definitions)
        {
            if (gear.rank>3) continue;
            var ids=new HashSet<string>();
            int value=0;
            foreach(var part in gear.materialRequirements)
            {
                var mat=ItemRegistry.Find(part.id);
                Check(mat!=null && part.amount>0 && mat.rank<=ItemRegistry.MaterialTier(gear.rank) &&
                    ids.Add(part.id), "distinct known ingredients "+gear.id);
                value+=part.amount*mat.value;
            }
            Check(ids.Count>0 && ids.Count<=Math.Max(2,gear.rank),"low tier material limit "+gear.id);
            if(gear.rank!=1) continue;
            starter++;
            if(ids.Count==2) paired++;
            Check(value==gear.value,"starter recipe cost "+gear.id);
        }
        Check(starter>0 && Math.Abs(paired/(double)starter-.20)<.02,"roughly one fifth paired starter recipes");
        var ore = ItemRegistry.CreateInstance("iron_ore_001");
        var grades = new[] {ItemQuality.Normal, ItemQuality.Fine, ItemQuality.Perfect};
        var batch = new List<InventoryItem>();
        for (int i = 0; i < grades.Length; i++)
        {
            var part = ItemRegistry.CreateInstance(ore.definitionId);
            part.SetQuality(grades[i]);
            batch.Add(part.ToInventoryItem(i+1));
            Check(EquipmentCraftQualityRules.CalculateMaterialScore(new[] {batch[i]}) == i, "material score " + i);
        }
        Check(Mathf.Approximately(EquipmentCraftQualityRules.CalculateMaterialScore(batch), 8f/6f), "weighted materials");
        float[,] expectedRelics={
            {1,.75f,.5f,.25f,0,0,0},
            {1.5f,1.25f,1,.75f,.5f,.25f,0},
            {1.5f,1.5f,1.5f,1.25f,1,.75f,.5f},
            {1.5f,1.5f,1.5f,1.5f,1.5f,1.25f,1},
            {1.5f,1.5f,1.5f,1.5f,1.5f,1.5f,1.5f}
        };
        Check(CraftRelic.MaxTier==5 && CraftRelic.Get(6)==null && CraftRelic.Score(6,1)==0,"retired tier");
        for (int gearRank=1;gearRank<=7;gearRank++)
        {
            for (int level=0;level<=4;level++)
                Check(EquipmentSpecializationRules.CalculateScore(level,gearRank)==Math.Min(3,level)*.5f, "specialization independent of rank");
            for (int tier=1;tier<=CraftRelic.MaxTier;tier++)
                Check(CraftRelic.Score(tier,gearRank)==expectedRelics[tier-1,gearRank-1], "relic by rank and tier");
        }
        Check(CraftRelic.Score(0,1)==0 && EquipmentCraftQualityRules.GetEffectiveProbabilities(10,2,1)[8]>0 &&
            EquipmentCraftQualityRules.GetEffectiveProbabilities(10,1.99f,1)[8]==0 &&
            EquipmentCraftQualityRules.GetEffectiveProbabilities(10,2,.75f)[8]==0, "holy requires perfect materials and full mastery");
        var smith = new BlacksmithWorkshopSystem(false);
        var bag = new InventorySystem(3, false);
        var tracker = smith.BlueprintProficiency;
        var recipe = EquipmentRegistry.Find("iron_sword_001");
        const BlacksmithFunction station = BlacksmithFunction.Forging;
        var worker = CharacterRegistry.CreateInstance("character_004");
        worker.trait = new CharacterTrait(TraitId.建筑师);
        GrantBases(worker);
        Check(smith.AssignWorker(station, worker, out var msg), msg);
        tracker.Unlock(recipe.id);
        foreach (var part in recipe.materialRequirements)
        {
            var item = ItemRegistry.CreateInstance(part.id);
            item.SetQuality(ItemQuality.Perfect);
            EconomyRules.Give(bag, item.ToInventoryItem(72));
        }
        EquipmentCraftQualityPreview Preview()
        {
            Check(smith.TryGetBlueprintQualityPreview(station, recipe, bag,
                ItemQualityRules.Bit(ItemQuality.Perfect), true, out var preview, out var reason), reason);
            return preview;
        }
        float start = Preview().totalScore;
        worker.AddProductionExperience(ArtisanGrowth.ExperienceForLevel(40));
        GrantBases(worker);
        Check(Preview().totalScore == start, "exceeding manufacture requirements has no bonus");
        worker.AddSkill(SkillRegistry.CreateInstance(EquipmentSpecializationRules.SkillIdForCategory("弓"),10));
        Check(Preview().totalScore == start, "wrong specialization");
        worker.AddSkill(SkillRegistry.CreateInstance(EquipmentSpecializationRules.SkillIdForCategory("剑"),10));
        Check(Preview().specializationScore == 1.5f, "matching specialization");
        for (int i = 0; i < 100; i++) tracker.RegisterCraft(recipe.id, EquipmentQuality.Qualified);
        Check(tracker.IsUnlocked(recipe.id), "upgrades need no duplicate");
        EconomyRules.Give(bag, ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId).ToInventoryItem(40));
        for (int i=1; i<=3; i++)
        {
            Check(tracker.TryUpgrade(recipe.id, BlueprintTrack.Quality, i, bag), "quality upgrade");
            Check(tracker.TryUpgrade(recipe.id, BlueprintTrack.Commerce, i, bag), "commerce upgrade");
            if (i<3) Check(tracker.TryUpgrade(recipe.id, BlueprintTrack.Material, i, bag), "materials");
        }
        var rank = tracker.Collection.ForRank(recipe.rank);
        Check(Mathf.Approximately(Preview().totalScore, 5 + rank.ScoreBonus) &&
            Preview().probabilities[8] == 0, "base with collection");
        var exact = new CraftOptions(true, 0);
        Check(exact.RequiredAmount(tracker.GetUpgrades(recipe.id), 4) == 6, "add material modifiers then round up");
        smith.SetOptions(recipe.id, exact);
        Check(Mathf.Approximately(Preview().totalScore, 6 + rank.ScoreBonus) &&
            Preview().probabilities[8] == 0, "precision plus first collection points");
        string legacySave = new PlayerTeamSystem.Snapshot().Serialize()
            .Replace("\"blessing\":null", "\"blessing\":{\"enabled\":false,\"remaining\":0}");
        var legacy = PlayerTeamSystem.Snapshot.Deserialize(legacySave).blessing;
        Check(legacy.Charge == 0 && !legacy.Active && legacy.ForgeBonus == 1f, "legacy save starts with basic forge");
        var migrated = PlayerTeamSystem.Snapshot.Deserialize(legacySave.Replace("\"enabled\":false", "\"charge\":72")).blessing;
        Check(migrated.Charge == 72 && migrated.ChargeFor(BlessingKind.Battle) == 0
            && migrated.ChargeFor(BlessingKind.Abundance) == 0 && migrated.ChargeFor(BlessingKind.Luck) == 0,
            "legacy charge belongs to forge");
        var blessing = smith.Blessing;
        var divineTech = new GlobalTechnology();
        blessing.BindTechnology(divineTech);
        blessing.AddCharge(-1);
        Check(blessing.Charge == 0 && !blessing.TryActivate(), "empty blessing");
        blessing.AddCharge(99);
        Check(!blessing.TryActivate() && blessing.Charge == 99 && !blessing.Active, "insufficient charge");
        var charging = new PlayerTeamSystem.Snapshot { blessing = blessing };
        Check(PlayerTeamSystem.Snapshot.Deserialize(charging.Serialize()).blessing.Charge == 99, "charge saved");
        blessing.AddCharge(int.MaxValue);
        Check(blessing.Charge == 100 && blessing.CanActivate && !blessing.Active &&
            Mathf.Approximately(Preview().totalScore, 6 + rank.ScoreBonus), "full charge waits for activation");
        for (int tier=1; tier<=4; tier++)
        {
            float chance = EquipmentCraftQualityRules.GetEffectiveProbabilities(
                7f + 0.25f*tier, 2, 1, true)[8];
            Check(Mathf.Approximately(chance, 0.075f*tier), "fractional holy chance");
        }
        Check(blessing.TryActivate() && blessing.Charge == 0 && blessing.Available == 5 &&
            !blessing.TryActivate() && Mathf.Approximately(Preview().totalScore, 7f + rank.ScoreBonus), "activate blessing");
        Check(smith.TryEnqueueBlueprint(station, recipe, bag, ItemQualityRules.AllMask, false, out msg), msg);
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
            locked.qualityScore < 7.5f, "collection cannot change a queued craft");
        Check(smith.TryCancelJob(station, locked.id, bag, out msg), msg);
        Check(Preview().totalScore == 7.5f, "collection applies to other blueprints at same rank");
        for (int i=0; i<6; i++)
        {
            Check(smith.TryEnqueueBlueprint(station, recipe, bag, ItemQualityRules.AllMask, false, out msg), msg);
            var queued = smith.GetQueue(station)[i];
            Check(queued.blessed == (i < 5) && queued.qualityScore == (i < 5 ? 7.5f : 6.5f),
                "only first five jobs blessed");
        }
        Check(blessing.Reserved == 5 && blessing.Available == 0 && Preview().totalScore == 6.5f, "cannot overbook");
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
                merchant.Quote(sample) == 0, "relic race, type and trade value");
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
            Check(!smith.TryEnqueueBlueprint(station, recipe, bag, ItemQualityRules.AllMask, false, out msg) &&
                blessing.Available == 5 && bag.GetQuantity("iron_ore_001") == 72, "missing relic");
            EconomyRules.Give(bag, sample);
            var preview = Preview();
            float bonus = i==1 ? 1f : 1.5f;
            Check(preview.totalScore == 7.5f+bonus && preview.materialScore == 2 && preview.relicBonus == bonus, "relic score");
            if (i==CraftRelic.MaxTier) Check(Mathf.Approximately(preview.probabilities[8], .8f), "basic forge holy chance");
            Check(smith.CanEnqueueBlueprint(station, recipe, bag, ItemQualityRules.AllMask,
                out int count, out msg) && count == 1, "stock limited by relic");
            Check(smith.TryEnqueueBlueprint(station, recipe, bag, ItemQualityRules.Bit(ItemQuality.Perfect),
                true, out msg), msg);
            var job = smith.GetQueue(station)[0];
            Check(job.durationSeconds == 16 && job.qualityScore == preview.totalScore &&
                job.blessed && job.options.relic == relic && smith.OptionsFor(recipe.id).relicTier == 0,
                "queue matches preview");
            Check(bag.GetQuantity("iron_ore_001") == 63 && bag.GetQuantity(relic.id) == 0 &&
                blessing.Available == 4 && Preview().totalScore == 7.5f, "precision, reserved");
            var save = new PlayerTeamSystem.Snapshot { blessing = smith.Blessing };
            var restored = PlayerTeamSystem.Snapshot.Deserialize(save.Serialize()).blessing;
            Check(restored.Available == 5 && restored.Active && blessing.Available == 4, "released on load");
            Check(smith.TryEnqueueBlueprint(station, recipe, bag, ItemQualityRules.AllMask, false, out msg) &&
                smith.GetQueue(station)[1].blessed && blessing.Available == 3, "second reservation");
            Check(smith.TryCancelJob(station, smith.GetQueue(station)[1].id, bag, out msg), msg);
            if (variant > 0)
                Check(bag.GetQuantity(CraftRelic.Id(i)) == 1, "preserve other relics in the same tier");
            if (i < CraftRelic.MaxTier || variant < CraftRelic.VariantsPerTier - 1)
            {
                Check(smith.TryCancelJob(station, job.id, bag, out msg) && blessing.Available == 5 &&
                    bag.GetQuantity("iron_ore_001") == 72 && bag.GetQuantity(relic.id) == 1,
                    "refund materials and relic and blessing");
            }
            else
            {
                int budget = 70_000;
                Check(divineTech.Research(Technology.ForgeQuality, ref budget) && blessing.ForgeBonus == 1.5f &&
                    divineTech.Research(Technology.ForgeQuality, ref budget) &&
                    !divineTech.Research(Technology.ForgeQuality, ref budget) &&
                    blessing.ForgeBonus == 2f && blessing.Available == 4 && job.qualityScore == 9f,
                    "upgrade leaves queued score and reservations unchanged");
                Check(smith.TryCancelJob(station, job.id, bag, out msg), msg);
                smith.SetOptions(recipe.id, new CraftOptions(true, relic));
                var upgraded = Preview();
                Check(upgraded.blessingBonus == 2f && upgraded.totalScore == 10f &&
                    Mathf.Approximately(upgraded.probabilities[8], 1.5f), "upgraded forge reaches score ten");
                Check(smith.TryEnqueueBlueprint(station, recipe, bag, ItemQualityRules.AllMask, false, out msg), msg);
                var upgradedJob = smith.GetQueue(station)[0];
                smith.SetOptions(recipe.id, default);
                Check(blessing.Charge == 0, "no charge on queue or cancel");
                smith.Tick(41,bag);
                Check(blessing.Charge == 0, "blessed craft pauses forge charge");
                Check(smith.GetQueue(station).Count == 0 && bag.GetQuantity(relic.id) == 0 &&
                    blessing.Available == 4 && blessing.Reserved == 0 && upgradedJob.qualityScore == 10f,
                    "finalize upgraded task");
                Check(tracker.Collection.Total(recipe.id) == 100 + (upgradedJob.doubleOutput ? 2 : 1),
                    "queue records only stored output, never cancelled jobs");
            }
        }
        blessing.AddCharge(100);
        Check(!blessing.TryActivate() && blessing.Charge == 0, "no recharge during active batch");
        var resumed = PlayerTeamSystem.Snapshot.Deserialize(charging.Serialize()).blessing;
        resumed.BindTechnology(divineTech);
        Check(resumed.ForgeBonus == 2 && resumed.Charge == 0 && resumed.Available == 4 && !resumed.CanActivate, "charge and uses saved independently");
        Check(EquipmentCraftingSystem.TryCraft(recipe.id, bag, worker, tracker, out _, out msg,
            new CraftOptions(true, 3), smith.Blessing), msg);
        Check(bag.GetQuantity(CraftRelic.Id(3)) == 0 && bag.GetQuantity("iron_ore_001") == 54 &&
            blessing.Available == 3 && msg.Contains(EquipmentCraftQualityRules.FormatScore(10f)), "upgraded direct craft");
        for (int i=2; i>=0; i--)
            Check(EquipmentCraftingSystem.TryCraft(recipe.id, bag, worker, tracker, out _, out msg,
                default, blessing) && blessing.Available == i, "blessing exhaustion");
        Check(!blessing.Active && blessing.Charge == 0, "last blessed craft cannot recharge");
        blessing.RecordCraft(EquipmentQuality.Excellent, 100);
        Check(blessing.CanActivate && !blessing.Active, "next charge ready, activation manual");
        Check(Preview().totalScore == 5.5f, "only permanent bonus");
        Check(tracker.Collection.Total(recipe.id) == 100 + bag.GetItems().FindAll(e =>
            e.equipment?.definitionId == recipe.id).Count, "test page counts all actual outputs");
    }

    private static void TemporaryHealthAndSpeed()
    {
        using var left = new GameWarband("left", "L");
        using var right = new GameWarband("right", "R");
        var unit = Militia(100);
        unit.shield = 2;
        left.AddUnit(unit, 3, 3);
        left.AddUnit(Militia(50));
        right.AddUnit(Militia(50));
        using var battle = new BattleSystem(left, right, new BattleRules { roundEndMoraleLoss = 0 }, 21);
        battle.Start();
        var target = battle.Actors[0];
        var healer = battle.Actors[1];
        var attacker = battle.Actors[2];
        attacker.criticalChance = 0;
        var skill = new GameSkill("chip", "测试", SkillType.Combat) { damageCoefficient = 0.01f };
        var hit = new BattleSkillContext(battle, attacker, skill, BattleSkillTriggerTiming.ActionStart);
        void Damage(int amount)
        {
            for (int i = 0; i < amount; i++) Check(hit.DealSkillDamage(target) == 1, "one point");
        }
        Check(target.shield == 6 && target.maxHealth == 30 && target.RecoveryLimit == 30, "shield per soldier");
        Damage(2);
        Check(target.shield == 4 && target.health == 30 && target.RecoverableHealth == 0, "shield first");
        Damage(9);
        Check(target.RemainingStackCount == 3 && target.health == 21 && target.shield == 4, "first soldier alive");
        Damage(1);
        Check(target.RemainingStackCount == 2 && target.WoundedCount == 1 && target.shield == 4, "12 damage downs one");
        Check(battle.Heal(healer, target, 1) == 1 && target.WoundedCount == 0 && target.shield == 4, "no new shield");
        Damage(1);
        Check(target.WoundedCount == 1 && target.shield == 4, "revived soldier has no shield");
        Damage(13);
        Check(target.RemainingStackCount == 1 && target.shield == 1 && target.health == 10, "shield carries across hits");
        Check(battle.Heal(healer, target, 100) == 20 && target.shield == 1, "restore health only");
        Damage(15);
        Check(battle.Heal(healer, target, 100) == 9 && target.RecoveredHealth == 30 &&
            target.RecoverableHealth == 0 && target.shield == 1, "shared allowance exhausted");
        foreach (var actor in battle.Actors)
        {
            actor.attackCount = 0;
            actor.speed = 20;
        }
        var speeds = new HashSet<int>();
        int previous = 25, actions = 0;
        battle.EventRaised += e =>
        {
            if (e.type != BattleEventType.ActionStarted || e.phase != BattlePhase.ActionStart) return;
            int roll = battle.CurrentActor.RoundSpeed;
            Check(roll >= 15 && roll <= previous, "speed bounds and order");
            previous = roll;
            speeds.Add(roll);
            actions++;
        };
        for (int i = 0; i < 30; i++)
        {
            previous = 25;
            Check(battle.ExecuteRound(), "speed round");
        }
        Check(actions == 90 && speeds.Count > 5 && target.speed == 20, "fresh initiative without stat drift");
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
                Check(target.RecoveredHealth == 30 && battle.Heal(battle.Actors[0],target,1) == 0 &&
                    target.WoundedCount == 3 && target.DeadCount == 0, "revival consumes battle allowance");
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
        var weak = new AdventureSite(SiteKind.Dungeon, 1, 73, () => 1);
        var strong = new AdventureSite(SiteKind.Dungeon, 1, 73, () => 7);
        Check(weak.DungeonRank == 1 && strong.DungeonRank == 7, "dungeon loot tier");
        Check(weak.stages.Count == strong.stages.Count, "same seed depth");
        for (int i = 0; i < weak.stages.Count; i++)
            Check(weak.stages[i].guardPercent == strong.stages[i].guardPercent &&
                weak.stages[i].guards[0].attackPower == strong.stages[i].guards[0].attackPower,
                "loot progress does not change blackforge difficulty");
        var old = new PlayerTeamSystem.Snapshot { campaign = p }.Serialize()
            .Replace("\"blessing\":null", "\"holyTrials\":{\"attempts\":5,\"completed\":false}");
        Check(PlayerTeamSystem.Snapshot.Deserialize(old).blessing == null, "ignore old trials");
    }

    private static void FormationBalance()
    {
        Check(BattleSystem.ComputeBaseDamage(20, 20, 1) == 20 &&
            BattleSystem.ComputeBaseDamage(200, 20, 10) == 200 &&
            BattleSystem.ComputeBaseDamage(100, 20, 5) == 100, "single defense applies per soldier");
        Check(BattleSystem.ComputeBaseDamage(100, 0, 5) == 200 &&
            BattleSystem.ComputeBaseDamage(20, 5, 0) == 0, "damage boundaries");
        var veteran = UnitRegistry.CreateInstance("human_pikeman");
        veteran.maxFormationCount = 20;
        veteran.formationCount = 18;
        veteran.injuredCount = 2;
        veteran.attackEfficiency = 1;
        UnitRegistry.RestoreEquipmentRules(veteran);
        Check(veteran.TotalUnitCount == 20 && veteran.maxFormationCount == 20 &&
            veteran.attackEfficiency == 95, "legacy soldiers retained and dual-skill penalty applied");
        veteran.formationCount = 12;
        veteran.Normalize();
        Check(veteran.maxFormationCount == 16, "reinforce to current limit");
        int score = veteran.EstimateFormationPower(12);
        Check(score > veteran.EstimateFormationPower(6) &&
            veteran.EstimateFormationPower(0) == 0, "only active soldiers count");
        veteran.attackEfficiency += 30;
        Check(veteran.EstimateFormationPower(12) > score, "efficiency changes power");
        foreach (var race in new[] { UnitRace.Human, UnitRace.Elf, UnitRace.Dwarf })
        {
            int[] count = new int[8], power = new int[8];
            foreach (var unit in UnitRegistry.Units)
            {
                if (unit.race != race) continue;
                count[unit.rank]++;
                power[unit.rank] += unit.EstimateFormationPower(unit.maxFormationCount);
            }
            for (int tier = 1; tier <= 7; tier++)
                Check(count[tier] == 3 && power[tier] > power[tier - 1],
                    $"full strength {race} tier {tier}");
        }
    }

    private static void IndependentTeamResearch()
    {
        var system = new PlayerTeamSystem(default, default, new CharacterPartySystem(null), new PartySystem(false));
        var tree = system.TechnologyTree;
        var city = new WorldLocation { type = WorldLocationType.City, name = "home" };
        int gold = 100_000;
        var a = system.FirstTeam;
        system.SetBaseCity(city, default);
        Check(!tree.Research(Technology.Combat, ref gold) && !tree.Research(Technology.Heroes, ref gold, system.Base)
            && gold == 100_000, "capacity requires a field team");
        Check(tree.Research(Technology.Combat, ref gold, a) && tree.Research(Technology.Heroes, ref gold, a) &&
            tree.Research(Technology.Craftsmen, ref gold, a) && tree.Research(Technology.Teams, ref gold) &&
            gold == 79_500, "team one and global unlock");
        var b = system.CreateTeam(a);
        Check(b != null && a.CombatCapacity == 8 && a.HeroCapacity == 2 && a.CraftsmanCapacity == 2 &&
            b.CombatCapacity == 5 && b.HeroCapacity == 1 && b.CraftsmanCapacity == 1 &&
            tree.ResearchCost(Technology.Combat, b) == 4_500 && tree.ResearchCost(Technology.Combat, a) == 9_000,
            "new team begins at base capacity with independent prices");
        for (int i = 0; i < 5; i++) system.Recruit(b, Militia(50));
        var overflow = Militia(50);
        Check(system.Recruit(b, overflow) == system.Base && !system.Transfer(system.Base, b, null, overflow, out _) &&
            system.Transfer(system.Base, a, null, overflow, out _), "transfers use destination capacity");
        var camp = new AdventureSite(SiteKind.MercenaryCamp, 0, 23);
        var offer = camp.recruits[0];
        int before = gold;
        Check(!camp.Hire(offer, 0, b, ref gold, out _) && gold == before &&
            camp.Hire(offer, 0, a, ref gold, out _), "field hiring uses the visiting team");
        Check(tree.Research(Technology.Heroes, ref gold, b) && tree.Research(Technology.Heroes, ref gold, b)
            && a.HeroCapacity == 2 && b.HeroCapacity == 3, "upgrading second team leaves first intact");
        var save = PlayerTeamSystem.Snapshot.Deserialize(system.Capture(1,gold).Serialize());
        Check(system.Restore(save, _ => Vector2.zero) && system.FirstTeam.CombatCapacity == 8 &&
            system.FirstTeam.CraftsmanCapacity == 2 && system.FirstTeam.HeroCapacity == 2 &&
            system.Teams[2].HeroCapacity == 3 && system.Teams[2].CombatCapacity == 5 &&
            system.Teams[2].CraftsmanCapacity == 1 && system.Teams[2].CombatCount == 5,
            "independent roster capacities survive restore");
        foreach (var row in save.rosters) row.combat = row.heroes = row.craftsmen = 0;
        save.technology[(int)Technology.Combat] = 14;
        save.technology[(int)Technology.Heroes] = 2;
        save.technology[(int)Technology.Craftsmen] = 3;
        Check(system.Restore(save, _ => Vector2.zero) && system.FirstTeam.CombatCapacity == 14 &&
            system.Teams[2].CombatCapacity == 14 && system.Teams[2].HeroCapacity == 2 && system.Teams[2].CraftsmanCapacity == 3,
            "shared legacy capacities migrate to each existing roster");
        foreach (var team in system.Teams) team.Bag?.Dispose();
    }

    public static void TechnologyChecks()
    {
        IndependentTeamResearch();
        void CheckPrices(Technology tech, params int[] prices)
        {
            var research = new GlobalTechnology();
            PlayerTeam target = GlobalTechnology.IsTeamCapacity(tech) ? new PlayerTeam(1, default, default) : null;
            int start = research.Level(tech, target);
            int step = tech == Technology.Combat ? 3 : 1;
            for (int i = 0; i < prices.Length; i++)
            {
                int price = prices[i];
                int funds = price - 1;
                Check(research.ResearchCost(tech, target) == price && !research.Research(tech, ref funds, target)
                    && funds == price - 1 && research.Level(tech, target) == start + step * i, $"insufficient funds {tech} step {i}");
                funds++;
                Check(research.ResearchGain(tech, target) == step && research.Research(tech, ref funds, target) &&
                    funds == 0 && research.Level(tech, target) == start + step * (i + 1),
                    $"exact price {tech} step {i}");
            }
            int extra = 200_000;
            Check(research.Level(tech, target) == GlobalTechnology.Limit(tech) && research.ResearchCost(tech, target) == 0 &&
                !research.Research(tech, ref extra, target) && extra == 200_000, $"maxed {tech}");
            target?.Bag.Dispose();
        }
        CheckPrices(Technology.Teams, 1_000, 5_000, 10_000);
        CheckPrices(Technology.Combat, 4_500, 9_000, 15_000, 22_000, 30_000);
        foreach (int oldCapacity in new[] { 18, 19 })
        {
            var legacy = new GlobalTechnology();
            var target = new PlayerTeam(1, default, default);
            target.CombatCapacity = GlobalTechnology.LoadCapacity(Technology.Combat, 0, new PlayerTeamSystem.Snapshot { combat = oldCapacity });
            int funds = oldCapacity == 18 ? 21_000 : 11_000;
            Check(legacy.ResearchGain(Technology.Combat, target) == 20 - oldCapacity &&
                legacy.Research(Technology.Combat, ref funds, target) && target.CombatCapacity == 20 &&
                funds == 0 && legacy.ResearchGain(Technology.Combat, target) == 0, "legacy capacity " + oldCapacity);
            target.Bag.Dispose();
        }
        CheckPrices(Technology.Heroes, 10_000, 30_000);
        CheckPrices(Technology.Craftsmen, 5_000, 15_000);
        CheckPrices(Technology.Counter, 5_000, 10_000, 20_000, 40_000, 80_000);
        CheckPrices(Technology.Forging, 1_000, 5_000, 20_000, 50_000);
        CheckPrices(Technology.Crafting, 1_000, 5_000, 20_000, 50_000);
        foreach (var tech in new[] { Technology.Processing, Technology.Socketing, Technology.Enchanting, Technology.Decoration })
            CheckPrices(tech, 1_000, 5_000, 20_000, 50_000);
        for (int i = 0; i < GlobalTechnology.DivineCount; i++)
            CheckPrices(Technology.ForgeQuality + i, 20_000, 50_000);

        var party = new PlayerTeamSystem(Vector2Int.zero, Vector2.zero, new CharacterPartySystem(), new PartySystem(false));
        var tree = party.TechnologyTree;
        var smith = new BlacksmithWorkshopSystem(false, tree);
        var bag = new InventorySystem(1, false);
        bag.SetWarehouse();
        bag.EnableBlacksmithCounter(tree);
        var recipe = EquipmentRegistry.Find("iron_sword_001");
        const BlacksmithFunction forge = BlacksmithFunction.Forging;
        smith.BlueprintProficiency.Unlock(recipe.id);
        int cash = 0;
        Check(!tree.Research(Technology.Forging, ref cash) && cash == 0 && smith.GetUnlockedWorkerSlots(forge) == 1, "locked");
        cash = 300_000;
        Check(tree.Research(Technology.Teams, ref cash) && party.TeamCapacity == 2 && cash == 299_000, "team research");
        for (int i = 0; i < 6; i++) bag.Receive(recipe.CreateInstance().ToInventoryItem());

        for (int i = 1; i <= 6; i++)
        {
            Check(bag.Counter.OpenSlots == i, "counter capacity " + i);
            if (i < 6) Check(tree.Research(Technology.Counter, ref cash), "counter research");
        }
        var people = new List<GameCharacter>();
        foreach (var team in party.Teams)
            foreach (var person in team.Characters.Members)
                if (person.CanWork) people.Add(person);
        smith.BindArtisan(people[0]);
        people[0].trait = new CharacterTrait(TraitId.建筑师);
        people[0].AddProductionExperience(ArtisanGrowth.ExperienceForLevel(40));
        GrantBases(people[0]);
        string spec = EquipmentSpecializationRules.SkillIdForCategory(recipe.category);
        people[0].skills.Add(SkillRegistry.CreateInstance(spec, 6));
        for (int i=1;i<=4;i++)
            Check(tree.Research(Technology.Forging, ref cash) && smith.DailyCapacity(forge)==100+120*i,"capacity research");
        int prior=cash;
        Check(!tree.Research(Technology.Forging, ref cash) && !tree.Research(Technology.Counter, ref cash)
            && cash==prior && smith.DailyCapacity(BlacksmithFunction.Crafting)==580 &&
            smith.DailyCapacity(BlacksmithFunction.Processing)==100,"cap and shared forge research");
        foreach (var part in recipe.materialRequirements) bag.Receive(ItemRegistry.CreateInstance(part.id).ToInventoryItem(100));
        var winners = new HashSet<GameCharacter>();
        smith.CraftExperience = (person, xp) => winners.Add(person);
        var ore = recipe.materialRequirements[0];
        var spare = new InventorySystem(1, false);
        foreach (var part in recipe.materialRequirements)
            spare.Receive(ItemRegistry.CreateInstance(part.id).ToInventoryItem(4 * part.amount));
        int priorOre = spare.GetQuantity(ore.id);
        Check(smith.TryEnqueueBlueprint(forge, recipe, spare, ItemQualityRules.AllMask, false, out _, 5)
            && smith.GetQueue(forge).Count == 4 && spare.GetQuantity(ore.id) == 0, "partial batch of four");
        foreach (var job in new List<BlacksmithJob>(smith.GetQueue(forge)))
            Check(smith.TryCancelJob(forge, job.id, spare, out _), "partial cancel");
        Check(spare.GetQuantity(ore.id)==priorOre, "refund four");
        Check(smith.TryEnqueueBlueprint(forge,recipe,spare,ItemQualityRules.AllMask,false,out _,10)
            && smith.GetQueue(forge).Count==4,"partial ten");
        spare.WarehouseSize=()=>1;
        spare.SetWarehouse();
        smith.ExecuteQueue(forge,spare);
        var blocked=smith.GetQueue(forge);
        Check(blocked.Count==3 && blocked[0].Progress==1 && spare.Used==1,"full warehouse holds results");
        var waiting=blocked[0].equipment;
        float spent=smith.forgeSpent;
        smith.CollectFinished(spare);
        Check(blocked[0].equipment==waiting && !smith.TryCancelJob(forge,blocked[0].id,spare,out _),"no reroll");
        spare.WarehouseSize=()=>4;
        smith.CollectFinished(spare);
        Check(blocked.Count==2 && smith.forgeSpent==spent,"storage retry cannot spend points");
        smith.ExecuteQueue(forge,spare);
        Check(blocked.Count==0 && spare.Used==4 && smith.forgeSpent>spent && smith.forgeSpent<=smith.DailyCapacity(forge), "resume FIFO with unused capacity");
        smith.FinishDay(spare);
        Check(blocked.Count==0 && spare.Used==4 && spare.GetItems().Exists(i=>i.equipment==waiting),"room resumes once");
        winners.Clear();
        spare.Dispose();
        int held = bag.GetQuantity(ore.id);
        Check(smith.TryEnqueueBlueprint(forge, recipe, bag, ItemQualityRules.AllMask, false, out var batch, 10)
            && smith.GetQueue(forge).Count == 10 && bag.GetQuantity(ore.id) == held - 10 * ore.amount, "ten orders " + batch);
        foreach (var job in new List<BlacksmithJob>(smith.GetQueue(forge)))
            Check(smith.TryCancelJob(forge, job.id, bag, out batch), batch);
        Check(bag.GetQuantity(ore.id) == held && smith.GetQueue(forge).Count == 0, "batch refunds");
        Check(smith.TryEnqueueBlueprint(forge, recipe, bag, ItemQualityRules.AllMask, false, out batch, 5), batch);
        smith.Tick(1, bag);
        var jobs = smith.GetQueue(forge);
        for (int i = 0; i < 5; i++)
            Check(jobs[i].elapsedSeconds == (i == 0 ? 1 : 0) && Mathf.Approximately(jobs[i].durationSeconds, 10f) &&
                jobs[i].specializationQualityScore == EquipmentSpecializationRules.CalculateScore(6, 1), "first order gets all available points");
        smith.Tick(29,bag);
        Check(jobs.Count == 2 && winners.Count == 1 && winners.Contains(smith.Artisan), "one artisan, three finished");
        const BlacksmithFunction cut = BlacksmithFunction.Processing;
        string info;
        var stone = GemRegistry.Find("gem_1");
        Check(ArtisanGrowth.Train(people[0], ArtisanGrowth.Finishing), "gem finishing");
        smith.BlueprintProficiency.Unlock(stone.id);
        bag.Receive(ItemRegistry.CreateInstance("raw_gem_1").ToInventoryItem());
        Check(smith.TryEnqueueGemBlueprint(stone, bag, out info), info);
        var gemJob = smith.GetQueue(cut)[0];
        Check(ArtisanGrowth.Train(people[0], ArtisanGrowth.Finishing) &&
            GemCraftingSystem.FinishPercent(gemJob.gemSkillsAtStart) == 60 &&
            GemCraftingSystem.FinishPercent(smith.StationSkills(cut)) == 70, "gem finishing snapshot");
        smith.Tick(1, bag);
        Check(gemJob.worker == people[0] && gemJob.elapsedSeconds == 1 &&
            new GemCutRisk(gemJob.gemSkillsAtStart).tier == 7, "reassigned artisan starts processing");
        Check(jobs[0].elapsedSeconds==1 && gemJob.elapsedSeconds==1, "independent queue progress");
        var snapshot = party.Capture(1, cash);
        var loaded = PlayerTeamSystem.Snapshot.Deserialize(snapshot.Serialize());
        Check(party.Restore(loaded,_=>Vector2.zero) && party.TeamCapacity==2 &&
            tree[Technology.Counter]==6 && tree[Technology.Forging]==4 && tree[Technology.Processing]==0,"restore capacity research");
        loaded.technology = null;
        Check(party.Restore(loaded, _ => Vector2.zero) && party.TeamCapacity == 2 &&
            tree[Technology.Counter] == 6 && tree[Technology.Forging] == 0 && tree[Technology.Processing] == 0 &&
            tree[Technology.Socketing] == 0 && tree[Technology.Enchanting] == 0 && tree[Technology.Decoration] == 0,
            "legacy save retains all six initial stations");
        bag.Dispose();
        Debug.Log("TECH PASS " + checks);
    }

#if UNITY_EDITOR
    static void PanelBackgrounds()
    {
        var atlas = Resources.Load<Texture2D>("UI/Party/PageScenes");
        var source = new Rect(0, .5f, 1, .14f);
        foreach (var size in new[] { new Vector2(640, 460), new Vector2(1024, 76), new Vector2(2304, 90) })
        {
            Rect uv = PartySkin.CoverUV(new Rect(Vector2.zero, size), atlas, source);
            Check((uv.center - source.center).sqrMagnitude < .000001f && uv.width <= source.width &&
                uv.height <= source.height, "panel crop stays within its scene");
            Check(Mathf.Approximately(uv.width * atlas.width / (uv.height * atlas.height), size.x / size.y),
                "panel crop preserves aspect");
        }
    }

    static void AllItemSamples()
    {
        var bag = new InventorySystem(2, false);
        bag.WarehouseSize = () => InventorySystem.SampleSlots;
        bag.SetWarehouse();
        var scroll = ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId).ToInventoryItem(5);
        scroll.item.type = ItemType.Miscellaneous;
        scroll.item.quality = ItemQuality.Normal;
        var tool = new ItemDefinition { id = "tool_anvil", type = ItemType.Tool }.CreateInstance().ToInventoryItem();
        var snapshot = new PlayerTeamSystem.Snapshot { bag = new List<InventoryItem> { scroll, tool } };
        var restored = InventorySystem.FieldBag();
        foreach (var entry in PlayerTeamSystem.Snapshot.Deserialize(snapshot.Serialize()).bag) restored.Receive(entry);
        restored.Receive(ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId).ToInventoryItem(2));
        Check(restored.Used == 1 && restored.Pending.Count == 0 &&
            restored.GetConsumableQuantity(EquipmentBlueprintItemRules.ScrollId) == 7 &&
            restored.TryConsumeItem(EquipmentBlueprintItemRules.ScrollId, 7) && restored.Used == 0, "legacy scroll and retired tool");
        GamePlaceholder.AddAllItemSamples(bag);
        var expected = new HashSet<string>();
        foreach (var gear in EquipmentRegistry.Definitions) expected.Add(gear.id);
        foreach (var item in ItemRegistry.Definitions)
        {
            Check(!item.IsTool, "retired tool in registry");
            if (TreasureChest.IsChest(item.id)) continue;
            if (InventorySystem.IsMaterial(item.type))
                foreach (var quality in ItemQualityRules.Qualities) expected.Add(item.id + "/" + quality);
            else expected.Add(item.id);
        }
        foreach (var gem in GemRegistry.Definitions) expected.Add(gem.id);
        for (int tier = 1; tier <= 7; tier++)
        for (int theme = 0; theme < 3; theme++)
        for (int size = 0; size < 4; size++)
            expected.Add(TreasureChest.ThemeId(tier, theme, (ChestSize)size));

        var illustrated = new HashSet<string>();
        var counts = new int[10];
        var gearCategories = new HashSet<string>();
        int chests = 0, relics = 0, raw = 0;
        foreach (var slot in bag.GetItems())
        {
            var item = slot.item;
            string id = slot.equipment?.definitionId ?? item.definitionId;
            var category = InventorySystem.CategoryOf(slot);
            counts[(int)category]++;
            bool material = category == InventoryCategory.Materials;
            string key = material ? id + "/" + item.quality : id;
            Check(slot.quantity == 1 && expected.Remove(key), "single current item " + key);
            if (slot.equipment != null)
            {
                gearCategories.Add(slot.equipment.category);
                continue;
            }
            if (category == InventoryCategory.Special)
                Check(id == EquipmentBlueprintItemRules.ScrollId && item.IsConsumableItem, "upgrade scroll tab");
            int color = material ? (int)item.quality + 1 : item.rank - 1;
            Check((int)PartySkin.ItemBackground(item) == (int)EquipmentQuality.Qualified + color, "background " + key);
            if (item.type == ItemType.Gem) Check(item.gemAttributes != null, "gem attributes");
            else if (item.type == ItemType.Rune) Check(item.runeAttributes != null, "rune attributes");
            else if (item.type == ItemType.RawGem) { raw++; Check(item.rawGemAttributes != null, "raw gem attributes"); }
            else if (CraftRelic.Find(id) != null) relics++;
            else
            {
                Check(ItemIconAtlas.HasIcon(id), "missing icon or invalid atlas bounds " + id);
                illustrated.Add(id);
                if (!TreasureChest.IsChest(id)) continue;
                Check(slot.key == null, "keyless chest " + id);
                chests++;
            }
        }
        Check(expected.Count == 0 && bag.Pending.Count == 0, "complete item sample warehouse");
        var ringsByRank = new int[8];
        foreach (var gear in EquipmentRegistry.Definitions)
        {
            if (gear.category != "戒指") continue;
            ringsByRank[gear.rank]++;
            Check(gear.craftRequirements.Count > 0 && !gear.baseCombatStats.IsEmpty, "ring data " + gear.id);
        }
        for (int rank = 1; rank <= 7; rank++) Check(ringsByRank[rank] == 2, "two rings at rank " + rank);
        var stone = EquipmentRegistry.Find("doc_accessory_324");
        Check(stone.displayName == "青燧石" && stone.craftRequirements.Count > 0 &&
            !stone.baseCombatStats.IsEmpty, "renamed enhancement stone");
        var oldStone = stone.CreateInstance();
        oldStone.displayName = "磨刀石";
        var oldBag = new PlayerTeamSystem.Snapshot { bag = new List<InventoryItem> { oldStone.ToInventoryItem() } };
        var loadedStone = PlayerTeamSystem.Snapshot.Deserialize(oldBag.Serialize()).bag[0];
        Check(loadedStone.displayName == stone.displayName && loadedStone.equipment.displayName == stone.displayName &&
            loadedStone.equipment.instanceId == oldStone.instanceId, "legacy enhancement stone");
        var sizes = new[] { 406, 305, 32, 12, 21, 35, 0, 84, 18, 1 };
        for (int i = 0; i < sizes.Length; i++) Check(sizes[i] == counts[i], "inventory tab " + (InventoryCategory)i);
        foreach (var spec in EquipmentSpecializationRules.Definitions)
            Check(gearCategories.Remove(spec.category), "missing equipment filter " + spec.category);
        Check(gearCategories.Count == 0, "unmapped equipment categories " + string.Join(",", gearCategories));
        Check(chests == 84 && illustrated.Count == 145 && raw == RawGemRules.Count &&
            relics == CraftRelic.MaxTier * CraftRelic.VariantsPerTier, "current item families");
        Debug.Log($"PASS Items {bag.Used} gear={EquipmentRegistry.Definitions.Count} icons={illustrated.Count} " +
            $"chests={chests} relics={relics} raw={raw} gems={GemRegistry.Definitions.Count} looseRunes={counts[(int)InventoryCategory.Runes]}");
    }

    static void EquipmentEffectSamples()
    {
        var bag = new InventorySystem(2, false);
        bag.SetWarehouse();
        GamePlaceholder.AddEquipmentEffectSamples(bag);
        var entries = bag.GetItems();
        var layers = new HashSet<int>();
        var frames = new HashSet<string>();
        var combined = new HashSet<string>();
        var ids = new HashSet<string>();
        int styleCount = DecorationRegistry.Styles.Count;
        int layeredStart = 28 + styleCount;
        Check(entries.Count == layeredStart + styleCount && bag.Pending.Count == 0, "equipment preview capacity");
        for (int i = 0; i < entries.Count; i++)
        {
            var gear = entries[i].equipment;
            Check(gear != null && ids.Add(gear.instanceId), "unique preview gear");
            if (i < 9) Check((int)gear.quality == i, "ordered quality reference");
            var gem = gear.SocketedGem;
            Check(gear.socketedCount == (gem == null ? 0 : 1) && (gem == null || gem.rank <= gear.SocketLevel),
                "preview gem fits socket");
            Check(gear.magicValue == gear.RuneMagicCost && gear.magicValue <= gear.magicCapacity &&
                gear.runeSlotUsed == gear.socketedRunes.Count && gear.runeSlotUsed <= gear.runeSlotCount,
                "preview rune costs");
            int mask = (gear.quality >= EquipmentQuality.Fine ? 1 : 0) | (gem != null ? 2 : 0) |
                (gear.runeSlotUsed > 0 ? 4 : 0) | (gear.DecorationStyle != null ? 8 : 0);
            layers.Add(mask);
            if (mask == 8) frames.Add(gear.decorationStyleId);
            if (mask == 15) combined.Add(gear.decorationStyleId);
        }
        Check(layers.Count == 16 && frames.Count == styleCount && frames.SetEquals(combined), "all visual layers and frames");
        foreach (var type in EquipmentSpecializationRules.Definitions)
            Check(entries.Exists(i => i.equipment.category == type.category), "equipment filter sample " + type.category);
        foreach (var gem in GemRegistry.Definitions)
            Check(entries.Exists(i => i.equipment.SocketedGem?.definitionId == gem.id), "mounted gem " + gem.id);
        var badges = new HashSet<int>();
        foreach (var item in entries)
            if (RuneResonanceRules.Dominant(item.equipment.socketedRunes) is RuneResonanceLevel badge)
                badges.Add(badge.IconIndex);
        foreach (var group in RuneResonanceRules.Levels)
            Check(badges.Contains(group.IconIndex), "visible resonance " + group.GroupLabel);
        for (int i = 0; i < styleCount; i++)
        {
            var plain = entries[28 + i].equipment;
            var layered = entries[layeredStart + i].equipment;
            Check(plain.definitionId == layered.definitionId && plain.decorationStyleId == layered.decorationStyleId,
                "matching equipment image and decoration for layer comparison");
        }
        Check(entries[28].equipment.processingPoints == 0 && entries[28].equipment.decorationPoints == 0 &&
            entries[layeredStart].equipment.processingPoints == 0 && entries[layeredStart].equipment.decorationPoints == 1,
            "equipment preview empty and blue-only counters");
        var sample = entries[27].equipment;
        Check(sample.DecoratedName == "神选的降临·" + sample.displayName, "equipped style prefixes display name");
        var originalName = sample.displayName;
        var originalStyle = sample.DecorationStyle;
        sample.SetDecorationStyle(DecorationRegistry.Find("deco_elf_7"));
        Check(sample.DecoratedName == "世界树的冠冕·" + originalName, "replace prefix on decoration change");
        sample.SetDecorationStyle(null);
        Check(sample.DecoratedName == originalName && sample.displayName == originalName, "restore undecorated name");
        sample.SetDecorationStyle(originalStyle);
        string brief = InventorySystem.EquipmentBasics(sample, false);
        string full = InventorySystem.EquipmentBasics(sample, true);
        Check(brief.Contains("剩余加工次数 3") && brief.Contains("剩余装饰次数 4") && brief.Contains("破损率"),
            "equipment summary counts");
        Check(brief.Contains("已用魔力 20") && brief.Contains("剩余魔力 0") && !brief.Contains("属性倍率") &&
            full.Contains("属性倍率") && full.Contains("售价"), "equipment mana and extra fields");
        Check(!InventorySystem.EquipmentBasics(entries[28].equipment, false).Contains("次数") &&
            !InventorySystem.EquipmentBasics(entries[28].equipment, true).Contains("次数"), "empty counters omitted");
        string blueOnly = InventorySystem.EquipmentBasics(entries[layeredStart].equipment, false);
        Check(!blueOnly.Contains("剩余加工次数") && blueOnly.Contains("剩余装饰次数 1") &&
            blueOnly.Contains("已用魔力 1") && blueOnly.Contains("剩余魔力 19"), "single count and free mana");
        Check(!InventorySystem.EquipmentBasics(entries[0].equipment, false).Contains("剩余装饰次数"),
            "no decoration points");
        for (int i = 1; i < 4; i++)
        {
            Check(entries[9+i].equipment.SocketedGem.gemAttributes.quality >
                entries[8+i].equipment.SocketedGem.gemAttributes.quality, "gem sample progression");
            Check(entries[13+i].equipment.RuneMagicCost > entries[12+i].equipment.RuneMagicCost &&
                entries[13+i].equipment.ActiveResonances.Count > entries[12+i].equipment.ActiveResonances.Count,
                "rune sample progression");
        }
        bag.Dispose();
    }
#endif

    internal static void RecruitmentAndBlueprintChecks()
    {
        int[] seconds = { 10, 18, 30, 48, 78, 120, 192 };
        foreach (var d in EquipmentRegistry.Definitions)
        {
            Check(d.craftTimeSeconds == seconds[d.rank - 1], "forge duration " + d.id);
            Check(EquipmentCraftQualityRules.GetMasteryPointTarget(d) == 100, "mastery target " + d.id);
        }
        var tracker = new BlueprintProficiencyTracker(false);
        tracker.UnlockAllBlueprints();
        string id = EquipmentRegistry.HunterBowId;
        int[] gains = { 1, 1, 1, 1, 2, 2, 2, 3, 3 };
        for (int i = 0; i < gains.Length; i++)
            Check(tracker.RegisterCraft(id, (EquipmentQuality)i) == gains[i], "mastery gain " + i);
        Check(tracker.GetMasteryPoints(id) == 16, "mastery sum");
        for (int i = 16; i < 99; i++) tracker.RegisterCraft(id, EquipmentQuality.Fine);
        Check(tracker.RegisterCraft(id, EquipmentQuality.Holy) == 1 &&
            tracker.RegisterCraft(id, EquipmentQuality.Excellent) == 0 &&
            tracker.GetMasteryPoints(id) == 100 && tracker.GetProficiencyScore(id) == 1, "mastery cap");
        var restored = new BlueprintProficiencyTracker(false);
        restored.Deserialize(id + "|1|135");
        Check(restored.GetMasteryPoints(id) == 100, "legacy mastery cap");
        foreach (var gem in GemRegistry.Definitions)
            Check(BlueprintProficiencyTracker.GetGemMasteryPointTarget(gem) == 100, "gem target");
        string cut = GemRegistry.Definitions[0].id;
        Check(tracker.RegisterCraft(cut, ItemQuality.Normal) == 1 &&
            tracker.RegisterCraft(cut, ItemQuality.Fine) == 2 &&
            tracker.RegisterCraft(cut, ItemQuality.Perfect) == 3, "gem mastery");

        var teams = new PlayerTeamSystem(Vector2Int.zero, Vector2.zero, new CharacterPartySystem(), new PartySystem(false));
        Check(TavernRecruitmentSystem.ProgressLimit(teams, 7) == 0, "fresh heroes even in a rich city");
        var leader = System.Linq.Enumerable.First(teams.FirstTeam.Characters.Members, h => h.Role == CharacterRole.Hero);
        foreach (var race in new[] { SettlementRace.Human, SettlementRace.Elf, SettlementRace.Dwarf })
        {
            var tavern = new TavernRecruitmentSystem(race);
            foreach (var stage in new[] { (1,1), (1,8), (2,5), (3,10), (4,10) })
            {
                leader.rank = stage.Item1;
                leader.level = stage.Item2;
                int limit = TavernRecruitmentSystem.ProgressLimit(teams, 5);
                int player = (leader.rank - 1) * HeroGrowth.MaxLevel + leader.level - 1;
                Check(limit <= Math.Max(0, player - 1) && (player == 0 || limit > 0), "hero ceiling");
                tavern.Refresh(limit);
                for (int roll = 0; roll < 6; roll++)
                {
                    int heroes = 0;
                    foreach (var recruit in tavern.Recruits)
                    {
                        if (recruit.kind != CharacterRole.Hero) continue;
                        heroes++;
                        var hero = recruit.character;
                        int power = (hero.rank - 1) * HeroGrowth.MaxLevel + hero.level - 1;
                        Check(hero.rank >= 1 && hero.rank <= 3 && hero.rank == ProfessionRegistry.Find(hero.professionId).tier &&
                            power >= Math.Max(0, limit - 2) && power <= limit, "tavern progression " + race);
                    }
                    Check(heroes >= 2, "hero supply " + race);
                    tavern.Refresh();
                }
            }
        }
    }

    public static void Main()
    {
        RecruitmentAndBlueprintChecks();
        TechnologyChecks();
        FormationBalance();
        FormationEquipment();
        EquipmentWear();
        Fight();
        CounterTargets();
        ProductionSummary();
        DynamicAttackRange();
        PersonalGuard();
        TemporaryHealthAndSpeed();
        DivineTechnology();
        Blessings();
        RecoveryEdges();
        ProgressEdges();
        Gems();
        Chests();
        ChestRewards();
        HeroBaseRecovery();
        MaterialStacks();
        Locations();
        LocationTerrainChecks();
        WildRefresh();
        LootScaling();
        VictoryLoot();
        SiteServices();
        Orders();
        Economy();
        CollectionChecks();
#if UNITY_EDITOR
        PanelBackgrounds();
        AllItemSamples();
        EquipmentEffectSamples();
#endif
        ArtisansAndMaterials();
        ProcessingSkills();
        CraftSkillTiers();
        GatheringAndLootSkills();
        CraftModifiers();
        Simulate();
        Console.WriteLine($"PASS {checks} checks");
    }
}
