using UnityEngine;
using V = UnityEngine.Vector3;
using K = CityBuildingKind;
using G = GatheringResourceType;

internal sealed partial class MapScene3D
{
    private sealed partial class Builder
    {
        // Offset cuts form a bevel at the shoulder and a pointed stepped cap.
        private void Crystal(V p,float r,float height,Color c,float lean=0)
        {
            V axis=D(lean,.018f,height);
            V up=axis.normalized, right=V.Cross(up,Z).normalized, forward=V.Cross(right,up);
            V crown=p+axis*.68f, tip=p+axis+right*(r*.077f);
            int count=r>.054f ? 9 : 6;
            V Edge(float step)
            {
                float a=step*Tau/count;
                return (right*Mathf.Cos(a)+forward*Mathf.Sin(a))*r;
            }
            for (int j=0;j<count;j++)
            {
                V a=Edge(j), b=Edge(j+1), m=Edge(j+.5f);
                V bevel=crown+m*.919f+axis*.103f;
                Color side=j%2==0 ? c : Color.Lerp(c,ice,.183f);
                V l=p+a*.777f, q=p+b*.777f;
                V u=crown+a, v=crown+b;
                Face(l,u,q,side*.847f);
                Face(q,u,v,side);
                Face(u,bevel,v,Color.Lerp(side,ice,.453f),Metal);
                Face(bevel,tip,v,Color.Lerp(c,ice,.294f),Metal);
                Face(u,tip,bevel,Color.Lerp(c,ice,.646f),Metal);
                if (j==count-2 && r>.047f)
                    Face(v+b*.023f,v*.735f+u*.265f+m*.035f,V.Lerp(q,v,.25f)+b*.03f,ice,3);
            }
        }

        private void Deposit(V p,Color tint,bool gem)
        {
            Color vein=gem ? C(0x514166) : C(0x524742);
            for (int j=0;j<8;j++)
            {
                V q=Ring(j*Tau/8)*R(.212f,.294f);
                Rock(p+q,j<4 ? R(.103f,.156f) : R(.052f,.093f),j%2==0 ? vein : slate);
            }
            if (gem)
            {
                Crystal(p,.118f,.497f,tint,.049f);
                Crystal(p+D(-.101f,-.052f),.093f,.32f,tint*1.12f,-.141f);
                Crystal(p+D(.108f,-.071f),.081f,.321f,tint,.133f);
                Crystal(p+D(.006f,-.157f),.065f,.238f,tint*1.15f,-.036f);
                for (int i=0;i<4;i++)
                    Crystal(p+D(R(-.211f,.211f),R(-.282f,-.201f)),.032f,R(.093f,.147f),
                        Color.Lerp(tint,ice,.21f),R(-.066f,.066f));
            }
            else
            {
                // Build each exposed vein and its rock face from the same folded profile.
                for (int i=0;i<3;i++)
                {
                    V q=p+D((i-1)*.127f,i==1 ? .052f : i==0 ? -.026f : .011f);
                    float h=i==1 ? .33f : (i==0 ? .217f : .175f)+R(-.027f,.019f);
                    float bend=i==0 ? -.031f : i==1 ? .041f : .015f;
                    float width=i==1 ? .117f : .092f;
                    Color rock=i==0 ? slate : vein;
                    V a=q+D(.017f,.116f), b=q+D(-.031f,.063f,h*.808f);
                    V top=q+D(-bend*.76f,.002f,h), brow=q+D(bend,-.091f,h*(i==2 ? .69f : .921f));
                    V lip=q+D(bend*-.64f,-.151f,h*.489f), toe=q+D(bend*.9f,-.222f);
                    V left=q+D(-width,-.074f,h*.32f), right=q+D(width,-.065f,h*.514f);
                    void Fold(V start,V end,float r0,float r1)
                    {
                        Face(left,start,end,rock*1.12f);
                        Face(right,end,start,rock);
                        Beam(start,end,r0,r1,tint,7,Metal);
                    }
                    Fold(a,b,.008f,.017f);
                    Fold(b,top,.017f,.012f);
                    Fold(top,brow,.012f,.027f);
                    Fold(brow,lip,.027f,.009f);
                    Fold(lip,toe,.009f,.023f);
                    Face(left,a,q-D(width,0),rock);
                    Face(left,q-D(width,0),toe,rock*.88f);
                    Face(right,q+D(width,0),a,rock);
                    Face(right,toe,q+D(width,0),rock*.88f);
                    if (i!=1) Beam(lip,V.Lerp(lip,i==0 ? left : right,.63f),.013f,.003f,tint,6,Metal);
                    Crystal(brow-Y*.032f,.034f,.071f,tint,.012f);
                    Rock(toe+X*.012f,.052f,tint);
                }
                Rock(p+D(.168f,-.231f),.059f,tint);
            }
            for (int i=0;i<8;i++)
            {
                V q=p+Ring(3.04f+i*.439f)*(.327f-.036f*(i%2));
                Rock(q,.024f+.006f*(i%4),i%3==0 ? tint : stone);
            }
            Fern(p+D(-.28f,-.108f),.111f,olive);
            Grass(p+D(.233f,.174f),.097f,lime);
        }

