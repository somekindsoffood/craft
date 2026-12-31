using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using D=DistrictKind;
using Rng=System.Random;

public sealed partial class GamePlaceholder
{
    private MapWarband CityGuard(WorldLocation city)=>FindCityGarrison(FactionRegistry.Find(city.ownerFactionId),city);
    private long DistrictPower(DistrictIncident e)
    {
        if(e.targetCity!=null) return CityGuard(e.targetCity) is MapWarband g ? NpcPolicy.Power(g) : 0;
        if(e.Attack) return e.resource.events.GuardPower;
        if(e.dungeon?.CurrentStage is AdventureSite.DungeonStage stage) return StagePower(stage);
        return e.guards==null ? 0 : NpcPolicy.Power(e.guards);
    }
    private bool ReservedForCity(GameUnit unit) => DistrictMode &&
        districtEvents.cities.Any(c=>c.orders.Any(o=>o.units.Contains(unit)));

    private void PlanDistrictOrders(CityAgenda board,Rng rng)
    {
        var city=board.city;
        var guard=CityGuard(city);
        if(guard?.CanFight!=true) return;
        var lord=guard.faction;
        var nearby=ProceduralWorldGenerator.AdjacentDistricts(world,city).Select(i=>world.regionCities[i])
            .Where(t=>lord.IsEnemy(t.ownerFactionId)).OrderBy(t=>GetCityGarrisonTeamCount(t)).FirstOrDefault();
        if(nearby!=null && BuildingDay>=lord.mobilizeDay && !board.orders.Any(o=>o.goal.kind==D.War))
        {
            var war=NewDistrictIncident(D.War,rng.Next(),GetCityLevel(nearby),1);
            war.targetCity=nearby;
            war.name="进攻"+nearby.name;
            board.Add(war,rng);
        }
        int cap=1+(GetCityLevel(city)-1)/2;
        int Priority(DistrictIncident e)
        {
            int score=rng.Next(40);
            if(e.Attack) return 200;
            if(e.kind==D.War) return score+NpcPolicy.Aggression(lord.style);
            if(e.Node!=null) return score+10*(int)e.Node.richness+
                (lord.style is NpcStyle.Industrial or NpcStyle.Commercial ? 25:5);
            if(e.kind==D.Camp) score+=20;
            return score+(100-city.stability)/5;
        }
        var units=guard.Members.Where(u=>ReadyUnit(u) && !missionManager.HasOrder(u) &&
            !board.orders.Any(o=>o.units.Contains(u)))
            .OrderByDescending(u=>u.EstimateFormationPower(u.formationCount)).ToList();
        var heroes=guard.Characters.Where(c=>c.CanFight && !board.orders.Any(o=>o.heroes.Contains(c))).ToList();
        long remaining=NpcPolicy.Power(guard);
        long reserve=remaining*3/10;
        remaining-=board.orders.Sum(o=>o.Power);
        // 城市不能包揽所有的初级战斗，最后一支普通巡逻队留给玩家。
        var practice=board.entries.FirstOrDefault(e=>e.kind==D.Patrol && !e.elite && e.dispatch==null && board.Plan(e)==null);
        foreach(var e in board.entries.Where(e=>e.Available && e.dispatch==null && board.Plan(e)==null && e!=practice && e.kind!=D.Dungeon &&
            e.owner!=Claim.Player && !HasLordAssignment(board,e) && !GuildHunt.Private(e.guards) && !ReservedCamp(e.guards)).OrderByDescending(Priority))
        {
            if(board.orders.Count>=cap || remaining<=reserve) break;
            long threat=DistrictPower(e);
            long need=Math.Max(1,threat*(e.kind==D.War?135:105)/100);
            if(need>remaining-reserve) continue;
            var order=new DistrictOrder{lord=lord.id,goal=e};
            foreach(var u in units)
            {
                if(order.Power+u.EstimateFormationPower(u.formationCount)>remaining-reserve) continue;
                order.units.Add(u);
                if(order.Power>=need) break;
            }
            foreach(var h in heroes)
            {
                if(order.Power>=need) break;
                if(order.Power+h.CombatPower<=remaining-reserve) order.heroes.Add(h);
            }
            if(order.Power<need) continue;
            units.RemoveAll(order.units.Contains);
            heroes.RemoveAll(order.heroes.Contains);
            remaining-=order.Power;
            order.Schedule(Today);
            e.until=Math.Max(e.until,order.executeDay+1);
            board.orders.Add(order);
        }
        board.entries.RemoveAll(e=>e.kind==D.War && board.Plan(e)==null);
    }

