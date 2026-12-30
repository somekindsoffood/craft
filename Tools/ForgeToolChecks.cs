// 在隔离 Unity 工程中与 Assets/Scripts 一起编译并运行 ForgeToolChecks.Run。
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using static ForgeId;
using Q = EquipmentQuality;
using T = BlueprintTrait;

public static class ForgeToolChecks
{
    const BlacksmithFunction F=BlacksmithFunction.Forging;
    static void Check(bool ok,string message)
    {
        if(!ok) throw new InvalidOperationException("Forge · "+message);
    }

    static BlacksmithWorkshopSystem Read(BinaryReader r) =>
        (BlacksmithWorkshopSystem)new WorldArchive(r).Transfer(typeof(BlacksmithWorkshopSystem));

    static BlacksmithWorkshopSystem Reload(BlacksmithWorkshopSystem shop)
    {
        using var bytes=new MemoryStream();
        using var writer=new BinaryWriter(bytes);
        new WorldArchive(writer).Transfer(typeof(BlacksmithWorkshopSystem),shop);
        writer.Flush();
        bytes.Position=0;
        using var reader=new BinaryReader(bytes);
        return Read(reader);
    }

    public static void Legacy(string fixture)
    {
        using var reader=new BinaryReader(File.OpenRead(fixture));
        var previous=Read(reader);
        var job=previous.GetQueue(F).Single();
        Check(previous.Forge.main==铁匠手锤 && !previous.CanChangeForge && previous.magicSpent==86 &&
            previous.forgeSpent==40 && job.elapsedSeconds==25 && job.options.plan==null && job.options.relicTier==2 &&
            previous.OptionsFor(job.blueprintId).precise && previous.OptionsFor(job.blueprintId).plan.main==铁匠手锤,"legacy");
        Check(Reload(previous).GetQueue(F).Single().options.plan==null,"legacy resave");
        Debug.Log("PASS legacy forge in-progress migration");
    }

    public static void Run()
    {
        var state=UnityEngine.Random.state;
        try { UnityEngine.Random.InitState(173); Validate(); }
        finally {UnityEngine.Random.state=state;}
    }

