// 放入独立 Unity 验证工程 Assets（与脚本同程序集，含 Resources/UI 下的行会图集），-executeMethod GuildChecks.Run
using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

public static class GuildChecks
{
    static int checks;
    static void Check(bool b,string text)
    {
        if (!b) throw new Exception("GUILD "+text);
        checks++;
    }
    public static void Run()
    {
        var city=new WorldLocation{type=WorldLocationType.City,name="东城",tile=new Vector2Int(1,0)};
        var other=new WorldLocation{type=WorldLocationType.City,name="西城",tile=new Vector2Int(2,0)};
        var cities=new List<WorldLocation>{city,other};
        var world=new GeneratedWorld{width=3,height=1,terrain=new TerrainType[3],regionOwner=new[]{0,0,1},regionCities=cities,locations=cities};
        FactionRegistry.SetupWorldFactions(world,new System.Random(4));
        var league=new GuildLeague(47);
        var bag=new InventorySystem(2,false);
        bag.SetWarehouse();
        league.Tick(0,bag,cities);
        Check(league.offices.Count==9,"factions");
        var f=league.offices[8];
        var civic=league.Create(Guild.Explorer,2,1);
        f.board.Add(civic);
        league.Accept(f,civic);
        league.Record(GuildGoal.Camps,civic.target);
        league.Submit(f,civic,bag);
        Check(f.lord.PlayerReputation==civic.fame && f.credit==120,"lord board standing");
        var mine=league.offices[0];
        var forest=league.offices[1];
        var forge=league.offices[2];
        Check(league.Capacity==1 && league.offices.Sum(g=>g.board.Count)==3 &&
            league.offices.All(g=>g.board.Count<=1 && g.Slots==4),"three offers for all guilds combined");
        for(int p=0;p<20;p++) Check(Enumerable.Range(0,8).Count(k=>GuildSupply.Offers((Guild)k,(GuildProduct)p))==4,"supply");
        var plots=new HashSet<string>();
        void CheckStory(GuildOffice office,GuildOrder t)
        {
            string story=GuildStories.Tell(office,t);
            int length=story.Count(c=>!char.IsWhiteSpace(c));
            Check(length>=200 && length<=300,"story "+t.title+" length "+length);
            plots.Add(t.title);
            if(t.Gear) Check(story.Contains(EquipmentRegistry.Find(t.spec.recipes[0]).displayName),"named item");
        }
        for(int k=0;k<8;k++)
        for(int n=0;n<10;n++)
        {
            var t=league.Create((Guild)k,n,7);
            Check(t.target>0 && t.text.Length>0 && t.grade>=n/2,"catalog");
            CheckStory(league.offices[k],t);
        }
        var sampling=new GuildLeague(772);
        for(int k=0;k<8;k++)
        {
            var issuer=new GuildOffice{kind=(Guild)k,boardTier=7,reputation=500};
            for(int i=0;i<60;i++)
            {
                issuer.board.Clear();
                issuer.issued=0;
                sampling.Fill(issuer,sampling.BoardSize);
                foreach(var t in issuer.board) CheckStory(issuer,t);
            }
        }
        Check(plots.Count==88,"all guild story variants");
        foreach(MissionType type in Enum.GetValues(typeof(MissionType)))
        {
            var m=new MissionInstance{type=type,publisher=city,targetName="样品",title="兴建农场"};
            string description=MissionStories.Tell(m);
            Check(description.Length>=32 && description.Length<=130 && !description.Contains("留下一封委托信"),"mission "+type);
        }
        Check(MissionStories.Tell(new MissionInstance{recipeId=EquipmentRegistry.HunterBowId},true).Contains("猎弓"),"tutorial bow");
        Check(MissionStories.Tell(new MissionInstance{recipeId="iron_sword_001"},true).Contains("铁剑"),"tutorial sword");
        Check(MissionStories.Tell(new MissionInstance{type=MissionType.Construction,project=new CityProject{level=2}}).Contains("扩建"),"upgrade story");
        for(int i=0;i<5;i++)
        {
            var t=league.Create(Guild.Forge,i*2,7);
            forge.board.Add(t);
            league.Accept(forge,t);
            Check(t.end==GuildOffice.Deadlines[i],"期限");
            forge.board.Remove(t);
        }
        var order=league.Create(Guild.Forge,1,1);
        forge.board.Add(order);
        var gear=EquipmentRegistry.Definitions.First(d=>d.id==order.spec.recipes[0]).CreateInstance();
        var job=new BlacksmithJob{blueprintId=gear.definitionId,equipment=gear,doubleOutput=true};
        league.Workshop(job);
        Check(order.done==0,"no retroactivity");
        league.Accept(forge,order);
        var wrong=EquipmentRegistry.Definitions.First(d=>d.rank==1 && d.id!=gear.definitionId).CreateInstance();
        league.Workshop(new BlacksmithJob{blueprintId=wrong.definitionId,equipment=wrong});
        Check(order.done==0,"wrong blueprint");
        for(int i=0;i<3;i++) league.Workshop(job);
        Check(order.Ready(bag),"forge");
        league.Submit(forge,order,bag);
        league.Submit(forge,order,bag);
        Check(forge.credit==60 && mine.credit==0,"payout");
        var hand=league.Create(Guild.Mine,1,1);
        mine.board.Add(hand);
        league.Accept(mine,hand);
        var mineral=CitySupply.Pick(ItemType.Mineral,1,league.rng);
        var crystal=CitySupply.Pick(ItemType.MagicStone,1,league.rng);
        bag.Receive(mineral.ToInventoryItem(40));
        league.Submit(mine,hand,bag);
        Check(bag.GetQuantity(mineral.definitionId)==40 && mine.credit==0,"incomplete");
        bag.Receive(crystal.ToInventoryItem(30));
        league.Submit(mine,hand,bag);
        Check(bag.GetQuantity(mineral.definitionId)==10 && mine.credit==60,"delivery");
        mine.reputation=500;
        mine.Promote(bag);
        mine.Promote(bag);
        Check(bag.GetQuantity(mine.Seal)==6 && !forest.Reroll(bag,league.rng),"bound");
        Check(mine.BuySeal(bag),"buy seal");
        var old=mine.lots[0];
        Check(mine.Reroll(bag,league.rng) && !mine.lots.Contains(old) && bag.GetQuantity(mine.Seal)==6,"refresh");
        mine.credit=99999;
        Check(!mine.BuySeal(bag),"limit");
        old=mine.lots[0];
        mine.Exchange(old,0,bag,null,league.rng);
        mine.Exchange(old,0,bag,null,league.rng);
        Check(mine.credit==99999-old.price,"single stock");
        var retained=league.Create(Guild.Forest,0,1);
        forest.board.Add(retained);
        league.Accept(forest,retained);
        league.Tick(5,bag,cities);
        Check(forest.board.Contains(retained) && mine.lots[0]==old,"rotation");
        league.Tick(7,bag,cities);
        Check(!mine.boughtSeal && !mine.lots.Contains(old),"natural");
        var bytes=new MemoryStream();
        new WorldArchive(new BinaryWriter(bytes)).Transfer(typeof(GuildLeague),league);
        bytes.Position=0;
        var copy=(GuildLeague)new WorldArchive(new BinaryReader(bytes)).Transfer(typeof(GuildLeague));
        Check(copy.offices[0].credit==mine.credit && copy.offices[1].board.Any(t=>t.accepted) &&
            copy.offices[0].lots[0].Label==mine.lots[0].Label && copy.rng.Next()==league.rng.Next(),"archive");
        league.Tick(18,bag,cities);
        Check(!forest.board.Contains(retained),"expiry");
        SessionCheck(world);
        MoreCases(league,bag);
        var lord=league.offices[7];
        lord.lord.defeated=true;
        league.Tick(19,bag,cities);
        Check(lord.Visible(48) && !lord.Visible(49) && lord.branches.Count==0,"elimination");
        Sample(league,bag);
        Contracts(cities);
        ExchangeScenario();
        Debug.Log("GUILD PASS "+checks);
    }

