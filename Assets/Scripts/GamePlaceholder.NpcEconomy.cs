using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

public sealed partial class GamePlaceholder
{
    private int playerUpkeepRemainder, playerUpkeepHundredths;
    private const int PlayerDivisor = NpcPolicy.UpkeepDivisor * GlobalTechnology.PayrollScale;

    private long PlayerPayroll()
    {
        long total = 0;
        foreach (var team in playerTeams.Teams)
            total += NpcPolicy.Payroll(team.Units.Members, team.Characters.Members);
        long current=total * playerTeams.TechnologyTree.PayrollFactor;
        current=(current*(20-BaseLevel(CityBuildingKind.Manor))+10)/20;
        return current +
            playerUpkeepRemainder * GlobalTechnology.PayrollScale + playerUpkeepHundredths;
    }

    private long PlayerUpkeep() => PlayerPayroll() / PlayerDivisor + (blacksmithWorkshop?.ToolUpkeep ?? 0);

    private long FactionPayroll(Faction owner)
    {
        long total = 0;
        foreach (var army in mapWarbands)
            if (army.faction == owner)
            {
                int level=DistrictMode ? CityBuilding.Level(army.homeLocation,CityBuildingKind.Manor) : 0;
                long pay=NpcPolicy.Payroll(army.Members, army.Characters);
                total+=(pay*(20-level)+10)/20;
            }
        return total+owner.upkeepRemainder;
    }

    private void ChargeMaintenance()
    {
        long bill = PlayerPayroll();
        int due = (int)(bill / PlayerDivisor) + (blacksmithWorkshop?.ToolUpkeep ?? 0);
        playerUpkeepRemainder = (int)(bill % PlayerDivisor) / GlobalTechnology.PayrollScale;
        playerUpkeepHundredths = (int)(bill % GlobalTechnology.PayrollScale);
        if (gold < due) notice = $"今日维护费 {due:N0} 金币，余额不足，已扣除现有金币。";
        ledger.maintenance=Math.Min(due,gold);
        gold = Math.Max(0, gold - due);
        foreach (var owner in FactionRegistry.Factions)
        {
            if (!owner.ActiveCity) continue;
            bill = FactionPayroll(owner);
            owner.upkeepRemainder = (int)(bill % NpcPolicy.UpkeepDivisor);
            owner.treasury = Math.Max(0, owner.treasury - bill / NpcPolicy.UpkeepDivisor);
        }
    }

    // 预计维护费由所有领城的常规收入承担。留出部分日收入用于工程和采购。
    private long RealmIncome(Faction owner)
    {
        long income = 0;
        foreach (var town in world.regionCities)
            if (town.ownerFactionId == owner.id) income += CityEconomy.CalculateDailyIncome(town.prosperity);
        return income;
    }

    private long RecruitmentBudget(Faction owner, WorldLocation city)
    {
        long income = RealmIncome(owner);
        int percent = 58 + NpcPolicy.Aggression(owner.style) / 4 + city.militaryTradition / 10;
        long room = income * percent * NpcPolicy.UpkeepDivisor / 100 - FactionPayroll(owner);
        return Math.Max(0, Math.Min(room, owner.treasury));
    }

    private int FieldCount(WorldLocation city)
    {
        int n = 0;
        foreach (var band in mapWarbands)
            if (band.isFieldArmy && band.homeLocation == city) n++;
        return n;
    }

    private int TransferTroops(MapWarband home, MapWarband army, int count)
    {
        int moved = 0;
        for (int i = home.Members.Count - 1; i >= 0 && moved < count && army.FreeCombatSlots > 0; i--)
        {
            var unit = home.Members[i];
            if (unit.formationCount <= 0 || missionManager?.HasOrder(unit) == true || !army.TryAddUnit(unit)) continue;
            home.RemoveUnitAt(i);
            moved++;
        }
        return moved;
    }

