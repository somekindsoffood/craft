using UnityEngine;

public sealed partial class GamePlaceholder
{
    // 对应 AtelierOrders 的四行。图案的裁切范围按原画可见边缘标定。
    private enum OrderArt
    {
        Execute, Salvage, RecoverGem, RecoverRune,
        Polish, Drill, Cut, SetGem,
        Engrave, Enchant, Decorate, Design,
        Confirm, PickGem, PickShard, ChooseRune
    }
    private static readonly RectInt[] orderSprites =
    {
        new(20,11,289,295), new(318,43,298,254), new(649,7,271,301), new(966,13,243,295),
        new(8,328,306,280), new(348,319,248,297), new(630,331,298,284), new(972,319,269,301),
        new(14,634,291,294), new(321,634,297,288), new(628,640,300,286), new(952,635,293,296),
        new(15,972,288,259), new(323,946,288,294), new(638,947,282,292), new(947,942,295,297)
    };
    private Texture2D orderSheet, traySheet, gemDesk, decorationOrders;
    private void DrawOrderArt(Rect area,OrderArt art)
    {
        if(Event.current.type!=EventType.Repaint) return;
        orderSheet??=Resources.Load<Texture2D>("UI/AtelierOrders");
        RailArt(area,orderSheet,1254,1254,orderSprites[(int)art]);
    }

    private static float OrderIconSide(Rect area)=>Mathf.Min(56,area.height+5,area.width);

    // 与制造按钮共用描边数值和悬浮光。点击范围跟随图案，说明放入悬浮提示。
    private bool OrderButton(Rect area,OrderArt art,string hint,int count=1,string caption=null,DecorationRace? race=null)
    {
        float side=OrderIconSide(area);
        float labelWidth=caption==null ? 0 : Mathf.Min(area.width-side,partySkin.strong.CalcSize(new GUIContent(caption)).x+14);
        var hit=AtCenter(area.center,Mathf.Min(area.width,side+labelWidth+28),Mathf.Max(side,area.height));
        bool hover=GUI.enabled && hit.Contains(Event.current.mousePosition);
        if(hover && !string.IsNullOrEmpty(hint)) craftTip=hint;
        if(Event.current.type==EventType.Repaint)
        {
            // 批量回收尚未选择装备时也预留数量角标的位置。
            bool reserveCount=count!=0 || art==OrderArt.Salvage;
            var center=area.center-Vector2.right*(labelWidth*.5f+(reserveCount?5:0));
            var old=GUI.color;
            if(hover) partySkin.Glow(center,side*1.5f,new Color(1,.72f,.21f,.92f));
            if(!GUI.enabled) GUI.color*=new Color(.78f,.73f,.69f,.76f);
            float size=hover ? side+4 : side;
            var bounds=AtCenter(center,size,size);
            if(race.HasValue)
            {
                decorationOrders??=Resources.Load<Texture2D>("UI/DecorationOrders");
                if(!GUI.enabled) GUI.color*=new Color(.76f,.75f,.72f,.52f);
                GUI.DrawTextureWithTexCoords(bounds,decorationOrders,new Rect((int)race.Value/3f,0,1f/3,1));
            }
            else DrawOrderArt(bounds,art);
            GUI.color=old;
            if(count!=0) partySkin.OutlinedValue(new Vector2(center.x+side*.41f,center.y+side*.27f),
                Mathf.Min(28,side*.53f),count.ToString("+0;-0;0"),count<0 ? new Color32(255,176,128,255) : new Color32(255,241,174,255));
            if(caption!=null)
                GUI.Label(new Rect(center.x+side*.5f+6,area.y,labelWidth,area.height),caption,partySkin.strong);
        }
        return GUI.Button(hit,GUIContent.none,GUIStyle.none);
    }

