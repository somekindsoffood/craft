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

    internal static GeneratedWorld CreateDistrictGrid(int width,int height,int count,int seed)
    {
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
        return w;
    }

    private static GeneratedWorld DistrictLayout(WorldGenerationSettings settings)
    {
        int width=settings.Width, height=settings.Height, count=settings.CityCount, cols=settings.Columns;
        int seed=settings.seed;
        var rng=new System.Random(seed);
        var w=CreateDistrictGrid(width,height,count,seed);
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
                name=CreateUniqueSettlementName(rng,names),race=settings.ApprenticeMap ? (r==2 ? SettlementRace.Dwarf : SettlementRace.Human) : (SettlementRace)(r%3)};
            city.RollCityAttributes(rng);
            w.locations.Add(city);
            w.regionCities.Add(city);
            w.regionLandforms[r]=biomes[(offset+r+r/cols*2)%biomes.Length];
            plots[r]=new List<Vector2Int>();
            target[r]=settings.ApprenticeMap ? (r==1?12:15) : rng.Next(5,21);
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
                if(frontier.Count==0) continue;
                var next=frontier[rng.Next(frontier.Count)];
                if(settings.terrainVersion>=4)
                {
                    // 优先填平已有海岸线的缺口，减少单格海湾和狭长凸角。
                    int Neighbors(Vector2Int cell)
                    {
                        int n=0;
                        foreach(var d in GetRegionNeighbors(cell.x))
                            if(w.regionOwner[Index(cell+d)]>=0) n++;
                        return n;
                    }
                    for (int i=0;i<3;i++)
                    {
                        var candidate=frontier[rng.Next(frontier.Count)];
                        if (Neighbors(candidate)>Neighbors(next)) next=candidate;
                    }
                }
                Claim(r,next);
            }
        }
        for(int r=0;r<count;r++)
        {
            var city=w.regionCities[r];
            foreach(var p in plots[r])
            {
                if (settings.terrainVersion >= 4)
                {
                    w.terrain[Index(p)] = p!=city.tile && !fixedLand.Contains(p)
                        && rng.NextDouble()<settings.waterLevel*.14 && IsLeaf(p,r) ? T.ShallowWater : T.Plains;
                    continue;
                }
                // v3 的逐格掷骰会影响后续湖泊和出生点，保留旧档的随机数序列。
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
        if (settings.terrainVersion >= 4) ShapeDistrictClimate(w,settings,plots);
        w.playerSpawnTile=w.regionCities[settings.ApprenticeMap ? 0 : rng.Next(count)].tile;
        return w;
    }

    // 全图共享地形场。气候随实际陆地的南北跨度变化，不在领地边界重新抽取。
    private static void ShapeDistrictClimate(GeneratedWorld w,WorldGenerationSettings settings,List<Vector2Int>[] plots)
    {
        int Index(Vector2Int p) => p.y*w.width+p.x;
        float Latitude(Vector2Int p) => p.y + (p.x&1)*.5f;
        var land=new List<Vector2Int>();
        float south=w.height,north=0;
        foreach (var district in plots)
            foreach (var p in district)
            {
                if (IsWater(w.terrain[Index(p)])) continue;
                land.Add(p);
                north=Mathf.Max(north,Latitude(p));
                south=Mathf.Min(south,Latitude(p));
            }
        var rng=new System.Random(unchecked(settings.seed^0x2795a1));
        float ox=rng.Next(100,900), oy=rng.Next(100,900);
        float slope=rng.Next(2)==0 ? .24f : -.24f;
        var cold=new float[w.terrain.Length];
        var height=new float[w.terrain.Length];
        var rain=new float[w.terrain.Length];
        foreach (var p in land)
        {
            int i=Index(p);
            float x=p.x*.8660254f, y=Latitude(p);
            height[i]=LocalNoise(x,y,.16f,ox,oy);
            rain[i]=LocalNoise(x,y,.13f,oy+43,ox);
            cold[i]=(y-south)/(north-south)+slope*(p.x/(float)w.width-.5f)
                    + .36f*LocalNoise(x,y,.115f,ox+83,oy+29)+height[i]*.15f;
        }

        // 在南北各自最大的连通陆地内，从最冷或最热的一格向外生长。
        // 城市下方也保留当地地表，避免雪原、沙海中出现突兀的绿色格子。
        void Spread(T biome,float direction)
        {
            float Score(int i) => direction*(cold[i]-.5f);
            bool Eligible(int i)
            {
                if (Score(i)<.055f) return false;
                if (biome==T.Desert)
                    foreach (int n in LandNeighbors(w,i))
                        if (w.terrain[n]==T.Snow) return false;
                return true;
            }
            var candidates=new List<int>();
            var seen=new HashSet<int>();
            foreach (var p in land)
            {
                int i=Index(p);
                if (!seen.Add(i) || !Eligible(i)) continue;
                var component=new List<int>{i};
                for (int j=0;j<component.Count;j++)
                    foreach (var n in LandNeighbors(w,component[j]))
                        if (seen.Add(n) && Eligible(n)) component.Add(n);
                if (component.Count>candidates.Count) candidates=component;
            }
            if (candidates.Count==0) return;
            int seed=candidates[0];
            foreach (int i in candidates) if (Score(i)>Score(seed)) seed=i;
            var remaining=new HashSet<int>(candidates);
            remaining.Remove(seed);
            var front=new List<int>{seed};
            int target=Mathf.RoundToInt(land.Count*.19f);
            while (front.Count>0 && target>0)
            {
                target--;
                int best=0;
                for (int j=1;j<front.Count;j++)
                    if (Score(front[j])>Score(front[best])) best=j;
                int i=front[best];
                front.RemoveAt(best);
                w.terrain[i]=biome;
                foreach (var n in LandNeighbors(w,i))
                    if (remaining.Remove(n)) front.Add(n);
            }
        }
        Spread(T.Snow,1);
        Spread(T.Desert,-1);

        // 高处形成连续山脊，湿润低地过渡到沼泽，中等湿度为林地。
        float high=.145f+(settings.mountainLevel-.72f)*.32f;
        int summit=-1;
        foreach (var p in land)
        {
            int i=Index(p);
            if (w.terrain[i]!=T.Plains) continue;
            var city=w.regionCities[w.regionOwner[i]];
            if (p==city.tile)
            {
                w.terrain[i]=city.race==SettlementRace.Elf ? T.Forest : city.race==SettlementRace.Dwarf ? T.Hills : T.Plains;
                continue;
            }
            if (summit<0 || height[i]>height[summit]) summit=i;
            w.terrain[i]=height[i]>high ? T.Mountains : height[i]>high-.105f ? T.Hills :
                rain[i]>.10f && height[i]<-.08f ? T.Marsh : rain[i]>.005f ? T.Forest : T.Plains;
        }
        if (summit>=0) w.terrain[summit]=T.Mountains;
        for (int r=0;r<plots.Length;r++)
        {
            int[] counts=new int[TerrainCount];
            T dominant=w.terrain[Index(w.regionCities[r].tile)];
            foreach (var p in plots[r])
            {
                T t=w.terrain[Index(p)];
                if (!IsWater(t)) counts[(int)t]++;
            }
            for (int i=0;i<counts.Length;i++)
                if (counts[i]>counts[(int)dominant]) dominant=(T)i;
            w.regionLandforms[r]=dominant;
        }
    }
}
