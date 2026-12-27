using UnityEngine;
using K = CityBuildingKind;

public sealed partial class GamePlaceholder
{
    private enum PlotMark { Coins, Sandglass, Shard }
    private Texture2D plotMarks;
    private GUIStyle mapCountStyle;

    // 用同一个槽位对齐地块角标的视觉中心。
    private void DrawPlotMark(Rect slot, PlotMark mark)
    {
        if (Event.current.type!=EventType.Repaint) return;
        if (!plotMarks) plotMarks=Resources.Load<Texture2D>("UI/PlotMarks");
        Vector2 center=mark switch
        {
            PlotMark.Coins => new Vector2(.255f,.725f),
            PlotMark.Sandglass => new Vector2(.75f,.755f),
            _ => new Vector2(.75f,.245f)
        };
        GUI.DrawTextureWithTexCoords(slot,plotMarks,AtCenter(center,.43f,.43f));
    }

    private Texture2D arcaneProps;

    // 2D 附件锚定在画面里的拱门、泉眼和屋顶上，使用与原画相同的缩放。
    private void DrawArcaneProps(Rect art,K kind,bool building,TerrainType ground)
    {
        if (art.width<36 || Event.current.type!=EventType.Repaint) return;
        void Prop(float x,float y,float w,float h,float u,float v)
        {
            if (!arcaneProps) arcaneProps=Resources.Load<Texture2D>("UI/ArcaneProps");
            var slot=AtCenter(art.center+new Vector2(x,y)*art.width,w*art.width,h*art.height);
            GUI.DrawTextureWithTexCoords(slot,arcaneProps,AtCenter(new Vector2(u,v),.49f,.48f));
        }
        void Keystone(float x,float y,float size)
        {
            float w=art.width*size;
            DrawPlotMark(AtCenter(art.center+new Vector2(x,y)*art.width,w,w),PlotMark.Shard);
        }

        switch(kind)
        {
            case K.RelicWorks:
                if (building) Keystone(0,-.164f,.145f);
                else if (ground==TerrainType.Snow) Prop(.021f,-.022f,.241f,.244f,.25f,.747f);
                else Prop(-.018f,-.026f,.218f,.216f,.25f,.747f);
                break;
            case K.Academy:
                Prop(0,building?-.252f:-.25f,.244f,.226f,.748f,.749f);
                break;
            case K.SpiritWorks:
            case K.Hospice:
                Prop(0,building?-.224f:-.138f,.195f,.195f,.25f,.25f);
                break;
            case K.GemWorks:
                Prop(0,building?-.186f:-.12f,.48f,.298f,.748f,.25f);
                break;
            case K.StarTower:
                if (!building) Prop(0,.014f,.31f,.21f,.748f,.25f);
                Keystone(0,building?-.224f:-.107f,.17f);
                break;
            case K.OreWorks:
                if (building) Keystone(-.051f,-.09f,.098f);
                break;
            case K.GeologyHall:
                if (building) Keystone(0,-.201f,.155f);
                else
                {
                    Keystone(-.056f,-.121f,.112f);
                    Keystone(.043f,-.19f,.065f);
                }
                break;
            case K.Altar:
            case K.Guild:
                Keystone(0,-.159f,.151f);
                break;
        }
    }

    private int BuildingCountdown(WorldLocation place,IndustryLedger ledger)
    {
        if (place.site is AdventureSite site)
        {
            if (AdventureSite.IsWonder(site.kind)) return activities.ReadyIn(site.kind.ToString(),BuildingDay);
            return site.IsYield || site.kind==SiteKind.MercenaryCamp
                ? Mathf.Max(0,Mathf.CeilToInt(site.ReadyAt-SiteTime)) : 0;
        }
        if (place.construction is { Building:true } project)
            return Mathf.Max(0,Mathf.CeilToInt(project.started+project.durationDays-WorldDays));
        if (ledger?.work>0) return ledger.work;
        if (place.building is not CityBuilding b) return 0;
        if (ledger!=null && b.Plan.Industry) return ledger.cooldown;
        int remaining=Mathf.Max(0,b.nextDay-BuildingDay);
        return b.Plan.Wonder ? Mathf.Max(remaining,activities.ReadyIn(b.kind.ToString(),BuildingDay)) : remaining;
    }

    private static readonly Color CountdownInk=new Color32(255,247,203,255);
    private static float CountdownSize(float scale=2.6f) => Mathf.Clamp(9.4f*scale,11,31);

    private void DrawPlotCountdown(Vector2 center,float scale,int remaining)
    {
        if (remaining<=0) return;
        float size=CountdownSize(scale);
        DrawSandglass(center+Vector2.up*(12.05f*scale),size,remaining);
    }

    private void DrawSandglass(Vector2 edge,float size,int remaining,bool urgent=false)
    {
        if (Event.current.type!=EventType.Repaint) return;
        float digits=remaining>=10 ? .94f : .49f;
        DrawPlotMark(AtCenter(edge-Vector2.right*(digits*size*.56f),size,size),PlotMark.Sandglass);
        DrawMapCount(edge+Vector2.right*(size*.4f),size,remaining,
            urgent ? new Color32(255,152,98,255) : CountdownInk);
    }

    private void DrawMapCount(Vector2 center,float size,int count,Color ink,string prefix="")
    {
        mapCountStyle??=new GUIStyle(partySkin.level){fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};
        mapCountStyle.fontSize=Mathf.Max(10,Mathf.RoundToInt(size*.69f));
        string value=prefix+count;
        mapCountStyle.normal.textColor=PartySkin.Ink;
        float stroke=Mathf.Min(1.65f,size*.085f);
        for (int i=0;i<8;i++)
        {
            float a=Mathf.PI*i*.25f;
            GUI.Label(AtCenter(center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*stroke,2*size,size+4),value,mapCountStyle);
        }
        mapCountStyle.normal.textColor=ink;
        GUI.Label(AtCenter(center,2*size,size+4),value,mapCountStyle);
    }
}
