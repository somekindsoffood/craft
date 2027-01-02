using System.Runtime.CompilerServices;
using UnityEngine;

// 四个图层共用栏位坐标。装饰读取透明图集，品质光效按需生成。
internal sealed partial class PartySkin
{
    static readonly Color[] qualityColors =
    {
        Rgb(0x67c593), Rgb(0x65a9e5), Rgb(0xaf80e0),
        Rgb(0xff9b46), Rgb(0xea7174), Rgb(0xffca2b)
    };
    readonly Texture2D[] qualityFields = new Texture2D[qualityColors.Length];
    Texture2D bloom, qualityHalo;

    static Rect Around(Vector2 center, float side) =>
        new Rect(center.x - side / 2, center.y - side / 2, side, side);

    static void Tint(Rect rect, Texture2D texture, Color color) =>
        GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill, true, 0, color, 0, 0);

    // 所有栏位使用同一个内容区。装饰只覆盖外沿，不改变装备或标记的坐标。
    internal static float EquipmentPadding(Rect slot) =>
        Mathf.Clamp(Mathf.Round(Mathf.Min(slot.width, slot.height) * .055f), 3, 10);

    // 物品类型与共鸣围绕格子中轴对称。堆叠数复用右下的中心点，宝石占其正上方。
    internal static Rect ItemBadge(Rect slot, bool left = false)
    {
        var art = Inset(slot, EquipmentPadding(slot));
        float span = Mathf.Min(art.width, art.height);
        float side = Mathf.Min(span * .5f, Mathf.Clamp(Mathf.Round(span * .31f), 13, 38));
        return new Rect(left ? art.x : art.xMax - side, art.yMax - side, side, side);
    }

    internal void DrawEquipmentOverlay(Rect slot, EquipmentItem gear, bool hasCaption, System.Func<string, Texture2D> icons)
    {
        if (Event.current.type != EventType.Repaint) return;
        DrawStyleFrame(slot, gear.DecorationStyle);
        var bounds = slot;
        if (hasCaption) bounds.yMax -= 20;
        var badge = ItemBadge(bounds);
        if (gear.SocketedGem is GameItem gem)
            DrawGemLight(badge, gem, icons?.Invoke(gem.definitionId), gear);
        if (gear.socketedRunes?.Count > 0) DrawRuneLight(badge, gear);
        DrawEquipmentPoints(slot, gear);
        if (gear.isLocked)
        {
            // 右上角避开左侧的加工和装饰点。
            var art = Inset(bounds, EquipmentPadding(bounds));
            var padlock = new Rect(art.xMax - 20, art.y + 1, 19, 21);
            Color ink = Rgb(0x49321f);
            Fill(padlock, ink, 4);
            Fill(new Rect(padlock.x + 5, padlock.y + 3, 9, 10), Gold, 4);
            Fill(new Rect(padlock.x + 7, padlock.y + 5, 5, 7), ink, 2);
            Fill(new Rect(padlock.x + 3, padlock.y + 9, 13, 9), Gold, 2);
            Fill(new Rect(padlock.x + 8, padlock.y + 11, 3, 5), ink, 1);
        }
    }

    // 每件装备的光晕节奏固定，翻页和拖动时保持连续。
    static float Phase(EquipmentItem gear) => Phase(gear.instanceId);
    static float Phase(string instanceId) =>
        Time.unscaledTime + ((instanceId?.GetHashCode() ?? 0) & 255) * 0.097f;

    internal void Glow(Vector2 center, float size, Color tint)
    {
        bloom ??= Texture(48, 48, (u, v) =>
        {
            float falloff = Mathf.Clamp01(1 - new Vector2(2*u - 1, 2*v - 1).sqrMagnitude);
            return new Color(1, 1, 1, falloff * falloff * falloff);
        });
        Tint(Around(center, size), bloom, tint);
    }

    private static Texture2D pointOrbs;
    internal void DrawPointOrb(Rect slot,int value,bool decoration=false)
    {
        if(Event.current.type!=EventType.Repaint) return;
        pointOrbs??=Resources.Load<Texture2D>("UI/Party/EquipmentOrbs");
        // 原图左右各一颗球。使用归一化区域，在不同导入尺寸下保留相同的圆形轮廓。
        GUI.DrawTextureWithTexCoords(slot,pointOrbs,new Rect(decoration ? .536f : .034f,.069f,.430f,.860f));
        // 亮色珠面上的白字只绘制一遍，避免多层黑色描边形成暗斑。
        float size=slot.width*(value>=10 ? .67f : .84f);
        string label=value.ToString();
        float width=NumberWidth(label,size)+6;
        Tint(outlinedNumber,Color.white);
        GUI.Label(new Rect(slot.center.x-width*.5f,slot.center.y-size*.5f-2,width,size+4),label,outlinedNumber);
    }

    private static Rect PointSlot(Rect slot)
    {
        float side=Mathf.Min(slot.width,slot.height);
        float diameter=Mathf.Clamp(Mathf.Round(side*.21f),14,32);
        float inset=EquipmentPadding(slot)+1;
        return new Rect(slot.x+inset,slot.y+inset,diameter,diameter);
    }

    internal void DrawStonePoints(Rect slot, GameItem item)
    {
        if(item?.type!=ItemType.RawGem || item.StonePoints<=0 || Event.current.type!=EventType.Repaint) return;
        DrawPointOrb(PointSlot(slot),item.StonePoints);
    }

    void DrawEquipmentPoints(Rect slot, EquipmentItem gear)
    {
        if(Event.current.type!=EventType.Repaint) return;
        var orb=PointSlot(slot);
        if(gear.processingPoints>0)
        {
            DrawPointOrb(orb,gear.processingPoints);
            orb.y+=orb.height+1;
        }
        if(gear.decorationPoints>0) DrawPointOrb(orb,gear.decorationPoints,true);
    }

    Texture2D QualityField(int index)
    {
        Color hue = qualityColors[index];
        float power = index / 5f;
        return Texture(112, 112, (u, v) =>
        {
            float x = 2*u - 1, y = 2*v - 1;
            float radius = Mathf.Sqrt(x*x + y*y);
            float wash = Mathf.Clamp01(1 - radius * .88f);
            Color c = Color.Lerp(hue, Color.white, wash * (.52f + power * .19f));
            c.a = (.72f + .18f * power) * Mathf.Lerp(1, .64f, Mathf.SmoothStep(0, 1, (radius - .74f) * 2));
            if (Mathf.Abs(x) + Mathf.Abs(2*v - 1) > 1.93f) c.a = 0;
            return c;
        });
    }

    internal void DrawQuality(Rect slot, EquipmentItem gear) =>
        DrawQuality(slot, gear.quality, gear.instanceId);

    internal static EquipmentQuality MaterialBackground(ItemQuality quality) => ItemQualityRules.Normalize(quality) switch
    {
        ItemQuality.Perfect => EquipmentQuality.Legendary,
        ItemQuality.Fine => EquipmentQuality.Fine,
        _ => EquipmentQuality.Qualified
    };

    internal static EquipmentQuality ItemBackground(GameItem item)
    {
        if(item.type==ItemType.ManaShard) return ShardBackground(item.rank);
        if (InventorySystem.IsMaterial(item.type)) return MaterialBackground(item.quality);
        return RankBackground(item.rank);
    }

    internal static EquipmentQuality RankBackground(int rank) =>
        (EquipmentQuality)((int)EquipmentQuality.Qualified + Mathf.Clamp(rank-1, 0, 6));

    internal static Color QualityLight(InventoryItem entry)
    {
        var quality = entry.equipment?.quality ?? ItemBackground(entry.item);
        int i = (int)quality - (int)EquipmentQuality.Fine;
        return (uint)i < qualityColors.Length ? qualityColors[i] : Cream;
    }

    // 背包、工艺与商店均通过装备品质绘制底色与光效。
    internal static EquipmentQuality ShardBackground(int tier) =>
        tier==4 ? EquipmentQuality.Mythic : RankBackground(tier);

    internal void DrawItemQuality(Rect slot, GameItem item)
    {
        if(item == null || Event.current.type != EventType.Repaint) return;
        DrawQuality(slot, ItemBackground(item), item.instanceId);
    }

    internal static Color QualityHue(EquipmentQuality quality)
    {
        int index=(int)quality-(int)EquipmentQuality.Fine;
        return (uint)index<qualityColors.Length ? qualityColors[index] :
            quality==EquipmentQuality.Qualified ? Cream : Rgb(0xa69a88);
    }

    internal void DrawQuality(Rect slot, EquipmentQuality quality, string instanceId, bool background=true)
    {
        int index = (int)quality - (int)EquipmentQuality.Fine;
        if (!background)
        {
            Glow(slot.center,slot.width*1.52f,QualityHue(quality));
            Glow(slot.center,slot.width*1.16f,QualityHue(quality));
        }
        if ((uint)index >= qualityFields.Length) return;
        Rect area = Inset(slot, 1.5f);
        if (background) GUI.DrawTexture(area, qualityFields[index] ??= QualityField(index));
        if (quality < EquipmentQuality.Epic) return;

        // 固定角度的对称放射光束。只改变亮度，不旋转或扫过装备。
        qualityHalo ??= Texture(192, 192, (u, v) =>
        {
            float x = 2*u - 1, y = 2*v - 1;
            float radius = Mathf.Sqrt(x*x + y*y);
            float angle = Mathf.Atan2(y, x);
            float rays = Mathf.Pow(.5f + .5f * Mathf.Cos(angle * 18), 3);
            float thin = Mathf.Pow(.5f - .5f * Mathf.Cos(angle * 18), 10);
            float fade = 1 - Mathf.SmoothStep(0, 1, (radius - .32f) / .68f);
            float core = 1 - Mathf.SmoothStep(0, 1, radius / .68f);
            return new Color(1, 1, 1, fade * Mathf.Lerp(.12f + .78f*rays + .38f*thin, 1, core));
        }, mipmaps: true);
        float tier = Mathf.InverseLerp((int)EquipmentQuality.Epic, (int)EquipmentQuality.Holy, (int)quality);
        float strength = .34f + .54f * tier + .065f * Mathf.Sin(Phase(instanceId) * 1.55f);
        Tint(Around(area.center, Mathf.Min(area.width, area.height)), qualityHalo, new Color(1, 1, 1, strength));
    }

    // 三族图集均为 1024×512，四列两行按阶位排列。每个 256 像素格内有大小两套边框与底部饰带。
    readonly Texture2D[] setFrames =
    {
        Resources.Load<Texture2D>("UI/Party/FramesHuman"),
        Resources.Load<Texture2D>("UI/Party/FramesElf"),
        Resources.Load<Texture2D>("UI/Party/FramesDwarf")
    };
    readonly Texture2D setCrests = Resources.Load<Texture2D>("UI/Party/DecorationCrests");

    // 标识按人类、精灵、矮人和各族七阶排列，取可见轮廓以避开相邻标识。
    static readonly RectInt[] setBounds =
    {
        new(30,26,217,236), new(289,21,241,236), new(557,18,244,244), new(822,32,267,211),
        new(1111,42,244,199), new(1379,16,264,247), new(1656,16,247,247),
        new(15,307,248,205), new(276,301,263,229), new(551,296,261,225), new(836,301,229,226),
        new(1106,290,243,233), new(1363,292,267,228), new(1643,291,259,237),
        new(15,555,244,230), new(269,581,269,198), new(540,563,289,222), new(839,561,232,230),
        new(1093,565,275,223), new(1380,553,251,238), new(1644,577,259,216)
    };

    internal void DrawSetCrest(Rect area, DecorationStyle style)
    {
        if (!setCrests || style == null) return;
        RectInt b = setBounds[(int)style.race * 7 + style.crest];
        float scale = Mathf.Min(area.width / b.width, area.height / b.height);
        Vector2 size = new Vector2(Mathf.Round(b.width * scale), Mathf.Round(b.height * scale));
        GUI.DrawTextureWithTexCoords(new Rect(area.center - size / 2, size), setCrests,
            new Rect(b.x / 1914f, 1 - b.yMax / 822f, b.width / 1914f, b.height / 822f));
    }

    static Rect FrameUV(int rank, int x, int y, int width, int height)
    {
        int index = rank - 1;
        x += index % 4 * 256;
        y += index / 4 * 256;
        return new Rect(x / 1024f, 1f - (y + height) / 512f, width / 1024f, height / 512f);
    }

    void DrawStyleFrame(Rect slot, DecorationStyle style)
    {
        if (style == null) return;
        float side = Mathf.Min(slot.width, slot.height);
        bool compact = side < 105;
        var atlas = setFrames[(int)style.race];
        // 四阶风格沿用原图集的第 1、3、5、7 套边框。
        int frameRank = 2 * style.rank - 1;
        if (atlas)
        {
            Rect frame = compact ? FrameUV(frameRank, 182, 2, 72, 72) : FrameUV(frameRank, 2, 2, 176, 176);
            GUI.DrawTextureWithTexCoords(slot, atlas, frame);
        }

        // 徽记、饰带与原槽位共用中心线，不改变装备和点数的位置。
        float center = Mathf.Round(slot.center.x);
        float height = Mathf.Round(Mathf.Clamp(side * .20f, 10, 34));
        float bottom = slot.yMax + (compact ? 0 : 2);
        if (atlas && !compact)
            GUI.DrawTextureWithTexCoords(new Rect(center - 36, bottom - 18, 72, 18), atlas,
                FrameUV(frameRank, 2, 184, 160, 40));
        DrawSetCrest(new Rect(center - height, bottom - height, height * 2, height), style);
    }

    internal static float GemStrength(GemAttributes gem) =>
        Mathf.InverseLerp(RawGemRules.MinAttributeValue, RawGemRules.MaxAttributeValue,
            (gem.quality + gem.luster + gem.pattern) / 3f);

    private void DrawGemLight(Rect badge, GameItem gem, Texture2D icon, EquipmentItem gear)
    {
        float power = gem.gemAttributes != null ? GemStrength(gem.gemAttributes) : 0;
        Vector2 point = badge.center - Vector2.up * (badge.height + 2);
        float size = Mathf.Min(36, badge.width * (.70f + .35f * power));
        float pulse = .5f + .5f * Mathf.Sin(3.1f * Phase(gear));
        Glow(point, size * 1.65f, new Color(.05f, .22f, .32f, .83f));
        Glow(point, size * 1.55f, new Color(.43f, 1, 1, power * (.55f + pulse * .45f)));
        if (icon) GUI.DrawTexture(Around(point, size), icon, ScaleMode.ScaleToFit);
        Glow(point + size * new Vector2(-.16f, -.24f), size * .52f,
            new Color(1, 1, 1, power * (.34f + pulse * .5f)));
    }

    // Evaluate 会构造共鸣列表和字典。只有镶嵌内容发生变化时才重新计算。
    sealed class RuneLight
    {
        readonly RuneDefinition[] runes = new RuneDefinition[EquipmentProcessingRules.MaxRuneSlotCount];
        int count = -1;
        RuneResonanceLevel primary;

        public RuneResonanceLevel Read(EquipmentItem gear)
        {
            var list = gear.socketedRunes;
            bool changed = count != list.Count || list.Count > runes.Length;
            for (int i = 0; i < list.Count && i < runes.Length; i++)
            {
                var rune = list[i]?.runeAttributes;
                if (runes[i] == rune) continue;
                runes[i] = rune;
                changed = true;
            }
            if (!changed) return primary;
            count = list.Count;
            return primary=RuneResonanceRules.Dominant(list);
        }
    }

    readonly ConditionalWeakTable<EquipmentItem, RuneLight> runeLights = new();

    void DrawRuneLight(Rect badge, EquipmentItem gear)
    {
        var level=runeLights.GetOrCreateValue(gear).Read(gear);
        if(level==null) return;
        ItemIconAtlas.Resonance(badge,level);
    }

}
