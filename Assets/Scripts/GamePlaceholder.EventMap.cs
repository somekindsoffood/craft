using System.Collections.Generic;
using UnityEngine;
using D = DistrictKind;
using T = TerrainType;

public sealed partial class GamePlaceholder
{
    private const int EventGridSize=10;
    private static Vector2Int IncidentTile(DistrictIncident e) => new(e.column,EventGridSize-1-e.row);
    private Vector2Int eventCityTile;
    private readonly Dictionary<DistrictOrder,Vector2Int> orderTiles = new();
    private GeneratedWorld eventTerrain;
    private MapScene3D eventScene;
    private WorldLocation eventMapCity;
    private Material eventOverlay;
    private Material EventOverlay => eventOverlay ??= new Material(Resources.Load<Shader>("UI/EventOverlay"));
    private readonly List<(Vector2Int tile, MapModel model)> eventModels = new();

    private void ReleaseEventMap()
    {
        eventScene?.Dispose();
        eventScene=null;
        if (eventTerrain!=null && eventTerrain.groundTexture) Destroy(eventTerrain.groundTexture);
        eventTerrain=null;
        eventMapCity=null;
        orderTiles.Clear();
        if(eventOverlay) Destroy(eventOverlay);
        eventOverlay=null;
    }

    private void PrepareEventTerrain(WorldLocation city)
    {
        if (eventTerrain!=null && eventMapCity==city) return;
        ReleaseEventMap();
        eventMapCity=city;
        int seed=unchecked(settings.seed ^ city.tile.x*73856093 ^ city.tile.y*19349663);
        eventTerrain=ProceduralWorldGenerator.CreateDistrictGrid(EventGridSize,EventGridSize,0,seed);
        // 事件坐标独立于世界坐标。沿用本城气候，固定山林分布，换回合只更新地点。
        T climate=GroundAt(city.tile) switch
        {
            T.Snow or T.SnowHills or T.SnowMountains=>T.Snow,
            T.Desert or T.DesertHills or T.Oasis=>T.Desert,
            _=>T.Plains
        };
        float ox=(seed&255)*.39f, oy=((seed>>8)&255)*.41f;
        for(int y=0;y<eventTerrain.height;y++)
        for(int x=0;x<eventTerrain.width;x++)
        {
            float ridge=Mathf.PerlinNoise(ox+x*.19f,oy+y*.23f);
            bool border=y==0 || y==eventTerrain.height-1 || x==0 || x==eventTerrain.width-1;
            bool open=!border && (x+y*3)%4==0;
            T terrain=climate;
            if(!open)
            {
                if(border && ridge>.604f) terrain=climate==T.Snow?T.SnowMountains:T.Mountains;
                else if(ridge>.582f) terrain=climate switch
                {
                    T.Snow=>T.SnowHills, T.Desert=>T.DesertHills,
                    _=>ridge>.667f?T.Forest:T.Hills
                };
                else if(ridge<.307f && climate==T.Plains) terrain=border?T.Forest:
                    (x*37+y*17)%7==0?T.Garden:T.Plains;
                else if(border && ridge<.343f && climate==T.Desert) terrain=T.Oasis;
            }
            eventTerrain.terrain[y*eventTerrain.width+x]=terrain;
        }
    }

    private static MapModel IncidentModel(DistrictIncident e) => e.kind switch
    {
        D.Resource => MapModel.Gather(e.Node.Definition.resourceType),
        D.Dungeon => MapModel.Dungeon(e.theme),
        D.Visit => MapModel.Site(e.Visit.site.kind),
        D.War => MapModel.City(e.targetCity.race),
        D.Camp => MapModel.Camp(e.guards.camp.definition.race),
        _ => default
    };

    private Texture2D IncidentArt(MapModel model,T ground) => model.shape switch
    {
        MapModel.Shape.City => hexTiles.City((SettlementRace)model.id,ground),
        MapModel.Shape.Gather => hexTiles.Gather((GatheringResourceType)model.id,ground),
        MapModel.Shape.Dungeon => DungeonArt((DungeonTheme)model.id),
        MapModel.Shape.Site => hexTiles.Site((SiteKind)model.id,ground),
        MapModel.Shape.Camp => hexTiles.Camp((UnitRace)model.id,ground),
        _ => null
    };

