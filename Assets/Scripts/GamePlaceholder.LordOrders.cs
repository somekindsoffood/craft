using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using D=DistrictKind;
using K=LordKind;
using G=LordGoal;
using Q=EquipmentQuality;
using Rng=System.Random;

public sealed partial class GamePlaceholder
{
    private string LordBlocked(MissionInstance m)
    {
        var j=m.commission;
        if(m.publisher!=playerTeams.BaseCity || m.publisher.ownerFactionId!=j.issuer) return "领主已变更";
        if(missionManager.HasVoluntaryOrder)return "请先结算当前领主委托";
        if(missionManager.nextLordAccept>BuildingDay)return $"第 {missionManager.nextLordAccept+1} 回合可接新委托";
        if(j.stars>2+(int)LocationFaction(m.publisher).PlayerStanding)return "势力声望不足";
        var board=districtEvents.At(m.publisher);
        if(j.operation!=null && (LordSupport(j.operation)!=null || !ValidOrder(board,j.operation) || !board.orders.Contains(j.operation) ||
           ledger.aid.Any(a=>a.order==j.operation)))return "驻军行动已锁定";
        if(j.needs.Where(n=>n.goal is G.击败 or G.采集).Sum(n=>n.goal==G.采集?1:n.amount)+board.entries.Count>50)
            return "领地没有足够的空位";
        if(!CanRearm(m))return "驻军编制已变更";
        return null;
    }

    private bool CanRearm(MissionInstance m)
    {
        if(m.commission.kind!=K.城防换装)return true;
        var guard=CityGuard(m.publisher);
        return m.commission.needs.GroupBy(n=>(n.troop,n.slot)).All(a=>
            guard?.Members.Contains(a.Key.troop)==true && a.Key.troop.IsAlive &&
            a.Key.troop.equipmentSlots[a.Key.slot].Remaining(a.Key.troop.formationCount)>=a.Sum(n=>n.amount));
    }

    private bool AcceptHallMission(MissionInstance m)
    {
        if(m?.commission is not LordCommission j)return m!=null && !m.IsDistrict && missionManager.Accept(m);
        if(LordBlocked(m)!=null || !missionManager.Accept(m))return false;
        m.expiresDay=j.Deadline(BuildingDay);
        var board=districtEvents.At(m.publisher);
        var rng=new Rng(j.seed);
        foreach(var n in j.needs)
        {
            if(n.goal==G.采集)
            {
                int before=board.entries.Count;
                AddDistrictResource(board,ProceduralWorldGenerator.Plots(world,board.city).ToList(),m.rank,rng);
                if(board.entries.Count==before){EndLordOrder(m,true);return false;}
                var e=board.entries.Last();
                e.name="开拓 · "+e.name;
                e.Node.maxReserve=e.Node.remainingReserve=Math.Max(e.Node.maxReserve,n.amount);
                e.guarded=true;e.guardGrade=Math.Max(1,e.guardGrade);
                e.guards??=BuildDistrictGuards(e,board.city,rng);
                n.id=e.CommissionKey;n.name=e.name+$" · 上交 {35+5*j.stars}%";
                j.targets.Add(e);
            }
            if(n.goal!=G.击败)continue;
            for(int k=0;k<n.amount;k++)
            {
                bool camp=n.name.Contains("营地"),boss=j.kind==K.讨伐强敌;
                var e=NewDistrictIncident(camp?D.Camp:D.Patrol,rng.Next(),m.rank,j.Days);
                e.elite=boss?j.stars>=3:n.name.Contains("精英");
                e.name=boss?"悬赏敌军":n.name;
                e.guards=BuildDistrictGuards(e,board.city,rng);
                if(boss)ScaleLordArmy(e,j,rng);
                e.name="委托 · "+(boss?"悬赏敌军":n.name);
                board.Add(e,rng);j.targets.Add(e);
            }
        }
        foreach(var e in j.targets){ e.commissionIssued=true;e.until=Math.Max(e.until,m.expiresDay+2); }
        return true;
    }

    private void ScaleLordArmy(DistrictIncident e,LordCommission job,Rng rng)
    {
        var army=e.guards;
        while(army.Characters.Count<job.stars-2)
        {
            var h=CharacterRegistry.CreateRandomProfessionInstance((UnitRace)rng.Next(3),
                Mathf.Clamp((e.rank+1)/2,1,4),rng,army.id+"_extra"+army.Characters.Count);
            if(h==null || !army.TryAddCharacter(h))break;
        }
        FitBountyFormations(army,job.referencePower,rng);
        job.needs[0].name=$"悬赏敌军 · 实际战力 {NpcPolicy.Power(army):N0}";
    }

