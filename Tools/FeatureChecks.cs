// 隔离 Unity 工程中与 Assets/Scripts 一起编译，-executeMethod FeatureChecks.Run。
using System;
using System.IO;
using System.Linq;
using UnityEngine;

public static class FeatureChecks
{
    private static void Formations()
    {
        void Check(bool ok,string why) { if (!ok) throw new Exception("Formations: "+why); }
        GameUnit Recruits(int count)
        {
            var troops = UnitRegistry.CreateInstance("human_militia");
            troops.formationCount = count;
            return troops;
        }
        var roster = new PlayerTeamSystem(default,default,new CharacterPartySystem(null),new PartySystem(false));
        var team = roster.FirstTeam;
        roster.SetBaseCity(new WorldLocation { type=WorldLocationType.City },default);
        var original = Recruits(12);
        roster.Recruit(team,original);
        var sword = EquipmentRegistry.Find("iron_sword_001").CreateInstance();
        sword.SetQuality(EquipmentQuality.Fine);
        original.EquipEquipment(0,sword,8);
        var slot = original.equipmentSlots[0];
        slot.RefinementGain(12,true);
        slot.ApplyWear(2,12);
        int issued = slot.equippedQuantity;
        int attack = slot.equippedCombatStatTotal.attackPower;
        float sum = slot.equippedArmamentTotal;
        Check(issued==8 && sum>800,"equipment setup");
        roster.Recruit(team,Recruits(4));
        Check(team.CombatCount==1 && original.formationCount==16 && Mathf.Approximately(slot.armamentPercent,sum/16),"weighted replenishment");
        var expected = slot.Copy();
        for (int n=1;n<16;n++)
        {
            Check(roster.SplitFormation(team,original,n,out var child,out var reason),reason);
            var split = child.equipmentSlots[0];
            Check(original.PlayerFormationKey!=child.PlayerFormationKey && original.formationCount+child.formationCount==16 &&
                slot.equippedQuantity+split.equippedQuantity==issued && Mathf.Approximately(slot.equippedArmamentTotal+split.equippedArmamentTotal,sum) &&
                slot.equippedCombatStatTotal.attackPower+split.equippedCombatStatTotal.attackPower==attack,"conservation "+n);
            Check(roster.MergeFormations(team,original,new[]{new TeamMember(original),new TeamMember(child)},out reason),reason);
            Check(team.CombatCount==1 && original.formationCount==16 && slot.equippedQuantity==issued &&
                Mathf.Approximately(slot.equippedArmamentTotal,sum) && slot.equippedCombatStatTotal.attackPower==attack,"roundtrip "+n);
        }
        for(int i=0;i<45;i++) Check(expected.ApplyWear(2,16)==slot.ApplyWear(2,16),"wear history "+i);
        original.injuredCount=2;
        team.CombatCapacity=1;
        Check(!roster.SplitFormation(team,original,3,out _,out _),"capacity guard");
        roster.Recruit(team,Recruits(18));
        Check(original.formationCount==30 && original.injuredCount==2 && roster.Base.Units.Members.Single().formationCount==4,"overflow to base");
        original.formationCount=27;
        var camp = new AdventureSite(SiteKind.MercenaryCamp,0,23);
        var offer=camp.recruits[0];
        offer.unit=Recruits(4);
        int funds=100000;
        Check(!camp.Hire(offer,0,team,ref funds,out _) && funds==100000 && original.formationCount==27,"field shortage atomic");
        offer.unit=Recruits(3);
        Check(camp.Hire(offer,0,team,ref funds,out _) && original.formationCount==30 && team.CombatCount==1,"full roster accepts field hires");
        team.CombatCapacity=5;
        team.isMoving=true;
        Check(!roster.SplitFormation(team,original,2,out _,out _),"no road split");
        team.isMoving=false;
        Check(roster.Recruit(team,original)==null && original.TotalUnitCount==32,"cannot recruit existing card");
        Check(roster.SplitFormation(team,original,10,out var detachment,out _) &&
            original.injuredCount==2 && original.formationCount==20 && detachment.injuredCount==0,"wounded stay in place");
        Check(roster.MergeFormations(team,detachment,new[]{new TeamMember(detachment)},out _) &&
            detachment.injuredCount==2 && detachment.formationCount==30 && team.CombatCount==1,"merge with wounded");
        original=detachment;
        var archer=UnitRegistry.CreateInstance("archer_001");
        team.Units.AddUnit(archer);
        Check(!roster.MergeFormations(team,original,new[]{new TeamMember(original),new TeamMember(archer)},out _),"mixed units rejected");
        Debug.Log("PASS split, merge, automatic recruitment and equipment conservation");
    }

