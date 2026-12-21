// 仅在隔离 Unity 工程中与游戏脚本一同编译，-executeMethod WorldChecks.Run
using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class WorldChecks
{
    internal static int checks;
    internal static void Check(bool ok,string message)
    {
        if (!ok) throw new Exception("WORLD "+message);
        checks++;
    }
    internal static InventoryItem Ore(int n,ItemQuality q=ItemQuality.Normal)
    {
        var item=ItemRegistry.CreateInstance("iron_ore_001");
        item.SetQuality(q);
        return item.ToInventoryItem(n);
    }
    internal static InventoryItem Sword(EquipmentQuality q=EquipmentQuality.Fine)
    {
        var sword=EquipmentRegistry.Find("iron_sword_001").CreateInstance();
        sword.SetQuality(q);
        return sword.ToInventoryItem();
    }

    public static void Run()
    {
        float elapsed=0;
        Check(!GamePlaceholder.SaveInterval(ref elapsed,299f) && GamePlaceholder.SaveInterval(ref elapsed,1.5f) &&
            elapsed==.5f && !GamePlaceholder.SaveInterval(ref elapsed,299f) &&
            GamePlaceholder.SaveInterval(ref elapsed,.5f),"autosave timer");
        var tree = new GlobalTechnology();
        var depot = new InventorySystem(1,false);
        depot.StorageLevel=t=>tree[t];
        depot.SetWarehouse();
        var field=InventorySystem.FieldBag();
        field.StorageLevel=depot.StorageLevel;
        depot.Receive(Ore(96));
        Check(!depot.CanStoreBatch(new[]{Ore(3),Ore(2)}) &&
            depot.CanStoreBatch(new[]{Ore(4),Ore(2,ItemQuality.Perfect)}),"batch safety");
        field.Receive(Ore(132));
        Check(!field.DepositAll(depot) && field.Used==1 && field.Pending.Count==1,"partial return");
        Check(depot.Used==1 && depot.GetItems()[0].quantity==100 && field.Pending[0].quantity==28,"one material stack");
        Check(!depot.AddItem(Ore(1)) && !depot.AddItemToEnd(Ore(1)),"no second stack");
        depot.Receive(Ore(102,ItemQuality.Perfect));
        Check(depot.Used==2 && depot.Pending.Single().quantity==2,"quality split");
        for(int i=2;i<100;i++) depot.Receive(Sword());
        Check(!depot.HasFreeSlot && depot.Used==100,"100 slots");
        field.Receive(Sword());
        Check(!field.DepositAll(depot) && field.Used==2,"full depot");
        int gold=1000000;
        for(int n=1;n<=10;n++)
        {
            foreach (var tech in new[]{Technology.MaterialStacks,Technology.WarehouseSlots})
            {
                int cost=tree.ResearchCost(tech);
                Check(n==1?cost==1000:n==10?cost==50000:cost>1000 && cost<50000,"cost");
                Check(tree.Research(tech,ref gold),"research");
            }
            depot.UpgradeStorage();
            Check(depot.StackLimit==100+50*n && depot.Capacity==100+50*n && field.StackLimit==depot.StackLimit,"new limits");
            field.DepositAll(depot);
        }
        Check(field.Used==0 && field.Pending.Count==0 && depot.Pending.Count==0 &&
            depot.GetQuantity("iron_ore_001")==330 && depot.Used==101,"conservation");
        Check(!tree.Research(Technology.MaterialStacks,ref gold) &&
            !tree.Research(Technology.WarehouseSlots,ref gold),"tech max");
        var old = new InventorySystem(3,false);
        var pages=(InventoryItem[][])typeof(InventorySystem).GetField("pages",
            System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(old);
        pages[0][0]=Ore(700);
        pages[1][1]=Ore(5);
        pages[2][4]=Sword();
        old.SetWarehouse();
        old.UpgradeStorage();
        Check(old.Used==2 && old.GetQuantity("iron_ore_001")==100 && old.Pending.Sum(x=>x.quantity)==605,"migration");

        var list=new InventorySystem(2,false);
        list.SetWarehouse();
        list.EnableBlacksmithCounter();
        var sales=new SalesPolicy{ceiling=8,reserve=1};
        list.Counter.ManualListing=sales.Manual;
        InventoryItem one=Sword(),two=Sword(EquipmentQuality.Excellent),rare=Sword(EquipmentQuality.Holy);
        list.Receive(one);list.Receive(two);list.Receive(rare);
        sales.Apply(list,e=>e==one.equipment);
        Check(list.Counter.ListedCount==1 && list.Counter.IsListed(two),"auto protect");
        sales.Apply(list,e=>true);
        Check(list.Counter.ListedCount==0,"new task withdraw");
        sales.rare=false;
        sales.Apply(list,e=>false);
        Check(list.Counter.ListedCount==2 && !list.Counter.IsListed(rare),"reserve");
        list.Counter.SetListed(one,false);
        sales.Apply(list,e=>false);
        Check(!list.Counter.IsListed(one),"manual override");

        var a=new WorldActivities();
        int last=0;
        var types=new HashSet<SeasonEvent>();
        for(int day=0;day<1100;day++)
        {
            if (a.Advance(day,55))
            {
                Check(day-last>=20 && day-last<=35,"event distance");
                last=day;
                types.Add(a.current);
                Check(a.ends-day==WorldActivities.Events[(int)a.current].days,"duration");
            }
            Check(!a.Advance(day,55),"same day");
        }
        Check(types.Count==10,"all events");
        const string key="Craft.TestScenario";
        bool had=PlayerPrefs.HasKey(key);
        int before=PlayerPrefs.GetInt(key);
        try
        {
            foreach (int scenario in new[]{WorldGenerationSettings.SaleTest,WorldGenerationSettings.AllItemsTest,WorldGenerationSettings.SiteTest})
            {
                PlayerPrefs.SetInt(key,scenario);
                var go=new GameObject("World checks");
                go.SetActive(false);
                var game=go.AddComponent<GamePlaceholder>();
                game.WorldTest(scenario);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
        finally
        {
            if(had)PlayerPrefs.SetInt(key,before); else PlayerPrefs.DeleteKey(key);
        }
        Debug.Log("WORLD PASS "+checks);
    }
}

public sealed partial class GamePlaceholder
{
    internal void WorldTest(int scenario)
    {
        Awake();
        if (scenario==WorldGenerationSettings.SaleTest)
            WorldChecks.Check(inventory.Used==252,"sale samples");
        if (scenario==WorldGenerationSettings.AllItemsTest)
            WorldChecks.Check(inventory.Used>900 && inventory.Pending.Count==0 &&
                inventory.Capacity==InventorySystem.SampleSlots,"catalog samples");
        if (scenario!=WorldGenerationSettings.SiteTest) return;
        UpdateGuilds();
        TickCalendar();
        WorldChecks.Check(activities.rng!=null && guilds.offices.Count>=7,"active calendar");
        foreach(SeasonEvent e in Enum.GetValues(typeof(SeasonEvent)))
        {
            if (e==SeasonEvent.None) continue;
            activities.day=BuildingDay-1;
            activities.next=e; activities.nextDay=BuildingDay;
            TickCalendar();
            WorldChecks.Check(activities.current==e,"event "+e);
            if (e==SeasonEvent.Trade)
                WorldChecks.Check(guilds.offices.SelectMany(g=>g.branches).Any(b=>b.stock.Count==6),"trade goods");
            if (e==SeasonEvent.Beasts || e==SeasonEvent.Invasion)
                WorldChecks.Check(activities.raiders.Count>0 && activities.raiders.All(r=>mapWarbands.Contains(r)),"world attackers");
        }
        WorldChecks.Check(activities.raiders.Count==0,"raiders expire");
        WorldChecks.Check(guilds.offices.First(o=>o.kind==Guild.Forge).board.Any(t=>t.title=="盛典献艺"),"festival");
        var gates=adventureSites.Where(l=>l.site.kind==SiteKind.Gate).ToArray();
        int pack=TeamBag.Used, pending=TeamBag.Pending.Count, cash=gold;
        CoolWonder("Gate");
        TravelThroughGate(gates[0]);
        TravelThroughGate(gates[1]);
        TravelThroughGate(gates[0]);
        WorldChecks.Check(activities.ReadyIn("Gate",BuildingDay)==0 && activeTeam.currentTile==gates[0].tile &&
            WonderPrize("Gate",TeamBag,7)=="" && TeamBag.Used==pack && TeamBag.Pending.Count==pending && cash==gold,
            "gate repeat free");
        foreach(var id in new[]{"Observatory","Abyss","Auction","Arena","Exchange","Anvil","Mirror","Furnace"})
        {
            CoolWonder(id);
            WorldChecks.Check(activities.ReadyIn(id,BuildingDay)==WonderDelay(id) && activities.ReadyIn(id,BuildingDay+90)==0,"cd "+id);
            WorldChecks.Check(WonderPrize(id,inventory,7).Contains("获得"),"prize "+id);
        }
        var site=adventureSites.First(l=>l.site.kind==SiteKind.Abyss).site;
        site.OpenAbyss(785);
        WorldChecks.Check(site.stages.Count==7 && site.Theme==DungeonTheme.Void && site.DungeonRank==7,"abyss");
        var left = new GameWarband("a","玩家");
        var right = new GameWarband("b","野兽");
        left.AddUnit(UnitRegistry.CreateInstance("human_militia"),8,8);
        right.AddUnit(UnitRegistry.CreateInstance("human_militia"),4,4);
        var fight = new BattleEncounter(left,right,CreateBattleRules(),41,Vector2Int.zero);
        for(int i=0;i<2000&&!fight.finished;i++) fight.StepOnce();
        WorldChecks.Check(fight.finished && fight.Report.player.participants==8 && fight.Report.opponent.participants==4 &&
            fight.Report.player.Losses+fight.Report.opponent.Losses>0 && fight.Report.totalRounds>0,"battle summary");
        var city=playerTeams.BaseCity ?? world.locations.First(l=>l.IsSettlement);
        playerTeams.SetBaseCity(city,TileCenter(city.tile));
        activeTeam.movePath?.Clear();
        activeTeam.Bag.Receive(WorldChecks.Sword());
        activeTeam.moveToTile=city.tile;
        activeTeam.stepToPos=TileCenter(city.tile);
        activeTeam.stepStartTime=Time.time-5;
        activeTeam.stepDurationSeconds=1;
        activeTeam.isMoving=true;
        AdvanceMovement(activeTeam);
        WorldChecks.Check(activeTeam.Bag.Used==0 && playerTeams.AtBase(activeTeam),"auto deposit");
        activeTeam.Bag.Receive(WorldChecks.Sword());
        AdvanceMovement(activeTeam);
        WorldChecks.Check(activeTeam.Bag.Used==1,"manual withdrawal");
        activities.lot=WorldChecks.Sword().equipment;
        activities.price=123;
        var rival=new GameWarband("c","对手");
        rival.AddUnit(UnitRegistry.CreateInstance("human_militia"),3,3);
        var duel=new BattleEncounter(left,rival,CreateBattleRules(),60,city.tile);
        activities.challenges.Add(duel,"Arena");
        battleEncounters.Add(duel);
        activeTeam.encounter=duel;
        using var stream=new MemoryStream();
        Session.Write(new BinaryWriter(stream),this);
        stream.Position=0;
        var saved=new Session(new BinaryReader(stream));
        WorldChecks.Check(stream.Position==stream.Length,"archive");
        var root=new GameObject("Archive");
        root.SetActive(false);
        var copy=root.AddComponent<GamePlaceholder>();
        saved.Apply(copy);
        WorldChecks.Check(copy.activities.current==SeasonEvent.Festival && copy.activities.cooldown.Count==8 &&
            BattleReportStore.Reports.Last().player.participants==8 && copy.inventory.Capacity==100,"restore");
        var live=copy.activeTeam.encounter;
        WorldChecks.Check(live!=null && copy.activities.challenges.ContainsKey(live) &&
            copy.activities.price==123 && copy.activities.lot!=null,"live challenges");
        for(int i=0;i<2000&&!live.finished;i++) live.StepOnce();
        copy.TickBattleEncounters();
        WorldChecks.Check(!copy.activities.challenges.ContainsKey(live) &&
            copy.activeTeam.encounter==null && live.finished,"resumed duel");
        copy.ArenaTests();
        UnityEngine.Object.DestroyImmediate(root);
    }

    private void ArenaTests()
    {
        var rng=new System.Random(3771);
        var samples=new long[ArenaSeries.Length];
        int[][] counts = { new[]{3,3,0,0}, new[]{1,5,0,0}, new[]{0,3,3,0}, new[]{0,0,6,0}, new[]{0,0,0,6} };
        for(int tier=1;tier<=7;tier++)
        for(int progress=1;progress<=29;progress+=4)
        for(int n=1;n<=5;n++)
        for(int i=0;i<3;i++)
        {
            var series=new ArenaSeries {size=1, tier=tier, wins=n-1, npcLevel=progress};
            var rival=series.Rival(0,rng);
            samples[n-1]+=rival.CombatPower;
            WorldChecks.Check((rival.rank-1)*10+rival.level==progress && rival.equipmentSlots.Count==6,"NPC hero level");
            var gear=rival.equipmentSlots.Select(s=>s.ActiveItem).ToArray();
            for (int q=0;q<4;q++)
                WorldChecks.Check(gear.Count(g=>(int)g.quality==(int)EquipmentQuality.Fine+q)==counts[n-1][q],"quality mix");
            WorldChecks.Check(gear.All(g=>g.rank==tier && g.magicValue==g.RuneMagicCost &&
                g.magicValue<=g.magicCapacity && g.socketedRunes.Count<=3 && g.SocketedGem.rank<=3 &&
                g.SocketedGem.rank==g.SocketLevel && new[] {g.SocketedGem.gemAttributes.quality,
                g.SocketedGem.gemAttributes.luster,g.SocketedGem.gemAttributes.pattern}
                .All(v=>v>=70+n*20 && v<=100+n*20)),"arena gear");
            WorldChecks.Check(gear.Sum(g=>g.SocketedGem.rank)==3*(n+1) &&
                gear.Sum(g=>g.socketedRunes.Count)==3*(n+1) &&
                gear.Select(g=>g.SocketedGem.definitionId).Distinct().Count()==6,"socket distribution");
            WorldChecks.Check(gear.Count(g=>g.DecorationStyle!=null)==(n<4?2:4),"arena set");
        }
        Debug.Log("Arena power sample "+string.Join(" / ",samples.Select(p=>p/168)));
        for(int n=1;n<5;n++) WorldChecks.Check(samples[n]>samples[n-1],"opponent growth");
        activeTeam.HeroCapacity=3;
        while(activeTeam.Characters.HeroCount<3)
            activeTeam.Characters.Add(CharacterRegistry.CreateRandomProfessionInstance(UnitRace.Human,1,rng));
        var heroes=activeTeam.Characters.Members.Where(h=>h.CanFight).Take(3).ToArray();
        int Boxes() => TeamBag.GetItems().Concat(TeamBag.Pending).Count(x=>x.key!=null);
        void Resolve(BattleEncounter battle,bool win)
        {
            // 只控制测试输赢，正常走战斗结束、战报、背包和赛事结算。
            var loser=win ? BattleTeam.Right : BattleTeam.Left;
            foreach(var actor in battle.Battle.Actors.Where(a=>a.team==loser))
            {
                actor.TakeDamage(999999,rng,out _);
                if (actor.IsAlive && actor.luckUsed) actor.TakeDamage(1,rng,out _);
            }
            for(int i=0;i<2000&&!battle.finished;i++) battle.StepOnce();
            TickBattleEncounters();
            WorldChecks.Check(battle.finished && (battle.resultStatus==BattleStatus.LeftVictory)==win,"arena result");
        }
        // 旧档只有参赛队伍、人数、奖励阶位和胜场。恢复时只补齐 NPC 等级。
        using (var legacy = new MemoryStream())
        {
            var writer = new BinaryWriter(legacy);
            writer.Write(1);
            writer.Write("ArenaSeries|entrant:PlayerTeam|size:System.Int32|tier:System.Int32|wins:System.Int32");
            writer.Write(0);
            writer.Write(2);
            writer.Write(5);
            writer.Write(1);
            legacy.Position=0;
            arena=(ArenaSeries)new WorldArchive(new BinaryReader(legacy)).Transfer(typeof(ArenaSeries));
            WorldChecks.Check(arena.npcLevel==0 && arena.size==2 && arena.tier==5 && arena.wins==1,"legacy arena");
        }
        var hostCity=world.regionCities[0];
        visitingBuilding=new CityBuilding{kind=CityBuildingKind.Arena,city=hostCity};
        int previousProsperity=hostCity.prosperity;
        var lead=heroes[0];
        int oldRank=lead.rank, oldLevel=lead.level;
        lead.rank=3;
        lead.level=9;
        hostCity.prosperity=1000;
        int localLimit=TavernRecruitmentSystem.ProgressLimit(playerTeams,1);
        WorldChecks.Check(CurrentArena().npcLevel==Math.Max(1,localLimit) && arena.wins==1,"host NPC recruitment");
        hostCity.prosperity=7000;
        WorldChecks.Check(CurrentArena().npcLevel==Math.Max(1,localLimit),"no level jump within series");
        arena=null;
        WorldChecks.Check(CurrentArena().npcLevel==Math.Max(1,TavernRecruitmentSystem.ProgressLimit(playerTeams,7)) &&
            arena.npcLevel>localLimit,"new series follows host");
        lead.rank=oldRank;
        lead.level=oldLevel;
        hostCity.prosperity=previousProsperity;
        visitingBuilding=null;
        activities.rng=new System.Random(21012);
        var formats=new HashSet<int>();
        for(int initial=1;initial<=3;initial++)
        {
            activities.cooldown.Remove("Arena");
            arena=new ArenaSeries{size=initial};
            int before=Boxes();
            for(int match=1;match<=5;match++)
            {
                int size=arena.size;
                if(match>1) formats.Add(size);
                var roster=heroes.Take(size).ToArray();
                WorldChecks.Check(BeginArenaMatch(roster.Take(size-1).ToArray())==null &&
                    CurrentArena().size==size && arena.wins==match-1,"short roster cannot reroll");
                var battle=BeginArenaMatch(roster);
                WorldChecks.Check(battle!=null && battle.IsArena && battle.LeftFormationCount==size &&
                    battle.RightFormationCount==size && BeginArenaMatch(roster)==null,"arena roster and lock");
                WorldChecks.Check(FinishArena(activeTeam,"test")=="当前无法结算。","no double claim during fight");
                Resolve(battle,true);
                WorldChecks.Check(roster.All(h=>h.CanFight && h.health==h.maxHealth),"victory reset");
                WorldChecks.Check(match==5 ? arena==null && activities.ReadyIn("Arena",BuildingDay)==45 && Boxes()==before+2 :
                    arena.wins==match && activities.ReadyIn("Arena",BuildingDay)==0 && Boxes()==before,"single final payout");
            }
        }
        WorldChecks.Check(formats.Count>1,"format changes between matches");
        for(int wins=0;wins<5;wins++)
        {
            activities.cooldown.Remove("Arena");
            arena=new ArenaSeries{size=3,tier=4,wins=wins,entrant=activeTeam};
            int count=Boxes();
            var loss=BeginArenaMatch(heroes);
            Resolve(loss,false);
            WorldChecks.Check(arena==null && activities.ReadyIn("Arena",BuildingDay)==45 &&
                heroes.All(h=>h.CanFight && h.health==h.maxHealth) && Boxes()==count+(wins==0?0:1),"loss payout and reset");
            if(wins==0) continue;
            var won=TeamBag.GetItems().Concat(TeamBag.Pending).Last(x=>x.key!=null);
            WorldChecks.Check(won.item.rank==4 && TreasureChest.SizeLabel(won.item.definitionId)==
                new[]{"小型","中型","大型","超大型"}[wins-1],"only previous tier on defeat");
            activities.cooldown.Remove("Arena");
            arena=new ArenaSeries{size=3,tier=4,wins=wins,entrant=activeTeam};
            WorldChecks.Check(BeginArenaMatch(heroes.Take(2).ToList())==null &&
                FinishArena(activeTeam,"提前领奖").Contains("获得") && Boxes()==count+2 &&
                FinishArena(activeTeam,"重复").Contains("无法") && Boxes()==count+2,"cash out once short handed");
        }

        // 抽到三人赛制后暂离，读档不能换赛制或重置连胜。
        activities.cooldown.Remove("Arena");
        arena=new ArenaSeries{size=3,tier=5,wins=2,entrant=activeTeam,npcLevel=17};
        GamePlaceholder RoundTrip(GamePlaceholder game)
        {
            using var data=new MemoryStream();
            Session.Write(new BinaryWriter(data),game);
            data.Position=0;
            var state=new Session(new BinaryReader(data));
            var host=new GameObject("Arena save");
            host.SetActive(false);
            var loaded=host.AddComponent<GamePlaceholder>();
            state.Apply(loaded);
            return loaded;
        }
        var paused=RoundTrip(this);
        WorldChecks.Check(paused.CurrentArena().size==3 && paused.arena.wins==2 &&
            paused.arena.entrant==paused.activeTeam && paused.arena.tier==5 && paused.arena.npcLevel==17,"arena resume between matches");
        var team=paused.activeTeam.Characters.Members.Where(h=>h.CanFight).Take(3).ToArray();
        WorldChecks.Check(paused.BeginArenaMatch(team)!=null,"resume third match");
        var running=RoundTrip(paused);
        var live=running.activeTeam.encounter;
        WorldChecks.Check(live.IsArena && running.activities.challenges.ContainsKey(live) &&
            live.RightWarband.CombatFormations.All(f=>f.character.rank==2 && f.character.level==7 &&
                f.character.equipmentSlots.All(s=>s.ActiveItem.SocketedGem.rank==2)),
            "arena loadouts saved in combat");
        for(int i=0;i<3000&&!live.finished;i++) live.StepOnce();
        running.TickBattleEncounters();
        WorldChecks.Check(live.finished && running.activeTeam.encounter==null &&
            (live.resultStatus==BattleStatus.LeftVictory ? running.arena.wins==3 : running.arena==null),"arena resumed battle");
        UnityEngine.Object.DestroyImmediate(paused.gameObject);
        UnityEngine.Object.DestroyImmediate(running.gameObject);
    }
}
