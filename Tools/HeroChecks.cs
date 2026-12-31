// Copy into the Assets directory of an isolated project, run Unity -batchmode -executeMethod HeroChecks.Run.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;
using static HeroArt;

public static class HeroChecks
{
    static int checks;
    static readonly ProfessionDefinition[] jobs = ProfessionRegistry.Professions.Where(p => p.tier > 0).ToArray();
    static void Check(bool ok, string msg)
    {
        if (!ok) throw new Exception("HERO_CHECK " + msg);
        checks++;
    }
    static GameCharacter Make(ProfessionDefinition p, int seed) =>
        CharacterRegistry.CreateProfessionInstance(p.id, p.race, "hero" + seed, new Random(seed));
    static string Skills(GameCharacter h) => string.Join(",", h.skills.Select(s => s.id + "@" + s.level));
    // 同一角色和装备组合分别测试六种主题，统计满血挑战末层的胜率。
    public static void MeasureDungeonThemes()
    {
        string[][] careers = {
            new[] { "human_warrior", "human_mage_apprentice", "human_ranger" },
            new[] { "human_knight", "human_mage", "human_sharpshooter" },
            new[] { "human_beast_knight", "human_elemental_mage", "human_monster_hunter" },
            new[] { "human_templar_knight", "human_flame_archmage", "human_dragonslayer" }
        };
        int[] ranks = { 2, 4, 5, 6, 7 };
        const int samples = 80;
        int[,] victories = new int[DungeonThemes.Count, 5];
        int[] tested = new int[5];
        for (int seed = 0; tested.Any(n => n < samples); seed++)
        {
            int index = new System.Random(seed).Next(3, 8) - 3;
            if (tested[index] >= samples) continue;
            tested[index]++;
            UnityEngine.Random.InitState(3120 + seed);
            using var heroes = new GameWarband("sample", "sample");
            foreach (string id in careers[Math.Min(3, index)])
            {
                var hero = CharacterRegistry.CreateProfessionInstance(id, UnitRace.Human, id, new System.Random(8900 + seed));
                while (hero.level < 5) HeroGrowth.Gain(hero, HeroGrowth.Required(hero.rank, hero.level));
                foreach (var slot in hero.equipmentSlots)
                {
                    var item = EquipmentRegistry.Definitions.Where(d => d.rank == ranks[index])
                        .Select(d => d.CreateInstance()).First(slot.Accepts);
                    item.SetQuality(EquipmentQuality.Fine);
                    slot.SetHeroItem(item);
                }
                heroes.AddCharacter(hero);
            }
            for (int t = 0; t < DungeonThemes.Count; t++)
            {
                var dungeon = new AdventureSite(SiteKind.Dungeon, 0, seed, dungeonTheme: (DungeonTheme)t);
                using var defenders = dungeon.stages[index + 2].CreateDefenders(index + 3);
                using var fight = new BattleSystem(heroes, defenders, null, seed + 101);
                if (fight.RunToCompletion() == BattleStatus.LeftVictory) victories[t,index]++;
            }
        }
        for (int t = 0; t < DungeonThemes.Count; t++)
            Debug.Log($"THEME PASS {(DungeonTheme)t} / {samples}: " +
                string.Join(", ", Enumerable.Range(0, 5).Select(k => victories[t,k])));
    }

