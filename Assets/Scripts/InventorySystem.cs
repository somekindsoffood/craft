using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public enum InventorySortMode
{
    Type,
    Value,
    Rank,
    Quality
}

[Serializable]
public enum InventoryCategory
{
    Equipment,
    Materials
}

[Serializable]
public sealed class InventoryItem
{
    public string id;
    public string displayName;
    public int quantity;
    public Color color;
    public EquipmentItem equipment;
    public GameItem item;

    public InventoryItem(string itemId, string name, int amount, Color itemColor)
    {
        id = itemId;
        displayName = name;
        quantity = amount;
        color = itemColor;
    }

    public InventoryItem(string itemId, string name, int amount, Color itemColor, EquipmentItem equipmentItem)
        : this(itemId, name, amount, itemColor)
    {
        equipment = equipmentItem;
    }

    public InventoryItem(string itemId, string name, int amount, Color itemColor, GameItem itemInstance)
        : this(itemId, name, amount, itemColor)
    {
        item = itemInstance;
    }
}

public sealed class InventorySystem
{
    public const int Columns = 10;
    public const int Rows = 5;
    public const int SlotsPerPage = Columns * Rows;

    private InventoryItem[][] pages;
    private int currentPage;
    private InventoryCategory activeCategory = InventoryCategory.Equipment;
    private int categoryPage;
    private InventorySortMode sortMode = InventorySortMode.Type;
    private int draggedPage = -1;
    private int draggedSlot = -1;
    private InventoryItem draggedItem;

    private sealed class InventorySlotRef
    {
        public int page;
        public int slot;
        public InventoryItem item;
    }

    private GUIStyle slotStyle;
    private GUIStyle itemStyle;
    private GUIStyle quantityStyle;
    private GUIStyle titleStyle;
    private GUIStyle pageStyle;
    private GUIStyle tooltipStyle;
    private GUIStyle tooltipTitleStyle;
    private Texture2D panelTexture;
    private Texture2D gridTexture;
    private Texture2D slotTexture;
    private Texture2D slotHoverTexture;
    private Texture2D slotBorderTexture;
    private Texture2D itemTexture;
    private Texture2D processingPointDotTexture;
    private Texture2D tooltipTexture;
    private Rect lastBounds;
    private InventoryItem hoveredItem;

    /// <summary>由宿主处理图纸物品的学习；返回 true 时从背包移除该图纸。</summary>
    public Func<InventoryItem, bool> BlueprintUseHandler { get; set; }
    public Func<string, bool> BlueprintIsUnlocked { get; set; }

    public int PageCount => pages.Length;
    public int CurrentPage => currentPage;
    public InventorySortMode SortMode => sortMode;
    public Rect Bounds => lastBounds;

    public Texture2D GridTexture => gridTexture;
    public Texture2D SlotTexture => slotTexture;
    public Texture2D SlotHoverTexture => slotHoverTexture;
    public Texture2D SlotBorderTexture => slotBorderTexture;
    public Texture2D ItemTexture => itemTexture;

    public void ChangePage(int delta)
    {
        currentPage = (currentPage + delta + pages.Length) % pages.Length;
    }

    public void OpenAtFirstPage()
    {
        CloseDrag();
        currentPage = 0;
        activeCategory = InventoryCategory.Equipment;
        categoryPage = 0;
    }

    public bool HasFreeSlot
    {
        get
        {
            for (int page = 0; page < pages.Length; page++)
            {
                for (int slot = 0; slot < SlotsPerPage; slot++)
                {
                    if (pages[page][slot] == null) return true;
                }
            }

            return false;
        }
    }

    /// <summary>为奖励或批量结算预留空格；背包页面按需增加，不移动现有物品。</summary>
    public void EnsureFreeSlots(int requiredFreeSlots)
    {
        requiredFreeSlots = Mathf.Max(0, requiredFreeSlots);
        int freeSlots = 0;
        for (int page = 0; page < pages.Length; page++)
        {
            for (int slot = 0; slot < SlotsPerPage; slot++)
            {
                if (pages[page][slot] == null) freeSlots++;
            }
        }

        while (freeSlots < requiredFreeSlots)
        {
            Array.Resize(ref pages, pages.Length + 1);
            pages[pages.Length - 1] = new InventoryItem[SlotsPerPage];
            freeSlots += SlotsPerPage;
        }
    }

    /// <summary>按已有同类栈的剩余容量，计算完整放入该物品还需要多少空格。</summary>
    public int GetAdditionalSlotsRequired(InventoryItem item)
    {
        if (item == null || item.quantity <= 0) return 0;
        if (!CanStack(item)) return Mathf.Max(1, item.quantity);

        int remaining = item.quantity;
        int maxStack = GetMaxStackSize(item);
        for (int page = 0; page < pages.Length && remaining > 0; page++)
        {
            for (int slot = 0; slot < SlotsPerPage && remaining > 0; slot++)
            {
                InventoryItem existing = pages[page][slot];
                if (!CanMerge(existing, item)) continue;
                int capacity = Mathf.Max(0, maxStack - existing.quantity);
                remaining -= Mathf.Min(remaining, capacity);
            }
        }

        if (remaining <= 0) return 0;
        return maxStack == int.MaxValue ? 1 : (remaining - 1) / maxStack + 1;
    }

    /// <summary>为一项批量奖励预留按堆叠上限拆分后所需的格子。</summary>
    public void EnsureCapacityFor(InventoryItem item)
    {
        EnsureFreeSlots(GetAdditionalSlotsRequired(item));
    }