        private void Logs(V p,float scale=1)
        {
            V axis=D(.189f,.138f)*scale;
            for (int j=0;j<5;j++)
            {
                float row=(j%3-1)*.103f+(j/3)*.052f;
                V q=p+D(-row*.6f,row*.8f,.048f+.083f*(j/3))*scale;
                V front=q-axis*R(.94f,1.12f);
                Beam(q+axis,front,.058f*scale,.057f*scale,j%2==0 ? oak : bark,12);
                Beam(q,front-axis*.012f,.049f*scale,.046f*scale,C(0xffc477),12);
                Beam(front,front-axis*.02f,.016f*scale,.023f*scale,bronze,9);
                Hoop(front-axis*.014f,axis,.033f*scale,.003f*scale,ochre,10);
                for (int k=-1;k<=1;k+=2)
                {
                    V band=q+axis*(.573f*k);
                    Beam(band,band+axis*.081f,.06f*scale,.06f*scale,limestone,10);
                }
            }
        }

        private void Stag(V p,float s,int facing,Color fur,bool antlers)
        {
            V Offset(float x,float y,float z=0) => p+new V(x*facing,y,z)*s;
            void Limb(V a,V b,float r,float tip,Color c) => Beam(a,b,r*s,tip*s,c,7);
            for (int k=-1;k<=1;k+=2)
            {
                for (int i=-1;i<=1;i+=2)
                {
                    V knee=Offset(.084f*k+.012f*i,.075f,.032f*i);
                    V ankle=Offset(.097f*k+.026f*i,.022f,.04f*i);
                    Limb(Offset(k*.087f,.149f,.032f*i),knee,.026f,.012f,fur);
                    Limb(knee,ankle,.013f,.009f,bark);
                    Limb(ankle,ankle+D(.009f*facing,0,-.021f)*s,.012f,.015f,ink);
                }
                Oval(Offset(.079f*k,.156f),.064f*s,.068f*s,.057f*s,fur);
            }
            Oval(Offset(0,.16f),.136f*s,.063f*s,.061f*s,fur,12,6);
            Oval(Offset(.011f,.122f),.091f*s,.032f*s,.045f*s,Color.Lerp(fur,marble,.65f));
            Limb(Offset(-.113f,.165f),Offset(-.164f,.194f),.026f,.009f,chalk);
            Limb(Offset(.078f,.157f),Offset(.127f,.273f),.061f,.032f,fur);
            Limb(Offset(.122f,.161f),Offset(.155f,.251f),.023f,.016f,warm);
            Oval(Offset(.134f,.275f),.047f*s,.043f*s,.039f*s,fur);
            Limb(Offset(.152f,.265f),Offset(.204f,.253f),.033f,.022f,fur);
            Oval(Offset(.203f,.258f),.017f*s,.013f*s,.022f*s,ink,7,4);
            if (!antlers)
                for (int i=0;i<6;i++)
                {
                    V a=Offset(-.098f+i*.028f,.185f+(i%2)*.012f,-.043f);
                    Limb(a,a-Z*(.016f*s),.007f,.008f,marble);
                }
            for (int k=-1;k<=1;k+=2)
            {
                Oval(Offset(.155f,.282f,.034f*k),.009f*s,.01f*s,.008f*s,ink,6,4);
                Limb(Offset(.12f,.29f,k*.012f),Offset(.078f,.331f,k*.051f),.018f,.004f,fur);
                Limb(Offset(.109f,.302f,k*.026f),Offset(.085f,.328f,k*.05f),.012f,.002f,warm);
                if (!antlers) continue;
                V stem=Offset(.102f,.371f,.069f*k);
                Limb(Offset(.129f,.29f,.014f*k),stem,.011f,.008f,chalk);
                Limb(stem,Offset(.048f,.408f,.09f*k),.01f,0,warm);
                Limb(stem,Offset(.127f,.426f,.091f*k),.009f,0,warm);
                Limb(Offset(.115f,.348f,.051f*k),Offset(.148f,.373f,k*.066f),.008f,0,warm);
            }
        }

