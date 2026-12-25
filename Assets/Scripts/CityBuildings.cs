using System;
using System.Collections.Generic;
using UnityEngine;
using T = LocationTerrain;

public enum CityBuildingKind
{
    Farm, Forest, Caravan, Pasture, Mine, Workshop, Leather, Altar,
    Guild, Barracks, Exchange, Auction, Furnace, Anvil, Mirror, Arena,
    SiteWatermill, SiteWindmill, SiteMine, SiteWanderer, SiteBlackMarket, SiteGoblin, SiteJeweler, SiteBlueprint, SiteExchange, SiteRefinery, SiteCaravan, SiteDwarfExpedition, SiteElfRetreat, SiteHumanExiles, SiteMercenaryCamp, SitePost, SiteWatchtower, SiteSurvey, SiteHunter, SiteMonastery,
    OreWorks, BoneWorks, HideWorks, SpiritWorks, GemWorks, RelicWorks,
    BorderPost, FrontierFort, MerchantFair, StarTower, GeologyHall, Manor, Hospice, Academy
}

public sealed class CityBuildingPlan
{
    public readonly CityBuildingKind kind;
    public readonly T terrain;
    public readonly string[] names;
    public readonly string service;
    public readonly ItemType[] materials;
    public bool Economy => kind <= CityBuildingKind.Pasture ||
        kind is CityBuildingKind.SiteWindmill or CityBuildingKind.SiteWanderer or CityBuildingKind.SiteCaravan or CityBuildingKind.SitePost;
    public bool Industry => kind >= CityBuildingKind.OreWorks && kind <= CityBuildingKind.RelicWorks;
    public bool Facility => kind >= CityBuildingKind.BorderPost ||
        kind is CityBuildingKind.Guild or CityBuildingKind.SiteMercenaryCamp or CityBuildingKind.Barracks;
    public bool Estate => Industry || Facility;
    public bool Production => Industry || materials.Length > 0;
    public bool Available(bool districts) => districts ? Industry || !Production : !DistrictOnly;
    public bool Wonder => kind >= CityBuildingKind.Exchange && kind <= CityBuildingKind.Arena;
    public bool DistrictOnly => kind > CityBuildingKind.Arena;
    public SiteKind? Artwork => kind switch
    {
        CityBuildingKind.BorderPost => SiteKind.Watchtower,
        CityBuildingKind.FrontierFort => SiteKind.DwarfExpedition,
        CityBuildingKind.MerchantFair => SiteKind.Exchange,
        CityBuildingKind.StarTower => SiteKind.Observatory,
        CityBuildingKind.GeologyHall => SiteKind.Survey,
        CityBuildingKind.Manor => SiteKind.Windmill,
        CityBuildingKind.Hospice => SiteKind.Monastery,
        CityBuildingKind.Academy => SiteKind.Blueprint,
        CityBuildingKind.OreWorks => SiteKind.Mine,
        CityBuildingKind.BoneWorks => SiteKind.Refinery,
        CityBuildingKind.HideWorks => SiteKind.Hunter,
        CityBuildingKind.SpiritWorks => SiteKind.Monastery,
        CityBuildingKind.GemWorks => SiteKind.Jeweler,
        CityBuildingKind.RelicWorks => SiteKind.ElfRetreat,
        CityBuildingKind.SiteWatermill => SiteKind.Watermill,
        CityBuildingKind.SiteWindmill => SiteKind.Windmill,
        CityBuildingKind.SiteMine => SiteKind.Mine,
        CityBuildingKind.SiteWanderer => SiteKind.Wanderer,
        CityBuildingKind.SiteBlackMarket => SiteKind.BlackMarket,
        CityBuildingKind.SiteGoblin => SiteKind.Goblin,
        CityBuildingKind.SiteJeweler => SiteKind.Jeweler,
        CityBuildingKind.SiteBlueprint => SiteKind.Blueprint,
        CityBuildingKind.SiteExchange => SiteKind.Exchange,
        CityBuildingKind.SiteRefinery => SiteKind.Refinery,
        CityBuildingKind.SiteCaravan => SiteKind.Caravan,
        CityBuildingKind.SiteDwarfExpedition => SiteKind.DwarfExpedition,
        CityBuildingKind.SiteElfRetreat => SiteKind.ElfRetreat,
        CityBuildingKind.SiteHumanExiles => SiteKind.HumanExiles,
        CityBuildingKind.SiteMercenaryCamp => SiteKind.MercenaryCamp,
        CityBuildingKind.SitePost => SiteKind.Post,
        CityBuildingKind.SiteWatchtower => SiteKind.Watchtower,
        CityBuildingKind.SiteSurvey => SiteKind.Survey,
        CityBuildingKind.SiteHunter => SiteKind.Hunter,
        CityBuildingKind.SiteMonastery => SiteKind.Monastery,
        _ => null
    };
    public bool UsesSlot => !Wonder && kind != CityBuildingKind.Barracks;

