using System.Collections.Generic;
using UnityEngine;

// 游戏内信息页、工具栏与弹窗共用的九宫格底板和文字样式。
internal sealed partial class PartySkin
{
    internal static readonly Color Ink = new Color32(48, 65, 67, 255);
    internal static readonly Color Muted = new Color32(104, 93, 73, 255);
    internal static readonly Color Teal = new Color32(19, 90, 94, 255);
    internal static readonly Color Cream = new Color32(255, 249, 223, 255);
    internal static readonly Color Gold = new Color32(255, 220, 133, 255);
    internal static readonly Color Rule = new Color32(187, 154, 98, 180);

    readonly List<Texture2D> generated = new();
    readonly Texture2D skills = Resources.Load<Texture2D>("UI/Party/Skills");
    readonly Texture2D scenery = Resources.Load<Texture2D>("UI/Party/Citadel");
    internal enum Scene { Citadel, Inventory, Missions, Blueprints, Reports, Library, Technology }
    readonly Texture2D relics = Resources.Load<Texture2D>("UI/Party/Relics");
    readonly Texture2D scenes = Resources.Load<Texture2D>("UI/Party/PageScenes");
    // 横幅图集中每个场景的上下边界，保留行间采样余量。
    static readonly int[] sceneY = { 0, 139, 281, 401, 533, 663, 793 };
    readonly Texture2D crest = Resources.Load<Texture2D>("UI/Party/Crest");
    readonly Texture2D technologyCrest = Resources.Load<Texture2D>("UI/MainMenu/Icons/technology");
    internal readonly GUIStyle level, learnedLabel, inactiveLabel;
    readonly Texture2D light;
    readonly Texture2D artisan = Resources.Load<Texture2D>("UI/Party/Artisan");
    readonly Dictionary<Texture2D, RenderTexture> greyIcons = new();
    readonly Dictionary<Texture2D, RenderTexture> navigationIcons = new();
    readonly Texture2D mastery = Resources.Load<Texture2D>("UI/Party/ArtisanMastery");
    readonly Texture2D speedIcons = Resources.Load<Texture2D>("UI/Party/ArtisanSpeed");
    readonly Texture2D processingIcons = Resources.Load<Texture2D>("UI/Party/ArtisanProcessing");
    readonly Texture2D bonusIcons = Resources.Load<Texture2D>("UI/Party/ArtisanBonus");
    readonly Texture2D gemCare = Resources.Load<Texture2D>("UI/Party/ArtisanGemCare");
    readonly Material greyMaterial = new(Resources.Load<Shader>("UI/Party/Unlearned"));
    readonly Material navigationMaterial = new(Resources.Load<Shader>("UI/Party/NavigationLight"));
    readonly Texture2D shade, field, medallion;
    readonly GUIStyle jade, pale, muted, hover, plate, well, focus;
    internal readonly GUIStyle title, section, subtitle, heading, body, hint, center, small, bright, strong, onJade, onGold, caption, dim;

    internal readonly GUIStyle action, control, status, notes, listText, search;

