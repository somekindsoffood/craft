using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using K = CityBuildingKind;

public sealed partial class GamePlaceholder
{
    private bool buyingLand;
    private int deedFilter;
    private static readonly string[] DeedFilters={"全部","产业","功能","专属"};
    private WorldLocation landCity;
    private Vector2 cityLandScroll, farmScroll, landOffersScroll, harvestScroll;
    private string estateMessage;
    private readonly Dictionary<(ItemType,int),string> industryIcons = new();

    private string ProductIcon(ItemType type,int tier)
    {
        if (industryIcons.TryGetValue((type,tier),out var icon)) return icon;
        if (type==ItemType.ManaShard) icon=ManaShard.Get(LandIndustry.Rank(type,tier),1,(int)RuneType.Arcane).item.id;
        else if (type==ItemType.Special) icon=EquipmentBlueprintItemRules.ScrollId;
        else
        {
            int rank=LandIndustry.Rank(type,tier);
            icon=ItemRegistry.Definitions.Where(d=>d.type==type).OrderBy(d=>Mathf.Abs(d.rank-rank)).FirstOrDefault()?.id;
        }
        return industryIcons[(type,tier)]=icon;
    }

    private IndustryLedger harvestReceipt;
    private int harvestPage;
    private void DrawHarvestReceipt(Rect view)
    {
        PartySkin.Fill(view,new Color(.04f,.03f,.02f,.61f));
        int count=harvestReceipt.stock.Count;
        int cols=Mathf.Clamp(count,4,8);
        int rows=Mathf.Clamp(Mathf.CeilToInt(count/(float)cols),1,4);
        float gridHeight=rows*(106+InventorySystem.SlotGrid.CaptionHeight);
        var box=AtCenter(view.center,cols*106+62,gridHeight+148);
        StockLedger.Board(box,box.y+85,box.yMax-49);
        if(PageCloseButton(box)) { harvestReceipt=null; return; }
        GUI.Label(new Rect(box.x+24,box.y+12,box.width-176,34),"领地收获",partySkin.heading);
        GUI.Label(new Rect(box.x+24,box.y+51,box.width-44,30),estateMessage,partySkin.body);
        var grid=new InventorySystem.SlotGrid(new Rect(box.x+19,box.y+87,box.width-38,gridHeight+12),cols,rows,102);
        int pages=Mathf.Max(1,Mathf.CeilToInt(count/(float)grid.Count));
        harvestPage=Mathf.Clamp(harvestPage,0,pages-1);
        GameUi.PageByWheel(box,pages,ref harvestPage);
        for(int i=0;i<grid.Count;i++)
        {
            int index=i+harvestPage*grid.Count;
            var cell=grid.Cell(i/grid.columns,i%grid.columns);
            var art=InventorySystem.SlotGrid.Art(cell);
            StockLedger.Slot(art,hover:art.Contains(Event.current.mousePosition),empty:index>=count);
            if(index>=count) continue;
            var item=harvestReceipt.stock[index];
            inventory.DrawStockItem(partySkin,cell,item);
            if(art.Contains(Event.current.mousePosition)) craftTip=Describe(item,item.quantity);
        }
        if(pages>1) DrawPageButtons(new Rect(box.x+24,box.yMax-44,box.width-48,34),pages,ref harvestPage);
        else GUI.Label(new Rect(box.x+24,box.yMax-43,box.width-48,32),$"共 {count} 组物品",partySkin.center);
    }

    private void CollectHarvest(IndustryLedger single=null)
    {
        // 入库时堆叠会改写数量，先按同类同品质记录这批实际产物。
        if(single==null)
        {
            var receipt=new IndustryLedger();
            foreach(var source in industries)
                foreach(var entry in source.stock) receipt.Deposit(entry.item.Copy(),entry.quantity);
            harvestReceipt=receipt.stock.Count>0 ? receipt : null;
            harvestPage=0;
        }
        int previous=inventory.Pending.Sum(s=>s.quantity);
        int total=single==null ? HarvestIndustries() : HarvestIndustry(single);
        int pending=inventory.Pending.Sum(s=>s.quantity)-previous;
        estateMessage=$"已入库 {total-pending:N0} 份"+(pending>0?$"，另有 {pending:N0} 份已转入待领取":"");
    }

