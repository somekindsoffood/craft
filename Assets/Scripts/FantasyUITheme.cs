using System.Collections.Generic;
using UnityEngine;

/// <summary>Shared IMGUI skin using Kenney's CC0 Fantasy UI Borders masks.</summary>
public static class FantasyUITheme
{
    private const string ResourceRoot = "UI/FantasyBorders/";
    private const int MagicBorderTextureSize = 128;
    private const int MagicButtonTextureWidth = 320;
    private const int MagicButtonTextureHeight = 120;
    private const int FullScreenWidth = 1920;
    private const int FullScreenHeight = 1080;
    // Native pixels at the inner edges of magic_border_8.png. The bounds leave
    // room for the centered side ornaments and the top ornament's lower tip.
    private const int FullScreenContentLeft = 78;
    private const int FullScreenContentTop = 72;
    private const int FullScreenContentRight = 1842;
    private const int FullScreenContentBottom = 1037;
    public static readonly Color Background = new Color32(18, 23, 25, 255);
    public static readonly Color Surface = new Color32(29, 36, 38, 255);
    public static readonly Color Gold = new Color32(193, 159, 96, 255);
    public static readonly Color Text = new Color32(234, 229, 213, 255);
    public static readonly Color MutedText = new Color32(164, 174, 170, 255);