    private MapWarband NewDetachment(MapWarband home, bool patrol, int count)
    {
        if (home?.homeLocation == null || home.FormationCount <= count) return null;
        var city = home.homeLocation;
        int serial = cityPatrolSerials.TryGetValue(city, out int next) ? next : 1;
        var army = new MapWarband(null, home.faction, city.tile, $"{city.name}{(patrol ? "巡逻队" : "野战队")}{serial}")
        {
            isFieldArmy = !patrol, isPatrolSquad = patrol, homeLocation = city, displayPosition = TileCenter(city.tile),
            moveSecondsPerTile = patrol ? 4f : 3f
        };
        if (TransferTroops(home, army, count) == 0) return null;
        cityPatrolSerials[city] = serial + 1;
        return army;
    }

    // 首两队先分驻军，再从已建成的招募建筑出钱补员。不能凭空复制兵牌。
    private void MusterCoreArmies(Faction owner, WorldLocation city, List<RecruitmentBuildingDefinition> built)
    {
        var home = FindCityGarrison(owner, city);
        if (home == null) return;
        var armies = mapWarbands.FindAll(a => a.isFieldArmy && a.homeLocation == city && a.faction == owner);
        while (armies.Count < NpcPolicy.CoreArmies && home.FormationCount >= NpcPolicy.ReserveStacks + 2)
        {
            var army = NewDetachment(home,false,2);
            if (army == null) break;
            armies.Add(army);
            mapWarbands.Add(army);
        }
        if (armies.Count == 0 || built.Count == 0) return;
        // 按编队完整度照顾较弱的队伍。优先补缺，避免花光国库只组建了一支大军。
        float Strength(MapWarband army)
        {
            float n = 0;
            foreach (var u in army.Members) n += (float)u.TotalUnitCount / Math.Max(1,u.maxFormationCount);
            return n;
        }
        if (armies.Count > NpcPolicy.CoreArmies) armies.RemoveRange(NpcPolicy.CoreArmies,armies.Count-NpcPolicy.CoreArmies);
        armies.RemoveAll(a=>a.tile != city.tile || a.patrolStepActive || Strength(a) >= NpcPolicy.CoreStacks);
        armies.Sort((a,b)=>Strength(a).CompareTo(Strength(b)));
        for (int i=0; i<armies.Count; i++)
        {
            var army = armies[i];
            GameUnit pick = null;
            foreach (var troop in army.Members)
                if (troop.TotalUnitCount < troop.maxFormationCount && built.Exists(b=>b.unitId==troop.id) &&
                    missionManager?.HasOrder(troop)!=true) { pick = troop; break; }
            bool create = pick == null;
            if (create)
            {
                if (army.FreeCombatSlots == 0 || army.FormationCount >= NpcPolicy.CoreStacks) continue;
                pick = UnitRegistry.CreateInstance(built[0].unitId);
                if (pick == null) continue;
                pick.formationCount = 0;
            }
            int cost = Math.Max(1,pick.RecruitmentCost);
            long available = RecruitmentBudget(owner,city);
            int count = (int)Math.Min(pick.maxFormationCount - pick.TotalUnitCount, available / (armies.Count-i) / cost);
            if (count < 1 || create && !army.TryAddUnit(pick)) continue;
            pick.formationCount += count;
            pick.Normalize();
            owner.treasury -= count * cost;
        }
    }

