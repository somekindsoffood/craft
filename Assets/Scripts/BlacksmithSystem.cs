using System;
using System.Collections.Generic;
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
    private static readonly string[] names =
    {
        "锻造", "制作", "加工", "科学", "魔法", "装饰"
    };

    private static readonly ToolCapability[] capabilities =
    {
        ToolCapability.BlacksmithForging,
        ToolCapability.BlacksmithCrafting,
        ToolCapability.BlacksmithProcessing,
        ToolCapability.BlacksmithSocketing,
        ToolCapability.BlacksmithEnchanting,
        ToolCapability.BlacksmithDecoration
    };

    public static string Label(BlacksmithFunction function) => names[(int)function];

    public static ToolCapability Capability(BlacksmithFunction function) => capabilities[(int)function];

    /// <summary>
    /// 返回该工艺可对成品装备执行的操作方式。加工为精锻/开槽/宝石加工，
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

    /// <summary>
    /// 锻造、制作、科学、附魔四种工艺都能制造图纸，图纸以自身主技能决定归属工艺。
    /// </summary>
    public static bool SupportsBlueprintCrafting(BlacksmithFunction function)
    {
        return function == BlacksmithFunction.Forging ||
               function == BlacksmithFunction.Crafting ||
               function == BlacksmithFunction.Socketing ||
               function == BlacksmithFunction.Enchanting;
    }

    public static bool TryGetBlueprintFunction(EquipmentDefinition definition,
        out BlacksmithFunction function)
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

    /// <summary>图纸只能在其第一条制造技能对应的工艺中制造。</summary>
    public static bool CanCraftBlueprint(BlacksmithFunction function, EquipmentDefinition definition)
    {
        return TryGetBlueprintFunction(definition, out BlacksmithFunction requiredFunction) &&
               requiredFunction == function;
    }

    public static string ToolId(BlacksmithFunction function, int rank)
    {
        return $"tool_blacksmith_{(int)function + 1}_{EquipmentQualityRules.ClampRank(rank)}";
    }
}

[Serializable]
public sealed class BlacksmithJob
{
    public string id;
    public BlacksmithFunction function;
    public EquipmentItem equipment;
    public string blueprintId;
    public string gemBlueprintId;
    public GameItem gem;
    // 附魔=符文镶嵌：入队时从背包扣除的符文实例，取消时随材料一并返还。
    public List<GameItem> runes = new();
    public GameCharacter worker;
    public int toolRank;
    public float elapsedSeconds;
    public float durationSeconds;
    public List<InventoryItem> consumedMaterials = new();
    public BlueprintUpgrades upgrades;
    public bool doubleOutput;
    public bool holyTrial;
    public float blueprintProficiencyScoreAtStart;
    public float materialQualityScore;
    public float skillQualityScore;
    public float proficiencyQualityScore;
    public float specializationQualityScore;
    public float qualityScore;
    public EquipmentProcessingOption processingOption;
    public DecorationRace decorationRace = DecorationRace.Human;
    public bool processingApplied;
    public string processingResultLabel;

    public bool IsGemBlueprintJob => !string.IsNullOrWhiteSpace(gemBlueprintId);
    public bool IsBlueprintJob => !string.IsNullOrWhiteSpace(blueprintId) || IsGemBlueprintJob;

    public string DisplayName
    {
        get
        {
            if (equipment != null) return equipment.displayName;
            if (IsGemBlueprintJob) return GemRegistry.Find(gemBlueprintId)?.displayName ?? "未知宝石";
            return EquipmentRegistry.Find(blueprintId)?.displayName ?? "未知装备";
        }
    }

    public float Progress => durationSeconds <= 0f
        ? 1f
        : Mathf.Clamp01(elapsedSeconds / durationSeconds);

    public string ProgressLabel => $"{Progress * 100f:0}%";
    public string QualityScoreLabel => EquipmentCraftQualityRules.FormatScore(qualityScore);
    public string ProcessingLabel => EquipmentProcessingRules.Label(processingOption);

    /// <summary>附魔任务要镶嵌的符文名，队列与完成消息用。</summary>
    public string RuneLabel
    {
        get
        {
            if (runes == null || runes.Count == 0) return string.Empty;
            var names = new List<string>();
            foreach (GameItem rune in runes)
            {
                if (rune != null) names.Add(rune.displayName);
            }
            return names.Count == 0 ? string.Empty : $"镶嵌{string.Join("、", names)}";
        }
    }
}

[Serializable]
public sealed class HolyTrialProgress
{
    public const int Limit = 6;
    public int attempts;
    public bool completed;

    public static float ScoreBonus(int rank, float material, float proficiency) =>
        rank == 7 && material >= 2.5f && proficiency >= 1f ? 4.5f : 0f;

    public bool Eligible(int rank, float material, float proficiency) =>
        !completed && ScoreBonus(rank, material, proficiency) > 0f;

    public bool Guaranteed(int rank, float material, float proficiency) =>
        attempts >= Limit - 1 && Eligible(rank, material, proficiency);

    public void Record(EquipmentItem item, bool eligible)
    {
        if (completed || item.rank != 7) return;
        if (eligible) attempts++;
        if (item.quality == EquipmentQuality.Holy) completed = true;
    }
}

public sealed class EquipmentCraftQualityPreview
{
    public GameCharacter worker;
    public float blueprintMasteryPoints;
    public float blueprintMasteryTarget;
    public float materialScore;
    public float skillScore;
    public float proficiencyScore;
    public float specializationScore;
    public float upgradeScore;
    public float holyBonus;
    public float totalScore;
    public float[] probabilities = new float[9];
}