    private void DrawPlayerEstate(Rect rect)
    {
        var top=rect.y+16;
        float x=rect.x+20, right=rect.xMax-20;
        var owned=world.locations.Where(PlayerHolding).Select(HoldingCity).Distinct().ToList();
        int ready=industries.Sum(a=>a.stock.Sum(s=>s.quantity));
        bool mine=partySkin.Button(new Rect(x,top,135,38),$"我的领地  {owned.Count}",!buyingLand);
        bool acquire=partySkin.Button(new Rect(x+141,top,135,38),"购置地块",buyingLand);
        if (mine || acquire)
        {
            buyingLand=acquire;
            cityLandScroll=landOffersScroll=Vector2.zero;
            estateMessage=null;
        }
        if (buyingLand)
        {
            float button=Mathf.Min(73,(right-x-693)/4);
            for(int n=0;n<DeedFilters.Length;n++)
                if(partySkin.Button(new Rect(x+289+n*button,top,button-3,38),DeedFilters[n],deedFilter==n))
                {
                    deedFilter=n;
                    landOffersScroll=Vector2.zero;
                }
        }
        GUI.Label(new Rect(right-397,top,190,38),$"金币   {gold:N0}",partySkin.strong);
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && ready>0;
        if (partySkin.Button(new Rect(right-202,top,202,38),$"一键收获   ·   {ready:N0}",true,true))
            CollectHarvest();
        GUI.enabled=enabled;
        var area=new Rect(x,top+55,right-x,rect.yMax-top-108);
        var cities=buyingLand ? world.regionCities : owned;
        if (!cities.Contains(landCity)) landCity=cities.FirstOrDefault();
        if (landCity==null)
        {
            GUI.Label(area,"暂无产业，前往购置地块开始建设。",partySkin.strong);
            return;
        }
        partySkin.Panel(new Rect(x,area.y,208,area.height));
        GUI.Label(new Rect(x,area.y+10,208,31),buyingLand?"各城地契":"领地一览",partySkin.strong);
        var rail=new Rect(x+8,area.y+48,194,area.height-58);
        cityLandScroll=GUI.BeginScrollView(rail,cityLandScroll,new Rect(0,0,173,54*cities.Count));
        for (int i=0;i<cities.Count;i++)
        {
            var c=cities[i];
            int count=world.locations.Count(l=>PlayerHolding(l) && HoldingCity(l)==c);
            string text=c.name+(count==0?"":$"  ·  {count} 处");
            if (partySkin.Button(new Rect(0,i*54,173,47),text,landCity==c))
            {
                landCity=c;
                estateMessage=null;
                farmScroll=landOffersScroll=harvestScroll=Vector2.zero;
            }
        }
        GUI.EndScrollView();
        area.xMin+=224;
        var plots=ProceduralWorldGenerator.Plots(world,landCity).ToList();
        GUI.Label(new Rect(area.x,area.y,area.width,32),
            $"{landCity.name}   /   {plots.Count} 格   ·   {(landCity==playerTeams.BaseCity?"基地":"异地领地")}    {estateMessage}",partySkin.heading);
        area.yMin+=43;
        if (buyingLand) DrawDeeds(area,plots);
        else DrawIndustryRow(area,plots);
        GUI.Label(new Rect(x,area.yMax+10,right-x,28),buyingLand ?
            "空地价格含建造费，3 回合完工。收购现有产业保留等级。特有资源解锁专属建筑，同种功能效果不叠加。" :
            "各产业按周期独立累积。一键收获所有城市的库存，基地放不下的物品会转入待领取。点击产物阶位可切换生产。",partySkin.body);
    }

    private void DrawHoldingMap(Rect box,List<Vector2Int> plots,List<IndustryLedger> farms)
    {
        partySkin.Panel(box);
        GUI.Label(new Rect(box.x,box.y+11,box.width,34),"地块分布",partySkin.strong);
        var area=new Rect(box.x+14,box.y+50,box.width-28,box.height-99);
        PartySkin.Fill(area,new Color32(41,67,69,255),7);
        GUI.Label(new Rect(box.x,box.yMax-44,box.width,35),"金色为产业   ·   青色为自有空地   ·   白色为城心",partySkin.caption);
        if (Event.current.type!=EventType.Repaint || plots.Count==0) return;
        EnsureDistrictHex();
        Vector2 min=TileCenter(plots[0]),max=min;
        foreach (var p in plots)
        {
            min=Vector2.Min(min,TileCenter(p));
            max=Vector2.Max(max,TileCenter(p));
        }
        float scale=Mathf.Min((area.width-18)/(max.x-min.x+60),(area.height-18)/(max.y-min.y+36));
        var previous=GUI.color;
        foreach(var p in plots)
        {
            var offset=TileCenter(p)-(min+max)*.5f;
            var center=area.center+new Vector2(offset.x,-offset.y)*scale;
            var hex=new Rect(center.x-29.33f*scale,center.y-17*scale,58.66f*scale,34*scale);
            int index=farms.FindIndex(a=>a.building.Tile==p);
            bool vacant=world.locations.Exists(l=>l.tile==p && l.type==WorldLocationType.OwnedPlot && PlayerHolding(l));
            GUI.color=index>=0 ? PartySkin.Gold : vacant ? Color.cyan : p==landCity.tile ? Color.white : new Color32(98,143,139,255);
            GUI.DrawTexture(PartySkin.Inset(hex,1),districtHex);
            GUI.color=previous;
            if (index>=0) GUI.Label(hex,(index+1).ToString(),partySkin.caption);
        }
    }

