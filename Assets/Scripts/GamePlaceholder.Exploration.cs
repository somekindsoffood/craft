using System.Collections.Generic;
using UnityEngine;

// 奇数列上移半格，距离和地图相邻格、移动方向一致。
public sealed class MapExploration
{
    private readonly int width, height;
    private readonly HashSet<int> known = new();
    public IEnumerable<int> Known => known;

    public MapExploration(int width, int height)
    {
        this.width = width;
        this.height = height;
    }

    public static int HexRange(Vector2Int a, Vector2Int b)
    {
        int dx = b.x - a.x;
        int dy = b.y - (b.x >> 1) - a.y + (a.x >> 1);
        return Mathf.Max(Mathf.Abs(dx), Mathf.Max(Mathf.Abs(dy), Mathf.Abs(dx + dy)));
    }

    public bool KnownAt(Vector2Int tile) => known.Contains(tile.y * width + tile.x);

    public int Reveal(Vector2Int center, int radius, System.Action<Vector2Int> onReveal = null)
    {
        int before = known.Count;
        for (int y = Mathf.Max(0, center.y - radius); y <= Mathf.Min(height-1, center.y + radius); y++)
        for (int x = Mathf.Max(0, center.x - radius); x <= Mathf.Min(width-1, center.x + radius); x++)
        {
            var tile = new Vector2Int(x,y);
            if (HexRange(center, tile) <= radius && known.Add(y * width + x)) onReveal?.Invoke(tile);
        }
        return known.Count - before;
    }
}

public sealed partial class GamePlaceholder
{
    private MapExploration exploration;
    private Texture2D fog;
    private Color32[] fogPixels;
    private bool fogDirty;
    private readonly Dictionary<PlayerTeam, Vector2Int> seenPositions = new();

    private void InitializeExploration()
    {
        if (!settings.FogOfWarEnabled) return;
        exploration = new MapExploration(world.width, world.height);
        fog = new Texture2D((world.texture.width + 3) / 4, (world.texture.height + 3) / 4,
            TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        fogPixels = new Color32[fog.width * fog.height];
        System.Array.Fill(fogPixels, new Color32(22, 31, 40, 255));
        fogDirty = true;
    }

    private bool Explored(Vector2Int tile) => exploration == null || exploration.KnownAt(tile);

    private void ClearFogTile(Vector2Int tile)
    {
        Vector2 center = TileCenter(tile);
        float sx = world.texture.width / (float)fog.width, sy = world.texture.height / (float)fog.height;
        int cx = Mathf.FloorToInt(center.x / sx), cy = Mathf.FloorToInt(center.y / sy);
        for (int y = Mathf.Max(0,cy-5); y <= Mathf.Min(fog.height-1,cy+5); y++)
        {
            float dy = Mathf.Abs((y+0.5f)*sy-center.y) / ProceduralWorldGenerator.HexVerticalRadius;
            if (dy > 1.01f) continue;
            float w = (2f-dy) * ProceduralWorldGenerator.HexHorizontalStep / 3f;
            for (int x = Mathf.Max(0,cx-8); x <= Mathf.Min(fog.width-1,cx+8); x++)
                if (Mathf.Abs((x+0.5f)*sx-center.x) <= w + 0.1f)
                    fogPixels[y*fog.width+x] = default;
        }
        fogDirty = true;
    }

    private void UpdateExploration()
    {
        if (exploration == null) return;
        foreach (var team in playerTeams.Teams)
        {
            if (!team.IsDeployed && !team.IsBase) continue;
            if (seenPositions.TryGetValue(team, out var old) && old == team.currentTile) continue;
            seenPositions[team] = team.currentTile;
            exploration.Reveal(team.currentTile, 3, ClearFogTile);
        }
    }

    private void DrawFog(Rect mapRect)
    {
        if (fog == null) return;
        if (fogDirty)
        {
            fog.SetPixels32(fogPixels);
            fog.Apply(false, false);
            fogDirty = false;
        }
        GUI.DrawTexture(mapRect, fog);
    }

    private void DrawObservation(AdventureSite site)
    {
        string message = site.kind switch
        {
            SiteKind.Watchtower when exploration == null => "战争迷雾已关闭，全图可见。",
            SiteKind.Watchtower => "已永久揭示瞭望塔周围 5 格，所有队伍共享探索记录。",
            SiteKind.Observatory => "世界事件预报尚未开放。",
            SiteKind.Gate => "永恒之门尚未开放传送。",
            SiteKind.Abyss => "深渊挑战尚未开放。",
            _ => site.Description
        };
        GUI.DrawTexture(new Rect(315, 144, 160, 160), LocationIcon(visitedSite), ScaleMode.ScaleToFit);
        GUI.Label(new Rect(34, 318, 722, 56), message, tabStyle);
    }
}
