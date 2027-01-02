// 与 Assets/Scripts 一同复制到隔离 Unity 工程，执行 ProcessingChecks.Run。
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using static ForgeId;
using O=EquipmentProcessingOption;
using F=BlacksmithFunction;
using T=BlueprintTrait;
using Q=EquipmentQuality;

public static class ProcessingChecks
{
    static void Check(bool ok,string message)
    {
        if(!ok) throw new InvalidOperationException("加工测试 · "+message);
    }
    static BlacksmithWorkshopSystem Load(BinaryReader reader) =>
        (BlacksmithWorkshopSystem)new WorldArchive(reader).Transfer(typeof(BlacksmithWorkshopSystem));
    static BlacksmithWorkshopSystem Reload(BlacksmithWorkshopSystem source)
    {
        using var stream=new MemoryStream();
        using var output=new BinaryWriter(stream);
        new WorldArchive(output).Transfer(typeof(BlacksmithWorkshopSystem),source);
        output.Flush();
        stream.Position=0;
        using var input=new BinaryReader(stream);
        return Load(input);
    }
    public static void Legacy(string file)
    {
        using var reader=new BinaryReader(File.OpenRead(file));
        var shop=Load(reader);
        var job=shop.GetQueue(F.Processing).Single();
        Check(job.processingPlan==null && job.elapsedSeconds==25 && job.equipment.processMarks==0 &&
            shop.processingSpent==40 && shop.ProcessingTools.main==铁匠磨石,"旧队列");
        Check(Reload(shop).GetQueue(F.Processing).Single().equipment.processMarks==0,"旧装备重存");
        Debug.Log("PASS previous processing archive");
    }
    public static void Run()
    {
        var state=UnityEngine.Random.state;
        try {UnityEngine.Random.InitState(2407);Validate();}
        finally {UnityEngine.Random.state=state;}
    }
    static void Validate()
    {
        var shop=new BlacksmithWorkshopSystem(false);
        var worker=new GameCharacter{health=1,level=40,productionExperience=ArtisanGrowth.ExperienceForLevel(40),productionProfessionId=ProductionProfessionRegistry.Id};
        foreach(var branch in ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing).branches)
            if(branch.id=="gem" || branch.id=="craftsmanship")
                foreach(var node in branch.nodes) worker.skills.Add(new GameSkill(node.id,node.id,SkillType.Production,node.tier));
        shop.BindArtisan(worker);
        var parts=ForgePart.ProcessingParts;
        Check(parts.Length==37 && parts.Count(x=>x.Main)==8,"清单");
        Check(BlacksmithFunctionRules.Stations.All(st=>shop.RackFor(st).Main==null),"empty stations");
        foreach(var p in parts)
        {
            Check(shop.UnlockPart(p.id) && !shop.UnlockPart(p.id),"reward unlock "+p.Name);
        }
        void Equip(ForgeId id,int slot=-1)=>Check(shop.ChangeForge(id,slot,out var msg,true),msg);
        Equip(铁匠磨石);
        var gear=EquipmentRegistry.Find("iron_sword_001").CreateInstance();
        gear.SetQuality(Q.Fine);
        gear.processingPoints=1;
        gear.socketCount=0;
        Check(!shop.ChangeForge(天衡精工机,-1,out _),"禁止跨工位");
        foreach(var p in parts.Where(x=>!x.Main))
            Check(parts.Any(t=>t.Main && t.tier>=p.tier && (t.slots.Contains(p.kind)||t.slots.Contains('万'))),"不可装配 "+p.id);
        Equip(银星精工台);
        var silver=shop.ProcessingFor(gear,O.Polish);
        Check(silver.keepFailure==35 && silver.keepSuccess==15 && silver.Chance(worker,gear,true)==37 &&
              silver.Factor==1.4f,"银星最后1点");
        gear.processingPoints=2;
        Check(shop.ProcessingFor(gear,O.Polish).Chance(worker,gear,true)==37,"不按点数修正");
        Check(shop.ToolUpkeep==40 && shop.DailyCapacity(F.Forging)==100 && shop.DailyCapacity(F.Socketing)==135 &&
            shop.DailyCapacity(F.Enchanting)==100,"独立产能");
        Equip(弹性夹具,1);
        Check(shop.ProcessingFor(gear,O.Socket).keepFailure==60,"失败保护");
        gear.traits=new BlueprintTraits(T.潜力);
        Equip(潜能导芯,2);
        Check(shop.ProcessingFor(gear,O.Socket).keepFailure==80,"免耗上限");
        Equip(金刚钻床);
        Check(!shop.ChangeForge(星纹刻针,2,out _,true),"等级限制");
        Check(shop.ProcessingFor(gear,O.Socket).Chance(worker,gear,false)==100,"开孔必成");
        Equip(天衡精工机);
        Equip(王者印玺,3);
        Equip(星钻钻头,2);
        Equip(永恒转子,4);
        Check(shop.ToolUpkeep==240 && shop.DailyCapacity(F.Processing)==280,"模块产能");
        gear.traits=new BlueprintTraits(T.英雄);
        gear.socketCount=4;
        gear.processingPoints=2;
        var plan=shop.ProcessingFor(gear,O.Socket);
        Check(plan.Chance(worker,gear,false)==95 && plan.restore==2 && plan.extra==0,"天衡");
        var j=new BlacksmithJob{equipment=gear,processingOption=O.Socket,processingPlan=plan};
        for(int i=0;i<30 && gear.SocketLevel<5;i++)
        {
            gear.processingPoints=2;
            plan.Process(j);
        }
        Check(gear.GemBoost==10 && gear.ProcessBodyBonus==10,"王者印玺");
        gear.processingPoints=1;
        var op=shop.ProcessingFor(gear,O.Polish);
        j.processingOption=O.Polish;
        for(int i=0;i<30 && gear.processingPoints==1;i++) op.Process(j);
        Check(gear.processingPoints==2 && shop.ProcessingFor(gear.Copy(),O.Polish).restore==0,"耗尽恢复仅一次");
        Equip(银星精工台);
        Equip(星纹刻针,2);
        gear.traits=new BlueprintTraits(T.时尚,T.魔法);
        gear.RefreshRuneSlots();
        int fixedSlots=gear.runeSlotCount;
        gear.magicCapacity=0;
        gear.decorationPoints=0;
        gear.socketCount=2;
        j.processingOption=O.Socket;
        while(gear.SocketLevel<3)
        {
            gear.processingPoints=2;
            shop.ProcessingFor(gear,O.Socket).Process(j);
        }
        Check(gear.runeSlotCount==fixedSlots && gear.magicCapacity==1 && gear.decorationPoints==1,"星纹双特性");
        Equip(百炼钢模,2);
        gear.traits=new BlueprintTraits(T.实用);
        gear.SetQuality(Q.Damaged);
        gear.processingPoints=2;
        j.processingOption=O.Polish;
        j.guaranteedPolish=true;
        for(int i=0;i<2;i++) shop.ProcessingFor(gear,O.Polish).Process(j);
        Check(gear.ProcessBodyBonus==15,"百炼不重复");
        Equip(月辉分光台);
        var recipe=GemRegistry.Find("gem_1");
        var bag=new InventorySystem(2,false);
        shop.BlueprintProficiency.Grant(recipe.id);
        InventoryItem Raw(int a,int b,int c)
        {
            var raw=ItemRegistry.CreateInstance(recipe.materialRequirements[0].definitionId);
            raw.rawGemAttributes=new RawGemAttributes{quality=a,luster=b,pattern=c};
            return raw.ToInventoryItem();
        }
        var low=Raw(180,110,260);
        var high=Raw(250,240,200);
        bag.Receive(low);bag.Receive(high);
        Check(bag.SelectGemMaterials(recipe,GemPick.综合最高,null,out var best) && best.Single()==high,"选料");
        Check(bag.SelectGemMaterials(recipe,GemPick.花纹,null,out var dark) && dark.Single()==low,"优先花纹");
        Check(GemCraftingSystem.Preview(recipe,dark,worker,shop.GemPlan(1),out var mix) &&
            mix.protectedIndex==1 && mix.values.SequenceEqual(new[]{175,140,255}) && mix.Chance(1)==0,"月辉自动补强");
        Check(GemCraftingSystem.CreateWithTools(recipe,dark,worker,shop.GemPlan(1),out var gem,out var error,(a,b)=>a) &&
            gem.gemAttributes.luster==140 && gem.gemAttributes.quality<175,error);
        Check(shop.TryEnqueueGemBlueprint(recipe,bag,out error,1,GemPick.仓库顺序,dark),error);
        Check(!shop.TryEnqueueGemBlueprint(recipe,bag,out _,1,GemPick.仓库顺序,dark) && bag.GetItems().Contains(high),"原料不可二次使用");
        Check(!shop.ChangeForge(星冠万象仪,-1,out _,true) && shop.CanChangeForge,"加工锁");
        Check(shop.TryCancelJob(F.Processing,shop.GetQueue(F.Processing).Single().id,bag,out error) &&
            bag.GetItems().Any(v=>v.item.instanceId==low.item.instanceId),error);
        Equip(星冠万象仪);
        var advanced=GemRegistry.Find("gem_25");
        InventoryItem Stone(int v)=>GemRegistry.CreateInstance("gem_23",new GemAttributes{quality=v,luster=v,pattern=v}).ToInventoryItem();
        var stones=new[]{Stone(100),Stone(200)};
        Check(GemCraftingSystem.Preview(advanced,stones,worker,shop.GemPlan(5),out mix) && mix.values.All(v=>v==180),"最高属性继承");
        Check(!GemCraftingSystem.Preview(advanced,new[]{stones[0],stones[0]},worker,shop.GemPlan(5),out _),"同一实例不可重复");
        Equip(双面切割盘,0);
        Equip(碎晶分离器,1);
        Equip(珠宝镶座,3);
        var field=InventorySystem.FieldBag();
        field.Receive(Raw(100,110,120));
        Check(shop.TryEnqueueGemBlueprint(recipe,field,out error),error);
        var queued=shop.GetQueue(F.Processing).Single();
        Check(queued.processingPlan.twice==20 && queued.processingPlan.free==8,"双产和免耗");
        for(int i=0;i<field.Capacity-1;i++) field.Receive(gear.Duplicate().ToInventoryItem());
        var seed=0;
        for(;seed<100000;seed++)
        {
            UnityEngine.Random.InitState(seed);
            GemCraftingSystem.CreateWithTools(recipe,queued.consumedMaterials,worker,queued.processingPlan,out _,out _);
            var probe=new BlacksmithJob();
            queued.processingPlan.FinishGem(probe);
            if(probe.OutputCount==2 && probe.waived) break;
        }
        Check(seed<100000,"双产免耗样本");
        UnityEngine.Random.InitState(seed);
        shop.ExecuteQueue(F.Processing,field);
        Check(queued.Progress==1 && queued.OutputCount==2 && queued.waived && field.Used==field.Capacity-1,"整批等待");
        shop=Reload(shop);
        Check(shop.ProcessingTools.main==星冠万象仪 && shop.ProcessingTools.owned.Count==37 && !shop.CanChangeProcessing,"工具存档");
        field.RemoveItem(field.GetItems().First());
        shop.CollectFinished(field);
        shop.CollectFinished(field);
        var made=field.GetItems().Where(e=>e.item?.type==ItemType.Gem).ToArray();
        Check(made.Length==2 && made[0].item.instanceId!=made[1].item.instanceId &&
            field.Pending.Count==1 && field.Pending[0].item.type==ItemType.RawGem && shop.GetQueue(F.Processing).Count==0,"双产、免耗、满仓待领取");
        Check(!shop.CanChangeProcessing,"当日锁");
        shop.BeginDay();
        Check(shop.CanChangeProcessing,"次日解锁");
        gear.traits=new BlueprintTraits(T.闪耀);
        bag.Receive(gear.ToInventoryItem());
        bag.Receive(gem.ToInventoryItem());
        int boost=gear.GemBoost;
        Check(shop.TryEnqueueGemSocket(gear,bag.GetItems().Single(x=>x.item==gem),bag,out error),error);
        shop.FinishDay(bag);
        Check(gear.SocketedGem!=null && gear.GemBoost==boost+15,"镶座");
        Check(shop.TryRemoveGem(gear,bag,out error),error);
        shop=Reload(shop);
        var recovery=shop.GetQueue(F.Forging).Single();
        gear=recovery.equipment;
        Check(recovery.gem==gear.SocketedGem && gear.GemBoost==boost+15 && gear.ProcessBodyBonus==15 &&
            (gear.processMarks&ProcessMark.Recharge)!=0,"持久化加工结果");
        shop.FinishDay(bag);
        var recovered=bag.GetItems().Where(x=>x.item?.instanceId==gem.instanceId).ToList();
        Check(gear.SocketedGem==null && gear.GemBoost==boost && recovery.salvageDrops.Count==recovered.Count &&
            recovered.All(x=>x.item.gemAttributes.luster==140),"锻造回收宝石");
        var set=new InventorySystem(2,false);
        var trial=EquipmentRegistry.Find("iron_sword_001").CreateInstance();
        trial.SetQuality(Q.Poor);
        trial.processingPoints=2;
        var req=EquipmentRefinementRules.GetRequirements(trial).First();
        for(int i=0;i<2;i++)
        {
            set.Receive(ItemRegistry.CreateInstance(req.ItemId).ToInventoryItem(1));
            if(i==0) set.Receive(trial.ToInventoryItem());
            shop.BeginDay();
            if(i==0) Equip(铁匠磨石);
            Check(shop.TryEnqueue(F.Processing,trial,set,O.Polish,out error),error);
            var attempt=shop.GetQueue(F.Processing).Single();
            attempt.guaranteedPolish=true;
            for(int n=0;n<1000;n++)
            {
                UnityEngine.Random.InitState(n);
                if((UnityEngine.Random.Range(0,100)<20)!=(i==0)) continue;
                UnityEngine.Random.InitState(n);
                break;
            }
            shop.ExecuteQueue(F.Processing,set);
            shop.CollectFinished(set);
            Check(attempt.waived==(i==0) && set.GetQuantity(req.ItemId)==1,"精锻辅料只返一次");
        }
        Debug.Log("PASS processing tools, silver, moon, point protections, gems, storage and reload");
    }
}
