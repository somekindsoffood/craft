using UnityEngine;

public sealed partial class GamePlaceholder
{
    private Texture2D blessingIcon;

    private static Rect GetBlessingRect(Rect viewport)
    {
        float size = GetSettingsButtonRect(viewport).width;
        float top = viewport.y + (viewport.width < 570f ? 50f : 12f);
        return new Rect(viewport.xMax - 16f - size - 16f, top, size + 16f, size + 27f);
    }

    private string BlessingMeterText => $"{craftBlessing.Charge}/{CraftBlessing.Capacity}";
    private string BlessingStatus => craftBlessing.Available > 0
        ? $"可用 {craftBlessing.Available} 次"
        : craftBlessing.Reserved > 0 ? "已预留" : craftBlessing.CanActivate ? "点击开启" : BlessingMeterText;

    // 图纸、工位与铁匠铺总览共用同一状态，生效期间不可暂停或反复开启。
    private void DrawCraftBlessing(Rect area)
    {
        if (GUI.Button(area, GUIContent.none, GUIStyle.none)) craftBlessing.TryActivate();
        bool ready = craftBlessing.CanActivate;
        bool hover = ready && GUI.enabled && area.Contains(Event.current.mousePosition);
        ShopFill(area, hover ? new Color32(96, 64, 30, 255) : new Color32(24, 28, 36, 235), 5f);
        string text = ready ? $"开启后 {CraftBlessing.UsesPerActivation} 次 +1" :
            craftBlessing.Remaining == 0 ? $"充能 {BlessingMeterText}" :
            $"可用 {craftBlessing.Available}  预留 {craftBlessing.Reserved}";
        GUI.Label(area, $"神灵赐福  ·  {text}", ready ? activeTabStyle : mapLabelStyle);
        DrawProgressBar(new Rect(area.x + 4f, area.yMax - 4f, area.width - 8f, 3f), craftBlessing.Fraction);
    }

    private void DrawBlessingMeter(Rect viewport)
    {
        Rect area = GetBlessingRect(viewport);
        bool hovered = GUI.enabled && area.Contains(Event.current.mousePosition);
        if (GUI.Button(area, GUIContent.none, GUIStyle.none) && craftBlessing.TryActivate())
            notice = $"神灵赐福已开启，接下来 {CraftBlessing.UsesPerActivation} 次装备制造品质评分 +1。";
        if (Event.current.type != EventType.Repaint) return;

        float fraction = craftBlessing.Fraction;
        Rect icon = new Rect(area.x + 8f, area.y, area.width - 16f, area.width - 16f);
        if (blessingIcon == null) blessingIcon = MakeBlessingIcon();
        if (fraction > 0f)
            GUI.DrawTexture(ShopInset(icon, -icon.width * 0.65f), navigationGlowTexture,
                ScaleMode.ScaleToFit, true, 0f, new Color(1f, 1f, 1f, fraction), 0f, 0f);
        Color tint = Color.Lerp(new Color(0.42f, 0.47f, 0.56f), Color.white, fraction);
        GUI.DrawTexture(icon, blessingIcon, ScaleMode.ScaleToFit, true, 0f, tint, 0f, 0f);

        Rect plate = new Rect(area.x, icon.yMax, area.width, 27f);
        ShopFill(plate, new Color32(16, 22, 33, 232), 5f);
        GUI.Label(new Rect(plate.x, plate.y, plate.width, 19f), BlessingStatus, mapLabelStyle);
        Rect bar = new Rect(plate.x + 5f, plate.yMax - 7f, plate.width - 10f, 4f);
        ShopFill(bar, new Color32(74, 76, 81, 255), 2f);
        if (fraction > 0f)
        {
            bar.width *= fraction;
            ShopFill(bar, Color.Lerp(new Color32(207, 133, 44, 255), new Color32(255, 231, 132, 255), fraction), 2f);
        }

        if (!hovered) return;
        Rect tip = new Rect(area.xMax - 256f, area.yMax + 5f, 256f, 74f);
        ShopFill(tip, new Color32(17, 22, 32, 246), 6f);
        GUI.Label(new Rect(tip.x, tip.y + 4f, tip.width, 22f), $"神灵赐福  ·  充能 {BlessingMeterText}", mapLabelStyle);
        GUI.Label(new Rect(tip.x, tip.y + 25f, tip.width, 22f),
            $"开启后 {CraftBlessing.UsesPerActivation} 次装备制造品质评分 +1", mapLabelStyle);
        string hint = craftBlessing.Remaining > 0
            ? $"全局可用 {craftBlessing.Available} 次  ·  队列预留 {craftBlessing.Reserved} 次"
            : craftBlessing.CanActivate ? "点击消耗全部充能开启" : "充满后点击开启";
        GUI.Label(new Rect(tip.x, tip.y + 46f, tip.width, 22f), hint, mapLabelStyle);
    }

    // 一次绘制金色八芒星与琉璃内芯，充能变化只调整着色与光晕。
    private static Texture2D MakeBlessingIcon()
    {
        const int size = 192;
        var pixels = new Color32[size * size];
        Color shadow = new Color32(45, 25, 17, 255), bronze = new Color32(150, 74, 22, 255);
        Color gold = new Color32(251, 172, 49, 255), light = new Color32(255, 248, 182, 255);
        Color enamel = new Color32(12, 32, 51, 255), blue = new Color32(35, 149, 181, 255);
        for (int i = 0; i < pixels.Length; i++)
        {
            float x = (i % size + 0.5f) * 2 / size - 1, y = (i / size + 0.5f) * 2 / size - 1;
            float r = Mathf.Sqrt(x*x + y*y);
            float angle = Mathf.Atan2(y, x);
            float shine = Mathf.Clamp01(0.5f + (y - x) * 0.5f);
            Color c = Color.clear;
            if (r < 0.83f)
            {
                c = Color.Lerp(enamel, blue, Mathf.Clamp01(0.82f - r));
                if (r > 0.62f && r < 0.7f && Mathf.Cos(32 * angle) > 0.7f) c = gold;
                if (r > 0.71f) c = r > 0.8f ? shadow :
                    r > 0.76f ? Color.Lerp(bronze, light, shine) : Color.Lerp(gold, shadow, shine);
            }
            // 交替长短的八道棱面，分界处保留细暗边。
            int ray = Mathf.RoundToInt(angle * 4f / Mathf.PI);
            float a = angle - ray * Mathf.PI / 4f;
            float edge = r * (Mathf.Cos(a) / ((ray & 1) == 0 ? 1f : 0.76f) + Mathf.Abs(Mathf.Sin(a)) / 0.235f);
            if (edge <= 1f)
            {
                c = edge > 0.92f ? shadow : edge > 0.83f ? gold :
                    a > 0f ? Color.Lerp(gold, light, shine + 0.25f) : Color.Lerp(bronze, gold, r);
                if (Mathf.Abs(a) < 0.035f) c = light;
            }
            float gem = Mathf.Abs(x) + Mathf.Abs(y) * 0.8f;
            if (gem < 0.33f)
                c = gem > 0.29f ? shadow : gem > 0.235f ? light :
                    Color.Lerp(blue, Color.white, 1f - gem * 4f + (y - x) * 1.7f);
            pixels[i] = c;
        }
        var icon = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        icon.SetPixels32(pixels);
        icon.Apply(true, true);
        return icon;
    }
}
