using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

// 基础材料与普通货架同批轮换，事件补货另行处理。
public static class CitySupply
{
    // 旧周期为3，现均值4。每批额外小包按余数随机取整，原有各品种的长期供给不变。
    internal static int Interval(Random rng) => 3+rng.Next(2)+rng.Next(2);
    internal static int Supplement(int count,Random rng) => (count+rng.Next(3))/3;
    private static readonly ItemType[] materials = CityBuildingPlan.All
        .SelectMany(plan => plan.materials).Distinct().ToArray();

    public static bool Basic(ItemType type) => Array.IndexOf(materials, type) >= 0;

    // 货架保留原价。按整组计算，避免重复打开市场或装载存档时再次折价。
    public static int PurchasePrice(WorldLocation city, MarketGood good, string swornRealm, int tier=0,int? portion=null)
    {
        int price=portion??good.price;
        if (string.IsNullOrEmpty(swornRealm) || city?.ownerFactionId != swornRealm ||
            good.isEquipment || price <= 0 || ItemRegistry.Find(good.definitionId) is not ItemDefinition def)
            return price;
        if (Basic(def.type) || def.type is ItemType.ProcessingSupply or ItemType.Decoration)
            return Math.Max(1, (int)((price * (90L-5L*tier) + 50) / 100));
        return price;
    }

    // 普通货源只取当前物品表中的有效类别。卷轴与圣遗物另有供货和回购规则。
    public static bool TradableItem(ItemDefinition def) => def != null &&
        (Basic(def.type) || def.type is ItemType.RawGem or ItemType.Decoration
            or ItemType.ProcessingSupply or ItemType.Potion or ItemType.Food or ItemType.ManaShard);

    public static bool TradableProduct(string id, GameItem instance)
    {
        if (string.IsNullOrEmpty(id) || (instance != null && instance.definitionId != id)) return false;
        if (instance?.type == ItemType.Gem) return GemRegistry.Find(id) != null;
        if (instance?.type == ItemType.Rune) return false;
        var def = ItemRegistry.Find(id);
        // Find 也解析已退役材料的旧编号，不能将它们作为新商品出售。
        return def != null && def.id == id && (TradableItem(def) ||
            id == EquipmentBlueprintItemRules.ScrollId || id == ItemRegistry.EventPriorityScroll || CraftRelic.Tier(id) > 0);
    }

    public static void CleanStock(WorldLocation city)
    {
        city.marketGoods.RemoveAll(g => g == null || !g.Tradable);
        foreach (var good in city.marketGoods)
        {
            if (good.isEquipment || good.soldGem != null) continue;
            var def = ItemRegistry.Find(good.definitionId);
            good.displayName = def.displayName;
            good.rank = def.rank;
        }
    }

    // 概率以整组为单位。首批在开局上架，之后按城市序号错开补货日。
    public static void RefreshMaterials(WorldLocation city, int day, int cityIndex, int highestCraft, int seed, GeneratedWorld world = null, int playerFair = 0)
    {
        if (day < city.nextMaterialDay) return;
        var cycle=new Random(unchecked(seed ^ city.tile.x*73856093 ^ city.tile.y*19349663 ^ day*83492791 ^ cityIndex));
        city.nextMaterialDay = day + Interval(cycle);
        int level = Mathf.Clamp(city.prosperity / 1000, 1, 7);
        int tier = Mathf.Clamp(Math.Max(level, highestCraft), 1, 7);
        var rng = new Random(unchecked(seed ^ city.tile.x * 7919 ^ city.tile.y * 104729 ^
            city.nextMaterialDay * 48611 ^ 0x5d281f));
        var batch = new List<MarketGood>();
        void Add(ItemType type, string source, int productionLevel = 0, ItemDefinition staple = null)
        {
            int roll = rng.Next(100);
            int rank = Mathf.Clamp(tier + (roll < 10 ? -2 : roll < 35 ? -1 : roll < 90 ? 0 : 1), 1, 7);
            var item = staple?.CreateInstance() ?? Pick(type, ItemRegistry.MaterialTier(rank), rng);
            if (item == null) return;
            var (normal, perfect) = productionLevel switch
            {
                1 => (60, 7), 2 => (50, 10), 3 => (40, 15), _ => (65, 5)
            };
            int quality = rng.Next(100);
            item.SetQuality(quality < normal ? ItemQuality.Normal :
                quality >= 100 - perfect ? ItemQuality.Perfect : ItemQuality.Fine);
            int amount = staple != null ? rng.Next(10, 17) :
                productionLevel == 0 ? rng.Next(6, 11) : 4 + 4 * productionLevel;
            float markup = productionLevel == 0 ? 1.35f : 1.20f;
            batch.Add(new MarketGood
            {
                materialSource = source, definitionId = item.definitionId, displayName = item.displayName,
                rank = item.rank, quality = (int)item.quality, quantity = amount,
                price = Mathf.Max(1, Mathf.RoundToInt(item.value * amount * markup))
            });
        }
        // 同一类别的两种矿石和木材不能互相替代。先备齐当前档位的每一种材料，再生成随机小批次。
        int materialTier = ItemRegistry.MaterialTier(tier);
        foreach (var def in ItemRegistry.Definitions)
            if (Basic(def.type) && def.rank == materialTier) Add(def.type, "常规供货", staple: def);
        foreach (var type in materials) Add(type, "常规供货");
        for (int i = 0; i < level; i++) Add(materials[rng.Next(materials.Length)], "常规供货");
        if (CityBuilding.Has(city, CityBuildingKind.Exchange))
            for (int i = 0; i < 2; i++) Add(materials[rng.Next(materials.Length)], "万国商会");
        foreach (var building in city.buildings)
        {
            if (!building.Plan.Industry)
            {
                foreach (var type in building.Plan.materials) Add(type, building.Name, building.level);
                continue;
            }
            int rank = Math.Min(materialTier,building.level);
            bool bonus = LandIndustry.Feature(world,building.Tile)==building.kind;
            LandIndustry.Produce(building,rank,bonus,rng,(item,count)=>
            {
                // 交易区按独立批次轮换。高等级设施在生产同阶材料时也有更大的批量。
                if (Basic(item.type)) count += (count*(building.level-1)+2)/4;
                var good = CreateOffer(item,count,1.2f);
                good.materialSource=building.Name;
                batch.Add(good);
            },Math.Max(playerFair,CityBuilding.Level(city,CityBuildingKind.MerchantFair)),market:true);
        }

        int lots=batch.Count;
        for(int i=0;i<lots;i++)
        {
            var good=batch[i];
            if(!good.IsBasicMaterial) continue;
            int extra=Supplement(good.quantity,cycle);
            if(extra==0) continue;
            batch.Add(new MarketGood { materialSource=good.materialSource,definitionId=good.definitionId,
                displayName=good.displayName,rank=good.rank,quality=good.quality,quantity=extra,
                price=Math.Max(1,Mathf.RoundToInt((float)good.price*extra/good.quantity)) });
        }
        // 沿用补货周期，独立于普通材料的数量与随机序列。
        for(int i=0;i<2;i++)
        {
            var fragment=ManaShard.Roll(ItemRegistry.MaterialTier(tier),cycle);
            var offer=CreateOffer(fragment,1,1.2f);
            offer.materialSource="魔法工坊";
            batch.Add(offer);
        }
        city.marketGoods.RemoveAll(g => g.BatchMaterial);
        city.marketGoods.InsertRange(0, batch);
    }

