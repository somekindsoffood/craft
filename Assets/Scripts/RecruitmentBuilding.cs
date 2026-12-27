using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 建材需求：某种建材的 ID 与所需数量。
/// </summary>
[Serializable]
public sealed class BuildingMaterialRequirement
{
    public string materialId;
    public string displayName;
    public int amount;

    public BuildingMaterialRequirement(string id, string name, int requiredAmount)
    {
        materialId = id;
        displayName = name;
        amount = Mathf.Max(0, requiredAmount);
    }
}

/// <summary>
/// 装备需求：招募建筑建造时需要的装备类型（对应阶位）、品质与数量。
/// </summary>
[Serializable]
public sealed class BuildingEquipmentRequirement
{
    public string equipmentType;   // 装备类型名称，如"剑"
    public int rank;               // 装备阶位
    public int amount;

    public BuildingEquipmentRequirement(string type, int equipmentRank, int requiredAmount)
    {
        equipmentType = type;
        rank = Mathf.Max(1, equipmentRank);
        amount = Mathf.Max(0, requiredAmount);
    }
}

/// <summary>
/// 招募建筑定义：一个建筑对应一种可招募单位。
/// </summary>
[Serializable]
public sealed class RecruitmentBuildingDefinition
{
    public string id;
    public string buildingName;
    public string unitId;          // 招募的单位 ID
    public string unitDisplayName; // 招募的单位名称
    public SettlementRace race;
    public int rank;               // 建筑/单位位阶
    public int buildSkillLevel;    // 所需建造技能等级
    public string buildSkillName;  // 建造技能名称（对应建造节点）
    public List<BuildingMaterialRequirement> materials = new();
    public BuildingEquipmentRequirement equipment;
    public bool IsBuilt(RecruitmentBuildingSystem system)
    {
        return system != null && system.IsBuilt(id);
    }

    public bool CanBuild(RecruitmentBuildingSystem system)
    {
        return system != null && system.CanBuild(this);
    }
}

/// <summary>
/// 招募建筑系统：管理所有招募建筑定义，以及某城市已建造的建筑。
/// </summary>
public sealed class RecruitmentBuildingSystem
{
    private readonly HashSet<string> builtBuildings = new();
    private const int DaysPerWeek = 7;
    private int recruitmentWeek;
    private readonly Dictionary<string, int> playerRecruits = new();

    // 每个兵种独立记录上次支取日和当时缺额。旧档仅有本周已招数量。
    private static string LastDay(string id) => "day:" + id;
    private int Used(string id, int day, int daily)
    {
        if (!playerRecruits.TryGetValue(id, out int used)) return 0;
        int last = playerRecruits.TryGetValue(LastDay(id), out int stamp) ? stamp : recruitmentWeek * DaysPerWeek;
        used = Math.Min(used, Math.Min(last + 1, DaysPerWeek) * daily);
        int days = Math.Max(0, day - Math.Max(last, DaysPerWeek - 1));
        return Math.Max(0, used - Math.Min(DaysPerWeek, days) * daily);
    }

    public static int RecruitPercent(Standing standing) => standing switch
    {
        Standing.Respected => 100, Standing.Trusted => 75, Standing.Friendly => 50, _ => 25
    };

    // 军事传统 50 对应 100%，每点改变 0.5 个百分点。两项相乘后只对最终人数取整。
    public static decimal MilitaryPercent(int tradition) => 75m + Mathf.Clamp(tradition, 0, 100) * 0.5m;

    // 按城市记录玩家实际招走的人数。声望或领主变化时只重算上限。
    public (int remaining, int limit) PlayerQuota(GameUnit unit, Standing standing, int tradition, int day, bool regularArmy=false, bool barracks=false)
    {
        if (unit == null) return (0, 0);
        int limit = (int)Math.Ceiling(unit.maxFormationCount * RecruitPercent(standing)
            * MilitaryPercent(tradition) * (regularArmy ? 1.25m : 1m) * (barracks ? 1.15m : 1m) / 10000m);
        int stock = Math.Min(day+1, DaysPerWeek)*limit - Used(unit.id,day,limit);
        return (Math.Max(0, stock), DaysPerWeek*limit);
    }

    internal void RecordRecruitment(string unitId, int quantity, int day, int daily)
    {
        playerRecruits[unitId] = Used(unitId,day,daily)+quantity;
        playerRecruits[LastDay(unitId)] = day;
    }

