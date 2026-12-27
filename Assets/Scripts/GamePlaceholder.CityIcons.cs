using UnityEngine;

public sealed partial class GamePlaceholder
{
    // 前两幅图集沿用专精顺序，0 为全部，末两格是队伍和城市。
    private static readonly string[] citySpriteNames = { "UI/WorkshopArms", "UI/WorkshopArmour", "UI/CityActions" };
    private readonly Texture2D[] citySpriteSheets = new Texture2D[3];

    private void DrawCitySprite(Rect r, int page, int index)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (!citySpriteSheets[page]) citySpriteSheets[page] = Resources.Load<Texture2D>(citySpriteNames[page]);
        var sheet = citySpriteSheets[page];
        if (!sheet) return;
        float w = sheet.width / 4f, h = sheet.height / 4f;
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
