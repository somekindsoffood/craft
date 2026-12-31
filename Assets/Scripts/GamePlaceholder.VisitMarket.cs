using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Offer=AdventureSite.Offer;

public sealed partial class GamePlaceholder
{
    // 事件复用城市交易区的画布、格子和筛选，但货单、报价和工匠点只走本次到访。
    private readonly TradeFilter visitBagFilter=new(),visitGoodsFilter=new();
    private readonly TradeSelection<InventoryItem> visitSales=new();
    private readonly TradeSelection<Offer> visitBuys=new();
    private InventoryItem visitSale=>visitSales.current;
    private Offer visitPurchase=>visitBuys.current;
    private int visitBagPage;
    private void ResetVisitMarket()
    {
        openTradeFilter=null;
        visitBagFilter.Reset();
        visitGoodsFilter.Reset();
        visitBagPage=visitShelfPage=0;
        tradeMenuSide=0;
        visitSales.Clear();
        visitBuys.Clear();
        visitBuyCount=1;
    }

    private void DrawSiteMarket(Rect rect,WorldLocation location,DistrictIncident visit)
    {
        var site=location.site;
        TradePanels(rect,out var left,out var right);
        float y=rect.yMax-46;
        var icon=new Rect(rect.x+20,y,36,36);
        SitePortrait(icon,location);
        if(icon.Contains(Event.current.mousePosition)) craftTip=site.Description;
        string time=visit==null ? SiteStatus(site) : $"剩余 {visit.until-Today} 回合";
        GUI.Label(new Rect(icon.xMax+6,y,282,36),$"{visit?.name??site.Name}  ·  {site.marketStage} 阶  ·  {time}",siteText);
        float x=icon.xMax+288;
        if(visit!=null)
        {
            PointOrb(x,y+7,CanUseVisit(site)?CraftBlue:PartySkin.Ink);
            GUI.Label(new Rect(x+28,y,115,36),visit.lastDay>0 ? "已付工匠点" :
                CanUseVisit(site) ? "首次成交 ×1" : "工匠点不足",siteCaption);
            x+=142;
        }
        GUI.Label(new Rect(x,y,rect.xMax-x-285,36),siteNotice??site.Description,siteCaption);
        GoldBalance(new Rect(rect.xMax-191,y,178,36));
        if(partySkin.Button(new Rect(rect.xMax-278,y,74,35),"返回"))
        {
            if(visit==null) CloseSite(); else ClearResponseSelection();
            return;
        }
        if(activeTeam.encounter!=null)
        {
            if(partySkin.Button(AtCenter(rect.center,150,42),"查看战斗")) OpenBattleView(activeTeam.encounter);
            return;
        }

        if(openTradeFilter!=null && Event.current.type==EventType.MouseDown) TradeFilterPopup();
        EquipmentItem preview=null;
        bool? menu=TradeMenuInput();
        if(menu==false) {visitSales.Clear();visitBuys.Clear();}
        var stock=DrawVisitBag(left,site,ref preview,out int bagSize,menu==true && site.BuysItems);
        if(site.BuysItems) DrawBuyerRequests(right,site,stock,bagSize);
        else DrawVisitOffers(right,site,ref preview,menu==true);
        if(openTradeFilter!=null)
        {
            if(Event.current.type==EventType.Repaint) TradeFilterPopup();
        }
        else if(tradeMenuSide!=0)
        {
            int count=site.BuysItems?visitSales.chosen.Count:visitBuys.chosen.Count;
            if(count==0) tradeMenuSide=0;
            else if(site.BuysItems) TradePopup(rect,"出售",count,SaleTotal(site));
            else if(site.kind==SiteKind.Exchange) TradePopup(rect,"兑换",count,null);
            else TradePopup(rect,"购买",count,VisitTotal());
        }
        else if(preview!=null) partySkin.DrawEquipmentTip(preview,rect,GetItemIcon);
    }