    internal Dictionary<string, int> CaptureRecruits(int day) =>
        playerRecruits.Count > 0 ? new(playerRecruits) : null;

    internal void RestoreRecruits(Dictionary<string, int> saved, int day)
    {
        recruitmentWeek = day / DaysPerWeek;
        playerRecruits.Clear();
        if (saved != null)
            foreach (var pair in saved) playerRecruits[pair.Key] = pair.Value;
    }

    /// <summary>当前城市的种族。</summary>
    public SettlementRace CityRace { get; private set; }
    public RecruitmentBuildingDefinition Construction { get; private set; }
    public float FinishDay { get; private set; }
    public float Duration { get; private set; }

    // 城内招募建筑和城外工程各有一个施工位置。未竣工的建筑不会进入兵源池。
    public bool StartConstruction(RecruitmentBuildingDefinition definition, float day, int reduction = 0)
    {
        if (Construction != null || !CanBuild(definition)) return false;
        Construction = definition;
        Duration = CityProject.AdjustedDays(CityProject.DaysForRank(definition.rank), reduction);
        FinishDay = day + Duration;
        return true;
    }

    internal void RestoreConstruction(string id, float finish, float duration, float now)
    {
        var definition = RecruitmentBuildingRegistry.Find(id);
        // 旧档中的工程已经付款。只对新开工的建筑检查前置条件。
        if (duration <= 0 || Construction != null || definition == null ||
            definition.race != CityRace || IsBuilt(id)) return;
        Construction = definition;
        FinishDay = finish;
        Duration = duration;
        FinishConstruction(now);
    }

    public void FinishConstruction(float day)
    {
        if (Construction == null || day < FinishDay) return;
        ForceBuild(Construction.id);
        Construction = null;
        FinishDay = Duration = 0;
    }

    public RecruitmentBuildingSystem(SettlementRace race)
    {
        CityRace = race;
    }

    public bool IsBuilt(string buildingId)
    {
        return !string.IsNullOrEmpty(buildingId) && builtBuildings.Contains(buildingId);
    }

    public bool Build(string buildingId, InventorySystem inventory, GameCharacter character, float day, int reduction)
    {
        RecruitmentBuildingDefinition definition = RecruitmentBuildingRegistry.Find(buildingId);
        if (definition == null || IsBuilt(buildingId)) return false;
        if (!CanBuild(definition, inventory, character)) return false;

        // 消耗建材
        foreach (BuildingMaterialRequirement material in definition.materials)
        {
            if (!inventory.TryConsumeItem(material.materialId, material.amount))
            {
                return false;
            }
        }

        return StartConstruction(definition, day, reduction);
    }

    /// <summary>直接建造（不消耗建材，用于城市初始建筑）。</summary>
    public void ForceBuild(string buildingId)
    {
        RecruitmentBuildingDefinition definition = RecruitmentBuildingRegistry.Find(buildingId);
        if (definition == null || definition.race != CityRace || IsBuilt(buildingId)) return;
        builtBuildings.Add(buildingId);
    }

    public const int RequiredPreviousRank = 2;

    public int BuiltAtRank(int rank)
    {
        int count = 0;
        var definitions = RecruitmentBuildingRegistry.Definitions;
        for (int i = 0; i < definitions.Count; i++)
        {
            var building = definitions[i];
            if (building.rank == rank && building.race == CityRace && IsBuilt(building.id)) count++;
        }
        return count;
    }

    public bool RankUnlocked(int rank)
    {
        return rank == 1 || (rank > 1 && BuiltAtRank(rank - 1) >= RequiredPreviousRank);
    }

    public bool CanBuild(RecruitmentBuildingDefinition definition)
    {
        return definition != null && definition.race == CityRace && !IsBuilt(definition.id)
            && Construction?.id != definition.id && RankUnlocked(definition.rank);
    }

