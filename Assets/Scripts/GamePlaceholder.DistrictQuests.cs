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

    private void TaskMark(Rect r,DistrictIncident e)
    {
        var mission = LordAssignment(e) ?? (e.commissionIssued ? missionManager?.DistrictOrderFor(playerTeams.BaseCity, e.CommissionKey, false) : null);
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
