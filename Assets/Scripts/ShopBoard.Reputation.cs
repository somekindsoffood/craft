using System;
using System.Collections.Generic;
using System.Linq;
using Q=EquipmentQuality;

// 经营口碑属于整间店铺。换招牌、扩柜、异地来客共用三项记录。
internal sealed partial class ShopBoard
{
    internal const int ReputationCap=600;
    internal int precision, volume, finishing;
    // 每行合计一万。0、150、300、450、600 之间线性插值。
    // 劣质、合格、优质、精良、史诗、传说、神话、圣灵
    private static readonly int[,] QualityOdds={
        {5500,4000, 480,  20,   0,  0, 0,0},
        {1200,5700,2800, 300,   0,  0, 0,0},
        { 100,1600,5700,2300, 290, 10, 0,0},
        {   0, 300,2600,5000,2000, 93, 7,0},
        {   0, 100,1000,4300,4200,350,45,5}
    };
    // 1 / 2–3 / 4–6 / 7–10 / 11–16
    private static readonly int[,] VolumeOdds={
        {5800,3600, 600,   0,   0},
        {3000,4600,2200, 200,   0},
        {1200,3000,4500,1200, 100},
        { 600,1800,3600,3300, 700},
        { 400,1000,2400,4300,1900}
    };
    // 无 / 基础 / 进阶。工艺类别再按解锁、展示、招牌抽取。
    private static readonly int[,] FinishOdds={
        {9700, 300,  0},
        {9000, 975, 25},
        {8000,1850,150},
        {6900,2750,350},
        {5800,3600,600}
    };
    private static int Pick(int[,] odds,int score,int roll)
    {
        score=Math.Clamp(score,0,ReputationCap);
        int i=Math.Min(3,score/150), t=score-150*i;
        int left=roll*150;
        for(int k=0;k<odds.GetLength(1);k++)
        {
            left-=odds[i,k]*(150-t)+odds[i+1,k]*t;
            if(left<0)return k;
        }
        throw new ArgumentOutOfRangeException(nameof(roll));
    }
    internal Q DemandQuality(Visitor v,int roll,int stage,int day)
    {
        int shift=v.type switch {VisitorType.Soldier=>-30+v.style*10,VisitorType.Hero=>55,
            VisitorType.Lord=>20,_=>0};
        var q=Q.Poor+Pick(QualityOdds,precision+shift,roll);
        // 原有进度门槛仍生效，不把稀有档的概率累加给上三档。
        if(q>=Q.Mythic && (stage<6 || q==Q.Holy && day<450)) q=Q.Epic;
        return q;
    }
    internal int DemandCount(Visitor v,Random rng)
    {
        if(v.hero!=null)return 1;
        int shift=v.type switch {VisitorType.Lord=>90,VisitorType.Soldier=>25,_=>0};
        return Pick(VolumeOdds,volume+shift,rng.Next(10000)) switch {
            0=>1,1=>rng.Next(2,4),2=>rng.Next(4,7),3=>rng.Next(7,11),_=>rng.Next(11,17)};
    }
    internal static int LimitCount(VisitorLine line,int n)
    {
        int cap=line.quality switch {>=Q.Epic=>1,Q.Excellent=>2,Q.Fine=>5,_=>20};
        if(line.Gear.rank>=5)cap=Math.Min(cap,3);
        if(line.finish!=FinishRequest.Plain)cap=Math.Min(cap,2);
        return Math.Clamp(n,1,cap);
    }
    internal int FinishLevel(Visitor v,VisitorLine line,Random rng,bool festival=false)
    {
        int shift=v.type switch {VisitorType.Soldier=>-75,VisitorType.Hero=>45,VisitorType.Lord=>15,_=>0};
        int result=Pick(FinishOdds,finishing+shift+(festival?35:0),rng.Next(10000));
        if(result==0)return 0;
        return RareGate(line,rng)?result:0;
    }
    internal static bool RareGate(VisitorLine l,Random rng)
    {
        // 五至七阶与精良以上少叠加，传说以上不再要求额外加工。
        if(l.quality>=Q.Legendary)return false;
        int rate=l.quality switch {Q.Epic=>10,Q.Excellent=>35,_=>100};
        if(l.Gear.rank>=5)rate=rate*(8-l.Gear.rank)/6;
        return rate>=100 || rng.Next(100)<rate;
    }
    internal static double Premium(Q grade)=>grade switch {
        Q.Fine=>1.30,Q.Excellent=>1.85,Q.Epic=>2.55,Q.Legendary=>3.50,Q.Mythic=>4.50,Q.Holy=>6,_=>1};
    private static int QualityTarget(Q grade) => grade switch {
        Q.Qualified=>135,Q.Fine=>300,Q.Excellent=>430,Q.Epic=>540,>=Q.Legendary=>600,_=>0};
    private static int VolumeTarget(int n)=>n switch {>=11=>600,>=7=>465,>=4=>315,>=2=>150,_=>0};
    private static bool FinishingTerm(VisitExtra x)=>x.kind is >=ExtraKind.镶宝石 and <=ExtraKind.指定风格;
    private static int FinishTarget(VisitorLine l,IEnumerable<VisitExtra> earned)
    {
        int score=l.finish==FinishRequest.Plain?0:l.level>1 || l.MinRuneMagic>1?465:210;
        foreach(var x in earned.Where(FinishingTerm))
            score=Math.Max(score,x.kind switch {
                ExtraKind.镶宝石 or ExtraKind.镶符文=>x.target>1?465:210,
                ExtraKind.装饰=>210,ExtraKind.特殊共鸣 or ExtraKind.高阶风格 or ExtraKind.指定风格=>600,
                _=>460});
        return score;
    }
    // 同档趋稳，低档不能刷高口碑。未接取离店轻扣，毁约加重；可选附加条件未做不罚。
    internal string SettleReputation(VisitUnit u,bool success,List<VisitExtra> earned=null)
    {
        if(u.Selling || u.Line?.Gear==null || !success && u.done)return "";
        var l=u.Line;
        bool extra=u.done;
        int count=extra?u.Pending:l.amount;
        string result="";
        void Apply(ref int score,int target,string label)
        {
            if(target==0)return;
            int before=score;
            if(success)
            {
                int gain=12+Math.Min(20,(target-before)/12)+Math.Min(12,3*(count-1));
                score=Math.Max(before,Math.Min(target,before+gain));
            }
            else score=Math.Max(0,before-(u.Active?8:2));
            if(score!=before)result+=" · "+label+(score>before?" +":" ")+(score-before);
        }
        if(!extra)
        {
            if(u.kind==DemandKind.采购 || l.service==ServiceKind.精锻)
                Apply(ref precision,QualityTarget(l.quality+(earned?.Count(x=>x.kind==ExtraKind.提质)??0)),"精制");
            Apply(ref finishing,FinishTarget(l,earned??Enumerable.Empty<VisitExtra>()),"工艺");
        }
        if(!extra || VolumeTarget(l.amount)>VolumeTarget(l.amount-count))
            Apply(ref volume,VolumeTarget(l.amount),"量产");
        return result;
    }
}
