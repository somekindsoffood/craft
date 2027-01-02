using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum BlacksmithFunction
{
    Forging,
    Crafting,
    Processing,
    Socketing,
    Enchanting,
    Decoration
}

public static class BlacksmithFunctionRules
{
    // 保留旧枚举作为配方的专业和成品操作类型。工位决定共享的队列和科技。
    internal static readonly BlacksmithFunction[] Stations =
        { BlacksmithFunction.Forging, BlacksmithFunction.Processing, BlacksmithFunction.Enchanting };

    internal static BlacksmithFunction Station(BlacksmithFunction operation) => operation switch
    {
        BlacksmithFunction.Crafting => BlacksmithFunction.Forging,
        BlacksmithFunction.Socketing => BlacksmithFunction.Processing,
        BlacksmithFunction.Decoration => BlacksmithFunction.Enchanting,
        _ => operation
    };

    internal static string StationTitle(BlacksmithFunction operation) => Station(operation) switch
    {
        BlacksmithFunction.Processing => "加工与宝石",
        BlacksmithFunction.Enchanting => "魔法与装饰",
        _ => "锻造"
    };

    private static readonly string[] names =
    {
        "锻造", "制作", "加工", "科学", "魔法", "装饰"
    };

    public static string Label(BlacksmithFunction function) => names[(int)function];

    /// <summary>
    /// 返回该工艺可对成品装备执行的操作方式。加工为精锻/凹槽升级/宝石加工，
    /// 附魔为刻印；其余工艺不支持成品装备操作。
    /// </summary>
    public static EquipmentProcessingOption[] GetEquipmentProcessingOptions(
        BlacksmithFunction function)
    {
        return function switch
        {
            BlacksmithFunction.Processing => new[]
            {
                EquipmentProcessingOption.Polish,
                EquipmentProcessingOption.Socket,
                EquipmentProcessingOption.GemCraft
            },
            BlacksmithFunction.Enchanting => new[]
            {
                EquipmentProcessingOption.Engrave,
                EquipmentProcessingOption.Enchant
            },
            _ => System.Array.Empty<EquipmentProcessingOption>()
        };
    }

    public static bool SupportsEquipmentProcessing(BlacksmithFunction function)
    {
        return GetEquipmentProcessingOptions(function).Length > 0;
    }

    public static bool IsValidEquipmentProcessingOption(BlacksmithFunction function,
        EquipmentProcessingOption option)
    {
        foreach (EquipmentProcessingOption candidate in GetEquipmentProcessingOptions(function))
        {
            if (candidate == option) return true;
        }
        return false;
    }

    public static bool SupportsBlueprintCrafting(BlacksmithFunction function) =>
        function == BlacksmithFunction.Forging;

    public static bool TryGetBlueprintFunction(EquipmentDefinition definition,out BlacksmithFunction function)
    {
        function = BlacksmithFunction.Forging;
        return TryGetBlueprintSpecialty(definition,out _);
    }

    // 制作、科学和魔法仍有独立的速度技能、天赋与专业要求。
    internal static bool TryGetBlueprintSpecialty(EquipmentDefinition definition,out BlacksmithFunction function)
    {
        function = BlacksmithFunction.Forging;
        if (definition?.craftRequirements == null) return false;
        foreach (EquipmentCraftRequirement requirement in definition.craftRequirements)
        {
            if (requirement == null || requirement.isTool ||
                string.IsNullOrWhiteSpace(requirement.id)) continue;
            if (requirement.id.StartsWith("production_forging_forging_",
                StringComparison.Ordinal))
            {
                function = BlacksmithFunction.Forging;
                return true;
            }
            if (requirement.id.StartsWith("production_forging_crafting_",
                StringComparison.Ordinal))
            {
                function = BlacksmithFunction.Crafting;
                return true;
            }
            if (requirement.id.StartsWith("production_forging_science_",
                StringComparison.Ordinal))
            {
                function = BlacksmithFunction.Socketing;
                return true;
            }
            if (requirement.id.StartsWith("production_forging_magic_",
                StringComparison.Ordinal))
            {
                function = BlacksmithFunction.Enchanting;
                return true;
            }
            return false;
        }
        return false;
    }

    /// <summary>所有装备图纸由锻造台排产，技能与特质仍按图纸原专业判定。</summary>
    public static bool CanCraftBlueprint(BlacksmithFunction function, EquipmentDefinition definition)
    {
        return SupportsBlueprintCrafting(function) && TryGetBlueprintSpecialty(definition,out _);
    }

}

[Serializable]
public sealed class BlacksmithJob
{
    public string id;
    internal int order;
    public BlacksmithFunction function;
    public EquipmentItem equipment;
    public string blueprintId;
    public string gemBlueprintId;
    public GameItem gem;
    [System.Runtime.Serialization.OptionalField] public string gemResult;
    // 旧档的已付费符文及新订单中最终选定的符文都沿用 runes。
    [System.Runtime.Serialization.OptionalField] internal string[] runeChoices;
    [System.Runtime.Serialization.OptionalField] internal bool randomRunes;
    // 每枚残片对应一次选择。已选符文暂存在订单里，最后一次确认才写入装备。
    internal int ShardCount => processingOption==EquipmentProcessingOption.Enchant &&
        consumedMaterials?.Count>0 && consumedMaterials[0].item?.type==ItemType.ManaShard ? consumedMaterials.Count : 0;
    internal ManaShard Shard => ShardCount>(runes?.Count??0)
        ? ManaShard.Find(consumedMaterials[runes?.Count??0].item?.definitionId) : null;
    [System.Runtime.Serialization.OptionalField] internal bool pendingEngrave;
    [System.Runtime.Serialization.OptionalField] internal int engravingsLeft;
    internal int QueueCount => Math.Max(1,engravingsLeft);
    internal EquipmentItem EnchantPreview()
    {
        if(runes.Count==0) return equipment;
        var preview=equipment.Copy();
        if(!RuneSocketSystem.TrySocketRunesDirect(preview,runes,out string reason,magicPlan))
            throw new InvalidOperationException(reason);
        return preview;
    }
    internal bool AwaitingRune=>runeChoices!=null && runeChoices.Length>0 && !processingApplied;
    public List<GameItem> runes = new();
    public GameCharacter worker;
    [NonSerialized] internal GameCharacter gemSkillsAtStart;
    [System.Runtime.Serialization.OptionalField] internal GemFinish gemFinish;
    [System.Runtime.Serialization.OptionalField] internal StoneCut? stoneCut;
    internal InventoryItem CutStone => stoneCut.HasValue && consumedMaterials?.Count==1 ? consumedMaterials[0] : null;
    [NonSerialized] internal StoneChange[] cutResults;
    // 保留旧存档的字段名。v2 中数值表示已投入的产能和订单总需求。
    public float elapsedSeconds;
    public float durationSeconds;
    [System.Runtime.Serialization.OptionalField] internal bool scheduled;
    [System.Runtime.Serialization.OptionalField] internal float secondsLeft;
    public List<InventoryItem> consumedMaterials = new();
    public BlueprintUpgrades upgrades;
    public bool doubleOutput;
    internal int copies;
    internal ProcessingPlan processingPlan;
    internal MagicPlan magicPlan;
    internal bool waived, keptRelic;
    internal int OutputCount => copies > 0 ? copies : doubleOutput ? 2 : 1;
    [System.Runtime.Serialization.OptionalField] public int[] bonusLevels;
    [System.Runtime.Serialization.OptionalField] public string bonusResult;
    [NonSerialized] public CraftOptions options;
    // 入队时锁定所选材料档位与取料顺序。旧档中 0 表示没有记录筛选条件。
    internal int materialQualityMask;
    internal bool preferHighQuality;
    public bool blessed;
    public float blueprintProficiencyScoreAtStart;
    public float materialQualityScore;
    public float specializationQualityScore;
    public float qualityScore;
    public EquipmentProcessingOption processingOption;
    public DecorationRace decorationRace = DecorationRace.Human;
    public bool designOrder, decorationFailed;
    [System.Runtime.Serialization.OptionalField] internal int designCredit;
    internal CraftRelic DesignRelic=>designOrder ?
        CraftRelic.Find(consumedMaterials?.Find(i=>CraftRelic.Tier(i.item?.definitionId)>0)?.item?.definitionId) : null;
    [System.Runtime.Serialization.OptionalField] internal bool salvage;
    [System.Runtime.Serialization.OptionalField] internal List<InventoryItem> salvageDrops;
    public DecorationDesign design;
    // 0 仅保留给旧版已支付的必成功订单。新订单存技能等级 + 1。
    public int decorationTier;
    public bool processingApplied;
    internal bool guaranteedPolish;
    public string processingResultLabel;

    public bool IsGemBlueprintJob => !string.IsNullOrWhiteSpace(gemBlueprintId);
    public bool IsBlueprintJob => !string.IsNullOrWhiteSpace(blueprintId) || IsGemBlueprintJob;

    public string DisplayName
    {
        get
        {
            if (stoneCut.HasValue) return CutStone?.displayName ?? "原石";
            if (designOrder) return DecorationRegistry.RaceLabel(decorationRace)+"风格设计图";
            if (equipment != null) return equipment.DecoratedName;
            if (IsGemBlueprintJob) return GemRegistry.Find(gemBlueprintId)?.displayName ?? "未知宝石";
            return EquipmentRegistry.Find(blueprintId)?.displayName ?? "未知装备";
        }
    }

    public float Progress => stoneCut.HasValue
        ? (processingApplied ? 1f : secondsLeft>0 ? Mathf.Clamp(1f-secondsLeft/BlacksmithWorkshopSystem.SecondsPerItem,0,.999999f) : 0f)
        : durationSeconds <= 0f
        ? 1f
        : secondsLeft>0
            ? Mathf.Clamp(elapsedSeconds/durationSeconds-secondsLeft/BlacksmithWorkshopSystem.SecondsPerItem,0,.999999f)
            : Mathf.Clamp01(elapsedSeconds/durationSeconds);

    public string ProgressLabel => pendingEngrave ? "点击「确认刻印」开始" : AwaitingRune ? "选择符文后收获" : Progress >= 1f ? "100% · 等待入库" : $"{Progress * 100f:0}%";
    public string QualityScoreLabel => EquipmentCraftQualityRules.FormatScore(qualityScore);
    internal bool SocketRecovery => salvage && (gem!=null || runes?.Count>0);
    public string ProcessingLabel => stoneCut?.ToString() ?? (!salvage ? EquipmentProcessingRules.Label(processingOption) :
        gem!=null ? "宝石回收" : runes?.Count>0 ? "符文回收" : "装备回收");

    /// <summary>附魔任务要镶嵌的符文名，队列与完成消息用。</summary>
    public string RuneLabel
    {
        get
        {
            if (Shard is ManaShard shard) return ShardCount==1 ? shard.Label :
                $"魔力残片 {runes.Count+1}/{ShardCount} · {shard.Label}";
            if (runes == null || runes.Count == 0) return string.Empty;
            var names = new List<string>();
            foreach (GameItem rune in runes)
            {
                if (rune != null) names.Add(rune.displayName);
            }
            return names.Count == 0 ? string.Empty : (salvage?"":"镶嵌")+string.Join("、",names);
        }
    }
}

