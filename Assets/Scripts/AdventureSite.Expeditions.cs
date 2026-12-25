using System.Collections.Generic;
using UnityEngine;

public enum DungeonTheme { Blackforge, Frost, Forest, Sanctum, Arena, Void }

public static class DungeonThemes
{
    private static readonly (string name, string rule)[] themes =
    {
        ("黑炉兵工厂", "锅炉齐射 · 偶数轮每支炮组多攻击一次"),
        ("永冻王座", "寒潮 · 偶数轮英雄速度减半，守军获 5% 盾"),
        ("腐朽森林", "毒雾 · 偶数轮英雄各受 4% 最大生命伤害"),
        ("失落圣城", "圣泉 · 偶数轮治疗最虚弱守军 12% 生命"),
        ("血色竞技场", "血怒 · 半血以下守军每轮普攻增伤 40%"),
        ("虚空回廊", "断法 · 偶数轮英雄首次主动概率 −25 点")
    };
    public static int Count => themes.Length;
    public static string Name(DungeonTheme theme) => themes[(int)theme].name;
    public static string Rule(DungeonTheme theme) => themes[(int)theme].rule;
}

public sealed partial class AdventureSite
{
    public bool IsRecruitment => kind is SiteKind.DwarfExpedition or SiteKind.ElfRetreat
        or SiteKind.HumanExiles or SiteKind.MercenaryCamp;

    public sealed class RecruitOffer
    {
        public GameUnit unit;
        public bool hired;
        public int Price => unit.RecruitmentCost * unit.formationCount;
    }

    public readonly List<RecruitOffer> recruits = new();
    public int AvailableRecruits
    {
        get
        {
            int count = 0;
            foreach (var offer in recruits)
                if (!offer.hired) count++;
            return count;
        }
    }

    private void StockRecruits(int day)
    {
        UnitRace? race = kind switch
        {
            SiteKind.DwarfExpedition => UnitRace.Dwarf,
            SiteKind.ElfRetreat => UnitRace.Elf,
            SiteKind.HumanExiles => UnitRace.Human,
            _ => null
        };
        int rank = Mathf.RoundToInt(equipmentProgress?.Invoke() ?? 1f);
        var candidates = new List<GameUnit>();
        foreach (var unit in UnitRegistry.Units)
            if ((!race.HasValue || unit.race == race) && unit.rank >= rank - 2 && unit.rank <= rank + 1)
                candidates.Add(unit);

        recruits.Clear();
        int count = Mathf.Min(candidates.Count, random.Next(1, 4));
        for (int i = 0; i < count; i++)
        {
            var template = Pick(candidates);
            candidates.Remove(template);
            var unit = template.Copy();
            unit.formationCount = random.Next(1, unit.maxFormationCount + 1);
            unit.injuredCount = 0;
            recruits.Add(new RecruitOffer { unit = unit });
        }
        ReadyAt = day + Period;
    }

    public void RefreshMercenaries(float now)
    {
        if (kind != SiteKind.MercenaryCamp || now < ReadyAt) return;
        int day = (int)ReadyAt + Mathf.FloorToInt((now - ReadyAt) / Period) * Period;
        StockRecruits(day);
    }

    public bool Hire(RecruitOffer offer, float now, PlayerTeam team,
        ref int gold, out string message)
    {
        if (!IsRecruitment || now >= ReadyAt || offer == null || offer.hired || !recruits.Contains(offer))
        { message = "该编队已离开。"; return false; }
        if (team == null || team.IsBase || !team.IsDeployed || team.encounter != null || team.isMoving)
        { message = "请由停驻在此的队伍招募。"; return false; }
        if (team.CombatCount >= team.CombatCapacity && PlayerTeamSystem.RecruitRoom(team, offer.unit) < offer.unit.TotalUnitCount)
        { message = "战斗名额已满，请先回基地调整编队。"; return false; }
        if (gold < offer.Price) { message = "金币不足。"; return false; }
        if (PlayerTeamSystem.Reinforce(team, offer.unit.Copy()) != offer.unit.TotalUnitCount) { message = "无法加入此队伍。"; return false; }
        gold -= offer.Price;
        offer.hired = true;
        message = $"{offer.unit.displayName} ×{offer.unit.formationCount} 已加入{team.Name}。";
        return true;
    }

