using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class CampDefinition
{
    public string id;
    public string displayName;
    public int rank;
    public UnitRace race;
    public int minimumTeams;
    public int maximumTeams;
    public float initialFillRatio;
    public float eliteChance;
    public List<ItemType> primaryLootTypes = new();
    public List<string> eliteProfessionIds = new();

    public string RaceLabel => race switch
    {
        UnitRace.Human => "人类",
        UnitRace.Elf => "精灵",
        UnitRace.Dwarf => "矮人",
        _ => race.ToString()
    };
}

[Serializable]
public sealed class CampInstance
{
    public string id;
    public CampDefinition definition;
    public MapWarband warband;
    public int regionIndex;
    public int createdDay;
    public int lastReinforcementDay;
    public const int LifetimeDays = 30;
    public int ExpiresDay => createdDay + LifetimeDays;
    public int highestRankDefeatedDay = -1000;
    public bool isElite;
    public bool isEngaged;

    public int AgeAt(int currentDay) => Mathf.Max(0, currentDay - createdDay);
}

public sealed class CampLootStack
{
    public ItemDefinition definition;
    public ItemQuality quality;
    public int quantity;
    public int unitValue;
    public int TotalValue => Mathf.Max(0, quantity) * Mathf.Max(0, unitValue);
}

public sealed class CampLootResult
{
    public int targetMaterialValue;
    public int actualMaterialValue;
    public int gold;
    public int collectedStackCount;
    public readonly List<CampLootStack> materials = new();

    public int TotalItemCount
    {
        get
        {
            int count = 0;
            foreach (CampLootStack stack in materials) count += Mathf.Max(0, stack.quantity);
            return count;
        }
    }

    public string Summary()
    {
        var entries = new List<string>();
        foreach (CampLootStack stack in materials)
        {
            if (stack?.definition == null || stack.quantity <= 0) continue;
            entries.Add($"{QualityLabel(stack.quality)}{stack.definition.displayName}×{stack.quantity}");
        }
        return string.Join("、", entries);
    }

    public static string QualityLabel(ItemQuality quality)
    {
        return quality switch
        {
            ItemQuality.Impure => "杂质",
            ItemQuality.Normal => "普通",
            ItemQuality.Fine => "优良",
            ItemQuality.Pure => "纯粹",
            ItemQuality.Perfect => "完美",
            _ => quality.ToString()
        };
    }
}

public static class CampRegistry
{
    private static readonly List<CampDefinition> definitions = new();

    static CampRegistry()
    {
        string[] humanNames =
        {
            "边境民兵营", "边境军寨", "叛军营垒", "十字军堡", "魔剑团要塞", "失落圣殿", "龙骑军团堡垒"
        };
        string[] elfNames =
        {
            "妖精林地", "野性兽栏", "半人马猎场", "古树圣所", "月影战舞营", "风暴神兽巢", "远古梦境圣域"
        };
        string[] dwarfNames =
        {
            "废弃矿棚", "武装矿场", "机械工坊", "符文堡垒", "巨人猎团营地", "蒸汽战争工厂", "移动战争山脉"
        };

        RegisterRace(UnitRace.Human, "human", humanNames);
        RegisterRace(UnitRace.Elf, "elf", elfNames);
        RegisterRace(UnitRace.Dwarf, "dwarf", dwarfNames);
    }

    public static IReadOnlyList<CampDefinition> Definitions => definitions;

    public static CampDefinition Find(UnitRace race, int rank)
    {
        foreach (CampDefinition definition in definitions)
        {
            if (definition.race == race && definition.rank == rank) return definition;
        }
        return null;
    }

    private static void RegisterRace(UnitRace race, string idPrefix, string[] names)
    {
        int[] minimumTeams = { 5, 7, 10, 13, 16, 19, WarbandLimits.Combat };
        int[] maximumTeams = { 6, 9, 12, 15, 18, WarbandLimits.Combat, WarbandLimits.Combat };
        float[] fillRatios = { 0.45f, 0.55f, 0.65f, 0.72f, 0.80f, 0.88f, 0.95f };
        float[] eliteChances = { 0.05f, 0.08f, 0.12f, 0.18f, 0.25f, 0.35f, 0.50f };

        for (int rank = 1; rank <= 7; rank++)
        {
            definitions.Add(new CampDefinition
            {
                id = $"camp_{idPrefix}_{rank}",
                displayName = names[rank - 1],
                rank = rank,
                race = race,
                minimumTeams = minimumTeams[rank - 1],
                maximumTeams = maximumTeams[rank - 1],
                initialFillRatio = fillRatios[rank - 1],
                eliteChance = eliteChances[rank - 1],
                primaryLootTypes = GetPrimaryLootTypes(race, rank),
                eliteProfessionIds = GetEliteProfessionIds(race, rank)
            });
        }
    }

