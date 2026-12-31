using System;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private void OpenLordRoster(MissionInstance m)
    {
        var j=m.commission;
        lordDraft=new DistrictOrder{goal=j.operation.goal};
        if(j.escort?.contingent is DistrictOrder sent)
        {
            lordDraft.heroes.AddRange(sent.heroes);
            lordDraft.units.AddRange(sent.units);
        }
        lordDraftScroll=Vector2.zero;
        lordAbandon=false;
        lordConfirm=null;
    }

    private void DrawLordRoster(Rect screen)
    {
        var m=lordView;
        var j=m?.commission;
        var o=j?.operation;
        if(m==null || !missionManager.IsAccepted(m) || m.IsComplete || !AidAvailable(o))
        {
            lordDraft=null;
            return;
        }
        var prior=j.escort?.contingent;
        var force=lordDraft;
        var troops=playerTeams.Base;
        var heroes=troops.Characters.Members.Where(h=>h.CanFight &&
            (prior?.heroes.Contains(h)==true || !AssignedHero(h))).ToList();
        var units=troops.Units.Members.Where(u=>ReadyUnit(u) &&
            (prior?.units.Contains(u)==true || !AssignedUnit(u))).ToList();
        force.heroes.RemoveAll(h=>!heroes.Contains(h));
        force.units.RemoveAll(u=>!units.Contains(u));
        int slots=Math.Max(0,WarbandLimits.Combat-o.heroes.Count-o.units.Count);
        int heroSlots=Math.Min(slots,Math.Max(0,WarbandLimits.Heroes-o.heroes.Count));
        int chosen=force.heroes.Count+force.units.Count;
        var power=j.PowerNeed;

        int count=heroes.Count+units.Count;
        int columns=Mathf.Clamp((int)((screen.width-80)/118),1,Mathf.Clamp(count,4,6));
        int rows=Mathf.Max(1,(count+columns-1)/columns);
        float listHeight=Mathf.Min(rows*138,276,screen.height-241);
        var panel=LordBubble(screen,columns*118+56,201+listHeight);
        var e=Event.current;
        if(GUI.enabled && e.type==EventType.MouseDown && (e.button==1 || !panel.Contains(e.mousePosition)))
        {
            lordDraft=null;
            e.Use();
            return;
        }
        GUI.BeginGroup(panel);
        float w=panel.width;
        HallGlyph(new Rect(18,11,35,35),Seal.Army);
        GUI.Label(new Rect(59,9,w-114,36),"派遣援军  ·  "+m.targetName,partySkin.heading);
        if(GUI.Button(new Rect(w-48,8,40,36),"×",partySkin.strong))lordDraft=null;
        GUI.Label(new Rect(20,43,w-40,26),$"战斗单位 {chosen}/{slots}    英雄 {force.heroes.Count}/{heroSlots}    点击头像选择，已出发成员不可撤回",partySkin.caption);
        lordDraftScroll=GUI.BeginScrollView(new Rect(18,73,w-30,listHeight),lordDraftScroll,
            new Rect(0,0,columns*118,rows*138));
        if(count==0) GUI.Label(new Rect(0,10,w-56,110),"暂无可派遣的驻军成员",partySkin.center);
        for(int i=0;i<count;i++)
        {
            var h=i<heroes.Count?heroes[i]:null;
            var u=h==null?units[i-heroes.Count]:null;
            bool sent=h!=null ? prior?.heroes.Contains(h)==true : prior?.units.Contains(u)==true;
            bool selected=h!=null?force.heroes.Contains(h):force.units.Contains(u);
            bool allowed=!sent && (selected || chosen<slots && (h==null || force.heroes.Count<heroSlots));
            float offset=Math.Max(0,columns-count)*59;
            var cell=new Rect(offset+118*(i%columns)+2,138*(i/columns)+2,114,134);
            if(selected) partySkin.Banner(cell);
            else partySkin.Tile(cell,false,allowed && cell.Contains(Event.current.mousePosition),allowed||sent);
            var art=new Rect(cell.x+16,cell.y+3,82,82);
            var portrait=h!=null?HeroPortrait(h):GetUnitPortrait(u);
            if(portrait)GUI.DrawTexture(art,portrait,ScaleMode.ScaleToFit);
            if(selected)RequirementCheck(art);
            if(u!=null)StackBadge(art,u.formationCount);
            var name=sent?"已派遣":h?.displayName??u.displayName;
            GUI.Label(new Rect(cell.x+2,cell.y+85,110,24),name,selected?partySkin.onJade:partySkin.center);
            HallGlyph(new Rect(cell.x+11,cell.y+108,22,22),Seal.Power);
            long score=h!=null?h.CombatPower:u.EstimateFormationPower(u.formationCount);
            GUI.Label(new Rect(cell.x+33,cell.y+107,78,24),score.ToString("N0"),selected?partySkin.onJade:partySkin.strong);
            if(!allowed || !GUI.Button(cell,GUIContent.none,GUIStyle.none))continue;
            if(h!=null){if(selected)force.heroes.Remove(h);else force.heroes.Add(h);}
            else if(selected) force.units.Remove(u);
            else force.units.Add(u);
        }
        GUI.EndScrollView();
        long total=force.Power;
        float y=80+listHeight,step=(w-174)/3;
        IconText(new Rect(16,y,134,36),Seal.Power,$"合计 {total:N0}","按当前可战人数计算");
        for(int k=1;k<=3;k++)
        {
            int threshold=power.stageSize*k;
            var tier=new Rect(152+(k-1)*step,y,step-4,36);
            bool reached=total>=threshold;
            PartySkin.Fill(tier,reached?PartySkin.Teal:PartySkin.Wash,10);
            GUI.Label(tier,$"{k} 档   {threshold:N0}",reached?partySkin.onJade:partySkin.center);
        }
        string reason=prior==null?MissingPoint(o.goal):null;
        if(reason==null && total<power.Next) reason=$"还需 {power.Next-total:N0} 战力";
        if(slots==0)reason="行动编制已满";
        if(prior==null) PointOrb(18,y+60,MartialRed);
        GUI.Label(new Rect(47,y+45,w-276,49),prior==null?"消耗 1 军事点，成员锁定至行动结束":"追加援军不重复消耗军事点",partySkin.body);
        var confirm=new Rect(w-216,y+47,196,46);
        if(LordChoice(confirm,reason??"确认派遣",Seal.Army,reason==null && ValidReinforcements(j,force,true),true))
        {
            missionNotice=SendReinforcements(m,force)?"援军已集结，随驻军行动":"行动已变更，请检查可用兵力";
            CloseLordChoice();
        }
        GUI.EndGroup();
    }
}
