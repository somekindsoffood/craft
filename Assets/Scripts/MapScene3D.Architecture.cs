using UnityEngine;
using V = UnityEngine.Vector3;

internal sealed partial class MapScene3D
{
    private sealed partial class Builder
    {
        // MapLandscape material indices, stored in the first UV component.
        private const float Masonry=7, Metal=8;
        private static readonly Color limestone=C(0xe6c699), marble=C(0xffefd0), mortar=C(0x918377),
            oak=C(0x85492b), tileRed=C(0xac4535), lapis=C(0x28518b), reef=C(0x108a85),
            thatch=C(0xd5a653), patina=C(0x448777), blueSlate=C(0x465b78), plum=C(0x664574),
            olive=C(0x708143), ochre=C(0xba843a), pewter=C(0x717b8a), wine=C(0x913958),
            midnight=C(0x25304e), mulberry=C(0x84356d), flame=C(0xff7326), gilt=C(0xffbe42),
            bronze=C(0xaf6531), lantern=C(0xffcf62), darkIron=C(0x343c52), glass=C(0x46e6ef);

        // Rotate the whole assembly, including attached props and normals. The tile seed is
        // reset in Objects, so this is stable across construction, zoom and save/load.
        private void Orient(int first,V center,float angle)
        {
            float cos=Mathf.Cos(angle), sin=Mathf.Sin(angle);
            V Turn(V d) => new(d.x*cos-d.z*sin,d.y,d.z*cos+d.x*sin);
            for (int j=first;j<vertices.Count;j++)
            {
                vertices[j]=center+Turn(vertices[j]-center);
                normals[j]=Turn(normals[j]);
            }
        }

        // Fit the orthographic silhouette after rotation. Keep a little more space above
        // the center than below it for towers, flags and the raised ground of hill plots.
        private void FitStructure(int first,V center,bool city)
        {
            float heightScale=Mathf.Sqrt(PX*PX-PZ*PZ)/PZ;
            float extent=0, high=0, low=0;
            for (int i=first;i<vertices.Count;i++)
            {
                V d=vertices[i]-center;
                float y=d.z+d.y*heightScale;
                high=Mathf.Max(high,y);
                low=Mathf.Min(low,y);
                extent=Mathf.Max(extent,Mathf.Abs(d.x));
            }
            float above=city ? .692f : .578f;
            float below=city ? .388f : .358f;
            float halfWidth=city ? .459f : .423f;
            if (high<=above && low>=-below && extent<=halfWidth) return;
            float scale=Mathf.Min(1,(above+below)/(high-low));
            if (extent>halfWidth) scale=Mathf.Min(scale,halfWidth/extent);
            float shift=Mathf.Clamp(0,-below-low*scale,above-high*scale);
            V origin=center+Z*shift;
            for (int i=first;i<vertices.Count;i++)
                vertices[i]=origin+(vertices[i]-center)*scale;
        }

        // A band without a lid. Used for flared eaves, vaulted domes and hollow rings.
        private void Band(V p,float r0,float r1,float h,Color c,int sides=12,float mat=1)
        {
            V a=X;
            for (int i=1;i<=sides;i++)
            {
                V b=Ring(i*Tau/sides);
                Quad(p+a*r0,p+a*r1+Y*h,p+b*r1+Y*h,p+b*r0,c,mat);
                a=b;
            }
        }

        // The drum, glazed shell, meridian ribs and finial all meet on one profile.
        private void Dome(V p,float r,Color glaze,bool crown=true)
        {
            int sectors=crown ? 24 : 16;
            int rows=crown ? 6 : 4;
            Post(p,r*1.063f,r*1.043f,.018f,bronze,sectors,Metal);
            Band(p+Y*.018f,r*1.044f,r,.009f,gilt,sectors,Metal);
            p+=Y*.026f;
            V Meridian(V axis,int row)
            {
                float t=1.343f*row/rows;
                return p+r*(axis*Mathf.Cos(t)+Y*(.921f*Mathf.Sin(t)));
            }
            int first=vertices.Count;
            for (int i=0;i<sectors;i++)
            {
                V axis=Ring(Tau*i/sectors);
                for (int j=0;j<=rows;j++)
                {
                    V pt=Meridian(axis,j);
                    V normal=(pt-p+Y*(pt.y-p.y)*.176f).normalized;
                    int a=Vertex(pt,normal,glaze*(.81f+.255f*j/rows),Metal);
                    if (j==0) continue;
                    int b=first+((i+1)%sectors)*(rows+1)+j;
                    Indices(a-1,a,b);
                    Indices(a-1,b,b-1);
                }
            }
            float trim=r*.04f;
            for (int i=0;i<sectors;i+=crown ? 3 : 4)
            {
                V axis=Ring(Tau*i/sectors);
                for (int j=0;j<rows;j++)
                    Beam(Meridian(axis,j),Meridian(axis,j+1),trim,trim,brass,4,Metal);
            }
            Post(p+Y*r*.889f,r*.29f,r*.24f,r*.106f,gilt,12,Metal);
            if (!crown)
            {
                Post(p+Y*r*.99f,r*.15f,0,r*.25f,bronze,8,Metal);
                return;
            }
            Post(p+Y*r*.98f,r*.199f,r*.17f,r*.203f,midnight,12);
            for (int j=0;j<6;j++)
                Post(p+Ring(j*Tau/6)*(r*.187f)+Y*r*.975f,r*.028f,r*.027f,r*.21f,marble,5);
            Post(p+Y*r*1.17f,r*.261f,r*.22f,r*.064f,gilt,12,Metal);
            Post(p+Y*r*1.231f,r*.224f,0,r*.267f,glaze,12,Metal);
            Post(p+Y*r*1.432f,r*.058f,0,r*.174f,gilt,8,Metal);
        }

