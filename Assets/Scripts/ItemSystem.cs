using System;
using System.Collections.Generic;
using UnityEngine;

[Flags]
public enum ToolCapability
{
    None = 0,
    Building = 1 << 0,
    ItemCrafting = 1 << 1,
    EquipmentCrafting = 1 << 2,
    BlacksmithForging = 1 << 3,
    BlacksmithCrafting = 1 << 4,
    BlacksmithProcessing = 1 << 5,
    BlacksmithSocketing = 1 << 6,
    BlacksmithEnchanting = 1 << 7,
    BlacksmithDecoration = 1 << 8
}

public enum ItemQuality
{
    None = -2, // 原石和特殊道具不参加通用品质判定。
    Normal = 0,
    Fine = 1,
    Perfect = 3 // 保留旧存档编号，品质评分由 Score 计算。
}

public static class ItemQualityRules
{
    private static readonly ItemQuality[] qualities = { ItemQuality.Normal, ItemQuality.Fine, ItemQuality.Perfect };
    public static IReadOnlyList<ItemQuality> Qualities => qualities;

    // 存档中的材质编号和筛选位不重新编号。旧档 -1 并入普通，2 并入优质。
    public static ItemQuality Normalize(ItemQuality quality) => (int)quality switch
    {
        -1 => ItemQuality.Normal,
        2 => ItemQuality.Fine,
        _ => quality
    };

    public static int Score(ItemQuality quality) => Normalize(quality) switch
    {
        ItemQuality.Fine => 1,
        ItemQuality.Perfect => 2,
        _ => 0
    };

    private const int NormalBit = 1 << 1, FineBit = 1 << 2, PerfectBit = 1 << 4;
    public const int AllMask = NormalBit | FineBit | PerfectBit;
    public static int Bit(ItemQuality quality) => Normalize(quality) switch
    {
        ItemQuality.Normal => NormalBit,
        ItemQuality.Fine => FineBit,
        ItemQuality.Perfect => PerfectBit,
        _ => 0
    };

    internal static int RestoreMask(int mask) =>
        (mask & AllMask) | ((mask & 1) != 0 ? NormalBit : 0) | ((mask & 8) != 0 ? FineBit : 0);

    public static bool Includes(int mask, ItemQuality quality) => (mask & Bit(quality)) != 0;

    public static string Label(ItemQuality quality) => Normalize(quality) switch
    {
        ItemQuality.Normal => "普通",
        ItemQuality.Fine => "优质",
        ItemQuality.Perfect => "完美",
        _ => string.Empty
    };
}

public enum ItemType
{
    Mineral,
    Wood,
    Metal,
    Leather,
    Bone,
    MagicStone,
    Fur,
    Blood,
    Soul,
    Cloth,
    Food,
    Potion,
    Tool, // 旧存档占位，保留后续类型的数值。
    BuildingMaterial,
    Miscellaneous,
    ProcessingSupply,
    RawGem,
    Gem,
    Rune,
    Decoration,
    Special,
    ManaShard,
    Design
}

[Serializable]
public sealed class RawGemAttributes
{
    /// <summary>原石内部质量指标，不等同于 ItemQuality。</summary>
    public int quality;
    /// <summary>原石的光泽指标。</summary>
    public int luster;
    /// <summary>原石的花纹指标。</summary>
    public int pattern;

    public RawGemAttributes Copy()
    {
        return new RawGemAttributes
        {
            quality = quality,
            luster = luster,
            pattern = pattern
        };
    }
}

[Serializable]
public sealed class GemAttributes
{
    public int quality;
    public int luster;
    public int pattern;
    // 为兼容存档保留字段名。此数值为成品要求的最低凹槽等级。
    public int sourceStoneCount;

    public GemAttributes Copy()
    {
        return new GemAttributes
        {
            quality = quality,
            luster = luster,
            pattern = pattern,
            sourceStoneCount = sourceStoneCount
        };
    }

    public string Format() => $"质量：{quality}，光泽：{luster}，花纹：{pattern}，所需凹槽：{sourceStoneCount}级";
}

/// <summary>原石的公共规则与展示文本，供后续切割、镶嵌系统复用。</summary>
public static class RawGemRules
{
    public const int SeriesCount = 7;
    public const int Count = SeriesCount * 3;
    public const int MinAttributeValue = 10;
    // 300 是新生成物品的上限和技能插值基准。后续加工、照鉴允许突破。
    public const int MaxAttributeValue = 300;
    public const int MaxStonePoints = 5;
    internal static int PointsForRoll(int roll) => roll<60 ? 1 : roll<90 ? 2 : 3;

    // 每行总权重 100。先判定整颗损毁，幸存后三项各自只从前三列抽取。
    private static readonly int[,] cuts={{2,88,9,1},{5,70,20,5},{25,25,25,25}};
    private static readonly (int low,int high)[] change={(10,20),(4,10),(-20,-10)};
    private static int CutWeight(StoneCut mode,int kind,int bonus) =>
        cuts[(int)mode,kind] + (kind==0 ? bonus : kind==1 ? -bonus : 0);

    internal static string CutHint(StoneCut mode,GameCharacter worker=null)
    {
        int bonus=ArtisanGrowth.CuttingPerLevel*ArtisanGrowth.Skill(worker,ArtisanGrowth.Cutting);
        var lines=new List<string>{mode+" · 加入队列 · 消耗 1 强化点",
            $"整颗损毁  {cuts[(int)mode,3]}%    仅判定一次","幸存后三项独立抽取，以下为每项总概率"};
        for(int i=0;i<change.Length;i++)
        {
            var (low,high)=change[i];
            lines.Add($"{(StoneResult)i}  {CutWeight(mode,i,bonus)}%    {low:+0;-0}～{high:+0;-0}");
        }
        return string.Join("\n",lines);
    }

    // 原石在排队时由订单保管。返回 null 表示整颗已损毁，不再放回背包。
    internal static StoneChange[] Cut(GameItem item,StoneCut mode,Func<int,int,int> range=null,GameCharacter worker=null)
    {
        range??=UnityEngine.Random.Range;
        int bonus=ArtisanGrowth.CuttingPerLevel*ArtisanGrowth.Skill(worker,ArtisanGrowth.Cutting);
        int surviving=100-cuts[(int)mode,3];
        item.StonePoints--;
        if(range(0,100)>=surviving) return null;
        var changes=new StoneChange[3];
        int RollAttribute(int index,int before)
        {
            int roll=range(0,surviving), kind=0;
            while(kind<2 && (roll-=CutWeight(mode,kind,bonus))>=0) kind++;
            var (low,high)=change[kind];
            int after=Math.Max(MinAttributeValue,before+range(low,high+1));
            changes[index]=new StoneChange((StoneResult)kind,after-before);
            return after;
        }
        var raw=item.rawGemAttributes;
        raw.quality=RollAttribute(0,raw.quality);
        raw.luster=RollAttribute(1,raw.luster);
        raw.pattern=RollAttribute(2,raw.pattern);
        return changes;
    }