    public sealed class DungeonStage
    {
        public readonly List<GameUnit> guards = new();
        public GameCharacter enemyHero;
        public string name;
        public DungeonTheme theme;
        public int guardPercent;
        public int gold;
        public InventoryItem reward;
        public InventoryItem chest;
        public bool? awardedSupplies;
        public string awardedChestLabel;
        public bool HasReward => awardedSupplies == true || awardedChestLabel != null;
        public string SuppliesLabel => $"{gold:N0} 金币、" +
            (CitySupply.Basic(reward.item.type) ? $"{reward.displayName}（合入战利品）" : $"{reward.displayName} ×{reward.quantity}");
        public string RewardLabel => awardedSupplies != true
            ? awardedChestLabel ?? "未获得额外层奖"
            : awardedChestLabel == null ? SuppliesLabel : $"{SuppliesLabel}、{awardedChestLabel}";

        public GameWarband CreateDefenders(int floor)
        {
            var defenders = new GameWarband($"dungeon_{floor}", $"{DungeonThemes.Name(theme)} · 第 {floor} 层 {name}")
                { DungeonRule = theme };
            foreach (var guard in guards)
                defenders.AddUnit(guard.Copy(), guard.formationCount, guard.formationCount);
            if (enemyHero != null) defenders.AddCharacter(enemyHero.Copy());
            return defenders;
        }
    }

    public const int IntermediateSupplyChance = 50;
    public static double IntermediateChestChance(PlayerTeam team) => ArtisanGrowth.ChestChance(15, team);
    public const int MaxDungeonAttempts = 2;
    public int RecommendedHeroTier => Mathf.Clamp(stages.Count - 2, 0, 4);
    public int GuardTrainingPercent => stages.Count == 0 ? 0 : TrainingPercent(stages.Count);
    private static int TrainingPercent(int count) => count switch { 5 => 110, 6 => 145, 7 => 146, _ => 100 };
    private PlayerTeam challengingTeam;
    public readonly List<DungeonStage> stages = new();
    public int DungeonRank { get; private set; }
    public int ClearedStages { get; private set; }
    public DungeonStage CurrentStage => ClearedStages < stages.Count ? stages[ClearedStages] : null;
    public BattleEncounter DungeonBattle { get; private set; }
    public int AttemptsUsed { get; private set; }
    public bool AttemptActive => challengingTeam != null;
    public bool CanProgress => CurrentStage != null && (AttemptActive || AttemptsUsed < MaxDungeonAttempts);
    public string DungeonStatus => CurrentStage == null ? "已通关" :
        AttemptActive ? $"第 {AttemptsUsed}/{MaxDungeonAttempts} 次挑战中" :
        CanProgress ? $"剩余 {MaxDungeonAttempts - AttemptsUsed}/{MaxDungeonAttempts} 次" : "挑战次数已用尽";