        // Doors and windows follow the tangent of a wall, including curved colonnades.
        private void Arch(V p,V outward,float width,float h,Color c,float mat=1)
        {
            V side=V.Cross(outward,Y)*(width*.5f);
            V lintel=p+Y*(h-width*.4f);
            Quad(p-side,lintel-side,lintel+side,p+side,c,mat);
            V a=lintel-side;
            int segments=width>.049f ? 10 : 6;
            for (int i=1;i<=segments;i++)
            {
                float t=i*Mathf.PI/segments;
                V b=lintel-side*Mathf.Cos(t)+Y*(.4f*width*Mathf.Sin(t));
                Face(lintel,a,b,c,mat);
                a=b;
            }
        }

        private void LanternHall(V p,float r,float h,Color wall,int count=10)
        {
            Post(p,r,r,h,wall,count,Masonry);
            float half=Mathf.PI/count;
            for (int j=0;j<count;j++)
            {
                V d=Ring((j+.5f)*Tau/count);
                V q=p+d*(r*Mathf.Cos(half)+.0015f)+Y*h*.13f;
                float w=Mathf.Min(1.24f*r*Mathf.Sin(half),h*.58f);
                Arch(q,d,w,h*.755f,midnight);
                Arch(q+d*.002f+Y*h*.082f,d,w*.51f,h*.51f,lantern,3);
                if (r>.106f)
                {
                    V pilaster=p+Ring(j*Tau/count)*r;
                    Post(pilaster,.011f,.009f,h*.91f,limestone,5);
                    Post(pilaster+Y*(h*.81f),.012f,.017f,h*.119f,marble,5);
                    Box(q,w*1.132f,.023f,.012f,marble,(j+.5f)*Tau/count+Tau*.25f);
                    if (w>.048f) Beam(q+d*.005f,q+d*.005f+Y*h*.645f,.003f,.003f,bronze,4);
                }
            }
            Post(p+Y*(h-.018f),r*1.021f,r*1.094f,.022f,wall*1.12f,count);
        }

        private void Steps(V p,float w,int count=4,float rise=.021f,float tread=.037f)
        {
            for (int i=0;i<count;i++)
                Box(p-Z*(count-i-.5f)*tread,w+(count-i)*.014f,tread+.001f,(1+i)*rise,
                    i%2==0 ? limestone : marble);
        }

        private void Terrace(V p,float r,Color surface,int sides=10)
        {
            Post(p-Y*.016f,r,r*.94f,.048f,mortar,sides,Masonry);
            Post(p+Y*.03f,r*.95f,r*.928f,.024f,surface,sides);
            for (int j=0;j<sides;j++)
            {
                V a=Ring(j*Tau/sides)*r, b=Ring((j+1)*Tau/sides)*r;
                V q=p+Y*.055f;
                Color coping=Color.Lerp(surface,marble,j%2==0 ? .32f : .14f);
                Quad(q+a*.932f,q+a*.832f,q+b*.832f,q+b*.932f,coping);
                V edge=(a+b)*.5f;
                Quad(q+a*.832f,q+a*.932f,q+a*.932f-Y*.013f,q+a*.832f-Y*.013f,mortar);
                Beam(q+a*.824f,q+b*.824f,.005f,.005f,mortar,4);
                Beam(q+edge*.836f,q+edge*.945f,.004f,.004f,mortar,4);
            }
        }

        private void Pier(V p,float r,float h,Color c)
        {
            Post(p,r*1.326f,r*1.326f,h*.088f,mortar,8);
            Post(p+Y*h*.087f,r*1.329f,r,h*.084f,limestone,10);
            Post(p+Y*h*.168f,r,r*.84f,h*.684f,c,10);
            Post(p+Y*h*.838f,r*.874f,r*1.27f,h*.087f,limestone,10);
            Post(p+Y*h*.922f,r*1.298f,r*1.298f,h*.082f,marble,8);
        }

