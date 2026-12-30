using UnityEngine;

// 顺序与科技页及存档一致。六种工艺的顺序与 BlacksmithFunction 相同。
public enum Technology
{
    Teams, Combat, Heroes, Craftsmen,
    Forging, Crafting, Processing, Socketing, Enchanting, Decoration, Counter,
    // 只在末尾追加。每位神明的第三项同时提升充能速度和储量。
    ForgeQuality, ForgeUses, ForgeCharge,
    BattleUses, BattlePower, BattleCharge,
    AbundanceDuration, AbundancePrice, AbundanceCharge,
    LuckDuration, LuckChance, LuckCharge,
    Construction, GuildContracts, GuildBoard, MaterialStacks, WarehouseSlots, Logistics,
    MilitaryPoints, ArtisanPoints
}

public sealed class GlobalTechnology
{
    public const int Count = (int)Technology.ArtisanPoints + 1;
    internal System.Action<Technology> PointResearched;
    internal int MilitaryLimit => DistrictCalendar.BaseMilitary + this[Technology.MilitaryPoints];
    internal int ArtisanLimit => DistrictCalendar.BaseArtisan + this[Technology.ArtisanPoints];
    public const int DivineCount = (int)Technology.LuckCharge - (int)Technology.ForgeQuality + 1;
    public static Technology ChargeTech(BlessingKind kind) => kind switch
    {
        BlessingKind.Forge => Technology.ForgeCharge,
        BlessingKind.Battle => Technology.BattleCharge,
        BlessingKind.Abundance => Technology.AbundanceCharge,
        BlessingKind.Luck => Technology.LuckCharge,
        _ => throw new System.ArgumentOutOfRangeException(nameof(kind))
    };

    private int[] capacity = new int[Count];
    public GlobalTechnology()
    {
        for (int i = 0; i < Count; i++) capacity[i] = Initial((Technology)i);
    }

    // 整体世界存档会直接还原旧长度的数组。新增科技从各自初始值起算。
    internal void UpgradeGuildCapacity()
    {
        int old=capacity.Length;
        if (old>=Count) return;
        System.Array.Resize(ref capacity, Count);
        for (int i=old;i<Count;i++) capacity[i]=Initial((Technology)i);
    }

    internal void MigrateStationLevels()
    {
        // 旧档锻造和制作自带一个免费栏位，其余四项从首栏开始付费。
        foreach (var key in new[]{Technology.Forging,Technology.Crafting})
            capacity[(int)key]=Mathf.Max(0,capacity[(int)key]-1);
    }

    // 旧档各分支可能已经独立升级。新工位沿用其中最高等级，不叠加突破上限。
    internal void MergeStationLevels()
    {
        void Inherit(Technology station,Technology source) =>
            capacity[(int)station]=Mathf.Max(capacity[(int)station],capacity[(int)source]);
        capacity[(int)Technology.Counter]=Mathf.Max(2,capacity[(int)Technology.Counter]);
        Inherit(Technology.Forging,Technology.Crafting);
        Inherit(Technology.Forging,Technology.Socketing);
        Inherit(Technology.Processing,Technology.Socketing);
        Inherit(Technology.Enchanting,Technology.Decoration);
    }

    public static Technology Station(BlacksmithFunction function) =>
        Technology.Forging + (int)BlacksmithFunctionRules.Station(function);
    internal static int Initial(Technology tech) => tech switch
    {
        Technology.Counter => 2,
        Technology.GuildContracts => 1,
        Technology.GuildBoard => 3,
        Technology.Combat => 5,
        Technology.Forging or Technology.Crafting or Technology.Processing or Technology.Socketing or Technology.Enchanting or Technology.Decoration => 0,
        _ when tech >= Technology.ForgeQuality => 0,
        _ => 1
    };
    public static bool IsTeamCapacity(Technology tech) =>
        tech is Technology.Combat or Technology.Heroes or Technology.Craftsmen;

    // 全局数组保留三项旧索引以兼容存档，实际容量只读写目标队伍。
    public int this[Technology tech] => Level(tech);
    public int Level(Technology tech, PlayerTeam team = null) => tech switch
    {
        Technology.Combat => team?.CombatCapacity ?? 0,
        Technology.Heroes => team?.HeroCapacity ?? 0,
        Technology.Craftsmen => team?.CraftsmanCapacity ?? 0,
        _ => capacity[(int)tech]
    };

    public static int Limit(Technology tech) => tech switch
    {
        Technology.GuildContracts or Technology.GuildBoard or Technology.Logistics => 5,
        Technology.MaterialStacks or Technology.WarehouseSlots => 10,
        Technology.Teams => 4,
        Technology.Combat => WarbandLimits.Combat,
        Technology.Heroes => WarbandLimits.Heroes,
        Technology.Craftsmen => WarbandLimits.Craftsmen,
        Technology.Counter => BlacksmithCounter.Capacity,
        _ when tech >= Technology.ForgeQuality => 2,
        _ => BlacksmithWorkshopSystem.MaxWorkers
    };

