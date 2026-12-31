using System;
using System.Linq;
using UnityEngine;
using D=DistrictKind;

public sealed partial class GamePlaceholder
{
    private static readonly Color MartialRed=new Color32(180,54,40,255),CraftBlue=new Color32(46,113,185,255);
    private static void PointOrb(float x,float y,Color tint)
    {
        PartySkin.Fill(new Rect(x,y,22,22),new Color32(81,60,39,255),11);
        PartySkin.Fill(new Rect(x+1,y+1,20,20),tint,10);
        PartySkin.Fill(new Rect(x+5,y+4,7,6),new Color(1,1,1,.65f),4);
    }

    private void DrawActionOrbs(Rect map)
    {
        int red=playerTeams.TechnologyTree.MilitaryLimit, blue=ResponseArtisanLimit;
        int width=19+27*(red+blue);
        var strip=new Rect(map.xMax-width-6,map.y+5,width,30);
        PartySkin.Fill(strip,new Color32(25,37,40,213),15);
        for(int i=0;i<red+blue;i++)
        {
            bool military=i<red;
            bool full=military ? i<districtEvents.military : i-red<districtEvents.artisan;
            PointOrb(strip.x+6+i*27+(military?0:12),strip.y+4,
                full ? (military?MartialRed:CraftBlue) : PartySkin.Ink);
        }
        if(strip.Contains(Event.current.mousePosition))
            craftTip=$"红球 · 军事点 {districtEvents.military} / {red}    蓝球 · 工匠点 {districtEvents.artisan} / {blue}";
    }

    private Texture2D EventPicture(DistrictIncident e)
    {
        if(e.Visit!=null) return LocationIcon(e.Visit);
        if(e.kind==D.Resource) return LocationLayer(WorldLocationType.Gathering,(int)e.Node.Definition.resourceType)??gatheringTexture;
        if(e.kind==D.Dungeon) return DungeonArt(e.theme);
        if(e.kind==D.War) return CityLayer(e.targetCity.race);
        if(e.kind==D.Camp) return LocationLayer(WorldLocationType.Camp,(int)e.guards.camp.definition.race)??SiteArtwork(SiteKind.MercenaryCamp);
        return e.guards?.Members.Count>0?GetUnitPortrait(e.guards.Members[0]):null;
    }

    private string MarkerText(CityAgenda board,DistrictIncident e)
    {
        if(e.Visit!=null) return $"停留还剩 {e.until-Today} 回合";
        if(e.encounter!=null) return "交战中";
        var job=e.dispatch??board.Plan(e);
        if(job!=null) return (e.dispatch!=null?"我方":"驻军")+(job.Left(Today)>0?$" · {job.Left(Today)} 回合":" · 就绪");
        if(e.Attack) return (e.owner==Claim.Player?"我的":"城市")+" · 遇袭";
        if(e.Pending!=LocationEventKind.None) return "处理发现";
        if(e.owner!=Claim.Free) return (e.owner==Claim.City?"城市":"我的")+" · "+MiningTurns(e)+" 回合";
        if(e.kind==D.Dungeon) return $"{e.floors} 层 · 地下城";
        if(e.Node!=null) return (e.guarded?"守卫 · ":"")+e.Node.RichnessLabel+(e.guardGrade>0?$" · 优质率 +{10*e.guardGrade}%":"");
        return e.kind==D.War?"边境战事":$"{e.rank} 阶 · "+(e.kind==D.Camp?"营地":e.kind==D.Patrol?"巡逻队":"野兽");
    }

    private void PreparationBar(Rect r,DistrictOrder job)
    {
        PartySkin.Fill(r,new Color32(15,38,41,255),2);
        float width=(r.width-2)*job.Progress(Today);
        if(width>0) PartySkin.Fill(new Rect(r.x+1,r.y+1,width,r.height-2),
            job.Left(Today)>0?PartySkin.Gold:new Color32(120,230,170,255),1);
        int n=job.goal.PreparationTurns;
        for(int j=1;j<n;j++) PartySkin.Fill(new Rect(r.x+r.width*j/n,r.y,1,r.height),PartySkin.Ink);
    }