        private void Hip(V p,float w,float depth,float h,Color roof)
        {
            V a=X*w*.548f, b=Z*depth*.575f, ridge=X*w*.287f, peak=p+Y*h;
            Box(p-Y*.018f,w*1.093f,depth*1.147f,.018f,roof*.65f);
            // A flared lower roof, raised hips and actual ridge tiles.
            for (int k=-1;k<=1;k+=2)
            {
                V e=p-b*k-a*k, f=p-b*k+a*k;
                V l=peak-ridge*k, r=peak+ridge*k;
                V m=V.Lerp(e,l,.284f)-Y*h*.077f, n=V.Lerp(f,r,.284f)-Y*h*.077f;
                Quad(e,m,n,f,roof*.925f,6);
                Quad(m,l,r,n,roof,6);
                V g=p+b*k+a*k, t=V.Lerp(g,r,.284f)-Y*h*.077f;
                Quad(f,n,t,g,roof*.873f,6);
                Face(n,r,t,roof*.944f,6);
                Beam(e,m,.006f,.007f,roof*1.18f,5);
                Beam(m,l,.007f,.008f,roof*1.18f,5);
                Beam(f,n,.006f,.007f,roof*1.18f,5);
                Beam(n,r,.007f,.008f,roof*1.18f,5);
                Beam(e,f,.007f,.007f,roof*1.14f,6);
            }
            Beam(peak-ridge*1.09f,peak+ridge*1.09f,.011f,.011f,roof*1.27f,8);
            int caps=Mathf.Max(2,Mathf.RoundToInt(w*11));
            for (int j=0;j<=caps;j++)
            {
                V q=peak+ridge*(2f*j/caps-1);
                Beam(q-X*.004f,q+X*.004f,.013f,.013f,roof*1.1f,6);
            }
        }

        private void Dormer(V p,float width,Color roof,Color wall)
        {
            V a=p-X*width*.5f, b=p+X*width*.5f;
            V crest=p+Y*width*.87f, shoulder=Y*width*.49f;
            V rear=Z*width*.99f;
            Quad(a,a+shoulder,b+shoulder,b,wall);
            Face(a+shoulder,crest,b+shoulder,wall);
            Quad(a,a+rear,a+shoulder+rear,a+shoulder,wall);
            Quad(b,b+shoulder,b+shoulder+rear,b+rear,wall);
            Quad(a+shoulder,a+shoulder+rear,crest+rear,crest,roof*.8f,6);
            Quad(crest,crest+rear,b+shoulder+rear,b+shoulder,roof*1.06f,6);
            Beam(a+shoulder,crest,.006f,.006f,marble,4);
            Beam(b+shoulder,crest,.006f,.006f,marble,4);
            Arch(p+Y*width*.05f-Z*.002f,-Z,width*.48f,width*.429f,ink);
            Arch(p+Y*width*.11f-Z*.004f,-Z,width*.257f,width*.308f,lantern,3);
        }

        private void Hall(V p,float w,float depth,float h,Color roof,Color wall,float angle=0)
        {
            int first=vertices.Count;
            Box(p,w,depth,h,wall,0,wall==wood ? 1 : Masonry);
            Box(p,w*1.05f,depth*1.05f,.032f,mortar);
            Box(p+Y*h*.76f,w*1.018f,depth*1.022f,.019f,limestone);
            Hip(p+Y*h,w,depth,depth*.463f,roof);
            if (w>.25f && h>.155f)
            {
                float size=Mathf.Min(depth*.336f,w*.23f);
                int baysOnRoof=w>.347f ? 2 : 1;
                for (int i=0;i<baysOnRoof;i++)
                    Dormer(p+D((2*i-baysOnRoof+1)*w*.206f,-depth*.436f,h+depth*.063f),size,roof,wall);
            }
            V front=p-Z*(depth*.5f+.004f);
            int bays=w>.34f ? 5 : 3;
            for (int j=0;j<bays;j++)
            {
                bool door=j==bays/2;
                V q=front+X*((j-(bays-1)*.5f)*w*.91f/bays)+Y*(door ? 0 : h*.257f);
                float opening=w*(door ? .76f : .564f)/bays;
                Arch(q,-Z,opening,h*(door ? .724f : .457f),ink);
                Arch(q-Z*.002f+Y*.01f,-Z,opening*.581f,h*(door ? .566f : .322f),
                    door ? oak : lantern,door ? 1 : 3);
                if (door)
                {
                    Box(q-Z*.017f,opening*1.422f,.049f,.021f,limestone);
                    Box(q-Z*.004f,opening*.069f,.008f,h*.57f,bark);
                    Beam(q-Z*.009f+Y*h*.317f,q-Z*.015f+Y*h*.317f,.006f,.006f,gilt,5,Metal);
                }
                else
                {
                    Box(q-Z*.004f,opening*1.273f,.019f,.011f,limestone);
                    if (opening>.038f) Box(q-Z*.005f,.004f,.006f,h*.384f,bronze);
                }
            }
            for (int k=-1;k<=1;k+=2)
            {
                Box(front+X*k*w*.466f,.02f,.024f,h*.93f,wall==wood ? bark : marble);
                V eave=front+X*k*w*.51f+Y*(h-.012f);
                Beam(eave,eave-X*k*w*.163f-Y*(h*.212f),.009f,.01f,oak,4);
                V side=p+D(w*.5f*k+.003f*k,0,h*.231f);
                Arch(side,X*k,depth*.235f,h*.446f,midnight);
                Arch(side+D(.002f*k,0,.008f),X*k,depth*.137f,h*.301f,lantern,3);
                Box(side,.016f,.013f,h*.308f,oak);
                Box(side,.021f,depth*.312f,.012f,limestone);
            }
            if (angle!=0) Orient(first,p,angle);
        }

