using UnityEngine;
using V = UnityEngine.Vector3;
using K = CityBuildingKind;
using S = SiteKind;

internal sealed partial class MapScene3D
{
    private sealed partial class Builder
    {
        private void Tent(V p,float r,Color cloth)
        {
            Post(p,r,r*.83f,r*.52f,cloth,16);
            Band(p+Y*r*.49f,r*1.11f,r*1.11f,r*.098f,brass,20);
            Band(p+Y*r*.581f,r*1.11f,r*.53f,r*.383f,cloth,20);
            Post(p+Y*r*.962f,r*.53f,0,r*.565f,cloth*1.08f,20);
            Post(p+Y*r*1.424f,r*.096f,r*.041f,r*.193f,brass,8,Metal);
            V top=p+D(0,-r*.99f,r*.582f);
            for (int k=-1;k<=1;k+=2)
            {
                V edge=p+D(k*r*.376f,-r*.986f);
                Face(p-Z*r*1.023f,top,edge,ink,3);
                Face(edge,top,p+D(k*r*.535f,-r*.83f),cloth*1.27f);
                Beam(edge,top,r*.032f,r*.017f,warm,5);
            }
            for (int j=0;j<5;j++)
            {
                V d=Ring((j+.25f)*Tau/5);
                V peg=p+d*r*1.256f, eave=p+d*r*1.11f+Y*r*.581f;
                V fold=p+d*r*.532f+Y*r*.966f;
                Post(peg,r*.039f,r*.029f,.112f*r,oak,5);
                Beam(peg+Y*r*.081f,eave,r*.022f,r*.022f,warm,4);
                Beam(eave,fold,r*.037f,r*.031f,limestone,4);
                Beam(fold,p+Y*r*1.53f,r*.031f,r*.022f,limestone,4);
            }
        }

        private void Camp(V p,UnitRace race)
        {
            Color cloth=race switch
            {
                UnitRace.Elf => reef, UnitRace.Dwarf => copper, UnitRace.Beast => oak,
                UnitRace.Undead => mulberry, UnitRace.Construct => slate, _ => tileRed
            };
            Post(p-Y*.016f,.371f,.352f,.042f,C(0xaa8754),11);
            p+=Y*.024f;
            Tent(p+D(-.121f,.057f),.186f,cloth);
            Tent(p+D(.163f,.115f),.128f,race==UnitRace.Elf ? teal : warm);
            Pennant(p+D(-.12f,.059f,.277f),cloth,.178f);
            V hearth=p+D(.057f,-.143f);
            for (int j=0;j<6;j++) Rock(hearth+Ring(Tau*j/6)*.081f,.031f,stone);
            Post(hearth,.063f,0,.133f,flame,6,3);
            Post(hearth-Z*.027f,.046f,0,.102f,lantern,6,3);
            for (int j=0;j<9;j++)
            {
                V q=p+Ring(-.189f*j+.021f)*.342f;
                Post(q,.033f,.025f,.093f,oak,5);
                Post(q+Y*.091f,.026f,0,.046f,limestone,5);
            }
            if (race==UnitRace.Elf) Fir(p+D(.234f,.217f),.38f);
            if (race==UnitRace.Dwarf) Barrel(p+D(-.173f,-.165f),.065f);
        }

