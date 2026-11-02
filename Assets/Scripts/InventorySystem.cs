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
    private InventorySortMode sortMode = InventorySortMode.Type;
    private int draggedSlot = -1;
    private InventoryItem draggedItem;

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
    private Texture2D tooltipTexture;
    private Rect lastBounds;
    private InventoryItem hoveredItem;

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

    public bool AddItem(InventoryItem item)
    {
        if (item == null) return false;

        // 材料类物品可堆叠：优先与已有的同类材料合并数量
        if (item.item != null && item.item.IsConsumableItem)
        {
            for (int page = 0; page < pages.Length; page++)
            {
                for (int slot = 0; slot < SlotsPerPage; slot++)
                {
                    InventoryItem existing = pages[page][slot];
                    if (existing?.item != null &&
                        existing.item.definitionId == item.item.definitionId &&
                        existing.item.quality == item.item.quality)
                    {
                        existing.quantity += Mathf.Max(0, item.quantity);
                        SortItems();
                        return true;
                    }
                }
            }
        }

        for (int page = 0; page < pages.Length; page++)
        {
            for (int slot = 0; slot < SlotsPerPage; slot++)
            {
                if (pages[page][slot] != null) continue;
                pages[page][slot] = item;
                currentPage = page;
                SortItems();
                return true;
            }
        }

        return false;
    }

    /// <summary>追加物品到背包末尾（不参与排序），用于交易区购买后保持购买顺序。</summary>
    public bool AddItemToEnd(InventoryItem item)
    {
        if (item == null) return false;

        // 材料类物品可堆叠：优先与已有的同类材料合并数量（保持原位置）。
        if (item.item != null && item.item.IsConsumableItem)
        {
            for (int page = 0; page < pages.Length; page++)
            {
                for (int slot = 0; slot < SlotsPerPage; slot++)
                {
                    InventoryItem existing = pages[page][slot];
                    if (existing?.item != null &&
                        existing.item.definitionId == item.item.definitionId &&
                        existing.item.quality == item.item.quality)
                    {
                        existing.quantity += Mathf.Max(0, item.quantity);
                        return true;
                    }
                }
            }
        }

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

        int target = lastIndex + 1;
        if (target >= pages.Length * SlotsPerPage) return false;

        pages[target / SlotsPerPage][target % SlotsPerPage] = item;
        currentPage = target / SlotsPerPage;
        return true;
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
        if (string.IsNullOrWhiteSpace(definitionId)) return 0;

        int quantity = 0;
        for (int page = 0; page < pages.Length; page++)
        {
            for (int slot = 0; slot < SlotsPerPage; slot++)
            {
                InventoryItem inventoryItem = pages[page][slot];
                if (inventoryItem?.item != null && inventoryItem.item.definitionId == definitionId &&
                    inventoryItem.item.IsConsumableItem)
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
        if (amount <= 0) return true;
        if (!HasConsumableItem(definitionId, amount)) return false;

        int remaining = amount;
        for (int page = 0; page < pages.Length && remaining > 0; page++)
        {
            for (int slot = 0; slot < SlotsPerPage && remaining > 0; slot++)
            {
                InventoryItem inventoryItem = pages[page][slot];
                if (inventoryItem?.item == null || inventoryItem.item.definitionId != definitionId ||
                    !inventoryItem.item.IsConsumableItem)
                {
                    continue;
                }

                int removed = Mathf.Min(remaining, inventoryItem.quantity);
                inventoryItem.quantity -= removed;
                remaining -= removed;
                if (inventoryItem.quantity <= 0)
                {
                    pages[page][slot] = null;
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
        if (draggedItem == null) return;
        pages[currentPage][Mathf.Max(0, draggedSlot)] = draggedItem;
        draggedItem = null;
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
        float availableHeight = Mathf.Max(Columns * 2f, screenRect.height - 152f);
        float slotSize = Mathf.Floor(Mathf.Min(62f,
            (width - 50f) / Columns,
            availableHeight / Rows));
        float gridWidth = slotSize * Columns;
        float panelWidth = gridWidth + 42f;
        float panelHeight = slotSize * Rows + 134f;
        float left = Mathf.Round(screenRect.x + (screenRect.width - panelWidth) * 0.5f);
        // Keep the panel bottom above the navigation bar, even in a short Game view.
        float top = Mathf.Round(screenRect.yMax - panelHeight - 18f);
        lastBounds = new Rect(left, top, panelWidth, panelHeight);

        GUI.DrawTexture(lastBounds, panelTexture);
        GUI.Label(new Rect(left + 18f, top + 12f, 260f, 24f), "INVENTORY", titleStyle);
        GUI.Label(new Rect(left + panelWidth - 210f, top + 13f, 160f, 24f),
            $"PAGE {currentPage + 1} / {pages.Length}", pageStyle);

        bool closeRequested = GUI.Button(
            new Rect(lastBounds.xMax - 38f, lastBounds.y + 8f, 28f, 28f),
            "x",
            pageStyle);
        if (closeRequested)
        {
            CloseDrag();
            return true;
        }

        float sortTop = top + 40f;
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
        float gridTop = top + 78f;
        GUI.DrawTexture(new Rect(gridLeft - 5f, gridTop - 5f, gridWidth + 7f, slotSize * Rows + 7f), gridTexture);
        Event current = Event.current;
        hoveredItem = null;

        if (draggedItem != null && current.type == EventType.MouseUp &&
            current.button == 0 && !lastBounds.Contains(current.mousePosition))
        {
            pages[currentPage][Mathf.Max(0, draggedSlot)] = draggedItem;
            draggedItem = null;
            draggedSlot = -1;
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
                DrawSlot(slotRect, slot);

                if (draggedItem == null && slotRect.Contains(current.mousePosition) &&
                    pages[currentPage][slot] != null)
                {
                    hoveredItem = pages[currentPage][slot];
                }

                if (current.type == EventType.MouseDown && current.button == 0 && slotRect.Contains(current.mousePosition))
                {
                    BeginDrag(slot);
                    current.Use();
                }
                else if (current.type == EventType.MouseUp && current.button == 0 && slotRect.Contains(current.mousePosition))
                {
                    Drop(slot);
                    current.Use();
                }
            }
        }

        Rect previous = new Rect(left + 18f, top + panelHeight - 42f, 100f, 28f);
        Rect next = new Rect(left + panelWidth - 118f, top + panelHeight - 42f, 100f, 28f);
        if (GUI.Button(previous, "< PREVIOUS", pageStyle))
        {
            currentPage = (currentPage - 1 + pages.Length) % pages.Length;
        }
        if (GUI.Button(next, "NEXT >", pageStyle))
        {
            currentPage = (currentPage + 1) % pages.Length;
        }

        if (draggedItem != null && current.type == EventType.Repaint)
        {
            Rect cursorRect = new Rect(current.mousePosition.x - slotSize * 0.5f,
                current.mousePosition.y - slotSize * 0.5f, slotSize - 3f, slotSize - 3f);
            DrawItem(cursorRect, draggedItem, true);
        }
        else if (hoveredItem != null && draggedItem == null)
        {
            DrawTooltip(hoveredItem);
        }

        return false;
    }

    private void EnsureStyles()
    {
        titleStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color(0.10f, 0.11f, 0.10f) }
        };
        pageStyle ??= new GUIStyle(GUI.skin.button)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(0.12f, 0.13f, 0.12f) },
            hover = { textColor = Color.white },
            active = { textColor = Color.white }
        };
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
        slotStyle ??= new GUIStyle(GUI.skin.label);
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

    private void DrawSlot(Rect rect, int slot)
    {
        bool hovered = rect.Contains(Event.current.mousePosition);
        GUI.DrawTexture(new Rect(rect.x - 2f, rect.y - 2f, rect.width + 4f, rect.height + 4f), slotBorderTexture);
        GUI.DrawTexture(rect, hovered ? slotHoverTexture : slotTexture);
        InventoryItem item = pages[currentPage][slot];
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
            GUI.Label(new Rect(rect.xMax - 24f, rect.yMax - 23f, 20f, 20f), item.quantity.ToString(), quantityStyle);
        }
    }

    private void BeginDrag(int slot)
    {
        if (pages[currentPage][slot] == null)
        {
            return;
        }

        draggedSlot = slot;
        draggedItem = pages[currentPage][slot];
        pages[currentPage][slot] = null;
    }

    private void Drop(int targetSlot)
    {
        if (draggedItem == null)
        {
            return;
        }

        InventoryItem target = pages[currentPage][targetSlot];
        pages[currentPage][targetSlot] = draggedItem;
        if (target != null && draggedSlot >= 0 && draggedSlot != targetSlot)
        {
            pages[currentPage][draggedSlot] = target;
        }

        draggedItem = null;
        draggedSlot = -1;
    }

    private void DrawSortButton(Rect rect, string text, InventorySortMode mode)
    {
        bool selected = sortMode == mode;
        GUI.DrawTexture(rect, selected ? slotHoverTexture : slotTexture);
        bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        GUI.Label(rect, text, pageStyle);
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
        panelTexture = MakeTexture(new Color(0.43f, 0.44f, 0.42f, 0.99f));
        gridTexture = MakeTexture(new Color(0.19f, 0.20f, 0.19f, 1f));
        slotTexture = MakeTexture(new Color(0.27f, 0.28f, 0.27f, 1f));
        slotHoverTexture = MakeTexture(new Color(0.36f, 0.34f, 0.27f, 1f));
        slotBorderTexture = MakeTexture(new Color(0.11f, 0.12f, 0.11f, 1f));
        itemTexture = MakeTexture(Color.white);
        tooltipTexture = MakeTexture(new Color(0.09f, 0.10f, 0.09f, 0.96f));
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
        string[] lines;

        if (item.equipment != null)
        {
            EquipmentItem equipment = item.equipment;
            title = equipment.displayName;
            lines = new[]
            {
                $"品质：{equipment.QualityLabel}",
                $"位阶：{equipment.rank}",
                $"类型：{GetEquipmentTypeLabel(equipment.type)}",
                $"价值：{equipment.value}",
                $"镶嵌凹槽：{equipment.socketedCount}/{equipment.socketCount}",
                $"符文片段：{equipment.runeFragments}",
                $"强化部件：{equipment.enhancementPart}",
                $"装饰部位：{equipment.decorationPart}",
                $"锻造/制作/加工：{equipment.forgingLevel}/{equipment.craftingLevel}/{equipment.processingLevel}",
                $"附魔/装饰：{equipment.enchantmentLevel}/{equipment.decorationLevel}"
            };
        }
        else if (item.item != null)
        {
            GameItem gameItem = item.item;
            title = gameItem.displayName;
            lines = new[]
            {
                $"类型：{gameItem.TypeLabel}",
                $"位阶：{gameItem.rank}",
                $"品质：{gameItem.QualityLabel}",
                $"价值：{gameItem.value}",
                $"数量：{item.quantity}"
            };
        }
        else
        {
            title = item.displayName;
            lines = new[] { $"数量：{item.quantity}" };
        }

        height = 26f + lines.Length * 20f + 12f;
        Vector2 mouse = Event.current.mousePosition;
        float tooltipX = Mathf.Min(mouse.x + 16f, Screen.width - width - 8f);
        float tooltipY = Mathf.Min(mouse.y + 16f, Screen.height - height - 8f);
        Rect tooltipRect = new Rect(tooltipX, tooltipY, width, height);

        GUI.DrawTexture(tooltipRect, tooltipTexture);
        GUI.DrawTexture(new Rect(tooltipRect.x, tooltipRect.y, tooltipRect.width, 2f),
            slotHoverTexture);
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
