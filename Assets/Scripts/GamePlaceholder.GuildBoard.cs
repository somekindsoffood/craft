using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private GuildOrder selectedOrder, readingOrder;
    private Vector2 guildStoryScroll;
    private GUIContent guildStory;
    private int guildFilter;
    private Vector2 portraitScroll;
    private GUIStyle guildStoryStyle, guildTitleStyle, orderHeading, orderBadge, longOfficer;
    private static readonly string[] BoardFilters={"全部","已接","本会"};
    private static readonly string[] OfficerLabels={"深岩","苍林","红炉","七曜","星环","白银","远行者"};
    private static readonly Color32[] ContractColors={
        new(69,101,78,255),new(49,99,135,255),new(109,67,134,255),
        new(161,80,33,255),new(149,45,49,255)
    };

    private void ReadOrder(GuildOffice issuer,GuildOrder order)
    {
        SelectOffice(issuer,0);
        selectedOrder=order;
    }

    private void VisitGuildCounter(GuildOffice issuer)
    {
        if (guildFilter==2) guildListScroll=Vector2.zero;
        SelectOffice(issuer,issuer.CanExchange(BuildingDay) ? 1 : 0);
    }

    private void DrawOfficer(Rect rect,GuildOffice issuer)
    {
        if(!guildPortraits.TryGetValue(issuer.kind,out var unit))
            guildPortraits[issuer.kind]=unit=UnitRegistry.CreateInstance(GuildFaces[(int)issuer.kind]);
        GUI.DrawTexture(rect,GetUnitPortraitVariant(unit,""),ScaleMode.ScaleToFit);
        if (issuer.lord!=null)
            DrawFactionBanner(new Rect(rect.xMax-rect.width*.32f,rect.center.y,rect.width*.31f,rect.height*.46f),issuer.lord);
    }

    private static string RewardLine(GuildOrder t) =>
        $"声望 +{t.fame}    贡献 +{GuildOffice.Scale(GuildOffice.Rewards[t.grade],t.tier):N0}";

    private void DrawGuildSidebar()
    {
        orderHeading ??= PartySkin.Label(15,PartySkin.Ink,true,true);
        orderBadge ??= PartySkin.Label(12,PartySkin.Cream,true,true);
        var list=guilds.offices.Where(g=>g.Visible(BuildingDay)).ToList();
        PartySkin.Fill(new Rect(306,63,1,576),PartySkin.Rule);
        GUI.Label(new Rect(22,58,156,30),$"委托栏   {guilds.Active} / {guilds.Capacity}",partySkin.heading);
        GUI.Label(new Rect(184,60,118,28),$"{GuildLeague.Period-guilds.day%GuildLeague.Period} 天后换榜",partySkin.caption);
        for(int i=0;i<BoardFilters.Length;i++)
            if(partySkin.Button(new Rect(22+92*i,92,86,30),BoardFilters[i],guildFilter==i))
            {
                guildFilter=i;
                guildListScroll=Vector2.zero;
            }

        var entries=list.Where(g=>guildFilter!=2 || g==office)
            .SelectMany(g=>g.board.Where(t=>guildFilter!=1 || t.accepted).Select(t=>(g,t)))
            .OrderByDescending(pair=>pair.t.accepted).ToList();
        var orders=new Rect(20,130,279,291);
        bool inside=orders.Contains(Event.current.mousePosition);
        guildListScroll=GUI.BeginScrollView(orders,guildListScroll,new Rect(0,0,259,(entries.Count+1)/2*73));
        if(entries.Count==0) GUI.Label(new Rect(0,12,252,35),"暂无委托",partySkin.center);
        for(int i=0;i<entries.Count;i++)
        {
            var (g,t)=entries[i];
            var tile=new Rect(1+i%2*130,i/2*73,125,68);
            bool hover=inside && GUI.enabled && tile.Contains(Event.current.mousePosition);
            bool selected=guildTab==0 && selectedOrder==t;
            partySkin.Tile(tile,false,hover);
            if(selected) PartySkin.Fill(tile,new Color(.96f,.69f,.21f,.22f),5);
            if(GUI.Button(tile,GUIContent.none,GUIStyle.none)) ReadOrder(g,t);
            QuestArt.Order(new Rect(tile.x+6,tile.y+3,39,37),g.kind,t);
            var badge=new Rect(tile.x+48,tile.y+10,67,21);
            PartySkin.Fill(badge,ContractColors[t.grade],4);
            GUI.Label(badge,GuildOffice.Grades[t.grade],orderBadge);
            GUI.Label(new Rect(tile.x+2,tile.y+37,tile.width-4,25),t.title,orderHeading);
            if(selected || t.accepted)
                PartySkin.Fill(new Rect(tile.x+5,tile.yMax-5,tile.width-10,3),
                    t.Completed ? Brass : t.accepted ? PartySkin.Teal : PartySkin.Rule);
            if(t.accepted)
            {
                var seal=new Rect(tile.x,tile.y,19,19);
                PartySkin.Fill(seal,t.Completed ? new Color32(159,99,27,255) : PartySkin.Teal,9);
                GUI.Label(seal,t.Completed ? "成" : "接",orderBadge);
            }
            if(hover)
            {
                string progress=t.accepted ? $"进度 {t.Progress(inventory)}/{t.target}" : $"目标 {t.target}";
                guildTip=$"{g.Name}  ·  {GuildOfficers[(int)g.kind]}\n{t.title}  ·  {GuildOffice.Grades[t.grade]}  ·  {t.TimeLabel(guilds.day)}\n"+
                    $"{t.Requirement}\n{progress}    {RewardLine(t)}";
            }
        }
        GUI.EndScrollView();
        PartySkin.Fill(new Rect(21,429,274,1),PartySkin.Rule);
        GUI.Label(new Rect(22,436,153,29),"行会代表",partySkin.heading);
        GUI.Label(new Rect(165,436,129,29),"点击肖像兑换",partySkin.caption);
        var reps=new Rect(20,469,279,170);
        bool overReps=reps.Contains(Event.current.mousePosition);
        portraitScroll=GUI.BeginScrollView(reps,portraitScroll,new Rect(0,0,258,(list.Count+3)/4*84));
        for(int i=0;i<list.Count;i++)
        {
            var g=list[i];
            var r=new Rect(1+i%4*64,i/4*84,61,80);
            bool hover=overReps && GUI.enabled && r.Contains(Event.current.mousePosition);
            if(g==office || hover) partySkin.Tile(r,false,true);
            if(GUI.Button(r,GUIContent.none,GUIStyle.none)) VisitGuildCounter(g);
            DrawOfficer(new Rect(r.x+2,r.y+1,57,57),g);
            DrawGuildSeal(new Rect(r.x+1,r.y+36,21,21),g);
            string name=g.lord==null ? OfficerLabels[(int)g.kind] : g.Name.Replace("领主府","");
            longOfficer ??= PartySkin.Label(11,PartySkin.Ink,true,true);
            if(name.Length>5) name=name.Substring(0,4)+"…";
            GUI.Label(new Rect(r.x,r.y+56,r.width,20),name,name.Length>4 ? longOfficer : partySkin.caption);
            if(g==office) PartySkin.Fill(new Rect(r.x+6,r.yMax-4,49,3),PartySkin.Teal);
            if(hover) guildTip=$"{g.Name}    {GuildOfficers[(int)g.kind]}\n"+
                $"{GuildOffice.Ranks[g.Level]}   {g.Fame} 声望   ·   {g.credit:N0} 贡献";
        }
        GUI.EndScrollView();
    }

    private void DrawGuildOrders()
    {
        if (selectedOrder==null || !office.board.Contains(selectedOrder))
            selectedOrder=office.board.OrderByDescending(x=>x.accepted).FirstOrDefault();
        var t=selectedOrder;
        if(t==null)
        {
            GUI.Label(new Rect(336,240,740,60),"本组织暂无委托，可从左侧查看其他委托。",partySkin.center);
            return;
        }
        guildTitleStyle ??= PartySkin.Label(26,PartySkin.Ink,true);
        guildStoryStyle ??= PartySkin.Label(16,new Color32(77,53,34,255),false,false,true);
        var sheet=new Rect(318,151,800,447);
        partySkin.Panel(sheet,true);
        var ink=ContractColors[t.grade];
        PartySkin.Fill(new Rect(338,168,3,219),ink);
        DrawOfficer(new Rect(354,196,126,126),office);
        QuestArt.Order(new Rect(498,162,48,48),office.kind,t);
        GUI.Label(new Rect(346,330,145,28),GuildOfficers[(int)office.kind],partySkin.caption);
        GUI.Label(new Rect(556,166,284,42),t.title,guildTitleStyle);
        var badge=new Rect(846,175,76,26);
        PartySkin.Fill(badge,ink,4);
        GUI.Label(badge,GuildOffice.Grades[t.grade],partySkin.onJade);
        int progress=t.accepted ? t.Progress(inventory) : 0;
        GUI.Label(new Rect(928,169,174,38),t.Completed && t.Delivery && progress < t.target ? "免过期 · 待补货" : t.TimeLabel(guilds.day),partySkin.center);
        if(readingOrder!=t)
        {
            readingOrder=t;
            guildStoryScroll=Vector2.zero;
            guildStory=new GUIContent(GuildStories.Tell(office,t));
        }
        // 单独滚动来信，任务目标、报酬和操作始终可见。
        var view=new Rect(503,208,590,183);
        float width=view.width-21;
        float height=Mathf.Ceil(guildStoryStyle.CalcHeight(guildStory,width))+4;
        guildStoryScroll=GUI.BeginScrollView(view,guildStoryScroll,new Rect(0,0,width,height));
        GUI.Label(new Rect(0,0,width,height),guildStory,guildStoryStyle);
        GUI.EndScrollView();

        PartySkin.Fill(new Rect(344,398,747,1),PartySkin.Rule);
        GUI.Label(new Rect(347,407,110,30),"委托要求",partySkin.heading);
        string requirement=t.Requirement;
        if(t.goal==GuildGoal.Crafts && labelStyle.CalcSize(new GUIContent(requirement)).x>610)
            requirement=requirement.Replace(" 每种","\n每种");
        GUI.Label(new Rect(464,400,616,52),requirement,labelStyle);
        GUI.Label(new Rect(347,452,248,26),t.accepted ? $"当前进度    {progress} / {t.target}" : $"目标数量    {t.target}",partySkin.section);
        if(t.accepted) PartySkin.Meter(new Rect(586,460,497,10),progress,t.target,PartySkin.Teal);
        else GUI.Label(new Rect(586,452,497,26),t.Delivery ? "从基地仓库交付，提交前可核对明细。" : "从接取起累计进度。",smallStyle);
        PartySkin.Fill(new Rect(344,482,747,1),PartySkin.Rule);
        GUI.Label(new Rect(347,484,110,37),"约定报酬",partySkin.heading);
        DrawGuildCoin(new Rect(461,491,25,25));
        GUI.Label(new Rect(497,483,590,40),RewardLine(t)+
            $"      {office.SealName} ×{(t.grade==4 ? "1–2" : "1")}   {GuildOffice.Chance[t.grade]}%",labelStyle);
        string note=t.Gear ? "可分批交付，含待售。须完好、未锁定，无镶嵌和装饰。" :
            t.spec.targetKind!=GuildTarget.None ? "专属战队只与玩家交战，放弃委托后撤销。" :
            $"行业 {t.tier} 阶  ·  下期每组织 {guilds.BoardSize} 份委托";
        GUI.Label(new Rect(346,526,395,55),note,smallStyle);
        if(!t.accepted)
        {
            if(partySkin.Button(new Rect(897,532,180,46),"接取委托",true))
                guildMessage=guilds.Accept(office,t,inventory);
            return;
        }
        if(partySkin.Button(new Rect(752,532,128,46),"放弃委托"))
            AskGuild("放弃「"+t.title+"」将清空进度，本期不补发。",()=>guilds.Remove(office,t) ? "已放弃委托。" : "委托已到期。");
        bool enabled=GUI.enabled;
        if(t.Gear && progress<t.target)
        {
            if(partySkin.Button(new Rect(897,532,180,46),"交付装备",true))
                OpenGuildDelivery(office,t);
            return;
        }
        GUI.enabled=enabled && progress>=t.target;
        if(partySkin.Button(new Rect(897,532,180,46),t.Delivery && !t.Gear ? "交付物品" : "领取奖励",true))
        {
            if(!t.Delivery || t.Gear) guildMessage=SubmitGuildTask(office,t);
            else
            {
                var take=t.Take(inventory);
                AskGuild("从基地仓库扣除以下物品（优先低阶、低价值）\n"+string.Join("\n",take.Select(x=>Describe(x.item,x.count))),
                    ()=>take.SequenceEqual(t.Take(inventory)) ? SubmitGuildTask(office,t) : "物品已变化，请重新确认。");
            }
        }
        GUI.enabled=enabled;
    }
    private string SubmitGuildTask(GuildOffice issuer, GuildOrder order)
    {
        bool accepted = issuer.board.Contains(order) && order.accepted;
        string result = guilds.Submit(issuer,order,inventory);
        if (accepted && !issuer.board.Contains(order)) PracticeAction(PracticeEvent.Commission);
        return result;
    }
}
