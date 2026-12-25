using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

internal enum Guild { Mine, Forest, Forge, Jewel, Magic, Knight, Explorer, Lord }

internal sealed class GuildOffice
{
    internal Guild kind;
    internal Faction lord;
    internal int reputation, awarded, issued, race, closed = -1, focus;
    internal long credit;
    internal bool boughtSeal;
    internal int supplyTier=1, boardTier=1;
    internal Func<EquipmentDefinition,bool> heroGear;
    internal List<GuildOrder> board = new();
    internal List<GuildLot> lots = new();
    internal List<GuildBranch> branches = new();
    internal int Fame => lord?.PlayerReputation ?? reputation;
    internal int Level => Fame >= 500 ? 3 : Fame >= 200 ? 2 : Fame >= 50 ? 1 : 0;
    internal int Slots => Level switch {0=>4,1=>6,2=>9,_=>12};
    internal string Name => lord != null ? lord.displayName.TrimEnd('领') + "领主府" : Names[(int)kind];
    internal string Seal => "guild_seal_" + (lord?.id ?? kind.ToString());
    internal string SealName => lord == null ? Seals[(int)kind] : lord.displayName + "调令";
    internal static readonly string[] Names = {"深岩矿业行会","苍林猎人行会","红炉工匠协会","七曜宝石协会","星环法师议会","白银骑士团","远行者公会","领主府"};
    internal static readonly string[] Seals = {"深岩调拨卷","苍林征集卷","红炉调货卷","七曜寻珍卷","星环秘藏卷","白银军需卷","远行补给卷"};
    internal static readonly string[] Ranks = {"陌生","友善","信赖","尊敬"};
    internal static readonly int[] Thresholds = {0,50,200,500,1000};
    internal static readonly int[] Deadlines = {12,18,24,30,40};
    internal static readonly string[] Grades = {"普通","困难","精英","大师","传奇"};
    internal static readonly int[] Rewards = {60,120,220,360,600};
    internal static readonly int[] Chance = {5,12,25,50,100};
    private static readonly int[] multipliers={10,13,17,22,29,38,50};
    internal static int Scale(int amount, int tier) =>
        (amount * multipliers[Mathf.Clamp(tier,1,7)-1]+5)/10;
    internal bool CanExchange(int day) => closed < 0 || day < closed + 30;
    internal bool Visible(int day) => CanExchange(day) || board.Any(t=>t.Completed);
    internal int OpenAt(int index) => index < 4 ? 0 : index < 6 ? 1 : index < 9 ? 2 : 3;
    internal static int Quality(int index) => index switch {5 or 7 or 10 => 1, 8 or 11 => 2, _ => 0};

    internal void RegisterSeal()
    {
        var existing=ItemRegistry.Find(Seal);
        if (existing==null)
            ItemRegistry.Register(new ItemDefinition {id=Seal, displayName=SealName, type=ItemType.Special, rank=1});
        else if (lord!=null) existing.displayName=SealName;
    }
    internal void GiveSeals(InventorySystem bag, int n)
    {
        RegisterSeal();
        bag.Receive(ItemRegistry.CreateInstance(Seal).ToInventoryItem(n));
    }
    internal void Promote(InventorySystem bag)
    {
        while (awarded < Level) GiveSeals(bag, ++awarded);
    }
    internal string Pay(int grade, int stage, int fame, InventorySystem bag, Random rng, float ratio = 1f)
    {
        int points = Mathf.Max(1,Mathf.RoundToInt(Scale(Rewards[grade],stage) * ratio));
        credit += points;
        if (lord == null) reputation = Mathf.Min(1000, reputation + fame);
        else if (fame>0) lord.GainReputation(fame);
        int bonus = rng.Next(100) < Chance[grade]*ratio ? (grade == 4 ? rng.Next(1,3) : 1) : 0;
        if (bonus > 0) GiveSeals(bag,bonus);
        Promote(bag);
        return $"{Name}贡献 +{points}" + (bonus>0 ? $"，{SealName} ×{bonus}" : "");
    }