    private static List<string> GetEliteProfessionIds(UnitRace race, int campRank)
    {
        int tier = campRank <= 2 ? 1 : campRank <= 4 ? 2 : campRank <= 6 ? 3 : 4;
        if (race == UnitRace.Human)
        {
            return tier switch
            {
                1 when campRank == 1 => new List<string> { "human_warrior", "human_ranger" },
                1 => new List<string> { "human_warrior", "human_mage_apprentice", "human_ranger" },
                2 => new List<string> { "human_elite_swordsman", "human_mage", "human_sharpshooter" },
                3 when campRank == 5 => new List<string>
                {
                    "human_legion_commander", "human_duel_master", "human_elemental_mage",
                    "human_arcane_mage", "human_monster_hunter"
                },
                3 => new List<string>
                {
                    "human_shock_knight", "human_beast_knight", "human_archbishop", "human_saint",
                    "human_royal_guard", "human_death_master"
                },
                _ => new List<string>
                {
                    "human_empire_marshal", "human_hero", "human_templar_knight", "human_dragon_knight",
                    "human_flame_archmage", "human_grand_archmage", "human_pope", "human_proxy",
                    "human_dragonslayer", "human_empire_wall", "human_ethereal_thief", "human_death"
                }
            };
        }

        if (race == UnitRace.Elf)
        {
            return tier switch
            {
                1 => new List<string> { "elf_warrior", "elf_ranger", "elf_chanter" },
                2 => new List<string>
                {
                    "elf_blade_dancer", "elf_guardian", "elf_windstrider", "elf_nature_child",
                    "elf_druid", "elf_nature_mage"
                },
                3 => new List<string>
                {
                    "elf_elf_lord", "elf_twin_moon_swordsman", "elf_ancient_tree_guard", "elf_elk_knight",
                    "elf_windwalker", "elf_moon_knight", "elf_beast_lord", "elf_tree_guardian",
                    "elf_soul_druid", "elf_beast_druid", "elf_life_shepherd", "elf_thorn_herald"
                },
                _ => new List<string>
                {
                    "elf_elf_prince", "elf_moonlight_holy_blade", "elf_eternal_guardian", "elf_unicorn_knight",
                    "elf_wind_god_archer", "elf_moon_god_knight", "elf_forest_will", "elf_tree_elder",
                    "elf_dream_walker", "elf_forest_calamity", "elf_song_of_life", "elf_thorn_king"
                }
            };
        }

        return tier switch
        {
            1 => new List<string> { "dwarf_warrior" },
            2 => new List<string> { "dwarf_heavy_infantry", "dwarf_berserker" },
            3 => new List<string>
            {
                "dwarf_mountain_guard", "dwarf_phalanx", "dwarf_ale_berserker", "dwarf_warhammer_master"
            },
            _ => new List<string>
            {
                "dwarf_mountain_king", "dwarf_iron_wall", "dwarf_rage_lord", "dwarf_thunder_hammer"
            }
        };
    }

    private static List<ItemType> GetPrimaryLootTypes(UnitRace race, int rank)
    {
        if (race == UnitRace.Dwarf)
        {
            return new List<ItemType>
            {
                ItemType.Mineral, ItemType.BuildingMaterial, ItemType.Bone, ItemType.MagicStone
            };
        }

        if (race == UnitRace.Human)
        {
            return rank <= 4
                ? new List<ItemType> { ItemType.Mineral, ItemType.BuildingMaterial, ItemType.Leather }
                : new List<ItemType> { ItemType.Mineral, ItemType.BuildingMaterial, ItemType.MagicStone };
        }

        return rank switch
        {
            4 => new List<ItemType> { ItemType.Wood, ItemType.MagicStone, ItemType.Soul, ItemType.Fur },
            5 => new List<ItemType> { ItemType.Wood, ItemType.Fur, ItemType.Blood, ItemType.Soul, ItemType.MagicStone },
            6 => new List<ItemType> { ItemType.Wood, ItemType.Leather, ItemType.Fur, ItemType.Blood, ItemType.Soul },
            7 => new List<ItemType> { ItemType.Wood, ItemType.Leather, ItemType.Fur, ItemType.Blood, ItemType.Soul, ItemType.MagicStone },
            _ => new List<ItemType> { ItemType.Wood, ItemType.Fur, ItemType.Leather, ItemType.Blood, ItemType.Soul }
        };
    }
}

public sealed class CampManager
{
    private readonly GeneratedWorld world;
    private readonly List<MapWarband> mapWarbands;
    private readonly System.Random random;
    private readonly List<CampInstance> camps = new();
    private readonly Dictionary<int, int> lastClearedDayByRegion = new();
    public event Action<CampInstance> CampRemoved;
    public Func<Vector2Int, bool> IsPlayerTile;
    private int lastProcessedDay = -1;
    private int serial;
    private int formationSerial;
    private bool startingCampsInitialized;

    public IReadOnlyList<CampInstance> Camps => camps;

    public CampManager(GeneratedWorld generatedWorld, List<MapWarband> warbands, int seed)
    {
        world = generatedWorld;
        mapWarbands = warbands;
        random = new System.Random(seed ^ unchecked((int)0x6c8e9cf5));
    }

    public void InitializeStartingCamps(int currentDay = 0)
    {
        if (startingCampsInitialized || world?.regionCities == null) return;
        startingCampsInitialized = true;

        // Day zero is initialization, not a regular daily spawn roll.
        lastProcessedDay = Mathf.Max(lastProcessedDay, currentDay);
        for (int region = 0; region < world.regionCities.Count; region++)
        {
            if (world.regionCities[region] == null) continue;
            int targetCount = random.Next(2, 5);
            while (CountRegionCamps(region) < targetCount)
            {
                if (!TryCreateCamp(region, currentDay, true)) break;
            }
        }
    }

