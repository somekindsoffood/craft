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
        CheckEdges(2);
        CheckEdges(3);
        var settings = new WorldGenerationSettings { testScenario = WorldGenerationSettings.SiteTest };
        var world = Generator.Generate(settings);
        try
        {
            if (world.texture == world.groundTexture || !Read(world.texture).Any(c => c.a == 0))
                throw new Exception("缩略图没有独立的透明地貌层");
            CheckForeground(world);
            foreach (var pair in world.features)
                foreach (var texture in pair.Value) CheckLayer(texture, pair.Key.ToString());
            foreach (SiteKind kind in AdventureSite.Kinds)
            {
                var site = Generator.CreateSiteLayer(kind);
                try { CheckLayer(site, kind.ToString()); }
                finally { Object.DestroyImmediate(site); }
            }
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

    private static void CheckEdges(int column)
    {
        // 沙漠孤格被六个草地邻格包围。红绿差由正变负，中间应有混色带。
        var world = new GeneratedWorld { width = 7, height = 7, terrain = new TerrainType[49] };
        Array.Fill(world.terrain, TerrainType.Plains);
        world.terrain[3 * world.width + column] = TerrainType.Desert;
        int w = 6 * 44 + 64, h = 13 * 17 + 64;
        var texture = Generator.RenderGround(world, w, h);
        var pixels = Read(texture);
        int width = texture.width, height = texture.height;
        Object.DestroyImmediate(texture);
        var center = new Vector2(32 + column * 44, 32 + 3 * 34 + (column & 1) * 17);
        int Difference(Vector2 point)
        {
            var color = pixels[(int)(point.y * height / h) * width + (int)(point.x * width / w)];
            if (color.a != 255) throw new Exception("地表有透明裂缝");
            return color.r - color.g;
        }
        foreach (var delta in new Vector2[] { new(0, 34), new(0, -34), new(44, 17),
                     new(44, -17), new(-44, 17), new(-44, -17) })
        {
            bool blended = false;
            for (int i = 5; i <= 15; i++)
            {
                int d = Difference(center + delta * (i / 20f));
                if (d > -22 && d < 32) blended = true;
            }
            if (Difference(center) < 34 || Difference(center + delta) > -25 || !blended)
                throw new Exception($"混色异常，列 {column} 方向 {delta}");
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