    // 按满编战力决定所需队数，再按比例分配兵力。英雄先占预算，避免末尾堆积单人队。
    private static void FitBountyFormations(MapWarband army,int target,Rng rng)
    {
        if(army.Members.Count==0) return;
        long budget=Math.Max(0L,(long)target-army.Characters.Sum(h=>(long)h.CombatPower));
        long Full(GameUnit u)=>u.EstimateFormationPower(u.maxFormationCount);
        int Minimum(GameUnit u)=>Math.Min(2,u.maxFormationCount);
        long capacity=army.Members.Sum(Full);
        int templates=army.Members.Count;
        while(capacity<budget && army.FreeCombatSlots>0)
        {
            var extra=army.Members[rng.Next(templates)].Copy();
            if(!army.TryAddUnit(extra)) break;
            capacity+=Full(extra);
        }
        long reserve=army.Members.Sum(u=>(long)u.EstimateFormationPower(Minimum(u)));
        while(army.Members.Count>1)
        {
            int last=army.Members.Count-1;
            var unit=army.Members[last];
            long full=Full(unit);
            if(capacity-full<budget && reserve<=budget) break;
            capacity-=full;
            reserve-=unit.EstimateFormationPower(Minimum(unit));
            army.RemoveUnitAt(last);
        }
        foreach(var unit in army.Members)
        {
            int min=Minimum(unit);
            reserve-=unit.EstimateFormationPower(min);
            long full=Full(unit);
            long share=Math.Min(budget-reserve,budget*full/Math.Max(1,capacity));
            int best=army.Members.Count==1 ? 1 : min;
            int power=unit.EstimateFormationPower(best);
            for(int n=best+1;n<=unit.maxFormationCount;n++)
            {
                int value=unit.EstimateFormationPower(n);
                if(Math.Abs(share-value)<Math.Abs(share-power)) { best=n; power=value; }
                if(value>=share) break;
            }
            unit.formationCount=best;
            budget=Math.Max(0,budget-power);
            capacity-=full;
        }
    }

    private void AdvanceLordMission(DistrictIncident e,MissionType type,GatheringResult result=null)
    {
        var m=LordAssignment(e);
        if(m==null || m.type!=type)return;
        var j=m.commission;
        if(type==MissionType.DistrictHarvest)
        {
            var n=j.needs.FirstOrDefault(x=>x.id==e.CommissionKey);
            if(n==null || n.Left<=0 || result==null)return;
            int percent=35+5*j.stars;
            int prior=n.done;
            n.done+=Math.Min(n.Left,result.totalQuantity);
            int due=(n.done*percent+99)/100-(prior*percent+99)/100;
            foreach(var d in result.drops)
            {
                if(due<=0)break;
                int take=Math.Min(due,d.quantity);
                var item=ItemRegistry.CreateInstance(d.definitionId);
                item.SetQuality(d.quality);
                j.submitted.Add(item.ToInventoryItem(take));
                d.quantity-=take; due-=take;
            }
            result.drops.RemoveAll(d=>d.quantity==0);
        }
        else
        {
            string label=(e.elite?"精英":"普通")+(e.kind==D.Camp?"营地":"巡逻队");
            var n=j.needs.Find(x=>x.Left>0 && (j.kind==K.讨伐强敌 || x.name==label));
            if(n==null)return;
            n.done++;
            j.targets.Remove(e);
        }
        FinishLordStep(m);
    }

    private void ResolveLordSupport(DistrictOrder order,bool victory,CityAid participant=null,bool fought=true)
    {
        var m=LordSupport(order);
        if(m==null)return;
        var j=m.commission;
        order.goal.commissionIssued=false;
        if(!fought){EndLordOrder(m,true);return;}
        if(participant==null || participant!=j.escort) j.RecordPower(0);
        if(j.Finished<j.Required){ EndLordOrder(m,false); return; }
        j.resolved=true;
        j.failedBattle=!victory;
        FinishLordStep(m);
    }

    private void SupportLordBonus(DistrictOrder order,BattleSystem battle)
    {
        var j=LordSupport(order)?.commission;
        if(j==null)return;
        int supplies=j.needs.Where(n=>n.goal is G.军饷 or G.装备).Sum(n=>n.Earned);
        if(supplies>0) ScaleSupport(battle,BattleTeam.Left,1f+.025f*supplies);
    }

