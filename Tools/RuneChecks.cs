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
            id = "test", displayName = "测试", type = EquipmentType.Armor, rank = 6,
            magicCapacity = 20,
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
            ManaShard.Find(restored.bag[1].item.definitionId)?.tier==Items("赤翼")[0].rank, "保存读取");
        var lines = new List<string>();
        InventorySystem.AddRuneLines(lines, loaded);
        InventorySystem.AddResonanceLines(lines, loaded);
        Check(lines.Count == 9 && lines[1].Contains("攻击力+1") && lines[1].Contains("暴击率+2%") &&
            lines.Last().Contains("混沌（6）"), "装备提示文字");
    }

    private static void ShardOdds()
    {
        var gear=Gear("渡鸦");
        var ids=new HashSet<string>();
        var expected=new int[,]{{7400,2100,450,50},{5000,3800,1000,200},{2800,4200,2600,400},{1200,3200,4600,1000}};
        int intervals=0;
        for(int tier=1;tier<=4;tier++)
        for(int level=1;level<=3;level++)
        for(int affinity=0;affinity<ManaShard.Affinities;affinity++)
        {
            int match=new[]{20,30,40}[level-1];
            for(int capacity=1;capacity<=6;capacity++)
            {
                var variant=ManaShard.Get(tier,capacity,affinity,level);
                Check(ids.Add(variant.item.id) && ItemRegistry.CreateInstance(variant.item.id).rank==tier &&
                    ItemKinds.Identify(variant.item.id)==ItemKinds.Kind.符文 && variant.MatchPercent==match,"残片物品编号");
                if(level==3) Check(ManaShard.Find($"mana_shard_{tier}_{capacity}_{affinity}")==variant,"旧残片继承三级倾向");
            }
            var shard=ManaShard.Get(tier,6,affinity,level);
            for(int free=1;free<=4;free++)
            {
                gear.magicCapacity=gear.magicValue+free;
                var pool=new ManaShard.Pool(shard,gear,null);
                int[] counts=new int[8];
                for(int i=0;i<ManaShard.RollRange;i++)
                {
                    var rune=pool.Pick(i,_=>0);
                    bool fits=shard.Matches(rune);
                    counts[(fits?0:4)+rune.magic-1]++;
                    if(rune.magic>free || tier==1 && rune.magic==4 && !fits)
                        throw new Exception("非法候选 "+rune.displayName);
                }
                intervals+=ManaShard.RollRange;
                bool allowed=RuneRegistry.Definitions.Any(r=>shard.Matches(r) && r.magic<=free);
                Check(counts.Take(4).Sum()==(allowed ? match*100 : 0),"实际契合率");
                if(free==4)
                {
                    int four=expected[tier-1,3];
                    int other=tier==1?0:four*(100-match)/100;
                    Check(counts[7]==other && counts[3]==(affinity==(int)RuneType.Guardian?0:four-other),"四阶分组概率");
                    // 战斗倾向四档齐全，空档转移不会影响两组的基础比例。
                    if(affinity==(int)RuneType.Battle)
                        for(int t=0;t<4;t++)
                        {
                            Check(counts[t]+counts[t+4]==expected[tier-1,t],"分阶总概率");
                            if(tier>1) Check(counts[t]==expected[tier-1,t]*match/100,"各阶契合比例");
                        }
                }
                Check(shard.Draw(gear,null).Length==6,"容量");
            }
        }
        Check(ids.Count==1008,"残片组合数");
        var random=new System.Random(197);
        var levels=Enumerable.Range(0,100).Select(_=>ManaShard.Find(ManaShard.Roll(2,random,(int)RuneType.Battle).definitionId)).ToList();
        Check(levels.All(s=>s.tier==2 && s.affinity==(int)RuneType.Battle) &&
            levels.Select(s=>s.affinityLevel).Distinct().Count()==3,"固定类型也随机倾向等级");
        Debug.Log($"PASS {ids.Count} mana shards, {intervals} roll intervals, 3 affinity levels, 14 affinities, 4 tiers and 4 magic limits");
    }

    private static BlacksmithWorkshopSystem Reload(BlacksmithWorkshopSystem shop)
    {
        using var stream=new System.IO.MemoryStream();
        using var output=new System.IO.BinaryWriter(stream);
        new WorldArchive(output).Transfer(typeof(BlacksmithWorkshopSystem),shop);
        output.Flush();
        stream.Position=0;
        using var input=new System.IO.BinaryReader(stream);
        return (BlacksmithWorkshopSystem)new WorldArchive(input).Transfer(typeof(BlacksmithWorkshopSystem));
    }

    private static void EnchantQueue()
    {
        const BlacksmithFunction station=BlacksmithFunction.Enchanting;
        const EquipmentProcessingOption enchant=EquipmentProcessingOption.Enchant;
        var bag=new InventorySystem(1,false);
        try
        {
            var smith=new BlacksmithWorkshopSystem(false);
            var worker=CharacterRegistry.CreateCraftsman("rune_test",UnitRace.Human);
            string id=ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing).branches.Find(b=>b.id=="runes").nodes[0].id;
            worker.skills.Add(new GameSkill(id,id,SkillType.Production,1));
            smith.BindArtisan(worker);
            var gear=EquipmentRegistry.Find("iron_sword_001").CreateInstance();
            gear.processingPoints=0;
            gear.runeSlotCount=2;
            gear.magicCapacity=3;
            var fragment=ManaShard.Get(1,6,0,2).item;
            bag.Receive(gear.ToInventoryItem());
            bag.Receive(fragment.CreateInstance().ToInventoryItem(2));
            var raw=Items("渡鸦")[0];
            bag.Receive(raw.ToInventoryItem());
            GameItem Input()=>bag.GetItems().First(i=>i.item?.definitionId==fragment.id).item;
            Check(!smith.TryEnqueue(station,gear,bag,enchant,raw,out _),"禁止直接使用旧符文");
            gear.runeSlotCount=0;
            Check(!smith.TryEnqueue(station,gear,bag,enchant,Input(),out _),"未刻印");
            gear.runeSlotCount=2;
            gear.magicCapacity=0;
            Check(!smith.TryEnqueue(station,gear,bag,enchant,Input(),out _),"无魔力");
            gear.magicCapacity=3;
            Check(!smith.TryEnqueue(station,gear,bag,enchant,new[]{Input(),Input(),Input()},out _),"残片不能超出槽位");
            gear.magicCapacity=1;
            Check(!smith.TryEnqueue(station,gear,bag,enchant,new[]{Input(),Input()},out _),"魔力不足两枚");
            gear.magicCapacity=3;
            Check(!smith.TryEnqueue(station,gear,bag,enchant,new[]{Input(),fragment.CreateInstance()},out _) &&
                bag.GetQuantity(fragment.id)==2,"无效残片退还整批");
            Check(smith.TryEnqueue(station,gear,bag,enchant,new[]{Input(),Input()},out _),"同叠重复选两枚");
            var pair=smith.GetQueue(station).Single();
            Check(pair.ShardCount==2 && bag.GetQuantity(fragment.id)==0 && smith.TryCancelJob(station,pair.id,bag,out _) &&
                bag.GetQuantity(fragment.id)==2,"取消整批返还全部残片");
            Check(smith.TryEnqueue(station,gear,bag,enchant,Input(),out var reason),reason);
            Check(bag.GetQuantity(fragment.id)==1 && bag.GetQuantity(raw.definitionId)==0,"只扣残片");
            Check(Math.Abs(pair.durationSeconds-2*smith.GetQueue(station).Single().durationSeconds)<.01f,"按枚计算产能");
            Check(smith.TryCancelJob(station,smith.GetQueue(station).Single().id,bag,out reason),reason);
            Check(bag.GetQuantity(fragment.id)==2,"取消退料");
            Check(smith.TryEnqueue(station,gear,bag,enchant,Input(),out reason),reason);
            var other=gear.Copy();
            other.instanceId=Guid.NewGuid().ToString("N");
            bag.Receive(other.ToInventoryItem());
            Check(smith.TryEnqueue(station,other,bag,enchant,Input(),out reason),reason);
            smith=Reload(smith);
            smith.ExecuteQueue(station,bag);
            smith.FinishDay(bag);
            var first=smith.PendingEnchant;
            Check(first!=null && first.runeChoices.Length==6 && first.runeChoices.All(r=>RuneRegistry.Find(r).magic<=3),"候选限制");
            Check(smith.GetQueue(station).All(j=>j.AwaitingRune) && !bag.GetItems().Any(i=>i.equipment!=null),"等待选择时不入库");
            var choices=first.runeChoices.ToArray();
            smith=Reload(smith);
            first=smith.PendingEnchant;
            smith.CollectFinished(bag);
            Check(first.runeChoices.SequenceEqual(choices) && !smith.TryCancelJob(station,first.id,bag,out _),"重载不重抽");
            Check(!smith.ChooseRune(first,6,bag,out _),"越界选择");
            Check(smith.ChooseRune(first,5,bag,out reason),reason);
            Check(!smith.ChooseRune(first,0,bag,out _) && first.equipment.socketedRunes.Single().definitionId==choices[5] &&
                first.equipment.magicValue==RuneRegistry.Find(choices[5]).magic && first.equipment.processingPoints==0,"只选一枚且不扣加工点");
            Check(smith.ChooseRune(smith.PendingEnchant,0,bag,out reason),reason);
            Check(smith.GetQueue(station).Count==0 && bag.GetItems().Count(i=>i.equipment!=null)==2,"连续收获");

            var multi=EquipmentRegistry.Find("iron_sword_001").CreateInstance();
            multi.magicCapacity=2;
            bag.Receive(multi.ToInventoryItem());
            bag.Receive(fragment.CreateInstance().ToInventoryItem());
            var next=ManaShard.Get(3,4,2).item.CreateInstance();
            bag.Receive(next.ToInventoryItem());
            Check(smith.TryEnqueue(station,multi,bag,enchant,new[]{Input(),next},out reason),reason);
            smith=Reload(smith);
            smith.Tick(100000f,bag);
            var batch=smith.PendingEnchant;
            Check(batch.runeChoices.Length==6 && batch.runeChoices.All(r=>RuneRegistry.Find(r).magic==1),"为下一枚预留魔力");
            Check(smith.ChooseRune(batch,1,bag,out reason) && batch.AwaitingRune && batch.runes.Count==1 &&
                batch.runeChoices.Length==4 && batch.equipment.runeSlotUsed==0,"同件装备依次选择不同容量的残片");
            var remaining=batch.runeChoices.ToArray();
            smith=Reload(smith);
            smith.CollectFinished(bag);
            batch=smith.PendingEnchant;
            Check(batch.runeChoices.SequenceEqual(remaining) && batch.runes.Count==1 && batch.EnchantPreview().magicValue==1,
                "已选和待选符文均可读档");
            Check(smith.ChooseRune(batch,0,bag,out reason) && smith.PendingEnchant==null && batch.equipment.magicValue==2 &&
                batch.equipment.runeSlotUsed==2 && bag.GetItems().Count(i=>i.equipment!=null)==3,"完成整批只返还一件装备");
            var field=InventorySystem.FieldBag();
            try
            {
                var sword=EquipmentRegistry.Find("iron_sword_001").CreateInstance();
                sword.magicCapacity=1;
                sword.runeSlotCount=1;
                field.Receive(sword.ToInventoryItem());
                var one=ManaShard.Get(2,1,(int)RuneType.Destruction).item.CreateInstance();
                field.Receive(one.ToInventoryItem());
                Check(smith.TryEnqueue(station,sword,field,enchant,one,out reason),reason);
                smith.Tick(100000f,field);
                var blocked=smith.PendingEnchant;
                int free=field.Capacity-field.Used;
                for(int i=0;i<free;i++) field.Receive(sword.Duplicate().ToInventoryItem());
                int events=0;
                smith.JobStored+=_=>events++;
                Check(blocked?.runeChoices.Length==1 && smith.ChooseRune(blocked,0,field,out reason),reason);
                smith.CollectFinished(field);
                Check(events==0 && blocked.processingApplied && !blocked.AwaitingRune &&
                    blocked.equipment.socketedRunes.Count==1,"满仓锁定附魔");
                field.RemoveItem(field.GetItems().First(x=>x.equipment!=null));
                smith.CollectFinished(field);
                smith.CollectFinished(field);
                Check(events==1 && blocked.equipment.socketedRunes.Count==1 && smith.GetQueue(station).Count==0,
                    "腾出空间后只入库一次");
            }
            finally {field.Dispose();}
        }
        finally {bag.Dispose();}
    }

    public static void Run()
    {
        checks = 0;
        Thresholds();
        Combinations();
        CombatAndSave();
        ShardOdds();
        EnchantQueue();
        Debug.Log($"RUNE PASS {checks} checks");
    }
}
