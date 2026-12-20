using System;
using System.Collections.Generic;
using UnityEngine;

// 每行从 +0 起依次列出整数百分比。结算与工匠界面直接读取同一张表。
public static class CraftBonusRules
{
    public static readonly string[] Skills = { ArtisanGrowth.Reinforce, ArtisanGrowth.Socket,
        ArtisanGrowth.Mana, ArtisanGrowth.RuneSlot, ArtisanGrowth.Decoration };

    private static readonly int[][] standard =
    {
        new[] { 100 },
        new[] { 70, 30 },
        new[] { 55, 30, 15 },
        new[] { 40, 30, 20, 10 },
        new[] { 30, 25, 20, 15, 10 },
        new[] { 20, 25, 20, 15, 12, 8 }
    };

    private static readonly int[][] mana =
    {
        new[] { 100 },
        new[] { 70, 16, 9, 5 },
        new[] { 55, 15, 12, 9, 6, 3 },
        new[] { 40, 14, 12, 10, 9, 7, 5, 3 },
        new[] { 30, 12, 11, 10, 9, 8, 7, 6, 4, 3 },
        new[] { 20, 11, 10, 10, 9, 9, 8, 7, 6, 5, 3, 2 }
    };

    public static string Label(string id) => id switch
    {
        ArtisanGrowth.Reinforce => "强化点",
        ArtisanGrowth.Socket => "凹槽等级",
        ArtisanGrowth.Mana => "魔力上限",
        ArtisanGrowth.RuneSlot => "符文槽",
        ArtisanGrowth.Decoration => "装饰点",
        _ => throw new ArgumentException(id)
    };

    private static int[] Row(string id, int level) =>
        (id == ArtisanGrowth.Mana ? mana : standard)[Mathf.Clamp(level, 0, 5)];

    public static int Maximum(string id, int level) => Row(id, level).Length - 1;

    public static int Chance(string id, int level, int amount)
    {
        int[] row = Row(id, level);
        return amount >= 0 && amount < row.Length ? row[amount] : 0;
    }

    public static int Roll(string id, int level, int percentile)
    {
        int[] row = Row(id, level);
        for (int i = 0; i < row.Length; i++)
        {
            percentile -= row[i];
            if (percentile < 0) return i;
        }
        throw new ArgumentOutOfRangeException(nameof(percentile));
    }

    // 工位技能视图会复用。入队时只保存各项最高等级，不保留视图引用。
    public static int[] Snapshot(GameCharacter worker)
    {
        if (worker == null) return null;
        int[] levels = new int[Skills.Length];
        for (int i = 0; i < levels.Length; i++)
            levels[i] = worker.GetSkillLevel(Skills[i], SkillType.Production);
        return levels;
    }

    public static string Apply(EquipmentItem gear, int[] levels, Func<int> roll = null)
    {
        if (levels == null) return string.Empty;
        var gains = new List<string>();
        for (int i = 0; i < Skills.Length; i++)
        {
            if (levels[i] <= 0) continue;
            string id = Skills[i];
            int gained = Roll(id, levels[i], roll?.Invoke() ?? UnityEngine.Random.Range(0, 100));
            if (gained == 0) continue;
            switch (id)
            {
                case ArtisanGrowth.Reinforce: gear.processingPoints += gained; break;
                case ArtisanGrowth.Socket:
                    gained = Mathf.Min(gained, EquipmentProcessingRules.MaxSocketLevel - gear.SocketLevel);
                    gear.socketCount = gear.SocketLevel + gained;
                    break;
                case ArtisanGrowth.Mana:
                    gained = Mathf.Min(gained, EquipmentProcessingRules.MaxMagicValue - gear.magicCapacity);
                    gear.magicCapacity += gained;
                    break;
                case ArtisanGrowth.RuneSlot:
                    gained = Mathf.Min(gained, EquipmentProcessingRules.MaxRuneSlotCount - gear.runeSlotCount);
                    gear.runeSlotCount += gained;
                    break;
                case ArtisanGrowth.Decoration: gear.decorationPoints += gained; break;
            }
            if (gained > 0) gains.Add($"{Label(id)} +{gained}");
        }
        return gains.Count == 0 ? string.Empty : "  " + string.Join("、", gains);
    }
}
