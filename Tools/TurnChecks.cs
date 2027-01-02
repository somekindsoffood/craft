// 在隔离 Unity 工程中把本文件与 Assets/Scripts 一起编译，用 -executeMethod TurnChecks.Run 验证。
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using K = CityBuildingKind;
using A = ArtisanAction;

public static class TurnChecks
{
    public static void CheckCampLoot()
    {
        var rng = new System.Random(450528);
        int samples = 0;
        foreach (var template in CampRegistry.Definitions)
        foreach (bool elite in new[] { false, true })
        {
            var camp = new CampInstance { definition = template, isElite = elite };
            for (int i = 0; i < 1000; i++)
            {
                var loot = CampManager.GenerateLoot(camp, 0, rng);
                int value = 0;
                foreach (var stack in loot.materials)
                {
                    var item = stack.definition;
                    int maximum = ItemRegistry.MaterialTier(template.rank);
                    if (!CitySupply.Basic(item.type) || item.rank < 1 || item.rank > maximum ||
                        item.value <= 0 || stack.quantity <= 0 || TreasureChest.IsChest(item.id))
                        throw new Exception($"Invalid camp material: {template.id} / {item.id}");
                    value += stack.TotalValue;
                }
                if (value < loot.targetMaterialValue || value != loot.actualMaterialValue)
                    throw new Exception($"Incorrect camp budget: {template.id}");
                samples++;
            }
        }
        if (samples == 0) throw new Exception("Missing camp templates");
        Debug.Log($"Camp loot passed: {samples} rolls");
    }

    public static void CheckShardRewards()
    {
        void Check(bool ok,string hint)
        {
            if(!ok) throw new Exception("Shard rewards: "+hint);
        }
        ManaShard Shard(GameItem item)
        {
            var s=ManaShard.Find(item?.definitionId);
            Check(s!=null && item.type==ItemType.ManaShard && s.tier==item.rank &&
                s.capacity>=1 && s.capacity<=6 && s.affinityLevel>=1 && s.affinityLevel<=3,"invalid shard");
            return s;
        }
        var rng=new System.Random(18421);
        var bag=new InventorySystem(8,false);
        try
        {
            var rewards=new List<InventoryItem>();
            var plans=new List<string>();
            var pool=new ChestRewards.Pool(ChestType.Runes,"残片测试",
                new ChestRewards.Option(ChestRewards.Reward.Rune,100));
            for(int rank=1;rank<=7;rank++)
            {
                for(int i=0;i<100;i++)
                {
                    rewards.Clear();
                    string line=pool.Draw(rank,ChestSize.Huge,0,rng,bag.Blueprints,rewards,plans);
                    Check(rewards.Count==1 && rewards[0].quantity==1 && line.Contains(rewards[0].displayName),"one chest drop");
                    Shard(rewards[0].item);
                }
                foreach(var kind in new[]{K.SiteMonastery,K.Altar})
                {
                    var city=new WorldLocation();
                    CitySupply.RestockExtras(new CityBuilding{city=city,kind=kind,level=1},rank,1,rng);
                    var good=city.marketGoods.Single();
                    Check(good.Tradable && ManaShard.Find(good.definitionId)?.tier==ItemRegistry.MaterialTier(rank),"city stock "+kind);
                }
            }
            foreach(var poolWithTheme in ChestRewards.Themes)
            for(int i=0;i<100;i++)
            {
                rewards.Clear();
                string line=poolWithTheme.Draw(3,ChestSize.Huge,0,rng,bag.Blueprints,rewards,plans);
                Check(rewards.All(r=>r.item?.type!=ItemType.Rune),"loose rune in "+poolWithTheme.name);
                if(line.Contains("魔力残片"))
                {
                    var s=Shard(rewards.Single().item);
                    if(poolWithTheme.name=="青藤") Check(s.affinity==ManaShard.OriginAffinity(RuneOrigin.Nature),"origin");
                    if(poolWithTheme.name=="猎鹰") Check(s.affinity==(int)RuneType.Battle,"type");
                }
            }
            for(int tier=1;tier<=4;tier++)
            {
                int count=0;
                LandIndustry.Produce(new CityBuilding{kind=K.RelicWorks,level=tier},tier,false,rng,(item,n)=>{
                    Check(item.type!=ItemType.Rune,"land rune");
                    if(item.type!=ItemType.ManaShard) return;
                    Check(Shard(item).tier==tier,"land tier");
                    count+=n;
                });
                Check(count==1,"one land shard");
            }
            var g=new GuildOffice{kind=Guild.Magic,reputation=500};
            for(int a=0;a<ManaShard.Affinities;a++)
            {
                g.focus=a+1;
                foreach(int index in new[]{0,7,11})
                {
                    var lot=GuildSupply.Roll(g,index,bag,rng,requested:GuildProduct.Rune,fixedTier:3);
                    Check(lot.goods.Count==(index==11?3:1) && lot.goods.All(x=>Shard(x.item).affinity==a) &&
                        lot.goods.Select(x=>x.item.definitionId).Distinct().Count()==lot.goods.Count,"guild focus "+a);
                }
            }
            Debug.Log("PASS mana shard rewards: single draws, themed chests, city and land, all guild affinities");
        }
        finally {bag.Dispose();}
    }