    public static void Run()
    {
        Check(jobs.Length == 99 && HeroSkills.CareerCount == 99 && HeroSkills.All.Count() == 201, "catalog");
        var learned = new HashSet<string>();
        foreach (var p in jobs)
        {
            Check(HeroSkills.Candidates(p.id).Count(d => !d.IsMastery) == new[] { 0, 0, 6, 10, 12 }[p.tier], p.id + " pool");
            var pool = HeroSkills.Candidates(p.id).Where(d => d.IsMastery).ToList();
            var categories = CharacterRegistry.HeroLoadout(p.id).Split(' ', '|').Distinct().ToList();
            Check(p.tier == 1 ? pool.Count == 0 : pool.Count == categories.Count + 1 &&
                pool.Any(d => d.art == 装备大师) && pool.All(d => d.art == 装备大师 || categories.Contains(d.category)), p.id + " mastery pool");
            foreach (var option in pool)
            {
                Check(HeroSkills.Find(option.id) == option && option.Value(p.tier) ==
                    (option.art == 装备大师 ? 5 + 5 * p.tier : 20 + 20 * p.tier), option.id);
                learned.Add(option.id);
            }
            for (int i = 0; i < 64; i++)
            {
                var h = Make(p, i);
                Check(h.skills.Count == p.tier && h.skills[0].id == HeroSkills.Signature(p.id).id, p.id + " slots");
                var defs = h.skills.Select(s => HeroSkills.Find(s.id)).ToArray();
                Check(h.physicalDamageReduction == 10 && h.magicDamageReduction == 10 &&
                    h.meleeDamageReduction == 0 && h.rangedDamageReduction == 0 && HeroBalance.Label(p.id) != "", p.id + " baseline");
                Check(defs.Count(d => d.IsMastery) <= 1 && defs.All(d => !d.IsMastery || pool.Contains(d)), p.id + " mastery");
                Check(defs.Distinct().Count() == p.tier && defs.Skip(1).GroupBy(d => d.kind)
                    .All(g => g.Count() <= (g.Key == HeroSkillKind.Active ? 1 : 2)), p.id + " cap");
                foreach (var d in defs) { learned.Add(d.id); Check(d.Detail(p.tier).Length > 10, d.id); }
                if (i != 0) continue;
                Check(h.maxHealth % 5 == 0 && h.attackEfficiency % 5 == 0, "rounded stats " + p.id);
                Check(h.level == 1 && h.experience == 0, "entry level " + p.id);
                var trained = h.Copy();
                int total = new[] { 0, 900, 1800, 3600, 6300 }[p.tier];
                Check(HeroGrowth.Gain(trained, total - 1) == total - 1 && trained.level == 9, "near cap " + p.id);
                Check(HeroGrowth.Gain(trained, 100) == 1 && trained.level == 10 && trained.experience == 0 &&
                    HeroGrowth.Gain(trained, 100) == 0, "level cap " + p.id);
                Check(trained.attackPower == h.attackPower + (h.attackType == AttackType.Magic ? 0 : 9) &&
                    trained.magicPower == h.magicPower + (h.attackType == AttackType.Magic ? 9 : 0) &&
                    trained.physicalDefense == h.physicalDefense + 9 && trained.magicDefense == h.magicDefense + 9 &&
                    trained.maxHealth == h.maxHealth && Skills(trained) == Skills(h), "level stats " + p.id);
                Check(Skills(h) == Skills(h.Copy()), "copy " + p.id);
                var snap = new PlayerTeamSystem.Snapshot();
                snap.rosters.Add(new PlayerTeamSystem.Roster { people = new List<GameCharacter> { h } });
                var saved = PlayerTeamSystem.Snapshot.Deserialize(snap.Serialize()).rosters[0].people[0];
                saved.Normalize();
                Check(Skills(saved) == Skills(h), "save " + p.id);
                if (p.id == "human_elite_swordsman")
                {
                    var legacy = h.Copy();
                    snap.rosters[0].people[0] = legacy;
                    legacy.heroBalanceVersion = 1;
                    legacy.maxHealth = 292;
                    legacy.health = 146;
                    var migrated = PlayerTeamSystem.Snapshot.Deserialize(snap.Serialize()).rosters[0].people[0];
                    migrated.Normalize();
                    Check(migrated.heroBalanceVersion == HeroBalance.Version && migrated.maxHealth == 370 &&
                        migrated.health == 185 && Skills(migrated) == Skills(h), "v1 injured hero");
                    legacy.heroBalanceVersion = 2;
                    legacy.maxHealth = 368;
                    legacy.attackEfficiency = 137;
                    legacy.health = 0;
                    legacy.Normalize();
                    Check(legacy.maxHealth == 370 && legacy.attackEfficiency == 135 && legacy.health == 0, "v2 fallen hero");
                }
                saved.skills.Clear();
                saved.Normalize();
                Check(saved.skills.Count == p.tier, "restore " + p.id);
                foreach (var branch in p.promotionIds)
                {
                    Check(!CharacterRegistry.TryPromoteHero(h, branch, out _), "early promotion " + branch);
                    var next = trained.Copy();
                    next.health -= 7;
                    Check(CharacterRegistry.TryPromoteHero(next, branch, out string note), p.id + note);
                    Check(next.maxHealth > h.maxHealth, "health growth " + p.id + " -> " + branch);
                    var direct = Make(jobs.Single(d => d.id == branch), 99);
                    Check(next.level == 1 && next.experience == 0 && next.attackPower == direct.attackPower &&
                        next.magicPower == direct.magicPower && next.physicalDefense == direct.physicalDefense &&
                        next.magicDefense == direct.magicDefense, "promotion growth " + branch);
                    Check(next.maxHealth - next.health == 7 && next.rank == p.tier + 1 && next.skills.Count == next.rank, "promotion " + branch);
                    for (int j = 1; j < p.tier; j++)
                        Check((h.skills[j].id == next.skills[j].id || defs[j].IsMastery &&
                            !HeroSkills.Candidates(next.professionId).Contains(defs[j]) && HeroSkills.Find(next.skills[j].id).art == 装备大师)
                            && h.skills[j].level + 1 == next.skills[j].level, "carry " + p.id);
                    Check(!CharacterRegistry.TryPromoteHero(next, branch, out _), "reroll");
                }
            }
        }
        Check(learned.Count == 201, "reachable " + learned.Count);
        Check(HeroSkills.Get(导引箭).Chance(50) == 33.75f && HeroSkills.Get(导引箭).Chance(150) == 56.25f &&
            HeroSkills.Get(奥术跃火).Chance(50) == 40 && HeroSkills.Get(奋击).Chance(0) == 0, "morale");
        GrowthChecks();
        MasteryChecks();
        DecorationChecks();
        GemChecks();
        EdgeCases();
        ActiveChecks();
        Stress();
        Measure();
        Measure(true);
        Mixed();
        Debug.Log($"HERO_CHECK PASS {checks}");
    }
    static void GrowthChecks()
    {
        var warrior = Make(jobs.Single(p => p.id == "human_warrior"), 1);
        var knight = warrior.Copy();
        HeroGrowth.Gain(knight, 900);
        Check(knight.physicalDefense == 41 && CharacterRegistry.TryPromoteHero(knight, "human_knight", out _) &&
            knight.level == 1 && knight.experience == 0 && knight.physicalDefense == 36 &&
            knight.magicDefense == 30 && knight.attackPower == 40, "reset level bonuses on promotion");
        var mage = Make(jobs.Single(p => p.id == "human_mage_apprentice"), 2);
        var worker = CharacterRegistry.CreateCraftsman("worker", UnitRace.Human, new Random(4));
        Check(HeroGrowth.Gain(worker, 500) == 0 && worker.experience == 0, "artisan");
        using var heroes = new GameWarband("heroes", "heroes");
        using var weak = new GameWarband("target", "target");
        heroes.AddCharacter(warrior);
        heroes.AddCharacter(mage);
        var u = UnitRegistry.Units.First(a => a.rank == 1).Copy();
        weak.AddUnit(u, 1, 1);
        Check(HeroGrowth.Gain(mage, 55) == 55, "pre-battle experience");
        foreach (bool win in new[] { false, true })
        {
            using var encounter = new BattleEncounter(win ? heroes : weak, win ? weak : heroes,
                new BattleRules(), 555, Vector2Int.zero);
            for (int i = 0; i < 200 && !encounter.finished; i++) encounter.StepOnce();
            encounter.StepOnce();
            Check(encounter.resultStatus == (win ? BattleStatus.LeftVictory : BattleStatus.RightVictory), "growth battle");
            Check(warrior.level == 1 && warrior.experience == (win ? 7 : 0), "participant experience");
            Check(mage.level == (win ? 2 : 1) && mage.experience == (win ? 1 : 55), "participant level up");
            Check(encounter.Report.logLines.Count(line => line.Contains("本场击败 1 名敌人")) == (win ? 1 : 0), "defeat count");
            Check(encounter.Report.logLines.Count(line => line.Contains("战斗经验")) == (win ? 2 : 0), "growth report");
        }
        var snap = new PlayerTeamSystem.Snapshot();
        snap.rosters.Add(new PlayerTeamSystem.Roster { people = new List<GameCharacter> { mage } });
        var saved = PlayerTeamSystem.Snapshot.Deserialize(snap.Serialize()).rosters[0].people[0];
        saved.Normalize();
        Check(saved.level == 2 && saved.experience == 1 && saved.magicPower == mage.magicPower &&
            saved.physicalDefense == mage.physicalDefense, "save trained hero");
        var ranger = Make(jobs.Single(p => p.id == "human_ranger"), 3);
        heroes.AddCharacter(ranger);
        using (var encounter = new BattleEncounter(heroes, weak, new BattleRules(), 556, Vector2Int.zero))
        {
            for (int i = 0; i < 200 && !encounter.finished; i++) encounter.StepOnce();
            Check(warrior.experience == 11 && mage.experience == 5 && ranger.experience == 5,
                "13 xp split 4/4/5 with the extra point going to the least advanced hero");
        }
        using var mixed = new GameWarband("mixed", "mixed");
        mixed.AddUnit(u.Copy(), 10, 10);
        mixed.AddUnit(u.Copy(), 3, 3);
        mixed.AddUnit(UnitRegistry.Units.First(a => a.rank == 3).Copy(), 1, 1);
        mixed.AddCharacter(knight);
        using var battle = new BattleSystem(heroes, mixed, new BattleRules(), 777);
        battle.Start();
        var enemies = battle.GetActorsByTeam(BattleTeam.Right);
        void Reward(int count, int xp) => Check(HeroGrowth.VictoryExperience(battle, out int lost) == xp &&
            lost == count, "defeat weights " + count);
        Reward(0, 0);
        var stack = enemies.Single(a => a.stackCount == 10);
        stack.maxRecoveryRate = 100;
        stack.TakeDamage(stack.TotalShield + 5 * stack.unitMaxHealth, new Random(1), out _);
        Reward(5, 29);
        stack.Recover(stack.unitMaxHealth);
        Reward(4, 26);
        stack.isRouted = true;
        enemies.Single(a => a.stackCount == 3).health = 0;
        Reward(7, 34);
        enemies.Single(a => a.SourceFormation.unit?.rank == 3).health = 0;
        Reward(8, 43);
        enemies.Single(a => a.isCharacter).health = 0;
        Reward(9, 61);
    }
    // 控制职业、装备和技能，比较每档共鸣相对无装饰时的平均面板战力。
    // 面板不计主动冷却、技能触发率和守护等战术效果，不能直接推算胜率。
    public static void MeasureDecorations()
    {
        DecorationChecks();
        var heroes = jobs.Select(p => Make(p, 1)).ToList();
        var rankSeven = EquipmentRegistry.Definitions.Where(x => x.rank == 7).ToList();
        foreach (var hero in heroes)
        {
            hero.skills.Clear();
            foreach (var slot in hero.equipmentSlots)
            {
                slot.SetHeroItem(rankSeven.Select(d => d.CreateInstance()).First(slot.Accepts));
                slot.equippedItem.baseCombatStats = new EquipmentCombatStats
                    { health = 10, attackPower = 2, magicPower = 2, physicalDefense = 2, magicDefense = 2 };
            }
        }
        var baseline = heroes.Select(h => (float)h.CombatPower).ToArray();
        foreach (int count in new[] { 2, 4, 6 })
        {
            float previous = 0;
            for (int tier = 1; tier <= 4; tier++)
            {
                var deltas = new List<float>();
                foreach (var style in DecorationRegistry.Styles.Where(s => s.rank == tier))
                    for (int i = 0; i < heroes.Count; i++)
                    {
                        var hero = heroes[i];
                        for (int k = 0; k < count; k++) hero.equipmentSlots[k].equippedItem.SetDecorationStyle(style);
                        deltas.Add(100 * (hero.CombatPower / baseline[i] - 1));
                    }
                float mean = deltas.Average();
                Debug.Log($"DECORATION {count}pcs T{tier} mean {mean:F2}%");
                Check(mean > previous, $"decoration average {count}pcs T{tier}");
                previous = mean;
            }
        }
        Debug.Log($"DECORATION PASS {checks}");
    }

