using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using K = CityBuildingKind;

public sealed partial class GamePlaceholder
{
    private readonly List<WorldLocation> estate = new();
    private List<IndustryLedger> industries = new();
    private static bool IsEstatePlot(WorldLocation location) =>
        location?.type == WorldLocationType.CityBuilding && location.building != null &&
        location.ownerFactionId == FactionRegistry.PlayerFactionId;

    // 空地只在世界地点列表中登记，占地但不创建虚假的建筑或库存。建造后沿用同一对象。
    private static bool PlayerHolding(WorldLocation place) => IsEstatePlot(place) ||
        place?.type==WorldLocationType.OwnedPlot && place.ownerFactionId==FactionRegistry.PlayerFactionId;

    private WorldLocation HoldingCity(WorldLocation place) =>
        place.building?.city ?? world.regionCities[world.regionOwner[place.tile.y*world.width+place.tile.x]];

    private WorldLocation ReserveEstatePlot(WorldLocation city,Vector2Int tile)
    {
        if(!DistrictMode || !CityBuilding.InRegion(world,city,tile) || city.project?.Tile==tile ||
            world.locations.Exists(l=>l.tile==tile)) return null;
        var place=new WorldLocation { type=WorldLocationType.OwnedPlot, tile=tile, race=city.race,
            ownerFactionId=FactionRegistry.PlayerFactionId, name="玩家空地" };
        world.locations.Add(place);
        return place;
    }

    private bool CanDevelop(WorldLocation place,CityBuildingPlan plan)
    {
        if(!DistrictMode || !PlayerHolding(place) || place.type!=WorldLocationType.OwnedPlot ||
            !world.locations.Contains(place) || !plan.Estate ||
            plan.kind==K.Guild && industries.Exists(a=>a.building.kind==K.Guild)) return false;
        var city=HoldingCity(place);
        return city.project?.Tile!=place.tile && CityBuilding.CanPlace(world,city,plan,place.tile,place);
    }

    private bool DevelopPlot(WorldLocation place,CityBuildingPlan plan)
    {
        if(!CanDevelop(place,plan)) return false;
        int fee=EstateFee(plan,1);
        if(gold<fee) return false;
        var building=new CityBuilding { kind=plan.kind, city=HoldingCity(place), x=place.tile.x,
            y=place.tile.y, marker=place };
        gold-=fee;
        RegisterPlot(building,true);
        return true;
    }

    private IndustryLedger RegisterPlot(CityBuilding b, bool foundation)
    {
        var marker = b.marker ?? new WorldLocation { tile=b.Tile, race=b.city.race };
        if (b.marker==null) world.locations.Add(marker);
        b.marker=marker;
        marker.type=WorldLocationType.CityBuilding;
        marker.building=b;
        marker.ownerFactionId=FactionRegistry.PlayerFactionId;
        marker.name="玩家产业 · "+b.Name;
        estate.Add(marker);
        var account=new IndustryLedger { building=b, foundation=foundation,
            work=foundation ? CityProject.DaysForRank(1) : 0, cooldown=LandIndustry.Period(b.kind), tier=b.level };
        industries.Add(account);
        return account;
    }

    private void AllocateEstate()
    {
        if (!DistrictMode || playerTeams.BaseCity == null) return;
        // 原地区档中领主建造的公会保留地契位置，转为符合当地地形的驻防设施。
        K ConvertGuild(Vector2Int tile) => world.terrain[tile.y*world.width+tile.x]==TerrainType.Plains
            ? K.FrontierFort : K.BorderPost;
        foreach (var city in world.regionCities)
        {
            foreach (var b in city.buildings)
                if (b.kind==K.Guild)
                {
                    b.kind=ConvertGuild(b.Tile);
                    if (b.marker!=null) b.marker.name=b.Name;
                }
            if (city.project is {kind:K.Guild} project)
            {
                project.kind=ConvertGuild(project.Tile);
                if (project.site!=null) project.site.name=project.Title+" · 施工中";
            }
        }
        var home=playerTeams.BaseCity;
        estate.Clear();
        industries.RemoveAll(a=>a.building?.marker==null || !world.locations.Contains(a.building.marker));
        foreach (var marker in world.locations)
        {
            if (!IsEstatePlot(marker)) continue;
            var b=marker.building;
            if (!b.Plan.Estate)
            {
                // 旧档保留位置和所有权，在原地形上选择最接近的产业。
                var target=b.kind switch
                {
                    K.SiteHunter => K.HideWorks, K.SiteRefinery => K.BoneWorks,
                    K.SiteMonastery or K.SiteSurvey => K.SpiritWorks, _ => K.OreWorks
                };
                if (!LandIndustry.Allows(world,CityBuildingPlan.All[(int)target],b.Tile))
                    target=CityBuildingPlan.All.First(p=>p.Industry && LandIndustry.Allows(world,p,b.Tile)).kind;
                b.kind=target;
                marker.name="玩家产业 · "+b.Name;
            }
            if (industries.Exists(a=>a.building==b)) estate.Add(marker);
            else RegisterPlot(b,false);
        }
        // 教程仅取消开局赠地。读档仍恢复原有和后来购入的地块，零持有时不补发。
        if (StarterScenario || estate.Count>0 || world.locations.Exists(PlayerHolding)) return;
        foreach (var b in OpeningPlots(world,home))
        {
            var plot=RegisterPlot(b,false);
            // 开局已有产业备好首批，留在地块上待收获。转让、施工和读档不补发。
            if (BuildingDay==0 && districtEvents.day==0) ProduceIndustry(plot);
        }
    }