    private List<InventoryItem> DrawVisitBag(Rect panel,AdventureSite site,ref EquipmentItem preview,out int pageSize,bool execute)
    {
        var f=visitBagFilter;
        var r=TradePane(panel,f,site.BuysItems?"可售装备":TeamBag==inventory?"基地仓库":"我的背包");
        bool Visible(InventoryItem i)
        {
            if(site.BuysItems && site.Quote(i)<=0) return false;
            if(f.available && !site.BuysItems && !site.offers.Any(o=>!o.sold &&
                (i.equipment!=null ? o.item?.equipment?.definitionId==i.equipment.definitionId :
                i.item!=null && (o.payment?.id==i.item.definitionId || o.item?.item?.definitionId==i.item.definitionId)))) return false;
            return f.Accepts(InventorySystem.CategoryOf(i),StockRank(i),StockGrade(i),StockName(i),i.equipment?.category??i.item?.TypeLabel);
        }
        var stock=f.Order(TeamBag.GetItems().Where(Visible),StockName,StockGrade,StockRank,
            i=>site.BuysItems?site.Quote(i):CalculateSellPrice(i));
        visitSales.Trim(stock);
        var grid=TradeGrid(r,out float bottom);
        pageSize=grid.Count;
        TradePager(r,Mathf.Max(1,(stock.Count+grid.Count-1)/grid.Count),ref visitBagPage);
        for(int i=0;i<grid.Count;i++)
        {
            var cell=grid.Cell(i/grid.columns,i%grid.columns);
            int index=i+visitBagPage*grid.Count;
            var item=index<stock.Count ? stock[index] : null;
            var art=InventorySystem.SlotGrid.Art(cell);
            bool hover=art.Contains(Event.current.mousePosition);
            bool selected=item!=null && visitSales.chosen.Contains(item);
            partySkin.Tile(art,selected,hover);
            if(hover && GUI.enabled && Event.current.type==EventType.MouseDown && Event.current.button<=1)
            {
                if(site.BuysItems)
                {
                    execute=TradeClick(stock,visitSales,item,true);
                    if(visitSales.chosen.Count>site.RemainingOrders)
                    {
                        visitSales.Trim(stock.Where(visitSales.chosen.Contains).Take(site.RemainingOrders).ToList());
                    }
                }
                else
                {
                    visitSales.Pick(stock,item,false,false);
                    Event.current.Use();
                }
                siteNotice=null;
            }
            if(item==null) continue;
            DrawStockArt(TeamBag,cell,item,selected,site.BuysItems ? site.Quote(item) : null);
            if(hover)
            {
                preview=item.equipment;
                if(item.item!=null) craftTip=Describe(item,item.quantity);
            }
        }
        float top=TradeDivider(r,bottom);
        if(visitSale==null)
            GUI.Label(new Rect(r.x+12,top,r.width-24,40),stock.Count==0?"没有符合条件的物品。":
                site.BuysItems?"选择一件背包物品出售。":"选择物品查看详情。",smallStyle);
        else if(!site.BuysItems)
            GUI.Label(new Rect(r.x+12,top,r.width-24,168),Describe(visitSale,visitSale.quantity),partySkin.body);
        else
        {
            int count=visitSales.chosen.Count;
            if(count>1)
            {
                GUI.Label(new Rect(r.x+12,top,r.width-24,30),$"已选 {count} 件 · 最多出售 {site.RemainingOrders} 件",labelStyle);
                execute|=TradeButton(new Rect(r.x+12,top+36,220,36),"批量出售",SaleTotal(site));
            }
            else
            {
                DrawVisitDetails(r,top,null,visitSale);
                execute|=TradeButton(new Rect(r.x+12,top+132,190,34),"出售",site.Quote(visitSale));
            }
            if(execute)
            {
                int before=gold,sold=0;
                foreach(var i in stock.Where(visitSales.chosen.Contains))
                {
                    if(site.RemainingOrders<=0 || !TradeAtVisit(site,null,i,true)) break;
                    sold++;
                    visitSales.chosen.Remove(i);
                }
                if(count>1 && sold>0) siteNotice=$"卖出 {sold}/{count} 件，获得 {gold-before:N0} 金币";
                var left=TeamBag.GetItems();
                stock.RemoveAll(i=>site.Quote(i)<=0 || !left.Contains(i));
                visitSales.Trim(stock);
            }
        }
        return stock;
    }

