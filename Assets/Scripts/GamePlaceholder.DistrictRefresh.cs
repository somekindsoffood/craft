using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Rng = System.Random;
using D = DistrictKind;
using G = GatheringResourceType;

public sealed partial class GamePlaceholder
{
    private DistrictCalendar districtEvents=new();
    private static readonly int[,] nodeRankOdds={
        {95,5,0,0},{80,20,0,0},{40,55,5,0},{25,60,15,0},{15,30,50,5},{10,20,55,15},{5,15,35,45}
    };
    private static readonly int[,] depthOdds={
        {85,15,0,0,0},{65,30,5,0,0},{35,50,15,0,0},{20,40,35,5,0},
        {10,25,35,25,5},{5,15,30,40,10},{5,10,20,40,25}
    };
    private static readonly int[,] guardOdds={{0,5,15,30},{5,10,25,40},{10,20,35,55},{15,30,50,75}};
    private static readonly int[] resourceWeights={18,16,13,12,10,11,11,9};
    private static int DrawDistrictRank(Rng rng,int[,] odds,int tier)
    {
        int roll=rng.Next(100);
        for(int i=0;i<odds.GetLength(1);i++)
            if((roll-=odds[tier-1,i])<0) return i;
        return 0;
    }

    private void PrepareDistrictEvents()
    {
        if (!DistrictMode) return;
        // 研究当回合只发放新增加的一点，已消耗的点数留到下回合恢复。
        playerTeams.TechnologyTree.PointResearched=tech=>
        {
            if(tech==Technology.MilitaryPoints) districtEvents.military++;
            if(tech==Technology.ArtisanPoints) districtEvents.artisan++;
        };
        if (districtEvents.day!=0)
        {
            districtEvents.military=Math.Min(districtEvents.military,playerTeams.TechnologyTree.MilitaryLimit);
            districtEvents.artisan=Math.Min(districtEvents.artisan,playerTeams.TechnologyTree.ArtisanLimit);
            // 旧档已派遣的地下城队伍也按出发后一天就绪，保留已经加速到期的日期。
            foreach(var board in districtEvents.cities)
                foreach(var e in board.entries)
                    if(e.Visit?.site is AdventureSite site)
                        site.equipmentProgress=site.IsMerchant ? MerchantProgress : SiteEquipmentProgress;
                    else if(e.kind==D.Dungeon && e.dispatch is DistrictOrder job)
                        job.executeDay=Math.Min(job.executeDay,job.started+e.PreparationTurns);
            SyncLordMissions(districtEvents.At(playerTeams.BaseCity));
            return;
        }
        inventory.Receive(ItemRegistry.CreateInstance(ItemRegistry.EventPriorityScroll).ToInventoryItem(2));
        foreach (var c in world.regionCities) districtEvents.cities.Add(new CityAgenda{city=c});
        PublishDistrictEvents(true);
    }

    // 第 1～5 天采用开局权重，第 6～15 天线性回归常规。全程只按游戏日计算，读档不重置。
    internal static int DistrictOdds(int day,int opening,int normal) =>
        opening+Mathf.RoundToInt((normal-opening)*Mathf.Clamp(day-5,0,10)/10f);

