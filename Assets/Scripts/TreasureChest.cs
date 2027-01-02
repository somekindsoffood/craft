using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

public enum ChestType { Supplies, Arsenal, Workshop, Jewels, Dungeon, Runes }
public enum ChestSize { Small, Medium, Large, Huge }

[Serializable]
public sealed class ChestKey
{
    public string category;
    public int rank;
    public EquipmentQuality quality;
    public string Label => $"{category} · 至少{rank}阶 · {EquipmentQualityRules.Label(quality)}及以上";
    public bool Matches(EquipmentItem gear) => gear != null && gear.category == category &&
        gear.rank >= rank && gear.quality >= quality;
}

// 同一抽的装备、材料或加工品一起展示。每个条目单独保存、发放并列入历史。
// 收取时留下独立快照，保证详情仍是开出时的属性和数量。发放进度只取决于 ChestRun.revealed。
[Serializable]
internal sealed class ChestPrize
{
    internal InventoryItem goods;
    internal string plan, bias;
    internal bool tool, main;
    internal ForgeId part;
    internal string icon, title, detail;
    internal int count=1;
    // 沿用存档字段名。每抽首件记录该抽的条目数，旧档中未分组的物品仍逐件领取。
    internal int gearBatch;
    internal ItemKinds.Kind Kind => part!=ForgeId.空 ? ItemKinds.Kind.特殊物品 :
        plan!=null ? ItemKinds.Kind.图纸 : goods?.equipment!=null ? ItemKinds.Kind.装备 : ItemKinds.Identify(icon);

    internal string TypeLabel
    {
        get
        {
            if(part!=ForgeId.空) return main?"主工具":"工具模块";
            if(plan!=null) return GemRegistry.Find(plan)!=null?"宝石图纸":"装备图纸";
            if(goods?.equipment is EquipmentItem gear) return "装备 · "+gear.category;
            if(goods?.item is GameItem item)
            {
                if(item.definitionId==EquipmentBlueprintItemRules.ScrollId) return "特殊物品 · 升星卷轴";
                if(CraftRelic.Find(item.definitionId)!=null) return "特殊物品 · 圣遗物";
                return item.TypeLabel;
            }
            return Kind==ItemKinds.Kind.无 ? "物品" : Kind.ToString();
        }
    }
    internal EquipmentQuality quality=EquipmentQuality.Qualified;

    internal static ChestPrize Item(InventoryItem entry)
    {
        var gear=entry.equipment;
        var item=entry.item;
        var prize=new ChestPrize { goods=entry, count=entry.quantity,
            icon=gear?.definitionId ?? item.definitionId, title=entry.displayName };
        if(gear!=null)
        {
            prize.quality=gear.quality;
            prize.detail=$"{gear.rank}阶  ·  {gear.QualityLabel}  ·  强化点 {gear.processingPoints}";
        }
        else
        {
            prize.quality=item.quality switch {
                ItemQuality.Perfect=>EquipmentQuality.Legendary, ItemQuality.Fine=>EquipmentQuality.Excellent,
                _=>EquipmentQuality.Qualified };
            prize.detail=(item.rank>0 ? $"{item.rank}阶  ·  " : "")+
                (InventorySystem.IsMaterial(item.type) ? item.QualityLabel+"材料" : "物品");
        }
        return prize;
    }

    internal static ChestPrize Blueprint(string id)
    {
        var gem=GemRegistry.Find(id);
        return new ChestPrize { plan=id,
            icon=gem!=null ? GemBlueprintItemRules.GetItemId(id) : EquipmentBlueprintItemRules.GetItemId(id),
            title=(gem?.displayName ?? EquipmentRegistry.Find(id).displayName)+"图纸",
            detail=gem!=null ? "宝石图纸" : "装备图纸", quality=EquipmentQuality.Epic };
    }

