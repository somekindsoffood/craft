using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private static Texture2D forgeGuild;
    private Vector2 artisanProfileScroll;
    private readonly System.Collections.Generic.HashSet<string> hiddenArtisanTiers = new();
    private GUIStyle profileName,profileText;

    internal static void DrawGuildSprite(Rect rect,int index)
    {
        if(Event.current.type!=EventType.Repaint) return;
        if(!forgeGuild) forgeGuild=Resources.Load<Texture2D>("UI/ForgeGuild");
        DrawCutout(rect,forgeGuild,GuildSpriteCell(index));
    }

    private static Rect GuildSpriteCell(int index)
    {
        // 图标行与两行半身像的留白不同，按透明分隔线取样。
        int row=index/3,col=index%3;
        float y=row==0 ? 2 : row==1 ? 410 : 829;
        float bottom=row==0 ? 405 : row==1 ? 824 : 1244;
        float x=col==0 ? 0 : col==1 ? 420 : 835;
        float right=col==0 ? 418 : col==1 ? 831 : 1254;
        return new Rect(x,y,right-x,bottom-y);
    }

    // 姓名池用尽会附加序号。按原名和种族选取肖像，读档时不会重新随机。
    private static int ArtisanPortraitIndex(GameCharacter person)
    {
        if(person.master!=ArtisanMaster.None) return MasterRoster.Get(person.master).portrait;
        string name=person.displayName??"";
        int suffix=name.IndexOf(' ');
        if(suffix>0) name=name.Substring(0,suffix);
        bool second=name is "Elowen" or "Seraphine" or "Mirelle" or "Isolde" or "Liora" or "Mariel" or
            "Aveline" or "Rosalind" or "Celia" or "Vivienne" or "Nerissa" or "Selene" or "Briony" or "Evelyn" or "Helena" or "Mara" or
            "Brynja" or "Hilda" or "Astrid" or "Sigrun" or "Freya" or "Yrsa" or "Ingrid" or "Dagny" or "Ragna" or "Gudrun" or
            "Thyra" or "Svala" or "Kelda" or "Solveig" or "Brunhild" or "Alva" or
            "Aelith" or "Sylvara" or "Lethiel" or "Nimue" or "Eirwen" or "Mireth" or "Arianwen" or "Ithilwen" or
            "Selenya" or "Elaness" or "Thalindra" or "Nuala" or "Yavanna" or "Elenwe" or "Luthien" or "Galadwen" or "Nimriel" or "Tauriel";
        return (second?6:3)+(person.race switch { UnitRace.Elf=>1,UnitRace.Dwarf=>2,_=>0 });
    }

    private static string ArtisanStory(GameCharacter person)
    {
        if(person.master!=ArtisanMaster.None) return MasterRoster.Get(person.master).story;
        string origin=person.race switch
        {
            UnitRace.Elf=>"在月桂林的弓坊学艺，第一把刻刀是用折断的箭头磨的。",
            UnitRace.Dwarf=>"从小在山腹的熔炉边长大，刚能提起铁锤就跟着师傅修矿车。",
            _=>"在渡口的铁匠铺当过学徒，第一笔工钱来自一套亲手打的船钉。"
        };
        string habit=person.trait.id switch
        {
            TraitId.炉火纯青=>"如今隔着半间铺子，只看一眼炉火的颜色，就知道哪块铁该出炉。",
            TraitId.巧手=>"赶集时常给孩子们做木鸟。拨动尾羽，两片薄木翅膀就会扑扇起来。",
            TraitId.奇思妙想=>"为了让风箱自己鼓风，拆过一架旧水车。那套齿轮至今还在用。",
            TraitId.魔力共鸣=>"能听出魔石在炉中发出的低鸣，还给每种音调都起了名字。",
            TraitId.勤勉=>"铺子的钥匙一直挂在腰间。每天早上面包房开门时，第一炉铁已经烧红了。",
            TraitId.精益求精=>"第一把出师的剑还挂在墙上。每逢雨天，总会拿下来再校一遍剑脊。",
            TraitId.节俭=>"工作台下的木匣里分门别类装满了边角料，一截碎铜也能敲成漂亮的刀镡。",
            TraitId.精雕细琢=>"常用的细锉只有一根羽毛那么重，最细的花纹要借着晨光才能看清。",
            TraitId.宝石巧匠=>"曾把一粒碎月石嵌进旧罗盘，让迷路的商队在雾中找到了渡口。",
            TraitId.火眼金睛=>"随身带着一小块黑绒布，迎着天光转动宝石，再浅的暗裂也藏不住。",
            TraitId.开孔能手=>"练手时在一枚铜币边缘钻了十二个细孔，如今那枚铜币就挂在围裙上。",
            TraitId.符文通晓=>"把旅途中见过的碑文拓在皮纸上，摊满一张长桌，慢慢辨认失传的笔画。",
            TraitId.艺术家=>"爱把老顾客家乡的花草刻在剑柄上，让远行的人摸得到故乡。",
            TraitId.山林之子=>"闲下来就往林子里钻，回来时总带着纹理漂亮的木料和几块生矿。",
            TraitId.老猎手=>"替林场的猎人修过许多冬靴，知道哪一片皮革最耐雪水。",
            TraitId.屠夫=>"曾在牧场帮工，能从一截兽骨上取出好几副轻巧结实的刀柄。",
            TraitId.灵媒=>"夜里打磨灵石时偶尔会听到古老的歌声，便用小锤轻轻敲着应和。",
            TraitId.吃苦耐劳=>"走遍北方的采石场，背包里总留着一双备用的厚手套。",
            TraitId.寻矿者=>"有一柄专门用来敲岩壁的小锤。听回声，是寻找矿脉的老办法。",
            TraitId.寻宝者=>"最爱修旧箱子的锁，曾在一处夹层里找到一张通往废塔的地图。",
            TraitId.拾荒者=>"常去商队歇脚的地方捡破铜烂铁，铺子门口那盏长明灯就出自这些旧物。",
            TraitId.建筑师=>"参与过城门吊桥的修缮，如今仍习惯在开工前先用木条搭一座小样。",
            TraitId.好学=>"每逢商队进城，总要拿新磨的刀去换一本远方的工艺手记。",
            TraitId.老练=>"带过不少学徒，教的第一课总是听清铁锤落在砧上的声音。",
            _=>"来到这座城后，亲手架起了铺子里的第一座铁砧。"
        };
        return person.displayName+" "+origin+"\n"+habit;
    }

    private void DrawArtisanProfile(Rect view,GameCharacter person)
    {
        StockLedger.Board(view,view.y+86,view.yMax-18);
        LedgerHeading(new Rect(view.x,view.y,view.width-110,86),AtelierIcon.Artisan,"工匠","铁匠铺    ·    工匠简介");
        var back=LedgerCloseArea(view,86);
        Mark(Hint.Close,back);
        if(Teaching && Step!=Lesson.Hammer) Guide(back,"返回铁匠铺。",9);
        if(WorkshopCards.CloseButton(back)) { CloseCityTool(); return; }
        var frame=Rect.MinMaxRect(view.x+12,view.y+92,view.xMax-12,view.yMax-24);
        var left=new Rect(frame.x+18,frame.y+18,Mathf.Min(405,frame.width*.33f),frame.height-36);
        StockLedger.Divider(left.xMax+24,frame.y-5,frame.yMax+5);
        float side=Mathf.Min(left.width,left.height-178);
        var photo=AtCenter(new Vector2(left.center.x,left.y+side*.5f),side,side);
        workshopInterior ??= Resources.Load<Texture2D>("UI/Town/shopBG");
        StockLedger.Slot(photo);
        GUI.DrawTexture(PartySkin.Inset(photo,9),workshopInterior,ScaleMode.ScaleAndCrop);
        PartySkin.Fill(PartySkin.Inset(photo,9),new Color(.13f,.08f,.06f,.31f));
        DrawGuildSprite(PartySkin.Inset(photo,10),ArtisanPortraitIndex(person));
        profileName??=PartySkin.Label(26,PartySkin.Ink,true,true);
        profileText??=PartySkin.Label(17,PartySkin.Ink,false,false,true);
        profileName.normal.textColor=profileName.hover.textColor=PartySkin.Ink;
        profileText.normal.textColor=profileText.hover.textColor=PartySkin.Ink;
        GUI.Label(new Rect(left.x,photo.yMax+8,left.width,36),person.displayName,profileName);
        string profession=person.master==ArtisanMaster.None ? person.RaceLabel+"工匠" : MasterRoster.Get(person.master).profession;
        GUI.Label(new Rect(left.x,photo.yMax+44,left.width,26),$"{profession}    ·    Lv.{person.level}    ·    {ArtisanGrowth.Progress(person)}",partySkin.strong);

        var open=new Rect(left.x,left.yMax-72,left.width,64);
        int points=ArtisanGrowth.Points(person);
        Mark(Hint.Tree,open);
        if(partySkin.Button(open,$"技能树      ·      可用技能点 {points}",true))
        {
            OpenCityTool(CityTool.Skills);
            return;
        }
        AtelierGlyph(new Rect(open.x+29,open.y+8,48,48),AtelierIcon.Skills);
        SkillMark(new Rect(open.x+62,open.y+1,27,38),person);

        float x=left.xMax+44,width=frame.xMax-x-34,y=left.y;
        void Heading(float top,string caption,AtelierIcon icon,float reserved=0)
        {
            AtelierGlyph(new Rect(x,top,42,42),icon);
            GUI.Label(new Rect(x+54,top,width-54,42),caption,partySkin.heading);
            StockLedger.Seam(x+156,top+21,width-156-reserved);
        }
        Heading(y,"工匠简介",AtelierIcon.Journal);
        GUI.Label(new Rect(x+6,y+51,width-12,94),ArtisanStory(person),profileText);
        if(person.master!=ArtisanMaster.None)
        {
            var spec=MasterRoster.Get(person.master);
            float skillsWidth=Mathf.Min(380,width-170);
            Heading(y+116,spec.talent,AtelierIcon.Artisan,skillsWidth+10);
            var hovered=DrawMasterSkills(new Rect(x+width-skillsWidth,y+118,skillsWidth,38),person.master,partySkin.section);
            if(hovered!=ArtisanAction.None)
                craftTip=$"{hovered}  ·  冷却 {ArtisanActions.Cooldown(hovered)} 回合\n{ArtisanActions.Description(hovered)}";
            GUI.Label(new Rect(x+6,y+161,width-12,63),spec.effect,profileText);
            y+=29;
        }
        else Heading(y+151,"特殊效果",AtelierIcon.Artisan);
        bool trait=person.trait.id!=TraitId.None;
        GUI.Label(new Rect(x+6,y+206,width-12,30),trait ? "普通特质 · "+person.trait.Label : "暂无普通特质",partySkin.section);
        if(trait) GUI.Label(new Rect(x+6,y+236,width-12,46),person.trait.Effect,profileText);

        GUI.Label(new Rect(x+6,y+282,width-12,27),$"每次升级获得 {ArtisanGrowth.PointsPerLevel} 点技能点",partySkin.body);
        Heading(y+310,"已学技能",AtelierIcon.Skills);
        var skills=new Rect(x,y+365,width,left.yMax-y-365);
        ProductionSkillTreeRegistry.CollectLowerTiers(person.skills,hiddenArtisanTiers);
        bool Visible(GameSkill skill) => skill!=null && skill.type==SkillType.Production &&
            skill.level>0 && !hiddenArtisanTiers.Contains(skill.id);
        int count=person.skills.Count(Visible);
        if(count==0) {partySkin.Empty(skills,"尚未学习生产技能");return;}
        int columns=Mathf.Max(1,(int)((width-20)/218));
        float cell=(width-20)/columns;
        var content=new Rect(0,0,width-20,Mathf.CeilToInt(count/(float)columns)*76);
        artisanProfileScroll=GUI.BeginScrollView(skills,artisanProfileScroll,content);
        int index=0;
        foreach(var skill in person.skills)
        {
            if(!Visible(skill)) continue;
            var node=ProductionSkillTreeRegistry.FindNode(skill.id);
            var tile=new Rect(index%columns*cell,index/columns*76,cell-8,68);
            var icon=new Rect(tile.x+7,tile.y+7,54,54);
            StockLedger.Slot(PartySkin.Inset(icon,-5),hover:tile.Contains(Event.current.mousePosition));
            if(node!=null) DrawProductionIcon(icon,node,skill.level);
            else AtelierGlyph(icon,AtelierIcon.Artisan);
            GUI.Label(new Rect(tile.x+67,tile.y+5,tile.width-74,32),node?.displayName??skill.displayName,partySkin.listText);
            string rank=node?.IsBase==true ? $"{node.tier}/7" : $"Lv.{skill.level}";
            GUI.Label(new Rect(tile.x+79,tile.y+35,tile.width-84,25),rank,partySkin.hint);
            index++;
        }
        GUI.EndScrollView();
    }
}
