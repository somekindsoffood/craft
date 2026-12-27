using UnityEngine;
using V = UnityEngine.Vector3;

internal sealed partial class MapScene3D
{
    private sealed partial class Builder
    {
        private void Barrel(V p,float r)
        {
            Band(p,r*.838f,r,r*.762f,oak,12);
            Post(p+Y*r*.76f,r,r*.838f,r*.767f,wood,12);
            for (int j=0;j<3;j++)
            {
                float ring=j==1 ? 1.02f : .94f;
                Band(p+Y*r*(.136f+j*.588f),r*ring,r*ring,r*.126f,darkIron,12,Metal);
            }
            Post(p+Y*r*1.519f,r*.785f,r*.767f,r*.03f,ochre,12);
            Beam(p+D(-.704f*r,0,1.557f*r),p+D(.706f*r,0,1.557f*r),.003f,.003f,oak,4);
        }

        private void Fence(V p,float length,float angle)
        {
            V d=Ring(angle);
            for (int i=-1;i<=1;i++)
                Post(p+d*(length*.5f*i),.019f,.015f,.132f,wood,4);
            for (int i=0;i<2;i++) Box(p+Y*(.043f+i*.055f),length,.022f,.021f,oak,angle);
            for (int k=-1;k<=1;k+=2)
                Beam(p+d*(k*.019f)+Y*.043f,p+d*(k*(length*.5f-.019f))+Y*.096f,.009f,.009f,wood,4);
        }

        private void Farm(V p,bool manor)
        {
            Field(p+D(.008f,-.161f),.542f,.207f);
            if (manor)
            {
                Hall(p+D(.089f,.093f),.335f,.236f,.223f,blueSlate,marble);
                Spire(p+D(-.117f,.085f),.094f,.263f,blueSlate,limestone);
                for (int j=0;j<3;j++) Cypress(p+D(-.279f,.192f-j*.128f),.263f);
            }
            else
            {
                Hall(p+D(-.087f,.083f),.312f,.22f,.169f,thatch,warm,-.12f);
                Post(p+D(.169f,.12f),.081f,.081f,.231f,C(0xe5cb86),10);
                Post(p+D(.169f,.12f,.23f),.093f,0,.103f,patina,12);
                Fence(p+D(.267f,.063f),.226f,Tau*.25f);
            }
        }

        private void TimberYard(V p)
        {
            Fir(p+D(-.172f,.17f),.411f);
            Fir(p+D(-.282f,.044f),.311f);
            Hall(p+D(.081f,.142f),.274f,.189f,.145f,reef,wood);
            Logs(p+D(-.091f,-.161f),.874f);
            V saw=p+D(.179f,-.085f,.106f);
            Beam(saw+Z*.021f,saw-Z*.012f,.094f,.094f,slate,10);
            Beam(saw,saw-Z*.023f,.048f,.048f,brass,8);
            Box(p+D(.166f,-.06f),.273f,.102f,.093f,oak);
        }

        private void Ranch(V p)
        {
            Hall(p+D(-.123f,.143f),.286f,.192f,.164f,olive,limestone);
            Box(p+D(-.125f,.044f),.124f,.012f,.138f,oak);
            Fence(p+D(.237f,.054f),.365f,Tau*.25f);
            Fence(p+D(-.026f,-.233f),.451f,.061f);
            for (int i=0;i<3;i++)
            {
                V a=p+D(.109f-i*.14f,.035f-(i%2)*.137f,.086f);
                Oval(a,.079f,.056f,.056f,marble,10,6);
                V head=a+D(.067f,-.028f,.004f);
                Oval(head,.034f,.036f,.033f,ink,8,5);
                for (int k=-1;k<=1;k+=2)
                {
                    V ear=head+D(.011f,k*.041f,.023f);
                    Oval(ear,.012f,.009f,.021f,bark,6,3);
                    for (int leg=-1;leg<=1;leg+=2)
                        Post(a+D(.042f*k,.022f*leg,-.086f),.009f,.012f,.055f,ink,5);
                }
            }
        }

