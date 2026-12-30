// 在隔离的 Unity 项目中与游戏脚本一起编译，用 -executeMethod ArmsChecks.Run 运行。
using System;
using System.IO;
using System.Linq;
using UnityEngine;

public static class ArmsChecks
{
    private const int Pairs = 50;
    private static readonly int[] Levels = { 0, 40, 60, 80, 100, 120, 140 };
    static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    static GameUnit Prepare(GameUnit template, int level, bool skillsOnly)
    {
        var u = template.Copy();
        int count = u.formationCount;
        foreach (var slot in u.equipmentSlots)
        {
            if (skillsOnly) slot.armamentPercent = level;
            else if (level > 0)
            {
                var d = EquipmentRegistry.Definitions.First(x => x.rank == u.rank && x.category == slot.CategoryLabel);
                var gear = d.CreateInstance();
                gear.SetQuality((EquipmentQuality)(level / 20 - 2));
                Check(slot.AddEquipmentStack(gear, count, count) == count, d.id);
            }
        }
        Check(u.TotalArmamentPercent == level, u.id + " armament " + level);
        return u;
    }

    private static void VerifyPlanPools()
    {
        var rng = new System.Random(735);
        foreach (var kind in new[] { ChestRewards.Reward.Blueprint, ChestRewards.Reward.GemPlan })
        {
            var owned = new BlueprintProficiencyTracker(false);
            var pool = new ChestRewards.Pool(ChestType.Workshop, "图纸测试", new ChestRewards.Option(kind,100));
            var ids = (kind == ChestRewards.Reward.Blueprint
                ? EquipmentRegistry.Definitions.Select(d => d.id)
                : GemRegistry.Definitions.Select(d => d.id)).ToArray();
            for (int i=0; i<ids.Length; i+=3)
            {
                Check(owned.Grant(ids[i]), "grant test plan");
                Check(owned.IsUnlocked(ids[i]), "learn on grant");
            }
            var plans = new System.Collections.Generic.List<string>();
            var items = new System.Collections.Generic.List<InventoryItem>();
            for (int i=0; i<1000; i++)
                pool.Draw(1+i%7, ChestSize.Huge, 0, rng, owned, items, plans);
            Check(plans.Count>0 && plans.Distinct().Count()==plans.Count && !plans.Any(owned.HasBlueprint),
                "duplicate " + kind);
            foreach (string id in ids) Check(owned.Grant(id), "complete plans");
            plans.Clear();
            items.Clear();
            for (int tier=1; tier<=7; tier++)
                pool.Draw(tier, ChestSize.Huge, 0, rng, owned, items, plans);
            Check(plans.Count==0 && items.Count==7 && items.All(x => kind == ChestRewards.Reward.Blueprint
                ? x.item.definitionId == EquipmentBlueprintItemRules.ScrollId
                : x.item.definitionId.StartsWith("raw_gem_")), "fallback " + kind);
        }
    }

