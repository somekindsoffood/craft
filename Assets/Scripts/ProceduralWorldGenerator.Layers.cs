using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public static partial class ProceduralWorldGenerator
{
    // 各地貌的裸地中间色。混色只发生在地表，树冠、石块和建筑保留自己的明暗。
    internal static Color32 GroundColor(TerrainType terrain) => terrain switch
    {
        TerrainType.DeepWater => new Color32(10, 81, 115, 255),
        TerrainType.ShallowWater => new Color32(32, 122, 139, 255),
        TerrainType.Forest => new Color32(92, 116, 41, 255),
        TerrainType.Hills => new Color32(94, 115, 39, 255),
        TerrainType.Mountains => new Color32(95, 111, 42, 255),
        TerrainType.Marsh => new Color32(86, 98, 42, 255),
        TerrainType.Desert or TerrainType.DesertHills or TerrainType.Oasis =>
            new Color32(235, 180, 110, 255),
        TerrainType.Garden => new Color32(100, 112, 36, 255),
        TerrainType.Snow or TerrainType.SnowHills or TerrainType.SnowMountains =>
            new Color32(206, 213, 223, 255),
        _ => new Color32(108, 129, 43, 255)
    };

    // 从原画中央提取地表笔触。两端交叠保证可平铺，限制明暗范围，避免把主体也复制到地面上。
    private sealed class GroundDetail
    {
        private const int Size = 128, Overlap = 32;
        private readonly float[] samples = new float[Size * Size];

        internal GroundDetail(string family, int mid, int contrast)
        {
            var data = LoadTerrainTexture(HexTileArt.Root + "Terrain/" + family, preserveAlpha: true, size: 384);
            if (data == null) throw new System.InvalidOperationException("缺少地表原画 " + family);
            const int start = (384 - Size - Overlap) / 2;
            float Light(int x, int y) => Mathf.Clamp(data.pixels[(y + start) * data.width + x + start].g - mid,
                -contrast, contrast);
            float sum = 0;
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = Fade((x + .5f) / Overlap), v = Fade((y + .5f) / Overlap);
                float Row(int row) => x >= Overlap ? Light(x, row) : Mathf.Lerp(Light(x + Size, row), Light(x, row), u);
                float value = y >= Overlap ? Row(y) : Mathf.Lerp(Row(y + Size), Row(y), v);
                samples[y * Size + x] = value;
                sum += value;
            }
            float mean = sum / samples.Length;
            for (int i = 0; i < samples.Length; i++) samples[i] -= mean;
        }

        private float Read(float u, float v)
        {
            int x = Mathf.FloorToInt(u), y = Mathf.FloorToInt(v);
            const int mask = Size - 1;
            int left = x & mask, right = (x + 1) & mask;
            int lo = (y & mask) * Size, hi = ((y + 1) & mask) * Size;
            float a = samples[lo + left], b = samples[hi + left];
            a += (samples[lo + right] - a) * (u - x);
            b += (samples[hi + right] - b) * (u - x);
            return a + (b - a) * (v - y);
        }

        // 两层不同尺度的纹理按整张地图采样，不在格心或六边形边缘重置。
        internal float Sample(float x, float y) =>
            .74f * Read(x * 4.1f, y * 4.1f) + .55f * Read(x * 7.3f - y, y * 7.3f + x);
    }

    private static GroundDetail grassDetail, sandDetail, snowDetail, seaDetail;

    internal static Texture2D RenderGround(GeneratedWorld world, int mapWidth, int mapHeight)
    {
        // 与地貌共用 UV，优先保留接缝细节。大地图限制底图像素数，避免再分配上亿像素。
        float resolution = Mathf.Min(world.districts ? 3f : 1f, Mathf.Sqrt(24000000f / (mapWidth * mapHeight)));
        int width = Mathf.CeilToInt(mapWidth * resolution), height = Mathf.CeilToInt(mapHeight * resolution);
        var ground = new Color32[width * height];
        var colors = new Color32[world.terrain.Length];
        // 地区地图中的湖泊像绿洲一样自带岸线。旧世界的浅水仍属于海岸。
        bool inlandLakes = world.districts;
        for (int i = 0; i < colors.Length; i++)
        {
            var t = world.terrain[i];
            colors[i] = GroundColor(inlandLakes && t == TerrainType.ShallowWater ? TerrainType.Plains : t);
        }
        Color32 sea = GroundColor(TerrainType.DeepWater);
        Color32 pond = GroundColor(TerrainType.ShallowWater);
        // 只在主线程读取 Unity 资源，工作线程共享只读数组。
        var grass = grassDetail ??= new GroundDetail("grass_0", 129, 29);
        var desert = sandDetail ??= new GroundDetail("desert_3", 180, 23);
        var ice = snowDetail ??= new GroundDetail("snow_0", 213, 16);
        var ocean = seaDetail ??= new GroundDetail("sea_0", 81, 36);
        int columns = world.width, rows = world.height;
        Parallel.For(0, height, y =>
        {
            float py = (y + 0.5f) * mapHeight / height - HexRadius;
            for (int x = 0; x < width; x++)
            {
                float px = (x + 0.5f) * mapWidth / width - HexRadius;
                // 在世界空间弯曲采样坐标。大尺度决定海湾、林缘，小尺度打散沙土、雪线的轮廓。
                float a = Mathf.PerlinNoise(px * 0.065f + 51f, py * 0.085f + 17f) - 0.5f;
                float b = Mathf.PerlinNoise(px * 0.036f + 31f, py * 0.053f + 93f) - 0.5f;
                float grain = Mathf.PerlinNoise(px * 0.17f + 21f, py * 0.23f + 45f) - 0.5f;
                float broad = Mathf.PerlinNoise(px*.017f+72f,py*.024f+36f)-.5f;
                float u = px / HexHorizontalStep, v = py / HexVerticalStep;
                // 离中心越近，扰动越小。保证细长海岬和单格湖泊的中心仍是本格材质。
                int nearest=Mathf.RoundToInt(u);
                float dx=u-nearest, dyCenter=v-(nearest&1)*.5f;
                dyCenter-=Mathf.Round(dyCenter);
                float warp=Fade((.75f*dx*dx+dyCenter*dyCenter-.035f)/.15f);
                u+=warp*(13f*b+7f*a+2.6f*grain)/HexHorizontalStep;
                v+=warp*(11f*broad-7f*a+2.2f*grain)/HexVerticalStep;
                int left = Mathf.FloorToInt(u);
                float r = 0, g = 0, blue = 0, total = 0, water = 0, lake = 0, sand = 0, snow = 0;
                // 以格心间距为单位。多格交点统一归一化，只有底色参与过渡，保留树冠、岩石和草叶的清晰轮廓。
                for (int col = left; col <= left + 1; col++)
                {
                    float dy = v - (col & 1) * 0.5f;
                    int bottom = Mathf.FloorToInt(dy);
                    float reach = .745f - .75f * (u - col) * (u - col);
                    for (int row = bottom; row <= bottom + 1; row++)
                    {
                        float w = reach - (dy - row) * (dy - row);
                        if (w <= 0) continue;
                        // 削弱远处格子的贡献，让边缘可以弯曲而不侵入邻格中心。
                        w *= w * Mathf.Min(1,w*3.8f);
                        int index = (uint)col < columns && (uint)row < rows ? row * columns + col : -1;
                        if (index < 0 || world.terrain[index] == TerrainType.DeepWater ||
                            (!inlandLakes && world.terrain[index] == TerrainType.ShallowWater))
                        {
                            water += w;
                            if (index >= 0 && world.terrain[index] == TerrainType.ShallowWater) lake += w;
                            continue;
                        }
                        Color32 c = colors[index];
                        if (world.terrain[index] is TerrainType.Desert or TerrainType.DesertHills or TerrainType.Oasis) sand+=w;
                        if (world.terrain[index] is TerrainType.Snow or TerrainType.SnowHills or TerrainType.SnowMountains) snow+=w;
                        r += w * c.r;
                        g += w * c.g;
                        blue += w * c.b;
                        total += w;
                    }
                }
                float tx = px + 3.5f * b + 1.3f * a, ty = py + 3.5f * broad + 1.1f * a;
                // 这组噪声的均值略低于 0.5，补回约两级亮度，避免地表整体偏暗。
                float shade = 8f * a + 13f * b + 5f * grain + 18f * broad + 1.6f;
                if (total > 0)
                {
                    float temperate = Mathf.Max(0, total - sand - snow);
                    float steppe = 4 * sand * temperate / total;
                    float tundra = 4 * snow * temperate / total;
                    float grassInk = temperate > 0 ? temperate * (.72f * grass.Sample(tx, ty) + .73f * shade) : 0;
                    float sandInk = sand > 0 ? sand * (desert.Sample(tx, ty) + shade * .7f) : 0;
                    float snowInk = snow > 0 ? snow * (ice.Sample(tx, ty) + shade * .42f) : 0;
                    r += 1.23f * grassInk + .82f * sandInk + 1.15f * snowInk + 16 * steppe + 5 * tundra;
                    g += grassInk + sandInk + snowInk + 6 * steppe + 3 * tundra;
                    blue += .46f * grassInk + sandInk + .75f * snowInk + 12 * tundra - 4 * steppe;
                }
                if (water > 0)
                {
                    float fraction = water / (total + water);
                    float wet = Fade((fraction - .41f) / .18f);
                    float dry = total > 0 ? (1 - wet) / total : 0;
                    float shallow = Mathf.Max(lake / water, 1 - Fade((fraction - .53f) / .46f));
                    float shore = 2.1f * wet * (1 - wet);
                    float waves = ocean.Sample(tx, ty) * (.68f - .24f * shallow) + shade;
                    waves += 21 * Fade((waves - 16) / 16);
                    r = Mathf.Lerp(r * dry + wet * (Mathf.Lerp(sea.r, pond.r, shallow) + .4f * waves), 202, shore);
                    g = Mathf.Lerp(g * dry + wet * (Mathf.Lerp(sea.g, pond.g, shallow) + waves), 210, shore);
                    blue = Mathf.Lerp(blue * dry + wet * (Mathf.Lerp(sea.b, pond.b, shallow) + waves), 169, shore);
                    total = 1f;
                }
                float scale = 1f / total;
                ground[y * width + x] = new Color32((byte)Mathf.Clamp(r * scale + .5f, 0, 255),
                    (byte)Mathf.Clamp(g * scale + .5f, 0, 255), (byte)Mathf.Clamp(blue * scale + .5f, 0, 255), 255);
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

    internal static Vector2Int MapPixels(GeneratedWorld world) => new(
        Mathf.CeilToInt((world.width - 1) * HexHorizontalStep + BaseTileFootprint),
        Mathf.CeilToInt((world.height - 0.5f) * HexVerticalStep + BaseTileFootprint));

    private static Texture2D Render(GeneratedWorld world)
    {
        var size = MapPixels(world);
        int width = size.x, height = size.y;
        world.groundTexture = RenderGround(world, width, height);

        var atlas = world.thumbnails;
        void Load(TerrainType type,string family,int count)
        {
            var thumbnails = new TerrainTextureData[count];
            var textures = new Texture2D[count];
            for (int i=0;i<count;i++)
            {
                string name=$"Terrain/{family}_{i}";
                var data = ReadHexTile(name,type,false);
                textures[i] = CreateTerrainTexture(data,name);
                thumbnails[i] = CreateDownsampledTerrainTexture(data,BaseTileFootprint,BaseTileFootprint);
            }
            world.features.Add(type,textures);
            atlas.Add(type,thumbnails);
        }
        Load(TerrainType.Plains,"grass",TerrainVariantCount);
        Load(TerrainType.Hills,"hill",TerrainVariantCount);
        Load(TerrainType.Forest,"forest",TerrainVariantCount);
        Load(TerrainType.Mountains,"mountain",MountainVariantCount);
        Load(TerrainType.Marsh,"swamp",MarshVariantCount);
        Load(TerrainType.Desert,"desert",TerrainVariantCount);
        Load(TerrainType.DesertHills,"desert_hill",TerrainVariantCount);
        Load(TerrainType.Oasis,"oasis",OasisVariantCount);
        Load(TerrainType.Garden,"garden",GardenVariantCount);
        Load(TerrainType.Snow,"snow",TerrainVariantCount);
        Load(TerrainType.SnowHills,"snow_hill",SnowHillVariantCount);
        Load(TerrainType.SnowMountains,"snow_mountain",SnowMountainVariantCount);
        Load(TerrainType.DeepWater,"sea",1);
        if (world.districts) Load(TerrainType.ShallowWater,"lake",TerrainVariantCount);
        else Load(TerrainType.ShallowWater,"sea",1);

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


    private static void DrawThumbnail(GeneratedWorld world, Color32[] pixels, int width, int height,
        int x, int y, Vector2 offset)
    {
        int index = y * world.width + x;
        if (world.foreground.Contains(index)) return;
        TerrainType type = world.terrain[index];
        var source = world.thumbnails[type][GetTerrainVariant(world, type, index)];
        if (source != null) DrawTileTexture(pixels, width, height, x, y, source, offset);
    }

    // 只刷新地点出现或消失的局部区域，按原顺序补画邻格。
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

    internal static Texture2D CreateMapTile(string name,TerrainType ground)
    {
        var data=ReadHexTile(name,ground,true);
        return CreateTerrainTexture(data,name);
    }

    private static float Fade(float value)
    {
        float t = Mathf.Clamp01(value);
        return t * t * (3f - 2f * t);
    }

    // 保留导入尺寸，将两种分辨率都映射到同一个 352×204 的局部坐标系。
    // 独立查看时保留土层。拼接地图时只淡化边缘，保留主体、投影和越过后缘的轮廓。
    private static TerrainTextureData ReadHexTile(string name,TerrainType ground,bool landmark)
    {
        var tile=LoadTerrainTexture(HexTileArt.Root+name,preserveAlpha:true,size:0);
        if (tile==null) throw new System.InvalidOperationException("缺少六边形地块 "+name);
        int size=tile.width;
        float unit=384f/size;
        bool water=IsWater(ground);
        bool lake=name.StartsWith("Terrain/lake_",System.StringComparison.Ordinal) ||
            (ground==TerrainType.ShallowWater && name.StartsWith("Features/",System.StringComparison.Ordinal));
        bool forest=ground==TerrainType.Forest;
        bool plain=ground is TerrainType.Desert or TerrainType.Snow;
        string climate=landmark ? HexTileArt.Climate(ground) : "";
        bool adapt=climate.Length>0 && !name.EndsWith(climate,System.StringComparison.Ordinal);
        var tint=GroundColor(ground);
        // 用连续的剪影保护整段屋檐、树冠和风车叶片。单列采样会在树梢下面留下竖线。
        var canopy=new float[size];
        for (int x=0;x<size;x++)
        {
            for (int y=size-1;y*unit>=295;y--)
                if (tile.pixels[y*size+x].a>=90)
                {
                    canopy[x]=Fade((y*unit-294)*.18f);
                    break;
                }
        }
        for (int x=1;x<size;x++) canopy[x]=Mathf.Max(canopy[x],canopy[x-1]-.055f*unit);
        for (int x=size-2;x>=0;x--) canopy[x]=Mathf.Max(canopy[x],canopy[x+1]-.055f*unit);
        for (int y=0;y<size;y++)
        {
            float dy=(y+.5f)*unit-192f;
            for(int x=0;x<size;x++)
            {
                int i=y*size+x;
                Color32 c=tile.pixels[i];
                if (c.a==0) continue;
                float dx=Mathf.Abs((x+.5f)*unit-192f);
                float edge=Mathf.Min(102-Mathf.Abs(dy), (176-dx)*.76f-Mathf.Abs(dy)*.655f);
                float mask=Fade((edge-3)/(landmark ? 35 : 16));
                float silhouette=canopy[x]*Fade((dy-45)/32);
                if (lake)
                {
                    float bank=Fade((c.g-c.b-6)/36f);
                    mask=Fade((edge-4)/13)*(1-.72f*bank*Fade((42-edge)/30));
                }
                else if (landmark)
                {
                    float meadow=Fade((c.g-c.r+4)/15f)*Fade((c.g-c.b-18)/31f)*Fade((c.g-55)/42f);
                    // 不将塔尖、屋瓦、深色门洞和岩石当成空地淡化。
                    float detail=climate switch
                    {
                        "_Snow" when !adapt=>Fade((211-c.r)/63f),
                        "_Desert" when !adapt=>Fade((220-c.r)/68f),
                        "_Lake" when !adapt=>Fade((c.r-c.b+50)/66f),
                        _=>1-meadow
                    };
                    float nearEdge=Fade((edge-6)/9f);
                    if (dy>54) nearEdge=Mathf.Max(nearEdge,Fade((102-dy)/5)*Fade((91-dx)/18));
                    mask=Mathf.Max(mask,nearEdge*detail);
                    if (adapt && meadow>0)
                    {
                        float shade=Mathf.Clamp((c.g+30)/162f,.58f,1.13f);
                        Color32 target=new((byte)Mathf.Min(255,tint.r*shade),(byte)Mathf.Min(255,tint.g*shade),
                            (byte)Mathf.Min(255,tint.b*shade),c.a);
                        c=Color32.Lerp(c,target,meadow);
                    }
                    if (climate.Length==0 || adapt)
                        mask*=1-meadow*(forest ? .73f : .51f);
                }
                else if (water)
                {
                    // 保留浅水中的睡莲，波纹随连续水面延伸。
                    mask *= ground == TerrainType.ShallowWater
                        ? .09f + .46f * Fade((c.r - c.b + 31) / 51f)
                        : .12f;
                }
                else if (ground==TerrainType.Plains)
                {
                    // 连续地表负责大范围明暗。原画保留草叶、石头和低矮灌木的轮廓。
                    float accent=Mathf.Max(Fade((88-c.g)/29f),Fade((c.b-105)/48f));
                    // 保留草叶的细笔触，避免黄绿色高光反复排成亮线。
                    float daylight=Fade((c.g-154)/64f)*(1-accent);
                    c=Color32.Lerp(c,tint,.42f*daylight);
                    mask*=.28f+.72f*accent;
                }
                else if (forest || ground==TerrainType.Hills)
                {
                    // 只收紧最暗的树荫和最亮的草坡，保留树冠与岩石的光照方向。
                    float extremes=Fade((65-c.g)/55f)+Fade((c.g-185)/65f);
                    c=Color32.Lerp(c,tint,.12f*extremes);
                    mask=Fade((edge-4)/32f);
                }
                else
                {
                    // 把与裸地接近的颜色交给连续材质，保留与地面明暗或色相不同的细节。
                    float luma = Mathf.Abs(c.g - tint.g);
                    float chroma = Mathf.Max(Mathf.Abs((c.r - c.g) - (tint.r - tint.g)),
                        Mathf.Abs((c.b - c.g) - (tint.b - tint.g)));
                    float detail = Mathf.Max(Fade((luma - 15) / 26), Fade((chroma - 7) / 23));
                    mask *= Mathf.Lerp(plain ? .22f : .54f, 1, detail);
                }
                c.a=(byte)(Mathf.Max(silhouette,mask)*c.a+.5f);
                tile.pixels[i]=c;
            }
        }
        return tile;
    }
}
