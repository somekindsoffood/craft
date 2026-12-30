using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// 同一个事件同时供地图、城市计划、战斗和存档引用。坐标只在本城的 10×10 事件图上有效。
internal enum DistrictKind { Resource, Patrol, Beast, Camp, Dungeon, War, Visit }
internal enum Claim { Free, Player, City }

internal sealed class DistrictIncident
{
    public DistrictKind kind;
    public int seed,rank,created,until,column,row;
    public bool elite,guarded,done;
    public bool commissionIssued;
    public int guardGrade;
    public string CommissionKey => $"district-{created}-{seed}-{(int)kind}";
    public string name;
    public Claim owner;
    public WorldLocation resource, targetCity;
    public int floors;
    public DungeonTheme theme;
    public AdventureSite dungeon;
    public MapWarband guards;
    public BattleEncounter encounter;
    public int lastDay;
    public DistrictOrder dispatch;
    public int PreparationTurns => kind switch
    {
        DistrictKind.Visit => 0,
        DistrictKind.War => 3,
        DistrictKind.Camp => elite ? 3 : 2,
        DistrictKind.Dungeon => 1,
        DistrictKind.Resource when Attack => 1,
        DistrictKind.Resource when owner!=Claim.Free => 0, // 已控制矿点，继续开采无需重新部署。
        DistrictKind.Resource => guarded || Node?.richness>=GatheringRichness.Rich ? 2 : 1,
        _ => elite ? 2 : 1
    };
    // 地点与库存直接随事件归档，不在大地图额外生成一个可行军的目标。
    public WorldLocation Visit => kind==DistrictKind.Visit ? resource : null;
    public GatheringLocationState Node => resource?.gathering;
    public LocationEventKind Pending => resource?.events?.Pending ?? LocationEventKind.None;
    public bool Attack => Pending==LocationEventKind.Attack;
    public bool Combat => kind!=DistrictKind.Visit && (Node==null || guarded || Attack);
    public bool Available => kind!=DistrictKind.Visit && !done && encounter==null && (owner==Claim.Free || Attack);
    public bool Retained => owner!=Claim.Free || encounter!=null || dungeon?.AttemptActive==true;
    public string Action => kind switch
    {
        DistrictKind.War=>"进攻邻城", DistrictKind.Patrol=>"拦截巡逻队", DistrictKind.Camp=>"讨伐营地",
        DistrictKind.Beast=>"驱逐野兽", DistrictKind.Dungeon=>"探索地下城", DistrictKind.Visit=>"访问地点",
        _=>Attack?"清剿袭击者":guarded?"清剿守卫":"占领资源点"
    };
}

internal sealed class DistrictOrder
{
    public DistrictIncident goal;
    public string lord;
    public int started, executeDay;
    public void Schedule(int day)
    {
        started=day;
        executeDay=day+goal.PreparationTurns;
    }
    public int Left(int day)=>Mathf.Max(0,executeDay-day);
    public string Timing(int day)=>Left(day)==0 ? "本回合执行" : $"第 {executeDay} 回合执行 · 还需 {Left(day)} 回合";
    public float Progress(int day)=>1f-Left(day)/(float)Mathf.Max(1,goal.PreparationTurns);
    // 引用真实驻军成员，不在世界地图创建第二支军队。
    public List<GameUnit> units=new();
    public List<GameCharacter> heroes=new();
    public long Power => units.Sum(u=>(long)u.EstimateFormationPower(u.formationCount))+
        heroes.Where(h=>h.CanFight).Sum(h=>(long)h.CombatPower);
}

internal sealed class CityAgenda
{
    public WorldLocation city;
    public List<DistrictIncident> entries=new();
    public List<DistrictOrder> orders=new();
    public List<string> history=new();
    public void Record(int day,string result)
    {
        history.Insert(0,$"第 {day} 回合   ·   {result}");
        if(history.Count>40) history.RemoveAt(history.Count-1);
    }
    public DistrictOrder Plan(DistrictIncident e) => orders.Find(p=>p.goal==e);
    public int Count(DistrictKind type) => entries.Count(e=>!e.done && e.kind==type && e.owner==Claim.Free);
    public void Add(DistrictIncident e,System.Random rng)
    {
        // 坐标只在生成时确定。优先保持标志间距，拥挤时仍确保一格一处。
        int best=-1;
        int start=rng.Next(50);
        for(int i=0;i<50;i++)
        {
            int index=(i+start)%50,x=5+index%5,y=index/5;
            int d=entries.Count==0 ? 3 : entries.Min(a=>NpcPolicy.Distance(new Vector2Int(x,y),new Vector2Int(a.column,a.row)));
            if(d<=best || d==0) continue;
            best=d;e.column=x;e.row=y;
            if(d>=2) break;
        }
        if(best<0) return;
        entries.Add(e);
    }
}

internal sealed class DistrictCalendar
{
    public const int BaseMilitary=2, BaseArtisan=1;

    // 委托和清剿统一沿用行会的七阶倍率。日期只影响事件刷新，不参与计价。
    internal static int LordGold(MissionType type,int rank) =>
        GuildOffice.Scale(type==MissionType.DistrictVictory ? 800 : 650,rank);

    internal static int Bounty(DistrictIncident e) => GuildOffice.Scale(e.kind switch
    {
        DistrictKind.Patrol or DistrictKind.Beast => e.elite ? 180 : 100,
        DistrictKind.Camp => e.elite ? 350 : 250,
        _ => 0
    },e.rank);

    // 玩家领地开采的基础产率，叠加丰度倍数后，每消耗 100 储量产出 120 / 250 / 520 / 1350 份。
    internal static int MiningYieldPercent(GatheringRichness richness) => richness switch
    {
        GatheringRichness.Normal => 125,
        GatheringRichness.Rich => 130,
        GatheringRichness.Treasure => 135,
        _ => 120
    };

    public int day, military, artisan;
    public List<CityAgenda> cities=new();
    public CityAgenda At(WorldLocation city)=>cities.Find(d=>d.city==city);
}
