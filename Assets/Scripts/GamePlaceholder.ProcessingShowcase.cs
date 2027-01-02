using UnityEngine.SceneManagement;

public sealed partial class GamePlaceholder
{
    private const int WorkshopShowcaseId = 0x575331;
    private const int ToolShowcaseId = 0x544C31;
    private const int ChestShowcaseId = 0x434831;
    private bool ChestShowcase => settings?.testScenario == ChestShowcaseId;
    private const int EffectsShowcaseId = 0x465831;
    private bool EffectsShowcase => settings?.testScenario == EffectsShowcaseId;
    private const int SkillShowcaseId = 0x534B31;
    private const int WorkshopSampleSlots = 2000;
    private static int pendingWorkshopShowcase;

    // 旧测试档保留原来的仓库容量。旧装饰编号与领地事件共用，不能作为新工艺测试入口。
    private const int OldEnchantId = 0x455331, OldProcessingId = 0x505331;
    private bool WorkshopShowcase => settings?.testScenario == WorkshopShowcaseId;
    private bool ToolShowcase => settings?.testScenario == ToolShowcaseId;
    private bool ShardShowcase => EffectsShowcase || ToolShowcase || WorkshopShowcase || settings?.testScenario == OldEnchantId;
    private bool SkillShowcase => settings?.testScenario == SkillShowcaseId;
    private bool InventoryShowcase => ChestShowcase || SkillShowcase || BagShowcase || TeamShowcase || VisitorShowcase || ShardShowcase ||
        settings?.testScenario == OldProcessingId || settings?.testScenario == (int)DistrictSample.All;

    internal static void OpenWorkshopShowcase()
    {
        pendingWorkshopShowcase = WorkshopShowcaseId;
        SceneManager.LoadScene("Game");
    }

    internal static void OpenToolShowcase()
    {
        pendingWorkshopShowcase = ToolShowcaseId;
        SceneManager.LoadScene("Game");
    }

    internal static void OpenChestShowcase()
    {
        pendingWorkshopShowcase=ChestShowcaseId;
        SceneManager.LoadScene("Game");
    }

    private void PopulateChestShowcase()
    {
        // 全部现行主题和尺寸各一份。另备同款箱，验证连续开启。
        playerTeams.TechnologyTree.Maximize(Technology.MaterialStacks);
        for(int tier=1;tier<=7;tier++)
            for(int theme=0;theme<3;theme++)
                for(int size=0;size<4;size++)
                    inventory.Receive(TreasureChest.Create(theme,(ChestSize)size,tier,TreasureChest.random));
        inventory.Receive(TreasureChest.Create(1,ChestSize.Huge,7,TreasureChest.random));
        OpenBaseBlacksmith();
        OpenCityTool(CityTool.Bag);
        inventory.OpenAtFirstPage(InventoryCategory.Chests);
    }

    internal static void OpenEffectsShowcase()
    {
        pendingWorkshopShowcase = EffectsShowcaseId;
        SceneManager.LoadScene("Game");
    }

    private void PopulateEffectsShowcase()
    {
        playerTeams.TechnologyTree.Maximize(Technology.MaterialStacks);
        PopulateWorkshopShowcase();
        gold = 100000;
        var smith = blacksmithWorkshop.Artisan;
        foreach (var page in ProductionSkillTreeRegistry.Pages)
            foreach (var branch in page.branches)
                foreach (var node in branch.nodes)
                    if (node.IsBase) ArtisanGrowth.Train(smith,node.id);
        blacksmithWorkshop.BlueprintProficiency.UnlockAllBlueprints();
        foreach (var material in ItemRegistry.Definitions)
            if (CitySupply.Basic(material.type))
                inventory.Receive(material.CreateInstance().ToInventoryItem(500));
        inventory.OpenAtFirstPage();
        ResetSalvage();
        SelectStationOperation(BlacksmithFunction.Forging, EquipmentProcessingOption.None);
        selectedForgePlan="iron_sword_001";
        recentFilter=taskFilter=false;
    }