        private void Winch(V p)
        {
            V top=p+Y*.449f;
            Post(p,.034f,.029f,.463f,oak,5);
            V tip=top+D(-.314f,-.044f,.064f);
            Beam(top+X*.095f,tip,.027f,.021f,wood,4);
            Beam(p+Y*.235f,top+D(-.201f,-.032f,.034f),.016f,.016f,oak,4);
            V load=tip-Y*.185f;
            Beam(tip,load,.007f,.007f,ink,4);
            Post(load-Y*.057f,.043f,.062f,.06f,bronze,10);
            Post(load,.064f,.064f,.012f,darkIron,10);
            Post(load+Y*.011f,.055f,.048f,.004f,slate,10);
            Hoop(tip,Z,.028f,.009f,brass,12);
            Beam(tip-Y*.016f,p+D(.018f,-.024f,.148f),.005f,.005f,bark,4);
            Beam(p+D(0,.051f,.151f),p+D(0,-.054f,.151f),.041f,.041f,wood,10);
            Gear(p+D(0,-.06f,.151f),.053f);
        }

        private void Derrick(V p,bool tall)
        {
            float h=tall ? .519f : .398f;
            if (!tall)
            {
                Tent(p+D(-.17f,.031f),.138f,brass);
                p+=X*.114f;
            }
            else Terrace(p,.238f,stone,8);
            for (int i=0;i<4;i++)
            {
                V d=Ring((i+.5f)*Tau/4), a=p+d*.218f, b=p+d*.081f+Y*h;
                Beam(a,b,.024f,.02f,tall ? darkIron : bark,4);
                V side=Ring((i+1.5f)*Tau/4);
                Beam(a+Y*.068f,p+side*.154f+Y*h*.53f,.013f,.012f,bronze,4);
                Beam(p+side*.154f+Y*h*.53f,b,.011f,.011f,wood,4);
                for (int j=1;j<=2;j++)
                    Beam(p+d*.153f+Y*h*(.527f+j*.064f),p+side*.153f+Y*h*(.527f+j*.064f),
                        .006f,.006f,bronze,4);
            }
            for (int i=0;i<3;i++)
            {
                float r=.27f-.049f*i;
                Box(p+Y*h*(.156f+i*.403f),r,r,.024f,i==0 ? slate : bronze);
            }
            Hip(p+Y*h,.186f,.171f,.087f,tall ? pewter : brass);
            Post(p,.062f,.034f,h*.89f,gilt,12,Metal);
            for (int j=0;j<6;j++)
                Band(p+Y*h*(.236f+.105f*j),.059f-j*.002f,.065f-j*.003f,.017f,darkIron,10);
            if (tall) Barrel(p+D(.202f,-.13f),.066f);
            else Crystal(p+D(.054f,-.187f),.048f,.155f,aqua,.041f);
        }

        private void Forge(V p,Color roof,bool goblin)
        {
            Hall(p+D(-.088f,.038f),.334f,.253f,.183f,roof,mortar);
            V q=p+D(.138f,-.031f);
            Post(q,.146f,.096f,.216f,darkIron);
            Post(q+Y*.211f,.124f,.103f,.048f,bronze);
            Arch(q-Z*.14f,-Z,.136f,.157f,copper);
            Arch(q-Z*.142f,-Z,.108f,.134f,flame,3);
            Arch(q-Z*.144f,-Z,.059f,.083f,lantern,3);
            for (int i=0;i<(goblin ? 1 : 2);i++)
            {
                V chimney=q+D(-.113f*i,.054f,.225f);
                float h=.217f-i*.064f;
                Post(chimney,.061f,.052f,h,slate);
                Post(chimney+Y*h,.069f,.08f,.034f,copper,8,Metal);
                Post(chimney+Y*(h+.033f),.061f,.061f,.013f,darkIron);
                Post(chimney+Y*(h+.045f),.041f,.038f,.006f,flame,8,3);
            }
            if (goblin) Gear(p+D(-.111f,-.143f,.137f),.116f);
            else Box(p+D(-.117f,-.154f),.186f,.12f,.096f,darkIron);
        }

