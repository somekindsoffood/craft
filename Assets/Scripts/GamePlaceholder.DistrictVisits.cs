using System;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using D=DistrictKind;
using Rng=System.Random;
using S=SiteKind;

public sealed partial class GamePlaceholder
{
    // 测试剧本标识只随手动存档保存，不取用旧版菜单留在 PlayerPrefs 的测试编号。
    internal enum DistrictSample { All=0x445331, Trade=0x445332, Lords=0x445333 }
    private static DistrictSample openDistrictShowcase;
    private bool TradeSample => settings?.testScenario==(int)DistrictSample.Trade;
    private bool LordSample => settings?.testScenario==(int)DistrictSample.Lords;
    private bool districtShowcase;

    internal static void OpenDistrictShowcase(DistrictSample mode=DistrictSample.All)
    {
        openDistrictShowcase=mode;
        SceneManager.LoadScene("Game");
    }

    // 同一处临时地点仅首次成交消耗工匠点。查看、交易失败、再次进入都不重复扣点。
    private bool CanUseVisit(AdventureSite site) => selectedIncident?.Visit?.site!=site ||
        selectedIncident.lastDay>0 || MissingPoint(selectedIncident)==null;

    private void CompleteVisit(DistrictIncident e)
    {
        if(e.lastDay==0)
        {
            SpendPoint(e);
            e.lastDay=Today;
        }
        VisitIncident(e);
    }

    // 只有临时地点参加轮换。地下城继续走原有的英雄挑战和楼层结算。
    private static readonly S[] VisitingSites={
        S.Wanderer,S.BlackMarket,S.Goblin,S.Jeweler,S.Blueprint,S.Exchange,S.Caravan,
        S.Refinery,S.HumanExiles,S.ElfRetreat,S.DwarfExpedition
    };

    private void AddDistrictVisit(CityAgenda board,S kind,Rng rng)
    {
        if(board.entries.Count>=50 || board.entries.Exists(e=>e.Visit?.site.kind==kind)) return;
        int seed=rng.Next();
        var site=new AdventureSite(kind,Mathf.FloorToInt(SiteTime),seed,SiteEquipmentProgress,MerchantProgress,
            hasPlan:inventory.Blueprints.HasBlueprint, buyer:inventory);
        var e=NewDistrictIncident(D.Visit,seed,1,site.Period);
        e.name=kind==S.BlackMarket?"黑市商人":site.Name;
        e.resource=new WorldLocation{type=WorldLocationType.Adventure,site=site,tile=board.city.tile,name=e.name};
        board.Add(e,rng);
    }

    private static int OpeningVisitWeight(S kind) => kind switch
    {
        S.Wanderer=>20, S.Exchange=>18, S.Caravan=>15, S.Goblin or S.Blueprint=>12,
        S.BlackMarket=>7, S.Jeweler=>4, S.Refinery or S.HumanExiles or S.ElfRetreat or S.DwarfExpedition=>3,
        _=>0
    };

    // 已在场的地点从权重池中移除，避免抽中重复类型后总是偏向名单里的下一项。
    private void RefreshDistrictVisits(CityAgenda board)
    {
        // 独立随机序列，商人的出现和货品都不改变原有的资源、战斗及驻军抽签。
        var rng=new Rng(unchecked(settings.seed ^ Today*104729 ^ 0x36fb71));
        int count=board.Count(D.Visit);
        if(count==0 || count==1 && rng.Next(100)<DistrictOdds(Today,50,32))
        {
            var choices=VisitingSites.Where(kind=>!board.entries.Exists(e=>e.Visit?.site.kind==kind)).ToList();
            if(choices.Count>0)
            {
                var selected=WeightedVisit(choices,kind=>DistrictOdds(Today,11*OpeningVisitWeight(kind),100),rng);
                AddDistrictVisit(board,selected,rng);
            }
        }
        if(During(SeasonEvent.Trade) && (activities.ends-BuildingDay)%4==0)
            AddDistrictVisit(board,rng.Next(2)==0?S.BlackMarket:S.Blueprint,rng);
        if(During(SeasonEvent.Stars) && (activities.ends-BuildingDay)%3==0)
            AddDistrictVisit(board,S.Jeweler,rng);
    }