    public static void Run()
    {
        string[] keys={"Craft.TestScenario","Craft.Tutorial","Craft.World.Size","Craft.World.FogOfWar"};
        var original=keys.ToDictionary(k=>k,k=>PlayerPrefs.HasKey(k)?PlayerPrefs.GetInt(k):(int?)null);
        var root=new GameObject("Workshop checks");
        root.SetActive(false);
        var state=UnityEngine.Random.state;
        try
        {
            PlayerPrefs.SetInt(keys[0],WorldGenerationSettings.NoTestScenario);
            PlayerPrefs.SetInt(keys[1],0);
            PlayerPrefs.SetInt(keys[2],0);
            PlayerPrefs.SetInt(keys[3],1);
            root.AddComponent<GamePlaceholder>().VerifyWorkshopFeatures();
            Formations();
            root.AddComponent<GamePlaceholder>().VerifyFealty();
            root.AddComponent<GamePlaceholder>().VerifyCharters();
            root.AddComponent<GamePlaceholder>().VerifyShortContracts();
            Debug.Log("PASS workshop features");
        }
        finally
        {
            UnityEngine.Random.state=state;
            UnityEngine.Object.DestroyImmediate(root);
            foreach (var p in original)
                if(p.Value.HasValue) PlayerPrefs.SetInt(p.Key,p.Value.Value);
                else PlayerPrefs.DeleteKey(p.Key);
        }
    }
}

