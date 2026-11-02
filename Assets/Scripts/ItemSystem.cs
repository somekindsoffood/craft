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
    Impure = -1,
    Normal = 0,
    Fine = 1,
    Pure = 2,
    Perfect = 3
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
    Tool,
    BuildingMaterial,
    Miscellaneous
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
    public ToolCapability toolCapabilities = ToolCapability.None;

    public bool IsTool => type == ItemType.Tool;
    public bool IsConsumableItem => !IsTool && isConsumable;

    public string ToolCapabilityLabel
    {
        get
        {
            if (!IsTool || toolCapabilities == ToolCapability.None) return "无";

            var labels = new List<string>();
            if ((toolCapabilities & ToolCapability.Building) != 0) labels.Add("建筑");
            if ((toolCapabilities & ToolCapability.ItemCrafting) != 0) labels.Add("物品");
            if ((toolCapabilities & ToolCapability.EquipmentCrafting) != 0) labels.Add("装备");
            if ((toolCapabilities & ToolCapability.BlacksmithForging) != 0) labels.Add("锻造");
            if ((toolCapabilities & ToolCapability.BlacksmithCrafting) != 0) labels.Add("制作");
            if ((toolCapabilities & ToolCapability.BlacksmithProcessing) != 0) labels.Add("加工");
            if ((toolCapabilities & ToolCapability.BlacksmithSocketing) != 0) labels.Add("镶嵌");
            if ((toolCapabilities & ToolCapability.BlacksmithEnchanting) != 0) labels.Add("附魔");
            if ((toolCapabilities & ToolCapability.BlacksmithDecoration) != 0) labels.Add("装饰");
            return string.Join("、", labels);
        }
    }

    public bool Supports(ToolCapability capability)
    {
        return IsTool && capability != ToolCapability.None &&
            (toolCapabilities & capability) == capability;
    }

    public string TypeLabel => type switch
    {
        ItemType.Mineral => "矿物",
        ItemType.Wood => "木材",
        ItemType.Metal => "金属",
        ItemType.Leather => "皮革",
        ItemType.Bone => "骨质",
        ItemType.MagicStone => "魔石",
        ItemType.Fur => "毛绒",
        ItemType.Blood => "血液",
        ItemType.Soul => "灵魂",
        ItemType.Cloth => "布料",
        ItemType.Food => "食物",
        ItemType.Potion => "药剂",
        ItemType.Tool => "工具",
        ItemType.BuildingMaterial => "建材",
        ItemType.Miscellaneous => "杂项",
        _ => type.ToString()
    };

    public string QualityLabel => quality switch
    {
        ItemQuality.Impure => "杂质",
        ItemQuality.Normal => "普通",
        ItemQuality.Fine => "优良",
        ItemQuality.Pure => "纯粹",
        ItemQuality.Perfect => "完美",
        _ => quality.ToString()
    };

    public GameItem CreateInstance()
    {
        return new GameItem(this);
    }
}

[Serializable]
public sealed class GameItem
{
    public string instanceId;
    public string definitionId;
    public string displayName;
    public ItemType type;
    public int rank;
    public ItemQuality quality;
    public int value;
    public bool isConsumable;
    public ToolCapability toolCapabilities;

    public string TypeLabel => type switch
    {
        ItemType.Mineral => "矿物",
        ItemType.Wood => "木材",
        ItemType.Metal => "金属",
        ItemType.Leather => "皮革",
        ItemType.Bone => "骨质",
        ItemType.MagicStone => "魔石",
        ItemType.Fur => "毛绒",
        ItemType.Blood => "血液",
        ItemType.Soul => "灵魂",
        ItemType.Cloth => "布料",
        ItemType.Food => "食物",
        ItemType.Potion => "药剂",
        ItemType.Tool => "工具",
        ItemType.BuildingMaterial => "建材",
        ItemType.Miscellaneous => "杂项",
        _ => type.ToString()
    };

    public bool IsTool => type == ItemType.Tool;
    public bool IsConsumableItem => !IsTool && isConsumable;

    public string ToolCapabilityLabel
    {
        get
        {
            if (!IsTool || toolCapabilities == ToolCapability.None) return "无";

            var labels = new List<string>();
            if ((toolCapabilities & ToolCapability.Building) != 0) labels.Add("建筑");
            if ((toolCapabilities & ToolCapability.ItemCrafting) != 0) labels.Add("物品");
            if ((toolCapabilities & ToolCapability.EquipmentCrafting) != 0) labels.Add("装备");
            if ((toolCapabilities & ToolCapability.BlacksmithForging) != 0) labels.Add("锻造");
            if ((toolCapabilities & ToolCapability.BlacksmithCrafting) != 0) labels.Add("制作");
            if ((toolCapabilities & ToolCapability.BlacksmithProcessing) != 0) labels.Add("加工");
            if ((toolCapabilities & ToolCapability.BlacksmithSocketing) != 0) labels.Add("镶嵌");
            if ((toolCapabilities & ToolCapability.BlacksmithEnchanting) != 0) labels.Add("附魔");
            if ((toolCapabilities & ToolCapability.BlacksmithDecoration) != 0) labels.Add("装饰");
            return string.Join("、", labels);
        }
    }

