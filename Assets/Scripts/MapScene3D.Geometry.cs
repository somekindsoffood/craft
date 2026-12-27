using UnityEngine;
using V = UnityEngine.Vector3;

internal sealed partial class MapScene3D
{
    private sealed partial class Builder
    {
        private const float TreeScale=.9f, MountainScale=.89f;
        private static readonly V X=V.right, Y=V.up, Z=V.forward;
        private static V D(float x,float z,float y=0) => new(x,y,z);
        private const float Tau=Mathf.PI*2;
        private static V Ring(float a) => new(Mathf.Cos(a),0,Mathf.Sin(a));

        private void Face(V a,V b,V c,Color tint,float mat=1,float v=0)
        {
            V n=V.Cross(b-a,c-a).normalized;
            int i=Vertex(a,n,tint,mat,v);
            Vertex(b,n,tint,mat,v);
            Vertex(c,n,tint,mat,v);
            Indices(i,i+1,i+2);
        }
        private void Quad(V a,V b,V c,V d,Color tint,float mat=1)
        {
            V n=V.Cross(b-a,c-a).normalized;
            int i=Vertex(a,n,tint,mat);
            Vertex(b,n,tint,mat);
            Vertex(c,n,tint,mat);
            Vertex(d,n,tint,mat);
            Indices(i,i+1,i+2);
            Indices(i,i+2,i+3);
        }

        // A tapered section, also used for tilted horns, timber beams and sails.
        private void Beam(V start,V end,float bottom,float top,Color tint,int sides=6,float mat=1)
        {
            V up=(end-start).normalized;
            V u=V.Cross(up,Mathf.Abs(up.z)<.95f ? Z : X).normalized;
            V v=V.Cross(u,up);
            V old=u;
            for (int i=1;i<=sides;i++)
            {
                float a=Tau*i/sides;
                V next=u*Mathf.Cos(a)+v*Mathf.Sin(a);
                V l=start+old*bottom, r=start+next*bottom, h=end+old*top, k=end+next*top;
                if (top<=0) Face(l,end,r,tint,mat);
                else
                {
                    Quad(l,h,k,r,tint,mat);
                    Face(end,k,h,tint,mat);
                }
                old=next;
            }
        }

        private void Post(V p,float bottom,float top,float height,Color tint,int sides=8,float mat=1)
            => Beam(p,p+Y*height,bottom,top,tint,sides,mat);

        private void Box(V p,float width,float depth,float h,Color c,float angle=0,float mat=1)
        {
            V u=Ring(angle)*(width*.5f), v=Ring(angle+Tau*.25f)*(depth*.5f), y=Y*h;
            V a=p-u-v, b=p+u-v, d=p-u+v, e=p+u+v;
            Quad(a,a+y,b+y,b,c,mat);
            Quad(b,b+y,e+y,e,c,mat);
            Quad(e,e+y,d+y,d,c,mat);
            Quad(d,d+y,a+y,a,c,mat);
            Quad(a+y,d+y,e+y,b+y,c,mat);
        }

        // Irregular rings split into facets. Rounded crowns, rough rock, animal bodies.
        private readonly V[] lower=new V[14], middle=new V[14], upper=new V[14];
        private void Boulder(V p,float rx,float ry,float rz,Color tint,bool leaf=false,int count=7,float rough=.14f)
        {
            float angle=R(0,Tau);
            float mat=leaf ? 4 : 1;
            V hi=p+D(rx*R(-rough,rough),rz*R(-rough,rough),ry);
            V lo=p-Y*ry;
            for (int i=0;i<count;i++)
            {
                float a=angle+Tau*i/count;
                V edge=new V(rx*Mathf.Cos(a),0,rz*Mathf.Sin(a));
                middle[i]=p+edge*R(1-rough,1+rough)+Y*(ry*R(-.22f,.22f));
                upper[i]=p+edge*R(.46f,.81f)+Y*(ry*R(.47f,.84f));
                lower[i]=p+edge*R(.58f,.78f)-Y*(ry*R(.48f,.79f));
            }
            for (int i=0;i<count;i++)
            {
                int j=(i+1)%count;
                V a=middle[i], b=middle[j], c=upper[i], d=upper[j], e=lower[i], f=lower[j];
                Color side=tint*R(.93f,1.04f);
                Face(hi,d,c,tint,mat,1);
                Face(a,c,b,side,mat,.8f); Face(b,c,d,side,mat,1);
                Face(a,b,e,side*.86f,mat); Face(b,f,e,side*.86f,mat);
                Face(lo,e,f,tint*.74f,mat);
            }
        }
        // Ellipsoid with shared vertices; inverse radii keep the normal correct on stretched forms.
        private void Oval(V p,float rx,float ry,float rz,Color color,int sides=10,int rings=5,float mat=1)
        {
            int bottom=Vertex(p-Y*ry,-Y,color*.84f,mat);
            int top=Vertex(p+Y*ry,Y,color,mat);
            for (int j=1;j<rings;j++)
            {
                float latitude=Mathf.PI*(j/(float)rings-.5f);
                float y=Mathf.Sin(latitude), radius=Mathf.Cos(latitude);
                int start=vertices.Count;
                for (int i=0;i<sides;i++)
                {
                    V d=Ring(Tau*i/sides)*radius;
                    V n=new(d.x/rx,y/ry,d.z/rz);
                    int a=Vertex(p+new V(d.x*rx,y*ry,d.z*rz),n.normalized,color*(.948f+y*.052f),mat);
                    int b=start+(i+1)%sides;
                    if (j==1) Indices(bottom,a,b);
                    else
                    {
                        Indices(a-sides,a,b);
                        Indices(a-sides,b,b-sides);
                    }
                    if (j==rings-1) Indices(a,top,b);
                }
            }
        }

