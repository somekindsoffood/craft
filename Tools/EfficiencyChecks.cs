// Unity -executeMethod EfficiencyChecks.Run，比较同一阵容的单项属性增量。
using System;
using System.IO;
using System.Linq;
using UnityEngine;

public static class EfficiencyChecks
{
    private static GameUnit Armed(GameUnit source, bool rear, int stat)
    {
        var u = source.Copy();
        u.position = rear ? UnitPosition.Back : UnitPosition.Front;
        foreach (var slot in u.equipmentSlots)
        {
            var gear = EquipmentRegistry.Definitions.First(d=>d.rank==u.rank && d.category==slot.CategoryLabel).CreateInstance();
            gear.SetQuality(EquipmentQuality.Fine);
            if (slot.AddEquipmentStack(gear,u.formationCount,u.formationCount) != u.formationCount)
                throw new Exception("equipment mismatch " + u.id);
        }
        // 最终面板单兵加值，严格固定武装度、技能、出手方式和其他装备属性。
        switch(stat)
        {
            case 1: if (u.attackType==AttackType.Magic) u.magicPower+=2; else u.attackPower+=2; break;
            case 2: u.physicalDefense+=2; u.magicDefense+=2; break;
            case 3: u.attackEfficiency++; break;
            case 4: u.attackEfficiency+=4; break;
            case 5: u.guardEfficiency+=2; break;
            case 6: u.guardEfficiency+=12; break;
            case 7: u.breakthroughEfficiency+=2; break;
            case 8: u.breakthroughEfficiency+=12; break;
            case 9: u.criticalChance+=5; break;
            case 10: u.guardEfficiency+=20; break;
            case 11: u.breakthroughEfficiency+=20; break;
            case 12: u.guardEfficiency+=40; break;
            case 13: u.breakthroughEfficiency+=40; break;
        }
        return u;
    }

    public static void Run()
    {
        string[] labels={"baseline","attack2","defense2","eff1","eff4","guard2","guard12","break2","break12","crit5","guard20","break20","guard40","break40"};
        using var csv = new StreamWriter(Path.Combine(Application.dataPath,"../efficiency.csv"));
        csv.WriteLine("stat,tier,race,wins,draws,battles,attacks,toRear,incoming,atRear,firstRound,firstRoundRear,firstIncoming,firstAtRear");
        for (int stat=0;stat<labels.Length;stat++)
        {
            int total=0,won=0,hit=0,back=0,taken=0,exposed=0;
            foreach(var group in UnitRegistry.Units.GroupBy(u=>(u.rank,u.race)))
            {
                var lineup=group.OrderByDescending(u=>u.guardEfficiency).ToArray();
                var reference=lineup.Select((u,i)=>Armed(u,i==2,0)).ToArray();
                var test=lineup.Select((u,i)=>Armed(u,i==2,stat)).ToArray();
                int w=0,d=0,n=0,h=0,r=0,t=0,e=0,opener=0,pierced=0,faced=0,bypassed=0;
                for(int seed=1;seed<=50;seed++)
                for(int side=0;side<2;side++)
                {
                    using var a=new GameWarband("a","A"); using var b=new GameWarband("b","B");
                    foreach(var u in test) a.AddUnit(u,u.formationCount,u.formationCount);
                    foreach(var u in reference) b.AddUnit(u,u.formationCount,u.formationCount);
                    using var battle=new BattleSystem(side==0?a:b,side==0?b:a,null,8273*seed);
                    battle.EventRaised+=ev=>{
                        if (ev.type!=BattleEventType.AttackHit) return;
                        var target=battle.Actors.First(x=>x.runtimeId==ev.targetId);
                        if(!battle.Actors.Any(x=>x.team==target.team && x.position==UnitPosition.Front && (x.IsActive || x==target)))return;
                        if (ev.round==1)
                        {
                            if (ev.sourceTeam==(BattleTeam)side) {opener++;if(target.position==UnitPosition.Back)pierced++;}
                            else {faced++;if(target.position==UnitPosition.Back)bypassed++;}
                        }
                        if(ev.sourceTeam==(BattleTeam)side){h++;if(target.position==UnitPosition.Back)r++;}
                        else {t++;if(target.position==UnitPosition.Back)e++;}
                    };
                    var result=battle.RunToCompletion();
                    n++;
                    if(result==BattleStatus.Draw)d++;
                    else if((result==BattleStatus.LeftVictory)==(side==0))w++;
                }
                if(stat==0 && 2*w+d!=n)throw new Exception("mirror");
                csv.WriteLine($"{labels[stat]},{group.Key.rank},{group.Key.race},{w},{d},{n},{h},{r},{t},{e},{opener},{pierced},{faced},{bypassed}");
                total+=n;won+=w;hit+=h;back+=r;taken+=t;exposed+=e;
            }
            Debug.Log($"RESULT {labels[stat]} wins {100f*won/total:F2} back {100f*back/hit:F2} incoming {100f*exposed/taken:F2}");
        }
    }
}