        private void Herd(V p,bool white)
        {
            Stag(p+D(-.143f,.085f),1.08f,1,white ? ice : C(0xb14b21),true);
            Stag(p+D(.18f,-.114f),.88f,-1,white ? C(0xcac4b9) : C(0xe9842f),false);
            for (int j=0;j<4;j++) Grass(p+D(.038f*j-.265f,-.158f),.064f,C(0xd6ae41));
            Grass(p+D(-.192f,-.123f),.09f,lime);
            Fern(p+D(.26f,.127f),.103f,moss);
            Fern(p+D(-.274f,-.037f),.089f,olive);
        }

        private void Bones(V p)
        {
            V skull=p+D(-.061f,-.067f);
            Boulder(skull+Y*.103f,.141f,.114f,.169f,limestone,false,12,.078f);
            for (int k=-1;k<=1;k+=2)
            {
                V baseHorn=skull+D(.085f*k,.042f,.139f), elbow=skull+D(.225f*k,.074f,.188f);
                V bend=skull+D(.288f*k,.096f,.264f);
                V hornTip=skull+D(.266f*k,.138f,.352f);
                Beam(baseHorn,elbow,.066f,.045f,warm,10);
                Beam(elbow,bend,.047f,.031f,chalk,10);
                Beam(bend,hornTip,.032f,0,marble,10);
                for (int j=0;j<4;j++)
                {
                    V root=V.Lerp(baseHorn,elbow,.31f+j*.166f);
                    float r=.065f-j*.004f;
                    Beam(root,root+(elbow-baseHorn)*.077f,r,r-.002f,limestone,10);
                }
                V socket=skull+D(.071f*k,-.106f,.15f);
                Oval(socket,.04f,.034f,.04f,ink,9,5);
                Beam(socket+D(-.035f*k,0,.04f),socket+D(.05f*k,.01f,.013f),.019f,.015f,marble,8);
                Beam(skull+D(.053f*k,-.1f,.105f),skull+D(.061f*k,-.21f,.031f),.032f,.009f,chalk);
                Oval(skull+D(.022f*k,-.208f,.093f),.009f,.009f,.023f,mortar,6,4);
                for (int i=0;i<4;i++)
                    Post(skull+D(.045f*k,-.19f+i*.021f,.023f),.009f,.012f,.043f,chalk,6);
                for (int i=0;i<4;i++)
                {
                    V root=p+D(.088f+i*.058f,.134f);
                    float r=.108f-i*.012f;
                    V joint=root+D(0,k*r,.134f);
                    V rib=root+D(0,k*r*.622f,.229f-i*.016f);
                    V a=V.Lerp(root,joint,.5f)+Z*(k*.026f);
                    V b=V.Lerp(joint,rib,.5f)+Z*(k*.014f);
                    Beam(root,a,.019f,.024f,limestone,7);
                    Beam(a,joint,.024f,.022f,chalk,7);
                    Beam(joint,b,.022f,.014f,chalk,7);
                    Beam(b,rib,.015f,.005f,marble,7);
                }
            }
            Beam(skull+D(0,-.088f,.112f),skull+D(0,-.212f,.052f),.077f,.049f,marble);
            Beam(p+D(.04f,.134f,.024f),p+D(.331f,.134f,.024f),.031f,.016f,chalk);
            Rock(p+D(-.207f,.178f),.094f,mortar);
            Grass(p+D(.24f,-.116f),.089f,brass);
        }

