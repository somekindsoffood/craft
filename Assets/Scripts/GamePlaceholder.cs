using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class GamePlaceholder : MonoBehaviour
{
    private const float SidebarWidth = 360f;
    private const float BaseWorldScreenSpan = 3f;
    private const float BaseWorldWidth = 192f;
    private const float DefaultZoom = 4f;
    private const float MinZoom = 1f;
    private const float MaxZoom = 4f;
    private const float EdgeScrollZone = 34f;
    private const float EdgeScrollSpeed = 620f;
    private const float KeyboardScrollSpeed = 1200f;
    private const float KeyboardZoomSpeed = 1.8f;
    private const float BottomBarHeight = 64f;
    private const float TileMoveSeconds = 3f;
    private const int CityGarrisonMaxTeams = 16;
    private const int CityGarrisonTeamsPerPatrol = 10;

    private GeneratedWorld world;
    private WorldGenerationSettings settings;
    private WorldLocation selectedLocation;
    private int selectedRegionIndex = -1;
    private Vector2 regionListScroll;
    private Vector2Int currentTile;
    private Vector2 displayPos;
    private List<Vector2Int> movePath;
    private Vector2Int moveFromTile;
    private Vector2Int moveToTile;
    private Vector2 stepFromPos;
    private Vector2 stepToPos;
    private float stepStartTime;
    private bool isMoving;
    private string playerName;
    private InventorySystem inventory;
    private CharacterPartySystem party;
    private GameCharacter selectedCharacter;
    private PartySystem unitParty;
    private GameUnit selectedPartyUnit;
    private int teamPanelMode;
    private bool playerCompanySelected;
    private MapWarband selectedMapWarband;
    private readonly List<BattleEncounter> battleEncounters = new();
    private BattleEncounter selectedEncounter;
    private BattleEncounter sidebarSelectedEncounter;
    private bool battleViewOpen;
    private GameUnit selectedCatalogUnit;
    private UnitRace selectedCatalogRace;
    private bool catalogRaceExpanded = true;
    private bool showDetailedUnitInfo;
    private Vector2 catalogDetailScroll;
    private Vector2 characterListScroll;
    private Vector2 characterDetailScroll;
    private bool showCharacterProductionInfo;
    private bool showDetailedCharacterInfo;
    private ProductionSkillTreeType selectedProductionSkillTree = ProductionSkillTreeType.Forging;
    private string selectedProductionSkillNodeId;
    private Vector2 productionSkillTreeScroll;
    private string selectedBlueprintId;
    private string selectedBlacksmithBlueprintId;
    private Vector2 blueprintDetailScroll;
    private string craftNotice;
    private int selectedBattleReportIndex = -1;
    private Vector2 battleReportScroll;

    private Texture2D panelTexture;
    private Texture2D panelLightTexture;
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
    private Texture2D unitPortraitTexture;
    private readonly Dictionary<string, Texture2D> skillIconCache = new();
    private readonly Dictionary<string, Texture2D> unitPortraitCache = new();
    private readonly Dictionary<string, Texture2D> equipmentIconCache = new();
    private readonly Dictionary<int, Texture2D> blacksmithProgressRingCache = new();
    private bool settlementAssetLoaded;
    private GUIStyle headingStyle;
    private GUIStyle labelStyle;
    private GUIStyle smallStyle;
    private GUIStyle materialStyle;
    private GUIStyle buttonStyle;
    private GUIStyle mapLabelStyle;
    private GUIStyle playerLabelStyle;
    private GUIStyle tabStyle;
    private GUIStyle activeTabStyle;
    private GUIStyle catalogRowStyle;
    private GUIStyle catalogActiveRowStyle;

    private Vector2 pan;
    private Vector2 dragStart;
    private Vector2 guiMousePosition;
    private bool hasGuiMousePosition;
    private float zoom = DefaultZoom;
    private bool dragging;
    private bool dragMoved;
    private Vector2 pressPosition;
    private bool centeredOnPlayer;
    private string notice = "Select a settlement or important location.";
    private float worldTimeSeconds;
    private int lastEconomyDay;
    private int lastFactionRecruitDay = -1;
    private int gold = 1000;
    private int missionExperience;
    private readonly Dictionary<WorldLocation, int> cityMissionReputation = new();
    private int activeBottomTab = -1;
    private Rect bottomBarRect;
    private Rect bottomPanelRect;

    private bool cityInterfaceOpen;
    private bool blacksmithInterfaceOpen;
    private int selectedBlacksmithFunction = -1;
    private BlacksmithWorkshopSystem blacksmithWorkshop;
    private int selectedBlacksmithEquipmentIndex;
    private string blacksmithNotice;
    private bool blacksmithToolPickerOpen;
    private int blacksmithWorkerPickerSlot = -1;
    private Vector2 blacksmithToolPickerScroll;
    private Vector2 blacksmithWorkerPickerScroll;
    private Vector2 blacksmithOperationScroll;
    private int activeBuildingIndex;
    private WorldLocation cityInterfaceLocation;
    private readonly Dictionary<WorldLocation, RecruitmentBuildingSystem> cityBuildingSystems = new();
    private readonly Dictionary<WorldLocation, TavernRecruitmentSystem> tavernSystems = new();
    private int selectedRecruitmentBuildingIndex = -1;
    private string buildNotice;
    private int recruitQuantity = 1;
    private int selectedTradingGoodIndex = -1;
    private string tradingNotice;
    private int selectedInventoryItemIndex = -1;
    private int selectedTavernRecruitIndex = -1;
    private RecruitKind tavernFilter = RecruitKind.Hero;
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
    private CampInstance campEncounterCooldown;
    private System.Random patrolRandom = new();
    private System.Random gatheringRandom = new();
    private readonly Dictionary<WorldLocation, int> cityPatrolSerials = new();
    private readonly Dictionary<MapWarband, int> patrolGatherDays = new();

    private enum SelectionTargetType { Player, Warband, Encounter, Location }

    private struct SelectionOption
    {
        public SelectionTargetType type;
        public string label;
        public MapWarband warband;
        public BattleEncounter encounter;
        public WorldLocation location;
    }

    private readonly List<SelectionOption> pendingSelectionOptions = new();
    private Rect selectionPopupRect;
    private Vector2 selectionPopupPosition;
    private static readonly Dictionary<int, Texture2D> regionSwatchCache = new();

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
        "查看当前城市拥有的建筑，并建造新的招募建筑。"
    };

    // 铁匠铺功能入口暂时只提供界面占位；具体功能会在后续系统中接入。
    private static readonly string[] BlacksmithFunctionNames =
    {
        "锻造", "制作", "加工", "镶嵌", "附魔", "装饰"
    };

    private void Awake()
    {
        CityEconomy.GameDayDurationSeconds = PlayerPrefs.GetInt("Craft.FastMode", 1) == 1
            ? CityEconomy.FastModeDayDurationSeconds
            : CityEconomy.NormalModeDayDurationSeconds;
        settings = WorldGenerationSettings.Load();
        world = ProceduralWorldGenerator.Generate(settings);
        gatheringRandom = new System.Random(settings.seed ^ unchecked((int)0x4b1d5a73));
        playerName = PlayerPrefs.GetString("Craft.PlayerName", "THE WAYFARERS");
        Vector2 spawnTile = FindPlayerSpawn();
        currentTile = new Vector2Int((int)spawnTile.x, (int)spawnTile.y);
        displayPos = TileCenter(spawnTile);
        inventory = new InventorySystem(2);
        AddStarterMaterials(inventory);
        party = new CharacterPartySystem();
        blacksmithWorkshop = new BlacksmithWorkshopSystem();
        selectedCharacter = party.SelectedCharacter;
        unitParty = new PartySystem();
        selectedPartyUnit = unitParty.SelectedUnit;

        SetupFactionsAndWarbands();
        campManager = new CampManager(world, mapWarbands, settings.seed);
        campManager.InitializeStartingCamps(0);
        missionManager = new MissionManager(world, mapWarbands, campManager,
            settings.seed ^ unchecked((int)0x13c5a9d1), 0);
        if (UnitRegistry.Units.Count > 0)
        {
            selectedCatalogUnit = UnitRegistry.Units[0];
            selectedCatalogRace = selectedCatalogUnit.race;
            unitPortraitTexture = MakeUnitPortrait(selectedCatalogUnit);
        }
        if (EquipmentRegistry.Definitions.Count > 0)
        {
            selectedBlueprintId = EquipmentRegistry.Definitions[0].id;
            selectedBlacksmithBlueprintId = EquipmentRegistry.Definitions[0].id;
        }

        panelTexture = MakeSolidTexture(new Color(0.035f, 0.043f, 0.041f, 0.99f));
        panelLightTexture = MakeSolidTexture(new Color(0.075f, 0.086f, 0.078f, 1f));
        accentTexture = MakeSolidTexture(new Color(0.72f, 0.55f, 0.23f, 1f));
        mapBackdropTexture = MakeSolidTexture(new Color(0.08f, 0.14f, 0.15f, 1f));
        navigationTexture = MakeSolidTexture(new Color(0.22f, 0.24f, 0.23f, 1f));
        navigationActiveTexture = MakeSolidTexture(new Color(0.38f, 0.39f, 0.36f, 1f));
        navigationDividerTexture = MakeSolidTexture(new Color(0.10f, 0.11f, 0.10f, 1f));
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

    private static void AddStarterMaterials(InventorySystem inventory)
    {
        if (inventory == null) return;

        // 汇总全部1阶武器/护甲图纸的需求，开局材料足够各制造一件基础装备。
        var starterMaterialAmounts = new Dictionary<string, int>();
        foreach (EquipmentDefinition definition in EquipmentRegistry.Definitions)
        {
            if (definition == null || definition.rank != 1 ||
                !BlacksmithFunctionRules.CanCraftBlueprint(BlacksmithFunction.Forging, definition))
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
            if (material != null) inventory.AddItem(material.ToInventoryItem(entry.Value));
        }

        // 六项铁匠铺功能各配发一个1阶工具，让玩家开局即可选择工具并开始基础加工。
        for (int index = 0; index < BlacksmithWorkshopSystem.FunctionCount; index++)
        {
            string toolId = BlacksmithFunctionRules.ToolId((BlacksmithFunction)index, 1);
            GameItem tool = ItemRegistry.CreateInstance(toolId);
            if (tool != null) inventory.AddItem(tool.ToInventoryItem());
        }
    }

    private void SetupFactionsAndWarbands()
    {
        var random = new System.Random(settings.seed ^ 0x5f3759df);

        // 为每个城市建立势力，并建立随机敌对关系；邪恶势力与所有势力敌对
        FactionRegistry.SetupWorldFactions(world, random);

        // 每个城市初始随机建造一个对应种族的 1 阶招募建筑
        SetupInitialCityBuildings(random);

        // 每个城市开局拥有 8 队满编 1 阶单位驻军
        SetupInitialCityGarrisons(random);

        // 在玩家出生地旁边放置一个邪恶势力战队（随机包含人类 1-7 阶单位各一个编队）
        MapWarband evilWarband = CreateRandomHumanWarband(
            FactionRegistry.Evil, "暗影掠夺团", random);
        evilWarband.tile = FindTileNearby(currentTile, 3, random);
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

    private MapWarband CreateRandomHumanWarband(Faction faction, string name, System.Random random)
    {
        var warband = new MapWarband($"warband_{mapWarbands.Count}", faction,
            currentTile, name);

        // 每个阶位的人类单位各随机选一个编队
        for (int rank = 1; rank <= 7; rank++)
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
            warband.members.Add(member);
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
        worldTimeSeconds += Time.deltaTime;
        TickDailyFactionIncome();
        TickFactionRecruitment();
        TickCityPatrols();
        TickPatrolMovement();
        int currentWorldDay = Mathf.FloorToInt(
            worldTimeSeconds / CityEconomy.GameDayDurationSeconds);
        TickPatrolGathering(currentWorldDay);
        campManager?.ProcessThroughDay(currentWorldDay);
        missionManager?.ProcessThroughDay(currentWorldDay);
        int missionPenalty = missionManager?.ConsumePendingGoldPenalty() ?? 0;
        if (missionPenalty > 0)
        {
            gold = Mathf.Max(0, gold - missionPenalty);
            notice = $"有任务已经过期，支付违约金 {missionPenalty} 金币。";
        }

        TickBattleEncounters();
        blacksmithWorkshop?.Tick(Time.deltaTime, inventory);
        // NPC/system events can remove a target without advancing the world day.
        // Revalidate after combat settlement so affected missions disappear
        // immediately while player-cleared missions remain turn-in ready.
        missionManager?.ValidateTargets();

        if (battleViewOpen) return;

        // 交战时停止移动（玩家棋子隐藏，由战斗标志表示）
        if (HasActivePlayerEncounter())
        {
            CancelMovement();
            return;
        }

        AdvanceMovement();

        if (!Application.isFocused || world == null || dragging || activeBottomTab >= 0 ||
            !hasGuiMousePosition)
        {
            return;
        }

        float sidebarWidth = Mathf.Min(SidebarWidth, Screen.width * 0.38f);
        float viewportWidth = Screen.width - sidebarWidth;
        Rect viewport = new Rect(0f, 0f, viewportWidth, Screen.height);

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
        if (mouse.x < 0f || mouse.x > viewportWidth || mouse.y < 0f || mouse.y > Screen.height)
        {
            return;
        }

        Vector2 movement = Vector2.zero;
        if (mouse.x <= EdgeScrollZone) movement.x += 1f;
        if (mouse.x >= viewportWidth - EdgeScrollZone) movement.x -= 1f;
        if (mouse.y <= EdgeScrollZone) movement.y += 1f;
        if (mouse.y >= Screen.height - EdgeScrollZone) movement.y -= 1f;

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
            var builtBuildings = new List<RecruitmentBuildingDefinition>();
            foreach (RecruitmentBuildingDefinition definition in
                     RecruitmentBuildingRegistry.FindByRace(location.race))
            {
                if (system.IsBuilt(definition.id)) builtBuildings.Add(definition);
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
                    if (garrison == null || garrison.members == null) continue;
                    foreach (GameUnit member in garrison.members)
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
                // 同时受城市驻军容量限制（初始最多容纳 16 队）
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

    /// <summary>统计某城市当前驻军占用的编队条目数（每一条目算一队，初始上限 16 队）。</summary>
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

    /// <summary>计算某单位类型在该城市还能补充的编队数量（含已有未满编条目空位与剩余队位）。</summary>
    private int GetCityGarrisonUnitRoom(WorldLocation location, GameUnit unit)
    {
        if (location == null || unit == null) return 0;

        int room = 0;
        foreach (MapWarband warband in GetCityGarrisonWarbands(location))
        {
            foreach (GameUnit member in warband.members)
            {
                if (member != null && member.id == unit.id)
                {
                    room += Mathf.Max(0, member.maxFormationCount - member.formationCount);
                }
            }
        }

        int teamRoom = Mathf.Max(0, CityGarrisonMaxTeams - GetCityGarrisonTeamCount(location));
        room += teamRoom * Mathf.Max(1, unit.maxFormationCount);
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
            if (warband == null || warband.members == null) continue;
            garrisonMembers.AddRange(warband.members);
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
        var members = new List<GameUnit>();
        for (int i = 0; i < squadCount; i++)
        {
            GameUnit entry = template.Copy();
            entry.formationCount = Mathf.Max(1, Mathf.CeilToInt(template.maxFormationCount * 0.35f));
            members.Add(entry);
        }

        var patrol = new MapWarband($"patrol_{mapWarbands.Count}", owner, location.tile,
            $"{location.name}城市巡逻队{patrolSerial}")
        {
            isPatrolSquad = true,
            homeLocation = location,
            members = members,
            displayPosition = TileCenter(location.tile),
            moveSecondsPerTile = 4f,
            patrolIdleUntil = Time.realtimeSinceStartup + patrolRandom.Next(2, 6)
        };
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

    private void TickPatrolGathering(int currentDay)
    {
        if (world == null) return;
        foreach (MapWarband patrol in mapWarbands)
        {
            if (patrol == null || !patrol.isPatrolSquad || patrol.homeLocation == null) continue;
            if (patrolGatherDays.TryGetValue(patrol, out int lastDay) && lastDay >= currentDay) continue;
            WorldLocation gatheringLocation = world.locations.Find(location =>
                location != null && location.type == WorldLocationType.Gathering &&
                location.tile == patrol.tile && location.gathering != null &&
                !location.gathering.IsDepleted);
            if (gatheringLocation == null) continue;
            GatheringResult result = GatheringLocationSystem.Gather(gatheringLocation.gathering,
                gatheringRandom);
            if (!result.success) continue;
            GatheringLocationSystem.AddToCityStockpile(result, patrol.homeLocation);
            patrolGatherDays[patrol] = currentDay;
        }
    }

    private void UpdatePatrolWarband(MapWarband patrol)
    {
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
        MapWarband warband = null;
        foreach (MapWarband existing in mapWarbands)
        {
            if (existing != null && !existing.isPatrolSquad &&
                existing.faction == owner && existing.tile == location.tile)
            {
                warband = existing;
                break;
            }
        }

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
        foreach (GameUnit member in warband.members)
        {
            if (member == null || member.id != unit.id) continue;
            int room = Mathf.Max(0, member.maxFormationCount - member.formationCount);
            if (room <= 0) continue;

            int fill = Mathf.Min(room, remaining);
            member.formationCount += fill;
            remaining -= fill;
            if (remaining <= 0) return;
        }

        // 剩余编队数按满编上限拆分为多个成员条目（可同时开启多个编队）；
        // 受城市驻军容量限制（初始最多容纳 16 队），不新增超过容量的条目
        int availableTeams = Mathf.Max(0, CityGarrisonMaxTeams - GetCityGarrisonTeamCount(location));
        bool firstEntry = true;
        while (remaining > 0 && availableTeams > 0)
        {
            int batch = Mathf.Min(remaining, Mathf.Max(1, unit.maxFormationCount));
            GameUnit entry = firstEntry ? unit : unit.Copy();
            firstEntry = false;
            entry.formationCount = batch;
            warband.members.Add(entry);
            remaining -= batch;
            availableTeams--;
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
        location.marketRefreshDay = currentDay;
    }

    private static int GetCityLevel(WorldLocation location)
    {
        return Mathf.Clamp(location == null ? 1 : location.prosperity / 1000, 1, 7);
    }

    private void GenerateMarketGoods(WorldLocation location, int level, System.Random rng)
    {
        var materialPool = new List<ItemDefinition>();
        foreach (ItemDefinition def in ItemRegistry.Definitions)
        {
            if (!def.IsTool) materialPool.Add(def);
        }

        var equipmentPool = new List<EquipmentDefinition>(EquipmentRegistry.Definitions);

        // 铁匠铺专用工具：每座城市市场至少提供当前城市等级对应的一组工具，
        // 让六类加工功能可以通过交易逐步解锁，而不会只存在于注册表中。
        int toolRank = Mathf.Clamp(level, 1, EquipmentQualityRules.MaxRank);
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
            AddConsumableGood(location, level, materialPool, rng);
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
        var consumables = pool.FindAll(d => d.type == ItemType.Potion || d.type == ItemType.Food);
        if (consumables.Count == 0) consumables = pool;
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
        if (world != null)
        {
            Destroy(world.texture);
            Destroy(world.grassTileTexture);
            Destroy(world.roadTexture);
        }
        Destroy(panelTexture);
        Destroy(panelLightTexture);
        Destroy(accentTexture);
        if (cityTexture != null)
        {
            if (settlementAssetLoaded) Resources.UnloadAsset(cityTexture);
            else Destroy(cityTexture);
        }
        Destroy(landmarkTexture);
        Destroy(gatheringTexture);
        Destroy(playerTexture);
        Destroy(productionCharacterTexture);
        Destroy(mapBackdropTexture);
        Destroy(navigationTexture);
        Destroy(navigationActiveTexture);
        Destroy(navigationDividerTexture);
        Destroy(unitPortraitTexture);
        foreach (Texture2D icon in skillIconCache.Values)
        {
            if (icon != null) Destroy(icon);
        }
        skillIconCache.Clear();
        foreach (Texture2D portrait in unitPortraitCache.Values)
        {
            if (portrait != null) Destroy(portrait);
        }
        unitPortraitCache.Clear();
        foreach (Texture2D icon in equipmentIconCache.Values)
        {
            if (icon != null) Destroy(icon);
        }
        equipmentIconCache.Clear();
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
        inventory?.Dispose();
    }

    private void OnGUI()
    {
        if (battleViewOpen)
        {
            return;
        }

        EnsureStyles();
        guiMousePosition = Event.current.mousePosition;
        hasGuiMousePosition = true;
        float sidebarWidth = Mathf.Min(SidebarWidth, Screen.width * 0.38f);
        Rect mapViewport = new Rect(0f, 0f, Screen.width - sidebarWidth, Screen.height);

        if (!centeredOnPlayer && mapViewport.width > 0f && mapViewport.height > 0f)
        {
            CenterOnPlayer(mapViewport);
            centeredOnPlayer = true;
        }

        float uiWidth = Screen.width - sidebarWidth;
        bottomBarRect = new Rect(0f, Screen.height - BottomBarHeight, uiWidth, BottomBarHeight);
        bottomPanelRect = new Rect(0f, 0f, uiWidth, Screen.height - BottomBarHeight);

        bool pointerOverOpenPanel = activeBottomTab >= 0 &&
                                    bottomPanelRect.Contains(Event.current.mousePosition);
        bool selectionPopupOpen = pendingSelectionOptions.Count > 0;
        if (!pointerOverOpenPanel && !bottomBarRect.Contains(Event.current.mousePosition) &&
            !cityInterfaceOpen && !selectionPopupOpen)
        {
            HandleMapInput(mapViewport);
        }
        ResolveWarbandEncounters();
        DrawMap(mapViewport);
        DrawSelectionPopup();
        DrawSidebar(new Rect(Screen.width - sidebarWidth, 0f, sidebarWidth, Screen.height));

        if (activeBottomTab == 1)
        {
            if (inventory != null && inventory.Draw(bottomPanelRect))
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
            DrawUnitCatalogPanel(bottomPanelRect);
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

        // The navigation bar is always the final layer, so an open panel cannot cover it.
        DrawBottomNavigation(bottomBarRect);

        // 城市交互界面作为最顶层覆盖层
        DrawCityInterface();
    }

    private void DrawMap(Rect viewport)
    {
        GUI.BeginGroup(viewport);
        GUI.DrawTexture(new Rect(0f, 0f, viewport.width, viewport.height), mapBackdropTexture);
        Rect mapRect = GetMapRect(viewport);
        GUI.DrawTexture(mapRect, world.texture, ScaleMode.StretchToFill, false);
        DrawHighResolutionTerrain(mapRect, viewport);
        if (world.roadTexture != null)
        {
            GUI.DrawTexture(mapRect, world.roadTexture, ScaleMode.StretchToFill, true);
        }
        if (world.regionTexture != null)
        {
            GUI.DrawTexture(mapRect, world.regionTexture, ScaleMode.StretchToFill, true);
        }

        foreach (WorldLocation location in world.locations)
        {
            Vector2 point = TileToMapPoint(location.tile, mapRect);
            Texture2D icon = location.IsSettlement ? cityTexture :
                location.type == WorldLocationType.Gathering ? gatheringTexture : landmarkTexture;
            float hexWidth = mapRect.width / world.width;
            float size = Mathf.Max(12f, hexWidth * 0.92f);
            Rect marker = PixelRect(point.x - size * 0.5f, point.y - size * 0.72f, size, size);

            GUI.DrawTexture(marker, icon, ScaleMode.StretchToFill, true);
            if (selectedLocation == location || marker.Contains(Event.current.mousePosition))
            {
                GUI.Label(PixelRect(point.x - 95f, marker.yMax + 2f, 190f, 24f), location.name, mapLabelStyle);
            }
        }

        DrawMapWarbands(mapRect);

        DrawBattleEncounters(mapRect);

        DrawPlayer(mapRect);
        DrawWorldTime(viewport);
        DrawMapVignette(viewport);
        GUI.EndGroup();
    }

    private void DrawHighResolutionTerrain(Rect mapRect, Rect viewport)
    {
        if (world.grassTileTexture == null || world.terrain == null) return;

        float tileWidth = ProceduralWorldGenerator.TerrainArtworkSize /
                          world.texture.width * mapRect.width;
        float tileHeight = ProceduralWorldGenerator.TerrainArtworkSize /
                           world.texture.height * mapRect.height;
        // The compact atlas already has enough source pixels for smaller
        // on-screen tiles. Switch to the 512 texture only when it adds visible
        // detail, which also avoids thousands of GUI submissions at world view.
        if (tileWidth < 48f || tileHeight < 48f) return;

        Rect visibleRect = new Rect(0f, 0f, viewport.width, viewport.height);
        float mapLeft = (visibleRect.xMin - mapRect.x) / mapRect.width * world.texture.width;
        float mapRight = (visibleRect.xMax - mapRect.x) / mapRect.width * world.texture.width;
        float mapTop = (1f - (visibleRect.yMin - mapRect.y) / mapRect.height) *
                       world.texture.height;
        float mapBottom = (1f - (visibleRect.yMax - mapRect.y) / mapRect.height) *
                          world.texture.height;
        float minMapX = Mathf.Min(mapLeft, mapRight) -
                        ProceduralWorldGenerator.TerrainArtworkSize * 0.5f;
        float maxMapX = Mathf.Max(mapLeft, mapRight) +
                        ProceduralWorldGenerator.TerrainArtworkSize * 0.5f;
        float minMapY = Mathf.Min(mapTop, mapBottom) -
                        ProceduralWorldGenerator.TerrainArtworkSize * 0.5f;
        float maxMapY = Mathf.Max(mapTop, mapBottom) +
                        ProceduralWorldGenerator.TerrainArtworkSize * 0.5f;
        int minX = Mathf.Clamp(Mathf.FloorToInt(
            (minMapX - ProceduralWorldGenerator.HexRadius) /
            ProceduralWorldGenerator.HexHorizontalStep), 0, world.width - 1);
        int maxX = Mathf.Clamp(Mathf.CeilToInt(
            (maxMapX - ProceduralWorldGenerator.HexRadius) /
            ProceduralWorldGenerator.HexHorizontalStep), 0, world.width - 1);

        var tiles = new List<(float depth, int x, int y)>();
        for (int x = minX; x <= maxX; x++)
        {
            float rowOffset = (x & 1) == 1 ? 0.5f : 0f;
            int minY = Mathf.Clamp(Mathf.FloorToInt(
                (minMapY - ProceduralWorldGenerator.HexRadius) /
                ProceduralWorldGenerator.HexVerticalStep - rowOffset), 0, world.height - 1);
            int maxY = Mathf.Clamp(Mathf.CeilToInt(
                (maxMapY - ProceduralWorldGenerator.HexRadius) /
                ProceduralWorldGenerator.HexVerticalStep - rowOffset), 0, world.height - 1);
            for (int y = minY; y <= maxY; y++)
            {
                if (world.terrain[y * world.width + x] != TerrainType.Plains) continue;
                Vector2 center = TileToMapPoint(new Vector2(x, y), mapRect);
                Rect tileRect = new Rect(center.x - tileWidth * 0.5f,
                    center.y - tileHeight * 0.5f, tileWidth, tileHeight);
                if (!tileRect.Overlaps(visibleRect)) continue;
                // GUI's vertical axis is opposite to the generated texture's
                // pixel axis, so larger logical rows are painted first.
                tiles.Add((y + ((x & 1) == 1 ? 0.5f : 0f), x, y));
            }
        }

        tiles.Sort((left, right) => right.depth.CompareTo(left.depth));
        foreach ((float _, int x, int y) in tiles)
        {
            Vector2 center = TileToMapPoint(new Vector2(x, y), mapRect);
            GUI.DrawTexture(new Rect(center.x - tileWidth * 0.5f,
                    center.y - tileHeight * 0.5f, tileWidth, tileHeight),
                world.grassTileTexture, ScaleMode.StretchToFill, true);
        }
    }

    private void DrawWorldTime(Rect viewport)
    {
        int days = Mathf.FloorToInt(worldTimeSeconds / CityEconomy.GameDayDurationSeconds);
        int daySeconds = Mathf.FloorToInt(worldTimeSeconds % CityEconomy.GameDayDurationSeconds);
        GUI.DrawTexture(new Rect(12f, 12f, 170f, 34f), panelLightTexture);
        GUI.DrawTexture(new Rect(12f, 12f, 4f, 34f), accentTexture);
        GUI.Label(new Rect(24f, 18f, 150f, 24f), $"第 {days} 天  {daySeconds} 秒", mapLabelStyle);
    }

    private void DrawSelectionPopup()
    {
        if (pendingSelectionOptions.Count == 0) return;

        // 如果点击了选择框外部，关闭
        if (Event.current.type == EventType.MouseDown && Event.current.button == 0 &&
            !selectionPopupRect.Contains(Event.current.mousePosition))
        {
            pendingSelectionOptions.Clear();
            return;
        }

        float popupWidth = 240f;
        float rowHeight = 40f;
        float popupHeight = 12f + pendingSelectionOptions.Count * (rowHeight + 6f);
        float popupX = Mathf.Clamp(selectionPopupPosition.x, 0f, Screen.width - popupWidth);
        float popupY = Mathf.Clamp(selectionPopupPosition.y, 0f, Screen.height - popupHeight);
        selectionPopupRect = new Rect(popupX, popupY, popupWidth, popupHeight);

        GUI.DrawTexture(selectionPopupRect, panelTexture);
        GUI.DrawTexture(new Rect(selectionPopupRect.x, selectionPopupRect.y, 3f, selectionPopupRect.height),
            accentTexture);
        GUI.Label(new Rect(selectionPopupRect.x + 12f, selectionPopupRect.y + 6f,
            selectionPopupRect.width - 24f, 20f), "选择目标", labelStyle);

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

    private void DrawBottomNavigation(Rect rect)
    {
        GUI.DrawTexture(rect, navigationTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f), accentTexture);
        float tabWidth = rect.width / 7f;
        DrawBottomTab(new Rect(rect.x, rect.y, tabWidth, rect.height), "队伍", 0);
        DrawBottomTab(new Rect(rect.x + tabWidth, rect.y, tabWidth, rect.height), "物品", 1);
        DrawBottomTab(new Rect(rect.x + tabWidth * 2f, rect.y, tabWidth, rect.height), "图纸", 2);
        DrawBottomTab(new Rect(rect.x + tabWidth * 3f, rect.y, tabWidth, rect.height), "单位", 3);
        DrawBottomTab(new Rect(rect.x + tabWidth * 4f, rect.y, tabWidth, rect.height), "任务", 4);
        DrawBottomTab(new Rect(rect.x + tabWidth * 5f, rect.y, tabWidth, rect.height), "战报", 5);
        DrawBottomTab(new Rect(rect.x + tabWidth * 6f, rect.y, tabWidth, rect.height), "地图", 6);
    }

    private void DrawBottomTab(Rect rect, string text, int tab)
    {
        if (activeBottomTab == tab)
        {
            GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 5f, rect.width - 6f, rect.height - 8f),
                navigationActiveTexture);
        }

        if (tab > 0)
        {
            GUI.DrawTexture(new Rect(rect.x, rect.y + 12f, 1f, rect.height - 24f), navigationDividerTexture);
        }

        bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        GUI.Label(rect, text, activeBottomTab == tab ? activeTabStyle : tabStyle);
        if (clicked)
        {
            SetActiveBottomTab(tab);
        }
    }

    private void SetActiveBottomTab(int tab)
    {
        if (tab < -1 || tab > 6)
        {
            return;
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
        activeBottomTab = tab;
    }

    private void CloseBottomTab(int tab)
    {
        if (tab == 1)
        {
            inventory?.CloseDrag();
        }
    }

    private void DrawActiveMissionsPanel(Rect rect)
    {
        Rect panel = new Rect(rect.x + 16f, rect.y + 16f, rect.width - 32f, rect.height - 32f);
        GUI.DrawTexture(panel, panelLightTexture);
        GUI.Label(new Rect(panel.x + 20f, panel.y + 14f, panel.width - 40f, 30f),
            "进行中的任务", headingStyle);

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
        GUI.DrawTexture(rect, panelTexture);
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
        GUI.DrawTexture(rect, panelTexture);
        if (mission == null)
        {
            GUI.Label(new Rect(rect.x + 16f, rect.y + 16f, rect.width - 32f, 44f),
                "选择左侧任务查看目标与进度。", smallStyle);
            return;
        }

        GUI.Label(new Rect(rect.x + 18f, rect.y + 12f, rect.width - 36f, 32f),
            mission.title, headingStyle);
        GUI.Label(new Rect(rect.x + 18f, rect.y + 52f, rect.width - 36f, 22f),
            $"发布城市：{mission.publisher?.name ?? "未知城市"}  /  类型：{mission.TypeLabel}  /  阶位：{mission.rank}",
            smallStyle);
        GUI.Label(new Rect(rect.x + 18f, rect.y + 80f, rect.width - 36f, 48f),
            mission.RequirementLabel, smallStyle);

        bool hasWorldTarget = mission.type == MissionType.ClearCamp || mission.type == MissionType.ClearTeam;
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
        GUI.DrawTexture(panel, panelLightTexture);
        GUI.Label(new Rect(panel.x + 20f, panel.y + 14f, panel.width - 40f, 30f), "世界地图", headingStyle);
        GUI.Label(new Rect(panel.x + 20f, panel.y + 48f, panel.width - 40f, 20f),
            "点击区域或地图上的城市查看信息", smallStyle);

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
            GUI.DrawTexture(mapRect, world.texture, ScaleMode.StretchToFill, false);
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

        float hexWidth = mapRect.width / Mathf.Max(1, world.width);
        float markerSize = Mathf.Max(10f, hexWidth * 0.85f);
        foreach (WorldLocation location in world.locations)
        {
            Vector2 point = TileToMapPoint(location.tile, mapRect);
            Texture2D icon = location.IsSettlement ? cityTexture :
                location.type == WorldLocationType.Gathering ? gatheringTexture : landmarkTexture;
            Rect marker = PixelRect(point.x - markerSize * 0.5f, point.y - markerSize * 0.72f,
                markerSize, markerSize);
            GUI.DrawTexture(marker, icon, ScaleMode.StretchToFill, true);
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
        GUI.DrawTexture(listRect, panelTexture);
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
        GUI.Label(new Rect(rect.x + 14f, rect.y + 12f, rect.width - 28f, 22f), "区域详情", labelStyle);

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

    private void DrawTeamPanel(Rect rect)
    {
        if (teamPanelMode == 0)
        {
            DrawCharacterPanel(rect);
        }
        else
        {
            DrawPartyUnitPanel(rect);
        }
    }

    private void DrawPartyUnitPanel(Rect rect)
    {
        Rect panel = new Rect(rect.x + 16f, rect.y + 16f, rect.width - 32f, rect.height - 32f);
        GUI.DrawTexture(panel, panelLightTexture);
        GUI.Label(new Rect(panel.x + 20f, panel.y + 14f, panel.width - 40f, 30f), "队伍", headingStyle);
        GUI.Label(new Rect(panel.x + 20f, panel.y + 45f, panel.width - 40f, 20f),
            unitParty == null
                ? "战斗单位"
                : $"战斗单位  {unitParty.Members.Count} 队  /  {unitParty.AliveCount} 存活", smallStyle);

        // 人物 / 战斗单位 切换
        Rect characterButton = new Rect(panel.x + 20f, panel.y + 70f, 130f, 30f);
        Rect unitButton = new Rect(characterButton.xMax + 8f, panel.y + 70f, 130f, 30f);
        if (DrawCatalogSelection(characterButton, "人物", teamPanelMode == 0))
        {
            teamPanelMode = 0;
        }
        if (DrawCatalogSelection(unitButton, "战斗单位", teamPanelMode == 1))
        {
            teamPanelMode = 1;
        }

        float contentTop = panel.y + 112f;
        float contentHeight = panel.yMax - contentTop - 16f;
        float listWidth = Mathf.Clamp(panel.width * 0.25f, 210f, 280f);
        Rect listRect = new Rect(panel.x + 16f, contentTop, listWidth, contentHeight);
        Rect inspectorRect = new Rect(listRect.xMax + 10f, contentTop,
            panel.xMax - listRect.xMax - 26f, contentHeight);

        DrawPartyUnitList(listRect);
        DrawPartyUnitInspector(inspectorRect);
    }

    private void DrawPartyUnitList(Rect rect)
    {
        GUI.DrawTexture(rect, panelTexture);
        GUI.Label(new Rect(rect.x + 12f, rect.y + 10f, rect.width - 24f, 22f), "战斗单位名单", labelStyle);

        if (unitParty == null || unitParty.Members.Count == 0)
        {
            GUI.Label(new Rect(rect.x + 14f, rect.y + 44f, rect.width - 28f, 40f),
                "当前战队没有战斗单位", smallStyle);
            return;
        }

        float top = rect.y + 42f;
        for (int index = 0; index < unitParty.Members.Count; index++)
        {
            GameUnit unit = unitParty.Members[index];
            Rect row = new Rect(rect.x + 10f, top, rect.width - 20f, 46f);
            if (DrawCatalogSelection(row,
                    $"{unit.displayName}    位阶 {unit.rank}", selectedPartyUnit == unit, true))
            {
                unitParty.Select(index);
                selectedPartyUnit = unitParty.SelectedUnit;
            }

            top += 52f;
        }
    }

    private void DrawPartyUnitInspector(Rect rect)
    {
        GUI.DrawTexture(rect, panelTexture);
        if (selectedPartyUnit == null)
        {
            GUI.Label(new Rect(rect.x + 20f, rect.y + 20f, rect.width - 40f, 28f),
                "没有可查看的战斗单位", labelStyle);
            return;
        }

        GUI.Label(new Rect(rect.x + 18f, rect.y + 12f, rect.width - 250f, 30f),
            selectedPartyUnit.displayName, headingStyle);
        GUI.Label(new Rect(rect.x + 18f, rect.y + 43f, rect.width - 250f, 20f),
            $"位阶 {selectedPartyUnit.rank}  /  {selectedPartyUnit.RaceLabel}", smallStyle);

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
            DrawDetailedCatalogUnit(body, selectedPartyUnit);
        }
        else
        {
            DrawCompactCatalogUnit(body, selectedPartyUnit);
        }
    }

    private void DrawCharacterPanel(Rect rect)
    {
        Rect panel = new Rect(rect.x + 16f, rect.y + 16f, rect.width - 32f, rect.height - 32f);
        GUI.DrawTexture(panel, panelLightTexture);
        GUI.Label(new Rect(panel.x + 20f, panel.y + 14f, panel.width - 40f, 30f), "队伍", headingStyle);
        GUI.Label(new Rect(panel.x + 20f, panel.y + 45f, panel.width - 40f, 20f),
            party == null
                ? "队伍人物"
                : $"人物  {party.AliveCount} / {party.Members.Count} 存活", smallStyle);

        // 人物 / 战斗单位 切换
        Rect characterButton = new Rect(panel.x + 20f, panel.y + 70f, 130f, 30f);
        Rect unitButton = new Rect(characterButton.xMax + 8f, panel.y + 70f, 130f, 30f);
        if (DrawCatalogSelection(characterButton, "人物", teamPanelMode == 0))
        {
            teamPanelMode = 0;
        }
        if (DrawCatalogSelection(unitButton, "战斗单位", teamPanelMode == 1))
        {
            teamPanelMode = 1;
        }

        float contentTop = panel.y + 112f;
        float contentHeight = panel.yMax - contentTop - 16f;
        float listWidth = Mathf.Clamp(panel.width * 0.33f, 320f, 400f);
        Rect listRect = new Rect(panel.x + 16f, contentTop, listWidth, contentHeight);
        Rect inspectorRect = new Rect(listRect.xMax + 10f, contentTop,
            panel.xMax - listRect.xMax - 26f, contentHeight);

        DrawCharacterList(listRect);
        DrawCharacterInspector(inspectorRect);
    }

    private void DrawCharacterList(Rect rect)
    {
        GUI.DrawTexture(rect, panelTexture);
        GUI.Label(new Rect(rect.x + 12f, rect.y + 10f, rect.width - 24f, 22f), "人物名单", labelStyle);

        if (party == null || party.Members.Count == 0)
        {
            GUI.Label(new Rect(rect.x + 14f, rect.y + 44f, rect.width - 28f, 40f),
                "当前队伍没有人物", smallStyle);
            return;
        }

        const float rowHeight = 88f;
        const float rowSpacing = 6f;
        Rect viewport = new Rect(rect.x + 8f, rect.y + 38f,
            rect.width - 16f, rect.height - 46f);
        float contentHeight = party.Members.Count * (rowHeight + rowSpacing) + 2f;
        Rect content = new Rect(0f, 0f, Mathf.Max(1f, viewport.width - 16f), contentHeight);
        characterListScroll = GUI.BeginScrollView(viewport, characterListScroll, content);

        for (int index = 0; index < party.Members.Count; index++)
        {
            GameCharacter character = party.Members[index];
            Rect row = new Rect(0f, index * (rowHeight + rowSpacing), content.width, rowHeight);
            bool isProductionCharacter = character.HasProductionProfession;
            if (DrawCatalogSelection(row, string.Empty, selectedCharacter == character, true))
            {
                if (party.Select(index))
                {
                    selectedCharacter = party.SelectedCharacter;
                }

                characterDetailScroll = Vector2.zero;
            }

            float nameLeft = row.x + 12f;
            if (isProductionCharacter)
            {
                Rect iconRect = new Rect(nameLeft, row.y + 6f, 22f, 22f);
                GUI.DrawTexture(iconRect, productionCharacterTexture, ScaleMode.ScaleToFit, true);
                GUI.Label(iconRect, new GUIContent(string.Empty, "生产人物"), GUIStyle.none);
                nameLeft = iconRect.xMax + 7f;
            }

            GUI.Label(new Rect(nameLeft, row.y + 5f, row.xMax - nameLeft - 10f, 23f),
                character.displayName, labelStyle);
            GUI.Label(new Rect(row.x + 12f, row.y + 31f, row.width - 24f, 34f),
                CharacterProfessionLabel(character), smallStyle);
            GUI.Label(new Rect(row.x + 12f, row.y + 66f, row.width - 24f, 18f),
                $"位阶 {character.rank}    {character.RaceLabel}", smallStyle);
        }

        GUI.EndScrollView();
    }

    private void DrawCharacterInspector(Rect rect)
    {
        GUI.DrawTexture(rect, panelTexture);
        if (selectedCharacter == null)
        {
            GUI.Label(new Rect(rect.x + 20f, rect.y + 20f, rect.width - 40f, 28f),
                "没有可查看的人物", labelStyle);
            return;
        }

        float headingLeft = rect.x + 18f;
        if (selectedCharacter.HasProductionProfession)
        {
            Rect iconRect = new Rect(headingLeft, rect.y + 14f, 24f, 24f);
            GUI.DrawTexture(iconRect, productionCharacterTexture, ScaleMode.ScaleToFit, true);
            GUI.Label(iconRect, new GUIContent(string.Empty, "生产人物"), GUIStyle.none);
            headingLeft = iconRect.xMax + 8f;
        }
        GUI.Label(new Rect(headingLeft, rect.y + 12f, rect.xMax - headingLeft - 18f, 30f),
            selectedCharacter.displayName, headingStyle);
        GUI.Label(new Rect(rect.x + 18f, rect.y + 43f, rect.width - 36f, 32f),
            CharacterProfessionLabel(selectedCharacter), smallStyle);
        GUI.Label(new Rect(rect.x + 18f, rect.y + 74f, rect.width - 36f, 20f),
            $"位阶 {selectedCharacter.rank}  /  {selectedCharacter.RaceLabel}", smallStyle);

        float modeWidth = Mathf.Min(130f, (rect.width - 54f) * 0.5f);
        Rect combatModeButton = new Rect(rect.x + 18f, rect.y + 101f, modeWidth, 32f);
        Rect productionModeButton = new Rect(combatModeButton.xMax + 8f, rect.y + 101f, modeWidth, 32f);
        if (DrawCatalogSelection(combatModeButton, "战斗属性", !showCharacterProductionInfo))
        {
            showCharacterProductionInfo = false;
        }
        if (DrawCatalogSelection(productionModeButton, "生产属性", showCharacterProductionInfo))
        {
            showCharacterProductionInfo = true;
        }

        GUI.DrawTexture(new Rect(rect.x + 18f, rect.y + 139f, rect.width - 36f, 1f),
            navigationDividerTexture);
        Rect body = new Rect(rect.x + 18f, rect.y + 147f, rect.width - 36f, rect.height - 163f);
        if (showCharacterProductionInfo)
        {
            DrawCharacterProductionInfo(body);
            return;
        }

        float detailHeaderHeight = 36f;
        float width = Mathf.Max(120f, body.width - 18f);
        GUI.Label(new Rect(body.x, body.y, width - 210f, 24f),
            "战斗属性", labelStyle);
        Rect compactButton = new Rect(body.x + width - 200f, body.y, 94f, 30f);
        Rect detailedButton = new Rect(body.x + width - 100f, body.y, 94f, 30f);
        if (DrawCatalogSelection(compactButton, "简略", !showDetailedCharacterInfo))
        {
            showDetailedCharacterInfo = false;
        }
        if (DrawCatalogSelection(detailedButton, "详细", showDetailedCharacterInfo))
        {
            showDetailedCharacterInfo = true;
        }

        string[] combatValues = showDetailedCharacterInfo
            ? new[]
            {
                $"名称：{selectedCharacter.displayName}",
                $"位阶：{selectedCharacter.rank}",
                $"种族：{selectedCharacter.RaceLabel}",
                $"等级：{selectedCharacter.level}",
                $"经验：{selectedCharacter.experience}",
                $"战斗职业：{selectedCharacter.profession}",
                $"生产职业：{ProductionProfessionLabel(selectedCharacter)}",
                $"生命力：{selectedCharacter.health}/{selectedCharacter.maxHealth}",
                $"士气：{selectedCharacter.morale}/{selectedCharacter.maxMorale}",
                $"攻击力：{selectedCharacter.attackPower}",
                $"魔攻力：{selectedCharacter.magicPower}",
                $"物防：{selectedCharacter.physicalDefense}",
                $"魔防：{selectedCharacter.magicDefense}",
                $"护盾：{selectedCharacter.shield}",
                $"物理减伤：{selectedCharacter.physicalDamageReduction}%",
                $"魔法减伤：{selectedCharacter.magicDamageReduction}%",
                $"攻击方式：{selectedCharacter.AttackMethodLabel}",
                $"攻击类型：{selectedCharacter.AttackTypeLabel}",
                $"攻击次数：{selectedCharacter.attackCount}",
                $"攻击目标数：{selectedCharacter.attackTargetCount}",
                $"攻击效率：{selectedCharacter.attackEfficiency}%",
                $"近战反击次数：{selectedCharacter.meleeCounterCount}",
                $"近战反击目标数：{selectedCharacter.meleeCounterTargetCount}",
                $"近战反击效率：{selectedCharacter.meleeCounterEfficiency}%",
                $"远程反击次数：{selectedCharacter.rangedCounterCount}",
                $"远程反击目标数：{selectedCharacter.rangedCounterTargetCount}",
                $"远程反击效率：{selectedCharacter.rangedCounterEfficiency}%",
                $"突破效率：{selectedCharacter.breakthroughEfficiency}%",
                $"守护效率：{selectedCharacter.guardEfficiency}%",
                $"位置：{selectedCharacter.PositionLabel}",
                $"攻击距离：{selectedCharacter.attackRange}",
                $"负伤率：{selectedCharacter.injuryRate}%"
            }
            : new[]
            {
                $"名称：{selectedCharacter.displayName}",
                $"位阶：{selectedCharacter.rank}",
                $"种族：{selectedCharacter.RaceLabel}",
                $"等级：{selectedCharacter.level}",
                $"经验：{selectedCharacter.experience}",
                $"战斗职业：{selectedCharacter.profession}",
                $"生产职业：{ProductionProfessionLabel(selectedCharacter)}",
                $"生命力：{selectedCharacter.health}/{selectedCharacter.maxHealth}",
                $"士气：{selectedCharacter.morale}/{selectedCharacter.maxMorale}",
                $"攻击力：{selectedCharacter.attackPower}",
                $"魔攻力：{selectedCharacter.magicPower}",
                $"物防：{selectedCharacter.physicalDefense}",
                $"魔防：{selectedCharacter.magicDefense}",
                $"护盾：{selectedCharacter.shield}",
                $"攻击方式：{selectedCharacter.AttackMethodLabel}",
                $"攻击类型：{selectedCharacter.AttackTypeLabel}",
                $"位置：{selectedCharacter.PositionLabel}",
                $"攻击距离：{selectedCharacter.attackRange}"
            };
        /*
         * Keep the compact and detailed modes in the same layout. Only the
         * number of rows changes; equipment and skills stay below the stats.
         */
        int combatRows = Mathf.CeilToInt(combatValues.Length / 2f);
        float combatGridHeight = combatRows * 24f;
        int equipmentColumns = Mathf.Max(1, Mathf.FloorToInt(width / 150f));
        int equipmentRows = Mathf.Max(1,
            Mathf.CeilToInt(selectedCharacter.EquipmentSlotCount / (float)equipmentColumns));
        float equipmentHeight = 34f + equipmentRows * 50f;
        float skillsHeight = 70f;
        float productionGridHeight = 48f;
        float productionTop = 42f + combatGridHeight + equipmentHeight +
            skillsHeight + 38f;
        float contentHeight = productionTop + productionGridHeight + 24f;
        Rect content = new Rect(0f, 0f, width, contentHeight);
        Rect detailBody = new Rect(body.x, body.y + detailHeaderHeight,
            body.width, Mathf.Max(1f, body.height - detailHeaderHeight));
        characterDetailScroll = GUI.BeginScrollView(detailBody, characterDetailScroll, content);

        GUI.Label(new Rect(0f, 0f, width, 24f), "战斗属性", labelStyle);
        DrawCatalogValues(new Rect(0f, 42f, width, combatGridHeight),
            combatValues, 2);

        float equipmentTop = 42f + combatGridHeight + 12f;
        DrawCharacterEquipmentSlots(new Rect(0f, equipmentTop, width, equipmentHeight),
            selectedCharacter, equipmentColumns);

        float skillsTop = equipmentTop + equipmentHeight + 10f;
        GUI.DrawTexture(new Rect(0f, skillsTop, width, 1f), navigationDividerTexture);
        GUI.Label(new Rect(0f, skillsTop + 8f, width, 22f), "战斗技能", labelStyle);
        GUI.Label(new Rect(0f, skillsTop + 34f, width, 32f),
            selectedCharacter.CombatSkillText, smallStyle);

        GUI.EndScrollView();
    }

    private static string CharacterProfessionLabel(GameCharacter character)
    {
        if (character == null) return string.Empty;
        return $"战斗：{character.profession} / 生产：{ProductionProfessionLabel(character)}";
    }

    private static string ProductionProfessionLabel(GameCharacter character)
    {
        if (character == null || !character.HasProductionProfession) return "无";
        return $"{character.productionProfession}（{character.ProductionProfessionTier}阶）";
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
            $"生产职业：{ProductionProfessionLabel(selectedCharacter)}  经验：{selectedCharacter.productionExperience}  {ProductionProgressLabel(selectedCharacter)}", labelStyle);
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

        Rect treeRect = new Rect(rect.x, tabTop + 44f, width,
            Mathf.Max(1f, rect.height - 102f));
        DrawProductionSkillTree(treeRect);
    }

    private void DrawProductionSkillTree(Rect rect)
    {
        ProductionSkillTreePage page = ProductionSkillTreeRegistry.Find(selectedProductionSkillTree);
        if (page == null)
        {
            GUI.Label(rect, "暂无生产技能树", smallStyle);
            return;
        }

        GUI.DrawTexture(rect, panelTexture);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 10f, rect.width - 28f, 24f),
            $"{page.displayName}技能树", labelStyle);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 34f, rect.width - 28f, 20f),
            "节点阶位对应该类别装备的前置阶位", smallStyle);

        Rect scrollRect = new Rect(rect.x + 12f, rect.y + 62f,
            Mathf.Max(1f, rect.width - 24f), Mathf.Max(1f, rect.height - 108f));
        const float branchLabelWidth = 88f;
        const float nodeWidth = 112f;
        const float nodeHeight = 62f;
        const float nodeGap = 14f;
        const float branchGap = 20f;
        int maxNodeCount = 1;
        foreach (ProductionSkillTreeBranch branch in page.branches)
        {
            maxNodeCount = Mathf.Max(maxNodeCount, branch.nodes.Count);
        }

        float contentWidth = branchLabelWidth + nodeWidth * maxNodeCount +
            nodeGap * (maxNodeCount - 1) + 24f;
        float contentHeight = page.branches.Count * (nodeHeight + branchGap) + 8f;
        Rect content = new Rect(0f, 0f, contentWidth, contentHeight);
        productionSkillTreeScroll = GUI.BeginScrollView(scrollRect, productionSkillTreeScroll, content);

        for (int branchIndex = 0; branchIndex < page.branches.Count; branchIndex++)
        {
            ProductionSkillTreeBranch branch = page.branches[branchIndex];
            float top = 8f + branchIndex * (nodeHeight + branchGap);
            GUI.Label(new Rect(0f, top + 18f, branchLabelWidth - 8f, 26f),
                branch.displayName, labelStyle);

            for (int nodeIndex = 0; nodeIndex < branch.nodes.Count; nodeIndex++)
            {
                ProductionSkillTreeNode node = branch.nodes[nodeIndex];
                float left = branchLabelWidth + nodeIndex * (nodeWidth + nodeGap);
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

                GUI.Label(new Rect(nodeRect.x + 6f, nodeRect.y + 5f,
                    nodeRect.width - 12f, 32f), node.displayName, smallStyle);
                string state = learned ? "已掌握" : available ? "可学习" : "锁定";
                GUI.Label(new Rect(nodeRect.x + 6f, nodeRect.yMax - 23f,
                    nodeRect.width - 12f, 18f), $"{node.TierLabel}  {state}", smallStyle);
            }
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
            string state = selectedCharacter.GetSkillLevel(selectedNode.id, SkillType.Production) > 0
                ? "已掌握"
                : prerequisiteMet ? "可学习" : "锁定";
            GUI.Label(new Rect(rect.x + 14f, rect.yMax - 40f, rect.width - 28f, 20f),
                $"{selectedNode.displayName}  /  {selectedNode.TierLabel}  /  前置：{prerequisite}  /  {state}",
                smallStyle);
        }
        else
        {
            GUI.Label(new Rect(rect.x + 14f, rect.yMax - 40f, rect.width - 28f, 20f),
                "选择一个节点查看前置条件", smallStyle);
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

    private void DrawCharacterEquipmentSlots(Rect rect, GameCharacter character, int columns)
    {
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 1f), navigationDividerTexture);
        GUI.Label(new Rect(rect.x, rect.y + 10f, rect.width, 22f),
            $"装备栏  {character.EquipmentSlotCount}    总武装度 {character.TotalArmamentPercent:0}%", labelStyle);

        float gridTop = rect.y + 38f;
        float slotWidth = rect.width / columns;
        for (int index = 0; index < character.EquipmentSlotCount; index++)
        {
            UnitEquipmentSlot slot = character.equipmentSlots[index];
            int column = index % columns;
            int row = index / columns;
            Rect slotRect = new Rect(
                rect.x + column * slotWidth,
                gridTop + row * 50f,
                slotWidth - 8f,
                42f);
            GUI.DrawTexture(slotRect, panelLightTexture);
            GUI.Label(new Rect(slotRect.x + 8f, slotRect.y + 3f, slotRect.width - 16f, 18f),
                $"栏位 {index + 1}  类型：{slot.TypeLabel}", smallStyle);
            string allowedText = slot.allowedNames != null && slot.allowedNames.Count > 0
                ? $"{slot.minRank}-{slot.maxRank}阶  最低{EquipmentQualityRules.Label(slot.minimumQuality)}  基准{EquipmentQualityRules.Label(slot.fullArmamentQuality)}  数量{slot.equippedQuantity}  {slot.armamentPercent:0}%"
                : $"{slot.minRank}-{slot.maxRank}阶  最低{EquipmentQualityRules.Label(slot.minimumQuality)}  基准{EquipmentQualityRules.Label(slot.fullArmamentQuality)}  数量{slot.equippedQuantity}  {slot.armamentPercent:0}%";
            GUI.Label(new Rect(slotRect.x + 8f, slotRect.y + 21f, slotRect.width - 16f, 18f),
                allowedText, smallStyle);
        }
    }

    private void DrawEquipmentCraftingPanel(Rect rect)
    {
        DrawEquipmentRecipePanel(rect);
    }

    private void DrawEquipmentRecipePanel(Rect rect)
    {
        Rect panel = new Rect(rect.x + 16f, rect.y + 16f, rect.width - 32f, rect.height - 32f);
        GUI.DrawTexture(panel, panelLightTexture);
        GUI.Label(new Rect(panel.x + 20f, panel.y + 14f, panel.width - 40f, 30f), "图纸", headingStyle);
        GUI.Label(new Rect(panel.x + 20f, panel.y + 45f, panel.width - 40f, 20f),
            $"已登记图纸  {EquipmentRegistry.Definitions.Count}", smallStyle);

        float contentTop = panel.y + 78f;
        float contentHeight = panel.yMax - contentTop - 16f;
        float listWidth = Mathf.Clamp(panel.width * 0.25f, 220f, 280f);
        Rect listRect = new Rect(panel.x + 16f, contentTop, listWidth, contentHeight);
        Rect inspectorRect = new Rect(listRect.xMax + 10f, contentTop,
            panel.xMax - listRect.xMax - 26f, contentHeight);

        DrawBlueprintList(listRect);
        DrawBlueprintInspector(inspectorRect);
    }

    private void DrawBlueprintList(Rect rect)
    {
        GUI.DrawTexture(rect, panelTexture);
        GUI.Label(new Rect(rect.x + 12f, rect.y + 10f, rect.width - 24f, 22f), "配方目录", labelStyle);

        float top = rect.y + 42f;
        foreach (EquipmentDefinition definition in EquipmentRegistry.Definitions)
        {
            Rect row = new Rect(rect.x + 10f, top, rect.width - 20f, 46f);
            bool selected = selectedBlueprintId == definition.id;
            if (DrawCatalogSelection(row,
                    $"{definition.displayName}    位阶 {definition.rank}", selected, true))
            {
                selectedBlueprintId = definition.id;
                blueprintDetailScroll = Vector2.zero;
                craftNotice = null;
            }

            top += 52f;
        }

        if (EquipmentRegistry.Definitions.Count == 0)
        {
            GUI.Label(new Rect(rect.x + 14f, top, rect.width - 28f, 40f), "暂无可用配方", smallStyle);
        }
    }

    private void DrawBlueprintInspector(Rect rect)
    {
        GUI.DrawTexture(rect, panelTexture);
        EquipmentDefinition definition = FindSelectedBlueprint();
        if (definition == null)
        {
            GUI.Label(new Rect(rect.x + 20f, rect.y + 20f, rect.width - 40f, 28f),
                "没有可查看的装备配方", labelStyle);
            return;
        }

        GUI.Label(new Rect(rect.x + 18f, rect.y + 12f, rect.width - 36f, 30f),
            definition.displayName, headingStyle);
        GUI.Label(new Rect(rect.x + 18f, rect.y + 45f, rect.width - 36f, 20f),
            $"{definition.TypeLabel}  /  位阶 {definition.rank}  /  {definition.QualityLabel}", smallStyle);

        Rect body = new Rect(rect.x + 18f, rect.y + 78f, rect.width - 36f, rect.height - 94f);
        float contentHeight = 470f + definition.craftRequirements.Count * 26f +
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
        DrawBlueprintValue(0f, propertyTop + 28f, "品质", definition.QualityLabel);
        DrawBlueprintValue(0f, propertyTop + 56f, "价值", definition.value.ToString());
        DrawBlueprintValue(propertyColumn, propertyTop + 28f, "符文片段", definition.runeFragments.ToString());
        DrawBlueprintValue(propertyColumn, propertyTop + 56f, "镶嵌凹槽", definition.socketCount.ToString());
        DrawBlueprintValue(0f, propertyTop + 84f, "强化部件", definition.enhancementPart.ToString());
        DrawBlueprintValue(propertyColumn, propertyTop + 84f, "装饰部位", definition.decorationPart.ToString());
        Color oldColor = GUI.color;
        GUI.color = definition.color;
        GUI.DrawTexture(new Rect(0f, propertyTop + 112f, 14f, 20f), accentTexture);
        GUI.color = oldColor;
        GUI.Label(new Rect(22f, propertyTop + 112f, propertyColumn - 28f, 20f),
            "显示颜色", smallStyle);

        float requirementTop = propertyTop + 140f;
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
                    int skillLevel = selectedCharacter == null
                        ? 0
                        : selectedCharacter.GetSkillLevel(requirement.id, SkillType.Production);
                    status = $"  [{(skillLevel >= requirement.level ? "满足" : "缺少")}]";
                }

                GUI.Label(new Rect(0f, lineTop, width, 22f),
                    $"{requirement.KindLabel}：{requirement.displayName}{levelText}{status}", smallStyle);
                lineTop += 26f;
            }
        }

        float materialTop = lineTop + 10f;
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
                    $"{material.displayName}  {available} / {material.amount}", smallStyle);
                lineTop += 26f;
            }
        }

        float craftTop = lineTop + 14f;
        if (GUI.Button(new Rect(0f, craftTop, Mathf.Min(220f, width), 42f), "打造装备", buttonStyle))
        {
            bool crafted = EquipmentCraftingSystem.TryCraft(definition.id, inventory,
                selectedCharacter, out _, out craftNotice);
            if (crafted) GrantProductionExperience(selectedCharacter,
                Mathf.Max(1, definition.rank) * 10);
        }

        if (!string.IsNullOrEmpty(craftNotice))
        {
            GUI.Label(new Rect(0f, craftTop + 50f, width, 44f), craftNotice, smallStyle);
        }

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
        GUI.DrawTexture(panel, panelLightTexture);
        GUI.Label(new Rect(panel.x + 20f, panel.y + 14f, panel.width - 40f, 30f), "战报", headingStyle);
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
        GUI.DrawTexture(rect, panelTexture);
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
        GUI.DrawTexture(rect, panelTexture);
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

    private void DrawUnitCatalogPanel(Rect rect)
    {
        Rect panel = new Rect(rect.x + 16f, rect.y + 16f, rect.width - 32f, rect.height - 32f);
        GUI.DrawTexture(panel, panelLightTexture);
        GUI.Label(new Rect(panel.x + 20f, panel.y + 14f, panel.width - 40f, 30f), "单位", headingStyle);
        GUI.Label(new Rect(panel.x + 20f, panel.y + 45f, panel.width - 40f, 20f),
            $"已注册单位  {UnitRegistry.Units.Count}", smallStyle);

        float contentTop = panel.y + 78f;
        float contentHeight = panel.yMax - contentTop - 16f;
        float listWidth = Mathf.Clamp(panel.width * 0.24f, 190f, 280f);
        Rect listRect = new Rect(panel.x + 16f, contentTop, listWidth, contentHeight);
        Rect inspectorRect = new Rect(listRect.xMax + 10f, contentTop,
            panel.xMax - listRect.xMax - 26f, contentHeight);

        DrawRegisteredUnitList(listRect);
        DrawRegisteredUnitInspector(inspectorRect);
    }

    private void DrawRegisteredUnitList(Rect rect)
    {
        GUI.DrawTexture(rect, panelTexture);
        GUI.Label(new Rect(rect.x + 12f, rect.y + 10f, rect.width - 24f, 22f), "单位目录", labelStyle);

        float top = rect.y + 38f;
        foreach (UnitRace race in System.Enum.GetValues(typeof(UnitRace)))
        {
            int count = CountRegisteredUnits(race);
            if (count == 0) continue;

            bool isSelectedRace = selectedCatalogRace == race;
            bool isExpanded = isSelectedRace && catalogRaceExpanded;
            Rect raceRect = new Rect(rect.x + 10f, top, rect.width - 20f, 36f);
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

                Rect unitRect = new Rect(rect.x + 28f, top, rect.width - 38f, 46f);
                if (DrawCatalogSelection(unitRect,
                        $"{unit.displayName}    位阶 {unit.rank}", selectedCatalogUnit == unit, true))
                {
                    SelectCatalogUnit(unit);
                }
                top += 52f;
            }
        }
    }

    private void DrawRegisteredUnitInspector(Rect rect)
    {
        GUI.DrawTexture(rect, panelTexture);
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
        DrawUnitPortrait(portrait);

        float infoLeft = portrait.xMax + 24f;
        float infoWidth = rect.xMax - infoLeft;
        GUI.Label(new Rect(infoLeft, rect.y, infoWidth, 24f), "基础属性", labelStyle);
        string[] values =
        {
            $"生命力：{unit.health}/{unit.maxHealth}",
            $"士气：{unit.morale}/{unit.maxMorale}",
            $"攻击力：{unit.attackPower}",
            $"魔攻力：{unit.magicPower}",
            $"物防：{unit.physicalDefense}",
            $"魔防：{unit.magicDefense}",
            $"护盾：{unit.shield}"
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

    private void DrawDetailedCatalogUnit(Rect rect, GameUnit unit)
    {
        Rect viewportPortrait = GetCatalogPortraitRect(rect);
        float portraitWidth = viewportPortrait.width;
        float infoWidth = rect.width - portraitWidth - 38f;
        int equipmentColumns = Mathf.Max(1, Mathf.FloorToInt(infoWidth / 150f));
        int equipmentRows = Mathf.CeilToInt(unit.EquipmentSlotCount / (float)equipmentColumns);
        float attributeHeight = 280f;
        float equipmentHeight = 34f + equipmentRows * 50f;
        float skillsTop = attributeHeight + equipmentHeight + 24f;
        float contentHeight = Mathf.Max(rect.height, skillsTop + 82f);
        Rect contentRect = new Rect(0f, 0f, rect.width - 18f, contentHeight);
        catalogDetailScroll = GUI.BeginScrollView(rect, catalogDetailScroll, contentRect);

        Rect portrait = new Rect(0f, 0f, portraitWidth, viewportPortrait.height);
        DrawUnitPortrait(portrait);

        float infoLeft = portrait.xMax + 20f;
        infoWidth = contentRect.xMax - infoLeft;
        string[] values =
        {
            $"名称：{unit.displayName}",
            $"位阶：{unit.rank}",
            $"种族：{unit.RaceLabel}",
            $"位置：{unit.PositionLabel}",
            $"生命力：{unit.health}/{unit.maxHealth}",
            $"士气：{unit.morale}/{unit.maxMorale}",
            $"攻击力：{unit.attackPower}",
            $"魔攻力：{unit.magicPower}",
            $"物防：{unit.physicalDefense}",
            $"魔防：{unit.magicDefense}",
            $"护盾：{unit.shield}",
            $"物理减伤：{unit.physicalDamageReduction}%",
            $"魔法减伤：{unit.magicDamageReduction}%",
            $"攻击方式：{unit.AttackMethodLabel}",
            $"攻击类型：{unit.AttackTypeLabel}",
            $"攻击次数：{unit.attackCount}",
            $"攻击目标数：{unit.attackTargetCount}",
            $"攻击效率：{unit.attackEfficiency}%",
            $"近战反击次数：{unit.meleeCounterCount}",
            $"近战反击目标数：{unit.meleeCounterTargetCount}",
            $"近战反击效率：{unit.meleeCounterEfficiency}%",
            $"远程反击次数：{unit.rangedCounterCount}",
            $"远程反击目标数：{unit.rangedCounterTargetCount}",
            $"远程反击效率：{unit.rangedCounterEfficiency}%",
            $"突破效率：{unit.breakthroughEfficiency}%",
            $"守护效率：{unit.guardEfficiency}%",
            $"攻击距离：{unit.attackRange}",
            $"负伤率：{unit.injuryRate}%"
        };
        DrawCatalogValues(new Rect(infoLeft, 0f, infoWidth, attributeHeight), values, 2);

        float equipmentTop = attributeHeight + 10f;
        DrawEquipmentSlots(new Rect(infoLeft, equipmentTop, infoWidth, equipmentHeight),
            unit, equipmentColumns, "装备栏");

        GUI.DrawTexture(new Rect(infoLeft, skillsTop, infoWidth, 1f), navigationDividerTexture);
        GUI.Label(new Rect(infoLeft, skillsTop + 10f, infoWidth, 22f), "技能", labelStyle);
        DrawSkillList(new Rect(infoLeft, skillsTop + 36f, infoWidth, 120f), unit);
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

        float rowHeight = 46f;
        for (int index = 0; index < groups.Count; index++)
        {
            List<GameSkill> group = groups[index];
            float top = rect.y + index * rowHeight;
            if (top > rect.yMax) break;

            Rect iconRect = new Rect(rect.x, top + 2f, 24f, 24f);
            GUI.DrawTexture(iconRect, GetSkillIcon(group[0]));

            float textLeft = iconRect.xMax + 10f;
            GUI.Label(new Rect(textLeft, top, rect.width - 26f, 20f),
                group[0].BaseName, labelStyle);

            var unlockParts = new List<string>();
            foreach (GameSkill skill in group)
            {
                if (!string.IsNullOrWhiteSpace(skill.unlockDescription))
                {
                    unlockParts.Add(skill.unlockDescription);
                }
            }

            string unlockText = unlockParts.Count == 0 ? string.Empty : string.Join("  /  ", unlockParts);
            GUI.Label(new Rect(textLeft, top + 20f, rect.width - 26f, 20f),
                unlockText, smallStyle);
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
                $"栏位 {index + 1}  类型：{slot.TypeLabel}", smallStyle);
            GUI.Label(new Rect(slotRect.x + 8f, slotRect.y + 21f, slotRect.width - 16f, 18f),
                $"{slot.minRank}-{slot.maxRank}阶  最低{EquipmentQualityRules.Label(slot.minimumQuality)}  基准{EquipmentQualityRules.Label(slot.fullArmamentQuality)}  数量{slot.equippedQuantity}  {slot.armamentPercent:0}%", smallStyle);
        }
    }

    private static Rect GetCatalogPortraitRect(Rect rect)
    {
        float portraitWidth = Mathf.Clamp(rect.width * 0.24f, 140f, 200f);
        float portraitHeight = Mathf.Min(rect.height - 12f, portraitWidth * 1.25f);
        return new Rect(rect.x, rect.y, portraitWidth, portraitHeight);
    }

    private void DrawUnitPortrait(Rect rect)
    {
        GUI.DrawTexture(rect, panelLightTexture);
        if (unitPortraitTexture != null)
        {
            GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 4f, rect.width - 8f, rect.height - 8f),
                unitPortraitTexture, ScaleMode.ScaleToFit, false);
        }
    }

    private void DrawCatalogValues(Rect rect, string[] values, int columns)
    {
        float columnWidth = rect.width / columns;
        int rows = Mathf.CeilToInt(values.Length / (float)columns);
        float rowHeight = Mathf.Min(24f, rect.height / Mathf.Max(1, rows));
        for (int index = 0; index < values.Length; index++)
        {
            int column = index / rows;
            int row = index % rows;
            GUI.Label(new Rect(rect.x + column * columnWidth, rect.y + row * rowHeight,
                columnWidth - 8f, rowHeight), values[index], smallStyle);
        }
    }

    private bool DrawCatalogSelection(Rect rect, string text, bool selected, bool alignLeft = false)
    {
        GUI.DrawTexture(rect, selected ? navigationActiveTexture : panelLightTexture);
        if (selected)
        {
            GUI.DrawTexture(new Rect(rect.x, rect.y, 3f, rect.height), accentTexture);
        }

        bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        GUIStyle style = alignLeft
            ? selected ? catalogActiveRowStyle : catalogRowStyle
            : selected ? activeTabStyle : tabStyle;
        GUI.Label(rect, text, style);
        return clicked;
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
        Destroy(unitPortraitTexture);
        unitPortraitTexture = MakeUnitPortrait(unit);
    }

    private void DrawMapWarbands(Rect mapRect)
    {
        foreach (MapWarband warband in mapWarbands)
        {
            if (warband == null || warband.faction == null) continue;
            if (warband.isGarrison) continue;

            Vector2 point = MapPointToScreen(
                warband.isPatrolSquad ? warband.displayPosition : TileCenter(warband.tile), mapRect);
            float size = Mathf.Max(12f, mapRect.width / world.width * 0.72f);
            Rect marker = PixelRect(point.x - size * 0.5f, point.y - size * 0.85f, size, size);
            GUI.color = warband.isCamp
                ? (warband.camp?.isElite == true
                    ? new Color(0.90f, 0.42f, 0.16f)
                    : new Color(0.74f, 0.28f, 0.16f))
                : warband.faction.color;
            GUI.DrawTexture(marker, playerTexture, ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
            string heroCount = warband.CharacterCount > 0 ? $"+{warband.CharacterCount}英雄" : "";
            GUI.Label(PixelRect(point.x - 140f, point.y + 2f, 280f, 24f),
                $"{warband.displayName} ({warband.FormationCount}{heroCount})", playerLabelStyle);
        }
    }

    private void DrawBattleEncounters(Rect mapRect)
    {
        foreach (BattleEncounter encounter in battleEncounters)
        {
            if (encounter == null || encounter.finished) continue;

            Vector2 point = MapPointToScreen(TileCenter(encounter.tile), mapRect);
            float size = Mathf.Max(14f, mapRect.width / world.width * 0.82f);

            // 战斗动态：图标左右轻微摆动
            float wobble = Mathf.Sin(Time.realtimeSinceStartup * 8f) * 3f;

            // 左方图标（偏移到左侧）
            Rect leftMarker = PixelRect(point.x - size * 0.9f + wobble, point.y - size * 0.85f, size, size);
            GUI.color = new Color(0.3f, 0.62f, 0.5f, 0.95f);
            GUI.DrawTexture(leftMarker, playerTexture, ScaleMode.StretchToFill, true);

            // 右方图标（偏移到右侧）
            Rect rightMarker = PixelRect(point.x + size * 0.1f - wobble, point.y - size * 0.85f, size, size);
            GUI.color = new Color(0.78f, 0.32f, 0.28f, 0.95f);
            GUI.DrawTexture(rightMarker, playerTexture, ScaleMode.StretchToFill, true);
            GUI.color = Color.white;

            // 中央战斗图标（交错剑）
            GUI.Label(PixelRect(point.x - 14f, point.y - size * 0.85f, 28f, size), "⚔", playerLabelStyle);

            // 底部标签：双方 + 编队数量
            string label = $"{encounter.leftName} ({encounter.LeftFormationCount}) vs {encounter.rightName} ({encounter.RightFormationCount})";
            GUI.Label(PixelRect(point.x - 160f, point.y + 2f, 320f, 24f), label, playerLabelStyle);
        }
    }

    private void ResolveWarbandEncounters()
    {
        if (campEncounterCooldown != null &&
            (campEncounterCooldown.warband == null ||
             campEncounterCooldown.warband.tile != currentTile))
        {
            campEncounterCooldown = null;
        }

        // 玩家战队的当前位置即 currentTile（移动过程中仍视为原地块）
        for (int i = mapWarbands.Count - 1; i >= 0; i--)
        {
            MapWarband warband = mapWarbands[i];
            if (warband == null || warband.faction == null) continue;
            if (warband.camp != null && warband.camp == campEncounterCooldown) continue;

            // 敌对势力相遇于同一地块则发生战斗
            if (warband.tile == currentTile &&
                warband.faction.IsEnemy(FactionRegistry.PlayerFactionId))
            {
                mapWarbands.RemoveAt(i);
                if (warband.camp != null) warband.camp.isEngaged = true;
                if (selectedMapWarband == warband)
                {
                    selectedMapWarband = null;
                }
                StartBattleEncounter(warband);
                break;
            }
        }
    }

    private void StartBattleEncounter(MapWarband enemy)
    {
        missionManager?.MarkPlayerEngagement(enemy);
        GameWarband playerSide = BuildPlayerBattleWarband();
        GameWarband enemySide = BuildMapWarbandBattle(enemy);
        BattleRules rules = CreateBattleRules();
        int randomSeed = new System.Random(settings.seed ^ enemy.tile.x ^ enemy.tile.y).Next();

        var encounter = new BattleEncounter(playerSide, enemySide, rules, randomSeed, currentTile,
            enemy.camp, enemy);
        battleEncounters.Add(encounter);
        notice = enemy.isCamp
            ? $"你正在进攻 {enemy.displayName}！"
            : $"{enemy.faction.displayName} 的战队与你交战！";
    }

    private void TickBattleEncounters()
    {
        for (int i = battleEncounters.Count - 1; i >= 0; i--)
        {
            BattleEncounter encounter = battleEncounters[i];
            if (encounter == null) continue;

            if (encounter.finished)
            {
                ApplyPlayerCasualties(encounter);
                ResolveCampEncounter(encounter);
                battleEncounters.RemoveAt(i);
                continue;
            }

            encounter.Tick();
        }
    }

    /// <summary>战斗结束后，将战损结果应用到玩家的战队单位上。</summary>
    private void ApplyPlayerCasualties(BattleEncounter encounter)
    {
        if (encounter == null || unitParty == null) return;

        foreach (GameUnit unit in unitParty.Members)
        {
            if (unit == null) continue;
            if (!encounter.PlayerCasualties.TryGetValue(unit.id, out var casualty)) continue;

            unit.formationCount = Mathf.Max(0, casualty.remaining);
            unit.injuredCount = Mathf.Max(0, casualty.injured);
        }

        if (party == null) return;
        foreach (GameCharacter character in party.Members)
        {
            if (character == null ||
                !encounter.PlayerCasualties.TryGetValue(character.id, out var casualty)) continue;
            if (casualty.remaining <= 0) character.health = 0;
        }
    }

    private void ResolveCampEncounter(BattleEncounter encounter)
    {
        CampInstance camp = encounter?.SourceCamp;
        if (camp == null)
        {
            if (encounter?.SourceWarband != null &&
                encounter.resultStatus == BattleStatus.LeftVictory)
            {
                missionManager?.NotifyWarbandCleared(encounter.SourceWarband);
            }
            else if (encounter?.SourceWarband != null && !mapWarbands.Contains(encounter.SourceWarband))
            {
                mapWarbands.Add(encounter.SourceWarband);
                missionManager?.EndPlayerEngagement(encounter.SourceWarband);
            }
            return;
        }
        if (campManager == null) return;

        int currentDay = Mathf.FloorToInt(
            worldTimeSeconds / CityEconomy.GameDayDurationSeconds);
        if (encounter.resultStatus == BattleStatus.LeftVictory)
        {
            CampLootResult loot = campManager.ClearCamp(camp, inventory, currentDay);
            missionManager?.NotifyCampCleared(camp);
            campEncounterCooldown = null;
            if (selectedMapWarband == camp.warband) selectedMapWarband = null;
            if (loot == null)
            {
                notice = $"已清除 {camp.definition.displayName}。";
                return;
            }

            gold += loot.gold;
            string storageNote = loot.collectedStackCount < loot.materials.Count
                ? $"（背包仅装入 {loot.collectedStackCount}/{loot.materials.Count} 组）"
                : "";
            notice = $"已清除 {camp.definition.displayName}，获得 {loot.gold} 金币；" +
                $"{loot.Summary()}。材料总价值 {loot.actualMaterialValue}{storageNote}";
            encounter.Report?.AddLine($"战利品：{loot.gold} 金币；{loot.Summary()}。" +
                $"材料总价值 {loot.actualMaterialValue}{storageNote}");
            return;
        }

        missionManager?.EndPlayerEngagement(camp.warband);
        campManager.RestoreAfterBattle(camp, encounter.RightCasualties, currentDay);
        campEncounterCooldown = camp;
        notice = encounter.resultStatus == BattleStatus.Draw
            ? $"你未能清除 {camp.definition.displayName}，守军损失已保留。"
            : $"你被 {camp.definition.displayName} 击退，守军损失已保留。";
        encounter.Report?.AddLine("Camp 未被清除，存活守军及其损失已保留。");
    }

    /// <summary>玩家战队是否正处于一场未完成的交战中。</summary>
    private bool HasActivePlayerEncounter()
    {
        foreach (BattleEncounter encounter in battleEncounters)
        {
            if (encounter != null && !encounter.finished)
            {
                return true;
            }
        }

        return false;
    }

    private void OpenBattleView(BattleEncounter encounter)
    {
        if (encounter == null || encounter.Battle == null) return;

        selectedEncounter = encounter;
        battleViewOpen = true;
        GameObject battleObject = new GameObject("BattleScreen");
        BattleScreen screen = battleObject.AddComponent<BattleScreen>();
        screen.Attach(encounter, () => battleViewOpen = false);
    }

    private GameWarband BuildPlayerBattleWarband()
    {
        var warband = new GameWarband("player_battle", playerName);
        int characterCount = party?.Members.Count ?? 0;
        int unitCount = unitParty?.Members.Count ?? 0;
        warband.maxCombatFormationCount = Mathf.Max(10, characterCount + unitCount);
        if (party != null)
        {
            foreach (GameCharacter character in party.Members)
            {
                if (character != null && character.IsAlive && !character.IsInjured)
                {
                    warband.AddCharacter(character);
                }
            }
        }
        if (unitParty != null)
        {
            foreach (GameUnit unit in unitParty.Members)
            {
                if (unit != null && unit.formationCount > 0)
                {
                    warband.AddUnit(unit, unit.formationCount, unit.formationCount);
                }
            }
        }
        return warband;
    }

    private GameWarband BuildMapWarbandBattle(MapWarband source)
    {
        var warband = new GameWarband($"enemy_{source.id}", source.displayName);
        warband.maxCombatFormationCount = Mathf.Max(10,
            source.members.Count + (source.characters?.Count ?? 0));
        if (source.characters != null)
        {
            foreach (GameCharacter character in source.characters)
            {
                if (character != null && character.IsAlive && !character.IsInjured)
                {
                    warband.AddCharacter(character);
                }
            }
        }
        foreach (GameUnit unit in source.members)
        {
            if (unit != null) warband.AddUnit(unit, Mathf.Max(1, unit.formationCount),
                Mathf.Max(1, unit.formationCount));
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

    private void DrawPlayer(Rect mapRect)
    {
        // 交战时玩家棋子隐藏，由战斗标志表示交战状态
        if (HasActivePlayerEncounter())
        {
            return;
        }

        Vector2 point = MapPointToScreen(displayPos, mapRect);
        float size = Mathf.Max(12f, mapRect.width / world.width * 0.72f);
        Rect marker = PixelRect(point.x - size * 0.5f, point.y - size * 0.85f, size, size);
        GUI.DrawTexture(marker, playerTexture, ScaleMode.StretchToFill, true);

        int formationCount = unitParty == null ? 0 : unitParty.Members.Count;
        string label = $"{playerName} ({formationCount})";
        GUI.Label(PixelRect(point.x - 140f, point.y + 2f, 280f, 28f), label, playerLabelStyle);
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

    private void DrawSidebar(Rect rect)
    {
        GUI.DrawTexture(rect, panelTexture);
        GUI.DrawTexture(new Rect(rect.x, 0f, 4f, rect.height), accentTexture);
        float left = rect.x + 28f;
        float width = rect.width - 56f;

        GUI.Label(new Rect(left, 24f, width, 38f), "WORLD MAP", headingStyle);
        GUI.Label(new Rect(left, 64f, width, 24f),
            $"SEED {settings.seed}  /  {settings.SizeLabel}", smallStyle);
        GUI.Label(new Rect(left, 84f, width, 20f),
            $"ROAD CONNECTIONS  {world.roads.Count}", smallStyle);
        GUI.DrawTexture(new Rect(left, 102f, width, 1f), accentTexture);

        if (sidebarSelectedEncounter != null)
        {
            DrawEncounterDetailPanel(left, 126f, width, sidebarSelectedEncounter);
        }
        else if (playerCompanySelected)
        {
            DrawCompanyDetailPanel(left, 126f, width);
        }
        else if (selectedMapWarband != null)
        {
            DrawWarbandDetailPanel(left, 126f, width, selectedMapWarband);
        }
        else if (selectedLocation == null)
        {
            DrawCompanyPanel(left, 126f, width);
        }
        else if (selectedLocation.IsSettlement)
        {
            DrawSettlementPanel(left, 126f, width, selectedLocation);
        }
        else if (selectedLocation.type == WorldLocationType.Gathering)
        {
            DrawGatheringLocationPanel(left, 126f, width, selectedLocation);
        }
        else
        {
            DrawLandmarkPanel(left, 126f, width, selectedLocation);
        }

        GUI.Label(new Rect(left, rect.height - 120f, width, 24f),
            $"MAP SCALE  {Mathf.RoundToInt(zoom * 100f)}%", smallStyle);
        if (GUI.Button(new Rect(left, rect.height - 82f, width, 48f), "RETURN TO MAIN MENU", buttonStyle))
        {
            SceneManager.LoadScene("main_menu");
        }
    }

    private void DrawCompanyPanel(float left, float top, float width)
    {
        int formationCount = unitParty == null ? 0 : unitParty.Members.Count;
        GUI.Label(new Rect(left, top, width, 34f), playerName, headingStyle);
        GUI.Label(new Rect(left, top + 40f, width, 22f),
            $"MERCENARY COMPANY  ({formationCount})", smallStyle);
        DrawInfoBox(left, top + 86f, width, "Day 1", "12 crowns", "7 provisions");

        GUI.Label(new Rect(left, top + 188f, width, 30f), "MAP CONTROLS", labelStyle);
        GUI.Label(new Rect(left, top + 224f, width, 76f),
            "Left-click to interact. Right-click to move. Right-drag to pan and use the wheel to zoom.", smallStyle);

        string moveStatus = isMoving
            ? $"MOVING  {moveToTile.x}, {moveToTile.y}"
            : notice;
        GUI.Label(new Rect(left, top + 312f, width, 44f), moveStatus, smallStyle);
        DrawLegend(left, top + 330f, width);
    }

    private void DrawCompanyDetailPanel(float left, float top, float width)
    {
        int formationCount = unitParty == null ? 0 : unitParty.Members.Count;
        GUI.Label(new Rect(left, top, width, 34f), playerName, headingStyle);
        GUI.Label(new Rect(left, top + 40f, width, 22f),
            $"MERCENARY COMPANY  ({formationCount})", smallStyle);

        if (unitParty == null || unitParty.Members.Count == 0)
        {
            GUI.Label(new Rect(left, top + 86f, width, 40f), "当前战队没有战斗编队。", smallStyle);
            return;
        }

        DrawFormationGrid(left, top + 86f, width, unitParty.Members);
    }

    private void DrawWarbandDetailPanel(float left, float top, float width, MapWarband warband)
    {
        if (warband == null)
        {
            selectedMapWarband = null;
            return;
        }

        GUI.Label(new Rect(left, top, width, 34f), warband.displayName, headingStyle);
        GUI.Label(new Rect(left, top + 40f, width, 22f),
            $"隶属势力：{warband.faction.displayName}  ({warband.FormationCount})", smallStyle);

        float formationTop = top + 86f;
        if (warband.camp?.definition != null)
        {
            int currentDay = Mathf.FloorToInt(
                worldTimeSeconds / CityEconomy.GameDayDurationSeconds);
            CampInstance camp = warband.camp;
            GUI.Label(new Rect(left, top + 62f, width, 20f),
                $"{camp.definition.RaceLabel}  {camp.definition.rank}阶  " +
                $"{(camp.isElite ? "精英 Camp" : "普通 Camp")}  存续 {camp.AgeAt(currentDay)} 天",
                smallStyle);
            string heroes = camp.warband.characters.Count == 0
                ? "无英雄守军"
                : $"英雄：{string.Join("、", camp.warband.characters.ConvertAll(hero => hero.displayName))}";
            GUI.Label(new Rect(left, top + 82f, width, 20f), heroes, smallStyle);
            formationTop = top + 112f;
        }

        if (warband.members.Count == 0)
        {
            GUI.Label(new Rect(left, formationTop, width, 40f), "该战队没有战斗编队。", smallStyle);
            return;
        }

        DrawFormationGrid(left, formationTop, width, warband.members);
    }

    private void DrawFormationGrid(float left, float top, float width, IReadOnlyList<GameUnit> units)
    {
        if (units == null || units.Count == 0) return;

        const int columns = 5;
        const float cellWidth = 56f;
        const float cellHeight = 78f;
        float gapX = Mathf.Max(2f, (width - columns * cellWidth) / (columns - 1));

        for (int index = 0; index < units.Count; index++)
        {
            GameUnit unit = units[index];
            if (unit == null) continue;

            int column = index % columns;
            int row = index / columns;
            float cellLeft = left + column * (cellWidth + gapX);
            float cellTop = top + row * (cellHeight + 8f);

            Texture2D portrait = GetUnitPortrait(unit);
            GUI.DrawTexture(new Rect(cellLeft, cellTop, 40f, 50f), portrait, ScaleMode.StretchToFill, false);
            GUI.Label(new Rect(cellLeft, cellTop + 52f, cellWidth, 18f),
                unit.displayName, smallStyle);
            string countText = unit.injuredCount > 0
                ? $"{unit.formationCount}/{unit.TotalUnitCount}"
                : $"{unit.formationCount}/{unit.maxFormationCount}";
            GUI.Label(new Rect(cellLeft, cellTop + 70f, cellWidth, 16f),
                countText, smallStyle);
        }
    }

    private void DrawEncounterDetailPanel(float left, float top, float width, BattleEncounter encounter)
    {
        if (encounter == null)
        {
            sidebarSelectedEncounter = null;
            return;
        }

        GUI.Label(new Rect(left, top, width, 34f), "交战", headingStyle);
        GUI.Label(new Rect(left, top + 40f, width, 22f),
            $"{encounter.leftName} ({encounter.LeftFormationCount})  vs  {encounter.rightName} ({encounter.RightFormationCount})",
            smallStyle);
        GUI.Label(new Rect(left, top + 62f, width, 20f),
            encounter.finished ? "战斗已结束" : $"战斗进行中  第 {encounter.Round} 回合", smallStyle);

        // 进入战斗界面查看实时战况
        if (!encounter.finished)
        {
            if (GUI.Button(new Rect(left + width - 120f, top + 60f, 110f, 30f), "进入战斗", buttonStyle))
            {
                OpenBattleView(encounter);
            }
        }

        float sectionTop = top + 96f;

        // 左方战队
        GUI.DrawTexture(new Rect(left, sectionTop, width, 1f), navigationDividerTexture);
        GUI.Label(new Rect(left, sectionTop + 4f, width, 22f), $"⚔ {encounter.leftName}", labelStyle);
        if (encounter.LeftWarband != null)
        {
            DrawWarbandFormations(left, sectionTop + 28f, width, encounter.LeftWarband);
        }

        // 右方战队
        float rightTop = sectionTop + 28f + GetFormationGridHeight(encounter.LeftWarband) + 12f;
        GUI.DrawTexture(new Rect(left, rightTop, width, 1f), navigationDividerTexture);
        GUI.Label(new Rect(left, rightTop + 4f, width, 22f), $"⚔ {encounter.rightName}", labelStyle);
        if (encounter.RightWarband != null)
        {
            DrawWarbandFormations(left, rightTop + 28f, width, encounter.RightWarband);
        }
    }

    private int GetFormationGridHeight(GameWarband warband)
    {
        if (warband == null) return 0;
        int count = warband.CombatFormations.Count;
        if (count == 0) return 0;
        int rows = Mathf.CeilToInt(count / 5f);
        return rows * 86;
    }

    private void DrawWarbandFormations(float left, float top, float width, GameWarband warband)
    {
        if (warband == null || warband.CombatFormations.Count == 0)
        {
            GUI.Label(new Rect(left, top, width, 20f), "无编队", smallStyle);
            return;
        }

        const int columns = 5;
        const float cellWidth = 56f;
        const float cellHeight = 78f;
        float gapX = Mathf.Max(2f, (width - columns * cellWidth) / (columns - 1));

        int index = 0;
        foreach (WarbandEntry entry in warband.CombatFormations)
        {
            if (entry == null) continue;

            int column = index % columns;
            int row = index / columns;
            float cellLeft = left + column * (cellWidth + gapX);
            float cellTop = top + row * (cellHeight + 8f);

            GameUnit unit = entry.unit;
            if (unit == null) continue;

            Texture2D portrait = GetUnitPortrait(unit);
            GUI.DrawTexture(new Rect(cellLeft, cellTop, 40f, 50f), portrait, ScaleMode.StretchToFill, false);
            GUI.Label(new Rect(cellLeft, cellTop + 52f, cellWidth, 18f),
                unit.displayName, smallStyle);
            GUI.Label(new Rect(cellLeft, cellTop + 70f, cellWidth, 16f),
                $"x{entry.quantity}", smallStyle);
            index++;
        }
    }

    private void DrawSettlementPanel(float left, float top, float width, WorldLocation location)
    {
        int prosperity = location.prosperity;
        int population = 5200 + prosperity * 28;

        GUI.DrawTexture(new Rect(left, top, width, 92f), panelLightTexture);
        GUI.DrawTexture(new Rect(left + 8f, top + 4f, 84f, 84f),
            cityTexture);
        GUI.Label(new Rect(left + 100f, top + 14f, width - 114f, 34f),
            location.name.ToUpperInvariant(), headingStyle);
        GUI.Label(new Rect(left + 100f, top + 51f, width - 114f, 24f),
            $"{location.type.ToString().ToUpperInvariant()}  /  {location.RaceLabel}种族", smallStyle);

        Faction ownerFaction = FactionRegistry.Find(location.ownerFactionId);
        GUI.Label(new Rect(left, top + 116f, width, 24f),
            ownerFaction != null ? ownerFaction.displayName : "FREE SETTLEMENT", labelStyle);
        GUI.Label(new Rect(left, top + 148f, width, 24f),
            $"Population    {population:N0}    驻军 {GetCityGarrisonTeamCount(location)}/{CityGarrisonMaxTeams} 队" +
            (ownerFaction != null ? $"    国库 {ownerFaction.treasury:N0}" : ""), smallStyle);

        int stockpileQuantity = 0;
        int stockpileValue = 0;
        if (location.resourceStockpile != null)
        {
            foreach (CityResourceStack stack in location.resourceStockpile)
            {
                if (stack == null) continue;
                stockpileQuantity += Mathf.Max(0, stack.quantity);
                stockpileValue += Mathf.Max(0, stack.totalValue);
            }
        }
        GUI.Label(new Rect(left, top + 168f, width, 20f),
            $"城市资源库存：{stockpileQuantity} 件（价值约 {stockpileValue:N0}）", smallStyle);

        // 城市独立属性
        float attrTop = top + 196f;
        DrawCityAttribute(left, attrTop, width, "繁荣度", location.prosperity);
        DrawCityAttribute(left, attrTop + 34f, width, "军事传统", location.militaryTradition);
        DrawCityAttribute(left, attrTop + 68f, width, "工匠文化", location.craftsmanship);
        DrawCityAttribute(left, attrTop + 102f, width, "矿产发现度", location.mineralDiscovery);
        DrawCityAttribute(left, attrTop + 136f, width, "生态丰富度", location.ecologyRichness);
        DrawCityAttribute(left, attrTop + 170f, width, "魔法能量密度", location.magicDensity);
        DrawCityAttribute(left, attrTop + 204f, width, "稳定度", location.stability);

        // 驻军编队：像战队面板一样显示具体单位与编队
        float garrisonTop = attrTop + 238f;
        List<MapWarband> garrisonWarbands = GetCityGarrisonWarbands(location);
        var garrisonUnits = new List<GameUnit>();
        foreach (MapWarband garrison in garrisonWarbands)
        {
            if (garrison == null || garrison.members == null) continue;
            garrisonUnits.AddRange(garrison.members);
        }

        float actionTop;
        if (garrisonUnits.Count > 0)
        {
            GUI.DrawTexture(new Rect(left, garrisonTop, width, 1f), navigationDividerTexture);
            GUI.Label(new Rect(left, garrisonTop + 4f, width, 22f), "驻军编队", labelStyle);
            DrawFormationGrid(left, garrisonTop + 28f, width, garrisonUnits);
            int garrisonRows = Mathf.CeilToInt(garrisonUnits.Count / 5f);
            actionTop = garrisonTop + 28f + garrisonRows * 86 + 12f;
        }
        else
        {
            actionTop = attrTop + 248f;
        }

        bool playerAtCity = IsPlayerAtLocation(location);
        if (playerAtCity)
        {
            GUI.Label(new Rect(left, actionTop, width, 28f), "IN CITY", labelStyle);
            if (GUI.Button(new Rect(left, actionTop + 34f, width, 46f), "进入城市", buttonStyle))
            {
                OpenCityInterface(location);
            }
            GUI.Label(new Rect(left, actionTop + 90f, width, 66f), "玩家已到达城市，可进入城市进行建筑交互。", smallStyle);
        }
        else
        {
            GUI.Label(new Rect(left, actionTop, width, 28f), "SERVICES", labelStyle);
            GUI.Label(new Rect(left, actionTop + 34f, width, 66f),
                "到达城市后即可进入城市交互界面。", smallStyle);
        }
    }

    private void DrawCityAttribute(float left, float top, float width, string name, int value)
    {
        GUI.Label(new Rect(left, top, 90f, 20f), name, smallStyle);
        GUI.Label(new Rect(left + 94f, top, 40f, 20f), value.ToString(), labelStyle);
        DrawProgressBar(new Rect(left + 140f, top + 4f, 120f, 8f), value / 100f);
    }

    private bool IsPlayerAtLocation(WorldLocation location)
    {
        if (location == null) return false;
        return currentTile == location.tile;
    }

    private void OpenCityInterface(WorldLocation location)
    {
        cityInterfaceLocation = location;
        cityInterfaceOpen = true;
        blacksmithInterfaceOpen = false;
        selectedBlacksmithFunction = -1;
        selectedBlacksmithEquipmentIndex = 0;
        blacksmithNotice = null;
        CloseBlacksmithPickers();
        activeBuildingIndex = -1;
    }

    private void CloseCityInterface()
    {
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

        if (blacksmithInterfaceOpen)
        {
            DrawBlacksmithInterface();
            return;
        }

        Rect overlay = new Rect(0f, 0f, Screen.width, Screen.height);
        GUI.DrawTexture(overlay, panelTexture);
        GUI.DrawTexture(new Rect(overlay.x, overlay.y, overlay.width, 4f), accentTexture);

        // 接近全屏的城市界面
        float marginX = Mathf.Max(24f, Screen.width * 0.03f);
        float marginY = Mathf.Max(24f, Screen.height * 0.04f);
        float panelWidth = Screen.width - marginX * 2f;
        float panelHeight = Screen.height - marginY * 2f;
        Rect panel = new Rect(marginX, marginY, panelWidth, panelHeight);
        GUI.DrawTexture(panel, panelLightTexture);
        GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 2f), accentTexture);

        GUI.Label(new Rect(panel.x + 28f, panel.y + 20f, panel.width - 200f, 34f),
            cityInterfaceLocation.name.ToUpperInvariant(), headingStyle);
        GUI.Label(new Rect(panel.x + 28f, panel.y + 56f, panel.width - 200f, 22f),
            $"{cityInterfaceLocation.type.ToString().ToUpperInvariant()}  /  {cityInterfaceLocation.RaceLabel}种族",
            smallStyle);

        if (GUI.Button(new Rect(panel.x + panel.width - 140f, panel.y + 20f, 112f, 40f), "离开城市", buttonStyle))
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
        Rect overlay = new Rect(0f, 0f, Screen.width, Screen.height);
        GUI.DrawTexture(overlay, panelTexture);
        GUI.DrawTexture(new Rect(overlay.x, overlay.y, overlay.width, 4f), accentTexture);

        float marginX = Mathf.Max(24f, Screen.width * 0.05f);
        float marginY = Mathf.Max(24f, Screen.height * 0.05f);
        Rect panel = new Rect(marginX, marginY, Screen.width - marginX * 2f,
            Screen.height - marginY * 2f);
        GUI.DrawTexture(panel, panelLightTexture);
        GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 2f), accentTexture);

        if (blacksmithWorkshop == null)
        {
            GUI.Label(new Rect(panel.x + 28f, panel.y + 18f, panel.width - 56f, 34f),
                "铁匠铺", headingStyle);
            GUI.Label(new Rect(panel.x + 28f, panel.y + 96f, panel.width - 56f, 28f),
                "铁匠铺系统尚未初始化。", smallStyle);
            return;
        }

        bool baseGuiEnabled = GUI.enabled;
        if (selectedBlacksmithFunction >= 0)
        {
            GUI.enabled = false;
        }

        GUI.Label(new Rect(panel.x + 28f, panel.y + 18f, panel.width - 56f, 34f),
            "铁匠铺", headingStyle);
        GUI.Label(new Rect(panel.x + 28f, panel.y + 54f, panel.width - 56f, 22f),
            $"{cityInterfaceLocation?.name ?? "城市"}  /  工匠工作台", smallStyle);

        Rect functionArea = new Rect(panel.x + 28f, panel.y + 94f,
            panel.width - 56f, Mathf.Clamp(panel.height * 0.32f, 230f, 286f));
        float gap = 14f;
        float cardWidth = Mathf.Max(150f, (functionArea.width - gap * 2f) / 3f);
        float cardHeight = Mathf.Clamp((functionArea.height - gap) / 2f, 92f, 132f);
        for (int index = 0; index < BlacksmithFunctionNames.Length; index++)
        {
            int row = index / 3;
            int column = index % 3;
            Rect card = new Rect(functionArea.x + column * (cardWidth + gap),
                functionArea.y + row * (cardHeight + gap), cardWidth, cardHeight);
            // 总览始终保留在弹窗下方；弹窗打开时只保留卡片视觉，不让底层按钮抢事件。
            DrawBlacksmithFunctionCard(card, index, selectedBlacksmithFunction < 0);
        }

        Rect workspace = new Rect(panel.x + 28f, functionArea.yMax + 14f,
            panel.width - 56f, Mathf.Max(80f, panel.yMax - functionArea.yMax - 92f));
        DrawBlacksmithProgressOverview(workspace);

        // 铁匠铺内部的离开入口位于右下角，返回城市建筑列表。
        if (selectedBlacksmithFunction < 0 && GUI.Button(
            new Rect(panel.xMax - 154f, panel.yMax - 62f, 126f, 40f),
            "×  离开", buttonStyle))
        {
            blacksmithInterfaceOpen = false;
            selectedBlacksmithFunction = -1;
            activeBuildingIndex = -1;
        }

        GUI.enabled = baseGuiEnabled;

        if (selectedBlacksmithFunction >= 0)
        {
            Rect operationModal = new Rect(
                panel.x + panel.width * 0.055f,
                panel.y + panel.height * 0.055f,
                panel.width * 0.89f,
                panel.height * 0.89f);
            DrawBlacksmithModalBackdrop();
            bool modalGuiEnabled = GUI.enabled;
            if (blacksmithToolPickerOpen || blacksmithWorkerPickerSlot >= 0)
            {
                // 选择器打开时，工艺弹窗只作为背景显示，避免底层按钮抢事件。
                GUI.enabled = false;
            }
            DrawBlacksmithOperationInterface(operationModal,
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
    }

    /// <summary>
    /// 铁匠铺总览下半部分的六工艺进度看板。这里直接读取各工艺运行时队列，
    /// 因此在打开某一项工艺弹窗时，底层总览仍然能反映全部六项工艺的进度。
    /// </summary>
    private void DrawBlacksmithProgressOverview(Rect rect)
    {
        GUI.DrawTexture(rect, panelTexture);
        GUI.Label(new Rect(rect.x + 16f, rect.y + 12f, rect.width - 32f, 24f),
            "六项工艺进度", labelStyle);
        GUI.Label(new Rect(rect.x + 16f, rect.y + 36f, rect.width - 32f, 18f),
            "正在进行的加工会在完成后自动返回背包。", smallStyle);

        const float gap = 10f;
        float gridTop = rect.y + 62f;
        float gridWidth = rect.width - 32f;
        float cardWidth = Mathf.Max(170f, (gridWidth - gap * 2f) / 3f);
        float cardHeight = Mathf.Max(82f, (rect.yMax - gridTop - 14f - gap) / 2f);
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
            if (definition != null)
            {
                DrawBlacksmithCircularProgress(new Rect(row.x, row.y, 36f, 36f),
                    GetEquipmentIcon(definition), job.Progress);
            }
            GUI.Label(new Rect(row.x + 44f, row.y, row.width - 96f, 18f),
                job.DisplayName, smallStyle);
            GUI.Label(new Rect(row.xMax - 48f, row.y, 44f, 18f),
                job.ProgressLabel, smallStyle);
            GUI.Label(new Rect(row.x + 44f, row.y + 19f, row.width - 92f, 16f),
                $"{(job.IsBlueprintJob ? "制造" : "加工")} · {job.worker?.displayName ?? "未指定"}",
                smallStyle);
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
            equipmentIcon ?? panelLightTexture, ScaleMode.StretchToFill, false);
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
        GUI.DrawTexture(panel, panelLightTexture);
        GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 2f), accentTexture);
        GUI.Label(new Rect(panel.x + 24f, panel.y + 18f, panel.width - 300f, 34f),
            BlacksmithFunctionRules.Label(function), headingStyle);
        GUI.Label(new Rect(panel.x + 24f, panel.y + 54f, panel.width - 300f, 22f),
            $"{cityInterfaceLocation?.name ?? "城市"}  /  {BlacksmithFunctionRules.Label(function)}工作台",
            smallStyle);
        if (GUI.Button(new Rect(panel.xMax - 260f, panel.y + 20f, 112f, 38f), "‹ 关闭窗口", buttonStyle))
        {
            selectedBlacksmithFunction = -1;
            CloseBlacksmithPickers();
            return;
        }
        if (GUI.Button(new Rect(panel.xMax - 140f, panel.y + 20f, 112f, 38f), "× 离开铁匠铺", buttonStyle))
        {
            blacksmithInterfaceOpen = false;
            selectedBlacksmithFunction = -1;
            CloseBlacksmithPickers();
            activeBuildingIndex = -1;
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
        GUI.DrawTexture(rect, panelTexture);
        GUI.Label(new Rect(rect.x + 12f, rect.y + 12f, rect.width - 24f, 24f), "当前配置", labelStyle);

        GameItem selectedTool = blacksmithWorkshop.GetSelectedTool(function, inventory);
        Rect toolRect = new Rect(rect.x + 10f, rect.y + 48f, rect.width - 20f, 58f);
        GUI.DrawTexture(toolRect, panelLightTexture);
        GUI.Label(new Rect(toolRect.x + 8f, toolRect.y + 6f, toolRect.width - 16f, 18f), "使用工具", smallStyle);
        GUI.Label(new Rect(toolRect.x + 8f, toolRect.y + 26f, toolRect.width - 82f, 24f),
            selectedTool == null ? "未选择工具" : $"{selectedTool.displayName}（{selectedTool.rank}阶）",
            labelStyle);
        if (GUI.Button(new Rect(toolRect.xMax - 68f, toolRect.y + 17f, 58f, 30f), "选择", buttonStyle))
        {
            blacksmithToolPickerOpen = true;
            blacksmithToolPickerScroll = Vector2.zero;
            blacksmithNotice = null;
        }

        GUI.Label(new Rect(rect.x + 12f, rect.y + 120f, rect.width - 24f, 24f),
            $"操作人物（{blacksmithWorkshop.GetWorkers(function).Count}/{blacksmithWorkshop.GetUnlockedWorkerSlots(function)}）",
            labelStyle);
        IReadOnlyList<GameCharacter> workers = blacksmithWorkshop.GetWorkers(function);
        int slots = blacksmithWorkshop.GetUnlockedWorkerSlots(function);
        float top = rect.y + 150f;
        for (int index = 0; index < slots; index++)
        {
            GameCharacter worker = index < workers.Count ? workers[index] : null;
            Rect workerRect = new Rect(rect.x + 10f, top, rect.width - 20f, 48f);
            GUI.DrawTexture(workerRect, panelLightTexture);
            GUI.Label(new Rect(workerRect.x + 8f, workerRect.y + 5f, workerRect.width - 70f, 18f),
                worker == null ? $"人物栏 {index + 1}：空" : worker.displayName, smallStyle);
            GUI.Label(new Rect(workerRect.x + 8f, workerRect.y + 25f, workerRect.width - 70f, 17f),
                worker == null ? "点击选择工匠" : CharacterProfessionLabel(worker), smallStyle);
            if (GUI.Button(new Rect(workerRect.xMax - 58f, workerRect.y + 9f, 50f, 30f),
                worker == null ? "选择" : "更换", buttonStyle))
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

    private void DrawBlacksmithOperationItems(Rect rect, BlacksmithFunction function)
    {
        GUI.DrawTexture(rect, panelTexture);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 12f, rect.width - 28f, 24f),
            function == BlacksmithFunction.Forging || function == BlacksmithFunction.Crafting
                ? "可制造图纸" : "可进行操作的装备", labelStyle);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 38f, rect.width - 28f, 20f),
            "选择项目后加入下方加工队列。工具阶位必须不低于装备阶位。", smallStyle);

        float queueHeight = Mathf.Clamp(rect.height * 0.30f, 130f, 190f);
        Rect itemRect = new Rect(rect.x + 10f, rect.y + 68f, rect.width - 20f,
            rect.height - queueHeight - 82f);
        Rect queueRect = new Rect(rect.x + 10f, itemRect.yMax + 12f, rect.width - 20f, queueHeight);
        DrawBlacksmithOperationItemList(itemRect, function);
        DrawBlacksmithOperationQueue(queueRect, function);
    }

    private void DrawBlacksmithOperationItemList(Rect rect, BlacksmithFunction function)
    {
        GUI.DrawTexture(rect, panelLightTexture);
        bool blueprintMode = function == BlacksmithFunction.Forging ||
            function == BlacksmithFunction.Crafting;
        var blueprints = new List<EquipmentDefinition>();
        if (blueprintMode)
        {
            foreach (EquipmentDefinition definition in EquipmentRegistry.Definitions)
            {
                if (BlacksmithFunctionRules.CanCraftBlueprint(function, definition))
                {
                    blueprints.Add(definition);
                }
            }
        }
        List<InventoryItem> equipmentItems = blueprintMode ? null : GetBlacksmithEquipmentItems();
        int itemCount = blueprintMode ? blueprints.Count : equipmentItems.Count;

        const float gap = 10f;
        const float minCardWidth = 230f;
        const float blueprintCardHeight = 178f;
        const float equipmentCardHeight = 142f;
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
                blueprintMode ? "当前没有可制造图纸。" : "背包中没有可操作的装备。", smallStyle);
        }
        else if (blueprintMode)
        {
            for (int index = 0; index < blueprints.Count; index++)
            {
                EquipmentDefinition definition = blueprints[index];
                int column = index % columns;
                int row = index / columns;
                Rect card = new Rect(column * (cardWidth + gap),
                    10f + row * (cardHeight + gap), cardWidth, cardHeight);
                bool canUse = tool != null && tool.rank >= definition.rank;
                DrawBlacksmithBlueprintCard(card, definition, canUse);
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
                bool canUse = tool != null && tool.rank >= item.equipment.rank;
                DrawBlacksmithEquipmentCard(card, item, canUse, function);
            }
        }
        GUI.EndScrollView();
    }

    private void DrawBlacksmithBlueprintCard(Rect card, EquipmentDefinition definition, bool canUse)
    {
        GUI.DrawTexture(card, canUse ? panelTexture : navigationTexture);
        Texture2D icon = GetEquipmentIcon(definition);
        GUI.DrawTexture(new Rect(card.x + 10f, card.y + 10f, 64f, 64f), icon,
            ScaleMode.StretchToFill, false);
        GUI.Label(new Rect(card.x + 82f, card.y + 10f, card.width - 92f, 22f),
            definition.displayName, labelStyle);
        GUI.Label(new Rect(card.x + 82f, card.y + 36f, card.width - 92f, 20f),
            $"{definition.TypeLabel}  /  {definition.rank}阶 {definition.QualityLabel}", smallStyle);
        GUI.Label(new Rect(card.x + 10f, card.y + 80f, card.width - 20f, 50f),
            $"材料：{GetDefinitionMaterialSummary(definition)}", materialStyle);
        if (!canUse)
        {
            GUI.Label(new Rect(card.x + 10f, card.yMax - 32f, card.width - 112f, 22f),
                "需要更高阶工具", smallStyle);
        }
        else if (GUI.Button(new Rect(card.xMax - 98f, card.yMax - 38f, 88f, 30f),
            "加入队列", buttonStyle))
        {
            blacksmithWorkshop.TryEnqueueBlueprint(
                (BlacksmithFunction)selectedBlacksmithFunction, definition, inventory,
                out blacksmithNotice);
        }
    }

    private void DrawBlacksmithEquipmentCard(Rect card, InventoryItem item, bool canUse,
        BlacksmithFunction function)
    {
        EquipmentItem equipment = item.equipment;
        GUI.DrawTexture(card, canUse ? panelTexture : navigationTexture);
        EquipmentDefinition definition = EquipmentRegistry.Find(equipment.definitionId);
        GUI.DrawTexture(new Rect(card.x + 10f, card.y + 10f, 64f, 64f),
            GetEquipmentIcon(definition), ScaleMode.StretchToFill, false);
        GUI.Label(new Rect(card.x + 82f, card.y + 10f, card.width - 92f, 22f),
            equipment.displayName, labelStyle);
        GUI.Label(new Rect(card.x + 82f, card.y + 36f, card.width - 92f, 20f),
            $"{equipment.category}  /  {equipment.rank}阶 {equipment.QualityLabel}", smallStyle);
        GUI.Label(new Rect(card.x + 10f, card.y + 82f, card.width - 20f, 20f),
            $"数量：{item.quantity}", smallStyle);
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
        foreach (BlacksmithJob job in jobs)
        {
            if (job == null) continue;
            Rect row = new Rect(rect.x + 8f, top, rect.width - 16f, 38f);
            GUI.DrawTexture(row, panelTexture);
            GUI.Label(new Rect(row.x + 8f, row.y + 4f, row.width - 170f, 18f),
                $"{job.DisplayName}  /  {job.worker?.displayName ?? "未指定"}", smallStyle);
            DrawProgressBar(new Rect(row.x + 8f, row.y + 24f, row.width - 116f, 7f), job.Progress);
            GUI.Label(new Rect(row.xMax - 100f, row.y + 12f, 90f, 18f), job.ProgressLabel, smallStyle);
            top += 44f;
            if (top + 38f > rect.yMax) break;
        }
    }

    private void DrawBlacksmithToolPicker(BlacksmithFunction function)
    {
        DrawBlacksmithPickerBackground($"选择{BlacksmithFunctionRules.Label(function)}工具");
        IReadOnlyList<GameItem> tools = blacksmithWorkshop.GetAvailableTools(function, inventory);
        Rect body = new Rect(Screen.width * 0.18f, Screen.height * 0.16f,
            Screen.width * 0.64f, Screen.height * 0.64f);
        GUI.DrawTexture(body, panelLightTexture);
        GUI.Label(new Rect(body.x + 18f, body.y + 16f, body.width - 36f, 24f),
            "背包工具（其他物品已过滤）", labelStyle);
        float top = body.y + 52f;
        foreach (GameItem tool in tools)
        {
            Rect row = new Rect(body.x + 14f, top, body.width - 28f, 44f);
            bool selected = blacksmithWorkshop.GetSelectedTool(function, inventory)?.definitionId == tool.definitionId;
            GUI.DrawTexture(row, selected ? navigationActiveTexture : panelTexture);
            GUI.Label(new Rect(row.x + 10f, row.y + 5f, row.width - 180f, 20f),
                $"{tool.displayName}  /  {tool.rank}阶  /  {tool.ToolCapabilityLabel}", smallStyle);
            GUI.Label(new Rect(row.x + 10f, row.y + 25f, row.width - 180f, 16f),
                $"数量：{inventory.GetQuantity(tool.definitionId)}", smallStyle);
            if (GUI.Button(new Rect(row.xMax - 100f, row.y + 7f, 88f, 30f),
                selected ? "已选择" : "选择", buttonStyle))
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
        if (GUI.Button(new Rect(body.xMax - 110f, body.yMax + 14f, 96f, 36f), "取消", buttonStyle))
        {
            CloseBlacksmithPickers();
        }
    }

    private void DrawBlacksmithWorkerPicker(BlacksmithFunction function, int slotIndex)
    {
        DrawBlacksmithPickerBackground($"选择{BlacksmithFunctionRules.Label(function)}工匠");
        Rect body = new Rect(Screen.width * 0.18f, Screen.height * 0.14f,
            Screen.width * 0.64f, Screen.height * 0.70f);
        GUI.DrawTexture(body, panelLightTexture);
        GUI.Label(new Rect(body.x + 18f, body.y + 16f, body.width - 36f, 24f),
            "可用人物（已在其他工艺工作的角色不可选）", labelStyle);
        float top = body.y + 54f;
        IReadOnlyList<GameCharacter> currentWorkers = blacksmithWorkshop.GetWorkers(function);
        foreach (GameCharacter character in party.Members)
        {
            if (character == null || !character.IsAlive || !character.HasProductionProfession) continue;
            bool current = slotIndex < currentWorkers.Count && currentWorkers[slotIndex] == character;
            if (!current && blacksmithWorkshop.IsWorkerAssigned(character)) continue;
            Rect row = new Rect(body.x + 14f, top, body.width - 28f, 46f);
            GUI.DrawTexture(row, current ? navigationActiveTexture : panelTexture);
            GUI.Label(new Rect(row.x + 10f, row.y + 5f, row.width - 130f, 20f),
                character.displayName, smallStyle);
            GUI.Label(new Rect(row.x + 10f, row.y + 25f, row.width - 130f, 16f),
                CharacterProfessionLabel(character), smallStyle);
            if (GUI.Button(new Rect(row.xMax - 112f, row.y + 8f, 100f, 30f),
                current ? "当前人物" : "选择", buttonStyle))
            {
                if (!current) blacksmithWorkshop.ReplaceWorker(function, slotIndex, character, out blacksmithNotice);
                CloseBlacksmithPickers();
            }
            top += 52f;
        }
        if (GUI.Button(new Rect(body.xMax - 110f, body.yMax + 14f, 96f, 36f), "取消", buttonStyle))
        {
            CloseBlacksmithPickers();
        }
    }

    private void DrawBlacksmithPickerBackground(string title)
    {
        DrawBlacksmithModalBackdrop();
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, 4f), accentTexture);
        GUI.Label(new Rect(Screen.width * 0.18f, Screen.height * 0.08f, Screen.width * 0.64f, 32f),
            title, headingStyle);
    }

    private static void DrawBlacksmithModalBackdrop()
    {
        // 保留铁匠铺总览的轮廓，只压暗背景，突出当前弹窗。
        GUI.color = new Color(0f, 0f, 0f, 0.58f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    private void CloseBlacksmithPickers()
    {
        blacksmithToolPickerOpen = false;
        blacksmithWorkerPickerSlot = -1;
    }

    private string GetDefinitionMaterialSummary(EquipmentDefinition definition)
    {
        if (definition == null || definition.materialRequirements == null ||
            definition.materialRequirements.Count == 0) return "无";
        var values = new List<string>();
        foreach (EquipmentMaterialRequirement material in definition.materialRequirements)
        {
            if (material == null) continue;
            int available = inventory?.GetConsumableQuantity(material.id) ?? 0;
            string color = available < material.amount ? "#E36A6A" : "#AEB8A6";
            values.Add($"<color={color}>{material.displayName} {available}/{material.amount}</color>");
        }
        return string.Join("  ", values);
    }

    private void DrawBlacksmithFunctionCard(Rect card, int index, bool allowInput)
    {
        bool selected = selectedBlacksmithFunction == index;
        GUI.DrawTexture(card, selected ? navigationActiveTexture : panelTexture);
        GUI.DrawTexture(new Rect(card.x, card.y, card.width, 2f),
            selected ? accentTexture : navigationDividerTexture);

        // 图案资源尚未接入，先保留稳定尺寸的图标占位区域。
        Rect iconRect = new Rect(card.x + 16f, card.y + 18f, 58f, 58f);
        GUI.DrawTexture(iconRect, panelLightTexture);
        GUI.Label(iconRect, "图案", mapLabelStyle);
        GUI.Label(new Rect(card.x + 88f, card.y + 20f, card.width - 104f, 26f),
            BlacksmithFunctionNames[index], labelStyle);
        BlacksmithFunction function = (BlacksmithFunction)index;
        GameItem selectedTool = blacksmithWorkshop?.GetSelectedTool(function, inventory);
        IReadOnlyList<GameCharacter> workers = blacksmithWorkshop?.GetWorkers(function);
        int queueCount = blacksmithWorkshop?.GetQueue(function).Count ?? 0;
        GUI.Label(new Rect(card.x + 88f, card.y + 48f, card.width - 104f, card.height - 54f),
            $"工具：{(selectedTool == null ? "未选择" : $"{selectedTool.displayName}（{selectedTool.rank}阶）")}\n" +
            $"人物：{BuildBlacksmithWorkerNames(workers)}\n队列：{queueCount}", smallStyle);

        if (allowInput && GUI.Button(card, GUIContent.none, GUIStyle.none))
        {
            selectedBlacksmithFunction = index;
        }
    }

    private void DrawBlacksmithWorkspace(Rect rect, BlacksmithFunction function)
    {
        GUI.DrawTexture(rect, panelTexture);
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
        GUI.Label(new Rect(rect.x + 12f, top, rect.width - 24f, 20f), "可指定人物", smallStyle);
        top += 24f;
        IReadOnlyList<GameCharacter> currentWorkers = blacksmithWorkshop.GetWorkers(function);
        foreach (GameCharacter character in party.Members)
        {
            if (character == null || IsBlacksmithWorkerAssigned(currentWorkers, character)) continue;
            Rect candidate = new Rect(rect.x + 10f, top, rect.width - 20f, 28f);
            if (GUI.Button(candidate, $"{character.displayName}  /  {CharacterProfessionLabel(character)}",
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
                    $"{job.equipment.displayName}  /  {job.worker?.displayName ?? "未指定"}", smallStyle);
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

    private void DrawBuildingList(Rect rect)
    {
        GUI.DrawTexture(rect, panelTexture);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 10f, rect.width - 28f, 24f), "城市建筑", labelStyle);

        float top = rect.y + 46f;
        for (int index = 0; index < BuildingNames.Length; index++)
        {
            Rect row = new Rect(rect.x + 12f, top, rect.width - 24f, 44f);
            if (DrawCatalogSelection(row, BuildingNames[index], activeBuildingIndex == index, true))
            {
                activeBuildingIndex = index;
                if (index == 1)
                {
                    blacksmithInterfaceOpen = true;
                    selectedBlacksmithFunction = -1;
                }
            }
            top += 50f;
        }
    }

    private void DrawBuildingDetail(Rect rect)
    {
        GUI.DrawTexture(rect, panelTexture);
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
            $"任务刷新：每2-3天  /  可接取 {availableMissions.Count}  /  进行中 {acceptedMissions.Count}" +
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
        GUI.DrawTexture(rect, panelTexture);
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
        GUI.DrawTexture(rect, panelTexture);
        MissionInstance mission = selectedMission;
        if (mission == null || mission.publisher != cityInterfaceLocation)
        {
            GUI.Label(new Rect(rect.x + 14f, rect.y + 14f, rect.width - 28f, 40f),
                "选择一项任务查看详情。", smallStyle);
            return;
        }

        GUI.Label(new Rect(rect.x + 14f, rect.y + 10f, rect.width - 28f, 32f), mission.title, headingStyle);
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
            if (mission.type == MissionType.GarrisonEquipment || mission.type == MissionType.HeroEquipment)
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
        if (inventory == null) return "背包不可用。";
        int submitted = 0;
        foreach (InventoryItem item in inventory.GetItems())
        {
            if (item?.equipment == null || item.quantity <= 0) continue;
            EquipmentItem equipment = item.equipment;
            if (equipment.type != mission.equipmentType || equipment.rank != mission.requestedRank ||
                equipment.quality < mission.minimumQuality) continue;
            if (!string.IsNullOrWhiteSpace(mission.equipmentCategory) &&
                equipment.category != mission.equipmentCategory &&
                !equipment.displayName.Contains(mission.equipmentCategory)) continue;

            int remaining = Mathf.Max(0, mission.requestedQuantity - mission.submittedQuantity);
            int quantity = Mathf.Min(item.quantity, remaining);
            if (quantity <= 0) break;
            if (missionManager.SubmitEquipment(mission, equipment, quantity, inventory, out string message))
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
            "酒馆招募（英雄侧重战斗，工匠制造技能较强）", labelStyle);
        GUI.Label(new Rect(rect.x + 20f, rect.y + 140f, rect.width - 40f, 20f),
            $"金币：{gold}    种族：{location.RaceLabel}", smallStyle);

        if (GUI.Button(new Rect(rect.xMax - 160f, rect.y + 116f, 130f, 30f), "刷新候选", buttonStyle))
        {
            tavern.Refresh();
            selectedTavernRecruitIndex = -1;
            tavernNotice = "酒馆来了一批新的冒险者。";
        }

        float switchTop = rect.y + 162f;
        Rect heroButton = new Rect(rect.x + 20f, switchTop, 120f, 30f);
        Rect craftsmanButton = new Rect(heroButton.xMax + 8f, switchTop, 120f, 30f);
        if (DrawCatalogSelection(heroButton,
                $"英雄（{CountRecruits(tavern, RecruitKind.Hero)}）", tavernFilter == RecruitKind.Hero))
        {
            if (tavernFilter != RecruitKind.Hero)
            {
                tavernFilter = RecruitKind.Hero;
                selectedTavernRecruitIndex = -1;
            }
        }
        if (DrawCatalogSelection(craftsmanButton,
                $"工匠（{CountRecruits(tavern, RecruitKind.Craftsman)}）", tavernFilter == RecruitKind.Craftsman))
        {
            if (tavernFilter != RecruitKind.Craftsman)
            {
                tavernFilter = RecruitKind.Craftsman;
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

    private static int CountRecruits(TavernRecruitmentSystem tavern, RecruitKind kind)
    {
        int count = 0;
        if (tavern == null) return 0;
        foreach (TavernRecruit recruit in tavern.Recruits)
        {
            if (recruit != null && recruit.kind == kind) count++;
        }

        return count;
    }

    private static List<TavernRecruit> FilterRecruits(TavernRecruitmentSystem tavern, RecruitKind kind)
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
        GUI.DrawTexture(rect, panelTexture);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 6f, rect.width - 20f, 20f), "候选冒险者", labelStyle);

        if (candidates.Count == 0)
        {
            GUI.Label(new Rect(rect.x + 14f, rect.y + 44f, rect.width - 28f, 40f),
                "当前分类暂无候选人，点击右上角“刷新候选”。", smallStyle);
            return;
        }

        float rowHeight = 64f;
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
            string professionText =
                $"战斗：{character.profession} / 生产：{ProductionProfessionLabel(character)}";
            string label = $"[{recruit.TypeLabel}] {character.displayName}  {character.RaceLabel}  {professionText}  Lv.{character.level}\n" +
                           $"技能：{recruit.SkillSummary}\n" +
                           $"招募费用：{recruit.cost} 金币";
            if (DrawCatalogSelection(row, label, selectedTavernRecruitIndex == index, true))
            {
                selectedTavernRecruitIndex = index;
                tavernNotice = null;
            }
        }

        GUI.EndScrollView();
    }

    private void DrawTavernDetail(Rect rect, TavernRecruitmentSystem tavern, List<TavernRecruit> candidates)
    {
        GUI.DrawTexture(rect, panelTexture);
        if (selectedTavernRecruitIndex < 0 || selectedTavernRecruitIndex >= candidates.Count)
        {
            GUI.Label(new Rect(rect.x + 14f, rect.y + 14f, rect.width - 28f, 40f),
                "选择左侧候选人查看详细情报与技能。", smallStyle);
            return;
        }

        TavernRecruit recruit = candidates[selectedTavernRecruitIndex];
        GameCharacter character = recruit.character;
        if (character == null) return;

        GUI.Label(new Rect(rect.x + 14f, rect.y + 10f, rect.width - 28f, 30f),
            $"{character.displayName}（{recruit.TypeLabel}）", headingStyle);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 44f, rect.width - 28f, 20f),
            $"{character.RaceLabel} / 战斗：{character.profession} / 生产：{ProductionProfessionLabel(character)} / Lv.{character.level}",
            smallStyle);

        string[] combatValues =
        {
            $"生命力：{character.maxHealth}", $"士气：{character.maxMorale}",
            $"攻击力：{character.attackPower}", $"魔攻力：{character.magicPower}",
            $"物防：{character.physicalDefense}", $"魔防：{character.magicDefense}",
            $"护盾：{character.shield}", $"速度：{character.speed}",
            $"位置：{character.PositionLabel}", $"攻击距离：{character.attackRange}"
        };
        DrawCatalogValues(new Rect(rect.x + 14f, rect.y + 74f, rect.width - 28f, 64f),
            combatValues, 2);

        float detailTop = rect.y + 146f;
        Rect body = new Rect(rect.x + 14f, detailTop, rect.width - 28f,
            rect.yMax - detailTop - 70f);
        int combatCount = 0;
        int productionCount = 0;
        foreach (GameSkill skill in character.skills)
        {
            if (skill == null) continue;
            if (skill.type == SkillType.Combat) combatCount++;
            else if (skill.type == SkillType.Production) productionCount++;
        }

        float contentHeight = 24f + combatCount * 20f + 8f + 24f + productionCount * 20f + 12f;
        Rect content = new Rect(0f, 0f, body.width, contentHeight);
        tavernDetailScroll = GUI.BeginScrollView(body, tavernDetailScroll, content);

        GUI.Label(new Rect(0f, 0f, body.width, 22f), "战斗技能", labelStyle);
        float y = 24f;
        foreach (GameSkill skill in character.skills)
        {
            if (skill == null || skill.type != SkillType.Combat) continue;
            GUI.Label(new Rect(0f, y, body.width, 20f), skill.DisplayLabel, smallStyle);
            y += 20f;
        }
        y += 8f;
        GUI.Label(new Rect(0f, y, body.width, 22f), "制造技能", labelStyle);
        y += 24f;
        foreach (GameSkill skill in character.skills)
        {
            if (skill == null || skill.type != SkillType.Production) continue;
            GUI.Label(new Rect(0f, y, body.width, 20f), skill.DisplayLabel, smallStyle);
            y += 20f;
        }
        GUI.EndScrollView();

        Rect recruitButton = new Rect(rect.x + 14f, rect.yMax - 56f, 170f, 40f);
        if (GUI.Button(recruitButton, $"招募（{recruit.cost} 金币）", buttonStyle))
        {
            if (gold < recruit.cost)
            {
                tavernNotice = "金币不足，无法招募。";
            }
            else
            {
                gold -= recruit.cost;
                tavern.Recruit(recruit);
                party.Add(recruit.character);
                tavernNotice = $"已招募 {recruit.character.displayName}（{recruit.TypeLabel}），可在队伍中查看。";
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
        GUI.DrawTexture(rect, panelTexture);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 6f, rect.width - 20f, 20f), "我的背包", labelStyle);

        float slotSize = Mathf.Floor(Mathf.Min(48f,
            (rect.width - 24f) / InventorySystem.Columns,
            (rect.height - 200f) / InventorySystem.Rows));
        float gridWidth = slotSize * InventorySystem.Columns;
        float gridHeight = slotSize * InventorySystem.Rows;
        float gridLeft = rect.x + (rect.width - gridWidth) * 0.5f;
        float gridTop = rect.y + 34f;
        GUI.DrawTexture(new Rect(gridLeft - 5f, gridTop - 5f, gridWidth + 7f, gridHeight + 7f),
            inventory == null ? null : inventory.GridTexture);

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
                if (inventory != null)
                {
                    GUI.DrawTexture(new Rect(slotRect.x - 2f, slotRect.y - 2f,
                        slotRect.width + 4f, slotRect.height + 4f), inventory.SlotBorderTexture);
                    GUI.DrawTexture(slotRect,
                        selected || hovered ? inventory.SlotHoverTexture : inventory.SlotTexture);

                    InventoryItem item = inventory.GetSlot(inventory.CurrentPage, slot);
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
        if (GUI.Button(previous, "< 上一页", buttonStyle) && inventory != null)
        {
            inventory.ChangePage(-1);
        }
        if (GUI.Button(next, "下一页 >", buttonStyle) && inventory != null)
        {
            inventory.ChangePage(1);
        }
        if (inventory != null)
        {
            GUI.Label(new Rect(rect.x + (rect.width - 120f) * 0.5f, gridTop + gridHeight + 12f, 120f, 26f),
                $"PAGE {inventory.CurrentPage + 1} / {inventory.PageCount}", smallStyle);
        }

        float bottomTop = gridTop + gridHeight + 12f;
        GUI.DrawTexture(new Rect(rect.x + 10f, bottomTop - 8f, rect.width - 20f, 1f),
            navigationDividerTexture);
        InventoryItem selectedItem = inventory == null || selectedInventoryItemIndex < 0
            ? null
            : inventory.GetSlot(inventory.CurrentPage, selectedInventoryItemIndex);
        if (selectedItem != null)
        {
            int sellPrice = CalculateSellPrice(selectedItem);
            float lineTop = bottomTop + 2f;
            GUI.Label(new Rect(rect.x + 12f, lineTop, rect.width - 24f, 22f),
                selectedItem.displayName, labelStyle);
            lineTop += 26f;
            if (selectedItem.equipment != null)
            {
                EquipmentItem equipment = selectedItem.equipment;
                EquipmentDefinition equipmentDef = EquipmentRegistry.Find(equipment.definitionId);
                string equipmentTypeLabel = equipmentDef?.TypeLabel ?? "装备";
                GUI.Label(new Rect(rect.x + 12f, lineTop, rect.width - 24f, 20f),
                    $"类型：{equipmentTypeLabel}    位阶：Lv.{equipment.rank}", smallStyle);
                lineTop += 20f;
                GUI.Label(new Rect(rect.x + 12f, lineTop, rect.width - 24f, 20f),
                    $"品质：{equipment.QualityLabel}    价值：{equipment.value}", smallStyle);
                lineTop += 20f;
                if (equipment.socketCount > 0 || equipment.runeFragments > 0 ||
                    equipment.decorationPart > 0 || equipment.enhancementPart > 0)
                {
                    GUI.Label(new Rect(rect.x + 12f, lineTop, rect.width - 24f, 20f),
                        $"凹槽：{equipment.socketCount}    符文：{equipment.runeFragments}" +
                        $"    装饰：{equipment.decorationPart}    强化：{equipment.enhancementPart}", smallStyle);
                    lineTop += 20f;
                }
            }
            else if (selectedItem.item != null)
            {
                GameItem item = selectedItem.item;
                GUI.Label(new Rect(rect.x + 12f, lineTop, rect.width - 24f, 20f),
                    $"材质：{item.TypeLabel}    位阶：Lv.{item.rank}", smallStyle);
                lineTop += 20f;
                GUI.Label(new Rect(rect.x + 12f, lineTop, rect.width - 24f, 20f),
                    $"品质：{item.QualityLabel}    价值：{item.value}    数量：{selectedItem.quantity}", smallStyle);
                lineTop += 20f;
                if (item.IsTool)
                {
                    GUI.Label(new Rect(rect.x + 12f, lineTop, rect.width - 24f, 20f),
                        $"用途：{item.ToolCapabilityLabel}", smallStyle);
                    lineTop += 20f;
                }
            }
            GUI.Label(new Rect(rect.x + 12f, lineTop, rect.width - 24f, 20f),
                $"可售：{sellPrice} 金币", smallStyle);
            lineTop += 24f;
            if (GUI.Button(new Rect(rect.x + 12f, lineTop, Mathf.Min(160f, rect.width - 24f), 34f),
                "出售", buttonStyle))
            {
                SellInventoryItem(selectedItem);
            }
        }
        else
        {
            GUI.Label(new Rect(rect.x + 12f, bottomTop + 2f, rect.width - 24f, 40f),
                "选择一件背包物品出售。", smallStyle);
        }
    }

    private void DrawTradingSlotItem(Rect rect, InventoryItem item)
    {
        Color oldColor = GUI.color;
        GUI.color = item.color;
        GUI.DrawTexture(new Rect(rect.x + 7f, rect.y + 6f, rect.width - 14f, rect.height - 14f),
            inventory == null ? null : inventory.ItemTexture);
        GUI.color = oldColor;
        GUI.Label(new Rect(rect.x + 4f, rect.y + 3f, rect.width - 8f, rect.height - 6f),
            item.displayName.Substring(0, Mathf.Min(3, item.displayName.Length)).ToUpperInvariant(),
            smallStyle);
        if (item.quantity > 1)
        {
            GUI.Label(new Rect(rect.xMax - 22f, rect.yMax - 21f, 18f, 18f),
                item.quantity.ToString(), smallStyle);
        }
    }

    private void DrawTradingMarket(Rect rect)
    {
        GUI.DrawTexture(rect, panelTexture);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 6f, rect.width - 20f, 20f), "市场货架", labelStyle);

        List<MarketGood> goods = cityInterfaceLocation == null
            ? new List<MarketGood>()
            : cityInterfaceLocation.marketGoods;
        float slotSize = Mathf.Floor(Mathf.Min(48f,
            (rect.width - 24f) / InventorySystem.Columns,
            (rect.height - 200f) / InventorySystem.Rows));
        float gridWidth = slotSize * InventorySystem.Columns;
        float gridHeight = slotSize * InventorySystem.Rows;
        float gridLeft = rect.x + (rect.width - gridWidth) * 0.5f;
        float gridTop = rect.y + 34f;
        GUI.DrawTexture(new Rect(gridLeft - 5f, gridTop - 5f, gridWidth + 7f, gridHeight + 7f),
            inventory == null ? null : inventory.GridTexture);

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
            bool selected = selectedTradingGoodIndex == slot;
            bool hovered = slotRect.Contains(current.mousePosition);
            if (inventory != null)
            {
                GUI.DrawTexture(new Rect(slotRect.x - 2f, slotRect.y - 2f,
                    slotRect.width + 4f, slotRect.height + 4f), inventory.SlotBorderTexture);
                GUI.DrawTexture(slotRect,
                    selected || hovered ? inventory.SlotHoverTexture : inventory.SlotTexture);
            }

            if (slot < goods.Count)
            {
                MarketGood good = goods[slot];
                Color oldColor = GUI.color;
                GUI.color = good.isEquipment
                    ? new Color(0.80f, 0.70f, 0.45f)
                    : new Color(0.58f, 0.64f, 0.72f);
                GUI.DrawTexture(new Rect(slotRect.x + 7f, slotRect.y + 6f,
                    slotRect.width - 14f, slotRect.height - 14f),
                    inventory == null ? null : inventory.ItemTexture);
                GUI.color = oldColor;
                GUI.Label(new Rect(slotRect.x + 4f, slotRect.y + 3f,
                    slotRect.width - 8f, slotRect.height - 6f),
                    good.displayName.Substring(0, Mathf.Min(3, good.displayName.Length)).ToUpperInvariant(),
                    smallStyle);
                GUI.Label(new Rect(slotRect.x + 2f, slotRect.yMax - 20f,
                    slotRect.width - 4f, 18f), $"{good.price}", smallStyle);
            }

            if (current.type == EventType.MouseDown && current.button == 0 &&
                slotRect.Contains(current.mousePosition))
            {
                selectedTradingGoodIndex = slot < goods.Count ? slot : -1;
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
                if (def != null && (def.socketCount > 0 || def.runeFragments > 0 ||
                    def.decorationPart > 0 || def.enhancementPart > 0))
                {
                    GUI.Label(new Rect(rect.x + 12f, lineTop, rect.width - 24f, 20f),
                        $"凹槽：{def.socketCount}    符文：{def.runeFragments}" +
                        $"    装饰：{def.decorationPart}    强化：{def.enhancementPart}", smallStyle);
                    lineTop += 20f;
                }
            }
            else
            {
                ItemDefinition def = ItemRegistry.Find(selectedGood.definitionId);
                string typeLabel = def?.TypeLabel ?? "材料";
                GUI.Label(new Rect(rect.x + 12f, lineTop, rect.width - 24f, 20f),
                    $"材质：{typeLabel}    位阶：Lv.{selectedGood.rank}", smallStyle);
                lineTop += 20f;
            }
            string qualityLabel = selectedGood.isEquipment
                ? MarketQualityLabel(selectedGood.quality)
                : CampLootResult.QualityLabel((ItemQuality)selectedGood.quality);
            GUI.Label(new Rect(rect.x + 12f, lineTop, rect.width - 24f, 20f),
                $"品质：{qualityLabel}    数量：{selectedGood.quantity}", smallStyle);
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
            return Mathf.Max(1, Mathf.RoundToInt(
                item.equipment.value * QualityPriceFactor((int)item.equipment.quality)));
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
        if (item == null || inventory == null)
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

        if (inventory.RemoveItem(item))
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
        if (good == null || cityInterfaceLocation == null || inventory == null)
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
            EquipmentItem item = def.CreateInstance();
            item.SetQuality((EquipmentQuality)good.quality);
            if (inventory.AddItemToEnd(item.ToInventoryItem())) added = true;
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
            if (inventory.AddItemToEnd(item.ToInventoryItem(good.quantity))) added = true;
        }

        if (added)
        {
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
        GUI.DrawTexture(rect, panelTexture);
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
        GUI.DrawTexture(rect, panelTexture);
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

        if (GUI.Button(new Rect(rect.x + 16f, sliderTop + 84f,
            Mathf.Min(220f, rect.width - 32f), 42f), "招募", buttonStyle))
        {
            if (unit == null)
            {
                buildNotice = "无法招募该单位。";
            }
            else if (gold < totalCost)
            {
                buildNotice = "金币不足。";
            }
            else if (unitParty == null)
            {
                buildNotice = "战队不可用。";
            }
            else
            {
                gold -= totalCost;
                unit.formationCount = recruitQuantity;
                unit.injuredCount = 0;
                unitParty.AddUnit(unit);
                buildNotice = $"已招募 {recruitQuantity} 个 {selected.unitDisplayName}！";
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

        RecruitmentBuildingSystem system = GetOrCreateCityBuildingSystem(cityInterfaceLocation);
        GUI.Label(new Rect(rect.x + 20f, rect.y + 118f, rect.width - 40f, 24f),
            $"建筑区（{cityInterfaceLocation.RaceLabel}种族）", labelStyle);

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
        GUI.DrawTexture(rect, panelTexture);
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
        GUI.DrawTexture(rect, panelTexture);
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

            bool canBuild = system.CanBuild(building);
            string requirement = canBuild ? "可建造" : "建材不足/技能不足";
            GUI.Label(new Rect(row.x + 8f, row.y + 58f, row.width - 90f, 16f),
                requirement, smallStyle);

            if (canBuild && GUI.Button(new Rect(row.x + row.width - 80f, row.y + 56f, 72f, 20f), "建造", buttonStyle))
            {
                if (system.Build(building.id, inventory, selectedCharacter))
                {
                    buildNotice = $"成功建造 {building.buildingName}！";
                    GrantProductionExperience(selectedCharacter,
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
            Rect row = new Rect(rect.x + 20f, top, rect.width - 40f, 52f);
            bool selected = selectedBlacksmithBlueprintId == def.id;
            if (DrawCatalogSelection(row, $"{def.displayName}  位阶 {def.rank}  {def.QualityLabel}", selected, true))
            {
                selectedBlacksmithBlueprintId = def.id;
                craftNotice = null;
            }

            top += 58f;
            rowIndex++;
        }

        definition = EquipmentRegistry.Find(selectedBlacksmithBlueprintId);
        if (definition == null)
        {
            return;
        }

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
                $"{material.displayName}  {available} / {material.amount}", smallStyle);
            lineTop += 26f;
        }

        GUI.Label(new Rect(rect.x + 20f, lineTop + 4f, rect.width - 40f, 22f),
            $"制造时间：{definition.craftTimeSeconds} 秒", smallStyle);
        lineTop += 30f;

        if (GUI.Button(new Rect(rect.x + 20f, lineTop + 6f, Mathf.Min(200f, rect.width - 40f), 42f),
            "打造", buttonStyle))
        {
            bool crafted = EquipmentCraftingSystem.TryCraft(definition.id, inventory,
                selectedCharacter, out _, out craftNotice);
            if (crafted) GrantProductionExperience(selectedCharacter,
                Mathf.Max(1, definition.rank) * 10);
        }

        if (!string.IsNullOrEmpty(craftNotice))
        {
            GUI.Label(new Rect(rect.x + 20f, lineTop + 56f, rect.width - 40f, 44f),
                craftNotice, smallStyle);
        }
    }

    private void DrawLandmarkPanel(float left, float top, float width, WorldLocation location)
    {
        GUI.DrawTexture(new Rect(left, top, width, 92f), panelLightTexture);
        GUI.DrawTexture(new Rect(left + 16f, top + 18f, 54f, 54f), landmarkTexture);
        GUI.Label(new Rect(left + 86f, top + 14f, width - 100f, 52f),
            location.name.ToUpperInvariant(), headingStyle);
        GUI.Label(new Rect(left + 86f, top + 62f, width - 100f, 20f),
            location.type.ToString().ToUpperInvariant(), smallStyle);
        GUI.Label(new Rect(left, top + 126f, width, 68f),
            "An important location beyond the safety of civilized lands.", smallStyle);

        if (GUI.Button(new Rect(left, top + 218f, width, 46f), "SCOUT", buttonStyle))
            notice = "Scouting reveals defenders and possible rewards.";
        if (GUI.Button(new Rect(left, top + 276f, width, 46f), "ENTER LOCATION", buttonStyle))
            notice = "A battle or event scene will start here.";
        if (GUI.Button(new Rect(left, top + 334f, width, 46f), "LEAVE", buttonStyle))
            selectedLocation = null;
        GUI.Label(new Rect(left, top + 404f, width, 72f), notice, smallStyle);
    }

    private void DrawGatheringLocationPanel(float left, float top, float width, WorldLocation location)
    {
        GatheringLocationState state = location?.gathering;
        GatheringLocationDefinition definition = state?.Definition;
        if (state == null || definition == null)
        {
            GUI.Label(new Rect(left, top, width, 40f), "采集点数据无效", headingStyle);
            return;
        }

        GUI.DrawTexture(new Rect(left, top, width, 92f), panelLightTexture);
        GUI.DrawTexture(new Rect(left + 16f, top + 18f, 54f, 54f), gatheringTexture);
        GUI.Label(new Rect(left + 86f, top + 12f, width - 100f, 34f),
            definition.displayName, headingStyle);
        GUI.Label(new Rect(left + 86f, top + 53f, width - 100f, 22f),
            $"{definition.ResourceLabel}  /  {definition.rank}阶", smallStyle);
        GUI.Label(new Rect(left, top + 116f, width, 24f),
            $"资源丰富度：{state.RichnessLabel}（×{state.QuantityMultiplier}）", labelStyle);
        GUI.Label(new Rect(left, top + 148f, width, 24f),
            $"剩余储量：{state.remainingReserve} / {state.maxReserve} 基础单位", smallStyle);
        DrawProgressBar(new Rect(left, top + 178f, width, 10f),
            state.maxReserve <= 0 ? 0f : state.remainingReserve / (float)state.maxReserve);
        GUI.Label(new Rect(left, top + 202f, width, 42f),
            $"一次采集消耗 {definition.gatherMin}-{definition.gatherMax} 单位，品质概率：杂质33% 普通30% 优良20% 纯粹12% 完美5%", smallStyle);

        bool playerAtLocation = IsPlayerAtLocation(location);
        if (!playerAtLocation)
        {
            GUI.Label(new Rect(left, top + 270f, width, 50f), "玩家队伍到达该地块后才能开始采集。", smallStyle);
            return;
        }

        if (state.IsDepleted)
        {
            GUI.Label(new Rect(left, top + 270f, width, 28f), "该采集点已枯竭，无法继续采集。", smallStyle);
            return;
        }

        if (GUI.Button(new Rect(left, top + 270f, width, 46f), "开始采集", buttonStyle))
        {
            GatheringResult result = GatheringLocationSystem.Gather(state, gatheringRandom);
            if (result.success)
            {
                GatheringLocationSystem.AddToInventory(result, inventory);
                notice = result.message;
                GrantProductionExperience(selectedCharacter,
                    Mathf.Max(1, definition.rank) * Mathf.Max(1, result.reserveConsumed));
            }
            else
            {
                notice = result.message;
            }
        }
        GUI.Label(new Rect(left, top + 332f, width, 68f), notice, smallStyle);
    }

    private void GrantProductionExperience(GameCharacter character, int amount)
    {
        if (character == null || !character.HasProductionProfession || amount <= 0) return;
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

    private void DrawInfoBox(float left, float top, float width, string first, string second, string third)
    {
        GUI.DrawTexture(new Rect(left, top, width, 70f), panelLightTexture);
        float column = width / 3f;
        GUI.Label(new Rect(left + 8f, top + 22f, column - 12f, 26f), first, mapLabelStyle);
        GUI.Label(new Rect(left + column, top + 22f, column, 26f), second, mapLabelStyle);
        GUI.Label(new Rect(left + column * 2f, top + 22f, column - 8f, 26f), third, mapLabelStyle);
    }

    private void DrawProgressBar(Rect rect, float value)
    {
        GUI.DrawTexture(rect, panelLightTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(value), rect.height), accentTexture);
    }

    private void DrawLegend(float left, float top, float width)
    {
        GUI.Label(new Rect(left, top, width, 30f), "MAP LEGEND", labelStyle);
        DrawLegendItem(left, top + 40f, cityTexture, "City");
        DrawLegendItem(left, top + 78f, landmarkTexture, "Important location");
        DrawLegendItem(left, top + 116f, gatheringTexture, "Gathering location");
        DrawLegendItem(left, top + 154f, playerTexture, playerName);
    }

    private void DrawLegendItem(float left, float top, Texture2D texture, string text)
    {
        GUI.DrawTexture(new Rect(left, top, 26f, 26f), texture, ScaleMode.StretchToFill, true);
        GUI.Label(new Rect(left + 38f, top + 1f, 230f, 24f), text, smallStyle);
    }

    private void HandleMapInput(Rect viewport)
    {
        Event current = Event.current;
        if (!viewport.Contains(current.mousePosition)) return;

        if (current.type == EventType.ScrollWheel)
        {
            SetZoom(zoom - current.delta.y * 0.06f, viewport);
            current.Use();
        }
        else if (current.type == EventType.MouseDown && current.button == 0)
        {
            // 左键：选取目标（例如点击城市进行交互）
            SelectLocationAt(current.mousePosition, viewport);
            current.Use();
        }
        else if (current.type == EventType.MouseDown && current.button == 1)
        {
            // 右键：开始移动
            dragging = true;
            dragMoved = false;
            pressPosition = current.mousePosition;
            dragStart = current.mousePosition - pan;
            TryMovePlayerTo(current.mousePosition, viewport);
            current.Use();
        }
        else if (current.type == EventType.MouseDrag && dragging && current.button == 1)
        {
            if (!dragMoved && Vector2.Distance(current.mousePosition, pressPosition) > 3f)
            {
                dragMoved = true;
                CancelMovement();
            }

            if (dragMoved)
            {
                pan = ClampPan(current.mousePosition - dragStart, viewport);
            }
            current.Use();
        }
        else if (current.type == EventType.MouseUp && current.button == 1)
        {
            dragging = false;
            dragMoved = false;
        }
    }

    private void CancelMovement()
    {
        movePath?.Clear();
        isMoving = false;
    }

    private void SelectLocationAt(Vector2 screenPoint, Rect viewport)
    {
        if (world == null) return;

        Rect mapRect = GetMapRect(viewport);
        float hexWidth = mapRect.width / world.width;
        float size = Mathf.Max(12f, hexWidth * 0.92f);

        var options = new List<SelectionOption>();

        // 1. 战斗标志
        foreach (BattleEncounter encounter in battleEncounters)
        {
            if (encounter == null || encounter.finished) continue;
            Vector2 encounterPoint = MapPointToScreen(TileCenter(encounter.tile), mapRect);
            if (Mathf.Abs(screenPoint.x - encounterPoint.x) <= size * 0.9f &&
                Mathf.Abs(screenPoint.y - encounterPoint.y) <= size * 1.0f)
            {
                options.Add(new SelectionOption
                {
                    type = SelectionTargetType.Encounter,
                    label = $"⚔ {encounter.leftName} vs {encounter.rightName}",
                    encounter = encounter
                });
            }
        }

        // 2. 玩家战队（未交战时显示）
        Vector2 playerPoint = MapPointToScreen(displayPos, mapRect);
        if (Mathf.Abs(screenPoint.x - playerPoint.x) <= size * 0.6f &&
            Mathf.Abs(screenPoint.y - playerPoint.y) <= size * 0.8f)
        {
            options.Add(new SelectionOption
            {
                type = SelectionTargetType.Player,
                label = $"{playerName}（我方战队）"
            });
        }

        // 3. 其他势力战队
        foreach (MapWarband warband in mapWarbands)
        {
            if (warband == null || warband.faction == null) continue;
            if (warband.isGarrison) continue;
            Vector2 warbandPoint = MapPointToScreen(
                warband.isPatrolSquad ? warband.displayPosition : TileCenter(warband.tile), mapRect);
            if (Mathf.Abs(screenPoint.x - warbandPoint.x) <= size * 0.6f &&
                Mathf.Abs(screenPoint.y - warbandPoint.y) <= size * 0.8f)
            {
                options.Add(new SelectionOption
                {
                    type = SelectionTargetType.Warband,
                    label = $"{warband.displayName}（{warband.faction.displayName}）",
                    warband = warband
                });
            }
        }

        // 4. 城市/地点
        WorldLocation bestLocation = null;
        float bestDistance = float.MaxValue;
        foreach (WorldLocation location in world.locations)
        {
            Vector2 point = TileToMapPoint(location.tile, mapRect);
            float dx = screenPoint.x - point.x;
            float dy = screenPoint.y - point.y;
            float distance = dx * dx + dy * dy;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestLocation = location;
            }
        }

        if (bestLocation != null)
        {
            Vector2 point = TileToMapPoint(bestLocation.tile, mapRect);
            float dx = Mathf.Abs(screenPoint.x - point.x);
            float dy = Mathf.Abs(screenPoint.y - point.y);
            bool withinMarker = dx <= size * 0.5f && dy <= size * 0.72f;
            if (withinMarker)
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
            selectionPopupPosition = screenPoint;
            return;
        }

        // 点击空白处：取消选中
        selectedLocation = null;
        playerCompanySelected = false;
        selectedMapWarband = null;
        sidebarSelectedEncounter = null;
        pendingSelectionOptions.Clear();
    }

    private void ApplySelection(SelectionOption option)
    {
        switch (option.type)
        {
            case SelectionTargetType.Player:
                selectedLocation = null;
                selectedMapWarband = null;
                sidebarSelectedEncounter = null;
                playerCompanySelected = true;
                notice = "Your company's battle formations.";
                break;

            case SelectionTargetType.Warband:
                selectedLocation = null;
                playerCompanySelected = false;
                sidebarSelectedEncounter = null;
                selectedMapWarband = option.warband;
                notice = $"{option.warband.displayName} 的战队。";
                break;

            case SelectionTargetType.Encounter:
                selectedLocation = null;
                playerCompanySelected = false;
                selectedMapWarband = null;
                sidebarSelectedEncounter = option.encounter;
                notice = $"{option.encounter.leftName} 与 {option.encounter.rightName} 正在交战。";
                break;

            case SelectionTargetType.Location:
                selectedLocation = option.location;
                playerCompanySelected = false;
                selectedMapWarband = null;
                sidebarSelectedEncounter = null;
                notice = option.location.IsSettlement
                    ? "Settlement services are available."
                    : option.location.type == WorldLocationType.Gathering
                        ? "到达该地块后可以采集资源。"
                        : "This location may contain danger and rewards.";
                break;
        }
    }

    private void TryMovePlayerTo(Vector2 screenPoint, Rect viewport)
    {
        if (world == null) return;

        // 交战时玩家无法移动
        if (HasActivePlayerEncounter())
        {
            CancelMovement();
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

        if (target == currentTile)
        {
            CancelMovement();
            return;
        }

        if (!IsPassable(target))
        {
            CancelMovement();
            notice = "无法移动到该地形。";
            return;
        }

        List<Vector2Int> path = FindPath(currentTile, target);
        if (path == null || path.Count == 0)
        {
            CancelMovement();
            notice = "无法到达该位置。";
            return;
        }

        movePath = path;
        // 立即迈出第一步，消除响应延迟
        BeginStep();
        notice = $"正在前往目的地，预计耗时 {path.Count * TileMoveSeconds} 秒。";
    }

    private void BeginStep()
    {
        if (movePath == null || movePath.Count == 0)
        {
            isMoving = false;
            return;
        }

        moveFromTile = currentTile;
        moveToTile = movePath[0];
        movePath.RemoveAt(0);
        stepFromPos = TileCenter(moveFromTile);
        stepToPos = TileCenter(moveToTile);
        stepStartTime = Time.realtimeSinceStartup;
        isMoving = true;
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

    private void AdvanceMovement()
    {
        if (!isMoving)
        {
            return;
        }

        float t = Mathf.Clamp01((Time.realtimeSinceStartup - stepStartTime) / TileMoveSeconds);
        // 严格沿两个六边形中心的直线移动
        displayPos = Vector2.Lerp(stepFromPos, stepToPos, t);

        if (t >= 1f)
        {
            currentTile = moveToTile;
            displayPos = stepToPos;

            if (movePath == null || movePath.Count == 0)
            {
                isMoving = false;
                WorldLocation arrived = world.locations.Find(location =>
                    location != null && location.tile == currentTile);
                notice = arrived != null && arrived.type == WorldLocationType.Gathering
                    ? $"已到达 {arrived.name}，可以开始采集。"
                    : "已到达目的地。";
            }
            else
            {
                BeginStep();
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
        if (terrain == TerrainType.Mountains)
        {
            return world.locations.Exists(location => location != null &&
                location.type == WorldLocationType.Gathering && location.tile == tile &&
                location.gathering != null && !location.gathering.IsDepleted);
        }
        return terrain != TerrainType.DeepWater &&
               terrain != TerrainType.ShallowWater;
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
        Rect unpannedMap = GetMapRect(viewport);
        Vector2 playerPoint = MapPointToScreen(displayPos, unpannedMap);
        pan = viewport.center - playerPoint;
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
                        if (terrain != TerrainType.DeepWater && terrain != TerrainType.ShallowWater &&
                            terrain != TerrainType.Mountains)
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
        materialStyle ??= new GUIStyle(smallStyle)
        {
            richText = true,
            wordWrap = true
        };
        buttonStyle ??= new GUIStyle(GUI.skin.button)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(18, 12, 0, 0)
        };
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
        tabStyle ??= new GUIStyle(GUI.skin.button)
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

    private Texture2D GetUnitPortrait(GameUnit unit)
    {
        if (unit == null) return panelLightTexture;

        string key = unit.id ?? unit.displayName ?? "unknown";
        if (unitPortraitCache.TryGetValue(key, out Texture2D cached))
        {
            return cached;
        }

        Texture2D portrait = MakeUnitPortrait(unit);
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

        Texture2D icon = MakeEquipmentIcon(definition);
        equipmentIconCache[key] = icon;
        return icon;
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
            BattleSkillEffect.InjuryRateBonus => new Color(0.8f, 0.5f, 0.7f),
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
        Color background = new Color(0.12f, 0.13f, 0.12f, 1f);
        Color[] pixels = new Color[texture.width * texture.height];
        for (int index = 0; index < pixels.Length; index++) pixels[index] = background;
        texture.SetPixels(pixels);

        Color frame = new Color(0.34f, 0.35f, 0.33f, 1f);
        Color outline = new Color(0.07f, 0.08f, 0.07f, 1f);
        Color skin = new Color(0.69f, 0.52f, 0.38f, 1f);
        Color shadow = new Color(0.38f, 0.29f, 0.25f, 1f);
        Color steel = new Color(0.48f, 0.52f, 0.51f, 1f);
        Color steelLight = new Color(0.68f, 0.72f, 0.69f, 1f);
        Color cloth = unit == null ? new Color(0.44f, 0.32f, 0.18f) : unit.accentColor;

        Fill(texture, 0, 0, 128, 5, frame);
        Fill(texture, 0, 155, 128, 5, frame);
        Fill(texture, 0, 0, 5, 160, frame);
        Fill(texture, 123, 0, 5, 160, frame);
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