public sealed partial class GamePlaceholder
{
    internal void VerifyFealty()
    {
        void Check(bool ok,string msg) { if (!ok) throw new Exception("Fealty: "+msg); }
        Awake();
        foreach (SettlementRace race in Enum.GetValues(typeof(SettlementRace)))
        {
            var pool=Fealty.Pool(race);
            Check(pool.Count>=2,"first-tier pool "+race);
            Debug.Log($"RESULT {race} categories="+string.Join(",",pool.Select(d=>d.category)));
        }
        var city=world.regionCities.First(c=>c!=null);
        var lord=LocationFaction(city);
        var other=world.regionCities.First(c=>LocationFaction(c)!=lord);
        var rival=LocationFaction(other);
        playerTeams.SetBaseCity(city,TileCenter(city.tile));
        activeTeam.currentTile=city.tile;
        activeTeam.displayPos=TileCenter(city.tile);
        cityInterfaceLocation=city;
        var guard=FindCityGarrison(lord,city);
        int start=guard.TotalUnits;
        lord.treasury=30000;
        RecruitForCity(lord,city,start,start,new System.Random(17));
        var armies=mapWarbands.Where(a=>a.homeLocation==city && a.isFieldArmy).ToList();
        Check(armies.Count==2 && guard.FormationCount>=4 && armies.All(a=>a.FormationCount>=3) &&
            armies.Sum(a=>a.TotalUnits)+guard.TotalUnits>start && lord.treasury<30000,"two paid priority armies");
        var link=new NpcConflict { first=lord.id,second=rival.id };
        SetWar(link,true);
        Check(!SwearOath(other) && SwearOath(city) && !SwearOath(city) && !SwearOath(other),"base only, exclusive");
        Check(rival.IsEnemy(FactionRegistry.PlayerFactionId) && FactionRegistry.Player.IsEnemy(rival.id) &&
            lord.GetRelation(FactionRegistry.PlayerFactionId)==FactionRelation.Ally,"inherit war");
        SetWar(link,false);
        Check(!rival.IsEnemy(FactionRegistry.PlayerFactionId),"inherit truce");
        Check(fealty.Find(0).orders.Count==2 && fealty.Find(0).orders[0].Definition.category!=fealty.Find(0).orders[1].Definition.category &&
            fealty.Find(0).Target==60 && fealty.Find(0).deadline==BuildingDay+10,"two orders");
        MarketGood Ore(int price) => new MarketGood {definitionId="iron_ore_001",displayName="铁矿",rank=1,price=price,quantity=2};
        var ore=Ore(137);
        var second=Ore(100);
        city.marketGoods.AddRange(new[]{ore,second});
        Check(MarketPrice(ore)==123 && ore.price==137 && CitySupply.PurchasePrice(other,ore,fealty.realm)==137 &&
            MarketPrice(new MarketGood {isEquipment=true,price=100})==100,"discount scope");
        tradeBuys.chosen.Add(ore);
        tradeBuys.chosen.Add(second);
        int purse=gold;
        BuyBatch();
        Check(gold==purse-213 && !city.marketGoods.Contains(ore) && !city.marketGoods.Contains(second),"local batch discount");
        int Issued(GamePlaceholder g) => g.mapWarbands.Where(g.SuppliesFrom).SelectMany(a=>a.Members)
            .SelectMany(u=>u.equipmentSlots).Sum(s=>s.equippedQuantity);
        int baseline=Issued(this);
        var first=fealty.Find(0).orders[0];
        void Stock(bool crafted,bool locked,EquipmentQuality quality)
        {
            var gear=first.Definition.CreateInstance();
            gear.SetQuality(quality);
            gear.playerCrafted=crafted;
            gear.isLocked=locked;
            inventory.Receive(gear.ToInventoryItem());
        }
        Stock(false,false,EquipmentQuality.Fine);
        Stock(true,true,EquipmentQuality.Fine);
        Stock(true,false,EquipmentQuality.Epic);
        Stock(true,false,EquipmentQuality.Fine);
        Check(inventory.GetItems().Any(it=>it.equipment!=null && NeededGear(it.equipment)),"supply protection");
        Check(SupplyLord(city,first,EquipmentQuality.Fine)==1 && first.delivered==1 &&
              SupplyCount(first,EquipmentQuality.Holy)==1,"crafted unlocked items and cap");
        Check(Issued(this)==baseline,"no immediate issue");
        long initial=fealty.Credit;
        Check(initial==3000 && fealty.daily==120,"fixed starting balance and income");
        long payroll=PlayerPayroll();
        var enlistment=UnlockedTroops(city,GetOrCreateCityBuildingSystem(city)).First();
        var originalSoldiers=mapWarbands.SelectMany(a=>a.Members).ToArray();
        int power=Fealty.Power(UnitRegistry.CreateInstance(enlistment.unitId));
        campaign.tutorial=new TutorialProgress{step=Lesson.Complete,practice=new PracticeProgress{stage=Practice.Allegiance}};
        var unit=RecruitWithCredit(city,enlistment.id,activeTeam);
        Check(unit!=null && unit.OnLoan && originalSoldiers.SequenceEqual(mapWarbands.SelectMany(a=>a.Members)) &&
            PlayerPayroll()==payroll && fealty.Credit==initial-power,"credit recruits without gold maintenance");
        Check(PracticeState.stage==Practice.Camp && practiceDialogs.Count==1 &&
            PracticeState.Reward((int)Practice.Allegiance).Contains("升星卷轴"),"tutorial follows a real loan");
        campaign.tutorial=null;
        Check(!playerTeams.SplitFormation(activeTeam,unit,1,out _,out _),"no splitting loans");
        int original=unit.TotalUnitCount;
        Check(fealty.CostBasis==power && fealty.Maintenance==power/40,"rent based on paid influence");
        unit.formationCount--;
        unit.injuredCount++;
        Check(fealty.CostBasis==power,"injury alone does not reduce rent");
        unit.formationCount-=2;
        int reduced=(int)Math.Round((double)power*(original-2)/original,MidpointRounding.AwayFromZero);
        Check(fealty.CostBasis==reduced && reduced<power,"casualties reduce rent");
        var billing=new Fealty();
        billing.loans.Add(new Fealty.Loan{unit=unit,power=1019,originalCount=unit.TotalUnitCount});
        billing.loans.Add(new Fealty.Loan{unit=unit,power=962,originalCount=unit.TotalUnitCount});
        for(int day=1;day<=40;day++)
        {
            billing.SettleDailyIncome();
            Check(billing.influence==120*day-1981*day/40,"daily fractional rent "+day);
        }
        Check(billing.remainder==0,"forty days pay the original rental fee");
        using var stream=new MemoryStream();
        Session.Write(new BinaryWriter(stream),this);
        stream.Position=0;
        var game=gameObject.AddComponent<GamePlaceholder>();
        new Session(new BinaryReader(stream)).Apply(game);
        var pact=game.fealty;
        var loan=pact.loans.Single();
        Check(pact.daily==120 && loan.originalCount==original && pact.CostBasis==reduced,"saved rent basis");
        Check(game.Holder(loan)==game.activeTeam && loan.unit.OnLoan && pact.Find(0).Delivered==1 &&
            pact.Credit==initial-power && game.PlayerPayroll()==payroll,"save restores single real card");
        var npcCards=game.mapWarbands.SelectMany(a=>a.Members).ToArray();
        long before=pact.Credit;
        loan.recalled=true;
        game.SettleReturns();
        Check(pact.Credit==before && pact.loans.Count==0 && npcCards.SequenceEqual(game.mapWarbands.SelectMany(a=>a.Members)) &&
            !loan.unit.OnLoan && !game.activeTeam.Units.Members.Contains(loan.unit),"return no refund");
        Check(pact.Find(0).pendingQuality[(int)EquipmentQuality.Fine]==1,"pending supply survives reload");
        var town=game.playerTeams.BaseCity;
        game.cityInterfaceLocation=town;
        void Deliver(Fealty.Supply part,int count)
        {
            for(int i=0;i<count;i++)
            {
                var gear=part.Definition.CreateInstance();
                gear.SetQuality(EquipmentQuality.Qualified);
                gear.playerCrafted=true;
                game.inventory.Receive(gear.ToInventoryItem());
            }
            Check(game.SupplyLord(town,part,EquipmentQuality.Qualified)==count,"delivery "+count);
        }
        Deliver(pact.Find(0).orders[0],29);
        Deliver(pact.Find(0).orders[1],15);
        Check(pact.Find(0).pendingQuality[(int)EquipmentQuality.Qualified]==44 && pact.Find(0).Delivered==45,"partial delivery");
        Check(pact.Find(0).Penalty==150,"45/60");
        pact.Credit=1000;
        baseline=Issued(game);
        game.TickFealty(10);
        Check(Issued(game)==baseline+45 && pact.Find(0).pendingQuality==null,"partial issue "+(Issued(game)-baseline));
        Check(pact.Credit==970 && pact.Find(0).Penalty==600 && pact.Find(0).deadline==20 && pact.Find(0).Delivered==0,"period settlement");
        var owner=game.LocationFaction(town);
        int rep=owner.PlayerReputation;
        foreach (var part in pact.Find(0).orders) Deliver(part,30);
        Check(pact.Find(0).Fulfilled && pact.Find(0).Penalty==0 && owner.PlayerReputation==rep+20,"once only success");
        pact.Credit=10000;
        var secondLoan=game.RecruitWithCredit(town,enlistment.id,game.activeTeam);
        Check(secondLoan!=null && secondLoan!=loan.unit,"second loan");
        pact.Credit=pact.Maintenance-pact.daily-49;
        game.TickFealty(11);
        Check(pact.Credit==-49 && pact.loans.Count==1,"negative warning only");
        pact.Credit=pact.Maintenance-pact.daily-50;
        game.TickFealty(12);
        Check(pact.Credit==-50 && pact.loans.Count==0 && pact.Lord==owner && !game.mapWarbands.Any(a=>a.Members.Contains(secondLoan)),"recall at -50");
        owner.GainReputation(300);
        rep=owner.PlayerReputation;
        baseline=Issued(game);
        game.TickFealty(20);
        Check(Issued(game)==baseline+60,"full issue "+(Issued(game)-baseline));
        var shipment=Ore(100);
        town.marketGoods.Add(shipment);
        var cart=new System.Collections.Generic.Dictionary<MarketGood,(int,int)> {{shipment,(90,2)}};
        var destination=game.world.regionCities.First(c=>c!=town);
        int funds=90;
        bool Dispatch(string realm) => TradeConvoy.Dispatch(town,destination,20,cart,ref funds,
            (a,b)=>new System.Collections.Generic.List<Vector2Int>{b},game.convoys,out _,realm);
        Check(!Dispatch(null) && funds==90 && Dispatch(pact.realm) && funds==0,"remote discount and stale quote");
        Check(pact.Find(0).Delivered==0 && pact.Find(0).deadline==30,"fresh contract after delivery");
        pact.Credit=10000;
        var final=game.RecruitWithCredit(town,enlistment.id,game.activeTeam);
        Check(final!=null,"loan before nonpayment");
        pact.Credit=pact.Find(0).Penalty-100-pact.daily+pact.Maintenance;
        game.TickFealty(30);
        Check(pact.loans.Count==0 && !game.mapWarbands.Any(a=>a.Members.Contains(final)),"return even when penalty skips -50");
        Check(game.MarketPrice(shipment)==100,"price restored");
        Check(pact.realm==null && owner.PlayerReputation==rep-150,"forfeit at -100");
        Check(game.SwearOath(town) && pact.Credit==-100,"no repeated signing bonus");
        game.EndOath(true);
        Check(pact.realm==null && owner.GetRelation(FactionRegistry.PlayerFactionId)==FactionRelation.Neutral,"voluntary release");
        Debug.Log("PASS fealty, AI mustering, relations, supply, maintenance, default and save");
    }

