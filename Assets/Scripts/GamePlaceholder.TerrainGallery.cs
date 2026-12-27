using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using T = TerrainType;
using K = CityBuildingKind;
using W = WorldLocationType;

public sealed partial class GamePlaceholder
{
    // 只在切换场景时传递一次，不进入世界设置、存档或回合逻辑。
    private static bool openTerrainGallery;
    internal static void OpenTerrainGallery()
    {
        openTerrainGallery=true;
        SceneManager.LoadScene("Game");
    }

    private sealed class TerrainGallery
    {
        internal readonly Dictionary<Vector2Int,(string title,Texture2D art)> entries=new();
        internal readonly Dictionary<Vector2Int, MapModel> models = new();
        internal (Texture2D image,string label)[] sheets;
        internal int page;
        internal bool originals;
        internal int section;
        internal bool labels;
        internal Vector2 focus;
        internal float scale=1;
        internal static readonly string[] Sections={"地形","资源与特产","建筑","城镇与地点"};
    }
    private TerrainGallery gallery;

    private void CreateTerrainGallery()
    {
        gallery=new TerrainGallery();
        settings=new WorldGenerationSettings();
        world=ProceduralWorldGenerator.CreateDistrictGrid(28,20,0,317021);
        int Index(Vector2Int p) => p.y*world.width+p.x;
        // 同一张地图的四个区域，留出空行便于对照附近的地表。
        for (int y=0;y<world.height;y++)
        for (int x=0;x<world.width;x++)
        {
            int i=y*world.width+x;
            world.terrain[i]=y switch
            {
                >=18 => T.Snow,
                17 => x<9 ? T.Snow : T.Plains,
                16 => x<4 ? T.Forest : T.Plains,
                15 => x<4 ? T.Forest : x<8 ? T.Hills : T.Plains,
                14 => x<3 ? T.Marsh : T.Plains,
                13 => x<5 ? T.ShallowWater : x<14 ? T.Desert : T.Plains,
                12 => x<4 ? T.DeepWater : T.Desert,
                11 => x<5 ? T.DeepWater : x<14 ? T.Desert : T.ShallowWater,
                10 => x<7 ? T.DeepWater : T.Plains,
                _ => T.Plains
            };
        }
        void Art(Vector2Int tile,string name,Texture2D art, MapModel model=default)
        {
            if (!art) throw new InvalidOperationException("地形1 缺少图片 "+name);
            gallery.entries.Add(tile,(name,art));
            if (model.HasModel) gallery.models.Add(tile,model);
            world.foreground.Add(Index(tile));
        }
        // 全部地形，包括自由世界目前不随机生成的地貌。
        void Terrain(int x,int y,T type) => world.terrain[y*world.width+x]=type;
        Terrain(2,18,T.SnowMountains); Terrain(3,18,T.SnowMountains); Terrain(5,18,T.SnowHills);
        Terrain(7,17,T.SnowHills); Terrain(9,17,T.Mountains); Terrain(10,17,T.Mountains);
        Terrain(11,16,T.Mountains); Terrain(8,16,T.Hills); Terrain(5,16,T.Garden);
        Terrain(9,13,T.DesertHills); Terrain(10,13,T.DesertHills); Terrain(7,12,T.Oasis);
        Terrain(11,12,T.DesertHills); Terrain(3,14,T.Marsh);
        // 每种资源在常规地面、雪地、沙地、浅水的实际图层。
        void ResourcesAt(int y,int x,T terrain,params K[] kinds)
        {
            foreach(var kind in kinds)
            {
                var tile=new Vector2Int(x++,y);
                Terrain(tile.x,y,terrain);
                gallery.entries.Add(tile,(LandIndustry.FeatureName(kind),null));
                world.foreground.Add(Index(tile));
                plotFeatures.Add((tile,kind,false));
            }
        }
        ResourcesAt(18,17,T.Snow,K.OreWorks,K.SpiritWorks,K.RelicWorks,K.StarTower);
        ResourcesAt(17,15,T.Plains,K.OreWorks,K.BoneWorks,K.HideWorks,K.SpiritWorks);
        ResourcesAt(17,19,T.Hills,K.GemWorks);
        ResourcesAt(17,20,T.Forest,K.RelicWorks);
        ResourcesAt(17,21,T.Plains,K.MerchantFair,K.StarTower,K.GeologyHall,K.Manor,K.Hospice,K.Academy);
        ResourcesAt(16,16,T.Forest,K.HideWorks,K.OreWorks,K.Manor,K.Hospice);
        ResourcesAt(16,21,T.Marsh,K.SpiritWorks,K.HideWorks,K.GeologyHall);
        ResourcesAt(12,18,T.Desert,K.BoneWorks,K.GemWorks,K.StarTower,K.Academy);
        ResourcesAt(11,17,T.ShallowWater,K.GemWorks,K.SpiritWorks,K.MerchantFair,K.GeologyHall,K.Manor,K.Hospice);
        int n=0;
        foreach(GatheringResourceType resource in Enum.GetValues(typeof(GatheringResourceType)))
        {
            var tile=new Vector2Int(17+n,14);
            string label=GatheringLocationSystem.ResourceLabel(resource);
            Art(tile,label+"采集点",hexTiles.Gather(resource,GroundAt(tile)), MapModel.Gather(resource));
            Art(new Vector2Int(17+n++,2),label+"角标",LocationLayer(W.Gathering,(int)resource));
        }
        // 建筑取正式地图的图层，包含旧世界建筑、奇观和施工状态。
        Vector2Int Slot(int i,int left) => new(left+i%10,8-i/10);
        n=0;
        foreach(var plan in CityBuildingPlan.All)
        {
            var tile=Slot(n++,2);
            var building=new CityBuilding {kind=plan.kind};
            if (!plan.terrain.Allows(T.Plains))
                foreach (T t in GalleryLand)
                    if (plan.terrain.Allows(t)) { Terrain(tile.x,tile.y,t); break; }
            Art(tile,building.Name,hexTiles.Building(building,GroundAt(tile)), MapModel.Building(plan.kind));
        }
        Art(Slot(n,2),"施工中",hexTiles.Building(ConstructionIcon,T.Plains), MapModel.Construction);
        string[] races={"人族","精灵","矮人"};
        for(int i=0;i<races.Length;i++)
        {
            Art(new Vector2Int(16+i,8),races[i]+"城市",hexTiles.City((SettlementRace)i,T.Plains), MapModel.City((SettlementRace)i));
            Art(new Vector2Int(20+i,8),races[i]+"营地",hexTiles.Camp((UnitRace)i,T.Plains), MapModel.Camp((UnitRace)i));
        }
        Art(new Vector2Int(23,8),"遗迹",hexTiles.Landmark(W.Ruins,T.Plains), MapModel.Landmark(W.Ruins));
        Art(new Vector2Int(24,8),"要塞",hexTiles.Landmark(W.Fortress,T.Plains), MapModel.Landmark(W.Fortress));
        Art(new Vector2Int(25,8),"远古遗址",hexTiles.Landmark(W.AncientSite,T.Plains), MapModel.Landmark(W.AncientSite));
        n=0;
        foreach (SiteKind kind in AdventureSite.Kinds)
            Art(Slot(n++,16)+Vector2Int.down*2,AdventureSite.DisplayName(kind),hexTiles.Site(kind,T.Plains), MapModel.Site(kind));
        ProceduralWorldGenerator.RenderSavedWorld(world);
        FocusGallery(0);
    }

