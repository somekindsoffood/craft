// 与游戏脚本放在同一程序集内，在带图形设备的 Unity Editor 中运行 TerrainLayerChecks.Run。
#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;
using Generator = ProceduralWorldGenerator;

public static class TerrainLayerChecks
{
    public static void Run()
    {
        foreach (bool districts in new[] { false, true })
            for (int column = 2; column <= 3; column++) CheckEdges(column, districts);
        CheckDistrictArtwork();
        var settings = new WorldGenerationSettings { terrainVersion=2, mapSize=0 };
        var world = Generator.Generate(settings);
        try
        {
            if (world.texture == world.groundTexture || !Read(world.texture).Any(c => c.a == 0))
                throw new Exception("缩略图没有独立的透明地貌层");
            CheckForeground(world);
            foreach (var terrain in new[] { TerrainType.Plains, TerrainType.Desert, TerrainType.Snow,
                         TerrainType.DeepWater, TerrainType.ShallowWater })
                CheckSurface(world, terrain);
            foreach (var pair in world.features)
                foreach (var texture in pair.Value) CheckLayer(texture, pair.Key.ToString());
            Debug.Log("TERRAIN LAYERS PASS");
        }
        finally
        {
            Object.DestroyImmediate(world.texture);
            Object.DestroyImmediate(world.groundTexture);
            Object.DestroyImmediate(world.regionTexture);
            foreach (var mask in world.regionMaskTextures) Object.DestroyImmediate(mask);
            foreach (var set in world.features.Values)
                foreach (var texture in set) Object.DestroyImmediate(texture);
        }
    }

    // 同一地表连续铺开，按实际位置合成细节层。检查六个方向的边缘是否出现异色或缺少笔触。
    private static void CheckSurface(GeneratedWorld source, TerrainType terrain)
    {
        const int cols = 8, rows = 6, scale = 3;
        var grid = new GeneratedWorld { width = cols, height = rows, districts = true,
            terrain = Enumerable.Repeat(terrain, cols * rows).ToArray() };
        // 旧版世界的浅水在海岸，地区地图的同名地形则是一座自带湖岸的湖泊。
        if (terrain == TerrainType.ShallowWater) grid.districts = source.districts;
        int scaleFactor = grid.districts ? scale : 1;
        var ground = Generator.RenderGround(grid, (cols - 1) * 44 + 64, (rows * 2 - 1) * 17 + 64);
        int width = ground.width;
        var pixels = Read(ground);
        Object.DestroyImmediate(ground);
        var layers = source.features[terrain].Select(Read).ToArray();
        int side = source.features[terrain][0].width;
        int step = side / (64 * scale);
        var hist = new int[2, 3, 256];
        int[] count = new int[2];
        int textureChange = 0;
        for (int y = 1; y < rows - 1; y++)
        for (int x = 1; x < cols - 1; x++)
        {
            int cx = scale * (32 + 44 * x), cy = scale * (32 + 34 * y + (x & 1) * 17);
            var art = layers[(x + y * cols) % layers.Length];
            for (int j = -51; j < 51; j++)
            for (int i = -88; i < 88; i++)
            {
                float dy = Mathf.Abs(j + .5f);
                float d = Mathf.Min(51 - dy, (88 - Mathf.Abs(i + .5f)) * .76f - dy * .655f);
                if (d < 0 || (d > 6 && d < 27)) continue;
                int zone = d <= 6 ? 1 : 0;
                int index = (cy + j) * scaleFactor / scale * width + (cx + i) * scaleFactor / scale;
                var top = art[(side / 2 + step / 2 + j * step) * side + side / 2 + step / 2 + i * step];
                var color = Color32.Lerp(pixels[index], top, top.a / 255f);
                hist[zone, 0, color.r]++;
                hist[zone, 1, color.g]++;
                hist[zone, 2, color.b]++;
                count[zone]++;
                if (zone == 1) textureChange += Mathf.Abs(pixels[index].g - pixels[index + width * 2].g);
            }
        }
        int Median(int zone, int channel)
        {
            int n = count[zone] / 2;
            for (int c = 0; c < 256; c++)
                if ((n -= hist[zone, channel, c]) <= 0) return c;
            throw new Exception("缺少采样点");
        }
        int delta = Enumerable.Range(0, 3).Max(c => Mathf.Abs(Median(0, c) - Median(1, c)));
        float detail = (float)textureChange / count[1];
        if (delta > 7 || detail < 2.3f)
            throw new Exception($"{terrain} 同类接缝异常，最大通道差 {delta}，纹理变化 {detail:F2}");
        Debug.Log($"PASS surface {terrain} max channel difference {delta}, detail {detail:F2}");
    }

