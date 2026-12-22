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
    Processing,
    Decoration,
    RawGems,
    Gems,
    Runes,
    Chests,
    Relics,
    Special,
    All // 追加枚举值，兼容旧存档中的分类编号。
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
        if (equipment != null)
            displayName = EquipmentRegistry.RestoreName(equipment.definitionId, displayName);
        else if (CraftRelic.Find(item?.definitionId) is CraftRelic relic)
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
    private InventoryCategory activeCategory = InventoryCategory.All;
    private int categoryAnchor;
    private string equipmentFilter;
    // 引用运行时界面，存档只保存玩家确认后的经营规则。
    internal Func<GearBrowser> GearTools;
    private static readonly string[] categoryNames =
        { "全部", "装备", "材料", "加工材料", "装饰材料", "原石", "宝石", "符文", "宝箱", "圣遗物", "特殊" };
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
    private GUIStyle pageStyle;
    private GUIStyle tooltipStyle;
    private GUIStyle tooltipTitleStyle;
    private Texture2D panelTexture;
    private Texture2D gridTexture;
    private Texture2D slotTexture;
    private Texture2D slotHoverTexture;
    private Texture2D slotBorderTexture;
    private Texture2D itemTexture;
    private Rect lastBounds;
    private InventoryItem hoveredItem;
    private readonly System.Random chestRandom = new();
    private string chestResult;

    private BlueprintProficiencyTracker blueprints;
    internal BlueprintProficiencyTracker Blueprints => blueprints ??= new BlueprintProficiencyTracker(false);

    internal void BindBlueprints(BlueprintProficiencyTracker shared)
    {
        blueprints = shared;
        // 旧档可能在仓库、任一行囊或待领取队列中存有图纸。只移除已成功入账的条目。
        bool Migrate(InventoryItem entry) => BlueprintOffer.Find(entry?.item?.definitionId) is BlueprintOffer plan &&
            shared.Grant(plan.id, entry.quantity);
        foreach (var entry in GetItems())
            if (Migrate(entry)) RemoveItem(entry);
        pending.RemoveAll(Migrate);
        CollectPending();
    }

    internal bool Back()
    {
        if (discard != null) discard = null;
        else if (GearTools?.Invoke() is GearBrowser browser && browser.open) browser.open = false;
        else if (saleMenuPosition.HasValue) saleMenuPosition = null;
        else if (draggedItem != null) CloseDrag();
        else if (openingChest != null || showingRewards)
        {
            openingChest = null;
            showingRewards = false;
        }
        else if (markingSales)
        {
            markingSales = false;
            ClearSaleSelection();
        }
        else return false;
        hoveredItem = null;
        return true;
    }

    public Func<EquipmentDefinition, Texture2D> EquipmentIconProvider { get; set; }
    public Func<string, Texture2D> ItemIconProvider { get; set; }
    public BlacksmithCounter Counter { get; private set; }
    private bool markingSales;
    // 选中只用于批量操作。顾客只能看到柜台中已经明确标记的实例。
    private readonly HashSet<InventoryItem> saleSelection = new();
    private InventoryItem saleAnchor;
    private Vector2? saleMenuPosition;

    public void EnableBlacksmithCounter(GlobalTechnology technology = null)
    {
        Counter ??= new BlacksmithCounter(this, technology);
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

    public void OpenAtFirstPage(InventoryCategory category = InventoryCategory.All)
    {
        CloseDrag();
        ClearSaleSelection();
        markingSales = false;
        transferFailed = false;
        showingRewards = false;
        openingChest = null;
        currentPage = 0;
        activeCategory = category;
        GearTools?.Invoke().Reset();
        equipmentFilter = null;
        categoryAnchor = 0;
    }

    public bool HasFreeSlot => CountFreeSlots() > 0;

    /// <summary>只为无上限的临时容器预留页面。基地与队伍遵守容量。</summary>
    public void EnsureFreeSlots(int requiredFreeSlots)
    {
        if (Limited || IsWarehouse) return;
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

        if (SingleStack(item))
        {
            int room = StackRoom(item, out bool exists);
            return item.quantity > room ? Capacity + 1 : exists ? 0 : 1;
        }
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

    internal System.Action<Rect,string> ResourceMarker;
    internal System.Action<InventorySystem> StockAdded;

    public bool AddItem(InventoryItem item)
    {
        if (item == null || item.quantity <= 0 || item.item?.IsTool == true) return false;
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
            StockAdded?.Invoke(this);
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
        StockAdded?.Invoke(this);
        return true;
    }

    /// <summary>追加物品到背包末尾（不参与排序），用于交易区购买后保持购买顺序。</summary>
    public bool AddItemToEnd(InventoryItem item)
    {
        if (item == null || item.quantity <= 0 || item.item?.IsTool == true) return false;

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
            StockAdded?.Invoke(this);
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

        StockAdded?.Invoke(this);
        return true;
    }

    public const int MaterialStackLimit = 200;

    public int GetMaxStackSize(InventoryItem item)
    {
        if (!CanStack(item)) return 1;
        if (SingleStack(item)) return StackLimit;
        if (item.item.maxStack > 0) return item.item.maxStack;
        return IsMaterial(item.item.type) ? MaterialStackLimit : int.MaxValue;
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

    internal static bool IsMaterial(ItemType type)
    {
        return type == ItemType.BuildingMaterial || type == ItemType.Mineral || type == ItemType.Wood || type == ItemType.Metal ||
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
            if (previous == null || previous.isBroken || !AddItem(previous.ToInventoryItem())) return false;
        }
        else
        {
            if (replacement.quantity != 1 || !slot.Accepts(replacement.equipment) || replacement.equipment.isBroken ||
                !RemoveItem(replacement)) return false;
            if (previous != null && !previous.isBroken) AddItem(previous.ToInventoryItem());
        }
        slot.SetHeroItem(replacement?.equipment);
        return true;
    }

    // 装备不堆叠。先校验整批实例和剩余人数，避免部分扣除或同一件重复计入。
    public bool TrySupplyFormation(GameUnit unit, int index, IReadOnlyList<InventoryItem> items,
        InventorySystem warehouse = null)
    {
        if (unit == null || index < 0 || index >= unit.EquipmentSlotCount || items == null ||
            items.Count == 0) return false;
        UnitEquipmentSlot slot = unit.equipmentSlots[index];
        if (items.Count > slot.Remaining(unit.formationCount)) return false;
        var available = new HashSet<InventoryItem>(GetItems());
        if (warehouse != null && warehouse != this) available.UnionWith(warehouse.GetItems());
        foreach (InventoryItem item in items)
            if (item?.quantity != 1 || !slot.Accepts(item.equipment) || item.equipment.isBroken || !available.Remove(item)) return false;

        // 一次配发可能覆盖整支编队。批量清格，避免每移除一件就重排整个仓库。
        var issued = new HashSet<InventoryItem>(items);
        RemoveIssued(issued);
        if (issued.Count > 0) warehouse.RemoveIssued(issued);
        foreach (InventoryItem item in items)
            slot.AddEquipmentStack(item.equipment, 1, unit.formationCount);
        return true;
    }

    private void RemoveIssued(HashSet<InventoryItem> issued)
    {
        int before = issued.Count;
        for (int page = 0; page < pages.Length; page++)
            for (int cell = 0; cell < SlotsPerPage; cell++)
                if (issued.Remove(pages[page][cell])) ClearOccupiedSlot(page, cell);
        if (issued.Count != before) SortItems();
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

    // 存档仍按每页 50 格存放。显示页按实际空间排布，缩放时保留当前页的首件物品。
    internal readonly struct SlotGrid
    {
        private readonly Vector2 origin;
        private readonly float pitch;
        public readonly int rows, columns;
        public int Count => rows * columns;

        public SlotGrid(Rect bounds, float target = 124f)
        {
            const float padding = 8f;
            float width = Mathf.Max(1f, bounds.width - padding * 2f);
            float height = Mathf.Max(1f, bounds.height - padding * 2f);
            // 同一套逻辑尺寸，不随分辨率或筛选栏的显隐改变物品比例。
            pitch = Mathf.Min(target, Mathf.Min(width, height));
            columns = Mathf.Max(1, Mathf.FloorToInt(width / pitch));
            rows = Mathf.Max(1, Mathf.FloorToInt(height / pitch));
            origin = bounds.center - new Vector2(columns * pitch, rows * pitch) * .5f;
        }

        public Rect Cell(int row, int column)
        {
            const float inset = 2f;
            return Rect.MinMaxRect(
                Mathf.Round(origin.x + column * pitch) + inset,
                Mathf.Round(origin.y + row * pitch) + inset,
                Mathf.Round(origin.x + (column + 1) * pitch) - inset,
                Mathf.Round(origin.y + (row + 1) * pitch) - inset);
        }
    }

    private void ClearSaleSelection()
    {
        discard = null;
        saleSelection?.Clear();
        saleAnchor = null;
        saleMenuPosition = null;
    }

    private void HandleSelectionClick(List<InventorySlotRef> slots, int index, bool control, bool shift)
    {
        if (index >= slots.Count)
        {
            ClearSaleSelection();
            return;
        }
        InventoryItem item = slots[index].item;
        if (control)
        {
            Counter?.Toggle(item);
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

    public bool SetEquipmentLocked(InventoryItem item, bool locked)
    {
        if (item?.equipment == null || !ContainsItem(item)) return false;
        if (locked) Counter?.Withdraw(item);
        item.equipment.isLocked = locked;
        return true;
    }

    private void OpenSaleMenu(InventoryItem item, Vector2 position)
    {
        if (item == null) return;
        if (!saleSelection.Contains(item))
        {
            ClearSaleSelection();
            saleSelection.Add(item);
            saleAnchor = item;
        }
        saleMenuPosition = position;
    }

    private bool OnlyEquipment
    {
        get
        {
            foreach (var entry in saleSelection) if (entry.equipment == null) return false;
            return saleSelection.Count != 0;
        }
    }

    private Rect SaleMenuBounds(Rect panel, Vector2 point)
    {
        const float width = 168f, gap = 4f;
        float height = !OnlyEquipment ? 78f : Counter == null ? 116f : 192f;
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
        skin.Panel(rect);
        GUI.Label(new Rect(rect.x + 8f, rect.y + 6f, rect.width - 44f, 26f),
            $"已选 {saleSelection.Count} 组", slotStyle);
        if (GUI.Button(new Rect(rect.xMax - 32f, rect.y + 6f, 24f, 24f), "×", pageStyle))
            saleMenuPosition = null;
        bool equipment = OnlyEquipment;
        if (equipment && Counter != null)
            DrawSaleActions(new Rect(rect.x + 9f, rect.y + 36f, rect.width - 18f, 33f),
                new Rect(rect.x + 9f, rect.y + 74f, rect.width - 18f, 33f), true);
        bool anyUnlocked = false;
        foreach (InventoryItem item in saleSelection)
            if (item.equipment?.isLocked != true) { anyUnlocked = true; break; }
        if (equipment && GUI.Button(new Rect(rect.x + 9f, rect.yMax - 80f, rect.width - 18f, 33f),
            anyUnlocked ? (Counter == null ? "上锁装备" : "上锁并取消待售") : "解锁装备", pageStyle))
        {
            foreach (InventoryItem item in saleSelection) SetEquipmentLocked(item, anyUnlocked);
            saleMenuPosition = null;
        }
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && anyUnlocked;
        if (GUI.Button(new Rect(rect.x + 9f, rect.yMax - 42f, rect.width - 18f, 33f),
            !anyUnlocked ? "已上锁" : saleSelection.Count > 1 ? "批量丢弃" : "丢弃", pageStyle)) BeginDiscard();
        GUI.enabled = enabled;
    }

    private void DrawSaleActions(Rect list, Rect withdraw, bool menu)
    {
        int listed = 0, available = 0;
        foreach (InventoryItem item in saleSelection)
            if (Counter.IsListed(item)) listed++;
            else if (!item.equipment.isLocked) available++;
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && available > 0;
        if (GUI.enabled) TutorialHint?.Invoke(list,"待售",null);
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
    [System.NonSerialized] private PartySkin skin;

    internal System.Action<Rect, string, InventoryItem> TutorialHint;
    internal bool Draw(Rect panel, PartySkin theme, bool salePicker = false, InventorySystem transferTarget = null,
        System.Action<Rect, InventoryItem> pickItem = null, System.Predicate<InventoryItem> eligible = null)
    {
        skin = theme;
        EnsureStyles();
        lastBounds = panel;
        var browser = eligible == null ? GearTools?.Invoke() : null;
        if (browser != null && browser.open)
        {
            hoveredItem = null;
            browser.Draw(panel, theme, pageStyle);
            return false;
        }
        if (!salePicker && (openingChest != null || showingRewards)) return DrawChestPanel(panel);
        Event current = Event.current;
        bool enabled = GUI.enabled;
        if (discard != null && pickItem == null && current.type != EventType.Repaint)
        {
            DrawDiscard(panel);
            return false;
        }
        if (saleMenuPosition.HasValue && enabled)
        {
            if (current.type == EventType.MouseDown && DismissSaleMenuOutside(panel, current.mousePosition))
                current.Use();
            // 弹出框最后绘制，先阻止下方的格子、翻页和排序按钮抢走点击。
            else if (current.isMouse) GUI.enabled = false;
        }
        float left = panel.x + 20f;
        float right = panel.xMax - 20f;
        TutorialHint?.Invoke(new Rect(right-78,panel.y+12,78,32),"关闭",null);
        bool closeRequested = GUI.Button(
            new Rect(right - 78f, panel.y + 12f, 78f, 32f), "关闭", skin.action);
        if (closeRequested)
        {
            CloseDrag();
            ClearSaleSelection();
            hoveredItem = null;
            return true;
        }

        float tabTop = panel.y + 70f;
        float gridTop = tabTop;
        if (!salePicker && eligible == null)
        {
            int columns = right - left >= 715 ? categoryNames.Length : 6;
            float stride = (right - left + 5f) / columns;
            for (int i = 0; i < categoryNames.Length; i++)
                DrawCategoryButton(new Rect(left + i % columns * stride, tabTop + i / columns * 34,
                    stride - 5, 30), categoryNames[i], i == 0 ? InventoryCategory.All : (InventoryCategory)(i - 1));
            gridTop += 34 * ((categoryNames.Length + columns - 1) / columns);
        }
        bool canMark = pickItem == null && Counter != null && activeCategory == InventoryCategory.Equipment;
        if (canMark && !salePicker && GUI.Button(new Rect(right - 194f, panel.y + 12f, 106f, 32f),
            markingSales ? "退出标记" : "标记待售", pageStyle))
        {
            CloseDrag();
            ClearSaleSelection();
            markingSales = !markingSales;
        }
        bool selectingSales = canMark && (salePicker || markingSales);

        if (activeCategory == InventoryCategory.Equipment)
        {
            float space = browser == null ? 0 : 106;
            if (browser != null && GUI.Button(new Rect(right - 102, gridTop, 102, 32),
                browser.Filtering ? "筛选中 · 规则" : "筛选与规则", pageStyle))
            {
                CloseDrag();
                ClearSaleSelection();
                categoryAnchor = 0;
                browser.open = true;
            }
            gridTop += DrawEquipmentFilters(left, gridTop, right - left - space);
        }

        float footer = panel.yMax - 48f;
        float step = Mathf.Min(74f, (right - left - 254f) / 4f);
        DrawSortButton(new Rect(left, footer, step - 4f, 32), "类型", InventorySortMode.Type);
        DrawSortButton(new Rect(left + step, footer, step - 4f, 32), "价值", InventorySortMode.Value);
        DrawSortButton(new Rect(left + step * 2, footer, step - 4f, 32), "位阶", InventorySortMode.Rank);
        DrawSortButton(new Rect(left + step * 3, footer, step - 4f, 32), "品质", InventorySortMode.Quality);

        List<InventorySlotRef> categorySlots = GetCategorySlots(eligible == null ? activeCategory : InventoryCategory.All);
        if (eligible != null) categorySlots.RemoveAll(slot => !eligible(slot.item));
        int visibleSlots = Limited || IsWarehouse ? categorySlots.Count + CountFreeSlots() : int.MaxValue;
        GUI.Label(new Rect(left, panel.y + 44f, panel.width - 40f, 22f),
            eligible != null ? $"仅显示可交付物品（{categorySlots.Count} 组） · 左键选择或取消 · 上锁装备已排除" :
            pickItem != null ? "高亮物品可交付，点击选择，再次点击取消。" :
            selectingSales ? "选中后悬停其他装备对比    Shift 连选    Ctrl + 左键切换待售    右键上锁、待售或丢弃" :
            (transferFailed ? "存取失败，请检查目标背包空间。  " : "") +
            $"已用 {Used}/{(Limited || IsWarehouse ? Capacity.ToString() : "不限")} 格   " +
            (transferTarget != null ? "按住 Alt 点击整组存取   " : Limited ? "回基地后可存取   " : "") +
            (pending.Count > 0 ? $"待领取 {pending.Count} 组，清出空间后自动领取   " : "") +
            "Shift 连选 · Ctrl / Cmd 多选 · 右键丢弃    " +
            (activeCategory == InventoryCategory.Equipment ? "选中后悬停对比 · 右键上锁" :
                activeCategory == InventoryCategory.Chests ? "双击查看钥匙 / 开箱" : ""), tooltipStyle);

        Rect grid = Rect.MinMaxRect(panel.x + 16f, gridTop + 6f, panel.xMax - 16f, footer - 14);
        if (selectingSales)
        {
            float toolsRight = right - (salePicker ? 102f : 240f);
            if (toolsRight - left >= 392f)
                DrawSaleToolbar(new Rect(toolsRight - 392f, panel.y + 12f, 392f, 32f));
            else
            {
                DrawSaleToolbar(new Rect(left, grid.y, right - left, 30f));
                grid.yMin += 36f;
            }
        }
        skin.Panel(grid, true);
        var layout = new SlotGrid(grid);
        int categoryPageCount = Mathf.Max(1, Mathf.CeilToInt(categorySlots.Count / (float)layout.Count));
        categoryAnchor = Mathf.Clamp(categoryAnchor, 0, Mathf.Max(0, categorySlots.Count - 1));
        int categoryPage = categoryAnchor / layout.Count;
        hoveredItem = null;

        if (draggedItem != null && current.type == EventType.MouseUp &&
            current.button == 0 && !lastBounds.Contains(current.mousePosition))
        {
            CloseDrag();
            current.Use();
        }

        for (int row = 0; row < layout.rows; row++)
        {
            for (int column = 0; column < layout.columns; column++)
            {
                Rect slotRect = layout.Cell(row, column);
                int categoryIndex = categoryPage * layout.Count + row * layout.columns + column;
                if (categoryIndex >= visibleSlots)
                {
                    // 用暗底区分背包容量之外的格子，避免与可用空格混淆。
                    PartySkin.Fill(slotRect, new Color32(114, 87, 47, 28), 5f);
                    continue;
                }
                InventorySlotRef slotRef = categoryIndex < categorySlots.Count
                    ? categorySlots[categoryIndex]
                    : null;
                DrawSlot(slotRect, slotRef?.item);

                if (slotRef?.item != null) TutorialHint?.Invoke(slotRect,"物品",slotRef.item);
                if (draggedItem == null && slotRect.Contains(current.mousePosition) &&
                    slotRef?.item != null)
                {
                    hoveredItem = slotRef.item;
                }

                // 交付使用相同的背包、分类、排序和悬浮详情，仅替换物品格的点击行为。
                if (pickItem != null)
                {
                    if (slotRef != null) pickItem(slotRect, slotRef.item);
                    continue;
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
                if (slotRef?.item != null && draggedItem == null && GUI.enabled &&
                    current.type == EventType.MouseDown && current.button == 1 && slotRect.Contains(current.mousePosition))
                {
                    OpenSaleMenu(slotRef.item, current.mousePosition);
                    current.Use();
                }
                if (slotRef != null && saleSelection.Contains(slotRef.item) && current.type == EventType.Repaint)
                    DrawItemFrame(slotRect, new Color32(96, 218, 255, 255));
                if (selectingSales || saleMenuPosition.HasValue)
                {
                    if (GUI.enabled && current.type == EventType.MouseDown && current.button == 0 &&
                        slotRect.Contains(current.mousePosition))
                    {
                        HandleSelectionClick(categorySlots, categoryIndex, current.control, current.shift);
                        current.Use();
                    }
                    continue;
                }
                if (GUI.enabled && current.type == EventType.MouseDown && current.button == 0 && slotRect.Contains(current.mousePosition))
                {
                    InventoryItem slotItem = slotRef?.item;
                    if (slotItem != null && (current.control || current.command))
                    {
                        if (!saleSelection.Add(slotItem)) saleSelection.Remove(slotItem);
                        saleAnchor = slotItem;
                        current.Use();
                        continue;
                    }
                    HandleSelectionClick(categorySlots, categoryIndex, false, current.shift);
                    if (current.shift)
                    {
                        current.Use();
                        continue;
                    }
                    if (TreasureChest.IsChest(slotItem?.item?.definitionId))
                    {
                        if (current.clickCount >= 2)
                        {
                            CloseDrag();
                            ShowChest(slotItem);
                        }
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

        float pagerWidth = Mathf.Min(348, right - left - 4 * step - 8);
        float pagerX = Mathf.Max(left + 4 * step + 8, panel.center.x - pagerWidth / 2);
        float button = (pagerWidth - 124) / 2;
        Rect previous = new Rect(pagerX, footer, button, 32);
        Rect next = new Rect(pagerX + pagerWidth - button, footer, button, 32);
        GUI.Label(new Rect(previous.xMax, footer, 124, 32),
            $"第 {categoryPage + 1} / {categoryPageCount} 页", slotStyle);
        if (right - next.xMax >= 120)
            GUI.Label(new Rect(right - 120, footer, 120, 32), $"本类 {categorySlots.Count} 格", skin.caption);
        if (skin.Button(previous, "上一页"))
        {
            CloseDrag();
            categoryAnchor = ((categoryPage - 1 + categoryPageCount) % categoryPageCount) * layout.Count;
        }
        if (skin.Button(next, "下一页"))
        {
            CloseDrag();
            categoryAnchor = ((categoryPage + 1) % categoryPageCount) * layout.Count;
        }

        if (draggedItem != null && current.type == EventType.Repaint)
        {
            Rect slot = layout.Cell(0, 0);
            float slotSize = Mathf.Min(120f, Mathf.Min(slot.width, slot.height));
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
        if (discard != null && pickItem == null && current.type == EventType.Repaint) DrawDiscard(panel);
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
        if (skin != null) pageStyle = skin.control;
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
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = PartySkin.Teal }
        };
        // 提示框每行独立成条，若开启换行会因行高固定而被裁掉后半段文字。
        tooltipStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            wordWrap = false,
            clipping = TextClipping.Overflow,
            normal = { textColor = PartySkin.Ink }
        };
        tooltipTitleStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            normal = { textColor = PartySkin.Teal }
        };
    }

    private void DrawSlot(Rect rect, InventoryItem item)
    {
        bool hovered = rect.Contains(Event.current.mousePosition);
        if (item != null || hovered) skin.Tile(rect, false, hovered);
        else PartySkin.Fill(rect, new Color32(255, 248, 224, 150), 5);
        if (item != null && item != draggedItem)
        {
            DrawItem(rect, item);
        }
    }

    public bool TryDrawItemIcon(Rect area, string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return false;
        if (ItemIconAtlas.TryDraw(area, itemId)) return true;
        if (ItemIconProvider == null) return false;

        bool blueprint = GemBlueprintItemRules.TryGetGemDefinitionId(itemId, out string gemId);
        bool equipmentPaper = EquipmentBlueprintItemRules.TryGetEquipmentDefinitionId(itemId, out string gearId);
        Texture2D icon = equipmentPaper ? EquipmentIconProvider?.Invoke(EquipmentRegistry.Find(gearId))
            : ItemIconProvider(blueprint ? gemId : itemId);
        if (icon == null) return false;
        GUI.DrawTexture(area, icon, ScaleMode.ScaleToFit, true);
        if (blueprint || equipmentPaper)
        {
            if (itemStyle == null) EnsureStyles();
            Rect badge = new Rect(area.x, area.y, 18f, 17f);
            GUI.DrawTexture(badge, itemTexture, ScaleMode.StretchToFill, true, 0f,
                new Color32(120, 77, 28, 250), 0f, 3f);
            GUI.Label(badge, "图", itemStyle);
        }
        return true;
    }

    internal void DrawEquipmentSlot(PartySkin theme, Rect rect, EquipmentItem gear, Texture2D customIcon = null)
    {
        if (Event.current.type != EventType.Repaint) return;
        theme.DrawQuality(rect, gear);
        Texture2D icon = customIcon ?? EquipmentIconProvider?.Invoke(EquipmentRegistry.Find(gear.definitionId));
        // 图片按格子中心定位，点数、镶嵌和装饰均为独立覆盖层。
        Rect picture = PartySkin.Inset(rect, PartySkin.EquipmentPadding(rect) + 2);
        if (icon != null) GUI.DrawTexture(picture, icon, ScaleMode.ScaleToFit);
        theme.DrawEquipmentOverlay(rect, gear, false, ItemIconProvider);
    }

    internal void DrawStockItem(PartySkin theme, Rect rect, InventoryItem item)
    {
        skin = theme;
        EnsureStyles();
        DrawItem(rect, item);
    }

    private void DrawItem(Rect rect, InventoryItem item)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (item.equipment != null)
            DrawEquipmentSlot(skin, rect, item.equipment);
        else
            skin.DrawItemQuality(rect, item.item);
        bool showCaption = rect.height >= 60f;
        float iconHeight = rect.height - (showCaption ? 21f : 6f);
        float iconSize = Mathf.Max(1f, Mathf.Min(rect.width - 6f, iconHeight));
        Rect iconRect = new Rect(rect.center.x - iconSize * 0.5f, rect.y + 2f + (iconHeight - iconSize) * 0.5f,
            iconSize, iconSize);
        if (CraftRelic.Find(item.item?.definitionId) is CraftRelic relic)
        {
            skin.Relic(iconRect, relic);
            if (rect.width > 86)
            {
                Rect rank = new Rect(rect.x + 4, rect.y + 4, 24, 18);
                PartySkin.Fill(rank, PartySkin.Gold, 4);
                GUI.Label(rank, $"{relic.tier}阶", skin.caption);
            }
        }
        else if (item.equipment == null && !TryDrawItemIcon(iconRect, item.item?.definitionId))
        {
            if (showCaption && item.item != null && !TreasureChest.IsChest(item.item.definitionId))
                skin.ItemEmblem(iconRect, item.item.type);
            else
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
        }
        ResourceMarker?.Invoke(rect,item.item?.definitionId);
        if (showCaption && item.equipment == null)
            GUI.Label(new Rect(rect.x + 5, rect.yMax - 21, rect.width - 10, 18), item.displayName, skin.caption);
        if (item.quantity > 1)
        {
            string quantity = item.quantity.ToString();
            float w = quantityStyle.CalcSize(new GUIContent(quantity)).x + 10;
            var badge = new Rect(rect.xMax - w - 4, rect.y + 4, w, 18);
            PartySkin.Fill(badge, PartySkin.Teal, 5);
            GUI.Label(badge, quantity, quantityStyle);
        }
        if (item.equipment != null && Counter?.IsListed(item) == true)
        {
            float inset = PartySkin.EquipmentPadding(rect) + 2;
            Rect badge = new Rect(rect.xMax - 34 - inset, rect.y + inset, 34, 18);
            PartySkin.Fill(badge, new Color32(142, 77, 21, 250), 3);
            GUI.Label(badge, "待售", itemStyle);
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

    internal void DrawItemFrame(Rect rect, Color frameColor)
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

    internal static InventoryCategory CategoryOf(InventoryItem slot)
    {
        if (slot.equipment != null) return InventoryCategory.Equipment;
        var item = slot.item;
        if (item == null) return InventoryCategory.Special;
        if (IsMaterial(item.type)) return InventoryCategory.Materials;
        return item.type switch
        {
            ItemType.ProcessingSupply => InventoryCategory.Processing,
            ItemType.Decoration => InventoryCategory.Decoration,
            ItemType.RawGem => InventoryCategory.RawGems,
            ItemType.Gem => InventoryCategory.Gems,
            ItemType.Rune => InventoryCategory.Runes,
            ItemType.Special when CraftRelic.Find(item.definitionId) != null => InventoryCategory.Relics,
            ItemType.Miscellaneous when TreasureChest.IsChest(item.definitionId) => InventoryCategory.Chests,
            _ => InventoryCategory.Special
        };
    }

    // 图标顺序与专精表一致。第一格恢复全部，类型名仅在悬停时贴着图标显示。
    private float DrawEquipmentFilters(float left, float top, float width)
    {
        var types = EquipmentSpecializationRules.Definitions;
        int count = types.Count + 1;
        int columns = width < count * 21 ? (count + 1) / 2 : count;
        float pitch = Mathf.Min(42f, width / columns);
        float start = left + (width - pitch * columns) * .5f;
        Rect hoveredCell = default;
        float height = columns == count ? 34 : 68;
        string hover = null;
        for (int i = 0; i < count; i++)
        {
            string category = i == 0 ? null : types[i - 1].category;
            Rect cell = new Rect(start + i % columns * pitch, top + i / columns * 34, pitch, 34);
            bool over = GUI.enabled && cell.Contains(Event.current.mousePosition);
            if (over)
            {
                hover = category ?? "全部";
                hoveredCell = cell;
            }
            if (GUI.Button(cell, GUIContent.none, GUIStyle.none) && category != equipmentFilter)
            {
                CloseDrag();
                ClearSaleSelection();
                equipmentFilter = category;
                categoryAnchor = 0;
            }
            if (Event.current.type != EventType.Repaint) continue;
            if (equipmentFilter == category || over)
                PartySkin.Fill(PartySkin.Inset(cell, 1), equipmentFilter == category ? PartySkin.Gold : PartySkin.Cream, 5);
            float size = Mathf.Min(24, pitch - 4);
            skin.EquipmentFilterIcon(new Rect(cell.center - Vector2.one * (size * .5f), Vector2.one * size), i);
        }
        if (hover != null && Event.current.type == EventType.Repaint)
        {
            var content = new GUIContent(hover);
            float w = Mathf.Ceil(skin.onJade.CalcSize(content).x) + 18f;
            float x = hoveredCell.xMax + 2f;
            if (x + w > left + width) x = hoveredCell.xMin - w - 2f;
            Rect tip = new Rect(x, hoveredCell.y + 3f, w, 28f);
            PartySkin.Fill(tip, PartySkin.Gold, 6f);
            PartySkin.Fill(PartySkin.Inset(tip, 1), PartySkin.Teal, 5f);
            GUI.Label(tip, content, skin.onJade);
        }
        return height;
    }

    private List<InventorySlotRef> GetCategorySlots(InventoryCategory category)
    {
        var result = new List<InventorySlotRef>();
        for (int page = 0; page < pages.Length; page++)
        {
            for (int slot = 0; slot < SlotsPerPage; slot++)
            {
                InventoryItem item = pages[page][slot];
                if (item == null || (category != InventoryCategory.All && category != CategoryOf(item))) continue;
                if (category == InventoryCategory.Equipment && equipmentFilter != null &&
                    item.equipment.category != equipmentFilter) continue;
                if (category == InventoryCategory.Equipment && GearTools?.Invoke().Matches(item.equipment) == false) continue;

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
        if (!selected && category == InventoryCategory.Equipment) TutorialHint?.Invoke(rect,"装备",null);
        bool clicked = skin.Button(rect, text, false, selected);
        if (clicked && !selected)
        {
            CloseDrag();
            ClearSaleSelection();
            markingSales = false;
            activeCategory = category;
            equipmentFilter = null;
            categoryAnchor = 0;
        }
    }

    private void DrawSortButton(Rect rect, string text, InventorySortMode mode)
    {
        bool selected = sortMode == mode;
        bool clicked = skin.Button(rect, text, false, selected);
        if (clicked && !selected)
        {
            CloseDrag();
            sortMode = mode;
            categoryAnchor = 0;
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

    internal void CreateTextures()
    {
        panelTexture = MakeTexture(FantasyUITheme.Background);
        gridTexture = MakeTexture(new Color32(232, 211, 173, 255));
        slotTexture = MakeTexture(PartySkin.Cream);
        slotHoverTexture = MakeTexture(PartySkin.Gold);
        slotBorderTexture = MakeTexture(PartySkin.Rule);
        itemTexture = MakeTexture(Color.white);
    }

    private static Texture2D MakeTexture(Color color)
    {
        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }

    internal static bool EquipmentDetailsHeld => Event.current.alt ||
        Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);

    internal static string EquipmentBasics(EquipmentItem gear, bool details)
    {
        string text = $"{gear.QualityLabel}    {gear.rank} 阶    价值 {gear.value:N0} 金币    破损率 {gear.BreakageRate:0.##%}";
        if (gear.isLocked) text += "\n已上锁 · 不参与一键装备和出售";
        if (gear.isBroken) text += $"\n已损坏 · 加成停用　基地修复 {gear.SalePrice:N0} 金币";
        if (details)
            text += $"\n{GetEquipmentTypeLabel(gear.type)} · {gear.category}    售价 {gear.SalePrice:N0} 金币    属性倍率 {gear.AttributeMultiplier:0.##%}";
        if (gear.processingPoints > 0) text += $"\n剩余加工次数 {gear.processingPoints}";
        if (gear.decorationPoints > 0)
            text += (gear.processingPoints > 0 ? "     " : "\n") + $"剩余装饰次数 {gear.decorationPoints}";
        return text + $"\n已用魔力 {gear.magicValue}     剩余魔力 {gear.FreeMagicCapacity}";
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
            EquipmentItem baseline = null;
            if (saleSelection.Count == 1)
                foreach (var entry in saleSelection) baseline = entry.equipment;
            skin.DrawEquipmentTip(item.equipment, new Rect(0, 0, GameUi.Width, GameUi.Height), ItemIconProvider, baseline);
            return;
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
            lines.AddRange(MaterialSources.For(gameItem.definitionId));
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
            if (relic != null)
            {
                lines.Add("可交易 · " + relic.Effect);
                lines.Add(relic.lore);
            }
            else if (gameItem.definitionId == EquipmentBlueprintItemRules.ScrollId)
            {
                lines.Add("在图纸页升级已学习的配方，每阶消耗 5 张卷轴。");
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
        width = Mathf.Clamp(contentWidth + 24f, width, GameUi.Width - 16f);
        float rowHeight = Mathf.Clamp((GameUi.Height - 54f) / Mathf.Max(1, lines.Count), 15f, 20f);
        height = 38f + lines.Count * rowHeight;
        Vector2 mouse = Event.current.mousePosition;
        const float screenMargin = 8f;
        const float cursorGap = 16f;
        float tooltipX = mouse.x + cursorGap;
        if (tooltipX + width > GameUi.Width - screenMargin)
        {
            tooltipX = mouse.x - width - cursorGap;
        }
        tooltipX = Mathf.Clamp(tooltipX, screenMargin, GameUi.Width - width - screenMargin);

        // 优先向下显示；下方空间不足时从鼠标上方展开，避免提示框被底部界面覆盖。
        float tooltipY = mouse.y + cursorGap;
        if (tooltipY + height > GameUi.Height - screenMargin)
        {
            tooltipY = mouse.y - height - cursorGap;
        }
        tooltipY = Mathf.Clamp(tooltipY, screenMargin, GameUi.Height - height - screenMargin);
        Rect tooltipRect = new Rect(tooltipX, tooltipY, width, height);

        skin.Panel(tooltipRect);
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

// 仅按配方和物品目录查询，不创建随机实例，不依赖玩家当前的库存和地图视野。
internal static class MaterialSources
{
    internal static List<string> For(string id) => For(id, out _);

    internal static List<string> For(string id, out string title)
    {
        var lines = new List<string>();
        var item = ItemRegistry.Find(id);
        var gem = item == null ? GemRegistry.Find(id) : null;
        var rune = item == null && gem == null ? RuneRegistry.Find(id) : null;
        title = item?.displayName ?? gem?.displayName ?? rune?.displayName;
        if (title == null) return lines;
        int rank = item?.rank ?? gem?.rank ?? rune.rank;
        var type = item?.type ?? (gem != null ? ItemType.Gem : ItemType.Rune);
        if (GuildSupply.Product(type,id) is not GuildProduct product) return lines;
        if (CitySupply.Basic(type))
        {
            GatheringLocationSystem.DescribeSources(type,rank,lines);
            var building = Array.Find(CityBuildingPlan.All,b => Array.IndexOf(b.materials,type)>=0);
            lines.Add($"城市交易区 · {building.names[0]}增供、NPC 采集及战利品");
            lines.Add("战斗 · 普通战利品、清剿营地、地下城层奖");
            lines.Add("交易 · 流浪商人、地精商店、材料交易所");
            bool geology = type is ItemType.Mineral or ItemType.Wood or ItemType.MagicStone or ItemType.Soul;
            string hunt = geology ? "地质勘探站" : "猎人小屋";
            bool mine = type == ItemType.Mineral || (rank==1 && System.Linq.Enumerable.Any(EquipmentRegistry.Definitions,
                d => d.rank==1 && d.materialRequirements.Count is >0 and <=3 &&
                    System.Linq.Enumerable.Any(d.materialRequirements, part => part.id==id)));
            lines.Add($"地点 · 风车{(mine ? "、废弃矿井" : "")}、{hunt}标记野兽");
            lines.Add("宝箱 · 制造材料包（纯粹或完美）");
            lines.Add(type == ItemType.Mineral ? "熔山巨炉 · 矿物奖励、普通材料提纯" : "熔山巨炉 · 普通材料提纯");
            if (rank == 1 && item == System.Linq.Enumerable.FirstOrDefault(ItemRegistry.Definitions,
                d => d.type == type && d.rank == 1 && d.IsStackable && (type != ItemType.Wood || d.displayName == "橡木")))
                lines.Add("新手教学 · 领主大厅首单备料");
        }
        else switch (product)
        {
            case GuildProduct.Building:
                lines.Add("城市交易区、野怪营地"); break;
            case GuildProduct.Kit:
                lines.Add("城市交易区、工匠作坊增供、战利品、宝箱精锻包"); break;
            case GuildProduct.Decor:
                lines.Add("城市交易区、制革坊增供、战利品、营地、宝箱"); break;
            case GuildProduct.Raw:
                lines.Add("城市交易区、矿场增供、宝石商人、宝箱、营地");
                lines.Add("星陨之夜采集、星穹观测台、镜光塔"); break;
            case GuildProduct.Stone:
                lines.Add("铁匠铺宝石加工、宝石商人、矿场增供、宝箱");
                lines.Add(rank <= 4 ? "星陨之夜采集、拆下已镶嵌宝石" : "拆下已镶嵌宝石"); break;
            case GuildProduct.Rune:
                lines.Add("城市交易区秘法祭坛增供、宝箱"); break;
            case GuildProduct.Relic:
                lines.Add("击败英雄或强敌、宝箱、城市战利品");
                lines.Add(rank == 6 ? "深渊裂口、大竞技场五胜奖励" : "大竞技场五胜奖励");
                break;
            case GuildProduct.Star:
                lines.Add("城市交易区、黑市、宝箱、地下城末层、奇观活动"); break;
            default: return lines;
        }
        if (product != GuildProduct.Stone || rank<=4)
        {
            var names = new List<string>();
            for (var g=Guild.Mine; g<=Guild.Lord; g++)
                if (GuildSupply.Offers(g,product)) names.Add(GuildOffice.Names[(int)g]);
            if (names.Count>0) lines.Add("行会 · "+string.Join("、",names));
        }
        lines.Insert(0,"获取途径（按位阶和刷新情况供应）");
        return lines;
    }
}
