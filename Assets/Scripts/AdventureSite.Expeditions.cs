using System.Collections.Generic;
using UnityEngine;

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

    public bool Hire(RecruitOffer offer, float now, PlayerTeamSystem roster, PlayerTeam team,
        ref int gold, out string message)
    {
        if (!IsRecruitment || now >= ReadyAt || offer == null || offer.hired || !recruits.Contains(offer))
        { message = "该编队已离开。"; return false; }
        if (team == null || team.IsBase || !team.IsDeployed || team.encounter != null || team.isMoving)
        { message = "请由停驻在此的队伍招募。"; return false; }
        if (team.CombatCount >= roster.CombatCapacity)
        { message = "战斗名额已满，请先回基地调整编队。"; return false; }
        if (gold < offer.Price) { message = "金币不足。"; return false; }
        if (!team.Units.AddUnit(offer.unit.Copy())) { message = "无法加入此队伍。"; return false; }
        gold -= offer.Price;
        offer.hired = true;
        message = $"{offer.unit.displayName} ×{offer.unit.formationCount} 已加入{team.Name}。";
        return true;
    }

    public sealed class DungeonStage
    {
        public GameUnit guard;
        public int gold;
        public InventoryItem reward;
        public InventoryItem chest;
        public bool? awarded;
        public string RewardLabel => $"{gold:N0} 金币、{reward.displayName} ×{reward.quantity}、{chest.displayName}";
    }

    public const int IntermediateRewardChance = 50;
    public readonly List<DungeonStage> stages = new();
    public int DungeonRank { get; private set; }
    public int ClearedStages { get; private set; }
    public DungeonStage CurrentStage => ClearedStages < stages.Count ? stages[ClearedStages] : null;
    public BattleEncounter DungeonBattle { get; private set; }

    private void CreateDungeon(float? enemyStrength)
    {
        int count = random.Next(1, 8);
        // 地点档位决定每层掉落。NPC 强度只用于生成守军。
        int rank = Mathf.Clamp(Mathf.RoundToInt(equipmentProgress?.Invoke() ?? 1f), 1, 7);
        DungeonRank = rank;
        int enemyTier = Mathf.Clamp(Mathf.RoundToInt(enemyStrength ?? rank), 1, 7);
        var guards = new List<GameUnit>();
        foreach (var unit in UnitRegistry.Units)
            if (unit.rank == (enemyTier + 1) / 2) guards.Add(unit);
        for (int i = 0; i < count; i++)
        {
            var guard = Pick(guards).Copy();
            guard.formationCount = Mathf.Min(guard.maxFormationCount, 1 + (i + 1) / 2);
            guard.injuredCount = 0;
            stages.Add(new DungeonStage
            {
                guard = guard,
                gold = (i + 1) * EconomyRules.RewardValue(rank),
                chest = TreasureChest.Create(random.Next(3),
                    i == count - 1 ? (random.Next(100) < 20 ? ChestSize.Huge : ChestSize.Large) :
                    i == 0 ? ChestSize.Small : ChestSize.Medium, rank, random),
                reward = i == count - 1
                    ? ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId).ToInventoryItem(5)
                    : Material(rank).CreateInstance().ToInventoryItem(i + 2)
            });
        }
    }

    public bool BeginStage(PlayerTeam team, Vector2Int tile, float now, BattleRules battleRules, out string message,
        System.Action<BattleSystem> beforeFirstRound = null)
    {
        if (CurrentStage == null || now >= Expires || DungeonBattle != null)
        { message = "当前无法挑战此层。"; return false; }
        if (team == null || team.IsBase || team.encounter != null || team.isMoving || team.currentTile != tile)
        { message = "请在地下城入口停驻。"; return false; }
        GameWarband heroes = null;
        foreach (var person in team.Characters.Members)
        {
            if (!person.CanFight) continue;
            heroes ??= new GameWarband($"heroes_{team.Number}", $"{team.Name} · 英雄");
            heroes.AddCharacter(person);
        }
        if (heroes == null)
        {
            message = "队伍中没有可出战的英雄。";
            return false;
        }

        var defenders = new GameWarband($"dungeon_{ClearedStages}", $"地下城 · 第 {ClearedStages + 1} 层");
        var guard = CurrentStage.guard.Copy();
        defenders.AddUnit(guard, guard.formationCount, guard.formationCount);
        DungeonBattle = new BattleEncounter(heroes, defenders, battleRules, random.Next(), tile, dungeon: this,
            beforeFirstRound: beforeFirstRound);
        message = $"{heroes.displayName} 正在挑战{defenders.displayName}。";
        return true;
    }

    public string ResolveStage(BattleEncounter encounter, InventorySystem bag, ref int gold, int rewardBonus = 0)
    {
        if (encounter == null || encounter != DungeonBattle || !encounter.finished) return null;
        DungeonBattle = null;
        if (encounter.resultStatus != BattleStatus.LeftVictory)
            return $"地下城第 {ClearedStages + 1} 层未通过，可重新挑战。";

        var stage = CurrentStage;
        ClearedStages++;
        stage.awarded = CurrentStage == null || random.Next(100) < IntermediateRewardChance + rewardBonus;
        if (stage.awarded != true) return $"第 {ClearedStages} 层胜利，本层没有奖励。";
        // 背包会拆分堆叠，独立交付，已通关层的奖励记录保持原数量。
        var prize = stage.reward.item.Copy().ToInventoryItem(stage.reward.quantity);
        bag.Receive(prize);
        bag.Receive(stage.chest);
        gold += stage.gold;
        return $"第 {ClearedStages} 层胜利，获得{stage.RewardLabel}。" + (CurrentStage == null ? "地下城已通关。" : "");
    }
}
