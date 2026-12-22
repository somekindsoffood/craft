using UnityEngine;

public sealed partial class AdventureSite
{
    public const float TreatmentRate = 0.25f;
    public const float RefiningRate = 0.10f;
    public const int HuntMaterialCount = 5;
    public MapWarband Target { get; private set; }
    public GatheringResourceType HuntMaterial { get; private set; }
    public int HuntRank { get; private set; }
    private static readonly string[] beasts =
        { "dwarf_hound", "elf_forest_wolf", "elf_forest_wolf", "human_royal_griffin",
          "human_royal_griffin", "elf_unicorn", "elf_moon_dragon" };

    internal static bool IsHuntBeast(GameUnit unit) => System.Array.IndexOf(beasts,unit.id)>=0;

    public MapWarband StartHunt(Vector2Int tile, int rank)
    {
        if (!IsHunt || Target != null) return null;
        HuntRank = Mathf.Clamp(rank, 1, 7);
        var choices = kind == SiteKind.Survey
            ? new[] { GatheringResourceType.Mineral, GatheringResourceType.Wood,
                GatheringResourceType.MagicStone, GatheringResourceType.Soul }
            : new[] { GatheringResourceType.Leather, GatheringResourceType.Bone,
                GatheringResourceType.Fur, GatheringResourceType.Blood };
        HuntMaterial = Pick(choices);
        var beast = UnitRegistry.CreateInstance(beasts[HuntRank - 1]);
        beast.formationCount = Mathf.Max(1, beast.maxFormationCount / 2);
        Target = new MapWarband(null, FactionRegistry.Wild, tile, $"标记野兽 · {beast.displayName}")
            { huntOrigin = this };
        Target.TryAddUnit(beast);
        return Target;
    }

    internal void LoseHunt(MapWarband target) { if (Target == target) Target = null; }

    public string FinishHunt(MapWarband defeated, InventorySystem bag)
    {
        if (Target == null || defeated != Target || bag == null) return null;
        Target = null;
        var material = GatheringLocationSystem.PickMaterial(HuntMaterial, ItemRegistry.MaterialTier(HuntRank), random);
        bag.Receive(material.CreateInstance().ToInventoryItem(HuntMaterialCount));
        return $"狩猎完成，额外获得{material.displayName} ×{HuntMaterialCount}。";
    }

    public static float RefinementGain(GameUnit unit)
    {
        if (unit == null || unit.EquipmentSlotCount == 0) return 0;
        float total = 0;
        foreach (var slot in unit.equipmentSlots) total += slot.RefinementGain(unit.formationCount);
        return total / unit.EquipmentSlotCount;
    }

    public static int RefinementPrice(GameUnit unit) => RefinementGain(unit) <= 0 ? 0 :
        Mathf.Max(1, Mathf.RoundToInt(unit.RecruitmentCost * unit.formationCount * RefiningRate));

    public bool Refine(GameUnit unit, float now, ref int gold)
    {
        if (kind != SiteKind.Refinery || now >= Expires) return false;
        int price = RefinementPrice(unit);
        if (price == 0 || gold < price) return false;
        ApplyRefinement(unit);
        gold -= price;
        return true;
    }

    internal static void ApplyRefinement(GameUnit unit)
    {
        foreach (var slot in unit.equipmentSlots) slot.RefinementGain(unit.formationCount, true);
    }

    public static int TreatmentPrice(TeamMember member)
    {
        var hero = member.Character;
        if (hero != null)
        {
            if (hero.Role != CharacterRole.Hero || !hero.IsInjured || hero.maxHealth <= 0) return 0;
            int cost = 200 + Mathf.Max(1, hero.rank) * 300 + Mathf.Max(0, hero.level - 1) * 120;
            return Mathf.Max(1, Mathf.RoundToInt(cost * TreatmentRate));
        }
        var unit = member.Unit;
        if (unit == null || unit.injuredCount <= 0) return 0;
        return Mathf.Max(1, Mathf.RoundToInt(unit.RecruitmentCost * unit.injuredCount * TreatmentRate));
    }

    public bool Treat(TeamMember member, ref int gold)
    {
        int price = TreatmentPrice(member);
        if (kind != SiteKind.Monastery || price == 0 || price > gold) return false;
        if (member.Character != null)
        {
            member.Character.FinishRecovery();
        }
        else
        {
            var unit = member.Unit;
            unit.formationCount += unit.injuredCount;
            unit.injuredCount = 0;
            unit.isInjured = false;
            unit.Normalize();
        }
        gold -= price;
        return true;
    }
}
