// 在当前 Unity 验证工程与游戏脚本一同编译，通过 -executeMethod GamePlaceholder.RunOpeningStudy 执行。
// 使用正式交易、委托、锻造、日结和领地逻辑。场景不激活，不写入玩家存档。
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using D=DistrictKind;

public sealed partial class GamePlaceholder
{
    public static void RunOpeningStudy()
    {
        StudyOpening(Path.Combine(Application.dataPath,"../opening-days.csv"));
        StudyOpening(Path.Combine(Application.dataPath,"../opening-cities.csv"),100,0,0);
    }

    public static void RunStarterStudy()
    {
        string dir=Path.GetFullPath(Path.Combine(Application.dataPath,".."));
        StudyOpening(Path.Combine(dir,"tutorial.csv"),8,15,3,true);
        StudyOpening(Path.Combine(dir,"regular.csv"),8,15,1);
        StudyOpening(Path.Combine(dir,"slow.csv"),8,15,0,true,5);
        StudyOpening(Path.Combine(dir,"busy.csv"),8,15,0,true,24);
        StudyOpening(Path.Combine(dir,"garrison.csv"),8,15,0,true,12,true);
        StudyOpening(Path.Combine(dir,"commissions.csv"),8,15,0,true,12,true,true);
        StudyOpening(Path.Combine(dir,"repeat.csv"),4,30,0,true,12,true,true,true);
    }

    // 0 只收获，1 主动采购，2 仅给订单补料，3 加上专精、精密制造和第二柜台。
    public static void StudyOpening(string path,int runs=10,int days=30,int maxPolicy=3,bool tutorial=false, int dailyLimit=12, bool garrison=false, bool commissions=false, bool repeatHarvest=false)
    {
        var keys=new[]{"Craft.World.TerrainVersion","Craft.World.Settlements","Craft.World.Size","Craft.World.Seed"};
        var old=keys.Select(k=>PlayerPrefs.GetInt(k,int.MinValue)).ToArray();
        var state=UnityEngine.Random.state;
        try
        {
            using var output=new StreamWriter(path);
            output.AutoFlush=true;
            output.WriteLine(days==0 ?
                "seed,plots,stock,resources,free,patrols,elite,beasts,camps,eliteCamp,dungeon,visit,opening,order,season,begins,npc" :
                "seed,trade,day,plots,stock,harvest,buys,queued,crafted,orders,orderGold,sales,gold,xp,level,resource,patrol,elitePatrol,beast,camp,eliteCamp,dungeon,visit,customer,starterOrder,tech,counter,spec,firstEvent,visits,freeNodes,startValue,resale,rankOne,capacity,points,recruits,wages,guildGold,lordGold");
            for(int i=0;i<runs;i++) for(int trade=0;trade<=maxPolicy;trade++)
            {
                int seed=317021+i*7919;
                UnityEngine.Random.InitState(seed);
                int[] data={WorldGenerationSettings.CurrentTerrainVersion,20,1,seed};
                for(int j=0;j<data.Length;j++) PlayerPrefs.SetInt(keys[j],data[j]);
                var go=new GameObject("Opening economy simulation");
                go.SetActive(false);
                try
                {
                    var g=go.AddComponent<GamePlaceholder>();
                    g.savedBlueprintProgress="";
                    g.CreateWorld(lesson:tutorial);
                    g.visitors.arrivalSeed=0; // 可复现实验，访客仍随地图种子变动。
                    if(g.StarterScenario!=tutorial) throw new Exception("Wrong scenario");
                    if(days==0) g.StudyCity(output);
                    else g.StudyDays(output,days,trade,dailyLimit,garrison,commissions,repeatHarvest);
                }
                finally { DestroyImmediate(go); }
                Debug.Log("STUDY "+seed+" trade="+trade);
            }
        }
        finally
        {
            UnityEngine.Random.state=state;
            for(int i=0;i<keys.Length;i++) if(old[i]==int.MinValue) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetInt(keys[i],old[i]);
        }
    }

