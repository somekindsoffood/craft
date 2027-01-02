using System;
using System.Collections.Generic;
using UnityEngine;
using Random=System.Random;

// 位阶、容量、倾向和倾向等级共同决定物品编号，交易、堆叠及存档沿用原有物品路径。
internal sealed class ManaShard
{
    internal const string Prefix="mana_shard_";
    internal const int MaxAffinityLevel=3;
    internal const int RollRange=10000;
    internal readonly int tier,capacity,affinity,affinityLevel;
    internal int MatchPercent => (affinityLevel+1)*10;
    internal readonly string tendency;
    internal readonly ItemDefinition item;
    private static readonly int types=Enum.GetValues(typeof(RuneType)).Length;
    internal static readonly int Affinities=types+Enum.GetValues(typeof(RuneOrigin)).Length;
    private static readonly Dictionary<string,ManaShard> variants=new();

    static ManaShard()
    {
        for(int t=1;t<=4;t++)
        for(int c=1;c<=6;c++)
        for(int a=0;a<Affinities;a++)
        for(int level=1;level<=MaxAffinityLevel;level++)
        {
            var shard=new ManaShard(t,c,a,level);
            variants.Add(shard.item.id,shard);
        }
    }

    private ManaShard(int tier,int capacity,int affinity,int affinityLevel)
    {
        this.tier=tier;
        this.capacity=capacity;
        this.affinity=affinity;
        this.affinityLevel=affinityLevel;
        tendency=affinity<types ? RuneRules.TypeLabel((RuneType)affinity) : RuneRules.OriginLabel((RuneOrigin)(affinity-types));
        item=new ItemDefinition
        {
            id=Id(tier,capacity,affinity,affinityLevel), type=ItemType.ManaShard, rank=tier,
            displayName=$"{tier}阶魔力残片 {AffinityLabel} 容量{capacity}", quality=ItemQuality.None,
            value=40*tier+10*tier*(capacity-1), maxStack=InventorySystem.SupplyStackLimit
        };
    }

    // 旧存档中的残片和已付费工单沿用原编号，按最高倾向等级结算。
    private static string Id(int tier,int capacity,int affinity,int level)
    {
        string id=$"{Prefix}{tier}_{capacity}_{affinity}";
        return level==MaxAffinityLevel ? id : $"{id}_{level}";
    }

    internal static ManaShard Find(string id)=>id!=null && variants.TryGetValue(id,out var value) ? value : null;
    internal static ManaShard Get(int tier,int capacity,int affinity,int level=MaxAffinityLevel)=>
        variants[Id(tier,capacity,affinity,level)];
    internal static GameItem Roll(int tier,Random rng,int? affinity=null)=>
        Get(tier,rng.Next(1,7),affinity??rng.Next(Affinities),rng.Next(1,MaxAffinityLevel+1)).item.CreateInstance();
    internal static int OriginAffinity(RuneOrigin origin)=>types+(int)origin;
    internal static int RandomOrigin(Random rng)=>rng.Next(types,Affinities);
    internal bool Matches(RuneDefinition r)=>affinity<types ? (int)r.runeType==affinity : (int)r.origin==affinity-types;
    internal string AffinityLabel=>$"{tendency}·{affinityLevel}";
    internal string Label=>$"{tier}阶魔力残片    {AffinityLabel}    容量 {capacity}";
    internal string Help=>$"{Label}\n{(affinity<types?"类型":"起源")}基础契合率 {MatchPercent}%    每格独立抽取，可能重复。\n完工后从 {capacity} 枚候选中选 1 枚，占用 1 个符文槽。";

    // 组内千分比。基础倾向与灵性契合共同决定分组占比，两组使用相同的位阶表。
    private static readonly int[,] rankRates={
        {745,210, 45,  0},
        {500,380,100, 20},
        {280,420,260, 40},
        {120,320,460,100}
    };