public sealed class EquipmentCraftQualityPreview
{
    public GameCharacter worker;
    public float materialScore;
    public float toolScore, researchScore;
    public float proficiencyScore;
    public float specializationScore;
    public float upgradeScore;
    public float precisionBonus;
    public float blessingBonus;
    public float relicBonus;
    public float collectionBonus;
    public float totalScore;
    public float[] probabilities;
}

/// <summary>
/// 铁匠铺三组工艺共用初始工匠，各组独立结算产能。
/// 每项基础产能 100，每级科技增加 120。
/// </summary>
public sealed partial class BlacksmithWorkshopSystem
{
    private const string SkillRequirementHint = "技能需求不足";
    public CraftBlessing Blessing { get; set; } = new();
    private readonly Dictionary<string, CraftOptions> craftOptions = new();
    public CraftOptions OptionsFor(string id)
    {
        if (id == null) return default;
        craftOptions.TryGetValue(id, out var raw);
        return ForgePreview(id,raw);
    }
    public void SetOptions(string id, CraftOptions options) =>
        craftOptions[id] = new CraftOptions(options.precise, options.relic);

    [NonSerialized] internal Action<BlacksmithJob> LessonForge;
    internal Func<EquipmentItem, bool> GuaranteePolish { get; set; }
    internal Action<BlacksmithJob> JobStored;
    [NonSerialized] internal Action<string> BlueprintQueued;
    public Action<EquipmentItem, float> CraftCompleted { get; set; }
    public Action<GameCharacter, int> CraftExperience { get; set; }
    public const int FunctionCount = 6;
    public const int BaseCapacity = 100;

    // 旧存档按工位保存工匠引用。开局和读档时统一指向同一人，技能、经验不复制。
    public GameCharacter Artisan => workers[0].Count == 0 ? null : workers[0][0];
    internal void BindArtisan(GameCharacter artisan)
    {
        if (artisan == null || !artisan.HasProductionProfession) throw new System.ArgumentException("需要初始工匠");
        blueprintProficiency.ArmyMaster=()=>artisan.master==ArtisanMaster.Edrick;
        blueprintProficiency.DesignChanged=()=>forgePreviews?.Clear();
        forgePreviews?.Clear();
        ConsolidateOrders();
        foreach(var job in pendingRunes) job.worker=artisan;
        busy.Clear();
        waiting.Clear();
        running.Clear();
        for (int f=0; f<FunctionCount; f++)
        {
            workers[f].Clear();
            workers[f].Add(artisan);
            foreach (var job in queues[f]) if (job!=null) job.worker=artisan;
        }
    }

    // 旧档可能在同一旧工位中混排装备制造与镶嵌/魔法。依原接单序号归并，不重置进度与物料。
    private void ConsolidateOrders()
    {
        var jobs = new List<BlacksmithJob>();
        foreach (var queue in queues)
        {
            foreach (var job in queue) if (job != null) jobs.Add(job);
            queue.Clear();
        }
        pendingRunes ??= new();
        jobs.Sort((a,b) => a.order.CompareTo(b.order));
        foreach (var job in jobs)
        {
            // 旧存档的待选附魔仍在生产队列中，保留候选和已选符文。
            if(job.AwaitingRune)
            {
                HoldEnchantment(job);
                continue;
            }
            var target = job.IsGemBlueprintJob ? BlacksmithFunction.Processing :
                job.IsBlueprintJob ? BlacksmithFunction.Forging : job.function;
            if(job.IsBlueprintJob) job.function=target;
            QueueFor(target).Add(job);
        }
    }

    private List<BlacksmithJob> QueueFor(BlacksmithFunction function) =>
        queues[(int)BlacksmithFunctionRules.Station(function)];

    [NonSerialized] internal bool EffectsSample;
    internal int sampleCrafts;
    internal EquipmentQuality NextSampleQuality => (EquipmentQuality)(sampleCrafts % ((int)EquipmentQuality.Holy+1));
    public int DailyCapacity(BlacksmithFunction function) => EffectsSample ? 9999 :
        Actions.Capacity(BlacksmithFunctionRules.Station(function),NormalCapacity(function));

    // 三组工艺分别记录已用产能。研究产能科技只增加差额，取消排队只返还物料。
    internal float forgeSpent, processingSpent, magicSpent;

    private ref float Spent(BlacksmithFunction function)
    {
        switch (BlacksmithFunctionRules.Station(function))
        {
            case BlacksmithFunction.Processing: return ref processingSpent;
            case BlacksmithFunction.Enchanting: return ref magicSpent;
            default: return ref forgeSpent;
        }
    }

    public float AvailableCapacity(BlacksmithFunction function) =>
        Mathf.Max(0, DailyCapacity(function) - Spent(function));

    public float WorkRemaining(BlacksmithFunction function)
    {
        float needed = 0;
        foreach (var job in QueueFor(function))
            if (job!=null && !job.pendingEngrave) needed += Mathf.Max(0,job.durationSeconds*job.QueueCount-job.elapsedSeconds);
        return needed;
    }

    public const int MaxWorkers = 4;

    private readonly List<GameCharacter>[] workers = new List<GameCharacter>[FunctionCount];
    private readonly List<BlacksmithJob>[] queues = new List<BlacksmithJob>[FunctionCount];
    private readonly HashSet<GameCharacter> busy = new();
    private readonly List<BlacksmithJob> waiting = new();
    private readonly HashSet<BlacksmithJob> running = new();
    private readonly List<int> completed = new();
    public GlobalTechnology TechnologyTree { get; }
    private readonly BlueprintProficiencyTracker blueprintProficiency;
    private readonly Queue<string> completionMessages = new();
    private int serial;

    public BlacksmithWorkshopSystem(bool persistBlueprintProgress = true, GlobalTechnology technology = null)
    {
        TechnologyTree = technology ?? new GlobalTechnology();
        blueprintProficiency = new BlueprintProficiencyTracker(persistBlueprintProgress);
        for (int index = 0; index < FunctionCount; index++)
        {
            workers[index] = new List<GameCharacter>();
            queues[index] = new List<BlacksmithJob>();
        }
    }

    public IReadOnlyList<GameCharacter> GetWorkers(BlacksmithFunction function)
    {
        return workers[(int)function];
    }

    public IReadOnlyList<BlacksmithJob> GetQueue(BlacksmithFunction function)
    {
        return QueueFor(function);
    }

    // 兼容旧版人员快照和离线测试。正式游戏的六项工艺均由 BindArtisan 绑定一人。
    internal int GetUnlockedWorkerSlots(BlacksmithFunction function) =>
        Mathf.Min(MaxWorkers, 1 + TechnologyTree[GlobalTechnology.Station(function)]);

    public BlueprintProficiencyTracker BlueprintProficiency => blueprintProficiency;

    public float GetBlueprintMasteryPoints(string blueprintId)
    {
        return blueprintProficiency.GetMasteryPoints(blueprintId);
    }

    public string GetBlueprintProficiencyText(string blueprintId)
    {
        return blueprintProficiency.GetProgressLabel(blueprintId);
    }

    public bool TryGetBlueprintQualityPreview(BlacksmithFunction function,
        EquipmentDefinition definition, InventorySystem inventory, int materialQualityMask,
        bool preferHighQuality, out EquipmentCraftQualityPreview preview, out string message)
    {
        preview = null;
        if (definition == null || inventory == null)
        {
            message = "没有选择可制造的图纸。";
            return false;
        }
        if (!BlacksmithFunctionRules.CanCraftBlueprint(function, definition))
        {
            message = "图纸不属于当前工艺。";
            return false;
        }
        if (!blueprintProficiency.IsUnlocked(definition.id))
        {
            message = "尚未获得该装备图纸。";
            return false;
        }
        if (materialQualityMask == 0)
        {
            message = "没有启用材料品质。";
            return false;
        }
        if (!TrySelectQualifiedWorker(function, definition, out GameCharacter worker))
        {
            message = SkillRequirementHint;
            return false;
        }
        BlueprintUpgrades upgrades = blueprintProficiency.GetUpgrades(definition.id);
        var options = OptionsFor(definition.id);
        if (options.plan?.Blocked(options) is string reason) { message=reason; return false; }
        if (options.RelicStock(inventory) < 1)
        {
            message = "圣遗物不足。";
            return false;
        }
        if (!TryCalculatePreviewMaterialScore(definition, upgrades, options, inventory, materialQualityMask,
            preferHighQuality, out float materialScore))
        {
            message = "无法预演当前材料消耗。";
            return false;
        }

        preview = EquipmentCraftQualityRules.Evaluate(definition, StationSkills(function), blueprintProficiency,
            materialScore, options, Blessing.ActiveForgeBonus);
        preview.worker = worker;
        preview.probabilities = EquipmentCraftQualityRules.GetEffectiveProbabilities(
            preview.totalScore, materialScore, preview.proficiencyScore, upgrades.PromoteLowGrades, options.plan?.focus ?? 0);
        message = string.Empty;
        return true;
    }

    public bool TryDequeueCompletionMessage(out string message)
    {
        if (completionMessages.Count > 0)
        {
            message = completionMessages.Dequeue();
            return true;
        }
        message = string.Empty;
        return false;
    }

    internal string[] CaptureWorkers()
    {
        var ids = new string[FunctionCount * MaxWorkers];
        for (int f = 0; f < FunctionCount; f++)
            for (int i = 0; i < workers[f].Count; i++)
                ids[f * MaxWorkers + i] = workers[f][i].id;
        return ids;
    }

    internal void RestoreWorkers(string[] ids, PlayerTeamSystem teams)
    {
        if (ids == null) return;
        var people = new Dictionary<string, GameCharacter>();
        foreach (var team in teams.Teams)
            foreach (var person in team.Characters.Members)
                if (person.CanWork && !string.IsNullOrEmpty(person.id)) people[person.id] = person;
        for (int i = 0; i < Mathf.Min(ids.Length, FunctionCount * MaxWorkers); i++)
            if (ids[i] != null && people.TryGetValue(ids[i], out var person))
                AssignWorker((BlacksmithFunction)(i / MaxWorkers), person, out _);
    }

    private bool CanStaff(BlacksmithFunction function, GameCharacter character, out string message)
    {
        if (character == null)
        {
            message = "没有选择人物。";
            return false;
        }

        if (!character.IsAlive)
        {
            message = $"{character.displayName} 当前无法工作。";
            return false;
        }

        if (!character.HasProductionProfession)
        {
            message = $"{character.displayName} 没有生产职业，不能担任工匠。";
            return false;
        }

        if (TryGetAssignedFunction(character, out var assigned) && assigned != function)
        {
            message = $"{character.displayName} 已派驻{BlacksmithFunctionRules.Label(assigned)}，请先撤下再换岗。";
            return false;
        }
        message = string.Empty;
        return true;
    }

    public bool AssignWorker(BlacksmithFunction function, GameCharacter character, out string message)
    {
        if (!CanStaff(function, character, out message)) return false;
        List<GameCharacter> list = workers[(int)function];
        if (list.Contains(character))
        {
            message = $"{character.displayName} 已经在该工坊工作。";
            return false;
        }

        if (list.Count >= GetUnlockedWorkerSlots(function))
        {
            message = "该功能的人物栏已满，请先解锁新的栏位。";
            return false;
        }

        list.Add(character);
        message = $"已指定 {character.displayName} 负责{BlacksmithFunctionRules.Label(function)}。";
        return true;
    }

