using System;
using System.Linq;
using UnityEngine;

// 仅地区版把每轮推进量翻倍。旧版地图的逐秒采集仍然走原入口。
public sealed partial class GamePlaceholder
{
    private GameCharacter DistrictWorker => blacksmithWorkshop?.Artisan;
    private static float CycleGain(GatheringLocationState n) =>
        GatheringLocationSystem.MiningProgressPerCycle(n.richness,2*n.extraSpeed);

    private int MiningTurns(DistrictIncident e)
    {
        var n=e.Node;
        float interval=GatherInterval(n.Definition,e.owner==Claim.City ? null : DistrictWorker);
        int cycles=Mathf.CeilToInt((1-n.miningProgress-.00001f)/CycleGain(n));
        float total=cycles*interval-n.cycleElapsedSeconds;
        return n.IsDepleted ? 0 : Math.Max(1,Mathf.CeilToInt((total-.001f)/CityEconomy.NormalModeDayDurationSeconds));
    }

    private void ClaimDeposit(DistrictIncident e,Claim who)
    {
        e.owner=who;e.guarded=false;e.guards=null;
        e.resource.events??=new LocationEventState(e.seed,e.Node,e.rank,worker:who==Claim.Player?DistrictWorker:null,guardGrade:e.guardGrade);
    }

    private void MineShift(CityAgenda board,DistrictIncident e,bool addWork)
    {
        var n=e.Node;
        var ev=e.resource.events;
        bool player=e.owner==Claim.Player;
        var worker=player?DistrictWorker:null;
        float interval=GatherInterval(n.Definition,worker);
        if(addWork)
        {
            e.lastDay=districtEvents.day;
            n.cycleElapsedSeconds+=CityEconomy.NormalModeDayDurationSeconds;
        }
        int received=0;
        int yieldPercent=player ? DistrictCalendar.MiningYieldPercent(n.richness) : 100;
        while(!n.IsDepleted && n.cycleElapsedSeconds+.001f>=interval && e.Pending==LocationEventKind.None)
        {
            n.cycleElapsedSeconds=Math.Max(0,n.cycleElapsedSeconds-interval);
            var result=GatheringLocationSystem.CompleteGatheringCycle(n,player?gatheringRandom:npcLootRandom,
                modifier:2,worker:worker,qualityBonus:e.guardGrade*10,bonusPercent:yieldPercent-100+(During(SeasonEvent.Harvest)?30:0));
            if(!player) received+=result.totalQuantity;
            if(player)
            {
                ShortGather(e.resource,result);
                StarFind(playerTeams.Base,result);
                if(result.reserveConsumed>0) AdvanceLordMission(e, MissionType.DistrictHarvest,result);
                received+=result.drops.Sum(x=>x.quantity);
                GatheringLocationSystem.AddToInventory(result,inventory);
                if(result.reserveConsumed>0)
                {
                    guilds?.Gather(e.resource,result,e.seed.ToString());
                    VisitIncident(e);
                    missionManager?.GuildProgress(MissionType.GuildGather);
                    campaign?.Gather(interval);
                    GrantProductionExperience(worker,e.rank*result.reserveConsumed);
                }
            }
            else SupplyFromMine(board.city,result);
            if(n.IsDepleted) break;
            ev.Check(n,2);
            if(ev.Pending==LocationEventKind.Attack)
            {
                board.Record(districtEvents.day,e.name+"遇袭停工，等待清剿");
                break;
            }
            if(!player && ev.Pending!=LocationEventKind.None)
                ev.Decide(n,null,ev.Pending==LocationEventKind.Seam);
        }
        if(received>0)
        {
            string result=$"{(player?"玩家":"城市")}开采{e.name}，获得 {received} 份材料"+(n.IsDepleted?"，资源已采空":"");
            board.Record(districtEvents.day,result);
            if(player) responseNotice=result;
        }
        if(n.IsDepleted) e.done=true;
    }

    private void DecideDeposit(CityAgenda board,DistrictIncident e,bool accept)
    {
        if(e.owner!=Claim.Player || e.Pending is not (LocationEventKind.Seam or LocationEventKind.Cache)) return;
        if(accept && e.Pending==LocationEventKind.Seam) guilds?.DiscoverSeam(e.Node.Definition.rank);
        var prize=e.resource.events.Decide(e.Node,inventory,accept,craftBlessing);
        MineShift(board,e,false);
        if(!string.IsNullOrEmpty(prize)) responseNotice="获得 "+prize;
    }
}
