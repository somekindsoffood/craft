using System;
using System.Collections.Generic;
using System.Linq;
using Random = System.Random;

// 仅保存订单数据。关联的行会与英雄由 WorldArchive 保留引用。
internal sealed class VisitorBook
{
    internal int lastDay, lastHero, serviceDebt;
    // 第三回合起按实际来访次数计，招募后不再发入门委托。
    internal const int IntroLimit=4;
    internal int introHeroes;
    internal int DisplaySlots(int open)=>Math.Max(open,Array.FindLastIndex(slots,v=>v!=null)+1);
    // 同地图的不同新局也有不同客源。读取存档后，同日摇铃沿用原有序列。
    internal int arrivalSeed=Guid.NewGuid().GetHashCode(), lastBellDay;
    internal ShopBoard board=new();
    internal int Capacity=>100+25*(board.level-1);
    internal int charge=60;
    internal int Gain(VisitDeal deal,VisitUnit u,bool includeBase,IEnumerable<VisitExtra> earned)
    {
        int before=charge;
        int gain=(includeBase?u.BaseCharge:0)+earned.Sum(u.ExtraCharge);
        if(includeBase && deal.Bases==1)
            gain+=deal.firstBonus;
        charge=Math.Min(Capacity,charge+gain);
        return charge-before;
    }
    internal Visitor[] slots = new Visitor[BlacksmithCounter.Capacity];
    internal List<Visitor> accepted = new();
    internal List<WorkSample> samples = new();
    internal sealed class WorkSample
    {
        internal int day, count;
        internal string category;
    }
    // 接单后柜位和委托簿指向同一个订单，只有未接单的来客才受停留期限约束。
    internal bool Waiting(Visitor v) => v!=null && !accepted.Contains(v) && Array.IndexOf(slots,v)>=0;

    // 旧档已经接下的订单没有柜位。先使用空位，余下的仍可从委托簿交付。
    internal void SeatOrders(int openSlots)
    {
        foreach (var order in accepted)
        {
            if (Array.IndexOf(slots,order)>=0) continue;
            int index=Array.IndexOf(slots,null,0,openSlots);
            if (index<0) break;
            slots[index]=order;
        }
    }

    internal bool Remove(Visitor v)
    {
        if (v==null) return false;
        int index=Array.IndexOf(slots,v);
        if (index>=0) slots[index]=null;
        return accepted.Remove(v) || index>=0;
    }
}

internal enum VisitorType { Soldier, Guild, Hero, Lord }
internal enum FinishRequest { Plain, Gem, Rune, Decoration }

internal sealed class VisitorLine
{
    internal string id;
    internal EquipmentQuality quality;
    internal ItemQuality materialQuality;
    internal int amount, delivered, heroSlot=-1;
    internal FinishRequest finish;
    internal int level, itemValue;
    internal string requestedName;
    internal ServiceKind service;
    internal int target;
    // 采购符文装备时 target 表示至少一枚符文的最低魔力。旧档及普通附魔为零。
    internal int MinRuneMagic=>finish==FinishRequest.Rune && service==ServiceKind.无?target:0;
    internal int Left => amount-delivered;
    internal EquipmentDefinition Gear => EquipmentRegistry.Find(id);
    internal string ItemName => Gear is EquipmentDefinition d ? $"{d.rank}阶 {d.displayName}" :
        requestedName ?? ItemRegistry.Find(id)?.displayName;
    internal string Requirement => Gear!=null ?
        $"≥ {EquipmentQualityRules.Label(quality)}" + (finish switch {
            FinishRequest.Gem=>$" · 已镶 ≥{level}阶宝石",
            FinishRequest.Rune when MinRuneMagic>0=>$" · 镶嵌单枚魔力 ≥{MinRuneMagic} 的符文",
            FinishRequest.Rune=>$" · 已镶 ≥{level}枚符文",
            FinishRequest.Decoration when level>1=>$" · 装饰 ≥{level}阶",
            FinishRequest.Decoration=>" · 已完成装饰", _=>"" }) + (service switch {
            ServiceKind.凹槽=>$" · 凹槽≥{target}级", ServiceKind.刻印=>$" · 魔力≥{target}",
            ServiceKind.扩槽=>$" · 符文槽≥{target}",ServiceKind.精锻=>" · 精锻",_=>""}) :
        materialQuality>=0 ? "≥ "+ItemQualityRules.Label(materialQuality) : "";
    internal string Label => (ItemName+" "+Requirement).TrimEnd();