    private static void Offer(WorldLocation city, GameItem item, int quantity, float markup)
    {
        if (item == null) return;
        city.marketGoods.Add(CreateOffer(item,quantity,markup));
    }

    private static MarketGood CreateOffer(GameItem item,int quantity,float markup) =>
        new MarketGood
        {
            definitionId = item.definitionId, displayName = item.displayName, rank = item.rank,
            quantity = quantity, quality = (int)item.quality,
            price = Mathf.Max(1, Mathf.RoundToInt(item.value * quantity * markup)),
            soldGem = item.type is ItemType.RawGem or ItemType.Gem ? item : null
        };

    internal static GameItem Pick(ItemType type, int rank, Random random)
    {
        if(type==ItemType.ManaShard) return ManaShard.Roll(rank,random);
        // 加工材料、装饰品和原石使用各自的阶位表。
        ItemDefinition chosen = null;
        int nearest = int.MaxValue, count = 0;
        foreach (var def in ItemRegistry.Definitions)
        {
            if (def.type != type) continue;
            int distance = Math.Abs(rank - def.rank);
            if (distance > nearest) continue;
            if (distance < nearest) { nearest = distance; count = 0; }
            if (random.Next(++count) == 0) chosen = def;
        }
        return chosen?.CreateInstance();
    }

    // 建成和升级当日只上架新增等级的副产品，基础材料等下一批。
    public static void RestockExtras(CityBuilding building, int tier, float markup, Random random, int previous = 0)
    {
        if (!building.Plan.Production || building.Plan.Industry) return;
        var city = building.city;
        for (int level = previous + 1; level <= building.level; level++)
        {
            GameItem extra;
            switch (building.kind)
            {
                case CityBuildingKind.SiteJeweler:
                case CityBuildingKind.Mine:
                    if (random.Next(100) < 5 * level)
                    {
                        int rank = Math.Min(5, tier);
                        var gems = new List<GemDefinition>();
                        foreach (var gem in GemRegistry.Definitions) if (gem.rank == rank) gems.Add(gem);
                        int Stat() => random.Next(50, 101 + 30 * rank);
                        extra = GemRegistry.CreateInstance(gems[random.Next(gems.Count)].id,
                            new GemAttributes { quality = Stat(), pattern = Stat(), luster = Stat() });
                    }
                    else extra = Pick(ItemType.RawGem, (tier + 2) / 3, random);
                    break;
                case CityBuildingKind.SiteDwarfExpedition:
                case CityBuildingKind.SiteGoblin:
                case CityBuildingKind.SiteRefinery:
                case CityBuildingKind.Workshop:
                    extra = Pick(ItemType.ProcessingSupply, (tier + 1) / 2, random);
                    break;
                case CityBuildingKind.SiteElfRetreat:
                case CityBuildingKind.Leather:
                    extra = Pick(ItemType.Decoration, tier, random);
                    break;
                case CityBuildingKind.SiteMonastery:
                case CityBuildingKind.Altar:
                    extra = Pick(ItemType.ManaShard,ItemRegistry.MaterialTier(tier),random);
                    break;
                default: continue;
            }
            Offer(city, extra, 1, markup);
        }
    }
}
