using UnityEngine;
using V=UnityEngine.Vector3;

internal sealed partial class MapScene3D
{
    private sealed partial class Builder
    {
        // 与城镇共用结构材质、朝向和投影。六种入口分别由不同的轮廓识别。
        private void Dungeon(V p,DungeonTheme theme)
        {
            switch(theme)
            {
                case DungeonTheme.Blackforge:
                    Box(p,.46f,.32f,.245f,darkIron,0,Masonry);
                    Box(p+Y*.245f,.5f,.36f,.045f,pewter);
                    for(int i=-1;i<=1;i+=2)
                    {
                        V chimney=p+D(.153f*i,.05f,.27f);
                        float h=i<0?.296f:.211f;
                        Post(chimney,.081f,.055f,h,ink,10,Metal);
                        Post(chimney+Y*h,.068f,.069f,.028f,bronze,10,Metal);
                        Post(chimney+Y*(h+.028f),.047f,.044f,.006f,flame);
                        Box(p+D(.19f*i,-.167f),.045f,.05f,.27f,bronze);
                    }
                    Arch(p-Z*.162f,-Z,.248f,.25f,bronze);
                    Arch(p-Z*.166f,-Z,.184f,.205f,flame);
                    Arch(p-Z*.17f,-Z,.114f,.151f,lantern);
                    Box(p-Z*.254f,.175f,.186f,.02f,flame);
                    Box(p-Z*.252f,.084f,.188f,.024f,gilt);
                    break;
                case DungeonTheme.Frost:
                    Terrace(p,.301f,marble);
                    for(int i=-3;i<=3;i++)
                    {
                        float a=i*.61f;
                        V basePoint=p+D(Mathf.Sin(a)*.24f,Mathf.Cos(a)*.193f,.049f);
                        Crystal(basePoint,.089f,.57f-.088f*Mathf.Abs(i),i%2==0?glass:C(0x6fabea),i*.019f);
                    }
                    Box(p+D(0,.02f,.049f),.28f,.199f,.288f,C(0x84c5ec));
                    Arch(p-Z*.082f,-Z,.216f,.314f,marble);
                    Arch(p-Z*.09f,-Z,.146f,.266f,lapis);
                    Steps(p-Z*.094f,.162f,5,.018f,.041f);
                    Crystal(p+Y*.351f,.046f,.119f,marble);
                    break;
                case DungeonTheme.Forest:
                    Color bark=C(0x543731),spore=C(0xb5e64f);
                    Beam(p,p+Y*.357f,.191f,.129f,bark,9);
                    Arch(p-Z*.168f,-Z,.19f,.243f,ink);
                    Arch(p-Z*.176f,-Z,.128f,.179f,spore);
                    for(int i=0;i<7;i++)
                    {
                        V radial=Ring(Tau*i/7+.23f);
                        V joint=p+radial*.145f+Y*(.326f+.068f*(i%2));
                        Beam(p+Y*.18f,joint,.093f,.046f,bark);
                        V tip=joint+radial*.134f+Y*(i%3==1?.113f:.035f);
                        Beam(joint,tip,.057f,.013f,bark);
                        Beam(p+Y*.13f+radial*.094f,p+radial*.303f,.056f,.015f,bark);
                        Boulder(tip,.101f,.075f,.085f,i%2==0?olive:C(0x577236),true);
                    }
                    for(int i=-1;i<=1;i+=2)
                    {
                        V stem=p+D(.207f*i,-.161f);
                        Post(stem,.023f,.016f,.092f,marble);
                        Boulder(stem+Y*.09f,.064f,.039f,.063f,tileRed);
                    }
                    break;
                case DungeonTheme.Sanctum:
                    Terrace(p,.313f,marble);
                    LanternHall(p+D(0,.049f,.05f),.152f,.24f,marble);
                    Dome(p+D(0,.049f,.29f),.153f,gilt);
                    for(int i=-1;i<=1;i+=2)
                    {
                        V side=p+D(i*.217f,-.046f,.038f);
                        Pier(side,.049f,.246f,marble);
                        Dome(side+Y*.246f,.056f,gilt,false);
                    }
                    Steps(p-Z*.112f,.179f,5);
                    Arch(p-Z*.114f,-Z,.118f,.23f,bronze);
                    break;
                case DungeonTheme.Arena:
                    Post(p,.316f,.318f,.032f,ochre,22);
                    for(int i=0;i<20;i++)
                    {
                        float a=Tau*i/20;
                        V outwards=Ring(a);
                        V pier=p+outwards*.274f;
                        float high=.206f+.066f*outwards.z;
                        Box(pier,.074f,.092f,high,i%2==0?mortar:limestone,a, Masonry);
                        Box(pier+Y*high,.089f,.094f,.025f,tileRed,a);
                        Arch(pier+outwards*.038f,outwards,.049f,high*.7f,ink);
                        if(i%5==0) Pennant(pier+Y*high,tileRed,.164f);
                    }
                    break;
                case DungeonTheme.Void:
                    V eye=p+Y*.246f;
                    Color violet=C(0x9f51ff),iris=C(0xeb92ff);
                    Hoop(eye,Z,.199f,.044f,midnight,24);
                    Hoop(eye-Z*.022f,Z,.166f,.019f,violet,24);
                    for(int i=0;i<24;i++)
                    {
                        float a=Tau*i/24,b=Tau*(i+1)/24;
                        Face(eye-Z*.045f,eye+new V(Mathf.Cos(b),Mathf.Sin(b),0)*.166f,
                            eye+new V(Mathf.Cos(a),Mathf.Sin(a),0)*.166f,i%4==0?mulberry:plum);
                    }
                    Hoop(eye-Z*.048f,Z,.092f,.017f,iris);
                    Crystal(eye+Y*.177f,.069f,.167f,violet);
                    for(int i=-1;i<=1;i+=2)
                        Crystal(p+D(i*.226f,-.061f),.084f,.248f,violet,-i*.052f);
                    Steps(p-Z*.043f,.181f,3);
                    break;
            }
        }
    }
}