    // 短路线保留教学层，长路线依次加入交叉火力、双前排，再挑战核心。
    private static readonly (string name, string hero, (string unit, int count)[] guards)[] BlackforgeRooms =
    {
        ("矿道哨站", null, new[] { ("dwarf_miner", 14), ("dwarf_gunner", 8) }),
        ("试炮场", null, new[] { ("dwarf_miner", 14), ("dwarf_cannon", 6) }),
        ("铆钉闸门", null, new[] { ("dwarf_warrior", 8), ("dwarf_cannon", 7) }),
        ("升降机房", "dwarf_mechanic_apprentice", new[] { ("dwarf_mine_cart", 7), ("dwarf_cannon", 5) }),
        ("交叉炮廊", null, new[] { ("dwarf_warrior", 8), ("dwarf_cannon", 4), ("dwarf_firework", 3) }),
        ("双闸堡垒", null, new[] { ("dwarf_longbeard", 4), ("dwarf_rune_warrior", 3), ("dwarf_cannon", 5) }),
        ("黑炉核心", "dwarf_steam_engineer", new[] { ("dwarf_longbeard", 4), ("dwarf_cannon", 3), ("dwarf_firework", 1) })
    };
    // 守军由主题和房间确定，3/4 层走短线，5–7 层保留各主题的核心房。
    public DungeonTheme Theme { get; private set; }
    public string ThemeRule => DungeonThemes.Rule(Theme);
    private static (string name, string hero, (string unit, int count)[] guards) Room(DungeonTheme theme, int room)
    {
        if (theme == DungeonTheme.Blackforge) return BlackforgeRooms[room];
        return (theme, room) switch
        {
            (DungeonTheme.Frost, 0) => ("雾凇关", null, new[] { ("dwarf_hound", 14), ("elf_sprite", 12) }),
            (DungeonTheme.Frost, 1) => ("冰河浅滩", null, new[] { ("elf_forest_wolf", 10), ("elf_charm_witch", 8) }),
            (DungeonTheme.Frost, 2) => ("霜牙巢", null, new[] { ("dwarf_warrior", 9), ("elf_huntress", 6) }),
            (DungeonTheme.Frost, 3) => ("凝霜殿", "human_mage", new[] { ("guard_001", 10), ("elf_huntress", 5) }),
            (DungeonTheme.Frost, 4) => ("冰晶桥", null, new[] { ("elf_warrior", 6), ("elf_sprite", 8), ("elf_raven_prophet", 3) }),
            (DungeonTheme.Frost, 5) => ("雪崩谷", null, new[] { ("dwarf_longbeard", 4), ("elf_centaur", 5), ("elf_raven_prophet", 4) }),
            (DungeonTheme.Frost, _) => ("永冻王座", "human_elemental_mage", new[] { ("elf_treant", 4), ("elf_huntress", 4), ("elf_elementalist", 1) }),

            (DungeonTheme.Forest, 0) => ("菌丝小径", null, new[] { ("elf_fairy", 15), ("elf_scout", 10) }),
            (DungeonTheme.Forest, 1) => ("毒蕈林", null, new[] { ("elf_forest_wolf", 10), ("elf_charm_witch", 9) }),
            (DungeonTheme.Forest, 2) => ("缠根洞", null, new[] { ("elf_young_warrior", 9), ("elf_huntress", 7) }),
            (DungeonTheme.Forest, 3) => ("腐叶池", "elf_druid", new[] { ("elf_forest_wolf", 8), ("elf_centaur", 5) }),
            (DungeonTheme.Forest, 4) => ("孢子洼地", null, new[] { ("elf_warrior", 5), ("elf_charm_witch", 6), ("elf_nature_spirit", 3) }),
            (DungeonTheme.Forest, 5) => ("枯木庭", null, new[] { ("elf_treant", 5), ("elf_warrior", 4), ("elf_raven_prophet", 4) }),
            (DungeonTheme.Forest, _) => ("腐朽之心", "elf_tree_guardian", new[] { ("elf_treant", 4), ("elf_nature_spirit", 3), ("elf_stag_knight", 1) }),

            (DungeonTheme.Sanctum, 0) => ("朝圣路", null, new[] { ("human_militia", 16), ("human_skirmisher", 10) }),
            (DungeonTheme.Sanctum, 1) => ("断钟楼", null, new[] { ("guard_001", 10), ("archer_001", 10) }),
            (DungeonTheme.Sanctum, 2) => ("白石门", null, new[] { ("human_legion_infantry", 9), ("human_ranger", 6) }),
            (DungeonTheme.Sanctum, 3) => ("洗礼堂", "human_priest", new[] { ("guard_001", 10), ("human_musketeer", 5) }),
            (DungeonTheme.Sanctum, 4) => ("圣像回廊", null, new[] { ("human_pikeman", 6), ("archer_001", 7), ("human_priest", 3) }),
            (DungeonTheme.Sanctum, 5) => ("禁卫墓园", null, new[] { ("human_crusader", 5), ("human_spellblade", 3), ("human_ranger", 5) }),
            (DungeonTheme.Sanctum, _) => ("失落圣坛", "human_archbishop", new[] { ("human_crusader", 4), ("human_musketeer", 4), ("human_priest", 1) }),

            (DungeonTheme.Arena, 0) => ("斗兽笼", null, new[] { ("human_thug", 15), ("dwarf_hound", 10) }),
            (DungeonTheme.Arena, 1) => ("铁网斗场", null, new[] { ("human_legion_infantry", 10), ("elf_forest_wolf", 8) }),
            (DungeonTheme.Arena, 2) => ("斧刃擂台", null, new[] { ("dwarf_warrior", 10), ("human_pikeman", 7) }),
            (DungeonTheme.Arena, 3) => ("决斗台", "human_elite_swordsman", new[] { ("elf_young_warrior", 8), ("elf_warrior", 5) }),
            (DungeonTheme.Arena, 4) => ("绞肉场", null, new[] { ("human_pikeman", 6), ("dwarf_hound", 8), ("elf_war_dancer", 2) }),
            (DungeonTheme.Arena, 5) => ("冠军之路", null, new[] { ("human_crusader", 5), ("dwarf_longbeard", 3), ("elf_centaur", 4) }),
            (DungeonTheme.Arena, _) => ("血冠擂台", "human_duel_master", new[] { ("human_spellblade", 4), ("elf_warrior", 4), ("dwarf_giant_butcher", 1) }),

            (DungeonTheme.Void, 0) => ("无声石阶", null, new[] { ("dwarf_probe_robot", 15), ("elf_sprite", 10) }),
            (DungeonTheme.Void, 1) => ("折光室", null, new[] { ("elf_young_warrior", 10), ("elf_charm_witch", 9) }),
            (DungeonTheme.Void, 2) => ("镜中门", null, new[] { ("dwarf_spider", 7), ("elf_charm_witch", 9) }),
            (DungeonTheme.Void, 3) => ("静默长廊", "elf_nature_mage", new[] { ("dwarf_mine_cart", 8), ("elf_huntress", 5) }),
            (DungeonTheme.Void, 4) => ("断法阶梯", null, new[] { ("elf_warrior", 5), ("elf_charm_witch", 6), ("dwarf_rune_warrior", 3) }),
            (DungeonTheme.Void, 5) => ("裂隙阵列", null, new[] { ("human_spellblade", 4), ("dwarf_spider", 5), ("elf_raven_prophet", 4) }),
            (DungeonTheme.Void, _) => ("虚空之眼", "human_arcane_mage", new[] { ("dwarf_rune_warrior", 4), ("elf_charm_witch", 5), ("elf_elementalist", 1) }),
            _ => throw new System.ArgumentOutOfRangeException(nameof(theme))
        };
    }

