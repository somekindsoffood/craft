using System;
using System.Collections.Generic;

// 保留旧柜台存档布局，实际访客与委托见 VisitorBook。
public sealed class BlacksmithCounter
{
    public const int Capacity = 6;
    public CraftBlessing Blessing { get; set; }

    public sealed class Request
    {
        public readonly int SlotIndex;
        public readonly InventoryItem Item;
        public readonly GameUnit Customer;
        public float Age { get; internal set; }
        private readonly BlacksmithCounter counter;
    }

    private readonly InventorySystem inventory;
    private readonly Random random = new();
    private readonly HashSet<InventoryItem> listings = new();
    private readonly Request[] slots = new Request[Capacity];
    // 保留早期存档字段，回合制不再读取倒计时。
    private readonly float[] visitDelays = new float[Capacity];
    public int WaitingCount { get; private set; }
    private readonly GlobalTechnology technology;
    public int OpenSlots => technology[Technology.Counter];
    internal void RetireListings()
    {
        listings.Clear();
        Array.Clear(slots,0,slots.Length);
        WaitingCount=0;
    }
    internal BlacksmithCounter(InventorySystem inventory, GlobalTechnology technology)
    {
        this.inventory = inventory;
        this.technology = technology ?? new GlobalTechnology();
    }

}
