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

    private HashSet<int> visible = new(), previous = new();
    public bool VisibleAt(Vector2Int tile) => visible.Contains(tile.y * width + tile.x);

    public void BeginSight()
    {
        (previous, visible) = (visible, previous);
        visible.Clear();
    }

    public void See(Vector2Int center, int radius) => Stamp(center, radius, null, true);

    public void EndSight(System.Action<Vector2Int> changed)
    {
        foreach (var id in previous)
            if (!visible.Contains(id)) changed(new Vector2Int(id % width, id / width));
        foreach (var id in visible)
            if (!previous.Contains(id)) changed(new Vector2Int(id % width, id / width));
    }

    public int Reveal(Vector2Int center, int radius, System.Action<Vector2Int> onReveal = null) =>
        Stamp(center, radius, onReveal, false);

    private int Stamp(Vector2Int center, int radius, System.Action<Vector2Int> onReveal, bool live)
    {
        int before = known.Count;
        for (int y = Mathf.Max(0, center.y - radius); y <= Mathf.Min(height-1, center.y + radius); y++)
        for (int x = Mathf.Max(0, center.x - radius); x <= Mathf.Min(width-1, center.x + radius); x++)
        {
            var tile = new Vector2Int(x,y);
            if (HexRange(center, tile) > radius) continue;
            int id = y * width + x;
            if (live) visible.Add(id);
            if (known.Add(id)) onReveal?.Invoke(tile);
        }
        return known.Count - before;
    }
}

// 只记录当时看见的静态标记。保留旧情报时不引用实际建筑、矿点或驻军。
[System.Serializable]
public sealed class MapIntel
{
    public Vector2Int tile;
    public string name, owner;
    public WorldLocationType type;
    [System.Runtime.Serialization.OptionalField] public SettlementRace race;
    [System.Runtime.Serialization.OptionalField] public GatheringResourceType? resource;
    public CityBuildingKind kind;
    public int level;
    [System.NonSerialized] public CityBuilding icon;
}

public sealed partial class GamePlaceholder
{
    private MapExploration exploration;
    private Texture2D fog;
    private Color32[] fogPixels;
    private bool fogDirty;
    private readonly Dictionary<Vector2Int, MapIntel> lastSeen = new();
    private readonly HashSet<Vector2Int> observed = new();
    private readonly List<Vector2Int> obsolete = new();
    private bool Visible(Vector2Int tile) => exploration == null || exploration.VisibleAt(tile);

    private void InitializeExploration()
    {
        if (!settings.FogOfWarEnabled) return;
        exploration ??= new MapExploration(world.width, world.height);
        fog = new Texture2D((world.texture.width + 3) / 4, (world.texture.height + 3) / 4,
            TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        fogPixels = new Color32[fog.width * fog.height];
        System.Array.Fill(fogPixels, new Color32(22, 31, 40, 255));
        fogDirty = true;
    }

    private bool Explored(Vector2Int tile) => exploration == null || exploration.KnownAt(tile);

    private void PaintFogTile(Vector2Int tile)
    {
        Color32 tint = Visible(tile) ? default : new Color32(19, 29, 42, 138);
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
                    fogPixels[y*fog.width+x] = tint;
        }
        fogDirty = true;
    }

    private void UpdateExploration()
    {
        if (exploration == null) return;
        exploration.BeginSight();
        if (DistrictMode && playerTeams.BaseCity != null)
            foreach (var tile in ProceduralWorldGenerator.Plots(world,playerTeams.BaseCity)) exploration.See(tile,0);
        foreach (var team in playerTeams.Teams)
            if (team.IsDeployed || (team.IsBase && playerTeams.BaseCity != null))
                exploration.See(team.currentTile, 3);
        foreach (var city in world.regionCities)
        {
            var owner = LocationFaction(city);
            if (owner == null || owner.PlayerStanding < Standing.Friendly) continue;
            exploration.See(city.tile, 3);
            if (owner.PlayerStanding < Standing.Trusted) continue;
            foreach (var b in city.buildings)
                exploration.See(b.Tile, b.kind == CityBuildingKind.Barracks ? 2 : 1);
        }
        foreach (var pair in patrolGatherers)
            if (pair.Key.gathering?.occupied == true && pair.Value.faction.PlayerStanding >= Standing.Trusted)
                exploration.See(pair.Key.tile, 0);
        foreach (var force in mapWarbands)
            if (force.Mobile && force.faction?.PlayerStanding == Standing.Respected)
                exploration.See(force.tile, 2);
        foreach (var convoy in convoys) exploration.See(convoy.tile, 1);
        exploration.EndSight(PaintFogTile);
        RecordIntel();
        bool Hidden(MapWarband army, WorldLocation place) =>
            (army != null && !Visible(army.tile)) || (place != null && !Visible(place.tile));
        if (Hidden(selectedMapWarband,selectedLocation)) ClearMapSelection();
        if (pendingSelectionOptions.Count > 0) pendingSelectionOptions.RemoveAll(o => Hidden(o.warband,o.location));
        if (contextActionOptions.Count > 0) contextActionOptions.RemoveAll(o => Hidden(o.warband,o.location));
    }