        private void Gear(V hub,float r)
        {
            Hoop(hub,Z,r*.764f,r*.191f,brass,10);
            for (int i=0;i<8;i++)
            {
                V d=new V(Mathf.Cos(i*Tau/8),Mathf.Sin(i*Tau/8),0);
                Beam(hub+d*r*.71f,hub+d*r*1.077f,r*.159f,r*.159f,bronze,4);
                if (i%2==0) Beam(hub,hub+d*r*.767f,.011f,.011f,brass,4);
            }
            Beam(hub+Z*.087f,hub-Z*.028f,r*.223f,r*.231f,slate);
        }

        private void Workshop(V p)
        {
            Hall(p+Z*.083f,.441f,.268f,.205f,azure,limestone);
            V stack=p+D(.12f,.112f,.196f);
            Box(stack,.072f,.073f,.19f,bronze,0,Masonry);
            Box(stack+Y*.183f,.097f,.098f,.024f,limestone);
            Box(stack+Y*.205f,.061f,.062f,.006f,ink);
            Gear(p+D(-.063f,-.127f,.153f),.149f);
            Barrel(p+D(.172f,-.124f),.068f);
        }

        private void Tannery(V p)
        {
            Hall(p+D(-.086f,.139f),.307f,.202f,.15f,C(0xb36a29),wood);
            V q=p+D(-.083f,-.14f);
            Box(q+Y*.226f,.342f,.021f,.027f,oak);
            for (int k=-1;k<=1;k+=2)
            {
                Post(q+X*k*.142f,.016f,.014f,.266f,bark,4);
                V d=q+X*(k*.078f)-Z*.016f;
                Color leather=k>0 ? warm : copper;
                V lastL=d+D(-.052f,0,.224f), lastR=d+D(.057f,0,.224f);
                for (int j=1;j<=5;j++)
                {
                    float half=j==2 || j==4 ? .043f : .058f;
                    V next=d+D(0,-.014f*Mathf.Sin(j*.87f),.224f-.033f*j);
                    V l=next-X*half, r=next+X*half-Y*(j==5 ? .021f : 0);
                    Quad(l,lastL,lastR,r,leather);
                    if (j%2==0) Beam(l,r,.004f,.004f,leather*.841f,4);
                    lastL=l; lastR=r;
                }
                Beam(d+D(-.05f,0,.216f),d+D(-.05f,.009f,.25f),.007f,.007f,warm,4);
                Barrel(p+D(.196f,.078f*k),.072f);
            }
        }

        private void Awning(V p,float w,Color cloth,Color stripe)
        {
            Box(p-Z*.065f,w,.086f,.078f,wood);
            for (int k=-1;k<=1;k+=2) Post(p+D(k*w*.459f,-.088f),.011f,.011f,.183f,bark,4);
            for (int j=0;j<5;j++)
            {
                Color c=j%2==0 ? cloth : stripe;
                V a=p+D((j-2.5f)*w/5,-.125f,.18f), b=a+X*w*.2f;
                V back=D(0,.187f,.046f);
                V prev=a;
                for (int i=1;i<=5;i++)
                {
                    float t=i*.2f;
                    V edge=a+back*t+Y*(.034f*Mathf.Sin(t*Mathf.PI));
                    V span=b-a;
                    Quad(prev,edge,edge+span,prev+span,c*(.862f+.14f*t),3);
                    Beam(prev,edge,.004f,.004f,c*.831f,4);
                    prev=edge;
                }
                V mid=(a+b)*.5f;
                for (int i=0;i<6;i++)
                {
                    V Hem(float t) => mid+X*(w*.1f*Mathf.Cos(t))+Y*(-.035f*Mathf.Sin(t));
                    Face(mid,Hem((i+1)*Mathf.PI/6),Hem(i*Mathf.PI/6),c*.86f,3);
                }
                V basket=p+D((j-2)*w/5,-.069f,.078f);
                Box(basket,w*.178f,.075f,.023f,oak);
                for (int k=-1;k<=1;k++) Oval(basket+D(.014f*k,.012f*(k%2),.03f),
                    .013f,.014f,.013f,j%2==0 ? gilt : red,5,3);
            }
        }