    private static readonly int[][] GuardPercents =
    {
        new[] { 59, 63, 68 },
        new[] { 99, 103, 108, 115 },
        new[] { 131, 137, 143, 149, 155 },
        new[] { 198, 205, 212, 219, 226, 243 },
        new[] { 202, 209, 216, 223, 230, 235, 259 }
    };

    // 按主题、总层数修正生命和攻效，保留各层递进。列的顺序为 3 至 7 层。
    private static readonly int[,] ThemeStrength =
    {
        {100, 100, 100, 100, 100}, // 黑炉
        {117, 108,  97,  95, 103}, // 永冻
        {115, 100, 106, 103, 104}, // 森林
        {118, 128, 108, 114, 113}, // 圣城
        {113, 107,  83,  80,  82}, // 竞技场
        {109, 113, 114, 109, 108}  // 虚空
    };

    private DungeonStage BuildStage(int count, int i, int seed)
    {
        bool core = i == count - 1 && count >= 5;
        var room = Room(Theme, core ? 6 : i);
        int percent = Mathf.RoundToInt(GuardPercents[count - 3][i] * ThemeStrength[(int)Theme, count - 3] / 100f);
        if (kind == SiteKind.Abyss) percent = Mathf.RoundToInt(percent * 1.15f);
        float training = TrainingPercent(count) / 100f;
        var stage = new DungeonStage { theme = Theme, name = room.name, guardPercent = percent };
        foreach (var (id, size) in room.guards)
        {
            if (core && count == 5 && stage.guards.Count == 2) break;
            var guard = UnitRegistry.CreateInstance(id);
            guard.formationCount = core && count == 5 && id == "dwarf_cannon" ? 4 : size;
            guard.injuredCount = 0;
            guard.health = guard.maxHealth = Mathf.Max(1, Mathf.RoundToInt(guard.maxHealth * percent / 100f));
            guard.attackPower = Mathf.RoundToInt(guard.attackPower * training);
            guard.magicPower = Mathf.RoundToInt(guard.magicPower * training);
            guard.physicalDefense = Mathf.RoundToInt(guard.physicalDefense * training);
            guard.magicDefense = Mathf.RoundToInt(guard.magicDefense * training);
            guard.attackEfficiency = Mathf.RoundToInt(guard.attackEfficiency * percent / 100f);
            stage.guards.Add(guard);
        }
        if (room.hero != null)
        {
            var hero = CharacterRegistry.CreateProfessionInstance(room.hero, ProfessionRegistry.Find(room.hero).race,
                $"dungeon_{seed}_{i}_hero", new System.Random(seed ^ (i + 1) * 3571));
            hero.health = hero.maxHealth = Mathf.RoundToInt(hero.maxHealth * percent / 100f);
            hero.attackPower = Mathf.RoundToInt(hero.attackPower * training);
            hero.magicPower = Mathf.RoundToInt(hero.magicPower * training);
            hero.physicalDefense = Mathf.RoundToInt(hero.physicalDefense * training);
            hero.magicDefense = Mathf.RoundToInt(hero.magicDefense * training);
            hero.attackEfficiency = Mathf.RoundToInt(hero.attackEfficiency * percent / 100f);
            stage.enemyHero = hero;
        }
        return stage;
    }

    internal void OpenAbyss(int seed)
    {
        if (kind != SiteKind.Abyss || DungeonBattle != null) return;
        LeaveDungeon();
        ClearedStages = AttemptsUsed = 0;
        stages.Clear();
        CreateDungeon(seed, DungeonTheme.Void);
    }

