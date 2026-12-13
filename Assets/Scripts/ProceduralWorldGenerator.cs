using System;
using System.Collections.Generic;
using UnityEngine;

public enum TerrainType : byte
{
    DeepWater,
    ShallowWater,
    Plains,
    Forest,
    Hills,
    Mountains,
    Marsh,
    Desert,
    DesertHills,
    Oasis,
    Garden,
    Snow,
    SnowHills,
    SnowMountains
}

public enum WorldLocationType
{
    City,
    Ruins,
    Fortress,
    AncientSite,
    Gathering,
    Adventure
}

public enum SettlementRace
{
    Human,
    Elf,
    Dwarf
}

[Serializable]
public sealed class WorldLocation
{
    public string name;
    public WorldLocationType type;
    public Vector2Int tile;
    public SettlementRace race = SettlementRace.Human;
    // 拥有该城市的势力 ID；由 FactionRegistry 在世界初始化时设置。
    public string ownerFactionId;

    // 城市独立属性；繁荣度为千级刻度，其他属性为 0-100。
    public int prosperity = 1000;        // 繁荣度：商业流动性、人口流动性、金钱收入
    public int militaryTradition = 50;   // 军事传统：招兵数量、英雄质量
    public int craftsmanship = 50;       // 工匠文化：NPC装备质量、工匠质量
    public int mineralDiscovery = 50;    // 矿产发现度：野外矿物生成效率与品质
    public int ecologyRichness = 50;     // 生态丰富度：野外木材、生物生成效率与品质
    public int magicDensity = 50;        // 魔法能量密度：野外魔石、灵魂生成效率与品质
    public int stability = 50;           // 稳定度：野外野怪刷新速率和强度

    // 采集点运行状态；非采集 Location 保持为空。
    public GatheringLocationState gathering;
    [NonSerialized] public AdventureSite site;
    [NonSerialized] public LocationEventState events;
    // NPC 巡逻队采集所得进入所属城市库存。
    public List<CityResourceStack> resourceStockpile = new();

    // 交易区市场：每日刷新（由 GamePlaceholder 维护）。
    public List<MarketGood> marketGoods = new();
    public int marketRefreshDay = -1;

    public bool IsSettlement => type == WorldLocationType.City;

    public string RaceLabel => race switch
    {
        SettlementRace.Human => "人类",
        SettlementRace.Elf => "精灵",
        SettlementRace.Dwarf => "矮人",
        _ => race.ToString()
    };

    /// <summary>随机初始化城市属性。</summary>
    public void RollCityAttributes(System.Random random)
    {
        // 繁荣度使用千级刻度：新城市通常从约 1000 开始，最高收入档位为 7000。
        prosperity = random.Next(800, 1201);
        militaryTradition = random.Next(20, 101);
        craftsmanship = random.Next(20, 101);
        mineralDiscovery = random.Next(20, 101);
        ecologyRichness = random.Next(20, 101);
        magicDensity = random.Next(20, 101);
        stability = random.Next(20, 101);
    }
}

[Serializable]
public sealed class MarketGood
{
    public string definitionId;
    public string displayName;
    public bool isEquipment;
    // 玩家卖出的成品保留图纸加成与实例属性，回购时无需重新生成。
    public EquipmentItem soldEquipment;
    public GameItem soldGem; // 回购原石或成品宝石时保留三项属性。
    public int rank;
    // 装备：0=破损 1=劣质 2=合格 3=优质 4=精良 5=史诗 6=传说 7=神话 8=圣灵；材料使用 ItemQuality。
    public int quality;
    public int price;
    public int quantity;
    public int daysOnShelf;    // 已停留天数
}

public sealed class GeneratedWorld
{
    public int width;
    public int height;
    public TerrainType[] terrain;
    public byte[] grassVariants;
    public byte[] hillVariants;
    public byte[] forestVariants;
    public byte[] mountainVariants;
    public byte[] marshVariants;
    public byte[] climateTerrainVariants;
    public byte[] roadConnections;
    public List<WorldLocation> locations;
    public List<WorldRoad> roads;
    public Texture2D texture;
    // 地点替换格子的绘制内容。保留原地形的共享缩略图，用于限时地点迁走后的局部重绘。
    internal readonly Dictionary<int, WorldLocation> siteTiles = new();
    internal ProceduralWorldGenerator.TerrainTextureData[] terrainAtlas;
    internal readonly Dictionary<SiteKind, ProceduralWorldGenerator.TerrainTextureData> siteAtlas = new();
    internal Texture2D atlasPatch;
    public Texture2D[] grassTileTextures;
    public Texture2D[] hillTileTextures;
    public Texture2D[] forestTileTextures;
    public Texture2D[] mountainTileTextures;
    public Texture2D[] marshTileTextures;
    public Texture2D[] desertTileTextures;
    public Texture2D[] desertHillTileTextures;
    public Texture2D[] oasisTileTextures;
    public Texture2D[] gardenTileTextures;
    public Texture2D[] snowTileTextures;
    public Texture2D[] snowHillTileTextures;
    public Texture2D[] snowMountainTileTextures;
    public Texture2D[] seaTileTextures;
    public Texture2D[] roadTileTextures;
    public int[] regionOwner;                 // 每格所属区域索引（对应 regionCities），-1=无归属
    public List<WorldLocation> regionCities;  // 区域中心城市，索引即区域编号
    public Texture2D regionTexture;           // 区域底色 + 边界线覆盖层
    public Texture2D[] regionMaskTextures;    // 每个区域的白色遮罩（用于高亮显示）
    public Vector2Int? playerSpawnTile;       // 测试地图等固定出生点；普通地图保持为空
}

public sealed class WorldRoad
{
    public WorldLocation from;
    public WorldLocation to;
    public List<Vector2Int> tiles;
}

public static class ProceduralWorldGenerator
{
    // Terrain artwork is processed at 512x512, while one tile retains a 64x64
    // logical footprint in the generated world atlas.  Keeping those concepts
    // separate preserves the high-quality source and avoids a 69K-wide texture
    // on medium maps, which exceeds Unity's single-texture limit.
    public const float HexRadius = 32f;
    public const float HexVerticalRadius = 17f;
    private const int BaseTileFootprint = 64;
    private const int TerrainTextureResolution = 512;
    private const int TerrainVariantCount = 4;
    private const int MountainVariantCount = 3;
    private const int GardenVariantCount = 2;
    private const int OasisVariantCount = 3;
    private const int SnowHillVariantCount = 3;
    private const int SnowMountainVariantCount = 3;
    private const int RoadTileCount = 1 << 6;
    public const float HexHorizontalStep = 44f;
    public const float HexVerticalStep = HexVerticalRadius * 2f;
    public const float TerrainArtworkSize = BaseTileFootprint;
    private const float OverlayHexRadius = 6f;
    // Overlay textures are stretched over the base map texture.  Derive their
    // grid spacing from the base spacing (rather than from a regular-hex
    // 1.5/2.0 ratio), otherwise a compressed illustrated tile and its roads /
    // region borders gradually drift apart.
    private const float OverlayScale = OverlayHexRadius / HexRadius;
    private const float OverlayHexHorizontalStep = HexHorizontalStep * OverlayScale;
    private const float OverlayHexVerticalRadius = HexVerticalRadius * OverlayScale;
    private const float OverlayHexVerticalStep = HexVerticalStep * OverlayScale;

    internal sealed class TerrainTextureData
    {
        public Color32[] pixels;
        public int width;
        public int height;
    }

    private static readonly string[] DesertResources =
        { "desert_0", "desert_1", "desert_2", "desert_3" };
    private static readonly string[] DesertHillResources =
        { "desert_hill_0", "desert_hill_1", "desert_hill_2", "desert_hill_3" };
    private static readonly string[] OasisResources =
        { "oasis_0", "oasis_1", "oasis_2" };
    private static readonly string[] GardenResources =
        { "garden_0", "garden_1" };
    private static readonly string[] SnowResources =
        { "snow_0", "snow_1", "snow_2", "snow_3" };
    private static readonly string[] SnowHillResources =
        { "snow_hill_0", "snow_hill_2", "snow_hill_3" };
    private static readonly string[] SnowMountainResources =
        { "snow_mountain_0", "snow_mountain_1", "snow_mountain_2" };
    private static readonly string[] SeaResources = { "sea_0" };

    [Flags]
    private enum RoadEdge : byte
    {
        Top = 1,
        TopRight = 2,
        BottomRight = 4,
        Bottom = 8,
        BottomLeft = 16,
        TopLeft = 32
    }

    // Clockwise edge names describe the image as seen on screen. Mirror only
    // horizontally: rotating the artwork would rotate its raised front wall.
    private static readonly (RoadEdge edges, string resource, bool mirror)[] RoadTileSources =
    {
        (RoadEdge.Top | RoadEdge.TopRight, "road_t_rt", false),
        (RoadEdge.Top | RoadEdge.BottomRight, "road_t_rb", false),
        (RoadEdge.Top | RoadEdge.BottomLeft, "road_t_lb", false),
        (RoadEdge.Top | RoadEdge.TopLeft, "road_t_lt", false),
        (RoadEdge.TopRight | RoadEdge.BottomRight, "road_rt_rb", false),
        (RoadEdge.TopRight | RoadEdge.Bottom, "road_rt_b", false),
        (RoadEdge.TopRight | RoadEdge.TopLeft, "road_rt_lt", false),
        (RoadEdge.BottomRight | RoadEdge.Bottom, "road_rb_b", false),
        (RoadEdge.BottomRight | RoadEdge.BottomLeft, "road_rb_lb", false),
        (RoadEdge.Bottom | RoadEdge.BottomLeft, "road_rb_b", true),
        (RoadEdge.Bottom | RoadEdge.TopLeft, "road_rt_b", true),
        (RoadEdge.BottomLeft | RoadEdge.TopLeft, "road_rt_rb", true),
        (RoadEdge.Top | RoadEdge.Bottom, "road_t_b", false),
        (RoadEdge.TopRight | RoadEdge.BottomLeft, "road_rt_lb", false),
        (RoadEdge.BottomRight | RoadEdge.TopLeft, "road_rb_lt", false)
    };

    // GetRegionNeighbors uses a different order, starting at the upper right.
    private static readonly RoadEdge[] NeighborRoadEdges =
    {
        RoadEdge.TopRight, RoadEdge.Top, RoadEdge.TopLeft,
        RoadEdge.BottomLeft, RoadEdge.Bottom, RoadEdge.BottomRight
    };

    // 区域调色板：与地图上区域着色保持一致
    private static readonly Color[] RegionColors =
    {
        new Color32(84, 132, 196, 255),
        new Color32(122, 176, 94, 255),
        new Color32(202, 142, 80, 255),
        new Color32(152, 102, 180, 255),
        new Color32(92, 170, 160, 255),
        new Color32(186, 98, 98, 255)
    };

    public static Color RegionPaletteColor(int index)
    {
        if (RegionColors.Length == 0) return Color.white;
        return RegionColors[((index % RegionColors.Length) + RegionColors.Length) % RegionColors.Length];
    }

    private static readonly Color[] TerrainColors =
    {
        new Color32(23, 59, 78, 255),
        new Color32(48, 102, 119, 255),
        new Color32(111, 142, 76, 255),
        new Color32(48, 98, 59, 255),
        new Color32(130, 116, 79, 255),
        new Color32(103, 103, 98, 255),
        new Color32(72, 112, 88, 255),
        new Color32(190, 148, 78, 255),
        new Color32(157, 113, 62, 255),
        new Color32(60, 132, 117, 255),
        new Color32(79, 139, 67, 255),
        new Color32(194, 211, 220, 255),
        new Color32(163, 185, 199, 255),
        new Color32(119, 143, 162, 255)
    };

    private static readonly string[] Prefixes =
    {
        "Ash", "Black", "Cold", "Dawn", "Elder", "Green", "High", "Iron",
        "Kings", "Long", "North", "Oak", "Raven", "Stone", "West", "Wolf"
    };

    private static readonly string[] SettlementSuffixes =
    {
        "ford", "haven", "heim", "hold", "market", "stead", "vale", "watch"
    };

    private static readonly string[] LandmarkNames =
    {
        "Abandoned Keep", "Ancient Barrow", "Broken Watchtower", "Forgotten Shrine",
        "Old Battlefield", "Ruined Abbey", "Sunken Vault", "Witchwood Circle"
    };