        private void Bazaar(V p)
        {
            Tent(p+D(-.126f,.108f),.171f,plum);
            Tent(p+D(.144f,.085f),.14f,reef);
            Awning(p-Z*.161f,.414f,plum,warm);
            Barrel(p+D(.247f,-.104f),.056f);
        }

        private void Warehouse(V p)
        {
            Hall(p+D(-.115f,.062f),.298f,.238f,.207f,reef,limestone);
            Winch(p+D(.19f,.104f));
            Awning(p+D(.013f,-.129f),.327f,reef,marble);
        }

        private void Harbor(V p)
        {
            for (int j=0;j<6;j++) Box(p+D(0,.2f-j*.073f),.591f,.071f,.068f,wood);
            Tent(p+D(-.11f,.103f,.067f),.153f,lapis);
            Awning(p+D(-.081f,-.062f,.067f),.283f,brass,warm);
            for (int i=-1;i<=1;i++)
            {
                V pile=p+D(i*.257f,-.195f);
                Post(pile,.024f,.024f,.123f,oak,8);
                Band(pile+Y*.091f,.027f,.027f,.013f,limestone,8);
            }
            V mast=p+D(.23f,.031f,.069f);
            Post(mast,.014f,.011f,.399f,bark,6);
            Face(mast+Y*.112f,mast+Y*.387f,mast+D(.144f,0,.121f),warm,3);
            Face(mast+Y*.132f,mast+D(-.148f,0,.162f),mast+Y*.323f,lapis,3);
            Barrel(p+D(.211f,-.137f,.062f),.054f);
        }

        private void Caravan(V p,bool inn)
        {
            Hall(p+D(.102f,.119f),.296f,.212f,.163f,ochre,limestone);
            if (inn)
            {
                LanternHall(p+D(-.144f,.061f),.138f,.196f,limestone,8);
                Dome(p+D(-.144f,.061f,.196f),.149f,reef);
                Palm(p+D(.258f,-.047f),.372f);
                Awning(p+D(.047f,-.133f),.298f,brass,midnight);
            }
            else
            {
                Tent(p+D(-.174f,.089f),.146f,brass);
                V q=p-Z*.156f;
                Box(q+Y*.074f,.327f,.153f,.062f,wood);
                Beam(q+D(-.14f,0,.153f),q+D(.142f,0,.153f),.092f,.091f,warm,10);
                for (int k=-1;k<=1;k+=2)
                {
                    V hub=q+D(.096f*k,-.092f,.068f);
                    Hoop(hub,Z,.061f,.011f,oak,14);
                    for (int j=0;j<4;j++)
                    {
                        V spoke=D(Mathf.Cos(j*Tau/8),0,Mathf.Sin(j*Tau/8))*.061f;
                        Beam(hub-spoke,hub+spoke,.005f,.005f,wood,4);
                    }
                    Beam(hub,hub-Z*.016f,.015f,.015f,brass,6);
                    Hoop(q+D(.104f*k,0,.153f),X,.092f,.006f,wood,12);
                }
            }
        }

        private void Inn(V p)
        {
            Hall(p+D(-.082f,.054f),.313f,.223f,.24f,patina,limestone);
            Hall(p+D(.139f,-.04f),.178f,.246f,.157f,wood,warm,.18f);
            Box(p+D(-.142f,.068f,.257f),.051f,.059f,.155f,stone);
            Post(p+D(-.203f,-.154f),.016f,.016f,.235f,oak,5);
            Box(p+D(-.135f,-.154f,.199f),.165f,.021f,.025f,oak);
            Box(p+D(-.101f,-.154f,.118f),.087f,.031f,.076f,brass);
            Barrel(p+D(.166f,-.207f),.056f);
        }