    public static void GemInfluenceChecks()
    {
        // 按单项属性从最低到最高的收益衡量影响。主副效果各按其上限归一化，
        // 假定每轮均有触发机会，长期发动频率考虑主动冷却，不模拟具体战况。
        var total = new double[3];
        int count = 0;
        var input = new GemAttributes();
        foreach (var gem in GemRegistry.Definitions)
        {
            var skill = gem.ability;
            double Score(int q, int l, int p)
            {
                input.quality = q;
                input.luster = l;
                input.pattern = p;
                var effect = skill.Bind(gem, input);
                double value = effect.value / (double)skill.max;
                if (skill.secondaryMax > 0) value += effect.secondary / (double)skill.secondaryMax;
                return skill.kind == HeroSkillKind.Attribute ? value :
                    value * effect.rate / (100.0 + effect.rate * skill.cooldown);
            }
            var influence = new double[3];
            const int lo = RawGemRules.MinAttributeValue, hi = RawGemRules.MaxAttributeValue;
            for (int x = lo; x <= hi; x += 10)
                for (int y = lo; y <= hi; y += 10)
                {
                    influence[0] += Score(hi, x, y) - Score(lo, x, y);
                    influence[1] += Score(x, hi, y) - Score(x, lo, y);
                    influence[2] += Score(x, y, hi) - Score(x, y, lo);
                }
            double sum = influence.Sum();
            for (int i = 0; i < 3; i++)
            {
                double share = 100 * influence[i] / sum;
                total[i] += share;
                Check(share >= 24 && share <= 43, "gem influence " + gem.id + " axis " + i + " " + share);
            }
            count++;
        }
        Check(count == 35 && total.All(v => v / count >= 31 && v / count <= 36), "overall gem influence");
        Debug.Log($"GEM INFLUENCE PASS {count} Q={total[0]/count:F2} L={total[1]/count:F2} P={total[2]/count:F2}");
    }

