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
    Materials,
    Chests,
    Special
}

[Serializable]
public sealed class InventoryItem
{
    public string id;
    public string displayName;
    public int quantity;
    public Color color;
    public EquipmentItem equipment;
    [System.Runtime.Serialization.OptionalField] public ChestKey key;
    public GameItem item;

    [System.Runtime.Serialization.OnDeserialized]
    private void RestoreItemName(System.Runtime.Serialization.StreamingContext context)
    {
        if (CraftRelic.Find(item?.definitionId) is CraftRelic relic)
            displayName = relic.displayName;
        else if (item != null && (CitySupply.Basic(item.type) || item.type is ItemType.Gem or ItemType.RawGem or ItemType.Rune ||
            GemBlueprintItemRules.IsBlueprintItem(item.definitionId))) displayName = item.displayName;
    }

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

public sealed partial class InventorySystem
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
    private GUIStyle relicStyle;
    private GUIStyle quantityStyle;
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
    private readonly System.Random chestRandom = new();
    private string chestResult;

    /// <summary>由宿主处理图纸物品的学习；返回 true 时从背包移除该图纸。</summary>
    public Func<InventoryItem, bool> BlueprintUseHandler { get; set; }
    public Func<string, bool> BlueprintIsUnlocked { get; set; }
    public Func<EquipmentDefinition, Texture2D> EquipmentIconProvider { get; set; }
    public Func<string, Texture2D> ItemIconProvider { get; set; }
    public BlacksmithCounter Counter { get; private set; }
    private bool markingSales;
    // 选中只用于批量操作。顾客只能看到柜台中已经明确标记的实例。
    private HashSet<InventoryItem> saleSelection;
    private InventoryItem saleAnchor;
    private Vector2? saleMenuPosition;

