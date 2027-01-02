using System;
using System.Collections.Generic;
using UnityEngine;

// NPC 直接使用这些上限，玩家通过队伍科技逐步解锁。
public static class WarbandLimits
{
    public const int Combat = 20;
    public const int Heroes = 3;
    public const int Craftsmen = 3;
}

public enum WarbandFormationType
{
    Combat,
    NonCombat
}

[Serializable]
public sealed class WarbandEntry
{
    public GameCharacter character;
    public GameUnit unit;
    public int quantity = 1;
    public int maxQuantity = 1;

    public bool IsCharacter => character != null;
    public bool IsUnit => unit != null;
    public string DisplayName => character != null ? character.displayName : unit?.displayName ?? "未设置";
    public UnitPosition Position => character != null
        ? character.position
        : unit != null ? unit.position : UnitPosition.Middle;
    public bool IsAlive => character != null ? character.IsAlive : unit != null && unit.IsAlive;
    public bool IsInjured => character != null ? character.IsInjured : unit != null && unit.IsInjured;
    public bool IsCombatReady => character != null ? character.CanFight : IsAlive && !IsInjured;
    public int CombatPower => character != null
        ? character.CombatPower
        : unit?.EstimateFormationPower(quantity) ?? 0;

    private WarbandEntry()
    {
    }

    public static WarbandEntry ForCharacter(GameCharacter member)
    {
        if (member == null) return null;

        return new WarbandEntry
        {
            character = member,
            quantity = 1,
            maxQuantity = 1
        };
    }

    public static WarbandEntry ForUnit(GameUnit member, int memberCount = 1, int maximumCount = 1)
    {
        if (member == null) return null;

        maximumCount = Mathf.Max(1, maximumCount);
        return new WarbandEntry
        {
            unit = member,
            quantity = Mathf.Clamp(memberCount, 1, maximumCount),
            maxQuantity = maximumCount
        };
    }

    public bool SetQuantity(int memberCount)
    {
        if (!IsUnit)
        {
            return memberCount == 1;
        }

        if (memberCount < 1 || memberCount > maxQuantity)
        {
            return false;
        }

        quantity = memberCount;
        return true;
    }
}

[Serializable]
public sealed class GameWarband : IDisposable
{
    public string id;
    public string displayName;
    internal DungeonTheme? DungeonRule { get; set; }
    public int maxCombatFormationCount = WarbandLimits.Combat;

    // These values are intentionally configurable until movement balance is defined.
    public float baseMovementSpeed = 1f;
    public float memberSpeedPenalty = 0f;
    public float backpackWeightSpeedPenalty = 0f;
    public float backpackWeight = 0f;

    private readonly List<WarbandEntry> combatFormations = new();
    private readonly List<WarbandEntry> nonCombatFormations = new();
    private readonly InventorySystem backpack;

    public IReadOnlyList<WarbandEntry> CombatFormations => combatFormations;
    public IReadOnlyList<WarbandEntry> NonCombatFormations => nonCombatFormations;
    public InventorySystem Backpack => backpack;
    public int CombatFormationCount => combatFormations.Count;
    public int HeroCount
    {
        get
        {
            int count = 0;
            foreach (WarbandEntry entry in combatFormations)
                if (entry.IsCharacter) count++;
            return count;
        }
    }
    public int NonCombatFormationCount => nonCombatFormations.Count;
    public int TotalFormationCount => CombatFormationCount + NonCombatFormationCount;
    public int TotalMemberCount => CountMembers(combatFormations) + CountMembers(nonCombatFormations);
    public int CombatPower => CalculateCombatPower(combatFormations);
    public float MovementSpeed => Mathf.Max(0f,
        baseMovementSpeed - TotalMemberCount * memberSpeedPenalty -
        backpackWeight * backpackWeightSpeedPenalty);

    public GameWarband(string warbandId, string name, int backpackPageCount = 2)
    {
        id = string.IsNullOrWhiteSpace(warbandId) ? Guid.NewGuid().ToString("N") : warbandId;
        displayName = string.IsNullOrWhiteSpace(name) ? "未命名战队" : name;
        backpack = new InventorySystem(backpackPageCount, false);
    }