    private static void CheckForeground(GeneratedWorld world)
    {
        var initial = Read(world.texture);
        // 同时覆盖奇偶列与地图四角，检查局部刷新不会在邻格留下残影。
        foreach (int y in new[] { 0, world.height / 2, world.height - 1 })
            foreach (int x in new[] { 0, world.width / 2, world.width / 2 + 1, world.width - 1 })
                world.foreground.Add(y * world.width + x);
        Generator.UpdateOverview(world);
        if (initial.SequenceEqual(Read(world.texture)))
            throw new Exception("前景未替换远景地貌");
        world.foreground.Clear();
        Generator.UpdateOverview(world);
        if (!initial.SequenceEqual(Read(world.texture)))
            throw new Exception("移除前景后远景地貌未完整恢复");
    }

    private static void CheckDistrictArtwork()
    {
        var tiles=Resources.LoadAll<Texture2D>(HexTileArt.Root.TrimEnd('/'));
        if(tiles.Length<195 || tiles.Count(t=>t.width==768)<44) throw new Exception("地块资源不全 "+tiles.Length);
        foreach (var tile in tiles)
        {
            if(tile.width!=tile.height || (tile.width!=384 && tile.width!=768)) throw new Exception("地块尺寸异常 "+tile.name);
            var pixels=Read(tile);
            int unit=tile.width/384;
            int WidthAt(int y) => Enumerable.Range(0,tile.width).Count(x=>pixels[y*unit*tile.width+x].a>128)/unit;
            if (WidthAt(192)<344 || WidthAt(192)>352 || WidthAt(106)<168 || WidthAt(106)>224 ||
                WidthAt(78)!=0 || WidthAt(370)!=0 || pixels[192*unit*(tile.width+1)].a<128)
                throw new Exception($"地块轮廓异常 {tile.name}  {WidthAt(192)}/{WidthAt(106)}/{WidthAt(78)}/{WidthAt(370)}");
        }
        var art=new HexTileArt();
        try
        {
            foreach (SiteKind kind in AdventureSite.Kinds)
                CheckLayer(art.Site(kind,TerrainType.Plains),kind.ToString());
            foreach (var plan in CityBuildingPlan.All)
                CheckLayer(art.Building(new CityBuilding{kind=plan.kind},TerrainType.Plains),plan.kind.ToString());
            foreach (var terrain in new[]{TerrainType.Plains,TerrainType.Forest,TerrainType.Marsh,TerrainType.Snow,TerrainType.Desert,TerrainType.ShallowWater})
            {
                foreach (var plan in CityBuildingPlan.All.Where(p=>p.terrain.Allows(terrain)))
                {
                    art.Building(new CityBuilding{kind=plan.kind},terrain);
                    if (plan.Industry || LandIndustry.RequiresFeature(plan.kind)) art.Feature(plan.kind,terrain);
                }
                if (terrain!=TerrainType.ShallowWater)
                    foreach (SettlementRace race in Enum.GetValues(typeof(SettlementRace))) art.City(race,terrain);
            }
            foreach (GatheringResourceType resource in Enum.GetValues(typeof(GatheringResourceType)))
                CheckLayer(art.Gather(resource,TerrainType.Plains),resource.ToString());
        }
        finally { art.Dispose(); }
        foreach (string family in new[] { "grass", "hill", "forest", "lake" })
            for (int i = 0; i < 4; i++)
            {
                string key = $"{family}_{i}";
                var image = Resources.Load<Texture2D>(HexTileArt.Root + "Terrain/" + key);
                if (!image || image.width != 768) throw new Exception("缺少高清地形 " + key);
                var pixels = Read(image);
                if (family=="forest" && pixels.Skip(588*768).Any(p=>p.a>0 && p.b>150))
                    throw new Exception("树冠上方残留背景 " + key);
                if (family=="lake")
                {
                    var water=pixels[384*768+384];
                    var bank=pixels[208*768+384];
                    if(water.b<=water.r || bank.g<=bank.b) throw new Exception("湖泊缺少水面或岸线 " + key);
                }
            }
        Debug.Log("PASS transparent hexes "+tiles.Length);
        foreach (var plan in CityBuildingPlan.All.Where(p => p.kind >= CityBuildingKind.OreWorks))
        {
            string name = plan.kind.ToString();
            if (plan.Artwork != null) throw new Exception("地区建筑仍使用旧地点底座 " + name);
            CheckLayer(Resources.Load<Texture2D>("Images/plot/Landmarks/Building_" + name), name);
            if (!plan.Industry && !LandIndustry.RequiresFeature(plan.kind)) continue;
            var feature = Resources.Load<Texture2D>("Images/plot/Landmarks/Feature_" + name);
            if (!feature || !Read(feature).Any(c => c.a > 128)) throw new Exception("缺少地块图标 " + name);
        }
    }