    private void FocusGallery(int section)
    {
        gallery.originals=false;
        gallery.section=section;
        gallery.scale=1;
        gallery.focus=TileCenter(new Vector2(section%2*14+6.5f,section<2 ? 14.75f : 5.25f));
        selectedPlot=null;
        hoverPlot=null;
    }

    // 有陆地可选时，岸边建筑优先放在陆地上。
    private static readonly T[] GalleryLand={T.Forest,T.Hills,T.Mountains,T.Snow,T.Desert,T.Marsh,T.ShallowWater};

    private static string TileCaption(string folder,string name)
    {
        int split=name.LastIndexOf('_');
        if (folder=="Terrain" && split>0)
        {
            string title=name.Substring(0,split) switch
            {
                "forest"=>"森林", "grass"=>"草地", "garden"=>"花园", "hill"=>"丘陵",
                "mountain"=>"山脉", "swamp"=>"沼泽", "desert"=>"沙漠", "desert_hill"=>"沙漠丘陵",
                "snow"=>"雪地", "snow_hill"=>"雪丘陵", "snow_mountain"=>"雪山", "oasis"=>"绿洲",
                "lake"=>"湖泊", "sea"=>"深水", _=>name
            };
            return title+"  ·  "+(name[name.Length-1]-'0'+1);
        }
        if (folder=="Gather" && Enum.TryParse(name,out GatheringResourceType resource))
            return GatheringLocationSystem.ResourceLabel(resource)+"采集点";
        string biome=split<0 ? "" : name.Substring(split+1) switch
        {
            "Snow"=>"雪地", "Desert"=>"沙漠", "Lake"=>"浅水", "Marsh"=>"沼泽", "Forest"=>"森林", _=>""
        };
        if (biome.Length>0) name=name.Substring(0,split);
        string suffix=biome.Length==0 ? "" : "  ·  "+biome;
        if (Enum.TryParse(name,out K kind))
            return (folder=="Features" ? LandIndustry.FeatureName(kind) : CityBuildingPlan.All[(int)kind].names[0])+suffix;
        if (Enum.TryParse(name,out SiteKind site)) return AdventureSite.DisplayName(site)+suffix;
        return (name switch
        {
            "Construction"=>"施工中", "City_Human"=>"人族城市", "City_Dwarf"=>"矮人城市", "City_Elf"=>"精灵城市",
            "Camp_Human"=>"人族营地", "Camp_Elf"=>"精灵营地", "Camp_Dwarf"=>"矮人营地",
            "Fortress"=>"要塞", "Ruins"=>"遗迹", "AncientSite"=>"远古遗址", _=>name
        })+suffix;
    }