    public void ProcessThroughDay(int currentDay, bool spawnNew = true)
    {
        if (world == null || world.regionCities == null) return;
        while (lastProcessedDay < currentDay)
        {
            lastProcessedDay++;
            ProcessExistingCamps(lastProcessedDay);
            if (!spawnNew) continue;
            for (int region = 0; region < world.regionCities.Count; region++)
            {
                TrySpawnCamp(region, lastProcessedDay);
            }
        }
    }

    public CampLootResult ClearCamp(CampInstance camp, InventorySystem inventory, int currentDay)
    {
        if (camp == null || !camps.Contains(camp)) return null;
        CampLootResult result = GenerateLoot(camp, currentDay, random);
        foreach (CampLootStack stack in result.materials)
        {
            if (stack?.definition == null || stack.quantity <= 0) continue;
            GameItem item = stack.definition.CreateInstance();
            item.SetQuality(stack.quality);
            InventoryItem inventoryItem = item.ToInventoryItem(stack.quantity);
            if (inventory != null)
            {
                inventory.Receive(inventoryItem);
                result.collectedStackCount++;
            }
        }

        RemoveCamp(camp);
        lastClearedDayByRegion[camp.regionIndex] = currentDay;
        return result;
    }

    private void RemoveCamp(CampInstance camp)
    {
        camps.Remove(camp);
        mapWarbands.Remove(camp.warband);
        world.locations.RemoveAll(location => location?.camp == camp);
        CampRemoved?.Invoke(camp);
    }

    public void RestoreAfterBattle(CampInstance camp,
        IReadOnlyDictionary<string, (int remaining, int injured)> casualties, int currentDay)
    {
        if (camp?.warband == null || !camps.Contains(camp)) return;
        camp.isEngaged = false;
        if (currentDay >= camp.ExpiresDay)
        {
            RemoveCamp(camp);
            return;
        }

        for (int index = camp.warband.Members.Count - 1; index >= 0; index--)
        {
            GameUnit unit = camp.warband.Members[index];
            if (unit == null)
            {
                camp.warband.RemoveUnitAt(index);
                continue;
            }

            if (casualties != null && casualties.TryGetValue(unit.id, out var casualty))
            {
                unit.formationCount = Mathf.Max(0, casualty.remaining);
                if (unit.formationCount <= 0)
                {
                    if (unit.rank == camp.definition.rank) camp.highestRankDefeatedDay = currentDay;
                    camp.warband.RemoveUnitAt(index);
                }
            }
        }

        for (int index = camp.warband.Characters.Count - 1; index >= 0; index--)
        {
            GameCharacter character = camp.warband.Characters[index];
            if (character == null || (casualties != null &&
                casualties.TryGetValue(character.id, out var casualty) && casualty.remaining <= 0))
            {
                camp.warband.RemoveCharacterAt(index);
            }
        }

        if (!mapWarbands.Contains(camp.warband)) mapWarbands.Add(camp.warband);
    }

    public static CampLootResult GenerateLoot(CampInstance camp, int currentDay, System.Random rng)
    {
        if (camp?.definition == null) return null;
        rng ??= new System.Random();

        float fullFormationValue = CalculateAverageFullFormationValue(camp.definition.race,
            camp.definition.rank);
        float normalRatio = Lerp(rng, 0.30f, 0.36f);
        // 跨过撤离日的战斗仍按营地在场期间的档位结算。
        float ageMultiplier = GetDevelopmentMultiplier(Mathf.Min(camp.AgeAt(currentDay), CampInstance.LifetimeDays - 1));
        float eliteMultiplier = camp.isElite ? Lerp(rng, 1.60f, 1.90f) : 1f;
        int targetValue = Mathf.Max(1, Mathf.RoundToInt(
            fullFormationValue * normalRatio * ageMultiplier * eliteMultiplier));

        float[] slotShares = camp.isElite
            ? new[] { 0.15f, 0.15f, 0.15f, 0.15f, 0.20f, 0.20f }
            : new[] { 0.25f, 0.25f, 0.20f, 0.30f };
        ItemQuality[] qualities = new ItemQuality[slotShares.Length];
        for (int index = 0; index < qualities.Length; index++)
        {
            qualities[index] = RollQuality(rng, camp.isElite);
        }
        ApplyQualityGuarantee(qualities, camp.isElite, rng);

        var generated = new List<CampLootStack>();
        var usedDefinitionIds = new HashSet<string>();
        for (int slot = 0; slot < slotShares.Length; slot++)
        {
            bool primary = camp.isElite ? slot <= 2 : slot <= 1;
            bool secondary = camp.isElite ? slot == 3 : slot == 2;
            bool sameRankPrimary = camp.isElite && slot == 5;
            int itemRank = sameRankPrimary ? camp.definition.rank : RollLootRank(rng, camp.definition.rank);
            List<ItemDefinition> candidates = GetLootCandidates(camp.definition, itemRank,
                primary, secondary, sameRankPrimary);
            ItemDefinition item = PickPreferUnused(candidates, usedDefinitionIds, rng);
            if (item == null) continue;

            usedDefinitionIds.Add(item.id);
            int unitValue = Mathf.Max(1, Mathf.RoundToInt(
                item.value * GameItem.QualityValueMultiplier(qualities[slot])));
            int quantity = Mathf.Max(1, Mathf.RoundToInt(targetValue * slotShares[slot] / unitValue));
            AddOrMerge(generated, item, qualities[slot], quantity, unitValue);
        }

        int actualValue = CalculateLootValue(generated);
        int cursor = 0;
        while (generated.Count > 0 && actualValue < targetValue)
        {
            CampLootStack stack = generated[cursor % generated.Count];
            stack.quantity++;
            actualValue += stack.unitValue;
            cursor++;
        }

        var result = new CampLootResult
        {
            targetMaterialValue = targetValue,
            actualMaterialValue = actualValue,
            gold = Mathf.Max(1, Mathf.RoundToInt(targetValue * 0.10f))
        };
        result.materials.AddRange(generated);
        return result;
    }