        private void Ruins(V p,bool old)
        {
            if (old)
            {
                Slab(p,.579f,.37f,mortar);
                Box(p+Y*.024f,.545f,.311f,.043f,limestone);
                for (int i=0;i<4;i++)
                {
                    V q=p+D(-.21f+i*.139f,.036f,.061f);
                    Pier(q,.046f,i>1 ? R(.106f,.214f) : .291f,marble);
                }
                Box(p+D(-.143f,.03f,.35f),.289f,.135f,.058f,chalk);
                Beam(p+D(.083f,-.159f,.105f),p+D(.257f,-.074f,.105f),.05f,.052f,limestone,8);
                Steps(p-Z*.155f,.239f,3);
                Cypress(p+D(-.25f,.152f),.287f);
            }
            else
            {
                V floor=p+D(0,.064f,.129f), z=Z*.067f;
                for (int j=0;j<11;j++)
                {
                    float a=j*Mathf.PI/11, b=(j+.982f)*Mathf.PI/11;
                    V l=X*Mathf.Cos(a)+Y*Mathf.Sin(a), r=X*Mathf.Cos(b)+Y*Mathf.Sin(b);
                    float h=j==5 ? .275f : .238f;
                    V low=floor+l*.137f, high=floor+l*h, v=floor+r*.137f, w=floor+r*h;
                    Quad(low-z,v-z,w-z,high-z,j==5 ? brass : j%2==0 ? stone : limestone);
                    Quad(high-z,w-z,w+z,high+z,limestone);
                    Quad(v-z,low-z,low+z,v+z,slate);
                }
                for (int k=-1;k<=1;k+=2)
                {
                    V q=p+D(k*.191f,.063f);
                    Box(q,.116f,.154f,.144f,stone);
                    Box(q,.147f,.179f,.051f,mortar);
                }
                Tree(p+D(-.202f,.192f),.343f,moss);
            }
            for (int i=0;i<7;i++)
                Rock(p+D(R(-.292f,.293f),R(-.227f,-.071f)),R(.039f,.082f),i%3==0 ? moss : stone);
            Grass(p+D(-.197f,-.065f),.123f,lime);
        }

        private void Mill(V p,bool wind)
        {
            V hub;
            if (wind)
            {
                Post(p,.177f,.117f,.386f,marble,20,Masonry);
                Post(p,.188f,.177f,.076f,stone,20,Masonry);
                Post(p+Y*.219f,.161f,.192f,.031f,oak,16);
                for (int i=0;i<12;i++)
                {
                    V d=Ring(Tau*i/12);
                    V post=p+d*.179f+Y*.249f;
                    Post(post,.007f,.006f,.047f,oak,5);
                    Beam(post+Y*.046f,p+Ring(Tau*(i+1)/12)*.179f+Y*.295f,.008f,.008f,wood,5);
                    if (i%3==0) Arch(p+d*.146f+Y*.145f,d,.038f,.055f,midnight);
                }
                Band(p+Y*.364f,.171f,.117f,.051f,tileRed,20,6);
                Post(p+Y*.414f,.118f,0,.142f,tileRed,20,6);
                Post(p+Y*.537f,.019f,.005f,.049f,brass,8,Metal);
                Arch(p-Z*.179f,-Z,.081f,.132f,oak);
                hub=p+D(0,-.194f,.339f);
                Field(p+D(.234f,.06f),.152f,.301f);
                Cypress(p+D(-.208f,.107f),.29f);
            }
            else
            {
                Hall(p+D(-.072f,.078f),.396f,.241f,.227f,patina,warm);
                Hall(p+D(-.202f,-.093f),.181f,.165f,.132f,wood,limestone,.15f);
                Box(p+D(-.209f,.1f,.211f),.051f,.067f,.177f,bronze);
                Slab(p+D(.09f,-.195f),.491f,.209f,stone);
                Box(p+D(.084f,-.199f,.027f),.507f,.149f,.011f,reef,0,5);
                hub=p+D(.094f,-.169f,.187f);
                for (int i=0;i<7;i++)
                {
                    V q=p+D(-.125f+i*.071f,-.288f);
                    Box(q,.067f,.036f,.049f,i%2==0 ? mortar : stone,0,Masonry);
                    V splash=q+D(.009f,.064f,.036f);
                    Oval(splash,.032f,.008f,.012f,i%3==0 ? ice : aqua,7,3,5);
                }
                for (int k=-1;k<=1;k+=2)
                    Hoop(hub+Z*(k*.045f),Z,.153f,.014f,bronze,24);
            }
            int spokes=wind ? 4 : 10;
            for (int j=0;j<spokes;j++)
            {
                float angle=.642f+j*Tau/spokes;
                V dir=new V(Mathf.Cos(angle),Mathf.Sin(angle),0);
                V side=V.Cross(Z,dir);
                V tip=hub+dir*(wind ? .331f : .163f);
                Beam(hub,tip,.015f,.011f,bark,5);
                if (wind)
                {
                    V root=hub+dir*.086f;
                    Beam(root+side*.062f,tip+side*.087f,.006f,.006f,oak,5);
                    Beam(root+side*.031f-Z*.004f,tip+side*.0435f-Z*.004f,.004f,.004f,wood,4);
                    Quad(root,root+side*.062f,tip+side*.087f,tip,warm,3);
                    for (int i=1;i<=3;i++)
                    {
                        V batten=V.Lerp(root,tip,i/3f)-Z*.002f;
                        Beam(batten,batten+side*(.062f+i*.009f),.006f,.006f,bronze,4);
                    }
                }
                else
                {
                    V next=hub+new V(Mathf.Cos(angle+Tau/spokes),Mathf.Sin(angle+Tau/spokes),0)*.163f;
                    Beam(tip,next,.019f,.019f,wood,5);
                    V edge=V.Lerp(tip,next,.31f);
                    Quad(tip-Z*.061f,edge-Z*.061f,edge+Z*.061f,tip+Z*.061f,wood);
                    Beam(tip-Z*.058f,tip+Z*.059f,.016f,.016f,oak,5);
                    Beam(tip-Z*.063f,tip-Z*.071f,.009f,.009f,brass,6,Metal);
                }
            }
            Beam(hub+Z*.149f,hub-Z*.071f,.036f,.041f,bronze,12,Metal);
            Beam(hub-Z*.071f,hub-Z*.083f,.029f,.024f,brass,10,Metal);
        }

