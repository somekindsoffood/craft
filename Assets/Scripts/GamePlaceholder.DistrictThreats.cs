using System;
using System.Linq;
using D=DistrictKind;
using Rng=System.Random;

public sealed partial class GamePlaceholder
{
    // 只有玩家驻地的新遭遇按兵力定档。保留固定基准，使升级后能打过原来吃力的目标。
    private int LocalStrength(bool heroesOnly=false)
    {
        int heroes=playerTeams.Base.Characters.Members.Where(h=>h.Role==CharacterRole.Hero && h.CanFight)
            .OrderByDescending(h=>h.CombatPower).Take(WarbandLimits.Heroes).Sum(h=>h.CombatPower);
        if(heroesOnly)return Math.Max(180,40+heroes*4/5);
        int troops=(int)GameUnit.EstimateGroupPower(playerTeams.Base.Units.Members);
        var recent=missionManager?.lordPower;
        double history=recent?.Count>0?recent.Average():heroes+troops;
        return Math.Max(180,40+(int)(.7*heroes+.35*troops+.1*history));
    }

    private static readonly (string name,int percent,int squads)[] LocalThreatBands={
        ("斥候巡逻队",42,1),("轻装巡逻队",60,1),("武装巡逻队",76,2),
        ("精英游骑队",90,1),("精英猎兵队",114,2),("精英近卫队",138,2),
        ("前哨",82,1),("驻营",108,2),("营寨",134,3),("堡垒",158,3),
        ("精英据点",180,4),("精英要塞",218,5)
    };

    private void PublishLocalThreats(CityAgenda board,Rng rng,int tier,int outpost,int fort,bool surge,bool first)
    {
        int strength=LocalStrength();
        void Spawn(int band)
        {
            if(board.entries.Count>=50)return;
            var profile=LocalThreatBands[band];
            bool camp=band>=6, elite=band is >=3 and <=5 or >=10;
            int target=(int)(strength*profile.percent*.01*rng.Next(94,107)*.01);
            int rank=Math.Min(tier,target switch {<340=>1,<650=>2,<1100=>3,<1750=>4,<2600=>5,<3700=>6,_=>7});
            var e=NewDistrictIncident(camp?D.Camp:D.Patrol,rng.Next(),rank,camp?(elite?7:5):(elite?2:1));
            e.elite=elite;
            var race=(UnitRace)rng.Next(3);
            var def=camp?CampRegistry.Find(race,rank):null;
            e.name=camp?profile.name+" · "+def.displayName:profile.name;
            var army=e.guards=new MapWarband("district_"+e.seed,FactionRegistry.Wild,board.city.tile,e.name);
            if(camp)
            {
                army.isCamp=true;
                army.camp=new CampInstance{id=army.id,warband=army,definition=def,createdDay=BuildingDay,isElite=elite};
            }
            if((elite || band==9) && target>=360 && rng.Next(100)<(band>=10?90:40))
            {
                var leader=CharacterRegistry.CreateRandomProfessionInstance(race,Math.Clamp((rank+1)/2,1,4),rng,army.id+"_hero");
                if(leader!=null && leader.CombatPower>0 && leader.CombatPower<=target*.55) army.TryAddCharacter(leader);
            }
            FitDistrictArmy(army,race,rank,target,profile.squads,rng);
            board.Add(e,rng);
        }
        // 每回合留一个容易上手的目标，其他梯度可以交叠。
        Spawn(rng.Next(2));
        if(rng.Next(100)<SecondPatrolChance(outpost))Spawn(2);
        int Count(D kind,bool elite)=>board.entries.Count(e=>!e.done && e.kind==kind && e.elite==elite);
        int elites=Count(D.Patrol,true);
        if(elites<2 && (first || rng.Next(100)<ElitePatrolChance(outpost)))Spawn(first?3:rng.Next(3,6));
        int camps=Count(D.Camp,false);
        if(camps==0){Spawn(6);camps++;}
        if(camps<(surge?5:4) && (first || rng.Next(100)<(surge?80:45)+5*fort))
            Spawn(first?7:rng.Next(6,10));
        if(Count(D.Camp,true)==0 && rng.Next(100)<DistrictOdds(Today,7,14)+2*fort)
            Spawn(rng.Next(10,12));
    }

    // 用实战同源的编队估值反推人数。小队优先成编，兵力不足时不拆成多个单人队。
    private static void FitDistrictArmy(MapWarband army,UnitRace race,int rank,int budget,int squads,Rng rng)
    {
        int left=budget-(int)NpcPolicy.Power(army);
        int desired=Math.Min(Math.Max(squads,1+budget/900),Math.Max(1,left/90));
        var pool=UnitRegistry.Units.Where(u=>u.race==race && u.rank<=rank)
            .OrderByDescending(u=>u.rank).ThenBy(_=>rng.Next()).ToList();
        while(left>0 && army.FreeCombatSlots>0 && pool.Count>0)
        {
            int slice=left/Math.Max(1,desired-army.Members.Count);
            int round=army.Members.Count;
            var choice=pool.Where(u=>u.EstimateFormationPower(Math.Min(3,u.maxFormationCount))<=slice*1.12)
                .OrderByDescending(u=>u.rank)
                .ThenByDescending(u=>round==0?u.position==UnitPosition.Front:u.position!=UnitPosition.Front)
                .FirstOrDefault();
            if(choice==null)
            {
                if(round>0)break;
                choice=pool.OrderBy(u=>u.EstimateFormationPower(1)).First();
            }
            pool.Remove(choice);
            var unit=choice.Copy();
            unit.injuredCount=0;
            unit.formationCount=NearestSize(unit,unit.maxFormationCount,slice);
            if(round>0 && unit.formationCount<Math.Min(3,unit.maxFormationCount))break;
            if(!army.TryAddUnit(unit))break;
            left=budget-(int)NpcPolicy.Power(army);
            if(left<Math.Max(45,budget/10))break;
        }
        // 一阶可用兵种可能比目标编队数少，优先补齐已有编队，避免重型营地反而更弱。
        foreach(var unit in army.Members)
        {
            if(left<=0)break;
            int old=unit.EstimateFormationPower(unit.formationCount);
            int count=NearestSize(unit,unit.maxFormationCount,old+left);
            if(count<=unit.formationCount)continue;
            unit.formationCount=count;
            left-=unit.EstimateFormationPower(count)-old;
        }
    }

    private static int NearestSize(GameUnit unit,int max,int power)
    {
        int lo=1,hi=Math.Max(1,max);
        while(lo<hi)
        {
            int mid=(lo+hi)/2;
            if(unit.EstimateFormationPower(mid)<power)lo=mid+1; else hi=mid;
        }
        return lo>1 && power-unit.EstimateFormationPower(lo-1)<unit.EstimateFormationPower(lo)-power?lo-1:lo;
    }

    private static void PrepareDungeonApproach(DistrictIncident e)
    {
        // 仅调整新生成的驻地地下城。按楼层递增预算，保留主题、兵种、首领和原有上限。
        if(e.entryPower<=0)return;
        int previous=0;
        for(int i=0;i<e.dungeon.stages.Count;i++)
        {
            var room=e.dungeon.stages[i];
            int target=Math.Max(previous+15,e.entryPower*(80+35*i)/100);
            int left=target-(room.enemyHero?.CombatPower??0);
            int count=room.guards.Count;
            foreach(var u in room.guards)
            {
                u.formationCount=NearestSize(u,u.formationCount,Math.Max(1,left/count--));
                left-=u.EstimateFormationPower(u.formationCount);
            }
            previous=(int)StagePower(room);
        }
    }
}
