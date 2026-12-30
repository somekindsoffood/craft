using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private GUIStyle shelfPrice, shelfCaption, shelfLegend;

    private void DrawGuildSeal(Rect rect,GuildOffice origin)
    {
        QuestArt.Seal(rect,origin.kind);
        if(origin.lord!=null)
            DrawFactionBanner(new Rect(rect.xMax-rect.width*.36f,rect.center.y,rect.width*.37f,rect.height*.56f),origin.lord);
    }

    private void DrawContribution(float w,float h)
    {
        var reps=LocalOffices.Where(g=>g.CanExchange(BuildingDay)).ToList();
        if(!reps.Contains(office)) SelectOffice(reps[0],1);
        const float left=343, stride=105;
        RoomPanel(new Rect(0,0,left,h));
        GUI.Label(new Rect(0,5,left,36),"行会代表   ·   "+reps.Count,partySkin.strong);
        PartySkin.Fill(new Rect(12,39,left-24,1),PartySkin.Rule);
        float width=left-16-(stride*reps.Count>h-54 ? 20 : 0);
        portraitScroll=GUI.BeginScrollView(new Rect(8,44,left-16,h-54),portraitScroll,new Rect(0,0,width,stride*reps.Count));
        for(int i=0;i<reps.Count;i++)
        {
            var g=reps[i];
            var cell=new Rect(0,i*stride,width,stride-6);
            bool selected=g==office;
            bool over=GUI.enabled && cell.Contains(Event.current.mousePosition);
            partySkin.ChoiceFrame(cell,selected,over);
            DrawOfficer(new Rect(6,cell.y+3,93,93),g);
            var text=selected ? partySkin.onJade : partySkin.strong;
            GUI.Label(new Rect(100,cell.y+8,width-107,29),g.Name,text);
            GUI.Label(new Rect(100,cell.y+37,width-107,22),g.closed>=0 ? "清算中" : GuildOffice.Ranks[g.Level]+"   ·   "+GuildOfficers[(int)g.kind],
                selected ? partySkin.level : partySkin.caption);
            DrawGuildCoin(new Rect(112,cell.y+64,25,25));
            GUI.Label(new Rect(142,cell.y+61,width-158,29),g.credit.ToString("N0"),text);
            if(GUI.Button(cell,GUIContent.none,GUIStyle.none)) VisitGuildCounter(g);
        }
        GUI.EndScrollView();

        w-=left+10;
        RoomPanel(new Rect(left+10,0,w,h));
        GUI.BeginGroup(new Rect(left+10,0,w,h));
        DrawOfficer(new Rect(22,4,78,78),office);
        GUI.Label(new Rect(115,11,w-335,32),office.Name+"   ·   兑换柜台",partySkin.heading);
        HallGlyph(new Rect(116,44,26,26),Seal.Standing);
        GUI.Label(new Rect(148,44,w-370,25),$"{GuildOffice.Ranks[office.Level]}   ·   声望 {office.Fame} / {GuildOffice.Thresholds[office.Level+1]}",partySkin.body);
        if(PactButton(new Rect(w-188,22,159,43),"声望特权",office.closed<0,false))
        {
            showGuildPrivileges=true;
            guildMessage=null;
        }
        PartySkin.Fill(new Rect(18,86,w-36,1),PartySkin.Rule);
        DrawGuildCabinet(new Rect(18,97,w-36,h-196));
        PartySkin.Fill(new Rect(18,h-89,w-36,1),PartySkin.Rule);
        HallGlyph(new Rect(28,h-70,46,46),Seal.Time);
        var issuer=office;
        int day=guilds.day;
        if(issuer.closed>=0)
            GUI.Label(new Rect(84,h-70,w-120,46),$"势力已灭亡，剩余 {issuer.closed+30-day} 天清算期。",partySkin.body);
        else
        {
            GUI.Label(new Rect(84,h-70,165,46),$"{7-day%7} 天后补货",partySkin.section);
            DrawGuildSymbol(new Rect(229,h-72,47,47),GuildSymbol.Scroll);
            GUI.Label(new Rect(287,h-70,w-702,46),$"{issuer.SealName} ×{inventory.GetQuantity(issuer.Seal)}",partySkin.section);
            bool canBuy = !issuer.boughtSeal && issuer.credit>=60;
            if(PactButton(new Rect(w-411,h-69,212,43),issuer.boughtSeal ? "本期已兑换刷新卷" : "      60  兑换刷新卷",
                canBuy,false))
                AskGuild("消耗 60 贡献兑换 1 张"+issuer.SealName+"。每个自然补货期仅限一次。",()=>
                    issuer.BuySeal(inventory) ? "刷新卷已入库。" : "无法兑换。");
            if(!issuer.boughtSeal) DrawGuildCoin(new Rect(w-382,h-62,29,29));
            if(PactButton(new Rect(w-181,h-69,159,43),"    用卷刷新供应",inventory.HasItem(issuer.Seal)))
                AskGuild($"消耗 1 张{issuer.SealName}，替换本组织全部兑换货品。自然补货日期不变。",()=>
                    issuer.Reroll(inventory,guilds.rng) ? "已刷新贡献供应。" : "无法刷新。");
            DrawGuildSymbol(new Rect(w-165,h-60,24,24),GuildSymbol.Refresh);
        }
        GUI.EndGroup();
    }

    private void DrawGuildCabinet(Rect area)
    {
        shelfPrice ??= PartySkin.Label(17,new Color32(255,215,126,255),true);
        shelfCaption ??= PartySkin.Label(13,Color.white,true,true);
        shelfLegend ??= PartySkin.Label(14,new Color32(240,227,192,255),true,true);
        int kind=(int)office.kind;
        var cabinet=DrawShelves(area,kind);
        for (int i=0;i<12;i++)
        {
            var rect=GuildCell(cabinet,i);
            bool over=GUI.enabled && rect.Contains(Event.current.mousePosition);
            var plaque=AtCenter(new Vector2(rect.center.x,rect.yMax-25),99,29);
            if (i>=office.Slots)
            {
                int unlock=office.OpenAt(i);
                Color previous=GUI.color;
                GUI.color*=new Color(1,1,1,over ? 1f : .63f);
                DrawGuildSymbol(AtCenter(new Vector2(rect.center.x,rect.center.y-13),38,38),GuildSymbol.Lock);
                GUI.color=previous;
                GUI.Label(plaque,GuildOffice.Ranks[unlock]+"解锁",shelfLegend);
                if(over) guildTip=$"声望达到 {GuildOffice.Thresholds[unlock]}（{GuildOffice.Ranks[unlock]}）后解锁。";
                continue;
            }

            var lot=office.lots[i];
            bool known=lot.OwnedPlan(inventory);
            int chance=office.ModuleChance(i);
            string module=chance>0?$"\n额外获得工艺模块的概率 {chance}%":"";
            if(over)
            {
                string grade=GuildOffice.Quality(i) switch {1=>"稀有",2=>"特供",_=>"常规"};
                guildTip=grade+(lot.secondary ? " · 次供" : " · 主供")+
                    (lot.sold ? " · 已兑换" : known ? " · 已获得" : $" · {lot.price:N0} 贡献")+"\n"+Bundle(lot)+module;
            }
            if(!lot.sold && !known && GUI.Button(rect,GUIContent.none,GUIStyle.none))
            {
                var issuer=office;
                AskGuild($"消耗 {lot.price:N0} 贡献，领取以下物品\n"+Bundle(lot)+module,
                    ()=>
                    {
                        bool wasAvailable = !lot.sold;
                        var message = issuer.Exchange(lot,BuildingDay,inventory,craftBlessing,guilds.rng);
                        if (wasAvailable && lot.sold) PracticeAction(PracticeEvent.Exchange);
                        return message;
                    });
            }
            bool available = !lot.sold && !known;
            if (over && available) PartySkin.Fill(PartySkin.Inset(rect,3),new Color(1,.88f,.55f,.12f),8);
            var old=GUI.color;
            if(!available) GUI.color*=new Color(1,1,1,.38f);
            DrawShelfGoods(rect,lot,over && available);
            GUI.color=old;
            if(!available)
            {
                GUI.Label(plaque,lot.sold ? "已兑换" : "已获得",shelfLegend);
                continue;
            }
            string cost=lot.price.ToString("N0");
            float width=shelfPrice.CalcSize(new GUIContent(cost)).x;
            float left=plaque.center.x-(width+31)/2;
            DrawGuildCoin(new Rect(left,plaque.center.y-13,26,26));
            GUI.Label(new Rect(left+31,plaque.y,width+3,plaque.height),cost,shelfPrice);
        }
    }

    private void DrawShelfGoods(Rect cell,GuildLot lot,bool hover)
    {
        if (Event.current.type!=EventType.Repaint) return;
        var first=lot.goods[0];
        var light=PartySkin.QualityLight(first);
        float scale=Mathf.Min(cell.width/172, (cell.height-33)/68);
        var center=new Vector2(cell.center.x,cell.center.y-17);
        // 背包同色的柔光与品质字样，物品轮廓周围保持透明。
        var old=GUI.color;
        partySkin.Glow(center,(hover ? 101 : 88)*scale,light);
        int visible=Mathf.Min(3,lot.goods.Count);
        float size=((visible==1 ? 62 : 42)+(hover ? 4 : 0))*scale;
        for(int j=0;j<visible;j++)
        {
            float dx=(j-(visible-1)*.5f)*27*scale;
            var icon=new Rect(center.x+dx-size/2,center.y-size/2+Mathf.Abs(dx)*.17f,size,size);
            var goods=lot.goods[j];
            if(lot.product is GuildProduct.Plan or GuildProduct.GemPlan &&
                inventory.TryDrawItemIcon(icon,goods.item?.definitionId,false)) continue;
            GuildIcon(icon,goods);
        }

        // 多件套装的物品会相互遮挡，整组另标出所需材料。
        if(lot.goods.Count>visible)
        {
            var needed=lot.goods.Skip(visible).FirstOrDefault(x=>x.item!=null && (taskMaterials.Contains(x.item.definitionId) || demand.Contains(x.item.definitionId)));
            if(needed!=null) DemandMark(cell,needed.item.definitionId);
        }
        int rank=first.equipment?.rank ?? first.item.rank;
        string info=first.equipment?.QualityLabel ??
            (InventorySystem.IsMaterial(first.item.type) ? first.item.QualityLabel : "");
        if(lot.goods.Count>1) info=lot.goods.Count+"项";
        else if(lot.product is GuildProduct.Plan or GuildProduct.GemPlan) info="图纸";
        else if(lot.product==GuildProduct.Rune) info=first.item.runeAttributes.magic+"魔";
        else if(lot.product==GuildProduct.Chest) info=TreasureChest.SizeLabel(first.item.definitionId);
        var right=new Rect(cell.xMax-58,center.y-21,52,22);
        GUI.Label(new Rect(cell.x+8,center.y-11,47,22),rank+"阶",shelfCaption);
        GUI.color=old*Color.Lerp(light,Color.white,.4f);
        GUI.Label(right,info,shelfCaption);
        GUI.color=old;
        GUI.Label(new Rect(right.x,center.y+1,52,22),"×"+lot.goods.Sum(x=>x.quantity),shelfCaption);
    }
}
