using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 地图上的一场交战：双方在地块上遭遇后进入交战状态，
/// 战斗在后台按节奏推进，玩家可点击交战标记进入战斗界面查看。
/// </summary>
public sealed class BattleEncounter : IDisposable
{
    public BattleSystem Battle { get; }
    public string leftName;
    public string rightName;
    public Vector2Int tile;
    public bool finished;
    public BattleStatus resultStatus = BattleStatus.NotStarted;

    // 后台运行时的行动推进节奏
    private float nextActionTime;
    private readonly int wearSeed;
    private readonly List<string> logLines = new();

    public IReadOnlyList<string> LogLines => logLines;
    public int Round => Battle?.Round ?? 0;
    public int LeftFormationCount => Battle?.LeftWarband?.CombatFormations.Count ?? 0;
    public int RightFormationCount => Battle?.RightWarband?.CombatFormations.Count ?? 0;
    public GameWarband LeftWarband => Battle?.LeftWarband;
    public GameWarband RightWarband => Battle?.RightWarband;
    public BattleReport Report { get; private set; }
    public bool IsArena => LeftWarband?.id == "arena-player";

    /// <summary>玩家方每个编队的战损结算结果（key = sourceId）。</summary>
    public readonly Dictionary<string, (int remaining, int injured)> PlayerCasualties = new();
    public readonly Dictionary<string, (int remaining, int injured)> RightCasualties = new();
    public CampInstance SourceCamp { get; }
    public MapWarband SourceWarband { get; }
    public WorldLocation EventLocation { get; }
    public AdventureSite Dungeon { get; }
    public string DungeonResult { get; internal set; }

    public BattleEncounter(GameWarband left, GameWarband right, BattleRules rules, int randomSeed,
        Vector2Int encounterTile, CampInstance sourceCamp = null, MapWarband sourceWarband = null,
        AdventureSite dungeon = null, WorldLocation eventLocation = null,
        Action<BattleSystem> beforeFirstRound = null)
    {
        wearSeed = randomSeed ^ 0x46A92E7;
        leftName = left.displayName;
        rightName = right.displayName;
        tile = encounterTile;
        SourceCamp = sourceCamp;
        SourceWarband = sourceWarband;
        Dungeon = dungeon;
        EventLocation = eventLocation;

        Battle = new BattleSystem(left, right, rules, randomSeed);
        Battle.EventRaised += OnBattleEvent;
        Battle.Start();
        if (Battle.Status == BattleStatus.Running)
        {
            beforeFirstRound?.Invoke(Battle);
            Battle.BeginRound();
        }
        else
        {
            Complete(Battle.Status);
        }

        nextActionTime = Time.time + 1f;
    }

    /// <summary>
    /// 后台按 1 秒一个单位行动的节奏推进。
    /// </summary>
    public void Tick()
    {
        if (finished || Battle == null) return;

        if (Time.time < nextActionTime) return;

        StepOnce();
        nextActionTime = Time.time + 1f;
    }

    internal void Resume(float clockShift)
    {
        nextActionTime += clockShift;
        Battle.EventRaised += OnBattleEvent;
        Battle.RestoreShieldHandlers();
    }

    internal void StepOnce()
    {
        if (finished || Battle == null) return;

        if (Battle.Status != BattleStatus.Running)
        {
            Complete(Battle.Status);
            return;
        }

        if (Battle.Phase == BattlePhase.WaitingForNextRound || Battle.Phase == BattlePhase.RoundStart)
        {
            Battle.BeginRound();
            if (Battle.Status != BattleStatus.Running)
            {
                Complete(Battle.Status);
                return;
            }
        }

        Battle.AdvanceOneAction();
        if (Battle.Status != BattleStatus.Running)
        {
            Complete(Battle.Status);
        }
    }

    private void OnBattleEvent(BattleEvent battleEvent)
    {
        if (battleEvent == null) return;
        string line = battleEvent.round > 0
            ? $"R{battleEvent.round}  {battleEvent.description}"
            : battleEvent.description;
        logLines.Add(line);
        if (logLines.Count > 500)
        {
            logLines.RemoveRange(0, logLines.Count - 500);
        }
    }

    private void Complete(BattleStatus status)
    {
        if (finished) return;
        finished = true;
        resultStatus = status;
        string resultText = status switch
        {
            BattleStatus.LeftVictory => $"{leftName} 获胜！",
            BattleStatus.RightVictory => $"{rightName} 获胜！",
            BattleStatus.Draw => "战斗平局",
            _ => "战斗结束"
        };
        logLines.Add($"== {resultText} ==");
        ResolvePlayerCasualties();
        if (status == BattleStatus.LeftVictory) AwardHeroExperience();
        // 竞技场按场次重建战斗状态。保留经验，不让本场的损坏或负伤带回地图。
        if (!IsArena) SettleEquipment(Battle, new System.Random(wearSeed), logLines.Add);
        SaveReport(resultText);
        // 地下城和地点事件临时战队持有各自的背包纹理。战报和战斗画面仍保留参战者数据。
        ReleaseTemporaryWarbands();
    }

