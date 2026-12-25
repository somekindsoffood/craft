using System;
using System.Linq;
using UnityEngine;
public sealed partial class GamePlaceholder
{
    public static void Curves()
    {
        for(int i=1;i<=7;i++)
        {
            int tier=i;
            var pool=EquipmentRegistry.Definitions.Where(x=>x.rank==tier && x.materialRequirements.Count>0 && BlacksmithFunctionRules.TryGetBlueprintFunction(x,out var _)).ToList();
            var craft=pool.Average(x=>x.materialRequirements.Sum(m=>m.amount*ItemRegistry.Find(m.id).value));
            var common=pool.Average(x=>EquipmentQualityRules.Price(x.value,EquipmentQuality.Qualified,0));
            var good=pool.Average(x=>EquipmentQualityRules.Price(x.value,EquipmentQuality.Fine,0));
            var units=UnitRegistry.Units.Where(u=>u.rank==tier).ToList();
            Debug.Log($"CURVE {i}  recipes {pool.Count}  qty {pool.Average(x=>x.materialRequirements.Sum(m=>m.amount)):f2} mat {craft:f2} qualified {common:f2} good {good:f2} grossPer240 {good*240/EconomyRules.ForgeSeconds(i):f1} soldiers {units.Average(u=>u.maxFormationCount):f2} unitsUpkeep {units.Average(u=>u.maxFormationCount*u.RecruitmentCost/40f):f1}");
        }
        foreach(var production in new int[]{120,240,480})
        {
            var model=new CampaignProgress();
            for(int day=1;day<=600;day++)
            {
                int tier=day<=30?1:day<=70?2:day<=130?3:day<=210?4:day<=310?5:day<=430?6:7;
                model.strongestCraft=tier;
                model.elapsedSeconds+=240;
                model.Gather(120);
                model.Win(tier);
                model.CompleteCraft(EquipmentRegistry.Definitions.First(x=>x.rank==tier).CreateInstance(),production);
                if(day%5==0) model.Deliver(tier,1);
                if(new[]{30,70,130,210,310,430,600}.Contains(day))
                    Debug.Log($"MODEL work {production}  day {day} points {model.Points:f1} player {model.ReferenceStrength:f2} NPC {model.NpcStrength(tier):f2}");
            }
        }
    }
}
