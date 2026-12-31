// 放入独立 Unity 测试工程的 Assets，使用 -executeMethod QuickEquipChecks.Run。
using System;
using System.Linq;
using UnityEngine;

public static class QuickEquipChecks
{
    public static void Run()
    {
        void Check(bool ok, string reason)
        {
            if (!ok) throw new Exception("QuickEquip: " + reason);
        }

        var teams = PlayerTeamSystem.CreateTeamTest(default, default);
        var team = teams.FirstTeam;
        var hero = team.Characters.Members.First(c => c.Role == CharacterRole.Hero);
        var member = new TeamMember(hero);
        var bag = team.Bag;
        var warehouse = new InventorySystem(1, false);
        warehouse.SetWarehouse();
        warehouse.EnableBlacksmithCounter();
        var counter = warehouse.Counter;

        InventoryItem Add(UnitEquipmentSlot slot, int rank, EquipmentQuality quality)
        {
            var definition = EquipmentRegistry.Definitions.First(d => d.type == slot.type &&
                d.rank == slot.rank && (slot.allowedNames.Count == 0 || slot.allowedNames.Contains(d.category)));
            var gear = definition.CreateInstance();
            gear.rank = rank;
            gear.quality = quality;
            var item = gear.ToInventoryItem();
            Check(slot.Accepts(gear) && bag.AddItem(item), "测试装备入包");
            return item;
        }

        var weapon = hero.equipmentSlots[0];
        var low = Add(weapon, 1, EquipmentQuality.Fine);
        var high = Add(weapon, 2, EquipmentQuality.Excellent);
        var reserve = Add(weapon, 3, EquipmentQuality.Holy);
        var helmet = Add(hero.equipmentSlots[1], 1, EquipmentQuality.Qualified);
        int Equip(int? index, int min = 0, int max = 200, bool descending = true) =>
            teams.QuickEquip(team, member, index, min, max, descending);
        Check(Equip(null) == 0, "尚未设立基地");
        teams.SetBaseCity(new WorldLocation { type = WorldLocationType.City }, default);
        teams.Base.Bag = warehouse;
        team.isMoving = true;
        Check(Equip(null) == 0, "行军中");
        team.isMoving = false;
        Check(teams.QuickEquip(teams.Base, member, null, 0, 200, true) == 0, "队伍归属");
        int floor = (int)weapon.Contribution(low.equipment);
        int ceiling = (int)weapon.Contribution(high.equipment);
        Check(floor < ceiling && ceiling < weapon.Contribution(reserve.equipment), "武装度样本区分");
        Check(Equip(0, 0, floor - 1) == 0 && Equip(0, floor + 1, ceiling - 1) == 0, "范围外不装备");
        Check(Equip(0, floor, 200, false) == 1 && weapon.equippedItem == low.equipment && bag.ContainsItem(helmet), "单栏低品质优先");
        Check(Equip(null, 0, ceiling) == 2 && weapon.equippedItem == high.equipment &&
            hero.equipmentSlots[1].equippedItem == helmet.equipment && bag.GetItems().Any(e => e.equipment == low.equipment),
            "全栏、武装度上限和旧装备归还");
        high.equipment.isBroken = true;
        Check(Equip(null) == 0, "保护损坏装备");
        high.equipment.isBroken = false;

        Check(bag.TransferTo(warehouse, reserve), "入库");
        Check(warehouse.SetEquipmentLocked(reserve, true), "仓库装备上锁");
        Check(warehouse.TransferTo(bag, reserve) && Equip(null) == 0, "存取后仍上锁");
        var site = new AdventureSite(SiteKind.Caravan, 1, 42);
        site.wanted.Add(reserve.equipment.category);
        int gold = 0;
        Check(site.Quote(reserve) == 0 && !site.Sell(reserve, 1, bag, ref gold, out _) && gold == 0, "野外商人");
        var saved = PlayerTeamSystem.Snapshot.Deserialize(teams.Capture(team.Number, 0).Serialize());
        Check(saved.rosters[1].supplies.Single(e => e.equipment.isLocked).equipment.instanceId ==
            reserve.equipment.instanceId, "存档保留锁定");
        Check(bag.SetEquipmentLocked(reserve, false) && site.Quote(reserve) > 0 && Equip(0) == 1, "解锁后可用");

        bag.DepositAll(warehouse);
        var unit = team.Units.Members[0];
        // 高阶低品质和低阶高品质贡献相同，验证两种顺序均按品质优先。
        var soldiers = new TeamMember(unit);
        unit.formationCount = 1;
        var slot0 = unit.equipmentSlots[0];
        var lowerQuality = Add(slot0, slot0.rank+1, EquipmentQuality.Fine);
        var higherQuality = Add(slot0, slot0.rank, EquipmentQuality.Excellent);
        int exact = (int)slot0.Contribution(higherQuality.equipment);
        Check(teams.QuickEquip(team, soldiers, 0, exact, exact, true) == 1 &&
            bag.ContainsItem(lowerQuality) && !bag.ContainsItem(higherQuality), "相同武装度时高品质优先");
        unit.formationCount = 2;
        var second = Add(slot0, slot0.rank, EquipmentQuality.Excellent);
        Check(teams.QuickEquip(team, soldiers, 0, exact, exact, false) == 1 &&
            !bag.ContainsItem(lowerQuality) && bag.ContainsItem(second), "相同武装度时低品质优先");
        Check(bag.SetEquipmentLocked(second, true), "保护额外样本");
        team.Units.Remove(unit);
        unit = UnitRegistry.CreateInstance(unit.id);
        team.Units.AddUnit(unit);
        soldiers = new TeamMember(unit);
        unit.formationCount = 2;
        foreach (var slot in unit.equipmentSlots.Take(2))
        {
            Add(slot, slot.rank, EquipmentQuality.Fine);
            Add(slot, slot.rank, EquipmentQuality.Epic);
            bag.SetEquipmentLocked(Add(slot, slot.rank, EquipmentQuality.Holy), true);
        }
        Check(bag.TransferTo(warehouse, second), "额外样本入库");
        int total = bag.Used + warehouse.Used;
        Check(teams.QuickEquip(team, soldiers, 0, 0, 200, true) == 2 &&
            unit.equipmentSlots[1].equippedQuantity == 0, "单栏批量配发");
        Check(teams.QuickEquip(team, soldiers, null, 0, 200, true) == 2 &&
            bag.GetItems().Count(i => i.equipment.isLocked) == 2 &&
            bag.Used + warehouse.Used == total - 4, "全栏补缺");
        Check(teams.QuickEquip(team, soldiers, null, 0, 200, true) == 0, "不能重复配发");
        // 满载时直接从基地更换，旧装备回到仓库；离开后不能继续使用仓库物品。
        var starter = Add(weapon, 1, EquipmentQuality.Fine);
        Check(bag.TransferTo(warehouse, starter), "预存替换装备");
        while (bag.HasFreeSlot) bag.Receive(EquipmentRegistry.Find("iron_sword_001").CreateInstance().ToInventoryItem());
        team.currentTile = Vector2Int.right;
        Check(!teams.EquipFromStock(team, member, 0, new[] { starter }) && warehouse.ContainsItem(starter), "野外隔离");
        team.currentTile = Vector2Int.zero;
        Check(teams.EquipFromStock(team, member, 0, new[] { starter }) && !warehouse.ContainsItem(starter)
            && weapon.equippedItem == starter.equipment && bag.Used == bag.Capacity &&
            warehouse.GetItems().Any(i => i.equipment == reserve.equipment), "满包仓库换装");
        Check(Equip(0) == 1 && weapon.equippedItem == reserve.equipment, "直接从仓库一键装备");
        bag.DepositAll(warehouse);
        unit.formationCount = 4;
        var fromBag = Add(unit.equipmentSlots[0], 1, EquipmentQuality.Fine);
        var fromStore = Add(unit.equipmentSlots[0], 1, EquipmentQuality.Epic);
        Check(bag.TransferTo(warehouse, fromStore), "跨容器准备");
        Check(!teams.EquipFromStock(team, soldiers, 0, new[] { fromStore, fromStore })
            && warehouse.ContainsItem(fromStore), "不能重复扣除一件装备");
        Check(teams.EquipFromStock(team, soldiers, 0, new[] { fromBag, fromStore }) &&
            !bag.ContainsItem(fromBag) && !warehouse.ContainsItem(fromStore) &&
            unit.equipmentSlots[0].equippedQuantity == 4, "混合配发");
        var legacy = InventorySystem.FieldBag();
        var entry = ItemRegistry.CreateInstance("iron_ore_001").ToInventoryItem(1);
        legacy.Receive(entry);
        entry.quantity = 251;
        entry.item.maxStack = 0;
        legacy.UpgradeStorage();
        Check(legacy.Used == 1 && legacy.GetQuantity(entry.item.definitionId) == legacy.StackLimit &&
            legacy.Pending.Single().quantity == 251 - legacy.StackLimit, "旧档材料单格溢出");
        legacy.StorageLevel = t => t == Technology.MaterialStacks ? 4 : 0;
        legacy.UpgradeStorage();
        Check(legacy.Used == 1 && legacy.GetQuantity(entry.item.definitionId) == 251 &&
            legacy.Pending.Count == 0, "升级后补领旧档材料");
        legacy.Dispose();
        Debug.Log("QUICK EQUIP PASS");
    }
}