    private void ProcessExistingCamps(int currentDay)
    {
        var snapshot = new List<CampInstance>(camps);
        foreach (CampInstance camp in snapshot)
        {
            if (camp == null || camp.isEngaged) continue;

            if (currentDay >= camp.ExpiresDay)
            {
                RemoveCamp(camp);
                continue;
            }

            if (currentDay - camp.lastReinforcementDay >= 3)
            {
                Reinforce(camp, currentDay);
                camp.lastReinforcementDay = currentDay;
            }
        }
    }

    private void TrySpawnCamp(int regionIndex, int currentDay)
    {
        if (regionIndex < 0 || regionIndex >= world.regionCities.Count) return;
        WorldLocation city = world.regionCities[regionIndex];
        if (city == null) return;

        int count = CountRegionCamps(regionIndex);
        if (count >= 6) return;
        int softLimit = GetSoftLimit(city.stability);
        float chance = GetBaseSpawnChance(city.stability);
        if (count == 0) chance += 0.02f;
        chance = Mathf.Max(0f, chance - count * 0.01f);
        if (lastClearedDayByRegion.TryGetValue(regionIndex, out int clearedDay) &&
            currentDay - clearedDay <= 5)
        {
            chance *= 0.5f;
        }
        if (count >= softLimit) chance *= 0.2f;
        chance = Mathf.Clamp(chance, 0f, 0.15f);
        if (random.NextDouble() >= chance) return;

        TryCreateCamp(regionIndex, currentDay, false);
    }

    private bool TryCreateCamp(int regionIndex, int currentDay, bool isStartingCamp)
    {
        if (regionIndex < 0 || regionIndex >= world.regionCities.Count) return false;
        WorldLocation city = world.regionCities[regionIndex];
        if (city == null) return false;

        int rank = RollCampRank(currentDay, city.stability);
        List<Vector2Int> candidates = isStartingCamp
            ? FindStartingSpawnCandidates(regionIndex)
            : FindSpawnCandidates(regionIndex);
        if (candidates.Count == 0) return false;
        Vector2Int tile = candidates[random.Next(candidates.Count)];
        int cityDistance = NearestCityDistance(tile);
        for (int threshold = 9; threshold <= cityDistance && rank < GetMaximumUnlockedRank(currentDay);
             threshold += 8)
        {
            if (random.NextDouble() < 0.10) rank++;
        }

        return CreateCamp(tile, regionIndex, currentDay, rank);
    }

    internal bool CreateTestCamp(Vector2Int tile) => CreateCamp(tile, 0, 0, 1);

    private bool CreateCamp(Vector2Int tile, int regionIndex, int currentDay, int rank)
    {
        TerrainType terrain = world.terrain[tile.y * world.width + tile.x];
        if (!LocationTerrainRules.For(WorldLocationType.Camp).Allows(terrain) || HasLocation(tile)) return false;
        UnitRace race = RollRaceForTerrain(terrain, rank);
        CampDefinition definition = CampRegistry.Find(race, rank);
        if (definition == null) return false;

        bool elite = random.NextDouble() < definition.eliteChance;
        var warband = new MapWarband($"camp_warband_{serial}", FactionRegistry.Wild, tile,
            FormatCampName(definition, elite))
        {
            isCamp = true,
            displayPosition = TileCenter(tile)
        };
        var camp = new CampInstance
        {
            id = $"camp_{serial++}",
            definition = definition,
            warband = warband,
            regionIndex = regionIndex,
            createdDay = currentDay,
            lastReinforcementDay = currentDay,
            isElite = elite
        };
        warband.camp = camp;
        camps.Add(camp);
        mapWarbands.Add(warband);
        world.locations.Add(new WorldLocation
        {
            type = WorldLocationType.Camp, name = warband.displayName, tile = tile, camp = camp
        });
        if (elite) AddEliteHeroes(camp);
        EnsureGarrison(camp, currentDay, true);
        return true;
    }

    private void Reinforce(CampInstance camp, int currentDay)
    {
        EnsureGarrison(camp, currentDay, false);
    }