        private void Mine(V p,bool dungeon)
        {
            Rock(p+D(-.164f,.07f),.214f,stone);
            Rock(p+D(.152f,.079f),.193f,slate);
            Rock(p+D(0,.09f,.132f),.23f,stone);
            Box(p-Z*.152f,.237f,.071f,.211f,ink);
            Color frame=dungeon ? darkIron : oak;
            for (int k=-1;k<=1;k+=2)
            {
                V q=p+D(k*.123f,-.184f);
                Box(q,.055f,.073f,.244f,frame);
                Box(q,.071f,.085f,.047f,stone,0,Masonry);
                Beam(q+D(0,-.023f,.149f),q+D(-k*.071f,-.023f,.236f),.017f,.014f,frame,5);
                Beam(q+D(0,-.045f,.246f),q+D(0,-.057f,.246f),.016f,.012f,brass,8,Metal);
                if (dungeon)
                {
                    Band(q+Y*.249f,.074f,.059f,.028f,darkIron,10);
                    Post(q+Y*.276f,.062f,0,.102f,slate,10);
                    Box(p+D(.029f*k,-.189f),.013f,.015f,.226f,darkIron);
                    Post(q+D(0,-.046f,.088f),.026f,0,.084f,flame,5,3);
                }
                else
                {
                    Box(p+D(k*.061f,-.287f,.028f),.015f,.201f,.018f,slate);
                    Box(q+Y*.132f,.061f,.077f,.023f,brass);
                }
            }
            Box(p+D(0,-.189f,.224f),.341f,.095f,.047f,frame);
            if (dungeon) Crystal(p+D(0,-.231f,.22f),.054f,.153f,red);
            else
            {
                for (int j=0;j<4;j++) Box(p+D(0,-.219f-j*.047f),.179f,.026f,.031f,bark);
                Rock(p+D(-.232f,-.142f),.07f,brass);
                V lamp=p+D(-.144f,-.239f,.168f);
                Post(lamp,.026f,.02f,.049f,lantern,8,3);
                Post(lamp+Y*.048f,.032f,.011f,.029f,darkIron,8);
                Box(lamp-Y*.009f,.052f,.049f,.012f,darkIron);
                for (int i=-1;i<=1;i++)
                    Box(p+D(i*.061f,-.19f,.263f),.011f,.097f,.012f,wood);
            }
        }

