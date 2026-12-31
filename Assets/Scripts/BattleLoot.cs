using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

// 玩家每场只折算一次基础材料。NPC 交易区沿用原始战利品数量。
public static class BattleLoot
{
    public enum ContractBonus { None, Camp, Hunt }

    // docs/units.txt 三族同阶优质满编战力均值，用于折算不同人数的编队。
    private static readonly int[] fullPower = { 0, 1461, 1732, 2132, 3015, 3754, 4664, 5080 };
    private static readonly Dictionary<(int, EquipmentType, string), List<EquipmentDefinition>> recipes = new();

    private static EquipmentDefinition Recipe(int tier, UnitEquipmentSlot slot, Random rng)
    {
        var names = slot.allowedNames;
        var key = (tier, slot.type, slot.CategoryLabel);
        if (!recipes.TryGetValue(key, out var pool))
        {
            pool = new List<EquipmentDefinition>();
            foreach (var def in EquipmentRegistry.Definitions)
                if (def.rank == tier && def.type == slot.type && def.materialRequirements.Count > 0 &&
                    (names == null || names.Count == 0 || names.Contains(def.category))) pool.Add(def);
            recipes.Add(key, pool);
        }
        return pool.Count > 0 ? pool[rng.Next(pool.Count)] : null;
    }

    private static InventoryItem Basic(int tier, int count, Random rng)
    {
        ItemDefinition selected = null;
        int seen = 0;
        foreach (var def in ItemRegistry.Definitions)
            if (def.rank == ItemRegistry.MaterialTier(tier) && CitySupply.Basic(def.type) && rng.Next(++seen) == 0) selected = def;
        var item = selected.CreateInstance();
        item.SetQuality(ItemQuality.Normal);
        return item.ToInventoryItem(count);
    }

    private static ItemQuality MaterialQuality(float armament, Random rng)
    {
        // 武装度 0 / 100 / 200 时的两道累计分界，档间线性插值。
        float a = Mathf.Clamp(armament, 0, 200) / 100f;
        float roll = rng.Next(10000) / 100f;
        if (roll < 95 - 22 * a) return ItemQuality.Normal;
        return roll < 100 - Mathf.Max(0, a - 1) ? ItemQuality.Fine : ItemQuality.Perfect;
    }

    private static InventoryItem Gear(EquipmentDefinition recipe, Random rng)
    {
        var item = recipe.CreateInstance();
        int roll = rng.Next(100);
        item.SetQuality(roll < 25 ? EquipmentQuality.Poor : roll < 80 ? EquipmentQuality.Qualified :
            roll < 98 ? EquipmentQuality.Fine : EquipmentQuality.Excellent);
        return item.ToInventoryItem();
    }

    // 每阶第 1、10 级的掉落率，以及掉落后 1–5 阶圣遗物的权重。原六阶权重归入五阶。
    private static readonly int[,] heroRelics =
    {
        { 50, 90, 10,  0,  0,   0 }, { 62, 55, 40,  5,  0,   0 },
        { 63, 45, 45, 10,  0,   0 }, { 74,  5, 40, 45, 10,   0 },
        { 75,  0, 35, 50, 15,   0 }, { 86,  0,  0, 15, 55,  30 },
        { 87,  0,  0,  5, 40,  55 }, {100,  0,  0,  0,  0, 100 }
    };

    public static int HeroRelicTier(int rank, int level, Random rng)
    {
        int row = (Math.Clamp(rank, 1, 4) - 1) * 2;
        int progress = Math.Clamp(level, 1, 10) - 1;
        int Weight(int column) => heroRelics[row, column] * (9 - progress) +
            heroRelics[row + 1, column] * progress;
        if (rng.Next(900) >= Weight(0)) return 0;
        int roll = rng.Next(900);
        for (int tier = 1; tier <= CraftRelic.MaxTier; tier++)
            if ((roll -= Weight(tier)) < 0) return tier;
        return 0;
    }

    private static InventoryItem Relic(int tier, UnitRace race, Random rng)
    {
        int variant = race switch { UnitRace.Human => 0, UnitRace.Elf => 1, UnitRace.Dwarf => 2,
            _ => rng.Next(CraftRelic.VariantsPerTier) };
        return ItemRegistry.CreateInstance(CraftRelic.Get(tier, variant).id).ToInventoryItem();
    }