    private void DevelopForces(Faction owner, WorldLocation city, int stage,
        List<RecruitmentBuildingDefinition> buildings, Random rng)
    {
        var home = FindCityGarrison(owner, city);
        if (home == null) return;
        int guard = owner.style == NpcStyle.Defensive ? 10 : owner.style == NpcStyle.Commercial ? 9 : 6;
        var forces = mapWarbands.FindAll(a => a.homeLocation == city && a.isFieldArmy);
        foreach (var army in forces)
        {
            if (army.tile != city.tile || army.patrolStepActive) continue;
            TransferTroops(home, army, Math.Min(home.FormationCount - guard, 17 - army.FormationCount));
        }

        if (!DistrictMode && forces.Count >= NpcPolicy.CoreArmies && forces.Count < NpcPolicy.MaxArmies && home.FormationCount >= guard + 5 &&
            (forces.Count == 0 || BuildingDay >= forces.Count * (13 - NpcPolicy.Aggression(owner.style) / 10)))
        {
            var army = NewDetachment(home, false, home.FormationCount - guard);
            if (army != null)
            {
                forces.Add(army);
                mapWarbands.Add(army);
            }
        }
        forces.Insert(0, home);
        int heroLimit = TavernRecruitmentSystem.ProgressLimit(playerTeams, stage);
        foreach (var force in forces)
        {
            if (force.FreeCombatSlots == 0 || force.HeroCount >= WarbandLimits.Heroes ||
                force.HeroCount > 0 && rng.Next(100) >= 25 + city.militaryTradition / 3) continue;
            var hero = TavernRecruitmentSystem.RecruitNpcHero(city.race, heroLimit, rng);
            if (hero == null) continue;
            int price = TavernRecruitmentSystem.HeroCost(hero);
            if (price <= RecruitmentBudget(owner, city) && force.TryAddCharacter(hero)) owner.treasury -= price;
        }

        if ((BuildingDay + city.tile.x) % NpcPolicy.PurchaseInterval != 0) return;
        foreach (var band in mapWarbands)
            if (band.faction == owner && (band.isPatrolSquad && band.homeLocation == city ||
                band.homeLocation?.building?.city == city)) forces.Add(band);
        if (campaign != null) UpgradeForces(owner, forces, buildings, rng);
        if (rng.Next(100) < 35) missionManager?.OfferEquipment(city, lastEconomyDay);
        int normal = CityEconomy.CalculateDailyIncome(city.prosperity) *
            NpcPolicy.Procurement(owner.style) * NpcPolicy.PurchaseInterval / 100;
        // 高阶装备单价可能超过一轮常规限额，允许用结余补装。
        long surplus = owner.treasury - RealmIncome(owner) * NpcPolicy.UpgradeReserveDays;
        int budget = (int)Math.Min(owner.treasury, Math.Max(normal,
            Math.Min(surplus, (long)EconomyRules.RewardValue(stage) * forces.Count * 2)));
        int first = rng.Next(forces.Count);
        for (int i = 0; i < forces.Count && budget > 0; i++)
        {
            var force = forces[(first + i) % forces.Count];
            int allowance = budget / (forces.Count - i);
            int spent = BuyEquipment(force, allowance, city.craftsmanship, rng);
            budget -= spent;
            owner.treasury -= spent;
        }
    }

