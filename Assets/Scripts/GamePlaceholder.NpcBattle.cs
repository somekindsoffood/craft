using UnityEngine;

public sealed partial class GamePlaceholder
{
    // 独立于巡逻、事件和宝箱的随机序列。
    private System.Random npcLootRandom = new();
    private System.Random playerLootRandom = new();

    private void RemoveForce(MapWarband force)
    {
        ReleaseMine(force);
        if (force.camp != null) campManager?.ClearByNpc(force.camp, lastEconomyDay);
        force.huntOrigin?.LoseHunt(force);
        mapWarbands.Remove(force);
        if (force.homeLocation?.building != null) force.homeLocation.building.garrison = null;
        if (selectedMapWarband == force) ClearMapSelection();
        pendingSelectionOptions.RemoveAll(o => o.warband == force);
        contextActionOptions.RemoveAll(o => o.warband == force);
        foreach (var team in playerTeams.Teams)
        {
            if (team.pendingWarbandInteraction == force) team.ClearOrder();
            if (team.huntEncounterCooldown == force) team.huntEncounterCooldown = null;
        }
        foreach (var unit in force.Members) missionManager?.LostTarget(unit, null);
        foreach (var hero in force.Characters) missionManager?.LostTarget(null, hero);
    }

    private bool FightNpc(MapWarband attacker, MapWarband defender)
    {
        if (ReservedCamp(defender) || GuildHunt.Private(attacker) || GuildHunt.Private(defender)) return false;
        if (attacker.tile != defender.tile || !attacker.faction.ActiveCity || defender.IsPlayer ||
            !attacker.faction.IsEnemy(defender.faction.id) || defender.camp?.isEngaged == true) return false;
        using var left = BuildMapWarbandBattle(attacker);
        using var right = BuildMapWarbandBattle(defender);
        int seed = patrolRandom.Next();
        using var battle = new BattleSystem(left, right, CreateBattleRules(), seed);
        var result = battle.RunToCompletion();
        BattleEncounter.SettleEquipment(battle, new System.Random(seed));
        BattleLoot.SettleCity(attacker, BattleTeam.Left, battle, npcLootRandom, RefreshCityMarket);
        BattleLoot.SettleCity(defender, BattleTeam.Right, battle, npcLootRandom, RefreshCityMarket);
        ApplyNpcBattleLosses(battle);
        bool victory = result == BattleStatus.LeftVictory;
        if (result == BattleStatus.RightVictory || !attacker.CanFight) RemoveForce(attacker);
        else
        {
            RemoveEmptyRanks(attacker);
            if (!victory) attacker.idleUntilDay = BuildingDay + 1;
        }
        if (victory || !defender.CanFight) RemoveForce(defender);
        else RemoveEmptyRanks(defender);
        return victory && attacker.CanFight;
    }

    private static void ApplyNpcBattleLosses(BattleSystem battle)
    {
        // 同一兵种可能有多个编队，按实际参战对象回写，不能按兵种 ID 合并。
        foreach (var actor in battle.Actors)
        {
            var entry = actor.SourceFormation;
            if (entry?.unit != null)
            {
                entry.unit.formationCount = actor.RemainingStackCount;
                entry.unit.injuredCount += actor.WoundedCount;
                entry.unit.Normalize();
            }
            else if (entry?.character != null)
            {
                var hero = entry.character;
                hero.health = Mathf.Min(hero.health, Mathf.CeilToInt(hero.maxHealth * (float)actor.health / Mathf.Max(1, actor.maxHealth)));
                hero.isInjured = hero.health <= 0;
            }
        }
    }

    private void RemoveEmptyRanks(MapWarband force)
    {
        for (int i = force.Members.Count - 1; i >= 0; i--)
        {
            var unit = force.Members[i];
            if (unit.TotalUnitCount > 0) continue;
            missionManager?.LostTarget(unit, null);
            force.RemoveUnitAt(i);
        }
    }

    private void RecoverCityTroops()
    {
        foreach (var force in mapWarbands)
        {
            if (!force.faction.ActiveCity || force.homeLocation?.tile != force.tile) continue;
            int hospice=DistrictMode ? CityBuilding.Level(force.homeLocation,CityBuildingKind.Hospice) : 0;
            foreach (var unit in force.Members)
            {
                if (DistrictMode) { HealFormation(unit,hospice);continue; }
                if (unit.injuredCount == 0) continue;
                unit.formationCount += unit.injuredCount;
                unit.injuredCount = 0;
                unit.Normalize();
            }
            foreach (var hero in force.Characters)
            {
                if(DistrictMode) { hero.RecoverTurn(hospice,npc:true);continue; }
                hero.health = hero.maxHealth;
                hero.isInjured = false;
            }
        }
    }
}