    private const int UnitRelicLimit = 3;
    // 击败一整队至少掉一件的概率。折算成每名士兵独立判定，分队不会额外获得机会。
    private static readonly double[] formationChance = { 0, .02, .04, .08, .16, .28, .42, .60 };

    private static void SoldierRelics(GameUnit unit, int lost, List<(int tier, UnitRace race)> kept,
        ref int successes, Random rng)
    {
        int rank = Mathf.Clamp(unit.rank, 1, 7);
        double chance = 1 - Math.Pow(1 - formationChance[rank], 1d / Math.Max(1, unit.maxFormationCount));
        for (int i = 0; i < lost; i++)
        {
            if (rng.NextDouble() >= chance) continue;
            successes++;
            // 超额时等概率保留三件，不让排在前面的低阶编队先占满名额。
            int index = successes <= UnitRelicLimit ? successes - 1 : rng.Next(successes);
            if (index >= UnitRelicLimit) continue;
            int roll = rng.Next(100);
            int tier = Math.Clamp(rank - (roll < 50 ? 2 : roll < 90 ? 1 : 0), 1, CraftRelic.MaxTier);
            if (index == kept.Count) kept.Add((tier, unit.race));
            else kept[index] = (tier, unit.race);
        }
    }

    private static int RoundCount(double value, Random rng)
    {
        int whole = (int)value;
        return whole + (rng.NextDouble() < value - whole ? 1 : 0);
    }

    // 每场只用实际击败的最高位阶判定一次。单枚符文不受常规战利品数量加成。
    internal static GameItem RollPlayerRune(int rank, Random rng)
    {
        if (rank<1 || rng.Next(100)>=6+2*rank) return null;
        int magic=ChestRewards.RollRuneMagic(rank,rng);
        RuneDefinition choice=null;
        int n=0;
        foreach(var rune in RuneRegistry.Definitions)
            if(rune.magic==magic && rng.Next(++n)==0) choice=rune;
        return choice?.CreateInstance();
    }

    private static List<InventoryItem> Roll(BattleSystem battle, BattleTeam defeated, bool city, Random rng)
    {
        var drops = new List<InventoryItem>();
        var materials = new Dictionary<string, (double amount, double armament)>();
        var extras = new double[8];
        var relics = new List<(int tier, UnitRace race)>();
        int successes = 0, highestDefeated = 0;
        foreach (var actor in battle.Actors)
        {
            if (actor.team != defeated || actor.StartingHealth <= 0) continue;
            int lost = actor.stackCount - actor.RemainingStackCount;
            if (lost <= 0) continue;
            var unit = actor.SourceFormation.unit;
            var hero = actor.SourceFormation.character;
            int tier = Mathf.Clamp(unit?.rank ?? 2 * hero.rank - 1, 1, 7);
            highestDefeated = Math.Max(highestDefeated, tier);
            if (unit != null) SoldierRelics(unit, lost, relics, ref successes, rng);
            else
            {
                int relic = HeroRelicTier(hero.rank, hero.level, rng);
                if (relic != 0) drops.Add(Relic(relic, hero.race, rng));
            }

            // 将入场战力换算为满编战力，避免先按战损再重复按残编人数折减。
            float relative = actor.StartingPower * (float)(unit?.maxFormationCount ?? 1) /
                (actor.stackCount * fullPower[tier]);
            double factor = Math.Clamp(.6 + .4 * relative, .6, 1.25);
            double sets = lost * (city ? 1d : factor) / 5;
            var slots = unit?.equipmentSlots ?? hero.equipmentSlots;
            foreach (var slot in slots)
            {
                var recipe = Recipe(tier, slot, rng);
                if (recipe == null) continue;
                foreach (var part in recipe.materialRequirements)
                {
                    materials.TryGetValue(part.id, out var old);
                    double amount = sets * part.amount;
                    materials[part.id] = (old.amount + amount, old.armament + amount * actor.StartingArmament);
                }
                int gearCount = RoundCount(lost * factor / 60, rng);
                for (int i = 0; i < gearCount; i++) drops.Add(Gear(recipe, rng));
                extras[tier] += lost * factor;
            }
        }
        foreach (var relic in relics) drops.Add(Relic(relic.tier, relic.race, rng));

        // 先合并相同材料，再对小数随机取整。混编按各来源的材料数量加权计算武装度。
        int received = 0, remaining = materials.Count;
        foreach (var pair in materials)
        {
            var (amount, armament) = pair.Value;
            int count = RoundCount(amount, rng);
            if (--remaining == 0 && received == 0) count = Math.Max(1, count);
            if (count == 0) continue;
            var item = ItemRegistry.CreateInstance(pair.Key);
            item.SetQuality(MaterialQuality((float)(armament / amount), rng));
            drops.Add(item.ToInventoryItem(count));
            received += count;
        }
        if (received == 0) drops.Add(Basic(1, 1, rng));

        for (int tier = 1; tier <= 7; tier++)
        {
            if (extras[tier] == 0) continue;
            int supplies = RoundCount(extras[tier] / (city ? 35 : 25), rng);
            int decorations = RoundCount(extras[tier] / 70, rng);
            // 玩家获得多份时分散品种，NPC 仍按原来的数量单栈供货。
            if (supplies > 0)
            {
                int rolls=city ? 1 : Math.Min(3,supplies);
                for (int j=0;j<rolls;j++)
                    drops.Add(CitySupply.Pick(ItemType.ProcessingSupply, (tier+1)/2, rng)
                        .ToInventoryItem(supplies/rolls+(j<supplies%rolls?1:0)));
            }
            if (decorations > 0) drops.Add(CitySupply.Pick(ItemType.Decoration, tier, rng)
                .ToInventoryItem(decorations));
        }
        if (!city && RollPlayerRune(highestDefeated,rng) is GameItem rune) drops.Add(rune.ToInventoryItem());
        return drops;
    }

