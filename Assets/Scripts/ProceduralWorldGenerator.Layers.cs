using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public static partial class ProceduralWorldGenerator
{
    // 只描述地面材质。林下、山脚仍是草地，绿洲周围仍是沙地。
    internal static Color32 GroundColor(TerrainType terrain) => terrain switch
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
        _ => new Color32(124, 153, 47, 255)
    };

    internal static Texture2D RenderGround(GeneratedWorld world, int mapWidth, int mapHeight)
    {
        // 与地貌共用 UV，优先保留接缝细节。大地图限制底图像素数，避免再分配上亿像素。
        float resolution = Mathf.Min(1f, Mathf.Sqrt(24000000f / (mapWidth * mapHeight)));
        int width = Mathf.CeilToInt(mapWidth * resolution), height = Mathf.CeilToInt(mapHeight * resolution);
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
                // 还原正六边形后，格心距离为 1。半径 0.64（大于三格交点的 0.577） 只可能覆盖最近两列各两行，
                // 包含本格的六个方向，离开混合带后只剩当前格的颜色。
                for (int col = left; col <= left + 1; col++)
                {
                    float dy = v - (col & 1) * 0.5f;
                    int bottom = Mathf.FloorToInt(dy);
                    float reach = 0.4096f - 0.75f * (u - col) * (u - col);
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
                float shade = 1f + a * 0.11f + b * 0.16f + grain * 0.15f;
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

        var crowns = world.crowns;
        var atlas = world.thumbnails;
        void Load(TerrainType type, params string[] names)
        {
            var thumbnails = new TerrainTextureData[names.Length];
            var textures = new Texture2D[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                var data = type == TerrainType.Plains ? Meadow(i) : LoadLayer(names[i], type);
                if (type is TerrainType.Hills or TerrainType.DesertHills or TerrainType.SnowHills)
                    LowerHills(data);
                if (type == TerrainType.Forest)
                    crowns[i] = CreateDownsampledTerrainTexture(data, CrownSize, CrownSize);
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
                DrawThumbnail(world, pixels, width, height, x, depth / 2, Vector2.zero);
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

    // 草地只叠加稀疏草丛，连续的地表底色和纹理由 RenderGround 负责。
    private static TerrainTextureData Meadow(int variant)
    {
        const int size = 256;
        var pixels = new Color32[size * size];
        var random = new System.Random(7103 + variant);
        for (int i = 0; i < 18 + variant * 2; i++)
        {
            int y = random.Next(73, 182);
            int span = 104 - Mathf.Abs(y - 128);
            int x = random.Next(128 - span, 128 + span);
            int height = random.Next(4, 10);
            for (int blade = -2; blade <= 2; blade++)
            {
                int length = random.Next(3, height + 1);
                var color = blade > 0 ? new Color32(222, 211, 93, 112) : new Color32(55, 91, 23, 122);
                for (int k = 0; k < length; k++)
                {
                    int px = x + blade + Mathf.RoundToInt((blade + 0.5f) * k * 0.39f);
                    pixels[(y + k) * size + px] = color;
                    if (k < length / 2) pixels[(y + k) * size + px + 1] = color;
                }
            }
        }
        return new TerrainTextureData { pixels = pixels, width = size, height = size };
    }

    private static void DrawThumbnail(GeneratedWorld world, Color32[] pixels, int width, int height,
        int x, int y, Vector2 offset)
    {
        int index = y * world.width + x;
        if (world.foreground.Contains(index)) return;
        TerrainType type = world.terrain[index];
        if (type == TerrainType.Forest)
            for (int edge = 0; edge < 3; edge++)
                if (ForestEdge(world, x, y, edge, out var shift, out int variant))
                    DrawTileTexture(pixels, width, height, x, y, world.crowns[variant], offset + shift);
        var source = world.thumbnails[type][GetTerrainVariant(world, type, index)];
        if (source != null) DrawTileTexture(pixels, width, height, x, y, source, offset);
    }

    // 只刷新地点出现或消失的局部区域。覆盖本格和六条边的树冠，按原顺序补画邻格。
    internal static void UpdateOverview(GeneratedWorld world)
    {
        var previous = world.thumbnailForeground;
        if (previous.SetEquals(world.foreground)) return;
        previous.SymmetricExceptWith(world.foreground);
        const int size = 96;
        var pixels = new Color32[size * size];
        var patch = new Texture2D(size, size, TextureFormat.RGBA32, false);
        foreach (int index in previous)
        {
            int x = index % world.width, y = index / world.width;
            int depth = y * 2 + (x & 1);
            int left = (int)(HexRadius + x * HexHorizontalStep) - size / 2;
            int bottom = (int)(HexRadius + depth * HexVerticalRadius) - size / 2;
            var offset = new Vector2(-left, -bottom);
            System.Array.Clear(pixels, 0, pixels.Length);
            for (int d = Mathf.Min(world.height * 2 - 1, depth + 5); d >= Mathf.Max(0, depth - 5); d--)
            for (int col = Mathf.Max(0, x - 2); col <= Mathf.Min(world.width - 1, x + 2); col++)
                if ((col & 1) == (d & 1)) DrawThumbnail(world, pixels, size, size, col, d / 2, offset);
            patch.SetPixels32(pixels);
            patch.Apply(false, false);
            int tx = Mathf.Max(left, 0), ty = Mathf.Max(bottom, 0);
            Graphics.CopyTexture(patch, 0, 0, tx - left, ty - bottom,
                Mathf.Min(size + left, world.texture.width) - tx,
                Mathf.Min(size + bottom, world.texture.height) - ty, world.texture, 0, 0, tx, ty);
        }
        if (Application.isPlaying) Object.Destroy(patch);
        else Object.DestroyImmediate(patch);
        previous.Clear();
        previous.UnionWith(world.foreground);
    }

    // 只检查后方三条边，跨格树冠按景深夹在两片林子之间。缩略图与近景共用位置。
    internal const int CrownSize = 38;
    internal static bool ForestEdge(GeneratedWorld world, int x, int y, int edge,
        out Vector2 offset, out int variant)
    {
        int dx = edge - 1;
        int nx = x + dx, ny = y + (dx == 0 ? 1 : (x & 1));
        offset = new Vector2(dx * HexHorizontalStep * 0.5f, dx == 0 ? HexVerticalRadius : 8f);
        variant = (GetForestVariant(world, y * world.width + x) + edge + 1) % TerrainVariantCount;
        return (uint)nx < world.width && ny < world.height &&
            world.terrain[ny * world.width + nx] == TerrainType.Forest &&
            !world.foreground.Contains(ny * world.width + nx);
    }

    // 保持山脚、格宽和命中区不变，只降低丘陵的高度和明暗反差。
    private static void LowerHills(TerrainTextureData data)
    {
        if (data == null) return;
        var pixels = new Color32[data.pixels.Length];
        float foot = data.height * 0.34f;
        for (int y = 0; y < data.height; y++)
        {
            float src = y <= foot ? y : foot + (y - foot) / 0.76f;
            int row = (int)src;
            if (row + 1 >= data.height) break;
            for (int x = 0; x < data.width; x++)
            {
                int i = row * data.width + x;
                Color32 c = Color32.Lerp(data.pixels[i], data.pixels[i + data.width], src - row);
                c.a = (byte)(c.a * 0.83f);
                pixels[y * data.width + x] = c;
            }
        }
        data.pixels = pixels;
    }

    // 在透明城市层内烘焙接地阴影，让本格地表透出，不另铺一块固定颜色的草坪。
    internal static Texture2D CreateCityLayer(SettlementRace race)
    {
        var data = LoadTerrainTexture($"Images/plot/City_{race}", preserveAlpha: true);
        if (data == null) return null;
        // 六边格前沿留出城门石路，三族建筑的城墙落在同一条基线上。
        int size = data.width;
        int width = Mathf.RoundToInt(size * 0.76f);
        var city = DownsampleTerrainTexture(data.pixels, size, size, width, width);
        int left = (size - width) / 2;
        int bottom = Mathf.RoundToInt(size * (race == SettlementRace.Human ? 0.242f : 0.203f));
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = (x + 0.5f) / size - 0.5f;
            float v = (y + 0.5f) / size;
            int sx = x - left, sy = y - bottom;
            Color32 c = (uint)sx < width && (uint)sy < width ? city[sy * width + sx] : default;
            if (v < 0.64f && v > 0.235f && c.a < 255)
            {
                float grain = Mathf.PerlinNoise(u * 95f + 50f, v * 145f);
                float distance = u * u * 6.9f + (v - 0.463f) * (v - 0.463f) * 39f;
                float court = Fade((1.12f - distance + 0.45f * (grain - 0.5f)) * 3.6f);
                float path = Fade((0.079f - Mathf.Abs(u) + grain * 0.02f) * 32f) * Fade((v - 0.235f) * 17f);
                float coverage = Mathf.Max(court, path) * (255 - c.a);
                if (coverage > 0)
                {
                    float shade = Fade((0.94f - distance - u * 0.65f) * 2.5f);
                    var stone = Color32.Lerp(new Color32(94, 78, 57, 255), new Color32(221, 192, 147, 255), grain);
                    stone = Color32.Lerp(stone, new Color32(29, 24, 16, 255), shade * 0.56f * (1f - path));
                    float alpha = c.a + coverage;
                    c = Color32.Lerp(stone, c, c.a / alpha);
                    c.a = (byte)alpha;
                }
            }
            data.pixels[y * size + x] = c;
        }
        var layer = CreateTerrainTexture(data, "City " + race);
        layer.filterMode = FilterMode.Trilinear;
        layer.mipMapBias = -0.35f;
        return layer;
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
                float surface = Fade((edge + (site ? 0f : 0.012f)) / (site ? 0.135f : 0.063f));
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

                float foreground = Fade(edge / (site ? 0.068f : 0.035f));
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
