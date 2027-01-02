#if UNITY_EDITOR
// 临时放入当前工程的 Assets/Scripts 与 GamePlaceholder 一起编译，测试结束移除。
// 仅在编辑器预览场景中运行。所有实验从种子对应的同一份新手教程快照出发。
using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using D=DistrictKind;
using Q=EquipmentQuality;
using F=BlacksmithFunction;
using Rng=System.Random;

public sealed partial class GamePlaceholder
{
    private sealed class StarterRun
    {
        internal readonly GamePlaceholder g;
        readonly int seed,route;
        readonly Rng chest;
        readonly StudyFiles output;
        float capacity;
        int day,opening,earned,spent,orders,arrivals,purchases,battles,wins,camps,dungeon,floors,mines,issued,ordersAvailable,heroVisits;
        int[] grades=new int[9],ranks=new int[8];
        string Key => seed+","+route+","+day;
        BlacksmithWorkshopSystem smith=>g.blacksmithWorkshop;
        InventorySystem bag=>g.inventory;
        WorldLocation town=>g.playerTeams.BaseCity;
        CityAgenda board=>g.districtEvents.At(town);
        PlayerTeam team=>g.playerTeams.Base;
        IEnumerable<GameCharacter> Heroes=>team.Characters.Members.Where(h=>h.Role==CharacterRole.Hero);
        IEnumerable<Visitor> Guests=>g.visitors.slots.Concat(g.visitors.accepted).Where(v=>v?.deal!=null).Distinct();
        IEnumerable<(Visitor v,VisitUnit u)> Lines=>Guests.SelectMany(v=>v.deal.units.Where(u=>u.Open && u.offers==null).Select(u=>(v,u)));
        bool Manage=>route>=4;
        bool Careful=>route>=6;
        int Reserve=>Careful?1600:route==0?2000:route==2?1100:900;
        int lastCamp,lastDepth;
        int forgeOpportunities,magicOpportunities,gemOpportunities;
        public StarterRun(GamePlaceholder world,StudyFiles files,int seed,int route)
        {
            g=world;this.seed=seed;this.route=route;output=files;chest=new Rng(seed^19265);
            g.cityInterfaceLocation=town;
            g.readyToSave=false;
            g.skipExitSave=false;
            g.activeBottomTab=-1;
            Require(g.StarterScenario && g.DistrictMode && g.estate.Count==0 && g.industries.Count==0 &&
                !g.world.locations.Any(PlayerHolding) && g.gold==5000 && g.Today==1 && g.MarketBag==bag,"教程开局/读档");
            Require(ItemRegistry.Definitions.Where(d=>InventorySystem.IsMaterial(d.type)).All(d=>
                bag.GetQuantity(d.id)==(d.rank==1?100:0) && bag.GetQuantity(d.id)==bag.GetQuantity(d.id,ItemQuality.Normal)),"初始材料");
            smith.JobStored+=j=>{
                if(!j.IsBlueprintJob || j.equipment==null)return;
                var e=j.equipment;
                grades[(int)e.quality]+=j.OutputCount;ranks[e.rank]+=j.OutputCount;
                Flow("制造完成","锻造成品",e.displayName,e.rank,EquipmentQualityRules.Label(e.quality),j.OutputCount);
            };
            Money("开局资金",g.gold);
            Audit("开局物资");
            Record();
        }
        void Require(bool ok,string reason)
        {
            if(!ok)throw new Exception($"StarterStudy {Key} {reason}");
        }
        static string Txt(string a)=>(a??"").Replace(',','，').Replace('\n',' ').Replace('\r',' ');
        void Flow(string action,string type,string name,int tier,string quality,long change)
        {
            if(change!=0)output.flows.WriteLine($"{Key},{Txt(action)},{type},{Txt(name)},{tier},{Txt(quality)},{change}");
        }
        void Money(string action,long delta)
        {
            if(delta>0)earned+=(int)delta;else spent-=(int)delta;
            Flow(action,"金币","金币",0,"",delta);
        }
        int purse;
        readonly Dictionary<(string type,string name,int rank,string quality),int> held=new();
        readonly HashSet<string> known=new();
        int plans;
        void Audit(string action,bool settlement=false)
        {
            long movement=g.gold-purse;
            if(settlement)
            {
                var bill=g.ledger.previous;
                void Deduct(string name,long amount){Money(name,-amount);movement+=amount;}
                Deduct("店租炉火",bill.rent);
                Deduct("柜台维护",bill.counters);
                Deduct("营业税",bill.tax);
                Deduct("军队与工具维护",bill.maintenance);
                Deduct("公告",bill.notices);
                Money("回合结算其他收支",movement);
            }
            else if(day>0) Money(action,movement);
            purse=g.gold;
            var current=new Dictionary<(string type,string name,int rank,string quality),int>();
            foreach(var x in bag.GetItems().Concat(bag.Pending))
            {
                var i=x.item;var e=x.equipment;
                string id=i?.definitionId;
                string kind=e!=null?"装备":i==null?"其他":TreasureChest.IsChest(id)?"宝箱":
                    CraftRelic.Find(id)!=null?"圣遗物":i.type switch {
                        ItemType.ProcessingSupply=>"加工品", ItemType.RawGem=>"原石",ItemType.Gem=>"宝石",
                        ItemType.ManaShard=>"魔力残片",ItemType.Rune=>"散装符文",ItemType.Decoration=>"装饰品",
                        ItemType.Design=>"设计图",_=>InventorySystem.IsMaterial(i.type)?"材料":"其他"};
                var key=(kind,e?.displayName??i?.displayName??x.displayName,e?.rank??i?.rank??0,
                    e!=null?EquipmentQualityRules.Label(e.quality):i?.QualityLabel??"");
                current.TryGetValue(key,out int n);current[key]=n+x.quantity;
            }
            foreach(var kv in current)
            {
                held.TryGetValue(kv.Key,out int was);
                var k=kv.Key;
                Flow(action,k.type,k.name,k.rank,k.quality,kv.Value-was);
                held.Remove(k);
            }
            foreach(var kv in held)Flow(action,kv.Key.type,kv.Key.name,kv.Key.rank,kv.Key.quality,-kv.Value);
            held.Clear();
            foreach(var kv in current)held.Add(kv.Key,kv.Value);
            void Learn(string id,string name,int tier,bool gem)
            {
                if(!known.Contains(id) && bag.Blueprints.HasBlueprint(id))
                {
                    known.Add(id);if(!gem)plans++;
                    Flow(action,gem?"宝石图纸":"装备图纸",name,tier,"掌握",1);
                }
            }
            foreach(var d in EquipmentRegistry.Definitions)Learn(d.id,d.displayName,d.rank,false);
            foreach(var d in GemRegistry.Definitions)Learn(d.id,d.displayName,d.rank,true);
        }
        int Held(string type)=>held.Where(p=>p.Key.type==type).Sum(p=>p.Value);
        int Made=>ranks.Sum();
        void Record()
        {
            Require(opening+earned-spent==g.gold,"金币不守恒");
            Require(Held("散装符文")==0,"出现散装符文");
            foreach(var h in Heroes)
                output.heroes.WriteLine($"{Key},{Txt(h.displayName)},{h.professionId},{h.rank},{h.level},{h.experience},{h.health},{h.maxHealth},{h.CombatPower},{(g.AssignedHero(h)?1:0)},{h.equipmentSlots.Count(s=>s.ActiveItem!=null)},{Txt(string.Join("·",h.equipmentSlots.Where(s=>s.ActiveItem!=null).Select(s=>s.ActiveItem.displayName)))}");
            var troops=team.Units.Members;
            output.turns.WriteLine(string.Join(",",Key,opening,earned,spent,g.gold,Held("材料"),Held("加工品"),Held("原石"),Held("宝石"),
                Held("魔力残片"),Held("宝箱"),Held("圣遗物"),plans,known.Count-plans,smith.ForgeLevel,smith.Artisan.productionExperience,
                Heroes.Count(),Heroes.Sum(h=>h.CombatPower),troops.Sum(t=>t.formationCount),GameUnit.EstimateGroupPower(troops),
                battles,wins,camps,floors,dungeon,mines,arrivals,heroVisits,ordersAvailable,orders,purchases,g.industries.Count,
                bag.Counter.OpenSlots,bag.Pending.Count,issued,Made,string.Join(",",ranks.Skip(1)),string.Join(",",grades),
                board.entries.Count(e=>!e.done && e.kind==D.Camp),board.entries.Count(e=>!e.done && e.kind==D.Dungeon),
                smith.AvailableCapacity(F.Forging),smith.GetQueue(F.Forging).Count,
                bag.GetItems().Where(e=>e.item!=null && InventorySystem.IsMaterial(e.item.type)).Sum(e=>e.quantity),
                bag.Pending.Where(e=>e.item!=null && InventorySystem.IsMaterial(e.item.type)).Sum(e=>e.quantity),
                bag.Used,bag.Capacity,capacity,Heroes.Select(h=>h.level).DefaultIfEmpty().Max(),Heroes.Select(h=>h.CombatPower).DefaultIfEmpty().Max(),forgeOpportunities,magicOpportunities,gemOpportunities,
                g.visitors.board.precision,g.visitors.board.volume,g.visitors.board.finishing));
        }