        private void Pool(V p,Color tint)
        {
            Post(p,.314f,.293f,.033f,slate,26);
            Post(p+Y*.033f,.285f,.285f,.004f,Color.Lerp(tint,ice,.31f),26,5);
            Post(p+Y*.037f,.244f,.244f,.004f,tint,26,5);
            for (int i=0;i<14;i++)
            {
                V q=Ring(i*Tau/14);
                float r=R(.041f,.083f);
                Rock(p+q*.289f,r,i%3==0 ? moss : stone);
                if (i%3==0)
                    Fern(p+q*.328f,r*1.49f,moss);
                else
                    Rock(p+Ring((i+.46f)*Tau/14)*.275f,r*.51f,i%2==0 ? limestone : slate);
            }
        }

        private void Spring(V p,bool life)
        {
            Pool(p,life ? C(0x08b8ab) : C(0x078ad7));
            V rear=p+Z*.197f;
            Rock(rear,.197f,slate);
            Rock(rear+D(.149f,-.02f),.142f,moss);
            Rock(rear-X*.156f,.129f,stone);
            Rock(rear+D(-.06f,.01f,.205f),.103f,stone);
            V top=rear+D(-.06f,-.021f,.261f);
            V baseRock=p+D(.042f,-.04f,.045f);
            // Fan the water into narrow overlapping ribbons over the lip of the rocks.
            for (int i=-3;i<=3;i++)
            {
                V Flow(float t) => V.Lerp(top,baseRock,t)+Y*(.161f*t*(1-t))+
                    X*(i*(.012f+.009f*t))+Z*(.007f*Mathf.Cos(2*i+t*4));
                Color hue=i%3==0 ? ice : i%2==0 ? C(0x78e8ff) : C(0x2cbcea);
                for (int j=0;j<6;j++)
                {
                    V a=Flow(j/6f), b=Flow((j+1)/6f), w=X*(.008f+j*.001f);
                    Quad(a-w,a+w,b+w,b-w,hue,5);
                }
                Oval(Flow(1)+Z*(.017f*Mathf.Sin(i)),.026f,.017f,.033f,ice,7,4,5);
                Oval(Flow(1)+D(.01f,-.049f,.022f+.015f*Mathf.Cos(i)),.008f,.011f,.007f,ice,5,3,3);
            }
            Hoop(baseRock,Y,.095f,.005f,ice,18);
            Hoop(baseRock-Y*.002f,Y,.119f,.003f,glass,20);
            if (life)
            {
                Tree(rear+D(.149f,.041f),.453f,C(0xfa87ac));
                Tree(rear+D(-.198f,.011f),.271f,C(0xf7b9b2));
            }
            else
            {
                Crystal(top,.069f,.199f,C(0x08c2dc),-.04f);
                Crystal(top+D(.041f,0,-.028f),.04f,.157f,glass,.046f);
            }
            for (int i=0;i<4;i++)
            {
                V q=p+Ring(3.05f+i*.232f)*.179f+Y*.043f;
                Post(q,.034f,.034f,.006f,teal,6);
                if (i%2==0)
                {
                    for (int j=0;j<5;j++)
                    {
                        V d=Ring(j*Tau/5);
                        Beam(q+Y*.012f,q+d*.029f+Y*.029f,.011f,0,life ? C(0xf77790) : ice,5);
                    }
                    Post(q+Y*.012f,.013f,.009f,.02f,gilt,6);
                }
            }
            Grass(p+D(-.264f,-.048f),.143f,lime);
        }

