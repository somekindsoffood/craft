using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using D=DistrictKind;
using K=LordKind;
using G=LordGoal;
using Q=EquipmentQuality;
using P=GuildProduct;
using Rng=System.Random;

public sealed partial class GamePlaceholder
{
    private MissionInstance LordAssignment(DistrictIncident e) =>
        missionManager?.Accepted.FirstOrDefault(m=>!m.IsComplete && m.commission?.Marks(e)==true);
    private MissionInstance LordSupport(DistrictOrder order) => order==null ? null :
        missionManager?.Accepted.FirstOrDefault(m=>!m.IsComplete && m.commission?.operation==order);
    private bool HasLordAssignment(CityAgenda board,DistrictIncident e) => board.city==playerTeams.BaseCity && LordAssignment(e)!=null;
    private DistrictIncident CommissionTarget(MissionInstance m) => m?.commission?.targets.FirstOrDefault(e=>!e.done);
    private int LordPower() => playerTeams.Base.Units.Members.Where(u=>u.IsAlive).Sum(u=>(int)u.EstimateFormationPower(u.formationCount))+
        playerTeams.Base.Characters.Members.Where(h=>h.CanFight).Sum(h=>h.CombatPower);

    private void SyncLordMissions(CityAgenda board)
    {
        if(board==null || missionManager==null || board.city!=playerTeams.BaseCity) return;
        var city=board.city;
        var lord=LocationFaction(city);
        var offers=missionManager.GetAvailable(city);
        foreach(var m in missionManager.Accepted.Where(m=>m.commission!=null && !m.IsComplete).ToArray())
        {
            var j=m.commission;
            if(j.summons && !CanSummon(city) || !CanRearm(m) || m.publisher!=city || lord?.id!=j.issuer || !lord.ActiveCity ||
               j.operation!=null && !board.orders.Contains(j.operation) ||
               j.targets.Any(e=>!e.done && !board.entries.Contains(e)) ||
               j.needs.Any(n=>n.troop!=null && n.Left>0 && CityGuard(city)?.Members.Contains(n.troop)!=true))
                EndLordOrder(m,true);
            else if(BuildingDay>m.expiresDay)EndLordOrder(m,false);
        }
        offers.RemoveAll(m=>m.commission!=null && (m.commission.issuer!=lord?.id ||
            m.commission.operation!=null && (!board.orders.Contains(m.commission.operation) ||
              ledger.aid.Any(a=>a.order==m.commission.operation))));
        if(lord?.ActiveCity!=true || guilds?.Lord(lord)==null || blacksmithWorkshop?.Artisan==null) return;
        if(BuildingDay<missionManager.nextLordWave) return;
        missionManager.nextLordWave=BuildingDay+5;
        offers.RemoveAll(m=>m.IsDistrict);
        var rng=new Rng(unchecked(settings.seed ^ BuildingDay*39133 ^ city.tile.x*7919 ^ city.tile.y*181));
        int tier=Math.Clamp(ArtisanGrowth.HighestBaseTier(blacksmithWorkshop.Artisan),1,7);
        int ceiling=Math.Min(2+(int)lord.PlayerStanding,tier>=6?5:tier>=5?4:tier>=3?3:tier);
        var pool=Enum.GetValues(typeof(K)).Cast<K>().OrderBy(_=>rng.Next()).ToList();
        // 每期至少一个不依赖军队的选项，尽量保留一个可由派遣完成的选项。
        var first=pool.First(k=>k is K.军需储备 or K.领主珍藏);
        var second=pool.First(k=>k is K.矿区开拓 or K.肃清匪患 or K.讨伐强敌);
        int posted=0;
        foreach(var kind in new[]{first,second,rng.Next(3)==0?K.城防换装:K.战役支援}.Concat(pool).Distinct())
        {
            int stars=Math.Max(1,ceiling-rng.Next(0,2));
            var m=CreateLordOrder(board,kind,stars,tier,rng);
            if(m==null) continue;
            offers.Insert(posted++,m);
            if(posted==3) break;
        }
        // 只对本期新发布的战役委托抽一次。另用独立的随机序列，不影响原来的换榜或抽奖。
        var campaign=offers.FirstOrDefault(m=>m.commission?.operation!=null);
        if(campaign!=null && CanSummon(city) && RollSummons(campaign.commission.seed))
            IssueSummons(campaign);
    }

