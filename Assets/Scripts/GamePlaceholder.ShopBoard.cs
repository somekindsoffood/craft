using System;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private enum BoardPicker { None, Sign, Notice, Exhibit }
    private BoardPicker boardPicker;
    private int displaySlot, noticeRank=1;
    private ShopBoard.Posting editingNotice;
    private string boardHint;
    private static readonly string[] SignImages={
        "Forge","Arsenal","Royal","Hero","Merchant","Jewel","Arcane","Silk","Repair","Bargain","Rare","Explorer"
    };
    private readonly Texture2D[] shopSigns=new Texture2D[SignImages.Length];
    private void SignArt(Rect rect,ShopSign sign)
    {
        if(Event.current.type!=EventType.Repaint) return;
        int i=(int)sign;
        shopSigns[i]??=Resources.Load<Texture2D>("UI/ShopSigns/"+SignImages[i]);
        GUI.DrawTexture(rect,shopSigns[i],ScaleMode.ScaleToFit);
    }

    private void CloseBoardPicker(string message=null)
    {
        boardPicker=BoardPicker.None;
        editingNotice=null;
        boardHint=message;
    }

    private void DrawHangingSign(Rect view)
    {
        var rect=AtCenter(new Vector2(view.width*.497f,view.height*.126f),208,134);
        bool hover=GUI.enabled && rect.Contains(Event.current.mousePosition);
        if(hover) craftTip=SignTip(visitors.board.sign)+"\n点击打开经营看板。";
        if(Event.current.type==EventType.Repaint)
        {
            for(int side=-1;side<=1;side+=2)
            {
                float x=rect.center.x+side*rect.width*.274f;
                ShopFill(new Rect(x-3,0,6,rect.y+22),Walnut,2);
                ShopFill(new Rect(x-1,0,2,rect.y+22),Brass,1);
            }
            GUI.DrawTexture(new Rect(rect.x-18,rect.y+5,rect.width+36,rect.height+15),navigationGlowTexture,
                ScaleMode.StretchToFill,true,0,new Color(.11f,.05f,.01f,.78f),0,0);
            var tint=GUI.color;
            if(hover) GUI.color*=new Color(1.18f,1.16f,1.1f,1);
            SignArt(rect,visitors.board.sign);
            GUI.color=tint;
        }
        if(Learning && ShopChapter<3) { LessonLock(rect);return; }
        Mark(Hint.Board,rect);
        if(GUI.Button(rect,GUIContent.none,GUIStyle.none))
        {
            CloseBoardPicker();
            shopOverlay=ShopOverlay.Board;
        }
    }

    private void ChargeMark(float x,float y,int amount)
    {
        HallGlyph(new Rect(x,y,26,26),Seal.Interaction);
        GUI.Label(new Rect(x+27,y,50,26),amount.ToString("+0;-0;0"),partySkin.strong);
    }

    private void DrawSharedCharge(Rect bar,bool onWood=false)
    {
        HallGlyph(new Rect(bar.x,bar.y,bar.height,bar.height),Seal.Interaction);
        bar.xMin+=bar.height+4;
        bar.width=Math.Min(118,bar.width);
        GUI.Label(bar,$"{visitors.charge} / {visitors.Capacity}",onWood?shopNameStyle:partySkin.strong);
        if(GUI.enabled && bar.Contains(Event.current.mousePosition))
            craftTip="所有柜台共享，仅完成需求可回充。升级经营看板提高上限。";
    }

    private static string SignTip(ShopSign sign)=>sign+"\n"+ShopBoard.SignSummary(sign);
    private static string NoticeTip(ShopNotice kind,int rank)=>kind+"\n"+ShopBoard.NoticeSummary(kind,rank);

    private void DrawShopBoard(Rect view)
    {
        var b=visitors.board;
        bool popup=boardPicker is BoardPicker.Sign or BoardPicker.Notice;
        bool enabled=GUI.enabled;
        var panel=AtCenter(view.center,1160,662);
        // 选择招牌或公告时保留展示柜，屏蔽底层的升级、取回和关闭操作。
        GUI.enabled=enabled && (!popup || Event.current.type==EventType.Repaint);
        try
        {
            StockLedger.Board(panel,panel.y+61,panel.yMax-66);
            StockLedger.Divider(panel.x+352,panel.y+65,panel.yMax-70);
            Mark(Hint.Close,LedgerCloseArea(panel,62));
            if(PageCloseButton(panel)) {CloseBoardPicker();shopOverlay=ShopOverlay.None;return;}
            GUI.BeginGroup(panel);
            try { DrawBoardContents(b,popup); }
            finally {GUI.EndGroup();}
        }
        finally {GUI.enabled=enabled;}
        if(!popup) return;
        craftTip=null;
        DrawBoardPopup(view,b);
    }

    private void DrawBoardContents(ShopBoard b,bool popup)
    {
        GUI.Label(new Rect(32,12,283,41),$"经营看板    {b.level} 级",partySkin.heading);
        DrawSharedCharge(new Rect(736,18,158,32));
        GoldBalance(new Rect(926,16,156,36));
        DrawBoardSidebar(b);
        DrawShopExhibits(b);
        if(b.level<5)
        {
            var up=new Rect(32,603,301,42);
            if(up.Contains(Event.current.mousePosition))
                craftTip="升级看板\n展示位 +2    充能上限 +25"+(b.level%2==0?"    公告位 +1":"");
            if(partySkin.Button(up,$"升级看板    {b.UpgradePrice:N0} 金币",true))
                boardHint=b.Upgrade(ref gold)?"已升级，新增两个展示位。":"金币不足";
        }
        else GUI.Label(new Rect(32,603,301,42),"看板已满级",partySkin.strong);
        if(!popup) GUI.Label(new Rect(374,601,740,44),boardHint??(boardPicker==BoardPicker.Exhibit
            ?"选择仓库中自制、完好且未上锁的装备。"
            :"点击空位陈列装备，点击展品将其取回仓库。"),partySkin.body);
    }

    private void DrawBoardPopup(Rect view,ShopBoard b)
    {
        bool signs=boardPicker==BoardPicker.Sign;
        var box=AtCenter(view.center,680,signs?440:478);
        ShopFill(view,new Color(0,0,0,.48f));
        var ev=Event.current;
        if(GUI.enabled && ev.type==EventType.MouseDown && !box.Contains(ev.mousePosition))
        {
            ev.Use();
            CloseBoardPicker();
            return;
        }
        StockLedger.Board(box,box.y+56,box.yMax-16);
        if(PageCloseButton(box)) {CloseBoardPicker();return;}
        GUI.BeginGroup(box);
        try
        {
            string title=signs?"选择招牌":editingNotice==null?"发布公告":"更换公告";
            GUI.Label(new Rect(25,10,188,38),title,partySkin.heading);
            if(signs) DrawShopSigns(b);
            else DrawShopNotices(b);
        }
        finally {GUI.EndGroup();}
    }

    private Texture2D reputationIcons;
    private void DrawShopReputation(ShopBoard b)
    {
        reputationIcons??=Resources.Load<Texture2D>("UI/ShopReputation");
        void Score(int i,string title,int value,string tip)
        {
            var box=new Rect(36+100*i,265,98,55);
            if(reputationIcons!=null && Event.current.type==EventType.Repaint)
                GUI.DrawTextureWithTexCoords(new Rect(box.x,box.y+4,46,46),reputationIcons,new Rect(i/3f,0,1/3f,1));
            GUI.Label(new Rect(box.x+49,box.y,49,26),title,partySkin.hint);
            GUI.Label(new Rect(box.x+49,box.y+22,49,30),value.ToString(),partySkin.strong);
            if(GUI.enabled && box.Contains(Event.current.mousePosition))
                craftTip=$"{title}口碑    {value} / {ShopBoard.ReputationCap}\n"+tip+
                    "\n拒绝或逾期会降低对应口碑，接单后违约扣得更多。\n未达成可选附加条件不扣口碑。换招牌保留口碑。";
        }
        Score(0,"精制",b.precision,"交付高品质委托或达成提质条件，吸引更高品质的订单。");
        Score(1,"量产",b.volume,"完成成批军备交付和追加供货，吸引更大的订单。");
        Score(2,"工艺",b.finishing,"完成镶嵌、附魔和装饰要求，吸引更多加工需求。");
    }

    private void DrawBoardSidebar(ShopBoard b)
    {
        GUI.Label(new Rect(39,74,230,32),"店铺招牌",partySkin.section);
        var sign=new Rect(35,105,295,156);
        bool hovering=GUI.enabled && sign.Contains(Event.current.mousePosition);
        if(hovering) partySkin.Glow(sign.center,220,PartySkin.Gold);
        SignArt(AtCenter(sign.center,243,156),b.sign);
        if(hovering) craftTip=SignTip(b.sign)+"\n点击选择招牌。";
        Mark(Hint.Sign,sign);
        if(GUI.Button(sign,GUIContent.none,GUIStyle.none))
        {
            CloseBoardPicker();
            boardPicker=BoardPicker.Sign;
        }
        DrawShopReputation(b);
        GUI.Label(new Rect(39,326,230,31),"店铺公告",partySkin.section);
        if(b.notices.Count>0)
        {
            HallGlyph(new Rect(173,328,27,27),Seal.Gold);
            GUI.Label(new Rect(207,326,125,31),$"{b.notices.Sum(n=>n.Fee)} / 回合",partySkin.strong);
        }
        for(int i=0;i<b.Posts;i++)
        {
            var n=i<b.notices.Count?b.notices[i]:null;
            var slot=new Rect(35,365+i*74,295,66);
            bool over=GUI.enabled && slot.Contains(Event.current.mousePosition);
            partySkin.ChoiceFrame(slot,false,over);
            if(n==null)
            {
                RosterGlyph(AtCenter(slot.center,34,34),RosterIcon.Plus);
                if(over) craftTip="发布公告";
            }
            else
            {
                NoticeArt(new Rect(slot.x+10,slot.y+10,45,45),n.kind);
                GUI.Label(new Rect(slot.x+65,slot.y+5,222,28),$"{n.kind}  ·  {n.rank} 级",partySkin.section);
                string status=n.first>Today?"下回合生效":n.last>Today?$"预付至第 {n.last} 回合":
                    n.last==Today?"已付费":visitors.lastBellDay==Today?"下回合结算":"待结算";
                GUI.Label(new Rect(slot.x+65,slot.y+33,222,26),$"{n.Fee} 金币/回合  ·  {status}",partySkin.hint);
                if(over) craftTip=NoticeTip(n.kind,n.rank)+"\n点击更换或撤下公告。";
            }
            if(GUI.Button(slot,GUIContent.none,GUIStyle.none))
            {
                CloseBoardPicker();
                boardPicker=BoardPicker.Notice;
                editingNotice=n;
                noticeRank=n?.rank??1;
            }
        }
    }

    private void DrawShopSigns(ShopBoard b)
    {
        int wait=b.nextSignDay-Today;
        GUI.Label(new Rect(24,394,632,31),boardHint??(wait>0
            ?$"还需等待 {wait} 回合才能更换招牌。悬停查看效果。"
            :"点击悬挂招牌，更换后需等 3 回合才能再次更换。"),partySkin.center);
        for(int i=0;i<SignImages.Length;i++)
        {
            var sign=(ShopSign)i;
            var cell=new Rect(22+i%4*160,63+i/4*109,156,104);
            bool active=b.sign==sign,over=GUI.enabled && cell.Contains(Event.current.mousePosition);
            if(over) partySkin.Glow(cell.center,154,PartySkin.Gold);
            SignArt(cell,sign);
            if(active) PartySkin.SelectionMark(cell);
            if(active==(Today<b.nextSignDay)) Mark(Hint.Choose,cell);
            if(over) craftTip=SignTip(sign);
            if(!GUI.Button(cell,GUIContent.none,GUIStyle.none)) continue;
            if(Learning && (active || Today>=b.nextSignDay)) apprentice.sign=true;
            if(active) CloseBoardPicker();
            else if(b.Change(sign,Today)) CloseBoardPicker("已悬挂"+sign+"，下次迎客时生效。");
            else boardHint=$"第 {b.nextSignDay} 回合可再次更换招牌。";
            return;
        }
    }

    private void DrawShopExhibits(ShopBoard b)
    {
        var heading=new Rect(378,75,215,36);
        GUI.Label(heading,$"展示柜    {b.exhibits.Count} / {b.Slots}",partySkin.section);
        if(GUI.enabled && heading.Contains(Event.current.mousePosition))
            craftTip=$"展示柜\n展品能吸引同款、同类或特性相近的订单。\n整柜品质越高，访客越偏爱高品质装备。宝石、符文、装饰分别影响对应需求。\n每种图纸最多展示 {ShopBoard.MaxPerPlan} 件，每件效果完整叠加。";
        for(int i=0;i<ShopBoard.Columns*ShopBoard.Rows;i++)
        {
            var slot=new Rect(375+i%ShopBoard.Columns*189,122+i/ShopBoard.Columns*153,181,145);
            var gear=b.At(i);
            if(gear==null && i<b.Slots) Mark(Hint.Slot,AtCenter(slot.center-Vector2.up*12,120,120));
            bool over=GUI.enabled && slot.Contains(Event.current.mousePosition);
            var art=AtCenter(slot.center-Vector2.up*12,120,120);
            if(gear==null) StockLedger.Slot(art,hover:over && i<b.Slots,empty:true);
            if(i>=b.Slots)
            {
                DrawGuildSymbol(AtCenter(art.center,43,43),GuildSymbol.Lock);
                if(over) craftTip=$"看板 {i/2} 级解锁";
                continue;
            }
            if(gear==null)
            {
                RosterGlyph(AtCenter(art.center,39,39),RosterIcon.Plus);
                if(over) craftTip="从基地仓库选择展品";
            }
            else
            {
                var cell=new Rect(art.x,art.y,art.width,art.height+InventorySystem.SlotGrid.CaptionHeight);
                inventory.DrawStockSlot(partySkin,cell,gear.ToInventoryItem(),over);
                if(over) workshopHover=gear.ToInventoryItem();
            }
            if(!GUI.Button(slot,GUIContent.none,GUIStyle.none)) continue;
            if(gear==null)
            {
                CloseBoardPicker();
                displaySlot=i;
                inventory.OpenAtFirstPage();
                boardPicker=BoardPicker.Exhibit;
            }
            else if(b.Return(inventory,gear)) boardHint="已取下 "+gear.displayName+"。仓库不足时转入待领取。";
            return;
        }
    }

    private void DrawExhibitInventory(Rect view)
    {
        var b=visitors.board;
        bool Eligible(InventoryItem i)=>i.quantity==1 && i.equipment is {playerCrafted:true,isBroken:false,isLocked:false} e &&
            !b.DisplayLimitReached(e);
        InventoryItem selected=null;
        void Pick(Rect r,InventoryItem item)
        {
            Mark(Hint.Display,r);
            if(GUI.Button(r,GUIContent.none,GUIStyle.none)) selected=item;
        }
        var panel=partySkin.Page(view,PartySkin.Scene.Inventory,"物品","选择展品");
        Mark(Hint.Close,WorkshopCards.CloseArea(panel));
        if(inventory.Draw(panel,partySkin,pickItem:Pick,eligible:Eligible,exhibitPicker:true,balance:GoldBalance,hintOffset:6))
        { CloseBoardPicker(); return; }
        if(selected!=null && b.Exhibit(inventory,selected,displaySlot))
        {
            if(Learning) apprentice.displayed=true;
            CloseBoardPicker("已展出 "+selected.equipment.displayName+"。");
            return;
        }
        inventory.DrawTooltipOverlay();
    }

    private void NoticeArt(Rect area,ShopNotice kind)
    {
        HallGlyph(area,kind switch {
            ShopNotice.大宗订单=>Seal.Chest,ShopNotice.承接急单=>Seal.Time,ShopNotice.承接精锻=>Seal.Equipment,
            ShopNotice.宝石镶嵌=>Seal.Trial,ShopNotice.符文刻印=>Seal.Mark,ShopNotice.私人订制=>Seal.Uniform,
            ShopNotice.收购原料=>Seal.Reserve,ShopNotice.收购珍品=>Seal.Loot,ShopNotice.库存清仓=>Seal.Market,
            ShopNotice.军备供应=>Seal.Army,ShopNotice.广招英杰=>Seal.Recruit,ShopNotice.行会合作=>Seal.Alliance,
            ShopNotice.欢迎议价=>Seal.Gold,ShopNotice.来料加工=>Seal.Mine,ShopNotice.精品专售=>Seal.Crown,
            _=>Seal.Daily
        });
    }

    private void DrawShopNotices(ShopBoard b)
    {
        for(int i=1;i<=3;i++)
            if(partySkin.Button(new Rect(237+92*(i-1),12,84,33),i+" 级",noticeRank==i))
            {
                noticeRank=i;
                boardHint=null;
            }
        if(editingNotice!=null && partySkin.Button(new Rect(539,425,118,35),"撤下公告"))
        {
            b.notices.Remove(editingNotice);
            CloseBoardPicker("已撤下公告，已有订单保留。");
            return;
        }
        string hint=visitors.lastBellDay==Today?"本回合已摇铃，更换后下回合结算，已有订单保留。":
            "摇铃时扣费，未摇铃则回合末扣费。金币不足时暂停。";
        GUI.Label(new Rect(26,425,506,35),boardHint??hint,partySkin.body);
        foreach(ShopNotice kind in Enum.GetValues(typeof(ShopNotice)))
        {
            int i=(int)kind;
            var card=new Rect(22+i%4*160,66+i/4*88,154,82);
            bool posted=b.notices.Any(x=>x.kind==kind && (x!=editingNotice || x.rank==noticeRank));
            bool over=GUI.enabled && card.Contains(Event.current.mousePosition);
            partySkin.ChoiceFrame(card,posted,over);
            NoticeArt(new Rect(card.x+11,card.y+7,37,37),kind);
            GUI.Label(new Rect(card.x+54,card.y+12,97,27),kind.ToString(),posted?partySkin.onJade:partySkin.strong);
            int price=ShopBoard.Fee(noticeRank);
            if(posted) GUI.Label(new Rect(card.x,card.y+45,card.width,28),"已发布",partySkin.bright);
            else
            {
                GUI.Label(new Rect(card.x+3,card.y+45,66,28),"每回合",partySkin.center);
                HallGlyph(new Rect(card.x+73,card.y+46,24,24),Seal.Gold);
                GUI.Label(new Rect(card.x+100,card.y+45,52,28),price.ToString(),partySkin.body);
            }
            if(over) craftTip=NoticeTip(kind,noticeRank);
            if(posted || !GUI.Button(card,GUIContent.none,GUIStyle.none)) continue;
            if(b.Post(kind,noticeRank,editingNotice))
                CloseBoardPicker($"已发布 {noticeRank} 级{kind}，每回合 {price} 金币。");
            else boardHint="暂无可用的公告栏位。";
            return;
        }
    }
}
