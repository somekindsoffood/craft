using System.Collections.Generic;
using UnityEngine;
using K = CityBuildingKind;

public sealed partial class GamePlaceholder
{
    // 仅保留固定世界奇观。临时地点不再占用地区建设用地。
    private void InitializeDistrictLandmarks()
    {
        siteRandom = new System.Random(settings.seed ^ 0x31d78fa);
        var used = new HashSet<int>();
        foreach (var kind in new[]{ SiteKind.Observatory, SiteKind.Abyss, SiteKind.Gate, SiteKind.Gate })
        {
            var choices = new List<int>();
            for (int i=0; i<world.regionOwner.Length; i++)
            {
                int r = world.regionOwner[i];
                if (r < 0 || !AdventureSite.TerrainFor(kind).Allows(world.terrain[i])) continue;
                var tile = new Vector2Int(i % world.width,i / world.width);
                if (!world.locations.Exists(l => l.tile == tile)) choices.Add(i);
            }
            if (choices.Count == 0) continue;
            bool Rare(int i) => LandIndustry.Feature(world,new Vector2Int(i%world.width,i/world.width))
                is CityBuildingKind kind && LandIndustry.RequiresFeature(kind);
            if (choices.Exists(i=>!Rare(i))) choices.RemoveAll(Rare);
            if (choices.Exists(i => !used.Contains(world.regionOwner[i])))
                choices.RemoveAll(i => used.Contains(world.regionOwner[i]));
            int index = choices[siteRandom.Next(choices.Count)];
            used.Add(world.regionOwner[index]);
            AddSite(kind,0,new Vector2Int(index % world.width,index / world.width));
        }
    }

    private Vector2Int? selectedPlot;
    private Vector2 plotClickOffset;

    // 悬浮提示与点击选择分别计时和绘制，提示不占用地图的输入区域。
    private const double PlotHoverDelay = .65;
    private Vector2Int? hoverPlot;
    private Vector2 hoverPosition;
    private double hoverSince;
    private Rect hoverMap;
    private Rect plotHintRect;

    private bool PlotHintReady(Vector2Int? tile, Vector2 mouse, Rect map, double now)
    {
        plotHintRect = default;
        if (!tile.HasValue || tile != hoverPlot || hoverMap != map || (mouse - hoverPosition).sqrMagnitude > 16)
        {
            hoverPlot = tile;
            hoverPosition = mouse;
            hoverMap = map;
            hoverSince = now;
            return false;
        }
        return now - hoverSince >= PlotHoverDelay;
    }

    private void DrawMapHover(Rect viewport, Vector2 mouse)
    {
        if (Event.current.type != EventType.Repaint) return;
        var map = GetMapRect(viewport);
        Vector2 local = mouse - viewport.position;
        Vector2Int? candidate = null;
        if (!dragging && !MapOverlayOpen && !blueprintUpgradeOpen && activeBottomTab < 0 &&
            (Application.isFocused || !Application.isPlaying) &&
            GUI.enabled && GUIUtility.hotControl == 0 && viewport.Contains(mouse) &&
            !PointerOverMapNavigation(viewport,mouse) && !mapInfoRect.Contains(mouse) && !OverGroupedMarker(local))
        {
            var tile = TileAtMapPoint(ScreenToMapPoint(local,map));
            if (Explored(tile) && InsideSiteTile(local - TileToMapPoint(tile,map),map) &&
                !(mapInfoRect.width > 0 && selectedLocation?.tile == tile))
                candidate = tile;
        }
        if (PlotHintReady(candidate,mouse,map,Time.realtimeSinceStartupAsDouble))
            DrawPlotInfo(viewport,mouse,candidate.Value);
    }

    private readonly Dictionary<CityBuildingKind,Texture2D> featureIcons = new();
    private readonly HexTileArt hexTiles = new();
    private TerrainType GroundAt(Vector2Int tile) => world.terrain[tile.y*world.width+tile.x];
    private readonly List<(Vector2Int tile,CityBuildingKind kind,bool occupied)> plotFeatures = new();

