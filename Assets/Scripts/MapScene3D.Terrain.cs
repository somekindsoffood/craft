using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using T = TerrainType;
using V = UnityEngine.Vector3;

internal sealed partial class MapScene3D
{
    private sealed partial class Builder
    {
        private readonly GeneratedWorld world;
        private readonly List<V> vertices = new(), normals = new();
        private readonly List<Color32> colors = new();
        private readonly List<Vector2> surfaces = new();
        private readonly List<int> triangles = new();
        private readonly int resolution;
        private readonly Sample[] grid;
        private uint seed;

        private readonly MapModel[] placements;
        internal static bool Adapts(T t) => t is T.Hills or T.SnowHills or T.DesertHills or T.Oasis
            or T.ShallowWater or T.DeepWater or T.Marsh or T.SnowMountains or T.Mountains;

        internal Builder(GeneratedWorld world,MapModel[] placements)
        {
            this.world = world;
            this.placements = placements;
            resolution = world.width*world.height > 4096 ? 8 : 20;
            int size = resolution*(PatchSize+2)+4;
            grid = new Sample[size*size];
        }

        private Mesh Finish(string name)
        {
            if (vertices.Count==0) return null;
            Mesh mesh = new Mesh { name=name, hideFlags=HideFlags.HideAndDontSave };
            if (vertices.Count>65535) mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0,surfaces);
            mesh.SetTriangles(triangles,0);
            mesh.UploadMeshData(true);
            vertices.Clear();
            normals.Clear();
            colors.Clear();
            surfaces.Clear();
            triangles.Clear();
            return mesh;
        }

        private int Vertex(V p,V normal,Color c,float material=1,float value=0)
        {
            vertices.Add(p);
            normals.Add(normal);
            colors.Add(c);
            surfaces.Add(new Vector2(material,value));
            return vertices.Count-1;
        }

        private void Indices(int a,int b,int c)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        // Local random stream. Running the renderer never advances any simulation RNG.
        private float R(float min=0,float max=1)
        {
            seed ^= seed<<13;
            seed ^= seed>>17;
            seed ^= seed<<5;
            return min+(max-min)*((seed&65535)/65536f);
        }

