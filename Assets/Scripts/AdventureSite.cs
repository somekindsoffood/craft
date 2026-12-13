using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

public enum SiteKind
{
    Watermill, Windmill, Mine, Wanderer, BlackMarket, Goblin, Jeweler, Blueprint, Exchange, Auction, Caravan,
    Dungeon, DwarfExpedition, ElfRetreat, HumanExiles, MercenaryCamp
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
            SiteKind.Wanderer => roll < 10 ? -2 : roll < 45 ? -1 : roll < 97 ? 0 : 1,
            SiteKind.BlackMarket => roll < 25 ? -1 : roll < 93 ? 0 : 1,
            SiteKind.Auction => roll < 15 ? -1 : roll < 90 ? 0 : 1,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        int cap = kind == SiteKind.Goblin ? 3 : kind == SiteKind.Wanderer ? 5 : EquipmentQualityRules.MaxRank;
        return Mathf.Clamp(stage + offset, EquipmentQualityRules.MinRank, cap);
    }

    public static EquipmentQuality Quality(SiteKind kind, int stage, int roll)
    {
        int step = EquipmentQualityRules.ClampRank(stage) - 1;
        bool auction = kind == SiteKind.Auction;
        if (auction || kind == SiteKind.BlackMarket)
        {
            // 同一次十万分位抽取。神话、圣灵占用传说以上的总概率，不能叠加。
            int rare = (10 + 15 * step) * (auction ? 2 : 1);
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
            SiteKind.Auction => (2 + 2 * step, 15 + 6 * step, 60 + 5 * step),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        if (roll < epic * 1000) return EquipmentQuality.Epic;
        if (roll < excellent * 1000) return EquipmentQuality.Excellent;
        if (roll < fine * 1000) return EquipmentQuality.Fine;
        return EquipmentQuality.Qualified;
    }
}

// 每个地点独立持有库存、领奖时间和出价。切换队伍或关闭窗口均不重置。
public sealed partial class AdventureSite
{
    private static readonly Dictionary<SiteKind, (string name, string description, int days, bool permanent)> rules = new()
    {
        [SiteKind.Watermill] = ("水车", "领取水车积攒的金币", 7, true),
        [SiteKind.Windmill] = ("风车", "领取一批随机材料", 7, true),
        [SiteKind.Mine] = ("废弃矿井", "取走矿井中积存的矿物", 5, true),
        [SiteKind.Wanderer] = ("流浪商人", "买卖装备与材料，货物随行程更换", 5, false),
        [SiteKind.BlackMarket] = ("黑市", "限量出售高品质装备、升星卷轴与稀有图纸", 3, false),
        [SiteKind.Goblin] = ("地精商店", "随机特卖，按标价七折出售", 3, false),
        [SiteKind.Jeweler] = ("宝石商人", "买卖原石与成品宝石", 5, false),
        [SiteKind.Blueprint] = ("图纸商人", "出售装备图纸和宝石图纸", 6, false),
        [SiteKind.Exchange] = ("材料交易所", "用指定的普通品质材料换取同阶材料", 5, false),
        [SiteKind.Auction] = ("拍卖行", "每天拍卖一件稀有装备，价高者得", 4, false),
        [SiteKind.Caravan] = ("收购商队", "按正常售价的 150% 收购指定类别的装备", 4, false),
        [SiteKind.Dungeon] = ("地下城", "仅限英雄出战，每攻克一层即可获得奖励", 7, false),
        [SiteKind.DwarfExpedition] = ("矮人远征营", "招募远征途中的矮人编队", 5, false),
        [SiteKind.ElfRetreat] = ("精灵隐居地", "招募林间隐居的精灵编队", 5, false),
        [SiteKind.HumanExiles] = ("人类流放地", "招募流亡的人类编队", 5, false),
        [SiteKind.MercenaryCamp] = ("雇佣兵营地", "招募各族雇佣兵，每七天补充一批兵源", 7, true),
    };

    public static IEnumerable<SiteKind> Kinds => rules.Keys;
    public static bool IsPermanent(SiteKind kind) => rules[kind].permanent;

    public sealed class Offer
    {
        public InventoryItem item;
        public int price;
        public ItemDefinition payment;
        public bool sold;
    }

    private readonly Random random;
    private readonly Func<float> equipmentProgress;
    public readonly SiteKind kind;
    public string Name => rules[kind].name;
    public string Description => rules[kind].description;
    public int Period => rules[kind].days;
    public bool Permanent => IsPermanent(kind);
    public int Expires { get; }
    public float ReadyAt { get; private set; }
    public int GoldReward { get; private set; }
    public InventoryItem Reward { get; private set; }
    public readonly List<Offer> offers = new();
    public readonly List<string> wanted = new();
    public int RemainingOrders { get; private set; } = 5;
    public bool BuysItems => kind is SiteKind.Wanderer or SiteKind.Jeweler or SiteKind.Caravan;
    public int AuctionEnd { get; private set; }
    public int Bid { get; private set; }
    public bool Leading { get; private set; }
    public int NextBid => Bid == 0 ? offers[0].price : Bid + Mathf.Max(1, offers[0].price / 10);
    private InventorySystem bidderBag;
    private float nextRival;
    private int rivalLimit;

