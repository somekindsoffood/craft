using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

// 每座生产建筑按等级补货，只计算新增的等级，不能通过升级反复刷新市场。
public static class CitySupply
{
    public static bool Basic(ItemType type) =>
        Array.Exists(CityBuildingPlan.All, p => Array.IndexOf(p.materials, type) >= 0);

    private static void Offer(WorldLocation city, GameItem item, int quantity, float markup)
    {
        if (item == null) return;
        city.marketGoods.Add(new MarketGood
        {
            definitionId = item.definitionId, displayName = item.displayName, rank = item.rank,
            quantity = quantity, quality = (int)item.quality,
            price = Mathf.Max(1, Mathf.RoundToInt(item.value * quantity * markup)),
            soldGem = item.type is ItemType.RawGem or ItemType.Gem or ItemType.Rune ? item : null
        });
    }

    private static GameItem Pick(ItemType type, int rank, Random random)
    {
        // 加工材料、装饰品和原石使用各自的阶位表。
        ItemDefinition chosen = null;
        int nearest = int.MaxValue, count = 0;
        foreach (var def in ItemRegistry.Definitions)
        {
            if (def.type != type) continue;
            int distance = Math.Abs(rank - def.rank);
            if (distance > nearest) continue;
            if (distance < nearest) { nearest = distance; count = 0; }
            if (random.Next(++count) == 0) chosen = def;
        }
        return chosen?.CreateInstance();
    }

    public static void Restock(CityBuilding building, int tier, float markup, Random random, int previous = 0)
    {
        if (!building.Plan.Production) return;
        var city = building.city;
        for (int level = previous + 1; level <= building.level; level++)
        {
            foreach (var type in building.Plan.materials)
            {
                var material = Pick(type, tier, random);
                material?.SetQuality((ItemQuality)random.Next(level - 1, level + 1));
                Offer(city, material, level * 2, markup);
            }
            GameItem extra;
            switch (building.kind)
            {
                case CityBuildingKind.Mine:
                    if (random.Next(100) < 5 * level)
                    {
                        int rank = Math.Min(5, tier);
                        var gems = new List<GemDefinition>();
                        foreach (var gem in GemRegistry.Definitions) if (gem.rank == rank) gems.Add(gem);
                        int Stat() => random.Next(50, 101 + 30 * rank);
                        extra = GemRegistry.CreateInstance(gems[random.Next(gems.Count)].id,
                            new GemAttributes { quality = Stat(), pattern = Stat(), luster = Stat() });
                    }
                    else extra = Pick(ItemType.RawGem, (tier + 2) / 3, random);
                    break;
                case CityBuildingKind.Workshop:
                    extra = Pick(ItemType.ProcessingSupply, (tier + 1) / 2, random);
                    break;
                case CityBuildingKind.Leather:
                    extra = Pick(ItemType.Decoration, tier, random);
                    break;
                case CityBuildingKind.Altar:
                    var runes = RuneRegistry.Definitions;
                    extra = runes[random.Next(runes.Count)].CreateInstance();
                    break;
                default: continue;
            }
            Offer(city, extra, 1, markup);
        }
    }
}
