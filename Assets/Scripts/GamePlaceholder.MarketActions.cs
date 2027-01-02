using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private sealed class TradeSelection<T> where T:class
    {
        internal readonly HashSet<T> chosen=new();
        internal T current;
        internal void Pick(List<T> visible,T item,bool shift,bool context)
        {
            if (item==null) { Clear(); return; }
            if (context && chosen.Contains(item)) return;
            int anchor=visible.IndexOf(current), last=visible.IndexOf(item);
            if (!shift) chosen.Clear();
            if (shift && anchor>=0 && last>=0 && anchor!=last)
                for (int i=Math.Min(anchor,last);i<=Math.Max(anchor,last);i++) chosen.Add(visible[i]);
            else if (!chosen.Add(item)) chosen.Remove(item);
            current=chosen.Contains(item)?item:chosen.FirstOrDefault();
        }
        internal void Clear(){ chosen.Clear(); current=null; }
        internal void Trim(List<T> list)
        {
            chosen.RemoveWhere(x=>!list.Contains(x));
            if (current!=null && !chosen.Contains(current)) current=chosen.FirstOrDefault();
        }
    }
    private readonly TradeSelection<InventoryItem> tradeSales=new();
    private readonly TradeSelection<MarketGood> tradeBuys=new();
    private int tradeMenuSide, marketSlots=1;
    private Rect tradePopup;
    private InventorySystem lastTradeBag;
    private WorldLocation lastMarket;

    // 左键详情与右键批量菜单分开，市集和交易事件使用同一套定位及关闭规则。
    private int tradeInfoSide;
    private Vector2 tradePoint,tradeInfoScroll;
    private Rect tradeInfoBox;
    private GUIStyle tradeInfoText;

    private void OpenTradeInfo(bool sell)
    {
        tradeInfoSide=sell ? 1 : 2;
        tradePoint=Event.current.mousePosition;
        tradeInfoScroll=Vector2.zero;
        tradeInfoBox=default;
        tradeMenuSide=0;
        GUI.FocusControl(null);
    }

    private bool BeginTradeGrid()
    {
        bool enabled=GUI.enabled;
        var e=Event.current;
        if(tradeInfoSide==0 || !enabled) return enabled;
        bool inside=tradeInfoBox.Contains(e.mousePosition);
        if(!inside && e.type==EventType.MouseDown) tradeInfoSide=0;
        // 点击弹窗内的数量、确认和滚动条时，不能同时选中底下的格子。
        if(inside && (e.isMouse || e.type==EventType.ScrollWheel)) GUI.enabled=false;
        return enabled;
    }

    private bool TradeHover(Rect area) => GUI.enabled && area.Contains(Event.current.mousePosition) &&
        !(tradeInfoSide!=0 && tradeInfoBox.Contains(Event.current.mousePosition)) &&
        !(openTradeFilter!=null && tradeOptions.Contains(Event.current.mousePosition));

    private Rect TradeWindow(Rect bounds,string title,string details,EquipmentItem gear=null,bool action=true,bool amounts=false)
    {
        tradeInfoText??=new GUIStyle(partySkin.body) {wordWrap=true,alignment=TextAnchor.UpperLeft,richText=true};
        PartySkin.Tint(tradeInfoText,PartySkin.Ink);
        // 为底部的返回、余额和交易提示保留空间。
        bounds.yMax-=48;
        var summary=gear==null ? null : new PartySkin.EquipmentTip(partySkin,gear,GetItemIcon,InventorySystem.EquipmentDetailsHeld);
        var text=new GUIContent(details ?? "");
        float w=Mathf.Min(bounds.width-16,amounts?534:gear!=null?450:396);
        float inner=w-46;
        float gearHeight=summary?.TradeContents(new Rect(0,0,inner,0)) ?? 0;
        float textHeight=string.IsNullOrEmpty(details) ? 0 : Mathf.Ceil(tradeInfoText.CalcHeight(text,inner))+5;
        float textY=gearHeight+(gearHeight>0 && textHeight>0 ? 8 : 0);
        float full=textY+textHeight;
        float footer=action ? 60 : 13;
        float height=Mathf.Min(bounds.height-16,Mathf.Max(40,full)+45+footer);
        float x=tradePoint.x+10,y=tradePoint.y+8;
        if(x+w>bounds.xMax-8) x=tradePoint.x-w-10;
        if(y+height>bounds.yMax-8) y=tradePoint.y-height-8;
        x=Mathf.Clamp(x,bounds.x+8,bounds.xMax-w-8);
        y=Mathf.Clamp(y,bounds.y+8,bounds.yMax-height-8);
        var box=tradeInfoBox=new Rect(Mathf.Round(x),Mathf.Round(y),w,height);
        if(box.Contains(Event.current.mousePosition)) { craftTip=null;ItemKinds.ClearHover(); }
        partySkin.HoverPaper(box,true);
        GUI.Label(new Rect(box.x+14,box.y+4,w-58,28),title,partySkin.onJade);
        if(GUI.Button(new Rect(box.xMax-40,box.y+3,36,30),"×",partySkin.onJade)) tradeInfoSide=0;
        var body=new Rect(box.x+15,box.y+43,w-28,height-footer-43);
        bool scroll=full>body.height;
        if(scroll) tradeInfoScroll=GUI.BeginScrollView(body,tradeInfoScroll,new Rect(0,0,inner,full));
        else { tradeInfoScroll=Vector2.zero; GUI.BeginGroup(body); }
        if(Event.current.type==EventType.Repaint)
        {
            if(gearHeight>0) summary.TradeContents(new Rect(0,0,inner,gearHeight));
            if(textHeight>0) GUI.Label(new Rect(0,textY,inner,textHeight),text,tradeInfoText);
        }
        if(scroll) GUI.EndScrollView(); else GUI.EndGroup();
        if(action) PartySkin.Fill(new Rect(box.x+12,box.yMax-55,w-24,1),PartySkin.Rule);
        return new Rect(box.x+14,box.yMax-46,w-28,34);
    }

    private static Rect TradeAction(Rect row,bool amounts=false) =>
        new(row.x,row.y,amounts ? 166 : row.width,row.height);
    private static Rect TradeQuantity(Rect row) =>
        new(row.x+174,row.y,row.width-174,row.height);

    private void BeginTradeInput()
    {
        if (lastTradeBag!=MarketBag || lastMarket!=cityInterfaceLocation)
        {
            quantityFocus=null;
            tradeInfoSide=tradeMenuSide=0;
            openTradeFilter=null;
            lastTradeBag=MarketBag; lastMarket=cityInterfaceLocation;
            tradeBuys.Clear();tradeSales.Clear();
            selectedTradingGood=null;
            marketPage=tradeBagPage=0;
        }
        if (openTradeFilter != null && Event.current.type == EventType.MouseDown) TradeFilterPopup();
        int side=tradeMenuSide;
        if(TradeMenuInput() is bool confirm)
        {
            if(!confirm) { tradeSales.Clear(); tradeBuys.Clear(); selectedTradingGood=null; }
            else if(side==1) SellBatch();
            else BuyBatch();
        }
    }

    private bool? TradeMenuInput()
    {
        var e=Event.current;
        if(!GUI.enabled || tradeMenuSide==0 || e.type!=EventType.MouseDown) return null;
        tradeMenuSide=0;
        if(!tradePopup.Contains(e.mousePosition)) return null;
        bool confirm=e.button==0 && e.mousePosition.y<tradePopup.y+46;
        e.Use();
        return confirm;
    }
    private void TradeMenu(Rect panel)
    {
        if (tradeMenuSide==0) return;
        bool sell=tradeMenuSide==1;
        int n=sell ? tradeSales.chosen.Count : tradeBuys.chosen.Count;
        if(n==0) {tradeMenuSide=0;return;}
        int price=sell?tradeSales.chosen.Sum(CalculateSellPrice):tradeBuys.chosen.Sum(BuyQuote);
        TradePopup(panel,sell?"出售":"购买",n,price);
    }

    private void TradePopup(Rect panel,string action,int n,int? price)
    {
        tradePopup.x=Mathf.Clamp(tradePopup.x,panel.x,panel.xMax-tradePopup.width);
        tradePopup.y=Mathf.Clamp(tradePopup.y,panel.y,panel.yMax-tradePopup.height);
        partySkin.Panel(tradePopup);
        var row=new Rect(tradePopup.x+6,tradePopup.y+6,tradePopup.width-12,36);
        if(tradeMenuSide==2) Mark(Hint.Buy,row);
        string label=$"{action} {n} 组";
        if(price.HasValue) TradeAmount(row,price.Value,label);
        else GUI.Label(row,label,partySkin.strong);
        row.y+=39;
        GUI.Label(row,"清空选择",partySkin.small);
    }

    private bool TradeClick<T>(List<T> list, TradeSelection<T> selection,T entry,bool sell) where T:class
    {
        var e=Event.current;
        bool right=e.button==1 && !Teaching;
        bool quick=(e.control || e.command) && !right && !Teaching;
        selection.Pick(list,entry,!Teaching && e.shift,right);
        tradingNotice=null;
        tradeInfoSide=0;
        if(!right && !quick && selection.current!=null) OpenTradeInfo(sell);
        if(right && entry!=null)
        {
            tradeMenuSide=sell?1:2;
            tradePopup=new Rect(e.mousePosition,new Vector2(218,88));
        }
        e.Use();
        return quick && entry!=null;
    }
    // 一个货格可由多次补货组成。保留原批次的售价、来源和下架日期。
    private readonly Dictionary<MarketGood,List<MarketGood>> marketLots=new();
    private MarketGood quantityFocus;
    private int buyAmount=1;

    private IEnumerable<MarketGood> StockRows()
    {
        marketLots.Clear();
        var groups=new Dictionary<(string,int),MarketGood>();
        foreach(var g in cityInterfaceLocation.marketGoods)
        {
            if(!g.Tradable || BlueprintOffer.Find(g.definitionId) is BlueprintOffer plan && inventory.Blueprints.HasBlueprint(plan.id)) continue;
            var key=(g.definitionId,g.quality);
            if(!g.isEquipment && g.soldGem==null && ItemRegistry.Find(g.definitionId)?.IsStackable==true)
            {
                if(groups.TryGetValue(key,out var first)) {marketLots[first].Add(g);continue;}
                groups.Add(key,g);
            }
            marketLots[g]=new List<MarketGood>{g};
        }
        return marketLots.Keys;
    }
    private int StockCount(MarketGood g)=>marketLots[g].Sum(x=>x.quantity);
    private int MarketPrice(MarketGood g)=>CitySupply.PurchasePrice(cityInterfaceLocation,g,fealty.realm,fealty.Tier);
    private static int Portion(int price,int take,int count) => take==count ? price :
        (int)(((long)price*take+count-1)/count);
    private int StockCost(MarketGood row,int amount)
    {
        int total=0;
        foreach(var g in marketLots[row])
        {
            int take=Math.Min(amount,g.quantity);
            // 对选中的份额应用契约折扣，整批不变，避免按总价打折后切分产生取整偏差。
            total+=CitySupply.PurchasePrice(cityInterfaceLocation,g,fealty.realm,fealty.Tier,Portion(g.price,take,g.quantity));
            if((amount-=take)==0) break;
        }
        return total;
    }
    private int StockMax(MarketGood row)
    {
        int high=StockCount(row);
        if(high==1) return 1;
        var item=row.Purchase();
        if(item==null || MarketBag==null) return 0;
        return TradeLimit(MarketBag,item,high,n=>StockCost(row,n));
    }

    // 检查数量时只改临时物品，不能改动商人的实际库存。
    private int TradeLimit(InventorySystem bag,InventoryItem item,int high,Func<int,int> price)
    {
        int low=0;
        var probe=new InventoryItem(item.id,item.displayName,1,item.color,item.item);
        while(low<high)
        {
            int mid=high-(high-low)/2;
            probe.quantity=mid;
            if(price(mid)<=gold && bag.CanStoreBatch(new[]{probe})) low=mid;
            else high=mid-1;
        }
        return low;
    }
    private int BuyCount(MarketGood row) => tradeBuys.chosen.Count==1 && quantityFocus==row
        ? Mathf.Clamp(buyAmount,1,StockCount(row)) : StockMax(row);
    private int BuyQuote(MarketGood row)=>StockCost(row,BuyCount(row));

    private void ChooseAmount(Rect area,MarketGood g)
    {
        int stock=StockCount(g);
        bool suggest=LessonNeeds(g.definitionId) && stock<=lessonShortages[g.definitionId] && StockCost(g,stock)<=gold;
        if(AmountButtons(area,stock,ref buyAmount,suggest))
        {
            int max=StockMax(g);
            buyAmount=Mathf.Clamp(buyAmount,1,Math.Max(1,max));
            tradingNotice=max==0?"金币或储物空间不足。":null;
        }
    }

    private bool AmountButtons(Rect area,int limit,ref int buyAmount,bool suggestMax=false)
    {
        if(limit<=1) return false;
        int previous=buyAmount;
        float w=Math.Min(54,area.width/7);
        if(partySkin.Button(new Rect(area.x,area.y,w,34),"−10")) buyAmount-=10;
        if(partySkin.Button(new Rect(area.x+w,area.y,w,34),"−")) buyAmount--;
        GUI.Label(new Rect(area.x+2*w,area.y,w*1.5f,34),buyAmount.ToString(),partySkin.strong);
        if(partySkin.Button(new Rect(area.x+3.5f*w,area.y,w,34),"+")) buyAmount++;
        if(partySkin.Button(new Rect(area.x+4.5f*w,area.y,w,34),"+10")) buyAmount+=10;
        if(suggestMax && buyAmount<limit) Mark(Hint.Amount,new Rect(area.x+5.5f*w,area.y,w*1.5f,34));
        if(partySkin.Button(new Rect(area.x+5.5f*w,area.y,w*1.5f,34),"最大")) buyAmount=limit;
        buyAmount=Mathf.Clamp(buyAmount,1,limit);
        return previous!=buyAmount;
    }

    private void BuyBatch()
    {
        tradeInfoSide=0;
        var visible=OrderedGoods();
        var rows=visible.Where(tradeBuys.chosen.Contains).ToList();
        int before=gold,count=0;
        bool single=rows.Count==1;
        int next=visible.IndexOf(rows.LastOrDefault())+1;
        MarketGood remainder=null;
        foreach(var row in rows)
        {
            int amount=single?BuyCount(row):StockMax(row);
            if(amount<=0) {tradingNotice="金币或储物空间不足。";continue;}
            var lots=marketLots[row];
            int price=StockCost(row,amount);
            if(!PayForGoods(row,amount,price)) continue;
            count++;
            foreach(var g in lots)
            {
                int take=Math.Min(amount,g.quantity);
                g.price-=Portion(g.price,take,g.quantity);
                g.quantity-=take;
                if(g.quantity==0) cityInterfaceLocation.marketGoods.Remove(g);
                if((amount-=take)==0) break;
            }
            if(rows.Count==1) remainder=lots.FirstOrDefault(g=>g.quantity>0);
            tradeBuys.chosen.Remove(row);
        }
        var left=OrderedGoods();
        tradeBuys.Trim(left);
        var focus=left.FirstOrDefault(tradeBuys.chosen.Contains) ??
            (left.Contains(remainder)?remainder:null) ?? visible.Skip(next).FirstOrDefault(left.Contains) ?? left.LastOrDefault();
        if(tradeBuys.chosen.Count==0 && focus!=null) tradeBuys.chosen.Add(focus);
        tradeBuys.current=selectedTradingGood=focus;
        quantityFocus=null;
        if(focus!=null) marketPage=Mathf.Max(0,left.IndexOf(focus))/Mathf.Max(1,marketSlots);
        if(rows.Count>1) tradingNotice=$"买入 {count}/{rows.Count} 组，花费 {before-gold} 金币"+(count<rows.Count?"，余下未成交":"");
    }
    private void StackBadge(Rect r,int count)=>partySkin.StackCount(r,"*"+count);

    private void TradeAmount(Rect rect,double price,string label="")
    {
        if(Event.current.type!=EventType.Repaint) return;
        var text=price.ToString("#,0.##");
        float title=label.Length==0 ? 0 : partySkin.strong.CalcSize(new GUIContent(label)).x+6;
        float side=Mathf.Min(rect.height,26);
        float size=Mathf.Min(24,side);
        float width=partySkin.NumberWidth(text,size);
        if(width+side+title+3>rect.width)
        {
            size=Mathf.Max(14,size*(rect.width-side-title-3)/width);
            width=partySkin.NumberWidth(text,size);
        }
        float x=rect.center.x-(title+side+width+2)/2;
        if(title>0) GUI.Label(new Rect(x,rect.y,title,rect.height),label,partySkin.strong);
        HallGlyph(new Rect(x+title,rect.center.y-side/2,side,side),Seal.Gold);
        partySkin.OutlinedValue(new Vector2(x+title+side+2+width/2,rect.center.y),size,text,CountdownInk);
    }

    private bool TradeButton(Rect rect,string label,int price)
    {
        bool clicked=partySkin.Button(rect,"");
        TradeAmount(PartySkin.Inset(rect,3),price,label);
        return clicked;
    }

    private void SellBatch()
    {
        tradeInfoSide=0;
        int before=gold;
        var rows=OrderedStock().Where(tradeSales.chosen.Contains).ToList();
        foreach(var item in rows) SellInventoryItem(item);
        tradeSales.Trim(MarketBag.GetItems());
        if(rows.Count>1) tradingNotice=$"卖出 {rows.Count-tradeSales.chosen.Count}/{rows.Count} 组，获得 {gold-before} 金币";
    }

    private void TradeDetails(Rect cell, bool chosen, double? price, int count = 0, string paymentId = null)
    {
        if (Event.current.type != EventType.Repaint) return;
        var art = InventorySystem.SlotGrid.Art(cell);
        if (chosen) PartySkin.SelectionMark(art);
        if (count > 0) partySkin.StackCount(art, count.ToString());
        if (paymentId != null) ItemPrice(art, "3", paymentId);
        else if (price.HasValue) ItemPrice(art, price.Value.ToString("#,0.##"));
    }

    private void ItemPrice(Rect art, string text, string paymentId = null, bool contribution = false)
    {
        if (Event.current.type != EventType.Repaint) return;
        float available = Mathf.Max(1, art.width - (art.width>=110 ? 42 : 12));
        float size = Mathf.Min(24, art.height * .26f);
        while (size > 15 && size + 1 + partySkin.NumberWidth(text, size) > available) size--;
        float width = partySkin.NumberWidth(text, size);
        float totalWidth = size + 1 + width;
        float scale = Mathf.Min(1, available / totalWidth);
        float right = art.xMax - 4;
        var anchor = new Vector2(right, art.y + 3 + size / 2);
        var old = GUI.matrix;
        if (scale < 1) GameUi.ScaleAt(scale, anchor);
        try
        {
            var icon = new Rect(anchor.x - width - size - 1, anchor.y - size / 2, size, size);
            if (contribution) DrawGuildCoin(icon);
            else if (paymentId != null) inventory.TryDrawItemIcon(icon, paymentId, false);
            else HallGlyph(icon, Seal.Gold);
            partySkin.OutlinedValue(new Vector2(anchor.x - width / 2, anchor.y), size, text, new Color32(255, 216, 116, 255));
        }
        finally { if (scale < 1) GUI.matrix = old; }
    }
}