    private bool BackFromIncident()
    {
        if(selectedIncident?.Visit?.site.IsMerchant==true)
        {
            if(openTradeFilter!=null) { openTradeFilter=null;return true; }
            if(tradeMenuSide!=0) { tradeMenuSide=0;return true; }
        }
        if(aidChoice!=null) { aidChoice=null;return true; }
        if(assembling) { ClearResponseSelection(selectedIncident);return true; }
        if(showingGarrison || selectedIncident!=null) { ClearResponseSelection();return true; }
        return false;
    }

    private void OpenGarrison()
    {
        ClearResponseSelection();
        planScroll=Vector2.zero;
        showingGarrison=true;
    }

    private void DrawDistrictAdventure(Rect rect)
    {
        var board=districtEvents.At(cityInterfaceLocation);
        if(board==null) return;
        if(selectedIncident!=null && (selectedIncident.done || !board.entries.Contains(selectedIncident)))
        {
            string result=responseNotice;
            ClearResponseSelection();
            responseNotice=result;
        }
        if(aidChoice!=null || showingGarrison)
        {
            partySkin.Panel(rect,true);
            rect.yMin-=48;
            if(aidChoice!=null) DrawAidPage(rect);
            else DrawGarrisonLog(rect,board);
            return;
        }

        if(selectedIncident?.Visit is WorldLocation stop)
        {
            if(board.city!=playerTeams.BaseCity || selectedIncident.until<=Today || SiteTime>=stop.site.Expires)
            {
                ClearResponseSelection();
                responseNotice="该地点已离开本城。";
            }
            else if(stop.site.IsMerchant)
            {
                DrawSiteWindow(rect,selectedIncident);
                return;
            }
        }
        var map=EventArea(rect);
        bool detail=selectedIncident!=null;
        PartySkin.Fill(PartySkin.Inset(map,-2),PartySkin.Ink,4);
        DrawEventBoard(map,board,!detail);
        var incoming=Threats(board.city).FirstOrDefault();
        DrawActionOrbs(map);
        var plans=new Rect(map.x+6,map.y+5,incoming==null?211:374,30);
        if(!detail && plans.Contains(Event.current.mousePosition))
            craftTip=$"{board.city.name}   ·   第 {Today} 回合   ·   地下城发现率 {DungeonOdds(board.city)}%\n事件加速卷 ×{inventory.GetConsumableQuantity(ItemRegistry.EventPriorityScroll)}";
        PartySkin.Fill(plans,incoming==null?PartySkin.Teal:MartialRed,6);
        HallGlyph(new Rect(plans.x+5,plans.y+1,28,28),incoming==null?Seal.Team:Seal.Defend);
        GUI.Label(new Rect(plans.x+34,plans.y,plans.width-36,plans.height),
            incoming==null?$"驻军部署   ·   {board.orders.Count} 项计划  ›":
            "敌军来袭   ·   "+(incoming.Left(Today)==0?"本回合全员守城":incoming.Timing(Today))+"   ›",partySkin.onJade);
        if(!detail && GUI.Button(plans,GUIContent.none,GUIStyle.none)) OpenGarrison();
        if(!detail)
        {
            if(!string.IsNullOrEmpty(responseNotice))
            {
                var note=AtCenter(new Vector2(map.center.x,map.yMax-32),Mathf.Min(map.width-48,542),44);
                PartySkin.Fill(note,PartySkin.Teal,6);
                GUI.Label(note,responseNotice,partySkin.onJade);
            }
            return;
        }
        if(selectedIncident.Visit!=null)
        {
            DrawSiteWindow(map,selectedIncident);
            return;
        }
        OpenDistrictDungeon(selectedIncident);
        var panel=AtCenter(map.center,692,Mathf.Min(IncidentHeight(board,selectedIncident),map.height-16));
        PartySkin.Fill(map,new Color(.03f,.07f,.08f,.47f));
        partySkin.Panel(panel);
        if(PageCloseButton(panel) || Event.current.type==EventType.MouseDown && Event.current.button==0 &&
            GUI.enabled && map.Contains(Event.current.mousePosition) && !panel.Contains(Event.current.mousePosition))
        {
            if(Event.current.type==EventType.MouseDown) Event.current.Use();
            ClearResponseSelection();
            return;
        }
        DrawResponseDetail(panel,board,selectedIncident);
    }