    public void EnableBlacksmithCounter(GlobalTechnology technology = null)
    {
        Counter ??= new BlacksmithCounter(this, technology);
        saleSelection ??= new HashSet<InventoryItem>();
    }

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
        ClearSaleSelection();
        markingSales = false;
        transferFailed = false;
        showingRewards = false;
        openingChest = null;
        currentPage = 0;
        activeCategory = InventoryCategory.Equipment;
        categoryPage = 0;
    }

    public bool HasFreeSlot => CountFreeSlots() > 0;

    /// <summary>为奖励或批量结算预留空格；背包页面按需增加，不移动现有物品。</summary>
    public void EnsureFreeSlots(int requiredFreeSlots)
    {
        if (Limited) return;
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
        TreasureChest.EnsureKey(item);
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

        TreasureChest.EnsureKey(item);
        int requiredSlots = GetAdditionalSlotsRequired(item);
        if (Capacity - lastIndex - 1 < requiredSlots) return false;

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
        if (!CanStack(item)) return 1;
        return item.item.maxStack > 0 ? item.item.maxStack : int.MaxValue;
    }

    private static bool CanStack(InventoryItem item)
    {
        return item?.item != null && item.item.IsStackable && !TreasureChest.IsChest(item.item.definitionId);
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
            type == ItemType.Cloth;
    }

    private int CountFreeSlots()
    {
        int count = Capacity;
        for (int page = 0; page < pages.Length; page++)
        {
            for (int slot = 0; slot < SlotsPerPage; slot++)
            {
                if (pages[page][slot] != null) count--;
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
                if (page * SlotsPerPage + slot >= Capacity) return false;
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
        var split = new InventoryItem($"item_{itemCopy.instanceId}", source.displayName, quantity,
            source.color, itemCopy);
        TreasureChest.EnsureKey(split);
        return split;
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

    internal bool ContainsItem(InventoryItem item)
    {
        if (item == null) return false;
        foreach (InventoryItem[] page in pages)
            if (Array.IndexOf(page, item) >= 0) return true;
        return false;
    }

    private void ClearOccupiedSlot(int page, int slot)
    {
        InventoryItem item = pages[page][slot];
        pages[page][slot] = null;
        saleSelection?.Remove(item);
        if (saleAnchor == item) saleAnchor = null;
        if (saleSelection?.Count == 0) saleMenuPosition = null;
        Counter?.Withdraw(item);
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
                    ClearOccupiedSlot(page, slot);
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
                if (item.quantity <= 0)
                {
                    ClearOccupiedSlot(page, slot);
                }
                SortItems();
                return true;
            }
        }

        return false;
    }

    // 换装先腾出原背包格，满包时仍可一换一。空手卸下则需要空格。
    public bool TryChangeHeroEquipment(GameCharacter hero, int index, InventoryItem replacement)
    {
        if (hero?.Role != CharacterRole.Hero || index < 0 || index >= hero.EquipmentSlotCount) return false;
        UnitEquipmentSlot slot = hero.equipmentSlots[index];
        EquipmentItem previous = slot.equippedItem;
        if (replacement == null)
        {
            if (previous == null || !AddItem(previous.ToInventoryItem())) return false;
        }
        else
        {
            if (replacement.quantity != 1 || !slot.Accepts(replacement.equipment) ||
                !RemoveItem(replacement)) return false;
            if (previous != null) AddItem(previous.ToInventoryItem());
        }
        slot.SetHeroItem(replacement?.equipment);
        return true;
    }

    // 装备不堆叠。先校验整批实例和剩余人数，避免部分扣除或同一件重复计入。
    public bool TrySupplyFormation(GameUnit unit, int index, IReadOnlyList<InventoryItem> items)
    {
        if (unit == null || index < 0 || index >= unit.EquipmentSlotCount || items == null ||
            items.Count == 0) return false;
        UnitEquipmentSlot slot = unit.equipmentSlots[index];
        if (items.Count > slot.Remaining(unit.formationCount)) return false;
        var available = new HashSet<InventoryItem>(GetItems());
        foreach (InventoryItem item in items)
            if (item?.quantity != 1 || !slot.Accepts(item.equipment) || !available.Remove(item)) return false;

        foreach (InventoryItem item in items)
        {
            RemoveItem(item);
            slot.AddEquipmentStack(item.equipment, 1, unit.formationCount);
        }
        return true;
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
                    (inventoryItem.item.quality == ItemQuality.None ? qualityMask == ItemQualityRules.AllMask :
                        ItemQualityRules.Includes(qualityMask, inventoryItem.item.quality)))
                {
                    quantity += Mathf.Max(0, inventoryItem.quantity);
                }
            }
        }

        return quantity;
    }

    // 宝石与原石按独立实例取出。全配方校验通过后再统一扣除，避免缺料时丢失实例。
    public bool TryTakeGemMaterials(GemDefinition recipe, out List<InventoryItem> consumed)
    {
        consumed = new List<InventoryItem>();
        if (recipe == null || recipe.materialRequirements.Count == 0) return false;
        var selected = new List<(int page, int slot)>();
        foreach (var part in recipe.materialRequirements)
        {
            int remaining = part.amount;
            for (int p = 0; p < pages.Length && remaining > 0; p++)
            for (int i = 0; i < SlotsPerPage && remaining > 0; i++)
            {
                var entry = pages[p][i];
                var item = entry?.item;
                if (item == null || entry.quantity != 1 || item.definitionId != part.definitionId) continue;
                if (!(item.type == ItemType.RawGem && item.rawGemAttributes != null ||
                    item.type == ItemType.Gem && item.gemAttributes != null)) continue;
                selected.Add((p, i));
                remaining--;
            }
            if (remaining != 0) return false;
        }
        CloseDrag();
        foreach (var (page, slot) in selected)
        {
            consumed.Add(pages[page][slot]);
            ClearOccupiedSlot(page, slot);
        }
        SortItems();
        return true;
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
        if (qualityMask == ItemQualityRules.AllMask && ItemRegistry.Find(definitionId)?.type is ItemType.RawGem or ItemType.Special)
            return TryConsumeItem(definitionId, amount, out consumedItems);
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

    private static Rect GetSlotRect(Rect grid, int row, int column)
    {
        float cellWidth = (grid.width - 24f) / Columns;
        float cellHeight = (grid.height - 24f) / Rows;
        return new Rect(grid.x + 14f + column * cellWidth, grid.y + 14f + row * cellHeight,
            cellWidth - 4f, cellHeight - 4f);
    }

    private void ClearSaleSelection()
    {
        saleSelection?.Clear();
        saleAnchor = null;
        saleMenuPosition = null;
    }

    private void HandleSaleClick(List<InventorySlotRef> slots, int index, bool control, bool shift)
    {
        if (index >= slots.Count)
        {
            ClearSaleSelection();
            return;
        }
        InventoryItem item = slots[index].item;
        if (control)
        {
            Counter.Toggle(item);
            return;
        }

        // 使用当前分类的完整显示顺序，翻页、重新排序后仍按实例定位起点。
        int anchor = shift && saleAnchor != null ? slots.FindIndex(s => s.item == saleAnchor) : -1;
        saleSelection.Clear();
        if (anchor < 0)
        {
            saleAnchor = item;
            anchor = index;
        }
        for (int i = Math.Min(anchor, index); i <= Math.Max(anchor, index); i++)
            saleSelection.Add(slots[i].item);
    }

    private void SetSelectionListed(bool listed)
    {
        foreach (InventoryItem item in saleSelection) Counter.SetListed(item, listed);
        saleMenuPosition = null;
    }

    private void OpenSaleMenu(InventoryItem item, Vector2 position)
    {
        if (item?.equipment == null || Counter == null) return;
        if (!saleSelection.Contains(item))
        {
            ClearSaleSelection();
            saleSelection.Add(item);
            saleAnchor = item;
        }
        saleMenuPosition = position;
    }

    private static Rect SaleMenuBounds(Rect panel, Vector2 point)
    {
        const float width = 160f, height = 116f, gap = 4f;
        float x = point.x + width + gap <= panel.xMax ? point.x + gap : point.x - width - gap;
        float y = point.y + height + gap <= panel.yMax ? point.y + gap : point.y - height - gap;
        return new Rect(Mathf.Clamp(x, panel.x, panel.xMax - width),
            Mathf.Clamp(y, panel.y, panel.yMax - height), width, height);
    }

    private bool DismissSaleMenuOutside(Rect panel, Vector2 pointer)
    {
        if (!saleMenuPosition.HasValue || SaleMenuBounds(panel, saleMenuPosition.Value).Contains(pointer))
            return false;
        saleMenuPosition = null;
        return true;
    }

    private void DrawSaleMenu(Rect rect)
    {
        FantasyUITheme.DrawPanel(rect);
        GUI.Label(new Rect(rect.x + 8f, rect.y + 6f, rect.width - 44f, 26f),
            $"已选 {saleSelection.Count} 件", slotStyle);
        if (GUI.Button(new Rect(rect.xMax - 32f, rect.y + 6f, 24f, 24f), "×", pageStyle))
            saleMenuPosition = null;
        DrawSaleActions(new Rect(rect.x + 9f, rect.y + 36f, rect.width - 18f, 33f),
            new Rect(rect.x + 9f, rect.y + 74f, rect.width - 18f, 33f), true);
    }

    private void DrawSaleActions(Rect list, Rect withdraw, bool menu)
    {
        int listed = 0;
        foreach (InventoryItem item in saleSelection)
            if (Counter.IsListed(item)) listed++;
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && listed < saleSelection.Count;
        if (GUI.Button(list, menu ? "待售" : "设为待售", pageStyle))
            SetSelectionListed(true);
        GUI.enabled = enabled && listed > 0;
        if (GUI.Button(withdraw, "取消待售", pageStyle))
            SetSelectionListed(false);
        GUI.enabled = enabled;
    }

    private void DrawSaleToolbar(Rect rect)
    {
        GUI.Label(new Rect(rect.x, rect.y + 6f, rect.width - 208f, 22f),
            $"已选 {saleSelection.Count} 件    待售共 {Counter.ListedCount} 件", tooltipStyle);
        DrawSaleActions(new Rect(rect.xMax - 200f, rect.y, 96f, rect.height),
            new Rect(rect.xMax - 96f, rect.y, 96f, rect.height), false);
    }

    // 宿主统一绘制页面背景和标题，网格与鼠标判定共用同一套格子坐标。
    public bool Draw(Rect panel, bool salePicker = false, InventorySystem transferTarget = null)
    {
        EnsureStyles();
        lastBounds = panel;
        if (!salePicker && (openingChest != null || showingRewards)) return DrawChestPanel(panel);
        Event current = Event.current;
        bool enabled = GUI.enabled;
        if (saleMenuPosition.HasValue && enabled)
        {
            if (current.type == EventType.KeyDown && current.keyCode == KeyCode.Escape)
            {
                saleMenuPosition = null;
                current.Use();
            }
            else if (current.type == EventType.MouseDown && DismissSaleMenuOutside(panel, current.mousePosition))
                current.Use();
            // 弹出框最后绘制，先阻止下方的格子、翻页和排序按钮抢走点击。
            else if (current.isMouse) GUI.enabled = false;
        }
        float left = panel.x + 20f;
        float right = panel.xMax - 20f;
        bool closeRequested = GUI.Button(
            new Rect(right - 92f, panel.y + 12f, 92f, 32f), "关闭", pageStyle);
        if (closeRequested)
        {
            CloseDrag();
            ClearSaleSelection();
            hoveredItem = null;
            return true;
        }

        float tabTop = panel.y + 70f;
        float tabWidth = Mathf.Min(110f, (panel.width - 80f) * 0.14f);
        DrawCategoryButton(new Rect(left, tabTop, tabWidth, 30f), "装备", InventoryCategory.Equipment);
        if (!salePicker)
            DrawCategoryButton(new Rect(left + tabWidth + 8f, tabTop, tabWidth, 30f),
                "材料", InventoryCategory.Materials);
        if (!salePicker)
            DrawCategoryButton(new Rect(left + 2 * (tabWidth + 8f), tabTop, tabWidth, 30f),
                "宝箱", InventoryCategory.Chests);
        if (!salePicker)
            DrawCategoryButton(new Rect(left + 3 * (tabWidth + 8f), tabTop, tabWidth, 30f),
                "特殊道具", InventoryCategory.Special);
        bool canMark = Counter != null && activeCategory == InventoryCategory.Equipment;
        if (canMark && !salePicker && GUI.Button(new Rect(right - 230f, panel.y + 12f, 128f, 32f),
            markingSales ? "退出标记" : "标记待售", pageStyle))
        {
            CloseDrag();
            ClearSaleSelection();
            markingSales = !markingSales;
        }
        bool selectingSales = canMark && (salePicker || markingSales);

        float step = Mathf.Min(100f, (right - left - 4f * tabWidth - 34f) / 4f);
        DrawSortButton(new Rect(right - step * 4f, tabTop, step - 6f, 30f), "类型", InventorySortMode.Type);
        DrawSortButton(new Rect(right - step * 3f, tabTop, step - 6f, 30f), "价值", InventorySortMode.Value);
        DrawSortButton(new Rect(right - step * 2f, tabTop, step - 6f, 30f), "位阶", InventorySortMode.Rank);
        DrawSortButton(new Rect(right - step, tabTop, step, 30f), "品质", InventorySortMode.Quality);

        List<InventorySlotRef> categorySlots = GetCategorySlots(activeCategory);
        int visibleSlots = Limited ? categorySlots.Count + CountFreeSlots() : int.MaxValue;
        int categoryPageCount = Mathf.Max(1,
            Mathf.CeilToInt(categorySlots.Count / (float)SlotsPerPage));
        categoryPage = Mathf.Clamp(categoryPage, 0, categoryPageCount - 1);
        GUI.Label(new Rect(left, panel.y + 44f, panel.width - 40f, 22f),
            selectingSales ? "左键选中    Shift 连选    Ctrl + 左键切换待售    右键待售菜单" :
            (transferFailed ? "存取失败，请检查目标背包空间。  " : "") +
            $"已用 {Used}/{(Limited ? Capacity.ToString() : "不限")} 格   " +
            (transferTarget != null ? "按住 Alt 点击整组存取   " : Limited ? "回基地后可存取   " : "") +
            (pending.Count > 0 ? $"待领取 {pending.Count} 组，清出空间后自动领取   " : "") +
            (activeCategory == InventoryCategory.Chests ? "双击查看钥匙 / 开箱" : ""), tooltipStyle);

        Rect grid = new Rect(panel.x + 16f, panel.y + 112f, panel.width - 32f, panel.height - 174f);
        if (selectingSales)
        {
            float toolsRight = right - (salePicker ? 102f : 240f);
            if (toolsRight - left >= 520f)
                DrawSaleToolbar(new Rect(toolsRight - 392f, panel.y + 12f, 392f, 32f));
            else
            {
                DrawSaleToolbar(new Rect(left, tabTop + 36f, right - left, 30f));
                grid.yMin += 36f;
            }
        }
        FantasyUITheme.DrawPanel(grid, true);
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
                Rect slotRect = GetSlotRect(grid, row, column);
                int categoryIndex = categoryPage * SlotsPerPage + slot;
                if (categoryIndex >= visibleSlots) continue;
                InventorySlotRef slotRef = categoryIndex < categorySlots.Count
                    ? categorySlots[categoryIndex]
                    : null;
                DrawSlot(slotRect, slotRef?.item);

                if (draggedItem == null && slotRect.Contains(current.mousePosition) &&
                    slotRef?.item != null)
                {
                    hoveredItem = slotRef.item;
                }

                if (!selectingSales && transferTarget != null && GUI.enabled && slotRef != null && current.alt &&
                    current.type == EventType.MouseDown && current.button == 0 &&
                    slotRect.Contains(current.mousePosition))
                {
                    CloseDrag();
                    transferFailed = !TransferTo(transferTarget, slotRef.item);
                    current.Use();
                    hoveredItem = null;
                    return false;
                }
                if (canMark && slotRef != null && draggedItem == null && GUI.enabled &&
                    current.type == EventType.MouseDown && current.button == 1 && slotRect.Contains(current.mousePosition))
                {
                    OpenSaleMenu(slotRef.item, current.mousePosition);
                    current.Use();
                }
                if (selectingSales || saleMenuPosition.HasValue)
                {
                    if (slotRef != null && saleSelection.Contains(slotRef.item) && current.type == EventType.Repaint)
                        DrawItemFrame(slotRect, new Color32(96, 218, 255, 255));
                    if (GUI.enabled && current.type == EventType.MouseDown && current.button == 0 &&
                        slotRect.Contains(current.mousePosition))
                    {
                        HandleSaleClick(categorySlots, categoryIndex, current.control, current.shift);
                        current.Use();
                    }
                    continue;
                }
                if (GUI.enabled && current.type == EventType.MouseDown && current.button == 0 && slotRect.Contains(current.mousePosition))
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
                    if (TreasureChest.IsChest(slotItem?.item?.definitionId))
                    {
                        if (current.clickCount >= 2)
                        {
                            CloseDrag();
                            ShowChest(slotItem);
                        }
                    }
                    else if (isUnlearnedBlueprint)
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

        float footer = panel.yMax - 48f;
        Rect previous = new Rect(panel.center.x - 174f, footer, 104f, 32f);
        Rect next = new Rect(panel.center.x + 70f, footer, 104f, 32f);
        GUI.Label(new Rect(panel.center.x - 70f, footer, 140f, 32f),
            $"第 {categoryPage + 1} / {categoryPageCount} 页", slotStyle);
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
            Rect slot = GetSlotRect(grid, 0, 0);
            float slotSize = Mathf.Min(80f, Mathf.Min(slot.width, slot.height));
            Rect cursorRect = new Rect(current.mousePosition.x - slotSize * 0.5f,
                current.mousePosition.y - slotSize * 0.5f, slotSize, slotSize);
            DrawItem(cursorRect, draggedItem);
        }
        GUI.enabled = enabled;
        if (saleMenuPosition.HasValue)
        {
            hoveredItem = null;
            DrawSaleMenu(SaleMenuBounds(panel, saleMenuPosition.Value));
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
        pageStyle ??= FantasyUITheme.CreateButtonStyle(14);
        pageStyle.padding = new RectOffset(4, 4, 0, 0);
        itemStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.white }
        };
        relicStyle ??= new GUIStyle(itemStyle) { wordWrap = false, padding = new RectOffset() };
        quantityStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.white }
        };
        slotStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = FantasyUITheme.Text }
        };
        // 提示框每行独立成条，若开启换行会因行高固定而被裁掉后半段文字。
        tooltipStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            wordWrap = false,
            clipping = TextClipping.Overflow,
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
            DrawItem(rect, item);
        }
    }

    public bool TryDrawItemIcon(Rect area, string itemId)
    {
        if (ItemIconProvider == null || string.IsNullOrEmpty(itemId)) return false;

        bool blueprint = GemBlueprintItemRules.TryGetGemDefinitionId(itemId, out string gemId);
        Texture2D icon = ItemIconProvider(blueprint ? gemId : itemId);
        if (icon == null) return false;
        GUI.DrawTexture(area, icon, ScaleMode.ScaleToFit, true);
        if (blueprint)
        {
            if (itemStyle == null) EnsureStyles();
            Rect badge = new Rect(area.x, area.y, 18f, 17f);
            GUI.DrawTexture(badge, itemTexture, ScaleMode.StretchToFill, true, 0f,
                new Color32(120, 77, 28, 250), 0f, 3f);
            GUI.Label(badge, "图", itemStyle);
        }
        return true;
    }

    private void DrawItem(Rect rect, InventoryItem item)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (CraftRelic.Find(item.item?.definitionId) is CraftRelic relic)
        {
            Color tint = relic.race switch
            {
                UnitRace.Human => new Color32(116, 54, 52, 235),
                UnitRace.Elf => new Color32(43, 92, 79, 235),
                _ => new Color32(114, 78, 41, 235)
            };
            var inner = new Rect(rect.x + 3, rect.y + 3, rect.width - 6, rect.height - 6);
            GUI.DrawTexture(inner, itemTexture, ScaleMode.StretchToFill, true, 0f, tint, 0f, 3f);
            float row = inner.height / 3;
            GUI.Label(new Rect(inner.x, inner.y, inner.width, row), $"{relic.tier}阶{relic.RaceLabel}", itemStyle);
            relicStyle.fontSize = Mathf.Clamp(Mathf.FloorToInt((inner.width - 2) / relic.displayName.Length), 8, 12);
            GUI.Label(new Rect(inner.x, inner.y + row, inner.width, row), relic.displayName, relicStyle);
            GUI.Label(new Rect(inner.x, inner.y + row * 2, inner.width, row), $"×{item.quantity}", quantityStyle);
            return;
        }
        Texture2D icon = item.equipment == null ? null :
            EquipmentIconProvider?.Invoke(EquipmentRegistry.Find(item.equipment.definitionId));
        bool showCaption = rect.height >= 64f;
        float iconSize = Mathf.Max(1f, Mathf.Min(rect.width - 16f, rect.height - (showCaption ? 32f : 14f)));
        Rect iconRect = new Rect(rect.center.x - iconSize * 0.5f, rect.y + 7f, iconSize, iconSize);
        if (icon != null)
        {
            GUI.DrawTexture(iconRect, icon, ScaleMode.ScaleToFit, true);
        }
        else if (!TryDrawItemIcon(new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f,
            rect.height - (showCaption ? 27f : 6f)), item.item?.definitionId))
        {
            Color oldColor = GUI.color;
            GUI.color = item.color;
            GUI.DrawTexture(iconRect, itemTexture);
            GUI.color = oldColor;
            string label = TreasureChest.IsChest(item.item?.definitionId) ? $"{item.item.rank}阶箱" :
                item.item?.type is ItemType.RawGem or ItemType.Gem ? $"{item.item.rank}阶{item.item.TypeLabel}" :
                showCaption && item.item != null
                ? item.item.TypeLabel : item.displayName.Substring(0, Mathf.Min(3, item.displayName.Length));
            GUI.Label(iconRect, label, itemStyle);
        }
        if (showCaption)
        {
            GUI.Label(new Rect(rect.x + 5f, rect.yMax - 24f, rect.width - 10f, 20f),
                item.displayName, itemStyle);
        }
        if (item.quantity > 1)
        {
            GUI.Label(new Rect(rect.xMax - 55f, rect.y + 5f, 50f, 20f), item.quantity.ToString(), quantityStyle);
        }
        DrawMaterialQualityFrame(rect, item);
        if (item.equipment != null)
        {
            DrawEquipmentProcessingPoints(rect, item.equipment);
            if (Counter?.IsListed(item) == true)
            {
                Rect badge = new Rect(rect.x + 3f, rect.y + 3f, 34f, 18f);
                GUI.DrawTexture(badge, itemTexture, ScaleMode.StretchToFill, true, 0f,
                    new Color32(142, 77, 21, 250), 0f, 3f);
                GUI.Label(badge, "待售", itemStyle);
            }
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

    /// <summary>已镶嵌符文紧跟“符文槽”字段逐行显示，按镶嵌顺序排列。</summary>
    public static void AddRuneLines(List<string> lines, EquipmentItem equipment)
    {
        if (lines == null || equipment?.socketedRunes == null) return;
        foreach (GameItem rune in equipment.socketedRunes)
        {
            RuneDefinition definition = rune?.runeAttributes;
            if (definition == null) continue;
            lines.Add($"{rune.displayName}  {RuneRules.TypeLabel(definition.runeType)}·" +
                $"{RuneRules.OriginLabel(definition.origin)}  {definition.BonusText}");
        }
    }

    /// <summary>装备详情中的共鸣区，只列出已触发的最高层。</summary>
    public static void AddResonanceLines(List<string> lines, EquipmentItem equipment)
    {
        if (lines == null || equipment == null) return;
        List<RuneResonanceLevel> active = equipment.ActiveResonances;
        if (active == null || active.Count == 0) return;
        lines.Add("共鸣：");
        foreach (RuneResonanceLevel level in active)
        {
            lines.Add(level.DisplayText);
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
        DrawItemFrame(rect, frameColor);
    }

    private void DrawItemFrame(Rect rect, Color frameColor)
    {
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
            targetSlot >= 0 && targetSlot < SlotsPerPage && targetPage * SlotsPerPage + targetSlot < Capacity;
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
                if (item == null || category != (item.equipment != null ? InventoryCategory.Equipment :
                    item.item?.type == ItemType.Special ? InventoryCategory.Special :
                    TreasureChest.IsChest(item.item?.definitionId) ? InventoryCategory.Chests : InventoryCategory.Materials))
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
            ClearSaleSelection();
            markingSales = false;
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
        GameItem hardwood = ItemRegistry.CreateInstance(ItemRegistry.GetMaterialId("橡木"));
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
                $"价值：{equipment.value}    售价：{equipment.SalePrice}",
                $"属性倍率：{equipment.AttributeMultiplier * 100f:0}%    破损率：{equipment.BreakageRate * 100f:0.##}%"
            };
            // 属性加成优先显示在数值区最前面，且不加前缀。
            List<string> stats = equipment.CombatStats.FormatParts();
            int statsStart = lines.Count;
            lines.AddRange(stats);
            lines.Add(string.Empty);
            // 剩余加工次数紧邻宝石凹槽的上一行。
            lines.Add($"剩余加工次数：{equipment.processingPoints}");
            lines.Add(equipment.SocketLabel);
            lines.Add($"魔力：{equipment.magicValue}/{equipment.magicCapacity}");
            lines.Add($"符文槽：{equipment.runeSlotUsed}/{equipment.runeSlotCount}");
            // 已镶嵌符文紧跟“符文槽”逐行显示，随后是共鸣，最后是装饰。
            AddRuneLines(lines, equipment);
            AddResonanceLines(lines, equipment);
            lines.Add($"装饰：{equipment.DecorationStyleLabel}");
            equipment.DecorationStyle?.AppendBonuses(lines);
            if (equipment.socketedGems != null)
            {
                foreach (GameItem gem in equipment.socketedGems)
                {
                    if (gem?.gemAttributes == null) continue;
                    lines.Add($"宝石：{gem.displayName}  " +
                        $"质量{gem.gemAttributes.quality} 光泽{gem.gemAttributes.luster} " +
                        $"花纹{gem.gemAttributes.pattern} " +
                        $"需{gem.gemAttributes.sourceStoneCount}级凹槽");
                }
            }
            if (equipment.socketedGems?.Count > 0)
                foreach (var skill in equipment.GemSkills) lines.Add(skill.Describe());
            // 满槽装备可能同时有多组共鸣。高度不足时合并短属性，保留每枚符文及每组共鸣。
            if (stats.Count > 1 && 38f + lines.Count * 20f > Screen.height - 16f)
            {
                lines.RemoveRange(statsStart, stats.Count);
                string row = string.Empty;
                float maxWidth = Mathf.Min(496f, Screen.width - 40f);
                foreach (string stat in stats)
                {
                    string next = row.Length == 0 ? stat : $"{row}    {stat}";
                    if (row.Length > 0 && tooltipStyle.CalcSize(new GUIContent(next)).x > maxWidth)
                    {
                        lines.Insert(statsStart++, row);
                        row = stat;
                    }
                    else row = next;
                }
                lines.Insert(statsStart, row);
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
            var relic = CraftRelic.Find(gameItem.definitionId);
            lines = new List<string>
            {
                gameItem.type == ItemType.Rune
                    ? "类别：符文"
                    : $"类型：{gameItem.TypeLabel}",
                relic != null ? relic.Label : gameItem.type == ItemType.ProcessingSupply
                    ? $"等级：{gameItem.rank}"
                    : $"位阶：{gameItem.rank}",
                $"价值：{gameItem.value}",
                $"数量：{quantityLabel}"
            };
            if (gameItem.quality != ItemQuality.None) lines.Insert(2, $"品质：{gameItem.QualityLabel}");
            TreasureChest.Describe(item, lines);
            if (gameItem.type == ItemType.Gem && gameItem.gemAttributes != null)
            {
                lines.Add(gameItem.gemAttributes.Format());
                lines.Add(BoundGemSkill.DescribeItem(gameItem));
            }
            if (gameItem.type == ItemType.Rune && gameItem.runeAttributes != null)
            {
                gameItem.runeAttributes.AppendTooltipLines(lines);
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
            if (gameItem.type == ItemType.Decoration && gameItem.decorationAttributes != null)
            {
                lines.Add($"种族：{gameItem.decorationAttributes.RaceLabel}");
                lines.Add($"装饰值：{gameItem.decorationAttributes.decorationValue}");
            }
            if (EquipmentBlueprintItemRules.TryGetEquipmentDefinitionId(
                gameItem.definitionId, out string equipmentId))
            {
                lines.Add(BlueprintIsUnlocked?.Invoke(equipmentId) ?? false
                    ? "已学习，可在图纸页消耗此图纸进行升级。"
                    : "双击图纸即可学习。");
            }
            else if (relic != null)
            {
                lines.Add("可交易 · " + relic.Effect);
                lines.Add(relic.lore);
            }
            else if (gameItem.definitionId == EquipmentBlueprintItemRules.ScrollId)
            {
                lines.Add("配合同名装备图纸，在图纸页升级。");
            }
            else if (GemBlueprintItemRules.TryGetGemDefinitionId(
                gameItem.definitionId, out string gemId))
            {
                lines.Add(GemRegistry.Find(gemId).ability.Describe());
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

        // 宽度按最长一行自适应，否则“符文（类型·起源）魔力-3 加成”这类长行会被截断。
        float contentWidth = tooltipTitleStyle.CalcSize(new GUIContent(title)).x;
        foreach (string line in lines)
        {
            contentWidth = Mathf.Max(contentWidth, tooltipStyle.CalcSize(new GUIContent(line)).x);
        }
        width = Mathf.Clamp(contentWidth + 24f, width, Screen.width - 16f);
        float rowHeight = Mathf.Clamp((Screen.height - 54f) / Mathf.Max(1, lines.Count), 15f, 20f);
        height = 38f + lines.Count * rowHeight;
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
            lineTop += rowHeight;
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