    private IEnumerable<DistrictOrder> Threats(WorldLocation city) =>
        districtEvents.cities.SelectMany(b=>b.orders).Where(o=>o.goal.targetCity==city).OrderBy(o=>o.executeDay);

    private bool ValidOrder(CityAgenda b,DistrictOrder o)
    {
        var e=o.goal;
        if(b.city.ownerFactionId!=o.lord || !b.entries.Contains(e) || !e.Available ||
           e.dispatch!=null || e.owner==Claim.Player || ReservedCamp(e.guards)) return false;
        var g=CityGuard(b.city);
        return g!=null && (e.kind!=D.War || g.faction.IsEnemy(e.targetCity.ownerFactionId)) &&
            (o.units.Any(u=>g.Members.Contains(u) && ReadyUnit(u)) ||
             o.heroes.Any(h=>g.Characters.Contains(h) && h.CanFight));
    }

    private void CancelPlan(CityAgenda b,DistrictOrder order,string why)
    {
        b.orders.Remove(order);
        if(order.goal.kind==D.War) b.entries.Remove(order.goal);
        b.Record(Today,order.goal.name+" · "+why);
    }

    private void RefundCanceledAid()
    {
        foreach(var a in ledger.aid.ToArray())
        {
            if(AidAvailable(a.order)) continue;
            ReturnAid(a);
            districtEvents.At(playerTeams.BaseCity)?.Record(Today,a.order.goal.name+" · 计划失效，协作投入已退还");
        }
    }

    // 在回合开始前决定攻守，避免依靠城市遍历顺序让同一驻军既出击又防守。
    private HashSet<WorldLocation> PrioritizeDefense()
    {
        var defenders=new HashSet<WorldLocation>();
        var attackers=new HashSet<WorldLocation>();
        foreach(var b in districtEvents.cities)
            foreach(var o in b.orders.ToArray())
                if(!ValidOrder(b,o)) CancelPlan(b,o,"目标或兵力变化，行动取消");
        var sieges=districtEvents.cities.SelectMany(b=>b.orders
            .Where(o=>o.goal.kind==D.War && o.Left(Today)==0).Select(o=>(b,o)))
            .OrderBy(x=>x.o.started).ThenByDescending(x=>x.o.Power).ThenBy(x=>x.b.city.tile.x)
            .ThenBy(x=>x.b.city.tile.y).ToList();
        // 先处理没有来袭的出兵城市。A→B→C 时 B 留守，只有互攻或环形进攻才需要裁定先后。
        while(sieges.Count>0)
        {
            int i=sieges.FindIndex(x=>!sieges.Any(y=>y.o.goal.targetCity==x.b.city));
            if(i<0) i=0;
            var (b,o)=sieges[i];
            sieges.RemoveAt(i);
            if(attackers.Contains(o.goal.targetCity))
            {
                CancelPlan(b,o,"同期交锋，敌方已先行出击");
                continue;
            }
            attackers.Add(b.city);
            defenders.Add(o.goal.targetCity);
            sieges.RemoveAll(x=>x.b.city==o.goal.targetCity);
        }
        foreach(var city in defenders)
        {
            var b=districtEvents.At(city);
            foreach(var o in b.orders.ToArray()) CancelPlan(b,o,"全员守城，撤销派遣");
        }
        RefundCanceledAid();
        return defenders;
    }

    private void RunDistrictOrders()
    {
        var defenders=PrioritizeDefense();
        foreach(var board in districtEvents.cities)
        {
            if(defenders.Contains(board.city)) continue;
            foreach(var e in board.entries.Where(e=>!e.done && e.owner==Claim.City && !e.Attack))
                MineShift(board,e,true);
            foreach(var order in board.orders.Where(o=>o.goal.kind!=D.War && o.Left(Today)==0).ToArray()) ResolveOrder(board,order);
        }
        foreach(var board in districtEvents.cities)
            foreach(var order in board.orders.Where(o=>o.goal.kind==D.War && o.Left(Today)==0).ToArray()) ResolveOrder(board,order);
        RefundCanceledAid();
    }

    private void ResolveOrder(CityAgenda board,DistrictOrder order)
    {
        if(ValidOrder(board,order)) ExecuteDistrictOrder(board,order);
        board.orders.Remove(order);
        if(order.goal.kind==D.War) board.entries.Remove(order.goal);
    }

