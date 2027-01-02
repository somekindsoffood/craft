using System;
using UnityEngine.SceneManagement;

public sealed partial class GamePlaceholder
{
    private const int BagShowcaseId = 0x424731;
    private bool BagShowcase => settings?.testScenario == BagShowcaseId;

    internal static void OpenBagShowcase()
    {
        pendingWorkshopShowcase = BagShowcaseId;
        SceneManager.LoadScene("Game");
    }

    // 仅在新建「背包1」时发放。依次追加，避免普通入库排序拆散同款装备的对照组。
    private void PopulateBagShowcase()
    {
        AddEquipmentEffectSamples(inventory);
        void Stock(GameItem item, int count = 1)
        {
            if (!inventory.AddItemToEnd(item.ToInventoryItem(count)))
                throw new InvalidOperationException($"背包样品入库失败：{item.displayName}");
        }

        // 各基础材料和加工耗材取一组，同种铁矿额外对照三种品质。
        foreach (var definition in ItemRegistry.Definitions)
        {
            if (definition.rank != 1) continue;
            if (InventorySystem.IsMaterial(definition.type))
            {
                Stock(definition.CreateInstance(), 12);
                if (definition.id != ItemRegistry.GetMaterialId("铁矿")) continue;
                foreach (var quality in new[] { ItemQuality.Fine, ItemQuality.Perfect })
                {
                    var material = definition.CreateInstance();
                    material.SetQuality(quality);
                    Stock(material, 3);
                }
            }
            else if (definition.type == ItemType.ProcessingSupply || definition.type == ItemType.Decoration)
                Stock(definition.CreateInstance(), 5);
        }

        for (int i = 0; i < 3; i++)
            Stock(ItemRegistry.CreateInstance($"raw_gem_{1 + i * (RawGemRules.SeriesCount + 1)}"));
        for (int tier = 1; tier <= EquipmentProcessingRules.MaxSocketLevel; tier++)
        {
            int number = (tier - 1) * EquipmentProcessingRules.MaxSocketLevel + tier;
            Stock(GemRegistry.CreateInstance($"gem_{number}", new GemAttributes
                { quality = 50 * tier, luster = 80 + 30 * tier, pattern = 270 - 25 * tier }));
        }

        // 每种类型和起源各一组，轮换残片位阶、容量和倾向等级。
        for (int i = 0; i < ManaShard.Affinities; i++)
            Stock(ManaShard.Get(i % 4 + 1, i % 6 + 1, i, i % ManaShard.MaxAffinityLevel + 1).item.CreateInstance(), 2);
        foreach (ChestSize size in Enum.GetValues(typeof(ChestSize)))
            Stock(ItemRegistry.CreateInstance(TreasureChest.ThemeId(1 + (int)size, (int)size % 3, size)));
        for (int tier = 1; tier <= CraftRelic.MaxTier; tier++)
            Stock(ItemRegistry.CreateInstance(CraftRelic.Get(tier, (tier - 1) % CraftRelic.VariantsPerTier).id), 2);
        for(int i=0;i<3;i++)
            inventory.Receive(DecorationDesign.Create((DecorationRace)i,inventory.Designs,blacksmithWorkshop.Ingenuity,relicTier:1+i*2).AsItem());
        Stock(ItemRegistry.CreateInstance(ItemRegistry.ArtisanScroll), 2);
        Stock(ItemRegistry.CreateInstance(ItemRegistry.EventPriorityScroll), 2);
        Stock(ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId), 5);
        var office = guilds.offices.Find(o => o.kind == Guild.Mine);
        if (office != null) Stock(ItemRegistry.CreateInstance(office.Seal), 3);

        OpenBaseBlacksmith();
        OpenCityTool(CityTool.Bag);
    }
}