/// <summary>
/// 铁匠铺六类工坊的运行时状态：每类功能独立拥有工匠栏和加工队列。
/// 初始每类功能解锁一个人物栏，最多可扩展至四个。
/// </summary>
public sealed class BlacksmithWorkshopSystem
{
    public HolyTrialProgress Trials { get; set; }
    public Action<EquipmentItem, float> CraftCompleted { get; set; }
    public Action<GameCharacter, int> CraftExperience { get; set; }
    public const int FunctionCount = 6;
    public const int MaxWorkers = 4;

    private readonly List<GameCharacter>[] workers = new List<GameCharacter>[FunctionCount];
    private readonly List<BlacksmithJob>[] queues = new List<BlacksmithJob>[FunctionCount];
    private readonly int[] unlockedWorkerSlots = new int[FunctionCount];
    // 每项功能独立保存玩家选择的工具定义。工具不会被消耗，选择只影响该功能后续加入队列的加工。
    private readonly string[] selectedToolIds = new string[FunctionCount];
    private readonly BlueprintProficiencyTracker blueprintProficiency;
    private readonly Queue<string> completionMessages = new();
    private int serial;

    public BlacksmithWorkshopSystem(bool persistBlueprintProgress = true)
    {
        blueprintProficiency = new BlueprintProficiencyTracker(persistBlueprintProgress);
        for (int index = 0; index < FunctionCount; index++)
        {
            workers[index] = new List<GameCharacter>();
            queues[index] = new List<BlacksmithJob>();
            unlockedWorkerSlots[index] = 1;
        }
    }

    public IReadOnlyList<GameCharacter> GetWorkers(BlacksmithFunction function)
    {
        return workers[(int)function];
    }

    public IReadOnlyList<BlacksmithJob> GetQueue(BlacksmithFunction function)
    {
        return queues[(int)function];
    }

