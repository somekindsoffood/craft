using System;
using System.Collections.Generic;
using UnityEngine;
using K = CityBuildingKind;
using Rng = System.Random;
using I = ItemType;

// 玩家在真实产业地块上的账本。持有未领取的物品实例，读取、换阶或升级都不会重掷这一批。
[Serializable]
internal sealed class IndustryLedger
{
    public CityBuilding building;
    public int cooldown, work, tier = 1;
    public bool foundation;
    public List<InventoryItem> stock = new();

    public void Deposit(GameItem item, int count)
    {
        if (CitySupply.Basic(item.type) || item.type==ItemType.Special)
        {
            var pile = stock.Find(s => s.item.definitionId == item.definitionId && s.item.quality == item.quality);
            if (pile != null) { pile.quantity += count; return; }
        }
        stock.Add(item.ToInventoryItem(count));
    }
}

internal static class LandIndustry
{
    // 前两列主产、后两列副产。材料跟随注册表中的同族四阶映射。
    private static readonly I[,] products =
    {
        { I.Mineral, I.Wood, I.MagicStone, I.Soul },
        { I.Bone, I.Blood, I.Mineral, I.Wood },
        { I.Leather, I.Fur, I.Bone, I.Blood },
        { I.MagicStone, I.Soul, I.Leather, I.Fur },
        { I.RawGem, I.ProcessingSupply, I.Mineral, I.MagicStone },
        { I.Decoration, I.Special, I.ManaShard, I.Soul },
    };
    private static readonly int[,] marketYield = { {4,2}, {6,3}, {9,4}, {12,6} };
    private static readonly int[,] normalYield = { {10,5}, {15,8}, {22,11}, {30,15} };
    private static readonly int[] costs = {1000,5000,20000,60000};
    public static int Fee(int level) => costs[level-1];
    public static bool Special(K kind) => kind is K.GemWorks or K.RelicWorks;
    public static bool RequiresFeature(K kind) => Special(kind) || kind>=K.MerchantFair;
    public static int Period(K kind) => kind == K.GemWorks ? 5 : kind == K.RelicWorks ? 6 : 2;
    public static I Product(K kind, int slot) => products[(int)kind-(int)K.OreWorks,slot];

    // 以城市和格子坐标确定地质，不依赖世界时钟、领主、已有设施或读档顺序。
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GeneratedWorld, K?[]> geology = new();
    public static K? Feature(GeneratedWorld w,Vector2Int p) => !ProceduralWorldGenerator.HasDistricts(w)
        ? null : geology.GetValue(w,Survey)[p.y*w.width+p.x];

    private static K?[] Survey(GeneratedWorld w)
    {
        var sites=new K?[w.regionOwner.Length];
        int gem=-1,relic=-1;
        for (int i=0;i<sites.Length;i++)
        {
            int region=w.regionOwner[i];
            if (region<0) continue;
            var p=new Vector2Int(i%w.width,i/w.width);
            if (w.regionCities[region].tile==p) continue;
            sites[i]=RollFeature(w,p);
            if (CityBuildingPlan.All[(int)K.GemWorks].terrain.Allows(w.terrain[i])) gem=i;
            else if (CityBuildingPlan.All[(int)K.RelicWorks].terrain.Allows(w.terrain[i])) relic=i;
        }
        // 小地图也保留两类特殊产业的机会，地形不允许时不强行覆盖。
        if (gem>=0 && Array.IndexOf<K?>(sites,K.GemWorks)<0) sites[gem]=K.GemWorks;
        if (relic>=0 && Array.IndexOf<K?>(sites,K.RelicWorks)<0) sites[relic]=K.RelicWorks;
        // 只在原本无特性的地块布置新增资源，旧档的矿脉和专属工坊保持原位。
        var features = new[]{K.MerchantFair,K.GeologyHall,K.Hospice,K.StarTower,K.Manor,K.Academy};
        var rolls = new Rng(unchecked(w.regionCities.Count*7919+w.width*43+w.height));
        foreach (var kind in features)
        {
            int candidate=-1, count=0;
            for(int i=0;i<sites.Length;i++)
            {
                int r=w.regionOwner[i];
                if (r<0 || sites[i]!=null || !CityBuildingPlan.All[(int)kind].terrain.Allows(w.terrain[i])) continue;
                var city=w.regionCities[r].tile;
                if (i==city.y*w.width+city.x) continue;
                if (rolls.Next(++count)==0) candidate=i;
            }
            if (candidate>=0) sites[candidate]=kind;
        }
        for(int i=0;i<sites.Length;i++)
        {
            int r=w.regionOwner[i];
            if(r<0 || sites[i]!=null) continue;
            var city=w.regionCities[r].tile;
            if(i==city.y*w.width+city.x || rolls.Next(100)>=13) continue;
            int n=0;
            foreach(var kind in features)
                if(CityBuildingPlan.All[(int)kind].terrain.Allows(w.terrain[i]) && rolls.Next(++n)==0)
                    sites[i]=kind;
        }
        return sites;
    }