    public PartySkin()
    {
        title = Label(29, Cream, true);
        section = Label(16, Teal, true);
        subtitle = Label(15, Cream);
        heading = Label(19, Teal, true);
        body = Label(14, Ink, false, false, true);
        hint = Label(13, Muted, false, false, true);
        center = Label(14, Ink, true, true);
        small = Label(12, Muted, false, true);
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

        // 斜切角、金属镶边和内侧高光使用固定宽度，随窗口伸缩的只有中间色面。
        jade = Frame(0x28888a, 0x105359, true);
        pale = Frame(0xfff8db, 0xe7ce9e);
        muted = Frame(0xebe5d4, 0xd4cdbb);
        hover = Frame(0xfffbe1, 0xffde91, true);
        plate = Frame(0xfff9e7, 0xf1dfbb, true);
        well = Frame(0xe0cb9f, 0xf8edce);
        focus = Frame(0xfff0af, 0xf7c360, true);
        search = Label(14, Ink);
        search.focused.textColor = Ink;
        action = ButtonStyle(true, 14);
        control = ButtonStyle(false, 13);
        status = Label(14, Cream);
        notes = Label(13, Ink, false, false, true);
        listText = Label(14, Ink, true, false, true);
        listText.padding = new RectOffset(12, 8, 0, 0);
        shade = Texture(128, 1, (u, v) => new Color(0.025f, 0.23f, 0.26f,
            0.96f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.52f, u)))));
        field = Texture(128, 128, (u, v) =>
        {
            float pattern = Mathf.Abs(Mathf.Repeat((u + v) * 3f, 1) - 0.5f);
            float cross = Mathf.Abs(Mathf.Repeat((u - v) * 3f, 1) - 0.5f);
            return Color.Lerp(Rgb(0x24656a), Rgb(0x65a9a1), 0.68f * v +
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

    GUIStyle Frame(int top, int bottom, bool gilt = false)
    {
        const int size = 64;
        var texture = Texture(size, size, (u, v) =>
        {
            float x = Mathf.Min(u, 1f - u) * size, y = Mathf.Min(v, 1f - v) * size;
            float d = Mathf.Min(Mathf.Min(x, y), (x + y - (gilt ? 8f : 5f)) * 0.7071f);
            if (d < 0f) return Color.clear;
            if (d < 1f) return Rgb(gilt ? 0x795028 : 0xb59969);
            if (d < 2f) return gilt ? Gold : Cream;
            if (gilt && d < 3f) return Rgb(0xbc843e);
            if (gilt && d < 4f) return Rgb(0xffe6a1);
            if (gilt && Mathf.Abs(x - 7f) + Mathf.Abs(y - 7f) < 2.1f) return Rgb(0xd09842);
            return Color.Lerp(Rgb(bottom), Rgb(top), v);
        });
        return new GUIStyle { normal = { background = texture }, border = new RectOffset(11, 11, 11, 11) };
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

    internal void Panel(Rect rect, bool inset = false)
    {
        if (!inset) Fill(new Rect(rect.x + 1, rect.y + 3, rect.width, rect.height),
            new Color32(36, 49, 46, 90), 8);
        Paint(rect, inset ? well : plate);
    }

    internal void Tile(Rect rect, bool selected, bool hovered, bool enabled = true) =>
        Paint(rect, selected ? focus : !enabled ? muted : hovered ? hover : pale);

    internal void Banner(Rect rect) => Paint(rect, jade);

    internal bool Button(Rect rect, string label, bool primary = false, bool gold = false)
    {
        bool enabled = GUI.enabled;
        bool over = enabled && rect.Contains(Event.current.mousePosition);
        bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        if (Event.current.type != EventType.Repaint) return clicked;

        // 单线描边，选中标签使用青绿或金色，禁用态单独配色。
        GUI.enabled = true;
        Color fill = !enabled ? Rgb(0xe4decc) : gold ? Rgb(0xffd57f) : primary ? Rgb(0x16676b) : Rgb(0xfff3cf);
        Color edge = !enabled ? Rgb(0xb6ae97) : primary || gold ? Rgb(0xe5b361) : Rgb(0xb38b53);
        if (over) fill = Color.Lerp(fill, primary ? Rgb(0x3fabad) : Gold, 0.48f);
        Fill(rect, edge, 6f);
        Fill(Inset(rect, 1f), fill, 5f);
        GUI.Label(rect, label, !enabled ? dim : gold ? onGold : primary ? onJade : center);
        GUI.enabled = enabled;
        return clicked;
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
        int height = source == gemCare ? 256 : source == processingIcons || source == bonusIcons ? 640 :
            source == artisan || source == mastery || source == speedIcons ? 512 : 112;
        int width = source == gemCare ? 384 : source == processingIcons ? 896 : source == speedIcons ? 640 : height;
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

    // 以原图的透明间隙切分五档图标。各行的中心略有偏差，直接等分会截掉翅膀。
    static readonly int[,] speedCenters =
    {
        { 156, 432, 700, 971, 1248 },
        { 142, 414, 685, 958, 1231 },
        { 151, 423, 696, 970, 1245 },
        { 147, 408, 678, 950, 1224 }
    };
    static readonly int[] speedRows = { 165, 440, 694, 971 };

    internal void SpeedIcon(Rect rect, string skillId, int tier, bool learned)
    {
        int row = skillId switch
        {
            ArtisanGrowth.Forging => 0,
            ArtisanGrowth.Crafting => 1,
            ArtisanGrowth.Science => 2,
            ArtisanGrowth.Magic => 3,
            _ => throw new System.ArgumentException(skillId)
        };
        float side = row == 1 || row == 3 ? 256f : 270f;
        float x = speedCenters[row, tier - 1] - side / 2f;
        float y = speedRows[row] + side / 2f;
        Rect uv = new Rect(x / 1402f, 1f - y / 1122f, side / 1402f, side / 1122f);
        DrawSkillTexture(rect, speedIcons, uv, learned);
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
    internal void BonusIcon(Rect rect, string id, int level, bool learned)
    {
        int row = System.Array.IndexOf(CraftBonusRules.Skills, id);
        int column = Mathf.Clamp(level, 1, 5) - 1;
        var uv = Rect.MinMaxRect((bonusX[column] + 1f) / 1254, 1f - (bonusY[row + 1] - 1f) / 1254,
            (bonusX[column + 1] - 1f) / 1254, 1f - (bonusY[row] + 1f) / 1254);
        DrawSkillTexture(rect, bonusIcons, uv, learned);
    }

    internal void ProcessingIcon(Rect rect, string branch, int tier, bool learned)
    {
        if (branch == ArtisanGrowth.GemCare)
        {
            int index = tier - 1;
            float x = 283 + index / 2 * 484;
            float y = index % 2 == 0 ? 245 : 760;
            DrawSkillTexture(rect, gemCare, new Rect((x - 244) / 1536, 1f - (y + 244) / 1024,
                488f / 1536, 488f / 1024), learned);
            return;
        }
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

    internal static void DrawCutout(Rect rect, Texture2D sheet, RectInt cell, float fraction = 1f)
    {
        if (!sheet || Event.current.type != EventType.Repaint) return;
        float scale = Mathf.Min(rect.width / cell.width, rect.height / cell.height) * fraction;
        var size = new Vector2(cell.width, cell.height) * scale;
        var uv = new Rect((float)cell.x / sheet.width, 1f - (float)cell.yMax / sheet.height,
            (float)cell.width / sheet.width, (float)cell.height / sheet.height);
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
        GUI.DrawTexture(page, field, ScaleMode.StretchToFill);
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
        GUI.DrawTexture(header, shade);
        Fill(new Rect(header.x, header.yMax - 3f, header.width, 3f), Rule);
        Fill(new Rect(header.x, header.yMax - 2f, header.width, 1f), Gold);
        float side = Mathf.Min(102f, header.height - 4f);
        Texture2D badge = scene == Scene.Technology ? technologyCrest : crest;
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