    internal void VerifyCharters()
    {
        void Check(bool ok,string why) { if(!ok) throw new Exception("Charters: "+why); }
        Awake();
        foreach (SettlementRace race in Enum.GetValues(typeof(SettlementRace)))
        {
            var simulated=new Fealty{race=race,realm="probe"};
            for(int tier=1;tier<=2;tier++)
            {
                var probe=simulated.Open(tier,0,77);
                for(int i=1;i<=25;i++)
                {
                    probe.StartPeriod(race,i,77);
                    Check(probe.Target==(tier==1?60:50) && probe.orders.Count==tier+2 &&
                        probe.orders.Select(o=>o.recipe).Distinct().Count()==tier+2,"pool "+race);
                    foreach(var o in probe.orders)
                    {
                        var gear=o.Definition.CreateInstance();
                        gear.playerCrafted=true;
                        gear.SetQuality(EquipmentQuality.Poor);
                        Check(!o.Matches(gear),"reject low quality");
                        gear.SetQuality(EquipmentQuality.Qualified);
                        Check(o.Matches(gear)==(gear.rank!=4),"quality floor");
                        gear.SetQuality(EquipmentQuality.Fine);
                        Check(o.Matches(gear),"valid delivery");
                    }
                    var kit=Fealty.RollBenefit(tier,i,new System.Random(i));
                    Check(kit.choices.Count==3 && kit.choices.Select(c=>c.name).Distinct().Count()==3 &&
                        kit.choices.All(c=>c.items.Count>0 && c.items.All(it=>it.quantity>0)),"reward pool");
                }
            }
        }
        var city=world.regionCities.First(c=>c!=null);
        var owner=LocationFaction(city);
        var other=world.regionCities.First(c=>LocationFaction(c)!=owner);
        playerTeams.SetBaseCity(city,TileCenter(city.tile));
        activeTeam.currentTile=city.tile;
        activeTeam.displayPos=TileCenter(city.tile);
        cityInterfaceLocation=city;
        Check(SwearOath(city) && !SignContract(city,1),"locked");
        void Deliver(int tier,int amount)
        {
            foreach(var order in fealty.Find(tier).orders)
            {
                int n=Math.Min(amount,order.Left);
                if(n==0) break;
                for(int i=0;i<n;i++)
                {
                    var eq=order.Definition.CreateInstance();
                    eq.SetQuality(order.minimum);
                    eq.playerCrafted=true;
                    inventory.Receive(eq.ToInventoryItem());
                }
                Check(SupplyLord(city,order,EquipmentQuality.Holy)==n,"supply "+order.recipe);
                amount-=n;
            }
            Check(amount==0,"delivered requested quantity");
        }
        Deliver(0,60);
        Check(!SignContract(city,1),"insufficient standing");
        owner.GainReputation(200);
        inventory.Blueprints.Grant(Fealty.Pool(city.race,2).First().id);
        Check(!SignContract(other,1) && SignContract(city,1) && !SignContract(city,1),"parallel sign");
        Check(fealty.Tier==1 && fealty.DailyTotal==320 && fealty.Credit==5000 &&
            fealty.Find(0).Fulfilled && fealty.Find(1).Delivered==0,"border sign preserves basic");
        var sample=new MarketGood{definitionId="iron_ore_001",price=100,quantity=1};
        Check(MarketPrice(sample)==85 && TradeConvoy.OrderDelay(city,fealty.realm,1)==4,"border rights");
        Deliver(1,47);
        TickFealty(10);
        Check(fealty.career.benefits.Count==0 && fealty.Credit==5000+320-217 && fealty.Completed(0)==1,"below 80 percent");
        Deliver(1,48);
        TickFealty(20);
        Check(fealty.career.benefits.Count==1 && fealty.Completed(1)==0 && fealty.Credit==5103+320-600-200,"80 percent");
        for(int day=30;day<=50;day+=10)
        {
            Deliver(1,60);
            if(day<50)Check(!SignContract(city,2),"need three periods");
            TickFealty(day);
        }
        Check(!SignContract(city,2),"requires workshop");
        var worker=activeTeam.Characters.Members.First();
        foreach(int rank in new[]{3,4})
        {
            var def=EquipmentRegistry.Definitions.First(d=>d.rank==rank &&
                BlacksmithFunctionRules.CanCraftBlueprint(BlacksmithFunction.Forging,d));
            inventory.Blueprints.Grant(def.id);
            foreach(var req in def.craftRequirements.Where(r=>!r.isTool))
                worker.skills.Add(SkillRegistry.CreateInstance(req.id,req.level));
        }
        Check(blacksmithWorkshop.AssignWorker(BlacksmithFunction.Forging,worker,out var msg),msg);
        long old=fealty.Credit;
        Check(SignContract(city,2),"eligible "+SigningRequirement(2));
        Check(fealty.Tier==2 && fealty.Credit==old+3000 && fealty.DailyTotal==640 && fealty.Completed(1)==3 &&
            MarketPrice(sample)==80 && RegularArmyBonus && TradeConvoy.OrderDelay(city,fealty.realm,2)==3 &&
            TradeConvoy.OrderDelay(other,fealty.realm,2)==5,"regular rights");
        var u=UnitRegistry.CreateInstance("human_militia");
        Check(GetOrCreateCityBuildingSystem(city).PlayerQuota(u,Standing.Trusted,50,0,RegularArmyBonus).remaining==30,"+25%");
        var regular=fealty.Find(2);
        regular.deadline=63;
        Deliver(2,50);
        Check(regular.pendingQuality.Skip(3*Fealty.Grades).Sum()==6 && regular.pendingQuality.Sum()==50,"ranked issue");
        Deliver(1,60);
        TickFealty(60);
        Check(regular.Fulfilled && regular.deadline==63 && fealty.career.benefits.Count==5,"independent deadlines");
        TickFealty(63);
        Check(fealty.career.benefits.Count==6 && fealty.Completed(2)==1,"regular benefit");
        Deliver(1,48);
        Deliver(2,40);
        regular.deadline=70;
        TickFealty(70);
        Check(fealty.career.benefits.Count==8 && fealty.career.benefits.TakeLast(2).Select(b=>b.tier).Distinct().Count()==2,
            "two rewards on same day");
        using var stream=new MemoryStream();
        Session.Write(new BinaryWriter(stream),this);
        stream.Position=0;
        var g=gameObject.AddComponent<GamePlaceholder>();
        new Session(new BinaryReader(stream)).Apply(g);
        var f=g.fealty;
        g.cityInterfaceLocation=g.playerTeams.BaseCity;
        var benefits=f.career.benefits;
        var lot=benefits.Last();
        Check(f.DailyTotal==640 && f.Completed(1)==4 && f.Find(2).orders.Last().minimum==EquipmentQuality.Fine &&
            benefits.Count==8 && lot.tier==2,"save advanced contract");
        Check(g.ClaimBenefit(g.cityInterfaceLocation,lot,lot.choices[0]) &&
            !g.ClaimBenefit(g.cityInterfaceLocation,lot,lot.choices[1]) && benefits.Count==7,"claim once");
        f.Find(2).stopAfterPeriod=true;
        g.TickFealty(80);
        Check(f.DailyTotal==320 && f.Find(2)==null && f.Find(1)!=null && !g.RegularArmyBonus,"independent expiration");
        g.EndOath(false);
        Check(benefits.Count==0 && f.Tier==0 && g.MarketPrice(sample)==100 && !g.RegularArmyBonus,"cancel");
        Check(g.SwearOath(g.cityInterfaceLocation) && f.Bonus(1)==0 && f.Bonus(2)==0,"no duplicate grants");
        Debug.Log("PASS advanced contracts, three races, concurrent terms, quota, prices, benefits, save");
    }