        private void Hunting(V p,bool estate)
        {
            Fir(p+D(-.177f,.151f),.413f);
            Fir(p+D(.164f,.162f),.287f);
            Hall(p+D(-.058f,.03f),.297f,.212f,.17f,C(0x24624a),wood);
            if (estate)
            {
                V stand=p+D(.191f,.077f);
                for (int k=-1;k<=1;k+=2)
                    Post(stand+X*k*.062f,.017f,.014f,.279f,oak,5);
                Box(stand+Y*.168f,.163f,.123f,.046f,wood);
                Hip(stand+Y*.276f,.157f,.122f,.056f,C(0x24624a));
                Stag(p+D(.133f,-.19f),.765f,-1,copper,true);
                Fence(p+D(-.177f,-.177f),.219f,-.419f);
            }
            else
            {
                Logs(p+D(-.081f,-.146f),.588f);
                for (int k=-1;k<=1;k+=2)
                    Beam(p+D(.123f,-.162f),p+D(.159f+.071f*k,-.103f,.232f),.012f,.016f,bark);
            }
        }

        private void Garrison(V p,bool arsenal)
        {
            Terrace(p,.359f,mortar,8);
            p+=Y*.047f;
            Color roof=arsenal ? lapis : tileRed;
            Hall(p+D(-.049f,.083f),.346f,.201f,.216f,roof,limestone);
            if (arsenal)
            {
                Spire(p+D(.173f,.086f),.089f,.259f,roof,marble);
                for (int k=-1;k<=1;k+=2)
                    Beam(p+D(k*.118f,-.144f,.043f),p+D(k*-.122f,-.144f,.281f),.022f,.017f,ice,5);
            }
            else
            {
                Tent(p+D(.183f,-.098f),.128f,tileRed);
                Tent(p+D(-.12f,-.143f),.11f,warm);
                Pennant(p+D(-.211f,.04f),tileRed,.376f);
            }
        }

        private void Lookout(V p,bool border)
        {
            if (border)
            {
                Battlement(p,.227f,8,.081f,stone);
                Spire(p+Z*.059f,.109f,.341f,blueSlate,limestone);
                Pennant(p+D(.159f,.097f),tileRed,.344f);
                return;
            }
            for (int j=0;j<4;j++)
            {
                V d=Ring((j+.5f)*Tau/4), a=p+d*.168f;
                Beam(a,p+d*.124f+Y*.442f,.024f,.016f,oak,4);
                Beam(a,p+Ring((j+1.5f)*Tau/4)*.143f+Y*.258f,.014f,.013f,wood,4);
            }
            Box(p+Y*.26f,.254f,.251f,.056f,wood);
            Hip(p+Y*.434f,.261f,.253f,.139f,ochre);
            for (int j=0;j<4;j++) Box(p+D(0,-.123f,.072f+j*.049f),.126f,.019f,.017f,wood);
            for (int k=-1;k<=1;k+=2)
                Beam(p+D(.056f*k,-.141f),p+D(.056f*k,-.105f,.263f),.009f,.009f,bark,4);
            Pennant(p+Y*.551f,red,.136f);
            Fence(p+D(-.193f,.021f),.316f,1.25f);
        }

        private void Guild(V p)
        {
            Terrace(p,.361f,limestone);
            p+=Y*.054f;
            Hall(p+D(-.009f,.044f),.388f,.191f,.245f,mulberry,marble);
            Hall(p-Z*.052f,.224f,.231f,.202f,lapis,limestone);
            Spire(p+D(-.191f,.045f),.074f,.343f,mulberry,marble);
            Pennant(p+D(.182f,-.118f),gilt,.293f);
            Steps(p-Z*.172f,.147f,3);
        }

        private void Alchemy(V p)
        {
            LanternHall(p+Z*.073f,.154f,.17f,slate);
            V q=p+D(0,.072f,.168f);
            Band(q,.214f,.102f,.127f,mulberry,10,6);
            Beam(q+Y*.126f,q+D(-.083f,0,.347f),.105f,0,mulberry,10,6);
            V vat=p+D(.139f,-.123f);
            Post(vat,.066f,.115f,.124f,bronze,9);
            Post(vat+Y*.119f,.099f,.092f,.013f,C(0x8cca37),9,5);
            for (int i=0;i<3;i++)
                Rock(vat+D(i*.034f-.031f,R(-.028f,.028f),R(.138f,.211f)),.021f,C(0xcffe60));
            Beam(q+X*.157f,vat+Y*.185f,.018f,.016f,brass);
            Barrel(p+D(-.117f,-.141f),.067f);
        }