    private static List<CityBuilding> OpeningPlots(GeneratedWorld world, WorldLocation home)
    {
        var plots=ProceduralWorldGenerator.Plots(world,home).ToList();
        var result=new List<CityBuilding>();
        int limit=plots.Count>=12 ? 3 : 2;
        while (result.Count<limit)
        {
            CityBuilding chosen=null;
            int best=int.MaxValue;
            foreach (var plan in CityBuildingPlan.All)
            {
                if (!plan.Industry || LandIndustry.Special(plan.kind)) continue;
                bool duplicate=result.Exists(b=>b.kind==plan.kind);
                foreach (var tile in plots)
                {
                    if (result.Exists(b=>b.Tile==tile) || home.project?.Tile==tile || !CityBuilding.CanPlace(world,home,plan,tile)) continue;
                    var feature=LandIndustry.Feature(world,tile);
                    int score=NpcPolicy.Distance(home.tile,tile)+(duplicate?12:0)+
                        (feature!=null && LandIndustry.RequiresFeature(feature.Value)?30:0);
                    if (score>=best) continue;
                    best=score;
                    chosen=new CityBuilding { kind=plan.kind,x=tile.x,y=tile.y,city=home };
                }
            }
            if (chosen==null) break;
            result.Add(chosen);
        }
        return result;
    }

    // 空地随地契动工，已投产的 NPC 产业连同等级转让。在建项目不出售。
    private int PlotPrice(WorldLocation city, Vector2Int tile, K kind)
    {
        if (!DistrictMode || !CityBuilding.InRegion(world,city,tile) || city.project?.Tile==tile ||
            FactionRegistry.Find(city.ownerFactionId) is not { isPlayer:false }) return 0;
        var plan=CityBuildingPlan.All[(int)kind];
        if (!plan.Estate || !LandIndustry.Allows(world,plan,tile)) return 0;
        if (kind==K.Guild && industries.Any(a=>a.building.kind==kind)) return 0;
        var place=world.locations.Find(l=>l.tile==tile);
        int price=plan.Facility ? 0 : LandIndustry.Special(kind) ? 8000 : 2000;
        if (plan.Industry && LandIndustry.Feature(world,tile)==kind) price+=1500;
        int level=1;
        if (place!=null)
        {
            if (place.construction!=null || place.building?.kind!=kind || !city.buildings.Contains(place.building)
                || IsEstatePlot(place)) return 0;
            level=place.building.level;
            price+=2000;
        }
        for (int i=1;i<=level;i++) price+=EstateFee(plan,i);
        return price;
    }

    private bool AcquirePlot(WorldLocation city, Vector2Int tile, K kind)
    {
        int price=PlotPrice(city,tile,kind);
        if (price==0 || gold<price) return false;
        var b=city.buildings.Find(x=>x.Tile==tile);
        bool build=b==null;
        if (!build) city.buildings.Remove(b);
        else
        {
            var plot=ReserveEstatePlot(city,tile);
            if(plot==null) return false;
            b=new CityBuilding { kind=kind, x=tile.x, y=tile.y, city=city, marker=plot };
        }
        gold-=price;
        FactionRegistry.Find(city.ownerFactionId).treasury+=price;
        RegisterPlot(b,build);
        return true;
    }

    private bool UpgradeIndustry(IndustryLedger a)
    {
        if (!industries.Contains(a) || a.work>0 || a.building.level>=a.building.Plan.names.Length) return false;
        int target=a.building.level+1, price=EstateFee(a.building.Plan,target);
        if (gold<price) return false;
        gold-=price;
        a.work=CityProject.DaysForRank(target);
        return true;
    }

    private int OwnedLevel(K kind, WorldLocation city=null)
    {
        int level=0;
        if (DistrictMode) foreach(var a in industries)
            if (!a.foundation && a.building.kind==kind && (city==null || a.building.city==city))
                level=Math.Max(level,a.building.level);
        return level;
    }

    // 集会与军营只看所在城市。玩家的事件设施投向基地，NPC 的设施留在本地。
    private int LocalLevel(WorldLocation city,K kind) => !DistrictMode ? 0 :
        Math.Max(CityBuilding.Level(city,kind),OwnedLevel(kind,city));

    private int EventLevel(WorldLocation city,K kind) => !DistrictMode ? 0 :
        Math.Max(CityBuilding.Level(city,kind),city==playerTeams.BaseCity ? OwnedLevel(kind) : 0);