    private int SaleTotal(AdventureSite site) => visitSales.chosen.Sum(site.Quote);

    private void DrawBuyerRequests(Rect panel,AdventureSite site,List<InventoryItem> stock,int pageSize)
    {
        var f=visitGoodsFilter;
        var r=TradePane(panel,f,"收购清单");
        var grid=TradeGrid(r,out float bottom);
        var best=stock.Where(i=>site.Quote(i)>0 && f.Accepts(InventoryCategory.Equipment,StockRank(i),StockGrade(i),StockName(i),i.equipment.category))
            .GroupBy(i=>i.equipment.category).ToDictionary(g=>g.Key,g=>g.OrderByDescending(site.Quote).First());
        var requests=f.Order(site.wanted.Where(c=>best.ContainsKey(c) ||
            (!f.available && f.ranks==0 && f.grades==0 && f.Accepts(InventoryCategory.Equipment,0,0,c,c))),
            c=>c,c=>best.TryGetValue(c,out var item)?StockGrade(item):0,
            c=>best.TryGetValue(c,out var item)?StockRank(item):0,c=>best.TryGetValue(c,out var item)?site.Quote(item):0);
        TradePager(r,Mathf.Max(1,(requests.Count+grid.Count-1)/grid.Count),ref visitShelfPage);
        for(int i=0;i<grid.Count;i++)
        {
            var cell=grid.Cell(i/grid.columns,i%grid.columns);
            int index=visitShelfPage*grid.Count+i;
            var art=InventorySystem.SlotGrid.Art(cell);
            bool hover=art.Contains(Event.current.mousePosition);
            if(index>=requests.Count) { partySkin.Tile(art,false,false);continue; }
            var category=requests[index];
            bool selected=visitSales.chosen.Any(i=>i.equipment.category==category);
            partySkin.Tile(art,selected,hover);
            if(best.TryGetValue(category,out var gear))
            {
                DrawStockArt(TeamBag,cell,gear,selected,site.Quote(gear));
                if(GUI.Button(art,GUIContent.none,GUIStyle.none))
                {
                    visitSales.Pick(stock,gear,false,false);
                    visitBagPage=stock.IndexOf(gear)/pageSize;
                    siteNotice=null;
                }
            }
            else
            {
                DrawResource(PartySkin.Inset(art,5),EquipmentRegistry.Definitions.First(d=>d.category==category).id);
                partySkin.ItemCaption(cell,category);
            }
            if(hover) craftTip=category+(gear==null?" · 暂无可售装备":" · 点击选中该类报价最高的装备");
        }
        float top=TradeDivider(r,bottom);
        GUI.Label(new Rect(r.x+12,top,r.width-24,30),$"收购价 {site.CaravanRate}%   ·   剩余 {site.RemainingOrders} 件",labelStyle);
        GUI.Label(new Rect(r.x+12,top+35,r.width-24,42),site.RemainingOrders>0?
            "选择收购类别，可定位到背包内该类报价最高的装备。":"本次收购已结束。",smallStyle);
    }

    private bool VisitAffordable(Offer o) => !o.sold && !o.Owned(TeamBag) && o.Cost(1)<=gold &&
        (o.payment==null || TeamBag.GetQuantity(o.payment.id,ItemQuality.Normal)>=3);

    private List<Offer> VisitOffers(AdventureSite site)
    {
        var f=visitGoodsFilter;
        string Name(Offer o)=>o.blueprint?.name??o.Part?.Name??StockName(o.item);
        int Rank(Offer o)=>o.blueprint?.rank??o.Part?.tier??StockRank(o.item);
        int Grade(Offer o)=>o.item==null?(int)ItemQuality.None:StockGrade(o.item);
        bool Visible(Offer o)
        {
            if(o.blueprint!=null && o.Owned(TeamBag)) return false;
            if(f.basic && (o.item?.item==null || !CitySupply.Basic(o.item.item.type))) return false;
            if(f.available && !VisitAffordable(o)) return false;
            var kind=o.item==null ? InventoryCategory.Special : InventorySystem.CategoryOf(o.item);
            return f.Accepts(kind,Rank(o),Grade(o),Name(o),o.item?.equipment?.category??o.item?.item?.TypeLabel??
                o.blueprint?.Label??SitePartLabel(o.Part,true));
        }
        return f.Order(site.offers.Where(Visible),Name,Grade,Rank,o=>o.price);
    }