        private void Jeweler(V p,bool estate)
        {
            Terrace(p,.327f,slate);
            V hall=p+D(-.059f,.076f,.047f);
            LanternHall(hall,.167f,.163f,marble,8);
            if (estate)
            {
                // A gilded jeweller's setting separates the workshop from raw purple ore.
                Band(hall+Y*.161f,.208f,.114f,.087f,lapis,8,6);
                Post(hall+Y*.242f,.121f,.113f,.035f,gilt,8,Metal);
                Crystal(hall+Y*.269f,.091f,.183f,C(0xb938ce));
                for (int i=0;i<4;i++)
                {
                    V dir=Ring(i*Tau/4);
                    Beam(hall+dir*.102f+Y*.254f,hall+dir*.069f+Y*.336f,.019f,.012f,brass,4);
                }
                Gear(p+D(.164f,.014f,.157f),.093f);
            }
            else Dome(hall+Y*.163f,.181f,mulberry);
            for (int k=-1;k<=1;k+=2)
            {
                V q=p+D(k*.183f,-.116f,.052f);
                Post(q,.084f,.063f,.076f,brass,6);
                if (estate)
                {
                    Post(q+Y*.074f,.067f,.071f,.035f,lapis,6);
                    Post(q+Y*.104f,.071f,0,.074f,brass,6,Metal);
                }
                else Crystal(q+Y*.073f,.064f,.151f,violet,k*.031f);
            }
            Steps(p-Z*.245f,.115f,3);
            Arch(hall-Z*.164f,-Z,.083f,.132f,bronze);
            Arch(hall-Z*.17f,-Z,.062f,.112f,ink);
        }

        private void Grove(V p)
        {
            Tree(p+D(-.13f,.152f),.49f,C(0x63a04c));
            Tree(p+D(.183f,.127f),.319f,C(0x9db442));
            Spire(p-Z*.044f,.116f,.254f,reef,chalk);
            for (int k=-1;k<=1;k+=2)
            {
                V edge=p+D(k*.252f,-.084f);
                Beam(edge,p+D(k*.081f,-.064f,.226f),.028f,.051f,marble);
                Crystal(edge,.042f,.13f,teal);
            }
        }

        private void Library(V p,bool academy)
        {
            Terrace(p,.406f,limestone);
            p+=Y*.05f;
            for (int k=-1;k<=1;k+=2)
            {
                V wing=p+D(.218f*k,-.006f);
                Hall(wing,.155f,.344f,.176f,academy ? lapis : reef,limestone);
                if (!academy) Spire(wing+Z*.104f,.079f,.271f,reef,marble);
                else Cypress(wing-Z*.222f,.191f);
            }
            V center=p+Z*.073f;
            LanternHall(center,.17f,.244f,marble,12);
            if (academy) Dome(center+Y*.241f,.187f,lapis);
            else
            {
                Hip(center+Y*.244f,.346f,.291f,.134f,reef);
                Hip(center+Y*.341f,.232f,.186f,.098f,teal);
            }
            for (int i=0;i<4;i++) Pier(p+D((i-1.5f)*.069f,-.148f),.017f,.154f,marble);
            Hip(p+D(0,-.116f,.156f),.261f,.137f,.077f,academy ? lapis : teal);
            Steps(p-Z*.199f,.174f,3);
        }

        private void Monastery(V p)
        {
            Hall(p+Z*.012f,.243f,.41f,.221f,C(0x59609a),marble);
            for (int k=-1;k<=1;k+=2)
            {
                V q=p+D(k*.167f,-.095f);
                LanternHall(q,.084f,.304f,limestone,8);
                Dome(q+Y*.302f,.094f,gilt,false);
                Cypress(p+D(k*.249f,.135f),.293f);
            }
            Spire(p+D(0,.114f,.239f),.09f,.195f,C(0x59609a),marble);
            Steps(p-Z*.194f,.136f,3);
        }