    private static K? RollFeature(GeneratedWorld w, Vector2Int p)
    {
        int index = p.y*w.width+p.x, region = w.regionOwner[index];
        var city = w.regionCities[region].tile;
        uint h = unchecked((uint)(p.x*73856093 ^ p.y*19349663 ^ city.x*83492791 ^ city.y*49979687));
        h = unchecked((h ^ (h>>16))*0x7feb352du);
        h ^= h>>15;
        if (h%100 >= 20) return null;
        var terrain = w.terrain[index];
        if (h%100 < 6) return CityBuildingPlan.All[(int)K.GemWorks].terrain.Allows(terrain) ? K.GemWorks : K.RelicWorks;
        return terrain switch
        {
            TerrainType.Hills => h%2==0 ? K.OreWorks : K.BoneWorks,
            TerrainType.Desert => K.BoneWorks,
            TerrainType.Mountains or TerrainType.Snow => h%2==0 ? K.OreWorks : K.SpiritWorks,
            TerrainType.Forest or TerrainType.Plains => h%2==0 ? K.OreWorks : K.HideWorks,
            TerrainType.Marsh => h%2==0 ? K.HideWorks : K.SpiritWorks,
            _ => K.SpiritWorks
        };
    }

    public static string FeatureName(K? kind) => kind switch
    {
        K.OreWorks=>"富矿脉", K.BoneWorks=>"巨兽谷", K.HideWorks=>"猎兽群",
        K.SpiritWorks=>"灵泉", K.GemWorks=>"宝石矿",
        K.RelicWorks=>"远古遗址", K.MerchantFair=>"彩虹湖", K.StarTower=>"星辉石阵",
        K.GeologyHall=>"地脉交汇处", K.Manor=>"丰饶河谷", K.Hospice=>"生命之泉", K.Academy=>"失落学城", _=>""
    };
    public static string Description(GeneratedWorld w,Vector2Int p)
    {
        string name=CityBuildingPlan.TerrainNames[(int)w.terrain[p.y*w.width+p.x]];
        var feature=Feature(w,p);
        return feature==null ? name : name+" · "+FeatureName(feature);
    }
    public static bool Allows(GeneratedWorld w, CityBuildingPlan plan, Vector2Int tile) =>
        plan.terrain.Allows(w.terrain[tile.y*w.width+tile.x]) &&
        (!RequiresFeature(plan.kind) || Feature(w,tile)==plan.kind);

    // 以百分之一件计算，整件直接发，余数按百分比补一件。小批量产物也能获得加成。
    public static int YieldHundredths(K kind,int level,int tier,int slot,bool bonus,int fair,bool market=false,int industryBonus=0)
    {
        // 特殊产业只增加基础材料副产，原石、加工品、卷轴及魔力残片不增发。
        int count=Special(kind) ? (slot < 2 ? 2+(level-1)/2 : !market && CitySupply.Basic(Product(kind,slot)) ? 3 : 1)
            : (market ? marketYield : normalYield)[level-tier,slot<2 ? 0 : 1];
        int total=count*(100+(bonus && !Special(kind) && slot<2 ? 60 : 0)+10*fair);
        return market ? total : (total*(100+industryBonus)+50)/100;
    }

    public static string ProductName(I type) => type switch
    {
        I.Mineral=>"矿物", I.Wood=>"木材", I.Leather=>"皮革", I.Fur=>"毛皮",
        I.Bone=>"骨骼", I.Blood=>"血液", I.MagicStone=>"魔石", I.Soul=>"灵魂",
        I.RawGem=>"原石", I.ProcessingSupply=>"加工材料", I.Decoration=>"装饰品",
        I.Special=>"升星卷轴", I.ManaShard=>"魔力残片", _=>throw new ArgumentException(nameof(type))
    };

    public static int Rank(I type,int tier) => type switch
    {
        I.RawGem=>Math.Min(3,tier), I.Decoration=>ItemRegistry.EquipmentTier(tier),
        I.Special=>1, _=>tier
    };

    private static ItemQuality Quality(int level,Rng random)
    {
        var (normal,fine) = level switch
        {
            1 => (850,1000), 2 => (700,1000), 3 => (550,995), _ => (400,980)
        };
        int roll=random.Next(1000);
        return roll<normal ? ItemQuality.Normal : roll<fine ? ItemQuality.Fine : ItemQuality.Perfect;
    }

    // 每批独立结算。原石和魔力残片逐件生成，保留各自的词条。
    public static void Produce(CityBuilding b,int tier,bool bonus,Rng rng,Action<GameItem,int> add,int fair=0,bool market=false,int industryBonus=0)
    {
        for (int i=0;i<4;i++)
        {
            var type=Product(b.kind,i);
            int yield=YieldHundredths(b.kind,b.level,tier,i,bonus,fair,market,industryBonus);
            int amount=yield/100;
            if (yield%100>0 && rng.Next(100)<yield%100) amount++;
            int rank=Rank(type,tier);
            if (type is I.RawGem or I.ManaShard)
            {
                for (int j=0;j<amount;j++) add(CitySupply.Pick(type,rank,rng),1);
                continue;
            }
            var item=type switch
            {
                I.Special=>ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId),
                _=>CitySupply.Pick(type,rank,rng)
            };
            if (CitySupply.Basic(item.type)) item.SetQuality(Quality(b.level,rng));
            add(item,amount);
        }
    }
}
