using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

public enum ChestType { Supplies, Arsenal, Workshop, Jewels, Dungeon, Runes }
public enum ChestSize { Small, Medium, Large, Huge }

[Serializable]
public sealed class ChestKey
{
    public string category;
    public int rank;
    public EquipmentQuality quality;
    public string Label => $"{category} · 至少{rank}阶 · {EquipmentQualityRules.Label(quality)}及以上";
    public bool Matches(EquipmentItem gear) => gear != null && gear.category == category &&
        gear.rank >= rank && gear.quality >= quality;
}

public static class TreasureChest
{
    private static readonly string[] types = { "补给", "军械", "工坊", "宝石", "遗迹" };
    private static readonly string[] sizes = { "小型", "中型", "大型", "超大型" };
    private static readonly int[,] keyRanks =
    {
        {1,1,1}, {1,1,2}, {1,2,3}, {2,3,4}, {3,4,5}, {3,4,5}, {4,5,6}
    };
    // 三档位阶累计概率；品质为合格到传说的权重。
    private static readonly int[,] rankLimits = { {60,92}, {40,82}, {22,68}, {10,48} };
    private static readonly int[,] qualityWeights =
    {
        {92,8,0,0,0}, {78,20,2,0,0}, {60,32,8,0,0}, {42,38,18,2,0},
        {25,40,30,5,0}, {12,34,42,12,0}, {5,25,47,22,1}
    };
    private static readonly int[] promotions = {0,10,25,40};
    internal static Random random = new();
    private static readonly int[] minDraws = {3,4,8,12}, maxDraws = {3,7,11,16};
    private static readonly Dictionary<string, (ChestRewards.Pool pool, ChestSize size)> catalog = new();
    private static string Id(ChestType type, ChestSize size, int tier) => $"chest_{type}_{size}_{tier}";

    internal static void RegisterAll()
    {
        var legacyPools = new ChestRewards.Pool[types.Length];
        for (int t = 0; t < types.Length; t++)
        for (int s = 0; s < 3; s++)
        for (int rank = 1; rank <= 7; rank++)
        {
            string id = Id((ChestType)t, (ChestSize)s, rank);
            catalog[id] = (legacyPools[t] ??= new ChestRewards.Pool((ChestType)t), (ChestSize)s);
            ItemRegistry.Register(new ItemDefinition
            {
                id = id, displayName = $"{rank}阶{sizes[s]}{types[t]}箱", type = ItemType.Miscellaneous,
                rank = rank, value = 0, canStack = false
            });
        }
        for (int rank = 1; rank <= 7; rank++)
        for (int theme = 0; theme < 3; theme++)
        for (int size = 0; size < sizes.Length; size++)
        {
            string id = ThemeId(rank, theme, (ChestSize)size);
            var pool = ChestRewards.Themes[rank - 1, theme];
            catalog[id] = (pool, (ChestSize)size);
            ItemRegistry.Register(new ItemDefinition
            {
                id = id, displayName = $"{rank}阶{sizes[size]}{pool.name}宝箱",
                type = ItemType.Miscellaneous, rank = rank, canStack = false
            });
        }
    }

    internal static string ThemeId(int tier, int theme, ChestSize size) => $"chest_theme{theme}_{size}_{tier}";

    internal static string SizeLabel(string id) =>
        catalog.TryGetValue(id,out var entry) ? sizes[(int)entry.size] : "宝箱";

    public static InventoryItem Create(int theme, ChestSize size, int tier, Random rng)
    {
        var chest = ItemRegistry.CreateInstance(ThemeId(tier, theme, size)).ToInventoryItem();
        EnsureKey(chest, rng);
        return chest;
    }

    // 仅在奖励交付时判定一次。背包转存、读档和补领都不经过此入口。
    public static string Award(InventorySystem bag, InventoryItem chest, CraftBlessing blessing, Random luckRoll = null)
    {
        bag.Receive(chest);
        if (blessing != null && catalog.TryGetValue(chest.item.definitionId, out var entry))
            blessing.AddCharge(BlessingKind.Luck, CraftBlessing.ChargePerChest(entry.size));
        if (blessing?.LuckTurns > 0f && (luckRoll ?? random).Next(100) < blessing.DoubleChestChance)
        {
            // 同一图鉴条目决定主题、大小、位阶。新实例在入包时独立生成钥匙。
            var extra = ItemRegistry.CreateInstance(chest.item.definitionId).ToInventoryItem();
            bag.Receive(extra);
            return $"{chest.displayName} ×2（幸运赐福）";
        }
        return chest.displayName;
    }