    public static void Run()
    {
        CheckCampLoot();
        CheckShardRewards();
        var root=new GameObject("Turn checks");
        root.SetActive(false);
        var keys=new[]{"Craft.TestScenario","Craft.Tutorial","Craft.World.Size","Craft.World.Seed","Craft.FastMode","Craft.World.TerrainVersion","Craft.World.Settlements"};
        var prefs=keys.ToDictionary(k=>k,k=>PlayerPrefs.HasKey(k)?PlayerPrefs.GetInt(k):(int?)null);
        try
        {
            int[] values={15,1,0,12345,1,3,12}; // 旧版残留的测试编号不能再切换开局。
            for(int i=0;i<keys.Length;i++) PlayerPrefs.SetInt(keys[i],values[i]);
            root.AddComponent<GamePlaceholder>().TestTimedWorkshop();
            root.AddComponent<GamePlaceholder>().TestShopScreens();
            root.AddComponent<GamePlaceholder>().TestBudget();
            root.AddComponent<GamePlaceholder>().TestShopEconomy();
            root.AddComponent<GamePlaceholder>().TestSalvage();
            root.AddComponent<GamePlaceholder>().TestSocketRecovery();
            root.AddComponent<GamePlaceholder>().TestBlueprintRewardSources();
            root.AddComponent<GamePlaceholder>().TestBlueprintUniqueness();
            root.AddComponent<GamePlaceholder>().TestMasters();
            root.AddComponent<GamePlaceholder>().TestArtisanActions();
            root.AddComponent<GamePlaceholder>().TestVisitorBell();
            root.AddComponent<GamePlaceholder>().TestIntroHeroesAndGems();
            root.AddComponent<GamePlaceholder>().TestNoticeFees();
            root.AddComponent<GamePlaceholder>().TestShopBoard();
            root.AddComponent<GamePlaceholder>().TestDisplayPreference();
            root.AddComponent<GamePlaceholder>().TestGuestDeals();
            root.AddComponent<GamePlaceholder>().TestVisitorBlessing();
            root.AddComponent<GamePlaceholder>().TestPolish();
            root.AddComponent<GamePlaceholder>().TestVisitors();
            root.AddComponent<GamePlaceholder>().TestVisitorDesk();
            root.AddComponent<GamePlaceholder>().TestVisitorChoiceAndQueue();
            root.AddComponent<GamePlaceholder>().TestTaskDemandAndSkillReset();
            root.AddComponent<GamePlaceholder>().TestRefinementWatch();
            root.AddComponent<GamePlaceholder>().TestMergedStations();
            root.AddComponent<GamePlaceholder>().TestDistricts();
            root.AddComponent<GamePlaceholder>().TestDistrictVisits();
            root.AddComponent<GamePlaceholder>().TestTradeSample();
            root.AddComponent<GamePlaceholder>().TestLordSample();
            root.AddComponent<GamePlaceholder>().TestCreditRecall();
            root.AddComponent<GamePlaceholder>().TestCallFailure();
            root.AddComponent<GamePlaceholder>().TestFundingOnly();
            root.AddComponent<GamePlaceholder>().TestCallPublication();
            root.AddComponent<GamePlaceholder>().TestFacilities();
            root.AddComponent<GamePlaceholder>().TestDispatchDates();
            root.AddComponent<GamePlaceholder>().TestDistrictResponses();
            root.AddComponent<GamePlaceholder>().TestLordHall();
            root.AddComponent<GamePlaceholder>().TestLordChoices();
            root.AddComponent<GamePlaceholder>().TestLordPerfect();
            root.AddComponent<GamePlaceholder>().TestLordEscrow();
            root.AddComponent<GamePlaceholder>().TestLordRefund();
            root.AddComponent<GamePlaceholder>().TestLordCampaign();
            root.AddComponent<GamePlaceholder>().TestTurnIntegration();
            root.AddComponent<GamePlaceholder>().TestTurns();
            root.AddComponent<GamePlaceholder>().TestTeamShowcase();
            root.AddComponent<GamePlaceholder>().TestEnchantShowcase();
            root.AddComponent<GamePlaceholder>().TestProcessingShowcase();
            root.AddComponent<GamePlaceholder>().TestRuneWorkshop();
            root.AddComponent<GamePlaceholder>().TestOldQualitySave();
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            foreach (var p in prefs)
                if (p.Value.HasValue) PlayerPrefs.SetInt(p.Key,p.Value.Value); else PlayerPrefs.DeleteKey(p.Key);
            // 批处理退出前显式落盘，避免测试期间的 Save 让临时剧本和地图参数留在本机。
            PlayerPrefs.Save();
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

    internal void TestTimedWorkshop()
    {
        void Check(bool ok,string hint){ if(!ok) throw new Exception("Timed workshop: "+hint); }
        CreateWorld(lesson:true);
        var smith=blacksmithWorkshop;
        var plan=EquipmentRegistry.Find("iron_sword_001");
        foreach(var mat in plan.materialRequirements)
            inventory.Receive(ItemRegistry.CreateInstance(mat.id).ToInventoryItem(80));
        const BlacksmithFunction forge=BlacksmithFunction.Forging;
        for(int n=0;n<3;n++)
            Check(smith.TryEnqueueBlueprint(forge,plan,inventory,out var reason),reason);
        var jobs=smith.GetQueue(forge);
        float price=jobs[0].durationSeconds;
        smith.AdvanceProduction(5,inventory);
        Check(jobs.Count==3 && jobs[0].Progress==0 && smith.forgeSpent==0,"wait for execute");
        smith.StartQueue(forge);
        gameSettingsOpen=true;
        TickWorkshop(5);
        Check(smith.forgeSpent==0 && jobs[0].Progress==0,"pause");
        gameSettingsOpen=false;
        TickWorkshop(1.5f);
        smith.CollectFinished(inventory);
        Check(Mathf.Abs(jobs[0].Progress-.5f)<.001f && jobs[1].Progress==0 &&
            !smith.TryCancelJob(forge,jobs[0].id,inventory,out _),"halfway");
        var copy=TurnRoundtrip();
        smith=copy.blacksmithWorkshop;
        jobs=smith.GetQueue(forge);
        int stored=0;
        smith.OutputStored+=j=>stored++;
        smith.StartQueue(forge);
        smith.AdvanceProduction(1.49f,copy.inventory);
        Check(stored==0 && jobs.Count==3,"not before 3s");
        smith.AdvanceProduction(.01f,copy.inventory);
        Check(stored==1 && jobs.Count==2 && Mathf.Abs(smith.forgeSpent-price)<.001f,$"resume once {stored} {jobs.Count} {smith.forgeSpent} / {price}");
        smith.AdvanceProduction(3.75f,copy.inventory);
        Check(stored==2 && jobs.Count==1 && Mathf.Abs(jobs[0].Progress-.25f)<.001f,"frame remainder");
        smith.AdvanceProduction(2.25f,copy.inventory);
        Check(stored==3 && !smith.Producing && jobs.Count==0,"three crafts in nine seconds");
        Check(smith.TryEnqueueBlueprint(forge,plan,copy.inventory,out var msg),msg);
        float half=jobs[0].durationSeconds*.5f;
        smith.forgeSpent=smith.DailyCapacity(forge)-half;
        smith.StartQueue(forge);
        smith.AdvanceProduction(5,copy.inventory);
        Check(!smith.Producing && jobs.Count==1 && Mathf.Abs(jobs[0].Progress-.5f)<.001f,"partial day");
        smith.BeginDay();
        smith.StartQueue(forge);
        smith.AdvanceProduction(1.5f,copy.inventory);
        Check(stored==4 && jobs.Count==0 && Mathf.Abs(smith.forgeSpent-half)<.001f,"cross-day remainder");
        smith.BeginDay();
        Check(smith.TryEnqueueBlueprint(forge,plan,copy.inventory,out msg),msg);
        copy.presentTurn=true;
        int day=copy.Today;
        Check(copy.BeginNextTurn() && copy.finishingProduction && copy.Today==day,"turn waits for production");
        copy.TickWorkshop(3);
        Check(!smith.Producing && stored==5 && copy.craftArrivals.Any(f=>f.deliver),"automatic execution and delivery");
        copy.TickWorkshop(1.2f);
        copy.SettleTurnAfterProduction();
        Check(copy.Today==day+1 && smith.forgeSpent==0 && copy.craftArrivals.Count==0,"turn completes");
        Debug.Log("PASS timed workshop: execute, pause, 3s, save/load, sequential queue, end of turn, carry-over capacity");
    }

    internal void TestShopScreens()
    {
        void Check(bool ok,string hint){if(!ok) throw new Exception("Shop screens: "+hint);}
        CreateWorld(startVisitors:true);
        PopulateVisitorShowcase();
        OpenBaseBlacksmith();
        var guests=visitors.slots;
        Check(VisitorShowcase && inventory.Counter.OpenSlots==6 && guests.All(v=>v!=null),"six visitors");
        Check(inventory.Pending.Count==0 && inventory.Used<inventory.Capacity,"visitor samples fit with room to trade");
        Check(guests.Select(v=>v.type).Distinct().Count()==4 &&
              guests.SelectMany(v=>v.deal.units).Select(u=>u.kind).Distinct().Count()==3,"guest mix");
        Check(guests.Last().deal.Total==15,"full guest "+guests.Last().deal.Total);
        Check(guilds.offices.Count(g=>g.lord!=null && LocalOffice(g))==1 && FirstOffice.lord!=null,"local lord first");
        var id=EquipmentBlueprintItemRules.GetItemId("doc_accessory_394");
        var plan=new ItemDefinition{id=id,displayName="图纸",type=ItemType.Special}.CreateInstance().ToInventoryItem();
        var text=Describe(plan,1);
        Check(new[]{"简易发条","1阶","科学部件","特殊图纸","实用","10%"}.All(text.Contains),"guild plan detail");
        OpenCityTool(CityTool.Budget);
        HandleEscape();
        Check(cityTool==CityTool.None && blacksmithInterfaceOpen,"budget closes to shop");
        ResetEncyclopedia();
        encyclopediaConcept=1;
        FilterCatalogEquipment();
        Check(catalogPlans.Count==EquipmentRegistry.Definitions.Count,"catalog includes unlearned plans");
        for(int i=0;i<EquipmentSpecializationRules.Definitions.Count;i++)
        {
            selectedBlueprintTypeFilter=i+1;
            var category=EquipmentSpecializationRules.Definitions[i].category;
            Check(EquipmentRegistry.Definitions.All(def=>BlueprintMatchesTypeFilter(def)==(category==def.category)),"filter "+category);
            catalogEquipmentType=category;
            FilterCatalogEquipment();
            Check(catalogPlans.Count==EquipmentRegistry.Definitions.Count(BlueprintMatchesTypeFilter)
                && catalogPlans.All(BlueprintMatchesTypeFilter),"catalog "+category);
        }
        catalogQuery="no_match";
        FilterCatalogEquipment();
        Check(catalogGear==null && catalogPlans.Count==0,"empty search clears catalog inspector");
        ResetEncyclopedia();
        selectedBlueprintTypeFilter=-1;
        cityTool=CityTool.Blueprints;
        blueprintUpgradeOpen=true;
        HandleEscape();
        Check(cityTool==CityTool.Blueprints && !blueprintUpgradeOpen,"upgrade");
        HandleEscape();
        Check(cityTool==CityTool.None && blacksmithInterfaceOpen,"blueprints");
        OpenGuildHall();
        showGuildPrivileges=true;
        HandleEscape();
        Check(tradeHallOpen && !showGuildPrivileges,"privileges");
        HandleEscape();
        Check(!tradeHallOpen && blacksmithInterfaceOpen,"guild");
        VisitTownBuilding(4);
        var city=cityInterfaceLocation;
        city.marketGoods.Clear();
        var iron=CitySupply.Pick(ItemType.Mineral,1,new System.Random(12));
        void Add(int n,int p,ItemQuality q=ItemQuality.Normal) => city.marketGoods.Add(new MarketGood{
            definitionId=iron.definitionId,displayName=iron.displayName,quantity=n,price=p,rank=1,quality=(int)q});
        Add(21,42);Add(400,1200);Add(5,15,ItemQuality.Perfect);
        var rows=OrderedGoods();
        var row=rows.First(g=>g.quality==(int)ItemQuality.Normal);
        Check(rows.Count==2 && StockCount(row)==421 && StockCost(row,24)==51,"shelf");
        Check(CitySupply.PurchasePrice(city,row,city.ownerFactionId,0,20)==18,"partial discount");
        int start=gold;
        tradeBuys.Pick(rows,row,false,false);
        quantityFocus=row;
        buyAmount=24;
        BuyBatch();
        Check(gold==start-51 && city.marketGoods[0].quantity==397 && city.marketGoods[0].price==1191,"partial purchase "+tradingNotice);
        Check(StockMax(selectedTradingGood)==176,"warehouse limit "+StockMax(selectedTradingGood));
        quantityFocus=selectedTradingGood; buyAmount=177;
        BuyBatch();
        Check(gold==start-51 && city.marketGoods[0].quantity==397,"overflow blocked");
        tradeMenuSide=2;
        HandleEscape();
        Check(tradeMenuSide==0 && !blacksmithInterfaceOpen,"context");
        HandleEscape();
        Check(blacksmithInterfaceOpen && !gameSettingsOpen,"market to forge");
        var mixed=new VisitDeal();
        for(int n=0;n<=2;n++)
        {
            var request=new VisitUnit();
            for(int j=0;j<n;j++) request.extras.Add(new VisitExtra());
            mixed.units.Add(request);
        }
        var mixedLayout=new DealLayout(mixed,704);
        Check(mixedLayout.Row(0).width<mixedLayout.Row(1).width &&
              mixedLayout.Row(1).width<mixedLayout.Row(2).width &&
              mixedLayout.Row(0).x==mixedLayout.Row(2).x &&
              mixedLayout.Row(2).xMax<=mixedLayout.content.width &&
              mixedLayout.Choices(0,4).x>mixedLayout.viewport.x+mixedLayout.Row(2).xMax,"adaptive demand widths");
        foreach(var guest in guests)
        {
            InspectVisit(guest);
            var d=guest.deal;
            var layout=new DealLayout(d,704);
            for(int i=0;i<d.units.Count;i++)
            {
                var rowRect=layout.Row(i);
                SelectDemand(i);
                var unit=d.units[i];
                Check(demandPopup && demandIndex==i && rowRect==new DealLayout(d,704).Row(i),"stable demand row");
                Check(rowRect.y>=0 && rowRect.yMax<=layout.content.height && layout.tracker.yMax<=704 &&
                      layout.viewport.yMax<layout.tracker.y && rowRect.size==new DealLayout(d,840).Row(i).size &&
                      rowRect.size==mixedLayout.Row(unit.extras.Count).size &&
                      (i==0 || layout.Row(i-1).yMax<rowRect.y),"bubble spacing");
                Check(layout.Row(d.units.Count-1).yMax-layout.MaxScroll<=layout.viewport.height &&
                    (d.units.Count<=4 || layout.MaxScroll>0),"scroll reaches last row");
                var actions=GuestChoices(guest,unit);
                Check(actions.Count>0 && actions.Exists(c=>c.text=="讲价" && !c.tip.Contains("成功率")) &&
                      actions.Exists(c=>c.text.StartsWith(unit.Selling?"买入":"接取")),"contextual actions");
                foreach(string mode in new[]{"","讲价","协商","品质","结束"})
                {
                    demandMode=mode;
                    var chips=GuestChoices(guest,unit);
                    var group=layout.Choices(i,chips.Count);
                    Check(group.x>layout.viewport.x+rowRect.xMax && group.xMax<=DealLayout.Width &&
                          group.y>=50 && group.yMax+35<=layout.height,"options fit "+mode);
                }
                demandMode="";
                actions.First(c=>c.text=="讲价").run();
                var prices=GuestChoices(guest,unit);
                Check(demandMode=="讲价" && prices.Count==5,"bargain tiers");
                for(int k=0;k<4;k++)
                {
                    int rate=(unit.Selling?new[]{10,20,30,40}:new[]{10,20,30,50})[k];
                    Check(prices[k].text==(unit.Selling?"降":"涨")+rate+"%" && !prices[k].tip.Contains("成功率"),
                        "bargain amount and hidden odds");
                }
                HandleEscape();
            }
            SelectDemand(d.units.Count-1);
            Check(!demandPopup,"second click closes");
        }
        InspectVisit(guests[0]);
        var basic=guests[0].deal.units[0];
        SelectDemand(0);
        GuestChoices(guests[0],basic).First(c=>c.text=="交付").run();
        var auto=GuestChoices(guests[0],basic);
        Check(auto[0].text=="一键交付" && auto[0].run!=null && auto[0].coins==basic.Price &&
            auto[1].text.StartsWith("上限") && auto[2].text=="保护额外加工" && auto[3].text=="手动选择","group and quote");
        auto[1].run();
        HandleEscape();
        Check(demandMode=="交付" && demandPopup,"quality returns to delivery");
        HandleEscape();
        GuestChoices(guests[0],basic).First(c=>c.text=="接取委托").run();
        Check(!demandPopup && basic.Active && !GuestChoices(guests[0],basic).Exists(c=>c.text=="讲价"),"accept from bubbles");
        SelectDemand(0);
        GuestChoices(guests[0],basic).First(c=>c.text=="交付").run();
        basic.Line.amount+=1000;
        var blocked=GuestChoices(guests[0],basic);
        Check(blocked[0].run==null && blocked[0].coins==0 && blocked[3].run!=null,"disable incomplete auto, keep manual");
        basic.Line.amount-=1000;
        var preview=PreviewVisit(basic.order,visitCap,allowFinished);
        var item=preview.picks[0].item.equipment;
        item.isLocked=true;
        var previous=basic.Line.amount;
        basic.Line.amount=inventory.GetItems().Where(x=>x.equipment==item ||
            basic.Line.Matches(x,visitCap,allowFinished)).Sum(x=>x.quantity);
        Check(GuestChoices(guests[0],basic)[0].run==null,"locked equipment excluded");
        item.isLocked=false;
        int decor=item.decorationStyleRank;
        item.decorationStyleRank=1;
        auto=GuestChoices(guests[0],basic);
        Check(auto[0].run==null,"extra processing protected");
        auto[2].run();
        Check(GuestChoices(guests[0],basic)[0].run!=null,"allow extra processing");
        auto[2].run();
        item.decorationStyleRank=decor;
        var originalQuality=item.quality;
        item.SetQuality(EquipmentQuality.Holy);
        Check(GuestChoices(guests[0],basic)[0].run==null,"over delivery grade cap");
        item.SetQuality(originalQuality);
        basic.Line.amount=previous;
        Check(GuestChoices(guests[0],basic)[0].run!=null,"enable after restock");
        var full=guests.Last();
        var dFull=full.deal;
        Check(dFull.ShowGift(Today) && !dFull.GiftEligible && dFull.lockedGift!=null &&
            dFull.lockedGift.coins>0 && dFull.lockedGift.credit>0 && dFull.lockedGift.charge==10 &&
            VisitDeal.ComboChargePercent(4)==10 && VisitDeal.ComboCreditPercent(5)==4 &&
            VisitDeal.ComboChargePercent(15)==100 && !guests[0].deal.HasGiftTier,"icon preview and gift tiers");
        Check(guests[3].deal.Total==6 && guests[3].deal.ShowGift(Today) &&
            !guests[1].deal.ShowGift(Today) && !guests[0].deal.ShowGift(Today),"gift starts at six");
        dFull.units[0].closed=true;
        Check(!dFull.ShowGift(Today),"no gift after missed order");
        dFull.units[0].closed=false;
        var promised=dFull.lockedGift;
        int promisedCoins=promised.coins;
        dFull.units[0].adjustment+=15;
        LockGuestGift(full,new System.Random(1));
        Check(dFull.lockedGift==promised && promisedCoins==promised.coins && dFull.Combo==0 &&
            !dFull.rewardPaid,"initial quote locked before interaction");
        InspectVisit(full);
        SelectDemand(0);
        GuestChoices(guests.Last(),guests.Last().deal.units[0]).First(c=>c.text=="协商").run();
        HandleEscape();
        Check(demandMode=="" && demandPopup,"negotiate");
        HandleEscape();
        Check(!demandPopup && selectedRequest!=null,"unit popup");
        HandleEscape();
        Check(selectedRequest==null && !gameSettingsOpen,"guest");
        HandleEscape();
        Check(gameSettingsOpen && Time.timeScale==0,"pause");
        HandleEscape();
        Check(!gameSettingsOpen,"resume");
        Debug.Log("SHOP SCREENS PASS");
    }

    internal void TestBudget()
    {
        void Check(bool ok,string hint){if(!ok) throw new Exception("Budget: "+hint);}
        CreateWorld();
        Check(ledger.previous==null && ShopRent==0 && ShopTax==0 && CounterFee==0 &&
            BlacksmithFunctionRules.Stations.All(s=>blacksmithWorkshop.DailyCapacity(s)==100),"initial");
        for(int day=1;day<=3;day++)
        {
            Check(Today==day && ShopRent==0 && ShopTax==0 && BeginNextTurn(),"opening exemptions");
            Check(ledger.previous.rent==0 && ledger.previous.tax==0 &&
                !ledger.summary.Any(s=>s.Contains("前三回合")),"no opening message");
        }
        int start=gold;
        EarnGold(500);ledger.sales+=500;
        EarnGold(135);gold-=165;
        var saved=TurnRoundtrip();
        Check(saved.ledger.income==635 && saved.ledger.sales==500 && saved.ShopRent==50 &&
            saved.ShopTax==40 && saved.ExpectedSpending==90+saved.PlayerUpkeep(),"live forecast on reload");
        long forecast=saved.ExpectedSpending;
        Check(saved.BeginNextTurn(),"settle");
        var copy=saved.TurnRoundtrip();
        var receipt=copy.ledger.previous;
        Check(receipt.income==635 && receipt.sales==500 && receipt.opening==start &&
            receipt.closing==copy.gold && receipt.Spending==165+forecast && receipt.OtherCosts==165 &&
            receipt.rent==50 && receipt.tax==40 && copy.ledger.income==0 && copy.ShopTax==0,"gross totals and reset");
        Debug.Log("PASS budget, forecast, gross income and expenses, opening exemptions and reload");
    }

    internal void TestBlueprintUniqueness()
    {
        void Check(bool value,string issue){if(!value)throw new Exception("Blueprint uniqueness: "+issue);}
        CreateWorld(lesson:false);
        var rng=new System.Random(8126);
        var board=districtEvents.At(playerTeams.BaseCity);
        AddDistrictVisit(board,SiteKind.Blueprint,rng);
        var shop=board.entries.First(e=>e.Visit?.site.kind==SiteKind.Blueprint).Visit.site;
        var guild=guilds.offices.First(g=>g.kind==Guild.Forge);
        var other=guilds.offices.First(g=>g.kind==Guild.Jewel);
        guild.credit=other.credit=100000;
        guild.Supply(inventory,rng);
        other.Supply(inventory,rng);
        var mission=CreateLordOrder(board,LordKind.军需储备,1,1,rng);
        missionManager.GetAvailable(board.city).Add(mission);
        var issued=new List<string>();
        foreach(var product in new[]{GuildProduct.Plan,GuildProduct.GemPlan})
        {
            var lot=GuildSupply.Roll(guild,0,inventory,rng,requested:product,fixedTier:3);
            var paper=BlueprintOffer.Find(lot.goods[0].item.definitionId);
            Check(paper!=null && !inventory.Blueprints.HasBlueprint(paper.id),"already owned");
            issued.Add(paper.id);
            guild.lots[0]=lot;
            other.lots[0]=new GuildLot{product=product,goods=new(){lot.goods[0]},price=lot.price};
            var stale=other.lots[0];
            var seller=visitors.slots[0]=new Visitor {wares=new(){stale},staysUntil=Today+2};
            var sale=new VisitUnit{kind=DemandKind.出售,order=new Visitor{wares=new(){stale}}};
            var counter=visitors.slots[1]=new Visitor{deal=new VisitDeal{units=new(){sale}},staysUntil=Today+2};
            var ad=new AdventureSite.Offer{blueprint=paper,price=40};
            shop.offers.Add(ad);
            progression.choices.Add(new ShopProgress.Choice{plan=true,tier=paper.rank,options=new(){paper.id}});
            var prize=new LordPrize{item=lot.goods[0]};
            mission.commission.prizes.Add(prize);
            long before=guild.credit, credit=other.credit;
            int cash=gold;
            guild.Exchange(lot,BuildingDay,inventory,craftBlessing,rng);
            Check(guild.credit==before-lot.price && inventory.Blueprints.HasBlueprint(paper.id),"first purchase");
            Check(!VisitOffers(shop).Contains(ad),"offer still selectable");
            RefreshLearnedPlans();
            Check(!shop.offers.Contains(ad) && guild.lots.Count==12 && other.lots[0].goods.Count==0,"live withdrawal");
            Check(!visitors.Waiting(seller) && !visitors.Waiting(counter),"visitor withdrawal");
            Check(progression.choices.Last().options.Count==0 && prize.item.item.definitionId==EquipmentBlueprintItemRules.ScrollId,"pending rewards");
            BuyVisitorLot(seller,stale);
            other.Exchange(stale,BuildingDay,inventory,craftBlessing,rng);
            Check(!shop.Buy(ad,SiteTime,inventory,ref gold,out _) && gold==cash && other.credit==credit,"stale quote charged");
        }
        var saved=TurnRoundtrip();
        Check(issued.All(saved.inventory.Blueprints.HasBlueprint) &&
            saved.guilds.offices.All(g=>!g.lots.Any(l=>l.OwnedPlan(saved.inventory))) &&
            saved.districtEvents.cities.SelectMany(c=>c.entries).All(e=>
                e.Visit?.site.offers.Any(a=>a.blueprint!=null && issued.Contains(a.blueprint.id))!=true),"save restore");

        inventory.Blueprints.UnlockAllBlueprints();
        foreach(var g in guilds.offices)
        {
            g.Supply(inventory,rng);
            Check(!g.lots.Any(l=>l.product is GuildProduct.Plan or GuildProduct.GemPlan),"sold-out guild "+g.kind);
        }
        foreach(var kind in new[]{SiteKind.Blueprint,SiteKind.BlackMarket})
            Check(!new AdventureSite(kind,0,420,buyer:inventory).offers.Any(o=>o.blueprint!=null),"merchant pool");
        int draws=0;
        for(int tier=1;tier<=7;tier++)for(int theme=0;theme<3;theme++)
        {
            var plans=new List<string>();
            var drops=new List<InventoryItem>();
            for(int i=0;i<100;i++)
            {
                ChestRewards.Themes[tier-1,theme].Draw(tier,ChestSize.Huge,i%10,rng,inventory.Blueprints,drops,plans);
                draws++;
            }
            Check(plans.Count==0 && drops.All(x=>BlueprintOffer.Find(x.item?.definitionId)==null),"fully learned chest "+tier);
        }
        Debug.Log("PASS duplicate equipment and gem plans, merchants, visitors, guilds, pending rewards, save and "+draws+" chest draws");
    }

    internal void TestBlueprintRewardSources()
    {
        CreateWorld(lesson:false);
        var smith = blacksmithWorkshop.Artisan;
        var plans = inventory.Blueprints;
        int Count() => EquipmentRegistry.Definitions.Count(d => plans.IsUnlocked(d.id));
        int initial = Count();
        GrantProductionExperience(smith, ArtisanGrowth.ExperienceForLevel(5), true);
        foreach (string id in new[] { "production_forging_forging_1", "production_forging_forging_2" })
            if (smith.GetSkillLevel(id, SkillType.Production) == 0 && !ArtisanGrowth.Train(smith, id))
                throw new Exception("Could not learn " + id);
        if (!BeginNextTurn() || Count() != initial || !progression.choices.Any(c => c.plan))
            throw new Exception("Branch training must leave only the level reward choice");

        var first = EquipmentRegistry.Definitions.First(d => d.rank == 1 && plans.IsUnlocked(d.id));
        void Complete(EquipmentDefinition d, EquipmentQuality quality)
        {
            var item = d.CreateInstance();
            item.quality = quality;
            plans.RegisterCraft(d.id, quality);
            blacksmithWorkshop.CraftCompleted(item, 1f);
        }
        Complete(first, EquipmentQuality.Excellent);
        if (Count() != initial) throw new Exception("First excellent item awarded a blueprint");
        var rank = plans.Collection.ForRank(1);
        foreach (var d in rank.Blueprints.Where(d => plans.IsUnlocked(d.id)).ToArray())
        {
            foreach (EquipmentQuality quality in Enum.GetValues(typeof(EquipmentQuality))) Complete(d, quality);
            if (rank.Completion >= .5f) break;
        }
        Complete(first, EquipmentQuality.Excellent);
        if (rank.Completion < .5f || Count() != initial + 3)
            throw new Exception("Each collection threshold must reward one blueprint once");
    }

    internal void TestSocketRecovery()
    {
        void Check(bool ok,string hint){if(!ok) throw new Exception("Socket recovery: "+hint);}
        const BlacksmithFunction forge=BlacksmithFunction.Forging;
        CreateWorld(lesson:true);
        var shop=blacksmithWorkshop;
        var sword=EquipmentRegistry.Find("iron_sword_001");
        var gear=sword.CreateInstance();
        gear.socketCount=5;
        gear.runeSlotCount=7;
        gear.magicCapacity=20;
        var gem=GemRegistry.CreateInstance("gem_2",new GemAttributes{quality=177,luster=92,pattern=274,sourceStoneCount=5});
        gear.socketedGems.Add(gem);
        gear.socketedCount=1;
        gear.processMarks|=ProcessMark.Setting;
        foreach(var id in new[]{"rune_battle_attack","rune_battle_fang","rune_battle_attack"})
            Check(RuneSocketSystem.TrySocketRuneDirect(gear,RuneRegistry.Find(id).CreateInstance(),out var why),why);
        inventory.Receive(gear.ToInventoryItem());
        var a=gear.socketedRunes[0];
        var b=gear.socketedRunes[1];
        var c=gear.socketedRunes[2];
        gear.isLocked=true;
        Check(!shop.TryRemoveGem(gear,inventory,out _),"locked item");
        gear.isLocked=false;
        Check(!shop.QueueSocketRecovery(gear,new[]{a,a},inventory,out _) &&
              !shop.QueueSocketRecovery(gear,new[]{a,gem},inventory,out _) &&
              !shop.QueueSocketRecovery(gear,new[]{gem.Copy()},inventory,out _),"invalid targets");
        Check(shop.QueueSocketRecovery(gear,new[]{a,b},inventory,out var error),error);
        var job=shop.GetQueue(forge).Single();
        shop.Tick(1,inventory);
        Check(job.Progress==.5f && !shop.TryRemoveGem(gear,inventory,out _) &&
            shop.TryCancelJob(forge,job.id,inventory,out _) && gear.SocketedGem==gem &&
            gear.socketedRunes.SequenceEqual(new[]{a,b,c}) &&
            inventory.GetItems().Count(x=>x.equipment==gear)==1,"cancel untouched");
        Check(shop.QueueSocketRecovery(gear,new[]{a,b},inventory,out error),error);
        var full=InventorySystem.FieldBag();
        for(int i=0;i<full.Capacity;i++) full.Receive(sword.CreateInstance().ToInventoryItem());
        var state=UnityEngine.Random.state;
        try
        {
            // Force known outcomes without depending on a particular Unity RNG version.
            void Roll(params (GameItem part,bool success)[] outcomes)
            {
                for(int seed=0;seed<1000;seed++)
                {
                    UnityEngine.Random.InitState(seed);
                    var rng=new System.Random(UnityEngine.Random.Range(0,int.MaxValue));
                    if(outcomes.All(p=>(EquipmentSalvage.RecoverSocket(p.part,rng)!=null)==p.success))
                    {
                        UnityEngine.Random.InitState(seed);
                        return;
                    }
                }
                throw new Exception("Seed for recovery test");
            }
            Roll((a,true),(b,false));
            shop.Tick(100,full);
            job=shop.GetQueue(forge).Single();
            var shard=job.salvageDrops.Single().item;
            Check(ManaShard.Find(shard.definitionId)?.tier==a.runeAttributes.rank && gear.socketedRunes.Count==3 &&
                  !shop.TryCancelJob(forge,job.id,inventory,out _),"full bag keeps the roll");
            var copy=TurnRoundtrip();
            var restored=copy.blacksmithWorkshop;
            var waiting=restored.GetQueue(forge).Single();
            var returned=waiting.equipment;
            Check(waiting.runes[0]==returned.socketedRunes[0] && waiting.salvageDrops.Single().item.definitionId==shard.definitionId,
                "socket identity on reload");
            Roll((a,false),(b,true));
            int before=copy.inventory.GetQuantity(shard.definitionId);
            restored.CollectFinished(copy.inventory);
            restored.CollectFinished(copy.inventory);
            var items=copy.inventory.GetItems();
            Check(restored.GetQueue(forge).Count==0 && items.Count(x=>x.equipment==returned)==1 &&
                copy.inventory.GetQuantity(shard.definitionId)==before+1 && !items.Any(x=>waiting.runes.Contains(x.item)) &&
                returned.socketedRunes.Single().instanceId==c.instanceId && returned.runeSlotUsed==1 &&
                returned.magicValue==returned.RuneMagicCost && returned.SocketedGem.instanceId==gem.instanceId,
                "only chosen runes removed, one shard, no loose rune");
            Check(restored.TryRemoveGem(returned,copy.inventory,out error),error);
            var saved=copy.TurnRoundtrip();
            var gemJob=saved.blacksmithWorkshop.GetQueue(forge).Single();
            Check(gemJob.gem==gemJob.equipment.SocketedGem,"gem identity on reload");
            Roll((gem,true));
            saved.blacksmithWorkshop.FinishDay(saved.inventory);
            Check(saved.inventory.GetItems().Single(x=>x.item==gemJob.gem).item.gemAttributes.quality==177 &&
                gemJob.equipment.SocketedGem==null && gemJob.equipment.SocketLevel==5 &&
                (gemJob.equipment.processMarks&ProcessMark.Setting)==0 && gemJob.equipment.runeSlotUsed==1,
                "gem attributes and socket level preserved");
            Roll((gem,false));
            restored.FinishDay(copy.inventory);
            Check(returned.SocketedGem==null && returned.GetUsedSocketCount()==0 && returned.runeSlotUsed==1 &&
                copy.inventory.GetItems().Count(x=>x.equipment==returned)==1 &&
                !copy.inventory.GetItems().Any(x=>x.item?.instanceId==gem.instanceId),"broken gem only");
            Debug.Log("PASS socket recovery lock, cancellation, full storage, reload, independent outcomes, equipment return");
        }
        finally {UnityEngine.Random.state=state;}
    }

    internal void TestSalvage()
    {
        void Check(bool ok,string label) { if(!ok) throw new Exception("Equipment salvage: "+label); }
        const BlacksmithFunction forge=BlacksmithFunction.Forging;
        var rng=new System.Random(931197);
        int[] capacities={2,4,6,10,16,24,39};
        int[] totals=new int[9],returned=new int[9],kits=new int[9];
        int[] kitChance={0,0,0,15,25,40,55,70,85};
        int samples=0;
        foreach(var recipe in EquipmentRegistry.Definitions)
        {
            var piece=recipe.CreateInstance();
            int input=recipe.materialRequirements.Sum(x=>x.amount);
            Check(EquipmentSalvage.Capacity(piece.rank)==capacities[piece.rank-1],"work");
            for(int q=0;q<9;q++)
            {
                piece.SetQuality((EquipmentQuality)q);
                for(int j=0;j<10;j++)
                {
                    var drops=EquipmentSalvage.Roll(piece,rng);
                    var relics=drops.Where(x=>CraftRelic.Find(x.item.definitionId)!=null).ToList();
                    Check(relics.Count<=1 && (q>=5 || relics.Count==0) && (q!=8 || relics.Count==1)
                        && relics.All(x=>x.item.rank<=5 && x.item.rank>=1),"relic bounds");
                    int n=drops.Where(x=>InventorySystem.IsMaterial(x.item.type)).Sum(x=>x.quantity);
                    Check(n<input && n>0,"materials cannot make full recipe "+recipe.displayName);
                    int supplies=drops.Where(x=>x.item.type==ItemType.ProcessingSupply).Sum(x=>x.quantity);
                    Check(supplies<=1 && (q>=3 || supplies==0),"supply threshold and limit");
                    kits[q]+=supplies;
                    Check(drops.All(x=>CraftRelic.Find(x.item.definitionId)!=null ||
                        (x.item.type==ItemType.ProcessingSupply &&
                         EquipmentRefinementRules.GetRequirements(piece).Any(p=>p.ItemId==x.item.definitionId)) ||
                        recipe.materialRequirements.Any(p=>p.id==x.item.definitionId)),"recipe resources");
                    totals[q]+=input; returned[q]+=n; samples++;
                }
            }
        }
        for(int q=0;q<9;q++)
        {
            Check(Math.Abs(100f*returned[q]/totals[q]-(q<2?40:q<5?45:50))<.5f,"recovery rate "+q);
            Check(EquipmentSalvage.SupplyChance((EquipmentQuality)q)==kitChance[q] &&
                Math.Abs(100f*kits[q]/(samples/9)-kitChance[q])<3,"supply chance "+q);
        }
        int styled=0;
        foreach(var style in DecorationRegistry.Styles)
        for(int tier=1;tier<=7;tier++)
        {
            var item=EquipmentRegistry.Definitions.First(x=>x.rank==tier).CreateInstance();
            item.SetDecorationStyle(style);
            var styleParts=EquipmentSalvage.Roll(item,rng).Where(x=>x.item.type==ItemType.Decoration).ToList();
            int value=styleParts.Sum(x=>x.quantity*x.item.decorationAttributes.decorationValue);
            Check(styleParts.All(x=>x.item.definitionId.StartsWith($"deco_item_{(int)style.race}_")) &&
                value<=40*tier && value>40*tier-3,"style recovery "+style.id+" "+tier);
            styled++;
        }
        Debug.Log($"PASS salvage supplies {string.Join(",",kits)} per {samples/9} and {styled} style cases");
        Check(Enumerable.Range(0,100).Count(i=>EquipmentSalvage.RelicTier(7,i)==5)==75 &&
            Enumerable.Range(0,100).Count(i=>EquipmentSalvage.RelicTier(6,i)==5)==35,"five tier relics");

        CreateWorld(lesson:true);
        var shop=blacksmithWorkshop;
        var sword=EquipmentRegistry.Find("iron_sword_001");
        var inputId=sword.materialRequirements.Single().id;
        var first=sword.CreateInstance().ToInventoryItem();
        var high=EquipmentRegistry.Definitions.First(d=>d.rank==7).CreateInstance().ToInventoryItem();
        high.equipment.SetQuality(EquipmentQuality.Holy);
        high.equipment.SetDecorationStyle(DecorationRegistry.Styles.Last());
        inventory.Receive(first);
        inventory.Receive(high);
        first.equipment.isLocked=true;
        Check(!shop.QueueSalvage(new[]{high,first},inventory,out _) && inventory.ContainsItem(high),"atomic lock");
        first.equipment.isLocked=false;
        Check(!shop.QueueSalvage(new[]{first,first},inventory,out _) &&
            !shop.QueueSalvage(new[]{sword.CreateInstance().ToInventoryItem()},inventory,out _),"duplicate and foreign");
        Check(!CanShowSalvage(high),"default epic protection");
        var socket=GemRegistry.CreateInstance(GemRegistry.Definitions.First(d=>d.rank==5).id,
            new GemAttributes{quality=233,luster=92,pattern=274,sourceStoneCount=5});
        var rune=RuneRegistry.Definitions.First(d=>d.magic==4).CreateInstance();
        first.equipment.socketedGems.Add(socket);
        first.equipment.socketedRunes.Add(rune);
        Check(!CanShowSalvage(first) && EquipmentSalvage.Intact(socket)==65 && EquipmentSalvage.Intact(rune)==90,
            "attached item rates");
        foreach(var r in RuneRegistry.Definitions)
            Check(EquipmentSalvage.Intact(r.CreateInstance())==50+10*r.rank,"rune recovery tier "+r.rank);
        var capacitiesFound=new int[7];
        var affinities=new HashSet<int>();
        var affinityLevels=new HashSet<int>();
        var preserved=0; var recoveredShards=0;
        for(int j=0;j<2000;j++)
        {
            var drops=EquipmentSalvage.Roll(first.equipment,rng);
            if(drops.Exists(x=>x.item==socket)) preserved++;
            Check(!drops.Exists(x=>x.item?.type==ItemType.Rune),"salvage never produces loose runes");
            var recovered=drops.Select(x=>ManaShard.Find(x.item?.definitionId)).SingleOrDefault(s=>s!=null);
            if(recovered==null) continue;
            Check(recovered.tier==rune.runeAttributes.rank,"shard retains rune tier");
            capacitiesFound[recovered.capacity]++;
            affinities.Add(recovered.affinity);
            affinityLevels.Add(recovered.affinityLevel);
            recoveredShards++;
        }
        Check(preserved>1200 && preserved<1400 && recoveredShards>1740 && recoveredShards<1860,"intact gems and recovered mana shards");
        int low=capacitiesFound[1]+capacitiesFound[2];
        Check(low>recoveredShards*.76 && low<recoveredShards*.84 && capacitiesFound.Skip(1).All(x=>x>0) &&
            affinities.Count==ManaShard.Affinities && affinityLevels.Count==ManaShard.MaxAffinityLevel,"shard capacity and affinities");
        Debug.Log($"PASS recovered shards capacities 1-6: {string.Join(",",capacitiesFound.Skip(1))}, all {affinities.Count} affinities");
        Check(shop.QueueSalvage(new[]{first,high},inventory,out var why),why);
        var queue=shop.GetQueue(forge);
        shop.Tick(1,inventory);
        Check(queue[0].Progress==.5f && queue[1].Progress==0 && shop.TryCancelJob(forge,queue[0].id,inventory,out _)
            && inventory.GetItems().Any(s=>s.equipment==first.equipment && s.equipment.socketedGems.Single()==socket),
            "cancel returns original");
        var highId=high.equipment.instanceId;
        foreach(var p in EquipmentRegistry.Find(high.equipment.definitionId).materialRequirements)
            foreach(var quality in ItemQualityRules.Qualities)
            {
                var mat=ItemRegistry.CreateInstance(p.id);
                mat.SetQuality(quality);
                int room=inventory.StackLimit-inventory.GetQuantity(p.id,quality);
                if(room>0) inventory.Receive(mat.ToInventoryItem(room));
            }
        int callbacks=0;
        shop.JobStored+=_=>callbacks++;
        shop.CraftCompleted+=(_,_)=>callbacks++;
        shop.Tick(10,inventory);
        var half=TurnRoundtrip();
        var halfQueue=half.blacksmithWorkshop.GetQueue(forge);
        Check(halfQueue[0].salvage && halfQueue[0].elapsedSeconds==10 && halfQueue[0].equipment.instanceId==highId,
            "partial reload");
        shop.FinishDay(inventory);
        Check(queue.Count==1 && queue[0].Progress==1 && queue[0].salvageDrops!=null && callbacks==0 &&
            !shop.TryCancelJob(forge,queue[0].id,inventory,out _),"full stack waits and cannot cancel");
        var expected=EquipmentSalvage.Contents(queue[0].salvageDrops);
        Check(queue[0].salvageDrops.Any(x=>x.item.type==ItemType.Decoration),"style in pending drops");
        var copy=TurnRoundtrip();
        var saved=copy.blacksmithWorkshop;
        var restored=saved.GetQueue(forge);
        saved.CollectFinished(copy.inventory);
        Check(restored.Count==1 && EquipmentSalvage.Contents(restored[0].salvageDrops)==expected,"no reroll");
        foreach(var x in copy.inventory.GetItems().Where(i=>i.item!=null && InventorySystem.IsMaterial(i.item.type)))
            copy.inventory.RemoveItem(x);
        int before=copy.inventory.GetItems().Sum(s=>s.quantity);
        int got=restored[0].salvageDrops.Sum(s=>s.quantity);
        saved.CollectFinished(copy.inventory);
        saved.CollectFinished(copy.inventory);
        Check(restored.Count==0 && copy.inventory.GetItems().Sum(s=>s.quantity)==before+got,"credited once");
        copy.inventory.Receive(ItemRegistry.CreateInstance(inputId).ToInventoryItem(30));
        saved.BeginDay();
        Check(saved.TryEnqueueBlueprint(forge,sword,copy.inventory,out var msg),msg);
        var paid=restored[0];
        saved.ExecuteQueue(forge,copy.inventory);
        var product=paid.equipment;
        Check(product.forgeInputs!=null,"actual inputs");
        var parts=new List<InventoryItem>{ItemRegistry.CreateInstance(inputId).ToInventoryItem(5)};
        product.forgeInputs=new ForgeInputs(parts,3,false);
        var clone=product.Duplicate();
        product.forgeInputs.Returned(inputId,2);
        var portion=EquipmentSalvage.Materials(clone).Single();
        Check(portion.numerator==EquipmentSalvage.Rates(product).rate*3 && portion.denominator==300,"share net costs");
        var last=copy.TurnRoundtrip();
        var owned=last.inventory.GetItems().Single(x=>x.equipment?.instanceId==product.instanceId).equipment;
        Check(owned.forgeInputs.copies==3 && owned.forgeInputs.paid[inputId]==3,"cost persists");
        product.forgeInputs=new ForgeInputs(parts,1,true);
        Check(!EquipmentSalvage.Materials(product).Any(),"waiver");
        Debug.Log($"PASS salvage {samples} rolls, gems {preserved}/2000 shards {recoveredShards}/2000, locks, costs, queue and reload");
    }

    internal void TestShopEconomy()
    {
        void Check(bool ok,string hint){if(!ok) throw new Exception("Shop economy: "+hint);}
        CreateWorld();
        var shop=blacksmithWorkshop;
        visitors.arrivalSeed=0;
        Check(inventory.Counter.OpenSlots==2 && visitors.slots.All(v=>v==null) && RingVisitorBell()==2 &&
            visitors.slots.Take(2).All(v=>v!=null),"two counters");
        Check(BlacksmithFunctionRules.Stations.All(s=>shop.RackFor(s).Main==null && shop.RackFor(s).owned.Count==0
            && shop.RackFor(s).Upkeep==0 && shop.DailyCapacity(s)==BlacksmithWorkshopSystem.BaseCapacity),"empty tools");
        var rng=new System.Random(411);
        int days=0,old=0,total=0;
        for(int i=0;i<100000;i++)
        {
            int interval=CitySupply.Interval(rng), qty=rng.Next(1,20);
            Check(interval is >=3 and <=5,"market interval");
            days+=interval;
            old+=qty;
            total+=qty+CitySupply.Supplement(qty,rng);
        }
        double ratio=3d*total*100000/days/old;
        Check(Math.Abs(ratio-1)<.005,"material rate");
        Debug.Log($"PASS 100000 batches, interval {days/100000d:0.000}, material supply {ratio:P2} of previous");
        for(int i=0;i<20;i++) VisitLoot(visitors.slots[0],false);
        Check(progression.choices.Single().options.Count==3,"three main options");
        var copy=TurnRoundtrip();
        var pick=copy.progression.choices.Single();
        Check(pick.options.SequenceEqual(progression.choices.Single().options),"choice saved");
        Check(copy.ClaimChoice(pick,pick.options[0])!="" && copy.ClaimChoice(pick,pick.options[0])=="","claim once");
        Check(copy.blacksmithWorkshop.UnlockPart(ForgeId.空)==false,"empty is not a part");
        var smith=shop.Artisan;
        int skill=ArtisanGrowth.Points(smith);
        GrantProductionExperience(smith,ArtisanGrowth.ExperienceForLevel(9),true);
        Check(smith.level==9 && ArtisanGrowth.Points(smith)==skill+16 && progression.choices.Any(c=>c.tier==2 && c.main && !c.plan),"level choices");
        var station=BlacksmithFunction.Forging;
        var part=ForgePart.All.First(p=>p.Main && p.tier==1);
        shop.UnlockPart(part.id);
        Check(shop.ChangeForge(part.id,-1,out _) && shop.ChangeForge(ForgeId.空,-1,out _) && shop.RackFor(station).Main==null,"unequip");
        int boxes=0;
        for(int tier=1;tier<=7;tier++)
        for(int theme=0;theme<3;theme++)
        foreach(ChestSize size in Enum.GetValues(typeof(ChestSize)))
        {
            var bag=new InventorySystem(2,false){Workshop=()=>shop};
            bag.SetWarehouse();
            var chest=TreasureChest.Create(theme,size,tier,rng);
            TreasureChest.Award(bag,chest,null);
            Check(chest.key==null && bag.ContainsItem(chest),"direct to bag");
            var receipt=new System.Collections.Generic.List<(string text,System.Collections.Generic.List<string> icons)>();
            Check(TreasureChest.Open(bag,chest,rng,out string report,receipt) && receipt.Count>=3 && !bag.ContainsItem(chest),report);
            Check(!TreasureChest.Open(bag,chest,rng,out _),"duplicate chest");
            bag.Dispose();
            boxes++;
        }
        Check(shop.Forge.owned.Count>0 && shop.ProcessingTools.owned.Count>0 && shop.MagicTools.owned.Count>0,"all workshop families");
        Debug.Log($"PASS {boxes} keyless chests, workshop unlocks, choices, reload, XP");
    }

    internal void TestRefinementWatch()
    {
        void Check(bool ok,string hint){if(!ok) throw new Exception("Refinement watch: "+hint);}
        CreateWorld();
        var plans=EquipmentRegistry.Definitions;
        foreach(var plan in plans)
        {
            ToggleRecipeWatch(watchedRefinements,plan.id);
            var gear=plan.CreateInstance();
            gear.quality=EquipmentQuality.Fine;
            var ids=EquipmentRefinementRules.GetRequirements(gear).Select(p=>p.ItemId);
            Check(demand.SetEquals(ids) && demand.Count==(plan.rank==1?1:2),plan.id);
            ToggleRecipeWatch(watchedRefinements,plan.id);
            Check(demand.Count==0,"unpin "+plan.id);
        }
        var sword=plans.First(d=>d.category=="剑" && d.rank==3);
        var dagger=plans.First(d=>d.category=="匕首" && d.rank==3);
        var gem=GemRegistry.Definitions.First();
        string stone=ProcessingSupplyRules.ItemId(ProcessingSupplyKind.Whetstone,2);
        string grease=ProcessingSupplyRules.ItemId(ProcessingSupplyKind.TemperingGrease,1);
        ToggleRecipeWatch(watchedRefinements,sword.id);
        ToggleRecipeWatch(watchedRefinements,dagger.id);
        Check(demand.Count==3,"overlapping requirements");
        ToggleRecipeWatch(watchedRefinements,dagger.id);
        Check(demand.SetEquals(new[]{stone,grease}),"shared primary and lower-level secondary");
        ToggleRecipeWatch(watchedPlans,sword.id);
        ToggleRecipeWatch(watchedPlans,gem.id);
        favoritePlans.Add(sword.id);
        var copy=TurnRoundtrip();
        Check(copy.demand.SetEquals(demand) && copy.watchedRefinements.SetEquals(new[]{sword.id}),"reload");
        copy.ToggleRecipeWatch(copy.watchedRefinements,sword.id);
        Check(copy.demand.SetEquals(sword.materialRequirements.Select(p=>p.id)
            .Concat(gem.materialRequirements.Select(p=>p.definitionId))) && copy.favoritePlans.Contains(sword.id),
            "keep regular watches and favorites");
        Debug.Log($"PASS refinement watch for {plans.Count} plans, exact tiers, shared supplies, independent toggles and save");
    }

    internal void TestTaskDemandAndSkillReset()
    {
        void Check(bool ok,string hint){if(!ok) throw new Exception("Forge and skills: "+hint);}
        CreateWorld(lesson:true);
        visitors.arrivalSeed=0;
        RingVisitorBell();
        var visitor=visitors.slots[0];
        var gear=visitor.lines[0].Gear;
        RefreshTaskDemand();
        Check(!TaskFilterActive && taskPlans.Count==0,"unaccepted visitor");
        AcceptUnit(visitor,visitor.deal.units[0]);
        Check(visitors.accepted.Contains(visitor),"accept first unit");
        RefreshTaskDemand();
        bool Marked()=>taskPlans.Keys.ToHashSet().SetEquals(new[]{gear.id}) && this.demand.Count==0;
        Check(Marked(),"accepted order only marks its blueprint");
        ToggleRecipeWatch(watchedPlans,gear.id);
        RefreshTaskDemand();
        Check(this.demand.SetEquals(gear.materialRequirements.Select(p=>p.id)),"manual pins remain independent");
        ToggleRecipeWatch(watchedPlans,gear.id);
        var plans=EquipmentRegistry.Definitions.ToList();
        CraftFilters(false,plans,null);
        Check(!TaskFilterActive && recentFilter && Marked() && plans.Count>1,"recent filter with empty history");
        recentFilter=false;
        taskFilter=true;
        CraftFilters(false,plans,null);
        Check(TaskFilterActive && Marked() && plans.Count==1 && plans[0].id==gear.id,"only needed blueprints");
        taskFilter=false;
        plans=EquipmentRegistry.Definitions.ToList();
        CraftFilters(false,plans,null);
        Check(plans.Count>1 && Marked(),"toggle blueprint filter without auto-pinning materials");
        taskFilter=false;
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
        Check(!TaskFilterActive && this.demand.Count==0,"finished contract");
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
        Check(taskPlans.Count==0 && this.demand.Count==0,"no stale demands");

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
                Check(ArtisanGrowth.RequiredLevel(node,1)==ArtisanGrowth.TierLevel(node.tier),"forge level "+node.id);
        var nodes=branches.First(b=>b.id=="forging").nodes;
        int points=ArtisanGrowth.Points(worker);
        BeginSkillSession();
        worker.level=4;
        Check(!LearnArtisanSkill(nodes[1].id),"second tier before level 5");
        worker.level=5;
        Check(LearnArtisanSkill(nodes[1].id) && !LearnArtisanSkill(nodes[2].id),"second tier at level 5");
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
        visitors.arrivalSeed=0;
        RingVisitorBell();
        var order=visitors.slots[0];
        Check(order.hero==null && order.deal!=null,"no scripted hero");
        // 士兵也可能只出售商品，队列测试固定使用已学习的一阶图纸。
        var recipe=EquipmentRegistry.Find(Sword);
        const BlacksmithFunction forge=BlacksmithFunction.Forging;
        var shop=blacksmithWorkshop;
        visitors.Remove(order);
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
        Check(saved.recentBlueprints.SequenceEqual(new[]{recipe.id}),"recent blueprint history is saved without batch duplicates");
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
        Check(saved.blacksmithWorkshop.TryCancelJob(forge,tail.id,saved.inventory,out var why),why);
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
        Debug.Log("PASS tutorial without forced hero, exact forging options, save, FIFO and single refund");
    }

    internal void TestRuneWorkshop()
    {
        void Check(bool ok,string hint){if(!ok) throw new Exception("Rune workshop: "+hint);}
        var timer=new GameUi.HoverTimer();
        Check(!timer.Ready("a",10,1) && !timer.Ready("a",11,1.999) && timer.Ready("a",12,2) &&
              !timer.Ready("b",13,3) && !timer.Ready("b",15,5),"one-second hover, switch and leave");
        foreach(var def in EquipmentRegistry.Definitions)
        {
            var part=def.CreateInstance();
            Check(part.runeSlotCount==Math.Min(7,def.rank+1),"rank "+def.id);
            var upgrades=new BlueprintUpgrades{traits=new BlueprintTraits(BlueprintTrait.魔法)};
            upgrades.ApplyTo(part,1);
            Check(part.runeSlotCount==Math.Min(7,def.rank+2) && part.Copy().runeSlotCount==part.runeSlotCount,"magic "+def.id);
        }
        Check(RuneResonanceRules.Levels.Select(l=>l.IconIndex).Distinct().Count()==20,"all resonance icons");
        GameItem Rune(string id)=>RuneRegistry.Find("rune_"+id).CreateInstance();
        var a=Rune("battle_attack");
        var b=Rune("battle_fang");
        var c=Rune("battle_eff");
        Check(RuneResonanceRules.Dominant(new[]{a,a.Copy()})==null &&
              RuneResonanceRules.Dominant(new[]{a,b,c}).GroupLabel=="战斗","primary resonance");
        pendingWorkshopShowcase=EnchantShowcaseId;
        Awake();
        const BlacksmithFunction magic=BlacksmithFunction.Enchanting;
        var shop=blacksmithWorkshop;
        var stock=GetBlacksmithEquipmentItems().Select(x=>x.equipment).ToList();
        var sword=stock.Single(g=>g.magicCapacity==1);
        var spear=stock.Single(g=>g.magicCapacity==2);
        var loose=a.ToInventoryItem();
        Check(!inventory.AddItem(loose) && !inventory.AddItemToEnd(loose) && !CitySupply.TradableProduct(a.definitionId,a),"loose rune guard");
        inventory.Receive(loose);
        Check(inventory.GetQuantity(a.definitionId)==0 && inventory.Pending.Count==0,"no pending loose rune");
        using(var stream=new MemoryStream())
        {
            var output=new BinaryWriter(stream);
            var data=new WorldArchive(output);
            var legacy=EquipmentRegistry.Find("iron_sword_001").CreateInstance();
            legacy.magicCapacity=20;
            legacy.runeSlotCount=7;
            Check(RuneSocketSystem.TrySocketRunesDirect(legacy,new[]{a,b,c},out _),"legacy setup");
            data.Transfer(typeof(InventoryItem),loose);
            data.Transfer(typeof(EquipmentItem),legacy);
            output.Flush();
            stream.Position=0;
            var input=new WorldArchive(new BinaryReader(stream));
            var stockEntry=(InventoryItem)input.Transfer(typeof(InventoryItem));
            var restored=(EquipmentItem)input.Transfer(typeof(EquipmentItem));
            Check(ManaShard.Find(stockEntry.item.definitionId)?.tier==a.rank && stockEntry.item.instanceId==a.instanceId &&
                  restored.socketedRunes.Count==3 && restored.runeSlotCount==3 &&
                  RuneSocketSystem.TryUnsocketRune(restored,restored.socketedRunes[0],out _) &&
                  restored.runeSlotCount==2,"legacy loose rune converted, embedded preserved until removal");
        }
        var placed=shop.GetQueue(magic);
        float before=shop.AvailableCapacity(magic);
        Check(shop.StageEngraving(sword,inventory,out var reason) && shop.StageEngraving(sword,inventory,out reason) &&
              shop.StageEngraving(sword,inventory,out reason) && !shop.StageEngraving(sword,inventory,out _),reason);
        Check(placed.Count==1 && placed[0].QueueCount==3 && placed[0].pendingEngrave &&
            shop.TryCancelJob(magic,placed[0].id,inventory,out _) && placed[0].QueueCount==2,"draft quantity and undo");
        Check(shop.StageEngraving(spear,inventory,out reason),reason);
        shop.ExecuteQueue(magic,inventory);
        shop.FinishDay(inventory);
        Check(placed.Count==2 && placed.All(j=>j.Progress==0) && shop.AvailableCapacity(magic)==before &&
              sword.magicCapacity==1 && sword.processingPoints==3,"draft protected");
        var saved=TurnRoundtrip();
        var copy=saved.blacksmithWorkshop;
        var jobs=copy.GetQueue(magic);
        Check(jobs.Count==2 && jobs.All(j=>j.pendingEngrave) && jobs[0].QueueCount==2,"draft reload");
        var first=jobs[0].equipment;
        var second=jobs[1].equipment;
        float one=jobs[0].durationSeconds;
        float expected=one*2+jobs[1].durationSeconds;
        copy.ConfirmEngravings(saved.inventory,timed:true);
        copy.ConfirmEngravings(saved.inventory,timed:true);
        copy.AdvanceProduction(3,saved.inventory);
        Check(jobs.Count==2 && jobs[0].QueueCount==1 && first.processingPoints==2,"one engraving per three seconds");
        copy.AdvanceProduction(6,saved.inventory);
        Check(jobs.Count==0 && first.magicCapacity>=3 && second.magicCapacity>=3 && first.runeSlotCount==sword.runeSlotCount &&
              first.processingPoints==1 && second.processingPoints==2 && Math.Abs(before-copy.AvailableCapacity(magic)-expected)<.05f &&
              saved.inventory.GetItems().Count(x=>x.equipment==first)==1,"confirmed once with correct cost");
        float budget=shop.AvailableCapacity(magic);
        placed[0].durationSeconds=budget*.7f;
        shop.ConfirmEngravings(inventory);
        Check(placed.Count==2 && placed[0].QueueCount==1 && !placed[0].pendingEngrave &&
              placed[0].Progress>0 && shop.AvailableCapacity(magic)<.01f && sword.processingPoints==2,"partial processing");
        var half=TurnRoundtrip();
        half.blacksmithWorkshop.BeginDay();
        half.blacksmithWorkshop.FinishDay(half.inventory);
        Check(half.blacksmithWorkshop.GetQueue(magic).Count==0 && half.inventory.GetItems().Count(i=>i.equipment!=null)==6,"resume next turn");
        var near=stock.First(g=>g.magicCapacity==7);
        near.magicCapacity=19;
        shop.BeginDay();
        Check(shop.StageEngraving(near,inventory,out reason) && shop.StageEngraving(near,inventory,out reason),reason);
        shop.ConfirmEngravings(inventory);
        Check(near.magicCapacity==20 && near.processingPoints==2 && !shop.StageEngraving(near,inventory,out _) &&
              placed.Count==2,"stop on cap, leave unrelated orders alone");
        Debug.Log("PASS rune workshop slots, primary icon, no loose runes, hover, drafts, cancellation, spend, reload and cap");
    }

    internal void TestProcessingShowcase()
    {
        void Check(bool ok,string hint){if(!ok) throw new Exception("Processing showcase: "+hint);}
        pendingWorkshopShowcase=ProcessingShowcaseId;
        Awake();
        const BlacksmithFunction station=BlacksmithFunction.Processing;
        var shop=blacksmithWorkshop;
        Check(ProcessingShowcase && InventoryShowcase && pendingWorkshopShowcase==0 && !EnchantShowcase &&
              blacksmithInterfaceOpen && selectedBlacksmithFunction==(int)station &&
              selectedBlacksmithProcessingOption==EquipmentProcessingOption.Polish,"entry and autosave exclusion");
        var gear=GetBlacksmithEquipmentItems().Select(x=>x.equipment).ToList();
        Check(inventory.Pending.Count==0 && gear.Count==6 &&
              gear.Select(g=>g.SocketLevel).OrderBy(n=>n).SequenceEqual(Enumerable.Range(0,6)),"equipment samples");
        Check(gear.All(g=>CanUseSelectedProcessingOption(g) && EquipmentRefinementRules.HasRequiredSupplies(g,inventory,out _) &&
            shop.CanProcessEquipment(station,g,inventory,out _) &&
            shop.CanProcessEquipment(BlacksmithFunction.Socketing,g,inventory,out _)),"all gear usable");
        foreach(var id in new[]{"gem_1","gem_7","gem_13","gem_19","gem_25"})
        {
            var plan=GemRegistry.Find(id);
            Check(shop.CanEnqueueGemBlueprint(plan,inventory,out int count,out var reason) && count>=2,id+" "+reason);
            gemPick=GemPick.光泽;
            OpenGemPicker(plan);
            stoneSlot=stoneSlots.Length-1;
            var first=chosenStones.ToArray();
            Check(QueuePickedGem() && gemPicker==plan && stoneSlot==stoneSlots.Length-1 &&
                gemPick==GemPick.光泽 && !chosenStones.Contains(null),"continuous gem selection "+id);
            Check(first.All(i=>!inventory.GetItems().Contains(i) && !chosenStones.Contains(i)) &&
                chosenStones.All(inventory.GetItems().Contains),"only unused materials are offered "+id);
            Check(QueuePickedGem() && GemDialogOpen,"second craft "+id);
            if(count==2) Check(chosenStones.Contains(null) && !QueuePickedGem(),"empty stock "+id);
            Check(CloseFrontDialog() && !GemDialogOpen && chosenStones==null,"cancel selection "+id);
        }
        shop.StartQueue(station);
        TickWorkshop(1.5f);
        Check(shop.GetQueue(station).Count==10 && Mathf.Abs(shop.GetQueue(station)[0].Progress-.5f)<.001f,"gem halfway");
        TickWorkshop(1.5f);
        Check(shop.GetQueue(station).Count==9,"one gem per three seconds");
        shop.Tick(10000,inventory);
        Check(shop.GetQueue(station).Count==0 && inventory.Pending.Count==0,"two crafts per gem tier");
        var sword=gear.First(g=>g.SocketLevel==1);
        var blank=gear.First(g=>g.SocketLevel==0);
        var high=gear.First(g=>g.SocketLevel==5);
        var gem=inventory.GetItems().First(x=>x.item?.type==ItemType.Gem && x.item.rank==5);
        Check(shop.TryEnqueue(station,sword,inventory,EquipmentProcessingOption.Polish,out var message),message);
        Check(shop.TryEnqueue(station,blank,inventory,EquipmentProcessingOption.Socket,out message),message);
        Check(shop.TryEnqueueGemSocket(high,gem,inventory,out message),message);
        var stock=inventory.GetItems().Sum(x=>x.quantity);
        var copy=TurnRoundtrip();
        var restored=copy.blacksmithWorkshop;
        Check(copy.ProcessingShowcase && copy.InventoryShowcase && restored.GetQueue(station).Count==3 &&
              copy.inventory.GetItems().Sum(x=>x.quantity)==stock,"restore queues without replenishing");
        restored.ExecuteQueue(station,copy.inventory);
        var finished=copy.inventory.GetItems().Where(x=>x.equipment!=null).Select(x=>x.equipment).ToList();
        Check(restored.GetQueue(station).Count==0 && finished.Count==6 && finished.Count(g=>g.processingPoints==3)==2 &&
              finished.Single(g=>g.SocketLevel==5).SocketedGem?.instanceId==gem.item.instanceId,"processing and setting");
        Debug.Log("PASS processing showcase: all four operations, five gem tiers, queue and save");
    }

    internal void TestEnchantShowcase()
    {
        void Check(bool ok,string hint){if(!ok) throw new Exception("Enchant showcase: "+hint);}
        pendingWorkshopShowcase=EnchantShowcaseId;
        Awake();
        const BlacksmithFunction station=BlacksmithFunction.Enchanting;
        Check(EnchantShowcase && pendingWorkshopShowcase==0 && blacksmithInterfaceOpen &&
            selectedBlacksmithFunction==(int)station && IsEnchantMode(station),"entry");
        var gear=GetBlacksmithEquipmentItems().Select(i=>i.equipment).ToList();
        var stock=inventory.GetItems().Where(i=>i.item?.type==ItemType.ManaShard).ToList();
        Check(inventory.Pending.Count==0 && inventory.Capacity==EnchantSampleSlots,"storage");
        Check(stock.Select(i=>i.item.definitionId).Distinct().Count()==1008 && stock.All(i=>i.quantity==100),"shard versions");
        for(int level=3;level>=1;level--)
        {
            sampleAffinityLevel=level;
            var filtered=stock.Where(i=>SampleShardMatches(i.item)).Select(i=>ManaShard.Find(i.item.definitionId)).ToList();
            Check(filtered.Count==14 && filtered.All(s=>s.affinityLevel==level),"shard level filter");
        }
        Check(!inventory.GetItems().Any(i=>i.item?.type==ItemType.Rune),"no loose runes");
        Check(gear.Count==6 && gear.Select(g=>g.magicCapacity).Distinct().Count()==6 &&
            gear.All(g=>g.runeSlotCount==EquipmentProcessingRules.RuneSlots(g.rank,g.traits)) &&
            gear.All(g=>ManaShard.CanEnchant(g,blacksmithWorkshop.MagicFor(g),out _) &&
            blacksmithWorkshop.CanProcessEquipment(station,g,inventory,out _)),"all gear usable");
        Check(gear.Any(g=>g.runeSlotUsed==1) && gear.Any(g=>g.runeSlotUsed==3),"resonance samples");
        foreach(float width in new[]{ 520f,568f,646f,774f,842f,1032f,1146f,1450f })
        {
            var view=new UnityEngine.Rect(0,0,width,310);
            var left=EnchantGrid(view,gear.Count,out _);
            var first=InventorySystem.SlotGrid.Art(left.Cell(0,0));
            foreach(int n in new[]{1,14,stock.Count})
            {
                var right=EnchantGrid(view,n,out var content);
                var last=InventorySystem.SlotGrid.Art(right.Cell((n-1)/right.columns,(n-1)%right.columns));
                var start=InventorySystem.SlotGrid.Art(right.Cell(0,0));
                var end=InventorySystem.SlotGrid.Art(right.Cell(0,right.columns-1));
                Check(start.x==6 && end.xMax==content.width-6 && content.width==view.width-(content.height>view.height ? 18 : 0),
                    "workshop grid aligned to both edges");
                Check(first.size==last.size && first.width==WorkshopItemSide &&
                    first.width==first.height && last.xMax<=content.width && last.yMax<=content.height &&
                    right.Count>=n,"matching enchantment slots across scroll states");
            }
        }
        var original=EngravingTargets().Select(i=>i.equipment).ToArray();
        Check(original.Length>=4,"engraving sample");
        foreach(int index in new[]{3,1,3})
        {
            Check(blacksmithWorkshop.StageEngraving(original[index],inventory,out var added),added);
            Check(EngravingTargets().Select(i=>i.equipment).SequenceEqual(original),"adding engraving preserves order");
        }
        foreach(int index in new[]{3,3,1})
        {
            var draft=blacksmithWorkshop.GetQueue(station).Single(j=>j.equipment==original[index]);
            Check(blacksmithWorkshop.TryCancelJob(station,draft.id,inventory,out var removed),removed);
            Check(EngravingTargets().Select(i=>i.equipment).SequenceEqual(original),"removing engraving preserves order");
        }
        var plans=EquipmentRegistry.Definitions.Take(14).ToList();
        var candidates=plans.ToList();
        CraftFilters(false,candidates,null);
        Check(recentFilter && candidates.SequenceEqual(plans),"show all when no history");
        foreach(var def in plans) RememberUse(recentBlueprints,def.id);
        RememberUse(recentBlueprints,plans[4].id);
        CraftFilters(false,candidates,null);
        Check(candidates.Count==12 && candidates[0]==plans[4] && candidates[1]==plans[13] &&
            candidates[11]==plans[2] && !candidates.Contains(plans[1]),"recent filter, unique most recent first");
        var input=stock.First(i=>SampleShardMatches(i.item)).item;
        var test=gear.First(g=>g.magicCapacity==3 && g.runeSlotCount>0);
        Check(blacksmithWorkshop.TryEnqueue(station,test,inventory,EquipmentProcessingOption.Enchant,input,out var reason),reason);
        blacksmithWorkshop.StartQueue(station);
        TickWorkshop(2);
        Check(RunePrompt==null,"no rune prompt before completion");
        TickWorkshop(1);
        var choices=RunePrompt?.runeChoices;
        Check(choices?.Length==6 && choices.All(id=>RuneRegistry.Find(id).magic<=3),"limited selection");
        var saved=TurnRoundtrip();
        Check(saved.EnchantShowcase && saved.inventory.GetQuantity(input.definitionId)==99 &&
            saved.inventory.Pending.Count==0 && saved.inventory.Capacity==EnchantSampleSlots &&
            saved.RunePrompt.Shard.affinityLevel==1 && saved.RunePrompt.runeChoices.SequenceEqual(choices),"session");
        Check(saved.blacksmithWorkshop.ChooseRune(saved.RunePrompt,0,saved.inventory,out reason),reason);
        Check(saved.RunePrompt==null && saved.inventory.GetItems().Any(i=>i.equipment?.instanceId==test.instanceId &&
            i.equipment.runeSlotUsed==1),"collect");
        Check(saved.EnchantTargets(saved.GetBlacksmithEquipmentItems())[0].equipment.instanceId==test.instanceId,"recently enchanted first");
        var again=saved.TurnRoundtrip();
        Check(again.EnchantTargets(again.GetBlacksmithEquipmentItems())[0].equipment.instanceId==test.instanceId,"recent enchant after reload");
        Debug.Log($"PASS enchant showcase: {gear.Count} gear, {stock.Count} shard variants, recent priority, {blacksmithWorkshop.DailyCapacity(station)} capacity, restore and collect");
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
        var army=GetCityGarrisonWarbands(home).First();
        var original=army.Members.ToArray();
        var plan=plans.First();
        var preview=UnitRegistry.CreateInstance(plan.unitId);
        int cost=LoanPrice(preview);
        int Quota()=>GetOrCreateCityBuildingSystem(home).PlayerQuota(preview,fealty.Lord.PlayerStanding,
            RecruitmentTradition,BuildingDay,RegularArmyBonus,BarracksBonus).remaining;
        int quota=Quota(), cash=gold, slots=team.Units.Members.Count;
        long upkeep=PlayerPayroll();
        fealty.Credit=cost-1;
        Check(RecruitWithCredit(home,plan.id,team)==null && fealty.Credit==cost-1 &&
            team.Units.Members.Count==slots,"reject insufficient credit");
        fealty.Credit=100000;
        var foreign=RecruitmentBuildingRegistry.Definitions.First(d=>d.race!=home.race);
        Check(RecruitWithCredit(home,foreign.id,team)==null,"reject foreign recruitment");
        var stack=RecruitWithCredit(home,plan.id,team);
        Check(stack!=null && stack.OnLoan && stack.id==plan.unitId && stack.formationCount==preview.maxFormationCount &&
            stack.TotalArmamentPercent==0 && stack.injuredCount==0 && team.Units.Members.Count==slots+1 &&
            fealty.Credit==100000-cost && fealty.Maintenance==cost/40 && PlayerPayroll()==upkeep &&
            Quota()==quota && gold==cash && original.SequenceEqual(army.Members),"independent full formation");
        var another=RecruitWithCredit(home,plan.id,team);
        Check(another!=null && stack.PlayerFormationKey!=another.PlayerFormationKey &&
            stack.equipmentSlots[0]!=another.equipmentSlots[0],"independent repeated recruitment");
        fealty.loans.Single(l=>l.unit==another).recalled=true;
        SettleReturns();
        Check(original.SequenceEqual(army.Members) && fealty.reserves.Count==0 &&
            fealty.Credit==100000-2*cost && !team.Units.Members.Contains(another),"release without reinforcement or refund");
        var restored=TurnRoundtrip();
        Check(restored.TeamShowcase && restored.fealty.Credit==100000-2*cost && restored.gold==gold &&
            restored.inventory.Used==inventory.Used && restored.inventory.Pending.Count==0 &&
            restored.playerTeams.Base.Units.Members.Contains(restored.fealty.loans.Single().unit),"roundtrip");
        restored.fealty.loans.Single().recalled=true;
        restored.SettleReturns();
        Check(restored.fealty.loans.Count==0 && restored.fealty.reserves.Count==0 &&
            restored.playerTeams.Base.Units.Members.Count==slots && restored.mapWarbands.Single(a=>a.id==army.id).Members.Count==original.Length,
            "return after reload leaves garrison unchanged");
        // 旧版借兵有原队标识，读档后仍需且只需将这张原兵牌归还一次。
        var legacy=army.Members.First();
        army.RemoveUnitAt(0);
        legacy.PlayerFormationKey="loan:"+Guid.NewGuid().ToString("N");
        Check(team.Units.AddUnit(legacy),"legacy card");
        fealty.loans.Add(new Fealty.Loan {unit=legacy,origin=army.id,realm=fealty.realm,
            originalCount=legacy.TotalUnitCount,power=LoanPrice(legacy)});
        var old=TurnRoundtrip();
        var borrowed=old.fealty.loans.Single(l=>l.origin==army.id);
        old.EndOath(false);
        old.SettleReturns();
        var returned=old.mapWarbands.Single(a=>a.id==army.id);
        Check(old.fealty.loans.Count==0 && old.fealty.reserves.Count==0 && returned.Members.Count==original.Length &&
            returned.Members.Contains(borrowed.unit) && !borrowed.unit.OnLoan,"only legacy recruits return to original garrison");
        Debug.Log("PASS team showcase recruitment, equipment, split, merge, new and legacy credit troops and reload");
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
            stock.Where(x=>TreasureChest.IsChest(x.item?.definitionId)).Select(x=>x.item.instanceId).Distinct().Count()==2 &&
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

    internal void TestArtisanActions()
    {
        void Check(bool ok,string label) {if(!ok)throw new Exception("Artisan actions: "+label);}
        GamePlaceholder Start(ArtisanMaster master)
        {
            var g=gameObject.AddComponent<GamePlaceholder>();
            openingMaster=master;
            g.CreateWorld();
            var shop=g.blacksmithWorkshop;
            var worker=shop.Artisan;
            var second=ArtisanActions.For(master,true);
            worker.AddProductionExperience(ArtisanGrowth.ExperienceForLevel(10)-1-worker.productionExperience,true);
            Check(worker.level==9 && !shop.Actions.Ready(worker,second),"level lock");
            worker.AddProductionExperience(1,true);
            Check(worker.level==10 && shop.Actions.Ready(worker,second),"level unlock");
            return g;
        }
        void Enqueue(GamePlaceholder g,string id,int count)
        {
            var d=EquipmentRegistry.Find(id);
            var s=g.blacksmithWorkshop;
            s.BlueprintProficiency.Grant(id);
            foreach(var p in d.materialRequirements) g.inventory.Receive(ItemRegistry.CreateInstance(p.id).ToInventoryItem(80));
            Check(s.TryEnqueueBlueprint(BlacksmithFunction.Forging,d,g.inventory,ItemQualityRules.AllMask,false,out var reason,count),reason);
        }
        const BlacksmithFunction forge=BlacksmithFunction.Forging, process=BlacksmithFunction.Processing;
        var human=Start(ArtisanMaster.Edrick);
        var h=human.blacksmithWorkshop;
        int normal=h.DailyCapacity(process);
        h.processingSpent=37;
        Check(!h.Actions.Activate(h,A.炉心余火) && !h.Actions.Activate(h,A.百工齐作) &&
            h.Actions.Activate(h,A.百工齐作,process) && !h.Actions.Activate(h,A.百工齐作,forge) &&
            h.AvailableCapacity(BlacksmithFunction.Socketing)==normal+(normal+1)/2-37 &&
            h.DailyCapacity(forge)==h.NormalCapacity(forge),"station cost and invalid casts");
        Check(h.Actions.Activate(h,A.军团配发),"independent cooldown");
        Enqueue(human,"doc_sword_01_short",4);
        human=human.TurnRoundtrip();
        h=human.blacksmithWorkshop;
        Check(h.DailyCapacity(process)==normal+(normal+1)/2 && h.Actions.Remaining(A.军团配发)==7,"saved boosts");
        var jobs=h.GetQueue(forge).ToArray();
        var capped=new BlacksmithJob{upgrades=jobs[0].upgrades,copies=3};
        h.Actions.OnForged(capped);
        var forbidden=new BlacksmithJob{upgrades=jobs[0].upgrades,options=new CraftOptions(default,
            new ForgePlan(new ForgeRack{main=ForgeId.星陨天炉},EquipmentRegistry.Find("doc_sword_01_short"),default))};
        h.Actions.OnForged(forbidden);
        Check(capped.OutputCount==3 && forbidden.OutputCount==1,"triple cap and exclusive furnace");
        h.Tick(100000,human.inventory);
        Check(jobs.Length==4 && jobs.Take(3).All(j=>j.OutputCount==2) && jobs.Last().OutputCount==1 &&
            h.Actions.ActiveLabel(A.军团配发)==null,"three simple orders");
        h.BeginDay();
        Check(h.DailyCapacity(process)==h.NormalCapacity(process) && h.Actions.Remaining(A.百工齐作)==4,"capacity expires");
        for(int i=0;i<4;i++)h.BeginDay();
        Check(h.Actions.Ready(h.Artisan,A.百工齐作) && h.Actions.Remaining(A.军团配发)==2,"rotation");
        Debug.Log("PASS artisan level, station groups, spent capacity, extra outputs, cooldowns and archive");

        var dwarf=Start(ArtisanMaster.Bruen);
        var d=dwarf.blacksmithWorkshop;
        Enqueue(dwarf,Sword,1);
        var forging=d.GetQueue(forge).Single();
        Check(d.Actions.Activate(d,A.炉心余火) && d.Actions.Activate(d,A.回火复锻),"both dwarf skills");
        var rng=UnityEngine.Random.state;
        var bag=dwarf.inventory;
        int size=bag.Used;
        bag.WarehouseSize=()=>size;
        d.Tick(100000,bag);
        int points=forging.equipment.processingPoints;
        Check(points>=1 && forging.bonusResult.Contains("炉心余火") && d.GetQueue(forge).Count==1,"full warehouse");
        d.CollectFinished(bag);
        Check(points==forging.equipment.processingPoints,"no duplicate points");
        bag.WarehouseSize=()=>100;
        d.CollectFinished(bag);
        Check(d.GetQueue(forge).Count==0 && points==forging.equipment.processingPoints,"stored once");
        var gear=EquipmentRegistry.Find(Sword).CreateInstance();
        gear.SetQuality(EquipmentQuality.Fine);
        var op=EquipmentProcessingOption.Polish;
        var plan=d.ProcessingFor(gear,op);
        plan.keepFailure=plan.keepSuccess=plan.free=0;
        plan.bonus=25;
        int chance=plan.Chance(d.Artisan,gear,true);
        int seed=Enumerable.Range(1,1000).First(i=>{
            UnityEngine.Random.InitState(i);
            return UnityEngine.Random.Range(0,100)>=chance && UnityEngine.Random.Range(0,100)<chance;
        });
        for(int i=0;i<4;i++)
        {
            gear.SetQuality(EquipmentQuality.Fine);
            gear.processingPoints=2;
            var job=new BlacksmithJob{equipment=gear,worker=d.Artisan,processingOption=op};
            UnityEngine.Random.InitState(seed);
            var result=plan.Process(job,d.Actions);
            Check(gear.processingPoints==1 && (gear.quality==EquipmentQuality.Excellent)==(i<3) &&
                result.Contains("回火复锻")== (i<3),"retry once "+i);
        }
        UnityEngine.Random.state=rng;
        d.BeginDay();
        Check(d.Actions.ActiveLabel(A.炉心余火)==null,"ember expires");
        Debug.Log("PASS forge completion, blocked storage and three rerolls without double charging");

        var vera=Start(ArtisanMaster.Vera);
        var v=vera.blacksmithWorkshop;
        var tracker=v.BlueprintProficiency;
        string sister="doc_sword_01_short";
        tracker.Grant(Sword);tracker.Grant(sister);
        int scrolls=vera.inventory.GetConsumableQuantity(EquipmentBlueprintItemRules.ScrollId);
        Check(!v.Actions.Activate(v,A.神来一笔,recipe:Sword,level:2) &&
            !v.Actions.Activate(v,A.神来一笔,recipe:Sword,track:BlueprintTrack.ThirdTrait,level:1) &&
            v.Actions.Activate(v,A.神来一笔,recipe:Sword,level:1) &&
            tracker.GetUpgrades(Sword).material==1 && !v.Actions.Activate(v,A.神来一笔,recipe:Sword,level:2) &&
            scrolls==vera.inventory.GetConsumableQuantity(EquipmentBlueprintItemRules.ScrollId),"free upgrade");
        var before=tracker.GetMasteryPoints(Bow);
        Check(v.Actions.Activate(v,A.触类旁通,recipe:Sword) && tracker.GetMasteryPoints(Sword)==15 &&
            tracker.GetMasteryPoints(sister)==5 && tracker.GetMasteryPoints(Bow)==before,"study");
        var saved=vera.TurnRoundtrip().blacksmithWorkshop;
        Check(saved.Actions.Remaining(A.神来一笔)==6 && saved.Actions.Remaining(A.触类旁通)==8 &&
            saved.BlueprintProficiency.GetMasteryPoints(sister)==5,"study save");
        for(int i=0;i<8;i++)saved.BeginDay();
        var studied=saved.BlueprintProficiency;
        for(int i=0;i<90;i++)studied.RegisterCraft(Sword,EquipmentQuality.Fine);
        Check(studied.GetMasteryPoints(Sword)==100 && !saved.Actions.Activate(saved,A.触类旁通,recipe:Sword) &&
            saved.Actions.Ready(saved.Artisan,A.触类旁通),"mastered plans cost no cooldown");
        Debug.Log("PASS Vera free node and category mastery, unlock order and saved cooldowns");
    }

    internal void TestMasters()
    {
        void Check(bool ok,string hint){if(!ok) throw new Exception("Master failed: "+hint);}
        GamePlaceholder StartAs(ArtisanMaster id)
        {
            var g=gameObject.AddComponent<GamePlaceholder>();
            openingMaster=id;
            g.CreateWorld(lesson:id==ArtisanMaster.Vera);
            var smith=g.blacksmithWorkshop.Artisan;
            Check(smith.master==id && smith.displayName==MasterRoster.Get(id).name &&
                smith.trait.id!=TraitId.None && openingMaster==ArtisanMaster.None,"identity "+id);
            return g;
        }
        var g=StartAs(ArtisanMaster.Vera);
        var tracker=g.inventory.Blueprints;
        var book=tracker.designs;
        Check(book.Available(1) && !book.Available(7),"starter");
        var candidates=Enumerable.Range(0,3).Select(i=>book.Option(1,i)).ToArray();
        Check(candidates.Distinct().Count()==3 && !candidates.Contains(BlueprintTrait.英雄),"lower tier");
        Check(book.Pick(1,1) && !book.Pick(1,2),"keep");
        const string id="doc_sword_07_ragnarok";
        tracker.Grant(id);
        var original=tracker.GetUpgrades(id);
        Check(original.traits.Count==2,"original");
        int index=Enumerable.Range(0,3).First(i=>original.traits.Level(book.Option(7,i))<0);
        var add=book.Option(7,index);
        g=g.TurnRoundtrip();
        tracker=g.inventory.Blueprints;
        book=tracker.designs;
        Check(book.Picked(1)==candidates[1] && book.Option(7,index)==add && book.Pick(7,index),"saved options");
        g.inventory.Receive(ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId).ToInventoryItem(200));
        Check(tracker.TryUpgrade(id,BlueprintTrack.SecondTrait,1,g.inventory),"first upgrade");
        Check(!tracker.ApplyDesign(1,id) && tracker.ApplyDesign(7,id) && !tracker.ApplyDesign(7,id),"tier and one use");
        Check(tracker.TryUpgrade(id,BlueprintTrack.ThirdTrait,1,g.inventory),"third route");
        var equipment=EquipmentRegistry.Find(id).CreateInstance();
        tracker.GetUpgrades(id).ApplyTo(equipment,1f);
        Check(equipment.traits.Level(add)==1 && equipment.traits.secondLevel==1 &&
            original.traits.Count==2 && BlueprintCatalog.For(id).Count==2,"snapshot");
        g.inventory.Receive(equipment.ToInventoryItem());
        g=g.TurnRoundtrip();
        tracker=g.inventory.Blueprints;
        tracker.UnlockAllBlueprints();
        Check(!tracker.designs.Available(7) && tracker.designs.Target(7)==id &&
            tracker.GetUpgrades(id).traits.Level(add)==1 && tracker.designs.Available(6),"save and no reroll");
        var legacy=new BlueprintProficiencyTracker(false);
        legacy.Deserialize(tracker.Serialize());
        Check(legacy.GetUpgrades(id).traits.Level(add)==1,"text roundtrip");
        Debug.Log("PASS Vera starter, choices, single use, three traits, upgrades, snapshots, save");

        var smithy=StartAs(ArtisanMaster.Edrick).TurnRoundtrip().blacksmithWorkshop;
        var simple=smithy.BlueprintProficiency.GetUpgrades("doc_sword_01_short");
        simple.material=2;
        Check(simple.RequiredAmount(100)==55 && Mathf.Approximately(simple.DurationFactor,.53f) &&
            new CraftOptions(true,0).RequiredAmount(simple,100)==105,"additive materials and capacity");
        var plan=EquipmentRegistry.Definitions.First(x=>BlueprintCatalog.For(x.id).Level(BlueprintTrait.制式)>=0);
        var standard=smithy.BlueprintProficiency.GetUpgrades(plan.id).traits;
        Check(standard.Armament==35 && smithy.OptionsFor(plan.id).plan.twice>=18,"standard");
        smithy.Artisan.trait=new CharacterTrait(TraitId.好学);
        Check(ArtisanGrowth.CraftExperience(2,smithy.Artisan,standard)==28,"additive experience");
        Debug.Log("PASS Edrick additive materials, capacity, armament, output and experience");

        var dwarf=StartAs(ArtisanMaster.Bruen);
        smithy=dwarf.blacksmithWorkshop;
        var worker=smithy.Artisan;
        dwarf.playerTeams.TechnologyTree.Maximize(Technology.Processing);
        worker.AddProductionExperience(ArtisanGrowth.ExperienceForLevel(40));
        var nodes=ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing).branches.First(b=>b.id=="craftsmanship").nodes;
        foreach(var node in nodes)
            if(worker.GetSkillLevel(node.id,SkillType.Production)==0) ArtisanGrowth.Train(worker,node.id);
        var gear=EquipmentRegistry.Find(Sword).CreateInstance();
        gear.SetQuality(EquipmentQuality.Excellent);
        gear.processingPoints=2;
        const BlacksmithFunction station=BlacksmithFunction.Processing;
        const EquipmentProcessingOption op=EquipmentProcessingOption.Polish;
        Check(worker.race==UnitRace.Dwarf && EquipmentProcessingRules.PolishPercent(worker,gear.quality)==27,"epic odds");
        var polish=smithy.ProcessingFor(gear,op);
        Check(polish.free>=10 && polish.keepFailure>=18 && polish.extra==0,"protection");
        dwarf.inventory.Receive(gear.ToInventoryItem());
        var req=EquipmentRefinementRules.GetRequirements(gear).First();
        dwarf.inventory.Receive(ItemRegistry.CreateInstance(req.ItemId).ToInventoryItem(2));
        Check(req.amount==2 && smithy.TryEnqueue(station,gear,dwarf.inventory,op,out _),"epic enqueue");
        Check(dwarf.inventory.GetConsumableQuantity(req.ItemId)==0,"extra supply");
        smithy.GetQueue(station).First().guaranteedPolish=true;
        smithy.FinishDay(dwarf.inventory);
        smithy.CollectFinished(dwarf.inventory);
        Check(gear.quality==EquipmentQuality.Epic && !smithy.TryEnqueue(station,gear,dwarf.inventory,op,out _),"epic cap");
        Debug.Log("PASS Bruen epic costs, chance, protection, completion and cap");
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
        // 用黄铜切磨台隔离保点与免料，继续验证基础精锻结算。
        Check(shop.UnlockPart(ForgeId.黄铜切磨台) &&
            shop.ChangeForge(ForgeId.黄铜切磨台,-1,out _,true),"baseline polish");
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
        Check(gems[0].elapsedSeconds==102 && magic[0].elapsedSeconds==3 && forge[0].elapsedSeconds==1,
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
        Check(resumed.GetQueue(BlacksmithFunction.Enchanting)[0].elapsedSeconds==223 &&
            resumed.GetQueue(BlacksmithFunction.Processing)[0].elapsedSeconds==102 &&
            resumed.GetQueue(BlacksmithFunction.Forging)[0].elapsedSeconds==101,"shared balances after reload and day end");
        foreach(var group in new[]{forge,gems,magic})
            for(int i=0;i<group.Count;i++)
                Check(group[i].elapsedSeconds==group[i].order+1+(i==0?100:0),"one daily budget per queue");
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
        var baseGuest=new Visitor{type=VisitorType.Guild};
        int FineOrders(int score)
        {
            var shop=new ShopBoard{precision=score};
            return Enumerable.Range(0,10000).Count(k=>shop.DemandQuality(baseGuest,k,1,1)==EquipmentQuality.Fine);
        }
        Check(FineOrders(0)==480 && FineOrders(300)==5700,"quality by reputation");
        var sizes=Enumerable.Range(0,1000).Select(_=>visitors.board.DemandCount(baseGuest,rng)).Distinct().ToArray();
        Check(sizes.Min()==1 && sizes.Max()==6 && sizes.Length==6,"quantity");
        visitors.arrivalSeed=0;
        for(int i=0;i<2;i++)
        {
            Check(RingVisitorBell()>0,"daily arrivals");
            visitors.Remove(visitors.slots[0]);
            RefreshVisitors();
            Check(visitors.slots[0]==null && RingVisitorBell()==0 && BeginNextTurn(),"no same turn reroll");
        }
        Check(RingVisitorBell()>0 && visitors.lastHero>0,"first hero before turn 4");
        int orders=0, gifts=0;
        for(int i=0;i<80;i++)
        {
            var small=NewVisit(new System.Random(171+i),VisitorType.Soldier);
            if(small.lines.Count==0) continue;
            orders++;
            Check(small.deal.units.All(u=>u.order.duration>=1 && u.order.duration<=5),"turns");
            if(small.deal.units.Any(u=>u.order.prize.Count>0)) gifts++;
        }
        Check(orders>40 && gifts>0 && gifts<orders,"ordinary visitor gifts without automatic supplies");
        visitors.lastHero=0;
        var h=NewVisit(rng,VisitorType.Hero);
        Check(h.deal.units.Count>=2 && h.deal.units.All(u=>u.extras.Count>=1),"hero minimum");
        var eq=h.lines.First().Gear.CreateInstance();
        eq.SetQuality(EquipmentQuality.Fine);
        int cash=gold;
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
        foreach(var node in ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing).branches.First(b=>b.id=="craftsmanship").nodes)
            Check(ArtisanGrowth.Train(g.blacksmithWorkshop.Artisan,node.id),"learn "+node.id);
        foreach(var gem in GemRegistry.Definitions) g.inventory.Blueprints.Grant(gem.id);
        bool boughtDesign=false;
        var natures=new System.Collections.Generic.HashSet<GuestNature>();
        int doubles=0,perfectGifts=0;
        var serviceKinds=new System.Collections.Generic.HashSet<ServiceKind>();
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
                var deal=t.deal;
                var units=deal.units;
                Check(deal.firstNature!=GuestNature.无 && g.visitors.charge>=0 && g.visitors.charge<=100,"initial nature and charge");
                natures.Add(deal.firstNature);
                if(deal.secondNature!=GuestNature.无)
                {
                    Check(VisitDeal.Compatible(deal.firstNature,deal.secondNature),"conflicting pair");
                    doubles++;
                }
                Check((deal.lockedGift!=null)==(deal.Total>=6),"locked before first visit");
                bool rolled=deal.Total>=6 && deal.rareRoll<deal.RareChance;
                Check((deal.gift.Count>0)==rolled,"preselected thanks");
                if(rolled)
                {
                    perfectGifts++;
                    var pool=GuestGiftPool(t).Concat(NatureGifts(deal.firstNature));
                    if(deal.secondNature!=GuestNature.无) pool=pool.Concat(NatureGifts(deal.secondNature));
                    var prize=deal.gift[0];
                    var product=TreasureChest.IsChest(prize.item?.definitionId)?GuildProduct.Chest:GuildSupply.Product(prize);
                    // 本用例已学齐宝石图纸，行会的同阶候选池耗尽时应转为升星卷轴。
                    bool gemScroll=pool.Contains(GuildProduct.GemPlan) && product==GuildProduct.Star &&
                        ItemKinds.Identify(prize.item?.definitionId)==ItemKinds.Kind.特殊物品 &&
                        GemRegistry.Definitions.All(gem=>g.inventory.Blueprints.HasBlueprint(gem.id));
                    Check(prize.item?.definitionId==ItemRegistry.EventPriorityScroll && t.office?.kind==Guild.Explorer ||
                        product.HasValue && (pool.Contains(product.Value) || pool.Contains(GuildProduct.Plan) && product==GuildProduct.Kit ||
                        gemScroll),"gift affinity "+prize.displayName+" "+product);
                }
                Check(units.All(u=>!u.extras.Any(x=>x.kind is ExtraKind.抵价 or ExtraKind.贡献 or ExtraKind.图纸特性) &&
                      (u.kind!=DemandKind.采购 || u.Line.Gear!=null || u.Line.id.StartsWith("gem_") || ManaShard.Find(u.Line.id)!=null)),
                      "no material requests");
                Check(units.Count>=1 && units.Count<=5 && units.All(u=>u.extras.Count<=2 && u.extras.All(x=>x!=null)
                    && u.order.duration>=1 && u.order.duration<=5 && u.Price>0),"unit shape");
                if(t.type==VisitorType.Lord) Check(t.name=="领地骑士" || t.name=="领主","lord name");
                if(t.hero!=null) Check(units.Count>=2 && units.All(x=>x.extras.Count>=1),"hero minimum");
                if(t.hero==null && t.lines.Count>1) largeOrders++;
                foreach(var u in units.Where(u=>!u.Selling))
                {
                    var line=u.Line;
                    if(u.kind==DemandKind.加工)
                    {
                        serviceKinds.Add(line.service);
                        Check(u.supplied.Count>0 && u.supplied.All(x=>x.quantity>0),"processing supplies");
                        if(line.Gear!=null) Check(!line.Matches(u.supplied[0],EquipmentQuality.Holy,true),"unfinished input "+line.service);
                    }
                    finishes[(int)t.type,(int)line.finish]++;
                    if(t.type==VisitorType.Soldier && u.kind==DemandKind.采购)
                        Check(line.quality<=EquipmentQuality.Excellent && line.finish==FinishRequest.Plain,"plain only");
                }
                var design=units.Find(u=>u.drawing!=null);
                if(!boughtDesign && design!=null)
                {
                    g.visitors.slots[0]=t;
                    g.PurchaseUnit(t,design);
                    Check(design.done && g.blacksmithWorkshop.Designs.Contains(design.drawing),"purchase style design");
                    boughtDesign=true;
                }
                var offer=units.Find(u=>u.Selling && !u.done);
                if(!bought && offer!=null)
                {
                    g.visitors.slots[0]=t;
                    int price=g.SaleCost(offer);
                    cash=g.gold;
                    g.PurchaseUnit(t,offer);
                    g.PurchaseUnit(t,offer);
                    Check(offer.done && g.gold==cash-price,"no repeat purchase");
                    bought=true;
                }
            }
        }
        for(int i=1;i<=3;i++) for(int j=1;j<=3;j++) Check(finishes[i,j]>0,"finish "+i+" "+j);
        Check(natures.Count==18 && doubles>0 && perfectGifts>0,"visitor coverage");
        Debug.Log($"PASS {natures.Count} personalities, {doubles} compatible pairs and {perfectGifts} aligned perfect gifts");
        Check(boughtDesign && bought && largeOrders>0,"sales, design and multi-equipment orders");
        Check(serviceKinds.Count==Enum.GetValues(typeof(ServiceKind)).Length-1,"service coverage "+string.Join(",",serviceKinds));
        Debug.Log($"PASS {n} visitor samples, quality and quantities, hero prerequisites, partial refunds, save, expiry, trade, guild and lord balances, gem/rune/decor");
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
        Check(supplied>1933 && supplied<2200,"player fair boosts NPC supply");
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