    public static RawGemAttributes CreateRandomAttributes()
    {
        return new RawGemAttributes
        {
            quality = UnityEngine.Random.Range(MinAttributeValue, MaxAttributeValue + 1),
            luster = UnityEngine.Random.Range(MinAttributeValue, MaxAttributeValue + 1),
            pattern = UnityEngine.Random.Range(MinAttributeValue, MaxAttributeValue + 1)
        };
    }

    public static string AttributeText(GameItem item)
    {
        if (item?.rawGemAttributes == null) return string.Empty;
        return $"强化点 {item.StonePoints} / {MaxStonePoints}    质量：{item.rawGemAttributes.quality}，" +
               $"光泽：{item.rawGemAttributes.luster}，" +
               $"花纹：{item.rawGemAttributes.pattern}";
    }
}

internal enum StoneCut { 保守切割, 标准切割, 冒险切割 }
internal enum StoneResult { 完美切割, 普通切割, 磨损 }
internal readonly struct StoneChange
{
    internal readonly StoneResult result;
    internal readonly int delta;
    internal StoneChange(StoneResult result,int delta) {this.result=result;this.delta=delta;}
}

// 旧档排队的合成订单保留原有结算，只有新订单有选定工艺。
public enum GemFinish { 无, 打磨, 抛光, 雕刻 }

[Serializable]
public sealed class GemMaterialRequirement
{
    public string definitionId;
    public string displayName;
    public int amount;

    public readonly string label;

    public GemMaterialRequirement(string definitionId, string name, int requiredAmount, int rank, bool raw)
    {
        this.definitionId = definitionId;
        displayName = name;
        label = $"{rank}阶{(raw ? "原石" : "宝石")} · {name}";
        amount = Mathf.Max(1, requiredAmount);
    }
}

[Serializable]
public sealed class GemSkillRequirement
{
    public string id;
    public string displayName;
    public int level;

    public GemSkillRequirement(string skillId, string name, int requiredLevel)
    {
        id = skillId;
        displayName = name;
        level = Mathf.Max(1, requiredLevel);
    }
}

[Serializable]
public sealed class GemDefinition
{
    public string id;
    public string displayName;
    public int rank;
    public int value;
    public int craftTimeSeconds;
    public Color color;
    public List<GemMaterialRequirement> materialRequirements = new();
    public List<GemSkillRequirement> skillRequirements = new();

    public int RequiredSocketLevel => rank;
    public GemAbility ability;
    public int totalSeconds;
    public int totalMaterialValue;
    public int totalOperations;
    public readonly Dictionary<string, int> rawMaterials = new();
}

public static class GemRegistry
{
    private static readonly List<GemDefinition> definitions = new();

    static GemRegistry()
    {
        // 旧版 gem_1…gem_35 按系列连续编号，保留已学图纸、熟练度和存档引用。
        string[] colors = { "#d15a3f", "#5e9fd1", "#5fa66b", "#9767b7", "#d1a34f", "#7794d1", "#765c9e" };
        var stones = new Dictionary<string, ItemDefinition>();
        foreach (var item in ItemRegistry.Definitions)
            if (item.type == ItemType.RawGem) stones.Add(item.displayName, item);
        var gems = new Dictionary<string, GemDefinition>();

        // 按阶录入。配方名称仅在注册时解析，背包和队列均按物品 ID 匹配。
        void Add(int number, string name, int seconds, params (string name, int count)[] inputs)
        {
            int rawIndex = (number - 1) / 5, rank = (number - 1) % 5 + 1;
            ColorUtility.TryParseHtmlString(colors[rawIndex], out Color baseColor);
            var gem = new GemDefinition
            {
                id = $"gem_{number}", displayName = name, rank = rank, ability = GemAbility.ForNumber(number),
                value = 80 * rank, craftTimeSeconds = seconds,
                totalSeconds = seconds, totalOperations = 1,
                color = Color.Lerp(baseColor, Color.white, (rank - 1) * 0.06f)
            };
            gem.skillRequirements.Add(new GemSkillRequirement("production_processing_gem_" + rank,
                GemSkillRules.Name(rank), rank));
            void CountStone(string id, int quantity)
            {
                gem.rawMaterials.TryGetValue(id, out int previous);
                gem.rawMaterials[id] = previous + quantity;
            }
            foreach (var (ingredient, amount) in inputs)
            {
                string id;
                int inputRank;
                if (stones.TryGetValue(ingredient, out var raw))
                {
                    id = raw.id;
                    inputRank = raw.rank;
                    CountStone(id, amount);
                    gem.totalMaterialValue += raw.value * amount;
                }
                else if (gems.TryGetValue(ingredient, out var part) && part.rank < rank)
                {
                    id = part.id;
                    inputRank = part.rank;
                    foreach (var stone in part.rawMaterials) CountStone(stone.Key, stone.Value * amount);
                    gem.totalMaterialValue += part.totalMaterialValue * amount;
                    gem.totalSeconds += part.totalSeconds * amount;
                    gem.totalOperations += part.totalOperations * amount;
                }
                else throw new InvalidOperationException($"{name} 的材料未定义或位阶不合法：{ingredient}");
                if (amount < 1 || gem.materialRequirements.Exists(m => m.definitionId == id))
                    throw new InvalidOperationException($"{name} 的材料数量无效或重复：{ingredient}");
                gem.materialRequirements.Add(new GemMaterialRequirement(id, ingredient, amount, inputRank, raw != null));
            }
            gems.Add(name, gem);
            definitions.Add(gem);
        }

        // 1阶
        Add(1, "余烬", 45, ("赤榴石", 1));
        Add(6, "初雪", 45, ("蓝方石", 1));
        Add(11, "新芽", 45, ("孔雀石", 1));
        Add(16, "薄暮", 45, ("紫水晶", 1));
        Add(21, "晨曦", 45, ("黄玉", 1));
        Add(26, "银弦", 45, ("白欧泊", 1));
        Add(31, "暗涌", 45, ("黑曜石", 1));

        // 2阶
        Add(2, "绯红之吻", 60, ("龙血玛瑙", 1));
        Add(7, "冰川之泪", 60, ("极地海蓝宝", 1));
        Add(12, "林间晨露", 60, ("精灵翡翠", 1));
        Add(17, "紫罗兰之夜", 60, ("暮光萤石", 1));
        Add(22, "金色誓言", 60, ("太阳石", 1));
        Add(27, "月下独舞", 60, ("银月长石", 1));
        Add(32, "深渊凝视", 60, ("深渊墨晶", 1));

        // 3阶
        Add(3, "玫瑰葬礼", 75, ("凤凰泪", 1), ("绯红之吻", 1));
        Add(8, "冬日回廊", 75, ("永冻之心", 1), ("初雪", 1), ("月下独舞", 1));
        Add(13, "翡翠摇篮", 75, ("生命琥珀", 1), ("深渊凝视", 1));
        Add(18, "无声假面", 75, ("幻梦紫珀", 1), ("紫罗兰之夜", 1), ("月下独舞", 1));
        Add(23, "黎明圣像", 75, ("神血金刚石", 1), ("金色誓言", 2));
        Add(28, "镜湖倒影", 75, ("星海珍珠", 1), ("银弦", 1));
        Add(33, "群星残响", 75, ("虚空之瞳", 1), ("深渊凝视", 2), ("绯红之吻", 1));

        // 4阶
        Add(4, "落日加冕", 90, ("玫瑰葬礼", 1), ("绯红之吻", 1));
        Add(9, "寂静王庭", 90, ("冬日回廊", 1), ("冰川之泪", 1), ("初雪", 1));
        Add(14, "万物颂歌", 90, ("翡翠摇篮", 1), ("新芽", 3), ("银弦", 1));
        Add(19, "黄昏舞会", 90, ("无声假面", 1), ("金色誓言", 1), ("薄暮", 2));
        Add(24, "荣耀冠冕", 90, ("黎明圣像", 1), ("绯红之吻", 1), ("晨曦", 1));
        Add(29, "白夜协奏曲", 90, ("镜湖倒影", 1), ("月下独舞", 1), ("初雪", 1));
        Add(34, "寂灭轮回", 90, ("群星残响", 1), ("冰川之泪", 1), ("薄暮", 1));

        // 5阶
        Add(5, "太阳的最后一滴血", 135, ("落日加冕", 1), ("金色誓言", 1), ("深渊凝视", 1));
        Add(10, "永冬女王的叹息", 105, ("冬日回廊", 1), ("冰川之泪", 2), ("紫罗兰之夜", 1));
        Add(15, "世界树的第一场梦", 225, ("林间晨露", 3), ("月下独舞", 2), ("新芽", 1));
        Add(20, "众神沉睡的黄昏", 150, ("无声假面", 1), ("绯红之吻", 1), ("金色誓言", 1), ("深渊凝视", 1));
        Add(25, "诸王失落的太阳", 90, ("黎明圣像", 2));
        Add(30, "月亮遗忘的海洋", 75, ("白夜协奏曲", 1), ("月下独舞", 1));
        Add(35, "时间尽头的花园", 180, ("群星残响", 1), ("月下独舞", 2));
        definitions.Sort((a, b) => int.Parse(a.id.Substring(4)).CompareTo(int.Parse(b.id.Substring(4))));
    }

