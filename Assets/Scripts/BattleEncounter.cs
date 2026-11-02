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
    private readonly List<string> logLines = new();

    public IReadOnlyList<string> LogLines => logLines;
    public int Round => Battle?.Round ?? 0;
    public int LeftFormationCount => Battle?.LeftWarband?.CombatFormations.Count ?? 0;
    public int RightFormationCount => Battle?.RightWarband?.CombatFormations.Count ?? 0;
    public GameWarband LeftWarband => Battle?.LeftWarband;
    public GameWarband RightWarband => Battle?.RightWarband;
    public BattleReport Report { get; private set; }

    /// <summary>玩家方每个编队的战损结算结果（key = sourceId）。</summary>
    public readonly Dictionary<string, (int remaining, int injured)> PlayerCasualties = new();
    public readonly Dictionary<string, (int remaining, int injured)> RightCasualties = new();
    public CampInstance SourceCamp { get; }
    public MapWarband SourceWarband { get; }

    public BattleEncounter(GameWarband left, GameWarband right, BattleRules rules, int randomSeed,
        Vector2Int encounterTile, CampInstance sourceCamp = null, MapWarband sourceWarband = null)
    {
        leftName = left.displayName;
        rightName = right.displayName;
        tile = encounterTile;
        SourceCamp = sourceCamp;
        SourceWarband = sourceWarband;

        Battle = new BattleSystem(left, right, rules, randomSeed);
        Battle.EventRaised += OnBattleEvent;
        Battle.Start();
        if (Battle.Status == BattleStatus.Running)
        {
            Battle.BeginRound();
        }
        else
        {
            Complete(Battle.Status);
        }

        nextActionTime = Time.realtimeSinceStartup + 1f;
    }

    /// <summary>
    /// 后台按 1 秒一个单位行动的节奏推进。
    /// </summary>
    public void Tick()
    {
        if (finished || Battle == null) return;

        if (Time.realtimeSinceStartup < nextActionTime) return;

        StepOnce();
        nextActionTime = Time.realtimeSinceStartup + 1f;
    }

    private void StepOnce()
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
        SaveReport(resultText);
    }

    /// <summary>
    /// 战斗结束后结算玩家方战损：战斗中损失的单位按负伤率分摊，
    /// 一部分永久损失，另一部分进入负伤状态。
    /// 例如损失20个单位、负伤率60%：12个永久损失（无法回复），
    /// 剩余8个进入负伤状态（在城市休息后可回复）。
    /// </summary>
    private void ResolvePlayerCasualties()
    {
        PlayerCasualties.Clear();
        RightCasualties.Clear();
        if (Battle == null) return;

        foreach (BattleActor actor in Battle.Actors)
        {
            if (actor.isCharacter) continue;
            if (string.IsNullOrEmpty(actor.sourceId)) continue;

            int initialCount = Mathf.Max(1, actor.stackCount);
            int remainingCount = actor.IsAlive ? actor.RemainingStackCount : 0;
            int lostCount = Mathf.Clamp(initialCount - remainingCount, 0, initialCount);

            // 负伤率：injuryRate 表示损失单位中进入负伤状态的比例
            int injuryRate = Mathf.Clamp(actor.injuryRate, 0, 100);
            int injured = Mathf.RoundToInt(lostCount * injuryRate / 100f);

            // 可继续战斗 = 未损失的单位；负伤 = 损失单位中可回复的部分
            Dictionary<string, (int remaining, int injured)> target =
                actor.team == BattleTeam.Left ? PlayerCasualties : RightCasualties;
            target[actor.sourceId] = (remainingCount, injured);
        }

        // Heroes are single actors and use the same source-id contract as units.
        foreach (BattleActor actor in Battle.Actors)
        {
            if (!actor.isCharacter || string.IsNullOrEmpty(actor.sourceId)) continue;
            int remaining = actor.IsAlive ? 1 : 0;
            Dictionary<string, (int remaining, int injured)> target =
                actor.team == BattleTeam.Left ? PlayerCasualties : RightCasualties;
            target[actor.sourceId] = (remaining, 0);
        }
    }

    private void SaveReport(string resultText)
    {
        Report = BattleReportStore.AddReport(leftName, rightName, resultText, Round);
        foreach (string line in logLines)
        {
            Report.AddLine(line);
        }
    }

    public void Dispose()
    {
        if (Battle != null)
        {
            Battle.EventRaised -= OnBattleEvent;
            Battle.Dispose();
        }
    }
}