    private void EnsureGarrison(CampInstance camp, int currentDay, bool initial)
    {
        if (camp?.warband == null || camp.definition == null) return;
        int age = camp.AgeAt(currentDay);
        int targetTeams = Mathf.Min(GetTargetTeamCount(camp.definition, age),
            WarbandLimits.Combat - camp.warband.HeroCount);
        float targetFill = GetTargetFillRatio(camp.definition, age, camp.isElite);

        camp.warband.SortUnitsByRank();
        foreach (GameUnit unit in camp.warband.Members)
        {
            if (unit == null) continue;
            int targetCount = Mathf.Max(1, Mathf.RoundToInt(unit.maxFormationCount * targetFill));
            if (initial) unit.formationCount = targetCount;
            else unit.formationCount = Mathf.Min(targetCount,
                unit.formationCount + Mathf.Max(1, Mathf.CeilToInt(unit.maxFormationCount * 0.20f)));
        }

        List<int> desiredRanks = BuildDesiredRanks(camp.definition.rank, targetTeams, camp.isElite, age);
        desiredRanks.Sort();
        var desiredByRank = new Dictionary<int, int>();
        foreach (int rank in desiredRanks)
        {
            desiredByRank[rank] = desiredByRank.TryGetValue(rank, out int count) ? count + 1 : 1;
        }

        // 升阶后淘汰超出新编成的低阶队伍，避免旧守军与整套新守军叠加突破上限。
        var retainedByRank = new Dictionary<int, int>();
        for (int index = camp.warband.Members.Count - 1; index >= 0; index--)
        {
            GameUnit unit = camp.warband.Members[index];
            if (unit == null)
            {
                camp.warband.RemoveUnitAt(index);
                continue;
            }
            int retained = retainedByRank.TryGetValue(unit.rank, out int count) ? count : 0;
            int wanted = desiredByRank.TryGetValue(unit.rank, out int target) ? target : 0;
            if (retained >= wanted)
            {
                camp.warband.RemoveUnitAt(index);
                continue;
            }
            retainedByRank[unit.rank] = retained + 1;
        }

        var existingByRank = new Dictionary<int, int>();
        foreach (GameUnit unit in camp.warband.Members)
        {
            if (unit == null) continue;
            existingByRank[unit.rank] = existingByRank.TryGetValue(unit.rank, out int count) ? count + 1 : 1;
        }

        foreach (int desiredRank in desiredRanks)
        {
            int existing = existingByRank.TryGetValue(desiredRank, out int count) ? count : 0;
            int desired = 0;
            foreach (int rank in desiredRanks) if (rank == desiredRank) desired++;
            if (existing >= desired) continue;
            if (desiredRank == camp.definition.rank &&
                currentDay - camp.highestRankDefeatedDay < 14)
            {
                continue;
            }

            if (!AddUnitTeam(camp, desiredRank, targetFill)) continue;
            existingByRank[desiredRank] = existing + 1;
        }

        while (camp.warband.Members.Count < targetTeams)
        {
            int fallbackRank = Mathf.Max(1, camp.definition.rank - 2);
            if (!AddUnitTeam(camp, fallbackRank, targetFill)) break;
        }
    }

    private bool AddUnitTeam(CampInstance camp, int rank, float fillRatio)
    {
        var pool = new List<GameUnit>();
        foreach (GameUnit unit in UnitRegistry.Units)
        {
            if (unit != null && unit.race == camp.definition.race && unit.rank == rank) pool.Add(unit);
        }
        if (pool.Count == 0) return false;
        GameUnit member = pool[random.Next(pool.Count)].Copy();
        member.id = $"{member.id}@{camp.id}_{formationSerial++}";
        member.formationCount = Mathf.Max(1, Mathf.RoundToInt(member.maxFormationCount * fillRatio));
        member.injuredCount = 0;
        return camp.warband.TryAddUnit(member);
    }

    private void AddEliteHeroes(CampInstance camp)
    {
        if (camp?.warband == null || camp.definition == null) return;
        int heroTier = camp.definition.rank switch
        {
            <= 2 => 1,
            <= 4 => 2,
            <= 6 => 3,
            _ => 4
        };
        GameCharacter hero = CreateCampHero(camp, heroTier, 0);
        AddEliteHero(camp.warband, hero);

        double secondChance = camp.definition.rank == 6 ? 0.20 : camp.definition.rank == 7 ? 0.30 : 0;
        if (secondChance > 0 && random.NextDouble() < secondChance)
        {
            GameCharacter second = CreateCampHero(camp, 3, 1);
            AddEliteHero(camp.warband, second);
        }
    }

    private static void AddEliteHero(MapWarband warband, GameCharacter hero)
    {
        if (hero?.Role != CharacterRole.Hero || warband.HeroCount >= WarbandLimits.Heroes) return;
        // 满编营地升为精英时，由最低阶的普通编队让出战斗名额。
        if (warband.FreeCombatSlots == 0)
        {
            warband.SortUnitsByRank();
            warband.RemoveUnitAt(0);
        }
        warband.TryAddCharacter(hero);
    }