    internal string Exchange(GuildLot lot, int day, InventorySystem bag, CraftBlessing blessing, Random rng)
    {
        int i = lots.IndexOf(lot);
        if (!CanExchange(day) || i < 0 || i >= Slots || lot.sold) return "该供应已失效。";
        if (lot.OwnedPlan(bag))
            return "已获得该图纸，未扣除贡献。";
        if (credit < lot.price) return "贡献不足。";
        if (!bag.CanStoreBatch(lot.goods.Where(x => BlueprintOffer.Find(x.item?.definitionId) == null)))
            return "储物空间或材料堆叠余量不足，未扣除贡献。";
        lot.sold = true;
        credit -= lot.price;
        var labels = new List<string>();
        foreach (var x in lot.goods)
        {
            string label = $"{x.displayName} ×{x.quantity}";
            if (x.key != null) label = TreasureChest.Award(bag,x,blessing,rng);
            else if (BlueprintOffer.Find(x.item?.definitionId) is BlueprintOffer plan) bag.Blueprints.Grant(plan.id,x.quantity);
            else bag.Receive(x);
            labels.Add(label);
        }
        return "已领取 " + string.Join("、",labels);
    }

    internal bool BuySeal(InventorySystem bag)
    {
        if (closed >= 0 || boughtSeal || credit < 60) return false;
        boughtSeal = true;
        credit -= 60;
        GiveSeals(bag,1);
        return true;
    }
    internal bool Reroll(InventorySystem bag, Random rng)
    {
        if (closed >= 0 || !bag.TryConsumeItem(Seal,1)) return false;
        Supply(bag,rng);
        return true;
    }
    internal void Supply(InventorySystem bag, Random rng)
    {
        var state=UnityEngine.Random.state;
        try
        {
            lots.Clear();
            for (int i=0;i<12;i++) lots.Add(GuildSupply.Roll(this,i,bag,rng));
        }
        finally { UnityEngine.Random.state=state; }
    }
}

internal sealed partial class GuildLeague
{
    internal List<GuildOffice> offices = new();
    internal Random rng;
    internal int day = -1, forge = 1, battle = 1, gem = 1, mining = 1, hunting = 1, dungeon = 1;
    internal Func<EquipmentDefinition,bool> heroGear;
    internal const int Period=3;
    internal Func<Technology,int> technology;
    internal Func<GuildOffice,GuildOrder,bool> spawnTarget;
    internal Action<MapWarband> releaseTarget;
    internal Func<Vector2Int,int> region;
    internal Func<string,bool> hasPlan;
    internal int Capacity => technology?.Invoke(Technology.GuildContracts) ?? 2;
    internal int BoardSize => technology?.Invoke(Technology.GuildBoard) ?? 3;
    internal Func<int> visitorCount;
    internal int Active => (visitorCount?.Invoke() ?? 0) + offices.Sum(g => g.board.Count(t=>t.accepted));
    internal GuildLeague(int seed) { rng = new Random(seed); }
    internal void RefreshStanding(Faction owner,InventorySystem bag)
    {
        var g=Lord(owner);
        if(g==null || g.closed>=0) return;
        g.Promote(bag);
    }
    internal void Restore()
    {
        foreach (var g in offices)
        {
            g.RegisterSeal();
            foreach (var t in g.board)
                if(t.spec==null) Migrate(t,g);
            if(g.lord!=null && g.closed<0 && g.lots.Count==12 && g.lots[1].product!=GuildProduct.Plan)
                g.lots[1]=GuildSupply.Roll(g,1,null,rng);
        }
    }
#if UNITY_EDITOR
    internal void SeedExchangeTest(InventorySystem bag)
    {
        foreach(var g in offices)
        {
            if (g.lord==null) g.reputation=1000;
            else g.lord.GainReputation(1000);
            g.awarded=g.Level;
            g.credit=1_000_000;
            int needed=100-bag.GetQuantity(g.Seal);
            if(needed>0) g.GiveSeals(bag,needed);
            g.board.Clear();
            g.issued=0;
            Fill(g);
        }
    }
#endif
    internal bool Remove(GuildOffice g,GuildOrder t)
    {
        if(!g.board.Remove(t)) return false;
        if (t.spec?.enemy!=null)
        {
            releaseTarget?.Invoke(t.spec.enemy);
            t.spec.enemy=null;
        }
        return true;
    }
    internal bool Assigned(MapWarband unit) => unit!=null && offices.Any(g=>g.board.Any(t=>t.spec?.enemy==unit && t.accepted));
    internal void ObserveDeliveries(InventorySystem bag)
    {
        foreach(var g in offices)
            foreach(var t in g.board)
                if(t.accepted && t.Delivery && !t.Completed && day<t.end) t.Ready(bag);
    }
    internal GuildOffice Lord(Faction faction) => faction == null ? null : offices.Find(g=>g.lord == faction);
    internal int Stage(Guild kind) => Mathf.Clamp(kind switch {
        Guild.Mine => Math.Max(mining,forge),
        Guild.Forest => Math.Max(hunting,battle),
        Guild.Magic or Guild.Jewel => Math.Max(forge,gem),
        Guild.Explorer => Math.Max(dungeon,battle),
        Guild.Knight => Math.Max(forge,battle),
        Guild.Lord => Math.Max(forge,battle),
        _ => forge
    },1,7);

