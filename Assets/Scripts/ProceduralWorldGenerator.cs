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
    Marsh
}

public enum WorldLocationType
{
    City,
    Ruins,
    Fortress,
    AncientSite,
    Gathering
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
    public List<WorldLocation> locations;
    public List<WorldRoad> roads;
    public Texture2D texture;
    public Texture2D grassTileTexture;
    public Texture2D roadTexture;
    public int[] regionOwner;                 // 每格所属区域索引（对应 regionCities），-1=无归属
    public List<WorldLocation> regionCities;  // 区域中心城市，索引即区域编号
    public Texture2D regionTexture;           // 区域底色 + 边界线覆盖层
    public Texture2D[] regionMaskTextures;    // 每个区域的白色遮罩（用于高亮显示）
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
    public const float HexVerticalRadius = 14f;
    private const int BaseTileFootprint = 64;
    private const int TerrainTextureResolution = 512;
    public const float HexHorizontalStep = 44f;
    public const float HexVerticalStep = 28f;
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

    private sealed class TerrainTextureData
    {
        public Color32[] pixels;
        public int width;
        public int height;
    }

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
        new Color32(72, 112, 88, 255)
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
        int width = settings.Width;
        int height = settings.Height;
        var terrain = new TerrainType[width * height];
        var random = new System.Random(settings.seed);
        float heightOffsetX = random.Next(-100000, 100000);
        float heightOffsetY = random.Next(-100000, 100000);
        float moistureOffsetX = random.Next(-100000, 100000);
        float moistureOffsetY = random.Next(-100000, 100000);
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
                terrain[y * width + x] = Classify(heightField[y * width + x], moisture, settings);
            }
        }

        var world = new GeneratedWorld
        {
            width = width,
            height = height,
            terrain = terrain,
            locations = new List<WorldLocation>(),
            roads = new List<WorldRoad>()
        };

        PlaceSettlements(world, settings.settlementCount, random);
        PlaceLandmarks(world, settings.landmarkCount, random);
        GenerateRoadNetwork(world);
        AssignRegions(world);
        PlaceGatheringLocations(world, random);
        world.texture = Render(world);
        world.roadTexture = RenderRoads(world);
        world.regionTexture = RenderRegions(world);
        world.regionMaskTextures = RenderRegionMasks(world);
        return world;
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

    private static TerrainType Classify(float elevation, float moisture, WorldGenerationSettings settings)
    {
        if (elevation < settings.waterLevel - 0.07f) return TerrainType.DeepWater;
        if (elevation < settings.waterLevel) return TerrainType.ShallowWater;
        if (elevation > settings.mountainLevel) return TerrainType.Mountains;
        if (elevation > settings.mountainLevel - 0.11f) return TerrainType.Hills;
        if (moisture > 0.56f) return TerrainType.Forest;
        if (moisture > 0.51f && elevation < settings.waterLevel + 0.12f) return TerrainType.Marsh;
        return TerrainType.Plains;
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
            if (terrain != TerrainType.Plains && terrain != TerrainType.Forest && terrain != TerrainType.Hills)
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
            if (terrain == TerrainType.DeepWater || terrain == TerrainType.ShallowWater ||
                !IsFarEnough(world.locations, tile, 6))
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
                if (terrain == TerrainType.DeepWater || terrain == TerrainType.ShallowWater ||
                    roadTiles.Contains(tile) || !IsFarEnough(world.locations, tile, 3)) continue;
                if (terrain == TerrainType.Mountains && !HasPassableNeighbor(world, tile)) continue;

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
        var candidates = new List<GatheringLocationDefinition>();
        int[] rankWeights = { 30, 25, 18, 12, 8, 5, 2 };
        int mineralDiscovery = city == null ? 50 : city.mineralDiscovery;
        int ecologyRichness = city == null ? 50 : city.ecologyRichness;
        int magicDensity = city == null ? 50 : city.magicDensity;
        foreach (GatheringLocationDefinition definition in GatheringLocationSystem.Definitions)
        {
            if (!Array.Exists(definition.allowedTerrain, allowed => allowed == terrain)) continue;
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
            if (terrain != TerrainType.DeepWater && terrain != TerrainType.ShallowWater &&
                terrain != TerrainType.Mountains) return true;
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
        TerrainTextureData grass = LoadTerrainTexture("Images/plot/grass_3",
            TerrainTextureResolution, TerrainTextureResolution,
            TerrainTextureResolution, TerrainTextureResolution);
        world.grassTileTexture = CreateTerrainTexture(grass, "Grass Tile 512");
        TerrainTextureData atlasGrass = CreateDownsampledTerrainTexture(grass,
            BaseTileFootprint, BaseTileFootprint);

        // Paint a continuous projected-hex base first. It closes sub-pixel gaps
        // around transparent illustrated silhouettes and keeps adjacent terrain
        // types continuous beneath their overlapping artwork.
        for (int y = 0; y < world.height; y++)
        {
            for (int x = 0; x < world.width; x++)
            {
                TerrainType terrain = world.terrain[y * world.width + x];
                Color color = TerrainColors[(int)terrain];
                float variation = Mathf.PerlinNoise(x * 0.31f, y * 0.31f) * 0.12f - 0.06f;
                color = new Color(
                    Mathf.Clamp01(color.r + variation),
                    Mathf.Clamp01(color.g + variation),
                    Mathf.Clamp01(color.b + variation), color.a);
                FillHex(pixels, textureWidth, textureHeight, x, y, (Color32)color, 0f);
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
                if (world.terrain[y * world.width + x] == TerrainType.Plains &&
                    atlasGrass != null)
                {
                    DrawTileTexture(pixels, textureWidth, textureHeight, x, y, atlasGrass);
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

    private static Texture2D RenderRoads(GeneratedWorld world)
    {
        int textureWidth = Mathf.CeilToInt((world.width - 1) * OverlayHexHorizontalStep +
                                            OverlayHexRadius * 2f);
        int textureHeight = Mathf.CeilToInt((world.height - 0.5f) * OverlayHexVerticalStep +
                                             OverlayHexRadius * 2f);
        var texture = new Texture2D(textureWidth, textureHeight, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "Generated Road Layer"
        };
        var pixels = new Color[textureWidth * textureHeight];
        var roadTiles = new HashSet<Vector2Int>();

        foreach (WorldRoad road in world.roads)
        {
            foreach (Vector2Int tile in road.tiles)
            {
                roadTiles.Add(tile);
            }
        }

        for (int py = 0; py < world.height; py++)
        {
            for (int px = 0; px < world.width; px++)
            {
                var tile = new Vector2Int(px, py);
                if (roadTiles.Contains(tile))
                {
                    Color roadSurface = new Color(0.76f, 0.62f, 0.38f, 1f);
                    FillHex(pixels, textureWidth, textureHeight, px, py, roadSurface, 0f,
                        OverlayHexRadius);
                }
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(false, false);
        return texture;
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
        Color32 color, float inset)
    {
        float centerX = HexRadius + tileX * HexHorizontalStep;
        float centerY = HexRadius +
                        (tileY + ((tileX & 1) == 1 ? 0.5f : 0f)) * HexVerticalStep;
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
        int processingWidth, int processingHeight, int outputWidth, int outputHeight)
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
        RemoveConnectedBackdrop(sourcePixels, processingWidth, processingHeight);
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
        int destinationHeight, int tileX, int tileY, TerrainTextureData source)
    {
        float centerX = HexRadius + tileX * HexHorizontalStep;
        float centerY = HexRadius +
                        (tileY + ((tileX & 1) == 1 ? 0.5f : 0f)) * HexVerticalStep;
        int originX = Mathf.RoundToInt(centerX - source.width * 0.5f);
        int originY = Mathf.RoundToInt(centerY - source.height * 0.5f);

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

    // grass_3.png is an RGB illustration with a white backdrop. Keep the
    // original file untouched and remove only backdrop pixels connected to the
    // image border. This preserves dark rocks and the shaded island wall inside
    // the silhouette while eliminating the opaque rectangles between tiles.
    private static void RemoveConnectedBackdrop(Color32[] pixels, int width, int height)
    {
        if (pixels == null || pixels.Length != width * height) return;

        var visited = new bool[pixels.Length];
        var queue = new Queue<int>();
        for (int x = 0; x < width; x++)
        {
            TryQueueBackdrop(x, 0, pixels, width, height, visited, queue);
            TryQueueBackdrop(x, height - 1, pixels, width, height, visited, queue);
        }
        for (int y = 1; y < height - 1; y++)
        {
            TryQueueBackdrop(0, y, pixels, width, height, visited, queue);
            TryQueueBackdrop(width - 1, y, pixels, width, height, visited, queue);
        }

        while (queue.Count > 0)
        {
            int index = queue.Dequeue();
            pixels[index].a = 0;
            int x = index % width;
            int y = index / width;
            TryQueueBackdrop(x - 1, y, pixels, width, height, visited, queue);
            TryQueueBackdrop(x + 1, y, pixels, width, height, visited, queue);
            TryQueueBackdrop(x, y - 1, pixels, width, height, visited, queue);
            TryQueueBackdrop(x, y + 1, pixels, width, height, visited, queue);
        }

        // Remove the dark anti-aliased fringe immediately outside the extracted
        // silhouette. Do not touch colored interior pixels.
        for (int y = 1; y < height - 1; y++)
        {
            for (int x = 1; x < width - 1; x++)
            {
                int index = y * width + x;
                if (pixels[index].a == 0 || !IsBackdropLike(pixels[index])) continue;
                if (pixels[index - 1].a == 0 || pixels[index + 1].a == 0 ||
                    pixels[index - width].a == 0 || pixels[index + width].a == 0)
                {
                    pixels[index].a = 0;
                }
            }
        }
    }

    private static void TryQueueBackdrop(int x, int y, Color32[] pixels, int width, int height,
        bool[] visited, Queue<int> queue)
    {
        if (x < 0 || x >= width || y < 0 || y >= height) return;
        int index = y * width + x;
        if (visited[index] || !IsBackdropLike(pixels[index])) return;
        visited[index] = true;
        queue.Enqueue(index);
    }

    private static bool IsBackdropLike(Color32 color)
    {
        int maximum = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
        int minimum = Mathf.Min(color.r, Mathf.Min(color.g, color.b));
        // grass_3 has a near-white border; the older grass_1 source used dark
        // navy.  Both checks are deliberately conservative so connected dark
        // green/brown terrain walls remain part of the tile silhouette.
        bool whiteBackdrop = minimum >= 235 && maximum - minimum <= 18;
        bool navyBackdrop = maximum <= 86 && color.b >= color.g - 4 &&
                             color.b >= color.r && color.r <= color.g + 8;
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
