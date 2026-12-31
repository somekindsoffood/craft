using System;
using System.Collections.Generic;
using UnityEngine;
using static ForgeId;
using T=BlueprintTrait;
using O=EquipmentProcessingOption;
using Q=EquipmentQuality;
using Rng=UnityEngine.Random;

public enum GemPick { 仓库顺序, 综合最低, 综合最高, 质量, 光泽, 花纹 }

// 永久效果随装备实例保存。镶座只在当前镶嵌期间生效。
[Flags]
public enum ProcessMark
{
    None=0, Recharge=1, Steel=2, Needle=4, Crown=8, Setting=16, Engraved=32, Decorated=64
}

public sealed partial class BlacksmithWorkshopSystem
{
    private ForgeRack processingRack;
    internal ForgeRack ProcessingTools => processingRack ??= new ForgeRack();
    internal bool CanChangeProcessing => processingSpent<=0 && QueueFor(BlacksmithFunction.Processing).Count==0;
    internal int ToolUpkeep => Forge.Upkeep+ProcessingTools.Upkeep+MagicTools.Upkeep;
    internal ProcessingPlan ProcessingFor(EquipmentItem gear,O operation,bool mounting=false) =>
        new ProcessingPlan(ProcessingTools,gear,operation,mounting,worker:Artisan);
    internal ProcessingPlan GemPlan(int rank) => new ProcessingPlan(ProcessingTools,null,O.GemCraft,false,rank);
}

// 仅保存该订单实际命中的参数，旧订单没有此快照。
[Serializable]
internal sealed class ProcessingPlan
{
    internal ForgeId main;
    internal int cost,bonus,extra,keepSuccess,keepFailure,free,restore;
    internal bool open,steel,needle,royal,setting;
    internal int quality,luster,pattern,twice;
    internal bool moon,prism,inherit,halve;
    internal float risk=1f;
    internal float Factor => 1+Math.Max(-60,cost)/100f;

    internal ProcessingPlan(ForgeRack rack,EquipmentItem gear,O op,bool mounting=false,int rank=0,GameCharacter worker=null)
    {
        main=rack.main;
        bool polish=op==O.Polish, drill=op==O.Socket, cut=op==O.GemCraft;
        bool points=polish||drill;
        var traits=gear?.traits ?? default;
        bool Has(T t)=>traits.Level(t)>=0;
        int socket=gear?.SocketLevel ?? 0;
        Q q=gear?.quality ?? Q.Damaged;
        switch(main)
        {
            case 铁匠磨石 when polish:
                if(q<=Q.Poor) bonus=10;
                keepFailure=30;
                if(traits.Count==0) free=20;
                break;
            case 黄铜切磨台:
                if(cut && rank<=2){cost=-25;quality=luster=pattern=8;}
                if(drill && socket==0) bonus=20;
                if(polish) cost=25;
                break;
            case 双轮精磨机:
                if(polish){cost=-25;bonus=10;extra=20;}
                if(drill || cut) cost=30;
                break;
            case 金刚钻床:
                if(drill){open=socket==0;bonus=15;extra=25;cost=50;}
                if(polish) bonus=-5;
                break;
            case 银星精工台 when points:
                keepFailure=35; keepSuccess=15; cost=40;
                break;
            case 月辉分光台:
                if(cut){moon=true;cost=20;}
                if(points) cost=30;
                break;
            case 天衡精工机:
                cost=35;
                if(points)
                {
                    bonus=20;
                    keepFailure=keepSuccess=30;
                    if((gear.processMarks & ProcessMark.Recharge)==0)
                        restore=Has(T.英雄)||Has(T.潜力)?2:1;
                }
                break;
            case 星冠万象仪:
                cost=cut?50:40;
                if(cut)
                {
                    risk=.3f;
                    inherit=rank>=3;
                    if(rank>=4) quality=luster=pattern=15;
                    if(rank==5) twice=10;
                }
                break;
        }
        foreach(var id in rack.modules)
        {
            switch(id)
            {
                case 水压传动轴: case 永恒转子: cost-=10;break;
                case 粗纹砂轮 when polish && q<=Q.Poor:bonus+=15;break;
                case 抛光毡轮 when polish && q==Q.Qualified:bonus+=15;cost+=10;break;
                case 节料磨盘 when polish:free+=15;break;
                case 秘银磨轮 when polish && q==Q.Fine:bonus+=15;cost+=25;break;
                case 龙鳞砥石 when polish:extra+=30;cost+=35;break;
                case 定位钻头 when drill && socket<=1:bonus+=15;break;
                case 钨钢钻针 when drill:bonus+=10;cost+=20;break;
                case 弹性夹具 when drill:keepFailure+=25;break;
                case 螺旋钻芯 when drill:extra+=25;cost+=30;break;
                case 星钻钻头 when drill && socket>=3:bonus+=25;cost+=50;break;
                case 羊绒抛光布 when cut:luster+=8;break;
                case 玉石刻刀 when cut:pattern+=8;break;
                case 重力压台 when cut:quality+=8;break;
                case 冷凝水槽 when cut:risk-=.25f;cost+=10;break;
                case 碎晶分离器 when cut && rank<=3:free+=8;cost+=15;break;
                case 三棱分光镜 when cut:prism=true;break;
                case 双面切割盘 when cut && rank<=2:twice+=20;quality-=8;luster-=8;pattern-=8;break;
                case 完美晶格 when cut && rank>=3:quality+=15;luster+=15;pattern+=15;halve=true;cost+=35;break;
                case 通用夹板 when points && (traits.Count==0 || Has(T.简易)):cost-=25;break;
                case 军械校准器 when polish && Has(T.制式):bonus+=15;keepSuccess+=20;cost+=20;break;
                case 百炼钢模 when polish && Has(T.实用):steel=true;cost+=25;break;
                case 潜能导芯 when points && Has(T.潜力):keepSuccess+=20;keepFailure+=20;cost+=30;break;
                case 珠宝镶座 when mounting && (Has(T.闪耀)||Has(T.奢华)):setting=true;cost+=50;break;
                case 星纹刻针 when drill && (Has(T.魔法)||Has(T.时尚)):needle=true;cost+=30;break;
                case 王者印玺 when drill && Has(T.英雄):royal=true;cost+=50;break;
            }
        }
        keepSuccess=Math.Min(80,keepSuccess);
        if(polish && worker?.master==ArtisanMaster.Bruen) {keepFailure+=18;free+=10;}
        keepFailure=Math.Min(80,keepFailure);
        extra=polish && q>=Q.Fine || drill && socket>=4 ? 0 : Math.Min(drill?60:50,extra);
        free=Math.Min(cut?15:40,free);
        twice=Math.Min(30,twice);
    }

