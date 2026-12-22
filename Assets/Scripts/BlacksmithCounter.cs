using System;
using System.Collections.Generic;

/// <summary>六个柜位存放顾客的需求，待售装备仍然留在玩家背包。</summary>
public sealed class BlacksmithCounter
{
    public const int Capacity = 6;
    private const float MinVisitDelay = 9f;
    private const float MaxVisitDelay = 15f;
    private static readonly string[] Guests =
    {
        "human_militia", "elf_scout", "dwarf_miner", "human_skirmisher",
        "elf_huntress", "dwarf_longbeard", "archer_001", "elf_charm_witch"
    };

    public CraftBlessing Blessing { get; set; }

    public sealed class Request
    {
        public readonly int SlotIndex;
        public readonly InventoryItem Item;
        public readonly GameUnit Customer;
        public float Age { get; internal set; }
        private readonly BlacksmithCounter counter;
        public int Price => counter.Blessing?.AbundanceSeconds > 0f
            ? (int)Math.Round(Item.equipment.SalePrice * (100d + counter.Blessing.SaleBonus) / 100d) : Item.equipment.SalePrice;

        internal Request(BlacksmithCounter counter, int slotIndex, InventoryItem item, string guestId)
        {
            this.counter = counter;
            SlotIndex = slotIndex;
            Item = item;
            Customer = UnitRegistry.CreateInstance(guestId);
        }
    }

    private readonly InventorySystem inventory;
    private readonly Random random = new();
    private readonly HashSet<InventoryItem> listings = new();
    private readonly Request[] slots = new Request[Capacity];
    private readonly float[] visitDelays = new float[Capacity];
    public Request this[int index] => slots[index];
    public int ListedCount => listings.Count;
    public int WaitingCount { get; private set; }
    private readonly GlobalTechnology technology;
    public int OpenSlots => technology[Technology.Counter];
    public bool CanVisit => WaitingCount < OpenSlots && WaitingCount < ListedCount;

    internal BlacksmithCounter(InventorySystem inventory, GlobalTechnology technology)
    {
        this.inventory = inventory;
        this.technology = technology ?? new GlobalTechnology();
        for (int i = 0; i < Capacity; i++) visitDelays[i] = RollVisitDelay();
    }

    private float RollVisitDelay() =>
        MinVisitDelay + (float)random.NextDouble() * (MaxVisitDelay - MinVisitDelay);

    public bool IsListed(InventoryItem item) => listings.Contains(item);

    public void Toggle(InventoryItem item) => SetListed(item, !IsListed(item));

    internal Action<InventoryItem,bool> ManualListing;
    internal void AutoList(InventoryItem item)
    {
        if (item.equipment?.isLocked == false && inventory.ContainsItem(item)) listings.Add(item);
    }

    public void SetListed(InventoryItem item, bool listed)
    {
        ManualListing?.Invoke(item, listed);
        if (!listed || item?.equipment?.isLocked == true) Withdraw(item);
        else if (item?.equipment != null && item.quantity > 0 && inventory.ContainsItem(item))
            listings.Add(item);
    }

    // 由背包在装备离开时同步调用，避免同名装备互相替代或重新入包时自动上架。
    internal void Withdraw(InventoryItem item)
    {
        if (!listings.Remove(item)) return;
        int index = Array.FindIndex(slots, r => r?.Item == item);
        if (index >= 0) Dismiss(slots[index]);
    }

    public void Tick(float seconds)
    {
        if (seconds <= 0f) return;
        foreach (Request request in slots)
            if (request != null) request.Age += seconds;
        // 仅加速空位倒计时，跨过到期时刻的帧按生效时长折算。
        seconds += 0.5f * Math.Min(seconds, Blessing?.AbundanceSeconds ?? 0f);
        // 各空位同时计时。按实际到期顺序分配装备，余货不足时暂停其余空位。
        while (seconds > 0f && CanVisit)
        {
            int next = -1;
            for (int i = 0; i < OpenSlots; i++)
                if (slots[i] == null && (next < 0 || visitDelays[i] < visitDelays[next])) next = i;

            float elapsed = Math.Min(seconds, visitDelays[next]);
            for (int i = 0; i < OpenSlots; i++)
                if (slots[i] == null) visitDelays[i] -= elapsed;
            seconds -= elapsed;
            if (visitDelays[next] > 0f) break;
            SeatCustomer(next);
        }
    }

    private void SeatCustomer(int index)
    {
        var available = new List<InventoryItem>(listings);
        var guests = new List<string>(Guests);
        foreach (Request waiting in slots)
        {
            if (waiting == null) continue;
            available.Remove(waiting.Item);
            guests.Remove(waiting.Customer.id);
        }
        slots[index] = new Request(this, index, available[random.Next(available.Count)], guests[random.Next(guests.Count)]);
        WaitingCount++;
        CraftAudio.Play(Cue.Customer);
    }

    public Request NextWaitingAfter(int slotIndex)
    {
        for (int offset = 1; offset < Capacity; offset++)
        {
            Request request = slots[(slotIndex + offset) % Capacity];
            if (request != null) return request;
        }
        return null;
    }

    public void Dismiss(Request request)
    {
        if (request == null || slots[request.SlotIndex] != request) return;
        int index = request.SlotIndex;
        slots[index] = null;
        visitDelays[index] = RollVisitDelay();
        WaitingCount--;
    }

    public bool TrySell(Request request, out int price)
    {
        price = 0;
        if (request == null || slots[request.SlotIndex] != request || !IsListed(request.Item) ||
            request.Item.equipment.isLocked) return false;
        if (!inventory.TryRemoveItemQuantity(request.Item, 1)) return false;
        // 普通装备扣完会由背包撤下，堆叠装备则只结束本次需求。
        if (request.Item.quantity > 0) Dismiss(request);
        price = request.Price;
        Blessing?.RecordSale(request.Item.equipment, 1);
        return true;
    }
}
