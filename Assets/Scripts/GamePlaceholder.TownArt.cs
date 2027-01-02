using UnityEngine;

public sealed partial class GamePlaceholder
{
    private enum Room { Hall, Training, Market, Guild, Camp, City }
    private enum RosterIcon
    {
        Magic, Plus, Minus, Diamond, Human, Elf, Dwarf, Beast,
        Undead, Construct, All, Rank, Split, Merge, Equip, Build
    }
    private Texture2D civicRooms, rosterSymbols;
    private GUIStyle quantityThumb;

    private void RoomPainting(Rect area, Room room)
    {
        if (Event.current.type != EventType.Repaint) return;
        bool roster=room==Room.Camp, market=room==Room.Market;
        float top=area.y+(roster?343:92);
        float foot=area.yMax-(roster?92:room is Room.Guild or Room.Hall ? 46 : 14);
        if(!market) StockLedger.Board(area,top,foot);
        if (!civicRooms) civicRooms = Resources.Load<Texture2D>("UI/CivicRooms");
        if (!civicRooms) return;
        float w = civicRooms.width / 2f, h = civicRooms.height / 3f;
        int n = (int)room;
        var source = new Rect(n % 2 * w + 4, n / 2 * h + 4, w - 8, h - 8);
        void Paint(Rect bounds,float alpha,float focal)
        {
            var sample=source;
            sample.height=Mathf.Min(source.height,source.width*bounds.height/bounds.width);
            sample.width=Mathf.Min(source.width,source.height*bounds.width/bounds.height);
            sample.x+=(source.width-sample.width)*.5f;
            sample.y+=(source.height-sample.height)*focal;
            var old=GUI.color;
            GUI.color*=new Color(1,1,1,alpha);
            DrawCutout(bounds,civicRooms,sample);
            GUI.color=old;
        }
        if(market) { Paint(PartySkin.Inset(area,5),.47f,.38f);return; }
        // 页眉取场景中最有辨识度的一带，正文保留较浅的风景水印。
        float start=area.x+(roster ? 377 : 8);
        Paint(Rect.MinMaxRect(start,area.y+9,area.xMax-8,top-5),roster?.18f:.23f,.43f);
        Paint(Rect.MinMaxRect(start,top+5,area.xMax-8,foot-5),.13f,.5f);
    }

    private void LedgerList(Rect r,string heading)
    {
        StockLedger.Index(r,39);
        GUI.Label(new Rect(r.x+6,r.y+1,r.width-12,38),heading,partySkin.strong);
    }

    private void RosterGlyph(Rect r, RosterIcon id)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (!rosterSymbols) rosterSymbols = Resources.Load<Texture2D>("UI/RosterSymbols");
        if (!rosterSymbols) return;
        int i = (int)id;
        float w = rosterSymbols.width / 4f, h = rosterSymbols.height / 4f;
        DrawCutout(r, rosterSymbols, new Rect(i % 4 * w + 2, i / 4 * h + 2, w - 4, h - 4));
    }

    private bool RosterButton(Rect area, RosterIcon icon, string title, bool enabled, bool primary = false)
    {
        bool prev = GUI.enabled;
        GUI.enabled = prev && enabled;
        bool clicked = partySkin.Button(area, "", primary && enabled);
        float s = Mathf.Min(area.height - 3, 40);
        float left = area.center.x - (s + (title.Length > 0 ? title.Length * 16 + 6 : 0)) / 2;
        RosterGlyph(new Rect(left, area.center.y - s / 2, s, s), icon);
        if (title.Length > 0)
            GUI.Label(new Rect(left+s+4,area.y,title.Length*16+4,area.height),title,
                primary && enabled ? partySkin.onJade : partySkin.strong);
        GUI.enabled = prev;
        return clicked;
    }

    private int QuantityBar(Rect row, int current, int max, string unit)
    {
        current = max <= 0 ? 0 : Mathf.Clamp(current, 1, max);
        var left = new Rect(row.x, row.y, 48, row.height);
        var right = new Rect(row.xMax-194, row.y, 48, row.height);
        if (RosterButton(left, RosterIcon.Minus, "", current > 1)) current--;
        if (RosterButton(right, RosterIcon.Plus, "", current < max)) current++;
        var track = new Rect(left.xMax + 10, row.y, right.x - left.xMax - 20, row.height);
        quantityThumb ??= new GUIStyle(GUIStyle.none) { fixedWidth = 28, fixedHeight = 28 };
        if (max > 1)
            current = Mathf.RoundToInt(GUI.HorizontalSlider(track, current, 1, max, GUIStyle.none, quantityThumb));
        float amount = max <= 0 ? 0 : max == 1 ? 1 : (current - 1f) / (max - 1);
        var rail = new Rect(track.x + 14, track.center.y - 6, track.width - 28, 12);
        PartySkin.Fill(rail, PartySkin.Rule, 6);
        PartySkin.Fill(PartySkin.Inset(rail,1), PartySkin.Dark, 5);
        PartySkin.Fill(new Rect(rail.x+2,rail.y+2,(rail.width-4)*amount,8), PartySkin.Teal,4);
        PartySkin.Fill(new Rect(rail.x+3,rail.y+3,(rail.width-6)*amount,2),PartySkin.Gold,1);
        for (int i=1; i<Mathf.Min(10,max); i++)
            PartySkin.Fill(new Rect(rail.x + rail.width*i/Mathf.Min(10,max),rail.y+2,1,8),PartySkin.Rule);
        RosterGlyph(AtCenter(new Vector2(rail.x+rail.width*amount,rail.center.y),40,40),RosterIcon.Diamond);
        GUI.Label(new Rect(right.xMax+3,row.y,143,row.height),$"{current} / {max} {unit}",partySkin.strong);
        return current;
    }
}
