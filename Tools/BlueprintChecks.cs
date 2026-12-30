// 复制到隔离 Unity 工程的 Assets/Scripts 下，使用 -executeMethod BlueprintChecks.Run。
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using T = BlueprintTrait;
using Q = EquipmentQuality;
using Track = BlueprintTrack;

public static class BlueprintChecks
{
    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("图纸验证失败 · " + message);
    }

    static EquipmentDefinition Find(string name) =>
        EquipmentRegistry.Definitions.Single(d => d.displayName == name);

    static BlueprintTraits Max(T trait, T second = T.普通) =>
        new(trait, second) { firstLevel = 3, secondLevel = second == T.普通 ? 0 : 3 };

    public static void Run()
    {
        var levels = new BlueprintProficiencyTracker(false);
        var all = EquipmentRegistry.Definitions;
        BlueprintTraits Types(EquipmentDefinition d) => levels.GetUpgrades(d.id).traits;
        Check(all.Count == 406 && all.Count(d => Types(d).Count == 0) == 162 &&
            all.Count(d => Types(d).Count == 2) == 42, "总数");
        Check(all.GroupBy(d => (d.category,d.rank)).All(g => g.Count() == 2 &&
            !Types(g.First()).Label.Split('＋').Intersect(Types(g.Last()).Label.Split('＋')).Any()), "同阶重复");
        Check(Types(Find("诸神黄昏")).Label == "魔法＋英雄" && Types(Find("安魂曲")).first == T.潜力, "指定图纸");
        Check(!all.Any(d => d.rank < 3 && Types(d).Level(T.英雄) >= 0) &&
            all.Count(d => d.rank == 7 && Types(d).Level(T.制式) >= 0) == 1 &&
            all.Count(d => d.category.StartsWith("战兽") && Types(d).Level(T.英雄) >= 0) == 1, "分布规则");

        foreach (var definition in all)
        {
            var types = Types(definition);
            Check(types.Count == 0 || types.first != types.second, "特性重复 " + definition.id);
            Check(types.Count < 2 || types.second != T.普通, "双特性无效 " + definition.id);
            for (int step = 0; step <= 3; step++)
            {
                if (types.Count > 0) Check(BlueprintTraits.Describe(types.first, step, true).Length > 0, "第一特性");
                if (types.Count > 1) Check(BlueprintTraits.Describe(types.second, step, true).Length > 0, "第二特性");
            }
        }

        var bag = new InventorySystem(2, false);
        var id = Find("诸神黄昏").id;
        levels.Grant(id);
        levels.Grant("iron_sword_001");
        levels.Grant(Find("短剑").id);
        string scroll = EquipmentBlueprintItemRules.ScrollId;
        for (int i = 0; i < 7; ++i) EconomyRules.Give(bag, ItemRegistry.CreateInstance(scroll).ToInventoryItem(35));
        int count = bag.GetConsumableQuantity(scroll);
        Check(!levels.TryUpgrade("iron_sword_001", Track.FirstTrait, 1, bag) &&
            !levels.TryUpgrade(Find("短剑").id, Track.SecondTrait, 1, bag) &&
            !levels.TryUpgrade(id, Track.FirstTrait, 2, bag) && bag.GetConsumableQuantity(scroll) == count, "无效升级");
        var snapshot = levels.GetUpgrades(id);
        foreach (var track in new[]{Track.FirstTrait,Track.SecondTrait})
            for (int i=1; i<=3; ++i) Check(levels.TryUpgrade(id, track, i, bag), "专属升级");
        Check(levels.TryUpgrade(id,Track.Quality,1,bag) && bag.GetConsumableQuantity(scroll) == count-245, "通用与专属消耗");
        var restored = new BlueprintProficiencyTracker(false);
        restored.Deserialize(levels.Serialize());
        var upgraded = restored.GetUpgrades(id);
        Check(upgraded.Progress == 7 && upgraded.traits.Magic == 60 && upgraded.traits.Hero(Q.Holy) == 150, "读档");
        var old = EquipmentCraftingSystem.CreateOutput(Find("诸神黄昏"),snapshot,5,0,0,out _,null,out _);
        Check(old.traits.Magic == 20 && old.Duplicate().traits.Hero(Q.Holy) == 60, "在制快照和双生");
        var gear = Find("诸神黄昏").CreateInstance();
        upgraded.ApplyTo(gear,1);
        gear.SetQuality(Q.Holy);
        gear.baseCombatStats = new EquipmentCombatStats {attackPower=100};
        Check(gear.CombatStats.attackPower == 250 && gear.HeroStats.attackPower == 625, "英雄专属");
        gear.socketedRunes.Add(RuneRegistry.Find("rune_battle_fang").CreateInstance());
        Check(gear.RuneCombatStats.meleeCounterEfficiency == 5 && gear.HeroStats.meleeCounterEfficiency == 6, "符文叠加");
        gear.traits = Max(T.实用);
        Check(gear.CombatStats.attackPower == 313, "实用");
        var simple = new BlueprintUpgrades(2,0,0){traits=Max(T.简易)};
        Check(simple.RequiredAmount(100)==50 && simple.RequiredAmount(1)==1 &&
            Mathf.Approximately(simple.DurationFactor,.55f), "简易");
        int p = gear.processingPoints, a = gear.decorationPoints;
        for (int i=0; i<100; i++) Max(T.潜力).ApplyPotential(gear,i,i);
        Check(gear.processingPoints-p==150 && gear.decorationPoints-a==100, "潜力");

        var slot = new UnitEquipmentSlot(EquipmentType.Weapon,5,3,7,Q.Damaged,Q.Fine,"剑");
        gear.traits=Max(T.制式);
        Check(slot.AddEquipmentStack(gear,2,2)==2 && slot.armamentPercent==300, "制式");
        slot.RefinementGain(2,true);
        Check(slot.armamentPercent==330 && slot.Copy().armamentPercent==330, "精炼无上限");
        var gem = GemRegistry.Definitions.First(g => g.rank == 5 && g.ability.max > g.ability.min);
        var stone = GemRegistry.CreateInstance(gem.id,new GemAttributes{quality=300,luster=300,pattern=300});
        gear.socketCount=5;
        gear.socketedGems.Add(stone);
        gear.traits=Max(T.闪耀);
        Check(gear.GemSkills.Single().value>gem.ability.max && stone.gemAttributes.quality==300, "宝石突破且原值不变");
        gear.traits=Max(T.奢华);
        gear.SetDecorationStyle(DecorationRegistry.Find("deco_human_7"));
        gear.socketedRunes.Clear();
        foreach(var rune in RuneRegistry.Definitions.Take(5)) gear.socketedRunes.Add(rune.CreateInstance());
        Check(gear.traits.Premium(gear)==100 && gear.SalePrice==2*gear.RepairCost, "奢华满配");
        gear.socketedGems.Clear();
        Check(gear.traits.Premium(gear)==75, "卸下宝石");
        gear.socketedRunes.Clear();
        for (int i=0; i<4; i++) gear.socketedRunes.Add(RuneRegistry.Definitions[0].CreateInstance());
        Check(gear.traits.Premium(gear)==55, "重复符文仅计一次");
        var set=Enumerable.Range(0,6).Select(i=>{
            var piece=gear.Duplicate();
            piece.traits=i<3?Max(T.时尚):default;
            var part=new UnitEquipmentSlot(gear.type,7);
            part.SetHeroItem(piece);
            return part;
        }).ToArray();
        var bonus=DecorationRegistry.EvaluateResonance(set);
        Check(bonus.healthPercent==23 && bonus.skillChance==8, "时尚套装");
        using var buffer = new MemoryStream();
        var archive = new WorldArchive(new BinaryWriter(buffer));
        archive.Transfer(typeof(EquipmentItem),gear);
        archive.Transfer(typeof(BlueprintUpgrades),upgraded);
        buffer.Position=0;
        var read = new WorldArchive(new BinaryReader(buffer));
        Check(((EquipmentItem)read.Transfer(typeof(EquipmentItem))).traits.LuxuryBase==35 &&
            ((BlueprintUpgrades)read.Transfer(typeof(BlueprintUpgrades))).Progress==7,"世界存档");
        var legacy = Path.Combine(Application.dataPath,"../legacy.sample");
        if (File.Exists(legacy))
        {
            using var reader = new BinaryReader(File.OpenRead(legacy));
            var prior = new WorldArchive(reader);
            Check(((BlueprintUpgrades)prior.Transfer(typeof(BlueprintUpgrades))).Progress==6 &&
                ((EquipmentItem)prior.Transfer(typeof(EquipmentItem))).processingPoints==11, "旧世界存档");
        }
        Debug.Log("BLUEPRINT CHECKS PASSED, legacy fixture = "+File.Exists(legacy));
    }
}
