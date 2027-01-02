using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

[Serializable]
public sealed class DecorationDesign
{
    public DecorationRace race;
    [System.Runtime.Serialization.OptionalField] public int grade;
    private static readonly string[] ids={"design_human","design_elf","design_dwarf"};
    internal static string Id(DecorationRace race)=>ids[(int)race];
    internal static bool TryRace(string id,out DecorationRace race)
    {
        race=(DecorationRace)Array.IndexOf(ids,id);
        return (int)race>=0;
    }

    // 第 0 行为不消耗圣遗物的访客商品，1–5 行依次对应圣遗物位阶。
    // 每行从左至右为专精、双生、组合、博采，单独掷点，与加成档和工具无关。
    private static readonly int[,] targetWeights={
        {25,35,25,15},
        { 5,15,30,50},
        {10,25,35,30},
        {25,30,30,15},
        {45,30,20, 5},
        {65,25, 8, 2}
    };

    internal static int TargetCountFor(int tier,int roll,int focus=0)
    {
        // 专注构思只作用于玩家绘制的图纸，剩余概率按原多风格比例分配。
        if(tier>0 && focus>0)
        {
            int single=targetWeights[tier,0], extra=ArtisanGrowth.FocusPerLevel*Math.Min(3,focus);
            if(roll<single+extra) return 1;
            roll=single+(roll-single-extra)*(100-single)/(100-single-extra);
        }
        for(int count=1;count<=4;count++)
            if((roll-=targetWeights[tier,count-1])<0) return count;
        throw new ArgumentOutOfRangeException(nameof(roll));
    }

    // 列为设计图加成档 I–V，每行恰好 100 份。图纸类型、次数和工具效果另行结算。
    private static readonly int[,] weights={
        {65,30, 5, 0, 0},
        {25,50,20, 5, 0},
        { 5,25,45,20, 5},
        { 0, 5,20,50,25},
        { 0, 0, 5,30,65}
    };
    internal static int Chance(int tier,int level)=>weights[tier-1,level-1];
    internal static int GradeFor(int tier,int roll)
    {
        for(int level=1;level<=5;level++)
            if((roll-=Chance(tier,level))<0) return level;
        throw new ArgumentOutOfRangeException(nameof(roll));
    }

    internal InventoryItem AsItem()
    {
        // 每张图都是独立实例，预留和取消装饰时沿用同一张图的剩余次数。
        var item=new GameItem(new ItemDefinition{
            id=Id(race),displayName=title,type=ItemType.Design,rank=Math.Max(1,grade),
            value=75*initialUses,quality=ItemQuality.None,canStack=false,isConsumable=false
        }) { design=this };
        return item.ToInventoryItem();
    }

    internal string Description()
    {
        var lines=new List<string>{
            DecorationRegistry.RaceLabel(race)+" · "+Kind+"设计图"+(grade>0?$" · {grade}阶":""),
            $"剩余 {uses}/{initialUses} 次"
        };
        for(int i=0;i<targets.Length;i++)
        {
            var style=DecorationRegistry.Find(targets[i]);
            lines.Add($"{style.rank}阶 {style.displayName}   +{StyleBoost(i):0.##}%");
        }
        lines.Add("用于同族装饰，未解锁的风格暂不生效。");
        return string.Join("\n",lines);
    }
    public string title;
    public int uses, initialUses;
    public string[] targets;
    public int[] boosts;
    // 保存制图时的技能等级，已制成的图纸不会随技能回退而改变。旧图纸已把原加成计入 boosts。
    [System.Runtime.Serialization.OptionalField] private int draftingLevel;
    internal static double DraftingTotal(int level,int styles) => styles==1 ? level : level*.6;
    internal double StyleBoost(int index) => boosts[index]+DraftingTotal(draftingLevel,targets.Length)/targets.Length;
    public string Kind => kinds[targets.Length - 1];
    static readonly string[] kinds = { "专精", "双生", "组合", "博采" };
    static readonly (int low,int high)[][] ranges =
    {
        new[] { (30,40) },
        new[] { (20,26), (10,14) },
        new[] { (16,21), (9,13), (6,9) },
        new[] { (13,18), (9,13), (6,9), (4,7) }
    };

    internal static int Boost(int count,int index,int grade)
    {
        var (low,high)=ranges[count-1][index];
        if(grade==0) return Random.Range(low,high+1);
        // 保持旧版中档强度。Ⅰ至Ⅴ档主目标最多相差 4 个百分点，副目标最多相差 2 个。
        int center=(low+high+1)/2;
        return center+(index==0 ? grade-3 : (grade-3)/2);
    }

