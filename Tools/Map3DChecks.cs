// 与游戏脚本放在同一程序集内，使用带图形设备的 Unity Editor 运行 Map3DChecks.Run。
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Map3DChecks
{
    public static void Run()
    {
        // 取分块交界处的湖泊，校验建造和移除时相邻分块也会更新。
        const int size=12, pixels=256;
        var world=new GeneratedWorld { width=size, height=size, terrain=new TerrainType[size*size] };
        var tile=new Vector2Int(6,6);
        Array.Fill(world.terrain,TerrainType.Plains);
        world.terrain[tile.y*size+tile.x]=TerrainType.ShallowWater;
        var view=new Vector4(tile.x*ProceduralWorldGenerator.HexHorizontalStep,
            tile.y*ProceduralWorldGenerator.HexVerticalStep,128,128);
        var original=(TerrainType[])world.terrain.Clone();
        var screen=new Texture2D(pixels,pixels,TextureFormat.RGB24,false);
        var previous=RenderTexture.active;
        using var scene=new MapScene3D(world);
        Color32[] Draw(MapModel model)
        {
            scene.Begin();
            scene.Place(tile,model);
            var result=scene.Frame(view,pixels,pixels);
            if (!result || RenderTexture.active!=previous)
                throw new Exception("3D 地图不可用或渲染目标未还原");
            RenderTexture.active=result;
            screen.ReadPixels(new Rect(0,0,pixels,pixels),0,0);
            RenderTexture.active=previous;
            return screen.GetPixels32();
        }

        try
        {
            var empty=Draw(default);
            var building=Draw(MapModel.Construction);
            var finished=Draw(MapModel.Building(CityBuildingKind.SiteWatermill));
            if (Differences(empty,building)<200 || Differences(building,finished)<200)
                throw new Exception("施工或完工后未换模型");
            var restored=Draw(default);
            var cached=Draw(default);
            if (Differences(empty,restored)>4 || Differences(restored,cached)!=0)
                throw new Exception("移除建筑时地表未还原或静止画面不稳定");
            for (int i=0;i<original.Length;i++)
                if (world.terrain[i]!=original[i]) throw new Exception("绘制改变了地形数据");
            Debug.Log("PASS 3D terrain, construction, completion, restoration, cached frame");
            tile=new Vector2Int(4,4);
            view.x=tile.x*ProceduralWorldGenerator.HexHorizontalStep;
            view.y=tile.y*ProceduralWorldGenerator.HexVerticalStep;
            CheckCollection(Draw);
        }
        finally
        {
            RenderTexture.active=previous;
            Object.DestroyImmediate(screen);
        }
    }

    // Reuse the same camera, tile and seed so changes in orientation cannot hide a duplicate.
    // A site and its buildable equivalent intentionally share artwork, so compare within groups.
    private static void CheckCollection(Func<MapModel,Color32[]> draw)
    {
        var bare=draw(default);
        var samples=new List<(string name,Color32[] pixels)>();
        int count=0;
        void Check(string name,MapModel model)
        {
            var pixels=draw(model);
            if (Differences(bare,pixels,200)<200) throw new Exception("缺少 3D 模型 "+name);
            foreach (var sample in samples)
                if (Differences(sample.pixels,pixels,100)<100)
                    throw new Exception($"3D 模型重复或过于相似 {name} / {sample.name}");
            samples.Add((name,pixels));
            count++;
        }
        foreach (var plan in CityBuildingPlan.All)
            Check(plan.kind.ToString(),MapModel.Building(plan.kind));
        samples.Clear();
        foreach (var kind in AdventureSite.Kinds) Check(kind.ToString(),MapModel.Site(kind));
        samples.Clear();
        foreach (var plan in CityBuildingPlan.All)
            if (LandIndustry.FeatureName(plan.kind).Length>0)
                Check(plan.kind.ToString(),MapModel.Feature(plan.kind));
        samples.Clear();
        foreach (GatheringResourceType kind in Enum.GetValues(typeof(GatheringResourceType)))
            Check(kind.ToString(),MapModel.Gather(kind));
        samples.Clear();
        foreach (SettlementRace race in Enum.GetValues(typeof(SettlementRace)))
            Check(race.ToString(),MapModel.City(race));
        var mirror=draw(MapModel.Building(CityBuildingKind.Mirror));
        draw(MapModel.Construction);
        if (Differences(mirror,draw(MapModel.Building(CityBuildingKind.Mirror)))>4)
            throw new Exception("重建同一地块的奇观时朝向或造型改变");
        Debug.Log($"PASS {count} district, site, resource and settlement models");
    }

    private static int Differences(Color32[] before,Color32[] after,int stopAt=int.MaxValue)
    {
        int count=0;
        for (int i=0;i<before.Length;i++)
        {
            var a=before[i];
            var b=after[i];
            // 容许多重采样与颜色量化的末位差异。
            if (Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b)<=6) continue;
            if (++count>=stopAt) break;
        }
        return count;
    }
}
#endif