    internal static void OpenSkillShowcase()
    {
        pendingWorkshopShowcase = SkillShowcaseId;
        SceneManager.LoadScene("Game");
    }

    private void PopulateSkillShowcase()
    {
        var smith = blacksmithWorkshop.Artisan;
        MasterRoster.Apply(smith, ArtisanMaster.Edrick);
        // 固定为不影响技能点、工艺、采集或战利品的特质，便于反复比较各级效果。
        smith.trait = new CharacterTrait(TraitId.建筑师);
        smith.AddProductionExperience(ArtisanGrowth.ExperienceForLevel(ArtisanGrowth.MaxLevel) - smith.productionExperience, true);
        // 基础链每阶对应一次学习。只补足未学等级需要的点数，保留开局技能。
        int remaining = 0;
        foreach (var page in ProductionSkillTreeRegistry.Pages)
            foreach (var branch in page.branches)
                foreach (var node in branch.nodes)
                    remaining += System.Math.Max(0, ArtisanGrowth.SkillCap(node.id) - smith.GetSkillLevel(node.id, SkillType.Production));
        smith.scrollSkillPoints += System.Math.Max(0, remaining - ArtisanGrowth.Points(smith));
        OpenBaseBlacksmith();
        OpenCityTool(CityTool.Skills);
    }

    private void PopulateToolShowcase()
    {
        PopulateWorkshopShowcase();
        gold = 100000;
        foreach (var station in new[] { BlacksmithFunction.Forging, BlacksmithFunction.Processing, BlacksmithFunction.Enchanting })
            foreach (var part in StationParts(station))
                blacksmithWorkshop.UnlockPart(part.id);
        foreach (var material in ItemRegistry.Definitions)
            if (CitySupply.Basic(material.type))
                inventory.Receive(material.CreateInstance().ToInventoryItem(100));
        inventory.OpenAtFirstPage();
        SelectStationOperation(BlacksmithFunction.Forging, EquipmentProcessingOption.None);
        forgeToolsOpen = true;
        ResetToolPicker(BlacksmithFunction.Forging);
    }

    // 只在新建工艺测试时执行一次，读档保留已消耗的材料和在制订单。
    private void PopulateWorkshopShowcase()
    {
        var smith = blacksmithWorkshop.Artisan;
        smith.AddProductionExperience(ArtisanGrowth.ExperienceForLevel(ArtisanGrowth.MaxLevel), true);
        var tree = ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing);
        foreach (var id in new[] { "craftsmanship", "gem", "runes", "art" })
            foreach (var node in tree.branches.Find(b => b.id == id).nodes)
                ArtisanGrowth.Train(smith, node.id);
        playerTeams.TechnologyTree.Maximize(Technology.Processing);
        playerTeams.TechnologyTree.Maximize(Technology.Enchanting);

        // 六件装备在加工、附魔和装饰之间共用，凹槽等级覆盖 0 到 5 级。
        void Equipment(string id, int socket, EquipmentQuality quality, int magic, params string[] runes)
        {
            var gear = EquipmentRegistry.Find(id).CreateInstance();
            gear.SetQuality(quality);
            gear.processingPoints = 4;
            gear.decorationPoints = 4;
            gear.socketCount = socket;
            gear.magicCapacity = magic;
            foreach (var rune in runes)
                RuneSocketSystem.TrySocketRuneDirect(gear, RuneRegistry.Find(rune).CreateInstance(), out _);
            inventory.Receive(gear.ToInventoryItem());
            foreach (var supply in EquipmentRefinementRules.GetRequirements(gear))
                inventory.Receive(ItemRegistry.CreateInstance(supply.ItemId).ToInventoryItem(supply.amount * 4));
        }
        Equipment("iron_sword_001", 1, EquipmentQuality.Qualified, 1);
        Equipment("doc_spear_hunter", 0, EquipmentQuality.Poor, 2);
        Equipment("doc_armor_157", 2, EquipmentQuality.Fine, 3);
        Equipment("doc_armor_318", 3, EquipmentQuality.Qualified, 7);
        Equipment("doc_staff_myriad", 4, EquipmentQuality.Fine, 12, "rune_battle_attack");
        Equipment("doc_staff_world", 5, EquipmentQuality.Excellent, 20, "rune_battle_attack", "rune_battle_fang", "rune_battle_eff");