    private int BaseLevel(K kind) => EventLevel(playerTeams.BaseCity,kind);

    private static string ScrollFor(K kind) => kind switch
    {
        K.StarTower=>ItemRegistry.EventPriorityScroll, K.Academy=>ItemRegistry.ArtisanScroll, _=>null
    };

    private static int ScrollChance(K kind,int level) => kind==K.Academy ? level : 5+5*level;

    private void RollFacility(K kind)
    {
        int level=BaseLevel(kind);
        if(level==0) return;
        var rng=new System.Random(unchecked(settings.seed ^ BuildingDay*48611 ^ (int)kind*104729));
        if (rng.Next(100)>=ScrollChance(kind,level)) return;
        var item=ItemRegistry.CreateInstance(ScrollFor(kind));
        var best=industries.Find(a=>!a.foundation && a.building.kind==kind && a.building.level==level);
        if(best!=null) best.Deposit(item,1);
        else inventory.Receive(item.ToInventoryItem());
        districtEvents.At(playerTeams.BaseCity)?.Record(Today,$"{CityBuildingPlan.All[(int)kind].names[level-1]} · 获得{item.displayName} ×1");
    }

    private static int EstateFee(CityBuildingPlan plan,int level)
    {
        if (!plan.Facility) return LandIndustry.Fee(level);
        bool rare=plan.kind is K.Guild or K.StarTower or K.Hospice;
        return plan.kind==K.Academy ? (level==1?20000:level==2?30000:50000) :
            rare ? (level==1?10000:level==2?15000:30000) : (level==1?5000:level==2?8000:15000);
    }

    // 兵源按地块和回合确定，使用建筑已存档的日期记录购买，转让或重新打开不会更换报价。
    private GameUnit MercenaryOffer(CityBuilding camp)
    {
        if (camp?.kind!=K.SiteMercenaryCamp || camp.nextDay>BuildingDay) return null;
        var rng=new System.Random(unchecked(settings.seed ^ BuildingDay*104729 ^ camp.x*48611 ^ camp.y*7919));
        int rank=Math.Max(1,GetCityLevel(camp.city)-rng.Next(2));
        var pool=UnitRegistry.Units.Where(u=>u.rank==rank && (int)u.race<3).ToList();
        if (pool.Count==0) return null;
        var troop=pool[rng.Next(pool.Count)].Copy();
        troop.formationCount=Math.Max(1,(troop.maxFormationCount*rng.Next(20+20*camp.level,41+20*camp.level)+50)/100);
        troop.injuredCount=0;
        return troop;
    }

    private string HireMercenaries(CityBuilding camp)
    {
        if (!DistrictMode || camp?.city==null ||
            !(camp.city==playerTeams.BaseCity && camp.city.buildings.Contains(camp) ||
              industries.Any(a=>!a.foundation && a.building==camp))) return "营地未开放";
        var unit=MercenaryOffer(camp);
        if(unit==null) return "本回合已招募";
        int count=unit.formationCount,price=count*unit.RecruitmentCost;
        if(gold<price) return "金币不足";
        if(playerTeams.Recruit(playerTeams.Base,unit)==null) return "无法接收编队";
        gold-=price;
        camp.nextDay=BuildingDay+1;
        return $"已招募 {unit.displayName} ×{count}";
    }

    private void ProduceIndustry(IndustryLedger a)
    {
        var b=a.building;
        var rng=new System.Random(unchecked(settings.seed ^ BuildingDay*48611 ^ b.x*7919 ^ b.y*104729));
        LandIndustry.Produce(b,a.tier,LandIndustry.Feature(world,b.Tile)==b.kind,rng,a.Deposit,
            LocalLevel(b.city,K.MerchantFair),industryBonus:ArtisanGrowth.IndustryBonus(blacksmithWorkshop.Artisan));
        a.cooldown=LandIndustry.Period(b.kind);
    }

    private void AdvanceIndustries()
    {
        if (!DistrictMode) return;
        RollFacility(K.StarTower);
        RollFacility(K.Academy);
        // 当批只使用结算开始时已经投用的设施，避免购置顺序影响加成。
        foreach (var a in industries)
        {
            var b=a.building;
            if (!a.foundation && b.Plan.Industry && --a.cooldown==0)
                ProduceIndustry(a);
        }
        foreach (var a in industries)
        {
            var b=a.building;
            if (a.work==0 || --a.work>0) continue;
            if (!a.foundation)
            {
                b.level++;
                a.tier=b.level;
            }
            a.foundation=false;
            b.marker.name="玩家产业 · "+b.Name;
        }
    }

    private int HarvestIndustry(IndustryLedger a)
    {
        int total=0;
        foreach(var entry in a.stock)
        {
            total+=entry.quantity;
            inventory.Receive(entry);
        }
        a.stock.Clear();
        return total;
    }

    private int HarvestIndustries() => industries.Sum(HarvestIndustry);
}