    internal void TestTradeSample()
    {
        void Check(bool ok,string label){if(!ok)throw new Exception("Trade sample "+label);}
        openDistrictShowcase=DistrictSample.Trade;
        Awake();
        var board=districtEvents.At(playerTeams.BaseCity);
        Check(TradeSample && districtShowcase && activeBuildingIndex==AdventurePage && openDistrictShowcase==0,"start");
        Check(board.entries.Count==7 && board.entries.Select(e=>e.Visit.site.kind).ToHashSet().SetEquals(
            AdventureSite.Kinds.Where(AdventureSite.IsMerchantKind)) && board.orders.Count==0,"merchants");
        Check(board.entries.Select(IncidentTile).Distinct().Count()==7,"distinct positions");
        foreach(var e in board.entries)
        {
            selectedIncident=e;
            var site=e.Visit.site;
            var item=site.kind==SiteKind.Caravan ? inventory.GetItems().FirstOrDefault(i=>site.Quote(i)>0) : null;
            var offer=site.offers.FirstOrDefault(o=>!o.Owned(inventory));
            int before=gold;
            Check(site.BuysItems==(site.kind==SiteKind.Caravan) && (site.BuysItems ? site.offers.Count==0 : site.wanted.Count==0) &&
                !TradeAtVisit(site,offer,inventory.GetItems().First(),!site.BuysItems) &&
                gold==before,"one way only "+site.kind);
            Check(site.Period==2 && (item!=null || offer!=null) && TradeAtVisit(site,offer,item,item!=null),
                site.kind+" "+siteNotice);
        }
        var g=TurnRoundtrip();
        Check(g.TradeSample && g.districtShowcase && g.gold==gold,"save");
        Check(g.BeginNextTurn(),"next day");
        Debug.Log("PASS trade sample all seven transactions, archive and next turn");
    }