    private float IncidentHeight(CityAgenda board,DistrictIncident e)
    {
        if(assembling) return e.Combat ? 620 : 332;
        var plan=board.Plan(e);
        bool feature=e.dungeon!=null && plan==null && e.dispatch==null && e.encounter==null;
        float height=93+(e.Node!=null?77:0)+(feature?194:e.dungeon!=null?116:0);
        if(!feature && e.guards!=null && e.dispatch==null && e.Combat) height+=62;
        if(e.dispatch!=null) return height+140+75+78;
        if(e.kind==D.Patrol && !e.elite && plan==null) height+=37;
        if(e.Node!=null && e.owner!=Claim.City && e.Pending==LocationEventKind.None && plan==null) height+=48;
        if(plan!=null)
        {
            height+=186;
            if(e.kind!=D.War && e.owner==Claim.Free && !ledger.aid.Exists(a=>a.order==plan)) height+=36;
        }
        if(e.encounter!=null) return height+78;
        if(e.Pending is LocationEventKind.Seam or LocationEventKind.Cache && e.owner==Claim.Player) return height+112;
        if(e.dungeon?.AttemptActive==true) height+=37;
        bool canRespond=e.owner!=Claim.City && e.kind!=D.War;
        return height+(canRespond?132:30)+(string.IsNullOrEmpty(responseNotice)?0:50);
    }

