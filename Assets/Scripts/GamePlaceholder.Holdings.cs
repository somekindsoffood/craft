using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    // 领地与行军共用真实世界和视野，但各自保存镜头，选地不会移动队伍。
    private Vector2 holdingCenter, developScroll;
    private float holdingScale;
    private bool holdingSummary, draggingHoldings;
    private WorldLocation focusedHolding;
    private Vector2Int? holdingPlot;

    private void ClearHoldingSelection()
    {
        holdingPlot=null;
        focusedHolding=null;
    }
    private static readonly Color HoldingJade=new Color32(22,108,100,255);

    private void ResetHoldingView()
    {
        harvestReceipt=null;
        holdingSummary=estateConstruction=buyingLand=draggingHoldings=false;
        estateMessage=null;
        ClearHoldingSelection();
        landCity=cityInterfaceLocation;
        holdingCenter=TileCenter((playerTeams.BaseCity??cityInterfaceLocation).tile);
        holdingScale=2.6f;
    }

    private bool BackFromHoldings()
    {
        if(harvestReceipt!=null) { harvestReceipt=null; return true; }
        if(estateConstruction) estateConstruction=false;
        else if(holdingSummary) holdingSummary=false;
        else if(holdingPlot.HasValue || focusedHolding!=null) ClearHoldingSelection();
        else return false;
        estateMessage=null;
        return true;
    }

    private void DrawHoldings(Rect rect)
    {
        if(harvestReceipt!=null)
        {
            bool enabled=GUI.enabled;
            GUI.enabled=false;
            DrawHoldingPage(rect);
            GUI.enabled=enabled;
            craftTip=null;
            DrawHarvestReceipt(rect);
            return;
        }
        DrawHoldingPage(rect);
    }

    private void DrawHoldingPage(Rect rect)
    {
        var area=rect;
        area.yMax-=60;
        if(estateConstruction || holdingSummary)
        {
            partySkin.Panel(area,true);
            if(estateConstruction)
            {
                area.yMin-=87;
                DrawConstructionPanel(area);
            }
            else DrawPlayerEstate(area);
        }
        else DrawHoldingWorld(area);

        var bar=new Rect(rect.x,rect.yMax-54,rect.width,54);
        ShopFill(bar,Walnut,7);
        TownBagShortcut(new Rect(bar.x+6,bar.y+2,50,50));
        BudgetShortcut(new Rect(bar.x+62,bar.y+4,164,46));
        float x=bar.x+231,y=bar.y+7;
        if(partySkin.Button(new Rect(x,y,100,40),"地图",!holdingSummary && !estateConstruction))
        {
            holdingSummary=estateConstruction=false;
            estateMessage=null;
        }
        if(partySkin.Button(new Rect(x+106,y,100,40),"简略",holdingSummary))
        {
            holdingSummary=true;
            estateConstruction=buyingLand=false;
            estateMessage=null;
        }
        if(partySkin.Button(new Rect(x+212,y,158,40),"城内建设与奇观",estateConstruction))
        {
            estateConstruction=true;
            holdingSummary=false;
        }
        if(estateConstruction || holdingSummary) return;

        if(partySkin.Button(new Rect(x+397,y,87,40),"全图"))
        {
            holdingCenter=new Vector2(world.texture.width,world.texture.height)*.5f;
            holdingScale=HoldingFit(area);
            ClearHoldingSelection();
            estateMessage=null;
        }
        if(partySkin.Button(new Rect(x+490,y,102,40),"定位领地"))
        {
            var owned=world.locations.Where(PlayerHolding).ToList();
            if(owned.Count>0)
            {
                focusedHolding=owned[(owned.IndexOf(focusedHolding)+1)%owned.Count];
                holdingPlot=focusedHolding.tile;
                holdingCenter=TileCenter(focusedHolding.tile);
                holdingScale=2.6f;
                developScroll=Vector2.zero;
                estateMessage=null;
            }
        }
        if(partySkin.Button(new Rect(x+598,y,120,40),"世界地图")) CloseCityInterface();
        int ready=industries.Sum(a=>a.stock.Sum(s=>s.quantity));
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && ready>0;
        if(partySkin.Button(new Rect(bar.xMax-206,y,198,40),$"一键收获   ·   {ready:N0}",true,true))
            CollectHarvest();
        GUI.enabled=enabled;
    }

    private float HoldingFit(Rect view) =>
        Mathf.Min(view.width/world.texture.width,view.height/world.texture.height);

    private Rect HoldingMapRect(Rect view)
    {
        var pixels=new Vector2(world.texture.width,world.texture.height);
        holdingScale=Mathf.Clamp(holdingScale,HoldingFit(view),Mathf.Max(4,HoldingFit(view)));
        var half=Vector2.Min(pixels*.5f,view.size/(2*holdingScale));
        holdingCenter=Vector2.Max(half,Vector2.Min(pixels-half,holdingCenter));
        var center=new Vector2(holdingCenter.x,pixels.y-holdingCenter.y);
        return new Rect(view.center-center*holdingScale,pixels*holdingScale);
    }

    private void HoldingInput(Rect view,Rect map,Rect card)
    {
        var e=Event.current;
        var mouse=e.mousePosition;
        if(e.rawType==EventType.MouseUp) draggingHoldings=false;
        if(!GUI.enabled || !view.Contains(mouse) || focusedHolding!=null && card.Contains(mouse)) return;
        if(e.type==EventType.ScrollWheel)
        {
            var anchor=ScreenToMapPoint(mouse,map);
            holdingScale=Mathf.Clamp(holdingScale*Mathf.Pow(1.1f,-e.delta.y),HoldingFit(view),4f);
            holdingCenter+=anchor-ScreenToMapPoint(mouse,HoldingMapRect(view));
            e.Use();
        }
        else if(e.type==EventType.MouseDown && (e.button==1 || e.button==2))
        {
            draggingHoldings=true;
            e.Use();
        }
        else if(e.type==EventType.MouseDrag && draggingHoldings)
        {
            holdingCenter+=new Vector2(-e.delta.x,e.delta.y)/holdingScale;
            e.Use();
        }
        else if(e.type==EventType.MouseDown && e.button==0)
        {
            var tile=TileAtMapPoint(ScreenToMapPoint(mouse,map));
            holdingPlot=map.Contains(mouse) && Explored(tile) && InsideSiteTile(mouse-TileToMapPoint(tile,map),map)
                ? tile : null;
            focusedHolding=holdingPlot.HasValue ? world.locations.Find(l=>l.tile==tile && PlayerHolding(l)) : null;
            developScroll=Vector2.zero;
            estateMessage=null;
            if(focusedHolding?.building!=null)
            {
                var account=industries.Find(a=>a.building==focusedHolding.building);
                if(account?.stock.Count>0) CollectHarvest(account);
            }
            e.Use();
        }
    }

    private void DrawHoldingWorld(Rect area)
    {
        GUI.BeginGroup(area);
        var view=new Rect(Vector2.zero,area.size);
        var map=HoldingMapRect(view);
        var card=new Rect(view.xMax-398,12,386,Mathf.Min(view.height-76,focusedHolding?.building==null?510:420));
        // 根据选中地块所在的一侧放置操作卡，避免挡住靠右的建筑和收获标记。
        if(focusedHolding!=null && TileToMapPoint(focusedHolding.tile,map).x>card.x-62)
            card.x=12;
        HoldingInput(view,map,card);
        if(Event.current.type==EventType.Repaint)
        {
            GUI.DrawTexture(view,mapBackdropTexture);
            DrawMapLayers(map,view,false);
            DrawDistrictBorders(map);
            DrawFog(map,view);
            DrawLastSeen(map,false,true);
            DrawPlotSelection(map,holdingPlot);
            foreach(var place in world.locations)
            {
                if(!Visible(place.tile) || place.type==WorldLocationType.OwnedPlot) continue;
                Vector2 point=TileToMapPoint(place.tile,map);
                var marker=PlotMarkerRect(point,map);
                if(!marker.Overlaps(view)) continue;
                var ledger=IsEstatePlot(place) ? industries.Find(a=>a.building==place.building) : null;
                int remaining=BuildingCountdown(place,ledger);
                if(place.site==null)
                {
                    DrawMapLocation(place,point,map,marker,showLevel:remaining==0);
                    if(!PlayerHolding(place)) DrawHoldingSymbols(place,point,holdingScale);
                }
                DrawPlotCountdown(point,holdingScale,remaining);
            }
            DrawPlotFeatures(map,view,false);
            DrawHoldingMarks(map,view,true);
        }
        if(focusedHolding!=null) DrawHoldingDetail(card,focusedHolding);
        string hint=estateMessage ?? "点击查看地区  ·  金边地块可建设或收获  ·  右键拖动  ·  滚轮缩放";
        var tip=new Rect(12,view.yMax-46,Mathf.Min(540,view.width-24),34);
        PartySkin.Fill(tip,new Color32(22,36,35,216),6);
        GUI.Label(tip,hint,partySkin.onJade);
        GUI.EndGroup();
    }

    // 每格的角标共用同一尺寸。上排为所有者、用途，下排为地块特产、当前操作。
    private static Rect PlotSymbolSlot(Vector2 center,float scale,bool right,bool bottom=false)
    {
        float size=Mathf.Clamp(13*scale,10,36);
        return AtCenter(center+new Vector2(right?15:-15,bottom?8:-8)*scale,size,size);
    }

    private void DrawHoldingSymbols(WorldLocation place,Vector2 center,float scale)
    {
        var owner=PlotSymbolSlot(center,scale,false);
        DrawFactionBanner(owner, PlayerHolding(place) ? FactionRegistry.Player : LocationFaction(place));
        var plan=place.building?.Plan ?? place.construction?.Plan;
        if(plan==null) return;
        var role=PlotSymbolSlot(center,scale,true);
        if(plan.Industry || plan.Economy || plan.kind==CityBuildingKind.MerchantFair)
            DrawPlotMark(role,PlotMark.Coins);
        else partySkin.DrawEmblem(role,plan.kind switch
        {
            CityBuildingKind.Barracks or CityBuildingKind.BorderPost or CityBuildingKind.FrontierFort or
                CityBuildingKind.SiteMercenaryCamp=>PartySkin.Emblem.Swords,
            CityBuildingKind.Hospice=>PartySkin.Emblem.Healing,
            CityBuildingKind.GeologyHall=>PartySkin.Emblem.Gem,
            CityBuildingKind.StarTower=>PartySkin.Emblem.Orb,
            _=>PartySkin.Emblem.Book
        });
        if(role.Contains(Event.current.mousePosition)) craftTip=place.name+"    ·    "+plan.service;
    }

    private void DrawHoldingMarks(Rect map,Rect view,bool manage)
    {
        if(Event.current.type!=EventType.Repaint) return;
        float scale=map.width/world.texture.width;
        foreach(var plot in world.locations)
        {
            if(!PlayerHolding(plot)) continue;
            var center=TileToMapPoint(plot.tile,map);
            if(!view.Contains(center)) continue;
            bool selected=manage && plot==focusedHolding;
            bool hover=manage && InsideSiteTile(Event.current.mousePosition-center,map);
            if(scale>.42f)
            {
                EnsureDistrictHex();
                var hex=AtCenter(center,RegionCorners[0].x*2*scale,ProceduralWorldGenerator.HexVerticalStep*scale);
                if(selected || hover)
                    GUI.DrawTexture(hex,districtHex,ScaleMode.StretchToFill,true,0,new Color(1,.86f,.45f,.24f),0,0);
                GUI.DrawTexture(hex,holdingOutline);
            }
            if(!manage)
            {
                DrawFactionBanner(PlotSymbolSlot(center,scale,false), FactionRegistry.Player);
                continue;
            }
            var a=plot.building!=null ? industries.Find(v=>v.building==plot.building) : null;
            DrawHoldingSymbols(plot,center,scale);
            if(a==null || a.stock.Count>0)
                partySkin.DrawEmblem(PlotSymbolSlot(center,scale,true,true),a==null?PartySkin.Emblem.Build:PartySkin.Emblem.Harvest);
            if(hover)
            {
                string action=a==null?"点击建设":a.stock.Count>0?$"点击收获 {a.stock.Sum(s=>s.quantity):N0} 份":
                    a.work>0?$"施工剩余 {a.work} 回合":"点击管理";
                craftTip=plot.name+"    ·    "+action;
            }
        }
    }

    private void DrawHoldingDetail(Rect card,WorldLocation place)
    {
        partySkin.Panel(card,true);
        var city=HoldingCity(place);
        GUI.Label(new Rect(card.x+16,card.y+8,card.width-68,36),
            city.name+"  ·  "+(place.building==null?"自有空地":"我的产业"),partySkin.heading);
        if(PageCloseButton(card)) { ClearHoldingSelection(); return; }
        var content=new Rect(card.x+10,card.y+47,card.width-20,card.height-56);
        if(place.building==null) { DrawDevelopmentList(content,place);return; }
        var a=industries.Find(v=>v.building==place.building);
        if(a==null) return;
        GUI.BeginGroup(content);
        int index=industries.TakeWhile(v=>v!=a).Count(v=>v.building.city==city);
        DrawIndustryCard(a,0,content.width,index);
        GUI.EndGroup();
    }

    private void DrawDevelopmentList(Rect area,WorldLocation place)
    {
        var feature=LandIndustry.Feature(world,place.tile);
        GUI.Label(new Rect(area.x,area.y,area.width,28),
            $"{LandIndustry.Description(world,place.tile)}   ({place.tile.x},{place.tile.y})    ·    工期 {CityProject.DaysForRank(1)} 回合",partySkin.center);
        area.yMin+=35;
        var plans=CityBuildingPlan.All.Where(p=>CanDevelop(place,p)).OrderByDescending(p=>p.kind==feature).ToList();
        if(plans.Count==0) { GUI.Label(area,"此处暂无可建造的建筑",partySkin.center);return; }
        float w=area.width-20;
        developScroll=GUI.BeginScrollView(area,developScroll,new Rect(0,0,w,plans.Count*99));
        for(int i=0;i<plans.Count;i++)
        {
            var plan=plans[i];
            float y=i*99;
            if(y+99<developScroll.y || y>developScroll.y+area.height) continue;
            int fee=EstateFee(plan,1);
            partySkin.Panel(new Rect(0,y,w,94));
            RegisterArt(new Rect(6,y+6,70,70), plan);
            bool bonus=plan.Industry && plan.kind==feature && !LandIndustry.Special(plan.kind);
            GUI.Label(new Rect(78,y+7,w-85,25),plan.names[0]+(bonus?" · 主产 +60%":""),partySkin.heading);
            GUI.Label(new Rect(78,y+32,w-85,22),BuildingService(plan,1),partySkin.hint);
            bool enabled=GUI.enabled;
            GUI.enabled=enabled && gold>=fee;
            bool build=partySkin.Button(new Rect(78,y+56,w-90,32),$"建造   ·   {fee:N0} 金币",true);
            GUI.enabled=enabled;
            if(build && DevelopPlot(place,plan))
            {
                estateMessage=$"{plan.names[0]} 已动工，{CityProject.DaysForRank(1)} 回合后完工";
                break;
            }
        }
        GUI.EndScrollView();
    }
}
