using System;
using UnityEngine;

// 只观察世界中的活动，用于估算 NPC 相对强度。不能用于玩家解锁、发奖或品质计算。
[Serializable]
public sealed class CampaignProgress
{
    private static readonly int[] thresholds = { 0, 150, 450, 950, 1700, 2700, 4100, 5000 };
    public double elapsedSeconds;
    public double activity;
    // 旧存档的试制记录仅供首次迁移。新进度独立保存在 Snapshot.holyTrials。
    [System.Runtime.Serialization.OptionalField] internal int holyAttempts;
    [System.Runtime.Serialization.OptionalField] internal bool holyCrafted;
    public int strongestCraft;

    // 基准每小时行动 60 分、时间 40 分。纯等待不会独立提高发展度。
    public float Points => (float)(activity + Math.Min(activity, elapsedSeconds / 90d));
    private int Tier => Stage(Points);
    private static int Stage(float points)
    {
        int tier = 1;
        while (tier < 7 && points >= thresholds[tier]) tier++;
        return tier;
    }

    public void Gather(int rank) => activity += EconomyRules.MiningSeconds(rank) / 60d;
    public void Win(int rank) => activity += 3d * Relevance(rank);
    public void Deliver(int rank, float ratio) => activity += 4d * Relevance(rank) * Mathf.Clamp01(ratio);
    private double Relevance(int rank) => 1d / (1 + Mathf.Max(0, Tier - rank));

    private static float Curve(float points)
    {
        int n = Stage(points);
        return Mathf.Min(7f, n + Mathf.InverseLerp(thresholds[n - 1], thresholds[n], points));
    }

    public float ReferenceStrength => Mathf.Clamp(Curve(Points) * 0.8f + Mathf.Max(1, strongestCraft) * 0.2f,
        Mathf.Max(1, Tier - 0.5f), Tier + 0.5f);

    public float NpcStrength(float localStrength)
    {
        float player = ReferenceStrength;
        float time = Curve((float)(elapsedSeconds / 36d));
        float target = 0.60f * player + 0.25f * localStrength + 0.15f * time;
        return Mathf.Clamp(target, Mathf.Max(1, player - 0.75f), Mathf.Min(7, player + 0.75f));
    }

    public void CompleteCraft(EquipmentItem item, float duration)
    {
        activity += duration / 48d * Relevance(item.rank);
        strongestCraft = Mathf.Max(strongestCraft, item.rank);
    }
}