    public static ChestKey RollKey(int tier, ChestSize size, Random rng)
    {
        int i = (int)size, roll = rng.Next(100);
        int rank = keyRanks[tier - 1, roll < rankLimits[i,0] ? 0 : roll < rankLimits[i,1] ? 1 : 2];
        int q = 0;
        roll = rng.Next(100);
        while (roll >= qualityWeights[tier - 1,q]) roll -= qualityWeights[tier - 1,q++];
        if (rng.Next(100) < promotions[i]) q = Mathf.Min(q + 1, tier == 7 ? 4 : 3);
        var categories = new List<string>();
        foreach (var recipe in EquipmentRegistry.Definitions)
            if (recipe.rank == rank && !string.IsNullOrEmpty(recipe.category) &&
                !categories.Contains(recipe.category)) categories.Add(recipe.category);
        return new ChestKey { rank = rank, quality = (EquipmentQuality)(q + 2),
            category = categories[rng.Next(categories.Count)] };
    }

    public static void EnsureKey(InventoryItem chest, Random rng = null)
    {
        if (chest?.item == null || chest.key != null ||
            !catalog.TryGetValue(chest.item.definitionId, out var info)) return;
        chest.key = RollKey(chest.item.rank, info.size, rng ?? random);
    }

    internal static bool IsLegacyChest(string id) =>
        id != null && catalog.TryGetValue(id, out var entry) && entry.pool.name == null;

    public static bool IsChest(string id) => id != null && catalog.ContainsKey(id);
    public static int Draws(ChestSize size, Random rng) =>
        rng.Next(minDraws[(int)size], maxDraws[(int)size] + 1);

    public static void Describe(InventoryItem entry, List<string> lines)
    {
        if (!catalog.TryGetValue(entry.item.definitionId, out var chest)) return;
        int sizeIndex = (int)chest.size;
        string count = sizeIndex == 0 ? "3" : $"{minDraws[sizeIndex]}–{maxDraws[sizeIndex]}";
        lines.Add($"存入基地后双击开箱 · 抽取 {count} 次");
        lines.Add($"需消耗装备  {entry.key?.Label}");
        chest.pool.Describe(chest.size, lines);
    }

    public static bool Open(InventorySystem bag, InventoryItem chest, InventoryItem key, Random rng, out string message,
        List<(string text, List<string> icons)> receipt = null)
    {
        message = "无法打开宝箱。";
        if (bag == null || chest?.item == null || !catalog.TryGetValue(chest.item.definitionId, out var info))
            return false;
        if (!bag.IsWarehouse) { message = "请先把宝箱存入基地仓库。"; return false; }
        var stored = bag.GetItems();
        if (!stored.Contains(chest) || !stored.Contains(key) || chest.key?.Matches(key?.equipment) != true ||
            key.equipment.isLocked)
        {
            message = "请选择仓库中符合条件且未上锁的装备。";
            return false;
        }
        var items = new List<InventoryItem>();
        var labels = new List<string>();
        var blueprints = new List<string>();
        int draws = Draws(info.size, rng);
        for (int i = 0; i < draws; i++)
        {
            int oldItems = items.Count, oldPlans = blueprints.Count;
            string label = info.pool.Draw(chest.item.rank, info.size, i, rng, bag.Blueprints, items, blueprints);
            labels.Add(label);
            if (receipt == null) continue;
            var icons = new List<string>();
            for (int k=oldItems; k<items.Count; k++)
            {
                string id = items[k].equipment?.definitionId ?? items[k].item?.definitionId;
                if (id != null && !icons.Contains(id)) icons.Add(id);
            }
            for (int k=oldPlans; k<blueprints.Count; k++)
            {
                string id = blueprints[k];
                icons.Add(GemRegistry.Find(id) != null ? GemBlueprintItemRules.GetItemId(id) :
                    EquipmentBlueprintItemRules.GetItemId(id));
            }
            receipt.Add((label,icons));
        }
        if (!bag.ConsumeChestAndKey(chest, key)) return false;
        foreach (string id in blueprints) bag.Blueprints.Grant(id);
        foreach (var item in items) EconomyRules.Give(bag, item);
        message = string.Join("、", labels);
        return true;
    }
}
