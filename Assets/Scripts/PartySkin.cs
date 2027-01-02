using System.Collections.Generic;
using UnityEngine;

// 游戏内信息页、工具栏与弹窗共用的九宫格底板和文字样式。
internal sealed partial class PartySkin
{
    internal static readonly Color Cream = new Color32(255, 249, 223, 255);

    readonly List<Texture2D> generated = new();
    readonly Texture2D skills = Resources.Load<Texture2D>("UI/Party/Skills");
    readonly Texture2D scenery = Resources.Load<Texture2D>("UI/Party/Citadel");
    internal enum Scene { Citadel, Inventory, Missions, Blueprints, Reports, Library, Technology }
    readonly Texture2D relics = Resources.Load<Texture2D>("UI/Party/Relics");
    readonly Texture2D scenes = Resources.Load<Texture2D>("UI/Party/PageScenes");
    // 横幅图集中每个场景的上下边界，保留行间采样余量。
    static readonly int[] sceneY = { 0, 139, 281, 401, 533, 663, 793 };
    readonly Texture2D crest = Resources.Load<Texture2D>("UI/Party/Crest");
    readonly Texture2D bagCrest = Resources.Load<Texture2D>("UI/MainMenu/Icons/items");
    readonly Texture2D technologyCrest = Resources.Load<Texture2D>("UI/MainMenu/Icons/technology");
    internal readonly GUIStyle level, learnedLabel, inactiveLabel;
    readonly Texture2D light;
    readonly Texture2D artisan = Resources.Load<Texture2D>("UI/Party/Artisan");
    readonly Dictionary<Texture2D, RenderTexture> greyIcons = new();
    readonly Dictionary<Texture2D, RenderTexture> navigationIcons = new();
    readonly Texture2D talentSheet = Resources.Load<Texture2D>("UI/ArtisanTalents");
    readonly Texture2D mastery = Resources.Load<Texture2D>("UI/Party/ArtisanMastery");
    readonly Texture2D processingIcons = Resources.Load<Texture2D>("UI/Party/ArtisanProcessing");
    readonly Texture2D bonusIcons = Resources.Load<Texture2D>("UI/Party/ArtisanBonus");
    readonly Texture2D workshopTalents = Resources.Load<Texture2D>("UI/WorkshopTalents");
    readonly Texture2D capacityRanks = Resources.Load<Texture2D>("UI/AtelierCapacity");
    readonly Texture2D enterpriseRanks = Resources.Load<Texture2D>("UI/AtelierEnterprise");
    readonly Texture2D expertiseRanks = Resources.Load<Texture2D>("UI/AtelierExpertise");
    readonly Texture2D ingenuityRanks = Resources.Load<Texture2D>("UI/AtelierIngenuity");
    readonly Material greyMaterial = new(Resources.Load<Shader>("UI/Party/Unlearned"));
    readonly Material navigationMaterial = new(Resources.Load<Shader>("UI/Party/NavigationLight"));
    readonly Texture2D shade, field, medallion;
    readonly GUIStyle jade, pale, muted, hover, plate, well, focus;
    internal readonly GUIStyle title, section, subtitle, heading, body, hint, center, small, bright, strong, onJade, onGold, caption, dim;

    internal readonly GUIStyle action, control, status, notes, listText, search;

