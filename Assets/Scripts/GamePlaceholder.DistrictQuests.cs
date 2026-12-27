using System.Linq;
using UnityEngine;
using static GuildGoal;
using D=DistrictKind;

public sealed partial class GamePlaceholder
{
    private void VisitIncident(DistrictIncident e,bool victory=false)
    {
        guilds?.Record(Sites,key:e.created+"-"+e.seed);
        guilds?.Record(Survey,key:e.kind.ToString());
        if(!victory) return;
        AdvanceLordMission(e, MissionType.DistrictVictory);
        if(e.Node!=null) guilds?.Record(Rescue);
        if(e.kind==D.Beast) guilds?.Record(Hunt);
    }

    // 标注当前有机会推进的目标。胜负、战力、掉落数量等在实际结算时再核验。
    private bool RelatedOrder(GuildOrder t,DistrictIncident e)
    {
        if(!t.accepted || t.Completed || t.end<=guilds.day) return false;
        if(t.spec.targetKind!=GuildTarget.None) return t.spec.enemy!=null && t.spec.enemy==e.guards;
        if(t.goal==Journey) return districtEvents.cities.Any(c=>c.Plan(e)!=null);
        if(t.goal==Sites) return !t.groups.ContainsKey(e.created+"-"+e.seed);
        if(t.goal==Survey) return !t.groups.ContainsKey(e.kind.ToString());
        if(t.goal==Rescue) return e.Node!=null && e.Combat;
        if(t.goal==Hunt) return e.kind==D.Beast;
        if(e.Node!=null && t.minRank<=e.Node.Definition.rank && e.owner!=Claim.City)
        {
            var type=e.Node.Definition.resourceType;
            if(t.goal is MineSites or MineralsFound or Exhausted or HiddenSeam)
                return type is GatheringResourceType.Mineral or GatheringResourceType.MagicStone;
            if(t.goal==MagicMining) return type==GatheringResourceType.MagicStone;
            if(t.goal==Logging) return type==GatheringResourceType.Wood;
        }
        if(e.kind==D.Dungeon && t.goal is Floors or Clear or Themes or Deep or Abyss)
            return e.floors>=(t.goal==Deep?6:t.goal==Abyss?7:3);
        if(!e.Combat || t.minRank>e.rank || e.kind!=D.Dungeon && DistrictPower(e)<t.spec.minPower) return false;
        return t.goal switch
        {
            NatureHunt=>e.guards?.faction==FactionRegistry.Wild,
            Camps=>e.kind==D.Camp,
            Elite=>e.kind==D.Camp && e.elite,
            Kills or Wins or Victories or Matched or Inferior=>true,
            _=>false
        };
    }

    private string RelatedTask(DistrictIncident e)
    {
        foreach(var c in fealty.temporary.active)
        {
            if(c.Completed) continue;
            bool related=c.kind switch
            {
                ShortKind.Camp=>e.guards?.camp!=null && c.camp==e.guards.camp,
                ShortKind.Hunt=>e.kind==D.Beast && c.victories<2 || c.harvested<30 && e.Node!=null &&
                    e.owner!=Claim.City && ShortContract.Animal(GatheringLocationSystem.ToItemType(e.Node.Definition.resourceType)),
                ShortKind.Muster=>e.guards?.faction==FactionRegistry.Wild,
                ShortKind.Mine=>e.Node!=null && e.owner!=Claim.City &&
                    ShortContract.Ore(GatheringLocationSystem.ToItemType(e.Node.Definition.resourceType)),
                _=>false
            };
            if(related) return c.Title+"契约";
        }
        foreach(var office in guilds.offices)
            foreach(var t in office.board)
                if(RelatedOrder(t,e)) return t.title;
        return null;
    }

    private bool HasLordAssignment(CityAgenda board, DistrictIncident e) =>
        board.city == playerTeams.BaseCity && e.commissionIssued &&
        missionManager.DistrictOrderFor(board.city, e.CommissionKey, true) != null;

    private DistrictIncident CommissionTarget(MissionInstance m)
    {
        var board = districtEvents.At(m.publisher);
        var e = board?.entries.Find(entry => !entry.done && entry.CommissionKey == m.targetId);
        if (e == null) return null;
        if (m.type == MissionType.DistrictAid) return board.Plan(e) == null ? null : e;
        if (board.Plan(e) != null || e.owner == Claim.City) return null;
        if (m.type == MissionType.DistrictHarvest) return e.Node?.IsDepleted == false ? e : null;
        return e.guards != null && !GuildHunt.Private(e.guards) && !ReservedCamp(e.guards) ? e : null;
    }