    private void FinishLordStep(MissionInstance m)
    {
        var j=m.commission;
        if(j.Finished>=j.Required && j.kind==K.城防换装)
        {
            if(!CanRearm(m)){ EndLordOrder(m,true);return; }
            foreach(var n in j.needs)
            {
                var slot=n.troop.equipmentSlots[n.slot];
                foreach(var item in n.gear)slot.AddEquipmentStack(item,1,n.troop.formationCount);
            }
        }
        j.Update(m);
        if(!m.IsComplete)return;
        j.submitted.Clear();
        foreach(var n in j.needs)n.gear.Clear();
        AlertPlayer("领主委托已完成，可回大厅领取奖励。");
    }

    private static bool LordItem(LordNeed n,InventoryItem x,Q cap,bool protect)
    {
        if(n.goal==G.装备)
            return n.Matches(x.equipment) && x.equipment.quality<=cap &&
                (!protect || !EquipmentSalvage.Modified(x.equipment) && x.equipment.socketedGems.Count==0 && x.equipment.socketedRunes.Count==0);
        return x.item!=null && (n.goal switch{
            G.物资=>x.item.definitionId==n.id,G.符文=>x.item.type==ItemType.ManaShard,G.宝石=>x.item.type==ItemType.Gem,_=>false});
    }

    private bool ValidReinforcements(LordCommission j,DistrictOrder force,bool checkAssignments)
    {
        if(force==null || !j.Staged || j.operation is not DistrictOrder o ||
            force.heroes.Count+o.heroes.Count>WarbandLimits.Heroes ||
            force.units.Count+force.heroes.Count+o.units.Count+o.heroes.Count>WarbandLimits.Combat ||
            force.heroes.Distinct().Count()!=force.heroes.Count || force.units.Distinct().Count()!=force.units.Count)
            return false;
        var prior=j.escort?.contingent;
        if(prior!=null && (!prior.heroes.All(force.heroes.Contains) || !prior.units.All(force.units.Contains)))return false;
        var g=playerTeams.Base;
        return force.heroes.All(h=>h!=null && g.Characters.Members.Contains(h) && h.CanFight &&
                (!checkAssignments || prior?.heroes.Contains(h)==true || !AssignedHero(h))) &&
            force.units.All(u=>u!=null && g.Units.Members.Contains(u) && ReadyUnit(u) &&
                (!checkAssignments || prior?.units.Contains(u)==true || !AssignedUnit(u))) &&
            force.Power>=(checkAssignments ? j.PowerNeed.Next : j.PowerNeed.stageSize);
    }

    private bool SendReinforcements(MissionInstance m,DistrictOrder force)
    {
        var j=m.commission;
        var o=j.operation;
        if(!missionManager.IsAccepted(m) || m.IsComplete || j.PowerNeed is not {Left:>0} || m.expiresDay<BuildingDay ||
            m.publisher.ownerFactionId!=j.issuer || j.summons && !CanSummon(m.publisher) || !AidAvailable(o) ||
            playerTeams.Base.encounter!=null || ledger.aid.Any(a=>a.order==o && a!=j.escort) ||
            !ValidReinforcements(j,force,true)) return false;
        if(j.escort==null)
        {
            j.escort=new CityAid{order=o,kind=AidKind.Attack,pledgedDay=Today};
            ledger.aid.Add(j.escort);
        }
        j.escort.contingent=new DistrictOrder {goal=o.goal,heroes=force.heroes.ToList(),units=force.units.ToList()};
        foreach(var h in force.heroes) MarkDeployed(h);
        j.RecordPower(force.Power);
        FinishLordStep(m);
        return true;
    }

    private bool CanHandLord(MissionInstance m,LordNeed n)
    {
        return m?.commission is LordCommission j && missionManager.IsAccepted(m) && !m.IsComplete &&
            j.needs.Contains(n) && n.Left>0 && m.expiresDay>=BuildingDay && m.publisher.ownerFactionId==j.issuer &&
            CanRearm(m) && (j.operation==null || AidAvailable(j.operation) && (!j.summons || CanSummon(m.publisher)));
    }