    static void Validate()
    {
        var all=ForgePart.All;
        Check(all.Count(p=>p.Main)==8 && all.Count(p=>!p.Main)==33 && all.All(p=>ForgePart.Get(p.id)==p),"catalog");
        var shop=new BlacksmithWorkshopSystem(false);
        var worker=new GameCharacter{health=1,productionProfessionId=ProductionProfessionRegistry.Id,level=1};
        shop.BindArtisan(worker);
        Check(BlacksmithFunctionRules.Stations.All(st=>shop.RackFor(st).Main==null),"empty stations");
        worker.level=40;
        worker.productionExperience=ArtisanGrowth.ExperienceForLevel(40);
        foreach(var p in all)
        {
            Check(shop.UnlockPart(p.id) && !shop.UnlockPart(p.id),"reward unlock "+p.Name);
        }
        void Equip(ForgeId id,int slot=-1) => Check(shop.ChangeForge(id,slot,out var why),why);
        Check(!shop.ChangeForge(贤者坩埚,0,out _) && !shop.ChangeForge(青铜齿轮,0,out _),"tier or kind");
        int baseline=shop.DailyCapacity(F);
        Equip(泰坦锻造机);
        Equip(永动核心,0);
        Check(!shop.ChangeForge(永动核心,1,out _),"duplicate slot");
        Equip(蒸汽活塞,1);
        Equip(贤者坩埚,2);
        Equip(逆流回收器,3);
        Equip(千面铸模,4);
        Check(shop.DailyCapacity(F)==baseline+240 && shop.Forge.Upkeep==140 &&
              shop.DailyCapacity(BlacksmithFunction.Processing)==baseline,"station capacity");
        var standard=EquipmentRegistry.Definitions.First(d=>BlueprintCatalog.For(d.id).Level(T.制式)>=0);
        var regular=EquipmentRegistry.Definitions.First(d=>BlueprintCatalog.For(d.id).Count==0);
        var plan=shop.OptionsFor(standard.id).plan;
        Check(plan.Waiver(false)==41 && plan.Blocked(new CraftOptions(true,0))!=null &&
            plan.Blocked(new CraftOptions(false,1))!=null && plan.Required(10,false)==12,"standard");
        Check(Enumerable.Range(0,100).Sum(i=>plan.Copies(i,true,false))==170,"10 triple, 50 double");
        for(int i=0;i<4;i++) shop.Forge.Completed(standard.id);
        Check(shop.Forge.Guaranteed(standard.id) && !shop.Forge.Guaranteed(regular.id) &&
            plan.Copies(99,false,true)==3,"fifth");
        Equip(灰烬循环炉);
        Equip(逆流回收器,0);
        Check(shop.OptionsFor(regular.id).plan.Waiver(true)==45 && shop.Forge.Upkeep==0,"waiver cap");
        Equip(月纹精铸炉);
        var precise=new CraftOptions(true,0);
        var moon=new CraftOptions(precise,new ForgePlan(shop.Forge,standard,precise));
        Check(moon.DurationFactor==1.4f && moon.RequiredAmount(default,5)==6,"moon");
        Equip(星陨天炉);
        Equip(天工刻度盘,2);
        Equip(引火圣徽,3);
        var hero=EquipmentRegistry.Definitions.Single(d=>d.displayName=="诸神黄昏");
        var star=new ForgePlan(shop.Forge,hero,new CraftOptions(true,5));
        Check(star.incense && star.ToolScore(true,true,2)==1.5f && star.ToolScore(true,true,1.5f)==.75f &&
            star.ToolScore(true,false,2)==.75f && star.OrderCost(true,true,2)==1.5f &&
            star.Copies(0,true,false)==1 && star.Required(5,true)==10,"star and dial");
        var tracker=shop.BlueprintProficiency;
        tracker.Grant(hero.id);
        var scrolls=new InventorySystem(2,false);
        for(int i=0;i<9;i++) scrolls.Receive(ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId).ToInventoryItem(35));
        foreach(var track in new[]{BlueprintTrack.Material,BlueprintTrack.Quality,BlueprintTrack.Commerce})
            for(int i=1;i<=3;i++) Check(tracker.TryUpgrade(hero.id,track,i,scrolls),"upgrade");
        for(int i=0;i<100;i++) tracker.RegisterCraft(hero.id,Q.Fine);
        foreach(var gear in tracker.Collection.ForRank(hero.rank).Blueprints)
            for(int i=0;i<9;i++) tracker.Collection.Record(gear,(Q)i,1);
        worker.skills.Add(new GameSkill(EquipmentSpecializationRules.SkillIdForCategory(hero.category),"剑",SkillType.Production,3));
        shop.SetOptions(hero.id,new CraftOptions(true,5));
        var top=EquipmentCraftQualityRules.Evaluate(hero,worker,tracker,2,shop.OptionsFor(hero.id),2);
        Check(top.totalScore==12 && top.researchScore==.5f && top.toolScore==1.5f,"max build "+top.totalScore);
        var blessing=shop.Blessing;
        blessing.RecordCraft(Q.Fine,1,true);
        blessing.RecordCraft(Q.Excellent,1,true);
        blessing.RecordCraft(Q.Holy,1,true);
        Check(blessing.ChargeFor(BlessingKind.Forge)==3,"incense carry");
        var tech=new GlobalTechnology();
        tech.Maximize(GlobalTechnology.ChargeTech(BlessingKind.Forge));
        blessing.BindTechnology(tech);
        blessing.RecordCraft(Q.Excellent,4,true);
        Check(blessing.ChargeFor(BlessingKind.Forge)==11,"base + 50% + 50%");
        blessing.AddCharge(60);
        Check(blessing.TryActivate(),"activate");
        blessing.RecordCraft(Q.Holy,3,true);
        Check(blessing.ChargeFor(BlessingKind.Forge)==1,"preserve surplus without charging while active");
        Equip(恒温熔炉);
        Equip(双刃锻模,1);
        var blade=EquipmentRegistry.Definitions.First(d=>(d.category=="剑" || d.category=="匕首") && BlueprintCatalog.For(d.id).Level(T.实用)>=0);
        Check(shop.OptionsFor(blade.id).plan.Double(false)==30 &&
            shop.OptionsFor(hero.id).plan.Double(false)==20,"blade blueprint preference");
        Equip(空,1);
        Check(shop.OptionsFor(blade.id).plan.Double(false)==0,"unequip clears preview");
        var hot=shop.OptionsFor(regular.id).plan;
        Check(hot.focus==70 && hot.score==.75f,"furnace");
        foreach(int focus in new[]{0,15,45,70,85})
        for(int n=-4;n<=48;n++)
        foreach(bool upgrade in new[]{false,true})
        {
            var probs=EquipmentCraftQualityRules.GetEffectiveProbabilities(n/4f,2,1,upgrade,focus);
            Check(Math.Abs(probs.Sum()-100)<.001 && probs.Min()>=0,"distribution");
        }
        Check(EquipmentCraftQualityRules.GetEffectiveProbabilities(12,2,1,true)[8]==5 &&
            EquipmentCraftQualityRules.GetEffectiveProbabilities(12,1,1)[8]==0,"holy");
        Check(Math.Abs(EquipmentCraftQualityRules.GetEffectiveProbabilities(3,2,1,false,70)[2]-80.2)<.001,"focus");
        foreach(int score in new[]{3,4,5}) Debug.Log($"forge focus {score} "+string.Join(",",
            EquipmentCraftQualityRules.GetEffectiveProbabilities(score,2,1,false,70).Select(p=>p.ToString("0.000"))));
        Equip(泰坦锻造机);
        Equip(引火圣徽,4);
        foreach(var req in standard.craftRequirements.Where(r=>!r.isTool))
            worker.skills.Add(new GameSkill(req.id,req.displayName,SkillType.Production,req.level));
        shop.BlueprintProficiency.Grant(standard.id);
        var bag=InventorySystem.FieldBag();
        foreach(var req in standard.materialRequirements)
        {
            var item=ItemRegistry.CreateInstance(req.id);
            item.SetQuality(ItemQuality.Perfect);
            bag.Receive(item.ToInventoryItem(req.amount));
        }
        Check(shop.TryGetBlueprintQualityPreview(F,standard,bag,ItemQualityRules.AllMask,false,out var preview,out var err),err);
        Check(shop.TryEnqueueBlueprint(F,standard,bag,out err),err);
        var queued=shop.GetQueue(F).Single();
        Check(!shop.ChangeForge(铁匠手锤,-1,out _) && shop.TryCancelJob(F,queued.id,bag,out err),err);
        Check(shop.TryEnqueueBlueprint(F,standard,bag,out err),err);
        queued=shop.GetQueue(F).Single();
        Check(queued.qualityScore==preview.totalScore && queued.durationSeconds==shop.GetBlueprintDurationSeconds(F,standard,bag) &&
            queued.options.plan.incense,"preview");
        for(int i=0;i<3;i++) shop.Forge.Completed(standard.id);
        Check(shop.NextForgeGuaranteed(standard.id) && !shop.NextForgeGuaranteed(regular.id),"predict queued fourth");
        shop.Forge.Completed(standard.id);
        Check(!shop.NextForgeGuaranteed(standard.id),"queued fifth already guaranteed");
        for(int i=0;i<bag.Capacity-2;i++) bag.Receive(regular.CreateInstance().ToInventoryItem());
        shop.ExecuteQueue(F,bag);
        Check(shop.GetQueue(F).Single().OutputCount==3 && bag.Used==bag.Capacity-2,"atomic wait");
        var result=queued.equipment.instanceId;
        shop=Reload(shop);
        queued=shop.GetQueue(F).Single();
        Check(queued.options.plan.incense && queued.OutputCount==3 && queued.equipment.instanceId==result &&
            shop.Forge.modules[4]==引火圣徽 && shop.Forge.owned.Count==41,"saved batch");
        bag.RemoveItem(bag.GetItems().First());
        shop.CollectFinished(bag);
        shop.CollectFinished(bag);
        Check(bag.GetItems().Select(e=>e.equipment?.instanceId).Distinct().Count()==bag.Capacity &&
            shop.GetQueue(F).Count==0 && shop.Forge.consecutive==0 && !shop.CanChangeForge,"stored once and locked");
        shop.BeginDay();
        Check(shop.CanChangeForge,"next turn");
        Check(shop.BlueprintProficiency.Collection.Total(standard.id)==3,"triple collection");
        Check(shop.ChangeForge(灰烬循环炉,0,out err),err);
        var inputs=new InventorySystem(2,false);
        var recipe=EquipmentRegistry.Find("iron_sword_001");
        foreach(var req in recipe.craftRequirements.Where(r=>!r.isTool))
            worker.skills.Add(new GameSkill(req.id,req.displayName,SkillType.Production,req.level));
        shop.BindArtisan(worker);
        shop.BlueprintProficiency.Grant(recipe.id);
        int free=0;
        for(int i=0;i<24;i++)
        {
            int before=inputs.GetItems().Where(e=>e.item!=null).Sum(e=>e.quantity);
            int total=0;
            foreach(var req in recipe.materialRequirements)
            {
                var item=ItemRegistry.CreateInstance(req.id);
                item.SetQuality(ItemQuality.Perfect);
                inputs.Receive(item.ToInventoryItem(req.amount));
                total+=req.amount;
            }
            inputs.Receive(ItemRegistry.CreateInstance(CraftRelic.Id(1)).ToInventoryItem(1));
            shop.SetOptions(recipe.id,new CraftOptions(false,1));
            Check(shop.TryEnqueueBlueprint(F,recipe,inputs,out err),err);
            var j=shop.GetQueue(F).Single();
            shop.BeginDay();
            shop.ExecuteQueue(F,inputs);
            if(j.waived) free++;
            Check(inputs.GetQuantity(CraftRelic.Id(1))==0 &&
                inputs.GetItems().Where(e=>e.item!=null).Sum(e=>e.quantity)==before+(j.waived?total:0),"all-or-nothing inputs");
        }
        Check(free>0 && free<24,"waiver sample");
        Debug.Log("PASS forge tools, 33 modules, charging, focus, cancellation, full warehouse, save and triple batch");
    }
}