    private void DrawResponseDetail(Rect r,CityAgenda board,DistrictIncident e)
    {
        float x=r.x+14,y=r.y+14,w=r.width-28;
        var p=board.Plan(e);
        bool feature=e.dungeon!=null && !assembling && p==null && e.dispatch==null &&
            e.encounter==null;
        // 标题行右端为关闭键预留固定空间。
        IncidentTitle(new Rect(x,y,w-112,72),e,board,feature);
        y+=79;
        PartySkin.Fill(new Rect(x,y-5,w,1),PartySkin.Rule);
        if(assembling) { DrawSortie(r,board,e);return; }
        if(e.Node!=null)
        {
            DepositFacts(new Rect(x,y,w,70),e);
            y+=77;
        }
        if(feature)
        {
            var dungeon=e.dungeon;
            Color theme=e.theme switch
            {
                DungeonTheme.Frost=>new Color32(39,121,159,255),
                DungeonTheme.Forest=>new Color32(84,119,39,255),
                DungeonTheme.Sanctum=>new Color32(173,121,34,255),
                DungeonTheme.Arena=>MartialRed,
                DungeonTheme.Void=>new Color32(119,62,161,255),
                _=>new Color32(186,77,24,255)
            };
            GUI.DrawTexture(new Rect(x+1,y+3,186,186),EventPicture(e),ScaleMode.ScaleToFit);
            float left=x+198,space=w-205;
            string floor=dungeon.CurrentStage==null ? "已通关" :
                $"第 {dungeon.ClearedStages+1} 层   {dungeon.CurrentStage.name}";
            GUI.Label(new Rect(left,y+6,space,30),floor,partySkin.section);
            int count=dungeon.stages.Count;
            for(int i=0;i<count;i++)
                PartySkin.Fill(new Rect(left+i*space/count,y+42,space/count-4,6),
                    i<dungeon.ClearedStages ? PartySkin.Teal : i==dungeon.ClearedStages ? theme : PartySkin.Rule,3);
            CityStat(new Rect(left,y+56,space,31),Seal.Reserve,dungeon.DungeonStatus,"地下城进度");
            IncidentNote(new Rect(left,y+89,space,52),Seal.Trial,dungeon.ThemeRule);
            IncidentNote(new Rect(left,y+144,space,43),Seal.Requisition,"仅英雄参战，每回合可推进一层。");
            y+=194;
        }
        else if(e.dungeon!=null)
        {
            IncidentNote(new Rect(x,y,w,32),Seal.Floors,e.dungeon.DungeonStatus+"   ·   "+e.dungeon.CurrentStage?.name);
            IncidentNote(new Rect(x,y+34,w,44),Seal.Trial,e.dungeon.ThemeRule);
            IncidentNote(new Rect(x,y+80,w,32),Seal.Requisition,"仅英雄参战，每回合可推进一层。");
            y+=116;
        }
        if(!feature && e.guards!=null && e.dispatch==null && e.Combat)
        {
            IncidentParty(new Rect(x,y,w,56),"敌军",e.guards.Characters,e.guards.Members);
            y+=62;
        }
        if(e.dispatch is DistrictOrder job)
        {
            OrderFacts(new Rect(x,y,w,133),job,true);
            y+=140;
            int left=job.Left(Today);
            IncidentNote(new Rect(x,y,w,35),Seal.Contract,left>0?"每张加速卷提前 1 回合。":
                !e.Retained && e.until==Today+1?"已就绪，请在本回合执行，逾期目标消失。":"准备完毕，执行时不再扣除点数。");
            IncidentNote(new Rect(x,y+39,w,36),Seal.Penalty,"撤回将解除派遣，仅当回合返还行动点，加速卷不退还。");
            float by=r.yMax-62;
            if(partySkin.Button(new Rect(x,by,90,42),"撤回")) CancelDispatch(board,e,"主动撤回");
            else if(left>0)
            {
                bool enabled=GUI.enabled;
                GUI.enabled=enabled && inventory.GetConsumableQuantity(ItemRegistry.EventPriorityScroll)>0;
                if(partySkin.Button(new Rect(x+98,by,w-98,42),"加速 1 回合 · 消耗 1 张",true)) SpeedDispatch(board,e);
                GUI.enabled=enabled;
            }
            else if(partySkin.Button(new Rect(x+98,by,w-98,42),e.Combat?"开始战斗":"执行开采",true))
                ExecuteDispatch(board,e);
            return;
        }
        if(e.kind==D.Patrol && !e.elite && p==null)
        {
            IncidentNote(new Rect(x,y,w,34),Seal.Training,"轻装巡逻队，适合新兵和低阶英雄练习。");
            y+=37;
        }
        if(e.Node!=null && e.owner!=Claim.City && e.Pending==LocationEventKind.None && p==null)
        {
            IncidentNote(new Rect(x,y,w,45),Seal.Loot,"开采可能发现矿脉或宝箱。遇袭后需要重新派队清剿。");
            y+=48;
        }
        if(p!=null)
        {
            OrderFacts(new Rect(x,y,w,133),p,false);
            y+=139;
            AidMenu(new Rect(x,y,w,40),p);
            y+=47;
            if(e.kind!=D.War && e.owner==Claim.Free && !ledger.aid.Exists(a=>a.order==p))
            {
                IncidentNote(new Rect(x,y,w,34),Seal.Contract,"抢占消耗 1 张卷并提前 1 回合，驻军计划随之撤销。");
                y+=36;
            }
        }
        float bottom=r.yMax-62;
        if(e.encounter!=null)
        {
            if(partySkin.Button(new Rect(x,bottom,w,42),"查看战斗",true)) OpenBattleView(e.encounter);
            return;
        }
        if(e.Pending is LocationEventKind.Seam or LocationEventKind.Cache && e.owner==Claim.Player)
        {
            IncidentNote(new Rect(x,y,w,34),e.Pending==LocationEventKind.Seam?Seal.Mine:Seal.Loot,
                e.Pending==LocationEventKind.Seam?$"发现{e.resource.events.SeamName(e.Node)} · 储量 +{e.resource.events.ExtraPercent}%":"发现隐藏宝箱");
            if(partySkin.Button(new Rect(x,bottom,150,42),"收取 / 勘探",true)) DecideDeposit(board,e,true);
            if(partySkin.Button(new Rect(x+162,bottom,150,42),"放弃")) DecideDeposit(board,e,false);
            return;
        }
        if(e.dungeon?.AttemptActive==true)
        {
            if(partySkin.Button(new Rect(x,y,w,33),"撤离地下城 · 结束此次挑战"))
            {
                e.dungeon.LeaveDungeon();
                e.done=!e.dungeon.CanProgress;
            }
            y+=37;
        }
        if(!string.IsNullOrEmpty(responseNotice))
        {
            GUI.Label(new Rect(x,y+2,w,46),responseNotice,partySkin.body);
            y+=50;
        }
        if(e.owner!=Claim.City && e.kind!=D.War)
        {
            int delay=Math.Max(0,e.PreparationTurns-(p!=null?1:0));
            PartySkin.Fill(new Rect(x,bottom-60,w,1),PartySkin.Rule);
            CostAndTime(new Rect(x,bottom-52,w,36),e,delay);
            string reason=BlockResponse(board,e,false);
            bool enabled=GUI.enabled;
            GUI.enabled=enabled && reason==null;
            string action=e.Combat?"组建队伍":e.owner==Claim.Player?"开采":"派遣采集";
            if(partySkin.Button(new Rect(x,bottom,w,42),reason??((p==null?"":"抢先响应 · ")+action),true))
            {
                if(e.Combat || p!=null) {assembling=true;sortieHeroes.Clear();sortieUnits.Clear();}
                else Respond(board,e,false);
            }
            GUI.enabled=enabled;
        }
    }