    public static GeneratedWorld Generate(WorldGenerationSettings settings)
    {
        if (settings.testScenario == WorldGenerationSettings.ResourceGatheringTest)
        {
            return GenerateResourceGatheringTest(settings);
        }
        if (settings.testScenario == WorldGenerationSettings.ForgingTest ||
            settings.testScenario == WorldGenerationSettings.ForgingProcessingTest ||
            settings.testScenario == WorldGenerationSettings.BlueprintTest ||
            settings.testScenario == WorldGenerationSettings.SaleTest ||
            settings.testScenario == WorldGenerationSettings.SiteTest ||
            settings.testScenario == WorldGenerationSettings.TeamTest ||
            settings.testScenario == WorldGenerationSettings.HeroEquipmentTest)
        {
            return GenerateForgingTest(settings);
        }
        if (settings.testScenario == WorldGenerationSettings.GemTest)
        {
            return GenerateGemTest(settings);
        }
        if (settings.testScenario == WorldGenerationSettings.EnchantTest)
        {
            return GenerateEnchantTest(settings);
        }
        if (settings.testScenario == WorldGenerationSettings.DecorationTest)
        {
            return GenerateDecorationTest(settings);
        }

        int width = settings.Width;
        int height = settings.Height;
        var terrain = new TerrainType[width * height];
        var random = new System.Random(settings.seed);
        float heightOffsetX = random.Next(-100000, 100000);
        float heightOffsetY = random.Next(-100000, 100000);
        float moistureOffsetX = random.Next(-100000, 100000);
        float moistureOffsetY = random.Next(-100000, 100000);
        var climateRandom = new System.Random(unchecked(settings.seed * 397) ^ 0x5f3759df);
        float temperatureOffsetX = climateRandom.Next(-100000, 100000);
        float temperatureOffsetY = climateRandom.Next(-100000, 100000);
        float biomeOffsetX = climateRandom.Next(-100000, 100000);
        float biomeOffsetY = climateRandom.Next(-100000, 100000);
        float reliefOffsetX = climateRandom.Next(-100000, 100000);
        float reliefOffsetY = climateRandom.Next(-100000, 100000);
        float localMoistureOffsetX = climateRandom.Next(-100000, 100000);
        float localMoistureOffsetY = climateRandom.Next(-100000, 100000);
        float[] heightField = new float[width * height];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float nx = x / (float)(width - 1);
                float ny = y / (float)(height - 1);
                // 低频大陆噪声决定大洲轮廓，域扭曲让海岸线脱离规则的矩形边缘。
                float warpX = FractalNoise(nx * 1.7f + heightOffsetX * 0.37f,
                    ny * 1.7f + heightOffsetY * 0.37f);
                float warpY = FractalNoise(nx * 1.7f + heightOffsetX * 0.37f + 173.1f,
                    ny * 1.7f + heightOffsetY * 0.37f + 91.7f);
                float warpedX = Mathf.Clamp01(nx + (warpX - 0.5f) * 0.14f);
                float warpedY = Mathf.Clamp01(ny + (warpY - 0.5f) * 0.14f);

                float continental = FractalNoise(warpedX * 1.85f + heightOffsetX,
                    warpedY * 1.85f + heightOffsetY);
                float regional = FractalNoise(warpedX * 4.3f + heightOffsetX * 0.61f + 37.4f,
                    warpedY * 4.3f + heightOffsetY * 0.61f + 119.8f);
                float detail = Mathf.PerlinNoise(warpedX * 13f + heightOffsetX * 0.23f,
                    warpedY * 13f + heightOffsetY * 0.23f);
                float ridgeSourceA = FractalNoise(warpedX * 4.6f + heightOffsetY * 0.19f + 52.6f,
                    warpedY * 1.8f + heightOffsetX * 0.19f + 208.3f);
                float ridgeSourceB = FractalNoise(warpedX * 2.1f + heightOffsetX * 0.17f + 311.8f,
                    warpedY * 5.0f + heightOffsetY * 0.17f + 146.2f);
                float ridgeA = 1f - Mathf.Abs(ridgeSourceA - 0.5f) * 2f;
                float ridgeB = 1f - Mathf.Abs(ridgeSourceB - 0.5f) * 2f;
                float ridge = Mathf.Max(ridgeA, ridgeB);
                ridge = Mathf.Pow(Mathf.Clamp01(ridge), 8f);

                // 中心偏置保证主要陆块连成盘古大陆，边缘由噪声决定自然海岸和少量离岛。
                float centeredX = (warpedX - 0.5f) * 1.05f;
                float centeredY = (warpedY - 0.5f) * 0.90f;
                float distanceFromCenter = Mathf.Sqrt(centeredX * centeredX + centeredY * centeredY);
                float mainLandmass = 1f - Mathf.Clamp01(distanceFromCenter / 0.62f);
                float outerLandmass = 1f - Mathf.Clamp01(distanceFromCenter / 0.98f);
                float elevation = 0.24f + mainLandmass * 0.26f + outerLandmass * 0.05f +
                                  (continental - 0.5f) * 0.14f +
                                  (regional - 0.5f) * 0.11f +
                                  (detail - 0.5f) * 0.04f + ridge * mainLandmass * 0.34f;
                heightField[y * width + x] = Mathf.Clamp01(elevation);
            }
        }

        // 轻量六邻域平滑去掉孤立单格，让海岸、山脉和森林边缘更接近自然地形。
        heightField = SmoothHeightField(heightField, width, height);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float nx = x / (float)(width - 1);
                float ny = y / (float)(height - 1);
                float moisture = FractalNoise(nx * 4.5f + moistureOffsetX,
                    ny * 4.5f + moistureOffsetY);
                float localMoisture = FractalNoise(nx * 11.5f + localMoistureOffsetX,
                    ny * 11.5f + localMoistureOffsetY);
                float terrainMoisture = Mathf.Clamp01(moisture * 0.55f + localMoisture * 0.45f);
                float equatorialWarmth = 1f - Mathf.Abs(ny - 0.5f) * 2f;
                float temperatureNoise = FractalNoise(nx * 2.8f + temperatureOffsetX,
                    ny * 2.8f + temperatureOffsetY);
                float temperature = Mathf.Clamp01(0.18f + equatorialWarmth * 0.70f +
                    (temperatureNoise - 0.5f) * 0.28f - heightField[y * width + x] * 0.12f);
                float biomeNoise = FractalNoise(nx * 7f + biomeOffsetX,
                    ny * 7f + biomeOffsetY);
                float localRelief = FractalNoise(nx * 13f + reliefOffsetX,
                    ny * 13f + reliefOffsetY);
                float terrainElevation = Mathf.Clamp01(heightField[y * width + x] +
                    (localRelief - 0.5f) * 0.24f);
                terrain[y * width + x] = Classify(heightField[y * width + x], terrainElevation,
                    terrainMoisture, temperature, biomeNoise, settings);
            }
        }
        EnsureSpecialTerrainPatches(terrain, width, height, settings.seed);
        EnsureLocalTerrainVariety(terrain, width, height, settings.seed);

        var world = new GeneratedWorld
        {
            width = width,
            height = height,
            terrain = terrain,
            grassVariants = CreateTerrainVariants(width, height, settings.seed),
            hillVariants = CreateTerrainVariants(width, height, unchecked(settings.seed + 7919)),
            forestVariants = CreateTerrainVariants(width, height, unchecked(settings.seed + 15401)),
            mountainVariants = CreateTerrainVariants(width, height,
                unchecked(settings.seed + 23003), MountainVariantCount),
            marshVariants = CreateTerrainVariants(width, height, unchecked(settings.seed + 30803)),
            climateTerrainVariants = CreateTerrainVariants(width, height,
                unchecked(settings.seed + 38609), 252),
            locations = new List<WorldLocation>(),
            roads = new List<WorldRoad>()
        };

        PlaceSettlements(world, settings.settlementCount, random);
        PlaceLandmarks(world, settings.landmarkCount, random);
        GenerateRoadNetwork(world);
        world.roadConnections = CreateRoadConnections(world);
        AssignRegions(world);
        PlaceGatheringLocations(world, random);
        world.texture = Render(world);
        world.regionTexture = RenderRegions(world);
        world.regionMaskTextures = RenderRegionMasks(world);
        return world;
    }

    private static GeneratedWorld GenerateResourceGatheringTest(WorldGenerationSettings settings)
    {
        var spawn = new Vector2Int(12, 12);
        GeneratedWorld world = CreateTestWorld(settings, spawn);

        var city = new WorldLocation
        {
            name = "采集测试站",
            type = WorldLocationType.City,
            tile = new Vector2Int(12, 17),
            race = SettlementRace.Human,
            prosperity = 1000,
            militaryTradition = 50,
            craftsmanship = 50,
            mineralDiscovery = 50,
            ecologyRichness = 50,
            magicDensity = 50,
            stability = 100
        };
        world.locations.Add(city);

        Vector2Int[] resourceTiles =
        {
            new(13, 12), new(12, 13), new(11, 12), new(11, 11),
            new(12, 11), new(13, 11), new(14, 12), new(10, 12)
        };
        var random = new System.Random(unchecked(settings.seed ^ 0x2f6e2b1));
        for (int typeIndex = 0; typeIndex < resourceTiles.Length; typeIndex++)
        {
            GatheringResourceType resourceType = (GatheringResourceType)typeIndex;
            GatheringLocationDefinition definition = null;
            foreach (GatheringLocationDefinition candidate in GatheringLocationSystem.Definitions)
            {
                if (candidate.resourceType != resourceType || candidate.rank != 1) continue;
                definition = candidate;
                break;
            }
            if (definition == null) continue;

            world.locations.Add(new WorldLocation
            {
                name = definition.displayName,
                type = WorldLocationType.Gathering,
                tile = resourceTiles[typeIndex],
                gathering = GatheringLocationSystem.CreateState(
                    definition, GatheringRichness.Barren, random)
            });
        }

        AssignRegions(world);
        world.texture = Render(world);
        world.regionTexture = RenderRegions(world);
        world.regionMaskTextures = RenderRegionMasks(world);
        return world;
    }

    private static GeneratedWorld GenerateForgingTest(WorldGenerationSettings settings)
    {
        var spawn = new Vector2Int(12, 12);
        GeneratedWorld world = CreateTestWorld(settings, spawn);
        bool saleTest = settings.testScenario == WorldGenerationSettings.SaleTest;
        if (saleTest)
        {
            world.locations.Add(new WorldLocation
            {
                name = "出售测试镇", type = WorldLocationType.City, tile = spawn,
                race = SettlementRace.Human, prosperity = 1000, stability = 100
            });
        }
        world.locations.Add(new WorldLocation
        {
            name = settings.testScenario switch
            {
                WorldGenerationSettings.SiteTest => "行旅测试镇",
                WorldGenerationSettings.TeamTest => "队伍测试基地",
                WorldGenerationSettings.SaleTest => "搬迁测试镇",
                WorldGenerationSettings.ForgingProcessingTest => "加工测试镇",
                WorldGenerationSettings.BlueprintTest => "图纸测试镇",
                WorldGenerationSettings.HeroEquipmentTest => "英雄装备测试镇",
                _ => "锻造测试镇"
            },
            type = WorldLocationType.City,
            tile = new Vector2Int(13, 12),
            race = SettlementRace.Human,
            prosperity = 1000,
            militaryTradition = 50,
            craftsmanship = 100,
            mineralDiscovery = 100,
            ecologyRichness = 50,
            magicDensity = 50,
            stability = 100
        });

        AssignRegions(world);
        world.texture = Render(world);
        world.regionTexture = RenderRegions(world);
        world.regionMaskTextures = RenderRegionMasks(world);
        return world;
    }

    private static GeneratedWorld GenerateGemTest(WorldGenerationSettings settings)
    {
        var spawn = new Vector2Int(12, 12);
        GeneratedWorld world = CreateTestWorld(settings, spawn);
        world.locations.Add(new WorldLocation
        {
            name = "宝石测试站",
            type = WorldLocationType.City,
            tile = new Vector2Int(13, 12),
            race = SettlementRace.Human,
            prosperity = 1000,
            militaryTradition = 50,
            craftsmanship = 100,
            mineralDiscovery = 100,
            ecologyRichness = 50,
            magicDensity = 100,
            stability = 100
        });

        AssignRegions(world);
        world.texture = Render(world);
        world.regionTexture = RenderRegions(world);
        world.regionMaskTextures = RenderRegionMasks(world);
        return world;
    }

    private static GeneratedWorld GenerateEnchantTest(WorldGenerationSettings settings)
    {
        // 附魔/刻印测试：出生点直接落在城市地块上，进入游戏即可使用城中铁匠铺的加工工艺。
        var spawn = new Vector2Int(12, 12);
        GeneratedWorld world = CreateTestWorld(settings, spawn);
        world.locations.Add(new WorldLocation
        {
            name = "附魔测试城",
            type = WorldLocationType.City,
            tile = spawn,
            race = SettlementRace.Human,
            prosperity = 3000,
            militaryTradition = 50,
            craftsmanship = 100,
            mineralDiscovery = 100,
            ecologyRichness = 50,
            magicDensity = 100,
            stability = 100
        });

        AssignRegions(world);
        world.texture = Render(world);
        world.regionTexture = RenderRegions(world);
        world.regionMaskTextures = RenderRegionMasks(world);
        return world;
    }

    private static GeneratedWorld GenerateDecorationTest(WorldGenerationSettings settings)
    {
        // 装饰测试：出生点直接落在城市地块上，进入游戏即可使用城中铁匠铺的装饰工艺。
        var spawn = new Vector2Int(12, 12);
        GeneratedWorld world = CreateTestWorld(settings, spawn);
        world.locations.Add(new WorldLocation
        {
            name = "装饰测试城",
            type = WorldLocationType.City,
            tile = spawn,
            race = SettlementRace.Human,
            prosperity = 3000,
            militaryTradition = 50,
            craftsmanship = 100,
            mineralDiscovery = 100,
            ecologyRichness = 50,
            magicDensity = 100,
            stability = 100
        });

        AssignRegions(world);
        world.texture = Render(world);
        world.regionTexture = RenderRegions(world);
        world.regionMaskTextures = RenderRegionMasks(world);
        return world;
    }

    private static GeneratedWorld CreateTestWorld(WorldGenerationSettings settings,
        Vector2Int spawn)
    {
        const int width = 24;
        const int height = 24;
        int tileCount = width * height;
        var terrain = new TerrainType[tileCount];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int edgeDistance = Mathf.Min(x, y, width - 1 - x, height - 1 - y);
                terrain[y * width + x] = edgeDistance == 0
                    ? TerrainType.DeepWater
                    : edgeDistance == 1 ? TerrainType.ShallowWater : TerrainType.Plains;
            }
        }

        return new GeneratedWorld
        {
            width = width,
            height = height,
            terrain = terrain,
            grassVariants = CreateTerrainVariants(width, height, settings.seed),
            hillVariants = CreateTerrainVariants(width, height, unchecked(settings.seed + 7919)),
            forestVariants = CreateTerrainVariants(width, height, unchecked(settings.seed + 15401)),
            mountainVariants = CreateTerrainVariants(width, height,
                unchecked(settings.seed + 23003), MountainVariantCount),
            marshVariants = CreateTerrainVariants(width, height, unchecked(settings.seed + 30803)),
            climateTerrainVariants = CreateTerrainVariants(width, height,
                unchecked(settings.seed + 38609), 252),
            roadConnections = new byte[tileCount],
            locations = new List<WorldLocation>(),
            roads = new List<WorldRoad>(),
            playerSpawnTile = spawn
        };
    }

    private static byte[] CreateTerrainVariants(int width, int height, int worldSeed,
        int variantCount = TerrainVariantCount)
    {
        var variants = new byte[width * height];
        // Use a separate deterministic stream so artwork variation never changes
        // terrain classification, cities, camps, or any other generated content.
        var random = new System.Random(unchecked(worldSeed * 486187739 + 104729));
        for (int i = 0; i < variants.Length; i++)
        {
            variants[i] = (byte)random.Next(variantCount);
        }
        return variants;
    }

    private static byte[] CreateRoadConnections(GeneratedWorld world)
    {
        var connections = new byte[world.width * world.height];

        foreach (WorldRoad road in world.roads)
        {
            if (road?.tiles == null) continue;
            for (int i = 1; i < road.tiles.Count; i++)
            {
                Vector2Int from = road.tiles[i - 1];
                Vector2Int to = road.tiles[i];
                int edge = GetRoadEdge(from, to);
                if (edge == 0) continue;
                int fromIndex = from.y * world.width + from.x;
                int toIndex = to.y * world.width + to.x;
                int opposite = ((edge << 3) | (edge >> 3)) & (RoadTileCount - 1);
                bool fromCanConnect = (connections[fromIndex] & edge) != 0 ||
                                      CountRoadEdges(connections[fromIndex]) < 2;
                bool toCanConnect = (connections[toIndex] & opposite) != 0 ||
                                    CountRoadEdges(connections[toIndex]) < 2;
                // Junction artwork is outside the current scope. Stop this
                // route here so its remaining tiles cannot become an island.
                if (!fromCanConnect || !toCanConnect) break;
                connections[fromIndex] |= (byte)edge;
                connections[toIndex] |= (byte)opposite;
            }
        }

        return connections;
    }

    private static int CountRoadEdges(int connections)
    {
        int count = 0;
        while (connections != 0)
        {
            connections &= connections - 1;
            count++;
        }
        return count;
    }

    private static int GetRoadEdge(Vector2Int from, Vector2Int to)
    {
        Vector2Int[] neighbors = GetRegionNeighbors(from.x);
        for (int i = 0; i < neighbors.Length; i++)
        {
            if (from + neighbors[i] == to) return (int)NeighborRoadEdges[i];
        }
        return 0;
    }

    private static void GenerateRoadNetwork(GeneratedWorld world)
    {
        var settlements = world.locations.FindAll(location => location.IsSettlement);
        if (settlements.Count < 2)
        {
            return;
        }

        var connected = new HashSet<WorldLocation> { settlements[0] };
        var remaining = new HashSet<WorldLocation>(settlements);
        remaining.Remove(settlements[0]);

        while (remaining.Count > 0)
        {
            WorldLocation bestFrom = null;
            WorldLocation bestTo = null;
            List<Vector2Int> bestPath = null;
            var candidates = new List<(WorldLocation from, WorldLocation to, float distance)>();

            foreach (WorldLocation from in connected)
            {
                foreach (WorldLocation to in remaining)
                {
                    candidates.Add((from, to, (from.tile - to.tile).sqrMagnitude));
                }
            }

            candidates.Sort((left, right) => left.distance.CompareTo(right.distance));
            foreach ((WorldLocation from, WorldLocation to, float _) in candidates)
            {
                List<Vector2Int> path = FindRoadPath(world, from.tile, to.tile);
                if (path == null) continue;

                bestFrom = from;
                bestTo = to;
                bestPath = path;
                break;
            }

            if (bestTo == null)
            {
                break;
            }

            world.roads.Add(new WorldRoad
            {
                from = bestFrom,
                to = bestTo,
                tiles = bestPath
            });
            connected.Add(bestTo);
            remaining.Remove(bestTo);
        }
    }

    private static List<Vector2Int> FindRoadPath(GeneratedWorld world, Vector2Int start, Vector2Int goal)
    {
        int tileCount = world.width * world.height;
        var costs = new float[tileCount];
        var previous = new int[tileCount];
        var closed = new bool[tileCount];
        Array.Fill(costs, float.PositiveInfinity);
        Array.Fill(previous, -1);

        int startIndex = start.y * world.width + start.x;
        int goalIndex = goal.y * world.width + goal.x;
        costs[startIndex] = 0f;
        var open = new RoadPriorityQueue();
        open.Enqueue(startIndex, RoadHeuristic(start, goal));

        while (open.Count > 0)
        {
            int currentIndex = open.Dequeue();
            if (closed[currentIndex]) continue;
            if (currentIndex == goalIndex) return ReconstructRoad(world, previous, goalIndex);

            closed[currentIndex] = true;
            var current = new Vector2Int(currentIndex % world.width, currentIndex / world.width);
            foreach (Vector2Int direction in GetRegionNeighbors(current.x))
            {
                Vector2Int next = current + direction;
                if (next.x < 0 || next.x >= world.width || next.y < 0 || next.y >= world.height)
                {
                    continue;
                }

                int nextIndex = next.y * world.width + next.x;
                if (closed[nextIndex]) continue;
                float terrainCost = GetRoadCost(world.terrain[nextIndex]);
                if (float.IsPositiveInfinity(terrainCost)) continue;

                float newCost = costs[currentIndex] + terrainCost;
                if (newCost >= costs[nextIndex]) continue;

                costs[nextIndex] = newCost;
                previous[nextIndex] = currentIndex;
                open.Enqueue(nextIndex, newCost + RoadHeuristic(next, goal));
            }
        }

        return null;
    }

    private static float GetRoadCost(TerrainType terrain)
    {
        return terrain switch
        {
            TerrainType.Plains => 1f,
            TerrainType.Garden => 1.1f,
            TerrainType.Forest => 2.2f,
            TerrainType.Hills => 3.2f,
            TerrainType.Marsh => 4.5f,
            _ => float.PositiveInfinity
        };
    }

    private static float RoadHeuristic(Vector2Int from, Vector2Int to)
    {
        return Mathf.Abs(from.x - to.x) + Mathf.Abs(from.y - to.y);
    }

    private static List<Vector2Int> ReconstructRoad(GeneratedWorld world, int[] previous, int goalIndex)
    {
        var result = new List<Vector2Int>();
        int current = goalIndex;
        while (current >= 0)
        {
            result.Add(new Vector2Int(current % world.width, current / world.width));
            current = previous[current];
        }
        result.Reverse();
        return result;
    }

    private static TerrainType Classify(float baseElevation, float terrainElevation,
        float moisture, float temperature, float biomeNoise, WorldGenerationSettings settings)
    {
        if (baseElevation < settings.waterLevel - 0.07f) return TerrainType.DeepWater;
        if (baseElevation < settings.waterLevel) return TerrainType.ShallowWater;
        if (temperature < 0.34f)
        {
            float snowMountainLine = Mathf.Max(settings.waterLevel + 0.17f,
                settings.mountainLevel - 0.19f);
            float snowHillLine = Mathf.Max(settings.waterLevel + 0.12f,
                settings.mountainLevel - 0.25f);
            if (terrainElevation > snowMountainLine) return TerrainType.SnowMountains;
            if (terrainElevation > snowHillLine) return TerrainType.SnowHills;
        }
        if (terrainElevation > settings.mountainLevel)
            return temperature < 0.42f ? TerrainType.SnowMountains : TerrainType.Mountains;
        if (terrainElevation > settings.mountainLevel - 0.10f)
        {
            if (temperature < 0.34f) return TerrainType.SnowHills;
            if (temperature > 0.57f && moisture < 0.42f) return TerrainType.DesertHills;
            return TerrainType.Hills;
        }
        if (temperature < 0.30f) return TerrainType.Snow;
        if (temperature > 0.55f && moisture < 0.39f)
            return biomeNoise > 0.68f ? TerrainType.Oasis : TerrainType.Desert;
        if (temperature > 0.34f && temperature < 0.78f && moisture > 0.47f &&
            moisture < 0.67f && biomeNoise > 0.63f) return TerrainType.Garden;
        if (moisture > 0.595f) return TerrainType.Forest;
        if (moisture > 0.53f && baseElevation < settings.waterLevel + 0.12f)
            return TerrainType.Marsh;
        return TerrainType.Plains;
    }

    private static void EnsureSpecialTerrainPatches(TerrainType[] terrain, int width, int height,
        int worldSeed)
    {
        int landCount = 0;
        int desertCount = 0;
        foreach (TerrainType tile in terrain)
        {
            if (!IsWater(tile)) landCount++;
            if (tile == TerrainType.Desert) desertCount++;
        }

        EnsureTerrainMinimum(terrain, width, height, TerrainType.Plains, TerrainType.Garden,
            Mathf.Max(24, landCount / 140), unchecked(worldSeed + 46021));
        EnsureTerrainMinimum(terrain, width, height, TerrainType.Desert, TerrainType.Oasis,
            Mathf.Max(12, desertCount / 18), unchecked(worldSeed + 53189));
        EnsureTerrainMinimum(terrain, width, height, TerrainType.Desert, TerrainType.DesertHills,
            Mathf.Max(24, desertCount / 5), unchecked(worldSeed + 57613));

        int snowCount = 0;
        foreach (TerrainType tile in terrain)
        {
            if (tile == TerrainType.Snow) snowCount++;
        }
        EnsureTerrainMinimum(terrain, width, height, TerrainType.Snow, TerrainType.SnowHills,
            Mathf.Max(24, snowCount / 12), unchecked(worldSeed + 60817));
        EnsureTerrainMinimum(terrain, width, height, TerrainType.Snow, TerrainType.SnowMountains,
            Mathf.Max(18, snowCount / 60), unchecked(worldSeed + 67409));
    }

    private static void EnsureTerrainMinimum(TerrainType[] terrain, int width, int height,
        TerrainType source, TerrainType target, int minimumCount, int seed)
    {
        int currentCount = 0;
        var candidates = new List<int>();
        for (int index = 0; index < terrain.Length; index++)
        {
            if (terrain[index] == target) currentCount++;
            else if (terrain[index] == source) candidates.Add(index);
        }
        if (currentCount >= minimumCount || candidates.Count == 0) return;

        var random = new System.Random(seed);
        for (int index = candidates.Count - 1; index > 0; index--)
        {
            int swapIndex = random.Next(index + 1);
            (candidates[index], candidates[swapIndex]) = (candidates[swapIndex], candidates[index]);
        }

        foreach (int centerIndex in candidates)
        {
            if (currentCount >= minimumCount) break;
            if (terrain[centerIndex] != source) continue;
            terrain[centerIndex] = target;
            currentCount++;

            int centerX = centerIndex % width;
            int centerY = centerIndex / width;
            Vector2Int[] neighbors = GetRegionNeighbors(centerX);
            int start = random.Next(neighbors.Length);
            int neighborLimit = random.Next(2, 6);
            for (int offset = 0; offset < neighborLimit && currentCount < minimumCount; offset++)
            {
                Vector2Int neighbor = new Vector2Int(centerX, centerY) +
                                      neighbors[(start + offset) % neighbors.Length];
                if (neighbor.x < 0 || neighbor.x >= width || neighbor.y < 0 || neighbor.y >= height)
                    continue;
                int neighborIndex = neighbor.y * width + neighbor.x;
                if (terrain[neighborIndex] != source) continue;
                terrain[neighborIndex] = target;
                currentCount++;
            }
        }
    }

    private static void EnsureLocalTerrainVariety(TerrainType[] terrain, int width, int height,
        int worldSeed)
    {
        int patchSize = Mathf.Clamp(Mathf.Min(width, height) / 18, 8, 12);
        int blockColumns = Mathf.CeilToInt(width / (float)patchSize);
        int blockRows = Mathf.CeilToInt(height / (float)patchSize);
        int offsetX = Mathf.Abs(worldSeed % patchSize);
        int offsetY = Mathf.Abs((worldSeed / patchSize) % patchSize);

        for (int blockY = -1; blockY < blockRows; blockY++)
        {
            for (int blockX = -1; blockX < blockColumns; blockX++)
            {
                int minX = blockX * patchSize - offsetX;
                int minY = blockY * patchSize - offsetY;
                int maxX = Mathf.Min(width, minX + patchSize + 2);
                int maxY = Mathf.Min(height, minY + patchSize + 2);
                if (maxX <= 0 || maxY <= 0 || minX >= width || minY >= height) continue;
                minX = Mathf.Max(0, minX);
                minY = Mathf.Max(0, minY);

                var coreTiles = new List<int>();
                int plains = 0;
                int hills = 0;
                int mountains = 0;
                for (int y = minY; y < maxY; y++)
                {
                    for (int x = minX; x < maxX; x++)
                    {
                        int index = y * width + x;
                        switch (terrain[index])
                        {
                            case TerrainType.Plains:
                                coreTiles.Add(index);
                                plains++;
                                break;
                            case TerrainType.Hills:
                                coreTiles.Add(index);
                                hills++;
                                break;
                            case TerrainType.Mountains:
                                coreTiles.Add(index);
                                mountains++;
                                break;
                        }
                    }
                }

                if (coreTiles.Count < patchSize * patchSize / 3) continue;
                int desiredHills = Mathf.Max(1, Mathf.RoundToInt(coreTiles.Count * 0.18f));
                int desiredPlains = Mathf.Max(1, Mathf.RoundToInt(coreTiles.Count * 0.28f));
                int terrainHash = unchecked(worldSeed + blockX * 92821 + blockY * 68917);
                bool addMountainPocket = ((terrainHash & 3) == 0) && coreTiles.Count >= 36;
                int desiredMountains = addMountainPocket
                    ? Mathf.Max(1, Mathf.RoundToInt(coreTiles.Count * 0.025f))
                    : 0;

                if (hills < desiredHills)
                {
                    ConvertBestScatteredTerrain(coreTiles, terrain, width, TerrainType.Plains,
                        TerrainType.Hills, desiredHills - hills, worldSeed, blockX, blockY);
                    hills = desiredHills;
                }
                if (plains < desiredPlains)
                {
                    ConvertBestScatteredTerrain(coreTiles, terrain, width, TerrainType.Hills,
                        TerrainType.Plains, desiredPlains - plains, worldSeed, blockX, blockY);
                }
                if (mountains < desiredMountains)
                {
                    int converted = ConvertBestLocalTerrain(coreTiles, terrain, width,
                        TerrainType.Hills, TerrainType.Mountains,
                        desiredMountains - mountains, worldSeed, blockX, blockY, true);
                    if (converted < desiredMountains - mountains)
                    {
                        ConvertBestLocalTerrain(coreTiles, terrain, width, TerrainType.Plains,
                            TerrainType.Mountains, desiredMountains - mountains - converted,
                            worldSeed, blockX, blockY, true);
                    }
                }
            }
        }

        ScatterSparseCoreTerrainPockets(terrain, width, height, worldSeed, patchSize);
        BreakUpDenseForestPatches(terrain, width, height, worldSeed, patchSize);
        ScatterClimateTerrainPockets(terrain, width, height, worldSeed, patchSize);
    }

    private static void ScatterSparseCoreTerrainPockets(TerrainType[] terrain, int width, int height,
        int worldSeed, int patchSize)
    {
        // The local ratio pass creates readable terrain patches. This second pass
        // adds a few isolated counterexamples inside unusually uniform regions.
        // It deliberately works on a coarse lattice so it cannot turn into noise.
        int spacing = Mathf.Clamp(patchSize + 1, 9, 14);
        int radius = Mathf.Clamp(patchSize / 2, 4, 6);
        for (int y = radius; y < height - radius; y += spacing)
        {
            for (int x = radius; x < width - radius; x += spacing)
            {
                int index = y * width + x;
                TerrainType source = terrain[index];
                if (!IsCoreTerrain(source)) continue;

                int plains = 0;
                int hills = 0;
                int mountains = 0;
                int core = 0;
                for (int sampleY = y - radius; sampleY <= y + radius; sampleY++)
                {
                    for (int sampleX = x - radius; sampleX <= x + radius; sampleX++)
                    {
                        TerrainType sample = terrain[sampleY * width + sampleX];
                        switch (sample)
                        {
                            case TerrainType.Plains:
                                plains++;
                                core++;
                                break;
                            case TerrainType.Hills:
                                hills++;
                                core++;
                                break;
                            case TerrainType.Mountains:
                                mountains++;
                                core++;
                                break;
                        }
                    }
                }

                int sampleArea = (radius * 2 + 1) * (radius * 2 + 1);
                if (core < sampleArea * 0.55f) continue;
                int sourceCount = source == TerrainType.Plains ? plains :
                    source == TerrainType.Hills ? hills : mountains;
                if (sourceCount < core * 0.68f) continue;

                int hash = unchecked(worldSeed * 73856093 ^ x * 19349663 ^ y * 83492791);
                int roll = hash & 0x7fffffff;
                TerrainType target;
                int chance;
                switch (source)
                {
                    case TerrainType.Plains:
                        chance = 66;
                        target = roll % 10 == 0 ? TerrainType.Mountains :
                            roll % 6 == 0 ? TerrainType.Forest : TerrainType.Hills;
                        break;
                    case TerrainType.Hills:
                        chance = 60;
                        target = roll % 7 == 0 ? TerrainType.Mountains : TerrainType.Plains;
                        break;
                    case TerrainType.Mountains:
                        chance = 42;
                        target = roll % 3 == 0 ? TerrainType.Plains : TerrainType.Hills;
                        break;
                    default:
                        continue;
                }
                if (roll % 100 >= chance) continue;

                // Keep the point isolated. Existing target neighbors are left to
                // the ratio pass, while this pass only creates sparse outliers.
                if (CountNeighborTerrain(terrain, width, x, y, target) > 1) continue;
                terrain[index] = target;
            }
        }
    }

    private static void ScatterClimateTerrainPockets(TerrainType[] terrain, int width, int height,
        int worldSeed, int patchSize)
    {
        int spacing = Mathf.Clamp(patchSize + 1, 9, 14);
        int radius = Mathf.Clamp(patchSize / 2, 4, 6);
        int sampleArea = (radius * 2 + 1) * (radius * 2 + 1);
        for (int y = radius; y < height - radius; y += spacing)
        {
            for (int x = radius; x < width - radius; x += spacing)
            {
                int index = y * width + x;
                TerrainType source = terrain[index];
                if (!IsClimateTerrain(source)) continue;

                int familyCount = 0;
                int sourceCount = 0;
                for (int sampleY = y - radius; sampleY <= y + radius; sampleY++)
                {
                    for (int sampleX = x - radius; sampleX <= x + radius; sampleX++)
                    {
                        TerrainType sample = terrain[sampleY * width + sampleX];
                        if (!IsSameClimateFamily(source, sample)) continue;
                        familyCount++;
                        if (sample == source) sourceCount++;
                    }
                }

                if (familyCount < sampleArea * 0.50f || sourceCount < familyCount * 0.68f)
                    continue;

                int hash = unchecked(worldSeed * 83492791 ^ x * 19349663 ^ y * 73856093);
                int roll = hash & 0x7fffffff;
                TerrainType target;
                int chance;
                switch (source)
                {
                    case TerrainType.Desert:
                        chance = 54;
                        target = TerrainType.DesertHills;
                        break;
                    case TerrainType.DesertHills:
                        chance = 42;
                        target = TerrainType.Desert;
                        break;
                    case TerrainType.Snow:
                        chance = 62;
                        target = roll % 9 == 0 ? TerrainType.SnowMountains : TerrainType.SnowHills;
                        break;
                    case TerrainType.SnowHills:
                        chance = 48;
                        target = roll % 8 == 0 ? TerrainType.SnowMountains : TerrainType.Snow;
                        break;
                    case TerrainType.SnowMountains:
                        chance = 48;
                        target = roll % 4 == 0 ? TerrainType.Snow : TerrainType.SnowHills;
                        break;
                    default:
                        continue;
                }

                if (roll % 100 >= chance || CountNeighborTerrain(terrain, width, x, y, target) > 1)
                    continue;
                terrain[index] = target;
            }
        }
    }

    private static bool IsClimateTerrain(TerrainType terrain)
    {
        return terrain == TerrainType.Desert || terrain == TerrainType.DesertHills ||
               terrain == TerrainType.Snow || terrain == TerrainType.SnowHills ||
               terrain == TerrainType.SnowMountains;
    }

    private static bool IsSameClimateFamily(TerrainType source, TerrainType sample)
    {
        bool sourceIsDesert = source == TerrainType.Desert || source == TerrainType.DesertHills;
        if (sourceIsDesert)
        {
            return sample == TerrainType.Desert || sample == TerrainType.DesertHills ||
                   sample == TerrainType.Oasis;
        }

        return sample == TerrainType.Snow || sample == TerrainType.SnowHills ||
               sample == TerrainType.SnowMountains;
    }

    private static bool IsCoreTerrain(TerrainType terrain)
    {
        return terrain == TerrainType.Plains || terrain == TerrainType.Hills ||
               terrain == TerrainType.Mountains;
    }

    private static void BreakUpDenseForestPatches(TerrainType[] terrain, int width, int height,
        int worldSeed, int patchSize)
    {
        int spacing = Mathf.Clamp(patchSize + 4, 12, 18);
        int radius = Mathf.Clamp(patchSize / 2, 4, 6);
        int sampleArea = (radius * 2 + 1) * (radius * 2 + 1);
        for (int y = radius; y < height - radius; y += spacing)
        {
            for (int x = radius; x < width - radius; x += spacing)
            {
                int index = y * width + x;
                if (terrain[index] != TerrainType.Forest) continue;

                int forest = 0;
                for (int sampleY = y - radius; sampleY <= y + radius; sampleY++)
                {
                    for (int sampleX = x - radius; sampleX <= x + radius; sampleX++)
                    {
                        if (terrain[sampleY * width + sampleX] == TerrainType.Forest) forest++;
                    }
                }

                if (forest < sampleArea * 0.54f) continue;
                int hash = unchecked(worldSeed * 83492791 ^ x * 19349663 ^ y * 73856093);
                if ((hash & 0x7fffffff) % 100 >= 24) continue;
                terrain[index] = ((hash & 0x7fffffff) % 9 == 0)
                    ? TerrainType.Hills
                    : TerrainType.Plains;
            }
        }
    }

    private static int ConvertBestLocalTerrain(List<int> tiles, TerrainType[] terrain, int width,
        TerrainType source, TerrainType target, int amount, int worldSeed, int blockX, int blockY,
        bool preferHighNoise)
    {
        if (amount <= 0) return 0;
        var candidates = new List<(int index, float score)>();
        foreach (int index in tiles)
        {
            if (terrain[index] != source) continue;
            int x = index % width;
            int y = index / width;
            float noise = Mathf.PerlinNoise(
                x * 0.16f + worldSeed * 0.00017f + blockX * 0.31f,
                y * 0.16f + worldSeed * 0.00011f + blockY * 0.29f);
            int nearbyTarget = CountNeighborTerrain(terrain, width, x, y, target);
            int nearbySource = CountNeighborTerrain(terrain, width, x, y, source);
            float score = nearbyTarget * 2.5f - nearbySource * 0.15f +
                          (preferHighNoise ? noise : 1f - noise);
            candidates.Add((index, score));
        }

        candidates.Sort((left, right) => right.score.CompareTo(left.score));
        int converted = 0;
        for (int index = 0; index < candidates.Count && converted < amount; index++)
        {
            terrain[candidates[index].index] = target;
            converted++;
        }
        return converted;
    }

    private static int ConvertBestScatteredTerrain(List<int> tiles, TerrainType[] terrain, int width,
        TerrainType source, TerrainType target, int amount, int worldSeed, int blockX, int blockY)
    {
        if (amount <= 0) return 0;
        var candidates = new List<(int index, float score)>();
        foreach (int index in tiles)
        {
            if (terrain[index] != source) continue;
            int x = index % width;
            int y = index / width;
            int nearbyTarget = CountNeighborTerrain(terrain, width, x, y, target);
            float noise = Mathf.PerlinNoise(
                x * 0.19f + worldSeed * 0.00013f + blockX * 0.37f,
                y * 0.19f + worldSeed * 0.00009f + blockY * 0.41f);
            // Prefer isolated pockets over extending an existing patch.
            candidates.Add((index, -nearbyTarget * 3f + noise));
        }

        candidates.Sort((left, right) => right.score.CompareTo(left.score));
        int converted = 0;
        for (int index = 0; index < candidates.Count && converted < amount; index++)
        {
            terrain[candidates[index].index] = target;
            converted++;
        }
        return converted;
    }

    private static int CountNeighborTerrain(TerrainType[] terrain, int width, int x, int y,
        TerrainType target)
    {
        int count = 0;
        foreach (Vector2Int direction in GetRegionNeighbors(x))
        {
            int nextX = x + direction.x;
            int nextY = y + direction.y;
            if (nextX < 0 || nextX >= width || nextY < 0 || nextY * width + nextX >= terrain.Length)
                continue;
            if (terrain[nextY * width + nextX] == target) count++;
        }
        return count;
    }

    public static bool IsWater(TerrainType terrain)
    {
        return terrain == TerrainType.DeepWater || terrain == TerrainType.ShallowWater;
    }

    public static bool IsMountain(TerrainType terrain)
    {
        return terrain == TerrainType.Mountains || terrain == TerrainType.SnowMountains;
    }

    public static TerrainType GetGameplayTerrain(TerrainType terrain)
    {
        return terrain switch
        {
            TerrainType.Desert => TerrainType.Plains,
            TerrainType.Oasis => TerrainType.Marsh,
            TerrainType.Garden => TerrainType.Forest,
            TerrainType.Snow => TerrainType.Plains,
            TerrainType.DesertHills => TerrainType.Hills,
            TerrainType.SnowHills => TerrainType.Hills,
            TerrainType.SnowMountains => TerrainType.Mountains,
            _ => terrain
        };
    }

    private static float FractalNoise(float x, float y)
    {
        float value = 0f;
        float amplitude = 0.58f;
        float frequency = 1f;
        float total = 0f;

        for (int octave = 0; octave < 4; octave++)
        {
            value += Mathf.PerlinNoise(x * frequency, y * frequency) * amplitude;
            total += amplitude;
            amplitude *= 0.5f;
            frequency *= 2.05f;
        }

        return value / total;
    }

    private static float[] SmoothHeightField(float[] source, int width, int height)
    {
        var smoothed = new float[source.Length];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float weightedSum = source[y * width + x] * 0.60f;
                float weight = 0.60f;
                foreach (Vector2Int direction in GetRegionNeighbors(x))
                {
                    int nextX = x + direction.x;
                    int nextY = y + direction.y;
                    if (nextX < 0 || nextX >= width || nextY < 0 || nextY >= height) continue;

                    weightedSum += source[nextY * width + nextX] * 0.06666667f;
                    weight += 0.06666667f;
                }

                smoothed[y * width + x] = weightedSum / weight;
            }
        }

        return smoothed;
    }

    private static void PlaceSettlements(GeneratedWorld world, int count, System.Random random)
    {
        int minimumDistance = Mathf.Max(8, world.width / Mathf.Max(8, count));
        int attempts = count * 500;
        bool[] settlementRegion = FindLargestPassableRegion(world);
        var usedNames = new HashSet<string>();
        while (world.locations.Count < count && attempts-- > 0)
        {
            var tile = new Vector2Int(random.Next(5, world.width - 5), random.Next(5, world.height - 5));
            TerrainType terrain = GetTerrain(world, tile);
            if (terrain != TerrainType.Plains && terrain != TerrainType.Forest &&
                terrain != TerrainType.Hills && terrain != TerrainType.Garden)
            {
                continue;
            }

            if (!settlementRegion[tile.y * world.width + tile.x])
            {
                continue;
            }

            if (!IsFarEnough(world.locations, tile, minimumDistance))
            {
                continue;
            }

            int index = world.locations.Count;
            // 当前世界只有城市聚落；每座城市对应一个区域核心。
            SettlementRace race = (SettlementRace)(index % 3);
            var location = new WorldLocation
            {
                name = CreateUniqueSettlementName(random, usedNames),
                type = WorldLocationType.City,
                tile = tile,
                race = race
            };
            location.RollCityAttributes(random);
            world.locations.Add(location);
        }
    }

    private static bool[] FindLargestPassableRegion(GeneratedWorld world)
    {
        int tileCount = world.width * world.height;
        var visited = new bool[tileCount];
        var largest = new List<int>();
        var queue = new Queue<int>();
        for (int start = 0; start < tileCount; start++)
        {
            if (visited[start] || float.IsPositiveInfinity(GetRoadCost(world.terrain[start])))
            {
                visited[start] = true;
                continue;
            }

            var region = new List<int>();
            visited[start] = true;
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                region.Add(current);
                int currentX = current % world.width;
                int currentY = current / world.width;

                foreach (Vector2Int direction in GetRegionNeighbors(currentX))
                {
                    int nextX = currentX + direction.x;
                    int nextY = currentY + direction.y;
                    if (nextX < 0 || nextX >= world.width || nextY < 0 || nextY >= world.height)
                    {
                        continue;
                    }

                    int next = nextY * world.width + nextX;
                    if (visited[next] || float.IsPositiveInfinity(GetRoadCost(world.terrain[next])))
                    {
                        continue;
                    }

                    visited[next] = true;
                    queue.Enqueue(next);
                }
            }

            if (region.Count > largest.Count)
            {
                largest = region;
            }
        }

        var result = new bool[tileCount];
        foreach (int index in largest)
        {
            result[index] = true;
        }
        return result;
    }

    private static void PlaceLandmarks(GeneratedWorld world, int count, System.Random random)
    {
        int startCount = world.locations.Count;
        int attempts = count * 500;

        while (world.locations.Count < startCount + count && attempts-- > 0)
        {
            var tile = new Vector2Int(random.Next(4, world.width - 4), random.Next(4, world.height - 4));
            TerrainType terrain = GetTerrain(world, tile);
            if (IsWater(terrain) || !IsFarEnough(world.locations, tile, 6))
            {
                continue;
            }

            int index = world.locations.Count - startCount;
            WorldLocationType type = index % 3 == 0
                ? WorldLocationType.Fortress
                : index % 2 == 0 ? WorldLocationType.AncientSite : WorldLocationType.Ruins;
            world.locations.Add(new WorldLocation
            {
                name = LandmarkNames[random.Next(LandmarkNames.Length)],
                type = type,
                tile = tile
            });
        }
    }

    private static void PlaceGatheringLocations(GeneratedWorld world, System.Random random)
    {
        if (world.regionCities == null || world.regionCities.Count == 0 ||
            world.regionOwner == null) return;

        var roadTiles = new HashSet<Vector2Int>();
        foreach (WorldRoad road in world.roads)
        {
            if (road?.tiles == null) continue;
            foreach (Vector2Int tile in road.tiles) roadTiles.Add(tile);
        }

        // 每个城市区域开局放置 2-4 个采集点。
        for (int region = 0; region < world.regionCities.Count; region++)
        {
            int target = random.Next(2, 5);
            int placed = 0;
            int attempts = 900;
            WorldLocation city = world.regionCities[region];
            while (placed < target && attempts-- > 0)
            {
                int tileIndex = random.Next(world.regionOwner.Length);
                if (world.regionOwner[tileIndex] != region) continue;
                var tile = new Vector2Int(tileIndex % world.width, tileIndex / world.width);
                TerrainType terrain = GetTerrain(world, tile);
                if (IsWater(terrain) || roadTiles.Contains(tile) ||
                    !IsFarEnough(world.locations, tile, 3)) continue;
                if (IsMountain(terrain) && !HasPassableNeighbor(world, tile)) continue;

                float cityDistance = Vector2Int.Distance(tile, city.tile);
                GatheringLocationDefinition definition = PickDefinitionForTerrain(
                    terrain, city, cityDistance, random);
                if (definition == null) continue;
                GatheringRichness richness = GatheringLocationSystem.RollRichness(random);
                world.locations.Add(new WorldLocation
                {
                    name = definition.displayName,
                    type = WorldLocationType.Gathering,
                    tile = tile,
                    gathering = GatheringLocationSystem.CreateState(definition, richness, random)
                });
                placed++;
            }
        }
    }

    private static GatheringLocationDefinition PickDefinitionForTerrain(TerrainType terrain,
        WorldLocation city, float cityDistance, System.Random random)
    {
        TerrainType gameplayTerrain = GetGameplayTerrain(terrain);
        var candidates = new List<GatheringLocationDefinition>();
        int[] rankWeights = { 30, 25, 18, 12, 8, 5, 2 };
        int mineralDiscovery = city == null ? 50 : city.mineralDiscovery;
        int ecologyRichness = city == null ? 50 : city.ecologyRichness;
        int magicDensity = city == null ? 50 : city.magicDensity;
        foreach (GatheringLocationDefinition definition in GatheringLocationSystem.Definitions)
        {
            if (!Array.Exists(definition.allowedTerrain, allowed => allowed == gameplayTerrain)) continue;
            // 高阶资源只在更远的荒野中生成，阶位权重遵循 location.txt。
            if (definition.rank >= 4 && cityDistance < definition.rank * 2f) continue;
            int resourceAffinity;
            if (definition.resourceType == GatheringResourceType.Mineral)
                resourceAffinity = mineralDiscovery;
            else if (definition.resourceType == GatheringResourceType.MagicStone ||
                     definition.resourceType == GatheringResourceType.Soul)
                resourceAffinity = magicDensity;
            else
                resourceAffinity = ecologyRichness;
            int weight = Mathf.RoundToInt(rankWeights[definition.rank - 1] *
                                          (0.5f + resourceAffinity / 100f));
            for (int repeat = 0; repeat < Mathf.Max(1, weight); repeat++) candidates.Add(definition);
        }
        return candidates.Count == 0 ? null : candidates[random.Next(candidates.Count)];
    }

    private static bool HasPassableNeighbor(GeneratedWorld world, Vector2Int tile)
    {
        foreach (Vector2Int direction in GetRegionNeighbors(tile.x))
        {
            Vector2Int neighbor = tile + direction;
            if (neighbor.x < 0 || neighbor.x >= world.width ||
                neighbor.y < 0 || neighbor.y >= world.height) continue;
            TerrainType terrain = GetTerrain(world, neighbor);
            if (!IsWater(terrain) && !IsMountain(terrain)) return true;
        }
        return false;
    }

    private static bool IsFarEnough(List<WorldLocation> locations, Vector2Int tile, int distance)
    {
        int squaredDistance = distance * distance;
        foreach (WorldLocation location in locations)
        {
            if ((location.tile - tile).sqrMagnitude < squaredDistance)
            {
                return false;
            }
        }

        return true;
    }

    private static TerrainType GetTerrain(GeneratedWorld world, Vector2Int tile)
    {
        return world.terrain[tile.y * world.width + tile.x];
    }

    private static string CreateSettlementName(System.Random random)
    {
        return Prefixes[random.Next(Prefixes.Length)] + SettlementSuffixes[random.Next(SettlementSuffixes.Length)];
    }

    private static string CreateUniqueSettlementName(System.Random random, HashSet<string> usedNames)
    {
        for (int attempt = 0; attempt < 64; attempt++)
        {
            string candidate = CreateSettlementName(random);
            if (usedNames.Add(candidate))
            {
                return candidate;
            }
        }

        // 兜底：加序号确保唯一
        string fallback = CreateSettlementName(random);
        int index = 2;
        while (!usedNames.Add(fallback))
        {
            fallback = CreateSettlementName(random) + index;
            index++;
        }
        return fallback;
    }

    private static Texture2D Render(GeneratedWorld world)
    {
        int textureWidth = Mathf.CeilToInt((world.width - 1) * HexHorizontalStep +
                                           BaseTileFootprint);
        int textureHeight = Mathf.CeilToInt((world.height - 0.5f) * HexVerticalStep +
                                            BaseTileFootprint);
        var texture = new Texture2D(textureWidth, textureHeight, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "Generated World Map"
        };
        var pixels = new Color32[textureWidth * textureHeight];
        Color32 background = TerrainColors[(int)TerrainType.DeepWater];
        Array.Fill(pixels, background);
        var grassTiles = new TerrainTextureData[TerrainVariantCount];
        var atlasGrassTiles = new TerrainTextureData[TerrainVariantCount];
        var hillTiles = new TerrainTextureData[TerrainVariantCount];
        var atlasHillTiles = new TerrainTextureData[TerrainVariantCount];
        var forestTiles = new TerrainTextureData[TerrainVariantCount];
        var atlasForestTiles = new TerrainTextureData[TerrainVariantCount];
        var mountainTiles = new TerrainTextureData[MountainVariantCount];
        var atlasMountainTiles = new TerrainTextureData[MountainVariantCount];
        var marshTiles = new TerrainTextureData[TerrainVariantCount];
        var atlasMarshTiles = new TerrainTextureData[TerrainVariantCount];
        world.grassTileTextures = new Texture2D[TerrainVariantCount];
        world.hillTileTextures = new Texture2D[TerrainVariantCount];
        world.forestTileTextures = new Texture2D[TerrainVariantCount];
        world.mountainTileTextures = new Texture2D[MountainVariantCount];
        world.marshTileTextures = new Texture2D[TerrainVariantCount];
        for (int variant = 0; variant < TerrainVariantCount; variant++)
        {
            grassTiles[variant] = LoadTerrainTexture($"Images/plot/grass_{variant}",
                TerrainTextureResolution, TerrainTextureResolution,
                TerrainTextureResolution, TerrainTextureResolution);
            world.grassTileTextures[variant] = CreateTerrainTexture(grassTiles[variant],
                $"Grass Tile {variant} 512");
            atlasGrassTiles[variant] = CreateDownsampledTerrainTexture(grassTiles[variant],
                BaseTileFootprint, BaseTileFootprint);
            hillTiles[variant] = LoadTerrainTexture($"Images/plot/hill_{variant}",
                TerrainTextureResolution, TerrainTextureResolution,
                TerrainTextureResolution, TerrainTextureResolution);
            world.hillTileTextures[variant] = CreateTerrainTexture(hillTiles[variant],
                $"Hill Tile {variant} 512");
            atlasHillTiles[variant] = CreateDownsampledTerrainTexture(hillTiles[variant],
                BaseTileFootprint, BaseTileFootprint);
            forestTiles[variant] = LoadTerrainTexture($"Images/plot/forest_{variant}",
                TerrainTextureResolution, TerrainTextureResolution,
                TerrainTextureResolution, TerrainTextureResolution);
            world.forestTileTextures[variant] = CreateTerrainTexture(forestTiles[variant],
                $"Forest Tile {variant} 512");
            atlasForestTiles[variant] = CreateDownsampledTerrainTexture(forestTiles[variant],
                BaseTileFootprint, BaseTileFootprint);
            marshTiles[variant] = LoadTerrainTexture($"Images/plot/swamp_{variant}",
                TerrainTextureResolution, TerrainTextureResolution,
                TerrainTextureResolution, TerrainTextureResolution);
            world.marshTileTextures[variant] = CreateTerrainTexture(marshTiles[variant],
                $"Marsh Tile {variant} 512");
            atlasMarshTiles[variant] = CreateDownsampledTerrainTexture(marshTiles[variant],
                BaseTileFootprint, BaseTileFootprint);
        }
        for (int variant = 0; variant < MountainVariantCount; variant++)
        {
            mountainTiles[variant] = LoadTerrainTexture($"Images/plot/mountain_{variant}",
                TerrainTextureResolution, TerrainTextureResolution,
                TerrainTextureResolution, TerrainTextureResolution, false);
            world.mountainTileTextures[variant] = CreateTerrainTexture(mountainTiles[variant],
                $"Mountain Tile {variant} 512");
            atlasMountainTiles[variant] = CreateDownsampledTerrainTexture(mountainTiles[variant],
                BaseTileFootprint, BaseTileFootprint);
        }
        var desertSet = LoadTerrainSet(DesertResources, "Desert");
        var desertHillSet = LoadTerrainSet(DesertHillResources, "Desert Hill");
        var oasisSet = LoadTerrainSet(OasisResources, "Oasis");
        var gardenSet = LoadTerrainSet(GardenResources, "Garden");
        var snowSet = LoadTerrainSet(SnowResources, "Snow");
        var snowHillSet = LoadTerrainSet(SnowHillResources, "Snow Hill");
        var snowMountainSet = LoadTerrainSet(SnowMountainResources, "Snow Mountain", false);
        var seaSet = LoadTerrainSet(SeaResources, "Sea");
        world.desertTileTextures = desertSet.textures;
        world.desertHillTileTextures = desertHillSet.textures;
        world.oasisTileTextures = oasisSet.textures;
        world.gardenTileTextures = gardenSet.textures;
        world.snowTileTextures = snowSet.textures;
        world.snowHillTileTextures = snowHillSet.textures;
        world.snowMountainTileTextures = snowMountainSet.textures;
        world.seaTileTextures = seaSet.textures;
        TerrainTextureData[] atlasRoadTiles = CreateRoadTileTextures(world);

        world.terrainAtlas = new TerrainTextureData[world.width * world.height];
        // Paint a continuous projected-hex base first. It closes sub-pixel gaps
        // around transparent illustrated silhouettes and keeps adjacent terrain
        // types continuous beneath their overlapping artwork.
        for (int y = 0; y < world.height; y++)
        {
            for (int x = 0; x < world.width; x++)
            {
                FillHex(pixels, textureWidth, textureHeight, x, y, GroundColor(world, x, y), 0f);
            }
        }

        // Keep a compact copy in the overview atlas.  The main map draws the
        // original 512x512 texture per visible tile on top of this fallback.
        for (int depth = world.height * 2 - 1; depth >= 0; depth--)
        {
            for (int x = 0; x < world.width; x++)
            {
                int rowValue = depth - (x & 1);
                if (rowValue < 0 || (rowValue & 1) != 0) continue;
                int y = rowValue / 2;
                if (y >= world.height) continue;
                int index = y * world.width + x;
                TerrainType tileTerrain = world.terrain[index];
                int variant = GetTerrainVariant(world, tileTerrain, index);
                TerrainTextureData atlasTile = tileTerrain switch
                {
                    TerrainType.DeepWater or TerrainType.ShallowWater => seaSet.atlas[variant],
                    TerrainType.Hills => atlasHillTiles[variant],
                    TerrainType.Forest => atlasForestTiles[variant],
                    TerrainType.Mountains => atlasMountainTiles[variant],
                    TerrainType.Marsh => atlasMarshTiles[variant],
                    TerrainType.Desert => desertSet.atlas[variant],
                    TerrainType.DesertHills => desertHillSet.atlas[variant],
                    TerrainType.Oasis => oasisSet.atlas[variant],
                    TerrainType.Garden => gardenSet.atlas[variant],
                    TerrainType.Snow => snowSet.atlas[variant],
                    TerrainType.SnowHills => snowHillSet.atlas[variant],
                    TerrainType.SnowMountains => snowMountainSet.atlas[variant],
                    _ => atlasGrassTiles[variant]
                };
                if (SupportsGrassRoadArtwork(tileTerrain))
                {
                    int roadVariant = world.roadConnections[index];
                    if (roadVariant < atlasRoadTiles.Length && atlasRoadTiles[roadVariant] != null)
                    {
                        atlasTile = atlasRoadTiles[roadVariant];
                    }
                }
                world.terrainAtlas[index] = atlasTile;
                if (atlasTile != null)
                {
                    DrawTileTexture(pixels, textureWidth, textureHeight, x, y, atlasTile);
                }
            }
        }

        texture.SetPixels32(pixels);
        // The generated map is only rendered by the GUI. Discard Unity's CPU
        // copy after upload because the world atlas is substantially larger than
        // an individual terrain source.
        texture.Apply(false, true);
        return texture;
    }

    private static Color32 GroundColor(GeneratedWorld world, int x, int y)
    {
        Color color = TerrainColors[(int)world.terrain[y * world.width + x]];
        float variation = Mathf.PerlinNoise(x * 0.31f, y * 0.31f) * 0.12f - 0.06f;
        return new Color(Mathf.Clamp01(color.r + variation), Mathf.Clamp01(color.g + variation),
            Mathf.Clamp01(color.b + variation), color.a);
    }

    internal static string SiteResource(SiteKind kind) => $"Images/plot/Sites/{kind}";

    // 与近景共用地点索引。地图纹理已释放 CPU 副本，只更新发生变化的 64×64 区域。
    internal static void SetSiteTile(GeneratedWorld world, Vector2Int tile, WorldLocation location)
    {
        int index = tile.y * world.width + tile.x;
        world.siteTiles.TryGetValue(index, out var old);
        if (location == null) world.siteTiles.Remove(index);
        else world.siteTiles[index] = location;
        if (world.terrainAtlas == null || old?.site.kind == location?.site.kind) return;

        if (location != null && !world.siteAtlas.ContainsKey(location.site.kind))
        {
            var kind = location.site.kind;
            var data = LoadTerrainTexture(SiteResource(kind), BaseTileFootprint, BaseTileFootprint,
                BaseTileFootprint, BaseTileFootprint, preserveAlpha: true);
            world.siteAtlas.Add(kind, data);
        }

        const int size = BaseTileFootprint;
        int left = Mathf.RoundToInt(tile.x * HexHorizontalStep);
        int bottom = Mathf.RoundToInt((tile.y + (tile.x & 1) * 0.5f) * HexVerticalStep);
        var pixels = BuildTilePatch(world, tile, left, bottom);
        world.atlasPatch ??= new Texture2D(size, size, TextureFormat.RGBA32, false);
        world.atlasPatch.SetPixels32(pixels);
        world.atlasPatch.Apply(false, false);
        Graphics.CopyTexture(world.atlasPatch, 0, 0, 0, 0, size, size, world.texture, 0, 0, left, bottom);
    }

    // 同原图的底色和纵深顺序，重绘所有与此画布相交的格子。迁移时同时恢复道路和邻格轮廓。
    private static Color32[] BuildTilePatch(GeneratedWorld world, Vector2Int tile, int left, int bottom)
    {
        const int size = BaseTileFootprint;
        var pixels = new Color32[size * size];
        Array.Fill(pixels, (Color32)TerrainColors[(int)TerrainType.DeepWater]);
        int minX = Mathf.Max(0, tile.x - 1), maxX = Mathf.Min(world.width - 1, tile.x + 1);
        int minY = Mathf.Max(0, tile.y - 2), maxY = Mathf.Min(world.height - 1, tile.y + 2);
        for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
                FillHex(pixels, size, size, x, y, GroundColor(world, x, y), 0f, left, bottom);

        for (int depth = maxY * 2 + 1; depth >= minY * 2; depth--)
        {
            for (int x = minX; x <= maxX; x++)
            {
                if ((depth & 1) != (x & 1)) continue;
                int y = depth / 2;
                int index = y * world.width + x;
                var source = world.terrainAtlas[index];
                if (world.siteTiles.TryGetValue(index, out var loc))
                    source = world.siteAtlas[loc.site.kind] ?? source;
                if (source != null)
                    DrawTileTexture(pixels, size, size, x, y, source, left, bottom);
            }
        }
        return pixels;
    }

    public static int GetGrassVariant(GeneratedWorld world, int tileIndex)
    {
        if (world?.grassVariants == null || tileIndex < 0 ||
            tileIndex >= world.grassVariants.Length)
        {
            return 0;
        }
        return world.grassVariants[tileIndex] % TerrainVariantCount;
    }

    public static int GetHillVariant(GeneratedWorld world, int tileIndex)
    {
        if (world?.hillVariants == null || tileIndex < 0 ||
            tileIndex >= world.hillVariants.Length)
        {
            return 0;
        }
        return world.hillVariants[tileIndex] % TerrainVariantCount;
    }

    public static int GetForestVariant(GeneratedWorld world, int tileIndex)
    {
        if (world?.forestVariants == null || tileIndex < 0 ||
            tileIndex >= world.forestVariants.Length)
        {
            return 0;
        }
        return world.forestVariants[tileIndex] % TerrainVariantCount;
    }

    public static int GetTerrainVariant(GeneratedWorld world, TerrainType terrain, int tileIndex)
    {
        return terrain switch
        {
            TerrainType.Hills => GetHillVariant(world, tileIndex),
            TerrainType.Forest => GetForestVariant(world, tileIndex),
            TerrainType.Mountains => world?.mountainVariants != null &&
                                     tileIndex >= 0 && tileIndex < world.mountainVariants.Length
                ? world.mountainVariants[tileIndex] % MountainVariantCount
                : 0,
            TerrainType.Marsh => world?.marshVariants != null &&
                                 tileIndex >= 0 && tileIndex < world.marshVariants.Length
                ? world.marshVariants[tileIndex] % TerrainVariantCount
                : 0,
            TerrainType.Desert => GetClimateTerrainVariant(world, tileIndex, TerrainVariantCount),
            TerrainType.DesertHills => GetClimateTerrainVariant(world, tileIndex, TerrainVariantCount),
            TerrainType.Oasis => GetClimateTerrainVariant(world, tileIndex, OasisVariantCount),
            TerrainType.Garden => GetClimateTerrainVariant(world, tileIndex, GardenVariantCount),
            TerrainType.Snow => GetClimateTerrainVariant(world, tileIndex, TerrainVariantCount),
            TerrainType.SnowHills => GetClimateTerrainVariant(world, tileIndex, SnowHillVariantCount),
            TerrainType.SnowMountains => GetClimateTerrainVariant(
                world, tileIndex, SnowMountainVariantCount),
            TerrainType.DeepWater or TerrainType.ShallowWater => 0,
            _ => GetGrassVariant(world, tileIndex)
        };
    }

    public static Texture2D[] GetTerrainTileTextures(GeneratedWorld world, TerrainType terrain)
    {
        if (world == null) return null;
        return terrain switch
        {
            TerrainType.DeepWater or TerrainType.ShallowWater => world.seaTileTextures,
            TerrainType.Hills => world.hillTileTextures,
            TerrainType.Forest => world.forestTileTextures,
            TerrainType.Mountains => world.mountainTileTextures,
            TerrainType.Marsh => world.marshTileTextures,
            TerrainType.Desert => world.desertTileTextures,
            TerrainType.DesertHills => world.desertHillTileTextures,
            TerrainType.Oasis => world.oasisTileTextures,
            TerrainType.Garden => world.gardenTileTextures,
            TerrainType.Snow => world.snowTileTextures,
            TerrainType.SnowHills => world.snowHillTileTextures,
            TerrainType.SnowMountains => world.snowMountainTileTextures,
            _ => world.grassTileTextures
        };
    }

    private static int GetClimateTerrainVariant(GeneratedWorld world, int tileIndex, int count)
    {
        if (world?.climateTerrainVariants == null || tileIndex < 0 ||
            tileIndex >= world.climateTerrainVariants.Length || count <= 0)
        {
            return 0;
        }
        return world.climateTerrainVariants[tileIndex] % count;
    }

    private static bool SupportsGrassRoadArtwork(TerrainType terrain)
    {
        return terrain == TerrainType.Plains || terrain == TerrainType.Hills ||
               terrain == TerrainType.Forest || terrain == TerrainType.Marsh ||
               terrain == TerrainType.Garden;
    }

    private static TerrainTextureData[] CreateRoadTileTextures(GeneratedWorld world)
    {
        var roadTiles = new TerrainTextureData[RoadTileCount];
        var sources = new Dictionary<string, TerrainTextureData>();
        foreach ((RoadEdge edges, string resource, bool mirror) in RoadTileSources)
        {
            if (!sources.TryGetValue(resource, out TerrainTextureData source))
            {
                source = LoadTerrainTexture($"Images/plot/{resource}",
                    TerrainTextureResolution, TerrainTextureResolution,
                    TerrainTextureResolution, TerrainTextureResolution);
                sources.Add(resource, source);
            }
            roadTiles[(int)edges] = mirror ? MirrorTerrainTexture(source) : source;
        }

        var roadBaseSources = new List<TerrainTextureData>();
        for (int i = 0; i < 9; i++)
        {
            if (sources.TryGetValue(RoadTileSources[i].resource, out TerrainTextureData source))
                roadBaseSources.Add(source);
        }
        TerrainTextureData roadBase = CreateRoadBase(roadBaseSources);
        var roadSurfaces = new bool[RoadTileCount][];
        for (int mask = 1; mask < roadTiles.Length; mask++)
        {
            if (roadTiles[mask] != null) roadSurfaces[mask] = ExtractRoadSurface(roadTiles[mask]);
        }

        world.roadTileTextures = new Texture2D[RoadTileCount];
        var atlasTiles = new TerrainTextureData[RoadTileCount];
        // Only upload combinations actually present in this world. Zero means
        // no road. Current generation admits one or two edges per tile.
        foreach (byte connections in world.roadConnections)
        {
            if (connections == 0 || world.roadTileTextures[connections] != null) continue;
            TerrainTextureData tile = roadTiles[connections] ??
                                      ComposeRoadTile(connections, roadTiles, roadSurfaces, roadBase);
            world.roadTileTextures[connections] = CreateTerrainTexture(tile,
                $"Road Tile {connections} 512");
            atlasTiles[connections] = CreateDownsampledTerrainTexture(tile,
                BaseTileFootprint, BaseTileFootprint);
        }
        return atlasTiles;
    }

    private static TerrainTextureData MirrorTerrainTexture(TerrainTextureData source)
    {
        if (source == null) return null;
        var pixels = new Color32[source.pixels.Length];
        for (int y = 0; y < source.height; y++)
        {
            for (int x = 0; x < source.width; x++)
            {
                pixels[y * source.width + x] = source.pixels[
                    y * source.width + source.width - 1 - x];
            }
        }
        return new TerrainTextureData { pixels = pixels, width = source.width, height = source.height };
    }

    private static TerrainTextureData CreateRoadBase(List<TerrainTextureData> sources)
    {
        if (sources == null || sources.Count == 0) return null;
        TerrainTextureData first = sources[0];
        var pixels = new Color32[first.pixels.Length];
        for (int index = 0; index < pixels.Length; index++)
        {
            int bestScore = int.MinValue;
            foreach (TerrainTextureData source in sources)
            {
                Color32 color = source.pixels[index];
                if (color.a == 0) continue;
                // Road paving is magenta/brown; selecting the strongest green
                // pixel reconstructs the common grass beneath the nine curves.
                int score = color.g * 2 - color.r - color.b;
                if (score <= bestScore) continue;
                bestScore = score;
                pixels[index] = color;
            }
        }
        return new TerrainTextureData { pixels = pixels, width = first.width, height = first.height };
    }

    private static TerrainTextureData ComposeRoadTile(int connections,
        TerrainTextureData[] roadTiles, bool[][] roadSurfaces, TerrainTextureData roadBase)
    {
        if (roadBase == null) return null;
        var pixels = (Color32[])roadBase.pixels.Clone();
        // One-edge masks occur at settlement endpoints. Two-edge masks use a
        // complete source tile and do not enter this composition path.
        for (int edge = 1; edge < RoadTileCount; edge <<= 1)
        {
            if ((connections & edge) == 0) continue;
            int opposite = ((edge << 3) | (edge >> 3)) & (RoadTileCount - 1);
            int straightMask = edge | opposite;
            TerrainTextureData source = roadTiles[straightMask];
            bool[] surface = roadSurfaces[straightMask];
            if (source == null || surface == null) continue;
            for (int y = 0; y < source.height; y++)
            {
                for (int x = 0; x < source.width; x++)
                {
                    int index = y * source.width + x;
                    if (!surface[index]) continue;
                    int pixelEdge = (int)NeighborRoadEdges[HexEdgeAt(
                        x + 0.5f - source.width * 0.5f,
                        y + 0.5f - source.height * 0.51f,
                        source.width * 0.44f, source.height * 0.28f)];
                    if (pixelEdge != edge) continue;
                    pixels[index] = source.pixels[index];
                }
            }
        }
        return new TerrainTextureData { pixels = pixels, width = roadBase.width, height = roadBase.height };
    }

    private static bool[] ExtractRoadSurface(TerrainTextureData source)
    {
        var surface = new bool[source.pixels.Length];
        // The paving is pink/brown against green grass. Keep the paving and
        // its narrow dark rim while leaving each source's grass out of unions.
        for (int y = 1; y < source.height - 1; y++)
        {
            for (int x = 1; x < source.width - 1; x++)
            {
                int index = y * source.width + x;
                Color32 color = source.pixels[index];
                if (color.a == 0 || color.r < 60 || color.r < color.g * 1.08f ||
                    color.b < color.g * 0.6f) continue;
                surface[index] = true;
                surface[index - 1] = true;
                surface[index + 1] = true;
                surface[index - source.width] = true;
                surface[index + source.width] = true;
            }
        }
        return surface;
    }

    private static (TerrainTextureData[] atlas, Texture2D[] textures) LoadTerrainSet(
        string[] resourceNames, string textureName, bool allowNavyBackdrop = true)
    {
        int count = resourceNames?.Length ?? 0;
        var atlas = new TerrainTextureData[count];
        var textures = new Texture2D[count];
        for (int variant = 0; variant < count; variant++)
        {
            TerrainTextureData source = LoadTerrainTexture(
                $"Images/plot/{resourceNames[variant]}",
                TerrainTextureResolution, TerrainTextureResolution,
                TerrainTextureResolution, TerrainTextureResolution, allowNavyBackdrop);
            textures[variant] = CreateTerrainTexture(source,
                $"{textureName} Tile {variant} 512");
            atlas[variant] = CreateDownsampledTerrainTexture(source,
                BaseTileFootprint, BaseTileFootprint);
        }
        return (atlas, textures);
    }

    private static Texture2D CreateTerrainTexture(TerrainTextureData data, string textureName)
    {
        if (data == null) return null;
        var texture = new Texture2D(data.width, data.height, TextureFormat.RGBA32, true)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            name = textureName
        };
        texture.SetPixels32(data.pixels);
        texture.Apply(true, true);
        return texture;
    }

    private static TerrainTextureData CreateDownsampledTerrainTexture(TerrainTextureData source,
        int width, int height)
    {
        if (source == null) return null;
        return new TerrainTextureData
        {
            pixels = DownsampleTerrainTexture(source.pixels, source.width, source.height,
                width, height),
            width = width,
            height = height
        };
    }

    // 以城市为锚点，多源 BFS 将每个地块划分给最近的城市区域
    private static void AssignRegions(GeneratedWorld world)
    {
        var cities = world.locations.FindAll(location => location != null &&
                                                         location.type == WorldLocationType.City);
        world.regionCities = cities;
        int tileCount = world.width * world.height;
        var owner = new int[tileCount];
        Array.Fill(owner, -1);
        if (cities.Count == 0)
        {
            world.regionOwner = owner;
            return;
        }

        var queue = new Queue<(int tile, int region)>();
        for (int i = 0; i < cities.Count; i++)
        {
            int index = cities[i].tile.y * world.width + cities[i].tile.x;
            owner[index] = i;
            queue.Enqueue((index, i));
        }

        while (queue.Count > 0)
        {
            (int current, int region) = queue.Dequeue();
            int currentX = current % world.width;
            int currentY = current / world.width;
            foreach (Vector2Int direction in GetRegionNeighbors(currentX))
            {
                int nextX = currentX + direction.x;
                int nextY = currentY + direction.y;
                if (nextX < 0 || nextX >= world.width || nextY < 0 || nextY >= world.height) continue;
                int next = nextY * world.width + nextX;
                if (owner[next] >= 0) continue;
                owner[next] = region;
                queue.Enqueue((next, region));
            }
        }

        world.regionOwner = owner;
    }

    // 生成区域覆盖层：半透明区域底色 + 相邻不同区域之间的边界线
    private static Texture2D RenderRegions(GeneratedWorld world)
    {
        int textureWidth = Mathf.CeilToInt((world.width - 1) * OverlayHexHorizontalStep +
                                            OverlayHexRadius * 2f);
        int textureHeight = Mathf.CeilToInt((world.height - 0.5f) * OverlayHexVerticalStep +
                                             OverlayHexRadius * 2f);
        var texture = new Texture2D(textureWidth, textureHeight, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            name = "Region Overlay"
        };
        var pixels = new Color[textureWidth * textureHeight];
        int[] owner = world.regionOwner;

        if (owner != null && world.regionCities != null)
        {
            // 区域底色（半透明）
            for (int y = 0; y < world.height; y++)
            {
                for (int x = 0; x < world.width; x++)
                {
                    int region = owner[y * world.width + x];
                    if (region < 0) continue;
                    Color tint = RegionPaletteColor(region);
                    tint.a = 0.20f;
                    FillHex(pixels, textureWidth, textureHeight, x, y, tint, 0f,
                        OverlayHexRadius);
                }
            }

            // 边界线：六边形某条边相邻另一区域时，在该边内侧绘制本区域颜色边框；
            // 相邻区域各自用自己颜色描边，因此边界两侧颜色不同。
            for (int y = 0; y < world.height; y++)
            {
                for (int x = 0; x < world.width; x++)
                {
                    int region = owner[y * world.width + x];
                    if (region < 0) continue;
                    Vector2Int[] neighbors = GetRegionNeighbors(x);
                    for (int edge = 0; edge < neighbors.Length; edge++)
                    {
                        Vector2Int direction = neighbors[edge];
                        int nextX = x + direction.x;
                        int nextY = y + direction.y;
                        if (nextX < 0 || nextX >= world.width || nextY < 0 || nextY >= world.height) continue;
                        if (owner[nextY * world.width + nextX] == region) continue;
                        Color border = RegionPaletteColor(region);
                        border.a = 1f;
                        FillHexEdge(pixels, textureWidth, textureHeight, x, y, edge, border);
                    }
                }
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(false, false);
        return texture;
    }

    // odd-q 邻接顺序与 HexEdgeAt 返回的六条边一一对应。
    private static Vector2Int[] GetRegionNeighbors(int column)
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

    // 只绘制六边形指定边的内侧边框
    private static void FillHexEdge(Color[] pixels, int pixelWidth, int pixelHeight,
        int tileX, int tileY, int edge, Color color)
    {
        float centerX = OverlayHexRadius + tileX * OverlayHexHorizontalStep;
        float centerY = OverlayHexRadius +
                        (tileY + ((tileX & 1) == 1 ? 0.5f : 0f)) * OverlayHexVerticalStep;
        float radiusX = OverlayHexRadius + 0.18f;
        float radiusY = OverlayHexVerticalRadius + 0.18f;
        int minX = Mathf.Max(0, Mathf.FloorToInt(centerX - radiusX));
        int maxX = Mathf.Min(pixelWidth - 1, Mathf.CeilToInt(centerX + radiusX));
        int minY = Mathf.Max(0, Mathf.FloorToInt(centerY - radiusY));
        int maxY = Mathf.Min(pixelHeight - 1, Mathf.CeilToInt(centerY + radiusY));

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                float dx = x + 0.5f - centerX;
                float dy = y + 0.5f - centerY;
                float nx = Mathf.Abs(dx) / radiusX;
                float ny = Mathf.Abs(dy) / radiusY;
                if (nx > 1f || ny > 1f || nx + ny * 0.5f > 1f) continue;
                float edgeDistance = Mathf.Max(nx, ny, nx + ny * 0.5f);
                if (edgeDistance < 0.82f) continue;
                if (HexEdgeAt(dx, dy, radiusX, radiusY) != edge) continue;
                int index = y * pixelWidth + x;
                pixels[index] = Color.Lerp(pixels[index], color, color.a);
            }
        }
    }

    // 根据像素相对六边形中心的方向判断它属于哪条边
    private static int HexEdgeAt(float dx, float dy, float radiusX, float radiusY)
    {
        float angle = Mathf.Atan2(dy / radiusY, dx / radiusX) * Mathf.Rad2Deg;
        if (angle < 0f) angle += 360f;
        if (angle < 63.43f) return 0;
        if (angle < 116.57f) return 1;
        if (angle < 180f) return 2;
        if (angle < 243.43f) return 3;
        if (angle < 296.57f) return 4;
        return 5;
    }

    // 为每个区域生成白色遮罩纹理，供地图面板高亮选中的区域
    private static Texture2D[] RenderRegionMasks(GeneratedWorld world)
    {
        int[] owner = world.regionOwner;
        if (owner == null || world.regionCities == null) return Array.Empty<Texture2D>();

        int textureWidth = Mathf.CeilToInt((world.width - 1) * OverlayHexHorizontalStep +
                                            OverlayHexRadius * 2f);
        int textureHeight = Mathf.CeilToInt((world.height - 0.5f) * OverlayHexVerticalStep +
                                             OverlayHexRadius * 2f);
        var masks = new Texture2D[world.regionCities.Count];
        for (int region = 0; region < masks.Length; region++)
        {
            var texture = new Texture2D(textureWidth, textureHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = $"Region Mask {region}"
            };
            var pixels = new Color[textureWidth * textureHeight];
            for (int y = 0; y < world.height; y++)
            {
                for (int x = 0; x < world.width; x++)
                {
                    if (owner[y * world.width + x] == region)
                    {
                        FillHex(pixels, textureWidth, textureHeight, x, y, Color.white, 0f,
                            OverlayHexRadius);
                    }
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, false);
            masks[region] = texture;
        }

        return masks;
    }

    private static void FillHex(Color[] pixels, int pixelWidth, int pixelHeight, int tileX, int tileY,
        Color color, float inset, float hexRadius = HexRadius)
    {
        float horizontalStep = hexRadius * 1.5f;
        float verticalRadius = hexRadius * (HexVerticalRadius / HexRadius);
        float verticalStep = verticalRadius * 2f;
        float centerX = hexRadius + tileX * horizontalStep;
        float centerY = hexRadius +
                        (tileY + ((tileX & 1) == 1 ? 0.5f : 0f)) * verticalStep;
        float radiusX = hexRadius + 0.18f - inset;
        float radiusY = verticalRadius + 0.18f - inset;
        int minX = Mathf.Max(0, Mathf.FloorToInt(centerX - radiusX));
        int maxX = Mathf.Min(pixelWidth - 1, Mathf.CeilToInt(centerX + radiusX));
        int minY = Mathf.Max(0, Mathf.FloorToInt(centerY - radiusY));
        int maxY = Mathf.Min(pixelHeight - 1, Mathf.CeilToInt(centerY + radiusY));

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                float normalizedX = Mathf.Abs(x + 0.5f - centerX) / radiusX;
                float normalizedY = Mathf.Abs(y + 0.5f - centerY) / radiusY;
                if (normalizedX <= 1f && normalizedY <= 1f && normalizedX + normalizedY * 0.5f <= 1f)
                {
                    int index = y * pixelWidth + x;
                    pixels[index] = Color.Lerp(pixels[index], color, color.a);
                }
            }
        }
    }

    private static void FillHex(Color32[] pixels, int pixelWidth, int pixelHeight, int tileX, int tileY,
        Color32 color, float inset, int left = 0, int bottom = 0)
    {
        float centerX = HexRadius + tileX * HexHorizontalStep - left;
        float centerY = HexRadius +
                        (tileY + ((tileX & 1) == 1 ? 0.5f : 0f)) * HexVerticalStep - bottom;
        float radiusX = HexRadius + 0.18f - inset;
        float radiusY = HexVerticalRadius + 0.18f - inset;
        int minX = Mathf.Max(0, Mathf.FloorToInt(centerX - radiusX));
        int maxX = Mathf.Min(pixelWidth - 1, Mathf.CeilToInt(centerX + radiusX));
        int minY = Mathf.Max(0, Mathf.FloorToInt(centerY - radiusY));
        int maxY = Mathf.Min(pixelHeight - 1, Mathf.CeilToInt(centerY + radiusY));

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                float normalizedX = Mathf.Abs(x + 0.5f - centerX) / radiusX;
                float normalizedY = Mathf.Abs(y + 0.5f - centerY) / radiusY;
                if (normalizedX <= 1f && normalizedY <= 1f &&
                    normalizedX + normalizedY * 0.5f <= 1f)
                {
                    pixels[y * pixelWidth + x] = color;
                }
            }
        }
    }

    private static TerrainTextureData LoadTerrainTexture(string resourcePath,
        int processingWidth, int processingHeight, int outputWidth, int outputHeight,
        bool allowNavyBackdrop = true, bool preserveAlpha = false)
    {
        Texture2D source = Resources.Load<Texture2D>(resourcePath);
        if (source == null) return null;

        RenderTexture previous = RenderTexture.active;
        var target = RenderTexture.GetTemporary(processingWidth, processingHeight, 0,
            RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(source, target);
        RenderTexture.active = target;
        var readable = new Texture2D(processingWidth, processingHeight, TextureFormat.RGBA32, false);
        readable.ReadPixels(new Rect(0f, 0f, processingWidth, processingHeight), 0, 0);
        readable.Apply(false, false);
        Color32[] sourcePixels = readable.GetPixels32();
        if (!preserveAlpha) RemoveConnectedBackdrop(sourcePixels, processingWidth, processingHeight, allowNavyBackdrop);
        UnityEngine.Object.Destroy(readable);
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(target);

        Color32[] outputPixels = processingWidth == outputWidth && processingHeight == outputHeight
            ? sourcePixels
            : DownsampleTerrainTexture(sourcePixels, processingWidth, processingHeight,
                outputWidth, outputHeight);

        return new TerrainTextureData
        {
            pixels = outputPixels,
            width = outputWidth,
            height = outputHeight
        };
    }

    // Reduce the high-resolution source only after its backdrop has been
    // removed.  Alpha-weighted averaging keeps the extracted silhouette
    // antialiased instead of bringing the white backdrop back around its edge.
    private static Color32[] DownsampleTerrainTexture(Color32[] source, int sourceWidth,
        int sourceHeight, int outputWidth, int outputHeight)
    {
        var output = new Color32[outputWidth * outputHeight];
        for (int y = 0; y < outputHeight; y++)
        {
            int y0 = y * sourceHeight / outputHeight;
            int y1 = Mathf.Max(y0 + 1, (y + 1) * sourceHeight / outputHeight);
            for (int x = 0; x < outputWidth; x++)
            {
                int x0 = x * sourceWidth / outputWidth;
                int x1 = Mathf.Max(x0 + 1, (x + 1) * sourceWidth / outputWidth);
                long alphaSum = 0;
                long redSum = 0;
                long greenSum = 0;
                long blueSum = 0;
                for (int sy = y0; sy < y1; sy++)
                {
                    for (int sx = x0; sx < x1; sx++)
                    {
                        Color32 pixel = source[sy * sourceWidth + sx];
                        alphaSum += pixel.a;
                        redSum += pixel.r * pixel.a;
                        greenSum += pixel.g * pixel.a;
                        blueSum += pixel.b * pixel.a;
                    }
                }

                int sampleCount = (x1 - x0) * (y1 - y0);
                if (alphaSum <= 0)
                {
                    output[y * outputWidth + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                output[y * outputWidth + x] = new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt(redSum / (float)alphaSum), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(greenSum / (float)alphaSum), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(blueSum / (float)alphaSum), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(alphaSum / (float)sampleCount), 0, 255));
            }
        }
        return output;
    }

    private static void DrawTileTexture(Color32[] destination, int destinationWidth,
        int destinationHeight, int tileX, int tileY, TerrainTextureData source, int left = 0, int bottom = 0)
    {
        float centerX = HexRadius + tileX * HexHorizontalStep;
        float centerY = HexRadius +
                        (tileY + ((tileX & 1) == 1 ? 0.5f : 0f)) * HexVerticalStep;
        int originX = Mathf.RoundToInt(centerX - source.width * 0.5f) - left;
        int originY = Mathf.RoundToInt(centerY - source.height * 0.5f) - bottom;

        for (int sourceY = 0; sourceY < source.height; sourceY++)
        {
            int destinationY = originY + sourceY;
            if (destinationY < 0 || destinationY >= destinationHeight) continue;

            for (int sourceX = 0; sourceX < source.width; sourceX++)
            {
                int destinationX = originX + sourceX;
                if (destinationX < 0 || destinationX >= destinationWidth) continue;
                Color32 sourcePixel = source.pixels[sourceY * source.width + sourceX];
                if (sourcePixel.a == 0) continue;
                int destinationIndex = destinationY * destinationWidth + destinationX;
                if (sourcePixel.a == 255)
                {
                    destination[destinationIndex] = sourcePixel;
                    continue;
                }

                Color32 destinationPixel = destination[destinationIndex];
                float alpha = sourcePixel.a / 255f;
                destination[destinationIndex] = new Color32(
                    (byte)Mathf.RoundToInt(Mathf.Lerp(destinationPixel.r, sourcePixel.r, alpha)),
                    (byte)Mathf.RoundToInt(Mathf.Lerp(destinationPixel.g, sourcePixel.g, alpha)),
                    (byte)Mathf.RoundToInt(Mathf.Lerp(destinationPixel.b, sourcePixel.b, alpha)),
                    255);
            }
        }
    }

    // Terrain variants are RGB illustrations with white backdrops. Keep the
    // originals untouched and remove only backdrop pixels connected to the image
    // border. Mountain art uses deep blue shading, so its navy fallback must stay
    // opaque instead of being treated as a backdrop.
    private static void RemoveConnectedBackdrop(Color32[] pixels, int width, int height,
        bool allowNavyBackdrop)
    {
        if (pixels == null || pixels.Length != width * height) return;

        var visited = new bool[pixels.Length];
        var queue = new Queue<int>();
        for (int x = 0; x < width; x++)
        {
            TryQueueBackdrop(x, 0, pixels, width, height, visited, queue, allowNavyBackdrop);
            TryQueueBackdrop(x, height - 1, pixels, width, height, visited, queue,
                allowNavyBackdrop);
        }
        for (int y = 1; y < height - 1; y++)
        {
            TryQueueBackdrop(0, y, pixels, width, height, visited, queue, allowNavyBackdrop);
            TryQueueBackdrop(width - 1, y, pixels, width, height, visited, queue,
                allowNavyBackdrop);
        }

        while (queue.Count > 0)
        {
            int index = queue.Dequeue();
            pixels[index].a = 0;
            int x = index % width;
            int y = index / width;
            TryQueueBackdrop(x - 1, y, pixels, width, height, visited, queue,
                allowNavyBackdrop);
            TryQueueBackdrop(x + 1, y, pixels, width, height, visited, queue,
                allowNavyBackdrop);
            TryQueueBackdrop(x, y - 1, pixels, width, height, visited, queue,
                allowNavyBackdrop);
            TryQueueBackdrop(x, y + 1, pixels, width, height, visited, queue,
                allowNavyBackdrop);
        }

        // Erode one processing pixel from the extracted silhouette. The source
        // antialiased edge is blended against white, so merely clearing the
        // white pixels leaves a pale seam when adjacent hexes meet. The eroded
        // transparent pixels retain terrain-colored RGB and therefore provide
        // a clean bilinear/mipmap transition without changing the visible tile
        // geometry at the 512px working resolution.
        var edgePixels = new List<int>();
        for (int y = 1; y < height - 1; y++)
        {
            for (int x = 1; x < width - 1; x++)
            {
                int index = y * width + x;
                if (pixels[index].a == 0) continue;
                if (pixels[index - 1].a == 0 || pixels[index + 1].a == 0 ||
                    pixels[index - width].a == 0 || pixels[index + width].a == 0)
                {
                    edgePixels.Add(index);
                }
            }
        }
        foreach (int index in edgePixels)
        {
            pixels[index].a = 0;
        }
    }

    private static void TryQueueBackdrop(int x, int y, Color32[] pixels, int width, int height,
        bool[] visited, Queue<int> queue, bool allowNavyBackdrop)
    {
        if (x < 0 || x >= width || y < 0 || y >= height) return;
        int index = y * width + x;
        if (visited[index] || !IsBackdropLike(pixels[index], allowNavyBackdrop)) return;
        visited[index] = true;
        queue.Enqueue(index);
    }

    private static bool IsBackdropLike(Color32 color, bool allowNavyBackdrop)
    {
        int maximum = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
        int minimum = Mathf.Min(color.r, Mathf.Min(color.g, color.b));
        // Current grass variants have near-white borders. The navy check keeps
        // compatibility with older sources. Both checks are conservative so dark
        // green/brown terrain walls remain part of the tile silhouette.
        bool whiteBackdrop = minimum >= 235 && maximum - minimum <= 18;
        bool navyBackdrop = allowNavyBackdrop && maximum <= 86 &&
                             color.b >= color.g - 4 && color.b >= color.r &&
                             color.r <= color.g + 8;
        return whiteBackdrop || navyBackdrop;
    }

    private sealed class RoadPriorityQueue
    {
        private readonly List<(int index, float priority)> items = new();

        public int Count => items.Count;

        public void Enqueue(int index, float priority)
        {
            items.Add((index, priority));
        }

        public int Dequeue()
        {
            int best = 0;
            for (int i = 1; i < items.Count; i++)
            {
                if (items[i].priority < items[best].priority)
                {
                    best = i;
                }
            }

            int index = items[best].index;
            items.RemoveAt(best);
            return index;
        }
    }
}
