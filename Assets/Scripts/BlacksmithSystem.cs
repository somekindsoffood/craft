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
        "锻造", "制作", "加工", "镶嵌", "附魔", "装饰"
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
    /// 图纸制造按工艺分流：锻造处理武器与护甲，制作处理饰品等精细装备；
    /// 其余四项工艺针对已经拥有的装备进行加工。
    /// </summary>
    public static bool CanCraftBlueprint(BlacksmithFunction function, EquipmentDefinition definition)
    {
        if (definition == null) return false;
        return function switch
        {
            BlacksmithFunction.Forging => definition.type == EquipmentType.Weapon ||
                definition.type == EquipmentType.Armor,
            BlacksmithFunction.Crafting => definition.type == EquipmentType.Accessory,
            _ => false
        };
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
    public GameCharacter worker;
    public int toolRank;
    public float elapsedSeconds;
    public float durationSeconds;

    public bool IsBlueprintJob => !string.IsNullOrWhiteSpace(blueprintId);

    public string DisplayName
    {
        get
        {
            if (equipment != null) return equipment.displayName;
            return EquipmentRegistry.Find(blueprintId)?.displayName ?? "未知装备";
        }
    }

    public float Progress => durationSeconds <= 0f
        ? 1f
        : Mathf.Clamp01(elapsedSeconds / durationSeconds);

    public string ProgressLabel => $"{Progress * 100f:0}%";
}

/// <summary>
/// 铁匠铺六类工坊的运行时状态：每类功能独立拥有工匠栏和加工队列。
/// 初始每类功能解锁一个人物栏，最多可扩展至四个。
/// </summary>
public sealed class BlacksmithWorkshopSystem
{
    public const int FunctionCount = 6;
    public const int MaxWorkers = 4;

    private readonly List<GameCharacter>[] workers = new List<GameCharacter>[FunctionCount];
    private readonly List<BlacksmithJob>[] queues = new List<BlacksmithJob>[FunctionCount];
    private readonly int[] unlockedWorkerSlots = new int[FunctionCount];
    // 每项功能独立保存玩家选择的工具定义。工具不会被消耗，选择只影响该功能后续加入队列的加工。
    private readonly string[] selectedToolIds = new string[FunctionCount];
    private int serial;

