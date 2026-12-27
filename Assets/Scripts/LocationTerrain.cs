using System;

// 位与 TerrainType 一一对应。湖泊允许水上建筑，深水不可用。
[Flags]
public enum LocationTerrain
{
    None = 0,
    Lake = 1 << (int)TerrainType.ShallowWater,
    Plains = 1 << (int)TerrainType.Plains,
    Forest = 1 << (int)TerrainType.Forest,
    Hills = 1 << (int)TerrainType.Hills,
    Mountains = 1 << (int)TerrainType.Mountains,
    Marsh = 1 << (int)TerrainType.Marsh,
    Desert = 1 << (int)TerrainType.Desert,
    DesertHills = 1 << (int)TerrainType.DesertHills,
    Oasis = 1 << (int)TerrainType.Oasis,
    Garden = 1 << (int)TerrainType.Garden,
    Snow = 1 << (int)TerrainType.Snow,
    SnowHills = 1 << (int)TerrainType.SnowHills,
    SnowMountains = 1 << (int)TerrainType.SnowMountains,

    Open = Plains | Desert | Snow,
    Woods = Forest | Garden,
    Wetlands = Marsh | Oasis,
    HillTypes = Hills | DesertHills | SnowHills,
    Peaks = Mountains | SnowMountains,
    Highlands = HillTypes | Peaks,
    AllLand = Open | Woods | Wetlands | Highlands
}

public static class LocationTerrainRules
{
    public static bool Allows(this LocationTerrain mask, TerrainType terrain) =>
        (mask & (LocationTerrain)(1 << (int)terrain)) != 0;

    public static LocationTerrain For(WorldLocationType type) => type switch
    {
        WorldLocationType.City => LocationTerrain.Plains | LocationTerrain.Woods | LocationTerrain.Hills |
                                  LocationTerrain.Snow | LocationTerrain.Desert,
        WorldLocationType.Ruins or WorldLocationType.Fortress or WorldLocationType.AncientSite
            or WorldLocationType.Camp => LocationTerrain.AllLand,
        // 冒险地点和采集点由各自的定义指定。
        _ => LocationTerrain.None
    };
}
