using System;
using System.Collections.Generic;
using UnityEngine;
using T = TerrainType;

public static partial class ProceduralWorldGenerator
{
    // 有归属的浅水格是湖泊，深水是无归属的海面。保存时无需再存一份地区表。
    internal static bool HasDistricts(GeneratedWorld w) => w?.districts == true;

    internal static IEnumerable<Vector2Int> Plots(GeneratedWorld w, WorldLocation city)
    {
        int region = w.regionCities.IndexOf(city);
        if (region < 0) yield break;
        for (int i=0;i<w.regionOwner.Length;i++)
            if (w.regionOwner[i] == region) yield return new Vector2Int(i % w.width, i / w.width);
    }

    internal static HashSet<int> AdjacentDistricts(GeneratedWorld w, WorldLocation city)
    {
        var result = new HashSet<int>();
        int region = w.regionCities.IndexOf(city);
        foreach (var p in Plots(w,city))
        {
            int i = p.y*w.width+p.x;
            if (IsWater(w.terrain[i])) continue;
            foreach (int n in LandNeighbors(w,i))
                if (w.regionOwner[n]>=0 && w.regionOwner[n]!=region) result.Add(w.regionOwner[n]);
        }
        return result;
    }

    private static GeneratedWorld DistrictLayout(WorldGenerationSettings settings)
    {
        int width=settings.Width, height=settings.Height, count=settings.CityCount, cols=settings.Columns;
        int seed=settings.seed;
        var rng=new System.Random(seed);
        var w=new GeneratedWorld {
            districts=true,width=width, height=height, terrain=new T[width*height],
            regionOwner=new int[width*height],regionLandforms=new T[count],
            regionCities=new List<WorldLocation>(),locations=new List<WorldLocation>(),
            grassVariants=CreateTerrainVariants(width,height,seed),
            hillVariants=CreateTerrainVariants(width,height,unchecked(seed+7919)),
            forestVariants=CreateTerrainVariants(width,height,unchecked(seed+15401)),
            mountainVariants=CreateTerrainVariants(width,height,unchecked(seed+23003),MountainVariantCount),
            marshVariants=CreateTerrainVariants(width,height,unchecked(seed+30803)),
            climateTerrainVariants=CreateTerrainVariants(width,height,unchecked(seed+38609),252)
        };
        Array.Fill(w.regionOwner,-1);
        var names=new HashSet<string>();
        var plots=new List<Vector2Int>[count];
        var target=new int[count];
        var biomes=new[]{T.Plains,T.Forest,T.Hills,T.Mountains,T.Marsh,T.Desert,T.Snow};
        int offset=rng.Next(biomes.Length);
        int Index(Vector2Int p)=>p.y*width+p.x;
        void Claim(int r,Vector2Int p)
        {
            w.regionOwner[Index(p)]=r;
            plots[r].Add(p);
        }
        // 城市间距四格。先保护城心、内圈及通往相邻地区的陆路，再竞争外圈空格。
        for(int r=0;r<count;r++)
        {
            int row=r/cols;
            var p=new Vector2Int(4+4*(r%cols)+2*(row%2),5+3*row);
            var city=new WorldLocation {tile=p,type=WorldLocationType.City,
                name=CreateUniqueSettlementName(rng,names),race=(SettlementRace)(r%3)};
            city.RollCityAttributes(rng);
            w.locations.Add(city);
            w.regionCities.Add(city);
            w.regionLandforms[r]=biomes[(offset+r+r/cols*2)%biomes.Length];
            plots[r]=new List<Vector2Int>();
            target[r]=rng.Next(5,21);
            Claim(r,p);
            foreach(var d in GetRegionNeighbors(p.x)) Claim(r,p+d);
        }
        var fixedLand=new HashSet<Vector2Int>();
        for(int r=1;r<count;r++)
        {
            int parent=r%cols==0 ? r-cols : r-1;
            var a=w.regionCities[r].tile;
            var b=w.regionCities[parent].tile;
            var mid=(a+b)/2;
            if ((mid.x&1)!=0) mid.y=(a.y+b.y-1)/2;
            Claim(target[r]>target[parent]?r:parent,mid);
            fixedLand.Add(mid);
            foreach(int side in new[]{parent,r})
                foreach(var d in GetRegionNeighbors(mid.x))
                    if(w.regionOwner[Index(mid+d)]==side) fixedLand.Add(mid+d);
        }
        for(int r=0;r<count;r++)
        {
            for(int j=6;j>0 && plots[r].Count>target[r];j--)
            {
                var p=plots[r][j];
                if(fixedLand.Contains(p)) continue;
                plots[r].RemoveAt(j);
                w.regionOwner[Index(p)]=-1;
            }
        }
        var frontier=new List<Vector2Int>();
        for(int round=0;round<13;round++)
        {
            int start=rng.Next(count);
            for(int k=0;k<count;k++)
            {
                int r=(k+start)%count;
                if(plots[r].Count>=target[r]) continue;
                frontier.Clear();
                foreach(var p in plots[r])
                    foreach(var d in GetRegionNeighbors(p.x))
                    {
                        var n=p+d;
                        if(n.x<1 || n.y<1 || n.x>=width-1 || n.y>=height-1 ||
                           w.regionOwner[Index(n)]!=-1 || NpcPolicy.Distance(w.regionCities[r].tile,n)>4) continue;
                        frontier.Add(n);
                    }
                if(frontier.Count>0) Claim(r,frontier[rng.Next(frontier.Count)]);
            }
        }
        for(int r=0;r<count;r++)
        {
            var city=w.regionCities[r];
            foreach(var p in plots[r])
            {
                T t=rng.Next(100)<45?w.regionLandforms[r]:biomes[rng.Next(biomes.Length)];
                if(t==T.Mountains && rng.NextDouble()<settings.mountainLevel-.50f) t=T.Hills;
                if(p==city.tile) t=city.race==SettlementRace.Elf?T.Forest:city.race==SettlementRace.Dwarf?T.Hills:T.Plains;
                else if(!fixedLand.Contains(p) && rng.NextDouble()<settings.waterLevel*.18 &&
                    IsLeaf(p,r)) t=T.ShallowWater;
                w.terrain[Index(p)]=t;
            }
        }
        // 湖泊不可切断本地区的陆路。在移除目标格后检查余下陆地连通性。
        bool IsLeaf(Vector2Int skip,int r)
        {
            var seen=new HashSet<Vector2Int>();
            var queue=new Queue<Vector2Int>();
            var first=w.regionCities[r].tile;
            seen.Add(first);queue.Enqueue(first);
            while(queue.Count>0)
            {
                var p=queue.Dequeue();
                foreach(var d in GetRegionNeighbors(p.x))
                {
                    var n=p+d;
                    if(n!=skip && w.regionOwner[Index(n)]==r && w.terrain[Index(n)]!=T.ShallowWater && seen.Add(n))
                        queue.Enqueue(n);
                }
            }
            return seen.Count==plots[r].FindAll(p=>p!=skip && w.terrain[Index(p)]!=T.ShallowWater).Count;
        }
        w.playerSpawnTile=w.regionCities[rng.Next(count)].tile;
        return w;
    }
}