    internal int Chance(GameCharacter worker,EquipmentItem gear,bool polish,bool guaranteed=false)
    {
        if(polish && gear.quality>=EquipmentProcessingRules.LimitFor(worker)) return 0;
        if(guaranteed || open) return 100;
        int normal=polish ? EquipmentProcessingRules.PolishPercent(worker,gear.quality) :
            Mathf.RoundToInt(100*BlacksmithWorkshopSystem.SocketChance(worker));
        return Mathf.Clamp(normal+bonus,0,polish && gear.quality==Q.Excellent ? 50 : polish && gear.quality==Q.Fine ? 80 : 95);
    }

    private static bool Hit(int percent) => percent>=100 || percent>0 && Rng.Range(0,100)<percent;
    internal string Process(BlacksmithJob job, ArtisanActions actions=null)
    {
        var gear=job.equipment;
        bool polish=job.processingOption==O.Polish;
        int chance=Chance(job.worker,gear,polish,job.guaranteedPolish);
        bool success=Hit(chance);
        bool retry=polish && !success && chance>0 && actions?.TakeRetry()==true;
        if(retry) success=Hit(chance);
        bool keep=Hit(success?keepSuccess:keepFailure);
        int before=gear.SocketLevel;
        string result=polish?"品质未提升":"凹槽未升级";
        if(success)
        {
            int step=Hit(extra)?2:1;
            if(polish)
            {
                gear.SetQuality((Q)Math.Min((int)EquipmentProcessingRules.LimitFor(job.worker),(int)gear.quality+step));
                result="成功提升至"+gear.QualityLabel+"品质";
                if(steel && (gear.processMarks&ProcessMark.Steel)==0)
                {
                    gear.processMarks|=ProcessMark.Steel;
                    result+="，基础属性 +5%";
                }
            }
            else
            {
                gear.socketCount=Math.Min(EquipmentProcessingRules.MaxSocketLevel,before+step);
                result=$"凹槽升至 {gear.SocketLevel} 级";
                if(needle && before<3 && gear.SocketLevel>=3 && (gear.processMarks&ProcessMark.Needle)==0)
                {
                    gear.processMarks|=ProcessMark.Needle;
                    if(gear.traits.Level(T.魔法)>=0 && gear.runeSlotCount<EquipmentProcessingRules.MaxRuneSlotCount)
                    {gear.runeSlotCount++; result+="，符文槽 +1";}
                    if(gear.traits.Level(T.时尚)>=0){gear.decorationPoints++;result+="，装饰点 +1";}
                }
                if(royal && gear.SocketLevel==5 && (gear.processMarks&ProcessMark.Crown)==0)
                {gear.processMarks|=ProcessMark.Crown;result+="，基础属性和宝石三维 +10%";}
            }
        }
        if(keep) result+="，未消耗加工点";
        else
        {
            gear.processingPoints=Math.Max(0,gear.processingPoints-1);
            if(gear.processingPoints==0 && restore>0 && (gear.processMarks&ProcessMark.Recharge)==0)
            {
                gear.processMarks|=ProcessMark.Recharge;
                gear.processingPoints=restore;
                result+=$"，恢复 {restore} 加工点";
            }
        }
        job.waived=Hit(free);
        return (retry?"回火复锻 · ":"")+result+(job.waived?"，辅料免耗":"");
    }

