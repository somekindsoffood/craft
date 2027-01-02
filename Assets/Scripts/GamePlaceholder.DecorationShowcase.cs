public sealed partial class GamePlaceholder
{
    private void StockWorkshopDecorations()
    {
        // 设计图可能指向任意一至四阶风格，装饰主线和独具匠心都要学满。
        for (int level = 0; level < 3; level++)
            ArtisanGrowth.Train(blacksmithWorkshop.Artisan, ArtisanGrowth.Ingenuity);
        playerTeams.TechnologyTree.Maximize(Technology.Decoration);
        var library = inventory.Designs;
        foreach (var race in new[] { DecorationRace.Human, DecorationRace.Elf, DecorationRace.Dwarf })
        {
            for (int tier = 1; tier <= 4; tier++)
                inventory.Receive(ItemRegistry.CreateInstance($"deco_item_{(int)race}_{tier}").ToInventoryItem(100));
            for(int tier=1;tier<=CraftRelic.MaxTier;tier++)
                inventory.Receive(ItemRegistry.CreateInstance(CraftRelic.Id(tier,(int)race)).ToInventoryItem(5));
            for(int i=0;i<3;i++)
            {
                var sheet=DecorationDesign.Create(race,library,blacksmithWorkshop.Ingenuity,relicTier:1+i*2);
                library.Add(sheet);
                inventory.Receive(sheet.AsItem());
            }
        }
    }
}
