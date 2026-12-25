// 在隔离 Unity 工程中把本文件与 Assets/Scripts 一起编译，用 -executeMethod TurnChecks.Run 验证。
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using K = CityBuildingKind;

public static class TurnChecks
{
    public static void Run()
    {
        var root=new GameObject("Turn checks");
        root.SetActive(false);
        var keys=new[]{"Craft.TestScenario","Craft.Tutorial","Craft.World.Size","Craft.World.Seed","Craft.FastMode","Craft.World.TerrainVersion","Craft.World.Settlements"};
        var prefs=keys.ToDictionary(k=>k,k=>PlayerPrefs.HasKey(k)?PlayerPrefs.GetInt(k):(int?)null);
        try
        {
            int[] values={15,1,0,12345,1,3,12}; // 旧版残留的测试编号不能再切换开局。
            for(int i=0;i<keys.Length;i++) PlayerPrefs.SetInt(keys[i],values[i]);
            root.AddComponent<GamePlaceholder>().TestVisitorBlessing();
            root.AddComponent<GamePlaceholder>().TestPolish();
            root.AddComponent<GamePlaceholder>().TestVisitors();
            root.AddComponent<GamePlaceholder>().TestDistricts();
            root.AddComponent<GamePlaceholder>().TestFacilities();
            root.AddComponent<GamePlaceholder>().TestDispatchDates();
            root.AddComponent<GamePlaceholder>().TestDistrictResponses();
            root.AddComponent<GamePlaceholder>().TestTurnIntegration();
            root.AddComponent<GamePlaceholder>().TestTurns();
        }
        finally
        {
            foreach (var p in prefs)
                if (p.Value.HasValue) PlayerPrefs.SetInt(p.Key,p.Value.Value); else PlayerPrefs.DeleteKey(p.Key);
            UnityEngine.Object.DestroyImmediate(root);
        }
    }
}

public sealed partial class GamePlaceholder
{
    private GamePlaceholder TurnRoundtrip()
    {
        using var stream=new MemoryStream();
        Session.Write(new BinaryWriter(stream),this);
        stream.Position=0;
        var copy=gameObject.AddComponent<GamePlaceholder>();
        new Session(new BinaryReader(stream)).Apply(copy);
        return copy;
    }

    internal void TestVisitorBlessing()
    {
        void Check(bool ok,string label) { if(!ok) throw new Exception("Abundance failed: "+label); }
        CreateWorld();
        const BlessingKind kind=BlessingKind.Abundance;
        var b=craftBlessing;
        Check(b.CapacityFor(kind)==100 && CraftBlessing.VisitorCharge(1000)==10 &&
            CraftBlessing.VisitorCharge(4000)==20 && CraftBlessing.VisitorCharge(10000)==30,"charge curve");
        b.AddCharge(kind,99);
        Check(!b.TryActivateAbundance(),"not ready");
        b.CompleteVisitor(10);
        Check(b.TryActivateAbundance() && b.OrdersLeft==1 && b.VisitorMultiplier==2,"activation");
        var gear=EquipmentRegistry.Find(Sword);
        void Supply(InventorySystem bag)
        {
            var e=gear.CreateInstance();
            e.SetQuality(EquipmentQuality.Qualified);
            bag.Receive(e.ToInventoryItem());
        }
        var v=visitors.slots[0]=new Visitor{office=guilds.offices.First(o=>o.kind==Guild.Forge),
            type=VisitorType.Guild,tier=1,rate=115,fame=3,duration=5,
            lines=new(){new VisitorLine{id=Sword,amount=2,quality=EquipmentQuality.Poor}},
            prize=new(){gear.CreateInstance().ToInventoryItem(),TreasureChest.Create(0,(ChestSize)0,1,new System.Random(2)),
                ItemRegistry.CreateInstance(ItemRegistry.EventPriorityScroll).ToInventoryItem(2)}};
        Check(AcceptVisit(v),"accept");
        Supply(inventory);
        int cash=gold;
        DeliverVisit(v,EquipmentQuality.Holy,false,false);
        Check(v.held.Count==1 && gold==cash && b.OrdersLeft==1,"no partial payout");
        b.FinishDay();
        var g=TurnRoundtrip();
        b=g.craftBlessing;
        v=g.visitors.accepted.Single();
        Supply(g.inventory);
        var batch=g.PreviewVisit(v);
        var office=v.office;
        long credit=office.credit;
        int fame=office.Fame;
        int scrolls=g.inventory.GetConsumableQuantity(ItemRegistry.EventPriorityScroll);
        Check(batch.Ready && batch.quote==2*batch.orderValue && b.OrdersLeft==1,"preview and save");
        g.DeliverVisit(v,EquipmentQuality.Holy,false,false);
        g.DeliverVisit(v,EquipmentQuality.Holy,false,false);
        Check(g.gold==cash+batch.quote && office.credit==credit+2*v.Points && office.Fame==fame+6 &&
            b.OrdersLeft==0 && b.ChargeFor(kind)==0,"reward once");
        var stock=g.inventory.GetItems();
        Check(stock.Where(x=>x.equipment?.definitionId==Sword).Select(x=>x.equipment.instanceId).Distinct().Count()==2 &&
            stock.Where(x=>x.key!=null).Select(x=>x.item.instanceId).Distinct().Count()==2 &&
            g.inventory.GetConsumableQuantity(ItemRegistry.EventPriorityScroll)==scrolls+4,"unique prizes, chests and scrolls");
        var next=g.visitors.slots[0]=new Visitor{type=VisitorType.Soldier,tier=1,rate=100,
            lines=new(){new VisitorLine{id=Sword,amount=1}}};
        batch=g.PreviewVisit(next);
        g.DeliverVisit(next,EquipmentQuality.Holy,false,false);
        Check(batch.Ready && b.ChargeFor(kind)==CraftBlessing.VisitorCharge(batch.quote),"normal order charge");
        var tree=g.playerTeams.TechnologyTree;
        int budget=500000;
        for(int i=1;i<=2;i++)
        {
            foreach(var t in new[]{Technology.AbundancePrice,Technology.AbundanceCharge,Technology.AbundanceDuration})
                Check(tree.Research(t,ref budget),"research");
            b.AddCharge(kind,10000);
            Check(b.TryActivateAbundance() && b.ChargeFor(kind)==i*100 && b.OrdersLeft==1+i &&
                b.VisitorMultiplier==2+i*0.5 && b.VisitorReward(20)==40+i*10,"tech "+i);
            for(int k=0;k<=i;k++) b.CompleteVisitor(9000);
            Check(b.OrdersLeft==0 && b.ChargeFor(kind)==i*100,"no recharge on final boosted order");
        }
        Check(b.TryActivateAbundance(),"last activation");
        g.inventory.WarehouseSize=()=>g.inventory.GetItems().Count;
        int pending=g.inventory.Pending.Count;
        g.AwardVisitorPrize(gear.CreateInstance().ToInventoryItem());
        Check(g.inventory.Pending.Count==pending+3,"full warehouse holds triple prizes");
        Debug.Log("PASS abundance quote, partial hand-in, save, unique rewards, both technology levels and recharge");
    }

