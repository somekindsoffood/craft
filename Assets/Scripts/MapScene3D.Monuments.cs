using UnityEngine;
using V = UnityEngine.Vector3;

internal sealed partial class MapScene3D
{
    private sealed partial class Builder
    {
        // Six landmarks with distinct outlines even when their windows are sub-pixel.
        private void Exchange(V p)
        {
            Terrace(p,.411f,limestone,8);
            Steps(p-Z*.26f,.19f,3);
            p+=Y*.051f;
            LanternHall(p,.205f,.246f,marble,12);
            Post(p+Y*.24f,.237f,.238f,.042f,lapis,12);
            Post(p+Y*.279f,.241f,.21f,.024f,gilt,12);
            Dome(p+Y*.303f,.203f,gilt);
            for (int i=0;i<4;i++)
            {
                V q=p+Ring((i+.5f)*Tau/4)*.29f;
                LanternHall(q,.082f,.151f,limestone,8);
                Dome(q+Y*.15f,.093f,reef,false);
            }
            for (int k=-1;k<=1;k+=2)
            {
                Spire(p+D(.263f*k,.086f),.049f,.319f,lapis,marble);
                Pier(p+D(.092f*k,-.253f),.029f,.16f,marble);
            }
            Hip(p+D(0,-.221f,.157f),.245f,.126f,.1f,lapis);
            Arch(p-Z*.209f,-Z,.102f,.152f,ink);
        }

        private void Auction(V p)
        {
            Terrace(p,.418f,mortar);
            Steps(p-Z*.191f,.354f,5);
            V rear=p+D(0,.065f,.054f);
            LanternHall(rear,.261f,.243f,limestone,12);
            Band(rear+Y*.24f,.296f,.158f,.144f,wine,18,6);
            Post(rear+Y*.38f,.172f,.155f,.032f,brass,12);
            LanternHall(rear+Y*.407f,.1f,.098f,marble,8);
            Dome(rear+Y*.504f,.12f,wine,false);
            V basePoint=p+D(0,-.137f,.049f);
            Box(basePoint,.51f,.183f,.058f,limestone);
            for (int j=0;j<6;j++)
                Pier(basePoint+D((j-2.5f)*.084f,-.067f,.053f),.026f,.201f,marble);
            Box(basePoint+Y*.251f,.562f,.22f,.045f,marble);
            V peak=basePoint+D(0,-.116f,.41f);
            V eave=basePoint+D(0,-.116f,.294f);
            Face(eave-X*.282f,peak,eave+X*.282f,brass);
            Face(eave+D(-.217f,-.003f,.012f),peak+D(0,-.003f,-.021f),eave+D(.217f,-.003f,.012f),wine);
            for (int k=-1;k<=1;k+=2)
            {
                V corner=eave+X*k*.288f;
                if (k<0) Quad(corner,corner+Z*.246f,peak+Z*.246f,peak,wine,6);
                else Quad(corner,peak,peak+Z*.246f,corner+Z*.246f,wine,6);
                Beam(corner,peak,.011f,.011f,gilt,4);
                Pennant(p+D(.298f*k,-.084f),red,.317f);
            }
        }