    private void DrawFacilityCard(IndustryLedger a,float x,float w)
    {
        var b=a.building;
        string scope=b.kind switch {
            K.Manor or K.Hospice=>"玩家驻军", K.MerchantFair=>"本地区所有产业",
            K.Barracks=>"本城训练场", K.SiteMercenaryCamp=>"佣兵招募",
            K.Academy or K.StarTower=>"卷轴产出", _=>"基地领地事件"
        };
        GUI.Label(new Rect(x+109,69,w-117,22),a.foundation?$"施工中 · 还需 {a.work} 回合":scope,partySkin.hint);
        var body=new GUIStyle(partySkin.body){wordWrap=true,alignment=TextAnchor.MiddleCenter};
        GUI.Label(new Rect(x+12,102,w-24,43),BuildingService(b.Plan,b.level),body);
        if(a.foundation) return;
        if(b.kind==K.SiteMercenaryCamp)
        {
            var unit=MercenaryOffer(b);
            if(unit==null) GUI.Label(new Rect(x+12,163,w-24,40),"已招募 · 下回合刷新",partySkin.strong);
            else
            {
                GUI.DrawTexture(new Rect(x+14,149,62,59),GetUnitPortrait(unit),ScaleMode.ScaleToFit);
                GUI.Label(new Rect(x+78,145,w-88,27),$"{unit.rank}阶 {unit.displayName} ×{unit.formationCount}",body);
                int price=unit.RecruitmentCost*unit.formationCount;
                bool enabled=GUI.enabled;
                GUI.enabled=enabled && gold>=price;
                if(partySkin.Button(new Rect(x+78,175,w-93,34),$"招募   ·   {price:N0} 金币",true))
                    estateMessage=HireMercenaries(b);
                GUI.enabled=enabled;
            }
        }
        else if(ScrollFor(b.kind) is string id)
        {
            DrawResource(new Rect(x+24,154,53,53),id);
            var source=industries.Find(v=>!v.foundation && v.building.kind==b.kind && v.building.level==BaseLevel(b.kind));
            GUI.Label(new Rect(x+82,149,w-94,60),$"待收获 ×{a.stock.Sum(s=>s.quantity)}\n"+
                (source==a?"一键收获送至仓库":"同类设施已生效"),body);
        }
        else
        {
            int effective=b.kind is K.MerchantFair or K.Barracks ? LocalLevel(b.city,b.kind) : BaseLevel(b.kind);
            GUI.Label(new Rect(x+10,153,w-20,48),$"生效等级 {effective} · 同类取最高",partySkin.strong);
        }
        int next=b.level+1;
        if(next>b.Plan.names.Length) { GUI.Label(new Rect(x+12,266,w-24,40),"已达最高等级",partySkin.strong);return; }
        GUI.Label(new Rect(x+10,216,w-20,55),"下一级\n"+BuildingService(b.Plan,next),body);
        if(a.work>0) GUI.Label(new Rect(x+12,293,w-24,48),$"升级中 · 还需 {a.work} 回合",partySkin.strong);
        else
        {
            int price=EstateFee(b.Plan,next);
            bool enabled=GUI.enabled;
            GUI.enabled=enabled && gold>=price;
            if(partySkin.Button(new Rect(x+15,295,w-30,43),$"升级 · {price:N0} 金币 / {CityProject.DaysForRank(next)} 回合",true))
                UpgradeIndustry(a);
            GUI.enabled=enabled;
        }
    }