        private static Color C(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        private static readonly Color[] meadow =
        {
            C(0x497e90), C(0x60a794), C(0xa5bd61), C(0x719a4c), C(0x9db457), C(0x818954), C(0x7d9e5c),
            C(0xe6bf79), C(0xd6a362), C(0xc9bb66), C(0x8eba58), C(0xe4eff3), C(0xd2e4ee), C(0xb5cbd8)
        };
        private static float Noise(float x,float z) => Mathf.PerlinNoise(x+18.47f,z+70.12f)-.5f;

        private struct Sample
        {
            internal V point;
            internal Color color;
            internal int wet;
        }

        // Squared-distance weights on the staggered grid. A small world-space warp breaks up
        // straight edges, and each patch samples the same field beyond its own boundary.
        private Sample Surface(float x,float z)
        {
            float a = Noise(2.8f*x,2.8f*z);
            float b = Noise(3.9f*z,3.9f*x);
            float fine = Noise(8*x,8*z);
            float u = (x+.19f*a+.06f*fine)/Step;
            float v = z+.17f*b+.05f*fine;
            int left = Mathf.FloorToInt(u);
            float height=0, sum=0, sand=0, snow=0;
            Color color = Color.clear;
            for (int i=left;i<=left+1;i++)
            {
                float z0 = v-(i&1)*.5f;
                int low = Mathf.FloorToInt(z0);
                float dx = (u-i)*Step;
                for (int j=low;j<=low+1;j++)
                {
                    float dz=z0-j;
                    float r2=dx*dx+dz*dz;
                    float w=Mathf.Max(0,.72f-r2);
                    w*=w*w;
                    if (w<=0) continue;
                    int index=Mathf.Clamp(j,0,world.height-1)*world.width+Mathf.Clamp(i,0,world.width-1);
                    T t=world.terrain[index];
                    float y=Plain;
                    Color tint=meadow[(int)t];
                    switch (t)
                    {
                        case T.DeepWater: y=-.22f; break;
                        case T.ShallowWater: y=-.082f; break;
                        case T.Oasis:
                            y=Mathf.Lerp(-.105f,.06f,(r2+dx*dx*.12f+dz*dz*.8f)*6);
                            tint=Color.Lerp(C(0x74b059),meadow[(int)T.Desert],r2*3.4f);
                            break;
                        case T.Marsh: y=.012f+.085f*b+.036f*fine; break;
                        case T.Mountains: case T.SnowMountains: y=.092f+.09f*a; break;
                        case T.Hills: case T.DesertHills: case T.SnowHills:
                            float rise=.202f-.98f*(dx*dx+dz*dz*1.36f)+.157f*a;
                            float spur=.124f-1.21f*((dx-.29f)*(dx-.29f)+(dz+.16f)*(dz+.16f))+.084f*b;
                            y+=Mathf.Max(0,Mathf.Max(rise,spur));
                            tint=Color.Lerp(tint,t==T.DesertHills ? C(0xffdc97) :
                                t==T.SnowHills ? Color.white : C(0xd1c972),y*1.6f);
                            break;
                    }
                    if (placements[index].HasModel && Adapts(t))
                    {
                        float pad=Mathf.SmoothStep(0,1,Mathf.Clamp01((r2-.104f)*5.7f));
                        if (t==T.ShallowWater || t==T.DeepWater || t==T.Oasis || t==T.Marsh)
                        {
                            y=Mathf.Lerp(.055f,y,pad);
                            tint=Color.Lerp(C(0xa6b064),tint,pad);
                        }
                        else y=Mathf.Lerp(.106f,y,pad);
                    }
                    if (t==T.Desert || t==T.DesertHills) sand+=w;
                    if (t>=T.Snow) snow+=w;
                    height+=y*w;
                    color+=w*tint;
                    sum+=w;
                }
            }
            height=height/sum+.033f*a+.022f*b+.007f*fine;
            color/=sum;
            float streak=Noise(x*1.4f,z*1.4f);
            color+=new Color(.18f,.098f,.015f)*(a*.42f+b*.28f+streak*.82f+fine*.16f);
            float dunes=sand/sum;
            height+=dunes*.026f*Mathf.Sin(13*z+4*x+streak*3);
            Color beach=Color.Lerp(C(0xe2cd91),C(0xd2edf2),snow/sum);
            color=Color.Lerp(color,beach,Mathf.Clamp01(1-height*32)*.98f);
            return new Sample { point=new V(x,height,z), color=color };
        }

        internal Mesh Land(int x0,int z0,int x1,int z1,bool distant)
        {
            int n=distant ? 4 : resolution;
            int startX=(x0==0 ? -n : x0*n-n/2);
            int startZ=(z0==0 ? -n-1 : z0*n-n/2);
            int endX=x1==world.width ? x1*n : x1*n-n/2;
            int endZ=z1==world.height ? z1*n+n : z1*n-n/2;
            int width=endX-startX+1, height=endZ-startZ+1, stride=width+2;
            for (int j=-1;j<=height;j++)
            for (int i=-1;i<=width;i++)
                grid[(j+1)*stride+i+1]=Surface((startX+i)*Step/n,(startZ+j)/(float)n);
            for (int j=0;j<height;j++)
            for (int i=0;i<width;i++)
            {
                int k=(j+1)*stride+i+1;
                var g=grid[k];
                V normal=V.Cross(grid[k+stride].point-grid[k-stride].point,
                                 grid[k+1].point-grid[k-1].point).normalized;
                int p=Vertex(g.point,normal,g.color,0);
                if (i==0 || j==0) continue;
                Indices(p-width-1,p-1,p);
                Indices(p-width-1,p,p-width);
            }
            // Only add a water plane where it crosses or covers the actual land surface.
            int Water(int k)
            {
                ref var s=ref grid[k];
                if (s.wet==0) s.wet=Vertex(new V(s.point.x,0,s.point.z),V.up,Color.white,2,-s.point.y);
                return s.wet;
            }
            for (int j=1;j<height;j++)
            for (int i=1;i<width;i++)
            {
                int k=(j+1)*stride+i+1;
                if (grid[k].point.y>=0 && grid[k-1].point.y>=0 && grid[k-stride].point.y>=0 &&
                    grid[k-stride-1].point.y>=0) continue;
                int p=Water(k), q=Water(k-stride-1);
                Indices(q,Water(k-1),p);
                Indices(q,p,Water(k-stride));
            }
            return Finish("Rolling ground and water");
        }

        private void Peak(V p,float r,float h,bool snowy)
        {
            const int sides=12;
            V peak=p+D(R(-.23f,.23f)*r,R(-.17f,.17f)*r,h);
            Color rock=snowy ? C(0x718697) : C(0x8c7c69);
            Color foot=snowy ? C(0xb1c3d3) : C(0x797344);
            float angle=R(0,Tau);
            for (int i=0;i<sides;i++)
            {
                V dir=Ring(angle+i*Tau/sides)*r*(i%2==0 ? R(.96f,1.28f) : R(.62f,.87f));
                lower[i]=p+dir-Y*.048f;
                middle[i]=V.Lerp(p+dir,peak,R(.22f,.46f))+dir*R(-.16f,.1f);
                upper[i]=V.Lerp(middle[i],peak,snowy ? R(.04f,.58f) : R(.46f,.91f));
                upper[i]+=dir*R(-.065f,.07f);
            }
            for (int i=0;i<sides;i++)
            {
                int j=(i+1)%sides;
                V a=lower[i], b=lower[j], c=middle[i], d=middle[j], e=upper[i], f=upper[j];
                Color wall=rock*R(.85f,1.21f);
                Face(a,c,b,Color.Lerp(wall,foot,.7f));
                Face(b,c,d,wall*.93f);
                Face(c,e,d,wall);
                Face(d,e,f,wall*1.08f);
                Face(e,peak,f,(snowy || h>.54f*MountainScale) ? ice : wall*1.12f);
            }
        }

        private void Landscape(V center,T type)
        {
            switch (type)
            {
                case T.Mountains: case T.SnowMountains:
                    bool snowy=type==T.SnowMountains;
                    V p=AtLevel(center,Plain);
                    // Scale the whole ridge around the plot center, keeping the same seed and silhouette.
                    void Summit(V offset,float radius,float height) =>
                        Peak(p+offset*MountainScale,radius*MountainScale,height*MountainScale,snowy);
                    Summit(D(-.23f,-.045f),.26f,R(.27f,.45f));
                    Summit(D(.24f,.01f),.29f,R(.33f,.53f));
                    Summit(D(R(-.095f,.08f),.08f),.42f,R(.60f,.83f));
                    Summit(D(.04f,-.2f),.25f,R(.2f,.32f));
                    if (!snowy) for (int j=0;j<3;j++)
                        Fir(Ground(p+D(-.28f+j*.075f,-.28f)*MountainScale),R(.12f,.22f));
                    break;
                case T.Forest:
                    bool evergreens=Noise(center.x*.41f,center.z*.41f)<-.06f;
                    for (int j=0;j<7;j++)
                    {
                        V t=Ground(center+Ring(Tau*j/6+R(-.17f,.17f))*(j==6 ? 0 : R(.23f,.351f)));
                        if (t.y<.004f) continue;
                        float h=R(.29f,.475f);
                        if (evergreens || j%4==1) Fir(t,h*1.14f);
                        else Tree(t,h,Color.Lerp(C(0x377642),C(0x84a945),R()));
                    }
                    break;
                case T.Oasis:
                    Palm(Ground(center+D(-.29f,.14f)),.38f);
                    Palm(Ground(center+D(-.38f,.025f)),.29f);
                    Palm(Ground(center+D(.28f,.16f)),.32f);
                    for (int i=0;i<5;i++) Rock(Ground(center+D(.16f+.047f*i,-.17f)),R(.03f,.07f),C(0xb48554));
                    break;
                case T.Marsh:
                    for (int j=0;j<6;j++)
                    {
                        var q=Ground(center+Ring(Tau*j/6)*R(.16f,.36f));
                        Grass(q,.113f,j%2==0 ? moss : C(0xb1a544),9);
                        Post(q,.008f,.006f,.135f,bark,4);
                    }
                    break;
                case T.Garden:
                    for (int j=0;j<3;j++)
                        Tree(Ground(center+Ring(Tau*j/3)*.24f),R(.27f,.39f),j==1 ? C(0xe39091) : C(0xe6aba8));
                    for (int i=0;i<13;i++) Rock(Ground(center+Ring(i*2.4f)*R(.06f,.36f)),.033f,i%2==0 ? warm : red);
                    break;
                case T.DeepWater: case T.ShallowWater: break;
                case T.Snow: case T.SnowHills:
                    if (R()<.31f) for (int i=0;i<3;i++)
                        Fir(Ground(center+Ring(i*2)*.13f),R(.18f,.34f),true);
                    break;
                case T.Desert: case T.DesertHills:
                    if (R()<.27f) for (int j=0;j<4;j++)
                        Rock(Ground(center+Ring(j*2.4f)*R(.055f,.13f)),R(.035f,.09f),C(0xbf804c));
                    break;
                default:
                    if (type==T.Hills && R()<.55f)
                        for (int j=0;j<3;j++)
                            Rock(Ground(center+D(-.2f+j*.074f,-.11f)),R(.04f,.086f),stone);
                    for (int j=0;j<3;j++)
                    {
                        V q=Ground(center+Ring(j*2+R())*R(.1f,.4f));
                        if (q.y>.02f) Grass(q,R(.04f,.078f),R()<.64f ? C(0xbaba55) : C(0x88a23f));
                    }
                    break;
            }
        }

        private void DistantLandmark(V p,T type,MapModel model)
        {
            if (model.HasModel)
            {
                Color c=model.shape switch
                {
                    MapModel.Shape.City => azure,
                    MapModel.Shape.Camp => tileRed,
                    MapModel.Shape.Feature or MapModel.Shape.Gather => brass,
                    MapModel.Shape.Building when (CityBuildingKind)model.id==CityBuildingKind.Barracks => tileRed,
                    MapModel.Shape.Site => patina,
                    MapModel.Shape.Construction => wood,
                    _ => blueSlate
                };
                Post(p,.25f,.23f,.185f,chalk,5);
                Post(p+Y*.185f,.298f,0,.233f,c,5);
            }
            else if (type==T.Forest)
            {
                Post(p-X*.141f,.246f*TreeScale,0,.42f*TreeScale,pine,5);
                Post(p+X*.181f,.215f*TreeScale,0,.369f*TreeScale,moss,5);
            }
            else if (type==T.Mountains || type==T.SnowMountains)
            {
                Post(p,.456f*MountainScale,.175f*MountainScale,.418f*MountainScale,type==T.Mountains ? stone : slate,6);
                Post(p+Y*(.417f*MountainScale),.179f*MountainScale,0,.233f*MountainScale,ice,6);
            }
        }

        internal Mesh Objects(int x0,int z0,int x1,int z1,bool distant)
        {
            for (int z=z0;z<z1;z++)
            for (int x=x0;x<x1;x++)
            {
                int index=z*world.width+x;
                seed=unchecked((uint)(x*157583+z*2812289+132049));
                V p=Ground(D(x*Step,z+(x&1)*.5f));
                var model=placements[index];
                if (distant) DistantLandmark(p,world.terrain[index],model);
                else if (!model.HasModel) Landscape(p,world.terrain[index]);
                else
                {
                    // Seat structures just below the local surface to hide terrain variation.
                    p.y=Mathf.Max(.024f,p.y-.006f);
                    Prop(p,model);
                }
            }
            return Finish("Map scenery");
        }
    }
}
