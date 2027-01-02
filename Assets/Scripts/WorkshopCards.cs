using UnityEngine;

// 图纸、制造卡和工艺详情按相同的原画坐标绘制。每张原画的铜边和横幅高度略有差异。
internal static class WorkshopCards
{
    private const string Preference="Craft.BlueprintFrame";
    private static readonly string[] Names={"炉火铜铸","月桂手札","星辰仪轨","白瓷龙纹"};
    private static readonly string[] Faces={"ForgeCard","ForgeCardGrove","ForgeCardOrrery","ForgeCardKiln"};
    private static readonly float[] Center={.2585f,.291f,.281f,.304f};
    private static readonly float[] Radius={.4f,.437f,.415f,.426f};
    private static readonly float[] Ribbon={.576f,.592f,.582f,.598f};
    private static readonly Texture2D[] Textures=new Texture2D[4];
    private static Texture2D inserts;
    private static int selected=-1;
    internal static int Style
    {
        get
        {
            if(selected<0) selected=Mathf.Clamp(PlayerPrefs.GetInt(Preference,0),0,Names.Length-1);
            return selected;
        }
        set
        {
            if(value==Style || value<0 || value>=Names.Length) return;
            selected=value;
            PlayerPrefs.SetInt(Preference,value);
        }
    }

    private static Texture2D Face(int i)
    {
        if(!Textures[i]) Textures[i]=Resources.Load<Texture2D>("UI/"+Faces[i]);
        return Textures[i];
    }

    internal static float CaptionY(Rect card) => card.y+card.height*Ribbon[Style];
    internal static float Rim(float width) => width*Radius[Style];
    internal static Rect Art(Rect card)
    {
        float side=card.width*.737f;
        return new Rect(card.center.x-side/2,card.y+card.height*Center[Style]-side/2,side,side);
    }
    internal static void Paint(Rect card)
    {
        GUI.DrawTexture(card,Face(Style));
        if(!inserts) inserts=Resources.Load<Texture2D>("UI/ForgeCardArches");
        if(!inserts) return;
        // 横幅下的弧线、角饰和底边都是原画的一部分，整幅一次绘制。
        var uv=new Rect((21+Style%2*768)/1536f,1f-(484+Style/2*512)/1024f,727f/1536f,468f/1024f);
        GUI.DrawTextureWithTexCoords(PartySkin.PixelBounds(Apron(card)),inserts,uv);
    }

    internal static Rect Apron(Rect card) =>
        Rect.MinMaxRect(card.x,CaptionY(card)+card.height*.043f,card.xMax,card.yMax);

