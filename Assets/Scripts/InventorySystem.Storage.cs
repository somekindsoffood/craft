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
    public int Capacity => Limited ? fieldCapacity : pages.Length * SlotsPerPage;
    public int ExpansionCost => Limited && Capacity < MaxFieldCapacity ? ((Capacity - InitialCapacity) / ExpansionSlots + 1) * 100 : 0;
    public int Used => Capacity - CountFreeSlots();
    public IReadOnlyList<InventoryItem> Pending => pending;
    private readonly List<InventoryItem> pending = new();
    private InventoryItem openingChest;
    public bool HideStorageControls => openingChest != null || showingRewards ||
        markingSales && activeCategory == InventoryCategory.Equipment;
    private bool transferFailed;
    private int keyPage;
    private bool showingRewards;
    private Vector2 rewardsScroll;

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

    // 老存档只有 10 格，且材料可能整批存在一格中。只迁移超限的堆叠。
    internal void UpgradeStorage()
    {
        if (Limited && Capacity < InitialCapacity) RestoreCapacity(InitialCapacity);
        foreach (var entry in GetItems())
        {
            if (entry.item == null || !IsMaterial(entry.item.type)) continue;
            int limit = GetMaxStackSize(entry);
            if (entry.quantity <= limit) continue;
            var excess = CreateSplitStack(entry, entry.quantity - limit, false);
            entry.quantity = limit;
            Receive(excess);
        }
    }

    public void SetWarehouse() => IsWarehouse = true;

    // 被动结算不得丢物。满载后的奖励留给原队，不能消费，腾出空间后领取。
    public void Receive(InventoryItem item)
    {
        // 旧存档的仓库和随队背包都经此入口恢复，已取消的工具不再占格或进入待领取队列。
        if (item == null || item.quantity <= 0 || item.item?.IsTool == true) return;
        if (TreasureChest.IsChest(item.item?.definitionId) && item.quantity > 1)
        {
            // 旧存档中同种宝箱可以堆叠。逐个分配钥匙。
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
        TreasureChest.EnsureKey(item);
        if (!Limited) EnsureCapacityFor(item);
        if (!AddItem(item)) pending.Add(item);
    }

    public void CollectPending()
    {
        for (int i = 0; i < pending.Count;)
        {
            if (AddItem(pending[i])) pending.RemoveAt(i);
            else i++;
        }
    }

    public bool TransferTo(InventorySystem target, InventoryItem entry)
    {
        if (target == null || target == this || target.IsWarehouse == IsWarehouse ||
            !ContainsItem(entry) || draggedItem != null || target.draggedItem != null) return false;
        if (target.IsWarehouse) target.EnsureCapacityFor(entry);
        if (target.GetAdditionalSlotsRequired(entry) > target.CountFreeSlots()) return false;
        if (!RemoveItem(entry)) return false;
        if (target.AddItem(entry)) return true;
        AddItem(entry);
        return false;
    }

    public void DepositAll(InventorySystem warehouse)
    {
        if (!Limited || warehouse?.IsWarehouse != true) return;
        CloseDrag();
        foreach (var entry in GetItems()) TransferTo(warehouse, entry);
        foreach (var entry in pending) warehouse.Receive(entry);
        pending.Clear();
    }

    internal bool ConsumeChestAndKey(InventoryItem chest, InventoryItem key)
    {
        if (!IsWarehouse || chest == key || !ContainsItem(chest) || !ContainsItem(key) ||
            chest.quantity != 1 || key.quantity != 1 || chest.key?.Matches(key.equipment) != true ||
            Counter?.IsListed(key) == true) return false;
        RemoveItem(key);
        RemoveItem(chest);
        return true;
    }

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
            GUI.Label(new Rect(x, y, w, 32f), "已开箱 · 图纸已计入图纸页，其余奖励已入库", slotStyle);
            string[] rows = chestResult.Replace('、', '\n').Split('\n');
            Rect viewport = new Rect(x, y + 40f, w, panel.height - 130f);
            rewardsScroll = GUI.BeginScrollView(viewport, rewardsScroll,
                new Rect(0f, 0f, w - 24f, rows.Length * 34f));
            for (int i = 0; i < rows.Length; i++)
                GUI.Label(new Rect(8f, i * 34f, w - 40f, 32f), rows[i], tooltipStyle);
            GUI.EndScrollView();
            return false;
        }
        var chest = openingChest;
        if (!ContainsItem(chest)) { openingChest = null; return false; }
        string title = chest.displayName + "    钥匙要求  " + chest.key.Label;
        float span = Mathf.Min(w - 55, slotStyle.CalcSize(new GUIContent(title)).x);
        float iconX = x + (w - span - 55) * .5f;
        float inset = TryDrawItemIcon(new Rect(iconX, y - 7, 46, 46), chest.item.definitionId) ? 55 : 0;
        GUI.Label(new Rect(x + inset, y, w - inset, 32f), title, slotStyle);
        y += 42f;
        var matches = GetItems().FindAll(e => chest.key.Matches(e.equipment) && Counter?.IsListed(e) != true);
        // 优先展示售价低的候选，避免误耗允许替代的高阶装备。
        matches.Sort((a, b) => a.equipment.SalePrice.CompareTo(b.equipment.SalePrice));
        string hint = !IsWarehouse ? "回到基地，将宝箱和钥匙装备存入仓库后开启。" :
            matches.Count == 0 ? "仓库中没有可用的钥匙装备。请检查类别、最低位阶、最低品质和待售状态。" :
            "选择一件装备作为钥匙。开启后将永久消耗选中的装备及其加工、镶嵌和装饰。";
        GUI.Label(new Rect(x, y, w, 40f), chestResult ?? hint, tooltipStyle);
        if (!IsWarehouse || matches.Count == 0) return false;
        y += 50f;
        int n = Mathf.Max(1, (int)((panel.yMax - y - 64f) / 54f));
        int count = (matches.Count + n - 1) / n;
        keyPage = Mathf.Clamp(keyPage, 0, count - 1);
        for (int i = keyPage * n; i < Mathf.Min(matches.Count, (keyPage + 1) * n); i++, y += 54f)
        {
            InventoryItem key = matches[i];
            var gear = key.equipment;
            var icon = EquipmentIconProvider?.Invoke(EquipmentRegistry.Find(gear.definitionId));
            if (icon != null) GUI.DrawTexture(new Rect(x, y, 46f, 46f), icon, ScaleMode.ScaleToFit);
            Rect line = new Rect(x + 55f, y, w - 224f, 46f);
            GUI.Label(line, $"{gear.DecoratedName}    {gear.rank}阶 {gear.QualityLabel}    售价 {gear.SalePrice}", tooltipStyle);
            if (line.Contains(Event.current.mousePosition)) hoveredItem = key;
            if (GUI.Button(new Rect(x + w - 158f, y + 4f, 158f, 38f), "消耗此装备开箱", pageStyle))
            {
                if (TreasureChest.Open(this, chest, key, chestRandom, out chestResult))
                {
                    openingChest = null;
                    showingRewards = true;
                }
                return false;
            }
        }
        if (count > 1)
        {
            if (GUI.Button(new Rect(x, panel.yMax - 54f, 110f, 34f), "上一页", pageStyle))
                keyPage = (keyPage + count - 1) % count;
            if (GUI.Button(new Rect(x + 120f, panel.yMax - 54f, 110f, 34f), "下一页", pageStyle))
                keyPage = (keyPage + 1) % count;
        }
        return false;
    }
}