    private bool IsFoundation(WorldLocation location)
    {
        if (IsEstatePlot(location))
            foreach (var account in industries)
                if (account.building==location.building) return account.foundation;
        return false;
    }

    private Texture2D FeatureIcon(CityBuildingKind kind)
    {
        if (!featureIcons.TryGetValue(kind,out var icon))
            featureIcons[kind] = icon = Resources.Load<Texture2D>($"Images/plot/Landmarks/Feature_{kind}");
        return icon;
    }


    private void CollectPlotFeatures(HashSet<int> occupied)
    {
        plotFeatures.Clear();
        for (int i = 0; i < world.regionOwner.Length; i++)
        {
            if (world.regionOwner[i] < 0) continue;
            var tile = new Vector2Int(i % world.width, i / world.width);
            if (!Explored(tile) || LandIndustry.Feature(world,tile) is not CityBuildingKind kind) continue;
            plotFeatures.Add((tile,kind,!occupied.Add(i)));
        }
    }


    private void DrawPlotFeatures(Rect map,Rect viewport,bool overview)
    {
        float scale = map.width / world.texture.width;
        foreach (var (tile,kind,occupied) in plotFeatures)
        {
            if (occupied ? overview : drawing3D) continue;
            var center = TileToMapPoint(tile,map);
            float size=scale*ProceduralWorldGenerator.TerrainArtworkSize;
            var rect=occupied?PlotSymbolSlot(center,scale,false,true):AtCenter(center,size,size);
            if (!rect.Overlaps(viewport)) continue;
            if (occupied) GUI.DrawTexture(rect,FeatureIcon(kind),ScaleMode.ScaleToFit);
            else
            {
                GUI.DrawTexture(rect,hexTiles.Feature(kind,GroundAt(tile)));
                DrawArcaneProps(rect,kind,false,GroundAt(tile));
            }
            if (!overview && occupied && rect.Contains(Event.current.mousePosition))
                mapBadgeHint = LandIndustry.FeatureName(kind);
        }
    }

    private Rect PlotMarkerRect(Vector2 point,Rect map)
    {
        float scale=map.width/world.texture.width;
        return PixelRect(point.x-19*scale,point.y-14*scale,38*scale,31*scale);
    }

    private void DrawPlotMarkers(Rect map,Rect viewport)
    {
        if (Event.current.type != EventType.Repaint) return;
        DrawPlotFeatures(map,viewport,false);
        float scale = map.width / world.texture.width;
        foreach (var board in districtEvents.cities)
        {
            if (!Visible(board.city.tile)) continue;
            var point = TileToMapPoint(board.city.tile,map);
            if (viewport.Contains(point)) DrawDistrictResources(board,point,scale);
        }
    }

    private Texture2D selectionMask;
    private Rect selectionArea;
    private readonly List<Vector2Int> highlightedPlots = new();
    private int highlightedRegion = -1;
    private int highlightedCount;

    private void DrawPlotSelection(Rect map) => DrawPlotSelection(map,selectedPlot);

    private void DrawPlotSelection(Rect map,Vector2Int? selection)
    {
        if (selection is not Vector2Int tile || !Explored(tile)) return;
        int region=world.regionOwner[tile.y*world.width+tile.x];
        highlightedPlots.Clear();
        if (region<0) highlightedPlots.Add(tile);
        else
            foreach (var p in ProceduralWorldGenerator.Plots(world,world.regionCities[region]))
                if (Explored(p)) highlightedPlots.Add(p);
        if (region>=0 && (!selectionMask || highlightedRegion!=region || highlightedCount!=highlightedPlots.Count))
        {
            BuildSelectionMask();
            highlightedRegion=region;
            highlightedCount=highlightedPlots.Count;
        }
        float scale=map.width/world.texture.width;
        if (region>=0)
        {
            Vector2 origin=MapPointToScreen(new Vector2(selectionArea.xMin,selectionArea.yMax),map);
            GUI.DrawTexture(new Rect(origin,selectionArea.size*scale),selectionMask);
        }
        EnsureDistrictHex();
        Vector2 center=TileToMapPoint(tile,map);
        Vector2 extent=new Vector2(RegionCorners[0].x,ProceduralWorldGenerator.HexVerticalRadius)*scale;
        GUI.DrawTexture(new Rect(center-extent,extent*2),districtHex,ScaleMode.StretchToFill,true,0,
            new Color32(255,235,155,71),0f,0f);
    }