    // 每个城市每轮至多一次额外投资。以全势力为单位核算，避免多城重复花费同一笔预算。
    private void UpgradeForces(Faction owner, List<MapWarband> forces,
        List<RecruitmentBuildingDefinition> buildings, Random rng)
    {
        long payroll = FactionPayroll(owner);
        long income = RealmIncome(owner);
        if (owner.treasury <= income * NpcPolicy.UpgradeReserveDays) return;

        // 已配装的低阶编队也可退役。按实际新兵人数支付全价，旧装备不继承、不折现。
        long available = owner.treasury - income * NpcPolicy.UpgradeReserveDays;
        MapWarband target = null;
        int index = -1, bestRank = 0, cost = 0;
        GameUnit next = null;
        GameUnit refine = null;
        int refinePrice = 0;
        var templates = new List<GameUnit>();
        foreach (var b in buildings)
        {
            if (b.rank <= 1) continue;
            foreach (var unit in UnitRegistry.Units)
                if (unit.id == b.unitId)
                {
                    templates.Add(unit);
                    break;
                }
        }

        // 同阶候选随机排序，避免始终选择注册表中的第一种兵。
        for (int i = templates.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (templates[i], templates[j]) = (templates[j], templates[i]);
        }

        foreach (var force in forces)
        {
            if (force.patrolStepActive || patrolGatherers.ContainsValue(force)) continue;
            for (int i = 0; i < force.Members.Count; i++)
            {
                var old = force.Members[i];
                if (!old.IsAlive || old.IsInjured || old.injuredCount > 0 || old.formationCount <= 0 ||
                    missionManager?.HasOrder(old) == true || ReservedForCity(old)) continue;
                int price = AdventureSite.RefinementPrice(old);
                if (price > 0 && price <= available &&
                    (refine == null || old.TotalArmamentPercent < refine.TotalArmamentPercent))
                {
                    refine = old;
                    refinePrice = price;
                }
                foreach (var unit in templates)
                {
                    if (unit.rank <= old.rank || unit.rank < bestRank) continue;
                    // 优先满编。高阶每队人数少，允许先组建至少半编，后续使用正常补员。
                    long remaining = payroll - (long)old.RecruitmentCost * old.TotalUnitCount;
                    long limit = income * NpcPolicy.UpkeepDivisor * NpcPolicy.UpgradeUpkeepPercent / 100;
                    long budget = Math.Min(available, limit - remaining);
                    if (budget <= 0) continue;
                    int count = (int)Math.Min(unit.maxFormationCount, budget / unit.RecruitmentCost);
                    if (count * 2 < unit.maxFormationCount) continue;
                    if (unit.rank == bestRank)
                    {
                        var prior = target.Members[index];
                        int fill = count * next.maxFormationCount;
                        int bestFill = cost / next.RecruitmentCost * unit.maxFormationCount;
                        if (fill < bestFill || fill == bestFill && (prior.rank < old.rank ||
                            prior.rank == old.rank && prior.TotalArmamentPercent <= old.TotalArmamentPercent)) continue;
                    }
                    target = force;
                    index = i;
                    bestRank = unit.rank;
                    next = unit;
                    cost = count * unit.RecruitmentCost;
                }
            }
        }
        if (target != null && (refine == null || rng.Next(100) < 50 + NpcPolicy.Aggression(owner.style) / 2))
        {
            var old = target.Members[index];
            var replacement = next.Copy();
            replacement.formationCount = cost / next.RecruitmentCost;
            target.ReplaceUnitAt(index, replacement);
            missionManager?.LostTarget(old, null);
            owner.treasury -= cost;
        }
        else if (refine != null)
        {
            AdventureSite.ApplyRefinement(refine);
            owner.treasury -= refinePrice;
        }
    }

    private int BuyEquipment(MapWarband force, int budget, int craft, Random rng)
    {
        int remaining = budget;
        void Supply(GameUnit unit, GameCharacter hero)
        {
            int count = unit?.formationCount ?? 1;
            var slots = unit != null ? unit.equipmentSlots : hero.equipmentSlots;
            if (slots == null) return;
            for (int i = 0; i < slots.Count && remaining > 0; i++)
            {
                var slot = slots[i];
                if (slot == null || slot.Remaining(count) == 0 || missionManager?.Reserved(unit, hero, i) == true) continue;
                var recipe = MissionManager.FindEquipment(slot.type, slot.rank, slot.allowedNames);
                if (recipe == null) continue;
                var item = recipe.CreateInstance();
                int quality = Mathf.Max((int)slot.fullArmamentQuality, (int)slot.minimumQuality);
                item.SetQuality((EquipmentQuality)(quality + (rng.Next(200) < craft ? 1 : 0)));
                if (!slot.Accepts(item) || remaining < item.SalePrice) continue;
                int amount = Math.Min(slot.Remaining(count), remaining / item.SalePrice);
                int issued = unit == null ? (slot.SetEquipmentStack(item, 1, 1) ? 1 : 0) :
                    slot.AddEquipmentStack(item, amount, count);
                remaining -= issued * item.SalePrice;
            }
        }
        bool heroesFirst = rng.Next(3) == 0;
        if (heroesFirst)
            foreach (var hero in force.Characters) Supply(null, hero);
        foreach (var unit in force.Members) Supply(unit, null);
        if (!heroesFirst)
            foreach (var hero in force.Characters) Supply(null, hero);
        return budget - remaining;
    }
}