    private CityBuildingPlan(CityBuildingKind kind, T terrain, string names, string service, params ItemType[] materials)
    {
        this.kind = kind;
        this.terrain = terrain;
        this.names = names.Split('/');
        this.service = service;
        this.materials = materials;
    }

    public static readonly CityBuildingPlan[] All =
    {
        new(CityBuildingKind.Farm, T.Plains | T.Garden, "农庄/丰饶庄园/黄金麦田", "提高本城繁荣度"),
        new(CityBuildingKind.Forest, T.Forest | T.Marsh, "林场/林间庄园/翠林商埠", "提高本城繁荣度"),
        new(CityBuildingKind.Caravan, T.Desert | T.DesertHills | T.Oasis, "商队驿馆/沙海集市/黄金商路", "提高本城繁荣度"),
        new(CityBuildingKind.Pasture, T.Hills | T.Peaks | T.Snow | T.SnowHills, "山地牧场/山麓庄园/云岭牧都", "提高本城繁荣度"),
        new(CityBuildingKind.Mine, T.Highlands, "矿场/深岩矿井/地心矿都", "供应矿物、魔石、原石和少量宝石", ItemType.Mineral, ItemType.MagicStone),
        new(CityBuildingKind.Workshop, T.Plains | T.Woods | T.Hills, "工匠作坊/精工工坊/百匠工坊", "供应木材、骨质和加工材料", ItemType.Wood, ItemType.Bone),
        new(CityBuildingKind.Leather, T.Plains | T.Forest | T.Snow | T.Oasis, "制革坊/织锦工坊/华饰工坊", "供应皮革、毛绒和装饰品", ItemType.Leather, ItemType.Fur),
        new(CityBuildingKind.Altar, T.Marsh | T.Desert | T.Garden | T.SnowMountains | T.Oasis, "秘法祭坛/秘法圣所/灵魂圣殿", "供应血液、灵魂和符文", ItemType.Blood, ItemType.Soul),
        new(CityBuildingKind.Guild, T.Plains | T.Woods | T.Hills | T.Oasis, "冒险者公会/冒险者公会Ⅱ/冒险者公会Ⅲ", "领主大厅额外发布两份公会委托，每城一座"),
        new(CityBuildingKind.Barracks, T.AllLand, "军营", "由所属城市派兵驻守"),
        new(CityBuildingKind.Exchange, T.Plains | T.Garden | T.Oasis, "万国商会", "繁荣度 +400，每日供应四件装备，每批加售两组材料"),
        new(CityBuildingKind.Auction, T.Plains | T.Garden | T.Hills, "世界拍卖厅", "定期举行拍卖会"),
        new(CityBuildingKind.Furnace, T.Peaks | T.DesertHills, "熔山巨炉", "将普通品质的基础材料提升到完美品质"),
        new(CityBuildingKind.Anvil, T.Peaks, "苍穹铁砧", "装备强化点 +1，每件限一次"),
        new(CityBuildingKind.Mirror, T.Garden | T.Oasis | T.Hills, "镜光塔", "原石三项属性各随机 +1–30，每颗限一次"),
        new(CityBuildingKind.Arena, T.Plains | T.Desert | T.Hills, "大竞技场", "五场挑战 · 每场随机 1v1、2v2 或 3v3，赛后恢复，可暂离补员或提前领奖"),
        new(CityBuildingKind.SiteWatermill, T.Plains | T.Lake, "水车", "供应木材", ItemType.Wood),
        new(CityBuildingKind.SiteWindmill, T.Plains | T.Hills | T.Desert, "风车磨坊", "提高本城繁荣度"),
        new(CityBuildingKind.SiteMine, T.Hills | T.Mountains | T.Snow, "废弃矿井", "供应矿物", ItemType.Mineral),
        new(CityBuildingKind.SiteWanderer, T.Plains | T.Desert, "自由市集", "提高本城繁荣度"),
        new(CityBuildingKind.SiteBlackMarket, T.Marsh | T.Hills, "地下黑市", "供应成品装备"),
        new(CityBuildingKind.SiteGoblin, T.Hills | T.Marsh, "地精工坊", "供应木材、加工材料", ItemType.Wood),
        new(CityBuildingKind.SiteJeweler, T.Mountains | T.Lake | T.Desert, "宝石工坊", "供应魔石、原石或宝石", ItemType.MagicStone),
        new(CityBuildingKind.SiteBlueprint, T.Forest | T.Snow | T.Hills, "古代藏书阁", "探索发现数+1"),
        new(CityBuildingKind.SiteExchange, T.Plains | T.Lake | T.Desert, "地区材料交易所", "供应矿物、木材", ItemType.Mineral, ItemType.Wood),
        new(CityBuildingKind.SiteRefinery, T.Marsh | T.Lake | T.Mountains, "炼金工坊", "供应血液、加工材料", ItemType.Blood),
        new(CityBuildingKind.SiteCaravan, T.Desert | T.Hills | T.Plains, "商队货栈", "提高本城繁荣度"),
        new(CityBuildingKind.SiteDwarfExpedition, T.Mountains | T.Snow, "矮人铸造坊", "供应矿物、加工材料", ItemType.Mineral),
        new(CityBuildingKind.SiteElfRetreat, T.Forest | T.Lake, "精灵工艺所", "供应木材、装饰品", ItemType.Wood),
        new(CityBuildingKind.SiteHumanExiles, T.Plains | T.Hills, "王国军械库", "供应成品装备"),
        new(CityBuildingKind.SiteMercenaryCamp, T.Plains | T.Desert | T.Snow, "雇佣兵营地/雇佣兵营地Ⅱ/雇佣兵营地Ⅲ", "花费金币招募随机编队"),
        new(CityBuildingKind.SitePost, T.Plains | T.Forest | T.Snow, "驿站", "提高本城繁荣度"),
        new(CityBuildingKind.SiteWatchtower, T.Hills | T.Mountains, "瞭望塔", "探索发现数+1"),
        new(CityBuildingKind.SiteSurvey, T.Mountains | T.Desert, "地质勘探站", "供应魔石、矿物", ItemType.MagicStone, ItemType.Mineral),
        new(CityBuildingKind.SiteHunter, T.Forest | T.Snow | T.Marsh, "猎人小屋", "供应皮革、毛绒", ItemType.Leather, ItemType.Fur),
        new(CityBuildingKind.SiteMonastery, T.Snow | T.Lake | T.Forest, "修道院", "供应灵魂、符文", ItemType.Soul),
        new(CityBuildingKind.OreWorks, T.AllLand | T.Lake, "矿木场/山林工场/深岩工场/山林矿都", "主产矿物、木材，副产魔石、灵魂", ItemType.Mineral, ItemType.Wood),
        new(CityBuildingKind.BoneWorks, T.AllLand | T.Lake, "兽骨工坊/猎骨工坊/巨兽工坊/古兽殿堂", "主产骨骼、血液，副产矿物、木材", ItemType.Bone, ItemType.Blood),
        new(CityBuildingKind.HideWorks, T.AllLand | T.Lake, "狩猎场/林间猎场/霜原猎场/王家猎苑", "主产皮革、毛皮，副产骨骼、血液", ItemType.Leather, ItemType.Fur),
        new(CityBuildingKind.SpiritWorks, T.AllLand | T.Lake, "引灵塔/聚灵塔/星辉塔/万灵之塔", "主产魔石、灵魂，副产皮革、毛皮", ItemType.MagicStone, ItemType.Soul),
        new(CityBuildingKind.GemWorks, T.Mountains | T.Hills | T.Lake | T.Desert, "宝石工坊/宝石工场/辉石工坊/群星工坊", "限宝石矿 · 主产原石、加工材料，副产矿物、魔石"),
        new(CityBuildingKind.RelicWorks, T.Plains | T.Forest | T.Marsh | T.Snow, "古纹工坊/刻纹工坊/铭文工坊/秘纹圣所", "限远古遗址 · 主产装饰品、升星卷轴，副产符文、灵魂"),
        new(CityBuildingKind.BorderPost, T.Forest | T.Hills | T.Mountains | T.Snow, "边界哨所/边界哨所Ⅱ/边界哨所Ⅲ", "提高普通与精英巡逻队的刷新概率"),
        new(CityBuildingKind.FrontierFort, T.Plains | T.Hills | T.Desert | T.Marsh, "戍卫要塞/戍卫要塞Ⅱ/戍卫要塞Ⅲ", "提高普通与精英营地的刷新概率"),
        new(CityBuildingKind.MerchantFair, T.Lake, "行商集会/行商集会Ⅱ/行商集会Ⅲ", "本地区玩家和领主的产业产量 +10% / +20% / +30%"),
        new(CityBuildingKind.StarTower, T.Plains | T.Desert | T.Snow, "星象观测所/星象观测所Ⅱ/星象观测所Ⅲ", "每回合 10% / 15% / 20% 概率获得事件加速卷"),
        new(CityBuildingKind.GeologyHall, T.Mountains | T.Lake | T.Marsh, "地脉勘探所/地脉勘探所Ⅱ/地脉勘探所Ⅲ", "新资源点有 10% / 20% / 30% 概率提升一级丰度"),
        new(CityBuildingKind.Manor, T.Plains | T.Forest | T.Lake, "庄园/庄园Ⅱ/庄园Ⅲ", "金币维护费降低 5% / 10% / 15%"),
        new(CityBuildingKind.Hospice, T.Forest | T.Lake | T.Marsh, "圣泉疗养院/圣泉疗养院Ⅱ/圣泉疗养院Ⅲ", "提高英雄和普通编队的回合恢复"),
        new(CityBuildingKind.Academy, T.Desert | T.Plains | T.Forest, "学院/学院Ⅱ/学院Ⅲ", "每回合 1% / 2% / 3% 概率获得工匠技能卷轴"),
    };

