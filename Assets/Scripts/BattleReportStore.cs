using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 一场战斗的战报：包含双方名称、结果与完整战斗日志。
/// </summary>
[Serializable]
public sealed class BattleReport
{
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