    private void RecordIntel(Vector2Int? tower = null)
    {
        bool Surveyed(Vector2Int tile) => Visible(tile) ||
            (tower.HasValue && MapExploration.HexRange(tower.Value,tile) <= 5);
        observed.Clear();
        foreach (var loc in world.locations)
        {
            if (!Surveyed(loc.tile) || loc.site != null || loc.camp != null) continue;
            observed.Add(loc.tile);
            if (!lastSeen.TryGetValue(loc.tile,out var info))
                lastSeen[loc.tile] = info = new MapIntel { tile = loc.tile };
            info.name = loc.name;
            info.type = loc.type;
            info.race = loc.race;
            info.resource = loc.gathering?.Definition?.resourceType;
            info.owner = LocationFaction(loc)?.id;
            if (loc.construction != null)
            {
                info.kind = loc.construction.kind;
                info.level = 0;
            }
            else if (loc.building != null)
            {
                info.name = loc.building.Name;
                info.kind = loc.building.kind;
                info.level = loc.building.level;
            }
        }
        obsolete.Clear();
        foreach (var tile in lastSeen.Keys)
            if (Surveyed(tile) && !observed.Contains(tile)) obsolete.Add(tile);
        foreach (var tile in obsolete) lastSeen.Remove(tile);
    }

    private void DrawLastSeen(Rect mapRect, bool overview)
    {
        if (exploration == null) return;
        float size = Mathf.Max(overview ? 10 : 12, mapRect.width / world.width * (overview ? .85f : .92f));
        foreach (var info in lastSeen.Values)
        {
            if (Visible(info.tile)) continue;
            Vector2 point = TileToMapPoint(info.tile,mapRect);
            var bounds = PixelRect(point.x - size*.5f,point.y-size*.72f,size,size);
            Texture2D icon = info.type switch
            {
                WorldLocationType.City => CityLayer(info.race),
                WorldLocationType.Gathering => info.resource.HasValue
                    ? LocationLayer(info.type, (int)info.resource.Value) ?? gatheringTexture : gatheringTexture,
                WorldLocationType.CityBuilding => null,
                _ => LocationLayer(info.type) ?? landmarkTexture
            };
            if (info.type == WorldLocationType.CityBuilding)
            {
                info.icon ??= new CityBuilding();
                info.icon.kind = info.kind;
                info.icon.level = info.level;
                icon = BuildingIcon(info.icon);
            }
            var color = GUI.color;
            GUI.color = new Color(.64f,.68f,.74f,.8f);
            var art = LocationTileRect(point, mapRect, bounds);
            GUI.DrawTexture(art,icon,ScaleMode.StretchToFill,true);
            if (info.type == WorldLocationType.CityBuilding) DrawBuildingLevel(art, info.icon);
            var owner = FactionRegistry.Find(info.owner);
            DrawMarkerBanner(bounds,owner,info.type == WorldLocationType.City);
            GUI.color = color;
            if (bounds.Contains(Event.current.mousePosition))
                GUI.Label(new Rect(point.x-160,bounds.yMax,320,24),
                    $"上次所见 · {info.name}  {owner?.displayName}",mapLabelStyle);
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
        if (AdventureSite.IsWonder(site.kind))
        {
            DrawWorldWonder(site);
            return;
        }
        string message = site.kind switch
        {
            SiteKind.Watchtower when exploration == null => "战争迷雾已关闭，全图可见。",
            SiteKind.Watchtower => "已永久揭示瞭望塔周围 5 格，所有队伍共享探索记录。",
            _ => site.Description
        };
        GUI.DrawTexture(new Rect(315, 144, 160, 160), LocationIcon(visitedSite), ScaleMode.ScaleToFit);
        GUI.Label(new Rect(34, 318, 722, 56), message, tabStyle);
    }
}