    public static IReadOnlyList<GemDefinition> Definitions => definitions;

    public static GemDefinition Find(string id)
    {
        foreach (GemDefinition definition in definitions)
        {
            if (definition.id == id) return definition;
        }
        return null;
    }

    public static GameItem CreateInstance(string id, GemAttributes attributes)
    {
        GemDefinition definition = Find(id);
        if (definition == null) return null;
        var item = new GameItem(new ItemDefinition
        {
            id = definition.id,
            displayName = definition.displayName,
            type = ItemType.Gem,
            rank = definition.rank,
            quality = ItemQuality.Normal,
            value = definition.value,
            isConsumable = false,
            canStack = false
        });
        item.gemAttributes = attributes?.Copy() ?? new GemAttributes
        {
            quality = RawGemRules.MinAttributeValue,
            luster = RawGemRules.MinAttributeValue,
            pattern = RawGemRules.MinAttributeValue
        };
        item.gemAttributes.sourceStoneCount = definition.RequiredSocketLevel;
        return item;
    }
}

public static class GemSkillRules
{
    // 加工技能树「宝石」链条，与 docs/characters.txt 一致。
    private static readonly string[] tierNames =
    {
        "宝石鉴定", "宝石镶嵌", "宝石加工", "精细宝石雕刻",
        "大师宝石创意", "宝石能量构造", "无限宝石"
    };

    public static string Name(int level) => tierNames[Mathf.Clamp(level, 1, tierNames.Length) - 1];
}

public static class GemBlueprintItemRules
{
    public const string ItemIdPrefix = "gem_blueprint_";

    public static string GetItemId(string gemDefinitionId) =>
        string.IsNullOrWhiteSpace(gemDefinitionId) ? string.Empty : ItemIdPrefix + gemDefinitionId;

    public static bool TryGetGemDefinitionId(string itemId, out string gemDefinitionId)
    {
        gemDefinitionId = null;
        if (string.IsNullOrWhiteSpace(itemId) || !itemId.StartsWith(ItemIdPrefix, StringComparison.Ordinal))
            return false;
        gemDefinitionId = itemId.Substring(ItemIdPrefix.Length);
        return GemRegistry.Find(gemDefinitionId) != null;
    }

    public static bool IsBlueprintItem(string itemId) => TryGetGemDefinitionId(itemId, out _);

}

public readonly struct GemCutRisk
{
    public readonly int tier;
    public int Chance => 34 - 4 * tier;
    public int MinLoss => 9 - tier;
    public int MaxLoss => 3 * MinLoss;
    public static string AttributeName(int index) => index switch
    {
        0 => "质量", 1 => "光泽", 2 => "花纹", _ => throw new ArgumentOutOfRangeException(nameof(index))
    };

    private readonly int lossReduction;
    private int ChanceTenths => Chance * (100 - lossReduction) / 10;
    public float ChanceFor(int attribute) => ChanceTenths / 10f;
    internal float ChanceWithTools(float toolFactor) =>
        Chance * Mathf.Max(10, Mathf.RoundToInt(toolFactor * 100) - lossReduction) / 100f;

    private string LossLabel(int attribute) =>
        $"{AttributeName(attribute)}   {ChanceFor(attribute):0.#}% 损耗 {MinLoss}–{MaxLoss} 点";

    public string Label => $"{LossLabel(0)}\n{LossLabel(1)}\n{LossLabel(2)}";

    public GemCutRisk(GameCharacter worker, GameCharacter operatorWorker = null)
    {
        lossReduction = (operatorWorker ?? worker)?.trait.Bonus(TraitId.火眼金睛) ?? 0;
        tier = 1;
        if (worker == null) return;
        for (int i = 7; i >= 1; i--)
        {
            int level = worker.GetSkillLevel("production_processing_gem_" + i, SkillType.Production);
            if (level >= i) { tier = i; break; }
        }
    }

    public int Roll(int original, Func<int, int, int> range, int attribute = 0) =>
        (lossReduction > 0 ? range(0, 1000) < ChanceTenths : range(0, 100) < ChanceFor(attribute))
            ? Mathf.Max(RawGemRules.MinAttributeValue, original - range(MinLoss, MaxLoss + 1))
            : original;
}

public static class GemCraftingSystem
{
    public static bool TryCreate(GemDefinition definition, IReadOnlyList<InventoryItem> consumed,
        GameCharacter worker, out GameItem gem, out string message, Func<int,int,int> range=null) =>
        CreateWithTools(definition,consumed,worker,null,out gem,out message,range);

