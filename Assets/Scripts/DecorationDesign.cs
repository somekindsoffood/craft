using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

[Serializable]
public sealed class DecorationDesign
{
    public DecorationRace race;
    public string title;
    public int uses, initialUses;
    public string[] targets;
    public int[] boosts;
    public string Kind => kinds[targets.Length - 1];
    static readonly string[] kinds = { "专精", "双生", "组合", "博采" };
    static readonly (int low,int high)[][] ranges =
    {
        new[] { (30,40) },
        new[] { (20,26), (10,14) },
        new[] { (16,21), (9,13), (6,9) },
        new[] { (13,18), (9,13), (6,9), (4,7) }
    };

    internal static DecorationDesign Create(DecorationRace race, List<DecorationDesign> library, MagicPlan plan=null)
    {
        bool master=plan?.main==ForgeId.大师绘图台;
        int primary=plan?.Specialty??25;
        // 未抽到专精时，沿用其余三类的相对权重。
        int roll=Random.Range(0,master?50:75);
        int count;
        if(Random.Range(0,100)<primary) count=1;
        else if(master) count=roll<30?2:roll<45?3:4;
        else count=roll<35?2:roll<60?3:4;
        roll = Random.Range(0,100);
        int uses = roll < 15 ? 4 : roll < 40 ? 5 : roll < 70 ? 6 : roll < 90 ? 7 : 8;
        uses=Math.Min(12,uses+(plan?.ExtraUses??0));
        var sheet = new DecorationDesign { race = race, uses = uses, initialUses = uses,
            targets = new string[count], boosts = new int[count] };
        var pool = DecorationRegistry.StylesFor(race);
        for (int i=0; i<count; i++)
        {
            int index = Random.Range(0,pool.Count);
            if(i==0 && plan?.Has(ForgeId.灵感画架)==true && Random.Range(0,100)<60)
            {
                var high=pool.FindAll(s=>s.rank>=3);
                index=pool.IndexOf(high[Random.Range(0,high.Count)]);
            }
            var style = pool[index];
            pool.RemoveAt(index);
            sheet.targets[i] = style.id;
            var range = ranges[count-1][i];
            sheet.boosts[i] = Random.Range(range.low, range.high+1);
            if (i != 0) continue;
            if(master) sheet.boosts[i]+=6;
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
    public readonly List<DecorationStyle> styles;
    public readonly double[] chance;
    public readonly int failure, maxRank;
    public readonly bool applicable;

    public DecorationOdds(DecorationRace race, int level, DecorationDesign sheet = null,MagicPlan plan=null)
    {
        level = Mathf.Clamp(level,0,3);
        maxRank = level+1;
        failure = Math.Max(0,Failure(level)-(plan?.FailureCut??0));
        styles = DecorationRegistry.StylesFor(race);
        chance = new double[styles.Count];
        int donors = 0;
        double requested=0, maxScale=1;
        double designFactor = plan?.main==ForgeId.百花织机 ? 0.75 : 1;
        double Boost(int index) => sheet.boosts[index]*designFactor + (index==0 ? plan?.Primary??0 : 0);
        double lowest = 100;
        bool matching = sheet != null && sheet.race == race;
        for (int i=0; i<styles.Count; i++)
        {
            int rank = styles[i].rank;
            if (rank>maxRank) continue;
            chance[i] = level switch {
                0 => 50d/3,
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

    internal DecorationStyle Roll()
    {
        double roll = Random.value * 100d;
        if (roll < failure) return null;
        roll -= failure;
        DecorationStyle last = null;
        for (int i=0; i<styles.Count; i++)
        {
            if (chance[i]<=0) continue;
            last=styles[i];
            if (roll<chance[i]) return last;
            roll-=chance[i];
        }
        return last; // Unity Random.value 可恰好等于 1。
    }
}

public sealed partial class BlacksmithWorkshopSystem
{
    private List<DecorationDesign> designs;
    internal List<DecorationDesign> Designs => designs ??= new();
    internal int Ingenuity => StationSkills(BlacksmithFunction.Decoration)?.GetSkillLevel(
        ArtisanGrowth.Ingenuity, SkillType.Production) ?? 0;
    internal const int DesignCapacity = 60;
    internal bool CanDesign => StationSkills(BlacksmithFunction.Decoration)?.GetSkillLevel(
        ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing).branches.Find(b=>b.id=="art").nodes[0].id,
        SkillType.Production) > 0;

    internal bool TryEnqueueDesign(InventorySystem inventory, DecorationRace race, out string message)
    {
        const BlacksmithFunction function = BlacksmithFunction.Decoration;
        if (!CanDesign) { message="设计需要装饰一阶技能"; return false; }
        var worker = NextWorker(function);
        if (worker==null) { message="没有可用工匠"; return false; }
        if (!DecorationItemRegistry.TryConsumeDecorationValue(inventory,race,DecorationCost(1,worker),
            out var materials,out message))
        {
            RefundMaterials(materials,inventory);
            return false;
        }
        var job = new BlacksmithJob { order=serial, id=$"blacksmith_job_{serial++:D5}", function=function,
            worker=worker, designOrder=true, decorationRace=race, magicPlan=MagicFor(), durationSeconds=DrawingCost, consumedMaterials=materials };
        QueueFor(function).Add(job);
        CraftAudio.Play(Cue.Work);
        message=job.DisplayName+"已加入魔法与装饰队列";
        return true;
    }
}