    public static void Verify()
    {
        VerifyPlanPools();
        foreach (var def in ItemRegistry.Definitions)
        {
            var lines=MaterialSources.For(def.id);
            if (CitySupply.Basic(def.type))
                Check(lines.Count>=8 && lines[1].Length>5 && lines.Last().Contains("行会"),"sources "+def.id);
        }
        foreach (var gem in GemRegistry.Definitions)
        {
            var sources = MaterialSources.For(gem.id, out string name);
            Check(name == gem.displayName && sources.Any(s => s.Contains("宝石加工")) &&
                sources.Any(s => s.Contains("星陨之夜")) == (gem.rank <= 4), "gem sources " + gem.id);
        }
        foreach (var rune in RuneRegistry.Definitions)
            Check(MaterialSources.For(rune.id, out string title).Any(s => s.Contains("古纹工坊")) &&
                title == rune.displayName, "rune sources " + rune.id);
        var diff = new EquipmentCombatStats {attackPower=9}.CompareToGear(new EquipmentCombatStats{attackPower=4,shield=2});
        Check(diff.Contains("攻击力+5") && diff.Contains("护盾-2"),"compare "+diff);
        Check(GlobalTechnology.LegacyPayrollFraction(512)==50, "legacy maintenance");
        var tree = new GlobalTechnology();
        int budget = 77000;
        foreach (int factor in new[] {100,95,90,85,80,75})
        {
            Check(tree.PayrollFactor == factor, "maintenance");
            Check(tree.Research(Technology.Logistics, ref budget) == (factor != 75), "research");
        }
        Check(budget == 0 && tree[Technology.Logistics] == 5, "cost");
        var bag = InventorySystem.FieldBag();
        var plan = bag.Blueprints;
        var recipe = EquipmentRegistry.Find("iron_sword_001");
        Check(plan.Grant(recipe.id, 10) && plan.IsUnlocked(recipe.id), "unique plan");
        Check(plan.Grant(recipe.id) && !plan.Unlock(recipe.id), "duplicate");
        var legacy = new BlueprintProficiencyTracker(false);
        legacy.Deserialize(recipe.id+"|0|5|0|0|0||2;gem_1|0|3|0|0|0||1;gem_2|0|0|0|0|0||0");
        Check(legacy.IsUnlocked(recipe.id) && legacy.IsUnlocked("gem_1") && !legacy.IsUnlocked("gem_2") &&
            legacy.GetMasteryPoints(recipe.id)==5 && legacy.GetMasteryPoints("gem_1")==3, "old unlearned plans");
        var restored = new BlueprintProficiencyTracker(false);
        restored.Deserialize(legacy.Serialize());
        Check(restored.IsUnlocked(recipe.id) && restored.IsUnlocked("gem_1"), "restore learned plans");
        Check(!plan.TryUpgrade(recipe.id, BlueprintTrack.Material, 1, bag), "no scrolls");
        bag.Receive(ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId).ToInventoryItem(45));
        foreach (var track in new[] { BlueprintTrack.Material, BlueprintTrack.Quality, BlueprintTrack.Commerce })
            for (int i=1;i<=3;i++)
            {
                Check(plan.TryUpgrade(recipe.id,track,i,bag),"upgrade");
                Check(!plan.TryUpgrade(recipe.id,track,i,bag),"repeat");
            }
        Check(bag.Used==0 && plan.IsUnlocked(recipe.id), "cost and permanent plan");
        int gold=0;
        foreach (var kind in new[] {SiteKind.Watermill, SiteKind.Windmill, SiteKind.Mine})
        {
            var site = new AdventureSite(kind,0,735);
            var batches = new System.Collections.Generic.HashSet<int>();
            for (int i=0;i<20;i++)
            {
                float now=i*site.Period;
                site.RefreshYield(now);
                int amount=site.Available, before=gold;
                batches.Add(amount);
                var stock=InventorySystem.FieldBag();
                if (kind!=SiteKind.Watermill)
                {
                    var full = InventorySystem.FieldBag();
                    for(int j=0;j<full.Capacity;j++) full.Receive(recipe.CreateInstance().ToInventoryItem());
                    Check(!site.Claim(now,full,ref gold,out _) && site.Available==amount,"preserve stock");
                    full.Dispose();
                }
                Check(amount>0 && site.Claim(now,stock,ref gold,out _),"claim");
                Check(gold-before+stock.GetItems().Sum(x=>x.quantity)==amount && stock.Pending.Count==0,"exact amount");
                Check(site.Available==0 && !site.Claim(now+site.Period-.1f,stock,ref gold,out _),"empty");
                stock.Dispose();
            }
            Check(batches.Count>1, "random quantity");
        }
        bag.Dispose();
        using var report = new StreamWriter(Path.Combine(Application.dataPath, "../units.csv"));
        report.WriteLine("name,rank,race,efficiency,base,fine,refined,skills");
        foreach (var unit in UnitRegistry.Units)
        {
            var u = Prepare(unit,100,false);
            int n = u.formationCount, power=u.EstimateFormationPower(n);
            foreach (var slot in u.equipmentSlots)
                for(int step=0;step<4;step++) slot.RefinementGain(n,true);
            Check(u.TotalArmamentPercent==220,"refined");
            report.WriteLine($"{u.displayName},{u.rank},{u.race},{u.attackEfficiency},{unit.EstimateFormationPower(n)},{power},{u.EstimateFormationPower(n)},{string.Join(" / ",u.skills.Select(s=>s.displayName))}");
        }
    }

    public static void Run()
    {
        Verify();
        var units = UnitRegistry.Units;
        Check(units.Count == 63 && units.Count(u => u.skills.Count == 2) == 9 &&
            units.All(u => u.skills.Count is 1 or 2), "skill allocation");
        using var output = new StreamWriter(Path.Combine(Application.dataPath, "../arms.csv"));
        output.WriteLine("mode,id,name,tier,armament,power,wins,losses,draws,casts,efficiency,skills");
        foreach (bool skillsOnly in new[] {false,true})
        foreach (var u in units)
        {
            var reference = Prepare(u, 100, skillsOnly);
            int lastPower = 0;
            foreach (int level in Levels)
            {
                var test = Prepare(u, level, skillsOnly);
                int wins = 0, losses = 0, casts = 0;
                int power = test.EstimateFormationPower(test.formationCount);
                if (power < lastPower) Debug.Log("ARMS power drop " + u.id + " " + level);
                lastPower = power;
                int n = u.maxFormationCount;
                for (int seed = 1; seed <= Pairs; seed++)
                for (int side = 0; side < 2; side++)
                {
                    using var a = new GameWarband("a","A");
                    using var b = new GameWarband("b","B");
                    Check(a.AddUnit(test, n, n) && b.AddUnit(reference, n, n), "full stacks");
                    using var battle = new BattleSystem(side == 0 ? a : b, side == 0 ? b : a, null, 8273 * seed);
                    int next = 0;
                    battle.SkillTriggered += ctx =>
                    {
                        if (!ctx.Skill.FormationActive || ctx.Source.team != (BattleTeam)side) return;
                        Check(battle.Round >= next && test.IsSkillUnlocked(ctx.Skill), "invalid cast");
                        next = battle.Round + ctx.Skill.FormationCooldown + 1;
                        casts++;
                    };
                    var result = battle.RunToCompletion();
                    if (result == BattleStatus.Draw) continue;
                    if ((result == BattleStatus.LeftVictory) == (side == 0)) wins++;
                    else losses++;
                }
                Check(level != 100 || wins == losses, "mirrored battle " + u.id);
                Check(test.formationCount == n && test.health == test.maxHealth, "source mutation");
                var labels = string.Join(" / ", test.skills.Select(s => s.displayName + " " + s.unlockDescription +
                    " " + s.effectValue + "→" + s.armamentFullValue + "→" + (s.armamentFullValue+s.armamentExtraValue)));
                output.WriteLine($"{(skillsOnly?"skill":"gear")},{u.id},{u.displayName},{u.rank},{level},{power},{wins},{losses},{2*Pairs-wins-losses},{casts},{u.attackEfficiency},{labels}");
            }
            output.Flush();
        }
        Debug.Log("ARMS completed " + 4*Pairs*units.Count*Levels.Length);
    }
}