        private void Field(V p,float width,float depth)
        {
            Slab(p,width,depth,C(0x9a5823));
            for (int j=0;j<7;j++)
            {
                Color grain=j%2==0 ? C(0xf6b73f) : C(0xffd663);
                V row=p+X*(width*(j-3)/7);
                float height=R(.05f,.086f);
                float half=width*.061f;
                Box(row,half*1.84f,depth*.96f,height*.787f,ochre);
                for (int k=0;k<8;k++)
                {
                    V stem=row+D(0,(k-3.5f)*depth*.121f,height*.698f);
                    V head=stem+D(half*.261f,0,R(.016f,.036f));
                    Beam(stem,head,half*.947f,half*.904f,grain,5);
                    V tip=head+D(half*.289f,0,.012f+.006f*Mathf.Sin(j+k*1.74f));
                    Beam(head,tip,half*.914f,half*.284f,k%3==0 ? grain : brass,5);
                }
            }
        }

        private void Circle(V p,Color tip,bool abyss=false)
        {
            Pool(p,abyss ? C(0x251427) : C(0x443c82));
            for (int i=0;i<7;i++)
            {
                V q=Ring(i*Tau/7+.2f);
                float h=.213f+q.z*.105f;
                V a=p+q*.266f;
                V b=a+q*.035f+Y*h;
                Beam(a,b,.071f,.045f,slate,8);
                Beam(a,a+Y*.063f,.083f,.078f,darkIron,8);
                Beam(b-Y*.057f,b-Y*.046f,.054f,.053f,brass,8);
                V rune=V.Lerp(a,b,.56f)-q*.056f;
                Beam(rune-Y*.032f,rune+Y*.031f,.008f,.007f,tip,4,3);
                Beam(b-Y*.038f,b-Y*.021f,.052f,.053f,tip,5,3);
                Beam(b,b+Y*.041f,.042f,0,abyss ? red : slate,5);
            }
            if (abyss)
            {
                for (int i=0;i<5;i++)
                {
                    V a=p+Ring(Tau*i/5)*.149f;
                    Crystal(a,.048f,.152f,C(0xd92449),-.036f);
                }
                return;
            }
            for (int i=0;i<5;i++)
            {
                V a=p+Ring(Tau*i/5)*.187f+Y*.047f;
                V b=p+Ring(Tau*(i+2)/5)*.187f+Y*.047f;
                Beam(a,b,.009f,.009f,tip,4,3);
            }
            V center=p+Y*.286f;
            Post(center-Y*.135f,.008f,.086f,.138f,lapis,5);
            Crystal(center,.087f,.179f,tip);
            Hoop(center,D(-.78f,1,.35f),.112f,.006f,ice);
            Hoop(center,D(.25f,.201f,1),.131f,.009f,brass);
        }

        private void Rift(V p)
        {
            V start=p+D(-.213f,-.086f,.034f);
            for (int j=0;j<6;j++)
            {
                V next=p+D(-.159f+j*.087f,R(-.119f,.032f),.036f);
                Beam(start,next,.051f,.059f,flame,6,3);
                Beam(start+Y*.044f,next+Y*.044f,.02f,.022f,lantern,5,3);
                for (int k=-1;k<=1;k+=2)
                {
                    V q=next+Z*(k*.101f);
                    float h=k>0 ? R(.192f,.363f) : R(.052f,.108f);
                    V cap=q+D(.032f,k*.059f,h);
                    V joint=V.Lerp(q,cap,.58f);
                    Beam(q,joint,.084f,.071f,darkIron,7);
                    Beam(joint-Y*.005f,joint+Y*.009f,.067f,.065f,j%3==1 ? flame : bronze,7);
                    Beam(joint+Y*.008f,cap,.068f,.051f,darkIron*1.238f,7);
                    Post(cap-Y*.009f,.053f,.038f,.026f,slate,7);
                    Post(cap+Y*.016f,.033f,.028f,.005f,darkIron,7);
                    V scree=q+D(.043f,k*.07f,-.028f);
                    Rock(scree,k>0 ? .088f : .046f,slate);
                }
                start=next;
            }
            Crystal(p+D(.132f,.012f,.083f),.054f,.284f,C(0xed4721),.065f);
            Crystal(p+D(.091f,-.032f,.06f),.043f,.184f,flame,-.05f);
        }