    internal void FinishGem(BlacksmithJob job)
    {
        job.copies=Hit(twice)?2:1;
        job.waived=Hit(free);
        if(job.copies==2) job.gemResult+=" 双产 ×2。";
        if(job.waived) job.gemResult+=" 原石免耗。";
    }

    internal static bool StoreGems(InventorySystem bag,BlacksmithJob job)
    {
        int n=job.OutputCount;
        if((bag.Limited || bag.IsWarehouse) && bag.Capacity-bag.Used<n) return false;
        bag.EnsureFreeSlots(n);
        var first=job.gem.ToInventoryItem();
        if(!bag.AddItemToEnd(first) && !bag.AddItem(first)) return false;
        if(n==1) return true;
        var copy=job.gem.Copy();
        copy.instanceId=Guid.NewGuid().ToString("N");
        var second=copy.ToInventoryItem();
        if(bag.AddItemToEnd(second) || bag.AddItem(second)) return true;
        bag.RemoveItem(first);
        return false;
    }
}

// 合成预览与完工共用三维计算，预览不创建物品、不取随机数。
internal sealed class GemMix
{
    internal readonly int[] values=new int[3];
    internal readonly int protectedIndex=-1;
    readonly ProcessingPlan plan;
    readonly GemCutRisk loss;

    internal static bool Valid(GameItem item) => item!=null &&
        (item.type==ItemType.Gem && item.gemAttributes!=null ||
         item.type==ItemType.RawGem && item.rawGemAttributes!=null);

    internal static int Value(GameItem item,int i)
    {
        var a=item.gemAttributes;
        var b=item.rawGemAttributes;
        return i switch {0=>a?.quality??b.quality,1=>a?.luster??b.luster,_=>a?.pattern??b.pattern};
    }

    internal GemMix(int[] totals,int[] peaks,int n,float skill,ProcessingPlan plan,GemCutRisk risk)
    {
        this.plan=plan;
        loss=risk;
        int low=0,high=0;
        for(int i=0;i<3;i++)
        {
            float average=(float)totals[i]/n;
            values[i]=Mathf.Clamp(Mathf.RoundToInt((plan?.inherit==true?
                Mathf.Lerp(average,peaks[i],.3f):average)+skill),10,300);
            if(values[i]<values[low]) low=i;
            if(values[i]>=values[high]) high=i;
        }
        if(plan==null) return;
        // 两个效果均按原始合成值选项。并列时最低取靠前者，最高取靠后者。
        if(plan.moon) protectedIndex=low;
        for(int i=0;i<3;i++)
        {
            int add=i==0?plan.quality:i==1?plan.luster:plan.pattern;
            if(plan.moon) add+=i==low?30:-5;
            if(plan.prism) add+=i==low?25:i==high?-8:0;
            values[i]=Mathf.Clamp(values[i]+add,10,300);
        }
    }
    internal float Chance(int i) => i==protectedIndex ? 0 : loss.ChanceWithTools(i,plan?.risk??1);
    int Deduction(int i,int raw)
    {
        int points=loss.LossAfterProtection(i,raw);
        return plan?.halve==true ? (points+1)/2 : points;
    }
    internal int Cut(int i,Func<int,int,int> roll)
    {
        if(plan==null) return loss.Roll(values[i],roll,i);
        if(i==protectedIndex || roll(0,100000)>=Mathf.RoundToInt(Chance(i)*1000)) return values[i];
        return Math.Max(10,values[i]-Deduction(i,roll(loss.MinLoss,loss.MaxLoss+1)));
    }
    internal string Description
    {
        get
        {
            string Line(int i)=>$"{GemCutRisk.AttributeName(i)}  {values[i]}    "+
                (protectedIndex==i?"月辉补强 · 免损":$"损耗 {Chance(i):0.###}%    −{Deduction(i,loss.MinLoss)}～{Deduction(i,loss.MaxLoss)}");
            return Line(0)+"\n"+Line(1)+"\n"+Line(2)+$"\n双产 {plan?.twice??0}%    原石免耗 {plan?.free??0}%";
        }
    }
}