    private void PublishDistrictEvents(bool first)
    {
        districtEvents.day=Today;
        ResetResponsePoints();
        ClearResponseSelection();
        var defenders=PrioritizeDefense();
        foreach(var board in districtEvents.cities)
        {
            foreach(var e in board.entries)
            {
                if(e.dispatch==null) continue;
                if(e.done || !DispatchReadyRoster(e.dispatch) ||
                    !e.Retained && e.until<=Today)
                    CancelDispatch(board,e,"目标或兵力变化");
                else if(e.dispatch.executeDay==Today) board.Record(Today,e.name+" · 准备完毕，可执行");
            }
            board.entries.RemoveAll(e=>e.done || (board.Plan(e)==null && e.dispatch==null &&
                (e.kind==D.War || !e.Retained && e.until<=Today)));
            var city=board.city;
            var rng=new Rng(unchecked(settings.seed ^ city.tile.x*73856093 ^ city.tile.y*83492791 ^ Today*19349663));
            int tier=Mathf.Clamp(Mathf.Max(GetCityLevel(city),campaign?.strongestCraft??1),1,7);
            var plots=ProceduralWorldGenerator.Plots(world,city).ToList();
            int extra=city.buildings.Count(b=>b.kind is CityBuildingKind.SiteBlueprint or CityBuildingKind.SiteWatchtower);
            int cap=Math.Min(10,(plots.Count>=19?7:2+plots.Count/4)+extra);
            int remaining=cap-board.Count(D.Resource);
            int count=first ? remaining : Math.Min(remaining,1+(rng.Next(100)<Math.Min(95,(cap-3)*20)?1:0));
            for(int i=0;i<count && board.entries.Count<40;i++)
                AddDistrictResource(board,plots,tier,rng);

            int outpost=EventLevel(city,CityBuildingKind.BorderPost);
            int fort=EventLevel(city,CityBuildingKind.FrontierFort);
            int patrols=1+(rng.Next(100)<SecondPatrolChance(outpost)?1:0);
            for(int i=0;i<patrols;i++) AddRoamer(board,D.Patrol,Math.Max(1,tier-1),false,rng);
            bool surge=During(SeasonEvent.Beasts);
            int beasts=(surge?2:1)+(rng.Next(100)<100-city.stability?1:0);
            for(int i=0;i<beasts;i++) AddRoamer(board,D.Beast,tier,false,rng);
            if(rng.Next(100)<ElitePatrolChance(outpost)) AddRoamer(board,D.Patrol,tier,true,rng);
            if(board.entries.Count(e=>e.kind==D.Camp && !e.elite)<(surge?4:3) && rng.Next(100)<(surge?55:DistrictOdds(Today,20,25))+5*fort)
                AddRoamer(board,D.Camp,tier,false,rng);
            if(!board.entries.Exists(e=>e.kind==D.Camp && e.elite) && rng.Next(100)<(DistrictOdds(Today,0,5)+2*fort))
                AddRoamer(board,D.Camp,tier,true,rng);
            if(During(SeasonEvent.Invasion) && (BuildingDay-activities.ends)%5==0 && board.entries.Count<50)
            {
                var invader=NewDistrictIncident(D.Patrol,rng.Next(),Math.Min(7,tier+1),5);
                invader.name="深渊入侵 · 裂隙卫队";
                invader.elite=true;
                invader.guards=BuildDistrictGuards(invader,city,rng);
                board.Add(invader,rng);
            }
            if(rng.Next(100)<DungeonOdds(city))
            {
                int seed=rng.Next();
                int floors=3+DrawDistrictRank(rng,depthOdds,tier);
                var theme=(DungeonTheme)rng.Next(DungeonThemes.Count);
                var e=NewDistrictIncident(D.Dungeon,seed,tier,3);
                e.name=DungeonThemes.Name(theme);
                // 仅本城可挑战。异地情报不预建所有楼层的守军与战利品。
                e.floors=floors;e.theme=theme;
                board.Add(e,rng);
            }
            if(!defenders.Contains(city)) PlanDistrictOrders(board,rng);
            if(city==playerTeams.BaseCity)
            {
                RefreshDistrictVisits(board);
                SyncLordMissions(board);
            }
        }
    }

    private int SecondPatrolChance(int level) => Math.Min(100,DistrictOdds(Today,70,50)+10*level);
    private int ElitePatrolChance(int level) => DistrictOdds(Today,5,15)+5*level;
    private int DungeonChance(int level) => DistrictOdds(Today,5,15)+10*level;
    private int DungeonOdds(WorldLocation city) => DungeonChance(EventLevel(city,CityBuildingKind.Guild));

    private DistrictIncident NewDistrictIncident(D kind,int seed,int rank,int duration) =>
        new(){kind=kind,rank=rank,created=Today,until=Today+duration,seed=seed};