        private void Crucible(V p)
        {
            Terrace(p,.401f,darkIron,8);
            p+=Y*.05f;
            Post(p,.293f,.208f,.263f,darkIron,20,Masonry);
            Post(p+Y*.205f,.247f,.23f,.048f,bronze,20,Metal);
            Band(p+Y*.252f,.19f,.229f,.142f,slate,20,Metal);
            for (int j=0;j<3;j++)
                Band(p+Y*(.258f+j*.047f),.205f+j*.013f,.207f+j*.013f,.014f,gilt,20,Metal);
            Post(p+Y*.391f,.25f,.235f,.046f,bronze,20);
            Post(p+Y*.436f,.186f,.186f,.004f,C(0x76241a),20);
            Post(p+Y*.44f,.158f,.155f,.004f,flame,20,5);
            for (int i=0;i<10;i++)
            {
                V d=Ring(i*Tau/10);
                Box(p+d*.207f+Y*.434f,.047f,.054f,.032f,darkIron,i*Tau/10);
                V jet=p+d*R(.026f,.123f)+Y*.444f;
                V tip=jet+D(-.027f,.023f,R(.048f,.13f));
                V bend=V.Lerp(jet,tip,.528f)+d*.019f;
                Beam(jet,bend,.038f,.024f,i%2==0 ? flame : gilt,7,3);
                Beam(bend,tip,.024f,0,i%2==0 ? lantern : flame,7,3);
                if (i%3==0) Oval(tip+Y*.021f,.008f,.014f,.008f,gilt,6,3,3);
            }
            for (int i=0;i<8;i++)
            {
                V d=Ring(Tau*i/8);
                Beam(p+d*.31f,p+d*.223f+Y*.366f,.048f,.028f,bronze,5);
                V a=p+d*.278f+Y*.054f;
                Beam(a,p+d*.219f+Y*.192f,.029f,.023f,flame,4,3);
            }
            for (int k=-1;k<=1;k+=2)
            {
                V chimney=p+D(.234f*k,.14f);
                float h=k<0 ? .426f : .337f;
                Post(chimney,.091f,.068f,h,darkIron,12,Masonry);
                Post(chimney+Y*h,.086f,.081f,.035f,bronze,12,Metal);
                Post(chimney+Y*(h+.034f),.068f,.065f,.004f,ink,12);
                Post(chimney+Y*(h+.038f),.052f,.051f,.004f,flame,12,3);
                for (int j=0;j<2;j++) Band(chimney+Y*(h*.64f+j*.055f),.081f,.081f,.018f,brass,12,Metal);
            }
            Box(p-Z*.297f,.193f,.077f,.173f,ink);
            Arch(p-Z*.339f,-Z,.126f,.153f,flame,3);
            Slab(p-Z*.358f,.121f,.14f,bronze);
            Box(p+D(0,-.369f,.027f),.081f,.11f,.007f,lantern,0,3);
        }

        private void SkyAnvil(V p)
        {
            Terrace(p,.41f,limestone,8);
            for (int j=0;j<3;j++)
            {
                V a=p+Y*(.05f+.062f*j);
                float r=.321f-j*.045f;
                Post(a,r,r*.959f,.051f,lapis,8);
                Post(a+Y*.049f,r*.976f,r*.93f,.016f,brass,8);
            }
            Steps(p-Z*.221f,.132f,6,.036f,.028f);
            for (int j=0;j<4;j++)
            {
                V d=Ring(Tau/4*(j+.5f));
                V q=p+d*.317f+Y*.044f;
                float h=d.z>0 ? .319f : .146f;
                Post(q,.055f,.035f,h,marble,4);
                Band(q+Y*(h-.026f),.043f,.053f,.027f,bronze,4,Metal);
                Post(q+Y*h,.051f,0,.092f,gilt,4);
            }
            p+=Y*.241f;
            Post(p,.183f,.087f,.117f,darkIron,12,Metal);
            Band(p+Y*.084f,.126f,.102f,.031f,bronze,12,Metal);
            Post(p+Y*.11f,.091f,.168f,.094f,slate,12,Metal);
            for (int j=0;j<8;j++)
            {
                V face=Ring(j*Tau/8);
                Beam(p+face*.163f+Y*.022f,p+face*.101f+Y*.098f,.014f,.011f,pewter,5,Metal);
            }
            Box(p+Y*.187f,.399f,.191f,.115f,darkIron);
            Box(p+Y*.282f,.421f,.208f,.035f,C(0x9db6c8),0,Metal);
            V rune=p+Y*.32f;
            Hoop(rune,Y,.078f,.008f,bronze,8);
            for (int i=0;i<4;i++)
            {
                V d=Ring(i*Tau/4);
                Beam(rune+d*.014f,rune+d*.059f,.012f,.005f,midnight,4);
            }
            V horn=p+D(-.264f,0,.27f);
            Beam(p+D(-.155f,0,.25f),horn,.091f,.056f,slate,12,Metal);
            Beam(horn,p+D(-.378f,0,.295f),.056f,.011f,pewter,12,Metal);
            for (int k=-1;k<=1;k+=2)
                Beam(p+D(k*.148f,-.099f,.256f),p+D(k*.148f,-.111f,.256f),.015f,.012f,brass,8,Metal);
            Box(p+D(.22f,0,.25f),.108f,.166f,.053f,bronze);
            Box(p+D(0,-.097f,.22f),.342f,.009f,.021f,gilt);
            Crystal(p+D(0,-.106f,.176f),.041f,.12f,glass);
        }

