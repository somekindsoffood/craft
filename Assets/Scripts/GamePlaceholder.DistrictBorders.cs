using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private Texture2D districtBorders;
    private GeneratedWorld borderWorld;
    private int[] borderRegions;
    private (string id, Color color)[] borderRulers;

    // 领地页和地区总览共用同一幅边界图。平移、缩放和切换选区只改变绘制位置。
    private void DrawDistrictBorders(Rect map)
    {
        if (!DistrictMode || Event.current.type!=EventType.Repaint) return;
        EnsureDistrictBorders();
        GUI.DrawTexture(map,districtBorders);
    }

    private const int UnexploredRegion = -2;
    private void EnsureDistrictBorders()
    {
        bool changed=borderWorld!=world || !districtBorders;
        if (changed)
        {
            borderWorld=world;
            borderRegions=new int[world.regionOwner.Length];
            borderRulers=new (string,Color)[world.regionCities.Count];
        }
        for (int i=0;i<borderRegions.Length;i++)
        {
            int r=Explored(new Vector2Int(i%world.width,i/world.width)) ? world.regionOwner[i] : UnexploredRegion;
            changed |= borderRegions[i]!=r;
            borderRegions[i]=r;
        }
        for (int r=0;r<borderRulers.Length;r++)
        {
            var city=world.regionCities[r];
            var ruler=Visible(city.tile) ? LocationFaction(city) : null;
            var current=(ruler?.id,ruler?.color ?? Color.gray);
            changed |= borderRulers[r]!=current;
            borderRulers[r]=current;
        }
        if (!changed) return;
        if (districtBorders)
        {
            if (Application.isPlaying) Destroy(districtBorders);
            else DestroyImmediate(districtBorders);
        }
        int width=world.texture.width*BorderScale;
        districtBorders=new Texture2D(width,world.texture.height*BorderScale,TextureFormat.RGBA32,true)
        {
            name="District borders",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear
        };
        var pixels=districtBorders.GetPixelData<Color32>(0);
        for (int i=0;i<pixels.Length;i++) pixels[i]=default;
        var inks=new Color32[borderRulers.Length][][];
        for (int r=0;r<inks.Length;r++) inks[r]=BorderInks(borderRulers[r].color);
        borderSides??=BuildBorderSides();
        for (int i=0;i<borderRegions.Length;i++)
        {
            int r=borderRegions[i];
            if (r<0) continue;
            var p=new Vector2Int(i%world.width,i/world.width);
            var center=TileCenter(p)*BorderScale;
            int origin=(int)center.y*width+(int)center.x;
            var neighbors=ProceduralWorldGenerator.GetRegionNeighbors(p.x);
            for (int s=0;s<6;s++)
            {
                var n=p+neighbors[s];
                int other=(uint)n.x<world.width && (uint)n.y<world.height ? borderRegions[n.y*world.width+n.x] : -1;
                if (other==r || other==UnexploredRegion) continue;
                // 海岸为单边细线。同势力辖区仍有分界，国境则各绘本方半边。
                int band=other<0 ? 0 : borderRulers[r].id==borderRulers[other].id ? 1 : 2;
                var ink=inks[r][band];
                foreach (var dot in borderSides[s])
                {
                    int index=origin+dot.y*width+dot.x;
                    Color32 sample=ink[dot.step];
                    if (sample.a>pixels[index].a) pixels[index]=sample;
                }
            }
        }
        districtBorders.Apply(true,true);
    }

    private const int BorderScale=2;
    private const int BorderSteps=48;
    private static (int x,int y,int step)[][] borderSides;

    // 六个方向只采样一次。线段按真实六边形裁切，拐角取最强的一笔，避免缝隙和叠色。
    private static (int,int,int)[][] BuildBorderSides()
    {
        var sides=new (int,int,int)[6][];
        const int h=(int)ProceduralWorldGenerator.HexVerticalRadius*BorderScale;
        for(int s=0;s<6;s++)
        {
            var dots=new List<(int,int,int)>();
            Vector2 Vertex(int k)=>new(RegionCorners[k].x,-RegionCorners[k].y);
            var a=Vertex(s);
            var delta=Vertex((s+1)%6)-a;
            for(int y=-h;y<h;y++)
            {
                float t=Mathf.Abs(y+.5f)/h;
                int half=Mathf.RoundToInt(ProceduralWorldGenerator.HexHorizontalStep*BorderScale*(2-t)/3);
                for(int x=-half;x<half;x++)
                {
                    Vector2 v=new Vector2(x+.5f,y+.5f)/BorderScale-a;
                    float d=(v-delta*Mathf.Clamp01(Vector2.Dot(v,delta)/delta.sqrMagnitude)).magnitude;
                    int step=Mathf.RoundToInt(d*8);
                    if(step<BorderSteps) dots.Add((x,y,step));
                }
            }
            sides[s]=dots.ToArray();
        }
        return sides;
    }

    private static Color32[][] BorderInks(Color color)
    {
        Color ink=new Color32(36,25,24,255), light=new Color32(255,233,183,255);
        var result=new Color32[3][];
        for(int band=0;band<3;band++)
        {
            var strip=result[band]=new Color32[BorderSteps];
            float width=band==0 ? .66f : band==1 ? .49f : 1f;
            var tint=Color.Lerp(color,light,band==1 ? .48f : .12f);
            for(int k=0;k<strip.Length;k++)
            {
                float d=k/(8*width);
                Color c=Color.Lerp(ink,tint,Mathf.SmoothStep(0,1,(d-.38f)/.48f));
                c=Color.Lerp(c,light,.53f*Mathf.Clamp01(1-Mathf.Abs(d-1.96f)/.36f));
                c.a=(.96f-.12f*Mathf.Min(d,2)-.46f*Mathf.SmoothStep(0,1,(d-1.95f)/.55f))*
                    Mathf.SmoothStep(1,0,(d-2.5f)/3.5f);
                strip[k]=c;
            }
        }
        return result;
    }
}
