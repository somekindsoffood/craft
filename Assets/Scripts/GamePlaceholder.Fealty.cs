using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private Fealty fealty = new();
    private Faction PlayerBanner => fealty.Lord ?? FactionRegistry.Player;
    private bool AtLord(WorldLocation city) => city != null && city == playerTeams.BaseCity &&
        LocationFaction(city)?.ActiveCity == true && playerTeams.AtBase(activeTeam);
    private bool OwnLord(WorldLocation city) => fealty.Lord?.ActiveCity == true &&
        LocationFaction(city)==fealty.Lord && city?.IsSettlement==true;

    private void RefreshPactRelations()
    {
        var lord = fealty.Lord;
        foreach (var faction in FactionRegistry.Factions)
        {
            if (!faction.isCityFaction) continue;
            var relation = lord != null && faction.ActiveCity ? lord.GetRelation(faction.id) : FactionRelation.Neutral;
            faction.SetRelation(FactionRegistry.PlayerFactionId,relation);
            FactionRegistry.Player.SetRelation(faction.id,relation);
        }
    }

    private bool SwearOath(WorldLocation city)
    {
        if (fealty.realm != null || fealty.loans.Count != 0 || !AtLord(city) || Fealty.Pool(city.race).Count < 2) return false;
        var lord = LocationFaction(city);
        if (battleEncounters.Any(e=>e.SourceWarband?.faction==lord && !e.finished)) return false;
        fealty.realm = lord.id;
        fealty.race = city.race;
        fealty.ResetTerms();
        fealty.statement = null;
        fealty.Credit += fealty.signed.Contains(lord.id) ? 0 : Fealty.InitialInfluence;
        if (!fealty.signed.Contains(lord.id)) fealty.signed.Add(lord.id);
        lord.GainReputation(Fealty.JoinReputation);
        fealty.Open(0,BuildingDay,settings.seed);
        RefreshPactRelations();
        return true;
    }

    private void EndOath(bool penalize, bool defaulted=false)
    {
        if (fealty.realm == null) return;
        foreach(var m in missionManager.Accepted.Where(x=>x.IsSummons && !x.IsComplete).ToArray())
            EndLordOrder(m,true);
        if (penalize) fealty.Lord?.LoseReputation(Fealty.LeaveReputation);
        foreach (var loan in fealty.loans) loan.recalled = true;
        fealty.ResetTerms();
        fealty.realm = null;
        confirmOath=false;
        oathMessage=null;
        fealty.remainder = 0;
        RefreshPactRelations();
        SettleReturns();
        string end = defaulted ? "贡献点已达 −100 或更低，契约解除，扣除声望并强制归还租兵。" :
            penalize ? "已解除效忠，收回征用编队。" : "效忠势力已灭亡，契约终止。";
        fealty.statement = defaulted ? fealty.statement+"  "+end : end;
        AlertPlayer(fealty.statement);
    }

    private bool CanReceiveLoan(WorldLocation city, PlayerTeam team) =>
        team != null && playerTeams.Teams.Contains(team) && team.encounter==null && !team.isMoving &&
        (city==playerTeams.BaseCity ? playerTeams.AtBase(team) : !team.IsBase && team.currentTile==city.tile) &&
        (team.IsBase || team.CombatCount < team.CombatCapacity);

    private bool SuppliesFrom(MapWarband force) => force != null && force.faction == fealty.Lord &&
        force.homeLocation?.IsSettlement == true && (force.isFieldArmy || force.isGarrison) && !force.isPatrolSquad;

    // 贡献征兵与训练场共享兵种解锁，独立于金币招募名额和 NPC 的实际兵牌。
    private GameUnit RecruitWithCredit(WorldLocation city, string buildingId, PlayerTeam recipient)
    {
        if (!OwnLord(city) || !IsPlayerAtLocation(city) || !CanReceiveLoan(city, recipient) ||
            fealty.loans.Any(l => l.recalled)) return null;
        var plan = RecruitmentBuildingRegistry.Find(buildingId);
        if (plan == null || plan.race != city.race || !plan.IsBuilt(GetOrCreateCityBuildingSystem(city))) return null;
        var unit = UnitRegistry.CreateInstance(plan.unitId);
        if (unit == null) return null;
        int price = LoanPrice(unit);
        if (price < 1 || price > fealty.Credit) return null;
        unit.PlayerFormationKey = "loan:" + Guid.NewGuid().ToString("N");
        if (!recipient.Units.AddUnit(unit)) return null;
        fealty.Credit -= price;
        fealty.loans.Add(new Fealty.Loan { unit=unit, power=price, originalCount=unit.TotalUnitCount, realm=fealty.realm });
        PracticeAction(PracticeEvent.Borrow);
        return unit;
    }

    private PlayerTeam Holder(Fealty.Loan loan) =>
        playerTeams.Teams.FirstOrDefault(t=>t.Units.Members.Contains(loan.unit));

    // 只有旧存档中从领主军队借出的兵牌有来源部队，需要将幸存者归队。
    private void SettleReturns()
    {
        for (int i=fealty.loans.Count-1; i>=0; i--)
        {
            var loan = fealty.loans[i];
            if (!loan.recalled && loan.unit.TotalUnitCount > 0) continue;
            var holder = Holder(loan);
            if (holder?.encounter != null) continue; // 等战损写回后返还幸存者
            if(DistrictMode && districtEvents.At(playerTeams.BaseCity) is CityAgenda board)
                foreach(var e in board.entries)
                    if(e.dispatch?.units.Contains(loan.unit)==true) CancelDispatch(board,e,"租兵归还");
            ReleaseRecalledSupport(loan.unit);
            fealty.loans.RemoveAt(i);
            if (holder == null || !holder.Units.Remove(loan.unit)) continue;
            loan.unit.PlayerFormationKey = null;
            if (!string.IsNullOrEmpty(loan.origin) && loan.unit.TotalUnitCount > 0) fealty.reserves.Add(loan);
            if (!holder.IsBase && !holder.IsDeployed)
            {
                holder.CancelMovement();
                holder.StopGathering();
                // 最后一张兵牌被召回时沿用空队复位规则。溢出物资仍留在队伍背包。
                holder.currentTile = playerTeams.Base.currentTile;
                holder.displayPos = playerTeams.Base.displayPos;
                if (holder==activeTeam)
                    activeTeam = playerTeams.Teams.FirstOrDefault(t=>t.IsDeployed) ?? playerTeams.Base;
            }
            if (holder==upperTeam || holder==lowerTeam) ResetTeamCards();
        }
        for (int i=fealty.reserves.Count-1;i>=0;i--)
        {
            var loan = fealty.reserves[i];
            if (FactionRegistry.Find(loan.realm)?.ActiveCity == true)
            {
                var home = mapWarbands.Where(a=>a.faction?.id==loan.realm && a.homeLocation?.IsSettlement==true &&
                        (a.isGarrison || a.isFieldArmy) && a.FreeCombatSlots>0)
                    .OrderBy(a=>a.id==loan.origin ? 0 : a.isGarrison ? 1 : 2).FirstOrDefault();
                if (home==null || !home.TryAddUnit(loan.unit)) continue;
            }
            fealty.reserves.RemoveAt(i);
        }
    }

    private int SupplyPriority(EquipmentDefinition def)
    {
        if (!inventory.Blueprints.HasBlueprint(def.id)) return 0;
        return BlacksmithWorkshopSystem.WorkerMeetsRequirements(BlueprintSkills(def),def) ? 2 : 1;
    }

    private string SigningRequirement(int next)
    {
        if (fealty.realm==null) return $"请先签署{Fealty.Titles[0]}。";
        if (next<1 || next>2 || fealty.Find(next)!=null) return "不可重复签署。";
        int needed=next==1 ? 1 : 3;
        int completed=fealty.Completed(next-1)+(fealty.Find(next-1)?.Fulfilled==true ? 1 : 0);
        if (completed<needed) return $"需完整履行{Fealty.Titles[next-1]}，当前 {completed}/{needed} 期。";
        int reputation=next==1 ? 50 : 200;
        if (fealty.Lord.PlayerReputation<reputation) return $"势力声望 {fealty.Lord.PlayerReputation}/{reputation}。";
        if (next==1)
            return EquipmentRegistry.Definitions.Any(d=>d.rank==2 && inventory.Blueprints.HasBlueprint(d.id))
                ? null : "需学会至少一张二阶装备图纸。";
        for (int rank=3;rank<=4;rank++)
            if (!EquipmentRegistry.Definitions.Any(d=>d.rank==rank && SupplyPriority(d)==2))
                return $"缺少 {rank} 阶制造能力，请学习图纸并指派合格工匠。";
        return null;
    }

    private bool SignContract(WorldLocation city,int tier)
    {
        if (!OwnLord(city) || !IsPlayerAtLocation(city) || SigningRequirement(tier)!=null) return false;
        return fealty.Open(tier,BuildingDay,settings.seed,SupplyPriority)!=null;
    }

    private bool ClaimBenefit(WorldLocation city,Fealty.Benefit benefit,Fealty.Package choice)
    {
        if (!OwnLord(city) || city!=cityInterfaceLocation || !IsPlayerAtLocation(city) || benefit==null ||
            !benefit.choices.Contains(choice) || !fealty.career.benefits.Remove(benefit)) return false;
        var bag=SupplyBag;
        foreach(var item in choice.items)
        {
            if (TreasureChest.IsChest(item.item?.definitionId)) TreasureChest.Award(bag,item,craftBlessing);
            else bag.Receive(item);
        }
        return true;
    }

    private void TickFealty(int day)
    {
        SettleReturns();
        if (fealty.realm == null) return;
        var lord = fealty.Lord;
        if (lord?.ActiveCity!=true) { EndOath(false); return; }
        fealty.SettleDailyIncome();
        var reports=new List<string>();
        SettleShortTerms(day,reports);
        // 同日到期的契约全部结算，再按总余额判断召回或解约。租兵只扣一次。
        foreach(var current in fealty.Contracts.ToArray())
        {
            if(day<current.deadline)
            {
                if (day==current.deadline-2 && !current.Fulfilled)
                    AlertPlayer($"{current.Title}还有 2 天到期，请前往领主大厅交付。");
                continue;
            }
            oathMessage=null;
            int fine=current.Penalty;
            fealty.Credit-=fine;
            int issued=IssueToLord(current);
            int previous=fealty.career.benefits.Count;
            fealty.ClosePeriod(current,day,settings.seed);
            string reward=fealty.career.benefits.Count>previous ? " · 有补给" : "";
            reports.Add($"{current.Title} {current.Delivered}/{current.Target}，配发 {issued}，扣 {fine}{reward}");
            if(current.stopAfterPeriod && current.tier>0) fealty.Contracts.Remove(current);
            else current.StartPeriod(fealty.race,day,settings.seed,SupplyPriority);
        }
        if(reports.Count>0)
        {
            fealty.statement=$"第 {day} 回合末  "+string.Join("   /   ",reports);
            if(fealty.Credit>Fealty.ForfeitAt) AlertPlayer(fealty.statement);
        }
        if (fealty.Credit <= Fealty.ForfeitAt)
        {
            if (reports.Count==0) fealty.statement = $"第 {day} 回合末贡献点 {fealty.Credit}。";
            EndOath(true,true);
            return;
        }
        if (fealty.Credit <= Fealty.RecallAt && fealty.loans.Any(l=>!l.recalled))
        {
            foreach (var loan in fealty.loans) loan.recalled = true;
            SettleReturns();
            AlertPlayer($"贡献点 {fealty.Credit}，已强制归还全部租兵。交战编队在战后归还。");
        }
        else if (fealty.Credit < 0) AlertPlayer(fealty.loans.Count>0 ?
            $"贡献点 {fealty.Credit}，降至 −50 将强制归还全部租兵。" :
            $"贡献点 {fealty.Credit}，降至 −100 将解除效忠。");
    }

    private InventorySystem SupplyBag => pendingPactDay>0 || cityInterfaceLocation == playerTeams.BaseCity ? inventory : TeamBag;
    private int SupplyCount(Fealty.Supply order, EquipmentQuality cap) =>
        SupplyBag.GetItems().Where(i=>order.Matches(i.equipment) && i.equipment.quality<=cap).Sum(i=>i.quantity);

    private int SupplyLord(WorldLocation city, Fealty.Supply order, EquipmentQuality cap)
    {
        var temporary=fealty.temporary.active.Find(c=>c.delivery.orders.Contains(order));
        var contract=temporary?.delivery ?? fealty.Contracts.Find(c=>c.orders.Contains(order));
        if (contract==null || order.Left<=0 || Today>(temporary?.Deadline ?? contract.deadline)) return 0;
        if (pendingPactDay>0 ? !CanSupplyAtHandoff(contract,temporary) :
            !OwnLord(city) || city!=cityInterfaceLocation || !IsPlayerAtLocation(city)) return 0;
        int sent = 0;
        foreach (var entry in SupplyBag.GetItems().Where(e=>order.Matches(e.equipment) && e.equipment.quality<=cap)
            .OrderBy(e=>e.equipment.quality))
        {
            int n = Math.Min(order.Left,entry.quantity);
            if (n<=0) break;
            var gear = entry.equipment;
            if (!SupplyBag.TryRemoveItemQuantity(entry,n)) continue;
            sent += n;
            order.delivered += n;
            contract.RecordSupply(gear.rank,gear.quality,n);
        }
        if (temporary!=null) FinishShortGoal(temporary);
        else if (contract.Fulfilled)
        {
            if(Learning && contract.tier==0) apprentice.supplied=true;
            int gain = fealty.Lord.GainReputation(Fealty.StandingGain[contract.tier]);
            AlertPlayer($"{contract.Title}本期军需已交齐，效忠势力声望 +{gain}。");
        }
        return sent;
    }

    private int IssueToLord(Fealty.Contract contract)
    {
        var pending = contract.pendingQuality;
        if (pending == null) return 0;
        int issued = 0;
        for(int rank=pending.Length/Fealty.Grades;rank>=1;rank--)
            issued += IssueRank(rank,pending);
        return issued;
    }

    private int IssueRank(int rank,int[] pending,Faction issuer=null)
    {
        int offset=(rank-1)*Fealty.Grades;
        int issued=0, quality=Fealty.Grades-1;
        while (quality>=0 && pending[offset+quality]==0) quality--;
        if (quality<0) return 0;
        var troops = mapWarbands.Where(b=>issuer==null ? SuppliesFrom(b) : b.faction==issuer && b.isGarrison).SelectMany(b=>b.Members)
            .Where(u=>u.formationCount > 0 && u.IsAlive && !u.OnLoan)
            .OrderBy(u=>Math.Abs(u.rank-rank)).ThenBy(u=>u.TotalArmamentPercent);
        foreach (var unit in troops)
        {
            for (int i=0; i<unit.equipmentSlots.Count; i++)
            {
                var slot = unit.equipmentSlots[i];
                if (slot == null || slot.Remaining(unit.formationCount)==0 ||
                    missionManager?.Reserved(unit,null,i)==true) continue;
                var recipe = MissionManager.FindEquipment(slot.type,rank,slot.allowedNames);
                if (recipe == null) continue;
                while (slot.Remaining(unit.formationCount)>0)
                {
                    while (quality>=0 && pending[offset+quality]==0) quality--;
                    if (quality<0) return issued;
                    var item = recipe.CreateInstance();
                    item.SetQuality((EquipmentQuality)quality);
                    int used = slot.AddEquipmentStack(item,pending[offset+quality],unit.formationCount);
                    if (used==0) break;
                    pending[offset+quality] -= used;
                    issued += used;
                }
            }
        }
        return issued;
    }
}