    // 保留每格价格，旧档接近上限时只收剩余名额的费用。
    private static readonly int[] combatCosts =
    {
        1_000, 1_500,  2_000,
        2_500, 3_000,  3_500,
        4_000, 5_000,  6_000,
        6_500, 7_500,  8_000,
        9_000, 10_000, 11_000
    };

    // 按已研究的产能等级索引，三个工位均免费开放。
    private static readonly int[] logisticsCosts = { 2000, 5000, 10000, 20000, 40000 };

    // 日结用整数百分比，未满一金币的部分结转至次日。
    internal const int PayrollScale = 100;
    internal const int LogisticsStep = 5;
    internal int PayrollFactor => PayrollScale - LogisticsStep * this[Technology.Logistics];
    internal static int LegacyPayrollFraction(int fraction) => fraction * PayrollScale / 1024;
    private static readonly int[] storageCosts = { 1000, 2000, 3500, 5500, 8000, 12000, 18000, 25000, 35000, 50000 };
    private static readonly int[] stationCosts = { 1_000, 5_000, 20_000, 50_000 };
    private static readonly int[] counterCosts = { 0, 5_000, 10_000, 20_000, 40_000, 80_000 };

    internal static int Step(Technology tech) => tech == Technology.Combat ? 3 : 1;

    public int ResearchGain(Technology tech, PlayerTeam team = null)
    {
        if (IsTeamCapacity(tech) && (team == null || team.IsBase)) return 0;
        return Mathf.Min(Step(tech), Limit(tech) - Level(tech, team));
    }

    public int ResearchCost(Technology tech, PlayerTeam team = null)
    {
        int gain = ResearchGain(tech, team);
        if (gain == 0) return 0;
        int current = Level(tech, team);
        if (tech == Technology.Combat)
        {
            int cost = 0;
            for (int i = 0; i < gain; i++)
                cost += combatCosts[current - Initial(tech) + i];
            return cost;
        }
        return tech switch
        {
            Technology.Teams => current switch { 1 => 1_000, 2 => 5_000, _ => 10_000 },
            Technology.Heroes => current == 1 ? 10_000 : 30_000,
            Technology.Craftsmen => current == 1 ? 5_000 : 15_000,
            Technology.GuildContracts => current switch { 1 => 2_000, 2 => 5_000, 3 => 20_000, _ => 50_000 },
            Technology.GuildBoard => current == 3 ? 20_000 : 50_000,
            Technology.Logistics => logisticsCosts[current],
            Technology.MilitaryPoints or Technology.ArtisanPoints => current == 0 ? 5_000 : 20_000,
            Technology.Counter => counterCosts[current],
            Technology.MaterialStacks or Technology.WarehouseSlots => storageCosts[current],
            _ when tech >= Technology.ForgeQuality => current == 0 ? 20_000 : 50_000,
            _ => stationCosts[current]
        };
    }

    public bool Research(Technology tech, ref int gold, PlayerTeam team = null)
    {
        if ((uint)tech >= Count) return false;
        int cost = ResearchCost(tech, team);
        if (cost == 0 || gold < cost) return false;
        gold -= cost;
        int gain = ResearchGain(tech, team);
        switch (tech)
        {
            case Technology.Combat: team.CombatCapacity += gain; break;
            case Technology.Heroes: team.HeroCapacity += gain; break;
            case Technology.Craftsmen: team.CraftsmanCapacity += gain; break;
            default: capacity[(int)tech] += gain; break;
        }
        if (tech is Technology.MilitaryPoints or Technology.ArtisanPoints) PointResearched?.Invoke(tech);
        return true;
    }

    internal void Maximize(Technology tech) => capacity[(int)tech] = Limit(tech);
    internal int[] Capture() => (int[])capacity.Clone();

    internal static int LoadCapacity(Technology tech, int local, PlayerTeamSystem.Snapshot save)
    {
        // 旧存档从共享科技数组或更早版本的独立字段迁移到每一支已有队伍。
        int value = local > 0 ? local : (int)tech < (save.technology?.Length ?? 0)
            ? save.technology[(int)tech] : tech switch
            {
                Technology.Combat => save.combat,
                Technology.Heroes => save.heroes,
                _ => save.craftsmen
            };
        return Mathf.Clamp(value, Initial(tech), Limit(tech));
    }

    internal void Restore(PlayerTeamSystem.Snapshot save)
    {
        for (int i = 0; i < Count; i++)
        {
            var tech = (Technology)i;
            if (IsTeamCapacity(tech)) continue;
            int value = i < (save.technology?.Length ?? 0) ? save.technology[i] : tech switch
            {
                Technology.Teams => save.teamCapacity,
                // 没有科技记录的旧版本已开放所有工艺的首个工位及全部柜台。
                Technology.Counter => BlacksmithCounter.Capacity,
                _ => Initial(tech)
            };
            int floor = tech == Technology.Teams ? save.rosters.Count - 1 : Initial(tech);
            capacity[i] = Mathf.Clamp(value, floor, Limit(tech));
        }
    }
}