    private bool CanSummon(WorldLocation city) => OwnLord(city) && fealty.Find(0)!=null;
    private static bool RollSummons(int seed) => new Rng(seed ^ 0x3f19d6).Next(2)==0;

    private bool IssueSummons(MissionInstance m)
    {
        var j=m.commission;
        var o=j.operation;
        if(o==null || !CanSummon(m.publisher) ||
           LordSupport(o)!=null || !AidAvailable(o) || ledger.aid.Any(a=>a.order==o) ||
           !missionManager.GetAvailable(m.publisher).Contains(m))return false;
        j.summons=true;
        if(!missionManager.Accept(m)){j.summons=false;return false;}
        j.fame=0;
        j.prizes.RemoveAll(p=>p.threshold!=9);
        m.expiresDay=o.executeDay-1;
        o.goal.commissionIssued=true;
        j.Update(m);
        string notice=$"战役支援【强制】 · {m.targetName}，第 {o.executeDay} 回合执行。请在领主大厅完成至少一档支援。";
        districtEvents.At(m.publisher).Record(Today,notice);
        AlertPlayer(notice);
        return true;
    }

    private MissionInstance CreateLordOrder(CityAgenda board,K kind,int stars,int tier,Rng rng)
    {
        int i=stars-1;
        int rank=Math.Max(1,Math.Min(tier,new[]{2,3,5,6,7}[i]));
        var lord=LocationFaction(board.city);
        var j=new LordCommission{issuer=lord.id,kind=kind,stars=stars,seed=rng.Next(),
            credit=new[]{250,500,900,1600,2800}[i],cash=new[]{300,520,900,1500,2400}[i],fame=new[]{12,20,35,55,80}[i]};
        var m=new MissionInstance{publisher=board.city,commission=j,rank=rank,createdDay=BuildingDay,
            type=kind switch{K.战役支援=>MissionType.DistrictAid,K.矿区开拓=>MissionType.DistrictHarvest,
                K.肃清匪患 or K.讨伐强敌=>MissionType.DistrictVictory,_=>MissionType.DistrictDelivery},
            title=$"{kind} · {new string('★',stars)}",id="hall-"+j.seed,targetId="lord-"+j.seed,
            targetName=kind.ToString(),expiresDay=BuildingDay+4,settlementMode=MissionSettlementMode.AllRequired};
        var gear=EquipmentRegistry.Definitions.Where(d=>d.rank<=rank && inventory.Blueprints.HasBlueprint(d.id)
            && d.materialRequirements.Count>0).OrderByDescending(d=>d.rank).ToList();
        if(gear.Count==0 && kind!=K.战役支援) return null;
        Q basic=Today<=10 && stars==1 ? Q.Poor : Q.Qualified;
        LordNeed Need(G goal,string label,int count=1,string id=null)
        {
            var n=new LordNeed{goal=goal,name=label,amount=count,id=id};
            j.needs.Add(n);
            return n;
        }
        LordNeed Gear(int count,Q quality, EquipmentDefinition recipe=null)
        {
            var choices=gear.Where(d=>d.rank==gear[0].rank && !j.needs.Any(n=>n.id==d.id)).ToList();
            var d=recipe??(choices.Count==0?gear[0]:choices[rng.Next(choices.Count)]);
            var need=Need(G.装备,$"{d.rank}阶{d.displayName}",count,d.id);
            need.rank=d.rank;
            need.quality=quality;
            return need;
        }
        void Supplies(int amount,bool kit=false)
        {
            int material=ItemRegistry.MaterialTier(rank);
            var pool=ItemRegistry.Definitions.Where(x=>kit?x.type==ItemType.ProcessingSupply && x.rank==material:
                CitySupply.Basic(x.type) && x.rank==Math.Max(1,material-1)).ToArray();
            var d=pool[rng.Next(pool.Length)];
            Need(G.物资,d.displayName,amount,d.id);
        }
        switch(kind)
        {
            case K.战役支援:
                var plan=board.orders.Where(o=>o.goal.kind!=D.Dungeon && o.goal.Combat && o.executeDay>=Today &&
                    LordSupport(o)==null && !ledger.aid.Any(a=>a.order==o) && ValidOrder(board,o)).OrderByDescending(o=>o.executeDay).FirstOrDefault();
                if(plan==null) return null;
                j.operation=plan;
                j.targets.Add(plan.goal);
                m.targetId=plan.goal.CommissionKey;
                m.targetName=plan.goal.name;
                ConfigureSupport(m,DistrictPower(plan.goal),rng);
                j.credit=j.credit*3/2;
                break;
            case K.城防换装:
                var g=CityGuard(board.city);
                if(g==null)return null;
                int want=new[]{8,12,18,24,30}[i]+rng.Next(new[]{5,7,7,9,16}[i]);
                int units=new[]{1,1,2,2,3}[i];
                foreach(var u in g.Members.Where(u=>u.IsAlive && !u.OnLoan).OrderByDescending(u=>u.formationCount))
                {
                    if(units==0)break;
                    int left=(want+units-1)/units;
                    int quota=left,start=j.needs.Count;
                    for(int k=0;k<u.equipmentSlots.Count && left>0;k++)
                    {
                        var slot=u.equipmentSlots[k];
                        if(slot==null || slot.Remaining(u.formationCount)<=0 || missionManager.Reserved(u,null,k))continue;
                        var d=gear.Find(x=>!j.needs.Any(n=>n.id==x.id) && slot.Accepts(x.CreateInstance()))
                            ??gear.Find(x=>slot.Accepts(x.CreateInstance()));
                        if(d==null) continue;
                        int n=Math.Min(left,slot.Remaining(u.formationCount));
                        var line=Gear(n,stars>=4 ? Q.Fine:basic,d);
                        line.troop=u;line.slot=k;line.name=$"{u.displayName} · "+line.name;
                        left-=n;
                    }
                    if(left>0){j.needs.RemoveRange(start,j.needs.Count-start);continue;}
                    units--;want-=quota;
                }
                if(units>0)return null;
                if(stars>=3)
                {
                    var main=j.needs.OrderByDescending(x=>x.amount).First();
                    int extra=Math.Max(1,main.amount/4);
                    var fine=Gear(extra,stars==3?Q.Fine:Q.Excellent,EquipmentRegistry.Find(main.id));
                    fine.troop=main.troop;fine.slot=main.slot;fine.name=main.name;
                    main.amount-=extra;if(main.amount==0)j.needs.Remove(main);
                    j.needs.Reverse();
                }
                j.credit=j.credit*11/10;
                break;
            case K.军需储备:
                int pieces=new[]{5,8,12,18,25}[i];
                int requested=LordSample && Today==1 ? 2 : rng.Next(1,stars<3?3:4);
                int kinds=Math.Min(gear.Count(d=>d.rank==gear[0].rank),requested);
                for(int k=0;k<kinds;k++)
                    Gear((pieces+k)/kinds,stars>=4?Q.Fine:basic);
                Supplies(new[]{40,70,100,150,200}[i]);
                if(stars>1)Supplies(new[]{0,2,4,6,10}[i],true);
                if(stars>=3)Need(G.符文,"任意符文",new[]{0,0,2,3,5}[i]);
                if(stars>=4)Need(G.宝石,"任意成品宝石",stars-3);
                j.credit=j.credit*13/10;
                break;
            case K.领主珍藏:
                var art=Gear(1,stars<=2?Q.Fine:stars==3?Q.Excellent:stars==5&&rng.Next(5)==0?Q.Legendary:Q.Epic);
                if(stars>=2)art.gems=Math.Max(1,stars-2);
                if(stars>=3)art.decorated=true;
                if(stars>=5)art.runes=1;
                j.cash=j.cash*8/5;
                break;
            case K.矿区开拓:
                int sites=new[]{1,1,2,2,3}[i];
                int total=new[]{80,150,240,360,500}[i];
                for(int a=0;a<sites;a++)Need(G.采集,$"矿区 {a+1} · 上交 {40+5*i}%",(total+a)/sites);
                break;
            case K.肃清匪患:
                void Kill(string name,int qty){if(qty>0)Need(G.击败,name,qty);}
                Kill("普通巡逻队",new[]{3,2,0,0,0}[i]);
                Kill("精英巡逻队",new[]{0,1,2,3,3}[i]);
                Kill("普通营地",new[]{0,1,2,2,2}[i]);
                Kill("精英营地",new[]{0,0,0,1,2}[i]);
                j.credit=j.credit*11/10;
                break;
            case K.讨伐强敌:
                var history=missionManager.lordPower;
                int power=(int)Math.Max(1,history?.Count>0?history.Average():LordPower());
                int pct=70+15*i;
                j.referencePower=Math.Max(1,power*pct/100);
                Need(G.击败,$"悬赏敌军 · 参考战力 {power*pct/100:N0}（{pct}%）");
                j.credit=j.credit*13/10;
                break;
        }
        j.Update(m);
        RollLordPrizes(m,rng);
        return m;
    }