    private void DrawSortie(Rect r,CityAgenda board,DistrictIncident e)
    {
        float x=r.x+14,w=r.width-28,top=r.y+98;
        int power=sortieHeroes.Sum(h=>h.CombatPower)+sortieUnits.Sum(u=>(int)u.EstimateFormationPower(u.formationCount));
        if(e.Combat)
            CityStat(new Rect(x,top,w,32),Seal.Team,$"已选战力 {power:N0}","派出部队");
        else IncidentNote(new Rect(x,top,w,32),Seal.Harvest,"由基地工匠组织开采");
        var team=playerTeams.Base;
        var heroes=team.Characters.Members.Where(c=>c.CanFight && !AssignedHero(c)).ToList();
        var units=team.Units.Members.Where(u=>!AssignedUnit(u) && ReadyUnit(u)&&e.kind!=D.Dungeon).ToList();
        if(e.Combat)
        {
            var area=new Rect(x,top+35,w,r.height-312);
            responseScroll=GUI.BeginScrollView(area,responseScroll,new Rect(0,0,w-21,(heroes.Count+units.Count)*60));
            int i=0;
            bool Member(Texture2D portrait,string name,string strength,bool selected)
            {
                var row=new Rect(0,i++*60,w-22,56);
                partySkin.Tile(row,selected,row.Contains(Event.current.mousePosition));
                GUI.DrawTexture(new Rect(6,row.y+2,52,52),portrait,ScaleMode.ScaleToFit);
                GUI.Label(new Rect(72,row.y,row.width-242,row.height),name,partySkin.strong);
                CityStat(new Rect(row.xMax-156,row.y+10,150,36),Seal.Power,strength,"战力");
                return GUI.Button(row,GUIContent.none,GUIStyle.none);
            }
            foreach(var h in heroes)
            {
                bool chosen=sortieHeroes.Contains(h);
                if(Member(HeroPortrait(h),$"{h.displayName} · {h.profession}",h.CombatPower.ToString("N0"),chosen))
                {
                    if(chosen) sortieHeroes.Remove(h);
                    else sortieHeroes.Add(h);
                }
            }
            foreach(var u in units)
            {
                bool chosen=sortieUnits.Contains(u);
                if(Member(GetUnitPortrait(u),$"{u.displayName} ×{u.formationCount}",u.EstimateFormationPower(u.formationCount).ToString("N0"),chosen))
                {
                    if(chosen) sortieUnits.Remove(u);
                    else sortieUnits.Add(u);
                }
            }
            if(i==0) GUI.Label(new Rect(2,4,w-30,68),e.kind==D.Dungeon?"请先在铁匠铺完成英雄订单并招募。":"驻军暂无可用兵力，请前往铁匠铺或训练场招募。",partySkin.body);
            GUI.EndScrollView();
        }
        float bottom=r.yMax-60;
        var reason=BlockResponse(board,e,true);
        bool priority=board.Plan(e)!=null;
        int delay=Math.Max(0,e.PreparationTurns-(priority?1:0));
        IncidentNote(new Rect(x,bottom-112,w,32),priority?Seal.Speed:Seal.Team,
            priority?"抢占消耗 1 张卷，撤销领主计划。":"确认派遣后锁定成员。");
        CostAndTime(new Rect(x,bottom-45,w,35),e,delay);
        if((GuildHunt.Private(e.guards) || ReservedCamp(e.guards)) && Today+delay>=e.until)
            GUI.Label(new Rect(x,bottom-70,w,22),$"需再用 {Today+delay-e.until+1} 张卷才能赶上期限",partySkin.strong);
        if(partySkin.Button(new Rect(x,bottom,78,41),"取消")) ClearResponseSelection(e);
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && reason==null;
        if(partySkin.Button(new Rect(x+85,bottom,w-85,41),reason??(priority?"确认抢先出发":"确认出发"),true))
            Respond(board,e,priority);
        GUI.enabled=enabled;
    }