    private static void CheckEdges(int column, bool districts)
    {
        // 沙漠孤格被六个草地邻格包围。红绿差由正变负，中间应有混色带。
        var world = new GeneratedWorld { width = 7, height = 7, terrain = new TerrainType[49], districts = districts };
        Array.Fill(world.terrain, TerrainType.Plains);
        world.terrain[3 * world.width + column] = TerrainType.Desert;
        int w = 6 * 44 + 64, h = 13 * 17 + 64;
        var texture = Generator.RenderGround(world, w, h);
        var pixels = Read(texture);
        int width = texture.width, height = texture.height;
        Object.DestroyImmediate(texture);
        var center = new Vector2(32 + column * 44, 32 + 3 * 34 + (column & 1) * 17);
        // 用两端实际色板的红绿差归一化，0 为草地、1 为沙地，亮度起伏不应误判为越界。
        int Warmth(Color32 c) => c.r - c.g;
        int grass = Warmth(Generator.GroundColor(TerrainType.Plains));
        int sand = Warmth(Generator.GroundColor(TerrainType.Desert));
        if (grass >= 0 || sand <= 0) throw new Exception("沙地和草地色相无法区分");
        float SandFraction(Vector2 point)
        {
            var color = pixels[(int)(point.y * height / h) * width + (int)(point.x * width / w)];
            if (color.a != 255) throw new Exception("地表有透明裂缝");
            return (float)(Warmth(color) - grass) / (sand - grass);
        }
        foreach (var delta in new Vector2[] { new(0, 34), new(0, -34), new(44, 17),
                     new(44, -17), new(-44, 17), new(-44, -17) })
        {
            int blended = 0;
            int samples = districts ? 120 : 20;
            for (int i = samples/4; i <= samples*3/4; i++)
            {
                float d = SandFraction(center + delta * ((float)i / samples));
                if (d > .18f && d < .88f) blended++;
            }
            if (districts)
            {
                // 自然边界不固定在正中。检查渐变有足够的宽度，且两边格心周围保留各自的主色。
                float before=SandFraction(center+delta*.22f), after=SandFraction(center+delta*.78f);
                if (blended<samples/8 || before<.8f || after>.2f)
                    throw new Exception($"地表过渡异常，列 {column} 方向 {delta}  {before}/{after} 过渡样本 {blended}");
            }
            if (SandFraction(center) < .9f || SandFraction(center + delta) > .14f || blended==0)
                throw new Exception($"混色异常，列 {column} 方向 {delta}，中心 {SandFraction(center)}，邻格 {SandFraction(center+delta)}");
        }
    }

    private static void CheckLayer(Texture2D texture, string name)
    {
        if (!texture) throw new Exception("缺少图层 " + name);
        var pixels = Read(texture);
        if (!pixels.Any(c => c.a > 20) || pixels.Take(texture.width * texture.height / 5).Any(c => c.a > 5))
            throw new Exception("图层为空或残留底座 " + name);
    }

    private static Color32[] Read(Texture2D texture)
    {
        var previous = RenderTexture.active;
        var rt = RenderTexture.GetTemporary(texture.width, texture.height);
        var copy = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
        try
        {
            Graphics.Blit(texture, rt);
            RenderTexture.active = rt;
            copy.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false);
            return copy.GetPixels32();
        }
        finally
        {
            Object.DestroyImmediate(copy);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
        }
    }
}
#endif