    private void RollLordPrizes(MissionInstance m,Rng rng)
    {
        var j=m.commission;
        var office=guilds.Lord(LocationFaction(m.publisher));
        int s=j.stars-1;
        int count=new[]{1,1,2,2,3}[s]+(rng.Next(100)<new[]{10,40,25,75,100}[s]?1:0);
        int bonus=j.Staged ? 2 : 0;
        for(int n=0;n<count+bonus;n++)
        {
            var prize=new LordPrize{threshold=j.Staged ? 3+3*Math.Max(0,n-count+1) : j.Required};
            int roll=rng.Next(100);
            if(j.kind is K.领主珍藏 or K.军需储备 && roll<30)
            {
                var part=WorkshopLoot.RollPart(inventory,roll<10,m.rank,null,rng,out _);
                if(part!=null){prize.part=part.id;j.prizes.Add(prize);continue;}
            }
            var product=j.kind switch{
                K.矿区开拓=>roll<50?P.Star:roll<75?P.Kit:P.Relic,
                K.肃清匪患 or K.讨伐强敌=>roll<45?P.Chest:roll<75?P.Relic:P.Rune,
                K.战役支援 or K.城防换装=>roll<45?P.Plan:roll<80?P.Star:P.Chest,
                _=>roll<60?P.Plan:roll<80?P.Relic:P.Chest};
            if(product==P.Chest)
                prize.item=TreasureChest.Create(rng.Next(3),(ChestSize)Math.Min(3,s),m.rank,rng);
            else if(product==P.Star)
                prize.item=ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId).ToInventoryItem(10*j.stars);
            else prize.item=GuildSupply.Roll(office,0,inventory,rng,requested:product,fixedTier:m.rank).goods.First();
            if(BlueprintOffer.Find(prize.item?.item?.definitionId) is BlueprintOffer paper &&
               j.prizes.Any(p=>p.item?.item?.definitionId==paper.listingId))
                prize.item=ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId).ToInventoryItem(10);
            j.prizes.Add(prize);
        }
    }
}
