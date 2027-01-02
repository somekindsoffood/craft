using UnityEngine;

public sealed partial class GamePlaceholder
{
    private void StockWorkshopShards()
    {
        void Give(InventoryItem entry)
        {
            if (!inventory.AddItemToEnd(entry)) inventory.Receive(entry);
        }

        for (int tier = 4; tier >= 1; tier--)
        for (int capacity = 6; capacity >= 1; capacity--)
        for (int level = ManaShard.MaxAffinityLevel; level >= 1; level--)
        for (int affinity = 0; affinity < ManaShard.Affinities; affinity++)
            Give(ManaShard.Get(tier, capacity, affinity, level).item.CreateInstance().ToInventoryItem(100));
    }

    // 测试项默认展示一组 14 种倾向。普通游戏打开残片背包时不过滤。
    private int sampleTier = 4, sampleCapacity = 6, sampleAffinityLevel = ManaShard.MaxAffinityLevel;

    private bool SampleShardMatches(GameItem item) =>
        (sampleTier==0 || item.rank==sampleTier) && ManaShard.Find(item.definitionId) is ManaShard shard &&
        (sampleCapacity==0 || shard.capacity==sampleCapacity) && (sampleAffinityLevel==0 || shard.affinityLevel==sampleAffinityLevel);

    private void DrawSampleShardFilters(Rect rect)
    {
        float x = rect.x + 12, y = rect.y + 4;
        float pitch = (rect.width - 172) / (13 + ManaShard.MaxAffinityLevel);
        void Choices(string label, float width, int count, ref int selected)
        {
            GUI.Label(new Rect(x, y, width, 28), label, partySkin.section);
            x += width;
            for (int i = 0; i <= count; i++, x += pitch)
            {
                if (!WorkshopChoice(new Rect(x, y, pitch - 3, 28), i==0?"全部":i.ToString(), selected == i) || selected == i) continue;
                selected = i;
                blacksmithRuneScroll = Vector2.zero;
            }
        }
        Choices("位阶", 44, 4, ref sampleTier);
        x += 6;
        Choices("容量", 44, 6, ref sampleCapacity);
        x += 6;
        Choices("契合", 44, ManaShard.MaxAffinityLevel, ref sampleAffinityLevel);
    }
}
