using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

public enum ChestType { Supplies, Arsenal, Workshop, Jewels, Dungeon }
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
    private static readonly string[,] names =
    {
        { "松木", "赤铜", "学徒" }, { "青藤", "猎鹰", "琥珀" }, { "黑铁", "战旗", "符文" },
        { "冰霜", "黄金", "秘匠" }, { "龙骨", "血月", "星辉" }, { "深渊", "王冠", "万象" },
        { "创世", "圣辉", "永恒" }
    };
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
    private static readonly Random random = new();
    private static readonly int[] minDraws = {3,4,8,12}, maxDraws = {3,7,11,16};
    private static ChestType Pool(int tier, int theme) => theme switch
    {
        0 => ChestType.Supplies,
        1 => tier == 4 ? ChestType.Dungeon : ChestType.Arsenal,
        _ => tier == 2 || tier == 5 ? ChestType.Jewels : ChestType.Workshop
    };
    // 同一行总计 100。箱型决定每抽分布，尺寸只改变抽数。
    private static readonly int[][] weights =
    {
        new[] { 60, 10,  5, 10,  5, 10 },
        new[] { 15, 40, 20, 10,  5, 10 },
        new[] { 15,  5, 30, 25,  5, 20 },
        new[] { 10,  5, 10, 10, 55, 10 },
        new[] { 15, 20, 20, 15, 15, 15 }
    };
    private static readonly string[] rewards = { "材料", "装备", "图纸", "升星卷轴", "原石", "加工品" };
    private static readonly Dictionary<string, (ChestType type, ChestSize size)> catalog = new();
    private static string Id(ChestType type, ChestSize size, int tier) => $"chest_{type}_{size}_{tier}";

    internal static void RegisterAll()
    {
        for (int t = 0; t < types.Length; t++)
        for (int s = 0; s < 3; s++)
        for (int rank = 1; rank <= 7; rank++)
        {
            string id = Id((ChestType)t, (ChestSize)s, rank);
            catalog[id] = ((ChestType)t, (ChestSize)s);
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
            catalog[id] = (Pool(rank, theme), (ChestSize)size);
            ItemRegistry.Register(new ItemDefinition
            {
                id = id, displayName = $"{rank}阶{sizes[size]}{names[rank-1,theme]}宝箱",
                type = ItemType.Miscellaneous, rank = rank, canStack = false
            });
        }
    }

    private static string ThemeId(int tier, int theme, ChestSize size) => $"chest_theme{theme}_{size}_{tier}";

    public static InventoryItem Create(int theme, ChestSize size, int tier, Random rng)
    {
        var chest = ItemRegistry.CreateInstance(ThemeId(tier, theme, size)).ToInventoryItem();
        EnsureKey(chest, rng);
        return chest;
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
        int[] row = weights[(int)chest.type];
        for (int i = 0; i < row.Length; i += 2)
            lines.Add($"{rewards[i]} {row[i]}%    {rewards[i + 1]} {row[i + 1]}%");
    }

    public static bool Open(InventorySystem bag, InventoryItem chest, InventoryItem key, Random rng, out string message)
    {
        message = "无法打开宝箱。";
        if (bag == null || chest?.item == null || !catalog.TryGetValue(chest.item.definitionId, out var info))
            return false;
        if (!bag.IsWarehouse) { message = "请先把宝箱存入基地仓库。"; return false; }
        var stored = bag.GetItems();
        if (!stored.Contains(chest) || !stored.Contains(key) || chest.key?.Matches(key?.equipment) != true ||
            bag.Counter?.IsListed(key) == true)
        {
            message = "请选择仓库中符合条件且未待售的装备。";
            return false;
        }
        var items = new List<InventoryItem>();
        var labels = new List<string>();
        int draws = Draws(info.size, rng);
        for (int i = 0; i < draws; i++)
        {
            var item = Roll(info.type, chest.item.rank, rng);
            items.Add(item);
            string quality = item.equipment == null ? "" : item.equipment.QualityLabel;
            labels.Add($"{quality}{item.displayName}×{item.quantity}");
        }
        if (!bag.ConsumeChestAndKey(chest, key)) return false;
        foreach (var item in items) EconomyRules.Give(bag, item);
        message = string.Join("、", labels);
        return true;
    }

    private static InventoryItem Roll(ChestType type, int tier, Random rng)
    {
        int[] row = weights[(int)type];
        int roll = rng.Next(100), index = 0;
        while (roll >= row[index]) roll -= row[index++];
        if (index == 3)
            return ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId).ToInventoryItem(tier * 2);
        if (index == 1 || index == 2)
        {
            var choices = new List<EquipmentDefinition>();
            foreach (var d in EquipmentRegistry.Definitions)
                if (d.rank == tier) choices.Add(d);
            var recipe = choices[rng.Next(choices.Count)];
            if (index == 2)
            {
                string id = EquipmentBlueprintItemRules.GetItemId(recipe.id);
                if (ItemRegistry.Find(id) == null) EquipmentBlueprintItemRules.EnsureRegistered();
                return ItemRegistry.CreateInstance(id).ToInventoryItem();
            }
            var gear = recipe.CreateInstance();
            gear.SetQuality(SiteEquipmentRules.Quality(type == ChestType.Dungeon ? SiteKind.Auction :
                SiteKind.BlackMarket, tier, rng.Next(SiteEquipmentRules.QualityRolls)));
            return gear.ToInventoryItem();
        }

        var pool = new List<ItemDefinition>();
        foreach (var d in ItemRegistry.Definitions)
        {
            if (index == 0 && d.rank == tier && d.type is ItemType.Wood or ItemType.Mineral or
                ItemType.MagicStone or ItemType.Leather or ItemType.Bone or ItemType.Fur or ItemType.Blood or ItemType.Soul)
                pool.Add(d);
            if (index == 4 && d.type == ItemType.RawGem && d.rank <= tier) pool.Add(d);
            if (index == 5 && d.type == ItemType.ProcessingSupply &&
                d.rank == Mathf.Min(tier, ProcessingSupplyRules.MaxLevel)) pool.Add(d);
        }
        if (pool.Count == 0)
            return ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId).ToInventoryItem(tier);
        GameItem result = pool[rng.Next(pool.Count)].CreateInstance();
        if (index == 0)
            result.SetQuality(rng.Next(100) < 10 + tier * 4 ? ItemQuality.Perfect : ItemQuality.Pure);
        return result.ToInventoryItem(index == 0 ? rng.Next(4, 9) : 1);
    }
}