    /// <summary>每名工匠只能派驻一项工艺。旧存档重复派驻时，保留首个有效工位。</summary>
    public bool TryGetAssignedFunction(GameCharacter character, out BlacksmithFunction function)
    {
        function = BlacksmithFunction.Forging;
        if (character == null) return false;
        for (int index = 0; index < FunctionCount; index++)
        {
            if (workers[index].Contains(character))
            {
                function = (BlacksmithFunction)index;
                return true;
            }
        }

        return false;
    }

    public bool IsWorkerAssigned(GameCharacter character)
    {
        return TryGetAssignedFunction(character, out _);
    }

    public List<BlacksmithFunction> GetAssignedFunctions(GameCharacter character)
    {
        var result = new List<BlacksmithFunction>();
        if (TryGetAssignedFunction(character, out var assigned)) result.Add(assigned);
        return result;
    }

    /// <summary>替换某项工艺栏位中的人物。已有队列正在使用旧人物时不允许替换。</summary>
    public bool ReplaceWorker(BlacksmithFunction function, int slotIndex, GameCharacter character,
        out string message)
    {
        if (!CanStaff(function, character, out message)) return false;
        List<GameCharacter> list = workers[(int)function];
        if (slotIndex < 0 || slotIndex >= GetUnlockedWorkerSlots(function))
        {
            message = "人物栏位无效。";
            return false;
        }
        // 人物列表保持紧凑；如果玩家点击后面的空栏，实际填入第一个空栏。
        slotIndex = Mathf.Min(slotIndex, list.Count);
        int assignedIndex = list.IndexOf(character);
        if (assignedIndex >= 0 && assignedIndex != slotIndex)
        {
            message = $"{character.displayName} 已占用该工艺的其他人物栏。";
            return false;
        }

        GameCharacter previous = slotIndex < list.Count ? list[slotIndex] : null;
        if (previous != null && previous != character)
        {
            foreach (BlacksmithJob job in QueueFor(function))
            {
                if (job?.worker == previous && job.Progress < 1f)
                {
                    message = $"{previous.displayName} 仍有排队中的加工，完成后才能更换。";
                    return false;
                }
            }
        }

        while (list.Count <= slotIndex) list.Add(null);
        list[slotIndex] = character;
        for (int index = list.Count - 1; index >= 0; index--)
        {
            if (list[index] != null) break;
            list.RemoveAt(index);
        }
        message = $"已指定 {character.displayName} 负责{BlacksmithFunctionRules.Label(function)}。";
        return true;
    }

    public bool RemoveWorker(BlacksmithFunction function, GameCharacter character, out string message)
    {
        message = string.Empty;
        if (character == null || !workers[(int)function].Contains(character))
        {
            message = "没有找到该工匠。";
            return false;
        }

        foreach (BlacksmithJob job in QueueFor(function))
        {
            if (job?.worker == character)
            {
                message = "该工匠仍有排队中的加工，完成或清理队列后才能移除。";
                return false;
            }
        }

        workers[(int)function].Remove(character);
        message = $"已移除工匠 {character.displayName}。";
        return true;
    }

    public bool TryEnqueue(BlacksmithFunction function, EquipmentItem equipment,
        InventorySystem inventory, out string message)
    {
        return TryEnqueue(function, equipment, inventory,
            EquipmentProcessingOption.None, out message);
    }

    public bool TryEnqueue(BlacksmithFunction function, EquipmentItem equipment,
        InventorySystem inventory, EquipmentProcessingOption processingOption, out string message)
    {
        return TryEnqueue(function, equipment, inventory, processingOption,
            (IReadOnlyList<GameItem>)null, out message);
    }

    public bool TryEnqueue(BlacksmithFunction function, EquipmentItem equipment,
        InventorySystem inventory, EquipmentProcessingOption processingOption, GameItem rune,
        out string message)
    {
        return TryEnqueue(function, equipment, inventory, processingOption,
            rune == null ? null : new[] { rune }, out message);
    }

    /// <summary>附魔按残片的选择顺序逐枚抽取符文。</summary>
    public bool TryEnqueue(BlacksmithFunction function, EquipmentItem equipment,
        InventorySystem inventory, EquipmentProcessingOption processingOption,
        IReadOnlyList<GameItem> runes, out string message, bool randomRunes=false)
    {
        return EnqueueEquipment(function, equipment, inventory, processingOption, runes,
            DecorationRace.Human, null, out message, randomRunes:randomRunes);
    }

    public bool TryEnqueue(BlacksmithFunction function, EquipmentItem equipment,
        InventorySystem inventory, EquipmentProcessingOption processingOption,
        IReadOnlyList<GameItem> runes, DecorationRace decorationRace,
        out string message)
        => EnqueueEquipment(function, equipment, inventory, processingOption, runes, decorationRace, null, out message);

    public bool TryEnqueueGemSocket(EquipmentItem equipment, InventoryItem gem, InventorySystem inventory,
        out string message) => EnqueueEquipment(BlacksmithFunction.Socketing, equipment, inventory,
            EquipmentProcessingOption.None, null, DecorationRace.Human, gem, out message);

    // 仅绑定到本次游戏的基地。实际提交时重新检查英雄位置，避免使用过期的 UI 引用。
    internal Func<EquipmentItem,UnitEquipmentSlot> EquippedAtBase;
    public bool TryRemoveGem(EquipmentItem equipment, InventorySystem inventory, out string message)
    {
        return QueueSocketRecovery(equipment,true,inventory,out message);
    }

    public bool CanProcessEquipment(BlacksmithFunction function, EquipmentItem equipment,
        InventorySystem inventory, out string message) =>
        TrySelectProcessor(function, equipment, out _, out message);

