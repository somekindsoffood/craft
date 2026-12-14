using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public static partial class ProceduralWorldGenerator
{
    // 只描述地面材质。林下、山脚仍是草地，绿洲周围仍是沙地。
    private static Color32 GroundColor(TerrainType terrain) => terrain switch
    {
        TerrainType.DeepWater => new Color32(10, 75, 110, 255),
        TerrainType.ShallowWater => new Color32(37, 138, 161, 255),
        TerrainType.Forest => new Color32(46, 81, 31, 255),
        TerrainType.Hills => new Color32(115, 134, 55, 255),
        TerrainType.Mountains => new Color32(90, 117, 53, 255),
        TerrainType.Marsh => new Color32(52, 57, 42, 255),
        TerrainType.Desert or TerrainType.DesertHills or TerrainType.Oasis =>
            new Color32(231, 189, 128, 255),
        TerrainType.Garden => new Color32(96, 132, 46, 255),
        TerrainType.Snow or TerrainType.SnowHills or TerrainType.SnowMountains =>
            new Color32(213, 226, 235, 255),
        _ => new Color32(119, 151, 46, 255)
    };

    internal static Texture2D RenderGround(GeneratedWorld world, int mapWidth, int mapHeight)
    {
        // 与地貌共用 UV。每两个逻辑像素采样一次，避免再分配一张上亿像素的底图。
        int width = (mapWidth + 1) / 2, height = (mapHeight + 1) / 2;
        var ground = new Color32[width * height];
        var colors = new Color32[world.terrain.Length];
        for (int i = 0; i < colors.Length; i++) colors[i] = GroundColor(world.terrain[i]);
        Color32 sea = GroundColor(TerrainType.DeepWater);
        int columns = world.width, rows = world.height;
        Parallel.For(0, height, y =>
        {
            float py = (y + 0.5f) * mapHeight / height - HexRadius;
            for (int x = 0; x < width; x++)
            {
                float px = (x + 0.5f) * mapWidth / width - HexRadius;
                // 世界坐标上的扰动让边界略有起伏。同一条边两侧、三格交点共用一次采样。
                float a = Mathf.PerlinNoise(px * 0.065f + 51f, py * 0.085f + 17f) - 0.5f;
                float b = Mathf.PerlinNoise(px * 0.036f + 31f, py * 0.053f + 93f) - 0.5f;
                float grain = Mathf.PerlinNoise(px * 0.17f + 21f, py * 0.23f + 45f) - 0.5f;
                float u = (px + 8f * a + 3.5f * grain) / HexHorizontalStep;
                float v = (py + 6f * b - 2.5f * grain) / HexVerticalStep;
                int left = Mathf.FloorToInt(u);
                float r = 0, g = 0, blue = 0, total = 0, water = 0;
                // 还原正六边形后，格心距离为 1。半径 0.70 只可能覆盖最近两列各两行，
                // 包含本格的六个方向，离开混合带后只剩当前格的颜色。
                for (int col = left; col <= left + 1; col++)
                {
                    float dy = v - (col & 1) * 0.5f;
                    int bottom = Mathf.FloorToInt(dy);
                    float reach = 0.49f - 0.75f * (u - col) * (u - col);
                    for (int row = bottom; row <= bottom + 1; row++)
                    {
                        float w = reach - (dy - row) * (dy - row);
                        if (w <= 0) continue;
                        w *= w;
                        int index = (uint)col < columns && (uint)row < rows ? row * columns + col : -1;
                        Color32 c = index >= 0 ? colors[index] : sea;
                        if (index < 0 || IsWater(world.terrain[index])) water += w;
                        r += w * c.r;
                        g += w * c.g;
                        blue += w * c.b;
                        total += w;
                    }
                }
                // 只在海陆交界加窄浅滩，海水深浅之间保持自然过渡。
                if (water > 0f && water < total)
                {
                    float coast = Fade(1f - Mathf.Abs(water / total - 0.51f) * 2.35f);
                    float shore = coast * 0.52f;
                    r += (223f * total - r) * shore;
                    g += (216f * total - g) * shore;
                    blue += (160f * total - blue) * shore;
                }
                float shade = 1f + a * 0.11f + b * 0.16f + grain * 0.11f;
                float scale = shade / total;
                ground[y * width + x] = new Color32((byte)Mathf.Min(255f, r * scale),
                    (byte)Mathf.Min(255f, g * scale), (byte)Mathf.Min(255f, blue * scale), 255);
            }
        });
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "World Ground", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(ground);
        texture.Apply(false, true);
        return texture;
    }

    private static Texture2D Render(GeneratedWorld world)
    {
        int width = Mathf.CeilToInt((world.width - 1) * HexHorizontalStep + BaseTileFootprint);
        int height = Mathf.CeilToInt((world.height - 0.5f) * HexVerticalStep + BaseTileFootprint);
        world.groundTexture = RenderGround(world, width, height);

        var atlas = new Dictionary<TerrainType, TerrainTextureData[]>();
        void Load(TerrainType type, params string[] names)
        {
            var thumbnails = new TerrainTextureData[names.Length];
            var textures = new Texture2D[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                var data = LoadLayer(names[i], type);
                textures[i] = CreateTerrainTexture(data, "Feature " + names[i]);
                thumbnails[i] = CreateDownsampledTerrainTexture(data, BaseTileFootprint, BaseTileFootprint);
            }
            world.features.Add(type, textures);
            atlas.Add(type, thumbnails);
        }
        Load(TerrainType.Plains, "grass_0", "grass_1", "grass_2", "grass_3");
        Load(TerrainType.Hills, "hill_0", "hill_1", "hill_2", "hill_3");
        Load(TerrainType.Forest, "forest_0", "forest_1", "forest_2", "forest_3");
        Load(TerrainType.Mountains, "mountain_0", "mountain_1", "mountain_2");
        Load(TerrainType.Marsh, "swamp_0", "swamp_1", "swamp_2", "swamp_3");
        Load(TerrainType.Desert, DesertResources);
        Load(TerrainType.DesertHills, DesertHillResources);
        Load(TerrainType.Oasis, OasisResources);
        Load(TerrainType.Garden, GardenResources);
        Load(TerrainType.Snow, SnowResources);
        Load(TerrainType.SnowHills, SnowHillResources);
        Load(TerrainType.SnowMountains, SnowMountainResources);
        Load(TerrainType.DeepWater, SeaResources);
        atlas.Add(TerrainType.ShallowWater, atlas[TerrainType.DeepWater]);

        var pixels = new Color32[width * height];
        for (int depth = world.height * 2 - 1; depth >= 0; depth--)
        {
            for (int x = depth & 1; x < world.width; x += 2)
            {
                int y = depth / 2, index = y * world.width + x;
                TerrainType type = world.terrain[index];
                var source = atlas[type][GetTerrainVariant(world, type, index)];
                if (source != null) DrawTileTexture(pixels, width, height, x, y, source);
            }
        }
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "World Features", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    internal static string SiteResource(SiteKind kind) => $"Images/plot/Sites/{kind}";

    internal static Texture2D CreateSiteLayer(SiteKind kind)
    {
        var data = LoadLayer(kind.ToString(), null);
        return data != null ? CreateTerrainTexture(data, "Landmark " + kind) : SiteIcons.Create(kind, false);
    }

    // 可以逐张换成独立的透明素材。旧版整格插画只在首次加载时拆层，不修改原图和详情页。
    private static TerrainTextureData LoadLayer(string name, TerrainType? type)
    {
        bool site = !type.HasValue;
        string folder = site ? "Landmarks" : "Features";
        var layer = LoadTerrainTexture($"Images/plot/{folder}/{name}",
            preserveAlpha: true);
        if (layer != null) return layer;

        string path = site ? $"Images/plot/Sites/{name}" : $"Images/plot/{name}";
        layer = LoadTerrainTexture(path,
            type != TerrainType.Mountains && type != TerrainType.SnowMountains, site);
        if (layer != null) MaskIllustration(layer, type);
        return layer;
    }

    private static float Fade(float value)
    {
        float t = Mathf.Clamp01(value);
        return t * t * (3f - 2f * t);
    }

    // 旧插画的草皮上表面约为 460×282，下面另带一圈深色土层。
    // 地面笔触在六边附近渐隐，树梢、山峰、风帆等可以伸出后缘。
    private static void MaskIllustration(TerrainTextureData layer, TerrainType? type)
    {
        bool site = !type.HasValue;
        bool grass = site || type is TerrainType.Plains or TerrainType.Forest or TerrainType.Hills
            or TerrainType.Mountains or TerrainType.Garden;
        bool water = type == TerrainType.DeepWater;
        bool snow = type is TerrainType.Snow or TerrainType.SnowHills or TerrainType.SnowMountains;
        // 按列找出真正超出六边形的轮廓。没有凸出物的后缘与前缘一样逐渐透明。
        var overhang = new float[layer.width];
        for (int x = 0; x < layer.width; x++)
        {
            float u = Mathf.Abs((x + 0.5f) / layer.width - 0.5f);
            float back = Mathf.Min(0.79f, 1.10f - 1.24f * u);
            for (int y = layer.height - 1; y > back * layer.height; y--)
            {
                if (layer.pixels[y * layer.width + x].a < 128) continue;
                overhang[x] = Fade((y / (float)layer.height - back) / 0.025f);
                break;
            }
        }
        // 横向羽化，避免细树梢和山尖下方产生竖直切线。
        const float falloff = 1f / 15f;
        for (int x = 1; x < overhang.Length; x++)
            overhang[x] = Mathf.Max(overhang[x], overhang[x - 1] - falloff);
        for (int x = overhang.Length - 2; x >= 0; x--)
            overhang[x] = Mathf.Max(overhang[x], overhang[x + 1] - falloff);

        for (int y = 0; y < layer.height; y++)
        {
            float v = (y + 0.5f) / layer.height;
            for (int x = 0; x < layer.width; x++)
            {
                int i = y * layer.width + x;
                Color32 c = layer.pixels[i];
                if (c.a == 0) continue;
                float u = Mathf.Abs((x + 0.5f) / layer.width - 0.5f);
                float side = 0.435f - u - 0.79f * Mathf.Abs(v - 0.525f);
                float edge = Mathf.Min(side, Mathf.Min(v - 0.24f, 0.77f - v));
                float surface = Fade(edge / 0.135f);
                float detail;
                if (grass)
                {
                    // 草地偏黄绿。较暗的投影、树冠以及岩石和建筑的颜色保留原有轮廓。
                    float meadow = Fade((c.g - c.r + 10f) / 19f) * Fade((c.g - c.b - 10f) / 34f)
                        * Fade((c.g - 48f) / 48f);
                    detail = 1f - meadow;
                }
                else if (snow)
                    detail = Fade((206f - c.r) / 55f);
                else if (water)
                    detail = 0f;
                else if (type == TerrainType.Marsh)
                    detail = Fade((c.g - 47f) / 42f);
                else
                    detail = Fade((220f - c.r) / 68f);

                float foreground = Fade(edge / 0.068f);
                if (v > 0.525f)
                {
                    // 保留与后缘相交的屋顶、风帆、岩石。颜色接近草地的部分仍随边缘淡出。
                    float projection = overhang[x];
                    if (grass)
                    {
                        float structure = Mathf.Max(Fade((c.r - c.g) / 16f), Fade((c.b - c.g + 5f) / 23f));
                        projection = Mathf.Max(projection, structure * Fade((0.33f - u) / 0.075f));
                    }
                    if (snow)
                        projection = Mathf.Max(projection, detail * Fade((0.26f - u) / 0.06f));
                    foreground = Mathf.Max(foreground, projection);
                    detail = Mathf.Max(detail, projection * Fade((v - 0.67f) / 0.09f));
                }
                if (site)
                {
                    // 地点只留中心建筑和接地阴影，消除外围草坪及原画两侧的零散小树。
                    foreground *= Fade((0.345f - u) / 0.095f);
                    detail = Mathf.Max(detail, Fade((0.295f - u) / 0.10f) * Fade((v - 0.29f) / 0.12f)
                        * Fade((0.78f - v) / 0.12f) * 0.28f);
                }
                float paint = site ? 0f : water ? 0.28f : 0.58f;
                float alpha = Mathf.Lerp(surface * paint, foreground, detail);
                layer.pixels[i].a = (byte)(c.a * alpha + 0.5f);
            }
        }
    }
}