    // 非指定加工默认保护。玩家可以明确允许使用带有其他加工的成品。
    internal bool Matches(EquipmentItem e,EquipmentQuality cap=EquipmentQuality.Holy,bool allowExtra=false)
    {
        if(e==null || EquipmentRegistry.CanonicalId(e.definitionId)!=id || e.isLocked || e.isBroken || e.quality<quality || e.quality>cap) return false;
        if(service==ServiceKind.凹槽 && e.SocketLevel<target || service==ServiceKind.刻印 && e.magicCapacity<target ||
            service==ServiceKind.扩槽 && e.runeSlotCount<target) return false;
        bool gem=e.socketedGems.Count>0, rune=e.socketedRunes.Count>0, decor=e.decorationStyleRank>0;
        if(!allowExtra && (gem && finish!=FinishRequest.Gem || rune && finish!=FinishRequest.Rune ||
                           decor && finish!=FinishRequest.Decoration)) return false;
        return finish switch {
            FinishRequest.Gem=>e.socketedGems.Any(x=>x.rank>=level),
            FinishRequest.Rune=>e.socketedRunes.Count>=level &&
                (MinRuneMagic==0 || e.socketedRunes.Any(r=>r?.runeAttributes?.magic>=MinRuneMagic)),
            FinishRequest.Decoration=>decor && e.decorationStyleRank>=level, _=>true
        };
    }
    internal bool Matches(InventoryItem x,EquipmentQuality cap,bool extras) => x.equipment!=null
        ? Matches(x.equipment,cap,extras)
        : x.item!=null && x.item.definitionId==id && x.item.quality>=materialQuality && !TreasureChest.IsChest(x.item.definitionId);
}

internal sealed class Visitor
{
    internal VisitDeal deal;
    internal VisitorType type;
    internal string name, story, soldierId;
    internal GameCharacter hero;
    internal GuildOffice office;
    internal int style, tier, grade, staysUntil, duration, due, rate, fame;
    internal List<VisitorLine> lines=new();
    internal List<GuildLot> wares=new();
    internal List<InventoryItem> prize=new();
    internal List<InventoryItem> held=new();
    internal bool Complete => deal!=null ? deal.Perfect : lines.Count>0 && lines.All(x=>x.Left==0);
    internal bool AwaitingRecruitment => hero!=null && Complete && deal?.finished!=true;
    internal int Points => office==null ? 0 : GuildOffice.Scale(GuildOffice.Rewards[grade],tier);
    internal int TurnsLeft(int today) => Math.Max(0,due>0 ? due-today : staysUntil-today+1);
    internal static readonly string[] Titles={"成员","采购员","执事","首席代表"};
    internal string Title => type switch {
        VisitorType.Soldier=>name??"士兵",
        VisitorType.Hero=>hero.rank+"阶"+hero.profession,
        _=>office.Name+" · "+name
    };

    // 索引为装备位阶减一。优质、精良等品质均为验收下限。
    private static readonly int[] min={3,2,2,2,1,1,1}, max={8,7,6,5,4,3,2};
    internal static int Quantity(int rank,Random rng) => rng.Next(min[rank-1],max[rank-1]+1);
    private static readonly int[,] soldier={
        {55,95,100,100},{15,70,97,100},{ 3,30,85,100}
    };
    internal static EquipmentQuality Minimum(int style,int roll)
    {
        int i=0;
        while (i<3 && roll>=soldier[style,i]) i++;
        return EquipmentQuality.Poor+i;
    }
    private static readonly int[,] heroGrades={
        {5500,9500,10000,10000,10000},{2000,7500,9900,10000,10000},
        {500,4000,9000,9900,10000},{0,1500,7000,9700,9990}
    };
    internal static EquipmentQuality HeroQuality(int rank,int roll)
    {
        int i=0;
        while(i<5 && roll>=heroGrades[rank-1,i]) i++;
        return EquipmentQuality.Fine+i;
    }
    internal static int Officer(int level,int roll) => level switch {
        0=>0,1=>roll<45?0:1,2=>roll<25?0:roll<70?1:2,
        _=>roll<15?0:roll<50?1:roll<85?2:3
    };
}
