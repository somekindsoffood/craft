using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class ProceduralWorldGenerator
{
    private const byte TransitionWidth = 4;
    private static readonly int TerrainCount = Enum.GetValues(typeof(TerrainType)).Length;

    private sealed class RegionLand
    {
        public readonly List<int> tiles = new();
        public readonly HashSet<int> neighbors = new();
        public readonly int[] counts = new int[TerrainCount];
    }

    // 先看原有陆地的构成，再强化适合当前城市的地貌。使用独立随机序列，不移动城市。
    private static void ShapeCityRegions(GeneratedWorld world, float[] elevations, int seed)
    {
        int count = world.regionCities.Count;
        if (count == 0) return;
        var regions = new RegionLand[count];
        world.regionLandforms = new TerrainType[count];
        for (int i = 0; i < count; i++) regions[i] = new RegionLand();

        // 只根据陆地接壤判断邻城。到边界的距离用于减弱交界处的地形变化。
        var edgeDistance = new byte[world.terrain.Length];
        Array.Fill(edgeDistance, TransitionWidth);
        var edges = new Queue<int>();
        for (int index = 0; index < world.terrain.Length; index++)
        {
            TerrainType tile = world.terrain[index];
            if (IsWater(tile)) continue;
            int owner = world.regionOwner[index];
            RegionLand land = regions[owner];
            land.tiles.Add(index);
            land.counts[(int)tile]++;
            foreach (int next in LandNeighbors(world, index))
            {
                int other = world.regionOwner[next];
                if (other == owner) continue;
                land.neighbors.Add(other);
                if (edgeDistance[index] == 0) continue;
                edgeDistance[index] = 0;
                edges.Enqueue(index);
            }
        }
        while (edges.Count > 0)
        {
            int index = edges.Dequeue();
            byte distance = (byte)(edgeDistance[index] + 1);
            if (distance >= TransitionWidth) continue;
            foreach (int next in LandNeighbors(world, index))
            {
                if (edgeDistance[next] <= distance) continue;
                edgeDistance[next] = distance;
                edges.Enqueue(next);
            }
        }

        var random = new System.Random(seed ^ 0x1f76b395);
        var uses = new int[TerrainCount];
        for (int i = 0; i < count; i++)
        {
            var city = world.regionCities[i].tile;
            float latitude = Mathf.Abs(city.y / (world.height - 1f) - 0.5f) * 2f;
            TerrainType theme = ChooseLandform(regions[i], latitude, world.regionLandforms, uses, random);
            world.regionLandforms[i] = theme;
            uses[(int)theme]++;
            ShapeRegion(world, regions[i], city, theme, elevations, edgeDistance, random);
        }
    }

    private static IEnumerable<int> LandNeighbors(GeneratedWorld world, int index)
    {
        int x = index % world.width, y = index / world.width;
        foreach (var delta in GetRegionNeighbors(x))
        {
            int nx = x + delta.x, ny = y + delta.y;
            if (nx < 0 || nx >= world.width || ny < 0 || ny >= world.height) continue;
            int next = ny * world.width + nx;
            if (!IsWater(world.terrain[next])) yield return next;
        }
    }

    private static TerrainType ChooseLandform(RegionLand region, float latitude, TerrainType[] assigned,
        int[] uses, System.Random random)
    {
        TerrainType best = TerrainType.Plains;
        float bestScore = -1f;
        float Share(TerrainType type) => region.counts[(int)type] / (float)region.tiles.Count;
        void Consider(TerrainType type, float weight)
        {
            float score = weight * (0.85f + (float)random.NextDouble() * 0.30f) /
                (1f + uses[(int)type] * 0.26f);
            foreach (int neighbor in region.neighbors)
                if (assigned[neighbor] == type) score *= 0.18f;
            if (score <= bestScore) return;
            bestScore = score;
            best = type;
        }

        // 海平面很低时，边陲城市可能管辖大片极地。已经占主导的气候优先于邻城差异。
        float desert = Share(TerrainType.Desert) + Share(TerrainType.DesertHills);
        float snow = Share(TerrainType.Snow) + Share(TerrainType.SnowHills) + Share(TerrainType.SnowMountains);
        if (snow >= 0.48f) return TerrainType.Snow;
        if (desert >= 0.48f) return TerrainType.Desert;

        // 按各地形通常的丰度调整权重，避免每座城市都选占比最高的平原。
        Consider(TerrainType.Plains, 0.42f + 1.8f * Share(TerrainType.Plains));
        Consider(TerrainType.Forest, 0.40f + 3.5f * Share(TerrainType.Forest));
        Consider(TerrainType.Hills, 0.38f + 2.8f * Share(TerrainType.Hills));
        if (latitude < 0.55f && desert >= 0.08f) Consider(TerrainType.Desert, 0.74f + 2.7f * desert);
        if (latitude > 0.42f && snow >= 0.12f) Consider(TerrainType.Snow, 0.68f + 2.2f * snow);
        if (Share(TerrainType.Marsh) >= 0.06f)
            Consider(TerrainType.Marsh, 0.58f + 4.5f * Share(TerrainType.Marsh));
        if (Share(TerrainType.Mountains) >= 0.045f)
            Consider(TerrainType.Mountains, 0.80f + 4f * Share(TerrainType.Mountains));
        return best;
    }

    private static void ShapeRegion(GeneratedWorld world, RegionLand region, Vector2Int city,
        TerrainType theme, float[] elevations, byte[] edgeDistance, System.Random random)
    {
        // 每个区域有不同的连片尺度。山脉沿长轴延伸，其他地貌更宽阔。
        float size = (float)random.NextDouble();
        float fraction = Mathf.Lerp(0.38f, 0.53f, size * size);
        int amount = Mathf.RoundToInt(region.tiles.Count * fraction) - region.counts[(int)theme];
        if (amount <= 0) return;
        float scale = 1f / Mathf.Lerp(7f, 14f, size);
        float angle = (float)random.NextDouble() * Mathf.PI;
        float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
        float ox = random.Next(100, 3000), oy = random.Next(100, 3000);
        var candidates = new List<(int index, float score)>(region.tiles.Count);
        foreach (int index in region.tiles)
        {
            TerrainType tile = world.terrain[index];
            if (tile == theme || tile is TerrainType.Oasis or TerrainType.Garden) continue;
            int x = index % world.width, y = index / world.width;
            if (x == city.x && y == city.y) continue;
            bool snowy = tile is TerrainType.Snow or TerrainType.SnowHills or TerrainType.SnowMountains;
            bool dry = tile is TerrainType.Desert or TerrainType.DesertHills;
            if ((snowy && theme != TerrainType.Snow) || (dry && theme != TerrainType.Desert)) continue;

            float dx = (x - city.x) * 0.8660254f;
            float dy = y - city.y + ((x & 1) - (city.x & 1)) * 0.5f;
            float u = (dx * cos - dy * sin) * scale;
            float v = (dx * sin + dy * cos) * scale;
            if (theme == TerrainType.Mountains) v *= 2.8f;
            float score = Mathf.PerlinNoise(ox + u, oy + v) +
                0.38f * Mathf.PerlinNoise(oy + 2.5f * u, ox + 2.5f * v);
            float elevation = elevations[index] - 0.5f;
            if (theme == TerrainType.Mountains) score += elevation * 1.35f;
            if (theme == TerrainType.Marsh) score -= elevation * 1.5f;
            if (theme == TerrainType.Snow)
                score += (Mathf.Abs(y / (float)world.height - 0.5f) - 0.32f) * 0.8f;

            // 城郊转用更细的纹理，避免整座城都被单一地块包围。交界处渐变回原地形。
            float nearCity = Mathf.Clamp01((144f - dx * dx - dy * dy) / 96f);
            if (nearCity > 0f)
            {
                float local = LocalNoise(dx, dy, 0.21f, ox + 51f, oy + 172f);
                score = Mathf.Lerp(score, 0.81f + local * 1.65f, nearCity * 0.8f);
            }
            score -= (TransitionWidth - edgeDistance[index]) * 0.053f;
            candidates.Add((index, score));
        }
        // 冷暖分界处可替换的陆地有限，至少留出一部分原地形作过渡。
        amount = Math.Min(amount, Mathf.CeilToInt(candidates.Count * 0.70f));
        candidates.Sort((a, b) => a.score == b.score ? a.index.CompareTo(b.index) : b.score.CompareTo(a.score));
        for (int i = 0; i < amount; i++)
            world.terrain[candidates[i].index] = theme;
    }
}
