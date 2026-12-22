using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class InventorySystem
{
    // 确认前固定物品实例和数量，避免自动入库、换装等操作导致误删。
    [NonSerialized] private DiscardRequest discard;

    private sealed class DiscardRequest
    {
        public readonly List<(InventoryItem item, int count)> items = new();
        public int amount = 1;
        public int locked;
        public long total;
        public Vector2 scroll;
    }

    private void BeginDiscard()
    {
        var request = new DiscardRequest();
        foreach (var entry in GetItems())
        {
            if (!saleSelection.Contains(entry)) continue;
            if (entry.equipment?.isLocked == true) { request.locked++; continue; }
            request.items.Add((entry, entry.quantity));
            request.total += entry.quantity;
        }
        saleMenuPosition = null;
        if (request.items.Count > 0) discard = request;
    }

    internal bool TryDiscard(IReadOnlyList<(InventoryItem item, int count)> items)
    {
        if (items == null || items.Count == 0) return false;
        var amounts = new Dictionary<InventoryItem, int>();
        foreach (var (item,count) in items)
        {
            if (item == null || item.equipment?.isLocked == true || count <= 0 || count > item.quantity ||
                !ContainsItem(item) || amounts.ContainsKey(item)) return false;
            amounts.Add(item, count);
        }
        CloseDrag();
        for (int page = 0; page < pages.Length; page++)
        for (int slot = 0; slot < SlotsPerPage; slot++)
        {
            var entry = pages[page][slot];
            if (entry == null || !amounts.TryGetValue(entry, out int count)) continue;
            if (entry.quantity == count) ClearOccupiedSlot(page, slot);
            else entry.quantity -= count;
        }
        ClearSaleSelection();
        SortItems();
        CollectPending();
        return true;
    }

    private void DrawDiscard(Rect panel)
    {
        var request = discard;
        hoveredItem = null;
        PartySkin.Fill(panel, new Color32(15,26,28,175), 8);
        var box = new Rect(panel.center.x-256, panel.center.y-163, 512, 326);
        skin.Panel(box);
        var inner = PartySkin.Inset(box, 20);
        float x = inner.x, y = inner.y;
        GUI.Label(new Rect(x,y,414,32), "丢弃物品  ·  此操作无法撤销", skin.section);
        bool cancel = skin.Button(new Rect(inner.xMax-36,y,36,32), "×");
        bool single = request.items.Count == 1 && request.locked == 0;
        var first = request.items[0];
        if (single && first.count > 1)
        {
            GUI.Label(new Rect(x,y+166,120,34),"丢弃数量",skin.body);
            if (skin.Button(new Rect(x+112,y+166,38,34),"−")) request.amount = Mathf.Max(1,request.amount-1);
            GUI.Label(new Rect(x+152,y+166,104,34),$"{request.amount} / {first.count}",skin.strong);
            if (skin.Button(new Rect(x+258,y+166,38,34),"+")) request.amount = Mathf.Min(first.count,request.amount+1);
            if (skin.Button(new Rect(x+318,y+166,70,34),"单个")) request.amount=1;
            if (skin.Button(new Rect(x+396,y+166,76,34),"整组")) request.amount=first.count;
        }
        else GUI.Label(new Rect(x,y+166,inner.width,34),$"共 {request.items.Count} 组，{request.total} 件",skin.body);
        bool valid = request.items.TrueForAll(row => ContainsItem(row.item) && row.item.quantity == row.count &&
            row.item.equipment?.isLocked != true);
        GUI.Label(new Rect(x,y+204,inner.width,30), !valid ? "物品已发生变化，请取消后重新选择。" :
            request.locked > 0 ? $"已跳过 {request.locked} 件上锁装备。" : "丢弃不会获得金币。",skin.body);
        cancel |= skin.Button(new Rect(x,inner.yMax-40,220,40),"取消");
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && valid;
        if (skin.Button(new Rect(inner.xMax-220,inner.yMax-40,220,40),"确认丢弃",true))
        {
            if (single) request.items[0] = (first.item,request.amount);
            if (TryDiscard(request.items)) discard = null;
        }
        GUI.enabled = enabled;
        if (cancel) discard = null;
        if (discard == null) return;

        var view = new Rect(x,y+44,inner.width,116);
        skin.Panel(view, true);
        request.scroll = GUI.BeginScrollView(view, request.scroll,
            new Rect(0,0,view.width-22,Mathf.Max(view.height,request.items.Count*38)));
        for (int i=0; i<request.items.Count; i++)
        {
            var (entry,count) = request.items[i];
            string name = entry.displayName;
            string quality = entry.equipment?.QualityLabel ?? entry.item?.QualityLabel;
            if (GetRank(entry) > 0) name += $"　{GetRank(entry)} 阶";
            if (!string.IsNullOrEmpty(quality)) name += " · " + quality;
            if (entry.equipment != null && Counter?.IsListed(entry)==true) name += "（待售）";
            GUI.Label(new Rect(10, i*38, 332,38), name, skin.body);
            GUI.Label(new Rect(344, i*38, 96,38), "× " + (single ? request.amount : count), skin.strong);
        }
        GUI.EndScrollView();
    }
}
