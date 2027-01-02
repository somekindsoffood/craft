using UnityEngine;

public sealed partial class GamePlaceholder
{
    private Texture2D inlaySheet, giltSheet;
    private static Texture2D mountSheet;
    private static GUIStyle choiceInk;
    // 工具、宝石属性、添加、空槽和选中槽。坐标按原画的左上角计算。
    private static readonly RectInt[] inlayBounds={
        new(32,17,366,367), new(453,20,340,364), new(850,16,376,363),
        new(23,464,382,299), new(449,430,350,355), new(873,427,341,367),
        new(35,842,362,369), new(441,836,369,362), new(859,836,368,363)
    };
    private static readonly Rect[] plateBounds={
        new(15,176,596,300),new(643,176,596,300)
    };
    private Texture2D GiltSheet=>giltSheet??=Resources.Load<Texture2D>("UI/AtelierGilt");
    private static readonly Rect[] choiceBounds={
        new(21,828,584,249),new(649,828,583,249)
    };
    private void DrawInlay(Rect rect,int index)
    {
        if(Event.current.type!=EventType.Repaint) return;
        inlaySheet??=Resources.Load<Texture2D>("UI/AtelierInlays");
        PartySkin.DrawCutout(rect,inlaySheet,inlayBounds[index]);
    }

    internal static void DrawChoiceBackground(Rect rect,bool active,bool hover)
    {
        if(Event.current.type!=EventType.Repaint) return;
        if(!mountSheet) mountSheet=Resources.Load<Texture2D>("UI/AtelierFasteners");
        var src=choiceBounds[active?1:0];
        if(rect.height<=49) { DrawBeveledPanel(rect,mountSheet,src,hover);return; }
        // 名册行与宽按钮复用同一圈黄铜包边，行高增加时只延展中间部分。
        const float cap=13,edge=71;
        float side=Mathf.Min(21,rect.width*.25f);
        System.Span<float> x=stackalloc float[]{rect.x,rect.x+side,rect.xMax-side,rect.xMax};
        System.Span<float> y=stackalloc float[]{rect.y,rect.y+cap,rect.yMax-cap,rect.yMax};
        System.Span<float> u=stackalloc float[]{src.x,src.x+110,src.xMax-110,src.xMax};
        System.Span<float> v=stackalloc float[]{src.y,src.y+edge,src.yMax-edge,src.yMax};
        var tint=GUI.color;
        if(hover) GUI.color*=new Color(1.18f,1.15f,1.08f,1);
        for(int i=0;i<3;i++)
        for(int j=0;j<3;j++)
            DrawCutout(PartySkin.PixelBounds(Rect.MinMaxRect(x[i],y[j],x[i+1],y[j+1])),
                mountSheet,Rect.MinMaxRect(u[i],v[j],u[i+1],v[j+1]));
        GUI.color=tint;
    }

    private static void DrawBeveledPanel(Rect rect,Texture2D sheet,Rect src,bool hover)
    {
        var color=GUI.color;
        if(hover) GUI.color*=new Color(1.18f,1.15f,1.08f,1);
        // 保留按钮两侧的倒角，只让中间的平面适应不同宽度。
        float edge=src.width*.19f, cap=Mathf.Min(rect.width*.29f,edge*rect.height/src.height);
        DrawCutout(PartySkin.PixelBounds(new Rect(rect.x,rect.y,cap,rect.height)),sheet,new Rect(src.x,src.y,edge,src.height));
        DrawCutout(PartySkin.PixelBounds(new Rect(rect.x+cap,rect.y,rect.width-2*cap,rect.height)),sheet,new Rect(src.x+edge,src.y,src.width-2*edge,src.height));
        DrawCutout(PartySkin.PixelBounds(new Rect(rect.xMax-cap,rect.y,cap,rect.height)),sheet,new Rect(src.xMax-edge,src.y,edge,src.height));
        GUI.color=color;
    }

    private Rect StationMount(Rect cell,string label,bool active,bool hover)
    {
        var center=cell.center-Vector2.up*12;
        var plate=AtCenter(center,cell.width-9,Mathf.Min(91,cell.height-29));
        DrawBeveledPanel(plate,GiltSheet,plateBounds[active?1:0],hover);
        WoodLabel(new Rect(cell.x,plate.yMax,cell.width,24),label,partySkin.center,label.Length>7,true);
        float side=Mathf.Min(plate.height-7,plate.width*.69f);
        return AtCenter(center,side,side);
    }
}