    // 输出万分比。一阶每格固定从契合一阶转 0.5% 给契合四阶，不随倾向等级缩放。
    internal int Weight(int index,MagicPlan plan)
    {
        int matched=MatchPercent+ArtisanGrowth.AffinityPerLevel*(plan?.affinity??0);
        int percent=index<4 ? matched : 100-matched;
        // 每级从一阶移出 3 个百分点。一阶残片全给三阶，其他残片分给三阶和四阶。
        int high=ArtisanGrowth.RuneRankPerLevel*(plan?.runeRank??0);
        int fourth=tier>1 ? (plan?.runeRank??0) : 0;
        int secondWeight=rankRates[tier-1,1]*percent/10;
        int thirdWeight=rankRates[tier-1,2]*percent/10+(high-fourth)*percent;
        int fourthWeight=rankRates[tier-1,3]*percent/10+fourth*percent;
        if(tier==1 && index<4) fourthWeight=50;
        // 一阶取余，倾向占比为 25/35/45% 时也精确合计到一万。
        return (index%4) switch
        {
            1 => secondWeight, 2 => thirdWeight, 3 => fourthWeight,
            _ => percent*100-secondWeight-thirdWeight-fourthWeight
        };
    }

    internal static int FreeMagic(EquipmentItem gear,MagicPlan plan)=>
        gear==null ? 0 : gear.magicCapacity-RuneSocketSystem.MagicAfter(gear,null,plan);

    internal static int BatchLimit(EquipmentItem gear,MagicPlan plan) =>
        gear==null ? 0 : Math.Max(0,Math.Min(gear.runeSlotCount-gear.runeSlotUsed,FreeMagic(gear,plan)));

    internal static bool CanEnchant(EquipmentItem gear,MagicPlan plan,out string reason)
    {
        reason=gear==null?"请选择装备。":
            gear.runeSlotUsed>=gear.runeSlotCount?"符文槽已满，请先到锻造工艺回收符文。":
            FreeMagic(gear,plan)<1?"可用魔力不足，请先刻印。":"";
        return reason.Length==0;
    }

    // 空档优先降到同倾向的最近低阶，其次升档。整个倾向都不适用时才换组。
    internal sealed class Pool
    {
        private readonly List<RuneDefinition>[] groups=new List<RuneDefinition>[8];
        private readonly int[] chances=new int[8];
        internal string Odds(ManaShard shard)
        {
            string Percent(int weight)=>(weight/100m).ToString("0.##")+"%";
            int matched=chances[0]+chances[1]+chances[2]+chances[3];
            string text=$"{shard.AffinityLabel}    每格契合率 {Percent(matched)}";
            for(int i=0;i<4;i++) text+=$"\n{i+1}阶    契合 {Percent(chances[i])}    其他 {Percent(chances[i+4])}";
            return text+"\n已按符文槽和剩余魔力筛选。";
        }
        internal Pool(ManaShard shard,EquipmentItem gear,MagicPlan plan,int reserved=0)
        {
            if(!CanEnchant(gear,plan,out var reason)) throw new InvalidOperationException(reason);
            // 每枚待选残片至少留出一点魔力，不让先选的高阶符文耗尽整批额度。
            int free=FreeMagic(gear,plan)-reserved;
            foreach(var rune in RuneRegistry.Definitions)
            {
                if(rune.magic>free) continue;
                int index=(shard.Matches(rune)?0:4)+rune.magic-1;
                (groups[index]??=new List<RuneDefinition>()).Add(rune);
            }
            for(int i=0;i<8;i++)
            {
                int index=Closest(i/4*4,i%4);
                if(index<0) index=Closest(4-i/4*4,i%4);
                if(index<0) throw new InvalidOperationException("没有符合魔力限制的符文。");
                chances[index]+=shard.Weight(i,plan);
            }
        }

