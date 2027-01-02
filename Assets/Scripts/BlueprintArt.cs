using UnityEngine;

internal static class BlueprintArt
{
    private const int Sectors=9;
    private const float RimRadius=.478f; // 以图标边长为单位，圆环和徽记共用半径。
    private static readonly Color Ink=new Color32(52,28,19,255);
    private static readonly Color Bronze=new Color32(153,79,25,255);
    private static readonly Color Light=new Color32(255,233,156,255);
    private static Texture2D rims,emblems;

    private static Texture2D Layer(int size,Color32[] pixels)
    {
        var texture=new Texture2D(size,size,TextureFormat.RGBA32,true){
            name="图纸特性镶边",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,
            hideFlags=HideFlags.HideAndDontSave
        };
        texture.SetPixels32(pixels);
        texture.Apply(true,true);
        return texture;
    }

    // 图集每格宽 384，环纹中线半径为 160。以两枚相邻徽记的角平分线为接缝。
    private const int ArcCount=Sectors*2;
    private static readonly Texture2D[] combinations=new Texture2D[1<<Sectors];
    private static Color32[] atlasPixels;
    private static (int arc,int other,Color32 clasp)[] pieces;

    private static Rect Cell(int index)=>new(index%3/3f,(2-index/3)/3f,1f/3,1f/3);

    private static void PrepareArcs(int size)
    {
        atlasPixels=rims.GetPixels32();
        pieces=new (int,int,Color32)[size*size];
        for(int p=0;p<pieces.Length;p++)
        {
            float x=p%size+.5f-size*.5f,y=p/size+.5f-size*.5f;
            float t=Mathf.Repeat(Mathf.Atan2(x,y)*ArcCount/(2*Mathf.PI),ArcCount);
            int arc=(int)t;
            float offset=t-arc;
            int other=(arc+(offset<.5f?ArcCount-1:1))%ArcCount;

            // 金扣只出现在不同纹样交接处，遮住两侧花纹的断面。
            float across=Mathf.Min(offset,1-offset)*2*Mathf.PI/ArcCount*160;
            float radial=Mathf.Abs(Mathf.Sqrt(x*x+y*y)-160);
            float edge=Mathf.Max(across+.24f*radial-10,radial+.91f*across-24);
            Color32 clasp=default;
            if(edge<0)
                clasp=edge>-2?Ink:edge>-4?Light:edge>-6?Bronze:
                    Color.Lerp(Bronze,Light,1-across*.14f);
            pieces[p]=(arc,other,clasp);
        }
    }

    private static Texture2D CombinedRim(int mask)
    {
        if(combinations[mask]) return combinations[mask];
        int size=rims.width/3;
        if(pieces==null) PrepareArcs(size);

        // 九个方向相隔 40°，任意两方向的中点都落在 20° 的分界线上。
        var offsets=new int[ArcCount];
        for(int arc=0;arc<ArcCount;arc++)
        {
            float nearest=ArcCount;
            for(int i=0;i<Sectors;i++)
            {
                if((mask&(1<<i))==0) continue;
                float distance=Mathf.Abs(arc+.5f-2*i);
                distance=Mathf.Min(distance,ArcCount-distance);
                if(distance>=nearest) continue;
                nearest=distance;
                offsets[arc]=(2-i/3)*size*rims.width+i%3*size;
            }
        }
        var pixels=new Color32[size*size];
        for(int p=0;p<pixels.Length;p++)
        {
            var part=pieces[p];
            int start=offsets[part.arc];
            pixels[p]=part.clasp.a!=0 && start!=offsets[part.other]?part.clasp:
                atlasPixels[start+p/size*size*3+p%size];
        }
        return combinations[mask]=Layer(size,pixels);
    }

    private static void DrawRim(Rect square,BlueprintTraits traits)
    {
        if(!rims) rims=Resources.Load<Texture2D>("UI/BlueprintRims");
        if(!rims) return;
        float side=square.width*RimRadius*384/160;
        var bounds=new Rect(square.center.x-side/2,square.center.y-side/2,side,side);
        if(traits.Count==1)
            GUI.DrawTextureWithTexCoords(bounds,rims,Cell((int)traits.first-1));
        else
        {
            int mask=0;
            for(int i=0;i<traits.Count;i++) mask|=1<<((int)traits.At(i)-1);
            GUI.DrawTexture(bounds,CombinedRim(mask));
        }
    }