        void Rewards()
        {
            foreach(var c in g.progression.choices.ToArray())
            {
                var id=c.plan?c.options.OrderByDescending(x=>Lines.Any(l=>l.u.Line?.id==x)).ThenBy(x=>EquipmentRegistry.Find(x)?.materialRequirements.Count??99).FirstOrDefault()
                    :c.options.OrderByDescending(x=>ForgePart.Get(Enum.Parse<ForgeId>(x))?.Station==F.Forging).FirstOrDefault();
                if(id!=null || c.plan){g.ClaimChoice(c,id);Audit("成长奖励·"+c.label);}
            }
            foreach(var loot in bag.GetItems().Where(x=>TreasureChest.IsChest(x.item?.definitionId)).ToArray())
            {
                if(TreasureChest.Open(bag,loot,chest,out _))Audit("开箱·"+loot.displayName);
            }
            foreach(var h in Guests.Where(v=>v.AwaitingRecruitment).ToArray())
            {
                g.ResolveGuest(h,Heroes.Count()<3);Audit("英雄加入");
            }
        }

        void Guild()
        {
            foreach(var office in g.guilds.offices)
            foreach(var order in office.board.Where(o=>o.accepted && o.Completed).ToArray())
            {
                g.SubmitGuildTask(office,order); Audit("行会委托·"+order.title);
            }
            var tasks=g.guilds.offices.SelectMany(office=>office.board.Where(o=>!o.accepted).Select(o=>(office,o)))
                .Where(p=>p.o.goal is GuildGoal.Forged or GuildGoal.Excellent or GuildGoal.Crafts or GuildGoal.Repeat or GuildGoal.Variety or GuildGoal.MineSites or GuildGoal.Opened or GuildGoal.Minerals)
                .OrderBy(p=>p.o.goal switch {GuildGoal.Forged=>0,GuildGoal.Crafts=>1,GuildGoal.Variety=>2,GuildGoal.MineSites=>3,_=>4});
            foreach(var p in tasks.ToArray())
            {
                g.guilds.Accept(p.office,p.o,bag);
                if(p.o.accepted){Audit("接行会委托·"+p.o.title);break;}
            }
        }
        void TrimStock()
        {
            // 交易区按整堆出售。仅卖出同品质待领中至少能补回 80 份的满堆，随后正常领取。
            if(!Manage)return;
            for(int pass=0;pass<3;pass++)
            {
                var rows=bag.GetItems().Where(e=>e.item!=null && InventorySystem.IsMaterial(e.item.type)
                    && e.quantity>=bag.StackLimit && bag.Pending.Where(p=>p.item?.definitionId==e.item.definitionId &&
                        p.item.quality==e.item.quality).Sum(p=>p.quantity)>=80).ToArray();
                if(rows.Length==0)break;
                foreach(var e in rows)g.SellInventoryItem(e);
                bag.CollectPending();Audit("交易区售积压材料");
            }
        }
        void StudySkill(string id)
        {
            if(string.IsNullOrEmpty(id) || smith.Artisan.GetSkillLevel(id,SkillType.Production)>0)return;
            var node=ProductionSkillTreeRegistry.FindNode(id);
            if(node==null)return;
            if(node.prerequisiteId!=null)StudySkill(node.prerequisiteId);
            ArtisanGrowth.Train(smith.Artisan,id);
        }
        void Supply()
        {
            // 每次只购买配方的缺口，使用交易区的分批计价与扣款。
            g.RefreshCityMarket(town);
            if((route==3 || route==8) && g.industries.Count==0)
            {
                var choice=(from tile in ProceduralWorldGenerator.Plots(g.world,town)
                    from plan in CityBuildingPlan.All
                    where plan.Industry && !LandIndustry.Special(plan.kind)
                    let cost=g.PlotPrice(town,tile,plan.kind)
                    where cost>0 && cost<=g.gold-Reserve
                    orderby cost
                    select (tile,plan)).FirstOrDefault();
                if(choice.plan!=null && g.AcquirePlot(town,choice.tile,choice.plan.kind))Audit("购地建厂");
            }
            if(g.industries.Count>0){g.HarvestIndustries();Audit("领地收获");}
            TrimStock();
            g.craftBlessing.TryActivate();
            g.craftBlessing.TryActivateLuck();
            g.craftBlessing.TryActivateBattle();
            g.craftBlessing.TryActivateAbundance();
            var tech=g.playerTeams.TechnologyTree;
            if((route==4 || route==5 || route==7) && day>4 && g.gold>Reserve+1800)
            {
                foreach(var skill in new[]{Technology.Processing,Technology.Enchanting})
                {
                    if(tech[skill]>0 || tech.ResearchCost(skill)+Reserve+500>g.gold || !tech.Research(skill,ref g.gold))continue;
                    Audit("科技·"+(skill==Technology.Processing?"加工":"魔法"));
                }
            }
            int cost2=tech.ResearchCost(Technology.Counter);
            if(bag.Counter.OpenSlots<(route==0?2:3) && cost2>0 && g.gold>=cost2+Reserve+500 && tech.Research(Technology.Counter,ref g.gold))
                Audit("科技·扩柜");
            int target=route==7 ? 7 : route==5 ? (day<4?6:day<9?12:20) : (day<7?5:10);
            if((route==2 || route==5 || route==7 && day>=4) && g.gold>Reserve+400 && team.Units.Members.Sum(t=>t.formationCount)<target)
            {
                var system=g.GetOrCreateCityBuildingSystem(town);
                foreach(var d in RecruitmentBuildingRegistry.FindByRace(town.race).Where(d=>d.rank==1 && system.IsBuilt(d.id)))
                {
                    int want=target-team.Units.Members.Sum(t=>t.formationCount);
                    while(want-->0 && g.gold>Reserve+350 && g.RecruitSoldiers(d,1).StartsWith("已招募")){}
                }
                Audit("训练场招兵");
            }
            var rack=smith.Forge;
            if(rack.Main==null)
            {
                var candidate=ForgePart.All.FirstOrDefault(p=>p.Main && p.tier<=2 && rack.owned.Contains(p.id) && p.Level<=smith.ForgeLevel);
                if(candidate!=null)smith.ChangeForge(candidate.id,-1,out _);
            }
            for(int slot=0;slot<rack.modules.Length;slot++)
            {
                if(rack.modules[slot]!=ForgeId.空)continue;
                var mod=ForgePart.All.FirstOrDefault(p=>rack.Fits(p,slot) && rack.owned.Contains(p.id) && !rack.modules.Contains(p.id) && p.upkeep==0);
                if(mod!=null)smith.ChangeForge(mod.id,slot,out _);
            }
        }
        void Deliver()
        {
            foreach(var v in Guests.OrderByDescending(v=>v.hero!=null).ToArray())
            {
                foreach(var u in v.deal.units.Where(u=>!u.closed && u.offers==null).ToArray())
                {
                    if(!g.Present(v,u))continue;
                    if(u.Selling)
                    {
                        if((v.hero!=null || Manage && (u.Sale.product is GuildProduct.Plan or GuildProduct.GemPlan) && !u.Sale.OwnedPlan(bag) && (!Careful || g.SaleCost(u)<=350)) && g.gold>=g.SaleCost(u)+Reserve){g.PurchaseUnit(v,u);Audit("访客出售");}
                        continue;
                    }
                    if(u.kind!=DemandKind.采购 || !g.PreviewVisit(u.order,Q.Holy,true).Ready)continue;
                    bool first=!u.done;
                    g.SubmitUnit(v,u,Q.Holy,true);
                    if(first && u.done)orders++;
                    Audit("访客交货·"+v.type);
                }
                if(v.AwaitingRecruitment){g.ResolveGuest(v,Heroes.Count()<3);Audit("英雄加入");}
            }
        }
        bool BuyMissing(EquipmentDefinition recipe,int budget)
        {
            var opts=smith.OptionsFor(recipe.id);
            var cart=new List<(MarketGood lot,int n,int cost)>();
            foreach(var m in recipe.materialRequirements)
            {
                int missing=opts.RequiredAmount(smith.BlueprintProficiency.GetUpgrades(recipe.id),m.amount)-
                    bag.GetConsumableQuantity(m.id,ItemQualityRules.AllMask);
                if(missing<=0)continue;
                foreach(var lot in town.marketGoods.Where(good=>good.definitionId==m.id && good.quantity>0)
                    .OrderBy(x=>g.MarketPrice(x)/(float)x.quantity))
                {
                    int n=Math.Min(missing,lot.quantity);
                    int cost=CitySupply.PurchasePrice(town,lot,g.fealty.realm,g.fealty.Tier,Portion(lot.price,n,lot.quantity));
                    cart.Add((lot,n,cost));missing-=n;
                    if(missing==0)break;
                }
                if(missing>0)return false;
            }
            if(cart.Count==0)return true;
            if(cart.Sum(x=>x.cost)>budget || g.gold<cart.Sum(x=>x.cost)+Reserve)return false;
            foreach(var (lot,n,cost) in cart)
            {
                if(!g.PayForGoods(lot,n,cost))return false;
                lot.price-=Portion(lot.price,n,lot.quantity);
                lot.quantity-=n;if(lot.quantity<=0)town.marketGoods.Remove(lot);
                purchases+=n;
            }
            Audit("交易区购料");return true;
        }

