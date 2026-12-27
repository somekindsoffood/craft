using UnityEngine;

// 只描述在地块上可见的内容。渲染器不读取未探索的地点或改变存档数据。
internal readonly struct MapModel
{
    internal enum Shape { None, City, Building, Construction, Camp, Site, Landmark, Feature, Gather, Dungeon }
    internal readonly Shape shape;
    internal readonly int id, level;
    internal bool HasModel => shape != Shape.None;
    private MapModel(Shape shape, int id = 0, int level = 1)
        => (this.shape, this.id, this.level) = (shape, id, level);

    internal static MapModel City(SettlementRace race) => new(Shape.City, (int)race);
    internal static MapModel Building(CityBuildingKind kind, int level = 1) => new(Shape.Building, (int)kind, level);
    internal static MapModel Construction => new(Shape.Construction);
    internal static MapModel Camp(UnitRace race) => new(Shape.Camp, (int)race);
    internal static MapModel Dungeon(DungeonTheme theme) => new(Shape.Dungeon,(int)theme);
    internal static MapModel Site(SiteKind kind) => new(Shape.Site, (int)kind);
    internal static MapModel Landmark(WorldLocationType type) => new(Shape.Landmark, (int)type);
    internal static MapModel Feature(CityBuildingKind kind) => new(Shape.Feature, (int)kind);
    internal static MapModel Gather(GatheringResourceType kind) => new(Shape.Gather, (int)kind);

    internal bool Same(MapModel other) => shape == other.shape && id == other.id && level == other.level;
}

public sealed partial class GamePlaceholder
{
    private MapScene3D mapScene;
    private bool drawing3D;

    private MapModel ModelFor(WorldLocation place)
    {
        if (IsFoundation(place) || place.construction != null) return MapModel.Construction;
        if (place.building is { } b) return MapModel.Building(b.kind,b.level);
        if (place.IsSettlement) return MapModel.City(place.race);
        if (place.gathering?.Definition is { } node) return MapModel.Gather(node.resourceType);
        if (place.camp?.definition is { } camp) return MapModel.Camp(camp.race);
        if (place.site?.kind == SiteKind.Dungeon) return MapModel.Dungeon(place.site.Theme);
        if (place.site != null) return MapModel.Site(place.site.kind);
        return MapModel.Landmark(place.type);
    }

    private bool DrawWorld3D(Rect map, Rect viewport)
    {
        if (!MapScene3D.Enabled) return false;
        if (mapScene?.World != world)
        {
            mapScene?.Dispose();
            mapScene = new MapScene3D(world);
        }
        mapScene.Begin();
        if (gallery != null)
        {
            foreach (var pair in gallery.models) mapScene.Place(pair.Key, pair.Value);
        }
        else
        {
            foreach (var place in world.locations)
                if (ShowLocation(place)) mapScene.Place(place.tile, ModelFor(place));
            if (exploration != null)
                foreach (var info in lastSeen.Values)
                    if (!Visible(info.tile))
                        mapScene.Place(info.tile, info.type switch
                        {
                            WorldLocationType.City => MapModel.City(info.race),
                            WorldLocationType.CityBuilding => info.level>0
                                ? MapModel.Building(info.kind,info.level) : MapModel.Construction,
                            WorldLocationType.Gathering when info.resource.HasValue => MapModel.Gather(info.resource.Value),
                            _ => MapModel.Landmark(info.type)
                        });
        }
        if (DistrictMode || gallery != null)
            foreach (var (tile,kind,occupied) in plotFeatures)
                if (!occupied) mapScene.Place(tile, MapModel.Feature(kind));
        return mapScene.Draw(map,viewport);
    }
}