    private void StudyCity(TextWriter output)
    {
        var home=districtEvents.At(playerTeams.BaseCity);
        int Count(D kind,bool elite=false)=>home.entries.Count(e=>e.kind==kind && e.elite==elite);
        RingVisitorBell();
        var v=visitors.slots[0];
        output.WriteLine(string.Join(",",settings.seed,industries.Count,industries.Sum(a=>a.stock.Sum(s=>s.quantity)),
            home.Count(D.Resource),home.entries.Count(e=>e.Node!=null && !e.guarded),
            Count(D.Patrol),Count(D.Patrol,true),Count(D.Beast),Count(D.Camp),Count(D.Camp,true),Count(D.Dungeon),
            home.entries.Single(e=>e.kind==D.Visit).Visit.site.kind,v?.type,v?.lines.Sum(l=>l.amount),
            activities.next,activities.nextDay+1,home.orders.FirstOrDefault()?.goal.kind));
    }

    private void StudyDays(TextWriter output,int days,int trade,int dailyLimit,bool garrison,bool commissions,bool repeatHarvest)
    {
        var home=cityInterfaceLocation=playerTeams.BaseCity;
        var shop=blacksmithWorkshop;
        var recipes=EquipmentRegistry.Definitions.Where(d=>d.rank==1 && shop.BlueprintProficiency.IsUnlocked(d.id)
            && BlacksmithFunctionRules.CanCraftBlueprint(BlacksmithFunction.Forging,d)
            && BlacksmithWorkshopSystem.WorkerMeetsRequirements(BlueprintSkills(d),d)).ToArray();
        if(!DistrictMode || recipes.Length==0 || MarketBag!=inventory) throw new Exception("Bad starting city");
        if(StarterScenario ? industries.Count!=0 || estate.Count!=0 || world.locations.Any(PlayerHolding) : industries.Count==0)
            throw new Exception("Unexpected opening estate for this scenario");
        int totalValue()=>inventory.GetItems().Where(x=>x.item!=null && InventorySystem.IsMaterial(x.item.type)).Sum(CalculateSellPrice);
        int stockOne()=>inventory.GetItems().Where(x=>x.item?.rank==1 && CitySupply.Basic(x.item.type)).Sum(x=>x.quantity);
        // 走常规生产、采集委托流程。长线样本在每次结算后继续寻找无守卫的采集目标。
        var smiths=guilds.offices.First(g=>g.kind==Guild.Forge);
        var trial=smiths.board.FirstOrDefault(t=>t.goal==GuildGoal.Forged);
        MissionInstance harvestOrder=null;
        if(commissions)
        {
            if(trial==null) throw new Exception("Missing opening forge task");
            guilds.Accept(smiths,trial,inventory);
            if(!trial.accepted) throw new Exception("Failed to accept forge task");
        }
        int initialValue=totalValue();
        if(StarterScenario)
        {
            var definitions=ItemRegistry.Definitions.Where(d=>InventorySystem.IsMaterial(d.type)).ToArray();
            if(!definitions.Any(d=>d.rank==1) || definitions.Any(d=>
                inventory.GetQuantity(d.id)!=(d.rank==1?100:0) ||
                inventory.GetQuantity(d.id)!=inventory.GetQuantity(d.id,ItemQuality.Normal)))
                throw new Exception("Expected 100 normal items per rank-one material");
        }
        if(trade==0 && StarterScenario)
        {
            // 此处只记录开局材料的报价，不计入经营收入。
            var materials=inventory.GetItems().Where(x=>x.item!=null && InventorySystem.IsMaterial(x.item.type)).ToArray();
            Debug.Log($"STARTER {settings.seed} stacks={materials.Length}, value={initialValue}, " +
                $"rank1={stockOne()}, rank1value={materials.Where(x=>x.item.rank==1).Sum(CalculateSellPrice)}");
        }
        for(int turn=1;turn<=days;turn++)
        {
            if(Today!=turn) throw new Exception("Turn mismatch");
            RingVisitorBell();
            int harvest=HarvestIndustries();
            reportOpen=false;
            RefreshCityMarket(home);
            var board=districtEvents.At(home);
            int Count(D kind,bool elite=false)=>board.entries.Count(e=>e.kind==kind && e.elite==elite);
            var guest=visitors.slots[0];
            var wants=visitors.slots.Where(v=>v!=null).SelectMany(v=>v.lines).ToList();
            int basic=guest!=null && guest.lines.Count>0 && guest.lines.All(l=>recipes.Any(d=>d.id==l.id) && l.finish==FinishRequest.Plain)?1:0;
            int start=gold,n=0;
            var previous=visitors.slots.ToArray();
            int visitCount=Count(D.Visit);
            int freeNodes=board.entries.Count(e=>e.Node!=null && !e.guarded);
            string presence=string.Join(",",Count(D.Resource),Count(D.Patrol),Count(D.Patrol,true),Count(D.Beast),Count(D.Camp),Count(D.Camp,true),Count(D.Dungeon),
                board.entries.FirstOrDefault(e=>e.kind==D.Visit)?.Visit?.site.kind,guest?.type,basic);
            int Needed(VisitorLine l)=>l.Left-inventory.GetItems().Where(x=>l.Matches(x,EquipmentQuality.Holy,true)).Sum(x=>x.quantity);
            int deficitFor(EquipmentDefinition d)=>wants.Where(l=>l.id==d.id).Sum(l=>Math.Max(0,Needed(l)));
            var targets=recipes.ToDictionary(d=>d.id,deficitFor);
            int Have(string id)=>inventory.GetConsumableQuantity(id,ItemQualityRules.AllMask);
            var queued=new List<string>();
            bool invest=trade==3;
            int spent=0;
            if(invest)
            {
                var tech=playerTeams.TechnologyTree;
                int fee=tech.ResearchCost(Technology.Counter);
                if(inventory.Counter.OpenSlots==1 && fee>0 && gold>=fee+2500 && tech.Research(Technology.Counter,ref gold)) spent=fee;
                foreach(var id in wants.Select(l=>l.Gear).Where(d=>d!=null).Concat(recipes.OrderByDescending(d=>shop.BlueprintProficiency.GetMasteryPoints(d.id)))
                    .Select(d=>EquipmentSpecializationRules.SkillIdForCategory(d.category)).Where(id=>!string.IsNullOrEmpty(id)).Distinct())
                    while(ArtisanGrowth.Train(shop.Artisan,id)) { }
            }
            while(n<dailyLimit)
            {
                var options=recipes.OrderByDescending(d=>targets[d.id]>queued.Count(id=>id==d.id))
                    .ThenByDescending(d=>BlacksmithWorkshopSystem.GetMaterialCraftableCount(d,inventory))
                    .ThenBy(d=>d.materialRequirements.Sum(m=>m.amount));
                bool ok=false;
                foreach(var d in options)
                {
                    bool wanted=targets[d.id]>queued.Count(id=>id==d.id);
                    bool precise=invest && wanted;
                    if(trade==1 || trade>=2 && wanted)
                    {
                        var cart=new List<MarketGood>();
                        foreach(var m in d.materialRequirements)
                        {
                            int deficit=(precise?Mathf.CeilToInt(m.amount*1.5f):m.amount)-Have(m.id);
                            if(deficit<=0) continue;
                            foreach(var lot in home.marketGoods.Where(x=>x.IsBasicMaterial && x.definitionId==m.id)
                                .OrderBy(x=>MarketPrice(x)/(float)Math.Max(1,x.quantity)))
                            {
                                cart.Add(lot);
                                if((deficit-=lot.quantity)<=0) break;
                            }
                            if(deficit>0) {cart=null;break;}
                        }
                        if(cart==null || cart.Count>0 && gold-cart.Sum(MarketPrice)<1000) continue;
                        foreach(var lot in cart) BuyMarketGood(lot);
                    }
                    if(invest) shop.SetOptions(d.id,new CraftOptions(precise,0));
                    if(!shop.TryEnqueueBlueprint(BlacksmithFunction.Forging,d,inventory,ItemQualityRules.AllMask,precise,out _)) continue;
                    queued.Add(d.id);
                    n++;ok=true;break;
                }
                if(!ok) break;
            }
            int cost=start-gold-spent;
            foreach(var v in previous)
                if(v?.deal!=null) foreach(var u in v.deal.units.Where(u=>u.Editable && u.kind==DemandKind.采购 && queued.Contains(u.Line.id)))
                    AcceptUnit(v,u);
            int EquipmentCount()=>inventory.GetItems().Count(x=>x.equipment!=null);
            int before=EquipmentCount();
            shop.ExecuteQueue(BlacksmithFunction.Forging,inventory);
            int made=EquipmentCount()-before;
            int orders=0,prior=gold;
            foreach(var v in visitors.slots.ToArray())
            {
                if(v?.deal==null) continue;
                foreach(var u in v.deal.units.Where(u=>!u.closed && u.kind==DemandKind.采购))
                {
                    if(!PreviewVisit(u.order).Ready) continue;
                    SubmitUnit(v,u,EquipmentQuality.Holy,false);
                    if(u.done) orders++;
                }
                if(v.AwaitingRecruitment) ResolveGuest(v,garrison);
            }
            int paid=gold-prior;
            prior=gold;
            var keep=new HashSet<InventoryItem>();
            foreach(var v in visitors.accepted)
                foreach(var line in v.lines)
                    foreach(var item in inventory.GetItems().Where(x=>line.Matches(x,EquipmentQuality.Holy,true)).Take(line.Left)) keep.Add(item);
            foreach(var x in inventory.GetItems().Where(x=>x.equipment!=null && !keep.Contains(x)).ToArray()) SellInventoryItem(x);
            int stock=inventory.GetItems().Where(x=>x.item!=null && CitySupply.Basic(x.item.type)).Sum(x=>x.quantity);
            int sales=gold-prior;
            int recruits=0;
            if(garrison && turn==1)
            {
                int cash=gold;
                var barracks=GetOrCreateCityBuildingSystem(home);
                var units=RecruitmentBuildingRegistry.FindByRace(home.race).Where(d=>d.rank==1 && barracks.IsBuilt(d.id)).ToArray();
                int count=0;
                foreach(var plan in units)
                {
                    while(count<3 && RecruitSoldiers(plan,1).StartsWith("已招募")) count++;
                    if(count==3) break;
                }
                if(count!=3) throw new Exception($"Seed {settings.seed}, recruited {count} of 3, facilities={units.Length}");
                recruits=cash-gold;
            }
            int guildGold=0,lordGold=0;
            if(commissions)
            {
                if(trial!=null && trial.Completed)
                {
                    int cash=gold;
                    SubmitGuildTask(smiths,trial);
                    guildGold=gold-cash;
                    if(guildGold!=trial.RewardGold) throw new Exception("Guild payout mismatch");
                    trial=null;
                }
                if(repeatHarvest && harvestOrder!=null && !missionManager.Accepted.Contains(harvestOrder)) harvestOrder=null;
                if(harvestOrder==null)
                {
                    var offer=missionManager.GetAvailable(home).FirstOrDefault(m=>m.type==MissionType.DistrictHarvest &&
                        CommissionTarget(m) is DistrictIncident node && !node.Combat && board.Plan(node)==null &&
                        BlockResponse(board,node,true)==null);
                    if(offer!=null && AcceptHallMission(offer))
                    {
                        harvestOrder=offer;
                        if(!Respond(board,CommissionTarget(offer),false,false)) throw new Exception("Harvest dispatch failed");
                    }
                }
                if(harvestOrder?.state==MissionState.Accepted && CommissionTarget(harvestOrder) is DistrictIncident mine)
                {
                    if(mine.dispatch?.Left(Today)==0) ExecuteDispatch(board,mine,false);
                    else if(mine.owner==Claim.Player && !mine.Combat && mine.dispatch==null) Respond(board,mine,false,false);
                }
                if(harvestOrder?.state==MissionState.ReadyToTurnIn &&
                    missionManager.TrySettle(harvestOrder,out var reward,out _))
                {
                    int cash=gold;
                    GrantMissionReward(reward,harvestOrder);
                    lordGold=gold-cash;
                    if(lordGold!=DistrictCalendar.LordGold(harvestOrder.type,harvestOrder.rank)) throw new Exception("Lord commission payout mismatch");
                }
            }
            long wages=PlayerUpkeep();
            if(!BeginNextTurn()) throw new Exception("Blocked turn "+turn+" map="+MapOverlayOpen+" tab="+activeBottomTab);
            int xp=shop.Artisan.productionExperience;
            output.WriteLine(string.Join(",",settings.seed,trade,turn,industries.Count,stock,harvest,cost,n,made,orders,paid,sales,gold,xp,ArtisanGrowth.Level(xp),presence,spent,inventory.Counter.OpenSlots,
                shop.Artisan.skills.Where(s=>s!=null && ProductionSkillTreeRegistry.FindNode(s.id)?.branchId=="equipment_specialization").Sum(s=>s.level),
                activities.next,visitCount,freeNodes,initialValue,totalValue(),stockOne(),shop.DailyCapacity(BlacksmithFunction.Forging),ArtisanGrowth.Points(shop.Artisan),recruits,wages,guildGold,lordGold));
        }
    }
}