    private void DrawOriginalTiles(Rect view)
    {
        const int perPage=12;
        if (gallery.sheets==null)
        {
            var files=new List<(Texture2D,string)>();
            foreach(string folder in new[]{"Terrain","Gather","Features","Buildings","Locations"})
            {
                var images=Resources.LoadAll<Texture2D>(HexTileArt.Root+folder);
                Array.Sort(images,(a,b)=>string.CompareOrdinal(a.name,b.name));
                foreach(var image in images) files.Add((image,TileCaption(folder,image.name)));
            }
            gallery.sheets=files.ToArray();
        }
        var art=gallery.sheets;
        int pages=(art.Length+perPage-1)/perPage;
        PartySkin.Fill(view,new Color32(28,51,51,255));
        var e=Event.current;
        if (e.type==EventType.ScrollWheel)
        {
            gallery.page=Mathf.Clamp(gallery.page+Math.Sign(e.delta.y),0,pages-1);
            e.Use();
        }
        float w=view.width/4,h=view.height/3;
        float size=Mathf.Min(w-8,h*1.22f);
        for(int i=0;i<perPage;i++)
        {
            int index=gallery.page*perPage+i;
            if (index>=art.Length) break;
            var center=new Vector2(view.x+w*(i%4+.5f),view.y+h*(i/4+.46f));
            GUI.DrawTexture(new Rect(center-Vector2.one*(size*.5f),Vector2.one*size),art[index].image);
            GUI.Label(new Rect(center.x-w*.5f,view.y+(1+i/4)*h-29,w,24),art[index].label,mapLabelStyle);
        }
        partySkin.Panel(new Rect(0,view.yMax,view.width,43));
        GUI.Label(new Rect(24,view.yMax+5,560,33),$"完整地块   ·   共 {art.Length} 张   ·   滚轮翻页",labelStyle);
        float mid=view.center.x;
        if(partySkin.Button(new Rect(mid-165,view.yMax+5,94,32),"上一页"))
            gallery.page=(gallery.page+pages-1)%pages;
        GUI.Label(new Rect(mid-42,view.yMax+5,100,32),$"{gallery.page+1} / {pages}",labelStyle);
        if(partySkin.Button(new Rect(mid+60,view.yMax+5,94,32),"下一页"))
            gallery.page=(gallery.page+1)%pages;
    }

