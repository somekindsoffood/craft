// 放入独立 Unity 测试工程的 Assets，-executeMethod StandingChecks.Run。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

public static class StandingChecks
{
    public static void Run()
    {
        int checks = 0;
        void Check(bool ok, string what)
        {
            if (!ok) throw new Exception(what);
            checks++;
        }
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var root = new GameObject("Standing checks");
        root.SetActive(false);
        var game = root.AddComponent<GamePlaceholder>();
        void Set(string name, object value) => typeof(GamePlaceholder).GetField(name, flags).SetValue(game,value);
        T Get<T>(string name) => (T)typeof(GamePlaceholder).GetField(name, flags).GetValue(game);
        object Call(string name, params object[] args) => typeof(GamePlaceholder).GetMethod(name,flags).Invoke(game,args);
        WorldLocation City(int x) => new() { name = $"城{x}", type = WorldLocationType.City,tile = new Vector2Int(x,6) };
        var home=City(4);
        var town=City(15);
        var other=City(26);
        var world = new GeneratedWorld { width=40,height=32,texture=new Texture2D(1800,1152),
            terrain=Enumerable.Repeat(TerrainType.Plains,1280).ToArray(),
            regionOwner=Enumerable.Repeat(1,1280).ToArray(),
            locations=new(){ home,town,other },regionCities=new(){ home,town,other } };
        Set("world",world);
        Set("settings",new WorldGenerationSettings {fogOfWar=true});
        FactionRegistry.SetupWorldFactions(world,new System.Random(502));
        var f=FactionRegistry.Find(town.ownerFactionId);
        other.ownerFactionId=f.id;
        var teams=new PlayerTeamSystem(home.tile,Vector2.zero,new CharacterPartySystem(),new PartySystem());
        teams.SetBaseCity(home,Vector2.zero);
        Set("playerTeams",teams);
        Set("activeTeam",teams.FirstTeam);
        var warehouse=new InventorySystem(1,false);
        warehouse.SetWarehouse();
        Set("inventory",warehouse);
        Set("cityInterfaceLocation",other);
        Call("InitializeExploration");
        var map=Get<MapExploration>("exploration");
        void See() => Call("UpdateExploration");
        void Radius(Vector2Int center,int range)
        {
            foreach (int sign in new[]{-1,1})
            {
                Check(map.VisibleAt(center+sign*range*Vector2Int.up),$"missing {center} r{range}");
                Check(!map.VisibleAt(center+sign*(range+1)*Vector2Int.up),$"extra {center} r{range}");
            }
        }
        See();
        Radius(home.tile,3);
        Check(!map.KnownAt(town.tile),"hidden at start");
        var camp=new CampInstance();
        var beast=new MapWarband(null,FactionRegistry.Wild,town.tile,"野兽");
        Check(GamePlaceholder.WildReputation(beast,null,null)==3 && GamePlaceholder.WildReputation(beast,camp,null)==2,"wild points");
        camp.isElite=true;
        Check(GamePlaceholder.WildReputation(beast,camp,null)==5,"elite");
        Check(GamePlaceholder.WildReputation(beast,camp,new[]{new MissionInstance{targetCamp=camp}})==0 &&
            GamePlaceholder.WildReputation(beast,null,new[]{new MissionInstance{targetWarband=beast}})==0,"no duplicate");
        Check(!TradeConvoy.Eligible(town,home) && !TradeConvoy.Eligible(home,home),"stranger");
        f.GainReputation(49);
        Check(f.PlayerStanding==Standing.Stranger,"49");
        int gold=Get<int>("gold");
        Call("GrantMissionReward",new MissionReward{gold=50,reputation=1},new MissionInstance{publisher=other,rank=1});
        Check(Get<int>("gold")==gold+50 && f.PlayerReputation==50 && TradeConvoy.Eligible(town,home),"shared no multiplier");
        var farm=new CityBuilding {kind=CityBuildingKind.Farm,x=15,y=15,city=town};
        var barracks=new CityBuilding {kind=CityBuildingKind.Barracks,x=26,y=15,city=town};
        foreach(var b in new[]{farm,barracks})
        {
            b.marker=new WorldLocation{type=WorldLocationType.CityBuilding,tile=b.Tile,building=b};
            town.buildings.Add(b);
            world.locations.Add(b.marker);
        }
        var mine=new WorldLocation{type=WorldLocationType.Gathering,tile=new Vector2Int(35,16),
            gathering=new GatheringLocationState{occupied=true}};
        world.locations.Add(mine);
        var miner=new MapWarband("miner",f,mine.tile,"矿队"){isPatrolSquad=true};
        Get<Dictionary<WorldLocation,MapWarband>>("patrolGatherers")[mine]=miner;
        var army=new MapWarband("army",f,new Vector2Int(20,24),"野战队"){isFieldArmy=true};
        var forces=Get<List<MapWarband>>("mapWarbands");
        forces.Add(army);
        forces.Add(miner);
        See();
        Radius(town.tile,3);
        Radius(other.tile,3);
        Check(!map.VisibleAt(farm.Tile) && !map.VisibleAt(mine.tile),"friendly city only");
        f.GainReputation(150);
        See();
        Radius(farm.Tile,1);
        Radius(barracks.Tile,2);
        Radius(mine.tile,0);
        Check(!map.KnownAt(army.tile),"trusted no army");
        f.GainReputation(300);
        See();
        Radius(army.tile,2);
        Radius(miner.tile,2);
        var old=army.tile;
        army.tile=new Vector2Int(8,24);
        See();
        Check(map.KnownAt(old) && !map.VisibleAt(old),"moved army");
        Check(f.GainReputation(1000)==500 && f.PlayerReputation==1000,"cap");
        var iron=new MarketGood{definitionId="iron_ore_001",quality=(int)ItemQuality.Pure,quantity=8,price=137};
        var gear=EquipmentRegistry.Find("iron_sword_001").CreateInstance();
        gear.SetQuality(EquipmentQuality.Epic);
        var sword=new MarketGood{definitionId=gear.definitionId,isEquipment=true,soldEquipment=gear,quantity=1,price=246};
        town.marketGoods.AddRange(new[]{iron,sword});
        var cart=new Dictionary<MarketGood,(int,int)>{{iron,(137,8)},{sword,(246,1)}};
        List<Vector2Int> Path(Vector2Int a,Vector2Int b) => (List<Vector2Int>)Call("FindPath",a,b);
        var convoys=Get<List<TradeConvoy>>("convoys");
        bool Order(float day) => TradeConvoy.Dispatch(town,home,day,cart,ref gold,Path,convoys,out _);
        // 旧货架混有图纸或失效材料时，整单拒绝，现有货物和已付款车队不受影响。
        gold=500;
        foreach (string id in new[] { EquipmentBlueprintItemRules.GetItemId(gear.definitionId),
            GemBlueprintItemRules.GetItemId(GemRegistry.Definitions[0].id),
            ItemRegistry.GetMaterialId("青铜矿"), "removed_material" })
        {
            var stale = new MarketGood { definitionId=id, price=1, quantity=1 };
            town.marketGoods.Add(stale);
            cart.Add(stale,(1,1));
            Check(stale.Purchase()==null && !Order(0), "unavailable product "+id);
            Check(gold==500 && convoys.Count==0 && town.nextRemoteOrder==0, "rejected before charge");
            CitySupply.CleanStock(town);
            Check(town.marketGoods.SequenceEqual(new[]{iron,sword}), "clean old shelves");
            cart.Remove(stale);
        }
        var oldStock = new List<MarketGood>
        {
            new() { definitionId=ItemRegistry.GetMaterialId("青铜矿"), quantity=4, quality=(int)ItemQuality.Fine },
            new() { definitionId=EquipmentBlueprintItemRules.GetItemId(gear.definitionId), quantity=1 },
            new() { definitionId="doc_bow_hunter", isEquipment=true, quantity=1 },
            new() { definitionId="unknown_supply", quantity=2 }
        };
        var save = new PlayerTeamSystem.Snapshot
        {
            cities=new List<CityDevelopmentSave>{ new() { regularStock=oldStock } }
        };
        var restored=City(20);
        restored.marketGoods=PlayerTeamSystem.Snapshot.Deserialize(save.Serialize()).cities[0].regularStock;
        CitySupply.CleanStock(restored);
        Check(restored.marketGoods.Count==2 && restored.marketGoods[0].displayName=="铁矿" &&
            restored.marketGoods[0].quantity==4 && restored.marketGoods[0].quality==(int)ItemQuality.Fine &&
            restored.marketGoods[1].Purchase()?.equipment!=null, "migrate known IDs and remove obsolete offers");
        for (int level=1; level<=7; level++)
        {
            var market=City(level+20);
            market.prosperity=level*1000;
            Call("RefreshCityMarket",market);
            Check(market.marketGoods.Any(g=>g.IsBasicMaterial) &&
                market.marketGoods.All(g=>g.Tradable && BlueprintOffer.Find(g.definitionId)==null), "city stock "+level);
        }
        gold=382;
        Check(!Order(0),"short funds");
        gold=500;
        iron.price++;
        Check(!Order(0),"stale");
        iron.price--;
        Check(!TradeConvoy.Dispatch(town,home,0,cart,ref gold,(a,b)=>null,convoys,out _),"blocked");
        Check(gold==500 && town.marketGoods.Count==2 && town.nextRemoteOrder==0 && convoys.Count==0,"no partial purchase");
        Check(Order(1.25f) && gold==117 && town.marketGoods.Count==0 && convoys.Count==1,"charged once");
        Check(town.nextRemoteOrder==6.25f && other.nextRemoteOrder==0,"per city cooldown");
        var lot=new MarketGood{definitionId=iron.definitionId,quantity=1,price=1};
        cart.Clear(); cart.Add(lot,(1,1));town.marketGoods.Add(lot);
        Check(!Order(6.24f),"cooldown");
        Check(Order(6.25f),"cooldown expires");
        convoys.RemoveAt(1);
        Call("TickConvoys",6f);
        Check(convoys[0].elapsed==1f && convoys[0].next==1 && warehouse.GetItems().Count==0,"moving");
        var saved=teams.Capture(1,gold);
        saved.npcWorld=(NpcWorldSave)Call("CaptureNpcWorld");
        var copy=PlayerTeamSystem.Snapshot.Deserialize(saved.Serialize()).npcWorld;
        Check(copy.realms.Any(r=>r.id==f.id && r.reputation==1000) && copy.intel.Any(x=>x.tile==farm.Tile),"saved intel");
        convoys.Clear(); convoys.AddRange(copy.shipments);
        Check(convoys[0].next==1 && convoys[0].elapsed==1 && convoys[0].cargo.Count==2,"restored");
        town.ownerFactionId=home.ownerFactionId;
        See();
        Check(!TradeConvoy.Eligible(town,home) && !map.VisibleAt(farm.Tile) && map.KnownAt(farm.Tile),"new owner");
        Check(Get<Dictionary<Vector2Int,MapIntel>>("lastSeen")[farm.Tile].owner==f.id,"old intel");
        teams.SetBaseCity(other,Vector2.zero);
        Call("TickConvoys",1f);
        Check(convoys[0].destination==other.tile && convoys[0].elapsed==1f,"rerouted");
        See();
        Radius(convoys[0].tile,1);
        Call("TickConvoys",5000f);
        Call("TickConvoys",5000f);
        var goods=warehouse.GetItems();
        Check(convoys.Count==0 && goods.Count==2 && goods.Any(i=>i.item?.quality==ItemQuality.Pure && i.quantity==8)
            && goods.Any(i=>i.equipment?.instanceId==gear.instanceId && i.equipment.quality==EquipmentQuality.Epic),"exact delivery");
        // 训练场按实际招走人数记账，切换领主时继续沿用本城本周的记录。
        other.race=town.race=SettlementRace.Human;
        var training=(RecruitmentBuildingSystem)Call("GetOrCreateCityBuildingSystem",other);
        var militia=RecruitmentBuildingRegistry.Definitions.Single(b=>b.unitId=="human_militia");
        var soldier=UnitRegistry.CreateInstance(militia.unitId);
        training.ForceBuild(militia.id);
        foreach (var definition in RecruitmentBuildingRegistry.Definitions)
        {
            var template=UnitRegistry.CreateInstance(definition.unitId);
            int full=template.maxFormationCount;
            foreach (Standing level in Enum.GetValues(typeof(Standing)))
                Check(training.PlayerQuota(template,level,50,0).remaining==Math.Ceiling(full*((int)level+1)/4d),
                    $"quota {template.id} {level}");
        }
        string Hire(int count) => (string)Call("RecruitSoldiers",militia,count);
        int Available() => training.PlayerQuota(soldier,FactionRegistry.Find(other.ownerFactionId).PlayerStanding,other.militaryTradition,0).remaining;
        other.ownerFactionId=home.ownerFactionId;
        Set("gold",0);
        Check(Hire(1)=="金币不足。" && Available()==8,"failed payment preserves quota");
        Set("gold",32*soldier.RecruitmentCost);
        Check(Hire(5).StartsWith("已招募") && Available()==3 && teams.Base.Units.Members.Last().formationCount==5,"partial hire");
        Check(!Hire(4).StartsWith("已招募") && Get<int>("gold")==27*soldier.RecruitmentCost && Available()==3,"no overdraw");
        Check(Hire(3).StartsWith("已招募") && Available()==0 && !Hire(1).StartsWith("已招募"),"repeat hire");
        Check(((RecruitmentBuildingSystem)Call("GetOrCreateCityBuildingSystem",town))
            .PlayerQuota(soldier,Standing.Stranger,50,0).remaining==8,"same faction independent cities");
        var second=UnitRegistry.CreateInstance("archer_001");
        Check(training.PlayerQuota(second,Standing.Respected,50,0).remaining==second.maxFormationCount,"per type");
        var lord=FactionRegistry.Find(other.ownerFactionId);
        lord.GainReputation(50);
        Check(Available()==8 && Hire(8).StartsWith("已招募"),"standing unlocks difference");
        other.ownerFactionId=f.id;
        Check(Available()==16 && Hire(16).StartsWith("已招募") && Get<int>("gold")==0,"new owner and unchanged price");
        Check(training.PlayerQuota(soldier,Standing.Respected,50,1).remaining==32 &&
            training.PlayerQuota(soldier,Standing.Respected,50,6).remaining==192 &&
            training.PlayerQuota(soldier,Standing.Respected,50,7).remaining==224,"daily stock accumulates");
        Set("previousBuildingDays",7f);
        Set("gold",soldier.RecruitmentCost);
        Check(Hire(1).StartsWith("已招募") && training.PlayerQuota(soldier,Standing.Respected,50,7).remaining==223 &&
            training.PlayerQuota(soldier,Standing.Respected,50,8).remaining==224,"one day tops up to cap");
        Check(training.PlayerQuota(soldier,Standing.Stranger,20,14).limit==49 &&
            training.PlayerQuota(soldier,Standing.Respected,20,14).limit==196,"daily rate rounds up before cap");
        Set("previousBuildingDays",14f);
        other.militaryTradition=100;
        Set("gold",40*soldier.RecruitmentCost);
        Check(training.PlayerQuota(soldier,Standing.Respected,100,14).remaining==280 &&
            !Hire(33).StartsWith("已招募") && Hire(32).StartsWith("已招募") && Hire(8).StartsWith("已招募") &&
            training.PlayerQuota(soldier,Standing.Respected,100,14).remaining==240 && Get<int>("gold")==0,
            "daily reserve spans formations without exceeding single formation limit");
        f.defeated=true;
        See();
        Check(!map.VisibleAt(army.tile) && map.KnownAt(army.tile),"defeat retracts");
        Debug.Log($"STANDING PASS {checks}");
    }
}