        private void Scriptorium(V p)
        {
            Terrace(p,.369f,stone,8);
            Steps(p-Z*.182f,.169f);
            Hall(p+Z*.117f,.411f,.187f,.21f,reef,limestone);
            for (int k=-1;k<=1;k+=2)
            {
                V a=p+D(k*.165f,-.102f,.041f);
                Post(a,.133f,.082f,.326f,limestone,4);
                Post(a+Y*.32f,.104f,.101f,.046f,lapis,4);
                Post(a+Y*.365f,.09f,0,.086f,gilt,4);
                Box(a+D(0,-.087f,.129f),.041f,.034f,.137f,bronze);
            }
            Box(p+D(0,-.107f,.294f),.351f,.111f,.05f,bronze);
        }

        private void Sanctum(V p,bool spirit)
        {
            Terrace(p,.331f,midnight,8);
            Post(p+Y*.051f,.212f,.152f,.093f,brass);
            Post(p+Y*.136f,.144f,.124f,spirit ? .16f : .05f,darkIron);
            Color glow=spirit ? glass : violet;
            for (int j=0;j<5;j++)
            {
                V dir=Ring(j*Tau/5+.291f);
                V tip=p+dir*.15f+Y*((spirit ? .382f : .225f)+dir.z*.133f);
                Beam(p+dir*.246f,tip,.064f,.02f,spirit ? marble : slate,5);
                Post(tip,.031f,0,.079f,gilt,5);
            }
            V gem=p+Y*(spirit ? .441f : .294f);
            Post(gem-Y*.112f,.009f,.085f,.114f,spirit ? teal : mulberry,6);
            Post(gem,.085f,0,.159f,glow,6,3);
        }

        private void BoneHall(V p)
        {
            Hall(p+Z*.074f,.361f,.238f,.176f,C(0x815835),mortar);
            Beam(p+D(-.231f,.074f,.293f),p+D(.231f,.074f,.293f),.021f,.021f,oak,6);
            for (int i=-1;i<=1;i++)
            {
                V top=p+D(i*.073f,.075f,.301f);
                Beam(top,top+D(0,-.153f,-.095f),.012f,.013f,limestone,5);
                Beam(top,top+D(0,.151f,-.095f),.012f,.013f,limestone,5);
            }
            Barrel(p+D(.245f,.077f),.053f);
            for (int k=-1;k<=1;k+=2)
            {
                V tip=p+D(.221f*k,-.091f,.253f);
                Beam(p+D(.187f*k,-.09f),tip,.054f,.033f,limestone);
                Beam(tip,p+D(.08f*k,-.095f,.391f),.036f,0,marble);
            }
            Box(p+D(0,-.113f,.202f),.427f,.067f,.06f,bark);
            Boulder(p+D(0,-.144f,.235f),.069f,.073f,.052f,chalk);
            for (int k=-1;k<=1;k+=2)
                Boulder(p+D(.032f*k,-.181f,.246f),.014f,.016f,.013f,ink,false,5);
        }

        private void Baths(V p)
        {
            Terrace(p,.368f,limestone);
            V pool=p+D(0,-.116f,.051f);
            Post(pool,.191f,.199f,.055f,marble,12);
            Post(pool+Y*.053f,.171f,.171f,.007f,C(0x20ccce),12,5);
            V pavilion=p+D(0,.116f,.043f);
            for (int i=0;i<8;i++) Pier(pavilion+Ring(i*Tau/8)*.161f,.021f,.202f,marble);
            Dome(pavilion+Y*.201f,.194f,reef);
            V fountain=pool+D(0,.074f,.058f);
            Post(fountain,.033f,.018f,.065f,brass,6,Metal);
            Post(fountain+Y*.064f,.029f,.058f,.027f,limestone,10);
            for (int k=-1;k<=1;k+=2)
            {
                Beam(fountain+Y*.092f,fountain+D(k*.063f,-.053f,.004f),.009f,.014f,glass,4,5);
                Steps(p+D(k*.18f,-.176f),.057f,3,.018f,.025f);
            }
            Cypress(p+D(-.238f,.047f),.279f);
            Cypress(p+D(.243f,.119f),.334f);
        }
    }
}