    private void PopulateTradeSample(CityAgenda board,Rng rng)
    {
        foreach(var kind in VisitingSites.Where(AdventureSite.IsMerchantKind))
        {
            AddDistrictVisit(board,kind,rng);
            var e=board.entries.Last();
            int index=board.entries.Count-1;
            e.column=6+index%3;
            e.row=2+index/3*2;
            var site=e.Visit.site;
            foreach(var offer in site.offers.Where(o=>o.payment!=null))
            {
                var stock=ItemRegistry.CreateInstance(offer.payment.id);
                stock.SetQuality(ItemQuality.Normal);
                inventory.Receive(stock.ToInventoryItem(3));
            }
            foreach(var category in site.wanted)
            {
                var recipe=EquipmentRegistry.Definitions.Where(d=>d.category==category).OrderBy(d=>d.rank).First();
                inventory.Receive(recipe.CreateInstance().ToInventoryItem());
            }
        }
        ResetResponsePoints();
    }

    private void PopulateLordSample(CityAgenda board,Rng rng)
    {
        var home=board.city;
        var offers=missionManager.GetAvailable(home);
        offers.RemoveAll(m=>m.IsDistrict);
        SwearOath(home);
        foreach(var recipe in EquipmentRegistry.Definitions.Where(d=>d.rank==1))
            inventory.Blueprints.Grant(recipe.id);
        var guard=CityGuard(home);
        GameUnit Company()
        {
            var u=UnitRegistry.CreateInstance("human_battle_angel");
            u.formationCount=u.maxFormationCount;
            return u;
        }
        playerTeams.Base.Characters.Add(CharacterRegistry.CreateRandomProfessionInstance(UnitRace.Human,2,rng));
        playerTeams.Base.Units.AddUnit(Company());
        playerTeams.Base.Units.AddUnit(Company());
        // 两个真实作战目标，分别挂接征召与普通战役，便于同回合验证并行派遣。
        foreach(var kind in new[]{D.Patrol,D.Camp})
        {
            var e=NewDistrictIncident(kind,rng.Next(),1,6);
            e.name=kind==D.Patrol?"支援 · 巡逻队":"支援 · 野怪营地";
            e.guards=BuildDistrictGuards(e,home,rng);
            board.Add(e,rng);
            e.column=7;
            e.row=kind==D.Patrol?3:6;
            var troop=Company();
            if(!guard.TryAddUnit(troop))
                troop=guard.Members.First(u=>ReadyUnit(u) && !board.orders.Any(o=>o.units.Contains(u)));
            var plan=new DistrictOrder{goal=e,lord=home.ownerFactionId,units={troop}};
            plan.Schedule(Today);
            board.orders.Add(plan);
            if(kind==D.Patrol)
            {
                var call=CreateLordOrder(board,LordKind.战役支援,1,1,rng);
                offers.Add(call);
                IssueSummons(call);
            }
        }
        foreach(LordKind kind in Enum.GetValues(typeof(LordKind)))
        {
            var m=CreateLordOrder(board,kind,1,1,rng);
            if(m==null)continue;
            offers.Add(m);
            foreach(var n in m.commission.needs)
            {
                if(n.goal==LordGoal.物资)
                    inventory.Receive(ItemRegistry.CreateInstance(n.id).ToInventoryItem(n.amount));
                if(n.goal!=LordGoal.装备)continue;
                for(int i=0;i<n.amount;i++)
                {
                    var item=(n.AnyGear ? EquipmentRegistry.Definitions.First(d=>d.rank==n.rank) : EquipmentRegistry.Find(n.id)).CreateInstance();
                    item.SetQuality(EquipmentQuality.Fine);
                    inventory.Receive(item.ToInventoryItem());
                }
            }
        }
    }

