using System;
using System.Collections.Generic;
using System.Linq;
using Random = System.Random;

// 同一订单的所有成品共享一份实耗。只有发放节俭返料时修改，之后只读。
// 没有此记录的战利品、商购物品和旧档按原图纸计算。空记录表示免耗。
[Serializable]
internal sealed class ForgeInputs
{
    internal int copies;
    internal Dictionary<string,int> paid = new();

    internal ForgeInputs(List<InventoryItem> materials,int copies,bool waived)
    {
        this.copies=copies;
        if(waived) return;
        foreach(var stack in materials)
        {
            if(stack.item==null || !InventorySystem.IsMaterial(stack.item.type)) continue;
            string id=stack.item.definitionId;
            paid.TryGetValue(id,out int n);
            paid[id]=n+stack.quantity;
        }
    }

    internal void Returned(string id,int n)
    {
        if(paid.TryGetValue(id,out int cost)) paid[id]=Math.Max(0,cost-n);
    }
}

internal static class EquipmentSalvage
{
    // 按破损至圣灵排列。材料按份判，圣遗物按件判。
    private static readonly (int rate,int normal,int perfect,int relic)[] rates =
    {
        (40,100,0,0),(40,95,0,0),(45,85,0,0),(45,65,2,0),(45,40,8,0),
        (50,20,20,5),(50,8,40,15),(50,3,65,40),(50,0,90,100)
    };
    private static readonly int[][] relicWeights =
    {
        new[]{100}, new[]{80,20}, new[]{35,55,10}, new[]{10,35,45,10},
        new[]{0,15,40,35,10}, new[]{0,0,20,45,35}, new[]{0,0,0,25,75}
    };

    internal static int Capacity(int rank) => (EconomyRules.ForgeSeconds(rank)+4)/5;
    internal static (int rate,int normal,int perfect,int relic) Rates(EquipmentItem e) =>
        rates[(int)EquipmentQualityRules.ClampQuality(e.quality)];

    internal static int SupplyChance(EquipmentQuality quality) => quality switch
    {
        EquipmentQuality.Fine=>15, EquipmentQuality.Excellent=>25, EquipmentQuality.Epic=>40,
        EquipmentQuality.Legendary=>55, EquipmentQuality.Mythic=>70, EquipmentQuality.Holy=>85, _=>0
    };

    // 加工品抽一个配方种类，精良升史诗所需的双份主料不改变权重。
    internal static IReadOnlyList<EquipmentRefinementRequirement> Supplies(EquipmentItem e) =>
        SupplyChance(e.quality)==0 ? Array.Empty<EquipmentRefinementRequirement>() :
        EquipmentRefinementRules.GetRequirements(e.category,e.type,e.rank);

    // 只按最终风格计算一次。与装饰消耗相同，先用面值较大的同族物品，未满一件的余值舍弃。
    internal static IEnumerable<(ItemDefinition item,int count)> Decorations(EquipmentItem e)
    {
        var style=e.DecorationStyle;
        if(style==null) yield break;
        int value=40*e.rank;
        for(int tier=Math.Max(style.rank,ItemRegistry.MaterialTier(e.rank));tier>=1;tier--)
        {
            var item=ItemRegistry.Find($"deco_item_{(int)style.race}_{tier}");
            int unit=item.decorationAttributes.decorationValue;
            if(value>=unit) yield return (item,value/unit);
            value%=unit;
        }
    }

    internal static int Intact(GameItem item) => item.type==ItemType.Gem
        ? 90-5*Math.Clamp(item.rank,1,5)
        : item.runeAttributes is RuneDefinition rune ? 50+10*rune.rank : 0;

    // 整件回收和单独取出共用同一次判定。符文原始位阶决定残片位阶，倾向重新抽取。
    internal static GameItem RecoverSocket(GameItem part,Random rng)
    {
        if(part==null || rng.Next(100)>=Intact(part)) return null;
        if(part.type==ItemType.Gem) return part;
        int capacity=rng.Next(100) switch
        {
            <50=>1, <80=>2, <92=>3, <97=>4, <99=>5, _=>6
        };
        return ManaShard.Get(part.runeAttributes.rank,capacity,rng.Next(ManaShard.Affinities),
            rng.Next(1,ManaShard.MaxAffinityLevel+1)).item.CreateInstance();
    }

    internal static int RelicTier(int rank,int roll)
    {
        var weights=relicWeights[EquipmentQualityRules.ClampRank(rank)-1];
        for(int i=0;i<weights.Length;i++)
            if((roll-=weights[i])<0) return i+1;
        throw new ArgumentOutOfRangeException(nameof(roll));
    }

