using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;
using Ground = LocationTerrain;

public enum SiteKind
{
    Watermill, Windmill, Mine, Wanderer, BlackMarket, Goblin, Jeweler, Blueprint, Exchange, Refinery, Caravan,
    Dungeon, DwarfExpedition, ElfRetreat, HumanExiles, MercenaryCamp,
    Post, Watchtower, Survey, Hunter, Monastery, Observatory, Gate, Abyss
}

// 仅用于地图地点直接提供的成品装备。先抽位阶，再在该阶等概率选装备。
internal static class SiteEquipmentRules
{
    public const int QualityRolls = 100000;

    public static int Rank(SiteKind kind, int stage, int roll)
    {
        int offset = kind switch
        {
            SiteKind.Goblin => roll < 15 ? -2 : roll < 55 ? -1 : 0,
            SiteKind.Wanderer => roll < 5 ? -2 : roll < 35 ? -1 : roll < 95 ? 0 : 1,
            SiteKind.BlackMarket => roll < 15 ? -1 : roll < 80 ? 0 : 1,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        int cap = EquipmentQualityRules.MaxRank;
        return Mathf.Clamp(stage + offset, EquipmentQualityRules.MinRank, cap);
    }

    public static EquipmentQuality Quality(SiteKind kind, int stage, int roll)
    {
        int step = EquipmentQualityRules.ClampRank(stage) - 1;
        // 达到相应品质或更高的累计概率，单位为百分比。
        (int epic, int excellent, int fine) = kind switch
        {
            SiteKind.Goblin => (step, 5 + 3 * step, 30 + 6 * step),
            SiteKind.Wanderer => (1 + 2 * step, 10 + 5 * step, 45 + 7 * step),
            SiteKind.BlackMarket => (8 + 5 * step, 55 + 6 * step, 100),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        if (roll < epic * 1000) return EquipmentQuality.Epic;
        if (roll < excellent * 1000) return EquipmentQuality.Excellent;
        if (roll < fine * 1000) return EquipmentQuality.Fine;
        return EquipmentQuality.Qualified;
    }
}

// 每个地点独立持有库存、领取时间和服务状态。切换队伍或关闭窗口均不重置。
public sealed partial class AdventureSite
{
    private static readonly Dictionary<SiteKind, (string name, string description, int days, bool permanent, LocationTerrain terrain)> rules = new()
    {
        [SiteKind.Watermill] = ("水车", "领取水车积攒的金币", 5, true, Ground.Plains | Ground.Woods | Ground.Wetlands),
        [SiteKind.Windmill] = ("风车", "领取随机材料和基础装备备料", 5, true, Ground.Plains | Ground.HillTypes | Ground.Garden | Ground.Snow),
        [SiteKind.Mine] = ("废弃矿井", "取走随机矿物和基础装备备料", 5, true, Ground.Highlands),
        [SiteKind.Wanderer] = ("流浪商人", "出售基础材料、加工品和装备，均为八折", 2, false, Ground.AllLand),
        [SiteKind.BlackMarket] = ("黑市", "限售精良好货、稀有图纸、升星卷轴、圣遗物和工坊部件。装备最高史诗", 2, false, Ground.Woods | Ground.HillTypes | Ground.Marsh | Ground.Oasis),
        [SiteKind.Goblin] = ("地精商店", "装备、材料和加工品限时六五折", 2, false, Ground.Forest | Ground.Marsh | Ground.HillTypes),
        [SiteKind.Jeweler] = ("宝石商人", "出售原石和宝石，原石七五折，宝石八折", 2, false, Ground.Plains | Ground.Highlands | Ground.Oasis),
        [SiteKind.Blueprint] = ("图纸商人", "只供应未学图纸，另售升星卷轴，全场七折", 2, false, Ground.Plains | Ground.Woods | Ground.HillTypes | Ground.Oasis),
        [SiteKind.Exchange] = ("材料交易所", "用 3 份指定普通材料兑换同阶材料或精锻加工品", 2, false, Ground.Open | Ground.HillTypes | Ground.Oasis),
        [SiteKind.Refinery] = ("精炼工坊", "付编队招募费的 5% 精炼已配发的装备", 3, false, Ground.Plains | Ground.Highlands),
        [SiteKind.Post] = ("驿站", "将当前队伍的物品单向送回基地仓库", 0, true, Ground.Open | Ground.HillTypes | Ground.Oasis),
        [SiteKind.Watchtower] = ("瞭望塔", "开启战争迷雾时，永久揭示周围 5 格", 0, true, Ground.Plains | Ground.Highlands),
        [SiteKind.Survey] = ("地质勘探站", "追踪携带矿物、木材、魔石或灵魂的野兽", 0, true, Ground.Highlands | Ground.Desert),
        [SiteKind.Hunter] = ("猎人小屋", "追踪携带皮革、骨质、毛绒或血液的野兽", 0, true, Ground.Woods | Ground.HillTypes | Ground.Marsh | Ground.Snow),
        [SiteKind.Monastery] = ("修道院", "花费金币治疗当前队伍的负伤英雄与士兵", 0, true, Ground.Plains | Ground.Woods | Ground.Hills | Ground.SnowHills),
        [SiteKind.Observatory] = ("星穹观测台", "观测即将发生的世界事件", 0, true, Ground.Highlands),
        [SiteKind.Gate] = ("永恒之门", "两扇相连的远古传送门，可随时往返", 0, true, Ground.AllLand),
        [SiteKind.Abyss] = ("深渊裂口", "七层英雄挑战 · 通关额外获得三只七阶超大宝箱和五阶圣遗物 · 冷却 60 天", 0, true, Ground.Highlands | Ground.Marsh | Ground.Desert),
        [SiteKind.Caravan] = ("收购商队", "高价收购指定类别的装备", 2, false, Ground.Open | Ground.HillTypes | Ground.Oasis),
        [SiteKind.Dungeon] = ("地下城", "仅英雄参战。各队共享两次进入机会，离开即结束本次挑战，再入从未通过层继续。", 7, false, Ground.AllLand),
        [SiteKind.DwarfExpedition] = ("矮人远征营", "招募远征途中的矮人编队", 5, false, Ground.Highlands),
        [SiteKind.ElfRetreat] = ("精灵隐居地", "招募林间隐居的精灵编队", 5, false, Ground.Woods),
        [SiteKind.HumanExiles] = ("人类流放地", "招募流亡的人类编队", 5, false, Ground.Open | Ground.Forest | Ground.HillTypes | Ground.Oasis),
        [SiteKind.MercenaryCamp] = ("雇佣兵营地", "招募各族雇佣兵，每七天补充一批兵源", 7, true, Ground.Open | Ground.Forest | Ground.HillTypes),
    };

    public static IEnumerable<SiteKind> Kinds => rules.Keys;
    internal static string DisplayName(SiteKind kind) => rules[kind].name;
    public static bool IsWonder(SiteKind kind) => kind is SiteKind.Observatory or SiteKind.Gate or SiteKind.Abyss;
    public static int WonderCount(SiteKind kind) => !IsWonder(kind) ? 0 : kind == SiteKind.Gate ? 2 : 1;
    public static LocationTerrain TerrainFor(SiteKind kind) => rules[kind].terrain;
    public LocationTerrain AllowedTerrain => TerrainFor(kind);
    public static bool IsPermanent(SiteKind kind) => rules[kind].permanent;

    public sealed class Offer
    {
        public InventoryItem item;
        public BlueprintOffer blueprint;
        public int price;
        public ItemDefinition payment;
        public bool sold;
        // 易货按整组交换，金币货架的可堆叠商品可以分批购买。
        internal int Units => payment == null && item?.item?.IsStackable == true ? item.quantity : 1;
        internal int Cost(int units) => units == Units ? price : (int)(((long)price * units + Units - 1) / Units);
        internal ForgeId partId;
        internal ForgePart Part => ForgePart.Get(partId);
        internal bool Owned(InventorySystem bag) =>
            blueprint != null ? bag.Blueprints.HasBlueprint(blueprint.id) :
            Part is ForgePart part && bag.Workshop?.Invoke()?.RackFor(part.Station).owned.Contains(part.id) == true;
    }

    private readonly Random random;
    internal Func<float> equipmentProgress;
    public readonly SiteKind kind;
    public string Name => kind == SiteKind.Dungeon ? $"地下城 · {DungeonThemes.Name(Theme)}" : rules[kind].name;
    public string Description => kind == SiteKind.Caravan
        ? $"按装备售价的 {CaravanRate}% 收购指定类别，售出后消耗收购名额"
        : rules[kind].description;
    // 商品和商队报价均按到访时的经营进度锁定。
    internal int marketStage;
    private int ShelfLevel => (Math.Max(1, marketStage) - 1) / 2;
    internal int CaravanRate => 150 + ShelfLevel * 10;
    public int Period => rules[kind].days;
    public bool Permanent => IsPermanent(kind);
    public int Expires { get; }
    public float ReadyAt { get; private set; }
    internal void RestoreRefill(float remainingDays) => ReadyAt = Mathf.Max(0, remainingDays);
    public int GoldReward { get; private set; }
    public InventoryItem Reward { get; private set; }
    internal List<InventoryItem> supplies;
    public int Available
    {
        get
        {
            int total = GoldReward + (Reward?.quantity ?? 0);
            if (supplies != null) foreach (var item in supplies) total += item.quantity;
            return total;
        }
    }
    public readonly List<Offer> offers = new();
    public readonly List<string> wanted = new();
    public int RemainingOrders { get; private set; } = 5;
    public bool BuysItems => kind == SiteKind.Caravan;
    public bool IsYield => kind is SiteKind.Watermill or SiteKind.Windmill or SiteKind.Mine;
    public bool IsHunt => kind is SiteKind.Survey or SiteKind.Hunter;
    public bool IsMerchant => IsMerchantKind(kind);
    internal static bool IsMerchantKind(SiteKind kind) => kind is SiteKind.Wanderer or SiteKind.BlackMarket or SiteKind.Goblin
        or SiteKind.Jeweler or SiteKind.Blueprint or SiteKind.Exchange or SiteKind.Caravan;

    public AdventureSite(SiteKind kind, int day, int seed, Func<float> equipmentProgress = null,
        Func<float> merchantProgress = null, DungeonTheme? dungeonTheme = null, Func<string, bool> hasPlan = null, int? floorCount = null,
        InventorySystem buyer = null)
    {
        this.kind = kind;
        this.equipmentProgress = IsMerchant ? merchantProgress ?? equipmentProgress : equipmentProgress;
        random = new Random(seed);
        Expires = Permanent ? int.MaxValue : day + Period;
        if (IsRecruitment) StockRecruits(day);
        else if (kind == SiteKind.Dungeon) CreateDungeon(seed, dungeonTheme, floorCount);
        else if (IsYield) RollReward();
        else if (IsMerchant) StockShop(buyer==null ? hasPlan : id=>buyer.Blueprints.HasBlueprint(id) || hasPlan?.Invoke(id)==true, buyer);
    }

    private T Pick<T>(IReadOnlyList<T> items) => items[random.Next(items.Count)];

    private ItemDefinition Material(int rank, bool mineral = false, string exclude = null)
    {
        var choices = new List<ItemDefinition>();
        foreach (ItemDefinition d in ItemRegistry.Definitions)
        {
            if (d.rank != ItemRegistry.MaterialTier(rank) || d.id == exclude || !d.IsStackable) continue;
            if (mineral ? d.type == ItemType.Mineral :
                d.type is ItemType.Mineral or ItemType.Wood or ItemType.Leather or ItemType.Bone
                or ItemType.MagicStone or ItemType.Fur or ItemType.Blood or ItemType.Soul)
                choices.Add(d);
        }
        return Pick(choices);
    }

    private InventoryItem Equipment(float progress, EquipmentQuality minimum = EquipmentQuality.Qualified)
    {
        // 按小数部分在相邻两档间抽取，微小的进度变化也会影响下一批货。
        int stage = Mathf.FloorToInt(progress);
        if (random.NextDouble() < progress - stage) stage++;
        int rank = SiteEquipmentRules.Rank(kind, stage, random.Next(100));
        var quality = SiteEquipmentRules.Quality(kind, stage, random.Next(SiteEquipmentRules.QualityRolls));
        var choices = new List<EquipmentDefinition>();
        foreach (var d in EquipmentRegistry.Definitions)
            if (d.rank == rank) choices.Add(d);
        var equipment = Pick(choices).CreateInstance();
        equipment.SetQuality(quality < minimum ? minimum : quality);
        return equipment.ToInventoryItem();
    }

    private void RollReward()
    {
        int stage = Mathf.Clamp(Mathf.RoundToInt(equipmentProgress?.Invoke() ?? 1f), 1, 7);
        if (kind == SiteKind.Watermill)
            GoldReward = EconomyRules.WatermillGold(stage, random);
        else
        {
            Reward = Material(Mathf.Max(1, stage - random.Next(2)), kind == SiteKind.Mine)
                .CreateInstance().ToInventoryItem(random.Next(8, 15));
            var choices = new List<EquipmentDefinition>();
            foreach (var recipe in EquipmentRegistry.Definitions)
                if (recipe.rank == 1 && recipe.materialRequirements.Count is > 0 and <= 3)
                    choices.Add(recipe);
            StockSupplies(Pick(choices), random.Next(5, 10));
        }
    }

    private void StockSupplies(EquipmentDefinition recipe, int sets)
    {
        supplies = new List<InventoryItem>();
        foreach (var part in recipe.materialRequirements)
        {
            var item = ItemRegistry.CreateInstance(part.id);
            item.SetQuality(ItemQuality.Normal);
            supplies.Add(item.ToInventoryItem(sets * part.amount));
        }
    }

    public void RefreshYield(float now)
    {
        if (!IsYield) return;
        if (now < ReadyAt)
        {
            // 旧存档在领取时便生成了下一批，冷却期间不展示库存。
            Reward = null;
            GoldReward = 0;
            supplies = null;
            return;
        }
        if (Reward == null && GoldReward == 0) RollReward();
        else if (Reward != null && supplies == null) StockSupplies(EquipmentRegistry.Find("iron_sword_001"), 7);
    }

    public bool Claim(float now, InventorySystem bag, ref int gold, out string message)
    {
        RefreshYield(now);
        if (!IsYield || now < ReadyAt) { message = "奖励尚未备好。"; return false; }
        if (Reward != null)
        {
            var batch = new List<InventoryItem> { Reward };
            batch.AddRange(supplies);
            if (!bag.CanStoreBatch(batch)) { message = "背包空间或堆叠余量不足，物资已保留。"; return false; }
            message = $"已领取 {Reward.displayName}及备料，共 {Available} 份。";
            foreach (var item in batch) bag.Receive(item);
        }
        else
        {
            gold += GoldReward;
            message = $"已领取 {GoldReward} 金币。";
        }
        ReadyAt = now + Period;
        GoldReward = 0;
        Reward = null;
        supplies = null;
        return true;
    }

    public static int Value(InventoryItem item) =>
        item.equipment?.SalePrice ?? Mathf.Max(1, item.item.value * item.quantity);

    private void Add(InventoryItem item, float factor)
    {
        offers.Add(new Offer { item = item, price = Mathf.Max(1, Mathf.RoundToInt(Value(item) * factor)) });
    }

    private void AddBlueprint(string listing, float factor)
    {
        var plan = BlueprintOffer.Find(listing);
        if (plan != null) offers.Add(new Offer { blueprint = plan, price = Mathf.RoundToInt(plan.value * factor) });
    }

    private void StockShop(Func<string, bool> hasPlan, InventorySystem buyer)
    {
        float progress = Mathf.Clamp(equipmentProgress?.Invoke() ?? 1f, 1f, 7f);
        marketStage = Mathf.RoundToInt(progress);
        int level = ShelfLevel;
        int Rank()
        {
            int stage = Mathf.FloorToInt(progress);
            if (random.NextDouble() < progress - stage) stage++;
            if (kind is SiteKind.Goblin or SiteKind.Wanderer or SiteKind.BlackMarket)
                return SiteEquipmentRules.Rank(kind, stage, random.Next(100));
            int roll = random.Next(100);
            int delta = kind switch
            {
                SiteKind.Blueprint => roll < 15 ? -1 : roll < 80 ? 0 : 1,
                SiteKind.Exchange => roll < 10 ? -2 : roll < 35 ? -1 : roll < 90 ? 0 : 1,
                _ => roll < 25 ? -1 : roll < 90 ? 0 : 1
            };
            return Mathf.Clamp(stage + delta, 1, 7);
        }
        int GemTier(int stage) => 1 + Mathf.RoundToInt((stage - 1) * 4f / 6f);
        switch (kind)
        {
            case SiteKind.Wanderer:
            case SiteKind.Goblin:
                float price = kind == SiteKind.Goblin ? .65f : .8f;
                for (int i = 0; i < 4 + level; i++)
                    Add(TradeMaterial(Rank(), random.Next(30, 51) + 10 * level), price);
                StockSuppliesForSale(buyer, price);
                for (int i = 0; i < 2 + level; i++)
                    Add(Equipment(progress, i == 0 ? EquipmentQuality.Fine : EquipmentQuality.Qualified), price);
                break;
            case SiteKind.BlackMarket:
                for (int i = 0; i < 4 + level; i++)
                    Add(Equipment(progress, i == 0 ? EquipmentQuality.Excellent : EquipmentQuality.Fine), .85f);
                for (int i = 0; i < 1 + level; i++)
                    StockPlan(Rank(), marketStage, false, true, hasPlan);
                StockScrolls(20 + 5 * marketStage, .65f);
                int relicTier = Mathf.Clamp(1 + (marketStage + 1) / 2 + random.Next(-1, 1), 1, CraftRelic.MaxTier);
                var relic = CraftRelic.Get(relicTier, random.Next(CraftRelic.VariantsPerTier));
                Add(ItemRegistry.CreateInstance(relic.id).ToInventoryItem(), .85f);
                var shop = buyer?.Workshop?.Invoke();
                StockPart(shop, true);
                for (int i = 0; i < 1 + level; i++) StockPart(shop, false);
                break;
            case SiteKind.Jeweler:
                int StoneStat() => random.Next(45 + 15 * marketStage, 301);
                for (int i = 0; i < 4 + level; i++)
                {
                    int rawTier = 1 + (Rank() - 1) / 3;
                    int number = (rawTier - 1) * RawGemRules.SeriesCount + random.Next(1, RawGemRules.SeriesCount + 1);
                    var raw = ItemRegistry.CreateInstance($"raw_gem_{number}");
                    raw.rawGemAttributes = new RawGemAttributes
                        { quality = StoneStat(), luster = StoneStat(), pattern = StoneStat() };
                    Add(raw.ToInventoryItem(), .75f);
                }
                for (int i = 0; i < 2 + level; i++)
                {
                    int tier = GemTier(Rank());
                    var d = Pick(GemRegistry.Definitions.Where(g => g.rank == tier).ToList());
                    Add(GemRegistry.CreateInstance(d.id, new GemAttributes
                    {
                        quality = StoneStat(), luster = StoneStat(), pattern = StoneStat(),
                        sourceStoneCount = d.RequiredSocketLevel
                    }).ToInventoryItem(), .8f);
                }
                break;
            case SiteKind.Blueprint:
                for (int i = 0; i < 7 + 2 * level; i++)
                    StockPlan(Rank(), marketStage, false, i <= level, hasPlan);
                for (int i = 0; i < 2 + level; i++)
                    StockPlan(GemTier(Rank()), GemTier(marketStage), true, false, hasPlan);
                StockScrolls(10 + 5 * marketStage, .7f);
                break;
            case SiteKind.Exchange:
                for (int i = 0; i < 6 + level; i++)
                {
                    int rank = Rank();
                    var pay = Material(rank);
                    offers.Add(new Offer { payment = pay, item = TradeMaterial(rank, 15 + 5 * level, pay.id) });
                }
                StockSuppliesForSale(buyer, 0);
                break;
            case SiteKind.Caravan:
                RemainingOrders = 5 + 2 * level;
                var categories = EquipmentRegistry.Definitions.Select(d => d.category)
                    .Where(c => !string.IsNullOrEmpty(c)).Distinct().ToList();
                while (wanted.Count < 3 + level && categories.Count > 0)
                {
                    string category = Pick(categories);
                    categories.Remove(category);
                    wanted.Add(category);
                }
                break;
        }
    }

    private InventoryItem TradeMaterial(int rank, int amount, string exclude = null)
    {
        var material = Material(rank, exclude: exclude).CreateInstance();
        int roll = random.Next(100);
        material.SetQuality(roll < marketStage * 3 ? ItemQuality.Perfect :
            roll < 25 + marketStage * 8 ? ItemQuality.Fine : ItemQuality.Normal);
        return material.ToInventoryItem(amount);
    }

    // 同批精锻辅料不重复。优先缺货品种，同库存时随机；高阶货架兼顾低一阶辅料。
    private void StockSuppliesForSale(InventorySystem buyer, float price)
    {
        int tier = ItemRegistry.MaterialTier(marketStage);
        var pool = ItemRegistry.Definitions.Where(d => d.type == ItemType.ProcessingSupply &&
            (d.rank == tier || d.rank == tier - 1)).ToList();
        for (int i = 0; i < 2 + ShelfLevel; i++)
        {
            int rank = i == 2 && tier > 1 ? tier - 1 : tier;
            var part = pool.Where(d => d.rank == rank)
                .OrderBy(d => buyer?.GetConsumableQuantity(d.id) ?? 0).ThenBy(d => random.Next()).First();
            pool.Remove(part);
            var stack = part.CreateInstance().ToInventoryItem(4 + ShelfLevel);
            if (kind == SiteKind.Exchange)
                offers.Add(new Offer { payment = Material(rank * 2 - 1), item = stack });
            else Add(stack, price);
        }
    }

    private void StockScrolls(int amount, float price) =>
        Add(ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId).ToInventoryItem(amount), price);

    // 先在目标阶和相邻进度池找未学图纸。已学齐时以卷轴补位，不摆重复图纸。
    private void StockPlan(int rank, int center, bool gem, bool special, Func<string, bool> known)
    {
        bool Eligible(string id) => known?.Invoke(id) != true && !offers.Any(o => o.blueprint?.id == id);
        string listing;
        if (gem)
        {
            var plan = GemRegistry.Definitions.Where(d => Math.Abs(d.rank - center) <= 1 && Eligible(d.id))
                .OrderBy(d => Math.Abs(d.rank - rank)).ThenBy(d => random.Next()).FirstOrDefault();
            listing = plan == null ? null : GemBlueprintItemRules.GetItemId(plan.id);
        }
        else
        {
            var plan = EquipmentRegistry.Definitions.Where(d => Math.Abs(d.rank - center) <= 1 && Eligible(d.id))
                .OrderByDescending(d => special && BlueprintCatalog.For(d.id).Count > 0)
                .ThenBy(d => Math.Abs(d.rank - rank)).ThenBy(d => random.Next()).FirstOrDefault();
            listing = plan == null ? null : EquipmentBlueprintItemRules.GetItemId(plan.id);
        }
        if (listing == null) StockScrolls(5 * marketStage, .7f);
        else AddBlueprint(listing, kind == SiteKind.BlackMarket ? .85f : .7f);
    }

    private void StockPart(BlacksmithWorkshopSystem shop, bool main)
    {
        var part = WorkshopLoot.Parts.Where(p => p.Main == main && p.tier <= ShelfLevel + 1 &&
            shop?.RackFor(p.Station).owned.Contains(p.id) != true && !offers.Any(o => o.partId == p.id))
            .OrderByDescending(p => p.tier).ThenBy(p => random.Next()).FirstOrDefault();
        if (part == null)
        {
            StockScrolls(5 * marketStage, .65f);
            return;
        }
        // 旧版起始工具的参考价是零，黑市不免费供货。
        int price = Mathf.RoundToInt(Math.Max(main ? 1000 : 500, part.price) * .7f);
        offers.Add(new Offer { partId = part.id, price = price });
    }

    internal void RestoreTradeValues()
    {
        if (!IsMerchant) return;
        foreach (var offer in offers)
        {
            if (offer.sold) continue;
            bool black = kind == SiteKind.BlackMarket;
            if (offer.blueprint != null && BlueprintOffer.Find(offer.blueprint.listingId) is BlueprintOffer paper)
            {
                offer.blueprint = paper;
                offer.price = Mathf.RoundToInt(paper.value * (black ? .85f : .7f));
            }
            else if (offer.item?.item?.definitionId == EquipmentBlueprintItemRules.ScrollId)
                offer.price = Mathf.RoundToInt(EquipmentBlueprintItemRules.ScrollValue * offer.item.quantity * (black ? .65f : .7f));
        }
    }

    public bool Buy(Offer offer, float now, InventorySystem bag, ref int gold, out string message) =>
        Buy(offer, offer?.Units ?? 0, now, bag, ref gold, out message);

    internal bool Buy(Offer offer, int units, float now, InventorySystem bag, ref int gold, out string message)
    {
        if (now >= Expires || !IsMerchant || BuysItems || offer == null || !offers.Contains(offer) || offer.sold || units < 1 || units > offer.Units)
        { message = "商品已失效。"; return false; }
        if (offer.Owned(bag))
        { message = "已经解锁，未扣费。"; return false; }
        int cost = offer.Cost(units);
        bool split = units < offer.Units;
        var goods = offer.item;
        if (offer.Units > 1)
        {
            var copy = goods.item.Copy();
            copy.instanceId = Guid.NewGuid().ToString("N");
            goods = copy.ToInventoryItem(units);
        }
        if (gold < cost) { message = "金币不足。"; return false; }
        List<InventoryItem> paid = null;
        if (offer.payment != null && !bag.TryConsumeItem(offer.payment.id, 3,
            ItemQualityRules.Bit(ItemQuality.Normal), false, out paid))
        { message = "需要 3 份指定的普通品质材料。"; return false; }
        bool granted = offer.Part != null ? bag.Workshop?.Invoke()?.UnlockPart(offer.partId) == true :
            offer.blueprint != null ? bag.Blueprints.Grant(offer.blueprint.id) : bag.AddItem(goods);
        if (!granted)
        {
            if (paid != null) foreach (var stack in paid) bag.AddItem(stack);
            message = offer.Part != null ? "工坊无法解锁该部件，未扣费。" : "背包空间不足，未扣除费用。";
            return false;
        }
        gold -= cost;
        if (split)
        {
            offer.item.quantity -= units;
            offer.price -= cost;
        }
        else offer.sold = true;
        message = offer.Part != null ? $"已解锁{offer.Part.Name}，可在对应工艺装配。" :
            offer.blueprint != null ? $"已获得{offer.blueprint.name} ×1。" :
            $"已获得 {goods.displayName} ×{goods.quantity}。";
        return true;
    }

    public int Quote(InventoryItem item)
    {
        var gear = item?.equipment;
        if (!BuysItems || RemainingOrders <= 0 || gear == null || gear.isLocked ||
            item.quantity != 1 || !wanted.Contains(gear.category)) return 0;
        return Mathf.RoundToInt(gear.SalePrice * (CaravanRate / 100f));
    }

    public bool Sell(InventoryItem item, float now, InventorySystem bag, ref int gold, out string message,
        CraftBlessing blessing = null)
    {
        int price = Quote(item);
        if (now >= Expires || price <= 0 || !bag.TryRemoveItemQuantity(item,1))
        { message = "当前无法收购这件装备。"; return false; }
        RemainingOrders--;
        gold += price;
        message = $"已出售 {item.displayName} ×1，获得 {price} 金币。";
        return true;
    }
}
