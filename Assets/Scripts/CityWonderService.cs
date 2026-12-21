using System;

public static class CityWonderService
{
    public const int FurnaceInterval = 7;
    public const int FurnaceBatch = 10;
    public static bool Eligible(CityBuilding building, InventoryItem entry) => building.kind switch
    {
        CityBuildingKind.Furnace => entry.item?.quality == ItemQuality.Normal && CitySupply.Basic(entry.item.type),
        CityBuildingKind.Anvil => entry.equipment != null && !entry.equipment.skyAnvilUsed,
        CityBuildingKind.Mirror => entry.item?.rawGemAttributes is RawGemAttributes r && !entry.item.mirrorUsed &&
            (r.quality < RawGemRules.MaxAttributeValue || r.luster < RawGemRules.MaxAttributeValue ||
             r.pattern < RawGemRules.MaxAttributeValue),
        _ => false
    };

    public static string Apply(CityBuilding building, int day, InventorySystem bag, InventoryItem entry, Random random)
    {
        if (bag == null || entry == null || !bag.GetItems().Contains(entry) || !Eligible(building, entry))
            return "物品不可用或已处理过";
        if (building.kind == CityBuildingKind.Anvil)
        {
            entry.equipment.processingPoints++;
            entry.equipment.skyAnvilUsed = true;
            return $"{entry.displayName} 强化点 +1，现有 {entry.equipment.processingPoints} 点";
        }
        if (building.kind == CityBuildingKind.Mirror)
        {
            var r = entry.item.rawGemAttributes;
            int Raise(ref int value)
            {
                int bonus = Math.Min(RawGemRules.MaxAttributeValue - value, random.Next(1, 31));
                value += bonus;
                return bonus;
            }
            entry.item.mirrorUsed = true;
            return $"{entry.displayName}   质量 +{Raise(ref r.quality)}   光泽 +{Raise(ref r.luster)}   花纹 +{Raise(ref r.pattern)}";
        }

        if (day < building.nextDay) return $"熔炉还需冷却 {building.nextDay - day} 天";
        int amount = Math.Min(FurnaceBatch, entry.quantity);
        var perfect = ItemRegistry.CreateInstance(entry.item.definitionId);
        perfect.SetQuality(ItemQuality.Perfect);
        var output = perfect.ToInventoryItem(amount);
        if ((bag.Limited || bag.IsWarehouse) && bag.Used + bag.GetAdditionalSlotsRequired(output) >
            bag.Capacity + (amount == entry.quantity ? 1 : 0)) return "背包空间不足";
        if (!bag.TryRemoveItemQuantity(entry, amount)) return "材料数量不足";
        bag.Receive(output);
        building.nextDay = day + FurnaceInterval;
        return $"获得完美品质 {output.displayName} ×{amount}";
    }
}