    public bool AddItem(InventoryItem item)
    {
        if (item == null || item.quantity <= 0) return false;
        int requiredSlots = GetAdditionalSlotsRequired(item);
        if (CountFreeSlots() < requiredSlots) return false;

        if (!CanStack(item))
        {
            int individualRemaining = item.quantity;
            bool reuseIndividualSource = true;
            while (individualRemaining > 0)
            {
                InventoryItem individualItem = CreateSplitStack(item, 1, reuseIndividualSource);
                reuseIndividualSource = false;
                if (!TryPlaceInFirstFreeSlot(individualItem)) return false;
                individualRemaining--;
            }
            SortItems();
            return true;
        }

        int remaining = item.quantity;
        FillExistingStacks(item, ref remaining);
        bool reuseSource = true;
        int maxStack = GetMaxStackSize(item);
        while (remaining > 0)
        {
            int stackQuantity = maxStack == int.MaxValue
                ? remaining
                : Mathf.Min(remaining, maxStack);
            InventoryItem stack = CreateSplitStack(item, stackQuantity, reuseSource);
            reuseSource = false;
            if (!TryPlaceInFirstFreeSlot(stack)) return false;
            remaining -= stackQuantity;
        }

        SortItems();
        return true;
    }

    /// <summary>追加物品到背包末尾（不参与排序），用于交易区购买后保持购买顺序。</summary>
    public bool AddItemToEnd(InventoryItem item)
    {
        if (item == null || item.quantity <= 0) return false;

        int lastIndex = -1;
        for (int page = 0; page < pages.Length; page++)
        {
            for (int slot = 0; slot < SlotsPerPage; slot++)
            {
                if (pages[page][slot] != null)
                {
                    lastIndex = page * SlotsPerPage + slot;
                }
            }
        }

        int requiredSlots = GetAdditionalSlotsRequired(item);
        if (pages.Length * SlotsPerPage - lastIndex - 1 < requiredSlots) return false;

        if (!CanStack(item))
        {
            int individualRemaining = item.quantity;
            bool reuseIndividualSource = true;
            while (individualRemaining > 0)
            {
                int target = ++lastIndex;
                pages[target / SlotsPerPage][target % SlotsPerPage] =
                    CreateSplitStack(item, 1, reuseIndividualSource);
                reuseIndividualSource = false;
                currentPage = target / SlotsPerPage;
                individualRemaining--;
            }
            return true;
        }

        int remaining = item.quantity;
        FillExistingStacks(item, ref remaining);
        bool reuseSource = true;
        int maxStack = GetMaxStackSize(item);
        while (remaining > 0)
        {
            int stackQuantity = maxStack == int.MaxValue
                ? remaining
                : Mathf.Min(remaining, maxStack);
            int target = ++lastIndex;
            pages[target / SlotsPerPage][target % SlotsPerPage] =
                CreateSplitStack(item, stackQuantity, reuseSource);
            reuseSource = false;
            currentPage = target / SlotsPerPage;
            remaining -= stackQuantity;
        }

        return true;
    }

    public static int GetMaxStackSize(InventoryItem item)
    {
        if (item?.item == null || !item.item.IsStackable) return 1;
        return int.MaxValue;
    }

    private static bool CanStack(InventoryItem item)
    {
        return item?.item != null && item.item.IsStackable;
    }

    private static bool CanMerge(InventoryItem existing, InventoryItem incoming)
    {
        return existing?.item != null && incoming?.item != null &&
            existing.item.definitionId == incoming.item.definitionId &&
            existing.item.quality == incoming.item.quality;
    }

    private static bool IsForgingMaterialType(ItemType type)
    {
        return type == ItemType.Mineral || type == ItemType.Wood || type == ItemType.Metal ||
            type == ItemType.Leather || type == ItemType.Bone || type == ItemType.MagicStone ||
            type == ItemType.Fur || type == ItemType.Blood || type == ItemType.Soul ||
            type == ItemType.Cloth || type == ItemType.RawGem;
    }

    private int CountFreeSlots()
    {
        int count = 0;
        for (int page = 0; page < pages.Length; page++)
        {
            for (int slot = 0; slot < SlotsPerPage; slot++)
            {
                if (pages[page][slot] == null) count++;
            }
        }
        return count;
    }

    private void FillExistingStacks(InventoryItem incoming, ref int remaining)
    {
        int maxStack = GetMaxStackSize(incoming);
        for (int page = 0; page < pages.Length && remaining > 0; page++)
        {
            for (int slot = 0; slot < SlotsPerPage && remaining > 0; slot++)
            {
                InventoryItem existing = pages[page][slot];
                if (!CanMerge(existing, incoming)) continue;
                int capacity = Mathf.Max(0, maxStack - existing.quantity);
                int transferred = Mathf.Min(remaining, capacity);
                existing.quantity += transferred;
                remaining -= transferred;
            }
        }
    }

    private bool TryPlaceInFirstFreeSlot(InventoryItem item)
    {
        for (int page = 0; page < pages.Length; page++)
        {
            for (int slot = 0; slot < SlotsPerPage; slot++)
            {
                if (pages[page][slot] != null) continue;
                pages[page][slot] = item;
                currentPage = page;
                return true;
            }
        }
        return false;
    }