    internal void VerifyShortContracts()
    {
        void Check(bool ok,string why) { if(!ok) throw new Exception("Temporary: "+why); }
        Awake();
        var city=world.regionCities.First(c=>c!=null);
        playerTeams.SetBaseCity(city,TileCenter(city.tile));
        activeTeam.currentTile=city.tile;
        activeTeam.displayPos=TileCenter(city.tile);
        cityInterfaceLocation=city;
        Check(SwearOath(city),"swear");
        fealty.Lord.GainReputation(600);
        fealty.Find(0).deadline=1000;
        fealty.Credit=20000;
        var board=fealty.temporary;
        board.Refresh(BuildingDay,settings.seed,SupplyPriority);
        var original=board.offers.ToList();
        board.Refresh(BuildingDay,1717,SupplyPriority);
        Check(original.Count>=3 && original.Count<=5 && original.SequenceEqual(board.offers),"stable offers");
        ShortContract Sign(ShortKind kind)
        {
            var job=new ShortContract{kind=kind};
            job.Generate(new System.Random(25),SupplyPriority);
            board.offers.Add(job);
            Check(SignShort(city,job) && !SignShort(city,job),"sign once "+kind);
            return job;
        }
        board.offers.Clear();
        var militia=Sign(ShortKind.Militia);
        var uniform=Sign(ShortKind.Uniform);
        var trial=Sign(ShortKind.Trial);
        var levy=Sign(ShortKind.Levy);
        var extra=new ShortContract{kind=ShortKind.Hunt};
        board.offers.Add(extra);
        Check(!SignShort(city,extra) && board.active.Count==4,"limit");
        Check(uniform.delivery.orders.Select(a=>a.Definition.category).Distinct().Count()==2,"two armor classes");
        foreach(var job in new[]{militia,uniform,trial})
        {
            foreach(var order in job.delivery.orders)
            {
                var sample=order.Definition.CreateInstance();
                sample.SetQuality(order.minimum);
                Check(!order.Matches(sample),"no bought gear");
                sample.playerCrafted=true;
                sample.isLocked=true;
                Check(!order.Matches(sample),"lock");
                for(int i=0;i<order.required;i++)
                {
                    var gear=order.Definition.CreateInstance();
                    gear.SetQuality(order.minimum);
                    gear.playerCrafted=true;
                    inventory.Receive(gear.ToInventoryItem());
                }
                Check(SupplyLord(city,order,EquipmentQuality.Holy)==order.required,"full delivery "+job.Title);
            }
            Check(job.Completed && job.receipt.Length>0,"reward "+job.Title);
        }
        for(int i=0;i<2;i++)
        {
            var material=ItemRegistry.CreateInstance(levy.materials[i]);
            material.SetQuality(ItemQuality.Normal);
            inventory.Receive(material.ToInventoryItem(50));
            Check(SubmitLevy(city,levy,i)==50 && SubmitLevy(city,levy,i)==0,"levy "+i);
        }
        Check(levy.Completed && militia.Collected==0,"no prepayment");
        var daily=fealty.DailyTotal;
        for(int i=1;i<=10;i++) TickFealty(i);
        Check(fealty.Credit==20000+10*daily && board.active.Single()==uniform && uniform.period==2 &&
            uniform.Done==0 && !uniform.Completed,"concurrent, early completion and rollover");
        var half=uniform.delivery.orders.First();
        for(int i=0;i<half.required;i++)
        {
            var gear=half.Definition.CreateInstance();
            gear.playerCrafted=true;
            gear.SetQuality(half.minimum);
            inventory.Receive(gear.ToInventoryItem());
        }
        Check(SupplyLord(city,half,EquipmentQuality.Holy)==12 && !uniform.Completed,"half a term");
        for(int i=11;i<=20;i++) TickFealty(i);
        Check(fealty.Credit==20000+10*daily+1200-350 && board.active.Count==0 &&
            fealty.statement.Contains("1050"),"failed second period only");
        previousBuildingDays=20;
        board.Refresh(20,settings.seed,SupplyPriority);
        board.offers.Clear();
        var mine=Sign(ShortKind.Mine);
        var hunt=Sign(ShortKind.Hunt);
        var muster=Sign(ShortKind.Muster);
        var camp=Sign(ShortKind.Camp);
        Check(ReservedCamp(camp.camp.warband),"reserved");
        var unit=UnitRegistry.CreateInstance("human_militia");
        Check(LoanPrice(unit)==(Fealty.Power(unit)*7+5)/10,"loan discount");
        void Gather(ItemType type,int n)
        {
            var result=new GatheringResult{success=true,totalQuantity=n,totalValue=n};
            result.drops.Add(new GatheringDropStack{quantity=n,totalValue=n,
                definitionId=ItemRegistry.Definitions.First(d=>d.type==type).id});
            ShortGather(city,result);
            if(type==ItemType.Mineral) Check(result.totalQuantity==60,"mine yield");
        }
        Gather(ItemType.Mineral,50);
        Gather(ItemType.Bone,30);
        var beast=new MapWarband("test",FactionRegistry.Wild,city.tile,"test");
        beast.TryAddUnit(UnitRegistry.CreateInstance("dwarf_hound"));
        Check(ShortVictory(beast,null)==BattleLoot.ContractBonus.Hunt && !hunt.Completed && mine.Completed,"first hunt");
        Check(ShortVictory(beast,null)==BattleLoot.ContractBonus.Hunt && hunt.Completed && muster.Completed,"second hunt");
        var loot=new System.Collections.Generic.List<InventoryItem>{
            ItemRegistry.Definitions.First(d=>d.type==ItemType.Bone).CreateInstance().ToInventoryItem(100),
            ItemRegistry.Definitions.First(d=>d.type==ItemType.Decoration).CreateInstance().ToInventoryItem(100)
        };
        Check(BattleLoot.AddSpoils(loot,null,new System.Random(1),BattleLoot.ContractBonus.Hunt)==20 &&
            loot[1].quantity==100,"hunt adds only basic materials");
        Check(BattleLoot.AddSpoils(loot,null,new System.Random(1),BattleLoot.ContractBonus.Camp)==33,
            "camp adds both materials and decoration");
        TickFealty(21);
        using var stream=new MemoryStream();
        Session.Write(new BinaryWriter(stream),this);
        stream.Position=0;
        var g=gameObject.AddComponent<GamePlaceholder>();
        new Session(new BinaryReader(stream)).Apply(g);
        var restored=g.fealty.temporary;
        camp=restored.active.Single(j=>j.kind==ShortKind.Camp);
        Check(restored.active.Count(c=>c.Completed)==3 && g.campManager.Camps.Contains(camp.camp) &&
            g.ReservedCamp(camp.camp.warband) && camp.paidDays==1,"save links and receipts");
        Check(g.ShortVictory(camp.camp.warband,camp.camp)==BattleLoot.ContractBonus.Camp && camp.Completed,"camp victory");
        g.campManager.ClearByNpc(camp.camp,1);
        long before=g.fealty.Credit;
        int total=g.fealty.DailyTotal;
        for(int i=22;i<=30;i++) g.TickFealty(i);
        Check(g.fealty.Credit==before+9*total && restored.active.Count==4 &&
            restored.active.All(j=>j.period==2 && !j.Completed && j.paidDays==0),"continued dividends");
        Check(g.ReservedCamp(camp.camp.warband),"new target");
        for(int i=31;i<=40;i++) g.TickFealty(i);
        Check(restored.active.Count==0 && g.fealty.Credit==before+9*total+1200-(total-120)*5,
            "four concurrent defaults");
        Debug.Log("PASS 8 temporary contracts, 40 days, concurrent fulfillment, receipts, fines, save and new camp");
    }