    // 委托跟随事件刷新。只有同一事件的玩家结算能推进委托，已完成的凭证在事件消失后仍可领取。
    private void SyncLordMissions(CityAgenda board)
    {
        if (board == null || missionManager == null || board.city != playerTeams.BaseCity) return;
        var city = board.city;
        var offers = missionManager.GetAvailable(city);
        var posted = missionManager.GetAccepted(city).Concat(offers).Where(m => m.IsDistrict).ToArray();
        foreach (var m in posted)
        {
            if (m.IsComplete || CommissionTarget(m) != null) continue;
            missionManager.WithdrawOrder(m);
            if (m.IsAccepted) AlertPlayer($"领主委托「{m.title}」的行动已结束，委托撤回。");
        }

        int active = missionManager.Accepted.Count(m => m.IsDistrict && m.publisher == city && !m.IsComplete);
        int count = offers.Count(m => m.IsDistrict);
        int limit = Mathf.Max(0, 3 - active);
        bool Free(DistrictIncident e) => !e.commissionIssued && e.Available && e.owner == Claim.Free &&
            e.dispatch == null && !GuildHunt.Private(e.guards) && !ReservedCamp(e.guards);
        void Post(MissionType type, DistrictIncident e)
        {
            if (e == null || count >= limit) return;
            int rank = Mathf.Clamp(e.rank, 1, 7);
            int duration = Mathf.Max(3, e.PreparationTurns + 2);
            var plan = board.Plan(e);
            if (plan != null) duration = Mathf.Max(duration, plan.executeDay - Today + 2);
            string action = type == MissionType.DistrictAid ? "支援驻军" :
                type == MissionType.DistrictHarvest ? "采集物资" : e.Action;
            var m = new MissionInstance
            {
                id = "lord-" + e.CommissionKey, targetId = e.CommissionKey, publisher = city,
                type = type, rank = rank, title = action + " · " + e.name, requestedQuantity = 1,
                settlementMode = MissionSettlementMode.AllRequired, state = MissionState.Available,
                createdDay = BuildingDay, expiresDay = BuildingDay + duration,
                targetName = type switch
                {
                    MissionType.DistrictAid => $"在驻军第 {plan.executeDay} 回合行动前支援「{e.name}」的行动，并助其成功。",
                    MissionType.DistrictHarvest => $"派队前往「{e.name}」，占领后完成一轮采集，获得材料。",
                    _ => $"在领地事件中派出队伍，击败「{e.name}」。"
                },
                reward = new MissionReward
                {
                    gold = DistrictCalendar.LordGold(type,rank),
                    reputation = 5 + 2 * rank, experience = 20 + 15 * rank
                }
            };
            offers.Insert(count++, m);
            e.commissionIssued = true;
        }
        // 优先保证三种行动都有代表。只从本城真实可交互的事件挑选，不额外刷怪。
        foreach (var type in new[] { MissionType.DistrictAid, MissionType.DistrictHarvest, MissionType.DistrictVictory })
        {
            if (count >= limit || offers.Exists(m => m.type == type) ||
                missionManager.Accepted.Any(m => m.publisher == city && m.type == type && !m.IsComplete)) continue;
            var target = board.entries.Where(Free).Where(e => type switch
            {
                MissionType.DistrictAid => board.Plan(e) != null && e.kind != D.War,
                MissionType.DistrictHarvest => board.Plan(e) == null && e.Node?.IsDepleted == false,
                _ => board.Plan(e) == null && (e.kind is D.Patrol or D.Beast or D.Camp) && e.guards != null
            }).OrderBy(e => e.rank).ThenBy(e => e.elite).FirstOrDefault();
            Post(type, target);
        }
        foreach (var target in board.entries.Where(Free).Where(e => board.Plan(e) == null &&
            (e.kind is D.Patrol or D.Beast or D.Camp) && e.guards != null))
        {
            if (count >= limit) break;
            Post(MissionType.DistrictVictory, target);
        }
    }

    private void AdvanceLordMission(DistrictIncident e, MissionType type)
    {
        if (!e.commissionIssued) return;
        var m = missionManager?.DistrictOrderFor(playerTeams.BaseCity, e.CommissionKey, true);
        if (m == null || m.type != type || m.state != MissionState.Accepted) return;
        m.submittedQuantity = m.requestedQuantity;
        m.state = MissionState.ReadyToTurnIn;
        AlertPlayer("领主委托已完成，可回大厅领取奖励。");
    }

    private void TaskMark(Rect r,DistrictIncident e)
    {
        var mission = e.commissionIssued ? missionManager?.DistrictOrderFor(playerTeams.BaseCity, e.CommissionKey, false) : null;
        if (mission != null)
        {
            HallGlyph(r, mission.IsAccepted ? Seal.Mark : Seal.Commission);
            if (r.Contains(Event.current.mousePosition))
                craftTip = (mission.IsAccepted ? "已领取委托 · " : "可领取委托 · ") + mission.title;
            return;
        }
        string title=RelatedTask(e);
        if(title==null) return;
        QuestArt.TaskBadge(r);
        if(r.Contains(Event.current.mousePosition)) craftTip="关联任务 · "+title;
    }
}