        private void Site(V p,S kind)
        {
            switch (kind)
            {
                case S.Watermill: case S.Windmill: Mill(p,kind==S.Windmill); break;
                case S.Mine: case S.Dungeon: Mine(p,kind==S.Dungeon); break;
                case S.Wanderer: Bazaar(p); break;
                case S.BlackMarket:
                    Rock(p+D(-.123f,.089f),.237f,slate);
                    Tent(p+D(.107f,.089f),.192f,midnight);
                    Awning(p-Z*.121f,.388f,mulberry,midnight);
                    Barrel(p+D(-.259f,-.145f),.066f); break;
                case S.Exchange: Warehouse(p); break;
                case S.Goblin: Forge(p,moss,true); break;
                case S.Jeweler: Jeweler(p,false); break;
                case S.Refinery: Alchemy(p); break;
                case S.Blueprint: Library(p,false); break;
                case S.Caravan: Caravan(p,false); break;
                case S.DwarfExpedition: Forge(p,bronze,false); break;
                case S.ElfRetreat: Grove(p); break;
                case S.HumanExiles: Garrison(p,true); break;
                case S.MercenaryCamp: Camp(p,UnitRace.Dwarf); break;
                case S.Post: Inn(p); break;
                case S.Watchtower: Lookout(p,false); break;
                case S.Survey: Derrick(p,false); break;
                case S.Hunter: Hunting(p,false); break;
                case S.Monastery: Monastery(p); break;
                case S.Observatory: Observatory(p,false); break;
                case S.Gate:
                    Ruins(p,false);
                    Hoop(p+D(0,.043f,.164f),Z,.122f,.019f,brass);
                    Crystal(p,.073f,.272f,violet); break;
                case S.Abyss: Circle(p,flame,true); break;
            }
        }

        private void Structure(V p,K kind)
        {
            if (CityBuildingPlan.All[(int)kind].Artwork is S site) { Site(p,site); return; }
            switch (kind)
            {
                case K.Farm: Farm(p,false); break;
                case K.Manor: Farm(p,true); break;
                case K.Forest: TimberYard(p); break;
                case K.Caravan: Caravan(p,true); break;
                case K.Pasture: Ranch(p); break;
                case K.Mine: Mine(p,false); Derrick(p,true); break;
                case K.OreWorks:
                    Mine(p,false);
                    Fir(p+D(-.202f,.16f),.458f);
                    Logs(p+D(.16f,-.193f),.738f);
                    Winch(p+D(.164f,.149f));
                    // 矿木场的矮人门楣上嵌一枚菱形符石。
                    V lintel=p+D(0,-.218f,.265f);
                    Hoop(lintel,Z,.061f,.013f,brass);
                    RuneStone(lintel,.038f,glass);
                    Box(p+D(-.179f,-.224f,.021f),.112f,.11f,.061f,oak);
                    for (int j=-1;j<=1;j++)
                        Rock(p+D(-.177f+j*.034f,-.224f,.089f),.033f,gilt);
                    break;
                case K.Workshop: Workshop(p); break;
                case K.Leather: Tannery(p); break;
                case K.Altar: Sanctum(p,false); break;
                case K.Guild:
                    Guild(p);
                    RuneStone(p+D(0,-.123f,.467f),.061f,glass);
                    Hoop(p+D(0,-.123f,.467f),Z,.092f,.01f,gilt);
                    break;
                case K.Barracks: Garrison(p,false); break;
                case K.Exchange: Exchange(p); break;
                case K.Auction: Auction(p); break;
                case K.Furnace: Crucible(p); break;
                case K.Anvil: SkyAnvil(p); break;
                case K.Mirror: Mirror(p); break;
                case K.Arena: Arena(p); break;
                case K.BoneWorks: BoneHall(p); break;
                case K.HideWorks: Hunting(p,true); break;
                case K.SpiritWorks:
                    Sanctum(p,true);
                    MoonFlame(p+D(0,-.062f,.46f),.142f);
                    break;
                case K.GemWorks:
                    Jeweler(p,true);
                    GemOrbit(p+D(-.059f,.076f,.403f),.18f);
                    break;
                case K.RelicWorks:
                    Scriptorium(p);
                    Waygate(p+D(0,-.164f,.037f));
                    RuneStone(p+D(0,-.119f,.416f),.052f,glass);
                    break;
                case K.BorderPost: Lookout(p,true); break;
                case K.FrontierFort: Castle(p,SettlementRace.Human,true); break;
                case K.MerchantFair: Harbor(p); break;
                case K.StarTower:
                    Observatory(p,true);
                    RuneStone(p+D(0,-.077f,.463f),.074f,glass);
                    break;
                case K.GeologyHall:
                    Derrick(p,true);
                    for (int k=-1;k<=1;k+=2)
                    {
                        V q=p+D(k*.182f,-.119f);
                        Beam(q,q+Y*.218f,.074f,.038f,midnight,6);
                        Post(q+Y*.21f,.065f,.049f,.041f,gilt,6);
                        RuneStone(q+Y*.291f,.045f,flame);
                    }
                    break;
                case K.Hospice: Baths(p); MoonFlame(p+D(0,-.071f,.31f),.116f); break;
                case K.Academy:
                    Library(p,true);
                    Grimoire(p+D(0,-.099f,.492f),1.13f);
                    break;
            }
        }