        void Forge()
        {
            foreach(var plan in EquipmentRegistry.Definitions.Where(d=>known.Contains(d.id) && d.rank>1 && d.rank<=ArtisanGrowth.RecipeRank(smith.ForgeLevel)).OrderBy(d=>d.rank))
                foreach(var req in plan.craftRequirements) if(!req.isTool)StudySkill(req.id);
            if((route==4 || route==5 || route==7) && smith.ForgeLevel>=4)
                foreach(var branch in ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing).branches.Where(x=>x.id=="runes" || x.id=="gem" || x.id=="craftsmanship"))
                    StudySkill(branch.nodes.First().id);
            var recipes=EquipmentRegistry.Definitions.Where(d=>known.Contains(d.id) && d.rank<=ArtisanGrowth.RecipeRank(smith.ForgeLevel)
                && BlacksmithFunctionRules.CanCraftBlueprint(F.Forging,d) && BlacksmithWorkshopSystem.WorkerMeetsRequirements(g.BlueprintSkills(d),d)).ToArray();
            var requests=Lines.Where(p=>p.u.kind==DemandKind.采购 && p.u.Line?.Gear!=null && p.u.Line.finish==FinishRequest.Plain)
                .OrderByDescending(p=>p.v.hero!=null).ThenByDescending(p=>p.u.Price/(float)Math.Max(1,p.u.Line.Left)).ToArray();
            foreach(var skill in requests.Select(p=>p.u.Line.Gear).Concat(recipes.OrderByDescending(d=>smith.BlueprintProficiency.GetMasteryPoints(d.id)))
                .Select(d=>EquipmentSpecializationRules.SkillIdForCategory(d.category)).Where(id=>!string.IsNullOrEmpty(id)).Distinct())
                while(ArtisanGrowth.Points(smith.Artisan)>2 && ArtisanGrowth.Train(smith.Artisan,skill)){}
            int quota=route==0?5:route==1?19:13;
            bool Make(EquipmentDefinition d,bool precise,bool wanted,int budget=0)
            {
                var relic=wanted && precise?bag.GetItems().Select(x=>CraftRelic.Find(x.item?.definitionId)).Where(r=>r!=null)
                    .OrderBy(r=>r.tier).FirstOrDefault():null;
                smith.SetOptions(d.id,new CraftOptions(precise,relic));
                if(smith.GetBlueprintDurationSeconds(F.Forging,d,bag)>smith.AvailableCapacity(F.Forging))return false;
                if(wanted && !BuyMissing(d,budget))return false;
                if(!smith.TryEnqueueBlueprint(F.Forging,d,bag,ItemQualityRules.AllMask,wanted,out _))return false;
                issued++;
                Audit("锻造投料·"+d.displayName);
                smith.ExecuteQueue(F.Forging,bag);
                Audit("锻造出炉·"+d.displayName);
                return true;
            }
            foreach(var (v,u) in requests)
            {
                var d=u.Line.Gear;
                if(Careful && v.hero==null && (u.Line.quality>=Q.Excellent || u.Line.quality>=Q.Fine && u.Line.Left>3))continue;
                if(!recipes.Contains(d) || u.Line.quality>Q.Epic || issued>=quota)continue;
                int attempts=Math.Min(quota-issued,u.Line.Left+(v.hero!=null?5:1));
                while(attempts-->0 && !g.PreviewVisit(u.order,Q.Holy,true).Ready)
                {
                    bool quality=u.Line.quality>=Q.Fine || v.hero!=null && u.extras.Count>0;
                    int budget=Careful ? (v.hero!=null ? 160 : Math.Max(1,u.Price/(3*Math.Max(1,u.Line.amount)))) : Manage && v.hero==null ? u.Price*4/Math.Max(10,u.Line.Left*10) : int.MaxValue;
                    if(!Make(d,quality,true,budget))break;
                }
                if(v.hero!=null && u.Editable && !g.PreviewVisit(u.order,Q.Holy,true).Ready && u.Line.Left>1 && u.Line.quality<=Q.Fine)
                {g.AcceptUnit(v,u);Audit("英雄委托·接取");}
            }
            Deliver();
            if(Careful)
            {
                int geared=0;
                foreach(var slot in Heroes.Where(h=>!g.AssignedHero(h)).SelectMany(h=>h.equipmentSlots).Where(s=>s.ActiveItem==null || s.ActiveItem.quality<Q.Qualified))
                {
                    if(geared>=3 || issued>=quota)break;
                    var d=recipes.Where(p=>p.rank>=slot.minRank && p.rank<=slot.maxRank && slot.type==p.type &&
                        (slot.allowedNames==null || slot.allowedNames.Count==0 || slot.allowedNames.Contains(p.category)))
                        .OrderByDescending(p=>p.magicCapacity>0).ThenByDescending(p=>p.rank).FirstOrDefault();
                    if(d!=null && Make(d,true,true,route==7?100:0))geared++;
                }
            }
            if(Manage && !Careful)
            {
                foreach(var d in recipes.Where(d=>d.rank>=2).OrderByDescending(d=>d.rank).Take(2))
                    if(issued<quota && g.gold>Reserve+1200 && smith.BlueprintProficiency.GetMasteryPoints(d.id)<3)
                        Make(d,true,true,250);
            }
            // 常规库存只用现有材料。优先高阶，保留部分基础材料给下一天的订单。
            var stock=recipes.OrderByDescending(x=>Careful?x.value/(float)Math.Max(1,x.materialRequirements.Sum(m=>m.amount)):x.rank).ThenByDescending(x=>x.value/(float)Math.Max(1,x.materialRequirements.Sum(m=>m.amount))).ToArray();
            while(issued<quota && smith.AvailableCapacity(F.Forging)>0)
            {
                bool made=false;
                foreach(var d in stock)
                {
                    if(d.materialRequirements.Any(m=>bag.GetConsumableQuantity(m.id,ItemQualityRules.AllMask)<m.amount+(route==0?24:route==1?0:10))) continue;
                    if(!Make(d,false,false))continue;
                    made=true;break;
                }
                if(!made)break;
            }
            Deliver();
        }