    private int VisitTotal() => visitBuys.chosen.Count==1 ? visitPurchase.Cost(visitBuyCount) : visitBuys.chosen.Sum(o=>o.price);

    private void DrawVisitOffers(Rect panel,AdventureSite site,ref EquipmentItem preview,bool execute)
    {
        var r=TradePane(panel,visitGoodsFilter);
        var offers=VisitOffers(site);
        visitBuys.Trim(offers);
        if(visitPurchase!=null) visitBuyCount=Mathf.Clamp(visitBuyCount,1,visitPurchase.Units);
        var grid=TradeGrid(r,out float bottom);
        TradePager(r,Mathf.Max(1,(offers.Count+grid.Count-1)/grid.Count),ref visitShelfPage);
        for(int i=0;i<grid.Count;i++)
        {
            var cell=grid.Cell(i/grid.columns,i%grid.columns);
            int index=visitShelfPage*grid.Count+i;
            var art=InventorySystem.SlotGrid.Art(cell);
            bool hover=art.Contains(Event.current.mousePosition);
            if(index>=offers.Count) {partySkin.Tile(art,false,false);continue;}
            var o=offers[index];
            bool selected=visitBuys.chosen.Contains(o);
            bool dim=o.sold || o.Owned(TeamBag);
            partySkin.Tile(art,selected,hover);
            var old=GUI.color;
            if(dim) GUI.color*=new Color(1,1,1,.45f);
            double? price=dim || o.payment!=null ? null : o.Cost(1);
            if(o.item!=null) DrawStockArt(TeamBag,cell,o.item,selected,price,dim ? null : o.payment?.id);
            else
            {
                int rank=o.blueprint?.rank??o.Part.tier;
                string name=o.blueprint?.name??o.Part.Name;
                partySkin.DrawQuality(art,PartySkin.RankBackground(rank),name);
                if(o.Part is ForgePart part) DrawSitePartIcon(PartySkin.Inset(art,7),part);
                else DrawGoodsIcon(PartySkin.Inset(art,4),null,o.blueprint.listingId);
                partySkin.ItemCaption(cell,name);
                TradeDetails(cell,selected,price);
            }
            GUI.color=old;
            if(dim) partySkin.OutlinedValue(art.center,22,o.sold?"已成交":"已获得",CountdownInk);
            if(hover)
            {
                preview=o.item?.equipment;
                if(preview==null) craftTip=VisitTitle(o,o.item)+"\n"+VisitInfo(o,o.item);
            }
            if(GUI.enabled && hover && Event.current.type==EventType.MouseDown && Event.current.button<=1)
            {
                if(o!=visitPurchase) visitBuyCount=1;
                execute=TradeClick(offers,visitBuys,dim?null:o,false);
                visitBuys.chosen.RemoveWhere(x=>x.sold || x.Owned(TeamBag));
                siteNotice=null;
            }
        }
        float top=TradeDivider(r,bottom);
        var offer=visitPurchase;
        if(offer==null)
        {
            GUI.Label(new Rect(r.x+12,top,r.width-24,40),offers.Count==0?"没有符合条件的商品。":"Shift 多选 · Ctrl 快捷交易 · 右键批量操作",smallStyle);
            return;
        }
        if(visitBuys.chosen.Count>1)
        {
            int count=visitBuys.chosen.Count;
            GUI.Label(new Rect(r.x+12,top,r.width-24,30),$"已选 {count} 组 · 按顺序交易可容纳的商品",labelStyle);
            var action=new Rect(r.x+12,top+38,236,36);
            execute|=site.kind==SiteKind.Exchange ? partySkin.Button(action,"批量兑换",true) :
                TradeButton(action,"批量购买",VisitTotal());
            if(execute)
            {
                int before=gold,bought=0;
                foreach(var o in offers.Where(visitBuys.chosen.Contains))
                {
                    if(!TradeAtVisit(site,o,o.item,false,o.Units)) continue;
                    bought++;
                    visitBuys.chosen.Remove(o);
                }
                visitBuys.Trim(offers);
                visitBuyCount=1;
                if(bought>0) siteNotice=$"成交 {bought}/{count} 组"+(before==gold?"":$"，花费 {before-gold:N0} 金币");
            }
            return;
        }
        DrawVisitDetails(r,top,offer,offer.item);
        if(offer.sold || offer.Owned(TeamBag))
        {
            GUI.Label(new Rect(r.x+12,top+108,r.width-24,36),offer.sold?"已成交":"已获得",smallStyle);
            return;
        }
        bool swap=offer.payment!=null;
        float y=TradeBuyLine(r,top,swap?0:offer.Cost(visitBuyCount));
        if(AmountButtons(new Rect(r.x+143,y,r.width-155,34),offer.Units,ref visitBuyCount))
        {
            int max=TradeLimit(TeamBag,offer.item,offer.Units,offer.Cost);
            visitBuyCount=Mathf.Clamp(visitBuyCount,1,Mathf.Max(1,max));
            siteNotice=max==0?"金币或储物空间不足。":null;
        }
        if(swap) GUI.Label(new Rect(r.x+12,y-28,r.width-24,24),
            $"交付普通{offer.payment.displayName} ×3    已持有 {TeamBag.GetQuantity(offer.payment.id,ItemQuality.Normal)}",smallStyle);
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && CanUseVisit(site) && VisitAffordable(offer) && offer.Cost(visitBuyCount)<=gold;
        bool clicked=GUI.Button(new Rect(r.x+12,y,122,34),swap?"确认兑换":"购买",buttonStyle);
        GUI.enabled=enabled;
        if(!(clicked || execute) || !TradeAtVisit(site,offer,offer.item,false,visitBuyCount)) return;
        visitBuyCount=1;
        if(!offer.sold) return;
        int start=offers.IndexOf(offer)+1;
        var left=VisitOffers(site);
        var next=offers.Skip(start).Concat(offers.Take(start)).FirstOrDefault(o=>left.Contains(o) && !o.sold && !o.Owned(TeamBag));
        visitBuys.Pick(left,next,false,false);
        if(visitPurchase!=null) visitShelfPage=left.IndexOf(visitPurchase)/grid.Count;
    }