    public static void GemChecks()
    {
        GemInfluenceChecks();
        var worker = CharacterRegistry.CreateInstance("character_004");
        // 基础概率与火眼金睛分别验证，避免随机特质改变掷点范围。
        worker.trait = default;
        worker.AddProductionExperience(ArtisanGrowth.ExperienceForLevel(40));
        worker.skills.Clear();
        for (int tier = 1; tier <= 7; tier++)
        {
            worker.AddSkill(SkillRegistry.CreateInstance("production_processing_gem_" + tier, tier));
            var risk = new GemCutRisk(worker);
            Check(risk.tier == tier && risk.Chance == 34 - 4 * tier && risk.MinLoss == 9 - tier &&
                risk.MaxLoss == 27 - 3 * tier, "gem risk tier " + tier);
            Check(risk.Roll(200, (lo, hi) => lo == 0 ? risk.Chance - 1 : hi - 1) == 200 - risk.MaxLoss &&
                risk.Roll(200, (lo, hi) => risk.Chance) == 200 && risk.Roll(10, (lo, hi) => lo) == 10, "loss boundaries");
        }
        worker.trait = new CharacterTrait(TraitId.火眼金睛);
        var protectedRisk = new GemCutRisk(worker);
        Check(protectedRisk.ChanceFor(0)==4.2f &&
            protectedRisk.Roll(200,(lo,hi)=>lo==0?41:lo)==198 &&
            protectedRisk.Roll(200,(lo,hi)=>42)==200,"trait loss boundaries");
        worker.trait = default;
        GameItem Gem(int id, int value) => GemRegistry.CreateInstance("gem_" + id,
            new GemAttributes { quality = value, luster = value, pattern = value });
        Check(GemCraftingSystem.TryCreate(GemRegistry.Find("gem_25"),
            new[] { Gem(23, 200).ToInventoryItem(), Gem(23, 100).ToInventoryItem() }, worker,
            out var output, out var message, new QueueRolls(0, 2, 99, 0, 6).Next) &&
            output.gemAttributes.quality == 148 && output.gemAttributes.luster == 150 &&
            output.gemAttributes.pattern == 144 && message.Contains("质量−2、花纹−6"), "gem-only processing");
        var raw = ItemRegistry.CreateInstance("raw_gem_1");
        raw.rawGemAttributes = new RawGemAttributes { quality = 300, luster = 20, pattern = 10 };
        worker.skills.First(s => s.id == "production_processing_gem_1").level = 3;
        Check(GemCraftingSystem.TryCreate(GemRegistry.Find("gem_1"), new[] { raw.ToInventoryItem() },
            worker, out output, out _, (lo, hi) => lo) && output.gemAttributes.quality == 298 &&
            output.gemAttributes.luster == 22 && output.gemAttributes.pattern == 12 &&
            raw.rawGemAttributes.luster == 20, "raw cutting, retained bonus, clamping, no mutation");

        var h = Make(jobs.First(p => p.id == "human_hero"), 123);
        for (int i = 0; i < 6; i++)
        {
            var slot = h.equipmentSlots[i];
            var item = EquipmentRegistry.Definitions.Where(d => d.rank == 7)
                .Select(d => d.CreateInstance()).First(slot.Accepts);
            item.socketCount = 5;
            slot.SetHeroItem(item);
        }
        EquipmentItem Gear(int index) => h.equipmentSlots[index].equippedItem;
        int baseAttack = h.GetEquipmentCombatStats().attackPower;
        Gear(0).socketedGems.Add(Gem(1, 10));
        Gear(1).socketedGems.Add(Gem(1, 300));
        Gear(2).socketedGems.Add(Gem(4, 10));
        Gear(3).socketedGems.Add(Gem(4, 300));
        Gear(4).socketedGems.Add(Gem(2, 10));
        Gear(5).socketedGems.Add(Gem(2, 300));
        Check(Gear(0).GemSkills.Count == 1 && h.GemSkills.Count == 3 &&
            h.GemSkills.First(x => x.Ability.art == 炽刃).count == 2 &&
            h.GetEquipmentCombatStats().attackPower == baseAttack + 4 &&
            h.GemSkills.First(x => x.Ability.art == 吻火).value == 60 &&
            h.GemSkills.First(x => x.Ability.art == 日冕).value == 130, "merge across slots");
        var legacy = Gem(1, 140);
        Gear(4).socketedGems.Insert(0, legacy);
        Check(Gear(4).GemSkills.Count == 1 && Gear(4).SocketedGem.rank == 2, "one highest gem active");
        var snap = new PlayerTeamSystem.Snapshot();
        snap.rosters.Add(new PlayerTeamSystem.Roster { people = new List<GameCharacter> { h } });
        snap.rosters.Add(new PlayerTeamSystem.Roster { supplies = new List<InventoryItem> { Gear(4).Copy().ToInventoryItem() } });
        var restored = PlayerTeamSystem.Snapshot.Deserialize(snap.Serialize());
        var saved = restored.rosters[0].people[0];
        Check(restored.bag.Single().item.instanceId == legacy.instanceId &&
            restored.rosters[1].supplies.Count == 2 &&
            restored.rosters[1].supplies[0].equipment.socketedGems.Count == 1 &&
            PlayerTeamSystem.Snapshot.Deserialize(restored.Serialize()).bag.Count == 1, "legacy gem refunds");
        var fire = GemRegistry.Find("gem_5");
        var strong = fire.ability.Bind(fire, new GemAttributes { quality = 300, luster = 150, pattern = 150 });
        var even = fire.ability.Bind(fire, new GemAttributes { quality = 200, luster = 200, pattern = 200 });
        Check(strong.value == 152 && strong.rate == 39 && strong.secondary == 29 &&
            even.value == 143 && even.rate == 40 && even.secondary == 30,
            "same total, different power, chance and burn");
        saved.Normalize();
        Check(saved.GemSkills.Select(g => g.Describe()).SequenceEqual(h.GemSkills.Select(g => g.Describe())), "saved gems");
        saved.equipmentSlots[3].SetHeroItem(null);
        Check(saved.GemSkills.First(x => x.Ability.art == 日冕).value == 75, "fallback on unequip");
        saved.equipmentSlots[2].SetHeroItem(null);
        Check(saved.GemSkills.All(x => x.Ability.art != 日冕) && h.GemSkills.Count == 3, "no lingering skill");
        foreach (var slot in h.equipmentSlots) slot.equippedItem.socketedGems.Clear();
        h.skills.Clear();
        BattleActor Preview() => BattleActor.FromCharacter(h, BattleTeam.Left, 0);
        var beforeIce = Preview();
        Gear(0).socketedGems.Add(Gem(8, 300));
        var ice = Preview();
        Check(ice.shield == beforeIce.shield + 32 + Mathf.RoundToInt(ice.maxHealth * .07f) &&
            ice.SkillShield == 0 && ice.maxHealth == beforeIce.maxHealth, "ice wall at entry");
        Gear(1).socketedGems.Add(Gem(8, 10));
        Gear(2).socketedGems.Add(Gem(11, 300));
        var stackedIce = Preview();
        Check(stackedIce.maxHealth == beforeIce.maxHealth + 18 &&
            stackedIce.shield == beforeIce.shield + 44 + Mathf.RoundToInt(stackedIce.maxHealth * .10f),
            "stack ice walls using final max health");
        Gear(0).socketedGems.Clear();
        Gear(1).socketedGems.Clear();
        Gear(2).socketedGems.Clear();
        Check(Preview().shield == beforeIce.shield, "ice wall removed");
        Check(GemRegistry.Definitions.Select(g => g.ability.art).Distinct().Count() == 35, "35 different skills");
        foreach (var def in GemRegistry.Definitions)
        {
            var d = def.ability;
            var gem = GemRegistry.CreateInstance(def.id, new GemAttributes { quality = 300, luster = 300, pattern = 300 });
            var bound = d.Bind(def, gem.gemAttributes);
            Check(d.Bind(def, new GemAttributes { quality = 10, luster = 10, pattern = 10 }).value == d.min &&
                bound.value == d.max && bound.secondary == d.secondaryMax && bound.rate == d.maxChance &&
                BoundGemSkill.DescribeItem(gem).Contains(d.art.ToString()), def.id);
            Gear(0).socketedGems.Add(gem);
            if (d.kind == HeroSkillKind.Attribute)
            {
                var actual = h.GetEquipmentCombatStats();
                Gear(0).socketedGems.Clear();
                var expected = h.GetEquipmentCombatStats();
                expected.Add(d.stat, d.max);
                if (d.secondaryMax > 0) expected.Add(d.secondaryStat, d.secondaryMax);
                Check(expected.Format() == actual.Format(), "gem attribute " + def.id);
                continue;
            }
            Check(bound.Chance(0) == 0 && bound.Chance(100, 8, 5) == d.maxChance + 3 &&
                bound.Chance(50) < bound.Chance(100), "gem morale " + def.id);
            bool triggered = false;
            for (int seed = 0; seed < 12 && !triggered; ++seed)
            {
                using var left = new GameWarband("gems", "Gems");
                using var right = new GameWarband("enemy", "Enemy");
                using var battle = GemBattle(h, seed, left, right);
                var hero = battle.Actors[0];
                hero.criticalChance = d.trigger == GemTrigger.暴击 ? 100 : 0;
                if (d.trigger == GemTrigger.击杀)
                    foreach (var foe in battle.Actors.Skip(1)) { foe.health = 1; foe.shield = 0; }
                if (d.trigger == GemTrigger.反击 || d.trigger == GemTrigger.受击 || d.trigger == GemTrigger.危急)
                {
                    hero.shield = 0;
                    hero.health = hero.maxHealth / 2 + 1;
                    hero.meleeCounterCount = hero.rangedCounterCount = 2;
                    hero.meleeCounterEfficiency = hero.rangedCounterEfficiency = 100;
                    battle.Actors[1].attackCount = 1;
                    battle.Actors[1].attackPower = battle.Actors[1].magicPower = 30;
                }
                battle.ExecuteRound();
                triggered = battle.Events.Any(e => e.description.Contains("发动「" + d.art + "」"));
                if (!triggered) continue;
                if (d.art == 潮返)
                {
                    var extras = battle.Events.Where(e => e.sourceId == hero.runtimeId &&
                        e.type == BattleEventType.SkillTriggered && e.value > 0).ToList();
                    Check(extras.Count == 2 && extras.All(e => e.targetId == battle.Actors[1].runtimeId),
                        "both counter gem hits target the original attacker");
                }
                if (d.kind == HeroSkillKind.Active)
                    Check(battle.HeroSkillStatus(battle.Actors[0]).Contains(d.cooldown == 0 ? "下轮就绪" : $"冷却 {d.cooldown} 轮"), "gem cooldown " + d.art);
                if (d.art == 凝冰 || d.art == 冬幕 || d.art == 授勋 || d.art == 王命 || d.art == 霜衣 || d.art == 溯时 || d.art == 梦种)
                    Check(battle.Actors[0].SkillShield > 0, "gem shield " + d.art);
                if (d.art == 甘露 || d.art == 生息 || d.art == 吞光 || d.art == 归春)
                    Check(battle.Actors[0].RecoveredHealth > 0, "gem heal " + d.art);
            }
            Check(triggered, "gem trigger " + d.art);
            Gear(0).socketedGems.Clear();
        }
        h.skills.Add(HeroSkills.Get(导引箭).Create(4));
        h.skills.Add(HeroSkills.Get(奋击).Create(4));
        Gear(0).socketedGems.Add(Gem(4, 300));
        Gear(1).socketedGems.Add(Gem(4, 10));
        Gear(2).socketedGems.Add(Gem(34, 300));
        bool independent = false;
        for (int seed = 0; seed < 12 && !independent; ++seed)
        {
            using var left = new GameWarband("gems", "Gems");
            using var right = new GameWarband("enemy", "Enemy");
            using var battle = GemBattle(h, seed, left, right);
            battle.Actors[0].activeCooldownReduction = 1;
            battle.ExecuteRound();
            independent = new[] { 导引箭, 奋击, 日冕, 吞光 }.All(art =>
                battle.Events.Count(e => e.description.Contains("发动「" + art + "」")) == 1);
            Check(!battle.HeroSkillStatus(battle.Actors[0]).Contains("日冕   95%   冷却"), "gem CD reduction");
        }
        Check(independent, "two hero and two gem actives in one turn, duplicate ignored");
        h.skills.Clear();
        foreach (var slot in h.equipmentSlots) slot.equippedItem.socketedGems.Clear();
        Gear(0).socketedGems.Add(Gem(5, 300));
        Gear(1).socketedGems.Add(Gem(35, 300));
        Gear(2).socketedGems.Add(Gem(2, 300));
        Gear(3).socketedGems.Add(Gem(6, 300));
        Gear(4).socketedGems.Add(Gem(28, 300));
        Gear(5).socketedGems.Add(Gem(22, 300));
        bool rewound = false;
        for (int seed = 0; seed < 12 && !rewound; seed++)
        {
            using var left = new GameWarband("gems", "Gems");
            using var right = new GameWarband("enemy", "Enemy");
            using var battle = GemBattle(h, seed, left, right);
            var hero = battle.Actors[0];
            hero.attackCount = 4;
            hero.criticalChance = 100;
            battle.ExecuteRound();
            Check(battle.Events.Count(e => e.description.Contains("发动「吻火」")) <= 1 &&
                !battle.Events.Any(e => e.description.Contains("发动「霜衣」") ||
                    e.description.Contains("发动「映月」") || e.description.Contains("发动「振心」")),
                "passives require a matching event and roll once per round");
            rewound = battle.Events.Any(e => e.description.Contains("「焚日」冷却缩短 2 回合"));
            if (rewound) Check(battle.HeroSkillStatus(hero).Contains("溯时   95%   冷却 2 轮") &&
                battle.HeroSkillStatus(hero).Contains("焚日   95%   下轮就绪"), "rewind cannot reset itself");
        }
        Check(rewound, "rewind longest cooldown");
        Debug.Log($"GEM SKILLS PASS {checks}");
    }

