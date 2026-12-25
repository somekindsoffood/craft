using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

internal static class GuildHunt
{
    internal static bool Private(MapWarband force) => force?.id?.StartsWith("guild-hunt-",StringComparison.Ordinal)==true;
    internal static string Name(GuildTarget kind) => kind switch {
        GuildTarget.Beast=>"荒野兽群", GuildTarget.Dragon=>"月龙卫队", GuildTarget.Champion=>"挑战骑士",
        GuildTarget.Raiders=>"边境劫掠队", GuildTarget.Vanguard=>"前锋营", GuildTarget.Army=>"远征军",
        _=>throw new ArgumentOutOfRangeException(nameof(kind))
    };

    // 用同阶满编裸装的中位战力作为统一标尺。战斗内仍读取双方真实的开战快照。
    private static readonly int[] median = new int[8];
    internal static int MinimumPower(int rank,int grade)
    {
        if (median[rank]==0)
        {
            var powers=UnitRegistry.Units.Where(u=>u.rank==rank)
                .Select(u=>u.EstimateFormationPower(u.maxFormationCount)).OrderBy(x=>x).ToArray();
            median[rank]=Math.Max(1,powers[powers.Length/2]);
        }
        return Math.Max(1,median[rank]*(30+15*grade)/100);
    }

    internal static MapWarband Create(GuildOffice g,GuildOrder t,Vector2Int tile,Random rng,List<WorldLocation> cities)
    {
        GuildTarget kind=t.spec.targetKind;
        var rivals=cities.Where(c=>g.lord!=null && g.lord.IsEnemy(c.ownerFactionId) &&
            FactionRegistry.Find(c.ownerFactionId)?.ActiveCity==true).OrderBy(c=>MapExploration.HexRange(c.tile,tile)).ToList();
        var rival=rivals.FirstOrDefault();
        var owner=rival==null ? null : FactionRegistry.Find(rival.ownerFactionId);
        string label=owner?.displayName ?? (g.lord==null ? "悬赏" : "流寇");
        string id="guild-hunt-"+Guid.NewGuid().ToString("N");
        // 仅借用旗色和兵种，不加入真实国家的外交、巡逻、驻防和经济系统。
        var flag=new Faction(id,label,owner?.color ?? new Color(.74f,.20f,.10f));
        flag.SetRelation(FactionRegistry.PlayerFactionId,FactionRelation.Enemy);
        var band=new MapWarband(id,flag,tile,label+" · "+Name(kind));
        UnitRace race=rival==null ? (UnitRace)rng.Next(3) : (UnitRace)rival.race;
        int count=1+(t.tier-1)/2+t.grade/2;
        string[] beasts={"dwarf_hound","elf_forest_wolf","human_royal_griffin","elf_unicorn","elf_moon_dragon"};
        for(int i=0;i<count;i++)
        {
            int rank=Math.Max(1,t.tier-(i==0 ? 0 : rng.Next(3)));
            GameUnit template;
            if (kind==GuildTarget.Beast || kind==GuildTarget.Dragon && i==0)
                template=UnitRegistry.Units.Where(u=>beasts.Contains(u.id) && u.rank<=rank)
                    .OrderByDescending(u=>u.rank).First();
            else
            {
                var list=UnitRegistry.Units.Where(u=>u.rank==rank && u.race==race).ToList();
                if (list.Count==0) list=UnitRegistry.Units.Where(u=>u.rank==rank).ToList();
                template=list[rng.Next(list.Count)];
            }
            var unit=UnitRegistry.CreateInstance(template.id);
            int percent=i==0 ? 100 : 45+10*t.grade;
            unit.formationCount=Mathf.Max(1,Mathf.CeilToInt(unit.maxFormationCount*percent/100f));
            band.TryAddUnit(unit);
        }
        if (kind is GuildTarget.Champion or GuildTarget.Vanguard or GuildTarget.Army)
            band.TryAddCharacter(CharacterRegistry.CreateRandomProfessionInstance(race,(t.tier+1)/2,rng,id+"-leader"));
        return band;
    }
}

public sealed partial class GamePlaceholder
{
    private bool SpawnGuildTarget(GuildOffice g,GuildOrder order)
    {
        if (DistrictMode)
        {
            var board=districtEvents.At(playerTeams.BaseCity);
            if(board==null || board.entries.Count>=50) return false;
            var e=NewDistrictIncident(order.spec.targetKind==GuildTarget.Beast ? DistrictKind.Beast:DistrictKind.Patrol,
                guilds.rng.Next(),order.tier,GuildOffice.Deadlines[order.grade]);
            e.elite=true;
            board.Add(e,guilds.rng);
            e.guards=order.spec.enemy=GuildHunt.Create(g,order,board.city.tile,guilds.rng,world.regionCities);
            e.guards.tile=new Vector2Int(e.column,e.row);
            e.name="悬赏 · "+e.guards.displayName;
            return true;
        }
        var from=activeTeam?.currentTile ?? playerTeams.BaseCity?.tile;
        if (!from.HasValue || !IsPassable(from.Value)) return false;
        var occupied=new HashSet<Vector2Int>(world.locations.Select(c=>c.tile));
        foreach(var a in mapWarbands) occupied.Add(a.tile);
        foreach(var p in playerTeams.Teams) occupied.Add(p.currentTile);
        foreach(var fight in battleEncounters) occupied.Add(fight.tile);
        // 沿可通行地块搜索，领主府优先本势力辖区。无空地不扣接取名额。
        var visited=new HashSet<Vector2Int>{from.Value};
        var queue=new Queue<(Vector2Int tile,int distance)>();
        queue.Enqueue((from.Value,0));
        var candidates=new List<Vector2Int>();
        var fallback=new List<Vector2Int>();
        while(queue.Count>0)
        {
            var (tile,distance)=queue.Dequeue();
            if(distance>0 && !occupied.Contains(tile))
            {
                int region=world.regionOwner?[tile.y*world.width+tile.x] ?? -1;
                bool local=g.lord==null || region>=0 && region<world.regionCities.Count &&
                    world.regionCities[region].ownerFactionId==g.lord.id;
                if(distance>=3 && local)
                {
                    candidates.Add(tile);
                    if(candidates.Count>=36) break;
                }
                else if(fallback.Count<48) fallback.Add(tile);
            }
            foreach(var dir in GetNeighborDirections(tile.x))
            {
                var next=tile+dir;
                if(IsPassable(next) && visited.Add(next)) queue.Enqueue((next,distance+1));
            }
        }
        if (candidates.Count==0) candidates=fallback;
        if (candidates.Count==0) return false;
        var pos=candidates[guilds.rng.Next(candidates.Count)];
        var enemy=GuildHunt.Create(g,order,pos,guilds.rng,world.regionCities);
        enemy.displayPosition=TileCenter(pos);
        order.spec.enemy=enemy;
        mapWarbands.Add(enemy);
        return true;
    }
}