    internal static bool Preview(GemDefinition definition,IReadOnlyList<InventoryItem> consumed,
        GameCharacter worker,ProcessingPlan tools,out GemMix mix)
    {
        mix=null;
        if (definition == null || consumed == null || consumed.Count == 0) return false;
        var remaining = new Dictionary<string, int>();
        var instances = new HashSet<string>();
        foreach (var requirement in definition.materialRequirements)
            remaining.Add(requirement.definitionId, requirement.amount);

        int[] totals=new int[3], peaks=new int[3];
        int count = 0;
        foreach (InventoryItem entry in consumed)
        {
            var item = entry?.item;
            if (item == null || entry.quantity != 1 || string.IsNullOrEmpty(item.definitionId) ||
                !instances.Add(item.instanceId) || !remaining.TryGetValue(item.definitionId, out int left) || left < 1) return false;
            remaining[item.definitionId] = left - 1;
            if (!GemMix.Valid(item)) return false;
            for(int i=0;i<3;i++)
            {
                int n=GemMix.Value(item,i);
                totals[i]+=n;
                peaks[i]=Math.Max(peaks[i],n);
            }
            count++;
        }
        foreach (int left in remaining.Values) if (left != 0) return false;
        mix=new GemMix(totals,peaks,count,GetSkillBonus(definition,worker),tools,new GemCutRisk(worker));
        return true;
    }

    internal const int FinishChance=30, FinishMin=5, FinishMax=15;
    internal static int FinishPercent(GameCharacter worker) =>
        FinishChance + ArtisanGrowth.FinishingPerLevel * ArtisanGrowth.Skill(worker, ArtisanGrowth.Finishing);
    internal static string FinishHint(GemFinish finish,GameCharacter worker=null) =>
        $"{finish} · {FinishPercent(worker)}% 概率使成品{GemCutRisk.AttributeName((int)finish-1)} +{FinishMin}～{FinishMax}";

    internal static bool CreateWithTools(GemDefinition definition,IReadOnlyList<InventoryItem> consumed,
        GameCharacter worker,ProcessingPlan tools,out GameItem gem,out string message,Func<int,int,int> range=null,
        GemFinish finish=GemFinish.无)
    {
        gem=null;
        message="宝石配方与投入材料不符。";
        if(!Preview(definition,consumed,worker,tools,out var mix)) return false;
        range ??= UnityEngine.Random.Range;
        var losses=new List<string>();
        int Cut(int i)
        {
            int final=mix.Cut(i,range);
            if(final<mix.values[i]) losses.Add($"{GemCutRisk.AttributeName(i)}−{mix.values[i]-final}");
            return final;
        }
        var attributes=new GemAttributes
        {
            quality=Cut(0),luster=Cut(1),pattern=Cut(2),sourceStoneCount=definition.RequiredSocketLevel
        };
        // 原材料继承、工具与三项损耗结算完毕，再独立判定一次选定工艺。
        int bonus=0;
        if(finish!=GemFinish.无 && range(0,100)<FinishPercent(worker))
        {
            bonus=range(FinishMin,FinishMax+1);
            if(finish==GemFinish.打磨) attributes.quality+=bonus;
            else if(finish==GemFinish.抛光) attributes.luster+=bonus;
            else if(finish==GemFinish.雕刻) attributes.pattern+=bonus;
        }
        gem = GemRegistry.CreateInstance(definition.id, attributes);
        if (gem == null)
        {
            message = "无法创建宝石成品。";
            return false;
        }
        gem.SetGemAttributes(attributes);
        string loss = losses.Count == 0 ? "无损耗" : "加工损耗 " + string.Join("、", losses);
        message = $"获得{definition.displayName}（质量{attributes.quality}，光泽{attributes.luster}，花纹{attributes.pattern}）。{loss}。";
        if(finish!=GemFinish.无) message+=bonus>0 ? $"{finish} · {GemCutRisk.AttributeName((int)finish-1)} +{bonus}" : $"{finish}未触发额外提升";
        return true;
    }

    public static bool CanSocketGem(EquipmentItem equipment, InventoryItem gemItem,
        out string message)
    {
        message = string.Empty;
        if (equipment == null || gemItem?.item == null || gemItem.item.type != ItemType.Gem ||
            gemItem.item.gemAttributes == null || gemItem.quantity <= 0)
        {
            message = "请选择装备和宝石。";
            return false;
        }

        if (equipment.SocketedGem != null)
        {
            message = "每件装备只能镶嵌一颗宝石，请先拆下原宝石。";
            return false;
        }
        var gem = GemRegistry.Find(gemItem.item.definitionId);
        if (gem == null || equipment.SocketLevel < gem.rank)
        {
            message = gem == null ? "未知宝石。" : $"需要{gem.rank}级宝石凹槽，当前{equipment.SocketLevel}级。";
            return false;
        }
        return true;
    }

    private static float GetSkillBonus(GemDefinition definition, GameCharacter worker)
    {
        if (definition?.skillRequirements == null || worker == null) return 0f;
        float bonus = 0f;
        int count = 0;
        foreach (GemSkillRequirement requirement in definition.skillRequirements)
        {
            if (requirement == null) continue;
            bonus += Mathf.Max(0, worker.GetSkillLevel(requirement.id, SkillType.Production) - requirement.level) * 2f;
            count++;
        }
        return count == 0 ? 0f : Mathf.Clamp(bonus / count, 0f, 20f);
    }

}

public enum ProcessingSupplyKind
{
    None,
    Whetstone,
    BladeOil,
    Sandpaper,
    Borax,
    TemperingGrease,
    Beeswax,
    Charcoal,
    PicklingSolution
}

/// <summary>加工道具等级与可加工装备位阶的统一映射。</summary>
public static class ProcessingSupplyRules
{
    public const int MinLevel = 1;
    public const int MaxLevel = 4;

    public static int MinEquipmentRank(int level)
    {
        return Mathf.Clamp(level, MinLevel, MaxLevel) switch
        {
            1 => 1,
            2 => 3,
            3 => 5,
            _ => 7
        };
    }

    public static int MaxEquipmentRank(int level)
    {
        return Mathf.Clamp(level, MinLevel, MaxLevel) switch
        {
            1 => 2,
            2 => 4,
            3 => 6,
            _ => 7
        };
    }

    public static bool SupportsEquipmentRank(int supplyLevel, int equipmentRank)
    {
        return equipmentRank >= MinEquipmentRank(supplyLevel) &&
            equipmentRank <= MaxEquipmentRank(supplyLevel);
    }

    public static bool SupportsEquipmentRank(GameItem item, int equipmentRank)
    {
        return item != null && item.type == ItemType.ProcessingSupply &&
            SupportsEquipmentRank(item.rank, equipmentRank);
    }

    public static string EquipmentRankLabel(int level)
    {
        int min = MinEquipmentRank(level);
        int max = MaxEquipmentRank(level);
        return min == max ? $"{min}阶" : $"{min}-{max}阶";
    }