    public bool AddCharacter(GameCharacter character, WarbandFormationType formationType = WarbandFormationType.Combat)
    {
        WarbandEntry entry = WarbandEntry.ForCharacter(character);
        return AddEntry(entry, formationType);
    }

    public bool AddUnit(GameUnit unit, int memberCount = 1, int maximumCount = 1)
    {
        // Units are combat formations only; non-combat formations may contain characters.
        WarbandEntry entry = WarbandEntry.ForUnit(unit, memberCount, maximumCount);
        return AddEntry(entry, WarbandFormationType.Combat);
    }

    public bool AddEntry(WarbandEntry entry, WarbandFormationType formationType)
    {
        if (entry == null || entry.IsCharacter == entry.IsUnit)
        {
            return false;
        }

        if (entry.character?.Role == CharacterRole.Craftsman)
        {
            if (formationType != WarbandFormationType.NonCombat ||
                NonCombatFormationCount >= WarbandLimits.Craftsmen) return false;
        }
        else if (formationType != WarbandFormationType.Combat ||
                 CombatFormationCount >= Mathf.Min(maxCombatFormationCount, WarbandLimits.Combat) ||
                 (entry.IsCharacter && HeroCount >= WarbandLimits.Heroes))
        {
            return false;
        }

        if (ContainsMember(entry.character, entry.unit))
        {
            return false;
        }

        GetFormationList(formationType).Add(entry);
        return true;
    }

    public bool RemoveEntry(WarbandEntry entry)
    {
        return combatFormations.Remove(entry) || nonCombatFormations.Remove(entry);
    }

    public bool SetBackpackWeight(float weight)
    {
        if (weight < 0f) return false;
        backpackWeight = weight;
        return true;
    }

    public IReadOnlyList<WarbandEntry> GetCombatLine(UnitPosition position)
    {
        var line = new List<WarbandEntry>();
        foreach (WarbandEntry entry in combatFormations)
        {
            if (entry.Position == position)
            {
                line.Add(entry);
            }
        }

        return line;
    }

    public int GetCombatLineCount(UnitPosition position)
    {
        int count = 0;
        foreach (WarbandEntry entry in combatFormations)
        {
            if (entry.Position == position) count++;
        }

        return count;
    }

    public void Dispose()
    {
        backpack.Dispose();
    }

    private List<WarbandEntry> GetFormationList(WarbandFormationType formationType)
    {
        return formationType == WarbandFormationType.Combat
            ? combatFormations
            : nonCombatFormations;
    }

    private bool ContainsMember(GameCharacter character, GameUnit unit)
    {
        foreach (WarbandEntry entry in combatFormations)
        {
            if ((character != null && entry.character == character) ||
                (unit != null && entry.unit == unit))
            {
                return true;
            }
        }

        foreach (WarbandEntry entry in nonCombatFormations)
        {
            if ((character != null && entry.character == character) ||
                (unit != null && entry.unit == unit))
            {
                return true;
            }
        }

        return false;
    }

    private static int CountMembers(IReadOnlyList<WarbandEntry> formations)
    {
        int count = 0;
        foreach (WarbandEntry entry in formations)
        {
            if (entry != null) count += Mathf.Max(0, entry.quantity);
        }

        return count;
    }

    private static int CalculateCombatPower(IReadOnlyList<WarbandEntry> formations)
    {
        int power = 0;
        foreach (WarbandEntry entry in formations)
        {
            if (entry == null || !entry.IsCombatReady) continue;
            if (entry.IsCharacter) { power += entry.CombatPower; continue; }
            int count = 0;
            foreach (var other in formations)
                if (other?.unit != null && other.IsCombatReady && other.unit.id == entry.unit.id)
                    count += other.quantity;
            power += entry.unit.EstimateFormationPower(entry.quantity, count);
        }

        return power;
    }
}
