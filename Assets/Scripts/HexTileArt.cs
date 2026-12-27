using System.Collections.Generic;
using UnityEngine;
using T = TerrainType;
using K = CityBuildingKind;

// 地图、缩略图和地形测试使用同一张原画。小角标和菜单图标仍走独立的 UI 图集。
internal sealed class HexTileArt
{
    internal const string Root="Images/plot/HexTiles/";
    private enum Group { Building, Feature, Gather, City, Camp, Site, Landmark }
    private readonly Dictionary<(Group,int,T),Texture2D> cache=new();

    internal static string Climate(T ground) => ground switch
    {
        T.Snow or T.SnowHills or T.SnowMountains => "_Snow",
        T.Desert or T.DesertHills or T.Oasis => "_Desert",
        T.ShallowWater => "_Lake",
        _ => ""
    };

    private static string BuildingName(int index,T ground)
    {
        string suffix=Climate(ground);
        if (index<0) return "Buildings/Construction"+(suffix=="_Lake" ? "" : suffix);
        K k=(K)index;
        bool variant=suffix switch
        {
            "_Snow" => k is K.RelicWorks or K.BorderPost or K.StarTower or K.SiteMonastery or
                K.SiteMine or K.SiteHunter or K.SiteDwarfExpedition or K.SiteMercenaryCamp,
            "_Desert" => k is K.GemWorks or K.FrontierFort or K.StarTower or K.Academy or
                K.SiteWindmill or K.SiteSurvey or K.SiteWanderer or K.SiteMercenaryCamp,
            "_Lake" => k is K.GemWorks or K.GeologyHall or K.Manor or K.Hospice or
                K.MerchantFair or K.SiteWatermill or K.SiteExchange or K.SiteMonastery,
            _ => false
        };
        return "Buildings/"+k+((variant || (k>=K.OreWorks && k<=K.SpiritWorks)) ? suffix : "");
    }

    private static string FeatureName(K k,T ground)
    {
        string suffix=ground switch
        {
            T.Forest when k==K.HideWorks => "_Forest",
            T.Marsh when k==K.HideWorks => "_Marsh",
            T.Snow when k is K.OreWorks or K.SpiritWorks or K.RelicWorks or K.StarTower => "_Snow",
            T.Desert when k is K.BoneWorks or K.GemWorks or K.StarTower or K.Academy => "_Desert",
            T.ShallowWater when k is K.GemWorks or K.SpiritWorks or K.MerchantFair or K.GeologyHall or K.Manor or K.Hospice => "_Lake",
            _ => ""
        };
        return "Features/"+k+suffix;
    }

    private Texture2D Get(Group group,int id,T ground)
    {
        var key=(group,id,ground);
        if (cache.TryGetValue(key,out var art)) return art;
        string path=group switch
        {
            Group.Building => BuildingName(id,ground),
            Group.Feature => FeatureName((K)id,ground),
            Group.Gather => "Gather/"+(GatheringResourceType)id,
            Group.City => "Locations/City_"+(SettlementRace)id+Climate(ground),
            Group.Camp => "Locations/Camp_"+(UnitRace)id,
            Group.Site => "Locations/"+(SiteKind)id,
            _ => "Locations/"+(WorldLocationType)id
        };
        return cache[key]=ProceduralWorldGenerator.CreateMapTile(path,ground);
    }

    internal Texture2D Building(CityBuilding b,T t) =>
        Get(Group.Building,b.level==0 || b.marker?.construction!=null ? -1 : (int)b.kind,t);
    internal Texture2D Feature(K kind,T t) => Get(Group.Feature,(int)kind,t);
    internal Texture2D Gather(GatheringResourceType type,T t) => Get(Group.Gather,(int)type,t);
    internal Texture2D City(SettlementRace race,T t) => Get(Group.City,(int)race,t);
    internal Texture2D Camp(UnitRace race,T t) => Get(Group.Camp,(int)race,t);
    internal Texture2D Landmark(WorldLocationType type,T t) => Get(Group.Landmark,(int)type,t);
    internal Texture2D Site(SiteKind kind,T t)
    {
        if (kind is SiteKind.Observatory or SiteKind.Gate or SiteKind.Abyss or SiteKind.Dungeon)
            return Get(Group.Site,(int)kind,t);
        foreach (var plan in CityBuildingPlan.All)
            if (plan.Artwork==kind) return Get(Group.Building,(int)plan.kind,t);
        throw new System.ArgumentOutOfRangeException(nameof(kind));
    }

    internal void Dispose()
    {
        foreach (var art in cache.Values)
            if (Application.isPlaying) Object.Destroy(art);
            else Object.DestroyImmediate(art);
        cache.Clear();
    }
}
