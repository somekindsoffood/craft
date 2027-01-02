using System;
using UnityEngine;

// 顺序与技能图集一致。每位大师有自己的初始技能和十级技能。
internal enum ArtisanAction { None, 百工齐作, 炉心余火, 神来一笔, 军团配发, 回火复锻, 触类旁通 }

internal sealed class ArtisanActions
{
    internal const int UnlockLevel = 10;
    internal const int Uses = 3;
    internal const int MainStudy = 15, RelatedStudy = 5;
    private int firstCooldown, secondCooldown;
    private int boostedStation = -1;
    private bool ember;
    private int extraOrders, retries;

    internal static ArtisanAction For(ArtisanMaster master, bool advanced) => master switch
    {
        ArtisanMaster.Edrick => advanced ? ArtisanAction.军团配发 : ArtisanAction.百工齐作,
        ArtisanMaster.Bruen => advanced ? ArtisanAction.回火复锻 : ArtisanAction.炉心余火,
        ArtisanMaster.Vera => advanced ? ArtisanAction.触类旁通 : ArtisanAction.神来一笔,
        _ => ArtisanAction.None
    };

    internal static int Cooldown(ArtisanAction skill) => skill switch
    {
        ArtisanAction.百工齐作 or ArtisanAction.炉心余火 => 5,
        ArtisanAction.神来一笔 or ArtisanAction.回火复锻 => 6,
        ArtisanAction.军团配发 => 7,
        ArtisanAction.触类旁通 => 8,
        _ => 0
    };

    internal static string Description(ArtisanAction skill) => skill switch
    {
        ArtisanAction.百工齐作 => "选择一项工艺，本回合总产能提高 50%。",
        ArtisanAction.炉心余火 => "本回合新锻造完成的每件装备额外获得 1 点强化点。",
        ArtisanAction.神来一笔 => "选择一张已学装备图纸，免费解锁一个符合前置条件的升级节点。",
        ArtisanAction.军团配发 => $"本回合前 {Uses} 单简易或制式装备额外产出 1 件，每单最多 3 件。禁多产和已三产的订单不占次数。",
        ArtisanAction.回火复锻 => $"本回合前 {Uses} 次精锻失败时，按原成功率自动重试一次，仅结算一次消耗。",
        ArtisanAction.触类旁通 => $"选定一张已学装备图纸，熟练度永久 +{MainStudy}，同类别其他已学图纸各 +{RelatedStudy}，上限 100。",
        _ => ""
    };

    internal static bool Advanced(ArtisanAction skill) => skill >= ArtisanAction.军团配发;
    internal int Remaining(ArtisanAction skill) => Advanced(skill) ? secondCooldown : firstCooldown;
    internal bool Ready(GameCharacter smith, ArtisanAction skill) =>
        skill != ArtisanAction.None && smith != null && For(smith.master,Advanced(skill)) == skill &&
        (!Advanced(skill) || smith.level >= UnlockLevel) && Remaining(skill) == 0;

    internal string ActiveLabel(ArtisanAction skill) => skill switch
    {
        ArtisanAction.百工齐作 when boostedStation >= 0 => BlacksmithFunctionRules.StationTitle((BlacksmithFunction)boostedStation) + "产能 +50%",
        ArtisanAction.炉心余火 when ember => "强化点 +1",
        ArtisanAction.军团配发 when extraOrders > 0 => $"还可增产 {extraOrders} 单",
        ArtisanAction.回火复锻 when retries > 0 => $"还可重试 {retries} 次",
        _ => null
    };

    internal void BeginDay()
    {
        firstCooldown = Math.Max(0,firstCooldown-1);
        secondCooldown = Math.Max(0,secondCooldown-1);
        boostedStation = -1;
        ember = false;
        extraOrders = retries = 0;
    }

    internal static int Boosted(int normal) => normal + (normal + 1) / 2;
    internal int Capacity(BlacksmithFunction station, int normal) =>
        boostedStation == (int)station ? Boosted(normal) : normal;

    internal bool Activate(BlacksmithWorkshopSystem shop, ArtisanAction skill, BlacksmithFunction? station=null,
        string recipe=null, BlueprintTrack track=BlueprintTrack.Material, int level=0)
    {
        if (!Ready(shop.Artisan,skill)) return false;
        switch (skill)
        {
            case ArtisanAction.百工齐作:
                if (!station.HasValue || Array.IndexOf(BlacksmithFunctionRules.Stations,station.Value)<0) return false;
                boostedStation = (int)station.Value;
                break;
            case ArtisanAction.炉心余火: ember = true; break;
            case ArtisanAction.军团配发: extraOrders = Uses; break;
            case ArtisanAction.回火复锻: retries = Uses; break;
            case ArtisanAction.神来一笔:
                if (!shop.BlueprintProficiency.TryUpgradeFree(recipe,track,level)) return false;
                break;
            case ArtisanAction.触类旁通:
                if (!shop.BlueprintProficiency.StudyCategory(recipe)) return false;
                break;
            default: return false;
        }
        if (Advanced(skill)) secondCooldown = Cooldown(skill);
        else firstCooldown = Cooldown(skill);
        return true;
    }

    // 只在生成成品时处理一次。满仓等待和跨回合入库不重新计算。
    internal void OnForged(BlacksmithJob job)
    {
        if (ember)
        {
            job.equipment.processingPoints++;
            job.bonusResult += " 炉心余火，强化点 +1。";
        }
        var traits = job.upgrades.traits;
        if (extraOrders <= 0 || job.OutputCount >= 3 || job.options.plan?.main == ForgeId.星陨天炉 ||
            (traits.Level(BlueprintTrait.简易)<0 && traits.Level(BlueprintTrait.制式)<0)) return;
        extraOrders--;
        job.copies = job.OutputCount + 1;
        job.doubleOutput = job.copies == 2;
        job.bonusResult += " 军团配发，额外产出 1 件。";
    }

    internal bool TakeRetry()
    {
        if (retries <= 0) return false;
        retries--;
        return true;
    }
}

public sealed partial class BlacksmithWorkshopSystem
{
    private ArtisanActions masterActions;
    internal ArtisanActions Actions => masterActions ??= new ArtisanActions();

    internal int NormalCapacity(BlacksmithFunction function)
    {
        var station = BlacksmithFunctionRules.Station(function);
        int tools = station switch
        {
            BlacksmithFunction.Forging => Forge.Capacity,
            BlacksmithFunction.Processing => ProcessingTools.Capacity,
            BlacksmithFunction.Enchanting => MagicTools.Capacity,
            _ => 0
        };
        int talent = ArtisanGrowth.CapacityBonus(Artisan, station);
        return BaseCapacity + 120 * TechnologyTree[GlobalTechnology.Station(station)] + tools + talent;
    }
}

public sealed partial class BlueprintProficiencyTracker
{
    internal bool StudyCategory(string id)
    {
        if (EquipmentRegistry.Find(id) is not EquipmentDefinition chosen || !IsUnlocked(id) ||
            GetMasteryPoints(id) >= MasteryLimit) return false;
        foreach (var d in EquipmentRegistry.Definitions)
            if (d.category==chosen.category && IsUnlocked(d.id))
                AddMastery(d.id,d==chosen ? ArtisanActions.MainStudy : ArtisanActions.RelatedStudy);
        Save();
        return true;
    }
}
