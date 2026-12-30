using System;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private Vector2 boardScroll;
    private int boardTab,noticeRank=1;
    private string boardHint;
    private static readonly string[] BoardTabs={"店铺招牌","商品展示","经营告示"};
    private static readonly string[] ForecastNames={"普通士兵","行会代表","英雄","领主府"};

    private void ChargeMark(float x,float y,int amount)
    {
        HallGlyph(new Rect(x,y,26,26),Seal.MagicPower);
        GUI.Label(new Rect(x+27,y,50,26),amount.ToString("+0;-0;0"),partySkin.strong);
    }

    private void DrawSharedCharge(Rect bar,bool onWood=false)
    {
        HallGlyph(new Rect(bar.x,bar.y,bar.height,bar.height),Seal.MagicPower);
        bar.xMin+=bar.height+4;
        bar.width=Math.Min(118,bar.width);
        GUI.Label(bar,$"{visitors.charge} / {visitors.Capacity}",onWood?shopNameStyle:partySkin.strong);
        if(GUI.enabled && bar.Contains(Event.current.mousePosition))
            craftTip="所有柜台共享，仅完成需求可回充。升级经营看板提高上限。";
    }

    private void DrawShopBoard(Rect view)
    {
        var b=visitors.board;
        var panel=AtCenter(view.center,1160,662);
        partySkin.Panel(panel);
        if(PageCloseButton(panel)) {shopOverlay=ShopOverlay.None;return;}
        GUI.BeginGroup(panel);
        try
        {
            GUI.Label(new Rect(31,15,260,35),$"经营看板    {b.level} 级",partySkin.heading);
            for(int i=0;i<BoardTabs.Length;i++)
            {
                if(!partySkin.Button(new Rect(322+i*175,14,165,37),BoardTabs[i],boardTab==i)) continue;
                boardTab=i;boardScroll=Vector2.zero;boardHint="";
            }
            GoldBalance(new Rect(925,15,170,36));
            partySkin.Panel(new Rect(19,65,286,568),true);
            DrawSharedCharge(new Rect(36,83,252,30));
            GUI.Label(new Rect(36,124,252,32),b.sign.ToString(),partySkin.strong);
            GUI.Label(new Rect(40,159,244,63),ShopBoard.Signs[(int)b.sign],partySkin.body);
            PartySkin.Fill(new Rect(40,232,244,1),PartySkin.Rule);
            GUI.Label(new Rect(36,242,252,32),"下回合来访倾向",partySkin.strong);
            var weights=VisitorWeights(b.Offer(Today+1),out _,out _,out _,out _,out _);
            int sum=weights.Sum();
            for(int i=0;i<4;i++)
            {
                int y=280+i*35;
                GUI.Label(new Rect(39,y,78,25),ForecastNames[i],partySkin.body);
                PartySkin.Meter(new Rect(114,y+8,103,9),weights[i],sum,PartySkin.Teal);
                GUI.Label(new Rect(220,y,65,25),$"{weights[i]*100f/sum:0.0}%",partySkin.center);
            }
            GUI.Label(new Rect(40,420,244,54),"按当前环境估算普通空柜。首日、英雄保底和世界事件会影响结果。",partySkin.hint);
            PartySkin.Fill(new Rect(40,482,244,1),PartySkin.Rule);
            GUI.Label(new Rect(38,493,246,31),$"展示 {b.exhibits.Count}/{b.Slots}    告示 {b.notices.Count(x=>x.last>Today)}/{b.Posts}",partySkin.strong);
            if(b.level<5)
            {
                GUI.Label(new Rect(36,529,252,29),"展示位 +1   上限 +25"+(b.level%2==0?"   告示位 +1":""),partySkin.center);
                if(partySkin.Button(new Rect(39,568,246,41),$"升级看板    {b.UpgradePrice:N0} 金币",true))
                    boardHint=b.Upgrade(ref gold)?"已升级。现有充能保持不变。":"金币不足";
            }
            else GUI.Label(new Rect(39,561,246,40),"看板已满级",partySkin.strong);
            partySkin.Panel(new Rect(316,65,824,529),true);
            if(boardTab==0) DrawShopSigns(b);
            else if(boardTab==1) DrawShopExhibits(b);
            else DrawShopNotices(b);
            GUI.Label(new Rect(332,598,800,44),string.IsNullOrEmpty(boardHint)?
                "调整影响后续来访。已生成的委托不会被改写。":boardHint,partySkin.body);
        }
        finally {GUI.EndGroup();}
    }

    private void DrawShopSigns(ShopBoard b)
    {
        int wait=b.nextSignDay-Today;
        GUI.Label(new Rect(336,77,770,30),wait>0?$"更换冷却中  ·  第 {b.nextSignDay} 回合可再次更换":"选择一种招牌，免费更换，冷却 3 回合。",partySkin.body);
        for(int i=0;i<ShopBoard.Signs.Length;i++)
        {
            int x=333+i%3*264,y=113+i/3*118;
            var sign=(ShopSign)i;
            var card=new Rect(x,y,254,109);
            bool active=b.sign==sign;
            partySkin.Tile(card,active,wait<=0 && card.Contains(Event.current.mousePosition));
            GUI.Label(new Rect(x+8,y+7,238,29),sign+(active?"  ·  当前":""),partySkin.strong);
            GUI.Label(new Rect(x+13,y+39,228,61),ShopBoard.Signs[i],partySkin.body);
            if(!active && wait<=0 && GUI.Button(card,GUIContent.none,GUIStyle.none) && b.Change(sign,Today))
                boardHint="已悬挂"+sign+"，下次刷新访客时生效。";
        }
    }

    private void DrawShopExhibits(ShopBoard b)
    {
        GUI.Label(new Rect(336,76,780,32),"展品暂离仓库，点击取下。品质提高吸引力，同款仅计最强两件，第二件按 30% 计。",partySkin.body);
        for(int i=0;i<6;i++)
        {
            var r=new Rect(334+i*132,113,122,125);
            partySkin.Tile(r,i<b.exhibits.Count,r.Contains(Event.current.mousePosition));
            if(i>=b.exhibits.Count)
            {
                GUI.Label(r,i>=b.Slots?"未解锁":"空展位",partySkin.center);
                continue;
            }
            var gear=b.exhibits[i];
            inventory.DrawEquipmentSlot(partySkin,new Rect(r.x+23,r.y+7,76,76),gear,RequestEquipmentIcon(gear));
            GUI.Label(new Rect(r.x+3,r.y+88,116,30),gear.displayName,partySkin.center);
            if(r.Contains(Event.current.mousePosition)) craftTip=gear.DecoratedName+"\n"+gear.traits.Label+"    同款权重 +"+b.GearAppeal(EquipmentRegistry.Find(gear.definitionId),KnownTraits(gear.definitionId))+"%    点击取下";
            if(GUI.Button(r,GUIContent.none,GUIStyle.none))
            {
                if(b.Return(inventory,gear)) boardHint="已取下 "+gear.displayName+"。仓库不足时转入待领取。";
                return;
            }
        }
        GUI.Label(new Rect(338,247,776,28),"基地仓库   ·   点击展出自己制造、未锁定且完好的装备",partySkin.strong);
        var items=inventory.GetItems().Where(i=>i.quantity==1 && i.equipment is {playerCrafted:true,isBroken:false,isLocked:false})
            .OrderByDescending(i=>i.equipment.quality).ThenByDescending(i=>i.equipment.rank).ToArray();
        if(items.Length==0) GUI.Label(new Rect(342,358,760,52),"暂无符合条件的自制装备。",partySkin.center);
        boardScroll=GUI.BeginScrollView(new Rect(332,283,794,295),boardScroll,new Rect(0,0,770,Math.Max(292,(items.Length+2)/3*81)));
        try
        {
            for(int i=0;i<items.Length;i++)
            {
                var gear=items[i].equipment;
                var r=new Rect(1+i%3*256,i/3*81,250,76);
                if(r.yMax<boardScroll.y || r.y>boardScroll.y+295) continue;
                partySkin.Tile(r,false,r.Contains(Event.current.mousePosition));
                inventory.DrawEquipmentSlot(partySkin,new Rect(r.x+6,r.y+7,62,62),gear,RequestEquipmentIcon(gear));
                GUI.Label(new Rect(r.x+77,r.y+7,168,29),gear.displayName,partySkin.body);
                GUI.Label(new Rect(r.x+77,r.y+38,170,28),gear.rank+"阶 · "+gear.traits.Label,partySkin.hint);
                if(GUI.Button(r,GUIContent.none,GUIStyle.none))
                {
                    boardHint=b.Exhibit(inventory,items[i])?"已展出 "+gear.displayName:"展位已满或装备不可用。";
                    return;
                }
            }
        }
        finally {GUI.EndScrollView();}
    }

    private void DrawShopNotices(ShopBoard b)
    {
        GUI.Label(new Rect(338,79,398,34),"发布后下回合起生效，到期腾出栏位。",partySkin.body);
        for(int i=1;i<=3;i++)
            if(partySkin.Button(new Rect(763+117*(i-1),78,108,33),i+" 级",noticeRank==i)) noticeRank=i;
        var upcoming=b.notices.Where(x=>x.last>Today).ToList();
        for(int i=0;i<b.Posts;i++)
        {
            var slot=new Rect(334+i*264,124,253,52);
            partySkin.Tile(slot,i<upcoming.Count,false);
            if(i>=upcoming.Count) GUI.Label(slot,"空告示栏",partySkin.center);
            else
            {
                var n=upcoming[i];
                GUI.Label(slot,$"{n.kind} {n.rank}级  ·  剩 {n.last-Today} 回合",partySkin.center);
                if(slot.Contains(Event.current.mousePosition)) craftTip=ShopBoard.Effect(n.kind,n.rank);
            }
        }
        boardScroll=GUI.BeginScrollView(new Rect(333,188,797,389),boardScroll,new Rect(0,0,771,8*97));
        try
        {
            foreach(ShopNotice kind in Enum.GetValues(typeof(ShopNotice)))
            {
                int i=(int)kind,x=i%2*386,y=i/2*97;
                int price=ShopBoard.Fee(kind,noticeRank);
                var r=new Rect(x,y,378,91);
                bool current=upcoming.Any(n=>n.kind==kind);
                partySkin.Tile(r,current,false);
                GUI.Label(new Rect(x+13,y+8,180,31),kind+" · "+ShopBoard.Days(kind)+" 回合",partySkin.section);
                GUI.Label(new Rect(x+13,y+42,351,42),ShopBoard.Effect(kind,noticeRank),partySkin.body);
                if(current) GUI.Label(new Rect(x+211,y+8,154,35),"已发布",partySkin.strong);
                else if(partySkin.Button(new Rect(x+211,y+8,154,35),$"发布  {price} 金币"))
                {
                    boardHint=b.Post(kind,noticeRank,Today,ref gold)?$"已发布 {noticeRank} 级{kind}，第 {Today+1} 回合生效。":
                        gold<price?"金币不足":"没有空告示栏。";
                    return;
                }
            }
        }
        finally {GUI.EndScrollView();}
    }
}
