using System;
using System.Collections.Generic;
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
        if (kind == SiteKind.BlackMarket)
        {
            // 同一次十万分位抽取。神话、圣灵占用传说以上的总概率，不能叠加。
            int rare = 10 + 15 * step;
            if (step == 6 && roll < rare / 100) return EquipmentQuality.Holy;
            if (step >= 3 && roll < rare / 10) return EquipmentQuality.Mythic;
            if (roll < rare) return EquipmentQuality.Legendary;
        }

        // 达到相应品质或更高的累计概率，单位为百分比。
        (int epic, int excellent, int fine) = kind switch
        {
            SiteKind.Goblin => (0, 1 + step, 15 + 5 * step),
            SiteKind.Wanderer => (0, 2 + 2 * step, 25 + 6 * step),
            SiteKind.BlackMarket => (1 + step, 9 + 5 * step, 45 + 6 * step),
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
        [SiteKind.Wanderer] = ("流浪商人", "装备与材料八五折，按标价的 75% 回收", 3, false, Ground.AllLand),
        [SiteKind.BlackMarket] = ("黑市", "装备与图纸九折，升星卷轴八折", 2, false, Ground.Woods | Ground.HillTypes | Ground.Marsh | Ground.Oasis),
        [SiteKind.Goblin] = ("地精商店", "限时特卖，全部商品七折", 2, false, Ground.Forest | Ground.Marsh | Ground.HillTypes),
        [SiteKind.Jeweler] = ("宝石商人", "原石八折，宝石八五折，按标价的 80% 回收", 3, false, Ground.Plains | Ground.Highlands | Ground.Oasis),
        [SiteKind.Blueprint] = ("图纸商人", "装备和宝石图纸七五折，优先提供未学图纸", 3, false, Ground.Plains | Ground.Woods | Ground.HillTypes | Ground.Oasis),
        [SiteKind.Exchange] = ("材料交易所", "用 3 份指定普通材料换取 4 份同阶材料", 3, false, Ground.Open | Ground.HillTypes | Ground.Oasis),
        [SiteKind.Refinery] = ("精炼工坊", "付编队招募费的 5% 精炼已配发的装备", 3, false, Ground.Plains | Ground.Highlands),
        [SiteKind.Post] = ("驿站", "将当前队伍的物品单向送回基地仓库", 0, true, Ground.Open | Ground.HillTypes | Ground.Oasis),
        [SiteKind.Watchtower] = ("瞭望塔", "开启战争迷雾时，永久揭示周围 5 格", 0, true, Ground.Plains | Ground.Highlands),
        [SiteKind.Survey] = ("地质勘探站", "追踪携带矿物、木材、魔石或灵魂的野兽", 0, true, Ground.Highlands | Ground.Desert),
        [SiteKind.Hunter] = ("猎人小屋", "追踪携带皮革、骨质、毛绒或血液的野兽", 0, true, Ground.Woods | Ground.HillTypes | Ground.Marsh | Ground.Snow),
        [SiteKind.Monastery] = ("修道院", "花费金币治疗当前队伍的负伤英雄与士兵", 0, true, Ground.Plains | Ground.Woods | Ground.Hills | Ground.SnowHills),
        [SiteKind.Observatory] = ("星穹观测台", "观测即将发生的世界事件", 0, true, Ground.Highlands),
        [SiteKind.Gate] = ("永恒之门", "两扇相连的远古传送门，可随时往返", 0, true, Ground.AllLand),
        [SiteKind.Abyss] = ("深渊裂口", "七层英雄挑战 · 通关额外获得三只七阶超大宝箱和五阶圣遗物 · 冷却 60 天", 0, true, Ground.Highlands | Ground.Marsh | Ground.Desert),
        [SiteKind.Caravan] = ("收购商队", "按正常售价的 150% 收购指定类别的装备", 3, false, Ground.Open | Ground.HillTypes | Ground.Oasis),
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
    }

    private readonly Random random;
    internal Func<float> equipmentProgress;
    public readonly SiteKind kind;
    public string Name => kind == SiteKind.Dungeon ? $"地下城 · {DungeonThemes.Name(Theme)}" : rules[kind].name;
    public string Description => rules[kind].description;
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
    public bool BuysItems => kind is SiteKind.Wanderer or SiteKind.Jeweler or SiteKind.Caravan;
    public bool IsYield => kind is SiteKind.Watermill or SiteKind.Windmill or SiteKind.Mine;
    public bool IsHunt => kind is SiteKind.Survey or SiteKind.Hunter;
    public bool IsMerchant => kind is SiteKind.Wanderer or SiteKind.BlackMarket or SiteKind.Goblin
        or SiteKind.Jeweler or SiteKind.Blueprint or SiteKind.Exchange or SiteKind.Caravan;

    public AdventureSite(SiteKind kind, int day, int seed, Func<float> equipmentProgress = null,
        Func<float> merchantProgress = null, DungeonTheme? dungeonTheme = null, Func<string, bool> hasPlan = null, int? floorCount = null)
    {
        this.kind = kind;
        this.equipmentProgress = IsMerchant ? merchantProgress ?? equipmentProgress : equipmentProgress;
        random = new Random(seed);
        Expires = Permanent ? int.MaxValue : day + Period;
        if (IsRecruitment) StockRecruits(day);
        else if (kind == SiteKind.Dungeon) CreateDungeon(seed, dungeonTheme, floorCount);
        else if (IsYield) RollReward();
        else if (IsMerchant) StockShop(hasPlan);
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

    private InventoryItem Equipment(float progress)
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
        equipment.SetQuality(quality);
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

    private void StockShop(Func<string, bool> hasPlan)
    {
        float progress = Mathf.Clamp(equipmentProgress?.Invoke() ?? 1f, 1f, 7f);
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
                bool cheap = kind == SiteKind.Goblin;
                for (int i = 0; i < 6; i++)
                {
                    InventoryItem item = i < 4
                        ? Material(Rank()).CreateInstance().ToInventoryItem(random.Next(3, 9))
                        : Equipment(progress);
                    Add(item, cheap ? 0.7f : 0.85f);
                }
                break;
            case SiteKind.BlackMarket:
                for (int i = 0; i < 4; i++)
                    Add(Equipment(progress), 0.9f);
                Add(ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId).ToInventoryItem(10), 0.8f);
                int blueprintRank = Rank();
                var advanced = new List<EquipmentDefinition>();
                foreach (var d in EquipmentRegistry.Definitions) if (d.rank == blueprintRank) advanced.Add(d);
                var unknown = advanced.FindAll(d => hasPlan?.Invoke(d.id) != true);
                AddBlueprint(EquipmentBlueprintItemRules.GetItemId(Pick(unknown.Count > 0 ? unknown : advanced).id), 0.9f);
                break;
            case SiteKind.Jeweler:
                for (int i = 0; i < 4; i++)
                {
                    int rawTier = 1 + (Rank() - 1) / 3;
                    int number = (rawTier - 1) * RawGemRules.SeriesCount + random.Next(1, RawGemRules.SeriesCount + 1);
                    Add(ItemRegistry.CreateInstance($"raw_gem_{number}").ToInventoryItem(), 0.8f);
                }
                for (int i = 0; i < 2; i++)
                {
                    int level = GemTier(Rank());
                    var gems = new List<GemDefinition>();
                    foreach (var gem in GemRegistry.Definitions) if (gem.rank == level) gems.Add(gem);
                    var d = Pick(gems);
                    Add(GemRegistry.CreateInstance(d.id, new GemAttributes
                    {
                        quality = random.Next(60, 301), luster = random.Next(60, 301),
                        pattern = random.Next(60, 301), sourceStoneCount = d.RequiredSocketLevel
                    }).ToInventoryItem(), 0.85f);
                }
                break;
            case SiteKind.Blueprint:
                var used = new HashSet<string>();
                int equipmentPlans=random.Next(4,8);
                for (int i = 0; i < equipmentPlans+2; i++)
                {
                    int tier = Rank();
                    var ids = new List<string>();
                    if (i < equipmentPlans)
                    {
                        foreach (var d in EquipmentRegistry.Definitions)
                            if (d.rank == tier) ids.Add(EquipmentBlueprintItemRules.GetItemId(d.id));
                    }
                    else
                    {
                        foreach (var d in GemRegistry.Definitions)
                            if (d.rank == GemTier(tier)) ids.Add(GemBlueprintItemRules.GetItemId(d.id));
                    }
                    ids.RemoveAll(used.Contains);
                    var newPlans = ids.FindAll(listing => hasPlan?.Invoke(BlueprintOffer.Find(listing).id) != true);
                    string id = Pick(newPlans.Count > 0 ? newPlans : ids);
                    used.Add(id);
                    AddBlueprint(id, 0.75f);
                }
                break;
            case SiteKind.Exchange:
                for (int i = 0; i < 6; i++)
                {
                    int rank = Rank();
                    var pay = Material(rank);
                    offers.Add(new Offer { payment = pay, item = Material(rank, false, pay.id).CreateInstance().ToInventoryItem(4) });
                }
                break;
            case SiteKind.Caravan:
                var categories = new List<string>();
                foreach (var d in EquipmentRegistry.Definitions)
                    if (!string.IsNullOrEmpty(d.category) && !categories.Contains(d.category)) categories.Add(d.category);
                while (wanted.Count < 3 && categories.Count > 0)
                {
                    string category = Pick(categories);
                    categories.Remove(category);
                    wanted.Add(category);
                }
                break;
        }
    }

    public bool Buy(Offer offer, float now, InventorySystem bag, ref int gold, out string message)
    {
        if (now >= Expires || !IsMerchant || !offers.Contains(offer) || offer.sold)
        { message = "商品已失效。"; return false; }
        if (offer.blueprint != null && bag.Blueprints.HasBlueprint(offer.blueprint.id))
        { message = "已获得该图纸，未扣费。"; return false; }
        if (gold < offer.price) { message = "金币不足。"; return false; }
        List<InventoryItem> paid = null;
        if (offer.payment != null && !bag.TryConsumeItem(offer.payment.id, 3,
            ItemQualityRules.Bit(ItemQuality.Normal), false, out paid))
        { message = "需要 3 份指定的普通品质材料。"; return false; }
        bool granted = offer.blueprint != null ? bag.Blueprints.Grant(offer.blueprint.id) : bag.AddItem(offer.item);
        if (!granted)
        {
            if (paid != null) foreach (var stack in paid) bag.AddItem(stack);
            message = "背包空间不足，未扣除费用。";
            return false;
        }
        gold -= offer.price;
        offer.sold = true;
        message = offer.blueprint != null ? $"已获得{offer.blueprint.name} ×1。" :
            $"已获得 {offer.item.displayName} ×{offer.item.quantity}。";
        return true;
    }

    public int Quote(InventoryItem item)
    {
        if (item == null || item.quantity <= 0 || item.equipment?.isLocked == true ||
            TreasureChest.IsChest(item.item?.definitionId)) return 0;
        if (kind == SiteKind.Caravan)
            return RemainingOrders > 0 && item.equipment != null && wanted.Contains(item.equipment.category)
                ? Mathf.RoundToInt(item.equipment.SalePrice * 1.5f) : 0;
        if (kind == SiteKind.Jeweler && (item.item?.type is ItemType.RawGem or ItemType.Gem))
            return Mathf.Max(1, Mathf.RoundToInt(Value(item) * 0.8f));
        if (kind == SiteKind.Wanderer && (item.equipment != null || item.item != null))
            return Mathf.Max(1, Mathf.RoundToInt(Value(item) * 0.75f));
        return 0;
    }

    public bool Sell(InventoryItem item, float now, InventorySystem bag, ref int gold, out string message,
        CraftBlessing blessing = null)
    {
        int price = Quote(item);
        if (now >= Expires || price <= 0 || !bag.RemoveItem(item))
        { message = "收购已结束或物品已不在背包。"; return false; }
        if (kind == SiteKind.Caravan) RemainingOrders--;
        gold += price;
        message = $"已出售 {item.displayName} ×{item.quantity}，获得 {price} 金币。";
        return true;
    }
}
