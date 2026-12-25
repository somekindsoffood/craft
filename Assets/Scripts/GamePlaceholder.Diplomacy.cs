using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class NpcConflict
{
    public string first, second;
    public int until;
    public bool atWar;
    public bool Includes(string id) => id == first || id == second;
}

public sealed partial class GamePlaceholder
{
    private readonly List<NpcConflict> conflicts = new();

    private string DiplomaticStatus(Faction owner)
    {
        if (owner == null) return "中立";
        var war = conflicts.Find(c => c.atWar && c.Includes(owner.id));
        if (war == null) return conflicts.Exists(c => c.Includes(owner.id)) ? "休战中" : "和平";
        return "交战中 · " + FactionRegistry.Find(war.first == owner.id ? war.second : war.first)?.displayName;
    }

    private void SetWar(NpcConflict link, bool war)
    {
        var a = FactionRegistry.Find(link.first);
        var b = FactionRegistry.Find(link.second);
        var relation = war ? FactionRelation.Enemy : FactionRelation.Neutral;
        a.SetRelation(b.id, relation);
        b.SetRelation(a.id, relation);
        if (fealty.realm != null && link.Includes(fealty.realm)) RefreshPactRelations();
        link.atWar = war;
        link.until = BuildingDay + (war ? NpcPolicy.WarDays : NpcPolicy.TruceDays);
        if (!war)
            foreach (var force in mapWarbands)
                if (force.Mobile && link.Includes(force.faction.id) &&
                    (link.Includes(force.objective?.ownerFactionId) || link.Includes(force.pursuit?.faction.id)))
                    StopMarch(force);
        notice = war ? $"{a.displayName}向{b.displayName}宣战。" : $"{a.displayName}与{b.displayName}停战。";
    }

    private void TickDiplomacy()
    {
        for (int i = conflicts.Count - 1; i >= 0; i--)
        {
            var link = conflicts[i];
            if (BuildingDay < link.until) continue;
            if (link.atWar) SetWar(link, false);
            else conflicts.RemoveAt(i);
        }
        if (BuildingDay % 5 != 0 || DistrictMode && BuildingDay<20) return;
        var rng = new System.Random(settings.seed ^ BuildingDay * 3571);
        var power = new Dictionary<Faction, long>();
        foreach (var army in mapWarbands)
        {
            if (!army.faction.ActiveCity) continue;
            power.TryGetValue(army.faction, out long sum);
            power[army.faction] = sum + NpcPolicy.Power(army);
        }
        // 同一势力本轮只掷一次宣战意愿，仍可从其他城市寻找可达的目标。
        var decisions = new Dictionary<Faction, bool>();
        foreach (var city in world.regionCities)
        {
            var owner = FactionRegistry.Find(city.ownerFactionId);
            if (owner?.ActiveCity != true || BuildingDay < owner.mobilizeDay || (!DistrictMode && FieldCount(city) == 0) || owner.treasury < 500 ||
                conflicts.Exists(c => c.atWar && c.Includes(owner.id))) continue;
            if (!decisions.TryGetValue(owner, out bool willing))
                decisions[owner] = willing = rng.Next(100) < NpcPolicy.Aggression(owner.style) * (During(SeasonEvent.War) ? 2 : 1);
            if (!willing) continue;
            var adjacent=DistrictMode ? ProceduralWorldGenerator.AdjacentDistricts(world,city) : null;
            WorldLocation closest = null;
            int distance = int.MaxValue;
            foreach (var other in world.regionCities)
            {
                if (other.ownerFactionId == owner.id) continue;
                int d = NpcPolicy.Distance(city.tile, other.tile);
                var target = FactionRegistry.Find(other.ownerFactionId);
                if (target?.ActiveCity != true || d >= distance ||
                    conflicts.Exists(c => c.Includes(owner.id) && c.Includes(target.id))) continue;
                power.TryGetValue(target, out long defense);
                if (!NpcPolicy.CanChallenge(power[owner], defense)) continue;
                if (DistrictMode ? (!adjacent.Contains(world.regionCities.IndexOf(other)) ||
                    owner.GetRelation(target.id)==FactionRelation.Ally || target.mobilizeDay>BuildingDay)
                    : FindPath(city.tile,other.tile)==null) continue;
                closest = other;
                distance = d;
            }
            if (closest == null) continue;
            var war = new NpcConflict { first = owner.id, second = closest.ownerFactionId };
            conflicts.Add(war);
            SetWar(war, true);
        }
    }

