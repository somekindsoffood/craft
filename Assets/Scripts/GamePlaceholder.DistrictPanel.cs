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

    private void EventHeader(Rect r)
    {
        float y=r.y+20;
        GUI.Label(new Rect(r.x+154,y-4,300,30),$"{cityInterfaceLocation.name}   /   第 {Today} 回合",partySkin.section);
        if(r.width>=1030)
            GUI.Label(new Rect(r.xMax-671,y-4,176,30),$"地下城发现率 {DungeonOdds(cityInterfaceLocation)}%",partySkin.section);
        PointOrb(r.xMax-486,y,MartialRed);
        GUI.Label(new Rect(r.xMax-454,y-4,128,30),$"军事点  {districtEvents.military}",partySkin.section);
        PointOrb(r.xMax-340,y,CraftBlue);
        GUI.Label(new Rect(r.xMax-308,y-4,126,30),$"工匠点  {districtEvents.artisan}",partySkin.section);
        DrawResource(new Rect(r.xMax-202,y-6,34,34),ItemRegistry.EventPriorityScroll);
        GUI.Label(new Rect(r.xMax-160,y-4,154,30),$"事件加速卷 ×{inventory.GetConsumableQuantity(ItemRegistry.EventPriorityScroll)}",partySkin.section);
    }

    private Texture2D EventPicture(DistrictIncident e)
    {
        if(e.kind==D.Resource) return LocationLayer(WorldLocationType.Gathering,(int)e.Node.Definition.resourceType)??gatheringTexture;
        if(e.kind==D.Dungeon) return SiteArtwork(SiteKind.Dungeon);
        if(e.kind==D.War) return CityLayer(e.targetCity.race);
        if(e.kind==D.Camp) return LocationLayer(WorldLocationType.Camp,(int)e.guards.camp.definition.race)??SiteArtwork(SiteKind.MercenaryCamp);
        return e.guards?.Members.Count>0?GetUnitPortrait(e.guards.Members[0]):null;
    }

    private string MarkerText(CityAgenda board,DistrictIncident e)
    {
        if(e.encounter!=null) return "交战中";
        var job=e.dispatch??board.Plan(e);
        if(job!=null) return (e.dispatch!=null?"我方":"驻军")+(job.Left(Today)>0?$" · {job.Left(Today)} 回合":" · 就绪");
        if(e.Attack) return (e.owner==Claim.Player?"我的":"城市")+" · 遇袭";
        if(e.Pending!=LocationEventKind.None) return "处理发现";
        if(e.owner!=Claim.Free) return (e.owner==Claim.City?"城市":"我的")+" · "+MiningTurns(e)+" 回合";
        if(e.kind==D.Dungeon) return $"{e.floors} 层 · 地下城";
        if(e.Node!=null) return (e.guarded?"守卫 · ":"")+e.Node.RichnessLabel;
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

    private static void OrderArrow(Vector2 start,Vector2 end,bool active)
    {
        if(Event.current.type!=EventType.Repaint) return;
        var original=GUI.matrix;
        var d=end-start;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg,start);
        Color c=active?new Color32(255,225,125,255):new Color32(240,220,168,225);
        float t=active?3:1.6f;
        PartySkin.Fill(new Rect(start.x,start.y-t/2,d.magnitude-5,t),c);
        for(int j=0;j<11;j++) PartySkin.Fill(new Rect(start.x+d.magnitude-j-1,start.y-1-j*.46f,1.5f,2+j*.92f),c);
        GUI.matrix=original;
    }

    private void DrawDistrictAdventure(Rect rect)
    {
        var board=districtEvents.At(cityInterfaceLocation);
        if(board==null) return;
        EventHeader(rect);
        var map=new Rect(rect.x+16,rect.y+67,rect.width-394,rect.height-84);
        var detail=new Rect(map.xMax+12,map.y,350,map.height);
        if(!board.entries.Contains(selectedIncident) || selectedIncident?.done==true)
        {
            var msg=responseNotice;
            ClearResponseSelection(board.entries.FirstOrDefault(e=>!e.done && e.dispatch?.Left(Today)==0) ??
                board.entries.FirstOrDefault(e=>!e.done && e.Attack) ??
                board.entries.FirstOrDefault(e=>!e.done && board.Plan(e)==null));
            responseNotice=msg;
        }
        PartySkin.Fill(map,new Color32(25,49,48,255),9);
        float w=map.width/10.36f,h=(map.height-81)/10.5f;
        Vector2 Center(int x,int y)=>new(map.x+(x+.68f)*w,map.y+42+(y+.5f+(x%2)*.5f)*h);
        EnsureDistrictHex();
        if(Event.current.type==EventType.Repaint)
        {
            var old=GUI.color;
            for(int x=0;x<10;x++)
            for(int y=0;y<10;y++)
            {
                var mid=Center(x,y);
                GUI.color=Color.Lerp(x<5?new Color32(40,73,68,255):new Color32(73,99,78,255),
                    new Color32(30,54,47,255),((x*73+y*17+x*y)%9)*.05f);
                GUI.DrawTexture(new Rect(mid.x-w*.66f,mid.y-h*.493f,w*1.32f,h*.986f),districtHex);
            }
            for(int y=1;y<10;y++)
            for(int x=0;x<10;x++)
            {
                int variant=(x*11+y*7+x*y+board.city.tile.x)%13;
                if (variant>5) continue;
                var terrain=variant switch
                {
                    0=>TerrainType.Mountains, 1=>TerrainType.Hills, 2 or 3=>TerrainType.Forest, _=>TerrainType.Plains
                };
                var art=ProceduralWorldGenerator.GetTerrainTileTextures(world,terrain);
                if(art==null || art.Length==0) continue;
                var mid=Center(x,y);
                GUI.color=new Color(.86f,.94f,.79f,.55f);
                GUI.DrawTexture(new Rect(mid.x-w*.65f,mid.y-h*1.25f,w*1.3f,h*1.8f),art[(x+y)%art.Length],ScaleMode.ScaleToFit);
            }
            GUI.color=old;
            GUI.DrawTexture(new Rect(map.x+26,map.yMax-147,115,119),CityLayer(board.city.race),ScaleMode.ScaleToFit);
        }
        var threats=Threats(board.city).ToArray();
        var incoming=threats.FirstOrDefault();
        if(incoming==null)
            GUI.Label(new Rect(map.x+152,map.yMax-104,210,42),board.city.name+" · 驻军",partySkin.onJade);
        else
        {
            var alarm=new Rect(map.x+139,map.yMax-122,map.width*.46f-139,76);
            PartySkin.Fill(alarm,MartialRed,7);
            string state=incoming.Left(Today)==0?"本回合全员守城":incoming.Timing(Today);
            GUI.Label(new Rect(alarm.x,alarm.y+3,alarm.width,27),$"敌军来袭 ×{threats.Length}   ·   查看防守",partySkin.onJade);
            GUI.Label(new Rect(alarm.x,alarm.y+30,alarm.width,25),state,partySkin.bright);
            PreparationBar(new Rect(alarm.x+12,alarm.yMax-15,alarm.width-24,8),incoming);
            if(GUI.Button(alarm,GUIContent.none,GUIStyle.none)) {aidChoice=null;activeBuildingIndex=BattlePage;}
        }
        GUI.Label(new Rect(map.x,map.y+6,map.width/2,30),$"驻军部署    /    {board.orders.Count} 项计划",partySkin.onJade);
        GUI.Label(new Rect(map.center.x,map.y+6,map.width/2,30),"本回合事件",partySkin.onJade);
        var plans=board.orders.OrderBy(p=>Center(p.goal.column,p.goal.row).y).ToList();
        int index=0;
        foreach(var p in plans)
        {
            var e=p.goal;
            bool active=selectedIncident==e;
            var box=new Rect(map.x+24,map.y+42+(index+++.5f)*(map.height-172)/plans.Count-48,map.width*.39f,96);
            var to=Center(e.column,e.row);
            OrderArrow(new Vector2(box.xMax,box.center.y),new Vector2(to.x-w*.49f,to.y),active);
            PartySkin.Fill(box,active?PartySkin.Gold:PartySkin.Cream,6);
            PartySkin.Fill(PartySkin.Inset(box,1.5f),PartySkin.Teal,5);
            var icon=p.heroes.Count>0?HeroPortrait(p.heroes[0]):GetUnitPortrait(p.units[0]);
            if(icon) GUI.DrawTexture(new Rect(box.x+5,box.y+3,72,72),icon,ScaleMode.ScaleToFit);
            GUI.Label(new Rect(box.x+75,box.y+3,box.width-78,25),$"第 {index} 队 · {e.Action}",partySkin.onJade);
            GUI.Label(new Rect(box.x+75,box.y+26,box.width-78,22),$"{p.heroes.Count} 英雄  {p.units.Count} 编队  ·  {p.Power:N0}",partySkin.bright);
            GUI.Label(new Rect(box.x+75,box.y+49,box.width-78,22),p.Timing(Today),partySkin.onJade);
            PreparationBar(new Rect(box.x+10,box.yMax-16,box.width-20,9),p);
            TaskMark(new Rect(box.xMax-19,box.y-13,29,29),e);
            if(GUI.Button(box,GUIContent.none,GUIStyle.none)) ClearResponseSelection(e);
        }
        if(plans.Count==0) GUI.Label(new Rect(map.x,map.center.y-20,map.width/2,40),incoming?.Left(Today)==0?"全员防守 · 暂停其他行动":"本回合驻军留守",partySkin.onJade);
        foreach(var e in board.entries)
        {
            if(e.done) continue;
            var mid=Center(e.column,e.row);
            float width=w*.97f;
            var box=new Rect(mid.x-width/2,mid.y-h*.49f,width,h*.98f);
            bool focus=e==selectedIncident;
            var job=e.dispatch??board.Plan(e);
            var tint=e.dispatch!=null?CraftBlue:e.Attack?MartialRed:focus?PartySkin.Gold:e.owner==Claim.City?CraftBlue:PartySkin.Teal;
            PartySkin.Fill(box,focus?PartySkin.Gold:PartySkin.Rule,6);
            PartySkin.Fill(PartySkin.Inset(box,focus?2:1),focus?new Color32(109,76,41,255):new Color32(28,48,42,255),4);
            var icon=EventPicture(e);
            if(icon)
            {
                bool wide=e.kind is D.Resource or D.Camp;
                var thumb=new Rect(box.x,box.y,box.width,h*.68f);
                GUI.BeginGroup(thumb);
                float size=h*(wide?1.41f:.71f);
                GUI.DrawTexture(new Rect((box.width-size)/2,(thumb.height-size)/2,size,size),icon,ScaleMode.ScaleToFit);
                GUI.EndGroup();
            }
            var tag=new Rect(box.x+2,box.yMax-18,box.width-4,16);
            PartySkin.Fill(tag,tint,4);
            GUI.Label(tag,MarkerText(board,e),focus&&!e.Attack&&e.dispatch==null?partySkin.caption:partySkin.level);
            if(job!=null) PreparationBar(new Rect(box.x+3,box.y+2,box.width-6,6),job);
            if(GUI.Button(box,GUIContent.none,GUIStyle.none)) ClearResponseSelection(e);
            if(box.Contains(Event.current.mousePosition)) craftTip=e.name+"   "+MarkerText(board,e)+
                (job!=null?"   "+job.Timing(Today):e.PreparationTurns>0?$"   派遣后准备 {e.PreparationTurns} 回合":"");
            TaskMark(new Rect(box.xMax-17,box.y-6,21,21),e);
        }
        GUI.Label(new Rect(map.x,map.yMax-35,map.width,30),"箭头为驻军计划    ·    蓝色为我方派遣    ·    准备完毕后点击目标执行",partySkin.bright);
        partySkin.Panel(detail);
        if(selectedIncident!=null) DrawResponseDetail(detail,board,selectedIncident);
        else GUI.Label(detail,"本回合的事件已处理完毕",partySkin.strong);
    }

    private void DrawResponseDetail(Rect r,CityAgenda board,DistrictIncident e)
    {
        float x=r.x+14,y=r.y+14,w=r.width-28;
        var p=board.Plan(e);
        OpenDistrictDungeon(e);
        var art=EventPicture(e);
        if(art) GUI.DrawTexture(new Rect(x,y,78,71),art,ScaleMode.ScaleToFit);
        GUI.Label(new Rect(x+81,y+3,w-82,28),e.name,partySkin.heading);
        string expire=e.Retained?"持续中":$"有效 {e.until-Today} 回合";
        GUI.Label(new Rect(x+81,y+35,w-82,25),$"{MarkerText(board,e)}    {expire}",partySkin.body);
        y+=79;
        if(assembling) { DrawSortie(r,board,e);return; }
        void Line(string text,float height=29)
        {
            GUI.Label(new Rect(x,y,w,height),text,partySkin.body);
            y+=height;
        }
        if(e.Node!=null)
        {
            var n=e.Node;
            Line($"{n.Definition.rank} 阶 {n.Definition.ResourceLabel}  ·  {n.RichnessLabel}  ·  储量 {n.remainingReserve}/{n.maxReserve}");
            Line($"开采还需 {MiningTurns(e)} 回合   ·   进度 {n.miningProgress:P0}");
            if(e.Attack) Line("开采遇袭，清剿成功前暂停。");
            else if(e.guarded) Line("先清剿守卫，胜利后获得开采权。");
            else if(e.owner==Claim.City) Line("本城开采，产物供应交易区和国库。");
        }
        if(e.dungeon!=null)
        {
            Line(e.dungeon.DungeonStatus+"   ·   "+e.dungeon.CurrentStage?.name);
            Line(e.dungeon.ThemeRule,48);
            Line("仅英雄参战，每回合可推进一层。");
        }
        if(e.Combat) Line($"敌方战力  {DistrictPower(e):N0}");
        if(e.guards!=null && p==null && e.dispatch==null)
        {
            var enemies=string.Join("、",e.guards.Characters.Select(c=>c.displayName)
                .Concat(e.guards.Members.Select(u=>u.displayName+" ×"+u.formationCount)));
            Line(enemies,74);
        }
        if(e.dispatch is DistrictOrder job)
        {
            Line($"我方派遣   第 {job.started} 回合出发   ·   第 {job.executeDay} 回合可执行");
            PreparationBar(new Rect(x,y+3,w,12),job);
            y+=23;
            Line(e.Combat?string.Join("、",job.heroes.Select(c=>c.displayName).Concat(job.units.Select(u=>u.displayName+" ×"+u.formationCount))):"工匠已安排开采。",57);
            int left=job.Left(Today);
            Line(left>0?$"还需 {left} 回合。每张加速卷提前 1 回合。":
                !e.Retained && e.until==Today+1?"已就绪，请在本回合执行，逾期目标消失。":"准备完毕，执行时不再扣除点数。");
            Line("撤回将解除派遣，仅当回合返还行动点，加速卷不退还。",44);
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
        if(e.kind==D.Patrol && !e.elite) Line("轻装巡逻队，适合新兵和低阶英雄练习。",43);
        if(e.Node!=null && e.owner!=Claim.City && !e.Attack && p==null)
            Line("开采期间可能发现隐藏资源、宝箱或遭遇袭击。遇袭后需要重新派队清剿。",54);
        if(p!=null)
        {
            Line($"领主计划    {e.Action}    ·    派出战力 {p.Power:N0}");
            Line(p.Timing(Today)+"   ·   回合末结算");
            PreparationBar(new Rect(x,y,w,9),p);
            y+=13;
            var members=string.Join("、",p.heroes.Select(c=>c.displayName).Concat(p.units.Select(u=>u.displayName+" ×"+u.formationCount)));
            Line(members,62);
            AidMenu(new Rect(x,y,w,36),p);
            y+=44;
            if(e.kind!=D.War && e.owner==Claim.Free && !ledger.aid.Exists(a=>a.order==p)) Line("抢占消耗 1 张卷并提前 1 回合。驻军计划撤销，派遣从本回合起算。",46);
        }
        float bottom=r.yMax-62;
        if(e.encounter!=null)
        {
            if(partySkin.Button(new Rect(x,bottom,w,42),"查看战斗",true)) OpenBattleView(e.encounter);
            return;
        }
        if(e.Pending is LocationEventKind.Seam or LocationEventKind.Cache && e.owner==Claim.Player)
        {
            Line(e.Pending==LocationEventKind.Seam?$"发现{e.resource.events.SeamName(e.Node)} · 储量 +{e.resource.events.ExtraPercent}%":"发现隐藏宝箱");
            if(partySkin.Button(new Rect(x,bottom,150,42),"收取 / 勘探",true)) DecideDeposit(board,e,true);
            if(partySkin.Button(new Rect(x+162,bottom,150,42),"放弃")) DecideDeposit(board,e,false);
            return;
        }
        if(e.dungeon?.AttemptActive==true && partySkin.Button(new Rect(x,y,w,33),"撤离地下城 · 结束此次挑战"))
        {
            e.dungeon.LeaveDungeon();
            e.done=!e.dungeon.CanProgress;
        }
        if(e.owner!=Claim.City && e.kind!=D.War)
        {
            int delay=Math.Max(0,e.PreparationTurns-(p!=null?1:0));
            GUI.Label(new Rect(x,bottom-73,w,29),delay>0?$"我方需准备 {delay} 回合   ·   第 {Today+delay} 回合可执行":"本回合可执行",partySkin.strong);
            PointOrb(x,bottom-34,e.Combat?MartialRed:CraftBlue);
            GUI.Label(new Rect(x+30,bottom-40,w-35,33),e.Combat?$"军事点 × {RedPrice(e)}":"工匠点 × 1   ·   推进一回合",partySkin.section);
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
        if(!string.IsNullOrEmpty(responseNotice) && bottom-83>y)
            GUI.Label(new Rect(x,Mathf.Max(y,bottom-136),w,Mathf.Min(56,bottom-79-y)),responseNotice.Length>55?responseNotice.Substring(0,54)+"…":responseNotice,partySkin.hint);
    }

    private void DrawSortie(Rect r,CityAgenda board,DistrictIncident e)
    {
        float x=r.x+14,w=r.width-28,top=r.y+98;
        int power=sortieHeroes.Sum(h=>h.CombatPower)+sortieUnits.Sum(u=>(int)u.EstimateFormationPower(u.formationCount));
        GUI.Label(new Rect(x,top,w,26),e.Combat?$"已选战力 {power:N0}    /    敌军 {DistrictPower(e):N0}":"由基地工匠组织开采",partySkin.strong);
        var team=playerTeams.Base;
        var heroes=team.Characters.Members.Where(c=>c.CanFight && !AssignedHero(c)).ToList();
        var units=team.Units.Members.Where(u=>!AssignedUnit(u) && ReadyUnit(u)&&e.kind!=D.Dungeon).ToList();
        if(e.Combat)
        {
            var area=new Rect(x,top+35,w,r.height-298);
            responseScroll=GUI.BeginScrollView(area,responseScroll,new Rect(0,0,w-21,(heroes.Count+units.Count)*60));
            int i=0;
            foreach(var h in heroes)
            {
                bool chosen=sortieHeroes.Contains(h);
                var row=new Rect(0,i++*60,w-22,56);
                if(partySkin.Button(row,"",chosen))
                {
                    if(chosen) sortieHeroes.Remove(h);
                    else sortieHeroes.Add(h);
                }
                GUI.DrawTexture(new Rect(4,row.y,56,56),HeroPortrait(h),ScaleMode.ScaleToFit);
                GUI.Label(new Rect(60,row.y,row.width-64,56),$"{h.displayName} · {h.profession}  {h.CombatPower}",chosen?partySkin.onJade:partySkin.center);
            }
            foreach(var u in units)
            {
                bool chosen=sortieUnits.Contains(u);
                var row=new Rect(0,i++*60,w-22,56);
                if(partySkin.Button(row,"",chosen))
                {
                    if(chosen) sortieUnits.Remove(u);
                    else sortieUnits.Add(u);
                }
                GUI.DrawTexture(new Rect(4,row.y,56,56),GetUnitPortrait(u),ScaleMode.ScaleToFit);
                GUI.Label(new Rect(60,row.y,row.width-64,56),$"{u.displayName} ×{u.formationCount}    {u.EstimateFormationPower(u.formationCount)}",chosen?partySkin.onJade:partySkin.center);
            }
            if(i==0) GUI.Label(new Rect(2,4,w-30,68),e.kind==D.Dungeon?"请先在铁匠铺完成英雄订单并招募。":"驻军暂无可用兵力，请前往铁匠铺或训练场招募。",partySkin.body);
            GUI.EndScrollView();
        }
        float bottom=r.yMax-60;
        var reason=BlockResponse(board,e,true);
        bool priority=board.Plan(e)!=null;
        int delay=Math.Max(0,e.PreparationTurns-(priority?1:0));
        GUI.Label(new Rect(x,bottom-111,w,68),(priority?"抢占消耗 1 张卷，撤销领主计划。":"确认派遣后锁定成员。")+
            (delay>0?$"准备 {delay} 回合，第 {Today+delay} 回合可执行。":"确认后立即执行。"),partySkin.body);
        PointOrb(x,bottom-38,e.Combat?MartialRed:CraftBlue);
        GUI.Label(new Rect(x+29,bottom-43,w-30,32),e.Combat?$"军事点 × {RedPrice(e)}":"工匠点 × 1",partySkin.section);
        if((GuildHunt.Private(e.guards) || ReservedCamp(e.guards)) && Today+delay>=e.until)
            GUI.Label(new Rect(x,bottom-70,w,22),$"需再用 {Today+delay-e.until+1} 张卷才能赶上期限",partySkin.strong);
        if(partySkin.Button(new Rect(x,bottom,78,41),"取消")) ClearResponseSelection(e);
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && reason==null;
        if(partySkin.Button(new Rect(x+85,bottom,w-85,41),reason??(priority?"确认抢先出发":"确认出发"),true))
            Respond(board,e,priority);
        GUI.enabled=enabled;
    }

    private void DrawFactionActions(Rect r)
    {
        var board=districtEvents.At(cityInterfaceLocation);
        if(board==null) return;
        EventHeader(r);
        if(aidChoice!=null) {DrawAidPage(r);return;}
        var visible=districtEvents.cities.SelectMany(c=>c.orders)
            .Where(o=>o.goal.targetCity==board.city).Concat(board.orders).ToList();
        var faction=LocationFaction(board.city);
        var guard=CityGuard(board.city);
        GUI.Label(new Rect(r.x+24,r.y+66,r.width-50,35),
            $"{faction.displayName}    ·    {DiplomaticStatus(faction)}    ·    驻军 {guard?.FormationCount??0} 编队    ·    已部署战力 {board.orders.Sum(o=>o.Power):N0}",partySkin.heading);
        GUI.Label(new Rect(r.x+24,r.y+105,r.width-50,28),"驻军在执行回合结束时行动，来袭当回合全员守城。协作成员锁定至行动结束。",partySkin.body);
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
            string label=defense?"来袭 · "+FactionRegistry.Find(p.lord).displayName+"  敌军 "+p.Power.ToString("N0"):
                $"{e.name}   ·   派出 {p.Power:N0}   /   敌方 {DistrictPower(e):N0}";
            GUI.Label(new Rect(114,y+10,w-524,34),label,partySkin.heading);
            GUI.Label(new Rect(114,y+43,w-530,54),string.Join("、",p.heroes.Select(h=>h.displayName)
                .Concat(p.units.Select(u=>u.displayName+" ×"+u.formationCount))),partySkin.body);
            GUI.Label(new Rect(w-390,y+4,366,27),p.Timing(Today),partySkin.strong);
            PreparationBar(new Rect(w-390,y+81,366,9),p);
            AidMenu(new Rect(w-390,y+33,defense?366:232,38),p);
            if(!defense && partySkin.Button(new Rect(w-150,y+33,135,38),"查看目标",true))
            {
                ClearResponseSelection(e);
                activeBuildingIndex=AdventurePage;
            }
            y+=112;
        }
        if(visible.Count==0)
        {
            GUI.Label(new Rect(16,y,w,32),"驻军本回合留守。",partySkin.body);
            y+=40;
        }
        GUI.Label(new Rect(16,y,w,36),"近期行动记录",partySkin.heading);
        y+=39;
        foreach(string line in board.history)
        {
            GUI.Label(new Rect(16,y,w-32,33),line,partySkin.body);
            y+=35;
        }
        GUI.EndScrollView();
    }
}