    public static readonly string[] TerrainNames =
        { "深水","湖泊","平原","森林","丘陵","山脉","沼泽","沙漠","沙漠丘陵","绿洲","花园","雪地","雪丘陵","雪山" };
    public string TerrainLabel => TerrainText(false);
    public string TerrainText(bool districts)
    {
        if (terrain == T.AllLand) return "全部陆地";
        var names = new List<string>();
        for (int i = 0; i < TerrainNames.Length; i++)
        {
            var type = (TerrainType)i;
            if (districts && type is TerrainType.DesertHills or TerrainType.Oasis or TerrainType.Garden
                or TerrainType.SnowHills or TerrainType.SnowMountains) continue;
            if (terrain.Allows(type)) names.Add(TerrainNames[i]);
        }
        return string.Join("、", names) + (districts && LandIndustry.RequiresFeature(kind)
            ? "  ·  需要" + LandIndustry.FeatureName(kind) : "");
    }

    public int Prosperity(int level) => kind == CityBuildingKind.Exchange ? 400 :
        !Economy ? 0 : level == 1 ? 80 : level == 2 ? 180 : 300;
    public int Unlock(int level) => Industry && level == 4 ? 1500 : Wonder ? 1200 : level == 3 ? 1000 : level == 2 ? 800 : 0;
    public int Price(int level) => Industry && level == 4 ? 3600 : Wonder ? 12000 : level == 3 ? 1800 : level == 2 ? 900 : 450;
}