    private GameCharacter CreateCampHero(CampInstance camp, int tier, int index)
    {
        List<string> ids = camp.definition.eliteProfessionIds;
        var eligibleIds = new List<string>();
        if (ids != null)
        {
            foreach (string id in ids)
            {
                ProfessionDefinition profession = ProfessionRegistry.Find(id);
                if (profession != null && profession.tier == tier) eligibleIds.Add(id);
            }
        }
        if (eligibleIds.Count > 0)
        {
            string id = eligibleIds[random.Next(eligibleIds.Count)];
            GameCharacter selected = CharacterRegistry.CreateProfessionInstance(id,
                camp.definition.race, $"{camp.id}_hero_{index}");
            if (selected != null) return selected;
        }

        return CharacterRegistry.CreateRandomProfessionInstance(camp.definition.race, tier,
            random, $"{camp.id}_hero_{index}");
    }

    private List<Vector2Int> FindStartingSpawnCandidates(int regionIndex)
    {
        List<Vector2Int> candidates = FindSpawnCandidates(regionIndex);
        if (candidates.Count > 0) return candidates;

        // Very small coastal regions may not fit the normal spacing. Keep camps in
        // valid wilderness tiles while relaxing spacing just enough to fill startup.
        candidates = FindSpawnCandidates(regionIndex, 4, 3);
        if (candidates.Count > 0) return candidates;
        candidates = FindSpawnCandidates(regionIndex, 3, 2);
        return candidates.Count > 0 ? candidates : FindSpawnCandidates(regionIndex, 2, 1);
    }

    private List<Vector2Int> FindSpawnCandidates(int regionIndex, int minimumCityDistance = 5,
        int minimumCampDistance = 4)
    {
        var result = new List<Vector2Int>();
        if (world.regionOwner == null) return result;
        var occupied = new HashSet<Vector2Int>();
        foreach (var location in world.locations)
            if (location != null) occupied.Add(location.tile);
        foreach (var city in world.regionCities)
            if (city.project != null) occupied.Add(city.project.Tile);
        foreach (var band in mapWarbands)
            if (band != null) occupied.Add(band.tile);
        for (int y = 0; y < world.height; y++)
        {
            for (int x = 0; x < world.width; x++)
            {
                int index = y * world.width + x;
                if (world.regionOwner[index] != regionIndex) continue;
                TerrainType terrain = world.terrain[index];
                if (!LocationTerrainRules.For(WorldLocationType.Camp).Allows(terrain)) continue;
                var tile = new Vector2Int(x, y);
                if (occupied.Contains(tile) || IsPlayerTile?.Invoke(tile) == true) continue;
                if (NearestCityDistance(tile) < minimumCityDistance ||
                    NearestCampDistance(tile) < minimumCampDistance) continue;
                result.Add(tile);
            }
        }
        return result;
    }

    private bool HasLocation(Vector2Int tile)
    {
        foreach (WorldLocation location in world.locations)
        {
            if (location != null && (location.tile == tile || location.project?.Tile == tile)) return true;
        }
        return false;
    }

    private int NearestCityDistance(Vector2Int tile)
    {
        int best = int.MaxValue;
        foreach (WorldLocation location in world.locations)
        {
            if (location == null || !location.IsSettlement) continue;
            best = Mathf.Min(best, HexDistance(tile, location.tile));
        }
        return best == int.MaxValue ? 0 : best;
    }

    private int NearestCampDistance(Vector2Int tile)
    {
        int best = int.MaxValue;
        foreach (CampInstance camp in camps)
        {
            if (camp?.warband == null) continue;
            best = Mathf.Min(best, HexDistance(tile, camp.warband.tile));
        }
        return best;
    }

    private int CountRegionCamps(int regionIndex)
    {
        int count = 0;
        foreach (CampInstance camp in camps)
        {
            if (camp != null && camp.regionIndex == regionIndex) count++;
        }
        return count;
    }

    private int RollCampRank(int day, int stability)
    {
        if (Strength != null)
        {
            int roll = random.Next(100);
            int delta = roll < 25 ? -1 : roll < (stability < 20 ? 75 : 90) ? 0 : 1;
            return Mathf.Clamp(Strength() + delta, 1, 7);
        }
        float[] weights = GetRankWeights(day);
        int maximumUnlockedRank = GetMaximumUnlockedRank(day);
        for (int index = maximumUnlockedRank; index < weights.Length; index++)
        {
            weights[index] = 0f;
        }
        if (stability < 20)
        {
            int maximum = maximumUnlockedRank - 1;
            weights[maximum] += 10f;
            float removable = 0f;
            for (int rank = 3; rank <= 5; rank++) removable += weights[rank];
            if (removable > 0f)
            {
                for (int rank = 3; rank <= 5; rank++)
                {
                    weights[rank] = Mathf.Max(0f, weights[rank] - 10f * weights[rank] / removable);
                }
            }
        }
        return WeightedIndex(weights, random) + 1;
    }

    private UnitRace RollRaceForTerrain(TerrainType terrain, int rank)
    {
        float[] weights = ProceduralWorldGenerator.GetGameplayTerrain(terrain) switch
        {
            TerrainType.Forest => new[]
            {
                rank == 1 || rank == 3 || rank == 5 ? 25f : 5f,
                60f,
                5f
            },
            TerrainType.Hills => new[]
            {
                rank >= 2 ? 30f : 5f,
                rank >= 4 ? 20f : 5f,
                65f
            },
            TerrainType.Plains => new[]
            {
                45f,
                rank <= 3 || rank == 5 ? 20f : 5f,
                rank <= 2 || rank == 5 ? 20f : 5f
            },
            _ => new[] { 34f, 33f, 33f }
        };
        return (UnitRace)WeightedIndex(weights, random);
    }