    public static string KindLabel(ProcessingSupplyKind kind)
    {
        return kind switch
        {
            ProcessingSupplyKind.Whetstone => "磨刀石",
            ProcessingSupplyKind.BladeOil => "护刀油",
            ProcessingSupplyKind.Sandpaper => "磨砂纸",
            ProcessingSupplyKind.Borax => "硼砂",
            ProcessingSupplyKind.TemperingGrease => "回火脂",
            ProcessingSupplyKind.Beeswax => "蜂蜡",
            ProcessingSupplyKind.Charcoal => "木炭",
            ProcessingSupplyKind.PicklingSolution => "酸洗药液",
            _ => "未分类"
        };
    }

    public static string ItemId(ProcessingSupplyKind kind, int level)
    {
        string family = kind switch
        {
            ProcessingSupplyKind.Whetstone => "whetstone",
            ProcessingSupplyKind.BladeOil => "blade_oil",
            ProcessingSupplyKind.Sandpaper => "sandpaper",
            ProcessingSupplyKind.Borax => "borax",
            ProcessingSupplyKind.TemperingGrease => "tempering_grease",
            ProcessingSupplyKind.Beeswax => "beeswax",
            ProcessingSupplyKind.Charcoal => "charcoal",
            ProcessingSupplyKind.PicklingSolution => "pickling_solution",
            _ => string.Empty
        };
        return string.IsNullOrEmpty(family)
            ? string.Empty
            : $"processing_supply_{family}_{Mathf.Clamp(level, MinLevel, MaxLevel)}";
    }
}

/// <summary>稳定映射装备定义与玩家可获得、可学习的图纸物品。</summary>
public static class EquipmentBlueprintItemRules
{
    public const string ItemIdPrefix = "blueprint_";
    public const string ScrollId = "star_upgrade_scroll";
    public const int ScrollValue = 80;
    public static int ScrollCost(int rank) => 5 * EquipmentQualityRules.ClampRank(rank);

    public static string GetItemId(string equipmentDefinitionId)
    {
        return string.IsNullOrWhiteSpace(equipmentDefinitionId)
            ? string.Empty
            : ItemIdPrefix + equipmentDefinitionId;
    }

    public static bool TryGetEquipmentDefinitionId(string itemId, out string equipmentDefinitionId)
    {
        equipmentDefinitionId = null;
        if (string.IsNullOrWhiteSpace(itemId) || !itemId.StartsWith(ItemIdPrefix,
            StringComparison.Ordinal)) return false;
        equipmentDefinitionId = itemId.Substring(ItemIdPrefix.Length);
        return !string.IsNullOrWhiteSpace(equipmentDefinitionId);
    }

    public static bool IsBlueprintItem(string itemId)
    {
        return TryGetEquipmentDefinitionId(itemId, out _);
    }

}

// 图纸不注册为物品。市场和旧存档仍用带前缀的编号区分成品与图纸。
public sealed class BlueprintOffer
{
    public readonly string id, name, listingId;
    public readonly int rank, value;
    public readonly bool gem;
    public string Label => $"{rank} 阶  ·  {(gem ? "宝石" : "装备")}图纸";

    private BlueprintOffer(string listing, string id, string name, int rank, bool gem)
    {
        listingId = listing;
        this.id = id;
        this.name = "图纸：" + name;
        this.rank = rank;
        this.gem = gem;
        value = StandardValue(rank, gem ? 0 : BlueprintCatalog.For(id).Count);
    }

    // 市价只取图录的原生特性。图纸大师追加的第三项属于玩家的已学配方。
    internal static int StandardValue(int rank, int traits) => rank * (traits switch
    {
        0 => 1000, 1 => 2000, 2 => 4000,
        _ => throw new ArgumentOutOfRangeException(nameof(traits))
    });

    public static BlueprintOffer Find(string listing)
    {
        if (EquipmentBlueprintItemRules.TryGetEquipmentDefinitionId(listing, out var equipment) &&
            EquipmentRegistry.Find(EquipmentRegistry.CanonicalId(equipment)) is EquipmentDefinition gear)
            return new BlueprintOffer(listing, gear.id, gear.displayName, gear.rank, false);
        if (GemBlueprintItemRules.TryGetGemDefinitionId(listing, out var gem))
        {
            var definition = GemRegistry.Find(gem);
            return new BlueprintOffer(listing, gem, definition.displayName, definition.rank, true);
        }
        return null;
    }
}

[Serializable]
public sealed class ItemDefinition
{
    public string id;
    public string displayName;
    public ItemType type;
    public int rank;
    public ItemQuality quality = ItemQuality.Normal;
    public int value;
    public bool isConsumable = true;
    public bool canStack = true;
    public ToolCapability toolCapabilities = ToolCapability.None;
    public ProcessingSupplyKind processingSupplyKind = ProcessingSupplyKind.None;
    public RawGemAttributes rawGemAttributes;
    public int maxStack = 0;
    public DecorationItemAttributes decorationAttributes;

    public bool IsTool => type == ItemType.Tool;
    public bool IsConsumableItem => !IsTool && isConsumable;
    public bool IsStackable => IsConsumableItem && canStack;

    public string TypeLabel => type switch
    {
        ItemType.Mineral => "基础材料 - 矿物",
        ItemType.Wood => "基础材料 - 木材",
        ItemType.Metal => "金属",
        ItemType.Leather => "基础材料 - 皮革",
        ItemType.Bone => "基础材料 - 骨质",
        ItemType.MagicStone => "基础材料 - 魔石",
        ItemType.Fur => "基础材料 - 毛绒",
        ItemType.Blood => "基础材料 - 血液",
        ItemType.Soul => "基础材料 - 灵魂",
        ItemType.Cloth => "布料",
        ItemType.Food => "食物",
        ItemType.Potion => "药剂",
        ItemType.BuildingMaterial => "建材",
        ItemType.Miscellaneous => "杂项",
        ItemType.ProcessingSupply => "加工品",
        ItemType.RawGem => "原石",
        ItemType.Gem => "宝石",
        ItemType.Rune => "符文",
        ItemType.ManaShard => "魔力残片",
        ItemType.Decoration => "装饰品",
        ItemType.Design => "设计图",
        ItemType.Special => "特殊道具",
        _ => type.ToString()
    };

    public string QualityLabel => type is ItemType.RawGem or ItemType.Special or ItemType.ManaShard or ItemType.Design ? string.Empty : ItemQualityRules.Label(quality);

    public GameItem CreateInstance()
    {
        return new GameItem(this);
    }
}

