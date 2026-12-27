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

    private void BeginTradeInput()
    {
        if (lastTradeBag!=MarketBag || lastMarket!=cityInterfaceLocation)
        {
            tradeMenuSide=0;
            openTradeFilter=null;
            lastTradeBag=MarketBag; lastMarket=cityInterfaceLocation;
            tradeBuys.Clear();tradeSales.Clear();
            selectedTradingGood=null;
            marketPage=tradeBagPage=0;
        }
        if (openTradeFilter != null && Event.current.type == EventType.MouseDown) TradeFilterPopup();
        if (tradeMenuSide==0 || Event.current.type!=EventType.MouseDown) return;
        if (tradePopup.Contains(Event.current.mousePosition))
        {
            if (Event.current.button==0 && Event.current.mousePosition.y<tradePopup.y+46)
            {
                if (tradeMenuSide==1) SellBatch(); else BuyBatch();
            }
            else { tradeSales.Clear(); tradeBuys.Clear(); selectedTradingGood=null; }
            Event.current.Use();
        }
        tradeMenuSide=0;
    }
    private void TradeMenu(Rect panel)
    {
        if (tradeMenuSide==0) return;
        bool sell=tradeMenuSide==1;
        int n=sell ? tradeSales.chosen.Count : tradeBuys.chosen.Count;
        if(n==0) {tradeMenuSide=0;return;}
        int price=sell?tradeSales.chosen.Sum(CalculateSellPrice):tradeBuys.chosen.Sum(MarketPrice);
        tradePopup.x=Mathf.Clamp(tradePopup.x,panel.x,panel.xMax-tradePopup.width);
        tradePopup.y=Mathf.Clamp(tradePopup.y,panel.y,panel.yMax-tradePopup.height);
        partySkin.Panel(tradePopup);
        var row=new Rect(tradePopup.x+6,tradePopup.y+6,tradePopup.width-12,36);
        GUI.Label(row,$"{(sell?"出售":"购买")} {n} 组 · {price:N0} 金币",partySkin.strong);
        row.y+=39;
        GUI.Label(row,"清空选择",partySkin.small);
    }

    private void TradeClick<T>(List<T> list, TradeSelection<T> selection,T entry,bool sell) where T:class
    {
        var e=Event.current;
        bool right=e.button==1 && !Teaching;
        bool quick=(e.control || e.command) && !right && !Teaching;
        selection.Pick(list,entry,!Teaching && e.shift,right);
        tradingNotice=null;
        if(right && entry!=null)
        {
            tradeMenuSide=sell?1:2;
            tradePopup=new Rect(e.mousePosition,new Vector2(218,88));
        }
        e.Use();
        if (quick && entry!=null)
        {
            if(sell) SellBatch(); else BuyBatch();
        }
    }
    private int MarketPrice(MarketGood good) => CitySupply.PurchasePrice(cityInterfaceLocation,good,fealty.realm,fealty.Tier);

    private void BuyBatch()
    {
        var visible=OrderedGoods();
        var rows=visible.Where(tradeBuys.chosen.Contains).ToList();
        int before=gold;
        var last=rows.LastOrDefault();
        int next=visible.IndexOf(last)+1;
        foreach(var good in rows) BuyMarketGood(good);
        int count=rows.Count(g=>!cityInterfaceLocation.marketGoods.Contains(g));
        var left=OrderedGoods();
        tradeBuys.Trim(left);
        var focus=visible.FirstOrDefault(tradeBuys.chosen.Contains) ??
            visible.Skip(next).FirstOrDefault(left.Contains) ?? visible.LastOrDefault(left.Contains);
        if(tradeBuys.chosen.Count==0 && focus!=null) tradeBuys.chosen.Add(focus);
        tradeBuys.current=selectedTradingGood=focus;
        if(focus!=null) marketPage=Mathf.Max(0,left.IndexOf(focus))/Mathf.Max(1,marketSlots);
        if(rows.Count>1) tradingNotice=$"买入 {count}/{rows.Count} 组，花费 {before-gold} 金币"+(count<rows.Count?"，余下未成交":"");
    }
    private void SellBatch()
    {
        int before=gold;
        var rows=OrderedStock().Where(tradeSales.chosen.Contains).ToList();
        foreach(var item in rows) SellInventoryItem(item);
        tradeSales.Trim(MarketBag.GetItems());
        if(rows.Count>1) tradingNotice=$"卖出 {rows.Count-tradeSales.chosen.Count}/{rows.Count} 组，获得 {gold-before} 金币";
    }

    private void TradeQuality(Rect r,EquipmentQuality quality,bool chosen,ItemQuality? material)
    {
        if (Event.current.type!=EventType.Repaint) return;
        Color color=material.HasValue ? MaterialQualityColor(material.Value) : quality switch {
            EquipmentQuality.Damaged=>new Color(.37f,.3f,.25f),EquipmentQuality.Poor=>Color.gray,
            EquipmentQuality.Qualified=>PartySkin.Cream,EquipmentQuality.Fine=>new Color(.25f,.87f,.42f),
            EquipmentQuality.Excellent=>new Color(.24f,.61f,1),EquipmentQuality.Epic=>new Color(.76f,.4f,1),
            EquipmentQuality.Legendary=>new Color(1,.65f,.13f),EquipmentQuality.Mythic=>new Color(1,.28f,.31f),
            _=>new Color(1,1,.63f)};
        PartySkin.Fill(new Rect(r.x+2,r.yMax-5,r.width-4,4),color,2);
        if(chosen)
        {
            var tag=new Rect(r.x+3,r.yMax-25,20,20);
            PartySkin.Fill(tag,PartySkin.Teal,5);
            GUI.Label(tag,"✓",partySkin.level);
        }
    }
}