    private readonly struct EventView
    {
        internal readonly Rect area,map;
        internal readonly Vector2 pixels;
        internal readonly float scale;
        internal float Row => ProceduralWorldGenerator.HexVerticalStep*scale;
        internal Vector2 Center(Vector2Int tile) => PixelToScreen(TileCenter(tile),map,pixels);
        internal EventView(Rect area,GeneratedWorld terrain)
        {
            this.area=area;
            pixels=ProceduralWorldGenerator.MapPixels(terrain);
            scale=Mathf.Min(area.width/pixels.x,area.height/pixels.y);
            map=new Rect(area.center-pixels*(scale*.5f),pixels*scale);
        }
    }

    private Rect EventArea(Rect rect)
    {
        PrepareEventTerrain(cityInterfaceLocation);
        return new EventView(rect,eventTerrain).map;
    }

    private void DrawEventTerrain(EventView view,CityAgenda board)
    {
        if (Event.current.type!=EventType.Repaint) return;
        eventModels.Clear();
        eventModels.Add((eventCityTile,MapModel.City(board.city.race)));
        foreach(var entry in board.entries)
        {
            if(entry.done) continue;
            var model=IncidentModel(entry);
            if(model.HasModel) eventModels.Add((IncidentTile(entry),model));
        }
        // 单独持有本页的渲染缓存，避免污染大地图的可见性、模型和选区。
        if(MapScene3D.Enabled)
        {
            eventScene??=new MapScene3D(eventTerrain);
            eventScene.Begin();
            foreach(var (tile,model) in eventModels) eventScene.Place(tile,model);
            if(eventScene.Draw(view.map,view.area)) return;
        }
        if(!eventTerrain.groundTexture)
            eventTerrain.groundTexture=ProceduralWorldGenerator.RenderGround(eventTerrain,(int)view.pixels.x,(int)view.pixels.y);
        eventTerrain.foreground.Clear();
        foreach(var (tile,_) in eventModels)
            eventTerrain.foreground.Add(tile.y*eventTerrain.width+tile.x);
        GUI.DrawTexture(view.map,eventTerrain.groundTexture,ScaleMode.StretchToFill,false);
        DrawHighResolutionTerrain(eventTerrain,view.map,view.area);
        float size=ProceduralWorldGenerator.TerrainArtworkSize*view.scale;
        foreach(var (tile,model) in eventModels)
        {
            T ground=eventTerrain.terrain[tile.y*eventTerrain.width+tile.x];
            var art=IncidentArt(model,ground);
            if(model.shape==MapModel.Shape.Dungeon)
                GUI.DrawTexture(AtCenter(view.Center(tile)-Vector2.up*view.Row*.11f,view.Row*1.14f,view.Row*1.14f),art);
            else if(art) GUI.DrawTexture(new Rect(view.Center(tile)-Vector2.one*(size*.5f),Vector2.one*size),art);
        }
    }

    private void PositionOrders(CityAgenda board)
    {
        orderTiles.Clear();
        foreach(var order in board.orders)
        {
            var e=order.goal;
            if(e.done) continue;
            // 奇偶列错开半格，先找和目标等高的空位。满行时按实际两点连线画弧线。
            int y=IncidentTile(e).y, best=-1, score=int.MaxValue;
            for(int x=0;x<EventGridSize/2;x++)
            {
                if(orderTiles.ContainsValue(new Vector2Int(x,y))) continue;
                int d=((x^e.column)&1)*10+Mathf.Abs(x-2);
                if(d<score) { score=d; best=x; }
            }
            if(best>=0) orderTiles[order]=new Vector2Int(best,y);
        }
        // 城堡下方还有一行可点击的驻军记录，不能占用肖像或箭头起点。
        int bestScore=int.MaxValue;
        for(int y=1;y<EventGridSize-1;y++)
        {
            var tile=new Vector2Int(1,y);
            int score=Mathf.Abs(y-3);
            foreach(var pos in orderTiles.Values)
            {
                float dy=pos.y-y+((pos.x&1)-1)*.5f;
                if(dy>=-1.5f && dy<=.5f && pos.x<=2) score+=10;
                if(pos==tile) score+=100;
            }
            if(score<bestScore) { bestScore=score;eventCityTile=tile; }
        }
    }