    private void ExecuteDistrictOrder(CityAgenda board,DistrictOrder order)
    {
        var e=order.goal;
        var city=board.city;
        var guard=CityGuard(city);
        if(city.ownerFactionId!=order.lord || guard==null || !e.Available || e.owner==Claim.Player) return;
        bool war=e.kind==D.War;
        if(war && !guard.faction.IsEnemy(e.targetCity.ownerFactionId)) return;
        using var left=new GameWarband("district_left",city.name+"派遣队");
        foreach(var u in order.units)
            if(guard.Members.Contains(u) && ReadyUnit(u)) left.AddUnit(u,u.formationCount,u.formationCount);
        foreach(var h in order.heroes)
            if(guard.Characters.Contains(h) && h.CanFight) left.AddCharacter(h);
        if(left.CombatFormationCount==0) { board.Record(Today,e.name+" · 兵力不足，取消");return; }
        var defender=war?CityGuard(e.targetCity):e.guards;
        bool resolved=false;
        CityAid help=null;
        bool victory=true;
        if(e.Combat && (e.Attack || defender?.CanFight==true))
        {
            using var right=e.Attack?e.resource.events.BuildGuards():BuildMapWarbandBattle(defender);
            help=DeployAid(order,Incoming(order)?right:left);
            int seed=unchecked(e.seed+Today);
            using var battle=new BattleSystem(left,right,CreateBattleRules(),seed);
            SupportBonus(help,battle);
            SupportLordBonus(order,battle);
            var outcome=battle.RunToCompletion();
            victory=outcome==BattleStatus.LeftVictory;
            BattleEncounter.SettleEquipment(battle,new Rng(seed));
            BattleLoot.SettleCity(guard,BattleTeam.Left,battle,npcLootRandom,RefreshCityMarket);
            if(war) BattleLoot.SettleCity(defender,BattleTeam.Right,battle,npcLootRandom,RefreshCityMarket);
            ApplyNpcBattleLosses(battle);
            SettleAid(help,help?.defense==true ? outcome==BattleStatus.RightVictory : victory,battle);
            resolved=true;
            RemoveEmptyRanks(guard);
            if(defender!=null) RemoveEmptyRanks(defender);
        }
        board.Record(Today,e.Action+" · "+e.name+(victory?"  成功":"  失利"));
        if(!resolved && !Incoming(order)) SettleAid(DeployAid(order,left),true,null);
        ResolveLordSupport(order,victory,help,resolved);
        if(war)
        {
            districtEvents.At(e.targetCity)?.Record(Today,city.name+"来袭，"+(victory?"守城失利":"守城成功"));
            if(victory) OccupyDistrict(city,guard,order);
            return;
        }
        if(!victory) return;
        if(e.Node==null) e.done=true;
        else if(e.Attack)
        {
            // 城市只恢复开采，守卫战利品由城市战斗结算发放。
            e.resource.events.ClearDistrictAttack();
            MineShift(board,e,false);
        }
        else ClaimDeposit(e,Claim.City);
    }

    private void OccupyDistrict(WorldLocation city,MapWarband guard,DistrictOrder order)
    {
        var target=order.goal.targetCity;
        if(CityGuard(target)?.CanFight==true) return;
        var occupation=new MapWarband("occupy_"+Today+"_"+target.name,guard.faction,target.tile,city.name+"远征军")
            {isFieldArmy=true,homeLocation=city};
        foreach(var unit in order.units)
            if(guard.Members.Contains(unit) && unit.formationCount>0) occupation.TryAddUnit(unit);
        foreach(var hero in order.heroes)
            if(guard.Characters.Contains(hero) && hero.CanFight) occupation.TryAddCharacter(hero);
        if(!occupation.CanFight) return;
        mapWarbands.Add(occupation);
        ConquerCity(occupation,target);
        if(target.ownerFactionId!=guard.faction.id) {mapWarbands.Remove(occupation);return;}
        for(int i=guard.Members.Count-1;i>=0;i--)
            if(occupation.Members.Contains(guard.Members[i])) guard.RemoveUnitAt(i);
        for(int i=guard.Characters.Count-1;i>=0;i--)
            if(occupation.Characters.Contains(guard.Characters[i])) guard.RemoveCharacterAt(i);
    }
}
