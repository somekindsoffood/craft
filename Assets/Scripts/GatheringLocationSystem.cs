using System;
using System.Collections.Generic;
using UnityEngine;

public enum GatheringResourceType
{
    Mineral,
    Wood,
    Leather,
    Bone,
    MagicStone,
    Fur,
    Blood,
    Soul
}

public enum GatheringRichness
{
    Barren,
    Normal,
    Rich,
    Treasure
}

[Serializable]
public sealed class GatheringLocationDefinition
{
    public string id;
    public string displayName;
    public GatheringResourceType resourceType;
    public int rank;
    public int reserveMin;
    public int reserveMax;
    public LocationTerrain allowedTerrain;

    public int EncounterRank => ItemRegistry.EquipmentTier(rank);
    public int MinimumCityDistance => GatheringLocationSystem.CityDistance(rank);
    public string ResourceLabel => GatheringLocationSystem.ResourceLabel(resourceType);
}

[Serializable]
public sealed class GatheringLocationState
{
    public const int LifetimeDays = 30;
    [System.Runtime.Serialization.OptionalField] public int ageDays;
    public int RemainingDays => Mathf.Max(0, LifetimeDays - ageDays);
    public bool Expired => ageDays >= LifetimeDays;

    public string definitionId;
    public GatheringRichness richness;
    public int maxReserve;
    public int remainingReserve;
    public int extraReserve;
    public int extraQuality;
    public float extraSpeed = 1f;
    public bool inExtraSeam;
    public float ProgressPerCycle => GatheringLocationSystem.MiningProgressPerCycle(richness, extraSpeed);
    public bool occupied;
    public float miningProgress;
    public float cycleElapsedSeconds;

    public GatheringLocationDefinition Definition => GatheringLocationSystem.Find(definitionId);
    public bool IsDepleted => remainingReserve <= 0;
    public int QuantityMultiplier => GatheringLocationSystem.RichnessMultiplier(richness);
    public string RichnessLabel => GatheringLocationSystem.RichnessLabel(richness);
}

[Serializable]
public sealed class GatheringDropStack
{
    public string definitionId;
    public string displayName;
    public ItemQuality quality;
    public int rank;
    public int quantity;
    public int totalValue;

    public string QualityLabel => quality switch
    {
        ItemQuality.Impure => "杂质",
        ItemQuality.Normal => "普通",
        ItemQuality.Fine => "优良",
        ItemQuality.Pure => "纯粹",
        ItemQuality.Perfect => "完美",
        _ => quality.ToString()
    };
}

public sealed class GatheringResult
{
    public bool success;
    public string message;
    public int reserveConsumed;
    public int totalQuantity;
    public int totalValue;
    public readonly List<GatheringDropStack> drops = new();
}

public static class GatheringLocationSystem
{
    public const int RegionCapacity = 7;
    public static int CityDistance(int rank) => rank < 3 ? 0 : ItemRegistry.EquipmentTier(rank) * 2;
    public static float CycleSeconds(GatheringLocationDefinition site, GameCharacter worker = null) =>
        EconomyRules.MiningSeconds(site.rank) * ArtisanGrowth.GatherFactor(worker, site.resourceType);

    private static readonly List<GatheringLocationDefinition> definitions = new();
    private static readonly Dictionary<string, GatheringLocationDefinition> byId = new();

    private static readonly GatheringResourceType[][] companionTypes =
    {
        new[] { GatheringResourceType.MagicStone, GatheringResourceType.Bone, GatheringResourceType.Wood },
        new[] { GatheringResourceType.Fur, GatheringResourceType.Soul, GatheringResourceType.MagicStone, GatheringResourceType.Leather },
        new[] { GatheringResourceType.Fur, GatheringResourceType.Blood, GatheringResourceType.Bone },
        new[] { GatheringResourceType.Blood, GatheringResourceType.Soul, GatheringResourceType.Leather },
        new[] { GatheringResourceType.Soul, GatheringResourceType.Mineral, GatheringResourceType.Bone },
        new[] { GatheringResourceType.Leather, GatheringResourceType.Blood, GatheringResourceType.Wood },
        new[] { GatheringResourceType.Leather, GatheringResourceType.Bone, GatheringResourceType.Soul },
        new[] { GatheringResourceType.MagicStone, GatheringResourceType.Blood, GatheringResourceType.Leather }
    };

    private static readonly int[][] companionWeights =
    {
        new[] { 18, 14, 13 }, new[] { 14, 14, 9, 8 }, new[] { 18, 16, 11 },
        new[] { 16, 16, 13 }, new[] { 16, 16, 13 }, new[] { 18, 16, 11 },
        new[] { 16, 16, 13 }, new[] { 18, 14, 13 }
    };