    internal void Close(Faction f,int now)
    {
        var g=Lord(f);
        if (g==null || g.closed>=0) return;
        g.closed=now;
        g.branches.Clear();
        foreach(var t in g.board.ToArray())
            if(!t.accepted || !t.Completed) Remove(g,t);
    }
    internal void Tick(int now, InventorySystem bag, List<WorldLocation> cities)
    {
        if (day == now) return;
        ObserveDeliveries(bag);
        int last = day;
        day = now;
        if (offices.Count==0)
            for (int k=0;k<7;k++) offices.Add(new GuildOffice{kind=(Guild)k});
        foreach (var f in FactionRegistry.Factions)
            if (f.ActiveCity && Lord(f)==null) offices.Add(new GuildOffice{kind=Guild.Lord,lord=f});
        foreach (var g in offices)
        {
            if (g.lord?.defeated == true) Close(g.lord,day);
            if (g.closed>=0) continue;
            if (g.lord!=null && cities.Find(c=>c.ownerFactionId==g.lord.id) is WorldLocation seat)
                g.race=(int)seat.race;
            if (g.kind==Guild.Knight) g.heroGear=heroGear;
            g.RegisterSeal();
            g.Promote(bag);
            g.supplyTier=Stage(g.kind);
            foreach(var t in g.board.ToArray())
                if (t.accepted && day>=t.end && !t.Completed) Remove(g,t);
            if (last<0 || last/Period!=now/Period || g.issued==0)
            {
                g.board.RemoveAll(t=>!t.accepted);
                g.issued=0;
                g.boardTier=g.supplyTier;
                Fill(g);
            }
            if (last<0 || last/7!=now/7 || g.lots.Count==0)
            {
                g.boughtSeal=false;
                g.Supply(bag,rng);
            }
            if (last<0 || last/3!=now/3 || g.branches.Count==0)
            {
                g.branches.Clear();
                foreach (var city in cities)
                    if (GuildBranch.Hosts(city,g)) g.branches.Add(new GuildBranch(city,g,bag,rng));
                // 小地图也必须能找到全部行业。仅缺席的行会补设巡回分会。
                if (g.lord==null && g.branches.Count==0 && cities.Count>0)
                {
                    var host=cities.OrderBy(c=>offices.Sum(o=>o.branches.Count(b=>b.city==c))).First();
                    g.branches.Add(new GuildBranch(host,g,bag,rng));
                }
            }
        }
    }

    internal string Accept(GuildOffice g, GuildOrder order, InventorySystem bag=null)
    {
        if (g.closed>=0 || !g.board.Contains(order) || order.accepted) return "委托已失效。";
        if (Active>=Capacity) return $"当前最多同时接取 {Capacity} 份，可研究「多方缔约」。";
        if (order.spec?.targetKind!=GuildTarget.None && spawnTarget?.Invoke(g,order)!=true)
            return "当前没有可用的目标位置，请稍后再接取。";
        order.accepted=true;
        order.end=day+GuildOffice.Deadlines[order.grade];
        if (order.Delivery && bag!=null && order.Ready(bag)) return $"「{order.title}」已备齐，可直接交货。";
        return $"已接取「{order.title}」，还剩 {order.end-day} 天。";
    }
    internal string Submit(GuildOffice g, GuildOrder t, InventorySystem bag)
    {
        if (!g.board.Contains(t) || !t.accepted || (day>=t.end && !t.Completed) || !t.Ready(bag)) return "委托条件尚未满足或已过期。";
        if (!t.Deliver(bag)) return "仓库物品已变动，请重新确认。";
        Remove(g,t);
        int previous=g.Fame;
        string receipt=g.Pay(t.grade,t.tier,t.fame,bag,rng);
        return $"{receipt}，声望 +{g.Fame-previous}。";
    }
}