    // 只在测试剧本开局调用，之后仍按正常回合更新、交易、交战和过期。
    private void PopulateDistrictShowcase()
    {
        var home=playerTeams.BaseCity;
        var board=districtEvents.At(home);
        board.entries.Clear();
        board.orders.Clear();
        var rng=new Rng(317021);
        ledger.openingGold=gold=100000;
        if(TradeSample){PopulateTradeSample(board,rng);return;}
        if(LordSample){PopulateLordSample(board,rng);return;}
        foreach(var site in VisitingSites) AddDistrictVisit(board,site,rng);
        for(int i=0;i<DungeonThemes.Count;i++)
        {
            var dungeon=NewDistrictIncident(D.Dungeon,rng.Next(),1,3);
            dungeon.theme=(DungeonTheme)i;
            dungeon.floors=3+i%5;
            dungeon.name=DungeonThemes.Name(dungeon.theme);
            board.Add(dungeon,rng);
        }

        void Deposit(int type,bool guarded,LocationEventKind discovery=LocationEventKind.None)
        {
            var def=GatheringLocationSystem.Definitions.First(d=>d.rank==1 && (int)d.resourceType==type);
            var richness=discovery==LocationEventKind.None ? (GatheringRichness)(type%4) : GatheringRichness.Treasure;
            var state=GatheringLocationSystem.CreateState(def,richness,rng);
            var e=NewDistrictIncident(D.Resource,rng.Next(),def.EncounterRank,6);
            e.resource=new WorldLocation{type=WorldLocationType.Gathering,gathering=state,name=def.displayName};
            e.name=def.displayName;
            e.guarded=guarded;
            if(guarded) e.guards=BuildDistrictGuards(e,home,rng);
            if(discovery!=LocationEventKind.None)
            {
                e.owner=Claim.Player;
                state.miningProgress=discovery==LocationEventKind.Attack ? .39f:discovery==LocationEventKind.Seam ? .69f:.95f;
                state.remainingReserve=Math.Max(1,Mathf.RoundToInt(state.maxReserve*(1-state.miningProgress)));
                // 用真实发现判定生成样本，保留对应的守军、额外储量和宝箱内容。
                for(int i=0;i<256 && e.Pending!=discovery;i++)
                {
                    e.resource.events=new LocationEventState(e.seed+i,state,e.rank);
                    e.resource.events.Check(state);
                }
            }
            board.Add(e,rng);
        }
        for(int i=0;i<8;i++) Deposit(i,i==3 || i==6);
        Deposit(0,false,LocationEventKind.Attack);
        Deposit(1,false,LocationEventKind.Seam);
        Deposit(4,false,LocationEventKind.Cache);
        AddRoamer(board,D.Beast,1,false,rng);
        AddRoamer(board,D.Patrol,1,false,rng);
        AddRoamer(board,D.Patrol,2,true,rng);
        AddRoamer(board,D.Camp,1,false,rng);
        AddRoamer(board,D.Camp,2,true,rng);
        var invader=NewDistrictIncident(D.Patrol,rng.Next(),2,5);
        invader.name="深渊入侵 · 裂隙卫队";
        invader.elite=true;
        invader.guards=BuildDistrictGuards(invader,home,rng);
        board.Add(invader,rng);

        var guard=CityGuard(home);
        var target=ProceduralWorldGenerator.AdjacentDistricts(world,home)
            .Select(i=>world.regionCities[i]).First(t=>t.ownerFactionId!=home.ownerFactionId);
        guard.faction.SetRelation(target.ownerFactionId,FactionRelation.Enemy);
        CityGuard(target).faction.SetRelation(home.ownerFactionId,FactionRelation.Enemy);
        var war=NewDistrictIncident(D.War,rng.Next(),1,4);
        war.targetCity=target;
        war.name="进攻"+target.name;
        board.Add(war,rng);

        // 预留三条横向通道，展示一、二、三回合的不同准备时间。
        var plans=new[]{board.entries.First(e=>e.Node!=null && !e.guarded),board.entries.First(e=>e.kind==D.Camp),war};
        for(int i=0;i<plans.Length;i++)
        {
            var e=plans[i];
            e.column=5;
            e.row=1+3*i;
            var troop=guard.Members.FirstOrDefault(u=>ReadyUnit(u) && !ReservedForCity(u) && !missionManager.HasOrder(u));
            if(troop==null)
            {
                troop=UnitRegistry.CreateInstance("human_militia");
                troop.formationCount=troop.maxFormationCount;
                if(!guard.TryAddUnit(troop)) continue;
            }
            var order=new DistrictOrder{goal=e,lord=home.ownerFactionId,units={troop}};
            order.Schedule(Today);
            board.orders.Add(order);
        }
        // 从上至下分区放置商人、地下城、采集和战斗样本，避开右上角行动点及箭头目标。
        var positions=new[]{ "68","6789","6789","568","6789","5678","678","679","68","579" }
            .SelectMany((columns,y)=>columns.Select(c=>new Vector2Int(c-'0',y))).ToList();
        var samples=board.entries.Where(e=>!plans.Contains(e)).ToList();
        if(samples.Count>positions.Count)
            for(int y=0;y<EventGridSize;y++)
            for(int x=5;x<EventGridSize;x++)
            {
                var tile=new Vector2Int(x,y);
                if(!positions.Contains(tile) && !plans.Any(p=>p.column==x && p.row==y)) positions.Add(tile);
            }
        for(int i=0;i<samples.Count;i++)
        {
            samples[i].column=positions[i].x;
            samples[i].row=positions[i].y;
        }
        foreach(var e in board.entries)
            if(e.Node!=null) e.resource.tile=new Vector2Int(e.column,e.row);
    }
}