    // 透明光晕从卡边向内外衰减。九宫格保持四角的光斑大小，卡牌中间保留原色。
    private static Texture2D halo;
    internal static void Selection(Rect card)
    {
        if(Event.current.type!=EventType.Repaint) return;
        const int size=96;
        if(!halo)
        {
            halo=new Texture2D(size,size,TextureFormat.RGBA32,false)
                {name="工艺选中光",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            var pixels=new Color32[size*size];
            for(int i=0;i<pixels.Length;i++)
            {
                float x=Mathf.Abs(i%size-47.5f)-22,y=Mathf.Abs(i/size-47.5f)-22;
                float d=new Vector2(Mathf.Max(0,x),Mathf.Max(0,y)).magnitude+Mathf.Min(Mathf.Max(x,y),0)-13;
                float edge=Mathf.Exp(-d*d/28f);
                float haze=Mathf.Exp(-d*d/(d>0?53f:118f));
                float corner=Mathf.Clamp01((Mathf.Min(x,y)+8)/15);
                var color=Color.Lerp(new Color(.25f,1,.49f),new Color(.82f,1,.72f),edge*(.66f+.34f*corner));
                color.a=(.31f*edge+.48f*haze)*(.82f+.18f*corner);
                pixels[i]=color;
            }
            halo.SetPixels32(pixels);
            halo.Apply(false,true);
        }
        float scale=Mathf.Min(1,card.width/155,card.height/155);
        var r=PartySkin.Inset(card,-13*scale);
        float e=44*scale;
        System.Span<float> xCuts=stackalloc float[]{r.x,r.x+e,r.xMax-e,r.xMax};
        System.Span<float> yCuts=stackalloc float[]{r.y,r.y+e,r.yMax-e,r.yMax};
        System.Span<float> uv=stackalloc float[]{0,44f/size,52f/size,1};
        for(int row=0;row<3;row++)
            for(int col=0;col<3;col++)
                if(row!=1 || col!=1)
                    GUI.DrawTextureWithTexCoords(PartySkin.PixelBounds(Rect.MinMaxRect(xCuts[col],yCuts[row],xCuts[col+1],yCuts[row+1])),
                        halo,Rect.MinMaxRect(uv[col],1-uv[row+1],uv[col+1],1-uv[row]));
    }

    private static Texture2D actions;
    internal static Rect CloseArea(Rect panel) =>
        new(panel.xMax-(Desk ? 77 : 75),panel.y+(Desk ? 38 : 21),46,46);

    internal static bool CloseButton(Rect area)
    {
        bool hover=GUI.enabled && area.Contains(Event.current.mousePosition);
        ActionIcon(PartySkin.Inset(area,hover?0:3),true);
        return GUI.Button(area,GUIContent.none,GUIStyle.none);
    }

    internal static void ActionIcon(Rect bounds,bool close)
    {
        if(Event.current.type!=EventType.Repaint) return;
        if(!actions) actions=Resources.Load<Texture2D>("UI/WorkshopActions");
        var uv=close?new Rect(.546f,.108f,.396f,.784f):new Rect(.042f,.066f,.438f,.868f);
        GUI.DrawTextureWithTexCoords(bounds,actions,uv);
    }

    // 用同一块原画截取上半部。画框的尺寸可以独立改变，框内的物品始终与卡牌等比例。
    internal static Rect Picture(Rect bounds)
    {
        float w=bounds.width;
        float bottom=Ribbon[Style]-.046f;
        GUI.DrawTextureWithTexCoords(bounds,Face(Style),new Rect(0,1-bottom,1,bottom));
        float side=w*.737f;
        return new Rect(bounds.center.x-side/2,bounds.y+bounds.height*Center[Style]/bottom-side/2,side,side);
    }

    internal static void CaptionPlate(Rect bounds)
    {
        if(Event.current.type==EventType.Repaint)
            GUI.DrawTextureWithTexCoords(bounds,Face(Style),new Rect(0,1-Ribbon[Style]-.056f,1,.112f));
    }

    private const string DeskPreference="Craft.ArtisanWorkbench";
    private static int desk=-1;
    internal static bool Desk
    {
        get
        {
            if(desk<0) desk=PlayerPrefs.GetInt(DeskPreference,1);
            return desk==1;
        }
        private set
        {
            desk=value?1:0;
            PlayerPrefs.SetInt(DeskPreference,desk);
        }
    }

    private static Texture2D bench;
    private static GUIStyle legend,notice;
    private static readonly Color32 Ivory=new(255,236,188,255);
    internal static GUIStyle Legend=>legend??=PartySkin.Label(16,Ivory,true);
    internal static GUIStyle Notice=>notice??=PartySkin.Label(16,Ivory,true,true,true);

    // 分区线取自工作台原画的柱心和横梁。中间两栏依照实际控件宽度拼合，宽屏下依旧对齐。
    private static readonly float[] Columns={0,.017f,.130f,.733f,.981f,1};
    private static readonly float[] Rows={0,.045f,.138f,.774f,.943f,1};
    internal static void Workbench(Rect panel,Rect rail,Rect detail,Rect queue)
    {
        if(Event.current.type!=EventType.Repaint) return;
        if(!bench) bench=Resources.Load<Texture2D>("UI/ArtisanWorkbench");
        if(!bench)return;
        System.Span<float> x=stackalloc float[]{panel.x,rail.x-6,rail.xMax+12,detail.x-4,panel.xMax-17,panel.xMax};
        System.Span<float> y=stackalloc float[]{panel.y,rail.y,detail.y-3,queue.y-4,queue.yMax+4,panel.yMax};
        for(int j=0;j<Rows.Length-1;j++)
            for(int i=0;i<Columns.Length-1;i++)
                GUI.DrawTextureWithTexCoords(PartySkin.PixelBounds(Rect.MinMaxRect(x[i],y[j],x[i+1],y[j+1])),bench,
                    Rect.MinMaxRect(Columns[i],1-Rows[j+1],Columns[i+1],1-Rows[j]));
    }

    internal static void Chooser(Rect area,PartySkin skin)
    {
        GUI.Label(new Rect(area.x,area.y,area.width,24),"卡牌样式",skin.section);
        GUI.Label(new Rect(area.xMax-263,area.y,84,24),"工艺背景",skin.section);
        if(skin.Button(new Rect(area.xMax-180,area.y-3,86,29),"经典",!Desk)) Desk=false;
        if(skin.Button(new Rect(area.xMax-90,area.y-3,90,29),"工坊",Desk)) Desk=true;
        float step=(area.width+8)/Names.Length;
        for(int i=0;i<Names.Length;i++)
        {
            bool active=i==Style;
            var cell=new Rect(area.x+i*step,area.y+28,step-8,area.height-28);
            bool hover=GUI.enabled && cell.Contains(Event.current.mousePosition);
            PartySkin.Fill(cell,active?PartySkin.Gold:hover?PartySkin.Teal:PartySkin.Rule,6);
            PartySkin.Fill(PartySkin.Inset(cell,2),active?PartySkin.Teal:PartySkin.Wash,5);
            var art=new Rect(cell.x+4,cell.y+4,cell.width-8,cell.height-32);
            GUI.DrawTextureWithTexCoords(art,Face(i),new Rect(0,1-Ribbon[i]-.07f,1,Ribbon[i]+.07f));
            GUI.Label(new Rect(cell.x,cell.yMax-28,cell.width,27),Names[i],active?skin.onJade:skin.center);
            if(GUI.Button(cell,GUIContent.none,GUIStyle.none)) Style=i;
        }
    }
}
