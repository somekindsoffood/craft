using UnityEngine;
using V = UnityEngine.Vector3;

internal sealed partial class MapScene3D
{
    private sealed partial class Builder
    {
        // 法器和地块使用同一局部空间，随整座建筑改变朝向，光芯不受地面阴影影响。
        private const float Radiant=3;

        private void RuneStone(V center,float radius,Color color)
        {
            V bottom=center-Y*(radius*1.52f);
            for (int i=0;i<6;i++)
            {
                V a=center+Ring(Tau*i/6)*radius;
                V b=center+Ring(Tau*(i+1)/6)*radius;
                Face(a,b,center+Y*(radius*1.69f),Color.Lerp(color,ice,.18f+.15f*(i%3)),Radiant);
                Face(b,a,bottom,color*(i%2==0?.85f:.62f),Radiant);
            }
        }

        private void GemOrbit(V p,float radius)
        {
            V tilt=D(-.14f,.24f,1);
            Hoop(p,tilt,radius,.009f,gilt,24);
            for(int j=0;j<5;j++)
            {
                V d=Ring((j+.25f)*Tau/5);
                V center=p+radius*(d-Y*V.Dot(d,tilt));
                RuneStone(center,j%2==0?.026f:.036f,j%2==0?lantern:C(0xc989ff));
            }
        }

        // 拱门内侧的螺旋由逐层转动的椭圆构成，留出石拱、门槛和外缘。
        private void Waygate(V p)
        {
            V center=p+D(0,.026f,.135f);
            V Point(float r,float a) => center+D(.129f*r*Mathf.Cos(a+r*2.7f),.026f*(1-r),.134f*r*Mathf.Sin(a+r*2.7f));
            for(int j=0;j<24;j++)
            {
                float a=Tau*j/24, b=Tau*(j+1)/24;
                Face(center,Point(.33f,a),Point(.33f,b),C(0x493288),Radiant);
                for(int k=1;k<=4;k++)
                {
                    float u=.16f+.17f*k, v=u+.17f;
                    float streak=.5f+.5f*Mathf.Cos(3*a);
                    Color c=Color.Lerp(C(0x372466),C(0x43ddff),v*v*(.5f+streak*.5f));
                    Quad(Point(u,a),Point(v,a),Point(v,b),Point(u,b),c,Radiant);
                }
            }
            Hoop(center,Z,.136f,.011f,glass,24);
            for(int k=-1;k<=1;k+=2)
            {
                V stone=p+D(k*.186f,-.021f,.128f);
                RuneStone(stone,.034f,glass);
                Beam(stone-Y*.084f,stone,.009f,.008f,brass,5,Metal);
            }
            StepSeal(p+D(0,-.128f,.032f),.101f);
        }

        private void StepSeal(V center,float radius)
        {
            Hoop(center,Y,radius,.008f,brass);
            for(int i=0;i<5;i++)
            {
                V a=center+Ring(i*Tau/5)*radius;
                V b=center+Ring((i+2)*Tau/5)*radius;
                Beam(a,b,.005f,.005f,glass,4,Radiant);
            }
        }

        // 两瓣有封边的书页、书脊与立起的金色星芒。
        private void Grimoire(V p,float scale)
        {
            V u=X*scale, v=D(0,.893f,.45f)*scale, up=D(0,-.45f,.893f)*scale;
            Beam(p-v*.102f,p+v*.102f,.026f*scale,.026f*scale,plum,6);
            for(int k=-1;k<=1;k+=2)
            {
                V a=p-u*(k*.003f), b=p+u*(k*.153f)+up*.047f;
                V z=v*.104f;
                Quad(a-z,b-z,b+z,a+z,midnight);
                Beam(a-z,b-z,.016f*scale,.016f*scale,lapis,5);
                Beam(b-z,b+z,.013f*scale,.013f*scale,brass,4,Metal);
                V q=a+up*.024f, r=b+up*.023f-u*(k*.014f), m=(q+r)*.5f+up*.022f;
                z*=.89f;
                Quad(q-z,m-z,m+z,q+z,warm,Radiant);
                Quad(m-z,r-z,r+z,m+z,marble,Radiant);
                Quad(a-z,q-z,r-z,b-z,limestone);
                for(int j=-1;j<=1;j++)
                {
                    V t=v*(j*.042f)+up*.007f;
                    Beam(V.Lerp(q,m,.41f)+t,V.Lerp(m,r,.61f)+t,.006f*scale,.005f*scale,bronze,4);
                }
            }
            RuneStone(p+up*.143f,.035f*scale,lantern);
        }

        private void MoonFlame(V center,float radius)
        {
            V last=center-Y*radius;
            for(int k=-1;k<=1;k+=2)
            {
                V a=last;
                for(int j=1;j<=7;j++)
                {
                    float angle=j*.315f;
                    V b=center+radius*(X*(k*Mathf.Sin(angle))-Y*Mathf.Cos(angle));
                    Beam(a,b,radius*.048f*(8-j),radius*.048f*(7-j),gilt,6,Metal);
                    a=b;
                }
            }
            V tip=center+Y*(1.34f*radius);
            V mid=center+D(-.33f,0,.64f)*radius;
            Beam(center-Y*(radius*.66f),center,radius*.08f,radius*.47f,C(0x149685),6);
            Beam(center,mid,radius*.47f,radius*.281f,C(0x40edcf),6,Radiant);
            Beam(mid,tip,radius*.28f,0,ice,6,Radiant);
            RuneStone(center-Z*(radius*.38f),radius*.165f,ice);
        }
    }
}
