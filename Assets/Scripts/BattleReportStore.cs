using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 一场战斗的战报：包含双方名称、结果与完整战斗日志。
/// </summary>
[Serializable]
public sealed class BattleReport
{
    public struct Strength
    {
        public int participants, dead, wounded, downedHeroes;
        public int Losses => dead + wounded + downedHeroes;

        internal void Include(BattleActor actor)
        {
            if (actor.StartingHealth <= 0) return;
            if (actor.isCharacter)
            {
                participants++;
                if (!actor.IsAlive) downedHeroes++;
                return;
            }
            participants += actor.stackCount;
            dead += actor.DeadCount;
            wounded += actor.WoundedCount;
        }
        public string Summary => $"参战 {participants}   损失 {Losses}    阵亡 {dead}   负伤 {wounded}   英雄倒下 {downedHeroes}";
    }
    public Strength player, opponent;
    public string title;
    public string leftName;
    public string rightName;
    public string resultText;
    public int totalRounds;
    public readonly List<string> logLines = new();

    public BattleReport(string reportTitle, string left, string right, string result, int rounds)
    {
        title = reportTitle;
        leftName = left;
        rightName = right;
        resultText = result;
        totalRounds = rounds;
    }

    public void AddLine(string line)
    {
        if (!string.IsNullOrEmpty(line)) logLines.Add(line);
    }
}

/// <summary>
/// 历史战报存储：保存所有已发生的战斗日志。
/// </summary>
public static class BattleReportStore
{
    private static readonly List<BattleReport> reports = new();

    public static IReadOnlyList<BattleReport> Reports => reports;

    internal static void RestoreReports(List<BattleReport> saved)
    {
        reports.Clear();
        if (saved != null) reports.AddRange(saved);
    }

    public static BattleReport AddReport(string leftName, string rightName, string resultText,
        int totalRounds)
    {
        string title = $"{leftName} 对战 {rightName}";
        var report = new BattleReport(title, leftName, rightName, resultText, totalRounds);
        reports.Add(report);
        if (reports.Count > 50)
        {
            reports.RemoveAt(0);
        }
        return report;
    }
}
