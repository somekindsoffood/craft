using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using D=DistrictKind;

public sealed partial class GamePlaceholder
{
    private DistrictIncident selectedIncident;
    private string responseNotice;
    private bool assembling;
    private readonly List<GameUnit> sortieUnits=new();
    private readonly List<GameCharacter> sortieHeroes=new();
    private Vector2 responseScroll,planScroll;

    private void ClearResponseSelection(DistrictIncident selection=null)
    {
        aidChoice=null;
        selectedIncident=selection;
        assembling=false;
        sortieUnits.Clear();
        sortieHeroes.Clear();
        responseScroll=Vector2.zero;
        responseNotice=null;
    }

    private void ResetResponsePoints()
    {
        districtEvents.military=3;
        districtEvents.artisan=2;
    }
    private static int RedPrice(DistrictIncident e)=>!e.Combat?0:e.kind==D.Camp?2:1;
    private static int BluePrice(DistrictIncident e)=>!e.Combat?1:0;

    private DistrictIncident DistrictBattle(BattleEncounter b) =>
        DistrictMode ? districtEvents.At(playerTeams.BaseCity)?.entries.Find(e=>e.encounter==b) : null;

    private string BlockResponse(CityAgenda board,DistrictIncident e,bool checkRoster)
    {
        if(board==null || e==null || board.city!=playerTeams.BaseCity || !board.entries.Contains(e) ||
            e.done || e.owner==Claim.City || e.kind==D.War) return "不可单独响应";
        if(e.dispatch!=null) return "已确认派遣";
        if(playerTeams.Base.encounter!=null || pendingPactDay!=0) return "当前无法出发";
        if(e.Pending is LocationEventKind.Cache or LocationEventKind.Seam) return "请先处理发现";
        if(e.lastDay==Today && !e.Attack) return "本回合已行动";
        if(ledger.aid.Any(a=>a.order.goal==e)) return "已确认协作";
        if((GuildHunt.Private(e.guards) || ReservedCamp(e.guards)) &&
           Today+e.PreparationTurns>=e.until && inventory.GetConsumableQuantity(ItemRegistry.EventPriorityScroll)<Today+e.PreparationTurns-e.until+1)
            return "期限不足，需更多加速卷";
        if(board.Plan(e)!=null && inventory.GetConsumableQuantity(ItemRegistry.EventPriorityScroll)<1) return "需要事件加速卷";
        if(RedPrice(e)>districtEvents.military) return "军事点数不足";
        if(BluePrice(e)>districtEvents.artisan) return "工匠点数不足";
        if(!checkRoster || !e.Combat) return null;
        int count=sortieUnits.Count+sortieHeroes.Count;
        if(count==0) return "请选择参战成员";
        if(sortieHeroes.Count>WarbandLimits.Heroes || count>WarbandLimits.Combat) return "超出战斗容量";
        if(e.kind==D.Dungeon && sortieUnits.Count>0) return "地下城仅限英雄";
        if(sortieHeroes.Any(h=>AssignedHero(h) || !h.CanFight || !playerTeams.Base.Characters.Members.Contains(h)) ||
           sortieUnits.Any(u=>AssignedUnit(u) || !ReadyUnit(u) || !playerTeams.Base.Units.Members.Contains(u))) return "成员状态已改变";
        return null;
    }

    private static bool ReadyUnit(GameUnit u)=>u.formationCount>0 && u.IsAlive && !u.IsInjured;

    private void OpenDistrictDungeon(DistrictIncident e)
    {
        if(e.kind==D.Dungeon)
            e.dungeon??=new AdventureSite(SiteKind.Dungeon,e.created,e.seed,()=>e.rank,dungeonTheme:e.theme,floorCount:e.floors);
    }

    private bool Respond(CityAgenda board,DistrictIncident e,bool authorizeScroll,bool showBattle=true)
    {
        responseNotice=BlockResponse(board,e,true);
        if(responseNotice!=null) return false;
        var order=board.Plan(e);
        if(order!=null && !authorizeScroll) {responseNotice="确认消耗一张事件加速卷后才可抢先出发";return false;}
        OpenDistrictDungeon(e);
        if(e.dungeon!=null && (!e.dungeon.CanProgress || e.dungeon.DungeonBattle!=null)) return false;
        var job=new DistrictOrder{goal=e,lord=FactionRegistry.PlayerFactionId};
        job.Schedule(Today);
        if(e.Combat)
        {
            job.units.AddRange(sortieUnits);
            job.heroes.AddRange(sortieHeroes);
        }
        if(order!=null)
        {
            if(!inventory.TryConsumeItem(ItemRegistry.EventPriorityScroll,1)) return false;
            job.executeDay=Math.Max(Today,job.executeDay-1);
            board.orders.Remove(order);
            board.Record(Today,"抢先响应 "+e.name+"，原计划撤销，部队留驻");
        }
        districtEvents.military-=RedPrice(e);
        districtEvents.artisan-=BluePrice(e);
        assembling=false;
        e.dispatch=job;
        if(!GuildHunt.Private(e.guards) && !ReservedCamp(e.guards))
            e.until=Math.Max(e.until,job.executeDay+1);
        if(job.Left(Today)==0) return ExecuteDispatch(board,e,showBattle);
        board.Record(Today,"派遣 · "+e.name+"，第 "+job.executeDay+" 回合可执行");
        return true;
    }

