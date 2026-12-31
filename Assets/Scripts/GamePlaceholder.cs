using System.Collections.Generic;
using System.Linq;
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
    private const int TechnologyTab = 7;
    private const int BlacksmithShortcut = 8;
    private const float NavigationGap = 6f;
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
    private GameCharacter selectedCraftsman => blacksmithWorkshop?.Artisan ?? party?.SelectedCraftsman;
    private bool playerCompanySelected;
    private MapWarband selectedMapWarband;
    private readonly List<BattleEncounter> battleEncounters = new();
    private BattleEncounter selectedEncounter;
    private BattleEncounter selectedMapEncounter;
    private bool battleViewOpen;
    private GameUnit selectedCatalogUnit;
    private int catalogPortraitTier = 1;
    private static readonly string[] CatalogGearLabels = { "弱装", "原版", "精装" };
    private static readonly string[] CatalogGearRanges = { "武装度 < 60%", "武装度 60–120%", "武装度 > 120%" };
    private UnitRace selectedCatalogRace;
    private bool catalogRaceExpanded = true;
    private bool showDetailedUnitInfo;
    private Vector2 catalogDetailScroll;
    private Vector2 unitCatalogListScroll;
    private Vector2 characterDetailScroll;
    private string selectedBlueprintId;
    private string selectedBlacksmithBlueprintId;
    private Vector2 blueprintGalleryScroll;
    private Vector2 blueprintDetailScroll;
    private int selectedBlueprintTypeFilter = -1;
    private string craftNotice;
    private int selectedBattleReportIndex = -1;
    private Vector2 battleReportScroll, battleListScroll;

    private Texture2D panelTexture;
    private Texture2D panelLightTexture;
    private Texture2D characterOptionTexture;
    private Texture2D unitListBackgroundTexture;
    private Texture2D characterPanelBackgroundTexture;
    private Texture2D accentTexture;
    private Texture2D cityTexture;
    private readonly Dictionary<SettlementRace, Texture2D> cityLayers = new();
    private Texture2D landmarkTexture;
    private Texture2D gatheringTexture;
    private Texture2D playerTexture;
    private Texture2D mapBackdropTexture;
    private Texture2D navigationTexture;
    private Texture2D navigationActiveTexture;
    private Texture2D navigationDividerTexture;
    private Texture2D navigationGlowTexture;
    private Texture2D settingsOverlayTexture;
    private Texture2D navigationMedallion;
    private Texture2D[] bottomNavigationIcons;
    private Texture2D[] rightNavigationIcons;
    private Texture2D settingsIconTexture;
    private readonly Dictionary<(string id, string variant), Texture2D> unitPortraitCache = new();
    private readonly HashSet<Texture2D> unitBusts = new();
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
            noticeUntil = Time.time + 4f;
        }
    }
    private float worldTimeSeconds;
    private int lastEconomyDay;
    private int lastFactionRecruitDay = -1;
    private int gold = 1000;
    private int missionExperience;
    private int activeBottomTab = -1;
    private int encyclopediaConcept = 0;
    private Rect bottomBarRect;
    private Rect bottomPanelRect;
    private Rect rightNavigationRect;
    private Rect bottomNavigationHitRect;
    private Rect teamShortcutBounds;
    private bool gameSettingsOpen;
    private float timeScaleBeforeSettings;
    private float settingsVolume = 0.8f;
    private bool settingsFullscreen = true;

    private bool cityInterfaceOpen;
    private bool blacksmithInterfaceOpen;
    private int selectedBlacksmithFunction = -1;
    private BlacksmithWorkshopSystem blacksmithWorkshop;
    private Vector2 gemEquipmentScroll, gemChoiceScroll;
    private string gemEquipmentId;
    // 附魔（符文镶嵌）：可一次选择多枚符文（键为背包物品 id），装备单选。
    private readonly HashSet<string> selectedBlacksmithRuneIds = new();
    private string selectedBlacksmithEquipmentItemId;
    private Vector2 blacksmithRuneScroll;
    private Vector2 blacksmithEnchantEquipmentScroll;
    private EquipmentProcessingOption selectedBlacksmithProcessingOption =
        EquipmentProcessingOption.Polish;
    private DecorationRace selectedBlacksmithDecorationRace = DecorationRace.Human;
    private string blacksmithNotice;
    private Vector2 blacksmithOperationScroll;
    private readonly Vector2[] blacksmithQueueScroll = new Vector2[BlacksmithWorkshopSystem.FunctionCount];
    private readonly Dictionary<string, int> blacksmithMaterialQualityMasks = new();
    private readonly HashSet<string> blacksmithPreferHighQualityMaterials = new();
    private int activeBuildingIndex;
    private WorldLocation cityInterfaceLocation;
    private readonly Dictionary<WorldLocation, RecruitmentBuildingSystem> cityBuildingSystems = new();
    private readonly Dictionary<WorldLocation, TavernRecruitmentSystem> tavernSystems = new();
    private int selectedRecruitmentBuildingIndex = -1;
    private string buildNotice;
    private int recruitQuantity = 1;
    private MarketGood selectedTradingGood;
    private readonly List<MarketGood> materialListings = new();
    private int marketPage;
    private string tradingNotice;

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
        "", "铁匠铺", "领主大厅", "训练场", "交易区", "建筑区", "领地", "领地事件"
    };


    private static readonly string[] EncyclopediaConcepts =
    {
        "单位", "装备", "技能", "建筑", "种族", "物品", "特质"
    };

    private void Awake()
    {
        if (openTerrainGallery)
        {
            openTerrainGallery=false;
            CreateTerrainGallery();
            return;
        }
        var resume = pendingSession;
        districtShowcase=openDistrictShowcase!=0 && resume==null;
        bool startTeam=openTeamShowcase && resume==null;
        openTeamShowcase=false;
        bool startVisitors=openVisitorShowcase && resume==null;
        openVisitorShowcase=false;
        pendingSession = null;
        bool lesson=StartWithLesson;
        StartWithLesson=false;
        if (resume == null) CreateWorld(startTeam,lesson,startVisitors);
        else resume.Apply(this);
        openDistrictShowcase=0;
        InitializeView();
        readyToSave = true;
        if(resume==null && DistrictMode && playerTeams.BaseCity!=null)
        {
            if(districtShowcase)
            {
                PopulateDistrictShowcase();
                PrepareCityView(playerTeams.BaseCity);
                if(LordSample) ResetHallPage(2);
                VisitTownBuilding(LordSample?2:AdventurePage);
            }
            else if(startTeam) PopulateTeamShowcase();
            else if(startVisitors) {PopulateVisitorShowcase();OpenBaseBlacksmith();}
            else OpenBaseBlacksmith();
        }
    }

    private void CreateWorld(bool startTeam = false, bool lesson = false,bool startVisitors=false)
    {
        BattleReportStore.RestoreReports(null);
        CharacterNameRegistry.usedNames.Clear();
        var legacy = pendingLegacy;
        pendingLegacy = null;
        CityEconomy.GameDayDurationSeconds = CityEconomy.NormalModeDayDurationSeconds;
        settings = districtShowcase || startTeam || startVisitors ? new WorldGenerationSettings
            { seed=317021, settlementCount=20, testScenario=startVisitors ? VisitorShowcaseId : startTeam ? TeamShowcaseId : (int)(openDistrictShowcase==0?DistrictSample.All:openDistrictShowcase) } :
            legacy?.settings ?? WorldGenerationSettings.Load();
        settings.tutorial = false; // 旧版实时教学不参与回合制剧本
        if(lesson && legacy==null && !districtShowcase && !startTeam && !startVisitors) settings.testScenario=StarterId;
        world = ProceduralWorldGenerator.Generate(settings);
        InitializeExploration();
        gatheringRandom = new System.Random(settings.seed ^ unchecked((int)0x4b1d5a73));
        playerLootRandom = new System.Random(settings.seed ^ 0x6D923CE);
        npcLootRandom = new System.Random(settings.seed ^ 0x3941EF2);
        playerName = legacy?.player ?? PlayerPrefs.GetString("Craft.PlayerName", "THE WAYFARERS");
        Vector2 spawnTile = FindPlayerSpawn();
        Vector2Int startTile = new Vector2Int((int)spawnTile.x, (int)spawnTile.y);
        inventory = new InventorySystem(2, false);
        gold = 5000;
        var startingCharacters = new CharacterPartySystem(null);
        playerTeams = new PlayerTeamSystem(startTile, TileCenter(spawnTile), startingCharacters,
            new PartySystem(false), DistrictMode);
        activeTeam = playerTeams.FirstTeam;
        campaign = new CampaignProgress();
        progression=new ShopProgress();
        if (legacy != null) LoadPlayerTeams();
        upperTeam = activeTeam;
        lowerTeam = activeTeam.IsBase ? (playerTeams.TeamCount > 0 ? playerTeams.FirstTeam : null) : playerTeams.Base;
        blacksmithWorkshop = new BlacksmithWorkshopSystem(false, playerTeams.TechnologyTree);
        blacksmithWorkshop.BlueprintProficiency.Deserialize(savedBlueprintProgress ??
                PlayerPrefs.GetString(BlueprintProficiencyTracker.SaveKey, ""));

        craftBlessing.BindTechnology(playerTeams.TechnologyTree);
        blacksmithWorkshop.Blessing = craftBlessing;
        BindWorkshopEvents();
        BindStorage(inventory);
        inventory.SetWarehouse();
        foreach (var team in playerTeams.Teams)
            if (!team.IsBase) BindBag(team.Bag);
        inventory.EnableBlacksmithCounter(playerTeams.TechnologyTree);
        inventory.Counter.Blessing = craftBlessing;
        if (playerTeams.Base != null) playerTeams.Base.Bag = inventory;
        BindBag(inventory);
        if(legacy==null && !startTeam && !districtShowcase && !startVisitors && openingMaster==ArtisanMaster.Vera)
            blacksmithWorkshop.BlueprintProficiency.EnableDesigns(settings.seed);
        if (!restoredInventory) GrantStarterBlueprints();
        if (StarterScenario)
        {
            foreach (var material in ItemRegistry.Definitions)
            {
                if(material.rank!=1 || !InventorySystem.IsMaterial(material.type)) continue;
                var supply=ItemRegistry.CreateInstance(material.id);
                supply.SetQuality(ItemQuality.Normal);
                inventory.Receive(supply.ToInventoryItem(100));
            }
        }

        PrepareTurnWorld(legacy!=null);
        if (DistrictMode) zoom = 1.25f;
        SetupFactionsAndWarbands(startTile);
        RestoreCities();
        // 首批在世界初始化时确定，避免通过首次访问时间改变位阶。
        if (world.regionCities != null)
            for (int i = 0; i < world.regionCities.Count; i++)
                CitySupply.RefreshMaterials(world.regionCities[i], BuildingDay, i, campaign?.strongestCraft ?? 1, settings.seed, world, OwnedLevel(CityBuildingKind.MerchantFair,world.regionCities[i]));
        campManager = new CampManager(world, mapWarbands, settings.seed);
        BindCampEvents();
        if (!DistrictMode && !campManager.RestoreWild(savedWild))
            campManager.InitializeStartingCamps(0, world.regionOwner?[startTile.y * world.width + startTile.x] ?? -1);
        savedWild = null;
        InitializeSites();
        AllocateEstate();
        if (!DistrictMode) DispatchScouts();
        UpdateExploration();
        missionManager = new MissionManager(world, mapWarbands, campManager,
            settings.seed ^ unchecked((int)0x13c5a9d1), 0, LocalCityStrength, openingBoard: BuildingDay == 0);
        StartCityDevelopment();
        UpdateGuilds();
        TickCalendar();
        RefreshVisitors();
        PrepareDistrictEvents();
        OpenBooks();
    }

    private void InitializeView()
    {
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

        panelTexture = MakeSolidTexture(new Color32(255, 247, 220, 255));
        panelLightTexture = MakeSolidTexture(new Color32(239, 222, 184, 255));
        characterOptionTexture = Resources.Load<Texture2D>(
            "UI/FantasyBorders/Panel/magic_panel_3");
        unitListBackgroundTexture = Resources.Load<Texture2D>(
            "UI/FantasyBorders/Panel/magic_panel_5");
        characterPanelBackgroundTexture = Resources.Load<Texture2D>(
            "UI/FantasyBorders/Panel/magic_panel_6");
        foreach (Texture2D backgroundTexture in new[]
                 {
                     characterOptionTexture,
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
        navigationTexture = MakeSolidTexture(new Color32(231, 218, 188, 255));
        navigationActiveTexture = MakeSolidTexture(PartySkin.Gold);
        navigationDividerTexture = MakeSolidTexture(PartySkin.Rule);
        navigationGlowTexture = MakeRadialGlowTexture(96);
        settingsOverlayTexture = MakeSolidTexture(new Color(0f, 0f, 0f, 0.68f));
        settingsVolume = PlayerPrefs.GetFloat("Craft.Volume", AudioListener.volume);
        AudioListener.volume = settingsVolume;
        CraftAudio.Start();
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
    }

    private void BindCampEvents()
    {
        campManager.CampRemoved += OnCampRemoved;
        campManager.ResourceExpired += ClearGatheringReferences;
        campManager.IsPlayerTile = tile =>
        {
            foreach (PlayerTeam team in playerTeams.Teams)
                if (team.currentTile == tile) return true;
            return false;
        };
        if (campaign != null) campManager.Strength = () => Mathf.RoundToInt(EnemyStrength());
        campManager.EventToday = () => activities.current;
        campManager.CraftRank = () => campaign?.strongestCraft ?? 1;
    }

    private void BindWorkshopEvents()
    {
        if (campaign != null) blacksmithWorkshop.CraftCompleted = campaign.CompleteCraft;
        blacksmithWorkshop.CraftExperience = (worker,amount)=>GrantProductionExperience(worker,amount,true);

        LoadNotices();
        RefreshDemand();
        guilds ??= new GuildLeague(settings.seed ^ 0x261029);
        fealty.account = () => guilds.Lord(fealty.Lord);
        if (fealty.account() is GuildOffice account && fealty.influence != 0)
        {
            account.credit += fealty.influence;
            fealty.influence = 0;
        }
        guilds.visitorCount = () => visitors.accepted.FindAll(v=>v.office!=null).Count;
        guilds.hasPlan = id => inventory.Blueprints.HasBlueprint(id);
        guilds.technology = tech => playerTeams.TechnologyTree[tech];
        guilds.spawnTarget = SpawnGuildTarget;
        guilds.districtRules = ()=>DistrictMode;
        guilds.TrimLegacyBoard();
        guilds.releaseTarget = force=>{
            if(!DistrictMode) { RemoveForce(force); return; }
            foreach(var board in districtEvents.cities) board.entries.RemoveAll(e=>e.guards==force);
        };
        guilds.region = tile => world.regionOwner?[tile.y*world.width+tile.x] ?? -1;
        guilds.heroGear = HeroCanWearSupply;
        foreach (var office in guilds.offices)
            if (office.kind == Guild.Knight) office.heroGear = guilds.heroGear;
        blacksmithWorkshop.EquippedAtBase = item => FindWorn(item).slot;
        blacksmithWorkshop.JobStored = guilds.Workshop;
        blacksmithWorkshop.JobStored += PracticeJob;
        blacksmithWorkshop.JobStored += NotifyCraft;
        blacksmithWorkshop.JobStored += RecordVisitorProcessing;
        blacksmithWorkshop.CraftCompleted += RecordVisitorCraft;
        blacksmithWorkshop.CraftCompleted += CollectionLoot;
        inventory.StockAdded = guilds.ObserveDeliveries;
        inventory.ChestOpened = () => guilds.Record(GuildGoal.Opened);
    }

    private void BindTeachingEvents()
    {
        inventory.TutorialHint = GuideInventory;
        blacksmithWorkshop.GuaranteePolish = GuaranteedPolish;
        blacksmithWorkshop.CraftCompleted += (gear, seconds) =>
        {
            if (Step == Lesson.Practice && gear.definitionId == Sword) LessonState.count++;
        };
    }

    private void LoadNavigationIcons()
    {
        const string root = "UI/MainMenu/Icons/";
        navigationMedallion = Resources.Load<Texture2D>("UI/MainMenu/Layers/laurel");
        string[] bottomPaths = { root + "team", root + "items", root + "missions", root + "map",
            root + "blacksmith" };
        string[] rightNames = { "blueprints", "reports", "units", "technology" };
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

    private void GrantStarterBlueprints()
    {
        var tracker = blacksmithWorkshop.BlueprintProficiency;
        foreach (var gear in EquipmentRegistry.Definitions)
            if (gear.rank == 1 && (gear.type == EquipmentType.Weapon || gear.type == EquipmentType.Armor)
                && !(settings.tutorial && (gear.id == Sword || gear.id == Bow)))
                tracker.Grant(gear.id);
    }

    private void BindStorage(InventorySystem bag)
    {
        bag.Workshop=()=>blacksmithWorkshop;
        bag.StorageLevel = tech => playerTeams.TechnologyTree[tech];
        if ((TeamShowcase || VisitorShowcase) && bag==inventory) bag.WarehouseSize = () => InventorySystem.SampleSlots;
        bag.ResourceMarker = DemandMark;
        bag.CategoryButton = BagCategoryButton;
        bag.EquipmentTypeButton = EquipmentTypeButton;
        bag.DrawRewardIcon = DrawResource;
    }

    private void BindBag(InventorySystem bag)
    {
        BindStorage(bag);
        bag.UpgradeStorage();
        bag.EquipmentIconProvider = GetEquipmentIcon;
        bag.ItemIconProvider = GetItemIcon;
        bag.BindBlueprints(blacksmithWorkshop.BlueprintProficiency);
    }

    private string FindInitialBlueprintId()
    {
        foreach (var gear in EquipmentRegistry.Definitions)
            if (blacksmithWorkshop.BlueprintProficiency.HasBlueprint(gear.id)) return gear.id;
        return null;
    }

#if UNITY_EDITOR
    // 仅供独立的物品覆盖检查使用。
    internal static void AddAllItemSamples(InventorySystem bag)
    {
        var items = new List<InventoryItem>();
        foreach (var gear in EquipmentRegistry.Definitions)
            items.Add(gear.CreateInstance().ToInventoryItem());

        foreach (var definition in ItemRegistry.Definitions)
        {
            if (TreasureChest.IsLegacyChest(definition.id)) continue;
            if (!InventorySystem.IsMaterial(definition.type))
            {
                items.Add(definition.CreateInstance().ToInventoryItem());
                continue;
            }
            foreach (var quality in ItemQualityRules.Qualities)
            {
                var sample = definition.CreateInstance();
                sample.SetQuality(quality);
                items.Add(sample.ToInventoryItem());
            }
        }
        var attributes = new GemAttributes { quality = 150, luster = 150, pattern = 150 };
        foreach (var gem in GemRegistry.Definitions)
            items.Add(GemRegistry.CreateInstance(gem.id, attributes).ToInventoryItem());
        foreach (var rune in RuneRegistry.Definitions)
            items.Add(rune.CreateInstance().ToInventoryItem());

        bag.EnsureFreeSlots(items.Count);
        foreach (var item in items)
            if (!bag.AddItemToEnd(item)) throw new System.InvalidOperationException($"样品入库失败 {item.displayName}");
    }

#endif

    private void SetupFactionsAndWarbands(Vector2Int startTile)
    {
        var random = new System.Random(settings.seed ^ 0x5f3759df);

        // 为每个城市建立势力，外交由城市势力自行决定；邪恶势力与所有势力敌对
        FactionRegistry.SetupWorldFactions(world, random);
        patrolRandom = new System.Random(settings.seed ^ 178139);

        // 每个城市初始随机建造一个对应种族的 1 阶招募建筑
        SetupInitialCityBuildings(random);

        // 每个城市开局拥有 8 队满编 1 阶单位驻军
        SetupInitialCityGarrisons(random);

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
            if (settings.tutorial && location == playerTeams.BaseCity)
                chosen = rank1Buildings.Find(b => b.unitId == "human_militia") ?? chosen;
            system.ForceBuild(chosen.id);
        }
    }

    private BattleScreen battleScreen;

    private bool CloseFrontDialog()
    {
        if (relicPickerRecipe != null) relicPickerRecipe = null;
        else if (DeliveryOpen) CloseDelivery();
        else if (catalogEquipmentFilter.open && encyclopediaConcept==1 &&
                 (cityTool==CityTool.Encyclopedia || activeBottomTab==3)) catalogEquipmentFilter.open=false;
        else if (battleViewOpen) battleScreen?.ExitBattle();
        else if (decision != null) DeferDecision();
        else if (visitedSite != null) CloseSite();
        else if (blessingPanelOpen) blessingPanelOpen = false;
        else if (contextActionOptions.Count > 0) contextActionOptions.Clear();
        else if (pendingSelectionOptions.Count > 0) pendingSelectionOptions.Clear();
        else return false;
        return true;
    }

    private void BackOneLayer()
    {
        if (CloseFrontDialog()) return;
        if (cityTool != CityTool.None) { BackFromCityTool(); return; }
        if (tradeHallOpen && guildHall && guildConfirm!=null) { guildConfirm=null; return; }
        if (tradeHallOpen && guildHall && showGuildPrivileges)
        {
            showGuildPrivileges=false;
            return;
        }
        if (tradeHallOpen) { tradeHallOpen = false; return; }
        if (blacksmithInterfaceOpen)
        {
            if (gemPicker!=null) {gemPicker=null; return;}
            if (forgeToolsOpen) { forgeToolsOpen=false; return; }
            if (BackFromSalvage()) return;
            if (blueprintUpgradeOpen) { blueprintUpgradeOpen=false; return; }
            if (selectedRequest != null) BackFromVisit();
            else if (shopOverlay != ShopOverlay.None) shopOverlay = ShopOverlay.None;
            else if (selectedBlacksmithFunction >= 0) selectedBlacksmithFunction = -1;
            else LeaveBlacksmith();
            return;
        }
        if ((cityInterfaceOpen ? activeBuildingIndex==2 : activeBottomTab==4) && BackFromLordChoice()) return;
        if (cityInterfaceOpen)
        {
            if (activeBuildingIndex == TeamInfoSlot && BackFromRoster()) return;
            if (activeBuildingIndex == AdventurePage && BackFromIncident()) return;
            if (activeBuildingIndex == EstatePage && visitingBuilding == null && BackFromHoldings()) return;
            if (visitingBuilding == null && activeBuildingIndex >= 0) activeBuildingIndex = -1;
            else CloseCityInterface();
            return;
        }
        if (activeBottomTab == 0)
        {
            if (cardMenuPosition.HasValue) { cardMenuPosition = null; return; }
            if (equipmentSlotIndex >= 0) { CloseEquipmentPicker(); return; }
        }
        if (activeBottomTab == 1 && DisplayedBag.Back()) return;
        if (activeBottomTab == 2 && BackFromBlueprint()) return;
        if (activeBottomTab >= 0) SetActiveBottomTab(-1);
        else if (HasMapSelection) ClearMapSelection();
    }

    private void Update()
    {
        if (skipExitSave || gallery!=null) return;
        RefreshLearnedPlans();
        if(reportOpen)
        {
            if(Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Escape)) reportOpen=false;
            return;
        }
        if (pendingPactDay!=0)
        {
            if (confirmSettlement) CompleteTurn();
            return;
        }
        if (nextTurnRequested)
        {
            nextTurnRequested=false;
            presentTurn=true;
            if(!BeginNextTurn()) presentTurn=false;
            return;
        }
        if (CompletionOpen && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Return)))
        {
            practiceDialogs.Dequeue();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            HandleEscape();
            return;
        }
        if (gameSettingsOpen) return;
        if (!CompletionOpen && Input.GetKeyDown(KeyCode.Backspace) && GUIUtility.keyboardControl == 0)
        {
            BackOneLayer();
            return;
        }

        TickBattleEncounters();
        CheckDecision();
        blacksmithWorkshop?.CollectFinished(inventory);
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

        TickPlayerServices(Time.unscaledDeltaTime);
        UpdateExploration();
        if (battleViewOpen || decision != null || CompletionOpen) return;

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
            TickFealty(lastEconomyDay + Mathf.FloorToInt(previousBuildingDays));
            ChargeMaintenance();
            RecoverCityTroops();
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
        if (currentDay == 0) return;
        TickDiplomacy();

        var random = new System.Random(settings.seed ^ (BuildingDay * 7919));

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
                RecruitForCity(owner, location, averagePower, cityPowers[i], random);
            }
        }
    }

    private int NpcRecruitmentStage(WorldLocation location, RecruitmentBuildingSystem system,
        List<RecruitmentBuildingDefinition> buildings)
    {
        // 部队调出或战损不应使已经掌握的招募技术倒退。
        int local = LocalCityStrength(location);
        foreach (var b in buildings)
            if (system.IsBuilt(b.id)) local = Mathf.Max(local, b.rank);
        return campaign == null ? GetCityLevel(location) : Mathf.RoundToInt(campaign.NpcStrength(local));
    }

    private void RecruitForCity(Faction owner, WorldLocation location, float averagePower, int power, System.Random random)
    {
        RecruitmentBuildingSystem system = GetOrCreateCityBuildingSystem(location);
        var buildings = RecruitmentBuildingRegistry.FindByRace(location.race);
        int stage = NpcRecruitmentStage(location, system, buildings);
        var builtBuildings = new List<RecruitmentBuildingDefinition>();
        foreach (var definition in buildings)
            if (system.IsBuilt(definition.id) && (campaign == null || definition.rank <= stage))
                builtBuildings.Add(definition);
        if (!DistrictMode) MusterCoreArmies(owner, location, builtBuildings);
        // 开工时一次性支付。完工前仍从已建成的兵营招募。
        if (campaign != null && stage >= 2 && !owner.isPlayer && system.Construction == null)
        {
            // 实力可能一次跨过数阶，优先补建目标所缺的前一阶建筑。
            int target = stage;
            while (target > 1 && !system.RankUnlocked(target)) target--;
            int price = 3 * EconomyRules.RewardValue(target);
            foreach (var building in buildings)
            {
                if (building.rank != target || owner.treasury < price || !system.StartConstruction(building, BuildingDay)) continue;
                owner.treasury -= price;
                break;
            }
        }
        DevelopForces(owner, location, stage, builtBuildings, random);
        if (builtBuildings.Count == 0) return;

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
            long spending = RecruitmentBudget(owner, location);
            if (spending < cost) continue;

            // 概率：国库越富余（可负担倍数越大）招募概率越大；
            // 均衡系数：兵力低于平均的城市概率提升，高于平均的城市概率降低
            float affordability = (float)spending / cost;
            float balanceFactor = Mathf.Clamp(
                averagePower / Mathf.Max(1, power), 0.6f, 1.6f);
            float chance = Mathf.Clamp(
                (0.3f + 0.15f * affordability) * balanceFactor, 0.08f, 0.98f);
            if ((float)random.NextDouble() >= chance) continue;

            // 招募数量由金钱决定：钱越多招募越多，可同时招募多个编队（上限 50 个）；
            // 同时受驻军剩余战斗名额限制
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

    private int GetCityGarrisonTotal(WorldLocation city) =>
        FindCityGarrison(FactionRegistry.Find(city.ownerFactionId), city)?.TotalUnits ?? 0;

    private int GetCityGarrisonTeamCount(WorldLocation city) =>
        FindCityGarrison(FactionRegistry.Find(city.ownerFactionId), city)?.FormationCount ?? 0;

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

        if (lastPatrolDay == BuildingDay) return;
        lastPatrolDay = BuildingDay;
        foreach (WorldLocation location in world.regionCities)
        {
            Faction owner = FactionRegistry.Find(location.ownerFactionId);
            if (owner?.ActiveCity != true) continue;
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

    private int lastPatrolDay = -1;

    private bool SpawnCityPatrolSquad(Faction owner, WorldLocation city)
    {
        var home = FindCityGarrison(owner, city);
        var patrol = NewDetachment(home, true, 3);
        if (patrol == null) return false;
        mapWarbands.Add(patrol);
        return true;
    }

    private static void StopPlayerGatheringIfUnavailable(PlayerTeam team)
    {
        WorldLocation location = team.playerGatheringLocation;
        if (location == null) return;
        if (location.gathering == null || location.gathering.IsDepleted ||
            team.currentTile != location.tile)
            team.StopGathering();
    }

    private void SupplyFromMine(WorldLocation city, GatheringResult result)
    {
        var owner = FactionRegistry.Find(city.ownerFactionId);
        if (!result.success || owner?.ActiveCity != true) return;
        RefreshCityMarket(city);
        foreach (var drop in result.drops)
        {
            int value = drop.totalValue / drop.quantity;
            int sell = drop.quantity / 2;
            if ((drop.quantity & 1) != 0 && city.supplyBalance <= 0) sell++;
            int listed = sell * value;
            city.supplyBalance += 2 * listed - drop.totalValue;
            owner.AddTreasury(CityEconomy.NetIncome(drop.totalValue - listed));
            if (sell == 0) continue;
            var good = city.marketGoods.Find(g => g.fromMine && g.definitionId == drop.definitionId &&
                g.quality == (int)drop.quality && g.daysOnShelf == 0);
            if (good == null)
            {
                good = new MarketGood { fromMine = true, definitionId = drop.definitionId, displayName = drop.displayName,
                    rank = drop.rank, quality = (int)drop.quality };
                city.marketGoods.Add(good);
            }
            good.price += listed;
            good.quantity += sell;
        }
    }

    private void TickGatheringSessions(float deltaTime)
    {
        if (world == null || world.locations == null) return;
        for (int index = world.locations.Count - 1; index >= 0; index--)
        {
            WorldLocation location = world.locations[index];
            GatheringLocationState state = location?.gathering;
            if (location == null || location.type != WorldLocationType.Gathering || state == null) continue;
            if (state.Expired && location.events?.Fighting == true) continue;
            if (state.IsDepleted || (state.Expired && (!state.occupied || state.cycleElapsedSeconds <= 0 ||
                (location.events != null && location.events.Pending != LocationEventKind.None))))
            {
                RemoveGatheringLocation(location);
                continue;
            }
            if (!state.occupied) continue;

            PlayerTeam gatheringTeam = null;
            foreach (PlayerTeam team in playerTeams.Teams)
                if (team.playerGatheringLocation == location) gatheringTeam = team;
            if (gatheringTeam != null)
            {
                if (gatheringTeam.encounter != null || gatheringTeam.isMoving)
                {
                    if (state.Expired) RemoveGatheringLocation(location);
                    continue;
                }
                var ev = LocationEvents(location, selectedCraftsman);
                if (ev.Pending == LocationEventKind.Attack)
                {
                    BeginEventBattle(gatheringTeam, location);
                    continue;
                }
                if (ev.Pending != LocationEventKind.None) continue;
                if (!state.Expired && gatheringTeam.Bag.Pending.Count > 0)
                {
                    gatheringTeam.Bag.CollectPending();
                    if (gatheringTeam.Bag.Pending.Count > 0) continue;
                }
            }
            var worker = selectedCraftsman;
            float seconds = GatherInterval(state.Definition, worker);
            state.cycleElapsedSeconds += Mathf.Max(0f, deltaTime);
            while (state.occupied && state.cycleElapsedSeconds >= seconds)
            {
                state.cycleElapsedSeconds -= seconds;
                GatheringResult result = GatheringLocationSystem.CompleteGatheringCycle(state, gatheringRandom, worker: worker,
                    bonusPercent: During(SeasonEvent.Harvest) ? 30 : 0);
                if (gatheringTeam != null)
                {
                    ShortGather(location,result);
                    GatheringLocationSystem.AddToInventory(result, gatheringTeam.Bag);
                    StarFind(gatheringTeam,result);
                    if (result.success && result.reserveConsumed > 0) PracticeAction(PracticeEvent.Harvest);
                    if (result.reserveConsumed > 0)
                    {
                        missionManager?.GuildProgress(MissionType.GuildGather);
                        guilds?.Gather(location,result);
                        campaign?.Gather(seconds);
                        GrantProductionExperience(worker, state.Definition.EncounterRank * result.reserveConsumed);
                    }
                    notice = result.message;
                    if (!state.IsDepleted && !state.Expired)
                    {
                        var ev = location.events;
                        ev.Check(state);
                        if (ev.Pending == LocationEventKind.Attack) BeginEventBattle(gatheringTeam, location);
                        else if (ev.Pending != LocationEventKind.None) ShowDecision(location, gatheringTeam);
                        if (ev.Pending != LocationEventKind.None || gatheringTeam.Bag.Pending.Count > 0) break;
                    }
                }
                else if (patrolGatherers.TryGetValue(location, out MapWarband patrol))
                {
                    SupplyFromMine(patrol.homeLocation, result);
                }

                if (state.IsDepleted || state.Expired)
                {
                    RemoveGatheringLocation(location);
                    break;
                }
            }
        }
    }

    private void RemoveGatheringLocation(WorldLocation location)
    {
        world.locations.Remove(location);
        ClearGatheringReferences(location);
    }

    private void ClearGatheringReferences(WorldLocation location)
    {
        deferred.Remove(location);
        if (decision == location) { decision = null; decidingTeam = null; }
        pendingSelectionOptions.RemoveAll(option => option.location == location);
        contextActionOptions.RemoveAll(option => option.location == location);
        foreach (var band in mapWarbands)
            if (band.objective == location) StopMarch(band);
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
        if (selectedLocation == location)
        {
            selectedLocation = null;
            notice = location.gathering?.Expired == true ? "采集点已到期消失。" : "采集点已枯竭并消失。";
        }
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
        patrol.patrolStepStart = worldTimeSeconds;
        patrol.patrolStepActive = true;
    }

    /// <summary>只统计本城驻军，不含路过或休整的野战队。</summary>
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
                if (!warband.isGarrison) continue;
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
            warband = new MapWarband(null, owner, location.tile,
                $"{location.name}驻军")
            {
                isGarrison = true, homeLocation = location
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

    /// <summary>通常货架与基础材料同批轮换，事件和战利品即时补货。</summary>
    private void RefreshCityMarket(WorldLocation location)
    {
        if (location == null || !location.IsSettlement) return;

        int currentDay = Mathf.FloorToInt(worldTimeSeconds / CityEconomy.GameDayDurationSeconds);
        if (location.marketRefreshDay == currentDay) return;
        if(location.marketRefreshDay>=0 && BuildingDay<location.nextMaterialDay)
        {
            MarketWeeklyScroll(location);
            location.marketRefreshDay=currentDay;
            return;
        }
        CitySupply.CleanStock(location);

        int level = GetCityLevel(location);
        var rng = new System.Random(location.tile.x * 7919 + location.tile.y * 104729 + currentDay * 97);

        // 基础材料保留至整批轮换日。其余货源每批自然下架，再移除剩余最低价商品。
        int lowest = -1;
        for (int i = location.marketGoods.Count - 1; i >= 0; i--)
        {
            MarketGood good = location.marketGoods[i];
            if (good.BatchMaterial) continue;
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
        for (int i = 0; i < location.marketGoods.Count; i++)
        {
            var good = location.marketGoods[i];
            if (!good.BatchMaterial && (lowest < 0 || good.price < location.marketGoods[lowest].price)) lowest = i;
        }
        if (lowest >= 0) location.marketGoods.RemoveAt(lowest);

        if (BuildingDay >= location.nextMaterialDay)
        {
            int index = world?.regionCities?.IndexOf(location) ?? -1;
            CitySupply.RefreshMaterials(location, BuildingDay, Mathf.Max(0, index), campaign?.strongestCraft ?? 1, settings.seed, world, OwnedLevel(CityBuildingKind.MerchantFair,location));
        }
        for(int i=0;i<2;i++) GenerateMarketGoods(location, level, rng);
        MarketWeeklyScroll(location);
        foreach (var building in location.buildings)
        {
            SupplyBuilding(building,rng,0);
            SupplyBuilding(building,rng,0);
        }
        location.marketRefreshDay = currentDay;
    }

    private void MarketWeeklyScroll(WorldLocation location)
    {
        if (DistrictMode && BuildingDay>0 && BuildingDay%7==0 && location==playerTeams.BaseCity)
        {
            var scroll=ItemRegistry.Find(ItemRegistry.EventPriorityScroll);
            location.marketGoods.Add(new MarketGood{definitionId=scroll.id,displayName=scroll.displayName,
                quantity=1,price=scroll.value,rank=scroll.rank,quality=(int)scroll.quality});
        }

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
        else if (building.kind is CityBuildingKind.SiteHumanExiles or CityBuildingKind.SiteBlackMarket)
            AddEquipmentGood(city, tier, new List<EquipmentDefinition>(EquipmentRegistry.Definitions), rng,
                building.kind == CityBuildingKind.SiteHumanExiles ? EquipmentType.Weapon : EquipmentType.Accessory);
        else CitySupply.RestockExtras(building, tier, MarketPriceModifier(tier), rng, previous);
    }

    private void GenerateMarketGoods(WorldLocation location, int level, System.Random rng)
    {
        var materialPool = new List<ItemDefinition>();
        var consumablePool = new List<ItemDefinition>();
        foreach (ItemDefinition def in ItemRegistry.Definitions)
        {
            if (!CitySupply.TradableItem(def)) continue;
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

        // 货架槽位（docs/cities.txt 交易区规则）：
        // 旧材料池只保留杂货与科学部件命中，避免重复投放八类基础材料。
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
        ItemDefinition scroll = ItemRegistry.Find(EquipmentBlueprintItemRules.ScrollId);
        int scrollCount = EquipmentBlueprintItemRules.ScrollCost(level);
        location.marketGoods.Add(new MarketGood
        {
            definitionId = scroll.id, displayName = scroll.displayName,
            rank = scroll.rank, quality = (int)scroll.quality, quantity = scrollCount,
            price = Mathf.Max(1, Mathf.RoundToInt(scrollCount * scroll.value * MarketPriceModifier(level)))
        });
    }

    private void AddMaterialGood(WorldLocation location, int level, List<ItemDefinition> pool, System.Random rng)
    {
        int tier = RollMarketTier(rng, level, true);
        var candidates = pool.FindAll(d => d.rank == tier);
        if (candidates.Count == 0) candidates = pool;
        if (candidates.Count == 0) return;

        ItemDefinition def = candidates[rng.Next(candidates.Count)];
        if (CitySupply.Basic(def.type)) return;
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
        var gear = def.CreateInstance();
        gear.SetQuality((EquipmentQuality)quality);
        int price = Mathf.Max(1, Mathf.RoundToInt(
            def.value * QualityPriceFactor(quality) * MarketPriceModifier(level)));
        location.marketGoods.Add(new MarketGood
        {
            definitionId = def.id,
            displayName = def.displayName,
            isEquipment = true,
            soldEquipment = gear,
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
            var gear = def.CreateInstance();
            gear.SetQuality((EquipmentQuality)quality);
            int price = Mathf.Max(1, Mathf.RoundToInt(
                def.value * QualityPriceFactor(quality) * MarketPriceModifier(level)));
            location.marketGoods.Add(new MarketGood
            {
                definitionId = def.id,
                displayName = def.displayName,
                isEquipment = true,
                soldEquipment = gear,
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

    private void OnDisable()
    {
        if (gameSettingsOpen) CloseGameSettings();
    }

    private void OnDestroy()
    {
        mapScene?.Dispose();
        ReleaseEventMap();
        partySkin?.Dispose();
        SavePlayerTeams();
        if (world != null)
        {
            Destroy(world.texture);
            Destroy(world.groundTexture);
            foreach (var textures in world.features.Values)
                foreach (var feature in textures) Destroy(feature);
            hexTiles.Dispose();
            Destroy(world.regionTexture);
            if (districtHex!=null) Destroy(districtHex);
            if (districtBorders!=null) Destroy(districtBorders);
            if (holdingOutline!=null) Destroy(holdingOutline);
            if (selectionMask!=null) Destroy(selectionMask);
            if (world.regionMaskTextures != null)
                foreach (var mask in world.regionMaskTextures) Destroy(mask);
        }
        foreach (var icon in cityBuildingIcons.Values) Destroy(icon);
        foreach (var layer in locationLayers.Values)
            if (layer != null) Resources.UnloadAsset(layer);
        foreach (var icon in featureIcons.Values)
            if (icon != null) Resources.UnloadAsset(icon);
        Destroy(panelTexture);
        Destroy(panelLightTexture);
        if (characterOptionTexture != null)
        {
            Resources.UnloadAsset(characterOptionTexture);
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
        if(executeIcon) Destroy(executeIcon);
        foreach (var layer in cityLayers.Values) if (layer != null) Destroy(layer);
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
        Destroy(chartFog);
        Destroy(gatheringTexture);
        Destroy(playerTexture);
        Destroy(mapBackdropTexture);
        Destroy(navigationTexture);
        Destroy(navigationActiveTexture);
        Destroy(navigationDividerTexture);
        Destroy(navigationGlowTexture);
        ReleaseSceneArt();
        foreach (Texture2D glow in teamGlowCache.Values) Destroy(glow);
        teamGlowCache.Clear();
        Destroy(settingsOverlayTexture);
        foreach (Texture2D portrait in unitPortraitCache.Values)
        {
            ReleaseUnitPortrait(portrait);
        }
        unitPortraitCache.Clear();
        heroPortraits.Clear();
        if (poseMaterial) Destroy(poseMaterial);
        unitBusts.Clear();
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
        return new Rect(0f, 0f, GameUi.Width, GameUi.Height);
    }

    private bool HasMapSelection => selectedPlot.HasValue || selectedLocation != null || playerCompanySelected ||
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
        new Rect(NextTurnRect.x-103,NextTurnRect.y,NextTurnRect.width+103,NextTurnRect.height).Contains(point) || OverPracticeToggle(point) || bottomNavigationHitRect.Contains(point) || rightNavigationRect.Contains(point) ||
        (teamShortcutBounds.width > 0 && new Rect(teamShortcutBounds.x,teamShortcutBounds.y,teamShortcutBounds.width+28,teamShortcutBounds.height).Contains(point)) || GetSettingsButtonRect(viewport).Contains(point) ||
        GetBlessingRect(viewport).Contains(point);

    private void DrawGameUI()
    {
        if (!gameSettingsOpen)
        {
            hoveredMaterialId = null;
            DrawGameplayWithPicker();
            DrawMaterialHint();
            return;
        }

        // 暂停时只重绘底层界面，鼠标、滚轮和快捷键只交给系统选项。
        EnsureStyles();
        if (Event.current.type == EventType.Repaint)
        {
            bool enabled = GUI.enabled;
            GUI.enabled = false;
            if (battleViewOpen) battleScreen?.DrawFrame();
            else DrawGameplayWithPicker();
            GUI.enabled = enabled;
        }
        DrawGameSettingsOverlay(GetMapViewport());
    }

    private void DrawGameplay()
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
        if (MapOverlayOpen || decision != null || Event.current.rawType is EventType.MouseLeaveWindow
            or EventType.ScrollWheel or EventType.MouseDrag or EventType.MouseDown)
            hoverPlot = null;
        Rect contentRect = GetMapViewport();
        // 城内场景覆盖整屏，底下的地图和导航不能响应点击。
        if (cityInterfaceOpen && (blacksmithInterfaceOpen || tradeHallOpen ||
            (decision == null && visitedSite == null && !blessingPanelOpen)))
        {
            DrawTownPage();
            GUI.enabled = previousGuiEnabled;
            if (blueprintUpgradeOpen && (blacksmithInterfaceOpen || cityTool == CityTool.Blueprints))
            {
                craftTip=null;
                GUI.enabled=previousGuiEnabled && !gameSettingsOpen;
                DrawBlueprintUpgradePanel(new Rect(0,0,GameUi.Width,GameUi.Height));
                GUI.enabled=previousGuiEnabled;
            }
            return;
        }
        if (!centeredOnPlayer && contentRect.width > 0f && contentRect.height > 0f)
        {
            CenterOnPlayer(contentRect);
            centeredOnPlayer = true;
        }

        float uiWidth = contentRect.width;
        bottomBarRect = GetBottomBarRect(contentRect);
        bottomPanelRect = new Rect(contentRect.x, contentRect.y,
            uiWidth, contentRect.height - bottomBarRect.height);
        (bottomNavigationHitRect, rightNavigationRect) = GetNavigationRects(bottomBarRect);
        DrawMap(contentRect);

        if (decision != null)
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

        if (blessingPanelOpen)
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
            DrawNextTurn();
            DrawSettingsButton(contentRect);
            DrawBlessingMeter(contentRect);
            DrawTeamShortcuts(contentRect);
            GUI.enabled = enabled;
        }
        mapInfoRect = default;
        if (!MapOverlayOpen && activeBottomTab < 0 && HasMapSelection)
            DrawMapInfo(contentRect);
        DrawMapHover(contentRect,guiMousePosition);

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
            Rect panel = DrawPartyPage(bottomPanelRect, "物品");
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
            DrawEquipmentRecipePanel(bottomPanelRect);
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
            Rect body = InfoPage(bottomPanelRect, PartySkin.Scene.Technology, "全局科技", $"可用金币   {gold:N0}");
            DrawGlobalTechnology(body);
        }

        if (blueprintUpgradeOpen && activeBottomTab == 2)
        {
            GUI.enabled = previousGuiEnabled && !gameSettingsOpen;
            DrawBlueprintUpgradePanel(bottomPanelRect);
        }

        // 普通页面只覆盖地图上方，底栏两组入口均可切换页面。
        if (!mapNavigation && !cityInterfaceOpen && !gameSettingsOpen)
            DrawBottomNavigation();
        DrawContextActionPopup();

        // Keep inventory tooltips above navigation and context menus.
        if (activeBottomTab == 1 && inventory != null && !MapOverlayOpen)
        {
            DisplayedBag.DrawTooltipOverlay();
        }

        GUI.enabled = previousGuiEnabled;
    }

    private Texture2D CityLayer(SettlementRace race)
    {
        if (!cityLayers.TryGetValue(race, out var layer))
            cityLayers[race] = layer = ProceduralWorldGenerator.CreateCityLayer(race);
        return layer != null ? layer : cityTexture;
    }

    private Rect LocationTileRect(Vector2 point, Rect mapRect, Rect marker)
    {
        float size = Mathf.Max(marker.width, ProceduralWorldGenerator.TerrainArtworkSize * mapRect.width / world.texture.width);
        return new Rect(point.x - size * 0.5f, point.y - size * 0.5f, size, size);
    }

    private void DrawMapLocation(WorldLocation location, Vector2 point, Rect mapRect, Rect marker, bool showLevel=true)
    {
        if (Event.current.type != EventType.Repaint) return;
        Rect bounds = LocationTileRect(point, mapRect, marker);
        bool foundation = IsFoundation(location);
        if (!drawing3D)
            DrawLocationArtwork(location,bounds,foundation);
        if (showLevel && !foundation && location.construction == null && location.building != null)
            DrawBuildingLevel(bounds, location.building);
    }

    private void DrawLocationArtwork(WorldLocation location, Rect bounds, bool foundation)
    {
        TerrainType ground=GroundAt(location.tile);
        Texture2D icon;
        if (foundation || location.construction!=null) icon=hexTiles.Building(ConstructionIcon,ground);
        else if (location.building!=null) icon=hexTiles.Building(location.building,ground);
        else if (location.IsSettlement) icon=hexTiles.City(location.race,ground);
        else if (location.gathering?.Definition is { } node) icon=hexTiles.Gather(node.resourceType,ground);
        else if (location.camp?.definition is { } camp) icon=hexTiles.Camp(camp.race,ground);
        else if (location.type is WorldLocationType.Ruins or WorldLocationType.AncientSite or WorldLocationType.Fortress)
            icon=hexTiles.Landmark(location.type,ground);
        else icon=LocationIcon(location);
        GUI.DrawTexture(bounds, icon, ScaleMode.StretchToFill, true);
        if (!foundation && location.construction==null && location.building!=null)
            DrawArcaneProps(bounds,location.building.kind,true,ground);
    }

    private static void DrawBuildingLevel(Rect bounds, CityBuilding building)
    {
        if (bounds.width < 38f || building.level == 0 || building.Plan.names.Length < 2) return;
        float size = Mathf.Clamp(bounds.width * 0.044f, 3f, 7f);
        for (int i = 0; i < building.level; i++)
        {
            float x = bounds.center.x + (i - (building.level - 1) * 0.5f) * (size + 2f);
            var dot = new Rect(x - size / 2, bounds.center.y + bounds.height * 0.194f, size, size);
            GUI.DrawTexture(dot, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0,
                new Color32(255, 211, 104, 255), 0f, size * 0.5f);
        }
    }

    private void DrawMap(Rect viewport)
    {
        GUI.BeginGroup(viewport);
        GUI.DrawTexture(new Rect(0f, 0f, viewport.width, viewport.height), mapBackdropTexture);
        Rect mapRect = GetMapRect(viewport);
        DrawMapLayers(mapRect, new Rect(Vector2.zero, viewport.size), false);
        if (!DistrictMode && world.regionTexture != null)
        {
            GUI.DrawTexture(mapRect, world.regionTexture, ScaleMode.StretchToFill, true);
        }

        DrawFog(mapRect,new Rect(Vector2.zero,viewport.size));
        DrawLastSeen(mapRect,false);
        LayoutTeamMarkers(mapRect);
        if (Event.current.type == EventType.Repaint) MeasureActiveTeam();
        foreach (WorldLocation location in world.locations)
        {
            if (location.type==WorldLocationType.OwnedPlot || !Visible(location.tile)) continue;
            Vector2 point = TileToMapPoint(location.tile, mapRect);
            float hexWidth = mapRect.width / world.width;
            float size = Mathf.Max(12f, hexWidth * 0.92f);
            Rect marker = PixelRect(point.x - size * 0.5f, point.y - size * 0.72f, size, size);

            if (!marker.Overlaps(new Rect(0, 0, viewport.width, viewport.height))) continue;
            // 将旗帜和类别标记收进本格，避免盖住上一排城市的采集点。
            if (DistrictMode) marker = PlotMarkerRect(point,mapRect);
            if (location.site == null)
            {
                DrawMapLocation(location, point, mapRect, marker);
                if (location.camp != null) DrawLocationBadge(location, marker, false);
                // 营地保留驻军的旗帜、名称和交互区域。
                if (location.camp != null) continue;
                if (!PlayerHolding(location)) DrawMarkerBanner(marker, LocationFaction(location), location.IsSettlement);
            }
            DrawLocationBadge(location, marker, false);
            bool hovered = DistrictMode || location.site != null ? InsideSiteTile(Event.current.mousePosition - point, mapRect)
                : marker.Contains(Event.current.mousePosition);
            if (selectedLocation != location && selectedPlot != location.tile && hovered &&
                !OverGroupedMarker(Event.current.mousePosition))
            {
                string text = location.site == null ? location.name : $"{location.name}  ·  {SiteStatus(location.site)}";
                GUI.Label(PixelRect(point.x - 130f, marker.yMax + (location.site?.CurrentStage == null && location.events == null ? 2f : 20f), 260f, 24f), text, mapLabelStyle);
            }
        }

        if (DistrictMode)
        {
            DrawPlotMarkers(mapRect,new Rect(Vector2.zero,viewport.size));
            if (Event.current.type==EventType.Repaint) DrawPlotSelection(mapRect);
            DrawHoldingMarks(mapRect,new Rect(Vector2.zero,viewport.size),false);
        }
        DrawTeamMarkers(viewport);
        DrawThreatLabels(viewport);
        DrawConvoys(mapRect);
        DrawBattleEncounters(mapRect);
        DrawWorldTime(viewport);
        DrawMapVignette(viewport);
        DrawMapBadgeHint(viewport);
        GUI.EndGroup();
    }

    // 同格只绘制地貌或地点之一。未探明的地点不能通过地貌缺口暴露位置。
    private bool ShowLocation(WorldLocation location) =>
        location.type!=WorldLocationType.OwnedPlot &&
        (Visible(location.tile) || (location.site?.Permanent == true && Explored(location.tile)));

    private void CollectForeground()
    {
        var occupied = world.foreground;
        occupied.Clear();
        foreach (var location in world.locations)
            if (ShowLocation(location))
                occupied.Add(location.tile.y * world.width + location.tile.x);
        if (exploration != null)
            foreach (var info in lastSeen.Values)
                if (!Visible(info.tile)) occupied.Add(info.tile.y * world.width + info.tile.x);
        if (DistrictMode) CollectPlotFeatures(occupied);
    }

    private void DrawMapLayers(Rect mapRect, Rect viewport, bool overview)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (gallery==null) CollectForeground();
        drawing3D = DrawWorld3D(mapRect, viewport);
        if (drawing3D) return;
        GUI.DrawTexture(mapRect, world.groundTexture, ScaleMode.StretchToFill, false);
        float width = ProceduralWorldGenerator.TerrainArtworkSize / world.texture.width * mapRect.width;
        float height = ProceduralWorldGenerator.TerrainArtworkSize / world.texture.height * mapRect.height;
        // 地区地图的总览与近景使用同一组地表小景，避免缩小时退回旧的裸地缩略图。
        if (!DistrictMode && (overview || width < 48f || height < 48f))
        {
            ProceduralWorldGenerator.UpdateOverview(world);
            GUI.DrawTexture(mapRect, world.texture, ScaleMode.StretchToFill, true);
        }
        else
            DrawHighResolutionTerrain(world, mapRect, viewport);

        if (DistrictMode && overview) DrawPlotFeatures(mapRect,viewport,true);
        foreach (var location in siteDrawOrder)
        {
            if (!ShowLocation(location)) continue;
            Vector2 center = TileToMapPoint(location.tile, mapRect);
            var rect = new Rect(center.x - width * 0.5f, center.y - height * 0.5f, width, height);
            if (!rect.Overlaps(viewport)) continue;
            if (location.site.kind==SiteKind.Dungeon)
            {
                float scale=ProceduralWorldGenerator.HexVerticalStep/ProceduralWorldGenerator.TerrainArtworkSize;
                var gate=AtCenter(center-Vector2.up*height*scale*.11f,width*scale*1.14f,height*scale*1.14f);
                GUI.DrawTexture(gate,DungeonArt(location.site.Theme));
            }
            else GUI.DrawTexture(rect,hexTiles.Site(location.site.kind,GroundAt(location.tile)));
        }
    }

    private void DrawHighResolutionTerrain(GeneratedWorld surface, Rect mapRect, Rect viewport)
    {
        Vector2 pixels = ProceduralWorldGenerator.MapPixels(surface);
        Vector2 lower = ScreenToPixel(new Vector2(viewport.xMin, viewport.yMax), mapRect, pixels);
        Vector2 upper = ScreenToPixel(new Vector2(viewport.xMax, viewport.yMin), mapRect, pixels);
        const float size = ProceduralWorldGenerator.TerrainArtworkSize;
        float width = size / pixels.x * mapRect.width, height = size / pixels.y * mapRect.height;
        const float dx = ProceduralWorldGenerator.HexHorizontalStep;
        const float dy = ProceduralWorldGenerator.HexVerticalRadius;
        int minX = Mathf.Max(0, Mathf.CeilToInt((lower.x - size) / dx));
        int maxX = Mathf.Min(surface.width - 1, Mathf.FloorToInt(upper.x / dx));
        int minDepth = Mathf.Max(0, Mathf.CeilToInt((lower.y - size) / dy));
        int maxDepth = Mathf.Min(surface.height * 2 - 1, Mathf.FloorToInt(upper.y / dy));
        // 奇数列高半格。与缩略图按同一顺序从后向前遍历，避免每帧分配并排序可见格。
        for (int depth = maxDepth; depth >= minDepth; depth--)
        {
            int y = depth / 2;
            int firstX = minX + ((minX ^ depth) & 1);
            for (int x = firstX; x <= maxX; x += 2)
            {
                int index = y * surface.width + x;
                var terrain = surface.terrain[index];
                if (surface.foreground.Contains(index)) continue;
                Vector2 center = PixelToScreen(TileCenter(new Vector2(x, y)), mapRect, pixels);
                var textures = ProceduralWorldGenerator.GetTerrainTileTextures(world, terrain);
                int variant = ProceduralWorldGenerator.GetTerrainVariant(surface, terrain, index);
                if (textures == null || variant >= textures.Length || textures[variant] == null) continue;
                GUI.DrawTexture(new Rect(center.x - width * 0.5f, center.y - height * 0.5f, width, height),
                    textures[variant], ScaleMode.StretchToFill, true);
            }
        }
    }

    private void DrawWorldTime(Rect viewport)
    {
        int days = Today;
        string influence = fealty.realm==null ? "" : $"   ·   贡献点 {fealty.Credit:N0}" + (fealty.Credit<0 ? "  欠费" : "");
        float timeWidth = Mathf.Min(fealty.realm==null ? 505f : 658f, viewport.width - 24f);
        const float timeHeight = 34f;
        float left = GameUi.Width * 0.5f - viewport.x - timeWidth * 0.5f;
        const float top = 10f;
        partySkin.Banner(new Rect(left, top, timeWidth, timeHeight));
        GUI.DrawTexture(new Rect(left, top, 4f, timeHeight), accentTexture);
        GUI.Label(new Rect(left + 12f, top + 6f, timeWidth - 24f, 24f),
            $"第 {days} 天   ·   金币 {gold:N0}（维护 {PlayerUpkeep():N0}/日）   ·   {activeTeam.Name} {TeamStatus(activeTeam)}{influence}", mapLabelStyle);

        DrawCalendar(viewport);
        if (activeBottomTab < 0 && !MapOverlayOpen && !string.IsNullOrEmpty(mapNotice) &&
            Time.time < noticeUntil)
        {
            float width = Mathf.Min(viewport.width - 40f, 510f);
            float height = smallStyle.CalcHeight(new GUIContent(mapNotice), width - 24f) + 16f;
            Rect message = new Rect(viewport.width - width - 20f,
                bottomBarRect.y - viewport.y - height - 8f, width, height);
            partySkin.Panel(message);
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

        partySkin.Panel(selectionPopupRect);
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

        partySkin.Panel(contextActionPopupRect);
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
            if (Teaching && option.location == Destination && option.type == GuideAction) Guide(row,option.label,8);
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
    private static readonly string[] DistrictLabels = { "驻军", "物品", "任务", "地图", "铁匠铺" };
    private static readonly string[] LeftLabels = { "队伍", "物品", "任务", "地图", "铁匠铺" };
    private static readonly int[] RightTabs = { 2, 5, 3, TechnologyTab };
    private static readonly string[] RightLabels = { "图纸", "战报", "百科", "科技" };

    // 地图和各页面共用底栏坐标，切换页签时只改变底色与选中状态。
    private static Rect GetBottomBarRect(Rect viewport)
    {
        float height = Mathf.Clamp(Mathf.Round(viewport.height / 7f), 84f, 112f);
        return new Rect(viewport.x, viewport.yMax - height, viewport.width, height);
    }

    // 两组沿底栏中心线对齐。窄窗口等比缩小，保留左右分组之间的空隙。
    private static (Rect left, Rect right) GetNavigationRects(Rect bar)
    {
        const float margin = 16f;
        const float separation = 24f;
        int count = LeftTabs.Length + RightTabs.Length;
        float gaps = NavigationGap * (count - 2);
        float available = bar.width - margin * 2f - separation - gaps;
        float size = Mathf.Floor(Mathf.Clamp(available / count, 0f, bar.height - 12f));
        float y = Mathf.Round(bar.center.y - size / 2f);
        float leftWidth = size * LeftTabs.Length + NavigationGap * (LeftTabs.Length - 1);
        float rightWidth = size * RightTabs.Length + NavigationGap * (RightTabs.Length - 1);
        return (new Rect(bar.x + margin, y, leftWidth, size),
            new Rect(bar.xMax - margin - rightWidth, y, rightWidth, size));
    }

    private void DrawBottomNavigation()
    {
        if (activeBottomTab >= 0)
        {
            PartySkin.Fill(bottomBarRect, PartySkin.Teal);
            PartySkin.Fill(new Rect(bottomBarRect.x, bottomBarRect.y, bottomBarRect.width, 1f), PartySkin.Rule);
        }
        DrawNavigationGroup(bottomNavigationHitRect, bottomNavigationIcons, LeftTabs, DistrictMode ? DistrictLabels : LeftLabels);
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
            GuideNavigation(button,tabs[i],labels[i]);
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

            DrawNavigationIconLayers(rect, icon, tab);
            if (active)
                PartySkin.Fill(new Rect(rect.x + rect.width * 0.2f, rect.yMax, rect.width * 0.6f, 3f), PartySkin.Gold, 1.5f);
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

    private void DrawNavigationIconLayers(Rect rect, Texture2D icon, int tab)
    {
        // 缩小画面，保留整格点击范围。科技齿轮和铁匠铺原图的透明留白较少。
        if (navigationMedallion)
            GUI.DrawTexture(PartySkin.Inset(rect, rect.width * .035f), navigationMedallion, ScaleMode.ScaleToFit);
        float scale = tab == TechnologyTab ? .64f : tab == BlacksmithShortcut ? .69f : 1.02f;
        Rect art = PartySkin.Inset(rect, rect.width * (1f - scale) * .5f);
        Texture symbol = tab == TechnologyTab || tab == BlacksmithShortcut ? icon : partySkin.NavigationSymbol(icon);
        GUI.DrawTexture(new Rect(art.x, art.y + 2f, art.width, art.height), symbol, ScaleMode.ScaleToFit,
            true, 0f, new Color(0.04f, 0.12f, 0.14f, 0.55f), 0f, 0f);
        GUI.DrawTexture(art, symbol, ScaleMode.ScaleToFit);
    }

    private void DrawIconHoverLabel(Rect iconRect, string label)
    {
        if (GUI.enabled && iconRect.Contains(Event.current.mousePosition)) craftTip=label;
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
        int count = playerTeams.BaseCity == null ? 0 : 1;
        foreach (PlayerTeam team in playerTeams.Teams)
            if (team.IsDeployed) count++;
        if (count == 0) return default;

        Rect settingsButton = GetSettingsButtonRect(viewport);
        float top = Mathf.Ceil(settingsButton.yMax + 26f);
        float gaps = (count - 1) * TeamShortcutGap;
        float available = GetBottomBarRect(viewport).y - 8f - top - gaps;
        float size = Mathf.Floor(Mathf.Min(settingsButton.width, available / count));
        if (size <= 0f) return default;
        float left = Mathf.Max(30f, settingsButton.center.x - size / 2f);
        return PixelRect(left, top, size, size * count + gaps);
    }

    private void DrawFullBag(Rect portrait, PlayerTeam team)
    {
        if (team?.Bag == null || !team.Bag.Limited || team.Bag.HasFreeSlot && team.Bag.Pending.Count==0) return;
        float size = Mathf.Clamp(Mathf.Round(portrait.width * .45f), 21, 32);
        var bag = new Rect(Mathf.Max(1, portrait.x - size + 6),
            portrait.y + Mathf.Floor((portrait.height - size) / 2), size, size);
        PartySkin.Fill(bag, new Color32(68, 43, 26, 245), 6);
        BagGlyph(bag);
        var alert = new Rect(bag.xMax - 9, bag.y - 5, 15, 16);
        PartySkin.Fill(alert, new Color32(180, 44, 22, 255), 7);
        GUI.Label(alert, "!", partySkin.level);
        if (bag.Contains(Event.current.mousePosition))
        {
            var hint = new Rect(bag.xMax + 6, bag.y - 3, 118, 27);
            partySkin.Banner(hint);
            GUI.Label(hint, team.Bag.Pending.Count>0 ? "有物资待领取" : "队伍背包已满", mapLabelStyle);
        }
    }

    private void DrawShortcutStatus(Rect icon, PlayerTeam team)
    {
        if (Event.current.type != EventType.Repaint) return;
        var place = new Rect(icon.xMax+2, icon.y+1, 24, 24);
        string tip = null;
        if (team.Bag != null && (!team.Bag.HasFreeSlot || team.Bag.Pending.Count > 0))
        {
            PartySkin.Fill(place,new Color32(183,49,22,255),12);
            GUI.Label(place,"!",partySkin.level);
            if (place.Contains(guiMousePosition))
                tip = team.Bag.HasFreeSlot ? "有物资待领取" : "背包满";
        }
        if (team.encounter != null)
        {
            place.y = icon.yMax-25;
            PartySkin.Fill(place,new Color32(95,35,24,240),12);
            partySkin.DrawEmblem(place,PartySkin.Emblem.Swords);
            if (place.Contains(guiMousePosition)) tip = "交战中";
        }
        if (tip == null) return;
        Rect hint = new Rect(place.xMax+5,icon.center.y-14,134,28);
        partySkin.Banner(hint);
        GUI.Label(hint,tip,mapLabelStyle);
    }

    private void DrawTeamShortcuts(Rect viewport)
    {
        if (teamShortcutBounds.width <= 0f) return;
        Rect icon = teamShortcutBounds;
        icon.height = icon.width;
        if (playerTeams.BaseCity is WorldLocation home)
        {
            partySkin.DrawEmblem(new Rect(icon.x + 3, icon.y, icon.width - 6, icon.height * .72f), PartySkin.Emblem.Build);
            GUI.Label(new Rect(icon.x,icon.yMax-21,icon.width,21),"基地",mapLabelStyle);
            DrawShortcutStatus(icon,playerTeams.Base);
            if (GUI.Button(icon, new GUIContent("", home.name), GUIStyle.none))
            {
                contextActionOptions.Clear();
                ApplySelection(new SelectionOption { type = SelectionTargetType.Location, location = home });
                pan = Vector2.zero;
                pan = ClampPan(viewport.size * .5f - MapPointToScreen(TileCenter(home.tile), GetMapRect(viewport)), viewport);
            }
            icon.y += icon.height + TeamShortcutGap;
        }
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
                DrawShortcutStatus(icon,team);

                float size = Mathf.Min(20f, Mathf.Floor(icon.width * 0.43f));
                Rect number = new Rect(icon.x + 3f, icon.yMax - size - 3f, size, size);
                PartySkin.Fill(number, PartySkin.Teal, size * 0.5f);
                GUI.Label(number, team.Number.ToString(), mapLabelStyle);
                if (hovered)
                {
                    Rect hint = PixelRect(icon.xMax + 8f, icon.center.y - 14f, 136f, 28f);
                    partySkin.Banner(hint);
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
            GUI.DrawTexture(buttonRect, partySkin.NavigationSymbol(settingsIconTexture),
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
            GUI.DrawTexture(new Rect(0f, 0f, GameUi.Width, GameUi.Height),
                settingsOverlayTexture);
        }

        if (slots != null)
        {
            if (slots.Draw(partySkin, GameUi.Width, GameUi.Height)) slots = null;
            return;
        }
        const float panelWidth = 564f;
        const float panelHeight = 606f;
        float width = Mathf.Min(panelWidth, contentRect.width - 32f);
        Rect panel = new Rect(contentRect.center.x - width * 0.5f,
            contentRect.center.y - panelHeight * 0.5f, width, panelHeight);
        partySkin.Panel(panel);
        partySkin.Panorama(new Rect(panel.x+12,panel.y+9,width-24,67),.6f);
        if (PageCloseButton(panel))
        {
            CloseGameSettings();
            return;
        }
        GUI.Label(new Rect(panel.x + 36f, panel.y + 26f, width - 72f, 36f),
            "系统选项  ·  游戏已暂停", headingStyle);
        PartySkin.Fill(new Rect(panel.x + 36f, panel.y + 78f, width - 72f, 1f), PartySkin.Rule);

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

        bool newFullscreen = partySkin.SettingSwitch(
            new Rect(panel.x + 36f, panel.y + 185f, width - 72f, 32f),
            settingsFullscreen, "全屏显示");
        if (newFullscreen != settingsFullscreen)
        {
            settingsFullscreen = newFullscreen;
            MainMenuController.ApplyFullscreen(newFullscreen);
            PlayerPrefs.SetInt("Craft.Fullscreen", newFullscreen ? 1 : 0);
        }

        float buttonWidth = (width - 90f) * 0.5f;
        if (partySkin.Button(new Rect(panel.x + 36f, panel.y + 236f, buttonWidth, 48f), "保存游戏", true))
            slots = new SaveSlotPanel(this, true);
        if (partySkin.Button(new Rect(panel.x + 54f + buttonWidth, panel.y + 236f, buttonWidth, 48f), "读取存档", true))
            slots = new SaveSlotPanel(this, false);
        if (GUI.Button(new Rect(panel.x + 36f, panel.y + 300f,
                buttonWidth, 52f), "返回主菜单", buttonStyle))
        {
            if (!SavePlayerTeams()) { CloseGameSettings(); return; }
            skipExitSave = true;
            CloseGameSettings();
            SceneManager.LoadScene("main_menu");
        }
        if (GUI.Button(new Rect(panel.x + 54f + buttonWidth, panel.y + 300f,
                buttonWidth, 52f), "继续游戏", buttonStyle))
        {
            CloseGameSettings();
        }

        DrawNoticeSettings(new Rect(panel.x+36,panel.y+365,width-72,84));
        partySkin.ThemeChooser(new Rect(panel.x+36,panel.y+455,width-72,91));
        GUI.Label(new Rect(panel.x + 36f, panel.y + 556f, width - 72f, 22f),
            "Esc 继续游戏    ·    逐层返回铁匠铺后，再按 Esc 暂停", smallStyle);
    }

    private void ToggleGameSettings()
    {
        if (gameSettingsOpen) CloseGameSettings();
        else OpenGameSettings();
    }

    private void OpenGameSettings()
    {
        if (gameSettingsOpen) return;
        dragging = false;
        GUIUtility.hotControl = 0;
        timeScaleBeforeSettings = Time.timeScale;
        Time.timeScale = 0f;
        if (battleScreen != null) battleScreen.enabled = false;
        gameSettingsOpen = true;
        settingsVolume = AudioListener.volume;
        settingsFullscreen = Screen.fullScreen;
    }

    private void CloseGameSettings()
    {
        if (!gameSettingsOpen) return;
        gameSettingsOpen = false;
        slots = null;
        Time.timeScale = timeScaleBeforeSettings;
        if (battleScreen != null) battleScreen.enabled = true;
        PlayerPrefs.Save();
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
        if (tab == TechnologyTab)
        {
            researchTeam = activeTeam;
            technologyScroll = Vector2.zero;
        }
        if (tab == 0) ResetTeamCards();
        if (tab == 5)
        {
            selectedBattleReportIndex = BattleReportStore.Reports.Count - 1;
            battleReportScroll = battleListScroll = Vector2.zero;
        }
        if (tab == 3) ResetEncyclopedia();
        if (tab == 1)
        {
            storageTeam = activeTeam;
            viewingBase = activeTeam.IsBase;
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
            pendingAction = ArtisanAction.None;
            blueprintUpgradeOpen = false;
            gemDetailsOpen = false;
            blueprintCollectionOpen = false;
            blueprintCraftOpen = false;
        }
        if (tab == 1)
        {
            DisplayedBag?.CloseDrag();
        }
    }

    private void DrawActiveMissionsPanel(Rect rect)
    {
        List<MissionInstance> missions = missionManager?.GetAccepted() ?? new List<MissionInstance>();
        int contracts=guilds?.Active ?? 0;
        Rect panel = InfoPage(rect, PartySkin.Scene.Missions, "任务", $"城市任务  {missions.Count}/8     行会委托  {contracts}/{guilds?.Capacity ?? GlobalTechnology.Initial(Technology.GuildContracts)}");
        if (PracticeState is PracticeProgress practice)
        {
            if (partySkin.Button(new Rect(panel.x,panel.y,206,34),practiceJournal ? "返回任务列表" :
                practice.Finished ? "自由任务 · 已完成" : $"自由任务  {(int)practice.stage+1}/{PracticeProgress.Tasks.Length}",practiceJournal))
            {
                practiceJournal=!practiceJournal;
                practiceScroll=Vector2.zero;
            }
            panel.yMin+=40;
            if (practiceJournal)
            {
                DrawPracticeJournal(panel,practice);
                return;
            }
        }
        if (contracts>0)
        {
            if (GUI.Button(new Rect(panel.x,panel.y,166,34),showGuildJournal ? "返回城市任务" : "查看行会委托",mapInfoButtonStyle))
                showGuildJournal=!showGuildJournal;
            panel.yMin+=40;
            if (showGuildJournal) { DrawGuildJournal(panel); return; }
        }
        if (missions.Count == 0)
        {
            selectedActiveMission = null;
            partySkin.Panel(panel);
            partySkin.Empty(panel, "暂无任务，可前往城市接取委托");
            return;
        }
        if (!missions.Contains(selectedActiveMission)) selectedActiveMission = missions[0];
        float contentTop = panel.y;
        float contentHeight = panel.height;
        float listWidth = Mathf.Clamp(panel.width * 0.39f, 360f, 500f);
        Rect listRect = new Rect(panel.x, contentTop, listWidth, contentHeight);
        Rect detailRect = new Rect(listRect.xMax + 12f, contentTop,
            panel.xMax - listRect.xMax - 12f, contentHeight);
        DrawActiveMissionList(listRect, missions);
        DrawActiveMissionDetail(detailRect, selectedActiveMission);
    }

    private void DrawActiveMissionList(Rect rect, List<MissionInstance> missions)
    {
        partySkin.Panel(rect);
        GUI.Label(new Rect(rect.x + 12f, rect.y + 8f, rect.width - 24f, 22f), "任务列表", labelStyle);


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
            if (MissionEntry(row,mission,selectedActiveMission==mission))
            {
                selectedActiveMission = mission;
            }
        }
        GUI.EndScrollView();
    }

    private void DrawActiveMissionDetail(Rect rect, MissionInstance mission)
    {
        partySkin.Panel(rect);
        if (mission == null)
        {
            GUI.Label(new Rect(rect.x + 16f, rect.y + 16f, rect.width - 32f, 44f),
                "选择左侧任务查看目标与进度。", smallStyle);
            return;
        }

        if(mission.commission!=null)
        {
            DrawLordOrder(rect,mission);
            if(!missionManager.IsAccepted(mission))selectedActiveMission=null;
            return;
        }
        bool canAbandon=mission!=lessonOrder;
        DrawMissionBook(new Rect(rect.x+18, rect.y+12, rect.width-30,
            Mathf.Max(1,rect.height-(canAbandon ? 78 : 28))),mission,false);
        if (canAbandon &&
            partySkin.Button(new Rect(rect.x+18, rect.yMax - 56f, 126f, 38f), "放弃任务"))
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
        Rect panel = InfoPage(rect, PartySkin.Scene.Citadel, "世界地图",
            $"种子 {settings.seed}   ·   {settings.SizeLabel}   ·   缩放 {zoom:P0}");
        Rect previewRect = new Rect(panel.x, panel.y, panel.width * .58f, panel.height);
        partySkin.Panel(previewRect);
        DrawRegionMapPreview(PartySkin.Inset(previewRect, 8));
        float listLeft = previewRect.xMax + 12f;
        DrawRegionList(listLeft, panel.y, panel.xMax - listLeft, panel.height);
    }

    private void DrawRegionMapPreview(Rect previewRect)
    {
        GUI.DrawTexture(previewRect, mapBackdropTexture);
        Rect mapRect = FitWorldRect(previewRect);
        if (world.texture != null)
        {
            DrawMapLayers(mapRect, previewRect, true);
        }
        if (DistrictMode) DrawDistrictOverlay(mapRect);
        else if (world.regionTexture != null)
        {
            GUI.DrawTexture(mapRect, world.regionTexture, ScaleMode.StretchToFill, true);
        }
        if (!DistrictMode && selectedRegionIndex >= 0 && world.regionMaskTextures != null &&
            selectedRegionIndex < world.regionCities.Count && Explored(world.regionCities[selectedRegionIndex].tile) &&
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

        DrawFog(mapRect,previewRect);
        DrawLastSeen(mapRect,true);
        float hexWidth = mapRect.width / Mathf.Max(1, world.width);
        float markerSize = Mathf.Max(10f, hexWidth * 0.85f);
        foreach (WorldLocation location in world.locations)
        {
            if (location.type==WorldLocationType.OwnedPlot || !Visible(location.tile)) continue;
            Vector2 point = TileToMapPoint(location.tile, mapRect);
            Rect marker = PixelRect(point.x - markerSize * 0.5f, point.y - markerSize * 0.72f,
                markerSize, markerSize);
            if (location.site == null) DrawMapLocation(location, point, mapRect, marker);
            DrawLocationBadge(location, marker, true);
            if (location.site != null || location.camp != null || PlayerHolding(location)) continue;
            DrawMarkerBanner(marker, LocationFaction(location), location.IsSettlement);
        }
        if (DistrictMode) DrawHoldingMarks(mapRect,previewRect,false);
        // 等建筑和资源画完再写地名，邻格的高建筑不会遮住文字。
        foreach (var city in world.regionCities)
        {
            if (!Visible(city.tile)) continue;
            var point = TileToMapPoint(city.tile,mapRect);
            string name = RegionDisplayName(city);
            float width = mapLabelStyle.CalcSize(new GUIContent(name)).x+10;
            var label = PixelRect(point.x-width/2,point.y+markerSize*.28f,width,20);
            if (DistrictMode)
            {
                label.x = Mathf.Clamp(label.x,previewRect.x,previewRect.xMax-width);
                PartySkin.Fill(label,new Color32(36,30,21,185),4);
            }
            GUI.Label(label,name,mapLabelStyle);
        }

        foreach (var warband in mapWarbands)
        {
            if (warband == null || warband.isGarrison || warband.isCamp || !Visible(warband.tile)) continue;
            var point = TileToMapPoint(warband.tile, mapRect);
            var bounds = new Rect(point.x-markerSize/2, point.y-markerSize/2, markerSize, markerSize);
            DrawTeamMarker(bounds, SelectMapMember(warband.Characters, warband.Members));
        }
        DrawConvoys(mapRect,true);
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
        partySkin.Panel(listRect);
        GUI.Label(new Rect(left + 14f, top + 10f, width - 28f, 22f), "区域列表", labelStyle);

        List<WorldLocation> cities = world.regionCities ?? new List<WorldLocation>();
        Rect viewport = new Rect(left + 8f, top + 40f,
            Mathf.Max(1f, width - 16f), Mathf.Max(1f, height - 48f));
        float contentWidth = Mathf.Max(1f, viewport.width - 18f);
        float rowsHeight = Mathf.Max(36f, cities.FindAll(c => c != null && Explored(c.tile)).Count * 46f);
        bool showDetails = selectedRegionIndex >= 0 && selectedRegionIndex < cities.Count &&
            Explored(cities[selectedRegionIndex].tile);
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
            if (city == null || !Explored(city.tile)) continue;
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
                RegionDisplayName(city), selected ? catalogActiveRowStyle : catalogRowStyle);
            GUI.Label(new Rect(row.x + 40f, row.y + 22f, row.width - 52f, 16f),
                !Visible(city.tile) ? "上次所见 · 暂无实时视野" : $"繁荣 {city.prosperity}  ·  城市 {GetRegionCityCount(i)}  ·  地标 {GetRegionLandmarkCount(i)}",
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

        if (!Visible(city.tile))
        {
            GUI.Label(new Rect(rect.x+14,rect.y+44,rect.width-28,52),$"{city.name} · {RegionDisplayName(city)}  （上次所见）",smallStyle);
            return;
        }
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

        if (DistrictMode)
        {
            GUI.Label(new Rect(rect.x+14,rect.y+146,rect.width-28,24),DistrictStatus(city),smallStyle);
            GUI.Label(new Rect(rect.x+14,rect.y+172,rect.width-28,rect.height-176),DistrictTerrain(city),smallStyle);
            return;
        }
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
        if (!Visible(city.tile)) return lastSeen.TryGetValue(city.tile, out var intel)
            ? FactionRegistry.Find(intel.owner)?.displayName ?? intel.name : city.name;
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
            if (location == null || location.type != WorldLocationType.City || !Explored(location.tile)) continue;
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
            if (location == null || location.IsSettlement || !Visible(location.tile)) continue;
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
            if (location == null || location.type != WorldLocationType.City || !Explored(location.tile)) continue;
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

    private Rect InfoPage(Rect view, PartySkin.Scene scene, string title, string description)
    {
        Rect body = partySkin.Page(view, scene, title, description);
        var close = new Rect(view.xMax - 116f, (view.y + body.y - 10f) / 2f - 18f, 98f, 36f);
        if (cityTool == CityTool.Technology && Teaching && Step is not (Lesson.Processing or Lesson.Counter))
            Guide(close, "关闭科技，返回铁匠铺。", 12);
        if (partySkin.Button(close, "关闭", true))
        {
            if (cityTool != CityTool.None) CloseCityTool();
            else SetActiveBottomTab(-1);
        }
        return body;
    }

    private Rect DrawPartyPage(Rect view, string title)
    {
        Rect panel = partySkin.Page(view, PartySkin.Scene.Inventory, title,
            title == "物品" ? (viewingBase ? "基地仓库" :
                (storageTeam ?? activeTeam).Name + "背包") : "基地仓库");
        partySkin.Panel(panel);
        return panel;
    }

    private void ResetCharacterDetails()
    {
        characterDetailScroll = Vector2.zero;
    }

    private static (string label,string value)[] HeroCombatValues(GameCharacter hero)
    {
        BattleActor combatant = BattleActor.FromCharacter(hero, BattleTeam.Left, 0);
        int characterMaxMorale = combatant.maxMorale;
        int characterMorale = combatant.morale;
        (string,string)[] combatValues =
        {
            ("名称",$"{hero.displayName}"),
            ("位阶",$"{hero.rank}"),
            ("种族",$"{hero.RaceLabel}"),
            ("等级",$"{hero.level}"),
            ("经验",$"{HeroGrowth.Progress(hero)}"),
            ("战斗职业",$"{hero.profession}"),
            ("定位",$"{HeroBalance.Label(hero.professionId)}"),
            ("生命力",$"{combatant.health}/{combatant.maxHealth}"),
            ("士气",$"{characterMorale}/{characterMaxMorale}"),
            ("攻击力",$"{combatant.attackPower}"),
            ("魔攻力",$"{combatant.magicPower}"),
            ("物防",$"{combatant.physicalDefense}"),
            ("魔防",$"{combatant.magicDefense}"),
            ("护盾",$"{combatant.shield}"),
            ("物理减伤",$"{combatant.TypeReduction(false):0.#}%"),
            ("魔法减伤",$"{combatant.TypeReduction(true):0.#}%"),
            ("近战减伤",$"{combatant.meleeDamageReduction}%"),
            ("远程减伤",$"{combatant.rangedDamageReduction}%"),
            ("攻击方式",$"{hero.AttackMethodLabel}"),
            ("攻击类型",$"{hero.AttackTypeLabel}"),
            ("攻击次数",$"{combatant.attackCount}"),
            ("攻击目标数",$"{hero.attackTargetCount}"),
            ("攻击效率",$"{combatant.attackEfficiency}%"),
            ("近战反击次数",$"{combatant.meleeCounterRemaining}"),
            ("近战反击效率",$"{combatant.meleeCounterEfficiency + combatant.EffectiveMeleeCounterEfficiencyBonus}%"),
            ("远程反击次数",$"{combatant.rangedCounterRemaining}"),
            ("远程反击效率",$"{combatant.rangedCounterEfficiency + combatant.EffectiveRangedCounterEfficiencyBonus}%"),
            ("突破效率",$"{combatant.breakthroughEfficiency}"),
            ("守护效率",$"{combatant.guardEfficiency}"),
            ("速度",$"{combatant.speed}"),
            ("位置",$"{hero.PositionLabel}"),
            ("攻击距离",$"{hero.attackRange}"),
            ("最大回复率",$"{combatant.maxRecoveryRate}%"),
            ("暴击率",$"{combatant.criticalChance}%"),
            ("暴击伤害",$"{combatant.criticalDamage}%")
        };
        return combatValues;
    }

    private void DrawHeroDetails(Rect body)
    {
        float width = body.width - 18f;
        string[] combatValues = System.Array.ConvertAll(HeroCombatValues(selectedCharacter),v=>v.label+"："+v.value);
        int columns = Mathf.Clamp(Mathf.FloorToInt(width / 180f), 1, 4);
        float combatGridHeight = Mathf.CeilToInt(combatValues.Length / (float)columns) * 22f;
        Rect content = new Rect(0f, 0f, width, combatGridHeight);
        characterDetailScroll = GUI.BeginScrollView(body, characterDetailScroll, content);
        DrawCatalogValues(content, combatValues, columns, memberTextStyle);
        GUI.EndScrollView();
    }

    private float CharacterSkillRows(GameCharacter character, float skillsTop, float width, bool draw)
    {
        if (draw) GUI.Label(new Rect(0f, skillsTop, width, 22f),
            character.HasProductionProfession ? "生产技能" : "战斗技能", labelStyle);
        float y = 26f;
        var sets = new List<string>();
        var resonance = DecorationRegistry.EvaluateResonance(character.equipmentSlots, sets);
        foreach (GameSkill skill in character.skills)
        {
            if (skill == null || skill.type != character.RoleSkillType) continue;
            string text = skill.DisplayLabel;
            var definition = HeroSkills.Find(skill.id);
            if (definition != null) text += "\n" + definition.Detail(character.rank, resonance, character.trait.Bonus(TraitId.灵感));
            float height = Mathf.Max(22, smallStyle.CalcHeight(new GUIContent(text),width) + 5);
            if (draw) GUI.Label(new Rect(0f, skillsTop + y, width, height), text, smallStyle);
            y += height;
        }
        foreach (var gem in character.GemSkills) sets.Add("宝石 · " + gem.Describe(resonance, character.trait.Bonus(TraitId.灵感)));
        foreach (string line in sets)
        {
            float height = smallStyle.CalcHeight(new GUIContent(line), width) + 5f;
            if (draw) GUI.Label(new Rect(0f, skillsTop + y, width, height), line, smallStyle);
            y += height;
        }
        if (draw && character.skills.Count == 0 && sets.Count == 0)
            GUI.Label(new Rect(0f, skillsTop + y, width, 22f), "暂无技能", smallStyle);
        return Mathf.Max(48,y);
    }

    private static string CharacterProfessionLabel(GameCharacter character)
    {
        if (character == null) return string.Empty;
        return character.HasProductionProfession
            ? $"生产职业：{character.productionProfession}"
            : $"战斗职业：{character.profession}  {HeroBalance.Label(character.professionId)}";
    }

    private static string CharacterSummary(GameCharacter character)
    {
        return character.HasProductionProfession
            ? $"{character.RaceLabel}  /  Lv.{character.level}  /  最高基础技能 {ArtisanGrowth.HighestBaseTier(character)}阶"
            : $"{character.RaceLabel}  /  {character.rank}阶  /  Lv.{character.level}";
    }

    private static string ProductionProgressLabel(GameCharacter character)
    {
        if (character == null || !character.HasProductionProfession) return "";
        return $"Lv.{character.level}    {ArtisanGrowth.Progress(character)}    可用技能点 {ArtisanGrowth.Points(character)}";
    }

    private bool PageCloseButton(Rect panel) =>
        GUI.Button(new Rect(panel.xMax - 112f, panel.y + 12f, 92f, 32f), "关闭", mapInfoButtonStyle);

    private void DrawEquipmentRecipePanel(Rect rect)
    {
        if (gemDetailsOpen && GemRegistry.Find(selectedBlueprintId) is GemDefinition gem)
        {
            DrawGemBlueprintDetails(rect, gem);
            return;
        }
        if (blueprintCollectionOpen)
        {
            blueprintCollectionOpen = DrawEquipmentCollection(rect);
            return;
        }
        List<EquipmentDefinition> visibleBlueprints = GetFilteredBlueprints();
        List<GemDefinition> gems = GetFilteredGemBlueprints();
        bool gemPage = selectedBlueprintTypeFilter == 100;
        bool selectedVisible = gemPage
            ? gems.Exists(g => g.id == selectedBlueprintId)
            : visibleBlueprints.Exists(d => d.id == selectedBlueprintId);
        if (!selectedVisible)
        {
            blueprintCraftOpen = false;
            selectedBlueprintId = gemPage ? (gems.Count > 0 ? gems[0].id : null)
                : (visibleBlueprints.Count > 0 ? visibleBlueprints[0].id : null);
            blueprintDetailScroll = Vector2.zero;
            craftNotice = null;
        }
        int count = gemPage ? gems.Count : visibleBlueprints.Count;
        string summary=$"本类已解锁 {count} 种";
        if(BlueprintAction!=ArtisanAction.None) summary=$"{BlueprintAction} · 双击装备图纸查看效果，再确认使用";
        else if(!gemPage && blacksmithWorkshop.BlueprintProficiency.designs is MasterDesignBook book)
        {
            var available=string.Join("、",Enumerable.Range(1,7).Where(book.Available));
            if(available.Length>0) summary+="    ·    可改造 "+available+" 阶";
        }
        Rect panel = InfoPage(rect, PartySkin.Scene.Blueprints, "图纸", summary);
        if (BlueprintAction==ArtisanAction.None && partySkin.Button(new Rect(rect.xMax - 226, (rect.y + panel.y - 10) / 2 - 18, 102, 36), "收藏室", false, true))
            blueprintCollectionOpen = true;
        Rect filterRect = new Rect(panel.x, panel.y, panel.width, 34f);
        float top = filterRect.yMax + 10f;
        float galleryWidth = BlueprintGalleryWidth(panel.width);
        Rect galleryRect = new Rect(panel.x, top, galleryWidth, panel.yMax - top);
        Rect inspectorRect = Rect.MinMaxRect(galleryRect.xMax + 12f, top, panel.xMax, panel.yMax);
        DrawRecipeCards(galleryRect, visibleBlueprints, gemPage ? gems : null);
        DrawBlueprintInspector(inspectorRect);
        DrawBlueprintTypeFilters(filterRect);
    }

    private List<EquipmentDefinition> GetFilteredBlueprints()
    {
        var result = new List<EquipmentDefinition>();
        if (selectedBlueprintTypeFilter == 100) return result;
        foreach (EquipmentDefinition definition in EquipmentRegistry.Definitions)
        {
            if (definition == null || !BlueprintMatchesTypeFilter(definition)) continue;
            if (!blacksmithWorkshop.BlueprintProficiency.HasBlueprint(definition.id)) continue;
            result.Add(definition);
        }
        result.Sort(CompareBlueprints);
        return result;
    }

    private static int CompareBlueprints(EquipmentDefinition left,EquipmentDefinition right)
    {
        int rank = left.rank.CompareTo(right.rank);
        if (rank != 0) return rank;
        int category = string.CompareOrdinal(left.category, right.category);
        return category != 0 ? category : string.CompareOrdinal(left.displayName, right.displayName);
    }

    private List<GemDefinition> GetFilteredGemBlueprints()
    {
        var result = new List<GemDefinition>();
        if (selectedBlueprintTypeFilter != 100) return result;
        foreach (GemDefinition definition in GemRegistry.Definitions)
        {
            if (definition != null && blacksmithWorkshop.BlueprintProficiency.HasBlueprint(definition.id)) result.Add(definition);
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
        var types=EquipmentSpecializationRules.Definitions;
        return selectedBlueprintTypeFilter>0 && selectedBlueprintTypeFilter<=types.Count &&
               definition.category==types[selectedBlueprintTypeFilter-1].category;
    }

    private static float BlueprintGalleryWidth(float width) => Mathf.Max(200f, Mathf.Min(width * .51f, width - 490f));

    private void DrawRecipeCards(Rect rect, List<EquipmentDefinition> gear, List<GemDefinition> gems, bool catalog=false)
    {
        ref Vector2 scroll = ref (catalog ? ref catalogScroll : ref blueprintGalleryScroll);
        bool gemPage = gems != null;
        int count = gemPage ? gems.Count : gear.Count;
        if (!catalog)
        {
            partySkin.Panel(rect);
            if (count == 0)
            {
                partySkin.Empty(rect, "当前分类暂无图纸");
                return;
            }
            GUI.Label(new Rect(rect.x + 16, rect.y + 9, rect.width - 32, 24),
                (gemPage ? "宝石图纸" : "装备图纸") + "    ·    双击查看详情", partySkin.section);
        }
        Rect view = PartySkin.Inset(rect, 10);
        view.yMin += 30;
        int columns = Mathf.Max(1, Mathf.FloorToInt((view.width - 18) / (gemPage ? 172f : 150f)));
        float width = (view.width - 18) / columns;
        // 装备和宝石共用行距，在常用窗口高度下保留完整的末行名称和进度条。
        int visibleRows = Mathf.Max(1, Mathf.RoundToInt(view.height / 194f));
        float height = Mathf.Clamp(Mathf.Floor(view.height / visibleRows), 186f, 214f);
        Rect content = new Rect(0, 0, view.width - 18, Mathf.CeilToInt(count / (float)columns) * height);
        bool hoverGallery=GUI.enabled && view.Contains(Event.current.mousePosition);
        scroll = GUI.BeginScrollView(view, scroll, content);
        for (int i = 0; i < count; i++)
        {
            Rect cell = new Rect(i % columns * width + 3, i / columns * height, width - 6, height - 7);
            if (cell.yMax < scroll.y || cell.y > scroll.y + view.height) continue;
            var card=cell;
            card.yMax-=catalog ? InventorySystem.SlotGrid.CaptionHeight+20 : RecipeCaptionHeight;
            if(!gemPage) card=GearPicture(card);
            string id = gemPage ? gems[i].id : gear[i].id;
            string name = gemPage ? gems[i].displayName : gear[i].displayName;
            bool onImage=hoverGallery && card.Contains(Event.current.mousePosition);
            partySkin.Tile(card, catalog ? catalogGear==gear[i] : selectedBlueprintId == id, onImage);
            if(!gemPage && onImage)
            {
                var traits=KnownTraits(id);
                if(traits.Count>0) craftTip=traits.Label;
            }
            if(gemPage) DrawPlanArt(AtCenter(card.center,card.width-8,124),GetItemIcon(id),id,card);
            else DrawGearPicture(card,gear[i]);
            if (catalog)
            {
                var caption=card;
                caption.yMax+=InventorySystem.SlotGrid.CaptionHeight;
                partySkin.ItemCaption(caption,name);
                GUI.Label(new Rect(card.x+3,caption.yMax,card.width-6,20),
                    $"{gear[i].rank} 阶 · {gear[i].TypeLabel}", partySkin.center);
                if (GUI.Button(card, GUIContent.none, GUIStyle.none) && catalogGear!=gear[i])
                {
                    catalogGear=gear[i];
                    catalogGearScroll=Vector2.zero;
                }
                continue;
            }
            RecipeMarks(card,id);
            Event input = Event.current;
            bool doubleClick = GUI.enabled && input.type == EventType.MouseDown &&
                input.button == 0 && input.clickCount == 2 && selectedBlueprintId == id && card.Contains(input.mousePosition);
            if (doubleClick)
            {
                input.Use();
                if (gemPage) OpenGemDetails();
                else OpenBlueprintUpgradePanel(gear[i]);
            }
            if (GUI.Button(card, GUIContent.none, GUIStyle.none))
            {
                selectedBlueprintId = id;
                blueprintCraftOpen = false;
                blueprintDetailScroll = Vector2.zero;
                craftNotice = null;
            }
            float target = gemPage ? BlueprintProficiencyTracker.GetGemMasteryPointTarget(gems[i])
                : EquipmentCraftQualityRules.GetMasteryPointTarget(gear[i]);
            RecipeCaption(card,name,id,target,hoverGallery);
        }
        GUI.EndScrollView();
    }

    private void DrawBlueprintTypeFilters(Rect rect)
    {
        int last=EquipmentSpecializationRules.Definitions.Count+1;
        float pitch=Mathf.Min(rect.width/(last+1),36);
        for(int i=0;i<=last;i++)
        {
            var cell=new Rect(rect.x+i*pitch,rect.y,pitch,rect.height);
            if (i==last && BlueprintAction!=ArtisanAction.None) break;
            int key=i==0?-1:i==last?100:i;
            bool active=selectedBlueprintTypeFilter==key;
            if(!(i==last?BagCategoryButton(cell,InventoryCategory.Gems,active):EquipmentTypeButton(cell,i,active))) continue;
            selectedBlueprintTypeFilter=key;
            blueprintCraftOpen=false;
            blueprintGalleryScroll=blueprintDetailScroll=Vector2.zero;
            craftNotice=null;
        }
    }

    private void DrawBlueprintInspector(Rect rect)
    {
        if (rect.width <= 40f || rect.height <= 60f) return;
        partySkin.Panel(rect);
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

        DrawEquipmentBlueprintPreview(rect, definition);
    }

    private void DrawGemMaterialLine(Rect rect, string itemId, string text)
    {
        SourceHint(rect, itemId);
        Texture2D icon = GetItemIcon(itemId);
        if (icon != null)
        {
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.height, rect.height),
                icon, ScaleMode.ScaleToFit, true);
            DemandMark(new Rect(rect.x,rect.y,rect.height,rect.height),itemId);
            rect.xMin += rect.height + 5f;
        }
        GUI.Label(rect, text, smallStyle);
    }

    private void DrawGemBlueprintInspector(Rect rect, GemDefinition definition)
    {
        GUI.Label(new Rect(rect.x + 18f, rect.y + 8f, rect.width - 36f, 26f),
            definition.displayName, headingStyle);
        GUI.Label(new Rect(rect.x + 18f, rect.y + 36f, rect.width * 0.56f, 18f),
            $"宝石 / 位阶 {definition.rank} / 需 {definition.RequiredSocketLevel} 级凹槽", smallStyle);
        if (!gemDetailsOpen && partySkin.Button(new Rect(rect.xMax - 95, rect.y + 12, 78, 36), "详情"))
            OpenGemDetails();

        Rect body = new Rect(rect.x + 18f, rect.y + 62f,
            rect.width - 36f, Mathf.Max(0f, rect.height - 72f));
        string ability = "绑定技能 · " + definition.ability.Describe() + "\n" + definition.ability.ScalingLabel;
        float abilityHeight = smallStyle.CalcHeight(new GUIContent(ability), Mathf.Max(120f, body.width - 18f)) + 8f;
        float height = 280f + abilityHeight + 24f * (definition.materialRequirements.Count + definition.rawMaterials.Count);
        Rect content = new Rect(0f, 0f, Mathf.Max(120f, body.width - 18f), height);
        blueprintDetailScroll = GUI.BeginScrollView(body, blueprintDetailScroll, content);
        float textX = gemDetailsOpen ? 0f : 88f;
        if (!gemDetailsOpen)
            GUI.DrawTexture(new Rect(0f, 0f, 72f, 72f), GetItemIcon(definition.id), ScaleMode.ScaleToFit, true);
        GUI.Label(new Rect(textX, 0f, content.width - textX, 22f),
            $"单次基础消耗 {FormatCraftDuration(definition.craftTimeSeconds)}    三项属性各自判定损耗", smallStyle);
        GUI.Label(new Rect(textX, 26f, content.width - textX, 22f),
            $"从原石开始共 {definition.totalOperations} 次加工    基础消耗 {FormatCraftDuration(definition.totalSeconds)}", smallStyle);
        GUI.Label(new Rect(textX, 52f, content.width - textX, 22f),
            $"原石总价值 {definition.totalMaterialValue:N0} 金币", smallStyle);
        GUI.Label(new Rect(0f, 82f, content.width, abilityHeight), ability, smallStyle);
        float top = 86f + abilityHeight;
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
                $"{raw.rank}阶  {raw.displayName} *{stone.Value}");
            top += 24f;
        }
        GUI.Label(new Rect(0f, top, content.width, 22f), "工匠技能要求", labelStyle);
        top += 28f;
        foreach (GemSkillRequirement requirement in definition.skillRequirements)
        {
            if (requirement == null) continue;
            int level = blacksmithWorkshop.StationSkills(BlacksmithFunction.Processing)?.GetSkillLevel(requirement.id, SkillType.Production) ?? 0;
            GUI.Label(new Rect(0f, top, content.width, 22f),
                $"{requirement.displayName}  {level}/{requirement.level}  [{(level >= requirement.level ? "满足" : $"缺少 {requirement.level - level} 级")}]",
                smallStyle);
            top += 24f;
        }
        GUI.EndScrollView();
    }

    private EquipmentDefinition FindSelectedBlueprint()
    {
        if (string.IsNullOrEmpty(selectedBlueprintId)) return null;
        return EquipmentRegistry.Find(selectedBlueprintId);
    }

    private void DrawBattleReportPanel(Rect rect)
    {
        var reports = BattleReportStore.Reports;
        Rect body = InfoPage(rect, PartySkin.Scene.Reports, "战报", $"历史战斗   {reports.Count} 场");
        if (reports.Count == 0)
        {
            partySkin.Panel(body);
            partySkin.Empty(body, "暂无战报，战斗结束后可在这里回顾");
            return;
        }
        selectedBattleReportIndex = Mathf.Clamp(selectedBattleReportIndex, 0, reports.Count - 1);
        Rect list = new Rect(body.x, body.y, Mathf.Clamp(body.width * .3f, 260, 410), body.height);
        partySkin.Panel(list);
        GUI.Label(new Rect(list.x + 16, list.y + 9, list.width - 32, 26), "最近战斗", partySkin.section);
        Rect view = PartySkin.Inset(list, 10);
        view.yMin += 32;
        const float step = 74;
        Rect content = new Rect(0, 0, view.width - 18, reports.Count * step);
        battleListScroll = GUI.BeginScrollView(view, battleListScroll, content);
        for (int i = 0; i < reports.Count; i++)
        {
            int index = reports.Count - 1 - i;
            var report = reports[index];
            Rect row = new Rect(0, i * step, content.width, step - 6);
            partySkin.Tile(row, selectedBattleReportIndex == index, row.Contains(Event.current.mousePosition));
            partySkin.DrawEmblem(new Rect(9, row.y + 12, 41, 41), PartySkin.Emblem.Swords);
            GUI.Label(new Rect(58, row.y + 3, row.width - 66, 39), report.title, labelStyle);
            GUI.Label(new Rect(58, row.y + 40, row.width - 66, 22),
                $"{report.resultText}   ·   {report.totalRounds} 回合", smallStyle);
            if (GUI.Button(row, GUIContent.none, GUIStyle.none))
            {
                selectedBattleReportIndex = index;
                battleReportScroll = Vector2.zero;
            }
        }
        GUI.EndScrollView();

        Rect detail = Rect.MinMaxRect(list.xMax + 12, list.y, body.xMax, body.yMax);
        partySkin.Panel(detail);
        var current = reports[selectedBattleReportIndex];
        GUI.Label(new Rect(detail.x + 20, detail.y + 9, detail.width - 40, 32), current.title, headingStyle);
        GUI.Label(new Rect(detail.x + 20, detail.y + 41, detail.width - 40, 23),
            $"{current.resultText}    ·    共 {current.totalRounds} 回合", smallStyle);
        PartySkin.Fill(new Rect(detail.x + 18, detail.y + 70, detail.width - 36, 1), PartySkin.Rule);
        view = PartySkin.Inset(detail, 14);
        view.yMin += 64;
        if (current.player.participants + current.opponent.participants > 0)
        {
            GUI.Label(new Rect(view.x + 6, view.y, view.width - 12, 23), "我方  " + current.player.Summary, smallStyle);
            GUI.Label(new Rect(view.x + 6, view.y + 24, view.width - 12, 23), "敌方  " + current.opponent.Summary, smallStyle);
            PartySkin.Fill(new Rect(view.x, view.y + 49, view.width, 1), PartySkin.Rule);
            view.yMin += 54;
        }
        var lines = current.logLines;
        if (lines.Count == 0)
        {
            GUI.Label(view, "本场没有详细记录", partySkin.dim);
            return;
        }
        float width = view.width - 18f;
        if (measuredReport != current || measuredWidth != width || lineOffsets.Count != lines.Count + 1)
        {
            measuredReport = current;
            measuredWidth = width;
            lineOffsets.Clear();
            lineOffsets.Add(0);
            foreach (string line in lines)
                lineOffsets.Add(lineOffsets[lineOffsets.Count - 1] + partySkin.body.CalcHeight(new GUIContent(line), width - 20f) + 11f);
        }
        content = new Rect(0, 0, width, lineOffsets[lines.Count]);
        battleReportScroll = GUI.BeginScrollView(view, battleReportScroll, content);
        for (int i = 0; i < lines.Count; i++)
        {
            if (lineOffsets[i + 1] < battleReportScroll.y) continue;
            if (lineOffsets[i] > battleReportScroll.y + view.height) break;
            Rect line = new Rect(0, lineOffsets[i], width, lineOffsets[i + 1] - lineOffsets[i]);
            if (i % 2 == 0) PartySkin.Fill(line, new Color32(176, 137, 70, 24), 4);
            GUI.Label(new Rect(10, line.y, width - 20, line.height), lines[i], partySkin.body);
        }
        GUI.EndScrollView();
    }

    private readonly List<float> lineOffsets = new();
    private BattleReport measuredReport;
    private float measuredWidth;

    private void DrawEncyclopediaPanel(Rect rect)
    {
        Rect panel = InfoPage(rect, PartySkin.Scene.Library, "百科", EncyclopediaConcepts[encyclopediaConcept] + "图鉴");
        DrawEncyclopediaConceptTabs(new Rect(panel.x, panel.y, panel.width, 34));
        Rect contentRect = panel;
        contentRect.yMin += 44;
        if (encyclopediaConcept == 0)
        {
            DrawUnitCatalogContent(contentRect);
        }
        else if (encyclopediaConcept == 1)
        {
            DrawEquipmentCatalog(contentRect);
        }
        else
        {
            DrawCatalogCards(contentRect);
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
            if (partySkin.Button(buttonRect, EncyclopediaConcepts[index], false, selected) && !selected)
            {
                ResetCatalogEquipment();
                encyclopediaConcept = index;
                catalogQuery = "";
                GUI.FocusControl(null);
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

    private void DrawRegisteredUnitList(Rect rect)
    {
        partySkin.Panel(rect);
        GUI.Label(new Rect(rect.x + 12f, rect.y + 10f, rect.width - 24f, 22f), "单位目录", partySkin.section);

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
                    $"{(isExpanded ? "−" : "+")}  {GetRaceLabel(race)}  ({count})", isSelectedRace, true))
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
        partySkin.Panel(rect);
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
            catalogDetailScroll = Vector2.zero;
        }
        if (DrawCatalogSelection(detailedButton, "详细", showDetailedUnitInfo))
        {
            showDetailedUnitInfo = true;
            catalogDetailScroll = Vector2.zero;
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

    private void DrawCompactCatalogUnit(Rect viewport, GameUnit unit)
    {
        Rect portrait = GetCatalogPortraitRect(viewport);
        float infoLeft = portrait.width + 24f;
        float infoWidth = viewport.width - infoLeft - 18f;
        int equipmentColumns = Mathf.Max(1, Mathf.FloorToInt(infoWidth / 150f));
        int equipmentRows = Mathf.CeilToInt(unit.EquipmentSlotCount / (float)equipmentColumns);
        float equipmentHeight = 34f + equipmentRows * 50f;
        float height = Mathf.Max(portrait.height + 68f,
            188f + equipmentHeight + 46f * Mathf.Max(1, unit.skills.Count));
        Rect rect = new Rect(0, 0, viewport.width - 18, Mathf.Max(viewport.height, height));
        catalogDetailScroll = GUI.BeginScrollView(viewport, catalogDetailScroll, rect);
        portrait.position = Vector2.zero;
        DrawCatalogPortrait(portrait, unit);
        BattleActor combatant = BattleActor.FromUnit(unit, BattleTeam.Left, 0);
        int maxHealth = combatant.maxHealth;
        int health = combatant.health;
        int maxMorale = combatant.maxMorale;
        int morale = combatant.morale;

        GUI.Label(new Rect(infoLeft, rect.y, infoWidth, 24f), "基础属性", partySkin.section);
        string[] values =
        {
            $"生命力：{health}/{maxHealth}",
            $"士气：{morale}/{maxMorale}",
            $"攻击力：{combatant.attackPower}",
            $"魔攻力：{combatant.magicPower}",
            $"物防：{combatant.physicalDefense}",
            $"魔防：{combatant.magicDefense}",
            $"单兵护盾：{combatant.UnitShield}"
        };
        DrawCatalogValues(new Rect(infoLeft, rect.y + 34f, infoWidth, 104f), values, 2, partySkin.body);

        float equipmentTop = rect.y + 148f;
        DrawEquipmentSlots(new Rect(infoLeft, equipmentTop, infoWidth, equipmentHeight),
            unit, equipmentColumns, "可穿戴装备");

        float skillsTop = equipmentTop + equipmentHeight + 10f;
        GUI.DrawTexture(new Rect(infoLeft, skillsTop, infoWidth, 1f), navigationDividerTexture);
        GUI.Label(new Rect(infoLeft, skillsTop, infoWidth, 24f), "技能", labelStyle);
        DrawSkillList(new Rect(infoLeft, skillsTop + 30f, infoWidth, rect.yMax - (skillsTop + 30f)), unit);
        GUI.EndScrollView();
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
            $"单兵护盾：{combatant.UnitShield}",
            $"物理减伤：{combatant.TypeReduction(false):0.#}%",
            $"魔法减伤：{combatant.TypeReduction(true):0.#}%",
            $"近战减伤：{combatant.meleeDamageReduction}%",
            $"远程减伤：{combatant.rangedDamageReduction}%",
            $"攻击方式：{unit.AttackMethodLabel}",
            $"攻击类型：{unit.AttackTypeLabel}",
            $"攻击次数：{unit.attackCount}",
            $"攻击目标数：{unit.attackTargetCount}",
            $"攻击效率：{combatant.attackEfficiency}%",
            $"近战反击次数：{unit.meleeCounterCount}",
            $"近战反击效率：{combatant.meleeCounterEfficiency + combatant.EffectiveMeleeCounterEfficiencyBonus}%",
            $"远程反击次数：{unit.rangedCounterCount}",
            $"远程反击效率：{combatant.rangedCounterEfficiency + combatant.EffectiveRangedCounterEfficiencyBonus}%",
            $"突破效率：{combatant.breakthroughEfficiency}",
            $"守护效率：{combatant.guardEfficiency}",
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

        var portraitRect = new Rect(0f, 0f, portraitWidth, portraitWidth);
        if (showSlots) DrawCatalogPortrait(portraitRect, unit);
        else DrawUnitPortrait(portraitRect, unit);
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

            Rect iconRect = new Rect(rect.x, top + 1f, 38f, 38f);
            partySkin.Skill(iconRect, group[0]);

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
            PartySkin.Fill(slotRect, new Color32(189, 150, 85, 35), 5);
            GUI.Label(new Rect(slotRect.x + 8f, slotRect.y + 3f, slotRect.width - 16f, 18f),
                $"{index + 1}  {slot.CategoryLabel}", smallStyle);
            GUI.Label(new Rect(slotRect.x + 8f, slotRect.y + 21f, slotRect.width - 16f, 18f),
                $"{slot.minRank}–{slot.maxRank}阶  品质不限  {slot.armamentPercent:0}%", smallStyle);
        }
    }

    private static Rect GetCatalogPortraitRect(Rect rect)
    {
        float side = Mathf.Min(Mathf.Clamp(rect.width * 0.21f, 120f, 180f), Mathf.Max(0f, rect.height));
        return new Rect(rect.x, rect.y, side, side);
    }

    // 百科仅预览外观，不能改写注册表模板的装备或已部署编队的武装度。
    private void DrawCatalogPortrait(Rect rect, GameUnit unit)
    {
        float step = (rect.width + 3f) / 3f;
        for (int i = 0; i < CatalogGearLabels.Length; i++)
        {
            var tab = new Rect(rect.x + i * step, rect.yMax + 6f, step - 3f, 30f);
            if (DrawCatalogSelection(tab, CatalogGearLabels[i], catalogPortraitTier == i))
                catalogPortraitTier = i;
        }
        GUI.Label(new Rect(rect.x - 4f, rect.yMax + 38f, rect.width + 8f, 24f),
            CatalogGearRanges[catalogPortraitTier], partySkin.center);
        partySkin.Panel(rect, true);
        string suffix = catalogPortraitTier switch { 0 => "_low", 2 => "_high", _ => "" };
        DrawUnitPortrait(PartySkin.Inset(rect, 8), unit, suffix);
    }

    private void DrawUnitPortrait(Rect rect, GameUnit unit, string preview = null)
    {
        if (rect.width <= 0f || rect.height <= 0f) return;
        Texture2D portrait = preview == null ? GetUnitPortrait(unit) : GetUnitPortraitVariant(unit, preview);
        if (!portrait) return;
        if (unitBusts.Contains(portrait)) DrawMaskedPortrait(rect, portrait);
        else GUI.DrawTexture(rect, portrait, ScaleMode.ScaleToFit, true);
    }

    // 地图、百科只裁下沿，保留上方的头盔、翅膀和兵器。其他界面直接使用原图。
    private static void DrawMaskedPortrait(Rect bounds, Texture2D portrait)
    {
        if (!portrait || bounds.width <= 0 || bounds.height <= 0) return;
        float scale = Mathf.Min(bounds.width / portrait.width, bounds.height / portrait.height);
        Vector2 size = new Vector2(portrait.width, portrait.height) * scale;
        float radius = Mathf.Min(size.x, size.y) * 0.5f;
        GUI.DrawTexture(new Rect(bounds.center - size * 0.5f, size), portrait, ScaleMode.StretchToFill,
            true, 0f, Color.white, Vector4.zero, new Vector4(0, 0, radius, radius));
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

    private bool DrawCatalogSelection(Rect rect, string text, bool selected, bool alignLeft = false,
        Texture2D portrait = null)
    {
        if (!alignLeft && rect.height <= 42) return partySkin.Button(rect, text, false, selected);
        partySkin.Tile(rect, selected, rect.Contains(Event.current.mousePosition));

        bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        GUIStyle style = alignLeft ? selected ? catalogActiveRowStyle : catalogRowStyle
            : selected ? activeTabStyle : tabStyle;
        if (portrait)
        {
            float size = Mathf.Min(rect.height - 8, rect.width * .22f);
            DrawMaskedPortrait(new Rect(rect.x + 5, rect.center.y - size / 2, size, size), portrait);
            rect.xMin += size + 2;
        }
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
                partySkin.Tile(rect, selected, hovered);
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
        float size = Mathf.Max(18f, Mathf.Round(hexWidth * (player ? 0.82f : 0.72f) * TeamMarkerScale));
        return new Rect(Mathf.Floor(point.x - size * .5f + .5f),
            Mathf.Floor(point.y - size * .72f + .5f), size, size);
    }

    private static float BattleMarkerSize(float hexWidth) =>
        Mathf.Max(20f, hexWidth * 0.82f * TeamMarkerScale);

    private const int GlowSourceSize = 128;
    private const int GlowPadding = 16;
    private const int GlowSize = GlowSourceSize + GlowPadding * 2;

    private void DrawTeamPortrait(Rect bounds, TeamMember member, bool active)
    {
        Texture2D portrait = member.Present ? MemberPortrait(member) : playerTexture;
        bool masked = unitBusts.Contains(portrait);
        if (active)
        {
            if (!teamGlowCache.TryGetValue(portrait, out Texture2D glow))
            {
                glow = CreateTeamGlow(portrait, masked);
                teamGlowCache.Add(portrait, glow);
            }

            // 按头像的实际宽高比对齐，四周留出光晕衰减的空间。
            float scale = Mathf.Min(bounds.width / portrait.width, bounds.height / portrait.height);
            Vector2 size = new Vector2(portrait.width, portrait.height) * (scale * GlowSize / GlowSourceSize);
            GUI.DrawTexture(new Rect(bounds.center - size * 0.5f, size), glow, ScaleMode.StretchToFill, true);
        }
        if (masked) DrawMaskedPortrait(bounds, portrait);
        else GUI.DrawTexture(bounds, portrait, ScaleMode.ScaleToFit, true);
    }

    // 立绘资源未开启 Read/Write。每种头像首次选中时只读一次缩小后的透明度。
    private static Texture2D CreateTeamGlow(Texture2D portrait, bool masked)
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
            if (masked)
            {
                // ReadPixels 从左下角开始。先裁去两侧的底角，避免选中光晕露出方形底边。
                float w = portrait.width, h = portrait.height;
                float radius = Mathf.Min(w, h) * 0.5f;
                for (int y = 0; y < GlowSourceSize / 2; y++)
                {
                    float dy = radius - (y + 0.5f) * h / GlowSourceSize;
                    if (dy <= 0f) break;
                    float inset = radius - Mathf.Sqrt(radius * radius - dy * dy);
                    int cut = Mathf.RoundToInt(inset * GlowSourceSize / w);
                    for (int x = 0; x < cut; x++)
                    {
                        pixels[y * GlowSourceSize + x].a = 0;
                        pixels[(y + 1) * GlowSourceSize - 1 - x].a = 0;
                    }
                }
            }
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            if (Application.isPlaying) Destroy(sample);
            else DestroyImmediate(sample);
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
        float size = 2 * Mathf.Clamp(Mathf.Round(marker.width * .08f), 2, 7);
        Rect badge = new Rect(marker.x + Mathf.Floor((marker.width - size) / 2),
            marker.yMax - Mathf.Round(size * .7f), size, size);
        Matrix4x4 previous = GUI.matrix;
        GameUi.RotateAt(45f, badge.center);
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
                !Visible(warband.tile)) continue;
            AddTeamMarker(warband.Mobile ? warband.displayPosition : TileCenter(warband.tile),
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
                PartySkin.Fill(marker.more, PartySkin.Teal, 4);
                GUI.Label(marker.more, $"+{marker.count - MaxTeamMarkers}", mapLabelStyle);
            }
            Rect bounds = marker.bounds;
            if (marker.slot >= MaxTeamMarkers || !bounds.Overlaps(viewport)) continue;
            PlayerTeam team = marker.team;
            MapWarband warband = marker.warband;
            if (team != null)
            {
                DrawTeamMarker(bounds, SelectMapMember(team.Characters.Members, team.Units.Members), team == activeTeam);
                if (marker.count == 1 || team == activeTeam) DrawFullBag(bounds, team);
            }
            else
            {
                if (!warband.isCamp || marker.count > 1)
                    DrawTeamMarker(bounds, SelectMapMember(warband.Characters, warband.Members));
                if (warband.huntOrigin != null)
                {
                    var badge = new Rect(bounds.xMax - 13, bounds.y - 4, 21, 21);
                    GUI.DrawTexture(badge, Texture2D.whiteTexture, ScaleMode.StretchToFill, true,
                        0, new Color32(172, 45, 24, 255), 0, 10);
                    GUI.Label(badge, "!", mapLabelStyle);
                }
            }
            DrawMarkerBanner(bounds, team != null ? PlayerBanner : warband.faction, left: true);
            bool compare = warband != null && warband.CanFight;
            if (compare && selectedMapWarband != warband && !bounds.Contains(Event.current.mousePosition)) continue;
            bool onGuard = team != null && guardTiles.Contains(team.currentTile);
            if (onGuard && marker.count > 1) continue;
            if (marker.count > 1 && !bounds.Contains(Event.current.mousePosition)) continue;
            string label;
            if (team != null) label = team == activeTeam ? $"【{team.Name}】" : team.Name;
            else
            {
                string heroCount = warband.HeroCount > 0 ? $"+{warband.HeroCount}英雄" : "";
                label = $"{warband.displayName} ({warband.FormationCount}{heroCount})";
            }
            float y = marker.count > 1 ? bounds.y - 26f : bounds.yMax + (compare || onGuard ? 20f : 2f);
            // 肖像已对齐像素。奇数宽时若再对绝对中心做银行家舍入，标签会交替跳过一列。
            GUI.Label(new Rect(bounds.x + Mathf.Floor(bounds.width / 2) - 140, y, 280, 24), label, playerLabelStyle);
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
            float wobble = Mathf.Sin(Time.time * 8f) * BattleMarkerWobble;

            if (Event.current.type == EventType.Repaint)
            {
                Rect leftMarker = PixelRect(point.x - size + wobble, point.y - size * 0.85f, size, size);
                Rect rightMarker = PixelRect(point.x - wobble, point.y - size * 0.85f, size, size);
                DrawTeamMarker(leftMarker, SelectBattleMember(encounter.Battle, BattleTeam.Left),
                    activeTeam.encounter == encounter);
                DrawTeamMarker(rightMarker, SelectBattleMember(encounter.Battle, BattleTeam.Right));
                DrawMarkerBanner(leftMarker, PlayerBanner, left: true);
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
        for (int i = mapWarbands.Count - 1; i >= 0; i--)
            if (mapWarbands[i].homeLocation?.camp == camp) RemoveForce(mapWarbands[i]);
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
        team.CancelMovement();
        team.displayPos = TileCenter(team.currentTile);
        team.StopGathering();
        missionManager?.MarkPlayerEngagement(enemy);
        GameWarband playerSide = BuildPlayerBattleWarband(team);
        GameWarband enemySide = BuildMapWarbandBattle(enemy);
        BattleRules rules = CreateBattleRules();
        int randomSeed = new System.Random(settings.seed ^ enemy.tile.x ^ enemy.tile.y).Next();

        var encounter = new BattleEncounter(playerSide, enemySide, rules, randomSeed, team.currentTile,
            enemy.camp, enemy, beforeFirstRound: craftBlessing.ApplyToBattle);
        team.encounter = encounter;
        battleEncounters.Add(encounter);
        CraftAudio.Play(Cue.Battle);
        NotifyBattle(team);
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
                    craftBlessing.SettleBattle(encounter.Battle);
                    var contractBonus=BattleLoot.ContractBonus.None;
                    if (!encounter.IsArena)
                    {
                        ApplyPlayerCasualties(team, encounter);
                        if(DistrictMode)
                            foreach(var actor in encounter.Battle.Actors)
                                if(actor.team==BattleTeam.Left && actor.SourceFormation?.character is GameCharacter hero &&
                                    System.Linq.Enumerable.Contains(team.Characters.Members,hero)) SaveHeroWounds(hero,actor);
                    }
                    if (encounter.resultStatus == BattleStatus.LeftVictory)
                    {
                        int foughtRank = encounter.EventLocation?.events.Rank ?? encounter.Dungeon?.DungeonRank ?? encounter.SourceCamp?.definition?.rank ??
                            (activities.challenges.ContainsKey(encounter) ? (arena?.tier ?? WonderTier) : 1);
                        if (encounter.SourceWarband != null)
                            foreach (var unit in encounter.SourceWarband.Members) foughtRank = Mathf.Max(foughtRank, unit.rank);
                        var goal=DistrictBattle(encounter);
                        campaign?.Win(goal?.rank??foughtRank);
                        guilds?.Win(encounter,goal?.rank??foughtRank,goal!=null);
                        if(goal!=null) VisitIncident(goal,true);
                        contractBonus=ShortVictory(encounter.SourceWarband,encounter.SourceCamp,goal);
                    }
                    var response=DistrictBattle(encounter);
                    if(response!=null && encounter.Dungeon==null)
                        ResolveResponse(response,encounter,team);
                    else if (encounter.Dungeon != null)
                    {
                        int beforeStage = gold;
                        int cleared=encounter.Dungeon.ClearedStages;
                        encounter.DungeonResult = encounter.Dungeon.ResolveStage(encounter, team.Bag, ref gold, craftBlessing);
                        if(encounter.Dungeon.ClearedStages>cleared) encounter.DungeonResult+=DungeonLoot(encounter.Dungeon);
                        RecordIncome(gold-beforeStage);
                        if (encounter.Dungeon.kind == SiteKind.Abyss)
                        {
                            if (encounter.Dungeon.CurrentStage == null)
                                encounter.DungeonResult += WonderPrize("Abyss", team.Bag, 7);
                            if (visitedSite?.site != encounter.Dungeon) encounter.Dungeon.LeaveDungeon();
                            CheckAbyssEnd(encounter.Dungeon);
                        }
                        if (encounter.resultStatus == BattleStatus.LeftVictory)
                            missionManager?.NotifySiteAction(encounter.Dungeon);
                        encounter.Report?.AddLine(encounter.DungeonResult);
                        notice = encounter.DungeonResult;
                        if(response!=null)
                        {
                            response.done=!response.dungeon.CanProgress;
                            response.until=Mathf.Max(response.until,Today+2);
                        }
                    }
                    else if (activities.challenges.Remove(encounter))
                    {
                        notice = SettleArena(team, encounter);
                        encounter.Report?.AddLine(notice);
                        encounter.LeftWarband?.Dispose();
                        encounter.RightWarband?.Dispose();
                    }
                    else if (encounter.EventLocation != null)
                    {
                        var loc = encounter.EventLocation;
                        bool won = encounter.resultStatus == BattleStatus.LeftVictory;
                        notice = loc.events.Resolve(won, loc.gathering, team.Bag, craftBlessing, encounter, team);
                        encounter.Report?.AddLine(notice);
                        if (!won) team.StopGathering();
                    }
                    else
                    {
                        int gain = encounter.resultStatus == BattleStatus.LeftVictory
                            ? WildReputation(encounter.SourceWarband, encounter.SourceCamp, missionManager?.Accepted) : 0;
                        ResolveCampEncounter(team, encounter);
                        AwardLocalStanding(encounter, gain);
                    }

                    // 合并本场基础材料后统一结算，避免分来源重复发放。
                    var drops = encounter.AwardVictoryDrops(team.Bag, playerLootRandom, team,contractBonus);
                    if (drops != null) notice += "  " + drops;
                    if (encounter.Dungeon != null && visitedSite?.site == encounter.Dungeon)
                        siteNotice = notice;
                    if (encounter.SourceWarband != null)
                        BattleLoot.SettleCity(encounter.SourceWarband, BattleTeam.Right, encounter.Battle,
                            npcLootRandom, RefreshCityMarket);
                    if(response!=null)
                    {
                        response.encounter=null;
                        responseNotice=notice;
                        districtEvents.At(playerTeams.BaseCity)?.Record(Today,"玩家 · "+response.name+
                            (encounter.resultStatus==BattleStatus.LeftVictory?"  胜利":"  未获胜"));
                    }
                    team.encounter = null;
                    if (fealty.loans.Count > 0) SettleReturns();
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
            if (casualty.remaining <= 0) character.MarkDefeated();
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
                notice = $"已击败{source.displayName}。";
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
                var home = encounter.SourceWarband.homeLocation;
                if (GuildHunt.Private(encounter.SourceWarband) && guilds?.Assigned(encounter.SourceWarband)!=true &&
                    !activities.raiders.Contains(encounter.SourceWarband))
                {
                    missionManager?.EndPlayerEngagement(encounter.SourceWarband);
                    return;
                }
                if (home?.camp == null || world.locations.Contains(home)) mapWarbands.Add(encounter.SourceWarband);
                if (encounter.SourceWarband.homeLocation?.building is CityBuilding post &&
                    encounter.SourceWarband.Members.Count > 0) post.garrison = encounter.SourceWarband.Members[0];
                if (encounter.SourceWarband.huntOrigin != null || GuildHunt.Private(encounter.SourceWarband))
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
            CampLootResult loot = campManager.ClearCamp(camp, encounter, currentDay);
            missionManager?.NotifyCampCleared(camp);
            PracticeAction(PracticeEvent.Camp);
            team.campEncounterCooldown = null;
            if (selectedMapWarband == camp.warband) selectedMapWarband = null;
            if (loot == null)
            {
                notice = $"已清除 {camp.definition.displayName}。";
                return;
            }

            EarnGold(loot.gold);
            string chestLabel = "";
            int rank = camp.definition.rank;
            if (camp.isElite || gatheringRandom.NextDouble() * 100 < ArtisanGrowth.ChestChance(rank >= 4 ? 35 : 8, team))
            {
                int roll = gatheringRandom.Next(100);
                int theme = roll < 25 ? 0 : roll < 80 ? 1 : 2;
                var size = camp.isElite ? (gatheringRandom.Next(100) < 5 ? ChestSize.Huge :
                    rank >= 6 ? ChestSize.Large : ChestSize.Medium) : ChestSize.Small;
                var chest = TreasureChest.Create(theme, size, rank, gatheringRandom);
                chestLabel = "，获得" + TreasureChest.Award(team.Bag, chest, craftBlessing);
            }
            notice = $"已清除 {camp.definition.displayName}，获得 {loot.gold} 金币{chestLabel}。";
            encounter.Report?.AddLine(notice);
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
        battleScreen = battleObject.AddComponent<BattleScreen>();
        battleScreen.ShowTutorialExit = Teaching && encounter.EventLocation?.playerOnly == true;
        battleScreen.HeroPortrait = HeroPortrait;
        battleScreen.UnitPortrait = GetUnitPortrait;
        battleScreen.Attach(encounter, () =>
        {
            battleScreen = null;
            battleViewOpen = false;
            if (encounter.Dungeon != null && visitedSite?.site == encounter.Dungeon &&
                !encounter.Dungeon.AttemptActive) CloseSite();
            if (encounter.IsArena && encounter.finished) ReturnToArena(encounter);
        });
    }

    private GameWarband BuildPlayerBattleWarband(PlayerTeam team)
    {
        var warband = new GameWarband($"player_battle_{team.Number}", $"{playerName} · {team.Name}")
        {
            maxCombatFormationCount = team.CombatCapacity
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
        if (selectedPlot is Vector2Int tile)
        {
            // 记录点击在地块中的位置，平移、缩放时跟随地图，移动鼠标时面板保持可点。
            gap = 18f;
            return viewport.position + MapPointToScreen(TileCenter(tile) + plotClickOffset,mapRect);
        }
        Vector2 position;
        if (playerCompanySelected) position = activeTeam.displayPos;
        else if (selectedMapWarband != null)
            position = selectedMapWarband.Mobile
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

        // 普通地块只保留选区。点击实际城市时仍打开可操作的城市面板。
        if (DistrictMode && selectedPlot is Vector2Int tile && selectedLocation?.tile != tile) return;
        string title = playerCompanySelected ? $"{playerName} · {activeTeam.Name}" :
            selectedMapEncounter != null ? $"交战 · 第 {selectedMapEncounter.Round} 回合" :
            selectedMapWarband?.displayName ?? selectedLocation.gathering?.Definition?.displayName ?? selectedLocation.name;
        float preferredWidth = selectedLocation?.IsSettlement == true || selectedMapEncounter != null ||
            selectedLocation?.site?.kind == SiteKind.Caravan ? 366f :
            selectedLocation != null ? 284f : 320f;
        Rect area = Rect.MinMaxRect(viewport.x + 10f, viewport.y + 10f,
            viewport.xMax - 10f, viewport.yMax - 10f);
        // 给左侧队伍入口留出切换空间。
        if (teamShortcutBounds.width > 0f && area.xMax - teamShortcutBounds.xMax >= preferredWidth + 8f)
            area.xMin = teamShortcutBounds.xMax + 8f;
        float width = Mathf.Min(preferredWidth, area.width);
        bool enterHome=DistrictMode && selectedLocation?.IsSettlement==true && IsPlayerAtLocation(selectedLocation);
        float titleWidth=width-(enterHome ? 184f : 84f);
        float titleHeight = Mathf.Max(26f, labelStyle.CalcHeight(new GUIContent(title), titleWidth));
        const float padding = 16f;
        var cityOwner = selectedLocation?.IsSettlement == true ? LocationFaction(selectedLocation) : null;
        string standing = cityOwner == null ? null :
            $"势力声望    {cityOwner.StandingLabel}    {cityOwner.PlayerReputation} / {cityOwner.StandingTarget}";
        float standingHeight = standing == null ? 0f :
            Mathf.Max(22f, smallStyle.CalcHeight(new GUIContent(standing), width - 2f * padding));
        float header = titleHeight + 22f + (standing == null ? 0f : standingHeight + 10f);
        float bodyWidth = width - padding * 2f;
        // 用同一套排版先测量再绘制，只有超出可用高度的内容才启用滚动条。
        List<MapWarband> garrison = selectedLocation?.IsSettlement == true
            ? GetCityGarrisonWarbands(selectedLocation) : null;
        float bodyHeight = LayoutMapInfo(bodyWidth, garrison, false);
        Rect bounds = PlaceMapInfo(area, anchor, gap, width, header + bodyHeight + padding);
        if (DistrictMode || bounds.Overlaps(bottomNavigationHitRect))
        {
            area.yMax = bottomNavigationHitRect.yMin - 6f;
        }
        if (header + bodyHeight + padding > area.height)
        {
            bodyWidth -= DistrictMode ? 26f : 18f;
            bodyHeight = LayoutMapInfo(bodyWidth, garrison, false);
        }

        mapInfoRect = selectedPlot.HasValue
            ? PlacePlotCard(area,anchor,width,header+bodyHeight+padding)
            : PlaceMapInfo(area, anchor, gap, width, header + bodyHeight + padding);
        partySkin.Panel(mapInfoRect);
        GUI.Label(new Rect(mapInfoRect.x + padding, mapInfoRect.y + 10f, titleWidth, titleHeight),
            title, labelStyle);
        if (enterHome && GUI.Button(new Rect(mapInfoRect.xMax-162,mapInfoRect.y+10,92,26),"进入城市",mapInfoButtonStyle))
        {
            OpenCityInterface(selectedLocation);
            return;
        }
        if (Teaching && Destination != null && selectedLocation != Destination && !activeTeam.isMoving &&
            (Step != Lesson.Return || activeTeam.playerGatheringLocation == null))
            Guide(new Rect(mapInfoRect.xMax-64,mapInfoRect.y+10,50,26),"关闭地点信息，继续行军。");
        if (GUI.Button(new Rect(mapInfoRect.xMax - 64f, mapInfoRect.y + 10f, 50f, 26f),
            "关闭", mapInfoButtonStyle))
        {
            ClearMapSelection();
            return;
        }
        if (cityOwner != null)
        {
            GUI.Label(new Rect(mapInfoRect.x + padding, mapInfoRect.y + titleHeight + 12f,
                width - 2f * padding, standingHeight), standing, smallStyle);
            DrawProgressBar(new Rect(mapInfoRect.x + padding, mapInfoRect.y + header - 15f,
                width - 2f * padding, 5f), cityOwner.PlayerReputation / (float)cityOwner.StandingTarget);
        }
        else
        {
            FantasyUITheme.DrawDivider(new Rect(mapInfoRect.x + padding, mapInfoRect.y + header - 10f,
                width - 2f * padding, 8f));
        }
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

        void ItemLine(InventoryItem supply)
        {
            var row = Row(33);
            if (!draw) return;
            DrawGoodsIcon(new Rect(row.x,row.y,32,32),supply);
            GUI.Label(new Rect(row.x+38,row.y,width-38,32),$"{supply.displayName} ×{supply.quantity}",smallStyle);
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
            if (draw && Step == Lesson.Return && text == "停止采集") Guide(row,"已获得第一批资源，停止采集。");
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
                    DrawUnitPortrait(new Rect(x + 3f, row.center.y - 19f, 32f, 38f), unit);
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
            Line($"战斗 {activeTeam.CombatCount}/{activeTeam.CombatCapacity}  ·  英雄 {party.HeroCount}/{activeTeam.HeroCapacity}");
            AddMembers(activeTeam.Units.Members, party.Members);
            Formations("战斗编队");
        }
        else if (selectedMapWarband != null)
        {
            MapWarband warband = selectedMapWarband;
            Line($"{warband.faction?.displayName}  ·  {(warband.isPatrolSquad ? "巡逻队" : warband.isCamp ? "临时营地" : warband.isFieldArmy ? "野战队" : "战队")}");
            if (warband.Mobile)
            {
                string action = patrolGatherers.ContainsValue(warband) ? "正在采集" : warband.pursuit != null ?
                    $"追击 {warband.pursuit.displayName}" : warband.objective != null ?
                    $"前往 {warband.objective.name}" : warband.patrolStepActive ? "行军中" : "待命";
                Line($"{warband.homeLocation.name}  ·  {action}");
            }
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
            if (DistrictMode)
            {
                Line($"{LandIndustry.Description(world,city.tile)}  ({city.tile.x}, {city.tile.y})  ·  城市中心");
                Line(DistrictTerrain(city));
                if (districtEvents.At(city) is CityAgenda board)
                    foreach (var e in board.entries)
                        if (e.kind == DistrictKind.Resource && !e.done && e.Node != null)
                        {
                            var row = Row(26);
                            if (!draw) continue;
                            GUI.DrawTexture(new Rect(row.x-8,row.y-10,46,46), EventPicture(e));
                            GUI.Label(new Rect(row.x+33,row.y+3,width-33,22),
                                $"{e.Node.Definition.rank} 阶 {e.name} · {e.Node.RichnessLabel} · 储量 {e.Node.remainingReserve}",smallStyle);
                        }
            }
            Line(DistrictMode ? DistrictStatus(city) : $"城外建筑名额 {CityBuilding.Used(city)}/{CityBuilding.Limit(city)}");
            if (city.project != null) Line($"{city.project.Title}  ·  {city.project.Status(WorldDays)}");
            if (cityBuildingSystems.TryGetValue(city, out var training) && training.Construction != null)
                Line($"{training.Construction.buildingName}施工中  ·  剩余 {training.FinishDay - WorldDays:0.##} 天");
            Line(DistrictMode ? $"{owner?.StyleLabel}  ·  {DiplomaticStatus(owner)}" : $"{owner?.StyleLabel}  ·  野战队 {FieldCount(city)}/{NpcPolicy.MaxArmies}  ·  {DiplomaticStatus(owner)}");
            Line($"军事传统 {city.militaryTradition}    工匠文化 {city.craftsmanship}    稳定度 {city.stability}");
            Line($"矿产 {city.mineralDiscovery}    生态 {city.ecologyRichness}");
            if (garrison.Count == 1) NpcCapacity(garrison[0]);
            foreach (MapWarband force in garrison) AddMembers(force.Members, force.Characters);
            Formations("驻军");
            if (!DistrictMode && IsPlayerAtLocation(city))
            {
                if (ActionButton("进入城市")) OpenCityInterface(city);
            }
            else if (!DistrictMode) Line("抵达城市后可进入。");
        }
        else if (selectedLocation.construction is CityProject work)
        {
            Line($"{work.city.name}  ·  {work.Status(WorldDays)}");
            Progress(work.Progress(WorldDays));
            Line($"完工后  ·  {BuildingService(work.Plan,work.level)}");
        }
        else if (selectedLocation.building is CityBuilding building)
        {
            Line($"{building.city.name}   ·   {BuildingStatus(building)}");
            Line(BuildingService(building.Plan,building.level));
            if (ActionButton(IsPlayerAtLocation(selectedLocation) ? "访问建筑" : "前往并访问"))
                BeginLocationContextAction(selectedLocation, ContextActionType.EnterLocation);
        }
        else if (selectedLocation.site != null)
        {
            WorldLocation location = selectedLocation;
            AdventureSite site = location.site;
            if (site.kind == SiteKind.Watermill && SiteTime >= site.ReadyAt)
            {
                var row = Row(28);
                if (draw)
                {
                    DrawResource(new Rect(0,row.y,28,28),CoinId);
                    GUI.Label(new Rect(34,row.y,width-34,28),SiteStatus(site),labelStyle);
                }
            }
            else Line(SiteStatus(site), labelStyle);
            Line(site.Description);
            if (site.IsRecruitment) Line($"可招募 {site.AvailableRecruits} 支编队");
            else if (site.kind == SiteKind.Dungeon) Line($"推荐 {site.RecommendedHeroTier} 阶英雄  ·  {site.ClearedStages}/{site.stages.Count} 层  ·  {site.DungeonStatus}");
            else if (site.IsYield)
            {
                if (SiteTime >= site.ReadyAt && site.Reward != null)
                {
                    ItemLine(site.Reward);
                    foreach (var item in site.supplies) ItemLine(item);
                }
                Line($"领取后每 {site.Period} 天补充一次");
            }
            if (site.kind == SiteKind.Caravan)
            {
                var row = Row(30);
                if (draw) DrawCaravanDemand(row,site);
            }
            string visit = site.kind == SiteKind.Dungeon
                ? (CanVisit(location) ? "查看地下城入口" : "前往入口")
                : (CanVisit(location) ? "访问地点" : "前往并访问");
            if (ActionButton(visit))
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
                var resources = Row(32);
                if (draw)
                {
                    float offset = 0;
                    var type = GatheringLocationSystem.ToItemType(def.resourceType);
                    foreach (var item in ItemRegistry.Definitions)
                    {
                        if (item.type != type || item.rank != def.rank || !item.IsConsumableItem) continue;
                        var cell = new Rect(offset,resources.y,32,32);
                        DrawResource(cell,item.id);
                        offset += 34;
                    }
                    GUI.Label(new Rect(offset,resources.y,width-offset,32),
                        $"{def.ResourceLabel}  ·  {def.rank}阶  ·  {state.RichnessLabel}（×{state.QuantityMultiplier}）",smallStyle);
                }
                if (TrackedSite(def)) Line("◆ 可采集追踪图纸所需材料");
                Line($"剩余储量  {state.remainingReserve} / {state.maxReserve}" +
                    (state.Expired ? "  ·  已到期" : $"  ·  剩余 {state.RemainingDays} 天"));
                Progress(state.remainingReserve / (float)Mathf.Max(1, state.maxReserve));
                Line($"开采进度  {state.miningProgress:P0}  ·  每轮 +{state.ProgressPerCycle:P1}");
                Progress(state.miningProgress);
                if (state.occupied)
                {
                    GameCharacter worker = null;
                    foreach (var owner in playerTeams.Teams)
                        if (owner.playerGatheringLocation == location) worker = selectedCraftsman;
                    float seconds = GatherInterval(def, worker);
                    int bonus = ArtisanGrowth.ExtraPercent(worker, def.resourceType);
                    Line($"本轮采集  {state.cycleElapsedSeconds:0.0} / {seconds:0.#} 秒" +
                        (bonus > 0 ? $"  ·  产量 +{bonus}%" : ""));
                    Progress(state.cycleElapsedSeconds / seconds);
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
        return (activeTeam.IsDeployed || activeTeam.IsBase && location == playerTeams.BaseCity) &&
            !HasActivePlayerEncounter() && activeTeam.currentTile == location.tile;
    }

    private void OpenCityInterface(WorldLocation location)
    {
        CraftAudio.Play(Cue.City);
        PrepareCityView(location);
    }

    private void PrepareCityView(WorldLocation location)
    {
        if(activeBuildingIndex == TeamInfoSlot) CloseEquipmentPicker();
        CloseCityTool();
        blueprintUpgradeOpen = false;
        ClearMapSelection();
        contextActionOptions.Clear();
        shopFromShortcut = false;
        visitingBuilding = null;
        constructionTab = 0;
        estateConstruction = false;
        ClearResponseSelection();
        cityInterfaceLocation = location;
        marketPage = 0;
        salesFilter.Reset();
        goodsFilter.Reset();
        openTradeFilter = null;
        selectedTradingGood = null;
        tradingNotice = null;
        tradeBagPage = tradeMenuSide = 0;
        tradeSales.Clear();
        tradeBuys.Clear();
        cityInterfaceOpen = true;
        blacksmithInterfaceOpen = false;
        selectedBlacksmithFunction = -1;
        ResetBlacksmithEnchantSelection();
        blacksmithNotice = null;
        activeBuildingIndex = -1;
    }

    private void CloseCityInterface()
    {
        if(activeBuildingIndex == TeamInfoSlot) CloseEquipmentPicker();
        CloseCityTool();
        blueprintUpgradeOpen = false;
        confirmRetire = false;
        tradeHallOpen = false;
        shopFromShortcut = false;
        visitingBuilding = null;
        cityInterfaceOpen = false;
        shopOverlay = ShopOverlay.None;
        selectedRequest = null;
        blacksmithInterfaceOpen = false;
        selectedBlacksmithFunction = -1;
        blacksmithNotice = null;
        cityInterfaceLocation = null;
        ClearResponseSelection();
        activeBuildingIndex = -1;
    }

    private void DrawCityInterface()
    {
        if (!cityInterfaceOpen || cityInterfaceLocation == null)
        {
            return;
        }

        Rect screenRect = new Rect(0f, 0f, GameUi.Width, GameUi.Height);
        if (visitingBuilding != null)
        {
            DrawBuildingVisit(screenRect, visitingBuilding);
            return;
        }
        DrawTown(screenRect);
    }

    private void DrawBlacksmithInterface()
    {
        Rect panel = new Rect(0f, 0f, GameUi.Width, GameUi.Height);
        if (selectedBlacksmithFunction < 0)
        {
            DrawBlacksmithShop(panel);
            return;
        }

        DrawBlacksmithModalBackdrop();
        PartySkin.Fill(panel,PartySkin.Dark);
        panel.xMin += TownRailWidth;
        DrawBlacksmithOperationInterface(panel,
            (BlacksmithFunction)selectedBlacksmithFunction);
    }

    // 进度弹窗与工艺工作台共用同一组队列。
    private void DrawBlacksmithProgressOverview(Rect rect)
    {
        partySkin.Panel(rect, true);
        GUI.Label(new Rect(rect.x + 16f, rect.y + 12f, rect.width - 32f, 24f),
            "工艺进度", labelStyle);
        GUI.Label(new Rect(rect.x + 16f, rect.y + 36f, rect.width - 32f, 18f),
            "点击执行图标可立即生产。结束回合时，各工艺将自动使用剩余产能。", smallStyle);

        const float gap = 10f;
        float gridTop = rect.y + 62f;
        float gridWidth = rect.width - 32f;
        float cardWidth = Mathf.Max(170f, (gridWidth - gap * 2f) / 3f);
        int rows = Mathf.CeilToInt(BlacksmithFunctionRules.Stations.Length / 3f);
        float cardHeight = Mathf.Max(72f,
            (rect.yMax - gridTop - 14f - gap * (rows - 1)) / rows);
        for (int index = 0; index < BlacksmithFunctionRules.Stations.Length; index++)
        {
            int row = index / 3;
            int column = index % 3;
            Rect card = new Rect(rect.x + 16f + column * (cardWidth + gap),
                gridTop + row * (cardHeight + gap), cardWidth, cardHeight);
            DrawBlacksmithProgressCard(card, BlacksmithFunctionRules.Stations[index]);
        }
    }

    private void DrawBlacksmithProgressCard(Rect rect, BlacksmithFunction function)
    {
        IReadOnlyList<BlacksmithJob> jobs = blacksmithWorkshop.GetQueue(function);
        int jobCount = jobs.Count;

        GUI.DrawTexture(rect, jobCount > 0 ? navigationActiveTexture : panelTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f),
            jobCount > 0 ? accentTexture : navigationDividerTexture);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 8f, rect.width - 20f, 20f),
            BlacksmithFunctionRules.StationTitle(function), labelStyle);
        QueueAction(new Rect(rect.xMax-42,rect.y+4,36,36),function);
        jobCount=jobs.Count;
        CapacityIcon(new Rect(rect.x+10,rect.y+28,21,21));
        GUI.Label(new Rect(rect.x+35,rect.y+30,rect.width-45,18),
            $"{CapacityText(function)}  ·  队列 {jobCount}",smallStyle);
        var area=new Rect(rect.x+7,rect.y+56,rect.width-14,rect.height-65);
        if(jobCount==0) GUI.Label(area,"当前空闲",smallStyle);
        else DrawQueueIcons(area,function,jobs,true);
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
        partySkin.Panel(panel);
        partySkin.Panorama(new Rect(panel.x+12,panel.y+5,panel.width-24,56),.48f,trimHeight:true);
        var station=BlacksmithFunctionRules.Station(function);
        DrawBenchIcon(new Rect(panel.x+22,panel.y+12,42,42),station);
        GUI.Label(new Rect(panel.x+72,panel.y+15,190,34),BlacksmithFunctionRules.StationTitle(station),partySkin.heading);
        int daily=blacksmithWorkshop.DailyCapacity(station);
        float pending=blacksmithWorkshop.WorkRemaining(station);
        var orders=blacksmithWorkshop.GetQueue(station);
        CapacityReadout(new Rect(panel.x+251,panel.y+16,273,32),station);
        float available=blacksmithWorkshop.AvailableCapacity(station);
        string status=orders.Count>0 && orders[0].Progress>=1 ? "满仓 · 等待入库" :
            blacksmithWorkshop.Artisan?.CanWork!=true ? "暂时停产" :
            pending>available ? $"还需 {Mathf.CeilToInt((pending-available)/daily)} 回合" :
            pending>0 ? "本回合可完成" :
            available>0 ? "今日可安排生产" : "今日产能已用完，可排队";
        GUI.Label(new Rect(panel.x+536,panel.y+16,212,32),status,partySkin.section);
        if (station==BlacksmithFunction.Processing && gemPicker!=null)
        {
            if(PageCloseButton(panel)) gemPicker=null;
            else DrawGemPicker(new Rect(panel.x+17,panel.y+66,panel.width-34,panel.height-81));
            return;
        }
        if (!Teaching)
        {
            bool processing=station==BlacksmithFunction.Processing;
            var rack=blacksmithWorkshop.RackFor(station);
            if (partySkin.Button(new Rect(panel.x+755,panel.y+13,Mathf.Min(296,panel.width-880),34),
                forgeToolsOpen ? (station==BlacksmithFunction.Enchanting?"返回魔法与装饰":processing?"返回加工台":salvageOpen?"返回装备回收":"返回锻造配方") : "工具与模块   ·   "+(rack.Main?.Name??"未装配"),true))
            {
                forgeToolsOpen=!forgeToolsOpen;
                forgeSlot=0;
                ForgeTab('主');
                forgeMessage=null;
            }
            if(forgeToolsOpen)
            {
                if(PageCloseButton(panel)) forgeToolsOpen=false;
                else DrawForgeTools(new Rect(panel.x+17,panel.y+66,panel.width-34,panel.height-81),station);
                return;
            }
        }
        if (Teaching && (LessonTab != BlacksmithShortcut || Step is Lesson.List or Lesson.Sell or Lesson.Hammer or Lesson.Counter or Lesson.Processing || function != LessonStation))
            Guide(new Rect(panel.xMax-112,panel.y+12,92,32),"返回铁匠铺大厅。");
        if (Step == Lesson.Polish && function == LessonStation && selectedBlacksmithProcessingOption == EquipmentProcessingOption.Polish)
            Guide(default,"领主赠送了三件装备和辅料。请等待精锻完成。",2);
        if (PageCloseButton(panel))
        {
            selectedBlacksmithFunction = -1;
            return;
        }
        bool tabs=station!=BlacksmithFunction.Forging;
        if(tabs)
        {
            const int count = 4;
            var tabsArea = new Rect(panel.x + 20, panel.y + 64, PartySkin.TabSpan(count), PartySkin.TabHeight);
            DrawStationTabs(tabsArea, station, function);
            function = (BlacksmithFunction)selectedBlacksmithFunction;
            if (!string.IsNullOrEmpty(blacksmithNotice))
                GUI.Label(new Rect(tabsArea.xMax + 18, tabsArea.y, panel.xMax - tabsArea.xMax - 42, tabsArea.height), blacksmithNotice, partySkin.hint);
        }
        float top = tabs ? 72 + PartySkin.TabHeight : 62;
        DrawBlacksmithOperationItems(new Rect(panel.x+17,panel.y+top,panel.width-34,panel.height-top-15),function);
    }

    private static string OptionLabel(EquipmentProcessingOption option)
    {
        return option == EquipmentProcessingOption.None
            ? "制造图纸"
            : EquipmentProcessingRules.Label(option);
    }

    private void DrawStationTabs(Rect area,BlacksmithFunction station,BlacksmithFunction current)
    {
        bool gems=station==BlacksmithFunction.Processing;
        void Tab(int index,BlacksmithFunction operation,EquipmentProcessingOption option,int icon,string label)
        {
            bool design = !gems && index==3;
            bool active=current==operation && selectedBlacksmithProcessingOption==option &&
                (operation!=BlacksmithFunction.Decoration || design==designPage);
            Rect cell = PartySkin.TabCell(area.x, area.y, index);
            if(Step==Lesson.Polish && option==EquipmentProcessingOption.Polish && !active)
                Guide(cell,"选择精锻。");
            bool pressed = partySkin.IconTab(cell, label, active, out var art);
            WorkshopGlyph(art, icon);
            if (pressed) { designPage=design; SelectStationOperation(operation, option); }
        }
        if(gems)
        {
            Tab(0,station,EquipmentProcessingOption.Polish,4,"精锻");
            Tab(1,station,EquipmentProcessingOption.Socket,5,"凹槽升级");
            Tab(2,station,EquipmentProcessingOption.GemCraft,6,"宝石加工");
            Tab(3,BlacksmithFunction.Socketing,EquipmentProcessingOption.None,7,"镶嵌宝石");
        }
        else
        {
            Tab(0,station,EquipmentProcessingOption.Engrave,8,"刻印");
            Tab(1,station,EquipmentProcessingOption.Enchant,9,"附魔");
            Tab(2,BlacksmithFunction.Decoration,EquipmentProcessingOption.None,10,"装饰");
            Tab(3,BlacksmithFunction.Decoration,EquipmentProcessingOption.None,10,"设计");
        }
    }

    private void SelectStationOperation(BlacksmithFunction operation,EquipmentProcessingOption option)
    {
        selectedBlacksmithFunction=(int)operation;
        selectedBlacksmithProcessingOption=option;
        blacksmithOperationScroll=Vector2.zero;
        ResetBlacksmithEnchantSelection();
        blacksmithNotice=null;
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

    /// <summary>当前工艺页是否处于“对成品装备执行操作”模式（加工的精锻/凹槽升级、附魔的刻印）。</summary>
    private bool IsEquipmentProcessingMode(BlacksmithFunction function)
    {
        if (function == BlacksmithFunction.Processing)
        {
            return selectedBlacksmithProcessingOption != EquipmentProcessingOption.GemCraft;
        }
        return IsEngraveMode(function) || IsEnchantMode(function);
    }

    private void DrawGemSocketPanel(Rect rect)
    {
        const BlacksmithFunction station = BlacksmithFunction.Socketing;
        GUI.Label(new Rect(rect.x + 14f, rect.y + 10f, rect.width - 174f, 24f), "镶嵌宝石", labelStyle);
        var gear = GetBlacksmithEquipmentItems();
        var target = gear.Find(i => i.id == gemEquipmentId) ?? (gear.Count > 0 ? gear[0] : null);
        var equipment = target?.equipment;
        gemEquipmentId = target?.id;
        bool ready = blacksmithWorkshop.CanProcessEquipment(station, equipment, inventory, out var reason);
        bool occupied = equipment?.SocketedGem != null;
        string status = !ready ? reason : occupied ? $"{equipment.SocketLabel} · 可拆下宝石" :
            equipment.SocketLevel == 0 ? "请先在加工工位升级宝石凹槽" :
            $"{equipment.DecoratedName} · 可镶嵌一颗 {equipment.SocketLevel} 阶及以下宝石";
        if(ready && (occupied || equipment.SocketLevel>0))
        {
            float cost=occupied ? blacksmithWorkshop.ProcessingDuration(station,equipment,EquipmentProcessingOption.RemoveGem) :
                blacksmithWorkshop.ProcessingDuration(station,equipment);
            CapacityCost(new Rect(rect.x+120,rect.y+10,94,24),cost,smallStyle);
        }
        if(equipment!=null && !occupied && blacksmithWorkshop.ProcessingFor(equipment,EquipmentProcessingOption.None,true).setting)
            status+="    ·    珠宝镶座  三维 +15%";
        GUI.Label(new Rect(rect.x + 14f, rect.y + 38f, rect.width - 128f, 24f), status, smallStyle);
        if (occupied && ready && GUI.Button(new Rect(rect.xMax - 112f, rect.y + 30f, 100f, 30f), "拆下宝石", buttonStyle))
            blacksmithWorkshop.TryRemoveGem(equipment, inventory, out blacksmithNotice);
        float queueHeight = Mathf.Clamp(rect.height * .3f, 130f, 190f);
        Rect list = new Rect(rect.x + 10f, rect.y + 68f, (rect.width - 30f) * .43f,
            rect.height - queueHeight - 88f);
        partySkin.Panel(list, true);
        gemEquipmentScroll = GUI.BeginScrollView(PartySkin.Inset(list, 6), gemEquipmentScroll,
            new Rect(0, 0, list.width - 34f, gear.Count * 48f));
        for (int i = 0; i < gear.Count; i++)
        {
            var item = gear[i];
            var eq = item.equipment;
            Rect row = new Rect(2f, 48f * i, list.width - 38f, 46f);
            GUI.DrawTexture(row, item == target ? navigationActiveTexture : navigationTexture);
            GUI.Label(new Rect(10f, row.y + 2f, row.width - 12f, 21f),
                $"{WorkshopName(eq)} · {eq.rank}阶 · {eq.QualityLabel}", detailLineStyle);
            GUI.Label(new Rect(10f, row.y + 23f, row.width - 12f, 20f),
                eq.SocketLabel, smallStyle);
            if (GUI.Button(row, GUIContent.none, GUIStyle.none)) gemEquipmentId = item.id;
        }
        GUI.EndScrollView();

        list.x = list.xMax + 10f;
        list.xMax = rect.xMax - 10f;
        partySkin.Panel(list, true);
        list = PartySkin.Inset(list, 6);
        var gems = inventory.GetItems().FindAll(i => i.item?.type == ItemType.Gem && i.item.gemAttributes != null);
        if (gems.Count == 0)
            GUI.Label(new Rect(list.x + 8f, list.y + 8f, list.width - 16f, 24f), "暂无成品宝石，可在加工工位合成。", smallStyle);
        float rowWidth = list.width - 34f;
        var skillText = gems.ConvertAll(g => BoundGemSkill.DescribeItem(g.item));
        var heights = skillText.ConvertAll(t => smallStyle.CalcHeight(new GUIContent(t), rowWidth) + 58f);
        float total = 0f;
        foreach (float height in heights) total += height;
        gemChoiceScroll = GUI.BeginScrollView(list, gemChoiceScroll, new Rect(0, 0, list.width - 21f, total));
        float gemTop = 0f;
        for (int i = 0; i < gems.Count; i++)
        {
            var gem = gems[i];
            var stats = gem.item.gemAttributes;
            float y = gemTop;
            gemTop += heights[i];
            GUI.Label(new Rect(8f, y + 46f, rowWidth, heights[i] - 52f), skillText[i], smallStyle);
            GUI.Label(new Rect(8f, y + 4f, list.width - 110f, 21f),
                $"{gem.displayName} · 需{stats.sourceStoneCount}级凹槽", detailLineStyle);
            GUI.Label(new Rect(8f, y + 26f, list.width - 110f, 20f),
                $"质量{stats.quality}  光泽{stats.luster}  花纹{stats.pattern}", smallStyle);
            bool fits = GemCraftingSystem.CanSocketGem(equipment, gem, out _);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && ready && fits;
            if (GUI.Button(new Rect(list.width - 101f, y + 10f, 78f, 32f),
                equipment?.SocketedGem != null ? "已镶嵌" : ready && !fits ? "等级不足" : "镶嵌", buttonStyle))
                blacksmithWorkshop.TryEnqueueGemSocket(equipment, gem, inventory, out blacksmithNotice);
            GUI.enabled = enabled;
        }
        GUI.EndScrollView();
        DrawBlacksmithOperationQueue(new Rect(rect.x + 10f, rect.yMax - queueHeight - 10f, rect.width - 20f, queueHeight), station);
    }

    private void DrawBlacksmithOperationItems(Rect rect, BlacksmithFunction function)
    {
        if (function==BlacksmithFunction.Forging && salvageOpen)
        {
            DrawSalvage(rect);
            return;
        }
        float panelHeight = rect.height;
        if (function == BlacksmithFunction.Decoration && designPage)
            partySkin.Panel(rect);
        else WorkshopFilters(ref rect, function);
        // 附魔＝符文镶嵌，需要“选中装备 + 多选符文”的双列表布局，单独绘制。
        if (IsEnchantMode(function))
        {
            DrawBlacksmithEnchantInterface(rect, function);
            return;
        }
        if (function == BlacksmithFunction.Socketing)
        {
            DrawGemSocketPanel(rect);
            return;
        }
        string processingLabel = OptionLabel(selectedBlacksmithProcessingOption);
        bool gemProcessingMode = function == BlacksmithFunction.Processing &&
            selectedBlacksmithProcessingOption == EquipmentProcessingOption.GemCraft;
        bool equipmentProcessingMode = IsEquipmentProcessingMode(function);
        bool decorationMode = function == BlacksmithFunction.Decoration;
        if (gemProcessingMode)
            GUI.Label(new Rect(rect.x+14,rect.y+4,rect.width-28,23),"可加工宝石图纸    ·    宝石技能须达到图纸位阶",smallStyle);
        else if (function!=BlacksmithFunction.Forging)
        {
            string caption=decorationMode ? (designPage ? "风格设计图收藏" : "可装饰装备") : $"可{processingLabel}装备";
            string tip=decorationMode ? (designPage ?
                $"专精图 {blacksmithWorkshop.MagicFor().Specialty}%  ·  可用 {4+blacksmithWorkshop.MagicFor().ExtraUses}–{8+blacksmithWorkshop.MagicFor().ExtraUses} 次。未解锁风格暂不加成。" :
                "成功覆盖原风格，失败保留原风格。每次使用设计图扣 1 次，悬停装备查看工具加成。") :
                selectedBlacksmithProcessingOption==EquipmentProcessingOption.Polish ?
                blacksmithWorkshop.Artisan?.master==ArtisanMaster.Bruen ? "千锤百炼 · 最高史诗。精良升史诗额外消耗 50% 基础产能和 1 份主辅料。" : "精锻上限为精良。加工技能须达到装备位阶，每升一阶成功率 +2%。" :
                $"{(IsEngraveMode(function) ? "附魔" : "加工")}技能须达到装备位阶。";
            GUI.Label(new Rect(rect.x+14,rect.y+12,rect.width-28,24),caption,labelStyle);
            GUI.Label(new Rect(rect.x+14,rect.y+38,rect.width-28,20),tip,smallStyle);
        }

        float queueHeight = Mathf.Clamp(rect.height * 0.30f, 130f, 190f);
        if (!equipmentProcessingMode && !gemProcessingMode && BlacksmithFunctionRules.SupportsBlueprintCrafting(function))
            queueHeight = Mathf.Clamp(panelHeight - 514f, 88f, queueHeight);
        if (decorationMode)
        {
            DrawBlacksmithDecorationRaceSelector(
                new Rect(rect.x + 10f, rect.y + 62f, 440f, 34f));
            DrawDesignControls(new Rect(rect.x+466,rect.y+62,rect.width-478,34));
        }
        if(gemProcessingMode) queueHeight=Mathf.Clamp(rect.height-447,112,queueHeight);
        float itemTop = rect.y+(decorationMode ? 104f : function==BlacksmithFunction.Forging ? 0f : gemProcessingMode?30f:68f);
        float bottomMargin = 14f;
        Rect itemRect = new Rect(rect.x + 10f, itemTop, rect.width - 20f,
            rect.height - queueHeight - (itemTop - rect.y) - bottomMargin);
        Rect queueRect = new Rect(rect.x + 10f, itemRect.yMax + 12f, rect.width - 20f, queueHeight);
        stylePreview=null;
        var oddsPanel = new Rect(itemRect.xMax-366,itemRect.y,366,itemRect.height);
        if(decorationMode) itemRect.xMax=oddsPanel.x-8;
        if (decorationMode && designPage) DrawDesignLibrary(itemRect);
        else DrawBlacksmithOperationItemList(itemRect, function);
        if(decorationMode) DrawDecorationOdds(oddsPanel);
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
            if (partySkin.Button(buttonRect, DecorationRegistry.RaceLabel(race), false, selected) && !selected)
            {
                selectedBlacksmithDecorationRace = race;
                selectedDesign = null;
                designFilter = 0;
                designScroll = Vector2.zero;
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
        partySkin.Panel(rect, true);
        InventoryItem selectedItem = GetSelectedEnchantEquipment();
        EquipmentItem equipment = selectedItem?.equipment;
        List<GameItem> runes = GetSelectedEnchantRunes();
        var plan=blacksmithWorkshop.MagicFor(equipment);
        int totalMagic = RuneSocketSystem.MagicAfter(equipment,runes,plan);
        var current = equipment?.ActiveResonances;

        GUI.Label(new Rect(rect.x + 12f, rect.y + 6f, 68f, 22f), "附魔", labelStyle);

        float rowTop = rect.y + 32f;
        GUI.Label(new Rect(rect.x + 12f, rowTop, rect.width * 0.5f - 18f, 20f),
            equipment == null
                ? "装备：请在左侧选择一件装备"
                : $"装备：{equipment.DecoratedName}  /  {equipment.rank}阶  /  " +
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
            $"已选 {runes.Count} 枚    附魔后整件耗魔 {totalMagic}", smallStyle);

        bool canEnchant = false;
        string reason = equipment == null ? "请先在左侧选择装备" : "请先在右侧勾选符文";
        if (equipment != null)
        {
            canEnchant = blacksmithWorkshop.CanProcessEquipment(function, equipment, inventory, out reason) &&
                RuneSocketSystem.CanSocketRunes(equipment, runes, out reason,plan);
        }
        GUI.Label(new Rect(rect.x + rect.width * 0.5f, rowTop + 44f, rect.width * 0.5f - 12f, 20f),
            canEnchant ? "可以附魔" : reason, detailLineStyle);

        float buttonWidth = 168f;
        Rect buttonRect = new Rect(rect.xMax - buttonWidth - 12f, rect.yMax - 40f, buttonWidth, 32f);
        GUI.Label(new Rect(rect.x + 12f, rect.yMax - 36f, rect.width - buttonWidth - 40f, 20f),
            equipment==null?"附魔技能须达到装备位阶":
            $"需求 {blacksmithWorkshop.ProcessingDuration(function,equipment,EquipmentProcessingOption.Enchant):0.##} 产能  ·  按当前工具重算整件，悬停共鸣栏查看变化", smallStyle);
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
            if (preview.Contains(Event.current.mousePosition))
            {
                var lines=new List<string>();
                var after=equipment;
                if(canEnchant)
                {
                    after=equipment.Copy();
                    RuneSocketSystem.TrySocketRunesDirect(after,runes,out _,plan);
                    lines.Add($"附魔工具   {equipment.runeTools?.main.ToString()??"无"} → {plan.main}");
                    lines.Add("英雄穿戴属性变化   "+after.HeroStats.CompareToGear(equipment.HeroStats));
                }
                int special=levels.FindAll(l=>l.Special).Count;
                foreach(var level in levels)
                {
                    int bonus=after.runeTools?.ResonanceBoost(level,levels.Count,special)??0;
                    lines.Add($"{level.DisplayText}    工具 {bonus:+0;-0;0}%");
                }
                if(lines.Count==0) lines.Add("尚未激活共鸣");
                var text = new GUIContent(string.Join("\n",lines));
                float width = Mathf.Min(rect.width - 24f, smallStyle.CalcSize(text).x + 30f);
                float height = smallStyle.CalcHeight(text, width - 20f) + 20f;
                Rect panel = new Rect(rect.x + 12f, preview.yMax, width, height);
                partySkin.Panel(panel, true);
                GUI.Label(new Rect(panel.x + 10f, panel.y + 10f, width - 20f, height - 20f), text, smallStyle);
            }
        }
    }

    private void DrawBlacksmithEnchantEquipmentList(Rect rect)
    {
        partySkin.Panel(rect, true);
        List<InventoryItem> equipment = GetBlacksmithEquipmentItems();
        int usable = 0;
        foreach (InventoryItem item in equipment)
        {
            if (item?.equipment != null &&
                item.equipment.runeSlotUsed < item.equipment.runeSlotCount &&
                blacksmithWorkshop.CanProcessEquipment(BlacksmithFunction.Enchanting, item.equipment, inventory, out _)) usable++;
        }
        GUI.Label(new Rect(rect.x + 10f, rect.y + 6f, rect.width - 20f, 22f),
            $"仓库及驻地英雄（可附魔 {usable}/{equipment.Count}）", labelStyle);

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
                $"{WorkshopName(gear)}  /  {gear.rank}阶  /  {gear.QualityLabel}", detailLineStyle);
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
        partySkin.Panel(rect, true);
        List<InventoryItem> runes = GetBlacksmithRuneItems();
        List<GameItem> selected = GetSelectedEnchantRunes();
        GUI.Label(new Rect(rect.x + 10f, rect.y + 6f, rect.width - 20f, 22f),
            $"背包符文（可多选）  已选 {selected.Count}/{runes.Count}", labelStyle);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 28f, rect.width - 20f, 18f),
            $"已选原始魔力 {TotalRuneMagic(selected)}（折扣见汇总）", smallStyle);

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
        if (blueprintMode)
        {
            CraftFilters(gemBlueprintMode,blueprints,gemBlueprints);
            RefreshRecipeStock();
        }
        partySkin.Panel(rect, true);
        if (visitorRecipe!=null && selectedBlacksmithFunction==(int)function)
        {
            var preferred=blueprints.Find(x=>x.id==visitorRecipe);
            if(preferred!=null) { blueprints.Remove(preferred); blueprints.Insert(0,preferred); }
        }
        int itemCount = blueprintMode
            ? (gemBlueprintMode ? gemBlueprints.Count : blueprints.Count)
            : equipmentItems.Count;

        const float gap = 10f;
        float minCardWidth = blueprintMode ? 242f : 230f;
        float equipmentCardHeight = equipmentProcessingMode
            ? selectedBlacksmithProcessingOption == EquipmentProcessingOption.Polish ? 244f : 222f
            : function == BlacksmithFunction.Decoration ? 196f : 142f;
        Rect viewport = new Rect(rect.x + 4f, rect.y + 4f, rect.width - 8f, rect.height - 8f);
        float availableWidth = Mathf.Max(minCardWidth, viewport.width - 18f);
        int columns = Mathf.Max(1, Mathf.FloorToInt((availableWidth + gap) /
            (minCardWidth + gap)));
        float cardWidth = (availableWidth - gap * (columns - 1)) / columns;
        // 给图纸接近正方形的展示空间，优先保留一张完整配方卡。
        float rowLimit = Mathf.Clamp(viewport.height-20,330f,412f+RecipeCaptionHeight);
        float blueprintCardHeight = Mathf.Clamp(cardWidth*.90f+152f+RecipeCaptionHeight,330f,rowLimit);
        if (rowLimit - blueprintCardHeight < 2*gap) blueprintCardHeight = rowLimit;
        float rimSpace=blueprintMode && !gemBlueprintMode ? RecipeRingPadding : 0;
        float cardHeight = blueprintMode ? blueprintCardHeight + 2*rimSpace : equipmentCardHeight;
        int rows = Mathf.Max(1, Mathf.CeilToInt(itemCount / (float)columns));
        float contentHeight = itemCount == 0 ? viewport.height - 8f :
            2*(10f-rimSpace) + rows * cardHeight + Mathf.Max(0, rows - 1) * gap;
        Rect content = new Rect(0f, 0f, availableWidth, Mathf.Max(viewport.height - 8f, contentHeight));
        if (Teaching && function == LessonStation && (Recipe != null || Step == Lesson.Polish && equipmentProcessingMode))
        {
            int target = blueprintMode ? blueprints.FindIndex(d => d.id == Recipe) :
                equipmentItems.FindIndex(i => Kit(i.equipment) && i.equipment.processingPoints > 0);
            if (target >= 0)
            {
                float top = (target / columns) * (cardHeight + gap);
                blacksmithOperationScroll.y = blueprintMode && inspectedRecipe != Step ? top :
                    Mathf.Max(0,top + cardHeight + 18 - viewport.height);
            }
        }
        bool pointerInList=GUI.enabled && viewport.Contains(Event.current.mousePosition);
        blacksmithOperationScroll = GUI.BeginScrollView(viewport, blacksmithOperationScroll, content);

        if (itemCount == 0)
        {
            GUI.Label(new Rect(14f, 18f, content.width - 28f, 24f),
                blueprintMode && !gemBlueprintMode && TaskFilterActive ? "没有符合任务需求的已解锁图纸。点击上方委托图标取消筛选。" :
                blueprintMode ? "当前筛选下暂无图纸。可取消筛选，或从商人、宝箱、行会获取图纸。" :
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
                        definition, inventory, out int craftableCount, out string reason, out _);
                    DrawBlacksmithGemBlueprintCard(card, definition, canEnqueue,
                        craftableCount, reason, pointerInList);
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
                        10f - rimSpace + row * (cardHeight + gap), cardWidth, cardHeight);
                    int qualityMask = GetBlacksmithMaterialQualityMask(definition.id);
                    bool canEnqueue = blacksmithWorkshop.CanEnqueueBlueprint(
                        function, definition, inventory, qualityMask,
                        out int craftableCount, out string reason);
                    DrawBlacksmithBlueprintCard(card, definition, canEnqueue,
                        craftableCount, reason, function, qualityMask, pointerInList);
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
                bool canUse = blacksmithWorkshop.CanProcessEquipment(function, item.equipment, inventory, out var reason);
                if (canUse && function == BlacksmithFunction.Processing &&
                    selectedBlacksmithProcessingOption == EquipmentProcessingOption.Polish)
                    canUse = EquipmentRefinementRules.HasRequiredSupplies(item.equipment, inventory, out reason);
                if(function==BlacksmithFunction.Decoration && pointerInList && card.Contains(Event.current.mousePosition))
                    stylePreview=item.equipment;
                DrawBlacksmithEquipmentCard(card, item, canUse, function, reason);
            }
        }
        GUI.EndScrollView();
    }

    private void DrawBlacksmithGemBlueprintCard(Rect card, GemDefinition definition,
        bool canEnqueue, int craftableCount, string reason, bool pointerInList)
    {
        var picture=WorkshopPicture(card);
        bool hovered=pointerInList && card.Contains(Event.current.mousePosition);
        bool onImage=hovered && picture.Contains(Event.current.mousePosition);
        partySkin.Tile(picture,false,onImage,canEnqueue);
        var duration = blacksmithWorkshop.GetGemBlueprintDurationSeconds(definition, inventory);
        if (onImage)
        {
            craftTip=$"{definition.displayName} · {definition.RequiredSocketLevel}级凹槽   {FormatCraftDuration(duration)}\n"+
                $"从原石起共 {definition.totalOperations} 次 · 基础 {FormatCraftDuration(definition.totalSeconds)}\n"+
                GemPreview(definition,null)+"\n"+definition.ability.Describe()+(canEnqueue?"":"\n"+reason);
        }
        DrawPlanArt(PartySkin.Inset(picture,6),GetItemIcon(definition.id),definition.id,picture);
        RecipeMarks(picture,definition.id);
        RecipeCaption(picture,definition.displayName,definition.id,
            BlueprintProficiencyTracker.GetGemMasteryPointTarget(definition),pointerInList);
        RecipeAmounts(card,definition.id,canEnqueue ? craftableCount : 0,hovered);
        var parts=new List<(string,string,int,int)>();
        foreach(var part in definition.materialRequirements)
            parts.Add((part.definitionId,part.label,inventory.GetQuantity(part.definitionId),part.amount));
        MaterialRow(new Rect(card.x+5,card.yMax-106,card.width-10,38),parts,duration,hovered);
        if(partySkin.Button(new Rect(card.x+12,card.yMax-63,card.width-24,24),"选料 · "+gemPick)) OpenGemPicker(definition);
        int quantity = DrawBatchButtons(new Rect(card.x+12,card.yMax-36,card.width-24,28),
            "+1", canEnqueue, craftableCount);
        if (quantity > 0)
            blacksmithWorkshop.TryEnqueueGemBlueprint(definition, inventory, out blacksmithNotice, quantity,gemPick);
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
        if (selectedBlacksmithProcessingOption == EquipmentProcessingOption.Socket)
            return equipment.SocketLevel < EquipmentProcessingRules.MaxSocketLevel;
        return selectedBlacksmithProcessingOption != EquipmentProcessingOption.Polish ||
            equipment.quality < EquipmentProcessingRules.LimitFor(blacksmithWorkshop.Artisan);
    }

    private void DrawBlacksmithBlueprintCard(Rect card, EquipmentDefinition definition,
        bool canEnqueue, int craftableCount, string reason, BlacksmithFunction function,
        int qualityMask,bool pointerInList)
    {
        var picture=GearPicture(WorkshopPicture(card));
        bool hovered=pointerInList && card.Contains(Event.current.mousePosition);
        bool onImage=hovered && picture.Contains(Event.current.mousePosition);
        partySkin.Tile(picture,false,onImage,canEnqueue);
        bool high=blacksmithPreferHighQualityMaterials.Contains(definition.id);
        var seconds=blacksmithWorkshop.GetBlueprintDurationSeconds(function,definition,inventory,qualityMask,high);
        if (onImage)
        {
            if(Event.current.type==EventType.MouseDown && Event.current.button==1)
            {
                OpenBlueprintUpgradePanel(definition,true);
                Event.current.Use();
            }
            var traits = blacksmithWorkshop.BlueprintProficiency.GetUpgrades(definition.id).traits;
            craftTip=$"{definition.displayName} · {definition.TypeLabel} · {definition.rank}阶 · {traits.Levels}\n"+
                $"消耗 {FormatCraftDuration(seconds)}   制造经验 +{ArtisanGrowth.CraftExperience(definition.rank,blacksmithWorkshop.Artisan,traits)}\n"+
                GetDefinitionMaterialSummary(definition,qualityMask)+ForgeDetails(function,definition,qualityMask,high);
            if (traits.Count > 0) craftTip += "\n" + BlueprintTraits.Describe(traits.first, traits.firstLevel, true,traits.armyMaster);
            if (traits.Count > 1) craftTip += "\n" + BlueprintTraits.Describe(traits.second, traits.secondLevel, true,traits.armyMaster);
            if (traits.Count > 2) craftTip += "\n" + BlueprintTraits.Describe(traits.third, traits.thirdLevel, true,traits.armyMaster);
            var skills=blacksmithWorkshop.StationSkills(function);
            foreach(var req in definition.craftRequirements)
                if(!req.isTool) craftTip+=$"\n{req.displayName}  {skills?.GetSkillLevel(req.id,SkillType.Production)??0}/{req.level}";
            if(!canEnqueue) craftTip+="\n"+reason;
            craftTip+="\n右键打开图纸升级";
        }
        DrawGearPicture(picture,definition);
        RecipeMarks(picture,definition.id);
        RecipeCaption(picture,definition.displayName,definition.id,
            EquipmentCraftQualityRules.GetMasteryPointTarget(definition),pointerInList);
        RecipeAmounts(card,definition.id,canEnqueue ? craftableCount : 0,hovered);
        var recipeHeader=picture;
        recipeHeader.yMin+=36;
        if (Recipe==definition.id && inspectedRecipe!=Step) Guide(recipeHeader,RecipeHint(definition.displayName),9);
        if (GUI.Button(recipeHeader,GUIContent.none,GUIStyle.none))
        {
            if (Recipe == definition.id) inspectedRecipe = Step;
            GUI.ScrollTo(new Rect(card.x,card.yMax-46,card.width,46));
        }
        var parts=new List<(string,string,int,int)>();
        var options=blacksmithWorkshop.OptionsFor(definition.id);
        var upgrades=blacksmithWorkshop.BlueprintProficiency.GetUpgrades(definition.id);
        foreach (var part in definition.materialRequirements)
            parts.Add((part.id,part.displayName,inventory.GetConsumableQuantity(part.id,qualityMask),
                options.RequiredAmount(upgrades,part.amount)));
        MaterialRow(new Rect(card.x+6,card.yMax-114,card.width-12,38),parts,seconds,hovered);
        CraftIcons(new Rect(card.x+6,card.yMax-72,card.width-12,26),definition.id,qualityMask);
        var button=new Rect(card.x+12,card.yMax-36,card.width-24,28);
        GuideCraft(BatchCell(button,0),definition);

        int quantity=DrawBatchButtons(button,"+1",canEnqueue,craftableCount);
        if(quantity>0) blacksmithWorkshop.TryEnqueueBlueprint(function,definition,inventory,qualityMask,
            blacksmithPreferHighQualityMaterials.Contains(definition.id),out blacksmithNotice,quantity);
    }

    private void DrawBlacksmithEquipmentCard(Rect card, InventoryItem item, bool canUse,
        BlacksmithFunction function, string unavailableReason)
    {
        EquipmentItem equipment = item.equipment;
        partySkin.Tile(card, false, card.Contains(Event.current.mousePosition), canUse);
        inventory.DrawEquipmentSlot(partySkin, new Rect(card.x + 10f, card.y + 10f, 64f, 64f), equipment);
        GUI.Label(new Rect(card.x + 82f, card.y + 10f, card.width - 92f, 22f),
            WorkshopName(equipment), labelStyle);
        GUI.Label(new Rect(card.x + 82f, card.y + 36f, card.width - 92f, 20f),
            $"{equipment.category}  /  {equipment.rank}阶 {equipment.QualityLabel}", smallStyle);
        bool equipmentProcessingMode = IsEquipmentProcessingMode(function);
        GUI.Label(new Rect(card.x + 10f, card.y + 82f, card.width - 20f, 20f),
            equipmentProcessingMode
                ? $"强化{equipment.processingPoints}  魔力{equipment.magicValue}/{equipment.magicCapacity}  " +
                  $"宝石槽{equipment.SocketLevel}级  " +
                  $"符文槽{equipment.runeSlotUsed}/{equipment.runeSlotCount}"
                : function == BlacksmithFunction.Decoration
                    ? $"装饰点 {equipment.decorationPoints}    风格 {equipment.DecorationStyleLabel}"
                    : $"数量：{item.quantity}", smallStyle);
        if (equipmentProcessingMode)
        {
            float processingDuration = blacksmithWorkshop.GetProcessingDurationSeconds(
                equipment, inventory, selectedBlacksmithProcessingOption);
            CapacityCost(new Rect(card.x+10,card.y+103,85,21),processingDuration,smallStyle);
            if (selectedBlacksmithProcessingOption == EquipmentProcessingOption.Enchant)
            {
                List<GameItem> pending = GetSelectedEnchantRunes();
                GUI.Label(new Rect(card.x + 10f, card.y + 126f, card.width - 20f, 18f),
                    pending.Count == 0
                        ? "待镶嵌：尚未勾选符文"
                        : $"待镶嵌 {pending.Count} 枚  魔力合计 {TotalRuneMagic(pending)}",
                    smallStyle);
            }
            if(IsEngraveMode(function))
            {
                var plan=blacksmithWorkshop.MagicFor(equipment);
                GUI.Label(new Rect(card.x+10,card.y+128,card.width-20,22),
                    (equipment.processMarks&ProcessMark.Engraved)==0?"首次刻印  ·  "+plan.main:"刻印  ·  "+plan.main,smallStyle);
                if(card.Contains(Event.current.mousePosition)) craftTip=plan.Tooltip()+"\n魔力上限 20  ·  符文槽上限 7";
            }
            int chance=0;
            if(function==BlacksmithFunction.Processing)
            {
                var plan=blacksmithWorkshop.ProcessingFor(equipment,selectedBlacksmithProcessingOption);
                bool polish=selectedBlacksmithProcessingOption==EquipmentProcessingOption.Polish;
                chance=plan.Chance(blacksmithWorkshop.NextWorker(function),equipment,polish,polish && GuaranteedPolish(equipment));
                if(card.Contains(Event.current.mousePosition) && GUI.enabled)
                    craftTip=$"{equipment.displayName} · {plan.main}\n成功率 {chance}%    成功后额外升一级 {plan.extra}%"+
                    $"\n加工点剩余 {equipment.processingPoints}    成功保点 {plan.keepSuccess}%    失败保点 {plan.keepFailure}%"+
                    (polish?$"\n整单辅料免耗 {plan.free}%":"")+
                    (plan.restore>0?$"\n首次耗尽恢复 {plan.restore} 加工点":"")+
                    (plan.steel && (equipment.processMarks&ProcessMark.Steel)==0?"\n精锻成功后基础属性 +5%":"")+
                    (plan.needle && equipment.SocketLevel<3?"\n星纹刻针 · 跨至 3 级时触发":"")+
                    (plan.royal?"\n王者印玺 · 升至 5 级后基础属性、宝石三维 +10%":"");
            }
            if (selectedBlacksmithProcessingOption == EquipmentProcessingOption.Socket)
                GUI.Label(new Rect(card.x + 10f, card.y + 124f, card.width - 20f, 50f),
                    $"宝石凹槽 {equipment.SocketLevel} → {equipment.SocketLevel + 1}级 · 仅镶一颗\n" +
                    $"成功率 {chance}% · 加工点 {equipment.processingPoints}", smallStyle);
            if (selectedBlacksmithProcessingOption == EquipmentProcessingOption.Polish)
            {
                string requirements = EquipmentRefinementRules
                    .FormatRequirements(equipment, inventory).Replace("，", "\n");
                string target = EquipmentQualityRules.Label((EquipmentQuality)((int)equipment.quality + 1));
                GUI.Label(new Rect(card.x + 10f, card.y + 124f, card.width - 20f, 20f),
                    $"升至{target} {chance}% · 加工点 {equipment.processingPoints}", smallStyle);
                GUI.Label(new Rect(card.x + 10f, card.y + 146f, card.width - 20f, 40f),
                    $"精锻消耗：{requirements}",
                    smallStyle);
            }
            if (!canUse)
            {
                GUI.Label(new Rect(card.x + 10f, card.yMax - 45f, card.width - 122f, 40f),
                    unavailableReason, smallStyle);
            }

            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && canUse;
            if (GuaranteedPolish(equipment) && selectedBlacksmithProcessingOption == EquipmentProcessingOption.Polish)
                Guide(new Rect(card.xMax-108,card.yMax-38,98,30),$"精锻领主赠送的{equipment.displayName}（已完成 {LessonState.count}/3，成功率 100%）。");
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
            float seconds = blacksmithWorkshop.ProcessingDuration(function, equipment);
            CapacityCost(new Rect(card.x+10,card.y+104,78,20),seconds,smallStyle);
            GUI.Label(new Rect(card.x+88,card.y+104,card.width-94,20),
                $"{DecorationRegistry.RaceLabel(selectedBlacksmithDecorationRace)} · 最高 {blacksmithWorkshop.Ingenuity+1} 阶",smallStyle);
            GUI.Label(new Rect(card.x+10,card.y+126,card.width-20,22),
                $"消耗 1 装饰点、{blacksmithWorkshop.StyleCost(equipment,selectedDesign)} 装饰值", smallStyle);
            if (!canUse)
            {
                GUI.Label(new Rect(card.x + 10f, card.yMax - 42f, card.width - 20f, 36f),
                    unavailableReason, smallStyle);
            }
            else if (GUI.Button(new Rect(card.xMax - 98f, card.yMax - 38f, 88f, 30f),
                "进行装饰", buttonStyle))
            {
                blacksmithWorkshop.TryEnqueueDecoration(equipment, inventory,
                    selectedBlacksmithDecorationRace, out blacksmithNotice, selectedDesign);
                if (selectedDesign?.uses == 0) selectedDesign = null;
            }
            if(stylePreview==equipment)
            {
                var plan=blacksmithWorkshop.MagicFor(equipment);
                craftTip=$"{plan.main} · 材料免耗 {plan.FreeMaterials}%   成功时套装属性 +{plan.StyleBonus}%"+
                    $"\n基础保点 {plan.KeepStyle(false,false)}%  ·  失败保点 {plan.KeepStyle(true,selectedDesign!=null)}%"+
                    (selectedDesign==null?"":$"\n装饰成功但未中图中风格保点 {plan.KeepStyle(false,true)}%")+
                    (plan.RefundFirst(equipment,ProcessMark.Decorated)?"\n首次装饰另有50%返还已扣点数":"");
            }
            return;
        }
        if (!canUse)
        {
            GUI.Label(new Rect(card.x + 10f, card.yMax - 42f, card.width - 20f, 36f),
                unavailableReason, smallStyle);
        }
        else if (GUI.Button(new Rect(card.xMax - 98f, card.yMax - 38f, 88f, 30f),
            "加入队列", buttonStyle))
        {
            blacksmithWorkshop.TryEnqueue(function, equipment, inventory, out blacksmithNotice);
        }
    }

    private void DrawBlacksmithOperationQueue(Rect rect, BlacksmithFunction function)
    {
        var jobs=blacksmithWorkshop.GetQueue(function);
        partySkin.Panel(rect,true);
        partySkin.Panorama(PartySkin.Inset(rect,3),jobs.Count==0 ? .86f : .4f);
        QueueAction(new Rect(rect.xMax-50,rect.y+4,40,40),BlacksmithFunctionRules.Station(function));
        GUI.Label(new Rect(rect.x+15,rect.y+9,rect.width-72,24),"工艺队列",partySkin.section);
        if(jobs.Count==0)
        {
            GUI.Label(new Rect(rect.x+15,rect.y+38,rect.width-30,24),"暂无安排",partySkin.hint);
            return;
        }
        DrawQueueIcons(new Rect(rect.x+9,rect.y+38,rect.width-18,rect.height-43),function,jobs,false);
    }

    private readonly List<GameCharacter> blacksmithCandidates = new();

    private static void DrawBlacksmithModalBackdrop()
    {
        // 保留铁匠铺总览的轮廓，只压暗背景，突出当前弹窗。
        Rect screenRect = new Rect(0f, 0f, GameUi.Width, GameUi.Height);
        GUI.color = new Color(0f, 0f, 0f, 0.58f);
        GUI.DrawTexture(screenRect, Texture2D.whiteTexture);
        GUI.color = Color.white;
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
            string color = available < amount ? "#FF9C80" : "#98E5C6";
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

    private static Color MaterialQualityColor(ItemQuality quality)
    {
        return quality switch
        {
            ItemQuality.Normal => new Color(0.72f, 0.75f, 0.74f),
            ItemQuality.Fine => new Color(0.30f, 0.72f, 0.38f),
            ItemQuality.Perfect => new Color(0.96f, 0.73f, 0.20f),
            _ => Color.white
        };
    }

    private static string FormatCraftDuration(float cost)
    {
        return $"{Mathf.Max(0,cost):0.##} 产能";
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

    private IEnumerable<(GameCharacter hero, UnitEquipmentSlot slot)> WornAtBase()
    {
        if (playerTeams?.BaseCity == null) yield break;
        foreach (var team in playerTeams.Teams)
            if ((team.IsBase || playerTeams.AtBase(team)) && team.encounter == null)
                foreach (var hero in team.Characters.Members)
                    if (hero.Role == CharacterRole.Hero)
                        foreach (var slot in hero.equipmentSlots)
                            if (slot?.equippedItem is { isBroken:false, isLocked:false }) yield return (hero,slot);
    }

    private (GameCharacter hero, UnitEquipmentSlot slot) FindWorn(EquipmentItem equipment)
    {
        foreach (var pair in WornAtBase())
            if (pair.slot.equippedItem == equipment) return pair;
        return default;
    }

    private string WorkshopName(EquipmentItem gear) => FindWorn(gear).hero is GameCharacter hero ?
        $"[{hero.displayName}] {gear.DecoratedName}" : gear.DecoratedName;

    private List<InventoryItem> GetBlacksmithEquipmentItems()
    {
        var result = new List<InventoryItem>();
        if (inventory == null) return result;
        foreach (InventoryItem item in inventory.GetItems())
        {
            if (item?.equipment != null && item.quantity > 0) result.Add(item);
        }
        foreach (var pair in WornAtBase()) result.Add(pair.slot.equippedItem.ToInventoryItem());
        if(workshopCategory!=null) result.RemoveAll(item=>item.equipment.category!=workshopCategory);
        return result;
    }

    private void DrawBuildingDetail(Rect rect)
    {
        if (activeBuildingIndex == AdventurePage) { DrawDistrictAdventure(rect); return; }
        if (activeBuildingIndex == EstatePage) { DrawHoldings(rect); return; }
        partySkin.Panel(rect, true);
        if (activeBuildingIndex == TeamInfoSlot) { DrawCityRoster(rect); return; }
        if (activeBuildingIndex == CityInfoSlot) { DrawCityRegister(rect); return; }
        if (activeBuildingIndex < 0 || activeBuildingIndex >= BuildingNames.Length)
        {
            GUI.Label(new Rect(rect.x + 20f, rect.y + 20f, rect.width - 40f, 40f),
                "选择一个建筑查看详情。", labelStyle);
            return;
        }

        if (activeBuildingIndex == 2 && DrawFealtyHall(rect)) return;
        if (activeBuildingIndex == 4)
        {
            DrawTradingPanel(rect);
            return;
        }

        if (activeBuildingIndex == 0)
        {
            activeBuildingIndex = -1;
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
            rect.yMin-=87;
            DrawConstructionPanel(rect);
            return;
        }

        if (activeBuildingIndex == 3)
        {
            DrawRecruitmentPanel(rect);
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
        GUI.Label(new Rect(rect.x+20,rect.yMax-38,rect.width-40,24),
            $"委托 {LocalCityStrength(city)} 阶    ·    每 2–3 天刷新    ·    可接取 {availableMissions.Count}    ·    进行中 {acceptedMissions.Count}" +
            $"    ·    {LocationFaction(city)?.StandingText}    ·    任务经验 {missionExperience}", smallStyle);

        float listTop = rect.y + (Teaching || LocationFaction(city)==null ? 16 : 56);
        rect.yMax-=27;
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
        partySkin.Panel(rect);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 8f, rect.width - 20f, 20f), "领主大厅任务", labelStyle);
        float viewportTop = rect.y + 34f;
        Rect viewport = new Rect(rect.x + 8f, viewportTop, rect.width - 16f, rect.height - 42f);
        int count = availableMissions.Count + acceptedMissions.Count;
        float rowHeight = 86f;
        Rect content = new Rect(0f, 0f, viewport.width - 16f, Mathf.Max(viewport.height, count * rowHeight));
        missionListScroll = GUI.BeginScrollView(viewport, missionListScroll, content);
        float top = 0f;
        foreach (MissionInstance mission in acceptedMissions)
        {
            DrawMissionListRow(new Rect(0f, top, content.width, rowHeight - 6f), mission);
            top += rowHeight;
        }
        foreach (MissionInstance mission in availableMissions)
        {
            DrawMissionListRow(new Rect(0f, top, content.width, rowHeight - 6f), mission);
            top += rowHeight;
        }
        GUI.EndScrollView();
    }

    private void DrawMissionListRow(Rect row, MissionInstance mission)
    {
        if (mission == null) return;
        if (Building == 2 && mission == lessonOrder && selectedMission != mission) Guide(row,"选择领主委托「" + mission.title + "」。");
        if (MissionEntry(row,mission,selectedMission==mission))
        {
            selectedMission = mission;
            missionNotice = null;
        }
    }

    private void DrawMissionDetail(Rect rect)
    {
        partySkin.Panel(rect, true);
        MissionInstance mission = selectedMission;
        if (mission == null || mission.publisher != cityInterfaceLocation)
        {
            GUI.Label(new Rect(rect.x + 14f, rect.y + 14f, rect.width - 28f, 40f),
                missionNotice ?? "选择一项任务查看详情。", smallStyle);
            return;
        }

        float buttonTop=rect.yMax-(mission.IsAccepted && mission!=lessonOrder ? 132f : 86f);
        DrawMissionBook(new Rect(rect.x+14,rect.y+10,rect.width-24,
            Mathf.Max(1,buttonTop-rect.y-20)),mission,true);
        bool acceptedMission = missionManager.IsAccepted(mission);
        if (mission.IsDistrict && acceptedMission && !mission.IsComplete && CommissionTarget(mission) is DistrictIncident goal &&
            partySkin.Button(new Rect(rect.x + 14f, buttonTop, 190, 38), "前往领地事件", true))
        {
            ClearResponseSelection(goal);
            activeBuildingIndex = AdventurePage;
            return;
        }
        if (mission.state == MissionState.Available)
        {
            if (mission == lessonOrder) Guide(new Rect(rect.x+14,buttonTop,150,38),
                "领主：边境随时可能开战，请为民兵打造一把铁剑。我先拨给你 3000 金币、八种材料各 100 份和铁剑图纸。",9);
            if (GUI.Button(new Rect(rect.x + 14f, buttonTop, 150f, 38f), "接受任务", buttonStyle))
            {
                missionNotice = AcceptHallMission(mission)
                    ? "已接受任务。"
                    : "任务栏已满：最多同时持有8项任务，同一城市最多4项。";
            }
        }
        else if (acceptedMission)
        {
            if (mission.IsDelivery)
            {
                if (mission == lessonOrder && Step is Lesson.DeliverSwords or Lesson.DeliverBows)
                {
                    if (missionManager.CanSettle(mission))
                        Guide(new Rect(rect.x+204,buttonTop,116,38), Step == Lesson.DeliverSwords && FirstOrderTraining > 0
                            ? $"领取订单报酬，初始工匠额外获得 {FirstOrderRewardXP} 点经验。" : "领取领主的订单报酬。",9);
                    else Guide(new Rect(rect.x+14,buttonTop,180,38),$"打开背包，选择亲手制作的{mission.targetName}。",9);
                }
                if (mission.submittedQuantity < mission.requestedQuantity && GUI.Button(new Rect(rect.x + 14f, buttonTop, 180f, 38f),
                    "选择交付装备", buttonStyle))
                    OpenDelivery(mission);
            }

            if (missionManager.CanSettle(mission) &&
                GUI.Button(new Rect(rect.x + 204f, buttonTop, 116f, 38f), "领取奖励", buttonStyle))
            {
                if (missionManager.TrySettle(mission, out MissionReward reward, out string message))
                {
                    campaign?.Deliver(mission.rank, mission.CompletionRatio);
                    GrantMissionReward(reward, mission);
                    SettleLessonOrder(mission);
                    missionNotice = $"任务完成，获得：{reward.Summary()}";
                    selectedMission = null;
                }
                else missionNotice = message;
            }

            if (mission != lessonOrder && GUI.Button(new Rect(rect.x + 14f, buttonTop + 46f, 116f, 34f), "放弃任务", buttonStyle))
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

    private void GrantMissionReward(MissionReward reward, MissionInstance mission)
    {
        if (reward == null) return;
        if (mission.commission!=null) { ClaimLordOrder(mission); return; }
        EarnGold(Mathf.Max(0, reward.gold));
        var owner = LocationFaction(mission.publisher);
        owner?.GainReputation(reward.reputation);
        UpdateGuilds();
        if (guilds?.Lord(owner) is GuildOffice office && owner.ActiveCity)
        {
            int grade = Mathf.Clamp((mission.rank-1)/2 + (mission.type==MissionType.HeroEquipment ? 1 : 0),0,4);
            string payment = office.Pay(grade, mission.rank, 0, inventory, guilds.rng, mission.CompletionRatio);
            reward.extraSummary = string.IsNullOrEmpty(reward.extraSummary) ? payment : reward.extraSummary + "、" + payment;
        }
        missionExperience += Mathf.Max(0, reward.experience);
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
        TradePanels(rect,out var inventoryRect,out var marketRect);
        BeginTradeInput();
        GUI.Label(new Rect(rect.x + 20f, rect.yMax - 41f, rect.width - 215f, 24f),
            tradingNotice ?? $"{(OwnLord(location) ? $"效忠材料{Fealty.Discounts[fealty.Tier]}  ·  " : "")}交易区 {location.nextMaterialDay - BuildingDay} 回合后补货  ·  装备仅按 9% 回收    繁荣度 {location.prosperity}（城市 Lv.{GetCityLevel(location)}）", smallStyle);

        GoldBalance(new Rect(rect.xMax-191,rect.yMax-46,178,36));
        EquipmentItem preview = null;
        DrawTradingInventory(inventoryRect, ref preview);
        DrawTradingMarket(marketRect, ref preview);
        if (openTradeFilter != null)
        {
            if (Event.current.type == EventType.Repaint) TradeFilterPopup();
        }
        else if (preview != null && tradeMenuSide==0) partySkin.DrawEquipmentTip(preview, rect, GetItemIcon);
        TradeMenu(rect);
    }

    private void TradePanels(Rect rect,out Rect inventoryRect,out Rect marketRect)
    {
        RoomPainting(rect, Room.Market);
        // 左右双栏：左为玩家背包，右为市场货架
        float halfWidth = Mathf.Max(220f, (rect.width - 52f) * 0.5f);
        inventoryRect = new Rect(rect.x + 20f, rect.y + 16f, halfWidth, rect.height - 68f);
        marketRect = new Rect(inventoryRect.xMax + 12f, inventoryRect.y,
            rect.xMax - inventoryRect.xMax - 32f, inventoryRect.height);
    }

    private Rect TradePane(Rect rect,TradeFilter filter,string title=null)
    {
        RoomPanel(rect);
        rect=PartySkin.Inset(rect,6);
        TradeToolbar(rect,filter,title);
        return rect;
    }

    private float TradeDivider(Rect rect,float bottom)
    {
        GUI.DrawTexture(new Rect(rect.x+10,bottom,rect.width-20,1),navigationDividerTexture);
        return bottom+8;
    }

    private float TradeBuyLine(Rect pane,float top,int price)
    {
        if(price>0) TradeAmount(new Rect(pane.x+12,top+106,152,24),price,"合计");
        return top+132;
    }

    private void DrawStockArt(InventorySystem bag, Rect cell, InventoryItem item, bool selected,
        double? price = null, string paymentId = null)
    {
        bag.DrawStockItem(partySkin, cell, item, showAmount: false);
        int count = item.quantity > 1 || item.item?.IsStackable == true ? item.quantity : 0;
        TradeDetails(cell, selected, price, count, paymentId);
    }

    private int tradeBagPage;
    private bool tradeFromField;
    private bool AtHomeMarket => cityInterfaceLocation != null && playerTeams.BaseCity == cityInterfaceLocation &&
        playerTeams.AtBase(activeTeam);
    private InventorySystem MarketBag => AtHomeMarket && !tradeFromField ? inventory : TeamBag;

    private void DrawTradingInventory(Rect rect, ref EquipmentItem preview)
    {
        rect=TradePane(rect,salesFilter);
        if (MarketBag == null) return;
        var stock = OrderedStock();
        var grid = TradeGrid(rect, out float gridBottom);
        tradeSales.Trim(stock);
        int pages = Mathf.Max(1, (stock.Count + grid.Count - 1) / grid.Count);
        TradePager(rect,pages,ref tradeBagPage);
        InventoryItem TradeItem(int slot)
        {
            int index = tradeBagPage * grid.Count + slot;
            return slot >= 0 && index < stock.Count ? stock[index] : null;
        }

        Event current = Event.current;
        for (int slot = 0; slot < grid.Count; slot++)
        {
            Rect cell = grid.Cell(slot / grid.columns, slot % grid.columns);
            var item = TradeItem(slot);
            var art = InventorySystem.SlotGrid.Art(cell);
            bool hover = art.Contains(current.mousePosition);
            bool selected = item!=null && tradeSales.chosen.Contains(item);
            partySkin.Tile(art, selected, hover);
            if (item != null)
            {
                int proceeds=CalculateSellPrice(item);
                DrawStockArt(MarketBag,cell,item,selected,
                    proceeds>0 ? (double)proceeds/Mathf.Max(1,item.quantity) : null);
                if (hover)
                {
                    preview = item.equipment;
                    if (item.item!=null) craftTip=Describe(item,item.quantity);
                }
            }
            if (GUI.enabled && hover && current.type == EventType.MouseDown && current.button<=1 &&
                TradeClick(stock,tradeSales,item,true)) SellBatch();
        }

        float bottomTop = TradeDivider(rect,gridBottom);
        InventoryItem selectedItem = tradeSales.current;
        if (tradeSales.chosen.Count>1)
        {
            int count=0, total=0;
            foreach (var i in tradeSales.chosen) if (CalculateSellPrice(i)>0) {count++;total+=CalculateSellPrice(i);}
            GUI.Label(new Rect(rect.x+12,bottomTop,rect.width-24,30),$"已选 {tradeSales.chosen.Count} 组 · 可出售 {count} 组",labelStyle);
            if(count>0 && TradeButton(new Rect(rect.x+12,bottomTop+36,220,36),"批量出售",total)) SellBatch();
            return;
        }
        if (selectedItem != null)
        {
            int sellPrice = CalculateSellPrice(selectedItem);
            // 详情内容会随属性、符文、共鸣行数变化，放进滚动视图避免超出面板底部被遮住。
            var detailLines = new List<string>();
            if (selectedItem.equipment != null)
            {
                var info = new PartySkin.EquipmentTip(partySkin, selectedItem.equipment, GetItemIcon, false);
                var port = new Rect(rect.x + 2, bottomTop + 2, rect.width - 4, Mathf.Max(60, rect.yMax - bottomTop - 6));
                float width = Mathf.Max(352, port.width - 18);
                float height = info.Summary(new Rect(0, 0, width, 0));
                if (InventorySystem.EquipmentDetailsHeld && port.Contains(current.mousePosition))
                    preview = selectedItem.equipment;
                cityInventoryDetailScroll = GUI.BeginScrollView(port, cityInventoryDetailScroll,
                    new Rect(0, 0, width, height + 48));
                if (Event.current.type == EventType.Repaint) info.Summary(new Rect(0, 0, width, height));
                if (selectedItem.equipment.isLocked)
                    GUI.Label(new Rect(10, height + 5, 320, 34), "已上锁，请先在背包中解锁。", smallStyle);
                else if (TradeButton(new Rect(10,height+5,190,34),"出售",sellPrice))
                    SellBatch();
                GUI.EndScrollView();
                return;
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
                if (item.type == ItemType.Gem)
                {
                    detailLines.Add(item.gemAttributes?.Format());
                    detailLines.Add(BoundGemSkill.DescribeItem(item));
                }
                item.runeAttributes?.AppendTooltipLines(detailLines);
                string grade = item.quality == ItemQuality.None ? "" : $"品质：{item.QualityLabel}    ";
                detailLines.Add($"{grade}价值：{item.value}    数量：{selectedItem.quantity}");
            }
            if(sellPrice<=0) detailLines.Add("交易区不收购此物品");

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
                selectedItem.equipment?.DecoratedName ?? selectedItem.displayName, labelStyle);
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
            if (sellPrice > 0 && TradeButton(new Rect(10,lineTop,Mathf.Min(195,content.width-4),34),"出售",sellPrice))
            {
                SellBatch();
            }
            GUI.EndScrollView();
        }
        else
        {
            GUI.Label(new Rect(rect.x + 12f, bottomTop + 2f, rect.width - 24f, 40f),
                stock.Count == 0 ? "没有符合条件的物品。" : "选择一件背包物品出售。", smallStyle);
        }
    }

    private void DrawTradingItemIcon(Rect rect, string itemId, string displayName,
        Color color)
    {
        Rect area = InventorySystem.SlotGrid.Picture(rect);
        if (CraftRelic.Find(itemId) is CraftRelic relic)
        {
            partySkin.Relic(area, relic);
            return;
        }
        if (MarketBag?.TryDrawItemIcon(area, itemId,false) == true) { ItemKinds.Draw(rect,itemId); return; }

        Color oldColor = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(new Rect(rect.x + 7f, rect.y + 6f, rect.width - 14f, rect.height - 14f),
            MarketBag == null ? null : MarketBag.ItemTexture);
        GUI.color = oldColor;
        GUI.Label(new Rect(rect.x + 4f, rect.y + 3f, rect.width - 8f, rect.height - 6f),
            displayName.Substring(0, Mathf.Min(3, displayName.Length)).ToUpperInvariant(), smallStyle);
    }

    private void DrawMarketEquipment(Rect rect, MarketGood good)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (good.soldEquipment != null)
        {
            inventory.DrawEquipmentSlot(partySkin,rect,good.soldEquipment);
            return;
        }
        // 旧市场只保存了品质和图纸编号，重绘时绝不重新随机生成装备。
        partySkin.DrawQuality(rect, (EquipmentQuality)good.quality, good.definitionId);
        GUI.DrawTexture(PartySkin.Inset(rect, PartySkin.EquipmentPadding(rect) + 2),
            GetEquipmentIcon(EquipmentRegistry.Find(good.definitionId)), ScaleMode.ScaleToFit);
        ItemKinds.Draw(rect,ItemKinds.Kind.装备);
    }

    private static InventorySystem.SlotGrid TradeGrid(Rect rect, out float bottom)
    {
        float top = rect.y + 72;
        bottom = Mathf.Max(top + 100, rect.yMax - 194);
        return new InventorySystem.SlotGrid(new Rect(rect.x + 1, top, rect.width - 2, bottom - top));
    }

    private void DrawTradingMarket(Rect rect, ref EquipmentItem preview)
    {
        rect=TradePane(rect,goodsFilter);
        var goods = OrderedGoods();
        tradeBuys.Trim(goods);
        selectedTradingGood=tradeBuys.current;
        var grid = TradeGrid(rect, out float gridBottom);
        marketSlots=grid.Count;
        int pageCount = Mathf.Max(1, (goods.Count + grid.Count - 1) / grid.Count);
        TradePager(rect,pageCount,ref marketPage);
        Event current = Event.current;
        for (int slot = 0; slot < grid.Count; slot++)
        {
            Rect slotRect = grid.Cell(slot / grid.columns, slot % grid.columns);
            int index = marketPage * grid.Count + slot;
            bool selected = index < goods.Count && tradeBuys.chosen.Contains(goods[index]);
            var art = InventorySystem.SlotGrid.Art(slotRect);
            bool hovered = art.Contains(current.mousePosition);
            partySkin.Tile(art, selected, hovered);
            if (index < goods.Count)
            {
                MarketGood good = goods[index];
                int quote = StockCost(good,1);
                if (Step == Lesson.Market && goodsFilter.basic && good.IsBasicMaterial && quote <= gold)
                    Guide(art,"选中一批基础材料，查看价格。");
                if (good.isEquipment)
                {
                    DrawMarketEquipment(art, good);
                    if (hovered) preview = good.soldEquipment;
                }
                else
                {
                    var background = good.IsBasicMaterial ? PartySkin.MaterialBackground((ItemQuality)good.quality)
                        : PartySkin.RankBackground(good.rank);
                    partySkin.DrawQuality(art, background, good.definitionId);
                    DrawTradingItemIcon(art, good.definitionId, good.displayName, Color.white);
                }
                partySkin.ItemCaption(slotRect,good.displayName);
                DemandMark(art,good.definitionId);
                int count=StockCount(good);
                bool stackable=!good.isEquipment && ItemRegistry.Find(good.definitionId)?.IsStackable==true;
                TradeDetails(slotRect,selected,quote,count>1 || stackable ? count : 0);
                if (hovered && !good.isEquipment)
                    craftTip=$"{ItemKinds.Hover(good.definitionId,good.displayName)}\n单价 {quote:N0} 金币    数量 {count:N0}";
            }

            if (GUI.enabled && current.type==EventType.MouseDown && current.button<=1 && hovered)
            {
                if(TradeClick(goods,tradeBuys,index<goods.Count?goods[index]:null,false)) BuyBatch();
                selectedTradingGood=tradeBuys.current;
            }
        }

        float bottomTop = TradeDivider(rect,gridBottom);
        if (tradeBuys.chosen.Count>1)
        {
            int total=0;
            foreach(var g in tradeBuys.chosen) total+=BuyQuote(g);
            GUI.Label(new Rect(rect.x+12,bottomTop,rect.width-24,30),$"已选 {tradeBuys.chosen.Count} 组 · 按顺序买入可容纳的商品",labelStyle);
            if (TradeButton(new Rect(rect.x+12,bottomTop+38,236,36),"批量购买",total)) BuyBatch();
        }
        else if (selectedTradingGood != null)
        {
            MarketGood selectedGood = selectedTradingGood;
            if(quantityFocus!=selectedGood) {quantityFocus=selectedGood;buyAmount=1;}
            buyAmount=Mathf.Clamp(buyAmount,1,StockCount(selectedGood));
            int quotedPrice = BuyQuote(selectedGood);
            var relic = CraftRelic.Find(selectedGood.definitionId);
            float lineTop = bottomTop + 2f;
            GUI.Label(new Rect(rect.x + 12f, lineTop, rect.width - 24f, 22f),
                (marketLots[selectedGood].Count>1 ? "" : selectedGood.isRelief ? "【战后补给】" : selectedGood.fromBattle ? "【战利品】" :
                 selectedGood.fromMine ? "【采集物资】" : selectedGood.BatchMaterial ? $"【{selectedGood.materialSource}】" : "") +
                (selectedGood.soldEquipment?.DecoratedName ?? selectedGood.displayName), labelStyle);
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
                        $"初始宝石凹槽：{def.socketCount}级    魔力：{def.magicValue}/{def.magicCapacity}", smallStyle);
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
            string info = relic != null ? relic.Effect :
                selectedGood.definitionId == EquipmentBlueprintItemRules.ScrollId ? "用于图纸升星" :
                rawGem ? (selectedGood.soldGem == null ? "原石 · 三项属性随机" :
                RawGemRules.AttributeText(selectedGood.soldGem)) :
                selectedGood.soldGem?.runeAttributes?.BonusText ??
                selectedGood.soldGem?.gemAttributes?.Format() ??
                "品质：" + (selectedGood.isEquipment ? MarketQualityLabel(selectedGood.quality) :
                    CampLootResult.QualityLabel((ItemQuality)selectedGood.quality));
            GUI.Label(new Rect(rect.x + 12f, lineTop, rect.width - 24f, 20f),
                $"{info}    数量：{StockCount(selectedGood)}", smallStyle);
            lineTop += 20f;
            if (selectedGood.soldGem?.type == ItemType.Gem)
            {
                GUI.Label(new Rect(rect.x + 12f, lineTop, rect.width - 24f, 30f),
                    BoundGemSkill.DescribeItem(selectedGood.soldGem), smallStyle);
                lineTop += 30f;
            }
            lineTop=TradeBuyLine(rect,bottomTop,quotedPrice);
            if (Step == Lesson.Market && selectedGood.IsBasicMaterial)
                Guide(new Rect(rect.x+12,lineTop,Mathf.Min(160,rect.width-24),34),"购买这批材料，补充仓库。",9);
            ChooseAmount(new Rect(rect.x+143,lineTop,rect.width-155,34),selectedGood);
            if (GUI.Button(new Rect(rect.x+12,lineTop,122,34),"购买",buttonStyle))
            {
                BuyBatch();
            }
        }
        else
        {
            GUI.Label(new Rect(rect.x + 12f, bottomTop + 2f, rect.width - 24f, 40f),
                goods.Count == 0 ? "没有符合条件的商品。" : "Shift 多选 · Ctrl 快捷交易 · 右键批量操作", smallStyle);
        }

    }

    private int CalculateSellPrice(InventoryItem item)
    {
        if (item == null || item.equipment?.isLocked == true) return 0;
        if (item.equipment == null && !CitySupply.TradableProduct(item.item?.definitionId, item.item)) return 0;
        if (item.equipment != null)
        {
            return Mathf.Max(1,Mathf.RoundToInt(item.equipment.SalePrice * .09f));
        }
        if (item.item != null)
        {
            var product=item.item;
            int percent=CitySupply.Basic(product.type) ? 5 :
                CraftRelic.Tier(product.definitionId)>0 ? 15 :
                product.type is ItemType.Gem or ItemType.Rune ? 12 :
                product.type==ItemType.RawGem || product.definitionId==EquipmentBlueprintItemRules.ScrollId ? 10 : 8;
            return Mathf.Max(1,Mathf.RoundToInt((float)product.value*item.quantity*percent/100f));
        }
        return 0;
    }

    private void SellInventoryItem(InventoryItem item)
    {
        if (item == null || MarketBag == null || TreasureChest.IsChest(item.item?.definitionId))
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

        if (MarketBag.RemoveItem(item))
        {
            EarnGold(sellPrice);
            CraftAudio.Play(Cue.Sold);
            AddSoldGoodToMarket(item, sellPrice);
            tradingNotice = $"已出售 {item.equipment?.DecoratedName ?? item.displayName}，获得 {sellPrice} 金币。";
        }
        else
        {
            tradingNotice = "出售失败。";
        }
    }

    /// <summary>按实际回售实例上架。展示时按当前交易区排序规则排列。</summary>
    private void AddSoldGoodToMarket(InventoryItem item, int sellPrice)
    {
        if (item == null || cityInterfaceLocation == null) return;

        int value=item.equipment?.SalePrice ?? item.item.value*item.quantity;
        int marketPrice = Mathf.Max(sellPrice+1, Mathf.RoundToInt(value*1.2f));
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
        if (good == null || cityInterfaceLocation == null || MarketBag == null || !cityInterfaceLocation.marketGoods.Contains(good))
        {
            tradingNotice = "无法购买。";
            return;
        }
        if(PayForGoods(good,good.quantity,MarketPrice(good))) cityInterfaceLocation.marketGoods.Remove(good);
    }

    private bool PayForGoods(MarketGood good,int amount,int price)
    {
        if (gold < price)
        {
            tradingNotice = "金币不足。";
            return false;
        }

        var purchase = good.Purchase();
        if (purchase == null) { tradingNotice = "该商品已下架。"; return false; }
        purchase.quantity=amount;
        if (MarketBag.IsWarehouse) MarketBag.EnsureCapacityFor(purchase);
        bool added = MarketBag.AddItemToEnd(purchase) || MarketBag.AddItem(purchase);
        if (added)
        {
            if (!good.isEquipment && ItemRegistry.Find(good.definitionId) is ItemDefinition purchased && CitySupply.Basic(purchased.type))
                missionManager?.GuildProgress(MissionType.GuildTrade, cityInterfaceLocation);
            if (Step == Lesson.Market && good.IsBasicMaterial) AdvanceLesson();
            gold -= price;
            tradingNotice = $"已购买 {good.soldEquipment?.DecoratedName ?? good.displayName} ×{amount}，花费 {price} 金币。";
            selectedTradingGood = null;
        }
        else
        {
            tradingNotice = "储物空间或材料堆叠余量不足。";
        }
        return added;
    }

    private int RecruitmentTradition => cityInterfaceLocation.militaryTradition;
    private bool BarracksBonus => LocalLevel(cityInterfaceLocation,CityBuildingKind.Barracks)>0;

    private bool RegularArmyBonus => fealty.Tier==2 && OwnLord(cityInterfaceLocation);

    private string RecruitSoldiers(RecruitmentBuildingDefinition selected, int quantity)
    {
        var system = GetOrCreateCityBuildingSystem(cityInterfaceLocation);
        if (selected == null || system == null || !system.IsBuilt(selected.id)) return "招募建筑不可用。";
        GameUnit unit = UnitRegistry.CreateInstance(selected.unitId);
        if (unit == null) return "无法招募该单位。";
        var standing = LocationFaction(cityInterfaceLocation)?.PlayerStanding ?? Standing.Stranger;
        if (quantity < 1 || quantity > unit.maxFormationCount) return "单次招募人数不能超过满编人数。";
        if (quantity > system.PlayerQuota(unit, standing, RecruitmentTradition, BuildingDay, RegularArmyBonus, BarracksBonus).remaining)
            return "招募人数超出当前可用兵源。";
        int totalCost = unit.RecruitmentCost * quantity;
        if (gold < totalCost) return "金币不足。";
        if (playerTeams == null) return "战队不可用。";

        unit.formationCount = quantity;
        unit.injuredCount = 0;
        int filled = playerTeams.AtBase(activeTeam) ? Mathf.Min(quantity, PlayerTeamSystem.RecruitRoom(activeTeam,unit)) : 0;
        bool overflow = !activeTeam.IsBase && filled > 0 && filled < quantity && activeTeam.CombatCount >= activeTeam.CombatCapacity;
        PlayerTeam target = playerTeams.Recruit(activeTeam, unit);
        if (target == null) return "请先设立基地，再招募成员。";
        system.RecordRecruitment(unit.id, quantity, BuildingDay, system.PlayerQuota(unit, standing, RecruitmentTradition, BuildingDay, RegularArmyBonus, BarracksBonus).limit / 7);
        gold -= totalCost;
        if (Step == Lesson.Soldiers && target == activeTeam)
        {
            AdvanceLesson();
            SpawnLessonDeposit();
        }
        if (overflow) return $"已招募 {selected.unitDisplayName}，{target.Name}补员 {filled} 人，其余 {quantity-filled} 人送至基地。";
        return $"已招募 {selected.unitDisplayName} × {quantity}，加入{target.Name}。";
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
            else if (building == system.Construction) unbuiltList.Insert(0, building);
            else if (system.CanBuild(building)) unbuiltList.Add(building);
        }

        // 左右两栏：左为已建造，右为施工中及可建造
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
        partySkin.Panel(rect, true);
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
            RegisterArt(new Rect(row.x + 5, row.y + 2, 34, 34), building);
            GUI.Label(new Rect(row.x + 44f, row.y + 9f, row.width - 52f, 20f),
                $"{building.rank}阶  ✓ {building.buildingName}  →  {building.unitDisplayName}", smallStyle);
            top += rowHeight;
        }

        GUI.EndScrollView();
    }

    private void DrawUnbuiltList(Rect rect, List<RecruitmentBuildingDefinition> buildings,
        RecruitmentBuildingSystem system)
    {
        partySkin.Panel(rect, true);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 6f, rect.width - 20f, 20f),
            system.Construction == null ? "可建造" : "施工中 / 可建造", labelStyle);

        if (buildings.Count == 0)
        {
            GUI.Label(new Rect(rect.x + 12f, rect.y + 36f, rect.width - 24f, 40f),
                "所有招募建筑均已建造。", smallStyle);
            return;
        }

        int reduction = ConstructionReduction;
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

            RegisterArt(new Rect(row.x + 8, row.y + 25, 54, 54), building);
            if (building == system.Construction)
            {
                float days = system.Duration;
                float left = Mathf.Max(0, system.FinishDay - WorldDays);
                GUI.Label(new Rect(row.x + 69, row.y + 30, row.width - 78, 22),
                    $"施工中  ·  剩余 {left:0.##} / {days:0.##} 天", smallStyle);
                DrawProgressBar(new Rect(row.x + 69, row.y + 60, row.width - 84, 6), 1f - left / days);
                top += rowHeight;
                continue;
            }
            GUI.Label(new Rect(row.x+69,row.y+20,row.width-77,18),$"建造费 {building.GoldCost:N0} 金币",smallStyle);
            // 建造时间与条件
            int baseDays = CityProject.DaysForRank(building.rank);
            string timeText = $"基础 {baseDays} 天  ·  玩家施工 {CityProject.AdjustedDays(baseDays, reduction):0.##} 天";
            GUI.Label(new Rect(row.x + 69f, row.y + 40f, row.width - 77f, 16f),
                timeText, smallStyle);

            bool canBuild = system.CanBuild(building) && system.Construction==null && gold>=building.GoldCost;
            string requirement = !system.RankUnlocked(building.rank) ? RankRequirement(system, building.rank) :
                system.Construction != null ? "已有城内工程" : canBuild ? "可以开工" : "金币不足";
            GUI.Label(new Rect(row.x + 69f, row.y + 58f, row.width - 151f, 16f),
                requirement, smallStyle);

            if (canBuild && GUI.Button(new Rect(row.x + row.width - 80f, row.y + 56f, 72f, 20f), "建造", buttonStyle))
            {
                StartRecruitmentBuilding(system,building,reduction);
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
                $"{def.displayName}  位阶 {def.rank}",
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
            SourceHint(new Rect(rect.x + 20f, lineTop, rect.width - 40f, 22f),material.id);
            DrawResource(new Rect(rect.x+20,lineTop,22,22),material.id);
            GUI.Label(new Rect(rect.x + 48f, lineTop, rect.width - 68f, 22f),
                $"{material.displayName}  {available} / {options.RequiredAmount(upgrades, material.amount)}", smallStyle);
            lineTop += 26f;
        }

        float duration = BlacksmithFunctionRules.TryGetBlueprintFunction(definition, out var station)
            ? blacksmithWorkshop.GetBlueprintDurationSeconds(station, definition, inventory)
            : definition.craftTimeSeconds;
        GUI.Label(new Rect(rect.x + 20f, lineTop + 4f, rect.width - 40f, 22f),
            $"产能需求：{duration:0.##}", smallStyle);
        lineTop += 30f;
        bool blueprintUnlocked = blacksmithWorkshop?.BlueprintProficiency.IsUnlocked(definition.id) ?? false;
        DrawCraftOrders(new Rect(rect.x + 20f, lineTop + 6f, rect.width - 40f, 42f),
            definition, blueprintUnlocked, BlueprintSkills(definition));

        if (!string.IsNullOrEmpty(craftNotice))
        {
            GUI.Label(new Rect(rect.x + 20f, lineTop + 56f, rect.width - 40f, 44f),
                craftNotice, smallStyle);
        }
    }

    private void GrantProductionExperience(GameCharacter character, int amount,bool bonusesApplied=false)
    {
        if (character == null || !character.CanWork || amount <= 0) return;
        int previous = character.level;
        if (!character.AddProductionExperience(amount,bonusesApplied)) return;
        int levels=character.level-previous;
        for(int l=previous+1;l<=character.level;l++) LevelLoot(l);
        notice = $"{character.displayName} 升到 {character.level} 级，技能点 +{levels*ArtisanGrowth.PointsPerLevel}，各工艺日产能 +{levels*ArtisanGrowth.CapacityPerLevel}。";
        craftNotice = notice;
        buildNotice = notice;
    }

    private void DrawProgressBar(Rect rect, float value)
    {
        GUI.DrawTexture(rect, panelLightTexture);
        PartySkin.Fill(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(value), rect.height), PartySkin.Teal, 2);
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
                if (DistrictMode)
                {
                    SelectLocationAt(localMousePosition,localViewport);
                    // 选区也会记录所属城市，只有城址本身接受进入操作。
                    if (selectedLocation?.type == WorldLocationType.City && selectedPlot == selectedLocation.tile &&
                        IsPlayerAtLocation(selectedLocation)) OpenCityInterface(selectedLocation);
                    current.Use();
                    return;
                }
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
            if (location == null || location.camp != null || !Visible(location.tile)) continue;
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

        if (DistrictMode)
        {
            ClearMapSelection();
            var plot=TileAtMapPoint(ScreenToMapPoint(screenPoint,mapRect));
            if (!InsideSiteTile(screenPoint - TileToMapPoint(plot,mapRect),mapRect) || !Explored(plot)) return;
            selectedPlot=plot;
            plotClickOffset=ScreenToMapPoint(screenPoint,mapRect)-TileCenter(plot);
            int region=world.regionOwner[plot.y*world.width+plot.x];
            if (region >= 0 && Visible(plot) && Visible(world.regionCities[region].tile))
            {
                selectedLocation = world.regionCities[region];
                selectedRegionIndex = region;
            }
            return;
        }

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
        selectedPlot = null;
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
        if (!(location.site!=null ? CanVisit(location) : IsPlayerAtLocation(location))) return;

        if (location.IsSettlement)
        {
            contextActionOptions.Add(new ContextActionOption
            {
                type = ContextActionType.EnterCity,
                label = IsPlayerAtLocation(location) ? "进入城市" : "前往并进入城市",
                location = location
            });
        }
        else if (location.building != null && location.construction == null)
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
            if (state != null && !state.IsDepleted && !state.Expired &&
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
        if (warband.tile!=activeTeam.currentTile) return;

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
        bool visitingHome = team.IsBase && location == playerTeams.BaseCity && action == ContextActionType.EnterCity;
        if (location == null || (!team.IsDeployed && !visitingHome) || team.encounter != null ||
            team.currentTile != location.tile) return;
        if (action == ContextActionType.MoveOnly)
        {
            notice = $"已到达 {location.name}。";
            return;
        }
        if (action == ContextActionType.EnterLocation && location.construction != null)
        {
            notice = location.construction.Status(WorldDays);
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
            if (state == null || state.IsDepleted || state.Expired || !world.locations.Contains(location))
            {
                notice = state?.Expired == true ? "该采集点已经到期。" : "该采集点已经枯竭。";
                return;
            }
            if (team.playerGatheringLocation == location)
            {
                notice = $"正在采集 {location.name}。";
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
            notice = $"已开始采集 {location.name}；每 {GatherInterval(state.Definition, selectedCraftsman):0.#} 秒完成一轮。";
            var ev = LocationEvents(location, selectedCraftsman);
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
        if (warband.faction?.isCityFaction==true && !warband.faction.IsEnemy(FactionRegistry.PlayerFactionId)) return;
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
            if (world.locations.Exists(site => site.tile == candidate && AvoidOnRoute(site))) continue;
            List<Vector2Int> path = PlayerPath(activeTeam.currentTile, candidate);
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
        notice="当前版本暂停大地图行军。";
        return false;
    }

    private Vector2 GetCurrentMovementPosition()
    {
        if (!activeTeam.isMoving) return activeTeam.displayPos;
        float duration = Mathf.Max(0.0001f, activeTeam.stepDurationSeconds);
        float progress = Mathf.Clamp01((Time.time - activeTeam.stepStartTime) / duration);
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
        List<Vector2Int> fromPath = PlayerPath(edgeFrom, target);
        List<Vector2Int> toPath = PlayerPath(edgeTo, target);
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
        activeTeam.stepStartTime = Time.time;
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
        team.stepStartTime = Time.time;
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

        // 先还原扁六边形的纵横比例，斜边两侧的最近格心才与绘制轮廓一致。
        float Distance(Vector2Int tile)
        {
            Vector2 d = TileCenter(tile) - p;
            float x = d.x / horizontalStep, y = d.y / verticalStep;
            return .75f * x * x + y * y;
        }
        Vector2Int best = new Vector2Int(column, row);
        float bestDist = Distance(best);
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int tx = column + dx;
                int ty = row + dy;
                if (tx < 0 || tx >= world.width || ty < 0 || ty >= world.height) continue;
                Vector2Int candidate = new Vector2Int(tx, ty);
                float d = Distance(candidate);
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

        float t = Mathf.Clamp01((Time.time - team.stepStartTime) /
                                Mathf.Max(0.0001f, team.stepDurationSeconds));
        // 严格沿两个六边形中心的直线移动
        team.displayPos = Vector2.Lerp(team.stepFromPos, team.stepToPos, t);

        if (t >= 1f)
        {
            CraftAudio.Play(Cue.Move);
            team.currentTile = team.moveToTile;
            if (world.locations.Exists(l => l.tile == team.currentTile && l.IsSettlement))
                RecoverSoldiers(team);
            team.displayPos = team.stepToPos;
            StopPlayerGatheringIfUnavailable(team);

            if (team.movePath == null || team.movePath.Count == 0)
            {
                team.isMoving = false;
                if (playerTeams.AtBase(team) && !team.IsBase && !team.Bag.DepositAll(inventory))
                    notice = $"{team.Name} 已部分入库，剩余物资仍在队伍背包。";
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
                // 将这一帧越过格心的时间带到下一段，避免每经过一个格心都停顿一帧。
                float arrival = team.stepStartTime + team.stepDurationSeconds;
                BeginStep(team);
                team.stepStartTime = arrival;
                team.displayPos = Vector2.Lerp(team.stepFromPos, team.stepToPos,
                    (Time.time - arrival) / team.stepDurationSeconds);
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

    private static void RecoverSoldiers(PlayerTeam team)
    {
        foreach (var unit in team.Units.Members)
        {
            if (unit.injuredCount <= 0 && !unit.isInjured) continue;
            unit.formationCount += unit.injuredCount;
            unit.injuredCount = 0;
            unit.isInjured = false;
            if (unit.formationCount > 0) unit.health = unit.maxHealth;
            unit.Normalize();
        }
    }

    private bool AvoidOnRoute(WorldLocation site) =>
        site.camp != null || site.type == WorldLocationType.Camp ||
        (site.IsSettlement || site.building?.kind == CityBuildingKind.Barracks) &&
        LocationFaction(site)?.IsEnemy(FactionRegistry.PlayerFactionId) == true;

    private List<Vector2Int> PlayerPath(Vector2Int start, Vector2Int goal)
    {
        var blocked = new HashSet<Vector2Int>();
        foreach (var site in world.locations)
            if (site.tile != goal && AvoidOnRoute(site)) blocked.Add(site.tile);
        return SearchPath(start, goal, blocked);
    }

    private List<Vector2Int> FindPath(Vector2Int start, Vector2Int goal) => SearchPath(start, goal, null);

    private List<Vector2Int> SearchPath(Vector2Int start, Vector2Int goal, HashSet<Vector2Int> blocked)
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
                if (visited.Contains(next) || blocked?.Contains(next) == true || !IsPassable(next))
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

    private static readonly Vector2Int[][] NeighborDirections =
    {
            new[]
            {
                new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(-1, 0),
                new Vector2Int(-1, -1), new Vector2Int(0, -1), new Vector2Int(1, -1)
            },
            new[]
            {
                new Vector2Int(1, 1), new Vector2Int(0, 1), new Vector2Int(-1, 1),
                new Vector2Int(-1, 0), new Vector2Int(0, -1), new Vector2Int(1, 0)
            }
    };

    private static Vector2Int[] GetNeighborDirections(int column) => NeighborDirections[column & 1];

    private Rect GetMapRect(Rect viewport)
    {
        float worldScreenSpan = GetWorldScreenSpan();
        float mapWidth = viewport.width * worldScreenSpan * zoom;
        float textureAspect = world.texture.height / (float)world.texture.width;
        Vector2 mapSize = new Vector2(mapWidth, mapWidth * textureAspect);
        Vector2 origin = (viewport.size - mapSize) * 0.5f + pan;
        return new Rect(origin, mapSize);
    }

    private Vector2 TileToMapPoint(Vector2 tile, Rect mapRect) => MapPointToScreen(TileCenter(tile), mapRect);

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
    private Vector2 MapPointToScreen(Vector2 mapPoint, Rect mapRect) =>
        PixelToScreen(mapPoint, mapRect, new Vector2(world.texture.width, world.texture.height));

    private static Vector2 PixelToScreen(Vector2 point, Rect map, Vector2 pixels) =>
        new(map.x + point.x / pixels.x * map.width, map.y + (1f - point.y / pixels.y) * map.height);

    // 将屏幕坐标转换为纹理像素坐标
    private Vector2 ScreenToMapPoint(Vector2 screenPoint, Rect mapRect) =>
        ScreenToPixel(screenPoint, mapRect, new Vector2(world.texture.width, world.texture.height));

    private static Vector2 ScreenToPixel(Vector2 point, Rect map, Vector2 pixels) =>
        new((point.x - map.x) / map.width * pixels.x, (1f - (point.y - map.y) / map.height) * pixels.y);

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
        return DistrictMode ? Mathf.Max(1f, world.width / 24f) : BaseWorldScreenSpan * (world.width / BaseWorldWidth);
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

    private int textureTheme=-1;
    private void EnsureStyles()
    {
        partySkin ??= new PartySkin();
        partySkin.RefreshTheme();
        if(textureTheme!=PartySkin.ThemeId && panelTexture)
        {
            textureTheme=PartySkin.ThemeId;
            void Dye(Texture2D t,Color color)
            {
                if(!t) return;
                t.SetPixel(0,0,color);
                t.Apply();
            }
            Dye(panelTexture,PartySkin.Paper);
            Dye(panelLightTexture,PartySkin.Wash);
            Dye(navigationTexture,Color.Lerp(PartySkin.Wash,PartySkin.Paper,.4f));
            Dye(navigationActiveTexture,PartySkin.Gold);
            Dye(navigationDividerTexture,PartySkin.Rule);
            Dye(accentTexture,PartySkin.Rule);
            if(headingStyle!=null) PartySkin.Tint(headingStyle,PartySkin.Teal);
            if(labelStyle!=null) PartySkin.Tint(labelStyle,PartySkin.Ink);
            if(detailLineStyle!=null) PartySkin.Tint(detailLineStyle,PartySkin.Ink);
            if(materialStyle!=null) PartySkin.Tint(materialStyle,PartySkin.Ink);
        }
        headingStyle ??= PartySkin.Label(21, PartySkin.Teal, true, false, true);
        labelStyle ??= PartySkin.Label(15, PartySkin.Ink, true, false, true);
        smallStyle ??= partySkin.notes;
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
        buttonStyle ??= partySkin.action;
        mapInfoButtonStyle ??= partySkin.control;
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
        tabStyle ??= partySkin.center;
        activeTabStyle ??= partySkin.strong;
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
            normal = { textColor = PartySkin.Cream }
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
        catalogRowStyle ??= partySkin.listText;
        catalogActiveRowStyle ??= new GUIStyle(partySkin.listText)
        {
            normal = { textColor = PartySkin.Teal }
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

    private Texture2D LoadUnitPortraitTexture(GameUnit unit, string portraitId, string variant)
    {
        string slug = UnitPortraitSlug(portraitId);
        string folder = UnitPortraitFolder(unit);
        if (!string.IsNullOrEmpty(slug) && !string.IsNullOrEmpty(folder))
        {
            string path = "UI/Units/" + folder + "/unit_portrait_" + slug;
            Texture2D texture = Resources.Load<Texture2D>(path + variant);
            if (texture == null && variant.Length != 0)
                texture = Resources.Load<Texture2D>(path);
            if (texture != null)
            {
                texture = AlignPortrait(texture,path,slug,variant);
                // 器械绘制了完整的轮组、履带或支脚，沿用原有透明轮廓。
                if (portraitId is not ("human_catapult" or "dwarf_probe_robot" or "dwarf_mine_cart" or
                    "dwarf_spider" or "dwarf_cannon" or "dwarf_balloon" or "dwarf_firework" or
                    "dwarf_nanobot" or "dwarf_steam_tank" or "dwarf_airship" or "dwarf_war_mountain"))
                    unitBusts.Add(texture);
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

    internal static string UnitPortraitKey(GameUnit unit)
    {
        // 营地编号只用于战损结算。同兵种、同武装档位的编队共用肖像。
        string id = unit.id ?? unit.displayName ?? "unknown";
        int suffix = id.IndexOf('@');
        return suffix > 0 ? id.Substring(0, suffix) : id;
    }

    private Texture2D GetUnitPortrait(GameUnit unit)
    {
        if (unit == null) return panelLightTexture;

        // 每次取图都用当前总武装度，换装、精炼、战损后自动切换。两个边界均保留原图。
        float percent = unit.TotalArmamentPercent;
        return GetUnitPortraitVariant(unit, percent < 60f ? "_low" : percent > 120f ? "_high" : "");
    }

    private Texture2D GetUnitPortraitVariant(GameUnit unit, string variant)
    {
        string id = UnitPortraitKey(unit);
        var key = (id, variant);
        if (unitPortraitCache.TryGetValue(key, out Texture2D cached))
        {
            return cached;
        }

        Texture2D portrait = LoadUnitPortraitTexture(unit, id, variant);
        unitPortraitCache[key] = portrait;
        return portrait;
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
        if (itemIconCache.TryGetValue(itemId, out Texture2D cached) && cached) return cached;
        if (itemId.StartsWith(GemBlueprintItemRules.ItemIdPrefix, System.StringComparison.Ordinal))
            return null; // 宝石图纸由背包统一绘制。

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
