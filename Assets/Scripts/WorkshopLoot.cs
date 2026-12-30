using System;
using System.Collections.Generic;
using System.Linq;

internal static class WorkshopLoot
{
    internal static readonly ForgePart[] Parts = ForgePart.All.Concat(ForgePart.ProcessingParts).Concat(ForgePart.MagicParts).ToArray();
    static readonly int[,] Odds = {
        {100,0,0,0},{85,15,0,0},{55,45,0,0},{35,55,10,0},{20,45,35,0},
        {15,35,45,5},{10,25,45,20},{5,15,45,35},{5,10,35,50}
    };

    static int Tier(int level,int rank,Random rng)
    {
        int row=level<5?0:level<9?1:level<13?2:level<17?3:level<21?4:level<25?5:level<30?6:level<35?7:8;
        int roll=rng.Next(100), tier=1;
        while(tier<4 && (roll-=Odds[row,tier-1])>=0) tier++;
        return Math.Min(tier,Math.Clamp((rank+2)/2,1,4));
    }

    static bool Matches(ForgePart p,string bias)
    {
        if(string.IsNullOrEmpty(bias)) return true;
        if(bias.Contains("材料")) return p.kind=='材';
        if(bias.Contains("宝石")) return "晶钻研".Contains(p.kind);
        if(bias.Contains("符文")) return "刻符".Contains(p.kind);
        if(bias.Contains("装饰")) return "饰绘".Contains(p.kind);
        if(bias.Contains("魔法")) return p.Station==BlacksmithFunction.Enchanting;
        if(bias.Contains("加工")) return p.Station==BlacksmithFunction.Processing;
        if(bias.Contains("锻造")) return p.Station==BlacksmithFunction.Forging;
        return true;
    }

    internal static IEnumerable<ForgePart> Available(BlacksmithWorkshopSystem shop,bool main,int tier) =>
        Parts.Where(p=>p.Main==main && p.tier==tier && !shop.RackFor(p.Station).owned.Contains(p.id));

    internal static string Scrolls(InventorySystem bag,int amount)
    {
        bag.Receive(ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId).ToInventoryItem(amount));
        return $"升星卷轴 ×{amount}";
    }

    internal static ForgePart RollPart(InventorySystem bag,bool main,int rank,string bias,Random rng,out int tier,int fixedTier=0)
    {
        var shop=bag.Workshop?.Invoke();
        tier=bias?.Contains("四阶")==true ? 4 : fixedTier>0 ? fixedTier : Tier(shop?.ForgeLevel??1,rank,rng);
        if(shop!=null)
            for(int t=tier;t>0;t--)
            {
                var pool=Available(shop,main,t).ToList();
                if(pool.Count==0) continue;
                var preferred=pool.Where(p=>Matches(p,bias)).ToList();
                if(preferred.Count>0) pool=preferred;
                return pool[rng.Next(pool.Count)];
            }
        return null;
    }

    internal static int ScrollCount(bool main,int tier) => (main?new[]{0,5,12,25,50}:new[]{0,2,5,10,20})[tier];

    internal static string GrantPart(InventorySystem bag,ForgePart part)
    {
        return bag.Workshop?.Invoke()?.UnlockPart(part.id)==true ? $"解锁{part.tier}阶{part.Name}" :
            Scrolls(bag,ScrollCount(part.Main,part.tier));
    }

    internal static string Grant(InventorySystem bag,bool main,int rank,string bias,Random rng,int fixedTier=0)
    {
        var pick=RollPart(bag,main,rank,bias,rng,out var tier,fixedTier);
        return pick!=null ? GrantPart(bag,pick) : Scrolls(bag,ScrollCount(main,tier));
    }
}