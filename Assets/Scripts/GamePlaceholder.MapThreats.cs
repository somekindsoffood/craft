using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private static readonly string[] outlookNames =
        { "完败", "被碾压", "劣势", "略微劣势", "势均力敌", "略微优势", "优势", "碾压", "完胜" };
    // MapBadges 的上排按用途排列，下排按我方战力从完败到完胜排列。
    private enum LocationSymbol { Camp, Economy, Resource, Dungeon, Visit, Production, Recruit, Merchant, Wonder }
    private static readonly string[] symbolNames =
        { "野怪营地", "经济收益", "资源采集", "地下城", "探索访问", "生产加工", "驻军招募", "商人交易", "奇观" };
    private Texture2D mapBadges;
    private string mapBadgeHint;
    private long fieldPower, heroPower;

    internal static int Outlook(long own, long enemy)
    {
        if (enemy <= 0) return 8;
        double ratio = (double)own / enemy;
        return ratio < 1.0 / 3 ? 0 : ratio < .5 ? 1 : ratio < 1.0 / 1.4 ? 2 :
            ratio < 1.0 / 1.1 ? 3 : ratio <= 1.1 ? 4 : ratio <= 1.4 ? 5 :
            ratio <= 2 ? 6 : ratio <= 3 ? 7 : 8;
    }

    private readonly HashSet<Vector2Int> guardTiles = new();
    private readonly List<(Rect bounds,long power,bool dungeon)> locationThreats = new();
    private static long StagePower(AdventureSite.DungeonStage stage)
    {
        long power = stage.enemyHero?.CombatPower ?? 0;
        foreach (var unit in stage.guards) power += unit.EstimateFormationPower(unit.formationCount);
        return power;
    }

    private void DrawThreatLabels(Rect viewport)
    {
        if (Event.current.type != EventType.Repaint) return;
        foreach (var entry in locationThreats)
            DrawOutlook(entry.bounds,entry.power,entry.dungeon);
        foreach (var marker in mapTeamMarkers)
        {
            if (marker.slot >= MaxTeamMarkers || !marker.bounds.Overlaps(viewport) ||
                marker.warband?.CanFight != true) continue;
            if (marker.warband.faction?.IsEnemy(FactionRegistry.PlayerFactionId) == true)
                DrawOutlook(marker.bounds,NpcPolicy.Power(marker.warband));
            else DrawPeace(marker.bounds);
        }
    }

    private void MeasureActiveTeam()
    {
        mapBadgeHint = null;
        guardTiles.Clear();
        locationThreats.Clear();
        fieldPower = heroPower = 0;
        if (activeTeam == null) return;
        foreach (var hero in activeTeam.Characters.Members)
            if (hero.CanFight) heroPower += hero.CombatPower;
        fieldPower = heroPower;
        foreach (var unit in activeTeam.Units.Members)
            if (unit.IsAlive && !unit.IsInjured && unit.formationCount > 0)
                fieldPower += unit.EstimateFormationPower(unit.formationCount);
    }

    private static LocationSymbol SymbolFor(WorldLocation location)
    {
        if (location.camp != null) return LocationSymbol.Camp;
        if (location.gathering != null) return LocationSymbol.Resource;
        var plan = location.construction?.Plan ?? location.building?.Plan;
        if (plan != null)
        {
            if (plan.Economy) return LocationSymbol.Economy;
            if (plan.Production) return LocationSymbol.Production;
            if (plan.Wonder) return LocationSymbol.Wonder;
            if (plan.kind == CityBuildingKind.Barracks) return LocationSymbol.Recruit;
        }
        var site = location.site;
        if (site == null) return LocationSymbol.Visit;
        if (site.kind is SiteKind.Dungeon or SiteKind.Abyss) return LocationSymbol.Dungeon;
        if (site.IsYield) return LocationSymbol.Economy;
        if (site.IsMerchant) return LocationSymbol.Merchant;
        if (site.IsRecruitment) return LocationSymbol.Recruit;
        if (site.kind == SiteKind.Refinery) return LocationSymbol.Production;
        return AdventureSite.IsWonder(site.kind) ? LocationSymbol.Wonder : LocationSymbol.Visit;
    }

    private void DrawMapSymbol(Rect bounds, int column, bool battle)
    {
        mapBadges ??= Resources.Load<Texture2D>("UI/MapBadges");
        var uv = new Rect(column / 9f, battle ? 0 : .5f, 1f / 9, .5f);
        GUI.DrawTextureWithTexCoords(bounds, mapBadges, uv, true);
    }

    private void DrawMapBadgeHint(Rect viewport)
    {
        if (Event.current.type != EventType.Repaint || mapBadgeHint == null || MapOverlayOpen ||
            activeBottomTab >= 0 || PointerOverMapPopup(guiMousePosition)) return;
        Vector2 mouse = guiMousePosition;
        float x = mouse.x + 126 <= viewport.width ? mouse.x + 20 : mouse.x - 124;
        var tip = PixelRect(x, Mathf.Clamp(mouse.y - 12, 2, viewport.height - 26), 104, 24);
        PartySkin.Fill(tip, new Color32(31, 24, 18, 244), 5);
        GUI.Label(tip, mapBadgeHint, mapLabelStyle);
    }

    private void DrawPeace(Rect marker)
    {
        float size = Mathf.Clamp(marker.width * .5f, 18, 30);
        var badge = new Rect(marker.center.x-size/2,marker.yMax-size*.2f,size,size*.7f);
        PartySkin.Fill(badge, new Color32(22,61,58,239),5);
        var matrix = GUI.matrix;
        var color = new Color32(255,221,154,255);
        void Stroke(float x,float y,float w,float h,float angle,Color tint)
        {
            var r = new Rect(badge.x+x*size,badge.y+y*size,w*size,h*size);
            GameUi.RotateAt(angle,r.center);
            PartySkin.Fill(r,tint,1);
            GUI.matrix = matrix;
        }
        Stroke(.06f,.20f,.18f,.32f,23,Color.white);
        Stroke(.76f,.20f,.18f,.32f,-23,Color.white);
        Stroke(.22f,.24f,.48f,.24f,30,color);
        Stroke(.41f,.21f,.36f,.22f,-24,color);
        Stroke(.35f,.23f,.24f,.11f,-35,PartySkin.Teal);
        Stroke(.34f,.18f,.26f,.09f,-35,Color.white);
        if (badge.Contains(guiMousePosition)) mapBadgeHint = "非敌对势力";
    }

    private void DrawOutlook(Rect marker, long power, bool heroesOnly = false)
    {
        if (power <= 0) return;
        int level = Outlook(heroesOnly ? heroPower : fieldPower, power);
        float size = Mathf.Clamp(Mathf.Round(marker.width * .40f), 11, 21);
        // 始终先对相对位移取整，避免奇偶列交替将徽标向左或向右偏移。
        var badge = new Rect(marker.x + Mathf.Floor((marker.width - size) / 2),
            marker.yMax - Mathf.Round(size * .18f), size, size);
        DrawMapSymbol(badge, level, true);
        if (badge.Contains(guiMousePosition)) mapBadgeHint = outlookNames[level];
    }

    private void DrawLocationBadge(WorldLocation loc, Rect marker, bool overview)
    {
        if (Event.current.type != EventType.Repaint || loc.IsSettlement) return;
        LocationSymbol symbol = SymbolFor(loc);
        float size = overview ? Mathf.Clamp(Mathf.Round(marker.width * .46f), 8, 17)
                              : Mathf.Clamp(Mathf.Round(marker.width * .37f), 10, 24);
        // 据点的旗帜在右侧，野怪驻军的旗帜在左侧。
        bool left = loc.camp == null && loc.site == null && LocationFaction(loc) != null;
        float x = left ? marker.x : marker.xMax;
        var badge = PixelRect(x - size * (left ? .25f : .75f), marker.y + size * .12f, size, size);
        DrawMapSymbol(badge, (int)symbol, false);
        if (!overview && badge.Contains(guiMousePosition)) mapBadgeHint = symbolNames[(int)symbol];
        if (TrackedSite(loc.gathering?.Definition))
            DrawPin(new Rect(marker.center.x-9,marker.y+1,18,18));
        if (overview) return;
        var stage = loc.site?.CurrentStage;
        if (stage == null && loc.events?.Pending is not (LocationEventKind.Attack or LocationEventKind.GuardedCache)) return;
        guardTiles.Add(loc.tile);
        foreach (var team in playerTeams.Teams)
            if (team.IsDeployed && team.currentTile == loc.tile && !team.isMoving)
                marker.y += Mathf.Max(0,TeamMarkerRect(marker.center,marker.width/.92f,true).height-marker.height);
        locationThreats.Add((marker,stage == null ? loc.events.GuardPower : StagePower(stage),stage != null));
    }

    // 每座营地只有一支独立哨队。战斗中的哨队暂时移出地图，仍占用名额。
    private int wildPatrolDay = -1;
    private void DispatchScouts()
    {
        if (campManager == null || wildPatrolDay == BuildingDay) return;
        wildPatrolDay = BuildingDay;
        foreach (var home in world.locations)
        {
            var camp = home.camp;
            if (camp == null || camp.isEngaged ||
                mapWarbands.Exists(a => a.homeLocation == home) ||
                battleEncounters.Exists(e => e.SourceWarband?.homeLocation == home)) continue;
            var scout = new MapWarband(camp.id + "_scout",FactionRegistry.Wild,home.tile,"营地巡逻兵")
            {
                isPatrolSquad = true, homeLocation = home, displayPosition = TileCenter(home.tile)
            };
            foreach (var template in UnitRegistry.Units)
            {
                if (template.rank != 1 || template.race != camp.definition.race) continue;
                var soldier = template.Copy();
                soldier.id += "@" + scout.id;
                soldier.formationCount = Mathf.Min(3,soldier.maxFormationCount);
                scout.TryAddUnit(soldier);
                break;
            }
            if (!scout.CanFight) continue;
            WanderNearCamp(scout);
            if (!scout.patrolStepActive) continue;
            scout.tile = scout.patrolToTile;
            StopMarch(scout);
            mapWarbands.Add(scout);
        }
    }

    private void WanderNearCamp(MapWarband scout)
    {
        int choices = 0;
        Vector2Int target = scout.tile;
        foreach (var dir in GetNeighborDirections(scout.tile.x))
        {
            var t = scout.tile + dir;
            if (t.x < 0 || t.y < 0 || t.x >= world.width || t.y >= world.height ||
                NpcPolicy.Distance(scout.homeLocation.tile,t) > 3 ||
                ProceduralWorldGenerator.IsWater(world.terrain[t.y * world.width + t.x]) ||
                world.locations.Exists(l => l.tile == t) || mapWarbands.Exists(b => b.tile == t)) continue;
            if (patrolRandom.Next(++choices) == 0) target = t;
        }
        if (choices == 0) { scout.patrolIdleUntil = worldTimeSeconds + 4; return; }
        scout.patrolPath.Add(target);
        PatrolBeginStep(scout);
    }
}
