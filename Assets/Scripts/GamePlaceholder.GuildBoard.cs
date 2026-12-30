using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private GuildOrder selectedOrder, readingOrder;
    private Vector2 guildStoryScroll;
    private GUIContent guildStory;
    private Visitor guildVisit;
    private Vector2 portraitScroll;
    private GUIStyle guildStoryStyle, guildTextBase;
    private static readonly Color32[] ContractColors={
        new(69,101,78,255),new(49,99,135,255),new(109,67,134,255),
        new(161,80,33,255),new(149,45,49,255)
    };

    private void ReadOrder(GuildOffice issuer,GuildOrder order)
    {
        SelectOffice(issuer,0);
        selectedOrder=order;
        guildVisit=null;
    }

    private void VisitGuildCounter(GuildOffice issuer)
    {
        SelectOffice(issuer,issuer.CanExchange(BuildingDay) ? 1 : 0);
    }

    private void DrawOfficer(Rect rect,GuildOffice issuer)
    {
        DrawGuildOfficer(rect,issuer);
        if (issuer.lord!=null)
            DrawFactionBanner(new Rect(rect.xMax-rect.width*.32f,rect.center.y,rect.width*.31f,rect.height*.46f),issuer.lord);
    }

    private void DrawGuildOrders(float w,float h)
    {
        var all=LocalOffices.Where(g=>g.Visible(BuildingDay))
            .SelectMany(g=>g.board.Select(t=>(issuer:g,order:t))).ToList();
        var active=all.Where(x=>x.order.accepted).ToList();
        var offers=all.Where(x=>!x.order.accepted).ToList();
        var guests=visitors.accepted.Where(v=>LocalOffice(v.office)).OrderByDescending(v=>v.office.lord!=null).ToList();
        if(guildVisit!=null && !guests.Contains(guildVisit)) guildVisit=null;
        if(guildVisit==null && !all.Any(x=>x.order==selectedOrder))
        {
            selectedOrder=active.FirstOrDefault().order;
            if(selectedOrder==null && guests.Count!=0) guildVisit=guests[0];
            if(selectedOrder==null && guildVisit==null) selectedOrder=offers.FirstOrDefault().order;
        }
        if(guildVisit!=null) office=guildVisit.office;
        else if(selectedOrder!=null) office=all.First(x=>x.order==selectedOrder).issuer;

        const float stride=101;
        for(int column=0;column<2;column++)
        {
            bool taken=column==0;
            var rows=taken ? active : offers;
            int count=rows.Count+(taken ? guests.Count : 0);
            float width=HallList(column,h,taken ? "已接委托" : "可接委托",count,stride,
                taken ? "尚未接取委托" : "本期暂无新委托");
            for(int i=0;i<count;i++)
            {
                var v=i<rows.Count ? null : guests[i-rows.Count];
                var g=v==null ? rows[i].issuer : v.office;
                var t=v==null ? rows[i].order : null;
                var cell=new Rect(0,i*stride,width,stride-6);
                bool selected=v==null ? selectedOrder==t : guildVisit==v;
                bool over=GUI.enabled && cell.Contains(Event.current.mousePosition);
                partySkin.ChoiceFrame(cell,selected,over);
                var icon=new Rect(6,cell.y+15,63,63);
                if(v!=null) DrawOfficer(icon,g);
                else QuestArt.Order(icon,g.kind,t);
                var title=v==null ? t.title : "柜台委托";
                string state=v!=null ? $"铁匠铺  ·  余 {v.TurnsLeft(Today)} 回合" :
                    taken ? (t.Completed ? "已达标" : $"进度  {t.Progress(inventory)}/{t.target}") :
                    $"{GuildOffice.Grades[t.grade]}  ·  {GuildOffice.Deadlines[t.grade]} 天";
                GUI.Label(new Rect(70,cell.y+7,width-76,28),title,selected ? partySkin.onJade : partySkin.strong);
                GUI.Label(new Rect(70,cell.y+35,width-76,24),g.Name,selected ? partySkin.level : partySkin.caption);
                GUI.Label(new Rect(70,cell.y+59,width-76,26),state,selected ? partySkin.level : partySkin.caption);
                if(GUI.Button(cell,GUIContent.none,GUIStyle.none))
                {
                    ReadOrder(g,t);
                    guildVisit=v;
                }
            }
            GUI.EndScrollView();
        }

        var sheet=HallSheet(w,h);
        if(guildVisit!=null) DrawGuildVisit(guildVisit,sheet.width,h);
        else if(selectedOrder!=null) DrawGuildOrder(selectedOrder,sheet.width,h);
        else GUI.Label(new Rect(12,h*.45f,sheet.width-24,45),"本期委托已处理完毕，请等待换榜。",partySkin.strong);
        GUI.EndGroup();
    }

    private void DrawGuildOrder(GuildOrder t,float w,float h)
    {
        int progress=t.accepted ? t.Progress(inventory) : 0;
        QuestArt.Order(new Rect(20,12,66,66),office.kind,t);
        GUI.Label(new Rect(99,15,w-359,33),t.title,partySkin.heading);
        GUI.Label(new Rect(99,47,w-359,25),office.Name+"   ·   "+GuildOfficers[(int)office.kind],partySkin.body);
        var badge=new Rect(w-242,28,73,28);
        PartySkin.Fill(badge,ContractColors[t.grade],4);
        GUI.Label(badge,GuildOffice.Grades[t.grade],partySkin.onJade);
        HallGlyph(new Rect(w-153,22,39,39),Seal.Time);
        string time=t.Completed ? progress<t.target ? "待补货" : t.Delivery && !t.Gear ? "待交货" : "待领奖" :
            t.accepted ? $"剩 {Mathf.Max(0,t.end-guilds.day)} 天" : $"限 {GuildOffice.Deadlines[t.grade]} 天";
        GUI.Label(new Rect(w-112,22,92,39),time,partySkin.strong);
        PartySkin.Fill(new Rect(20,87,w-40,1),PartySkin.Rule);
        if(readingOrder!=t)
        {
            readingOrder=t;
            guildStoryScroll=Vector2.zero;
            guildStory=new GUIContent(GuildStories.Tell(office,t));
        }
        if(guildTextBase!=partySkin.body)
        {
            guildTextBase=partySkin.body;
            guildStoryStyle=new GUIStyle(partySkin.body){fontSize=16,alignment=TextAnchor.UpperLeft};
        }
        float y=h-340;
        float side=Mathf.Min(164,y-116);
        DrawOfficer(new Rect(25,100+(y-106-side)/2,side,side),office);
        var view=new Rect(side+44,103,w-side-62,y-115);
        float width=view.width-22;
        float height=Mathf.Ceil(guildStoryStyle.CalcHeight(guildStory,width))+6;
        guildStoryScroll=GUI.BeginScrollView(view,guildStoryScroll,new Rect(0,0,width,height));
        GUI.Label(new Rect(0,0,width,height),guildStory,guildStoryStyle);
        GUI.EndScrollView();

        PartySkin.Fill(new Rect(20,y,w-40,1),PartySkin.Rule);
        GUI.Label(new Rect(26,y+9,170,29),"委托目标",partySkin.section);
        GUI.Label(new Rect(w-192,y+9,166,29),t.accepted ? $"进度   {progress} / {t.target}" : $"目标   ×{t.target}",partySkin.strong);
        var target=new Rect(31,y+42,56,56);
        if(t.Gear && t.spec.recipes?.Length==1) DrawResource(target,t.spec.recipes[0]);
        else if(t.spec.targetKind!=GuildTarget.None) HallGlyph(target,Seal.Hunt);
        else QuestArt.Order(target,office.kind,t);
        GUI.Label(new Rect(106,y+33,w-140,74),t.Requirement,partySkin.body);
        if(t.accepted) PartySkin.Meter(new Rect(31,y+110,w-62,7),progress,t.target,PartySkin.Teal);
        PartySkin.Fill(new Rect(20,y+131,w-40,1),PartySkin.Rule);
        GUI.Label(new Rect(26,y+141,163,28),"委托奖励",partySkin.section);
        if(DistrictMode)
            CityStat(new Rect(142,y+139,152,30),Seal.Gold,$"+{t.RewardGold:N0}","委托金币，按委托难度和发布时的行业位阶计算");
        float pitch=(w-56)/3;
        int fame=office.lord?.ActiveCity==false ? 0 : Mathf.Clamp(t.fame,0,1000-office.Fame);
        DrawOrderReward(28,y+176,pitch,r=>HallGlyph(r,Seal.Standing),"声望","+"+fame,office.Name+"声望，上限 1000");
        DrawOrderReward(28+pitch,y+176,pitch,DrawGuildCoin,"贡献",
            $"+{GuildOffice.Scale(GuildOffice.Rewards[t.grade],t.tier):N0}",office.Name+"的贡献兑换额度");
        DrawOrderReward(28+2*pitch,y+176,pitch,r=>DrawGuildSeal(r,office),office.SealName,
            (t.grade==4 ? "×1–2" : "×1")+"  ·  "+GuildOffice.Chance[t.grade]+"%","结算时有机会获得刷新卷，可刷新该组织的兑换货品。");
        PartySkin.Fill(new Rect(20,h-85,w-40,1),PartySkin.Rule);
        if(!t.accepted)
        {
            bool room=guilds.Active<guilds.Capacity;
            GUI.Label(new Rect(28,h-73,w-247,57),!room ? "名额已满。完成或放弃已接委托，或研究「多方缔约」。" :
                t.Gear ? "可分批交货，已提交装备无法退回。" : t.Delivery ? "交付时从基地仓库扣除物品。" : "接取后开始累计进度。",partySkin.body);
            if(PactButton(new Rect(w-202,h-66,176,46),room ? "接取委托" : "名额已满",room))
            {
                guildMessage=guilds.Accept(office,t,inventory);
                if(t.accepted) hallScroll[0]=Vector2.zero;
            }
            return;
        }
        if(partySkin.Button(new Rect(26,h-66,142,46),"放弃委托"))
        {
            var issuer=office;
            AskGuild("放弃「"+t.title+"」将清空进度，本期不补发。"+(t.Gear ? "已提交装备不会退回。" : ""),
                ()=>guilds.Remove(issuer,t) ? "已放弃委托。" : "委托已到期。");
        }
        var submit=new Rect(w-202,h-66,176,46);
        if(t.Gear && progress<t.target)
        {
            if(partySkin.Button(submit,"交付装备",true)) OpenGuildDelivery(office,t);
            return;
        }
        if(PactButton(submit,t.Delivery && !t.Gear ? "交付物品" : "领取奖励",progress>=t.target))
        {
            var issuer=office;
            if(!t.Delivery || t.Gear) guildMessage=SubmitGuildTask(issuer,t);
            else
            {
                var take=t.Take(inventory);
                AskGuild("从基地仓库扣除以下物品（优先低阶、低价值）\n"+string.Join("\n",take.Select(x=>Describe(x.item,x.count))),
                    ()=>take.SequenceEqual(t.Take(inventory)) ? SubmitGuildTask(issuer,t) : "物品已变化，请重新确认。");
            }
        }
    }

    private void DrawOrderReward(float x,float y,float width,System.Action<Rect> draw,string label,string amount,string tip)
    {
        var cell=new Rect(x,y,width,63);
        draw(new Rect(x,y+1,59,59));
        GUI.Label(new Rect(x+64,y+2,width-67,24),label,partySkin.body);
        GUI.Label(new Rect(x+64,y+27,width-67,30),amount,partySkin.section);
        if(GUI.enabled && cell.Contains(Event.current.mousePosition)) guildTip=tip;
    }

    private void DrawGuildVisit(Visitor v,float w,float h)
    {
        visitorStock=inventory.GetItems();
        DrawOfficer(new Rect(32,16,105,105),v.office);
        VisitorSign(new Rect(24,16,45,45),v);
        GUI.Label(new Rect(157,26,w-324,37),v.Title,partySkin.heading);
        GUI.Label(new Rect(157,66,w-324,32),"铁匠铺  ·  访客委托",partySkin.section);
        DrawSandglass(new Vector2(w-131,54),38,v.TurnsLeft(Today),v.TurnsLeft(Today)<=1);
        PartySkin.Fill(new Rect(20,137,w-40,1),PartySkin.Rule);
        GUI.Label(new Rect(32,146,w-64,35),"交付需求",partySkin.heading);
        for(int i=0;i<v.lines.Count;i++)
        {
            var line=v.lines[i];
            float x=32+i%2*(w-48)/2, y=187+i/2*97;
            DrawVisitItem(new Rect(x-4,y-4,86,86),line);
            GUI.Label(new Rect(x+89,y,(w-48)/2-100,50),line.Label,partySkin.body);
            GUI.Label(new Rect(x+89,y+51,142,27),$"{line.delivered} / {line.amount}",partySkin.section);
        }
        if(v.deal==null) DrawVisitRewards(new Rect(24,h-235,w-48,127),v,PreviewVisit(v));
        else GUI.Label(new Rect(30,h-166,w-56,82),$"Combo {v.deal.Combo}/{v.deal.Total} · 每项独立截止\n在铁匠铺查看各项条款、奖励和进度。",partySkin.body);
        bool home=cityInterfaceLocation==playerTeams.BaseCity;
        if(PactButton(new Rect(w-224,h-76,194,48),home ? "前往铁匠铺交付" : "需返回基地交付",home))
        {
            VisitTownBuilding(1);
            InspectVisit(v);
        }
    }

    private string SubmitGuildTask(GuildOffice issuer, GuildOrder order)
    {
        bool accepted = issuer.board.Contains(order) && order.accepted;
        string result = guilds.Submit(issuer,order,inventory);
        if (accepted && !issuer.board.Contains(order))
        {
            if(DistrictMode)
            {
                EarnGold(order.RewardGold);
                result+=$" 金币 +{order.RewardGold:N0}。";
            }
            bool festival=During(SeasonEvent.Festival);
            if(festival || order.grade>=3)
                result+=ExtraLoot(issuer.Name,order.tier,0,festival?10:3,festival?35:15,GuildBias(issuer.kind));
            PracticeAction(PracticeEvent.Commission);
        }
        return result;
    }
}
