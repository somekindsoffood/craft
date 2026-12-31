using UnityEngine;

internal sealed partial class PartySkin
{
    private const string ThemeKey="Craft.UiTheme";
    private readonly struct Palette
    {
        public readonly string name;
        public readonly Color paper, wash, accent, shadow, metal, glint, ink;
        public Palette(string name,int paper,int wash,int accent,int shadow,int metal,int glint,int ink)
        {
            this.name=name;
            this.paper=Rgb(paper); this.wash=Rgb(wash);
            this.accent=Rgb(accent); this.shadow=Rgb(shadow);
            this.metal=Rgb(metal); this.glint=Rgb(glint); this.ink=Rgb(ink);
        }
    }

    private static readonly Palette[] Palettes={
        new("炉火羊皮卷",0xfff7df,0xead1a2,0x985227,0x5a301f,0xb27c37,0xffdc8e,0x452412),
        new("森语庭院",0xf4fae9,0xb9d4be,0x227363,0x11443f,0x608777,0xe7e998,0x133b2e),
        new("霜银要塞",0xf4fbff,0xbcd2e8,0x34669b,0x182e55,0x718cad,0xb0eeff,0x172d48),
        new("绯龙王庭",0xfff2e4,0xe9bdb2,0xa53842,0x5a162b,0xc28b55,0xffdf9a,0x4c1e2a),
        new("星月高塔",0xfbf6ff,0xd3c5e9,0x694d9d,0x342560,0x8e74b5,0xf9d6a4,0x30234a)
    };
    private static int selectedTheme=-1;
    internal static int ThemeId=>Mathf.Max(0,selectedTheme);
    private static Palette Current=>Palettes[ThemeId];
    internal static Color Ink=>Current.ink;
    internal static Color Teal=>Color.Lerp(Current.accent,Current.shadow,.38f);
    internal static Color Gold=>Current.glint;
    internal static Color Rule=>Current.metal;
    internal static Color Paper=>Current.paper;
    internal static Color Wash=>Color.Lerp(Current.wash,Current.paper,.31f);
    internal static Color Dark=>Current.shadow;
    internal static Color Muted=>Color.Lerp(Ink,Current.wash,.13f);
    private readonly Texture2D panoramas=Resources.Load<Texture2D>("UI/RealmPanoramas");
    private int appliedTheme=-1;
    private readonly Texture2D plaques=Resources.Load<Texture2D>("UI/RealmButtons");
    private static readonly int[] ButtonRows={125,332,546,757,975};
    private static readonly int[] ButtonEnds={295,514,719,933,1134};

