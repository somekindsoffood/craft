using UnityEngine;

public sealed partial class GamePlaceholder
{
    private Vector2 missionPageScroll;
    private MissionInstance openMissionPage;
    private bool readingAtHall;

    private bool MissionEntry(Rect row,MissionInstance mission,bool selected)
    {
        partySkin.Tile(row,selected,row.Contains(Event.current.mousePosition));
        QuestArt.Mission(new Rect(row.x+5,row.y+6,39,39),mission,mission==lessonOrder);
        bool ready=mission.state==MissionState.ReadyToTurnIn;
        var badge=new Rect(row.xMax-69,row.y+8,61,22);
        PartySkin.Fill(badge,ready ? PartySkin.Gold : PartySkin.Teal,5);
        GUI.Label(badge,ready ? "可交付" : mission.IsAccepted ? "进行中" : "可接取",
            ready ? partySkin.onGold : partySkin.onJade);
        GUI.Label(new Rect(row.x+48,row.y+5,row.width-119,26),mission.title,partySkin.section);
        string status=mission.TypeLabel+"   ·   "+mission.ProgressLabel;
        if(smallStyle.CalcSize(new GUIContent(status)).x>row.width-59)
            status=mission.IsAccepted ? mission.ProgressLabel : mission.TypeLabel;
        GUI.Label(new Rect(row.x+48,row.y+31,row.width-59,21),status,smallStyle);
        GUI.Label(new Rect(row.x+12,row.y+52,row.width-24,22),"奖励  "+mission.reward.Summary(),partySkin.hint);
        return GUI.Button(row,GUIContent.none,GUIStyle.none);
    }

    private void DrawMissionBook(Rect view,MissionInstance mission,bool hall)
    {
        if (openMissionPage!=mission || readingAtHall!=hall)
        {
            openMissionPage=mission;
            readingAtHall=hall;
            missionPageScroll=Vector2.zero;
        }
        bool building=mission.project?.Building==true;
        string due=mission==lessonOrder ? "教学委托" : building ? "施工中" : mission.IsDistrict ? $"截止至第 {mission.expiresDay+1} 回合" : $"截止至第 {mission.expiresDay} 天";
        string owner=mission.publisher?.name ?? "未知城市";
        string heading=$"{owner}   ·   {mission.TypeLabel}   ·   {mission.rank} 阶   ·   {due}";
        string story=MissionStories.Tell(mission,mission==lessonOrder);
        bool hidden=mission.type==MissionType.ClearTeam && !Visible(mission.targetTile);
        string target=hidden ? $"{mission.targetName}    队伍已离开视野" : mission.RequirementLabel;
        if (mission.type is MissionType.ClearCamp or MissionType.ClearTeam or MissionType.SiteVisit)
            target+=$"\n目标编号  {mission.targetId}";
        else if (mission.project!=null)
            target+=$"\n工地  ({mission.targetTile.x}, {mission.targetTile.y})    {mission.project.Status(WorldDays)}";
        else if (mission.IsDelivery && mission.type!=MissionType.CraftOrder)
            target=$"交付对象  {mission.targetName}\n{target}";

        string terms=mission.IsDelivery ? "可分批交付，交齐领奖" : "必须全部完成";
        if(hall && mission.project is {Building:false} tender)
        {
            int reduction=ConstructionReduction;
            terms=$"减时 {reduction}% · 预计工期 {tender.Days(reduction):0.##} 天";
        }
        float fraction=building ? mission.project.Progress(WorldDays) :
            mission.state==MissionState.ReadyToTurnIn ? 1f : mission.CompletionRatio;
        string progress=building ? mission.ProgressLabel : mission.ProgressLabel+"    ·    "+terms;
        string reward=mission.reward.Summary();
        float width=view.width-23;
        float Height(string s,GUIStyle style,float w) => Mathf.Ceil(style.CalcHeight(new GUIContent(s),w))+5;
        float titleHeight=Height(mission.title,headingStyle,width-75);
        float headerHeight=Mathf.Max(66,titleHeight+Height(heading,smallStyle,width-75)+6);
        float storyHeight=Height(story,partySkin.body,width-26)+16;
        float targetHeight=Height(target,partySkin.body,width);
        float progressHeight=Height(progress,labelStyle,width);
        float rewardHeight=hall ? 86 : Height(reward,partySkin.body,width);
        float total=headerHeight+storyHeight+targetHeight+progressHeight+rewardHeight+100;
        missionPageScroll=GUI.BeginScrollView(view,missionPageScroll,new Rect(0,0,width+3,total));
        QuestArt.Mission(new Rect(0,1,60,60),mission,mission==lessonOrder);
        if(hall) DrawFactionBanner(new Rect(45,34,19,26),LocationFaction(mission.publisher));
        GUI.Label(new Rect(72,0,width-75,titleHeight),mission.title,headingStyle);
        GUI.Label(new Rect(72,titleHeight,width-75,headerHeight-titleHeight),heading,smallStyle);
        float y=headerHeight+4;
        PartySkin.Fill(new Rect(0,y,width,storyHeight),Color.Lerp(PartySkin.Paper,PartySkin.Wash,.75f),5);
        PartySkin.Fill(new Rect(0,y,3,storyHeight),PartySkin.Rule);
        GUI.Label(new Rect(14,y+8,width-26,storyHeight-16),story,partySkin.body);
        y+=storyHeight+10;
        GUI.Label(new Rect(0,y,width,24),"任务目标",partySkin.section);
        GUI.Label(new Rect(0,y+26,width,targetHeight),target,partySkin.body);
        y+=targetHeight+31;
        GUI.Label(new Rect(0,y,width,progressHeight),progress,labelStyle);
        DrawProgressBar(new Rect(0,y+progressHeight+3,width,7),fraction);
        y+=progressHeight+22;
        GUI.Label(new Rect(0,y,width,24),"任务奖励",partySkin.section);
        if (hall) DrawHallReward(y+27,width,mission.reward);
        else GUI.Label(new Rect(0,y+25,width,rewardHeight),reward,partySkin.body);
        GUI.EndScrollView();
    }
}