    internal void VerifyWorkshopFeatures()
    {
        void Check(bool ok,string note) { if(!ok) throw new Exception("Workshop: "+note); }
        Awake();
        Check(settings.fogOfWar && gold==5000 && inventory.Used==0 &&
              activeTeam.Characters.CraftsmanCount==1 && activeTeam.CombatCount==0,"free world");
        var city=world.regionCities.First(c=>c!=null);
        playerTeams.SetBaseCity(city,TileCenter(city.tile));
        var soldier=UnitRegistry.CreateInstance("human_militia");
        soldier.injuredCount=3;
        soldier.formationCount=2;
        activeTeam.Units.AddUnit(soldier);
        activeTeam.moveToTile=city.tile;
        activeTeam.stepToPos=TileCenter(city.tile);
        activeTeam.stepStartTime=Time.time-5;
        activeTeam.stepDurationSeconds=1;
        activeTeam.isMoving=true;
        AdvanceMovement(activeTeam);
        Check(soldier.formationCount==5 && soldier.injuredCount==0,"healed casualties");
        var path=world.regionCities.Select(c=>PlayerPath(city.tile,c.tile)).First(p=>p!=null && p.Count>=3);
        var blocked=path[0];
        var mock=new WorldLocation{tile=blocked,type=WorldLocationType.Camp};
        world.locations.Add(mock);
        void CheckBypass()
        {
            Check(PlayerPath(city.tile,path.Last())?.Contains(blocked)!=true,"hostile transit");
            Check(PlayerPath(city.tile,blocked)?.Count==1,"explicit attack");
        }
        CheckBypass();
        mock.type=WorldLocationType.City;
        mock.ownerFactionId=FactionRegistry.WildFactionId;
        CheckBypass();
        mock.type=WorldLocationType.CityBuilding;
        mock.building=new CityBuilding{kind=CityBuildingKind.Barracks,city=mock};
        CheckBypass();
        world.locations.Remove(mock);
        cityInterfaceLocation=city;
        city.marketGoods.Clear();
        foreach (int q in new[]{2,3,1})
            city.marketGoods.Add(new MarketGood{definitionId="iron_ore_001",displayName="铁矿",quantity=1,price=1,rank=1,quality=q});
        var list=OrderedGoods();
        Check(list[0].quality==3 && list[2].quality==1,"sort");
        tradeBuys.Pick(list,list[0],false,false);
        tradeBuys.Pick(list,list[1],true,false);
        BuyBatch();
        Check(gold==4998 && city.marketGoods.Count==1 && selectedTradingGood==list[2],"batch and next: "+tradingNotice);
        var sword=EquipmentRegistry.Find(Sword);
        var item=sword.CreateInstance().ToInventoryItem();
        inventory.Receive(item);
        Check(CalculateSellPrice(item)==Mathf.Max(1,Mathf.RoundToInt(.6f*item.equipment.SalePrice)),"gear sale");
        var visitor=visitors.slots[0]=new Visitor{rate=100,lines=new(){new VisitorLine{id=sword.id,amount=1}}};
        Check(gold==4998,"no instant sale");
        DeliverVisit(visitor,EquipmentQuality.Holy,false,false);
        Check(gold>4998 && visitors.slots[0]==null,"visitor sale");
        var hero=new CharacterPartySystem().Members.First(h=>h.Role==CharacterRole.Hero);
        playerTeams.Base.Characters.Add(hero);
        var slot=hero.equipmentSlots.First(s=>SlotDefinition(s,1)!=null);
        var gear=SlotDefinition(slot,1).CreateInstance();
        gear.processingPoints=1;
        slot.SetHeroItem(gear);
        var station=BlacksmithFunction.Processing;
        bool StartWork()=>blacksmithWorkshop.TryEnqueue(station,gear,inventory,EquipmentProcessingOption.Socket,out _);
        Check(!StartWork() && slot.equippedItem==gear,"invalid job unequipped hero");
        var worker=activeTeam.Characters.Members[0];
        worker.LearnProcessingSkills(7,"craftsmanship");
        playerTeams.TechnologyTree.Maximize(GlobalTechnology.Station(station));
        Check(blacksmithWorkshop.AssignWorker(station,worker,out var reason),reason);
        Check(blacksmithWorkshop.TryEnqueue(station,gear,inventory,EquipmentProcessingOption.Socket,out reason),reason);
        Check(slot.equippedItem==null && !inventory.GetItems().Any(i=>i.equipment==gear),"queue ownership");
        var job=blacksmithWorkshop.GetQueue(station).Single();
        Check(blacksmithWorkshop.TryCancelJob(station,job.id,inventory,out reason),reason);
        Check(inventory.GetItems().Count(i=>i.equipment==gear)==1,"cancel ownership");
        autoSell=true;
        watchedPlans.Add(Sword);
        favoritePlans.Add(Sword);
        using var stream=new MemoryStream();
        Session.Write(new BinaryWriter(stream),this);
        stream.Position=0;
        var copy=gameObject.AddComponent<GamePlaceholder>();
        new Session(new BinaryReader(stream)).Apply(copy);
        Check(copy.autoSell && copy.favoritePlans.Contains(Sword) && copy.watchedPlans.Contains(Sword) &&
              copy.demand.Contains(sword.materialRequirements.First().id),"recipe settings archive");
        UnityEngine.Random.InitState(426);
        foreach(int upgrade in new[]{0,1})
        {
            int[] counts=new int[3];
            for(int i=0;i<10000;i++)
            {
                var output=EquipmentCraftingSystem.CreateOutput(sword,new BlueprintUpgrades(0,upgrade,0),
                    2,0,0,out _,null,out _);
                counts[output.processingPoints]++;
            }
            Debug.Log("RESULT upgrade="+upgrade+" 0/1/2="+string.Join("/",counts));
            Check(upgrade==0 ? Math.Abs(counts[1]-2000)<180 && counts[2]==0 :
                Math.Abs(counts[2]-500)<90 && Math.Abs(counts[0]-6000)<180,"point probabilities");
        }
    }
}