    // 只叠加透明徽记，保留图标本身的轮廓和金边。
    private static void DrawEmblems(Rect square,BlueprintTraits traits,Rect? limits)
    {
        if(!emblems) emblems=Resources.Load<Texture2D>("UI/BlueprintEmblems");
        if(!emblems) return;
        for(int i=0;i<traits.Count;i++)
        {
            int index=(int)traits.At(i)-1;
            float angle=index*(2*Mathf.PI/Sectors);
            var axis=new Vector2(Mathf.Sin(angle),-Mathf.Cos(angle));
            float radius=square.width*RimRadius;
            if(limits is Rect box)
            {
                // 紧凑格子只把靠边的徽记沿半径内移，避开相邻格子和物品名称。
                float pad=square.width*.145f;
                var centerPoint=square.center;
                if(Mathf.Abs(axis.x)>.001f)
                    radius=Mathf.Min(radius,((axis.x>0?box.xMax-pad:box.xMin+pad)-centerPoint.x)/axis.x);
                if(Mathf.Abs(axis.y)>.001f)
                    radius=Mathf.Min(radius,((axis.y>0?box.yMax-pad:box.yMin+pad)-centerPoint.y)/axis.y);
            }
            Vector2 center=square.center+axis*radius;
            float w=square.width*.282f;
            GUI.DrawTextureWithTexCoords(new Rect(center.x-w/2,center.y-w/2,w,w),emblems,Cell(index));
        }
    }

    // 工坊大卡把特性镶在原画的铜槽里。背包等小图仍用辨识度更高的旧圆环。
    private static readonly Color32[] InlayColors={
        new(54,129,109,255), new(70,113,149,255), new(184,96,32,255),
        new(112,137,63,255), new(154,44,30,255), new(101,64,139,255),
        new(34,134,162,255), new(166,65,97,255), new(181,126,32,255)
    };
    private static readonly Texture2D[] inlays=new Texture2D[1<<Sectors];
    private static Texture2D Inlay(int mask)
    {
        if(inlays[mask]) return inlays[mask];
        const int side=320;
        const float radius=148;
        // 每段取最近徽记所属的珐琅色。接缝为铜铆钉，不再覆盖整条原画金边。
        var owners=new int[ArcCount];
        for(int arc=0;arc<ArcCount;arc++)
        {
            float best=ArcCount;
            for(int k=0;k<Sectors;k++)
            {
                if((mask&(1<<k))==0) continue;
                float distance=Mathf.Abs(arc+.5f-2*k);
                distance=Mathf.Min(distance,ArcCount-distance);
                if(distance<best) { owners[arc]=k; best=distance; }
            }
        }
        var pixels=new Color32[side*side];
        for(int p=0;p<pixels.Length;p++)
        {
            float x=p%side+.5f-side/2,y=p/side+.5f-side/2;
            float d=x*x+y*y;
            if(d<137*137 || d>159*159) continue;
            float r=Mathf.Sqrt(d)-radius;
            float sector=Mathf.Repeat(Mathf.Atan2(x,y)*ArcCount/(2*Mathf.PI),ArcCount);
            int i=Mathf.Min(ArcCount-1,(int)sector);
            float u=sector-i;
            float offset=Mathf.Min(u,1-u);
            int adjacent=(i+(u<.5f?ArcCount-1:1))%ArcCount;
            float light=.5f+.5f*(y-x)/209f;
            var copper=Color.Lerp(new Color32(128,64,26,255),new Color32(255,218,137,255),light);
            float edge=Mathf.Abs(r);
            float width=6.6f;
            Color c=Color.Lerp(Ink,InlayColors[owners[i]],.67f+.33f*light);
            if(r>1 && r<3) c=Color.Lerp(c,Light,.32f);
            if(edge>3.6f) c=edge>5.5f ? Ink : copper;
            // 每个方向的短刻纹和分段处的菱形铜扣共用同一光源。
            float diamond=offset*54+edge*.82f;
            if(owners[adjacent]!=owners[i] && diamond<9)
            {
                width=11;
                c=diamond>7.3f ? Ink : r>0 ? Light : copper;
            }
            else if(Mathf.Abs(u-.5f)*56+edge<3.8f) c=copper;
            c.a=Mathf.Clamp01(width-edge);
            if(c.a>0) pixels[p]=c;
        }
        return inlays[mask]=Layer(side,pixels);
    }