    public int GetUnlockedWorkerSlots(BlacksmithFunction function)
    {
        return unlockedWorkerSlots[(int)function];
    }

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
            message = "尚未学习该装备图纸。";
            return false;
        }
        if (materialQualityMask == 0)
        {
            message = "没有启用材料品质。";
            return false;
        }
        if (!TrySelectQualifiedWorker(function, definition, out GameCharacter worker))
        {
            message = "没有满足技能要求的工匠。";
            return false;
        }
        BlueprintUpgrades upgrades = blueprintProficiency.GetUpgrades(definition.id);
        if (!TryCalculatePreviewMaterialScore(definition, upgrades, inventory, materialQualityMask,
            preferHighQuality, out float materialScore))
        {
            message = "无法预演当前材料消耗。";
            return false;
        }

        float masteryPoints = blueprintProficiency.GetMasteryPoints(definition.id);
        float skillScore = EquipmentCraftQualityRules.CalculateSkillScore(worker, definition);
        float proficiencyScore = EquipmentCraftQualityRules.CalculateProficiencyScore(
            masteryPoints, definition);
        float specializationScore = EquipmentSpecializationRules.CalculateScore(worker, definition);
        float holyBonus = Trials == null ? 0f :
            HolyTrialProgress.ScoreBonus(definition.rank, materialScore, proficiencyScore);
        float totalScore = EquipmentCraftQualityRules.CalculateScore(
            materialScore, skillScore, proficiencyScore, specializationScore,
            upgrades.ScoreBonus + holyBonus);
        preview = new EquipmentCraftQualityPreview
        {
            worker = worker,
            blueprintMasteryPoints = masteryPoints,
            blueprintMasteryTarget = EquipmentCraftQualityRules.GetMasteryPointTarget(definition),
            materialScore = materialScore,
            skillScore = skillScore,
            proficiencyScore = proficiencyScore,
            specializationScore = specializationScore,
            upgradeScore = upgrades.ScoreBonus,
            holyBonus = holyBonus,
            totalScore = totalScore,
            probabilities = Trials?.Guaranteed(definition.rank, materialScore, proficiencyScore) == true
                ? new float[] { 0, 0, 0, 0, 0, 0, 0, 0, 100 }
                : EquipmentCraftQualityRules.GetEffectiveProbabilities(
                totalScore, materialScore, proficiencyScore, upgrades.PromoteLowGrades)
        };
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

    public bool UnlockWorkerSlot(BlacksmithFunction function)
    {
        int index = (int)function;
        if (unlockedWorkerSlots[index] >= MaxWorkers) return false;
        unlockedWorkerSlots[index]++;
        return true;
    }

    public bool AssignWorker(BlacksmithFunction function, GameCharacter character, out string message)
    {
        message = string.Empty;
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

        List<GameCharacter> list = workers[(int)function];
        if (list.Contains(character))
        {
            message = $"{character.displayName} 已经在该工坊工作。";
            return false;
        }

        if (list.Count >= unlockedWorkerSlots[(int)function])
        {
            message = "该功能的人物栏已满，请先解锁新的栏位。";
            return false;
        }

        list.Add(character);
        message = $"已指定 {character.displayName} 负责{BlacksmithFunctionRules.Label(function)}。";
        return true;
    }

    /// <summary>返回人物当前负责的第一项工艺；人物可以同时负责多项工艺。</summary>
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
        if (character == null) return result;
        for (int index = 0; index < FunctionCount; index++)
        {
            if (workers[index].Contains(character)) result.Add((BlacksmithFunction)index);
        }
        return result;
    }

    /// <summary>替换某项工艺栏位中的人物。已有队列正在使用旧人物时不允许替换。</summary>
    public bool ReplaceWorker(BlacksmithFunction function, int slotIndex, GameCharacter character,
        out string message)
    {
        message = string.Empty;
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

        List<GameCharacter> list = workers[(int)function];
        if (slotIndex < 0 || slotIndex >= unlockedWorkerSlots[(int)function])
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
            foreach (BlacksmithJob job in queues[(int)function])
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

        foreach (BlacksmithJob job in queues[(int)function])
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

    public int GetHighestToolRank(BlacksmithFunction function, InventorySystem inventory)
    {
        return GetHighestTool(function, inventory)?.rank ?? 0;
    }

    public GameItem GetHighestTool(BlacksmithFunction function, InventorySystem inventory)
    {
        if (inventory == null) return null;
        GameItem highest = null;
        ToolCapability capability = BlacksmithFunctionRules.Capability(function);
        foreach (InventoryItem item in inventory.GetItems())
        {
            if (item?.item == null || item.quantity <= 0 || !item.item.IsTool ||
                !item.item.Supports(capability)) continue;
            if (highest == null || item.item.rank > highest.rank) highest = item.item;
        }

        return highest;
    }

    /// <summary>返回玩家为该功能选择的工具；工具离开背包后会视为未选择。</summary>
    public GameItem GetSelectedTool(BlacksmithFunction function, InventorySystem inventory)
    {
        if (inventory == null) return null;
        string selectedId = selectedToolIds[(int)function];
        if (string.IsNullOrWhiteSpace(selectedId)) return null;

        InventoryItem selected = inventory.FindItem(selectedId);
        if (selected?.item == null || selected.quantity <= 0 ||
            !selected.item.Supports(BlacksmithFunctionRules.Capability(function)))
        {
            return null;
        }

        return selected.item;
    }

    /// <summary>返回背包中可用于该功能的工具，按阶位从低到高排列并按定义去重。</summary>
    public IReadOnlyList<GameItem> GetAvailableTools(BlacksmithFunction function,
        InventorySystem inventory)
    {
        var result = new List<GameItem>();
        if (inventory == null) return result;

        ToolCapability capability = BlacksmithFunctionRules.Capability(function);
        var seen = new HashSet<string>();
        foreach (InventoryItem item in inventory.GetItems())
        {
            if (item?.item == null || item.quantity <= 0 || !item.item.Supports(capability)) continue;
            if (!seen.Add(item.item.definitionId)) continue;
            result.Add(item.item);
        }

        result.Sort((left, right) =>
        {
            int rankCompare = left.rank.CompareTo(right.rank);
            return rankCompare != 0
                ? rankCompare
                : string.Compare(left.displayName, right.displayName, StringComparison.Ordinal);
        });
        return result;
    }

    /// <summary>选择一个背包中的工具作为该功能当前使用的工具。</summary>
    public bool SelectTool(BlacksmithFunction function, string toolId,
        InventorySystem inventory, out string message)
    {
        message = string.Empty;
        if (inventory == null || string.IsNullOrWhiteSpace(toolId))
        {
            message = "没有选择工具。";
            return false;
        }

        InventoryItem item = inventory.FindItem(toolId);
        if (item?.item == null || item.quantity <= 0 ||
            !item.item.Supports(BlacksmithFunctionRules.Capability(function)))
        {
            message = $"背包中没有可用于{BlacksmithFunctionRules.Label(function)}的该工具。";
            return false;
        }

        selectedToolIds[(int)function] = item.item.definitionId;
        message = $"已选择{item.item.displayName}（{item.item.rank}阶）用于{BlacksmithFunctionRules.Label(function)}。";
        return true;
    }

    /// <summary>在该功能的可用工具中循环选择，供界面左右切换按钮使用。</summary>
    public bool CycleSelectedTool(BlacksmithFunction function, InventorySystem inventory,
        int direction, out string message)
    {
        message = string.Empty;
        IReadOnlyList<GameItem> available = GetAvailableTools(function, inventory);
        if (available.Count == 0)
        {
            selectedToolIds[(int)function] = null;
            message = $"背包中没有可用于{BlacksmithFunctionRules.Label(function)}的工具。";
            return false;
        }

        int current = -1;
        string selectedId = selectedToolIds[(int)function];
        for (int index = 0; index < available.Count; index++)
        {
            if (available[index].definitionId == selectedId)
            {
                current = index;
                break;
            }
        }

        int next = current < 0
            ? (direction < 0 ? available.Count - 1 : 0)
            : (current + (direction < 0 ? -1 : 1) + available.Count) % available.Count;
        return SelectTool(function, available[next].definitionId, inventory, out message);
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

    /// <summary>附魔（符文镶嵌）需要在入队时指定要镶嵌的符文，可一次选择多枚。</summary>
    public bool TryEnqueue(BlacksmithFunction function, EquipmentItem equipment,
        InventorySystem inventory, EquipmentProcessingOption processingOption,
        IReadOnlyList<GameItem> runes, out string message)
    {
        return TryEnqueue(function, equipment, inventory, processingOption, runes,
            DecorationRace.Human, out message);
    }

    public bool TryEnqueue(BlacksmithFunction function, EquipmentItem equipment,
        InventorySystem inventory, EquipmentProcessingOption processingOption,
        IReadOnlyList<GameItem> runes, DecorationRace decorationRace,
        out string message)
    {
        message = string.Empty;
        if (equipment == null || inventory == null)
        {
            message = "没有选择可加工的装备。";
            return false;
        }

        if (BlacksmithFunctionRules.SupportsEquipmentProcessing(function))
        {
            if (!BlacksmithFunctionRules.IsValidEquipmentProcessingOption(function, processingOption))
            {
                message = function == BlacksmithFunction.Processing
                    ? "请选择精锻、开槽或宝石加工。"
                    : "请选择刻印或附魔。";
                return false;
            }
            if (processingOption == EquipmentProcessingOption.Enchant)
            {
                // 附魔即符文镶嵌：不消耗强化次数，只消耗符文、等量符文槽与可使用魔力。
                if (!RuneSocketSystem.CanSocketRunes(equipment, runes, out message)) return false;
            }
            else if (equipment.processingPoints <= 0)
            {
                message = "该装备已没有剩余强化次数。";
                return false;
            }
            if (processingOption == EquipmentProcessingOption.Polish &&
                equipment.quality == EquipmentQuality.Holy)
            {
                message = "圣灵品质已经是最高品质，无法继续精锻。";
                return false;
            }
            if (processingOption == EquipmentProcessingOption.Polish &&
                !EquipmentRefinementRules.HasRequiredSupplies(equipment, inventory, out message))
            {
                return false;
            }
        }

        List<GameCharacter> functionWorkers = workers[(int)function];
        if (functionWorkers.Count == 0)
        {
            message = "请先为该功能指定至少一名工匠。";
            return false;
        }

        GameItem selectedTool = GetSelectedTool(function, inventory);
        if (selectedTool == null)
        {
            message = $"请先选择用于{BlacksmithFunctionRules.Label(function)}的工具。";
            return false;
        }

        int toolRank = selectedTool.rank;
        if (toolRank < equipment.rank)
        {
            message = $"已选择的工具只有{toolRank}阶，装备需要至少{equipment.rank}阶{BlacksmithFunctionRules.Label(function)}工具。";
            return false;
        }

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

        if (inventoryItem == null)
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
            int requiredValue = equipment.rank * 100;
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

        var queuedRunes = new List<GameItem>();
        if (processingOption == EquipmentProcessingOption.Enchant && runes != null)
        {
            foreach (GameItem rune in runes)
            {
                if (rune?.runeAttributes == null) continue;
                InventoryItem runeItem = null;
                foreach (InventoryItem item in inventory.GetItems())
                {
                    if (item?.item == rune && item.quantity > 0)
                    {
                        runeItem = item;
                        break;
                    }
                }
                if (runeItem == null || !inventory.TryRemoveItemQuantity(runeItem, 1))
                {
                    // 已扣除的符文要连同装备前的状态一起还原。
                    RefundMaterials(consumedMaterials, inventory);
                    message = "所选符文已经不在背包中。";
                    return false;
                }
                queuedRunes.Add(rune.Copy());
                // 记录一份独立副本用于取消时返还，原背包项此时数量已归零。
                GameItem refundRune = rune.Copy();
                refundRune.instanceId = Guid.NewGuid().ToString("N");
                consumedMaterials.Add(new InventoryItem($"item_{refundRune.instanceId}",
                    rune.displayName, 1, runeItem.color, refundRune));
            }
            if (queuedRunes.Count == 0)
            {
                RefundMaterials(consumedMaterials, inventory);
                message = "请至少选择1枚符文。";
                return false;
            }
        }

        if (!inventory.TryRemoveItemQuantity(inventoryItem, 1))
        {
            RefundMaterials(consumedMaterials, inventory);
            message = "该装备已经不在背包中。";
            return false;
        }

        int workerIndex = queues[(int)function].Count % functionWorkers.Count;
        bool equipmentProcessing = BlacksmithFunctionRules.IsValidEquipmentProcessingOption(
            function, processingOption);
        float duration = equipmentProcessing
            ? CalculateProcessingDuration(equipment, toolRank, processingOption)
            : CalculateLegacyEquipmentOperationDuration(equipment, toolRank);
        queues[(int)function].Add(new BlacksmithJob
        {
            id = $"blacksmith_job_{serial++:D5}",
            function = function,
            equipment = queuedEquipment,
            worker = functionWorkers[workerIndex],
            toolRank = toolRank,
            processingOption = processingOption,
            decorationRace = decorationRace,
            runes = queuedRunes,
            durationSeconds = duration,
            consumedMaterials = consumedMaterials
        });
        message = equipmentProcessing
            ? $"已将 {equipment.displayName} 加入{EquipmentProcessingRules.Label(processingOption)}队列。"
            : $"已将 {equipment.displayName} 加入{BlacksmithFunctionRules.Label(function)}队列。";
        return true;
    }

    /// <summary>装饰工艺：为目标装备随机附加所选种族的装饰风格。</summary>
    public bool TryEnqueueDecoration(EquipmentItem equipment, InventorySystem inventory,
        DecorationRace race, out string message)
    {
        return TryEnqueue(BlacksmithFunction.Decoration, equipment, inventory,
            EquipmentProcessingOption.None, (IReadOnlyList<GameItem>)null, race,
            out message);
    }

    /// <summary>将装备图纸加入制造队列。材料在入队时扣除，完成后产出装备。</summary>
    public bool TryEnqueueBlueprint(BlacksmithFunction function, EquipmentDefinition definition,
        InventorySystem inventory, out string message)
    {
        return TryEnqueueBlueprint(function, definition, inventory, ItemQualityRules.AllMask,
            false, out message);
    }

    public bool TryEnqueueBlueprint(BlacksmithFunction function, EquipmentDefinition definition,
        InventorySystem inventory, int materialQualityMask, bool preferHighQuality,
        out string message)
    {
        message = string.Empty;
        if (!CanEnqueueBlueprint(function, definition, inventory, materialQualityMask,
            out _, out message, out GameCharacter worker)) return false;

        BlueprintUpgrades upgrades = blueprintProficiency.GetUpgrades(definition.id);
        var consumedMaterials = new List<InventoryItem>();
        foreach (EquipmentMaterialRequirement material in definition.materialRequirements)
        {
            if (material == null) continue;
            if (!inventory.TryConsumeItem(material.id, upgrades.RequiredAmount(material.amount), materialQualityMask,
                preferHighQuality, out List<InventoryItem> consumed))
            {
                RefundMaterials(consumedMaterials, inventory);
                message = $"无法消耗原材料：{material.displayName}。";
                return false;
            }
            consumedMaterials.AddRange(consumed);
        }

        GameItem selectedTool = GetSelectedTool(function, inventory);
        float duration = CalculateBlueprintDuration(definition, selectedTool.rank);
        float masteryPoints = blueprintProficiency.GetMasteryPoints(definition.id);
        float materialScore = EquipmentCraftQualityRules.CalculateMaterialScore(consumedMaterials);
        float skillScore = EquipmentCraftQualityRules.CalculateSkillScore(worker, definition);
        float proficiencyScore = EquipmentCraftQualityRules.CalculateProficiencyScore(
            masteryPoints, definition);
        float specializationScore = EquipmentSpecializationRules.CalculateScore(worker, definition);
        float holyBonus = Trials == null ? 0f :
            HolyTrialProgress.ScoreBonus(definition.rank, materialScore, proficiencyScore);
        float qualityScore = EquipmentCraftQualityRules.CalculateScore(
            materialScore, skillScore, proficiencyScore, specializationScore,
            upgrades.ScoreBonus + holyBonus);
        queues[(int)function].Add(new BlacksmithJob
        {
            id = $"blacksmith_job_{serial++:D5}",
            function = function,
            blueprintId = definition.id,
            holyTrial = Trials?.Eligible(definition.rank, materialScore, proficiencyScore) == true,
            upgrades = upgrades,
            worker = worker,
            toolRank = selectedTool.rank,
            durationSeconds = duration,
            consumedMaterials = consumedMaterials,
            blueprintProficiencyScoreAtStart = proficiencyScore,
            materialQualityScore = materialScore,
            skillQualityScore = skillScore,
            proficiencyQualityScore = proficiencyScore,
            specializationQualityScore = specializationScore,
            qualityScore = qualityScore
        });
        message = $"已将 {definition.displayName} 加入{BlacksmithFunctionRules.Label(function)}队列，" +
            $"品质评分 {EquipmentCraftQualityRules.FormatScore(qualityScore)}。";
        return true;
    }

    /// <summary>将宝石图纸加入宝石加工队列。每张图纸会消耗指定数量的对应原石。</summary>
    public bool TryEnqueueGemBlueprint(GemDefinition definition, InventorySystem inventory,
        out string message)
    {
        message = string.Empty;
        if (!CanEnqueueGemBlueprint(definition, inventory, out _, out message,
            out GameCharacter worker)) return false;

        var consumedMaterials = new List<InventoryItem>();
        foreach (GemMaterialRequirement requirement in definition.materialRequirements)
        {
            if (requirement == null) continue;
            if (!inventory.TryConsumeItem(requirement.rawGemDefinitionId, requirement.amount,
                out List<InventoryItem> consumed))
            {
                RefundMaterials(consumedMaterials, inventory);
                message = $"无法消耗原石：{requirement.displayName}。";
                return false;
            }
            consumedMaterials.AddRange(consumed);
        }

        GameItem selectedTool = GetSelectedTool(BlacksmithFunction.Processing, inventory);
        float duration = CalculateGemBlueprintDuration(definition, selectedTool.rank);
        queues[(int)BlacksmithFunction.Processing].Add(new BlacksmithJob
        {
            id = $"blacksmith_job_{serial++:D5}",
            function = BlacksmithFunction.Processing,
            gemBlueprintId = definition.id,
            worker = worker,
            toolRank = selectedTool.rank,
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

    private bool CanEnqueueGemBlueprint(GemDefinition definition, InventorySystem inventory,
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
            message = "尚未学习该宝石图纸。";
            return false;
        }
        if (craftableCount <= 0)
        {
            message = "原石数量不足。";
            return false;
        }
        if (!inventory.HasFreeSlot)
        {
            message = "背包没有空余格子。";
            return false;
        }

        GameItem selectedTool = GetSelectedTool(BlacksmithFunction.Processing, inventory);
        if (selectedTool == null)
        {
            message = "请先选择宝石加工工具。";
            return false;
        }
        if (selectedTool.rank < definition.rank)
        {
            message = $"工具阶位不足，需要{definition.rank}阶。";
            return false;
        }

        List<GameCharacter> functionWorkers = workers[(int)BlacksmithFunction.Processing];
        if (functionWorkers.Count == 0)
        {
            message = "请先为宝石加工指定至少一名人物。";
            return false;
        }
        int start = queues[(int)BlacksmithFunction.Processing].Count % functionWorkers.Count;
        for (int offset = 0; offset < functionWorkers.Count; offset++)
        {
            GameCharacter candidate = functionWorkers[(start + offset) % functionWorkers.Count];
            if (candidate == null || !candidate.IsAlive) continue;
            bool qualified = true;
            foreach (GemSkillRequirement requirement in definition.skillRequirements)
            {
                if (requirement == null || candidate.GetSkillLevel(
                    requirement.id, SkillType.Production) < requirement.level)
                {
                    qualified = false;
                    break;
                }
            }
            if (!qualified) continue;
            worker = candidate;
            break;
        }
        if (worker == null)
        {
            message = "已指定人物的宝石技能不满足要求。";
            return false;
        }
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
            if (requirement == null || string.IsNullOrWhiteSpace(requirement.rawGemDefinitionId))
                continue;
            result = Mathf.Min(result, inventory.GetConsumableQuantity(
                requirement.rawGemDefinitionId) / Mathf.Max(1, requirement.amount));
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
        craftableCount = GetMaterialCraftableCount(definition, inventory, materialQualityMask,
            blueprintProficiency.GetUpgrades(definition?.id));
        worker = null;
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
            message = "尚未学习该装备图纸。";
            return false;
        }
        if (materialQualityMask == 0)
        {
            message = "请至少选择一种材料品质。";
            return false;
        }
        if (craftableCount <= 0)
        {
            message = "原材料不足。";
            return false;
        }

        List<GameCharacter> functionWorkers = workers[(int)function];
        if (functionWorkers.Count == 0)
        {
            message = "请先为该工艺指定至少一名人物。";
            return false;
        }

        GameItem selectedTool = GetSelectedTool(function, inventory);
        if (selectedTool == null)
        {
            message = $"请先选择用于{BlacksmithFunctionRules.Label(function)}的工具。";
            return false;
        }
        if (selectedTool.rank < definition.rank)
        {
            message = $"工具阶位不足，需要{definition.rank}阶。";
            return false;
        }

        if (TrySelectQualifiedWorker(function, definition, out worker))
        {
            message = string.Empty;
            return true;
        }

        message = "已指定人物的制造技能不满足要求。";
        return false;
    }

    public static int GetMaterialCraftableCount(EquipmentDefinition definition,
        InventorySystem inventory)
    {
        return GetMaterialCraftableCount(definition, inventory, ItemQualityRules.AllMask);
    }

    public static int GetMaterialCraftableCount(EquipmentDefinition definition,
        InventorySystem inventory, int materialQualityMask, BlueprintUpgrades upgrades = default)
    {
        if (definition == null || inventory == null) return 0;
        var totals = new Dictionary<string, int>();
        foreach (EquipmentMaterialRequirement material in definition.materialRequirements)
        {
            if (material == null || string.IsNullOrWhiteSpace(material.id)) continue;
            int amount = upgrades.RequiredAmount(material.amount);
            totals[material.id] = totals.TryGetValue(material.id, out int current)
                ? current + amount : amount;
        }
        if (totals.Count == 0) return int.MaxValue;
        int result = int.MaxValue;
        foreach (KeyValuePair<string, int> material in totals)
        {
            result = Mathf.Min(result,
                inventory.GetConsumableQuantity(material.Key, materialQualityMask) /
                Mathf.Max(1, material.Value));
        }
        return result;
    }

    public float GetBlueprintDurationSeconds(BlacksmithFunction function,
        EquipmentDefinition definition, InventorySystem inventory)
    {
        if (definition == null) return 0f;
        GameItem selectedTool = GetSelectedTool(function, inventory);
        int toolRank = selectedTool?.rank ?? definition.rank;
        return CalculateBlueprintDuration(definition, toolRank);
    }

    public float GetGemBlueprintDurationSeconds(GemDefinition definition,
        InventorySystem inventory)
    {
        if (definition == null) return 0f;
        GameItem selectedTool = GetSelectedTool(BlacksmithFunction.Processing, inventory);
        int toolRank = selectedTool?.rank ?? definition.rank;
        return CalculateGemBlueprintDuration(definition, toolRank);
    }

    public float GetProcessingDurationSeconds(EquipmentItem equipment, InventorySystem inventory,
        EquipmentProcessingOption processingOption = EquipmentProcessingOption.Polish)
    {
        if (equipment == null) return 0f;
        BlacksmithFunction function = BlacksmithFunction.Processing;
        foreach (BlacksmithFunction candidate in new[]
        {
            BlacksmithFunction.Processing, BlacksmithFunction.Enchanting
        })
        {
            if (BlacksmithFunctionRules.IsValidEquipmentProcessingOption(candidate, processingOption))
            {
                function = candidate;
                break;
            }
        }
        GameItem selectedTool = GetSelectedTool(function, inventory);
        int toolRank = selectedTool?.rank ?? equipment.rank;
        return CalculateProcessingDuration(equipment, toolRank, processingOption);
    }

    private float CalculateBlueprintDuration(EquipmentDefinition definition, int toolRank)
    {
        if (definition == null) return 0f;
        float factor = 1f - Mathf.Clamp(toolRank - definition.rank, 0, 6) * 0.05f;
        return definition.craftTimeSeconds * factor * blueprintProficiency.GetUpgrades(definition.id).DurationFactor;
    }

    private static float CalculateGemBlueprintDuration(GemDefinition definition, int toolRank)
    {
        if (definition == null) return 0f;
        return CalculateManufacturingDuration(definition.craftTimeSeconds,
            Mathf.Clamp(definition.rank, 1, EquipmentQualityRules.MaxRank), toolRank);
    }

    private static float CalculateEquipmentManufacturingDuration(EquipmentItem equipment,
        int toolRank)
    {
        if (equipment == null) return 0f;
        return CalculateManufacturingDuration(equipment.craftTimeSeconds,
            equipment.rank, toolRank);
    }

    private static float CalculateProcessingDuration(EquipmentItem equipment, int toolRank,
        EquipmentProcessingOption processingOption)
    {
        if (processingOption == EquipmentProcessingOption.Socket)
        {
            return EquipmentProcessingRules.SocketingDurationSeconds;
        }
        return CalculateEquipmentManufacturingDuration(equipment, toolRank) / 3f;
    }

    private static float CalculateLegacyEquipmentOperationDuration(EquipmentItem equipment,
        int toolRank)
    {
        if (equipment == null) return 0f;
        float baseDuration = Mathf.Max(6f, equipment.value / 20f);
        float toolSpeed = Mathf.Lerp(1.15f, 0.62f,
            Mathf.InverseLerp(1f, EquipmentQualityRules.MaxRank, toolRank));
        return Mathf.Clamp(baseDuration * (1f + equipment.rank * 0.08f) * toolSpeed,
            4f, 600f);
    }

    private static float CalculateManufacturingDuration(float craftTimeSeconds, int rank,
        int toolRank)
    {
        float baseDuration = Mathf.Max(6f, craftTimeSeconds);
        float toolSpeed = Mathf.Lerp(1.15f, 0.62f,
            Mathf.InverseLerp(1f, EquipmentQualityRules.MaxRank, toolRank));
        return Mathf.Clamp(baseDuration * (1f + rank * 0.08f) * toolSpeed,
            4f, 600f);
    }

    private static bool WorkerMeetsRequirements(GameCharacter worker,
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
        List<GameCharacter> functionWorkers = workers[(int)function];
        if (functionWorkers.Count == 0) return false;

        int start = queues[(int)function].Count % functionWorkers.Count;
        for (int offset = 0; offset < functionWorkers.Count; offset++)
        {
            GameCharacter candidate = functionWorkers[(start + offset) % functionWorkers.Count];
            if (!WorkerMeetsRequirements(candidate, definition)) continue;
            worker = candidate;
            return true;
        }
        return false;
    }

    private static bool TryCalculatePreviewMaterialScore(EquipmentDefinition definition,
        BlueprintUpgrades upgrades, InventorySystem inventory, int materialQualityMask, bool preferHighQuality,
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
            int remaining = upgrades.RequiredAmount(material.amount);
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
                weightedScore += weight * (int)quality;
                totalWeight += weight;
                remaining -= consumed;
            }
            if (remaining > 0) return false;
        }

        materialScore = totalWeight <= 0f ? 0f : weightedScore / totalWeight;
        return true;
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
        List<BlacksmithJob> queue = queues[(int)function];
        int index = queue.FindIndex(job => job != null && job.id == jobId);
        if (index < 0)
        {
            message = "队列中找不到该任务。";
            return false;
        }

        BlacksmithJob job = queue[index];
        if (job.IsBlueprintJob)
        {
            RefundMaterials(job.consumedMaterials, inventory);
            message = $"已取消 {job.DisplayName}，全部材料已返还。";
        }
        else if (job.equipment != null)
        {
            bool refundedMaterials = job.consumedMaterials != null &&
                job.consumedMaterials.Count > 0;
            RefundMaterials(job.consumedMaterials, inventory);
            InventoryItem returnedItem = job.equipment.ToInventoryItem();
            inventory.EnsureCapacityFor(returnedItem);
            inventory.AddItem(returnedItem);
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
            inventory.EnsureCapacityFor(material);
            inventory.AddItem(material);
        }
        materials.Clear();
    }

    public void Tick(float deltaSeconds, InventorySystem inventory)
    {
        if (deltaSeconds <= 0f || inventory == null) return;
        for (int functionIndex = 0; functionIndex < FunctionCount; functionIndex++)
        {
            List<GameCharacter> functionWorkers = workers[functionIndex];
            if (functionWorkers.Count == 0) continue;

            List<BlacksmithJob> queue = queues[functionIndex];
            int activeJobs = 0;
            var completed = new List<int>();
            for (int jobIndex = 0; jobIndex < queue.Count && activeJobs < functionWorkers.Count; jobIndex++)
            {
                BlacksmithJob job = queue[jobIndex];
                if (job == null || (!job.IsBlueprintJob && job.equipment == null) ||
                    (job.IsGemBlueprintJob && GemRegistry.Find(job.gemBlueprintId) == null) ||
                    (!job.IsGemBlueprintJob && job.IsBlueprintJob &&
                     EquipmentRegistry.Find(job.blueprintId) == null))
                {
                    completed.Add(jobIndex);
                    continue;
                }

                if (job.Progress >= 1f) continue;
                if (job.worker == null || !job.worker.IsAlive) continue;

                activeJobs++;
                job.elapsedSeconds += deltaSeconds;
                if (job.Progress < 1f) continue;

                if (job.IsGemBlueprintJob)
                {
                    GemDefinition definition = GemRegistry.Find(job.gemBlueprintId);
                    if (definition != null)
                    {
                        GemCraftingSystem.TryCreate(definition, job.consumedMaterials,
                            job.worker, out job.gem, out string gemMessage);
                        if (job.gem == null) completionMessages.Enqueue(gemMessage);
                    }
                }
                else if (job.IsBlueprintJob && job.equipment == null)
                {
                    job.equipment = EquipmentCraftingSystem.CreateOutput(
                        EquipmentRegistry.Find(job.blueprintId), job.upgrades, job.qualityScore,
                        job.materialQualityScore, job.blueprintProficiencyScoreAtStart, out job.doubleOutput,
                        job.holyTrial && Trials?.Guaranteed(7, job.materialQualityScore, job.blueprintProficiencyScoreAtStart) == true);
                }
                if (!job.IsGemBlueprintJob && job.equipment == null)
                {
                    completed.Add(jobIndex);
                    continue;
                }
                if (job.IsGemBlueprintJob && job.gem == null)
                {
                    completed.Add(jobIndex);
                    continue;
                }
                // 蓝图任务只负责制造装备。加工状态仅适用于从背包提交的现有装备，
                // 否则科学/魔法制造会错误地附带旧的镶嵌或附魔效果。
                if (!job.IsBlueprintJob && !job.processingApplied)
                {
                    job.processingResultLabel = ApplyProcessing(job);
                    job.processingApplied = true;
                }
                bool stored;
                if (job.IsBlueprintJob && !job.IsGemBlueprintJob)
                {
                    stored = EquipmentCraftingSystem.StoreOutput(inventory, job.equipment, job.doubleOutput);
                }
                else
                {
                    InventoryItem output = job.IsGemBlueprintJob
                        ? job.gem.ToInventoryItem() : job.equipment.ToInventoryItem();
                    inventory.EnsureCapacityFor(output);
                    stored = inventory.AddItemToEnd(output) || inventory.AddItem(output);
                }
                if (!stored)
                {
                    job.elapsedSeconds = Mathf.Max(0f, job.durationSeconds - 0.01f);
                    continue;
                }
                if (job.IsGemBlueprintJob)
                {
                    float masteryGained = blueprintProficiency.RegisterCraft(
                        job.gemBlueprintId, job.gem.quality);
                    completionMessages.Enqueue(
                        $"{job.DisplayName} 加工完成：{job.gem.QualityLabel}品质，" +
                        $"质量 {job.gem.gemAttributes?.quality ?? 0} / 光泽 {job.gem.gemAttributes?.luster ?? 0} / " +
                        $"花纹 {job.gem.gemAttributes?.pattern ?? 0}（图纸熟练度 +{masteryGained:0.##}）。");
                }
                else if (job.IsBlueprintJob)
                {
                    float masteryGained = blueprintProficiency.RegisterCraft(
                        job.blueprintId, job.equipment.quality);
                    Trials?.Record(job.equipment, job.holyTrial);
                    CraftCompleted?.Invoke(job.equipment, job.durationSeconds);
                    CraftExperience?.Invoke(job.worker, job.equipment.rank * 10);
                    completionMessages.Enqueue(
                        $"{job.DisplayName}{(job.doubleOutput ? " ×2" : "")} 制造完成：{job.equipment.QualityLabel}品质" +
                        $"（评分 {job.QualityScoreLabel}），图纸熟练度 +{masteryGained:0.##}。");
                }
                else if (job.processingOption == EquipmentProcessingOption.Enchant)
                {
                    completionMessages.Enqueue(
                        $"{job.DisplayName} 附魔完成：{job.processingResultLabel}。");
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
                        $"{job.DisplayName} 装饰完成：{job.processingResultLabel}。");
                }
                completed.Add(jobIndex);
            }

            for (int index = completed.Count - 1; index >= 0; index--)
            {
                queue.RemoveAt(completed[index]);
            }
        }
    }

    private static string ApplyProcessing(BlacksmithJob job)
    {
        EquipmentItem equipment = job.equipment;
        int rank = Mathf.Clamp(job.toolRank, 1, EquipmentQualityRules.MaxRank);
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
                equipment.processingPoints = Mathf.Max(0, equipment.processingPoints - 1);
                switch (job.processingOption)
                {
                    case EquipmentProcessingOption.Polish:                        if (UnityEngine.Random.value < EquipmentProcessingRules.Chance)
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
                        if (equipment.socketCount >= EquipmentProcessingRules.MaxSocketCount)
                        {
                            result = $"装备已经达到最大凹槽数（{EquipmentProcessingRules.MaxSocketCount}）";
                        }
                        else if (UnityEngine.Random.value < EquipmentProcessingRules.Chance)
                        {
                            equipment.socketCount = Mathf.Min(
                                EquipmentProcessingRules.MaxSocketCount,
                                equipment.socketCount + 1);
                            result = "成功获得1个镶嵌槽";
                        }
                        else
                        {
                            result = "没有获得镶嵌槽";
                        }
                        break;
                    case EquipmentProcessingOption.Engrave:
                        // 刻印由附魔工艺执行，见 BlacksmithFunction.Enchanting 分支。
                        break;
                }
                break;
            case BlacksmithFunction.Socketing:
                equipment.socketedCount = Mathf.Min(equipment.socketCount, equipment.socketedCount + 1);
                break;
            case BlacksmithFunction.Enchanting:
                if (job.processingOption == EquipmentProcessingOption.Enchant)
                {
                    // 附魔：把选中的符文逐枚镶嵌，每枚占用1个符文槽与等量可使用魔力。
                    if (RuneSocketSystem.TrySocketRunesDirect(equipment, job.runes, out string reason))
                    {
                        int magicCost = 0;
                        foreach (GameItem rune in job.runes)
                        {
                            magicCost += Mathf.Max(1, rune?.runeAttributes?.magic ?? 1);
                        }
                        result = $"镶嵌{job.runes.Count}枚符文（{job.RuneLabel.Replace("镶嵌", string.Empty)}），" +
                            $"魔力消耗{magicCost}（{equipment.magicValue}/{equipment.magicCapacity}），" +
                            $"符文槽{equipment.runeSlotUsed}/{equipment.runeSlotCount}，" +
                            $"共鸣{equipment.ActiveResonances.Count}层";
                    }
                    else
                    {
                        result = $"符文镶嵌失败：{reason}";
                    }
                }
                else if (job.processingOption == EquipmentProcessingOption.Engrave)
                {
                    // 刻印：消耗1点强化次数，随机提升可使用魔力上限与未使用符文槽数量。
                    equipment.processingPoints = Mathf.Max(0, equipment.processingPoints - 1);
                    int gainedMagic = UnityEngine.Random.Range(
                        EquipmentProcessingRules.EngraveMinMagic,
                        EquipmentProcessingRules.EngraveMaxMagic + 1);
                    int gainedRuneSlots = UnityEngine.Random.Range(
                        EquipmentProcessingRules.EngraveMinRuneSlots,
                        EquipmentProcessingRules.EngraveMaxRuneSlots + 1);
                    equipment.magicCapacity = Mathf.Min(
                        EquipmentProcessingRules.MaxMagicValue,
                        equipment.magicCapacity + gainedMagic);
                    equipment.runeSlotCount = Mathf.Min(
                        EquipmentProcessingRules.MaxRuneSlotCount,
                        equipment.runeSlotCount + gainedRuneSlots);
                    result = $"可使用魔力+{gainedMagic}、符文槽+{gainedRuneSlots}" +
                        $"（魔力{equipment.magicValue}/{equipment.magicCapacity}，" +
                        $"符文槽{equipment.runeSlotUsed}/{equipment.runeSlotCount}）";
                }
                else
                {
                    equipment.enchantmentLevel = Mathf.Max(equipment.enchantmentLevel, rank);
                }
                break;
            case BlacksmithFunction.Decoration:
            {
                DecorationStyle style = DecorationRegistry.Roll(job.decorationRace, equipment.rank);
                equipment.SetDecorationStyle(style);
                result = style == null
                    ? "未找到可用的装饰风格"
                    : $"{DecorationRegistry.RaceLabel(job.decorationRace)}·{style.displayName}（{style.rank}阶）";
                break;
            }
        }

        if (!BlacksmithFunctionRules.SupportsEquipmentProcessing(job.function) &&
            job.function != BlacksmithFunction.Decoration)
        {
            equipment.value = Mathf.Max(equipment.value,
                Mathf.RoundToInt(equipment.value * (1f + rank * 0.03f)));
        }

        return result;
    }
}
