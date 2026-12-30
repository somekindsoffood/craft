// 与 Assets/Scripts 一起放入隔离 Unity 工程，-executeMethod DecorationChecks.Run
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

public static class DecorationChecks
{
    static void Check(bool ok, string note)
    {
        if (!ok) throw new Exception("DECORATION " + note);
    }

    public static void Run()
    {
        var state=Random.state;
        try
        {
            Random.InitState(701);
            Odds();
            Workshop();
            Debug.Log("PASSED decoration");
        }
        finally { Random.state=state; }
    }

    static void Odds()
    {
        var names=DecorationRegistry.Styles.SelectMany(s=>s.designTitles).ToArray();
        Check(names.Length==108 && names.Distinct().Count()==108 && !names.Any(n=>n.Contains("的")), "titles");
        int[] counts=new int[4];
        foreach (DecorationRace race in Enum.GetValues(typeof(DecorationRace)))
        {
            var styles=DecorationRegistry.StylesFor(race);
            Check(styles.GroupBy(s=>s.rank).Select(g=>g.Count()).SequenceEqual(new[]{3,2,2,2}), "catalog");
            var library=new List<DecorationDesign>();
            for (int i=0;i<10000;i++)
            {
                var sheet=DecorationDesign.Create(race,library);
                counts[sheet.targets.Length-1]++;
                Check(sheet.targets.Distinct().Count()==sheet.targets.Length && sheet.uses>=4 && sheet.uses<=8 &&
                    DecorationRegistry.Find(sheet.targets[0]).designTitles.Contains(sheet.title), "roll");
                if(i<100) library.Add(sheet);
            }
            for (int level=0;level<=3;level++)
            {
                var baseline=new DecorationOdds(race,level);
                Check(baseline.failure==new[]{50,30,15,0}[level] &&
                    (level!=3 || baseline.chance.All(p=>Math.Abs(p-100d/9)<1e-8)),"base");
                for (int mask=1;mask<512;mask++)
                {
                    var targets=styles.Where((s,i)=>(mask & (1<<i))!=0).Select(s=>s.id).ToArray();
                    if (targets.Length>4) continue;
                    var sample=new DecorationDesign{race=race,targets=targets,boosts=new[]{40,14,9,7}};
                    var odds=new DecorationOdds(race,level,sample);
                    Check(odds.failure==baseline.failure && Math.Abs(odds.failure+odds.chance.Sum()-100)<1e-8,"total");
                    double? cut=null;
                    for(int i=0;i<9;i++)
                    {
                        double p=odds.chance[i];
                        Check(p>=0,"nonnegative");
                        if (styles[i].rank>level+1) Check(p==0,"locked");
                        else if(targets.Contains(styles[i].id)) Check(p>=baseline.chance[i],"boost");
                        else
                        {
                            cut ??= baseline.chance[i]-p;
                            Check(Math.Abs(cut.Value-baseline.chance[i]+p)<1e-8,"equal donor");
                        }
                    }
                }
            }
        }
        Debug.Log("DESIGN 30000 draws "+string.Join("/",counts));
        var odds1=new DecorationOdds(DecorationRace.Human,1,new DecorationDesign
            {targets=new[]{"deco_human_1","deco_human_7"},boosts=new[]{20,12}});
        Check(odds1.chance.SequenceEqual(new double[]{36,11,11,6,6,0,0,0,0}),"partial unlock");
    }

    static BlacksmithWorkshopSystem Reload(BlacksmithWorkshopSystem shop)
    {
        using var stream=new MemoryStream();
        new WorldArchive(new BinaryWriter(stream)).Transfer(typeof(BlacksmithWorkshopSystem),shop);
        stream.Position=0;
        return (BlacksmithWorkshopSystem)new WorldArchive(new BinaryReader(stream)).Transfer(typeof(BlacksmithWorkshopSystem));
    }