    internal static void DrawInFrame(Rect image,Texture2D icon,BlueprintTraits traits,float radius)
    {
        if(Event.current.type!=EventType.Repaint) return;
        if(traits.Count==0) { Draw(image,icon);return; }
        int mask=0;
        for(int i=0;i<traits.Count;i++) mask|=1<<((int)traits.At(i)-1);
        var center=image.center;
        float side=radius*320/148;
        GUI.DrawTexture(new Rect(center.x-side/2,center.y-side/2,side,side),Inlay(mask));
        Draw(image,icon);
        if(!emblems) emblems=Resources.Load<Texture2D>("UI/BlueprintEmblems");
        if(!emblems) return;
        float badge=radius*.418f;
        var original=GUI.color;
        for(int i=0;i<traits.Count;i++)
        {
            int index=(int)traits.At(i)-1;
            float angle=index*(2*Mathf.PI/Sectors);
            var location=center+new Vector2(Mathf.Sin(angle),-Mathf.Cos(angle))*radius;
            var rect=new Rect(location.x-badge/2,location.y-badge/2,badge,badge);
            GUI.color=original*new Color(.23f,.11f,.05f,.7f);
            GUI.DrawTextureWithTexCoords(new Rect(rect.x,rect.y+1.5f,badge,badge),emblems,Cell(index));
            GUI.color=original*new Color(1,.94f,.83f);
            GUI.DrawTextureWithTexCoords(rect,emblems,Cell(index));
        }
        GUI.color=original;
    }

    // 原画中心存在较多透明留白的图标。只裁展示 UV，保留物品原贴图与特性圆框的尺寸。
    public static void Draw(Rect area,Texture2D icon,BlueprintTraits traits=default,Rect? limits=null)
    {
        if(!icon || Event.current.type!=EventType.Repaint) return;
        float span=icon.name switch
        {
            "wooden_charm" or "copper_band" or "iron_ring" or "silver_ring" => 0.64f,
            "bone_charm" or "copper_charm" or "bone_dagger" or "crow_beak_dagger" or
            "faceless_dagger" or "hunters_dagger" or "mist_dagger" or "rusty_dagger" or
            "shadow_stitch_dagger" or "skinner_dagger" or "snake_fang_dagger" or
            "cloth_cap" or "healing_tonic" or "wakefulness_tonic" or
            "gold_ring" or "simple_clockwork" or "wooden_gear" or "novice_scroll" => 0.74f,
            "dragonscale_charm" or "faceless_charm" or "guardian_bronze_plaquette" or "moonstone_charm" or
            "raven_charm" or "silver_charm" or "battleaxe_hatchet" or "beast_boar" or
            "beast_wolf" or
            "blood_rose_dagger" or "moonfall_dagger" or "owl_eye_dagger" or "throat_cutter_dagger" or
            "cloth_gloves" or "rough_leather_gloves" or "deerstalker" or "wind_hood" or
            "musket_flint" or "musket_silverbullet" or "bear_strength_tonic" or
            "gale_tonic" or "phoenix_tear" or "strong_healing_tonic" or "dragon_ring" or
            "gem_ring" or "moonlight_ring" or "obsidian_ring" or "serpent_ring" or
            "starscar_ring" or "copper_gear" or "advanced_scroll" or "basic_scroll" or
            "quick_study_scroll" or "round_shield" or "cloth_shoes" or "staff_apprentice" => 0.82f,
            "hard_leather_beast_armor" => .88f,
            _=>1f
        };
        float side=Mathf.Min(area.width,area.height);
        var square=new Rect(area.center.x-side/2,area.center.y-side/2,side,side);
        // 圆环是独立的底层装饰，特性数量不改变原图的绘制区域或裁切比例。
        if(traits.Count>0) DrawRim(square,traits);
        GUI.DrawTextureWithTexCoords(square,icon,new Rect((1-span)/2,(1-span)/2,span,span));
        if(traits.Count>0) DrawEmblems(square,traits,limits);
    }

    // 在小奖励图上按比例绘制图纸角标，避免固定大小的文字块盖住物品。
}