    private void DestroyBuilding(CityBuilding b)
    {
        if (b.Plan.Wonder || !b.city.buildings.Remove(b)) return;
        if (b.city.project?.Tile == b.Tile)
        {
            FactionRegistry.Find(b.city.ownerFactionId).treasury += b.city.project.Budget;
            b.city.project.ClearSite(world);
            b.city.project = null;
        }
        b.city.prosperity = Math.Max(0, b.city.prosperity - b.Plan.Prosperity(b.level));
        world.locations.Remove(b.marker);
        if (selectedLocation == b.marker) ClearMapSelection();
        if (visitingBuilding == b) visitingBuilding = null;
        foreach (var team in playerTeams.Teams)
            if (team.pendingLocationInteraction == b.marker) team.ClearOrder();
        if (Visible(b.Tile)) notice = $"{b.city.name}的{b.Name}被摧毁。";
    }

    private void ConquerCity(MapWarband attacker, WorldLocation city)
    {
        var winner = attacker.faction;
        var former = FactionRegistry.Find(city.ownerFactionId);
        if (!city.IsSettlement || winner.isPlayer || !attacker.isFieldArmy || !attacker.CanFight || !winner.ActiveCity ||
            former?.ActiveCity != true || !winner.IsEnemy(former.id) || attacker.tile != city.tile ||
            mapWarbands.Exists(a => a.tile == city.tile && a.faction == former && a.CanFight)) return;

        winner.mobilizeDay = BuildingDay + NpcPolicy.ConsolidationDays;
        city.ownerFactionId = winner.id;
        if (city.project?.site != null) city.project.site.ownerFactionId = winner.id;
        foreach (var b in city.buildings) b.marker.ownerFactionId = winner.id;
        var refuge = world.regionCities.Find(t => t.ownerFactionId == former.id);
        // 败方补给随原势力撤走，避免占城者同时收到胜方和败方物资。
        var relief = city.marketGoods.FindAll(g => g.isRelief);
        city.marketGoods.RemoveAll(g => g.isRelief);
        if (refuge != null && relief.Count > 0)
        {
            RefreshCityMarket(refuge);
            refuge.marketGoods.AddRange(relief);
        }
        foreach (var force in mapWarbands.ToArray())
        {
            if (force.faction != former) continue;
            bool local = force.homeLocation == city || force.homeLocation?.building?.city == city;
            if (refuge != null && !local) continue;
            if (refuge != null && force.isFieldArmy && FieldCount(refuge) < NpcPolicy.MaxArmies)
            {
                foreach (var unit in force.Members) missionManager?.LostTarget(unit, null);
                foreach (var hero in force.Characters) missionManager?.LostTarget(null, hero);
                ReleaseMine(force);
                force.homeLocation = refuge;
                StopMarch(force);
            }
            else RemoveForce(force);
        }
        // 占领者留下整支攻城队守城，保留实际伤亡和装备。
        foreach (var unit in attacker.Members) missionManager?.LostTarget(unit, null);
        foreach (var hero in attacker.Characters) missionManager?.LostTarget(null, hero);
        attacker.isFieldArmy = false;
        attacker.isGarrison = true;
        attacker.homeLocation = city;
        attacker.displayName = city.name + "驻军";
        StopMarch(attacker);
        if (refuge == null)
        {
            former.defeated = true;
            if (fealty.realm==former.id) EndOath(false);
            guilds?.Close(former,BuildingDay);
            foreach (var link in conflicts)
                if (link.Includes(former.id)) SetWar(link, false);
            conflicts.RemoveAll(c => c.Includes(former.id));
        }
        else
        {
            var war = conflicts.Find(c => c.Includes(winner.id) && c.Includes(former.id));
            if (war != null) SetWar(war, false);
        }
        if (Visible(city.tile) || winner.PlayerStanding >= Standing.Friendly)
            notice = $"{winner.displayName}占领了{city.name}。" + (former.defeated ? $"{former.displayName}灭亡。" : "");
    }
}
