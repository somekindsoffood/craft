using System;
using System.Collections.Generic;
using UnityEngine;

// 收藏只记录装备图纸的制造结果。进度由各品质首次产出的记录推导，不单独存档。
public sealed class EquipmentCollection
{
    private static readonly int[] weights = { 3, 3, 4, 4, 5, 5, 6, 6, 7 };
    public static int QualityCount => weights.Length;
    public static int FirstCraftPoints(EquipmentQuality quality) => weights[(int)quality];
    public static readonly int PointsPerBlueprint = SumWeights();

    private static int SumWeights()
    {
        int total = 0;
        foreach (int weight in weights) total += weight;
        return total;
    }

    public sealed class RankProgress
    {
        internal readonly List<EquipmentDefinition> definitions = new();
        public IReadOnlyList<EquipmentDefinition> Blueprints => definitions;
        public int Points { get; internal set; }
        public long Produced { get; internal set; }
        public int TotalPoints => definitions.Count * PointsPerBlueprint;
        public float Completion => TotalPoints > 0 ? (float)Points / TotalPoints : 0f;
        public float ScoreBonus => Mathf.Min(0.5f, Completion);
    }

    private readonly Dictionary<string, int[]> counts = new();
    private readonly RankProgress[] ranks = new RankProgress[EquipmentQualityRules.MaxRank + 1];
    private int registered;

    public EquipmentCollection()
    {
        for (int rank = 1; rank < ranks.Length; rank++) ranks[rank] = new RankProgress();
    }

    public RankProgress ForRank(int rank)
    {
        // 注册表只追加图纸，所有已注册装备都计入分母，包括尚未获得的图纸。
        var all = EquipmentRegistry.Definitions;
        while (registered < all.Count)
        {
            var definition = all[registered++];
            ranks[definition.rank].definitions.Add(definition);
        }
        return ranks[EquipmentQualityRules.ClampRank(rank)];
    }

    public int Count(string id, EquipmentQuality quality) =>
        counts.TryGetValue(id, out var row) ? row[(int)quality] : 0;

    public long Total(string id)
    {
        if (!counts.TryGetValue(id, out var row)) return 0;
        long total = 0;
        foreach (int value in row) total += value;
        return total;
    }

    internal void Record(EquipmentDefinition definition, EquipmentQuality quality, int quantity)
    {
        if (quantity <= 0) return;
        if (!counts.TryGetValue(definition.id, out var row))
            counts[definition.id] = row = new int[QualityCount];
        int index = (int)quality;
        var rank = ForRank(definition.rank);
        if (row[index] == 0) rank.Points += FirstCraftPoints(quality);
        int added = Math.Min(quantity, int.MaxValue - row[index]);
        row[index] += added;
        rank.Produced += added;
    }

    internal string SaveCounts(string id) =>
        counts.TryGetValue(id, out var row) ? "|" + string.Join(",", row) : string.Empty;

    internal void LoadCounts(EquipmentDefinition definition, string field)
    {
        if (definition == null) return;
        string[] values = field.Split(',');
        for (int i = 0; i < Math.Min(values.Length, QualityCount); i++)
            if (int.TryParse(values[i], out int quantity) && quantity > 0)
                Record(definition, (EquipmentQuality)i, quantity);
    }
}