    private static readonly GUIContent choiceText=new();
    internal static bool WorkshopChoice(Rect cell,string title,bool active=false)
    {
        if(Event.current.type==EventType.Repaint)
        {
            bool hover=GUI.enabled && cell.Contains(Event.current.mousePosition);
            var tint=GUI.color;
            if(!GUI.enabled) GUI.color*=new Color(.82f,.8f,.76f,.76f);
            DrawChoiceBackground(cell,active,hover);
            if(!string.IsNullOrEmpty(title))
            {
                if(active) DrawRibbonName(cell,title);
                else
                {
                    choiceInk??=PartySkin.Label(14,new Color(.23f,.12f,.05f),true,true);
                    choiceInk.fontSize=cell.height>=40?16:14;
                    choiceText.text=title;
                    while(choiceInk.fontSize>10 && choiceInk.CalcSize(choiceText).x>cell.width-9) choiceInk.fontSize--;
                    GUI.Label(cell,choiceText,choiceInk);
                }
            }
            GUI.color=tint;
        }
        return GUI.Button(cell,GUIContent.none,GUIStyle.none);
    }

    private static bool CloseWorkshopDialog(Rect area)
    {
        bool hover=GUI.enabled && area.Contains(Event.current.mousePosition);
        WorkshopCards.ActionIcon(PartySkin.Inset(area,hover?1:4),true);
        return GUI.Button(area,GUIContent.none,GUIStyle.none);
    }

    // 原画分缝正好位于标题、库存和托盘交界处。只伸缩各自的留白。
    private enum TrayArt { Shards, Gems, Relics, Runes }
    private void DrawTray(Rect area,TrayArt tray,float top,float bottom)
    {
        if(!WorkshopCards.Desk) { partySkin.Panel(area); return; }
        if(Event.current.type!=EventType.Repaint) return;
        traySheet??=Resources.Load<Texture2D>("UI/AtelierTrays");
        int x=(int)tray%2*768,y=(int)tray/2*512;
        DrawCutout(PartySkin.PixelBounds(new Rect(area.x,area.y,area.width,top)),traySheet,new Rect(x+1,y+1,766,90));
        DrawCutout(PartySkin.PixelBounds(Rect.MinMaxRect(area.x,area.y+top,area.xMax,area.yMax-bottom)),traySheet,new Rect(x+1,y+91,766,291));
        DrawCutout(PartySkin.PixelBounds(new Rect(area.x,area.yMax-bottom,area.width,bottom)),traySheet,new Rect(x+1,y+382,766,129));
    }

    private Texture2D cabinet;
    private void DrawToolCabinet(Rect work)
    {
        if(Event.current.type!=EventType.Repaint) return;
        cabinet??=Resources.Load<Texture2D>("UI/ToolCabinet");
        GUI.DrawTexture(work,cabinet);
    }

    // 装配目录与设计图共用嵌在托盘上的浅色羊皮纸。选中仅叠加柔光。
    private void DrawWorkshopSheet(Rect row,bool selected=false,bool hover=false)
    {
        if(Event.current.type!=EventType.Repaint) return;
        if(WorkshopCards.Desk)
        {
            traySheet??=Resources.Load<Texture2D>("UI/AtelierTrays");
            var old=GUI.color;
            if(hover) GUI.color*=new Color(1.06f,1.06f,1.06f,1);
            DrawCutout(row,traySheet,new Rect(12,382,744,116));
            GUI.color=old;
        }
        else partySkin.Panel(row,true);
        if(selected) WorkshopCards.Selection(row);
    }

    private void DrawGemDesk(Rect area,float join,float header,float foot,float inventoryTop)
    {
        if(!WorkshopCards.Desk) { partySkin.Panel(area); return; }
        if(Event.current.type!=EventType.Repaint) return;
        gemDesk??=Resources.Load<Texture2D>("UI/GemCutterDesk");
        // 不同配方使用一排或两排原料。两侧按各自的木梁位置拼接，右侧库存始终占满高度。
        void Slice(float x1,float x2,float y1,float y2,float u1,float u2,float v1,float v2)
        {
            DrawCutout(PartySkin.PixelBounds(Rect.MinMaxRect(x1,y1,x2,y2)),gemDesk,Rect.MinMaxRect(u1,v1,u2,v2));
        }
        float a=area.x,b=area.xMax,t=area.y,d=area.yMax;
        Slice(a,join,t,header,0,867,0,393);
        Slice(a,join,header,foot,0,867,393,789);
        Slice(a,join,foot,d,0,867,789,992);
        Slice(join,b,t,inventoryTop,867,1586,0,182);
        Slice(join,b,inventoryTop,d,867,1586,182,992);
    }
}