    private void DrawTerrainGallery(Rect screen)
    {
        EnsureStyles();
        var e=Event.current;
        var view=Rect.MinMaxRect(0,64,screen.width,screen.height-43);
        partySkin.Panel(new Rect(0,0,screen.width,65));
        GUI.Label(new Rect(26,14,200,36),"地形1",headingStyle);
        for(int i=0;i<TerrainGallery.Sections.Length;i++)
            if (partySkin.Button(new Rect(146+i*144,13,136,38),TerrainGallery.Sections[i],!gallery.originals && gallery.section==i))
                FocusGallery(i);
        if (partySkin.Button(new Rect(722,13,136,38),MapScene3D.Enabled ? "2D 原图" : "完整地块",gallery.originals))
            gallery.originals=!gallery.originals;
        if (!gallery.originals)
        {
            if (partySkin.Button(new Rect(screen.width-392,13,116,38),"显示名称",gallery.labels))
                gallery.labels=!gallery.labels;
            if (partySkin.Button(new Rect(screen.width-268,13,116,38),"重置视角")) FocusGallery(gallery.section);
        }
        if (partySkin.Button(new Rect(screen.width-144,13,123,38),"返回主菜单") ||
            e.type==EventType.KeyDown && e.keyCode==KeyCode.Escape)
        {
            SceneManager.LoadScene("main_menu");
            return;
        }
        if (gallery.originals) { DrawOriginalTiles(view); return; }
        Vector2 size=new(world.texture.width,world.texture.height);
        float scale=Mathf.Min(view.width/(14*44f),view.height/(9*34f))*gallery.scale;
        Vector2 origin=view.center-new Vector2(gallery.focus.x,size.y-gallery.focus.y)*scale;
        Rect map=new(origin,size*scale);
        Vector2 mouse=e.mousePosition;
        var hover=TileAtMapPoint(ScreenToMapPoint(mouse,map));
        bool inside=view.Contains(mouse) && InsideSiteTile(mouse-TileToMapPoint(hover,map),map);
        string Name(Vector2Int p)
        {
            string terrain=CityBuildingPlan.TerrainNames[(int)world.terrain[p.y*world.width+p.x]];
            return gallery.entries.TryGetValue(p,out var item) ? terrain+"  ·  "+item.title : terrain;
        }
        PartySkin.Fill(view,PartySkin.Teal);
        if (e.type==EventType.Repaint)
        {
            GUI.BeginGroup(view);
            map.position-=view.position;
            Rect local=new(Vector2.zero,view.size);
            DrawMapLayers(map,local,false);
            DrawPlotFeatures(map,local,false);
            foreach(var pair in gallery.entries)
            {
                var center=TileToMapPoint(pair.Key,map);
                if (!pair.Value.art || (drawing3D && gallery.models.ContainsKey(pair.Key))) continue;
                Rect bounds=LocationTileRect(center,map,PlotMarkerRect(center,map));
                if (!local.Overlaps(bounds)) continue;
                GUI.DrawTexture(bounds,pair.Value.art);
                if (gallery.models.TryGetValue(pair.Key,out var model) && model.shape==MapModel.Shape.Building)
                    DrawArcaneProps(bounds,(K)model.id,true,GroundAt(pair.Key));
            }
            DrawPlotSelection(map);
            if (gallery.labels)
                for (int y=0;y<world.height;y++)
                for (int x=0;x<world.width;x++)
                {
                    var p=new Vector2Int(x,y);
                    var center=TileToMapPoint(p,map);
                    if (!local.Contains(center)) continue;
                    bool entry=gallery.entries.TryGetValue(p,out var info);
                    if (!entry && (y<11 || x>13)) continue;
                    string label=entry ? info.title : Name(p);
                    float width=mapLabelStyle.CalcSize(new GUIContent(label)).x+12;
                    Rect box=new(center.x-width/2,center.y+10*scale-5,width,18);
                    PartySkin.Fill(box,new Color32(15,38,33,200),5);
                    GUI.Label(box,label,mapLabelStyle);
                }
            map.position+=view.position;
            GUI.EndGroup();
        }
        partySkin.Panel(new Rect(0,view.yMax,screen.width,43));
        GUI.Label(new Rect(22,view.yMax+4,680,34),inside ? Name(hover) : "地形1  ·  地图预览",labelStyle);
        GUI.Label(new Rect(screen.width-584,view.yMax+4,570,34),"悬停查看信息    左键高亮    右键拖动    滚轮缩放    Esc 返回",partySkin.body);
        if (e.type is EventType.MouseDown or EventType.MouseDrag or EventType.ScrollWheel or EventType.MouseLeaveWindow)
            hoverPlot=null;
        if (e.type==EventType.Repaint && PlotHintReady(inside ? hover : null,mouse,map,Time.realtimeSinceStartupAsDouble))
        {
            var box=plotHintRect=PlacePlotCard(view,mouse,280,60);
            partySkin.Panel(box);
            GUI.Label(new Rect(box.x+14,box.y+12,252,36),Name(hover),labelStyle);
        }
        if (!view.Contains(mouse)) return;
        if (e.type==EventType.MouseDown && e.button==0)
        {
            selectedPlot=inside ? hover : null;
            e.Use();
        }
        if (e.type==EventType.MouseDrag && e.button==1)
        {
            gallery.focus+=new Vector2(-e.delta.x,e.delta.y)/scale;
            e.Use();
        }
        if (e.type==EventType.ScrollWheel)
        {
            float old=gallery.scale;
            gallery.scale=Mathf.Clamp(old*Mathf.Pow(1.1f,-e.delta.y),.54f,3);
            gallery.focus=Vector2.LerpUnclamped(ScreenToMapPoint(mouse,map),gallery.focus,old/gallery.scale);
            e.Use();
        }
        gallery.focus=Vector2.Min(size,Vector2.Max(Vector2.zero,gallery.focus));
    }
}