    public bool Supports(ToolCapability capability)
    {
        return IsTool && capability != ToolCapability.None &&
            (toolCapabilities & capability) == capability;
    }

    public string QualityLabel => quality switch
    {
        ItemQuality.Impure => "杂质",
        ItemQuality.Normal => "普通",
        ItemQuality.Fine => "优良",
        ItemQuality.Pure => "纯粹",
        ItemQuality.Perfect => "完美",
        _ => quality.ToString()
    };

    public GameItem(ItemDefinition definition)
    {
        instanceId = Guid.NewGuid().ToString("N");
        definitionId = definition.id;
        displayName = definition.displayName;
        type = definition.type;
        rank = definition.rank;
        quality = definition.quality;
        value = Mathf.Max(0, definition.value);
        isConsumable = definition.IsConsumableItem;
        toolCapabilities = definition.IsTool ? definition.toolCapabilities : ToolCapability.None;
    }

    public GameItem Copy()
    {
        return (GameItem)MemberwiseClone();
    }

    public void SetQuality(ItemQuality itemQuality)
    {
        quality = itemQuality;
        int baseValue = ItemRegistry.Find(definitionId)?.value ?? value;
        value = Mathf.Max(1, Mathf.RoundToInt(baseValue * QualityValueMultiplier(itemQuality)));
    }

    public static float QualityValueMultiplier(ItemQuality itemQuality)
    {
        return itemQuality switch
        {
            ItemQuality.Impure => 0.8f,
            ItemQuality.Normal => 1f,
            ItemQuality.Fine => 1.3f,
            ItemQuality.Pure => 1.6f,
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
            ItemType.Tool => new Color(0.55f, 0.43f, 0.25f),
            ItemType.BuildingMaterial => new Color(0.58f, 0.50f, 0.42f),
            _ => new Color(0.65f, 0.65f, 0.60f)
        };
    }
}

public static class ItemRegistry
{
    private static readonly List<ItemDefinition> definitions = new();

    static ItemRegistry()
    {
        Register(CreateHardwood());
        Register(CreateLeather());
        Register(CreateAnvil());
        Register(CreateWorkbench());
        Register(CreateConstructionTools());
        RegisterBlacksmithTools();
        RegisterCampMaterials();
    }

    private static void RegisterCampMaterials()
    {
        string[][] minerals =
        {
            new[] { "铁矿", "铜矿" }, new[] { "青铜矿", "锡矿" },
            new[] { "黑铁矿", "秘银矿" }, new[] { "精金矿", "月银矿" },
            new[] { "龙血铁", "星陨铁" }, new[] { "山之心", "寒霜精铁" },
            new[] { "永恒精金", "坍缩之核" }
        };
        string[][] woods =
        {
            new[] { "松木", "橡木" }, new[] { "桦木", "山毛榉木" },
            new[] { "白蜡木", "紫杉木" }, new[] { "黑檀木", "铁木" },
            new[] { "月桂木", "龙骨木" }, new[] { "精灵古木", "寒霜白木" },
            new[] { "时光古木", "不朽古木" }
        };
        string[] leather = { "生鞣兽皮", "夜狼毛皮", "白鹿软革", "岩熊厚革", "翼龙翼膜", "梦魇之革", "芬里尔之皮" };
        string[] bone = { "碎兽骨", "尖狼牙", "盘羊角", "龙鳞骨", "猛犸巨骨", "利维坦骸骨", "贝希摩斯之骨" };
        string[] magicStone = { "魔晶碎片", "元素石", "魔力结晶", "星辉魔石", "龙息魔石", "深渊魔石", "混沌魔石" };
        string[] fur = { "野鼬绒", "银狐绒", "霜隼羽", "雪狮鬃", "狮鹫羽", "梦魇鬃", "不死鸟羽" };
        string[] blood = { "兽血", "狼心血", "狮王之血", "龙血", "狮鹫之血", "海德拉之血", "泰坦之血" };
        string[] soul = { "荧火残灵", "林间低语", "幽蓝冷焰", "誓约余烬", "星坠之忆", "古龙之梦", "万象回响" };
        string[][] building =
        {
            new[] { "粗石", "黏土", "茅草" }, new[] { "灰岩", "硬砖", "木方" },
            new[] { "花岗岩", "方砖", "铁栓" }, new[] { "大理石", "琉璃瓦", "铁柱" },
            new[] { "黑曜石", "彩绘玻璃", "秘银柱" }, new[] { "龙鳞瓦", "奥术石", "精金柱" },
            new[] { "天界石", "星辉瓦", "永恒柱" }
        };

        for (int rank = 1; rank <= 7; rank++)
        {
            int value = 10 << (rank - 1);
            foreach (string name in minerals[rank - 1]) RegisterMaterial(name, ItemType.Mineral, rank, value);
            foreach (string name in woods[rank - 1]) RegisterMaterial(name, ItemType.Wood, rank, value);
            RegisterMaterial(leather[rank - 1], ItemType.Leather, rank, value);
            RegisterMaterial(bone[rank - 1], ItemType.Bone, rank, value);
            RegisterMaterial(magicStone[rank - 1], ItemType.MagicStone, rank, value);
            RegisterMaterial(fur[rank - 1], ItemType.Fur, rank, value);
            RegisterMaterial(blood[rank - 1], ItemType.Blood, rank, value);
            RegisterMaterial(soul[rank - 1], ItemType.Soul, rank, value);
            foreach (string name in building[rank - 1]) RegisterMaterial(name, ItemType.BuildingMaterial, rank, value);
        }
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
        if (definition.type == ItemType.Tool)
        {
            definition.isConsumable = false;
        }
        else
        {
            definition.toolCapabilities = ToolCapability.None;
        }
        definitions.Add(definition);
        return true;
    }

