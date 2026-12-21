using System;
using System.Collections.Generic;
using UnityEngine;
using T = LocationTerrain;

public enum CityBuildingKind
{
    Farm, Forest, Caravan, Pasture, Mine, Workshop, Leather, Altar,
    Guild, Barracks, Exchange, Auction, Furnace, Anvil, Mirror, Arena
}

public sealed class CityBuildingPlan
{
    public readonly CityBuildingKind kind;
    public readonly T terrain;
    public readonly string[] names;
    public readonly string service;
    public readonly ItemType[] materials;
    public bool Economy => kind <= CityBuildingKind.Pasture;
    public bool Production => materials.Length > 0;
    public bool Wonder => kind >= CityBuildingKind.Exchange;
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
        new(CityBuildingKind.Guild, T.Plains | T.Woods | T.Hills | T.Oasis, "冒险者公会", "领主大厅额外发布两份公会委托，每城一座"),
        new(CityBuildingKind.Barracks, T.AllLand, "军营", "由所属城市派兵驻守"),
        new(CityBuildingKind.Exchange, T.Plains | T.Garden | T.Oasis, "万国商会", "繁荣度 +400，每日供应四件装备，每批加售两组材料"),
        new(CityBuildingKind.Auction, T.Plains | T.Garden | T.Hills, "世界拍卖厅", "定期举行拍卖会"),
        new(CityBuildingKind.Furnace, T.Peaks | T.DesertHills, "熔山巨炉", "将普通品质的基础材料提升到完美品质"),
        new(CityBuildingKind.Anvil, T.Peaks, "苍穹铁砧", "装备强化点 +1，每件限一次"),
        new(CityBuildingKind.Mirror, T.Garden | T.Oasis | T.Hills, "镜光塔", "原石三项属性各随机 +1–30，每颗限一次"),
        new(CityBuildingKind.Arena, T.Plains | T.Desert | T.Hills, "大竞技场", "五场挑战 · 每场随机 1v1、2v2 或 3v3，赛后恢复，可暂离补员或提前领奖")
    };

    public static readonly string[] TerrainNames =
        { "深水","浅水","平原","森林","丘陵","山脉","沼泽","沙漠","沙漠丘陵","绿洲","花园","雪地","雪丘陵","雪山" };
    public string TerrainLabel
    {
        get
        {
            if (terrain == T.AllLand) return "全部陆地";
            var names = new List<string>();
            for (int i = 0; i < TerrainNames.Length; i++)
                if (terrain.Allows((TerrainType)i)) names.Add(TerrainNames[i]);
            return string.Join("、", names);
        }
    }

    public int Prosperity(int level) => kind == CityBuildingKind.Exchange ? 400 :
        !Economy ? 0 : level == 1 ? 80 : level == 2 ? 180 : 300;
    public int Unlock(int level) => Wonder ? 1200 : level == 3 ? 1000 : level == 2 ? 800 : 0;
    public int Price(int level) => Wonder ? 12000 : level == 3 ? 1800 : level == 2 ? 900 : 450;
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
            if (level > plan.names.Length) return "已达最高等级";
        }
        else
        {
            if (plan.Wonder)
                foreach (var other in world.regionCities)
                    if (Has(other, plan.kind)) return $"已由{other.name}建成";
            if (plan.kind == CityBuildingKind.Guild && Has(city, plan.kind)) return "本城已有冒险者公会";
            if (plan.UsesSlot && Used(city) >= Limit(city)) return "城外建筑名额已满";
        }
        return city.prosperity < plan.Unlock(level) ? $"需要繁荣度 {plan.Unlock(level)}" : null;
    }

    public static bool CanPlace(GeneratedWorld world, WorldLocation city, CityBuildingPlan plan, Vector2Int tile,
        WorldLocation site = null) =>
        InRegion(world, city, tile) && plan.terrain.Allows(world.terrain[tile.y * world.width + tile.x]) &&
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