        private void Mirror(V p)
        {
            Terrace(p,.37f,marble);
            Steps(p-Z*.202f,.18f,4);
            Post(p+Y*.052f,.24f,.156f,.119f,reef,10);
            Post(p+Y*.166f,.181f,.146f,.037f,brass,10);
            V lens=p+Y*.442f;
            V n=D(0,-.897f,.443f).normalized;
            V up=V.Cross(X,n);
            const int sectors=36;
            Hoop(lens,n,.213f,.028f,gilt,sectors);
            Beam(lens-n*.014f,lens,.21f,.199f,lapis,sectors);
            V front=lens+n*.025f;
            int center=Vertex(front,n,C(0x37c2ce),3);
            for (int i=0;i<sectors;i++)
            {
                float t=i*Tau/sectors;
                V d=X*Mathf.Cos(t)+up*Mathf.Sin(t);
                Color gradient=Color.Lerp(C(0x11679d),glass,.5f+.5f*Mathf.Sin(t));
                int inner=Vertex(lens+n*.014f+d*.158f,n,gradient,3);
                Vertex(lens+n*.003f+d*.196f,n,gradient*.72f,3);
                int next=center+1+2*((i+1)%sectors);
                Indices(center,inner,next);
                Indices(inner,inner+1,next);
                Indices(next,inner+1,next+1);
            }
            V sheen=front-X*.071f+up*.078f;
            V line=X*.048f+up*.046f, width=X*.013f-up*.012f;
            Quad(sheen-line,sheen-line+width,sheen+line+width,sheen+line,ice,3);
            sheen+=width*2.2f;
            Quad(sheen-line*.65f,sheen-line*.65f+width*.53f,sheen+line*.65f+width*.53f,sheen+line*.65f,ice,3);
            for (int j=0;j<12;j++)
            {
                V d=X*Mathf.Cos(j*Tau/12)+up*Mathf.Sin(j*Tau/12);
                Beam(lens+d*.221f,lens+d*(j%3==0 ? .295f : .259f),.027f,0,brass,6,Metal);
                V stud=lens+d*.213f+n*.023f;
                Beam(stud,stud+n*.014f,.012f,.008f,j%3==0 ? reef : marble,7,Metal);
            }
            for (int k=-1;k<=1;k+=2)
            {
                V q=p+D(k*.254f,0,.06f);
                Post(q,.087f,.035f,.362f,marble,6);
                Post(q+Y*.357f,.058f,.052f,.048f,brass);
                Post(q+Y*.401f,.042f,0,.134f,teal,6);
                Beam(q-X*k*.171f+Y*.086f,q+Y*.248f,.045f,.025f,limestone);
            }
        }