    // 展示时固定工具或重复图纸的转换结果。收取前不入库、不解锁，存档恢复后不再抽取。
    internal void Prepare(InventorySystem bag,int tier,Random rng)
    {
        if(tool && part==ForgeId.空)
        {
            var pick=WorkshopLoot.RollPart(bag,main,tier,bias,rng,out int rolledTier);
            if(pick==null) { Scrolls(WorkshopLoot.ScrollCount(main,rolledTier)); return; }
            part=pick.id;
            title=pick.Name;
            detail=$"{pick.tier}阶{(main?"工具":"模块")}";
            quality=EquipmentQuality.Epic;
        }
        if(plan!=null && bag.Blueprints.HasBlueprint(plan)) ConvertPlan(tier);
    }

    internal void Grant(InventorySystem bag,int tier)
    {
        if(tool)
        {
            if(bag.Workshop?.Invoke()?.UnlockPart(part)==true)
            {
                detail+="  ·  已解锁";
                return;
            }
            Scrolls(WorkshopLoot.ScrollCount(main,ForgePart.Get(part).tier));
        }
        else if(plan!=null)
        {
            if(!bag.Blueprints.HasBlueprint(plan) && bag.Blueprints.Grant(plan))
            {
                detail+="  ·  已学习";
                return;
            }
            // 暂缓收取期间可能从其他来源取得相同图纸或工具。
            ConvertPlan(tier);
        }
        var award=goods;
        goods=award.equipment!=null ? award.equipment.Copy().ToInventoryItem() :
            award.item.Copy().ToInventoryItem(award.quantity);
        EconomyRules.Give(bag,award);
    }

    private void ConvertPlan(int tier) =>
        Scrolls(EquipmentBlueprintItemRules.ScrollCost(GemRegistry.Find(plan)?.rank ?? EquipmentRegistry.Find(plan)?.rank ?? tier));

    private void Scrolls(int n)
    {
        tool=false;
        part=ForgeId.空;
        plan=null;
        icon=EquipmentBlueprintItemRules.ScrollId;
        title="升星卷轴";
        detail="重复奖励已转换";
        count=n;
        goods=ItemRegistry.CreateInstance(icon).ToInventoryItem(n);
    }
}

[Serializable]
internal sealed class ChestRun
{
    internal string chestId, name;
    internal int tier, opened, total, revealed;
    internal List<ChestPrize> prizes=new();
    internal bool More => revealed<prizes.Count || opened<total;
    // revealed 沿用旧档含义，仅统计已实际收取的条目。
    internal bool displaying;
    internal int BatchCount => revealed<prizes.Count ? Math.Max(1,prizes[revealed].gearBatch) : 0;
    internal int VisibleCount => revealed+(displaying?BatchCount:0);

    // 进度按抽取次数计算，历史栏和入库仍按物品条目计算。旧存档缺少分组时只显示格数。
    internal string DrawProgress()
    {
        int shown=0, totalDraws=0, seen=VisibleCount;
        for(int i=0;i<prizes.Count;)
        {
            int size=prizes[i].gearBatch;
            if(size<=0 || size>prizes.Count-i) return $"已展示 {seen} 格物品";
            i+=size;
            totalDraws++;
            if(i<=seen) shown++;
        }
        return $"抽取进度    {shown} / {totalDraws}      已展示 {seen} 格物品";
    }
    internal ChestPrize Current => VisibleCount>0 ? prizes[VisibleCount-1] : null;
}

public static class TreasureChest
{
    private static readonly string[] types = { "补给", "军械", "工坊", "宝石", "遗迹" };
    private static readonly string[] sizes = { "小型", "中型", "大型", "超大型" };
    internal static Random random = new();
    private static readonly int[] minDraws = {3,4,8,12}, maxDraws = {3,7,11,16};
    private static readonly Dictionary<string, (ChestRewards.Pool pool, ChestSize size, int theme)> catalog = new();
    private static string Id(ChestType type, ChestSize size, int tier) => $"chest_{type}_{size}_{tier}";