        void Equip()
        {
            var all=bag.GetItems().Where(x=>x.equipment!=null).Select(x=>x.equipment).ToArray();
            forgeOpportunities=all.Count(e=>e.processingPoints>0);
            magicOpportunities=all.Count(e=>e.FreeMagicCapacity>0);
            gemOpportunities=all.Count(e=>e.SocketLevel>0);
            if(route==7 && smith.GetQueue(F.Processing).Count==0)
            {
                foreach(var e in all.Where(e=>e.processingPoints>0 && e.quality>=Q.Poor).OrderByDescending(e=>e.quality))
                {
                    if(!smith.TryEnqueue(F.Processing,e,bag,EquipmentProcessingOption.Polish,out _))continue;
                    Audit("精锻用料");smith.ExecuteQueue(F.Processing,bag);Audit("精锻完成"); break;
                }
            }
            if(Heroes.Any())
            {
                foreach(var x in bag.GetItems().Where(x=>x.equipment?.playerCrafted==true).OrderByDescending(x=>x.equipment.quality).ToArray())
                {
                    var gear=x.equipment;
                    var shard=bag.GetItems().FirstOrDefault(i=>i.item?.type==ItemType.ManaShard);
                    if(route==7 && shard!=null && gear.magicCapacity==0 && gear.processingPoints>0 && smith.GetQueue(F.Enchanting).Count==0 &&
                        smith.TryEnqueue(F.Enchanting,gear,bag,EquipmentProcessingOption.Engrave,out _))
                    {
                        Audit("刻印用料");smith.ExecuteQueue(F.Enchanting,bag);Audit("刻印完成");
                    }
                    if(shard!=null && gear.magicCapacity>0 && smith.GetQueue(F.Enchanting).Count==0 &&
                        smith.TryEnqueue(F.Enchanting,gear,bag,EquipmentProcessingOption.Enchant,new List<GameItem>{shard.item},out _))
                    {
                        Audit("附魔投料");
                        smith.ExecuteQueue(F.Enchanting,bag);
                        Choose();
                        Audit("附魔完成");break;
                    }
                    if(gear.socketCount>gear.socketedCount && smith.GetQueue(F.Processing).Count==0)
                    {
                        var gem=bag.GetItems().FirstOrDefault(i=>i.item?.type==ItemType.Gem && i.item.rank<=gear.socketCount);
                        if(gem!=null && smith.TryEnqueueGemSocket(gear,gem,bag,out _))
                        {
                            Audit("宝石镶嵌");smith.ExecuteQueue(F.Processing,bag);Audit("镶嵌完成");break;
                        }
                    }
                }
                foreach(var hero in Heroes.Where(h=>!g.AssignedHero(h)))g.playerTeams.QuickEquip(team,new TeamMember(hero),null,0,999,true);
                Audit("英雄穿戴");
            }
            if(route==2 || route==5 || route==7)
            {
                foreach(var unit in team.Units.Members.Where(u=>!g.AssignedUnit(u)))g.playerTeams.QuickEquip(team,new TeamMember(unit),null,0,999,true);
                Audit("士兵穿戴");
            }
            var keep=new HashSet<InventoryItem>();
            foreach(var pair in Lines.Where(p=>p.u.Line!=null && !p.u.Selling))
                foreach(var item in bag.GetItems().Where(x=>pair.u.Line.Matches(x,Q.Holy,true)).Take(pair.u.Line.Left))keep.Add(item);
            foreach(var e in bag.GetItems().Where(x=>x.equipment!=null && !keep.Contains(x) && !x.equipment.isLocked).ToArray())
                g.SellInventoryItem(e);
            Audit("交易区售装备");
        }
        void Choose()
        {
            foreach(var j in smith.GetQueue(F.Enchanting).Where(j=>j.AwaitingRune).ToArray())
            {
                var sorted=Enumerable.Range(0,j.runeChoices.Length).OrderByDescending(k=>RuneRegistry.Find(j.runeChoices[k]).rank);
                foreach(int k in sorted)
                {
                    var rune=RuneRegistry.Find(j.runeChoices[k]);
                    if(!smith.ChooseRune(j,k,bag,out _))continue;
                    Flow("附魔·"+j.equipment.displayName,"嵌入符文",rune.id,rune.rank,"魔力"+rune.magic,1);break;
                }
            }
        }
        MissionInstance commission;
        void Expeditions()
        {
            if(commission==null || commission.state!=MissionState.Accepted && commission.state!=MissionState.ReadyToTurnIn)
            {
                commission=null;
                var offer=g.missionManager.GetAvailable(town).FirstOrDefault(m=>m.type==MissionType.DistrictHarvest &&
                    g.CommissionTarget(m) is DistrictIncident n && !n.Combat && board.Plan(n)==null && g.BlockResponse(board,n,false)==null);
                if(offer!=null && g.AcceptHallMission(offer))commission=offer;
                Audit("领主委托·接取");
            }
            void Finish(DistrictIncident e)
            {
                string label=e.kind==D.Dungeon?"地下城":e.kind==D.Camp?"营地":e.kind==D.Patrol?"巡逻队":e.kind==D.Beast?"野兽":"资源点";
                if(e.encounter!=null)
                {
                    var b=e.encounter;
                    if(e.kind==D.Camp)lastCamp=day;
                    if(e.kind==D.Dungeon)lastDepth=day;
                    var prior=e.dungeon?.ClearedStages??0;
                    long army=g.LordPower();
                    for(int step=0;step<10000&&!b.finished;step++)b.StepOnce();
                    Require(b.finished,"战斗未结束");
                    g.TickBattleEncounters();
                    battles++;
                    bool win=b.resultStatus==BattleStatus.LeftVictory;
                    if(win)wins++;
                    if(win&&e.kind==D.Camp)camps++;
                    if(e.kind==D.Dungeon && e.dungeon.ClearedStages>prior)
                    {
                        floors++;
                        if(e.dungeon.CurrentStage==null)dungeon++;
                    }
                    output.fights.WriteLine($"{Key},{label},{Txt(e.name)},{e.rank},{(e.elite?1:0)},{army},{(win?1:0)},{(e.kind==D.Dungeon?e.dungeon.ClearedStages:0)}");
                    Audit("战斗·"+label);
                }
                else if(e.Node!=null){mines++;Audit("资源采集·"+e.name);}
                if(e.owner==Claim.Player && e.Pending is LocationEventKind.Seam or LocationEventKind.Cache)
                {g.DecideDeposit(board,e,true);Audit("采集发现·"+e.name);}
            }
            foreach(var e in board.entries.Where(e=>!e.done && e.dispatch?.Left(day)==0).ToArray())
                if(g.ExecuteDispatch(board,e,false))Finish(e);
            var mine=commission==null?null:g.CommissionTarget(commission);
            foreach(var e in board.entries.Where(e=>!e.done && e.Node!=null && !e.Combat && e.owner!=Claim.City && e.dispatch==null && board.Plan(e)==null)
                .OrderByDescending(e=>e==mine).ThenByDescending(e=>e.owner==Claim.Player).ThenByDescending(e=>e.Node.richness).ToArray())
            {
                if(g.Respond(board,e,false,false) && e.dispatch==null)Finish(e);
            }
            if(commission?.state==MissionState.ReadyToTurnIn && g.missionManager.TrySettle(commission,out var reward,out _))
            {g.GrantMissionReward(reward,commission);Audit("领主委托·采集");commission=null;}
            if(route==0)return;
            foreach(var e in board.entries.Where(e=>e.Combat && !e.done && e.kind!=D.War && board.Plan(e)==null &&
                e.dispatch==null && e.encounter==null).OrderBy(e=>e.kind==D.Dungeon?0:e.kind==D.Camp?1:e.Attack?2:3)
                .ThenBy(e=>e.rank).ToArray())
            {
                g.sortieHeroes.Clear();g.sortieUnits.Clear();
                if(e.kind==D.Dungeon)g.OpenDistrictDungeon(e);
                foreach(var hero in Heroes.Where(h=>h.CanFight&&!g.AssignedHero(h)&&h.health*2>=h.maxHealth).Take(WarbandLimits.Heroes))g.sortieHeroes.Add(hero);
                if(e.kind!=D.Dungeon)
                    foreach(var u in team.Units.Members.Where(u=>ReadyUnit(u)&&!g.AssignedUnit(u)))g.sortieUnits.Add(u);
                int power=g.sortieHeroes.Sum(h=>h.CombatPower)+(int)GameUnit.EstimateGroupPower(g.sortieUnits);
                long target=g.DistrictPower(e);
                if(e.kind is D.Camp or D.Dungeon or D.Patrol)
                {
                    Require(target>0,"空守军 "+e.name);
                    string type=e.kind==D.Camp?"营地":e.kind==D.Patrol?"巡逻队":"地下城";
                    output.sights.WriteLine($"{Key},{type},{Txt(e.name)},{e.rank},{power},{target},{e.until}");
                }
                bool trial=route==7 && (e.kind==D.Camp && day>=8 && (lastCamp==0 || day-lastCamp>=9)
                    || e.kind==D.Dungeon && (lastDepth==0 || day-lastDepth>=6));
                if(power<=0 || !trial && power<target*(route==5?.80:route==2?.94:1.15))continue;
                if(g.Respond(board,e,false,false)&&e.dispatch==null)Finish(e);
            }
            g.sortieHeroes.Clear();g.sortieUnits.Clear();
        }
        public void Run(int length)
        {
            for(day=1;day<=length;day++)
            {
                opening=g.gold;earned=spent=orders=arrivals=purchases=battles=wins=camps=dungeon=floors=mines=issued=ordersAvailable=heroVisits=0;
                Array.Clear(grades,0,grades.Length);Array.Clear(ranks,0,ranks.Length);
                Require(day==g.Today,"回合错位");
                g.reportOpen=false;
                Choose();bag.CollectPending();Audit("前日待领");
                Rewards();Supply();Guild();
                arrivals=g.RingVisitorBell();Audit("摇铃");
                foreach(var v in Guests.Where(v=>v.deal.arrival==day))
                {
                    if(v.hero!=null)heroVisits++;
                    foreach(var u in v.deal.units)
                    {
                        if(u.kind==DemandKind.采购)ordersAvailable++;
                        output.orders.WriteLine($"{Key},{v.type},{u.kind},{Txt(u.Line?.ItemName)},{u.Line?.Left??0},{Txt(u.Line?.Requirement)},{u.Price},{u.extras.Count},{(u.Line?.Gear!=null&&known.Contains(u.Line.id)?1:0)}");
                    }
                }
                Deliver();Forge();Rewards();Equip();Expeditions();Rewards();Guild();
                TrimStock();Audit("其他操作");
                g.reportOpen=false;
                capacity=smith.AvailableCapacity(F.Forging);
                if(!g.BeginNextTurn())throw new Exception($"{Key} 结算被阻断 {g.activeBottomTab} {g.MapOverlayOpen} {g.RunePrompt!=null} {g.CompletionOpen} {g.CanAdvanceDay}");
                Audit("回合结算",true);
                Require(g.Today==day+1,"未换日");
                Record();
            }
        }
    }

    private sealed class StudyFiles : IDisposable
    {
        public StreamWriter flows,turns,fights,heroes,orders,sights;
        internal StudyFiles(string dir)
        {
            Directory.CreateDirectory(dir);
            StreamWriter Open(string name,string header)
            {
                var w=new StreamWriter(Path.Combine(dir,name+".csv"),false,new System.Text.UTF8Encoding(true));
                w.WriteLine("种子,路线,回合,"+header);return w;
            }
            flows=Open("flows","来源或去向,类别,物品,位阶,品质或效果,变化量");
            turns=Open("turns","期初金币,收入,开销,金币,材料,加工品,原石,宝石,魔力残片,宝箱,圣遗物,装备图纸,宝石图纸,工匠等级,工匠经验,英雄数,英雄总战力,士兵,士兵战力,参战,胜场,营地清剿,地下城过层,地下城通关,采集行动,新访客,英雄来访,新采购项,完成采购项,购料,产业,柜台,待领组,锻造下单,锻造产量,1阶,2阶,3阶,4阶,5阶,6阶,7阶,破损,劣质,合格,优质,精良,史诗,传说,神话,圣灵,场上营地,场上地下城,次日锻造产能,锻造排队,可用材料,待领材料,占用格,仓库格,结算前剩余产能,最高英雄等级,最高英雄战力,库存有强化点装备,库存有魔力装备,库存有凹槽装备,精制,量产,工艺");
            sights=Open("sights","类型,目标,位阶,当时可派战力,目标战力,到期回合");
            fights=Open("battles","类型,目标,位阶,精英,驻军战力,胜利,累计过层");
            heroes=Open("heroes","英雄,职业,位阶,等级,经验,血量,上限,战力,任务中,穿戴件数,穿戴装备");
            orders=Open("orders","访客,需求类型,名称,数量,条件,基础报价,附加项,已学装备图纸");
        }
        public void Dispose(){flows.Dispose();turns.Dispose();heroes.Dispose();orders.Dispose();sights.Dispose();fights.Dispose();}
    }

    private static void CheckShopGrowth()
    {
        void Check(bool pass,string message){if(!pass)throw new Exception("口碑 "+message);}
        var shop=new ShopBoard();
        var order=new Visitor{type=VisitorType.Guild};
        var line=new VisitorLine{id=EquipmentRegistry.Definitions.First(e=>e.rank==1).id,amount=5,
            quality=Q.Fine,finish=FinishRequest.Gem,level=1};
        order.lines.Add(line);
        var u=new VisitUnit{kind=DemandKind.采购,order=order};
        for(int i=0;i<50;i++)shop.SettleReputation(u,true);
        Check(shop.precision==300 && shop.volume==315 && shop.finishing==210,"同档稳定");
        Check(Enumerable.Range(0,10000).Count(k=>shop.DemandQuality(order,k,7,600)==Q.Fine)==5700,"优质占比");
        shop.SettleReputation(u,false);
        Check(shop.precision==298 && shop.volume==313 && shop.finishing==208,"拒绝");
        order.due=10;shop.SettleReputation(u,false);
        Check(shop.precision==290 && shop.volume==305 && shop.finishing==200,"违约");
        u.done=true;
        Check(shop.SettleReputation(u,false)=="","已完成不扣");
        u.done=false;line.amount=1;line.finish=FinishRequest.Plain;
        shop.SettleReputation(u,true,new List<VisitExtra>{new(){kind=ExtraKind.提质},new(){kind=ExtraKind.指定风格}});
        Check(shop.precision>300 && shop.finishing>200 && shop.volume==305,"附加条件");
        line.quality=Q.Holy;line.amount=12;
        for(int i=0;i<50;i++)shop.SettleReputation(u,true,new List<VisitExtra>{new(){kind=ExtraKind.指定风格}});
        Check(shop.precision==600 && shop.volume==600 && shop.finishing==600,"上限");
        Check(Enumerable.Range(0,10000).Count(k=>shop.DemandQuality(order,k,7,600)>=Q.Legendary)==400,"上三档");
        Check(Resources.Load<Texture2D>("UI/ShopReputation")!=null,"图集");
        Debug.Log("PASS Reputation thresholds, premium tiers, earned extras, refusal, default, caps and art");
    }

    private void ProbeShopDelivery()
    {
        var shop=visitors.board;
        var rng=new Rng(8639);
        VisitUnit Order(FinishRequest finish,out Visitor visitor)
        {
            var v=visitor=visitors.slots[0]=NewVisit(rng,VisitorType.Soldier);
            v.deal.units.Clear();
            var u=MakeUnit(v,DemandKind.采购,rng,1,0);
            v.deal.units.Add(u);
            u.Line.amount=1;
            u.Line.quality=Q.Fine;
            u.Line.finish=finish;
            u.Line.level=1;
            SyncDeal(v);
            return u;
        }
        foreach(var finish in new[]{FinishRequest.Rune,FinishRequest.Gem,FinishRequest.Decoration})
        {
            int before=shop.finishing;
            var u=Order(finish,out var guest);
            var item=u.Line.Gear.CreateInstance();
            item.SetQuality(Q.Fine);
            if(finish==FinishRequest.Gem)item.socketedGems.Add(GemRegistry.CreateInstance(GemRegistry.Definitions.First(g=>g.rank==1).id,null));
            if(finish==FinishRequest.Rune)item.socketedRunes.Add(RuneRegistry.Definitions.First().CreateInstance());
            if(finish==FinishRequest.Decoration)item.decorationStyleRank=1;
            inventory.Receive(item.ToInventoryItem());
            var message=SubmitUnit(guest,u,Q.Holy,true);
            if(!u.done || shop.finishing<=before)throw new Exception("工艺口碑 "+finish+" "+message);
            before=shop.finishing;
            SubmitUnit(guest,u,Q.Holy,true);
            if(shop.finishing!=before)throw new Exception("口碑重复结算");
        }
        var abandoned=Order(FinishRequest.Rune,out var rejected);
        int value=shop.finishing;
        DropUnit(rejected,abandoned);
        DropUnit(rejected,abandoned);
        if(shop.finishing!=value-2)throw new Exception("拒绝扣分");
        var late=Order(FinishRequest.Gem,out var expired);
        late.order.due=Today-1;
        expired.staysUntil=Today-1;
        ExpireDemands(expired);
        if(shop.finishing!=value-4)throw new Exception("未接离开");
        Debug.Log("PASS Shop submission for gems, runes and decorations, rejection and expiry");
    }

    // 关闭挑选弱敌的经营策略，用第 3 回合实际招募的首位英雄在满血下单挑每一档。
    private void ProbeThreatBands(int seed,StreamWriter writer)
    {
        var hero=playerTeams.Base.Characters.Members.First(h=>h.Role==CharacterRole.Hero);
        hero.health=hero.maxHealth;
        hero.isInjured=false;
        var rng=new Rng(seed+912);
        var counts=new Dictionary<string,int>();
        for(int n=0;n<250 && counts.Values.Sum()<12*12;n++)
        {
            var panel=new CityAgenda{city=playerTeams.BaseCity};
            // 提高刷新率以收齐样本。兵种、编队人数、英雄及战斗计算均使用正式规则。
            PublishLocalThreats(panel,rng,1,20,50,false,false);
            foreach(var e in panel.entries)
            {
                string kind=e.name.Split(' ')[0];
                counts.TryGetValue(kind,out int used);
                if(used>=12)continue;
                counts[kind]=used+1;
                var power=DistrictPower(e);
                using var left=new GameWarband("probe","英雄");
                left.AddCharacter(hero.Copy());
                using var right=BuildMapWarbandBattle(e.guards);
                using var fight=new BattleSystem(left,right,CreateBattleRules(),e.seed+Today);
                var win=fight.RunToCompletion()==BattleStatus.LeftVictory;
                writer.WriteLine($"{seed},{hero.professionId},{hero.CombatPower},{kind},{power},{(win?1:0)}");
            }
        }
        if(counts.Count!=12 || counts.Values.Any(x=>x!=12))throw new Exception("敌人样本不足");
        Debug.Log($"PASS Threats {seed} hero={hero.professionId} tests={counts.Values.Sum()}");
    }

    [MenuItem("Tools/Craft/Threat Bands")]
    public static void RunThreatBands()=>RunProgressStudy(true);

    [MenuItem("Tools/Craft/Starter Progress")]
    public static void RunStarterProgress()=>RunProgressStudy(false);
    private static void RunProgressStudy(bool bands)
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        var keys=new[]{"Craft.World.TerrainVersion","Craft.World.Settlements","Craft.World.Size","Craft.World.Seed"};
        var old=keys.Select(k=>PlayerPrefs.GetInt(k,int.MinValue)).ToArray();
        var rng=UnityEngine.Random.state;
        var chests=TreasureChest.random;
        var previousCulture=CultureInfo.CurrentCulture;
        var preview=UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        var dir=Path.GetFullPath(Application.dataPath+"/../../ReputationQA");
        try
        {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            var cfg=Path.Combine(dir,"study.txt");
            var args=File.Exists(cfg)?File.ReadAllText(cfg).Trim().Split(',').Select(int.Parse).ToArray():new[]{6,30,9};
            if(bands)args=new[]{6,3,1};
            using var output=new StudyFiles(Path.Combine(dir,bands?"Probe":"Data"));
            using var samples=bands?new StreamWriter(Path.Combine(dir,"bands.csv"),false,new System.Text.UTF8Encoding(true)):null;
            samples?.WriteLine("种子,职业,英雄战力,敌人,敌方战力,胜利");
            for(int i=0;i<args[0];i++)
            {
                int seed=317021+i*7919;
                int[] data={WorldGenerationSettings.CurrentTerrainVersion,20,1,seed};
                for(int j=0;j<keys.Length;j++) PlayerPrefs.SetInt(keys[j],data[j]);
                byte[] Save(GamePlaceholder g)
                {
                    using var stream=new MemoryStream();
                    using var writer=new BinaryWriter(stream);
                    Session.Write(writer,g);writer.Flush();return stream.ToArray();
                }
                void InScene(Action<GamePlaceholder> probe)
                {
                    var obj=new GameObject("新手开局模拟");
                    obj.SetActive(false);obj.hideFlags=HideFlags.HideAndDontSave;
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(obj,preview);
                    try
                    {
                        var g=obj.AddComponent<GamePlaceholder>();
                        g.savedBlueprintProgress="";
                        g.readyToSave=false;
                        probe(g);
                    }
                    finally{DestroyImmediate(obj);}
                }
                UnityEngine.Random.InitState(seed);
                TreasureChest.random=new Rng(seed+215);
                byte[] snapshot=null;
                InScene(g=>{
                    g.CreateWorld(lesson:true);
                    if(g.estate.Count!=0 || g.industries.Count!=0 || g.world.locations.Any(PlayerHolding))throw new Exception("开局赠地");
                    // 摇铃还会和地图种子做异或，先独立抽一次访客种子，避免不同地图互相抵消。
                    g.visitors.arrivalSeed=new Rng(unchecked(seed*7919+509)).Next();
                    Debug.Log($"Starter sample {seed} arrival {g.visitors.arrivalSeed}");
                    snapshot=Save(g);
                    if(i==0)
                    {
                        CheckShopGrowth();
                        var board=g.visitors.board;
                        board.precision=300;board.volume=140;board.finishing=570;
                        var state=Save(g);
                        InScene(copy=>{
                            new Session(new BinaryReader(new MemoryStream(state))).Apply(copy);
                            var book=copy.visitors.board;
                            if(book.precision!=300 || book.volume!=140 || book.finishing!=570)throw new Exception("口碑读档");
                        });
                        Debug.Log("PASS Reputation round trip");
                        InScene(copy=>{
                            new Session(new BinaryReader(new MemoryStream(snapshot))).Apply(copy);
                            copy.ProbeShopDelivery();
                        });
                    }
                });
                for(int policy=0;policy<args[2];policy++)
                {
                    InScene(g=>{
                        new Session(new BinaryReader(new MemoryStream(snapshot))).Apply(g);
                        new StarterRun(g,output,seed,bands?6:policy).Run(args[1]);
                        if(bands)g.ProbeThreatBands(seed,samples);
                        if(policy==3 && i==0 && g.industries.Count>0)
                        {
                            var roundtrip=Save(g);
                            InScene(copy=>{
                                new Session(new BinaryReader(new MemoryStream(roundtrip))).Apply(copy);
                                if(copy.estate.Count!=g.estate.Count || copy.industries.Count!=g.industries.Count)
                                    throw new Exception("新购地未保留");
                            });
                            Debug.Log("PASS Purchased land");
                        }
                        Debug.Log($"PASS Study {seed}/{policy} turns={args[1]} gold={g.gold} smith={g.blacksmithWorkshop.ForgeLevel}");
                    });
                }
                GC.Collect();
                if(i==0)InScene(g=>{
                    g.CreateWorld(lesson:false);
                    if(g.StarterScenario || g.industries.Count==0)throw new Exception("自由世界未获赠地");
                    Debug.Log("PASS Regular estate "+g.estate.Count);
                });
            }
            Debug.Log(bands?"PASS AllBands":"PASS StarterLedger");
        }
        finally
        {
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview);
            for(int i=0;i<keys.Length;i++) if(old[i]==int.MinValue) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetInt(keys[i],old[i]);
            CultureInfo.CurrentCulture=previousCulture;
            TreasureChest.random=chests;
            UnityEngine.Random.state=rng;
        }
    }
}
#endif
