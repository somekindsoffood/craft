using System.Collections.Generic;
using UnityEngine;

public static class BattleSimulationDemo
{
    public static BattleStatus RunSampleBattle(int randomSeed = 20260825, bool logEvents = true)
    {
        using (GameWarband left = CreateLeftWarband())
        using (GameWarband right = CreateRightWarband())
        using (var battle = new BattleSystem(left, right, CreateRules(), randomSeed))
        {
            if (logEvents)
            {
                Debug.Log($"[战斗演示] {left.displayName}：{DescribeWarband(left)}");
                Debug.Log($"[战斗演示] {right.displayName}：{DescribeWarband(right)}");
                battle.EventRaised += LogBattleEvent;
            }

            BattleStatus result = battle.RunToCompletion();
            if (logEvents)
            {
                Debug.Log($"[战斗演示] 战斗结束：{FormatStatus(result)}，回合数：{battle.Round}。");
                Debug.Log($"[战斗演示] 左方剩余活动单位：{CountActiveActors(battle, BattleTeam.Left)}，" +
                    $"右方剩余活动单位：{CountActiveActors(battle, BattleTeam.Right)}。");
            }

            return result;
        }
    }

    public static GameWarband CreateLeftWarband()
    {
        var warband = new GameWarband("demo_left", "曙光卫队");
        AddUnits(warband, "guard_001", 4, 25);
        AddUnits(warband, "archer_001", 3, 25);
        return warband;
    }

    public static GameWarband CreateRightWarband()
    {
        var warband = new GameWarband("demo_right", "荒原猎团");
        AddUnits(warband, "guard_001", 3, 25);
        AddUnits(warband, "archer_001", 4, 25);
        return warband;
    }

    private static void AddUnits(GameWarband warband, string unitId, int quantity, int maximumQuantity)
    {
        GameUnit unit = UnitRegistry.CreateInstance(unitId);
        if (unit == null || !warband.AddUnit(unit, quantity, maximumQuantity))
        {
            Debug.LogError($"[战斗演示] 无法添加单位：{unitId}。");
        }
    }

    private static BattleRules CreateRules()
    {
        return new BattleRules
        {
            maxRounds = 100,
            moraleDamageRatio = 0.25f,
            minimumDamage = 1,
            roundEndMoraleLoss = 2,
            collapseMoraleLoss = 2,
            collapseRandomTargetCount = 5,
            collapseSamePositionTargetCount = 2
        };
    }

    private static void LogBattleEvent(BattleEvent battleEvent)
    {
        Debug.Log($"[战斗演示] R{battleEvent.round} {battleEvent.description}");
    }

    private static int CountActiveActors(BattleSystem battle, BattleTeam team)
    {
        int count = 0;
        foreach (BattleActor actor in battle.Actors)
        {
            if (actor.team == team && actor.IsActive) count++;
        }

        return count;
    }

    private static string DescribeWarband(GameWarband warband)
    {
        var entries = new List<string>();
        foreach (WarbandEntry entry in warband.CombatFormations)
        {
            if (entry != null) entries.Add($"{entry.DisplayName} x{entry.quantity}");
        }

        return string.Join("、", entries);
    }

    private static string FormatStatus(BattleStatus status)
    {
        return status switch
        {
            BattleStatus.LeftVictory => "曙光卫队胜利",
            BattleStatus.RightVictory => "荒原猎团胜利",
            BattleStatus.Draw => "平局",
            _ => status.ToString()
        };
    }
}