    private bool HandLord(MissionInstance m,LordNeed n,Q cap,bool protect,
        IReadOnlyDictionary<InventoryItem,int> selected=null)
    {
        if(!CanHandLord(m,n))return false;
        var j=m.commission;
        int before=n.done, target=n.Next;
        // 手选时先校验整批。物品变化则整批退回选择，不能拿其他库存补齐。
        if(selected!=null)
        {
            if(!n.ItemDelivery || selected.Count==0)return false;
            int remaining=n.Due;
            foreach(var pair in selected)
            {
                var item=pair.Key;
                if(!inventory.ContainsItem(item) || !LordItem(n,item,cap,protect) ||
                    pair.Value<=0 || pair.Value>remaining || pair.Value>item.quantity ||
                    item.equipment!=null && pair.Value!=1)return false;
                remaining-=pair.Value;
            }
        }
        if(n.goal==G.军饷)
        {
            if(gold<n.Due)return false;
            gold-=n.Due;
            n.done=target;
        }
        else if(n.ItemDelivery)
        {
            var items=selected?.Keys ?? inventory.GetItems().Where(x=>LordItem(n,x,cap,protect))
                .OrderBy(x=>x.equipment==null?(int)x.item.quality:(int)x.equipment.quality)
                .ThenBy(x=>x.equipment?.SalePrice??x.item.value).ToList();
            foreach(var x in items)
            {
                int take=selected!=null?selected[x]:Math.Min(target-n.done,x.quantity);
                var held=x.equipment!=null ? x.equipment.ToInventoryItem() : x.item.Copy().ToInventoryItem(take);
                if(!inventory.TryRemoveItemQuantity(x,take))continue;
                if(x.equipment!=null)n.gear.Add(x.equipment);
                j.submitted.Add(held);n.done+=take;
                if(n.done==target)break;
            }
        }
        if(before==n.done)return false;
        FinishLordStep(m);return true;
    }

    private void EndLordOrder(MissionInstance m,bool invalid,bool abandoned=false)
    {
        var j=m.commission;
        if(m.IsComplete || !missionManager.IsAccepted(m) || abandoned && j.summons)return;
        if(j.escort!=null)ReturnAid(j.escort);
        if(invalid)
        {
            foreach(var item in j.submitted)inventory.Receive(item);
            int cash=j.needs.Where(n=>n.goal==G.军饷).Sum(n=>n.done);
            if(cash>0)EarnGold(cash);
        }
        int penalty=invalid?0:Mathf.CeilToInt((abandoned?new[]{3,5,10,15,25}:new[]{5,10,18,30,45})[j.stars-1]*
            (1-Math.Min(1f,j.needs.Sum(n=>n.done/(float)(n.stageSize>0?n.stageSize:n.amount))/j.Required)));
        if(penalty>0)FactionRegistry.Find(j.issuer)?.LoseReputation(penalty);
        foreach(var e in j.targets)
        {
            e.commissionIssued=false;
            if(e.owner==Claim.Free && e.dispatch==null && e.encounter==null && j.operation==null)e.done=true;
        }
        missionManager.WithdrawOrder(m);
        if(!j.summons)missionManager.nextLordAccept=BuildingDay+3;
        missionNotice=j.summons ? invalid?"强制战役支援已撤销，退还交付且不扣声望":$"未完成强制支援，声望 −{penalty}" :
            invalid?"目标失效，已退回提交物资及军饷":$"委托结束，声望 −{penalty}";
        AlertPlayer(missionNotice);
    }

    private void ClaimLordOrder(MissionInstance m)
    {
        var j=m.commission;
        if(!m.IsComplete || j.claimed || missionManager.IsAccepted(m))return;
        j.claimed=true;
        CraftAudio.Play(Cue.CommissionReward);
        CommissionPaid(j.kind==K.战役支援?0:m.reward.gold);
        var lord=FactionRegistry.Find(j.issuer);
        if(m.reward.gold>0 && j.kind!=K.战役支援) EarnGold(m.reward.gold);
        lord?.GainReputation(m.reward.reputation);
        var office=guilds.Lord(lord);
        if(office!=null){office.credit+=j.Credit;office.Promote(inventory);}
        var labels=new List<string>();
        foreach(var p in j.prizes.Where(j.Eligible))
        {
            var x=p.item;
            if(x==null){labels.Add(WorkshopLoot.GrantPart(inventory,ForgePart.Get(p.part)));continue;}
            if(BlueprintOffer.Find(x.item?.definitionId) is BlueprintOffer plan)
            {
                if(inventory.Blueprints.HasBlueprint(plan.id)){labels.Add(WorkshopLoot.Scrolls(inventory,10));continue;}
                inventory.Blueprints.Grant(plan.id,x.quantity);
            }
            else if(TreasureChest.IsChest(x.item?.definitionId))
            {
                labels.Add(TreasureChest.Award(inventory,x,craftBlessing));continue;
            }
            else inventory.Receive(x);
            labels.Add(p.Label);
        }
        m.reward.extraSummary=$"领主府贡献 +{j.Credit}　"+string.Join("、",labels);
    }
}
