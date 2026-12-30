using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class InventorySystem
{
    public bool IsWarehouse { get; private set; }
    public bool Limited { get; private set; }
    public const int InitialCapacity = 20;
    public const int ExpansionSlots = 10;
    public const int MaxFieldCapacity = 100;
    private int fieldCapacity;
    internal Func<Technology, int> StorageLevel;
    // 图鉴测试需容纳全部样品，与正式科技上限分开。
    internal const int SampleSlots = 1100;
    internal Func<int> WarehouseSize;
    internal static int StorageLimit(Technology tech, int level) =>
        (tech == Technology.MaterialStacks ? MaterialStackLimit : 100) + 50 * level;
    private int StorageLimit(Technology tech) => StorageLimit(tech, StorageLevel?.Invoke(tech) ?? 0);
    internal int StackLimit => StorageLimit(Technology.MaterialStacks);
    public int Capacity => Limited ? fieldCapacity :
        IsWarehouse ? (WarehouseSize?.Invoke() ?? StorageLimit(Technology.WarehouseSlots)) : pages.Length * SlotsPerPage;
    public int ExpansionCost => Limited && Capacity < MaxFieldCapacity ? ((Capacity - InitialCapacity) / ExpansionSlots + 1) * 100 : 0;
    public int Used => Capacity - CountFreeSlots();
    public IReadOnlyList<InventoryItem> Pending => pending;
    private readonly List<InventoryItem> pending = new();
    private InventoryItem openingChest;
    public bool HideStorageControls => discard != null || GearTools?.Invoke().open == true || openingChest != null || showingRewards ||
        markingSales && activeCategory == InventoryCategory.Equipment;
    private bool transferFailed;
    private int keyPage;
    private bool showingRewards;
    private Vector2 rewardsScroll;
    [NonSerialized] private List<(string text, List<string> icons)> chestReceipt;
    internal Action<Rect,string> DrawRewardIcon;

    public static InventorySystem FieldBag() =>
        new InventorySystem(1, false) { Limited = true, fieldCapacity = InitialCapacity };

    internal void RestoreCapacity(int saved)
    {
        if (!Limited) return;
        fieldCapacity = Mathf.Clamp(saved, InitialCapacity, MaxFieldCapacity);
        while (pages.Length * SlotsPerPage < fieldCapacity)
        {
            Array.Resize(ref pages, pages.Length + 1);
            pages[pages.Length - 1] = new InventoryItem[SlotsPerPage];
        }
    }

    public bool Expand(ref int gold)
    {
        int cost = ExpansionCost;
        if (cost <= 0 || gold < cost) return false;
        gold -= cost;
        RestoreCapacity(Capacity + ExpansionSlots);
        CollectPending();
        return true;
    }

    // 同一材料定义和品质只占一个格子。原石和成品宝石等有独立属性，仍逐个存放。
    private static bool SingleStack(InventoryItem entry) => CanStack(entry) &&
        (IsMaterial(entry.item.type) || entry.item.type is ItemType.ProcessingSupply or ItemType.Decoration);

    private int StackRoom(InventoryItem item, out bool exists)
    {
        foreach (var page in pages)
            foreach (var other in page)
                if (CanMerge(other, item))
                {
                    exists = true;
                    return Math.Max(0, StackLimit - other.quantity);
                }
        exists = false;
        return StackLimit;
    }

    // 主动交易需能一次放下整批货物，合并同类项后再核算格数和单堆上限。
    internal bool CanStoreBatch(IEnumerable<InventoryItem> items)
    {
        int free = CountFreeSlots();
        var stacks = new List<InventoryItem>();
        foreach (var entry in items)
        {
            if (!CanStack(entry))
            {
                free -= GetAdditionalSlotsRequired(entry);
                continue;
            }
            var stack = stacks.Find(x => CanMerge(x, entry));
            if (stack == null)
                stacks.Add(new InventoryItem(entry.id, entry.displayName, entry.quantity, entry.color, entry.item));
            else stack.quantity += entry.quantity;
        }
        foreach (var stack in stacks) free -= GetAdditionalSlotsRequired(stack);
        return free >= 0;
    }

    internal void UpgradeStorage()
    {
        if (Limited && Capacity < InitialCapacity) RestoreCapacity(InitialCapacity);
        while (IsWarehouse && pages.Length * SlotsPerPage < Capacity)
        {
            Array.Resize(ref pages, pages.Length + 1);
            pages[pages.Length - 1] = new InventoryItem[SlotsPerPage];
        }
        // 重排旧档，沿用物品实例，移出超限部分，优先保留原本在库的物品。
        var all = GetItems();
        foreach (var page in pages) Array.Clear(page, 0, page.Length);
        foreach (var entry in all)
        {
            if (StoreAvailable(entry)) continue;
            pending.Add(entry);
        }
        CollectPending();
    }

    public void SetWarehouse()
    {
        IsWarehouse = true;
        UpgradeStorage();
    }

    // 返回是否全部放入。部分接收时只修改尚未入库的原堆。
    private bool StoreAvailable(InventoryItem item)
    {
        if (!SingleStack(item)) return AddItem(item);
        int n = Math.Min(item.quantity, StackRoom(item, out bool exists));
        if (n == 0 || (!exists && !HasFreeSlot)) return false;
        if (n == item.quantity) return AddItem(item);
        if (AddItem(CreateSplitStack(item, n, false))) item.quantity -= n;
        return false;
    }

    // 被动结算不得丢物。满载后的奖励留给原队，不能消费，腾出空间后领取。
    public void Receive(InventoryItem item)
    {
        // 旧存档的仓库和随队背包都经此入口恢复，已取消的工具不再占格或进入待领取队列。
        if (item == null || item.quantity <= 0 || item.item?.IsTool == true) return;
        if (TreasureChest.IsChest(item.item?.definitionId) && item.quantity > 1)
        {
            // 旧存档中同种宝箱可以堆叠。拆为单箱独立入库。
            int count = item.quantity;
            item.quantity = 1;
            Receive(item);
            for (int i = 1; i < count; i++)
            {
                var copy = item.item.Copy();
                copy.instanceId = Guid.NewGuid().ToString("N");
                Receive(copy.ToInventoryItem());
            }
            return;
        }
        if (!Limited) EnsureCapacityFor(item);
        if (!StoreAvailable(item)) pending.Add(item);
    }

    public void CollectPending()
    {
        for (int i = 0; i < pending.Count;)
        {
            if (StoreAvailable(pending[i])) pending.RemoveAt(i);
            else i++;
        }
    }

    public bool TransferTo(InventorySystem target, InventoryItem entry)
    {
        if (target == null || target == this || target.IsWarehouse == IsWarehouse ||
            !ContainsItem(entry) || draggedItem != null || target.draggedItem != null) return false;
        if (SingleStack(entry))
        {
            int n = Math.Min(entry.quantity, target.StackRoom(entry, out _));
            if (n == 0) return false;
            if (n < entry.quantity)
            {
                if (!target.AddItem(CreateSplitStack(entry, n, false))) return false;
                entry.quantity -= n;
                return true;
            }
        }
        if (target.GetAdditionalSlotsRequired(entry) > target.CountFreeSlots()) return false;
        if (!RemoveItem(entry)) return false;
        if (target.AddItem(entry)) return true;
        AddItem(entry);
        return false;
    }

    public bool DepositAll(InventorySystem warehouse, bool sendOverflowToBase = false)
    {
        if (!Limited || warehouse?.IsWarehouse != true || warehouse.draggedItem != null) return false;
        CloseDrag();
        foreach (var entry in GetItems()) TransferTo(warehouse, entry);
        for (int i = 0; i < pending.Count;)
            if (warehouse.StoreAvailable(pending[i])) pending.RemoveAt(i); else i++;
        if (sendOverflowToBase)
        {
            // 教学返程时，已尝试入库的余量改由基地保管，仍受单堆和仓库容量限制。
            foreach (var entry in GetItems())
                if (RemoveItem(entry)) warehouse.pending.Add(entry);
            warehouse.pending.AddRange(pending);
            pending.Clear();
        }
        else CollectPending();
        return Used == 0 && pending.Count == 0;
    }

    internal System.Action ChestOpened;

    internal Func<BlacksmithWorkshopSystem> Workshop;

    private void ShowChest(InventoryItem entry)
    {
        CloseDrag();
        openingChest = entry;
        keyPage = 0;
        chestResult = null;
        showingRewards = false;
        rewardsScroll = Vector2.zero;
        hoveredItem = null;
    }

    private bool DrawChestPanel(Rect panel)
    {
        hoveredItem = null;
        float x = panel.x + 24f, y = panel.y + 65f, w = panel.width - 48f;
        if (GUI.Button(new Rect(panel.xMax - 112f, panel.y + 12f, 92f, 32f), "关闭", pageStyle))
        {
            openingChest = null;
            showingRewards = false;
            return false;
        }
        if (showingRewards)
        {
            GUI.Label(new Rect(x, y, w, 32f), pending.Count > 0 ? "已开箱 · 仓库或材料已满，超出的奖励待领取" : "已开箱 · 图纸自动学习，工具和模块直接解锁，其余奖励已入库", slotStyle);
            Rect viewport = new Rect(x, y + 40f, w, panel.height - 130f);
            var rows = chestReceipt ?? new List<(string text, List<string> icons)> { (chestResult,new()) };
            float contentWidth = w - 26;
            float iconWidth = Mathf.Min(224,contentWidth*.3f);
            int cols = Mathf.Max(1,(int)(iconWidth/44));
            float Height((string text,List<string> icons) row) =>
                Mathf.Max(44*((row.icons.Count+cols-1)/cols),tooltipStyle.CalcHeight(new GUIContent(row.text),contentWidth-iconWidth-14))+12;
            float extent = 0;
            foreach (var row in rows) extent += Height(row);
            rewardsScroll = GUI.BeginScrollView(viewport, rewardsScroll,new Rect(0,0,contentWidth,extent));
            float top = 0;
            foreach (var row in rows)
            {
                float height = Height(row);
                for (int i=0; i<row.icons.Count; i++)
                {
                    var art = new Rect(4+i%cols*44,top+5+i/cols*44,42,42);
                    skin.Tile(art,false,false);
                    if (DrawRewardIcon != null) DrawRewardIcon(art,row.icons[i]);
                    else TryDrawItemIcon(art,row.icons[i]);
                }
                GUI.Label(new Rect(iconWidth+8,top+3,contentWidth-iconWidth-14,height-6),row.text,tooltipStyle);
                PartySkin.Fill(new Rect(0,top+height-2,contentWidth,1),PartySkin.Rule);
                top += height;
            }
            GUI.EndScrollView();
            return false;
        }
        var chest = openingChest;
        if (!ContainsItem(chest)) { openingChest = null; return false; }
        var same=GetItems().FindAll(e=>e.item?.definitionId==chest.item.definitionId);
        TryDrawItemIcon(new Rect(x,y,52,52),chest.item.definitionId);
        GUI.Label(new Rect(x+64,y,w-64,44),chest.displayName+"  ×"+same.Count,slotStyle);
        var preview=new List<string>();
        TreasureChest.Describe(chest,preview);
        GUI.Label(new Rect(x,y+58,w,panel.height-210),string.Join("\n",preview),tooltipStyle);
        float bottom=panel.yMax-70;
        if(!IsWarehouse)
        {
            GUI.Label(new Rect(x,bottom,w,42),"请先将宝箱存入基地仓库。",tooltipStyle);
            return false;
        }
        bool one=GUI.Button(new Rect(x,bottom,174,42),"开启一个",pageStyle);
        bool batch=same.Count>1 && GUI.Button(new Rect(x+192,bottom,264,42),$"开启全部同类宝箱 ×{same.Count}",pageStyle);
        if(one||batch)
        {
            chestReceipt=new();
            foreach(var entry in batch?same:new List<InventoryItem>{chest})
            {
                if(batch) chestReceipt.Add((entry.displayName,new(){entry.item.definitionId}));
                if(!TreasureChest.Open(this,entry,chestRandom,out chestResult,chestReceipt)) break;
                showingRewards=true;
            }
            openingChest=null;
        }
        return false;
    }
}