    // 通过每个格心在弧线上的高度评估遮挡，优先走短弧，目标前有其他图标时再绕开。
    private float OrderRise(Vector2 from,Vector2 to,EventView view,CityAgenda board,Vector2Int source)
    {
        float row=view.Row;
        float best=.32f,cost=float.MaxValue;
        for(int i=0;i<6;i++)
        {
            float rise=(.32f+.24f*(i/2))*(i%2==0 ? 1 : -1);
            var mid=(from.y+to.y)*.5f-row*rise;
            if(mid<40 || mid>view.area.height-12) continue;
            float score=Mathf.Abs(rise);
            float Penalty(Vector2 p)
            {
                float t=(p.x-from.x)/(to.x-from.x);
                if(t<=0 || t>=1) return 0;
                float y=Mathf.Lerp(from.y,to.y,t)-4*row*rise*t*(1-t);
                return Mathf.Max(0,.61f-Mathf.Abs(p.y-y)/row);
            }
            foreach(var e in board.entries)
                if(!e.done) score+=Penalty(view.Center(IncidentTile(e)))*6;
            foreach(var tile in orderTiles.Values)
                if(tile!=source) score+=Penalty(view.Center(tile)-Vector2.up*row*.14f)*6;
            if(score<cost) { cost=score;best=rise; }
            if(score<=.32f) break;
        }
        return best;
    }

    private void OrderArrow(Vector2 from,Vector2 to,float row,float rise,bool active)
    {
        if(Event.current.type!=EventType.Repaint || to.x<=from.x) return;
        var delta=(to-from)/row;
        var rect=new Rect(from.x-row*.08f,from.y-1.25f*row,to.x-from.x+row*.16f,2.5f*row);
        EventOverlay.SetVector("_Route",new Vector4(delta.x,delta.y,rise,active?1:0));
        Graphics.DrawTexture(rect,Texture2D.whiteTexture,EventOverlay);
    }

    private static Rect AtCenter(Vector2 center,float w,float h) =>
        new(center.x-w*.5f,center.y-h*.5f,w,h);

    private void EventPortrait(Rect frame,Texture2D portrait)
    {
        if(Event.current.type!=EventType.Repaint) return;
        if(!portrait) { partySkin.DrawEmblem(frame,PartySkin.Emblem.Shield);return; }
        float ratio=(float)portrait.width/portrait.height;
        var image=AtCenter(frame.center,frame.width*Mathf.Min(1,ratio),frame.height*Mathf.Min(1,1/ratio));
        EventOverlay.SetVector("_Route",Vector4.zero);
        Graphics.DrawTexture(image,portrait,EventOverlay);
    }

    private void DrawOrderCounter(Vector2 point,DistrictOrder order,float size)
    {
        if(Event.current.type!=EventType.Repaint) return;
        HallGlyph(AtCenter(point,size,size),IncidentSign(order.goal));
        int left=order.Left(Today);
        var center=point+new Vector2(size*.36f,size*.4f);
        DrawMapCount(center,size,left,left==0?new Color32(134,255,183,255):Color.white);
    }

    private void DrawEventSymbol(Rect slot,DistrictIncident e)
    {
        HallGlyph(slot,e.Combat || e.encounter!=null ? Seal.Attack : IncidentSign(e));
    }