    internal static DecorationDesign Create(DecorationRace race,List<DecorationDesign> library,
        int ingenuity,MagicPlan plan=null,int relicTier=0)
    {
        int rolled=TargetCountFor(relicTier,Random.Range(0,100),plan?.focus??0);
        var odds=new DecorationOdds(race,ingenuity,plan:plan);
        var targets=odds.DrawTargets(rolled);
        int count=targets.Length;
        int roll = Random.Range(0,100);
        int uses = roll < 15 ? 4 : roll < 40 ? 5 : roll < 70 ? 6 : roll < 90 ? 7 : 8;
        uses=Math.Min(12,uses+(plan?.ExtraUses??0));
        var sheet = new DecorationDesign { race = race, uses = uses, initialUses = uses,
            grade=relicTier>0 ? GradeFor(relicTier,Random.Range(0,100)) : 0,
            draftingLevel=plan?.drafting??0, targets = new string[count], boosts = new int[count] };
        for (int i=0; i<count; i++)
        {
            var style=targets[i];
            sheet.targets[i]=style.id;
            sheet.boosts[i]=Boost(count,i,sheet.grade)+(plan?.DrawingBonus(i,style.rank)??0);
            if (i != 0) continue;
            // 题名只在完工时抽取。优先使用收藏栏里还没有的题名。
            var titles = style.designTitles;
            var options = Array.FindAll(titles, t => !library.Exists(d => d.title == t));
            if (options.Length == 0) options = titles;
            sheet.title = options[Random.Range(0,options.Length)];
        }
        return sheet;
    }
}

// 所有权重均为每次尝试的绝对百分点。预览与结算共用同一份计算。
internal sealed class DecorationOdds
{
    static readonly int[] failures = { 50,30,15,0 };
    public static int Failure(int level) => failures[Mathf.Clamp(level,0,3)];
    internal static int MaxStyleRank(int level) => Mathf.Clamp(level+1,2,4);
    // 每次普通装饰的绝对概率。0 级失败率仍为 50%，二阶两种风格各占 2.5%。
    internal const int NoviceRankTwo = 5;
    public readonly List<DecorationStyle> styles;
    public readonly double[] chance;
    public readonly int failure, maxRank;
    public readonly bool applicable;

    public DecorationOdds(DecorationRace race, int level, DecorationDesign sheet = null,MagicPlan plan=null)
    {
        level = Mathf.Clamp(level,0,3);
        maxRank = MaxStyleRank(level);
        failure = Math.Max(0,Failure(level)-(plan?.FailureCut??0));
        styles = DecorationRegistry.StylesFor(race);
        chance = new double[styles.Count];
        int donors = 0;
        double requested=0, maxScale=1;
        double designFactor = plan?.main==ForgeId.百花织机 ? 0.75 : 1;
        double Boost(int index) => sheet.StyleBoost(index)*designFactor + (index==0 ? plan?.Primary??0 : 0);
        double lowest = 100;
        bool matching = sheet != null && sheet.race == race;
        for (int i=0; i<styles.Count; i++)
        {
            int rank = styles[i].rank;
            if (rank>maxRank) continue;
            chance[i] = level switch {
                0 => rank==1 ? (100-Failure(0)-NoviceRankTwo)/3d : NoviceRankTwo/2d,
                1 => rank == 1 ? 16 : 11,
                2 => 14-rank,
                _ => 100d/styles.Count
            };
            chance[i]*=(100d-failure)/(100-Failure(level));
            if (!matching) continue;
            int index = Array.IndexOf(sheet.targets,styles[i].id);
            if (index>=0)
            {
                double weight=Boost(index);
                requested+=weight;
                maxScale=Math.Min(maxScale,(75-chance[i])/weight);
            }
            else { donors++; lowest = Math.Min(lowest,chance[i]); }
        }
        if(!matching && maxRank>1 && plan?.HighRank>0)
        {
            int lower=styles.FindAll(s=>s.rank<maxRank).Count;
            int upper=styles.FindAll(s=>s.rank==maxRank).Count;
            for(int i=0;i<styles.Count;i++)
                if(styles[i].rank<=maxRank)
                    chance[i]+=styles[i].rank==maxRank?(double)plan.HighRank/upper:-(double)plan.HighRank/lower;
        }
        if (requested == 0 || donors == 0) return;
        applicable = true;
        double actual = Math.Min(requested*maxScale, donors*lowest);
        for (int i=0; i<styles.Count; i++)
        {
            if (styles[i].rank>maxRank) continue;
            int index = Array.IndexOf(sheet.targets,styles[i].id);
            if (index>=0) chance[i] += actual*Boost(index)/requested;
            else chance[i] = Math.Max(0,chance[i]-actual/donors);
        }
    }

    // 绘图以无图装饰的成功结果为样本。剔除失败后，抽过的风格不放回。
    internal DecorationStyle[] DrawTargets(int count)
    {
        var remaining=(double[])chance.Clone();
        // 0 级也有五种可选风格，四词条图仍有至少一种非目标风格可转移概率。
        var result=new DecorationStyle[count];
        for(int n=0;n<result.Length;n++)
        {
            double total=0;
            foreach(double w in remaining) if(w>0) total+=w;
            int pick=Pick(remaining,Random.value*total);
            result[n]=styles[pick];
            remaining[pick]=0;
        }
        return result;
    }

