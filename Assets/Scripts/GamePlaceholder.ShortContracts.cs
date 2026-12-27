using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

public sealed partial class CampManager
{
    internal CampInstance CreateContractCamp(int region,int day,Func<Vector2Int,bool> reachable)
    {
        var origin=world.regionCities[region].tile;
        var cells=FindStartingSpawnCandidates(region);
        cells.Sort((a,b)=>NpcPolicy.Distance(a,origin).CompareTo(NpcPolicy.Distance(b,origin)));
        foreach (var tile in cells)
            if(reachable(tile) && CreateCamp(tile,region,day,1,contractCamp:true))
                return camps[camps.Count-1];
        return null;
    }
}

public sealed partial class GamePlaceholder
{
    private int ShortLimit => 1+(int)(fealty.Lord?.PlayerStanding ?? Standing.Stranger);
    private int LoanPrice(GameUnit unit)
    {
        int power=Fealty.Power(unit);
        return unit.rank<=2 && fealty.temporary.Has(ShortKind.Muster) ? (power*7+5)/10 : power;
    }

    private bool ReservedCamp(MapWarband army) => army?.camp!=null &&
        fealty.temporary.active.Exists(c=>c.camp==army.camp && !c.Completed);

    private CampInstance ShortCamp(int day,int length)
    {
        if (DistrictMode)
        {
            var agenda=districtEvents.At(playerTeams.BaseCity);
            if(agenda==null || agenda.entries.Count>=50) return null;
            var rng=new Random(unchecked(settings.seed^day*1187));
            var target=NewDistrictIncident(DistrictKind.Camp,rng.Next(),1,length);
            target.guards=BuildDistrictGuards(target,agenda.city,rng);
            target.name="契约 · "+target.name;
            agenda.Add(target,rng);
            return target.guards.camp;
        }
        int today=Math.Max(0,day-Mathf.FloorToInt(previousBuildingDays));
        var home=playerTeams.BaseCity;
        var cities=world.regionCities.Where(OwnLord).OrderBy(c=>c==home?0:1);
        foreach(var city in cities)
        {
            var region=world.regionCities.IndexOf(city);
            bool Reachable(Vector2Int p)=>FindPath(home?.tile ?? city.tile,p)?.Count>0;
            var camp=campManager.Camps.Where(c=>c.regionIndex==region && !c.isElite &&
                    c.definition.rank<=2 && !c.isEngaged && c.ExpiresDay>today+Fealty.Period &&
                    !ReservedCamp(c.warband) && mapWarbands.Contains(c.warband))
                .OrderBy(c=>NpcPolicy.Distance(city.tile,c.warband.tile)).FirstOrDefault(c=>Reachable(c.warband.tile))
                ?? campManager.CreateContractCamp(region,today,Reachable);
            if (camp==null) continue;
            exploration?.Reveal(camp.warband.tile,0,PaintFogTile);
            return camp;
        }
        return null;
    }

    private bool SignShort(WorldLocation city,ShortContract job)
    {
        if (!OwnLord(city) || city!=cityInterfaceLocation || !IsPlayerAtLocation(city)) return false;
        var board=fealty.temporary;
        board.Refresh(BuildingDay,settings.seed,SupplyPriority,DistrictMode);
        if(!board.offers.Contains(job) || board.active.Count>=ShortLimit || board.Has(job.kind)) return false;
        if(job.kind==ShortKind.Camp && (job.camp=ShortCamp(BuildingDay,job.Length))==null)
        {
            oathMessage="未找到可抵达的低阶营地，未占用契约名额。";
            return false;
        }
        board.offers.Remove(job);
        board.active.Add(job);
        job.start=BuildingDay;
        job.period=1;
        oathMessage=$"已签署{job.Title}契约，第 {job.Deadline} 回合末首次结算。";
        return true;
    }

