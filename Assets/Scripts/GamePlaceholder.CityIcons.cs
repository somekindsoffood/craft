using UnityEngine;

public sealed partial class GamePlaceholder
{
    // 前两幅图集沿用专精顺序，0 为全部，末两格是队伍和城市。
    private static readonly string[] citySpriteNames = { "UI/WorkshopArms", "UI/WorkshopArmour", "UI/CityActions" };
    private readonly Texture2D[] citySpriteSheets = new Texture2D[3];

    // 武器图集的格子是横向矩形，行间也没有等宽留白。按原图 1448 × 1086 的轮廓裁取。
    private static readonly RectInt[] workshopArmBounds =
    {
        new(47,9,291,274),   new(416,14,266,262), new(755,7,295,268),  new(1133,5,276,278),
        new(60,285,276,260), new(404,277,288,263),new(773,276,276,263),new(1123,286,300,258),
        new(28,548,317,262), new(392,547,304,265),new(769,539,270,273),new(1117,546,299,262),
        new(25,821,314,253), new(417,814,278,271),new(759,812,293,272),new(1141,818,240,267)
    };

    private void DrawCitySprite(Rect r, int page, int index)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (!citySpriteSheets[page]) citySpriteSheets[page] = Resources.Load<Texture2D>(citySpriteNames[page]);
        var sheet = citySpriteSheets[page];
        if (!sheet) return;
        if (page == 0)
        {
            var source = workshopArmBounds[index];
            float scale = Mathf.Min(r.width / source.width, r.height / source.height);
            var target = AtCenter(r.center, source.width * scale, source.height * scale);
            float sx = sheet.width / 1448f, sy = sheet.height / 1086f;
            DrawCutout(target, sheet, new Rect(source.x * sx, source.y * sy, source.width * sx, source.height * sy));
            return;
        }
        float w = sheet.width / 4f, h = sheet.height / 4f;
        if (page == 1)
        {
            float scale = Mathf.Min(r.width / w, r.height / h);
            r = AtCenter(r.center, w * scale, h * scale);
        }
        DrawCutout(r, sheet, new Rect(index % 4 * w + 2, index / 4 * h + 2, w - 4, h - 4));
    }

    private void CityStat(Rect box, Seal seal, string value, string tip, string itemId = null)
    {
        float s = Mathf.Min(box.height, 38);
        var art = new Rect(box.x, box.center.y - s / 2, s, s);
        if (itemId != null) DrawResource(art, itemId);
        else HallGlyph(art, seal);
        GUI.Label(new Rect(art.xMax + 5, box.y, box.width - s - 5, box.height), value, partySkin.section);
        if (box.Contains(Event.current.mousePosition)) craftTip = tip + "  " + value;
    }

    private bool CityIconButton(Rect r, Seal sign, string label, bool selected = false)
    {
        bool hover = r.Contains(Event.current.mousePosition);
        partySkin.ChoiceFrame(r, selected, hover);
        float s = Mathf.Min(46, r.height - 5);
        HallGlyph(new Rect(r.x + 8, r.center.y - s / 2, s, s), sign);
        GUI.Label(new Rect(r.x + s + 12, r.y, r.width - s - 18, r.height), label, selected ? partySkin.onJade : partySkin.strong);
        if (hover) craftTip = label;
        return GUI.Button(r, GUIContent.none, GUIStyle.none);
    }
}