    // 按钮原图按常用的 40 逻辑像素高度取样，供 IMGUI 原生按钮分段绘制。
    private void ButtonArt(GUIStyle style,bool primary)
    {
        if(!plaques) return;
        int row=ThemeId;
        const int width=155;
        int top=ButtonRows[row]/4, bottom=ButtonEnds[row]/4;
        int start=primary ? 1 : 157;
        var pixels=plaques.GetPixels(start,(plaques.height>>2)-bottom,width,bottom-top,2);
        Texture2D Upload(Texture2D texture)
        {
            if(texture.width!=width)
            {
                texture=new Texture2D(width,bottom-top,TextureFormat.RGBA32,true)
                    {name="Realm button",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
                generated.Add(texture);
            }
            else if(texture.height!=bottom-top) texture.Reinitialize(width,bottom-top);
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }
        style.normal.background=style.focused.background=Upload(style.normal.background);
        for(int i=0;i<pixels.Length;i++)
        {
            Color a=pixels[i];
            pixels[i]=Color.Lerp(a,new Color(1,.92f,.72f,a.a),primary?.18f:.32f);
        }
        style.hover.background=Upload(style.hover.background);
        style.hover.textColor=primary?Cream:Ink;
        style.border=new RectOffset(35,35,0,0);
        style.active.background=style.hover.background;
        style.active.textColor=style.hover.textColor;
    }

    // 直接绘制的按钮和页签沿用高分辨率图集。两侧按高度等比缩放，中间单独铺开。
    private void DrawPlaque(Rect r,bool primary,bool over)
    {
        var sheet=plaques;
        if(!sheet) { Paint(r,over?hover:primary?jade:pale); return; }
        float y=ButtonRows[ThemeId], h=ButtonEnds[ThemeId]-y;
        float edge=Mathf.Min(r.width*.32f,r.height*148/h);
        float start=primary?2:630;
        var old=GUI.color;
        if(over) GUI.color*=new Color(1.19f,1.14f,1.08f,1f);
        void Part(float x,float w,float u,float width)
        {
            GUI.DrawTextureWithTexCoords(new Rect(x,r.y,w,r.height),
                sheet,new Rect((start+u)/sheet.width,1-(y+h)/sheet.height,width/sheet.width,h/sheet.height));
        }
        // IMGUI 会把每一块的起点和宽度各自取整。中段向两端各多铺两个屏幕像素，
        // 延伸对应的纹理坐标，再盖上端头，避免非整数缩放下透出背景。
        float middle=r.width-2*edge;
        float bleed=Mathf.Min(edge*.2f,2f/Mathf.Max(.01f,GUI.matrix.m00));
        float extra=326*bleed/middle;
        Part(r.x+edge-bleed,middle+2*bleed,148-extra,326+2*extra);
        Part(r.x,edge,0,148);
        Part(r.xMax-edge,edge,474,148);
        GUI.color=old;
    }

    internal static void SelectTheme(int index)
    {
        selectedTheme=Mathf.Clamp(index,0,Palettes.Length-1);
        PlayerPrefs.SetInt(ThemeKey,selectedTheme);
        PlayerPrefs.Save();
    }

    private enum Surface { Primary, Light, Disabled, Hot, Panel, Inset, Selected }

    private GUIStyle Frame() => new GUIStyle {
        normal={background=NewFrameTexture()}, border=new RectOffset(12,12,12,12)
    };

    private Texture2D NewFrameTexture()
    {
        var t=new Texture2D(64,64,TextureFormat.RGBA32,false)
            {wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,name="Craft UI frame"};
        generated.Add(t);
        return t;
    }

    // 原位更新九宫格，让已缓存的按钮和其它页面的样式副本一起换肤。
    private static void PaintFrame(GUIStyle style,Surface surface)
    {
        var p=Current;
        int theme=ThemeId;
        bool primary=surface==Surface.Primary;
        // 各级面板共用主题边框，内嵌区只改变底色。
        bool panel=surface==Surface.Panel || surface==Surface.Inset;
        bool light=surface==Surface.Light;
        bool disabled=surface==Surface.Disabled;
        bool selected=surface==Surface.Selected;
        Color top=p.paper,bottom=Color.Lerp(p.wash,p.paper,.46f);
        if(primary){top=Color.Lerp(p.accent,p.paper,.12f);bottom=p.shadow;}
        if(disabled){top=Color.Lerp(p.paper,Color.gray,.13f);bottom=Color.Lerp(p.wash,Color.gray,.23f);}
        if(selected){top=Color.Lerp(p.glint,Color.white,.42f);bottom=p.glint;}
        if(surface==Surface.Inset){top=p.wash;bottom=p.paper;}
        if(surface==Surface.Hot){top=Color.white;bottom=Color.Lerp(p.glint,p.paper,.36f);}
        Color edge=primary||panel?p.shadow:Color.Lerp(p.metal,p.wash,disabled?.58f:.04f);
        Color shine=primary||panel?p.glint:Color.Lerp(Color.white,p.paper,.4f);
        var pixels=new Color32[64*64];
        for(int j=0;j<64;j++)
        for(int i=0;i<64;i++)
        {
            float x=Mathf.Min(63-i,i)+.5f, y=Mathf.Min(63-j,j)+.5f, v=(j+.5f)/64;
            float d=Mathf.Min(x,y);
            float u=x-11,w=y-11;
            // 斜切铜角、对角叶片、霜晶折边、王庭内凹角、星月圆角。
            switch(theme)
            {
                case 0: d=Mathf.Min(d,(x+y-(panel?10:5))*.7071f);break;
                case 1:
                    if((i<32)==(j<32) && u<0 && w<0) d=11-Mathf.Sqrt(u*u+w*w);
                    else d=Mathf.Min(d,(x+y-2)*.7071f);
                    break;
                case 2: d=Mathf.Min(d,(x+y-(primary||panel?11:7))*.7071f);break;
                case 3: d=Mathf.Min(d,Mathf.Sqrt(x*x+y*y)-(panel?9:4));break;
                default: if(u<0 && w<0) d=11-Mathf.Sqrt(u*u+w*w);break;
            }
            if(d<-.5f) continue;
            Color fill=Color.Lerp(bottom,top,v);
            if(theme==2 && v>.52f) fill=Color.Lerp(fill,Color.white,.075f);
            if(theme==4) fill=Color.Lerp(fill,p.glint,.06f*Mathf.Sin(v*Mathf.PI));
            if(d<1) fill=edge;
            else if(d<2) fill=shine;
            else if(panel && d<3.3f) fill=p.metal;
            else if((panel||primary) && d<4 && theme==3) fill=shine;
            else if(primary||panel||light)
            {
                float a=Mathf.Abs(x-8),b=Mathf.Abs(y-8);
                bool ornament=theme switch{
                    0=>a+b<1.6f, 1=>Mathf.Abs(x-y)<1.2f && x>5 && x<10,
                    2=>x+y<14 && x+y>12, 3=>x*x+y*y<126 && x*x+y*y>99,
                    _=>a+b<2.2f || Mathf.Max(a,b)<3.1f && Mathf.Min(a,b)<.6f
                };
                if(ornament && (!light || theme==3)) fill=primary?p.glint:p.metal;
            }
            fill.a=Mathf.Clamp01(d+.5f);
            pixels[j*64+i]=fill;
        }
        style.normal.background.SetPixels32(pixels);
        style.normal.background.Apply(false,false);
    }

    internal bool RefreshTheme()
    {
        if(appliedTheme==ThemeId) return false;
        appliedTheme=ThemeId;
        PaintFrame(jade,Surface.Primary);
        PaintFrame(pale,Surface.Light);
        PaintFrame(plate,Surface.Panel);
        PaintFrame(well,Surface.Inset);
        PaintFrame(focus,Surface.Selected);
        PaintFrame(muted,Surface.Disabled);
        PaintFrame(hover,Surface.Hot);
        foreach(var s in new[]{section,heading,strong,learnedLabel}) Tint(s,Teal);
        foreach(var s in new[]{body,center,caption,itemName,control,search,notes,listText}) Tint(s,Ink);
        Tint(small,Muted); Tint(hint,Muted); Tint(dim,Muted); Tint(bright,Gold);
        Tint(iconValue,Color.Lerp(Gold,Cream,.82f));
        Tint(iconOutline,Color.Lerp(Dark,Color.black,.34f));
        Tint(menuCaption,Ink);
        action.active.textColor=Ink;
        ButtonArt(action,true);
        ButtonArt(control,false);
        return true;
    }

    internal static void Tint(GUIStyle s,Color color)
    {
        s.normal.textColor=s.hover.textColor=s.focused.textColor=s.active.textColor=color;
    }

    // 大厅和工艺页使用同一套图文按钮，图标按各自图集绘制。
    internal const float TabWidth = 180, TabHeight = 76, TabStep = TabWidth + 8;
    internal static float TabSpan(int count) => count * TabStep - (TabStep - TabWidth);
    internal static Rect TabCell(float x, float y, int index) => new(x + index * TabStep, y, TabWidth, TabHeight);
    private readonly GUIStyle menuCaption = Label(16, Cream, true, true);
    private readonly GUIStyle menuCurrent = Label(16, Cream, true, true);
    internal readonly GUIStyle iconValue = new(Label(16, Cream, true)) { alignment = TextAnchor.MiddleRight };
    internal readonly GUIStyle iconOutline = new(Label(16, Cream, true)) { alignment = TextAnchor.MiddleRight };

    internal bool IconTab(Rect cell, string label, bool current, out Rect icon)
    {
        icon = new Rect(cell.x + 16, cell.center.y - 30, 60, 60);
        bool over = GUI.enabled && cell.Contains(Event.current.mousePosition);
        bool pressed = GUI.Button(cell, GUIContent.none, GUIStyle.none);
        if (Event.current.type == EventType.Repaint)
        {
            var plateRect = new Rect(cell.x, cell.y + 3, cell.width, cell.height - 6);
            DrawPlaque(plateRect,current,over);
            GUI.Label(new Rect(cell.x + 77, cell.y, cell.width - 96, cell.height),
                label, current ? menuCurrent : menuCaption);
        }
        return pressed && !current;
    }

    internal void ChoiceFrame(Rect r, bool current, bool over)
    {
        if (current) Banner(r);
        else Tile(r, false, over);
    }

    internal void Panorama(Rect rect,float opacity=1,int index=-1,bool crop=false,bool trimHeight=false)
    {
        if(!panoramas || Event.current.type!=EventType.Repaint || rect.width<=0 || rect.height<=0) return;
        index=index<0?ThemeId:index;
        // 每行之间留 4px 安全距离，避免相邻主题的颜色渗入。
        var uv=new Rect(0,(4-index)*.2f+.004f,1,.192f);
        if(trimHeight) uv=CoverUV(rect,panoramas,uv);
        if(crop)
        {
            uv.width=Mathf.Min(1,rect.width/rect.height*.128f);
            uv.x=(1-uv.width)*.88f;
        }
        Color before=GUI.color;
        GUI.color*=new Color(1,1,1,opacity);
        GUI.DrawTextureWithTexCoords(rect,panoramas,uv);
        GUI.color=before;
    }

    internal bool SettingSwitch(Rect area,bool value,string label)
    {
        GUI.Label(area,label,body);
        var track=new Rect(area.xMax-56,area.center.y-12,56,24);
        Fill(track,value?Teal:Muted,12);
        var knob=new Rect(value?track.xMax-21:track.x+3,track.y+3,18,18);
        Fill(knob,value?Gold:Paper,9);
        return GUI.Button(area,GUIContent.none,GUIStyle.none) ? !value : value;
    }

    internal void ThemeChooser(Rect area)
    {
        GUI.Label(new Rect(area.x,area.y,area.width,24),"界面风格",section);
        float step=(area.width+5)/Palettes.Length;
        for(int i=0;i<Palettes.Length;i++)
        {
            var p=Palettes[i];
            var tile=new Rect(area.x+step*i,area.y+28,step-5,area.height-30);
            bool current=i==ThemeId;
            Fill(tile,current?Ink:tile.Contains(Event.current.mousePosition)?p.metal:p.wash,5);
            Fill(Inset(tile,2),current?p.accent:p.paper,4);
            Panorama(new Rect(tile.x+3,tile.y+3,tile.width-6,tile.height-27),1,i,true);
            GUI.Label(new Rect(tile.x,tile.yMax-24,tile.width,23),p.name,current?onJade:caption);
            if(GUI.Button(tile,GUIContent.none,GUIStyle.none) && !current) SelectTheme(i);
        }
    }
}