    private bool TrySelectProcessor(BlacksmithFunction function, EquipmentItem equipment,
        out GameCharacter worker, out string message)
    {
        worker = null;
        if (equipment == null || equipment.rank < 1 || equipment.rank > EquipmentQualityRules.MaxRank)
        {
            message = "请选择有效装备";
            return false;
        }
        var assigned = workers[(int)function];
        if (assigned.Count == 0)
        {
            message = "缺少初始工匠";
            return false;
        }
        string branchId = function switch
        {
            BlacksmithFunction.Processing => "craftsmanship",
            BlacksmithFunction.Socketing => "gem",
            BlacksmithFunction.Enchanting => "runes",
            BlacksmithFunction.Decoration => "art",
            _ => null
        };
        var branch = ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing)
            .branches.Find(b => b.id == branchId);
        if (branchId != null && branch == null)
        {
            message = "未找到对应加工技能";
            return false;
        }
        var node = branch?.nodes[equipment.rank - 1];
        var skills = StationSkills(function);
        if (skills != null && (node == null || skills.GetSkillLevel(node.id, SkillType.Production) > 0))
        {
            if (function == BlacksmithFunction.Decoration && equipment.decorationPoints <= 0)
            {
                message = "装备没有剩余装饰点";
                return false;
            }
            worker = NextWorker(function);
            message = string.Empty;
            return worker != null;
        }
        message = node == null ? "没有可用工匠" : SkillRequirementHint;
        return false;
    }

    private bool EnqueueEquipment(BlacksmithFunction function, EquipmentItem equipment,
        InventorySystem inventory, EquipmentProcessingOption processingOption, IReadOnlyList<GameItem> runes,
        DecorationRace decorationRace, InventoryItem gem, out string message, DecorationDesign design = null, bool randomRunes=false)
    {
        message = string.Empty;
        if (equipment == null || inventory == null)
        {
            message = "没有选择可加工的装备。";
            return false;
        }

        // 新拆卸订单统一走锻造回收，旧存档中已付款的拆卸仍按原订单结算。
        if(processingOption==EquipmentProcessingOption.RemoveGem)
        {
            if(function==BlacksmithFunction.Socketing) return TryRemoveGem(equipment,inventory,out message);
            message="请选择锻造工艺的宝石回收。";
            return false;
        }
        var magicPlan=BlacksmithFunctionRules.Station(function)==BlacksmithFunction.Enchanting ? MagicFor(equipment):null;
        if (BlacksmithFunctionRules.SupportsEquipmentProcessing(function))
        {
            if (processingOption == EquipmentProcessingOption.GemCraft ||
                !BlacksmithFunctionRules.IsValidEquipmentProcessingOption(function, processingOption))
            {
                message = function == BlacksmithFunction.Processing
                    ? "请选择精锻或凹槽升级，宝石加工请使用宝石图纸。"
                    : "请选择刻印或附魔。";
                return false;
            }
            if (processingOption == EquipmentProcessingOption.Enchant)
            {
                if(!ManaShard.CanEnchant(equipment,magicPlan,out message)) return false;
                if(runes==null || runes.Count==0 || runes.Count>ManaShard.BatchLimit(equipment,magicPlan))
                {
                    message="请选择魔力残片，每枚需要一个空槽和至少一点魔力。";
                    return false;
                }
                foreach(var input in runes)
                    if(input?.type!=ItemType.ManaShard || ManaShard.Find(input.definitionId)==null)
                    {
                        message="附魔只能使用魔力残片。";
                        return false;
                    }
            }
            else if (equipment.processingPoints <= 0)
            {
                message = "该装备已没有剩余强化次数。";
                return false;
            }
            if (processingOption == EquipmentProcessingOption.Engrave &&
                equipment.magicCapacity>=EquipmentProcessingRules.MaxMagicValue)
            {
                message="魔力已达上限。";
                return false;
            }
            if (processingOption == EquipmentProcessingOption.Socket &&
                equipment.SocketLevel >= EquipmentProcessingRules.MaxSocketLevel)
            {
                message = "宝石凹槽已满级。";
                return false;
            }
            if (processingOption == EquipmentProcessingOption.Polish &&
                equipment.quality >= EquipmentProcessingRules.LimitFor(Artisan))
            {
                message = Artisan?.master==ArtisanMaster.Bruen ? "精锻最多提升至史诗品质。" : "精锻最多提升至精良品质。";
                return false;
            }
            if (processingOption == EquipmentProcessingOption.Polish &&
                !EquipmentRefinementRules.HasRequiredSupplies(equipment, inventory, out message))
            {
                return false;
            }
        }

        if (!TrySelectProcessor(function, equipment, out var worker, out message)) return false;
        if (design != null && (function != BlacksmithFunction.Decoration || design.uses <= 0 ||
            inventory.FindDesign(design)==null || !new DecorationOdds(decorationRace, Ingenuity, design,magicPlan).applicable))
        {
            message = "设计图不可用，请检查种族、剩余次数与已解锁风格。";
            return false;
        }
        if (function == BlacksmithFunction.Socketing &&
            !GemCraftingSystem.CanSocketGem(equipment, gem, out message)) return false;

        InventoryItem inventoryItem = null;
        foreach (InventoryItem item in inventory.GetItems())
        {
            if (item?.equipment == equipment && item.quantity > 0)
            {
                inventoryItem = item;
                break;
            }
        }

        EquipmentItem queuedEquipment = inventoryItem?.quantity > 1
            ? equipment.Copy()
            : equipment;
        if (queuedEquipment != equipment)
        {
            queuedEquipment.instanceId = Guid.NewGuid().ToString("N");
        }

        var worn = inventoryItem == null ? EquippedAtBase?.Invoke(equipment) : null;
        if (inventoryItem == null && worn == null)
        {
            message = "该装备已经不在背包中。";
            return false;
        }

        var consumedMaterials = new List<InventoryItem>();
        if (function == BlacksmithFunction.Processing &&
            processingOption == EquipmentProcessingOption.Polish)
        {
            foreach (EquipmentRefinementRequirement requirement in
                     EquipmentRefinementRules.GetRequirements(equipment))
            {
                if (!inventory.TryConsumeItem(requirement.ItemId, requirement.amount,
                    out List<InventoryItem> consumed))
                {
                    RefundMaterials(consumedMaterials, inventory);
                    message = $"无法消耗精锻材料：{requirement.DisplayName}。";
                    return false;
                }
                consumedMaterials.AddRange(consumed);
            }
        }

        if (function == BlacksmithFunction.Decoration)
        {
            int requiredValue = magicPlan.MaterialCost(DecorationCost(equipment.rank, worker),design,equipment.rank);
            if (!DecorationItemRegistry.TryConsumeDecorationValue(
                inventory, decorationRace, requiredValue,
                out List<InventoryItem> decorationConsumed, out string decorationMessage))
            {
                RefundMaterials(decorationConsumed, inventory);
                RefundMaterials(consumedMaterials, inventory);
                message = decorationMessage;
                return false;
            }
            consumedMaterials.AddRange(decorationConsumed);
        }

        if (function == BlacksmithFunction.Socketing)
        {
            if (!inventory.TryRemoveItemQuantity(gem, 1))
            {
                message = "宝石已经不在背包中。";
                return false;
            }
            consumedMaterials.Add(gem.item.ToInventoryItem());
        }

        if (processingOption == EquipmentProcessingOption.Enchant)
        {
            foreach(var shard in runes)
            {
                InventoryItem stack=null;
                foreach(var input in inventory.GetItems())
                    if(input?.item==shard && input.quantity>0) {stack=input;break;}
                if(stack==null || !inventory.TryRemoveItemQuantity(stack,1))
                {
                    RefundMaterials(consumedMaterials,inventory);
                    message="所选魔力残片数量不足，请重新选择。";
                    return false;
                }
                consumedMaterials.Add(ManaShard.Find(shard.definitionId).item.CreateInstance().ToInventoryItem());
            }
        }

        // 通过全部校验且材料已扣除后才卸下，直接交给基地队列，取消或完工均回仓库。
        if (worn != null) worn.SetHeroItem(null);
        else if (!inventory.TryRemoveItemQuantity(inventoryItem, 1))
        {
            RefundMaterials(consumedMaterials, inventory);
            message = "该装备已经不在背包中。";
            return false;
        }

        bool equipmentProcessing = BlacksmithFunctionRules.IsValidEquipmentProcessingOption(
            function, processingOption);
        float duration = ProcessingDuration(function, equipment, processingOption);
        if(processingOption==EquipmentProcessingOption.Enchant) duration*=consumedMaterials.Count;
        if (design != null && --design.uses == 0) inventory.RemoveItem(inventory.FindDesign(design));
        CraftAudio.Play(Cue.Work);
        QueueJob(new BlacksmithJob
        {
            order = serial,
            id = $"blacksmith_job_{serial++:D5}",
            function = function,
            equipment = queuedEquipment,
            randomRunes = randomRunes && processingOption==EquipmentProcessingOption.Enchant,
            magicPlan = magicPlan,
            processingPlan = PlanForOperation(function,equipment,processingOption),
            worker = worker,
            guaranteedPolish = processingOption == EquipmentProcessingOption.Polish && GuaranteePolish?.Invoke(equipment) == true,
            processingOption = processingOption,
            decorationRace = decorationRace, design = design,
            decorationTier = function == BlacksmithFunction.Decoration ? Ingenuity + 1 : 0,
            durationSeconds = duration,
            consumedMaterials = consumedMaterials
        });
        message = equipmentProcessing
            ? $"已将 {equipment.DecoratedName} 加入{EquipmentProcessingRules.Label(processingOption)}队列。"
            : $"已将 {equipment.DecoratedName} 加入{BlacksmithFunctionRules.StationTitle(function)}队列。";
        return true;
    }

    /// <summary>装饰工艺：为目标装备随机附加所选种族的装饰风格。</summary>
    public bool TryEnqueueDecoration(EquipmentItem equipment, InventorySystem inventory,
        DecorationRace race, out string message, DecorationDesign design = null) =>
        EnqueueEquipment(BlacksmithFunction.Decoration, equipment, inventory,
            EquipmentProcessingOption.None, null, race, null, out message, design);

    /// <summary>将装备图纸加入制造队列。材料在入队时扣除，完成后产出装备。</summary>
    public bool TryEnqueueBlueprint(BlacksmithFunction function, EquipmentDefinition definition,
        InventorySystem inventory, out string message)
    {
        return TryEnqueueBlueprint(function, definition, inventory, ItemQualityRules.AllMask,
            false, out message);
    }

    public bool TryEnqueueBlueprint(BlacksmithFunction function, EquipmentDefinition definition,
        InventorySystem inventory, int materialQualityMask, bool preferHighQuality,
        out string message, int quantity = 1)
    {
        if (quantity != 1)
        {
            if (!CanEnqueueBlueprint(function, definition, inventory, materialQualityMask,
                out int available, out message)) return false;
            if (quantity is 5 or 10) quantity = Math.Min(quantity, available);
            if (quantity < 1 || quantity > 10 || quantity > available)
            {
                message = $"本批材料或圣遗物不足，最多可制造 {available} 件。";
                return false;
            }
            // 每件单独分配工匠、消耗祝福并保留可取消的任务。批次共用同一种圣遗物选择。
            var batchOptions = OptionsFor(definition.id);
            for (int i = 0; i < quantity; i++)
            {
                if (i > 0 && batchOptions.relicTier > 0) SetOptions(definition.id, batchOptions);
                if (!TryEnqueueBlueprint(function, definition, inventory, materialQualityMask,
                    preferHighQuality, out message)) return false;
            }
            message = $"{definition.displayName} ×{quantity} 已加入锻造队列。";
            return true;
        }
        message = string.Empty;
        if (!CanEnqueueBlueprint(function, definition, inventory, materialQualityMask,
            out _, out message, out GameCharacter worker)) return false;

        BlueprintUpgrades upgrades = blueprintProficiency.GetUpgrades(definition.id);
        var options = OptionsFor(definition.id);
        var consumedMaterials = new List<InventoryItem>();
        foreach (EquipmentMaterialRequirement material in definition.materialRequirements)
        {
            if (material == null) continue;
            if (!inventory.TryConsumeItem(material.id, options.RequiredAmount(upgrades, material.amount), materialQualityMask,
                preferHighQuality, out List<InventoryItem> consumed))
            {
                RefundMaterials(consumedMaterials, inventory);
                message = $"无法消耗原材料：{material.displayName}。";
                return false;
            }
            consumedMaterials.AddRange(consumed);
        }

        float materialScore = EquipmentCraftQualityRules.CalculateMaterialScore(consumedMaterials);
        float duration = CalculateBlueprintDuration(function, definition, options, materialScore >= 2f);
        if (!options.TakeRelic(inventory, consumedMaterials))
        {
            RefundMaterials(consumedMaterials, inventory);
            message = "圣遗物不足。";
            return false;
        }
        bool blessed = Blessing.Reserve();
        var score = EquipmentCraftQualityRules.Evaluate(definition, StationSkills(function), blueprintProficiency,
            materialScore, options, blessed ? Blessing.ForgeBonus : 0f);
        CraftAudio.Play(Cue.Work);
        QueueJob(new BlacksmithJob
        {
            order = serial,
            id = $"blacksmith_job_{serial++:D5}",
            function = BlacksmithFunction.Forging,
            blueprintId = definition.id,
            options = options,
            materialQualityMask = materialQualityMask,
            preferHighQuality = preferHighQuality,
            blessed = blessed,
            upgrades = upgrades,
            worker = worker,
            durationSeconds = duration,
            consumedMaterials = consumedMaterials,
            blueprintProficiencyScoreAtStart = score.proficiencyScore,
            materialQualityScore = materialScore,
            specializationQualityScore = score.specializationScore,
            bonusLevels = CraftBonusRules.Snapshot(StationSkills(function)),
            qualityScore = score.totalScore
        });
        if (options.relicTier > 0) SetOptions(definition.id, new CraftOptions(options.precise, 0));
        BlueprintQueued?.Invoke(definition.id);
        message = $"已将 {definition.displayName} 加入锻造队列。";
        return true;
    }

    /// <summary>将宝石图纸加入宝石加工队列。按配方扣除原石或成品宝石。</summary>
    internal bool TryEnqueueCut(InventoryItem stone, StoneCut mode, InventorySystem inventory, out string message)
    {
        const BlacksmithFunction station=BlacksmithFunction.Processing;
        var worker=NextWorker(station);
        if(worker==null) {message="没有可用工匠。";return false;}
        if((uint)mode>=3 || stone?.item?.type!=ItemType.RawGem || stone.item.rawGemAttributes==null ||
            stone.quantity!=1 || stone.item.StonePoints<=0 || inventory==null || !inventory.RemoveItem(stone))
        {
            message="请选择背包中仍有强化点的原石。";
            return false;
        }
        // 队列保管原实例。仅完工时消耗强化点，排队期间不能再用于合成或交易。
        QueueJob(new BlacksmithJob {
            order=serial,id=$"blacksmith_job_{serial++:D5}",function=station,worker=worker,
            stoneCut=mode,gemSkillsAtStart=SnapshotGemSkills(),consumedMaterials=new List<InventoryItem>{stone}
        });
        CraftAudio.Play(Cue.Work);
        message=$"{stone.displayName} · {mode}已加入加工队列。";
        return true;
    }

    public bool TryEnqueueGemBlueprint(GemDefinition definition, InventorySystem inventory,
        out string message, int quantity = 1, GemPick mode=GemPick.仓库顺序,
        IReadOnlyList<InventoryItem> manual=null,GemFinish finish=GemFinish.打磨)
    {
        if(finish<GemFinish.打磨 || finish>GemFinish.雕刻){message="请选择宝石加工方式。";return false;}
        if (quantity != 1)
        {
            if (manual!=null) {message="手选原料仅适用于单次合成。";return false;}
            if (!CanEnqueueGemBlueprint(definition, inventory, out int available, out message)) return false;
            if (quantity is 5 or 10) quantity = Math.Min(quantity, available);
            if (quantity < 1 || quantity > 10 || quantity > available)
            {
                message = $"本批材料不足，最多可合成 {available} 枚。";
                return false;
            }
            for (int i = 0; i < quantity; i++)
                if (!TryEnqueueGemBlueprint(definition, inventory, out message,1,mode,finish:finish)) return false;
            message = $"{definition.displayName} ×{quantity} 已加入宝石加工队列。";
            return true;
        }
        message = string.Empty;
        if (!CanEnqueueGemBlueprint(definition, inventory, out _, out message,
            out GameCharacter worker)) return false;

        if (!inventory.TryTakeGemMaterials(definition, out var consumedMaterials,mode,manual))
        {
            message = "配方所需的原石或成品宝石不足。";
            return false;
        }

        float duration = GetGemBlueprintDurationSeconds(definition, inventory);
        CraftAudio.Play(Cue.Work);
        QueueJob(new BlacksmithJob
        {
            order = serial,
            id = $"blacksmith_job_{serial++:D5}",
            function = BlacksmithFunction.Processing,
            gemBlueprintId = definition.id,
            gemSkillsAtStart = SnapshotGemSkills(),
            gemFinish=finish,
            processingPlan = GemPlan(definition.rank),
            worker = worker,
            processingOption = EquipmentProcessingOption.GemCraft,
            durationSeconds = duration,
            consumedMaterials = consumedMaterials
        });
        message = $"已将 {definition.displayName} 加入宝石加工队列。";
        return true;
    }

    public bool CanEnqueueGemBlueprint(GemDefinition definition, InventorySystem inventory,
        out int craftableCount, out string message)
    {
        return CanEnqueueGemBlueprint(definition, inventory, out craftableCount,
            out message, out _);
    }

    public bool CanEnqueueGemBlueprint(GemDefinition definition, InventorySystem inventory,
        out int craftableCount, out string message, out GameCharacter worker)
    {
        worker = null;
        craftableCount = GetGemMaterialCraftableCount(definition, inventory);
        if (definition == null || inventory == null)
        {
            message = "没有选择可加工的宝石图纸。";
            return false;
        }
        if (!blueprintProficiency.IsUnlocked(definition.id))
        {
            message = "尚未获得该宝石图纸。";
            return false;
        }
        if (craftableCount <= 0)
        {
            message = "合成材料不足。";
            return false;
        }

        List<GameCharacter> functionWorkers = workers[(int)BlacksmithFunction.Processing];
        if (functionWorkers.Count == 0)
        {
            message = "请先为宝石加工指定至少一名人物。";
            return false;
        }
        var skills = StationSkills(BlacksmithFunction.Processing);
        if (skills == null) { message = "没有可用工匠。"; return false; }
        foreach (var requirement in definition.skillRequirements)
            if (requirement == null || skills.GetSkillLevel(requirement.id, SkillType.Production) < requirement.level)
            {
                message = SkillRequirementHint;
                return false;
            }
        worker = NextWorker(BlacksmithFunction.Processing);
        message = string.Empty;
        return true;
    }

    public static int GetGemMaterialCraftableCount(GemDefinition definition,
        InventorySystem inventory)
    {
        if (definition == null || inventory == null) return 0;
        int result = int.MaxValue;
        foreach (GemMaterialRequirement requirement in definition.materialRequirements)
        {
            if (requirement == null || string.IsNullOrWhiteSpace(requirement.definitionId))
                continue;
            result = Mathf.Min(result, inventory.GetQuantity(
                requirement.definitionId) / Mathf.Max(1, requirement.amount));
        }
        return result == int.MaxValue ? 0 : result;
    }

    public bool CanEnqueueBlueprint(BlacksmithFunction function, EquipmentDefinition definition,
        InventorySystem inventory, out int craftableCount, out string message)
    {
        return CanEnqueueBlueprint(function, definition, inventory, ItemQualityRules.AllMask,
            out craftableCount, out message, out _);
    }

    public bool CanEnqueueBlueprint(BlacksmithFunction function, EquipmentDefinition definition,
        InventorySystem inventory, int materialQualityMask, out int craftableCount,
        out string message)
    {
        return CanEnqueueBlueprint(function, definition, inventory, materialQualityMask,
            out craftableCount, out message, out _);
    }

    private bool CanEnqueueBlueprint(BlacksmithFunction function, EquipmentDefinition definition,
        InventorySystem inventory, int materialQualityMask, out int craftableCount,
        out string message, out GameCharacter worker)
    {
        var options = OptionsFor(definition?.id);
        craftableCount = GetMaterialCraftableCount(definition, inventory, materialQualityMask,
            blueprintProficiency.GetUpgrades(definition?.id), options);
        worker = null;
        if (options.plan?.Blocked(options) is string reason) {message=reason; return false;}
        if (definition == null || inventory == null)
        {
            message = "没有选择可制造的图纸。";
            return false;
        }
        if (!BlacksmithFunctionRules.CanCraftBlueprint(function, definition))
        {
            message = $"该图纸的主要技能不属于{BlacksmithFunctionRules.Label(function)}。";
            return false;
        }
        if (!blueprintProficiency.IsUnlocked(definition.id))
        {
            message = "尚未获得该装备图纸。";
            return false;
        }
        if (materialQualityMask == 0)
        {
            message = "请至少选择一种材料品质。";
            return false;
        }
        if (craftableCount <= 0)
        {
            message = OptionsFor(definition.id).RelicStock(inventory) < 1 ? "圣遗物不足。" : "原材料不足。";
            return false;
        }

        List<GameCharacter> functionWorkers = workers[(int)function];
        if (functionWorkers.Count == 0)
        {
            message = "请先为该工艺指定至少一名人物。";
            return false;
        }

        if (TrySelectQualifiedWorker(function, definition, out worker))
        {
            message = string.Empty;
            return true;
        }

        message = SkillRequirementHint;
        return false;
    }

    public static int GetMaterialCraftableCount(EquipmentDefinition definition,
        InventorySystem inventory)
    {
        return GetMaterialCraftableCount(definition, inventory, ItemQualityRules.AllMask,
            inventory?.Blueprints?.GetUpgrades(definition?.id) ?? default);
    }

    public static int GetMaterialCraftableCount(EquipmentDefinition definition,
        InventorySystem inventory, int materialQualityMask, BlueprintUpgrades upgrades = default,
        CraftOptions options = default)
    {
        if (definition == null || inventory == null || options.plan?.Blocked(options)!=null) return 0;
        var totals = new Dictionary<string, int>();
        foreach (EquipmentMaterialRequirement material in definition.materialRequirements)
        {
            if (material == null || string.IsNullOrWhiteSpace(material.id)) continue;
            int amount = options.RequiredAmount(upgrades, material.amount);
            totals[material.id] = totals.TryGetValue(material.id, out int current)
                ? current + amount : amount;
        }
        int result = options.RelicStock(inventory);
        foreach (KeyValuePair<string, int> material in totals)
        {
            result = Mathf.Min(result,
                inventory.GetConsumableQuantity(material.Key, materialQualityMask) /
                Mathf.Max(1, material.Value));
        }
        return result;
    }

    public float GetBlueprintDurationSeconds(BlacksmithFunction function,
        EquipmentDefinition definition, InventorySystem inventory, int mask=ItemQualityRules.AllMask, bool preferHigh=false)
    {
        if (definition == null) return 0f;
        var options=OptionsFor(definition.id);
        bool perfect=options.plan?.lining==true && inventory!=null && TryCalculatePreviewMaterialScore(definition,
            blueprintProficiency.GetUpgrades(definition.id), options, inventory, mask, preferHigh, out float score) && score>=2f;
        return CalculateBlueprintDuration(function, definition, options, perfect);
    }

    public float GetGemBlueprintDurationSeconds(GemDefinition definition, InventorySystem inventory) =>
        (definition?.craftTimeSeconds ?? 0) * CapacityFactor(ArtisanGrowth.ProcessingFactor(StationSkills(BlacksmithFunction.Processing)),
            ProcessingTraits(BlacksmithFunction.Processing, EquipmentProcessingOption.GemCraft),
            definition==null ? 1 : GemPlan(definition.rank).Factor);

    public float GetProcessingDurationSeconds(EquipmentItem equipment, InventorySystem inventory,
        EquipmentProcessingOption processingOption = EquipmentProcessingOption.Polish) =>
        ProcessingDuration(processingOption is EquipmentProcessingOption.Enchant or EquipmentProcessingOption.Engrave
            ? BlacksmithFunction.Enchanting : BlacksmithFunction.Processing, equipment, processingOption);

    private ProcessingPlan PlanForOperation(BlacksmithFunction function,EquipmentItem gear,EquipmentProcessingOption op) =>
        BlacksmithFunctionRules.Station(function)==BlacksmithFunction.Processing
            ? ProcessingFor(gear,op,function==BlacksmithFunction.Socketing && op!=EquipmentProcessingOption.RemoveGem) : null;

    public float ProcessingDuration(BlacksmithFunction function, EquipmentItem equipment,
        EquipmentProcessingOption option = EquipmentProcessingOption.None)
    {
        if (equipment == null) return 0f;
        float seconds = BlacksmithFunctionRules.IsValidEquipmentProcessingOption(function, option)
            ? CalculateProcessingDuration(equipment, option)
            : EquipmentOperationDuration(equipment.value / 20f, equipment.rank);
        bool specialty=Artisan?.master==ArtisanMaster.Bruen && option is
            EquipmentProcessingOption.Polish or EquipmentProcessingOption.Socket or EquipmentProcessingOption.Engrave;
        bool epic=option==EquipmentProcessingOption.Polish && equipment.quality==EquipmentQuality.Excellent;
        return seconds * CapacityFactor(ArtisanGrowth.ProcessingFactor(StationSkills(function)),ProcessingTraits(function,option),
            BlacksmithFunctionRules.Station(function)==BlacksmithFunction.Enchanting
                ? MagicFor(equipment).Factor(function,option)
                : PlanForOperation(function,equipment,option)?.Factor ?? 1f,
            specialty ? .90f : 1f,epic?1.50f:1f);
    }

    private float CalculateBlueprintDuration(BlacksmithFunction function, EquipmentDefinition definition,
        CraftOptions options, bool perfect)
    {
        bool master=blueprintProficiency.GetMasteryPoints(definition.id)>=BlueprintProficiencyTracker.MasteryLimit;
        if (BlacksmithFunctionRules.TryGetBlueprintSpecialty(definition, out var specialty)) function = specialty;
        return definition.craftTimeSeconds * CapacityFactor(blueprintProficiency.GetUpgrades(definition.id).DurationFactor,
            options.DurationFactor, options.precise ? ArtisanGrowth.ProcessingFactor(StationSkills(function)) : 1f,
            ManufactureTraits(function, options.precise),
            options.plan?.OrderCost(perfect, master, Blessing.ActiveForgeBonus) ?? 1f);
    }

    private static float CalculateProcessingDuration(EquipmentItem equipment, EquipmentProcessingOption option) =>
        option == EquipmentProcessingOption.Socket ? EquipmentProcessingRules.SocketingDurationSeconds :
        EquipmentOperationDuration(equipment.craftTimeSeconds, equipment.rank) / 3f;

    // 成品加工保留原来同阶工时曲线，只由目标装备决定。
    private static float EquipmentOperationDuration(float seconds, int rank)
    {
        float factor = Mathf.Lerp(1.15f, 0.62f, Mathf.InverseLerp(1f, EquipmentQualityRules.MaxRank, rank));
        return Mathf.Clamp(Mathf.Max(6f, seconds) * (1f + rank * 0.08f) * factor, 4f, 600f);
    }

    internal static bool WorkerMeetsRequirements(GameCharacter worker,
        EquipmentDefinition definition)
    {
        if (worker == null || !worker.IsAlive || definition?.craftRequirements == null) return false;
        foreach (EquipmentCraftRequirement requirement in definition.craftRequirements)
        {
            if (requirement == null || requirement.isTool) continue;
            if (worker.GetSkillLevel(requirement.id, SkillType.Production) < requirement.level)
                return false;
        }
        return true;
    }

    private bool TrySelectQualifiedWorker(BlacksmithFunction function,
        EquipmentDefinition definition, out GameCharacter worker)
    {
        worker = null;
        if (!WorkerMeetsRequirements(StationSkills(function), definition)) return false;
        worker = NextWorker(function);
        return worker != null;
    }

    // 仅供技能查询。GetSkillLevel 会逐个技能 ID 取最大值，绝不把技能写回实际工匠。
    private readonly GameCharacter[] skillViews = new GameCharacter[FunctionCount];
    internal GameCharacter StationSkills(BlacksmithFunction function)
    {
        var roster = workers[(int)function];
        if (roster.Count == 1) return roster[0]?.CanWork == true ? roster[0] : null;
        var view = skillViews[(int)function] ??= new GameCharacter
        {
            displayName = BlacksmithFunctionRules.Label(function) + "工位共享技能",
            productionProfessionId = ProductionProfessionRegistry.Id, health = 1
        };
        view.skills.Clear();
        bool available = false;
        foreach (var person in workers[(int)function])
        {
            if (person?.CanWork != true) continue;
            available = true;
            view.skills.AddRange(person.skills);
        }
        return available ? view : null;
    }

    private GameCharacter SnapshotGemSkills()
    {
        var snapshot = new GameCharacter { productionProfessionId = ProductionProfessionRegistry.Id, health = 1 };
        foreach (var skill in StationSkills(BlacksmithFunction.Processing).skills)
            if (ProductionSkillTreeRegistry.FindNode(skill?.id)?.branchId == "gem" ||
                skill?.id is ArtisanGrowth.Cutting or ArtisanGrowth.Finishing)
                snapshot.skills.Add(skill.Copy());
        return snapshot;
    }

    internal GameCharacter NextWorker(BlacksmithFunction function)
    {
        GameCharacter best = null;
        float shortest = float.PositiveInfinity;
        foreach (var candidate in workers[(int)function])
        {
            if (candidate?.CanWork != true) continue;
            float pending = 0;
            foreach (var job in QueueFor(function))
                if (job.worker == candidate) pending += Mathf.Max(0, job.durationSeconds - job.elapsedSeconds);
            if (pending >= shortest) continue;
            best = candidate;
            shortest = pending;
        }
        return best;
    }

    private static bool TryCalculatePreviewMaterialScore(EquipmentDefinition definition,
        BlueprintUpgrades upgrades, CraftOptions options, InventorySystem inventory, int materialQualityMask, bool preferHighQuality,
        out float materialScore)
    {
        materialScore = 0f;
        if (definition == null || inventory == null || materialQualityMask == 0) return false;

        float weightedScore = 0f;
        float totalWeight = 0f;
        var alreadyUsed = new Dictionary<string, int>();
        IReadOnlyList<ItemQuality> qualities = ItemQualityRules.Qualities;
        foreach (EquipmentMaterialRequirement material in definition.materialRequirements)
        {
            if (material == null) continue;
            int remaining = options.RequiredAmount(upgrades, material.amount);
            ItemDefinition itemDefinition = ItemRegistry.Find(material.id);
            int baseValue = Mathf.Max(1, itemDefinition?.value ?? 1);
            for (int qualityIndex = 0; qualityIndex < qualities.Count && remaining > 0;
                 qualityIndex++)
            {
                int orderedIndex = preferHighQuality
                    ? qualities.Count - 1 - qualityIndex
                    : qualityIndex;
                ItemQuality quality = qualities[orderedIndex];
                if (!ItemQualityRules.Includes(materialQualityMask, quality)) continue;

                string key = $"{material.id}\u001f{(int)quality}";
                int used = alreadyUsed.TryGetValue(key, out int current) ? current : 0;
                int available = Mathf.Max(0,
                    inventory.GetConsumableQuantity(material.id, ItemQualityRules.Bit(quality)) - used);
                int consumed = Mathf.Min(remaining, available);
                if (consumed <= 0) continue;

                alreadyUsed[key] = used + consumed;
                float weight = baseValue * consumed;
                weightedScore += weight * ItemQualityRules.Score(quality);
                totalWeight += weight;
                remaining -= consumed;
            }
            if (remaining > 0) return false;
        }

        materialScore = totalWeight <= 0f ? 0f : weightedScore / totalWeight;
        return true;
    }

    // 同件装备只入库、出库一次。未确认的任务不会被执行按钮或日结领取。
    internal bool StageEngraving(EquipmentItem gear, InventorySystem inventory, out string message)
    {
        const BlacksmithFunction station=BlacksmithFunction.Enchanting;
        var queue=QueueFor(station);
        var draft=queue.Find(j=>j.pendingEngrave && j.equipment==gear);
        if(gear==null || gear.processingPoints<=(draft?.engravingsLeft??0) ||
           gear.magicCapacity>=EquipmentProcessingRules.MaxMagicValue)
        {
            message="可用加工点不足或魔力已满。";
            return false;
        }
        if(draft==null)
        {
            if(!TryEnqueue(station,gear,inventory,EquipmentProcessingOption.Engrave,out message)) return false;
            draft=queue[queue.Count-1];
            draft.pendingEngrave=true;
            draft.scheduled=false;
        }
        draft.engravingsLeft++;
        message=$"{gear.DecoratedName} · 刻印 ×{draft.engravingsLeft}。";
        return true;
    }

    internal void ConfirmEngravings(InventorySystem inventory,bool timed=false)
    {
        const BlacksmithFunction station=BlacksmithFunction.Enchanting;
        var confirmed=new HashSet<BlacksmithJob>();
        foreach(var job in QueueFor(station))
            if(job.pendingEngrave)
            {
                job.pendingEngrave=false;
                if(timed) job.scheduled=AutoStart(station) && !QueueFor(station).Exists(other=>other!=job && IsWaiting(other));
                else confirmed.Add(job);
            }
        if(confirmed.Count>0) ProcessQueues(inventory,true,only:station,selected:confirmed);
    }

    public bool TryCancelJob(BlacksmithFunction function, string jobId,
        InventorySystem inventory, out string message)
    {
        message = string.Empty;
        if (inventory == null || string.IsNullOrWhiteSpace(jobId))
        {
            message = "无法取消该任务。";
            return false;
        }
        List<BlacksmithJob> queue = QueueFor(function);
        int index = queue.FindIndex(job => job != null && job.id == jobId);
        if (index < 0)
        {
            message = "队列中找不到该任务。";
            return false;
        }

        BlacksmithJob job = queue[index];
        if(job.secondsLeft>0)
        {
            message="正在制作中，不能撤销。";
            return false;
        }
        if (job.Progress >= 1f)
        {
            message = "成品等待入库，请先腾出仓库空间。";
            return false;
        }
        if (job.pendingEngrave && job.engravingsLeft>1)
        {
            job.engravingsLeft--;
            message=$"{job.DisplayName} · 刻印 ×{job.engravingsLeft}。";
            return true;
        }
        if (job.stoneCut.HasValue)
        {
            message=$"已取消{job.ProcessingLabel}，{job.DisplayName}已原样返还。";
            RefundMaterials(job.consumedMaterials,inventory);
        }
        else if (job.IsBlueprintJob || job.designOrder)
        {
            if(job.designOrder) SettleDesignValue(job,true);
            if (job.blessed) Blessing.Release(false);
            RefundMaterials(job.consumedMaterials, inventory);
            message = $"已取消 {job.DisplayName}，全部材料已返还。";
        }
        else if (job.equipment != null)
        {
            if (job.design != null && job.design.uses++ == 0) inventory.Receive(job.design.AsItem());
            bool refundedMaterials = job.consumedMaterials != null &&
                job.consumedMaterials.Count > 0;
            RefundMaterials(job.consumedMaterials, inventory);
            InventoryItem returnedItem = job.equipment.ToInventoryItem();
            inventory.EnsureCapacityFor(returnedItem);
            inventory.Receive(returnedItem);
            message = refundedMaterials
                ? $"已取消 {job.DisplayName}，装备和加工材料已返回背包。"
                : $"已取消 {job.DisplayName}，装备已返回背包。";
        }
        queue.RemoveAt(index);
        return true;
    }

    private static void RefundMaterials(List<InventoryItem> materials, InventorySystem inventory)
    {
        if (materials == null || inventory == null) return;
        foreach (InventoryItem material in materials)
        {
            if (material?.item == null || material.quantity <= 0) continue;
            inventory.Receive(material);
        }
        materials.Clear();
    }

    // 工单独立于工艺页面。产能按件预扣，计时独立于配方消耗。
    // 回合产能只够一部分时，按相同比例推进本件，下一回合接着做。
    internal const float SecondsPerItem = 3f;
    internal Action<BlacksmithJob> OutputStored;
    internal Action<BlacksmithJob> StepFinished;

    internal void StartQueue(BlacksmithFunction station)
    {
        foreach(var job in QueueFor(station))
            if(job!=null && !job.pendingEngrave && job.Progress<1) job.scheduled=true;
    }

    internal BlacksmithJob ActiveOrder(BlacksmithFunction station)
    {
        foreach(var job in QueueFor(station))
        {
            if(job==null || job.pendingEngrave) continue;
            if(job.Progress>=1 || !job.scheduled || job.worker?.CanWork!=true) return null;
            if(!job.stoneCut.HasValue && job.secondsLeft<=0 && AvailableCapacity(station)<=0) return null;
            return job;
        }
        return null;
    }

    internal bool Producing
    {
        get
        {
            foreach(var station in BlacksmithFunctionRules.Stations)
                if(ActiveOrder(station)!=null) return true;
            return false;
        }
    }

    internal void AdvanceProduction(float seconds,InventorySystem inventory)
    {
        if(inventory==null || seconds<=0) return;
        foreach(var station in BlacksmithFunctionRules.Stations)
        {
            if(ActiveOrder(station)==null) continue;
            ProcessQueues(inventory,true,only:station,seconds:seconds);
        }
    }

    private bool AdvanceOrder(BlacksmithFunction station,BlacksmithJob job,ref float seconds)
    {
        if(seconds<=0 || job.worker?.CanWork!=true) return false;
        // 切割也需要完整的制作时间，但不占用回合产能。
        if(job.secondsLeft<=0 && job.stoneCut.HasValue)
            job.secondsLeft=SecondsPerItem;
        else if(job.secondsLeft<=0)
        {
            float left=job.durationSeconds-job.elapsedSeconds;
            float take=Mathf.Min(left,AvailableCapacity(station));
            if(take<=0) return false;
            Spent(station)+=take;
            job.elapsedSeconds=take>=left ? job.durationSeconds : job.elapsedSeconds+take;
            job.secondsLeft=SecondsPerItem*take/job.durationSeconds;
        }
        if(seconds+.00001f<job.secondsLeft)
        {
            job.secondsLeft-=seconds;
            seconds=0;
            return false;
        }
        seconds=seconds-job.secondsLeft;
        if(seconds<.00001f) seconds=0;
        job.secondsLeft=0;
        return job.elapsedSeconds>=job.durationSeconds;
    }

    public void BeginDay()
    {
        forgeSpent = processingSpent = magicSpent = 0;
        foreach(var station in BlacksmithFunctionRules.Stations)
            foreach(var job in QueueFor(station))
                if(job!=null && !job.pendingEngrave && job.Progress<1) job.scheduled=AutoCarry(station);
        Actions.BeginDay();
    }
    public void ExecuteQueue(BlacksmithFunction function, InventorySystem inventory) =>
        ProcessQueues(inventory, true, only: BlacksmithFunctionRules.Station(function));
    // 两个开关按工位独立保存。旧档的两个掩码都为零，默认新单自动开工，跨日等候确认。
    private int manualStations, carryStations;
    private static int StationBit(BlacksmithFunction station) => 1 << (int)BlacksmithFunctionRules.Station(station);
    internal bool AutoStart(BlacksmithFunction station) => (manualStations & StationBit(station))==0;
    internal bool AutoCarry(BlacksmithFunction station) => (carryStations & StationBit(station))!=0;
    internal void ToggleAutomatic(BlacksmithFunction station,bool crossDay)
    {
        if(crossDay) carryStations ^= StationBit(station);
        else
        {
            manualStations ^= StationBit(station);
            if(AutoStart(station)) StartQueue(station);
        }
    }

    // 新订单不能越过上回合暂停的订单。手动启动后，已进入执行状态的整批继续完成。
    private void QueueJob(BlacksmithJob job)
    {
        var queue=QueueFor(job.function);
        job.scheduled=AutoStart(job.function) && !queue.Exists(IsWaiting);
        queue.Add(job);
    }
    private static bool IsWaiting(BlacksmithJob job) =>
        job!=null && !job.scheduled && !job.pendingEngrave && job.Progress<1;
    internal bool NeedsStart(BlacksmithFunction station)
    {
        foreach(var job in QueueFor(station))
        {
            if(job==null || job.pendingEngrave) continue;
            return IsWaiting(job) && job.worker?.CanWork==true &&
                (job.stoneCut.HasValue || AvailableCapacity(station)>0);
        }
        return false;
    }
    // 已预扣产能的在制部分仅跳过倒计时，不重复扣减。刻印草稿和待选符文原样保留。
    public void FinishDay(InventorySystem inventory)
    {
        foreach(var station in BlacksmithFunctionRules.Stations)
            foreach(var job in QueueFor(station))
                if(job!=null && !job.pendingEngrave) job.secondsLeft=0;
        ProcessQueues(inventory,true);
    }

    // 背包腾出空间后仅重试入库，不推进未完成的订单。
    public void CollectFinished(InventorySystem inventory) => ProcessQueues(inventory, false);

    // 独立测试可注入固定工作量。游戏不再根据帧间隔调用。
    internal void Tick(float points, InventorySystem inventory) => ProcessQueues(inventory, false, Mathf.Max(0, points));

    private void ProcessQueues(InventorySystem inventory, bool allocate, float points = 0, BlacksmithFunction? only = null, HashSet<BlacksmithJob> selected = null, float seconds = -1)
    {
        if (inventory == null) return;
        bool timed=seconds>=0;
        foreach (var function in BlacksmithFunctionRules.Stations)
        {
            if (only.HasValue && function != only.Value) continue;
            float remaining=seconds;
            float budget = points;
            List<BlacksmithJob> queue = QueueFor(function);
            if (queue.Count == 0) continue;
            completed.Clear();
            for (int jobIndex = 0; jobIndex < queue.Count; jobIndex++)
            {
                BlacksmithJob job = queue[jobIndex];
                if (job == null || (!job.designOrder && !job.IsBlueprintJob && job.equipment == null && job.CutStone==null) ||
                    (job.IsGemBlueprintJob && GemRegistry.Find(job.gemBlueprintId) == null) ||
                    (!job.IsGemBlueprintJob && job.IsBlueprintJob &&
                     EquipmentRegistry.Find(job.blueprintId) == null))
                {
                    completed.Add(jobIndex);
                    continue;
                }

                if (job.pendingEngrave || selected!=null && !selected.Contains(job)) continue;
                if (timed && !job.scheduled && job.Progress<1) break;
                if (job.stoneCut is StoneCut mode)
                {
                    if(timed)
                    {
                        if(!AdvanceOrder(function,job,ref remaining)) break;
                    }
                    else if(!allocate || job.secondsLeft>0 || job.worker?.CanWork!=true) break;

                    var stone=job.CutStone.item;
                    job.cutResults=RawGemRules.Cut(stone,mode,worker:job.gemSkillsAtStart);
                    job.processingApplied=true;
                    if(job.cutResults==null)
                    {
                        completionMessages.Enqueue($"{job.DisplayName} · {mode}失败，原石已完全损毁。");
                        StepFinished?.Invoke(job);
                    }
                    else
                    {
                        inventory.Receive(job.CutStone);
                        var changes=job.cutResults;
                        completionMessages.Enqueue($"{job.DisplayName} · {mode}完成，质量 {changes[0].delta:+0;-0;0}，光泽 {changes[1].delta:+0;-0;0}，花纹 {changes[2].delta:+0;-0;0}。");
                        OutputStored?.Invoke(job);
                    }
                    completed.Add(jobIndex);
                    continue;
                }
                if (!job.processingApplied && job.processingOption==EquipmentProcessingOption.Engrave &&
                    (job.equipment.magicCapacity>=EquipmentProcessingRules.MaxMagicValue || job.equipment.processingPoints<=0))
                {
                    inventory.Receive(job.equipment.ToInventoryItem());
                    completionMessages.Enqueue($"{job.DisplayName} 已停止刻印，装备已返还。");
                    completed.Add(jobIndex);
                    continue;
                }
                // 旧版可接收精良以上装备。只撤销未结算的精锻，已完工待入库的成品保持原状。
                if (!job.processingApplied && job.function == BlacksmithFunction.Processing &&
                    job.processingOption == EquipmentProcessingOption.Polish &&
                    job.equipment?.quality >= EquipmentProcessingRules.LimitFor(job.worker))
                {
                    RefundMaterials(job.consumedMaterials, inventory);
                    inventory.Receive(job.equipment.ToInventoryItem());
                    completionMessages.Enqueue($"{job.DisplayName} 已达到精锻上限，装备及辅料已返还。");
                    completed.Add(jobIndex);
                    continue;
                }
                if (timed && job.Progress<1f)
                {
                    if(!AdvanceOrder(function,job,ref remaining)) break;
                }
                else if (job.Progress < 1f)
                {
                    if(job.secondsLeft>0) break;
                    // 按本组已用产能结算，工匠升级不补充产能。
                    if (allocate) budget = AvailableCapacity(function);
                    if (budget <= 0 || job.worker?.CanWork != true) break;
                    float left = job.durationSeconds - job.elapsedSeconds;
                    if (allocate) Spent(function) += Mathf.Min(budget, left);
                    if (budget + .0001f < left)
                    {
                        job.elapsedSeconds += budget;
                        break;
                    }
                    budget = Mathf.Max(0, budget-left);
                    job.elapsedSeconds = job.durationSeconds;
                }

                if (job.salvage)
                {
                    if (job.SocketRecovery ? !StoreSocketRecovery(job,inventory) : !StoreSalvage(job,inventory)) break;
                    OutputStored?.Invoke(job);
                    completed.Add(jobIndex);
                    continue;
                }
                if (job.designOrder)
                {
                    SettleDesignValue(job,false);
                    int copies=job.magicPlan?.ExtraSheet()==true?2:1;
                    int tier=job.DesignRelic?.tier??0; // 旧档中的已付订单沿用原加成范围。
                    var library=inventory.Designs;
                    for(int n=0;n<copies;n++)
                    {
                        // 旧设计订单没有记录独具匠心，沿用玩家读档后的技能等级。
                        int level=job.decorationTier>0 ? job.decorationTier-1 : Ingenuity;
                        var sheet=DecorationDesign.Create(job.decorationRace,library,level,job.magicPlan,tier);
                        library.Add(sheet);
                        inventory.Receive(sheet.AsItem());
                        completionMessages.Enqueue($"{job.DisplayName}《{sheet.title}》绘制完成，{sheet.Kind} · 可用 {sheet.uses} 次。");
                    }
                    OutputStored?.Invoke(job);
                    completed.Add(jobIndex);
                    continue;
                }
                if (job.IsGemBlueprintJob && job.gem == null)
                {
                    GemDefinition definition = GemRegistry.Find(job.gemBlueprintId);
                    if (definition != null)
                    {
                        if (job.gemSkillsAtStart != null) job.gemSkillsAtStart.trait = job.worker.trait;
                        GemCraftingSystem.CreateWithTools(definition,job.consumedMaterials,
                            job.gemSkillsAtStart,job.processingPlan,out job.gem,out job.gemResult,finish:job.gemFinish);
                        if(job.gem!=null) job.processingPlan?.FinishGem(job);
                        if (job.gem == null) completionMessages.Enqueue(job.gemResult);
                    }
                }
                else if (!job.IsGemBlueprintJob && job.IsBlueprintJob && job.equipment == null)
                {
                    job.equipment = EquipmentCraftingSystem.CreateOutput(
                        EquipmentRegistry.Find(job.blueprintId), job.upgrades, job.qualityScore,
                        job.materialQualityScore, job.blueprintProficiencyScoreAtStart, out job.doubleOutput,
                        job.bonusLevels, out job.bonusResult,
                        job.options.plan);
                    if (job.equipment != null)
                    {
                        job.options.plan?.Finish(job, Forge.Guaranteed(job.blueprintId));
                        Actions.OnForged(job);
                        LessonForge?.Invoke(job);
                        if(EffectsSample)
                        {
                            job.equipment.SetQuality(NextSampleQuality);
                            sampleCrafts++;
                            job.doubleOutput=false;
                            job.copies=1;
                        }
                    }
                }
                if (!job.IsGemBlueprintJob && job.equipment == null)
                {
                    if (job.blessed) Blessing.Release(false);
                    RefundMaterials(job.consumedMaterials, inventory);
                    StepFinished?.Invoke(job);
                    completed.Add(jobIndex);
                    continue;
                }
                if (job.IsGemBlueprintJob && job.gem == null)
                {
                    RefundMaterials(job.consumedMaterials, inventory);
                    completed.Add(jobIndex);
                    continue;
                }
                // 完工时只抽一次，选择前不入库、不触发经验或委托，也不占用后续工单的产能。
                if(!job.processingApplied && job.Shard is ManaShard shard)
                {
                    job.runeChoices=shard.Draw(job.EnchantPreview(),job.magicPlan,job.ShardCount-job.runes.Count-1);
                    // 每枚残片在实际候选中等概率选择，后续候选按已占用的魔力和槽位重算。
                    while(job.randomRunes && job.AwaitingRune)
                        if(!PickRune(job,UnityEngine.Random.Range(0,job.runeChoices.Length),out _)) job.randomRunes=false;
                    if(job.AwaitingRune)
                    {
                        HoldEnchantment(job);
                        completed.Add(jobIndex);
                        StepFinished?.Invoke(job);
                        continue;
                    }
                }
                if(!job.IsBlueprintJob && job.processingOption==EquipmentProcessingOption.Enchant)
                {
                    StoreEnchantment(job,inventory);
                    completed.Add(jobIndex);
                    continue;
                }
                // 蓝图任务只负责制造装备。加工状态仅适用于从背包提交的现有装备，
                // 否则科学/魔法制造会错误地附带旧的镶嵌或附魔效果。
                if (!job.IsBlueprintJob && !job.processingApplied)
                {
                    job.processingResultLabel = ApplyProcessing(job);
                    if(job.engravingsLeft>1 && job.equipment.processingPoints>0 &&
                        job.equipment.magicCapacity<EquipmentProcessingRules.MaxMagicValue)
                    {
                        StepFinished?.Invoke(job);
                        job.engravingsLeft--;
                        job.elapsedSeconds=0;
                        jobIndex--;
                        continue;
                    }
                    job.engravingsLeft=0;
                    job.processingApplied = true;
                }
                bool stored;
                if (job.IsBlueprintJob && !job.IsGemBlueprintJob)
                {
                    job.equipment.forgeInputs ??= new ForgeInputs(job.consumedMaterials,job.OutputCount,job.waived);
                    stored = EquipmentCraftingSystem.StoreOutput(inventory, job.equipment, job.OutputCount, Blessing,
                        job.options.plan?.incense==true);
                }
                else if (job.IsGemBlueprintJob)
                    stored=ProcessingPlan.StoreGems(inventory,job);
                else
                {
                    InventoryItem output = job.equipment.ToInventoryItem();
                    inventory.EnsureCapacityFor(output);
                    stored = inventory.AddItemToEnd(output) || inventory.AddItem(output);
                }
                if (!stored)
                {
                    job.elapsedSeconds = job.durationSeconds;
                    break;
                }
                if (job.processingOption == EquipmentProcessingOption.RemoveGem)
                    inventory.Receive(job.gem.ToInventoryItem());
                NotifyStored(job,inventory);
                if (job.IsGemBlueprintJob)
                {
                    blueprintProficiency.RegisterCraft(
                        job.gemBlueprintId, job.gem.quality);
                    string result = job.gemResult ?? $"{job.DisplayName} 加工完成，{job.gem.gemAttributes?.Format()}。";
                    completionMessages.Enqueue(result);
                }
                else if (job.IsBlueprintJob)
                {
                    blueprintProficiency.RegisterCraft(
                        job.blueprintId, job.equipment.quality, job.OutputCount);
                    if (job.options.plan!=null)
                    {
                        Forge.Completed(job.blueprintId);
                        if (job.waived || job.keptRelic)
                            foreach(var entry in job.consumedMaterials)
                                if (CraftRelic.Find(entry.item?.definitionId)!=null ? job.keptRelic : job.waived)
                                    inventory.Receive(entry);
                        if (job.waived) job.bonusResult+=" 本单材料免耗。";
                        if (job.keptRelic) job.bonusResult+=" 圣遗物免耗。";
                    }
                    if (job.blessed) Blessing.Release(true);
                    CraftCompleted?.Invoke(job.equipment, job.durationSeconds);
                    int experience = ArtisanGrowth.CraftExperience(job.equipment.rank,job.worker,job.equipment.traits);
                    CraftExperience?.Invoke(job.worker, experience);
                    if (!job.waived) job.bonusResult += ThriftyBonus(job.worker, job.consumedMaterials, inventory,job.equipment.forgeInputs);
                    completionMessages.Enqueue(
                        $"{job.DisplayName}{(job.OutputCount>1 ? $" ×{job.OutputCount}" : "")} 制造完成：{job.equipment.QualityLabel}品质，工匠经验 +{experience}。{job.bonusResult}");
                }
                else if (job.function == BlacksmithFunction.Socketing)
                {
                    string action = job.processingOption == EquipmentProcessingOption.RemoveGem ? "拆下宝石" : "镶嵌";
                    completionMessages.Enqueue($"{job.DisplayName} {action}完成：{job.processingResultLabel}。");
                }
                else if (BlacksmithFunctionRules.SupportsEquipmentProcessing(job.function))
                {
                    completionMessages.Enqueue(
                        $"{job.DisplayName} {EquipmentProcessingRules.Label(job.processingOption)}完成：" +
                        $"{job.processingResultLabel}，剩余强化次数 {job.equipment.processingPoints}。");
                }
                else if (job.function == BlacksmithFunction.Decoration)
                {
                    completionMessages.Enqueue(
                        $"{job.DisplayName} · {job.processingResultLabel}，剩余装饰点 {job.equipment.decorationPoints}。");
                }
                completed.Add(jobIndex);
            }

            for (int index = completed.Count - 1; index >= 0; index--)
            {
                queue.RemoveAt(completed[index]);
            }
        }
    }

    private void NotifyStored(BlacksmithJob job,InventorySystem inventory)
    {
        if((job.processingPlan!=null || job.magicPlan!=null) && job.waived)
            foreach(var input in job.consumedMaterials)
                if(!job.IsGemBlueprintJob || input.item?.type==ItemType.RawGem) inventory.Receive(input);
        OutputStored?.Invoke(job);
        JobStored?.Invoke(job);
    }

    private string ApplyProcessing(BlacksmithJob job)
    {
        EquipmentItem equipment = job.equipment;
        int rank = EquipmentQualityRules.ClampRank(equipment.rank);
        string result = string.Empty;
        switch (job.function)
        {
            case BlacksmithFunction.Forging:
                equipment.forgingLevel = Mathf.Max(equipment.forgingLevel, rank);
                break;
            case BlacksmithFunction.Crafting:
                equipment.craftingLevel = Mathf.Max(equipment.craftingLevel, rank);
                break;
            case BlacksmithFunction.Processing:
                equipment.processingLevel = Mathf.Max(equipment.processingLevel, rank);
                if(job.processingPlan!=null) return job.processingPlan.Process(job,Actions);
                // 升级前已支付的订单仍按旧版结算。
                equipment.processingPoints = Mathf.Max(0, equipment.processingPoints - 1);
                switch (job.processingOption)
                {
                    case EquipmentProcessingOption.Polish:
                        int percent = EquipmentProcessingRules.PolishPercent(job.worker, equipment.quality);
                        bool allowed = equipment.quality < EquipmentProcessingRules.LimitFor(job.worker);
                        bool passed = allowed && (job.guaranteedPolish || UnityEngine.Random.Range(0,100)<percent);
                        if (allowed && !passed && Actions.TakeRetry()) passed = UnityEngine.Random.Range(0,100)<percent;
                        if (passed)
                        {
                            equipment.SetQuality((EquipmentQuality)((int)equipment.quality + 1));
                            result = $"成功提升至{equipment.QualityLabel}品质";
                        }
                        else
                        {
                            result = "品质未提升";
                        }
                        break;
                    case EquipmentProcessingOption.Socket:
                        if (equipment.SocketLevel < EquipmentProcessingRules.MaxSocketLevel &&
                            UnityEngine.Random.value < SocketChance(job.worker))
                        {
                            equipment.socketCount = equipment.SocketLevel + 1;
                            result = $"宝石凹槽已升至{equipment.SocketLevel}级";
                        }
                        else result = $"升级失败，宝石凹槽仍为{equipment.SocketLevel}级";
                        break;
                    case EquipmentProcessingOption.Engrave:
                        // 刻印由附魔工艺执行，见 BlacksmithFunction.Enchanting 分支。
                        break;
                }
                break;
            case BlacksmithFunction.Socketing:
            {
                if (job.processingOption == EquipmentProcessingOption.RemoveGem)
                {
                    job.gem = equipment.SocketedGem;
                    equipment.socketedGems.Remove(job.gem);
                    equipment.processMarks &= ~ProcessMark.Setting;
                    equipment.socketedCount = equipment.GetUsedSocketCount();
                    result = job.gem.displayName;
                    break;
                }
                GameItem gem = job.consumedMaterials[0].item;
                equipment.socketedGems ??= new List<GameItem>();
                equipment.socketedGems.Add(gem);
                equipment.processMarks &= ~ProcessMark.Setting;
                if(job.processingPlan?.setting==true) equipment.processMarks |= ProcessMark.Setting;
                equipment.socketedCount = equipment.GetUsedSocketCount();
                result = gem.displayName;
                job.consumedMaterials.Clear();
                break;
            }
            case BlacksmithFunction.Enchanting:
                if (job.processingOption == EquipmentProcessingOption.Enchant)
                {
                    // 附魔：把选中的符文逐枚镶嵌，每枚占用1个符文槽与等量可使用魔力。
                    int beforeMagic=equipment.magicValue;
                    if (RuneSocketSystem.TrySocketRunesDirect(equipment, job.runes, out string reason,job.magicPlan))
                    {
                        int magicCost=equipment.magicValue-beforeMagic;
                        result = $"镶嵌{job.runes.Count}枚符文（{job.RuneLabel.Replace("镶嵌", string.Empty)}），" +
                            $"已用魔力{magicCost:+0;-0;0}（{equipment.magicValue}/{equipment.magicCapacity}），" +
                            $"符文槽{equipment.runeSlotUsed}/{equipment.runeSlotCount}，" +
                            $"共鸣{equipment.ActiveResonances.Count}组";
                    }
                    else
                    {
                        result = $"符文镶嵌失败：{reason}";
                    }
                }
                else if (job.processingOption == EquipmentProcessingOption.Engrave)
                {
                    if(job.magicPlan!=null) return job.magicPlan.Engrave(equipment);
                    equipment.processMarks|=ProcessMark.Engraved;
                    // 旧订单也只增加魔力。
                    equipment.processingPoints = Mathf.Max(0, equipment.processingPoints - 1);
                    int gainedMagic = Mathf.Min(EquipmentProcessingRules.MaxMagicValue-equipment.magicCapacity,
                        UnityEngine.Random.Range(EquipmentProcessingRules.EngraveMinMagic,EquipmentProcessingRules.EngraveMaxMagic+1));
                    equipment.magicCapacity+=gainedMagic;
                    result = $"魔力上限+{gainedMagic}（当前 {equipment.magicCapacity}）";
                }
                else
                {
                    equipment.enchantmentLevel = Mathf.Max(equipment.enchantmentLevel, rank);
                }
                break;
            case BlacksmithFunction.Decoration:
            {
                var odds = new DecorationOdds(job.decorationRace, job.decorationTier == 0 ? 3 : job.decorationTier-1, job.design,job.magicPlan);
                DecorationStyle style = odds.Roll();
                job.decorationFailed = style == null;
                if(job.magicPlan!=null) return job.magicPlan.Decorate(job,style);
                equipment.processMarks|=ProcessMark.Decorated;
                equipment.decorationPoints--;
                if (job.decorationFailed) return "装饰失败，原风格不变";
                equipment.SetDecorationStyle(style);
                result = $"{DecorationRegistry.RaceLabel(job.decorationRace)}·{style.displayName}（{style.rank}阶）";
                break;
            }
        }

        if (job.function is BlacksmithFunction.Forging or BlacksmithFunction.Crafting)
        {
            equipment.value = Mathf.Max(equipment.value,
                Mathf.RoundToInt(equipment.value * (1f + rank * 0.03f)));
        }

        return result;
    }
}