    private static float[] GetRankWeights(int day)
    {
        int[] days = { 0, 30, 60, 90, 120, 180, 240, 300 };
        float[][] anchors =
        {
            new[] { 45f, 35f, 20f, 0f, 0f, 0f, 0f },
            new[] { 40f, 30f, 20f, 10f, 0f, 0f, 0f },
            new[] { 32f, 26f, 20f, 14f, 8f, 0f, 0f },
            new[] { 27f, 22f, 19f, 15f, 10f, 7f, 0f },
            new[] { 22f, 18f, 16f, 15f, 13f, 10f, 6f },
            new[] { 19f, 16f, 15f, 14f, 14f, 13f, 9f },
            new[] { 16f, 14f, 14f, 14f, 14f, 15f, 13f },
            new[] { 12f, 12f, 12f, 14f, 15f, 17f, 18f }
        };
        if (day >= 300) return (float[])anchors[anchors.Length - 1].Clone();
        int segment = 0;
        while (segment + 1 < days.Length && day >= days[segment + 1]) segment++;
        float t = Mathf.InverseLerp(days[segment], days[segment + 1], day);
        var result = new float[7];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = Mathf.Lerp(anchors[segment][i], anchors[segment + 1][i], t);
        }
        return result;
    }

    public System.Func<int> Strength { get; set; }

    private int GetMaximumUnlockedRank(int day)
    {
        if (Strength != null) return Mathf.Clamp(Strength() + 1, 1, 7);
        if (day < 30) return 3;
        if (day < 60) return 4;
        if (day < 90) return 5;
        if (day < 120) return 6;
        return 7;
    }

    private static List<int> BuildDesiredRanks(int rank, int count, bool elite, int age)
    {
        var result = new List<int>();
        if (rank <= 1)
        {
            while (result.Count < count) result.Add(1);
            return result;
        }

        if (rank == 2)
        {
            int high = count >= 9 ? 3 : 2;
            for (int i = 0; i < high; i++) result.Add(2);
            while (result.Count < count) result.Add(1);
            return result;
        }

        // 高阶营地即使提前占满战斗名额，也按原有发展天数提升兵种阶位。
        bool mature = age >= 90;
        int highCount = rank == 7 && elite && mature ? 3 : 2;
        int maximumMiddle = rank == 7 ? 8 : rank + 1;
        int middleCount = mature ? maximumMiddle : maximumMiddle - 1;
        for (int i = 0; i < highCount && result.Count < count; i++) result.Add(rank);
        for (int i = 0; i < middleCount && result.Count < count; i++) result.Add(rank - 1);
        while (result.Count < count) result.Add(rank - 2);
        return result;
    }

    private static int GetTargetTeamCount(CampDefinition definition, int age)
    {
        if (age < 30) return definition.minimumTeams;
        if (age < 90) return Mathf.Min(definition.maximumTeams, definition.minimumTeams + 1);
        if (age < 180) return Mathf.Min(definition.maximumTeams, definition.minimumTeams + 2);
        return definition.maximumTeams;
    }

    private static float GetTargetFillRatio(CampDefinition definition, int age, bool elite)
    {
        float ratio = definition.initialFillRatio;
        if (age >= 300) ratio = 1f;
        else if (age >= 180) ratio += 0.30f;
        else if (age >= 90) ratio += 0.20f;
        else if (age >= 30) ratio += 0.10f;
        if (elite) ratio += 0.05f;
        return Mathf.Clamp01(ratio);
    }

    private static float GetDevelopmentMultiplier(int age)
    {
        if (age >= 300) return 1.60f;
        if (age >= 180) return 1.40f;
        if (age >= 90) return 1.25f;
        if (age >= 30) return 1.10f;
        return 1f;
    }

    private static float CalculateAverageFullFormationValue(UnitRace race, int rank)
    {
        long total = 0;
        int count = 0;
        foreach (GameUnit unit in UnitRegistry.Units)
        {
            if (unit == null || unit.race != race || unit.rank != rank) continue;
            total += (long)unit.RecruitmentCost * Mathf.Max(1, unit.maxFormationCount);
            count++;
        }
        return count > 0 ? total / (float)count : 1000f * rank;
    }

    private static List<ItemDefinition> GetLootCandidates(CampDefinition camp, int rank,
        bool primary, bool secondary, bool sameRankPrimary)
    {
        var allAtRank = new List<ItemDefinition>();
        foreach (ItemDefinition definition in ItemRegistry.Definitions)
        {
            if (IsCampMaterial(definition) && definition.rank == rank) allAtRank.Add(definition);
        }
        if (!primary && !secondary && !sameRankPrimary) return allAtRank;

        var filtered = new List<ItemDefinition>();
        foreach (ItemDefinition definition in allAtRank)
        {
            bool isPrimary = camp.primaryLootTypes.Contains(definition.type);
            if ((primary || sameRankPrimary) ? isPrimary : !isPrimary) filtered.Add(definition);
        }
        return filtered.Count > 0 ? filtered : allAtRank;
    }

    private static bool IsCampMaterial(ItemDefinition definition)
    {
        if (definition == null || definition.IsTool || definition.rank < 1 || definition.rank > 7) return false;
        if (definition.type == ItemType.ProcessingSupply || CraftRelic.Tier(definition.id) > 0) return false;
        return definition.displayName != "硬木" && definition.displayName != "皮革";
    }

    private static ItemDefinition PickPreferUnused(List<ItemDefinition> candidates,
        HashSet<string> used, System.Random rng)
    {
        if (candidates == null || candidates.Count == 0) return null;
        var unused = candidates.FindAll(candidate => candidate != null && !used.Contains(candidate.id));
        List<ItemDefinition> pool = unused.Count > 0 ? unused : candidates;
        return pool[rng.Next(pool.Count)];
    }

    private static int RollLootRank(System.Random rng, int campRank)
    {
        if (campRank <= 1) return 1;
        int roll = rng.Next(100);
        if (roll < 60) return campRank;
        if (campRank == 2 || roll < 90) return campRank - 1;
        return campRank - 2;
    }

    private static ItemQuality RollQuality(System.Random rng, bool elite)
    {
        int roll = rng.Next(100);
        if (elite)
        {
            if (roll < 10) return ItemQuality.Impure;
            if (roll < 52) return ItemQuality.Normal;
            if (roll < 85) return ItemQuality.Fine;
            if (roll < 97) return ItemQuality.Pure;
            return ItemQuality.Perfect;
        }

        if (roll < 25) return ItemQuality.Impure;
        if (roll < 75) return ItemQuality.Normal;
        if (roll < 95) return ItemQuality.Fine;
        if (roll < 99) return ItemQuality.Pure;
        return ItemQuality.Perfect;
    }

    private static void ApplyQualityGuarantee(ItemQuality[] qualities, bool elite, System.Random rng)
    {
        if (qualities == null || qualities.Length == 0) return;
        if (elite)
        {
            foreach (ItemQuality quality in qualities) if (quality >= ItemQuality.Fine) return;
            qualities[rng.Next(Mathf.Min(3, qualities.Length))] = ItemQuality.Fine;
            return;
        }

        foreach (ItemQuality quality in qualities) if (quality >= ItemQuality.Normal) return;
        qualities[rng.Next(qualities.Length)] = ItemQuality.Normal;
    }

    private static void AddOrMerge(List<CampLootStack> stacks, ItemDefinition definition,
        ItemQuality quality, int quantity, int unitValue)
    {
        foreach (CampLootStack stack in stacks)
        {
            if (stack.definition.id == definition.id && stack.quality == quality)
            {
                stack.quantity += quantity;
                return;
            }
        }
        stacks.Add(new CampLootStack
        {
            definition = definition,
            quality = quality,
            quantity = quantity,
            unitValue = unitValue
        });
    }

    private static int CalculateLootValue(List<CampLootStack> stacks)
    {
        int value = 0;
        foreach (CampLootStack stack in stacks) value += stack.TotalValue;
        return value;
    }

    private static int WeightedIndex(float[] weights, System.Random rng)
    {
        float total = 0f;
        foreach (float weight in weights) total += Mathf.Max(0f, weight);
        if (total <= 0f) return 0;
        double roll = rng.NextDouble() * total;
        for (int index = 0; index < weights.Length; index++)
        {
            roll -= Mathf.Max(0f, weights[index]);
            if (roll < 0) return index;
        }
        return weights.Length - 1;
    }

    private static float Lerp(System.Random rng, float minimum, float maximum)
    {
        return minimum + (maximum - minimum) * (float)rng.NextDouble();
    }

    private static float GetBaseSpawnChance(int stability)
    {
        if (stability >= 81) return 0.01f;
        if (stability >= 61) return 0.02f;
        if (stability >= 41) return 0.04f;
        if (stability >= 21) return 0.07f;
        return 0.11f;
    }

    private static int GetSoftLimit(int stability)
    {
        if (stability >= 81) return 1;
        if (stability >= 61) return 2;
        if (stability >= 41) return 3;
        if (stability >= 21) return 4;
        return 5;
    }

    private static string FormatCampName(CampDefinition definition, bool elite)
    {
        return elite ? $"精英·{definition.displayName}" : definition.displayName;
    }

    private static Vector2 TileCenter(Vector2Int tile)
    {
        float radius = ProceduralWorldGenerator.HexRadius;
        return new Vector2(
            radius + tile.x * ProceduralWorldGenerator.HexHorizontalStep,
            radius +
            (tile.y + ((tile.x & 1) == 1 ? 0.5f : 0f)) *
            ProceduralWorldGenerator.HexVerticalStep);
    }

    private static int HexDistance(Vector2Int a, Vector2Int b)
    {
        int ar = a.y - (a.x - (a.x & 1)) / 2;
        int br = b.y - (b.x - (b.x & 1)) / 2;
        int ax = a.x;
        int az = ar;
        int ay = -ax - az;
        int bx = b.x;
        int bz = br;
        int by = -bx - bz;
        return (Mathf.Abs(ax - bx) + Mathf.Abs(ay - by) + Mathf.Abs(az - bz)) / 2;
    }
}