internal static class MissionStories
{
    internal static string Tell(MissionInstance m,bool lesson=false)
    {
        string city=m.publisher?.name ?? "城里";
        string item=string.IsNullOrEmpty(m.equipmentCategory)
            ? MissionInstance.EquipmentTypeLabel(m.equipmentType) : m.equipmentCategory;
        if(lesson) return m.recipeId==EquipmentRegistry.HunterBowId ?
            "斥候把一截断弦放在桌上。天一亮他就得回林子里去，这次想带一把新猎弓。领主请你亲手打造，趁出发前让他试试手感。" :
            "一名民兵把豁了口的剑交给军需官，腰间只剩下空鞘。边境告急，领主已拨下材料，请你照着图纸打出一把铁剑，赶上下一班换岗。";
        return m.type switch
        {
            MissionType.DistrictAid=>"驻军已经整装待发。请在出发前为他们提供资金、军备或人手，等行动顺利结束再来复命。",
            MissionType.DistrictVictory=>"城外的哨兵送来急报，商路附近出现了敌踪。领主请你带队消除这处威胁。",
            MissionType.DistrictHarvest=>"库房的储备还差一批。请按标记找到资源点，派人采回第一批物资，采得的材料归工坊所有。",
            MissionType.ClearCamp=>$"驿夫把一支折断的车轴扛进了{city}。他绕开{m.targetName}时翻了车，后面的粮车还堵在山道上。守备官请你清掉这座营地，让车队平安通过。",
            MissionType.ClearTeam=>$"几名商旅各自画下了袭击者的旗号，拼起来都指向{m.targetName}。守备官请你找到这支四处转移的战队，趁他们再次下手前击败他们。",
            MissionType.GarrisonEquipment=>$"换防时，{m.targetName}的士兵把同一件{item}传给了下一班。守备官翻了翻名册，决定补齐编队的缺额，让出城的人都能带上自己的装备。",
            MissionType.HeroEquipment=>$"{m.targetName}在军械库试遍了架上的{item}，临走时却两手空空。下一次出征在即，库管托你按这位英雄留下的要求挑选合适的装备。",
            MissionType.CraftOrder=>$"军需官带来一张反复折叠的图样。库房里虽有相似的货色，却和图上标注的尺寸对不上。他希望你亲手打造「{m.targetName}」，在交付时逐件验收。",
            MissionType.GuildGather=>"上一次送来的样本都混在同一只口袋里，谁也说不清收成是否稳定。冒险者公会请你去野外实际采集几次，替下一支出发的队伍探探底。",
            MissionType.GuildTrade=>$"{city}的冒险者公会准备给远行的队伍补货。账房担心一张旧价单作不得准，托你在本城交易区分批买些基础材料，看看眼下的货源如何。",
            MissionType.Construction when m.project?.level>1=>"旧建筑已经忙不过来了。城建官把扩建图铺在桌上，指着特意留出的通道。施工期间旧址还得照常运作，城里备好了工钱，建材由承建人筹措。",
            MissionType.Construction=>$"{city}的测量员已经在工地打下界桩。城建官拿出「{m.title}」的图样，只等有人备齐建材开工。领主拨出的工程款将在完工后结清。",
            MissionType.SiteVisit when m.targetLocation?.site?.kind==SiteKind.Dungeon=>
                $"从{m.targetName}回来的探路人只画出了入口。领主想知道门后还有多少守卫，请派英雄攻克一层，让后来的队伍有路可循。",
            MissionType.SiteVisit when m.targetLocation?.site?.IsRecruitment==true=>
                $"使者听说{m.targetName}有人愿意随队出征，几封招募信却都没收到回音。他请你亲自前往，招募一支编队，看看这条兵源是否可靠。",
            MissionType.SiteVisit when m.targetLocation?.site?.Permanent==false=>
                $"商人们对{m.targetName}的说法各不相同，有人说货架已空，也有人刚在那里做成买卖。使者想请你走一趟，完成一笔交易。",
            MissionType.SiteVisit=>$"{m.targetName}已经很久没向城里报过收成了。使者请你循着旧路去看看，亲自领取一次当地的产出，好让库房重新安排运输。",
            _=>"领主使者留下一封委托信，请你核对印信旁的要求，办妥后回城复命。"
        };
    }
}
