using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// 正交俯视，地表 x/z 坐标用相邻格中心的距离计量。可见区单独渲染，
// 让原地图的迷雾、地区高亮、队伍、鼠标拾取都沿用同一个像素坐标系。
internal sealed partial class MapScene3D : IDisposable
{
    private const string Preference = "Craft.Map3D";
    internal static bool Enabled
    {
        get => PlayerPrefs.GetInt(Preference,0) == 1;
        set => PlayerPrefs.SetInt(Preference,value ? 1 : 0);
    }

    private const int PatchSize = 6;
    private const float Step = .8660254f;
    private const float PX = ProceduralWorldGenerator.HexHorizontalStep / Step;
    private const float PZ = ProceduralWorldGenerator.HexVerticalStep;
    private const float Margin = ProceduralWorldGenerator.HexRadius;
    private const float Plain = .054f;

    internal GeneratedWorld World { get; }
    private readonly MapModel[] pending, displayed;
    private readonly Material paint;
    private readonly CommandBuffer commands;
    private RenderTexture color, shadows;
    private Vector4 previousView;
    private readonly List<Mesh> visible = new();
    private readonly Patch[] patches;
    private readonly int columns;
    private readonly Builder builder;
    private bool distant;
    private int frame;

    private sealed class Patch
    {
        internal Mesh land, objects;
        internal int lastFrame;
        internal bool propsDirty;
        internal void Clear()
        {
            Release(land);
            Release(objects);
            land = objects = null;
        }
    }

    internal MapScene3D(GeneratedWorld world)
    {
        World = world;
        var shader = Resources.Load<Shader>("MapLandscape");
        if (!shader || !shader.isSupported)
        {
            Debug.LogWarning("3D 地图着色器不可用，已切回 2D 绘制。");
            return;
        }
        paint = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        paint.SetVector("_ProjectionScale",new Vector4(PX,PZ,Mathf.Sqrt(PX*PX-PZ*PZ),Plain));
        commands = new CommandBuffer { name = "World landscape" };
        columns = (world.width+PatchSize-1)/PatchSize;
        patches = new Patch[columns*((world.height+PatchSize-1)/PatchSize)];
        pending = new MapModel[world.terrain.Length];
        displayed = new MapModel[pending.Length];
        builder = new Builder(world,pending);
    }

    internal void Begin()
    {
        if (pending != null) Array.Clear(pending,0,pending.Length);
    }

    internal void Place(Vector2Int tile, MapModel model)
    {
        if (pending != null && (uint)tile.x < World.width && (uint)tile.y < World.height)
            pending[tile.y * World.width + tile.x] = model;
    }

    private static void Release(Object obj)
    {
        if (!obj) return;
        if (Application.isPlaying) Object.Destroy(obj);
        else Object.DestroyImmediate(obj);
    }

    public void Dispose()
    {
        commands?.Release();
        Release(color);
        Release(shadows);
        Release(paint);
        if (patches != null) foreach (var patch in patches) patch?.Clear();
    }

    // 只在地点变化时重做所在分块的模型，探索、开发和施工都不必重建地表。
    private bool Collect(Vector4 view)
    {
        ++frame;
        visible.Clear();
        // 旧世界总览可同时看到 256 × 256 格，此时每格只有几个屏幕像素。
        bool far = view.z > 80*ProceduralWorldGenerator.HexHorizontalStep;
        if (distant!=far)
        {
            distant=far;
            foreach (var patch in patches) patch?.Clear();
        }
        bool dirty = false;
        for (int k=0;k<pending.Length;k++)
        {
            if (pending[k].Same(displayed[k])) continue;
            int x=k%World.width, z=k/World.width;
            int index=z/PatchSize*columns+x/PatchSize;
            if (patches[index]!=null) patches[index].propsDirty=true;
            // A new platform on a slope or in water can also touch adjacent patches.
            if (pending[k].HasModel!=displayed[k].HasModel && Builder.Adapts(World.terrain[k]))
            {
                for (int j=Math.Max(0,z-2)/PatchSize;j<=Math.Min(z+2,World.height-1)/PatchSize;j++)
                for (int i=Math.Max(0,x-2)/PatchSize;i<=Math.Min(x+2,World.width-1)/PatchSize;i++)
                    patches[j*columns+i]?.Clear();
            }
            displayed[k]=pending[k];
        }
        int left = Mathf.FloorToInt(((view.x-view.z*.5f)/PX-2)/Step/PatchSize);
        int right = Mathf.CeilToInt(((view.x+view.z*.5f)/PX+2)/Step/PatchSize);
        int bottom = Mathf.FloorToInt(((view.y-view.w*.5f)/PZ-3)/PatchSize);
        int top = Mathf.CeilToInt(((view.y+view.w*.5f)/PZ+2)/PatchSize);
        for (int i=0;i<patches.Length;i++)
        {
            int u = i%columns, v = i/columns;
            var patch = patches[i];
            if (u < left || u >= right || v < bottom || v >= top)
            {
                if (patch?.land && frame-patch.lastFrame>90) patch.Clear();
                continue;
            }
            patch ??= patches[i] = new Patch();
            patch.lastFrame = frame;
            int x0 = u*PatchSize, z0 = v*PatchSize;
            int x1 = Math.Min(x0+PatchSize,World.width), z1 = Math.Min(z0+PatchSize,World.height);
            bool rebuild = !patch.land || patch.propsDirty;
            patch.propsDirty = false;
            if (!patch.land) patch.land = builder.Land(x0,z0,x1,z1,distant);
            if (rebuild)
            {
                Release(patch.objects);
                patch.objects = builder.Objects(x0,z0,x1,z1,distant);
                dirty = true;
            }
            visible.Add(patch.land);
            if (patch.objects) visible.Add(patch.objects);
        }
        return dirty;
    }

