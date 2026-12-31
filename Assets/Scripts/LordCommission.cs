using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Q=EquipmentQuality;

internal enum LordKind { 矿区开拓, 肃清匪患, 战役支援, 城防换装, 领主珍藏, 军需储备, 讨伐强敌 }
internal enum LordGoal { 采集, 击败, 物资, 装备, 军饷, 英雄, 编队, 符文, 宝石, 战力 }

internal sealed class LordNeed
{
    internal LordGoal goal;
    internal string name, id;
    internal int amount, done, slot=-1, gems, runes;
    internal int stageSize, rank;
    internal Q quality;
    internal GameUnit troop;
    internal List<EquipmentItem> gear=new();
    internal bool decorated;
    internal int Left => Math.Max(0,amount-done);
    internal int Stages => stageSize==0 ? 1 : 3;
    internal int Earned => stageSize==0 ? (Left==0?1:0) : Math.Min(3,done/stageSize);
    internal int Next => stageSize==0 ? amount : Math.Min(amount,(Earned+1)*stageSize);
    internal int Due => Math.Max(0,Next-done);
    internal bool ItemDelivery => goal is LordGoal.装备 or LordGoal.物资 or LordGoal.符文 or LordGoal.宝石;
    internal bool AnyGear => goal==LordGoal.装备 && id==null && rank>0;
    internal bool Matches(EquipmentItem e) => e!=null && goal==LordGoal.装备 &&
        !e.isLocked && !e.isBroken && (AnyGear ? e.rank==rank : e.definitionId==id) && e.quality>=quality &&
        (gems==0 || e.socketedGems.Any(g=>g.rank>=gems)) &&
        e.socketedRunes.Count>=runes && (!decorated || e.DecorationStyle!=null);

    internal string Label => name + (goal==LordGoal.装备 ? $" · {EquipmentQualityRules.Label(quality)}及以上" : "") +
        (gems>0?$" · {gems}阶以上宝石":"")+(runes>0?$" · 符文×{runes}":"")+(decorated?" · 带风格":"");
}

internal sealed class LordPrize
{
    internal InventoryItem item;
    internal ForgeId part;
    internal int threshold;
    internal string Label=>item==null ? ForgePart.Get(part).Name : item.displayName+(item.quantity>1?$" ×{item.quantity}":"");
}

// 每单只在发布时抽奖。存档记录具体物品和交付进度，旧档不改变已有的任务类型编号。
internal sealed class LordCommission
{
    internal LordKind kind;
    internal string issuer;
    internal int referencePower, stars, minimum, credit, cash, fame, seed;
    internal bool resolved, failedBattle, claimed, summons;
    internal List<LordNeed> needs=new();
    internal List<LordPrize> prizes=new();
    internal List<DistrictIncident> targets=new();
    internal List<InventoryItem> submitted=new();
    internal DistrictOrder operation;
    internal CityAid escort;
    internal bool Staged => kind==LordKind.战役支援 && needs.Any(n=>n.stageSize>0);
    internal LordNeed PowerNeed => needs.Find(n=>n.goal==LordGoal.战力);
    internal int Total => needs.Sum(n=>n.Stages);
    internal static int PowerStep(int stars,long enemyPower)
    {
        int floor=stars switch {1=>500,2=>1000,3=>1800,4=>2800,_=>4000};
        return (int)Math.Clamp((enemyPower+125)/250*50,floor,2*floor);
    }

    internal void RecordPower(long power)
    {
        var n=PowerNeed;
        n.done=(int)Math.Min(n.amount,power);
    }

    private static readonly int[] SupportPercent = {0,20,40,65,80,95,120,135,150,175};
    internal int Days => new[]{5,7,9,12,15}[stars-1];
    internal int Required => kind==LordKind.战役支援 ? minimum : needs.Count;
    internal int Finished => needs.Sum(n=>n.Earned);
    internal int Extra => Math.Max(0,Finished-Required);
    internal int CreditAt(int count)
    {
        if(!Staged) return failedBattle ? credit/2 : credit*(100+25*Math.Max(0,count-Required))/100;
        int value=credit*SupportPercent[Math.Clamp(count,0,Total)]/(summons?400:100);
        return failedBattle ? value/2 : value;
    }
    internal int Credit => CreditAt(Finished);
    internal int Deadline(int day) => operation==null ? day+Days-1 : Math.Min(day+Days-1,operation.executeDay-1);
    internal bool Eligible(LordPrize p) => !failedBattle && p.threshold<=Finished;
    internal bool Marks(DistrictIncident e) => targets.Contains(e);
    internal void Update(MissionInstance m)
    {
        int count=Finished;
        bool ready=count>=Required && (operation==null || resolved);
        m.requestedQuantity=Required;
        m.submittedQuantity=ready?Required:Math.Min(Required-1,count);
        m.reward.gold=failedBattle || kind==LordKind.战役支援 ? 0:cash;
        m.reward.reputation=failedBattle?0:fame;
        m.reward.extraSummary=$"领主府贡献 +{Credit}";
        if(ready)
        {
            m.state=MissionState.ReadyToTurnIn;
            m.expiresDay=int.MaxValue;
        }
    }
}