    sealed class QueueRolls
    {
        readonly Queue<int> values;
        public QueueRolls(params int[] rolls) => values = new Queue<int>(rolls);
        public int Next(int min, int max)
        {
            int value = values.Dequeue();
            Check(value >= min && value < max, "test roll outside range");
            return value;
        }
    }

    static BattleSystem GemBattle(GameCharacter h, int seed, GameWarband l, GameWarband r)
    {
        l.AddCharacter(h);
        for (int i = 0; i < 3; i++) r.AddUnit(UnitRegistry.Units[i].Copy(), 80, 80);
        var battle = new BattleSystem(l, r, new BattleRules { roundEndMoraleLoss = 0, moraleDamageRatio = 0 }, seed);
        battle.Start();
        foreach (var a in battle.Actors)
        {
            a.position = UnitPosition.Front;
            a.attackPower = a.magicPower = 10;
            a.meleeCounterCount = a.rangedCounterCount = 0;
            a.ActiveGuard = 100;
            a.attackCount = a.team == BattleTeam.Left ? 1 : 0;
        }
        var hero = battle.Actors[0];
        hero.skillChanceBonus = 100;
        hero.health = hero.maxHealth / 2;
        hero.morale = hero.maxMorale - 10;
        return battle;
    }

    static void DecorationChecks()
    {
        var styles = DecorationRegistry.Styles;
        Check(styles.Count == 27 && styles.Select(x => x.id).Distinct().Count() == 27, "decoration catalog");
        foreach (var style in styles)
        {
            Check(style.ResonanceFor(1) == null && style.ResonanceFor(2) == style.ResonanceFor(3) &&
                style.ResonanceFor(4) == style.ResonanceFor(5), style.id + " thresholds");
            var lines = new List<string>();
            style.AppendBonuses(lines);
            Check(lines.Count == 3 && lines.All(x => x.Length > 5), style.id + " descriptions");
            foreach (int count in new[] { 2, 4, 6 })
            {
                var b = style.ResonanceFor(count);
                bool rare = style.id.EndsWith("_7") && count == 6;
                Check(b.stats.health == 0 && b.attackCount == (rare && style.race == DecorationRace.Dwarf ? 1 : 0) &&
                    b.skillChance == (rare && style.race == DecorationRace.Human ? 8 : 0) &&
                    b.cooldownReduction == (rare && style.race == DecorationRace.Elf ? 1 : 0), style.id + " rare bonus");
            }
        }

        var h = Make(jobs.First(p => p.id == "human_hero"), 345);
        h.skills = new List<GameSkill> { HeroSkills.Get(装备大师).Create(4) };
        foreach (var slot in h.equipmentSlots)
        {
            slot.SetHeroItem(EquipmentRegistry.Definitions.Where(x => x.rank == 7)
                .Select(x => x.CreateInstance()).First(slot.Accepts));
            slot.equippedItem.baseCombatStats = new EquipmentCombatStats
                { health = 100, attackPower = 40, magicPower = 40, physicalDefense = 20, magicDefense = 20 };
        }
        BattleActor Wear(string id, int pieces = 6, string other = null)
        {
            for (int i = 0; i < h.equipmentSlots.Count; i++)
                h.equipmentSlots[i].equippedItem.SetDecorationStyle(DecorationRegistry.Find(i < pieces ? id : other));
            return BattleActor.FromCharacter(h, BattleTeam.Left, 0);
        }
        var plain = Wear(null);
        Check(plain.maxHealth == h.maxHealth + h.GetEquipmentCombatStats().health && Wear("deco_human_7", 1).maxHealth == plain.maxHealth, "single piece");
        var mixed = Wear("deco_elf_6", 4, "deco_human_7");
        Check(mixed.maxHealth == plain.maxHealth + Mathf.RoundToInt(h.maxHealth * .23f) &&
            mixed.shield == plain.shield + Mathf.RoundToInt(mixed.maxHealth * .06f) && mixed.skillChanceBonus == 0, "4+2 mixed");
        var dual = Wear("deco_human_5");
        Check(dual.attackPower == plain.attackPower + Mathf.RoundToInt(h.attackPower * .12f) &&
            dual.magicPower == plain.magicPower + Mathf.RoundToInt(h.magicPower * .12f) &&
            dual.physicalDefense == plain.physicalDefense + Mathf.RoundToInt(h.physicalDefense * .16f) &&
            dual.magicDefense == plain.magicDefense + Mathf.RoundToInt(h.magicDefense * .16f), "naked offense and defense");
        var crit = Wear("deco_dwarf_6");
        Check(crit.criticalChance == plain.criticalChance + 12 && crit.criticalDamage == plain.criticalDamage + 35, "critical stats");
        Check(Wear("deco_elf_5").rangedCounterRemaining == plain.rangedCounterRemaining + 1 &&
            Wear("deco_dwarf_5").meleeCounterRemaining == plain.meleeCounterRemaining + 1, "counters");
        h.skills.Add(HeroSkills.Get(安康).Create(4));
        var guard = Wear("deco_human_6");
        Check(guard.shield == plain.shield + 50 + Mathf.RoundToInt(guard.maxHealth * .12f) &&
            guard.UnitShield == guard.TotalShield, "two shields with passive HP");
        Check(Wear("deco_dwarf_7").attackCount == plain.attackCount + 1 &&
            Wear("deco_dwarf_7", 5).attackCount == plain.attackCount, "extra attack only at six pieces");
        var bonus = Wear("deco_human_7").skillChanceBonus;
        Check(bonus == 8 && HeroSkills.Get(导引箭).Chance(50, 10, bonus) == 31.75f &&
            HeroSkills.Get(追击).Chance(100, 0, bonus) == 43 && HeroSkills.Get(导引箭).Chance(0, 0, bonus) == 0 &&
            HeroSkills.Get(导引箭).Chance(100, 0, 99) == 95, "active and reactive probability");
        var cd = Wear("deco_elf_7").activeCooldownReduction;
        Check(cd == 1 && HeroSkills.Get(导引箭).Cooldown(cd) == 0 && HeroSkills.Get(月露).Cooldown(cd) == 0 &&
            HeroSkills.Get(全军齐步).Cooldown(cd) == 1, "active cooldown");
        h.skills = new List<GameSkill> { HeroSkills.Get(全军齐步).Create(4) };
        using var left = new GameWarband("sets", "Sets");
        using var right = new GameWarband("target", "Target");
        left.AddCharacter(h);
        right.AddUnit(UnitRegistry.Units[0].Copy(), 10, 10);
        using var battle = new BattleSystem(left, right, new BattleRules { roundEndMoraleLoss = 0 }, 27);
        battle.Start();
        foreach (var a in battle.Actors) a.attackCount = 0;
        for (int i = 0; i < 16 && !battle.Events.Any(e => e.description.Contains("发动「全军齐步」")); i++)
            battle.ExecuteRound();
        Check(battle.HeroSkillStatus(battle.Actors[0]).Contains("冷却 1 轮"), "actual active cooldown");
        battle.ExecuteRound();
        Check(!battle.HeroSkillStatus(battle.Actors[0]).Contains("冷却"), "ready after one skipped round");
    }
    static void MasteryChecks()
    {
        for (int rank = 2; rank <= 4; rank++)
        {
            var h = Make(jobs.First(p => p.tier == rank && CharacterRegistry.HeroLoadout(p.id).StartsWith("剑 剑")), 1);
            var category = HeroSkills.Get(剑类装备大师);
            foreach (var d in new[] { category, HeroSkills.Get(装备大师) })
            {
                h.skills[1] = d.Create(rank);
                for (int i = 0; i < 3; i++)
                {
                    var slot = h.equipmentSlots[i];
                    var item = EquipmentRegistry.Definitions.Where(def => def.rank == 1).Select(def => def.CreateInstance()).First(slot.Accepts);
                    slot.SetHeroItem(item);
                    slot.equippedCombatStatTotal = new EquipmentCombatStats { health = 100, attackPower = 20, criticalChance = 5 };
                }
                var bonus = (d == category ? 2 * (60 + 20 * (rank - 2)) : 3 * (15 + 5 * (rank - 2)));
                var stats = h.GetEquipmentCombatStats();
                Check(stats.health == 300 + bonus && stats.attackPower == 60 + bonus / 5 && stats.criticalChance == 15 + Mathf.FloorToInt(.05f * bonus + .5f), "mastery aggregation " + d.id);
                Check(h.GetEquipmentCombatStats().health == stats.health && h.equipmentSlots[0].equippedCombatStatTotal.health == 100, "no mutation");
                foreach (var slot in h.equipmentSlots) slot.SetHeroItem(null);
                Check(h.GetEquipmentCombatStats().IsEmpty, "unequip");
            }
        }
        var owner = Make(jobs.First(p => p.id == "human_hero"), 178);
        owner.skills = new List<GameSkill> { HeroSkills.Get(百战之刃).Create(4), HeroSkills.Get(剑类装备大师).Create(4) };
        var sword = EquipmentRegistry.Definitions.First(x => x.category == "剑" && x.rank == 1).CreateInstance();
        sword.magicCapacity = 20;
        sword.runeSlotCount = 7;
        sword.attributeBonus = .25f;
        var runes = "渡鸦 渡鸦 双狼 神驹".Split(' ').Select(name => RuneRegistry.Definitions.Single(r => r.displayName == name).CreateInstance()).ToArray();
        Check(RuneSocketSystem.TrySocketRunesDirect(sword, runes, out string error), error);
        owner.equipmentSlots[0].SetHeroItem(sword);
        Check(sword.ActiveResonances.Count > 0 && owner.GetEquipmentCombatStats().FormatParts()
            .SequenceEqual(sword.CombatStats.Scaled(2).FormatParts()), "real sword, quality, runes and resonance");
        Check(!owner.AddSkill(HeroSkills.Get(装备大师).Create(4)), "masteries mutually exclusive");
        var hero = Make(jobs.First(p => p.id == "human_elite_swordsman"), 91);
        HeroGrowth.Gain(hero, 1800);
        hero.skills[1] = HeroSkills.Get(长矛类装备大师).Create(2);
        Check(CharacterRegistry.TryPromoteHero(hero, "human_duel_master", out _) &&
              HeroSkills.Mastery(hero).art == 装备大师 && hero.skills[1].level == 2, "specialty conversion");
        var saved = Skills(hero);
        hero.heroBalanceVersion = 0; hero.health = 37; hero.maxHealth = 100; hero.physicalDamageReduction = 0; hero.morale = 63;
        hero.Normalize();
        Check(hero.health == Mathf.RoundToInt(.37f * hero.maxHealth) && hero.morale == 63 &&
            hero.physicalDamageReduction == 10 && Skills(hero) == saved, "migrate without reroll or free heal");
        var full = hero.health;
        hero.Normalize();
        Check(full == hero.health && hero.magicDamageReduction == 10, "migration idempotence");
    }
    static void EdgeCases()
    {
        var h = Make(jobs.First(p => p.id == "human_warrior"), 27);
        HeroGrowth.Gain(h, 900);
        var original = Skills(h);
        var slot = h.equipmentSlots[0];
        var next = ProfessionRegistry.FindPromotions(h.professionId);
        var preview = new GameCharacter();
        CharacterRegistry.ApplyProfessionEquipment(preview, next[1].id);
        var item = EquipmentRegistry.Definitions.Where(d => d.rank == 1).Select(d => d.CreateInstance())
            .First(x => slot.Accepts(x) && !preview.equipmentSlots.Exists(y => y.Accepts(x)));
        slot.SetHeroItem(item);
        Check(!CharacterRegistry.TryPromoteHero(h, next[1].id, out _) && h.rank == 1 &&
            slot.equippedItem == item && Skills(h) == original, "equipment rollback");
        slot.SetHeroItem(null);
        var helmet = h.equipmentSlots[1];
        var keep = EquipmentRegistry.Definitions.Where(d => d.rank == 1).Select(d => d.CreateInstance()).First(helmet.Accepts);
        helmet.SetHeroItem(keep);
        Check(CharacterRegistry.TryPromoteHero(h, next[1].id, out _) && h.equipmentSlots.Count(s => s.equippedItem == keep) == 1, "retain equipment");

        var old = h.Copy();
        old.skills = new List<GameSkill> { new GameSkill("combat_basic_training", "基础训练", SkillType.Combat) };
        var copy = old.Copy();
        old.Normalize();
        Check(Skills(copy) == Skills(old) && copy.skills.Count == 2, "stable legacy conversion");
        var caster = Make(jobs[0], 28);
        caster.skills = new List<GameSkill> { HeroSkills.Get(月露).Create(4) };
        using var l = new GameWarband("shield", "Shield");
        using var r = new GameWarband("dummy", "Target");
        l.AddCharacter(caster);
        var stack = UnitRegistry.Units[0].Copy();
        stack.maxHealth = stack.health = 20;
        stack.shield = 2;
        stack.maxRecoveryRate = 100;
        l.AddUnit(stack, 3, 3);
        r.AddUnit(UnitRegistry.Units[0].Copy(), 100, 100);
        using var battle = new BattleSystem(l, r, new BattleRules { moraleDamageRatio = 0, roundEndMoraleLoss = 0 }, 31);
        battle.Start();
        foreach (var a in battle.Actors) a.attackCount = 0;
        var patient = battle.Actors[1];
        for (int i = 0; i < 24 && patient.SkillShield == 0; i++) battle.ExecuteRound();
        Check(patient.SkillShield == 6 && patient.TotalShield == 12, "split shields " + patient.SkillShield);
        var rng = new Random(54);
        patient.TakeDamage(24, rng, out int shield);
        Check(shield == 4 && patient.TotalShield == 8 && patient.health == 40 && patient.WoundedCount == 1, "front shield");
        Check(battle.Heal(battle.Actors[0], patient, 20) == 20 && patient.TotalShield == 8 && patient.WoundedCount == 0, "revived shield");
        patient.TakeDamage(20, rng, out shield);
        Check(shield == 0 && patient.TotalShield == 8 && patient.health == 40, "no free shield");
        Check(battle.Heal(battle.Actors[0], patient, 100) == 20 && patient.RecoveredHealth == 40, "recovery budget");
        Check(battle.HeroSkillStatus(battle.Actors[0]).Contains("月露"), "cooldown tooltip");

        var trained = Make(jobs.First(p => p.tier == 4), 372);
        trained.skills = new List<GameSkill> { HeroSkills.Get(武艺).Create(4), HeroSkills.Get(强弦).Create(4) };
        var actor = BattleActor.FromCharacter(trained, BattleTeam.Left, 0);
        Check(actor.attackPower == trained.attackPower + Mathf.RoundToInt(trained.attackPower * .29f) &&
            actor.speed == trained.speed + 2 && actor.ActiveGuard == 0, "additive stats");
    }
    static void ActiveChecks()
    {
        var casts = new HashSet<HeroArt>();
        foreach (var d in HeroSkills.All.Where(x => x.kind == HeroSkillKind.Active))
        {
            var h = Make(jobs[0], 41);
            h.skills = new List<GameSkill> { d.Create(4) };
            using var l = new GameWarband("a", "A");
            using var r = new GameWarband("b", "B");
            l.AddCharacter(h);
            l.AddUnit(UnitRegistry.Units[0].Copy(), 60, 60);
            for (int i = 0; i < 3; i++) r.AddUnit(UnitRegistry.Units[i].Copy(), 60, 60);
            using var battle = new BattleSystem(l, r, new BattleRules { maxRounds = 50, moraleDamageRatio = 0, roundEndMoraleLoss = 0 }, 2026);
            battle.Start();
            foreach (var x in battle.Actors)
            {
                x.attackPower = x.magicPower = 1;
                x.criticalChance = 0;
                x.meleeCounterCount = x.rangedCounterCount = 0;
                if (x.runtimeId != 0) x.attackCount = 0;
                if (x.team == BattleTeam.Right) x.morale = x.maxMorale = 1000;
                x.position = UnitPosition.Front;
            }
            int last = -10;
            bool adjacent = false;
            for (int i = 0; i < 40 && battle.Status == BattleStatus.Running; i++)
            {
                foreach (var x in battle.Actors.Where(x => x.team == BattleTeam.Left))
                    x.health = Mathf.Max(1, x.StartingHealth - 20);
                battle.ExecuteRound();
            }
            foreach (var e in battle.Events.Where(e => e.sourceId == 0 && e.description.Contains("发动「" + d.art + "」")))
            {
                // 收魂仅在击倒时减冷却，本测试对面为高生命靶。
                Check(e.round - last > d.cooldown - (d.art == 长风无阻 ? 1 : 0), d.id + " CD " + e.round);
                adjacent |= e.round - last == 1;
                last = e.round;
                casts.Add(d.art);
                Check(battle.Events.Any(x => x.round == e.round && x.sourceId == 0 && x.type == BattleEventType.AttackHit), d.id + " normal");
            }
            Check(casts.Contains(d.art), d.id + " never cast");
            if (d.art == 奋击) Check(adjacent, "CD0");
        }
        Debug.Log("HERO_CHECK active=" + casts.Count);
    }
    static void Stress()
    {
        var rng = new Random(8321);
        for (int i = 0; i < 400; i++)
        {
            using var l = new GameWarband("a", "A");
            using var r = new GameWarband("b", "B");
            foreach (var side in new[] { l, r })
            {
                for (int j = 0; j < 3; j++) side.AddCharacter(Make(jobs[j == 0 ? i % 99 : rng.Next(99)], rng.Next()));
                for (int j = 0; j < 2; j++) side.AddUnit(UnitRegistry.Units[rng.Next(63)].Copy(), 5, 5);
            }
            using var battle = new BattleSystem(l, r, new BattleRules { maxRounds = 30 }, i);
            battle.RunToCompletion();
            foreach (var x in battle.Actors)
                Check(x.SkillShield >= 0 && x.SkillShield <= x.maxHealth * .35f + .01f && x.RecoveredHealth <= x.RecoveryLimit &&
                    x.health >= 0 && x.health <= x.StartingHealth && x.ActiveGuard >= 0, "stress " + i + " " + x.displayName);
        }
    }
    // 每个职业分别替换三种同阶同族满编兵种之一，双方交换位置，同种子再测一次禁用英雄技能。
    static void Mixed()
    {
        foreach (int count in new[] { 3, 6 })
            for (int tier = 1; tier <= 4; tier++)
            {
                int games = 0, win = 0, control = 0, draw = 0;
                foreach (var p in jobs.Where(p => p.tier == tier))
                {
                    var units = UnitRegistry.Units.Where(u => u.race == p.race && u.rank == tier + 3).ToArray();
                    for (int seed = 0; seed < 6; seed++)
                        for (int slot = 0; slot < 3; slot++)
                        {
                            using var full = new GameWarband("full", "满编");
                            using var mixed = new GameWarband("hero", "混编");
                            var h = Make(p, 8700 + seed);
                            for (int j = 0; j < count; j++)
                            {
                                var u = units[j % 3];
                                full.AddUnit(u.Copy(), u.maxFormationCount, u.maxFormationCount);
                                if (j == slot) mixed.AddCharacter(h);
                                else mixed.AddUnit(u.Copy(), u.maxFormationCount, u.maxFormationCount);
                            }
                            Check(mixed.CombatFormationCount == count && full.CombatFormationCount == count, "teams");
                            foreach (bool enabled in new[] { true, false })
                            {
                                if (!enabled) h.skills.Clear();
                                foreach (bool flip in new[] { true, false })
                                {
                                    using var fight = new BattleSystem(flip ? full : mixed, flip ? mixed : full, null, seed);
                                    var result = fight.RunToCompletion();
                                    if (enabled) { games++; if (result == BattleStatus.Draw) draw++; }
                                    if (result == (flip ? BattleStatus.RightVictory : BattleStatus.LeftVictory))
                                    {
                                        if (enabled) win++; else control++;
                                    }
                                }
                            }
                        }
                }
                Debug.Log($"HERO_CHECK {count}v{count} rank={tier} games={games} wins={win} control={control} draws={draw}");
            }
    }
    static void Measure(bool maxLevel = false)
    {
        string prefix = maxLevel ? "HERO_MAX" : "HERO_CHECK";
        for (int tier = 1; tier <= 4; tier++)
        {
            long hero = 0, plain = 0, army = 0;
            double damage = 0, baseDamage = 0;
            int duels = 0, duelsWon = 0, bareWins = 0, drawsSolo = 0;
            int games = 0, wins = 0, mirrorWins = 0, mirrors = 0, draws = 0;
            foreach (var p in jobs.Where(p => p.tier == tier))
                for (int seed = 0; seed < 24; seed++)
                {
                    var h = Make(p, 4100 + seed);
                    if (maxLevel) HeroGrowth.Gain(h, int.MaxValue);
                    var bare = h.Copy(); bare.skills.Clear();
                    using var l = new GameWarband("a", "A");
                    using var control = new GameWarband("c", "C");
                    l.AddCharacter(h); control.AddCharacter(bare);
                    foreach (bool flip in new[] { false, true })
                    {
                        using var match = new BattleSystem(flip ? control : l, flip ? l : control, null, seed);
                        match.RunToCompletion();
                        if (match.Status == (flip ? BattleStatus.RightVictory : BattleStatus.LeftVictory)) mirrorWins++;
                        mirrors++;
                    }
                    var units = UnitRegistry.Units.Where(u => u.rank == tier + 3 && u.race == p.race).ToList();
                    Check(units.Count == 3, "army " + p.id);
                    foreach (var u in units)
                    {
                        using var single = new GameWarband("soldier", "单兵");
                        single.AddUnit(u.Copy(), 1, 1);
                        foreach (var side in new[] { l, control })
                            foreach (bool flip in new[] { false, true })
                            {
                                using var duel = new BattleSystem(flip ? single : side, flip ? side : single, null, seed);
                                var result = duel.RunToCompletion();
                                if (side == l) { duels++; if (result == BattleStatus.Draw) drawsSolo++; }
                                if (result == (flip ? BattleStatus.RightVictory : BattleStatus.LeftVictory))
                                { if (side == l) duelsWon++; else bareWins++; }
                            }
                        using var r = new GameWarband("r", "R");
                        r.AddUnit(u.Copy(), u.maxFormationCount, u.maxFormationCount);
                        hero += l.CombatPower; plain += control.CombatPower; army += r.CombatPower;
                        foreach (var side in new[] { l, control })
                        {
                            using var match = new BattleSystem(side, r, null, seed);
                            match.RunToCompletion();
                            var victim = match.Actors[1];
                            double lost = 1.0 - victim.health / (double)victim.StartingHealth;
                            if (side == l)
                            {
                                games++;
                                if (match.Status == BattleStatus.LeftVictory) wins++;
                                if (match.Status == BattleStatus.Draw) draws++;
                                damage += lost;
                            }
                            else baseDamage += lost;
                        }
                    }
                }
            Check(duels > 0, "single soldier tests");
            Debug.Log($"{prefix} single={tier} games={duels} wins={duelsWon} control={bareWins} draws={drawsSolo}");
            Debug.Log($"{prefix} rank={tier} games={games} wins={wins} draws={draws} hero={hero / (double)games:F1} bare={plain / (double)games:F1} army={army / (double)games:F1} hp={damage * 100 / games:F3}% basehp={baseDamage * 100 / games:F3}% mirror={mirrorWins}/{mirrors}");
        }
    }
}