    private bool DispatchReadyRoster(DistrictOrder job)
    {
        var team=playerTeams.Base;
        return job.units.All(u=>ReadyUnit(u) && team.Units.Members.Contains(u)) &&
            job.heroes.All(h=>h.CanFight && team.Characters.Members.Contains(h));
    }

    private void CancelDispatch(CityAgenda board,DistrictIncident e,string reason)
    {
        var job=e.dispatch;
        if(job==null) return;
        if(job.started==Today)
        {
            districtEvents.military+=RedPrice(e);
            districtEvents.artisan+=BluePrice(e);
        }
        e.dispatch=null;
        board.Record(Today,e.name+" · "+reason+"，派遣解除");
    }

    private bool SpeedDispatch(CityAgenda board,DistrictIncident e)
    {
        var job=e?.dispatch;
        if(job==null || job.Left(Today)==0 || e.done || board?.city!=playerTeams.BaseCity ||
           !board.entries.Contains(e) || pendingPactDay!=0 || !DispatchReadyRoster(job) ||
           !inventory.TryConsumeItem(ItemRegistry.EventPriorityScroll,1)) return false;
        job.executeDay--;
        return true;
    }

    private bool ExecuteDispatch(CityAgenda board,DistrictIncident e,bool showBattle=true)
    {
        var job=e?.dispatch;
        var team=playerTeams.Base;
        if(job==null || job.Left(Today)>0 || e.done || e.encounter!=null || team.encounter!=null ||
            board?.city!=playerTeams.BaseCity || !board.entries.Contains(e) || pendingPactDay!=0) return false;
        if(!DispatchReadyRoster(job))
        {
            CancelDispatch(board,e,"兵力变化");
            return false;
        }
        if(e.dungeon!=null)
        {
            if(!e.dungeon.BeginStage(team,team.currentTile,Today,CreateBattleRules(),out responseNotice,
                craftBlessing.ApplyToBattle,job.heroes))
            {
                return false;
            }
            e.encounter=e.dungeon.DungeonBattle;
        }
        else if(e.Combat)
        {
            var left=new GameWarband("district_player","玩家探险队");
            foreach(var h in job.heroes) left.AddCharacter(h);
            foreach(var u in job.units) left.AddUnit(u,u.formationCount,u.formationCount);
            var right=e.Attack?e.resource.events.BuildGuards():BuildMapWarbandBattle(e.guards);
            e.encounter=new BattleEncounter(left,right,CreateBattleRules(),unchecked(e.seed+Today),team.currentTile,
                e.guards?.camp,e.guards,beforeFirstRound:craftBlessing.ApplyToBattle);
            if(e.Attack) e.resource.events.Fighting=true;
        }
        e.dispatch=null;
        if(e.encounter!=null)
        {
            if(!e.Attack) e.lastDay=Today;
            team.encounter=e.encounter;
            battleEncounters.Add(e.encounter);
            if(showBattle)
            {
                NotifyBattle(team);
                CraftAudio.Play(Cue.Battle);
                OpenBattleView(e.encounter);
            }
        }
        else
        {
            if(e.owner==Claim.Free) ClaimDeposit(e,Claim.Player);
            MineShift(board,e,true);
        }
        return true;
    }

    private void ResolveResponse(DistrictIncident e,BattleEncounter b,PlayerTeam team)
    {
        bool victory=b.resultStatus==BattleStatus.LeftVictory;
        b.LeftWarband?.Dispose();
        b.RightWarband?.Dispose();
        if(!e.Attack) e.lastDay=0;
        if(e.Attack)
        {
            notice=e.resource.events.Resolve(victory,e.Node,inventory,craftBlessing,b,team);
            if(victory) MineShift(districtEvents.At(playerTeams.BaseCity),e,false);
        }
        else if(!victory)
        {
            notice=e.name+"清剿失利";
            foreach(var a in b.Battle.Actors.Where(a=>a.team==BattleTeam.Right && a.SourceFormation?.unit!=null))
                a.SourceFormation.unit.formationCount=a.RemainingStackCount;
        }
        else if(e.Node!=null)
        {
            ClaimDeposit(e,Claim.Player);
            notice=e.name+"已归玩家所有，可以投入工匠点开采";
        }
        else
        {
            e.done=true;
            notice="已清剿"+e.name;
            AwardLocalStanding(b,WildReputation(e.guards,e.guards.camp,missionManager?.Accepted));
            if(e.guards.camp!=null)
            {
                var loot=CampManager.GenerateLoot(e.guards.camp,BuildingDay,gatheringRandom);
                EarnGold(loot.gold);
                foreach(var stack in loot.materials)
                {
                    var item=stack.definition.CreateInstance();
                    item.SetQuality(stack.quality);
                    b.BonusDrops.Add(item.ToInventoryItem(stack.quantity));
                }
                if(e.elite || gatheringRandom.NextDouble()*100<ArtisanGrowth.ChestChance(e.rank>=4?35:8,team))
                {
                    int roll=gatheringRandom.Next(100);
                    var size=e.elite?(gatheringRandom.Next(100)<5?ChestSize.Huge:e.rank>=6?ChestSize.Large:ChestSize.Medium):ChestSize.Small;
                    notice+="，获得"+TreasureChest.Award(inventory,TreasureChest.Create(roll<25?0:roll<80?1:2,size,e.rank,gatheringRandom),craftBlessing);
                }
            }
        }
        b.Report?.AddLine(notice);
    }
}