    static void SessionCheck(GeneratedWorld world)
    {
        var root=new GameObject("Guild archive checks");
        root.SetActive(false);
        var game=root.AddComponent<GamePlaceholder>();
        const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        void Set(string name,object value)=>typeof(GamePlaceholder).GetField(name,flags).SetValue(game,value);
        object Call(string name,params object[] values)=>typeof(GamePlaceholder).GetMethod(name,flags).Invoke(game,values);
        var teams=new PlayerTeamSystem(Vector2Int.zero,Vector2.zero,new CharacterPartySystem(),new PartySystem());
        var home=world.regionCities[0];
        teams.SetBaseCity(home,Vector2.zero);
        var bag=new InventorySystem(2,false);
        bag.SetWarehouse();
        teams.Base.Bag=bag;
        Set("world",world);
        Set("playerTeams",teams);
        Set("activeTeam",teams.FirstTeam);
        Set("inventory",bag);
        // 跨城车队与野外追猎仅在旧版大地图启用。
        Set("settings",new WorldGenerationSettings{terrainVersion=2});
        Set("blacksmithWorkshop",new BlacksmithWorkshopSystem(false,teams.TechnologyTree));
        Call("BindWorkshopEvents");
        Call("OpenGuildHall");
        var league=(GuildLeague)typeof(GamePlaceholder).GetField("guilds",flags).GetValue(game);
        var f=FactionRegistry.Find(home.ownerFactionId);
        var lord=league.Lord(f);
        int before=f.PlayerReputation;
        Call("GrantMissionReward",new MissionReward{reputation=13,gold=10},
            new MissionInstance{publisher=home,rank=1,requestedQuantity=2,submittedQuantity=1});
        Check(f.PlayerReputation==before+13 && lord.credit==30,"partial lord payout");
        var g=league.offices[0];
        Set("office",g);
        Set("gold",100000);
        Check(league.offices.All(o=>o.branches.Count==0),"no branch stock");
        g.credit=100000;
        var lot=g.lots[0];
        g.Exchange(lot,league.day,bag,null,league.rng);
        g.Exchange(lot,league.day,bag,null,league.rng);
        Check(lot.sold && g.credit==100000-lot.price &&
            (int)typeof(GamePlaceholder).GetField("gold",flags).GetValue(game)==100000,"contribution only, once");
        world.terrain=Enumerable.Repeat(TerrainType.Plains,3).ToArray();
        var archiveTask=league.Create(Guild.Mine,0,1);
        g.board.Add(archiveTask);
        league.Accept(g,archiveTask);
        using var stream=new MemoryStream();
        GamePlaceholder.Session.Write(new BinaryWriter(stream),game);
        stream.Position=0;
        var session=new GamePlaceholder.Session(new BinaryReader(stream));
        var values=(Dictionary<string,object>)typeof(GamePlaceholder.Session).GetField("values",flags).GetValue(session);
        var loaded=(GuildLeague)values["guilds"];
        Check(stream.Position==stream.Length && loaded.Active==1 && loaded.offices[7].credit==30 &&
            loaded.offices[0].lots[0].sold && loaded.offices[0].credit==g.credit,"session archive");
        // 旧档在行会区段之前结束，使用相同的世界和物品数据。
        byte[] bytes=stream.ToArray();
        var tag=System.Text.Encoding.UTF8.GetBytes("\u0006guilds");
        int pos=Array.FindLastIndex(bytes,x=>x==tag[0]);
        while(pos>=0 && !bytes.Skip(pos).Take(tag.Length).SequenceEqual(tag)) pos=Array.LastIndexOf(bytes,tag[0],pos-1);
        Check(pos>0,"extension");
        var legacy=new GamePlaceholder.Session(new BinaryReader(new MemoryStream(bytes,0,pos)));
        Check(((Dictionary<string,object>)typeof(GamePlaceholder.Session).GetField("values",flags).GetValue(legacy))["guilds"]==null,"legacy");
        if(File.Exists("guild-old.bin"))
        {
            using var old=new BinaryReader(File.OpenRead("guild-old.bin"));
            var prior=(Dictionary<string,object>)typeof(GamePlaceholder.Session).GetField("values",flags)
                .GetValue(new GamePlaceholder.Session(old));
            var previous=(GuildLeague)prior["guilds"];
            previous.Restore();
            var tree=((PlayerTeamSystem)prior["playerTeams"]).TechnologyTree;
            tree.UpgradeGuildCapacity();
            Check(previous.Active==1 && previous.offices.All(o=>o.board.All(t=>t.spec!=null)) &&
                tree[Technology.GuildContracts]==1 && tree[Technology.GuildBoard]==3,"previous guild archive");
        }
        league.Remove(g,archiveTask);
        var hunt=league.Create(Guild.Lord,8,7);
        lord.board.Add(hunt);
        league.Accept(lord,hunt);
        Check(!hunt.accepted && league.Active==0,"no reachable land");
        world.width=10;
        world.terrain=Enumerable.Repeat(TerrainType.Plains,10).ToArray();
        world.regionOwner=new int[10];
        var forces=(List<MapWarband>)typeof(GamePlaceholder).GetField("mapWarbands",flags).GetValue(game);
        league.Accept(lord,hunt);
        Check(hunt.accepted && forces.Contains(hunt.spec.enemy) && hunt.spec.enemy.CanFight &&
            hunt.spec.enemy.Characters.Count>0 && !hunt.spec.enemy.Mobile && hunt.spec.enemy.faction.IsEnemy(FactionRegistry.PlayerFactionId)
            && !f.IsEnemy(hunt.spec.enemy.faction.id),"player-only army");
        using var active=new MemoryStream();
        GamePlaceholder.Session.Write(new BinaryWriter(active),game);
        active.Position=0;
        var restored=(Dictionary<string,object>)typeof(GamePlaceholder.Session).GetField("values",flags)
            .GetValue(new GamePlaceholder.Session(new BinaryReader(active)));
        var saved=(GuildLeague)restored["guilds"];
        var source=((List<MapWarband>)restored["mapWarbands"]).Single();
        var order=saved.offices[7].board.Single(t=>t.accepted);
        saved.DefeatTarget(hunt.spec.enemy);
        saved.Record(order.goal,50);
        Check(!order.Completed && saved.Assigned(source),"only matching target");
        saved.DefeatTarget(source);
        Check(order.Completed && order.spec.enemy==null,"saved target");
        league.Remove(lord,hunt);
        Check(forces.Count==0,"abandon target");
        var dragon=league.Create(Guild.Knight,9,7);
        var knight=league.offices[(int)Guild.Knight];
        knight.board.Add(dragon);
        league.Accept(knight,dragon);
        Check(dragon.accepted && forces.Single().Members.Any(u=>u.id=="elf_moon_dragon"),"moon dragon");
        league.Tick(dragon.end,bag,world.regionCities);
        Check(!knight.board.Contains(dragon) && forces.Count==0,"target expiry");
        var raid=league.Create(Guild.Lord,3,1);
        lord.board.Add(raid);
        league.Accept(lord,raid);
        var foe=raid.spec.enemy;
        Check(foe!=null && forces.Remove(foe),"raiders engaged");
        using var left=new GameWarband("player","player");
        foreach (var template in UnitRegistry.Units.Where(u=>u.rank==7).Take(5))
            left.AddUnit(template.Copy(),template.maxFormationCount,template.maxFormationCount);
        using var right=(GameWarband)Call("BuildMapWarbandBattle",foe);
        using var encounter=new BattleEncounter(left,right,new BattleRules(),555,foe.tile,sourceWarband:foe);
        for(int i=0;i<500 && !encounter.finished;i++) encounter.StepOnce();
        Check(encounter.resultStatus==BattleStatus.LeftVictory,"real victory");
        league.Win(encounter,1);
        Check(raid.Completed && raid.spec.enemy==null,"encounter payout eligibility");
        league.Close(f,league.day);
        league.Tick(league.day+100,bag,world.regionCities);
        Check(lord.Visible(league.day) && !lord.CanExchange(league.day),"late claim after elimination");
        league.Submit(lord,raid,bag);
        Check(!lord.Visible(league.day),"close after late claim");
        UnityEngine.Object.DestroyImmediate(root);
    }

