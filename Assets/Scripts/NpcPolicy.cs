using System;
using System.Collections.Generic;
using UnityEngine;

public enum NpcStyle { Commercial, Industrial, Expansionist, Military, Defensive, Balanced }

public static class NpcPolicy
{
    public const int MaxArmies = 4;
    public const int CoreArmies = 2, CoreStacks = 3, ReserveStacks = 4;
    public const int MiningRadius = 18;
    public const int UpkeepDivisor = 40;
    public const int WarDays = 30, TruceDays = 18, ConsolidationDays = 10;
    public const int PurchaseInterval = 3;
    public const int UpgradeReserveDays = 2;
    public const int UpgradeUpkeepPercent = 90;
    private static readonly string[] Styles = { "商业型", "工业型", "扩张型", "军事型", "保守型", "均衡型" };
    public static string Label(NpcStyle style) => Styles[(int)style];

    public static int Distance(Vector2Int a, Vector2Int b)
    {
        int dx = a.x - b.x;
        int dz = a.y - (a.x >> 1) - b.y + (b.x >> 1);
        return Mathf.Max(Mathf.Abs(dx), Mathf.Max(Mathf.Abs(dz), Mathf.Abs(dx + dz)));
    }

    public static int Construction(WorldLocation city, CityBuildingPlan plan)
    {
        var owner = FactionRegistry.Find(city.ownerFactionId);
        if (owner == null) return 0;
        int score = 0;
        if (plan.Economy)
        {
            var preference = owner.style switch
            {
                NpcStyle.Commercial => CityBuildingKind.Caravan,
                NpcStyle.Industrial => CityBuildingKind.Forest,
                NpcStyle.Military or NpcStyle.Expansionist => CityBuildingKind.Pasture,
                _ => CityBuildingKind.Farm
            };
            if (preference == plan.kind) score += 22;
            if (owner.style == NpcStyle.Commercial) score += 22;
        }
        if (plan.Production && owner.style == NpcStyle.Industrial) score += 32;
        if (plan.kind == CityBuildingKind.Barracks && owner.style is NpcStyle.Military or NpcStyle.Defensive or NpcStyle.Expansionist)
            score += 34;
        return score;
    }

    public static int Aggression(NpcStyle style) => style switch
    {
        NpcStyle.Military => 80, NpcStyle.Expansionist => 65, NpcStyle.Balanced => 40,
        NpcStyle.Industrial => 28, NpcStyle.Commercial => 20, _ => 12
    };

    public static int Procurement(NpcStyle style) => style switch
    {
        NpcStyle.Industrial or NpcStyle.Military => 25, NpcStyle.Commercial => 10,
        NpcStyle.Expansionist => 15, _ => 20
    };

    public static int OrderWeight(NpcStyle style, MissionType type)
    {
        return style switch
        {
            NpcStyle.Industrial when type == MissionType.GarrisonEquipment => 3,
            NpcStyle.Commercial when type == MissionType.HeroEquipment => 3,
            NpcStyle.Military when type is MissionType.GarrisonEquipment or MissionType.ClearTeam => 2,
            NpcStyle.Defensive when type == MissionType.ClearCamp => 3,
            NpcStyle.Expansionist when type is MissionType.ClearTeam or MissionType.ClearCamp => 2,
            _ => 1
        };
    }

    // 支出以招募价为单位累加，合计后再除 40，余数滚入次日。
    public static long Payroll(IReadOnlyList<GameUnit> units, IReadOnlyList<GameCharacter> characters)
    {
        long cost = 0;
        foreach (var unit in units)
            if (!unit.OnLoan) cost += (long)unit.TotalUnitCount * unit.RecruitmentCost;
        foreach (var hero in characters)
            if (hero.Role == CharacterRole.Hero) cost += TavernRecruitmentSystem.HeroCost(hero);
        return cost;
    }

    public static long Power(MapWarband army)
    {
        long result = 0;
        foreach (var unit in army.Members)
            result += unit.EstimateFormationPower(unit.formationCount);
        foreach (var hero in army.Characters)
            result += hero.CombatPower;
        return result;
    }

    public static bool CanChallenge(long attack, long defense) => attack > 0 && attack * 10 >= defense * 9;
}