    internal void TestLordSample()
    {
        void Check(bool ok,string label){if(!ok)throw new Exception("Lord sample "+label);}
        openDistrictShowcase=DistrictSample.Lords;
        Awake();
        var c=playerTeams.BaseCity;
        var offers=missionManager.GetAvailable(c).Where(m=>m.commission!=null).ToList();
        Check(LordSample && districtShowcase && activeBuildingIndex==2 && lordPage==2 && CanSummon(c),"start");
        Check(offers.Count==7 && offers.Select(o=>o.commission.kind).Distinct().Count()==7 &&
            offers.All(o=>LordBlocked(o)==null),"available "+string.Join(",",offers.Select(m=>m.title+LordBlocked(m))));
        var supply=offers.Single(t=>t.commission.kind==LordKind.军需储备);
        var parts=supply.commission.needs.Where(n=>n.goal==LordGoal.装备).ToArray();
        Check(parts.Length==2 && parts[0].id!=parts[1].id && parts.Sum(n=>n.amount)==5,"different supply items, same quota");
        var m=missionManager.Accepted.Single(t=>t.IsSummons);
        var j=m.commission;
        var texts=new HashSet<string>();
        foreach(var order in offers)
        {
            var variants=Enumerable.Range(0,32).Select(i=>LordStories.For(new LordCommission{
                kind=order.commission.kind,summons=order.IsSummons,seed=i})).ToHashSet();
            Check(variants.Count==3 && !variants.Overlaps(texts) && variants.All(t=>t.Length>=350 && t.Length<=460),"stories "+order.title);
            texts.UnionWith(variants);
        }
        Check(j.Staged && j.Total==9 && j.referencePower>=500 && j.Required==1 && j.prizes.Count==1 && m.reward.gold==0 && m.title.StartsWith("战役支援"),"terms");
        EndLordOrder(m,false,true);
        Check(missionManager.IsAccepted(m) && !PledgeAid(new CityAid{order=j.operation,kind=AidKind.Funds}),"protected");
        var voluntary=offers.Single(t=>t.commission.operation!=null);
        Check(AcceptHallMission(voluntary) && voluntary.commission.operation!=j.operation,"parallel support");
        var hero=playerTeams.Base.Characters.Members.First(h=>h.CanFight);
        var unit=playerTeams.Base.Units.Members.First(ReadyUnit);
        bool Send(MissionInstance job,LordGoal goal) => HandLord(job,job.commission.needs.First(n=>n.goal==goal),EquipmentQuality.Fine,true);
        var more=playerTeams.Base.Units.Members.Last(ReadyUnit);
        var force=new DistrictOrder{heroes={hero},units={more}};
        int limit=j.referencePower;
        j.PowerNeed.stageSize=(int)force.Power+1;
        j.PowerNeed.amount=j.PowerNeed.stageSize*3;
        Check(!SendReinforcements(m,force) && !AssignedHero(hero) && !AssignedUnit(more),"below threshold rejected");
        j.PowerNeed.stageSize=limit;j.PowerNeed.amount=limit*3;
        Check(!SendReinforcements(m,new DistrictOrder{units={more,more}}) && SendReinforcements(m,force) &&
            !SendReinforcements(m,force) && AssignedHero(hero) && AssignedUnit(more) && !SendReinforcements(voluntary,force) &&
            SendReinforcements(voluntary,new DistrictOrder{units={unit}}) && Send(voluntary,LordGoal.军饷),"separate rosters");
        var g=TurnRoundtrip();
        var call=g.missionManager.Accepted.Single(t=>t.IsSummons);
        var other=g.missionManager.Accepted.Single(t=>t.id==voluntary.id);
        Check(g.LordSample && g.districtShowcase && g.LordSupport(call.commission.operation)==call &&
            g.LordSupport(other.commission.operation)==other && g.ledger.aid.Count==2 &&
            call.commission.escort.contingent.heroes.Count==1 && call.commission.escort.contingent.units.Count==1 &&
            g.AssignedUnit(call.commission.escort.contingent.units[0]) && call.commission.referencePower==limit &&
            LordStories.For(call.commission)==LordStories.For(j),"roundtrip");
        Check(g.BeginNextTurn() && g.BeginNextTurn() && call.IsComplete && !other.IsComplete && g.ledger.aid.Count==1,"real combat");
        long before=g.fealty.Credit;
        int rest=g.missionManager.nextLordAccept;
        if(!g.missionManager.TrySettle(call,out var reward,out _))throw new Exception("call claim");
        g.GrantMissionReward(reward,call);
        Check(!call.commission.failedBattle && g.fealty.Credit==before+call.commission.Credit && reward.gold==0 && call.commission.Credit>0 && !g.missionManager.TrySettle(call,out _,out _) &&
            g.missionManager.nextLordAccept==rest,"single credit and no rest");
        Check(g.BeginNextTurn() && other.IsComplete && g.ledger.aid.Count==0,"separate resolution");
        Debug.Log("PASS lord sample all seven choices plus independent summons, two actual battles and archive");
    }