    private void SettleShortTerms(int day,List<string> reports)
    {
        var board=fealty.temporary;
        foreach(var job in board.active.ToArray())
        {
            // 入账天数只随日结推进。达标不提前终止、重复载入同一天也不重复发放。
            if(day<=job.start+(job.period-1)*job.Length+job.paidDays) continue;
            job.paidDays++;
            fealty.Credit+=job.Income;
            if(day<job.Deadline)
            {
                if(day==job.Deadline-2 && !job.Completed)
                    AlertPlayer($"{job.Title}契约还有 2 天到期，未达标将扣回本期已发贡献点的 150%。");
                continue;
            }
            oathMessage=null;
            int issued=IssueToLord(job.delivery);
            string line=$"{job.Title}第{job.period}期 +{job.Collected}";
            if(job.Completed) line+=" · 已履约";
            else
            {
                int loss=job.Done==0?15:job.Done*2<job.Goal?10:job.Done*5<job.Goal*4?5:0;
                fealty.Credit-=job.Fine;
                int lost=fealty.Lord.LoseReputation(loss);
                line+=$" · 未完成，扣 {job.Fine} 贡献点、{lost} 声望";
            }
            if(issued>0) line+=$" · 配发 {issued} 件";
            if(job.period==job.Periods) board.active.Remove(job);
            else
            {
                job.period++;
                job.Generate(new Random(unchecked(settings.seed^day*389^(int)job.kind*941)),SupplyPriority);
                if(job.kind==ShortKind.Camp && (job.camp=ShortCamp(day,job.Length))==null)
                {
                    board.active.Remove(job);
                    line+=" · 无可达营地，免除下期";
                }
            }
            reports.Add(line);
        }
    }