    private void DrawGarrisonLog(Rect r,CityAgenda board)
    {
        if(partySkin.Button(new Rect(r.xMax-174,r.y+66,150,36),"返回领地事件"))
        {
            ClearResponseSelection();
            return;
        }
        var visible=districtEvents.cities.SelectMany(c=>c.orders)
            .Where(o=>o.goal.targetCity==board.city).Concat(board.orders).Distinct().ToList();
        var faction=LocationFaction(board.city);
        var guard=CityGuard(board.city);
        CityStat(new Rect(r.x+24,r.y+66,405,35),Seal.City,faction.displayName+"  ·  "+DiplomaticStatus(faction),"驻军所属势力");
        CityStat(new Rect(r.x+438,r.y+66,204,35),Seal.Troops,$"{guard?.FormationCount??0} 编队","本城驻军");
        CityStat(new Rect(r.x+646,r.y+66,242,35),Seal.Power,board.orders.Sum(o=>o.Power).ToString("N0"),"已部署战力");
        IncidentNote(new Rect(r.x+24,r.y+105,r.width-50,29),Seal.Defend,"驻军在执行回合结束时行动，来袭当回合全员守城。协作成员锁定至行动结束。");
        var area=new Rect(r.x+20,r.y+142,r.width-40,r.height-163);
        float w=area.width-21,y=0;
        planScroll=GUI.BeginScrollView(area,planScroll,new Rect(0,0,w,visible.Count*112+board.history.Count*35+100));
        foreach(var p in visible)
        {
            var e=p.goal;
            partySkin.Panel(new Rect(0,y,w,104));
            var icon=EventPicture(e);
            if(icon) GUI.DrawTexture(new Rect(10,y+8,90,90),icon,ScaleMode.ScaleToFit);
            TaskMark(new Rect(75,y+5,28,28),e);
            bool defense=Incoming(p);
            CityStat(new Rect(114,y+6,w-811,32),IncidentSign(e),defense?"来袭 · "+FactionRegistry.Find(p.lord).displayName:e.name,e.Action);
            CityStat(new Rect(w-694,y+6,142,32),Seal.Attack,p.Power.ToString("N0"),defense?"来袭战力":"派出战力");
            if(!defense && e.Combat) CityStat(new Rect(w-548,y+6,148,32),Seal.Defend,DistrictPower(e).ToString("N0"),"敌方战力");
            else if(e.Node!=null) CityStat(new Rect(w-548,y+6,148,32),Seal.Reserve,e.Node.RichnessLabel,"资源丰度");
            IncidentParty(new Rect(114,y+41,w-530,56),defense?"敌军":"驻军",p.heroes,p.units);
            CityStat(new Rect(w-390,y+2,366,29),Seal.Time,p.Timing(Today),"准备时间");
            PreparationBar(new Rect(w-390,y+81,366,9),p);
            AidMenu(new Rect(w-390,y+33,defense?366:232,38),p);
            if(!defense && partySkin.Button(new Rect(w-150,y+33,135,38),"查看目标",true))
            {
                ClearResponseSelection(e);
            }
            y+=112;
        }
        if(visible.Count==0)
        {
            IncidentNote(new Rect(16,y,w,32),Seal.Defend,"驻军本回合留守。");
            y+=40;
        }
        GUI.Label(new Rect(16,y,w,36),"近期行动记录",partySkin.heading);
        y+=39;
        foreach(string line in board.history)
        {
            IncidentNote(new Rect(16,y,w-32,33),Seal.Contract,line);
            y+=35;
        }
        GUI.EndScrollView();
    }
}