    static void MoreCases(GuildLeague league, InventorySystem bag)
    {
        var g=league.offices[2];
        g.reputation=500;
        g.credit=99999;
        g.Supply(bag,league.rng);
        var plan=g.lots[7];
        var id=BlueprintOffer.Find(plan.goods[0].item.definitionId).id;
        Check(!bag.Blueprints.IsUnlocked(id),"new paper");
        g.Exchange(plan,league.day,bag,null,league.rng);
        Check(bag.Blueprints.IsUnlocked(id),"paper grant");
        var a=league.offices[6];
        a.reputation=500;
        a.credit=9999;
        a.Supply(bag,league.rng);
        var chest=a.lots[11];
        a.Exchange(chest,league.day,bag,null,league.rng);
        Check(bag.GetItems().Any(x=>x.item?.definitionId==chest.goods[0].item.definitionId && x.key==null),"keyless chest");
        var mage=league.offices[4];
        var t=league.Create(Guild.Magic,1,1);
        mage.board.Add(t);
        league.Accept(mage,t);
        var e=EquipmentRegistry.Definitions.First().CreateInstance();
        var rune=RuneRegistry.Definitions.First().CreateInstance();
        e.socketedRunes.Add(rune.Copy());
        league.Workshop(new BlacksmithJob{function=BlacksmithFunction.Enchanting,processingOption=EquipmentProcessingOption.Enchant,
            runes=new(){rune},equipment=e});
        Check(t.done==1,"copied rune");
        Check(league.offices.All(o=>o.branches.Count==0),"retired trade branches");
        g.branches.Add(new GuildBranch());
        league.Restore();
        Check(g.branches.Count==0 && g.lots.Count==12,"old branch stock discarded, cabinet preserved");
    }
    static void ExchangeScenario()
    {
        var root=new GameObject("Guild exchange test");
        root.SetActive(false);
        try
        {
            var game=root.AddComponent<GamePlaceholder>();
            const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            object Read(string name)=>typeof(GamePlaceholder).GetField(name,flags).GetValue(game);
            void Call(string name,params object[] args)=>typeof(GamePlaceholder).GetMethod(name,flags).Invoke(game,args);
            Call("Awake");
            var league=(GuildLeague)Read("guilds");
            var bag=(InventorySystem)Read("inventory");
            league.forge=league.battle=league.gem=7;
            Call("OpenBaseBlacksmith");
            Call("OpenGuildHall");
            league.SeedExchangeTest(bag);
            Call("SelectOffice",league.offices[0],1);
            Check((bool)Read("guildHall") && (bool)Read("tradeHallOpen") && (int)Read("guildTab")==1,"exchange test entry");
            Check(league.offices.Count>=8 && league.offices.Sum(o=>o.board.Count)==3 && league.offices.All(o=>o.Level==3 && o.credit==1000000 &&
                bag.GetQuantity(o.Seal)==100 && o.lots.Count==12),"exchange test offices");
            foreach (string name in new[] { "GuildRewards", "GuildOfficers0", "GuildOfficers1",
                "GuildEnvoysHuman", "GuildEnvoysElf", "GuildEnvoysDwarf",
                "GuildShelves0", "GuildShelves1", "GuildShelves2", "GuildShelves3" })
            {
                var art=Resources.Load<Texture2D>("UI/"+name);
                Check(art!=null && art.width==1254 && art.height==1254,name);
            }
            foreach (var office in league.offices)
            {
                var task=office.board.FirstOrDefault() ?? league.Create(office.kind,0,1);
                Call("ReadOrder",office,task);
                Check((int)Read("guildTab")==0 && Read("selectedOrder")==task && Read("office")==office,"read order");
                Call("VisitGuildCounter",office);
                Check((int)Read("guildTab")==1 && Read("office")==office,"portrait opens cabinet");
                foreach(var lot in office.lots)
                    Check(PartySkin.QualityLight(lot.goods[0]).a>0 && lot.goods.Sum(x=>x.quantity)>0,"shelf content");
            }
            Call("BackOneLayer");
            var home=Read("cityInterfaceLocation");
            // 城内科技已迁入独立工具层。模拟科技打开后的层级，分别检查快捷入口和城内入口。
            var tool=typeof(GamePlaceholder).GetField("cityTool",flags);
            void ShowResearch()=>tool.SetValue(game,Enum.Parse(tool.FieldType,"Technology"));
            Check(!(bool)Read("tradeHallOpen") && (bool)Read("blacksmithInterfaceOpen"),"leave guild for shop");
            ShowResearch();
            Call("HandleEscape");
            Check(Read("cityTool").ToString()=="None" && (bool)Read("blacksmithInterfaceOpen") &&
                (bool)Read("shopFromShortcut") && Read("cityInterfaceLocation")==home,"escape to shortcut shop");
            Call("BackOneLayer");
            Check(!(bool)Read("cityInterfaceOpen"),"shortcut back to map");
            Call("OpenCityInterface",home);
            Call("VisitTownBuilding",1);
            Call("OpenGuildHall");
            Call("VisitGuildCounter",league.offices[1]);
            Call("BackOneLayer");
            ShowResearch();
            Call("BackOneLayer");
            Check(Read("cityTool").ToString()=="None" && (bool)Read("blacksmithInterfaceOpen") &&
                !(bool)Read("shopFromShortcut"),"return to town shop");
            Call("BackOneLayer");
            Check((bool)Read("cityInterfaceOpen") && !(bool)Read("blacksmithInterfaceOpen"),"town return");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }
    static void Contracts(List<WorldLocation> cities)
    {
        var bag=new InventorySystem(2,false);
        bag.SetWarehouse();
        var l=new GuildLeague(312);
        var tree=new GlobalTechnology();
        l.technology=t=>tree[t];
        l.Tick(0,bag,cities);
        Check(l.offices.Sum(o=>o.board.Count)==3 && l.Capacity==1,"new global board");
        l.visitorCount=()=>1;
        var posted=l.offices.First(o=>o.board.Count>0);
        l.Accept(posted,posted.board[0]);
        Check(!posted.board[0].accepted && l.Active==1,"visitor occupies shared slot");
        l.visitorCount=null;
        // 模拟旧档中每个组织各有三份委托，包含超过新手上限的两份已接任务。
        foreach(var org in l.offices)
        {
            org.board.Clear();
            org.issued=3;
            for(int i=0;i<3;i++) org.board.Add(l.Create(Guild.Mine,0,1));
        }
        var keep=l.offices.Take(2).Select(o=>o.board[0]).ToArray();
        foreach(var task in keep) { task.accepted=true; task.end=10; task.done=1; }
        l.TrimLegacyBoard();
        Check(l.Active==2 && l.offices.Sum(o=>o.board.Count)==5,"legacy offers trimmed with accepted intact");
        l.Tick(1,bag,cities);
        Check(l.offices.Sum(o=>o.board.Count)==5,"no refill between rotations");
        l.Tick(3,bag,cities);
        Check(l.Active==2 && keep.All(t=>l.offices.Any(o=>o.board.Contains(t)) && t.done==1) &&
            l.offices.Sum(o=>o.board.Count)==5,"rotation preserves legacy active progress");
        l=new GuildLeague(312){technology=t=>tree[t]};
        l.Tick(0,bag,cities);
        l.SeedExchangeTest(bag);
        foreach(var org in l.offices)
        {
            Check(org.credit==1000000 && org.Level==3 && bag.GetQuantity(org.Seal)==100,"test grants");
            Check(org.Reroll(bag,l.rng) && bag.GetQuantity(org.Seal)==99,"test seal");
            if(org.kind==Guild.Lord) Check(org.lots[1].product==GuildProduct.Plan,"refresh plan");
        }
        var g=l.offices[0];
        g.board.Clear();
        var tasks=Enumerable.Range(0,5).Select(i=>l.Create(Guild.Mine,0,1)).ToList();
        g.board.AddRange(tasks);
        foreach(var t in tasks) l.Accept(g,t);
        Check(l.Active==1 && tasks[0].accepted && !tasks[1].accepted && l.BoardSize==3,"shared cap");
        int gold=200000;
        foreach(var tech in new[]{Technology.GuildBoard,Technology.GuildContracts})
            while(tree.Research(tech,ref gold)) {}
        Check(l.Capacity==5 && l.BoardSize==5 && gold==53000,"guild research");
        foreach(var t in tasks) l.Accept(g,t);
        Check(l.Active==5,"same office");
        l.Record(GuildGoal.MineSites,key:"a");
        l.Record(GuildGoal.MineSites,key:"a");
        Check(tasks[0].done==1,"dedup tile");
        l.Record(GuildGoal.MineSites,key:"b");
        l.Tick(2,bag,cities);
        Check(tasks.All(t=>t.Completed) && g.board.Count==5,"two tiles");
        l.Tick(3,bag,cities);
        Check(l.offices.Sum(o=>o.board.Count)==10 && l.Active==5,"board plus accepted");
        l.Tick(55,bag,cities);
        foreach(var t in tasks) l.Submit(g,t,bag);
        Check(l.Active==0 && g.credit==1000300,"late payout");
        var gear=l.Create(Guild.Knight,0,1);
        gear.target=3;
        g.board.Add(gear);
        l.Accept(g,gear);
        var item=EquipmentRegistry.Definitions.First(d=>d.id==gear.spec.recipes.Single());
        var other=EquipmentRegistry.Definitions.First(d=>d.rank==gear.minRank && d.id!=item.id);
        void Add(EquipmentDefinition d,EquipmentQuality q)
        {
            var entry=d.CreateInstance();
            entry.quality=q;
            bag.Receive(entry.ToInventoryItem());
        }
        for(int i=0;i<gear.target;i++) Add(other,EquipmentQuality.Holy);
        Add(item,EquipmentQuality.Qualified);
        Check(gear.Progress(bag)==0,"quality and exact name");
        for(int i=0;i<gear.target;i++) Add(item,gear.spec.quality);
        Add(item,EquipmentQuality.Holy);
        var selection=gear.Take(bag);
        var first=selection.First().item;
        var batch=new Dictionary<InventoryItem,int>{{first,1}};
        first.equipment.isLocked=true;
        Check(!gear.HandOverGear(bag,batch) && bag.ContainsItem(first),"locked gear");
        bool Eligible(InventoryItem x) => gear.FitsGear(x.equipment) && x.equipment.quality<=gear.spec.quality;
        var auto=new Dictionary<InventoryItem,int>();
        GamePlaceholder.FillDelivery(bag,Eligible,3,auto);
        Check(auto.Count==2 && auto.Keys.All(x=>x.equipment.quality==gear.spec.quality),"batch ceiling and locks");
        first.equipment.isLocked=false;
        bag.EnableBlacksmithCounter(new GlobalTechnology());
        Check(gear.HandOverGear(bag,batch) && !bag.ContainsItem(first),"unlocked gear");
        Check(!gear.Completed && gear.Progress(bag)==1 && l.Active==1,"partial delivery");
        var rest=new Dictionary<InventoryItem,int>();
        GamePlaceholder.FillDelivery(bag,x=>gear.FitsGear(x.equipment),gear.target-gear.done,rest);
        Check(rest.Count==2 && rest.Keys.All(Eligible),"only missing amount, lower grades first");
        Check(gear.HandOverGear(bag,rest) && gear.Completed && gear.Ready(bag),"full delivery");
        l.Tick(gear.end+3,bag,cities);
        Check(gear.Completed && gear.Ready(bag),"delivery retained");
        l.Submit(g,gear,bag);
        Check(l.Active==0 && gear.done==3,"exact delivery");
        var battle=l.Create(Guild.Knight,1,7);
        g.board.Add(battle);
        l.Accept(g,battle);
        l.Record(battle.goal,rank:battle.minRank-1);
        l.Record(battle.goal,power:battle.spec.minPower-1);
        Check(battle.done==0,"battle gates");
        l.Record(battle.goal,rank:battle.minRank,power:battle.spec.minPower);
        Check(battle.done==1,"battle threshold");
        l.forge=7;
        l.day=449;
        Check(l.OrderQuality(g,7,9999)==EquipmentQuality.Legendary,"holy locked");
        l.day=450;
        Check(Enumerable.Range(0,10000).Count(i=>l.OrderQuality(g,7,i)==EquipmentQuality.Holy)==5 &&
            Enumerable.Range(0,10000).Count(i=>l.OrderQuality(g,7,i)==EquipmentQuality.Mythic)==25,"rare thresholds");
        foreach(var org in l.offices)
        {
            int orders=0;
            for(int i=0;i<120;i++)
            {
                org.boardTier=7;
                org.board.Clear();
                org.issued=0;
                l.Fill(org,l.BoardSize);
                Check(org.board.Count==5 && org.board.All(t=>!t.Gear || t.spec.recipes.Length==1),"five slots");
                orders+=org.board.Count(t=>t.Gear);
            }
            Check(orders>20 && GuildLeague.GearChance[(int)org.kind]>=10,"each guild delivers");
        }
    }
    static void Sample(GuildLeague league,InventorySystem bag)
    {
        int[,] totals=new int[8,20];

        for(int k=0;k<8;k++)
        {
            var g=league.offices[k];
            g.reputation=500;
            for(int rank=1;rank<=7;rank++)
            for(int round=0;round<15;round++)
            {
                g.supplyTier=rank;
                g.Supply(bag,league.rng);
                if (g.kind==Guild.Lord) Check(g.lots[1].product==GuildProduct.Plan,"lord plan");
                foreach(var lot in g.lots)
                {
                    Check(lot.price>0 && lot.goods.Count>0 && lot.goods.All(x=>x!=null && x.quantity>0),"lot "+lot.product);
                    if(lot.product==GuildProduct.Chest) Check(TreasureChest.IsChest(lot.goods[0].item?.definitionId),"chest");
                    if(lot.product is GuildProduct.Plan or GuildProduct.GemPlan)
                        Check(BlueprintOffer.Find(lot.goods[0].item.definitionId)!=null,"paper");
                    totals[k,(int)lot.product]++;

                }
                var gold=GuildSupply.Roll(g,0,bag,league.rng,true);
                Check(gold.price>0 && gold.product is not (GuildProduct.Chest or GuildProduct.Plan or GuildProduct.GemPlan),"gold");
            }
        }
        for(int p=0;p<20;p++)
        for (int i=1;i<=3;i++)
            Check(totals[(int)GuildSupply.Map[p,i],p]>0 && totals[(int)GuildSupply.Map[p,i],p]<totals[(int)GuildSupply.Map[p,0],p],"secondary "+p);
        for(int p=0;p<20;p++) Debug.Log("GUILD "+GuildSupply.Labels[p]+" "+string.Join(",",Enumerable.Range(0,4)
            .Select(i=>totals[(int)GuildSupply.Map[p,i],p])));
    }
}