    private void FinishShortGoal(ShortContract job)
    {
        if(job.Completed || job.Done<job.Goal || !fealty.temporary.active.Contains(job)) return;
        var rng=new Random(unchecked(settings.seed ^ job.Deadline*3259 ^ (int)job.kind*73));
        var rewards=new List<string>();
        void Give(GameItem item,int n)
        {
            inventory.Receive(item.ToInventoryItem(n));
            rewards.Add(item.displayName+" ×"+n);
        }
        var stock=ItemRegistry.Definitions;
        switch(job.kind)
        {
            case ShortKind.Militia:
                foreach(var d in stock.Where(d=>d.rank==1 && CitySupply.Basic(d.type)).OrderBy(_=>rng.Next()).Take(3))
                {
                    var m=d.CreateInstance();m.SetQuality(ItemQuality.Normal);Give(m,20);
                }
                break;
            case ShortKind.Uniform: Give(ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId),5); break;
            case ShortKind.Trial:
                var recipe=EquipmentRegistry.Definitions.Where(d=>d.rank==2 && d.materialRequirements.Count>0 &&
                    !inventory.Blueprints.HasBlueprint(d.id)).OrderBy(_=>rng.Next()).FirstOrDefault();
                if(recipe==null) Give(ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId),10);
                else {inventory.Blueprints.Grant(recipe.id);rewards.Add(recipe.displayName+"图纸");}
                break;
            case ShortKind.Mine: Give(CitySupply.Pick(ItemType.RawGem,1,rng),1);break;
            case ShortKind.Hunt:
                var animal=stock.Where(d=>d.rank==1 && ShortContract.Animal(d.type)).OrderBy(_=>rng.Next()).First().CreateInstance();
                animal.SetQuality(ItemQuality.Fine);Give(animal,30);break;
            case ShortKind.Levy:
            case ShortKind.Camp:
                var chest=TreasureChest.Create(rng.Next(3),ChestSize.Small,job.kind==ShortKind.Levy?2:rng.Next(1,3),rng);
                rewards.Add(TreasureChest.Award(inventory,chest,craftBlessing,rng));break;
        }
        int rep=fealty.Lord.GainReputation(ShortContract.Terms[(int)job.kind].standing);
        rewards.Add("声望 +"+rep);
        job.receipt=string.Join("、",rewards);
        AlertPlayer($"{job.Title}本期完成，获得{job.receipt}。贡献点继续按日结算。");
    }

    private int SubmitLevy(WorldLocation city,ShortContract job,int index)
    {
        if(pendingPactDay>0 ? !CanSupplyAtHandoff(job.delivery,job) :
            !OwnLord(city) || city!=cityInterfaceLocation || !IsPlayerAtLocation(city)) return 0;
        if(!fealty.temporary.active.Contains(job) || Today>job.Deadline ||
            job.kind!=ShortKind.Levy || job.Completed || index<0 || index>=2) return 0;
        int sent=0;
        foreach(var item in SupplyBag.GetItems().Where(x=>x.item?.definitionId==job.materials[index] &&
            x.item.quality>=ItemQuality.Normal).OrderBy(x=>x.item.quality))
        {
            int n=Math.Min(item.quantity,50-job.submitted[index]);
            if(n<=0) break;
            if(!SupplyBag.TryRemoveItemQuantity(item,n)) continue;
            job.submitted[index]+=n;
            sent+=n;
        }
        FinishShortGoal(job);
        return sent;
    }

    private void ShortGather(WorldLocation location,GatheringResult result)
    {
        if(!result.success || fealty.temporary.active.Count==0) return;
        var p=location.tile;
        int region=DistrictMode ? world.regionCities.IndexOf(playerTeams.BaseCity) : world.regionOwner[p.y*world.width+p.x];
        bool local=region>=0 && region<world.regionCities.Count && OwnLord(world.regionCities[region]);
        foreach(var job in fealty.temporary.active)
        {
            if(job.kind!=ShortKind.Mine && job.kind!=ShortKind.Hunt) continue;
            bool mine=job.kind==ShortKind.Mine;
            foreach(var stack in result.drops)
            {
                var def=ItemRegistry.Find(stack.definitionId);
                if(stack.quantity<=0 || def==null || !(mine?ShortContract.Ore(def.type):ShortContract.Animal(def.type)))continue;
                if(mine && local)
                {
                    int extra=stack.quantity/5+(gatheringRandom.Next(5)<stack.quantity%5?1:0);
                    int value=extra*(stack.totalValue/stack.quantity);
                    stack.quantity+=extra;
                    stack.totalValue+=value;
                    result.totalQuantity+=extra;
                    result.totalValue+=value;
                    if(extra>0) result.message+=$" 开拓增产 {stack.displayName} ×{extra}。";
                }
                job.harvested=Math.Min(mine?60:30,job.harvested+stack.quantity);
            }
            FinishShortGoal(job);
        }
    }

    private BattleLoot.ContractBonus ShortVictory(MapWarband source,CampInstance camp,DistrictIncident incident=null)
    {
        if((source==null && camp==null) || fealty.temporary.active.Count==0) return BattleLoot.ContractBonus.None;
        bool wild=source?.faction==FactionRegistry.Wild || camp!=null;
        bool beast=incident!=null ? incident.kind==DistrictKind.Beast : source?.huntOrigin!=null || (source!=null && !source.isCamp &&
            (wild || GuildHunt.Private(source)) && source.Members.Any() &&
            source.Members.All(AdventureSite.IsHuntBeast));
        var bonus=BattleLoot.ContractBonus.None;
        foreach(var c in fealty.temporary.active)
        {
            if(c.kind==ShortKind.Camp && camp!=null)
            {
                bonus=BattleLoot.ContractBonus.Camp;
                if(c.camp==camp) c.victories=1;
            }
            else if(c.kind==ShortKind.Hunt && beast)
            {
                bonus=BattleLoot.ContractBonus.Hunt;
                c.victories=Math.Min(2,c.victories+1);
            }
            else if(c.kind==ShortKind.Muster && (wild||beast)) c.victories=Math.Min(2,c.victories+1);
            else continue;
            FinishShortGoal(c);
        }
        return bonus;
    }
}