    private static readonly List<Texture2D> generatedTextures = new();
    private static GUIStyle panelStyle;
    private static GUIStyle insetStyle;
    private static GUIStyle controlStyle;
    private static GUIStyle gameButtonStyle;
    private static GUIStyle navigationButtonStyle;
    private static GUIStyle slotStyle;
    private static GUIStyle mainMenuButtonStyle;
    private static GUIStyle[] magicSelectionStyles;
    private static Texture2D fullScreenBorderTexture;
    private static Texture2D pageBackgroundTexture;
    private static Texture2D divider;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        foreach (Texture2D texture in generatedTextures)
        {
            if (texture != null) Object.Destroy(texture);
        }
        generatedTextures.Clear();
        panelStyle = insetStyle = controlStyle = gameButtonStyle =
            navigationButtonStyle = slotStyle = mainMenuButtonStyle = null;
        magicSelectionStyles = null;
        fullScreenBorderTexture = null;
        pageBackgroundTexture = null;
        divider = null;
    }

    public static void DrawPanel(Rect rect, bool inset = false)
    {
        if (Event.current.type != EventType.Repaint || rect.width <= 0f || rect.height <= 0f)
            return;
        EnsureStyles();
        (inset ? insetStyle : panelStyle).Draw(rect, GUIContent.none, false, false, false, false);
    }

    public static void DrawPageBackground(Rect rect)
    {
        if (Event.current.type != EventType.Repaint || rect.width <= 0f || rect.height <= 0f)
            return;

        EnsureStyles();
        if (pageBackgroundTexture == null)
        {
            pageBackgroundTexture = Resources.Load<Texture2D>(
                ResourceRoot + "Panel/magic_panel_0");
            if (pageBackgroundTexture != null)
            {
                pageBackgroundTexture.wrapMode = TextureWrapMode.Repeat;
                pageBackgroundTexture.filterMode = FilterMode.Bilinear;
            }
        }
        if (pageBackgroundTexture == null) return;

        RectOffset border = panelStyle.border;
        Rect innerRect = new Rect(
            rect.x + border.left,
            rect.y + border.top,
            Mathf.Max(0f, rect.width - border.left - border.right),
            Mathf.Max(0f, rect.height - border.top - border.bottom));
        if (innerRect.width <= 0f || innerRect.height <= 0f) return;

        // Keep the texture's material detail at native pixel density by tiling.
        Color previous = GUI.color;
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(innerRect, pageBackgroundTexture,
            new Rect(0f, 0f,
                innerRect.width / pageBackgroundTexture.width,
                innerRect.height / pageBackgroundTexture.height), false);
        GUI.color = previous;
    }

    public static void DrawSelection(Rect rect, bool selected, bool hovered = false)
    {
        if (Event.current.type != EventType.Repaint) return;
        EnsureStyles();
        controlStyle.Draw(rect, GUIContent.none, hovered, false, selected, false);
    }

    public static void DrawGameButtonSelection(Rect rect, bool selected,
        bool hovered = false)
    {
        if (Event.current.type != EventType.Repaint) return;
        EnsureStyles();
        navigationButtonStyle.Draw(
            rect, GUIContent.none, hovered, false, selected, false);
    }

    public static void DrawMagicSelection(Rect rect, int borderIndex, bool selected,
        bool hovered = false)
    {
        if (Event.current.type != EventType.Repaint) return;
        EnsureStyles();
        GetMagicSelectionStyle(borderIndex).Draw(
            rect, GUIContent.none, hovered, false, selected, false);
    }

    public static void DrawFullScreenBorder(Rect rect)
    {
        if (Event.current.type != EventType.Repaint || rect.width <= 0f || rect.height <= 0f)
            return;
        EnsureStyles();
        if (fullScreenBorderTexture == null) return;
        Rect nativeRect = GetNativeFullScreenRect(rect);
        Rect contentRect = GetFullScreenContentRect(rect);
        Color previous = GUI.color;
        GUI.color = Background;
        DrawOutsideContentMask(rect, contentRect);
        GUI.color = previous;
        GUI.DrawTexture(nativeRect, fullScreenBorderTexture, ScaleMode.StretchToFill, true);
    }

    public static Rect GetFullScreenContentRect(Rect screenRect)
    {
        Rect nativeRect = GetNativeFullScreenRect(screenRect);
        return new Rect(
            nativeRect.x + FullScreenContentLeft,
            nativeRect.y + FullScreenContentTop,
            FullScreenContentRight - FullScreenContentLeft,
            FullScreenContentBottom - FullScreenContentTop);
    }

    public static void DrawSlot(Rect rect, bool hovered)
    {
        if (Event.current.type != EventType.Repaint) return;
        EnsureStyles();
        slotStyle.Draw(rect, GUIContent.none, hovered, false, false, false);
    }

    public static void DrawDivider(Rect rect)
    {
        if (Event.current.type != EventType.Repaint || rect.width <= 0f) return;
        EnsureStyles();
        if (divider == null) return;
        Color previous = GUI.color;
        GUI.color = previous * Gold;
        GUI.DrawTexture(rect, divider, ScaleMode.StretchToFill, true);
        GUI.color = previous;
    }

    public static GUIStyle CreateButtonStyle(int fontSize = 14,
        TextAnchor alignment = TextAnchor.MiddleCenter)
    {
        EnsureStyles();
        return new GUIStyle(gameButtonStyle)
        {
            fontSize = fontSize,
            fontStyle = FontStyle.Bold,
            alignment = alignment,
            padding = new RectOffset(14, 14, 4, 4),
            wordWrap = true
        };
    }

    public static GUIStyle CreateMainMenuButtonStyle(int fontSize = 16,
        TextAnchor alignment = TextAnchor.MiddleCenter)
    {
        EnsureStyles();
        mainMenuButtonStyle ??= MakeMainMenuButtonStyle();
        return new GUIStyle(mainMenuButtonStyle)
        {
            fontSize = fontSize,
            fontStyle = FontStyle.Bold,
            alignment = alignment,
            padding = new RectOffset(24, 16, 4, 4),
            wordWrap = true
        };
    }

    public static GUIStyle CreateTextFieldStyle()
    {
        EnsureStyles();
        var style = new GUIStyle(GUI.skin.textField)
        {
            border = new RectOffset(12, 12, 12, 12),
            padding = new RectOffset(12, 12, 8, 8),
            fontSize = 16
        };
        style.normal.background = insetStyle.normal.background;
        style.focused.background = controlStyle.onNormal.background;
        style.hover.background = controlStyle.hover.background;
        style.normal.textColor = style.hover.textColor = style.focused.textColor = Text;
        return style;
    }

    private static void EnsureStyles()
    {
        if (panelStyle != null) return;
        panelStyle = MakeStyle("006", 12, Background, new Color32(139, 119, 81, 255));
        fullScreenBorderTexture = ComposeFullScreenBorder();
        insetStyle = MakeStyle("021", 12, Surface, new Color32(76, 87, 86, 255));
        controlStyle = MakeStyle("022", 12, new Color32(40, 48, 49, 255),
            new Color32(118, 112, 89, 255));
        controlStyle.hover.background = Compose("022", new Color32(53, 65, 64, 255), Gold);
        controlStyle.active.background = Compose("022", new Color32(78, 66, 43, 255), Gold);
        controlStyle.onNormal.background = Compose("022", new Color32(62, 55, 39, 255), Gold);
        controlStyle.onHover.background = controlStyle.active.background;
        controlStyle.onActive.background = controlStyle.active.background;
        controlStyle.focused.background = controlStyle.hover.background;
        controlStyle.onFocused.background = controlStyle.active.background;
        controlStyle.hover.textColor = Color.white;
        controlStyle.active.textColor = controlStyle.onNormal.textColor =
            new Color32(255, 225, 160, 255);
        controlStyle.onHover.textColor = controlStyle.onActive.textColor = Color.white;
        gameButtonStyle = MakeGameButtonStyle();
        navigationButtonStyle = MakeNavigationButtonStyle();
        slotStyle = MakeStyle("021", 10, new Color32(24, 30, 32, 255),
            new Color32(80, 88, 84, 255));
        slotStyle.hover.background = Compose("021", new Color32(47, 52, 45, 255), Gold);
        divider = Resources.Load<Texture2D>(ResourceRoot + "Divider Fade/divider-fade-002");
    }

    private static GUIStyle MakeStyle(string variant, int border, Color fill, Color stroke)
    {
        return new GUIStyle
        {
            border = new RectOffset(border, border, border, border),
            normal = { background = Compose(variant, fill, stroke), textColor = Text }
        };
    }

    private static Texture2D Compose(string variant, Color fill, Color stroke)
    {
        Texture2D border = Resources.Load<Texture2D>(
            ResourceRoot + "Border/panel-border-" + variant);
        Texture2D panel = Resources.Load<Texture2D>(ResourceRoot + "Panel/panel-" + variant);
        if (border == null || panel == null) return Texture2D.whiteTexture;

        Color32[] borderPixels = border.GetPixels32();
        Color32[] panelPixels = panel.GetPixels32();
        var pixels = new Color32[panelPixels.Length];
        for (int index = 0; index < pixels.Length; index++)
        {
            float edgeAlpha = borderPixels[index].a / 255f;
            Color color = Color.Lerp(fill, stroke, edgeAlpha);
            color.a = Mathf.Max(panelPixels[index].a / 255f, edgeAlpha);
            pixels[index] = color;
        }
        var texture = new Texture2D(panel.width, panel.height, TextureFormat.RGBA32, false)
        {
            name = "Fantasy UI " + variant,
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        generatedTextures.Add(texture);
        return texture;
    }

    private static GUIStyle GetMagicSelectionStyle(int borderIndex)
    {
        borderIndex = Mathf.Clamp(borderIndex, 1, 4);
        magicSelectionStyles ??= new GUIStyle[5];
        if (magicSelectionStyles[borderIndex] != null)
            return magicSelectionStyles[borderIndex];

        var style = new GUIStyle
        {
            border = new RectOffset(22, 22, 18, 18),
            normal =
            {
                background = ComposeMagicBorder(borderIndex, new Color32(40, 48, 49, 255)),
                textColor = Text
            }
        };
        style.hover.background = ComposeMagicBorder(
            borderIndex, new Color32(53, 65, 64, 255));
        style.active.background = ComposeMagicBorder(
            borderIndex, new Color32(78, 66, 43, 255));
        style.onNormal.background = ComposeMagicBorder(
            borderIndex, new Color32(62, 55, 39, 255));
        style.onHover.background = style.active.background;
        style.onActive.background = style.active.background;
        style.focused.background = style.hover.background;
        style.onFocused.background = style.active.background;
        magicSelectionStyles[borderIndex] = style;
        return style;
    }

    private static Texture2D ComposeFullScreenBorder()
    {
        Texture2D border = Resources.Load<Texture2D>(
            ResourceRoot + "Border/magic_border_8");
        if (border == null) return null;

        Color32[] pixels = border.GetPixels32();
        for (int index = 0; index < pixels.Length; index++)
        {
            Color borderPixel = pixels[index];
            borderPixel.a = MagicBorderAlpha(borderPixel);
            pixels[index] = borderPixel;
        }

        var texture = new Texture2D(
            border.width, border.height, TextureFormat.RGBA32, false)
        {
            name = "Magic UI Full Screen Border 8 1920x1080",
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        generatedTextures.Add(texture);
        return texture;
    }

    private static Rect GetNativeFullScreenRect(Rect screenRect)
    {
        return new Rect(
            screenRect.x + (screenRect.width - FullScreenWidth) * 0.5f,
            screenRect.y + (screenRect.height - FullScreenHeight) * 0.5f,
            FullScreenWidth,
            FullScreenHeight);
    }

    private static void DrawOutsideContentMask(Rect screenRect, Rect contentRect)
    {
        GUI.DrawTexture(new Rect(screenRect.x, screenRect.y,
            screenRect.width, Mathf.Max(0f, contentRect.y - screenRect.y)),
            Texture2D.whiteTexture, ScaleMode.StretchToFill, false);
        GUI.DrawTexture(new Rect(screenRect.x, contentRect.yMax,
            screenRect.width, Mathf.Max(0f, screenRect.yMax - contentRect.yMax)),
            Texture2D.whiteTexture, ScaleMode.StretchToFill, false);
        GUI.DrawTexture(new Rect(screenRect.x, contentRect.y,
            Mathf.Max(0f, contentRect.x - screenRect.x), contentRect.height),
            Texture2D.whiteTexture, ScaleMode.StretchToFill, false);
        GUI.DrawTexture(new Rect(contentRect.xMax, contentRect.y,
            Mathf.Max(0f, screenRect.xMax - contentRect.xMax), contentRect.height),
            Texture2D.whiteTexture, ScaleMode.StretchToFill, false);
    }

    private static Texture2D ComposeMagicBorder(int borderIndex, Color fill)
    {
        Texture2D border = Resources.Load<Texture2D>(
            ResourceRoot + "Border/magic_border_" + borderIndex);
        Texture2D panel = Resources.Load<Texture2D>(ResourceRoot + "Panel/panel-022");
        if (border == null || panel == null) return Texture2D.whiteTexture;

        var pixels = new Color32[MagicBorderTextureSize * MagicBorderTextureSize];
        for (int y = 0; y < MagicBorderTextureSize; y++)
        {
            float v = (y + 0.5f) / MagicBorderTextureSize;
            for (int x = 0; x < MagicBorderTextureSize; x++)
            {
                float u = (x + 0.5f) / MagicBorderTextureSize;
                Color borderPixel = border.GetPixelBilinear(u, v);
                float edgeAlpha = MagicBorderAlpha(borderPixel);
                Color color = Color.Lerp(fill, borderPixel, edgeAlpha);
                color.a = Mathf.Max(panel.GetPixelBilinear(u, v).a, edgeAlpha);
                pixels[y * MagicBorderTextureSize + x] = color;
            }
        }

        var texture = new Texture2D(
            MagicBorderTextureSize, MagicBorderTextureSize, TextureFormat.RGBA32, false)
        {
            name = "Magic UI Border " + borderIndex,
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        generatedTextures.Add(texture);
        return texture;
    }

    private static GUIStyle MakeMainMenuButtonStyle()
    {
        Texture2D source = Resources.Load<Texture2D>(
            ResourceRoot + "Panel/magic_botton_0");
        if (source == null) return new GUIStyle(controlStyle);

        RectInt bounds = FindMagicButtonBounds(source);
        Texture2D normal = ComposeMagicButton(source, bounds, 0);
        Texture2D hover = ComposeMagicButton(source, bounds, 1);
        Texture2D active = ComposeMagicButton(source, bounds, 2);
        Texture2D selected = ComposeMagicButton(source, bounds, 3);
        Color textColor = new Color32(24, 39, 47, 255);
        Color activeTextColor = new Color32(12, 27, 35, 255);

        var style = new GUIStyle
        {
            border = new RectOffset(24, 24, 20, 20),
            normal = { background = normal, textColor = textColor },
            hover = { background = hover, textColor = activeTextColor },
            active = { background = active, textColor = activeTextColor },
            focused = { background = hover, textColor = activeTextColor },
            onNormal = { background = selected, textColor = activeTextColor },
            onHover = { background = selected, textColor = activeTextColor },
            onActive = { background = active, textColor = activeTextColor },
            onFocused = { background = selected, textColor = activeTextColor }
        };
        return style;
    }

    private static GUIStyle MakeGameButtonStyle()
    {
        // The compact child button has a thin rim and no metal corner guards.
        return MakeInGameButtonStyle("magic_botton_4",
            new RectOffset(16, 16, 10, 10));
    }

    private static GUIStyle MakeNavigationButtonStyle()
    {
        // Primary navigation keeps the larger four-corner metal treatment.
        return MakeInGameButtonStyle("magic_botton_3",
            new RectOffset(48, 48, 24, 24));
    }

    private static GUIStyle MakeInGameButtonStyle(string textureName,
        RectOffset sliceBorder)
    {
        Texture2D source = Resources.Load<Texture2D>(
            ResourceRoot + "Panel/" + textureName);
        if (source == null)
        {
            return new GUIStyle(controlStyle);
        }

        RectInt bounds = FindMagicButtonBounds(source);
        Color hoverTint = new Color32(255, 229, 151, 255);
        Color selectedTint = new Color32(224, 184, 92, 255);
        Texture2D normal = ComposeMagicButton(
            source, bounds, 0, hoverTint, selectedTint);
        Texture2D hover = ComposeMagicButton(
            source, bounds, 1, hoverTint, selectedTint);
        Texture2D active = ComposeMagicButton(
            source, bounds, 2, hoverTint, selectedTint);
        Texture2D selected = ComposeMagicButton(
            source, bounds, 3, hoverTint, selectedTint);
        Color textColor = new Color32(70, 51, 31, 255);
        Color activeTextColor = new Color32(45, 31, 17, 255);

        return new GUIStyle
        {
            border = sliceBorder,
            normal = { background = normal, textColor = textColor },
            hover = { background = hover, textColor = activeTextColor },
            active = { background = active, textColor = activeTextColor },
            focused = { background = hover, textColor = activeTextColor },
            onNormal = { background = selected, textColor = activeTextColor },
            onHover = { background = selected, textColor = activeTextColor },
            onActive = { background = active, textColor = activeTextColor },
            onFocused = { background = selected, textColor = activeTextColor }
        };
    }

    private static RectInt FindMagicButtonBounds(Texture2D source)
    {
        Color32[] pixels = source.GetPixels32();
        int minX = source.width;
        int minY = source.height;
        int maxX = -1;
        int maxY = -1;
        for (int y = 0; y < source.height; y++)
        {
            int row = y * source.width;
            for (int x = 0; x < source.width; x++)
            {
                if (DistanceFromWhite(pixels[row + x]) < 0.08f) continue;
                minX = Mathf.Min(minX, x);
                minY = Mathf.Min(minY, y);
                maxX = Mathf.Max(maxX, x);
                maxY = Mathf.Max(maxY, y);
            }
        }

        if (maxX < minX || maxY < minY)
            return new RectInt(0, 0, source.width, source.height);

        const int padding = 6;
        minX = Mathf.Max(0, minX - padding);
        minY = Mathf.Max(0, minY - padding);
        maxX = Mathf.Min(source.width - 1, maxX + padding);
        maxY = Mathf.Min(source.height - 1, maxY + padding);
        return new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }

    private static Texture2D ComposeMagicButton(Texture2D source, RectInt bounds, int state)
    {
        return ComposeMagicButton(source, bounds, state,
            new Color(0.68f, 0.86f, 0.96f),
            new Color(0.42f, 0.70f, 0.84f));
    }

    private static Texture2D ComposeMagicButton(Texture2D source, RectInt bounds, int state,
        Color hoverTint, Color selectedTint)
    {
        var pixels = new Color32[MagicButtonTextureWidth * MagicButtonTextureHeight];
        for (int y = 0; y < MagicButtonTextureHeight; y++)
        {
            float sourceY = bounds.y + (y + 0.5f) / MagicButtonTextureHeight * bounds.height;
            float v = sourceY / source.height;
            for (int x = 0; x < MagicButtonTextureWidth; x++)
            {
                float sourceX = bounds.x + (x + 0.5f) / MagicButtonTextureWidth * bounds.width;
                float u = sourceX / source.width;
                Color color = source.GetPixelBilinear(u, v);
                float alpha = Mathf.SmoothStep(0f, 1f,
                    Mathf.InverseLerp(0.025f, 0.14f, DistanceFromWhite(color)));

                if (state == 1)
                {
                    color = Color.Lerp(color, hoverTint, 0.08f);
                    color *= 1.03f;
                }
                else if (state == 2)
                {
                    color *= 0.82f;
                }
                else if (state == 3)
                {
                    color = Color.Lerp(color, selectedTint, 0.16f);
                    color *= 0.94f;
                }

                // Avoid a pale fringe where the generated white backdrop fades out.
                color *= Mathf.Lerp(0.55f, 1f, alpha);
                color.a = alpha;
                pixels[y * MagicButtonTextureWidth + x] = color;
            }
        }

        var texture = new Texture2D(
            MagicButtonTextureWidth, MagicButtonTextureHeight, TextureFormat.RGBA32, false)
        {
            name = "Magic Main Menu Button " + state,
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        generatedTextures.Add(texture);
        return texture;
    }

    private static float DistanceFromWhite(Color32 color)
    {
        return DistanceFromWhite((Color)color);
    }

    private static float DistanceFromWhite(Color color)
    {
        return Mathf.Sqrt(
            Mathf.Pow(1f - color.r, 2f) +
            Mathf.Pow(1f - color.g, 2f) +
            Mathf.Pow(1f - color.b, 2f)) / Mathf.Sqrt(3f);
    }

    // The custom magic borders have baked near-white backgrounds instead of transparency.
    private static float MagicBorderAlpha(Color color)
    {
        float distanceFromWhite = Mathf.Sqrt(
            Mathf.Pow(1f - color.r, 2f) +
            Mathf.Pow(1f - color.g, 2f) +
            Mathf.Pow(1f - color.b, 2f)) / Mathf.Sqrt(3f);
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.035f, 0.18f, distanceFromWhite));
    }
}
