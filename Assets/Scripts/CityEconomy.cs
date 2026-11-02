using UnityEngine;

/// <summary>
/// 城市繁荣度到势力每日收入的换算。
/// 每日收入 = 繁荣度 × 4（1000 繁荣度 → 4000 金币/日，7000 → 28000 金币/日）。
/// 每日收入不随游戏模式缩放：快速模式与普通模式每天收入一致。
/// </summary>
public static class CityEconomy
{
    public const float NormalModeDayDurationSeconds = 240f;
    public const float FastModeDayDurationSeconds = 30f;
    public static float GameDayDurationSeconds = NormalModeDayDurationSeconds;

    public static int CalculateDailyIncome(int prosperity)
    {
        return Mathf.Max(0, prosperity) * 4;
    }
}