    public BlacksmithWorkshopSystem()
    {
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

        if (TryGetAssignedFunction(character, out BlacksmithFunction assignedFunction))
        {
            message = $"{character.displayName} 已在{BlacksmithFunctionRules.Label(assignedFunction)}工作，不能同时进行其他工艺。";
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

    /// <summary>返回人物当前负责的工艺；每个人物同时只能负责一项工艺。</summary>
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
        if (TryGetAssignedFunction(character, out BlacksmithFunction assignedFunction))
        {
            int assignedIndex = workers[(int)assignedFunction].IndexOf(character);
            if (assignedFunction != function || assignedIndex != slotIndex)
            {
                message = $"{character.displayName} 已在{BlacksmithFunctionRules.Label(assignedFunction)}工作，不能同时进行其他工艺。";
                return false;
            }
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
        message = string.Empty;
        if (equipment == null || inventory == null)
        {
            message = "没有选择可加工的装备。";
            return false;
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

        if (inventoryItem == null || !inventory.TryRemoveItemQuantity(inventoryItem, 1))
        {
            message = "该装备已经不在背包中。";
            return false;
        }

        int workerIndex = queues[(int)function].Count % functionWorkers.Count;
        float baseDuration = Mathf.Max(6f, equipment.value / 20f);
        float toolSpeed = Mathf.Lerp(1.15f, 0.62f,
            Mathf.InverseLerp(1f, EquipmentQualityRules.MaxRank, toolRank));
        float duration = Mathf.Clamp(baseDuration * (1f + equipment.rank * 0.08f) * toolSpeed,
            4f, 600f);
        queues[(int)function].Add(new BlacksmithJob
        {
            id = $"blacksmith_job_{serial++:D5}",
            function = function,
            equipment = queuedEquipment,
            worker = functionWorkers[workerIndex],
            toolRank = toolRank,
            durationSeconds = duration
        });
        message = $"已将 {equipment.displayName} 加入{BlacksmithFunctionRules.Label(function)}队列。";
        return true;
    }

    /// <summary>将装备图纸加入制造队列。材料在入队时扣除，完成后产出装备。</summary>
    public bool TryEnqueueBlueprint(BlacksmithFunction function, EquipmentDefinition definition,
        InventorySystem inventory, out string message)
    {
        message = string.Empty;
        if (definition == null || inventory == null)
        {
            message = "没有选择可制造的图纸。";
            return false;
        }
        if (!BlacksmithFunctionRules.CanCraftBlueprint(function, definition))
        {
            message = $"该图纸不能在{BlacksmithFunctionRules.Label(function)}中制造。";
            return false;
        }

        // 材料不足是图纸自身最直接的失败原因，优先反馈给玩家。
        foreach (EquipmentMaterialRequirement material in definition.materialRequirements)
        {
            if (material == null) continue;
            int available = inventory.GetConsumableQuantity(material.id);
            if (available < material.amount)
            {
                message = $"原材料不足：{material.displayName}（当前 {available}，需要 {material.amount}）。";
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
        if (selectedTool.rank < definition.rank)
        {
            message = $"已选择的工具只有{selectedTool.rank}阶，图纸需要至少{definition.rank}阶工具。";
            return false;
        }

        GameCharacter worker = functionWorkers[queues[(int)function].Count % functionWorkers.Count];
        foreach (EquipmentCraftRequirement requirement in definition.craftRequirements)
        {
            if (requirement == null || requirement.isTool) continue;
            int skillLevel = worker?.GetSkillLevel(requirement.id, SkillType.Production) ?? 0;
            if (skillLevel < requirement.level)
            {
                message = $"人物缺少技能：{requirement.displayName} Lv.{requirement.level}。";
                return false;
            }
        }
        inventory.EnsureFreeSlots(1);
        foreach (EquipmentMaterialRequirement material in definition.materialRequirements)
        {
            if (material != null) inventory.TryConsumeItem(material.id, material.amount);
        }

        float baseDuration = Mathf.Max(6f, definition.craftTimeSeconds);
        float toolSpeed = Mathf.Lerp(1.15f, 0.62f,
            Mathf.InverseLerp(1f, EquipmentQualityRules.MaxRank, selectedTool.rank));
        float duration = Mathf.Clamp(baseDuration * (1f + definition.rank * 0.08f) * toolSpeed,
            4f, 600f);
        queues[(int)function].Add(new BlacksmithJob
        {
            id = $"blacksmith_job_{serial++:D5}",
            function = function,
            blueprintId = definition.id,
            worker = worker,
            toolRank = selectedTool.rank,
            durationSeconds = duration
        });
        message = $"已将 {definition.displayName} 加入{BlacksmithFunctionRules.Label(function)}队列。";
        return true;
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
                    (job.IsBlueprintJob && EquipmentRegistry.Find(job.blueprintId) == null))
                {
                    completed.Add(jobIndex);
                    continue;
                }

                if (job.Progress >= 1f) continue;
                if (job.worker == null || !job.worker.IsAlive) continue;

                activeJobs++;
                job.elapsedSeconds += deltaSeconds;
                if (job.Progress < 1f) continue;

                if (job.IsBlueprintJob)
                {
                    EquipmentDefinition definition = EquipmentRegistry.Find(job.blueprintId);
                    job.equipment = definition?.CreateInstance();
                }
                if (job.equipment == null)
                {
                    completed.Add(jobIndex);
                    continue;
                }
                ApplyProcessing(job);
                inventory.EnsureFreeSlots(1);
                inventory.AddItemToEnd(job.equipment.ToInventoryItem());
                completed.Add(jobIndex);
            }

            for (int index = completed.Count - 1; index >= 0; index--)
            {
                queue.RemoveAt(completed[index]);
            }
        }
    }

    private static void ApplyProcessing(BlacksmithJob job)
    {
        EquipmentItem equipment = job.equipment;
        int rank = Mathf.Clamp(job.toolRank, 1, EquipmentQualityRules.MaxRank);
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
                break;
            case BlacksmithFunction.Socketing:
                equipment.socketedCount = Mathf.Min(equipment.socketCount, equipment.socketedCount + 1);
                break;
            case BlacksmithFunction.Enchanting:
                equipment.enchantmentLevel = Mathf.Max(equipment.enchantmentLevel, rank);
                break;
            case BlacksmithFunction.Decoration:
                equipment.decorationLevel = Mathf.Max(equipment.decorationLevel, rank);
                break;
        }

        equipment.value = Mathf.Max(equipment.value,
            Mathf.RoundToInt(equipment.value * (1f + rank * 0.03f)));
    }
}