        private void Prop(V p,MapModel model)
        {
            int first=vertices.Count;
            bool resource=model.shape is MapModel.Shape.Gather or MapModel.Shape.Feature;
            float angle=(R()>.5f ? 1 : -1)*(resource ? R(.122f,.392f) : R(.306f,.672f));
            switch (model.shape)
            {
                case MapModel.Shape.City: Castle(p,(SettlementRace)model.id); break;
                case MapModel.Shape.Feature: Resource(p,(K)model.id); break;
                case MapModel.Shape.Gather: Gather(p,(GatheringResourceType)model.id); break;
                case MapModel.Shape.Camp: Camp(p,(UnitRace)model.id); break;
                case MapModel.Shape.Site: Site(p,(S)model.id); break;
                case MapModel.Shape.Dungeon: Dungeon(p,(DungeonTheme)model.id); break;
                case MapModel.Shape.Landmark:
                    if ((WorldLocationType)model.id==WorldLocationType.Fortress) Castle(p,SettlementRace.Human,true);
                    else Ruins(p,(WorldLocationType)model.id==WorldLocationType.AncientSite);
                    break;
                case MapModel.Shape.Building:
                    Structure(p,(K)model.id);
                    if (model.level>=2) Pennant(p+D(-.263f,.137f),model.level>=3 ? gilt : reef,.368f);
                    break;
                case MapModel.Shape.Construction:
                    Logs(p-Z*.164f,.85f);
                    for (int k=-1;k<=1;k+=2) Post(p+D(.21f*k,.111f),.022f,.022f,.33f,wood);
                    Box(p+D(0,.111f,.305f),.522f,.063f,.063f,bark);
                    Beam(p+D(-.21f,.092f),p+D(.209f,.092f,.294f),.022f,.022f,wood);
                    Winch(p+D(.209f,.109f));
                    for (int k=-1;k<=1;k+=2)
                        Beam(p+D(k*.197f,-.125f),p+D(k*.207f,.11f,.314f),.017f,.021f,oak,4);
                    Barrel(p+D(-.234f,-.073f),.066f); break;
            }
            Orient(first,p,angle);
            if (!resource) FitStructure(first,p,model.shape==MapModel.Shape.City);
        }
    }
}
