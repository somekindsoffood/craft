using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed partial class GamePlaceholder : MonoBehaviour
{
    private CampaignProgress campaign;
    private CraftBlessing craftBlessing = new();
    private bool restoredInventory;

    private const float BaseWorldScreenSpan = 3f;
    private const float BaseWorldWidth = 192f;
    private const float DefaultZoom = 4f;
    private const float MinZoom = 1f;
    private const float MaxZoom = 4f;
    private const float EdgeScrollZone = 34f;
    private const float EdgeScrollSpeed = 620f;
    private const float KeyboardScrollSpeed = 1200f;
    private const float KeyboardZoomSpeed = 1.8f;
    private const float BottomBarHeight = 132f;
    private const int TechnologyTab = 7;
    private const int BlacksmithShortcut = 8;
    private const float NavigationGap = 6f;
    private const float NavigationEmblemScale = 1.22f;
    private const float TileMoveSeconds = 3f;
    private const int CityGarrisonTeamsPerPatrol = 10;

    private GeneratedWorld world;
    private WorldGenerationSettings settings;
    private WorldLocation selectedLocation;
    private int selectedRegionIndex = -1;
    private Vector2 regionListScroll;
    private Vector2 mapInfoScroll;
    private Rect mapInfoRect;
    private PlayerTeamSystem playerTeams;
    private PlayerTeam activeTeam;
    private string playerName;
    private InventorySystem inventory;
    private CharacterPartySystem party => activeTeam?.Characters;
    private GameCharacter selectedCharacter => InspectedMember.Character;
    private GameCharacter selectedCraftsman => party?.SelectedCraftsman;
    private bool playerCompanySelected;
    private MapWarband selectedMapWarband;
    private readonly List<BattleEncounter> battleEncounters = new();
    private BattleEncounter selectedEncounter;
    private BattleEncounter selectedMapEncounter;
    private bool battleViewOpen;
    private GameUnit selectedCatalogUnit;
    private UnitRace selectedCatalogRace;
    private bool catalogRaceExpanded = true;
    private bool showDetailedUnitInfo;
    private Vector2 catalogDetailScroll;
    private Vector2 unitCatalogListScroll;
    private Vector2 characterDetailScroll;
    private ProductionSkillTreeType selectedProductionSkillTree = ProductionSkillTreeType.Forging;
    private string selectedProductionSkillNodeId;
    private Vector2 productionSkillTreeScroll;
    private string selectedBlueprintId;
    private string selectedBlacksmithBlueprintId;
    private Vector2 blueprintGalleryScroll;
    private Vector2 blueprintDetailScroll;
    private int selectedBlueprintTypeFilter = -1;
    private string craftNotice;
    private int selectedBattleReportIndex = -1;
    private Vector2 battleReportScroll;

    private Texture2D panelTexture;
    private Texture2D panelLightTexture;
    private Texture2D teamBackgroundTexture;
    private Texture2D characterOptionTexture;
    private Texture2D missionListBackgroundTexture;
    private Texture2D unitListBackgroundTexture;
    private Texture2D characterPanelBackgroundTexture;
    private Texture2D accentTexture;
    private Texture2D cityTexture;
    private Texture2D landmarkTexture;
    private Texture2D gatheringTexture;
    private Texture2D playerTexture;
    private Texture2D productionCharacterTexture;
    private Texture2D mapBackdropTexture;
    private Texture2D navigationTexture;
    private Texture2D navigationActiveTexture;
    private Texture2D navigationDividerTexture;
    private Texture2D navigationGlowTexture;
    private Texture2D settingsOverlayTexture;
    private Texture2D iconBackgroundLayer;
    private Texture2D iconFrameLayer;
    private Texture2D[] bottomNavigationIcons;
    private Texture2D[] rightNavigationIcons;
    private Texture2D settingsIconTexture;
    private readonly Dictionary<string, Texture2D> skillIconCache = new();
    private readonly Dictionary<string, Texture2D> unitPortraitCache = new();
    private readonly HashSet<Texture2D> generatedUnitPortraits = new();
    private readonly Dictionary<Texture2D, Texture2D> teamGlowCache = new();
    private readonly Dictionary<string, Texture2D> equipmentIconCache = new();
    private readonly Dictionary<string, Texture2D> itemIconCache = new();
    private readonly List<Texture2D> generatedGemIcons = new();
    private readonly HashSet<Texture2D> equipmentResourceIcons = new();
    private readonly Dictionary<int, Texture2D> blacksmithProgressRingCache = new();
    private bool settlementAssetLoaded;
    private GUIStyle headingStyle;
    private GUIStyle labelStyle;
    private GUIStyle smallStyle;
    private GUIStyle detailLineStyle;
    private Vector2 cityInventoryDetailScroll;
    private GUIStyle materialStyle;
    private GUIStyle buttonStyle;
    private GUIStyle mapLabelStyle;
    private GUIStyle playerLabelStyle;
    private GUIStyle tabStyle;
    private GUIStyle activeTabStyle;
    private GUIStyle navigationTabStyle;
    private GUIStyle activeNavigationTabStyle;
    private GUIStyle navigationIconLabelStyle;
    private GUIStyle settingsToggleStyle;
    private GUIStyle catalogRowStyle;
    private GUIStyle catalogActiveRowStyle;
    private GUIStyle characterRowNameStyle;
    private GUIStyle characterRowDetailStyle;

    private Vector2 pan;
    private Vector2 dragStart;
    private Vector2 guiMousePosition;
    private bool hasGuiMousePosition;
    private float zoom = DefaultZoom;
    private bool dragging;
    private bool dragMoved;
    private Vector2 pressPosition;
    private bool centeredOnPlayer;
    private string mapNotice;
    private float noticeUntil;
    private string notice
    {
        get => mapNotice;
        set
        {
            mapNotice = value;
            noticeUntil = Time.unscaledTime + 4f;
        }
    }
    private float worldTimeSeconds;
    private int lastEconomyDay;
    private int lastFactionRecruitDay = -1;
    private int gold = 1000;
    private int missionExperience;
    private readonly Dictionary<WorldLocation, int> cityMissionReputation = new();
    private int activeBottomTab = -1;
    private int encyclopediaConcept = 0;
    private Rect bottomBarRect;
    private Rect bottomPanelRect;
    private Rect rightNavigationRect;
    private Rect bottomNavigationHitRect;
    private Rect teamShortcutBounds;
    private bool gameSettingsOpen;
    private float settingsVolume = 0.8f;
    private bool settingsFullscreen = true;

    private bool cityInterfaceOpen;
    private bool blacksmithInterfaceOpen;
    private int selectedBlacksmithFunction = -1;
    private BlacksmithWorkshopSystem blacksmithWorkshop;
    private int selectedBlacksmithEquipmentIndex;
    // 附魔（符文镶嵌）：可一次选择多枚符文（键为背包物品 id），装备单选。
    private readonly HashSet<string> selectedBlacksmithRuneIds = new();
    private string selectedBlacksmithEquipmentItemId;
    private Vector2 blacksmithRuneScroll;
    private Vector2 blacksmithEnchantEquipmentScroll;
    private EquipmentProcessingOption selectedBlacksmithProcessingOption =
        EquipmentProcessingOption.Polish;
    private DecorationRace selectedBlacksmithDecorationRace = DecorationRace.Human;
    private string blacksmithNotice;
    private bool blacksmithToolPickerOpen;
    private int blacksmithWorkerPickerSlot = -1;
    private Vector2 blacksmithToolPickerScroll;
    private Vector2 blacksmithWorkerPickerScroll;
    private Vector2 blacksmithOperationScroll;
    private readonly Dictionary<string, int> blacksmithMaterialQualityMasks = new();
    private readonly HashSet<string> blacksmithPreferHighQualityMaterials = new();
    private int activeBuildingIndex;
    private WorldLocation cityInterfaceLocation;
    private readonly Dictionary<WorldLocation, RecruitmentBuildingSystem> cityBuildingSystems = new();
    private readonly Dictionary<WorldLocation, TavernRecruitmentSystem> tavernSystems = new();
    private int selectedRecruitmentBuildingIndex = -1;
    private string buildNotice;
    private int recruitQuantity = 1;
    private int selectedTradingGoodIndex = -1;
    private int marketPage;
    private string tradingNotice;
    private int selectedInventoryItemIndex = -1;
    private int selectedTavernRecruitIndex = -1;
    private CharacterRole tavernFilter = CharacterRole.Hero;
    private string tavernNotice;
    private Vector2 tavernListScroll;
    private Vector2 tavernDetailScroll;
    private MissionInstance selectedMission;
    private Vector2 missionListScroll;
    private string missionNotice;
    private MissionInstance selectedActiveMission;
    private Vector2 activeMissionListScroll;

    private readonly List<MapWarband> mapWarbands = new();
    private CampManager campManager;
    private MissionManager missionManager;
    private System.Random patrolRandom = new();
    private System.Random gatheringRandom = new();
    private readonly Dictionary<WorldLocation, int> cityPatrolSerials = new();
    private readonly Dictionary<WorldLocation, MapWarband> patrolGatherers = new();

    private enum SelectionTargetType { Player, Warband, Encounter, Location }

    private struct SelectionOption
    {
        public SelectionTargetType type;
        public PlayerTeam team;
        public string label;
        public MapWarband warband;
        public BattleEncounter encounter;
        public WorldLocation location;
    }

    private readonly List<SelectionOption> pendingSelectionOptions = new();
    private Rect selectionPopupRect;
    private Vector2 selectionPopupPosition;
    private readonly List<ContextActionOption> contextActionOptions = new();
    private Rect contextActionPopupRect;
    private Vector2 contextActionPopupPosition;
    private string contextActionTitle;
    private static readonly Dictionary<int, Texture2D> regionSwatchCache = new();

    private struct ContextActionOption
    {
        public ContextActionType type;
        public string label;
        public WorldLocation location;
        public MapWarband warband;
    }

    private static readonly string[] BuildingNames =
    {
        "酒馆", "铁匠铺", "领主大厅", "训练场", "交易区", "建筑区"
    };

    private static readonly string[] BuildingDescriptions =
    {
        "招募英雄与工匠，打探各地传闻与任务。",
        "打造装备与物品。",
        "查看、接受和交付任务。",
        "招募士兵，扩充军队单位。",
        "买卖商品与装备，出售战利品。",
        "查看招募建筑、城外建设与全局奇观。"
    };

    private static readonly string[] EncyclopediaConcepts =
    {
        "单位", "装备", "技能", "建筑", "种族", "物品"
    };

    private void Awake()
    {
        CityEconomy.GameDayDurationSeconds = PlayerPrefs.GetInt("Craft.FastMode", 1) == 1
            ? CityEconomy.FastModeDayDurationSeconds
            : CityEconomy.NormalModeDayDurationSeconds;
        settings = WorldGenerationSettings.Load();
        // 装备定义完成注册后再创建图纸物品，避免 ItemRegistry 与 EquipmentRegistry
        // 在静态初始化阶段互相访问。
        EquipmentBlueprintItemRules.EnsureRegistered();
        GemBlueprintItemRules.EnsureRegistered();
        world = ProceduralWorldGenerator.Generate(settings);
        InitializeExploration();
        gatheringRandom = new System.Random(settings.seed ^ unchecked((int)0x4b1d5a73));
        playerName = PlayerPrefs.GetString("Craft.PlayerName", "THE WAYFARERS");
        Vector2 spawnTile = FindPlayerSpawn();
        Vector2Int startTile = new Vector2Int((int)spawnTile.x, (int)spawnTile.y);
        // 附魔1 的全套工具、测试装备和全部符文需要三页背包。
        int inventoryPages = settings.testScenario == WorldGenerationSettings.EnchantTest ? 3 : 2;
        inventory = new InventorySystem(inventoryPages, !settings.IsTestScenario);
        if (!settings.IsTestScenario)
        {
            AddStarterMaterials(inventory);
        }
        else if (settings.testScenario == WorldGenerationSettings.ForgingTest)
        {
            AddForgingTestItems(inventory);
        }
        else if (settings.testScenario == WorldGenerationSettings.ForgingProcessingTest)
        {
            AddForgingProcessingTestItems(inventory);
        }
        else if (settings.testScenario == WorldGenerationSettings.GemTest)
        {
            AddGemTestItems(inventory);
        }
        else if (settings.testScenario == WorldGenerationSettings.EnchantTest)
        {
            AddEnchantTestItems(inventory);
        }
        else if (settings.testScenario == WorldGenerationSettings.DecorationTest)
        {
            AddDecorationTestItems(inventory);
        }
        bool isForgingTest = settings.testScenario == WorldGenerationSettings.ForgingTest ||
            settings.testScenario == WorldGenerationSettings.ForgingProcessingTest ||
            settings.testScenario == WorldGenerationSettings.GemTest ||
            settings.testScenario == WorldGenerationSettings.EnchantTest ||
            settings.testScenario == WorldGenerationSettings.DecorationTest;
        bool heroTest = settings.testScenario == WorldGenerationSettings.HeroEquipmentTest;
        bool teamTest = settings.testScenario == WorldGenerationSettings.TeamTest;
        if (teamTest)
            playerTeams = PlayerTeamSystem.CreateTeamTest(startTile, TileCenter(spawnTile));
        else
        {
            var startingCharacters = heroTest
                ? CreateHeroEquipmentTest(inventory, new System.Random())
                : isForgingTest
                ? new CharacterPartySystem(new[] { "character_004" })
                : new CharacterPartySystem();
            playerTeams = new PlayerTeamSystem(startTile, TileCenter(spawnTile), startingCharacters,
                new PartySystem(!heroTest && settings.testScenario != WorldGenerationSettings.SiteTest));
        }
        activeTeam = playerTeams.FirstTeam;
        if (!settings.IsTestScenario)
        {
            campaign = new CampaignProgress();
            LoadPlayerTeams();
            foreach (var team in playerTeams.Teams)
                foreach (var person in team.Characters.Members) person.LearnProfessionSkills();
        }
        upperTeam = activeTeam;
        lowerTeam = playerTeams.Base;
        if (settings.testScenario == WorldGenerationSettings.ForgingTest)
        {
            UnlockForgingTestSkills(party.SelectedCharacter);
        }
        else if (settings.testScenario == WorldGenerationSettings.ForgingProcessingTest)
        {
            UnlockForgingProcessingTestSkills(party.SelectedCharacter);
        }
        else if (settings.testScenario == WorldGenerationSettings.GemTest)
        {
            UnlockGemTestSkills(party.SelectedCharacter);
        }
        else if (settings.testScenario == WorldGenerationSettings.EnchantTest)
        {
            UnlockEnchantTestSkills(party.SelectedCharacter);
        }
        blacksmithWorkshop = new BlacksmithWorkshopSystem(!settings.IsTestScenario);
        blacksmithWorkshop.Blessing = craftBlessing;
        if (settings.IsTestScenario)
            foreach (var kind in BlessingKinds) craftBlessing.AddCharge(kind, CraftBlessing.Capacity);
        if (campaign != null) blacksmithWorkshop.CraftCompleted = campaign.CompleteCraft;
        blacksmithWorkshop.CraftExperience = GrantProductionExperience;
        inventory.SetWarehouse();
        foreach (var team in playerTeams.Teams)
            if (!team.IsBase) BindBag(team.Bag);
        inventory.EnableBlacksmithCounter();
        inventory.Counter.Blessing = craftBlessing;
        if (settings.IsTestScenario && !teamTest)
        {
            WorldLocation town = world.locations.Find(location => location.IsSettlement);
            if (town != null) playerTeams.SetBaseCity(town, TileCenter(town.tile));
            if (settings.testScenario == WorldGenerationSettings.SaleTest)
                AddSaleTestItems(inventory);
        }
        if (playerTeams.Base != null) playerTeams.Base.Bag = inventory;
        BindBag(inventory);
        if (heroTest) foreach (var entry in inventory.GetItems()) inventory.TransferTo(TeamBag, entry);
        if (settings.IsTestScenario &&
            (settings.testScenario == WorldGenerationSettings.ForgingTest ||
             settings.testScenario == WorldGenerationSettings.BlueprintTest ||
             settings.testScenario == WorldGenerationSettings.GemTest ||
             settings.testScenario == WorldGenerationSettings.EnchantTest))
        {
            blacksmithWorkshop.BlueprintProficiency.UnlockAllBlueprints();
            if (settings.testScenario == WorldGenerationSettings.BlueprintTest)
                GrantBlueprintTestItems();
        }
        else if (!heroTest && !teamTest && settings.testScenario != WorldGenerationSettings.SaleTest &&
                 settings.testScenario != WorldGenerationSettings.ForgingProcessingTest &&
                 settings.testScenario != WorldGenerationSettings.EnchantTest &&
                 settings.testScenario != WorldGenerationSettings.DecorationTest)
        {
            if (!restoredInventory) GrantStarterBlueprints(inventory);
        }

        SetupFactionsAndWarbands(startTile);
        RestoreCities();
        campManager = new CampManager(world, mapWarbands, settings.seed);
        campManager.CampRemoved += OnCampRemoved;
        campManager.IsPlayerTile = tile =>
        {
            foreach (PlayerTeam team in playerTeams.Teams)
                if (team.currentTile == tile) return true;
            return false;
        };
        if (campaign != null) campManager.Strength = () => Mathf.RoundToInt(EnemyStrength());
        if (!settings.IsTestScenario) campManager.InitializeStartingCamps(0);
        InitializeSites();
        UpdateExploration();
        missionManager = new MissionManager(world, mapWarbands, campManager,
            settings.seed ^ unchecked((int)0x13c5a9d1), 0, settings.IsTestScenario ? null : LocalCityStrength);
        StartCityDevelopment();
        if (UnitRegistry.Units.Count > 0)
        {
            selectedCatalogUnit = UnitRegistry.Units[0];
            selectedCatalogRace = selectedCatalogUnit.race;
        }
        if (EquipmentRegistry.Definitions.Count > 0)
        {
            selectedBlueprintId = FindInitialBlueprintId();
            selectedBlacksmithBlueprintId = selectedBlueprintId;
        }

        panelTexture = MakeSolidTexture(new Color(0.035f, 0.043f, 0.041f, 0.99f));
        panelLightTexture = MakeSolidTexture(new Color(0.075f, 0.086f, 0.078f, 1f));
        teamBackgroundTexture = Resources.Load<Texture2D>(
            "UI/FantasyBorders/Panel/magic_panel_0");
        characterOptionTexture = Resources.Load<Texture2D>(
            "UI/FantasyBorders/Panel/magic_panel_3");
        missionListBackgroundTexture = Resources.Load<Texture2D>(
            "UI/FantasyBorders/Panel/magic_panel_4");
        unitListBackgroundTexture = Resources.Load<Texture2D>(
            "UI/FantasyBorders/Panel/magic_panel_5");
        characterPanelBackgroundTexture = Resources.Load<Texture2D>(
            "UI/FantasyBorders/Panel/magic_panel_6");
        foreach (Texture2D backgroundTexture in new[]
                 {
                     teamBackgroundTexture,
                     characterOptionTexture,
                     missionListBackgroundTexture,
                     unitListBackgroundTexture,
                     characterPanelBackgroundTexture
                 })
        {
            if (backgroundTexture == null) continue;
            backgroundTexture.wrapMode = TextureWrapMode.Repeat;
            backgroundTexture.filterMode = FilterMode.Bilinear;
        }
        accentTexture = MakeSolidTexture(new Color(0.72f, 0.55f, 0.23f, 1f));
        mapBackdropTexture = MakeSolidTexture(new Color(0.08f, 0.14f, 0.15f, 1f));
        navigationTexture = MakeSolidTexture(FantasyUITheme.Surface);
        navigationActiveTexture = MakeSolidTexture(new Color32(62, 55, 39, 255));
        navigationDividerTexture = MakeSolidTexture(new Color(0.10f, 0.11f, 0.10f, 1f));
        navigationGlowTexture = MakeRadialGlowTexture(96);
        settingsOverlayTexture = MakeSolidTexture(new Color(0f, 0f, 0f, 0.68f));
        settingsVolume = PlayerPrefs.GetFloat("Craft.Volume", AudioListener.volume);
        settingsFullscreen = PlayerPrefs.GetInt("Craft.Fullscreen", 1) == 1;
        LoadNavigationIcons();
        cityTexture = Resources.Load<Texture2D>("Images/city_0");
        settlementAssetLoaded = cityTexture != null;
        if (cityTexture == null)
        {
            cityTexture = MakeSettlementIcon(true);
        }
        landmarkTexture = MakeLandmarkIcon();
        gatheringTexture = MakeGatheringIcon();
        playerTexture = MakePlayerIcon();
        productionCharacterTexture = MakeProductionCharacterIcon();
    }

    private void LoadNavigationIcons()
    {
        const string root = "UI/MainMenu/Icons/";
        const string layerRoot = "UI/MainMenu/Layers/";
        iconBackgroundLayer = Resources.Load<Texture2D>(layerRoot + "background");
        iconFrameLayer = Resources.Load<Texture2D>(layerRoot + "frame");
        string[] bottomPaths = { root + "team", root + "items", root + "missions", root + "map",
            "equipments/warhammer/warhammer_heavypressure" };
        string[] rightNames = { "blueprints", "reports", "units" };
        bottomNavigationIcons = new Texture2D[bottomPaths.Length];
        rightNavigationIcons = new Texture2D[rightNames.Length];
        for (int index = 0; index < bottomPaths.Length; index++)
        {
            bottomNavigationIcons[index] = Resources.Load<Texture2D>(bottomPaths[index]);
        }
        for (int index = 0; index < rightNames.Length; index++)
        {
            rightNavigationIcons[index] = Resources.Load<Texture2D>(root + rightNames[index]);
        }
        settingsIconTexture = Resources.Load<Texture2D>(root + "settings");
    }

    private static void AddStarterMaterials(InventorySystem inventory)
    {
        if (inventory == null) return;

        // 汇总全部1阶武器/护甲图纸的需求，开局材料足够各制造一件基础装备。
        var starterMaterialAmounts = new Dictionary<string, int>();
        foreach (EquipmentDefinition definition in EquipmentRegistry.Definitions)
        {
            if (definition == null || definition.rank != 1 ||
                (definition.type != EquipmentType.Weapon && definition.type != EquipmentType.Armor) ||
                !BlacksmithFunctionRules.TryGetBlueprintFunction(definition, out _))
            {
                continue;
            }

            foreach (EquipmentMaterialRequirement material in definition.materialRequirements)
            {
                if (material == null || string.IsNullOrWhiteSpace(material.id)) continue;
                starterMaterialAmounts[material.id] =
                    starterMaterialAmounts.TryGetValue(material.id, out int amount)
                        ? amount + material.amount
                        : material.amount;
            }
        }

        foreach (KeyValuePair<string, int> entry in starterMaterialAmounts)
        {
            GameItem material = ItemRegistry.CreateInstance(entry.Key);
            if (material == null) continue;
            InventoryItem inventoryItem = material.ToInventoryItem(entry.Value);
            inventory.EnsureCapacityFor(inventoryItem);
            inventory.AddItem(inventoryItem);
        }

        // 六项基础铁匠铺功能各配发一个1阶工具；宝石加工沿用加工工具。
        for (int index = 0; index < BlacksmithWorkshopSystem.FunctionCount; index++)
        {
            string toolId = BlacksmithFunctionRules.ToolId((BlacksmithFunction)index, 1);
            GameItem tool = ItemRegistry.CreateInstance(toolId);
            if (tool != null) inventory.AddItem(tool.ToInventoryItem());
        }
    }

    private void GrantStarterBlueprints(InventorySystem starterInventory)
    {
        if (blacksmithWorkshop == null) return;
        foreach (EquipmentDefinition definition in EquipmentRegistry.Definitions)
        {
            if (definition == null || definition.rank != 1 ||
                (definition.type != EquipmentType.Weapon && definition.type != EquipmentType.Armor))
            {
                continue;
            }
            if (blacksmithWorkshop.BlueprintProficiency.IsUnlocked(definition.id)) continue;
            GameItem blueprint = ItemRegistry.CreateInstance(
                EquipmentBlueprintItemRules.GetItemId(definition.id));
            if (blueprint == null || starterInventory == null) continue;
            InventoryItem blueprintItem = blueprint.ToInventoryItem();
            starterInventory.EnsureCapacityFor(blueprintItem);
            starterInventory.AddItem(blueprintItem);
        }
    }

    private void BindBag(InventorySystem bag)
    {
        bag.EquipmentIconProvider = GetEquipmentIcon;
        bag.ItemIconProvider = GetItemIcon;
        bag.BlueprintUseHandler = entry => LearnBlueprintFromInventory(entry, bag);
        bag.BlueprintIsUnlocked = id => blacksmithWorkshop.BlueprintProficiency.IsUnlocked(id);
    }

    private bool LearnBlueprintFromInventory(InventoryItem inventoryItem, InventorySystem source = null)
    {
        var inventory = source ?? this.inventory;
        if (inventoryItem?.item == null || inventory == null || blacksmithWorkshop == null ||
            (!EquipmentBlueprintItemRules.TryGetEquipmentDefinitionId(
                inventoryItem.item.definitionId, out string equipmentId) &&
             !GemBlueprintItemRules.TryGetGemDefinitionId(
                inventoryItem.item.definitionId, out string gemId))) return false;

        if (GemBlueprintItemRules.TryGetGemDefinitionId(inventoryItem.item.definitionId,
            out string learnedGemId))
        {
            BlueprintProficiencyTracker gemTracker = blacksmithWorkshop.BlueprintProficiency;
            if (gemTracker.IsUnlocked(learnedGemId) ||
                !inventory.TryRemoveItemQuantity(inventoryItem, 1)) return false;
            if (gemTracker.Unlock(learnedGemId)) return true;
            GameItem restoredGemBlueprint = inventoryItem.item.Copy();
            restoredGemBlueprint.instanceId = System.Guid.NewGuid().ToString("N");
            InventoryItem restored = restoredGemBlueprint.ToInventoryItem();
            inventory.EnsureCapacityFor(restored);
            inventory.AddItem(restored);
            return false;
        }

        EquipmentDefinition definition = EquipmentRegistry.Find(equipmentId);
        BlueprintProficiencyTracker tracker = blacksmithWorkshop.BlueprintProficiency;
        if (definition == null || tracker.IsUnlocked(equipmentId) ||
            !inventory.TryRemoveItemQuantity(inventoryItem, 1)) return false;

        if (tracker.Unlock(equipmentId)) return true;
        GameItem restoredItem = inventoryItem.item.Copy();
        restoredItem.instanceId = System.Guid.NewGuid().ToString("N");
        inventory.EnsureCapacityFor(restoredItem.ToInventoryItem());
        inventory.AddItem(restoredItem.ToInventoryItem());
        return false;
    }

    private string FindInitialBlueprintId()
    {
        if (blacksmithWorkshop == null) return null;
        foreach (EquipmentDefinition definition in EquipmentRegistry.Definitions)
        {
            if (definition != null && blacksmithWorkshop.BlueprintProficiency.IsUnlocked(definition.id))
                return definition.id;
        }
        foreach (EquipmentDefinition definition in EquipmentRegistry.Definitions)
        {
            if (definition != null &&
                inventory.HasItem(EquipmentBlueprintItemRules.GetItemId(definition.id)))
                return definition.id;
        }
        return null;
    }

    private static void AddForgingTestItems(InventorySystem inventory)
    {
        if (inventory == null) return;
        AddAllBlacksmithTools(inventory);
        for (int tier = 1; tier <= CraftRelic.MaxTier; tier++)
        for (int i = 0; i < CraftRelic.VariantsPerTier; i++)
            inventory.Receive(ItemRegistry.CreateInstance(CraftRelic.Id(tier, i)).ToInventoryItem(i == 0 ? 4 : 3));

        foreach (ItemDefinition definition in ItemRegistry.Definitions)
        {
            if (!IsForgingTestMaterial(definition)) continue;
            GameItem material = definition.CreateInstance();
            material.SetQuality(ItemQuality.Perfect);
            InventoryItem materialItem = material.ToInventoryItem(100);
            inventory.EnsureCapacityFor(materialItem);
            inventory.AddItem(materialItem);
        }
    }

    private static void AddAllBlacksmithTools(InventorySystem inventory)
    {
        if (inventory == null) return;
        const ToolCapability blacksmithTools =
            ToolCapability.BlacksmithForging |
            ToolCapability.BlacksmithCrafting |
            ToolCapability.BlacksmithProcessing |
            ToolCapability.BlacksmithSocketing |
            ToolCapability.BlacksmithEnchanting |
            ToolCapability.BlacksmithDecoration;

        foreach (ItemDefinition definition in ItemRegistry.Definitions)
        {
            if (definition == null) continue;

            if (definition.IsTool && (definition.toolCapabilities & blacksmithTools) != 0)
            {
                GameItem tool = definition.CreateInstance();
                InventoryItem toolItem = tool.ToInventoryItem();
                inventory.EnsureCapacityFor(toolItem);
                inventory.AddItem(toolItem);
            }
        }
    }

    private static void AddForgingProcessingTestItems(InventorySystem inventory)
    {
        if (inventory == null) return;
        AddAllBlacksmithTools(inventory);

        foreach (ItemDefinition definition in ItemRegistry.Definitions)
        {
            if (definition?.type != ItemType.ProcessingSupply) continue;
            InventoryItem supply = definition.CreateInstance().ToInventoryItem(100);
            inventory.EnsureCapacityFor(supply);
            inventory.AddItem(supply);
        }

        string[] swordNames =
        {
            "铁剑", "阔剑", "霜纹剑", "晨曦之刃", "龙焰之剑", "灰烬使者", "王者之剑"
        };
        int[] swordValues = { 70, 160, 320, 800, 1520, 3200, 5120 };
        string[] shieldNames =
        {
            "木盾", "圆盾", "骑士盾", "龙鳞盾", "秘银盾", "血誓盾", "皇帝盾"
        };
        int[] shieldValues = { 60, 140, 400, 500, 1600, 2480, 5440 };

        for (int rank = EquipmentQualityRules.MinRank; rank <= EquipmentQualityRules.MaxRank; rank++)
        {
            AddForgingProcessingTestEquipment(inventory, new EquipmentDefinition
            {
                id = $"test_forging_2_sword_{rank}",
                displayName = swordNames[rank - 1],
                category = "剑",
                type = EquipmentType.Weapon,
                rank = rank,
                quality = EquipmentQualityRules.DefaultQuality,
                value = swordValues[rank - 1],
                color = new Color(0.62f, 0.64f, 0.68f),
                baseCombatStats = EquipmentCombatStatsCatalog.Find(
                    "剑", swordNames[rank - 1], rank)
            });
            AddForgingProcessingTestEquipment(inventory, new EquipmentDefinition
            {
                id = $"test_forging_2_shield_{rank}",
                displayName = shieldNames[rank - 1],
                category = "盾牌",
                type = EquipmentType.Shield,
                rank = rank,
                quality = EquipmentQualityRules.DefaultQuality,
                value = shieldValues[rank - 1],
                color = new Color(0.48f, 0.34f, 0.22f),
                baseCombatStats = EquipmentCombatStatsCatalog.Find(
                    "盾牌", shieldNames[rank - 1], rank)
            });
        }
    }

    private static void AddGemTestItems(InventorySystem inventory)
    {
        if (inventory == null) return;

        // 保留开槽和镶嵌测试工具，并提供所有宝石配方所需的加工工具。
        string[] gemTestToolIds =
        {
            BlacksmithFunctionRules.ToolId(BlacksmithFunction.Processing, 1),
            BlacksmithFunctionRules.ToolId(BlacksmithFunction.Processing, 2),
            BlacksmithFunctionRules.ToolId(BlacksmithFunction.Processing, 3),
            BlacksmithFunctionRules.ToolId(BlacksmithFunction.Processing, 4),
            BlacksmithFunctionRules.ToolId(BlacksmithFunction.Processing, 5),
            BlacksmithFunctionRules.ToolId(BlacksmithFunction.Socketing, 1)
        };
        foreach (string toolId in gemTestToolIds)
        {
            GameItem tool = ItemRegistry.CreateInstance(toolId);
            if (tool == null) continue;
            InventoryItem toolItem = tool.ToInventoryItem();
            inventory.EnsureCapacityFor(toolItem);
            inventory.AddItem(toolItem);
        }

        // 三件独立成品装备，用于测试初始凹槽和后续开槽。每件装备保留独立加工次数。
        string[] equipmentIds =
        {
            "rusty_dagger_001",
            "iron_sword_001",
            "leather_armor_001"
        };
        foreach (string equipmentId in equipmentIds)
        {
            EquipmentDefinition definition = EquipmentRegistry.Find(equipmentId);
            if (definition == null) continue;
            InventoryItem equipmentItem = definition.CreateInstance().ToInventoryItem();
            inventory.EnsureCapacityFor(equipmentItem);
            inventory.AddItem(equipmentItem);
        }

        foreach (ItemDefinition definition in ItemRegistry.Definitions)
        {
            if (definition?.type != ItemType.RawGem) continue;

            // 每次单独创建实例，确保同一种原石的10个样本各自拥有随机属性。
            for (int copyIndex = 0; copyIndex < 10; copyIndex++)
            {
                InventoryItem rawGem = definition.CreateInstance().ToInventoryItem();
                inventory.EnsureCapacityFor(rawGem);
                inventory.AddItem(rawGem);
            }
        }

        // 宝石1测试场景直接提供全部35张宝石图纸，便于测试各阶原石与成品宝石的混合配方。
        foreach (GemDefinition definition in GemRegistry.Definitions)
        {
            if (definition == null) continue;
            GameItem blueprint = ItemRegistry.CreateInstance(
                GemBlueprintItemRules.GetItemId(definition.id));
            if (blueprint == null) continue;
            InventoryItem blueprintItem = blueprint.ToInventoryItem();
            inventory.EnsureCapacityFor(blueprintItem);
            inventory.AddItem(blueprintItem);
        }
    }

    private static void AddEnchantTestItems(InventorySystem inventory)
    {
        if (inventory == null) return;

        // 刻印属于“加工”工艺：需要加工工具，且装备必须仍有剩余加工次数。
        AddAllBlacksmithTools(inventory);
        // 额外显式补齐 1-7 阶附魔（魔法）工具，便于同时验证附魔相关能力。
        foreach (ItemDefinition definition in ItemRegistry.Definitions)
        {
            if (definition == null || !definition.IsTool) continue;
            if ((definition.toolCapabilities & ToolCapability.BlacksmithEnchanting) == 0)
                continue;
            if (inventory.HasItem(definition.id)) continue;
            InventoryItem toolItem = definition.CreateInstance().ToInventoryItem();
            inventory.EnsureCapacityFor(toolItem);
            inventory.AddItem(toolItem);
        }

        AddEnchantTestRankOneEquipment(inventory);
        AddEnchantTestRankCoverage(inventory);
        AddEnchantTestRunes(inventory);
        AddEnchantTestResonanceSample(inventory);
    }

    /// <summary>
    /// 装饰1：背包只保留装饰品、1-7 阶剑与一件 7 阶装饰工具。
    /// </summary>
    private static void AddDecorationTestItems(InventorySystem inventory)
    {
        if (inventory == null) return;

        GameItem tool = ItemRegistry.CreateInstance(
            BlacksmithFunctionRules.ToolId(
                BlacksmithFunction.Decoration, EquipmentQualityRules.MaxRank));
        if (tool != null)
        {
            InventoryItem toolItem = tool.ToInventoryItem();
            inventory.EnsureCapacityFor(toolItem);
            inventory.AddItem(toolItem);
        }

        // 全部装饰品各 200 件，最大堆叠正好 200，因此每种占一格。
        foreach (ItemDefinition definition in ItemRegistry.Definitions)
        {
            if (definition?.type != ItemType.Decoration) continue;
            InventoryItem item = definition.CreateInstance().ToInventoryItem(200);
            inventory.EnsureCapacityFor(item);
            inventory.AddItem(item);
        }

        string[] swordNames =
        {
            "铁剑", "阔剑", "霜纹剑", "晨曦之刃", "龙焰之剑", "灰烬使者", "王者之剑"
        };
        int[] swordValues = { 70, 160, 320, 800, 1520, 3200, 5120 };
        for (int rank = EquipmentQualityRules.MinRank;
             rank <= EquipmentQualityRules.MaxRank; rank++)
        {
            EquipmentItem sword = new EquipmentDefinition
            {
                id = $"test_decoration_sword_{rank}",
                displayName = swordNames[rank - 1],
                category = "剑",
                type = EquipmentType.Weapon,
                rank = rank,
                quality = EquipmentQualityRules.DefaultQuality,
                value = swordValues[rank - 1],
                color = new Color(0.62f, 0.64f, 0.68f),
                baseCombatStats = EquipmentCombatStatsCatalog.Find(
                    "剑", swordNames[rank - 1], rank)
            }.CreateInstance();
            InventoryItem item = sword.ToInventoryItem();
            inventory.EnsureCapacityFor(item);
            inventory.AddItem(item);
        }
    }

    /// <summary>
    /// 附魔1 预置渡鸦、双狼、女武神、神驹，直接展示战斗 4 与创世 4。
    /// </summary>
    private static void AddEnchantTestResonanceSample(InventorySystem inventory)
    {
        EquipmentDefinition definition = EquipmentRegistry.Find("doc_armor_198");
        if (inventory == null || definition == null) return;

        EquipmentItem equipment = definition.CreateInstance();
        equipment.runeSlotCount = EquipmentProcessingRules.MaxRuneSlotCount;
        equipment.magicCapacity = EquipmentProcessingRules.MaxMagicValue;
        string[] runeIds =
        {
            "rune_battle_attack",
            "rune_battle_eff",
            "rune_battle_counter",
            "rune_battle_break"
        };
        foreach (string runeId in runeIds)
        {
            RuneDefinition runeDefinition = RuneRegistry.Find(runeId);
            if (runeDefinition == null) continue;
            RuneSocketSystem.TrySocketRuneDirect(equipment, runeDefinition.CreateInstance(), out _);
        }

        InventoryItem item = equipment.ToInventoryItem();
        inventory.EnsureCapacityFor(item);
        inventory.AddItem(item);
    }

    /// <summary>附魔1 按注册表提供全部符文各 1 枚，用于符文镶嵌/魔力消耗测试。</summary>
    private static void AddEnchantTestRunes(InventorySystem inventory)
    {
        if (inventory == null) return;
        foreach (RuneDefinition definition in RuneRegistry.Definitions)
        {
            if (definition == null) continue;
            InventoryItem runeItem = definition.CreateInstance().ToInventoryItem();
            inventory.EnsureCapacityFor(runeItem);
            inventory.AddItem(runeItem);
        }
    }

    /// <summary>
    /// 附魔1 的 5 件 1 阶装备：其中首件预置满符文槽与满魔力值，用于对照刻印收益上限，
    /// 其余四件保持默认数值，便于对比刻印前后的变化。
    /// </summary>
    private static void AddEnchantTestRankOneEquipment(InventorySystem inventory)
    {
        string[] definitionIds =
        {
            "doc_dagger_01_bone",   // 兽骨短匕
            "doc_sword_01_short",   // 短剑
            "doc_armor_198",        // 软革甲
            "doc_armor_309",        // 木盾
            "doc_armor_155"         // 布帽
        };

        for (int index = 0; index < definitionIds.Length; index++)
        {
            EquipmentDefinition definition = EquipmentRegistry.Find(definitionIds[index]);
            if (definition == null) continue;
            EquipmentItem equipment = definition.CreateInstance();
            if (index == 0)
            {
                // 满符文槽 + 满可使用魔力；已使用值保持0，用于对照刻印收益上限。
                equipment.runeSlotCount = EquipmentProcessingRules.MaxRuneSlotCount;
                equipment.magicCapacity = EquipmentProcessingRules.MaxMagicValue;
            }
            InventoryItem item = equipment.ToInventoryItem();
            inventory.EnsureCapacityFor(item);
            inventory.AddItem(item);
        }
    }

    private static void AddEnchantTestRankCoverage(InventorySystem inventory)
    {
        string[] swordNames =
        {
            "铁剑", "阔剑", "霜纹剑", "晨曦之刃", "龙焰之剑", "灰烬使者", "王者之剑"
        };
        int[] swordValues = { 70, 160, 320, 800, 1520, 3200, 5120 };
        string[] shieldNames =
        {
            "木盾", "圆盾", "骑士盾", "龙鳞盾", "秘银盾", "血誓盾", "皇帝盾"
        };
        int[] shieldValues = { 60, 140, 400, 500, 1600, 2480, 5440 };

        for (int rank = EquipmentQualityRules.MinRank; rank <= EquipmentQualityRules.MaxRank; rank++)
        {
            AddForgingProcessingTestEquipment(inventory, new EquipmentDefinition
            {
                id = $"test_enchant_sword_{rank}",
                displayName = swordNames[rank - 1],
                category = "剑",
                type = EquipmentType.Weapon,
                rank = rank,
                quality = EquipmentQualityRules.DefaultQuality,
                value = swordValues[rank - 1],
                // 附魔1测试装备预置符文槽，便于直接验证刻印与魔力累计。
                runeSlotCount = EquipmentProcessingRules.MaxRuneSlotCount,
                color = new Color(0.62f, 0.64f, 0.68f),
                baseCombatStats = EquipmentCombatStatsCatalog.Find(
                    "剑", swordNames[rank - 1], rank)
            });
            AddForgingProcessingTestEquipment(inventory, new EquipmentDefinition
            {
                id = $"test_enchant_shield_{rank}",
                displayName = shieldNames[rank - 1],
                category = "盾牌",
                type = EquipmentType.Shield,
                rank = rank,
                quality = EquipmentQualityRules.DefaultQuality,
                value = shieldValues[rank - 1],
                runeSlotCount = EquipmentProcessingRules.MaxRuneSlotCount,
                color = new Color(0.48f, 0.34f, 0.22f),
                baseCombatStats = EquipmentCombatStatsCatalog.Find(
                    "盾牌", shieldNames[rank - 1], rank)
            });
        }
    }

    private static void AddForgingProcessingTestEquipment(InventorySystem inventory,
        EquipmentDefinition definition)
    {
        if (inventory == null || definition == null) return;
        for (int copyIndex = 0; copyIndex < 2; copyIndex++)
        {
            InventoryItem item = definition.CreateInstance().ToInventoryItem();
            inventory.EnsureCapacityFor(item);
            inventory.AddItem(item);
        }
    }

    private static bool IsForgingTestMaterial(ItemDefinition definition)
    {
        if (definition == null || !definition.IsConsumableItem) return false;
        return definition.type == ItemType.Mineral || definition.type == ItemType.Wood ||
               definition.type == ItemType.Metal || definition.type == ItemType.Leather ||
               definition.type == ItemType.Bone || definition.type == ItemType.MagicStone ||
               definition.type == ItemType.Fur || definition.type == ItemType.Blood ||
               definition.type == ItemType.Soul || definition.type == ItemType.Cloth ||
               definition.type == ItemType.BuildingMaterial;
    }

    private static void UnlockForgingTestSkills(GameCharacter character)
    {
        if (character == null) return;
        ProductionSkillTreePage page = ProductionSkillTreeRegistry.Find(
            ProductionSkillTreeType.Forging);
        if (page == null) return;

        foreach (ProductionSkillTreeBranch branch in page.branches)
        {
            if (branch.id != "forging" && branch.id != "crafting" &&
                branch.id != "science" && branch.id != "magic" &&
                branch.id != "equipment_specialization")
            {
                continue;
            }

            foreach (ProductionSkillTreeNode node in branch.nodes)
            {
                if (character.GetSkillLevel(node.id, SkillType.Production) > 0) continue;
                int level = branch.id == "equipment_specialization"
                    ? EquipmentSpecializationRules.MaxLevel
                    : 1;
                GameSkill skill = SkillRegistry.CreateInstance(node.id, level);
                if (skill != null) character.AddSkill(skill);
            }
        }
    }

    private static void UnlockForgingProcessingTestSkills(GameCharacter character)
    {
        if (character == null) return;
        ProductionSkillTreePage page = ProductionSkillTreeRegistry.Find(
            ProductionSkillTreeType.Forging);
        if (page == null) return;

        foreach (ProductionSkillTreeBranch branch in page.branches)
        {
            if (branch.id != "forging") continue;
            foreach (ProductionSkillTreeNode node in branch.nodes)
            {
                if (character.GetSkillLevel(node.id, SkillType.Production) > 0) continue;
                GameSkill skill = SkillRegistry.CreateInstance(node.id);
                if (skill != null) character.AddSkill(skill);
            }
            return;
        }
    }

    private static void UnlockGemTestSkills(GameCharacter character)
    {
        if (character == null) return;
        ProductionSkillTreePage page = ProductionSkillTreeRegistry.Find(
            ProductionSkillTreeType.Processing);
        if (page == null) return;
        foreach (ProductionSkillTreeBranch branch in page.branches)
        {
            if (branch.id != "gem") continue;
            foreach (ProductionSkillTreeNode node in branch.nodes)
            {
                GameSkill skill = SkillRegistry.CreateInstance(node.id);
                if (skill != null) skill.level = node.tier;
                if (skill != null && character.GetSkillLevel(node.id, SkillType.Production) <= 0)
                    character.AddSkill(skill);
            }
        }
    }

    private static void UnlockEnchantTestSkills(GameCharacter character)
    {
        if (character == null) return;
        // 刻印不校验生产技能，但仍解锁“加工”页的工艺与符文链，便于一并验证刻印相关能力。
        ProductionSkillTreePage page = ProductionSkillTreeRegistry.Find(
            ProductionSkillTreeType.Processing);
        if (page == null) return;
        foreach (ProductionSkillTreeBranch branch in page.branches)
        {
            if (branch.id != "craftsmanship" && branch.id != "runes") continue;
            foreach (ProductionSkillTreeNode node in branch.nodes)
            {
                if (character.GetSkillLevel(node.id, SkillType.Production) > 0) continue;
                GameSkill skill = SkillRegistry.CreateInstance(node.id);
                if (skill == null) continue;
                skill.level = node.tier;
                character.AddSkill(skill);
            }
        }
    }

    private void SetupFactionsAndWarbands(Vector2Int startTile)
    {
        var random = new System.Random(settings.seed ^ 0x5f3759df);

        // 为每个城市建立势力，并建立随机敌对关系；邪恶势力与所有势力敌对
        FactionRegistry.SetupWorldFactions(world, random);
        if (settings.IsTestScenario) return;

        // 每个城市初始随机建造一个对应种族的 1 阶招募建筑
        SetupInitialCityBuildings(random);

        // 每个城市开局拥有 8 队满编 1 阶单位驻军
        SetupInitialCityGarrisons(random);

        // 在玩家出生地旁边放置一个邪恶势力战队（按当前发展度组织兵力）
        MapWarband evilWarband = CreateRandomHumanWarband(
            FactionRegistry.Evil, "暗影掠夺团", random, startTile);
        evilWarband.tile = FindTileNearby(startTile, 3, random);
        mapWarbands.Add(evilWarband);
    }

    private void SetupInitialCityGarrisons(System.Random random)
    {
        foreach (WorldLocation location in world.locations)
        {
            if (location == null || !location.IsSettlement) continue;
            if (string.IsNullOrEmpty(location.ownerFactionId)) continue;
            Faction owner = FactionRegistry.Find(location.ownerFactionId);
            if (owner == null) continue;

            var rank1Units = new List<GameUnit>();
            foreach (GameUnit unit in UnitRegistry.Units)
            {
                if (unit != null && unit.race == (UnitRace)location.race && unit.rank == 1)
                {
                    rank1Units.Add(unit);
                }
            }
            if (rank1Units.Count == 0) continue;

            for (int i = 0; i < 8; i++)
            {
                GameUnit template = rank1Units[random.Next(rank1Units.Count)];
                GameUnit member = template.Copy();
                member.formationCount = Mathf.Max(1, member.maxFormationCount);
                AddRecruitedUnitToCityWarband(owner, location, member, random);
            }
        }
    }

    private void SetupInitialCityBuildings(System.Random random)
    {
        foreach (WorldLocation location in world.locations)
        {
            if (location == null || !location.IsSettlement) continue;

            RecruitmentBuildingSystem system = GetOrCreateCityBuildingSystem(location);
            // 收集该种族所有 1 阶招募建筑
            var rank1Buildings = new List<RecruitmentBuildingDefinition>();
            foreach (RecruitmentBuildingDefinition definition in
                     RecruitmentBuildingRegistry.FindByRace(location.race))
            {
                if (definition.rank == 1) rank1Buildings.Add(definition);
            }

            if (rank1Buildings.Count == 0) continue;
            RecruitmentBuildingDefinition chosen = rank1Buildings[random.Next(rank1Buildings.Count)];
            system.ForceBuild(chosen.id);
        }
    }

    private MapWarband CreateRandomHumanWarband(Faction faction, string name, System.Random random, Vector2Int tile)
    {
        var warband = new MapWarband($"warband_{mapWarbands.Count}", faction,
            tile, name);

        int peak = campaign == null ? 7 : Mathf.RoundToInt(campaign.NpcStrength(1));
        for (int rank = Mathf.Max(1, peak - 2); rank <= peak; rank++)
        {
            var pool = new List<GameUnit>();
            foreach (GameUnit unit in UnitRegistry.Units)
            {
                if (unit != null && unit.race == UnitRace.Human && unit.rank == rank)
                {
                    pool.Add(unit);
                }
            }

            if (pool.Count == 0) continue;
            GameUnit pick = pool[random.Next(pool.Count)];
            GameUnit member = pick.Copy();
            // 满编：编队数量达到最大编队数量
            member.formationCount = Mathf.Max(1, member.maxFormationCount);
            warband.TryAddUnit(member);
        }

        return warband;
    }

    private Vector2Int FindTileNearby(Vector2Int origin, int maxDistance, System.Random random)
    {
        for (int distance = 1; distance <= Mathf.Max(1, maxDistance); distance++)
        {
            for (int attempt = 0; attempt < 48; attempt++)
            {
                int offsetX = random.Next(-distance, distance + 1);
                int offsetY = random.Next(-distance, distance + 1);
                var tile = new Vector2Int(origin.x + offsetX, origin.y + offsetY);
                if (tile == origin) continue;
                if (tile.x < 0 || tile.x >= world.width || tile.y < 0 || tile.y >= world.height)
                {
                    continue;
                }

                if (!IsPassable(tile)) continue;
                return tile;
            }
        }

        return origin;
    }

    private void Update()
    {
        if (gameSettingsOpen)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                CloseGameSettings();
            }
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (blessingPanelOpen && decision == null && !battleViewOpen) { blessingPanelOpen = false; return; }
            if (visitingBuilding != null) { CloseCityInterface(); return; }
            if (shopOverlay == ShopOverlay.Collection) shopOverlay = ShopOverlay.None;
            else if (blueprintCollectionOpen) blueprintCollectionOpen = false;
            else if (blueprintUpgradeOpen) blueprintUpgradeOpen = false;
        }

        if (playerTeams.BaseCity != null) inventory?.Counter?.Tick(Time.deltaTime);
        craftBlessing.Tick(Time.deltaTime);
        worldTimeSeconds += Time.deltaTime;
        if (campaign != null) campaign.elapsedSeconds += Time.deltaTime;
        TickSites();
        UpdateExploration();
        if (!settings.IsTestScenario)
        {
            TickDailyFactionIncome();
            TickFactionRecruitment();
            TickCityPatrols();
            TickPatrolGathering();
            TickPatrolMovement();
        }
        foreach (PlayerTeam team in playerTeams.Teams)
            StopPlayerGatheringIfUnavailable(team);
        TickGatheringSessions(Time.deltaTime);
        int currentWorldDay = Mathf.FloorToInt(
            worldTimeSeconds / CityEconomy.GameDayDurationSeconds);
        if (!settings.IsTestScenario || SiteTest)
            campManager?.ProcessThroughDay(currentWorldDay, !settings.IsTestScenario);
        missionManager?.ProcessThroughDay(currentWorldDay);
        int missionPenalty = missionManager?.ConsumePendingGoldPenalty() ?? 0;
        if (missionPenalty > 0)
        {
            gold = Mathf.Max(0, gold - missionPenalty);
            notice = $"有任务已经过期，支付违约金 {missionPenalty} 金币。";
        }

        TickBattleEncounters();
        CheckDecision();
        blacksmithWorkshop?.Tick(Time.deltaTime, inventory);
        if (blacksmithWorkshop != null &&
            blacksmithWorkshop.TryDequeueCompletionMessage(out string completionMessage))
        {
            blacksmithNotice = completionMessage;
            notice = completionMessage;
        }
        // NPC/system events can remove a target without advancing the world day.
        // Revalidate after combat settlement so affected missions disappear
        // immediately while player-cleared missions remain turn-in ready.
        missionManager?.ValidateTargets();

        // 切换指挥对象或查看一场战斗时，其余队伍仍按各自的路线前进。
        foreach (PlayerTeam team in playerTeams.Teams)
        {
            if (!team.IsDeployed || team.encounter != null) continue;
            AdvanceMovement(team);
            if (team.encounter == null) ResolveWarbandEncounters(team);
        }
        if (battleViewOpen || decision != null) return;
        if (HasMapSelection && !MapOverlayOpen && activeBottomTab < 0 && Input.GetKeyDown(KeyCode.Escape))
            ClearMapSelection();

        if (!Application.isFocused || world == null || dragging || MapOverlayOpen || activeBottomTab >= 0 ||
            !hasGuiMousePosition)
        {
            return;
        }

        Rect viewport = GetMapViewport();

        // WASD / 方向键平移地图（速度比边缘滚动快）
        Vector2 keyboardMove = Vector2.zero;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) keyboardMove.y += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) keyboardMove.y -= 1f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) keyboardMove.x += 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) keyboardMove.x -= 1f;
        if (keyboardMove.sqrMagnitude > 0f)
        {
            pan = ClampPan(pan + keyboardMove.normalized * KeyboardScrollSpeed * Time.unscaledDeltaTime, viewport);
        }

        // Z / X 平滑缩放（按住连续缩放）
        float zoomDirection = 0f;
        if (Input.GetKey(KeyCode.Z)) zoomDirection += 1f;
        if (Input.GetKey(KeyCode.X)) zoomDirection -= 1f;
        if (zoomDirection != 0f)
        {
            float oldZoom = zoom;
            zoom = Mathf.Clamp(zoom + zoomDirection * KeyboardZoomSpeed * Time.unscaledDeltaTime,
                MinZoom, MaxZoom);
            if (!Mathf.Approximately(oldZoom, zoom))
            {
                pan *= zoom / oldZoom;
                pan = ClampPan(pan, viewport);
            }
        }

        Vector2 mouse = guiMousePosition;
        if (!viewport.Contains(mouse) || mapInfoRect.Contains(mouse) || PointerOverMapNavigation(viewport, mouse))
        {
            return;
        }

        Vector2 movement = Vector2.zero;
        if (mouse.x <= viewport.xMin + EdgeScrollZone) movement.x += 1f;
        if (mouse.x >= viewport.xMax - EdgeScrollZone) movement.x -= 1f;
        if (mouse.y <= viewport.yMin + EdgeScrollZone) movement.y += 1f;
        if (mouse.y >= viewport.yMax - EdgeScrollZone) movement.y -= 1f;

        if (movement.sqrMagnitude > 0f)
        {
            pan = ClampPan(pan + movement.normalized * EdgeScrollSpeed * Time.unscaledDeltaTime, viewport);
        }

    }

    private void TickDailyFactionIncome()
    {
        if (world == null || world.locations == null) return;

        int currentDay = Mathf.FloorToInt(worldTimeSeconds / CityEconomy.GameDayDurationSeconds);
        while (lastEconomyDay < currentDay)
        {
            lastEconomyDay++;
            foreach (WorldLocation location in world.locations)
            {
                if (location == null || !location.IsSettlement) continue;

                RefreshCityMarket(location);

                if (string.IsNullOrEmpty(location.ownerFactionId)) continue;
                Faction owner = FactionRegistry.Find(location.ownerFactionId);
                owner?.AddTreasury(CityEconomy.CalculateDailyIncome(location.prosperity));
            }
            // 工程完工会向地图添加地点，在遍历结束后执行。
            TickCityDevelopment(lastEconomyDay);
        }
    }

    /// <summary>
    /// 每天让拥有城市的王国势力按其国库富余程度招募士兵：
    /// 国库可负担的招募成本倍数越高，招募概率越大；同时按势力分组，
    /// 让兵力较少的城市获得更高招募概率，使势力在所有城市间相对均衡扩军。
    /// </summary>
    private void TickFactionRecruitment()
    {
        if (world == null || world.locations == null) return;

        int currentDay = Mathf.FloorToInt(worldTimeSeconds / CityEconomy.GameDayDurationSeconds);
        if (lastFactionRecruitDay >= 0 && currentDay - lastFactionRecruitDay < 1) return;
        lastFactionRecruitDay = currentDay;

        var random = new System.Random(settings.seed ^ (currentDay * 7919));

        // 按势力分组：同一势力的多个城市统一调度招募
        var factionCities = new Dictionary<Faction, List<WorldLocation>>();
        foreach (WorldLocation location in world.locations)
        {
            if (location == null || !location.IsSettlement) continue;
            if (string.IsNullOrEmpty(location.ownerFactionId)) continue;
            Faction owner = FactionRegistry.Find(location.ownerFactionId);
            if (owner == null || owner.isPlayer) continue;

            if (!factionCities.TryGetValue(owner, out List<WorldLocation> cities))
            {
                cities = new List<WorldLocation>();
                factionCities[owner] = cities;
            }
            cities.Add(location);
        }

        foreach (KeyValuePair<Faction, List<WorldLocation>> pair in factionCities)
        {
            Faction owner = pair.Key;
            List<WorldLocation> cities = pair.Value;

            // 统计各城市当前驻军兵力与势力平均兵力，用于均衡系数
            var cityPowers = new List<int>(cities.Count);
            int totalPower = 0;
            foreach (WorldLocation location in cities)
            {
                int power = GetCityGarrisonTotal(location);
                cityPowers.Add(power);
                totalPower += power;
            }
            float averagePower = totalPower / (float)Mathf.Max(1, cities.Count);

            for (int i = 0; i < cities.Count; i++)
            {
                WorldLocation location = cities[i];
            RecruitmentBuildingSystem system = GetOrCreateCityBuildingSystem(location);
            int stage = campaign == null ? GetCityLevel(location) :
                Mathf.RoundToInt(campaign.NpcStrength(LocalCityStrength(location)));
            // 每天最多新建一座同期兵营。依旧需要国库出资，已参战的部队不变。
            if (campaign != null && stage >= 2 && !owner.isPlayer)
            {
                int price = 3 * EconomyRules.RewardValue(stage);
                foreach (var building in RecruitmentBuildingRegistry.FindByRace(location.race))
                {
                    if (building.rank != stage || !system.CanBuild(building) || owner.treasury < price) continue;
                    owner.treasury -= price;
                    system.ForceBuild(building.id);
                    break;
                }
            }
            var builtBuildings = new List<RecruitmentBuildingDefinition>();
            foreach (RecruitmentBuildingDefinition definition in
                     RecruitmentBuildingRegistry.FindByRace(location.race))
            {
                if (system.IsBuilt(definition.id) && (campaign == null || definition.rank <= stage))
                    builtBuildings.Add(definition);
            }
            if (builtBuildings.Count == 0) continue;

            // 约 70% 概率优先选择驻军中已有且未满编的单位类型补员；
            // 其余 30% 随机选已建招募建筑（可能开启新的兵种编队）
            List<MapWarband> garrisonWarbands = GetCityGarrisonWarbands(location);
            var fillBuildings = new List<RecruitmentBuildingDefinition>();
            foreach (RecruitmentBuildingDefinition definition in builtBuildings)
            {
                bool hasRoom = false;
                foreach (MapWarband garrison in garrisonWarbands)
                {
                    if (garrison == null) continue;
                    foreach (GameUnit member in garrison.Members)
                    {
                        if (member != null && member.id == definition.unitId &&
                            member.formationCount < member.maxFormationCount)
                        {
                            hasRoom = true;
                            break;
                        }
                    }
                    if (hasRoom) break;
                }
                if (hasRoom) fillBuildings.Add(definition);
            }

            // 每天可从多座建筑招募：打乱可补员建筑与其他建筑，
            // 每座按 70% 优先补员、30% 随机开新兵种；国库越富余同时招募的建筑越多（上限 6 座）
            var fillIdSet = new HashSet<string>();
            foreach (RecruitmentBuildingDefinition fill in fillBuildings) fillIdSet.Add(fill.id);
            var fillPool = new List<RecruitmentBuildingDefinition>(fillBuildings);
            var otherPool = new List<RecruitmentBuildingDefinition>();
            foreach (RecruitmentBuildingDefinition definition in builtBuildings)
            {
                if (!fillIdSet.Contains(definition.id)) otherPool.Add(definition);
            }
            for (int j = fillPool.Count - 1; j > 0; j--)
            {
                int k = random.Next(j + 1);
                RecruitmentBuildingDefinition temp = fillPool[j];
                fillPool[j] = fillPool[k];
                fillPool[k] = temp;
            }
            for (int j = otherPool.Count - 1; j > 0; j--)
            {
                int k = random.Next(j + 1);
                RecruitmentBuildingDefinition temp = otherPool[j];
                otherPool[j] = otherPool[k];
                otherPool[k] = temp;
            }

            if (campaign != null)
                otherPool.Sort((a, b) => b.rank.CompareTo(a.rank));
            int buildingAttempts = Mathf.Clamp(
                1 + (int)(owner.treasury / 20000f), 1, Mathf.Min(6, builtBuildings.Count));
            for (int attempt = 0; attempt < buildingAttempts; attempt++)
            {
                RecruitmentBuildingDefinition chosen;
                if (fillPool.Count > 0 && (float)random.NextDouble() < 0.7f)
                {
                    chosen = fillPool[0];
                    fillPool.RemoveAt(0);
                }
                else if (otherPool.Count > 0)
                {
                    chosen = otherPool[0];
                    otherPool.RemoveAt(0);
                }
                else if (fillPool.Count > 0)
                {
                    chosen = fillPool[0];
                    fillPool.RemoveAt(0);
                }
                else
                {
                    break;
                }
                GameUnit unit = UnitRegistry.CreateInstance(chosen.unitId);
                if (unit == null) continue;

                int cost = unit.RecruitmentCost;
                if (owner.treasury < cost) continue;

                // 概率：国库越富余（可负担倍数越大）招募概率越大；
                // 均衡系数：兵力低于平均的城市概率提升，高于平均的城市概率降低
                float affordability = (float)owner.treasury / cost;
                float balanceFactor = Mathf.Clamp(
                    averagePower / Mathf.Max(1, cityPowers[i]), 0.6f, 1.6f);
                float chance = Mathf.Clamp(
                    (0.3f + 0.15f * affordability) * balanceFactor, 0.08f, 0.98f);
                if ((float)random.NextDouble() >= chance) continue;

                // 招募数量由金钱决定：钱越多招募越多，可同时招募多个编队（上限 50 个）；
                // 同时受驻军剩余战斗名额限制
                var home = FindCityGarrison(owner, location);
                if (campaign != null && home != null && home.FreeCombatSlots == 0 && unit.rank == stage)
                {
                    // 优先轮换低阶、未配装、没有在办订单的编队。
                    for (int old = 0; old < home.Members.Count; old++)
                    {
                        var candidate = home.Members[old];
                        if (candidate.rank >= stage || candidate.TotalArmamentPercent > 0 ||
                            missionManager?.HasOrder(candidate) == true) continue;
                        home.RemoveUnitAt(old);
                        break;
                    }
                }
                int unitRoom = GetCityGarrisonUnitRoom(location, unit);
                if (unitRoom <= 0) continue;
                int recruitCount = Mathf.Clamp(
                    (int)affordability, 1, Mathf.Min(50, unitRoom));
                int totalCost = cost * recruitCount;
                owner.treasury -= totalCost;
                unit.formationCount = recruitCount;
                AddRecruitedUnitToCityWarband(owner, location, unit, random);
            }
        }
    }
    }

    /// <summary>统计某城市当前驻军总兵力（该势力位于此城市的全部战队编队数）。</summary>
    private int GetCityGarrisonTotal(WorldLocation location)
    {
        if (location == null) return 0;
        Faction owner = FactionRegistry.Find(location.ownerFactionId);
        if (owner == null) return 0;

        int total = 0;
        foreach (MapWarband warband in mapWarbands)
        {
            if (warband != null && warband.faction == owner && warband.tile == location.tile)
            {
                if (warband.isPatrolSquad) continue;
                total += warband.TotalUnits;
            }
        }
        return total;
    }

    /// <summary>统计用于派遣巡逻小队的普通驻军编队数。</summary>
    private int GetCityGarrisonTeamCount(WorldLocation location)
    {
        if (location == null) return 0;
        Faction owner = FactionRegistry.Find(location.ownerFactionId);
        if (owner == null) return 0;

        int total = 0;
        foreach (MapWarband warband in mapWarbands)
        {
            if (warband != null && warband.faction == owner && warband.tile == location.tile)
            {
                if (warband.isPatrolSquad) continue;
                total += warband.FormationCount;
            }
        }
        return total;
    }

    // 同格的其他战队独立计算容量，城市招募只补充本城驻军。
    private MapWarband FindCityGarrison(Faction owner, WorldLocation location)
    {
        foreach (MapWarband warband in mapWarbands)
            if (warband != null && warband.isGarrison && warband.faction == owner &&
                warband.tile == location.tile) return warband;
        return null;
    }

    private int GetCityGarrisonUnitRoom(WorldLocation location, GameUnit unit)
    {
        if (location == null || unit == null) return 0;
        MapWarband garrison = FindCityGarrison(FactionRegistry.Find(location.ownerFactionId), location);
        int room = (garrison?.FreeCombatSlots ?? WarbandLimits.Combat) * Mathf.Max(1, unit.maxFormationCount);
        if (garrison == null) return room;
        foreach (GameUnit member in garrison.Members)
            if (member != null && member.id == unit.id)
                room += Mathf.Max(0, member.maxFormationCount - member.formationCount);
        return room;
    }

    /// <summary>每天按驻军队数派出巡逻小队：每 10 队驻军可派出 1 队；已派出的巡逻小队不因驻军减少而回收。</summary>
    private void TickCityPatrols()
    {
        if (world == null || world.locations == null) return;

        foreach (WorldLocation location in world.locations)
        {
            if (location == null || !location.IsSettlement) continue;
            if (string.IsNullOrEmpty(location.ownerFactionId)) continue;
            Faction owner = FactionRegistry.Find(location.ownerFactionId);
            if (owner == null || owner.isPlayer) continue;

            int garrisonTeams = GetCityGarrisonTeamCount(location);
            int targetPatrols = garrisonTeams / CityGarrisonTeamsPerPatrol;
            int currentPatrols = CountCityPatrolSquads(location);
            while (currentPatrols < targetPatrols)
            {
                if (!SpawnCityPatrolSquad(owner, location)) break;
                currentPatrols++;
            }
        }
    }

    /// <summary>统计某城市当前已派出的巡逻小队数量。</summary>
    private int CountCityPatrolSquads(WorldLocation location)
    {
        int count = 0;
        foreach (MapWarband warband in mapWarbands)
        {
            if (warband != null && warband.isPatrolSquad && warband.homeLocation == location)
            {
                count++;
            }
        }
        return count;
    }

    /// <summary>生成一支巡逻小队：从城市驻军中随机选一种兵种类型，组成 3-6 个编队（每个为满编的 35%）。</summary>
    private bool SpawnCityPatrolSquad(Faction owner, WorldLocation location)
    {
        var garrisonMembers = new List<GameUnit>();
        foreach (MapWarband warband in GetCityGarrisonWarbands(location))
        {
            if (warband == null) continue;
            garrisonMembers.AddRange(warband.Members);
        }
        if (garrisonMembers.Count == 0) return false;

        var types = new List<GameUnit>();
        foreach (GameUnit member in garrisonMembers)
        {
            if (member == null) continue;
            bool exists = false;
            foreach (GameUnit t in types)
            {
                if (t.id == member.id) { exists = true; break; }
            }
            if (!exists) types.Add(member);
        }
        if (types.Count == 0) return false;

        int patrolSerial = cityPatrolSerials.TryGetValue(location, out int nextSerial)
            ? nextSerial
            : 1;
        cityPatrolSerials[location] = patrolSerial + 1;

        GameUnit template = types[patrolRandom.Next(types.Count)];
        int squadCount = patrolRandom.Next(3, 7);
        var patrol = new MapWarband($"patrol_{mapWarbands.Count}", owner, location.tile,
            $"{location.name}城市巡逻队{patrolSerial}")
        {
            isPatrolSquad = true,
            homeLocation = location,
            displayPosition = TileCenter(location.tile),
            moveSecondsPerTile = 4f,
            patrolIdleUntil = Time.realtimeSinceStartup + patrolRandom.Next(2, 6)
        };
        for (int i = 0; i < squadCount; i++)
        {
            GameUnit entry = template.Copy();
            entry.formationCount = Mathf.Max(1, Mathf.CeilToInt(template.maxFormationCount * 0.35f));
            if (!patrol.TryAddUnit(entry)) break;
        }
        mapWarbands.Add(patrol);
        return true;
    }

    /// <summary>巡逻小队在城周随机游荡：每次选择家附近 2-4 格内的可通行目标，走完路径后短暂停留再继续。</summary>
    private void TickPatrolMovement()
    {
        foreach (MapWarband warband in mapWarbands)
        {
            if (warband == null || !warband.isPatrolSquad) continue;
            UpdatePatrolWarband(warband);
        }
    }

    private static void StopPlayerGatheringIfUnavailable(PlayerTeam team)
    {
        WorldLocation location = team.playerGatheringLocation;
        if (location == null) return;
        if (location.gathering == null || location.gathering.IsDepleted ||
            team.currentTile != location.tile || team.Characters.SelectedCraftsman?.CanWork != true)
            team.StopGathering();
    }

    private void TickPatrolGathering()
    {
        if (world == null || world.locations == null) return;
        foreach (MapWarband patrol in mapWarbands)
        {
            if (patrol == null || !patrol.isPatrolSquad || patrol.homeLocation == null) continue;
            TryStartPatrolGathering(patrol);
        }
    }

    private bool TryStartPatrolGathering(MapWarband patrol)
    {
        if (patrol == null || world?.locations == null) return false;
        foreach (MapWarband gatherer in patrolGatherers.Values)
        {
            if (gatherer == patrol) return true;
        }

        WorldLocation location = world.locations.Find(candidate =>
            candidate != null && candidate.type == WorldLocationType.Gathering &&
            candidate.tile == patrol.tile && candidate.gathering != null &&
            !candidate.gathering.IsDepleted);
        if (location == null || location.gathering.occupied || location.events?.Fighting == true ||
            location.events != null && location.events.Pending != LocationEventKind.None) return false;

        location.gathering.occupied = true;
        location.gathering.cycleElapsedSeconds = 0f;
        patrolGatherers[location] = patrol;
        return true;
    }

    private void TickGatheringSessions(float deltaTime)
    {
        if (world == null || world.locations == null) return;
        for (int index = world.locations.Count - 1; index >= 0; index--)
        {
            WorldLocation location = world.locations[index];
            GatheringLocationState state = location?.gathering;
            if (location == null || location.type != WorldLocationType.Gathering || state == null) continue;
            if (state.IsDepleted)
            {
                RemoveDepletedGatheringLocation(location);
                continue;
            }
            if (!state.occupied) continue;

            PlayerTeam gatheringTeam = null;
            foreach (PlayerTeam team in playerTeams.Teams)
                if (team.playerGatheringLocation == location) gatheringTeam = team;
            if (gatheringTeam != null)
            {
                if (gatheringTeam.encounter != null || gatheringTeam.isMoving) continue;
                var ev = LocationEvents(location);
                if (ev.Pending == LocationEventKind.Attack)
                {
                    BeginEventBattle(gatheringTeam, location);
                    continue;
                }
                if (ev.Pending != LocationEventKind.None) continue;
                if (gatheringTeam.Bag.Pending.Count > 0)
                {
                    gatheringTeam.Bag.CollectPending();
                    if (gatheringTeam.Bag.Pending.Count > 0) continue;
                }
            }
            state.cycleElapsedSeconds += Mathf.Max(0f, deltaTime);
            while (state.occupied && state.cycleElapsedSeconds >= GatheringLocationSystem.CycleSeconds(state.Definition.rank))
            {
                state.cycleElapsedSeconds -= GatheringLocationSystem.CycleSeconds(state.Definition.rank);
                GatheringResult result = GatheringLocationSystem.CompleteGatheringCycle(state, gatheringRandom);
                if (gatheringTeam != null)
                {
                    GatheringLocationSystem.AddToInventory(result, gatheringTeam.Bag);
                    if (result.reserveConsumed > 0)
                    {
                        missionManager?.GuildProgress(MissionType.GuildGather);
                        campaign?.Gather(state.Definition.rank);
                        GrantProductionExperience(gatheringTeam.Characters.SelectedCraftsman,
                            Mathf.Max(1, state.Definition.rank) * result.reserveConsumed);
                    }
                    notice = result.message;
                    if (!state.IsDepleted)
                    {
                        var ev = location.events;
                        ev.Check(state, craftBlessing.RewardBonus);
                        if (ev.Pending == LocationEventKind.Attack) BeginEventBattle(gatheringTeam, location);
                        else if (ev.Pending != LocationEventKind.None) ShowDecision(location, gatheringTeam);
                        if (ev.Pending != LocationEventKind.None || gatheringTeam.Bag.Pending.Count > 0) break;
                    }
                }
                else if (patrolGatherers.TryGetValue(location, out MapWarband patrol))
                {
                    GatheringLocationSystem.AddToCityStockpile(result, patrol?.homeLocation);
                }

                if (state.IsDepleted)
                {
                    RemoveDepletedGatheringLocation(location);
                    break;
                }
            }
        }
    }

    private void RemoveDepletedGatheringLocation(WorldLocation location)
    {
        if (location == null) return;
        if (location.gathering != null)
        {
            location.gathering.occupied = false;
            location.gathering.cycleElapsedSeconds = 0f;
        }
        foreach (PlayerTeam team in playerTeams.Teams)
        {
            if (team.playerGatheringLocation == location) team.playerGatheringLocation = null;
            if (team.pendingLocationInteraction == location) team.CancelMovement();
        }
        patrolGatherers.Remove(location);
        world?.locations?.Remove(location);
        if (selectedLocation == location)
        {
            selectedLocation = null;
            notice = "采集点已枯竭并消失。";
        }
    }

    private void UpdatePatrolWarband(MapWarband patrol)
    {
        foreach (MapWarband gatherer in patrolGatherers.Values)
        {
            if (gatherer == patrol) return;
        }

        if (patrol.patrolStepActive)
        {
            float t = Mathf.Clamp01(
                (Time.realtimeSinceStartup - patrol.patrolStepStart) / patrol.moveSecondsPerTile);
            patrol.displayPosition = Vector2.Lerp(
                TileCenter(patrol.patrolFromTile), TileCenter(patrol.patrolToTile), t);
            if (t >= 1f)
            {
                patrol.tile = patrol.patrolToTile;
                patrol.displayPosition = TileCenter(patrol.patrolToTile);
                if (patrol.patrolPath != null && patrol.patrolPath.Count > 0)
                {
                    if (TryStartPatrolGathering(patrol)) return;
                    PatrolBeginStep(patrol);
                }
                else
                {
                    patrol.patrolStepActive = false;
                    patrol.patrolIdleUntil = Time.realtimeSinceStartup + patrolRandom.Next(2, 6);
                }
            }
            return;
        }

        if (Time.realtimeSinceStartup < patrol.patrolIdleUntil) return;

        Vector2Int home = patrol.homeLocation != null ? patrol.homeLocation.tile : patrol.tile;
        Vector2Int target = PickPatrolTarget(home);
        if (target == patrol.tile)
        {
            patrol.patrolIdleUntil = Time.realtimeSinceStartup + 2f;
            return;
        }

        List<Vector2Int> path = FindPath(patrol.tile, target);
        if (path == null || path.Count == 0)
        {
            patrol.patrolIdleUntil = Time.realtimeSinceStartup + 2f;
            return;
        }

        patrol.patrolPath = path;
        PatrolBeginStep(patrol);
    }

    private Vector2Int PickPatrolTarget(Vector2Int home)
    {
        for (int attempt = 0; attempt < 8; attempt++)
        {
            int radius = patrolRandom.Next(2, 5);
            int dx = patrolRandom.Next(-radius, radius + 1);
            int dy = patrolRandom.Next(-radius, radius + 1);
            if (dx == 0 && dy == 0) continue;
            var tile = new Vector2Int(home.x + dx, home.y + dy);
            if (tile.x < 0 || tile.x >= world.width || tile.y < 0 || tile.y >= world.height) continue;
            if (!IsPassable(tile)) continue;
            return tile;
        }
        return home;
    }

    private void PatrolBeginStep(MapWarband patrol)
    {
        if (patrol.patrolPath == null || patrol.patrolPath.Count == 0)
        {
            patrol.patrolStepActive = false;
            return;
        }
        patrol.patrolFromTile = patrol.tile;
        patrol.patrolToTile = patrol.patrolPath[0];
        patrol.patrolPath.RemoveAt(0);
        patrol.displayPosition = TileCenter(patrol.patrolFromTile);
        patrol.patrolStepStart = Time.realtimeSinceStartup;
        patrol.patrolStepActive = true;
    }

    /// <summary>获取某城市当前驻军战队（该势力位于此城市的全部 MapWarband）。</summary>
    private List<MapWarband> GetCityGarrisonWarbands(WorldLocation location)
    {
        var result = new List<MapWarband>();
        if (location == null) return result;
        Faction owner = FactionRegistry.Find(location.ownerFactionId);
        if (owner == null) return result;

        foreach (MapWarband warband in mapWarbands)
        {
            if (warband != null && warband.faction == owner && warband.tile == location.tile)
            {
                if (warband.isPatrolSquad) continue;
                result.Add(warband);
            }
        }
        return result;
    }

    /// <summary>把新招募的单位加入该势力位于此城市的战队，不存在则创建城市驻军。</summary>
    private void AddRecruitedUnitToCityWarband(Faction owner, WorldLocation location,
        GameUnit unit, System.Random random)
    {
        MapWarband warband = FindCityGarrison(owner, location);
        if (warband == null)
        {
            warband = new MapWarband($"warband_{mapWarbands.Count}", owner, location.tile,
                $"{location.name}驻军")
            {
                isGarrison = true
            };
            mapWarbands.Add(warband);
        }

        int remaining = Mathf.Max(1, unit.formationCount);

        // 优先补入已有同种且未满编的成员条目
        foreach (GameUnit member in warband.Members)
        {
            if (member == null || member.id != unit.id) continue;
            int room = Mathf.Max(0, member.maxFormationCount - member.formationCount);
            if (room <= 0) continue;

            int fill = Mathf.Min(room, remaining);
            member.formationCount += fill;
            member.Normalize();
            remaining -= fill;
            if (remaining <= 0) return;
        }

        // 按每支编队的满编人数拆分，英雄已占用的名额不可重复使用。
        bool firstEntry = true;
        while (remaining > 0 && warband.FreeCombatSlots > 0)
        {
            int batch = Mathf.Min(remaining, Mathf.Max(1, unit.maxFormationCount));
            GameUnit entry = firstEntry ? unit : unit.Copy();
            firstEntry = false;
            entry.formationCount = batch;
            if (!warband.TryAddUnit(entry)) break;
            remaining -= batch;
        }
    }

    /// <summary>按繁荣度等级每日刷新城市交易区货架。</summary>
    private void RefreshCityMarket(WorldLocation location)
    {
        if (location == null || !location.IsSettlement) return;

        int currentDay = Mathf.FloorToInt(worldTimeSeconds / CityEconomy.GameDayDurationSeconds);
        if (location.marketRefreshDay == currentDay) return;

        int level = GetCityLevel(location);
        var rng = new System.Random(location.tile.x * 7919 + location.tile.y * 104729 + currentDay * 97);

        // 1. 下架旧商品：停留满 3 天强制下架；未满按品质概率下架；保底移除最低价 1 件
        for (int i = location.marketGoods.Count - 1; i >= 0; i--)
        {
            MarketGood good = location.marketGoods[i];
            good.daysOnShelf++;

            bool remove = good.daysOnShelf >= 3;
            if (!remove)
            {
                float removalChance = good.isEquipment
                    ? good.quality <= (int)EquipmentQuality.Fine
                        ? 55f
                        : good.quality <= (int)EquipmentQuality.Epic ? 30f : 15f
                    : 55f;
                remove = rng.Next(100) < removalChance;
            }
            if (remove) location.marketGoods.RemoveAt(i);
        }
        if (location.marketGoods.Count > 0)
        {
            int lowest = 0;
            for (int i = 1; i < location.marketGoods.Count; i++)
            {
                if (location.marketGoods[i].price < location.marketGoods[lowest].price) lowest = i;
            }
            location.marketGoods.RemoveAt(lowest);
        }

        // 2. 生成新商品
        GenerateMarketGoods(location, level, rng);
        foreach (var building in location.buildings) SupplyBuilding(building, rng, 0);
        if (!settings.IsTestScenario)
        {
            // 普通城市可能长期只有一级。按地点、日期轮换外来工具和配套图纸。
            int rank = 2 + (currentDay + Mathf.Abs(location.tile.x + 3 * location.tile.y)) % 6;
            if (rank != level) AddMarketTools(location, level, rank);
            AddMarketBlueprint(location, level, EconomyRules.OrderRecipe(rank));
        }
        location.project?.StockMarket();
        location.marketRefreshDay = currentDay;
    }

    private int LocalCityStrength(WorldLocation city)
    {
        int local = GetCityLevel(city);
        var garrison = FindCityGarrison(FactionRegistry.Find(city.ownerFactionId), city);
        if (garrison != null)
            foreach (var unit in garrison.Members)
                if (unit.formationCount > 0) local = Mathf.Max(local, unit.rank);
        return local;
    }

    private static int GetCityLevel(WorldLocation location)
    {
        return Mathf.Clamp(location == null ? 1 : location.prosperity / 1000, 1, 7);
    }

    private void SupplyBuilding(CityBuilding building, System.Random rng, int previous)
    {
        var city = building.city;
        int tier = GetCityLevel(city);
        if (building.kind == CityBuildingKind.Exchange)
        {
            var pool = new List<EquipmentDefinition>(EquipmentRegistry.Definitions);
            foreach (var type in new[] { EquipmentType.Weapon, EquipmentType.Armor, EquipmentType.Helmet, EquipmentType.Accessory })
                AddEquipmentGood(city, tier, pool, rng, type);
        }
        else CitySupply.Restock(building, tier, MarketPriceModifier(tier), rng, previous);
    }

    private void GenerateMarketGoods(WorldLocation location, int level, System.Random rng)
    {
        var materialPool = new List<ItemDefinition>();
        var consumablePool = new List<ItemDefinition>();
        foreach (ItemDefinition def in ItemRegistry.Definitions)
        {
            if (def.IsTool || TreasureChest.IsChest(def.id) || CraftRelic.Tier(def.id) > 0 ||
                def.id == EquipmentBlueprintItemRules.ScrollId ||
                EquipmentBlueprintItemRules.IsBlueprintItem(def.id) ||
                GemBlueprintItemRules.IsBlueprintItem(def.id)) continue;
            if (def.type == ItemType.ProcessingSupply || def.type == ItemType.Potion ||
                def.type == ItemType.Food)
            {
                consumablePool.Add(def);
            }
            else
            {
                materialPool.Add(def);
            }
        }

        var equipmentPool = new List<EquipmentDefinition>(EquipmentRegistry.Definitions);

        AddMarketTools(location, level, level);

        // 货架槽位（docs/cities.txt 交易区规则）：
        // 材料 6+2L（L4+ 起其中 L−3 格改为科学部件）；
        // 武器/防具各 2+⌈L/2⌉；饰品/消耗品各 1+⌈L/2⌉
        int half = (level + 1) / 2;
        int scienceSlots = level >= 4 ? level - 3 : 0;

        for (int i = 0; i < 6 + 2 * level - scienceSlots; i++)
            AddMaterialGood(location, level, materialPool, rng);
        for (int i = 0; i < scienceSlots; i++)
            AddSciencePartGood(location, level, equipmentPool, materialPool, rng);
        for (int i = 0; i < 2 + half; i++)
            AddEquipmentGood(location, level, equipmentPool, rng, EquipmentType.Weapon);
        for (int i = 0; i < 2 + half; i++)
            AddEquipmentGood(location, level, equipmentPool, rng, EquipmentType.Armor);
        for (int i = 0; i < 1 + half; i++)
            AddEquipmentGood(location, level, equipmentPool, rng, EquipmentType.Accessory);
        for (int i = 0; i < 1 + half; i++)
            AddConsumableGood(location, level, consumablePool, rng);
        for (int i = 0; i < 1 + level / 4; i++)
            AddBlueprintGood(location, level, rng);
        for (int i = 0; i < 1 + level / 4; i++)
            AddGemBlueprintGood(location, level, rng);

        ItemDefinition scroll = ItemRegistry.Find(EquipmentBlueprintItemRules.ScrollId);
        int scrollCount = EquipmentBlueprintItemRules.ScrollCost(level);
        location.marketGoods.Add(new MarketGood
        {
            definitionId = scroll.id, displayName = scroll.displayName,
            rank = scroll.rank, quality = (int)scroll.quality, quantity = scrollCount,
            price = Mathf.Max(1, Mathf.RoundToInt(scrollCount * scroll.value * MarketPriceModifier(level)))
        });
    }

    private static void AddMarketTools(WorldLocation location, int level, int toolRank)
    {
        for (int function = 0; function < BlacksmithWorkshopSystem.FunctionCount; function++)
        {
            ItemDefinition tool = ItemRegistry.Find(
                BlacksmithFunctionRules.ToolId((BlacksmithFunction)function, toolRank));
            if (tool == null) continue;
            location.marketGoods.Add(new MarketGood
            {
                definitionId = tool.id,
                displayName = tool.displayName,
                isEquipment = false,
                rank = tool.rank,
                quality = (int)tool.quality,
                price = Mathf.Max(1, Mathf.RoundToInt(tool.value * MarketPriceModifier(level))),
                quantity = 1,
                daysOnShelf = 0
            });
        }
    }

    private void AddBlueprintGood(WorldLocation location, int level, System.Random rng)
    {
        if (location == null) return;
        var candidates = new List<EquipmentDefinition>();
        foreach (EquipmentDefinition definition in EquipmentRegistry.Definitions)
        {
            // 已学习的图纸仍可购买，用作升级材料。
            if (definition == null || definition.rank > level) continue;
            candidates.Add(definition);
        }
        if (candidates.Count == 0) return;

        AddMarketBlueprint(location, level, candidates[rng.Next(candidates.Count)]);
    }

    private static void AddMarketBlueprint(WorldLocation location, int level, EquipmentDefinition selected)
    {
        if (selected == null) return;
        ItemDefinition blueprint = ItemRegistry.Find(
            EquipmentBlueprintItemRules.GetItemId(selected.id));
        if (blueprint == null) return;
        location.marketGoods.Add(new MarketGood
        {
            definitionId = blueprint.id,
            displayName = blueprint.displayName,
            isEquipment = false,
            rank = blueprint.rank,
            quality = (int)blueprint.quality,
            price = Mathf.Max(1, Mathf.RoundToInt(
                blueprint.value * MarketPriceModifier(level))),
            quantity = 1,
            daysOnShelf = 0
        });
    }

    private void AddGemBlueprintGood(WorldLocation location, int level, System.Random rng)
    {
        if (location == null) return;
        var candidates = new List<GemDefinition>();
        foreach (GemDefinition definition in GemRegistry.Definitions)
        {
            if (definition == null || definition.rank > level ||
                blacksmithWorkshop?.BlueprintProficiency.IsUnlocked(definition.id) == true)
                continue;
            candidates.Add(definition);
        }
        if (candidates.Count == 0) return;
        GemDefinition selected = candidates[rng.Next(candidates.Count)];
        ItemDefinition blueprint = ItemRegistry.Find(
            GemBlueprintItemRules.GetItemId(selected.id));
        if (blueprint == null) return;
        location.marketGoods.Add(new MarketGood
        {
            definitionId = blueprint.id,
            displayName = blueprint.displayName,
            isEquipment = false,
            rank = blueprint.rank,
            quality = (int)blueprint.quality,
            price = Mathf.Max(1, Mathf.RoundToInt(
                blueprint.value * MarketPriceModifier(level))),
            quantity = 1,
            daysOnShelf = 0
        });
    }

    private void AddMaterialGood(WorldLocation location, int level, List<ItemDefinition> pool, System.Random rng)
    {
        int tier = RollMarketTier(rng, level, true);
        var candidates = pool.FindAll(d => d.rank == tier);
        if (candidates.Count == 0) candidates = pool;
        if (candidates.Count == 0) return;

        ItemDefinition def = candidates[rng.Next(candidates.Count)];
        int price = Mathf.Max(1, Mathf.RoundToInt(
            def.value * (1.2f + (float)rng.NextDouble() * 0.6f) * MarketPriceModifier(level)));
        location.marketGoods.Add(new MarketGood
        {
            definitionId = def.id,
            displayName = def.displayName,
            isEquipment = false,
            rank = def.rank,
            quality = 0,
            price = price,
            quantity = 1,
            daysOnShelf = 0
        });
    }

    private void AddEquipmentGood(WorldLocation location, int level, List<EquipmentDefinition> pool,
        System.Random rng, EquipmentType slotType)
    {
        int tier = RollMarketTier(rng, level, false);
        var candidates = pool.FindAll(e => e.rank == tier);
        if (candidates.Count == 0) candidates = pool;

        var typed = candidates.FindAll(e => e.type == slotType);
        if (typed.Count > 0) candidates = typed;
        if (candidates.Count == 0) return;

        EquipmentDefinition def = candidates[rng.Next(candidates.Count)];
        int quality = RollMarketQuality(rng, level);
        int price = Mathf.Max(1, Mathf.RoundToInt(
            def.value * QualityPriceFactor(quality) * MarketPriceModifier(level)));
        location.marketGoods.Add(new MarketGood
        {
            definitionId = def.id,
            displayName = def.displayName,
            isEquipment = true,
            rank = def.rank,
            quality = quality,
            price = price,
            quantity = 1,
            daysOnShelf = 0
        });
    }

    /// <summary>科学部件槽（docs：14 件，仅 L4+）。当前注册表无科学部件类型，回退高阶材料。</summary>
    private void AddSciencePartGood(WorldLocation location, int level, List<EquipmentDefinition> equipmentPool,
        List<ItemDefinition> materialPool, System.Random rng)
    {
        var science = equipmentPool.FindAll(e => e.type == EquipmentType.Unassigned);
        if (science.Count > 0)
        {
            EquipmentDefinition def = science[rng.Next(science.Count)];
            int quality = RollMarketQuality(rng, level);
            int price = Mathf.Max(1, Mathf.RoundToInt(
                def.value * QualityPriceFactor(quality) * MarketPriceModifier(level)));
            location.marketGoods.Add(new MarketGood
            {
                definitionId = def.id,
                displayName = def.displayName,
                isEquipment = true,
                rank = def.rank,
                quality = quality,
                price = price,
                quantity = 1,
                daysOnShelf = 0
            });
            return;
        }

        AddMaterialGood(location, level, materialPool, rng);
    }

    private void AddConsumableGood(WorldLocation location, int level, List<ItemDefinition> pool, System.Random rng)
    {
        var consumables = pool.FindAll(d => d.type == ItemType.ProcessingSupply
            ? ProcessingSupplyRules.MinEquipmentRank(d.rank) <= level
            : d.rank <= level);
        if (consumables.Count == 0) return;

        ItemDefinition def = consumables[rng.Next(consumables.Count)];
        int price = Mathf.Max(1, Mathf.RoundToInt(
            def.value * (1.2f + (float)rng.NextDouble() * 0.6f) * MarketPriceModifier(level)));
        location.marketGoods.Add(new MarketGood
        {
            definitionId = def.id,
            displayName = def.displayName,
            isEquipment = false,
            rank = def.rank,
            quality = 0,
            price = price,
            quantity = 1,
            daysOnShelf = 0
        });
    }

    /// <summary>材料：L 40% / L-1 30% / L+1 20% / L-2 10%；装备：L 60% / L-1 25% / L+1 15%（L+1 需 L≥4）。</summary>
    private static int RollMarketTier(System.Random rng, int level, bool isMaterial)
    {
        int roll = rng.Next(100);
        if (isMaterial)
        {
            if (roll < 40) return Mathf.Clamp(level, 1, 7);
            if (roll < 70) return Mathf.Clamp(level - 1, 1, 7);
            if (roll < 90) return Mathf.Clamp(level + 1, 1, 7);
            return Mathf.Clamp(level - 2, 1, 7);
        }
        if (roll < 60) return Mathf.Clamp(level, 1, 7);
        if (roll < 85) return Mathf.Clamp(level - 1, 1, 7);
        return level >= 4 ? Mathf.Clamp(level + 1, 1, 7) : Mathf.Clamp(level, 1, 7);
    }

    /// <summary>
    /// Nine equipment qualities. Higher city levels increase the weights of
    /// upper qualities, but every quality remains possible at every level.
    /// </summary>
    private static int RollMarketQuality(System.Random rng, int level)
    {
        float highQualityBoost = 1f + Mathf.Clamp(level - 1, 0, 6) * 0.18f;
        float[] weights =
        {
            10f, 20f, 30f, 22f,
            11f * highQualityBoost,
            5f * highQualityBoost,
            1.5f * highQualityBoost,
            0.45f * highQualityBoost,
            0.05f * highQualityBoost
        };

        float total = 0f;
        foreach (float weight in weights) total += weight;
        float roll = (float)rng.NextDouble() * total;
        for (int quality = 0; quality < weights.Length; quality++)
        {
            if (roll < weights[quality]) return quality;
            roll -= weights[quality];
        }
        return (int)EquipmentQuality.Holy;
    }

    private static float QualityPriceFactor(int quality)
    {
        return EquipmentQualityRules.PriceMultiplier((EquipmentQuality)quality);
    }

    private static float MarketPriceModifier(int level)
    {
        if (level <= 1) return 1.1f;
        if (level >= 5) return 0.9f;
        return 1f;
    }

    private static string MarketQualityLabel(int quality)
    {
        return EquipmentQualityRules.Label((EquipmentQuality)quality);
    }

    private void OnDestroy()
    {
        SavePlayerTeams();
        if (world != null)
        {
            Destroy(world.texture);
            Destroy(world.groundTexture);
            foreach (var textures in world.features.Values)
                foreach (var feature in textures) Destroy(feature);
            foreach (var texture in siteLayers.Values) Destroy(texture);
            Destroy(world.regionTexture);
            if (world.regionMaskTextures != null)
                foreach (var mask in world.regionMaskTextures) Destroy(mask);
        }
        foreach (var icon in cityBuildingIcons.Values) Destroy(icon);
        Destroy(panelTexture);
        Destroy(panelLightTexture);
        if (teamBackgroundTexture != null)
        {
            Resources.UnloadAsset(teamBackgroundTexture);
        }
        if (characterOptionTexture != null)
        {
            Resources.UnloadAsset(characterOptionTexture);
        }
        if (missionListBackgroundTexture != null)
        {
            Resources.UnloadAsset(missionListBackgroundTexture);
        }
        if (unitListBackgroundTexture != null)
        {
            Resources.UnloadAsset(unitListBackgroundTexture);
        }
        if (characterPanelBackgroundTexture != null)
        {
            Resources.UnloadAsset(characterPanelBackgroundTexture);
        }
        Destroy(accentTexture);
        if (cityTexture != null)
        {
            if (settlementAssetLoaded) Resources.UnloadAsset(cityTexture);
            else Destroy(cityTexture);
        }
        Destroy(landmarkTexture);
        foreach (Texture2D icon in siteIcons.Values)
            if (icon != null)
            {
                if (icon.name.StartsWith("SiteIcon_")) Destroy(icon);
                else Resources.UnloadAsset(icon);
            }
        siteIcons.Clear();
        Destroy(fog);
        Destroy(gatheringTexture);
        Destroy(playerTexture);
        Destroy(productionCharacterTexture);
        Destroy(mapBackdropTexture);
        Destroy(navigationTexture);
        Destroy(navigationActiveTexture);
        Destroy(navigationDividerTexture);
        Destroy(navigationGlowTexture);
        foreach (Texture2D glow in teamGlowCache.Values) Destroy(glow);
        teamGlowCache.Clear();
        Destroy(settingsOverlayTexture);
        foreach (Texture2D icon in skillIconCache.Values)
        {
            if (icon != null) Destroy(icon);
        }
        skillIconCache.Clear();
        foreach (Texture2D portrait in unitPortraitCache.Values)
        {
            ReleaseUnitPortrait(portrait);
        }
        unitPortraitCache.Clear();
        generatedUnitPortraits.Clear();
        foreach (Texture2D icon in equipmentIconCache.Values)
        {
            if (icon != null && !equipmentResourceIcons.Contains(icon)) Destroy(icon);
        }
        equipmentIconCache.Clear();
        equipmentResourceIcons.Clear();
        foreach (Texture2D icon in generatedGemIcons)
        {
            if (icon != null) Destroy(icon);
        }
        generatedGemIcons.Clear();
        itemIconCache.Clear();
        foreach (Texture2D ring in blacksmithProgressRingCache.Values)
        {
            if (ring != null) Destroy(ring);
        }
        blacksmithProgressRingCache.Clear();
        foreach (BattleEncounter encounter in battleEncounters)
        {
            encounter?.Dispose();
        }
        battleEncounters.Clear();
        if (playerTeams != null)
            foreach (var team in playerTeams.Teams) if (!team.IsBase) team.Bag?.Dispose();
        inventory?.Dispose();
    }

    private static Rect GetMapViewport()
    {
        return new Rect(0f, 0f, Screen.width, Screen.height);
    }

    private bool HasMapSelection => selectedLocation != null || playerCompanySelected ||
        selectedMapWarband != null || selectedMapEncounter != null;

    private bool MapOverlayOpen => blessingPanelOpen || visitedSite != null || battleViewOpen || cityInterfaceOpen || gameSettingsOpen ||
        pendingSelectionOptions.Count > 0 || contextActionOptions.Count > 0;

    private bool ShowMapShortcuts => activeBottomTab < 0 && !battleViewOpen && !cityInterfaceOpen && !gameSettingsOpen;

    // IMGUI 先绘制底层按钮。鼠标落在已显示的浮窗内时，事件只交给上层浮窗。
    private bool PointerOverMapPopup(Vector2 point) =>
        (pendingSelectionOptions.Count > 0 && selectionPopupRect.Contains(point)) ||
        (contextActionOptions.Count > 0 && contextActionPopupRect.Contains(point)) ||
        (HasMapSelection && !MapOverlayOpen && mapInfoRect.Contains(point));

    private bool PointerOverMapNavigation(Rect viewport, Vector2 point) =>
        bottomNavigationHitRect.Contains(point) || rightNavigationRect.Contains(point) ||
        teamShortcutBounds.Contains(point) || GetSettingsButtonRect(viewport).Contains(point) ||
        GetTechnologyButtonRect(viewport).Contains(point) || GetBlessingRect(viewport).Contains(point);

    private void OnGUI()
    {
        if (battleViewOpen)
        {
            return;
        }

        EnsureStyles();
        bool previousGuiEnabled = GUI.enabled;
        if (blueprintUpgradeOpen && Event.current.type == EventType.ScrollWheel)
            Event.current.Use();
        if (gameSettingsOpen || blueprintUpgradeOpen)
        {
            GUI.enabled = false;
        }
        guiMousePosition = Event.current.mousePosition;
        hasGuiMousePosition = true;
        Rect contentRect = GetMapViewport();
        // 铁匠铺覆盖整屏，柜台下方的地图导航不能响应点击。
        if (cityInterfaceOpen && blacksmithInterfaceOpen)
        {
            DrawBlacksmithInterface();
            GUI.enabled = previousGuiEnabled;
            if (gameSettingsOpen) DrawGameSettingsOverlay(contentRect);
            return;
        }
        if (!centeredOnPlayer && contentRect.width > 0f && contentRect.height > 0f)
        {
            CenterOnPlayer(contentRect);
            centeredOnPlayer = true;
        }

        float uiWidth = contentRect.width;
        bottomBarRect = new Rect(contentRect.x, contentRect.yMax - BottomBarHeight,
            uiWidth, BottomBarHeight);
        bottomPanelRect = new Rect(contentRect.x, contentRect.y,
            uiWidth, contentRect.height - BottomBarHeight);
        (bottomNavigationHitRect, rightNavigationRect) = GetNavigationRects(bottomBarRect);
        DrawMap(contentRect);

        if (decision != null && !gameSettingsOpen)
        {
            DrawLocationDecision(contentRect);
            GUI.enabled = previousGuiEnabled;
            return;
        }

        if (visitedSite != null)
        {
            DrawSiteWindow(contentRect);
            GUI.enabled = previousGuiEnabled;
            return;
        }

        if (blessingPanelOpen && !gameSettingsOpen)
        {
            DrawBlessingPanel(contentRect);
            GUI.enabled = previousGuiEnabled;
            return;
        }

        bool mapNavigation = ShowMapShortcuts;
        teamShortcutBounds = mapNavigation ? GetTeamShortcutBounds(contentRect) : default;
        if (mapNavigation)
        {
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !PointerOverMapPopup(guiMousePosition);
            DrawBottomNavigation();
            DrawSettingsButton(contentRect);
            DrawBlessingMeter(contentRect);
            DrawTeamShortcuts(contentRect);
            if (GUI.Button(GetTechnologyButtonRect(contentRect), "队伍科技", mapInfoButtonStyle))
                SetActiveBottomTab(TechnologyTab);
            GUI.enabled = enabled;
        }
        mapInfoRect = default;
        if (!MapOverlayOpen && activeBottomTab < 0 && HasMapSelection)
            DrawMapInfo(contentRect);

        bool continuingDrag = dragging && Event.current.button == 1 &&
            (Event.current.type == EventType.MouseDrag || Event.current.type == EventType.MouseUp);
        if (continuingDrag ||
            (activeBottomTab < 0 && !MapOverlayOpen && !PointerOverMapNavigation(contentRect, guiMousePosition) &&
             !mapInfoRect.Contains(guiMousePosition)))
        {
            HandleMapInput(contentRect);
        }
        DrawSelectionPopup();

        if (activeBottomTab == 1)
        {
            Rect panel = DrawPartyPage(bottomPanelRect, "背包");
            if (DrawStorage(panel))
            {
                SetActiveBottomTab(-1);
            }
        }
        else if (activeBottomTab == 0)
        {
            DrawTeamPanel(bottomPanelRect);
        }
        else if (activeBottomTab == 2)
        {
            DrawEquipmentCraftingPanel(bottomPanelRect);
        }
        else if (activeBottomTab == 3)
        {
            DrawEncyclopediaPanel(bottomPanelRect);
        }
        else if (activeBottomTab == 4)
        {
            DrawActiveMissionsPanel(bottomPanelRect);
        }
        else if (activeBottomTab == 5)
        {
            DrawBattleReportPanel(bottomPanelRect);
        }
        else if (activeBottomTab == 6)
        {
            DrawWorldMapPanel(bottomPanelRect);
        }
        else if (activeBottomTab == TechnologyTab)
        {
            Rect panel = DrawPartyPage(bottomPanelRect, "队伍科技");
            if (PageCloseButton(panel)) SetActiveBottomTab(-1);
            DrawTeamTechnology(new Rect(panel.x + 20f, panel.y + 56f, panel.width - 40f, panel.height - 72f));
        }

        if (blueprintUpgradeOpen && activeBottomTab == 2)
        {
            GUI.enabled = previousGuiEnabled && !gameSettingsOpen;
            DrawBlueprintUpgradePanel(bottomPanelRect);
        }

        // 普通页面只覆盖地图上方，底栏两组入口均可切换页面。
        if (!mapNavigation && !cityInterfaceOpen && !gameSettingsOpen)
            DrawBottomNavigation();
        if (cityInterfaceOpen) DrawCityInterface();
        DrawContextActionPopup();

        // Keep inventory tooltips above navigation and context menus.
        if (activeBottomTab == 1 && inventory != null && !MapOverlayOpen)
        {
            DisplayedBag.DrawTooltipOverlay();
        }

        GUI.enabled = previousGuiEnabled;
        if (gameSettingsOpen)
        {
            DrawGameSettingsOverlay(contentRect);
        }
    }

    private void DrawMap(Rect viewport)
    {
        GUI.BeginGroup(viewport);
        GUI.DrawTexture(new Rect(0f, 0f, viewport.width, viewport.height), mapBackdropTexture);
        Rect mapRect = GetMapRect(viewport);
        DrawMapLayers(mapRect, new Rect(Vector2.zero, viewport.size), false);
        if (world.regionTexture != null)
        {
            GUI.DrawTexture(mapRect, world.regionTexture, ScaleMode.StretchToFill, true);
        }

        DrawFog(mapRect);
        LayoutTeamMarkers(mapRect);
        foreach (WorldLocation location in world.locations)
        {
            // 野怪营地使用驻军的地图图标和交互。
            if (location.camp != null || !Explored(location.tile)) continue;
            Vector2 point = TileToMapPoint(location.tile, mapRect);
            float hexWidth = mapRect.width / world.width;
            float size = Mathf.Max(12f, hexWidth * 0.92f);
            Rect marker = PixelRect(point.x - size * 0.5f, point.y - size * 0.72f, size, size);

            if (location.site == null)
            {
                GUI.DrawTexture(marker, LocationIcon(location), ScaleMode.StretchToFill, true);
                DrawMarkerBanner(marker, LocationFaction(location), location.IsSettlement);
            }
            bool hovered = location.site != null ? InsideSiteTile(Event.current.mousePosition - point, mapRect)
                : marker.Contains(Event.current.mousePosition);
            if (selectedLocation != location && hovered &&
                !OverGroupedMarker(Event.current.mousePosition))
            {
                string text = location.site == null ? location.name : $"{location.name}  ·  {SiteStatus(location.site)}";
                GUI.Label(PixelRect(point.x - 130f, marker.yMax + 2f, 260f, 24f), text, mapLabelStyle);
            }
        }

        DrawTeamMarkers(viewport);
        DrawBattleEncounters(mapRect);
        DrawWorldTime(viewport);
        DrawMapVignette(viewport);
        GUI.EndGroup();
    }

    // 地表、地貌、地点按相同投影绘制。远景只将第二层换成共享缩略图。
    private void DrawMapLayers(Rect mapRect, Rect viewport, bool overview)
    {
        GUI.DrawTexture(mapRect, world.groundTexture, ScaleMode.StretchToFill, false);
        float width = ProceduralWorldGenerator.TerrainArtworkSize / world.texture.width * mapRect.width;
        float height = ProceduralWorldGenerator.TerrainArtworkSize / world.texture.height * mapRect.height;
        if (overview || width < 48f || height < 48f)
            GUI.DrawTexture(mapRect, world.texture, ScaleMode.StretchToFill, true);
        else
            DrawHighResolutionTerrain(mapRect, viewport, width, height);

        foreach (var location in siteDrawOrder)
        {
            Vector2 center = TileToMapPoint(location.tile, mapRect);
            var rect = new Rect(center.x - width * 0.5f, center.y - height * 0.5f, width, height);
            if (!rect.Overlaps(viewport)) continue;
            GUI.DrawTexture(rect, siteLayers[location.site.kind], ScaleMode.StretchToFill, true);
        }
    }

    private void DrawHighResolutionTerrain(Rect mapRect, Rect viewport, float width, float height)
    {
        Vector2 lower = ScreenToMapPoint(new Vector2(viewport.xMin, viewport.yMax), mapRect);
        Vector2 upper = ScreenToMapPoint(new Vector2(viewport.xMax, viewport.yMin), mapRect);
        const float size = ProceduralWorldGenerator.TerrainArtworkSize;
        const float dx = ProceduralWorldGenerator.HexHorizontalStep;
        const float dy = ProceduralWorldGenerator.HexVerticalRadius;
        int minX = Mathf.Max(0, Mathf.CeilToInt((lower.x - size) / dx));
        int maxX = Mathf.Min(world.width - 1, Mathf.FloorToInt(upper.x / dx));
        int minDepth = Mathf.Max(0, Mathf.CeilToInt((lower.y - size) / dy));
        int maxDepth = Mathf.Min(world.height * 2 - 1, Mathf.FloorToInt(upper.y / dy));
        // 奇数列高半格。与缩略图按同一顺序从后向前遍历，避免每帧分配并排序可见格。
        for (int depth = maxDepth; depth >= minDepth; depth--)
        {
            int y = depth / 2;
            int firstX = minX + ((minX ^ depth) & 1);
            for (int x = firstX; x <= maxX; x += 2)
            {
                int index = y * world.width + x;
                var terrain = world.terrain[index];
                var textures = ProceduralWorldGenerator.GetTerrainTileTextures(world, terrain);
                int variant = ProceduralWorldGenerator.GetTerrainVariant(world, terrain, index);
                if (textures == null || variant >= textures.Length || textures[variant] == null) continue;
                Vector2 center = TileToMapPoint(new Vector2(x, y), mapRect);
                GUI.DrawTexture(new Rect(center.x - width * 0.5f, center.y - height * 0.5f, width, height),
                    textures[variant], ScaleMode.StretchToFill, true);
            }
        }
    }

    private void DrawWorldTime(Rect viewport)
    {
        int days = Mathf.FloorToInt(worldTimeSeconds / CityEconomy.GameDayDurationSeconds);
        int daySeconds = Mathf.FloorToInt(worldTimeSeconds % CityEconomy.GameDayDurationSeconds);
        const float timeWidth = 354f;
        const float timeHeight = 34f;
        float left = Screen.width * 0.5f - viewport.x - timeWidth * 0.5f;
        const float top = 10f;
        GUI.DrawTexture(new Rect(left, top, timeWidth, timeHeight), panelLightTexture);
        GUI.DrawTexture(new Rect(left, top, 4f, timeHeight), accentTexture);
        GUI.Label(new Rect(left + 12f, top + 6f, timeWidth - 24f, 24f),
            $"第 {days} 天  {daySeconds} 秒   ·   金币 {gold:N0}   ·   {activeTeam.Name} {TeamStatus(activeTeam)}", mapLabelStyle);

        if (activeBottomTab < 0 && !MapOverlayOpen && !string.IsNullOrEmpty(mapNotice) &&
            Time.unscaledTime < noticeUntil)
        {
            float width = Mathf.Min(viewport.width - 40f, 510f);
            float height = smallStyle.CalcHeight(new GUIContent(mapNotice), width - 24f) + 16f;
            Rect message = new Rect(viewport.width - width - 20f,
                bottomBarRect.y - viewport.y - height - 8f, width, height);
            GUI.DrawTexture(message, panelTexture);
            GUI.Label(new Rect(message.x + 12f, message.y + 8f, width - 24f, height - 16f),
                mapNotice, smallStyle);
        }
    }

    private bool PopupCloseButton(Rect popup) =>
        GUI.Button(new Rect(popup.xMax - 58f, popup.y + 4f, 52f, 26f), "关闭", mapInfoButtonStyle);

    private void DrawSelectionPopup()
    {
        if (pendingSelectionOptions.Count == 0) return;

        // 如果点击了选择框外部，关闭
        if (Event.current.type == EventType.MouseDown && Event.current.button == 0 &&
            !selectionPopupRect.Contains(Event.current.mousePosition))
        {
            pendingSelectionOptions.Clear();
            Event.current.Use();
            return;
        }

        float popupWidth = 240f;
        float rowHeight = 40f;
        float popupHeight = 38f + pendingSelectionOptions.Count * (rowHeight + 6f);
        Rect contentRect = GetMapViewport();
        float popupX = Mathf.Clamp(selectionPopupPosition.x,
            contentRect.x, contentRect.xMax - popupWidth);
        float popupY = Mathf.Clamp(selectionPopupPosition.y,
            contentRect.y, contentRect.yMax - popupHeight);
        selectionPopupRect = new Rect(popupX, popupY, popupWidth, popupHeight);

        GUI.DrawTexture(selectionPopupRect, panelTexture);
        GUI.DrawTexture(new Rect(selectionPopupRect.x, selectionPopupRect.y, 3f, selectionPopupRect.height),
            accentTexture);
        GUI.Label(new Rect(selectionPopupRect.x + 12f, selectionPopupRect.y + 6f,
            selectionPopupRect.width - 78f, 20f), "选择目标", labelStyle);
        if (PopupCloseButton(selectionPopupRect))
        {
            pendingSelectionOptions.Clear();
            return;
        }

        float top = selectionPopupRect.y + 32f;
        for (int index = 0; index < pendingSelectionOptions.Count; index++)
        {
            SelectionOption option = pendingSelectionOptions[index];
            Rect row = new Rect(selectionPopupRect.x + 8f, top, selectionPopupRect.width - 16f, rowHeight);
            if (DrawCatalogSelection(row, option.label, false, true))
            {
                ApplySelection(option);
                pendingSelectionOptions.Clear();
                return;
            }
            top += rowHeight + 6f;
        }
    }

    private void DrawContextActionPopup()
    {
        if (contextActionOptions.Count == 0) return;

        if (Event.current.type == EventType.MouseDown &&
            !contextActionPopupRect.Contains(Event.current.mousePosition))
        {
            contextActionOptions.Clear();
            return;
        }

        const float popupWidth = 226f;
        const float rowHeight = 38f;
        float popupHeight = 38f + contextActionOptions.Count * (rowHeight + 6f) + 8f;
        Rect contentRect = GetMapViewport();
        float popupX = Mathf.Clamp(contextActionPopupPosition.x,
            contentRect.x, contentRect.xMax - popupWidth);
        float popupY = Mathf.Clamp(contextActionPopupPosition.y,
            contentRect.y, contentRect.yMax - popupHeight);
        contextActionPopupRect = new Rect(popupX, popupY, popupWidth, popupHeight);

        GUI.DrawTexture(contextActionPopupRect, panelTexture);
        GUI.DrawTexture(new Rect(contextActionPopupRect.x, contextActionPopupRect.y,
            3f, contextActionPopupRect.height), accentTexture);
        GUI.Label(new Rect(contextActionPopupRect.x + 12f, contextActionPopupRect.y + 8f,
            contextActionPopupRect.width - 78f, 26f), contextActionTitle, labelStyle);
        if (PopupCloseButton(contextActionPopupRect))
        {
            contextActionOptions.Clear();
            return;
        }

        float top = contextActionPopupRect.y + 38f;
        for (int index = 0; index < contextActionOptions.Count; index++)
        {
            ContextActionOption option = contextActionOptions[index];
            Rect row = new Rect(contextActionPopupRect.x + 8f, top,
                contextActionPopupRect.width - 16f, rowHeight);
            if (DrawCatalogSelection(row, option.label, false, true))
            {
                contextActionOptions.Clear();
                ExecuteContextAction(option);
                return;
            }
            top += rowHeight + 6f;
        }
    }

    private static readonly int[] LeftTabs = { 0, 1, 4, 6, BlacksmithShortcut };
    private static readonly string[] LeftLabels = { "队伍", "物品", "任务", "地图", "铁匠铺" };
    private static readonly int[] RightTabs = { 2, 5, 3 };
    private static readonly string[] RightLabels = { "图纸", "战报", "百科" };

    // 两组沿底栏中心线对齐。窄窗口等比缩小，保留左右分组之间的空隙。
    private static (Rect left, Rect right) GetNavigationRects(Rect bar)
    {
        const float margin = 16f;
        const float separation = 24f;
        const float maxSize = 112f;
        int count = LeftTabs.Length + RightTabs.Length;
        float gaps = NavigationGap * (count - 2);
        float available = bar.width - margin * 2f - separation - gaps;
        float size = Mathf.Clamp(available / count, 0f, maxSize);
        float y = bar.center.y - 4f - size / 2f;
        float leftWidth = size * LeftTabs.Length + NavigationGap * (LeftTabs.Length - 1);
        float rightWidth = size * RightTabs.Length + NavigationGap * (RightTabs.Length - 1);
        return (new Rect(bar.x + margin, y, leftWidth, size),
            new Rect(bar.xMax - margin - rightWidth, y, rightWidth, size));
    }

    private static Rect GetTechnologyButtonRect(Rect viewport)
    {
        Rect meter = GetBlessingRect(viewport);
        if (meter.x < viewport.x + 212f)
            return new Rect(meter.xMax - 104f, meter.yMax + 6f, 104f, 38f);
        float top = meter.x - 116f < viewport.center.x + 185f ? viewport.y + 50f : viewport.y + 16f;
        return new Rect(meter.x - 116f, top, 104f, 38f);
    }

    private void DrawBottomNavigation()
    {
        DrawNavigationGroup(bottomNavigationHitRect, bottomNavigationIcons, LeftTabs, LeftLabels);
        DrawNavigationGroup(rightNavigationRect, rightNavigationIcons, RightTabs, RightLabels);
    }

    private void DrawNavigationGroup(Rect rect, Texture2D[] icons, int[] tabs, string[] labels)
    {
        if (rect.height <= 0f) return;
        bool useIcons = HasAllIcons(icons);
        if (!useIcons) GUI.DrawTexture(rect, navigationTexture);
        for (int i = 0; i < tabs.Length; i++)
        {
            Rect button = new Rect(rect.x + i * (rect.height + NavigationGap), rect.y, rect.height, rect.height);
            if (useIcons) DrawIconNavigationButton(button, icons[i], labels[i], tabs[i]);
            else DrawNavigationTab(button, labels[i], tabs[i]);
        }
    }

    private void DrawNavigationTab(Rect rect, string text, int tab)
    {
        Rect selectionRect = new Rect(rect.x + 5f, rect.y + 9f,
            rect.width - 10f, rect.height - 18f);
        FantasyUITheme.DrawGameButtonSelection(selectionRect, activeBottomTab == tab,
            rect.Contains(Event.current.mousePosition));
        bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        GUI.Label(rect, text, activeBottomTab == tab
            ? activeNavigationTabStyle
            : navigationTabStyle);
        if (clicked)
        {
            SetActiveBottomTab(tab);
        }
    }

    private void DrawIconNavigationButton(Rect rect, Texture2D icon, string label, int tab)
    {
        bool hovered = GUI.enabled && rect.Contains(Event.current.mousePosition);
        bool active = activeBottomTab == tab;
        if (Event.current.type == EventType.Repaint)
        {
            if (hovered || active)
            {
                Color previousColor = GUI.color;
                GUI.color = new Color(1f, 0.84f, 0.48f, active ? 0.9f : 0.55f);
                GUI.DrawTexture(new Rect(rect.x - 10f, rect.y - 10f,
                    rect.width + 20f, rect.height + 20f),
                    navigationGlowTexture, ScaleMode.ScaleToFit, true);
                GUI.color = previousColor;
            }

            Color previousTint = GUI.color;
            GUI.color = active
                ? new Color(1f, 0.97f, 0.84f, 1f)
                : hovered ? Color.white : new Color(0.9f, 0.9f, 0.9f, 1f);
            DrawNavigationIconLayers(rect, icon);
            GUI.color = previousTint;
        }

        if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
        {
            SetActiveBottomTab(tab);
        }
        if (hovered)
        {
            DrawIconHoverLabel(rect, label);
        }
    }

    private void DrawNavigationIconLayers(Rect rect, Texture2D icon)
    {
        if (iconBackgroundLayer != null)
        {
            float backgroundSize = rect.width * 0.84f;
            GUI.DrawTexture(new Rect(
                    rect.center.x - backgroundSize * 0.5f,
                    rect.center.y - backgroundSize * 0.5f,
                    backgroundSize, backgroundSize),
                iconBackgroundLayer, ScaleMode.ScaleToFit, true);
        }
        if (iconFrameLayer != null)
        {
            GUI.DrawTexture(rect, iconFrameLayer, ScaleMode.ScaleToFit, true);
        }
        // Draw the emblem last so it always sits above the leaf frame.
        if (icon != null)
        {
            float emblemSize = rect.width * NavigationEmblemScale;
            GUI.DrawTexture(new Rect(
                    rect.center.x - emblemSize * 0.5f,
                    rect.center.y - emblemSize * 0.5f,
                    emblemSize, emblemSize),
                icon, ScaleMode.ScaleToFit, true);
        }
    }

    private void DrawIconHoverLabel(Rect iconRect, string label)
    {
        const float labelWidth = 68f;
        Rect labelRect = new Rect(iconRect.center.x - labelWidth * 0.5f,
            iconRect.yMax + 2f, labelWidth, 20f);
        if (labelRect.yMax > Screen.height - 6f)
        {
            labelRect.y = iconRect.y - 22f;
        }
        GUI.DrawTexture(labelRect, panelTexture);
        GUI.Label(labelRect, label, navigationIconLabelStyle);
    }

    private static bool HasAllIcons(Texture2D[] icons)
    {
        if (icons == null || icons.Length == 0) return false;
        foreach (Texture2D icon in icons)
        {
            if (icon == null) return false;
        }
        return true;
    }

    private static Rect GetSettingsButtonRect(Rect contentRect)
    {
        float size = Mathf.Clamp(contentRect.height * 0.072f, 54f, 76f);
        return new Rect(contentRect.x + 16f, contentRect.y + 12f, size, size);
    }

    private const float TeamShortcutGap = 6f;

    private Rect GetTeamShortcutBounds(Rect viewport)
    {
        int count = 0;
        foreach (PlayerTeam team in playerTeams.Teams)
            if (team.IsDeployed) count++;
        if (count == 0) return default;

        Rect settingsButton = GetSettingsButtonRect(viewport);
        float top = Mathf.Ceil(settingsButton.yMax + 26f);
        float gaps = (count - 1) * TeamShortcutGap;
        float available = viewport.yMax - BottomBarHeight - 8f - top - gaps;
        float size = Mathf.Floor(Mathf.Min(settingsButton.width, available / count));
        if (size <= 0f) return default;
        return PixelRect(settingsButton.center.x - size / 2f, top, size, size * count + gaps);
    }

    private void DrawTeamShortcuts(Rect viewport)
    {
        if (teamShortcutBounds.width <= 0f) return;
        Rect icon = teamShortcutBounds;
        icon.height = icon.width;
        foreach (PlayerTeam team in playerTeams.Teams)
        {
            if (!team.IsDeployed) continue;
            if (Event.current.type == EventType.Repaint)
            {
                bool hovered = GUI.enabled && icon.Contains(Event.current.mousePosition);
                // 柔和的暗底使头像在浅色地形上仍然清晰。
                GUI.DrawTexture(icon, navigationGlowTexture, ScaleMode.ScaleToFit, true, 0f,
                    hovered ? Color.white : Color.black, 0f, 0f);
                TeamMember leader = team.encounter == null
                    ? SelectMapMember(team.Characters.Members, team.Units.Members)
                    : SelectBattleMember(team.encounter.Battle, BattleTeam.Left);
                DrawTeamPortrait(icon, leader, team == activeTeam);

                float size = Mathf.Min(20f, Mathf.Floor(icon.width * 0.43f));
                Rect number = new Rect(icon.x + 3f, icon.yMax - size - 3f, size, size);
                GUI.DrawTexture(number, panelTexture, ScaleMode.StretchToFill, true, 0f,
                    Color.white, 0f, size * 0.5f);
                GUI.Label(number, team.Number.ToString(), mapLabelStyle);
                if (hovered)
                {
                    Rect hint = PixelRect(icon.xMax + 8f, icon.center.y - 14f, 136f, 28f);
                    GUI.DrawTexture(hint, panelTexture);
                    GUI.Label(hint, $"{team.Name}  ·  {TeamStatus(team)}", mapLabelStyle);
                }
            }
            if (GUI.Button(icon, GUIContent.none, GUIStyle.none))
                FocusTeamShortcut(team, viewport);
            icon.y += icon.height + TeamShortcutGap;
        }
    }

    private void FocusTeamShortcut(PlayerTeam team, Rect viewport)
    {
        if (!team.IsDeployed) return;
        contextActionOptions.Clear();
        ApplySelection(new SelectionOption { type = SelectionTargetType.Player, team = team });
        CenterOnPlayer(viewport);
    }

    private void DrawSettingsButton(Rect contentRect)
    {
        Rect buttonRect = GetSettingsButtonRect(contentRect);
        bool hovered = GUI.enabled && buttonRect.Contains(Event.current.mousePosition);

        if (settingsIconTexture == null)
        {
            if (GUI.Button(buttonRect, "设置", buttonStyle))
            {
                OpenGameSettings();
            }
            return;
        }

        if (Event.current.type == EventType.Repaint)
        {
            if (hovered)
            {
                Color previousColor = GUI.color;
                GUI.color = new Color(1f, 0.84f, 0.48f, 0.55f);
                GUI.DrawTexture(new Rect(buttonRect.x - 8f, buttonRect.y - 8f,
                    buttonRect.width + 16f, buttonRect.height + 16f),
                    navigationGlowTexture, ScaleMode.ScaleToFit, true);
                GUI.color = previousColor;
            }
            GUI.DrawTexture(buttonRect, settingsIconTexture,
                ScaleMode.ScaleToFit, true);
        }

        if (GUI.Button(buttonRect, GUIContent.none, GUIStyle.none))
        {
            OpenGameSettings();
        }
        if (hovered)
        {
            DrawIconHoverLabel(buttonRect, "设置");
        }
    }

    private void DrawGameSettingsOverlay(Rect contentRect)
    {
        if (Event.current.type == EventType.Repaint)
        {
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height),
                settingsOverlayTexture);
        }

        const float panelWidth = 470f;
        const float panelHeight = 380f;
        float width = Mathf.Min(panelWidth, contentRect.width - 32f);
        Rect panel = new Rect(contentRect.center.x - width * 0.5f,
            contentRect.center.y - panelHeight * 0.5f, width, panelHeight);
        FantasyUITheme.DrawPanel(panel);
        if (PageCloseButton(panel))
        {
            CloseGameSettings();
            return;
        }
        GUI.Label(new Rect(panel.x + 36f, panel.y + 26f, width - 72f, 36f),
            "设置", headingStyle);
        GUI.Label(new Rect(panel.x + 36f, panel.y + 68f, width - 72f, 22f),
            "SETTINGS", smallStyle);

        GUI.Label(new Rect(panel.x + 36f, panel.y + 108f, width - 72f, 24f),
            $"主音量  {Mathf.RoundToInt(settingsVolume * 100f)}%", labelStyle);
        float newVolume = GUI.HorizontalSlider(
            new Rect(panel.x + 36f, panel.y + 142f, width - 72f, 24f),
            settingsVolume, 0f, 1f);
        if (!Mathf.Approximately(newVolume, settingsVolume))
        {
            settingsVolume = newVolume;
            AudioListener.volume = newVolume;
            PlayerPrefs.SetFloat("Craft.Volume", newVolume);
        }

        bool newFullscreen = GUI.Toggle(
            new Rect(panel.x + 36f, panel.y + 190f, width - 72f, 30f),
            settingsFullscreen, "  全屏显示", settingsToggleStyle);
        if (newFullscreen != settingsFullscreen)
        {
            settingsFullscreen = newFullscreen;
            ApplyFullscreen(newFullscreen);
            PlayerPrefs.SetInt("Craft.Fullscreen", newFullscreen ? 1 : 0);
        }

        float buttonWidth = (width - 90f) * 0.5f;
        if (GUI.Button(new Rect(panel.x + 36f, panel.y + 262f,
                buttonWidth, 52f), "返回主菜单", buttonStyle))
        {
            PlayerPrefs.Save();
            gameSettingsOpen = false;
            SceneManager.LoadScene("main_menu");
        }
        if (GUI.Button(new Rect(panel.x + 54f + buttonWidth, panel.y + 262f,
                buttonWidth, 52f), "继续游戏", buttonStyle))
        {
            CloseGameSettings();
        }

        GUI.Label(new Rect(panel.x + 36f, panel.y + 330f, width - 72f, 22f),
            "按 Esc 关闭设置", smallStyle);
    }

    private void OpenGameSettings()
    {
        pendingSelectionOptions.Clear();
        contextActionOptions.Clear();
        gameSettingsOpen = true;
        settingsVolume = AudioListener.volume;
        settingsFullscreen = Screen.fullScreen;
    }

    private void CloseGameSettings()
    {
        gameSettingsOpen = false;
        PlayerPrefs.Save();
    }

    private static void ApplyFullscreen(bool fullscreen)
    {
        if (fullscreen)
        {
            Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
            Screen.fullScreen = true;
        }
        else
        {
            Screen.fullScreen = false;
            Screen.fullScreenMode = FullScreenMode.Windowed;
        }
    }

    private void SetActiveBottomTab(int tab)
    {
        if (tab < -1 || tab > BlacksmithShortcut)
        {
            return;
        }

        if (tab >= 0)
        {
            ClearMapSelection();
            contextActionOptions.Clear();
        }
        int previousTab = activeBottomTab;
        if (previousTab == tab)
        {
            activeBottomTab = -1;
            CloseBottomTab(previousTab);
            return;
        }

        // Switching pages also closes transient state owned by the old page.
        CloseBottomTab(previousTab);
        if (tab == BlacksmithShortcut)
        {
            activeBottomTab = -1;
            OpenBaseBlacksmith();
            return;
        }
        activeBottomTab = tab;
        if (tab == 0) ResetTeamCards();
        if (tab == 3)
        {
            encyclopediaConcept = 0;
        }
        if (tab == 1)
        {
            storageTeam = activeTeam;
            viewingBase = settings.IsTestScenario && playerTeams.AtBase(activeTeam) &&
                settings.testScenario != WorldGenerationSettings.HeroEquipmentTest &&
                settings.testScenario != WorldGenerationSettings.SiteTest;
            DisplayedBag?.OpenAtFirstPage();
        }
    }

    private void CloseBottomTab(int tab)
    {
        if (tab == 0)
        {
            cardMenuPosition = null;
            CloseEquipmentPicker();
        }
        if (tab == 2)
        {
            blueprintUpgradeOpen = false;
            blueprintCollectionOpen = false;
        }
        if (tab == 1)
        {
            DisplayedBag?.CloseDrag();
        }
    }

    private void DrawActiveMissionsPanel(Rect rect)
    {
        Rect panel = new Rect(rect.x + 16f, rect.y + 16f, rect.width - 32f, rect.height - 32f);
        FantasyUITheme.DrawPanel(panel);
        FantasyUITheme.DrawPageBackground(panel);
        DrawMapPageHeader(panel, "进行中的任务");

        List<MissionInstance> missions = missionManager?.GetAccepted() ?? new List<MissionInstance>();
        GUI.Label(new Rect(panel.x + 20f, panel.y + 48f, panel.width - 40f, 20f),
            $"当前任务 {missions.Count}/8", smallStyle);
        if (selectedActiveMission != null && !missions.Contains(selectedActiveMission))
        {
            selectedActiveMission = null;
        }

        float contentTop = panel.y + 78f;
        float contentHeight = panel.yMax - contentTop - 16f;
        float listWidth = Mathf.Clamp(panel.width * 0.39f, 360f, 500f);
        Rect listRect = new Rect(panel.x + 16f, contentTop, listWidth, contentHeight);
        Rect detailRect = new Rect(listRect.xMax + 12f, contentTop,
            panel.xMax - listRect.xMax - 28f, contentHeight);
        DrawActiveMissionList(listRect, missions);
        DrawActiveMissionDetail(detailRect, selectedActiveMission);
    }

    private void DrawActiveMissionList(Rect rect, List<MissionInstance> missions)
    {
        DrawListPanelBackground(rect, missionListBackgroundTexture);
        GUI.Label(new Rect(rect.x + 12f, rect.y + 8f, rect.width - 24f, 22f), "任务列表", labelStyle);
        if (missions.Count == 0)
        {
            GUI.Label(new Rect(rect.x + 14f, rect.y + 44f, rect.width - 28f, 44f),
                "当前没有正在进行的任务。", smallStyle);
            return;
        }

        const float rowHeight = 86f;
        Rect viewport = new Rect(rect.x + 8f, rect.y + 36f, rect.width - 16f, rect.height - 44f);
        Rect content = new Rect(0f, 0f, viewport.width - 16f,
            Mathf.Max(viewport.height, missions.Count * rowHeight));
        activeMissionListScroll = GUI.BeginScrollView(viewport, activeMissionListScroll, content);
        for (int index = 0; index < missions.Count; index++)
        {
            MissionInstance mission = missions[index];
            if (mission == null) continue;
            Rect row = new Rect(0f, index * rowHeight, content.width, rowHeight - 6f);
            string status = mission.state == MissionState.ReadyToTurnIn ? "可交付" : "进行中";
            string label = $"[{status}] {mission.title}\n{mission.ProgressLabel}\n奖励：{mission.reward.Summary()}";
            if (DrawCatalogSelection(row, label, selectedActiveMission == mission, true))
            {
                selectedActiveMission = mission;
            }
        }
        GUI.EndScrollView();
    }

    private void DrawActiveMissionDetail(Rect rect, MissionInstance mission)
    {
        FantasyUITheme.DrawPanel(rect, true);
        if (mission == null)
        {
            GUI.Label(new Rect(rect.x + 16f, rect.y + 16f, rect.width - 32f, 44f),
                "选择左侧任务查看目标与进度。", smallStyle);
            return;
        }

        DrawFactionBanner(new Rect(rect.x + 18f, rect.y + 13f, 22f, 30f), LocationFaction(mission.publisher));
        GUI.Label(new Rect(rect.x + 50f, rect.y + 12f, rect.width - 68f, 32f),
            mission.title, headingStyle);
        GUI.Label(new Rect(rect.x + 18f, rect.y + 52f, rect.width - 36f, 22f),
            $"发布城市：{mission.publisher?.name ?? "未知城市"}  /  类型：{mission.TypeLabel}  /  阶位：{mission.rank}",
            smallStyle);
        GUI.Label(new Rect(rect.x + 18f, rect.y + 80f, rect.width - 36f, 48f),
            mission.RequirementLabel, smallStyle);

        bool hasWorldTarget = mission.type is MissionType.ClearCamp or MissionType.ClearTeam or MissionType.SiteVisit;
        if (hasWorldTarget)
        {
            GUI.Label(new Rect(rect.x + 18f, rect.y + 134f, rect.width - 36f, 44f),
                $"目标ID：{mission.targetId}\n当前坐标：{mission.targetTile.x}, {mission.targetTile.y}", smallStyle);
        }
        else
        {
            GUI.Label(new Rect(rect.x + 18f, rect.y + 134f, rect.width - 36f, 44f),
                $"目标：{mission.targetName}\n装备要求：{mission.RequirementLabel}", smallStyle);
        }

        GUI.Label(new Rect(rect.x + 18f, rect.y + 188f, rect.width - 36f, 44f),
            $"进度：{mission.ProgressLabel}\n截止：第 {mission.expiresDay} 天", labelStyle);
        GUI.Label(new Rect(rect.x + 18f, rect.y + 242f, rect.width - 36f, 28f),
            $"任务奖励：{mission.reward.Summary()}", labelStyle);

        if (GUI.Button(new Rect(rect.x + 18f, rect.yMax - 56f, 126f, 38f), "放弃任务", buttonStyle))
        {
            if (missionManager != null && missionManager.Abandon(mission, out MissionReward penalty))
            {
                if (penalty != null && penalty.gold > 0) gold = Mathf.Max(0, gold - penalty.gold);
                selectedActiveMission = null;
            }
        }
    }

    // 世界地图面板：左侧全图预览 + 右侧区域列表与详情
    private void DrawWorldMapPanel(Rect rect)
    {
        Rect panel = new Rect(rect.x + 16f, rect.y + 16f, rect.width - 32f, rect.height - 32f);
        FantasyUITheme.DrawPanel(panel);
        FantasyUITheme.DrawPageBackground(panel);
        DrawMapPageHeader(panel, "世界地图");
        GUI.Label(new Rect(panel.x + 20f, panel.y + 48f, panel.width - 40f, 20f),
            $"种子 {settings.seed}  ·  {settings.SizeLabel}  ·  缩放 {zoom:P0}      点击区域或地图上的城市查看信息", smallStyle);

        Rect previewRect = new Rect(panel.x + 16f, panel.y + 76f,
            (panel.width - 32f) * 0.58f, panel.height - 92f);
        DrawRegionMapPreview(previewRect);

        float listLeft = previewRect.xMax + 16f;
        float listWidth = panel.xMax - 16f - listLeft;
        DrawRegionList(listLeft, panel.y + 76f, listWidth, panel.height - 92f);
    }

    private void DrawRegionMapPreview(Rect previewRect)
    {
        GUI.DrawTexture(previewRect, mapBackdropTexture);
        Rect mapRect = FitWorldRect(previewRect);
        if (world.texture != null)
        {
            DrawMapLayers(mapRect, previewRect, true);
        }
        if (world.regionTexture != null)
        {
            GUI.DrawTexture(mapRect, world.regionTexture, ScaleMode.StretchToFill, true);
        }
        if (selectedRegionIndex >= 0 && world.regionMaskTextures != null &&
            selectedRegionIndex < world.regionMaskTextures.Length)
        {
            Texture2D mask = world.regionMaskTextures[selectedRegionIndex];
            if (mask != null)
            {
                Color oldColor = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.45f);
                GUI.DrawTexture(mapRect, mask, ScaleMode.StretchToFill, true);
                GUI.color = oldColor;
            }
        }

        DrawFog(mapRect);
        float hexWidth = mapRect.width / Mathf.Max(1, world.width);
        float markerSize = Mathf.Max(10f, hexWidth * 0.85f);
        foreach (WorldLocation location in world.locations)
        {
            if (location.site != null || !Explored(location.tile)) continue;
            Vector2 point = TileToMapPoint(location.tile, mapRect);
            Rect marker = PixelRect(point.x - markerSize * 0.5f, point.y - markerSize * 0.72f,
                markerSize, markerSize);
            if (location.camp != null)
            {
                var band = location.camp.warband;
                if (!location.camp.isEngaged)
                    DrawTeamMarker(marker, SelectMapMember(band.Characters, band.Members));
                continue;
            }
            GUI.DrawTexture(marker, LocationIcon(location), ScaleMode.StretchToFill, true);
            DrawMarkerBanner(marker, LocationFaction(location), location.IsSettlement);
            if (location.type == WorldLocationType.City)
            {
                GUI.Label(new Rect(point.x - 95f, marker.yMax + 1f, 190f, 20f),
                    RegionDisplayName(location), mapLabelStyle);
            }
        }

        if (Event.current.type == EventType.MouseDown && Event.current.button == 0 &&
            previewRect.Contains(Event.current.mousePosition))
        {
            selectedRegionIndex = FindRegionIndexAt(Event.current.mousePosition, mapRect);
        }
    }

    // 将世界纹理完整放入指定矩形（保持宽高比）
    private Rect FitWorldRect(Rect viewport)
    {
        if (world == null || world.texture == null || world.texture.width <= 0) return viewport;
        float aspect = world.texture.height / (float)world.texture.width;
        float width = viewport.width;
        float height = width * aspect;
        if (height > viewport.height)
        {
            height = viewport.height;
            width = height / aspect;
        }
        return new Rect(viewport.x + (viewport.width - width) * 0.5f,
            viewport.y + (viewport.height - height) * 0.5f, width, height);
    }

    private int FindRegionIndexAt(Vector2 screenPoint, Rect mapRect)
    {
        if (world.regionOwner == null) return -1;
        Vector2 mapPoint = ScreenToMapPoint(screenPoint, mapRect);
        Vector2Int tile = TileAtMapPoint(mapPoint);
        return world.regionOwner[tile.y * world.width + tile.x];
    }

    private void DrawRegionList(float left, float top, float width, float height)
    {
        Rect listRect = new Rect(left, top, width, height);
        FantasyUITheme.DrawPanel(listRect, true);
        GUI.Label(new Rect(left + 14f, top + 10f, width - 28f, 22f), "区域列表", labelStyle);

        List<WorldLocation> cities = world.regionCities ?? new List<WorldLocation>();
        Rect viewport = new Rect(left + 8f, top + 40f,
            Mathf.Max(1f, width - 16f), Mathf.Max(1f, height - 48f));
        float contentWidth = Mathf.Max(1f, viewport.width - 18f);
        float rowsHeight = Mathf.Max(36f, cities.Count * 46f);
        bool showDetails = selectedRegionIndex >= 0 && selectedRegionIndex < cities.Count;
        const float detailsGap = 8f;
        const float detailsHeight = 220f;
        float contentHeight = rowsHeight + (showDetails ? detailsGap + detailsHeight : 0f);
        Rect content = new Rect(0f, 0f, contentWidth,
            Mathf.Max(viewport.height, contentHeight));

        regionListScroll = GUI.BeginScrollView(viewport, regionListScroll, content);
        float rowTop = 0f;
        for (int i = 0; i < cities.Count; i++)
        {
            WorldLocation city = cities[i];
            if (city == null) continue;
            Rect row = new Rect(0f, rowTop, contentWidth, 40f);
            bool selected = selectedRegionIndex == i;
            bool hovered = row.Contains(Event.current.mousePosition);
            if (selected || hovered)
            {
                GUI.DrawTexture(row, navigationActiveTexture);
            }

            Texture2D swatch = GetRegionSwatch(i);
            GUI.DrawTexture(new Rect(row.x + 10f, row.y + 10f, 20f, 20f),
                swatch, ScaleMode.StretchToFill, false);

            GUI.Label(new Rect(row.x + 40f, row.y + 4f, row.width - 52f, 20f),
                RegionDisplayName(city), selected ? activeTabStyle : catalogRowStyle);
            GUI.Label(new Rect(row.x + 40f, row.y + 22f, row.width - 52f, 16f),
                $"繁荣 {city.prosperity}  ·  城市 {GetRegionCityCount(i)}  ·  地标 {GetRegionLandmarkCount(i)}",
                smallStyle);

            if (GUI.Button(row, GUIContent.none, GUIStyle.none))
            {
                selectedRegionIndex = i;
            }
            rowTop += 46f;
        }

        if (showDetails)
        {
            Rect detailsRect = new Rect(0f, rowsHeight + detailsGap, contentWidth, detailsHeight);
            DrawRegionDetails(detailsRect, cities[selectedRegionIndex], selectedRegionIndex);
        }

        GUI.EndScrollView();
    }

    private void DrawRegionDetails(Rect rect, WorldLocation city, int regionIndex)
    {
        GUI.DrawTexture(new Rect(rect.x, rect.y, 3f, rect.height), accentTexture);
        string title = "区域详情";
        if (world.regionLandforms != null && Explored(city.tile))
        {
            string landform = world.regionLandforms[regionIndex] switch
            {
                TerrainType.Plains => "平原",
                TerrainType.Forest => "森林",
                TerrainType.Hills => "丘陵",
                TerrainType.Mountains => "山脉",
                TerrainType.Marsh => "沼泽",
                TerrainType.Desert => "沙漠",
                TerrainType.Snow => "雪地",
                _ => null
            };
            if (landform != null) title += $"  ·  {landform}为主";
        }
        GUI.Label(new Rect(rect.x + 14f, rect.y + 12f, rect.width - 28f, 22f), title, labelStyle);

        Faction faction = string.IsNullOrEmpty(city.ownerFactionId)
            ? null
            : FactionRegistry.Find(city.ownerFactionId);
        string factionName = faction != null ? faction.displayName : "无主之地";
        long treasury = faction != null ? faction.treasury : 0;

        GUI.Label(new Rect(rect.x + 14f, rect.y + 44f, rect.width - 28f, 26f),
            RegionDisplayName(city), headingStyle);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 78f, rect.width - 28f, 18f),
            $"势力 {factionName}   种族 {city.RaceLabel}", smallStyle);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 98f, rect.width - 28f, 18f),
            $"国库 {treasury} 金币   繁荣度 {city.prosperity}", smallStyle);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 118f, rect.width - 28f, 18f),
            $"军事传统 {city.militaryTradition}   工匠文化 {city.craftsmanship}", smallStyle);

        string members = GetRegionCityNames(regionIndex);
        string memberText = string.IsNullOrEmpty(members) ? "（无）" : members;
        GUI.Label(new Rect(rect.x + 14f, rect.y + 148f, rect.width - 28f, 20f),
            $"区域内城市：{GetRegionCityCount(regionIndex)}", labelStyle);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 172f, rect.width - 28f,
                Mathf.Max(24f, rect.height - 180f)),
            memberText, smallStyle);
    }

    private string RegionDisplayName(WorldLocation city)
    {
        if (city == null) return "未知区域";
        Faction faction = string.IsNullOrEmpty(city.ownerFactionId)
            ? null
            : FactionRegistry.Find(city.ownerFactionId);
        return faction != null ? faction.displayName : $"{city.name}领";
    }

    private int GetRegionCityCount(int regionIndex)
    {
        int count = 0;
        foreach (WorldLocation location in world.locations)
        {
            if (location == null || location.type != WorldLocationType.City) continue;
            if (world.regionOwner != null &&
                world.regionOwner[location.tile.y * world.width + location.tile.x] == regionIndex)
            {
                count++;
            }
        }
        return count;
    }

    private int GetRegionLandmarkCount(int regionIndex)
    {
        int count = 0;
        foreach (WorldLocation location in world.locations)
        {
            if (location == null || location.IsSettlement) continue;
            if (world.regionOwner != null &&
                world.regionOwner[location.tile.y * world.width + location.tile.x] == regionIndex)
            {
                count++;
            }
        }
        return count;
    }

    private string GetRegionCityNames(int regionIndex)
    {
        var names = new List<string>();
        foreach (WorldLocation location in world.locations)
        {
            if (location == null || location.type != WorldLocationType.City) continue;
            if (world.regionOwner != null &&
                world.regionOwner[location.tile.y * world.width + location.tile.x] == regionIndex)
            {
                names.Add(location.name);
            }
        }
        return string.Join("、", names);
    }

    private static Texture2D GetRegionSwatch(int regionIndex)
    {
        if (regionSwatchCache.TryGetValue(regionIndex, out Texture2D cached) && cached != null)
        {
            return cached;
        }

        Color color = ProceduralWorldGenerator.RegionPaletteColor(regionIndex);
        color.a = 0.9f;
        Texture2D swatch = MakeSolidTexture(color);
        regionSwatchCache[regionIndex] = swatch;
        return swatch;
    }

    private Rect DrawPartyPage(Rect rect, string title)
    {
        Rect panel = new Rect(rect.x + 16f, rect.y + 16f, rect.width - 32f, rect.height - 32f);
        DrawTeamBackground(panel, teamBackgroundTexture);
        GUI.Label(new Rect(panel.x + 20f, panel.y + 14f, panel.width - 40f, 30f), title, headingStyle);
        return panel;
    }

    private void DrawTeamBackground(Rect rect, Texture2D backgroundTexture)
    {
        if (Event.current.type != EventType.Repaint || rect.width <= 0f || rect.height <= 0f)
        {
            return;
        }

        if (backgroundTexture == null)
        {
            GUI.DrawTexture(rect, panelLightTexture);
            return;
        }

        // Tile at native pixel density so the material is never stretched.
        GUI.DrawTextureWithTexCoords(rect, backgroundTexture,
            new Rect(0f, 0f,
                rect.width / backgroundTexture.width,
                rect.height / backgroundTexture.height), true);
    }

    private static void DrawListPanelBackground(Rect rect, Texture2D backgroundTexture)
    {
        FantasyUITheme.DrawPanel(rect, true);
        if (Event.current.type != EventType.Repaint || backgroundTexture == null)
        {
            return;
        }

        const float rim = 10f;
        Rect innerRect = new Rect(rect.x + rim, rect.y + rim,
            Mathf.Max(0f, rect.width - rim * 2f),
            Mathf.Max(0f, rect.height - rim * 2f));
        if (innerRect.width <= 0f || innerRect.height <= 0f) return;

        GUI.DrawTextureWithTexCoords(innerRect, backgroundTexture,
            new Rect(0f, 0f,
                innerRect.width / backgroundTexture.width,
                innerRect.height / backgroundTexture.height), false);
    }

    private void ResetCharacterDetails()
    {
        characterDetailScroll = Vector2.zero;
        selectedProductionSkillNodeId = null;
        productionSkillTreeScroll = Vector2.zero;
    }

    private void DrawHeroDetails(Rect body)
    {
        float width = body.width - 18f;
        BattleActor combatant = BattleActor.FromCharacter(selectedCharacter, BattleTeam.Left, 0);
        int characterMaxMorale = combatant.maxMorale;
        int characterMorale = combatant.morale;
        string[] combatValues =
        {
            $"名称：{selectedCharacter.displayName}",
            $"位阶：{selectedCharacter.rank}",
            $"种族：{selectedCharacter.RaceLabel}",
            $"等级：{selectedCharacter.level}",
            $"经验：{selectedCharacter.experience}",
            $"战斗职业：{selectedCharacter.profession}",
            $"生命力：{combatant.health}/{combatant.maxHealth}",
            $"士气：{characterMorale}/{characterMaxMorale}",
            $"攻击力：{combatant.attackPower}",
            $"魔攻力：{combatant.magicPower}",
            $"物防：{combatant.physicalDefense}",
            $"魔防：{combatant.magicDefense}",
            $"护盾：{combatant.shield}",
            $"物理减伤：{combatant.physicalDamageReduction}%",
            $"魔法减伤：{combatant.magicDamageReduction}%",
            $"近战减伤：{combatant.meleeDamageReduction}%",
            $"远程减伤：{combatant.rangedDamageReduction}%",
            $"攻击方式：{selectedCharacter.AttackMethodLabel}",
            $"攻击类型：{selectedCharacter.AttackTypeLabel}",
            $"攻击次数：{selectedCharacter.attackCount}",
            $"攻击目标数：{selectedCharacter.attackTargetCount}",
            $"攻击效率：{combatant.attackEfficiency}%",
            $"近战反击次数：{selectedCharacter.meleeCounterCount}",
            $"近战反击目标数：{selectedCharacter.meleeCounterTargetCount}",
            $"近战反击效率：{combatant.meleeCounterEfficiency + combatant.EffectiveMeleeCounterEfficiencyBonus}%",
            $"远程反击次数：{selectedCharacter.rangedCounterCount}",
            $"远程反击目标数：{selectedCharacter.rangedCounterTargetCount}",
            $"远程反击效率：{combatant.rangedCounterEfficiency + combatant.EffectiveRangedCounterEfficiencyBonus}%",
            $"突破效率：{combatant.breakthroughEfficiency}%",
            $"守护效率：{combatant.guardEfficiency}%",
            $"速度：{combatant.speed}",
            $"位置：{selectedCharacter.PositionLabel}",
            $"攻击距离：{selectedCharacter.attackRange}",
            $"最大回复率：{combatant.maxRecoveryRate}%",
            $"暴击率：{combatant.criticalChance}%",
            $"暴击伤害：{combatant.criticalDamage}%"
        };
        int columns = Mathf.Clamp(Mathf.FloorToInt(width / 180f), 1, 4);
        float combatGridHeight = Mathf.CeilToInt(combatValues.Length / (float)columns) * 22f;
        Rect content = new Rect(0f, 0f, width, combatGridHeight);
        characterDetailScroll = GUI.BeginScrollView(body, characterDetailScroll, content);
        DrawCatalogValues(content, combatValues, columns, memberTextStyle);
        GUI.EndScrollView();
    }

    private static float CharacterSkillsHeight(GameCharacter character)
    {
        return 30f + Mathf.Max(1, character.skills.Count) * 22f;
    }

    private void DrawCharacterSkills(GameCharacter character, float skillsTop, float width)
    {
        GUI.Label(new Rect(0f, skillsTop, width, 22f),
            character.HasProductionProfession ? "生产技能" : "战斗技能", labelStyle);
        float y = skillsTop + 26f;
        foreach (GameSkill skill in character.skills)
        {
            if (skill == null || skill.type != character.RoleSkillType) continue;
            GUI.Label(new Rect(0f, y, width, 22f), skill.DisplayLabel, smallStyle);
            y += 22f;
        }
        if (character.skills.Count == 0)
            GUI.Label(new Rect(0f, y, width, 22f), "暂无技能", smallStyle);
    }

    private static string CharacterProfessionLabel(GameCharacter character)
    {
        if (character == null) return string.Empty;
        return character.HasProductionProfession
            ? $"生产职业：{character.productionProfession}"
            : $"战斗职业：{character.profession}";
    }

    private static string CharacterSummary(GameCharacter character)
    {
        return character.HasProductionProfession
            ? $"{character.RaceLabel}  /  {character.ProductionProfessionTier}阶  /  生产经验 {character.productionExperience}"
            : $"{character.RaceLabel}  /  {character.rank}阶  /  Lv.{character.level}";
    }

    private static string ProductionProgressLabel(GameCharacter character)
    {
        if (character == null || !character.HasProductionProfession) return "";
        List<ProductionProfessionDefinition> promotions =
            ProductionProfessionRegistry.FindPromotions(character.productionProfessionId);
        return promotions.Count == 0
            ? "已达到最高阶"
            : $"下一阶：{promotions[0].name}（{promotions[0].requiredExperience}经验）";
    }

    private void DrawCharacterProductionInfo(Rect rect)
    {
        float width = Mathf.Max(120f, rect.width - 18f);
        IReadOnlyList<ProductionSkillTreePage> pages = ProductionSkillTreeRegistry.Pages;
        GUI.Label(new Rect(rect.x, rect.y, width, 22f),
            $"生产技能    {ProductionProgressLabel(selectedCharacter)}", memberHeadingStyle);
        float tabTop = rect.y + 30f;
        float tabGap = 6f;
        float tabWidth = (width - tabGap * (pages.Count - 1)) / Mathf.Max(1, pages.Count);
        for (int index = 0; index < pages.Count; index++)
        {
            ProductionSkillTreePage page = pages[index];
            Rect tabRect = new Rect(rect.x + index * (tabWidth + tabGap), tabTop,
                tabWidth, 34f);
            if (DrawCatalogSelection(tabRect, page.displayName,
                    selectedProductionSkillTree == page.type))
            {
                if (selectedProductionSkillTree != page.type)
                {
                    selectedProductionSkillTree = page.type;
                    selectedProductionSkillNodeId = null;
                    productionSkillTreeScroll = Vector2.zero;
                }
            }
        }

        Rect treeRect = new Rect(rect.x, tabTop + 38f, width,
            Mathf.Max(1f, rect.height - 68f));
        DrawProductionSkillTree(treeRect);
    }

    private void DrawProductionSkillTree(Rect rect)
    {
        ProductionSkillTreePage page = ProductionSkillTreeRegistry.Find(selectedProductionSkillTree);
        if (page == null)
        {
            GUI.Label(rect, "暂无生产技能树", memberTextStyle);
            return;
        }

        FantasyUITheme.DrawPanel(rect, true);
        Rect scrollRect = new Rect(rect.x + 12f, rect.y + 6f,
            Mathf.Max(1f, rect.width - 24f), Mathf.Max(1f, rect.height - 38f));
        const float branchLabelWidth = 88f;
        const float nodeWidth = 116f;
        const float nodeHeight = 62f;
        const float nodeGap = 10f;
        const float branchGap = 12f;
        const int specializationColumns = 5;
        const float specializationRowGap = 6f;
        int maxNodeCount = 1;
        foreach (ProductionSkillTreeBranch branch in page.branches)
        {
            if (branch.id == "equipment_specialization") continue;
            maxNodeCount = Mathf.Max(maxNodeCount, branch.nodes.Count);
        }

        int widestColumns = Mathf.Max(maxNodeCount, specializationColumns);
        float contentWidth = branchLabelWidth + nodeWidth * widestColumns +
            nodeGap * (widestColumns - 1) + 24f;
        float contentHeight = 8f;
        foreach (ProductionSkillTreeBranch branch in page.branches)
        {
            int rows = branch.id == "equipment_specialization"
                ? Mathf.Max(1, Mathf.CeilToInt(branch.nodes.Count / (float)specializationColumns))
                : 1;
            contentHeight += rows * nodeHeight + Mathf.Max(0, rows - 1) *
                specializationRowGap + branchGap;
        }
        Rect content = new Rect(0f, 0f, contentWidth, contentHeight);
        productionSkillTreeScroll = GUI.BeginScrollView(scrollRect, productionSkillTreeScroll, content);

        float branchTop = 8f;
        for (int branchIndex = 0; branchIndex < page.branches.Count; branchIndex++)
        {
            ProductionSkillTreeBranch branch = page.branches[branchIndex];
            bool specializationBranch = branch.id == "equipment_specialization";
            int branchRows = specializationBranch
                ? Mathf.Max(1, Mathf.CeilToInt(branch.nodes.Count / (float)specializationColumns))
                : 1;
            float branchHeight = branchRows * nodeHeight +
                Mathf.Max(0, branchRows - 1) * specializationRowGap;
            GUI.Label(new Rect(0f, branchTop + 18f, branchLabelWidth - 8f, 26f),
                branch.displayName, labelStyle);

            for (int nodeIndex = 0; nodeIndex < branch.nodes.Count; nodeIndex++)
            {
                ProductionSkillTreeNode node = branch.nodes[nodeIndex];
                int column = specializationBranch ? nodeIndex % specializationColumns : nodeIndex;
                int row = specializationBranch ? nodeIndex / specializationColumns : 0;
                float left = branchLabelWidth + column * (nodeWidth + nodeGap);
                float top = branchTop + row * (nodeHeight + specializationRowGap);
                Rect nodeRect = new Rect(left, top, nodeWidth, nodeHeight);
                if (!string.IsNullOrEmpty(node.prerequisiteId))
                {
                    GUI.DrawTexture(new Rect(left - nodeGap, top + nodeHeight * 0.5f - 1f,
                        nodeGap, 2f), navigationDividerTexture);
                }

                int nodeLevel = selectedCharacter.GetSkillLevel(node.id, SkillType.Production);
                bool learned = nodeLevel > 0;
                bool prerequisiteMet = string.IsNullOrEmpty(node.prerequisiteId) ||
                    selectedCharacter.GetSkillLevel(node.prerequisiteId, SkillType.Production) > 0;
                bool available = !learned && prerequisiteMet;
                Texture2D nodeTexture = learned
                    ? navigationActiveTexture
                    : available ? panelLightTexture : navigationDividerTexture;
                GUI.DrawTexture(nodeRect, nodeTexture);
                if (learned)
                {
                    GUI.DrawTexture(new Rect(nodeRect.x, nodeRect.y, 3f, nodeRect.height), accentTexture);
                }

                if (GUI.Button(nodeRect, GUIContent.none, GUIStyle.none))
                {
                    selectedProductionSkillNodeId = node.id;
                }

                GUI.Label(new Rect(nodeRect.x + 6f, nodeRect.y + 2f,
                    nodeRect.width - 12f, 37f), node.displayName, memberTextStyle);
                bool specialization = branch.id == "equipment_specialization";
                string state = specialization
                    ? $"Lv.{Mathf.Min(nodeLevel, EquipmentSpecializationRules.MaxLevel)}/" +
                      EquipmentSpecializationRules.MaxLevel
                    : learned ? "已掌握" : available ? "可学习" : "锁定";
                GUI.Label(new Rect(nodeRect.x + 6f, nodeRect.yMax - 23f,
                    nodeRect.width - 12f, 21f), specialization
                        ? state
                        : $"{node.TierLabel} {state}", memberTextStyle);
            }
            branchTop += branchHeight + branchGap;
        }

        GUI.EndScrollView();

        ProductionSkillTreeNode selectedNode = FindProductionSkillTreeNode(selectedProductionSkillNodeId);
        if (selectedNode != null)
        {
            bool prerequisiteMet = string.IsNullOrEmpty(selectedNode.prerequisiteId) ||
                selectedCharacter.GetSkillLevel(selectedNode.prerequisiteId, SkillType.Production) > 0;
            string prerequisite = string.IsNullOrEmpty(selectedNode.prerequisiteId)
                ? "无"
                : FindProductionSkillTreeNode(selectedNode.prerequisiteId)?.displayName ?? selectedNode.prerequisiteId;
            int selectedLevel = selectedCharacter.GetSkillLevel(
                selectedNode.id, SkillType.Production);
            string state = selectedNode.branchId == "equipment_specialization" && selectedLevel > 0
                ? $"Lv.{Mathf.Min(selectedLevel, EquipmentSpecializationRules.MaxLevel)}/" +
                  EquipmentSpecializationRules.MaxLevel
                : selectedLevel > 0 ? "已掌握" : prerequisiteMet ? "可学习" : "锁定";
            GUI.Label(new Rect(rect.x + 14f, rect.yMax - 28f, rect.width - 28f, 20f),
                $"{selectedNode.displayName}  /  {selectedNode.TierLabel}  /  前置：{prerequisite}  /  {state}",
                memberTextStyle);
        }
        else
        {
            GUI.Label(new Rect(rect.x + 14f, rect.yMax - 28f, rect.width - 28f, 20f),
                "选择节点查看前置条件，节点阶位对应该类别装备的前置阶位", memberTextStyle);
        }
    }

    private ProductionSkillTreeNode FindProductionSkillTreeNode(string nodeId)
    {
        if (string.IsNullOrEmpty(nodeId)) return null;

        foreach (ProductionSkillTreePage page in ProductionSkillTreeRegistry.Pages)
        {
            foreach (ProductionSkillTreeBranch branch in page.branches)
            {
                foreach (ProductionSkillTreeNode node in branch.nodes)
                {
                    if (node.id == nodeId) return node;
                }
            }
        }

        return null;
    }

    private bool PageCloseButton(Rect panel) =>
        GUI.Button(new Rect(panel.xMax - 112f, panel.y + 12f, 92f, 32f), "关闭", mapInfoButtonStyle);

    private void DrawMapPageHeader(Rect panel, string title)
    {
        GUI.Label(new Rect(panel.x + 20f, panel.y + 14f, panel.width - 144f, 30f),
            title, headingStyle);
        if (PageCloseButton(panel))
        {
            SetActiveBottomTab(-1);
        }
    }

    private void DrawEquipmentCraftingPanel(Rect rect)
    {
        DrawEquipmentRecipePanel(rect);
    }

    private void DrawEquipmentRecipePanel(Rect rect)
    {
        Rect panel = new Rect(rect.x + 16f, rect.y + 16f, rect.width - 32f, rect.height - 32f);
        if (blueprintCollectionOpen)
        {
            blueprintCollectionOpen = DrawEquipmentCollection(panel);
            return;
        }
        FantasyUITheme.DrawPanel(panel);
        FantasyUITheme.DrawPageBackground(panel);
        DrawMapPageHeader(panel, "图纸");
        if (GUI.Button(new Rect(panel.xMax - 228, panel.y + 12, 104, 32), "收藏室", mapInfoButtonStyle))
            blueprintCollectionOpen = true;
        List<EquipmentDefinition> visibleBlueprints = GetFilteredBlueprints();
        List<GemDefinition> gems = GetFilteredGemBlueprints();
        bool gemPage = selectedBlueprintTypeFilter == 100;
        bool selectedVisible = gemPage
            ? gems.Exists(g => g.id == selectedBlueprintId)
            : visibleBlueprints.Exists(d => d.id == selectedBlueprintId);
        if (!selectedVisible)
        {
            selectedBlueprintId = gemPage ? (gems.Count > 0 ? gems[0].id : null)
                : (visibleBlueprints.Count > 0 ? visibleBlueprints[0].id : null);
            blueprintDetailScroll = Vector2.zero;
            craftNotice = null;
        }
        int count = gemPage ? gems.Count : visibleBlueprints.Count;
        int learned = 0;
        for (int i = 0; i < count; i++)
            if (blacksmithWorkshop.BlueprintProficiency.IsUnlocked(
                gemPage ? gems[i].id : visibleBlueprints[i].id)) learned++;
        GUI.Label(new Rect(panel.x + 20f, panel.y + 45f, panel.width - 40f, 20f),
            $"当前分类已获得 {count} 张    已学习 {learned} 张    " +
            (gemPage ? "在背包中双击宝石图纸学习" : "点击装备图纸学习或升级"), smallStyle);

        float contentTop = panel.y + 78f;
        const float filterHeight = 38f;
        Rect filterRect = new Rect(panel.x + 16f, panel.yMax - filterHeight - 10f,
            panel.width - 32f, filterHeight);
        float usableHeight = Mathf.Max(0f, filterRect.y - contentTop - 16f);
        float responsiveMinimumDetail = Mathf.Min(135f, usableHeight * 0.42f);
        float compactDetailHeight = Mathf.Min(185f,
            Mathf.Max(responsiveMinimumDetail, usableHeight * 0.24f));
        float galleryHeight = Mathf.Max(0f, usableHeight - compactDetailHeight - 10f);
        Rect galleryRect = new Rect(panel.x + 16f, contentTop, panel.width - 32f, galleryHeight);
        Rect inspectorRect = new Rect(panel.x + 16f, galleryRect.yMax + 10f,
            panel.width - 32f, Mathf.Max(0f, filterRect.y - galleryRect.yMax - 10f));

        if (selectedBlueprintTypeFilter == 100)
            DrawGemBlueprintGallery(galleryRect, gems);
        else
            DrawBlueprintGallery(galleryRect, visibleBlueprints);
        DrawBlueprintInspector(inspectorRect);
        DrawBlueprintTypeFilters(filterRect);
    }

    private List<EquipmentDefinition> GetFilteredBlueprints()
    {
        var result = new List<EquipmentDefinition>();
        if (selectedBlueprintTypeFilter == 100) return result;
        var held = new HashSet<string>();
        foreach (InventoryItem item in inventory.GetItems())
            if (EquipmentBlueprintItemRules.TryGetEquipmentDefinitionId(item.item?.definitionId, out string id))
                held.Add(id);
        foreach (EquipmentDefinition definition in EquipmentRegistry.Definitions)
        {
            if (definition == null || !BlueprintMatchesTypeFilter(definition)) continue;
            if (!blacksmithWorkshop.BlueprintProficiency.IsUnlocked(definition.id) &&
                !held.Contains(definition.id)) continue;
            result.Add(definition);
        }
        result.Sort((left, right) =>
        {
            int rankCompare = left.rank.CompareTo(right.rank);
            if (rankCompare != 0) return rankCompare;
            int categoryCompare = string.Compare(left.category, right.category,
                System.StringComparison.Ordinal);
            return categoryCompare != 0
                ? categoryCompare
                : string.Compare(left.displayName, right.displayName,
                    System.StringComparison.Ordinal);
        });
        return result;
    }

    private List<GemDefinition> GetFilteredGemBlueprints()
    {
        var result = new List<GemDefinition>();
        if (selectedBlueprintTypeFilter != 100) return result;
        foreach (GemDefinition definition in GemRegistry.Definitions)
        {
            if (definition != null && (blacksmithWorkshop.BlueprintProficiency.IsUnlocked(definition.id) ||
                inventory.HasItem(GemBlueprintItemRules.GetItemId(definition.id)))) result.Add(definition);
        }
        result.Sort((left, right) =>
        {
            int rankCompare = left.rank.CompareTo(right.rank);
            return rankCompare != 0 ? rankCompare :
                string.Compare(left.displayName, right.displayName,
                    System.StringComparison.Ordinal);
        });
        return result;
    }

    private bool BlueprintMatchesTypeFilter(EquipmentDefinition definition)
    {
        if (definition == null || selectedBlueprintTypeFilter < 0) return definition != null;
        return selectedBlueprintTypeFilter == (int)EquipmentType.Unassigned
            ? definition.type == EquipmentType.Unassigned
            : (int)definition.type == selectedBlueprintTypeFilter;
    }

    private void DrawBlueprintGallery(Rect rect, List<EquipmentDefinition> blueprints)
    {
        if (rect.width <= 20f || rect.height <= 40f) return;
        FantasyUITheme.DrawPanel(rect, true);
        if (blueprints == null || blueprints.Count == 0)
        {
            GUI.Label(new Rect(rect.x + 18f, rect.y + 18f, rect.width - 36f, 26f),
                "当前类型没有图纸。", labelStyle);
            return;
        }

        const float gap = 12f;
        Rect viewport = new Rect(rect.x + 10f, rect.y + 10f,
            rect.width - 20f, rect.height - 20f);
        float cardHeight = Mathf.Max(150f, viewport.height - 24f);
        float cardWidth = Mathf.Clamp(cardHeight * 0.78f, 190f, 360f);
        float contentWidth = 8f + blueprints.Count * (cardWidth + gap) - gap + 8f;
        Rect content = new Rect(0f, 0f, Mathf.Max(viewport.width - 4f, contentWidth), cardHeight);
        blueprintGalleryScroll = GUI.BeginScrollView(viewport, blueprintGalleryScroll,
            content, true, false);

        for (int index = 0; index < blueprints.Count; index++)
        {
            EquipmentDefinition definition = blueprints[index];
            Rect card = new Rect(8f + index * (cardWidth + gap), 0f, cardWidth, cardHeight - 2f);
            if (card.xMax < blueprintGalleryScroll.x ||
                card.x > blueprintGalleryScroll.x + viewport.width) continue;
            bool selected = selectedBlueprintId == definition.id;
            bool unlocked = blacksmithWorkshop?.BlueprintProficiency.IsUnlocked(definition.id) ?? false;
            bool hovered = card.Contains(Event.current.mousePosition);
            FantasyUITheme.DrawSelection(card, selected, hovered);
            if (GUI.Button(card, GUIContent.none, GUIStyle.none))
            {
                selectedBlueprintId = definition.id;
                OpenBlueprintUpgradePanel(definition);
                blueprintDetailScroll = Vector2.zero;
                craftNotice = null;
            }

            float imageSize = Mathf.Clamp(Mathf.Min(card.width - 32f, card.height - 100f),
                90f, 320f);
            Rect imageFrame = new Rect(card.x + (card.width - imageSize - 14f) * 0.5f,
                card.y + 10f, imageSize + 14f, imageSize + 14f);
            GUI.DrawTexture(imageFrame, selected ? navigationActiveTexture : panelLightTexture);
            GUI.DrawTexture(new Rect(imageFrame.x + 7f, imageFrame.y + 7f, imageSize, imageSize),
                GetEquipmentIcon(definition), ScaleMode.ScaleToFit, true);

            float labelTop = imageFrame.yMax + 5f;
            GUI.Label(new Rect(card.x + 8f, labelTop, card.width - 16f, 22f),
                definition.displayName, selected ? activeTabStyle : tabStyle);
            GUI.Label(new Rect(card.x + 8f, labelTop + 22f, card.width - 16f, 18f),
                $"{definition.TypeLabel}  /  {definition.rank}阶", smallStyle);
            GUI.Label(new Rect(card.x + 8f, labelTop + 42f, card.width - 16f, 18f),
                unlocked
                    ? blacksmithWorkshop.GetBlueprintProficiencyText(definition.id)
                    : "点击学习并解锁制造", smallStyle);
        }

        GUI.EndScrollView();
    }

    private void DrawGemBlueprintGallery(Rect rect, List<GemDefinition> blueprints)
    {
        if (rect.width <= 20f || rect.height <= 40f) return;
        FantasyUITheme.DrawPanel(rect, true);
        if (blueprints == null || blueprints.Count == 0)
        {
            GUI.Label(new Rect(rect.x + 18f, rect.y + 18f, rect.width - 36f, 26f),
                "当前没有宝石图纸。", labelStyle);
            return;
        }
        const float gap = 12f;
        Rect viewport = new Rect(rect.x + 10f, rect.y + 10f,
            rect.width - 20f, rect.height - 20f);
        float cardHeight = Mathf.Max(150f, viewport.height - 24f);
        float cardWidth = Mathf.Clamp(cardHeight * 0.78f, 190f, 300f);
        float contentWidth = 8f + blueprints.Count * (cardWidth + gap) - gap + 8f;
        Rect content = new Rect(0f, 0f, Mathf.Max(viewport.width - 4f, contentWidth),
            cardHeight);
        blueprintGalleryScroll = GUI.BeginScrollView(viewport, blueprintGalleryScroll,
            content, true, false);
        for (int index = 0; index < blueprints.Count; index++)
        {
            GemDefinition definition = blueprints[index];
            Rect card = new Rect(8f + index * (cardWidth + gap), 0f,
                cardWidth, cardHeight - 2f);
            if (card.xMax < blueprintGalleryScroll.x ||
                card.x > blueprintGalleryScroll.x + viewport.width) continue;
            bool selected = selectedBlueprintId == definition.id;
            bool unlocked = blacksmithWorkshop?.BlueprintProficiency.IsUnlocked(
                definition.id) ?? false;
            FantasyUITheme.DrawSelection(card, selected,
                card.Contains(Event.current.mousePosition));
            if (GUI.Button(card, GUIContent.none, GUIStyle.none))
            {
                selectedBlueprintId = definition.id;
                blueprintDetailScroll = Vector2.zero;
                craftNotice = null;
            }
            float imageSize = Mathf.Clamp(Mathf.Min(card.width - 32f, card.height - 100f),
                90f, 240f);
            Rect imageFrame = new Rect(card.x + (card.width - imageSize - 14f) * 0.5f,
                card.y + 10f, imageSize + 14f, imageSize + 14f);
            GUI.DrawTexture(imageFrame, selected ? navigationActiveTexture : panelLightTexture);
            GUI.DrawTexture(new Rect(imageFrame.x + 7f, imageFrame.y + 7f,
                imageSize, imageSize), GetItemIcon(definition.id), ScaleMode.ScaleToFit, true);
            float labelTop = imageFrame.yMax + 5f;
            GUI.Label(new Rect(card.x + 8f, labelTop, card.width - 16f, 22f),
                definition.displayName, selected ? activeTabStyle : tabStyle);
            GUI.Label(new Rect(card.x + 8f, labelTop + 22f, card.width - 16f, 18f),
                $"宝石 / {definition.rank}阶 / 凹槽{definition.SocketCost}", smallStyle);
            GUI.Label(new Rect(card.x + 8f, labelTop + 42f, card.width - 16f, 18f),
                unlocked ? blacksmithWorkshop.GetBlueprintProficiencyText(definition.id)
                    : "未学习", smallStyle);
        }
        GUI.EndScrollView();
    }

    private void DrawBlueprintTypeFilters(Rect rect)
    {
        FantasyUITheme.DrawPanel(rect, true);
        int[] filters =
        {
            -1,
            (int)EquipmentType.Weapon,
            (int)EquipmentType.Armor,
            (int)EquipmentType.Helmet,
            (int)EquipmentType.Shield,
            (int)EquipmentType.Accessory,
            (int)EquipmentType.Unassigned,
            100
        };
        string[] labels = { "全部装备", "武器", "防具", "头盔", "盾牌", "饰品", "其他", "宝石" };
        const float gap = 4f;
        float buttonWidth = (rect.width - 20f - gap * (filters.Length - 1)) / filters.Length;
        for (int index = 0; index < filters.Length; index++)
        {
            Rect buttonRect = new Rect(rect.x + 10f + index * (buttonWidth + gap),
                rect.y + 5f, buttonWidth, rect.height - 10f);
            if (!DrawCatalogSelection(buttonRect, labels[index],
                    selectedBlueprintTypeFilter == filters[index])) continue;

            selectedBlueprintTypeFilter = filters[index];
            blueprintGalleryScroll = Vector2.zero;
            blueprintDetailScroll = Vector2.zero;
            craftNotice = null;
        }

    }

    private void DrawBlueprintInspector(Rect rect)
    {
        if (rect.width <= 40f || rect.height <= 60f) return;
        FantasyUITheme.DrawPanel(rect, true);
        EquipmentDefinition definition = FindSelectedBlueprint();
        if (definition == null)
        {
            GemDefinition gem = GemRegistry.Find(selectedBlueprintId);
            if (gem != null)
            {
                DrawGemBlueprintInspector(rect, gem);
                return;
            }
            GUI.Label(new Rect(rect.x + 20f, rect.y + 20f, rect.width - 40f, 28f),
                "没有可查看的配方", labelStyle);
            return;
        }

        GUI.Label(new Rect(rect.x + 18f, rect.y + 8f, rect.width - 36f, 26f),
            definition.displayName, headingStyle);
        GUI.Label(new Rect(rect.x + 18f, rect.y + 36f, rect.width * 0.56f, 18f),
            $"{definition.TypeLabel}  /  位阶 {definition.rank}  /  打造品质随机", smallStyle);
        bool blueprintUnlocked = blacksmithWorkshop?.BlueprintProficiency.IsUnlocked(definition.id) ?? false;
        GUI.Label(new Rect(rect.x + rect.width * 0.56f, rect.y + 36f,
            rect.width * 0.44f - 18f, 18f),
            blueprintUnlocked ? "图纸状态：已学习" : "图纸状态：未学习（点击图纸学习）", smallStyle);

        BlueprintUpgrades upgrades = blacksmithWorkshop.BlueprintProficiency.GetUpgrades(definition.id);
        Rect body = new Rect(rect.x + 18f, rect.y + 62f,
            rect.width - 36f, Mathf.Max(0f, rect.height - 72f));
        float contentHeight = RelicChoiceHeight + 725f + definition.craftRequirements.Count * 26f +
            definition.materialRequirements.Count * 26f;
        Rect content = new Rect(0f, 0f, Mathf.Max(120f, body.width - 18f), contentHeight);
        blueprintDetailScroll = GUI.BeginScrollView(body, blueprintDetailScroll, content);

        float left = 0f;
        float width = content.width;
        GUI.Label(new Rect(left, 0f, width, 24f), "装备属性", labelStyle);
        float propertyTop = 32f;
        float propertyColumn = width * 0.5f;
        DrawBlueprintValue(propertyColumn, propertyTop, "类型", definition.TypeLabel);
        DrawBlueprintValue(0f, propertyTop, "位阶", definition.rank.ToString());
        DrawBlueprintValue(0f, propertyTop + 28f, "品质", "概率生成");
        DrawBlueprintValue(0f, propertyTop + 56f, "价值", definition.value.ToString());
        DrawBlueprintValue(propertyColumn, propertyTop + 28f, "符文片段", definition.runeFragments.ToString());
        DrawBlueprintValue(propertyColumn, propertyTop + 56f, "镶嵌槽", definition.socketCount.ToString());
        DrawBlueprintValue(propertyColumn, propertyTop + 84f, "魔力",
            $"{definition.magicValue}/{definition.magicCapacity}");
        DrawBlueprintValue(0f, propertyTop + 84f, "符文槽",
            $"{definition.runeSlotUsed}/{definition.runeSlotCount}");
        DrawBlueprintValue(0f, propertyTop + 112f, "装饰部位", definition.decorationPart.ToString());
        Color oldColor = GUI.color;
        GUI.color = definition.color;
        GUI.DrawTexture(new Rect(propertyColumn, propertyTop + 112f, 14f, 20f), accentTexture);
        GUI.color = oldColor;
        GUI.Label(new Rect(propertyColumn + 22f, propertyTop + 112f, propertyColumn - 28f, 20f),
            "显示颜色", smallStyle);

        float requirementTop = propertyTop + 168f;
        GUI.DrawTexture(new Rect(0f, requirementTop - 8f, width, 1f), navigationDividerTexture);
        GUI.Label(new Rect(0f, requirementTop, width, 24f), "制作需求", labelStyle);
        float lineTop = requirementTop + 32f;
        if (definition.craftRequirements.Count == 0)
        {
            GUI.Label(new Rect(0f, lineTop, width, 22f), "无额外技能或工具需求", smallStyle);
            lineTop += 26f;
        }
        else
        {
            foreach (EquipmentCraftRequirement requirement in definition.craftRequirements)
            {
                string levelText = requirement.isTool ? "" : $"  等级 {requirement.level}";
                string status;
                if (requirement.isTool)
                {
                    bool available = inventory != null &&
                        inventory.HasTool(requirement.id, requirement.toolCapability);
                    string capability = requirement.toolCapability == ToolCapability.None
                        ? ""
                        : $" / {requirement.ToolCapabilityLabel}";
                    status = $"{capability}  [{(available ? "已拥有" : "缺少")}]";
                }
                else
                {
                    int skillLevel = selectedCraftsman?.GetSkillLevel(requirement.id, SkillType.Production) ?? 0;
                    status = $"  [{(skillLevel >= requirement.level ? "满足" : "缺少")}]";
                }

                GUI.Label(new Rect(0f, lineTop, width, 22f),
                    $"{requirement.KindLabel}：{requirement.displayName}{levelText}{status}", smallStyle);
                lineTop += 26f;
            }
        }

        RefreshRelicStock();
        DrawCraftBlessing(new Rect(0, lineTop + 4f, 258, 30));
        DrawCraftOptions(new Rect(0, lineTop + 42f, Mathf.Min(400f, width), RelicChoiceHeight + 128), definition.id);
        var options = blacksmithWorkshop.OptionsFor(definition.id);
        var progress = blacksmithWorkshop.BlueprintProficiency.Collection.ForRank(definition.rank);
        GUI.Label(new Rect(0, lineTop + RelicChoiceHeight + 173, width, 22),
            $"{definition.rank} 阶收藏 {progress.Completion * 100f:0.##}%    品质评分 +{progress.ScoreBonus:0.####}", smallStyle);
        float materialTop = lineTop + RelicChoiceHeight + 210f;
        GUI.DrawTexture(new Rect(0f, materialTop - 8f, width, 1f), navigationDividerTexture);
        GUI.Label(new Rect(0f, materialTop, width, 24f), "原材料", labelStyle);
        lineTop = materialTop + 32f;
        if (definition.materialRequirements.Count == 0)
        {
            GUI.Label(new Rect(0f, lineTop, width, 22f), "无需原材料", smallStyle);
            lineTop += 26f;
        }
        else
        {
            foreach (EquipmentMaterialRequirement material in definition.materialRequirements)
            {
                int available = inventory == null ? 0 : inventory.GetConsumableQuantity(material.id);
                GUI.Label(new Rect(0f, lineTop, width, 22f),
                    $"{material.displayName}  {available} / {options.RequiredAmount(upgrades, material.amount)}", smallStyle);
                lineTop += 26f;
            }
        }

        GUI.Label(new Rect(0f, lineTop + 10f, width, 22f),
            $"打造工匠：{selectedCraftsman?.displayName ?? "暂无工匠"}", smallStyle);
        float craftTop = lineTop + 36f;
        if (BlacksmithFunctionRules.TryGetBlueprintFunction(definition, out var station))
        {
            float duration = blacksmithWorkshop.GetBlueprintDurationSeconds(station, definition, inventory);
            GUI.Label(new Rect(0, craftTop, width, 22f), settings.IsTestScenario
                ? $"工坊耗时 {FormatCraftDuration(duration)} · 本页测试直接结算"
                : $"工坊耗时 {FormatCraftDuration(duration)}", smallStyle);
            craftTop += 24f;
        }
        GUI.Label(new Rect(0f, craftTop, width, 22f),
            $"图纸熟练度：{blacksmithWorkshop?.GetBlueprintProficiencyText(definition.id) ?? "未学习"}",
            smallStyle);
        bool previousEnabled = GUI.enabled;
        GUI.enabled = previousEnabled && blueprintUnlocked && selectedCraftsman?.CanWork == true;
        if (GUI.Button(new Rect(0f, craftTop + 28f, Mathf.Min(220f, width), 42f),
            blueprintUnlocked ? "打造装备" : "未学习图纸", buttonStyle))
        {
            CraftFromBlueprint(definition, selectedCraftsman);
        }
        GUI.enabled = previousEnabled;

        if (!string.IsNullOrEmpty(craftNotice))
        {
            GUI.Label(new Rect(0f, craftTop + 78f, width, 44f), craftNotice, smallStyle);
        }

        GUI.EndScrollView();
    }

    private void DrawGemMaterialLine(Rect rect, string itemId, string text)
    {
        Texture2D icon = GetItemIcon(itemId);
        if (icon != null)
        {
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.height, rect.height),
                icon, ScaleMode.ScaleToFit, true);
            rect.xMin += rect.height + 5f;
        }
        GUI.Label(rect, text, smallStyle);
    }

    private void DrawGemBlueprintInspector(Rect rect, GemDefinition definition)
    {
        GUI.Label(new Rect(rect.x + 18f, rect.y + 8f, rect.width - 36f, 26f),
            definition.displayName, headingStyle);
        GUI.Label(new Rect(rect.x + 18f, rect.y + 36f, rect.width * 0.56f, 18f),
            $"宝石 / 位阶 {definition.rank} / 占用凹槽 {definition.SocketCost}", smallStyle);
        bool unlocked = blacksmithWorkshop?.BlueprintProficiency.IsUnlocked(definition.id) ?? false;
        GUI.Label(new Rect(rect.x + rect.width * 0.56f, rect.y + 36f,
            rect.width * 0.44f - 18f, 18f),
            unlocked ? "图纸状态：已学习" : "图纸状态：未学习（请在背包中使用图纸）", smallStyle);

        Rect body = new Rect(rect.x + 18f, rect.y + 62f,
            rect.width - 36f, Mathf.Max(0f, rect.height - 72f));
        float height = 264f + 24f * (definition.materialRequirements.Count + definition.rawMaterials.Count);
        Rect content = new Rect(0f, 0f, Mathf.Max(120f, body.width - 18f), height);
        blueprintDetailScroll = GUI.BeginScrollView(body, blueprintDetailScroll, content);
        GUI.DrawTexture(new Rect(0f, 0f, 72f, 72f), GetItemIcon(definition.id),
            ScaleMode.ScaleToFit, true);
        GUI.Label(new Rect(88f, 0f, content.width - 88f, 22f),
            $"单次基础耗时 {FormatCraftDuration(definition.craftTimeSeconds)}    加工后保留质量、光泽和花纹", smallStyle);
        GUI.Label(new Rect(88f, 26f, content.width - 88f, 22f),
            $"从原石开始共 {definition.totalOperations} 次加工    基础耗时 {FormatCraftDuration(definition.totalSeconds)}", smallStyle);
        GUI.Label(new Rect(88f, 52f, content.width - 88f, 22f),
            $"原石总价值 {definition.totalMaterialValue:N0} 金币", smallStyle);
        float top = 86f;
        GUI.Label(new Rect(0f, top, content.width, 22f), "本次合成材料（仓库持有 / 需求）", labelStyle);
        top += 28f;
        foreach (GemMaterialRequirement material in definition.materialRequirements)
        {
            if (material == null) continue;
            int available = inventory == null ? 0 :
                inventory.GetQuantity(material.definitionId);
            DrawGemMaterialLine(new Rect(0f, top, content.width, 22f), material.definitionId,
                $"{material.label}  {available} / {material.amount}");
            top += 24f;
        }
        top += 8f;
        GUI.Label(new Rect(0f, top, content.width, 22f), "从零制造所需原石（仅供预算）", labelStyle);
        top += 28f;
        foreach (var stone in definition.rawMaterials)
        {
            var raw = ItemRegistry.Find(stone.Key);
            DrawGemMaterialLine(new Rect(0f, top, content.width, 22f), stone.Key,
                $"{raw.rank}阶  {raw.displayName} ×{stone.Value}");
            top += 24f;
        }
        GUI.Label(new Rect(0f, top, content.width, 22f), "宝石技能", labelStyle);
        top += 28f;
        foreach (GemSkillRequirement requirement in definition.skillRequirements)
        {
            if (requirement == null) continue;
            int level = selectedCraftsman?.GetSkillLevel(requirement.id, SkillType.Production) ?? 0;
            GUI.Label(new Rect(0f, top, content.width, 22f),
                $"{requirement.displayName} Lv.{requirement.level}  [{(level >= requirement.level ? "满足" : "缺少")}]",
                smallStyle);
            top += 24f;
        }
        GUI.Label(new Rect(0f, top + 8f, content.width, 22f),
            $"加工时间：{definition.craftTimeSeconds} 秒    图纸熟练度：{blacksmithWorkshop?.GetBlueprintProficiencyText(definition.id) ?? "未学习"}",
            smallStyle);
        GUI.EndScrollView();
    }

    private void DrawBlueprintValue(float left, float top, string name, string value)
    {
        GUI.Label(new Rect(left + 22f, top, 96f, 20f), name, smallStyle);
        GUI.Label(new Rect(left + 120f, top, 100f, 20f), value, labelStyle);
    }

    private EquipmentDefinition FindSelectedBlueprint()
    {
        if (string.IsNullOrEmpty(selectedBlueprintId)) return null;
        return EquipmentRegistry.Find(selectedBlueprintId);
    }

    private void DrawBattleReportPanel(Rect rect)
    {
        Rect panel = new Rect(rect.x + 16f, rect.y + 16f, rect.width - 32f, rect.height - 32f);
        FantasyUITheme.DrawPanel(panel);
        FantasyUITheme.DrawPageBackground(panel);
        DrawMapPageHeader(panel, "战报");
        GUI.Label(new Rect(panel.x + 20f, panel.y + 45f, panel.width - 40f, 20f),
            $"历史战斗  {BattleReportStore.Reports.Count}", smallStyle);

        float contentTop = panel.y + 78f;
        float contentHeight = panel.yMax - contentTop - 16f;
        float listWidth = Mathf.Clamp(panel.width * 0.30f, 230f, 300f);
        Rect listRect = new Rect(panel.x + 16f, contentTop, listWidth, contentHeight);
        Rect inspectorRect = new Rect(listRect.xMax + 10f, contentTop,
            panel.xMax - listRect.xMax - 26f, contentHeight);

        DrawBattleReportList(listRect);
        DrawBattleReportInspector(inspectorRect);
    }

    private void DrawBattleReportList(Rect rect)
    {
        FantasyUITheme.DrawPanel(rect, true);
        GUI.Label(new Rect(rect.x + 12f, rect.y + 10f, rect.width - 24f, 22f), "战报列表", labelStyle);

        if (BattleReportStore.Reports.Count == 0)
        {
            GUI.Label(new Rect(rect.x + 14f, rect.y + 44f, rect.width - 28f, 40f),
                "暂无战报", smallStyle);
            return;
        }

        float top = rect.y + 42f;
        for (int index = BattleReportStore.Reports.Count - 1; index >= 0; index--)
        {
            BattleReport report = BattleReportStore.Reports[index];
            Rect row = new Rect(rect.x + 10f, top, rect.width - 20f, 56f);
            if (DrawCatalogSelection(row, report.title, selectedBattleReportIndex == index, true))
            {
                selectedBattleReportIndex = index;
                battleReportScroll = Vector2.zero;
            }
            top += 62f;
        }
    }

    private void DrawBattleReportInspector(Rect rect)
    {
        FantasyUITheme.DrawPanel(rect, true);
        if (selectedBattleReportIndex < 0 ||
            selectedBattleReportIndex >= BattleReportStore.Reports.Count)
        {
            GUI.Label(new Rect(rect.x + 20f, rect.y + 20f, rect.width - 40f, 28f),
                "选择一份战报查看详情。", labelStyle);
            return;
        }

        BattleReport report = BattleReportStore.Reports[selectedBattleReportIndex];
        GUI.Label(new Rect(rect.x + 18f, rect.y + 12f, rect.width - 36f, 30f),
            report.title, headingStyle);
        GUI.Label(new Rect(rect.x + 18f, rect.y + 45f, rect.width - 36f, 20f),
            $"{report.resultText}  /  共 {report.totalRounds} 回合", smallStyle);

        GUI.DrawTexture(new Rect(rect.x + 18f, rect.y + 70f, rect.width - 36f, 1f),
            navigationDividerTexture);

        Rect scrollRect = new Rect(rect.x + 18f, rect.y + 78f,
            rect.width - 36f, rect.yMax - rect.y - 92f);
        float contentHeight = report.logLines.Count * 20f;
        Rect content = new Rect(0f, 0f, scrollRect.width - 18f, Mathf.Max(scrollRect.height, contentHeight));
        battleReportScroll = GUI.BeginScrollView(scrollRect, battleReportScroll, content);
        for (int i = 0; i < report.logLines.Count; i++)
        {
            GUI.Label(new Rect(0f, i * 20f, content.width, 20f), report.logLines[i], smallStyle);
        }
        GUI.EndScrollView();
    }

    private void DrawEncyclopediaPanel(Rect rect)
    {
        Rect panel = new Rect(rect.x + 16f, rect.y + 16f, rect.width - 32f, rect.height - 32f);
        FantasyUITheme.DrawPanel(panel);
        FantasyUITheme.DrawPageBackground(panel);
        DrawMapPageHeader(panel, "百科");
        GUI.Label(new Rect(panel.x + 20f, panel.y + 42f, panel.width - 40f, 18f),
            "GAME ENCYCLOPEDIA  /  游戏概念", smallStyle);

        DrawEncyclopediaConceptTabs(
            new Rect(panel.x + 20f, panel.y + 66f, panel.width - 40f, 30f));

        float contentTop = panel.y + 106f;
        float contentHeight = panel.yMax - contentTop - 16f;
        Rect contentRect = new Rect(panel.x + 16f, contentTop,
            panel.width - 32f, contentHeight);
        if (encyclopediaConcept == 0)
        {
            DrawUnitCatalogContent(contentRect);
        }
        else
        {
            DrawEncyclopediaPlaceholder(contentRect, EncyclopediaConcepts[encyclopediaConcept]);
        }
    }

    private void DrawEncyclopediaConceptTabs(Rect rect)
    {
        const float gap = 6f;
        float buttonWidth = (rect.width - gap * (EncyclopediaConcepts.Length - 1)) /
            EncyclopediaConcepts.Length;
        for (int index = 0; index < EncyclopediaConcepts.Length; index++)
        {
            bool selected = encyclopediaConcept == index;
            Rect buttonRect = new Rect(rect.x + index * (buttonWidth + gap), rect.y,
                buttonWidth, rect.height);
            GUI.DrawTexture(buttonRect, selected ? navigationActiveTexture : navigationTexture);
            if (selected)
            {
                GUI.DrawTexture(new Rect(buttonRect.x, buttonRect.yMax - 3f,
                    buttonRect.width, 3f), accentTexture);
            }
            GUI.Label(buttonRect, EncyclopediaConcepts[index], labelStyle);
            if (GUI.Button(buttonRect, GUIContent.none, GUIStyle.none) && !selected)
            {
                encyclopediaConcept = index;
            }
        }
    }

    private void DrawUnitCatalogContent(Rect contentRect)
    {
        float listWidth = Mathf.Clamp(contentRect.width * 0.24f, 190f, 280f);
        Rect listRect = new Rect(contentRect.x, contentRect.y, listWidth, contentRect.height);
        Rect inspectorRect = new Rect(listRect.xMax + 10f, contentRect.y,
            contentRect.xMax - listRect.xMax - 10f, contentRect.height);
        DrawRegisteredUnitList(listRect);
        DrawRegisteredUnitInspector(inspectorRect);
    }

    private void DrawEncyclopediaPlaceholder(Rect contentRect, string concept)
    {
        FantasyUITheme.DrawPanel(contentRect, true);
        GUI.Label(new Rect(contentRect.x + 24f, contentRect.y + 22f,
            contentRect.width - 48f, 30f), concept, headingStyle);
        GUI.Label(new Rect(contentRect.x + 24f, contentRect.y + 62f,
            contentRect.width - 48f, 24f), "该概念条目将在后续版本补充。", labelStyle);
    }

    private void DrawRegisteredUnitList(Rect rect)
    {
        FantasyUITheme.DrawPanel(rect, true);
        GUI.Label(new Rect(rect.x + 12f, rect.y + 10f, rect.width - 24f, 22f), "单位目录", labelStyle);

        float contentHeight = 0f;
        foreach (UnitRace race in System.Enum.GetValues(typeof(UnitRace)))
        {
            int count = CountRegisteredUnits(race);
            if (count == 0) continue;
            contentHeight += 42f;
            if (selectedCatalogRace == race && catalogRaceExpanded)
            {
                contentHeight += count * 52f;
            }
        }

        Rect viewport = new Rect(rect.x + 6f, rect.y + 38f,
            rect.width - 12f, Mathf.Max(0f, rect.height - 44f));
        Rect content = new Rect(0f, 0f, viewport.width - 16f,
            Mathf.Max(contentHeight, viewport.height));
        unitCatalogListScroll = GUI.BeginScrollView(viewport, unitCatalogListScroll, content);

        float top = 0f;
        foreach (UnitRace race in System.Enum.GetValues(typeof(UnitRace)))
        {
            int count = CountRegisteredUnits(race);
            if (count == 0) continue;

            bool isSelectedRace = selectedCatalogRace == race;
            bool isExpanded = isSelectedRace && catalogRaceExpanded;
            Rect raceRect = new Rect(10f, top, content.width - 20f, 36f);
            if (DrawCatalogSelection(raceRect,
                    $"{(isExpanded ? "v" : ">") }  {GetRaceLabel(race)}  ({count})", isSelectedRace, true))
            {
                if (isSelectedRace)
                {
                    catalogRaceExpanded = !catalogRaceExpanded;
                }
                else
                {
                    selectedCatalogRace = race;
                    catalogRaceExpanded = true;
                    SelectFirstRegisteredUnit(race);
                }
            }
            top += 42f;

            if (selectedCatalogRace != race || !catalogRaceExpanded) continue;

            foreach (GameUnit unit in UnitRegistry.Units)
            {
                if (unit.race != race) continue;

                Rect unitRect = new Rect(28f, top, content.width - 38f, 46f);
                if (DrawCatalogSelection(unitRect,
                        $"{unit.displayName}    位阶 {unit.rank}", selectedCatalogUnit == unit, true))
                {
                    SelectCatalogUnit(unit);
                }
                top += 52f;
            }
        }
        GUI.EndScrollView();
    }

    private void DrawRegisteredUnitInspector(Rect rect)
    {
        FantasyUITheme.DrawPanel(rect, true);
        if (selectedCatalogUnit == null)
        {
            GUI.Label(new Rect(rect.x + 20f, rect.y + 20f, rect.width - 40f, 28f),
                "没有已注册单位", labelStyle);
            return;
        }

        GUI.Label(new Rect(rect.x + 18f, rect.y + 12f, rect.width - 250f, 30f),
            selectedCatalogUnit.displayName, headingStyle);
        GUI.Label(new Rect(rect.x + 18f, rect.y + 43f, rect.width - 250f, 20f),
            $"位阶 {selectedCatalogUnit.rank}  /  {selectedCatalogUnit.RaceLabel}", smallStyle);

        Rect compactButton = new Rect(rect.xMax - 214f, rect.y + 14f, 94f, 38f);
        Rect detailedButton = new Rect(rect.xMax - 116f, rect.y + 14f, 94f, 38f);
        if (DrawCatalogSelection(compactButton, "简略", !showDetailedUnitInfo))
        {
            showDetailedUnitInfo = false;
        }
        if (DrawCatalogSelection(detailedButton, "详细", showDetailedUnitInfo))
        {
            showDetailedUnitInfo = true;
        }

        GUI.DrawTexture(new Rect(rect.x + 18f, rect.y + 72f, rect.width - 36f, 1f), navigationDividerTexture);
        Rect body = new Rect(rect.x + 18f, rect.y + 86f, rect.width - 36f, rect.height - 104f);
        if (showDetailedUnitInfo)
        {
            DrawDetailedCatalogUnit(body, selectedCatalogUnit);
        }
        else
        {
            DrawCompactCatalogUnit(body, selectedCatalogUnit);
        }
    }

    private void DrawCompactCatalogUnit(Rect rect, GameUnit unit)
    {
        Rect portrait = GetCatalogPortraitRect(rect);
        DrawUnitPortrait(portrait, unit);
        BattleActor combatant = BattleActor.FromUnit(unit, BattleTeam.Left, 0);
        int maxHealth = combatant.maxHealth;
        int health = combatant.health;
        int maxMorale = combatant.maxMorale;
        int morale = combatant.morale;

        float infoLeft = portrait.xMax + 24f;
        float infoWidth = rect.xMax - infoLeft;
        GUI.Label(new Rect(infoLeft, rect.y, infoWidth, 24f), "基础属性", labelStyle);
        string[] values =
        {
            $"生命力：{health}/{maxHealth}",
            $"士气：{morale}/{maxMorale}",
            $"攻击力：{combatant.attackPower}",
            $"魔攻力：{combatant.magicPower}",
            $"物防：{combatant.physicalDefense}",
            $"魔防：{combatant.magicDefense}",
            $"护盾：{combatant.shield}"
        };
        DrawCatalogValues(new Rect(infoLeft, rect.y + 34f, infoWidth, 104f), values, 2);

        int equipmentColumns = Mathf.Max(1, Mathf.FloorToInt(infoWidth / 150f));
        int equipmentRows = Mathf.CeilToInt(unit.EquipmentSlotCount / (float)equipmentColumns);
        float equipmentTop = rect.y + 148f;
        float equipmentHeight = 34f + equipmentRows * 50f;
        DrawEquipmentSlots(new Rect(infoLeft, equipmentTop, infoWidth, equipmentHeight),
            unit, equipmentColumns, "可穿戴装备");

        float skillsTop = equipmentTop + equipmentHeight + 10f;
        GUI.DrawTexture(new Rect(infoLeft, skillsTop, infoWidth, 1f), navigationDividerTexture);
        GUI.Label(new Rect(infoLeft, skillsTop, infoWidth, 24f), "技能", labelStyle);
        DrawSkillList(new Rect(infoLeft, skillsTop + 30f, infoWidth, rect.yMax - (skillsTop + 30f)), unit);
    }

    private void DrawDetailedCatalogUnit(Rect rect, GameUnit unit, bool showSlots = true)
    {
        BattleActor combatant = BattleActor.FromUnit(unit, BattleTeam.Left, 0);
        int maxHealth = combatant.maxHealth;
        int health = combatant.health;
        int maxMorale = combatant.maxMorale;
        int morale = combatant.morale;
        Rect viewportPortrait = GetCatalogPortraitRect(rect);
        float portraitWidth = viewportPortrait.width;
        float infoLeft = portraitWidth + 20f;
        if (!showSlots)
        {
            // 队伍的详细面板与装备栏并排，优先保证两列长属性名能完整显示。
            portraitWidth = Mathf.Clamp(rect.width - 372f, 72f, viewportPortrait.width);
            infoLeft = portraitWidth + 10f;
        }
        float infoWidth = rect.width - 18f - infoLeft;
        string[] values =
        {
            $"名称：{unit.displayName}",
            $"位阶：{unit.rank}",
            $"种族：{unit.RaceLabel}",
            $"位置：{unit.PositionLabel}",
            $"生命力：{health}/{maxHealth}",
            $"士气：{morale}/{maxMorale}",
            $"攻击力：{combatant.attackPower}",
            $"魔攻力：{combatant.magicPower}",
            $"物防：{combatant.physicalDefense}",
            $"魔防：{combatant.magicDefense}",
            $"护盾：{combatant.shield}",
            $"物理减伤：{combatant.physicalDamageReduction}%",
            $"魔法减伤：{combatant.magicDamageReduction}%",
            $"近战减伤：{combatant.meleeDamageReduction}%",
            $"远程减伤：{combatant.rangedDamageReduction}%",
            $"攻击方式：{unit.AttackMethodLabel}",
            $"攻击类型：{unit.AttackTypeLabel}",
            $"攻击次数：{unit.attackCount}",
            $"攻击目标数：{unit.attackTargetCount}",
            $"攻击效率：{combatant.attackEfficiency}%",
            $"近战反击次数：{unit.meleeCounterCount}",
            $"近战反击目标数：{unit.meleeCounterTargetCount}",
            $"近战反击效率：{combatant.meleeCounterEfficiency + combatant.EffectiveMeleeCounterEfficiencyBonus}%",
            $"远程反击次数：{unit.rangedCounterCount}",
            $"远程反击目标数：{unit.rangedCounterTargetCount}",
            $"远程反击效率：{combatant.rangedCounterEfficiency + combatant.EffectiveRangedCounterEfficiencyBonus}%",
            $"突破效率：{combatant.breakthroughEfficiency}%",
            $"守护效率：{combatant.guardEfficiency}%",
            $"速度：{combatant.speed}",
            $"攻击距离：{unit.attackRange}",
            $"最大回复率：{combatant.maxRecoveryRate}%",
            $"暴击率：{combatant.criticalChance}%",
            $"暴击伤害：{combatant.criticalDamage}%"
        };
        int columns = showSlots ? 2 : Mathf.Clamp(Mathf.FloorToInt(infoWidth / 180f), 1, 4);
        int equipmentColumns = Mathf.Max(1, Mathf.FloorToInt(infoWidth / 150f));
        int equipmentRows = Mathf.CeilToInt(unit.EquipmentSlotCount / (float)equipmentColumns);
        float attributeHeight = Mathf.CeilToInt(values.Length / (float)columns) * 22f;
        float equipmentHeight = showSlots ? 34f + equipmentRows * 50f : 0f;
        float skillsTop = attributeHeight + equipmentHeight + (showSlots ? 24f : 6f);
        float contentHeight = showSlots
            ? Mathf.Max(rect.height, skillsTop + 40f + 46f * Mathf.Max(1, unit.skills.Count))
            : attributeHeight;
        Rect contentRect = new Rect(0f, 0f, rect.width - 18f, contentHeight);
        catalogDetailScroll = GUI.BeginScrollView(rect, catalogDetailScroll, contentRect);

        DrawUnitPortrait(new Rect(0f, 0f, portraitWidth,
            portraitWidth * CatalogPortraitUV.height / CatalogPortraitUV.width), unit);
        DrawCatalogValues(new Rect(infoLeft, 0f, infoWidth, attributeHeight), values, columns,
            showSlots ? smallStyle : memberTextStyle);

        if (showSlots)
        {
            DrawEquipmentSlots(new Rect(infoLeft, attributeHeight + 10f, infoWidth, equipmentHeight),
                unit, equipmentColumns, "装备栏");
            GUI.DrawTexture(new Rect(infoLeft, skillsTop, infoWidth, 1f), navigationDividerTexture);
            float skillListTop = skillsTop + 36f;
            GUI.Label(new Rect(infoLeft, skillListTop - 26f, infoWidth, 22f), "技能", labelStyle);
            DrawSkillList(new Rect(infoLeft, skillListTop, infoWidth, contentHeight - skillListTop), unit);
        }
        GUI.EndScrollView();
    }

    private void DrawSkillList(Rect rect, GameUnit unit)
    {
        if (unit == null) return;

        var combatSkills = new List<GameSkill>();
        foreach (GameSkill skill in unit.skills)
        {
            if (skill != null && skill.type == SkillType.Combat)
            {
                combatSkills.Add(skill);
            }
        }

        if (combatSkills.Count == 0)
        {
            GUI.Label(new Rect(rect.x, rect.y, rect.width, 24f), "无", smallStyle);
            return;
        }

        // 按同名技能分组：同名不同等级合并为一行
        var groups = new List<List<GameSkill>>();
        var handled = new HashSet<int>();
        for (int i = 0; i < combatSkills.Count; i++)
        {
            if (handled.Contains(i)) continue;

            var group = new List<GameSkill> { combatSkills[i] };
            handled.Add(i);
            string baseName = combatSkills[i].BaseName;
            for (int j = i + 1; j < combatSkills.Count; j++)
            {
                if (handled.Contains(j)) continue;
                if (combatSkills[j].BaseName == baseName)
                {
                    group.Add(combatSkills[j]);
                    handled.Add(j);
                }
            }

            groups.Add(group);
        }

        float top = rect.y;
        for (int index = 0; index < groups.Count; index++)
        {
            List<GameSkill> group = groups[index];
            if (top > rect.yMax) break;

            Rect iconRect = new Rect(rect.x, top + 2f, 24f, 24f);
            GUI.DrawTexture(iconRect, GetSkillIcon(group[0]));

            float textLeft = iconRect.xMax + 10f;
            GUI.Label(new Rect(textLeft, top, rect.xMax - textLeft, 21f),
                group[0].armamentThreshold > 0
                    ? $"{group[0].BaseName}  {unit.SkillEffectLabel(group[0])}"
                    : group[0].BaseName, labelStyle);

            var unlockParts = new List<string>();
            foreach (GameSkill skill in group)
            {
                if (!string.IsNullOrWhiteSpace(skill.unlockDescription))
                {
                    unlockParts.Add(skill.unlockDescription);
                }
            }

            string unlockText = unlockParts.Count == 0 ? string.Empty : string.Join("  /  ", unlockParts);
            float textWidth = rect.xMax - textLeft;
            if (unlockText.Length > 0)
                GUI.Label(new Rect(textLeft, top + 21f, textWidth, 20f), unlockText, smallStyle);
            top += 46f;
        }
    }

    private void DrawEquipmentSlots(Rect rect, GameUnit unit, int columns, string heading)
    {
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 1f), navigationDividerTexture);
        GUI.Label(new Rect(rect.x, rect.y + 10f, rect.width, 22f),
            $"{heading}  {unit.EquipmentSlotCount}    总武装度 {unit.TotalArmamentPercent:0}%", labelStyle);

        float gridTop = rect.y + 38f;
        float slotWidth = rect.width / columns;
        for (int index = 0; index < unit.EquipmentSlotCount; index++)
        {
            UnitEquipmentSlot slot = unit.equipmentSlots[index];
            int column = index % columns;
            int row = index / columns;
            Rect slotRect = new Rect(
                rect.x + column * slotWidth,
                gridTop + row * 50f,
                slotWidth - 8f,
                42f);
            GUI.DrawTexture(slotRect, panelLightTexture);
            GUI.Label(new Rect(slotRect.x + 8f, slotRect.y + 3f, slotRect.width - 16f, 18f),
                $"{index + 1}  {slot.CategoryLabel}", smallStyle);
            GUI.Label(new Rect(slotRect.x + 8f, slotRect.y + 21f, slotRect.width - 16f, 18f),
                $"{slot.minRank}–{slot.maxRank}阶  最低{EquipmentQualityRules.Label(slot.minimumQuality)}  {slot.armamentPercent:0}%", smallStyle);
        }
    }

    // 现有 256 × 256 单位肖像共用透明边距，按原比例显示主体并留出少量轮廓空间。
    private static readonly Rect CatalogPortraitUV = new Rect(36f / 256f, 18f / 256f, 184f / 256f, 220f / 256f);

    private static Rect GetCatalogPortraitRect(Rect rect)
    {
        float aspect = CatalogPortraitUV.width / CatalogPortraitUV.height;
        float width = Mathf.Clamp(rect.width * 0.21f, 120f, 180f);
        width = Mathf.Min(width, Mathf.Max(0f, rect.height) * aspect);
        return new Rect(rect.x, rect.y, width, width / aspect);
    }

    private void DrawUnitPortrait(Rect rect, GameUnit unit)
    {
        if (rect.width <= 0f || rect.height <= 0f) return;
        Texture2D portrait = GetUnitPortrait(unit);
        if (portrait == null) return;
        if (portrait.width == 256 && portrait.height == 256)
            GUI.DrawTextureWithTexCoords(rect, portrait, CatalogPortraitUV, true);
        else
            GUI.DrawTexture(rect, portrait, ScaleMode.ScaleToFit, true);
    }

    private void DrawCatalogValues(Rect rect, string[] values, int columns, GUIStyle style = null)
    {
        float columnWidth = rect.width / columns;
        int rows = Mathf.CeilToInt(values.Length / (float)columns);
        float rowHeight = Mathf.Min(24f, rect.height / Mathf.Max(1, rows));
        for (int index = 0; index < values.Length; index++)
        {
            int column = index / rows;
            int row = index % rows;
            GUI.Label(new Rect(rect.x + column * columnWidth, rect.y + row * rowHeight,
                columnWidth - 8f, rowHeight), values[index], style ?? smallStyle);
        }
    }

    private bool DrawCatalogSelection(Rect rect, string text, bool selected, bool alignLeft = false)
    {
        FantasyUITheme.DrawSelection(rect, selected, rect.Contains(Event.current.mousePosition));

        bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        GUIStyle style = alignLeft
            ? selected ? catalogActiveRowStyle : catalogRowStyle
            : selected ? activeTabStyle : tabStyle;
        GUI.Label(rect, text, style);
        return clicked;
    }

    private void DrawCharacterSelection(Rect rect, bool selected, int index)
    {
        bool hovered = rect.Contains(Event.current.mousePosition);
        if (Event.current.type == EventType.Repaint)
        {
            if (characterOptionTexture == null)
            {
                FantasyUITheme.DrawSelection(rect, selected, hovered);
            }
            else
            {
                float yOffset = (index * 173f % characterOptionTexture.height) /
                                characterOptionTexture.height;
                Color previous = GUI.color;
                GUI.color = selected
                    ? new Color(0.94f, 0.82f, 0.58f, 1f)
                    : hovered
                        ? new Color(1f, 0.95f, 0.82f, 1f)
                        : Color.white;
                GUI.DrawTextureWithTexCoords(rect, characterOptionTexture,
                    new Rect(0f, yOffset,
                        rect.width / characterOptionTexture.width,
                        rect.height / characterOptionTexture.height), false);
                GUI.color = previous;
                Color rim = selected
                    ? new Color(0.58f, 0.36f, 0.12f, 1f)
                    : hovered
                        ? new Color(0.72f, 0.55f, 0.23f, 1f)
                        : new Color(0.42f, 0.30f, 0.16f, 1f);
                DrawRectOutline(rect, rim, 2f);
            }
        }
    }

    private static void DrawRectOutline(Rect rect, Color color, float border)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, border), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - border, rect.width, border), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, border, rect.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - border, rect.y, border, rect.height), Texture2D.whiteTexture);
        GUI.color = previous;
    }

    private int CountRegisteredUnits(UnitRace race)
    {
        int count = 0;
        foreach (GameUnit unit in UnitRegistry.Units)
        {
            if (unit.race == race) count++;
        }

        return count;
    }

    private static string GetRaceLabel(UnitRace race)
    {
        foreach (GameUnit unit in UnitRegistry.Units)
        {
            if (unit.race == race) return unit.RaceLabel;
        }

        return race.ToString();
    }

    private void SelectFirstRegisteredUnit(UnitRace race)
    {
        foreach (GameUnit unit in UnitRegistry.Units)
        {
            if (unit.race != race) continue;
            SelectCatalogUnit(unit);
            return;
        }
    }

    private void SelectCatalogUnit(GameUnit unit)
    {
        if (unit == null || selectedCatalogUnit == unit) return;
        selectedCatalogUnit = unit;
        selectedCatalogRace = unit.race;
        catalogDetailScroll = Vector2.zero;
    }

    // 地图和交战标记共用同一套排序。完全相同时保留名单靠前的成员。
    private struct MapLeader
    {
        public TeamMember member;
        private int soldiers;

        public void Consider(GameCharacter person)
        {
            if (person == null || !person.IsAlive) return;
            if (person.Role == CharacterRole.Craftsman)
            {
                if (!member.Present) member = new TeamMember(person);
                return;
            }
            if (member.Role == CharacterRole.Hero)
            {
                GameCharacter current = member.Character;
                int power = person.CombatPower.CompareTo(current.CombatPower);
                if (power < 0 || (power == 0 && (person.rank < current.rank ||
                    (person.rank == current.rank && person.level <= current.level)))) return;
            }
            member = new TeamMember(person);
        }

        public void Consider(GameUnit unit, int quantity)
        {
            if (member.Role == CharacterRole.Hero || unit == null || !unit.IsAlive || quantity <= 0) return;
            GameUnit current = member.Unit;
            if (current != null && (unit.rank < current.rank ||
                (unit.rank == current.rank && quantity <= soldiers))) return;
            member = new TeamMember(unit);
            soldiers = quantity;
        }
    }

    private static TeamMember SelectMapMember(IReadOnlyList<GameCharacter> characters, IReadOnlyList<GameUnit> units)
    {
        var leader = new MapLeader();
        for (int i = 0; i < characters.Count; i++) leader.Consider(characters[i]);
        if (leader.member.Role != CharacterRole.Hero)
            for (int i = 0; i < units.Count; i++) leader.Consider(units[i], units[i]?.formationCount ?? 0);
        return leader.member;
    }

    private static TeamMember SelectBattleMember(BattleSystem battle, BattleTeam side)
    {
        var leader = new MapLeader();
        for (int i = 0; i < battle.Actors.Count; i++)
        {
            BattleActor actor = battle.Actors[i];
            WarbandEntry entry = actor.SourceFormation;
            if (actor.team != side || !actor.IsActive || entry == null) continue;
            if (entry.IsCharacter) leader.Consider(entry.character);
            else leader.Consider(entry.unit, actor.RemainingStackCount);
        }
        return leader.member;
    }

    private const float TeamMarkerScale = 1.28f;
    private const float BattleMarkerWobble = 3f;

    private static Rect TeamMarkerRect(Vector2 point, float hexWidth, bool player)
    {
        float size = Mathf.Max(18f, hexWidth * (player ? 0.82f : 0.72f) * TeamMarkerScale);
        return PixelRect(point.x - size * 0.5f, point.y - size * 0.72f, size, size);
    }

    private static float BattleMarkerSize(float hexWidth) =>
        Mathf.Max(20f, hexWidth * 0.82f * TeamMarkerScale);

    private const int GlowSourceSize = 128;
    private const int GlowPadding = 16;
    private const int GlowSize = GlowSourceSize + GlowPadding * 2;

    private void DrawTeamPortrait(Rect bounds, TeamMember member, bool active)
    {
        Texture2D portrait = member.Present ? MemberPortrait(member) : playerTexture;
        if (active)
        {
            if (!teamGlowCache.TryGetValue(portrait, out Texture2D glow))
            {
                glow = CreateTeamGlow(portrait);
                teamGlowCache.Add(portrait, glow);
            }

            // 按头像的实际宽高比对齐，四周留出光晕衰减的空间。
            float scale = Mathf.Min(bounds.width / portrait.width, bounds.height / portrait.height);
            Vector2 size = new Vector2(portrait.width, portrait.height) * (scale * GlowSize / GlowSourceSize);
            GUI.DrawTexture(new Rect(bounds.center - size * 0.5f, size), glow, ScaleMode.StretchToFill, true);
        }
        GUI.DrawTexture(bounds, portrait, ScaleMode.ScaleToFit, true);
    }

    // 立绘资源未开启 Read/Write。每种头像首次选中时只读一次缩小后的透明度。
    private static Texture2D CreateTeamGlow(Texture2D portrait)
    {
        RenderTexture previous = RenderTexture.active;
        var target = RenderTexture.GetTemporary(GlowSourceSize, GlowSourceSize, 0, RenderTextureFormat.ARGB32);
        var sample = new Texture2D(GlowSourceSize, GlowSourceSize, TextureFormat.RGBA32, false);
        Color32[] pixels;
        try
        {
            Graphics.Blit(portrait, target);
            RenderTexture.active = target;
            sample.ReadPixels(new Rect(0, 0, GlowSourceSize, GlowSourceSize), 0, 0, false);
            pixels = sample.GetPixels32();
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Destroy(sample);
        }

        var glow = new Texture2D(GlowSize, GlowSize, TextureFormat.RGBA32, true)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear
        };
        glow.SetPixels32(TeamGlowPixels(pixels));
        glow.Apply(true, true);
        return glow;
    }

    private static Color32[] TeamGlowPixels(Color32[] source)
    {
        var mask = new float[GlowSize * GlowSize];
        var scratch = new float[mask.Length];
        for (int y = 0; y < GlowSourceSize; y++)
            for (int x = 0; x < GlowSourceSize; x++)
                mask[(y + GlowPadding) * GlowSize + x + GlowPadding] = source[y * GlowSourceSize + x].a / 255f;

        // 三次可分离均值模糊近似高斯。原头像最后绘制，遮住剪影内部的光。
        for (int pass = 0; pass < 3; pass++)
        {
            Blur(mask, scratch);
            Blur(scratch, mask);
        }

        var pixels = new Color32[mask.Length];
        for (int i = 0; i < mask.Length; i++)
        {
            float t = Mathf.Clamp01(mask[i] * 2.6f);
            pixels[i] = new Color32((byte)(16 + 116 * t * t), (byte)(133 + 122 * t),
                (byte)(44 + 85 * t), (byte)(255 * t * (2f - t)));
        }
        return pixels;

        // 滑动窗口求和并转置，第二遍自动处理另一轴。
        static void Blur(float[] input, float[] output)
        {
            const int radius = 5;
            for (int y = 0; y < GlowSize; y++)
            {
                int row = y * GlowSize;
                float sum = 0f;
                for (int x = -radius; x < GlowSize; x++)
                {
                    if (x + radius < GlowSize) sum += input[row + x + radius];
                    if (x > radius) sum -= input[row + x - radius - 1];
                    if (x >= 0) output[x * GlowSize + y] = sum / (2 * radius + 1);
                }
            }
        }
    }

    private void DrawTeamMarker(Rect marker, TeamMember member, bool active = false)
    {
        DrawTeamPortrait(marker, member, active);
        if (member.Role != CharacterRole.Hero) return;
        float size = Mathf.Clamp(marker.width * 0.16f, 4f, 14f);
        Rect badge = new Rect(marker.center.x - size * 0.5f, marker.yMax - size * 0.7f, size, size);
        Matrix4x4 previous = GUI.matrix;
        GUIUtility.RotateAroundPivot(45f, badge.center);
        GUI.DrawTexture(badge, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
            new Color32(255, 209, 94, 255), 0f, 0f);
        GUI.matrix = previous;
    }

    private const int MaxTeamMarkers = 4;

    private struct MapTeamMarker
    {
        public PlayerTeam team;
        public MapWarband warband;
        public Vector2 position;
        public int slot, count;
        public Rect bounds, more;
    }

    // 绘制、选中和右键交互共用本次地图布局。行军中使用插值位置，抵达后在格心合排。
    private readonly List<MapTeamMarker> mapTeamMarkers = new();
    private readonly Dictionary<Vector2, (int count, int active)> markerGroups = new();

    private void AddTeamMarker(Vector2 position, PlayerTeam team, MapWarband warband)
    {
        markerGroups.TryGetValue(position, out var group);
        int slot = group.count++;
        if (team != null && team == activeTeam) group.active = slot;
        markerGroups[position] = group;
        mapTeamMarkers.Add(new MapTeamMarker
        {
            position = position, team = team, warband = warband, slot = slot
        });
    }

    private static float GroupedMarkerSize(float hexWidth, int visible) =>
        Mathf.Max(14f, Mathf.Floor(hexWidth * (visible == 2 ? 0.60f : visible == 3 ? 0.46f : 0.36f)));

    private void LayoutTeamMarkers(Rect mapRect)
    {
        mapTeamMarkers.Clear();
        markerGroups.Clear();
        foreach (PlayerTeam team in playerTeams.Teams)
            if (team.IsDeployed && team.encounter == null)
                AddTeamMarker(team.displayPos, team, null);
        foreach (MapWarband warband in mapWarbands)
        {
            if (warband == null || warband.faction == null || warband.isGarrison ||
                (!Explored(warband.tile) && warband.huntOrigin == null)) continue;
            AddTeamMarker(warband.isPatrolSquad ? warband.displayPosition : TileCenter(warband.tile),
                null, warband);
        }

        float hexWidth = mapRect.width / world.width;
        for (int i = 0; i < mapTeamMarkers.Count; i++)
        {
            MapTeamMarker marker = mapTeamMarkers[i];
            var group = markerGroups[marker.position];
            marker.count = group.count;
            Vector2 point = MapPointToScreen(marker.position, mapRect);
            if (marker.count == 1)
                marker.bounds = TeamMarkerRect(point, hexWidth, marker.team != null);
            else
            {
                // 编号顺序保持稳定。指挥第五队时，仅用它替换最右侧的图标。
                int last = MaxTeamMarkers - 1;
                if (group.active > last)
                {
                    if (marker.slot == group.active) marker.slot = last;
                    else if (marker.slot == last) marker.slot = group.active;
                }
                int visible = Mathf.Min(marker.count, MaxTeamMarkers);
                float size = GroupedMarkerSize(hexWidth, visible);
                float offset = (marker.slot - (visible - 1) * 0.5f) * (size + 2f);
                if (marker.slot < visible)
                    marker.bounds = PixelRect(point.x + offset - size * 0.5f, point.y - size * 0.72f, size, size);
                if (marker.count > visible)
                    marker.more = PixelRect(point.x - 17f, point.y + size * 0.28f + 4f, 34f, 20f);
            }
            mapTeamMarkers[i] = marker;
        }
    }

    private bool OverGroupedMarker(Vector2 point)
    {
        foreach (var marker in mapTeamMarkers)
            if (marker.count > 1 && (marker.bounds.Contains(point) || marker.more.Contains(point)))
                return true;
        return false;
    }

    private void DrawTeamMarkers(Rect viewport)
    {
        if (Event.current.type != EventType.Repaint) return;
        foreach (MapTeamMarker marker in mapTeamMarkers)
        {
            if (marker.slot == 0 && marker.count > MaxTeamMarkers && marker.more.Overlaps(viewport))
            {
                GUI.DrawTexture(marker.more, panelTexture);
                GUI.Label(marker.more, $"+{marker.count - MaxTeamMarkers}", mapLabelStyle);
            }
            Rect bounds = marker.bounds;
            if (marker.slot >= MaxTeamMarkers || !bounds.Overlaps(viewport)) continue;
            PlayerTeam team = marker.team;
            MapWarband warband = marker.warband;
            if (team != null)
            {
                DrawTeamMarker(bounds, SelectMapMember(team.Characters.Members, team.Units.Members), team == activeTeam);
            }
            else
            {
                DrawTeamMarker(bounds, SelectMapMember(warband.Characters, warband.Members));
                if (warband.huntOrigin != null)
                {
                    var badge = new Rect(bounds.xMax - 13, bounds.y - 4, 21, 21);
                    GUI.DrawTexture(badge, Texture2D.whiteTexture, ScaleMode.StretchToFill, true,
                        0, new Color32(172, 45, 24, 255), 0, 10);
                    GUI.Label(badge, "!", mapLabelStyle);
                }
            }
            DrawMarkerBanner(bounds, team != null ? FactionRegistry.Player : warband.faction, left: true);
            if (marker.count > 1 && !bounds.Contains(Event.current.mousePosition)) continue;
            string label;
            if (team != null) label = team == activeTeam ? $"【{team.Name}】" : team.Name;
            else
            {
                string heroCount = warband.HeroCount > 0 ? $"+{warband.HeroCount}英雄" : "";
                label = $"{warband.displayName} ({warband.FormationCount}{heroCount})";
            }
            float y = marker.count > 1 ? bounds.y - 26f : bounds.yMax + 2f;
            GUI.Label(PixelRect(bounds.center.x - 140f, y, 280f, 24f), label, playerLabelStyle);
        }
    }

    private void DrawBattleEncounters(Rect mapRect)
    {
        foreach (BattleEncounter encounter in battleEncounters)
        {
            if (encounter == null || encounter.finished) continue;

            Vector2 point = MapPointToScreen(TileCenter(encounter.tile), mapRect);
            float size = BattleMarkerSize(mapRect.width / world.width);

            // 战斗动态：图标左右轻微摆动
            float wobble = Mathf.Sin(Time.realtimeSinceStartup * 8f) * BattleMarkerWobble;

            if (Event.current.type == EventType.Repaint)
            {
                Rect leftMarker = PixelRect(point.x - size + wobble, point.y - size * 0.85f, size, size);
                Rect rightMarker = PixelRect(point.x - wobble, point.y - size * 0.85f, size, size);
                DrawTeamMarker(leftMarker, SelectBattleMember(encounter.Battle, BattleTeam.Left),
                    activeTeam.encounter == encounter);
                DrawTeamMarker(rightMarker, SelectBattleMember(encounter.Battle, BattleTeam.Right));
                DrawMarkerBanner(leftMarker, FactionRegistry.Player, left: true);
                DrawMarkerBanner(rightMarker, encounter.SourceWarband?.faction);
            }

            // 中央战斗图标（交错剑）
            GUI.Label(PixelRect(point.x - 14f, point.y - size * 0.85f, 28f, size), "⚔", playerLabelStyle);

            // 底部标签：双方 + 编队数量
            string label = $"{encounter.leftName} ({encounter.LeftFormationCount}) vs {encounter.rightName} ({encounter.RightFormationCount})";
            GUI.Label(PixelRect(point.x - 160f, point.y + size * 0.15f + 2f, 320f, 24f), label, playerLabelStyle);
        }
    }

    private void ResolveWarbandEncounters(PlayerTeam team)
    {
        // 狩猎失利后可在原地手动重试，离开该格后恢复自动遭遇。
        if (team.huntEncounterCooldown != null && team.huntEncounterCooldown.tile != team.currentTile)
            team.huntEncounterCooldown = null;
        if (!team.CanFight) return;
        if (team.campEncounterCooldown != null &&
            (team.campEncounterCooldown.warband == null ||
             team.campEncounterCooldown.warband.tile != team.currentTile))
        {
            team.campEncounterCooldown = null;
        }

        // 行军途中仍视为位于出发地块。
        for (int i = mapWarbands.Count - 1; i >= 0; i--)
        {
            MapWarband warband = mapWarbands[i];
            if (warband == null || warband.faction == null) continue;
            if (warband == team.huntEncounterCooldown) continue;
            if (warband.camp != null && warband.camp == team.campEncounterCooldown) continue;

            // 敌对势力相遇于同一地块则发生战斗
            if (warband.tile == team.currentTile &&
                warband.faction.IsEnemy(FactionRegistry.PlayerFactionId) && warband.CanFight)
            {
                mapWarbands.RemoveAt(i);
                if (warband.homeLocation?.building is CityBuilding post) post.garrison = null;
                if (warband.camp != null) warband.camp.isEngaged = true;
                if (selectedMapWarband == warband)
                {
                    selectedMapWarband = null;
                }
                StartBattleEncounter(team, warband);
                break;
            }
        }
    }

    private void OnCampRemoved(CampInstance camp)
    {
        if (selectedMapWarband == camp.warband) ClearMapSelection();
        pendingSelectionOptions.RemoveAll(option => option.warband == camp.warband);
        contextActionOptions.RemoveAll(option => option.warband == camp.warband);
        foreach (PlayerTeam team in playerTeams.Teams)
        {
            if (team.campEncounterCooldown == camp) team.campEncounterCooldown = null;
            if (team.pendingWarbandInteraction == camp.warband) team.ClearOrder();
        }
    }

    private void StartBattleEncounter(PlayerTeam team, MapWarband enemy)
    {
        if (team == activeTeam && visitedSite != null) CloseSite();
        if (team == activeTeam && cityInterfaceOpen) CloseCityInterface();
        team.CancelMovement();
        team.displayPos = TileCenter(team.currentTile);
        team.StopGathering();
        missionManager?.MarkPlayerEngagement(enemy);
        GameWarband playerSide = BuildPlayerBattleWarband(team);
        GameWarband enemySide = BuildMapWarbandBattle(enemy);
        BattleRules rules = CreateBattleRules();
        int randomSeed = new System.Random(settings.seed ^ enemy.tile.x ^ enemy.tile.y).Next();

        var encounter = new BattleEncounter(playerSide, enemySide, rules, randomSeed, team.currentTile,
            enemy.camp, enemy, beforeFirstRound: battle => craftBlessing.ApplyToBattle(team.Number, battle));
        team.encounter = encounter;
        battleEncounters.Add(encounter);
        notice = enemy.isCamp
            ? $"{team.Name} 正在进攻 {enemy.displayName}！"
            : $"{team.Name} 与 {enemy.displayName} 交战！";
    }

    private void TickBattleEncounters()
    {
        for (int i = battleEncounters.Count - 1; i >= 0; i--)
        {
            BattleEncounter encounter = battleEncounters[i];
            if (encounter == null) continue;

            if (encounter.finished)
            {
                foreach (PlayerTeam team in playerTeams.Teams)
                {
                    if (team.encounter != encounter) continue;
                    ApplyPlayerCasualties(team, encounter);
                    if (campaign != null && encounter.resultStatus == BattleStatus.LeftVictory)
                    {
                        int foughtRank = encounter.EventLocation?.events.Rank ?? encounter.Dungeon?.DungeonRank ?? encounter.SourceCamp?.definition?.rank ?? 1;
                        if (encounter.SourceWarband != null)
                            foreach (var unit in encounter.SourceWarband.Members) foughtRank = Mathf.Max(foughtRank, unit.rank);
                        campaign.Win(foughtRank);
                    }
                    if (encounter.Dungeon != null)
                    {
                        encounter.DungeonResult = encounter.Dungeon.ResolveStage(encounter, team.Bag, ref gold, craftBlessing.RewardBonus);
                        if (encounter.resultStatus == BattleStatus.LeftVictory)
                            missionManager?.NotifySiteAction(encounter.Dungeon);
                        encounter.Report?.AddLine(encounter.DungeonResult);
                        notice = encounter.DungeonResult;
                    }
                    else if (encounter.EventLocation != null)
                    {
                        var loc = encounter.EventLocation;
                        bool won = encounter.resultStatus == BattleStatus.LeftVictory;
                        notice = loc.events.Resolve(won, loc.gathering, team.Bag, craftBlessing.RewardBonus);
                        encounter.Report?.AddLine(notice);
                        if (!won) team.StopGathering();
                    }
                    else ResolveCampEncounter(team, encounter);
                    team.encounter = null;
                    break;
                }
                battleEncounters.RemoveAt(i);
                continue;
            }

            encounter.Tick();
        }
    }

    /// <summary>战斗结束后，将战损结果应用到玩家的战队单位上。</summary>
    private static void ApplyPlayerCasualties(PlayerTeam team, BattleEncounter encounter)
    {
        if (encounter == null) return;

        foreach (GameUnit unit in team.Units.Members)
        {
            if (unit == null) continue;
            if (!encounter.PlayerCasualties.TryGetValue(unit.PlayerFormationKey ?? unit.id, out var casualty)) continue;

            unit.formationCount = Mathf.Max(0, casualty.remaining);
            unit.injuredCount += Mathf.Max(0, casualty.injured);
            unit.Normalize();
        }

        foreach (GameCharacter character in team.Characters.Members)
        {
            if (character == null || character.HasProductionProfession ||
                !encounter.PlayerCasualties.TryGetValue(character.id, out var casualty)) continue;
            if (casualty.remaining <= 0)
            {
                character.health = 0;
                character.isInjured = true;
            }
        }
    }

    private void ResolveCampEncounter(PlayerTeam team, BattleEncounter encounter)
    {
        CampInstance camp = encounter?.SourceCamp;
        if (camp == null)
        {
            if (encounter?.SourceWarband != null &&
                encounter.resultStatus == BattleStatus.LeftVictory)
            {
                var source = encounter.SourceWarband;
                if (team.huntEncounterCooldown == source) team.huntEncounterCooldown = null;
                string extra = source.huntOrigin?.FinishHunt(source, team.Bag);
                if (extra != null)
                {
                    notice = extra;
                    encounter.Report?.AddLine(extra);
                }
                missionManager?.NotifyWarbandCleared(source);
            }
            else if (encounter?.SourceWarband != null && !mapWarbands.Contains(encounter.SourceWarband))
            {
                mapWarbands.Add(encounter.SourceWarband);
                if (encounter.SourceWarband.homeLocation?.building is CityBuilding post &&
                    encounter.SourceWarband.Members.Count > 0) post.garrison = encounter.SourceWarband.Members[0];
                if (encounter.SourceWarband.huntOrigin != null)
                    team.huntEncounterCooldown = encounter.SourceWarband;
                missionManager?.EndPlayerEngagement(encounter.SourceWarband);
            }
            return;
        }
        if (campManager == null) return;

        int currentDay = Mathf.FloorToInt(
            worldTimeSeconds / CityEconomy.GameDayDurationSeconds);
        if (encounter.resultStatus == BattleStatus.LeftVictory)
        {
            CampLootResult loot = campManager.ClearCamp(camp, team.Bag, currentDay);
            missionManager?.NotifyCampCleared(camp);
            team.campEncounterCooldown = null;
            if (selectedMapWarband == camp.warband) selectedMapWarband = null;
            if (loot == null)
            {
                notice = $"已清除 {camp.definition.displayName}。";
                return;
            }

            gold += loot.gold;
            string chestLabel = "";
            int rank = camp.definition.rank;
            if (camp.isElite || gatheringRandom.Next(100) < (rank >= 4 ? 35 : 8) + craftBlessing.RewardBonus)
            {
                int roll = gatheringRandom.Next(100);
                int theme = roll < 25 ? 0 : roll < 80 ? 1 : 2;
                var size = camp.isElite ? (gatheringRandom.Next(100) < 5 ? ChestSize.Huge :
                    rank >= 6 ? ChestSize.Large : ChestSize.Medium) : ChestSize.Small;
                var chest = TreasureChest.Create(theme, size, rank, gatheringRandom);
                team.Bag.Receive(chest);
                chestLabel = $"，获得{chest.displayName}";
            }
            string storageNote = team.Bag.Pending.Count > 0
                ? $"（{team.Name}背包已满，共有 {team.Bag.Pending.Count} 组待领取）"
                : "";
            notice = $"已清除 {camp.definition.displayName}，获得 {loot.gold} 金币；" +
                $"{loot.Summary()}。材料总价值 {loot.actualMaterialValue}{storageNote}{chestLabel}";
            encounter.Report?.AddLine($"战利品：{loot.gold} 金币；{loot.Summary()}。" +
                $"材料总价值 {loot.actualMaterialValue}{storageNote}{chestLabel}");
            return;
        }

        missionManager?.EndPlayerEngagement(camp.warband);
        campManager.RestoreAfterBattle(camp, encounter.RightCasualties, currentDay);
        if (currentDay >= camp.ExpiresDay)
        {
            notice = $"{camp.definition.displayName} 已到期撤离。";
            encounter.Report?.AddLine(notice);
            return;
        }
        team.campEncounterCooldown = camp;
        notice = encounter.resultStatus == BattleStatus.Draw
            ? $"你未能清除 {camp.definition.displayName}，守军损失已保留。"
            : $"你被 {camp.definition.displayName} 击退，守军损失已保留。";
        encounter.Report?.AddLine("Camp 未被清除，存活守军及其损失已保留。");
    }

    private bool HasActivePlayerEncounter() => activeTeam?.encounter != null;

    private void OpenBattleView(BattleEncounter encounter)
    {
        if (encounter == null || encounter.Battle == null) return;

        ClearMapSelection();
        selectedEncounter = encounter;
        battleViewOpen = true;
        GameObject battleObject = new GameObject("BattleScreen");
        BattleScreen screen = battleObject.AddComponent<BattleScreen>();
        screen.Attach(encounter, () => battleViewOpen = false);
    }

    private GameWarband BuildPlayerBattleWarband(PlayerTeam team)
    {
        var warband = new GameWarband($"player_battle_{team.Number}", $"{playerName} · {team.Name}")
        {
            maxCombatFormationCount = playerTeams.CombatCapacity
        };
        foreach (GameCharacter character in team.Characters.Members)
            if (character.CanFight) warband.AddCharacter(character);
        foreach (GameUnit unit in team.Units.Members)
            if (unit.formationCount > 0 && unit.IsAlive && !unit.IsInjured)
                warband.AddUnit(unit, unit.formationCount, unit.formationCount);
        return warband;
    }

    private GameWarband BuildMapWarbandBattle(MapWarband source)
    {
        var warband = new GameWarband($"enemy_{source.id}", source.displayName);
        foreach (GameCharacter character in source.Characters)
        {
            if (character.Role == CharacterRole.Craftsman)
                warband.AddCharacter(character, WarbandFormationType.NonCombat);
            else if (character.CanFight)
                warband.AddCharacter(character);
        }
        foreach (GameUnit unit in source.Members)
        {
            if (unit.formationCount > 0 && unit.IsAlive && !unit.IsInjured)
                warband.AddUnit(unit, unit.formationCount, unit.formationCount);
        }
        return warband;
    }

    private BattleRules CreateBattleRules()
    {
        return new BattleRules
        {
            maxRounds = 100,
            moraleDamageRatio = 0.25f,
            minimumDamage = 1,
            roundEndMoraleLoss = 2,
            collapseMoraleLoss = 2,
            collapseRandomTargetCount = 5,
            collapseSamePositionTargetCount = 2
        };
    }

    private void DrawMapVignette(Rect viewport)
    {
        Color oldColor = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.32f);
        GUI.DrawTexture(new Rect(0f, 0f, viewport.width, 5f), panelTexture);
        GUI.DrawTexture(new Rect(0f, viewport.height - 5f, viewport.width, 5f), panelTexture);
        GUI.DrawTexture(new Rect(0f, 0f, 5f, viewport.height), panelTexture);
        GUI.color = oldColor;
    }

    // 选中目标的坐标与绘制地图标记时一致，包括移动中的玩家和巡逻队。
    private Vector2 MapInfoAnchor(Rect viewport, Rect mapRect, out float gap)
    {
        float hexWidth = mapRect.width / world.width;
        gap = selectedMapEncounter != null
            ? BattleMarkerSize(hexWidth) + BattleMarkerWobble + 8f
            : Mathf.Max(18f, hexWidth * 0.62f + 8f);
        Vector2 position;
        if (playerCompanySelected) position = activeTeam.displayPos;
        else if (selectedMapWarband != null)
            position = selectedMapWarband.isPatrolSquad
                ? selectedMapWarband.displayPosition : TileCenter(selectedMapWarband.tile);
        else position = TileCenter(selectedMapEncounter?.tile ?? selectedLocation.tile);
        // 同格弹窗让开整排头像，方便直接切换到旁边的队伍。
        if (markerGroups.TryGetValue(position, out var group) && group.count > 1)
        {
            int visible = Mathf.Min(group.count, MaxTeamMarkers);
            gap = Mathf.Max(gap, (GroupedMarkerSize(hexWidth, visible) + 2f) * visible * 0.5f + 8f);
        }
        return viewport.position + MapPointToScreen(position, mapRect);
    }

    private static Rect PlaceMapInfo(Rect area, Vector2 anchor, float gap, float width, float height)
    {
        width = Mathf.Min(width, area.width);
        height = Mathf.Min(height, area.height);
        float x = anchor.x + gap;
        float y = anchor.y - height * 0.5f;
        if (x + width > area.xMax)
        {
            x = anchor.x - gap - width;
            if (x < area.xMin)
            {
                // 窄窗口两侧都放不下时，改放在目标上方或下方。
                x = anchor.x - width * 0.5f;
                y = anchor.y < area.center.y ? anchor.y + gap : anchor.y - gap - height;
            }
        }
        return new Rect(Mathf.Clamp(x, area.xMin, area.xMax - width),
            Mathf.Clamp(y, area.yMin, area.yMax - height), width, height);
    }

    private void DrawMapInfo(Rect viewport)
    {
        if ((selectedMapEncounter != null && selectedMapEncounter.finished) ||
            (selectedMapWarband != null && !mapWarbands.Contains(selectedMapWarband)) ||
            (playerCompanySelected && HasActivePlayerEncounter()))
        {
            ClearMapSelection();
            return;
        }

        Rect mapRect = GetMapRect(viewport);
        Vector2 anchor = MapInfoAnchor(viewport, mapRect, out float gap);
        if (!viewport.Contains(anchor))
        {
            ClearMapSelection();
            return;
        }

        string title = playerCompanySelected ? $"{playerName} · {activeTeam.Name}" :
            selectedMapEncounter != null ? $"交战 · 第 {selectedMapEncounter.Round} 回合" :
            selectedMapWarband?.displayName ?? selectedLocation.gathering?.Definition?.displayName ?? selectedLocation.name;
        float preferredWidth = selectedLocation?.IsSettlement == true || selectedMapEncounter != null ? 366f :
            selectedLocation != null ? 284f : 320f;
        Rect area = Rect.MinMaxRect(viewport.x + 10f, viewport.y + 10f,
            viewport.xMax - 10f, viewport.yMax - 10f);
        // 给左侧队伍入口留出切换空间。
        if (teamShortcutBounds.width > 0f && area.xMax - teamShortcutBounds.xMax >= preferredWidth + 8f)
            area.xMin = teamShortcutBounds.xMax + 8f;
        float width = Mathf.Min(preferredWidth, area.width);
        float titleHeight = Mathf.Max(26f, labelStyle.CalcHeight(new GUIContent(title), width - 84f));
        float header = titleHeight + 22f;
        const float padding = 16f;
        float bodyWidth = width - padding * 2f;
        // 用同一套排版先测量再绘制，只有超出可用高度的内容才启用滚动条。
        List<MapWarband> garrison = selectedLocation?.IsSettlement == true
            ? GetCityGarrisonWarbands(selectedLocation) : null;
        float bodyHeight = LayoutMapInfo(bodyWidth, garrison, false);
        Rect bounds = PlaceMapInfo(area, anchor, gap, width, header + bodyHeight + padding);
        if (bounds.Overlaps(bottomNavigationHitRect))
        {
            area.yMax = bottomNavigationHitRect.yMin - 6f;
        }
        if (header + bodyHeight + padding > area.height)
        {
            bodyWidth -= 18f;
            bodyHeight = LayoutMapInfo(bodyWidth, garrison, false);
        }

        mapInfoRect = PlaceMapInfo(area, anchor, gap, width, header + bodyHeight + padding);
        FantasyUITheme.DrawPanel(mapInfoRect);
        FantasyUITheme.DrawPageBackground(mapInfoRect);
        GUI.Label(new Rect(mapInfoRect.x + padding, mapInfoRect.y + 10f, width - 84f, titleHeight),
            title, labelStyle);
        if (GUI.Button(new Rect(mapInfoRect.xMax - 64f, mapInfoRect.y + 10f, 50f, 26f),
            "关闭", mapInfoButtonStyle))
        {
            ClearMapSelection();
            return;
        }
        FantasyUITheme.DrawDivider(new Rect(mapInfoRect.x + padding, mapInfoRect.y + header - 10f,
            width - 2f * padding, 8f));
        Rect body = new Rect(mapInfoRect.x + padding, mapInfoRect.y + header,
            width - 2f * padding, mapInfoRect.height - header - padding);
        mapInfoScroll = GUI.BeginScrollView(body, mapInfoScroll, new Rect(0f, 0f, bodyWidth, bodyHeight));
        LayoutMapInfo(bodyWidth, garrison, true);
        GUI.EndScrollView();
    }

    private readonly List<(GameUnit unit, int count)> infoUnits = new();
    private readonly List<string> infoHeroes = new();
    private GUIStyle mapInfoButtonStyle;

    private float LayoutMapInfo(float width, List<MapWarband> garrison, bool draw)
    {
        float y = 0f;
        Rect Row(float height)
        {
            Rect row = new Rect(0f, y, width, height);
            y += height + 3f;
            return row;
        }

        void Line(string text, GUIStyle style = null)
        {
            style ??= smallStyle;
            GUIContent content = new GUIContent(text);
            Rect row = Row(Mathf.Max(18f, style.CalcHeight(content, width)));
            if (draw) GUI.Label(row, content, style);
        }

        void Progress(float fraction)
        {
            Rect row = Row(5f);
            if (draw) DrawProgressBar(row, fraction);
        }

        bool ActionButton(string text)
        {
            Rect row = Row(32f);
            return draw && GUI.Button(row, text, mapInfoButtonStyle);
        }

        void AddMembers(IReadOnlyList<GameUnit> units, IReadOnlyList<GameCharacter> characters)
        {
            if (units != null)
                foreach (GameUnit unit in units)
                    if (unit != null) infoUnits.Add((unit, unit.formationCount));
            if (characters != null)
                foreach (GameCharacter hero in characters)
                    if (hero != null && hero.CanFight) infoHeroes.Add(hero.displayName);
        }

        void NpcCapacity(MapWarband force)
        {
            Line($"战斗 {force.CombatCount}/{WarbandLimits.Combat}  ·  英雄 {force.HeroCount}/{WarbandLimits.Heroes}  ·  工匠 {force.CraftsmanCount}/{WarbandLimits.Craftsmen}");
        }

        void Formations(string name, GameWarband battleSide = null)
        {
            if (battleSide != null)
            {
                foreach (WarbandEntry entry in battleSide.CombatFormations)
                {
                    if (entry?.unit != null) infoUnits.Add((entry.unit, entry.quantity));
                    else if (entry?.character != null) infoHeroes.Add(entry.character.displayName);
                }
            }
            int total = 0;
            foreach (var stack in infoUnits) total += stack.count;
            y += 4f;
            Line($"{name}   {infoUnits.Count} 队 · 兵力 {total:N0}", labelStyle);
            if (infoHeroes.Count > 0) Line("英雄  " + string.Join("、", infoHeroes));
            if (infoUnits.Count == 0 && infoHeroes.Count == 0)
                Line(garrison != null ? "暂无驻军" : "暂无战斗编队");
            int columns = width >= 260f && infoUnits.Count > 1 ? 2 : 1;
            float cellWidth = (width - (columns - 1) * 6f) / columns;
            for (int i = 0; i < infoUnits.Count; i += columns)
            {
                float rowHeight = 44f;
                for (int j = i; j < Mathf.Min(i + columns, infoUnits.Count); j++)
                    rowHeight = Mathf.Max(rowHeight, 24f + smallStyle.CalcHeight(
                        new GUIContent(infoUnits[j].unit.displayName), cellWidth - 46f));
                Rect row = Row(rowHeight);
                if (!draw) continue;
                for (int j = i; j < Mathf.Min(i + columns, infoUnits.Count); j++)
                {
                    var (unit, quantity) = infoUnits[j];
                    float x = (j - i) * (cellWidth + 6f);
                    GUI.DrawTexture(new Rect(x, row.y, cellWidth, rowHeight), panelLightTexture);
                    GUI.DrawTexture(new Rect(x + 3f, row.center.y - 19f, 32f, 38f),
                        GetUnitPortrait(unit), ScaleMode.ScaleToFit, true);
                    GUI.Label(new Rect(x + 39f, row.y + 2f, cellWidth - 46f, rowHeight - 22f),
                        unit.displayName, smallStyle);
                    string amount = battleSide != null ? $"× {quantity}" :
                        unit.injuredCount > 0 ? $"{quantity}  伤 {unit.injuredCount}" :
                        $"{quantity} / {unit.maxFormationCount}";
                    GUI.Label(new Rect(x + 39f, row.yMax - 21f, cellWidth - 42f, 19f), amount, smallStyle);
                }
            }
            infoUnits.Clear();
            infoHeroes.Clear();
        }

        if (selectedMapEncounter != null)
        {
            BattleEncounter encounter = selectedMapEncounter;
            Formations(encounter.leftName, encounter.LeftWarband);
            Formations(encounter.rightName, encounter.RightWarband);
            if (ActionButton("进入战斗")) OpenBattleView(encounter);
        }
        else if (playerCompanySelected)
        {
            Line($"战斗 {activeTeam.CombatCount}/{playerTeams.CombatCapacity}  ·  英雄 {party.HeroCount}  ·  工匠 {party.CraftsmanCount}");
            AddMembers(activeTeam.Units.Members, party.Members);
            Formations("战斗编队");
        }
        else if (selectedMapWarband != null)
        {
            MapWarband warband = selectedMapWarband;
            Line($"{warband.faction?.displayName}  ·  {(warband.isPatrolSquad ? "巡逻队" : warband.isCamp ? "临时营地" : "战队")}");
            if (warband.camp?.definition != null)
            {
                CampInstance camp = warband.camp;
                int day = Mathf.FloorToInt(worldTimeSeconds / CityEconomy.GameDayDurationSeconds);
                Line($"{camp.definition.RaceLabel} {camp.definition.rank}阶  ·  {(camp.isElite ? "精英" : "普通")}  ·  剩余 {Mathf.Max(0, camp.ExpiresDay - day)} 天");
            }
            NpcCapacity(warband);
            AddMembers(warband.Members, warband.Characters);
            Formations("驻军编队");
        }
        else if (garrison != null)
        {
            WorldLocation city = selectedLocation;
            Faction owner = FactionRegistry.Find(city.ownerFactionId);
            Line($"{city.RaceLabel}城市  ·  {owner?.displayName ?? "自由城市"}" +
                (city == playerTeams.BaseCity ? "  ·  基地" : ""));
            Line($"人口 {5200 + city.prosperity * 28:N0}    国库 {owner?.treasury ?? 0:N0}    繁荣度 {city.prosperity}");
            int quantity = 0, value = 0;
            if (city.resourceStockpile != null)
            {
                foreach (CityResourceStack stack in city.resourceStockpile)
                {
                    if (stack == null) continue;
                    quantity += Mathf.Max(0, stack.quantity);
                    value += Mathf.Max(0, stack.totalValue);
                }
            }
            Line($"城外建筑名额 {CityBuilding.Used(city)}/{CityBuilding.Limit(city)}" +
                (city.project == null ? "" : $"    {city.project.Title}"));
            Line($"库存 {quantity:N0} 件  ·  价值 {value:N0} 金币");
            Line($"军事传统 {city.militaryTradition}    工匠文化 {city.craftsmanship}    稳定度 {city.stability}");
            Line($"矿产发现度 {city.mineralDiscovery}    生态丰富度 {city.ecologyRichness}    魔法能量密度 {city.magicDensity}");
            if (garrison.Count == 1) NpcCapacity(garrison[0]);
            foreach (MapWarband force in garrison) AddMembers(force.Members, force.Characters);
            Formations("驻军");
            if (IsPlayerAtLocation(city))
            {
                if (ActionButton("进入城市")) OpenCityInterface(city);
            }
            else Line("抵达城市后可进入。");
        }
        else if (selectedLocation.building is CityBuilding building)
        {
            Line($"{building.city.name}   ·   {BuildingStatus(building)}");
            Line(building.Plan.service);
            if (ActionButton(IsPlayerAtLocation(selectedLocation) ? "访问建筑" : "前往并访问"))
                BeginLocationContextAction(selectedLocation, ContextActionType.EnterLocation);
        }
        else if (selectedLocation.site != null)
        {
            WorldLocation location = selectedLocation;
            AdventureSite site = location.site;
            Line(SiteStatus(site), labelStyle);
            Line(site.Description);
            if (site.IsRecruitment) Line($"可招募 {site.AvailableRecruits} 支编队");
            else if (site.kind == SiteKind.Dungeon) Line($"已攻克 {site.ClearedStages} / {site.stages.Count} 层");
            else if (site.IsYield) Line($"领取后每 {site.Period} 天补充一次");
            if (site.kind == SiteKind.Caravan) Line("收购 " + string.Join("、", site.wanted));
            if (ActionButton(CanVisit(location) ? "访问地点" : "前往并访问"))
                BeginLocationContextAction(location, ContextActionType.EnterLocation);
        }
        else if (selectedLocation.type == WorldLocationType.Gathering)
        {
            WorldLocation location = selectedLocation;
            GatheringLocationState state = location.gathering;
            GatheringLocationDefinition def = state?.Definition;
            if (def == null) Line("采集点数据无效");
            else
            {
                Line($"{def.ResourceLabel}  ·  {def.rank}阶  ·  {state.RichnessLabel}（×{state.QuantityMultiplier}）");
                Line($"剩余储量  {state.remainingReserve} / {state.maxReserve}");
                Progress(state.remainingReserve / (float)Mathf.Max(1, state.maxReserve));
                Line($"开采进度  {state.miningProgress:P0}  ·  每轮 +{state.ProgressPerCycle:P1}");
                Progress(state.miningProgress);
                if (state.occupied)
                {
                    Line($"本轮采集  {state.cycleElapsedSeconds:0.0} / {GatheringLocationSystem.CycleSeconds(state.Definition.rank):0} 秒");
                    Progress(state.cycleElapsedSeconds / GatheringLocationSystem.CycleSeconds(state.Definition.rank));
                }
                if (state.extraReserve > 0) Line($"隐藏储量 +{state.extraReserve}");
                if (state.inExtraSeam) Line("采集隐藏资源中");
                if (state.IsDepleted) Line("采集点已枯竭");
                else if (activeTeam.playerGatheringLocation == location)
                {
                    if (location.events != null && location.events.Pending != LocationEventKind.None &&
                        !location.events.Fighting && ActionButton("处理发现")) ShowDecision(location, activeTeam);
                    if (activeTeam.Bag.Pending.Count > 0) Line("背包已满，暂停采集");
                    if (ActionButton("停止采集"))
                    {
                        state.occupied = false;
                        state.cycleElapsedSeconds = 0f;
                        activeTeam.playerGatheringLocation = null;
                        notice = "已停止采集。未完成的本轮计时已清零。";
                    }
                }
                else if (state.occupied) Line("其他队伍正在采集");
                else if (!IsPlayerAtLocation(location)) Line("抵达后可开始采集。");
                else if (selectedCraftsman?.CanWork != true) Line("需要可用工匠");
                else if (ActionButton("开始采集")) PerformLocationContextAction(location, ContextActionType.Gather);
            }
        }
        else
        {
            WorldLocation location = selectedLocation;
            Line(location.type == WorldLocationType.Fortress ? "要塞" :
                location.type == WorldLocationType.AncientSite ? "古代遗址" : "废墟");
            if (IsPlayerAtLocation(location))
            {
                Rect row = Row(32f);
                float half = (width - 6f) / 2f;
                if (draw && GUI.Button(new Rect(0f, row.y, half, row.height), "侦查地点", mapInfoButtonStyle))
                    PerformLocationContextAction(location, ContextActionType.ScoutLocation);
                if (draw && GUI.Button(new Rect(half + 6f, row.y, half, row.height), "进入地点", mapInfoButtonStyle))
                    PerformLocationContextAction(location, ContextActionType.EnterLocation);
            }
            else Line("右键选择行动，抵达后自动执行。");
        }
        return y - 3f;
    }

    private bool IsPlayerAtLocation(WorldLocation location)
    {
        if (location == null) return false;
        return activeTeam.IsDeployed && !HasActivePlayerEncounter() && activeTeam.currentTile == location.tile;
    }

    private void OpenCityInterface(WorldLocation location)
    {
        ClearMapSelection();
        contextActionOptions.Clear();
        shopFromShortcut = false;
        visitingBuilding = null;
        constructionTab = 0;
        cityInterfaceLocation = location;
        marketPage = 0;
        selectedTradingGoodIndex = -1;
        cityInterfaceOpen = true;
        blacksmithInterfaceOpen = false;
        selectedBlacksmithFunction = -1;
        selectedBlacksmithEquipmentIndex = 0;
        ResetBlacksmithEnchantSelection();
        blacksmithNotice = null;
        CloseBlacksmithPickers();
        activeBuildingIndex = -1;
    }

    private void CloseCityInterface()
    {
        shopFromShortcut = false;
        visitingBuilding = null;
        cityInterfaceOpen = false;
        blacksmithInterfaceOpen = false;
        selectedBlacksmithFunction = -1;
        blacksmithNotice = null;
        CloseBlacksmithPickers();
        cityInterfaceLocation = null;
        activeBuildingIndex = -1;
    }

    private void DrawCityInterface()
    {
        if (!cityInterfaceOpen || cityInterfaceLocation == null)
        {
            return;
        }

        Rect screenRect = new Rect(0f, 0f, Screen.width, Screen.height);
        if (visitingBuilding != null)
        {
            DrawBuildingVisit(screenRect, visitingBuilding);
            return;
        }
        Rect overlay = screenRect;
        GUI.DrawTexture(overlay, panelTexture);
        GUI.DrawTexture(new Rect(overlay.x, overlay.y, overlay.width, 4f), accentTexture);

        Rect panel = screenRect;
        FantasyUITheme.DrawPanel(panel);
        GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 2f), accentTexture);

        DrawFactionBanner(new Rect(panel.x + 28f, panel.y + 23f, 34f, 48f), LocationFaction(cityInterfaceLocation));
        GUI.Label(new Rect(panel.x + 74f, panel.y + 20f, panel.width - 360f, 34f),
            cityInterfaceLocation.name.ToUpperInvariant(), headingStyle);
        GUI.Label(new Rect(panel.x + 74f, panel.y + 56f, panel.width - 360f, 22f),
            $"{cityInterfaceLocation.type.ToString().ToUpperInvariant()}  /  {cityInterfaceLocation.RaceLabel}种族",
            smallStyle);

        Rect baseAction = new Rect(panel.xMax - 272f, panel.y + 20f, 120f, 40f);
        if (playerTeams.BaseCity == null)
        {
            if (GUI.Button(baseAction, "设为基地", mapInfoButtonStyle)) SetBaseHere();
        }
        else if (cityInterfaceLocation == playerTeams.BaseCity)
            GUI.Label(baseAction, "当前基地", tabStyle);

        if (GUI.Button(new Rect(panel.x + panel.width - 140f, panel.y + 20f, 112f, 40f), "关闭", mapInfoButtonStyle))
        {
            CloseCityInterface();
            return;
        }

        float listWidth = Mathf.Clamp(panel.width * 0.24f, 240f, 320f);
        Rect listRect = new Rect(panel.x + 28f, panel.y + 92f, listWidth, panel.height - 124f);
        Rect detailRect = new Rect(listRect.xMax + 16f, panel.y + 92f,
            panel.xMax - 28f - listRect.xMax - 16f, panel.height - 124f);

        DrawBuildingList(listRect);
        DrawBuildingDetail(detailRect);
    }

    private void DrawBlacksmithInterface()
    {
        Rect panel = new Rect(0f, 0f, Screen.width, Screen.height);
        if (selectedBlacksmithFunction < 0)
        {
            DrawBlacksmithShop(panel);
            return;
        }

        DrawBlacksmithModalBackdrop();
        bool modalGuiEnabled = GUI.enabled;
        if (blacksmithToolPickerOpen || blacksmithWorkerPickerSlot >= 0)
        {
            // 选择器打开时，工艺弹窗只作为背景显示，避免底层按钮抢事件。
            GUI.enabled = false;
        }
        DrawBlacksmithOperationInterface(panel,
            (BlacksmithFunction)selectedBlacksmithFunction);
        GUI.enabled = modalGuiEnabled;

        // 工具/人物选择是在工艺弹窗之上的第二层弹窗。
        if (blacksmithToolPickerOpen)
        {
            DrawBlacksmithToolPicker((BlacksmithFunction)selectedBlacksmithFunction);
        }
        else if (blacksmithWorkerPickerSlot >= 0)
        {
            DrawBlacksmithWorkerPicker((BlacksmithFunction)selectedBlacksmithFunction,
                blacksmithWorkerPickerSlot);
        }
    }

    // 进度弹窗与工艺工作台共用同一组队列。
    private void DrawBlacksmithProgressOverview(Rect rect)
    {
        FantasyUITheme.DrawPanel(rect, true);
        GUI.Label(new Rect(rect.x + 16f, rect.y + 12f, rect.width - 32f, 24f),
            "六项工艺进度", labelStyle);
        GUI.Label(new Rect(rect.x + 16f, rect.y + 36f, rect.width - 32f, 18f),
            "正在进行的加工会在完成后自动返回背包。", smallStyle);

        const float gap = 10f;
        float gridTop = rect.y + 62f;
        float gridWidth = rect.width - 32f;
        float cardWidth = Mathf.Max(170f, (gridWidth - gap * 2f) / 3f);
        int rows = Mathf.CeilToInt(BlacksmithWorkshopSystem.FunctionCount / 3f);
        float cardHeight = Mathf.Max(72f,
            (rect.yMax - gridTop - 14f - gap * (rows - 1)) / rows);
        for (int index = 0; index < BlacksmithWorkshopSystem.FunctionCount; index++)
        {
            int row = index / 3;
            int column = index % 3;
            Rect card = new Rect(rect.x + 16f + column * (cardWidth + gap),
                gridTop + row * (cardHeight + gap), cardWidth, cardHeight);
            DrawBlacksmithProgressCard(card, (BlacksmithFunction)index);
        }
    }

    private void DrawBlacksmithProgressCard(Rect rect, BlacksmithFunction function)
    {
        IReadOnlyList<BlacksmithJob> jobs = blacksmithWorkshop?.GetQueue(function);
        int jobCount = jobs?.Count ?? 0;
        GameItem tool = blacksmithWorkshop?.GetSelectedTool(function, inventory);
        IReadOnlyList<GameCharacter> workers = blacksmithWorkshop?.GetWorkers(function);

        GUI.DrawTexture(rect, jobCount > 0 ? navigationActiveTexture : panelTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f),
            jobCount > 0 ? accentTexture : navigationDividerTexture);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 8f, rect.width - 20f, 20f),
            BlacksmithFunctionRules.Label(function), labelStyle);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 30f, rect.width - 20f, 18f),
            $"工匠 {workers?.Count ?? 0}/{blacksmithWorkshop?.GetUnlockedWorkerSlots(function) ?? 0}  ·  " +
            $"工具 {(tool == null ? "未选择" : $"{tool.displayName} {tool.rank}阶")}", smallStyle);

        float contentTop = rect.y + 52f;
        if (jobCount == 0)
        {
            GUI.Label(new Rect(rect.x + 10f, contentTop, rect.width - 20f, 20f),
                "当前空闲", smallStyle);
            return;
        }

        int visibleJobs = Mathf.Min(jobCount, 2);
        float rowHeight = Mathf.Max(24f, (rect.yMax - contentTop - 8f) / visibleJobs);
        for (int index = 0; index < visibleJobs; index++)
        {
            BlacksmithJob job = jobs[index];
            if (job == null) continue;
            Rect row = new Rect(rect.x + 8f, contentTop + index * rowHeight,
                rect.width - 16f, rowHeight - 4f);
            EquipmentDefinition definition = job.IsBlueprintJob
                ? EquipmentRegistry.Find(job.blueprintId)
                : EquipmentRegistry.Find(job.equipment?.definitionId);
            Texture2D jobIcon = definition != null
                ? GetEquipmentIcon(definition)
                : job.IsGemBlueprintJob
                    ? GetItemIcon(job.gemBlueprintId)
                    : panelLightTexture;
            if (definition != null || job.IsGemBlueprintJob)
            {
                DrawBlacksmithCircularProgress(new Rect(row.x, row.y, 36f, 36f),
                    jobIcon, job.Progress);
            }
            GUI.Label(new Rect(row.x + 44f, row.y, row.width - 96f, 18f),
                job.DisplayName, smallStyle);
            GUI.Label(new Rect(row.xMax - 48f, row.y, 44f, 18f),
                job.ProgressLabel, smallStyle);
            string jobKind = job.IsGemBlueprintJob || !job.IsBlueprintJob ? "加工" : "制造";
            GUI.Label(new Rect(row.x + 44f, row.y + 19f, row.width - 92f, 16f),
                $"{jobKind} · {job.worker?.displayName ?? "未指定"}", smallStyle);
        }
        if (jobCount > visibleJobs)
        {
            GUI.Label(new Rect(rect.xMax - 82f, rect.yMax - 18f, 72f, 16f),
                $"另有 {jobCount - visibleJobs} 件", smallStyle);
        }
    }

    private void DrawBlacksmithCircularProgress(Rect rect, Texture2D equipmentIcon, float progress)
    {
        GUI.DrawTexture(rect, GetBlacksmithProgressRing(progress),
            ScaleMode.StretchToFill, true);
        float inset = 6f;
        GUI.DrawTexture(new Rect(rect.x + inset, rect.y + inset,
            rect.width - inset * 2f, rect.height - inset * 2f),
            equipmentIcon ?? panelLightTexture, ScaleMode.ScaleToFit, true);
    }

    private Texture2D GetBlacksmithProgressRing(float progress)
    {
        int percent = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(progress) * 100f), 0, 100);
        if (blacksmithProgressRingCache.TryGetValue(percent, out Texture2D cached) && cached != null)
        {
            return cached;
        }

        const int size = 48;
        const float outerRadius = 22f;
        const float innerRadius = 17f;
        float progressAngle = percent / 100f * 360f;
        Color transparent = new Color(0f, 0f, 0f, 0f);
        Color track = new Color(0.20f, 0.23f, 0.21f, 0.95f);
        Color active = new Color(0.92f, 0.72f, 0.32f, 1f);
        Color[] pixels = new Color[size * size];
        for (int index = 0; index < pixels.Length; index++) pixels[index] = transparent;

        float center = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float radius = Mathf.Sqrt(dx * dx + dy * dy);
                if (radius < innerRadius || radius > outerRadius) continue;

                // 0 degrees is twelve o'clock; increasing angle moves clockwise.
                float angle = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg;
                if (angle < 0f) angle += 360f;
                pixels[y * size + x] = angle <= progressAngle ? active : track;
            }
        }

        Texture2D ring = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        ring.SetPixels(pixels);
        ring.Apply();
        blacksmithProgressRingCache[percent] = ring;
        return ring;
    }

    private void DrawBlacksmithOperationInterface(Rect panel, BlacksmithFunction function)
    {
        FantasyUITheme.DrawPanel(panel);
        GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 2f), accentTexture);
        GUI.Label(new Rect(panel.x + 24f, panel.y + 18f, panel.width - 300f, 34f),
            BlacksmithFunctionRules.Label(function), headingStyle);
        GUI.Label(new Rect(panel.x + 24f, panel.y + 54f, panel.width - 300f, 22f),
            $"{cityInterfaceLocation?.name ?? "城市"}  /  {BlacksmithFunctionRules.Label(function)}工作台",
            smallStyle);
        if (PageCloseButton(panel))
        {
            selectedBlacksmithFunction = -1;
            CloseBlacksmithPickers();
            return;
        }
        if (GUI.Button(new Rect(panel.xMax - 238f, panel.y + 12f, 116f, 32f), "离开铁匠铺", mapInfoButtonStyle))
        {
            LeaveBlacksmith();
            return;
        }

        float contentTop = panel.y + 92f;
        float contentHeight = Mathf.Max(120f, panel.height - 166f);
        float leftWidth = Mathf.Clamp(panel.width * 0.20f, 210f, 290f);
        float gap = 14f;
        Rect leftRect = new Rect(panel.x + 28f, contentTop, leftWidth, contentHeight);
        Rect rightRect = new Rect(leftRect.xMax + gap, contentTop,
            panel.xMax - leftRect.xMax - gap - 28f, contentHeight);
        DrawBlacksmithOperationSidebar(leftRect, function);
        DrawBlacksmithOperationItems(rightRect, function);
    }

    private void DrawBlacksmithOperationSidebar(Rect rect, BlacksmithFunction function)
    {
        FantasyUITheme.DrawPanel(rect, true);
        GUI.Label(new Rect(rect.x + 12f, rect.y + 12f, rect.width - 24f, 24f), "当前配置", labelStyle);

        GameItem selectedTool = blacksmithWorkshop.GetSelectedTool(function, inventory);
        Rect toolRect = new Rect(rect.x + 10f, rect.y + 48f, rect.width - 20f, 58f);
        GUI.DrawTexture(toolRect, panelLightTexture);
        FantasyUITheme.DrawSelection(toolRect, false,
            toolRect.Contains(Event.current.mousePosition));
        GUI.Label(new Rect(toolRect.x + 8f, toolRect.y + 6f, toolRect.width - 16f, 18f), "使用工具", smallStyle);
        GUI.Label(new Rect(toolRect.x + 8f, toolRect.y + 26f, toolRect.width - 16f, 24f),
            selectedTool == null ? "未选择工具" : $"{selectedTool.displayName}（{selectedTool.rank}阶）",
            labelStyle);
        if (GUI.Button(toolRect, GUIContent.none, GUIStyle.none))
        {
            blacksmithToolPickerOpen = true;
            blacksmithToolPickerScroll = Vector2.zero;
            blacksmithNotice = null;
        }

        float workerLabelTop = rect.y + 120f;
        if (BlacksmithFunctionRules.SupportsEquipmentProcessing(function))
        {
            GUI.Label(new Rect(rect.x + 12f, workerLabelTop, rect.width - 24f, 24f),
                function == BlacksmithFunction.Enchanting ? "附魔方式" : "加工方式", labelStyle);
            DrawBlacksmithProcessingOptions(new Rect(
                rect.x + 10f, workerLabelTop + 30f, rect.width - 20f, 40f), function);
            workerLabelTop += 78f;
        }

        GUI.Label(new Rect(rect.x + 12f, workerLabelTop, rect.width - 24f, 24f),
            $"操作人物（{blacksmithWorkshop.GetWorkers(function).Count}/{blacksmithWorkshop.GetUnlockedWorkerSlots(function)}）",
            labelStyle);
        IReadOnlyList<GameCharacter> workers = blacksmithWorkshop.GetWorkers(function);
        int slots = blacksmithWorkshop.GetUnlockedWorkerSlots(function);
        float top = workerLabelTop + 30f;
        for (int index = 0; index < slots; index++)
        {
            GameCharacter worker = index < workers.Count ? workers[index] : null;
            Rect workerRect = new Rect(rect.x + 10f, top, rect.width - 20f, 48f);
            GUI.DrawTexture(workerRect, panelLightTexture);
            FantasyUITheme.DrawSelection(workerRect, false,
                workerRect.Contains(Event.current.mousePosition));
            GUI.Label(new Rect(workerRect.x + 8f, workerRect.y + 5f, workerRect.width - 16f, 18f),
                worker == null ? $"人物栏 {index + 1}：空" : worker.displayName, smallStyle);
            GUI.Label(new Rect(workerRect.x + 8f, workerRect.y + 25f, workerRect.width - 16f, 17f),
                worker == null ? "点击选择工匠" : CharacterProfessionLabel(worker), smallStyle);
            if (GUI.Button(workerRect, GUIContent.none, GUIStyle.none))
            {
                blacksmithWorkerPickerSlot = index;
                blacksmithWorkerPickerScroll = Vector2.zero;
                blacksmithNotice = null;
            }
            top += 56f;
        }

        if (slots < BlacksmithWorkshopSystem.MaxWorkers &&
            GUI.Button(new Rect(rect.x + 10f, top, rect.width - 20f, 30f), "解锁人物栏", buttonStyle))
        {
            blacksmithWorkshop.UnlockWorkerSlot(function);
            blacksmithNotice = $"已解锁{BlacksmithFunctionRules.Label(function)}的下一个人物栏。";
        }

        if (!string.IsNullOrWhiteSpace(blacksmithNotice))
        {
            GUI.Label(new Rect(rect.x + 12f, rect.yMax - 42f, rect.width - 24f, 36f),
                blacksmithNotice, smallStyle);
        }
    }

    private static string OptionLabel(EquipmentProcessingOption option)
    {
        return option == EquipmentProcessingOption.None
            ? "制造图纸"
            : EquipmentProcessingRules.Label(option);
    }

    private void DrawBlacksmithProcessingOptions(Rect rect, BlacksmithFunction function)
    {
        // 附魔工艺额外提供“制造图纸”模式，因此选项行在刻印前插入一个 None 按钮。
        bool isEnchanting = function == BlacksmithFunction.Enchanting;
        EquipmentProcessingOption[] raw =
            BlacksmithFunctionRules.GetEquipmentProcessingOptions(function);
        EquipmentProcessingOption[] options = isEnchanting
            ? new[]
            {
                EquipmentProcessingOption.None,
                EquipmentProcessingOption.Engrave,
                EquipmentProcessingOption.Enchant
            }
            : raw;
        const float gap = 4f;
        float buttonWidth = (rect.width - gap * (options.Length - 1)) / options.Length;
        for (int index = 0; index < options.Length; index++)
        {
            EquipmentProcessingOption option = options[index];
            bool selected = selectedBlacksmithProcessingOption == option;
            Rect buttonRect = new Rect(rect.x + index * (buttonWidth + gap), rect.y,
                buttonWidth, rect.height);
            GUI.DrawTexture(buttonRect, selected ? navigationActiveTexture : navigationTexture);
            if (selected)
            {
                GUI.DrawTexture(new Rect(buttonRect.x, buttonRect.yMax - 3f,
                    buttonRect.width, 3f),
                    accentTexture);
            }
            GUI.Label(buttonRect, OptionLabel(option), labelStyle);
            if (GUI.Button(buttonRect, GUIContent.none, GUIStyle.none) && !selected)
            {
                    selectedBlacksmithProcessingOption = option;
                blacksmithOperationScroll = Vector2.zero;
                ResetBlacksmithEnchantSelection();
                blacksmithNotice = null;
            }
        }
    }

    private bool IsEngraveMode(BlacksmithFunction function)
    {
        return function == BlacksmithFunction.Enchanting &&
            selectedBlacksmithProcessingOption == EquipmentProcessingOption.Engrave;
    }

    private bool IsEnchantMode(BlacksmithFunction function)
    {
        return function == BlacksmithFunction.Enchanting &&
            selectedBlacksmithProcessingOption == EquipmentProcessingOption.Enchant;
    }

    /// <summary>当前工艺页是否处于“对成品装备执行操作”模式（加工的精锻/开槽、附魔的刻印）。</summary>
    private bool IsEquipmentProcessingMode(BlacksmithFunction function)
    {
        if (function == BlacksmithFunction.Processing)
        {
            return selectedBlacksmithProcessingOption != EquipmentProcessingOption.GemCraft;
        }
        return IsEngraveMode(function) || IsEnchantMode(function);
    }

    private void DrawBlacksmithOperationItems(Rect rect, BlacksmithFunction function)
    {
        // 附魔＝符文镶嵌，需要“选中装备 + 多选符文”的双列表布局，单独绘制。
        if (IsEnchantMode(function))
        {
            DrawBlacksmithEnchantInterface(rect, function);
            return;
        }
        FantasyUITheme.DrawPanel(rect, true);
        string processingLabel = OptionLabel(selectedBlacksmithProcessingOption);
        bool gemProcessingMode = function == BlacksmithFunction.Processing &&
            selectedBlacksmithProcessingOption == EquipmentProcessingOption.GemCraft;
        bool equipmentProcessingMode = IsEquipmentProcessingMode(function);
        bool decorationMode = function == BlacksmithFunction.Decoration;
        GUI.Label(new Rect(rect.x + 14f, rect.y + 12f, rect.width - 28f, 24f),
            decorationMode
                ? "可装饰装备"
                : gemProcessingMode
                ? "可加工宝石图纸"
                : equipmentProcessingMode
                ? $"可{processingLabel}装备"
                : BlacksmithFunctionRules.SupportsBlueprintCrafting(function)
                    ? "可制造图纸" : "可进行操作的装备", labelStyle);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 38f, rect.width - 28f, 20f),
            decorationMode
                ? "选择装饰种族后加入队列；每阶消耗位阶×100点对应种族装饰值，并在装备当前位阶-3到当前位阶中随机获得一种风格。"
                : gemProcessingMode
                ? "当前选择：宝石加工    工具阶位必须不低于宝石图纸位阶。"
                : equipmentProcessingMode
                ? $"当前选择：{processingLabel}    工具阶位必须不低于装备阶位。"
                : "选择项目后加入下方加工队列。工具阶位必须不低于装备阶位。",
            smallStyle);

        float queueHeight = Mathf.Clamp(rect.height * 0.30f, 130f, 190f);
        if (decorationMode)
        {
            DrawBlacksmithDecorationRaceSelector(
                new Rect(rect.x + 10f, rect.y + 62f, rect.width - 20f, 34f));
        }
        float itemTop = decorationMode ? rect.y + 104f : rect.y + 68f;
        float bottomMargin = 14f;
        Rect itemRect = new Rect(rect.x + 10f, itemTop, rect.width - 20f,
            rect.height - queueHeight - (itemTop - rect.y) - bottomMargin);
        Rect queueRect = new Rect(rect.x + 10f, itemRect.yMax + 12f, rect.width - 20f, queueHeight);
        DrawBlacksmithOperationItemList(itemRect, function);
        DrawBlacksmithOperationQueue(queueRect, function);
    }

    private void DrawBlacksmithDecorationRaceSelector(Rect rect)
    {
        GUI.Label(new Rect(rect.x, rect.y + 6f, 72f, 22f), "装饰种族", labelStyle);
        DecorationRace[] races = { DecorationRace.Human, DecorationRace.Elf, DecorationRace.Dwarf };
        const float gap = 6f;
        float left = rect.x + 76f;
        float width = (rect.width - 76f - gap * 2f) / 3f;
        for (int index = 0; index < races.Length; index++)
        {
            DecorationRace race = races[index];
            bool selected = selectedBlacksmithDecorationRace == race;
            Rect buttonRect = new Rect(left + index * (width + gap), rect.y, width, 32f);
            GUI.DrawTexture(buttonRect, selected ? navigationActiveTexture : navigationTexture);
            if (selected)
            {
                GUI.DrawTexture(new Rect(buttonRect.x, buttonRect.yMax - 3f,
                    buttonRect.width, 3f), accentTexture);
            }
            GUI.Label(buttonRect, DecorationRegistry.RaceLabel(race), labelStyle);
            if (GUI.Button(buttonRect, GUIContent.none, GUIStyle.none) && !selected)
            {
                selectedBlacksmithDecorationRace = race;
                blacksmithOperationScroll = Vector2.zero;
                blacksmithNotice = null;
            }
        }
    }

    /// <summary>
    /// 附魔界面：上方为“已选装备 + 已选符文”汇总与执行按钮，
    /// 左侧列出背包中仍有空闲符文槽的装备，右侧列出背包中的符文（可多选）。
    /// </summary>
    private void DrawBlacksmithEnchantInterface(Rect rect, BlacksmithFunction function)
    {
        FantasyUITheme.DrawPanel(rect, true);
        const float gap = 10f;
        float queueHeight = Mathf.Clamp(rect.height * 0.22f, 112f, 158f);
        Rect summaryRect = new Rect(rect.x + 10f, rect.y + 10f, rect.width - 20f, 140f);
        float bodyTop = summaryRect.yMax + gap;
        float bodyHeight = Mathf.Max(150f, rect.yMax - bodyTop - queueHeight - gap - 10f);
        float innerWidth = rect.width - 20f;
        float leftWidth = Mathf.Clamp(innerWidth * 0.56f, 250f, innerWidth - 240f);
        Rect equipmentRect = new Rect(rect.x + 10f, bodyTop, leftWidth, bodyHeight);
        Rect runeRect = new Rect(equipmentRect.xMax + gap, bodyTop,
            innerWidth - leftWidth - gap, bodyHeight);
        Rect queueRect = new Rect(rect.x + 10f, equipmentRect.yMax + gap, innerWidth,
            Mathf.Max(96f, rect.yMax - equipmentRect.yMax - gap - 10f));

        DrawBlacksmithEnchantEquipmentList(equipmentRect);
        DrawBlacksmithEnchantRuneList(runeRect);
        DrawBlacksmithOperationQueue(queueRect, function);
        // 最后绘制汇总，悬停预览可以覆盖下方列表。
        DrawBlacksmithEnchantSummary(summaryRect, function);
    }

    private void DrawBlacksmithEnchantSummary(Rect rect, BlacksmithFunction function)
    {
        GUI.DrawTexture(rect, panelLightTexture);
        InventoryItem selectedItem = GetSelectedEnchantEquipment();
        EquipmentItem equipment = selectedItem?.equipment;
        List<GameItem> runes = GetSelectedEnchantRunes();
        int totalMagic = TotalRuneMagic(runes);
        var current = equipment?.ActiveResonances;

        GUI.Label(new Rect(rect.x + 12f, rect.y + 6f, 68f, 22f), "附魔", labelStyle);

        float rowTop = rect.y + 32f;
        GUI.Label(new Rect(rect.x + 12f, rowTop, rect.width * 0.5f - 18f, 20f),
            equipment == null
                ? "装备：请在左侧选择一件装备"
                : $"装备：{equipment.displayName}  /  {equipment.rank}阶  /  " +
                  $"{equipment.QualityLabel}", detailLineStyle);
        GUI.Label(new Rect(rect.x + 12f, rowTop + 22f, rect.width * 0.5f - 18f, 20f),
            equipment == null
                ? string.Empty
                : $"符文槽 {equipment.runeSlotUsed}/{equipment.runeSlotCount}    " +
                  $"魔力 {equipment.magicValue}/{equipment.magicCapacity}    " +
                  $"已镶嵌 {equipment.socketedRunes?.Count ?? 0} 枚", smallStyle);
        GUI.Label(new Rect(rect.x + 12f, rowTop + 44f, rect.width * 0.5f - 18f, 20f),
            equipment == null
                ? string.Empty
                : $"当前共鸣 {current.Count} 组  ·  悬停上方查看加成", smallStyle);

        string runeNames;
        if (runes.Count == 0) runeNames = "符文：请在右侧勾选要镶嵌的符文";
        else
        {
            var names = new List<string>();
            foreach (GameItem rune in runes) names.Add(rune.displayName);
            runeNames = $"符文：{string.Join("、", names)}";
        }
        GUI.Label(new Rect(rect.x + rect.width * 0.5f, rowTop, rect.width * 0.5f - 12f, 20f),
            runeNames, detailLineStyle);
        GUI.Label(new Rect(rect.x + rect.width * 0.5f, rowTop + 22f, rect.width * 0.5f - 12f, 20f),
            $"已选 {runes.Count} 枚    魔力合计 {totalMagic}", smallStyle);

        bool canEnchant = false;
        string reason = equipment == null ? "请先在左侧选择装备" : "请先在右侧勾选符文";
        if (equipment != null)
        {
            canEnchant = RuneSocketSystem.CanSocketRunes(equipment, runes, out reason);
        }
        GUI.Label(new Rect(rect.x + rect.width * 0.5f, rowTop + 44f, rect.width * 0.5f - 12f, 20f),
            canEnchant ? "可以附魔" : reason, detailLineStyle);

        GameItem tool = blacksmithWorkshop?.GetSelectedTool(function, inventory);
        float buttonWidth = 168f;
        Rect buttonRect = new Rect(rect.xMax - buttonWidth - 12f, rect.yMax - 40f, buttonWidth, 32f);
        GUI.Label(new Rect(rect.x + 12f, rect.yMax - 36f, rect.width - buttonWidth - 40f, 20f),
            tool == null ? "未选择工具" : $"工具：{tool.displayName}（{tool.rank}阶）", smallStyle);
        bool previousEnabled = GUI.enabled;
        GUI.enabled = previousEnabled && canEnchant;
        if (GUI.Button(buttonRect, "进行附魔", buttonStyle))
        {
            if (blacksmithWorkshop.TryEnqueue(function, equipment, inventory,
                EquipmentProcessingOption.Enchant, runes, out blacksmithNotice))
            {
                // 符文已在入队时扣除，成功后清空勾选避免重复提交。
                selectedBlacksmithRuneIds.Clear();
            }
        }
        GUI.enabled = previousEnabled;

        Rect preview = new Rect(rect.x + 80f, rect.y + 6f, rect.width - 92f, 22f);
        if (equipment == null)
        {
            GUI.Label(preview, "同名符文的基础属性叠加，共鸣只计一种。", smallStyle);
        }
        else
        {
            var levels = canEnchant
                ? RuneResonanceRules.Evaluate(equipment.socketedRunes, runes)
                : current;
            string status = canEnchant ? "镶嵌后共鸣" : "当前共鸣";
            string conditions = string.Join("  ", levels.ConvertAll(level => level.Condition));
            string summary = levels.Count == 0 ? $"{status}  无" : $"{status}  {conditions}";
            if (detailLineStyle.CalcSize(new GUIContent(summary)).x > preview.width)
                summary = $"{status}  {levels.Count} 组（悬停查看）";
            GUI.Label(preview, summary, detailLineStyle);
            if (levels.Count > 0 && preview.Contains(Event.current.mousePosition))
            {
                var text = new GUIContent(string.Join("\n", levels.ConvertAll(level => level.DisplayText)));
                float width = Mathf.Min(rect.width - 24f, smallStyle.CalcSize(text).x + 30f);
                float height = smallStyle.CalcHeight(text, width - 20f) + 20f;
                Rect panel = new Rect(rect.x + 12f, preview.yMax, width, height);
                FantasyUITheme.DrawPanel(panel, true);
                GUI.Label(new Rect(panel.x + 10f, panel.y + 10f, width - 20f, height - 20f), text, smallStyle);
            }
        }
    }

    private void DrawBlacksmithEnchantEquipmentList(Rect rect)
    {
        GUI.DrawTexture(rect, panelLightTexture);
        List<InventoryItem> equipment = GetBlacksmithEquipmentItems();
        int usable = 0;
        foreach (InventoryItem item in equipment)
        {
            if (item?.equipment != null &&
                item.equipment.runeSlotUsed < item.equipment.runeSlotCount) usable++;
        }
        GUI.Label(new Rect(rect.x + 10f, rect.y + 6f, rect.width - 20f, 22f),
            $"背包装备（可附魔 {usable}/{equipment.Count}）", labelStyle);

        Rect viewport = new Rect(rect.x + 6f, rect.y + 32f, rect.width - 12f, rect.height - 38f);
        if (equipment.Count == 0)
        {
            GUI.Label(new Rect(viewport.x + 4f, viewport.y + 6f, viewport.width - 8f, 20f),
                "背包中没有装备。", smallStyle);
            return;
        }

        const float rowHeight = 46f;
        const float rowGap = 3f;
        float contentHeight = Mathf.Max(viewport.height,
            equipment.Count * (rowHeight + rowGap));
        Rect content = new Rect(0f, 0f, viewport.width - 16f, contentHeight);
        blacksmithEnchantEquipmentScroll = GUI.BeginScrollView(
            viewport, blacksmithEnchantEquipmentScroll, content);
        InventoryItem selectedItem = GetSelectedEnchantEquipment();
        for (int index = 0; index < equipment.Count; index++)
        {
            InventoryItem item = equipment[index];
            EquipmentItem gear = item?.equipment;
            if (gear == null) continue;
            bool hasSlot = gear.runeSlotUsed < gear.runeSlotCount;
            bool isSelected = selectedItem != null && item.id == selectedItem.id;
            Rect row = new Rect(0f, index * (rowHeight + rowGap), content.width, rowHeight);
            GUI.DrawTexture(row, isSelected ? navigationActiveTexture
                : hasSlot ? navigationTexture : panelTexture);
            if (isSelected)
            {
                GUI.DrawTexture(new Rect(row.x, row.yMax - 3f, row.width, 3f), accentTexture);
            }
            GUI.Label(new Rect(row.x + 8f, row.y + 3f, row.width - 16f, 20f),
                $"{gear.displayName}  /  {gear.rank}阶  /  {gear.QualityLabel}", detailLineStyle);
            GUI.Label(new Rect(row.x + 8f, row.y + 22f, row.width - 16f, 20f),
                $"符文槽 {gear.runeSlotUsed}/{gear.runeSlotCount}    魔力 {gear.magicValue}/{gear.magicCapacity}" +
                $"    已镶嵌 {gear.socketedRunes?.Count ?? 0} 枚" +
                (hasSlot ? string.Empty : "    （符文槽已满）"), detailLineStyle);
            if (hasSlot && GUI.Button(row, GUIContent.none, GUIStyle.none))
            {
                selectedBlacksmithEquipmentItemId = item.id;
                blacksmithNotice = null;
            }
        }
        GUI.EndScrollView();
    }

    private void DrawBlacksmithEnchantRuneList(Rect rect)
    {
        GUI.DrawTexture(rect, panelLightTexture);
        List<InventoryItem> runes = GetBlacksmithRuneItems();
        List<GameItem> selected = GetSelectedEnchantRunes();
        GUI.Label(new Rect(rect.x + 10f, rect.y + 6f, rect.width - 20f, 22f),
            $"背包符文（可多选）  已选 {selected.Count}/{runes.Count}", labelStyle);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 28f, rect.width - 20f, 18f),
            $"魔力合计 {TotalRuneMagic(selected)}", smallStyle);

        Rect viewport = new Rect(rect.x + 6f, rect.y + 50f, rect.width - 12f, rect.height - 56f);
        if (runes.Count == 0)
        {
            GUI.Label(new Rect(viewport.x + 4f, viewport.y + 6f, viewport.width - 8f, 20f),
                "背包中没有符文。", smallStyle);
            return;
        }

        const float rowHeight = 40f;
        const float rowGap = 3f;
        float contentHeight = Mathf.Max(viewport.height, runes.Count * (rowHeight + rowGap));
        Rect content = new Rect(0f, 0f, viewport.width - 16f, contentHeight);
        blacksmithRuneScroll = GUI.BeginScrollView(viewport, blacksmithRuneScroll, content);
        for (int index = 0; index < runes.Count; index++)
        {
            InventoryItem runeItem = runes[index];
            GameItem rune = runeItem.item;
            RuneDefinition attributes = rune.runeAttributes;
            bool isSelected = selectedBlacksmithRuneIds.Contains(runeItem.id);
            Rect row = new Rect(0f, index * (rowHeight + rowGap), content.width, rowHeight);
            GUI.DrawTexture(row, isSelected ? navigationActiveTexture : navigationTexture);
            if (isSelected)
            {
                GUI.DrawTexture(new Rect(row.x, row.yMax - 3f, row.width, 3f), accentTexture);
            }
            string name = $"{(isSelected ? "√ " : string.Empty)}{rune.displayName}  魔力{attributes.magic}  ";
            string type = RuneRules.TypeLabel(attributes.runeType);
            string origin = RuneRules.OriginLabel(attributes.origin);
            string tags = $"{type} {attributes.TypeThresholds}  {origin} {attributes.OriginThresholds}";
            Texture2D icon = GetItemIcon(attributes.id);
            bool compact = row.width < 260f;
            float iconSize = compact ? 20f : 36f;
            float inset = icon == null ? 8f : iconSize + 8f;
            if (icon != null)
                GUI.DrawTexture(new Rect(row.x + 3f, row.y + 2f, iconSize, iconSize),
                    icon, ScaleMode.ScaleToFit, true);
            float textWidth = row.width - inset - 8f;
            if (detailLineStyle.CalcSize(new GUIContent(name + tags)).x > textWidth)
                tags = $"{type}·{origin}";
            GUI.Label(new Rect(row.x + inset, row.y + 2f, textWidth, 20f),
                name + tags, detailLineStyle);
            float bonusInset = compact ? 8f : inset;
            GUI.Label(new Rect(row.x + bonusInset, row.y + 20f, row.width - bonusInset - 8f, 18f),
                attributes.BonusText, detailLineStyle);
            if (GUI.Button(row, GUIContent.none, GUIStyle.none))
            {
                if (isSelected) selectedBlacksmithRuneIds.Remove(runeItem.id);
                else selectedBlacksmithRuneIds.Add(runeItem.id);
                blacksmithNotice = null;
            }
        }
        GUI.EndScrollView();
    }

    private void DrawBlacksmithOperationItemList(Rect rect, BlacksmithFunction function)
    {
        GUI.DrawTexture(rect, panelLightTexture);
        bool gemBlueprintMode = function == BlacksmithFunction.Processing &&
            selectedBlacksmithProcessingOption == EquipmentProcessingOption.GemCraft;
        bool equipmentProcessingMode = IsEquipmentProcessingMode(function);
        bool blueprintMode = gemBlueprintMode ||
            (BlacksmithFunctionRules.SupportsBlueprintCrafting(function) && !equipmentProcessingMode);
        var blueprints = new List<EquipmentDefinition>();
        var gemBlueprints = new List<GemDefinition>();
        if (blueprintMode)
        {
            if (gemBlueprintMode)
            {
                foreach (GemDefinition definition in GemRegistry.Definitions)
                {
                    if (blacksmithWorkshop.BlueprintProficiency.IsUnlocked(definition.id))
                        gemBlueprints.Add(definition);
                }
            }
            else
            {
                foreach (EquipmentDefinition definition in EquipmentRegistry.Definitions)
                {
                    if (BlacksmithFunctionRules.CanCraftBlueprint(function, definition) &&
                        blacksmithWorkshop.BlueprintProficiency.IsUnlocked(definition.id))
                    {
                        blueprints.Add(definition);
                    }
                }
            }
        }
        List<InventoryItem> equipmentItems = blueprintMode ? null : GetBlacksmithEquipmentItems();
        if (equipmentProcessingMode)
        {
            equipmentItems.RemoveAll(item =>
                !CanUseSelectedProcessingOption(item?.equipment));
        }
        int itemCount = blueprintMode
            ? (gemBlueprintMode ? gemBlueprints.Count : blueprints.Count)
            : equipmentItems.Count;

        const float gap = 10f;
        if (blueprintMode && !gemBlueprintMode)
        {
            RefreshRelicStock();
            DrawCraftBlessing(new Rect(rect.x + 8f, rect.y + 5f, 246f, 30f));
            if (rect.width > 540f)
                GUI.Label(new Rect(rect.x + 264f, rect.y + 7f, rect.width - 274f, 24f),
                    $"开启后，接下来 {CraftBlessing.UsesPerActivation} 次装备制造评分 +{craftBlessing.ForgeBonus:0.#}", smallStyle);
            rect.yMin += 38f;
        }
        float minCardWidth = blueprintMode ? 268f : 230f;
        // 宝石配方最多四种直接材料，各占一行。
        float blueprintCardHeight = gemBlueprintMode
            ? 272f
            : RelicChoiceHeight + 455f + (settings != null && settings.IsTestScenario ? 122f : 0f);
        float equipmentCardHeight = equipmentProcessingMode ? 222f : 142f;
        Rect viewport = new Rect(rect.x + 4f, rect.y + 4f, rect.width - 8f, rect.height - 8f);
        float availableWidth = Mathf.Max(minCardWidth, viewport.width - 18f);
        int columns = Mathf.Max(1, Mathf.FloorToInt((availableWidth + gap) /
            (minCardWidth + gap)));
        float cardWidth = (availableWidth - gap * (columns - 1)) / columns;
        float cardHeight = blueprintMode ? blueprintCardHeight : equipmentCardHeight;
        int rows = Mathf.Max(1, Mathf.CeilToInt(itemCount / (float)columns));
        float contentHeight = itemCount == 0 ? viewport.height - 8f :
            10f + rows * cardHeight + Mathf.Max(0, rows - 1) * gap + 10f;
        Rect content = new Rect(0f, 0f, availableWidth, Mathf.Max(viewport.height - 8f, contentHeight));
        blacksmithOperationScroll = GUI.BeginScrollView(viewport, blacksmithOperationScroll, content);

        GameItem tool = blacksmithWorkshop.GetSelectedTool(function, inventory);
        if (itemCount == 0)
        {
            GUI.Label(new Rect(14f, 18f, content.width - 28f, 24f),
                blueprintMode ? "没有已学习的图纸；请在城市市场购买图纸并在背包双击学习。" :
                    equipmentProcessingMode
                        ? $"背包中没有可{OptionLabel(selectedBlacksmithProcessingOption)}的装备。"
                        : "背包中没有可操作的装备。", smallStyle);
        }
        else if (blueprintMode)
        {
            if (gemBlueprintMode)
            {
                for (int index = 0; index < gemBlueprints.Count; index++)
                {
                    GemDefinition definition = gemBlueprints[index];
                    int column = index % columns;
                    int row = index / columns;
                    Rect card = new Rect(column * (cardWidth + gap),
                        10f + row * (cardHeight + gap), cardWidth, cardHeight);
                    bool canEnqueue = blacksmithWorkshop.CanEnqueueGemBlueprint(
                        definition, inventory, out int craftableCount, out string reason);
                    DrawBlacksmithGemBlueprintCard(card, definition, canEnqueue,
                        craftableCount, reason);
                }
            }
            else
            {
                for (int index = 0; index < blueprints.Count; index++)
                {
                    EquipmentDefinition definition = blueprints[index];
                    int column = index % columns;
                    int row = index / columns;
                    Rect card = new Rect(column * (cardWidth + gap),
                        10f + row * (cardHeight + gap), cardWidth, cardHeight);
                    int qualityMask = GetBlacksmithMaterialQualityMask(definition.id);
                    bool canEnqueue = blacksmithWorkshop.CanEnqueueBlueprint(
                        function, definition, inventory, qualityMask,
                        out int craftableCount, out string reason);
                    DrawBlacksmithBlueprintCard(card, definition, canEnqueue,
                        craftableCount, reason, function, qualityMask);
                }
            }
        }
        else
        {
            for (int index = 0; index < equipmentItems.Count; index++)
            {
                InventoryItem item = equipmentItems[index];
                if (item?.equipment == null) continue;
                int column = index % columns;
                int row = index / columns;
                Rect card = new Rect(column * (cardWidth + gap),
                    10f + row * (cardHeight + gap), cardWidth, cardHeight);
                bool hasTool = tool != null && tool.rank >= item.equipment.rank;
                bool hasSupplies =
                    selectedBlacksmithProcessingOption != EquipmentProcessingOption.Polish ||
                    EquipmentRefinementRules.HasRequiredSupplies(
                        item.equipment, inventory, out _);
                bool canUse = function == BlacksmithFunction.Decoration
                    ? hasTool
                    : hasTool && hasSupplies;
                if (selectedBlacksmithProcessingOption == EquipmentProcessingOption.Enchant)
                {
                    canUse = hasTool && RuneSocketSystem.CanSocketRunes(
                        item.equipment, GetSelectedEnchantRunes(), out _);
                }
                DrawBlacksmithEquipmentCard(card, item, canUse, function);
            }
        }
        GUI.EndScrollView();
    }

    private void DrawBlacksmithGemBlueprintCard(Rect card, GemDefinition definition,
        bool canEnqueue, int craftableCount, string reason)
    {
        GUI.DrawTexture(card, canEnqueue ? panelTexture : navigationTexture);
        GUI.DrawTexture(new Rect(card.x + 10f, card.y + 8f, 64f, 64f),
            GetItemIcon(definition.id), ScaleMode.ScaleToFit, true);
        GUI.Label(new Rect(card.x + 82f, card.y + 8f, card.width - 92f, 22f),
            definition.displayName, labelStyle);
        GUI.Label(new Rect(card.x + 82f, card.y + 32f, card.width - 92f, 18f),
            $"宝石 / {definition.rank}阶 / 占用凹槽 {definition.SocketCost}", smallStyle);
        float top = 78f;
        foreach (var part in definition.materialRequirements)
        {
            int held = inventory.GetQuantity(part.definitionId);
            DrawGemMaterialLine(new Rect(card.x + 10f, card.y + top, card.width - 20f, 20f),
                part.definitionId, $"{part.label}    {held} / {part.amount}" + (held < part.amount ? "  缺少" : ""));
            top += 21f;
        }
        float seconds = blacksmithWorkshop.GetGemBlueprintDurationSeconds(definition, inventory);
        GUI.Label(new Rect(card.x + 10f, card.y + 164f, card.width - 20f, 20f),
            $"可合成 {craftableCount} 枚    单次 {FormatCraftDuration(seconds)}", smallStyle);
        GUI.Label(new Rect(card.x + 10f, card.y + 186f, card.width - 20f, 20f),
            $"从原石起共 {definition.totalOperations} 次 · 基础 {FormatCraftDuration(definition.totalSeconds)}", smallStyle);
        top = 208f;
        foreach (GemSkillRequirement requirement in definition.skillRequirements)
        {
            if (requirement == null) continue;
            GUI.Label(new Rect(card.x + 10f, card.y + top, card.width - 20f, 18f),
                $"{requirement.displayName} Lv.{requirement.level}", smallStyle);
            top += 18f;
        }
        if (!canEnqueue)
            GUI.Label(new Rect(card.x + 10f, card.yMax - 32f, card.width - 116f, 22f),
                reason, smallStyle);
        bool previousEnabled = GUI.enabled;
        GUI.enabled = previousEnabled && canEnqueue;
        if (GUI.Button(new Rect(card.xMax - 98f, card.yMax - 34f, 88f, 28f),
            "加入队列", buttonStyle))
        {
            blacksmithWorkshop.TryEnqueueGemBlueprint(definition, inventory,
                out blacksmithNotice);
        }
        GUI.enabled = previousEnabled;
    }

    private bool CanUseSelectedProcessingOption(EquipmentItem equipment)
    {
        if (equipment == null) return false;
        // 附魔即符文镶嵌，不消耗强化次数；只要还有空闲符文槽就允许选中，
        // 具体能否附魔由所选符文在汇总栏与按钮上判定。
        if (selectedBlacksmithProcessingOption == EquipmentProcessingOption.Enchant)
        {
            return equipment.runeSlotUsed < equipment.runeSlotCount;
        }
        if (equipment.processingPoints <= 0) return false;
        return selectedBlacksmithProcessingOption != EquipmentProcessingOption.Polish ||
            equipment.quality != EquipmentQuality.Holy;
    }

    private void DrawBlacksmithBlueprintCard(Rect card, EquipmentDefinition definition,
        bool canEnqueue, int craftableCount, string reason, BlacksmithFunction function,
        int qualityMask)
    {
        GUI.DrawTexture(card, canEnqueue ? panelTexture : navigationTexture);
        Texture2D icon = GetEquipmentIcon(definition);
        GUI.DrawTexture(new Rect(card.x + 10f, card.y + 10f, 64f, 64f), icon,
            ScaleMode.StretchToFill, false);
        GUI.Label(new Rect(card.x + 82f, card.y + 10f, card.width - 92f, 22f),
            definition.displayName, labelStyle);
        GUI.Label(new Rect(card.x + 82f, card.y + 36f, card.width - 92f, 20f),
            $"{definition.TypeLabel}  /  {definition.rank}阶  /  品质随机", smallStyle);
        var progress = blacksmithWorkshop.BlueprintProficiency.Collection.ForRank(definition.rank);
        GUI.Label(new Rect(card.x + 82, card.y + 56, card.width - 92, 20),
            $"本阶收藏加分 +{progress.ScoreBonus:0.####}", smallStyle);
        GUI.Label(new Rect(card.x + 10f, card.y + 80f, card.width - 20f, 66f),
            $"材料：{GetDefinitionMaterialSummary(definition, qualityMask)}", materialStyle);
        string countText = craftableCount == int.MaxValue
            ? "无需材料"
            : $"材料足够制造：{craftableCount} 件";
        GUI.Label(new Rect(card.x + 10f, card.y + 146f, card.width - 20f, 20f),
            countText, smallStyle);
        float duration = blacksmithWorkshop.GetBlueprintDurationSeconds(
            function, definition, inventory);
        bool hasSelectedTool = blacksmithWorkshop.GetSelectedTool(function, inventory) != null;
        GUI.Label(new Rect(card.x + 10f, card.y + 166f, card.width - 20f, 20f),
            $"{(hasSelectedTool ? "制作耗时" : "同阶工具耗时")}：{FormatCraftDuration(duration)}",
            smallStyle);
        GUI.Label(new Rect(card.x + 10f, card.y + 188f, card.width - 20f, 20f),
            $"图纸熟练度：{blacksmithWorkshop.GetBlueprintProficiencyText(definition.id)}",
            smallStyle);

        bool preferHighQuality = blacksmithPreferHighQualityMaterials.Contains(definition.id);
        float testDetailsHeight = 0f;
        if (settings != null && settings.IsTestScenario)
        {
            testDetailsHeight = 122f;
            if (blacksmithWorkshop.TryGetBlueprintQualityPreview(
                function, definition, inventory, qualityMask, preferHighQuality,
                out EquipmentCraftQualityPreview preview, out _))
            {
                GUI.Label(new Rect(card.x + 10f, card.y + 210f, card.width - 20f, 18f),
                    $"评分 {preview.totalScore:0.####}    原料 {preview.materialScore:0.##}   专精 {preview.specializationScore:0.##}", smallStyle);
                GUI.Label(new Rect(card.x + 10f, card.y + 230f, card.width - 20f, 18f),
                    $"熟练 {preview.proficiencyScore:0.##}   匠心 {preview.upgradeScore:0.##}   精密 {preview.precisionBonus:0}", smallStyle);
                GUI.Label(new Rect(card.x + 10f, card.y + 250f, card.width - 20f, 18f),
                    $"赐福 {preview.blessingBonus:0.#}   圣遗物 {preview.relicBonus:0.##}   收藏 {preview.collectionBonus:0.####}", smallStyle);
                DrawBlacksmithQualityProbabilityLine(card, preview.probabilities, 0, 3, 270f);
                DrawBlacksmithQualityProbabilityLine(card, preview.probabilities, 3, 6, 290f);
                DrawBlacksmithQualityProbabilityLine(card, preview.probabilities, 6, 9, 310f);
            }
            else
            {
                GUI.Label(new Rect(card.x + 10f, card.y + 210f, card.width - 20f, 18f),
                    "当前条件不足，无法计算评分与概率", smallStyle);
            }
        }

        GUI.Label(new Rect(card.x + 10f, card.y + 210f + testDetailsHeight,
            card.width - 20f, 18f),
            "使用材料品质", smallStyle);
        DrawBlacksmithMaterialQualityButtons(
            new Rect(card.x + 10f, card.y + 230f + testDetailsHeight,
                card.width - 20f, 26f),
            definition.id, qualityMask);

        bool nextPreference = GUI.Toggle(
            new Rect(card.x + 10f, card.y + 260f + testDetailsHeight,
                card.width - 20f, 22f),
            preferHighQuality, "优先使用高品质原材料");
        if (nextPreference != preferHighQuality)
        {
            if (nextPreference) blacksmithPreferHighQualityMaterials.Add(definition.id);
            else blacksmithPreferHighQualityMaterials.Remove(definition.id);
        }
        DrawCraftOptions(new Rect(card.x + 10f, card.y + 284f + testDetailsHeight,
            card.width - 20f, RelicChoiceHeight + 127f), definition.id);
        if (!canEnqueue)
        {
            GUI.Label(new Rect(card.x + 10f, card.yMax - 34f, card.width - 116f, 24f),
                reason, smallStyle);
        }

        bool previousEnabled = GUI.enabled;
        GUI.enabled = previousEnabled && canEnqueue;
        bool clicked = GUI.Button(new Rect(card.xMax - 98f, card.yMax - 38f, 88f, 30f),
            "加入队列", buttonStyle);
        GUI.enabled = previousEnabled;
        if (clicked)
        {
            blacksmithWorkshop.TryEnqueueBlueprint(
                function, definition, inventory, qualityMask,
                blacksmithPreferHighQualityMaterials.Contains(definition.id),
                out blacksmithNotice);
        }
    }

    private void DrawBlacksmithQualityProbabilityLine(Rect card, float[] probabilities,
        int startIndex, int endIndex, float top)
    {
        var values = new List<string>();
        for (int index = startIndex; index < endIndex; index++)
        {
            float probability = probabilities != null && index < probabilities.Length
                ? probabilities[index]
                : 0f;
            values.Add($"{EquipmentQualityRules.Label((EquipmentQuality)index)} {probability:0.###}%");
        }
        GUI.Label(new Rect(card.x + 10f, card.y + top, card.width - 20f, 18f),
            string.Join("  ", values), smallStyle);
    }

    private void DrawBlacksmithEquipmentCard(Rect card, InventoryItem item, bool canUse,
        BlacksmithFunction function)
    {
        EquipmentItem equipment = item.equipment;
        GUI.DrawTexture(card, canUse ? panelTexture : navigationTexture);
        EquipmentDefinition definition = EquipmentRegistry.Find(equipment.definitionId);
        definition ??= new EquipmentDefinition
        {
            id = equipment.definitionId,
            displayName = equipment.displayName,
            category = equipment.category,
            type = equipment.type,
            rank = equipment.rank,
            quality = equipment.quality,
            color = equipment.color
        };
        GUI.DrawTexture(new Rect(card.x + 10f, card.y + 10f, 64f, 64f),
            GetEquipmentIcon(definition), ScaleMode.StretchToFill, false);
        GUI.Label(new Rect(card.x + 82f, card.y + 10f, card.width - 92f, 22f),
            equipment.displayName, labelStyle);
        GUI.Label(new Rect(card.x + 82f, card.y + 36f, card.width - 92f, 20f),
            $"{equipment.category}  /  {equipment.rank}阶 {equipment.QualityLabel}", smallStyle);
        bool equipmentProcessingMode = IsEquipmentProcessingMode(function);
        GUI.Label(new Rect(card.x + 10f, card.y + 82f, card.width - 20f, 20f),
            equipmentProcessingMode
                ? $"强化{equipment.processingPoints}  魔力{equipment.magicValue}/{equipment.magicCapacity}  " +
                  $"镶嵌槽{equipment.GetUsedSocketCount()}/{equipment.socketCount}  " +
                  $"符文槽{equipment.runeSlotUsed}/{equipment.runeSlotCount}"
                : function == BlacksmithFunction.Decoration
                    ? $"当前风格：{equipment.DecorationStyleLabel}    装饰种族：{DecorationRegistry.RaceLabel(selectedBlacksmithDecorationRace)}    " +
                      $"随机{Mathf.Max(EquipmentQualityRules.MinRank, equipment.rank - 3)}~{equipment.rank}阶    消耗{equipment.rank * 100}装饰值"
                    : $"数量：{item.quantity}", smallStyle);
        inventory?.DrawEquipmentProcessingPoints(
            new Rect(card.x + 10f, card.y + 10f, 64f, 64f), equipment);
        if (equipmentProcessingMode)
        {
            float processingDuration = blacksmithWorkshop.GetProcessingDurationSeconds(
                equipment, inventory, selectedBlacksmithProcessingOption);
            GUI.Label(new Rect(card.x + 10f, card.y + 104f, card.width - 20f, 18f),
                $"加工耗时：{FormatCraftDuration(processingDuration)}（制造耗时的1/3）",
                smallStyle);
            if (selectedBlacksmithProcessingOption == EquipmentProcessingOption.Enchant)
            {
                List<GameItem> pending = GetSelectedEnchantRunes();
                GUI.Label(new Rect(card.x + 10f, card.y + 126f, card.width - 20f, 18f),
                    pending.Count == 0
                        ? "待镶嵌：尚未勾选符文"
                        : $"待镶嵌 {pending.Count} 枚  魔力合计 {TotalRuneMagic(pending)}",
                    smallStyle);
            }
            if (selectedBlacksmithProcessingOption == EquipmentProcessingOption.Polish)
            {
                string requirements = EquipmentRefinementRules
                    .FormatRequirements(equipment, inventory).Replace("，", "\n");
                GUI.Label(new Rect(card.x + 10f, card.y + 124f, card.width - 20f, 38f),
                    $"精锻消耗：{requirements}",
                    smallStyle);
            }
            if (!canUse)
            {
                string unavailableReason = "需要更高阶工具";
                if (selectedBlacksmithProcessingOption == EquipmentProcessingOption.Enchant)
                {
                    unavailableReason = RuneSocketSystem.CanSocketRunes(
                        equipment, GetSelectedEnchantRunes(), out string socketReason)
                        ? "需要更高阶工具"
                        : socketReason;
                }
                else if (selectedBlacksmithProcessingOption == EquipmentProcessingOption.Polish &&
                    !EquipmentRefinementRules.HasRequiredSupplies(
                        equipment, inventory, out string supplyReason))
                {
                    unavailableReason = supplyReason;
                }
                GUI.Label(new Rect(card.x + 10f, card.yMax - 34f, card.width - 112f, 24f),
                    unavailableReason, smallStyle);
            }

            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && canUse;
            if (GUI.Button(new Rect(card.xMax - 108f, card.yMax - 38f, 98f, 30f),
                $"进行{EquipmentProcessingRules.Label(selectedBlacksmithProcessingOption)}",
                buttonStyle))
            {
                bool enchantQueued = blacksmithWorkshop.TryEnqueue(function, equipment, inventory,
                    selectedBlacksmithProcessingOption, GetSelectedEnchantRunes(),
                    out blacksmithNotice);
                // 符文已在入队时扣除，成功后清空勾选避免重复提交。
                if (enchantQueued &&
                    selectedBlacksmithProcessingOption == EquipmentProcessingOption.Enchant)
                {
                    selectedBlacksmithRuneIds.Clear();
                }
            }
            GUI.enabled = previousEnabled;
            return;
        }
        if (function == BlacksmithFunction.Decoration)
        {
            if (!canUse)
            {
                GUI.Label(new Rect(card.x + 10f, card.yMax - 32f, card.width - 112f, 22f),
                    "需要更高阶工具", smallStyle);
            }
            else if (GUI.Button(new Rect(card.xMax - 98f, card.yMax - 38f, 88f, 30f),
                "进行装饰", buttonStyle))
            {
                blacksmithWorkshop.TryEnqueueDecoration(equipment, inventory,
                    selectedBlacksmithDecorationRace, out blacksmithNotice);
            }
            return;
        }
        if (!canUse)
        {
            GUI.Label(new Rect(card.x + 10f, card.yMax - 32f, card.width - 112f, 22f),
                "需要更高阶工具", smallStyle);
        }
        else if (GUI.Button(new Rect(card.xMax - 98f, card.yMax - 38f, 88f, 30f),
            "加入队列", buttonStyle))
        {
            blacksmithWorkshop.TryEnqueue(function, equipment, inventory, out blacksmithNotice);
        }
    }

    private void DrawBlacksmithOperationQueue(Rect rect, BlacksmithFunction function)
    {
        GUI.DrawTexture(rect, panelLightTexture);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 8f, rect.width - 20f, 20f), "正在进行", labelStyle);
        IReadOnlyList<BlacksmithJob> jobs = blacksmithWorkshop.GetQueue(function);
        float top = rect.y + 34f;
        if (jobs == null || jobs.Count == 0)
        {
            GUI.Label(new Rect(rect.x + 10f, top, rect.width - 20f, 20f), "队列为空。", smallStyle);
            return;
        }
        for (int index = 0; index < jobs.Count; index++)
        {
            BlacksmithJob job = jobs[index];
            if (job == null) continue;
            Rect row = new Rect(rect.x + 8f, top, rect.width - 16f, 38f);
            GUI.DrawTexture(row, panelTexture);
            string qualityScore = job.IsBlueprintJob && !job.IsGemBlueprintJob
                ? $"  /  评分 {job.QualityScoreLabel}" + (job.options.precise ? " 精密" : "") +
                    (job.blessed ? " 赐福" : "") + (job.options.relic != null ? $" {job.options.relic.displayName}" : "")
                : string.Empty;
            string processingOption = !job.IsBlueprintJob &&
                BlacksmithFunctionRules.SupportsEquipmentProcessing(job.function)
                ? $"  /  {job.ProcessingLabel}{(string.IsNullOrEmpty(job.RuneLabel) ? string.Empty : $"（{job.RuneLabel}）")}"
                : string.Empty;
            GUI.Label(new Rect(row.x + 8f, row.y + 4f, row.width - 228f, 18f),
                $"{job.DisplayName}  /  {job.worker?.displayName ?? "未指定"}{processingOption}{qualityScore}", smallStyle);
            DrawProgressBar(new Rect(row.x + 8f, row.y + 24f, row.width - 174f, 7f), job.Progress);
            GUI.Label(new Rect(row.xMax - 160f, row.y + 12f, 74f, 18f),
                job.ProgressLabel, smallStyle);
            if (GUI.Button(new Rect(row.xMax - 76f, row.y + 5f, 66f, 28f),
                "取消", buttonStyle))
            {
                blacksmithWorkshop.TryCancelJob(function, job.id, inventory,
                    out blacksmithNotice);
                return;
            }
            top += 44f;
            if (top + 38f > rect.yMax) break;
        }
    }

    private void DrawBlacksmithToolPicker(BlacksmithFunction function)
    {
        DrawBlacksmithPickerBackground($"选择{BlacksmithFunctionRules.Label(function)}工具");
        IReadOnlyList<GameItem> tools = blacksmithWorkshop.GetAvailableTools(function, inventory);
        Rect contentRect = FantasyUITheme.GetFullScreenContentRect(
            new Rect(0f, 0f, Screen.width, Screen.height));
        Rect body = new Rect(contentRect.x + contentRect.width * 0.18f,
            contentRect.y + contentRect.height * 0.16f,
            contentRect.width * 0.64f, contentRect.height * 0.64f);
        FantasyUITheme.DrawPanel(body);
        if (PageCloseButton(body))
        {
            CloseBlacksmithPickers();
            return;
        }
        GUI.Label(new Rect(body.x + 18f, body.y + 16f, body.width - 138f, 24f),
            "背包工具（其他物品已过滤）", labelStyle);
        float top = body.y + 52f;
        foreach (GameItem tool in tools)
        {
            Rect row = new Rect(body.x + 14f, top, body.width - 28f, 44f);
            bool selected = blacksmithWorkshop.GetSelectedTool(function, inventory)?.definitionId == tool.definitionId;
            GUI.DrawTexture(row, selected ? navigationActiveTexture : panelTexture);
            FantasyUITheme.DrawSelection(row, selected,
                row.Contains(Event.current.mousePosition));
            GUI.Label(new Rect(row.x + 10f, row.y + 5f, row.width - 180f, 20f),
                $"{tool.displayName}  /  {tool.rank}阶  /  {tool.ToolCapabilityLabel}", smallStyle);
            GUI.Label(new Rect(row.x + 10f, row.y + 25f, row.width - 180f, 16f),
                $"数量：{inventory.GetQuantity(tool.definitionId)}", smallStyle);
            GUI.Label(new Rect(row.xMax - 110f, row.y + 10f, 96f, 24f),
                selected ? "已选择" : string.Empty, smallStyle);
            if (GUI.Button(row, GUIContent.none, GUIStyle.none))
            {
                blacksmithWorkshop.SelectTool(function, tool.definitionId, inventory, out blacksmithNotice);
                CloseBlacksmithPickers();
            }
            top += 50f;
        }
        if (tools.Count == 0)
        {
            GUI.Label(new Rect(body.x + 18f, top, body.width - 36f, 24f),
                "背包中没有该工艺的工具。", smallStyle);
        }

    }

    private readonly List<GameCharacter> blacksmithCandidates = new();

    private List<GameCharacter> AvailableBlacksmithWorkers()
    {
        blacksmithCandidates.Clear();
        if (playerTeams.Base != null)
            foreach (GameCharacter character in playerTeams.Base.Characters.Members)
                if (character?.CanWork == true) blacksmithCandidates.Add(character);
        foreach (GameCharacter character in party.Members)
            if (character?.CanWork == true) blacksmithCandidates.Add(character);
        return blacksmithCandidates;
    }

    private void DrawBlacksmithWorkerPicker(BlacksmithFunction function, int slotIndex)
    {
        DrawBlacksmithPickerBackground($"选择{BlacksmithFunctionRules.Label(function)}工匠");
        Rect contentRect = FantasyUITheme.GetFullScreenContentRect(
            new Rect(0f, 0f, Screen.width, Screen.height));
        Rect body = new Rect(contentRect.x + contentRect.width * 0.18f,
            contentRect.y + contentRect.height * 0.14f,
            contentRect.width * 0.64f, contentRect.height * 0.70f);
        FantasyUITheme.DrawPanel(body);
        if (PageCloseButton(body))
        {
            CloseBlacksmithPickers();
            return;
        }
        GUI.Label(new Rect(body.x + 18f, body.y + 16f, body.width - 138f, 24f),
            "可用工匠（同一工匠可以同时负责多项工艺）", labelStyle);
        var candidates = AvailableBlacksmithWorkers();
        Rect view = new Rect(body.x + 14f, body.y + 54f, body.width - 28f, body.height - 68f);
        if (candidates.Count == 0)
        {
            GUI.Label(view, "基地和当前队伍暂无可用工匠。", labelStyle);
            return;
        }
        Rect content = new Rect(0f, 0f, view.width - 18f, candidates.Count * 60f);
        blacksmithWorkerPickerScroll = GUI.BeginScrollView(view, blacksmithWorkerPickerScroll, content);
        float top = 0f;
        IReadOnlyList<GameCharacter> currentWorkers = blacksmithWorkshop.GetWorkers(function);
        foreach (GameCharacter character in candidates)
        {
            bool current = slotIndex < currentWorkers.Count && currentWorkers[slotIndex] == character;
            Rect row = new Rect(0f, top, content.width, 54f);
            GUI.DrawTexture(row, current ? navigationActiveTexture : panelTexture);
            FantasyUITheme.DrawSelection(row, current,
                row.Contains(Event.current.mousePosition));
            GUI.Label(new Rect(row.x + 10f, row.y + 5f, row.width - 130f, 20f),
                $"{character.displayName}  /  {CharacterProfessionLabel(character)}", smallStyle);
            GUI.Label(new Rect(row.x + 10f, row.y + 25f, row.width - 130f, 16f),
                BuildBlacksmithAssignmentText(character), smallStyle);
            GUI.Label(new Rect(row.xMax - 112f, row.y + 15f, 100f, 24f),
                current ? "当前工匠" : string.Empty, smallStyle);
            if (GUI.Button(row, GUIContent.none, GUIStyle.none))
            {
                if (!current) blacksmithWorkshop.ReplaceWorker(function, slotIndex, character, out blacksmithNotice);
                CloseBlacksmithPickers();
            }
            top += 60f;
        }
        GUI.EndScrollView();
    }

    private void DrawBlacksmithPickerBackground(string title)
    {
        DrawBlacksmithModalBackdrop();
        Rect contentRect = FantasyUITheme.GetFullScreenContentRect(
            new Rect(0f, 0f, Screen.width, Screen.height));
        GUI.DrawTexture(new Rect(contentRect.x, contentRect.y, contentRect.width, 4f), accentTexture);
        GUI.Label(new Rect(contentRect.x + contentRect.width * 0.18f,
                contentRect.y + contentRect.height * 0.08f,
                contentRect.width * 0.64f, 32f),
            title, headingStyle);
    }

    private static void DrawBlacksmithModalBackdrop()
    {
        // 保留铁匠铺总览的轮廓，只压暗背景，突出当前弹窗。
        Rect screenRect = new Rect(0f, 0f, Screen.width, Screen.height);
        GUI.color = new Color(0f, 0f, 0f, 0.58f);
        GUI.DrawTexture(screenRect, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    private void CloseBlacksmithPickers()
    {
        blacksmithToolPickerOpen = false;
        blacksmithWorkerPickerSlot = -1;
    }

    private string GetDefinitionMaterialSummary(EquipmentDefinition definition, int qualityMask)
    {
        if (definition == null || definition.materialRequirements == null ||
            definition.materialRequirements.Count == 0) return "无";
        var values = new List<string>();
        foreach (EquipmentMaterialRequirement material in definition.materialRequirements)
        {
            if (material == null) continue;
            int available = inventory?.GetConsumableQuantity(material.id, qualityMask) ?? 0;
            int amount = blacksmithWorkshop.OptionsFor(definition.id).RequiredAmount(
                blacksmithWorkshop.BlueprintProficiency.GetUpgrades(definition.id), material.amount);
            string color = available < amount ? "#E36A6A" : "#AEB8A6";
            values.Add($"<color={color}>{material.displayName} {available}/{amount}</color>");
        }
        return string.Join("  ", values);
    }

    private int GetBlacksmithMaterialQualityMask(string blueprintId)
    {
        if (string.IsNullOrWhiteSpace(blueprintId)) return ItemQualityRules.AllMask;
        return blacksmithMaterialQualityMasks.TryGetValue(blueprintId, out int mask)
            ? mask
            : ItemQualityRules.AllMask;
    }

    private void DrawBlacksmithMaterialQualityButtons(Rect rect, string blueprintId,
        int qualityMask)
    {
        IReadOnlyList<ItemQuality> qualities = ItemQualityRules.Qualities;
        const float gap = 4f;
        float buttonWidth = (rect.width - gap * (qualities.Count - 1)) / qualities.Count;
        int updatedMask = qualityMask;
        for (int index = 0; index < qualities.Count; index++)
        {
            ItemQuality quality = qualities[index];
            int bit = ItemQualityRules.Bit(quality);
            bool selected = (qualityMask & bit) != 0;
            Rect buttonRect = new Rect(rect.x + index * (buttonWidth + gap), rect.y,
                buttonWidth, rect.height);
            GUI.DrawTexture(buttonRect, selected ? navigationActiveTexture : navigationTexture);
            Color previousColor = GUI.color;
            GUI.color = selected
                ? MaterialQualityColor(quality)
                : new Color(0.38f, 0.38f, 0.38f, 1f);
            GUI.DrawTexture(new Rect(buttonRect.x, buttonRect.yMax - 3f, buttonRect.width, 3f),
                Texture2D.whiteTexture);
            GUI.color = previousColor;
            GUI.Label(buttonRect, ItemQualityRules.Label(quality), mapLabelStyle);
            if (GUI.Button(buttonRect, GUIContent.none, GUIStyle.none)) updatedMask ^= bit;
        }
        if (updatedMask != qualityMask) blacksmithMaterialQualityMasks[blueprintId] = updatedMask;
    }

    private static Color MaterialQualityColor(ItemQuality quality)
    {
        return quality switch
        {
            ItemQuality.Impure => new Color(0.46f, 0.39f, 0.31f),
            ItemQuality.Normal => new Color(0.72f, 0.75f, 0.74f),
            ItemQuality.Fine => new Color(0.30f, 0.72f, 0.38f),
            ItemQuality.Pure => new Color(0.27f, 0.58f, 0.92f),
            ItemQuality.Perfect => new Color(0.96f, 0.73f, 0.20f),
            _ => Color.white
        };
    }

    private static string FormatCraftDuration(float seconds)
    {
        int totalSeconds = Mathf.Max(0, Mathf.CeilToInt(seconds));
        if (totalSeconds < 60) return $"{totalSeconds}秒";
        int minutes = totalSeconds / 60;
        int remainingSeconds = totalSeconds % 60;
        return remainingSeconds == 0
            ? $"{minutes}分钟"
            : $"{minutes}分{remainingSeconds}秒";
    }

    private void DrawBlacksmithWorkspace(Rect rect, BlacksmithFunction function)
    {
        FantasyUITheme.DrawPanel(rect, true);
        float gap = 12f;
        float leftWidth = Mathf.Clamp(rect.width * 0.38f, 280f, 390f);
        Rect workerRect = new Rect(rect.x + 10f, rect.y + 10f, leftWidth, rect.height - 20f);
        Rect queueRect = new Rect(workerRect.xMax + gap, rect.y + 10f,
            rect.xMax - workerRect.xMax - gap - 10f, rect.height - 20f);
        DrawBlacksmithWorkers(workerRect, function);
        DrawBlacksmithQueue(queueRect, function);
    }

    private void DrawBlacksmithWorkers(Rect rect, BlacksmithFunction function)
    {
        GUI.DrawTexture(rect, panelLightTexture);
        GUI.Label(new Rect(rect.x + 12f, rect.y + 8f, rect.width - 24f, 22f),
            $"{BlacksmithFunctionRules.Label(function)}工匠", labelStyle);
        IReadOnlyList<GameItem> availableTools = blacksmithWorkshop?.GetAvailableTools(function, inventory);
        GameItem selectedTool = blacksmithWorkshop?.GetSelectedTool(function, inventory);
        Rect toolRow = new Rect(rect.x + 10f, rect.y + 34f, rect.width - 20f, 30f);
        GUI.DrawTexture(toolRow, panelTexture);
        GUI.Label(new Rect(toolRow.x + 8f, toolRow.y + 6f, toolRow.width - 82f, 19f),
            selectedTool == null
                ? "工具：未选择（请先选择）"
                : $"工具：{selectedTool.displayName}（{selectedTool.rank}阶）",
            smallStyle);
        if (availableTools != null && availableTools.Count > 0)
        {
            if (GUI.Button(new Rect(toolRow.xMax - 66f, toolRow.y + 2f, 28f, 26f), "<", buttonStyle))
            {
                blacksmithWorkshop.CycleSelectedTool(function, inventory, -1, out blacksmithNotice);
            }
            if (GUI.Button(new Rect(toolRow.xMax - 32f, toolRow.y + 2f, 28f, 26f), ">", buttonStyle))
            {
                blacksmithWorkshop.CycleSelectedTool(function, inventory, 1, out blacksmithNotice);
            }
        }
        else
        {
            GUI.Label(new Rect(toolRow.xMax - 150f, toolRow.y + 6f, 140f, 19f), "背包中无可用工具", smallStyle);
        }
        GUI.Label(new Rect(rect.x + 12f, rect.y + 66f, rect.width - 24f, 20f),
            $"已解锁人物栏：{blacksmithWorkshop?.GetUnlockedWorkerSlots(function) ?? 0}/4",
            smallStyle);

        if (blacksmithWorkshop == null || party == null) return;
        IReadOnlyList<GameCharacter> assigned = blacksmithWorkshop.GetWorkers(function);
        int slots = blacksmithWorkshop.GetUnlockedWorkerSlots(function);
        float top = rect.y + 92f;
        for (int index = 0; index < slots; index++)
        {
            Rect row = new Rect(rect.x + 10f, top, rect.width - 20f, 34f);
            GameCharacter worker = index < assigned.Count ? assigned[index] : null;
            GUI.DrawTexture(row, panelTexture);
            GUI.Label(new Rect(row.x + 8f, row.y + 7f, row.width - 86f, 20f),
                worker == null ? $"人物栏 {index + 1}（空闲）" : $"人物栏 {index + 1}：{worker.displayName}",
                smallStyle);
            if (worker != null && GUI.Button(new Rect(row.xMax - 70f, row.y + 3f, 62f, 28f),
                "移除", buttonStyle))
            {
                blacksmithWorkshop.RemoveWorker(function, worker, out blacksmithNotice);
            }
            top += 40f;
        }

        if (slots < BlacksmithWorkshopSystem.MaxWorkers &&
            GUI.Button(new Rect(rect.x + 10f, top, rect.width - 20f, 30f), "解锁人物栏", buttonStyle))
        {
            blacksmithWorkshop.UnlockWorkerSlot(function);
            blacksmithNotice = $"已解锁{BlacksmithFunctionRules.Label(function)}的下一个人物栏。";
        }
        top += slots < BlacksmithWorkshopSystem.MaxWorkers ? 38f : 4f;
        GUI.Label(new Rect(rect.x + 12f, top, rect.width - 24f, 20f), "可指定工匠", smallStyle);
        top += 24f;
        IReadOnlyList<GameCharacter> currentWorkers = blacksmithWorkshop.GetWorkers(function);
        foreach (GameCharacter character in AvailableBlacksmithWorkers())
        {
            if (IsBlacksmithWorkerAssigned(currentWorkers, character)) continue;
            Rect candidate = new Rect(rect.x + 10f, top, rect.width - 20f, 28f);
            if (GUI.Button(candidate,
                $"{character.displayName}  /  {BuildBlacksmithAssignmentText(character)}",
                buttonStyle))
            {
                blacksmithWorkshop.AssignWorker(function, character, out blacksmithNotice);
            }
            top += 32f;
            if (top > rect.yMax - 30f) break;
        }

        if (!string.IsNullOrWhiteSpace(blacksmithNotice))
        {
            GUI.Label(new Rect(rect.x + 12f, rect.yMax - 30f, rect.width - 24f, 24f),
                blacksmithNotice, smallStyle);
        }
    }

    /// <summary>附魔模式下可选用的符文（背包中的所有符文，按背包顺序）。</summary>
    private List<InventoryItem> GetBlacksmithRuneItems()
    {
        var result = new List<InventoryItem>();
        if (inventory == null) return result;
        foreach (InventoryItem item in inventory.GetItems())
        {
            if (item?.item != null && item.item.type == ItemType.Rune &&
                item.item.runeAttributes != null)
            {
                result.Add(item);
            }
        }
        return result;
    }

    /// <summary>当前已勾选的符文，按背包顺序返回；背包中已消失的符文自动取消勾选。</summary>
    private List<GameItem> GetSelectedEnchantRunes()
    {
        var result = new List<GameItem>();
        var alive = new HashSet<string>();
        foreach (InventoryItem item in GetBlacksmithRuneItems())
        {
            if (item?.item == null) continue;
            alive.Add(item.id);
            if (selectedBlacksmithRuneIds.Contains(item.id)) result.Add(item.item);
        }
        selectedBlacksmithRuneIds.RemoveWhere(id => !alive.Contains(id));
        return result;
    }

    private void ResetBlacksmithEnchantSelection()
    {
        selectedBlacksmithRuneIds.Clear();
        selectedBlacksmithEquipmentItemId = null;
        blacksmithRuneScroll = Vector2.zero;
        blacksmithEnchantEquipmentScroll = Vector2.zero;
    }

    /// <summary>附魔界面当前选中的装备；选中项已不在背包时自动退回第一件。</summary>
    private InventoryItem GetSelectedEnchantEquipment()
    {
        List<InventoryItem> equipment = GetBlacksmithEquipmentItems();
        equipment.RemoveAll(item => item?.equipment == null);
        if (equipment.Count == 0)
        {
            selectedBlacksmithEquipmentItemId = null;
            return null;
        }

        foreach (InventoryItem item in equipment)
        {
            if (item.id == selectedBlacksmithEquipmentItemId) return item;
        }
        selectedBlacksmithEquipmentItemId = equipment[0].id;
        return equipment[0];
    }

    private static int TotalRuneMagic(ICollection<GameItem> runes)
    {
        int total = 0;
        if (runes == null) return total;
        foreach (GameItem rune in runes)
        {
            if (rune?.runeAttributes != null) total += Mathf.Max(1, rune.runeAttributes.magic);
        }
        return total;
    }

    private void DrawBlacksmithQueue(Rect rect, BlacksmithFunction function)
    {
        GUI.DrawTexture(rect, panelLightTexture);
        GUI.Label(new Rect(rect.x + 12f, rect.y + 8f, rect.width - 24f, 22f),
            $"{BlacksmithFunctionRules.Label(function)}队列", labelStyle);
        GameItem selectedTool = blacksmithWorkshop?.GetSelectedTool(function, inventory);
        GUI.Label(new Rect(rect.x + 12f, rect.y + 34f, rect.width - 24f, 20f),
            selectedTool == null
                ? "要求：先选择工具，且工具阶位不低于装备阶位"
                : $"要求：工具阶位不低于装备阶位  /  当前选择：{selectedTool.displayName}（{selectedTool.rank}阶）",
            smallStyle);

        float top = rect.y + 62f;
        IReadOnlyList<BlacksmithJob> jobs = blacksmithWorkshop?.GetQueue(function);
        if (jobs != null && jobs.Count > 0)
        {
            for (int index = 0; index < jobs.Count; index++)
            {
                BlacksmithJob job = jobs[index];
                if (job == null) continue;
                Rect row = new Rect(rect.x + 10f, top, rect.width - 20f, 48f);
                GUI.DrawTexture(row, panelTexture);
                GUI.Label(new Rect(row.x + 8f, row.y + 4f, row.width - 16f, 18f),
                    $"{job.equipment.displayName}  /  {job.worker?.displayName ?? "未指定"}" +
                    (string.IsNullOrEmpty(job.RuneLabel) ? string.Empty : $"  /  {job.RuneLabel}"),
                    smallStyle);
                DrawProgressBar(new Rect(row.x + 8f, row.y + 26f, row.width - 110f, 9f), job.Progress);
                GUI.Label(new Rect(row.xMax - 92f, row.y + 21f, 84f, 18f),
                    job.ProgressLabel, smallStyle);
                top += 54f;
                if (top + 48f > rect.yMax - 132f) break;
            }
        }
        else
        {
            GUI.Label(new Rect(rect.x + 12f, top, rect.width - 24f, 22f),
                "队列为空。", smallStyle);
            top += 28f;
        }

        GUI.DrawTexture(new Rect(rect.x + 10f, rect.yMax - 126f, rect.width - 20f, 1f),
            navigationDividerTexture);
        GUI.Label(new Rect(rect.x + 12f, rect.yMax - 118f, rect.width - 24f, 20f),
            "选择背包装备加入队列", labelStyle);
        List<InventoryItem> equipmentItems = GetBlacksmithEquipmentItems();
        if (equipmentItems.Count == 0)
        {
            GUI.Label(new Rect(rect.x + 12f, rect.yMax - 88f, rect.width - 24f, 20f),
                "背包中没有装备。", smallStyle);
            return;
        }

        selectedBlacksmithEquipmentIndex = Mathf.Clamp(selectedBlacksmithEquipmentIndex, 0,
            equipmentItems.Count - 1);
        InventoryItem selectedItem = equipmentItems[selectedBlacksmithEquipmentIndex];
        float selectorTop = rect.yMax - 91f;
        if (GUI.Button(new Rect(rect.x + 12f, selectorTop, 34f, 28f), "<"))
        {
            selectedBlacksmithEquipmentIndex =
                (selectedBlacksmithEquipmentIndex - 1 + equipmentItems.Count) % equipmentItems.Count;
            selectedItem = equipmentItems[selectedBlacksmithEquipmentIndex];
        }
        if (GUI.Button(new Rect(rect.xMax - 46f, selectorTop, 34f, 28f), ">"))
        {
            selectedBlacksmithEquipmentIndex =
                (selectedBlacksmithEquipmentIndex + 1) % equipmentItems.Count;
            selectedItem = equipmentItems[selectedBlacksmithEquipmentIndex];
        }
        GUI.Label(new Rect(rect.x + 54f, selectorTop + 4f, rect.width - 108f, 20f),
            $"{selectedItem.displayName}  /  {selectedItem.equipment.rank}阶{selectedItem.equipment.QualityLabel}",
            smallStyle);
        if (GUI.Button(new Rect(rect.x + 12f, rect.yMax - 54f, rect.width - 24f, 34f),
            $"加入{BlacksmithFunctionRules.Label(function)}队列", buttonStyle))
        {
            blacksmithWorkshop.TryEnqueue(function, selectedItem.equipment, inventory, out blacksmithNotice);
        }
    }

    private List<InventoryItem> GetBlacksmithEquipmentItems()
    {
        var result = new List<InventoryItem>();
        if (inventory == null) return result;
        foreach (InventoryItem item in inventory.GetItems())
        {
            if (item?.equipment != null && item.quantity > 0) result.Add(item);
        }
        return result;
    }

    private static bool IsBlacksmithWorkerAssigned(IReadOnlyList<GameCharacter> workers,
        GameCharacter character)
    {
        if (workers == null || character == null) return false;
        foreach (GameCharacter worker in workers)
        {
            if (worker == character) return true;
        }

        return false;
    }

    private static string BuildBlacksmithWorkerNames(IReadOnlyList<GameCharacter> workers)
    {
        if (workers == null || workers.Count == 0) return "未指定";
        var names = new List<string>();
        foreach (GameCharacter worker in workers)
        {
            if (worker != null && !string.IsNullOrWhiteSpace(worker.displayName))
            {
                names.Add(worker.displayName);
            }
        }

        return names.Count == 0 ? "未指定" : string.Join("、", names);
    }

    private string BuildBlacksmithAssignmentText(GameCharacter character)
    {
        if (blacksmithWorkshop == null || character == null) return "当前未分配工艺";
        List<BlacksmithFunction> functions = blacksmithWorkshop.GetAssignedFunctions(character);
        if (functions.Count == 0) return "当前未分配工艺";
        var labels = new List<string>();
        foreach (BlacksmithFunction function in functions)
        {
            labels.Add(BlacksmithFunctionRules.Label(function));
        }
        return $"正在进行：{string.Join("、", labels)}";
    }

    private void DrawBuildingList(Rect rect)
    {
        FantasyUITheme.DrawPanel(rect, true);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 10f, rect.width - 28f, 24f), "城市建筑", labelStyle);

        float top = rect.y + 46f;
        for (int index = 0; index < BuildingNames.Length; index++)
        {
            Rect row = new Rect(rect.x + 12f, top, rect.width - 24f, 44f);
            if (DrawCatalogSelection(row, BuildingNames[index], activeBuildingIndex == index, true))
            {
                activeBuildingIndex = index;
                if (index == 1) EnterBlacksmith(false);
            }
            top += 50f;
        }
    }

    private void DrawBuildingDetail(Rect rect)
    {
        FantasyUITheme.DrawPanel(rect, true);
        if (activeBuildingIndex < 0 || activeBuildingIndex >= BuildingNames.Length)
        {
            GUI.Label(new Rect(rect.x + 20f, rect.y + 20f, rect.width - 40f, 40f),
                "选择一个建筑查看详情。", labelStyle);
            return;
        }

        GUI.Label(new Rect(rect.x + 20f, rect.y + 16f, rect.width - 40f, 30f),
            BuildingNames[activeBuildingIndex], headingStyle);
        GUI.DrawTexture(new Rect(rect.x + 20f, rect.y + 52f, rect.width - 40f, 1f),
            navigationDividerTexture);
        GUI.Label(new Rect(rect.x + 20f, rect.y + 66f, rect.width - 40f, 40f),
            BuildingDescriptions[activeBuildingIndex], smallStyle);

        if (activeBuildingIndex == 0)
        {
            DrawTavernPanel(rect);
            return;
        }

        if (activeBuildingIndex == 1)
        {
            // The dedicated blacksmith screen is drawn by DrawCityInterface.
            // Avoid drawing the legacy compact panel during the click frame
            // that switches into that screen.
            if (blacksmithInterfaceOpen) return;
            DrawBlacksmithPanel(rect);
            return;
        }

        if (activeBuildingIndex == 2)
        {
            DrawMissionPanel(rect);
            return;
        }

        if (activeBuildingIndex == 5)
        {
            DrawConstructionPanel(rect);
            return;
        }

        if (activeBuildingIndex == 3)
        {
            DrawRecruitmentPanel(rect);
            return;
        }

        if (activeBuildingIndex == 4)
        {
            DrawTradingPanel(rect);
            return;
        }

        GUI.Label(new Rect(rect.x + 20f, rect.y + 126f, rect.width - 40f, 24f),
            "互动功能", labelStyle);
        if (GUI.Button(new Rect(rect.x + 20f, rect.y + 160f, Mathf.Min(200f, rect.width - 40f), 44f),
            "进入", buttonStyle))
        {
            notice = $"{BuildingNames[activeBuildingIndex]}功能尚未开放。";
        }
    }

    private void DrawMissionPanel(Rect rect)
    {
        if (cityInterfaceLocation == null || missionManager == null)
        {
            GUI.Label(new Rect(rect.x + 20f, rect.y + 122f, rect.width - 40f, 24f),
                "当前没有可用任务。", smallStyle);
            return;
        }

        WorldLocation city = cityInterfaceLocation;
        List<MissionInstance> availableMissions = missionManager.GetAvailable(city);
        List<MissionInstance> acceptedMissions = missionManager.GetAccepted(city);
        if (selectedMission != null && !availableMissions.Contains(selectedMission) &&
            !acceptedMissions.Contains(selectedMission))
        {
            selectedMission = null;
        }
        GUI.Label(new Rect(rect.x + 20f, rect.y + 118f, rect.width - 40f, 22f),
            $"本城委托 {LocalCityStrength(city)} 阶  /  每2–3天刷新  /  可接取 {availableMissions.Count}  /  进行中 {acceptedMissions.Count}" +
            $"  /  城市声望 {GetMissionReputation(city)}  /  任务经验 {missionExperience}", smallStyle);

        float listTop = rect.y + 148f;
        float listWidth = Mathf.Max(300f, (rect.width - 52f) * 0.43f);
        Rect listRect = new Rect(rect.x + 20f, listTop, listWidth, rect.yMax - listTop - 20f);
        Rect detailRect = new Rect(listRect.xMax + 12f, listTop,
            rect.xMax - listRect.xMax - 32f, rect.yMax - listTop - 20f);
        DrawMissionList(listRect, availableMissions, acceptedMissions);
        DrawMissionDetail(detailRect);
    }

    private void DrawMissionList(Rect rect, List<MissionInstance> availableMissions,
        List<MissionInstance> acceptedMissions)
    {
        DrawListPanelBackground(rect, missionListBackgroundTexture);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 8f, rect.width - 20f, 20f), "领主大厅任务", labelStyle);
        float viewportTop = rect.y + 34f;
        Rect viewport = new Rect(rect.x + 8f, viewportTop, rect.width - 16f, rect.height - 42f);
        int count = availableMissions.Count + acceptedMissions.Count;
        float rowHeight = 74f;
        Rect content = new Rect(0f, 0f, viewport.width - 16f, Mathf.Max(viewport.height, count * rowHeight));
        missionListScroll = GUI.BeginScrollView(viewport, missionListScroll, content);
        float top = 0f;
        foreach (MissionInstance mission in acceptedMissions)
        {
            DrawMissionListRow(new Rect(0f, top, content.width, rowHeight - 6f), mission, true);
            top += rowHeight;
        }
        foreach (MissionInstance mission in availableMissions)
        {
            DrawMissionListRow(new Rect(0f, top, content.width, rowHeight - 6f), mission, false);
            top += rowHeight;
        }
        GUI.EndScrollView();
    }

    private void DrawMissionListRow(Rect row, MissionInstance mission, bool acceptedMission)
    {
        if (mission == null) return;
        string status = acceptedMission ? "进行中" : "可接取";
        string label = $"[{status}] {mission.title}\n{mission.TypeLabel}  {mission.ProgressLabel}\n奖励：{mission.reward.Summary()}";
        if (DrawCatalogSelection(row, label, selectedMission == mission, true))
        {
            selectedMission = mission;
            missionNotice = null;
        }
    }

    private void DrawMissionDetail(Rect rect)
    {
        FantasyUITheme.DrawPanel(rect, true);
        MissionInstance mission = selectedMission;
        if (mission == null || mission.publisher != cityInterfaceLocation)
        {
            GUI.Label(new Rect(rect.x + 14f, rect.y + 14f, rect.width - 28f, 40f),
                missionNotice ?? "选择一项任务查看详情。", smallStyle);
            return;
        }

        DrawFactionBanner(new Rect(rect.x + 14f, rect.y + 11f, 22f, 30f), LocationFaction(mission.publisher));
        GUI.Label(new Rect(rect.x + 46f, rect.y + 10f, rect.width - 60f, 32f), mission.title, headingStyle);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 48f, rect.width - 28f, 20f),
            $"类型：{mission.TypeLabel}  /  阶位：{mission.rank}  /  截止：第{mission.expiresDay}天", smallStyle);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 74f, rect.width - 28f, 48f),
            mission.RequirementLabel, smallStyle);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 126f, rect.width - 28f, 40f),
            $"结算：{(mission.settlementMode == MissionSettlementMode.Proportional ? "按比例完成" : "必须全部完成")}\n" +
            $"当前：{mission.ProgressLabel}", labelStyle);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 174f, rect.width - 28f, 46f),
            $"任务奖励：{mission.reward.Summary()}", labelStyle);

        float buttonTop = rect.yMax - 132f;
        bool acceptedMission = missionManager.IsAccepted(mission);
        if (mission.state == MissionState.Available)
        {
            if (GUI.Button(new Rect(rect.x + 14f, buttonTop, 150f, 38f), "接受任务", buttonStyle))
            {
                missionNotice = missionManager.Accept(mission)
                    ? "已接受任务。"
                    : "任务栏已满：最多同时持有8项任务，同一城市最多4项。";
            }
        }
        else if (acceptedMission)
        {
            if (mission.project != null && mission.state == MissionState.Accepted)
            {
                if (GUI.Button(new Rect(rect.x + 14f, buttonTop, 190f, 38f), "交付建材并领取奖励", buttonStyle))
                {
                    DeliverProject(mission);
                    return;
                }
            }
            if (mission.IsDelivery)
            {
                if (GUI.Button(new Rect(rect.x + 14f, buttonTop, 180f, 38f), "提交背包中符合装备", buttonStyle))
                {
                    missionNotice = SubmitFirstMatchingEquipment(mission);
                }
            }

            if (missionManager.CanSettle(mission) &&
                GUI.Button(new Rect(rect.x + 204f, buttonTop, 116f, 38f), "领取奖励", buttonStyle))
            {
                if (missionManager.TrySettle(mission, out MissionReward reward, out string message))
                {
                    campaign?.Deliver(mission.rank, mission.CompletionRatio);
                    ApplyMissionReward(reward);
                    missionNotice = $"任务完成，获得：{reward.Summary()}";
                    selectedMission = null;
                }
                else missionNotice = message;
            }

            if (GUI.Button(new Rect(rect.x + 14f, buttonTop + 46f, 116f, 34f), "放弃任务", buttonStyle))
            {
                if (missionManager.Abandon(mission, out MissionReward penalty))
                {
                    if (penalty != null && penalty.gold > 0) gold = Mathf.Max(0, gold - penalty.gold);
                    missionNotice = "任务已放弃。";
                    selectedMission = null;
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(missionNotice))
        {
            GUI.Label(new Rect(rect.x + 14f, rect.yMax - 42f, rect.width - 28f, 36f), missionNotice, smallStyle);
        }
    }

    private string SubmitFirstMatchingEquipment(MissionInstance mission)
    {
        if (TeamBag == null) return "背包不可用。";
        int submitted = 0;
        foreach (InventoryItem item in TeamBag.GetItems())
        {
            if (item?.equipment == null || item.quantity <= 0) continue;
            EquipmentItem equipment = item.equipment;
            if (equipment.type != mission.equipmentType || equipment.rank != mission.requestedRank ||
                equipment.quality < mission.minimumQuality) continue;
            if (!string.IsNullOrWhiteSpace(mission.equipmentCategory) &&
                equipment.category != mission.equipmentCategory) continue;

            int remaining = Mathf.Max(0, mission.requestedQuantity - mission.submittedQuantity);
            int quantity = Mathf.Min(item.quantity, remaining);
            if (quantity <= 0) break;
            if (missionManager.SubmitEquipment(mission, equipment, quantity, TeamBag, out string message))
            {
                submitted += quantity;
                if (mission.submittedQuantity >= mission.requestedQuantity) break;
            }
        }
        return submitted > 0
            ? $"已提交 {submitted} 件符合要求的装备。{mission.ProgressLabel}"
            : "背包中没有符合任务要求的装备。";
    }

    private void ApplyMissionReward(MissionReward reward)
    {
        if (reward == null) return;
        gold += Mathf.Max(0, reward.gold);
        if (cityInterfaceLocation != null)
        {
            cityMissionReputation[cityInterfaceLocation] = GetMissionReputation(cityInterfaceLocation) +
                Mathf.Max(0, reward.reputation);
        }
        missionExperience += Mathf.Max(0, reward.experience);
    }

    private int GetMissionReputation(WorldLocation city)
    {
        return city != null && cityMissionReputation.TryGetValue(city, out int value) ? value : 0;
    }

    private TavernRecruitmentSystem GetTavernSystem(WorldLocation location)
    {
        if (!tavernSystems.TryGetValue(location, out TavernRecruitmentSystem system))
        {
            system = new TavernRecruitmentSystem(location.race);
            tavernSystems[location] = system;
        }

        return system;
    }

    private void DrawTavernPanel(Rect rect)
    {
        if (cityInterfaceLocation == null)
        {
            GUI.Label(new Rect(rect.x + 20f, rect.y + 122f, rect.width - 40f, 24f),
                "当前不在城市中。", smallStyle);
            return;
        }

        WorldLocation location = cityInterfaceLocation;
        TavernRecruitmentSystem tavern = GetTavernSystem(location);

        GUI.Label(new Rect(rect.x + 20f, rect.y + 118f, rect.width - 40f, 24f),
            "酒馆招募（英雄负责战斗，工匠负责生产）", labelStyle);
        GUI.Label(new Rect(rect.x + 20f, rect.y + 140f, rect.width - 40f, 20f),
            $"金币：{gold}    种族：{location.RaceLabel}", smallStyle);

        if (GUI.Button(new Rect(rect.xMax - 160f, rect.y + 116f, 130f, 30f), "刷新候选", buttonStyle))
        {
            tavern.Refresh();
            selectedTavernRecruitIndex = -1;
            tavernNotice = "酒馆来了一批新的冒险者。";
        }

        if (GUI.Button(new Rect(rect.xMax - 160f, rect.y + 158f, 130f, 32f), "打听消息", buttonStyle))
        {
            selectedTavernRecruitIndex = -1;
            tavernNotice = "付费打听消息暂未开放，未扣除金币。";
        }
        float switchTop = rect.y + 162f;
        Rect heroButton = new Rect(rect.x + 20f, switchTop, 120f, 30f);
        Rect craftsmanButton = new Rect(heroButton.xMax + 8f, switchTop, 120f, 30f);
        if (DrawCatalogSelection(heroButton,
                $"英雄（{CountRecruits(tavern, CharacterRole.Hero)}）", tavernFilter == CharacterRole.Hero))
        {
            if (tavernFilter != CharacterRole.Hero)
            {
                tavernFilter = CharacterRole.Hero;
                selectedTavernRecruitIndex = -1;
            }
        }
        if (DrawCatalogSelection(craftsmanButton,
                $"工匠（{CountRecruits(tavern, CharacterRole.Craftsman)}）", tavernFilter == CharacterRole.Craftsman))
        {
            if (tavernFilter != CharacterRole.Craftsman)
            {
                tavernFilter = CharacterRole.Craftsman;
                selectedTavernRecruitIndex = -1;
            }
        }

        List<TavernRecruit> candidates = FilterRecruits(tavern, tavernFilter);
        float listWidth = Mathf.Max(300f, (rect.width - 52f) * 0.42f);
        float contentTop = switchTop + 40f;
        Rect listRect = new Rect(rect.x + 20f, contentTop, listWidth, rect.yMax - contentTop - 20f);
        Rect detailRect = new Rect(listRect.xMax + 12f, contentTop,
            rect.xMax - listRect.xMax - 32f, rect.yMax - contentTop - 20f);

        DrawTavernList(listRect, candidates);
        DrawTavernDetail(detailRect, tavern, candidates);
    }

    private static int CountRecruits(TavernRecruitmentSystem tavern, CharacterRole kind)
    {
        int count = 0;
        if (tavern == null) return 0;
        foreach (TavernRecruit recruit in tavern.Recruits)
        {
            if (recruit != null && recruit.kind == kind) count++;
        }

        return count;
    }

    private static List<TavernRecruit> FilterRecruits(TavernRecruitmentSystem tavern, CharacterRole kind)
    {
        var list = new List<TavernRecruit>();
        if (tavern == null) return list;
        foreach (TavernRecruit recruit in tavern.Recruits)
        {
            if (recruit != null && recruit.kind == kind) list.Add(recruit);
        }

        return list;
    }

    private void DrawTavernList(Rect rect, List<TavernRecruit> candidates)
    {
        FantasyUITheme.DrawPanel(rect, true);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 6f, rect.width - 20f, 20f), "候选冒险者", labelStyle);

        if (candidates.Count == 0)
        {
            GUI.Label(new Rect(rect.x + 14f, rect.y + 44f, rect.width - 28f, 40f),
                "当前分类暂无候选人，点击右上角“刷新候选”。", smallStyle);
            return;
        }

        float rowHeight = 80f;
        float contentHeight = candidates.Count * rowHeight + 12f;
        Rect scrollRect = new Rect(rect.x + 8f, rect.y + 32f, rect.width - 16f, rect.height - 42f);
        Rect content = new Rect(0f, 0f, scrollRect.width - 14f, contentHeight);
        tavernListScroll = GUI.BeginScrollView(scrollRect, tavernListScroll, content);

        for (int index = 0; index < candidates.Count; index++)
        {
            TavernRecruit recruit = candidates[index];
            GameCharacter character = recruit.character;
            if (character == null) continue;
            Rect row = new Rect(0f, index * rowHeight, content.width, rowHeight - 4f);
            string label = $"[{recruit.TypeLabel}] {character.displayName}    {character.RaceLabel}\n" +
                           $"{CharacterProfessionLabel(character)}  ·  {character.skills.Count} 项技能\n" +
                           $"招募费用：{recruit.cost} 金币";
            if (DrawCatalogSelection(row, label, selectedTavernRecruitIndex == index, true))
            {
                selectedTavernRecruitIndex = index;
                tavernDetailScroll = Vector2.zero;
                tavernNotice = null;
            }
        }

        GUI.EndScrollView();
    }

    private void DrawTavernDetail(Rect rect, TavernRecruitmentSystem tavern, List<TavernRecruit> candidates)
    {
        FantasyUITheme.DrawPanel(rect, true);
        if (selectedTavernRecruitIndex < 0 || selectedTavernRecruitIndex >= candidates.Count)
        {
            GUI.Label(new Rect(rect.x + 14f, rect.y + 14f, rect.width - 28f, 72f),
                tavernNotice ?? "选择左侧候选人查看详细情报与技能。", smallStyle);
            return;
        }

        TavernRecruit recruit = candidates[selectedTavernRecruitIndex];
        GameCharacter character = recruit.character;
        if (character == null) return;

        GUI.Label(new Rect(rect.x + 14f, rect.y + 10f, rect.width - 28f, 30f),
            $"{character.displayName}（{recruit.TypeLabel}）", headingStyle);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 44f, rect.width - 28f, 20f),
            CharacterProfessionLabel(character), smallStyle);

        Rect body = new Rect(rect.x + 14f, rect.y + 70f, rect.width - 28f,
            Mathf.Max(1f, rect.height - 140f));
        bool craftsman = character.HasProductionProfession;
        float skillsTop = craftsman ? 52f : 188f;
        float contentHeight = skillsTop + CharacterSkillsHeight(character);
        Rect content = new Rect(0f, 0f, body.width - 18f, contentHeight);
        tavernDetailScroll = GUI.BeginScrollView(body, tavernDetailScroll, content);
        GUI.Label(new Rect(0f, 0f, content.width, 22f), CharacterSummary(character), smallStyle);
        if (craftsman)
        {
            GUI.Label(new Rect(0f, 24f, content.width, 22f), ProductionProgressLabel(character), smallStyle);
        }
        else
        {
            string[] combatValues =
            {
                $"生命力：{character.maxHealth}", $"士气：{character.maxMorale}",
                $"攻击力：{character.attackPower}", $"魔攻力：{character.magicPower}",
                $"物防：{character.physicalDefense}", $"魔防：{character.magicDefense}",
                $"护盾：{character.shield}", $"速度：{character.speed}",
                $"位置：{character.PositionLabel}", $"攻击距离：{character.attackRange}",
                $"最大回复率：{character.maxRecoveryRate}%", $"暴击率：{character.criticalChance}%",
                $"暴击伤害：{character.criticalDamage}%"
            };
            DrawCatalogValues(new Rect(0f, 24f, content.width, 160f), combatValues, 2);
        }
        DrawCharacterSkills(character, skillsTop, content.width);
        GUI.EndScrollView();

        Rect recruitButton = new Rect(rect.x + 14f, rect.yMax - 56f, 170f, 40f);
        PlayerTeam destination = playerTeams.RecruitTarget(activeTeam, recruit.character.Role);
        string recruitLabel = destination == null ? "请先设立基地" : $"招至{destination.Name}（{recruit.cost} 金币）";
        if (GUI.Button(recruitButton, recruitLabel, buttonStyle))
        {
            if (gold < recruit.cost)
            {
                tavernNotice = "金币不足，无法招募。";
            }
            else if (destination == null)
            {
                tavernNotice = "请先设立基地，再招募成员。";
            }
            else
            {
                if (!tavern.Recruit(recruit)) return;
                gold -= recruit.cost;
                if (!settings.IsTestScenario) recruit.character.LearnProfessionSkills();
                PlayerTeam target = playerTeams.Recruit(activeTeam, recruit.character);
                tavernNotice = $"已招募 {recruit.character.displayName}（{recruit.TypeLabel}），加入{target.Name}。";
                selectedTavernRecruitIndex = -1;
            }
        }

        if (!string.IsNullOrEmpty(tavernNotice))
        {
            GUI.Label(new Rect(recruitButton.xMax + 14f, rect.yMax - 52f,
                rect.xMax - recruitButton.xMax - 28f, 44f), tavernNotice, smallStyle);
        }
    }

    private void DrawTradingPanel(Rect rect)
    {
        if (cityInterfaceLocation == null)
        {
            GUI.Label(new Rect(rect.x + 20f, rect.y + 122f, rect.width - 40f, 24f),
                "当前不在城市中。", smallStyle);
            return;
        }

        WorldLocation location = cityInterfaceLocation;
        RefreshCityMarket(location);

        GUI.Label(new Rect(rect.x + 20f, rect.y + 118f, rect.width - 40f, 24f),
            "交易区（每日刷新，繁荣度越高商品越多越高级）", labelStyle);
        GUI.Label(new Rect(rect.x + 20f, rect.y + 140f, rect.width - 40f, 20f),
            $"金币：{gold}    繁荣度：{location.prosperity}（城市 Lv.{GetCityLevel(location)}）", smallStyle);

        // 左右双栏：左为玩家背包，右为市场货架
        float halfWidth = Mathf.Max(220f, (rect.width - 52f) * 0.5f);
        Rect inventoryRect = new Rect(rect.x + 20f, rect.y + 168f, halfWidth, rect.height - 190f);
        Rect marketRect = new Rect(inventoryRect.xMax + 12f, rect.y + 168f,
            rect.xMax - inventoryRect.xMax - 32f, rect.height - 190f);

        DrawTradingInventory(inventoryRect);
        DrawTradingMarket(marketRect);
    }

    private void DrawTradingInventory(Rect rect)
    {
        FantasyUITheme.DrawPanel(rect, true);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 6f, rect.width - 20f, 20f), "我的背包", labelStyle);

        float slotSize = Mathf.Floor(Mathf.Min(48f,
            (rect.width - 24f) / InventorySystem.Columns,
            (rect.height - 200f) / InventorySystem.Rows));
        float gridWidth = slotSize * InventorySystem.Columns;
        float gridHeight = slotSize * InventorySystem.Rows;
        float gridLeft = rect.x + (rect.width - gridWidth) * 0.5f;
        float gridTop = rect.y + 34f;
        GUI.DrawTexture(new Rect(gridLeft - 5f, gridTop - 5f, gridWidth + 7f, gridHeight + 7f),
            TeamBag == null ? null : TeamBag.GridTexture);

        Event current = Event.current;
        for (int row = 0; row < InventorySystem.Rows; row++)
        {
            for (int column = 0; column < InventorySystem.Columns; column++)
            {
                int slot = row * InventorySystem.Columns + column;
                Rect slotRect = new Rect(
                    gridLeft + column * slotSize,
                    gridTop + row * slotSize,
                    slotSize - 3f,
                    slotSize - 3f);
                bool selected = selectedInventoryItemIndex == slot;
                bool hovered = slotRect.Contains(current.mousePosition);
                if (TeamBag != null)
                {
                    GUI.DrawTexture(new Rect(slotRect.x - 2f, slotRect.y - 2f,
                        slotRect.width + 4f, slotRect.height + 4f), TeamBag.SlotBorderTexture);
                    GUI.DrawTexture(slotRect,
                        selected || hovered ? TeamBag.SlotHoverTexture : TeamBag.SlotTexture);

                    InventoryItem item = TeamBag.GetSlot(TeamBag.CurrentPage, slot);
                    if (item != null)
                    {
                        DrawTradingSlotItem(slotRect, item);
                    }
                }

                if (current.type == EventType.MouseDown && current.button == 0 &&
                    slotRect.Contains(current.mousePosition))
                {
                    selectedInventoryItemIndex = slot;
                    tradingNotice = null;
                    current.Use();
                }
            }
        }

        // 翻页
        Rect previous = new Rect(rect.x + 10f, gridTop + gridHeight + 12f, 90f, 26f);
        Rect next = new Rect(rect.xMax - 100f, gridTop + gridHeight + 12f, 90f, 26f);
        if (GUI.Button(previous, "< 上一页", buttonStyle) && TeamBag != null)
        {
            TeamBag.ChangePage(-1);
        }
        if (GUI.Button(next, "下一页 >", buttonStyle) && TeamBag != null)
        {
            TeamBag.ChangePage(1);
        }
        if (TeamBag != null)
        {
            GUI.Label(new Rect(rect.x + (rect.width - 120f) * 0.5f, gridTop + gridHeight + 12f, 120f, 26f),
                $"PAGE {TeamBag.CurrentPage + 1} / {TeamBag.PageCount}", smallStyle);
        }

        float bottomTop = gridTop + gridHeight + 12f;
        GUI.DrawTexture(new Rect(rect.x + 10f, bottomTop - 8f, rect.width - 20f, 1f),
            navigationDividerTexture);
        InventoryItem selectedItem = TeamBag == null || selectedInventoryItemIndex < 0
            ? null
            : TeamBag.GetSlot(TeamBag.CurrentPage, selectedInventoryItemIndex);
        if (selectedItem != null)
        {
            int sellPrice = CalculateSellPrice(selectedItem);
            // 详情内容会随属性、符文、共鸣行数变化，放进滚动视图避免超出面板底部被遮住。
            var detailLines = new List<string>();
            if (selectedItem.equipment != null)
            {
                EquipmentItem equipment = selectedItem.equipment;
                EquipmentDefinition equipmentDef = EquipmentRegistry.Find(equipment.definitionId);
                string equipmentTypeLabel = equipmentDef?.TypeLabel ??
                    (!string.IsNullOrWhiteSpace(equipment.category) ? equipment.category : "装备");
                detailLines.Add($"类型：{equipmentTypeLabel}    位阶：Lv.{equipment.rank}");
                detailLines.Add($"品质：{equipment.QualityLabel}    价值：{equipment.value}");
                foreach (string stat in equipment.CombatStats.FormatParts())
                {
                    detailLines.Add(stat);
                }
                detailLines.Add(string.Empty);
                detailLines.Add($"属性倍率：{equipment.AttributeMultiplier * 100f:0}%    破损率：{equipment.BreakageRate * 100f:0.##}%");
                detailLines.Add($"剩余加工次数：{equipment.processingPoints}");
                detailLines.Add($"镶嵌槽：{equipment.GetUsedSocketCount()}/{equipment.socketCount}" +
                    $"    魔力：{equipment.magicValue}/{equipment.magicCapacity}");
                detailLines.Add($"符文槽：{equipment.runeSlotUsed}/{equipment.runeSlotCount}");
                // 已镶嵌符文紧跟“符文槽”逐行显示，随后共鸣，最后装饰。
                InventorySystem.AddRuneLines(detailLines, equipment);
                InventorySystem.AddResonanceLines(detailLines, equipment);
                detailLines.Add($"装饰：{equipment.DecorationStyleLabel}");
            }
            else if (CraftRelic.Find(selectedItem.item?.definitionId) is CraftRelic relic)
            {
                detailLines.Add($"特殊道具 · {relic.Label}");
                detailLines.Add(relic.Effect);
                detailLines.Add($"单件价值 {relic.Value}    数量 {selectedItem.quantity}");
            }
            else if (selectedItem.item != null)
            {
                GameItem item = selectedItem.item;
                detailLines.Add($"材质：{item.TypeLabel}    位阶：Lv.{item.rank}");
                if (item.type == ItemType.RawGem) detailLines.Add(RawGemRules.AttributeText(item));
                if (item.type == ItemType.Gem) detailLines.Add(item.gemAttributes?.Format());
                item.runeAttributes?.AppendTooltipLines(detailLines);
                string grade = item.type == ItemType.RawGem ? "" : $"品质：{item.QualityLabel}    ";
                detailLines.Add($"{grade}价值：{item.value}    数量：{selectedItem.quantity}");
                if (item.IsTool) detailLines.Add($"用途：{item.ToolCapabilityLabel}");
            }
            detailLines.Add($"可售：{sellPrice} 金币");

            float detailTop = bottomTop + 2f;
            float viewportHeight = Mathf.Max(60f, rect.yMax - detailTop - 4f);
            float contentHeight = 26f + detailLines.Count * 20f + 44f;
            Rect viewport = new Rect(rect.x + 2f, detailTop, rect.width - 4f, viewportHeight);
            float detailWidth = viewport.width - 16f;
            foreach (string line in detailLines)
                detailWidth = Mathf.Max(detailWidth, detailLineStyle.CalcSize(new GUIContent(line)).x + 20f);
            Rect content = new Rect(0f, 0f, detailWidth, Mathf.Max(viewportHeight, contentHeight));
            cityInventoryDetailScroll = GUI.BeginScrollView(
                viewport, cityInventoryDetailScroll, content);
            GUI.Label(new Rect(10f, 0f, content.width - 4f, 22f),
                selectedItem.displayName, labelStyle);
            float lineTop = 26f;
            foreach (string detailLine in detailLines)
            {
                if (detailLine.Length > 0)
                {
                    // 逐条单行显示：开启换行会被固定行高裁掉后半段（如符文的“魔力/加成”）。
                    GUI.Label(new Rect(10f, lineTop, content.width - 4f, 20f),
                        detailLine, detailLineStyle);
                }
                lineTop += 20f;
            }
            lineTop += 4f;
            if (GUI.Button(new Rect(10f, lineTop, Mathf.Min(160f, content.width - 4f), 34f),
                "出售", buttonStyle))
            {
                SellInventoryItem(selectedItem);
            }
            GUI.EndScrollView();
        }
        else
        {
            GUI.Label(new Rect(rect.x + 12f, bottomTop + 2f, rect.width - 24f, 40f),
                "选择一件背包物品出售。", smallStyle);
        }
    }

    private void DrawTradingItemIcon(Rect rect, string itemId, string displayName,
        Color color, bool showPrice = false)
    {
        Rect area = new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f,
            Mathf.Max(1f, rect.height - (showPrice ? 20f : 4f)));
        if (TeamBag?.TryDrawItemIcon(area, itemId) == true) return;

        Color oldColor = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(new Rect(rect.x + 7f, rect.y + 6f, rect.width - 14f, rect.height - 14f),
            TeamBag == null ? null : TeamBag.ItemTexture);
        GUI.color = oldColor;
        GUI.Label(new Rect(rect.x + 4f, rect.y + 3f, rect.width - 8f, rect.height - 6f),
            displayName.Substring(0, Mathf.Min(3, displayName.Length)).ToUpperInvariant(), smallStyle);
    }

    private void DrawTradingSlotItem(Rect rect, InventoryItem item)
    {
        DrawTradingItemIcon(rect, item.item?.definitionId, item.displayName, item.color);
        if (item.quantity > 1)
        {
            GUI.Label(new Rect(rect.xMax - 30f, rect.yMax - 21f, 26f, 18f),
                item.quantity.ToString(), smallStyle);
        }
        TeamBag?.DrawMaterialQualityFrame(rect, item);
        if (item.equipment != null)
        {
            TeamBag?.DrawEquipmentProcessingPoints(rect, item.equipment);
        }
    }

    private void DrawTradingMarket(Rect rect)
    {
        FantasyUITheme.DrawPanel(rect, true);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 6f, rect.width - 20f, 20f), "市场货架", labelStyle);

        List<MarketGood> goods = cityInterfaceLocation == null
            ? new List<MarketGood>()
            : cityInterfaceLocation.marketGoods;
        // 高等级城市的货架加上图纸和卷轴可能超过一页。
        int pageCount = Mathf.Max(1, (goods.Count + InventorySystem.SlotsPerPage - 1) / InventorySystem.SlotsPerPage);
        marketPage = Mathf.Clamp(marketPage, 0, pageCount - 1);
        if (pageCount > 1)
        {
            GUI.Label(new Rect(rect.xMax - 174f, rect.y + 6f, 56f, 20f),
                $"{marketPage + 1} / {pageCount}", smallStyle);
            if (GUI.Button(new Rect(rect.xMax - 118f, rect.y + 3f, 52f, 24f), "上页", mapInfoButtonStyle))
            {
                marketPage = (marketPage + pageCount - 1) % pageCount;
                selectedTradingGoodIndex = -1;
            }
            if (GUI.Button(new Rect(rect.xMax - 62f, rect.y + 3f, 52f, 24f), "下页", mapInfoButtonStyle))
            {
                marketPage = (marketPage + 1) % pageCount;
                selectedTradingGoodIndex = -1;
            }
        }
        float slotSize = Mathf.Floor(Mathf.Min(48f,
            (rect.width - 24f) / InventorySystem.Columns,
            (rect.height - 200f) / InventorySystem.Rows));
        float gridWidth = slotSize * InventorySystem.Columns;
        float gridHeight = slotSize * InventorySystem.Rows;
        float gridLeft = rect.x + (rect.width - gridWidth) * 0.5f;
        float gridTop = rect.y + 34f;
        GUI.DrawTexture(new Rect(gridLeft - 5f, gridTop - 5f, gridWidth + 7f, gridHeight + 7f),
            TeamBag == null ? null : TeamBag.GridTexture);

        Event current = Event.current;
        for (int slot = 0; slot < InventorySystem.Columns * InventorySystem.Rows; slot++)
        {
            int column = slot % InventorySystem.Columns;
            int row = slot / InventorySystem.Columns;
            Rect slotRect = new Rect(
                gridLeft + column * slotSize,
                gridTop + row * slotSize,
                slotSize - 3f,
                slotSize - 3f);
            int index = marketPage * InventorySystem.SlotsPerPage + slot;
            bool selected = selectedTradingGoodIndex == index;
            bool hovered = slotRect.Contains(current.mousePosition);
            if (TeamBag != null)
            {
                GUI.DrawTexture(new Rect(slotRect.x - 2f, slotRect.y - 2f,
                    slotRect.width + 4f, slotRect.height + 4f), TeamBag.SlotBorderTexture);
                GUI.DrawTexture(slotRect,
                    selected || hovered ? TeamBag.SlotHoverTexture : TeamBag.SlotTexture);
            }

            if (index < goods.Count)
            {
                MarketGood good = goods[index];
                Color color = good.isEquipment
                    ? new Color(0.80f, 0.70f, 0.45f)
                    : new Color(0.58f, 0.64f, 0.72f);
                DrawTradingItemIcon(slotRect, good.definitionId, good.displayName, color, showPrice: true);
                GUI.Label(new Rect(slotRect.x + 2f, slotRect.yMax - 20f,
                    slotRect.width - 4f, 18f), $"{good.price}", smallStyle);
            }

            if (current.type == EventType.MouseDown && current.button == 0 &&
                slotRect.Contains(current.mousePosition))
            {
                selectedTradingGoodIndex = index < goods.Count ? index : -1;
                tradingNotice = null;
                current.Use();
            }
        }

        float bottomTop = gridTop + gridHeight + 12f;
        GUI.DrawTexture(new Rect(rect.x + 10f, bottomTop - 8f, rect.width - 20f, 1f),
            navigationDividerTexture);
        if (selectedTradingGoodIndex >= 0 && selectedTradingGoodIndex < goods.Count)
        {
            MarketGood selectedGood = goods[selectedTradingGoodIndex];
            var relic = CraftRelic.Find(selectedGood.definitionId);
            float lineTop = bottomTop + 2f;
            GUI.Label(new Rect(rect.x + 12f, lineTop, rect.width - 24f, 22f),
                selectedGood.displayName, labelStyle);
            lineTop += 26f;
            if (selectedGood.isEquipment)
            {
                EquipmentDefinition def = EquipmentRegistry.Find(selectedGood.definitionId);
                string typeLabel = def?.TypeLabel ?? "装备";
                GUI.Label(new Rect(rect.x + 12f, lineTop, rect.width - 24f, 20f),
                    $"类型：{typeLabel}    位阶：Lv.{selectedGood.rank}", smallStyle);
                lineTop += 20f;
                if (def != null)
                {
                    GUI.Label(new Rect(rect.x + 12f, lineTop, rect.width - 24f, 20f),
                        $"镶嵌槽：{def.socketCount}    魔力：{def.magicValue}/{def.magicCapacity}", smallStyle);
                    lineTop += 20f;
                    GUI.Label(new Rect(rect.x + 12f, lineTop, rect.width - 24f, 20f),
                        $"符文槽：{def.runeSlotUsed}/{def.runeSlotCount}" +
                        $"    装饰：{def.decorationPart}", detailLineStyle);
                    lineTop += 20f;
                }
            }
            else
            {
                ItemDefinition def = ItemRegistry.Find(selectedGood.definitionId);
                string typeLabel = selectedGood.soldGem?.TypeLabel ?? def?.TypeLabel ?? "材料";
                string itemDetail = relic != null ? $"特殊道具 · {relic.Label}" :
                    def?.type == ItemType.ProcessingSupply
                    ? $"类型：{typeLabel}·{ProcessingSupplyRules.KindLabel(def.processingSupplyKind)}    " +
                      $"等级：{selectedGood.rank}    " +
                      $"适用装备：{ProcessingSupplyRules.EquipmentRankLabel(selectedGood.rank)}"
                    : $"材质：{typeLabel}    位阶：Lv.{selectedGood.rank}";
                GUI.Label(new Rect(rect.x + 12f, lineTop, rect.width - 24f, 20f),
                    itemDetail, smallStyle);
                lineTop += 20f;
            }
            bool rawGem = !selectedGood.isEquipment &&
                ItemRegistry.Find(selectedGood.definitionId)?.type == ItemType.RawGem;
            string info = relic != null ? relic.Effect : rawGem ? (selectedGood.soldGem == null ? "原石 · 三项属性随机" :
                RawGemRules.AttributeText(selectedGood.soldGem)) :
                selectedGood.soldGem?.runeAttributes?.BonusText ??
                selectedGood.soldGem?.gemAttributes?.Format() ??
                "品质：" + (selectedGood.isEquipment ? MarketQualityLabel(selectedGood.quality) :
                    CampLootResult.QualityLabel((ItemQuality)selectedGood.quality));
            GUI.Label(new Rect(rect.x + 12f, lineTop, rect.width - 24f, 20f),
                $"{info}    数量：{selectedGood.quantity}", smallStyle);
            lineTop += 20f;
            GUI.Label(new Rect(rect.x + 12f, lineTop, rect.width - 24f, 20f),
                $"价格：{selectedGood.price} 金币", smallStyle);
            lineTop += 24f;
            if (GUI.Button(new Rect(rect.x + 12f, lineTop, Mathf.Min(160f, rect.width - 24f), 34f),
                "购买", buttonStyle))
            {
                BuyMarketGood(selectedGood);
            }
        }
        else
        {
            GUI.Label(new Rect(rect.x + 12f, bottomTop + 2f, rect.width - 24f, 40f),
                "选择一件市场商品购买。", smallStyle);
        }

        if (!string.IsNullOrEmpty(tradingNotice))
        {
            GUI.Label(new Rect(rect.x + 12f, rect.yMax - 26f, rect.width - 24f, 22f),
                tradingNotice, smallStyle);
        }
    }

    private int CalculateSellPrice(InventoryItem item)
    {
        if (item == null) return 0;
        if (item.equipment != null)
        {
            return item.equipment.SalePrice;
        }
        if (item.item != null)
        {
            return Mathf.Max(1, Mathf.RoundToInt(item.item.value * 0.5f)) *
                Mathf.Max(1, item.quantity);
        }
        return 0;
    }

    private void SellInventoryItem(InventoryItem item)
    {
        if (item == null || TeamBag == null || TreasureChest.IsChest(item.item?.definitionId))
        {
            tradingNotice = "无法出售。";
            return;
        }
        if (cityInterfaceLocation == null)
        {
            tradingNotice = "当前不在城市中。";
            return;
        }

        int sellPrice = CalculateSellPrice(item);
        if (sellPrice <= 0)
        {
            tradingNotice = "该物品无法出售。";
            return;
        }

        if (TeamBag.RemoveItem(item))
        {
            gold += sellPrice;
            AddSoldGoodToMarket(item, sellPrice);
            tradingNotice = $"已出售 {item.displayName}，获得 {sellPrice} 金币。";
            selectedInventoryItemIndex = -1;
        }
        else
        {
            tradingNotice = "出售失败。";
        }
    }

    /// <summary>将出售的物品作为市场商品追加到货架末尾（保持最近出售的商品排在最后）。</summary>
    private void AddSoldGoodToMarket(InventoryItem item, int sellPrice)
    {
        if (item == null || cityInterfaceLocation == null) return;

        int marketPrice = Mathf.Max(1, Mathf.RoundToInt(sellPrice * 1.5f));
        string definitionId = item.equipment != null
            ? item.equipment.definitionId
            : item.item?.definitionId;
        if (string.IsNullOrEmpty(definitionId)) return;

        cityInterfaceLocation.marketGoods.Add(new MarketGood
        {
            definitionId = definitionId,
            displayName = item.displayName,
            isEquipment = item.equipment != null,
            soldEquipment = item.equipment,
            soldGem = item.item?.type is ItemType.RawGem or ItemType.Gem or ItemType.Rune ? item.item : null,
            rank = item.equipment != null ? item.equipment.rank : (item.item?.rank ?? 0),
            quality = item.equipment != null
                ? (int)item.equipment.quality
                : (item.item != null ? (int)item.item.quality : 0),
            price = marketPrice,
            quantity = Mathf.Max(1, item.quantity),
            daysOnShelf = 0
        });
    }

    private void BuyMarketGood(MarketGood good)
    {
        if (good == null || cityInterfaceLocation == null || TeamBag == null)
        {
            tradingNotice = "无法购买。";
            return;
        }
        if (gold < good.price)
        {
            tradingNotice = "金币不足。";
            return;
        }

        bool added = false;
        if (good.isEquipment)
        {
            EquipmentDefinition def = EquipmentRegistry.Find(good.definitionId);
            if (def == null)
            {
                tradingNotice = "找不到该装备。";
                return;
            }
            EquipmentItem item = good.soldEquipment ?? def.CreateInstance();
            if (good.soldEquipment == null) item.SetQuality((EquipmentQuality)good.quality);
            added = TeamBag.AddItemToEnd(item.ToInventoryItem()) || TeamBag.AddItem(item.ToInventoryItem());
        }
        else if (good.soldGem != null)
        {
            var purchase = good.soldGem.ToInventoryItem();
            added = TeamBag.AddItemToEnd(purchase) || TeamBag.AddItem(purchase);
        }
        else
        {
            ItemDefinition def = ItemRegistry.Find(good.definitionId);
            if (def == null)
            {
                tradingNotice = "找不到该物品。";
                return;
            }
            GameItem item = def.CreateInstance();
            item.SetQuality((ItemQuality)good.quality);
            InventoryItem purchase = item.ToInventoryItem(good.quantity);
            added = TeamBag.AddItemToEnd(purchase) || TeamBag.AddItem(purchase);
        }

        if (added)
        {
            if (!good.isEquipment && ItemRegistry.Find(good.definitionId) is ItemDefinition purchased && CitySupply.Basic(purchased.type))
                missionManager?.GuildProgress(MissionType.GuildTrade, cityInterfaceLocation);
            gold -= good.price;
            tradingNotice = $"已购买 {good.displayName}！";
            int index = cityInterfaceLocation.marketGoods.IndexOf(good);
            if (index >= 0) cityInterfaceLocation.marketGoods.RemoveAt(index);
            selectedTradingGoodIndex = -1;
        }
        else
        {
            tradingNotice = "背包已满或无法放入。";
        }
    }

    private void DrawRecruitmentPanel(Rect rect)
    {
        if (cityInterfaceLocation == null)
        {
            GUI.Label(new Rect(rect.x + 20f, rect.y + 122f, rect.width - 40f, 24f),
                "当前不在城市中。", smallStyle);
            return;
        }

        RecruitmentBuildingSystem system = GetOrCreateCityBuildingSystem(cityInterfaceLocation);
        GUI.Label(new Rect(rect.x + 20f, rect.y + 118f, rect.width - 40f, 24f),
            $"训练场（招募士兵）", labelStyle);
        GUI.Label(new Rect(rect.x + 20f, rect.y + 140f, rect.width - 40f, 20f),
            $"金币：{gold}", smallStyle);

        // 收集当前城市种族下所有已建造的招募建筑（按阶位排序）
        var available = new List<RecruitmentBuildingDefinition>();
        foreach (RecruitmentBuildingDefinition definition in
                 RecruitmentBuildingRegistry.FindByRace(cityInterfaceLocation.race))
        {
            if (system.IsBuilt(definition.id))
            {
                available.Add(definition);
            }
        }
        available.Sort((a, b) => a.rank != b.rank ? a.rank.CompareTo(b.rank) : string.CompareOrdinal(a.buildingName, b.buildingName));

        if (available.Count == 0)
        {
            GUI.Label(new Rect(rect.x + 20f, rect.y + 168f, rect.width - 40f, 40f),
                "当前城市尚未建造任何招募建筑，请先在建筑区建造。", smallStyle);
            return;
        }

        float listWidth = Mathf.Clamp(rect.width * 0.32f, 170f, 220f);
        Rect listRect = new Rect(rect.x + 20f, rect.y + 168f, listWidth, rect.height - 190f);
        Rect detailRect = new Rect(listRect.xMax + 12f, rect.y + 168f,
            rect.xMax - listRect.xMax - 32f, rect.height - 190f);

        DrawRecruitmentList(listRect, available);
        DrawRecruitmentDetail(detailRect, available);
    }

    private void DrawRecruitmentList(Rect rect, List<RecruitmentBuildingDefinition> available)
    {
        FantasyUITheme.DrawPanel(rect, true);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 6f, rect.width - 20f, 20f), "可招募单位", labelStyle);

        float rowHeight = 62f;
        float contentHeight = available.Count * rowHeight + 8f;
        Rect scrollRect = new Rect(rect.x + 4f, rect.y + 30f, rect.width - 8f, rect.height - 36f);
        Rect content = new Rect(0f, 0f, scrollRect.width - 16f, Mathf.Max(scrollRect.height, contentHeight));
        Vector2 scroll = GUI.BeginScrollView(scrollRect, constructionBuiltScroll, content);

        float top = 4f;
        for (int index = 0; index < available.Count; index++)
        {
            RecruitmentBuildingDefinition definition = available[index];
            GameUnit unit = UnitRegistry.CreateInstance(definition.unitId);
            Rect row = new Rect(0f, top, content.width, rowHeight);
            GUI.DrawTexture(row, selectedRecruitmentBuildingIndex == index ? navigationActiveTexture : panelLightTexture);
            if (selectedRecruitmentBuildingIndex == index)
            {
                GUI.DrawTexture(new Rect(row.x, row.y, 3f, row.height), accentTexture);
            }

            if (unit != null)
            {
                Texture2D portrait = GetUnitPortrait(unit);
                GUI.DrawTexture(new Rect(row.x + 6f, row.y + 6f, 38f, 48f), portrait, ScaleMode.StretchToFill, false);
            }
            if (GUI.Button(row, GUIContent.none, GUIStyle.none))
            {
                selectedRecruitmentBuildingIndex = index;
                recruitQuantity = 1;
                buildNotice = null;
            }
            GUI.Label(new Rect(row.x + 52f, row.y + 6f, row.width - 60f, 20f),
                definition.unitDisplayName, smallStyle);
            GUI.Label(new Rect(row.x + 52f, row.y + 28f, row.width - 60f, 16f),
                $"{definition.rank}阶  价格 {unit?.RecruitmentCost ?? 0}", smallStyle);

            top += rowHeight;
        }

        GUI.EndScrollView();
    }

    private void DrawRecruitmentDetail(Rect rect, List<RecruitmentBuildingDefinition> available)
    {
        FantasyUITheme.DrawPanel(rect, true);
        if (selectedRecruitmentBuildingIndex < 0 || selectedRecruitmentBuildingIndex >= available.Count)
        {
            GUI.Label(new Rect(rect.x + 16f, rect.y + 16f, rect.width - 32f, 40f),
                "选择一个单位查看招募详情。", smallStyle);
            return;
        }

        RecruitmentBuildingDefinition selected = available[selectedRecruitmentBuildingIndex];
        GameUnit unit = UnitRegistry.CreateInstance(selected.unitId);

        GUI.Label(new Rect(rect.x + 16f, rect.y + 12f, rect.width - 32f, 26f),
            selected.unitDisplayName, headingStyle);
        GUI.Label(new Rect(rect.x + 16f, rect.y + 42f, rect.width - 32f, 20f),
            $"位阶 {selected.rank}  /  招募建筑：{selected.buildingName}", smallStyle);

        // 头像
        if (unit != null)
        {
            Texture2D portrait = GetUnitPortrait(unit);
            GUI.DrawTexture(new Rect(rect.x + 16f, rect.y + 70f, 64f, 80f), portrait, ScaleMode.StretchToFill, false);
        }

        float infoLeft = rect.x + 96f;
        float infoTop = rect.y + 70f;
        if (unit != null)
        {
            GUI.Label(new Rect(infoLeft, infoTop, rect.width - 112f, 20f),
                $"单个价格：{unit.RecruitmentCost} 金币", smallStyle);
            GUI.Label(new Rect(infoLeft, infoTop + 24f, rect.width - 112f, 20f),
                $"最大编队：{unit.maxFormationCount}", smallStyle);
        }

        // 最大可招募数量
        int maxRecruit = unit != null ? Mathf.Max(1, unit.maxFormationCount) : 1;
        recruitQuantity = Mathf.Clamp(recruitQuantity, 1, maxRecruit);

        float sliderTop = rect.y + 170f;
        GUI.Label(new Rect(rect.x + 16f, sliderTop, rect.width - 32f, 20f),
            $"招募数量：{recruitQuantity} / {maxRecruit}", labelStyle);

        // 滚动条（类似英雄无敌的数量选择）
        Rect sliderRect = new Rect(rect.x + 16f, sliderTop + 26f, rect.width - 32f, 20f);
        int newQuantity = Mathf.RoundToInt(GUI.HorizontalSlider(sliderRect, recruitQuantity, 1, maxRecruit));
        if (newQuantity != recruitQuantity)
        {
            recruitQuantity = newQuantity;
        }

        int totalCost = (unit?.RecruitmentCost ?? 0) * recruitQuantity;
        GUI.Label(new Rect(rect.x + 16f, sliderTop + 54f, rect.width - 32f, 20f),
            $"总花费：{totalCost} 金币", smallStyle);

        PlayerTeam destination = playerTeams?.RecruitTarget(activeTeam, null);
        string recruitLabel = destination == null ? "请先设立基地" : $"招募至{destination.Name}";
        if (GUI.Button(new Rect(rect.x + 16f, sliderTop + 84f,
            Mathf.Min(220f, rect.width - 32f), 42f), recruitLabel, buttonStyle))
        {
            if (unit == null)
            {
                buildNotice = "无法招募该单位。";
            }
            else if (gold < totalCost)
            {
                buildNotice = "金币不足。";
            }
            else if (playerTeams == null)
            {
                buildNotice = "战队不可用。";
            }
            else if (destination == null)
            {
                buildNotice = "请先设立基地，再招募成员。";
            }
            else
            {
                gold -= totalCost;
                unit.formationCount = recruitQuantity;
                unit.injuredCount = 0;
                PlayerTeam target = playerTeams.Recruit(activeTeam, unit);
                buildNotice = $"已招募 {selected.unitDisplayName} × {recruitQuantity}，加入{target.Name}。";
            }
        }

        if (!string.IsNullOrEmpty(buildNotice))
        {
            GUI.Label(new Rect(rect.x + 16f, sliderTop + 134f, rect.width - 32f, 40f),
                buildNotice, smallStyle);
        }
    }

    private RecruitmentBuildingSystem GetOrCreateCityBuildingSystem(WorldLocation location)
    {
        if (location == null) return null;
        if (!cityBuildingSystems.TryGetValue(location, out RecruitmentBuildingSystem system))
        {
            system = new RecruitmentBuildingSystem(location.race);
            cityBuildingSystems[location] = system;
        }
        return system;
    }

    private void DrawConstructionPanel(Rect rect)
    {
        if (cityInterfaceLocation == null)
        {
            GUI.Label(new Rect(rect.x + 20f, rect.y + 122f, rect.width - 40f, 24f),
                "当前不在城市中。", smallStyle);
            return;
        }

        if (DrawConstructionTabs(rect)) return;
        RecruitmentBuildingSystem system = GetOrCreateCityBuildingSystem(cityInterfaceLocation);

        var raceBuildings = RecruitmentBuildingRegistry.FindByRace(cityInterfaceLocation.race);
        // 按阶位排序
        raceBuildings.Sort((a, b) => a.rank != b.rank ? a.rank.CompareTo(b.rank) : string.CompareOrdinal(a.buildingName, b.buildingName));

        var builtList = new List<RecruitmentBuildingDefinition>();
        var unbuiltList = new List<RecruitmentBuildingDefinition>();
        foreach (RecruitmentBuildingDefinition building in raceBuildings)
        {
            if (system.IsBuilt(building.id)) builtList.Add(building);
            else unbuiltList.Add(building);
        }

        // 左右两栏：左为已建造，右为可建造
        float halfWidth = (rect.width - 52f) * 0.5f;
        Rect builtRect = new Rect(rect.x + 20f, rect.y + 148f, halfWidth, rect.height - 170f);
        Rect unbuiltRect = new Rect(builtRect.xMax + 12f, rect.y + 148f, halfWidth, rect.height - 170f);

        DrawBuiltList(builtRect, builtList, system);
        DrawUnbuiltList(unbuiltRect, unbuiltList, system);
    }

    private Vector2 constructionBuiltScroll;
    private Vector2 constructionUnbuiltScroll;

    private void DrawBuiltList(Rect rect, List<RecruitmentBuildingDefinition> buildings,
        RecruitmentBuildingSystem system)
    {
        FantasyUITheme.DrawPanel(rect, true);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 6f, rect.width - 20f, 20f), "已建造", labelStyle);

        if (buildings.Count == 0)
        {
            GUI.Label(new Rect(rect.x + 12f, rect.y + 36f, rect.width - 24f, 40f),
                "尚未建造任何招募建筑。", smallStyle);
            return;
        }

        float rowHeight = 38f;
        float contentHeight = buildings.Count * rowHeight + 8f;
        Rect scrollRect = new Rect(rect.x + 4f, rect.y + 30f, rect.width - 8f, rect.height - 36f);
        Rect content = new Rect(0f, 0f, scrollRect.width - 16f, Mathf.Max(scrollRect.height, contentHeight));
        constructionBuiltScroll = GUI.BeginScrollView(scrollRect, constructionBuiltScroll, content);

        float top = 4f;
        foreach (RecruitmentBuildingDefinition building in buildings)
        {
            Rect row = new Rect(0f, top, content.width, rowHeight);
            GUI.DrawTexture(row, panelLightTexture);
            GUI.Label(new Rect(row.x + 8f, row.y + 9f, row.width - 16f, 20f),
                $"{building.rank}阶  ✓ {building.buildingName}  →  {building.unitDisplayName}", smallStyle);
            top += rowHeight;
        }

        GUI.EndScrollView();
    }

    private void DrawUnbuiltList(Rect rect, List<RecruitmentBuildingDefinition> buildings,
        RecruitmentBuildingSystem system)
    {
        FantasyUITheme.DrawPanel(rect, true);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 6f, rect.width - 20f, 20f), "可建造", labelStyle);

        if (buildings.Count == 0)
        {
            GUI.Label(new Rect(rect.x + 12f, rect.y + 36f, rect.width - 24f, 40f),
                "所有招募建筑均已建造。", smallStyle);
            return;
        }

        float rowHeight = 92f;
        float contentHeight = buildings.Count * rowHeight + 8f;
        Rect scrollRect = new Rect(rect.x + 4f, rect.y + 30f, rect.width - 8f, rect.height - 36f);
        Rect content = new Rect(0f, 0f, scrollRect.width - 16f, Mathf.Max(scrollRect.height, contentHeight));
        constructionUnbuiltScroll = GUI.BeginScrollView(scrollRect, constructionUnbuiltScroll, content);

        float top = 4f;
        foreach (RecruitmentBuildingDefinition building in buildings)
        {
            Rect row = new Rect(0f, top, content.width, rowHeight);
            GUI.DrawTexture(row, panelLightTexture);
            GUI.Label(new Rect(row.x + 8f, row.y + 4f, row.width - 16f, 18f),
                $"{building.rank}阶 {building.buildingName}  →  {building.unitDisplayName}", smallStyle);

            // 建材需求
            string materialText = "建材：";
            foreach (BuildingMaterialRequirement material in building.materials)
            {
                materialText += $"{material.displayName}×{material.amount} ";
            }
            GUI.Label(new Rect(row.x + 8f, row.y + 22f, row.width - 16f, 16f),
                materialText, smallStyle);

            // 建造时间与条件
            string timeText = $"建造时间：{building.buildTimeSeconds}秒";
            GUI.Label(new Rect(row.x + 8f, row.y + 40f, row.width - 16f, 16f),
                timeText, smallStyle);

            bool canBuild = system.CanBuild(building, TeamBag, selectedCraftsman);
            string requirement = selectedCraftsman == null ? "暂无工匠" :
                canBuild ? $"建造工匠：{selectedCraftsman.displayName}" : "建材不足/技能不足";
            GUI.Label(new Rect(row.x + 8f, row.y + 58f, row.width - 90f, 16f),
                requirement, smallStyle);

            if (canBuild && GUI.Button(new Rect(row.x + row.width - 80f, row.y + 56f, 72f, 20f), "建造", buttonStyle))
            {
                if (system.Build(building.id, TeamBag, selectedCraftsman))
                {
                    buildNotice = $"成功建造 {building.buildingName}！";
                    GrantProductionExperience(selectedCraftsman,
                        Mathf.Max(1, building.rank) * 20);
                }
                else
                {
                    buildNotice = "建造失败。";
                }
            }
            top += rowHeight;
        }

        GUI.EndScrollView();

        if (!string.IsNullOrEmpty(buildNotice))
        {
            GUI.Label(new Rect(rect.x + 10f, rect.yMax - 24f, rect.width - 20f, 20f),
                buildNotice, smallStyle);
        }
    }

    private void DrawBlacksmithPanel(Rect rect)
    {
        GUI.Label(new Rect(rect.x + 20f, rect.y + 122f, rect.width - 40f, 24f),
            "可打造装备", labelStyle);

        float top = rect.y + 156f;
        EquipmentDefinition definition = null;
        int rowIndex = 0;
        foreach (EquipmentDefinition def in EquipmentRegistry.Definitions)
        {
            if (rowIndex >= 5) break;
            if (!blacksmithWorkshop.BlueprintProficiency.IsUnlocked(def.id)) continue;
            Rect row = new Rect(rect.x + 20f, top, rect.width - 40f, 52f);
            bool selected = selectedBlacksmithBlueprintId == def.id;
            if (DrawCatalogSelection(row,
                $"{def.displayName}  位阶 {def.rank}  品质随机",
                selected, true))
            {
                selectedBlacksmithBlueprintId = def.id;
                craftNotice = null;
            }

            top += 58f;
            rowIndex++;
        }

        definition = EquipmentRegistry.Find(selectedBlacksmithBlueprintId);
        if (definition == null || !blacksmithWorkshop.BlueprintProficiency.IsUnlocked(definition.id))
        {
            return;
        }

        BlueprintUpgrades upgrades = blacksmithWorkshop.BlueprintProficiency.GetUpgrades(definition.id);
        var options = blacksmithWorkshop.OptionsFor(definition.id);
        // 材料需求展示
        float materialTop = rect.y + 156f + rowIndex * 58f + 6f;
        GUI.DrawTexture(new Rect(rect.x + 20f, materialTop - 6f, rect.width - 40f, 1f),
            navigationDividerTexture);
        GUI.Label(new Rect(rect.x + 20f, materialTop, rect.width - 40f, 22f),
            "原材料", labelStyle);
        float lineTop = materialTop + 30f;
        foreach (EquipmentMaterialRequirement material in definition.materialRequirements)
        {
            int available = inventory == null ? 0 : inventory.GetConsumableQuantity(material.id);
            GUI.Label(new Rect(rect.x + 20f, lineTop, rect.width - 40f, 22f),
                $"{material.displayName}  {available} / {options.RequiredAmount(upgrades, material.amount)}", smallStyle);
            lineTop += 26f;
        }

        GUI.Label(new Rect(rect.x + 20f, lineTop + 4f, rect.width - 40f, 22f),
            $"制造时间：{definition.craftTimeSeconds * upgrades.DurationFactor * options.DurationFactor:0.#} 秒", smallStyle);
        lineTop += 30f;
        GUI.Label(new Rect(rect.x + 20f, lineTop + 4f, rect.width - 40f, 22f),
            $"图纸熟练度：{blacksmithWorkshop?.GetBlueprintProficiencyText(definition.id) ?? "未学习"}",
            smallStyle);
        lineTop += 30f;

        bool blueprintUnlocked = blacksmithWorkshop?.BlueprintProficiency.IsUnlocked(definition.id) ?? false;
        bool previousEnabled = GUI.enabled;
        GUI.enabled = previousEnabled && blueprintUnlocked && selectedCraftsman?.CanWork == true;
        if (GUI.Button(new Rect(rect.x + 20f, lineTop + 6f, Mathf.Min(200f, rect.width - 40f), 42f),
            blueprintUnlocked ? "打造" : "未学习图纸", buttonStyle))
        {
            CraftFromBlueprint(definition, selectedCraftsman);
        }
        GUI.enabled = previousEnabled;

        if (!string.IsNullOrEmpty(craftNotice))
        {
            GUI.Label(new Rect(rect.x + 20f, lineTop + 56f, rect.width - 40f, 44f),
                craftNotice, smallStyle);
        }
    }

    private void GrantProductionExperience(GameCharacter character, int amount)
    {
        if (character == null || !character.CanWork || amount <= 0) return;
        string previousProfession = character.productionProfession;
        bool promoted = character.AddProductionExperience(amount);
        if (promoted)
        {
            notice = $"{character.displayName} 的生产职业晋升为 {character.productionProfession}。";
            craftNotice = notice;
            buildNotice = notice;
        }
        else if (previousProfession != character.productionProfession)
        {
            notice = $"生产职业更新为 {character.productionProfession}。";
        }
    }

    private void DrawProgressBar(Rect rect, float value)
    {
        GUI.DrawTexture(rect, panelLightTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(value), rect.height), accentTexture);
    }

    private void HandleMapInput(Rect viewport)
    {
        Event current = Event.current;
        Vector2 localMousePosition = current.mousePosition - viewport.position;
        Rect localViewport = new Rect(0f, 0f, viewport.width, viewport.height);

        if (current.type == EventType.MouseUp && current.button == 1 && dragging)
        {
            bool wasDrag = dragMoved;
            dragging = false;
            dragMoved = false;
            if (!wasDrag && localViewport.Contains(localMousePosition))
            {
                MapWarband camp = FindWarbandAt(localMousePosition, true);
                WorldLocation location = FindLocationAt(localMousePosition, localViewport);
                MapWarband warband = camp ?? FindWarbandAt(localMousePosition, false);
                Vector2 popupPosition = localMousePosition + viewport.position;
                if (warband != null && (camp != null || location == null || OverGroupedMarker(localMousePosition)))
                {
                    ShowWarbandContextActions(warband, popupPosition);
                }
                else if (location != null)
                {
                    ShowLocationContextActions(location, popupPosition);
                }
                else
                {
                    activeTeam.ClearOrder();
                    TryMovePlayerTo(localMousePosition, localViewport);
                }
            }
            current.Use();
            return;
        }

        if (!localViewport.Contains(localMousePosition)) return;

        if (current.type == EventType.ScrollWheel)
        {
            SetZoom(zoom - current.delta.y * 0.06f, localViewport);
            current.Use();
        }
        else if (current.type == EventType.MouseDown && current.button == 0)
        {
            // 左键：选取目标（例如点击城市进行交互）
            SelectLocationAt(localMousePosition, viewport);
            current.Use();
        }
        else if (current.type == EventType.MouseDown && current.button == 1)
        {
            // 右键单击用于移动/交互；超过拖动阈值后只平移地图。
            dragging = true;
            dragMoved = false;
            pressPosition = localMousePosition;
            dragStart = localMousePosition - pan;
            current.Use();
        }
        else if (current.type == EventType.MouseDrag && dragging && current.button == 1)
        {
            if (!dragMoved && Vector2.Distance(localMousePosition, pressPosition) > 3f)
            {
                dragMoved = true;
                activeTeam.CancelMovement();
            }

            if (dragMoved)
            {
                pan = ClampPan(localMousePosition - dragStart, localViewport);
            }
            current.Use();
        }
    }

    private MapWarband FindWarbandAt(Vector2 screenPoint, bool campsOnly)
    {
        MapWarband best = null;
        float bestDistance = float.MaxValue;
        foreach (var marker in mapTeamMarkers)
        {
            MapWarband warband = marker.warband;
            if (warband == null || (campsOnly && !warband.isCamp) || !marker.bounds.Contains(screenPoint)) continue;
            float distance = (screenPoint - marker.bounds.center).sqrMagnitude;
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = warband;
        }
        return best;
    }

    private WorldLocation FindLocationAt(Vector2 screenPoint, Rect viewport)
    {
        if (world?.locations == null) return null;

        Rect mapRect = GetMapRect(viewport);
        float markerSize = Mathf.Max(12f, mapRect.width / world.width * 0.92f);
        WorldLocation bestLocation = null;
        float bestDistance = float.MaxValue;
        foreach (WorldLocation location in world.locations)
        {
            if (location == null || location.camp != null || !Explored(location.tile)) continue;
            Vector2 point = TileToMapPoint(location.tile, mapRect);
            if (location.site != null)
            {
                if (InsideSiteTile(screenPoint - point, mapRect)) return location;
                continue;
            }
            float dx = screenPoint.x - point.x;
            float dy = screenPoint.y - point.y;
            if (Mathf.Abs(dx) > markerSize * 0.5f || Mathf.Abs(dy) > markerSize * 0.72f)
            {
                continue;
            }

            float distance = dx * dx + dy * dy;
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            bestLocation = location;
        }
        return bestLocation;
    }

    private void SelectLocationAt(Vector2 screenPoint, Rect viewport)
    {
        if (world == null) return;

        Rect mapRect = GetMapRect(viewport);
        float hexWidth = mapRect.width / world.width;

        var options = new List<SelectionOption>();

        // 1. 战斗标志
        foreach (BattleEncounter encounter in battleEncounters)
        {
            if (encounter == null || encounter.finished) continue;
            Vector2 encounterPoint = MapPointToScreen(TileCenter(encounter.tile), mapRect);
            float battleSize = BattleMarkerSize(hexWidth);
            if (Mathf.Abs(screenPoint.x - encounterPoint.x) <= battleSize + BattleMarkerWobble + 1f &&
                Mathf.Abs(screenPoint.y - encounterPoint.y + battleSize * 0.35f) <= battleSize * 0.5f + 1f)
            {
                options.Add(new SelectionOption
                {
                    type = SelectionTargetType.Encounter,
                    label = $"⚔ {encounter.leftName} vs {encounter.rightName}",
                    encounter = encounter
                });
            }
        }

        // 2. 头像只命中对应的一队，+N 列出该格的全部队伍。
        foreach (var marker in mapTeamMarkers)
        {
            if (!marker.bounds.Contains(screenPoint) && !marker.more.Contains(screenPoint)) continue;
            PlayerTeam team = marker.team;
            MapWarband warband = marker.warband;
            options.Add(team != null ? new SelectionOption
            {
                type = SelectionTargetType.Player,
                team = team,
                label = $"{team.Name}（我方 · 战斗 {team.CombatCount}）"
            } : new SelectionOption
            {
                type = SelectionTargetType.Warband,
                label = $"{warband.displayName}（{warband.faction.displayName}）",
                warband = warband
            });
        }

        // 3. 城市/地点：左右键使用相同的六边形命中规则。
        WorldLocation bestLocation = FindLocationAt(screenPoint, viewport);
        if (bestLocation != null && !OverGroupedMarker(screenPoint))
        {
            options.Add(new SelectionOption
            {
                type = SelectionTargetType.Location,
                label = bestLocation.IsSettlement
                    ? $"{bestLocation.name}（{bestLocation.RaceLabel}）"
                    : bestLocation.name,
                location = bestLocation
            });
        }

        // 只有一个目标：直接选中
        if (options.Count == 1)
        {
            ApplySelection(options[0]);
            return;
        }

        // 多个目标：弹出选择框
        if (options.Count > 1)
        {
            pendingSelectionOptions.Clear();
            pendingSelectionOptions.AddRange(options);
            selectionPopupPosition = screenPoint + viewport.position;
            return;
        }

        ClearMapSelection();
    }

    private void ClearMapSelection()
    {
        selectedLocation = null;
        playerCompanySelected = false;
        selectedMapWarband = null;
        selectedMapEncounter = null;
        pendingSelectionOptions.Clear();
        mapInfoScroll = Vector2.zero;
    }

    private void ApplySelection(SelectionOption option)
    {
        ClearMapSelection();
        switch (option.type)
        {
            case SelectionTargetType.Player:
                if (option.team?.IsDeployed != true) break;
                activeTeam = option.team;
                selectedMapEncounter = activeTeam.encounter;
                playerCompanySelected = selectedMapEncounter == null;
                break;
            case SelectionTargetType.Warband: selectedMapWarband = option.warband; break;
            case SelectionTargetType.Encounter:
                if (option.encounter == null || option.encounter.finished) break;
                selectedMapEncounter = option.encounter;
                foreach (PlayerTeam team in playerTeams.Teams)
                {
                    if (team.encounter != selectedMapEncounter || !team.IsDeployed) continue;
                    activeTeam = team;
                    break;
                }
                break;
            case SelectionTargetType.Location: selectedLocation = option.location; break;
        }
    }

    private void ShowLocationContextActions(WorldLocation location, Vector2 popupPosition)
    {
        if (location == null) return;
        pendingSelectionOptions.Clear();
        contextActionOptions.Clear();
        contextActionTitle = location.name;
        contextActionPopupPosition = popupPosition;
        contextActionOptions.Add(new ContextActionOption
        {
            type = ContextActionType.ViewLocation,
            label = "查看信息",
            location = location
        });
        contextActionOptions.Add(new ContextActionOption
        {
            type = ContextActionType.MoveOnly,
            label = "移动",
            location = location
        });

        if (location.IsSettlement)
        {
            contextActionOptions.Add(new ContextActionOption
            {
                type = ContextActionType.EnterCity,
                label = IsPlayerAtLocation(location) ? "进入城市" : "前往并进入城市",
                location = location
            });
        }
        else if (location.building != null)
        {
            contextActionOptions.Add(new ContextActionOption
            {
                type = ContextActionType.EnterLocation,
                label = IsPlayerAtLocation(location) ? "访问建筑" : "前往并访问",
                location = location
            });
        }
        else if (location.site != null)
        {
            contextActionOptions.Add(new ContextActionOption
            {
                type = ContextActionType.EnterLocation,
                label = CanVisit(location) ? "访问地点" : "前往并访问",
                location = location
            });
        }
        else if (location.type == WorldLocationType.Gathering)
        {
            GatheringLocationState state = location.gathering;
            if (state != null && !state.IsDepleted &&
                (!state.occupied || activeTeam.playerGatheringLocation == location))
            {
                contextActionOptions.Add(new ContextActionOption
                {
                    type = ContextActionType.Gather,
                    label = IsPlayerAtLocation(location) ? "开始采集" : "前往并开始采集",
                    location = location
                });
            }
        }
        else
        {
            contextActionOptions.Add(new ContextActionOption
            {
                type = ContextActionType.ScoutLocation,
                label = "侦查地点",
                location = location
            });
            contextActionOptions.Add(new ContextActionOption
            {
                type = ContextActionType.EnterLocation,
                label = "进入地点",
                location = location
            });
        }
    }

    private void ShowWarbandContextActions(MapWarband warband, Vector2 popupPosition)
    {
        if (warband == null) return;
        pendingSelectionOptions.Clear();
        contextActionOptions.Clear();
        contextActionTitle = warband.displayName;
        contextActionPopupPosition = popupPosition;
        contextActionOptions.Add(new ContextActionOption
        {
            type = ContextActionType.ViewWarband,
            label = "查看信息",
            warband = warband
        });
        contextActionOptions.Add(new ContextActionOption
        {
            type = ContextActionType.MoveOnly,
            label = "移动",
            warband = warband
        });

        if (warband.isCamp)
        {
            contextActionOptions.Add(new ContextActionOption
            {
                type = ContextActionType.ScoutCamp,
                label = "侦查营地",
                warband = warband
            });
            if (!warband.CanFight) return;
            contextActionOptions.Add(new ContextActionOption
            {
                type = ContextActionType.AttackCamp,
                label = "讨伐营地",
                warband = warband
            });
        }
        else if (warband.CanFight && warband.faction?.IsEnemy(FactionRegistry.PlayerFactionId) == true)
        {
            contextActionOptions.Add(new ContextActionOption
            {
                type = ContextActionType.AttackWarband,
                label = "攻击战队",
                warband = warband
            });
        }
    }

    private void ExecuteContextAction(ContextActionOption option)
    {
        if (option.type == ContextActionType.ViewLocation)
        {
            activeTeam.CancelMovement();
            ApplySelection(new SelectionOption
            {
                type = SelectionTargetType.Location,
                location = option.location
            });
            return;
        }
        if (option.type == ContextActionType.ViewWarband)
        {
            activeTeam.CancelMovement();
            ApplySelection(new SelectionOption
            {
                type = SelectionTargetType.Warband,
                warband = option.warband
            });
            return;
        }

        if (option.location != null)
        {
            BeginLocationContextAction(option.location, option.type);
        }
        else if (option.warband != null)
        {
            BeginWarbandContextAction(option.warband, option.type);
        }
    }

    private void BeginLocationContextAction(WorldLocation location, ContextActionType action)
    {
        if (location == null || world?.locations == null || !world.locations.Contains(location))
        {
            notice = "该地点已不存在。";
            return;
        }

        ApplySelection(new SelectionOption
        {
            type = SelectionTargetType.Location,
            location = location
        });
        if ((location.site != null ? CanVisit(location) : IsPlayerAtLocation(location)) &&
            (action != ContextActionType.MoveOnly || !activeTeam.isMoving))
        {
            PerformLocationContextAction(location, action);
            return;
        }
        if (!TryMovePlayerTo(location.tile)) return;

        activeTeam.pendingLocationInteraction = location;
        activeTeam.pendingWarbandInteraction = null;
        activeTeam.pendingContextAction = action;
        notice = action == ContextActionType.MoveOnly
            ? $"正在前往 {location.name}。"
            : $"正在前往 {location.name}，抵达后将自动执行“{ContextActionLabel(action)}”。";
    }

    private void BeginWarbandContextAction(MapWarband warband, ContextActionType action)
    {
        if (warband == null || !mapWarbands.Contains(warband))
        {
            notice = "该目标已不存在。";
            return;
        }

        ApplySelection(new SelectionOption
        {
            type = SelectionTargetType.Warband,
            warband = warband
        });
        Vector2Int target = warband.tile;
        if (action == ContextActionType.ScoutCamp)
        {
            if (IsAdjacentTo(activeTeam.currentTile, warband.tile))
            {
                PerformWarbandContextAction(warband, action);
                return;
            }
            if (!TryFindApproachTile(warband.tile, out target))
            {
                notice = "无法找到可用于侦查该营地的位置。";
                return;
            }
        }
        else if (activeTeam.currentTile == target &&
            (action != ContextActionType.MoveOnly || !activeTeam.isMoving))
        {
            PerformWarbandContextAction(warband, action);
            return;
        }

        if (!TryMovePlayerTo(target)) return;
        activeTeam.pendingLocationInteraction = null;
        activeTeam.pendingWarbandInteraction = warband;
        activeTeam.pendingContextAction = action;
        notice = action == ContextActionType.MoveOnly
            ? $"正在前往 {warband.displayName} 所在位置。"
            : $"正在接近 {warband.displayName}，抵达后将自动执行“{ContextActionLabel(action)}”。";
    }

    private void PerformLocationContextAction(WorldLocation location, ContextActionType action,
        PlayerTeam team = null)
    {
        team ??= activeTeam;
        if (location == null || !team.IsDeployed || team.encounter != null ||
            team.currentTile != location.tile) return;
        if (action == ContextActionType.MoveOnly)
        {
            notice = $"已到达 {location.name}。";
            return;
        }
        if (action == ContextActionType.EnterLocation && location.building != null)
        {
            if (team != activeTeam || activeBottomTab >= 0 || MapOverlayOpen)
            {
                notice = $"{team.Name} 已到达{location.name}";
                return;
            }
            OpenCityInterface(location);
            visitingBuilding = location.building;
            serviceNotice = null;
            serviceScroll = Vector2.zero;
            return;
        }
        if (action == ContextActionType.EnterLocation && location.site != null)
        {
            VisitSite(location, team);
            return;
        }
        if (action == ContextActionType.EnterCity)
        {
            if (team != activeTeam || battleViewOpen || activeBottomTab >= 0 || cityInterfaceOpen)
            {
                notice = $"{team.Name} 已抵达 {location.name}，切换至该队伍后可进入。";
                return;
            }
            OpenCityInterface(location);
            notice = $"已进入 {location.name}。";
            return;
        }
        if (action == ContextActionType.Gather)
        {
            GatheringLocationState state = location.gathering;
            if (state == null || state.IsDepleted)
            {
                notice = "该采集点已经枯竭。";
                return;
            }
            if (team.playerGatheringLocation == location)
            {
                notice = $"正在采集 {location.name}。";
                return;
            }
            if (team.Characters.SelectedCraftsman?.CanWork != true)
            {
                notice = "需要可用工匠才能采集。";
                return;
            }
            if (state.occupied)
            {
                notice = "其他队伍正在采集该资源点。";
                return;
            }

            state.occupied = true;
            state.cycleElapsedSeconds = 0f;
            team.playerGatheringLocation = location;
            notice = $"已开始采集 {location.name}；每 {GatheringLocationSystem.CycleSeconds(state.Definition.rank):0} 秒完成一轮。";
            var ev = LocationEvents(location);
            if (ev.Pending == LocationEventKind.Attack) BeginEventBattle(team, location);
            else if (ev.Pending != LocationEventKind.None) ShowDecision(location, team);
            return;
        }
        if (action == ContextActionType.ScoutLocation)
        {
            notice = $"已完成对 {location.name} 的侦查。";
            return;
        }

        if (action == ContextActionType.EnterLocation &&
            location.type is WorldLocationType.Ruins or WorldLocationType.Fortress or WorldLocationType.AncientSite)
            VisitLandmark(location, team);
        else notice = $"已进入 {location.name} 的交互范围。";
    }

    private void PerformWarbandContextAction(MapWarband warband, ContextActionType action,
        PlayerTeam team = null)
    {
        team ??= activeTeam;
        if (!team.IsDeployed || team.encounter != null) return;
        if (warband == null || !mapWarbands.Contains(warband))
        {
            notice = "该目标已不存在。";
            return;
        }
        if (action == ContextActionType.MoveOnly)
        {
            notice = team.currentTile == warband.tile
                ? $"已到达 {warband.displayName} 所在位置。"
                : $"已到达 {warband.displayName} 原先所在的位置。";
            return;
        }
        if (action == ContextActionType.ScoutCamp)
        {
            if (!IsAdjacentTo(team.currentTile, warband.tile)) return;
            string heroes = warband.HeroCount > 0 ? $"，{warband.HeroCount}名英雄" : "";
            notice = $"侦查完成：{warband.displayName} 有 {warband.FormationCount}支守军编队{heroes}。";
            return;
        }
        if (action != ContextActionType.AttackCamp && action != ContextActionType.AttackWarband) return;
        if (team.currentTile != warband.tile) return;

        if (!team.CanFight)
        {
            notice = $"{team.Name} 没有可战斗的成员。";
            return;
        }
        if (!warband.CanFight)
        {
            notice = $"{warband.displayName} 没有可战斗的成员。";
            return;
        }
        mapWarbands.Remove(warband);
        if (warband.homeLocation?.building is CityBuilding barracks) barracks.garrison = null;
        if (warband.camp != null) warband.camp.isEngaged = true;
        if (selectedMapWarband == warband) selectedMapWarband = null;
        StartBattleEncounter(team, warband);
    }

    private bool TryFindApproachTile(Vector2Int target, out Vector2Int approachTile)
    {
        approachTile = activeTeam.currentTile;
        List<Vector2Int> bestPath = null;
        foreach (Vector2Int direction in GetNeighborDirections(target.x))
        {
            Vector2Int candidate = target + direction;
            if (!IsPassable(candidate)) continue;
            if (candidate == activeTeam.currentTile)
            {
                approachTile = candidate;
                return true;
            }
            List<Vector2Int> path = FindPath(activeTeam.currentTile, candidate);
            if (path == null || path.Count == 0 || path.Contains(target) ||
                bestPath != null && path.Count >= bestPath.Count) continue;
            bestPath = path;
            approachTile = candidate;
        }
        return bestPath != null;
    }

    private static bool IsAdjacentTo(Vector2Int from, Vector2Int target)
    {
        foreach (Vector2Int direction in GetNeighborDirections(target.x))
        {
            if (target + direction == from) return true;
        }
        return false;
    }

    private static string ContextActionLabel(ContextActionType action)
    {
        return action switch
        {
            ContextActionType.MoveOnly => "移动",
            ContextActionType.EnterCity => "进入城市",
            ContextActionType.Gather => "开始采集",
            ContextActionType.ScoutLocation => "侦查地点",
            ContextActionType.EnterLocation => "进入地点",
            ContextActionType.ScoutCamp => "侦查营地",
            ContextActionType.AttackCamp => "讨伐营地",
            ContextActionType.AttackWarband => "攻击战队",
            _ => "交互"
        };
    }

    private void TryMovePlayerTo(Vector2 screenPoint, Rect viewport)
    {
        if (world == null) return;

        // 交战时玩家无法移动
        if (HasActivePlayerEncounter())
        {
            activeTeam.CancelMovement();
            notice = "你正处于交战中，无法移动。";
            return;
        }

        Rect mapRect = GetMapRect(viewport);
        if (!mapRect.Contains(screenPoint))
        {
            return;
        }

        Vector2 mapPoint = ScreenToMapPoint(screenPoint, mapRect);
        Vector2Int target = TileAtMapPoint(mapPoint);

        TryMovePlayerTo(target);
    }

    private bool TryMovePlayerTo(Vector2Int target)
    {
        if (world == null || !activeTeam.IsDeployed)
        {
            notice = "请先在队伍栏调入成员。";
            return false;
        }
        if (HasActivePlayerEncounter())
        {
            activeTeam.CancelMovement();
            notice = "你正处于交战中，无法移动。";
            return false;
        }

        if (!IsPassable(target))
        {
            activeTeam.CancelMovement();
            notice = "无法移动到该地形。";
            return false;
        }

        Vector2 currentPosition = GetCurrentMovementPosition();
        if (TryGetCurrentEdge(currentPosition, out Vector2Int edgeFrom, out Vector2Int edgeTo))
        {
            return RedirectFromCurrentEdge(currentPosition, edgeFrom, edgeTo, target);
        }

        if (target == activeTeam.currentTile)
        {
            activeTeam.CancelMovement();
            activeTeam.displayPos = TileCenter(activeTeam.currentTile);
            return false;
        }

        List<Vector2Int> path = FindPath(activeTeam.currentTile, target);
        if (path == null || path.Count == 0)
        {
            activeTeam.CancelMovement();
            notice = "无法到达该位置。";
            return false;
        }

        activeTeam.movePath = path;
        float estimatedSeconds = path.Count * TileMoveSeconds;
        // 立即迈出第一步，消除响应延迟
        BeginStep(activeTeam);
        notice = $"正在前往目的地，预计耗时 {estimatedSeconds:0.0} 秒。";
        return true;
    }

    private Vector2 GetCurrentMovementPosition()
    {
        if (!activeTeam.isMoving) return activeTeam.displayPos;
        float duration = Mathf.Max(0.0001f, activeTeam.stepDurationSeconds);
        float progress = Mathf.Clamp01((Time.realtimeSinceStartup - activeTeam.stepStartTime) / duration);
        return Vector2.Lerp(activeTeam.stepFromPos, activeTeam.stepToPos, progress);
    }

    private bool TryGetCurrentEdge(Vector2 position, out Vector2Int edgeFrom,
        out Vector2Int edgeTo)
    {
        edgeFrom = activeTeam.moveFromTile;
        edgeTo = activeTeam.moveToTile;
        if (edgeFrom == edgeTo) return false;

        Vector2 fromCenter = TileCenter(edgeFrom);
        Vector2 toCenter = TileCenter(edgeTo);
        float edgeLength = Vector2.Distance(fromCenter, toCenter);
        if (edgeLength <= 0.0001f) return false;
        if (Vector2.Distance(position, fromCenter) <= 0.001f ||
            Vector2.Distance(position, toCenter) <= 0.001f) return false;

        float distanceSum = Vector2.Distance(position, fromCenter) +
                            Vector2.Distance(position, toCenter);
        return Mathf.Abs(distanceSum - edgeLength) <= edgeLength * 0.01f;
    }

    private bool RedirectFromCurrentEdge(Vector2 position, Vector2Int edgeFrom,
        Vector2Int edgeTo, Vector2Int target)
    {
        List<Vector2Int> fromPath = FindPath(edgeFrom, target);
        List<Vector2Int> toPath = FindPath(edgeTo, target);
        if (fromPath == null && toPath == null)
        {
            activeTeam.CancelMovement();
            notice = "无法到达该位置。";
            return false;
        }

        Vector2 fromCenter = TileCenter(edgeFrom);
        Vector2 toCenter = TileCenter(edgeTo);
        float edgeLength = Mathf.Max(0.0001f, Vector2.Distance(fromCenter, toCenter));
        float fromFraction = Vector2.Distance(position, fromCenter) / edgeLength;
        float toFraction = Vector2.Distance(position, toCenter) / edgeLength;
        float fromCost = fromPath == null ? float.PositiveInfinity : fromFraction + fromPath.Count;
        float toCost = toPath == null ? float.PositiveInfinity : toFraction + toPath.Count;

        // 路程相同时延续原方向，避免在边线中点附近因细微浮点差异来回转向。
        bool chooseTo = toCost <= fromCost;
        Vector2Int endpoint = chooseTo ? edgeTo : edgeFrom;
        Vector2 endpointCenter = chooseTo ? toCenter : fromCenter;
        List<Vector2Int> path = chooseTo ? toPath : fromPath;
        float partialFraction = chooseTo ? toFraction : fromFraction;

        activeTeam.displayPos = position;
        activeTeam.movePath = path ?? new List<Vector2Int>();
        activeTeam.moveFromTile = chooseTo ? edgeFrom : edgeTo;
        activeTeam.moveToTile = endpoint;
        activeTeam.stepFromPos = position;
        activeTeam.stepToPos = endpointCenter;
        activeTeam.stepStartTime = Time.realtimeSinceStartup;
        activeTeam.stepDurationSeconds = Mathf.Max(0.01f, TileMoveSeconds * partialFraction);
        activeTeam.isMoving = true;

        float estimatedSeconds = (partialFraction + activeTeam.movePath.Count) * TileMoveSeconds;
        notice = $"已调整路线，预计耗时 {estimatedSeconds:0.0} 秒。";
        return true;
    }

    private static void BeginStep(PlayerTeam team)
    {
        if (team.movePath == null || team.movePath.Count == 0)
        {
            team.isMoving = false;
            return;
        }

        team.moveFromTile = team.currentTile;
        team.moveToTile = team.movePath[0];
        team.movePath.RemoveAt(0);
        team.stepFromPos = TileCenter(team.moveFromTile);
        team.stepToPos = TileCenter(team.moveToTile);
        team.stepStartTime = Time.realtimeSinceStartup;
        team.stepDurationSeconds = TileMoveSeconds;
        team.isMoving = true;
    }

    // 由纹理像素坐标反查最近的六边形地块（用与渲染一致的网格公式，无需全图扫描）
    private Vector2Int TileAtMapPoint(Vector2 p)
    {
        float radius = ProceduralWorldGenerator.HexRadius;
        float horizontalStep = ProceduralWorldGenerator.HexHorizontalStep;
        float verticalStep = ProceduralWorldGenerator.HexVerticalStep;
        int column = Mathf.Clamp(Mathf.RoundToInt((p.x - radius) / horizontalStep),
            0, world.width - 1);
        float rowOffset = (column & 1) == 1 ? 0.5f : 0f;
        int row = Mathf.Clamp(Mathf.RoundToInt(
                (p.y - radius) / verticalStep - rowOffset),
            0, world.height - 1);

        // 在相邻格子中找中心距离最近的一个
        Vector2Int best = new Vector2Int(column, row);
        float bestDist = (TileCenter(best) - p).sqrMagnitude;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int tx = column + dx;
                int ty = row + dy;
                if (tx < 0 || tx >= world.width || ty < 0 || ty >= world.height) continue;
                Vector2Int candidate = new Vector2Int(tx, ty);
                float d = (TileCenter(candidate) - p).sqrMagnitude;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = candidate;
                }
            }
        }

        return best;
    }

    private void AdvanceMovement(PlayerTeam team)
    {
        if (!team.isMoving)
        {
            return;
        }

        float t = Mathf.Clamp01((Time.realtimeSinceStartup - team.stepStartTime) /
                                Mathf.Max(0.0001f, team.stepDurationSeconds));
        // 严格沿两个六边形中心的直线移动
        team.displayPos = Vector2.Lerp(team.stepFromPos, team.stepToPos, t);

        if (t >= 1f)
        {
            team.currentTile = team.moveToTile;
            team.displayPos = team.stepToPos;
            StopPlayerGatheringIfUnavailable(team);

            if (team.movePath == null || team.movePath.Count == 0)
            {
                team.isMoving = false;
                ContextActionType action = team.pendingContextAction;
                WorldLocation locationInteraction = team.pendingLocationInteraction;
                MapWarband warbandInteraction = team.pendingWarbandInteraction;
                team.ClearOrder();
                if (locationInteraction != null && world.locations.Contains(locationInteraction) &&
                    team.currentTile == locationInteraction.tile)
                {
                    PerformLocationContextAction(locationInteraction, action, team);
                    return;
                }
                if (warbandInteraction != null && mapWarbands.Contains(warbandInteraction))
                {
                    PerformWarbandContextAction(warbandInteraction, action, team);
                    return;
                }
                if (action != ContextActionType.None &&
                    (locationInteraction != null || warbandInteraction != null))
                {
                    notice = "交互目标已经消失，行动已取消。";
                    return;
                }

                WorldLocation arrived = world.locations.Find(location =>
                    location != null && location.tile == team.currentTile);
                notice = arrived != null && arrived.type == WorldLocationType.Gathering
                    ? $"{team.Name} 已到达 {arrived.name}，可以开始采集。"
                    : $"{team.Name} 已到达目的地。";
            }
            else
            {
                BeginStep(team);
            }
        }
    }

    private bool IsPassable(Vector2Int tile)
    {
        if (tile.x < 0 || tile.x >= world.width || tile.y < 0 || tile.y >= world.height)
        {
            return false;
        }

        TerrainType terrain = world.terrain[tile.y * world.width + tile.x];
        return !ProceduralWorldGenerator.IsWater(terrain);
    }

    private List<Vector2Int> FindPath(Vector2Int start, Vector2Int goal)
    {
        if (!IsPassable(goal))
        {
            return null;
        }

        var previous = new Dictionary<Vector2Int, Vector2Int>();
        var visited = new HashSet<Vector2Int> { start };
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            Vector2Int current = queue.Dequeue();
            if (current == goal)
            {
                var path = new List<Vector2Int>();
                Vector2Int cursor = goal;
                while (!cursor.Equals(start))
                {
                    path.Add(cursor);
                    cursor = previous[cursor];
                }
                path.Reverse();
                return path;
            }

            foreach (Vector2Int direction in GetNeighborDirections(current.x))
            {
                Vector2Int next = current + direction;
                if (visited.Contains(next) || !IsPassable(next))
                {
                    continue;
                }

                visited.Add(next);
                previous[next] = current;
                queue.Enqueue(next);
            }
        }

        return null;
    }

    private static Vector2Int[] GetNeighborDirections(int column)
    {
        return (column & 1) == 0
            ? new[]
            {
                new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(-1, 0),
                new Vector2Int(-1, -1), new Vector2Int(0, -1), new Vector2Int(1, -1)
            }
            : new[]
            {
                new Vector2Int(1, 1), new Vector2Int(0, 1), new Vector2Int(-1, 1),
                new Vector2Int(-1, 0), new Vector2Int(0, -1), new Vector2Int(1, 0)
            };
    }

    private Rect GetMapRect(Rect viewport)
    {
        float worldScreenSpan = GetWorldScreenSpan();
        float mapWidth = viewport.width * worldScreenSpan * zoom;
        float textureAspect = world.texture.height / (float)world.texture.width;
        Vector2 mapSize = new Vector2(mapWidth, mapWidth * textureAspect);
        Vector2 origin = (viewport.size - mapSize) * 0.5f + pan;
        return new Rect(origin, mapSize);
    }

    private Vector2 TileToMapPoint(Vector2 tile, Rect mapRect)
    {
        Vector2 center = TileCenter(tile);
        float centerX = center.x;
        float centerY = center.y;
        return new Vector2(
            mapRect.x + centerX / world.texture.width * mapRect.width,
            mapRect.y + (1f - centerY / world.texture.height) * mapRect.height);
    }

    // 六边形地块中心在“纹理像素坐标”中的位置（与地图生成器使用同一公式）
    private static Vector2 TileCenter(Vector2 tile)
    {
        float radius = ProceduralWorldGenerator.HexRadius;
        float centerX = radius + tile.x * ProceduralWorldGenerator.HexHorizontalStep;
        float centerY = radius +
                        (tile.y + (((int)tile.x & 1) == 1 ? 0.5f : 0f)) *
                        ProceduralWorldGenerator.HexVerticalStep;
        return new Vector2(centerX, centerY);
    }

    // 将纹理像素坐标转换为屏幕坐标
    private Vector2 MapPointToScreen(Vector2 mapPoint, Rect mapRect)
    {
        return new Vector2(
            mapRect.x + mapPoint.x / world.texture.width * mapRect.width,
            mapRect.y + (1f - mapPoint.y / world.texture.height) * mapRect.height);
    }

    // 将屏幕坐标转换为纹理像素坐标
    private Vector2 ScreenToMapPoint(Vector2 screenPoint, Rect mapRect)
    {
        return new Vector2(
            (screenPoint.x - mapRect.x) / mapRect.width * world.texture.width,
            (1f - (screenPoint.y - mapRect.y) / mapRect.height) * world.texture.height);
    }

    private void CenterOnPlayer(Rect viewport)
    {
        pan = Vector2.zero;
        Rect unpannedMap = GetMapRect(viewport);
        Vector2 playerPoint = MapPointToScreen(activeTeam.displayPos, unpannedMap);
        pan = viewport.size * 0.5f - playerPoint;
        pan = ClampPan(pan, viewport);
    }

    private Vector2 ClampPan(Vector2 value, Rect viewport)
    {
        float mapWidth = viewport.width * GetWorldScreenSpan() * zoom;
        float textureAspect = world.texture.height / (float)world.texture.width;
        Vector2 mapSize = new Vector2(mapWidth, mapWidth * textureAspect);
        Vector2 overflow = mapSize - viewport.size;
        return new Vector2(
            Mathf.Clamp(value.x, -Mathf.Max(0f, overflow.x) * 0.5f, Mathf.Max(0f, overflow.x) * 0.5f),
            Mathf.Clamp(value.y, -Mathf.Max(0f, overflow.y) * 0.5f, Mathf.Max(0f, overflow.y) * 0.5f));
    }

    private void SetZoom(float value, Rect viewport)
    {
        float oldZoom = zoom;
        zoom = Mathf.Clamp(value, MinZoom, MaxZoom);
        if (Mathf.Approximately(oldZoom, zoom)) return;
        pan *= zoom / oldZoom;
        pan = ClampPan(pan, viewport);
    }

    private float GetWorldScreenSpan()
    {
        return BaseWorldScreenSpan * (world.width / BaseWorldWidth);
    }

    private Vector2 FindPlayerSpawn()
    {
        if (world.playerSpawnTile.HasValue)
        {
            Vector2Int spawn = world.playerSpawnTile.Value;
            return new Vector2(spawn.x, spawn.y);
        }

        foreach (WorldLocation location in world.locations)
        {
            if (!location.IsSettlement) continue;

            for (int radius = 2; radius <= 6; radius++)
            {
                for (int y = -radius; y <= radius; y++)
                {
                    for (int x = -radius; x <= radius; x++)
                    {
                        int tileX = Mathf.Clamp(location.tile.x + x, 0, world.width - 1);
                        int tileY = Mathf.Clamp(location.tile.y + y, 0, world.height - 1);
                        TerrainType terrain = world.terrain[tileY * world.width + tileX];
                        if (!ProceduralWorldGenerator.IsWater(terrain))
                        {
                            return new Vector2(tileX, tileY);
                        }
                    }
                }
            }

            return location.tile;
        }

        return new Vector2(world.width * 0.5f, world.height * 0.5f);
    }

    private void EnsureStyles()
    {
        headingStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 21,
            fontStyle = FontStyle.Bold,
            wordWrap = true,
            normal = { textColor = new Color(0.96f, 0.92f, 0.79f) }
        };
        labelStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            wordWrap = true,
            normal = { textColor = new Color(0.86f, 0.75f, 0.47f) }
        };
        smallStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            wordWrap = true,
            normal = { textColor = new Color(0.68f, 0.72f, 0.65f) }
        };
        // 装备详情里每行一个条目（符文、共鸣等），必须单行显示，换行会被行高裁掉后半段。
        detailLineStyle ??= new GUIStyle(smallStyle)
        {
            wordWrap = false,
            clipping = TextClipping.Overflow
        };
        materialStyle ??= new GUIStyle(smallStyle)
        {
            richText = true,
            wordWrap = true
        };
        buttonStyle ??= FantasyUITheme.CreateButtonStyle(14, TextAnchor.MiddleLeft);
        if (mapInfoButtonStyle == null)
        {
            mapInfoButtonStyle = FantasyUITheme.CreateButtonStyle(13);
            mapInfoButtonStyle.padding = new RectOffset(5, 5, 2, 2);
        }
        mapLabelStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.white }
        };
        playerLabelStyle ??= new GUIStyle(mapLabelStyle)
        {
            fontSize = 13,
            normal = { textColor = new Color(0.84f, 1f, 0.91f) }
        };
        tabStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(0.62f, 0.68f, 0.63f) },
            hover = { textColor = Color.white },
            active = { textColor = Color.white }
        };
        activeTabStyle ??= new GUIStyle(tabStyle)
        {
            normal = { textColor = new Color(0.91f, 0.74f, 0.38f) },
            hover = { textColor = new Color(1f, 0.86f, 0.52f) }
        };
        navigationTabStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color32(70, 51, 31, 255) },
            hover = { textColor = new Color32(45, 31, 17, 255) },
            active = { textColor = new Color32(45, 31, 17, 255) }
        };
        activeNavigationTabStyle ??= new GUIStyle(navigationTabStyle)
        {
            normal = { textColor = new Color32(45, 31, 17, 255) },
            hover = { textColor = new Color32(36, 23, 12, 255) }
        };
        navigationIconLabelStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = FantasyUITheme.Text }
        };
        settingsToggleStyle ??= new GUIStyle(GUI.skin.toggle)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            normal = { textColor = FantasyUITheme.Text },
            hover = { textColor = Color.white },
            active = { textColor = FantasyUITheme.Text }
        };
        characterRowNameStyle ??= new GUIStyle(labelStyle)
        {
            alignment = TextAnchor.MiddleCenter, fontSize = 12, wordWrap = false,
            normal = { textColor = new Color32(74, 49, 24, 255) }
        };
        characterRowDetailStyle ??= new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleCenter, fontSize = 11, wordWrap = false,
            normal = { textColor = new Color32(91, 65, 37, 255) }
        };
        catalogRowStyle ??= new GUIStyle(tabStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(12, 8, 0, 0)
        };
        catalogActiveRowStyle ??= new GUIStyle(activeTabStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(12, 8, 0, 0)
        };
    }

    private static Rect PixelRect(float x, float y, float width, float height)
    {
        return new Rect(Mathf.Round(x), Mathf.Round(y), Mathf.Round(width), Mathf.Round(height));
    }

    private static Texture2D MakeSolidTexture(Color color)
    {
        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }

    private static Texture2D MakeRadialGlowTexture(int size)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float center = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(
                    new Vector2(x, y), new Vector2(center, center)) / center;
                float alpha = Mathf.Clamp01(1f - distance);
                alpha = alpha * alpha * 0.9f;
                texture.SetPixel(x, y, new Color(1f, 0.82f, 0.42f, alpha));
            }
        }
        texture.Apply();
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        return texture;
    }

    private static Texture2D MakeSettlementIcon(bool city)
    {
        var texture = NewIconTexture();
        Color outline = new Color32(54, 39, 27, 255);
        Color wall = city ? new Color32(228, 205, 143, 255) : new Color32(202, 170, 105, 255);
        Color roof = new Color32(116, 54, 39, 255);

        Fill(texture, 4, 3, 24, 4, outline);
        Fill(texture, 6, 7, 20, 12, wall);
        Fill(texture, 3, 19, 26, 3, outline);
        Fill(texture, 5, 22, 22, 3, roof);
        Fill(texture, 8, 10, 4, 5, outline);
        Fill(texture, 20, 10, 4, 5, outline);
        Fill(texture, 14, 7, 4, 8, outline);

        if (city)
        {
            Fill(texture, 2, 7, 6, 15, wall);
            Fill(texture, 24, 7, 6, 15, wall);
            Fill(texture, 1, 22, 8, 4, roof);
            Fill(texture, 23, 22, 8, 4, roof);
        }

        texture.Apply();
        return texture;
    }

    private static Texture2D MakeLandmarkIcon()
    {
        var texture = NewIconTexture();
        Color dark = new Color32(57, 30, 29, 255);
        Color red = new Color32(177, 65, 52, 255);
        for (int i = 0; i < 12; i++)
        {
            Fill(texture, 15 - i, 5 + i, 2 + i * 2, 2, dark);
        }
        Fill(texture, 12, 11, 8, 12, red);
        Fill(texture, 15, 8, 2, 18, dark);
        Fill(texture, 8, 15, 18, 2, dark);
        texture.Apply();
        return texture;
    }

    private static Texture2D MakeGatheringIcon()
    {
        var texture = NewIconTexture();
        Color outline = new Color32(31, 47, 34, 255);
        Color leaf = new Color32(78, 157, 86, 255);
        Color ore = new Color32(205, 172, 92, 255);
        Fill(texture, 14, 4, 4, 24, outline);
        Fill(texture, 7, 7, 8, 5, leaf);
        Fill(texture, 17, 10, 8, 5, leaf);
        Fill(texture, 5, 18, 10, 7, outline);
        Fill(texture, 7, 20, 6, 4, ore);
        Fill(texture, 18, 19, 8, 6, outline);
        Fill(texture, 20, 21, 4, 3, ore);
        texture.Apply();
        return texture;
    }

    private static Texture2D MakePlayerIcon()
    {
        var texture = NewIconTexture();
        Color outline = new Color32(20, 37, 34, 255);
        Color cloth = new Color32(76, 196, 154, 255);
        Color steel = new Color32(209, 229, 216, 255);
        Fill(texture, 11, 4, 10, 7, outline);
        Fill(texture, 13, 6, 6, 5, steel);
        Fill(texture, 8, 11, 16, 14, outline);
        Fill(texture, 10, 13, 12, 10, cloth);
        Fill(texture, 14, 1, 4, 5, outline);
        Fill(texture, 6, 25, 20, 3, outline);
        texture.Apply();
        return texture;
    }

    private static Texture2D MakeProductionCharacterIcon()
    {
        var texture = NewIconTexture();
        Color outline = new Color32(35, 31, 24, 255);
        Color metal = new Color32(205, 174, 106, 255);
        Color wood = new Color32(129, 84, 46, 255);
        Fill(texture, 5, 7, 22, 4, outline);
        Fill(texture, 7, 8, 18, 2, metal);
        Fill(texture, 9, 5, 4, 8, outline);
        Fill(texture, 10, 6, 2, 6, metal);
        Fill(texture, 19, 5, 4, 8, outline);
        Fill(texture, 20, 6, 2, 6, metal);
        Fill(texture, 14, 10, 4, 13, outline);
        Fill(texture, 15, 11, 2, 10, wood);
        Fill(texture, 8, 20, 16, 4, outline);
        Fill(texture, 10, 21, 12, 2, metal);
        Fill(texture, 11, 24, 10, 3, outline);
        Fill(texture, 13, 25, 6, 1, wood);
        texture.Apply();
        return texture;
    }

    private Texture2D LoadUnitPortraitTexture(GameUnit unit, string portraitId)
    {
        string slug = UnitPortraitSlug(portraitId);
        string folder = UnitPortraitFolder(unit);
        if (!string.IsNullOrEmpty(slug) && !string.IsNullOrEmpty(folder))
        {
            Texture2D texture = Resources.Load<Texture2D>(
                "UI/Units/" + folder + "/unit_portrait_" + slug);
            if (texture != null)
            {
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Bilinear;
                return texture;
            }
        }

        Texture2D procedural = MakeUnitPortrait(unit);
        generatedUnitPortraits.Add(procedural);
        return procedural;
    }

    private static string UnitPortraitFolder(GameUnit unit)
    {
        if (unit == null) return string.Empty;
        switch (unit.race)
        {
            case UnitRace.Human: return "Human";
            case UnitRace.Elf: return "Elf";
            case UnitRace.Dwarf: return "Dwarf";
            default: return string.Empty;
        }
    }

    private static string UnitPortraitSlug(string portraitId)
    {
        switch (portraitId)
        {
            case "human_militia": return "human_1_militia";
            case "human_skirmisher": return "human_1_skirmisher";
            case "human_thug": return "human_1_thug";
            case "guard_001": return "human_2_guard";
            case "archer_001": return "human_2_archer";
            case "human_legion_infantry": return "human_2_legion_infantry";
            case "human_pikeman": return "human_3_pikeman";
            case "human_ranger": return "human_3_ranger";
            case "human_musketeer": return "human_3_musketeer";
            case "human_crusader": return "human_4_crusader";
            case "human_catapult": return "human_4_catapult";
            case "human_royal_griffin": return "human_4_royal_griffin";
            case "human_priest": return "human_5_priest";
            case "human_spellblade": return "human_5_spellblade";
            case "human_shadow_assassin": return "human_5_shadow_assassin";
            case "human_templar_knight": return "human_6_templar_knight";
            case "human_artillery_mage": return "human_6_artillery_mage";
            case "human_champion_swordsman": return "human_6_champion_swordsman";
            case "human_battle_angel": return "human_7_battle_angel";
            case "human_arcane_guardian": return "human_7_arcane_guardian";
            case "human_dragon_knight": return "human_7_dragon_knight";
            case "elf_scout": return "elf_1_scout";
            case "elf_sprite": return "elf_1_sprite";
            case "elf_fairy": return "elf_1_fairy";
            case "elf_young_warrior": return "elf_2_young_warrior";
            case "elf_forest_wolf": return "elf_2_forest_wolf";
            case "elf_charm_witch": return "elf_2_charm_witch";
            case "elf_centaur": return "elf_3_centaur";
            case "elf_warrior": return "elf_3_warrior";
            case "elf_huntress": return "elf_3_huntress";
            case "elf_treant": return "elf_4_treant";
            case "elf_raven_prophet": return "elf_4_raven_prophet";
            case "elf_nature_spirit": return "elf_4_nature_spirit";
            case "elf_war_dancer": return "elf_5_war_dancer";
            case "elf_elementalist": return "elf_5_elementalist";
            case "elf_stag_knight": return "elf_5_stag_knight";
            case "elf_mountain_giant": return "elf_6_mountain_giant";
            case "elf_wind_guardian": return "elf_6_wind_guardian";
            case "elf_unicorn": return "elf_6_unicorn";
            case "elf_ancient_treant": return "elf_7_ancient_treant";
            case "elf_moon_dragon": return "elf_7_moon_dragon";
            case "elf_dream_guardian": return "elf_7_dream_guardian";
            case "dwarf_miner": return "dwarf_1_miner";
            case "dwarf_probe_robot": return "dwarf_1_probe_robot";
            case "dwarf_hound": return "dwarf_1_hound";
            case "dwarf_warrior": return "dwarf_2_warrior";
            case "dwarf_gunner": return "dwarf_2_gunner";
            case "dwarf_mine_cart": return "dwarf_2_mine_cart";
            case "dwarf_spider": return "dwarf_3_spider";
            case "dwarf_cannon": return "dwarf_3_cannon";
            case "dwarf_balloon": return "dwarf_3_balloon";
            case "dwarf_longbeard": return "dwarf_4_longbeard";
            case "dwarf_demolitionist": return "dwarf_4_demolitionist";
            case "dwarf_rune_warrior": return "dwarf_4_rune_warrior";
            case "dwarf_giant_butcher": return "dwarf_5_giant_butcher";
            case "dwarf_firework": return "dwarf_5_firework";
            case "dwarf_nanobot": return "dwarf_5_nanobot";
            case "dwarf_steam_tank": return "dwarf_6_steam_tank";
            case "dwarf_hammerer": return "dwarf_6_hammerer";
            case "dwarf_steel_ram": return "dwarf_6_steel_ram";
            case "dwarf_airship": return "dwarf_7_airship";
            case "dwarf_alchemy_giant": return "dwarf_7_alchemy_giant";
            case "dwarf_war_mountain": return "dwarf_7_war_mountain";
            default: return string.Empty;
        }
    }

    private void ReleaseUnitPortrait(Texture2D portrait)
    {
        if (portrait == null) return;
        if (generatedUnitPortraits.Remove(portrait))
        {
            Destroy(portrait);
        }
    }

    private static string UnitPortraitKey(GameUnit unit)
    {
        // 营地给每支编队追加 @营地编号，以便结算战损。立绘只按原兵种查找和缓存。
        string id = unit.id ?? unit.displayName ?? "unknown";
        int suffix = id.IndexOf('@');
        return suffix > 0 ? id.Substring(0, suffix) : id;
    }

    private Texture2D GetUnitPortrait(GameUnit unit)
    {
        if (unit == null) return panelLightTexture;

        string key = UnitPortraitKey(unit);
        if (unitPortraitCache.TryGetValue(key, out Texture2D cached))
        {
            return cached;
        }

        Texture2D portrait = LoadUnitPortraitTexture(unit, key);
        unitPortraitCache[key] = portrait;
        return portrait;
    }

    private Texture2D GetSkillIcon(GameSkill skill)
    {
        if (skill == null) return panelLightTexture;

        string key = skill.id ?? skill.displayName ?? "unknown";
        if (skillIconCache.TryGetValue(key, out Texture2D cached))
        {
            return cached;
        }

        Texture2D icon = MakeSkillIcon(skill);
        skillIconCache[key] = icon;
        return icon;
    }

    private Texture2D GetEquipmentIcon(EquipmentDefinition definition)
    {
        if (definition == null) return panelLightTexture;

        string key = definition.id ?? definition.displayName ?? "equipment";
        if (equipmentIconCache.TryGetValue(key, out Texture2D cached) && cached != null)
        {
            return cached;
        }

        Texture2D icon = LoadEquipmentResourceIcon(definition);
        if (icon != null)
        {
            equipmentResourceIcons.Add(icon);
        }
        else
        {
            icon = MakeEquipmentIcon(definition);
        }
        equipmentIconCache[key] = icon;
        return icon;
    }

    private Texture2D GetItemIcon(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return null;
        if (itemIconCache.TryGetValue(itemId, out Texture2D cached)) return cached;

        bool rune = itemId.StartsWith("rune_", System.StringComparison.Ordinal);
        if (!rune && !itemId.StartsWith("gem_", System.StringComparison.Ordinal) &&
            !itemId.StartsWith("raw_gem_", System.StringComparison.Ordinal)) return null;

        string folder = rune ? "Runes" : "Gems";
        Texture2D icon = Resources.Load<Texture2D>($"{folder}/{itemId}");
        if (!rune && icon == null && GemRegistry.Find(itemId) is GemDefinition definition)
        {
            icon = MakeGemIcon(definition.color);
            generatedGemIcons.Add(icon);
        }
        itemIconCache[itemId] = icon;
        return icon;
    }

    private static Texture2D LoadEquipmentResourceIcon(EquipmentDefinition definition)
    {
        if (definition == null) return null;

        string resourceName = definition.id switch
        {
            "rusty_dagger_001" => "rusty_dagger",
            "doc_dagger_01_bone" => "bone_dagger",
            "doc_dagger_02" => "hunters_dagger",
            "doc_dagger_04_mist" => "mist_dagger",
            "doc_dagger_03" => "snake_fang_dagger",
            "doc_dagger_03_crow" => "crow_beak_dagger",
            "doc_dagger_04" => "shadow_stitch_dagger",
            "doc_dagger_04_throat" => "throat_cutter_dagger",
            "doc_dagger_05" => "blood_rose_dagger",
            "doc_dagger_05_owl" => "owl_eye_dagger",
            "doc_dagger_06" => "faceless_dagger",
            "doc_dagger_06_skinner" => "skinner_dagger",
            "doc_dagger_07" => "thousand_faces_dagger",
            "doc_dagger_07_moonfall" => "moonfall_dagger",
            "iron_sword_001" => "iron_sword",
            "doc_sword_01_short" => "short_sword",
            "doc_sword_02" => "broad_sword",
            "doc_sword_02_long" => "long_sword",
            "doc_sword_03" => "frost_pattern_sword",
            "doc_sword_03_saber" => "horse_cutter_saber",
            "doc_sword_04" => "dawn_blade",
            "doc_sword_04_dusk" => "dusk_sword",
            "doc_sword_05" => "dragonflame_sword",
            "doc_sword_05_lionheart" => "lionheart_sword",
            "doc_sword_06" => "ashbringer_sword",
            "doc_sword_06_oath" => "oath_victory_sword",
            "doc_sword_07" => "kings_sword",
            "doc_sword_07_ragnarok" => "ragnarok_sword",
            "doc_battleaxe_woodcutter" => "battleaxe_woodcutter",
            "doc_battleaxe_hatchet" => "battleaxe_hatchet",
            "doc_battleaxe_war" => "battleaxe_war",
            "doc_battleaxe_wavebreaker" => "battleaxe_wavebreaker",
            "doc_battleaxe_rocksplitter" => "battleaxe_rocksplitter",
            "doc_battleaxe_mountain" => "battleaxe_mountain",
            "doc_battleaxe_bloodthirst" => "battleaxe_bloodthirst",
            "doc_battleaxe_fury" => "battleaxe_fury",
            "doc_battleaxe_skullcrusher" => "battleaxe_skullcrusher",
            "doc_battleaxe_northern" => "battleaxe_northern",
            "doc_battleaxe_bloodfang" => "battleaxe_bloodfang",
            "doc_battleaxe_calamity" => "battleaxe_calamity",
            "doc_battleaxe_skyswallow" => "battleaxe_skyswallow",
            "doc_battleaxe_worldrend" => "battleaxe_worldrend",
            "doc_warhammer_stone" => "warhammer_stone",
            "doc_warhammer_mace" => "warhammer_mace",
            "doc_warhammer_iron" => "warhammer_iron",
            "doc_warhammer_gatebreaker" => "warhammer_gatebreaker",
            "doc_warhammer_landslide" => "warhammer_landslide",
            "doc_warhammer_earthsplitter" => "warhammer_earthsplitter",
            "doc_warhammer_thunder" => "warhammer_thunder",
            "doc_warhammer_starbreaker" => "warhammer_starbreaker",
            "doc_warhammer_mountainshaker" => "warhammer_mountainshaker",
            "doc_warhammer_heavypressure" => "warhammer_heavypressure",
            "doc_warhammer_titan" => "warhammer_titan",
            "doc_warhammer_heartshatter" => "warhammer_heartshatter",
            "doc_warhammer_doomfall" => "warhammer_doomfall",
            "doc_warhammer_starfall" => "warhammer_starfall",
            "doc_spear_wood" => "spear_wood",
            "doc_spear_harpoon" => "spear_harpoon",
            "doc_spear_hunter" => "spear_hunter",
            "doc_spear_short" => "spear_short",
            "doc_spear_cavalry" => "spear_cavalry",
            "doc_spear_dragontooth" => "spear_dragontooth",
            "doc_spear_skyripper" => "spear_skyripper",
            "doc_spear_soulseal" => "spear_soulseal",
            "doc_spear_dragonslayer" => "spear_dragonslayer",
            "doc_spear_griffin" => "spear_griffin",
            "doc_spear_frost" => "spear_frost",
            "doc_spear_unbreakable" => "spear_unbreakable",
            "doc_spear_gungnir" => "spear_gungnir",
            "doc_spear_eternal" => "spear_eternal",
            EquipmentRegistry.HunterBowId => "bow_hunter",
            "doc_bow_short" => "bow_short",
            "doc_bow_long" => "bow_long",
            "doc_bow_birch" => "bow_birch",
            "doc_bow_horn" => "bow_horn",
            "doc_bow_war" => "bow_war",
            "doc_bow_cloudpiercer" => "bow_cloudpiercer",
            "doc_bow_windchaser" => "bow_windchaser",
            "doc_bow_moonfall" => "bow_moonfall",
            "doc_bow_frost" => "bow_frost",
            "doc_bow_armybreaker" => "bow_armybreaker",
            "doc_bow_sunpiercer" => "bow_sunpiercer",
            "doc_bow_elvenking" => "bow_elvenking",
            "doc_bow_starchaser" => "bow_starchaser",
            "doc_crossbow_hand" => "crossbow_hand",
            "doc_crossbow_hunter" => "crossbow_hunter",
            "doc_crossbow_repeating" => "crossbow_repeating",
            "doc_crossbow_heavy" => "crossbow_heavy",
            "doc_crossbow_armorpiercer" => "crossbow_armorpiercer",
            "doc_crossbow_power" => "crossbow_power",
            "doc_crossbow_soulchaser" => "crossbow_soulchaser",
            "doc_crossbow_rainstorm" => "crossbow_rainstorm",
            "doc_crossbow_citylink" => "crossbow_citylink",
            "doc_crossbow_stonesplitter" => "crossbow_stonesplitter",
            "doc_crossbow_soullock" => "crossbow_soullock",
            "doc_crossbow_eagleeye" => "crossbow_eagleeye",
            "doc_crossbow_dragonslayer" => "crossbow_dragonslayer",
            "doc_crossbow_shadow" => "crossbow_shadow",
            "doc_musket_flint" => "musket_flint",
            "doc_musket_bird" => "musket_bird",
            "doc_musket_long" => "musket_long",
            "doc_musket_double" => "musket_double",
            "doc_musket_demonhunter" => "musket_demonhunter",
            "doc_musket_repeating" => "musket_repeating",
            "doc_musket_burst" => "musket_burst",
            "doc_musket_thunder" => "musket_thunder",
            "doc_musket_dragonbreath" => "musket_dragonbreath",
            "doc_musket_annihilation" => "musket_annihilation",
            "doc_musket_silverbullet" => "musket_silverbullet",
            "doc_musket_deathwhisper" => "musket_deathwhisper",
            "doc_musket_endtimes" => "musket_endtimes",
            "doc_musket_judgment" => "musket_judgment",
            "doc_cannon_mortar" => "cannon_mortar",
            "doc_cannon_swivel" => "cannon_swivel",
            "doc_cannon_iron" => "cannon_iron",
            "doc_cannon_long" => "cannon_long",
            "doc_cannon_siege" => "cannon_siege",
            "doc_cannon_howitzer" => "cannon_howitzer",
            "doc_cannon_thunder" => "cannon_thunder",
            "doc_cannon_landslide" => "cannon_landslide",
            "doc_cannon_dragonroar" => "cannon_dragonroar",
            "doc_cannon_earthsplitter" => "cannon_earthsplitter",
            "doc_cannon_sunset" => "cannon_sunset",
            "doc_cannon_divinepunishment" => "cannon_divinepunishment",
            "doc_cannon_doomsbell" => "cannon_doomsbell",
            "doc_cannon_requiem" => "cannon_requiem",
            "doc_staff_apprentice" => "staff_apprentice",
            "doc_staff_wood" => "staff_wood",
            "doc_staff_oak" => "staff_oak",
            "doc_staff_elemental" => "staff_elemental",
            "doc_staff_crystal" => "staff_crystal",
            "doc_staff_sage" => "staff_sage",
            "doc_staff_moonlight" => "staff_moonlight",
            "doc_staff_starspeech" => "staff_starspeech",
            "doc_staff_voodoo" => "staff_voodoo",
            "doc_staff_chaos" => "staff_chaos",
            "doc_staff_myriad" => "staff_myriad",
            "doc_staff_silence" => "staff_silence",
            "doc_staff_archmage" => "staff_archmage",
            "doc_staff_world" => "staff_world",
            "doc_beast_boar" => "beast_boar",
            "doc_beast_wolf" => "beast_wolf",
            "doc_beast_bear" => "beast_bear",
            "doc_beast_eagle" => "beast_eagle",
            "doc_beast_lion" => "beast_lion",
            "doc_beast_python" => "beast_python",
            "doc_beast_frostwolf" => "beast_frostwolf",
            "doc_beast_crocodile" => "beast_crocodile",
            "doc_beast_wyvern" => "beast_wyvern",
            "doc_beast_nightmare" => "beast_nightmare",
            "doc_beast_leviathan" => "beast_leviathan",
            "doc_beast_fenrir" => "beast_fenrir",
            "doc_beast_dragon" => "beast_dragon",
            "doc_beast_behemoth" => "beast_behemoth",
            _ => string.Empty
        };
        // 护甲、饰品等没有英文资源名的装备，文件名由 EquipmentIconCatalog 查表得到，
        // 与文件夹一起组成 equipments/<类型文件夹>/<英文名> 的资源路径。
        if (string.IsNullOrWhiteSpace(resourceName) &&
            EquipmentIconCatalog.TryGetArmorSlug(definition.category, definition.displayName,
                out string catalogSlug))
        {
            resourceName = catalogSlug;
        }
        if (string.IsNullOrWhiteSpace(resourceName)) return null;

        string iconPath = $"equipments/{EquipmentIconCatalog.Folder(definition.category)}/" +
            resourceName;
        Texture2D texture = Resources.Load<Texture2D>(iconPath);
        if (texture != null)
        {
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
        }
        return texture;
    }

    private static Texture2D MakeEquipmentIcon(EquipmentDefinition definition)
    {
        Texture2D texture = NewIconTexture();
        Color frame = new Color32(55, 48, 38, 255);
        Color background = new Color32(35, 38, 35, 255);
        Color main = definition == null ? new Color32(150, 150, 145, 255) : definition.color;
        if (main.a <= 0.01f) main = new Color32(170, 170, 160, 255);
        Color shadow = new Color(main.r * 0.55f, main.g * 0.55f, main.b * 0.55f, 1f);

        Fill(texture, 0, 0, 32, 32, background);
        Fill(texture, 1, 1, 30, 2, frame);
        Fill(texture, 1, 29, 30, 2, frame);
        Fill(texture, 1, 1, 2, 30, frame);
        Fill(texture, 29, 1, 2, 30, frame);

        EquipmentType type = definition?.type ?? EquipmentType.Unassigned;
        switch (type)
        {
            case EquipmentType.Weapon:
                Fill(texture, 14, 4, 4, 20, shadow);
                Fill(texture, 15, 4, 2, 18, main);
                Fill(texture, 8, 22, 16, 3, frame);
                Fill(texture, 12, 25, 8, 3, main);
                Fill(texture, 10, 21, 12, 2, frame);
                break;
            case EquipmentType.Armor:
                Fill(texture, 9, 6, 14, 4, main);
                Fill(texture, 6, 10, 20, 13, shadow);
                Fill(texture, 9, 10, 14, 14, main);
                Fill(texture, 4, 12, 5, 9, frame);
                Fill(texture, 23, 12, 5, 9, frame);
                Fill(texture, 12, 23, 8, 4, frame);
                break;
            case EquipmentType.Helmet:
                Fill(texture, 7, 8, 18, 13, shadow);
                Fill(texture, 10, 5, 12, 5, main);
                Fill(texture, 9, 10, 14, 9, main);
                Fill(texture, 12, 16, 8, 6, frame);
                Fill(texture, 5, 20, 22, 3, frame);
                break;
            case EquipmentType.Shield:
                Fill(texture, 7, 5, 18, 19, shadow);
                Fill(texture, 10, 8, 12, 13, main);
                Fill(texture, 14, 7, 4, 15, frame);
                Fill(texture, 9, 13, 14, 4, frame);
                Fill(texture, 12, 24, 8, 3, main);
                break;
            case EquipmentType.Accessory:
                Fill(texture, 9, 7, 14, 4, frame);
                Fill(texture, 7, 10, 4, 12, main);
                Fill(texture, 21, 10, 4, 12, main);
                Fill(texture, 10, 20, 12, 4, shadow);
                Fill(texture, 13, 12, 6, 7, main);
                Fill(texture, 14, 13, 4, 5, frame);
                break;
            default:
                Fill(texture, 7, 7, 18, 18, shadow);
                Fill(texture, 11, 11, 10, 10, main);
                break;
        }

        texture.Apply();
        return texture;
    }

    private static Texture2D MakeGemIcon(Color gemColor)
    {
        Texture2D texture = NewIconTexture();
        Color outline = new Color(0.08f, 0.09f, 0.12f, 1f);
        Color highlight = Color.Lerp(gemColor, Color.white, 0.45f);
        Color shadow = Color.Lerp(gemColor, Color.black, 0.42f);
        Fill(texture, 0, 0, 32, 32, new Color(0.10f, 0.11f, 0.13f, 1f));
        for (int y = 4; y < 28; y++)
        {
            int halfWidth = y <= 16 ? y - 4 : 28 - y;
            int left = 16 - halfWidth;
            int width = halfWidth * 2 + 1;
            Fill(texture, left, y, width, 1, outline);
            if (width > 4)
            {
                int inset = 2;
                Fill(texture, left + inset, y, width - inset * 2, 1,
                    y < 16 ? highlight : shadow);
            }
        }
        Fill(texture, 13, 10, 5, 5, Color.Lerp(gemColor, Color.white, 0.75f));
        texture.Apply();
        return texture;
    }

    private static Texture2D MakeSkillIcon(GameSkill skill)
    {
        var texture = new Texture2D(24, 24, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        Color background = new Color(0.16f, 0.17f, 0.16f, 1f);
        Color[] pixels = new Color[texture.width * texture.height];
        for (int index = 0; index < pixels.Length; index++) pixels[index] = background;
        texture.SetPixels(pixels);

        Color frame = new Color(0.36f, 0.37f, 0.35f, 1f);
        Color accent = skill == null
            ? new Color(0.5f, 0.5f, 0.5f)
            : SkillIconColor(skill.effect);

        Fill(texture, 0, 0, 24, 2, frame);
        Fill(texture, 0, 22, 24, 2, frame);
        Fill(texture, 0, 0, 2, 24, frame);
        Fill(texture, 22, 0, 2, 24, frame);
        Fill(texture, 4, 5, 16, 14, accent);
        Fill(texture, 8, 3, 8, 18, frame);
        Fill(texture, 10, 6, 4, 12, background);

        texture.Apply();
        return texture;
    }

    private static Color SkillIconColor(BattleSkillEffect effect)
    {
        return effect switch
        {
            BattleSkillEffect.MaxHealthPercent => new Color(0.9f, 0.35f, 0.35f),
            BattleSkillEffect.MoraleBonus => new Color(0.95f, 0.75f, 0.25f),
            BattleSkillEffect.MoraleDamageOnAttack => new Color(0.85f, 0.65f, 0.15f),
            BattleSkillEffect.AttackPercent => new Color(0.9f, 0.3f, 0.2f),
            BattleSkillEffect.AttackFromMagic => new Color(0.7f, 0.35f, 0.85f),
            BattleSkillEffect.MagicDefenseFromDefense => new Color(0.35f, 0.55f, 0.9f),
            BattleSkillEffect.ShieldPercent => new Color(0.4f, 0.7f, 0.9f),
            BattleSkillEffect.PhysicalReduction => new Color(0.65f, 0.5f, 0.35f),
            BattleSkillEffect.MagicReduction => new Color(0.45f, 0.45f, 0.9f),
            BattleSkillEffect.MeleeReduction => new Color(0.6f, 0.45f, 0.3f),
            BattleSkillEffect.RangedReduction => new Color(0.4f, 0.65f, 0.55f),
            BattleSkillEffect.SpeedBonus => new Color(0.5f, 0.85f, 0.45f),
            BattleSkillEffect.MeleeCounterCount => new Color(0.85f, 0.55f, 0.3f),
            BattleSkillEffect.MeleeCounterEfficiency => new Color(0.85f, 0.6f, 0.35f),
            BattleSkillEffect.RangedCounterCount => new Color(0.4f, 0.7f, 0.75f),
            BattleSkillEffect.RangedCounterEfficiency => new Color(0.4f, 0.75f, 0.7f),
            BattleSkillEffect.MeleeAttackCount => new Color(0.8f, 0.3f, 0.3f),
            BattleSkillEffect.RangedAttackCount => new Color(0.7f, 0.4f, 0.5f),
            BattleSkillEffect.BreakthroughEfficiency => new Color(0.55f, 0.7f, 0.3f),
            BattleSkillEffect.GuardEfficiency => new Color(0.5f, 0.55f, 0.8f),
            BattleSkillEffect.MaxRecoveryRateBonus => new Color(0.8f, 0.5f, 0.7f),
            BattleSkillEffect.SkillDamage => new Color(0.75f, 0.3f, 0.75f),
            _ => new Color(0.55f, 0.55f, 0.55f)
        };
    }

    private static Texture2D MakeUnitPortrait(GameUnit unit)
    {
        var texture = new Texture2D(128, 160, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        // 缺少资源时，备用肖像也保留透明背景，避免把矩形底板算进剪影。
        texture.SetPixels(new Color[texture.width * texture.height]);

        Color outline = new Color(0.07f, 0.08f, 0.07f, 1f);
        Color skin = new Color(0.69f, 0.52f, 0.38f, 1f);
        Color shadow = new Color(0.38f, 0.29f, 0.25f, 1f);
        Color steel = new Color(0.48f, 0.52f, 0.51f, 1f);
        Color steelLight = new Color(0.68f, 0.72f, 0.69f, 1f);
        Color cloth = unit == null ? new Color(0.44f, 0.32f, 0.18f) : unit.accentColor;

        Fill(texture, 20, 14, 88, 14, outline);
        Fill(texture, 12, 28, 104, 38, outline);
        Fill(texture, 18, 32, 92, 30, cloth);
        Fill(texture, 42, 30, 44, 34, steel);
        Fill(texture, 48, 34, 32, 26, steelLight);

        Fill(texture, 42, 68, 44, 58, outline);
        Fill(texture, 47, 73, 34, 43, skin);
        Fill(texture, 47, 73, 8, 43, shadow);
        Fill(texture, 53, 88, 7, 4, outline);
        Fill(texture, 69, 88, 7, 4, outline);
        Fill(texture, 59, 76, 14, 4, shadow);

        Fill(texture, 37, 113, 54, 12, outline);
        Fill(texture, 41, 119, 46, 22, steel);
        Fill(texture, 48, 136, 32, 8, steelLight);
        Fill(texture, 59, 116, 10, 19, outline);
        if (unit != null && unit.attackMethod == AttackMethod.Ranged)
        {
            Color wood = new Color(0.50f, 0.31f, 0.15f, 1f);
            Fill(texture, 98, 73, 2, 54, steelLight);
            Fill(texture, 100, 70, 6, 5, wood);
            Fill(texture, 106, 75, 6, 7, wood);
            Fill(texture, 112, 82, 5, 13, wood);
            Fill(texture, 116, 94, 4, 16, wood);
            Fill(texture, 112, 110, 5, 12, wood);
            Fill(texture, 106, 122, 6, 7, wood);
            Fill(texture, 100, 129, 6, 5, wood);
            Fill(texture, 80, 99, 40, 3, outline);
            Fill(texture, 80, 100, 38, 1, steelLight);
        }
        else
        {
            Fill(texture, 84, 71, 13, 48, outline);
            Fill(texture, 88, 76, 5, 38, steelLight);
        }

        texture.Apply();
        return texture;
    }

    private static Texture2D NewIconTexture()
    {
        var texture = new Texture2D(32, 32, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels(new Color[32 * 32]);
        return texture;
    }

    private static void Fill(Texture2D texture, int x, int y, int width, int height, Color color)
    {
        for (int py = Mathf.Max(0, y); py < Mathf.Min(texture.height, y + height); py++)
        {
            for (int px = Mathf.Max(0, x); px < Mathf.Min(texture.width, x + width); px++)
            {
                texture.SetPixel(px, py, color);
            }
        }
    }
}