    private static InventoryItem CreateSplitStack(InventoryItem source, int quantity,
        bool reuseSource)
    {
        if (reuseSource)
        {
            source.quantity = quantity;
            return source;
        }

        GameItem itemCopy = source.item.Copy();
        itemCopy.instanceId = Guid.NewGuid().ToString("N");
        return new InventoryItem($"item_{itemCopy.instanceId}", source.displayName, quantity,
            source.color, itemCopy);
    }

    public InventoryItem FindItem(string definitionId)
    {
        if (string.IsNullOrWhiteSpace(definitionId)) return null;

        for (int page = 0; page < pages.Length; page++)
        {
            for (int slot = 0; slot < SlotsPerPage; slot++)
            {
                InventoryItem inventoryItem = pages[page][slot];
                if (inventoryItem?.item != null && inventoryItem.item.definitionId == definitionId)
                {
                    return inventoryItem;
                }
            }
        }

        return null;
    }

    public int GetQuantity(string definitionId)
    {
        if (string.IsNullOrWhiteSpace(definitionId)) return 0;

        int quantity = 0;
        for (int page = 0; page < pages.Length; page++)
        {
            for (int slot = 0; slot < SlotsPerPage; slot++)
            {
                InventoryItem inventoryItem = pages[page][slot];
                if (inventoryItem?.item != null && inventoryItem.item.definitionId == definitionId)
                {
                    quantity += Mathf.Max(0, inventoryItem.quantity);
                }
            }
        }

        return quantity;
    }

    public int GetQuantity(string definitionId, ItemQuality quality)
    {
        if (string.IsNullOrWhiteSpace(definitionId)) return 0;

        int quantity = 0;
        for (int page = 0; page < pages.Length; page++)
        {
            for (int slot = 0; slot < SlotsPerPage; slot++)
            {
                InventoryItem inventoryItem = pages[page][slot];
                if (inventoryItem?.item != null && inventoryItem.item.definitionId == definitionId &&
                    inventoryItem.item.quality == quality)
                {
                    quantity += Mathf.Max(0, inventoryItem.quantity);
                }
            }
        }
        return quantity;
    }

    /// <summary>返回背包中全部非空格子（用于交易区等界面展示）。</summary>
    public List<InventoryItem> GetItems()
    {
        var result = new List<InventoryItem>();
        for (int page = 0; page < pages.Length; page++)
        {
            for (int slot = 0; slot < SlotsPerPage; slot++)
            {
                InventoryItem inventoryItem = pages[page][slot];
                if (inventoryItem != null) result.Add(inventoryItem);
            }
        }
        return result;
    }

    /// <summary>按页与槽位直接取背包格子内容（用于交易区等网格展示）。</summary>
    public InventoryItem GetSlot(int page, int slot)
    {
        if (page < 0 || page >= pages.Length || slot < 0 || slot >= SlotsPerPage)
        {
            return null;
        }
        return pages[page][slot];
    }

