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
            root.AddComponent<GamePlaceholder>().TestVisitorDesk();
            root.AddComponent<GamePlaceholder>().TestVisitorChoiceAndQueue();
            root.AddComponent<GamePlaceholder>().TestTaskDemandAndSkillReset();
            root.AddComponent<GamePlaceholder>().TestMergedStations();
            root.AddComponent<GamePlaceholder>().TestDistricts();
            root.AddComponent<GamePlaceholder>().TestDistrictVisits();
            root.AddComponent<GamePlaceholder>().TestFacilities();
            root.AddComponent<GamePlaceholder>().TestDispatchDates();
            root.AddComponent<GamePlaceholder>().TestDistrictResponses();
            root.AddComponent<GamePlaceholder>().TestLordHall();
            root.AddComponent<GamePlaceholder>().TestTurnIntegration();
            root.AddComponent<GamePlaceholder>().TestTurns();
            root.AddComponent<GamePlaceholder>().TestTeamShowcase();
            root.AddComponent<GamePlaceholder>().TestOldQualitySave();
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

    internal void TestTaskDemandAndSkillReset()
    {
        void Check(bool ok,string hint){if(!ok) throw new Exception("Forge and skills: "+hint);}
        CreateWorld(lesson:true);
        var visitor=StarterGuest;
        var gear=visitor.lines[0].Gear;
        RefreshTaskDemand();
        Check(!TaskFilterActive && taskPlans.Count==0,"unaccepted visitor");
        Check(AcceptVisit(visitor),"accept hero");
        RefreshTaskDemand();
        bool Marked()=>taskPlans.Keys.ToHashSet().SetEquals(new[]{gear.id}) && taskMaterials.SetEquals(gear.materialRequirements.Select(p=>p.id));
        var plans=EquipmentRegistry.Definitions.ToList();
        CraftFilters(false,plans,null);
        Check(TaskFilterActive && Marked() && plans.Count==1 && plans[0].id==gear.id,"default only needed blueprints");
        taskFilter=false;
        plans=EquipmentRegistry.Definitions.ToList();
        CraftFilters(false,plans,null);
        Check(plans.Count>1 && Marked(),"filter independent of material badge");
        taskFilter=null;
        var demand=new Fealty.Supply{recipe=gear.id,exact=true,required=3,delivered=2};
        var pact=new Fealty.Contract{orders={demand}};
        fealty.Contracts.Add(pact);
        RefreshTaskDemand();
        Check(Marked() && taskPlans[gear.id]==1+visitor.lines[0].Left,"combined order counts");
        visitors.Remove(visitor);
        RefreshTaskDemand();
        Check(Marked() && taskPlans[gear.id]==1,"partially delivered contract");
        demand.delivered=3;
        RefreshTaskDemand();
        Check(!TaskFilterActive && taskMaterials.Count==0,"finished contract");
        var temp=new ShortContract();
        temp.delivery.orders.Add(new Fealty.Supply{recipe=gear.id,required=5});
        fealty.temporary.active.Add(temp);
        RefreshTaskDemand();
        Check(taskPlans.Keys.ToHashSet().SetEquals(EquipmentRegistry.Definitions.Where(d=>d.rank==gear.rank && d.category==gear.category).Select(d=>d.id)),
            "temporary contract by category");
        fealty.temporary.active.Remove(temp);
        var guild=new GuildOrder{goal=GuildGoal.Arms,accepted=true,end=guilds.day+1,target=2};
        guild.spec.recipes=new[]{gear.id};
        guilds.offices[0].board.Add(guild);
        RefreshTaskDemand();
        Check(Marked() && taskPlans[gear.id]==2,"guild equipment order");
        guild.goal=GuildGoal.Forged;
        RefreshTaskDemand();
        Check(Marked() && taskPlans[gear.id]==2,"guild production order");
        guild.goal=GuildGoal.Repeat;
        guild.Step(1,gear.id);
        RefreshTaskDemand();
        Check(Marked() && taskPlans[gear.id]==1,"repeated recipe progress");
        guild.done=guild.target;
        RefreshTaskDemand();
        Check(taskPlans.Count==0 && taskMaterials.Count==0,"no stale demands");

        var primary=gear.CreateInstance();
        primary.SetQuality(EquipmentQuality.Fine);
        inventory.Receive(primary.ToInventoryItem());
        var requestLine=new VisitorLine{id=gear.id,amount=2,delivered=1,quality=EquipmentQuality.Fine};
        var unmet=new VisitorLine{id=EquipmentRegistry.Definitions.First(d=>d.id!=gear.id).id,amount=1};
        var sample=new Visitor{lines={requestLine,unmet}};
        visitorStock=inventory.GetItems();
        Check(VisitLineReady(requestLine) && !VisitLineReady(unmet) && !VisitReady(sample),"individual checks");
        primary.isLocked=true;
        RefreshRecipeStock();
        Check(!VisitLineReady(requestLine) && recipeStock[gear.id]==1,"locked gear counts as held only");
        primary.isLocked=false;
        unmet.delivered=1;
        Check(VisitReady(sample),"completed and deliverable lines");

        var worker=selectedCraftsman;
        worker.scrollSkillPoints=12;
        var branches=ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Forging).branches;
        foreach(var line in branches.Where(b=>b.nodes[0].IsBase))
            foreach(var node in line.nodes)
                Check(ArtisanGrowth.RequiredLevel(node,1)==3*node.tier-2,"forge level "+node.id);
        var nodes=branches.First(b=>b.id=="forging").nodes;
        int points=ArtisanGrowth.Points(worker);
        BeginSkillSession();
        worker.level=3;
        Check(!LearnArtisanSkill(nodes[1].id),"second tier before level 4");
        worker.level=4;
        Check(LearnArtisanSkill(nodes[1].id) && !LearnArtisanSkill(nodes[2].id),"second tier at level 4");
        SelectArtisanPage(ProductionSkillTreeType.Gathering);
        Check(LearnArtisanSkill(ArtisanGrowth.Treasure) && LearnArtisanSkill(ArtisanGrowth.Treasure) &&
            ArtisanGrowth.Points(worker)==points-3,"three points spent across pages");
        UndoArtisanSkills();
        Check(SkillLevel(nodes[0])>0 && SkillLevel(nodes[1])==0 && worker.GetSkillLevel(ArtisanGrowth.Treasure,SkillType.Production)==0 &&
            ArtisanGrowth.Points(worker)==points,"all points refunded");
        Check(LearnArtisanSkill(ArtisanGrowth.Treasure),"learn in previous session");
        BeginSkillSession();
        Check(LearnArtisanSkill(ArtisanGrowth.Treasure),"upgrade");
        UndoArtisanSkills();
        UndoArtisanSkills();
        Check(worker.GetSkillLevel(ArtisanGrowth.Treasure,SkillType.Production)==1 && ArtisanGrowth.Points(worker)==points-1,"keep previous session");
        int stocked=industries.Sum(a=>a.stock.Sum(s=>s.quantity));
        CollectHarvest();
        Check(stocked>0 && harvestReceipt.stock.Sum(s=>s.quantity)==stocked && industries.All(a=>a.stock.Count==0),
            "harvest receipt matches entire yield");
        Debug.Log("PASS task forge filter, materials, accepted visitors, contracts, guilds, skill gates, undo and harvest");
    }

    internal void TestVisitorChoiceAndQueue()
    {
        void Check(bool ok,string hint){if(!ok) throw new Exception("Visitor or queue: "+hint);}
        CreateWorld(lesson:true);
        var order=StarterGuest;
        var recipe=order.lines.Single().Gear;
        const BlacksmithFunction forge=BlacksmithFunction.Forging;
        var shop=blacksmithWorkshop;
        Check(!TutorialGuide.Enabled && AcceptVisit(order),"first guest");
        Check(shop.TryEnqueueBlueprint(forge,recipe,inventory,out var why),why);
        shop.ExecuteQueue(forge,inventory);
        var product=inventory.GetItems().First(x=>VisitLineFor(order,x)!=null);
        int cash=gold;
        var preview=PreviewVisit(order);
        int charge=craftBlessing.ChargeFor(BlessingKind.Abundance);
        var pick=new System.Collections.Generic.Dictionary<InventoryItem,int>{{product,1}};
        DeliverVisit(order,EquipmentQuality.Holy,true,selected:pick);
        Check(order.AwaitingRecruitment && order.held.Count==1 && visitors.accepted.Contains(order) &&
            gold==cash && craftBlessing.ChargeFor(BlessingKind.Abundance)==charge &&
            !playerTeams.Base.Characters.Members.Contains(order.hero),"no reward before manual choice");
        InspectVisit(order);
        BackFromVisit();
        Check(selectedRequest==null && order.AwaitingRecruitment,"postpone");
        var copy=TurnRoundtrip();
        var pending=copy.visitors.slots[0];
        Check(pending.AwaitingRecruitment && copy.visitors.accepted.Contains(pending),"pending after load");
        var quote=copy.PreviewVisit(pending);
        copy.SettleVisit(pending,quote,true);
        copy.SettleVisit(pending,quote,false);
        Check(copy.gold==cash+preview.quote && copy.visitors.slots[0]==null &&
            copy.playerTeams.Base.Characters.Members.Contains(pending.hero) &&
            pending.hero.equipmentSlots[pending.lines[0].heroSlot].equippedItem==pending.held[0].equipment,"recruit, equip and pay once");
        SettleVisit(order,preview,false);
        SettleVisit(order,preview,true);
        Check(gold==cash+preview.quote && visitors.slots[0]==null &&
            !playerTeams.Base.Characters.Members.Contains(order.hero),"cash without recruit");

        var walkIn=visitors.slots[0]=NewVisit(new System.Random(761),VisitorType.Hero);
        walkIn.lines.Clear();
        walkIn.lines.Add(new VisitorLine{id=recipe.id,amount=2,heroSlot=order.lines[0].heroSlot});
        walkIn.hero=order.hero;
        for(int i=0;i<2;i++)
        {
            var spare=recipe.CreateInstance();
            spare.SetQuality(EquipmentQuality.Fine);
            inventory.Receive(spare.ToInventoryItem());
        }
        Check(AcceptVisit(walkIn),"second order");
        var sole=inventory.GetItems().First(x=>VisitLineFor(walkIn,x)!=null);
        pick.Clear();pick.Add(sole,1);
        DeliverVisit(walkIn,EquipmentQuality.Holy,true,selected:pick);
        Check(!walkIn.AwaitingRecruitment && walkIn.held.Count==1,"partial delivery");
        DeliverVisit(walkIn,EquipmentQuality.Excellent,false);
        Check(walkIn.AwaitingRecruitment && walkIn.held.Count==2,"auto hand in last item");
        SettleVisit(walkIn,PreviewVisit(walkIn),false);
        var direct=visitors.slots[0]=NewVisit(new System.Random(281),VisitorType.Hero);
        direct.hero=order.hero;
        direct.lines.Clear();
        direct.lines.Add(new VisitorLine{id=recipe.id,amount=1,heroSlot=order.lines[0].heroSlot});
        var piece=recipe.CreateInstance();
        piece.SetQuality(EquipmentQuality.Fine);
        inventory.Receive(piece.ToInventoryItem());
        DeliverVisit(direct,EquipmentQuality.Holy,true);
        Check(direct.AwaitingRecruitment,"unaccepted order awaits choice");
        direct.staysUntil=0;
        visitors.lastDay=0;
        RefreshVisitors();
        Check(visitors.slots[0]==direct && direct.AwaitingRecruitment,"fully delivered visitor waits beyond expiry");
        SettleVisit(direct,PreviewVisit(direct),false);

        foreach(var part in recipe.materialRequirements)
            inventory.Receive(ItemRegistry.CreateInstance(part.id).ToInventoryItem(270));
        void Add(int n,bool precise=false,bool high=false,int mask=ItemQualityRules.AllMask,CraftRelic relic=null)
        {
            if(relic!=null) inventory.Receive(ItemRegistry.CreateInstance(relic.id).ToInventoryItem(n));
            shop.SetOptions(recipe.id,new CraftOptions(precise,relic));
            Check(shop.TryEnqueueBlueprint(forge,recipe,inventory,mask,high,out var msg,n),msg);
        }
        Add(5); Add(1,true); Add(1,high:true); Add(1,mask:ItemQualityRules.Bit(ItemQuality.Normal));
        Add(1,relic:CraftRelic.Get(1,0)); Add(1,relic:CraftRelic.Get(1,1)); Add(5);
        shop.Tick(4,inventory);
        var queue=shop.GetQueue(forge);
        var ids=queue.Select(x=>x.id).ToArray();
        GroupQueue(queue);
        Check(queue.Count==15 && queueStacks.Count==6 && queueStacks[0].count==10 &&
            queueStacks[0].first.Progress>0 && queueStacks[0].last==queue.Last(),"group by exact options");
        queue[1].blessed=true;
        GroupQueue(queue);
        Check(queueStacks.Count==7 && queueStacks[0].count==9,"blessing split");
        queue[1].blessed=false;
        var saved=TurnRoundtrip();
        var loaded=saved.blacksmithWorkshop.GetQueue(forge);
        saved.GroupQueue(loaded);
        Check(saved.queueStacks.Count==6 && saved.queueStacks[0].count==10 &&
            ids.SequenceEqual(loaded.Select(x=>x.id)) && loaded[0].Progress==queue[0].Progress,"group save and order");
        var tail=saved.queueStacks[0].last;
        int Stock(string id,ItemQuality quality)=>saved.inventory.GetQuantity(id,quality)+
            saved.inventory.Pending.Where(x=>x.item?.definitionId==id && x.item.quality==quality).Sum(x=>x.quantity);
        var refunds=tail.consumedMaterials.GroupBy(x=>(x.item.definitionId,x.item.quality))
            .Select(group=>(group.Key.definitionId,group.Key.quality,
                expected:Stock(group.Key.definitionId,group.Key.quality)+group.Sum(x=>x.quantity))).ToArray();
        Check(saved.blacksmithWorkshop.TryCancelJob(forge,tail.id,saved.inventory,out why),why);
        saved.GroupQueue(loaded);
        Check(saved.queueStacks[0].count==9 && loaded.Count==14 && loaded[0].id==ids[0],
            $"cancel one and retain head {saved.queueStacks[0].count} {loaded.Count} {loaded[0].id} {ids[0]}");
        foreach(var refund in refunds)
        {
            int actual=Stock(refund.definitionId,refund.quality);
            Check(actual==refund.expected,$"refund {refund.definitionId} expected {refund.expected} actual {actual}");
        }
        var separate=new BlacksmithJob{function=BlacksmithFunction.Processing};
        GroupQueue(new[]{separate,separate});
        Check(queueStacks.Count==2,"equipment operations remain individual");
        Debug.Log("PASS hero settlement both choices, manual and partial delivery, exact forging options, save, FIFO and single refund");
    }

    internal void TestTeamShowcase()
    {
        void Check(bool ok,string name)
        {
            if(!ok) throw new Exception("Team showcase " + name);
        }
        CreateWorld(startTeam:true);
        PopulateTeamShowcase();
        var home=playerTeams.BaseCity;
        var team=playerTeams.Base;
        var militia=team.Units.Members.First();
        var hero=team.Characters.Members.First();
        Check(TeamShowcase && activeBuildingIndex==TeamInfoSlot && InspectedMember.Unit==militia,"entry");
        Check(team.Characters.HeroCount==3 && team.Units.Members.Count==8 && inventory.Pending.Count==0,"roster");
        Check(team.Characters.Members.SelectMany(h=>h.equipmentSlots).Concat(team.Units.Members.SelectMany(u=>u.equipmentSlots))
            .Where(s=>s.type!=EquipmentType.Unassigned).All(s=>inventory.GetItems().Any(i=>s.Accepts(i.equipment) && !i.equipment.isLocked)),
            "matching equipment for every slot");
        int Locked() => inventory.GetItems().Count(i=>i.equipment?.isLocked==true);
        int protectedCount=Locked();
        Check(protectedCount>0 && playerTeams.QuickEquip(team,new TeamMember(militia),null,0,200,true)>0 &&
            playerTeams.QuickEquip(team,new TeamMember(hero),null,0,200,true)>0 && Locked()==protectedCount,"equipment protection");
        Check(playerTeams.SplitFormation(team,militia,4,out _,out _),"split");
        Check(playerTeams.MergeFormations(team,militia,Array.Empty<TeamMember>(),out _) && militia.formationCount==20,"merge");
        int before=gold;
        var plans=RecruitmentBuildingRegistry.FindByRace(home.race);
        Check(plans.All(d=>GetOrCreateCityBuildingSystem(home).IsBuilt(d.id)) &&
            RecruitSoldiers(plans.First(),1).StartsWith("已招募") && gold<before,"recruit");
        var army=GetCityGarrisonWarbands(home).First(a=>a.Members.Any(u=>CanLend(a,u)));
        var stack=army.Members.First(u=>CanLend(army,u));
        long cost=LoanPrice(stack);
        Check(BorrowStack(home,army,stack,team) && fealty.Credit==100000-cost && stack.OnLoan,"loan");
        var restored=TurnRoundtrip();
        Check(restored.TeamShowcase && restored.fealty.Credit==100000-cost && restored.gold==gold &&
            restored.inventory.Used==inventory.Used && restored.inventory.Pending.Count==0 &&
            restored.playerTeams.Base.Units.Members.Contains(restored.fealty.loans.Single().unit),"roundtrip");
        restored.fealty.loans.Single().recalled=true;
        restored.SettleReturns();
        Check(restored.fealty.loans.Count==0,"return");
        Debug.Log("PASS team showcase recruitment, equipment, split, merge, rented troops and reload");
    }

    internal void TestOldQualitySave()
    {
        void Check(bool ok,string label) { if(!ok) throw new Exception("quality migration: "+label); }
        CreateWorld();
        const string id="iron_ore_001";
        string spec=EquipmentSpecializationRules.SkillIdForCategory("剑");
        var worker=blacksmithWorkshop.Artisan;
        worker.scrollSkillPoints=20;
        worker.skills.RemoveAll(s=>s.id==spec);
        int points=ArtisanGrowth.Points(worker);
        var skill=SkillRegistry.CreateInstance(spec,1);
        skill.level=10;
        skill.trainingPoints=9;
        worker.skills.Add(skill);
        blacksmithMaterialQualityMasks["all"]=31;
        blacksmithMaterialQualityMasks["low"]=1;
        blacksmithMaterialQualityMasks["high"]=8;
        blacksmithMaterialQualityMasks["none"]=0;
        int prior=inventory.GetQuantity(id);
        foreach (int grade in new[]{-1,2,3})
        {
            var item=ItemRegistry.CreateInstance(id);
            item.quality=(ItemQuality)grade;
            inventory.Receive(item.ToInventoryItem(4));
        }
        var city=playerTeams.BaseCity;
        city.marketGoods.Add(new MarketGood { definitionId=id, displayName="legacy material", quality=2, quantity=9, rank=1, price=65 });
        city.marketGoods.Add(new MarketGood { definitionId="iron_sword_001", displayName="legacy gear", isEquipment=true,
            quality=2, quantity=1, rank=1, price=100 });
        string[] oldIds={"craft_relic_6","craft_relic_trumpet","craft_relic_tree"};
        for(int i=0;i<3;i++)
        {
            var old=ItemRegistry.CreateInstance(CraftRelic.Id(5,i));
            old.definitionId=oldIds[i];
            old.displayName="retired";
            old.rank=6;
            old.value=EconomyRules.RewardValue(6);
            inventory.Receive(old.ToInventoryItem(7));
            city.marketGoods.Add(new MarketGood {definitionId=oldIds[i],displayName="retired",rank=6,quantity=2,price=old.value});
        }
        var retired=(CraftRelic)Activator.CreateInstance(typeof(CraftRelic),System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic,null,new object[]{oldIds[1],6,UnitRace.Elf,"retired",""},null);
        blacksmithWorkshop.SetOptions(Sword,new CraftOptions(true,retired));
        int ready=industries.Sum(a=>a.stock.Sum(x=>x.quantity));
        var restored=TurnRoundtrip().TurnRoundtrip();
        Check(ready>0 && restored.industries.Sum(a=>a.stock.Sum(x=>x.quantity))==ready,"opening stock not issued twice");
        var bag=restored.inventory;
        for(int i=0;i<3;i++)
        {
            var relic=CraftRelic.Get(5,i);
            var x=bag.GetItems().Single(s=>s.item?.definitionId==relic.id);
            Check(x.quantity==7 && x.displayName==relic.displayName && x.item.rank==5 && x.item.value==relic.Value,"legacy relic stack");
            Check(restored.playerTeams.BaseCity.marketGoods.Any(g=>g.definitionId==relic.id && g.rank==5 &&
                g.quantity==2 && g.price==relic.Value),"legacy relic listing");
        }
        Check(restored.blacksmithWorkshop.OptionsFor(Sword).relic==CraftRelic.Get(5,1),"legacy recipe selection");
        Check(bag.GetQuantity(id)==prior+12 && bag.GetQuantity(id,ItemQuality.Normal)>=4 &&
            bag.GetQuantity(id,ItemQuality.Fine)>=4 && bag.GetQuantity(id,ItemQuality.Perfect)>=4, "all three grades and amounts");
        Check(restored.GetBlacksmithMaterialQualityMask("all")==ItemQualityRules.AllMask &&
            restored.GetBlacksmithMaterialQualityMask("low")==ItemQualityRules.Bit(ItemQuality.Normal) &&
            restored.GetBlacksmithMaterialQualityMask("high")==ItemQualityRules.Bit(ItemQuality.Fine) &&
            restored.GetBlacksmithMaterialQualityMask("none")==0,"old filters");
        var listings=restored.playerTeams.BaseCity.marketGoods;
        Check(listings.Exists(g=>g.displayName=="legacy material" && g.quality==1 && g.price==65) &&
            listings.Exists(g=>g.displayName=="legacy gear" && g.quality==2), "different material and equipment scales");
        var artisan=restored.blacksmithWorkshop.Artisan;
        var learned=artisan.skills.Single(s=>s.id==spec);
        Check(learned.level==3 && learned.trainingPoints==2 && ArtisanGrowth.Points(artisan)==points-2,"specialization refunds");
        Debug.Log("PASS legacy grades, filter choices, listings, and specialization refunds after two reloads");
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
        Check(b.PreviewVisitorCharge(4000)==1,"preview honors charge cap");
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
        Check(batch.Ready && batch.quote==Math.Round(2.4*batch.orderValue) && b.OrdersLeft==1,"preview and save");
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
        Check(batch.quote==Math.Round(batch.orderValue*1.2) && g.VisitorCash(100)==120 && g.VisitorCash(103)==124,
            "ordinary commission gold +20 percent");
        g.DeliverVisit(next,EquipmentQuality.Holy,false,false);
        Check(batch.Ready && b.ChargeFor(kind)==CraftBlessing.VisitorCharge(batch.orderValue),"normal order charge");
        var tree=g.playerTeams.TechnologyTree;
        int budget=500000;
        for(int i=1;i<=2;i++)
        {
            foreach(var t in new[]{Technology.AbundancePrice,Technology.AbundanceCharge,Technology.AbundanceDuration})
                Check(tree.Research(t,ref budget),"research");
            b.AddCharge(kind,10000);
            Check(b.TryActivateAbundance() && b.ChargeFor(kind)==i*100 && b.OrdersLeft==1+i &&
                b.VisitorMultiplier==2+i*0.5 && b.VisitorReward(20)==40+i*10,"tech "+i);
            Check(b.PreviewVisitorCharge(4000)==0,"no charge promised while boosted");
            int beforeBonus=g.inventory.GetConsumableQuantity(ItemRegistry.EventPriorityScroll);
            g.AwardVisitorPrize(ItemRegistry.CreateInstance(ItemRegistry.EventPriorityScroll).ToInventoryItem());
            Check(g.inventory.GetConsumableQuantity(ItemRegistry.EventPriorityScroll)==beforeBonus+3,
                "exact prize count, including 2.5x");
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

    internal void TestMergedStations()
    {
        void Check(bool ok,string label) { if(!ok) throw new Exception("Merged workshop failed: "+label); }
        CreateWorld();
        var specialties=new System.Collections.Generic.HashSet<BlacksmithFunction>();
        foreach(var d in EquipmentRegistry.Definitions)
        {
            if(!BlacksmithFunctionRules.TryGetBlueprintSpecialty(d,out var skill)) continue;
            specialties.Add(skill);
            Check(BlacksmithFunctionRules.TryGetBlueprintFunction(d,out var bench) && bench==BlacksmithFunction.Forging &&
                BlacksmithFunctionRules.Stations.Count(f=>BlacksmithFunctionRules.CanCraftBlueprint(f,d))==1,"one forge per recipe");
        }
        Check(specialties.Count==4,"all four production specialties");
        // 模拟旧存档的六个独立列表，科学与魔法中同时包含装备图纸和成品操作。
        var field=typeof(BlacksmithWorkshopSystem).GetField("queues",
            System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        var legacy=(System.Collections.Generic.List<BlacksmithJob>[])field.GetValue(blacksmithWorkshop);
        void Add(BlacksmithFunction old,int index,bool make)
        {
            var job=new BlacksmithJob{order=index,id="old_"+index,function=old,worker=blacksmithWorkshop.Artisan,
                durationSeconds=400,elapsedSeconds=index+1};
            if(make) job.blueprintId=Sword;
            else job.equipment=EquipmentRegistry.Find(Sword).CreateInstance();
            legacy[(int)old].Add(job);
        }
        Add(BlacksmithFunction.Crafting,0,true);
        Add(BlacksmithFunction.Socketing,1,false);
        Add(BlacksmithFunction.Decoration,2,false);
        Add(BlacksmithFunction.Enchanting,3,true);
        Add(BlacksmithFunction.Forging,4,true);
        Add(BlacksmithFunction.Socketing,5,true);
        Add(BlacksmithFunction.Processing,6,false);
        Add(BlacksmithFunction.Enchanting,7,false);
        var restored=TurnRoundtrip().TurnRoundtrip();
        var shop=restored.blacksmithWorkshop;
        var forge=shop.GetQueue(BlacksmithFunction.Forging);
        var gems=shop.GetQueue(BlacksmithFunction.Processing);
        var magic=shop.GetQueue(BlacksmithFunction.Enchanting);
        Check(forge.Select(j=>j.order).SequenceEqual(new[]{0,3,4,5}) &&
            gems.Select(j=>j.order).SequenceEqual(new[]{1,6}) && magic.Select(j=>j.order).SequenceEqual(new[]{2,7}),
            "old order and exact routing");
        Check(gems==shop.GetQueue(BlacksmithFunction.Socketing) && magic==shop.GetQueue(BlacksmithFunction.Decoration),
            "shared operation queues");
        shop.ExecuteQueue(BlacksmithFunction.Socketing,restored.inventory);
        shop.ExecuteQueue(BlacksmithFunction.Processing,restored.inventory);
        Check(gems[0].elapsedSeconds==202 && magic[0].elapsedSeconds==3 && forge[0].elapsedSeconds==1,
            "manual queue isolated and idempotent");
        shop.FinishDay(restored.inventory);
        var saved=restored.TurnRoundtrip();
        var resumed=saved.blacksmithWorkshop;
        Check(BlacksmithFunctionRules.Stations.All(s=>resumed.AvailableCapacity(s)==0),"spent on reload");
        int cost=1000;
        Check(saved.playerTeams.TechnologyTree.Research(Technology.Enchanting,ref cost) &&
            resumed.AvailableCapacity(BlacksmithFunction.Decoration)==120,"upgrade adds difference only");
        resumed.ExecuteQueue(BlacksmithFunction.Decoration,saved.inventory);
        resumed.FinishDay(saved.inventory);
        Check(resumed.GetQueue(BlacksmithFunction.Enchanting)[0].elapsedSeconds==323 &&
            resumed.GetQueue(BlacksmithFunction.Processing)[0].elapsedSeconds==202 &&
            resumed.GetQueue(BlacksmithFunction.Forging)[0].elapsedSeconds==201,"shared balances after reload and day end");
        foreach(var group in new[]{forge,gems,magic})
            for(int i=0;i<group.Count;i++)
                Check(group[i].elapsedSeconds==group[i].order+1+(i==0?200:0),"one daily budget per queue");
        var tech=new GlobalTechnology();
        int budget=99999;
        tech.Research(Technology.Crafting,ref budget);
        tech.Research(Technology.Socketing,ref budget);
        tech.Research(Technology.Decoration,ref budget);
        tech.MergeStationLevels();
        tech.MergeStationLevels();
        Check(BlacksmithFunctionRules.Stations.All(f=>tech[GlobalTechnology.Station(f)]==1),"inherit levels once");
        Debug.Log("PASS three shared workshop queues, four specialties, mixed legacy save, one daily budget each");
    }

    internal void TestVisitorDesk()
    {
        void Check(bool ok,string label) { if(!ok) throw new Exception("Visitor desk failed: "+label); }
        CreateWorld();
        var v=visitors.slots[0]=new Visitor{type=VisitorType.Soldier,tier=1,rate=100,duration=3,staysUntil=Today,
            lines=new(){new VisitorLine{id=Sword,quality=EquipmentQuality.Excellent,amount=2}}};
        InventoryItem Add(EquipmentQuality quality)
        {
            var gear=EquipmentRegistry.Find(Sword).CreateInstance();
            gear.SetQuality(quality);
            inventory.Receive(gear.ToInventoryItem());
            return inventory.GetItems().Single(x=>x.equipment==gear);
        }
        v.lines[0].itemValue=137;
        int posted=PreviewVisit(v).quote;
        Check(posted==329,"fixed gold +20%");
        var epic=Add(EquipmentQuality.Epic);
        var gem=Add(EquipmentQuality.Excellent);
        gem.equipment.socketedGems.Add(GemRegistry.CreateInstance("gem_1",null));
        var broken=Add(EquipmentQuality.Excellent);
        broken.equipment.isBroken=true;
        var locked=Add(EquipmentQuality.Excellent);
        locked.equipment.isLocked=true;
        var low=Add(EquipmentQuality.Fine);
        InspectVisit(v);
        Check(visitCap==EquipmentQuality.Excellent && !allowFinished && v.TurnsLeft(Today)==1,"defaults");
        Check(PreviewVisit(v,visitCap,allowFinished).picks.Count==0 &&
            PreviewVisit(v,EquipmentQuality.Epic,false).picks.Single().item==epic &&
            PreviewVisit(v,visitCap,true).picks.Single().item==gem,"independent auto filters");
        Check(VisitLineFor(v,epic)!=null && VisitLineFor(v,gem)!=null && VisitLineFor(v,broken)==null &&
            VisitLineFor(v,locked)==null && VisitLineFor(v,low)==null,"manual eligibility");
        var plain=Add(EquipmentQuality.Excellent);
        var chosen=new System.Collections.Generic.Dictionary<InventoryItem,int>{{epic,1}};
        DeliverVisit(v,EquipmentQuality.Holy,true,false,chosen);
        Check(v.held.Count==0 && inventory.ContainsItem(epic),"no partial before acceptance");
        Check(AcceptVisit(v) && !AcceptVisit(v) && !visitors.Waiting(v) && visitors.slots[0]==v &&
            v.TurnsLeft(Today)==3,"reserved counter");
        chosen.Add(locked,1);
        DeliverVisit(v,EquipmentQuality.Holy,true,false,chosen);
        Check(v.held.Count==0 && inventory.ContainsItem(epic),"invalid choice has no side effects");
        chosen.Remove(locked);
        DeliverVisit(v,EquipmentQuality.Holy,true,false,chosen);
        Check(v.held.Single().equipment==epic.equipment && !inventory.ContainsItem(epic) &&
            inventory.ContainsItem(plain) && v.lines[0].Left==1,"exact manual choice");
        var copy=TurnRoundtrip();
        var order=copy.visitors.accepted.Single();
        Check(copy.visitors.slots[0]==order && copy.BeginNextTurn() && copy.visitors.slots[0]==order &&
            order.TurnsLeft(copy.Today)==2 && order.held.Count==1,"counter and held goods survive load and turn");
        int beforePayment=copy.gold;
        Check(copy.PreviewVisit(order).quote==posted,"quote after higher quality partial delivery and reload");
        copy.DeliverVisit(order,EquipmentQuality.Excellent,false,false);
        var settled=copy.gold;
        Check(settled-beforePayment==posted,"payout matches the posted reward");
        copy.DeliverVisit(order,EquipmentQuality.Holy,true,false);
        Check(copy.gold==settled && copy.visitors.slots[0]==null && order.Complete && !copy.visitors.accepted.Contains(order) &&
            order.held.Last().equipment.instanceId==plain.equipment.instanceId,"release and only settle once");
        visitors.slots[0]=null;
        var legacy=TurnRoundtrip();
        Check(legacy.visitors.slots[0]==legacy.visitors.accepted.Single(),"legacy order re-seated");
        var ore=GatheringLocationSystem.PickMaterial(GatheringResourceType.Mineral,1,new System.Random(57)).CreateInstance();
        ore.SetQuality(ItemQuality.Perfect);
        copy.inventory.Receive(ore.ToInventoryItem(7));
        var stack=copy.inventory.GetItems().First(x=>x.item?.definitionId==ore.definitionId && x.item.quality==ore.quality && x.quantity>=7);
        var original=stack.quantity;
        var trade=copy.visitors.slots[0]=new Visitor{type=VisitorType.Soldier,rate=100,duration=2,
            lines=new(){new VisitorLine{id=ore.definitionId,materialQuality=ItemQuality.Normal,amount=3}}};
        chosen.Clear();
        chosen.Add(stack,4);
        copy.DeliverVisit(trade,EquipmentQuality.Holy,true,false,chosen);
        Check(stack.quantity==original && !trade.Complete,"excess quantity rejected");
        chosen[stack]=3;
        copy.DeliverVisit(trade,EquipmentQuality.Holy,true,false,chosen);
        Check(trade.Complete && stack.quantity==original-3 && trade.held.Single().quantity==3,"manual stack split");
        Debug.Log("PASS visitor manual choices, material stacks, filters, reservation, settlement and legacy save");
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
        int orders=0, gifts=0;
        for(int i=0;i<80;i++)
        {
            var small=NewVisit(new System.Random(171+i),VisitorType.Soldier);
            if(small.lines.Count==0) continue;
            orders++;
            Check(small.lines.Count==1 && small.lines[0].amount==3+small.style && small.lines[0].finish==FinishRequest.Plain &&
                small.lines[0].Gear.rank==1 && small.duration>=7,"tier one soldier order");
            if(small.prize.Count>0) gifts++;
        }
        Check(orders>40 && gifts>0 && gifts<orders,"ordinary visitor gifts without automatic supplies");
        visitors.lastHero=0;
        var h=visitors.slots[0]=NewVisit(rng,VisitorType.Hero);
        var l=h.lines.Single();
        Check(l.quality==EquipmentQuality.Qualified && l.amount==1 && l.finish==FinishRequest.Plain &&
            inventory.Blueprints.HasBlueprint(l.id) && BlacksmithWorkshopSystem.WorkerMeetsRequirements(BlueprintSkills(l.Gear),l.Gear),"first hero recipe "+l.Label);
        var eq=l.Gear.CreateInstance();
        eq.SetQuality(EquipmentQuality.Fine);
        eq.processingPoints=eq.decorationPoints=0;
        inventory.Receive(eq.ToInventoryItem());
        int cash=gold;
        int recruit=PreviewVisit(h).quote;
        DeliverVisit(h,EquipmentQuality.Holy,false,true);
        Check(gold==cash+recruit && recruit==Math.Round(Math.Max(1,Math.Round(l.itemValue*h.rate/100d))*1.2) && playerTeams.Base.Characters.Members.Contains(h.hero) &&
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
        Check(g.BeginNextTurn() && g.visitors.accepted.Contains(order) && g.visitors.slots[0]==order &&
            order.TurnsLeft(g.Today)==0,"customer stays through deadline");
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
        int n=0,largeOrders=0;
        for(int tier=1;tier<=7;tier++)
        {
            g.guilds.forge=tier;
            foreach(VisitorType kind in Enum.GetValues(typeof(VisitorType)))
            for(int j=0;j<60;j++)
            {
                var t=g.NewVisit(rng,kind);
                n++;
                Check(t.lines.Count!=0 || t.wares.Count!=0,"empty visitor");
                Check(t.lines.Count<=4 && t.lines.Select(l=>l.id).Distinct().Count()==t.lines.Count,"distinct items per order");
                if(t.hero==null && t.lines.Count>1) largeOrders++;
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
        Check(largeOrders>0,"non-hero multi-equipment orders");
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
        Check(BuildingCountdown(guild.building.marker,guild)==0,"idle facility has no timer");
        Check(DungeonOdds(home)==15 && UpgradeIndustry(guild),"guild upgrade");
        Check(BuildingCountdown(guild.building.marker,guild)==4,"facility upgrade timer");
        for(int i=0;i<4;i++) AdvanceIndustries();
        Check(DungeonOdds(home)==25 && UpgradeIndustry(guild),"second guild upgrade");
        for(int i=0;i<5;i++) AdvanceIndustries();
        Check(DungeonOdds(home)==35 && !UpgradeIndustry(guild),"guild highest");
        var camp=industries.Single(a=>a.building.kind==K.SiteMercenaryCamp).building;
        var offer1=MercenaryOffer(camp);
        Check(offer1.id==MercenaryOffer(camp).id,"same mercenary");
        int count=offer1.formationCount;
        int owing=count*offer1.RecruitmentCost;
        int before=gold;
        HireMercenaries(camp);
        HireMercenaries(camp);
        Check(gold==before-owing && MercenaryOffer(camp)==null,"pay once");
        Check(BuildingCountdown(camp.marker,null)==1,"mercenary refresh timer");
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
        Check(LandIndustry.YieldHundredths(K.OreWorks,1,1,0,true,0)==1600 &&
              LandIndustry.YieldHundredths(K.OreWorks,1,1,2,true,2)==600 &&
              LandIndustry.YieldHundredths(K.OreWorks,1,1,0,true,2)==1800,"fair + feature");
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

    internal void TestDistrictVisits()
    {
        void Check(bool ok,string label) { if(!ok) throw new Exception("District visitors failed "+label); }
        districtShowcase=true;
        CreateWorld();
        PopulateDistrictShowcase();
        var board=districtEvents.At(playerTeams.BaseCity);
        var visits=board.entries.Where(e=>e.Visit!=null).ToList();
        Check(visits.Select(e=>e.Visit.site.kind).ToHashSet().SetEquals(
            AdventureSite.Kinds.Where(k=>!AdventureSite.IsPermanent(k) && k!=SiteKind.Dungeon)),"all temporary sites");
        Check(visits.All(e=>!e.Combat && !e.Available && !world.locations.Contains(e.Visit) &&
            e.PreparationTurns==0 && BlockResponse(board,e,false)!=null && board.Plan(e)==null),"no dispatch");
        Check(board.entries.Select(IncidentTile).Distinct().Count()==board.entries.Count &&
            board.entries.All(e=>e.column>=5 && e.column<10 && e.row>=0 && e.row<10),"distinct positions");
        Check(board.entries.Select(e=>e.kind).Distinct().Count()==Enum.GetValues(typeof(DistrictKind)).Length &&
            board.entries.Where(e=>e.Node!=null).Select(e=>e.Node.Definition.resourceType).Distinct().Count()==8 &&
            board.entries.Where(e=>e.kind==DistrictKind.Dungeon).Select(e=>e.theme).Distinct().Count()==DungeonThemes.Count,
            "every event type, material and dungeon theme");
        PositionOrders(board);
        Check(board.orders.Select(p=>p.Left(Today)).SequenceEqual(new[]{1,2,3}) && board.orders.All(p=>
        {
            var from=TileCenter(orderTiles[p]);
            var to=TileCenter(IncidentTile(p.goal));
            return from.x<to.x && from.y==to.y && orderTiles[p]!=eventCityTile;
        }),"plan timers and arrows");
        Check(board.entries.All(e=>RedPrice(e)+BluePrice(e)==1 && (RedPrice(e)==1)==e.Combat),"one point per event");
        Check(districtEvents.military==2 && districtEvents.artisan==1,"initial points");
        foreach(var entry in visits)
        {
            var site=entry.Visit.site;
            if(site.IsRecruitment) continue;
            Check(site.Period>=2 && site.Period<=3 && entry.until-Today==site.Period,"duration "+site.kind);
            foreach(var listing in site.offers)
            {
                if(listing.payment!=null)
                    Check(listing.item.quantity==4 && listing.payment.rank==listing.item.item.rank &&
                        AdventureSite.Value(listing.item)>listing.payment.value*3,"positive exchange");
                else Check(listing.price>0 && listing.price<(listing.blueprint?.value??AdventureSite.Value(listing.item)),
                    "discount "+site.kind);
            }
        }
        selectedIncident=visits.Single(e=>e.Visit.site.kind==SiteKind.BlackMarket);
        var market=selectedIncident.Visit.site;
        var offer=market.offers.First(o=>o.item!=null);
        int balance=gold-offer.price;
        int cash=gold;
        gold=0;
        Check(!TradeAtVisit(market,offer,null,false) && districtEvents.artisan==1 && !offer.sold,"failed purchase is free");
        gold=cash;
        Check(TradeAtVisit(market,offer,null,false) && gold==balance && districtEvents.artisan==0 &&
            !TradeAtVisit(market,offer,null,false) && gold==balance,"limited stock and first purchase");
        selectedIncident=visits.Single(e=>e.Visit.site.kind==SiteKind.Goblin);
        var blocked=selectedIncident.Visit.site;
        Check(!TradeAtVisit(blocked,blocked.offers[0],null,false) && !blocked.offers[0].sold && gold==balance,"no point left");
        var copy=TurnRoundtrip();
        var restored=copy.districtEvents.At(copy.playerTeams.BaseCity);
        var visit=restored.entries.Single(e=>e.Visit?.site.kind==SiteKind.BlackMarket);
        Check(copy.districtShowcase && visit.Visit.site.offers[market.offers.IndexOf(offer)].sold && visit.Visit.site.equipmentProgress!=null,
            "restore stock");
        copy.selectedIncident=visit;
        var again=visit.Visit.site;
        Check(copy.districtEvents.artisan==0 && copy.TradeAtVisit(again,again.offers.First(o=>!o.sold),null,false) &&
            copy.districtEvents.artisan==0,"same visit after reload");
        for(int i=0;i<market.Period;i++) Check(copy.BeginNextTurn(),"advance");
        Check(!restored.entries.Contains(visit),"departure");
        Debug.Log("PASS district showcase, all visitors, deployment timers, purchase, save and expiration");
    }

    private void TestOwnedPlot()
    {
        void Check(bool ok,string label) { if(!ok) throw new Exception("Owned plot failed "+label); }
        var sim=TurnRoundtrip();
        var (city,tile,plan)=(from town in sim.world.regionCities
                              from p in ProceduralWorldGenerator.Plots(sim.world,town)
                              where town.project?.Tile!=p
                              from candidate in CityBuildingPlan.All
                              where candidate.Industry && CityBuilding.CanPlace(sim.world,town,candidate,p)
                              select (town,p,candidate)).First();
        int count=sim.industries.Count;
        var plot=sim.ReserveEstatePlot(city,tile);
        Check(plot!=null && sim.ReserveEstatePlot(city,tile)==null && !CityBuilding.CanPlace(sim.world,city,plan,tile)
            && sim.PlotPrice(city,tile,plan.kind)==0,"exclusive ownership");
        sim=sim.TurnRoundtrip();
        plot=sim.world.locations.Single(l=>l.tile==tile);
        Check(PlayerHolding(plot) && plot.building==null && plot.CanExistOn(sim.GroundAt(tile))
            && sim.industries.Count==count && sim.CanDevelop(plot,plan),"vacant roundtrip");
        sim.gold=0;
        Check(!sim.DevelopPlot(plot,plan) && plot.building==null,"insufficient funds");
        sim.gold=EstateFee(plan,1);
        Check(sim.DevelopPlot(plot,plan) && sim.gold==0 && !sim.CanDevelop(plot,plan),"build once");
        sim=sim.TurnRoundtrip();
        var a=sim.industries.Single(i=>i.building.Tile==tile);
        Check(IsEstatePlot(a.building.marker) && sim.world.locations.Single(l=>l.tile==tile)==a.building.marker
            && a.foundation && a.work==CityProject.DaysForRank(1),"foundation roundtrip");
        int turns=a.work;
        for(int i=0;i<turns;i++) sim.AdvanceIndustries();
        Check(!a.foundation && a.stock.Count==0,"completion");
        sim.HarvestIndustries();
        var other=sim.industries.First(i=>i!=a);
        string id=ItemRegistry.GetMaterialId("铁矿");
        a.Deposit(ItemRegistry.CreateInstance(id),3);
        other.Deposit(ItemRegistry.CreateInstance(id),2);
        Check(sim.HarvestIndustry(a)==3 && a.stock.Count==0 && other.stock.Sum(s=>s.quantity)==2
            && sim.HarvestIndustries()==2 && sim.HarvestIndustries()==0,"single and bulk harvest");
        Debug.Log("PASS vacant ownership, exclusive placement, reload, construction and single/bulk harvest");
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
        Check(copy.BuildingCountdown(site.building.marker,site)==2 &&
            copy.BuildingCountdown(account.building.marker,account)==1,"work and production timers after reload");
        copy.AdvanceIndustries();
        copy.AdvanceIndustries();
        Check(!site.foundation && site.work==0 && site.stock.Count==0 && site.cooldown==2,"foundation duration");
        for(int target=2;target<=4;target++)
        {
            Check(copy.UpgradeIndustry(site) && !copy.UpgradeIndustry(site),"upgrade");
            Check(copy.BuildingCountdown(site.building.marker,site)==target+2,"show upgrade before production");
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
        Check(saved.districtEvents.military==2 && !saved.AssignedUnit(saved.activeTeam.Units.Members.First()),"cancel no overfill");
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

    internal void TestLordHall()
    {
        void Check(bool ok, string label) { if (!ok) throw new Exception("Lord hall: " + label); }
        CreateWorld();
        var city = playerTeams.BaseCity;
        var board = districtEvents.At(city);
        var offers = missionManager.GetAvailable(city);
        var local = offers.Where(m => m.IsDistrict).ToArray();
        Check(local.Length > 0 && local.Length <= 3 && local.All(m => CommissionTarget(m) != null), "live targets");
        SyncLordMissions(board);
        Check(local.Length == offers.Count(m => m.IsDistrict), "no duplicate postings");
        var order = local.First(m => m.type == MissionType.DistrictVictory);
        Check(order.reward.gold==GuildOffice.Scale(800,order.rank) &&
            local.Where(o=>o.type!=MissionType.DistrictVictory).All(o=>o.reward.gold==GuildOffice.Scale(650,o.rank)),
            "lord order by mission type and rank");
        Check(AcceptHallMission(order), "accept hunt");
        var flags = FactionRegistry.Factions.Select(FactionRegistry.BannerIndex).ToArray();
        Check(flags.Distinct().Count() == flags.Length && flags.All(i => i >= 0 && i < 72), "distinct faction banners");
        var g = TurnRoundtrip();
        Check(FactionRegistry.Factions.Select(FactionRegistry.BannerIndex).SequenceEqual(flags), "stable banners after reload");
        var m = g.missionManager.Accepted.Single(x => x.id == order.id);
        var e = g.CommissionTarget(m);
        var localBoard = g.districtEvents.At(m.publisher);
        Check(m.reward.gold==order.reward.gold && e != null && e.until > m.expiresDay + 1 && g.HasLordAssignment(localBoard, e), "reserve through expiry and reload");
        g.VisitIncident(e, false);
        Check(!m.IsComplete, "no credit for defeat");
        g.VisitIncident(e, true);
        localBoard.entries.Remove(e);
        g.SyncLordMissions(localBoard);
        Check(g.missionManager.TrySettle(m, out _, out _) && !g.missionManager.TrySettle(m, out _, out _),
            "claim once after the target disappears");

        g.PrepareCityView(m.publisher);
        Check(g.SwearOath(m.publisher), "sign");
        var stock = g.fealty.career.benefits;
        var rng = new System.Random(7144);
        stock.Add(Fealty.RollBenefit(1, 10, rng));
        stock.Add(Fealty.RollBenefit(2, 20, rng));
        var first = stock[0];
        g.benefitSelections[first] = 1;
        Check(g.BenefitIndex(first) == 1 && g.BenefitIndex(stock[1]) == 0, "independent choices");
        g.CollectHallBenefits(m.publisher);
        Check(stock.Count == 0 && !g.ClaimBenefit(m.publisher, first, first.choices[0]), "no duplicate payment");
        Debug.Log("PASS lord hall, saved district targets, single settlement and independent contract rewards");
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
        var patrol=e.encounter;
        int purse=gold;
        Finish(this,e);
        Check(e.done && gold>=purse+100 && DistrictCalendar.Bounty(e)==100,"weak patrol bounty");
        purse=gold;
        ResolveResponse(e,patrol,playerTeams.Base);
        Check(gold==purse,"one bounty only");
        var mine=board.entries.First(a=>a.Node!=null && board.Plan(a)==null);
        var sampleRandom=new System.Random(602);
        int[] quantities={120,250,520,1350};
        foreach(GatheringRichness richness in Enum.GetValues(typeof(GatheringRichness)))
        {
            var sample=GatheringLocationSystem.CreateState(mine.Node.Definition,richness,sampleRandom);
            sample.maxReserve=sample.remainingReserve=100;
            var payout=GatheringLocationSystem.CompleteGatheringCycle(sample,sampleRandom,modifier:100,
                bonusPercent:DistrictCalendar.MiningYieldPercent(richness)-100);
            Check(payout.reserveConsumed==100 && payout.totalQuantity==quantities[(int)richness],"deposit yield and reserve "+richness);
        }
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
        Check(red==2 && blue==1 && districtEvents.military==0 && districtEvents.artisan==0 &&
            !Respond(board,mine,false,false) && Tickets(this)==savedTickets,"two fights and one shift exhaust both pools");
        Check(BeginNextTurn() && districtEvents.military==2 && districtEvents.artisan==1,"daily refill");
        sortieUnits.Clear();
        sortieUnits.Add(unit);
        Check(Respond(board,mine,false,false) && SpeedDispatch(board,mine) && ExecuteDispatch(board,mine,false),"accelerated clear");
        Finish(this,mine);
        Check(!mine.Attack && districtEvents.military==1 && districtEvents.artisan==1,"resumed shift costs no additional point");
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
            Check(w.regionCities.All(c=>c.CanExistOn(w.terrain[c.tile.y*w.width+c.tile.x])),"city biome "+seed);
            foreach (var biome in new[]{TerrainType.Snow,TerrainType.Desert})
            {
                var tiles=Enumerable.Range(0,w.terrain.Length).Where(i=>w.terrain[i]==biome)
                    .Select(i=>new Vector2Int(i%w.width,i/w.width)).ToList();
                Check(tiles.Count>=3,"climate area "+biome+" "+seed);
                var group=new System.Collections.Generic.List<Vector2Int>{tiles[0]};
                for(int i=0;i<group.Count;i++)
                    foreach(var d in ProceduralWorldGenerator.GetRegionNeighbors(group[i].x))
                    {
                        var p=group[i]+d;
                        var neighbor=w.terrain[p.y*w.width+p.x];
                        Check(neighbor!=(biome==TerrainType.Desert ? TerrainType.Snow : TerrainType.Desert),"climate transition "+seed);
                        if(neighbor==biome && !group.Contains(p)) group.Add(p);
                    }
                Check(group.Count==tiles.Count,"isolated "+biome+" "+seed);
            }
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
            var center = TileCenter(p);
            foreach (var direction in ProceduralWorldGenerator.GetRegionNeighbors(p.x))
            {
                var neighbor=p+direction;
                var offset=TileCenter(neighbor)-center;
                Check(TileAtMapPoint(center+offset*.49f)==p && TileAtMapPoint(center+offset*.51f)==neighbor,
                    $"hex edge {p} to {neighbor}");
            }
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
        int openingStock=CountStock(sim);
        Check(openingStock>=60 && sim.industries.All(a=>a.cooldown==2),"first batch ready");
        var house=sim.districtEvents.At(sim.playerTeams.BaseCity);
        Check(house.entries.Any(e=>e.Node!=null && !e.guarded) && house.Count(DistrictKind.Visit)==1 &&
            !house.entries.Any(e=>e.kind==DistrictKind.Camp && e.elite),"opening board");
        Check(DistrictOdds(1,5,15)==5 && DistrictOdds(5,5,15)==5 && DistrictOdds(10,5,15)==10 &&
            DistrictOdds(15,5,15)==15 && DistrictOdds(300,5,15)==15 && VisitingSites.Sum(OpeningVisitWeight)==100,"opening odds");
        Check(LandIndustry.YieldHundredths(K.GemWorks,1,1,0,false,0)==200 &&
            LandIndustry.YieldHundredths(K.GemWorks,1,1,2,false,0)==300 &&
            LandIndustry.YieldHundredths(K.RelicWorks,1,1,2,false,0)==100 &&
            LandIndustry.YieldHundredths(K.OreWorks,1,1,0,false,0,true)==400,"special and NPC supply");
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
        Debug.Log($"PASS 60 turns accrued {accrued}, initial industry {(accrued-openingStock)/60f}/turn, reload and claim once");
        sim.TestIndustry();
        sim.TestOwnedPlot();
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
        Check(smith!=null && playerTeams.Teams.All(t=>t.Characters.CraftsmanCount==0),"artisan belongs to workshop only");
        foreach (BlacksmithFunction station in Enum.GetValues(typeof(BlacksmithFunction)))
            Check(blacksmithWorkshop.DailyCapacity(station)==200 && blacksmithWorkshop.NextWorker(station)==smith,"capacity "+station);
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
        int[] factors={10,13,17,22,29,38,50};
        for(int rank=1;rank<=7;rank++)
        {
            int scale=factors[rank-1];
            for(int grade=0;grade<5;grade++)
            {
                var regular=new GuildOrder{tier=rank,grade=grade};
                Check(regular.RewardGold==new[]{35,50,70,95,125}[grade]*scale,"guild gold by grade and tier");
            }
            Check(DistrictCalendar.LordGold(MissionType.DistrictHarvest,rank)==65*scale &&
                DistrictCalendar.LordGold(MissionType.DistrictAid,rank)==65*scale &&
                DistrictCalendar.LordGold(MissionType.DistrictVictory,rank)==80*scale,"lord payment by tier");
            foreach(int day in new[]{1,5,10,15,31,200})
            {
                var target=new DistrictIncident{created=day,rank=rank,kind=DistrictKind.Patrol};
                Check(DistrictCalendar.Bounty(target)==10*scale,"patrol bounty");
                target.kind=DistrictKind.Beast;
                target.elite=true;
                Check(DistrictCalendar.Bounty(target)==18*scale,"elite beast bounty");
                target.kind=DistrictKind.Camp;
                Check(DistrictCalendar.Bounty(target)==35*scale,"elite camp bounty");
                target.elite=false;
                Check(DistrictCalendar.Bounty(target)==25*scale,"camp bounty");
                target.kind=DistrictKind.Resource;
                Check(DistrictCalendar.Bounty(target)==0,"no bounty on deposits");
            }
        }
        var guild=guilds.offices.First(o=>o.kind==Guild.Forge);
        var intro=guild.board.Single(t=>t.goal==GuildGoal.Forged);
        var index=Array.FindIndex(GuildLeague.Catalog[(int)Guild.Forge],p=>p.goal==GuildGoal.Forged);
        var repeat=guilds.Create(Guild.Forge,index,1);
        Check(intro.RewardGold==repeat.RewardGold && intro.target==repeat.target &&
            intro.text==repeat.text,"same opening and regular order");
        guilds.Accept(guild,intro,inventory);
        Check(intro.accepted && intro.target==6 && intro.RewardGold==350 && intro.title=="制式装备","regular forge commission");
        Supply(30);
        for(int i=0;i<22;i++)
            Check(blacksmithWorkshop.TryEnqueueBlueprint(forge,sword,inventory,out var why),why+" #"+i);
        var q=blacksmithWorkshop.GetQueue(forge);
        blacksmithWorkshop.CollectFinished(inventory);
        Check(q.Count==22 && q.All(j=>j.elapsedSeconds==0) && ledger.products==0,"enqueue only");
        blacksmithWorkshop.ExecuteQueue(forge,inventory);
        Check(q.Count==1 && q[0].durationSeconds==10 && q[0].elapsedSeconds==0 &&
            blacksmithWorkshop.AvailableCapacity(forge)==0 && ledger.products==21 && smith.level==3,"21 on manual execution with level-ups + 1 queued");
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
        q[0].durationSeconds=525;
        Check(BeginNextTurn() && q.Count==1 && q[0].elapsedSeconds==0 && Today==2 && blacksmithWorkshop.AvailableCapacity(forge)==210 &&
            craftBlessing.LuckTurns==0 && tool.slots[0]!=null && smith.productionExperience>0,"first turn");
        CancelVisit(tool.slots[0]);
        Check(tool.slots[0]==null,"no same-day customer");
        Check(BeginNextTurn() && q.Count==1 && q[0].elapsedSeconds==210 && tool.slots[0]!=null,"carry");
        var g=TurnRoundtrip();
        Check(g.Today==3 && g.blacksmithWorkshop.GetQueue(forge).Single().elapsedSeconds==210 && g.blacksmithWorkshop.AvailableCapacity(forge)==210 &&
            g.visitors.slots[0]!=null && g.blacksmithWorkshop.Artisan?.id==smith.id &&
            g.blacksmithWorkshop.Artisan.productionExperience==smith.productionExperience &&
            g.playerTeams.Teams.All(t=>t.Characters.CraftsmanCount==0),"roundtrip");
        var issuer=g.guilds.offices.Single(o=>o.kind==Guild.Forge);
        var completedOrder=issuer.board.Single(t=>t.accepted);
        int beforeReward=g.gold;
        Check(completedOrder.Completed && completedOrder.RewardGold==350,"saved guild reward");
        g.SubmitGuildTask(issuer,completedOrder);
        g.SubmitGuildTask(issuer,completedOrder);
        Check(g.gold==beforeReward+350 && !issuer.board.Contains(completedOrder),"only one guild payment");
        var visit=g.visitors.slots[0]=new Visitor{rate=100,lines=new(){new VisitorLine{id=sword.id,amount=1}}};
        int cash=g.gold;
        g.DeliverVisit(visit,EquipmentQuality.Holy,false,false);
        Check(g.gold>cash && g.visitors.slots[0]==null && g.BeginNextTurn() &&
            g.blacksmithWorkshop.GetQueue(forge).Single().elapsedSeconds==420,"sale and partial carry");
        g.blacksmithWorkshop.ExecuteQueue(forge,g.inventory);
        Check(g.blacksmithWorkshop.GetQueue(forge).Count==0 && g.blacksmithWorkshop.AvailableCapacity(forge)==105,"partial completion");
        for (int i=1;i<=4;i++)
        {
            int money=100000;
            Check(g.playerTeams.TechnologyTree.Research(Technology.Forging,ref money) &&
                g.blacksmithWorkshop.DailyCapacity(forge)==210+120*i &&
                g.blacksmithWorkshop.DailyCapacity(BlacksmithFunction.Crafting)==210+120*i &&
                g.blacksmithWorkshop.DailyCapacity(BlacksmithFunction.Processing)==210,"shared forge tech "+i);
        }
        g.districtEvents.military=g.districtEvents.artisan=0;
        int funds=4999;
        Check(!g.playerTeams.TechnologyTree.Research(Technology.MilitaryPoints,ref funds) && funds==4999,"insufficient funds");
        funds=50000;
        foreach(var key in new[]{Technology.MilitaryPoints,Technology.ArtisanPoints})
            Check(g.playerTeams.TechnologyTree.Research(key,ref funds),"point level one");
        Check(funds==40000 && g.districtEvents.military==1 && g.districtEvents.artisan==1,"spent points preserved");
        g=g.TurnRoundtrip();
        foreach(var key in new[]{Technology.MilitaryPoints,Technology.ArtisanPoints})
            Check(g.playerTeams.TechnologyTree.Research(key,ref funds),"point level two");
        Check(funds==0 && g.districtEvents.military==2 && g.districtEvents.artisan==2,"second cost and immediate grant");
        funds=100000;
        Check(!g.playerTeams.TechnologyTree.Research(Technology.ArtisanPoints,ref funds) &&
            g.BeginNextTurn() && g.districtEvents.military==4 && g.districtEvents.artisan==3,"research cap and refresh");
        var worker=g.blacksmithWorkshop.Artisan;
        worker.trait=new CharacterTrait(TraitId.建筑师);
        worker.AddProductionExperience(20000);
        for(int i=0;i<10;i++)
            Check(ArtisanGrowth.Train(worker,ArtisanGrowth.Treasure) && ArtisanGrowth.Train(worker,ArtisanGrowth.Salvage),
                "treasure and salvage "+i);
        worker.skills.Add(new GameSkill("artisan_forging_1","旧版提速",SkillType.Production,2));
        var copy=g.TurnRoundtrip();
        Check(ArtisanGrowth.LootPercent(copy.playerTeams.Base)==30 && ArtisanGrowth.ChestChance(10,copy.playerTeams.Base)==13 &&
            copy.blacksmithWorkshop.Artisan.skills.All(s=>!ArtisanGrowth.RetiredSpeed(s.id)), "base benefits and legacy skills on reload");
        Debug.Log("PASS turn start, stock, sale, 22-job FIFO, partial save, blessings, capacity and point research, base treasure");
        // 独立开局，在第 1 天签署两份契约，不依赖生产测试的时间和物资。
        g=gameObject.AddComponent<GamePlaceholder>();
        g.CreateWorld();
        Check(g.gold==5000 && g.DistrictMode && g.blacksmithWorkshop.Artisan!=null && g.playerTeams.Base.Characters.CraftsmanCount==0 &&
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
        g.blacksmithWorkshop.forgeSpent=190; // 仅剩一件铁剑的产能
        Check(g.blacksmithWorkshop.TryEnqueueBlueprint(forge,sword,g.inventory,out var reason),reason);
        g.blacksmithWorkshop.ExecuteQueue(forge,g.inventory);
        foreach(var req in sword.materialRequirements)
            g.inventory.Receive(ItemRegistry.CreateInstance(req.id).ToInventoryItem(req.amount));
        Check(g.blacksmithWorkshop.TryEnqueueBlueprint(forge,sword,g.inventory,out _) &&
            g.blacksmithWorkshop.GetQueue(forge).Count==1,"carry second sword over deadline");
        var beforeHold=g.industries.Sum(a=>a.stock.Sum(s=>s.quantity));
        Check(g.pendingPactDay==0 && g.fealty.Credit==initial+9*daily,"before payment");
        var h=g.TurnRoundtrip();
        Check(h.industries.Sum(a=>a.stock.Sum(s=>s.quantity))==beforeHold,"no estate output before pact confirmation");
        var contract=h.fealty.Find(0);
        var line=contract.orders.First();
        h.cityInterfaceLocation=h.playerTeams.BaseCity;
        Check(h.Today==start+9 && h.pendingPactDay==0 && h.SupplyCount(line,EquipmentQuality.Holy)==1,"last day output");
        Check(h.SupplyLord(h.cityInterfaceLocation,line,EquipmentQuality.Holy)==1 && h.SupplyLord(h.cityInterfaceLocation,line,EquipmentQuality.Holy)==0,"deliver once");
        levy=h.fealty.temporary.active.Single();
        Check(levy.Deadline==h.Today && levy.paidDays==9,"temporary contract handoff");
        for(int i=0;i<2;i++)
        {
            var resource=ItemRegistry.CreateInstance(levy.materials[i]);
            resource.SetQuality(ItemQuality.Normal);
            h.inventory.Receive(resource.ToInventoryItem(50));
            Check(h.SubmitLevy(h.cityInterfaceLocation,levy,i)==50 && h.SubmitLevy(h.cityInterfaceLocation,levy,i)==0,"levy only once");
        }
        Check(levy.Completed,"temporary reward");
        int expected=initial+10*daily-contract.Penalty;
        var gain=h.OpeningBatchBounds();
        h.cityInterfaceLocation=null;
        Check(h.BeginNextTurn(),"settle immediately");
        int supply=h.industries.Sum(a=>a.stock.Sum(s=>s.quantity))-beforeHold;
        Check(gain.min>0 && supply>=gain.min && supply<=gain.max,"one estate delivery after confirmation");
        Check(h.blacksmithWorkshop.GetQueue(forge).Count==1,"no premature day 11 work");
        h.blacksmithWorkshop.ExecuteQueue(forge,h.inventory);
        Check(h.Today==start+10 && h.pendingPactDay==0 && h.fealty.Credit==expected &&
            contract.deadline==start+19 && h.ledger.products==1 && h.blacksmithWorkshop.GetQueue(forge).Count==0 &&
            h.SupplyLord(null,line,EquipmentQuality.Holy)==0,"new-day production cannot satisfy expired contract");
        int following=h.fealty.DailyTotal;
        Check(h.BeginNextTurn() && h.fealty.Credit==expected+following,"no double charge");
        Debug.Log("PASS day 10 immediate delivery after reload, both contracts closed before day 11, continuing income");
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
                old.playerTeams.Teams.All(t=>t.Characters.CraftsmanCount==0), "legacy migration");
            Check(old.TurnRoundtrip().Today==old.Today, "converted save");
            Debug.Log("PASS legacy archive migration and resave");
        }
    }
}