    private void DrawIndustryRow(Rect area,List<Vector2Int> plots)
    {
        var farms=industries.Where(a=>a.building.city==landCity).ToList();
        var content=new Rect(area.x,area.y,area.width,area.height-93);
        float w=Mathf.Max(306,(area.width-28)/3);
        int columns=farms.Count<3 ? farms.Count+1 : farms.Count;
        farmScroll=GUI.BeginScrollView(content,farmScroll,new Rect(0,0,(w+10)*columns-10,362));
        if (farms.Count<3) DrawHoldingMap(new Rect(farms.Count*(w+10),0,(3-farms.Count)*(w+10)-10,360),plots,farms);
        for (int i=0;i<farms.Count;i++) DrawIndustryCard(farms[i],(w+10)*i,w,i);
        GUI.EndScrollView();
        var shelf=new Rect(area.x,area.yMax-87,area.width,85);
        partySkin.Panel(shelf,true);
        GUI.Label(new Rect(shelf.x+8,shelf.y+15,104,46),"本城库存",partySkin.strong);
        var stock=farms.SelectMany(a=>a.stock).ToList();
        if (stock.Count==0) GUI.Label(new Rect(shelf.x+130,shelf.y+15,300,46),"等待下一批产出",partySkin.hint);
        shelf.xMin+=117;
        harvestScroll=GUI.BeginScrollView(shelf,harvestScroll,new Rect(0,0,stock.Count*62,61));
        for(int i=0;i<stock.Count;i++)
        {
            if (i*62+62<harvestScroll.x || i*62>harvestScroll.x+shelf.width) continue;
            var r=new Rect(i*62,6,54,54);
            var entry=stock[i];
            if (CitySupply.Basic(entry.item.type))
                partySkin.DrawQuality(r,PartySkin.MaterialBackground(entry.item.quality),entry.item.definitionId);
            DrawResource(PartySkin.Inset(r,3),entry.item.definitionId);
            partySkin.StackCount(r,entry.quantity.ToString());
            if (r.Contains(Event.current.mousePosition)) craftTip=entry.displayName+" ×"+entry.quantity+"  "+entry.item.QualityLabel;
        }
        GUI.EndScrollView();
    }

    private void DrawIndustryCard(IndustryLedger a,float x,float w,int i)
    {
        var b=a.building;
        var box=new Rect(x,0,w,360);
        partySkin.Panel(box);
        bool bonus=!LandIndustry.Special(b.kind) && LandIndustry.Feature(world,b.Tile)==b.kind;
        RegisterArt(new Rect(x+8,8,98,90), a.foundation ? ConstructionIcon : b);
        var number=new Rect(x+9,10,24,23);
        PartySkin.Fill(number,PartySkin.Gold,5);
        GUI.Label(number,(i+1).ToString(),partySkin.caption);
        GUI.Label(new Rect(x+109,14,w-117,28),$"{b.Name}  ·  {b.level} 级",partySkin.heading);
        GUI.Label(new Rect(x+109,44,w-117,21),$"{LandIndustry.Description(world,b.Tile)}  ({b.x},{b.y})",partySkin.body);
        if (b.Plan.Facility) { DrawFacilityCard(a,x,w); return; }
        int fair=LocalLevel(b.city,K.MerchantFair);
        int industryBonus=ArtisanGrowth.IndustryBonus(blacksmithWorkshop.Artisan);
        string boosts=(bonus?"主产 +60% ":"")+(fair>0?$"集会 +{10*fair}% ":"")+(industryBonus>0?$"经营 +{industryBonus}%":"");
        GUI.Label(new Rect(x+109,69,w-117,22),boosts.Length>0?boosts:$"每 {LandIndustry.Period(b.kind)} 回合一批",partySkin.hint);
        int period=LandIndustry.Period(b.kind);
        PartySkin.Fill(new Rect(x+17,101,w-34,6),PartySkin.Rule,3);
        if (a.cooldown<period) PartySkin.Fill(new Rect(x+17,101,(w-34)*(period-a.cooldown)/period,6),PartySkin.Teal,3);
        GUI.Label(new Rect(x+10,112,w-20,27),a.foundation?$"动工中 · 还需 {a.work} 回合":
            $"距下批 {a.cooldown} / {period} 回合    ·    待收获 {a.stock.Sum(s=>s.quantity):N0}",partySkin.center);
        for (int slot=0;slot<4;slot++)
        {
            var type=LandIndustry.Product(b.kind,slot);
            var name=LandIndustry.ProductName(type);
            float sx=x+16+slot%2*(w-22)/2, sy=148+slot/2*51;
            DrawResource(new Rect(sx,sy,41,41),ProductIcon(type,a.tier));
            int amount=LandIndustry.YieldHundredths(b.kind,b.level,a.tier,slot,bonus,fair,industryBonus:industryBonus);
            string qty=amount%100==0?(amount/100).ToString():$"{amount/100}–{amount/100+1}";
            GUI.Label(new Rect(sx+44,sy,111,23),$"{name}  ×{qty}",partySkin.body);
            GUI.Label(new Rect(sx+44,sy+21,100,18),slot<2?"主产物":"副产物",partySkin.hint);
        }
        GUI.Label(new Rect(x+16,252,84,32),"产物阶位",partySkin.section);
        bool enabled=GUI.enabled;
        for(int n=1;n<=4;n++)
        {
            GUI.enabled=enabled && n<=b.level && !a.foundation;
            if (partySkin.Button(new Rect(x+99+(n-1)*(w-112)/4,251,(w-112)/4-4,35),$"{n} 阶",n==a.tier))
                a.tier=n;
        }
        GUI.enabled=enabled;
        int target=b.level+1;
        if (a.work>0 || target>4)
            GUI.Label(new Rect(x+12,300,w-24,42),a.work==0?"已达最高等级":a.foundation?
                "竣工后开始生产":$"升级还需 {a.work} 回合 · 维持原等级产出",partySkin.strong);
        else
        {
            int fee=LandIndustry.Fee(target);
            GUI.enabled=enabled && gold>=fee;
            if (partySkin.Button(new Rect(x+15,300,w-30,42),
                $"升级   ·   {fee:N0} 金币   /   {CityProject.DaysForRank(target)} 回合",true)) UpgradeIndustry(a);
        }
        GUI.enabled=enabled;
    }

