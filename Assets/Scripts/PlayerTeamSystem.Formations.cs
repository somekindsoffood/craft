using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class UnitEquipmentSlot
{
    // 把同一栏的已配发装备按人数比例拆出。各组累计取整，属性和损耗在原组扣除实际转走的量。
    internal void TransferIssued(UnitEquipmentSlot target, int before, int moved, int destinationCount)
    {
        if (before <= 0 || moved <= 0) return;
        NormalizeFormation(before);
        target.NormalizeFormation(destinationCount);
        EnsureRefiningGroups();
        target.EnsureRefiningGroups();
        int seen = 0, sent = 0;
        foreach (var group in refining)
        {
            int quantity = (int)group.quantity;
            seen += quantity;
            int count = Mathf.RoundToInt((float)seen * moved / before) - sent;
            if (count <= 0) continue;
            sent += count;
            var part = group.Copy();
            part.Resize(count);
            part.wear = group.wear * count / quantity;
            group.wear -= part.wear;
            group.original.Add(part.original, -1);
            group.runes.Add(part.runes, -1);
            group.quantity -= count;

            var match = target.refining.Find(g => g.initial == part.initial && g.bonus == part.bonus && g.rate == part.rate);
            if (match == null) target.refining.Add(part);
            else
            {
                match.quantity += count;
                match.wear += part.wear;
                match.original.Add(part.original);
                match.runes.Add(part.runes);
            }
        }
        Recount(before - moved);
        target.Recount(destinationCount + moved);
    }
}

public sealed partial class PlayerTeamSystem
{
    private static bool SameTroops(GameUnit a, GameUnit b) =>
        a != null && b != null && !a.OnLoan && !b.OnLoan && a != b && a.id == b.id && a.rank == b.rank &&
        a.equipmentSlots.Count == b.equipmentSlots.Count;

    private static int Vacancies(GameUnit unit) => Math.Max(0,unit.maxFormationCount - unit.TotalUnitCount);

    internal static int RecruitRoom(PlayerTeam team, GameUnit recruit)
    {
        int room = 0;
        foreach (var existing in team.Units.Members)
            if (SameTroops(existing,recruit)) room += Vacancies(existing);
        return room;
    }

    private static void MoveSoldiers(GameUnit from, GameUnit to, int count)
    {
        int ready = Math.Min(count,from.formationCount);
        for (int i=0; i<from.equipmentSlots.Count; i++)
            from.equipmentSlots[i].TransferIssued(to.equipmentSlots[i],from.formationCount,ready,to.formationCount);
        from.formationCount -= ready;
        to.formationCount += ready;
        from.injuredCount -= count - ready;
        to.injuredCount += count - ready;
        if (ready > 0 && to.formationCount == ready)
        {
            to.health = from.health;
            to.isInjured = from.isInjured;
        }
        from.Normalize();
        to.Normalize();
    }

    // 仅招募使用此入口。读取存档、移动已编好的兵牌不自动合并。
    internal Func<GameUnit,bool> OnAssignment;
    internal static int Reinforce(PlayerTeam team, GameUnit recruit, Func<GameUnit,bool> assigned=null)
    {
        int initial = recruit.TotalUnitCount;
        foreach (var existing in team.Units.Members)
        {
            if (assigned?.Invoke(existing)==true || !SameTroops(existing,recruit)) continue;
            int n = Math.Min(recruit.TotalUnitCount,Vacancies(existing));
            if (n > 0) MoveSoldiers(recruit,existing,n);
            if (recruit.TotalUnitCount == 0) return initial;
        }
        if ((team.IsBase || team.CombatCount < team.CombatCapacity) && team.Units.AddUnit(recruit))
            return initial;
        return initial - recruit.TotalUnitCount;
    }

    public bool SplitFormation(PlayerTeam owner, GameUnit unit, int count, out GameUnit split, out string message)
    {
        split = null;
        if (!AtBase(owner) || unit == null || !owner.Units.Members.Contains(unit))
        { message = "请回到基地后再拆分编队。"; return false; }
        if (OnAssignment?.Invoke(unit)==true) { message="派遣中，不能拆分。";return false; }
        if (unit.OnLoan) { message = "租借兵牌需整队归还，不能拆分。"; return false; }
        if (count < 1 || count >= unit.formationCount)
        { message = "两张兵牌至少各保留一名可战斗士兵。"; return false; }
        if (!owner.IsBase && owner.CombatCount >= owner.CombatCapacity)
        { message = "拆分需要一个空闲战斗名额。"; return false; }
        split = unit.Copy();
        split.PlayerFormationKey = null;
        split.formationCount = split.injuredCount = 0;
        split.Normalize();
        MoveSoldiers(unit,split,count);
        owner.Units.AddUnit(split);
        message = $"已拆出 {unit.displayName} ×{count}，装备随编队分配。";
        return true;
    }

    public bool MergeFormations(PlayerTeam owner, GameUnit first, IReadOnlyList<TeamMember> selected, out string message)
    {
        if (!AtBase(owner) || first == null || !owner.Units.Members.Contains(first))
        { message = "请回到基地后再合并编队。"; return false; }
        if (OnAssignment?.Invoke(first)==true) { message="派遣中，不能合并。";return false; }
        if (first.OnLoan) { message = "租借兵牌不能合并。"; return false; }
        var cards = new List<GameUnit> { first };
        if (selected.Count <= 1)
        {
            foreach (var unit in owner.Units.Members)
                if (SameTroops(first,unit) && Vacancies(unit)>0 && OnAssignment?.Invoke(unit)!=true) cards.Add(unit);
        }
        else foreach (var pick in selected)
        {
            if (pick.Unit == first) continue;
            if (!SameTroops(first,pick.Unit) || !owner.Units.Members.Contains(pick.Unit) || OnAssignment?.Invoke(pick.Unit)==true || cards.Contains(pick.Unit))
            { message = "请只选择同兵种的普通编队。"; return false; }
            cards.Add(pick.Unit);
        }
        cards.RemoveAll(u => u != first && Vacancies(u)==0);
        int moved = 0;
        for (int i=0, j=cards.Count-1; i<j;)
        {
            var target = cards[i];
            var source = cards[j];
            if (Vacancies(target)==0) { i++; continue; }
            int n = Math.Min(Vacancies(target),source.TotalUnitCount);
            MoveSoldiers(source,target,n);
            moved += n;
            if (source.TotalUnitCount == 0) { owner.Units.Remove(source); j--; }
        }
        message = moved > 0 ? $"已合并{first.displayName}，调配 {moved} 人。" : "没有可合并的同兵种缺员编队。";
        return moved > 0;
    }
}
