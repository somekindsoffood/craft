using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

public enum ChestType { Supplies, Arsenal, Workshop, Jewels, Dungeon }
public enum ChestSize { Small, Medium, Large }

public static class TreasureChest
{
    private static readonly string[] types = { "补给", "军械", "工坊", "宝石", "遗迹" };
    private static readonly string[] sizes = { "小型", "中型", "大型" };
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
        for (int s = 0; s < sizes.Length; s++)
        for (int rank = 1; rank <= 7; rank++)
        {
            string id = Id((ChestType)t, (ChestSize)s, rank);
            catalog[id] = ((ChestType)t, (ChestSize)s);
            ItemRegistry.Register(new ItemDefinition
            {
                id = id, displayName = $"{rank}阶{sizes[s]}{types[t]}箱", type = ItemType.Miscellaneous,
                rank = rank, value = 0
            });
        }
    }

    public static bool IsChest(string id) => id != null && catalog.ContainsKey(id);
    public static int Draws(ChestSize size) => 2 + 2 * (int)size;
    public static InventoryItem Create(ChestType type, ChestSize size, int rank) =>
        ItemRegistry.CreateInstance(Id(type, size, Mathf.Clamp(rank, 1, 7))).ToInventoryItem();

    public static void Describe(string id, List<string> lines)
    {
        if (!catalog.TryGetValue(id, out var chest)) return;
        lines.Add($"双击开箱，独立抽取 {Draws(chest.size)} 次");
        int[] row = weights[(int)chest.type];
        for (int i = 0; i < row.Length; i += 2)
            lines.Add($"{rewards[i]} {row[i]}%    {rewards[i + 1]} {row[i + 1]}%");
    }

    public static bool Open(InventorySystem bag, InventoryItem chest, Random rng, out string message)
    {
        message = "无法打开宝箱。";
        if (bag == null || chest?.item == null || !catalog.TryGetValue(chest.item.definitionId, out var info))
            return false;
        var items = new List<InventoryItem>();
        var labels = new List<string>();
        for (int i = 0; i < Draws(info.size); i++)
        {
            var item = Roll(info.type, chest.item.rank, rng);
            items.Add(item);
            string quality = item.equipment == null ? "" : item.equipment.QualityLabel;
            labels.Add($"{quality}{item.displayName}×{item.quantity}");
        }
        if (!bag.TryRemoveItemQuantity(chest, 1)) return false;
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