    public static int PlayerMaterialCount(int raw) => raw <= 0 ? 0 :
        Math.Min(raw, (int)Math.Floor(1.25 * Math.Sqrt(raw) + 0.5));

    // 同一随机偏移量作用于所有累积边界。各栈保持原权重，数量之和恰好为本场目标。
    internal static void ScalePlayerMaterials(List<InventoryItem> drops, Random rng)
    {
        int raw = 0;
        foreach (var drop in drops)
            if (drop.item != null && CitySupply.Basic(drop.item.type)) raw += drop.quantity;
        int target = PlayerMaterialCount(raw);
        if (target == raw) return;
        long cursor = rng.Next(raw);
        int assigned = 0;
        foreach (var drop in drops)
        {
            if (drop.item == null || !CitySupply.Basic(drop.item.type)) continue;
            cursor += (long)drop.quantity * target;
            int end = (int)(cursor / raw);
            drop.quantity = end - assigned;
            assigned = end;
        }
        drops.RemoveAll(drop => drop.quantity == 0);
    }

    // 在基础材料折算后增加数量。只遍历原始掉落，额外装备使用全新的实例 ID。
    internal static int AddSpoils(List<InventoryItem> drops, PlayerTeam team, Random rng, ContractBonus contractBonus=ContractBonus.None)
    {
        int percent = ArtisanGrowth.LootPercent(team);
        if (percent == 0 && contractBonus==ContractBonus.None) return 0;
        int added = 0;
        for (int i = drops.Count - 1; i >= 0; i--)
        {
            var drop = drops[i];
            int rate=percent + (contractBonus switch
            {
                ContractBonus.Camp => 15,
                ContractBonus.Hunt when drop.item!=null && CitySupply.Basic(drop.item.type) => 20,
                _ => 0
            });
            if (drop.equipment != null)
            {
                if (rate==0 || rng.Next(100) >= rate) continue;
                drops.Add(drop.equipment.Duplicate().ToInventoryItem());
                added++;
                continue;
            }
            var item = drop.item;
            if (item == null || (!CitySupply.Basic(item.type) &&
                item.type is not (ItemType.ProcessingSupply or ItemType.Decoration))) continue;
            int bonus = drop.quantity * rate;
            int extra = bonus / 100;
            if (bonus % 100 != 0 && rng.Next(100) < bonus % 100) extra++;
            drop.quantity += extra;
            added += extra;
        }
        return added;
    }

