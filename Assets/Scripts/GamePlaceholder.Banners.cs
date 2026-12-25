using UnityEngine;

public sealed partial class GamePlaceholder
{
    // Banner 暂用势力色占位，后续可在同一矩形内替换成纹章资源。
    private static void DrawFactionBanner(Rect slot, Faction faction)
    {
        if (faction == null || Event.current.type != EventType.Repaint) return;
        float w = Mathf.Round(slot.width), h = Mathf.Round(slot.height);
        float x = Mathf.Round(slot.x), y = Mathf.Round(slot.y);
        Color edge = new Color32(33, 26, 22, 255);
        Color trim = new Color32(227, 193, 121, 255);
        void Bar(float dx, float dy, float width, float height, Color tint) =>
            GUI.DrawTexture(new Rect(x + dx, y + dy, width, height), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, true, 0f, tint, 0f, 0f);
        float tail = Mathf.Max(2, Mathf.Round(h * 0.2f));
        Bar(0, 0, w, h - tail, edge);
        Bar(1, 1, w - 2, 1, trim);
        Bar(1, 2, w - 2, h - tail - 2, faction.color);
        for (int i = 0; i < tail; i++)
        {
            float offset = Mathf.Floor((i + 1) * (w / 2 - 1) / tail);
            Bar(offset, h - tail + i, w - offset * 2, 1, edge);
            if (w - offset * 2 > 2) Bar(offset + 1, h - tail + i, w - offset * 2 - 2, 1, faction.color);
        }
    }

    private Faction LocationFaction(WorldLocation location)
    {
        if (location == null) return null;
        if (IsEstatePlot(location)) return FactionRegistry.Player;
        if (location.building != null) return FactionRegistry.Find(location.building.city.ownerFactionId);
        if (!string.IsNullOrEmpty(location.ownerFactionId)) return FactionRegistry.Find(location.ownerFactionId);
        if (location.gathering?.occupied != true) return null;
        if (patrolGatherers.TryGetValue(location, out var patrol)) return patrol.faction;
        foreach (var team in playerTeams.Teams)
            if (team.playerGatheringLocation == location) return FactionRegistry.Player;
        return null;
    }

    private static void DrawMarkerBanner(Rect marker, Faction faction, bool city = false, bool left = false)
    {
        if (faction == null || marker.width < 15f && !city) return;
        float width = Mathf.Clamp(marker.width * (city ? 0.31f : 0.23f), city ? 8f : 6f, city ? 25f : 18f);
        float x = left ? marker.x : marker.xMax - width;
        DrawFactionBanner(new Rect(x, marker.y, width, width * 1.35f), faction);
    }
}