        private void Arena(V p)
        {
            // The near side is cut down to expose the sandy floor and banked seats.
            const int bays=18;
            int first=vertices.Count;
            Post(p,.423f,.412f,.052f,mortar,bays);
            Post(p+Y*.05f,.356f,.34f,.021f,C(0xf2bd6f),bays);
            for (int i=0;i<bays;i++)
            {
                float angle=Tau*i/bays;
                V d=Ring(angle), next=Ring(angle+Tau/bays), outwards=Ring(angle+Tau/(2*bays));
                int rows=outwards.z<-.39f ? 1 : outwards.z>.37f ? 3 : 2;
                for (int j=0;j<rows;j++)
                {
                    V level=p+Y*(.051f+j*.115f);
                    V a=level+d*.397f, b=level+next*.397f;
                    Quad(a,a+Y*.117f,b+Y*.117f,b,limestone,Masonry);
                    Arch((a+b)*.5f+outwards*.002f,outwards,.078f,.093f,ink);
                    Box(a,.024f,.028f,.108f,marble,angle);
                    float r=.169f+.063f*j;
                    for (int step=0;step<3;step++)
                    {
                        float inner=r+step*.021f, outer=inner+.021f;
                        V seat=level+Y*(step*.038f), top=seat+Y*.039f;
                        Quad(seat+next*inner,top+next*inner,top+d*inner,seat+d*inner,
                            i%3==0 ? mortar : j==1 ? red : copper);
                        Quad(top+d*outer,top+d*inner,top+next*inner,top+next*outer,
                            i%3==0 ? marble : j==1 ? tileRed : limestone);
                    }
                    if (j==rows-1)
                    {
                        V ledge=level+Y*.116f;
                        V innerA=ledge+d*(r+.062f), innerB=ledge+next*(r+.062f);
                        Quad(ledge+d*.411f,innerA,innerB,ledge+next*.411f,limestone);
                        Beam(innerA,innerB,.009f,.009f,bronze,4);
                        // A balustrade above the front arches and a radial joint in each bay.
                        Beam(ledge+d*.371f,ledge+next*.371f,.014f,.014f,marble,4);
                        Beam(innerA,ledge+d*.368f,.006f,.006f,mortar,4);
                    }
                    Beam(a+Y*.106f,b+Y*.106f,.013f,.013f,marble,4);
                }
                if (rows==3 && i%2==0) Pennant(p+d*.362f+Y*.392f,red,.112f);
                if (rows==1 && i%2==0)
                {
                    V q=p+d*.413f+Y*.164f;
                    V side=V.Cross(d,Y)*.029f;
                    Face(q-side,q+side,q-Y*.089f,red,3);
                }
            }
            Box(p+D(0,-.408f,.026f),.162f,.067f,.172f,limestone,0,Masonry);
            Arch(p+D(0,-.444f,.028f),-Z,.11f,.142f,midnight);
            Box(p+D(0,-.408f,.189f),.183f,.083f,.024f,bronze);
            Steps(p-Z*.439f,.117f,2,.016f,.021f);
            for (int j=first;j<vertices.Count;j++)
            {
                V a=vertices[j], n=normals[j];
                a.z=p.z+(a.z-p.z)*.78f;
                vertices[j]=a;
                normals[j]=new V(n.x,n.y,n.z/.78f).normalized;
            }
        }

        private void Battlement(V p,float r,int sides,float height,Color stonework)
        {
            for (int j=0;j<sides;j++)
            {
                float angle=Tau*j/sides;
                V outwards=Ring(angle);
                V q=p+outwards*r;
                float length=2.04f*r*Mathf.Tan(Mathf.PI/sides);
                float tangent=angle+Tau*.25f;
                Box(q,length,.061f,height,stonework,tangent,Masonry);
                Box(q+Y*height,length,.071f,.017f,limestone,tangent);
                for (int i=-1;i<=1;i++)
                    Box(q+Y*(height+.016f)+Ring(tangent)*i*length*.322f,length*.164f,.058f,.028f,stonework,tangent);
            }
            Box(p-Z*r,.171f,.101f,height+.071f,stonework);
            Arch(p-Z*(r+.052f),-Z,.119f,height+.06f,limestone);
            Arch(p-Z*(r+.056f),-Z,.089f,height+.031f,midnight);
            Steps(p-Z*(r+.049f),.11f,3,.016f,.026f);
        }