    private void DrawDeeds(Rect area,List<Vector2Int> plots)
    {
        var offers=(from p in plots from plan in CityBuildingPlan.All where plan.Estate
                    where deedFilter==0 || deedFilter==1 && plan.Industry || deedFilter==2 && plan.Facility ||
                        deedFilter==3 && LandIndustry.RequiresFeature(plan.kind)
                    let price=PlotPrice(landCity,p,plan.kind) where price>0
                    orderby LandIndustry.Feature(world,p)==plan.kind descending, plan.Facility descending,plan.kind,p.y,p.x
                    select (p,plan,price)).ToList();
        if (offers.Count==0) GUI.Label(area,"本城没有符合筛选条件的可售地块。",partySkin.strong);
        float w=(area.width-32)/2;
        landOffersScroll=GUI.BeginScrollView(area,landOffersScroll,new Rect(0,0,area.width-20,(offers.Count+1)/2*157));
        for (int i=0;i<offers.Count;i++)
        {
            var (p,plan,price)=offers[i];
            var b=landCity.buildings.Find(v=>v.Tile==p);
            float x=(i%2)*(w+10), y=(i/2)*157;
            bool bonus=plan.Industry && LandIndustry.Feature(world,p)==plan.kind && !LandIndustry.Special(plan.kind);
            partySkin.Panel(new Rect(x,y,w,149));
            RegisterArt(new Rect(x+6,y+6,95,90), (object)b ?? plan);
            GUI.Label(new Rect(x+103,y+12,w-112,26),$"{b?.Name??plan.names[0]}   ·   {(b==null?"新建":b.level+" 级转让")}",partySkin.heading);
            GUI.Label(new Rect(x+103,y+40,w-112,24),$"{LandIndustry.Description(world,p)}  ({p.x},{p.y})"+(bonus?"   主产量 +60%":""),partySkin.section);
            GUI.Label(new Rect(x+10,y+66,w-20,29),BuildingService(plan,b?.level??1),partySkin.body);
            GUI.Label(new Rect(x+20,y+100,180,34),plan.Facility?"功能建筑":$"每 {LandIndustry.Period(plan.kind)} 回合一批",partySkin.body);
            bool enabled=GUI.enabled;
            GUI.enabled=enabled && gold>=price;
            bool buy=partySkin.Button(new Rect(x+w-225,y+96,208,40),$"购置   ·   {price:N0} 金币",true);
            GUI.enabled=enabled;
            if (buy && AcquirePlot(landCity,p,plan.kind))
            {
                estateMessage=$"已购入 {(b?.Name??plan.names[0])}";
                buyingLand=false;
                farmScroll=new Vector2(industries.Count*500,0);
                cityLandScroll=harvestScroll=Vector2.zero;
                break;
            }
        }
        GUI.EndScrollView();
    }
}