[Serializable]
public sealed class GameItem
{
    [System.Runtime.Serialization.OptionalField] public DecorationDesign design;
    [System.Runtime.Serialization.OptionalField] public bool mirrorUsed;
    public string instanceId;
    public string definitionId;
    public string displayName;
    public ItemType type;
    public int rank;
    public ItemQuality quality;
    public int value;
    public bool isConsumable;
    public bool canStack;
    public ToolCapability toolCapabilities;
    public ProcessingSupplyKind processingSupplyKind;
    public RawGemAttributes rawGemAttributes;
    // 来料、宝箱等会替换整个属性对象，点数随物品实例保留。旧档原石默认 1 点。
    [System.Runtime.Serialization.OptionalField] internal int? stonePoints;
    public int StonePoints
    {
        get => type==ItemType.RawGem ? Mathf.Clamp(stonePoints??1,0,RawGemRules.MaxStonePoints) : 0;
        internal set { if(type==ItemType.RawGem) stonePoints=Mathf.Clamp(value,0,RawGemRules.MaxStonePoints); }
    }
    public int maxStack;
    public DecorationItemAttributes decorationAttributes;
    public GemAttributes gemAttributes;
    public RuneDefinition runeAttributes => type == ItemType.Rune ? RuneRegistry.Find(definitionId) : null;

    public string TypeLabel => type switch
    {
        ItemType.Mineral => "基础材料 - 矿物",
        ItemType.Wood => "基础材料 - 木材",
        ItemType.Metal => "金属",
        ItemType.Leather => "基础材料 - 皮革",
        ItemType.Bone => "基础材料 - 骨质",
        ItemType.MagicStone => "基础材料 - 魔石",
        ItemType.Fur => "基础材料 - 毛绒",
        ItemType.Blood => "基础材料 - 血液",
        ItemType.Soul => "基础材料 - 灵魂",
        ItemType.Cloth => "布料",
        ItemType.Food => "食物",
        ItemType.Potion => "药剂",
        ItemType.BuildingMaterial => "建材",
        ItemType.Miscellaneous => "杂项",
        ItemType.ProcessingSupply => "加工品",
        ItemType.RawGem => "原石",
        ItemType.Gem => "宝石",
        ItemType.Rune => "符文",
        ItemType.ManaShard => "魔力残片",
        ItemType.Decoration => "装饰品",
        ItemType.Design => "设计图",
        ItemType.Special => "特殊道具",
        _ => type.ToString()
    };

    public bool IsTool => type == ItemType.Tool;
    public bool IsConsumableItem => !IsTool && isConsumable;
    public bool IsStackable => IsConsumableItem && canStack;

    public string QualityLabel => type is ItemType.RawGem or ItemType.Special or ItemType.ManaShard or ItemType.Design ? string.Empty : ItemQualityRules.Label(quality);

    public GameItem(ItemDefinition definition)
    {
        instanceId = Guid.NewGuid().ToString("N");
        definitionId = definition.id;
        displayName = definition.displayName;
        type = definition.type;
        rank = definition.rank;
        quality = type == ItemType.RawGem ? ItemQuality.None : definition.quality;
        value = Mathf.Max(0, definition.value);
        isConsumable = definition.IsConsumableItem;
        canStack = definition.canStack;
        toolCapabilities = definition.IsTool ? definition.toolCapabilities : ToolCapability.None;
        processingSupplyKind = definition.type == ItemType.ProcessingSupply
            ? definition.processingSupplyKind
            : ProcessingSupplyKind.None;
        rawGemAttributes = definition.type == ItemType.RawGem
            ? RawGemRules.CreateRandomAttributes()
            : null;
        if (type==ItemType.RawGem) StonePoints=RawGemRules.PointsForRoll(UnityEngine.Random.Range(0,100));
        maxStack = definition.maxStack;
        decorationAttributes = definition.decorationAttributes?.Copy();
        gemAttributes = null;
    }

    // 原石、宝石和符文沿用旧 ID。更新旧存档中的名称与规则，保留实例和三项随机属性。
    [System.Runtime.Serialization.OnDeserialized]
    private void RestoreItemDefinition(System.Runtime.Serialization.StreamingContext context)
    {
        RestoreItemData();
        if (definitionId == EquipmentBlueprintItemRules.ItemIdPrefix + EquipmentRegistry.LegacyHunterBowId)
            definitionId = EquipmentBlueprintItemRules.GetItemId(EquipmentRegistry.HunterBowId);
        if (CitySupply.Basic(type) && ItemRegistry.Find(definitionId) is ItemDefinition material)
        {
            definitionId = material.id;
            displayName = material.displayName;
            rank = material.rank;
            SetQuality(quality);
        }
        else if (definitionId == EquipmentBlueprintItemRules.ScrollId)
        {
            type = ItemType.Special;
            quality = ItemQuality.None;
        }
        else if (runeAttributes is RuneDefinition rune)
        {
            displayName = rune.displayName;
            value = rune.value;
            rank = rune.rank;
        }
        else if (type == ItemType.RawGem && ItemRegistry.Find(definitionId) is ItemDefinition raw)
        {
            displayName = raw.displayName;
            rank = raw.rank;
            quality = ItemQuality.None;
            value = raw.value;
        }
        else if (type == ItemType.Gem && GemRegistry.Find(definitionId) is GemDefinition gem)
        {
            displayName = gem.displayName;
            rank = gem.rank;
            if (gemAttributes != null) gemAttributes.sourceStoneCount = gem.RequiredSocketLevel;
        }
        else if (GemBlueprintItemRules.TryGetGemDefinitionId(definitionId, out var id))
            displayName = $"图纸：{GemRegistry.Find(id).displayName}";
    }

    public GameItem Copy()
    {
        GameItem copy = (GameItem)MemberwiseClone();
        copy.rawGemAttributes = rawGemAttributes?.Copy();
        copy.decorationAttributes = decorationAttributes?.Copy();
        copy.gemAttributes = gemAttributes?.Copy();
        return copy;
    }

    public void SetGemAttributes(GemAttributes attributes)
    {
        gemAttributes = attributes?.Copy();
        if (gemAttributes == null) return;
        int baseValue = ItemRegistry.Find(definitionId)?.value ?? value;
        value = Mathf.Max(1, Mathf.RoundToInt(baseValue * Mathf.Clamp(
            (gemAttributes.quality + gemAttributes.luster + gemAttributes.pattern) / 300f,
            0.5f, 3f)));
        isConsumable = false;
        canStack = false;
    }

    internal void RestoreItemData()
    {
        if (type==ItemType.Design) return;
        if (type==ItemType.ManaShard && ManaShard.Find(definitionId) is ManaShard shard)
            displayName=shard.item.displayName;
        if (runeAttributes!=null) rank=runeAttributes.rank;
        if (definitionId == EquipmentBlueprintItemRules.ScrollId) value = EquipmentBlueprintItemRules.ScrollValue;
        else if (BlueprintOffer.Find(definitionId) is BlueprintOffer plan) value = plan.value;
        if (CraftRelic.Find(definitionId) is CraftRelic relic)
        {
            definitionId = relic.id;
            displayName = relic.displayName;
            type = ItemType.Special;
            rank = relic.tier;
            quality = ItemQuality.None;
            value = relic.Value;
        }
        else if (quality != ItemQualityRules.Normalize(quality)) SetQuality(quality);
    }

