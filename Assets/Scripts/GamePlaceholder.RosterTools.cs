using UnityEngine;

public sealed partial class GamePlaceholder
{
    private Texture2D equipmentActions;

    private void ActionGlyph(Rect rect, int id)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (!equipmentActions) equipmentActions = Resources.Load<Texture2D>("UI/EquipmentActions");
        if (!equipmentActions) return;
        float w = equipmentActions.width / 4f, h = equipmentActions.height / 4f;
        DrawCutout(rect, equipmentActions, new Rect(id%4*w+2, id/4*h+2, w-4, h-4));
    }

    private bool EquipmentAction(Rect r, int id, string tip, string label = null, bool available = true)
    {
        bool hover = GUI.enabled && r.Contains(Event.current.mousePosition);
        if (hover)
        {
            craftTip = tip;
            if (available) partySkin.Tile(r, false, true);
        }
        var tint = GUI.color;
        if (!available) GUI.color *= new Color(1,1,1,.45f);
        float side = Mathf.Min(r.height, r.width) - (hover ? 0 : 3);
        var center = r.center;
        if (label != null)
        {
            center.x = r.x + side/2 + 5;
            GUI.Label(new Rect(r.x+side+6,r.y,r.width-side-6,r.height),label,partySkin.strong);
        }
        ActionGlyph(AtCenter(center,side,side),id);
        GUI.color = tint;
        return GUI.Button(r, GUIContent.none, GUIStyle.none) && available;
    }

    private void DrawArmamentRange(Rect r)
    {
        int Bound(float x, int value, int min, int max, string tip)
        {
            if (RosterButton(new Rect(x,r.y,31,r.height),RosterIcon.Minus,"",value>min))
                value -= EquipmentQualityRules.ArmamentStep;
            GUI.Label(new Rect(x+31,r.y,54,r.height),value+"%",partySkin.center);
            if (RosterButton(new Rect(x+85,r.y,31,r.height),RosterIcon.Plus,"",value<max))
                value += EquipmentQualityRules.ArmamentStep;
            if (new Rect(x,r.y,116,r.height).Contains(Event.current.mousePosition)) craftTip=tip;
            return Mathf.Clamp(value,min,max);
        }
        quickMinArmament = Bound(r.x,quickMinArmament,0,quickMaxArmament,"单件武装度下限（含）");
        GUI.Label(new Rect(r.x+116,r.y,14,r.height),"–",partySkin.strong);
        quickMaxArmament = Bound(r.x+130,quickMaxArmament,quickMinArmament,200,"单件武装度上限（含）");
        if (partySkin.Button(new Rect(r.x+249,r.y,r.width-249,r.height),"确定",true))
            choosingArmament = false;
    }

    private void RosterFilters(Rect r)
    {
        for (int i=1;i<=2;i++)
        {
            var cell = new Rect(r.x+(i-1)*(r.width+7)/2,r.y,(r.width-7)/2,r.height);
            bool race = i==1;
            int mask = race ? rosterRaceMask : rosterRankMask;
            string label = race ? "全部种族" : "全部位阶";
            if (mask!=0)
            {
                int count = 0, last = 0;
                for (int n=0;n<EquipmentQualityRules.MaxRank;n++)
                    if ((mask & (1<<n))!=0) { count++; last=n; }
                label = count>1 ? count+(race ? " 个种族" : " 个位阶") :
                    race ? rosterRaces[last] : (last+1)+" 阶";
            }
            bool active = rosterFilter==i || mask!=0;
            if (partySkin.Button(cell,"",active)) rosterFilter = rosterFilter==i ? 0 : i;
            ActionGlyph(new Rect(cell.x+12,r.y+4,36,36),race ? 4 : 5);
            GUI.Label(new Rect(cell.x+48,r.y,cell.width-56,r.height),label,active ? partySkin.onJade : partySkin.strong);
        }
    }

    private void RosterFilterMenu(Rect r)
    {
        bool race = rosterFilter==1;
        int mask = race ? rosterRaceMask : rosterRankMask;
        int count = race ? rosterRaces.Length : EquipmentQualityRules.MaxRank;
        partySkin.Panel(r);
        GUI.Label(new Rect(r.x+17,r.y+10,184,34),race ? "种族  ·  可多选" : "位阶  ·  可多选",partySkin.section);
        if (partySkin.Button(new Rect(r.xMax-85,r.y+10,71,32),"完成",true)) rosterFilter = 0;
        float pitch = (r.width-24)/4;
        for(int i=0;i<=count;i++)
        {
            bool selected = i==0 ? mask==0 : (mask & (1<<(i-1)))!=0;
            var cell = new Rect(r.x+12+i%4*pitch,r.y+48+i/4*62,pitch-4,60);
            if (selected) partySkin.Banner(cell);
            else partySkin.Tile(cell,false,cell.Contains(Event.current.mousePosition));
            var glyph = new Rect(cell.center.x-17,cell.y+3,34,34);
            if (i==0) RosterGlyph(glyph,RosterIcon.All);
            else if (race) RosterGlyph(glyph,(RosterIcon)((int)RosterIcon.Human+i-1));
            else ActionGlyph(glyph,5);
            GUI.Label(new Rect(cell.x,cell.y+36,cell.width,22),
                i==0 ? "全部" : race ? rosterRaces[i-1] : i+" 阶",selected ? partySkin.onJade : partySkin.center);
            if (!GUI.Button(cell,GUIContent.none,GUIStyle.none)) continue;
            mask = i==0 ? 0 : mask ^ (1<<(i-1));
            if (race) rosterRaceMask=mask;
            else rosterRankMask=mask;
            rosterScroll=Vector2.zero;
            SelectRosterMember(default);
        }
    }
}