    internal void TestCreditRecall()
    {
        void Check(bool ok,string label){if(!ok)throw new Exception("Recall "+label);}
        openDistrictShowcase=DistrictSample.Lords;
        Awake();
        var city=playerTeams.BaseCity;
        var m=missionManager.Accepted.Single(t=>t.IsSummons);
        var j=m.commission;
        j.PowerNeed.stageSize=1;j.PowerNeed.amount=3; // 单独测试召回后解锁与替补，不依赖随机招募的兵种。
        fealty.Credit=100000;
        var plan=UnlockedTroops(city,GetOrCreateCityBuildingSystem(city)).First();
        var stack=RecruitWithCredit(city,plan.id,playerTeams.Base);
        bool Send(GameUnit u)=>SendReinforcements(m,new DistrictOrder{units={u}});
        Check(stack!=null && Send(stack),"send");
        CloseCityInterface();
        fealty.Credit=-70-Fealty.DailyIncome+fealty.Maintenance;
        Check(BeginNextTurn() && fealty.loans.Count==0 && !AssignedUnit(stack) &&
            !playerTeams.Base.Units.Members.Contains(stack) && !mapWarbands.Any(a=>a.Members.Contains(stack)) &&
            j.escort==null && j.Finished==0 && fealty.reserves.Count==0,"detach");
        var replacement=playerTeams.Base.Units.Members.First(u=>ReadyUnit(u)&&!AssignedUnit(u));
        Check(Send(replacement) && BeginNextTurn() && m.IsComplete,"replacement fights");
        Debug.Log("PASS credit recall releases summons for replacement");
    }

    internal void TestFundingOnly()
    {
        openDistrictShowcase=DistrictSample.Lords;
        Awake();
        var m=missionManager.Accepted.Single(t=>t.IsSummons);
        var j=m.commission;
        var n=j.needs.Single(x=>x.goal==LordGoal.军饷);
        gold=n.stageSize-1;
        if(HandLord(m,n,EquipmentQuality.Fine,true) || n.done!=0 || gold!=n.stageSize-1)
            throw new Exception("cash shortage took money");
        gold=5000;
        if(!HandLord(m,n,EquipmentQuality.Fine,true) || gold!=4500 || j.Finished!=1)
            throw new Exception("forced first stage");
        ResolveLordSupport(j.operation,true);
        if(!m.IsComplete || j.escort!=null || j.Credit!=18 || m.reward.gold!=0 || j.prizes.Any(j.Eligible))
            throw new Exception("cash only settlement");
        var other=missionManager.GetAvailable(m.publisher).Single(t=>t.commission?.operation!=null);
        if(!AcceptHallMission(other) || !HandLord(other,other.commission.needs.Single(x=>x.goal==LordGoal.军饷),EquipmentQuality.Fine,true) || gold!=4000)
            throw new Exception("voluntary first stage");
        ResolveLordSupport(other.commission.operation,false,null,false);
        if(gold!=4500 || missionManager.IsAccepted(other))throw new Exception("invalid action refund");
        Debug.Log("PASS mandatory cash-only support, exact cost, insufficient funds and canceled action refund");
    }

    internal void TestCallFailure()
    {
        void Check(bool ok,string label){if(!ok)throw new Exception("Call failure "+label);}
        openDistrictShowcase=DistrictSample.Lords;
        Awake();
        CloseCityInterface();
        var m=missionManager.Accepted.Single(t=>t.IsSummons);
        var c=m.publisher;
        var lord=LocationFaction(c);
        int before=lord.PlayerReputation;
        int rest=missionManager.nextLordAccept;
        Check(BeginNextTurn() && BeginNextTurn() && !missionManager.IsAccepted(m) && !m.IsComplete &&
            lord.PlayerReputation==before-5 && rest==missionManager.nextLordAccept,$"no participation day {Today} active {missionManager.IsAccepted(m)} complete {m.IsComplete} rep {before}->{lord.PlayerReputation} cd {rest}->{missionManager.nextLordAccept} {missionNotice}");
        var board=districtEvents.At(c);
        var other=missionManager.GetAvailable(c).Single(t=>t.commission?.operation!=null);
        Check(IssueSummons(other),"repeat call");
        var unit=playerTeams.Base.Units.Members.First(ReadyUnit);
        Check(SendReinforcements(other,new DistrictOrder{units={unit}}) &&
            AssignedUnit(unit),"soldiers");
        EndOath(false);
        Check(!missionManager.IsAccepted(other) && !AssignedUnit(unit) && lord.PlayerReputation==before-5,"release");
        Debug.Log("PASS ignored call penalty, unit deployment and end of fealty");
    }

