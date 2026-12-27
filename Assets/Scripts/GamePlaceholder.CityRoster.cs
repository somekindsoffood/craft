using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private int rosterRaceMask, rosterRankMask, rosterFilter;
    private bool rosterProfile;
    private Vector2 rosterScroll;
    private bool rosterSplit;
    private int rosterQuantity;
    private static readonly string[] rosterRaces = { "人族", "精灵", "矮人" };
    private readonly List<TeamMember> rosterMembers = new();

    private void SelectRosterMember(TeamMember card)
    {
        upperSelection.Reset(card);
        InspectCard(false);
        rosterSplit = false;
        teamNotice = null;
    }

    private void SelectRosterTeam(PlayerTeam team)
    {
        upperTeam = team;
        rosterRaceMask = rosterRankMask = rosterFilter = 0;
        rosterProfile = false;
        rosterScroll = Vector2.zero;
        SelectRosterMember(default);
    }

    private bool BackFromRoster()
    {
        if (rosterFilter != 0) rosterFilter = 0;
        else if (choosingArmament) choosingArmament = false;
        else if (equipmentSlotIndex >= 0) CloseEquipmentPicker();
        else if (rosterSplit) rosterSplit = false;
        else return false;
        return true;
    }

    private static int RosterRank(TeamMember card) => Mathf.Max(1,card.Unit?.rank ?? card.Character.rank);
    private bool RosterBusy(TeamMember card) => DistrictMode &&
        (card.Unit != null ? AssignedUnit(card.Unit) : AssignedHero(card.Character));

    private void RosterList(Rect r)
    {
        RoomPanel(r);
        GUI.BeginGroup(r);
        float w = r.width;
        string name = upperTeam.IsBase ? "基地驻军" : upperTeam.Name;
        CityStat(new Rect(17,10,w-102,39),Seal.Team,$"{name}  ·  {upperTeam.CombatCount}","当前队伍");
        if (playerTeams.Teams.Count > 1 && partySkin.Button(new Rect(w-89,12,76,34),"切换"))
            SelectRosterTeam(playerTeams.Teams[(upperTeam.Number+1)%playerTeams.Teams.Count]);
        RosterFilters(new Rect(10,55,w-20,44));
        PartySkin.Fill(new Rect(12,107,w-24,1),PartySkin.Rule);
        rosterMembers.Clear();
        void Include(TeamMember card)
        {
            int race = (int)(card.Unit?.race ?? card.Character.race);
            if (rosterRaceMask != 0 && (rosterRaceMask & (1 << race)) == 0) return;
            if (rosterRankMask != 0 && (rosterRankMask & (1 << (RosterRank(card) - 1))) == 0) return;
            rosterMembers.Add(card);
        }
        foreach(var hero in upperTeam.Characters.Members)
            if(hero.Role==CharacterRole.Hero) Include(new TeamMember(hero));
        foreach(var u in upperTeam.Units.Members) Include(new TeamMember(u));
        int count = rosterMembers.Count;
        if (!rosterMembers.Contains(InspectedMember) && (count>0 || InspectedMember.Present))
            SelectRosterMember(count>0 ? rosterMembers[0] : default);
        if (count==0) GUI.Label(new Rect(10,173,w-20,46),upperTeam.CombatCount>0?"暂无符合筛选条件的单位":"队伍尚无成员",partySkin.caption);
        const int step = 94;
        var list = new Rect(10,115,w-20,r.height-127);
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && rosterFilter == 0;
        float width = list.width - (count*step>list.height ? 21 : 0);
        rosterScroll = GUI.BeginScrollView(list,rosterScroll,new Rect(0,0,width,count*step));
        for(int i=0;i<count;i++)
        {
            if((i+1)*step<rosterScroll.y || i*step>rosterScroll.y+list.height) continue;
            if ((i+1)*step<rosterScroll.y || i*step>rosterScroll.y+list.height) continue;
            var card = rosterMembers[i];
            var unit = card.Unit;
            bool selected=card.Equals(InspectedMember);
            var row=new Rect(0,i*step,width,step-6);
            partySkin.ChoiceFrame(row,selected,row.Contains(Event.current.mousePosition));
            GUI.DrawTexture(new Rect(3,row.y+2,84,84),MemberPortrait(card),ScaleMode.ScaleToFit);
            GUI.Label(new Rect(88,row.y+6,width-128,32),card.Name,selected?partySkin.onJade:partySkin.strong);
            var race=new Rect(width-38,row.y+7,31,31);
            RosterGlyph(race,RosterIcon.Human+(int)(unit?.race ?? card.Character.race));
            if(race.Contains(Event.current.mousePosition)) craftTip=unit?.RaceLabel ?? card.Character.RaceLabel;
            void Badge(int dx,int widthCell,Seal sign,string value,string label)
            {
                var cell=new Rect(dx,row.y+45,widthCell,31);
                HallGlyph(new Rect(dx,cell.y,28,28),sign);
                GUI.Label(new Rect(dx+29,cell.y,widthCell-29,30),value,selected?partySkin.bright:partySkin.caption);
                if(GUI.enabled && cell.Contains(Event.current.mousePosition)) craftTip=label+"  ·  "+value;
            }
            Badge(91,94,Seal.Power,RosterPower(card).ToString("N0"),"战力估算");
            Badge(186,53,Seal.Rank,RosterRank(card).ToString(),"位阶");
            if(unit!=null) Badge(242,68,Seal.Troops,unit.formationCount.ToString(),"可战人数");
            else Badge(242,68,Seal.Experience,card.Character.level.ToString(),"英雄等级");
            if(RosterBusy(card) || unit?.OnLoan==true)
            {
                var badge=new Rect(4,row.y+3,29,29);
                HallGlyph(badge,RosterBusy(card)?Seal.Route:Seal.Requisition);
                if(badge.Contains(Event.current.mousePosition)) craftTip=RosterBusy(card)?"派遣中":"征用";
            }
            if(GUI.Button(row,GUIContent.none,GUIStyle.none))
                SelectRosterMember(card);
        }
        GUI.EndScrollView();
        GUI.enabled = enabled;
        if (rosterFilter != 0) RosterFilterMenu(new Rect(9,102,w-18,rosterFilter == 1 ? 125 : 186));
        GUI.EndGroup();
    }

    private void RosterActions(Rect r, TeamMember card)
    {
        var troop = card.Unit;
        bool home = playerTeams.AtBase(upperTeam);
        bool busy = RosterBusy(card) || upperTeam.encounter!=null;
        var blocked = busy ? "派遣或战斗中的成员暂时无法调整。" : !home ? "回到基地后可调整编队。" :
            troop?.OnLoan==true ? "征用部队需要整队归还。" : null;
        if (troop==null || blocked!=null || troop.formationCount<2) rosterSplit=false;
        if (rosterSplit)
        {
            rosterQuantity=QuantityBar(new Rect(r.x,r.y,r.width-290,39),rosterQuantity,troop.formationCount-1,"人");
            if (partySkin.Button(new Rect(r.xMax-276,r.y,100,39),"取消")) rosterSplit=false;
            if (RosterButton(new Rect(r.xMax-163,r.y,163,39),RosterIcon.Split,"确认拆分",true,true))
            {
                if(playerTeams.SplitFormation(upperTeam,troop,rosterQuantity,out var added,out var result))
                {
                    SelectRosterMember(new TeamMember(added));
                    rosterScroll.y = Mathf.Max(0,rosterMembers.Count-3)*94;
                }
                teamNotice = result;
            }
            return;
        }
        bool formation = troop!=null && blocked==null;
        if (troop!=null)
        {
            if (RosterButton(new Rect(r.x,r.y,138,40),RosterIcon.Split,"拆分",formation && troop.formationCount>1))
            {
                rosterQuantity=troop.formationCount/2;
                rosterSplit=true;
                teamNotice=null;
            }
            if (RosterButton(new Rect(r.x+148,r.y,165,40),RosterIcon.Merge,"合并同兵种",formation))
                playerTeams.MergeFormations(upperTeam,troop,upperSelection.Cards,out teamNotice);
            r.xMin+=328;
        }
        string help=troop!=null ? "拆分时装备随兵员分配，合并优先补满选中编队。" : "点击装备栏手动装备，右键可一键装备对应栏位。";
        GUI.Label(r,teamNotice ?? blocked ?? help,partySkin.body);
    }

    private void DrawCityRoster(Rect screen)
    {
        RoomPainting(screen,Room.Camp);
        var view = new Rect(0,0,GameUi.Width,GameUi.Height);
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && equipmentSlotIndex<0;
        hoveredEquipment = comparisonEquipment = null;
        if (upperTeam==null || upperTeam.Number>=playerTeams.Teams.Count || playerTeams.Teams[upperTeam.Number]!=upperTeam) SelectRosterTeam(activeTeam);
        Rect roster = new Rect(screen.x+15,screen.y+16,355,screen.height-32);
        if (rosterFilter != 0 && Event.current.type == EventType.MouseDown &&
            !new Rect(roster.x,roster.y+52,roster.width,rosterFilter==1 ? 176 : 237).Contains(Event.current.mousePosition))
        {
            rosterFilter = 0;
            Event.current.Use();
        }
        RosterList(roster);
        Rect detail = new Rect(screen.x+380,screen.y+16,screen.width-395,screen.height-32);
        RoomPanel(detail);
        var member=InspectedMember;
        if(!member.Present)
        {
            GUI.enabled=enabled;
            GUI.Label(new Rect(detail.x,detail.center.y-62,detail.width,36),
                upperTeam.CombatCount==0?"招募英雄和士兵后，即可在此查看队伍。":"请选择其他种族或位阶。",partySkin.strong);
            if(upperTeam.CombatCount==0 && CityIconButton(new Rect(detail.center.x-92,detail.center.y,184,51),Seal.Training,"前往训练场",true))
                VisitTownBuilding(3);
            return;
        }
        var inner=PartySkin.Inset(detail,18);
        memberTextStyle=partySkin.body;
        memberHeadingStyle=partySkin.section;
        RosterStats(new Rect(inner.x,inner.y,inner.width,302),member);
        PartySkin.Fill(new Rect(inner.x,inner.y+309,inner.width,1),PartySkin.Rule);
        PartySkin.Fill(new Rect(inner.x,inner.yMax-58,inner.width,1),PartySkin.Rule);
        var body = new Rect(inner.x,inner.y+320,inner.width,inner.height-388);
        bool prior = GUI.enabled;
        GUI.enabled = prior && !RosterBusy(member) && upperTeam.encounter==null;
        const float gearWidth = 466;
        DrawMemberSkills(new Rect(body.x+gearWidth+19,body.y,body.width-gearWidth-19,body.height),member,true);
        DrawMemberEquipment(new Rect(body.x,body.y+49,gearWidth,body.height-49),
            new Rect(body.x,body.y+2,gearWidth,39),member,inline:true);
        GUI.enabled=prior;
        RosterActions(new Rect(inner.x,inner.yMax-43,inner.width,42),member);
        GUI.enabled=enabled;
        if(equipmentSlotIndex>=0)
        {
            craftTip=null;
            DrawEquipmentPicker(view);
        }
        if(enabled && hoveredEquipment!=null) partySkin.DrawEquipmentTip(hoveredEquipment,view,GetItemIcon,comparisonEquipment);
    }
}
