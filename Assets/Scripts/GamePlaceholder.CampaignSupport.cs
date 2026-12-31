using System;
using System.Linq;
using G=LordGoal;
using Q=EquipmentQuality;
using Rng=System.Random;

public sealed partial class GamePlaceholder
{
    private static readonly int[] SupportGold = {500,1000,2000,4000,8000};
    // 越高阶的物件单价越高，单档数量随装备位阶下降。
    private static readonly int[] SupportPieces = {4,3,3,2,2,1,1};

    private EquipmentDefinition SupportRecipe(int rank,Rng rng)
    {
        int roll=rng.Next(100);
        if(roll<50) return null;
        bool missing=roll>=90;
        var pool=EquipmentRegistry.Definitions.Where(d=>d.rank==rank && d.materialRequirements.Count>0 &&
            inventory.Blueprints.HasBlueprint(d.id)!=missing).ToList();
        if(missing && pool.Count==0)
            pool=EquipmentRegistry.Definitions.Where(d=>d.rank==rank && d.materialRequirements.Count>0).ToList();
        return pool.Count==0 ? null : pool[rng.Next(pool.Count)];
    }

    private void ConfigureSupport(MissionInstance m,long enemyPower,Rng rng,bool allowVariety=true)
    {
        var j=m.commission;
        j.cash=0;
        j.minimum=1;
        j.referencePower=LordCommission.PowerStep(j.stars,enemyPower);
        var recipe=SupportRecipe(m.rank,rng);
        LordNeed Track(G goal,string label,int step)
        {
            var n=new LordNeed{goal=goal,name=label,stageSize=step,amount=3*step};
            j.needs.Add(n);
            return n;
        }
        Track(G.战力,"派遣援军",j.referencePower);
        int batch=SupportPieces[m.rank-1];
        var quality=j.stars>=4 ? Q.Fine : j.stars==1 && m.createdDay<10 ? Q.Poor : Q.Qualified;
        // 指定款的三批军械有机会各用一款。沿用三个档位，总件数、支援加成和奖励不变。
        var variants=allowVariety && recipe!=null && rng.Next(2)==0
            ? EquipmentRegistry.Definitions.Where(d=>d.rank==m.rank && d.id!=recipe.id &&
                d.materialRequirements.Count>0 && inventory.Blueprints.HasBlueprint(d.id))
                .OrderBy(_=>rng.Next()).Take(2).ToArray()
            : Array.Empty<EquipmentDefinition>();
        if(variants.Length==2)
        {
            foreach(var d in new[]{recipe,variants[0],variants[1]})
                j.needs.Add(new LordNeed{goal=G.装备,name=$"{m.rank}阶{d.displayName}",id=d.id,
                    rank=m.rank,quality=quality,amount=batch});
        }
        else
        {
            var gear=Track(G.装备,$"{m.rank}阶"+(recipe?.displayName??"任意装备"),batch);
            gear.id=recipe?.id;
            gear.rank=m.rank;
            gear.quality=quality;
        }
        Track(G.军饷,"拨付军饷",SupportGold[j.stars-1]);
    }

    // 旧委托在世界、仓库和驻军均恢复后迁移。已结算订单保留奖品，不重抽。
    private void RestoreCampaigns()
    {
        if(!DistrictMode || playerTeams.BaseCity==null) return;
        var orders=missionManager.Accepted.Concat(missionManager.GetAvailable(playerTeams.BaseCity));
        foreach(var m in orders)
        {
            var j=m.commission;
            if(j?.kind!=LordKind.战役支援 || j.Staged) continue;
            m.title=$"战役支援 · {new string('★',j.stars)}";
            m.reward.gold=j.cash=0;
            if(j.resolved || m.IsComplete || j.operation==null) continue;
            var oldGear=j.needs.FirstOrDefault(n=>n.goal==G.装备);
            int paid=j.needs.FirstOrDefault(n=>n.goal==G.军饷)?.done??0;
            var escort=j.escort;
            if(escort!=null && escort.contingent==null)
            {
                var force=escort.contingent=new DistrictOrder{goal=j.operation.goal};
                if(escort.soldiers!=null) force.units.Add(escort.soldiers);
                if(escort.hero!=null) force.heroes.Add(escort.hero);
                escort.soldiers=null;
                escort.hero=null;
            }
            var rng=new Rng(j.seed);
            j.needs.Clear();
            ConfigureSupport(m,DistrictPower(j.operation.goal),rng,allowVariety:false);
            if(j.summons) j.credit=new[]{375,750,1350,2400,4200}[j.stars-1];
            if(escort!=null)
            {
                var power=j.PowerNeed;
                int available=(int)Math.Min(int.MaxValue,escort.contingent.Power);
                if(available>0 && available<power.stageSize)
                {
                    j.referencePower=power.stageSize=available;
                    power.amount=3*available;
                }
                j.RecordPower(available);
            }
            var salary=j.needs.First(n=>n.goal==G.军饷);
            salary.done=Math.Min(paid,salary.amount);
            gold+=paid-salary.done;
            var gear=j.needs.First(n=>n.goal==G.装备);
            if(oldGear!=null)
            {
                gear.name=oldGear.name;
                gear.id=oldGear.id;
                gear.quality=oldGear.quality;
                gear.rank=EquipmentRegistry.Find(gear.id)?.rank??m.rank;
            }
            foreach(var held in j.submitted.ToArray())
            {
                if(held.equipment!=null && gear.Left>0)
                {
                    gear.done++;
                    gear.gear.Add(held.equipment);
                }
                else
                {
                    inventory.Receive(held);
                    j.submitted.Remove(held);
                }
            }
            for(int i=0;i<j.prizes.Count;i++)
                j.prizes[i].threshold=i==j.prizes.Count-1 ? 9 : i==j.prizes.Count-2 ? 6 : 3;
            j.Update(m);
        }
    }
}
