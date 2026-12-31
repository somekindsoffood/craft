using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class RecruitmentBuildingDefinition
{
    public string id;
    public string buildingName;
    public string unitId;          // 招募的单位 ID
    public string unitDisplayName; // 招募的单位名称
    public SettlementRace race;
    public int rank;               // 建筑/单位位阶
    public int GoldCost => 3 * EconomyRules.RewardValue(rank);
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

    public bool Build(RecruitmentBuildingDefinition definition, ref int gold, float day, int reduction)
    {
        if (!CanBuild(definition) || gold < definition.GoldCost || !StartConstruction(definition, day, reduction))
            return false;
        gold -= definition.GoldCost;
        return true;
    }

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
        string unitId, string unitDisplayName)
    {
        var definition = new RecruitmentBuildingDefinition
        {
            id = $"building_{race.ToString().ToLowerInvariant()}_{rank}_{unitId}",
            buildingName = buildingName,
            unitId = unitId,
            unitDisplayName = unitDisplayName,
            race = race,
            rank = rank,
        };
        Register(definition);
    }

    private static void RegisterHumanBuildings()
    {
        RegisterBuilding(SettlementRace.Human, 1, "民兵营", "human_militia", "武装民兵");
        RegisterBuilding(SettlementRace.Human, 1, "散兵营地", "human_skirmisher", "游猎散兵");
        RegisterBuilding(SettlementRace.Human, 1, "黑帮窝点", "human_thug", "黑帮打手");

        RegisterBuilding(SettlementRace.Human, 2, "卫戍哨所", "guard_001", "护卫");
        RegisterBuilding(SettlementRace.Human, 2, "靶场", "archer_001", "弓箭手");
        RegisterBuilding(SettlementRace.Human, 2, "军团兵营", "human_legion_infantry", "军团步兵");

        RegisterBuilding(SettlementRace.Human, 3, "方阵军械库", "human_pikeman", "长枪方阵");
        RegisterBuilding(SettlementRace.Human, 3, "游骑营", "human_ranger", "游骑兵");
        RegisterBuilding(SettlementRace.Human, 3, "火枪工坊", "human_musketeer", "火枪手");

        RegisterBuilding(SettlementRace.Human, 4, "圣战军堡", "human_crusader", "十字军");
        RegisterBuilding(SettlementRace.Human, 4, "攻城工坊", "human_catapult", "投石车");
        RegisterBuilding(SettlementRace.Human, 4, "狮鹫巢穴", "human_royal_griffin", "皇家狮鹫");

        RegisterBuilding(SettlementRace.Human, 5, "圣堂祈祷所", "human_priest", "神圣祭司");
        RegisterBuilding(SettlementRace.Human, 5, "魔剑学院", "human_spellblade", "魔剑士");
        RegisterBuilding(SettlementRace.Human, 5, "暗影行会", "human_shadow_assassin", "暗影刺客");

        RegisterBuilding(SettlementRace.Human, 6, "大教堂", "human_templar_knight", "圣殿骑士");
        RegisterBuilding(SettlementRace.Human, 6, "奥术炮台", "human_artillery_mage", "魔法炮兵");
        RegisterBuilding(SettlementRace.Human, 6, "冠军竞技场", "human_champion_swordsman", "冠军剑士");

        RegisterBuilding(SettlementRace.Human, 7, "天启圣所", "human_battle_angel", "战斗天使");
        RegisterBuilding(SettlementRace.Human, 7, "秘法图书馆", "human_arcane_guardian", "秘法守护者");
        RegisterBuilding(SettlementRace.Human, 7, "龙骑士殿堂", "human_dragon_knight", "龙骑士");
    }

    // ==================== 精灵 ====================
    private static void RegisterElfBuildings()
    {
        RegisterBuilding(SettlementRace.Elf, 1, "哨兵林地", "elf_scout", "精灵斥候");
        RegisterBuilding(SettlementRace.Elf, 1, "妖精花园", "elf_sprite", "小精灵");
        RegisterBuilding(SettlementRace.Elf, 1, "妖精舞池", "elf_fairy", "妖精少女");

        RegisterBuilding(SettlementRace.Elf, 2, "猎手营地", "elf_young_warrior", "精灵青年战士");
        RegisterBuilding(SettlementRace.Elf, 2, "狼穴", "elf_forest_wolf", "森林狼");
        RegisterBuilding(SettlementRace.Elf, 2, "魅惑树屋", "elf_charm_witch", "魅惑魔女");

        RegisterBuilding(SettlementRace.Elf, 3, "半人马营地", "elf_centaur", "半人马战士");
        RegisterBuilding(SettlementRace.Elf, 3, "巡林者营地", "elf_warrior", "精灵战士");
        RegisterBuilding(SettlementRace.Elf, 3, "猎手小屋", "elf_huntress", "女猎手");

        RegisterBuilding(SettlementRace.Elf, 4, "古树之林", "elf_treant", "树精卫士");
        RegisterBuilding(SettlementRace.Elf, 4, "渡鸦巢穴", "elf_raven_prophet", "渡鸦先知");
        RegisterBuilding(SettlementRace.Elf, 4, "自然圣林", "elf_nature_spirit", "自然之灵");

        RegisterBuilding(SettlementRace.Elf, 5, "战舞殿堂", "elf_war_dancer", "精灵战舞者");
        RegisterBuilding(SettlementRace.Elf, 5, "元素祭坛", "elf_elementalist", "元素融合者");
        RegisterBuilding(SettlementRace.Elf, 5, "巨鹿林场", "elf_stag_knight", "巨鹿骑士");

        RegisterBuilding(SettlementRace.Elf, 6, "远古祭坛", "elf_mountain_giant", "山岭巨人");
        RegisterBuilding(SettlementRace.Elf, 6, "风之圣殿", "elf_wind_guardian", "逐风守护者");
        RegisterBuilding(SettlementRace.Elf, 6, "独角兽林地", "elf_unicorn", "独角神兽");

        RegisterBuilding(SettlementRace.Elf, 7, "月神殿", "elf_ancient_treant", "远古树灵");
        RegisterBuilding(SettlementRace.Elf, 7, "月龙巢穴", "elf_moon_dragon", "月龙");
        RegisterBuilding(SettlementRace.Elf, 7, "梦境圣所", "elf_dream_guardian", "梦境守护者");
    }

    // ==================== 矮人 ====================
    private static void RegisterDwarfBuildings()
    {
        RegisterBuilding(SettlementRace.Dwarf, 1, "矿工棚屋", "dwarf_miner", "矮人矿工");
        RegisterBuilding(SettlementRace.Dwarf, 1, "机械探测站", "dwarf_probe_robot", "探矿机器人");
        RegisterBuilding(SettlementRace.Dwarf, 1, "猎犬舍", "dwarf_hound", "狩猎狗狗");

        RegisterBuilding(SettlementRace.Dwarf, 2, "战士工坊", "dwarf_warrior", "矮人战士");
        RegisterBuilding(SettlementRace.Dwarf, 2, "火力测试场", "dwarf_gunner", "矮人火力专家");
        RegisterBuilding(SettlementRace.Dwarf, 2, "矿车工厂", "dwarf_mine_cart", "矮人战斗矿车");

        RegisterBuilding(SettlementRace.Dwarf, 3, "机械车间", "dwarf_spider", "机器八爪蜘蛛");
        RegisterBuilding(SettlementRace.Dwarf, 3, "加农炮台", "dwarf_cannon", "矮人加农炮");
        RegisterBuilding(SettlementRace.Dwarf, 3, "气球港", "dwarf_balloon", "飞天热气球");

        RegisterBuilding(SettlementRace.Dwarf, 4, "长须大厅", "dwarf_longbeard", "矮人长须战士");
        RegisterBuilding(SettlementRace.Dwarf, 4, "爆破工场", "dwarf_demolitionist", "矮人爆破大师");
        RegisterBuilding(SettlementRace.Dwarf, 4, "符文工坊", "dwarf_rune_warrior", "矮人符文战士");

        RegisterBuilding(SettlementRace.Dwarf, 5, "巨人屠宰场", "dwarf_giant_butcher", "巨人屠夫");
        RegisterBuilding(SettlementRace.Dwarf, 5, "烟花工厂", "dwarf_firework", "矮人烟花炮");
        RegisterBuilding(SettlementRace.Dwarf, 5, "纳米维修站", "dwarf_nanobot", "修理纳米机器人");

        RegisterBuilding(SettlementRace.Dwarf, 6, "蒸汽机库", "dwarf_steam_tank", "蒸汽坦克");
        RegisterBuilding(SettlementRace.Dwarf, 6, "铸锤大厅", "dwarf_hammerer", "矮人铸锤者");
        RegisterBuilding(SettlementRace.Dwarf, 6, "钢羊牧场", "dwarf_steel_ram", "矮人钢羊骑兵");

        RegisterBuilding(SettlementRace.Dwarf, 7, "空艇码头", "dwarf_airship", "雷霆空艇");
        RegisterBuilding(SettlementRace.Dwarf, 7, "炼金实验室", "dwarf_alchemy_giant", "混沌炼金巨怪");
        RegisterBuilding(SettlementRace.Dwarf, 7, "战争熔炉", "dwarf_war_mountain", "战争山脉");
    }
}