        private void Valley(V p)
        {
            V q=p+D(-.146f,-.272f,.016f);
            float width=.026f;
            for (int j=0;j<8;j++)
            {
                V next=p+D(-.077f+.068f*Mathf.Sin(j*.961f),-.208f+.067f*j,.018f);
                float w=j==7 ? .019f : R(.042f,.072f);
                Quad(q-X*width,next-X*w,next+X*w,q+X*width,C(0x2bb8cd),5);
                Rock(next-X*w,.03f,stone);
                if (j%2==0) Grass(next+X*w,.067f,moss);
                q=next;
                width=w;
            }
            Post(p+D(-.102f,-.224f,.016f),.081f,.077f,.004f,teal,9,5);
            Field(p+D(.183f,.044f),.25f,.341f);
            Tree(p+D(-.209f,.094f),.342f,C(0xa6b831));
            Tree(p+D(-.246f,-.098f),.246f,teal);
            Grass(p+D(.091f,-.19f),.098f,lime);
        }

        private void Wisps(V p)
        {
            Pool(p,C(0x194571));
            for (int i=0;i<3;i++)
            {
                V q=p+Ring(i*Tau/3)*.143f;
                V glow=q+Y*(.197f+i*.069f);
                Beam(q+Y*.043f,glow,.007f,.044f,teal,7);
                Boulder(glow,.065f,.081f,.063f,aqua,false,7,.052f);
                Beam(glow,glow+D(.032f,0,.136f),.058f,0,glass,6,3);
                Rock(glow+D(-.04f,-.045f,.123f),.018f,ice);
            }
        }

        private void Resource(V p,K kind)
        {
            switch (kind)
            {
                case K.OreWorks: Deposit(p,gilt,false); break;
                case K.GemWorks:
                    Deposit(p,C(0xad3de2),true);
                    GemOrbit(p+Y*.363f,.231f);
                    break;
                case K.BoneWorks: Bones(p); break;
                case K.HideWorks: Herd(p,false); break;
                case K.SpiritWorks:
                    Spring(p,false);
                    MoonFlame(p+D(-.078f,.143f,.405f),.122f);
                    break;
                case K.RelicWorks: Ruins(p,false); Waygate(p); break;
                case K.StarTower: Circle(p,C(0x9dcaff)); break;
                case K.GeologyHall:
                    Rift(p);
                    RuneStone(p+D(-.101f,-.062f,.301f),.062f,flame);
                    RuneStone(p+D(-.194f,.019f,.398f),.032f,lantern);
                    break;
                case K.MerchantFair:
                    Pool(p,C(0x0eaea8));
                    for (int i=0;i<7;i++)
                        Crystal(p+Ring(i*.489f+.182f)*.261f,.049f,.148f+.157f*Mathf.Sin(i*.5f),
                            Color.HSVToRGB(.012f+.123f*i,.716f,.978f),.012f*(3-i));
                    break;
                case K.Manor: Valley(p); break;
                case K.Hospice:
                    Spring(p,true);
                    MoonFlame(p+D(.025f,-.067f,.215f),.111f);
                    break;
                case K.Academy:
                    Ruins(p,true);
                    StepSeal(p+D(.071f,-.034f,.08f),.131f);
                    Grimoire(p+D(.061f,-.041f,.364f),1.14f);
                    break;
            }
        }

        private void Gather(V p,G kind)
        {
            switch (kind)
            {
                case G.Mineral: Deposit(p,C(0xec763d),false); break;
                case G.MagicStone: Deposit(p,C(0x157edc),true); break;
                case G.Leather: case G.Fur: Herd(p,kind==G.Fur); break;
                case G.Bone: Bones(p); break;
                case G.Blood: Deposit(p,C(0xc41037),true); break;
                case G.Soul: Wisps(p); break;
                case G.Wood:
                    Fir(p+D(-.178f,.095f),.46f);
                    Fir(p+D(.08f,.161f),.384f);
                    Logs(p-Z*.091f);
                    break;
            }
        }
    }
}
