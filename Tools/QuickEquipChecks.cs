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
        var high = Add(weapon, 2, EquipmentQuality.Epic);
        var reserve = Add(weapon, 3, EquipmentQuality.Holy);
        var helmet = Add(hero.equipmentSlots[1], 1, EquipmentQuality.Qualified);
        int Equip(int? index, int cap = 7, bool descending = true) =>
            teams.QuickEquip(team, member, index, cap, descending);
        Check(Equip(null) == 0, "尚未设立基地");
        teams.SetBaseCity(new WorldLocation { type = WorldLocationType.City }, default);
        teams.Base.Bag = warehouse;
        team.isMoving = true;
        Check(Equip(null) == 0, "行军中");
        team.isMoving = false;
        Check(teams.QuickEquip(teams.Base, member, null, 7, true) == 0, "队伍归属");
        Check(Equip(0, 7, false) == 1 && weapon.equippedItem == low.equipment && bag.ContainsItem(helmet), "单栏低阶优先");
        Check(Equip(null, 2) == 2 && weapon.equippedItem == high.equipment &&
            hero.equipmentSlots[1].equippedItem == helmet.equipment && bag.GetItems().Any(e => e.equipment == low.equipment),
            "全栏、位阶限制和旧装备归还");
        high.equipment.isBroken = true;
        Check(Equip(null) == 0, "保护损坏装备");
        high.equipment.isBroken = false;

        Check(bag.TransferTo(warehouse, reserve), "入库");
        counter.SetListed(reserve, true);
        counter.Tick(1000);
        var request = counter[0];
        Check(request != null && warehouse.SetEquipmentLocked(reserve, true), "待售装备上锁");
        counter.Toggle(reserve);
        Check(!counter.IsListed(reserve) && counter.WaitingCount == 0 && !counter.TrySell(request, out _), "撤销柜台订单");
        Check(warehouse.TransferTo(bag, reserve) && Equip(null) == 0, "存取后仍上锁");
        var site = new AdventureSite(SiteKind.Wanderer, 1, 42);
        int gold = 0;
        Check(site.Quote(reserve) == 0 && !site.Sell(reserve, 1, bag, ref gold, out _) && gold == 0, "野外商人");
        var saved = PlayerTeamSystem.Snapshot.Deserialize(teams.Capture(team.Number, 0).Serialize());
        Check(saved.rosters[1].supplies.Single(e => e.equipment.isLocked).equipment.instanceId ==
            reserve.equipment.instanceId, "存档保留锁定");
        Check(bag.SetEquipmentLocked(reserve, false) && site.Quote(reserve) > 0 && Equip(0) == 1, "解锁后可用");

        bag.DepositAll(warehouse);
        var unit = team.Units.Members[0];
        unit.formationCount = 2;
        foreach (var slot in unit.equipmentSlots.Take(2))
        {
            Add(slot, slot.rank, EquipmentQuality.Fine);
            Add(slot, slot.rank, EquipmentQuality.Epic);
            bag.SetEquipmentLocked(Add(slot, slot.rank, EquipmentQuality.Holy), true);
        }
        var soldiers = new TeamMember(unit);
        int total = bag.Used + warehouse.Used;
        Check(teams.QuickEquip(team, soldiers, 0, 7, true) == 2 &&
            unit.equipmentSlots[1].equippedQuantity == 0, "单栏批量配发");
        Check(teams.QuickEquip(team, soldiers, null, 7, true) == 2 &&
            bag.GetItems().Count(i => i.equipment.isLocked) == 2 &&
            bag.Used + warehouse.Used == total - 4, "全栏补缺");
        Check(teams.QuickEquip(team, soldiers, null, 7, true) == 0, "不能重复配发");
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
        Check(legacy.Used == 1 && legacy.GetQuantity(entry.item.definitionId) == 100 &&
            legacy.Pending.Single().quantity == 151, "旧档材料单格溢出");
        legacy.StorageLevel = t => t == Technology.MaterialStacks ? 4 : 0;
        legacy.UpgradeStorage();
        Check(legacy.Used == 1 && legacy.GetQuantity(entry.item.definitionId) == 251 &&
            legacy.Pending.Count == 0, "升级后补领旧档材料");
        legacy.Dispose();
        Debug.Log("QUICK EQUIP PASS");
    }
}