    public static ItemDefinition Find(string itemId)
    {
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

    private static ItemDefinition CreateIronOre()
    {
        return new ItemDefinition
        {
            id = "iron_ore_001",
            displayName = "铁矿",
            type = ItemType.Mineral,
            rank = 1,
            quality = ItemQuality.Normal,
            value = 10
        };
    }

    private static ItemDefinition CreateHardwood()
    {
        return new ItemDefinition
        {
            id = "hardwood_001",
            displayName = "硬木",
            type = ItemType.Wood,
            rank = 1,
            quality = ItemQuality.Normal,
            value = 8
        };
    }

    private static ItemDefinition CreateLeather()
    {
        return new ItemDefinition
        {
            id = "leather_001",
            displayName = "皮革",
            type = ItemType.Leather,
            rank = 1,
            quality = ItemQuality.Normal,
            value = 10
        };
    }

    private static ItemDefinition CreateAnvil()
    {
        return new ItemDefinition
        {
            id = "tool_anvil",
            displayName = "铁砧",
            type = ItemType.Tool,
            rank = 1,
            quality = ItemQuality.Normal,
            value = 80,
            isConsumable = false,
            toolCapabilities = ToolCapability.EquipmentCrafting
        };
    }

    private static ItemDefinition CreateWorkbench()
    {
        return new ItemDefinition
        {
            id = "tool_workbench",
            displayName = "工作台",
            type = ItemType.Tool,
            rank = 1,
            quality = ItemQuality.Normal,
            value = 60,
            isConsumable = false,
            toolCapabilities = ToolCapability.ItemCrafting | ToolCapability.EquipmentCrafting
        };
    }

    private static ItemDefinition CreateConstructionTools()
    {
        return new ItemDefinition
        {
            id = "tool_construction_kit",
            displayName = "建造工具",
            type = ItemType.Tool,
            rank = 1,
            quality = ItemQuality.Normal,
            value = 45,
            isConsumable = false,
            toolCapabilities = ToolCapability.Building | ToolCapability.ItemCrafting
        };
    }

    private static void RegisterBlacksmithTools()
    {
        string[][] names =
        {
            new[] { "炭火锻炉", "风箱铁砧", "高炉锻台", "白钢熔炉", "星铁天砧", "炎龙王炉", "诸界神锻台" },
            new[] { "木工案台", "手作工坊", "齿轮作台", "自动构装台", "奥术构装台", "万象造物座", "创生构型核心" },
            new[] { "手摇砂轮", "脚踏研磨机", "水力切割台", "晶刃精磨炉", "曜晶分解阵", "时序精炼仪", "原初物质熔炉" },
            new[] { "嵌石钳台", "铜爪宝石架", "银丝镶嵌台", "晶纹嵌界仪", "天穹宝石座", "虚空万嵌炉", "星核嵌界王座" },
            new[] { "符文书桌", "刻印石板", "魔力导引柱", "秘法灌注坛", "星界咏法台", "深渊魂契碑", "万法源初祭坛" },
            new[] { "木刻案台", "铜纹雕花架", "彩釉饰面台", "琉璃幻刻台", "王庭纹章炉", "时光雕界仪", "神迹万饰圣坛" }
        };
        ToolCapability[] capabilities =
        {
            ToolCapability.BlacksmithForging,
            ToolCapability.BlacksmithCrafting,
            ToolCapability.BlacksmithProcessing,
            ToolCapability.BlacksmithSocketing,
            ToolCapability.BlacksmithEnchanting,
            ToolCapability.BlacksmithDecoration
        };

        for (int function = 0; function < names.Length; function++)
        {
            for (int rank = 1; rank <= 7; rank++)
            {
                Register(new ItemDefinition
                {
                    id = $"tool_blacksmith_{function + 1}_{rank}",
                    displayName = names[function][rank - 1],
                    type = ItemType.Tool,
                    rank = rank,
                    quality = ItemQuality.Normal,
                    value = 100 << (rank - 1),
                    isConsumable = false,
                    toolCapabilities = capabilities[function]
                });
            }
        }
    }
}