    public bool CanBuild(RecruitmentBuildingDefinition definition, InventorySystem inventory,
        GameCharacter character)
    {
        if (Construction != null || !CanBuild(definition) || inventory == null || character == null || !character.CanWork)
        {
            return false;
        }

        // 检查建造技能等级
        if (definition.buildSkillLevel > 0)
        {
            string buildSkillId = BuildSkillId(definition.buildSkillLevel);
            if (character.GetSkillLevel(buildSkillId, SkillType.Production) <= 0)
            {
                return false;
            }
        }

        // 检查建材
        foreach (BuildingMaterialRequirement material in definition.materials)
        {
            if (!inventory.HasConsumableItem(material.materialId, material.amount))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// 建造技能节点 ID：1级为 production_construction，
    /// 2-7级为 production_construction_construction_{N}。
    /// </summary>
    public static string BuildSkillId(int level)
    {
        if (level <= 1) return "production_construction";
        return $"production_construction_construction_{level}";
    }
}

public static class RecruitmentBuildingRegistry
{
    private static readonly List<RecruitmentBuildingDefinition> definitions = new();

    static RecruitmentBuildingRegistry()
    {
        RegisterHumanBuildings();
        RegisterElfBuildings();
        RegisterDwarfBuildings();
    }

    public static IReadOnlyList<RecruitmentBuildingDefinition> Definitions => definitions;

    public static bool Register(RecruitmentBuildingDefinition definition)
    {
        if (definition == null || string.IsNullOrWhiteSpace(definition.id)) return false;
        foreach (RecruitmentBuildingDefinition existing in definitions)
        {
            if (existing.id == definition.id) return false;
        }
        definitions.Add(definition);
        return true;
    }

    public static RecruitmentBuildingDefinition Find(string buildingId)
    {
        foreach (RecruitmentBuildingDefinition definition in definitions)
        {
            if (definition.id == buildingId) return definition;
        }
        return null;
    }

    public static List<RecruitmentBuildingDefinition> FindByRace(SettlementRace race)
    {
        var result = new List<RecruitmentBuildingDefinition>();
        foreach (RecruitmentBuildingDefinition definition in definitions)
        {
            if (definition.race == race) result.Add(definition);
        }
        return result;
    }

    private static void RegisterBuilding(SettlementRace race, int rank, string buildingName,
        string unitId, string unitDisplayName,
        (string matId, string matName, int amount)[] materials,
        string equipType, int equipAmount)
    {
        var definition = new RecruitmentBuildingDefinition
        {
            id = $"building_{race.ToString().ToLowerInvariant()}_{rank}_{unitId}",
            buildingName = buildingName,
            unitId = unitId,
            unitDisplayName = unitDisplayName,
            race = race,
            rank = rank,
            buildSkillLevel = rank,
            buildSkillName = BuildSkillName(rank),
            equipment = new BuildingEquipmentRequirement(equipType, rank, equipAmount)
        };
        foreach ((string matId, string matName, int amount) in materials)
        {
            definition.materials.Add(new BuildingMaterialRequirement(matId, matName, amount));
        }
        Register(definition);
    }

    private static string BuildSkillName(int rank)
    {
        return rank switch
        {
            1 => "洞穴居所",
            2 => "树屋村落",
            3 => "砖石城市",
            4 => "钢铁要塞",
            5 => "宏伟都市",
            6 => "恢宏圣地",
            7 => "地上天国",
            _ => $"建造 {rank} 级"
        };
    }

    // ==================== 人类 ====================
    private static void RegisterHumanBuildings()
    {
        RegisterBuilding(SettlementRace.Human, 1, "民兵营", "human_militia", "武装民兵",
            new[] { ("bm_crude_stone", "粗石", 5), ("bm_clay", "黏土", 5) }, "剑", 14);
        RegisterBuilding(SettlementRace.Human, 1, "散兵营地", "human_skirmisher", "游猎散兵",
            new[] { ("bm_crude_stone", "粗石", 4), ("bm_thatch", "茅草", 6) }, "手套", 14);
        RegisterBuilding(SettlementRace.Human, 1, "黑帮窝点", "human_thug", "黑帮打手",
            new[] { ("bm_clay", "黏土", 6), ("bm_thatch", "茅草", 4) }, "手套", 14);

        RegisterBuilding(SettlementRace.Human, 2, "卫戍哨所", "guard_001", "护卫",
            new[] { ("bm_gray_stone", "灰岩", 3), ("bm_brick", "硬砖", 7), ("bm_crude_stone", "粗石", 8), ("bm_clay", "黏土", 12) }, "长矛", 12);
        RegisterBuilding(SettlementRace.Human, 2, "靶场", "archer_001", "弓箭手",
            new[] { ("bm_gray_stone", "灰岩", 7), ("bm_wood_beam", "木方", 3), ("bm_crude_stone", "粗石", 12), ("bm_thatch", "茅草", 8) }, "弓", 12);
        RegisterBuilding(SettlementRace.Human, 2, "军团兵营", "human_legion_infantry", "军团步兵",
            new[] { ("bm_brick", "硬砖", 5), ("bm_wood_beam", "木方", 5), ("bm_clay", "黏土", 10), ("bm_thatch", "茅草", 10) }, "剑", 12);

        RegisterBuilding(SettlementRace.Human, 3, "方阵军械库", "human_pikeman", "长枪方阵",
            new[] { ("bm_granite", "花岗岩", 4), ("bm_square_brick", "方砖", 6), ("bm_gray_stone", "灰岩", 9), ("bm_brick", "硬砖", 11) }, "长矛", 10);
        RegisterBuilding(SettlementRace.Human, 3, "游骑营", "human_ranger", "游骑兵",
            new[] { ("bm_granite", "花岗岩", 6), ("bm_iron_bolt", "铁栓", 4), ("bm_gray_stone", "灰岩", 11), ("bm_wood_beam", "木方", 9) }, "弓", 10);
        RegisterBuilding(SettlementRace.Human, 3, "火枪工坊", "human_musketeer", "火枪手",
            new[] { ("bm_square_brick", "方砖", 3), ("bm_iron_bolt", "铁栓", 7), ("bm_brick", "硬砖", 8), ("bm_wood_beam", "木方", 12) }, "火枪", 10);

        RegisterBuilding(SettlementRace.Human, 4, "圣战军堡", "human_crusader", "十字军",
            new[] { ("bm_marble", "大理石", 7), ("bm_glazed_tile", "琉璃瓦", 3), ("bm_granite", "花岗岩", 12), ("bm_square_brick", "方砖", 8) }, "剑", 8);
        RegisterBuilding(SettlementRace.Human, 4, "攻城工坊", "human_catapult", "投石车",
            new[] { ("bm_marble", "大理石", 5), ("bm_iron_pillar", "铁柱", 5), ("bm_granite", "花岗岩", 10), ("bm_iron_bolt", "铁栓", 10) }, "大炮", 8);
        RegisterBuilding(SettlementRace.Human, 4, "狮鹫巢穴", "human_royal_griffin", "皇家狮鹫",
            new[] { ("bm_glazed_tile", "琉璃瓦", 4), ("bm_iron_pillar", "铁柱", 6), ("bm_square_brick", "方砖", 9), ("bm_iron_bolt", "铁栓", 11) }, "战锤", 8);

        RegisterBuilding(SettlementRace.Human, 5, "圣堂祈祷所", "human_priest", "神圣祭司",
            new[] { ("bm_obsidian", "黑曜石", 6), ("bm_stained_glass", "彩绘玻璃", 4), ("bm_marble", "大理石", 11), ("bm_glazed_tile", "琉璃瓦", 9) }, "法杖", 6);
        RegisterBuilding(SettlementRace.Human, 5, "魔剑学院", "human_spellblade", "魔剑士",
            new[] { ("bm_obsidian", "黑曜石", 3), ("bm_mithril_pillar", "秘银柱", 7), ("bm_marble", "大理石", 8), ("bm_iron_pillar", "铁柱", 12) }, "剑", 6);
        RegisterBuilding(SettlementRace.Human, 5, "暗影行会", "human_shadow_assassin", "暗影刺客",
            new[] { ("bm_stained_glass", "彩绘玻璃", 7), ("bm_mithril_pillar", "秘银柱", 3), ("bm_glazed_tile", "琉璃瓦", 12), ("bm_iron_pillar", "铁柱", 8) }, "匕首", 6);

        RegisterBuilding(SettlementRace.Human, 6, "大教堂", "human_templar_knight", "圣殿骑士",
            new[] { ("bm_dragon_scale_tile", "龙鳞瓦", 5), ("bm_arcane_stone", "奥术石", 5), ("bm_obsidian", "黑曜石", 10), ("bm_stained_glass", "彩绘玻璃", 10) }, "剑", 4);
        RegisterBuilding(SettlementRace.Human, 6, "奥术炮台", "human_artillery_mage", "魔法炮兵",
            new[] { ("bm_dragon_scale_tile", "龙鳞瓦", 4), ("bm_adamant_pillar", "精金柱", 6), ("bm_obsidian", "黑曜石", 9), ("bm_mithril_pillar", "秘银柱", 11) }, "大炮", 4);
        RegisterBuilding(SettlementRace.Human, 6, "冠军竞技场", "human_champion_swordsman", "冠军剑士",
            new[] { ("bm_arcane_stone", "奥术石", 3), ("bm_adamant_pillar", "精金柱", 7), ("bm_stained_glass", "彩绘玻璃", 8), ("bm_mithril_pillar", "秘银柱", 12) }, "剑", 4);

        RegisterBuilding(SettlementRace.Human, 7, "天启圣所", "human_battle_angel", "战斗天使",
            new[] { ("bm_celestial_stone", "天界石", 5), ("bm_starlight_tile", "星辉瓦", 5), ("bm_dragon_scale_tile", "龙鳞瓦", 10), ("bm_arcane_stone", "奥术石", 10) }, "剑", 2);
        RegisterBuilding(SettlementRace.Human, 7, "秘法图书馆", "human_arcane_guardian", "秘法守护者",
            new[] { ("bm_celestial_stone", "天界石", 4), ("bm_eternal_pillar", "永恒柱", 6), ("bm_dragon_scale_tile", "龙鳞瓦", 9), ("bm_adamant_pillar", "精金柱", 11) }, "法杖", 2);
        RegisterBuilding(SettlementRace.Human, 7, "龙骑士殿堂", "human_dragon_knight", "龙骑士",
            new[] { ("bm_starlight_tile", "星辉瓦", 3), ("bm_eternal_pillar", "永恒柱", 7), ("bm_arcane_stone", "奥术石", 8), ("bm_adamant_pillar", "精金柱", 12) }, "剑", 2);
    }

    // ==================== 精灵 ====================
    private static void RegisterElfBuildings()
    {
        RegisterBuilding(SettlementRace.Elf, 1, "哨兵林地", "elf_scout", "精灵斥候",
            new[] { ("bm_crude_stone", "粗石", 5), ("bm_clay", "黏土", 5) }, "匕首", 14);
        RegisterBuilding(SettlementRace.Elf, 1, "妖精花园", "elf_sprite", "小精灵",
            new[] { ("bm_crude_stone", "粗石", 4), ("bm_thatch", "茅草", 6) }, "强化石", 14);
        RegisterBuilding(SettlementRace.Elf, 1, "妖精舞池", "elf_fairy", "妖精少女",
            new[] { ("bm_clay", "黏土", 6), ("bm_thatch", "茅草", 4) }, "手套", 14);

        RegisterBuilding(SettlementRace.Elf, 2, "猎手营地", "elf_young_warrior", "精灵青年战士",
            new[] { ("bm_gray_stone", "灰岩", 3), ("bm_brick", "硬砖", 7), ("bm_crude_stone", "粗石", 8), ("bm_clay", "黏土", 12) }, "弓", 12);
        RegisterBuilding(SettlementRace.Elf, 2, "狼穴", "elf_forest_wolf", "森林狼",
            new[] { ("bm_gray_stone", "灰岩", 7), ("bm_wood_beam", "木方", 3), ("bm_crude_stone", "粗石", 12), ("bm_thatch", "茅草", 8) }, "战兽爪牙", 12);
        RegisterBuilding(SettlementRace.Elf, 2, "魅惑树屋", "elf_charm_witch", "魅惑魔女",
            new[] { ("bm_brick", "硬砖", 5), ("bm_wood_beam", "木方", 5), ("bm_clay", "黏土", 10), ("bm_thatch", "茅草", 10) }, "长矛", 12);

        RegisterBuilding(SettlementRace.Elf, 3, "半人马营地", "elf_centaur", "半人马战士",
            new[] { ("bm_granite", "花岗岩", 4), ("bm_square_brick", "方砖", 6), ("bm_gray_stone", "灰岩", 9), ("bm_brick", "硬砖", 11) }, "战斧", 10);
        RegisterBuilding(SettlementRace.Elf, 3, "巡林者营地", "elf_warrior", "精灵战士",
            new[] { ("bm_granite", "花岗岩", 6), ("bm_iron_bolt", "铁栓", 4), ("bm_gray_stone", "灰岩", 11), ("bm_wood_beam", "木方", 9) }, "弓", 10);
        RegisterBuilding(SettlementRace.Elf, 3, "猎手小屋", "elf_huntress", "女猎手",
            new[] { ("bm_square_brick", "方砖", 3), ("bm_iron_bolt", "铁栓", 7), ("bm_brick", "硬砖", 8), ("bm_wood_beam", "木方", 12) }, "头盔", 10);

        RegisterBuilding(SettlementRace.Elf, 4, "古树之林", "elf_treant", "树精卫士",
            new[] { ("bm_marble", "大理石", 7), ("bm_glazed_tile", "琉璃瓦", 3), ("bm_granite", "花岗岩", 12), ("bm_square_brick", "方砖", 8) }, "护手", 8);
        RegisterBuilding(SettlementRace.Elf, 4, "渡鸦巢穴", "elf_raven_prophet", "渡鸦先知",
            new[] { ("bm_marble", "大理石", 5), ("bm_iron_pillar", "铁柱", 5), ("bm_granite", "花岗岩", 10), ("bm_iron_bolt", "铁栓", 10) }, "法杖", 8);
        RegisterBuilding(SettlementRace.Elf, 4, "自然圣林", "elf_nature_spirit", "自然之灵",
            new[] { ("bm_glazed_tile", "琉璃瓦", 4), ("bm_iron_pillar", "铁柱", 6), ("bm_square_brick", "方砖", 9), ("bm_iron_bolt", "铁栓", 11) }, "战兽爪牙", 8);

        RegisterBuilding(SettlementRace.Elf, 5, "战舞殿堂", "elf_war_dancer", "精灵战舞者",
            new[] { ("bm_obsidian", "黑曜石", 6), ("bm_stained_glass", "彩绘玻璃", 4), ("bm_marble", "大理石", 11), ("bm_glazed_tile", "琉璃瓦", 9) }, "剑", 6);
        RegisterBuilding(SettlementRace.Elf, 5, "元素祭坛", "elf_elementalist", "元素融合者",
            new[] { ("bm_obsidian", "黑曜石", 3), ("bm_mithril_pillar", "秘银柱", 7), ("bm_marble", "大理石", 8), ("bm_iron_pillar", "铁柱", 12) }, "战斧", 6);
        RegisterBuilding(SettlementRace.Elf, 5, "巨鹿林场", "elf_stag_knight", "巨鹿骑士",
            new[] { ("bm_stained_glass", "彩绘玻璃", 7), ("bm_mithril_pillar", "秘银柱", 3), ("bm_glazed_tile", "琉璃瓦", 12), ("bm_iron_pillar", "铁柱", 8) }, "长矛", 6);

        RegisterBuilding(SettlementRace.Elf, 6, "远古祭坛", "elf_mountain_giant", "山岭巨人",
            new[] { ("bm_dragon_scale_tile", "龙鳞瓦", 5), ("bm_arcane_stone", "奥术石", 5), ("bm_obsidian", "黑曜石", 10), ("bm_stained_glass", "彩绘玻璃", 10) }, "战锤", 4);
        RegisterBuilding(SettlementRace.Elf, 6, "风之圣殿", "elf_wind_guardian", "逐风守护者",
            new[] { ("bm_dragon_scale_tile", "龙鳞瓦", 4), ("bm_adamant_pillar", "精金柱", 6), ("bm_obsidian", "黑曜石", 9), ("bm_mithril_pillar", "秘银柱", 11) }, "剑", 4);
        RegisterBuilding(SettlementRace.Elf, 6, "独角兽林地", "elf_unicorn", "独角神兽",
            new[] { ("bm_arcane_stone", "奥术石", 3), ("bm_adamant_pillar", "精金柱", 7), ("bm_stained_glass", "彩绘玻璃", 8), ("bm_mithril_pillar", "秘银柱", 12) }, "战兽爪牙", 4);

        RegisterBuilding(SettlementRace.Elf, 7, "月神殿", "elf_ancient_treant", "远古树灵",
            new[] { ("bm_celestial_stone", "天界石", 5), ("bm_starlight_tile", "星辉瓦", 5), ("bm_dragon_scale_tile", "龙鳞瓦", 10), ("bm_arcane_stone", "奥术石", 10) }, "战锤", 2);
        RegisterBuilding(SettlementRace.Elf, 7, "月龙巢穴", "elf_moon_dragon", "月龙",
            new[] { ("bm_celestial_stone", "天界石", 4), ("bm_eternal_pillar", "永恒柱", 6), ("bm_dragon_scale_tile", "龙鳞瓦", 9), ("bm_adamant_pillar", "精金柱", 11) }, "战兽爪牙", 2);
        RegisterBuilding(SettlementRace.Elf, 7, "梦境圣所", "elf_dream_guardian", "梦境守护者",
            new[] { ("bm_starlight_tile", "星辉瓦", 3), ("bm_eternal_pillar", "永恒柱", 7), ("bm_arcane_stone", "奥术石", 8), ("bm_adamant_pillar", "精金柱", 12) }, "法杖", 2);
    }

    // ==================== 矮人 ====================
    private static void RegisterDwarfBuildings()
    {
        RegisterBuilding(SettlementRace.Dwarf, 1, "矿工棚屋", "dwarf_miner", "矮人矿工",
            new[] { ("bm_crude_stone", "粗石", 5), ("bm_clay", "黏土", 5) }, "战斧", 14);
        RegisterBuilding(SettlementRace.Dwarf, 1, "机械探测站", "dwarf_probe_robot", "探矿机器人",
            new[] { ("bm_crude_stone", "粗石", 4), ("bm_thatch", "茅草", 6) }, "护手", 14);
        RegisterBuilding(SettlementRace.Dwarf, 1, "猎犬舍", "dwarf_hound", "狩猎狗狗",
            new[] { ("bm_clay", "黏土", 6), ("bm_thatch", "茅草", 4) }, "战兽爪牙", 14);

        RegisterBuilding(SettlementRace.Dwarf, 2, "战士工坊", "dwarf_warrior", "矮人战士",
            new[] { ("bm_gray_stone", "灰岩", 3), ("bm_brick", "硬砖", 7), ("bm_crude_stone", "粗石", 8), ("bm_clay", "黏土", 12) }, "战斧", 12);
        RegisterBuilding(SettlementRace.Dwarf, 2, "火力测试场", "dwarf_gunner", "矮人火力专家",
            new[] { ("bm_gray_stone", "灰岩", 7), ("bm_wood_beam", "木方", 3), ("bm_crude_stone", "粗石", 12), ("bm_thatch", "茅草", 8) }, "弩", 12);
        RegisterBuilding(SettlementRace.Dwarf, 2, "矿车工厂", "dwarf_mine_cart", "矮人战斗矿车",
            new[] { ("bm_brick", "硬砖", 5), ("bm_wood_beam", "木方", 5), ("bm_clay", "黏土", 10), ("bm_thatch", "茅草", 10) }, "长矛", 12);

        RegisterBuilding(SettlementRace.Dwarf, 3, "机械车间", "dwarf_spider", "机器八爪蜘蛛",
            new[] { ("bm_granite", "花岗岩", 4), ("bm_square_brick", "方砖", 6), ("bm_gray_stone", "灰岩", 9), ("bm_brick", "硬砖", 11) }, "火枪", 10);
        RegisterBuilding(SettlementRace.Dwarf, 3, "加农炮台", "dwarf_cannon", "矮人加农炮",
            new[] { ("bm_granite", "花岗岩", 6), ("bm_iron_bolt", "铁栓", 4), ("bm_gray_stone", "灰岩", 11), ("bm_wood_beam", "木方", 9) }, "大炮", 10);
        RegisterBuilding(SettlementRace.Dwarf, 3, "气球港", "dwarf_balloon", "飞天热气球",
            new[] { ("bm_square_brick", "方砖", 3), ("bm_iron_bolt", "铁栓", 7), ("bm_brick", "硬砖", 8), ("bm_wood_beam", "木方", 12) }, "帽子", 10);

        RegisterBuilding(SettlementRace.Dwarf, 4, "长须大厅", "dwarf_longbeard", "矮人长须战士",
            new[] { ("bm_marble", "大理石", 7), ("bm_glazed_tile", "琉璃瓦", 3), ("bm_granite", "花岗岩", 12), ("bm_square_brick", "方砖", 8) }, "战斧", 8);
        RegisterBuilding(SettlementRace.Dwarf, 4, "爆破工场", "dwarf_demolitionist", "矮人爆破大师",
            new[] { ("bm_marble", "大理石", 5), ("bm_iron_pillar", "铁柱", 5), ("bm_granite", "花岗岩", 10), ("bm_iron_bolt", "铁栓", 10) }, "大炮", 8);
        RegisterBuilding(SettlementRace.Dwarf, 4, "符文工坊", "dwarf_rune_warrior", "矮人符文战士",
            new[] { ("bm_glazed_tile", "琉璃瓦", 4), ("bm_iron_pillar", "铁柱", 6), ("bm_square_brick", "方砖", 9), ("bm_iron_bolt", "铁栓", 11) }, "剑", 8);

        RegisterBuilding(SettlementRace.Dwarf, 5, "巨人屠宰场", "dwarf_giant_butcher", "巨人屠夫",
            new[] { ("bm_obsidian", "黑曜石", 6), ("bm_stained_glass", "彩绘玻璃", 4), ("bm_marble", "大理石", 11), ("bm_glazed_tile", "琉璃瓦", 9) }, "战斧", 6);
        RegisterBuilding(SettlementRace.Dwarf, 5, "烟花工厂", "dwarf_firework", "矮人烟花炮",
            new[] { ("bm_obsidian", "黑曜石", 3), ("bm_mithril_pillar", "秘银柱", 7), ("bm_marble", "大理石", 8), ("bm_iron_pillar", "铁柱", 12) }, "大炮", 6);
        RegisterBuilding(SettlementRace.Dwarf, 5, "纳米维修站", "dwarf_nanobot", "修理纳米机器人",
            new[] { ("bm_stained_glass", "彩绘玻璃", 7), ("bm_mithril_pillar", "秘银柱", 3), ("bm_glazed_tile", "琉璃瓦", 12), ("bm_iron_pillar", "铁柱", 8) }, "战兽爪牙", 6);

        RegisterBuilding(SettlementRace.Dwarf, 6, "蒸汽机库", "dwarf_steam_tank", "蒸汽坦克",
            new[] { ("bm_dragon_scale_tile", "龙鳞瓦", 5), ("bm_arcane_stone", "奥术石", 5), ("bm_obsidian", "黑曜石", 10), ("bm_stained_glass", "彩绘玻璃", 10) }, "大炮", 4);
        RegisterBuilding(SettlementRace.Dwarf, 6, "铸锤大厅", "dwarf_hammerer", "矮人铸锤者",
            new[] { ("bm_dragon_scale_tile", "龙鳞瓦", 4), ("bm_adamant_pillar", "精金柱", 6), ("bm_obsidian", "黑曜石", 9), ("bm_mithril_pillar", "秘银柱", 11) }, "战锤", 4);
        RegisterBuilding(SettlementRace.Dwarf, 6, "钢羊牧场", "dwarf_steel_ram", "矮人钢羊骑兵",
            new[] { ("bm_arcane_stone", "奥术石", 3), ("bm_adamant_pillar", "精金柱", 7), ("bm_stained_glass", "彩绘玻璃", 8), ("bm_mithril_pillar", "秘银柱", 12) }, "战锤", 4);

        RegisterBuilding(SettlementRace.Dwarf, 7, "空艇码头", "dwarf_airship", "雷霆空艇",
            new[] { ("bm_celestial_stone", "天界石", 5), ("bm_starlight_tile", "星辉瓦", 5), ("bm_dragon_scale_tile", "龙鳞瓦", 10), ("bm_arcane_stone", "奥术石", 10) }, "大炮", 2);
        RegisterBuilding(SettlementRace.Dwarf, 7, "炼金实验室", "dwarf_alchemy_giant", "混沌炼金巨怪",
            new[] { ("bm_celestial_stone", "天界石", 4), ("bm_eternal_pillar", "永恒柱", 6), ("bm_dragon_scale_tile", "龙鳞瓦", 9), ("bm_adamant_pillar", "精金柱", 11) }, "剑", 2);
        RegisterBuilding(SettlementRace.Dwarf, 7, "战争熔炉", "dwarf_war_mountain", "战争山脉",
            new[] { ("bm_starlight_tile", "星辉瓦", 3), ("bm_eternal_pillar", "永恒柱", 7), ("bm_arcane_stone", "奥术石", 8), ("bm_adamant_pillar", "精金柱", 12) }, "大炮", 2);
    }
}
