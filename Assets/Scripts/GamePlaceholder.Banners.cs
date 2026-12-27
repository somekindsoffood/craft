using UnityEngine;

public sealed partial class GamePlaceholder
{
    private static readonly Texture2D[] realmFlags = new Texture2D[3];
    // 三张原图的旗杆和流苏没有严格等距，按实际留白取样，避免缩小时串到隔壁旗面。
    private static readonly int[,] flagX =
    {
        { 9, 216, 423, 629, 835, 1040, 1246 },
        { 9, 220, 424, 629, 835, 1040, 1246 },
        { 9, 223, 430, 633, 841, 1046, 1247 }
    };
    private static readonly int[] flagY = { 20, 323, 628, 928, 1230 };

    private static void DrawFactionBanner(Rect slot, Faction faction)
    {
        if (faction == null || Event.current.type != EventType.Repaint) return;
        DrawRealmFlag(slot, FactionRegistry.BannerIndex(faction));
    }

    private static void DrawRealmFlag(Rect slot, int index)
    {
        int page = index / 24, row = index % 24 / 6, col = index % 6;
        var sheet = realmFlags[page];
        if (!sheet)
        {
            sheet = realmFlags[page] = Resources.Load<Texture2D>("UI/RealmBanners" + (page + 1));
            if (!sheet) return;
        }
        float height = Mathf.Round(Mathf.Min(slot.height, slot.width * 1.45f));
        float width = Mathf.Round(height * .69f);
        var dest = new Rect(Mathf.Round(slot.center.x - width / 2), Mathf.Round(slot.center.y - height / 2), width, height);
        var source = Rect.MinMaxRect(flagX[page, col] + 2, flagY[row] + 1, flagX[page, col + 1] - 2, flagY[row + 1] - 2);
        DrawCutout(dest, sheet, source);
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
        float width = Mathf.Clamp(marker.width * (city ? 0.35f : 0.27f), city ? 12f : 9f, city ? 30f : 22f);
        float x = left ? marker.x : marker.xMax - width;
        DrawFactionBanner(new Rect(x, marker.y, width, width * 1.45f), faction);
    }
}
