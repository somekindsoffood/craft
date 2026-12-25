using System.Collections.Generic;
using UnityEngine;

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

    private string PlotDescription(WorldLocation city,Vector2Int tile)
    {
        string label=LandIndustry.Description(world,tile);
        var place=world.locations.Find(l=>l.tile==tile);
        if (place!=null) return $"选中 {label}   ·   {place.name}";
        if (city.project?.Tile==tile) return $"选中 {label}   ·   {city.project.Title}";
        if (LandIndustry.Feature(world,tile) is CityBuildingKind kind && LandIndustry.RequiresFeature(kind))
            return $"选中 {label}   ·   可建{CityBuildingPlan.All[(int)kind].names[0]}";
        int n=System.Array.FindAll(CityBuildingPlan.All,plan=>plan.Available(true) && LandIndustry.Allows(world,plan,tile)).Length;
        return $"选中 {label}   ·   空地，地形适合 {n} 种建筑";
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

    private Texture2D districtHex;
    private static readonly Vector2[] RegionCorners =
    {
        new(29.3333f,0),new(14.6667f,-17),new(-14.6667f,-17),
        new(-29.3333f,0),new(-14.6667f,17),new(14.6667f,17)
    };

    private void EnsureDistrictHex()
    {
        if (districtHex == null)
        {
            districtHex=new Texture2D(88,68,TextureFormat.RGBA32,false) {wrapMode=TextureWrapMode.Clamp};
            for (int y=0;y<68;y++)
                for (int x=0;x<88;x++)
                    districtHex.SetPixel(x,y,Mathf.Abs(x-43.5f)+Mathf.Abs(y-33.5f)*22/34<44 ? Color.white : Color.clear);
            districtHex.Apply(false,true);
        }
    }

    private void DrawDistrictOverlay(Rect map, bool overview)
    {
        if (Event.current.type != EventType.Repaint) return;
        EnsureDistrictHex();
        float scale=map.width/world.texture.width;
        var original=GUI.matrix;
        var previous=GUI.color;
        int selected=overview ? selectedRegionIndex : world.regionCities.IndexOf(selectedLocation);
        var bounds=new Rect(-35*scale,-25*scale,GameUi.Width+70*scale,GameUi.Height+50*scale);
        for (int i=0;i<world.regionOwner.Length;i++)
        {
            int r=world.regionOwner[i];
            if (r<0) continue;
            var p=new Vector2Int(i%world.width,i/world.width);
            if (!Explored(p)) continue;
            Vector2 center=TileToMapPoint(p,map);
            if (!bounds.Contains(center)) continue;
            var city=world.regionCities[r];
            Color tint=Visible(city.tile) ? LocationFaction(city)?.color ?? Color.gray : Color.gray;
            bool active=r==selected;
            GUI.color=active ? new Color(1,.83f,.32f,.35f) : new Color(tint.r,tint.g,tint.b,.065f);
            GUI.DrawTexture(new Rect(center.x-29.3333f*scale,center.y-17*scale,58.6667f*scale,34*scale),districtHex);
            var neighbors=ProceduralWorldGenerator.GetRegionNeighbors(p.x);
            for (int s=0;s<6;s++)
            {
                Vector2Int n=p+neighbors[s];
                bool pointed=!overview && active && selectedPlot==p;
                if (!pointed && world.regionOwner[n.y*world.width+n.x]==r) continue;
                Vector2 a=center+RegionCorners[s]*scale;
                Vector2 b=center+RegionCorners[(s+1)%6]*scale;
                float line=overview ? 1.2f : Mathf.Clamp(scale*1.5f,1.6f,4);
                GUIUtility.RotateAroundPivot(Mathf.Atan2(b.y-a.y,b.x-a.x)*Mathf.Rad2Deg,a);
                float length=Vector2.Distance(a,b);
                GUI.color=new Color(.04f,.06f,.08f,.86f);
                GUI.DrawTexture(new Rect(a.x-1,a.y-line-1,length+2,line+1),Texture2D.whiteTexture);
                GUI.color=Color.Lerp(tint,Color.white,.15f);
                GUI.DrawTexture(new Rect(a.x-.5f,a.y-line,length+1,line),Texture2D.whiteTexture);
                if (active)
                {
                    GUI.color=pointed ? Color.white : new Color(1,.89f,.44f);
                    GUI.DrawTexture(new Rect(a.x,a.y-2*line-1,length,line),Texture2D.whiteTexture);
                }
                GUI.matrix=original;
            }
        }
        GUI.color=previous;
    }
}