    public void SetQuality(ItemQuality itemQuality)
    {
        if (type is ItemType.RawGem or ItemType.Special or ItemType.ManaShard or ItemType.Design) return;
        quality = ItemQualityRules.Normalize(itemQuality);
        int baseValue = ItemRegistry.Find(definitionId)?.value ?? value;
        value = Mathf.Max(1, Mathf.RoundToInt(baseValue * QualityValueMultiplier(itemQuality)));
    }

    public static float QualityValueMultiplier(ItemQuality itemQuality)
    {
        return ItemQualityRules.Normalize(itemQuality) switch
        {
            ItemQuality.Normal => 1f,
            ItemQuality.Fine => 1.3f,
            ItemQuality.Perfect => 2f,
            _ => 1f
        };
    }

    public InventoryItem ToInventoryItem(int quantity = 1)
    {
        return new InventoryItem(
            $"item_{instanceId}",
            displayName,
            Mathf.Max(1, quantity),
            GetDisplayColor(type),
            this);
    }

    private static Color GetDisplayColor(ItemType itemType)
    {
        return itemType switch
        {
            ItemType.Mineral => new Color(0.55f, 0.60f, 0.64f),
            ItemType.Wood => new Color(0.48f, 0.30f, 0.14f),
            ItemType.Metal => new Color(0.68f, 0.70f, 0.66f),
            ItemType.Leather => new Color(0.55f, 0.34f, 0.20f),
            ItemType.Bone => new Color(0.78f, 0.75f, 0.64f),
            ItemType.MagicStone => new Color(0.42f, 0.58f, 0.76f),
            ItemType.Fur => new Color(0.66f, 0.62f, 0.55f),
            ItemType.Blood => new Color(0.62f, 0.16f, 0.17f),
            ItemType.Soul => new Color(0.48f, 0.68f, 0.74f),
            ItemType.Food => new Color(0.75f, 0.51f, 0.25f),
            ItemType.Potion => new Color(0.74f, 0.25f, 0.34f),
            ItemType.BuildingMaterial => new Color(0.58f, 0.50f, 0.42f),
            ItemType.ProcessingSupply => new Color(0.60f, 0.55f, 0.38f),
            ItemType.RawGem => new Color(0.48f, 0.70f, 0.78f),
            ItemType.Gem => new Color(0.72f, 0.42f, 0.78f),
            ItemType.Decoration => new Color(0.86f, 0.72f, 0.38f),
            _ => new Color(0.65f, 0.65f, 0.60f)
        };
    }
}

public static class ItemRegistry
{
    private static readonly List<ItemDefinition> definitions = new();

    private static readonly Dictionary<string, string> legacyMaterials = new();

    // 装备、怪物和营地仍为七阶。采集点和材料使用四阶，只在系统边界换算。
    public const int MaterialTiers = 4;
    public static int MaterialTier(int equipmentRank) => (Mathf.Clamp(equipmentRank, 1, 7) + 1) / 2;
    public static int EquipmentTier(int materialRank) => Mathf.Clamp(materialRank, 1, MaterialTiers) * 2 - 1;

    public const string EventPriorityScroll = "event_priority_scroll";
    public const string ArtisanScroll = "artisan_skill_scroll";
    static ItemRegistry()
    {
        Register(new ItemDefinition
        {
            id=ArtisanScroll,displayName="工匠技能卷轴",type=ItemType.Special,rank=1,
            quality=ItemQuality.None,value=10000
        });
        Register(new ItemDefinition
        {
            id=EventPriorityScroll,displayName="事件加速卷",type=ItemType.Special,rank=1,
            quality=ItemQuality.None,value=500
        });
        Register(new ItemDefinition
        {
            id = EquipmentBlueprintItemRules.ScrollId,
            displayName = "升星卷轴",
            type = ItemType.Special,
            rank = 1,
            quality = ItemQuality.None,
            value = EquipmentBlueprintItemRules.ScrollValue
        });
        for (int tier = 1; tier <= CraftRelic.MaxTier; tier++)
        for (int index = 0; index < CraftRelic.VariantsPerTier; index++)
        {
            var relic = CraftRelic.Get(tier, index);
            Register(new ItemDefinition
            {
                id = relic.id, displayName = relic.displayName,
                type = ItemType.Special, rank = relic.tier, quality = ItemQuality.None,
                value = relic.Value
            });
        }
        RegisterCampMaterials();
        TreasureChest.RegisterAll();
        RegisterRawGems();
        RegisterProcessingSupplies();
        DecorationItemRegistry.EnsureRegistered();
    }

    private static void RegisterCampMaterials()
    {
        // 奇数档名称和 ID 继续使用。旧偶数档只做存档迁移，不进物品池。
        void Family(ItemType type, string[] active, string[] retired)
        {
            for (int i = 0; i < active.Length; i++)
            {
                RegisterMaterial(active[i], type, i + 1, 10 << (2 * i));
                if (i < retired.Length) legacyMaterials[GetMaterialId(retired[i])] = GetMaterialId(active[i]);
            }
        }
        Family(ItemType.Mineral, new[] { "铁矿", "黑铁矿", "龙血铁", "永恒精金" },
            new[] { "青铜矿", "精金矿", "山之心" });
        Family(ItemType.Mineral, new[] { "铜矿", "秘银矿", "星陨铁", "坍缩之核" },
            new[] { "锡矿", "月银矿", "寒霜精铁" });
        Family(ItemType.Wood, new[] { "松木", "白蜡木", "月桂木", "时光古木" },
            new[] { "桦木", "黑檀木", "精灵古木" });
        Family(ItemType.Wood, new[] { "橡木", "紫杉木", "龙骨木", "不朽古木" },
            new[] { "山毛榉木", "铁木", "寒霜白木" });
        Family(ItemType.Leather, new[] { "生鞣兽皮", "白鹿软革", "翼龙翼膜", "芬里尔之皮" },
            new[] { "夜狼毛皮", "岩熊厚革", "梦魇之革" });
        Family(ItemType.Bone, new[] { "碎兽骨", "盘羊角", "猛犸巨骨", "贝希摩斯之骨" },
            new[] { "尖狼牙", "龙鳞骨", "利维坦骸骨" });
        Family(ItemType.MagicStone, new[] { "魔晶碎片", "魔力结晶", "龙息魔石", "混沌魔石" },
            new[] { "元素石", "星辉魔石", "深渊魔石" });
        Family(ItemType.Fur, new[] { "野鼬绒", "霜隼羽", "狮鹫羽", "不死鸟羽" },
            new[] { "银狐绒", "雪狮鬃", "梦魇鬃" });
        Family(ItemType.Blood, new[] { "兽血", "狮王之血", "狮鹫之血", "泰坦之血" },
            new[] { "狼心血", "龙血", "海德拉之血" });
        Family(ItemType.Soul, new[] { "荧火残灵", "幽蓝冷焰", "星坠之忆", "万象回响" },
            new[] { "林间低语", "誓约余烬", "古龙之梦" });
        legacyMaterials["hardwood_001"] = GetMaterialId("橡木");
        legacyMaterials["leather_001"] = GetMaterialId("生鞣兽皮");

    }

