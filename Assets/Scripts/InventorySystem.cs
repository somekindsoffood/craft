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
    All,
    Designs // 追加到 All 后，保留旧档中的分类编号。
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
        RestoreLooseRune();
        if (equipment != null)
            displayName = EquipmentRegistry.RestoreName(equipment.definitionId, displayName);
        else if (CraftRelic.Find(item?.definitionId) is CraftRelic relic)
            displayName = relic.displayName;
        else if (item != null && (CitySupply.Basic(item.type) || item.type is ItemType.Gem or ItemType.RawGem or ItemType.ManaShard ||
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

    // 兼容旧队伍快照和世界存档，只处理独立物品，不改变装备、共鸣或尚待选择的符文。
    internal void RestoreLooseRune()
    {
        if(item?.runeAttributes is not RuneDefinition rune) return;
        var shard=ManaShard.Get(rune.rank,1,(int)rune.runeType,1).item.CreateInstance();
        shard.instanceId=item.instanceId;
        item=shard;
        displayName=shard.displayName;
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
    private int categoryAnchor;
    private string equipmentFilter;
    // 引用运行时界面，存档只保存玩家确认后的经营规则。
    internal Func<GearBrowser> GearTools;
    private static readonly string[] categoryNames =
        { "全部", "装备", "材料", "加工材料", "装饰材料", "原石", "宝石", "魔力残片", "宝箱", "圣遗物", "特殊", "设计图" };
    private InventorySortMode sortMode = InventorySortMode.Type;
    private int draggedPage = -1;
    private int draggedSlot = -1;
    private InventoryItem draggedItem;
    // 仅跟踪这次按下的位置。按 UI 单位计算，缩放后仍占一格的约十分之一。
    private const float DragThreshold = 12f;
    [NonSerialized] private InventorySlotRef dragCandidate;
    [NonSerialized] private Vector2 dragOrigin, dragOffset;

    private sealed class InventorySlotRef
    {
        public int page;
        public int slot;
        public InventoryItem item;
    }

    private GUIStyle slotStyle;
    private GUIStyle itemStyle;
    private GUIStyle tooltipStyle;
    private GUIStyle stockHint;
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

    internal int RetireBuildingStock()
    {
        int coins=0;
        bool Retired(InventoryItem row)
        {
            if(row?.item?.type!=ItemType.BuildingMaterial)return false;
            coins+=row.quantity*Math.Max(0,row.item.value);
            return true;
        }
        foreach(var row in GetItems())if(Retired(row))RemoveItem(row);
        pending.RemoveAll(Retired);
        return coins;
    }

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
        else if (ChestActive)
        {
            // Esc 快速收完本箱，右上角关闭仍可暂缓并继续。
            if(IsWarehouse && (openingChest!=null || chestRun?.More==true)) AdvanceChest(true);
            LeaveChest();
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

    public void OpenAtFirstPage(InventoryCategory category = InventoryCategory.Equipment)
    {
        CloseDrag();
        ClearSaleSelection();
        markingSales = false;
        transferFailed = false;
        LeaveChest();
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
        if (item == null || item.quantity <= 0 || (blueprints != null && BlueprintOffer.Find(item.item?.definitionId) != null)) return 0;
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
    internal System.Func<Rect,InventoryCategory,bool,bool> CategoryButton;
    internal System.Func<Rect,int,bool,bool> EquipmentTypeButton;
    internal System.Action<InventorySystem> StockAdded;
    internal System.Action UseArtisanScroll;

    public bool AddItem(InventoryItem item)
    {
        if (item == null || item.quantity <= 0 || item.item?.IsTool == true || item.item?.type==ItemType.Rune) return false;
        if (blueprints != null && BlueprintOffer.Find(item.item?.definitionId) is BlueprintOffer paper)
            return blueprints.Grant(paper.id);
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
        if (item == null || item.quantity <= 0 || item.item?.IsTool == true || item.item?.type==ItemType.Rune) return false;
        if (blueprints != null && BlueprintOffer.Find(item.item?.definitionId) is BlueprintOffer paper)
            return blueprints.Grant(paper.id);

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

    public const int MaterialStackLimit = 300;
    // 加工耗材、装饰和魔力残片沿用原堆叠基数。
    internal const int SupplyStackLimit = 200;

    public int GetMaxStackSize(InventoryItem item)
    {
        if (!CanStack(item)) return 1;
        if (SingleStack(item)) return IsMaterial(item.item.type) ? StackLimit :
            SupplyStackLimit + (StackLimit - MaterialStackLimit);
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

    // 回收按实例整批取出，不能让重复勾选、穿戴中的装备或过期引用进入工坊。
    internal bool TakeForSalvage(IReadOnlyList<InventoryItem> selection)
    {
        var stock = new HashSet<InventoryItem>(GetItems());
        var unique = new HashSet<EquipmentItem>();
        foreach (var item in selection)
            if (!EquipmentSalvage.Eligible(item) || !stock.Remove(item) || !unique.Add(item.equipment))
                return false;
        RemoveIssued(new HashSet<InventoryItem>(selection));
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

    // 手选必须精确匹配整张配方。预览不取随机数，也不改动库存或排列。
    internal bool SelectGemMaterials(GemDefinition recipe,GemPick mode,IReadOnlyList<InventoryItem> manual,
        out List<InventoryItem> selected,bool showMissing=false)
    {
        selected=new();
        if(recipe==null || recipe.materialRequirements.Count==0) return false;
        var stock=GetItems();
        int Key(InventoryItem x)
        {
            int Attr(int i)=>GemMix.Value(x.item,i);
            return mode switch {
                GemPick.质量=>-Attr(0),GemPick.光泽=>-Attr(1),GemPick.花纹=>-Attr(2),
                GemPick.综合最低=>Attr(0)+Attr(1)+Attr(2),GemPick.综合最高=>-Attr(0)-Attr(1)-Attr(2),_=>0
            };
        }
        var used=new HashSet<string>();
        foreach(var part in recipe.materialRequirements)
        for(int n=0;n<part.amount;n++)
        {
            InventoryItem best=null;
            foreach(var entry in stock)
            {
                var item=entry?.item;
                if(item==null || entry.quantity!=1 || item.definitionId!=part.definitionId ||
                    !GemMix.Valid(item) || used.Contains(item.instanceId)) continue;
                if(manual!=null && (selected.Count>=manual.Count || manual[selected.Count]!=entry)) continue;
                if(best==null || Key(entry)<Key(best)) best=entry;
            }
            if(best==null)
            {
                if(!showMissing) return false;
                // 选料界面保留缺料位置，后续材料仍可预览和替换。
                selected.Add(null);
                continue;
            }
            selected.Add(best);
            used.Add(best.item.instanceId);
        }
        return (!showMissing || !selected.Contains(null)) && (manual==null || selected.Count==manual.Count);
    }

    public bool TryTakeGemMaterials(GemDefinition recipe, out List<InventoryItem> consumed,
        GemPick mode=GemPick.仓库顺序,IReadOnlyList<InventoryItem> manual=null)
    {
        if(!SelectGemMaterials(recipe,mode,manual,out consumed)) {consumed.Clear();return false;}
        CloseDrag();
        for(int p=0;p<pages.Length;p++)
        for(int i=0;i<SlotsPerPage;i++)
            if(pages[p][i]!=null && consumed.Contains(pages[p][i])) ClearOccupiedSlot(p,i);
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
        dragCandidate = null;
        dragOffset = Vector2.zero;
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
        private readonly Rect inner;
        private readonly float fixedSide;
        internal const float ItemSide = 120f;
        internal const float ColumnPitch = ItemSide + 4f;
        internal const float RowPitch = ColumnPitch + CaptionHeight;
        internal Rect Frame => PartySkin.Inset(inner,-4f);
        public readonly int rows, columns;
        public int Count => rows * columns;

        // 背包、交付和交易共用同一格距，物品名的高度单独计入行距。
        internal const float CaptionHeight = 22f;
        internal static Rect Art(Rect cell) => new(cell.x, cell.y, cell.width, cell.height - CaptionHeight);
        internal static Rect Picture(Rect art,ItemType? type=null)
        {
            float side = Mathf.Max(1f, Mathf.Min(art.width, art.height) - 6f);
            if(type.HasValue && (IsMaterial(type.Value) || type is ItemType.Gem or ItemType.RawGem)) side *= .86f;
            return new Rect(art.center.x - side / 2, art.center.y - side / 2 - 1, side, side);
        }

        // 切换过滤器只改变页容量。背包和所有交易面板的图框都取交易区 124 格距减去 4 的间隔。
        public SlotGrid(Rect bounds)
        {
            fixedSide = ItemSide;
            var body = PartySkin.Inset(bounds,4f);
            columns = Mathf.Max(1, Mathf.FloorToInt(body.width / ColumnPitch));
            rows = Mathf.Max(1, Mathf.FloorToInt(body.height / RowPitch));
            // 行列对齐边缘，多余空间留给间距，余量过大则收紧面板。
            float width = Mathf.Min(body.width,columns * ColumnPitch + (columns-1)*14);
            float height = Mathf.Min(body.height,rows * RowPitch + (rows-1)*14);
            inner = new Rect(Mathf.Round(body.center.x-width/2),Mathf.Round(body.center.y-height/2),width,height);
        }

        public SlotGrid(Rect bounds, float target)
        {
            fixedSide = 0;
            // 每条分隔线按整块可用区域单独取整，首尾固定，不累积单格舍入误差。
            inner = PartySkin.Inset(bounds, 4f);
            columns = Mathf.Max(1, Mathf.RoundToInt(inner.width / target));
            rows = Mathf.Max(1, Mathf.RoundToInt(inner.height / (target + CaptionHeight)));
        }

        // 工艺物品栏固定图标尺寸，剩余宽度均摊给列间距。
        internal SlotGrid(Rect bounds, int columns, int rows, float side)
        {
            fixedSide = side;
            inner = PartySkin.Inset(bounds,4f);
            this.columns = columns;
            this.rows = rows;
        }

        public Rect Cell(int row, int column)
        {
            const float inset = 2f;
            if (fixedSide>0)
            {
                float pitch=fixedSide+2*inset, height=pitch+CaptionHeight;
                float x = columns == 1 ? inner.center.x-pitch/2 : inner.x+(inner.width-pitch)*column/(columns-1);
                float y = rows == 1 ? inner.center.y-height/2 : inner.y+(inner.height-height)*row/(rows-1);
                return new Rect(Mathf.Round(x)+inset,Mathf.Round(y)+inset,fixedSide,fixedSide+CaptionHeight);
            }
            return Rect.MinMaxRect(
                Mathf.Round(inner.x + inner.width * column / columns) + inset,
                Mathf.Round(inner.y + inner.height * row / rows) + inset,
                Mathf.Round(inner.x + inner.width * (column + 1) / columns) - inset,
                Mathf.Round(inner.y + inner.height * (row + 1) / rows) - inset);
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
            if(!saleSelection.Add(item)) saleSelection.Remove(item);
            saleAnchor=item;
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

    public bool SetEquipmentLocked(InventoryItem item, bool locked)
    {
        if (item?.equipment == null || !ContainsItem(item)) return false;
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
        float height = !OnlyEquipment ? 78f : 116f;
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
        if (GamePlaceholder.WorkshopChoice(new Rect(rect.xMax - 32f, rect.y + 6f, 24f, 24f), "×"))
            saleMenuPosition = null;
        bool equipment = OnlyEquipment;
        bool anyUnlocked = false;
        foreach (InventoryItem item in saleSelection)
            if (item.equipment?.isLocked != true) { anyUnlocked = true; break; }
        if (equipment && GamePlaceholder.WorkshopChoice(new Rect(rect.x + 9f, rect.yMax - 80f, rect.width - 18f, 33f),
            anyUnlocked ? "上锁装备" : "解锁装备"))
        {
            foreach (InventoryItem item in saleSelection) SetEquipmentLocked(item, anyUnlocked);
            saleMenuPosition = null;
        }
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && anyUnlocked;
        if (GamePlaceholder.WorkshopChoice(new Rect(rect.x + 9f, rect.yMax - 42f, rect.width - 18f, 33f),
            !anyUnlocked ? "已上锁" : saleSelection.Count > 1 ? "批量丢弃" : "丢弃")) BeginDiscard();
        GUI.enabled = enabled;
    }

    // 宿主统一绘制页面背景和标题，网格与鼠标判定共用同一套格子坐标。
    [System.NonSerialized] private PartySkin skin;

    private static Rect StockClose(Rect panel) => new(panel.xMax-67,panel.y+7,46,46);

    private static StockFilters FilterLayout(Rect panel,bool categories,bool rules) =>
        new(new Rect(panel.x+20,panel.y+(categories ? StockFilters.Top : 71),panel.width-40,StockFilters.Side),
            categories ? StockFilters.Categories : 0,rules ? 106 : 0);

    internal void DrawStockBoard(Rect panel,float sidebar=0,bool categories=true,bool rules=false)
    {
        var content=panel;
        content.xMin+=sidebar;
        StockLedger.Board(panel,StockDivider(content,categories,rules),panel.yMax-56,sidebar>0?content.x:0,sidebar>0);
    }

    private float StockDivider(Rect content,bool categories,bool rules) =>
        categories || activeCategory==InventoryCategory.Equipment
            ? FilterLayout(content,categories,rules).Divider : content.y+72;

    internal System.Action<Rect, string, InventoryItem> TutorialHint;
    internal bool Draw(Rect panel, PartySkin theme, bool salePicker = false, InventorySystem transferTarget = null,
        System.Action<Rect, InventoryItem> pickItem = null, System.Predicate<InventoryItem> eligible = null,
        System.Action<Rect> balance = null,float hintOffset=0,bool exhibitPicker=false)
    {
        skin = theme;
        EnsureStyles();
        lastBounds = panel;
        UpdateDrag(Event.current, pickItem == null && !saleMenuPosition.HasValue && discard == null);
        var browser = eligible == null || exhibitPicker ? GearTools?.Invoke() : null;
        if(pickItem!=null || salePicker) DrawStockBoard(panel,categories:!salePicker && (eligible==null || exhibitPicker),rules:browser!=null);
        if (browser != null && browser.open)
        {
            hoveredItem = null;
            browser.Draw(panel, theme);
            return false;
        }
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
        bool categories=!salePicker && (eligible==null || exhibitPicker);
        Rect close=categories ? WorkshopCards.CloseArea(panel) : StockClose(panel);
        TutorialHint?.Invoke(close,"关闭",null);
        if (WorkshopCards.CloseButton(close))
        {
            CloseDrag();
            ClearSaleSelection();
            hoveredItem = null;
            return true;
        }

        var filters=FilterLayout(panel,categories,browser!=null);
        if (categories)
        {
            for (int i = 0; i < categoryNames.Length; i++)
                DrawCategoryButton(filters.Action(i),categoryNames[i],StockFilters.Category(i));
        }
        if (activeCategory == InventoryCategory.Equipment)
        {
            if (browser != null && GamePlaceholder.WorkshopChoice(new Rect(right - 102, filters.TypeY+1, 102, 32),
                browser.Filtering ? "筛选中 · 规则" : "筛选与规则", browser.Filtering))
            {
                CloseDrag();
                ClearSaleSelection();
                categoryAnchor = 0;
                browser.open = true;
            }
            string before = equipmentFilter;
            DrawEquipmentFilters(filters,ref equipmentFilter,EquipmentTypeButton,skin);
            if (equipmentFilter != before)
            {
                CloseDrag();
                ClearSaleSelection();
                categoryAnchor = 0;
            }
        }

        float footer = panel.yMax - 48f;
        float step = Mathf.Min(74f, (right - left - 254f) / 4f);
        DrawSortButton(new Rect(left, footer, step - 4f, 32), "类型", InventorySortMode.Type);
        DrawSortButton(new Rect(left + step, footer, step - 4f, 32), "价值", InventorySortMode.Value);
        DrawSortButton(new Rect(left + step * 2, footer, step - 4f, 32), "位阶", InventorySortMode.Rank);
        DrawSortButton(new Rect(left + step * 3, footer, step - 4f, 32), "品质", InventorySortMode.Quality);

        List<InventorySlotRef> categorySlots = GetCategorySlots(eligible == null || exhibitPicker ? activeCategory : InventoryCategory.All);
        if (eligible != null) categorySlots.RemoveAll(slot => !eligible(slot.item));
        int visibleSlots = Limited || IsWarehouse ? categorySlots.Count + CountFreeSlots() : int.MaxValue;
        var hint=hintOffset>0
            ? new Rect(left+hintOffset,panel.y+14,close.x-left-hintOffset-6,32)
            : new Rect(left,panel.y+44,panel.width-40,22);
        if(!ChestActive && chestRun?.More==true && pickItem==null && !salePicker && hintOffset>0)
        {
            var resume=new Rect(close.x-170,panel.y+11,155,36);
            hint.xMax=resume.x-6;
            if(GamePlaceholder.WorkshopChoice(resume,"继续开箱",true)) { ResumeChest(); return false; }
        }
        GUI.Label(hint,
            exhibitPicker ? $"选择展品    ·    可用 {categorySlots.Count} 件    ·    仅可选择自制、完好且未上锁的装备，同款最多展示 {ShopBoard.MaxPerPlan} 件" :
            eligible != null ? $"仅显示可交付物品（{categorySlots.Count} 组） · 左键选择或取消 · 上锁装备已排除" :
            pickItem != null ? "高亮物品可交付，点击选择，再次点击取消。" :
            (transferFailed ? "存取失败，请检查目标背包空间。  " : "") +
            $"已用 {Used}/{(Limited || IsWarehouse ? Capacity.ToString() : "不限")} 格   " +
            (transferTarget != null ? "按住 Alt 点击整组存取   " : Limited ? "回基地后可存取   " : "") +
            (pending.Count > 0 ? $"待领取 {pending.Count} 组，清出空间后自动领取   " : "") +
            "Shift 连选 · Ctrl / Cmd 多选 · 右键丢弃    " +
            (activeCategory == InventoryCategory.Equipment ? "选中后悬停对比 · 右键上锁" :
                activeCategory == InventoryCategory.Chests ? "双击预览 / 开箱" :
                activeCategory == InventoryCategory.Special && UseArtisanScroll!=null ? "双击使用工匠技能卷轴" : ""), stockHint);

        float gridTop=StockDivider(panel,categories,browser!=null);
        Rect grid = Rect.MinMaxRect(panel.x + 16f, gridTop + 3f, panel.xMax - 16f, footer - 14);
        var layout = new SlotGrid(grid);
        int categoryPageCount = Mathf.Max(1, Mathf.CeilToInt(categorySlots.Count / (float)layout.Count));
        categoryAnchor = Mathf.Clamp(categoryAnchor, 0, Mathf.Max(0, categorySlots.Count - 1));
        int categoryPage = categoryAnchor / layout.Count;
        if (draggedItem == null && !saleMenuPosition.HasValue &&
            GameUi.PageByWheel(panel, categoryPageCount, ref categoryPage))
            categoryAnchor = categoryPage * layout.Count;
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
                Rect cell = layout.Cell(row, column);
                Rect slotRect = SlotGrid.Art(cell);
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
                DrawSlot(cell, slotRef?.item);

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
                if (transferTarget != null && GUI.enabled && slotRef != null && current.alt &&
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
                {
                    StockLedger.Focus(slotRect);
                    if (draggedItem != slotRef.item) PartySkin.SelectionMark(slotRect);
                }
                if (saleMenuPosition.HasValue)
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
                    if (slotItem?.item?.definitionId == ItemRegistry.ArtisanScroll && current.clickCount >= 2 &&
                        !salePicker && pickItem == null && eligible == null && UseArtisanScroll != null)
                    {
                        CloseDrag();
                        current.Use();
                        UseArtisanScroll();
                        hoveredItem = null;
                        return false;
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
                        dragCandidate = slotRef;
                        dragOrigin = current.mousePosition;
                        dragOffset = dragOrigin - slotRect.center;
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
        if (balance!=null && right-next.xMax>=126)
            balance(new Rect(right-Mathf.Min(right-next.xMax,182),footer,Mathf.Min(right-next.xMax,182),34));
        else if (right - next.xMax >= 120)
            GUI.Label(new Rect(right - 120, footer, 120, 32), $"本类 {categorySlots.Count} 格", skin.caption);
        if (GamePlaceholder.WorkshopChoice(previous, "上一页"))
        {
            CloseDrag();
            categoryAnchor = ((categoryPage - 1 + categoryPageCount) % categoryPageCount) * layout.Count;
        }
        if (GamePlaceholder.WorkshopChoice(next, "下一页"))
        {
            CloseDrag();
            categoryAnchor = ((categoryPage + 1) % categoryPageCount) * layout.Count;
        }

        if (draggedItem != null && current.type == EventType.Repaint)
        {
            Rect slot = layout.Cell(0, 0);
            float slotSize = Mathf.Min(120f, Mathf.Min(slot.width, slot.height));
            Vector2 center = current.mousePosition - dragOffset;
            Rect cursorRect = new Rect(center.x - slotSize * .5f, center.y - slotSize * .5f, slotSize, slotSize);
            DrawItem(cursorRect, draggedItem, caption: false);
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
        itemStyle ??= new GUIStyle(GUI.skin.label)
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
        stockHint ??= new GUIStyle(tooltipStyle) { alignment=TextAnchor.MiddleLeft, clipping=TextClipping.Clip };
        tooltipTitleStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            normal = { textColor = PartySkin.Teal }
        };
    }

    private void DrawSlot(Rect cell, InventoryItem item)
    {
        DrawStockSlot(skin,cell,item==draggedItem ? null : item,SlotGrid.Art(cell).Contains(Event.current.mousePosition));
    }

    internal void DrawStockSlot(PartySkin theme,Rect cell,InventoryItem item,bool hover,bool selected=false,
        bool dark=false,bool showKind=true)
    {
        if(Event.current.type!=EventType.Repaint) return;
        skin=theme;
        EnsureStyles();
        var art=SlotGrid.Art(cell);
        StockLedger.Slot(art,hover:hover,empty:item==null,dark:dark);
        if(item!=null) DrawItem(cell,item,showKind:showKind,dark:dark);
        if(selected) StockLedger.Focus(art);
    }

    public bool TryDrawItemIcon(Rect area, string itemId,bool showKind=true)
    {
        if (!DrawItemPicture(area,itemId)) return false;
        if (showKind) ItemKinds.Draw(area,itemId);
        return true;
    }

    private bool DrawItemPicture(Rect area,string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return false;
        if (ItemIconAtlas.TryDraw(area, itemId)) return true;
        var plan=BlueprintOffer.Find(itemId);
        if(plan!=null)
        {
            var art=plan.gem ? ItemIconProvider?.Invoke(plan.id) :
                EquipmentIconProvider?.Invoke(EquipmentRegistry.Find(plan.id));
            if(!art) return false;
            var traits=plan.gem?default:Blueprints.GetUpgrades(plan.id).traits;
            BlueprintArt.Draw(area,art,traits,PartySkin.Inset(area,-2));
            return true;
        }
        var icon=ItemIconProvider?.Invoke(itemId);
        if(!icon) return false;
        GUI.DrawTexture(area,icon,ScaleMode.ScaleToFit,true);
        return true;
    }

    internal void DrawEquipmentSlot(PartySkin theme, Rect rect, EquipmentItem gear, Texture2D customIcon = null,float header=0,bool showKind=true,bool background=true)
    {
        if (Event.current.type != EventType.Repaint) return;
        if(background) theme.DrawQuality(rect, gear);
        rect.yMin+=header;
        Texture2D icon = customIcon ?? EquipmentIconProvider?.Invoke(EquipmentRegistry.Find(gear.definitionId));
        // 图片按格子中心定位，点数、镶嵌和装饰均为独立覆盖层。
        Rect picture = PartySkin.Inset(rect, PartySkin.EquipmentPadding(rect) + 2);
        if (icon != null) GUI.DrawTexture(picture, icon, ScaleMode.ScaleToFit);
        theme.DrawEquipmentOverlay(rect, gear, false, ItemIconProvider);
        if(showKind) ItemKinds.Draw(rect,ItemKinds.Kind.装备);
    }

    internal void DrawStockItem(PartySkin theme, Rect rect, InventoryItem item, bool showAmount = true, bool caption = true, bool showKind = true, bool background = true)
    {
        skin = theme;
        EnsureStyles();
        DrawItem(rect, item, showAmount, caption, showKind, background);
    }

    private void DrawItem(Rect cell, InventoryItem item, bool showAmount = true, bool caption = true, bool showKind = true, bool background = true,bool dark=false)
    {
        if (Event.current.type != EventType.Repaint) return;
        var rect = caption ? SlotGrid.Art(cell) : cell;
        if (caption) skin.ItemCaption(cell, item.item?.type==ItemType.ManaShard &&
            ManaShard.Find(item.item.definitionId) is ManaShard shard ? shard.AffinityLabel : item.equipment?.displayName ?? item.displayName,dark);
        if (item.equipment != null)
            DrawEquipmentSlot(skin, rect, item.equipment, showKind:showKind, background:background);
        else if(background)
            skin.DrawItemQuality(rect, item.item);
        Rect iconRect = SlotGrid.Picture(rect,item.item?.type);
        if (CraftRelic.Find(item.item?.definitionId) is CraftRelic relic)
        {
            skin.Relic(iconRect, relic);
        }
        else if (item.equipment == null && !TryDrawItemIcon(iconRect, item.item?.definitionId,false))
        {
            if (item.item != null && !TreasureChest.IsChest(item.item.definitionId))
                skin.ItemEmblem(iconRect, item.item.type);
            else
            {
                Color oldColor = GUI.color;
                GUI.color = item.color;
                GUI.DrawTexture(iconRect, itemTexture);
                GUI.color = oldColor;
                string label = TreasureChest.IsChest(item.item?.definitionId) ? $"{item.item.rank}阶箱" :
                    item.displayName.Substring(0, Mathf.Min(3, item.displayName.Length));
                GUI.Label(iconRect, label, itemStyle);
            }
        }
        skin.DrawStonePoints(rect,item.item);
        if (showKind && item.equipment == null) ItemKinds.Draw(rect, item.item?.definitionId);
        ResourceMarker?.Invoke(rect, item.item?.definitionId);
        if(showAmount && item.item?.design is DecorationDesign design)
            skin.StackCount(rect,design.uses.ToString());
        else if (showAmount && (item.quantity > 1 || item.item?.IsStackable == true))
            skin.StackCount(rect, item.quantity.ToString());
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

    private void UpdateDrag(Event current, bool canDrag)
    {
        if (dragCandidate == null && draggedItem == null) return;
        if (!canDrag || !GUI.enabled || current.rawType == EventType.MouseDown ||
            current.rawType == EventType.MouseLeaveWindow ||
            (current.rawType == EventType.MouseUp && (dragCandidate != null || current.type == EventType.Used)) ||
            (dragCandidate != null && current.type == EventType.ScrollWheel))
        {
            CloseDrag();
            return;
        }

        if (current.type != EventType.MouseDrag || current.button != 0) return;
        if (dragCandidate != null && (current.mousePosition - dragOrigin).sqrMagnitude >= DragThreshold * DragThreshold)
        {
            var source = dragCandidate;
            dragCandidate = null;
            if (source.page >= pages.Length || !ReferenceEquals(pages[source.page][source.slot], source.item))
                CloseDrag();
            else
            {
                draggedPage = source.page;
                draggedSlot = source.slot;
                draggedItem = source.item;
            }
        }
        current.Use();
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
        return CategoryOf(item.type, item.definitionId);
    }

    internal static string CategoryLabel(InventoryCategory category) =>
        categoryNames[category==InventoryCategory.All ? 0 : category==InventoryCategory.Designs ?
            categoryNames.Length-1 : (int)category+1];

    internal static InventoryCategory CategoryOf(ItemType type, string definitionId)
    {
        if (IsMaterial(type)) return InventoryCategory.Materials;
        return type switch
        {
            ItemType.ProcessingSupply => InventoryCategory.Processing,
            ItemType.Decoration => InventoryCategory.Decoration,
            ItemType.Design => InventoryCategory.Designs,
            ItemType.RawGem => InventoryCategory.RawGems,
            ItemType.Gem => InventoryCategory.Gems,
            ItemType.ManaShard => InventoryCategory.Runes,
            ItemType.Special when CraftRelic.Find(definitionId) != null => InventoryCategory.Relics,
            ItemType.Miscellaneous when TreasureChest.IsChest(definitionId) => InventoryCategory.Chests,
            _ => InventoryCategory.Special
        };
    }

    // 图标顺序与专精表一致。第一格恢复全部，类型名仅在悬停时贴着图标显示。
    internal static void DrawEquipmentFilters(StockFilters filters, ref string selected,
        System.Func<Rect, int, bool, bool> typeButton, PartySkin skin)
    {
        var types = EquipmentSpecializationRules.Definitions;
        int count = types.Count + 1;
        for (int i = 0; i < count; i++)
        {
            string category = i == 0 ? null : types[i - 1].category;
            Rect cell = filters.Type(i);
            bool clicked = typeButton?.Invoke(cell, i, category == selected) ??
                skin.Button(cell, category ?? "全部", false, category == selected);
            if (clicked) selected = category;
        }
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
        bool clicked = CategoryButton?.Invoke(rect, category, selected) ?? skin.Button(rect, text, false, selected);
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
        bool clicked = GamePlaceholder.WorkshopChoice(rect,text,selected);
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
        if (gear.traits.Count > 0)
        {
            text += $"\n图纸    {gear.traits.Levels}";
            if (gear.traits.Level(BlueprintTrait.英雄) >= 0)
                text += $"    英雄穿戴本体 +{gear.traits.Hero(gear.quality)}%";
            if (details)
            {
                text += "\n" + BlueprintTraits.Describe(gear.traits.first, gear.traits.firstLevel, true,gear.traits.armyMaster);
                if (gear.traits.Count > 1)
                    text += "\n" + BlueprintTraits.Describe(gear.traits.second, gear.traits.secondLevel, true,gear.traits.armyMaster);
                if (gear.traits.Count > 2)
                    text += "\n" + BlueprintTraits.Describe(gear.traits.third, gear.traits.thirdLevel, true,gear.traits.armyMaster);
            }
        }
        if (gear.isLocked) text += "\n已上锁 · 不参与一键装备和出售";
        if (gear.isBroken) text += $"\n已损坏 · 加成停用　基地修复 {gear.RepairCost:N0} 金币";
        if (details)
            text += $"\n{GetEquipmentTypeLabel(gear.type)} · {gear.category}    售价 {gear.SalePrice:N0} 金币    属性倍率 {gear.AttributeMultiplier:0.##%}";
        if (gear.processingPoints > 0) text += $"\n剩余加工次数 {gear.processingPoints}";
        if (gear.decorationPoints > 0)
            text += (gear.processingPoints > 0 ? "     " : "\n") + $"剩余装饰次数 {gear.decorationPoints}";
        return text + $"\n已用魔力 {gear.magicValue}     剩余魔力 {gear.FreeMagicCapacity}";
    }

    private static readonly GameUi.HoverTimer itemHoverTimer=new();
    internal void DrawTooltip(InventoryItem item)
    {
        if (item == null || ItemKinds.HoveredType!=null || item.equipment==null && !itemHoverTimer.Ready(item.id)) return;

        if (item.equipment != null)
        {
            EquipmentItem baseline = null;
            if (saleSelection.Count == 1)
                foreach (var entry in saleSelection) baseline = entry.equipment;
            skin.DrawEquipmentTip(item.equipment, new Rect(0, 0, GameUi.Width, GameUi.Height), ItemIconProvider, baseline);
            return;
        }
        DrawItemDetails(item);
    }

    private void DrawItemDetails(InventoryItem item,string typeLabel=null)
    {
        string title;
        List<string> lines;
        if(item.item?.design is DecorationDesign design)
        {
            title=design.title;
            lines=new List<string>(design.Description().Split('\n'));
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
                    : $"类型：{typeLabel??gameItem.TypeLabel}",
                relic != null ? relic.Label : gameItem.type == ItemType.ProcessingSupply
                    ? $"等级：{gameItem.rank}"
                    : $"位阶：{gameItem.rank}",
                $"价值：{gameItem.value}",
                $"数量：{quantityLabel}"
            };
            if (gameItem.quality != ItemQuality.None) lines.Insert(2, $"品质：{gameItem.QualityLabel}");
            if (ManaShard.Find(gameItem.definitionId) is ManaShard shard)
            {
                lines.Add($"容量 {shard.capacity}    {shard.AffinityLabel}    契合率 {shard.MatchPercent}%");
                lines.Add("背景颜色表示位阶，左上角数字表示容量。");
                lines.Add("魔法与装饰 · 附魔。每格独立抽取，完工后选一枚。");
            }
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
            if (relic != null)
            {
                lines.Add("可交易 · " + relic.Effect);
                lines.Add($"设计图 · 消耗 {BlacksmithWorkshopSystem.DesignPrice(relic)} 同族装饰值");
                lines.Add(relic.lore);
            }
            else if (gameItem.definitionId == ItemRegistry.ArtisanScroll)
                lines.Add("学院出产 · 在基地仓库双击使用，永久增加 1 点工匠技能点。");
            else if (gameItem.definitionId == ItemRegistry.EventPriorityScroll)
                lines.Add("每张让派遣提前 1 回合，可连续使用。抢占领主计划需 1 张，同时提前 1 回合。");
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

        DrawInfoLines(title,lines);
    }

    private void DrawInfoLines(string title,List<string> lines)
    {
        float width = 220f;
        float height;
        // 宽度按最长一行自适应，否则“符文（类型·起源）魔力-3 加成”这类长行会被截断。
        float contentWidth = tooltipTitleStyle.CalcSize(new GUIContent(title)).x;
        foreach (string line in lines)
        {
            contentWidth = Mathf.Max(contentWidth, tooltipStyle.CalcSize(new GUIContent(line)).x);
        }
        width = Mathf.Clamp(contentWidth + 24f, width, GameUi.Width - 16f);
        float rowHeight = Mathf.Clamp((GameUi.Height - 68f) / Mathf.Max(1, lines.Count), 15f, 20f);
        height = 49f + lines.Count * rowHeight;
        var tooltipRect = PartySkin.HoverBounds(width, height);
        skin.HoverPaper(tooltipRect, true);
        GUI.Label(new Rect(tooltipRect.x+10,tooltipRect.y+4,width-20,28), title, skin.onJade);
        float lineTop = tooltipRect.y + 39;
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
            foreach (var plan in CityBuildingPlan.All)
            {
                if (!plan.Industry) continue;
                for (int i=0;i<4;i++)
                    if (LandIndustry.Product(plan.kind,i)==type)
                        lines.Add($"领地及城市交易区 · {plan.names[0]}{(i<2?"主产":"副产")}");
            }
            lines.Add("战斗 · 普通战利品、清剿营地、地下城层奖");
            lines.Add("交易 · 流浪商人、地精商店、材料交易所");
            bool geology = type is ItemType.Mineral or ItemType.Wood or ItemType.MagicStone or ItemType.Soul;
            string hunt = geology ? "地质勘探站" : "猎人小屋";
            bool mine = type == ItemType.Mineral || (rank==1 && System.Linq.Enumerable.Any(EquipmentRegistry.Definitions,
                d => d.rank==1 && d.materialRequirements.Count is >0 and <=3 &&
                    System.Linq.Enumerable.Any(d.materialRequirements, part => part.id==id)));
            lines.Add($"地点 · 风车{(mine ? "、废弃矿井" : "")}、{hunt}标记野兽");
            lines.Add("宝箱 · 制造材料包（优质或完美）");
            lines.Add(type == ItemType.Mineral ? "熔山巨炉 · 矿物奖励、普通材料提纯" : "熔山巨炉 · 普通材料提纯");
            if (rank == 1 && item == System.Linq.Enumerable.FirstOrDefault(ItemRegistry.Definitions,
                d => d.type == type && d.rank == 1 && d.IsStackable && (type != ItemType.Wood || d.displayName == "橡木")))
                lines.Add("新手教学 · 领主大厅首单备料");
        }
        else switch (product)
        {
            case GuildProduct.Kit:
                lines.Add("领地及城市交易区 · 宝石工坊、战利品、宝箱精锻包"); break;
            case GuildProduct.Decor:
                lines.Add("领地及城市交易区 · 古纹工坊、战利品、营地、宝箱"); break;
            case GuildProduct.Raw:
                lines.Add("领地及城市交易区 · 宝石工坊、宝石商人、宝箱、营地");
                lines.Add("星陨之夜采集、星穹观测台、镜光塔"); break;
            case GuildProduct.Stone:
                lines.Add("铁匠铺宝石加工、宝石商人、宝箱");
                lines.Add(rank <= 4 ? "星陨之夜采集、拆下已镶嵌宝石" : "拆下已镶嵌宝石"); break;
            case GuildProduct.Rune:
                lines.Add("领地及城市交易区 · 古纹工坊、宝箱"); break;
            case GuildProduct.Relic:
                lines.Add("击败英雄或强敌、宝箱、城市战利品");
                lines.Add(rank == 6 ? "深渊裂口、大竞技场五胜奖励" : "大竞技场五胜奖励");
                break;
            case GuildProduct.Star:
                lines.Add("领地及城市交易区 · 古纹工坊、黑市、宝箱、地下城末层、奇观活动"); break;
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