    internal static void RegisterAll()
    {
        var legacyPools = new ChestRewards.Pool[types.Length];
        for (int t = 0; t < types.Length; t++)
        for (int s = 0; s < 3; s++)
        for (int rank = 1; rank <= 7; rank++)
        {
            string id = Id((ChestType)t, (ChestSize)s, rank);
            catalog[id] = (legacyPools[t] ??= new ChestRewards.Pool((ChestType)t), (ChestSize)s, t);
            ItemRegistry.Register(new ItemDefinition
            {
                id = id, displayName = $"{rank}阶{sizes[s]}{types[t]}箱", type = ItemType.Miscellaneous,
                rank = rank, value = 0, canStack = false
            });
        }
        for (int rank = 1; rank <= 7; rank++)
        for (int theme = 0; theme < 3; theme++)
        for (int size = 0; size < sizes.Length; size++)
        {
            string id = ThemeId(rank, theme, (ChestSize)size);
            var pool = ChestRewards.Themes[rank - 1, theme];
            catalog[id] = (pool, (ChestSize)size, theme);
            ItemRegistry.Register(new ItemDefinition
            {
                id = id, displayName = $"{rank}阶{sizes[size]}{pool.name}宝箱",
                type = ItemType.Miscellaneous, rank = rank, canStack = false
            });
        }
    }

    internal static string ThemeId(int tier, int theme, ChestSize size) => $"chest_theme{theme}_{size}_{tier}";

    internal static string SizeLabel(ChestSize size) => sizes[(int)size];
    internal static string SizeLabel(string id) =>
        catalog.TryGetValue(id,out var entry) ? sizes[(int)entry.size] : "宝箱";

    public static InventoryItem Create(int theme, ChestSize size, int tier, Random rng)
    {
        var chest = ItemRegistry.CreateInstance(ThemeId(tier, theme, size)).ToInventoryItem();
        return chest;
    }

    // 购买、兑换、战利品与委托都在首次取得时结算。转存、读档、溢出补领只走 Receive。
    public static string Award(InventorySystem bag, InventoryItem chest, CraftBlessing blessing,
        List<(string,int)> icons = null)
    {
        string id = chest.item.definitionId;
        int count = chest.quantity;
        bag.Receive(chest);
        icons?.Add((id, count));
        string label = chest.displayName + (count > 1 ? $" ×{count}" : "");
        if (blessing == null || count <= 0 || !catalog.TryGetValue(id, out var entry)) return label;

        int hits = Math.Min(blessing.LuckyChestsLeft, count);
        if (hits > 0)
        {
            int rank = chest.item.rank;
            ChestSize size = blessing.BonusChestSize;
            string bonusId = entry.pool.name == null ? Id((ChestType)entry.theme, size, rank)
                : ThemeId(rank, entry.theme, size);
            for (int i = 0; i < hits; i++)
            {
                // 额外宝箱直接入库，既不触发赐福，也不参与充能。
                bag.Receive(ItemRegistry.CreateInstance(bonusId).ToInventoryItem());
                blessing.ConsumeLuckyChest();
            }
            icons?.Add((bonusId,hits));
            label += $"、{ItemRegistry.Find(bonusId).displayName}" + (hits > 1 ? $" ×{hits}" : "") + "（幸运赐福）";
        }
        if (count > hits)
            blessing.AddCharge(BlessingKind.Luck, (count - hits) * CraftBlessing.ChargePerChest(entry.size));
        return label;
    }

    internal static bool IsLegacyChest(string id) =>
        id != null && catalog.TryGetValue(id, out var entry) && entry.pool.name == null;

    // 早期存档中的通用箱沿用相同位阶和尺寸的主题箱图标。
    internal static string ChestArtId(string id) =>
        catalog.TryGetValue(id,out var chest) && chest.pool.name==null ?
            ThemeId(ItemRegistry.Find(id).rank,chest.theme%3,chest.size) : id;

    public static bool IsChest(string id) => id != null && catalog.ContainsKey(id);
    public static int Draws(ChestSize size, Random rng) =>
        rng.Next(minDraws[(int)size], maxDraws[(int)size] + 1);

    internal static ChestRewards.Pool Preview(string id,out string draws,out int themed)
    {
        var info=catalog[id];
        int size=(int)info.size;
        draws=minDraws[size]==maxDraws[size] ? minDraws[size].ToString() : $"{minDraws[size]}–{maxDraws[size]}";
        themed=info.pool.ThemeDraws(info.size);
        return info.pool;
    }