    static GatheringLocationSystem()
    {
        string[][] names =
        {
            new[] { "露天矿坑", "黑铁矿脉", "龙血矿窟", "永恒地核" },
            new[] { "普通林场", "幽深林地", "龙骨密林", "时光神木林" },
            new[] { "小型兽穴", "白鹿栖地", "翼龙巢域", "芬里尔领地" },
            new[] { "散落骨场", "巨角墓地", "猛犸墓原", "贝希摩斯骨冢" },
            new[] { "魔力裂隙", "魔晶洞窟", "龙息魔脉", "混沌核心" },
            new[] { "野鼬巢穴", "霜隼崖巢", "狮鹫高地", "不死鸟圣巢" },
            new[] { "野兽狩猎场", "狮王领地", "狮鹫繁殖地", "泰坦血泉" },
            new[] { "荧火墓园", "幽蓝火场", "星坠梦境", "万象回响之地" },
        };

        const LocationTerrain P = LocationTerrain.Open, F = LocationTerrain.Woods,
            H = LocationTerrain.HillTypes, M = LocationTerrain.Peaks, S = LocationTerrain.Wetlands;
        LocationTerrain[][] terrain =
        {
            new[] { P | H, H | M, H | M, M },
            new[] { P | F, F, F | H, F },
            new[] { P | F | H, P | F, H | M, F | H },
            new[] { P | H | S, P | H, P | H, H | M },
            new[] { P | F | H | S, H | M, H | M, M | S },
            new[] { P | F, H | M, H | M, M },
            new[] { P | F, P | H, H | M, H | M | S },
            new[] { P | F | S, P | H | S, F | S, F | M | S }
        };

        int[] reserveMin = { 55, 44, 33, 32 };
        int[] reserveMax = { 77, 66, 53, 51 };
        for (int type = 0; type < names.Length; type++)
        {
            for (int rank = 1; rank <= ItemRegistry.MaterialTiers; rank++)
            {
                // 原编号每类连续七个，旧偶数阶作为同类低一档的读档别名。
                int caseNumber = type * 7 + ItemRegistry.EquipmentTier(rank);
                var definition = new GatheringLocationDefinition
                {
                    id = $"gathering_{caseNumber:00}",
                    displayName = names[type][rank - 1],
                    resourceType = (GatheringResourceType)type,
                    rank = rank,
                    reserveMin = reserveMin[rank - 1],
                    reserveMax = reserveMax[rank - 1],
                    allowedTerrain = terrain[type][rank - 1]
                };
                definitions.Add(definition);
                byId[definition.id] = definition;
                if (rank < ItemRegistry.MaterialTiers) byId[$"gathering_{caseNumber + 1:00}"] = definition;
            }
        }
    }

    public static IReadOnlyList<GatheringLocationDefinition> Definitions => definitions;

    public static GatheringLocationDefinition Find(string id)
    {
        return !string.IsNullOrEmpty(id) && byId.TryGetValue(id, out GatheringLocationDefinition value)
            ? value : null;
    }

    public static GatheringLocationState CreateState(GatheringLocationDefinition definition,
        GatheringRichness richness, System.Random random)
    {
        if (definition == null || random == null) return null;
        int reserve = random.Next(definition.reserveMin, definition.reserveMax + 1);
        return new GatheringLocationState
        {
            definitionId = definition.id,
            richness = richness,
            maxReserve = reserve,
            remainingReserve = reserve
        };
    }

    public static float MiningProgressPerCycle(GatheringRichness richness, float modifier = 1f)
    {
        float baseProgress = richness switch
        {
            GatheringRichness.Barren => 0.10f,
            GatheringRichness.Normal => 0.075f,
            GatheringRichness.Rich => 0.05f,
            GatheringRichness.Treasure => 0.03f,
            _ => 0.10f
        };
        return Mathf.Clamp(baseProgress * Mathf.Max(0f, modifier), 0f, 1f);
    }