    public PartySkin()
    {
        if(selectedTheme<0) selectedTheme=Mathf.Clamp(PlayerPrefs.GetInt(ThemeKey,0),0,Palettes.Length-1);
        title = Label(29, Cream, true);
        section = Label(16, Teal, true);
        subtitle = Label(15, Cream, true);
        heading = Label(19, Teal, true);
        body = Label(14, Ink, true, false, true);
        hint = Label(13, Muted, true, false, true);
        center = Label(14, Ink, true, true);
        small = Label(12, Muted, true, true);
        bright = Label(13, Gold, true, true);
        strong = Label(16, Teal, true, true);
        onJade = Label(15, Cream, true, true);
        onGold = Label(14, new Color32(92, 54, 15, 255), true, true);
        caption = Label(13, Ink, true, true);
        level = Label(11, Cream, true, true);
        learnedLabel = Label(14, Teal, true, true);
        inactiveLabel = Label(13, new Color32(103, 100, 92, 255), false, true);
        light = Texture(96, 96, (u, v) =>
        {
            float d = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
            return new Color(1f, 0.74f, 0.22f, 0.65f * (1f - Mathf.SmoothStep(0, 1, d)));
        });
        dim = Label(13, new Color32(99, 100, 92, 255), false, true);

        jade=Frame(); pale=Frame(); muted=Frame(); hover=Frame();
        plate=Frame(); well=Frame(); focus=Frame();
        search = Label(14, Ink);
        search.focused.textColor = Ink;
        action = ButtonStyle(true, 14);
        control = ButtonStyle(false, 13);
        status = Label(14, Cream, true);
        notes = Label(13, Ink, true, false, true);
        listText = Label(14, Ink, true, false, true);
        listText.padding = new RectOffset(12, 8, 0, 0);
        RefreshTheme();
        shade = Texture(128, 1, (u, v) => new Color(1, 1, 1,
            0.96f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.52f, u)))));
        field = Texture(128, 128, (u, v) =>
        {
            float pattern = Mathf.Abs(Mathf.Repeat((u + v) * 3f, 1) - 0.5f);
            float cross = Mathf.Abs(Mathf.Repeat((u - v) * 3f, 1) - 0.5f);
            return Color.Lerp(new Color(.51f,.51f,.51f), Color.white, 0.68f * v +
                (Mathf.Min(pattern, cross) < 0.025f ? 0.09f : 0f));
        });
        medallion = Texture(256, 256, (u, v) =>
        {
            float x = u - 0.5f, y = v - 0.5f, d = Mathf.Sqrt(x*x + y*y) * 2f;
            if (d > 0.995f) return Color.clear;
            if (d > 0.975f || (d > 0.90f && d < 0.92f)) return Rgb(0x906439);
            if (d > 0.92f) return Color.Lerp(Rgb(0xd99d4c), Cream, v);
            float ray = Mathf.Cos(24f * Mathf.Atan2(y, x)) > 0f ? 0.09f : 0f;
            return Color.Lerp(Rgb(0x318083), Rgb(0xfff2bc), 1f - d * 0.86f + ray);
        });
    }

    static Color Rgb(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

    internal static GUIStyle Label(int size, Color color, bool bold = false, bool centered = false, bool wrap = false)
    {
        var style = new GUIStyle(GUI.skin.label)
        {
            fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
            alignment = centered ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft,
            wordWrap = wrap, clipping = TextClipping.Clip, padding = new RectOffset(),
            normal = { textColor = color }, hover = { textColor = color }, active = { textColor = color }
        };
        return style;
    }

    private static Texture2D requirementBadge;
    private const float SelectionSide=50;

    // 物品选择只传入图像区域，不包含名称、价格或外层卡片。
    internal static void SelectionMark(Rect art) => DrawCheck(art.center,SelectionSide);

    internal static void CheckMark(Rect icon) =>
        DrawCheck(icon.center,Mathf.Clamp(Mathf.Min(icon.width,icon.height)*.56f,18,SelectionSide));

    private static void DrawCheck(Vector2 center,float side)
    {
        if(Event.current.type!=EventType.Repaint) return;
        if(!requirementBadge) requirementBadge=MakeRequirementBadge();
        GUI.DrawTexture(Around(center,side),requirementBadge);
    }

    // 交易勾选和委托达标共用透明勾，浅色纸张和深色物品上都保留清晰轮廓。
    private static Texture2D MakeRequirementBadge()
    {
        const int size=64;
        var icon=new Texture2D(size,size,TextureFormat.RGBA32,true) {
            name="Requirement met",hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp
        };
        float Stroke(Vector2 p,Vector2 a,Vector2 b)
        {
            Vector2 v=b-a;
            return Vector2.Distance(p,a+v*Mathf.Clamp01(Vector2.Dot(p-a,v)/v.sqrMagnitude));
        }
        var joint=new Vector2(25,16);
        for(int y=0;y<size;y++) for(int x=0;x<size;x++)
        {
            Vector2 p=new(x+.5f,y+.5f);
            float stroke=Mathf.Min(Stroke(p,new Vector2(10,32),joint),Stroke(p,joint,new Vector2(54,50)));
            Color color=Color.Lerp(new Color32(18,183,66,255),new Color32(140,255,89,255),y/60f);
            color=Color.Lerp(color,new Color32(225,255,174,255),stroke-4.6f);
            color=Color.Lerp(color,new Color32(12,72,32,255),stroke-6.2f);
            color.a=Mathf.Clamp01(9.4f-stroke);
            icon.SetPixel(x,y,color);
        }
        icon.Apply(true,true);
        return icon;
    }

    private readonly GUIStyle itemName = Label(14, Ink, true, true);
    private readonly GUIContent itemNameContent = new();

    internal void ItemCaption(Rect cell, string name, bool onShelf = false)
    {
        if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(name)) return;
        var line = new Rect(cell.x + 4, cell.yMax - InventorySystem.SlotGrid.CaptionHeight + 1, cell.width - 8,
            InventorySystem.SlotGrid.CaptionHeight - 2);
        var content = itemNameContent;
        content.text = name;
        itemName.fontSize = 14;
        while (itemName.fontSize > 11 && itemName.CalcSize(content).x > line.width) itemName.fontSize--;
        for (int n = name.Length - 1; n > 0 && itemName.CalcSize(content).x > line.width; n--)
            content.text = name.Substring(0, n) + "…";
        if (onShelf)
        {
            line.y -= 3;
            Tint(itemName, Color.black);
            GUI.Label(new Rect(line.position + Vector2.down, line.size), content, itemName);
            line.y--;
        }
        Tint(itemName, onShelf ? Cream : Ink);
        GUI.Label(line, content, itemName);
    }

    private GUIStyle outlinedNumber;

    // 工艺材料、仓库、交易区和委托统一使用描边数字。按实际字宽定位，长堆叠也能完整显示。
    internal float NumberWidth(string text,float size)
    {
        outlinedNumber??=Label(16,Cream,true,true);
        outlinedNumber.fontSize=Mathf.Max(10,Mathf.RoundToInt(size*.69f));
        return Mathf.Ceil(outlinedNumber.CalcSize(new GUIContent(text)).x);
    }

    internal void OutlinedValue(Vector2 center,float size,string text,Color ink)
    {
        if(Event.current.type!=EventType.Repaint) return;
        float w=NumberWidth(text,size)+6;
        var rect=new Rect(center.x-w/2,center.y-size/2-2,w,size+4);
        float stroke=Mathf.Min(1.65f,size*.085f);
        Tint(outlinedNumber,Ink);
        for(int i=0;i<8;i++)
        {
            float a=i*Mathf.PI*.25f;
            GUI.Label(new Rect(rect.position+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*stroke,rect.size),text,outlinedNumber);
        }
        Tint(outlinedNumber,ink);
        GUI.Label(rect,text,outlinedNumber);
    }

    internal void StackCount(Rect rect,string text)
    {
        if(Event.current.type!=EventType.Repaint) return;
        float size=Mathf.Min(24.44f,rect.width*.56f);
        float width=NumberWidth(text,size);
        if(width>rect.width-8)
        {
            size=Mathf.Max(14,size*(rect.width-8)/width);
            width=NumberWidth(text,size);
        }
        var badge = ItemBadge(rect);
        var center = badge.center;
        // 超过角标宽度的数量向左延展，右端仍保留边距。
        center.x = Mathf.Max(rect.center.x, Mathf.Min(center.x, badge.xMax - width * .5f));
        OutlinedValue(center,size,text,new Color32(255,247,203,255));
    }

    Texture2D diamondMask;
    internal Texture2D DiamondMask => diamondMask ??= Texture(64, 64, (u, v) =>
        new Color(1, 1, 1, Mathf.Clamp01(.5f + 64 * (.5f - Mathf.Abs(u - .5f) - Mathf.Abs(v - .5f)))), true);

    Texture2D Texture(int w, int h, System.Func<float, float, Color> sample, bool mipmaps = false)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, mipmaps)
            { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Party UI" };
        var pixels = new Color32[w*h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                pixels[y*w+x] = sample((x + 0.5f) / w, (y + 0.5f) / h);
        t.SetPixels32(pixels);
        t.Apply(mipmaps, true);
        generated.Add(t);
        return t;
    }

    GUIStyle ButtonStyle(bool primary, int font)
    {
        var style = new GUIStyle(primary ? jade : pale)
        {
            fontSize = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(5, 5, 1, 1), clipping = TextClipping.Clip, wordWrap = true
        };
        style.normal.textColor = primary ? Cream : Ink;
        style.hover.background = hover.normal.background;
        style.hover.textColor = Ink;
        style.active.background = focus.normal.background;
        style.active.textColor = Ink;
        style.focused.background = style.normal.background;
        style.focused.textColor = style.normal.textColor;
        return style;
    }

    public void Dispose()
    {
        foreach (var t in generated) Object.Destroy(t);
        generated.Clear();
        foreach (var rt in greyIcons.Values) Object.Destroy(rt);
        greyIcons.Clear();
        Object.Destroy(greyMaterial);
        foreach (var rt in navigationIcons.Values) Object.Destroy(rt);
        navigationIcons.Clear();
        Object.Destroy(navigationMaterial);
    }

    internal static Rect Inset(Rect r, float gap) =>
        new Rect(r.x + gap, r.y + gap, r.width - gap * 2f, r.height - gap * 2f);

    internal static void Fill(Rect r, Color tint, float radius = 0f)
    {
        if (Event.current.type == EventType.Repaint && r.width > 0 && r.height > 0)
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, tint, 0f, radius);
    }

    static void Paint(Rect rect, GUIStyle frame)
    {
        if (Event.current.type == EventType.Repaint)
            frame.Draw(rect, GUIContent.none, false, false, false, false);
    }

    internal static Rect HoverBounds(float width, float height)
    {
        var p = Event.current.mousePosition;
        const int margin = 9, gap = 17;
        float x = p.x + gap, y = p.y + gap;
        if (x + width > GameUi.Width - margin) x = p.x - width - gap;
        if (y + height > GameUi.Height - margin) y = p.y - height - gap;
        return new Rect(Mathf.Round(Mathf.Clamp(x,margin,GameUi.Width-width-margin)),
            Mathf.Round(Mathf.Clamp(y,margin,GameUi.Height-height-margin)),width,height);
    }

    internal void HoverPaper(Rect r, bool heading = false)
    {
        var shadow = Dark;
        shadow.a = .26f;
        Fill(new Rect(r.x+2,r.y+4,r.width+2,r.height+2), shadow, 8);
        Paint(r, plate);
        if (heading)
        {
            Banner(new Rect(r.x+3,r.y+3,r.width-6,30));
            Fill(new Rect(r.x+10,r.y+33,r.width-20,1), Rule);
        }
        else
        {
            Fill(new Rect(r.x+8,r.y+9,3,r.height-18), Teal, 1.5f);
            Fill(new Rect(r.x+7,r.center.y-3,5,6), Gold, 2);
        }
    }

    internal void Panel(Rect rect, bool inset = false)
    {
        if (!inset) Fill(new Rect(rect.x + 1, rect.y + 3, rect.width, rect.height),
            new Color32(36, 49, 46, 90), 8);
        Paint(rect, inset ? well : plate);
    }

    private Texture2D merchantStore;
    // 同一张全景横跨交易双方。保留纸张底色，避免画面抢过物品与价格。
    internal void StockPainting(Rect bounds,float opacity=.47f,float header=0,float footer=0,int side=0)
    {
        if(Event.current.type!=EventType.Repaint) return;
        merchantStore ??= Resources.Load<Texture2D>("UI/MerchantStore");
        if(!merchantStore) return;
        var area=Inset(bounds,5);
        var old=GUI.color;
        GUI.color*=new Color(1,1,1,opacity);
        if(side==0) GUI.DrawTexture(area,merchantStore,ScaleMode.StretchToFill);
        else
        {
            float span=Mathf.Min(1,area.width/area.height/2f);
            float w=.68f*span,h=Mathf.Min(1,w*2*area.height/area.width);
            GUI.DrawTextureWithTexCoords(area,merchantStore,new Rect(side<0 ? 0 : 1-w,0,w,h));
        }
        GUI.color=old;
        Color veil=Paper;
        veil.a=.59f;
        if(header>0) Fill(new Rect(area.x,area.y,area.width,header),veil);
        if(footer>0) Fill(new Rect(area.x,area.yMax-footer,area.width,footer),veil);
    }

    internal static void StockFilterStrip(Rect rect)
    {
        var paper=Paper;
        paper.a=.81f;
        Fill(rect,paper,4);
        var line=Rule;
        line.a=.49f;
        Fill(new Rect(rect.x+3,rect.yMax-1,rect.width-6,1),line);
    }

    internal void StockFrame(Rect rect,bool inset=false)
    {
        var old=GUI.color;
        GUI.color*=new Color(1,1,1,inset ? .29f : .39f);
        Paint(rect,inset ? well : plate);
        GUI.color=old;
    }

    internal void EmptyStockSlot(Rect rect,bool hovered=false)
    {
        if(Event.current.type!=EventType.Repaint) return;
        if(hovered) { Tile(rect,false,true); return; }
        var old=GUI.color;
        GUI.color*=new Color(1,1,1,.36f);
        Paint(rect,pale);
        GUI.color=old;
    }

    internal void Tile(Rect rect, bool selected, bool hovered, bool enabled = true) =>
        Paint(rect, selected ? focus : !enabled ? muted : hovered ? hover : pale);

    internal void Banner(Rect rect) => Paint(rect, jade);

    internal bool Button(Rect rect, string label, bool primary = false, bool gold = false)
    {
        if (MenuFeedback) return MenuButton(rect,label,primary ? action : control,gold);
        return GamePlaceholder.WorkshopChoice(rect,label,primary || gold);
    }

    private Texture2D masteryFrame,masteryJade,masteryGold;

    // 铜托与两端的菱形铆钉保持比例。玻璃只裁切可见长度，刻度和高光不随进度伸缩。
    internal void MasteryBar(Rect bounds,float fraction)
    {
        if(Event.current.type!=EventType.Repaint) return;
        masteryFrame??=Texture(640,64,(u,v)=>
        {
            float x=Mathf.Min(u,1-u)*160,y=(v-.5f)*16;
            float edge=Mathf.Abs(y),diamond=Mathf.Abs(x-6)+edge*.84f;
            if(diamond<6)
            {
                if(diamond>5.1f) return Rgb(0x4f2415);
                if(diamond>3.2f) return y>0 ? Rgb(0xffdd85) : Rgb(0xb46526);
                if(diamond>2.3f) return Rgb(0x663414);
                return Color.Lerp(Rgb(0x8e481c),Rgb(0xffedac),v);
            }
            if(x<6 || edge>6.6f) return Color.clear;
            if(edge>5.7f) return Rgb(0x502919);
            if(edge>4.1f)
            {
                // 仅在铜边上刻出四等分的浅槽，不切断玻璃色带。
                float mark=Mathf.Abs(x-46);
                if(Mathf.Min(mark,80-x)<.7f) return Rgb(0x87502b);
                float shine=.5f+.5f*Mathf.Cos(u*31);
                return Color.Lerp(Rgb(0xab6229),Rgb(0xffe7a0),y>0?.63f+.37f*shine:.12f+.48f*shine);
            }
            return Color.Lerp(Rgb(0x563628),Rgb(0x22141b),v);
        },true);
        float cap=Mathf.Min(bounds.height*.75f,bounds.width*.25f);
        void Section(float x,float w,float u,float span) =>
            GUI.DrawTextureWithTexCoords(PixelBounds(new Rect(x,bounds.y,w,bounds.height)),
                masteryFrame,new Rect(u,0,span,1));
        Section(bounds.x,cap,0,.075f);
        Section(bounds.x+cap,bounds.width-2*cap,.075f,.85f);
        Section(bounds.xMax-cap,cap,.925f,.075f);
        if(fraction<=0) return;
        var glass=fraction>=1 ? (masteryGold??=MasteryGlass(true)) : (masteryJade??=MasteryGlass(false));
        float length=bounds.width-2*cap;
        var fill=new Rect(bounds.x+cap,bounds.y+bounds.height*.285f,length*fraction,bounds.height*.43f);
        GUI.DrawTextureWithTexCoords(fill,glass,new Rect(0,0,fraction,1));
    }

    private Texture2D MasteryGlass(bool full)
    {
        Color shadow=Rgb(full?0xab4b0e:0x075443),light=Rgb(full?0xffcf39:0x42deaa);
        Color glint=Rgb(full?0xfff7be:0xc5ffe2);
        return Texture(544,32,(u,v)=>
        {
            float bevel=1-Mathf.Abs(2*v-1);
            float gloss=Mathf.Clamp01(1-Mathf.Abs(v-.77f)*6);
            var color=Color.Lerp(shadow,light,.23f+.76f*bevel);
            return Color.Lerp(color,glint,gloss*.84f+.07f*Mathf.Cos(29*u+2*v));
        },true);
    }

    internal static void Meter(Rect rect, float current, float max, Color color)
    {
        float radius = rect.height / 2;
        Fill(rect, new Color32(202, 182, 144, 255), radius);
        rect.width *= Mathf.Clamp01(current / (float)Mathf.Max(1, max));
        Fill(rect, color, radius);
    }

    // 图集从左上角开始按行排列，UV 从左下角起算。
    internal enum Emblem
    {
        Swords, Shield, Healing, Orb,
        Speed, Bow, Fire, Book,
        Banner, Aim, Armor, Ice,
        Forge, Gem, Harvest, Build
    }

    // 未学技能按源图缓存灰度缩略图，透明边缘保留，不改动装备与物品原图。
    RenderTexture Unlearned(Texture2D source)
    {
        if (source == ingenuityRanks) return FilterIcon(source, greyIcons, greyMaterial, 384, 128);
        if (source == enterpriseRanks || source == capacityRanks || source == expertiseRanks)
            return FilterIcon(source, greyIcons, greyMaterial, 512, source == enterpriseRanks ? 768 : 512);
        int height = source == workshopTalents || source == talentSheet ? 256 : source == processingIcons || source == bonusIcons ? 640 :
            source == artisan || source == mastery ? 512 : 112;
        int width = source == workshopTalents ? 512 : source == talentSheet ? 384 : source == processingIcons ? 896 : height;
        return FilterIcon(source, greyIcons, greyMaterial, width, height);
    }

    internal Texture NavigationSymbol(Texture2D source) =>
        FilterIcon(source, navigationIcons, navigationMaterial, 128, 128);

    static RenderTexture FilterIcon(Texture2D source, Dictionary<Texture2D, RenderTexture> cache,
        Material material, int width, int height)
    {
        if (!cache.TryGetValue(source, out var rt))
        {
            rt = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
                { name = material.name + " " + source.name, wrapMode = TextureWrapMode.Clamp };
            cache.Add(source, rt);
        }
        if (!rt.IsCreated())
        {
            var previous = RenderTexture.active;
            try { Graphics.Blit(source, rt, material); }
            finally { RenderTexture.active = previous; }
        }
        return rt;
    }

    internal void SkillAlert(Rect rect) =>
        DrawCutout(rect, talentSheet, new RectInt(1186, 538, 186, 449));

    internal void TalentIcon(Rect rect, int index, bool learned)
    {
        var uv = new Rect(index % 3 / 3f, .5f - index / 3 * .5f, 1f / 3, .5f);
        DrawSkillTexture(rect, talentSheet, uv, learned);
    }

    internal void ProductionIcon(Rect rect, Texture2D image, int atlasIndex, bool learned)
    {
        if (Event.current.type != EventType.Repaint) return;
        Rect uv = new Rect(0, 0, 1, 1);
        if (atlasIndex >= 0)
        {
            // 0–15 为建造和采集图集，16–31 为四条高阶工艺。
            image = atlasIndex < 16 ? artisan : mastery;
            atlasIndex %= 16;
            uv = new Rect(atlasIndex % 4 * .25f, .75f - atlasIndex / 4 * .25f, .25f, .25f);
        }
        DrawSkillTexture(rect, image, uv, learned);
    }

    // 1484×1060 图集中，量规和雕刻笔两行相对标准网格略有偏移。
    static readonly int[] processingTop = { 5, 220, 432, 652, 852 };
    static readonly int[] processingBottom = { 217, 430, 645, 849, 1059 };
    static readonly int[,] processingColumns =
    {
        { 5, 218, 441, 650, 855, 1069, 1280, 1484 },
        { 5, 213, 423, 634, 845, 1056, 1266, 1484 },
        { 0, 203, 427, 631, 844, 1051, 1265, 1484 },
        { 2, 211, 421, 630, 844, 1056, 1260, 1480 },
        { 0, 207, 418, 625, 837, 1048, 1257, 1482 }
    };

    // 图集各行的透明间隔不完全等宽。
    static readonly int[] bonusX = { 9, 255, 495, 740, 981, 1252 };
    static readonly int[] bonusY = { 5, 257, 491, 737, 969, 1250 };
    // 每格留少量透明边距，避免缩小后采到相邻技能的光效。
    private static Rect TalentCell(int col, int row, int rows = 4) =>
        new((col+.012f)/4, 1-(row+.988f)/rows, .976f/4, .976f/rows);

    internal void IngenuityIcon(Rect rect, int level)
    {
        // 三张面具之间的透明间距不等，按原图实际边界取样。
        var uv = level switch
        {
            >= 3 => new Rect(1430f/2172,0,742f/2172,1),
            2 => new Rect(692f/2172,0,738f/2172,1),
            _ => new Rect(0,0,692f/2172,1)
        };
        DrawSkillTexture(rect, ingenuityRanks, uv, level>0);
    }

    internal void InteractionIcon(Rect rect)
    {
        if (Event.current.type == EventType.Repaint)
            GUI.DrawTextureWithTexCoords(rect, capacityRanks, TalentCell(3,3));
    }

    internal void CapacitySkillIcon(Rect rect, string id, int level)
    {
        int station = id == ArtisanGrowth.ForgeCapacity ? 0 : id == ArtisanGrowth.ProcessingCapacity ? 1 : 2;
        var uv = level >= 5 ? TalentCell(station, 3) : TalentCell(Mathf.Max(0, level-1), station);
        DrawSkillTexture(rect, capacityRanks, uv, level>0);
    }

    internal void EnterpriseIcon(Rect rect, int index, int level)
    {
        int row = index/4*3 + Mathf.Clamp(level-1,0,2);
        DrawSkillTexture(rect, enterpriseRanks, TalentCell(index%4, row, 6), level>0);
    }

    internal void WorkshopTalentIcon(Rect rect, int index, int level)
    {
        // 原版作为中级，初级和大师级各自使用新绘制的图标。
        if (level == 2)
        {
            DrawSkillTexture(rect, workshopTalents, TalentCell(index%4, index/4, 2), true);
            return;
        }
        int row = index/4*2 + (level>=3 ? 1 : 0);
        DrawSkillTexture(rect, expertiseRanks, TalentCell(index%4, row), level>0);
    }

    internal void BonusIcon(Rect rect, string id, int level, bool learned)
    {
        // 原图集的第四行是已移除的符文蓄能，装饰沿用第五行。
        int row = id == ArtisanGrowth.Decoration ? 4 : System.Array.IndexOf(CraftBonusRules.Skills, id);
        int column = Mathf.Max(0, CraftBonusRules.EffectRank(level) - 1);
        var uv = Rect.MinMaxRect((bonusX[column] + 1f) / 1254, 1f - (bonusY[row + 1] - 1f) / 1254,
            (bonusX[column + 1] - 1f) / 1254, 1f - (bonusY[row] + 1f) / 1254);
        DrawSkillTexture(rect, bonusIcons, uv, learned);
    }

    internal void ProcessingIcon(Rect rect, string branch, int tier, bool learned)
    {
        int row = branch switch
        {
            "craftsmanship" => 0, ArtisanGrowth.Branch => 1, "gem" => 2, "runes" => 3, "art" => 4,
            _ => throw new System.ArgumentException(branch)
        };
        int left = processingColumns[row, tier - 1], right = processingColumns[row, tier];
        int top = processingTop[row], bottom = processingBottom[row];
        // 宝石钳和切磨轮斜向交错，单独避开相邻工具的边缘。
        if (row == 2 && tier == 3) left = 432;
        Rect uv = Rect.MinMaxRect((left + 1f) / 1484, 1f - (bottom - 1f) / 1060,
            (right - 1f) / 1484, 1f - (top + 1f) / 1060);
        DrawSkillTexture(rect, processingIcons, uv, learned);
    }

    void DrawSkillTexture(Rect rect, Texture2D image, Rect uv, bool learned)
    {
        if (!image) return;
        if (learned) GUI.DrawTexture(Inset(rect, -rect.width * .16f), light);
        Texture source = learned ? (Texture)image : Unlearned(image);
        GUI.DrawTextureWithTexCoords(rect, source, uv);
    }

    static Emblem SkillEmblem(GameSkill skill)
    {
        var hero = HeroSkills.Find(skill.id);
        if (hero != null)
        {
            if (hero.IsMastery) return Emblem.Armor;
            return hero.art switch
            {
                HeroArt.护阵 or HeroArt.坚壁 or HeroArt.撑盾 or HeroArt.援壁 or HeroArt.铁卫 or HeroArt.补位 => Emblem.Shield,
                HeroArt.疾驰 or HeroArt.冲力 or HeroArt.轻骑 or HeroArt.开路 or HeroArt.轻盈 or HeroArt.先机 => Emblem.Speed,
                HeroArt.急救 or HeroArt.仁心 or HeroArt.包扎 or HeroArt.安康 or HeroArt.安抚 or HeroArt.济众 or HeroArt.回春 => Emblem.Healing,
                HeroArt.奥术弹 or HeroArt.专注 or HeroArt.星落 or HeroArt.回响 or HeroArt.通灵 => Emblem.Orb,
                HeroArt.灼痕 or HeroArt.三重焰 or HeroArt.燎原 or HeroArt.奥术跃火 => Emblem.Fire,
                HeroArt.强弦 or HeroArt.导引箭 or HeroArt.逆风连矢 or HeroArt.连发 => Emblem.Bow,
                HeroArt.穿透 or HeroArt.鹰眼 or HeroArt.弱点 or HeroArt.破绽 or HeroArt.校准 => Emblem.Aim,
                HeroArt.鼓舞 or HeroArt.威仪 or HeroArt.策应 or HeroArt.合击令 or HeroArt.军纪 or HeroArt.整队 => Emblem.Banner,
                HeroArt.加固 or HeroArt.铸甲 or HeroArt.淬锋 or HeroArt.重铸 or HeroArt.余温 or HeroArt.精钢 => Emblem.Forge,
                _ => hero.kind == HeroSkillKind.Active ? Emblem.Swords :
                    hero.kind == HeroSkillKind.Reactive ? Emblem.Shield : Emblem.Book
            };
        }
        if (skill.preventsMoraleLoss) return Emblem.Banner;
        if (skill.id == "combat_guard") return Emblem.Shield;
        if (skill.id == "combat_melee_counter") return Emblem.Swords;
        if (skill.id == "combat_ranged_counter") return Emblem.Bow;
        return skill.effect switch
        {
            BattleSkillEffect.MaxHealthPercent or BattleSkillEffect.PhysicalReduction => Emblem.Armor,
            BattleSkillEffect.SpeedBonus => Emblem.Speed,
            BattleSkillEffect.MoraleBonus or BattleSkillEffect.MoraleDamageOnAttack => Emblem.Banner,
            BattleSkillEffect.MagicDefenseFromDefense or BattleSkillEffect.MagicReduction => Emblem.Ice,
            BattleSkillEffect.MagicPercent or BattleSkillEffect.AttackFromMagic => Emblem.Orb,
            BattleSkillEffect.ShieldPercent or BattleSkillEffect.GuardEfficiency or
                BattleSkillEffect.MeleeReduction or BattleSkillEffect.RangedReduction => Emblem.Shield,
            BattleSkillEffect.RangedAttackCount or BattleSkillEffect.RangedCounterCount or
                BattleSkillEffect.RangedCounterEfficiency => Emblem.Bow,
            BattleSkillEffect.CriticalChance or BattleSkillEffect.CriticalDamage => Emblem.Aim,
            BattleSkillEffect.MaxRecoveryRateBonus or BattleSkillEffect.FieldMedicine or
                BattleSkillEffect.GroupRecovery or BattleSkillEffect.Healing => Emblem.Healing,
            BattleSkillEffect.SkillDamage => Emblem.Fire,
            BattleSkillEffect.None => Emblem.Book,
            _ => Emblem.Swords
        };
    }

    internal void Skill(Rect rect, GameSkill skill)
    {
        DrawEmblem(rect, SkillEmblem(skill));
    }

    // 按透明轮廓取图。小图标和圣遗物都保持原始长宽比，不带入相邻格的边缘。
    readonly Texture2D filters = Resources.Load<Texture2D>("UI/Items/EquipmentFilters");
    static readonly RectInt[] filterBounds =
    {
        new(38,41,182,182), new(277,57,155,165), new(487,38,183,190),
        new(720,46,173,178), new(955,41,149,180), new(1166,41,170,181),
        new(61,258,141,200), new(252,270,196,176), new(474,287,206,147),
        new(705,285,195,157), new(965,258,119,194), new(1160,275,183,173),
        new(29,496,197,168), new(280,489,144,186), new(490,478,168,201),
        new(724,494,154,171), new(931,493,179,184), new(1141,490,213,174),
        new(31,761,186,104), new(274,708,135,179), new(491,712,163,181),
        new(712,704,158,189), new(930,701,173,192), new(1170,703,156,190),
        new(67,926,110,194), new(277,930,150,190), new(492,934,155,181),
        new(707,933,169,180), new(944,927,146,192), new(1155,934,187,183)
    };
    static readonly RectInt[] relicBounds =
    {
        new(27,26,249,263), new(314,13,271,276), new(608,50,260,226),
        new(899,48,294,218), new(1265,13,136,282), new(1502,36,249,243),
        new(24,300,225,280), new(298,299,270,287), new(583,340,299,215),
        new(899,303,266,270), new(1181,343,296,215), new(1492,299,263,285),
        new(18,609,254,253), new(302,616,281,243), new(601,614,274,244),
        new(894,600,278,253), new(1186,651,291,196), new(1501,612,236,261)
    };

    internal static void DrawCutout(Rect rect, Texture2D sheet, RectInt cell, float fraction = 1f, bool mirrorX = false)
    {
        if (!sheet || Event.current.type != EventType.Repaint) return;
        float scale = Mathf.Min(rect.width / cell.width, rect.height / cell.height) * fraction;
        var size = new Vector2(cell.width, cell.height) * scale;
        var uv = new Rect((float)cell.x / sheet.width, 1f - (float)cell.yMax / sheet.height,
            (float)cell.width / sheet.width, (float)cell.height / sheet.height);
        if (mirrorX) { uv.x = uv.xMax; uv.width = -uv.width; }
        GUI.DrawTextureWithTexCoords(new Rect(rect.center - size * .5f, size), sheet, uv);
    }

    internal void EquipmentFilterIcon(Rect rect, int index)
    {
        if ((uint)index < filterBounds.Length) DrawCutout(rect, filters, filterBounds[index]);
    }

    internal void Relic(Rect rect, CraftRelic relic)
    {
        if (!relics) { DrawEmblem(rect, Emblem.Gem); return; }
        int variant = relic.race switch { UnitRace.Human => 0, UnitRace.Elf => 1, _ => 2 };
        int index = (relic.tier - 1) * CraftRelic.VariantsPerTier + variant;
        DrawCutout(rect, relics, relicBounds[index], .9f);
    }

    internal void ItemEmblem(Rect rect, ItemType type)
    {
        DrawEmblem(rect, type switch
        {
            ItemType.Mineral or ItemType.Metal or ItemType.ProcessingSupply => Emblem.Forge,
            ItemType.Wood or ItemType.Food => Emblem.Harvest,
            ItemType.Leather or ItemType.Fur or ItemType.Cloth => Emblem.Armor,
            ItemType.MagicStone or ItemType.RawGem or ItemType.Gem => Emblem.Gem,
            ItemType.BuildingMaterial => Emblem.Build,
            ItemType.Blood or ItemType.Potion => Emblem.Healing,
            ItemType.Soul or ItemType.Rune => Emblem.Orb,
            _ => Emblem.Book
        });
    }

    internal void DrawEmblem(Rect rect, Emblem emblem)
    {
        if (!skills) return;
        int index = (int)emblem;
        GUI.DrawTextureWithTexCoords(rect, skills, new Rect(index % 4 * .25f, .75f - index / 4 * .25f, .25f, .25f));
    }

    // 从指定图集区域等比取景，留在区域内，不挤压画面或采到相邻横幅。
    internal static Rect CoverUV(Rect area, Texture2D texture, Rect source)
    {
        float ratio = (area.width / area.height) / ((float)texture.width / texture.height);
        float w = Mathf.Min(source.width, source.height * ratio);
        float h = Mathf.Min(source.height, source.width / ratio);
        return new Rect(source.center.x - w * .5f, source.center.y - h * .5f, w, h);
    }

    internal void Backdrop(Rect page, Rect header, string pageTitle = "队伍管理", Scene scene = Scene.Citadel)
    {
        var tint=GUI.color;
        GUI.color*=Current.accent;
        GUI.DrawTexture(page, field, ScaleMode.StretchToFill);
        GUI.color=tint;
        if (scene != Scene.Citadel && scenes)
        {
            int row = (int)scene - 1;
            float top = sceneY[row] + 6, bottom = sceneY[row + 1] - 6;
            var source = new Rect(0, 1 - bottom / 793f, 1, (bottom - top) / 793f);
            GUI.DrawTextureWithTexCoords(header, scenes, CoverUV(header, scenes, source));
        }
        else if (scenery)
        {
            GUI.DrawTextureWithTexCoords(header, scenery, CoverUV(header, scenery, new Rect(0, .28f, 1, .60f)));
        }
        GUI.color*=Current.shadow;
        GUI.DrawTexture(header, shade);
        GUI.color=tint;
        Fill(new Rect(header.x, header.yMax - 3f, header.width, 3f), Rule);
        Fill(new Rect(header.x, header.yMax - 2f, header.width, 1f), Gold);
        float side = Mathf.Min(102f, header.height - 4f);
        Texture2D badge = scene switch {
            Scene.Technology => technologyCrest, Scene.Inventory => bagCrest, _ => crest
        };
        var badgeRect = new Rect(header.x + 17f, header.center.y - side / 2, side, side);
        if (scene == Scene.Missions) QuestArt.Contract(Inset(badgeRect, 5));
        else if (badge) GUI.DrawTexture(badgeRect, badge);
        GUI.Label(new Rect(header.x + side + 30f, header.center.y - 36f, 220f, 41f), pageTitle, title);
    }

    internal Rect Page(Rect view, Scene scene, string name, string description)
    {
        var header = new Rect(view.x, view.y, view.width, Mathf.Clamp(view.height * .115f, 76f, 96f));
        Backdrop(view, header, name, scene);
        float x = header.x + header.height + 26f;
        GUI.Label(new Rect(x, header.center.y + 4f, header.width - 390f, 28f), description, status);
        return Rect.MinMaxRect(view.x + 16f, header.yMax + 10f, view.xMax - 16f, view.yMax - 12f);
    }

    internal void Portrait(Rect rect, Texture2D icon, bool worker)
    {
        GUI.DrawTexture(rect, medallion, ScaleMode.ScaleToFit);
        if (worker && skills) DrawEmblem(Inset(rect, rect.width * 0.12f), Emblem.Forge);
        else if (icon) GUI.DrawTexture(Inset(rect, rect.width * 0.05f), icon, ScaleMode.ScaleToFit);
    }

    internal void Landscape(Rect rect, float opacity, Rect uv)
    {
        if (!scenery || Event.current.type != EventType.Repaint) return;
        Color old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, opacity);
        Rect area = Inset(rect, 6);
        if (area.width > 0 && area.height > 0)
            GUI.DrawTextureWithTexCoords(area, scenery, CoverUV(area, scenery, uv));
        GUI.color = old;
    }

    internal void Empty(Rect rect, string message)
    {
        Landscape(rect, .26f, new Rect(0, 0, 1f, 1f));
        float width = Mathf.Min(rect.width - 28f, strong.CalcSize(new GUIContent(message)).x + 88f);
        Rect plaque = new Rect(rect.center.x - width / 2f, rect.center.y - 24f, width, 48f);
        Paint(plaque, pale);
        if (crest) GUI.DrawTexture(new Rect(plaque.x + 12, plaque.y + 3, 42, 42), crest);
        GUI.Label(new Rect(plaque.x + 50, plaque.y, width - 58, 48f), message, strong);
    }
}