    private static void RegisterMaterial(string name, ItemType type, int rank, int value)
    {
        string id = GetMaterialId(name);
        Register(new ItemDefinition
        {
            id = id,
            displayName = name,
            type = type,
            rank = rank,
            quality = ItemQuality.Normal,
            value = value,
            isConsumable = true
        });
    }

    private static void RegisterRawGems()
    {
        // 前七个 ID 是旧存档中的七种原石，映射为同系列的一阶。
        string[,] names =
        {
            { "赤榴石", "蓝方石", "孔雀石", "紫水晶", "黄玉", "白欧泊", "黑曜石" },
            { "龙血玛瑙", "极地海蓝宝", "精灵翡翠", "暮光萤石", "太阳石", "银月长石", "深渊墨晶" },
            { "凤凰泪", "永冻之心", "生命琥珀", "幻梦紫珀", "神血金刚石", "星海珍珠", "虚空之瞳" },
        };
        int[] values = { 70, 65, 75, 55, 60, 80, 50 };
        int[] factors = { 1, 5, 25 };
        for (int index = 0; index < RawGemRules.Count; index++)
        {
            int tier = index / RawGemRules.SeriesCount;
            int series = index % RawGemRules.SeriesCount;
            Register(new ItemDefinition
            {
                id = $"raw_gem_{index + 1}", displayName = names[tier, series],
                type = ItemType.RawGem, rank = tier + 1, quality = ItemQuality.None,
                value = values[series] * factors[tier], isConsumable = true, canStack = false
            });
        }
    }

    private static void RegisterProcessingSupplies()
    {
        ProcessingSupplyKind[] kinds =
        {
            ProcessingSupplyKind.Whetstone,
            ProcessingSupplyKind.BladeOil,
            ProcessingSupplyKind.Sandpaper,
            ProcessingSupplyKind.Borax,
            ProcessingSupplyKind.TemperingGrease,
            ProcessingSupplyKind.Beeswax,
            ProcessingSupplyKind.Charcoal,
            ProcessingSupplyKind.PicklingSolution
        };
        string[][] names =
        {
            new[] { "开刃石", "整刃石", "细磨石", "收锋石" },
            new[] { "防潮刀油", "养护刀油", "封存刀油", "长效刀油" },
            new[] { "粗磨砂纸", "整面砂纸", "细磨砂纸", "抛光砂纸" },
            new[] { "原矿硼砂", "淘洗硼砂", "煅烧硼砂", "结晶硼砂" },
            new[] { "兽脂回火膏", "熟炼回火膏", "定温回火膏", "匀热回火膏" },
            new[] { "生蜂蜡", "滤净蜂蜡", "白蜂蜡", "硬化蜂蜡" },
            new[] { "柴炭", "窑炭", "白炭", "炉用精炭" },
            new[] { "醋洗液", "除锈液", "去鳞液", "精洗液" }
        };
        int[] values = { 10, 40, 160, 640 };

        for (int family = 0; family < kinds.Length; family++)
        {
            for (int level = ProcessingSupplyRules.MinLevel;
                level <= ProcessingSupplyRules.MaxLevel; level++)
            {
                Register(new ItemDefinition
                {
                    id = ProcessingSupplyRules.ItemId(kinds[family], level),
                    displayName = names[family][level - 1],
                    type = ItemType.ProcessingSupply,
                    rank = level,
                    quality = ItemQuality.Normal,
                    value = values[level - 1],
                    isConsumable = true,
                    processingSupplyKind = kinds[family]
                });
            }
        }
    }

    public static string GetMaterialId(string displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName)) return string.Empty;
        return displayName switch
        {
            "铁矿" => "iron_ore_001",
            "粗石" => "bm_crude_stone",
            "黏土" => "bm_clay",
            "茅草" => "bm_thatch",
            "灰岩" => "bm_gray_stone",
            "硬砖" => "bm_brick",
            "木方" => "bm_wood_beam",
            "花岗岩" => "bm_granite",
            "方砖" => "bm_square_brick",
            "铁栓" => "bm_iron_bolt",
            "大理石" => "bm_marble",
            "琉璃瓦" => "bm_glazed_tile",
            "铁柱" => "bm_iron_pillar",
            "黑曜石" => "bm_obsidian",
            "彩绘玻璃" => "bm_stained_glass",
            "秘银柱" => "bm_mithril_pillar",
            "龙鳞瓦" => "bm_dragon_scale_tile",
            "奥术石" => "bm_arcane_stone",
            "精金柱" => "bm_adamant_pillar",
            "天界石" => "bm_celestial_stone",
            "星辉瓦" => "bm_starlight_tile",
            "永恒柱" => "bm_eternal_pillar",
            _ => $"material_{StableHash(displayName):x8}"
        };
    }

    private static uint StableHash(string value)
    {
        uint hash = 2166136261;
        foreach (char character in value)
        {
            hash ^= character;
            hash *= 16777619;
        }
        return hash;
    }

    public static IReadOnlyList<ItemDefinition> Definitions => definitions;

    public static bool Register(ItemDefinition definition)
    {
        if (definition == null || string.IsNullOrWhiteSpace(definition.id))
        {
            return false;
        }

        foreach (ItemDefinition existing in definitions)
        {
            if (existing.id == definition.id)
            {
                return false;
            }
        }

        definition.rank = Mathf.Max(0, definition.rank);
        definition.value = Mathf.Max(0, definition.value);
        if ((InventorySystem.IsMaterial(definition.type) || definition.type == ItemType.ProcessingSupply) && definition.maxStack <= 0)
            definition.maxStack = InventorySystem.IsMaterial(definition.type) ? InventorySystem.MaterialStackLimit : InventorySystem.SupplyStackLimit;
        if (definition.type == ItemType.Tool) return false;
        definition.toolCapabilities = ToolCapability.None;
        if (definition.type != ItemType.ProcessingSupply)
        {
            definition.processingSupplyKind = ProcessingSupplyKind.None;
        }
        definitions.Add(definition);
        return true;
    }

    public static ItemDefinition Find(string itemId)
    {
        if (itemId?.StartsWith(ManaShard.Prefix,StringComparison.Ordinal)==true) return ManaShard.Find(itemId)?.item;
        itemId = CraftRelic.CanonicalId(itemId);
        if (itemId != null && legacyMaterials.TryGetValue(itemId, out var current)) itemId = current;
        foreach (ItemDefinition definition in definitions)
        {
            if (definition.id == itemId)
            {
                return definition;
            }
        }

        return null;
    }

    public static GameItem CreateInstance(string itemId)
    {
        return Find(itemId)?.CreateInstance();
    }
}