    /// <summary>结算一个已完成的采集周期；进度按整座资源点最大储量等比例消耗。</summary>
    public static GatheringResult CompleteGatheringCycle(GatheringLocationState state,
        System.Random random, float modifier = 1f, GameCharacter worker = null, int bonusPercent = 0)
    {
        var result = new GatheringResult();
        GatheringLocationDefinition definition = state?.Definition;
        if (definition == null)
        {
            result.message = "采集点数据无效。";
            return result;
        }
        if (state.IsDepleted)
        {
            result.message = "该采集点已经枯竭。";
            return result;
        }

        random ??= new System.Random();
        float progressGain = Mathf.Min(MiningProgressPerCycle(state.richness, modifier * state.extraSpeed),
            1f - state.miningProgress);
        if (progressGain <= 0f)
        {
            result.message = "当前开采效率不足，无法推进采集进度。";
            return result;
        }

        state.miningProgress = Mathf.Clamp01(state.miningProgress + progressGain);
        bool finalCycle = state.miningProgress >= 1f - 0.00001f;
        int consumedBefore = Mathf.Max(0, state.maxReserve - state.remainingReserve);
        int targetConsumed = finalCycle
            ? state.maxReserve
            : Mathf.Clamp(Mathf.RoundToInt(state.maxReserve * state.miningProgress),
                0, Mathf.Max(0, state.maxReserve - 1));
        int units = Mathf.Clamp(targetConsumed - consumedBefore, 0, state.remainingReserve);
        state.remainingReserve = Mathf.Max(0, state.remainingReserve - units);
        if (state.remainingReserve <= 0 || finalCycle)
        {
            state.remainingReserve = 0;
            state.miningProgress = 1f;
        }
        result.reserveConsumed = units;

        if (units > 0)
        {
            int multiplier = state.QuantityMultiplier;
            var quality = RollQuality(random, state.inExtraSeam ? state.extraQuality : 0);
            var rolled = new List<(GatheringResourceType type, int rank)>();
            bool hasPrimary = false;
            for (int index = 0; index < units; index++)
            {
                GatheringResourceType type = RollResourceType(definition.resourceType, random);
                hasPrimary |= type == definition.resourceType;
                rolled.Add((type, RollMaterialRank(definition.rank, random)));
            }

            if (!hasPrimary && rolled.Count > 0)
            {
                var first = rolled[0];
                rolled[0] = (definition.resourceType, first.rank);
            }

            // 按采集点主资源匹配专长，按本轮总产量算，小数部分按概率补一件，均摊到本轮的实际产物。
            int bonus = units * multiplier * (ArtisanGrowth.ExtraPercent(worker, definition.resourceType) + bonusPercent);
            int extra = bonus / 100;
            if (bonus % 100 > 0 && random.Next(100) < bonus % 100) extra++;
            int offset = extra > 0 ? random.Next(units) : 0;
            var stackByKey = new Dictionary<string, GatheringDropStack>();
            foreach ((GatheringResourceType type, int rank) in rolled)
            {
                ItemDefinition itemDefinition = PickMaterial(type, rank, random);
                if (itemDefinition == null) continue;
                string key = $"{itemDefinition.id}:{(int)quality}";
                if (!stackByKey.TryGetValue(key, out GatheringDropStack stack))
                {
                    stack = new GatheringDropStack
                    {
                        definitionId = itemDefinition.id,
                        displayName = itemDefinition.displayName,
                        quality = quality,
                        rank = itemDefinition.rank
                    };
                    stackByKey[key] = stack;
                    result.drops.Add(stack);
                }
                int value = Mathf.Max(1, Mathf.RoundToInt(itemDefinition.value *
                    GameItem.QualityValueMultiplier(quality)));
                int amount = multiplier + extra / units + (offset < extra % units ? 1 : 0);
                offset = (offset + 1) % units;
                stack.quantity += amount;
                stack.totalValue += value * amount;
                result.totalQuantity += amount;
                result.totalValue += value * amount;
            }
        }

        result.success = result.drops.Count > 0;
        result.message = result.success
            ? $"采集周期完成：开采进度 {state.miningProgress:P0}，获得 {result.totalQuantity} 件材料。"
            : $"采集周期完成：开采进度 {state.miningProgress:P0}，本周期未满1个基础采集单位。";
        if (state.remainingReserve == 0 && state.extraReserve > 0)
        {
            state.extraSpeed = state.maxReserve / (float)state.extraReserve;
            state.maxReserve = state.remainingReserve = state.extraReserve;
            state.extraReserve = 0;
            state.miningProgress = 0f;
            state.inExtraSeam = true;
            result.message += " 已开始采集隐藏资源。";
        }
        return result;
    }

    public static void AddToInventory(GatheringResult result, InventorySystem inventory)
    {
        if (result == null || !result.success || inventory == null) return;
        foreach (GatheringDropStack stack in result.drops)
        {
            GameItem item = ItemRegistry.CreateInstance(stack.definitionId);
            if (item == null) continue;
            item.SetQuality(stack.quality);
            InventoryItem inventoryItem = item.ToInventoryItem(stack.quantity);
            inventory.Receive(inventoryItem);
        }
    }

    public static GatheringRichness RollRichness(System.Random random)
    {
        int roll = random.Next(100);
        if (roll < 55) return GatheringRichness.Barren;
        if (roll < 85) return GatheringRichness.Normal;
        if (roll < 97) return GatheringRichness.Rich;
        return GatheringRichness.Treasure;
    }

    public static int RichnessMultiplier(GatheringRichness richness)
    {
        return richness switch
        {
            GatheringRichness.Normal => 2,
            GatheringRichness.Rich => 4,
            GatheringRichness.Treasure => 10,
            _ => 1
        };
    }

