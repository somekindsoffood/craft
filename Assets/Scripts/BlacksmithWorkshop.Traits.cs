using System.Collections.Generic;
using UnityEngine;
using static TraitId;

public sealed partial class BlacksmithWorkshopSystem
{
    // 同工艺共享减时，每个特质只取一次。不同工艺不互借减时。
    private float TimeFactor(BlacksmithFunction station, TraitId id)
    {
        if (id != None)
            foreach (var worker in workers[(int)station])
                if (worker?.CanWork == true && worker.trait.id == id) return 1f - worker.trait.Value / 100;
        return 1f;
    }

    // 各项均按同一基础值加算，去除浮点误差，避免进位时多扣产能。
    private static float CapacityFactor(float a,float b,float c=1f,float d=1f,float e=1f) =>
        Mathf.Max(.2f,Mathf.Round((a+b+c+d+e-4f)*10000f)/10000f);

    internal float ManufactureTraits(BlacksmithFunction station, bool precise)
    {
        TraitId specialty = station switch
        {
            BlacksmithFunction.Forging => 炉火纯青,
            BlacksmithFunction.Crafting => 巧手,
            BlacksmithFunction.Socketing => 奇思妙想,
            BlacksmithFunction.Enchanting => 魔力共鸣,
            _ => None
        };
        return CapacityFactor(TimeFactor(station, specialty),TimeFactor(station, 勤勉),
            precise ? TimeFactor(station, 精益求精) : 1);
    }

    internal float ProcessingTraits(BlacksmithFunction station, EquipmentProcessingOption option)
    {
        if (station == BlacksmithFunction.Socketing || option == EquipmentProcessingOption.GemCraft)
            return TimeFactor(station, 宝石巧匠);
        float factor = 1;
        if (option is EquipmentProcessingOption.Polish or EquipmentProcessingOption.Socket or EquipmentProcessingOption.Engrave)
            factor += TimeFactor(station, 精雕细琢)-1;
        if (option is EquipmentProcessingOption.Engrave or EquipmentProcessingOption.Enchant)
            factor += TimeFactor(station, 符文通晓)-1;
        return factor;
    }

    internal static int DecorationCost(int rank, GameCharacter worker) =>
        rank * (100 - TraitPool.WorkBonus(worker, 艺术家));
    internal static float SocketChance(GameCharacter worker) =>
        EquipmentProcessingRules.Chance + TraitPool.WorkBonus(worker, 开孔能手) / 100f;

    internal static string ThriftyBonus(GameCharacter worker, List<InventoryItem> inputs, InventorySystem inventory, ForgeInputs cost = null)
    {
        if (worker?.trait.id != 节俭 || Random.Range(0, 100) >= worker.trait.Points) return "";
        int returned = ReturnScraps(inputs, inventory, cost);
        return returned == 0 ? "" : $" 节俭返还 {returned} 件材料。";
    }

    // 只在成功入库后判定一次。随机无放回选出半数投入，零头向下取整，保留各件品质。
    internal static int ReturnScraps(List<InventoryItem> inputs, InventorySystem inventory, ForgeInputs cost = null)
    {
        int remaining = 0;
        foreach (var item in inputs)
            if (item?.item != null && InventorySystem.IsMaterial(item.item.type)) remaining += item.quantity;
        int count = remaining / 2, needed = count;
        foreach (var item in inputs)
        {
            if (needed <= 0) break;
            if (item?.item == null || !InventorySystem.IsMaterial(item.item.type)) continue;
            int quantity = 0;
            for (int i = 0; i < item.quantity && needed > 0; i++)
                if (Random.Range(0, remaining--) < needed) { quantity++; needed--; }
            if (quantity > 0)
            {
                cost?.Returned(item.item.definitionId,quantity);
                inventory.Receive(item.item.Copy().ToInventoryItem(quantity));
            }
        }
        return count;
    }
}