    /// <summary>从背包移除指定物品实例。</summary>
    public bool RemoveItem(InventoryItem item)
    {
        if (item == null) return false;

        for (int page = 0; page < pages.Length; page++)
        {
            for (int slot = 0; slot < SlotsPerPage; slot++)
            {
                if (ReferenceEquals(pages[page][slot], item))
                {
                    pages[page][slot] = null;
                    SortItems();
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>从指定背包格扣除数量；装备也允许以数量堆叠的形式提交任务。</summary>
    public bool TryRemoveItemQuantity(InventoryItem item, int amount)
    {
        if (item == null || amount <= 0) return false;

        for (int page = 0; page < pages.Length; page++)
        {
            for (int slot = 0; slot < SlotsPerPage; slot++)
            {
                if (!ReferenceEquals(pages[page][slot], item)) continue;
                if (item.quantity < amount) return false;
                item.quantity -= amount;
                if (item.quantity <= 0) pages[page][slot] = null;
                SortItems();
                return true;
            }
        }

        return false;
    }

    public bool HasItem(string definitionId, int requiredAmount = 1)
    {
        return requiredAmount <= 0 || GetQuantity(definitionId) >= requiredAmount;
    }

    public int GetConsumableQuantity(string definitionId)
    {
        return GetConsumableQuantity(definitionId, ItemQualityRules.AllMask);
    }

    public int GetConsumableQuantity(string definitionId, int qualityMask)
    {
        if (string.IsNullOrWhiteSpace(definitionId)) return 0;

        int quantity = 0;
        for (int page = 0; page < pages.Length; page++)
        {
            for (int slot = 0; slot < SlotsPerPage; slot++)
            {
                InventoryItem inventoryItem = pages[page][slot];
                if (inventoryItem?.item != null && inventoryItem.item.definitionId == definitionId &&
                    inventoryItem.item.IsConsumableItem &&
                    ItemQualityRules.Includes(qualityMask, inventoryItem.item.quality))
                {
                    quantity += Mathf.Max(0, inventoryItem.quantity);
                }
            }
        }

        return quantity;
    }

    public bool HasConsumableItem(string definitionId, int requiredAmount = 1)
    {
        return requiredAmount <= 0 || GetConsumableQuantity(definitionId) >= requiredAmount;
    }

    public bool HasTool(string toolId, ToolCapability capability = ToolCapability.None)
    {
        InventoryItem inventoryItem = FindItem(toolId);
        if (inventoryItem?.item == null || inventoryItem.quantity <= 0 || !inventoryItem.item.IsTool)
        {
            return false;
        }

        return capability == ToolCapability.None || inventoryItem.item.Supports(capability);
    }

    public bool TryConsumeItem(string definitionId, int amount)
    {
        return TryConsumeItem(definitionId, amount, out _);
    }

    /// <summary>扣除物品并记录实际消耗的品质与数量，供可取消队列完整返还。</summary>
    public bool TryConsumeItem(string definitionId, int amount,
        out List<InventoryItem> consumedItems)
    {
        consumedItems = new List<InventoryItem>();
        if (amount <= 0) return true;
        if (!HasConsumableItem(definitionId, amount)) return false;

        int remaining = amount;
        for (int page = 0; page < pages.Length && remaining > 0; page++)
        {
            for (int slot = 0; slot < SlotsPerPage && remaining > 0; slot++)
            {
                InventoryItem inventoryItem = pages[page][slot];
                if (inventoryItem?.item == null ||
                    inventoryItem.item.definitionId != definitionId ||
                    !inventoryItem.item.IsConsumableItem)
                {
                    continue;
                }

                int removed = Mathf.Min(remaining, inventoryItem.quantity);
                GameItem consumedItem = inventoryItem.item.Copy();
                consumedItem.instanceId = Guid.NewGuid().ToString("N");
                consumedItems.Add(new InventoryItem(
                    $"item_{consumedItem.instanceId}", inventoryItem.displayName,
                    removed, inventoryItem.color, consumedItem));
                inventoryItem.quantity -= removed;
                remaining -= removed;
                if (inventoryItem.quantity <= 0) pages[page][slot] = null;
            }
        }

        if (remaining != 0) return false;
        SortItems();
        return true;
    }

    /// <summary>只消耗已启用品质，并按玩家选择从低到高或从高到低扣除。</summary>
    public bool TryConsumeItem(string definitionId, int amount, int qualityMask,
        bool preferHighQuality, out List<InventoryItem> consumedItems)
    {
        consumedItems = new List<InventoryItem>();
        if (amount <= 0) return true;
        if (GetConsumableQuantity(definitionId, qualityMask) < amount) return false;

        int remaining = amount;
        IReadOnlyList<ItemQuality> qualities = ItemQualityRules.Qualities;
        for (int qualityIndex = 0; qualityIndex < qualities.Count && remaining > 0; qualityIndex++)
        {
            int orderedIndex = preferHighQuality
                ? qualities.Count - 1 - qualityIndex
                : qualityIndex;
            ItemQuality quality = qualities[orderedIndex];
            if (!ItemQualityRules.Includes(qualityMask, quality)) continue;

            for (int page = 0; page < pages.Length && remaining > 0; page++)
            {
                for (int slot = 0; slot < SlotsPerPage && remaining > 0; slot++)
                {
                    InventoryItem inventoryItem = pages[page][slot];
                    if (inventoryItem?.item == null ||
                        inventoryItem.item.definitionId != definitionId ||
                        !inventoryItem.item.IsConsumableItem ||
                        inventoryItem.item.quality != quality)
                    {
                        continue;
                    }

                    int removed = Mathf.Min(remaining, inventoryItem.quantity);
                    GameItem consumedItem = inventoryItem.item.Copy();
                    consumedItem.instanceId = Guid.NewGuid().ToString("N");
                    consumedItems.Add(new InventoryItem(
                        $"item_{consumedItem.instanceId}", inventoryItem.displayName,
                        removed, inventoryItem.color, consumedItem));
                    inventoryItem.quantity -= removed;
                    remaining -= removed;
                    if (inventoryItem.quantity <= 0)
                    {
                        pages[page][slot] = null;
                    }
                }
            }
        }

        if (remaining != 0) return false;
        SortItems();
        return true;
    }

    public bool IsPointerOverUI(Vector2 point)
    {
        return lastBounds.Contains(point);
    }

    public void CloseDrag()
    {
        draggedItem = null;
        draggedPage = -1;
        draggedSlot = -1;
    }

    public InventorySystem(int pageCount = 2)
        : this(pageCount, true)
    {
    }

    public InventorySystem(int pageCount, bool seedDemoItems)
    {
        pages = new InventoryItem[Mathf.Max(1, pageCount)][];
        for (int page = 0; page < pages.Length; page++)
        {
            pages[page] = new InventoryItem[SlotsPerPage];
        }

        if (seedDemoItems)
        {
            SeedDemoItems();
        }
        CreateTextures();
    }

    public bool Draw(Rect screenRect)
    {
        EnsureStyles();
        float width = Mathf.Min(Mathf.Max(Columns * 24f + 42f, screenRect.width - 24f), 1040f);
        float availableHeight = Mathf.Max(Columns * 2f, screenRect.height - 188f);
        float slotSize = Mathf.Floor(Mathf.Min(62f,
            (width - 50f) / Columns,
            availableHeight / Rows));
        float gridWidth = slotSize * Columns;
        float panelWidth = gridWidth + 42f;
        float panelHeight = slotSize * Rows + 170f;
        float left = Mathf.Round(screenRect.x + (screenRect.width - panelWidth) * 0.5f);
        // Keep the panel bottom above the navigation bar, even in a short Game view.
        float top = Mathf.Round(screenRect.yMax - panelHeight - 18f);
        lastBounds = new Rect(left, top, panelWidth, panelHeight);

        FantasyUITheme.DrawPanel(lastBounds);
        FantasyUITheme.DrawPageBackground(lastBounds);
        GUI.Label(new Rect(left + 18f, top + 12f, 260f, 24f), "背包", titleStyle);
        bool closeRequested = GUI.Button(
            new Rect(lastBounds.xMax - 38f, lastBounds.y + 8f, 28f, 28f),
            "x",
            pageStyle);
        if (closeRequested)
        {
            CloseDrag();
            hoveredItem = null;
            return true;
        }

        float categoryTop = top + 40f;
        float categoryGap = 6f;
        float categoryButtonWidth = (panelWidth - 42f - categoryGap) * 0.5f;
        DrawCategoryButton(new Rect(left + 21f, categoryTop, categoryButtonWidth, 30f),
            "装备", InventoryCategory.Equipment);
        DrawCategoryButton(new Rect(left + 21f + categoryButtonWidth + categoryGap,
            categoryTop, categoryButtonWidth, 30f), "材料", InventoryCategory.Materials);

        float sortTop = top + 76f;
        float sortGap = 4f;
        float sortButtonWidth = (panelWidth - 42f - sortGap * 3f) / 4f;
        DrawSortButton(new Rect(left + 21f, sortTop, sortButtonWidth, 28f), "类型",
            InventorySortMode.Type);
        DrawSortButton(new Rect(left + 21f + (sortButtonWidth + sortGap), sortTop,
            sortButtonWidth, 28f), "价值", InventorySortMode.Value);
        DrawSortButton(new Rect(left + 21f + (sortButtonWidth + sortGap) * 2f, sortTop,
            sortButtonWidth, 28f), "位阶", InventorySortMode.Rank);
        DrawSortButton(new Rect(left + 21f + (sortButtonWidth + sortGap) * 3f, sortTop,
            sortButtonWidth, 28f), "品质", InventorySortMode.Quality);

        float gridLeft = left + 21f;
        List<InventorySlotRef> categorySlots = GetCategorySlots(activeCategory);
        int categoryPageCount = Mathf.Max(1,
            Mathf.CeilToInt(categorySlots.Count / (float)SlotsPerPage));
        categoryPage = Mathf.Clamp(categoryPage, 0, categoryPageCount - 1);
        GUI.Label(new Rect(left + panelWidth - 210f, top + 13f, 160f, 24f),
            $"第 {categoryPage + 1} / {categoryPageCount} 页", slotStyle);

        float gridTop = top + 114f;
        GUI.DrawTexture(new Rect(gridLeft - 5f, gridTop - 5f, gridWidth + 7f, slotSize * Rows + 7f), gridTexture);
        Event current = Event.current;
        hoveredItem = null;

        if (draggedItem != null && current.type == EventType.MouseUp &&
            current.button == 0 && !lastBounds.Contains(current.mousePosition))
        {
            CloseDrag();
            current.Use();
        }

        for (int row = 0; row < Rows; row++)
        {
            for (int column = 0; column < Columns; column++)
            {
                int slot = row * Columns + column;
                Rect slotRect = new Rect(
                    gridLeft + column * slotSize,
                    gridTop + row * slotSize,
                    slotSize - 3f,
                    slotSize - 3f);
                int categoryIndex = categoryPage * SlotsPerPage + slot;
                InventorySlotRef slotRef = categoryIndex < categorySlots.Count
                    ? categorySlots[categoryIndex]
                    : null;
                DrawSlot(slotRect, slotRef?.item);

                if (draggedItem == null && slotRect.Contains(current.mousePosition) &&
                    slotRef?.item != null)
                {
                    hoveredItem = slotRef.item;
                }

                if (current.type == EventType.MouseDown && current.button == 0 && slotRect.Contains(current.mousePosition))
                {
                    InventoryItem slotItem = slotRef?.item;
                    string blueprintId = null;
                    bool isBlueprint = slotItem?.item != null &&
                        (EquipmentBlueprintItemRules.TryGetEquipmentDefinitionId(
                            slotItem.item.definitionId, out blueprintId) ||
                         GemBlueprintItemRules.TryGetGemDefinitionId(
                            slotItem.item.definitionId, out blueprintId));
                    bool isUnlearnedBlueprint = isBlueprint &&
                        !(BlueprintIsUnlocked?.Invoke(blueprintId) ?? false);
                    if (isUnlearnedBlueprint)
                    {
                        if (current.clickCount >= 2) BlueprintUseHandler?.Invoke(slotItem);
                    }
                    else if (slotRef != null)
                    {
                        BeginDrag(slotRef.page, slotRef.slot);
                    }
                    current.Use();
                }
                else if (current.type == EventType.MouseUp && current.button == 0 && slotRect.Contains(current.mousePosition))
                {
                    if (slotRef == null)
                    {
                        CloseDrag();
                    }
                    else
                    {
                        Drop(slotRef.page, slotRef.slot);
                    }
                    current.Use();
                }
            }
        }

        if (draggedItem != null && current.type == EventType.MouseUp && current.button == 0)
        {
            CloseDrag();
            current.Use();
        }

        Rect previous = new Rect(left + 18f, top + panelHeight - 42f, 100f, 28f);
        Rect next = new Rect(left + panelWidth - 118f, top + panelHeight - 42f, 100f, 28f);
        if (GUI.Button(previous, "‹ 上一页", pageStyle))
        {
            CloseDrag();
            categoryPage = (categoryPage - 1 + categoryPageCount) % categoryPageCount;
        }
        if (GUI.Button(next, "下一页 ›", pageStyle))
        {
            CloseDrag();
            categoryPage = (categoryPage + 1) % categoryPageCount;
        }

        if (draggedItem != null && current.type == EventType.Repaint)
        {
            Rect cursorRect = new Rect(current.mousePosition.x - slotSize * 0.5f,
                current.mousePosition.y - slotSize * 0.5f, slotSize - 3f, slotSize - 3f);
            DrawItem(cursorRect, draggedItem, true);
        }
        return false;
    }

    /// <summary>在宿主绘制完所有普通界面后调用，确保提示框处于最上层。</summary>
    public void DrawTooltipOverlay()
    {
        if (hoveredItem == null || draggedItem != null || Event.current.type != EventType.Repaint)
        {
            return;
        }

        DrawTooltip(hoveredItem);
    }

    private void EnsureStyles()
    {
        titleStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = FantasyUITheme.Text }
        };
        pageStyle ??= FantasyUITheme.CreateButtonStyle(12);
        pageStyle.padding = new RectOffset(4, 4, 0, 0);
        itemStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.white }
        };
        quantityStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.white }
        };
        slotStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = FantasyUITheme.Text }
        };
        tooltipStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            wordWrap = true,
            normal = { textColor = new Color(0.88f, 0.88f, 0.82f) }
        };
        tooltipTitleStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(0.97f, 0.84f, 0.45f) }
        };
    }

    private void DrawSlot(Rect rect, InventoryItem item)
    {
        bool hovered = rect.Contains(Event.current.mousePosition);
        FantasyUITheme.DrawSlot(rect, hovered);
        if (item != null && item != draggedItem)
        {
            DrawItem(rect, item, false);
        }
    }

    private void DrawItem(Rect rect, InventoryItem item, bool dragging)
    {
        Color oldColor = GUI.color;
        GUI.color = item.color;
        GUI.DrawTexture(new Rect(rect.x + 9f, rect.y + 8f, rect.width - 18f, rect.height - 18f), itemTexture);
        GUI.color = oldColor;
        GUI.Label(new Rect(rect.x + 5f, rect.y + 4f, rect.width - 10f, rect.height - 8f),
            item.displayName.Substring(0, Mathf.Min(3, item.displayName.Length)).ToUpperInvariant(), itemStyle);
        if (item.quantity > 1)
        {
            GUI.Label(new Rect(rect.xMax - 32f, rect.yMax - 23f, 28f, 20f), item.quantity.ToString(), quantityStyle);
        }
        DrawMaterialQualityFrame(rect, item);
        if (item.equipment != null)
        {
            DrawEquipmentProcessingPoints(rect, item.equipment);
        }
    }

    public void DrawEquipmentProcessingPoints(Rect rect, EquipmentItem equipment)
    {
        int points = Mathf.Max(0, equipment.processingPoints);
        if (points <= 0 || processingPointDotTexture == null) return;

        const float diameter = 7f;
        const float gap = 3f;
        float left = rect.xMax - 6f - points * diameter - (points - 1) * gap;
        for (int index = 0; index < points; index++)
        {
            GUI.DrawTexture(new Rect(left + index * (diameter + gap), rect.y + 5f,
                diameter, diameter), processingPointDotTexture);
        }
    }

    public void DrawMaterialQualityFrame(Rect rect, InventoryItem item)
    {
        if (item?.item == null ||
            (!IsForgingMaterialType(item.item.type) && item.item.type != ItemType.BuildingMaterial &&
             item.item.type != ItemType.Gem))
        {
            return;
        }

        Color frameColor = item.item.quality switch
        {
            ItemQuality.Impure => new Color(0.46f, 0.39f, 0.31f),
            ItemQuality.Normal => new Color(0.72f, 0.75f, 0.74f),
            ItemQuality.Fine => new Color(0.30f, 0.72f, 0.38f),
            ItemQuality.Pure => new Color(0.27f, 0.58f, 0.92f),
            ItemQuality.Perfect => new Color(0.96f, 0.73f, 0.20f),
            _ => Color.white
        };
        const float thickness = 3f;
        Color oldColor = GUI.color;
        GUI.color = frameColor;
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness), itemTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), itemTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height), itemTexture);
        GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), itemTexture);
        GUI.color = oldColor;
    }

    private void BeginDrag(int page, int slot)
    {
        if (page < 0 || page >= pages.Length || slot < 0 || slot >= SlotsPerPage ||
            pages[page][slot] == null)
        {
            return;
        }

        draggedPage = page;
        draggedSlot = slot;
        draggedItem = pages[page][slot];
    }

    private void Drop(int targetPage, int targetSlot)
    {
        if (draggedItem == null)
        {
            return;
        }

        bool sourceIsValid = draggedPage >= 0 && draggedPage < pages.Length &&
            draggedSlot >= 0 && draggedSlot < SlotsPerPage &&
            ReferenceEquals(pages[draggedPage][draggedSlot], draggedItem);
        bool targetIsValid = targetPage >= 0 && targetPage < pages.Length &&
            targetSlot >= 0 && targetSlot < SlotsPerPage;
        if (sourceIsValid && targetIsValid &&
            (draggedPage != targetPage || draggedSlot != targetSlot))
        {
            InventoryItem target = pages[targetPage][targetSlot];
            pages[targetPage][targetSlot] = draggedItem;
            pages[draggedPage][draggedSlot] = target;
        }

        CloseDrag();
    }

    private List<InventorySlotRef> GetCategorySlots(InventoryCategory category)
    {
        var result = new List<InventorySlotRef>();
        for (int page = 0; page < pages.Length; page++)
        {
            for (int slot = 0; slot < SlotsPerPage; slot++)
            {
                InventoryItem item = pages[page][slot];
                if (item == null || (category == InventoryCategory.Equipment) !=
                    (item.equipment != null))
                {
                    continue;
                }

                result.Add(new InventorySlotRef
                {
                    page = page,
                    slot = slot,
                    item = item
                });
            }
        }
        return result;
    }

    private void DrawCategoryButton(Rect rect, string text, InventoryCategory category)
    {
        bool selected = activeCategory == category;
        FantasyUITheme.DrawSelection(rect, selected, rect.Contains(Event.current.mousePosition));
        bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        GUI.Label(rect, text, slotStyle);
        if (clicked && !selected)
        {
            CloseDrag();
            activeCategory = category;
            categoryPage = 0;
        }
    }

    private void DrawSortButton(Rect rect, string text, InventorySortMode mode)
    {
        bool selected = sortMode == mode;
        FantasyUITheme.DrawSelection(rect, selected, rect.Contains(Event.current.mousePosition));
        bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        GUI.Label(rect, text, slotStyle);
        if (clicked && !selected)
        {
            CloseDrag();
            sortMode = mode;
            SortItems();
        }
    }

    private void SortItems()
    {
        var items = new List<InventoryItem>();
        for (int page = 0; page < pages.Length; page++)
        {
            for (int slot = 0; slot < SlotsPerPage; slot++)
            {
                if (pages[page][slot] != null)
                {
                    items.Add(pages[page][slot]);
                }

                pages[page][slot] = null;
            }
        }

        items.Sort(CompareItems);
        for (int index = 0; index < items.Count; index++)
        {
            int page = index / SlotsPerPage;
            int slot = index % SlotsPerPage;
            pages[page][slot] = items[index];
        }

        if (items.Count > 0)
        {
            int lastItemPage = (items.Count - 1) / SlotsPerPage;
            currentPage = Mathf.Clamp(currentPage, 0, lastItemPage);
        }
        else
        {
            currentPage = 0;
        }
    }

    private int CompareItems(InventoryItem left, InventoryItem right)
    {
        int result;
        switch (sortMode)
        {
            case InventorySortMode.Value:
                result = GetValue(right).CompareTo(GetValue(left));
                break;
            case InventorySortMode.Rank:
                result = GetRank(right).CompareTo(GetRank(left));
                break;
            case InventorySortMode.Quality:
                result = GetQuality(right).CompareTo(GetQuality(left));
                break;
            default:
                result = string.Compare(GetTypeLabel(left), GetTypeLabel(right),
                    StringComparison.Ordinal);
                break;
        }

        if (result != 0) return result;
        return string.Compare(left.displayName, right.displayName, StringComparison.Ordinal);
    }

    private static string GetTypeLabel(InventoryItem item)
    {
        if (item.item != null) return item.item.TypeLabel;
        if (item.equipment != null) return GetEquipmentTypeLabel(item.equipment.type);
        return "杂项";
    }

    private static int GetValue(InventoryItem item)
    {
        if (item.item != null) return item.item.value;
        if (item.equipment != null) return item.equipment.value;
        return 0;
    }

    private static int GetRank(InventoryItem item)
    {
        if (item.item != null) return item.item.rank;
        if (item.equipment != null) return item.equipment.rank;
        return 0;
    }

    private static int GetQuality(InventoryItem item)
    {
        if (item.item != null) return (int)item.item.quality;
        if (item.equipment != null) return (int)item.equipment.quality;
        return 0;
    }

    private static string GetEquipmentTypeLabel(EquipmentType type)
    {
        return type switch
        {
            EquipmentType.Weapon => "武器",
            EquipmentType.Armor => "护甲",
            EquipmentType.Helmet => "头盔",
            EquipmentType.Shield => "盾牌",
            EquipmentType.Accessory => "饰品",
            _ => "杂项"
        };
    }

    private void SeedDemoItems()
    {
        GameItem ironOre = ItemRegistry.CreateInstance("iron_ore_001");
        GameItem hardwood = ItemRegistry.CreateInstance("hardwood_001");
        pages[0][0] = ironOre?.ToInventoryItem(5);
        pages[0][1] = hardwood?.ToInventoryItem(8);
    }

    private void CreateTextures()
    {
        panelTexture = MakeTexture(FantasyUITheme.Background);
        gridTexture = MakeTexture(new Color(0.19f, 0.20f, 0.19f, 1f));
        slotTexture = MakeTexture(new Color(0.27f, 0.28f, 0.27f, 1f));
        slotHoverTexture = MakeTexture(new Color(0.36f, 0.34f, 0.27f, 1f));
        slotBorderTexture = MakeTexture(new Color(0.11f, 0.12f, 0.11f, 1f));
        itemTexture = MakeTexture(Color.white);
        tooltipTexture = MakeTexture(new Color(0.09f, 0.10f, 0.09f, 0.96f));
        processingPointDotTexture = MakeDotTexture(new Color(0.25f, 0.92f, 0.38f, 1f));
    }

    private static Texture2D MakeDotTexture(Color color)
    {
        const int size = 16;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color[size * size];
        float center = (size - 1) * 0.5f;
        float radius = size * 0.43f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                pixels[y * size + x] = dx * dx + dy * dy <= radius * radius
                    ? color
                    : new Color(0f, 0f, 0f, 0f);
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }

    private static Texture2D MakeTexture(Color color)
    {
        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }

    private void DrawTooltip(InventoryItem item)
    {
        if (item == null) return;

        float width = 220f;
        float height;
        string title;
        List<string> lines;

        if (item.equipment != null)
        {
            EquipmentItem equipment = item.equipment;
            title = equipment.displayName;
            lines = new List<string>
            {
                $"品质：{equipment.QualityLabel}",
                $"位阶：{equipment.rank}",
                $"类型：{GetEquipmentTypeLabel(equipment.type)}",
                $"价值：{equipment.value}",
                $"镶嵌凹槽：{equipment.GetUsedSocketCount()}/{equipment.socketCount}",
                $"剩余加工次数：{equipment.processingPoints}",
                $"魔力：{equipment.magicValue}",
                $"符文片段：{equipment.runeFragments}",
                $"强化部件：{equipment.enhancementPart}",
                $"装饰部位：{equipment.decorationPart}",
                $"锻造/制作/加工：{equipment.forgingLevel}/{equipment.craftingLevel}/{equipment.processingLevel}",
                $"附魔/装饰：{equipment.enchantmentLevel}/{equipment.decorationLevel}"
            };
            if (equipment.socketedGems != null)
            {
                foreach (GameItem gem in equipment.socketedGems)
                {
                    if (gem?.gemAttributes == null) continue;
                    lines.Add($"宝石：{gem.displayName}  " +
                        $"质量{gem.gemAttributes.quality} 光泽{gem.gemAttributes.luster} " +
                        $"花纹{gem.gemAttributes.pattern} " +
                        $"占用{gem.gemAttributes.sourceStoneCount}槽");
                }
            }
            foreach (string stat in equipment.CombatStats.FormatParts())
            {
                lines.Add($"属性：{stat}");
            }
        }
        else if (item.item != null)
        {
            GameItem gameItem = item.item;
            int maxStack = GetMaxStackSize(item);
            string quantityLabel = maxStack == int.MaxValue
                ? item.quantity.ToString()
                : $"{item.quantity} / {maxStack}";
            title = gameItem.displayName;
            lines = new List<string>
            {
                $"类型：{gameItem.TypeLabel}",
                gameItem.type == ItemType.RawGem
                    ? "类别：并列原石类型"
                    : gameItem.type == ItemType.ProcessingSupply
                    ? $"等级：{gameItem.rank}"
                    : $"位阶：{gameItem.rank}",
                $"品质：{gameItem.QualityLabel}",
                $"价值：{gameItem.value}",
                $"数量：{quantityLabel}"
            };
            if (gameItem.type == ItemType.Gem && gameItem.gemAttributes != null)
            {
                lines.Add(gameItem.gemAttributes.Format());
            }
            if (gameItem.type == ItemType.ProcessingSupply)
            {
                lines.Add($"类别：{ProcessingSupplyRules.KindLabel(gameItem.processingSupplyKind)}");
                lines.Add($"适用装备：{ProcessingSupplyRules.EquipmentRankLabel(gameItem.rank)}");
            }
            if (gameItem.type == ItemType.RawGem && gameItem.rawGemAttributes != null)
            {
                lines.Add(RawGemRules.AttributeText(gameItem));
            }
            if (EquipmentBlueprintItemRules.TryGetEquipmentDefinitionId(
                gameItem.definitionId, out string equipmentId))
            {
                lines.Add(BlueprintIsUnlocked?.Invoke(equipmentId) ?? false
                    ? "该图纸已经学习。"
                    : "双击图纸即可学习。");
            }
            else if (GemBlueprintItemRules.TryGetGemDefinitionId(
                gameItem.definitionId, out string gemId))
            {
                lines.Add(BlueprintIsUnlocked?.Invoke(gemId) ?? false
                    ? "该宝石图纸已经学习。"
                    : "双击图纸即可学习。");
            }
        }
        else
        {
            title = item.displayName;
            lines = new List<string> { $"数量：{item.quantity}" };
        }

        height = 26f + lines.Count * 20f + 12f;
        Vector2 mouse = Event.current.mousePosition;
        const float screenMargin = 8f;
        const float cursorGap = 16f;
        float tooltipX = mouse.x + cursorGap;
        if (tooltipX + width > Screen.width - screenMargin)
        {
            tooltipX = mouse.x - width - cursorGap;
        }
        tooltipX = Mathf.Clamp(tooltipX, screenMargin, Screen.width - width - screenMargin);

        // 优先向下显示；下方空间不足时从鼠标上方展开，避免提示框被底部界面覆盖。
        float tooltipY = mouse.y + cursorGap;
        if (tooltipY + height > Screen.height - screenMargin)
        {
            tooltipY = mouse.y - height - cursorGap;
        }
        tooltipY = Mathf.Clamp(tooltipY, screenMargin, Screen.height - height - screenMargin);
        Rect tooltipRect = new Rect(tooltipX, tooltipY, width, height);

        FantasyUITheme.DrawPanel(tooltipRect);
        GUI.Label(new Rect(tooltipRect.x + 10f, tooltipRect.y + 6f, width - 20f, 22f),
            title, tooltipTitleStyle);
        float lineTop = tooltipRect.y + 30f;
        foreach (string line in lines)
        {
            GUI.Label(new Rect(tooltipRect.x + 10f, lineTop, width - 20f, 18f), line, tooltipStyle);
            lineTop += 20f;
        }
    }

    public void Dispose()
    {
        Destroy(panelTexture);
        Destroy(gridTexture);
        Destroy(slotTexture);
        Destroy(slotHoverTexture);
        Destroy(slotBorderTexture);
        Destroy(itemTexture);
        Destroy(tooltipTexture);
    }

    private static void Destroy(UnityEngine.Object target)
    {
        if (target != null)
        {
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(target);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(target);
            }
        }
    }
}