    internal static string Deliver(BattleSystem battle, InventorySystem bag, Random rng, Action<string> log,
        List<InventoryItem> bonus, PlayerTeam team, ContractBonus contractBonus=ContractBonus.None)
    {
        var totals = new Dictionary<string, int>();
        var details = new List<string>();
        int pending = bag.Pending.Count;
        var drops = Roll(battle, BattleTeam.Right, false, rng);
        drops.AddRange(bonus);
        ScalePlayerMaterials(drops, rng);
        int extra = AddSpoils(drops, team, rng,contractBonus);
        if (extra > 0)
        {
            string reason = contractBonus switch
            {
                ContractBonus.Hunt => "猎场承包",
                ContractBonus.Camp => "营地清剿",
                _ => "战利品搜集"
            };
            if (contractBonus!=ContractBonus.None && ArtisanGrowth.LootPercent(team)>0)
                reason+="与战利品搜集";
            log($"{reason}额外获得 {extra} 件，已计入本场战利品。");
        }
        foreach (var drop in drops)
        {
            var relic = CraftRelic.Find(drop.item?.definitionId);
            string label = relic != null ? relic.Label + " · " :
                drop.equipment?.QualityLabel ?? drop.item.QualityLabel;
            string kind = relic != null ? "圣遗物" : drop.equipment != null ? "装备" : drop.item.type switch
            {
                ItemType.ProcessingSupply => "加工品", ItemType.Decoration => "装饰品", ItemType.Rune => "符文",
                _ => "材料"
            };
            totals.TryGetValue(kind, out int old);
            totals[kind] = old + drop.quantity;
            details.Add($"{label}{drop.displayName} ×{drop.quantity}");
            bag.Receive(drop);
        }
        // 大型战斗的明细分行写入战报，地图和地点只显示合计。
        for (int i = 0; i < details.Count; i += 3)
            log(string.Join("、", details.GetRange(i, Math.Min(3, details.Count - i))));
        var summary = new List<string>();
        foreach (var pair in totals) summary.Add($"{pair.Key} ×{pair.Value}");
        return "战利品 " + string.Join("、", summary) + (bag.Pending.Count > pending ? "（背包满，部分待领取）" : "");
    }

    public static WorldLocation Home(MapWarband force)
    {
        if (force?.faction?.ActiveCity != true || force.IsPlayer || force.isPatrolSquad ||
            !(force.isGarrison || force.isFieldArmy)) return null;
        var home = force.homeLocation;
        var city = home?.building?.city ?? home;
        return city?.IsSettlement == true && city.ownerFactionId == force.faction.id ? city : null;
    }

    public static void SettleCity(MapWarband force, BattleTeam side, BattleSystem battle, Random rng,
        Action<WorldLocation> refreshMarket)
    {
        if (battle.Status != BattleStatus.LeftVictory && battle.Status != BattleStatus.RightVictory) return;
        var city = Home(force);
        if (city == null) return;
        refreshMarket(city);
        var loser = battle.Status == BattleStatus.LeftVictory ? BattleTeam.Right : BattleTeam.Left;
        if (side == loser)
        {
            int tier = Mathf.Clamp(city.prosperity / 1000, 1, 7);
            force.faction.AddTreasury(Math.Max(1, CityEconomy.CalculateDailyIncome(city.prosperity) / 10));
            ListGood(city, Basic(tier, rng.Next(2, 5), rng), true);
            return;
        }
        foreach (var drop in Roll(battle, loser, true, rng)) ListGood(city, drop, false);
    }

    private static void ListGood(WorldLocation city, InventoryItem drop, bool relief)
    {
        var gear = drop.equipment;
        var item = drop.item;
        city.marketGoods.Add(new MarketGood
        {
            fromBattle = true, isRelief = relief, definitionId = gear?.definitionId ?? item.definitionId,
            displayName = drop.displayName, isEquipment = gear != null, soldEquipment = gear,
            rank = gear?.rank ?? item.rank, quality = gear != null ? (int)gear.quality : (int)item.quality,
            quantity = drop.quantity, price = Math.Max(1, gear?.SalePrice ?? item.value * drop.quantity)
        });
    }
}