    private void CreateDungeon(int seed, DungeonTheme? theme, int? floorCount = null)
    {
        int count = kind == SiteKind.Abyss ? 7 : floorCount ?? random.Next(3, 8);
        // 层数、主题、层奖各用独立抽取。指定主题时也消耗同一抽。
        var rolledTheme = (DungeonTheme)random.Next(DungeonThemes.Count);
        Theme = theme ?? rolledTheme;
        int rank = kind == SiteKind.Abyss ? 7 : Mathf.Clamp(Mathf.RoundToInt(equipmentProgress?.Invoke() ?? 1f), 1, 7);
        DungeonRank = rank;
        for (int i = 0; i < count; i++)
        {
            bool last = i == count - 1;
            var stage = BuildStage(count, i, seed);
            stage.gold = (i + 1) * EconomyRules.RewardValue(rank);
            stage.chest = TreasureChest.Create(random.Next(3),
                last ? (random.Next(100) < 20 ? ChestSize.Huge : ChestSize.Large) :
                i == 0 ? ChestSize.Small : ChestSize.Medium, rank, random);
            stage.reward = last
                ? ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId).ToInventoryItem(5)
                : Material(rank).CreateInstance().ToInventoryItem(i + 2);
            stages.Add(stage);
        }
    }

    public void LeaveDungeon() => challengingTeam = null;

    public bool BeginStage(PlayerTeam team, Vector2Int tile, float now, BattleRules battleRules, out string message,
        System.Action<BattleSystem> beforeFirstRound = null, IReadOnlyCollection<GameCharacter> selected = null)
    {
        bool district=selected!=null;
        if (!district && now >= Expires) { message = "地下城已到期。"; return false; }
        if (!CanProgress) { message = DungeonStatus; return false; }
        if (DungeonBattle != null) { message = "地下城正在交战。"; return false; }
        if (team == null || (team.IsBase && !district) || team.encounter != null || team.isMoving || team.currentTile != tile)
        { message = "请在地下城入口停驻。"; return false; }
        if (AttemptActive && challengingTeam != team)
        { message = "请先让当前队伍离开地下城。"; return false; }
        GameWarband heroes = null;
        foreach (var person in team.Characters.Members)
        {
            if (!person.CanFight || selected!=null && !System.Linq.Enumerable.Contains(selected,person)) continue;
            heroes ??= new GameWarband($"heroes_{team.Number}", $"{team.Name} · 英雄");
            heroes.AddCharacter(person);
        }
        if (heroes == null)
        {
            message = "队伍中没有可出战的英雄。";
            return false;
        }

        var defenders = CurrentStage.CreateDefenders(ClearedStages + 1);
        DungeonBattle = new BattleEncounter(heroes, defenders, battleRules, random.Next(), tile, dungeon: this,
            beforeFirstRound: beforeFirstRound);
        // 点击进入时立即开战。同一队伍停留在地下城内可连续过层。
        if (!AttemptActive)
        {
            AttemptsUsed++;
            challengingTeam = team;
        }
        message = $"{heroes.displayName} 正在挑战{defenders.displayName}。{DungeonStatus}";
        return true;
    }

    public string ResolveStage(BattleEncounter encounter, InventorySystem bag, ref int gold, CraftBlessing blessing = null)
    {
        if (encounter == null || encounter != DungeonBattle || !encounter.finished) return null;
        DungeonBattle = null;
        if (encounter.resultStatus != BattleStatus.LeftVictory)
        {
            LeaveDungeon();
            return $"地下城第 {ClearedStages + 1} 层未通过，{DungeonStatus}。";
        }

        var stage = CurrentStage;
        ClearedStages++;
        bool last = CurrentStage == null;
        // 金币和材料共用一次判定。宝箱独立判定，只有掉箱率受寻宝影响。
        stage.awardedSupplies = last || random.Next(100) < IntermediateSupplyChance;
        if (stage.awardedSupplies.Value)
        {
            var prize = stage.reward.item.Copy().ToInventoryItem(stage.reward.quantity);
            if (CitySupply.Basic(prize.item.type)) encounter.BonusDrops.Add(prize);
            else bag.Receive(prize);
            gold += stage.gold;
        }
        if (last || random.NextDouble() * 100 < IntermediateChestChance(challengingTeam))
            stage.awardedChestLabel = TreasureChest.Award(bag, stage.chest, blessing);
        if (last) LeaveDungeon();
        string result = stage.HasReward ? "获得" + stage.RewardLabel : stage.RewardLabel;
        return $"第 {ClearedStages} 层胜利，{result}。" + (last ? "地下城已通关。" : "");
    }
}