// 只保存坐标和运行数据。城市、所属势力以及地图标记在地图重建后重新关联。
[Serializable]
public sealed class CityBuilding
{
    public CityBuildingKind kind;
    public int x, y, level = 1;
    public int nextDay;
    public GameUnit garrison;
    [NonSerialized] public WorldLocation city, marker;
    public CityBuildingPlan Plan => CityBuildingPlan.All[(int)kind];
    public Vector2Int Tile => new(x, y);
    public string Name => Plan.names[level - 1];
    public const int ProsperityPerSlot = 400;
    public static int Limit(WorldLocation city) => Math.Max(0, city.prosperity / ProsperityPerSlot);
    public static int Used(WorldLocation city)
    {
        int count = 0;
        foreach (var b in city.buildings) if (b.Plan.UsesSlot) count++;
        return count;
    }
    public static int Level(WorldLocation city,CityBuildingKind kind)
    {
        int level=0;
        if(city!=null) foreach(var b in city.buildings) if(b.kind==kind) level=Math.Max(level,b.level);
        return level;
    }
    public static bool Has(WorldLocation city, CityBuildingKind kind) => city.buildings.Exists(b => b.kind == kind);

    public static bool InRegion(GeneratedWorld world, WorldLocation city, Vector2Int tile)
    {
        if (city?.IsSettlement != true || tile.x < 0 || tile.y < 0 || tile.x >= world.width || tile.y >= world.height)
            return false;
        int index = world.regionOwner[tile.y * world.width + tile.x];
        return index >= 0 && index < world.regionCities.Count && world.regionCities[index] == city;
    }

