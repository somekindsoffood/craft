using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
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
        LedgerList(new Rect(0,0,left,h),"行会代表   ·   "+reps.Count);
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
        DrawGuildCabinet(new Rect(18,88,w-36,h-158));
        HallGlyph(new Rect(28,h-58,46,46),Seal.Time);
        var issuer=office;
        int day=guilds.day;
        if(issuer.closed>=0)
            GUI.Label(new Rect(84,h-58,w-120,46),$"势力已灭亡，剩余 {issuer.closed+30-day} 天清算期。",partySkin.body);
        else
        {
            GUI.Label(new Rect(84,h-58,165,46),$"{7-day%7} 天后补货",partySkin.section);
            DrawGuildSymbol(new Rect(229,h-60,47,47),GuildSymbol.Scroll);
            GUI.Label(new Rect(287,h-58,w-702,46),$"{issuer.SealName} ×{inventory.GetQuantity(issuer.Seal)}",partySkin.section);
            bool canBuy = !issuer.boughtSeal && issuer.credit>=60;
            if(PactButton(new Rect(w-411,h-57,212,43),issuer.boughtSeal ? "本期已兑换刷新卷" : "      60  兑换刷新卷",
                canBuy,false))
                AskGuild("消耗 60 贡献兑换 1 张"+issuer.SealName+"。每个自然补货期仅限一次。",()=>
                    issuer.BuySeal(inventory) ? "刷新卷已入库。" : "无法兑换。");
            if(!issuer.boughtSeal) DrawGuildCoin(new Rect(w-382,h-50,29,29));
            if(PactButton(new Rect(w-181,h-57,159,43),"    用卷刷新供应",inventory.HasItem(issuer.Seal)))
                AskGuild($"消耗 1 张{issuer.SealName}，替换本组织全部兑换货品。自然补货日期不变。",()=>
                    issuer.Reroll(inventory,guilds.rng) ? "已刷新贡献供应。" : "无法刷新。");
            DrawGuildSymbol(new Rect(w-165,h-48,24,24),GuildSymbol.Refresh);
        }
        GUI.EndGroup();
    }

    private void DrawGuildCabinet(Rect area)
    {
        var cabinet=DrawShelves(area,(int)office.kind);
        for (int i=0;i<12;i++)
        {
            var rect=GuildCell(cabinet,i);
            var art=InventorySystem.SlotGrid.Art(rect);
            bool over=GUI.enabled && rect.Contains(Event.current.mousePosition);
            if (i>=office.Slots)
            {
                int unlock=office.OpenAt(i);
                Color previous=GUI.color;
                GUI.color*=new Color(1,1,1,over ? 1f : .63f);
                DrawGuildSymbol(AtCenter(art.center,38,38),GuildSymbol.Lock);
                GUI.color=previous;
                partySkin.ItemCaption(rect,GuildOffice.Ranks[unlock]+"解锁",true);
                if(over) guildTip=$"声望达到 {GuildOffice.Thresholds[unlock]}（{GuildOffice.Ranks[unlock]}）后解锁。";
                continue;
            }

            if(i>=office.lots.Count) continue;
            var lot=office.lots[i];
            if(lot.goods.Count==0 || lot.OwnedPlan(inventory)) continue;
            int chance=office.ModuleChance(i);
            string module=chance>0?$"\n额外获得工艺模块的概率 {chance}%":"";
            if(over)
            {
                string grade=GuildOffice.Quality(i) switch {1=>"稀有",2=>"特供",_=>"常规"};
                guildTip=grade+(lot.secondary ? " · 次供" : " · 主供")+
                    (lot.sold ? " · 已兑换" : $" · {lot.price:N0} 贡献")+"\n"+Bundle(lot)+module;
            }
            if(!lot.sold && GUI.Button(rect,GUIContent.none,GUIStyle.none))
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
            if(Event.current.type!=EventType.Repaint) continue;
            var old=GUI.color;
            if(lot.sold) GUI.color*=new Color(1,1,1,.38f);
            else if(over) GUI.color*=new Color(1.16f,1.16f,1.16f,1);
            DrawShelfGoods(rect,art,lot,true);
            GUI.color=old;
            if(lot.sold) partySkin.OutlinedValue(art.center,22,"已兑换",CountdownInk);
            else
            {
                var quote=new Rect(art.xMax-70,art.center.y-26,70,art.height);
                ItemPrice(quote,lot.price.ToString("N0"),contribution:true);
            }
        }
    }

    private void DrawShelfGoods(Rect cell,Rect art,GuildLot lot,bool onShelf)
    {
        // 货柜把贡献价格和数量放在商品右边，访客商品仍使用完整的背包格。
        var picture=art;
        if(onShelf) picture.xMax-=62;
        var first=lot.goods[0];
        string name=first.equipment?.displayName ?? ManaShard.Find(first.item?.definitionId)?.AffinityLabel ?? first.displayName;
        if(lot.goods.Count==1 || lot.goods.All(x=>x.item?.definitionId==first.item?.definitionId))
            inventory.DrawStockItem(partySkin,picture,first,showAmount:false,caption:false,background:!onShelf);
        else
        {
            name=lot.product==GuildProduct.Kit ? "精锻材料包" : lot.product==GuildProduct.Rune ? "同倾向残片组" : name+"等";
            int visible=Mathf.Min(3,lot.goods.Count);
            float side=Mathf.Min(picture.height*.58f,picture.width/(1+(visible-1)*.54f));
            for(int j=0;j<visible;j++)
            {
                float dx=(j-(visible-1)*.5f)*side*.54f;
                GuildIcon(AtCenter(picture.center+new Vector2(dx,Mathf.Abs(dx)*.18f),side,side),lot.goods[j]);
            }
            var needed=lot.goods.FirstOrDefault(x=>x.item!=null && demand.Contains(x.item.definitionId));
            if(needed!=null) DemandMark(picture,needed.item.definitionId);
        }
        int count=lot.goods.Sum(x=>x.quantity);
        if(count>1 || first.item?.IsStackable==true)
        {
            if(onShelf) art.yMax=art.center.y+29;
            partySkin.StackCount(art,onShelf ? "×"+count : count.ToString());
        }
        partySkin.ItemCaption(cell,name,onShelf);
    }
}
