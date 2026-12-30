using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed partial class GamePlaceholder
{
    private const int TeamShowcaseId = 0x545331;
    private static bool openTeamShowcase;
    private bool TeamShowcase => settings?.testScenario == TeamShowcaseId;

    internal static void OpenTeamShowcase()
    {
        openTeamShowcase = true;
        SceneManager.LoadScene("Game");
    }

    // 仅在新建测试剧本时发放。读档只恢复已保存的编队、库存、契约和兵源。
    private void PopulateTeamShowcase()
    {
        var home = playerTeams.BaseCity;
        var rng = new System.Random(settings.seed);
        ledger.openingGold = gold = 1000000;
        var school = GetOrCreateCityBuildingSystem(home);
        foreach (var plan in RecruitmentBuildingRegistry.FindByRace(home.race).OrderBy(d => d.rank))
            school.ForceBuild(plan.id);

        var roster = playerTeams.Base;
        foreach (var race in new[] { UnitRace.Human, UnitRace.Elf, UnitRace.Dwarf })
        {
            var hero = CharacterRegistry.CreateRandomProfessionInstance(race, race == UnitRace.Human ? 1 : 2, rng);
            roster.Characters.Add(hero);
            StockTeamEquipment(hero.equipmentSlots, 1);
        }

        GameUnit Troop(string id, int size)
        {
            var unit = UnitRegistry.CreateInstance(id);
            unit.formationCount = Mathf.Min(size, unit.maxFormationCount);
            unit.injuredCount = 0;
            roster.Units.AddUnit(unit);
            StockTeamEquipment(unit.equipmentSlots, unit.formationCount);
            return unit;
        }
        var militia = Troop("human_militia", 12);
        Troop("human_militia", 8);
        Troop("archer_001", 8);
        Troop("elf_huntress", 6);
        Troop("dwarf_longbeard", 5);
        Troop("elf_war_dancer", 4);
        Troop("dwarf_hammerer", 3);
        Troop("human_battle_angel", 2);

        // 驻军仍由原城市持有，征用要在大厅付款，伤兵和已派遣的兵牌不能借出。
        if (SwearOath(home))
        {
            fealty.Credit = 100000;
            foreach (var plan in RecruitmentBuildingRegistry.FindByRace(home.race).Where(d => d.rank == 2))
            {
                var soldier = UnitRegistry.CreateInstance(plan.unitId);
                soldier.formationCount = Mathf.Min(soldier.maxFormationCount, 8);
                AddRecruitedUnitToCityWarband(fealty.Lord, home, soldier, rng);
            }
        }
        PrepareCityView(home);
        VisitTownBuilding(TeamInfoSlot);
        SelectRosterMember(new TeamMember(militia));
    }

    private void StockTeamEquipment(IEnumerable<UnitEquipmentSlot> slots, int count)
    {
        foreach (var slot in slots)
        {
            var definition = EquipmentRegistry.Definitions
                .Where(d => d.type == slot.type && d.rank >= slot.minRank && d.rank <= slot.maxRank &&
                    (slot.allowedNames == null || slot.allowedNames.Count == 0 || slot.allowedNames.Contains(d.category)))
                .OrderBy(d => Mathf.Abs(d.rank-slot.rank)).FirstOrDefault();
            if (definition == null) continue;
            void Stock(EquipmentQuality quality, int amount, bool locked = false)
            {
                var gear = definition.CreateInstance();
                gear.SetQuality(quality < slot.minimumQuality ? slot.minimumQuality : quality);
                gear.isLocked = locked;
                for (int i = 0; i < amount; i++)
                    inventory.Receive((i == 0 ? gear : gear.Duplicate()).ToInventoryItem());
            }
            Stock(EquipmentQuality.Qualified, count);
            Stock(EquipmentQuality.Excellent, count);
            Stock(EquipmentQuality.Epic, 1);
            Stock(EquipmentQuality.Legendary, 1, true);
        }
    }
}