    internal static bool Modified(EquipmentItem e) =>
        e.processingLevel>0 || e.enchantmentLevel>0 || e.decorationLevel>0 ||
        e.decorationStyleRank>0 || e.skyAnvilUsed || e.processMarks!=0;

    internal static bool Eligible(InventoryItem item) => item?.quantity==1 &&
        item.equipment is {isLocked:false} e && EquipmentRegistry.Find(e.definitionId)?.materialRequirements.Count>0;

    // 先扣节料，再按标准配方封顶，最后按单双三产均分。预览和结算使用同一分数。
    internal static IEnumerable<(string id,int numerator,int denominator)> Materials(EquipmentItem e)
    {
        var inputs=e.forgeInputs;
        int count=inputs?.copies??1;
        int rate=Rates(e).rate;
        foreach(var part in EquipmentRegistry.Find(e.definitionId).materialRequirements)
        {
            int paid=part.amount;
            if(inputs!=null)
            {
                if(!inputs.paid.TryGetValue(part.id,out var n)) continue;
                paid=Math.Min(paid,n);
            }
            if(paid>0) yield return (part.id,paid*rate,100*count);
        }
    }

    internal static List<InventoryItem> Roll(EquipmentItem e, Random rng)
    {
        var drops=new List<InventoryItem>();
        var odds=Rates(e);
        // 随机起点，逐项传递余数。每种材料的期望不变，总量只在上下两个整数间浮动。
        int carry=rng.Next(100*(e.forgeInputs?.copies??1));
        foreach(var part in Materials(e))
        {
            carry+=part.numerator;
            int count=carry/part.denominator;
            carry%=part.denominator;
            int normal=0,perfect=0;
            for(int i=0;i<count;i++)
            {
                int roll=rng.Next(100);
                if(roll<odds.normal) normal++;
                else if(roll>=100-odds.perfect) perfect++;
            }
            void Add(ItemQuality grade,int n)
            {
                if(n<=0) return;
                var item=ItemRegistry.CreateInstance(part.id);
                item.SetQuality(grade);
                drops.Add(item.ToInventoryItem(n));
            }
            Add(ItemQuality.Normal,normal);
            Add(ItemQuality.Fine,count-normal-perfect);
            Add(ItemQuality.Perfect,perfect);
        }
        int chance=SupplyChance(e.quality);
        if(chance>0 && rng.Next(100)<chance)
        {
            var supplies=Supplies(e);
            var part=supplies[rng.Next(supplies.Count)];
            drops.Add(ItemRegistry.CreateInstance(part.ItemId).ToInventoryItem());
        }
        foreach(var (item,count) in Decorations(e))
            drops.Add(item.CreateInstance().ToInventoryItem(count));
        void Recover(List<GameItem> items)
        {
            if(items==null) return;
            foreach(var item in items)
            {
                var recovered=RecoverSocket(item,rng);
                if(recovered!=null) drops.Add(recovered.ToInventoryItem());
            }
        }
        Recover(e.socketedGems);
        Recover(e.socketedRunes);
        if(odds.relic>0 && rng.Next(100)<odds.relic)
        {
            int tier=RelicTier(e.rank,rng.Next(100));
            var relic=CraftRelic.Get(tier,rng.Next(CraftRelic.VariantsPerTier));
            drops.Add(ItemRegistry.CreateInstance(relic.id).ToInventoryItem());
        }
        return drops;
    }

    internal static string Contents(List<InventoryItem> drops) =>
        drops.Count==0 ? "无可回收物" : string.Join("、",drops.Select(x=>
            (InventorySystem.IsMaterial(x.item.type)?x.item.QualityLabel:"")+x.displayName+" ×"+x.quantity));
}

public sealed partial class BlacksmithWorkshopSystem
{
    internal bool QueueSalvage(IReadOnlyList<InventoryItem> selection,InventorySystem inventory,out string message)
    {
        var station=BlacksmithFunction.Forging;
        var worker=NextWorker(station);
        if(worker==null) { message="需要可工作的工匠。"; return false; }
        if(inventory==null || selection==null || selection.Count==0) { message="请先选择装备。"; return false; }
        if(!inventory.TakeForSalvage(selection))
        {
            message="装备已锁定、已离库或缺少配方，请重新选择。";
            return false;
        }

        foreach(var stack in selection)
        {
            QueueJob(new BlacksmithJob
            {
                id=$"blacksmith_job_{serial:D5}", order=serial++, function=station,
                salvage=true, equipment=stack.equipment, worker=worker,
                durationSeconds=EquipmentSalvage.Capacity(stack.equipment.rank)
            });
        }
        CraftAudio.Play(Cue.Work);
        message=$"已将 {selection.Count} 件装备加入回收队列。";
        return true;
    }