    internal void TestPolish()
    {
        void Check(bool ok,string label) { if(!ok) throw new Exception("Polish failed: "+label); }
        CreateWorld();
        const BlacksmithFunction station=BlacksmithFunction.Processing;
        const EquipmentProcessingOption polish=EquipmentProcessingOption.Polish;
        var shop=blacksmithWorkshop;
        var worker=shop.Artisan;
        playerTeams.TechnologyTree.Maximize(Technology.Processing);
        worker.level=40;
        worker.productionExperience=ArtisanGrowth.ExperienceForLevel(40);
        var nodes=ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing).branches.First(b=>b.id=="craftsmanship").nodes;
        for(int i=0;i<7;i++)
        {
            if(worker.GetSkillLevel(nodes[i].id,SkillType.Production)==0)
                Check(ArtisanGrowth.Train(worker,nodes[i].id),"learn "+i);
            for(int j=0;j<9;j++)
                Check(EquipmentProcessingRules.PolishPercent(worker,(EquipmentQuality)j)==(j<4?new[]{80,65,45,25}[j]+2*i:0),"odds "+i+"/"+j);
        }
        var gear=EquipmentRegistry.Find(Sword).CreateInstance();
        var req=EquipmentRefinementRules.GetRequirements(gear).First();
        inventory.Receive(gear.ToInventoryItem());
        inventory.Receive(ItemRegistry.CreateInstance(req.ItemId).ToInventoryItem(5));
        bool Queue()=>shop.TryEnqueue(station,gear,inventory,polish,out _);
        int Stock()=>inventory.GetConsumableQuantity(req.ItemId);
        int before=Stock();
        gear.SetQuality(EquipmentQuality.Fine);
        gear.processingPoints=0;
        Check(!Queue() && Stock()==before,"no points");
        gear.processingPoints=2;
        Check(Queue(),"queue");
        shop.GetQueue(station).First().guaranteedPolish=true;
        shop.FinishDay(inventory);
        shop.CollectFinished(inventory);
        Check(gear.processingPoints==1 && gear.quality==EquipmentQuality.Excellent && Stock()==before-1,"single upgrade");
        for(int j=4;j<9;j++)
        {
            gear.SetQuality((EquipmentQuality)j);
            Check(!Queue() && gear.processingPoints==1 && Stock()==before-1,"cap "+j);
        }
        gear.SetQuality(EquipmentQuality.Fine);
        Check(Queue(),"legacy setup");
        gear.SetQuality(EquipmentQuality.Epic);
        shop.FinishDay(inventory);
        Check(gear.quality==EquipmentQuality.Epic && gear.processingPoints==1 && Stock()==before-1 &&
            inventory.GetItems().Any(x=>x.equipment==gear),"legacy refund");
        gear.SetQuality(EquipmentQuality.Fine);
        Check(Queue(),"failure setup");
        var filler=EquipmentRegistry.Find(Bow).CreateInstance().ToInventoryItem();
        inventory.Receive(filler);
        int size=inventory.Used;
        inventory.WarehouseSize=()=>size;
        var saved=UnityEngine.Random.state;
        for(int seed=0;;seed++)
        {
            UnityEngine.Random.InitState(seed);
            if(UnityEngine.Random.Range(0,100)<37) continue;
            UnityEngine.Random.InitState(seed);
            break;
        }
        shop.FinishDay(inventory);
        UnityEngine.Random.state=saved;
        Check(gear.quality==EquipmentQuality.Fine && gear.processingPoints==0 && Stock()==before-2 &&
            shop.GetQueue(station).Count==1,"failed polish, full warehouse");
        shop.CollectFinished(inventory);
        inventory.RemoveItem(filler);
        shop.CollectFinished(inventory);
        Check(gear.quality==EquipmentQuality.Fine && gear.processingPoints==0 && Stock()==before-2 &&
            shop.GetQueue(station).Count==0,"no roll on retry");
        Debug.Log("PASS polish 63 skill/quality pairs, point and supply costs, excellent cap and legacy queued refund");
    }

    internal void TestVisitors()
    {
        void Check(bool ok,string label) { if(!ok) throw new Exception("Visitors failed: "+label); }
        CreateWorld();
        Check(guilds.offices.All(o=>o.board.All(t=>!t.Delivery) && o.board.Select(t=>t.goal).Distinct().Count()==o.board.Count),"procurement moved and distinct boards");
        var rng=new System.Random(5312);
        var counts=new int[3,5];
        for(int i=0;i<3;i++)
        for(int k=0;k<100;k++) counts[i,(int)Visitor.Minimum(i,k)]++;
        Check(counts[0,1]==55 && counts[1,2]==55 && counts[2,3]==55 && counts[2,4]==15,"quality");
        var sizes=Enumerable.Range(0,300).Select(_=>Visitor.Quantity(1,rng)).Distinct().ToArray();
        Check(sizes.Min()==3 && sizes.Max()==11 && sizes.Length==9,"quantity");
        for(int i=0;i<2;i++)
        {
            CancelVisit(visitors.slots[0]);
            RefreshVisitors();
            Check(visitors.slots[0]==null && BeginNextTurn(),"no same turn reroll");
        }
        Check(visitors.lastHero>0,"first hero before turn 4");
        visitors.lastHero=0;
        var h=visitors.slots[0]=NewVisit(rng,VisitorType.Hero);
        var l=h.lines.Single();
        Check(l.quality==EquipmentQuality.Fine && l.amount==1 && l.finish==FinishRequest.Plain &&
            inventory.Blueprints.HasBlueprint(l.id) && BlacksmithWorkshopSystem.WorkerMeetsRequirements(BlueprintSkills(l.Gear),l.Gear),"first hero recipe "+l.Label);
        var eq=l.Gear.CreateInstance();
        eq.SetQuality(EquipmentQuality.Fine);
        eq.processingPoints=eq.decorationPoints=0;
        inventory.Receive(eq.ToInventoryItem());
        int cash=gold;
        DeliverVisit(h,EquipmentQuality.Holy,false,true);
        Check(gold>cash && playerTeams.Base.Characters.Members.Contains(h.hero) &&
            h.hero.equipmentSlots[l.heroSlot].equippedItem==eq,"hero recruited, actual gear and cash");
        cash=gold;
        DeliverVisit(h,EquipmentQuality.Holy,false,true);
        Check(cash==gold,"once only");
        var special=new VisitorLine{id=eq.definitionId,quality=eq.quality,level=1,finish=FinishRequest.Gem};
        eq.processingPoints=eq.decorationPoints=8;
        Check(!special.Matches(eq),"points cannot replace gem");
        eq.processingPoints=eq.decorationPoints=0;
        eq.socketedGems.Add(GemRegistry.CreateInstance("gem_1",null));
        Check(special.Matches(eq),"gem with zero points");
        special.finish=FinishRequest.Rune;
        eq.socketedGems.Clear();
        Check(!special.Matches(eq),"missing rune");
        eq.socketedRunes.Add(RuneRegistry.Definitions.First().CreateInstance());
        Check(special.Matches(eq),"rune with zero points");
        eq.socketedRunes.Clear();
        special.finish=FinishRequest.Decoration;
        Check(!special.Matches(eq),"missing decor");
        eq.decorationStyleRank=1;
        Check(special.Matches(eq),"decor with zero points");
        eq.decorationStyleRank=0;
        var union=guilds.offices.First(o=>o.kind==Guild.Forge);
        var v=visitors.slots[0]=new Visitor{office=union,type=VisitorType.Guild,duration=4,tier=1,rate=100,
            lines=new(){new VisitorLine{id=Sword,amount=2,quality=EquipmentQuality.Poor}}};
        InventoryItem SwordItem(InventorySystem bag,bool locked=false)
        {
            var gear=EquipmentRegistry.Find(Sword).CreateInstance();
            gear.SetQuality(EquipmentQuality.Qualified);
            gear.isLocked=locked;
            var entry=gear.ToInventoryItem(); bag.Receive(entry); return entry;
        }
        var one=SwordItem(inventory);
        SwordItem(inventory,true);
        Check(AcceptVisit(v) && guilds.Active==1 && !PreviewVisit(v).Ready,"accept, locked");
        DeliverVisit(v,EquipmentQuality.Holy,false,false);
        Check(v.held.Count==1 && gold==cash && v.lines[0].Left==1,"partial");
        CancelVisit(v);
        Check(inventory.GetItems().Any(x=>x.equipment==one.equipment),"refund");
        v=visitors.slots[0]=new Visitor{office=union,type=VisitorType.Guild,duration=1,tier=1,rate=100,
            lines=new(){new VisitorLine{id=Sword,amount=2,quality=EquipmentQuality.Poor}}};
        Check(AcceptVisit(v),"accept again");
        DeliverVisit(v,EquipmentQuality.Holy,false,false);
        var g=TurnRoundtrip();
        var order=g.visitors.accepted.Single();
        Check(g.guilds.offices.Contains(order.office) && order.held.Count==1 && order.due==g.Today+1,"save identity");
        Check(g.BeginNextTurn() && g.visitors.accepted.Contains(order),"inclusive deadline");
        Check(g.BeginNextTurn() && !g.visitors.accepted.Contains(order) && g.inventory.GetItems().Any(x=>x.equipment?.instanceId==one.equipment.instanceId),"expiry refund");
        g.visitors.slots[0]=order=new Visitor{office=g.guilds.offices[0],type=VisitorType.Guild,tier=1,rate=100,fame=3,
            lines=new(){new VisitorLine{id=Sword,amount=1,quality=EquipmentQuality.Poor}}};
        cash=g.gold;
        var points=order.office.credit;
        g.DeliverVisit(order,EquipmentQuality.Holy,false,false);
        Check(g.gold>cash && order.office.credit==points+60,"guild cash and credit");
        var home=g.playerTeams.BaseCity;
        Check(g.SwearOath(home),"pledge");
        var lord=g.guilds.Lord(g.fealty.Lord);
        var foreign=g.guilds.offices.First(o=>o.lord!=null && o!=lord);
        foreign.credit=123;
        lord.credit=812;
        g.fealty.influence=52;
        g=g.TurnRoundtrip();
        lord=g.guilds.Lord(g.fealty.Lord);
        Check(g.fealty.Credit==864 && lord.credit==864 && g.fealty.influence==0,"legacy merged");
        g.fealty.Credit-=10;
        g.EndOath(false);
        Check(lord.credit==854 && g.guilds.offices.Any(o=>o.credit==123) && g.SwearOath(g.playerTeams.BaseCity) && g.fealty.Credit==854,"independent and retained");
        g.visitors.lastHero=1;
        g.gold=10000000;
        var merchant=g.visitors.slots[0]=new Visitor{tier=2};
        var paper=g.VisitorLot(merchant,GuildProduct.Plan,rng,true);
        merchant.wares.Add(paper);
        Check(paper.product==GuildProduct.Plan && !paper.OwnedPlan(g.inventory),"new blueprint");
        cash=g.gold;
        g.BuyVisitorLot(merchant,paper);
        g.BuyVisitorLot(merchant,paper);
        Check(paper.OwnedPlan(g.inventory) && g.gold==cash-paper.price,"direct learning and repeat guard");
        foreach(var plan in EquipmentRegistry.Definitions) g.inventory.Blueprints.Grant(plan.id);
        foreach(var station in new[]{BlacksmithFunction.Socketing,BlacksmithFunction.Enchanting,BlacksmithFunction.Decoration})
            g.playerTeams.TechnologyTree.Research(GlobalTechnology.Station(station),ref g.gold);
        g.blacksmithWorkshop.Artisan.level=40;
        g.blacksmithWorkshop.Artisan.productionExperience=ArtisanGrowth.ExperienceForLevel(40);
        foreach(var branch in ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing).branches.Where(b=>b.id is "gem" or "runes" or "art"))
            foreach(var node in branch.nodes) Check(ArtisanGrowth.Train(g.blacksmithWorkshop.Artisan,node.id),"learn "+node.id);
        var finishes=new int[4,4];
        bool bought=false;
        int n=0;
        for(int tier=1;tier<=7;tier++)
        {
            g.guilds.forge=tier;
            foreach(VisitorType kind in Enum.GetValues(typeof(VisitorType)))
            for(int j=0;j<60;j++)
            {
                var t=g.NewVisit(rng,kind);
                n++;
                Check(t.lines.Count!=0 || t.wares.Count!=0,"empty visitor");
                foreach(var line in t.lines)
                {
                    finishes[(int)t.type,(int)line.finish]++;
                    if(t.type==VisitorType.Soldier) Check(line.quality<=EquipmentQuality.Excellent && line.finish==FinishRequest.Plain,"plain only");
                    if(t.hero!=null) Check(t.hero.equipmentSlots[line.heroSlot].Accepts(line.Gear.CreateInstance()),"wearable");
                }
                if(!bought && t.wares.Count>0)
                {
                    g.visitors.slots[0]=t;
                    var lot=t.wares[0]; cash=g.gold;
                    g.BuyVisitorLot(t,lot);
                    g.BuyVisitorLot(t,lot);
                    Check(lot.sold && g.gold==cash-lot.price,"no repeat purchase");
                    bought=true;
                }
            }
        }
        for(int i=1;i<=3;i++) for(int j=1;j<=3;j++) Check(finishes[i,j]>0,"finish "+i+" "+j);
        Debug.Log($"PASS {n} visitor samples, quality and quantities, hero with gear, partial refunds, save, expiry, trade, guild and lord balances, gem/rune/decor");
    }

    internal void TestFacilities()
    {
        void Check(bool ok,string label) { if(!ok) throw new Exception("Facility check failed "+label); }
        CreateWorld();
        gold=500000;
        var home=playerTeams.BaseCity;
        var plans=CityBuildingPlan.All;
        Check(plans.All(p=>plans[(int)p.kind]==p),"plan index");
        Check(plans.Count(p=>p.Facility)==11,"facility count");
        Check(world.regionCities.All(c=>c.project?.kind!=K.Guild),"guild is player only");
        Check(CityBuilding.Restriction(world,home,plans[(int)K.Guild])!=null,"NPC guild blocked");
        foreach (var kind in new[]{K.Guild,K.SiteMercenaryCamp,K.Academy,K.Hospice,K.StarTower,K.Manor})
        {
            var offer=(from city in world.regionCities from p in ProceduralWorldGenerator.Plots(world,city)
                where PlotPrice(city,p,kind)>0 select (city,p)).FirstOrDefault();
            Check(offer.city!=null && AcquirePlot(offer.city,offer.p,kind),"deed "+kind);
            Check(OwnedLevel(kind)==0,"under construction "+kind);
        }
        Check(world.regionCities.All(c=>ProceduralWorldGenerator.Plots(world,c).All(p=>PlotPrice(c,p,K.Guild)==0)),"unique while building");
        for(int n=0;n<3;n++) AdvanceIndustries();
        Check(OwnedLevel(K.Guild)==1 && OwnedLevel(K.Hospice)==1 && OwnedLevel(K.Manor)==1,"completed");
        var remote=world.regionCities.First(c=>c!=home);
        var fort=new IndustryLedger { building=new CityBuilding { city=remote,kind=K.FrontierFort,level=2 } };
        industries.Add(fort);
        Check(EventLevel(remote,K.FrontierFort)==0 && BaseLevel(K.FrontierFort)==2,"remote fort projects to base");
        var local=new CityBuilding {city=home,kind=K.FrontierFort,level=3};
        home.buildings.Add(local);
        Check(BaseLevel(K.FrontierFort)==3 && EventLevel(remote,K.FrontierFort)==0,"local NPC affects base only");
        home.buildings.Remove(local);
        industries.Remove(fort);
        var fair=new IndustryLedger { building=new CityBuilding { city=remote,kind=K.MerchantFair,level=3 } };
        industries.Add(fair);
        Check(LocalLevel(home,K.MerchantFair)==0 && LocalLevel(remote,K.MerchantFair)==3,"fair stays in district");
        var factory=new CityBuilding{city=remote,kind=K.OreWorks,level=1};
        var otherTile=ProceduralWorldGenerator.Plots(world,remote).First(p=>LandIndustry.Feature(world,p)==null);
        factory.x=otherTile.x;factory.y=otherTile.y;
        remote.buildings.Add(factory);
        int supplied=0;
        for(int i=0;i<100;i++)
        {
            CitySupply.RefreshMaterials(remote,remote.nextMaterialDay,0,1,i,world,OwnedLevel(K.MerchantFair,remote));
            supplied+=remote.marketGoods.Where(g=>g.materialSource==factory.Name).Sum(g=>g.quantity);
        }
        Check(supplied>1450 && supplied<1650,"player fair boosts NPC supply");
        remote.buildings.Remove(factory);
        industries.Remove(fair);
        home.buildings.Add(new CityBuilding{city=home,kind=K.MerchantFair,level=3});
        Check(LocalLevel(home,K.MerchantFair)==3,"NPC fair boosts player");
        home.buildings.RemoveAt(home.buildings.Count-1);
        var guild=industries.Single(a=>a.building.kind==K.Guild);
        Check(DungeonOdds(home)==25 && UpgradeIndustry(guild),"guild upgrade");
        for(int i=0;i<4;i++) AdvanceIndustries();
        Check(DungeonOdds(home)==35 && UpgradeIndustry(guild),"second guild upgrade");
        for(int i=0;i<5;i++) AdvanceIndustries();
        Check(DungeonOdds(home)==45 && !UpgradeIndustry(guild),"guild highest");
        var camp=industries.Single(a=>a.building.kind==K.SiteMercenaryCamp).building;
        var offer1=MercenaryOffer(camp);
        Check(offer1.id==MercenaryOffer(camp).id,"same mercenary");
        int count=offer1.formationCount;
        int owing=count*offer1.RecruitmentCost;
        int before=gold;
        HireMercenaries(camp);
        HireMercenaries(camp);
        Check(gold==before-owing && MercenaryOffer(camp)==null,"pay once");
        long wages=NpcPolicy.Payroll(playerTeams.Base.Units.Members,playerTeams.Base.Characters.Members);
        Check(wages>0 && PlayerPayroll()==(wages*playerTeams.TechnologyTree.PayrollFactor*19+10)/20,"manor wages");
        var soldier=UnitRegistry.CreateInstance("human_militia");
        soldier.formationCount=2;soldier.injuredCount=8;
        Check(HealFormation(soldier,2)==4,"troop healing");
        var hero=CharacterRegistry.CreateRandomProfessionInstance(UnitRace.Human,1,new System.Random(23),"patient");
        hero.MarkDefeated();
        Check(hero.RecoverTurn(2)==(hero.maxHealth+1)/2 && hero.isInjured,"mandatory rest");
        hero.RecoverTurn(2);
        Check(hero.health==hero.maxHealth && !hero.isInjured,"rest over");
        var trainer=GetOrCreateCityBuildingSystem(home);
        Check(trainer.PlayerQuota(soldier,Standing.Respected,50,0,false,true).remaining==
            (int)Math.Ceiling(soldier.maxFormationCount*1.15m),"barracks");
        int initial=ArtisanGrowth.Points(blacksmithWorkshop.Artisan);
        inventory.Receive(ItemRegistry.CreateInstance(ItemRegistry.ArtisanScroll).ToInventoryItem());
        inventory.UseArtisanScroll();
        inventory.UseArtisanScroll();
        Check(ArtisanGrowth.Points(blacksmithWorkshop.Artisan)==initial+1,"one point per scroll");
        var copy=TurnRoundtrip();
        Check(copy.OwnedLevel(K.Guild)==3 && copy.MercenaryOffer(copy.industries.First(a=>a.building.kind==K.SiteMercenaryCamp).building)==null &&
            ArtisanGrowth.Points(copy.blacksmithWorkshop.Artisan)==initial+1,"facility save");
        var agenda=copy.districtEvents.At(copy.playerTeams.BaseCity);
        var held=Enumerable.Range(0,4).Select(n=>copy.NewDistrictIncident(DistrictKind.Dungeon,n,1,200)).ToList();
        foreach(var e in held) agenda.Add(e,new System.Random(e.seed));
        for(int i=0;i<40 && agenda.Count(DistrictKind.Dungeon)<=4;i++)
        {
            copy.worldTimeSeconds=CityEconomy.GameDayDurationSeconds*(i+1);
            copy.PublishDistrictEvents(false);
        }
        Check(agenda.Count(DistrictKind.Dungeon)>4,"no dungeon count limit");
        var academy=copy.industries.Find(a=>a.building.kind==K.Academy);
        var tower=copy.industries.Find(a=>a.building.kind==K.StarTower);
        for(int i=0;i<1000;i++)
        {
            copy.worldTimeSeconds=CityEconomy.GameDayDurationSeconds*(i+1);
            copy.RollFacility(K.Academy);
            copy.RollFacility(K.StarTower);
        }
        Check(academy.stock.Single().quantity is >0 and <30 && tower.stock.Single().quantity is >50 and <145,"scroll rates");
        Check(LandIndustry.YieldHundredths(K.OreWorks,1,1,0,true,0)==640 &&
              LandIndustry.YieldHundredths(K.OreWorks,1,1,2,true,2)==240 &&
              LandIndustry.YieldHundredths(K.OreWorks,1,1,0,true,2)==720,"fair + feature");
        Debug.Log($"PASS 11 facilities, local and remote, production {supplied}/100, no dungeon cap, scrolls {academy.stock.Single().quantity}/{tower.stock.Single().quantity} per 1000, wages, healing, hiring, save");
    }

    // 每次结算只允许产生一次应到期的批次，零头按概率向上取整。
    private (int min,int max) OpeningBatchBounds()
    {
        int min=0,max=0;
        foreach(var a in industries.Where(a=>a.building.Plan.Industry && !a.foundation && a.cooldown==1))
        {
            var b=a.building;
            bool bonus=LandIndustry.Feature(world,b.Tile)==b.kind;
            int fair=LocalLevel(b.city,K.MerchantFair);
            for(int i=0;i<4;i++)
            {
                int amount=LandIndustry.YieldHundredths(b.kind,b.level,a.tier,i,bonus,fair);
                min+=amount/100;
                max+=(amount+99)/100;
            }
        }
        return (min,max);
    }

    private void TestIndustry()
    {
        void Check(bool ok,string label) { if (!ok) throw new Exception("Industry check failed "+label); }
        var sim=TurnRoundtrip();
        var kinds=CityBuildingPlan.All.Where(p=>p.Industry).ToList();
        Check(kinds.Count(p=>!LandIndustry.Special(p.kind))==4,"four basics");
        var basics=kinds.Where(p=>!LandIndustry.Special(p.kind)).ToList();
        var primary=basics.SelectMany(p=>new[]{0,1}.Select(i=>LandIndustry.Product(p.kind,i))).ToHashSet();
        var secondary=basics.SelectMany(p=>new[]{2,3}.Select(i=>LandIndustry.Product(p.kind,i))).ToHashSet();
        Check(primary.Count==8 && primary.SetEquals(secondary) && primary.All(CitySupply.Basic),"eight families");
        foreach(var plan in kinds)
        for(int level=1;level<=4;level++)
        {
            var b=new CityBuilding{kind=plan.kind,level=level};
            var a=new IndustryLedger{building=b};
            LandIndustry.Produce(b,level,false,new System.Random(level),a.Deposit);
            Check(a.stock.Select(s=>s.item.type).Distinct().Count()==4,"four outputs "+b.Name);
            Check(a.stock.Where(s=>CitySupply.Basic(s.item.type)).All(s=>s.item.rank==level),"rank "+b.Name);
            Check(new CityProject{kind=b.kind,level=level}.Duration==level+2,"construction duration");
        }
        var sale=(from c in sim.world.regionCities where c!=sim.playerTeams.BaseCity
                  from p in ProceduralWorldGenerator.Plots(sim.world,c)
                  from plan in kinds where sim.PlotPrice(c,p,plan.kind)>0 && !LandIndustry.Special(plan.kind)
                  where c.buildings.Any(b=>b.Tile==p)
                  select (c,p,k:plan.kind)).First();
        var sold=sale.c.buildings.Single(b=>b.Tile==sale.p);
        int previousLevel=sold.level;
        sim.gold=0;
        Check(!sim.AcquirePlot(sale.c,sale.p,sale.k),"funds");
        sim.gold=200000;
        int cost=sim.PlotPrice(sale.c,sale.p,sale.k);
        Check(sim.AcquirePlot(sale.c,sale.p,sale.k) && sim.gold==200000-cost &&
            !sim.AcquirePlot(sale.c,sale.p,sale.k),"purchase once");
        Check(!sale.c.buildings.Contains(sold) && IsEstatePlot(sold.marker) &&
            sim.world.locations.Count(l=>l.tile==sale.p)==1,"NPC deed transfer");
        var vacant=(from c in sim.world.regionCities from p in ProceduralWorldGenerator.Plots(sim.world,c)
                    where !sim.world.locations.Any(l=>l.tile==p)
                    from plan in basics where sim.PlotPrice(c,p,plan.kind)>0
                    select (c,p,k:plan.kind)).First();
        Check(sim.AcquirePlot(vacant.c,vacant.p,vacant.k),"vacant purchase");
        sim.AdvanceIndustries();
        var copy=sim.TurnRoundtrip();
        var account=copy.industries.Single(a=>a.building.Tile==sale.p);
        Check(!account.foundation && account.building.level==previousLevel && account.cooldown==1,"retained rank and cooldown");
        Check(account.building.Tile==sale.p && account.building.city!=copy.playerTeams.BaseCity &&
            !account.building.city.buildings.Contains(account.building),"remote ownership");
        var site=copy.industries.Single(a=>a.building.Tile==vacant.p);
        Check(site.foundation && site.work==2 && !copy.UpgradeIndustry(site),"foundation reload");
        copy.AdvanceIndustries();
        copy.AdvanceIndustries();
        Check(!site.foundation && site.work==0 && site.stock.Count==0 && site.cooldown==2,"foundation duration");
        for(int target=2;target<=4;target++)
        {
            Check(copy.UpgradeIndustry(site) && !copy.UpgradeIndustry(site),"upgrade");
            for(int i=0;i<target+2;i++) copy.AdvanceIndustries();
            Check(site.building.level==target && site.stock.Any(s=>s.item.rank==target-1) &&
                site.stock.All(s=>s.item.rank<target),"old output while upgrading to "+target);
            copy.HarvestIndustries();
        }
        Check(!copy.UpgradeIndustry(site),"level cap");
        copy.AdvanceIndustries();
        copy.AdvanceIndustries();
        Check(site.stock.Count==4 && site.stock.All(s=>s.item.rank==4),"after upgrade");
        var example=copy.industries.First();
        var pile=ItemRegistry.CreateInstance(ItemRegistry.GetMaterialId("铁矿"));
        pile.SetQuality(ItemQuality.Normal);
        example.Deposit(pile,9999);
        copy.HarvestIndustries();
        Check(copy.inventory.Pending.Any(e=>e.item?.definitionId==pile.definitionId),"overflow");
        var supplied=world.regionCities.Where(c=>c.buildings.Any(b=>b.Plan.Industry)).ToList();
        Check(supplied.Count>0,"NPC production");
        foreach(var c in supplied)
        {
            CitySupply.RefreshMaterials(c,c.nextMaterialDay,0,7,123,world);
            foreach(var b in c.buildings.Where(b=>b.Plan.Industry))
            {
                var goods=c.marketGoods.Where(x=>x.materialSource==b.Name).ToList();
                Check(goods.Count>=4 && goods.All(x=>x.Tradable),"market "+b.Name);
            }
        }
        var oldOwner=sale.c;
        CitySupply.RefreshMaterials(oldOwner,oldOwner.nextMaterialDay,0,7,123,sim.world);
        var same=oldOwner.buildings.Count(b=>b.kind==sale.k);
        Check(oldOwner.marketGoods.Count(g=>CityBuildingPlan.All[(int)sale.k].names.Contains(g.materialSource))==4*same,"sold plot stopped supplying");
        Debug.Log("PASS existing NPC transfer, no replenishment, 3/4/5/6 turns and old level through completion");
        Debug.Log($"PASS {kinds.Count} industries x4 ranks, purchase, upgrade, overflow and {supplied.Count} NPC markets");
    }

    internal void TestDispatchDates()
    {
        void Check(bool ok,string step){if(!ok) throw new Exception("Dispatch failed "+step);}
        CreateWorld();
        var home=playerTeams.BaseCity;
        var b=districtEvents.At(home);
        b.orders.Clear();
        var rng=new System.Random(959);
        var garrison=CityGuard(home);
        var elite=UnitRegistry.CreateInstance("human_battle_angel");
        elite.formationCount=elite.maxFormationCount;
        garrison.TryAddUnit(elite);
        var invaders=ProceduralWorldGenerator.AdjacentDistricts(world,home).Select(i=>world.regionCities[i])
            .Where(c=>c.ownerFactionId!=home.ownerFactionId).Take(2).ToArray();
        Check(invaders.Length>0,"neighbours");
        foreach(var c in invaders)
        {
            var src=CityGuard(c);
            src.faction.SetRelation(home.ownerFactionId,FactionRelation.Enemy);
            garrison.faction.SetRelation(c.ownerFactionId,FactionRelation.Enemy);
            var enemy=districtEvents.At(c);
            enemy.orders.Clear();
            var siege=NewDistrictIncident(DistrictKind.War,rng.Next(),2,1);
            siege.targetCity=home;siege.name="测试入侵";
            enemy.Add(siege,rng);
            var u=src.Members.First();
            u.formationCount=1;
            var order=new DistrictOrder{goal=siege,lord=c.ownerFactionId,units={u}};
            order.Schedule(Today);
            enemy.orders.Add(order);
        }
        var mine=b.entries.First(x=>x.Node!=null);
        mine.guarded=false;
        var local=new DistrictOrder{goal=mine,lord=home.ownerFactionId,units={elite}};
        local.Schedule(Today);
        b.orders.Add(local);
        var unit=UnitRegistry.CreateInstance("human_militia");
        unit.formationCount=4;
        playerTeams.Base.Units.AddUnit(unit);
        var beast=b.entries.First(x=>x.kind==DistrictKind.Beast);
        beast.elite=true;
        sortieUnits.Add(unit);
        Check(Respond(b,beast,false,false) && beast.dispatch.executeDay==Today+2 &&
            !playerTeams.SplitFormation(activeTeam,unit,1,out _,out _) && !Respond(b,b.entries.First(x=>x.kind==DistrictKind.Patrol),true,false),"locked dispatch");
        var recruits=unit.Copy();
        playerTeams.Recruit(activeTeam,recruits);
        Check(unit.formationCount==4,"reinforcement locked");
        Check(BeginNextTurn() && Threats(home).All(o=>o.Left(Today)==2) &&
            b.entries.Contains(beast) && b.orders.Contains(local) && mine.owner==Claim.Free,"preparation");
        var saved=TurnRoundtrip();
        home=saved.playerTeams.BaseCity;
        b=saved.districtEvents.At(home);
        beast=b.entries.Single(e=>e.dispatch!=null);
        Check(saved.AssignedUnit(beast.dispatch.units.Single()) && beast.dispatch.Left(saved.Today)==1 &&
            !saved.ExecuteDispatch(b,beast,false) && saved.BeginNextTurn(),"reload waits");
        Check(beast.dispatch.Left(saved.Today)==0 && saved.Threats(home).Count()==invaders.Length &&
            saved.Threats(home).All(o=>o.Left(saved.Today)==1),"final warning");
        saved.CancelDispatch(b,beast,"验证撤回");
        Check(saved.districtEvents.military==3 && !saved.AssignedUnit(saved.activeTeam.Units.Members.First()),"cancel no overfill");
        var owned=b.entries.First(x=>x.Node!=null && x.seed==mine.seed);
        if(local.executeDay==2) Check(owned.owner==Claim.City,"normal action before siege");
        else Check(b.Plan(owned)!=null,"normal plan before siege");
        var cityGuard=saved.CityGuard(home);
        var target=b.entries.First(x=>x.Node!=null && x.owner==Claim.Free && x!=owned);
        target.guarded=false;
        var canceled=new DistrictOrder{goal=target,lord=home.ownerFactionId,units={cityGuard.Members.First()}};
        canceled.Schedule(saved.Today);
        b.orders.Add(canceled);
        Check(saved.PledgeAid(new CityAid{order=canceled,kind=AidKind.Funds}),"aid prior to siege");
        Check(saved.BeginNextTurn() && saved.Today==4 && b.orders.Count==0 && saved.ledger.aid.Count==0 &&
            saved.Threats(home).Count()==invaders.Length && saved.Threats(home).All(o=>o.Left(saved.Today)==0) &&
            target.owner==Claim.Free && owned.owner==Claim.City,"defend only on execution turn");
        int last=owned.lastDay;
        Check(saved.BeginNextTurn() && owned.lastDay==last && target.owner==Claim.Free &&
            b.history.Count(x=>x.Contains("来袭，守城成功"))==invaders.Length,"all attacks, no other actions");
        Debug.Log($"PASS 3-turn siege x{invaders.Length}, defense priority, locks, protected expiry, reload, aid refund");
    }

    internal void TestDistrictResponses()
    {
        void Check(bool ok,string label) { if (!ok) throw new Exception("Response failed "+label); }
        CreateWorld();
        var board=districtEvents.At(playerTeams.BaseCity);
        var unit=UnitRegistry.CreateInstance("human_battle_angel");
        unit.formationCount=unit.maxFormationCount;
        playerTeams.Base.Units.AddUnit(unit);
        var hero=CharacterRegistry.CreateRandomProfessionInstance(UnitRace.Human,4,new System.Random(54),"test_hero");
        playerTeams.Base.Characters.Add(hero);
        int Tickets(GamePlaceholder g)=>g.inventory.GetConsumableQuantity(ItemRegistry.EventPriorityScroll);
        int stock=Tickets(this);
        Check(stock>=1,"priority scroll");
        var rng=new System.Random(112);
        var e=board.entries.First(a=>a.kind==DistrictKind.Patrol&&!a.elite);
        board.orders.Add(new DistrictOrder{goal=e,lord=board.city.ownerFactionId});
        int red=districtEvents.military;
        Check(!Respond(board,e,true,false)&&Tickets(this)==stock,"empty squad");
        sortieUnits.Add(unit);
        Check(!Respond(board,e,false,false)&&board.Plan(e)!=null&&Tickets(this)==stock,"skip cancellation");
        Check(Respond(board,e,true,false)&&board.Plan(e)==null&&Tickets(this)==stock-1&&districtEvents.military==red-1,"priority");
        Check(!Respond(board,e,true,false)&&!BeginNextTurn(),"no double battle");
        void Finish(GamePlaceholder game,DistrictIncident ev)
        {
            var b=ev.encounter;
            for(int s=0;s<5000 && !b.finished;s++) b.StepOnce();
            Check(b.finished,"battle end");
            game.TickBattleEncounters();
            Check(ev.encounter==null && game.playerTeams.Base.encounter==null,"settle");
        }
        Finish(this,e);
        Check(e.done,"weak patrol");
        var mine=board.entries.First(a=>a.Node!=null && board.Plan(a)==null);
        mine.guarded=true;
        mine.guards=BuildDistrictGuards(mine,board.city,rng);
        Check(Respond(board,mine,false,false),"initial guard");
        Check(mine.dispatch.Left(Today)==2 && AssignedUnit(unit) && !ExecuteDispatch(board,mine,false),"guard wait");
        inventory.Receive(ItemRegistry.CreateInstance(ItemRegistry.EventPriorityScroll).ToInventoryItem(4));
        int before=Tickets(this);
        Check(SpeedDispatch(board,mine) && !ExecuteDispatch(board,mine,false) && SpeedDispatch(board,mine) &&
            !SpeedDispatch(board,mine) && Tickets(this)==before-2 && ExecuteDispatch(board,mine,false),"repeat speed");
        Finish(this,mine);
        Check(!mine.guarded&&mine.owner==Claim.Player,"ownership");
        // 强制注入袭击阈值位于首个工作回合的实例。
        var def=GatheringLocationSystem.Definitions.First(x=>x.rank==1);
        var n=mine.resource.gathering=GatheringLocationSystem.CreateState(def,GatheringRichness.Treasure,rng);
        for(int i=1;i<1000;i++)
        {
            var test=new LocationEventState(i,n,1);
            n.miningProgress=.35f;
            test.Check(n);
            n.miningProgress=0;
            if(test.Pending==LocationEventKind.Attack) {mine.resource.events=new LocationEventState(i,n,1);break;}
        }
        int blue=districtEvents.artisan;
        Check(Respond(board,mine,false,false) && mine.Attack && districtEvents.artisan==blue-1,"mine attacked");
        int reserve=n.remainingReserve;
        Check(reserve>0&&reserve<n.maxReserve,"partial reserve");
        int beforeClear=districtEvents.artisan;
        // 只在结束同日分支后读档，避免在切换了静态势力表之后继续操作旧世界。
        using var snapshot=new MemoryStream();
        Session.Write(new BinaryWriter(snapshot),this);
        int savedTickets=Tickets(this);
        Check(Respond(board,mine,false,false) && SpeedDispatch(board,mine) && ExecuteDispatch(board,mine,false),"accelerated clear");
        Finish(this,mine);
        Check(!mine.Attack && !Respond(board,mine,false,false) && districtEvents.artisan==beforeClear,"no second shift");
        snapshot.Position=0;
        var after=gameObject.AddComponent<GamePlaceholder>();
        new Session(new BinaryReader(snapshot)).Apply(after);
        Check(after.districtEvents.military==red-2 && Tickets(after)==savedTickets && after.districtEvents.artisan==beforeClear,"saved points");
        Check(after.mapWarbands.All(g=>g.faction==FactionRegistry.Find(g.faction.id)),"faction references");
        var city=after.districtEvents.At(after.playerTeams.BaseCity);
        var attack=city.entries.First(a=>a.Attack);
        Check(after.BeginNextTurn() && attack.Node.remainingReserve==reserve && attack.Attack,"stalled");
        after.sortieUnits.Add(after.playerTeams.Base.Units.Members.First());
        Check(after.Respond(city,attack,false,false),"clear attack");
        Check(after.AssignedUnit(after.sortieUnits[0]) && !after.ExecuteDispatch(city,attack,false) && after.BeginNextTurn(),"crew locked");
        Check(after.ExecuteDispatch(city,attack,false),"due clearing");
        Finish(after,attack);
        Check(!attack.Attack && attack.owner==Claim.Player && attack.Node.remainingReserve<=reserve,"resume");
        var dungeon=city.entries.FirstOrDefault(a=>a.kind==DistrictKind.Dungeon);
        if(dungeon==null)
        {
            dungeon=after.NewDistrictIncident(DistrictKind.Dungeon,389,1,3);
            dungeon.floors=3;
            dungeon.name=DungeonThemes.Name(dungeon.theme);
            city.Add(dungeon,rng);
        }
        Check(!after.Respond(city,dungeon,false,false),"heroes only");
        after.sortieUnits.Clear();
        after.sortieHeroes.Add(after.playerTeams.Base.Characters.Members.First(h=>h.id=="test_hero"));
        Check(after.Respond(city,dungeon,false,false),"enter");
        Check(dungeon.dispatch.Left(after.Today)==1,"dungeon prep");
        dungeon.dispatch.executeDay=after.Today+3;
        after=after.TurnRoundtrip();
        city=after.districtEvents.At(after.playerTeams.BaseCity);
        dungeon=city.entries.First(a=>a.kind==DistrictKind.Dungeon);
        Check(dungeon.dispatch.Left(after.Today)==1,"legacy dungeon prep");
        Check(after.SpeedDispatch(city,dungeon) &&
            !after.SpeedDispatch(city,dungeon),"single-turn dungeon");
        for(int floors=3;floors<=7;floors++)
        {
            var probe=new DistrictIncident{kind=DistrictKind.Dungeon,floors=floors};
            var order=new DistrictOrder{goal=probe};
            order.Schedule(30);
            Check(order.executeDay==31,"all depths "+floors);
        }
        Check(after.ExecuteDispatch(city,dungeon,false),"start dungeon");
        Finish(after,dungeon);
        Check(dungeon.dungeon.AttemptsUsed==1 && !after.Respond(city,dungeon,false,false),"one floor per day");
        var restored=after.TurnRoundtrip();
        Check(restored.districtEvents.At(restored.playerTeams.BaseCity).entries.Any(d=>d.dungeon?.AttemptsUsed==1),"save dungeon");
        restored.TestDistrictSiege();
        Debug.Log("PASS patrol, priority, cost, initial guard, interrupted gathering, resumed battle, dungeon and save");
    }

    private void TestDistrictSiege()
    {
        var origin=playerTeams.BaseCity;
        var target=ProceduralWorldGenerator.AdjacentDistricts(world,origin)
            .Select(i=>world.regionCities[i]).First(c=>c.ownerFactionId!=origin.ownerFactionId);
        var source=CityGuard(origin);
        var defenders=CityGuard(target);
        var lord=origin.ownerFactionId;
        source.faction.SetRelation(target.ownerFactionId,FactionRelation.Enemy);
        defenders.faction.SetRelation(lord,FactionRelation.Enemy);
        while(defenders.Members.Count>0) defenders.RemoveUnitAt(0);
        while(defenders.Characters.Count>0) defenders.RemoveCharacterAt(0);
        var recruit=UnitRegistry.Units.First(u=>u.rank==1).Copy();
        recruit.formationCount=1;
        defenders.TryAddUnit(recruit);
        var elite=UnitRegistry.CreateInstance("human_battle_angel");
        elite.formationCount=elite.maxFormationCount;
        if(!source.TryAddUnit(elite)) throw new Exception("Test siege full");
        var board=districtEvents.At(origin);
        board.orders.Clear();
        var war=NewDistrictIncident(DistrictKind.War,77,1,1);
        war.targetCity=target;
        war.name="攻城测试";
        board.Add(war,new System.Random(11));
        board.orders.Add(new DistrictOrder{lord=lord,goal=war,units={elite}});
        if(target.ownerFactionId==lord || !BeginNextTurn() || target.ownerFactionId!=lord ||
           source.Members.Contains(elite) || !CityGuard(target).Members.Contains(elite) ||
           mapWarbands.Count(a=>a.homeLocation==target)!=1)
            throw new Exception("District siege failed");
        Debug.Log("PASS announced siege, conquest and actual garrison transfer");
    }

    internal void TestDistricts()
    {
        void Check(bool ok,string label) { if (!ok) throw new Exception("District check failed "+label); }
        int min=100,max=0,lakes=0, gemMaps=0,relicMaps=0,boosted=0,plots=0;
        var outputs=new System.Collections.Generic.List<double>();
        for(int seed=0;seed<60;seed++)
        {
            var w=ProceduralWorldGenerator.GenerateLayout(new WorldGenerationSettings {seed=seed,settlementCount=seed+6});
            Check(ProceduralWorldGenerator.HasDistricts(w) && w.regionCities.Count==Math.Min(64,seed+6),"count");
            var connected=new System.Collections.Generic.HashSet<int>{0};
            var queue=new System.Collections.Generic.Queue<int>();
            queue.Enqueue(0);
            while(queue.Count>0)
                foreach(int next in ProceduralWorldGenerator.AdjacentDistricts(w,w.regionCities[queue.Dequeue()]))
                    if(connected.Add(next)) queue.Enqueue(next);
            Check(connected.Count==w.regionCities.Count,"disconnected world "+seed);
            int gems=0,relics=0;
            foreach(var c in w.regionCities)
            {
                var opening=OpeningPlots(w,c);
                int amount=0;
                foreach(var b in opening)
                    for(int i=0;i<4;i++) amount+=LandIndustry.YieldHundredths(b.kind,1,1,i,LandIndustry.Feature(w,b.Tile)==b.kind,0);
                outputs.Add(amount/200.0);
                var tiles=ProceduralWorldGenerator.Plots(w,c).ToList();
                min=Math.Min(min,tiles.Count); max=Math.Max(max,tiles.Count);
                Check(tiles.Count>=5 && tiles.Count<=20 && tiles.Contains(c.tile),"size "+seed);
                var land=tiles.Where(p=>!ProceduralWorldGenerator.IsWater(w.terrain[p.y*w.width+p.x])).ToList();
                lakes+=tiles.Count-land.Count;
                var seen=new System.Collections.Generic.List<Vector2Int>{c.tile};
                for(int i=0;i<seen.Count;i++)
                    foreach(var d in ProceduralWorldGenerator.GetRegionNeighbors(seen[i].x))
                        if(land.Contains(seen[i]+d) && !seen.Contains(seen[i]+d)) seen.Add(seen[i]+d);
                Check(seen.Count==land.Count,"land "+seed+" "+c.tile);
                foreach(var p in tiles.Where(p=>p!=c.tile))
                {
                    var feature=LandIndustry.Feature(w,p);
                    plots++;
                    if(feature==CityBuildingKind.GemWorks) gems++;
                    else if(feature==CityBuildingKind.RelicWorks) relics++;
                    else if(feature!=null && !LandIndustry.RequiresFeature(feature.Value)) boosted++;
                    foreach(var plan in CityBuildingPlan.All.Where(a=>LandIndustry.RequiresFeature(a.kind)))
                        Check(CityBuilding.CanPlace(w,c,plan,p)==(feature==plan.kind),"special terrain");
                    Check(CityBuildingPlan.All.Any(plan=>plan.Available(true) && plan.Industry && CityBuilding.CanPlace(w,c,plan,p)),"buildable");
                }
            }
            if (gems>0) gemMaps++;
            if (relics>0) relicMaps++;
        }
        var demand=new System.Collections.Generic.List<int>();
        foreach (SettlementRace race in Enum.GetValues(typeof(SettlementRace)))
        {
            var pool=Fealty.Pool(race);
            for (int a=0;a<pool.Count;a++)
                for (int b=a+1;b<pool.Count;b++)
                    demand.Add(3*pool[a].materialRequirements.Concat(pool[b].materialRequirements).Sum(m=>m.amount));
        }
        Check(gemMaps==60 && relicMaps==60,"special land distribution");
        Debug.Log($"PASS {outputs.Count} potential bases, {outputs.Average():F2}/turn vs {demand.Count} levy pairs {demand.Average():F2}/turn = {100*outputs.Average()/demand.Average():F1}% budget. Gem maps {gemMaps}, ruins {relicMaps}, bonus {boosted}/{plots}");

        foreach(var plan in CityBuildingPlan.All)
            Check(plan==CityBuildingPlan.All[(int)plan.kind] && plan.TerrainText(true).Length>0,"plan "+plan.kind);
        Debug.Log($"PASS 60 district maps, connected land and cities, {min}-{max} plots, {lakes} lakes");
        CreateWorld();
        var view=new Rect(0,0,1440,810);
        foreach (var p in ProceduralWorldGenerator.Plots(world,playerTeams.BaseCity))
        {
            SelectLocationAt(TileToMapPoint(p,GetMapRect(view)),view);
            Check(selectedLocation==playerTeams.BaseCity && selectedPlot==p,"click "+p);
        }
        ClearMapSelection();
        Check(DistrictMode && activeTeam==playerTeams.Base && !playerTeams.CanCreateTeam(activeTeam) &&
            activeTeam.Bag==inventory && playerTeams.Teams.Count==1,"player garrison");
        var home=playerTeams.BaseCity;
        Check(playerTeams.Recruit(activeTeam,UnitRegistry.CreateInstance("human_militia"))==activeTeam,"recruit");
        Check(tavernSystems.Count==0 && visitors.slots[0]!=null,"visitors replace tavern");
        var allocated=estate.Select(l=>l.tile).ToList();
        Check(estate.Count==(ProceduralWorldGenerator.Plots(world,home).Count()>=12?3:2) && estate.All(l=>
            CityBuilding.InRegion(world,home,l.tile) && l.CanExistOn(world.terrain[l.tile.y*world.width+l.tile.x]) &&
            !home.buildings.Contains(l.building) && IsEstatePlot(l) && LocationFaction(l)==FactionRegistry.Player &&
            !CityBuilding.CanPlace(world,home,l.building.Plan,l.tile) && home.project?.Tile!=l.tile),"player land");
        var card=districtEvents.At(home);
        Check(card.Count(DistrictKind.Resource)>=3 && card.Count(DistrictKind.Dungeon)<=1,"daily");
        var copy=TurnRoundtrip();
        Check(allocated.SequenceEqual(copy.estate.Select(l=>l.tile)) && copy.estate.All(l=>
            l.building.marker==l && l.building.city==copy.playerTeams.BaseCity),"estate save");
        var other=copy.districtEvents.At(copy.playerTeams.BaseCity);
        Check(ProceduralWorldGenerator.HasDistricts(copy.world) && copy.playerTeams.TeamCapacity==0,"saved mode");
        Check(other.entries.Select(n=>(n.seed,n.column,n.row,n.Node?.maxReserve)).SequenceEqual(
            card.entries.Select(n=>(n.seed,n.column,n.row,n.Node?.maxReserve))),"same day");
        // 模拟已有地区地图首次升级。已规划工程和已建设施不允许被覆盖。
        copy.world.locations.RemoveAll(IsEstatePlot);
        var reserved=copy.playerTeams.BaseCity.project?.Tile;
        var occupied=copy.world.locations.Select(l=>l.tile).ToList();
        copy=copy.TurnRoundtrip();
        Check(copy.estate.Count>0 && copy.estate.All(l=>l.tile!=reserved && !occupied.Contains(l.tile)),
            "upgrade existing district");
        Check(copy.SwearOath(copy.playerTeams.BaseCity),"oath");
        var army=copy.mapWarbands.First(a=>a.homeLocation==copy.playerTeams.BaseCity && a.isGarrison);
        var unit=army.Members.First(u=>copy.CanLend(army,u));
        Check(copy.BorrowStack(copy.playerTeams.BaseCity,army,unit,copy.activeTeam),"borrow");
        Debug.Log("PASS garrison recruitment, loan and exploration reload");
        var sim=gameObject.AddComponent<GamePlaceholder>();
        sim.CreateWorld();
        int CountStock(GamePlaceholder game) => game.industries.Sum(a=>a.stock.Sum(s=>s.quantity));
        Check(sim.industries.Count==sim.estate.Count && sim.industries.Count>0,"opening industries");
        int orders=0, wars=0, claims=0;
        var eventsFound=new System.Collections.Generic.HashSet<DistrictKind>();
        for(int i=0;i<60;i++)
        {
            foreach(var agenda in sim.districtEvents.cities)
            {
                orders+=agenda.orders.Count(o=>o.started==sim.Today);
                wars+=agenda.orders.Count(o=>o.goal.kind==DistrictKind.War && o.started==sim.Today);
                Check(!sim.Threats(agenda.city).Any(o=>o.Left(sim.Today)==0) || agenda.orders.Count==0,"defense only");
                Check(agenda.orders.All(o=>o.executeDay==o.started+o.goal.PreparationTurns && o.executeDay>=sim.Today),"execution day");
                foreach(var incident in agenda.entries) eventsFound.Add(incident.kind);
                Check(agenda.orders.All(o=>agenda.entries.Contains(o.goal) && o.goal.Available),"valid preview");
                var practiceTarget=agenda.entries.FirstOrDefault(e=>e.kind==DistrictKind.Patrol && !e.elite && agenda.Plan(e)==null);
                Check(practiceTarget!=null && agenda.Plan(practiceTarget)==null,"practice patrol");
                var members=agenda.orders.SelectMany(p=>p.units).ToList();
                var heroes=agenda.orders.SelectMany(p=>p.heroes).ToList();
                Check(members.Distinct().Count()==members.Count && heroes.Distinct().Count()==heroes.Count,"one assignment");
                Check(agenda.entries.Select(e=>(e.column,e.row)).Distinct().Count()==agenda.entries.Count &&
                    agenda.entries.All(e=>e.column>=5 && e.column<10 && e.row>=0 && e.row<10),"unique hexes");
                Check(agenda.orders.All(p=>p.goal.owner!=Claim.Player),"no player target");
            }
            var planned=sim.districtEvents.cities.SelectMany(c=>c.orders)
                .Where(p=>p.Left(sim.Today)==0 && p.goal.Node!=null && !p.goal.Combat).Select(p=>p.goal).ToList();
            var waiting=sim.districtEvents.cities.SelectMany(c=>c.orders).Where(p=>p.Left(sim.Today)>0 && p.goal.Node!=null && !p.goal.Combat).ToArray();
            var bounds=sim.OpeningBatchBounds();
            int oldStock=CountStock(sim);
            Check(sim.BeginNextTurn(),"advance "+i);
            Check(planned.All(e=>e.owner==Claim.City),"announced unguarded claims");
            Check(waiting.All(p=>p.goal.owner==Claim.Free),"no early claims");
            claims+=planned.Count;
            if((i+1)%7==0) Check(sim.playerTeams.BaseCity.marketGoods.Any(g=>
                g.definitionId==ItemRegistry.EventPriorityScroll && g.Tradable && g.quantity==1),"scroll supply");
            Check(CountStock(sim)-oldStock>=bounds.min && CountStock(sim)-oldStock<=bounds.max,"estate supply "+i);
            Check(sim.estate.All(l=>sim.playerTeams.BaseCity.project?.Tile!=l.tile),"reserved estate "+i);
            Check(sim.guilds.offices.SelectMany(g=>g.board).All(o=>o.goal!=GuildGoal.Journey || o.title=="并肩远征"),"wild guild offer");
            Check(sim.activities.next!=SeasonEvent.None,"event");
            Check(sim.adventureSites.Count==4,"landmarks "+i);
            Check(sim.mapWarbands.All(b=>b.isGarrison) && sim.world.regionCities.All(c=>sim.mapWarbands.Count(b=>b.homeLocation==c)==1),"forces "+i);
            Check(sim.world.locations.All(l=>l.IsSettlement||l.building!=null||l.construction!=null||
                l.site!=null&&AdventureSite.IsWonder(l.site.kind)),"wild spawns "+i);
        }
        int accrued=CountStock(sim);
        sim=sim.TurnRoundtrip();
        Check(orders>0 && claims>0 && eventsFound.Count>=5,"scheduled city actions");
        Debug.Log($"PASS {orders} published orders, {claims} uncontested claims, {wars} sieges, weekly scroll supply");
        Check(CountStock(sim)==accrued && sim.HarvestIndustries()==accrued && sim.HarvestIndustries()==0,"saved harvest");
        Debug.Log($"PASS 60 turns accrued {accrued}, initial industry {accrued/60f}/turn, reload and claim once");
        sim.TestIndustry();
        var built=sim.world.regionCities.SelectMany(c=>c.buildings).ToList();
        Check(sim.world.locations.Select(l=>l.tile).Distinct().Count()==sim.world.locations.Count,"occupied plots");
        Check(built.Any(b=>b.Plan.DistrictOnly) && built.All(b=>CityBuilding.CanPlace(sim.world,b.city,b.Plan,b.Tile,b.marker)),"construction");
        Debug.Log($"PASS 60 turns, {built.Count} buildings, {sim.mapWarbands.Count} garrisons");
    }

    internal void TestTurnIntegration()
    {
        void Check(bool ok,string why) { if(!ok) throw new Exception("Integration failed "+why); }
        CreateWorld();
        var city=playerTeams.BaseCity;
        var board=districtEvents.At(city);
        var h=CharacterRegistry.CreateRandomProfessionInstance(UnitRace.Human,2,new System.Random(43),"reserve");
        h.MarkDefeated();
        h.RecoverTurn();
        Check(!h.CanFight && h.health==(3*h.maxHealth+9)/10,"injury rest");
        h.RecoverTurn();
        Check(h.CanFight && h.health<h.maxHealth,"resume");
        playerTeams.Base.Characters.Add(h);
        var u=UnitRegistry.CreateInstance("human_militia");
        u.formationCount=5; u.injuredCount=7;
        Check(HealFormation(u)==4 && u.formationCount==9 && u.injuredCount==3,"wounds");
        Check(HealFormation(u)==3 && u.TotalUnitCount==12,"no resurrection");
        playerTeams.Base.Units.AddUnit(u);
        var office=guilds.offices.First(g=>g.kind==Guild.Knight);
        var job=guilds.Create(Guild.Knight,5,1);
        office.board.Add(job);
        guilds.Accept(office,job,inventory);
        var hunt=board.entries.Single(e=>e.guards==job.spec.enemy);
        Check(job.end==guilds.day+24 && RelatedTask(hunt)!=null && GuildHunt.Private(hunt.guards),"guild hunt");
        guilds.Remove(office,job);
        Check(!board.entries.Contains(hunt),"cancel hunt");
        Check(SwearOath(city),"loyalty");
        var pact=new ShortContract{kind=ShortKind.Camp,term=7};
        pact.Generate(new System.Random(31),SupplyPriority);
        fealty.temporary.Refresh(0,settings.seed,SupplyPriority,true);
        fealty.temporary.offers.Add(pact);
        cityInterfaceLocation=city;
        Check(SignShort(city,pact) && pact.camp!=null && pact.Deadline==7,"contract target");
        cityInterfaceLocation=null;
        Check(board.entries.Any(e=>e.guards?.camp==pact.camp && RelatedTask(e)!=null),"camp marker");
        var plan=board.orders.First();
        var funding=new CityAid{order=plan,kind=AidKind.Funds};
        int cash=gold;
        Check(PledgeAid(funding) && gold<cash && !PledgeAid(funding),"fund");
        ReturnAid(funding);
        Check(gold==cash,"refund");
        var sword=EquipmentRegistry.Find(Sword).CreateInstance().ToInventoryItem();
        inventory.Receive(sword);
        var weapon=new CityAid{order=plan,kind=AidKind.Arms,equipment=sword};
        Check(PledgeAid(weapon) && !inventory.ContainsItem(sword),"supply");
        ReturnAid(weapon);
        Check(inventory.ContainsItem(sword) && sword.quantity==1,"refund item");
        var join=new CityAid{order=plan,kind=AidKind.Attack,soldiers=u};
        Check(PledgeAid(join) && AssignedUnit(u),"join");
        ReturnAid(join);
        Check(PledgeAid(new CityAid{order=plan,kind=AidKind.Hero,hero=h}) && AssignedHero(h),"hero");
        var copy=TurnRoundtrip();
        Check(copy.ledger.aid.Single().order==copy.districtEvents.At(copy.playerTeams.BaseCity).orders.First(),"aid saved");
        int due=copy.ledger.aid.Single().order.executeDay;
        while(copy.Today<due) Check(copy.BeginNextTurn() && copy.ledger.aid.Count==1,"carry aid");
        Check(copy.BeginNextTurn() && copy.ledger.aid.Count==0 && copy.ledger.lastDay==due &&
            copy.ledger.summary.Any(row=>row.Contains("英雄支援")),"settled once");
        copy.TestDefenseAndEvents();
        var a=new WorldActivities{rng=new System.Random(27)};
        var all=new System.Collections.Generic.HashSet<SeasonEvent>();
        for(int i=0;i<10;i++) {a.Schedule(i,true); all.Add(a.next);}
        Check(all.Count==10,"all events");
        Debug.Log("PASS injury, recovery, guild hunt, task markers, contract, four aid types, refund, saved settlement and ten events");
    }

    private void TestDefenseAndEvents()
    {
        void Check(bool ok,string why) { if(!ok) throw new Exception("Defense failed "+why); }
        var city=playerTeams.BaseCity;
        var local=districtEvents.At(city);
        var origin=ProceduralWorldGenerator.AdjacentDistricts(world,city).Select(i=>world.regionCities[i]).First();
        var enemy=districtEvents.At(origin);
        var src=CityGuard(origin);
        var guard=CityGuard(city);
        src.faction.SetRelation(city.ownerFactionId,FactionRelation.Enemy);
        guard.faction.SetRelation(origin.ownerFactionId,FactionRelation.Enemy);
        var e=NewDistrictIncident(DistrictKind.War,2026,1,1);
        e.targetCity=city;
        e.name="进攻"+city.name;
        enemy.Add(e,new System.Random(24));
        var enemyUnit=src.Members.First(u=>u.formationCount>0);
        enemyUnit.formationCount=1;
        enemy.orders.Clear();
        var o=new DistrictOrder{goal=e,lord=src.faction.id,units={enemyUnit}};
        enemy.orders.Add(o);
        var u=playerTeams.Base.Units.Members.First();
        var ally=new CityAid{order=o,soldiers=u,kind=AidKind.Defend,defense=true};
        Check(PledgeAid(ally),"join defense");
        var quest=guilds.Create(Guild.Explorer,5,2);
        var office=guilds.offices.First(g=>g.kind==Guild.Explorer);
        office.board.Add(quest);
        guilds.Accept(office,quest,inventory);
        Check(RelatedTask(e)!=null && quest.title=="并肩远征","aid task");
        Check(BeginNextTurn() && ledger.aid.Count==0 && ledger.summary.Any(r=>r.Contains("协助防守")) &&
              quest.done==1 && city.ownerFactionId==guard.faction.id,"defense result");
        var old=districtEvents.At(city).orders.First();
        int coins=gold;
        Check(PledgeAid(new CityAid{order=old,kind=AidKind.Funds}),"payment");
        local.orders.Remove(old);
        RunDistrictOrders();
        Check(gold==coins && ledger.aid.Count==0,"refund canceled plan");
        activities.current=SeasonEvent.Invasion;
        activities.ends=BuildingDay+20;
        PublishDistrictEvents(false);
        Check(local.entries.Any(x=>x.name.Contains("裂隙卫队")),"invasion appeared");
        activities.current=SeasonEvent.Beasts;
        PublishDistrictEvents(false);
        Check(local.entries.Count(x=>x.kind==DistrictKind.Beast)>=2,"beasts");
        Debug.Log("PASS allied defense, joint commission, invalidated pledge refund, invasion and beast waves");
    }

    internal void TestTurns()
    {
        void Check(bool ok,string label) { if (!ok) throw new Exception("Turn check failed "+label); }
        CreateWorld();
        var home=playerTeams.BaseCity;
        Check(Today==1 && !Teaching && PracticeState==null && home!=null && activeTeam.currentTile==home.tile &&
            playerTeams.AtBase(activeTeam) && IsPlayerAtLocation(home),"start at home");
        Check(!TryMovePlayerTo(home.tile+Vector2Int.one) && !activeTeam.isMoving,"movement");
        var smith=blacksmithWorkshop.Artisan;
        smith.trait=default;
        Check(playerTeams.Teams.Sum(t=>t.Characters.CraftsmanCount)==1,"single worker");
        foreach (BlacksmithFunction station in Enum.GetValues(typeof(BlacksmithFunction)))
            Check(blacksmithWorkshop.DailyCapacity(station)==240 && blacksmithWorkshop.NextWorker(station)==smith,"capacity "+station);
        var forge=BlacksmithFunction.Forging;
        var sword=EquipmentRegistry.Find(Sword);
        void Supply(int sets)
        {
            foreach (var req in sword.materialRequirements)
            {
                var item=ItemRegistry.CreateInstance(req.id);
                item.SetQuality(ItemQuality.Normal);
                inventory.Receive(item.ToInventoryItem(sets*req.amount));
            }
        }
        Supply(30);
        for(int i=0;i<25;i++)
            Check(blacksmithWorkshop.TryEnqueueBlueprint(forge,sword,inventory,out var why),why+" #"+i);
        var q=blacksmithWorkshop.GetQueue(forge);
        Check(q.Count==25 && q[0].durationSeconds==10 && q[0].elapsedSeconds==0,"queued");
        blacksmithWorkshop.SetOptions(Sword,new CraftOptions(true,0));
        Check(blacksmithWorkshop.GetBlueprintDurationSeconds(forge,sword,inventory)==20,"precise");
        blacksmithWorkshop.SetOptions(Sword,default);
        var tool=visitors;
        var forSale=sword.CreateInstance().ToInventoryItem();
        inventory.Receive(forSale);
        CancelVisit(tool.slots[0]);
        Check(tool.slots[0]==null,"no real-time requests");
        craftBlessing.AddCharge(BlessingKind.Luck,100);
        Check(craftBlessing.TryActivateLuck(),"luck");
        Check(BeginNextTurn() && q.Count==1 && q[0].elapsedSeconds==0 && Today==2 &&
            craftBlessing.LuckTurns==0 && tool.slots[0]!=null && smith.productionExperience>0,"first turn");
        CancelVisit(tool.slots[0]);
        Check(tool.slots[0]==null,"no same-day customer");
        q[0].durationSeconds=385;
        Check(BeginNextTurn() && q.Count==1 && q[0].elapsedSeconds==240 && tool.slots[0]!=null,"carry");
        var g=TurnRoundtrip();
        Check(g.Today==3 && g.blacksmithWorkshop.GetQueue(forge).Single().elapsedSeconds==240 &&
            g.visitors.slots[0]!=null && g.blacksmithWorkshop.Artisan==g.activeTeam.Characters.SelectedCraftsman,"roundtrip");
        var visit=g.visitors.slots[0]=new Visitor{rate=100,lines=new(){new VisitorLine{id=sword.id,amount=1}}};
        int cash=g.gold;
        g.DeliverVisit(visit,EquipmentQuality.Holy,false,false);
        Check(g.gold>cash && g.visitors.slots[0]==null && g.BeginNextTurn() && g.blacksmithWorkshop.GetQueue(forge).Count==0,"sale and completion");
        for (int i=1;i<=4;i++)
        {
            int money=100000;
            Check(g.playerTeams.TechnologyTree.Research(Technology.Forging,ref money) &&
                g.blacksmithWorkshop.DailyCapacity(forge)==240+120*i &&
                g.blacksmithWorkshop.DailyCapacity(BlacksmithFunction.Crafting)==240,"tech "+i);
        }
        Debug.Log("PASS turn start, stock, sale, 25-job FIFO, partial save, blessings, capacity research");
        // 独立开局，在第 1 天签署两份契约，不依赖生产测试的时间和物资。
        g=gameObject.AddComponent<GamePlaceholder>();
        g.CreateWorld();
        Check(g.gold==5000 && g.DistrictMode && g.playerTeams.Base.Characters.CraftsmanCount==1 &&
            g.playerTeams.Base.CombatCount==0 && !g.guildHall,"ignore stale scenario");
        Check(g.Today==1 && g.SwearOath(g.playerTeams.BaseCity),"swear on day one");
        foreach(var req in sword.materialRequirements)
        {
            var stock=ItemRegistry.CreateInstance(req.id);
            stock.SetQuality(ItemQuality.Normal);
            g.inventory.Receive(stock.ToInventoryItem(req.amount));
        }
        int start=g.Today, initial=(int)g.fealty.Credit;
        var levy=new ShortContract {kind=ShortKind.Levy};
        levy.Generate(new System.Random(25),g.SupplyPriority);
        g.cityInterfaceLocation=g.playerTeams.BaseCity;
        var board=g.fealty.temporary;
        board.Refresh(g.BuildingDay,g.settings.seed,g.SupplyPriority);
        board.offers.Add(levy);
        Check(g.SignShort(g.cityInterfaceLocation,levy),"sign temporary contract");
        g.cityInterfaceLocation=null;
        int daily=120+levy.Income;
        var part=g.fealty.Find(0).orders.First();
        part.recipe=Sword;
        part.required=1;
        foreach(var gear in g.inventory.GetItems().Where(it=>it.equipment!=null)) gear.equipment.isLocked=true;
        for(int i=0;i<9;i++) Check(g.BeginNextTurn() && g.pendingPactDay==0,"early "+i);
        Check(g.Today==start+9,"last work day");
        Check(g.blacksmithWorkshop.TryEnqueueBlueprint(forge,sword,g.inventory,out var reason),reason);
        var beforeHold=g.industries.Sum(a=>a.stock.Sum(s=>s.quantity));
        Check(g.BeginNextTurn() && g.pendingPactDay==start+9 && !g.BeginNextTurn() &&
            g.fealty.Credit==initial+9*daily,"hold before payment");
        var h=g.TurnRoundtrip();
        Check(h.industries.Sum(a=>a.stock.Sum(s=>s.quantity))==beforeHold,"no estate output before pact confirmation");
        var contract=h.fealty.Find(0);
        var line=contract.orders.First();
        Check(h.pendingPactDay==start+9 && h.SupplyCount(line,EquipmentQuality.Holy)==1,"last day output");
        Check(h.SupplyLord(null,line,EquipmentQuality.Holy)==1 && h.SupplyLord(null,line,EquipmentQuality.Holy)==0,"deliver once");
        levy=h.fealty.temporary.active.Single();
        Check(levy.Deadline==h.pendingPactDay && levy.paidDays==9,"temporary contract handoff");
        for(int i=0;i<2;i++)
        {
            var resource=ItemRegistry.CreateInstance(levy.materials[i]);
            resource.SetQuality(ItemQuality.Normal);
            h.inventory.Receive(resource.ToInventoryItem(50));
            Check(h.SubmitLevy(null,levy,i)==50 && h.SubmitLevy(null,levy,i)==0,"levy only once");
        }
        Check(levy.Completed,"temporary reward");
        int expected=initial+10*daily-contract.Penalty;
        var gain=h.OpeningBatchBounds();
        h.CompleteTurn();
        int supply=h.industries.Sum(a=>a.stock.Sum(s=>s.quantity))-beforeHold;
        Check(gain.min>0 && supply>=gain.min && supply<=gain.max,"one estate delivery after confirmation");
        Check(h.Today==start+10 && h.pendingPactDay==0 && h.fealty.Credit==expected &&
            contract.deadline==start+19,"confirmation");
        int following=h.fealty.DailyTotal;
        Check(h.BeginNextTurn() && h.fealty.Credit==expected+following,"no double charge");
        Debug.Log("PASS day 10 output, pending delivery save, day 11 long and temporary contracts and continuing income");
        if (File.Exists("prior.bin"))
        {
            var archive=gameObject.AddComponent<GamePlaceholder>();
            using var prior=File.OpenRead("prior.bin");
            new Session(new BinaryReader(prior)).Apply(archive);
            var oldPlan=archive.districtEvents.cities.SelectMany(b=>b.orders).First();
            Check(oldPlan.Left(archive.Today)==0 && archive.BeginNextTurn(),"prior district order");
            Debug.Log("PASS prior single-turn district archive");
        }
        if (File.Exists("oldloan.bin"))
        {
            var old=gameObject.AddComponent<GamePlaceholder>();
            using var file=File.OpenRead("oldloan.bin");
            new Session(new BinaryReader(file)).Apply(old);
            Check(old.pendingPactDay==0 && !old.Teaching && old.blacksmithWorkshop.Artisan!=null &&
                old.playerTeams.Teams.Sum(t=>t.Characters.CraftsmanCount)==1, "legacy migration");
            Check(old.TurnRoundtrip().Today==old.Today, "converted save");
            Debug.Log("PASS legacy archive migration and resave");
        }
    }
}