    static void Workshop()
    {
        const BlacksmithFunction fn=BlacksmithFunction.Decoration;
        const DecorationRace race=DecorationRace.Human;
        const string material="deco_item_0_4";
        var worker=new GameCharacter{health=1,productionProfessionId=ProductionProfessionRegistry.Id,
            level=40,productionExperience=20000};
        var shop=new BlacksmithWorkshopSystem(false);
        shop.BindArtisan(worker);
        var bag=new InventorySystem(2,false);
        bag.Receive(ItemRegistry.CreateInstance(material).ToInventoryItem(100));
        Check(!shop.TryEnqueueDesign(bag,race,out var reason),"no art");
        var art=ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing).branches.First(b=>b.id=="art");
        Check(ArtisanGrowth.Train(worker,art.nodes[0].id),"art");
        Check(shop.TryEnqueueDesign(bag,race,out reason),reason);
        Check(bag.GetQuantity(material)==98 && shop.GetQueue(BlacksmithFunction.Enchanting).Single().designOrder,"shared queue");
        Check(shop.TryCancelJob(fn,shop.GetQueue(fn).Single().id,bag,out reason) && bag.GetQuantity(material)==100,"refund");
        Check(shop.TryEnqueueDesign(bag,race,out reason),reason);
        shop.Tick(59,bag);
        Check(shop.Designs.Count==0,"progress");
        shop.Tick(1,bag);
        Check(shop.Designs.Count==1 && shop.GetQueue(fn).Count==0,"library");
        var gear=EquipmentRegistry.Definitions.First(x=>x.rank==1).CreateInstance();
        gear.SetDecorationStyle(DecorationRegistry.Find("deco_elf_7"));
        gear.decorationPoints=30;
        bag.Receive(gear.ToInventoryItem());
        var old=gear.DecorationStyle;
        var special=new DecorationDesign{race=race, title="长夜守望",uses=4,initialUses=4,
            targets=new[]{"deco_human_1"},boosts=new[]{35}};
        shop.Designs.Add(special);
        var another=gear.Duplicate();
        bag.Receive(another.ToInventoryItem());
        Check(shop.TryEnqueueDecoration(gear,bag,race,out reason,special),reason);
        Check(shop.TryEnqueueDecoration(another,bag,race,out reason,special),reason);
        var saved=Reload(shop);
        var shared=saved.Designs.Single(d=>d.title==special.title && d==saved.GetQueue(fn)[0].design);
        Check(shared.uses==2 && shared==saved.GetQueue(fn)[1].design,"shared reservation");
        Check(saved.TryCancelJob(fn,saved.GetQueue(fn)[1].id,new InventorySystem(2,false),out reason) &&
            shared.uses==3,"refund shared use once");
        Check(shop.TryCancelJob(fn,shop.GetQueue(fn)[1].id,bag,out reason),reason);
        var attempt=shop.GetQueue(fn).Single();
        int stock=bag.GetQuantity(material);
        // 找到一个下一次抽取必失败的随机状态，不依赖特定 Unity 版本的随机序列。
        var before=Random.state;
        while(Random.value>=.5f) before=Random.state;
        Random.state=before;
        shop.Tick(10000,bag);
        Check(attempt.decorationFailed && gear.DecorationStyle==old && gear.decorationPoints==29 &&
            special.uses==3 && bag.GetQuantity(material)==stock,"failed use and preservation");
        shop.Designs.Remove(special);
        int attempts=1;
        while (gear.DecorationStyle==old && attempts<20)
        {
            Check(shop.TryEnqueueDecoration(gear,bag,race,out reason),reason);
            var job=shop.GetQueue(fn).Single();
            shop.Tick(10000,bag);
            Check(gear.decorationPoints==29-attempts && job.decorationFailed==(gear.DecorationStyle==old),"attempt");
            attempts++;
        }
        Check(gear.DecorationStyle.rank==1,"lv0 success");
        string talent=ArtisanGrowth.Ingenuity;
        for(int i=1;i<=5;i++)
        {
            if(i>1) Check(ArtisanGrowth.Train(worker,art.nodes[i-1].id),"prerequisite");
            if(i%2==1) Check(ArtisanGrowth.Train(worker,talent),"skill");
            Check(shop.Ingenuity==(i+1)/2 && !ArtisanGrowth.Train(worker,talent),"gate");
        }
        var sheet=shop.Designs.Single();
        string title=sheet.title;
        sheet.uses=1;
        Check(!shop.TryEnqueueDecoration(gear,bag,DecorationRace.Elf,out reason,sheet) && sheet.uses==1,"wrong race");
        Check(shop.TryEnqueueDecoration(gear,bag,race,out reason,sheet),reason);
        Check(shop.Designs.Count==0 && sheet.uses==0,"last use reserved");
        shop=Reload(shop);
        var queued=shop.GetQueue(fn).Single();
        gear=queued.equipment;
        Check(shop.TryCancelJob(fn,queued.id,bag,out reason),reason);
        sheet=shop.Designs.Single();
        Check(sheet.uses==1 && sheet.title==title,"refund after save");
        Check(shop.TryEnqueueDecoration(gear,bag,race,out reason,sheet),reason);
        shop.FinishDay(bag);
        Check(shop.Designs.Count==0 && gear.DecorationStyle.race==race && gear.decorationPoints==29-attempts,"success");
        Check(!shop.TryEnqueueDecoration(gear,bag,race,out reason,sheet),"spent design");
        Check(shop.TryEnqueueDesign(bag,race,out reason),reason);
        shop.ExecuteQueue(fn,bag);
        Check(shop.Designs.Count==1 && shop.magicSpent>=60,"design shares magic capacity");
        var stored=Reload(shop).Designs.Single();
        Check(stored.title==shop.Designs[0].title && stored.uses==shop.Designs[0].uses,"persistent library");
    }
}