    private void DrawVisitDetails(Rect rect,float top,Offer offer,InventoryItem item)
    {
        GUI.Label(new Rect(rect.x+12,top+2,rect.width-24,22),VisitTitle(offer,item),labelStyle);
        GUI.Label(new Rect(rect.x+12,top+28,rect.width-24,70),VisitInfo(offer,item),partySkin.body);
    }

    private static string VisitTitle(Offer offer,InventoryItem item)
    {
        if(offer?.Part is ForgePart part) return part.Name+"   ·   "+SitePartLabel(part,true);
        if(offer?.blueprint is BlueprintOffer plan) return plan.name+"   ·   "+plan.Label;
        return item.displayName+"   ·   "+SiteItemType(item);
    }
    private string VisitInfo(Offer offer,InventoryItem item)
    {
        if(offer?.Part is ForgePart part)
            return (part.Main ? $"槽位 {part.slots}    日产能 {part.capacity:+0;-0;0}    " : "")+$"工匠 {part.Level} 级可装配\n"+part.text;
        if(offer?.blueprint is BlueprintOffer plan)
            return (plan.gem ? "" : EquipmentRegistry.Find(plan.id).category+" · "+BlueprintCatalog.For(plan.id).Label+"    ")+
                (offer.Owned(TeamBag) ? "已学习" : "购入后自动学习");
        return VisitDetails(item);
    }
}