    internal DecorationStyle Roll()
    {
        double roll = Random.value * 100d;
        return roll<failure ? null : styles[Pick(chance,roll-failure)];
    }

    private static int Pick(double[] weights,double roll)
    {
        int last=-1;
        for (int i=0; i<weights.Length; i++)
        {
            if (weights[i]<=0) continue;
            last=i;
            if (roll<weights[i]) return i;
            roll-=weights[i];
        }
        return last; // Unity Random.value 可恰好等于 1。
    }
}

public sealed partial class BlacksmithWorkshopSystem
{
    // 仅为兼容旧档保留字段。迁移后唯一库存为背包，满仓物品由待领取队列托管。
    private List<DecorationDesign> designs;
    internal void RestoreDesigns(InventorySystem bag)
    {
        if(designs==null) return;
        foreach(var sheet in designs)
            if(sheet!=null && sheet.uses>0 && bag.FindDesign(sheet)==null) bag.Receive(sheet.AsItem());
        designs=null;
    }
    internal int Ingenuity => StationSkills(BlacksmithFunction.Decoration)?.GetSkillLevel(
        ArtisanGrowth.Ingenuity, SkillType.Production) ?? 0;
    internal const int DesignCapacity = 60;
    internal bool CanDesign => StationSkills(BlacksmithFunction.Decoration)?.GetSkillLevel(
        ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing).branches.Find(b=>b.id=="art").nodes[0].id,
        SkillType.Production) > 0;

    internal static int DesignPrice(CraftRelic relic)=>100*relic.tier;

    // 装饰品按整件取出。完工才结转多出的同族装饰值，避免取消早先订单造成重复退款。
    [System.Runtime.Serialization.OptionalField] private int[] designRemainders;
    private int[] Remainders=>designRemainders??=new int[3];
    internal int DesignRemainder(DecorationRace race)=>Remainders[(int)race];
    internal int DesignStock(InventorySystem bag,DecorationRace race)=>
        DecorationItemRegistry.GetDecorationValue(bag,race)+DesignRemainder(race);

    private void SettleDesignValue(BlacksmithJob job,bool cancel)
    {
        if(job.DesignRelic is not CraftRelic relic) return;
        int returned=job.designCredit;
        if(!cancel)
        {
            foreach(var entry in job.consumedMaterials)
                returned+=(entry.item?.decorationAttributes?.decorationValue??0)*entry.quantity;
            returned-=DesignPrice(relic);
        }
        Remainders[(int)job.decorationRace]+=Math.Max(0,returned);
    }

    internal static DecorationRace DesignRace(CraftRelic relic)=>relic.race switch
    {
        UnitRace.Human=>DecorationRace.Human,UnitRace.Elf=>DecorationRace.Elf,UnitRace.Dwarf=>DecorationRace.Dwarf,
        _=>throw new ArgumentOutOfRangeException(nameof(relic))
    };

    internal bool TryEnqueueDesign(InventorySystem inventory,CraftRelic relic,out string message)
    {
        const BlacksmithFunction function = BlacksmithFunction.Decoration;
        if (!CanDesign) { message="设计需要装饰一阶技能"; return false; }
        var worker = NextWorker(function);
        if (worker==null) { message="没有可用工匠"; return false; }
        if(inventory==null || relic==null || !inventory.HasConsumableItem(relic.id,1))
        { message="请先选择拥有的圣遗物"; return false; }
        var race=DesignRace(relic);
        int cost=DesignPrice(relic);
        int credit=Math.Min(cost,DesignRemainder(race));
        if(!DecorationItemRegistry.TryConsumeDecorationValue(inventory,race,cost-credit,
            out var materials,out message))
        {
            RefundMaterials(materials,inventory);
            return false;
        }
        if(!inventory.TryConsumeItem(relic.id,1,out var paid))
        {
            RefundMaterials(materials,inventory);
            message="所选圣遗物已用完";
            return false;
        }
        materials.AddRange(paid);
        Remainders[(int)race]-=credit;
        var job = new BlacksmithJob { order=serial, id=$"blacksmith_job_{serial++:D5}", function=function,
            worker=worker, designOrder=true, designCredit=credit, decorationRace=race, decorationTier=Ingenuity+1,
            magicPlan=MagicFor(), durationSeconds=DrawingCost, consumedMaterials=materials };
        QueueJob(job);
        CraftAudio.Play(Cue.Work);
        message=job.DisplayName+"已加入魔法与装饰队列";
        return true;
    }
}

public sealed partial class InventorySystem
{
    internal List<DecorationDesign> Designs
    {
        get
        {
            var result=new List<DecorationDesign>();
            foreach(var entry in GetItems())
                if(entry.item?.design is DecorationDesign sheet && sheet.uses>0) result.Add(sheet);
            return result;
        }
    }
    internal InventoryItem FindDesign(DecorationDesign sheet) =>
        sheet==null ? null : GetItems().Find(i=>i.item?.design==sheet);
}
