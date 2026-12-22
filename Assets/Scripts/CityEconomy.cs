using UnityEngine;

/// <summary>
/// 城市繁荣度到势力每日收入的换算。
/// 每日收入 = 繁荣度 × 3.6（1000 繁荣度 → 3600 金币/日，7000 → 25200 金币/日）。
/// 每日收入不随游戏模式缩放：快速模式与普通模式每天收入一致。
/// </summary>
public static class CityEconomy
{
    public const float NormalModeDayDurationSeconds = 240f;
    public const float FastModeDayDurationSeconds = 30f;
    public static float GameDayDurationSeconds = NormalModeDayDurationSeconds;

    public static int NetIncome(int amount) => (int)((amount * 9L + 5) / 10);

    public static int CalculateDailyIncome(int prosperity)
    {
        return NetIncome(Mathf.Max(0, prosperity) * 4);
    }
}