    private void AddDistrictResource(CityAgenda board,List<Vector2Int> plots,int tier,Rng rng)
    {
        var c=board.city;
        // 首个资源点总能直接采集，其他点继续按地形、位阶和丰度抽守军。
        bool starter=Today==1 && board.Count(D.Resource)==0;
        int rank=starter ? 1 : DrawDistrictRank(rng,nodeRankOdds,tier)+1;
        var choices=new List<(GatheringLocationDefinition def,int weight)>();
        int total=0;
        // 只在此地形没有对应阶位时降阶，保留低阶资源。
        for(;rank>=1 && choices.Count==0;rank--)
        foreach(var def in GatheringLocationSystem.Definitions)
        {
            if(def.rank!=rank) continue;
            int match=plots.Count(p=>def.allowedTerrain.Allows(world.terrain[p.y*world.width+p.x]));
            if(match==0) continue;
            G t=def.resourceType;
            int score=t is G.Mineral or G.Bone or G.MagicStone or G.Soul ? c.mineralDiscovery : c.ecologyRichness;
            int weight=resourceWeights[(int)t]*(50+score)*(match*2>=plots.Count ? 16 : match*4>=plots.Count ? 13 : 10);
            if(board.entries.Exists(e=>e.Node?.Definition.resourceType==t)) weight/=2;
            if(During(SeasonEvent.Mana) && t is G.MagicStone or G.Soul) weight*=2;
            total+=weight;
            choices.Add((def,weight));
        }
        if(total==0) return;
        int roll=rng.Next(total);
        var pick=choices.First(a=>(roll-=a.weight)<0).def;
        roll=rng.Next(100);
        int rich=roll<50?0:roll<87?1:roll<98?2:3;
        if(pick.resourceType==G.Mineral && During(SeasonEvent.Veins) && rng.Next(2)==0) rich=Math.Max(rich,2);
        int survey=EventLevel(c,CityBuildingKind.GeologyHall);
        if(rich<3 && survey>0 && rng.Next(100)<10*survey) rich++;
        var state=GatheringLocationSystem.CreateState(pick,(GatheringRichness)rich,rng);
        var node=NewDistrictIncident(D.Resource,rng.Next(),pick.EncounterRank,3+rich);
        node.resource=new WorldLocation{type=WorldLocationType.Gathering,gathering=state,name=pick.displayName};
        node.name=pick.displayName;
        node.guarded=!starter && rng.Next(100)<guardOdds[pick.rank-1,rich];
        if(node.guarded)
        {
            node.guardGrade=Math.Min(3,1+rich);
            node.guards=BuildDistrictGuards(node,c,rng);
        }
        int scale=node.guarded?new[]{100,140,180,240}[node.guardGrade]:new[]{65,80,100,100}[rich];
        state.maxReserve=state.remainingReserve=Math.Max(1,(state.maxReserve*scale+50)/100);

        board.Add(node,rng);
        node.resource.tile=new Vector2Int(node.column,node.row);
    }

    private void AddRoamer(CityAgenda board,D kind,int rank,bool elite,Rng rng)
    {
        int roll=rng.Next(100);
        if(kind!=D.Patrol || elite) rank=Mathf.Clamp(rank+(roll<10?-2:roll<35?-1:roll<85?0:roll<98?1:2),1,7);
        var e=NewDistrictIncident(kind,rng.Next(),rank,kind==D.Camp?(elite?7:5):(elite?2:1));
        e.elite=elite;
        e.name=kind==D.Beast?"游荡兽群":kind==D.Patrol?(elite?"精英巡逻队":"普通巡逻队"):(elite?"精英营地":"野怪营地");
        e.guards=BuildDistrictGuards(e,board.city,rng);
        board.Add(e,rng);
    }

    private MapWarband BuildDistrictGuards(DistrictIncident e, WorldLocation city,Rng rng)
    {
        var race=(UnitRace)rng.Next(3);
        var army=new MapWarband("district_"+e.seed,FactionRegistry.Wild,city.tile,e.name);
        bool patrol=e.kind==D.Patrol && !e.elite;
        bool camp=e.kind==D.Camp;
        if(camp)
        {
            var def=CampRegistry.Find(race,e.rank);
            army.isCamp=true;
            army.camp=new CampInstance{id=army.id,warband=army,definition=def,createdDay=BuildingDay,isElite=e.elite};
            army.displayName=e.name=(e.elite?"精英 · ":"")+def.displayName;
        }
        int count=patrol ? 1 : camp ? 3+e.rank/2+(e.elite?2:0) :
            e.kind==D.Resource ? 1+e.rank/2 : e.elite ? 3 : rng.Next(1,3);
        for(int i=0;i<count;i++)
        {
            int rank=Math.Max(1,e.rank-(i==0?0:rng.Next(3)));
            var pool=UnitRegistry.Units.Where(u=>u.rank==rank && u.race==race).ToList();
            if(e.kind==D.Beast) pool=UnitRegistry.Units.Where(u=>u.rank<=rank &&
                u.id is "dwarf_hound" or "elf_forest_wolf" or "dwarf_spider" or "elf_treant").ToList();
            if(pool.Count==0) continue;
            var u=pool[rng.Next(pool.Count)].Copy();
            float fill=patrol?rng.Next(25,46):e.elite?rng.Next(70,101):rng.Next(40,71);
            u.formationCount=Math.Max(1,Mathf.RoundToInt(u.maxFormationCount*fill/100));
            if(e.rank==1 && patrol) u.formationCount=Math.Min(u.maxFormationCount,rng.Next(4,9));
            if(e.rank==1 && e.kind==D.Resource && e.guardGrade is 1 or 2)
                u.formationCount=Math.Min(u.maxFormationCount,e.guardGrade==1?rng.Next(6,11):rng.Next(10,19));
            u.injuredCount=0;
            army.TryAddUnit(u);
        }
        if(e.elite || camp && rng.Next(4)==0)
            army.TryAddCharacter(CharacterRegistry.CreateRandomProfessionInstance(race,Mathf.Clamp((e.rank+1)/2,1,4),rng,army.id+"_hero"));
        return army;
    }
}