        private void Castle(V p,SettlementRace race,bool fort=false)
        {
            bool dwarf=race==SettlementRace.Dwarf;
            Terrace(p,.45f,dwarf ? slate : limestone,dwarf ? 8 : 12);
            p+=Y*.048f;
            if (race==SettlementRace.Elf)
            {
                // A grove around the slender central palace, with curved flying buttresses.
                Post(p,.323f,.274f,.086f,marble,12);
                Spire(p+Y*.053f,.121f,.346f,reef,marble);
                for (int j=0;j<6;j++)
                {
                    V dir=Ring(j*Tau/6), q=p+dir*.286f;
                    float h=.255f+.081f*dir.z;
                    Spire(q,.068f,h,teal,marble);
                    Beam(q+Y*h*.707f,p+dir*.113f+Y*.295f,.033f,.021f,marble,5);
                    if (j!=4) Cypress(p+Ring((j+.5f)*Tau/6)*.352f,.27f);
                }
                Steps(p-Z*.216f,.128f);
                Arch(p-Z*.133f+Y*.082f,-Z,.085f,.182f,lapis);
                return;
            }
            Battlement(p,.332f,dwarf ? 8 : 12,dwarf ? .141f : .101f,dwarf ? slate : chalk);
            if (dwarf)
            {
                Post(p,.29f,.245f,.225f,darkIron);
                Post(p+Y*.218f,.271f,.284f,.04f,bronze);
                LanternHall(p+Y*.256f,.203f,.117f,slate,8);
                Band(p+Y*.373f,.243f,.12f,.124f,C(0xb77b38),8,6);
                for (int j=0;j<8;j++)
                {
                    V d=Ring(j*Tau/8);
                    Beam(p+d*.247f+Y*.373f,p+d*.121f+Y*.493f,.015f,.009f,brass,6,Metal);
                    V stud=p+d*.274f+Y*.237f;
                    Beam(stud,stud+d*.015f,.017f,.011f,gilt,6,Metal);
                }
                Post(p+Y*.493f,.119f,.093f,.037f,gilt,12,Metal);
                Post(p+Y*.523f,.077f,.055f,.022f,flame,8,3);
                for (int i=0;i<4;i++)
                {
                    V d=Ring((i+.5f)*Tau/4), q=p+d*.327f;
                    float h=d.z>0 ? .344f : .207f;
                    Post(q,.098f,.079f,h,slate,6);
                    Band(q+Y*(h-.036f),.086f,.088f,.025f,darkIron,6,Metal);
                    Post(q+Y*h,.101f,.115f,.039f,bronze,6);
                    for (int j=0;j<6;j++)
                    {
                        V vent=Ring((j+.5f)*Tau/6);
                        Arch(q+vent*.077f+Y*(h-.092f),vent,.023f,.047f,lantern,3);
                    }
                    Post(q+Y*(h+.036f),.091f,.046f,.053f,bronze,6);
                    Post(q+Y*(h+.084f),.049f,.028f,.018f,gilt,6);
                }
                return;
            }
            Color roof=fort ? C(0x475964) : lapis;
            Hall(p-Z*.059f,.333f,.208f,.248f,roof,marble);
            if (fort)
            {
                Box(p+D(0,.082f,.094f),.303f,.241f,.237f,mortar);
                Battlement(p+D(0,.082f,.318f),.129f,8,.051f,limestone);
                Pennant(p+D(0,.06f,.349f),red);
            }
            else
            {
                Spire(p+Z*.079f,.108f,.371f,lapis,marble);
                Spire(p+D(-.168f,.072f),.071f,.28f,lapis,marble);
                Spire(p+D(.147f,.108f),.067f,.328f,azure,marble);
                Pennant(p+D(0,.078f,.569f),tileRed,.149f);
            }
            for (int j=0;j<6;j++)
            {
                V d=Ring(j*Tau/6);
                V q=p+d*.337f;
                if (fort)
                {
                    Post(q,.081f,.087f,.191f,stone);
                    Post(q+Y*.19f,.091f,.091f,.033f,limestone);
                    Post(q+Y*.221f,.073f,0,.067f,blueSlate);
                }
                else Spire(q,.057f,.192f+.044f*d.z,roof,chalk);
            }
        }

        private void Observatory(V p,bool armillary)
        {
            Terrace(p,.348f,mortar);
            Steps(p-Z*.192f,.142f);
            p+=Y*.051f;
            LanternHall(p,.218f,.172f,armillary ? midnight : lapis,12);
            Post(p+Y*.17f,.253f,.252f,.035f,brass,12);
            if (armillary)
            {
                V hub=p+Y*.412f;
                Post(p+Y*.205f,.108f,.072f,.168f,bronze);
                Hoop(hub,Vector3.forward,.216f,.022f,gilt);
                Hoop(hub,new V(.791f,.434f,.231f),.193f,.016f,brass);
                Hoop(hub,new V(-.299f,.863f,.461f),.228f,.016f,brass);
                Boulder(hub,.091f,.089f,.091f,reef,false,9,.03f);
                for (int i=0;i<3;i++)
                    Crystal(p+Ring(i*Tau/3+.42f)*.283f,.036f,.16f,glass);
            }
            else
            {
                Dome(p+Y*.205f,.195f,azure,false);
                V a=p+Y*.307f, b=p+D(-.306f,-.103f,.517f);
                Beam(a,b,.047f,.074f,bronze,10);
                Beam(V.Lerp(a,b,.8f),b,.085f,.085f,gilt,10);
                Beam(b,b+(b-a)*.034f,.065f,.061f,midnight,10);
            }
        }
    }
}