    // 按装备预留一枚宝石或全部符文。完工前保持装备原状，取消时可以直接归还。
    internal bool QueueSocketRecovery(EquipmentItem gear,bool gem,
        InventorySystem inventory,out string message)
    {
        const BlacksmithFunction station=BlacksmithFunction.Forging;
        var worker=NextWorker(station);
        if(worker==null) {message="需要可工作的工匠。";return false;}
        if(gear==null || gear.isLocked || inventory==null)
        {
            message="请选择未锁定的装备。";
            return false;
        }
        if(gem ? gear.SocketedGem==null :
            gear.socketedRunes==null || gear.socketedRunes.Count==0 ||
            gear.socketedRunes.Any(r=>r?.runeAttributes==null))
        {
            message=gem?"该装备没有可回收的宝石。":"该装备没有可回收的完整符文组。";
            return false;
        }
        var stack=inventory.GetItems().Find(x=>x.equipment==gear);
        var worn=stack==null ? EquippedAtBase?.Invoke(gear) : null;
        if(worn!=null && worn.equippedItem==gear) worn.SetHeroItem(null);
        else if(stack==null || stack.quantity!=1 || !inventory.TryRemoveItemQuantity(stack,1))
        {
            message="装备已离开基地或正在使用。";
            return false;
        }
        var job=new BlacksmithJob
        {
            id=$"blacksmith_job_{serial:D5}", order=serial++, function=station,
            salvage=true, equipment=gear, worker=worker, durationSeconds=EquipmentSalvage.Capacity(gear.rank)
        };
        if(gem) job.gem=gear.SocketedGem;
        else job.runes.AddRange(gear.socketedRunes);
        QueueJob(job);
        CraftAudio.Play(Cue.Work);
        message=$"{job.DisplayName}已加入{job.ProcessingLabel}队列。";
        return true;
    }

    private bool StoreSocketRecovery(BlacksmithJob job,InventorySystem inventory)
    {
        var gear=job.equipment;
        var gem=job.gem;
        // 按入队快照逐枚独立判定，兼容旧存档中只选部分符文的订单。
        if(job.salvageDrops==null)
        {
            job.salvageDrops=new List<InventoryItem>();
            var rng=new Random(UnityEngine.Random.Range(0,int.MaxValue));
            void Recover(GameItem part)
            {
                var output=EquipmentSalvage.RecoverSocket(part,rng);
                if(output!=null) job.salvageDrops.Add(output.ToInventoryItem());
            }
            if(gem!=null) Recover(gem);
            else foreach(var rune in job.runes) Recover(rune);
        }
        // 满仓时只保留本次判定，待装备和回收物能够一起入库再解除镶嵌。
        var drops=job.salvageDrops;
        inventory.EnsureFreeSlots(drops.Count+1);
        if(!inventory.CanStoreBatch(drops.Append(gear.ToInventoryItem()))) return false;
        if(gem!=null)
        {
            gear.socketedGems.Remove(gem);
            gear.processMarks &= ~ProcessMark.Setting;
            gear.socketedCount=gear.GetUsedSocketCount();
        }
        else
        {
            foreach(var rune in job.runes) RuneSocketSystem.TryUnsocketRune(gear,rune,out _);
        }
        inventory.Receive(gear.ToInventoryItem());
        foreach(var item in drops) inventory.Receive(item);
        int lost=(gem!=null?1:job.runes.Count)-drops.Count;
        string result=gem!=null ? (lost==0?"宝石已完好取出":"宝石已损坏") :
            $"获得魔力残片 {drops.Count} 枚，符文损坏 {lost} 枚";
        completionMessages.Enqueue($"{job.ProcessingLabel} · {job.DisplayName} 已返还，{result}。");
        return true;
    }

    private bool StoreSalvage(BlacksmithJob job,InventorySystem inventory)
    {
        job.salvageDrops??=EquipmentSalvage.Roll(job.equipment,new Random(UnityEngine.Random.Range(0,int.MaxValue)));
        var drops=job.salvageDrops;
        inventory.EnsureFreeSlots(drops.Count);
        if(!inventory.CanStoreBatch(drops)) return false;
        foreach(var entry in drops) inventory.Receive(entry);
        int lost=(job.equipment.socketedGems?.Count??0)+(job.equipment.socketedRunes?.Count??0)
            -drops.Count(x=>x.item.type is ItemType.Gem or ItemType.ManaShard or ItemType.Rune);
        completionMessages.Enqueue($"回收 {job.DisplayName} · {EquipmentSalvage.Contents(drops)}"+
            (lost>0 ? $"，损坏 {lost} 件镶嵌物。" : "。"));
        return true;
    }
}
