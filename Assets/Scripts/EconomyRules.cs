using UnityEngine;

// 固定的经济参数，与 NPC 的相对强度无关。
public static class EconomyRules
{
    private static readonly int[] forgeSeconds = { 25, 45, 75, 120, 195, 300, 480 };
    private static readonly int[] miningSeconds = { 20, 30, 50, 75 };

    public static int MiningSeconds(int rank) => miningSeconds[Mathf.Clamp(rank, 1, ItemRegistry.MaterialTiers) - 1];
    public static int ForgeSeconds(int rank) => forgeSeconds[Mathf.Clamp(rank, 1, 7) - 1];
    public static int RewardValue(int rank) => 100 << (Mathf.Clamp(rank, 1, 7) - 1);

    public static int WatermillGold(int rank, System.Random random)
    {
        long total = 0;
        int count = 0;
        foreach (var unit in UnitRegistry.Units)
        {
            if (unit.rank != rank) continue;
            total += (long)unit.RecruitmentCost * unit.maxFormationCount;
            count++;
        }
        return count == 0 ? 0 : Mathf.RoundToInt(total / (float)count * 0.15f * random.Next(90, 111) / 100f);
    }

    public static EquipmentDefinition OrderRecipe(int rank)
    {
        foreach (var recipe in EquipmentRegistry.Definitions)
            if (recipe.rank == rank && recipe.type == EquipmentType.Weapon &&
                BlacksmithFunctionRules.TryGetBlueprintFunction(recipe, out var function) &&
                function == BlacksmithFunction.Forging) return recipe;
        return null;
    }

    public static void Give(InventorySystem bag, InventoryItem item)
    {
        bag.Receive(item);
    }
}