    public static string RichnessLabel(GatheringRichness richness)
    {
        return richness switch
        {
            GatheringRichness.Barren => "贫瘠",
            GatheringRichness.Normal => "普通",
            GatheringRichness.Rich => "丰富",
            GatheringRichness.Treasure => "宝藏",
            _ => richness.ToString()
        };
    }

    public static string ResourceLabel(GatheringResourceType type)
    {
        return type switch
        {
            GatheringResourceType.Mineral => "矿物",
            GatheringResourceType.Wood => "木材",
            GatheringResourceType.Leather => "皮革",
            GatheringResourceType.Bone => "骨质",
            GatheringResourceType.MagicStone => "魔石",
            GatheringResourceType.Fur => "毛绒",
            GatheringResourceType.Blood => "血液",
            GatheringResourceType.Soul => "灵魂",
            _ => type.ToString()
        };
    }

    public static ItemType ToItemType(GatheringResourceType type)
    {
        return type switch
        {
            GatheringResourceType.Mineral => ItemType.Mineral,
            GatheringResourceType.Wood => ItemType.Wood,
            GatheringResourceType.Leather => ItemType.Leather,
            GatheringResourceType.Bone => ItemType.Bone,
            GatheringResourceType.MagicStone => ItemType.MagicStone,
            GatheringResourceType.Fur => ItemType.Fur,
            GatheringResourceType.Blood => ItemType.Blood,
            GatheringResourceType.Soul => ItemType.Soul,
            _ => ItemType.Miscellaneous
        };
    }

    internal static bool Supplies(GatheringLocationDefinition site,ItemDefinition item)
    {
        if (item.rank < site.rank-2 || item.rank > site.rank+1) return false;
        if (ToItemType(site.resourceType) == item.type) return true;
        foreach (var other in companionTypes[(int)site.resourceType])
            if (ToItemType(other)==item.type) return true;
        return false;
    }

    internal static void DescribeSources(ItemType item, int rank, List<string> lines)
    {
        var primary = new List<string>();
        var other = new List<string>();
        foreach (var d in Definitions)
        {
            if (rank < d.rank - 2 || rank > d.rank + 1) continue;
            if (ToItemType(d.resourceType) == item) primary.Add(d.displayName);
            else
                foreach (var extra in companionTypes[(int)d.resourceType])
                    if (ToItemType(extra) == item) { other.Add(d.displayName); break; }
        }
        lines.Add("主产 · " + string.Join("、", primary));
        for (int i = 0; i < other.Count; i += 4)
            lines.Add((i == 0 ? "伴生 · " : "　　   ") + string.Join("、", other.GetRange(i, Math.Min(4, other.Count-i))));
    }

    private static GatheringResourceType RollResourceType(GatheringResourceType primary,
        System.Random random)
    {
        int roll = random.Next(100);
        if (roll < 55) return primary;
        int companionRoll = roll - 55;
        int typeIndex = (int)primary;
        GatheringResourceType[] types = companionTypes[typeIndex];
        int[] weights = companionWeights[typeIndex];
        int cumulative = 0;
        for (int index = 0; index < weights.Length; index++)
        {
            cumulative += weights[index];
            if (companionRoll < cumulative) return types[index];
        }
        return types[types.Length - 1];
    }

    private static int RollMaterialRank(int locationRank, System.Random random)
    {
        int roll = random.Next(100);
        return Mathf.Clamp(locationRank + (roll < 20 ? -2 : roll < 50 ? -1 : roll < 90 ? 0 : 1),
            1, ItemRegistry.MaterialTiers);
    }

    private static ItemQuality RollQuality(System.Random random, int bonus)
    {
        int roll = random.Next(100);
        // 将杂质概率移至对应品质，保留其余概率。
        if (roll < bonus) return bonus == 15 ? ItemQuality.Perfect :
            bonus == 10 ? ItemQuality.Pure : ItemQuality.Fine;
        if (roll < 33) return ItemQuality.Impure;
        if (roll < 63) return ItemQuality.Normal;
        if (roll < 83) return ItemQuality.Fine;
        if (roll < 95) return ItemQuality.Pure;
        return ItemQuality.Perfect;
    }

    internal static ItemDefinition PickMaterial(GatheringResourceType type, int rank,
        System.Random random)
    {
        ItemType itemType = ToItemType(type);
        var candidates = new List<ItemDefinition>();
        foreach (ItemDefinition definition in ItemRegistry.Definitions)
        {
            if (definition.type == itemType && definition.rank == rank && definition.IsConsumableItem)
            {
                candidates.Add(definition);
            }
        }
        return candidates.Count == 0 ? null : candidates[random.Next(candidates.Count)];
    }

}
