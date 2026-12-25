// 在 Unity Editor 中调用 TerrainChecks.Run，无需加载场景或地图纹理。
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static class TerrainChecks
{
    public static void Run()
    {
        foreach (int size in new[] { 0, 1, 2 })
        foreach (int seed in new[] { 12345, 632, 42, 12988081, -19660017, 0 })
        {
            var settings = new WorldGenerationSettings { terrainVersion = 2, mapSize = size, seed = seed };
            var world = ProceduralWorldGenerator.GenerateLayout(settings);
            var again = ProceduralWorldGenerator.GenerateLayout(settings);
            if (!world.terrain.SequenceEqual(again.terrain) ||
                !world.regionCities.Select(c => c.tile).SequenceEqual(again.regionCities.Select(c => c.tile)))
                throw new Exception($"相同种子布局不一致 {size}/{seed}");
            if (world.regionCities.Count != settings.settlementCount ||
                world.locations.Any(l => !l.CanExistOn(world.terrain[l.tile.y * world.width + l.tile.x])))
                throw new Exception($"城市或地点放置异常 {size}/{seed}");

            CheckCityRegions(world);
            settings.terrainVersion = 1;
            var old = ProceduralWorldGenerator.GenerateLayout(settings);
            if (!old.regionCities.Select(c => c.tile).SequenceEqual(world.regionCities.Select(c => c.tile)))
                throw new Exception($"区域地貌移动了城市 {size}/{seed}");
            settings.terrainVersion = 0;
            var legacy = ProceduralWorldGenerator.GenerateLayout(settings);
            int land = 0, types = 0, isolated = 0;
            var nearby = new HashSet<TerrainType>();
            for (int i = 0; i < world.terrain.Length; i++)
            {
                TerrainType tile = world.terrain[i];
                if (tile != legacy.terrain[i] && (ProceduralWorldGenerator.IsWater(tile) ||
                    ProceduralWorldGenerator.IsWater(legacy.terrain[i])))
                    throw new Exception($"初始海岸或水深变化 {size}/{seed} at {i}");
                if (tile != old.terrain[i] && (ProceduralWorldGenerator.IsWater(tile) ||
                    ProceduralWorldGenerator.IsWater(old.terrain[i]) ||
                    old.terrain[i] is TerrainType.Oasis or TerrainType.Garden))
                    throw new Exception($"海岸、水深或特殊地形变化 {size}/{seed} at {i}");
                if (ProceduralWorldGenerator.IsWater(tile)) continue;
                land++;
                var center = new Vector2Int(i % world.width, i / world.width);
                bool connected = false;
                nearby.Clear();
                for (int y = Math.Max(0, center.y - 2); y <= Math.Min(world.height - 1, center.y + 2); y++)
                for (int x = Math.Max(0, center.x - 2); x <= Math.Min(world.width - 1, center.x + 2); x++)
                {
                    int distance = MapExploration.HexRange(center, new Vector2Int(x, y));
                    if (distance > 2) continue;
                    TerrainType other = world.terrain[y * world.width + x];
                    if (distance == 1 && tile == other) connected = true;
                    if (!ProceduralWorldGenerator.IsWater(other)) nearby.Add(other);
                }
                types += nearby.Count;
                if (!connected) isolated++;
            }
            // 同时限制连片和散点，避免以逐格随机替换来提高多样性。
            if (land == 0 || types < 3.3 * land || isolated > 0.08 * land)
                throw new Exception($"局部地形异常 {size}/{seed}，种类总数 {types}，孤立格 {isolated}/{land}");
        }
        Debug.Log("TERRAIN PASS 18 maps");
    }

    private static void CheckCityRegions(GeneratedWorld world)
    {
        if (world.regionLandforms.Distinct().Count() < 4)
            throw new Exception("城市区域地貌差异不足");
        // 按最终陆地统计，防止只换区域名称或将整片领地涂成一种地形。
        var regions = Enumerable.Range(0, world.terrain.Length)
            .Where(i => !ProceduralWorldGenerator.IsWater(world.terrain[i]))
            .GroupBy(i => world.regionOwner[i]);
        foreach (var region in regions)
        {
            TerrainType theme = world.regionLandforms[region.Key];
            int dominant = region.Count(i => world.terrain[i] == theme);
            if (dominant < region.Count() * 0.30f || dominant > region.Count() * 0.65f ||
                region.GroupBy(i => world.terrain[i]).Any(group => group.Count() > dominant))
                throw new Exception($"区域 {region.Key} 的主地貌 {theme} 异常，{dominant}/{region.Count()}");
        }
    }
}