    internal void TestCallPublication()
    {
        void Check(bool ok,string label){if(!ok)throw new Exception("Call publication "+label);}
        var regular=TestSupport(1);
        EndLordOrder(regular,true);
        var city=playerTeams.BaseCity;
        var board=districtEvents.At(city);
        int hits=Enumerable.Range(0,10000).Count(RollSummons);
        Check(hits>4800 && hits<5200,"probability "+hits);
        Check(!IssueSummons(regular) && SwearOath(city),"eligibility");
        missionManager.nextLordAccept=BuildingDay+3;
        int forced=0;
        for(int i=0;i<100;i++)
        {
            settings.seed=123+137*i;
            missionManager.nextLordWave=BuildingDay;
            SyncLordMissions(board);
            var call=missionManager.Accepted.FirstOrDefault(m=>m.IsSummons);
            var list=missionManager.GetAvailable(city);
            var support=call ?? list.FirstOrDefault(m=>m.commission?.operation!=null);
            if(support==null)continue;
            Check((call!=null)==RollSummons(support.commission.seed),"new posting");
            SyncLordMissions(board);
            Check(missionManager.Accepted.Count(m=>m.IsSummons)==(call==null?0:1),"no reroll");
            if(call==null)continue;
            forced++;
            Check(!list.Contains(call) && !missionManager.HasVoluntaryOrder,"exclusive and extra slot");
            if(forced==1)
            {
                Check(call.commission.referencePower==LordCommission.PowerStep(call.commission.stars,DistrictPower(call.commission.operation.goal)),"power requirement");
                var u=UnitRegistry.CreateInstance("human_militia");
                u.formationCount=u.maxFormationCount;
                playerTeams.Base.Units.AddUnit(u);
                var backup=UnitRegistry.CreateInstance("human_battle_angel");
                backup.formationCount=backup.maxFormationCount;
                playerTeams.Base.Units.AddUnit(backup);
                Check(SendReinforcements(call,new DistrictOrder{units={backup}}),"dispatch");
                int earned=call.commission.Credit;
                ResolveLordSupport(call.commission.operation,false,call.commission.escort);
                Check(call.IsComplete && call.commission.Credit==earned/2 && call.commission.failedBattle,"half");
                ReturnAid(call.commission.escort);
                missionManager.WithdrawOrder(call);
            }
            else EndLordOrder(call,true);
        }
        Check(forced>=15 && forced<=55,"forced postings "+forced);
        Debug.Log($"PASS calls {hits}/10000 probability checks, {forced} forced over 100 boards, cooldown, defeat");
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
        foreach(var entry in visits)
        {
            var site=entry.Visit.site;
            if(site.IsRecruitment) continue;
            Check(site.Period==(site.IsMerchant?2:3) && entry.until-Today==site.Period,"duration "+site.kind);
            foreach(var listing in site.offers)
            {
                if(listing.Part!=null)
                    Check(listing.price>0 && !listing.Owned(inventory),"new workshop part");
                else if(listing.payment!=null)
                    Check(listing.item.quantity>=4 && listing.payment.rank==listing.item.item.rank &&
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
        Check(!TradeAtVisit(market,offer,null,false) && !offer.sold,"failed purchase is free");
        gold=cash;
        Check(TradeAtVisit(market,offer,null,false) && gold==balance &&
            !TradeAtVisit(market,offer,null,false) && gold==balance,"limited stock and first purchase");
        selectedIncident=visits.Single(e=>e.Visit.site.kind==SiteKind.Goblin);
        var second=selectedIncident.Visit.site;
        var sale=second.offers.First(o=>o.item!=null && o.price>0);
        int spent=sale.price;
        Check(TradeAtVisit(second,sale,null,false) && gold==balance-spent,"another merchant on the same day");
        var copy=TurnRoundtrip();
        var restored=copy.districtEvents.At(copy.playerTeams.BaseCity);
        var visit=restored.entries.Single(e=>e.Visit?.site.kind==SiteKind.BlackMarket);
        Check(copy.districtShowcase && visit.Visit.site.offers[market.offers.IndexOf(offer)].sold && visit.Visit.site.equipmentProgress!=null,
            "restore stock");
        copy.selectedIncident=visit;
        var again=visit.Visit.site;
        Check(copy.TradeAtVisit(again,again.offers.First(o=>!o.sold),null,false),"same visit after reload");
        var tool=again.offers.First(o=>o.Part?.Main==true);
        var module=again.offers.First(o=>o.Part?.Main==false);
        int left=copy.gold-tool.price;
        Check(again.marketStage==market.marketStage && copy.TradeAtVisit(again,tool,null,false) &&
            tool.Owned(copy.inventory) && copy.gold==left && !copy.TradeAtVisit(again,tool,null,false),
            "purchase and unlock only once");
        Check(copy.blacksmithWorkshop.UnlockPart(module.partId) && !copy.TradeAtVisit(again,module,null,false) &&
            copy.gold==left && !module.sold,"part earned elsewhere not charged");
        var saved=copy.TurnRoundtrip();
        var parts=saved.districtEvents.At(saved.playerTeams.BaseCity).entries.Single(e=>e.Visit?.site.kind==SiteKind.BlackMarket).Visit.site;
        Check(parts.offers.Any(o=>o.partId==tool.partId && o.Owned(saved.inventory) && o.sold) &&
            parts.offers.Any(o=>o.partId==module.partId && o.Owned(saved.inventory) && !o.sold),"part stock roundtrip");
        for(int i=0;i<market.Period;i++) Check(copy.BeginNextTurn(),"advance");
        Check(!restored.entries.Contains(visit),"departure");
        TestTradeShelves();
        Debug.Log("PASS district showcase, all visitors, deployment timers, purchase, save and expiration");
    }

    private static void TestTradeShelves()
    {
        void Check(bool ok,string label) { if(!ok) throw new Exception("Trade shelves failed "+label); }
        Check(ItemRegistry.Find(EquipmentBlueprintItemRules.ScrollId).value==80,"scroll price");
        for(int tier=1;tier<=7;tier++)
        for(int n=0;n<=2;n++)Check(BlueprintOffer.StandardValue(tier,n)==1000*tier*(1<<n),"price curve");
        foreach(var definition in EquipmentRegistry.Definitions)
        {
            int traits=BlueprintCatalog.For(definition.id).Count;
            Check(traits<=2,"three traits must require player upgrade "+definition.id);
            var plan=BlueprintOffer.Find(EquipmentBlueprintItemRules.GetItemId(definition.id));
            Check(plan!=null && plan.value==definition.rank*(traits==2?4000:traits==1?2000:1000),"price "+definition.id);
        }
        var shoes=BlueprintOffer.Find(EquipmentBlueprintItemRules.GetItemId("doc_armor_239"));
        Check(shoes.value==4000,"first-tier dual trait");
        foreach(var kind in new[]{SiteKind.Blueprint,SiteKind.BlackMarket})
        {
            var old=new AdventureSite(kind,1,23);
            var unsold=new AdventureSite.Offer{blueprint=shoes,price=2100};
            var sold=new AdventureSite.Offer{blueprint=shoes,price=2100,sold=true};
            old.offers.Add(unsold);
            old.offers.Add(sold);
            old.RestoreTradeValues();
            Check(unsold.price==(kind==SiteKind.BlackMarket ? 3400 : 2800) && sold.price==2100,"old quote "+kind);
        }
        var shortSword=EquipmentBlueprintItemRules.GetItemId("doc_sword_01_short");
        Check(BlueprintOffer.Find(shortSword).value==2000 && ItemKinds.Identify(shortSword)==ItemKinds.Kind.图纸 &&
            ItemKinds.Identify("doc_sword_01_short")==ItemKinds.Kind.装备 &&
            ItemKinds.Identify(RuneRegistry.Definitions.First().id)==ItemKinds.Kind.符文 &&
            ItemKinds.Identify(GemRegistry.Definitions.First().id)==ItemKinds.Kind.宝石 &&
            ItemKinds.Identify("raw_gem_1")==ItemKinds.Kind.原石,"kind markers");
        foreach(var d in ItemRegistry.Definitions)
        {
            if(CitySupply.Basic(d.type)) Check(ItemKinds.Identify(d.id)==ItemKinds.Kind.基础材料 &&
                d.TypeLabel.StartsWith("基础材料 - ") && d.TypeLabel==d.CreateInstance().TypeLabel,"material "+d.id);
            if(d.type==ItemType.ProcessingSupply) Check(ItemKinds.Identify(d.id)==ItemKinds.Kind.加工品,"kit "+d.id);
            if(d.type==ItemType.Decoration) Check(ItemKinds.Identify(d.id)==ItemKinds.Kind.装饰品,"decor "+d.id);
            if((d.type==ItemType.Special && BlueprintOffer.Find(d.id)==null) || TreasureChest.IsChest(d.id))
                Check(ItemKinds.Identify(d.id)==ItemKinds.Kind.特殊物品,"special "+d.id);
        }
        var bag=InventorySystem.FieldBag();
        var supplies=ItemRegistry.Definitions.Where(d=>d.type==ItemType.ProcessingSupply && d.rank==1).ToList();
        foreach(var d in supplies.Skip(1)) bag.Receive(d.CreateInstance().ToInventoryItem());
        for(int rank=1;rank<=7;rank++)
        {
            int level=(rank-1)/2;
            AdventureSite Visit(SiteKind kind) => new(kind,11,947+rank,merchantProgress:()=>rank,buyer:bag);
            foreach(var kind in new[]{SiteKind.Wanderer,SiteKind.Goblin,SiteKind.Exchange})
            {
                var s=Visit(kind);
                var kits=s.offers.Where(o=>o.item.item?.type==ItemType.ProcessingSupply).ToList();
                var mats=s.offers.Where(o=>o.item.item!=null && CitySupply.Basic(o.item.item.type)).ToList();
                if(kind==SiteKind.Exchange)
                    Check(mats.Count==6+level && mats.All(o=>o.Units==1 && o.item.quantity==15+level*5),"exchange stacks");
                else
                    Check(mats.Count==4+level && mats.All(o=>o.Units>=30+10*level && o.Units<=50+10*level),"material stacks");
                if(rank==1 && kind==SiteKind.Wanderer)
                {
                    var offer=mats.First();
                    int wallet=100000,total=offer.price,all=offer.Units;
                    var pack=InventorySystem.FieldBag();
                    Check(!s.Buy(offer,all+1,11,pack,ref wallet,out _) && !s.Buy(offer,0,11,pack,ref wallet,out _) &&
                        wallet==100000 && pack.Used==0,"bad quantity");
                    Check(s.Buy(offer,3,11,pack,ref wallet,out _) && !offer.sold && offer.Units==all-3 &&
                        s.Buy(offer,11,pack,ref wallet,out _) && offer.sold && wallet==100000-total,"partial purchase");
                    var stack=pack.GetItems().Single();
                    Check(s.Quote(stack)==0 && !s.Sell(stack,11,pack,ref wallet,out _) &&
                        stack.quantity==all && wallet==100000-total,"no merchant buyback");
                    pack.Dispose();
                }
                Check(s.Expires==13 && s.offers.Count==8+(kind==SiteKind.Exchange?2:3)*level &&
                    kits.Count==2+level && kits.All(o=>o.item.quantity==4+level) &&
                    kits.Select(o=>o.item.item.definitionId).Distinct().Count()==kits.Count,"supply stock");
                if(rank==1) Check(kits[0].item.item.definitionId==supplies[0].id,"shortage priority");
                if(kind!=SiteKind.Exchange || rank!=1) continue;
                int money=0;
                var kit=kits[0];
                Check(!s.Buy(kit,11,bag,ref money,out _),"payment needed");
                var pay=kit.payment.CreateInstance();
                pay.SetQuality(ItemQuality.Normal);
                bag.Receive(pay.ToInventoryItem(3));
                Check(s.Buy(kit,12,bag,ref money,out _) && bag.GetQuantity(kit.payment.id)==0 &&
                    bag.GetQuantity(supplies[0].id)==4 && !s.Buy(kits[1],13,bag,ref money,out _),"exchange on second turn");
            }
            var black=Visit(SiteKind.BlackMarket);
            var gear=black.offers.Where(o=>o.item?.equipment!=null).Select(o=>o.item.equipment).ToList();
            Check(black.offers.Count==9+3*level && gear.Count==4+level &&
                gear[0].quality>=EquipmentQuality.Excellent && gear.All(g=>g.quality>=EquipmentQuality.Fine &&
                g.quality<=EquipmentQuality.Epic) && black.offers.Count(o=>o.Part?.Main==true)==1 &&
                black.offers.Count(o=>o.Part?.Main==false)==1+level && black.offers.All(o=>o.Part==null || o.Part.tier<=level+1) &&
                black.offers.Any(o=>o.item?.item?.definitionId==EquipmentBlueprintItemRules.ScrollId && o.item.quantity==20+rank*5),
                "rare stock "+rank);
            var plans=Visit(SiteKind.Blueprint);
            foreach(var shop in new[]{plans,black})
            foreach(var listing in shop.offers)
            {
                if(listing.blueprint is BlueprintOffer paper)
                    Check(paper.value==1000*paper.rank*(1<<(paper.gem?0:BlueprintCatalog.For(paper.id).Count)) &&
                        listing.price==Mathf.RoundToInt(paper.value*(shop==black?.85f:.70f)),"plan quote");
                if(listing.item?.item?.definitionId==EquipmentBlueprintItemRules.ScrollId)
                    Check(listing.price==listing.Units*(shop==black?52:56),"scroll quote");
            }
            Check(plans.offers.Count==10+3*level && plans.offers.Last().item.quantity==10+rank*5 &&
                plans.offers.Where(o=>o.blueprint!=null).Select(o=>o.blueprint.id).Distinct().Count()==9+3*level,"plan stock");
            var jeweler=Visit(SiteKind.Jeweler);
            Check(jeweler.offers.Count==6+2*level && jeweler.offers.All(o=>jeweler.Quote(o.item)==0),"jeweler stock, no buyback");
            var caravan=Visit(SiteKind.Caravan);
            Check(caravan.wanted.Count==3+level && caravan.RemainingOrders==5+2*level &&
                caravan.CaravanRate==150+10*level,"caravan budget");
        }
        var full=new AdventureSite(SiteKind.Blueprint,1,42,hasPlan:_=>true);
        Check(full.offers.All(o=>o.item?.item?.definitionId==EquipmentBlueprintItemRules.ScrollId),"no duplicate plans");
        var rng=new System.Random(92);
        foreach(var (index,min,max) in new[]{(0,10,20),(5,30,60),(8,75,120)})
        {
            var lot=GuildSupply.Roll(new GuildOffice{kind=Guild.Forge},index,bag,rng,requested:GuildProduct.Star);
            Check(lot.goods[0].quantity>=min && lot.goods[0].quantity<=max,"guild scroll quantity");
        }
        bag.Dispose();
        Debug.Log("PASS merchant shelves, consumables, scroll bundles and trade tiers 1-7");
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
        int lots=oldOwner.marketGoods.Count(g=>CityBuildingPlan.All[(int)sale.k].names.Contains(g.materialSource));
        Check(lots>=4*same && lots<=8*same,"sold plot stopped supplying");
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
        Check(!saved.AssignedUnit(saved.activeTeam.Units.Members.First()),"cancel no overfill");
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

    private MissionInstance TestSupport(int grade,Func<LordCommission,bool> select=null)
    {
        CreateWorld();
        var c=playerTeams.BaseCity;
        var board=districtEvents.At(c);
        board.orders.Clear();
        var rnd=new System.Random(21719);
        var goal=NewDistrictIncident(DistrictKind.Patrol,rnd.Next(),1,6);
        goal.name="托运护卫";
        goal.guards=BuildDistrictGuards(goal,c,rnd);
        board.Add(goal,rnd);
        var elite=UnitRegistry.CreateInstance("human_battle_angel");
        elite.formationCount=elite.maxFormationCount;
        var guard=CityGuard(c);
        guard.TryAddUnit(elite);
        var plan=new DistrictOrder{goal=goal,lord=c.ownerFactionId,units={elite}};
        plan.Schedule(Today);
        board.orders.Add(plan);
        guard.faction.GainReputation(1000);
        var m=CreateLordOrder(board,LordKind.战役支援,grade,1,rnd);
        for(int attempt=0;attempt<64 && m!=null && select?.Invoke(m.commission)==false;attempt++)
            m=CreateLordOrder(board,LordKind.战役支援,grade,1,rnd);
        if(m==null || select?.Invoke(m.commission)==false)throw new Exception("No eligible campaign");
        missionManager.GetAvailable(c).Add(m);
        if(!AcceptHallMission(m))throw new Exception("Cannot accept support "+LordBlocked(m));
        return m;
    }

    internal void TestLordRefund()
    {
        CreateWorld();
        var city=playerTeams.BaseCity;
        var b=districtEvents.At(city);
        var m=CreateLordOrder(b,LordKind.军需储备,1,1,new System.Random(3030));
        missionManager.GetAvailable(city).Add(m);
        if(!AcceptHallMission(m)) throw new Exception("supply acceptance failed");
        var equipment=m.commission.needs.First(x=>x.goal==LordGoal.装备);
        RefreshTaskDemand();
        if(!taskPlans.TryGetValue(equipment.id,out int required) || required<equipment.amount ||
            demand.Contains(m.commission.needs.Single(n=>n.goal==LordGoal.物资).id))
            throw new Exception("lord demand should mark only the blueprint");
        var partial=EquipmentRegistry.Find(equipment.id).CreateInstance();
        partial.SetQuality(EquipmentQuality.Fine);
        inventory.Receive(partial.ToInventoryItem());
        var other=EquipmentRegistry.Find(equipment.id).CreateInstance();
        other.SetQuality(equipment.quality);
        inventory.Receive(other.ToInventoryItem());
        var wanted=inventory.GetItems().Single(x=>x.equipment==partial);
        var spare=inventory.GetItems().Single(x=>x.equipment==other);
        OpenDelivery(m,equipment);
        if(!DeliveryCandidate(wanted) || !DeliveryCandidate(spare))throw new Exception("manual stock filter");
        deliveryItems.Add(wanted,1);
        deliveryItems.Add(spare,1);
        other.isLocked=true;
        ConfirmDelivery();
        if(!DeliveryOpen || deliveryItems.Count>0 || equipment.done!=0 || DeliveryCandidate(spare) ||
            !inventory.ContainsItem(wanted) || !inventory.ContainsItem(spare))throw new Exception("stale manual delivery");
        other.isLocked=false;
        deliveryItems.Add(wanted,1);
        ConfirmDelivery();
        if(DeliveryOpen || m.IsComplete || equipment.done!=1 || equipment.gear.Single()!=partial ||
            inventory.ContainsItem(wanted) || !inventory.ContainsItem(spare)) throw new Exception("manual delivery identity");
        var supply=m.commission.needs.Single(x=>x.goal==LordGoal.物资);
        inventory.Receive(ItemRegistry.CreateInstance(supply.id).ToInventoryItem(5));
        int start=inventory.GetQuantity(supply.id);
        OpenDelivery(m,supply);
        var stack=inventory.GetItems().First(x=>DeliveryCandidate(x) && x.quantity>=5);
        deliveryItems.Add(stack,2);
        ConfirmDelivery();
        if(DeliveryOpen || supply.done!=2 || inventory.GetQuantity(supply.id)!=start-2)
            throw new Exception("partial manual stack delivery");
        m.commission.issuer="expired";
        SyncLordMissions(b);
        SyncLordMissions(b);
        if(inventory.GetItems().Count(x=>x.equipment==partial)!=1 || missionManager.IsAccepted(m) ||
            inventory.GetQuantity(supply.id)!=start) throw new Exception("issuer change refund");
        Debug.Log("PASS lord stock partial delivery and refund once after issuer change");
    }

    internal void TestLordEscrow()
    {
        CreateWorld();
        var c=playerTeams.BaseCity;
        var b=districtEvents.At(c);
        var rng=new System.Random(106);
        var order=CreateLordOrder(b,LordKind.矿区开拓,1,1,rng);
        missionManager.GetAvailable(c).Add(order);
        if(!AcceptHallMission(order))throw new Exception("mine acceptance");
        var e=CommissionTarget(order);
        var id=ItemRegistry.Definitions.First(x=>x.type==ItemType.Mineral && x.rank==1).id;
        int start=inventory.GetQuantity(id);
        foreach(int amount in new[]{1,2,13,72})
        {
            var result=new GatheringResult{success=true,totalQuantity=amount,reserveConsumed=1};
            result.drops.Add(new GatheringDropStack{definitionId=id,quality=ItemQuality.Normal,quantity=amount});
            AdvanceLordMission(e,MissionType.DistrictHarvest,result);
            GatheringLocationSystem.AddToInventory(result,inventory);
        }
        if(!order.IsComplete || inventory.GetQuantity(id)-start!=88-32)
            throw new Exception("mine quota rounding or excess wrong");
        for(int tier=1;tier<=7;tier++)for(int stars=1;stars<=5;stars++)
        foreach(LordKind kind in Enum.GetValues(typeof(LordKind)))
        {
            var job=CreateLordOrder(b,kind,stars,tier,rng);
            if(job==null)continue;
            var j=job.commission;
            if(j.needs.Any(x=>x.amount<=0) || !j.needs.Any() || j.prizes.Count==0 ||
                j.needs.Any(n=>stars>1 && n.goal==LordGoal.装备 && n.quality<EquipmentQuality.Qualified) ||
                j.prizes.Any(p=>p.item?.item?.type==ItemType.BuildingMaterial))
                throw new Exception("invalid order "+kind+" "+stars);
        }
        Debug.Log("PASS lord mine 32 of 80, surplus, rewards and requirements at seven tiers");
    }

    internal void TestLordChoices()
    {
        void Check(bool ok,string label){if(!ok)throw new Exception("Lord choices: "+label);}
        var m=TestSupport(3,c=>c.needs.Any(n=>n.AnyGear));
        var j=m.commission;
        Check(j.Total==9 && j.Required==1 && j.cash==0 && !m.IsComplete,"three tracks");
        Check(!PledgeAid(new CityAid{order=j.operation,kind=AidKind.Funds}),"no duplicate aid");
        gold=10000;
        int cash=gold;
        var recipes=EquipmentRegistry.Definitions.Where(d=>d.rank==1 && d.materialRequirements.Count>0).Take(2).ToList();
        var n=j.needs.Single(n=>n.goal==LordGoal.装备);
        var wrong=EquipmentRegistry.Definitions.First(d=>d.rank==2).CreateInstance();
        wrong.SetQuality(EquipmentQuality.Fine);
        Check(n.AnyGear && !n.Matches(wrong),"rank restriction");
        for(int i=0;i<n.amount+1;i++)
        {
            var gear=recipes[i%2].CreateInstance();
            gear.SetQuality(EquipmentQuality.Qualified);
            gear.isLocked=i==0;
            inventory.Receive(gear.ToInventoryItem());
        }
        for(int i=1;i<=3;i++)
            Check(HandLord(m,n,EquipmentQuality.Qualified,true) && n.done==i*n.stageSize && j.Finished==i && j.Credit>j.CreditAt(i-1),"one stage "+i);
        Check(!m.IsComplete && gold==cash && inventory.GetItems().Any(i=>i.equipment?.isLocked==true),"equipment only and lock");
        var g=TurnRoundtrip();
        var job=g.missionManager.Accepted.Single(x=>x.id==m.id);
        j=job.commission;
        Check(j.Finished==3 && g.AidAvailable(j.operation),"save delivery and operation");
        var funds=j.needs.Single(x=>x.goal==LordGoal.军饷);
        for(int i=1;i<=3;i++)Check(g.HandLord(job,funds,EquipmentQuality.Fine,true) && g.gold==cash-funds.stageSize*i,"one salary step");
        Check(!g.HandLord(job,funds,EquipmentQuality.Fine,true) && j.Finished==6 && j.Credit==j.credit*120/100 && !job.IsComplete,"bonus after minimum");
        Check(j.prizes.Count(j.Eligible)==j.prizes.Count(x=>x.threshold==3)+1,"combo unlock");
        int earned=j.Credit;
        g.ResolveLordSupport(j.operation,false);
        Check(job.IsComplete && j.failedBattle && j.Credit==earned/2 && job.reward.gold==0 && !j.prizes.Any(j.Eligible),"defeat");
        Debug.Log("PASS three equipment and three cash stages, mixed gear, locks, save and defeat");
        var rng=new System.Random(97531);
        var plans=EquipmentRegistry.Definitions.Where(d=>d.materialRequirements.Count>0).GroupBy(d=>d.rank)
            .First(group=>group.Any(d=>!inventory.Blueprints.HasBlueprint(d.id)));
        inventory.Blueprints.Grant(plans.First().id);
        int any=0,unknown=0;
        for(int i=0;i<10000;i++)
        {
            var d=SupportRecipe(plans.Key,rng);
            if(d==null) any++;
            else if(!inventory.Blueprints.HasBlueprint(d.id)) unknown++;
        }
        Check(any>4800 && any<5200 && unknown>900 && unknown<1100,"gear distribution "+any+"/"+unknown);
        Debug.Log($"PASS 10000 gear requests, {any} flexible, {unknown} unlearned");
    }

    internal void TestLordPerfect()
    {
        var m=TestSupport(5,c=>c.needs.Count(n=>n.goal==LordGoal.装备)==3);
        var j=m.commission;
        var gearBatches=j.needs.Where(n=>n.goal==LordGoal.装备).ToArray();
        if(gearBatches.Select(n=>n.id).Distinct().Count()!=3 || gearBatches.Sum(n=>n.amount)!=12 ||
           gearBatches.Any(n=>n.Stages!=1 || n.AnyGear) || j.Total!=9)
            throw new Exception("Separate campaign recipes must keep three equipment stages");
        var force=new DistrictOrder();
        while(force.Power<j.PowerNeed.amount && force.units.Count<12)
        {
            var u=UnitRegistry.CreateInstance("human_battle_angel");
            u.formationCount=u.maxFormationCount;
            playerTeams.Base.Units.AddUnit(u);
            force.units.Add(u);
        }
        gold=50000;
        if(!SendReinforcements(m,force))throw new Exception("max power");
        foreach(var n in j.needs.Where(n=>n.goal!=LordGoal.战力))
        {
            if(n.goal==LordGoal.装备)
                for(int i=0;i<n.amount;i++)
                {
                    var gear=(n.AnyGear ? EquipmentRegistry.Definitions.First(d=>d.rank==n.rank) : EquipmentRegistry.Find(n.id)).CreateInstance();
                    gear.SetQuality(EquipmentQuality.Fine);
                    inventory.Receive(gear.ToInventoryItem());
                }
            if(n.goal==LordGoal.装备 && n!=gearBatches.Last() && HandLord(m,gearBatches.Last(),EquipmentQuality.Fine,true))
                throw new Exception("Different equipment incorrectly advanced another stage");
            for(int i=0;i<n.Stages;i++)if(!HandLord(m,n,EquipmentQuality.Fine,true))
                throw new Exception("Lord perfect submit "+n.Label+" missing "+n.Left);
        }
        if(m.IsComplete || j.Finished!=9 || j.Credit!=7350 || j.prizes.Count(j.Eligible)!=6)
            throw new Exception("Incorrect full support payout");
        if(!BeginNextTurn() || !BeginNextTurn() || !m.IsComplete || j.failedBattle)
            throw new Exception("Full support not resolved after actual combat");
        if(!missionManager.TrySettle(m,out var reward,out _))throw new Exception("Missing full support payment");
        var office=guilds.Lord(LocationFaction(m.publisher));
        long balance=office.credit;
        GrantMissionReward(reward,m);
        if(office.credit!=balance+7350 || missionManager.TrySettle(m,out _,out _))
            throw new Exception("Full support settlement duplicate or omitted");
        Debug.Log("PASS lord 9/9 perfect 7350 credit, actual combat, six prizes and one claim");
    }

    internal void TestLordCampaign()
    {
        void Check(bool ok,string label){if(!ok)throw new Exception("Lord campaign: "+label);}
        var m=TestSupport(1);
        var j=m.commission;
        Check(j.needs.GroupBy(n=>n.goal).Count(g=>g.Sum(n=>n.Stages)==3)==3 && j.Total==9 && j.Required==1,"three tracks");
        var unit=UnitRegistry.CreateInstance("human_battle_angel");
        unit.formationCount=unit.maxFormationCount;
        playerTeams.Base.Units.AddUnit(unit);
        var hero=CharacterRegistry.CreateRandomProfessionInstance(UnitRace.Human,2,new System.Random(42),"lord_ally");
        playerTeams.Base.Characters.Add(hero);
        int cash=gold;
        j.PowerNeed.stageSize=hero.CombatPower;
        j.PowerNeed.amount=3*hero.CombatPower;
        Check(SendReinforcements(m,new DistrictOrder{heroes={hero}}) && j.Finished==1,"exact first tier");
        Check(SendReinforcements(m,new DistrictOrder{heroes={hero},units={unit}}) && j.Finished>1,"reinforce");
        Check(AssignedHero(hero) && AssignedUnit(unit) && gold==cash,"reserve once");
        Check(BeginNextTurn() && !m.IsComplete && BeginNextTurn() && m.IsComplete && !j.failedBattle &&
            ledger.aid.Count==0 && !AssignedUnit(unit) && !AssignedHero(hero),"resolve with actual NPC battle");
        Check(!ItemRegistry.Definitions.Any(x=>x.type==ItemType.BuildingMaterial) &&
            ProductionSkillTreeRegistry.FindNode("production_construction")==null,"no masonry");
        var buildings=new RecruitmentBuildingSystem(SettlementRace.Human);
        var building=RecruitmentBuildingRegistry.FindByRace(SettlementRace.Human).First(x=>x.rank==1);
        int budget=building.GoldCost-1;
        Check(!buildings.Build(building,ref budget,0,0) && ++budget==building.GoldCost &&
            buildings.Build(building,ref budget,0,0) && budget==0,"gold-only construction");
        Debug.Log("PASS staged roster and one military point, NPC combat, release, gold-only construction");
    }

    internal static void TestBountyFormations()
    {
        // 原先按顺序填满前队，剩余预算归零后仍会为每支后队生成 1 人。
        var rng=new System.Random(915);
        int samples=0;
        foreach(var template in UnitRegistry.Units)
        {
            var unit=template.Copy();
            int full=unit.EstimateFormationPower(unit.maxFormationCount);
            foreach(int percent in new[]{1,40,100,105,160,330,720})
            {
                var band=new MapWarband("test_bounty",FactionRegistry.Wild,Vector2Int.zero,"悬赏测试");
                for(int i=0;i<3;i++)
                {
                    var stack=unit.Copy();
                    stack.formationCount=Math.Max(1,stack.maxFormationCount/2);
                    band.TryAddUnit(stack);
                }
                int target=Math.Max(1,full*percent/100);
                FitBountyFormations(band,target,rng);
                if(band.Members.Count==0 || band.Members.Any(u=>u.formationCount>u.maxFormationCount ||
                    u.formationCount<(band.Members.Count>1?2:1)))
                    throw new Exception("Invalid bounty formation "+template.id+" "+target);
                if(Math.Abs(NpcPolicy.Power(band)-target)>unit.EstimateFormationPower(1)+band.Members.Count)
                    throw new Exception("Bounty power drift "+template.id+" "+target+" "+NpcPolicy.Power(band));
                samples++;
            }
        }
        Debug.Log("PASS bounty formation sizes and reference power "+samples);
    }

    internal void TestLordHall()
    {
        TestBountyFormations();
        void Check(bool ok, string label) { if (!ok) throw new Exception("Lord hall: " + label); }
        CreateWorld();
        var city = playerTeams.BaseCity;
        var board = districtEvents.At(city);
        var offers = missionManager.GetAvailable(city);
        var local = offers.Where(m => m.IsDistrict).ToArray();
        Check(local.Length==3 && local.All(m=>m.commission!=null && m.commission.prizes.Count>=1),"three postings with prizes");
        SyncLordMissions(board);
        Check(local.All(offers.Contains),"no reroll");
        var order = CreateLordOrder(board,LordKind.讨伐强敌,1,1,new System.Random(790));
        offers.Add(order);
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
        Check(g.missionManager.TrySettle(m, out var reward, out _) && !g.missionManager.TrySettle(m, out _, out _),
            "claim once after the target disappears");
        var office=g.guilds.Lord(g.LocationFaction(m.publisher));
        long credit=office.credit;
        int cash=g.gold;
        g.GrantMissionReward(reward,m);
        g.GrantMissionReward(reward,m);
        Check(office.credit==credit+m.commission.Credit && g.gold==cash+300 && g.missionManager.nextLordAccept==g.BuildingDay+3,"claim credit once + cooldown");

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
        Check(!Respond(board,e,true,false)&&Tickets(this)==stock,"empty squad");
        sortieUnits.Add(unit);
        Check(!Respond(board,e,false,false)&&board.Plan(e)!=null&&Tickets(this)==stock,"skip cancellation");
        Check(Respond(board,e,true,false)&&board.Plan(e)==null&&Tickets(this)==stock-1,"priority");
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
        Check(Respond(board,mine,false,false) && mine.Attack,"mine attacked");
        int reserve=n.remainingReserve;
        Check(reserve>0&&reserve<n.maxReserve,"partial reserve");
        // 只在结束同日分支后读档，避免在切换了静态势力表之后继续操作旧世界。
        using var snapshot=new MemoryStream();
        Session.Write(new BinaryWriter(snapshot),this);
        int savedTickets=Tickets(this);
        Check(BeginNextTurn(),"next day");
        sortieUnits.Clear();
        sortieUnits.Add(unit);
        Check(Respond(board,mine,false,false) && SpeedDispatch(board,mine) && ExecuteDispatch(board,mine,false),"accelerated clear");
        Finish(this,mine);
        Check(!mine.Attack,"resumed shift after battle");
        snapshot.Position=0;
        var after=gameObject.AddComponent<GamePlaceholder>();
        new Session(new BinaryReader(snapshot)).Apply(after);
        Check(Tickets(after)==savedTickets,"saved priority tickets");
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

    private void TestDistrictBorders()
    {
        void Check(bool ok,string label) { if (!ok) throw new Exception("District borders "+label); }
        var saved=exploration;
        var home=playerTeams.BaseCity;
        int r=world.regionCities.IndexOf(home);
        var other=world.regionCities.First(c=>c.ownerFactionId!=home.ownerFactionId);
        string owner=home.ownerFactionId;
        try
        {
            exploration=null;
            EnsureDistrictBorders();
            var first=districtBorders;
            Check(first.width==BorderScale*world.texture.width && first.height==BorderScale*world.texture.height &&
                borderRegions.SequenceEqual(world.regionOwner) && borderRulers[r].id==owner,"alignment");
            EnsureDistrictBorders();
            Check(first==districtBorders,"cache");
            home.ownerFactionId=other.ownerFactionId;
            EnsureDistrictBorders();
            Check(first!=districtBorders && borderRulers[r].id==other.ownerFactionId,"allegiance");
            exploration=new MapExploration(world.width,world.height);
            exploration.Reveal(home.tile,1);
            EnsureDistrictBorders();
            Check(borderRegions.Contains(UnexploredRegion) && borderRulers.All(f=>f.id==null),"hidden rulers");
            exploration.See(home.tile,0);
            EnsureDistrictBorders();
            Check(borderRulers[r].id==other.ownerFactionId && borderRulers.Count(f=>f.id!=null)==1,"reveal");
        }
        finally { exploration=saved; home.ownerFactionId=owner; }
        Debug.Log("PASS district borders, cache, conquest, exploration and visibility");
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
        TestDistrictBorders();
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
        Check(tavernSystems.Count==0 && RingVisitorBell()>0 && visitors.slots[0]!=null,"visitors replace tavern");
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
        var town=copy.playerTeams.BaseCity;
        var training=copy.GetOrCreateCityBuildingSystem(town);
        var enlistment=UnlockedTroops(town,training).First();
        var locked=RecruitmentBuildingRegistry.FindByRace(town.race).FirstOrDefault(d=>!d.IsBuilt(training));
        Check(locked==null || copy.RecruitWithCredit(town,locked.id,copy.activeTeam)==null,"no unbuilt troops");
        var originalArmy=army.Members.ToArray();
        Check(copy.RecruitWithCredit(town,enlistment.id,copy.activeTeam)!=null && originalArmy.SequenceEqual(army.Members),"borrow");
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
        var sword=EquipmentRegistry.Definitions.Select(d=>d.CreateInstance().ToInventoryItem()).First(x=>AidWeapon(x,plan));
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
            Check(blacksmithWorkshop.DailyCapacity(station)==100 && blacksmithWorkshop.NextWorker(station)==smith,"capacity "+station);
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
        // 第 10 件完工时升级，当回合产能仍应耗尽，第 11 件不推进。
        smith.productionExperience=ArtisanGrowth.ExperienceForLevel(3)-10*ArtisanGrowth.CraftExperience(1);
        for(int i=0;i<11;i++)
            Check(blacksmithWorkshop.TryEnqueueBlueprint(forge,sword,inventory,out var why),why+" #"+i);
        var q=blacksmithWorkshop.GetQueue(forge);
        blacksmithWorkshop.CollectFinished(inventory);
        Check(q.Count==11 && q.All(j=>j.elapsedSeconds==0) && ledger.products==0,"enqueue only");
        blacksmithWorkshop.ExecuteQueue(forge,inventory);
        Check(q.Count==1 && q[0].durationSeconds==10 && q[0].elapsedSeconds==0 &&
            blacksmithWorkshop.AvailableCapacity(forge)==0 && ledger.products==10 && smith.level==3,"level-up adds no capacity, 10 completed + 1 queued");
        blacksmithWorkshop.SetOptions(Sword,new CraftOptions(true,0));
        Check(blacksmithWorkshop.GetBlueprintDurationSeconds(forge,sword,inventory)==20,"precise");
        blacksmithWorkshop.SetOptions(Sword,default);
        visitors.arrivalSeed=0;
        Check(RingVisitorBell()==2,"first arrivals");
        var tool=visitors;
        var forSale=sword.CreateInstance().ToInventoryItem();
        inventory.Receive(forSale);
        tool.Remove(tool.slots[0]);
        Check(tool.slots[0]==null,"no real-time requests");
        craftBlessing.AddCharge(BlessingKind.Luck,100);
        Check(craftBlessing.TryActivateLuck(),"luck");
        q[0].durationSeconds=275;
        Check(BeginNextTurn() && q.Count==1 && q[0].elapsedSeconds==0 && Today==2 && blacksmithWorkshop.AvailableCapacity(forge)==100 &&
            craftBlessing.LuckTurns==0 && tool.slots[0]==null && RingVisitorBell()>0 && tool.slots[0]!=null && smith.productionExperience>0,"first turn");
        tool.Remove(tool.slots[0]);
        Check(tool.slots[0]==null,"no same-day customer");
        Check(BeginNextTurn() && q.Count==1 && q[0].elapsedSeconds==100 && tool.slots[0]==null &&
            RingVisitorBell()>0 && tool.slots[0]!=null,"carry");
        var g=TurnRoundtrip();
        Check(g.Today==3 && g.blacksmithWorkshop.GetQueue(forge).Single().elapsedSeconds==100 && g.blacksmithWorkshop.AvailableCapacity(forge)==100 &&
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
            g.blacksmithWorkshop.GetQueue(forge).Single().elapsedSeconds==200,"sale and partial carry");
        g.blacksmithWorkshop.ExecuteQueue(forge,g.inventory);
        Check(g.blacksmithWorkshop.GetQueue(forge).Count==0 && g.blacksmithWorkshop.AvailableCapacity(forge)==25,"partial completion");
        for (int i=1;i<=4;i++)
        {
            int money=100000;
            Check(g.playerTeams.TechnologyTree.Research(Technology.Forging,ref money) &&
                g.blacksmithWorkshop.DailyCapacity(forge)==100+120*i &&
                g.blacksmithWorkshop.DailyCapacity(BlacksmithFunction.Crafting)==100+120*i &&
                g.blacksmithWorkshop.DailyCapacity(BlacksmithFunction.Processing)==100,"shared forge tech "+i);
        }
        int funds=50000;
        Check(!g.playerTeams.TechnologyTree.Research((Technology)GlobalTechnology.Count,ref funds) &&
            !g.playerTeams.TechnologyTree.Research((Technology)(GlobalTechnology.Count+1),ref funds) && funds==50000,
            "retired technology ids cannot be purchased");
        g=g.TurnRoundtrip();
        var worker=g.blacksmithWorkshop.Artisan;
        worker.trait=new CharacterTrait(TraitId.建筑师);
        worker.AddProductionExperience(ArtisanGrowth.ExperienceForLevel(40));
        for(int i=0;i<10;i++)
            Check(ArtisanGrowth.Train(worker,ArtisanGrowth.Treasure) && ArtisanGrowth.Train(worker,ArtisanGrowth.Salvage),
                "treasure and salvage "+i);
        worker.skills.Add(new GameSkill("artisan_forging_1","旧版提速",SkillType.Production,2));
        var copy=g.TurnRoundtrip();
        Check(ArtisanGrowth.LootPercent(copy.playerTeams.Base)==30 && ArtisanGrowth.ChestChance(10,copy.playerTeams.Base)==13 &&
            copy.blacksmithWorkshop.Artisan.skills.All(s=>!ArtisanGrowth.RetiredSpeed(s.id)), "base benefits and legacy skills on reload");
        Debug.Log("PASS turn start, stock, sale, 11-job FIFO, partial save, blessings, capacity and retired technology ids, base treasure");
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
        g.blacksmithWorkshop.forgeSpent=g.blacksmithWorkshop.DailyCapacity(forge)-10; // 仅剩一件铁剑的产能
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

public sealed partial class GamePlaceholder
{
    internal void TestIntroHeroesAndGems()
    {
        void Check(bool ok,string label){if(!ok) throw new Exception("Intro/gem: "+label);}
        CreateWorld(lesson:false);
        Check(BeginNextTurn() && BeginNextTurn() && Today==3,"third turn");
        visitors.lastHero=2;
        var rng=new System.Random(708);
        visitors.slots[0]=NewVisit(rng,VisitorType.Soldier);
        visitors.slots[1]=NewVisit(rng,VisitorType.Soldier);
        var first=visitors.slots[0];
        var missed=TurnRoundtrip();
        Check(missed.BeginNextTurn() && missed.Today==4 && missed.RingVisitorBell()>0 &&
            missed.visitors.introHeroes==1 && missed.visitors.slots.Any(g=>g?.hero!=null),"missed third turn");
        Check(RingVisitorBell()==1 && first==visitors.slots[0] && visitors.DisplaySlots(2)==3,"full counters");
        void Simple(Visitor guest)
        {
            Check(guest.hero is { rank:1, level:1 } && guest.deal.units.Count==2,"novice");
            Check(guest.deal.units.All(u=>u.kind==DemandKind.采购 && u.Line.amount==1 &&
                u.Line.Gear.rank==1 && inventory.Blueprints.HasBlueprint(u.Line.id) &&
                u.Line.quality==EquipmentQuality.Poor && u.Line.finish==FinishRequest.Plain &&
                u.order.duration==4 && u.extras.Single().kind==ExtraKind.加急),"terms");
        }
        Simple(visitors.slots[2]);
        var copy=TurnRoundtrip();
        Check(copy.visitors.introHeroes==1 && !copy.CanRingBell,"saved arrival");
        for(int i=0;i<3;i++) Simple(copy.NewVisit(rng,VisitorType.Hero,arrival:true));
        Check(copy.visitors.introHeroes==4,"last retry");
        var later=copy.NewVisit(rng,VisitorType.Hero,arrival:true);
        Check(later.deal.units[0].Line.quality>=EquipmentQuality.Poor && later.deal.units[0].Line.amount==1,"regular guest");
        var v=visitors.slots[2];
        foreach(var u in v.deal.units)
        {
            var gear=u.Line.Gear.CreateInstance();
            gear.SetQuality(EquipmentQuality.Poor);
            inventory.Receive(gear.ToInventoryItem());
            SubmitUnit(v,u,EquipmentQuality.Holy,true);
        }
        Check(v.AwaitingRecruitment,"completed");
        var declined=TurnRoundtrip();
        declined.ResolveGuest(declined.visitors.slots[2],false);
        Check(declined.visitors.introHeroes==1 && declined.visitors.DisplaySlots(2)==2,"declined keeps retries");
        Simple(declined.NewVisit(rng,VisitorType.Hero,arrival:true));
        ResolveGuest(v,true);
        Check(visitors.introHeroes==4 && visitors.DisplaySlots(2)==2 && playerTeams.Base.Characters.Members.Contains(v.hero),"recruited");
        var actor=BattleActor.FromCharacter(v.hero,BattleTeam.Left,0);
        var attr=new GemAttributes{quality=250,luster=250,pattern=250};
        int baseline=actor.EstimateCombatPower();
        foreach(var gem in GemRegistry.Definitions)
        {
            actor.gemSkills.Clear();
            actor.gemSkills.Add(gem.ability.Bind(gem,attr));
            int power=actor.EstimateCombatPower();
            Check(power>=baseline && power==actor.EstimateCombatPower(),gem.displayName);
            if(gem.ability.trigger==GemTrigger.主动) Check(power>baseline,gem.displayName+" active");
        }
        actor.gemSkills.Clear();
        actor.gemSkills.Add(GemRegistry.Find("gem_16").ability.Bind(GemRegistry.Find("gem_16"),attr));
        actor.morale=0;
        int silent=actor.EstimateCombatPower();
        actor.gemSkills.Clear();
        Check(silent==actor.EstimateCombatPower(),"zero morale");
        Debug.Log("PASS third turn, overflow, retries and recruitment, gem skill estimates");
    }

    internal void TestVisitorBell()
    {
        void Check(bool ok,string hint){if(!ok) throw new Exception("Door bell: "+hint);}
        CreateWorld();
        Check(CanRingBell && visitors.slots.All(v=>v==null),"empty at start");
        int[] Sources(bool soldier)=>Enum.GetValues(typeof(PlanSource)).Cast<PlanSource>()
            .Select(s=>Enumerable.Range(0,100).Count(i=>SelectPlanSource(soldier,i)==s)).ToArray();
        Check(Sources(true).SequenceEqual(new[]{35,30,30,5}),"soldier plan distribution");
        Check(Sources(false).SequenceEqual(new[]{10,50,35,5}),"hero plan distribution");
        int[] Weights(ShopSign sign)=>VisitorWeights(new ShopOffer{sign=sign},out _,out _,out _,out _,out _);
        Check(Weights(ShopSign.老铁匠铺).SequenceEqual(new[]{6000,2500,1000,500}),"opening weights");
        Check(Weights(ShopSign.百炼军械).SequenceEqual(new[]{9360,2500,790,500}),"opening arsenal weights");
        guilds.forge=7;
        Check(Weights(ShopSign.老铁匠铺).SequenceEqual(new[]{4500,3000,1500,1000}),"late weights");
        guilds.forge=1;
        visitors.arrivalSeed=34567;
        var copy=TurnRoundtrip();
        Check(copy.CanRingBell && copy.visitors.arrivalSeed==visitors.arrivalSeed &&
            RingVisitorBell()==2 && copy.RingVisitorBell()==2,"save before ringing");
        string Preview(Visitor v)=>$"{v.deal.seed}/{v.type}/{v.soldierId}/{v.lines.FirstOrDefault()?.id}";
        Check(visitors.slots.Take(2).Select(Preview).SequenceEqual(copy.visitors.slots.Take(2).Select(Preview)),
            "reload keeps the day's draw");
        copy.visitors.Remove(copy.visitors.slots[1]);
        copy=copy.TurnRoundtrip();
        Check(copy.RingVisitorBell()==0 && copy.visitors.slots[1]==null,"reload after ringing");
        var guest=copy.visitors.slots[0];
        guest.staysUntil=copy.Today+5;
        var initial=Preview(guest);
        Check(copy.BeginNextTurn() && copy.visitors.slots[1]==null && copy.RingVisitorBell()==1 &&
            copy.visitors.slots[0]==guest && Preview(guest)==initial && copy.visitors.slots[1]!=null,"keep returning guest");
        foreach(var v in copy.visitors.slots.Take(2)) v.staysUntil=copy.Today+5;
        Check(copy.BeginNextTurn() && copy.RingVisitorBell()==1 && copy.visitors.slots[2]?.hero!=null,
            "third turn can seat a hero even when full");
        Check(copy.BeginNextTurn() && copy.RingVisitorBell()==0 && copy.visitors.Remove(copy.visitors.slots[1]) &&
            copy.RingVisitorBell()==1 && copy.visitors.slots[0]==guest,"a full counter does not use the bell");
        var plans=new HashSet<string>();
        var units=new HashSet<string>();
        var types=new HashSet<VisitorType>();
        var openings=new HashSet<DemandKind>();
        var styles=new HashSet<int>();
        bool bulk=false;
        for(int i=0;i<64;i++)
        {
            visitors=new VisitorBook{arrivalSeed=i};
            Check(RingVisitorBell()==2,"first day");
            var a=visitors.slots[0];
            var b=visitors.slots[1];
            Check(a.type==VisitorType.Soldier,"guaranteed opening soldier");
            Check(b.type!=VisitorType.Soldier || a.soldierId!=b.soldierId,"two different visitors");
            var first=a.deal.units[0];
            openings.Add(first.kind);
            styles.Add(a.style);
            if(first.kind==DemandKind.采购 && first.Line.Gear!=null)
            {
                plans.Add(first.Line.id);
                bulk|=first.Line.amount>4;
            }
            units.Add(a.soldierId);
            types.Add(b.type);
        }
        Check(plans.Count>1 && units.Count>1 && types.Count>1,"varied openings on same map");
        Check(openings.Contains(DemandKind.出售) && styles.Count==3 && bulk,"normal soldier orders on day one");
        // 英雄保底触发时，第二个空位仍需留给士兵。
        visitors.lastHero=0;
        for(int day=2;day<=10;day++)
        {
            foreach(var v in visitors.slots.Take(2).ToArray()) visitors.Remove(v);
            Check(BeginNextTurn() && Today==day,"advance to day "+day);
            if(day==3) visitors.lastHero=0;
            Check(RingVisitorBell()==2 && visitors.slots.Take(2).Any(v=>v.type==VisitorType.Soldier),"soldier day "+day);
            if(day==3) Check(visitors.slots[0].type==VisitorType.Hero,"hero guarantee still has priority");
        }
        Debug.Log($"PASS bell, save and 64 draws on one map: {plans.Count} plans, {units.Count} units, {types.Count} visitor types");
    }

    internal void TestNoticeFees()
    {
        void Check(bool ok,string hint){if(!ok) throw new Exception("Notice fees: "+hint);}
        CreateWorld();
        var board=visitors.board;
        int start=gold;
        long fixedCosts=ExpectedSpending;
        Check(board.Post(ShopNotice.大宗订单,3) && !board.Post(ShopNotice.收购原料,1) &&
            board.Post(ShopNotice.承接急单,1,board.notices.Single()) &&
            gold==start && ExpectedSpending==fixedCosts+30,"replace before ringing");
        var copy=TurnRoundtrip();
        Check(copy.RingVisitorBell()==2 && copy.gold==start-30 && copy.NoticeFeesDue==0 &&
            copy.visitors.slots.Take(2).All(v=>v.deal.offer[ShopNotice.承接急单]==1),"one charge for two guests");
        board=copy.visitors.board;
        Check(board.Post(ShopNotice.来料加工,2,board.notices.Single()) &&
            copy.visitors.slots[0].deal.offer[ShopNotice.承接急单]==1,"existing demand unchanged");
        copy=copy.TurnRoundtrip();
        Check(copy.NoticeFeesDue==0 && copy.RingVisitorBell()==0 && copy.BeginNextTurn() &&
            copy.ledger.previous.notices==30 && copy.ledger.previous.OtherCosts==0 &&
            copy.gold==start-30-fixedCosts,"save after bell, no second charge");
        for(int i=0;i<7;i++)
        {
            int before=copy.gold;
            long forecast=copy.ExpectedSpending;
            Check(copy.NoticeFeesDue==75 && copy.BeginNextTurn() && copy.ledger.previous.notices==75 &&
                copy.gold==before-forecast,"no bell, recurring day "+i);
        }
        copy=copy.TurnRoundtrip();
        board=copy.visitors.board;
        Check(copy.ledger.previous.notices==75 && board.notices.Count==1,"receipt, no expiration");
        board.notices.Clear();
        Check(copy.NoticeFeesDue==0 && copy.BeginNextTurn() && copy.ledger.previous.notices==0,"withdraw");
        board=visitors.board;
        board.level=5;
        Check(board.Post(ShopNotice.收购原料,3) && board.Post(ShopNotice.薄利多销,2),"multiple notices");
        gold=100;
        Check(RingVisitorBell()==2 && gold==70 && visitors.slots[0].deal.offer[ShopNotice.承接急单]==1 &&
            visitors.slots[0].deal.offer[ShopNotice.收购原料]==0 && visitors.slots[0].deal.offer[ShopNotice.薄利多销]==0,
            "unaffordable postings pause");
        EarnGold(500);
        Check(BeginNextTurn() && ledger.previous.notices==30 && ledger.summary.Any(x=>x.Contains("本回合暂停")) &&
            NoticeFeesDue==255 && BeginNextTurn() && ledger.previous.notices==255,"resume next day without arrears");
        var legacy=new ShopBoard();
        legacy.notices.Add(new ShopBoard.Posting{kind=ShopNotice.大宗订单,rank=1,first=1,last=3});
        legacy.RestoreNotices(3);
        Check(legacy.Offer(3)[ShopNotice.大宗订单]==1 && legacy.Due(3)==0,"legacy last paid turn");
        legacy.RestoreNotices(4);
        Check(legacy.notices.Count==0,"do not restart a previously withdrawn notice");
        legacy.notices.Add(new ShopBoard.Posting{kind=ShopNotice.大宗订单,rank=1,first=1,last=3});
        legacy.notices.Add(new ShopBoard.Posting{kind=ShopNotice.广招英杰,rank=3,first=4,last=8});
        legacy.RestoreNotices(3);
        Check(legacy.notices.Single().kind==ShopNotice.广招英杰 && legacy.Due(3)==0 &&
            legacy.Offer(4)[ShopNotice.广招英杰]==3,"prepaid replacement keeps slot");
        Debug.Log("PASS recurring notice fees, replacement, withdrawal, bell, budget, shortage, save");
    }

    internal void TestDisplayPreference()
    {
        void Check(bool ok,string label){if(!ok) throw new Exception("Showcase preference: "+label);}
        CreateWorld(lesson:true);
        var board=visitors.board;
        var plan=EquipmentRegistry.Find(Sword);
        var soldier=new Visitor{type=VisitorType.Soldier,tier=1,style=1,rate=100,deal=new VisitDeal()};
        var line=new VisitorLine{id=plan.id,amount=1};
        soldier.lines.Add(line);
        var unit=new VisitUnit{kind=DemandKind.采购,order=soldier};
        int Sample()
        {
            var rng=new System.Random(9761);
            int fine=0;
            for(int i=0;i<10000;i++)
            {
                line.quality=board.DemandQuality(soldier,rng.Next(10000),1,Today);
                line.itemValue=EquipmentQualityRules.Price(plan.value,line.quality,0);
                var before=line.quality;
                ShopQuote(soldier,unit,rng,1);
                Check(line.quality>=before && line.quality<=EquipmentQuality.Excellent &&
                    line.itemValue==EquipmentQualityRules.Price(plan.value,line.quality,0),"grade bounds and price");
                if(line.quality>=EquipmentQuality.Fine) fine++;
            }
            return fine;
        }
        int empty=Sample();
        Check(empty>400 && empty<600,"opening quality odds");
        board.level=5;
        foreach(var d in EquipmentRegistry.Definitions.Where(x=>x.category!=plan.category).Take(12))
        {
            var item=d.CreateInstance();
            item.playerCrafted=true;
            item.SetQuality(EquipmentQuality.Holy);
            inventory.Receive(item.ToInventoryItem());
            Check(board.Exhibit(inventory,inventory.GetItems().First(e=>e.equipment==item)),"unrelated exhibit");
        }
        int full=Sample();
        Check(board.Preference.gear==96 && full>empty+300 && board.Preference.rune+board.Preference.decor+board.Preference.gem==0,
            "global upgrade without matching equipment or added finishes");
        var gear=board.At(0);
        gear.socketedGems.Add(GemRegistry.CreateInstance("gem_3",new GemAttributes{quality=100,luster=100,pattern=100}));
        gear.socketedRunes.Add(RuneRegistry.Definitions.First(r=>r.magic==2).CreateInstance());
        gear.decorationStyleRank=3;
        var pref=board.Preference;
        Check(pref.gem==4 && pref.rune==2 && pref.decor==6,"separate gem, rune and style strengths");
        var request=new VisitorLine{id=gear.definitionId,finish=FinishRequest.Rune,level=1,target=3};
        Check(!request.Matches(gear,allowExtra:true),"weak rune");
        gear.socketedRunes.Add(RuneRegistry.Definitions.First(r=>r.magic==3).CreateInstance());
        Check(request.Matches(gear,allowExtra:true) && board.Preference.rune==5,"single qualifying rune");
        request.finish=FinishRequest.Decoration;
        request.level=4;
        Check(!request.Matches(gear,allowExtra:true),"weak decoration");
        request.level=3;
        Check(request.Matches(gear,allowExtra:true),"sufficient decoration");
        var worker=blacksmithWorkshop.Artisan;
        foreach(var branch in ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing).branches
            .Where(b=>b.id is "gem" or "runes" or "art"))
            foreach(var node in branch.nodes.Take(2))
                if(worker.GetSkillLevel(node.id,SkillType.Production)==0) worker.skills.Add(SkillRegistry.CreateInstance(node.id,1));
        worker.skills.Add(SkillRegistry.CreateInstance(ArtisanGrowth.Ingenuity,3));
        var rng=new System.Random(393);
        var guest=new Visitor{type=VisitorType.Hero,tier=1};
        var offer=board.Offer(Today);
        var raised=new HashSet<FinishRequest>();
        for(int i=0;i<5000;i++)
        {
            var item=new VisitorLine{id=plan.id,amount=1};
            AddFinish(item,guest,3,rng,offer);
            if(item.level>1 || item.MinRuneMagic>1) raised.Add(item.finish);
        }
        Check(raised.SetEquals(new[]{FinishRequest.Gem,FinishRequest.Rune,FinishRequest.Decoration}),"higher finish targets");
        Check(board.Return(inventory,gear) && board.Preference.gear==88 &&
            board.Preference.gem+board.Preference.decor+board.Preference.rune==0,"remove exhibit");
        Debug.Log($"PASS display preference, style 1 soldier Fine+ per 10000, empty {empty}, full {full}");
    }

    internal void TestShopBoard()
    {
        void Check(bool ok,string label){if(!ok) throw new Exception("Shop board: "+label);}
        CreateWorld(lesson:true);
        var board=visitors.board;
        bool Descriptive(string text)=>!string.IsNullOrWhiteSpace(text) && !text.Any(char.IsDigit) && !text.Contains("%");
        foreach(ShopSign sign in Enum.GetValues(typeof(ShopSign)))
            Check(Descriptive(ShopBoard.SignSummary(sign)),"sign effect "+sign);
        foreach(ShopNotice notice in Enum.GetValues(typeof(ShopNotice)))
            for(int tier=1;tier<=3;tier++)
                Check(Descriptive(ShopBoard.NoticeSummary(notice,tier)),"notice effect "+notice);
        Check(visitors.charge==60 && visitors.Capacity==100 && board.Slots==4 && board.Posts==1 && board.notices.Count==0,"opening");
        var rng=new System.Random(333);
        var x=visitors.slots[0]=NewVisit(rng,VisitorType.Hero);
        var y=visitors.slots[1]=NewVisit(rng,VisitorType.Soldier);
        var first=x.deal.units[0];
        var second=y.deal.units[0];
        int cost=x.deal.BargainCost(first,0);
        Bargain(x,first,0);
        Check(visitors.charge==60-cost && first.haggled && !second.haggled,"shared debit");
        visitors.charge=0;
        Bargain(y,second,0);
        Check(!second.haggled && visitors.charge==0,"shared empty");
        visitors.slots[1]=null;visitors.slots[0]=null;
        Check(BeginNextTurn() && visitors.charge==0,"no refresh or day gain");
        int money=20000;
        var prices=new[]{1000,3000,6000,10000};
        for(int i=2;i<=5;i++)
        {
            int price=prices[i-2], shortByOne=price-1, before=money;
            Check(board.UpgradePrice==price && !board.Upgrade(ref shortByOne) && shortByOne==price-1,"cannot afford "+i);
            Check(board.Upgrade(ref money) && before-money==price && board.level==i && visitors.Capacity==75+i*25 &&
                visitors.charge==0 && board.Slots==2*i+2 && board.Posts==(i+1)/2,"level "+i);
        }
        Check(money==0 && board.UpgradePrice==0 && !board.Upgrade(ref money),"max level at 20000");
        Check(board.Change(ShopSign.英雄工坊,Today) && !board.Change(ShopSign.万货商行,Today+2),"cooldown");
        money=10000;
        var baseline=board.Offer(Today);
        Check(board.Post(ShopNotice.广招英杰,3) && !board.Post(ShopNotice.广招英杰,1) &&
            board.PayNotices(Today,ref money)==150 && money==9850 &&
            board.PayNotices(Today,ref money)==0,"daily price, duplicate and second payment");
        var preview=board.Offer(Today);
        Check(preview[ShopNotice.广招英杰]==3 && board.Offer(Today+1)[ShopNotice.广招英杰]==0 &&
            VisitorWeights(preview,out _,out _,out _,out _,out _)[2]>
            VisitorWeights(baseline,out _,out _,out _,out _,out _)[2],"paid weight");
        Check(board.Post(ShopNotice.承接急单,1) && board.Post(ShopNotice.大宗订单,2) &&
            !board.Post(ShopNotice.来料加工,2),"notice capacity");
        var sword=EquipmentRegistry.Find(Sword);
        var gear=sword.CreateInstance();
        gear.SetQuality(EquipmentQuality.Excellent);
        inventory.Receive(gear.ToInventoryItem());
        var stack=inventory.GetItems().First(i=>i.equipment==gear);
        gear.playerCrafted=true;
        gear.isLocked=true;
        Check(!board.Exhibit(inventory,stack),"locked");
        gear.isLocked=false;
        Check(board.Exhibit(inventory,stack,3) && board.At(0)==null && board.At(3)==gear && board.GearAppeal(sword)==80 &&
            !inventory.GetItems().Any(i=>i.equipment==gear),"exhibit custody");
        Check(ShopBoard.GemSeries("gem_1")==ShopBoard.GemSeries("gem_5") &&
            ShopBoard.GemSeries("gem_1")!=ShopBoard.GemSeries("gem_6"),"gem families");
        void ExhibitCopies(EquipmentItem original,int start)
        {
            for(int count=start;count<=4;count++)
            {
                var duplicate=original.Duplicate();
                inventory.Receive(duplicate.ToInventoryItem());
                var entry=inventory.GetItems().First(i=>i.equipment==duplicate);
                Check(board.Exhibit(inventory,entry)==(count<=3),"three per blueprint");
                Check(inventory.ContainsItem(entry)==(count==4),"blocked item stays in stock");
                if(original==gear)
                    Check(board.GearAppeal(sword)==80*Math.Min(count,3),"full effect per copy");
            }
        }
        ExhibitCopies(gear,2);
        var otherSword=EquipmentRegistry.Definitions.First(x=>x.category==sword.category && x.id!=sword.id).CreateInstance();
        otherSword.SetQuality(EquipmentQuality.Excellent);
        otherSword.playerCrafted=true;
        ExhibitCopies(otherSword,1);
        Check(board.exhibits.Count==6 && board.GearAppeal(sword)==285 && board.Appeal(_=>18)==108,
            "different blueprints in one category, full same-kind and resonance effects");
        while(board.exhibits.Count>1)
            Check(board.Return(inventory,board.exhibits.Last()),"return duplicate");
        visitors.charge=167;
        var copy=TurnRoundtrip();
        var saved=copy.visitors.board;
        Check(saved.Preference.gear==4 && copy.visitors.Capacity==200 && copy.visitors.charge==167 && saved.sign==ShopSign.英雄工坊 &&
            saved.exhibits.Count==1 && saved.At(0)==null && saved.At(3)==saved.exhibits[0] &&
            saved.nextSignDay==Today+3 && saved.notices.Count==3,"persistence");
        var posting=saved.notices[0];
        Check(!saved.Post(posting.kind,posting.rank,posting) &&
            saved.Post(ShopNotice.来料加工,2,posting) && !saved.Post(ShopNotice.广招英杰,1,posting) &&
            saved.PayNotices(Today+1,ref money)==180 && saved.Offer(Today+1)[posting.kind]==0 &&
            saved.Offer(Today+1)[ShopNotice.来料加工]==2,"switch notice");
        var exhibit=saved.exhibits[0];
        Check(saved.Return(copy.inventory,exhibit) && !saved.Return(copy.inventory,exhibit) &&
            copy.inventory.GetItems().Count(i=>i.equipment==exhibit)==1,"return once");
        foreach(ShopSign sign in Enum.GetValues(typeof(ShopSign)))
        {
            board.sign=sign;
            foreach(ShopNotice notice in Enum.GetValues(typeof(ShopNotice)))
            {
                board.notices.Clear();
                int rank=1+(int)notice%3;
                money=5000;
                Check(board.Post(notice,rank) && board.PayNotices(Today,ref money)==ShopBoard.Fee(rank),"post");
                var guest=NewVisit(rng,(VisitorType)((int)notice%4));
                Check(guest.deal.offer[notice]==rank && guest.deal.offer.sign==sign && guest.deal.units.Count<=5 &&
                    guest.deal.units.All(a=>a.Price>0) && visitors.charge==167,"generation");
            }
        }
        Debug.Log("PASS shop board, 12 signs x 16 notices, locked display, cooldown, shared charge and save");
    }

    internal void TestGuestDeals()
    {
        void Check(bool ok,string label){if(!ok) throw new Exception("Guest deal "+label);}
        for(int i=2;i<=15;i++)
            Check(VisitDeal.CoinPercent(i)>VisitDeal.CoinPercent(i-1) &&
                  VisitDeal.ComboCreditPercent(i)>VisitDeal.ComboCreditPercent(i-1) &&
                  VisitDeal.ComboChargePercent(i)>VisitDeal.ComboChargePercent(i-1),"combo increases at "+i);
        Check(VisitDeal.CoinPercent(6)==14 && VisitDeal.ComboCreditPercent(6)==5 && VisitDeal.ComboChargePercent(6)==20 &&
              VisitDeal.CoinPercent(15)==60 && VisitDeal.ComboCreditPercent(15)==25 &&
              VisitDeal.ComboChargePercent(15)==100,"six and fifteen bonus tiers");
        CreateWorld(lesson:true);
        visitors.arrivalSeed=0;
        RingVisitorBell();
        Check(visitors.slots[0].hero==null,"tutorial has no guaranteed hero");
        var rng=new System.Random(325);
        var v=visitors.slots[0]=NewVisit(rng,VisitorType.Hero);
        var d=v.deal;
        d.units.Clear();
        VisitUnit Unit(int extras)
        {
            var line=new VisitorLine{id=Sword,quality=EquipmentQuality.Qualified,amount=1};
            var u=new VisitUnit{order=new Visitor{lines={line},duration=3,rate=100},value=100};
            for(int i=0;i<extras;i++) u.extras.Add(new VisitExtra{kind=ExtraKind.提质,coins=20});
            d.units.Add(u);
            return u;
        }
        void Give(EquipmentQuality q)
        {
            var sword=EquipmentRegistry.Find(Sword).CreateInstance();
            sword.SetQuality(q);
            inventory.Receive(sword.ToInventoryItem());
        }
        // 控制其他变量，逐项验证位阶、总价、任务难度和附加等级。
        int[] ChargeCase(int tier,int value,int grade=0,int extraGrade=0)
        {
            var deal=new VisitDeal();
            var item=new VisitUnit{value=value,order=new Visitor{tier=tier,grade=grade}};
            var term=new VisitExtra{grade=extraGrade};
            item.extras.Add(term);
            deal.units.Add(item);
            var book=new VisitorBook();
            item.adjustment=25;
            int[] values={deal.BargainCost(item,0),deal.SwapCost(item,term),deal.AskCost(item),
                deal.RefreshCost(item),item.BaseCharge,item.ExtraCharge(term)};
            item.adjustment=-20;
            Check(deal.BargainCost(item,0)==values[0] && item.BaseCharge==values[4],"fixed original quote");
            book.charge=95;
            Check(book.Gain(deal,item,true,item.extras)==5 && book.charge==100,"recharge cap");
            return values;
        }
        var easy=ChargeCase(1,100);
        Check(easy.SequenceEqual(new[]{12,17,19,30,13,6}),"tier 1 quote");
        foreach(var harder in new[]{ChargeCase(7,100),ChargeCase(1,3100),ChargeCase(1,100,4)})
            Check(harder.Zip(easy,(high,low)=>high>low).All(x=>x),"all interactions and recovery scale");
        var hardExtra=ChargeCase(1,100,0,4);
        Check(hardExtra[1]==easy[1]+20 && hardExtra[5]==easy[5]+4,"extra grade");
        var top=ChargeCase(7,102300,4,4);
        Check(top.SequenceEqual(new[]{50,75,57,68,32,20}),"high demand charge");
        Debug.Log("PASS visitor charge by tier, original value, difficulty, optional conditions and cap");
        var profile=new VisitDeal{firstNature=GuestNature.虚荣};
        var dual=EquipmentRegistry.Find("doc_sword_02");
        Check(profile.PlanWeight(v,dual)==6 && profile.PlanWeight(v,dual)>new VisitDeal().PlanWeight(v,dual),"second trait affinity");
        var a=Unit(2);var b=Unit(2);var c=Unit(1);
        d.firstBonus=0;d.firstNature=GuestNature.务实;d.secondNature=GuestNature.无;
        visitors.charge=45;
        int initialChance=d.RareChance;
        d.lockedGift=null;
        LockGuestGift(v,new System.Random(44));
        int promised=d.lockedGift.coins;
        SyncDeal(v);
        var beforeDelivery=TurnRoundtrip().visitors.slots[0].deal;
        Check(beforeDelivery.ShowGift(Today) && beforeDelivery.lockedGift.coins==promised &&
            beforeDelivery.lockedGift.parts.SequenceEqual(d.lockedGift.parts) &&
            beforeDelivery.gift.Select(x=>x.displayName).SequenceEqual(d.gift.Select(x=>x.displayName)),"saved gift before delivery");
        Give(EquipmentQuality.Fine);
        Check(Earnable(a,PreviewVisit(a.order)).Count()==1,"stack +1");
        int start=gold;
        int swap=d.SwapCost(a,a.extras[0]);
        Negotiate(v,a,a.extras.First());
        Check(d.Total==8 && d.RareChance==initialChance && a.extras[0].changed && a.Step(a.extras[1])==1 &&
            visitors.charge==45-swap && gold==start,"replace only, fixed gift and cost");
        Negotiate(v,a,a.extras.First());
        Check(visitors.charge==45-swap,"no second swap");
        a.extras[0]=new VisitExtra{kind=ExtraKind.加急,target=1,coins=10};
        AcceptUnit(v,a);AcceptUnit(v,b);
        Check(visitors.accepted.Count==1 && v.lines.Count==2,"shared slot");
        SubmitUnit(v,a,EquipmentQuality.Holy,true);
        Check(a.Perfect && visitors.charge==45-swap+25 && gold==start+VisitUnit.Round((100+a.extras.Sum(x=>x.coins))*1.04) && !v.AwaitingRecruitment,"reward before recruitment");
        Give(EquipmentQuality.Excellent);
        SubmitUnit(v,b,EquipmentQuality.Holy,true);
        Check(b.Count==2 && !d.rewardPaid,"stack +2");
        Give(EquipmentQuality.Fine);
        int beforeGift=gold;
        SubmitUnit(v,c,EquipmentQuality.Holy,true);
        Check(gold==beforeGift+c.paid+promised,"payment equals fixed gift");
        Check(d.GiftEligible && d.rewardPaid && v.AwaitingRecruitment && !playerTeams.Base.Characters.Members.Contains(v.hero),"full gift");
        int balance=gold;
        SubmitUnit(v,c,EquipmentQuality.Holy,true);
        var copy=TurnRoundtrip();
        var saved=copy.visitors.slots[0];
        Check(!saved.deal.ShowGift(Today) && saved.AwaitingRecruitment && saved.deal.rewardPaid && saved.deal.lockedGift.coins==promised && copy.gold==balance,"recruit save");
        copy.ResolveGuest(saved,true);copy.ResolveGuest(saved,true);
        Check(copy.playerTeams.Base.Characters.Members.Contains(saved.hero) && saved.hero.equipmentSlots.All(s=>s.equippedItem==null)
            && copy.gold==balance,"independent empty hero");
        ResolveGuest(v,false);
        Check(gold==balance && visitors.slots[0]==null,"decline");
        v=visitors.slots[0]=NewVisit(rng,VisitorType.Soldier);
        d=v.deal;
        a=d.units.First();
        visitors.charge=0;
        Recommend(v,a); Bargain(v,a,0);
        Check(a==d.units[0] && !a.haggled && visitors.charge==0,"low charge");
        visitors.charge=100;
        int price=d.RefreshCost(a);
        var preserved=Unit(1);
        var before=d.Total;
        Recommend(v,a);
        Check(a!=d.units[0] && d.units[0].pitched && d.units.Last()==preserved && before==d.Total && visitors.charge==100-price,"single automatic recommendation");
        a=d.units[0];
        copy=TurnRoundtrip();
        saved=copy.visitors.slots[0];
        Check(saved.deal.units[0].pitched && copy.visitors.charge==visitors.charge && saved.deal.CharacterLabel==d.CharacterLabel,"persisted charge");
        Bargain(v,a,0);
        int left=visitors.charge;
        Check(left==100-price-d.BargainCost(a,0),"bargain cost");
        Bargain(v,a,1);
        Check(left==visitors.charge,"interaction guard");
        d.units.Clear();
        a=Unit(0);b=Unit(0);c=Unit(0);
        for(int i=0;i<3;i++) Give(EquipmentQuality.Fine);
        balance=gold;
        foreach(var u in d.units) SubmitUnit(v,u,EquipmentQuality.Holy,true);
        Check(gold==balance+306 && !d.rewardPaid && d.Extras==0,"base only combo");
        var gate=new VisitDeal();
        gate.units.AddRange(d.units);
        foreach(var entry in gate.units.Take(2)) entry.extras.Add(new VisitExtra{earned=true});
        Check(gate.Perfect && gate.Total==5 && !gate.GiftEligible,"no gift for five");
        gate.units[2].extras.Add(new VisitExtra{earned=true});
        Check(gate.GiftEligible && gate.Total==6 && gate.RareChance==10,"perfect six");
        gate.units[2].extras.Add(new VisitExtra{earned=true});
        Check(gate.GiftEligible && gate.Total==7 && gate.RareChance==15,"perfect seven");
        gate.units[1].extras[0].earned=false;
        Check(!gate.GiftPossible && !gate.GiftEligible && gate.Combo==6,"missed term closes perfect reward");
        v=visitors.slots[0]=NewVisit(rng,VisitorType.Hero);
        d=v.deal;
        d.units.Clear();a=Unit(2);b=Unit(1);
        Give(EquipmentQuality.Fine);Give(EquipmentQuality.Fine);
        SubmitUnit(v,a,EquipmentQuality.Holy,true);
        SubmitUnit(v,b,EquipmentQuality.Holy,true);
        Check(!v.AwaitingRecruitment && d.Bases==2 && d.Extras==2,"missed extra blocks recruitment");
        v=visitors.slots[0]=NewVisit(rng,VisitorType.Soldier);
        d=v.deal;
        d.units.Clear();
        a=Unit(0);
        a.extras.Add(new VisitExtra{kind=ExtraKind.追加,amount=2,coins=220});
        d.firstBonus=0;visitors.charge=0;
        Give(EquipmentQuality.Fine);
        balance=gold;
        SubmitUnit(v,a,EquipmentQuality.Holy,true);
        Check(visitors.charge==a.BaseCharge && a.Pending==2 && a.Line.Left==2 && a.done && !a.closed && gold==balance+100,"additional order");
        Give(EquipmentQuality.Fine);Give(EquipmentQuality.Fine);
        SubmitUnit(v,a,EquipmentQuality.Holy,true);
        SubmitUnit(v,a,EquipmentQuality.Holy,true);
        Check(visitors.charge==a.BaseCharge+a.ExtraCharge(a.extras[0]) && a.closed && a.Count==1 && d.Bases==1 && gold==balance+324,"additional once at combo two");
        v=visitors.slots[0]=NewVisit(rng,VisitorType.Soldier);
        d=v.deal;
        d.units.Clear();
        a=Unit(0);b=Unit(0);
        a.kind=DemandKind.加工;
        a.Line.service=ServiceKind.凹槽;
        a.Line.target=2;
        a.supplied.Add(EquipmentRegistry.Find(Sword).CreateInstance().ToInventoryItem());
        AcceptUnit(v,a);AcceptUnit(v,b);
        var other=EquipmentRegistry.Find(Sword).CreateInstance();
        other.socketCount=2;other.SetQuality(EquipmentQuality.Fine);
        inventory.Receive(other.ToInventoryItem());
        SubmitUnit(v,a,EquipmentQuality.Holy,true);
        Check(a.done && !b.done && visitors.accepted.Single()==v &&
            inventory.GetItems().Any(x=>x.equipment?.instanceId==a.supplied[0].equipment.instanceId),"substitute and shared slot");
        b.order.due=Today;
        Check(BeginNextTurn() && b.closed && !b.done && visitors.slots[0]!=v,"independent expiry");
        v=visitors.slots[0]=NewVisit(rng,VisitorType.Soldier);
        d=v.deal;d.units.Clear();
        a=Unit(0);
        a.kind=DemandKind.加工;
        a.supplied.Add(EquipmentRegistry.Find(Sword).CreateInstance().ToInventoryItem());
        AcceptUnit(v,a);
        balance=gold;
        DropUnit(v,a);
        Check(gold==balance && !inventory.GetItems().Any(x=>x.equipment?.instanceId==a.supplied[0].equipment.instanceId),"reclaim input");
        v=visitors.slots[0]=NewVisit(rng,VisitorType.Hero);
        d=v.deal;d.units.Clear();
        a=MakeUnit(v,DemandKind.出售,rng,1,2);
        d.units.Add(a);
        visitors.charge=80; d.seed=1;
        AskForGoods(v,a);
        int after=visitors.charge;
        AskForGoods(v,a);
        Check(visitors.charge==after && a.asked && after==80-d.AskCost(a),"ask once");
        foreach(var x in a.extras) x.include=true;
        gold=0;
        PurchaseUnit(v,a);
        Check(!a.done && !a.Sale.sold,"no gold");
        gold=1000000;
        int cost=SaleCost(a);
        PurchaseUnit(v,a);PurchaseUnit(v,a);
        Check(a.done && a.Perfect && gold==1000000-cost && visitors.charge==Math.Min(100,after+d.firstBonus+a.BaseCharge+a.extras.Sum(a.ExtraCharge)),"sell add-ons");
        v=visitors.slots[0]=NewVisit(rng,VisitorType.Hero);
        d=v.deal;
        d.units.Clear();d.gift.Clear();d.lockedGift=null;d.rareRoll=99;
        a=Unit(2);b=Unit(2);
        SyncDeal(v);
        var legacy=TurnRoundtrip().visitors.slots[0].deal;
        Check(legacy.ShowGift(Today) && legacy.lockedGift.coins==42,"old six-term visitor receives preview");
        var oldTerms=a.extras;
        a.extras=new List<VisitExtra>{new(){kind=ExtraKind.图纸特性},new(){kind=ExtraKind.贡献}};
        d.lockedGift=legacy.lockedGift;
        var migrated=TurnRoundtrip().visitors.slots[0].deal;
        Check(migrated.Total==4 && migrated.units[0].extras.Count==0 && migrated.ShowGift(Today) &&
            migrated.lockedGift.coins==42,"retire obsolete extras, preserve promised gift");
        a.extras=oldTerms;
        d.lockedGift=null;
        RollGuestGift(v,rng);
        balance=gold;
        void DeliverExcellent(VisitUnit unit)
        {
            Give(EquipmentQuality.Excellent);
            var sword=inventory.GetItems().First(x=>x.equipment?.quality==EquipmentQuality.Excellent &&
                unit.Line.Matches(x,EquipmentQuality.Holy,true));
            SubmitUnit(v,unit,EquipmentQuality.Holy,true,new(){[sword]=1});
        }
        DeliverExcellent(a);
        Check(d.Combo==3 && d.ShowGift(Today) && !d.rewardPaid && gold==balance+146,"six-term partial payment");
        DeliverExcellent(b);
        SubmitUnit(v,b,EquipmentQuality.Holy,true);
        Check(d.Combo==6 && d.rewardPaid && !d.ShowGift(Today) && gold==balance+146+160+42,"six-term gift awarded once");
        Debug.Log("PASS guest deals, stacked terms, remaining targets, combo, reward once, recruitment and save");
    }
}