    private static bool Allocate(ref RenderTexture rt,int width,int height,bool shadow)
    {
        if (rt && rt.width==width && rt.height==height && rt.IsCreated()) return false;
        Release(rt);
        var format = shadow && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGHalf)
            ? RenderTextureFormat.RGHalf : RenderTextureFormat.ARGB32;
        var desc = new RenderTextureDescriptor(width,height,format,shadow ? 0 : 24) { msaaSamples = shadow ? 1 : 4 };
        desc.msaaSamples = Mathf.Max(1,SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc));
        rt = new RenderTexture(desc)
        {
            hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp,
            name = shadow ? "Map light" : "Map landscape"
        };
        rt.Create();
        return true;
    }

    internal bool Draw(Rect map,Rect viewport)
    {
        if (!paint) return false;
        var clip = Rect.MinMaxRect(Mathf.Max(map.x,viewport.x),Mathf.Max(map.y,viewport.y),
            Mathf.Min(map.xMax,viewport.xMax),Mathf.Min(map.yMax,viewport.yMax));
        if (clip.width<=0 || clip.height<=0) return true;
        var pixels = ProceduralWorldGenerator.MapPixels(World);
        float dx = pixels.x/map.width, dz = pixels.y/map.height;
        Vector4 view = new((clip.center.x-map.x)*dx-Margin,(map.yMax-clip.center.y)*dz-Margin,
            clip.width*dx,clip.height*dz);
        float density = Mathf.Max(1,GUI.matrix.m00);
        density = Mathf.Min(density,4096/Mathf.Max(clip.width,clip.height));
        int w = Mathf.Max(1,Mathf.CeilToInt(clip.width*density)), h = Mathf.Max(1,Mathf.CeilToInt(clip.height*density));
        var image = Frame(view,w,h);
        if (!image) return false;
        GUI.DrawTexture(clip,image,ScaleMode.StretchToFill,false);
        return true;
    }

    // 视野范围采用原地图的逻辑像素，输出分辨率采用屏幕的物理像素。
    internal RenderTexture Frame(Vector4 view,int w,int h)
    {
        if (!paint) return null;
        bool changed = Allocate(ref color,w,h,false);
        changed |= Allocate(ref shadows,Mathf.Min(3072,w+128),Mathf.Min(3072,h+128),true);
        if (!color.IsCreated() || !shadows.IsCreated()) return null;
        if (Collect(view) || changed || view!=previousView)
        {
            Render(view);
            previousView = view;
        }
        return color;
    }

    private void Render(Vector4 view)
    {
        paint.SetVector("_MapView",view);
        paint.SetVector("_SunView",new Vector4(view.x/PX,view.y/PZ,view.z/PX+2,view.w/PZ+2));
        paint.SetTexture("_SunHeights",shadows);
        var target = RenderTexture.active;
        commands.Clear();
        commands.SetRenderTarget(shadows);
        commands.ClearRenderTarget(false,true,Color.clear);
        foreach (var mesh in visible) commands.DrawMesh(mesh,Matrix4x4.identity,paint,0,0);
        foreach (var mesh in visible) commands.DrawMesh(mesh,Matrix4x4.identity,paint,0,1);
        commands.SetRenderTarget(color);
        commands.ClearRenderTarget(true,true,new Color(.13f,.31f,.4f));
        foreach (var mesh in visible) commands.DrawMesh(mesh,Matrix4x4.identity,paint,0,2);
        try { Graphics.ExecuteCommandBuffer(commands); }
        finally { RenderTexture.active = target; }
    }
}