    public static string Restriction(GeneratedWorld world, WorldLocation city, CityBuildingPlan plan, CityBuilding upgrade = null)
    {
        if (city?.IsSettlement != true) return "缺少所属城市";
        int level = 1;
        if (upgrade != null)
        {
            if (upgrade.Plan != plan || !city.buildings.Contains(upgrade)) return "建筑不属于本城";
            level = upgrade.level + 1;
            if (plan.Facility && !ProceduralWorldGenerator.HasDistricts(world)) return "已达最高等级";
            if (level > plan.names.Length) return "已达最高等级";
        }
        else
        {
            if (plan.Wonder)
                foreach (var other in world.regionCities)
                    if (Has(other, plan.kind)) return $"已由{other.name}建成";
            if (plan.kind == CityBuildingKind.Guild && ProceduralWorldGenerator.HasDistricts(world)) return "仅玩家可在领地修建";
            if (plan.kind == CityBuildingKind.Guild && Has(city, plan.kind)) return "本城已有冒险者公会";
            if (plan.DistrictOnly && !ProceduralWorldGenerator.HasDistricts(world)) return "仅地区地图可建";
            if (!ProceduralWorldGenerator.HasDistricts(world) && plan.UsesSlot && Used(city) >= Limit(city)) return "城外建筑名额已满";
        }
        return city.prosperity < plan.Unlock(level) ? $"需要繁荣度 {plan.Unlock(level)}" : null;
    }

    public static bool CanPlace(GeneratedWorld world, WorldLocation city, CityBuildingPlan plan, Vector2Int tile,
        WorldLocation site = null) =>
        InRegion(world, city, tile) && LandIndustry.Allows(world, plan, tile) &&
        !world.locations.Exists(loc => loc.tile == tile && loc != site);

    public static CityBuilding Build(GeneratedWorld world, WorldLocation city, CityBuildingPlan plan,
        Vector2Int tile, CityBuilding upgrade, out string error, WorldLocation site = null)
    {
        error = Restriction(world, city, plan, upgrade);
        if (error != null) return null;
        if (upgrade != null)
        {
            int previous = plan.Prosperity(upgrade.level);
            upgrade.level++;
            upgrade.marker.name = upgrade.Name;
            city.prosperity += plan.Prosperity(upgrade.level) - previous;
            return upgrade;
        }
        var building = new CityBuilding { kind = plan.kind, x = tile.x, y = tile.y };
        if (building.Attach(world, city, site)) return building;
        error = "请选择本城区域内符合地形的空地";
        return null;
    }

    public bool Attach(GeneratedWorld world, WorldLocation owner, WorldLocation site = null)
    {
        if ((uint)kind >= CityBuildingPlan.All.Length || level < 1 || level > Plan.names.Length ||
            (site != null && (site.tile != Tile || site.construction?.city != owner || site.construction.kind != kind)) ||
            !CanPlace(world, owner, Plan, Tile, site) ||
            (Plan.Wonder && world.regionCities.Exists(c => Has(c, kind))) ||
            (kind == CityBuildingKind.Guild && Has(owner, kind))) return false;
        city = owner;
        marker = site ?? new WorldLocation { type = WorldLocationType.CityBuilding, tile = Tile, race = owner.race };
        marker.name = Name;
        marker.building = this;
        marker.ownerFactionId = owner.ownerFactionId;
        city.buildings.Add(this);
        if (site == null) world.locations.Add(marker);
        city.prosperity += Plan.Prosperity(level);
        return true;
    }
}
