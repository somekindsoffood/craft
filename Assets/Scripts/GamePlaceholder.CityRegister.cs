using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private int registerTab;
    private object registerSelection;
    private readonly List<object> registerBuilt = new(), registerPlans = new();

    private void ResetRegister(int tab = 0)
    {
        registerTab = tab;
        registerSelection = null;
        hallScroll[0] = hallScroll[1] = Vector2.zero;
        buildNotice = null;
    }

    private static string RankRequirement(RecruitmentBuildingSystem system, int rank)
    {
        int required = RecruitmentBuildingSystem.RequiredPreviousRank;
        int count = Mathf.Min(system.BuiltAtRank(rank - 1), required);
        return $"本城已建成 {rank - 1} 阶招募建筑   {count} / {required}";
    }

    private void RegisterPrerequisites(float w, float y, int rank, RecruitmentBuildingSystem system)
    {
        GUI.Label(new Rect(w/2-219,y,280,38),RankRequirement(system,rank),partySkin.strong);
        float x = w/2+72;
        foreach (var previous in RecruitmentBuildingRegistry.Definitions)
        {
            if (previous.race != system.CityRace || previous.rank != rank-1) continue;
            Rect icon = new(x,y,39,39);
            bool built = system.IsBuilt(previous.id);
            bool hover = icon.Contains(Event.current.mousePosition);
            var color = GUI.color;
            if (!built && !hover) GUI.color *= new Color(1,1,1,0.4f);
            RegisterArt(icon,previous);
            GUI.color = color;
            if (previous == system.Construction)
                HallGlyph(new Rect(icon.xMax-16,icon.yMax-16,19,19),Seal.Time);
            var list = built ? registerBuilt : registerPlans;
            int index = list.IndexOf(previous);
            if (hover) craftTip = previous.buildingName + (built ? "  ·  已建成" :
                previous == system.Construction ? "  ·  施工中" : "  ·  未建造") + (index >= 0 ? "\n点击查看建筑" : "");
            if (index >= 0 && GUI.Button(icon,GUIContent.none,GUIStyle.none))
            {
                registerSelection = previous;
                int column = built ? 0 : 1;
                hallScroll[column].y = index*RegisterRowHeight;
                buildNotice = null;
            }
            x += 51;
        }
    }

    private const float RegisterRowHeight = 85;

    private void RegisterColumn(List<object> entries,int column,float height,RecruitmentBuildingSystem system)
    {
        const float step=RegisterRowHeight;
        float w=HallList(column,height,column==0?"已建造建筑":"可建造建筑",entries.Count,step,
            column==0?"尚无已建建筑":"暂无新建筑");
        for(int i=0;i<entries.Count;i++)
        {
            float y=i*step;
            if(y+step<hallScroll[column].y || y>hallScroll[column].y+height) continue;
            var row=new Rect(0,y,w,step-5);
            object item=entries[i];
            bool selected=item==registerSelection;
            bool hover=GUI.enabled && row.Contains(Event.current.mousePosition);
            partySkin.ChoiceFrame(row,selected,hover);
            RegisterArt(new Rect(4,y+5,69,69),item);
            string name,note;
            if(item is RecruitmentBuildingDefinition d)
            {
                name=d.buildingName;
                note=system.Construction==d?"施工中":$"{d.rank}阶 · {d.unitDisplayName}";
            }
            else if(item is CityBuilding b)
            {
                name=b.Name;
                note=$"等级 {b.level}    ({b.x}, {b.y})";
            }
            else
            {
                var plan=(CityBuildingPlan)item;
                name=plan.names[0];
                note=cityInterfaceLocation.project?.kind==plan.kind?"领主工程":plan.TerrainText(DistrictMode);
            }
            GUI.Label(new Rect(74,y+4,w-77,37),name,selected?partySkin.onJade:partySkin.strong);
            GUI.Label(new Rect(74,y+41,w-77,30),note,selected?partySkin.bright:partySkin.caption);
            if (item is RecruitmentBuildingDefinition building && building==system.Construction)
                HallGlyph(new Rect(48,y+47,29,29),Seal.Time);
            if(hover) craftTip=name+"\n"+note;
            if(GUI.Button(row,GUIContent.none,GUIStyle.none))
            {
                registerSelection=item;
                buildNotice=null;
            }
        }
        GUI.EndScrollView();
    }

    private void DrawCityRegister(Rect rect)
    {
        var city=cityInterfaceLocation;
        var system=GetOrCreateCityBuildingSystem(city);
        RoomPainting(rect,Room.City);
        GUI.BeginGroup(rect);
        float w=rect.width;
        var lord=LocationFaction(city);
        if(lord!=null) DrawFactionBanner(new Rect(20,11,55,72),lord);
        GUI.Label(new Rect(84,14,216,34),city.name,partySkin.heading);
        GUI.Label(new Rect(84,47,216,27),lord?.displayName,partySkin.body);
        CityStat(new Rect(302,26,104,40),Seal.City,"Lv."+GetCityLevel(city),"城市等级");
        CityStat(new Rect(411,26,135,40),Seal.Crown,city.prosperity.ToString("N0"),"繁荣度");
        CityStat(new Rect(554,26,125,40),Seal.Army,city.militaryTradition.ToString(),"军事传统");
        CityStat(new Rect(683,26,122,40),Seal.Troops,GetCityGarrisonTotal(city).ToString("N0"),"本城驻军");
        for(int i=0;i<3;i++)
        {
            var tab=new Rect(w-496+i*160,18,154,55);
            if(CityIconButton(tab,i==0?Seal.Training:i==1?Seal.City:Seal.Crown,
                i==0?"招募建筑":i==1?DistrictMode?"地区建筑":"城外建筑":"建筑奇观",registerTab==i) && registerTab!=i)
                ResetRegister(i);
        }
        PartySkin.Fill(new Rect(16,91,w-32,2),PartySkin.Rule);
        var body=new Rect(15,97,w-30,rect.height-115);
        GUI.BeginGroup(body);
        registerPlans.Clear();
        registerBuilt.Clear();
        if(registerTab==0)
        {
            foreach(var d in RecruitmentBuildingRegistry.FindByRace(city.race).OrderBy(x=>x.rank).ThenBy(x=>x.buildingName,System.StringComparer.Ordinal))
            {
                if(system.IsBuilt(d.id)) registerBuilt.Add(d);
                else if(system.Construction==d) registerPlans.Insert(0,d);
                else if(system.CanBuild(d)) registerPlans.Add(d);
            }
        }
        else
        {
            bool wonders=registerTab==2;
            foreach(var b in city.buildings)
                if(b.Plan.Wonder==wonders) registerBuilt.Add(b);
            foreach(var p in CityBuildingPlan.All)
            {
                if(!p.Available(DistrictMode) || p.Wonder!=wonders) continue;
                if(city.project?.kind==p.kind && city.project.level==1) registerPlans.Insert(0,p);
                else if(CityBuilding.Restriction(world,city,p)==null) registerPlans.Add(p);
            }
        }
        if(!registerBuilt.Contains(registerSelection) && !registerPlans.Contains(registerSelection))
            registerSelection=registerPlans.FirstOrDefault() ?? registerBuilt.FirstOrDefault();
        RegisterColumn(registerBuilt,0,body.height,system);
        RegisterColumn(registerPlans,1,body.height,system);
        float pane=HallSheet(body.width,body.height).width;
        if(registerSelection is RecruitmentBuildingDefinition recruitment)
            RegisterRecruitment(pane,body.height,recruitment,system);
        else if(registerSelection!=null)
            RegisterDistrict(pane,body.height,city);
        else if(registerTab==2)
        {
            var wonders=CityBuildingPlan.All.Where(p=>p.Wonder && p.Available(DistrictMode)).ToList();
            GUI.Label(new Rect(12,47,pane-24,42),"本城暂无可建奇观",partySkin.strong);
            for(int i=0;i<wonders.Count;i++)
            {
                var plan=wonders[i];
                float y=114+90*i;
                RegisterArt(new Rect(56,y,78,78),plan);
                GUI.Label(new Rect(158,y,pane-182,33),plan.names[0],partySkin.section);
                GUI.Label(new Rect(158,y+35,pane-182,31),CityBuilding.Restriction(world,city,plan),partySkin.body);
            }
        }
        else GUI.Label(new Rect(16,body.height/2-28,pane-32,56),"此类建筑暂无可用工程。",partySkin.strong);
        GUI.EndGroup();
        GUI.EndGroup();
        GUI.EndGroup();
    }

    private void RegisterHeading(float w,string name,string detail)
    {
        var titleWidth = partySkin.heading.CalcSize(new GUIContent(name)).x + 8;
        GUI.Label(new Rect((w-titleWidth)/2,15,titleWidth,34),name,partySkin.heading);
        GUI.Label(new Rect(14,52,w-28,26),detail,partySkin.caption);
        PartySkin.Fill(new Rect(28,258,w-56,1),PartySkin.Rule);
    }

    private void RegisterRecruitment(float w,float h,RecruitmentBuildingDefinition d,RecruitmentBuildingSystem system)
    {
        bool built=system.IsBuilt(d.id), working=system.Construction==d;
        var unit=UnitRegistry.CreateInstance(d.unitId);
        RegisterHeading(w,d.buildingName,$"{d.rank} 阶   ·   招募 {d.unitDisplayName}");
        RegisterArt(new Rect(w/2-226,77,176,171),d);
        HallGlyph(new Rect(w/2-23,144,46,46),Seal.Route);
        GUI.DrawTexture(new Rect(w/2+50,76,174,174),GetUnitPortrait(unit),ScaleMode.ScaleToFit);
        var standing=LocationFaction(cityInterfaceLocation)?.PlayerStanding ?? Standing.Stranger;
        int reduction=ConstructionReduction;
        float days=CityProject.AdjustedDays(CityProject.DaysForRank(d.rank),reduction);
        float left=w/2-232;
        HallStamp(left,278,Seal.Rank,d.rank.ToString(),"兵种位阶");
        HallStamp(left+123,278,Seal.Gold,unit.RecruitmentCost.ToString("N0"),"招募单价");
        HallStamp(left+246,278,Seal.Troops,unit.maxFormationCount.ToString(),"满编人数");
        HallStamp(left+369,278,Seal.Power,unit.CombatPower.ToString("N0"),"单体战力");
        var action=new Rect(w/2-129,h-86,258,48);
        if(built)
        {
            var quota=system.PlayerQuota(unit,standing,RecruitmentTradition,BuildingDay,RegularArmyBonus,BarracksBonus);
            CityStat(new Rect(w/2-201,405,205,41),Seal.Recruit,$"{quota.remaining}/{quota.limit} 人","可招兵源");
            CityStat(new Rect(w/2+17,405,193,41),Seal.Daily,$"+{quota.limit/7} 人","每日补员");
            if(CityIconButton(action,Seal.Training,"前往训练场",true))
            {
                VisitTownBuilding(3);
                selectedRecruitmentBuildingIndex=registerBuilt.IndexOf(d);
            }
            return;
        }
        CityStat(new Rect(39,385,w/2-39,38),Seal.Training,$"{d.buildSkillName}  Lv.{d.buildSkillLevel}","所需建造技能");
        CityStat(new Rect(w/2+28,385,w/2-62,38),Seal.Time,working?$"剩余 {Mathf.Max(0,system.FinishDay-WorldDays):0.##} 天":$"工期 {days:0.##} 天","施工时间");
        if(working)
        {
            PartySkin.Meter(new Rect(50,477,w-100,13),system.Duration-(system.FinishDay-WorldDays),system.Duration,PartySkin.Teal);
            GUI.Label(new Rect(20,509,w-40,36),"施工中，完工后可在训练场招募。",partySkin.strong);
        }
        else
        {
            float pitch=Mathf.Min(129,(w-64)/Mathf.Max(1,d.materials.Count));
            int i=0;
            foreach(var m in d.materials)
            {
                int held=TeamBag.GetConsumableQuantity(m.materialId);
                HallStamp(w/2 - d.materials.Count*pitch/2 + i++*pitch + (pitch-92)/2,451,Seal.Reserve,
                    $"{held}/{m.amount}",m.displayName,$"{m.displayName}  ·  库存 {held} / 需求 {m.amount}",m.materialId);
            }
            if(d.rank>1) RegisterPrerequisites(w,action.y-46,d.rank,system);
            bool enough=system.CanBuild(d,TeamBag,selectedCraftsman);
            string reason=!system.RankUnlocked(d.rank)?$"需先建成 {RecruitmentBuildingSystem.RequiredPreviousRank} 座 {d.rank-1} 阶建筑":
                system.Construction!=null?"已有城内工程":selectedCraftsman?.CanWork!=true?"工匠无法工作":
                selectedCraftsman.GetSkillLevel(RecruitmentBuildingSystem.BuildSkillId(d.buildSkillLevel),SkillType.Production)<=0?
                "建造技能不足":"建材不足";
            if(RosterButton(action,RosterIcon.Build,enough?"开始建造":reason,enough,true))
                StartRecruitmentBuilding(system,d,reduction);
        }
        if(!string.IsNullOrEmpty(buildNotice)) GUI.Label(new Rect(16,h-37,w-32,30),buildNotice,partySkin.caption);
    }

    private void StartRecruitmentBuilding(RecruitmentBuildingSystem system,RecruitmentBuildingDefinition definition,int reduction)
    {
        if(!system.Build(definition.id,TeamBag,selectedCraftsman,WorldDays,reduction))
        {
            buildNotice=system.RankUnlocked(definition.rank)?"建造失败，请检查技能、工期及建材。":
                RankRequirement(system,definition.rank);
            return;
        }
        buildNotice=$"{definition.buildingName} 已开工，工期 {system.Duration:0.##} 天。";
        GrantProductionExperience(selectedCraftsman,Mathf.Max(1,definition.rank)*20);
    }

    private void RegisterDistrict(float w,float h,WorldLocation city)
    {
        var built=registerSelection as CityBuilding;
        var plan=built?.Plan ?? (CityBuildingPlan)registerSelection;
        int level=built?.level ?? 1;
        RegisterHeading(w,built?.Name ?? plan.names[0],built!=null?BuildingStatus(built):string.Join("  →  ",plan.names));
        RegisterArt(new Rect(w/2-91,73,182,181),registerSelection);
        HallStamp(w/2-232,280,Seal.Rank,level.ToString(),"建筑等级");
        HallStamp(w/2-109,280,Seal.Crown,plan.Prosperity(level).ToString(),"繁荣加成");
        HallStamp(w/2+14,280,Seal.Gold,plan.Price(level).ToString("N0"),"建设费用");
        HallStamp(w/2+137,280,Seal.City,plan.Unlock(level).ToString(),"所需繁荣度");
        IncidentNote(new Rect(39,377,w-78,66),plan.Wonder?Seal.Crown:Seal.City,BuildingService(plan,level));
        IncidentNote(new Rect(39,450,w-78,38),Seal.Route,plan.TerrainText(DistrictMode)+
            (built!=null?$"   ·   地块 ({built.x}, {built.y})":DistrictMode?$"   ·   空地 {VacantPlots(city,plan)} 格":""));
        var project=city.project;
        var action=new Rect(w/2-127,h-85,254,48);
        if(project?.kind==plan.kind && (built==null || built.Tile==project.Tile))
        {
            IncidentNote(new Rect(39,503,w-78,49),Seal.Time,project.Title+"   ·   "+project.Status(WorldDays));
            if(!project.Building && (project.accepted || project.deadline>=BuildingDay) &&
                CityIconButton(action,Seal.Commission,"查看领主委托",true))
            {
                VisitTownBuilding(2);
                ResetHallPage(2);
                selectedMission=missionManager.GetAccepted(city).Find(m=>m.project==project) ??
                    missionManager.GetAvailable(city).Find(m=>m.project==project);
            }
        }
        else if(DistrictMode && built!=null && plan.Wonder)
        {
            if(CityIconButton(action,Seal.Crown,"查看奇观",true))
            {
                visitingBuilding=built;
                serviceNotice=null;
                serviceScroll=Vector2.zero;
            }
        }
        else if(DistrictMode && built?.kind==CityBuildingKind.SiteMercenaryCamp)
        {
            var offer=MercenaryOffer(built);
            if(offer!=null)
            {
                int cost=offer.RecruitmentCost*offer.formationCount;
                CityStat(new Rect(41,510,w-82,42),Seal.Recruit,$"{offer.displayName} ×{offer.formationCount}","佣兵");
                if(PactButton(action,$"招募  ·  {cost:N0} 金币",gold>=cost)) buildNotice=HireMercenaries(built);
            }
            else GUI.Label(action,"本回合已招募",partySkin.strong);
        }
        else if(DistrictMode && built==null && plan.Estate)
        {
            if(CityIconButton(action,Seal.Route,"前往领地选址",true)) VisitTownBuilding(EstatePage);
        }
        else if(built==null)
            IncidentNote(new Rect(39,512,w-78,44),Seal.Allegiance,"由领主选址，可通过领主委托协助建设。");
        if(!string.IsNullOrEmpty(buildNotice)) GUI.Label(new Rect(16,h-37,w-32,30),buildNotice,partySkin.caption);
    }
}