    // 一次栅格化整片领地，只在外缘做柔光。格子共边处没有重复描线或旋转矩形的接头。
    private void BuildSelectionMask()
    {
        Vector2 min=TileCenter(highlightedPlots[0]),max=min;
        foreach (var p in highlightedPlots)
        {
            min=Vector2.Min(min,TileCenter(p));
            max=Vector2.Max(max,TileCenter(p));
        }
        const int resolution=3;
        const int halfHeight=(int)ProceduralWorldGenerator.HexVerticalRadius*resolution;
        const int glow=3*resolution;
        Vector2 pad=new(34,21);
        selectionArea=Rect.MinMaxRect(min.x-pad.x,min.y-pad.y,max.x+pad.x,max.y+pad.y);
        int w=(int)selectionArea.width*resolution,h=(int)selectionArea.height*resolution;
        var coverage=new bool[w*h];
        foreach (var p in highlightedPlots)
        {
            var c=(TileCenter(p)-selectionArea.min)*resolution;
            for (int y=-halfHeight;y<halfHeight;y++)
            {
                float v=Mathf.Abs(y+.5f)/halfHeight;
                int dx=Mathf.RoundToInt(ProceduralWorldGenerator.HexHorizontalStep*resolution*(2-v)/3);
                System.Array.Fill(coverage,true,((int)c.y+y)*w+(int)c.x-dx,2*dx);
            }
        }
        // 仅沿领地外边计算到真实线段的距离。外侧也保留半透明像素，凹角和共边不会重复加亮。
        var pixels=new Color32[w*h];
        for (int i=0;i<pixels.Length;i++)
            pixels[i]=new Color32(255,222,126,coverage[i] ? (byte)29 : (byte)0);
        var cells=new HashSet<Vector2Int>(highlightedPlots);
        foreach (var p in highlightedPlots)
        {
            var c=(TileCenter(p)-selectionArea.min)*resolution;
            var neighbors=ProceduralWorldGenerator.GetRegionNeighbors(p.x);
            for (int s=0;s<6;s++)
            {
                if (cells.Contains(p+neighbors[s])) continue;
                Vector2 Vertex(int k) => c+new Vector2(RegionCorners[k].x,-RegionCorners[k].y)*resolution;
                var a=Vertex(s);
                var b=Vertex((s+1)%6);
                var delta=b-a;
                float inv=1f/delta.sqrMagnitude;
                int x0=Mathf.FloorToInt(Mathf.Min(a.x,b.x))-glow;
                int y0=Mathf.FloorToInt(Mathf.Min(a.y,b.y))-glow;
                int x1=Mathf.CeilToInt(Mathf.Max(a.x,b.x))+glow;
                int y1=Mathf.CeilToInt(Mathf.Max(a.y,b.y))+glow;
                for(int y=y0;y<y1;y++)
                for(int x=x0;x<x1;x++)
                {
                    int i=y*w+x;
                    Vector2 v=new Vector2(x+.5f,y+.5f)-a;
                    float distance=(v-delta*Mathf.Clamp01(Vector2.Dot(v,delta)*inv)).magnitude;
                    float d=(coverage[i] ? distance : -distance)/resolution;
                    float edge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.52f,.52f,d));
                    float opacity=edge*(29+185*Mathf.SmoothStep(1,0,d/3f));
                    if (opacity>pixels[i].a) pixels[i].a=(byte)(opacity+.5f);
                }
            }
        }
        if (!selectionMask)
            selectionMask=new Texture2D(w,h,TextureFormat.RGBA32,true)
                {wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
        else if (selectionMask.width!=w || selectionMask.height!=h) selectionMask.Reinitialize(w,h);
        selectionMask.SetPixels32(pixels);
        selectionMask.Apply(true,false);
    }

    // 采集点坐标属于城内事件图。大地图在城市下方按资源种类汇总，详情列出每一处。
    private void DrawDistrictResources(CityAgenda board,Vector2 center,float scale)
    {
        int mask=0,count=0;
        foreach (var entry in board.entries)
        {
            if (entry.done || entry.kind != DistrictKind.Resource || entry.Node?.Definition is not { } def) continue;
            int bit = 1 << (int)def.resourceType;
            if ((mask & bit) == 0) { mask |= bit; count++; }
        }
        if (count == 0) return;
        float size = Mathf.Min(21,scale * Mathf.Min(36f/count,10));
        var strip = PixelRect(center.x-size*count/2-2,center.y+12*scale-size/2,size*count+4,size+2);
        PartySkin.Fill(strip,new Color32(37,29,21,214),5);
        float x=strip.x+2;
        for (int i=0;mask!=0;i++,mask>>=1)
        {
            if ((mask&1)==0) continue;
            var item = new Rect(x,strip.y+1,size,size);
            var icon = LocationLayer(WorldLocationType.Gathering,i) ?? gatheringTexture;
            GUI.DrawTexture(PartySkin.Inset(item,-size*.36f),icon,ScaleMode.ScaleToFit);
            if (item.Contains(Event.current.mousePosition))
                mapBadgeHint = GatheringLocationSystem.ResourceLabel((GatheringResourceType)i)+"采集点";
            x += size;
        }
    }

    private static Rect PlacePlotCard(Rect area,Vector2 anchor,float width,float height)
    {
        const float offset=18;
        Rect card=PlaceMapInfo(area,anchor,offset,width,height);
        if (anchor.y+offset+card.height<=area.yMax) card.y=anchor.y+offset;
        else if (anchor.y-offset-card.height>=area.yMin) card.y=anchor.y-offset-card.height;
        return card;
    }

    private void DrawPlotInfo(Rect viewport,Vector2 anchor,Vector2Int tile)
    {
        int index=tile.y*world.width+tile.x;
        int region=world.regionOwner?[index] ?? -1;
        var city = region >= 0 ? world.regionCities[region] : null;
        var place = Visible(tile) ? world.locations.Find(l=>l.tile==tile) : null;
        var feature = DistrictMode ? LandIndustry.Feature(world,tile) : null;
        string title=DistrictMode ? LandIndustry.Description(world,tile) : CityBuildingPlan.TerrainNames[(int)world.terrain[index]];
        string district=city == null ? "无所属地区" : Visible(city.tile) ? city.name+"领" :
            lastSeen.TryGetValue(city.tile,out var known) ? known.name+"领" : "所属地区未探明";
        string detail = $"地块 ({tile.x}, {tile.y})   ·   {district}";
        Texture2D icon = feature.HasValue ? FeatureIcon(feature.Value) : null;
        if (!Visible(tile))
            detail += lastSeen.TryGetValue(tile,out var intel) ? $"\n上次侦察  ·  {intel.name}" : "\n当前视野外";
        else if (place?.type==WorldLocationType.OwnedPlot)
            detail += "\n玩家空地  ·  可在领地地图建设";
        else if (place?.construction is CityProject project)
        {
            icon = BuildingIcon(ConstructionIcon);
            detail += $"\n{project.Title}\n{project.Status(WorldDays)}";
        }
        else if (place?.building is CityBuilding building)
        {
            var ledger = IsEstatePlot(place) ? industries.Find(a=>a.building==building) : null;
            bool foundation = ledger?.foundation == true;
            icon = BuildingIcon(foundation ? ConstructionIcon : building);
            detail += $"\n{building.Name}  ·  {(foundation ? "施工中" : building.level+" 级")}  ·  {(ledger==null ? "领主建筑" : "玩家产业")}";
            detail += "\n" + building.Plan.service;
            if (ledger?.work > 0) detail += $"\n{(foundation ? "建造" : "升级")}还需 {ledger.work} 回合";
            else if (ledger != null && building.Plan.Industry)
                detail += $"\n下批产出还需 {ledger.cooldown} 回合";
            if (!foundation && building.Plan.Industry && feature == building.kind && !LandIndustry.RequiresFeature(building.kind)) detail += "\n主产量 +60%";
        }
        else if (place != null)
        {
            icon = LocationIcon(place);
            detail += "\n"+place.name;
            if (place.site!=null) detail += "\n"+SiteStatus(place.site);
        }
        else if (feature is CityBuildingKind kind)
        {
            var plan = CityBuildingPlan.All[(int)kind];
            detail += $"\n适建  ·  {plan.names[0]}" + (LandIndustry.RequiresFeature(kind) ? "（专属地块）" : "（主产量 +60%）");
            detail += "\n"+plan.service;
        }
        else if (DistrictMode && city!=null)
        {
            int n=0;
            foreach(var plan in CityBuildingPlan.All)
                if (plan.Available(true) && LandIndustry.Allows(world,plan,tile)) n++;
            detail += $"\n空地  ·  地形适合 {n} 种建筑";
        }
        var area = PartySkin.Inset(viewport,10);
        area.yMax = bottomNavigationHitRect.yMin-6;
        float width = Mathf.Min(area.width,354f);
        var notes = new GUIContent(detail);
        float h = partySkin.body.CalcHeight(notes,width-38);
        var r = PlacePlotCard(area,anchor,width,h+75);
        if (mapInfoRect.width > 0 && r.Overlaps(mapInfoRect)) return;
        plotHintRect=r;
        partySkin.HoverPaper(r);
        float left=r.x+22;
        if (icon!=null)
        {
            GUI.DrawTexture(new Rect(left,r.y+5,44,44),icon,ScaleMode.ScaleToFit);
            left+=53;
        }
        GUI.Label(new Rect(left,r.y+12,r.xMax-left-12,29),title,partySkin.section);
        PartySkin.Fill(new Rect(r.x+22,r.y+51,width-38,1),PartySkin.Rule);
        GUI.Label(new Rect(r.x+22,r.y+59,width-38,h),notes,partySkin.body);
    }

    private string DistrictTerrain(WorldLocation city)
    {
        var counts=new int[CityBuildingPlan.TerrainNames.Length];
        foreach (var p in ProceduralWorldGenerator.Plots(world,city))
            if (Explored(p)) counts[(int)world.terrain[p.y*world.width+p.x]]++;
        var parts=new List<string>();
        for(int i=0;i<counts.Length;i++)
            if(counts[i]>0) parts.Add(CityBuildingPlan.TerrainNames[i]+counts[i]);
        return string.Join("  ",parts);
    }

    private string DistrictStatus(WorldLocation city)
    {
        int size=0, free=0;
        foreach (var p in ProceduralWorldGenerator.Plots(world,city))
        {
            size++;
            if (!world.locations.Exists(l => l.tile==p) && city.project?.Tile!=p) free++;
        }
        return $"地区 {size} 格    空地 {free} 格    接壤 {ProceduralWorldGenerator.AdjacentDistricts(world,city).Count} 城";
    }

    private int VacantPlots(WorldLocation city, CityBuildingPlan plan)
    {
        int count=0;
        foreach (var p in ProceduralWorldGenerator.Plots(world,city))
            if (city.project?.Tile!=p && CityBuilding.CanPlace(world,city,plan,p)) count++;
        return count;
    }

    private Texture2D districtHex,holdingOutline;
    private static readonly Vector2[] RegionCorners =
    {
        new(29.3333f,0),new(14.6667f,-17),new(-14.6667f,-17),
        new(-29.3333f,0),new(-14.6667f,17),new(14.6667f,17)
    };

    private void EnsureDistrictHex()
    {
        if (districtHex == null)
        {
            const int w=352,h=204;
            districtHex=new Texture2D(w,h,TextureFormat.RGBA32,true)
                {wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
            var pixels=new Color32[w*h];
            var frame=new Color32[w*h];
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                float dx=Mathf.Abs(x+.5f-w*.5f),dy=Mathf.Abs(y+.5f-h*.5f);
                float inset=Mathf.Min(h*.5f-dy,(w*.5f-dx)*.76f-dy*.655f);
                float alpha=Mathf.SmoothStep(0,1,(inset+1f)/4f);
                pixels[y*w+x]=new Color32(255,255,255,(byte)(255*alpha+.5f));
                var rim=Color.Lerp(PartySkin.Gold,HoldingJade,Mathf.SmoothStep(0,1,(Mathf.Abs(inset-5)-2)*.65f));
                rim.a=alpha*(1-Mathf.SmoothStep(0,1,(inset-8)*.35f));
                frame[y*w+x]=rim;
            }
            holdingOutline=new Texture2D(w,h,TextureFormat.RGBA32,true)
                {wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
            holdingOutline.SetPixels32(frame);
            holdingOutline.Apply(true,true);
            districtHex.SetPixels32(pixels);
            districtHex.Apply(true,true);
        }
    }

    private static void DrawPlotEdge(Vector2 center,int side,float scale,Color tint,float width)
    {
        Vector2 a = center + RegionCorners[side]*scale;
        Vector2 delta = (RegionCorners[(side+1)%6]-RegionCorners[side])*scale;
        var original=GUI.matrix;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg,a);
        GUI.DrawTexture(new Rect(a.x-.5f,a.y-width*.5f,delta.magnitude+1,width),Texture2D.whiteTexture,
            ScaleMode.StretchToFill,true,0,tint,0f,0f);
        GUI.matrix=original;
    }

    // 政治边界只出现在地区总览，相邻地区共用同一条边。
    private void DrawDistrictOverlay(Rect map)
    {
        if (Event.current.type != EventType.Repaint) return;
        EnsureDistrictHex();
        float scale=map.width/world.texture.width;
        for (int i=0;i<world.regionOwner.Length;i++)
        {
            int r=world.regionOwner[i];
            if (r<0) continue;
            var p=new Vector2Int(i%world.width,i/world.width);
            if (!Explored(p)) continue;
            Vector2 center=TileToMapPoint(p,map);
            var city=world.regionCities[r];
            Color tint=Visible(city.tile) ? LocationFaction(city)?.color ?? Color.gray : Color.gray;
            bool active=r==selectedRegionIndex;
            Color fill=active ? new Color(1,.83f,.32f,.35f) : new Color(tint.r,tint.g,tint.b,.13f);
            GUI.DrawTexture(new Rect(center.x-29.3333f*scale,center.y-17*scale,58.6667f*scale,34*scale),
                districtHex,ScaleMode.StretchToFill,true,0,fill,0f,0f);
            var neighbors=ProceduralWorldGenerator.GetRegionNeighbors(p.x);
            for (int s=0;s<6;s++)
            {
                Vector2Int n=p+neighbors[s];
                if ((uint)n.x >= world.width || (uint)n.y >= world.height) continue;
                int other=world.regionOwner[n.y*world.width+n.x];
                if (other==r || (!active && (other<0 || other==selectedRegionIndex || other<r))) continue;
                DrawPlotEdge(center,s,scale,active ? new Color(1,.89f,.44f) : new Color(.14f,.12f,.08f,.65f),active ? 2f : 1f);
            }
        }
    }
}