        private void Fern(V p,float h,Color tint)
        {
            for (int j=0;j<9;j++)
            {
                V d=Ring(j*2.4f);
                V side=V.Cross(d,Y)*(h*.128f);
                V rib=p+(Y*.65f+d*.348f)*h;
                V tip=p+(d*(.546f+.042f*j)+Y*(1-j*.088f))*h;
                V shoulder=rib-Y*h*.086f;
                Face(p,shoulder+side,rib,tint,4,.42f);
                Face(p,rib,shoulder-side,tint*.84f,4,.34f);
                Face(shoulder+side,tip,rib,tint,4,1);
                Face(shoulder-side,rib,tip,tint*.94f,4,.83f);
            }
        }

        private void Rock(V p,float r,Color tint)
            => Boulder(p+Y*r*.22f,r,r*R(.6f,1.1f),r*.78f,tint,false,6,.26f);

        private static readonly Color
            bark=C(0x765030), wood=C(0xaa6e38), pine=C(0x297253), lime=C(0x92b23b),
            moss=C(0x57883b), stone=C(0x8c8c80), slate=C(0x556170), chalk=C(0xeae3cb),
            warm=C(0xffedbb), ice=C(0xe9f4ff), brass=C(0xe9ae48), copper=C(0xb95d35),
            red=C(0xba4531), azure=C(0x477c9a), ink=C(0x37303a), teal=C(0x2f9a81),
            aqua=C(0x60e5eb), violet=C(0xad7ed7);

        private static V AtLevel(V p,float height) => new(p.x,height,p.z);
        private V Ground(V p) => Surface(p.x,p.z).point;

        private void Fir(V p,float h,bool snowy=false)
        {
            h*=TreeScale;
            Color c=Color.Lerp(C(0x235744),C(0x528548),R());
            Post(p,.048f*h,.031f*h,h*.37f,bark,5);
            for (int s=0;s<3;s++)
            {
                float r=h*(.31f-.058f*s);
                V b=p+Y*h*(.18f+.185f*s);
                Post(b,r,0,h*.46f,c*(.84f+.115f*s),8,4);
                if (snowy) Post(b+Y*h*.085f,r*.87f,0,h*.4f,ice);
            }
        }

        private void Tree(V p,float h,Color tint)
        {
            h*=TreeScale;
            Post(p,.075f*h,.033f*h,h*.65f,bark,5);
            V head=p+Y*(h*.63f);
            Boulder(head,.45f*h,.37f*h,.41f*h,tint,true);
            Boulder(head+D(-.19f,-.11f,.105f)*h,h*.26f,h*.25f,h*.29f,tint*1.05f,true,6);
            Boulder(head+D(.23f,-.085f,-.04f)*h,h*.23f,h*.215f,h*.24f,tint*.92f,true,6);
        }

        private void Palm(V p,float h)
        {
            h*=TreeScale;
            V tip=p+D(R(-.1f,.1f),0,h);
            Beam(p,tip,.02f,.012f,bark);
            for (int i=0;i<7;i++)
            {
                V dir=Ring(i*Tau/7);
                V side=V.Cross(dir,Y)*.039f;
                V m=tip+dir*(h*.3f)+Y*R(.03f,.075f);
                V end=tip+dir*(h*.6f)-Y*R(0,.068f);
                Face(tip,m+side,m-side,lime);
                Face(m-side,m+side,end,moss);
            }
        }

        private void Grass(V p,float h,Color tint,int count=5)
        {
            for (int i=0;i<count;i++)
            {
                V q=p+Ring(i*2.4f)*h*.18f;
                V top=q+D(R(-.6f,.6f),R(-.42f,.42f),R(.6f,1.25f))*h;
                Face(q-X*h*.12f,top,q+X*h*.12f,tint*R(.94f,1.08f),4,1);
            }
        }
    }
}