        private int Closest(int start,int tier)
        {
            for(int t=tier;t>=0;t--) if(groups[start+t]!=null) return start+t;
            for(int t=tier+1;t<4;t++) if(groups[start+t]!=null) return start+t;
            return -1;
        }

        internal RuneDefinition Pick(int roll,Func<int,int> randomIndex)
        {
            for(int i=0;i<chances.Length;i++)
            {
                roll-=chances[i];
                if(roll<0) return groups[i][randomIndex(groups[i].Count)];
            }
            throw new ArgumentOutOfRangeException(nameof(roll));
        }
    }

    internal string[] Draw(EquipmentItem gear,MagicPlan plan,int reserved=0)
    {
        var pool=new Pool(this,gear,plan,reserved);
        var result=new string[capacity];
        for(int i=0;i<capacity;i++)
            result[i]=pool.Pick(UnityEngine.Random.Range(0,RollRange),n=>UnityEngine.Random.Range(0,n)).id;
        return result;
    }
}

public sealed partial class BlacksmithWorkshopSystem
{
    // 完工后由待选列表独占装备，选完最后一枚才交回仓库。交易和回收不能取得这件实例。
    [System.Runtime.Serialization.OptionalField] private List<BlacksmithJob> pendingRunes=new();
    internal int PendingRuneOrders => pendingRunes?.Count??0;
    internal BlacksmithJob PendingEnchant => PendingRuneOrders>0 ? pendingRunes[0] : null;
    internal int PendingRuneCount
    {
        get
        {
            int count=0;
            if(pendingRunes!=null)
                foreach(var job in pendingRunes) count+=job.ShardCount-job.runes.Count;
            return count;
        }
    }

    private void HoldEnchantment(BlacksmithJob job)
    {
        job.scheduled=false;
        pendingRunes.Add(job);
    }

    internal bool ChooseRune(BlacksmithJob job,int index,InventorySystem inventory,out string message)
    {
        message="该附魔订单已处理或选择无效。";
        if(inventory==null || job==null || !job.AwaitingRune ||
           pendingRunes?.Contains(job)!=true || (uint)index>=job.runeChoices.Length) return false;
        if(!PickRune(job,index,out message)) return false;
        if(job.AwaitingRune) return true;
        pendingRunes.Remove(job);
        StoreEnchantment(job,inventory);
        message=job.processingResultLabel;
        return true;
    }

    private void StoreEnchantment(BlacksmithJob job,InventorySystem inventory)
    {
        if(!job.processingApplied)
        {
            job.processingResultLabel=ApplyProcessing(job);
            job.processingApplied=true;
        }
        // 满仓时由仓库的待领取列表接管，不再插回生产队列。
        inventory.Receive(job.equipment.ToInventoryItem());
        NotifyStored(job,inventory);
        completionMessages.Enqueue($"{job.DisplayName} 附魔完成：{job.processingResultLabel}。");
    }

    private static bool PickRune(BlacksmithJob job,int index,out string message)
    {
        message="该符文无法用于当前装备。";
        var rune=RuneRegistry.Find(job.runeChoices[index]);
        int reserved=job.ShardCount-job.runes.Count-1;
        var preview=job.EnchantPreview();
        if(rune==null || !ManaShard.CanEnchant(preview,job.magicPlan,out message) ||
           rune.magic>ManaShard.FreeMagic(preview,job.magicPlan)-reserved) return false;
        var chosen=new List<GameItem>(job.runes){rune.CreateInstance()};
        if(!RuneSocketSystem.CanSocketRunes(job.equipment,chosen,out message,job.magicPlan)) return false;
        job.runes=chosen;
        if(reserved>0)
        {
            job.runeChoices=job.Shard.Draw(job.EnchantPreview(),job.magicPlan,reserved-1);
            message=$"已选择 {job.runes.Count} / {job.ShardCount} 枚符文。";
            return true;
        }
        job.runeChoices=null;
        return true;
    }
}