    public static void Describe(InventoryItem entry, List<string> lines)
    {
        if (!catalog.TryGetValue(entry.item.definitionId, out var chest)) return;
        int sizeIndex = (int)chest.size;
        string count = sizeIndex == 0 ? "3" : $"{minDraws[sizeIndex]}–{maxDraws[sizeIndex]}";
        lines.Add($"存入基地后双击开箱 · 抽取 {count} 次");
        chest.pool.Describe(chest.size, lines);
    }

    public static bool Open(InventorySystem bag, InventoryItem chest, Random rng, out string message,
        List<(string text, List<string> icons)> receipt = null) =>
        Unseal(bag,chest,rng,out message,receipt,null);

    // 非交互调用仍一次结算。背包开箱首次揭晓时才消耗箱子，之后逐件收取。
    internal static bool Unseal(InventorySystem bag, InventoryItem chest, Random rng, out string message,
        List<(string text, List<string> icons)> receipt, List<ChestPrize> prizes)
    {
        message = "无法打开宝箱。";
        if (bag == null || chest?.item == null || !catalog.TryGetValue(chest.item.definitionId, out var info))
            return false;
        if (!bag.IsWarehouse) { message = "请先把宝箱存入基地仓库。"; return false; }
        if (!bag.GetItems().Contains(chest) || chest.quantity!=1) return false;
        var parts=new List<(int index,bool main,string bias)>();
        int offset=receipt?.Count??0;
        var items = new List<InventoryItem>();
        var labels = new List<string>();
        var blueprints = new List<string>();
        int draws = Draws(info.size, rng);
        for (int i = 0; i < draws; i++)
        {
            int oldItems = items.Count, oldPlans = blueprints.Count;
            string label = info.pool.Draw(chest.item.rank, info.size, i, rng, bag.Blueprints, items, blueprints,
                (main,bias)=>parts.Add((i,main,bias)));
            labels.Add(label);
            if(prizes!=null)
            {
                int start=prizes.Count;
                if(parts.Count>0 && parts[parts.Count-1].index==i)
                {
                    var part=parts[parts.Count-1];
                    prizes.Add(new ChestPrize { tool=true, main=part.main, bias=part.bias });
                }
                for(int k=oldItems;k<items.Count;k++)
                    prizes.Add(ChestPrize.Item(items[k]));
                for(int k=oldPlans;k<blueprints.Count;k++) prizes.Add(ChestPrize.Blueprint(blueprints[k]));
                if(prizes.Count>start) prizes[start].gearBatch=prizes.Count-start;
                continue;
            }
            if (receipt == null) continue;
            var icons = new List<string>();
            for (int k=oldItems; k<items.Count; k++)
            {
                string id = items[k].equipment?.definitionId ?? items[k].item?.definitionId;
                if (id != null && !icons.Contains(id)) icons.Add(id);
            }
            for (int k=oldPlans; k<blueprints.Count; k++)
            {
                string id = blueprints[k];
                icons.Add(GemRegistry.Find(id) != null ? GemBlueprintItemRules.GetItemId(id) :
                    EquipmentBlueprintItemRules.GetItemId(id));
            }
            receipt.Add((label,icons));
        }
        if(prizes!=null && prizes.Count==0) return false;
        if(!bag.RemoveItem(chest)) return false;
        bag.ChestOpened?.Invoke();
        if(prizes!=null) { message=chest.displayName; return true; }
        foreach(var drop in parts)
        {
            var row=drop.index;
            labels[row]+=" · "+WorkshopLoot.Grant(bag,drop.main,chest.item.rank,drop.bias,rng);
            if(receipt!=null) receipt[offset+row]=(labels[row],receipt[offset+row].icons);
        }
        foreach (string id in blueprints) bag.Blueprints.Grant(id);
        foreach (var item in items) EconomyRules.Give(bag, item);
        message = string.Join("、", labels);
        return true;
    }
}