    private void DrawEventBoard(Rect area,CityAgenda board,bool interactive)
    {
        PrepareEventTerrain(board.city);
        PositionOrders(board);
        GUI.BeginGroup(area);
        var bounds=new Rect(Vector2.zero,area.size);
        var view=new EventView(bounds,eventTerrain);
        float row=view.Row;
        Vector2 pointer=Event.current.mousePosition;
        bool Hot(Rect box)=>interactive && GUI.enabled && box.Contains(pointer);
        bool Click(Rect box)=>interactive && GUI.Button(box,GUIContent.none,GUIStyle.none);
        DrawEventTerrain(view,board);
        var city=view.Center(eventCityTile);
        var cityBounds=AtCenter(city,row*1.5f,row*1.12f);
        var label=AtCenter(city+Vector2.up*row*.55f,Mathf.Max(116,row*1.84f),24);
        cityBounds.yMax=label.yMax;
        PartySkin.Fill(label,Hot(cityBounds)?PartySkin.Teal:PartySkin.Ink,6);
        GUI.Label(label,"驻军 · 行动记录",partySkin.onJade);
        if(Click(cityBounds) || Click(label)) OpenGarrison();

        float face=Mathf.Min(80,row*.91f);
        float iconSize=Mathf.Clamp(row*.4f,20,32);
        var lift=new Vector2(0,-row*.14f);
        Rect Target(Vector2 pos)=>AtCenter(pos,row*1.26f,row);
        foreach(var pair in orderTiles)
        {
            var e=pair.Key.goal;
            var start=view.Center(pair.Value)+lift;
            var end=view.Center(IncidentTile(e));
            end+=e.kind is D.Patrol or D.Beast ? lift : Vector2.down*row*.05f;
            bool focus=Hot(Target(start)) || Hot(Target(end)) || e==selectedIncident;
            if(Event.current.type!=EventType.Repaint) continue;
            var from=start+Vector2.right*face*.43f;
            var to=end-Vector2.right*row*.49f;
            OrderArrow(from,to,row,OrderRise(from,to,view,board,pair.Value),focus);
        }
        foreach(var pair in orderTiles)
        {
            var order=pair.Key;
            var e=order.goal;
            Vector2 point=view.Center(pair.Value);
            var avatar=AtCenter(point+lift,face,face);
            var hit=Target(point+lift);
            hit.xMin=Mathf.Max(0,point.x-row*.84f);
            bool hover=Hot(hit);
            var picture=order.heroes.Count>0?HeroPortrait(order.heroes[0]):
                order.units.Count>0?GetUnitPortrait(order.units[0]):null;
            EventPortrait(avatar,picture);
            DrawOrderCounter(point+new Vector2(-row*.61f,-row*.23f),order,iconSize);
            if(hover) craftTip=e.Action+"    "+order.Timing(Today)+"\n"+e.name+"   ·   驻军战力 "+order.Power.ToString("N0");
            TaskMark(AtCenter(point+new Vector2(row*.46f,-row*.23f),iconSize,iconSize),e);
            if(Click(hit)) ClearResponseSelection(e);
        }
        foreach(var e in board.entries)
        {
            if(e.done) continue;
            var mid=view.Center(IncidentTile(e));
            bool portrait=e.kind is D.Beast or D.Patrol;
            var hit=Target(portrait?mid+lift:mid);
            bool hover=Hot(hit);
            if(portrait) EventPortrait(AtCenter(mid+lift,face,face),EventPicture(e));
            if(hover || selectedIncident==e)
            {
                EnsureDistrictHex();
                GUI.DrawTexture(AtCenter(mid,row*1.82f,row),districtHex,ScaleMode.StretchToFill,true,0,
                    new Color(1,.85f,.27f,.24f),0,0);
            }
            var job=e.dispatch??board.Plan(e);
            DrawEventSymbol(AtCenter(mid+new Vector2(row*.46f,-row*.23f),iconSize,iconSize),e);
            if(e.dispatch!=null || e.owner!=Claim.Free || e.encounter!=null)
            {
                string state=e.encounter!=null?"交战中":e.Attack?"遇袭":
                    e.dispatch!=null?(job.Left(Today)>0?$"我方 · {job.Left(Today)} 回合":"我方 · 就绪"):
                    (e.owner==Claim.Player?"我方":"驻军")+" · "+MiningTurns(e)+" 回合";
                var tag=AtCenter(mid+Vector2.up*row*.332f,Mathf.Min(94,row*1.26f),17);
                PartySkin.Fill(tag,e.Attack || e.encounter!=null?MartialRed:e.dispatch!=null?CraftBlue:PartySkin.Teal,4);
                GUI.Label(tag,state,partySkin.level);
                if(e.dispatch!=null) PreparationBar(new Rect(tag.x+4,tag.yMax-1,tag.width-8,4),job);
            }
            if(hover) craftTip=e.name+"    "+MarkerText(board,e)+
                (job!=null?"\n"+job.Timing(Today):e.PreparationTurns>0?$"    ·    准备 {e.PreparationTurns} 回合":"");
            TaskMark(AtCenter(mid+new Vector2(-row*.46f,-row*.23f),iconSize,iconSize),e);
            if(Click(hit)) ClearResponseSelection(e);
        }
        if(!board.entries.Exists(e=>!e.done))
        {
            var empty=AtCenter(new Vector2(bounds.width*.746f,bounds.center.y),237,39);
            PartySkin.Fill(empty,PartySkin.Teal,7);
            GUI.Label(empty,"本回合事件已处理完毕",partySkin.onJade);
        }
        GUI.EndGroup();
    }
}
