// 将本文件、游戏脚本和 Resources/Data 放入隔离 Unity 工程，执行 MagicToolChecks.Run。
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using static ForgeId;
using F=BlacksmithFunction;
using T=BlueprintTrait;
using O=EquipmentProcessingOption;
using Rng=UnityEngine.Random;

public static class MagicToolChecks
{
    const F Magic=F.Enchanting;
    const DecorationRace Race=DecorationRace.Human;
    static void Check(bool ok,string message)
    {
        if(!ok) throw new InvalidOperationException("魔法工具 · "+message);
    }
    static A Reload<A>(A source)
    {
        using var stream=new MemoryStream();
        using var output=new BinaryWriter(stream);
        new WorldArchive(output).Transfer(typeof(A),source);
        output.Flush();
        stream.Position=0;
        using var input=new BinaryReader(stream);
        return (A)new WorldArchive(input).Transfer(typeof(A));
    }
    static EquipmentItem Gear()
    {
        var gear=EquipmentRegistry.Find("iron_sword_001").CreateInstance();
        gear.processingPoints=gear.decorationPoints=3;
        gear.magicCapacity=0;
        return gear;
    }
    public static void Run()
    {
        var state=Rng.state;
        try {Rng.InitState(61012); Validate();}
        finally {Rng.state=state;}
    }
    static void Validate()
    {
        var shop=new BlacksmithWorkshopSystem(false);
        var worker=new GameCharacter{health=1,level=40,productionExperience=ArtisanGrowth.ExperienceForLevel(40),
            productionProfessionId=ProductionProfessionRegistry.Id};
        shop.BindArtisan(worker);
        foreach(var b in ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing).branches)
            if(b.id=="art"||b.id=="runes")
                foreach(var node in b.nodes) worker.skills.Add(new GameSkill(node.id,node.id,SkillType.Production,node.tier));
        var parts=ForgePart.MagicParts;
        Check(parts.Length==38 && parts.Count(p=>p.Main)==8 && shop.MagicTools.Main==null,"清单");
        Check(BlacksmithFunctionRules.Stations.All(st=>shop.RackFor(st).Main==null),"empty stations");
        foreach(var p in parts)
        {
            Check(shop.UnlockPart(p.id) && !shop.UnlockPart(p.id),"reward unlock "+p.Name);
            if(!p.Main) Check(parts.Any(t=>t.Main && t.tier>=p.tier && (t.slots.Contains(p.kind)||t.slots.Contains('万'))),"不可装配 "+p.id);
        }
        void Equip(ForgeId id,int slot=-1)=>Check(shop.ChangeForge(id,slot,out var note,Magic),note);
        Equip(秘银刻刀);
        var gear=Gear();
        var bag=new InventorySystem(4,false);
        bag.Receive(gear.ToInventoryItem());
        Check(shop.TryEnqueue(Magic,gear,bag,O.Engrave,out string err),err);
        Check(!shop.ChangeForge(彩羽画笔,-1,out _,F.Decoration)&&shop.CanChangeProcessing,"锁定");
        shop.ExecuteQueue(F.Decoration,bag);
        Check(gear.magicCapacity>=3 && gear.processingPoints==2 && !shop.CanChangeMagic,"刻印");
        shop.BeginDay();
        Equip(双环铭刻仪);
        Equip(聚魔透镜,1);
        Equip(分叉刻针,2);
        Check(!shop.ChangeForge(分叉刻针,1,out _,Magic),"同名");
        int mana=0,slots=0;
        var twin=shop.MagicFor(gear);
        var trial=Gear();
        for(int i=0;i<20000;i++)
        {
            trial.magicCapacity=0;
            trial.processingPoints=1;
            twin.Engrave(trial);
            mana+=trial.magicCapacity;
            slots+=trial.runeSlotCount;
        }
        Check(Math.Abs(mana/20000f-5.55)<.05 && slots==20000*trial.runeSlotCount,"双环平均值");
        Equip(大师绘图台);
        Equip(专注墨水,0);Equip(灵感画架,1);Equip(加厚羊皮纸,2);
        Check(Math.Abs(shop.DrawingCost-114)<.001f,"设计成本");
        var design=shop.MagicFor();
        int specialized=0, high=0;
        for(int i=0;i<10000;i++)
        {
            var d=DecorationDesign.Create(Race,shop.Designs,design);
            if(d.targets.Length==1){specialized++;Check(d.boosts[0]>=36 && d.boosts[0]<=46,"主风格");}
            if(DecorationRegistry.Find(d.targets[0]).rank==4) high++;
            Check(d.uses>=7 && d.uses<=11,"额外次数");
        }
        Check(Math.Abs(specialized-6500)<200 && Math.Abs(high-3889)<200,"设计分布");
        const string material="deco_item_0_4";
        bag.Receive(ItemRegistry.CreateInstance(material).ToInventoryItem(100));
        Check(shop.TryEnqueueDesign(bag,Race,out err),err);
        shop.Tick(50,bag);
        shop=Reload(shop);
        shop.Tick(64,bag);
        Check(shop.Designs.Single().uses>=7 && shop.MagicTools.owned.Count==38,"跨轮存档");
        Equip(神彩天工台);Equip(神来之笔,0);Equip(留白画框,1);Equip(加厚羊皮纸,2);Equip(宫廷画架,3);Equip(永动星核,4);
        gear.traits=new BlueprintTraits(T.时尚);
        var style=shop.MagicFor(gear);
        var sheet=new DecorationDesign{uses=2,race=Race,title="测试",targets=new[]{"deco_human_1"},boosts=new[]{41}};
        shop.Designs.Add(sheet);
        Check(shop.StyleCost(gear,null)==150 && shop.StyleCost(gear,sheet)==100 &&
            shop.ToolUpkeep==290 && shop.DailyCapacity(F.Decoration)==290,"产能、维护与用料");
        var odds=new DecorationOdds(Race,3,sheet,style);
        Check(Math.Abs(odds.chance.Max()-75)<1e-6 && style.KeepStyle(false,true)==50 && style.StyleBonus==25,"毕业套装");
        foreach(var main in parts.Where(p=>p.Main))
        for(int l=0;l<4;l++)
        for(int i=0;i<150;i++)
        {
            var rack=new ForgeRack{main=main.id,modules=new[]{柔毛笔尖,流金丝线,宫廷画架,神来之笔}};
            var plan=new MagicPlan(rack,gear);
            var s=i%3==0?null:DecorationDesign.Create(Race,shop.Designs,design);
            var o=new DecorationOdds(Race,l,s,plan);
            Check(Math.Abs(o.chance.Sum()+o.failure-100)<1e-6 && o.chance.Min()>=0 && o.chance.Max()<=75.00001,"概率守恒");
            for(int k=0;k<o.styles.Count;k++) if(o.styles[k].rank>l+1) Check(o.chance[k]==0,"越阶");
        }
        var prior=DecorationRegistry.StylesFor(Race)[1];
        gear.SetDecorationStyle(prior);
        gear.styleBonus=10;
        var first=new BlacksmithJob{equipment=gear,design=sheet};
        style.Decorate(first,null);
        Check(gear.DecorationStyle==prior && gear.styleBonus==10,"失败保留");
        style.Decorate(first,odds.styles[0]);
        Check(gear.DecorationBoost==40 && Reload(gear).styleBonus==25,"成功覆盖");
        Equip(百花织机);Equip(节彩墨盒,0);Equip(流金丝线,1);
        var bulk=shop.MagicFor(gear);
        Check(bulk.FreeMaterials==30 && bulk.HighRank==25,"免耗封顶");
        var field=InventorySystem.FieldBag();
        field.Receive(gear.ToInventoryItem());
        field.Receive(ItemRegistry.CreateInstance(material).ToInventoryItem(10));
        Check(shop.TryEnqueueDecoration(gear,field,Race,out err),err);
        var order=shop.GetQueue(Magic).Single();
        int free=field.Capacity-field.Used;
        for(int i=0;i<free;i++) field.Receive(gear.Duplicate().ToInventoryItem());
        for(int i=0;i<100;i++)
        {
            Rng.InitState(i);
            _=Rng.value;
            if(Rng.Range(0,100)>=30) continue;
            Rng.InitState(i);break;
        }
        shop.Tick(10000,field);
        int left=gear.decorationPoints;
        Check(order.waived && order.processingApplied && field.GetQuantity(material)==8,"满仓未返");
        shop.CollectFinished(field);
        field.RemoveItem(field.GetItems().First(x=>x.equipment!=null));
        shop.CollectFinished(field);
        shop.CollectFinished(field);
        Check(gear.decorationPoints==left && field.GetQuantity(material)==10 && shop.CanChangeMagic,"免耗入库只返一次");
        Equip(万象魔典);Equip(深渊魔眼,0);Equip(起源罗盘,1);Equip(虚空容器,2);Equip(秘法星盘,3);Equip(回旋刻轮,4);
        var sword=Gear();
        sword.traits=new BlueprintTraits(T.魔法,T.英雄);
        sword.magicCapacity=10;sword.RefreshRuneSlots();
        var book=shop.MagicFor(sword);
        var four=RuneRegistry.Definitions.First(r=>r.magic==4);
        // 旧档中三枚符文已经付款，仍按原魔力折扣结算。
        ((List<BlacksmithJob>)shop.GetQueue(Magic)).Add(new BlacksmithJob
        {
            function=Magic,equipment=sword,worker=shop.Artisan,magicPlan=book,processingOption=O.Enchant,
            runes=new(){four.CreateInstance(),four.CreateInstance(),four.CreateInstance()},durationSeconds=10
        });
        shop=Reload(shop);
        sword=shop.GetQueue(Magic).Single().equipment;
        shop.Tick(10000,bag);
        Check(sword.magicValue==10 && Reload(sword).RuneMagicCost==10 && sword.processingPoints==3,"虚空容器");
        Equip(星轨法阵);
        var one=new[]{RuneRegistry.Definitions.First(r=>r.magic==1).CreateInstance()};
        sword.magicCapacity=11;
        Check(!RuneSocketSystem.CanSocketRunes(sword,one,out _,shop.MagicFor(sword)),"移除折扣重新检查");
        Check(RuneSocketSystem.TryUnsocketRune(sword,sword.socketedRunes[0],out err)&&sword.magicValue==6,"重新分配折扣");
        Check(RuneSocketSystem.TrySocketRunesDirect(sword,one,out err,shop.MagicFor(sword))&&sword.magicValue==9,"整件换工具");
        var set="渡鸦 双狼 神驹 女武神 雷神 龙牙 虹桥".Split(' ').Select(n=>RuneRegistry.Definitions.Single(r=>r.displayName==n).CreateInstance()).ToArray();
        var hero=EquipmentRegistry.Definitions.First(d=>d.rank==7).CreateInstance();hero.magicCapacity=20;
        Check(RuneSocketSystem.TrySocketRunesDirect(hero,set,out err,book),err);
        var active=hero.ActiveResonances;
        Check(active.Count==2 && active.All(r=>r.requiredCount==6 && book.ResonanceBoost(r,2,0)==(r.Origin?100:80)),"大型共鸣");
        Check(hero.ResonanceCombatStats.attackPower>RuneResonanceRules.SumBonuses(active).attackPower,"实战属性");
        Debug.Log($"PASS magic tools · {specialized}/10000 专精，{high}/10000 四阶主风格，双环平均 {mana/20000f} 魔力 {slots/20000f} 槽");
    }
}