        private void Spire(V p,float r,float h,Color roof,Color wall)
        {
            int sides=r>.09f ? 16 : 12;
            Post(p,r*1.167f,r*1.119f,h*.164f,limestone,sides,Masonry);
            Post(p+Y*h*.15f,r*1.112f,r*.981f,h*.483f,wall,sides,Masonry);
            Post(p+Y*h*.559f,r,r*1.187f,h*.073f,stone,sides);
            LanternHall(p+Y*h*.625f,r*1.075f,h*.375f,wall,r>.09f ? 10 : 8);
            V q=p+Y*h;
            Post(q,r*1.371f,r*1.36f,.014f,brass,sides,Metal);
            q+=Y*.013f;
            Band(q,r*1.37f,r*.964f,r*.322f,roof*.879f,sides,6);
            Band(q+Y*r*.321f,r*.968f,r*.73f,r*.387f,roof,sides,6);
            Post(q+Y*r*.694f,r*.778f,0,r*1.386f,roof*1.06f,sides,6);
            Post(q+Y*r*1.753f,r*.207f,r*.154f,r*.198f,gilt,8,Metal);
            Post(q+Y*r*1.931f,r*.149f,0,r*.479f,brass,8,Metal);
        }

        private void Pennant(V p,Color color,float h=.24f)
        {
            Post(p,.011f,.008f,h,oak,5);
            V a=p+Y*h, b=a+D(.073f,-.021f,-.01f), c=a+D(.151f,0,-.024f);
            Quad(a-Y*.108f,a,b,b-Y*.097f,color,3);
            Face(b,b-Y*.097f,c-Y*.043f,color*.89f,3);
            Post(a,.018f,0,.037f,gilt,5);
        }

        private void Cypress(V p,float h)
        {
            h*=TreeScale;
            Post(p,h*.051f,h*.045f,h*.292f,bark,5);
            Post(p+Y*h*.144f,h*.117f,h*.191f,h*.294f,pine,6);
            Post(p+Y*h*.435f,h*.198f,0,h*.64f,C(0x387a4a),6,4);
        }

        // Closed torus with shared vertices and continuous shading at both seams.
        private void Hoop(V p,V normal,float radius,float thickness,Color color,int sides=16)
        {
            V n=normal.normalized, u=V.Cross(n,Mathf.Abs(n.y)>.9f ? Z : Y).normalized, v=V.Cross(n,u);
            int first=vertices.Count;
            int tube=thickness>.013f ? 8 : 5;
            sides=Mathf.Max(sides,Mathf.CeilToInt(radius*124));
            for (int i=0;i<sides;i++)
            {
                float angle=Tau*i/sides;
                V d=u*Mathf.Cos(angle)+v*Mathf.Sin(angle);
                V axis=p+d*radius;
                int next=first+(i+1)%sides*tube;
                for (int j=0;j<tube;j++)
                {
                    float t=Tau*j/tube;
                    V direction=d*Mathf.Cos(t)+n*Mathf.Sin(t);
                    int a=Vertex(axis+direction*thickness,direction,color,Metal);
                    int b=first+i*tube+(j+1)%tube;
                    int c=next+j, e=next+(j+1)%tube;
                    Indices(a,c,e);
                    Indices(a,e,b);
                }
            }
        }

        private void Slab(V p,float w,float d,Color c,float angle=0)
            => Box(p-Y*.012f,w,d,.038f,c,angle);
    }
}