    internal readonly List<InventoryItem> BonusDrops = new();
    private bool dropsDelivered;

    public string AwardVictoryDrops(InventorySystem bag, System.Random rng, PlayerTeam team = null,
        BattleLoot.ContractBonus contractBonus=BattleLoot.ContractBonus.None)
    {
        if (dropsDelivered || !finished || resultStatus != BattleStatus.LeftVictory || bag == null) return null;
        dropsDelivered = true;
        void Write(string line)
        {
            logLines.Add(line);
            Report?.AddLine(line);
        }
        var message = BattleLoot.Deliver(Battle, bag, rng, Write, BonusDrops, team,contractBonus);
        Write(message);
        return message;
    }

    private void AwardHeroExperience()
    {
        var heroes = new List<GameCharacter>();
        foreach (var actor in Battle.Actors)
        {
            if (actor.team == BattleTeam.Left && actor.isCharacter && actor.StartingHealth > 0)
                heroes.Add(actor.SourceFormation.character);
        }
        if (heroes.Count == 0) return;
        int reward = HeroGrowth.VictoryExperience(Battle, out int defeated);
        int share = reward / heroes.Count;
        int remainder = reward % heroes.Count;
        heroes.Sort(HeroGrowth.CompareProgress);
        logLines.Add($"本场击败 {defeated} 名敌人，{heroes.Count} 名参战英雄平分 {reward} 点经验。");
        for (int i = 0; i < heroes.Count; i++)
        {
            var hero = heroes[i];
            int level = hero.level;
            int earned = HeroGrowth.Gain(hero, hero.trait.Experience(share + (i < remainder ? 1 : 0)));
            if (earned == 0) continue;
            string progress = level == hero.level ? "" : $"，升至 {hero.level} 级";
            if (hero.level == HeroGrowth.MaxLevel && hero.rank < 4) progress += "，可转职";
            logLines.Add($"{hero.displayName} 获得 {earned} 战斗经验{progress}。");
        }
    }

    // 每名士兵倒下时已做一次独立判定，只结算战斗结束时仍未被救回的伤员。
    private void ResolvePlayerCasualties()
    {
        PlayerCasualties.Clear();
        RightCasualties.Clear();
        foreach (BattleActor actor in Battle.Actors)
        {
            if (string.IsNullOrEmpty(actor.sourceId)) continue;
            var target = actor.team == BattleTeam.Left ? PlayerCasualties : RightCasualties;
            target[actor.sourceId] = (actor.RemainingStackCount, actor.WoundedCount);
        }
    }

    // 只处理实际参战者，在战损缩编前按入场件数结算。模拟战本身不修改原队伍。
    internal static void SettleEquipment(BattleSystem battle, System.Random rolls, Action<string> report = null)
    {
        if (battle.Round <= 0) return;
        foreach (var actor in battle.Actors)
        {
            var entry = actor.SourceFormation;
            if (entry == null || actor.StartingHealth <= 0) continue;
            if (entry.unit != null)
            {
                var unit = entry.unit;
                foreach (var slot in unit.equipmentSlots)
                {
                    int lost = slot.ApplyWear(battle.Round, unit.formationCount);
                    if (lost > 0) report?.Invoke($"{actor.sideName} · {unit.displayName} 的{slot.CategoryLabel}损坏 {lost} 件，剩余 {slot.equippedQuantity} 件。");
                }
            }
            else if (entry.character != null)
            {
                foreach (var slot in entry.character.equipmentSlots)
                    if (slot.ActiveItem != null && slot.RollHeroBreakage(battle.Round, rolls.NextDouble()))
                        report?.Invoke($"{actor.sideName} · {entry.character.displayName} 的{slot.equippedItem.DecoratedName}已损坏，修复需要 {slot.equippedItem.RepairCost:N0} 金币。");
            }
        }
    }

    private void SaveReport(string resultText)
    {
        Report = BattleReportStore.AddReport(leftName, rightName, resultText, Round);
        foreach (var actor in Battle.Actors)
        {
            if (actor.team == BattleTeam.Left) Report.player.Include(actor);
            else Report.opponent.Include(actor);
        }
        foreach (string line in logLines)
        {
            Report.AddLine(line);
        }
    }

    private void ReleaseTemporaryWarbands()
    {
        if (Dungeon == null && EventLocation == null) return;
        LeftWarband?.Dispose();
        RightWarband?.Dispose();
    }

    public void Dispose()
    {
        if (!finished) ReleaseTemporaryWarbands();
        if (Battle != null)
        {
            Battle.EventRaised -= OnBattleEvent;
            Battle.Dispose();
        }
    }
}