        StockRecoverySamples();
        StockWorkshopGems();
        StockWorkshopDecorations();
        StockWorkshopShards();
        inventory.OpenAtFirstPage();
        OpenBaseBlacksmith();
    }

    private void StockRecoverySamples()
    {
        var dagger=EquipmentRegistry.Find("doc_dagger_04_mist").CreateInstance();
        dagger.SetQuality(EquipmentQuality.Qualified);
        inventory.Receive(dagger.ToInventoryItem());

        void Inlaid(string id,int level,string gem,params string[] runes)
        {
            var gear=EquipmentRegistry.Find(id).CreateInstance();
            gear.SetQuality(EquipmentQuality.Fine);
            gear.socketCount=level;
            gear.socketedGems.Add(GemRegistry.CreateInstance(gem,
                new GemAttributes { quality=180, luster=150, pattern=210 }));
            gear.socketedCount=gear.GetUsedSocketCount();
            gear.processMarks|=ProcessMark.Setting;
            gear.magicCapacity=20;
            foreach(var rune in runes)
                RuneSocketSystem.TrySocketRuneDirect(gear,RuneRegistry.Find(rune).CreateInstance(),out _);
            inventory.Receive(gear.ToInventoryItem());
        }
        Inlaid("doc_armor_219",1,"gem_1");
        Inlaid("doc_sword_07_ragnarok",5,"gem_25","rune_battle_attack","rune_destruction_counter",
            "rune_destruction_break","rune_battle_thor");
    }

    private void StockWorkshopGems()
    {
        // 复合配方会消耗低阶成品宝石，每份原料都需要独立的物品实例。
        GameItem Gem(string id, int quality, int luster, int pattern) =>
            GemRegistry.CreateInstance(id, new GemAttributes { quality = quality, luster = luster, pattern = pattern });

        // 先给临界三维的样品。测试档覆盖 0～5 点，正常生成仍限 1～3 点。
        void Sample(int index,int points,int quality,int luster,int pattern)
        {
            var stone=ItemRegistry.CreateInstance("raw_gem_"+index);
            stone.StonePoints=points;
            stone.rawGemAttributes=new RawGemAttributes {quality=quality,luster=luster,pattern=pattern};
            inventory.Receive(stone.ToInventoryItem());
        }
        for(int n=5;n>=0;n--) Sample(1,n,295+n,280+n*4,285+n*3);
        Sample(8,5,240,300,175);
        Sample(15,4,235,155,300);
        Sample(2,3,10,160,295);
        Sample(3,3,90,235,130);

        foreach (var id in new[] { "gem_1", "gem_2", "gem_3", "gem_6", "gem_7", "gem_11", "gem_13", "gem_19", "gem_25" })
        {
            var recipe = GemRegistry.Find(id);
            blacksmithWorkshop.BlueprintProficiency.Grant(id);
            inventory.Receive(Gem(id, 180, 160, 200).ToInventoryItem());
            foreach (var input in recipe.materialRequirements)
            for (int i = 0; i < input.amount * 2; i++)
            {
                var material = GemRegistry.Find(input.definitionId) == null
                    ? ItemRegistry.CreateInstance(input.definitionId)
                    : i % 2 == 0 ? Gem(input.definitionId, 210, 150, 120) : Gem(input.definitionId, 130, 180, 220);
                inventory.Receive(material.ToInventoryItem());
            }
        }
    }
}
