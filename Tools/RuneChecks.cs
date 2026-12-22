// Unity 编辑器逻辑回归入口。与游戏脚本一起编译后运行 RuneChecks.Run。
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static class RuneChecks
{
    private static int checks;
    private static void Check(bool passed, string description)
    {
        if (!passed) throw new Exception(description);
        checks++;
    }

    private static GameItem[] Items(string names) => names.Split(' ').Select(name =>
        RuneRegistry.Definitions.Single(r => r.displayName == name).CreateInstance()).ToArray();

    private static EquipmentItem Gear(string names)
    {
        var gear = new EquipmentDefinition
        {
            id = "test", displayName = "测试", type = EquipmentType.Armor, rank = 1,
            magicCapacity = 20, runeSlotCount = 7,
            baseCombatStats = new EquipmentCombatStats { health = 10 }
        }.CreateInstance();
        Check(RuneSocketSystem.TrySocketRunesDirect(gear, Items(names), out string message), message);
        return gear;
    }

    private static void Conditions(EquipmentItem gear, params string[] expected)
    {
        var actual = gear.ActiveResonances.Select(x => x.Condition).OrderBy(x => x);
        Check(actual.SequenceEqual(expected.OrderBy(x => x)), "共鸣不符 " + string.Join(", ", actual));
    }

    private static void Thresholds()
    {
        var defs = RuneRegistry.Definitions;
        Check(defs.Count == 45 && defs.Select(x => x.displayName).Distinct().Count() == 45 &&
            defs.All(x => x.magic >= 1 && x.magic <= 4 && x.BonusText != "无" &&
                RuneRegistry.Find(x.id) == x), "符文定义");
        Check(RuneResonanceRules.Levels.Count == 39, "共鸣档位总数");

        void Group(string label, IEnumerable<RuneDefinition> group, params int[] thresholds)
        {
            var items = group.OrderBy(r => r.magic).Select(r => r.CreateInstance()).Take(7).ToList();
            Check(items.Take(thresholds.Last()).Sum(i => i.runeAttributes.magic) <= 20 &&
                items.Count >= thresholds.Last(), label + " 最高档无法达成");
            for (int n = 1; n <= items.Count; n++)
            {
                var active = RuneResonanceRules.Evaluate(items.Take(n).ToList());
                int actual = active.SingleOrDefault(t => t.GroupLabel == label)?.requiredCount ?? 0;
                Check(actual == thresholds.LastOrDefault(t => t <= n), $"{label} {n} 种时结算错误");
            }
        }

        void Type(RuneType type, params int[] n) =>
            Group(RuneRules.TypeLabel(type), defs.Where(x => x.runeType == type), n);
        void Origin(RuneOrigin origin, params int[] n) =>
            Group(RuneRules.OriginLabel(origin), defs.Where(x => x.origin == origin), n);
        Type(RuneType.Battle, 2, 4, 6);
        Type(RuneType.Destruction, 2, 4, 5);
        Type(RuneType.Guardian, 2, 3, 4);
        Type(RuneType.Life, 2, 4);
        Type(RuneType.Curse, 3, 6);
        Type(RuneType.Element, 2, 4, 6);
        Type(RuneType.Arcane, 3);
        Origin(RuneOrigin.Creation, 4, 6);
        Origin(RuneOrigin.Nature, 2, 3, 5);
        Origin(RuneOrigin.Earth, 2, 4);
        Origin(RuneOrigin.Chaos, 3, 6);
        Origin(RuneOrigin.Underworld, 2, 3, 4);
        Origin(RuneOrigin.Void, 4);
        Origin(RuneOrigin.StarSea, 2, 4, 5);
    }

    private static void Combinations()
    {
        var repeats = Gear("渡鸦 渡鸦 双狼 神驹");
        Conditions(repeats, "战斗（2）");
        Check(repeats.magicValue == 6 && repeats.runeSlotUsed == 4 &&
            repeats.CombatStats.attackPower == 4 && repeats.CombatStats.attackEfficiency == 6 &&
            repeats.CombatStats.morale == 3, "同名基础属性叠加或共鸣去重");
        Conditions(Gear("渡鸦 渡鸦 龙息 赤翼"), "毁灭（2）");
        Conditions(Gear("鬼火 丧钟 梦魇 死印 血月 永夜 无面"), "诅咒（6）", "冥界（3）", "虚空（4）");
        Conditions(Gear("鬼火 丧钟 梦魇 死印 血月 永夜 摆渡人"), "诅咒（6）", "冥界（4）");
        Conditions(Gear("龙息 赤翼 冥犬 吞星 劫火 渡鸦 龙牙"),
            "战斗（2）", "毁灭（5）", "混沌（3）", "战斗×2＋毁灭×2");
        Conditions(Gear("逆鳞 虹桥 白鹿 玉兔"),
            "守护（2）", "生命（2）", "守护×2＋生命×2", "创世＋自然＋大地＋星海");
        Conditions(Gear("龙息 鬼火 无面 金羽"), "混沌＋冥界＋虚空＋星海");
        var all = Gear("渡鸦 龙息 逆鳞 白鹿 鬼火 流星 无面");
        Conditions(all, "七起源各1种", "七类型各1种");
        var bonuses = all.ResonanceCombatStats;
        Check(bonuses.attackPower == 3 && bonuses.magicPower == 3 && bonuses.health == 18 &&
            bonuses.criticalDamage == 9 && bonuses.maxRecoveryRate == 2 &&
            bonuses.attackEfficiency == 6 && bonuses.physicalDefense == 2, "七起源覆盖四起源");
        Check(!RuneSocketSystem.TrySocketRuneDirect(all, Items("渡鸦")[0], out _) &&
            all.magicValue == 9 && all.runeSlotUsed == 7, "槽位上限");

        var gear = Gear("渡鸦 双狼 神驹 女武神");
        var extras = Items("雷神 龙牙 虹桥");
        var preview = RuneResonanceRules.Evaluate(gear.socketedRunes, extras);
        Conditions(gear, "战斗（4）", "创世（4）");
        Check(gear.magicValue == 8 && gear.runeSlotUsed == 4 && preview.Count == 2 &&
            preview.All(x => x.requiredCount == 6), "预览改变了装备");
        Check(RuneSocketSystem.TrySocketRunesDirect(gear, extras, out _) && gear.magicValue == 15 &&
            gear.ActiveResonances.SequenceEqual(preview), "预览与结果不一致");
        Check(gear.CombatStats.attackPower == 18 && gear.CombatStats.attackEfficiency == 16 &&
            gear.CombatStats.meleeCounterEfficiency == 12, "双六档数值");
        var copy = gear.Copy();
        Check(RuneSocketSystem.TryUnsocketRune(copy, copy.socketedRunes[6], out _) &&
            copy.magicValue == 13 && gear.magicValue == 15, "拆卸或副本不独立");
        Conditions(copy, "战斗（6）", "创世（4）");
        Conditions(gear, "战斗（6）", "创世（6）");
    }

    private static void CombatAndSave()
    {
        var gear = Gear("龙息 赤翼 劫火 烈阳 金乌 诡神");
        Conditions(gear, "毁灭（4）", "混沌（6）");
        Check(!RuneSocketSystem.TrySocketRunesDirect(gear, Items("渡鸦"), out _) &&
            gear.magicValue == 20 && gear.runeSlotUsed == 6, "魔力上限");
        gear.quality = EquipmentQuality.Holy;
        var stats = gear.CombatStats;
        Check(stats.criticalChance == 14 && stats.criticalDamage == 45 && stats.attackPower == 3 &&
            stats.magicPower == 3 && stats.attackEfficiency == 10 && stats.enemyMorale == 0,
            "符文错误地受到品质倍率影响");
        var hero = new GameCharacter { id = "test", displayName = "test", maxHealth = 200, health = 200 };
        foreach (var item in new[] { gear, Gear("渡鸦"), Gear("双狼") })
        {
            var slot = new UnitEquipmentSlot(EquipmentType.Armor, 1);
            Check(slot.SetEquipmentStack(item, 1, 1), "英雄装备");
            hero.equipmentSlots.Add(slot);
        }
        Check(hero.GetEquipmentCombatStats().attackPower == 4, "跨装备凑共鸣");
        var actor = BattleActor.FromCharacter(hero, BattleTeam.Left, 1);
        Check(actor.criticalChance == 19 && actor.criticalDamage == 195, "英雄暴击");
        var unit = new GameUnit { formationCount = 2, health = 100, maxHealth = 100 };
        var armor = new UnitEquipmentSlot(EquipmentType.Armor, 1);
        unit.equipmentSlots.Add(armor);
        Check(armor.AddEquipmentStack(gear, 2, 2) == 2, "普通编队消耗装备");
        var squad = BattleActor.FromUnitStack(unit, BattleTeam.Left, 2, 2);
        Check(squad.criticalChance == 19 && squad.criticalDamage == 195, "普通编队暴击");
        var snapshot = new PlayerTeamSystem.Snapshot
        {
            bag = new List<InventoryItem> { gear.ToInventoryItem(), Items("赤翼")[0].ToInventoryItem() }
        };
        var restored = PlayerTeamSystem.Snapshot.Deserialize(snapshot.Serialize());
        var loaded = restored.bag[0].equipment;
        Check(loaded.CombatStats.Format() == stats.Format() && loaded.magicValue == 20 &&
            restored.bag[1].item.runeAttributes.BonusText.Contains("暴击率+2%"), "保存读取");
        var lines = new List<string>();
        InventorySystem.AddRuneLines(lines, loaded);
        InventorySystem.AddResonanceLines(lines, loaded);
        Check(lines.Count == 9 && lines[1].Contains("攻击力+1") && lines[1].Contains("暴击率+2%") &&
            lines.Last().Contains("混沌（6）"), "装备提示文字");
    }

    private static void EnchantQueue()
    {
        const BlacksmithFunction station = BlacksmithFunction.Enchanting;
        var bag = new InventorySystem(1, false);
        try
        {
            var smith = new BlacksmithWorkshopSystem(false);
            int budget = 1_000;
            Check(smith.TechnologyTree.Research(Technology.Enchanting, ref budget), "解锁魔法工位");
            var gear = Gear("渡鸦 双狼 神驹 女武神");
            gear.processingPoints = 0;
            Check(bag.AddItem(gear.ToInventoryItem()), "测试护甲");
            var worker = CharacterRegistry.CreateCraftsman("rune_test", UnitRace.Human);
            string id = ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing).branches.Find(b=>b.id=="runes").nodes[0].id;
            Check(ArtisanGrowth.Train(worker,id), "学习附魔");
            Check(smith.AssignWorker(station,worker,out var msg),msg);
            foreach (var rune in Items("雷神 龙牙 虹桥"))
                Check(bag.AddItem(rune.ToInventoryItem()), "测试符文");

            void Enqueue()
            {
                var selected = bag.GetItems().Where(i => i.item?.type == ItemType.Rune)
                    .Select(i => i.item).ToList();
                Check(selected.Count == 3 && gear.magicValue == 8, "入队前物品或魔力不符");
                Check(smith.TryEnqueue(station, gear, bag, EquipmentProcessingOption.Enchant,
                    selected, out var reason), reason);
                Check(bag.GetItems().All(i => i.equipment == null && i.item?.type != ItemType.Rune),
                    "装备和符文未同时扣除");
            }

            Enqueue();
            Check(smith.TryCancelJob(station, smith.GetQueue(station).Single().id, bag, out msg), msg);
            Enqueue();
            smith.Tick(100000f, bag);
            var output = bag.GetItems().Single(i => i.equipment != null).equipment;
            Check(output.magicValue == 15 && output.runeSlotUsed == 7 && output.processingPoints == 0 &&
                smith.GetQueue(station).Count == 0, "附魔结算");
            Conditions(output, "战斗（6）", "创世（6）");
        }
        finally
        {
            bag.Dispose();
        }
    }

    public static void Run()
    {
        checks = 0;
        Thresholds();
        Combinations();
        CombatAndSave();
        EnchantQueue();
        Debug.Log($"RUNE PASS {checks} checks");
    }
}