    public AdventureSite(SiteKind kind, int day, int seed, Func<float> equipmentProgress = null,
        Func<float> enemyStrength = null)
    {
        this.kind = kind;
        this.equipmentProgress = equipmentProgress;
        random = new Random(seed);
        Expires = Permanent ? int.MaxValue : day + Period;
        if (IsRecruitment) StockRecruits(day);
        else if (kind == SiteKind.Dungeon) CreateDungeon(enemyStrength?.Invoke());
        else if (Permanent) RollReward();
        else if (kind == SiteKind.Auction) StartAuction(day);
        else StockShop();
    }

    private T Pick<T>(IReadOnlyList<T> items) => items[random.Next(items.Count)];

    private ItemDefinition Material(int rank, bool mineral = false, string exclude = null)
    {
        var choices = new List<ItemDefinition>();
        foreach (ItemDefinition d in ItemRegistry.Definitions)
        {
            if (d.rank != rank || d.id == exclude || !d.IsStackable) continue;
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
        else Reward = Material(Mathf.Max(1, stage - random.Next(2)), kind == SiteKind.Mine)
            .CreateInstance().ToInventoryItem(random.Next(4, 9));
    }

    public bool Claim(float now, InventorySystem bag, ref int gold, out string message)
    {
        if (!Permanent || IsRecruitment || now < ReadyAt) { message = "奖励尚未备好。"; return false; }
        if (Reward != null && !bag.AddItem(Reward)) { message = "背包空间不足。"; return false; }
        gold += GoldReward;
        message = Reward == null ? $"已领取 {GoldReward} 金币。" : $"已领取 {Reward.displayName} ×{Reward.quantity}。";
        ReadyAt = now + Period;
        RollReward();
        return true;
    }

    public static int Value(InventoryItem item) =>
        item.equipment?.SalePrice ?? Mathf.Max(1, item.item.value * item.quantity);

    private void Add(InventoryItem item, float factor)
    {
        offers.Add(new Offer { item = item, price = Mathf.Max(1, Mathf.RoundToInt(Value(item) * factor)) });
    }

    private void StockShop()
    {
        float progress = kind is SiteKind.Goblin or SiteKind.Wanderer or SiteKind.BlackMarket
            ? equipmentProgress?.Invoke() ?? 1f : 1f;
        switch (kind)
        {
            case SiteKind.Wanderer:
            case SiteKind.Goblin:
                bool cheap = kind == SiteKind.Goblin;
                for (int i = 0; i < 6; i++)
                {
                    InventoryItem item = i < 4
                        ? Material(random.Next(1, cheap ? 4 : 6)).CreateInstance().ToInventoryItem(random.Next(3, 9))
                        : Equipment(progress);
                    Add(item, cheap ? 0.7f : 1.15f);
                }
                break;
            case SiteKind.BlackMarket:
                for (int i = 0; i < 4; i++)
                    Add(Equipment(progress), 1.3f);
                Add(ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId).ToInventoryItem(10), 1.1f);
                var advanced = new List<EquipmentDefinition>();
                foreach (var d in EquipmentRegistry.Definitions) if (d.rank >= 5) advanced.Add(d);
                Add(ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.GetItemId(Pick(advanced).id)).ToInventoryItem(), 1.3f);
                break;
            case SiteKind.Jeweler:
                for (int i = 0; i < 4; i++)
                    Add(ItemRegistry.CreateInstance($"raw_gem_{random.Next(1, RawGemRules.Count + 1)}").ToInventoryItem(), 1.1f);
                for (int i = 0; i < 2; i++)
                {
                    var d = Pick(GemRegistry.Definitions);
                    Add(GemRegistry.CreateInstance(d.id, new GemAttributes
                    {
                        quality = random.Next(60, 301), luster = random.Next(60, 301),
                        pattern = random.Next(60, 301), sourceStoneCount = d.SocketCost
                    }).ToInventoryItem(), 1.2f);
                }
                break;
            case SiteKind.Blueprint:
                var ids = new List<string>();
                foreach (var d in EquipmentRegistry.Definitions) ids.Add(EquipmentBlueprintItemRules.GetItemId(d.id));
                for (int i = 0; i < 4; i++) AddBlueprint();
                ids.Clear();
                foreach (var d in GemRegistry.Definitions) ids.Add(GemBlueprintItemRules.GetItemId(d.id));
                for (int i = 0; i < 2; i++) AddBlueprint();
                void AddBlueprint()
                {
                    string id = Pick(ids);
                    ids.Remove(id);
                    Add(ItemRegistry.CreateInstance(id).ToInventoryItem(), 1f);
                }
                break;
            case SiteKind.Exchange:
                for (int rank = 1; rank <= 6; rank++)
                {
                    var pay = Material(rank);
                    offers.Add(new Offer { payment = pay, item = Material(rank, false, pay.id).CreateInstance().ToInventoryItem(2) });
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
        if (now >= Expires || kind == SiteKind.Auction || !offers.Contains(offer) || offer.sold)
        { message = "商品已失效。"; return false; }
        if (gold < offer.price) { message = "金币不足。"; return false; }
        List<InventoryItem> paid = null;
        if (offer.payment != null && !bag.TryConsumeItem(offer.payment.id, 3,
            ItemQualityRules.Bit(ItemQuality.Normal), false, out paid))
        { message = "需要 3 份指定的普通品质材料。"; return false; }
        if (!bag.AddItem(offer.item))
        {
            if (paid != null) foreach (var stack in paid) bag.AddItem(stack);
            message = "背包空间不足，未扣除费用。";
            return false;
        }
        gold -= offer.price;
        offer.sold = true;
        message = $"已获得 {offer.item.displayName} ×{offer.item.quantity}。";
        return true;
    }

    public int Quote(InventoryItem item)
    {
        if (item == null || item.quantity <= 0 || TreasureChest.IsChest(item.item?.definitionId)) return 0;
        if (kind == SiteKind.Caravan)
            return RemainingOrders > 0 && item.equipment != null && wanted.Contains(item.equipment.category)
                ? Mathf.RoundToInt(item.equipment.SalePrice * 1.5f) : 0;
        if (kind == SiteKind.Jeweler && (item.item?.type is ItemType.RawGem or ItemType.Gem))
            return Mathf.Max(1, Mathf.RoundToInt(Value(item) * 0.8f));
        if (kind == SiteKind.Wanderer && (item.equipment != null || item.item != null))
            return Mathf.Max(1, Mathf.RoundToInt(Value(item) * 0.55f));
        return 0;
    }

    public bool Sell(InventoryItem item, float now, InventorySystem bag, ref int gold, out string message)
    {
        int price = Quote(item);
        if (now >= Expires || price <= 0 || !bag.RemoveItem(item))
        { message = "收购已结束或物品已不在背包。"; return false; }
        if (kind == SiteKind.Caravan) RemainingOrders--;
        gold += price;
        message = $"已出售 {item.displayName} ×{item.quantity}，获得 {price} 金币。";
        return true;
    }

    private void StartAuction(int day)
    {
        offers.Clear();
        Add(Equipment(equipmentProgress?.Invoke() ?? 1f), 0.65f);
        AuctionEnd = day + 1;
        Bid = 0;
        Leading = false;
        nextRival = day + 0.25f;
        rivalLimit = offers[0].price * random.Next(11, 16) / 10;
    }

    public bool PlaceBid(float now, ref int gold, out string message, InventorySystem bidder = null)
    {
        if (kind != SiteKind.Auction || now >= AuctionEnd || Leading)
        { message = "本轮已结束或你已领先。"; return false; }
        int cost = NextBid;
        if (gold < cost) { message = "金币不足。"; return false; }
        gold -= cost;
        Bid = cost;
        Leading = true;
        bidderBag = bidder;
        message = $"出价 {Bid} 金币，当前领先。";
        return true;
    }

    // 离开拍卖行后仍按世界时间结算。先处理截止前的竞价，再交付并换拍。
    public void TickAuction(float now, InventorySystem bag, ref int gold, Action<string> announce)
    {
        if (kind != SiteKind.Auction) return;
        while (offers.Count > 0)
        {
            while (now >= nextRival && nextRival < AuctionEnd)
            {
                nextRival += 0.25f;
                if (NextBid > rivalLimit) continue;
                if (Leading)
                {
                    gold += Bid;
                    Leading = false;
                    announce($"其他买家出价更高，已退还 {Bid} 金币。");
                }
                Bid = NextBid;
            }
            if (now < AuctionEnd) return;
            if (Leading)
            {
                InventoryItem prize = offers[0].item;
                (bidderBag ?? bag).Receive(prize);
                bidderBag = null;
                announce($"竞拍成功，{prize.displayName} 已送入背包。");
                Leading = false;
            }
            if (AuctionEnd == Expires) { offers.Clear(); return; }
            StartAuction(AuctionEnd);
        }
    }
}
