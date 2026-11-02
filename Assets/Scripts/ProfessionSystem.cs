using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 战斗职业定义：职业分 0-4 阶，低阶职业可转职为高阶职业，每个职业带说明介绍。
/// </summary>
[Serializable]
public sealed class ProfessionDefinition
{
    public string id;
    public string name;
    public UnitRace race;
    public int tier;
    public string description;
    public List<string> promotionIds = new();

    public ProfessionDefinition(string definitionId, string definitionName, UnitRace definitionRace,
        int definitionTier, string definitionDescription)
    {
        id = definitionId;
        name = definitionName;
        race = definitionRace;
        tier = Mathf.Clamp(definitionTier, 0, 4);
        description = definitionDescription ?? "";
    }
}

/// <summary>各种族战斗职业注册表：维护职业树与转职关系。</summary>
public static class ProfessionRegistry
{
    private static readonly List<ProfessionDefinition> professions = new();

    static ProfessionRegistry()
    {
        RegisterNomadProfessions();
        RegisterHumanProfessions();
        RegisterElfProfessions();
        RegisterDwarfProfessions();
    }

    public static IReadOnlyList<ProfessionDefinition> Professions => professions;

    public static void Register(ProfessionDefinition profession)
    {
        if (profession == null || string.IsNullOrWhiteSpace(profession.id)) return;
        foreach (ProfessionDefinition existing in professions)
        {
            if (existing.id == profession.id) return;
        }

        professions.Add(profession);
    }

    public static ProfessionDefinition Find(string professionId)
    {
        if (string.IsNullOrWhiteSpace(professionId)) return null;
        foreach (ProfessionDefinition profession in professions)
        {
            if (profession.id == professionId) return profession;
        }

        return null;
    }

    public static ProfessionDefinition FindByName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        foreach (ProfessionDefinition profession in professions)
        {
            if (profession.name == name) return profession;
        }

        return null;
    }

    /// <summary>查找角色当前职业：优先按 professionId，其次按职业名称匹配。</summary>
    public static ProfessionDefinition FindForCharacter(GameCharacter character)
    {
        if (character == null) return null;
        ProfessionDefinition byId = Find(character.professionId);
        if (byId != null) return byId;
        return FindByName(character.profession);
    }

    /// <summary>返回某职业可转职的所有上级职业。</summary>
    public static List<ProfessionDefinition> FindPromotions(string professionId)
    {
        var result = new List<ProfessionDefinition>();
        ProfessionDefinition current = Find(professionId);
        if (current == null) return result;
        foreach (string promotionId in current.promotionIds)
        {
            ProfessionDefinition promotion = Find(promotionId);
            if (promotion != null) result.Add(promotion);
        }

        return result;
    }

    public static string NomadId(UnitRace race)
    {
        return race switch
        {
            UnitRace.Elf => "elf_nomad",
            UnitRace.Dwarf => "dwarf_nomad",
            _ => "human_nomad"
        };
    }

    private static void RegisterNomadProfessions()
    {
        RegisterProfession("human_nomad", "游民", UnitRace.Human, 0,
            "没有受过正规战斗训练的流浪者，只能使用最基础的装备。", "human_warrior");
        RegisterProfession("elf_nomad", "游民", UnitRace.Elf, 0,
            "离开族群庇护的流浪者，战斗能力十分有限。", "elf_warrior");
        RegisterProfession("dwarf_nomad", "游民", UnitRace.Dwarf, 0,
            "离开氏族的流浪者，只掌握最基础的求生战斗。", "dwarf_warrior");
    }

    private static void RegisterHumanProfessions()
    {
        // ---- 战士系 ----
        ProfessionDefinition warrior = RegisterProfession(
            "human_warrior", "战士", UnitRace.Human, 1,
            "身披重甲的近战核心，以勇气与体魄守护战线。",
            "human_elite_swordsman", "human_knight");
        RegisterProfession(
            "human_elite_swordsman", "精英剑士", UnitRace.Human, 2,
            "剑术精湛的百战精英，攻守兼备的战场利刃。",
            "human_legion_commander", "human_duel_master");
        RegisterProfession(
            "human_knight", "骑士", UnitRace.Human, 2,
            "骑乘战马的贵族战士，兼具机动与突击力。",
            "human_shock_knight", "human_beast_knight");
        RegisterProfession(
            "human_legion_commander", "军团指挥官", UnitRace.Human, 3,
            "统御军团的大将，能同时指挥多支编队作战。",
            "human_empire_marshal");
        RegisterProfession(
            "human_duel_master", "决斗大师", UnitRace.Human, 3,
            "剑技登峰造极的独行强者，擅长单挑强敌。",
            "human_hero");
        RegisterProfession(
            "human_shock_knight", "冲击骑士", UnitRace.Human, 3,
            "以冲锋撕裂敌阵的重装骑兵，突击威力惊人。",
            "human_templar_knight");
        RegisterProfession(
            "human_beast_knight", "巨兽骑士", UnitRace.Human, 3,
            "驾驭巨兽作战的骑士，以庞大体型碾压敌军。",
            "human_dragon_knight");
        RegisterProfession(
            "human_empire_marshal", "帝国元帅", UnitRace.Human, 4,
            "帝国最高军衔，可号令全军发动决定性攻势。");
        RegisterProfession(
            "human_hero", "勇者", UnitRace.Human, 4,
            "传说级英雄，以一己之力扭转战局的存在。");
        RegisterProfession(
            "human_templar_knight", "圣殿骑士", UnitRace.Human, 4,
            "信仰与武艺皆至巅峰的圣骑士，攻守兼备。");
        RegisterProfession(
            "human_dragon_knight", "龙骑士", UnitRace.Human, 4,
            "驾驭巨龙的终极骑士，制霸天空与地面。");

        // ---- 法师系 ----
        RegisterProfession(
            "human_mage_apprentice", "法师学徒", UnitRace.Human, 1,
            "初窥魔法门径的学徒，掌握基础法术。",
            "human_mage", "human_priest");
        RegisterProfession(
            "human_mage", "法师", UnitRace.Human, 2,
            "正式出师的施法者，精通元素与秘法。",
            "human_elemental_mage", "human_arcane_mage");
        RegisterProfession(
            "human_priest", "牧师", UnitRace.Human, 2,
            "侍奉神明的施法者，以神术护佑友军。",
            "human_archbishop", "human_saint");
        RegisterProfession(
            "human_elemental_mage", "元素法师", UnitRace.Human, 3,
            "掌控元素之力的法师，以自然之力毁灭敌人。",
            "human_flame_archmage");
        RegisterProfession(
            "human_arcane_mage", "秘法师", UnitRace.Human, 3,
            "钻研禁忌秘术的法师，法术诡异莫测。",
            "human_grand_archmage");
        RegisterProfession(
            "human_archbishop", "大主教", UnitRace.Human, 3,
            "教廷高阶神职者，神术恢宏而威严。",
            "human_pope");
        RegisterProfession(
            "human_saint", "圣徒", UnitRace.Human, 3,
            "行走人间的圣者，以圣光净化一切。",
            "human_proxy");
        RegisterProfession(
            "human_flame_archmage", "烈焰魔导师", UnitRace.Human, 4,
            "掌控烈焰的魔导师，战场上的移动天灾。");
        RegisterProfession(
            "human_grand_archmage", "大魔导师", UnitRace.Human, 4,
            "站在魔法顶点的贤者，通晓世间一切秘法。");
        RegisterProfession(
            "human_pope", "教皇", UnitRace.Human, 4,
            "教廷至高领袖，神恩所至万民臣服。");
        RegisterProfession(
            "human_proxy", "代行者", UnitRace.Human, 4,
            "神在人间的代行者，行使神圣权柄。");

        // ---- 游侠系 ----
        RegisterProfession(
            "human_ranger", "游侠", UnitRace.Human, 1,
            "穿行山野的自由射手，擅追踪与远程打击。",
            "human_sharpshooter", "human_stalker");
        RegisterProfession(
            "human_sharpshooter", "神射手", UnitRace.Human, 2,
            "百步穿杨的弓术大师，箭矢所至必中要害。",
            "human_monster_hunter", "human_royal_guard");
        RegisterProfession(
            "human_stalker", "潜行者", UnitRace.Human, 2,
            "隐匿于阴影中的刺客，擅长潜行与偷袭。",
            "human_phantom_thief", "human_death_master");
        RegisterProfession(
            "human_monster_hunter", "怪物猎人", UnitRace.Human, 3,
            "以猎杀巨兽为业的传奇猎手。",
            "human_dragonslayer");
        RegisterProfession(
            "human_royal_guard", "王都守卫", UnitRace.Human, 3,
            "拱卫王都的精锐卫士，坚如城墙。",
            "human_empire_wall");
        RegisterProfession(
            "human_phantom_thief", "怪盗", UnitRace.Human, 3,
            "神出鬼没的大盗，没有偷不到的东西。",
            "human_ethereal_thief");
        RegisterProfession(
            "human_death_master", "死亡大师", UnitRace.Human, 3,
            "精通暗杀的死亡艺术家，所过之处唯余寂灭。",
            "human_death");
        RegisterProfession(
            "human_dragonslayer", "屠龙者", UnitRace.Human, 4,
            "以屠龙为业的英雄，威名震彻大陆。");
        RegisterProfession(
            "human_empire_wall", "帝国之壁", UnitRace.Human, 4,
            "守护帝国的最终防线，永不动摇。");
        RegisterProfession(
            "human_ethereal_thief", "虚灵大盗", UnitRace.Human, 4,
            "穿梭虚实之间的传说窃贼。");
        RegisterProfession(
            "human_death", "死神", UnitRace.Human, 4,
            "收割生命的死亡化身，其名即是终焉。");
    }

    private static void RegisterElfProfessions()
    {
        // ---- 精灵战士系 ----
        RegisterProfession(
            "elf_warrior", "精灵战士", UnitRace.Elf, 1,
            "身姿优雅而坚韧的精灵武者，剑光如月光流转。",
            "elf_blade_dancer", "elf_guardian");
        RegisterProfession(
            "elf_blade_dancer", "剑舞者", UnitRace.Elf, 2,
            "以剑为舞的战士，攻势如流水连绵不绝。",
            "elf_elf_lord", "elf_twin_moon_swordsman");
        RegisterProfession(
            "elf_guardian", "精灵守卫", UnitRace.Elf, 2,
            "守护精灵城市的精锐卫士，坚毅如古木。",
            "elf_ancient_tree_guard", "elf_elk_knight");
        RegisterProfession(
            "elf_elf_lord", "精灵领主", UnitRace.Elf, 3,
            "统御精灵战阵的领主，剑锋所指即为王土。",
            "elf_elf_prince");
        RegisterProfession(
            "elf_twin_moon_swordsman", "双月剑士", UnitRace.Elf, 3,
            "双剑如双月当空的剑士，攻守之间毫无破绽。",
            "elf_moonlight_holy_blade");
        RegisterProfession(
            "elf_ancient_tree_guard", "古树卫士", UnitRace.Elf, 3,
            "与古树同守的卫士，如根须般牢不可破。",
            "elf_eternal_guardian");
        RegisterProfession(
            "elf_elk_knight", "麋鹿骑士", UnitRace.Elf, 3,
            "驾驭巨鹿驰骋的骑士，冲锋如林间疾风。",
            "elf_unicorn_knight");
        RegisterProfession(
            "elf_elf_prince", "精灵王子", UnitRace.Elf, 4,
            "精灵王庭的继承者，剑术与血统皆达巅峰。");
        RegisterProfession(
            "elf_moonlight_holy_blade", "月华圣剑", UnitRace.Elf, 4,
            "凝聚月华之力的圣剑士，一剑可斩夜色。");
        RegisterProfession(
            "elf_eternal_guardian", "永恒守卫", UnitRace.Elf, 4,
            "永世守护精灵圣林的守护者，如森林本身般不朽。");
        RegisterProfession(
            "elf_unicorn_knight", "独角兽骑士", UnitRace.Elf, 4,
            "与独角兽同行的圣洁骑士，驱散一切污秽。");

        // ---- 巡林者系 ----
        RegisterProfession(
            "elf_ranger", "巡林者", UnitRace.Elf, 1,
            "穿行于密林与溪谷间的巡守者，熟知每一片树影与兽径。",
            "elf_windstrider", "elf_nature_child");
        RegisterProfession(
            "elf_windstrider", "逐风者", UnitRace.Elf, 2,
            "身法如风般轻盈的射手，箭矢与身姿同样迅捷。",
            "elf_windwalker", "elf_moon_knight");
        RegisterProfession(
            "elf_nature_child", "自然之子", UnitRace.Elf, 2,
            "与野兽和草木为伴的游侠，能听懂森林的低语。",
            "elf_beast_lord", "elf_tree_guardian");
        RegisterProfession(
            "elf_windwalker", "风行者", UnitRace.Elf, 3,
            "驾驭疾风的神射手，箭出如风、无迹可寻。",
            "elf_wind_god_archer");
        RegisterProfession(
            "elf_moon_knight", "月之骑士", UnitRace.Elf, 3,
            "受月光祝福的骑士，银甲在夜色中熠熠生辉。",
            "elf_moon_god_knight");
        RegisterProfession(
            "elf_beast_lord", "兽王", UnitRace.Elf, 3,
            "统御百兽的王者，与林中巨兽缔结盟约。",
            "elf_forest_will");
        RegisterProfession(
            "elf_tree_guardian", "树人", UnitRace.Elf, 3,
            "与古树同化的守卫，枝干即为其坚不可摧的盾。",
            "elf_tree_elder");
        RegisterProfession(
            "elf_wind_god_archer", "风神射手", UnitRace.Elf, 4,
            "受风神眷顾的传奇射手，一箭可穿云裂空。");
        RegisterProfession(
            "elf_moon_god_knight", "月神骑士", UnitRace.Elf, 4,
            "月神亲选的圣骑士，月光所至皆为净土。");
        RegisterProfession(
            "elf_forest_will", "森林意志", UnitRace.Elf, 4,
            "森林意志的化身，号令万兽如臂使指。");
        RegisterProfession(
            "elf_tree_elder", "树精长老", UnitRace.Elf, 4,
            "活过千年的树精长老，年轮之中蕴藏无尽智慧。");

        // ---- 精灵吟唱者系 ----
        RegisterProfession(
            "elf_chanter", "精灵吟唱者", UnitRace.Elf, 1,
            "以歌声沟通自然的吟唱者，旋律中蕴含魔力。",
            "elf_druid", "elf_nature_mage");
        RegisterProfession(
            "elf_druid", "德鲁伊", UnitRace.Elf, 2,
            "与自然共鸣的施法者，借草木与兽灵之力作战。",
            "elf_soul_druid", "elf_beast_druid");
        RegisterProfession(
            "elf_nature_mage", "自然法师", UnitRace.Elf, 2,
            "研习自然法术的法师，元素在其指尖流转。",
            "elf_life_shepherd", "elf_thorn_herald");
        RegisterProfession(
            "elf_soul_druid", "灵魂德鲁伊", UnitRace.Elf, 3,
            "行走于梦境与灵魂之界的德鲁伊。",
            "elf_dream_walker");
        RegisterProfession(
            "elf_beast_druid", "野兽德鲁伊", UnitRace.Elf, 3,
            "化身野兽形态的德鲁伊，野性即是力量。",
            "elf_forest_calamity");
        RegisterProfession(
            "elf_life_shepherd", "生命牧者", UnitRace.Elf, 3,
            "行走于林间的生命牧者，以绿叶之力治愈创伤。",
            "elf_song_of_life");
        RegisterProfession(
            "elf_thorn_herald", "荆棘使者", UnitRace.Elf, 3,
            "驱使荆棘与毒刺的使者，以自然之刺困锁敌人。",
            "elf_thorn_king");
        RegisterProfession(
            "elf_dream_walker", "梦境行者", UnitRace.Elf, 4,
            "穿行于众生梦境的行者，梦即是其疆域。");
        RegisterProfession(
            "elf_forest_calamity", "森林灾厄", UnitRace.Elf, 4,
            "森林之怒的终极化身，灾厄所至寸草难生。");
        RegisterProfession(
            "elf_song_of_life", "生命之歌", UnitRace.Elf, 4,
            "生命之力的具现者，歌声所至万物复苏。");
        RegisterProfession(
            "elf_thorn_king", "荆棘之王", UnitRace.Elf, 4,
            "驾驭无尽荆棘的王者，荆棘之海为其王座。");
    }

    private static void RegisterDwarfProfessions()
    {
        // ---- 矮人战士系 ----
        RegisterProfession(
            "dwarf_warrior", "矮人战士", UnitRace.Dwarf, 1,
            "坚如磐石的矮人勇士，以战斧与铁壁守护族地。",
            "dwarf_heavy_infantry", "dwarf_berserker");
        RegisterProfession(
            "dwarf_heavy_infantry", "重甲步兵", UnitRace.Dwarf, 2,
            "身披重甲的铁壁步兵，阵线稳如群山。",
            "dwarf_mountain_guard", "dwarf_phalanx");
        RegisterProfession(
            "dwarf_berserker", "狂战士", UnitRace.Dwarf, 2,
            "被战斗之怒点燃的勇士，越战越狂。",
            "dwarf_ale_berserker", "dwarf_warhammer_master");
        RegisterProfession(
            "dwarf_mountain_guard", "山岭卫士", UnitRace.Dwarf, 3,
            "守卫山岭与矿脉的卫士，如岩壁般不可撼动。",
            "dwarf_mountain_king");
        RegisterProfession(
            "dwarf_phalanx", "矮人方阵", UnitRace.Dwarf, 3,
            "纪律严明的重装方阵，长矛如林、盾墙如城。",
            "dwarf_iron_wall");
        RegisterProfession(
            "dwarf_ale_berserker", "烈酒狂战", UnitRace.Dwarf, 3,
            "以烈酒为引的狂战士，怒火如熔岩奔涌。",
            "dwarf_rage_lord");
        RegisterProfession(
            "dwarf_warhammer_master", "战锤大师", UnitRace.Dwarf, 3,
            "战锤技艺登峰造极的大师，一击可裂山石。",
            "dwarf_thunder_hammer");
        RegisterProfession(
            "dwarf_mountain_king", "山脉之王", UnitRace.Dwarf, 4,
            "群山之主，坐拥山脉之力的矮人至尊。");
        RegisterProfession(
            "dwarf_iron_wall", "钢铁长城", UnitRace.Dwarf, 4,
            "化身为移动铁壁的终极卫士，万军难破。");
        RegisterProfession(
            "dwarf_rage_lord", "狂暴领主", UnitRace.Dwarf, 4,
            "怒火的领主，战场上无人能挡其锋芒。");
        RegisterProfession(
            "dwarf_thunder_hammer", "雷霆战锤", UnitRace.Dwarf, 4,
            "战锤引动雷霆的传奇战士，一锤落、惊雷起。");

        // ---- 矮人铁匠系 ----
        RegisterProfession(
            "dwarf_blacksmith", "矮人铁匠", UnitRace.Dwarf, 1,
            "炉火纯青的锻造者，双手铸就精钢与传奇。",
            "dwarf_forge_master", "dwarf_weapon_smith");
        RegisterProfession(
            "dwarf_forge_master", "锻造大师", UnitRace.Dwarf, 2,
            "掌控熔炉的大师，锻造技艺登堂入室。",
            "dwarf_rune_smith", "dwarf_mithril_smith");
        RegisterProfession(
            "dwarf_weapon_smith", "武器匠", UnitRace.Dwarf, 2,
            "专精兵刃锻造的工匠，刀剑皆为其骄傲。",
            "dwarf_legendary_smith", "dwarf_armor_smith");
        RegisterProfession(
            "dwarf_rune_smith", "符文铁匠", UnitRace.Dwarf, 3,
            "在兵刃上铭刻符文的铁匠，赋予钢铁魔力。",
            "dwarf_rune_grandmaster");
        RegisterProfession(
            "dwarf_mithril_smith", "秘钢工匠", UnitRace.Dwarf, 3,
            "锻造秘银与秘钢的匠人，作品轻韧无双。",
            "dwarf_mithril_forgegod");
        RegisterProfession(
            "dwarf_legendary_smith", "传说匠师", UnitRace.Dwarf, 3,
            "能打造传说兵刃的匠师，名作流芳百世。",
            "dwarf_artifact_smith");
        RegisterProfession(
            "dwarf_armor_smith", "装甲匠", UnitRace.Dwarf, 3,
            "专精重铠与盾牌的工匠，甲胄坚不可摧。",
            "dwarf_divine_armorer");
        RegisterProfession(
            "dwarf_rune_grandmaster", "符文宗师", UnitRace.Dwarf, 4,
            "符文锻造的至高宗师，一锤一印皆含天威。");
        RegisterProfession(
            "dwarf_mithril_forgegod", "秘钢铸神", UnitRace.Dwarf, 4,
            "以秘钢铸就神兵的铸神，作品堪比神器。");
        RegisterProfession(
            "dwarf_artifact_smith", "神器匠师", UnitRace.Dwarf, 4,
            "铸造神器的传奇匠师，所锻之物皆为史诗。");
        RegisterProfession(
            "dwarf_divine_armorer", "神甲匠", UnitRace.Dwarf, 4,
            "锻造神甲的至高匠师，甲胄如神佑加身。");

        // ---- 矮人学徒系 ----
        RegisterProfession(
            "dwarf_apprentice", "矮人学徒", UnitRace.Dwarf, 1,
            "初入矮人技艺之门的学徒，勤勉好学。",
            "dwarf_mechanic_apprentice", "dwarf_rune_apprentice");
        RegisterProfession(
            "dwarf_mechanic_apprentice", "机械学徒", UnitRace.Dwarf, 2,
            "钻研齿轮与机关的学徒，痴迷机械奥秘。",
            "dwarf_steam_engineer", "dwarf_powder_smith");
        RegisterProfession(
            "dwarf_rune_apprentice", "符文学徒", UnitRace.Dwarf, 2,
            "研习古符文的学徒，尝试解读失落的力量。",
            "dwarf_rune_scribe", "dwarf_magitek_engineer");
        RegisterProfession(
            "dwarf_steam_engineer", "蒸汽技师", UnitRace.Dwarf, 3,
            "驾驭蒸汽动力的技师，机关造物巧夺天工。",
            "dwarf_steam_master");
        RegisterProfession(
            "dwarf_powder_smith", "火药匠", UnitRace.Dwarf, 3,
            "调配火药的匠人，一爆可开山裂石。",
            "dwarf_explosion_master");
        RegisterProfession(
            "dwarf_rune_scribe", "刻印师", UnitRace.Dwarf, 3,
            "精于刻印古符文的匠师，铭文蕴含奇力。",
            "dwarf_rune_engraver");
        RegisterProfession(
            "dwarf_magitek_engineer", "魔导技师", UnitRace.Dwarf, 3,
            "将魔法与机械结合的技师，造物超越时代。",
            "dwarf_magitek_master");
        RegisterProfession(
            "dwarf_steam_master", "蒸汽大师", UnitRace.Dwarf, 4,
            "蒸汽技术的巅峰大师，其造物如活物般灵巧。");
        RegisterProfession(
            "dwarf_explosion_master", "爆破宗师", UnitRace.Dwarf, 4,
            "爆破技艺的宗师，举手投足间山崩地裂。");
        RegisterProfession(
            "dwarf_rune_engraver", "刻印宗师", UnitRace.Dwarf, 4,
            "古符文刻印的至高宗师，一印可镇山河。");
        RegisterProfession(
            "dwarf_magitek_master", "魔导大师", UnitRace.Dwarf, 4,
            "魔导机械的巅峰大师，造物如同魔法奇迹。");
    }

    private static ProfessionDefinition RegisterProfession(string id, string name, UnitRace race,
        int tier, string description, params string[] promotionIds)
    {
        var profession = new ProfessionDefinition(id, name, race, tier, description);
        if (promotionIds != null)
        {
            profession.promotionIds.AddRange(promotionIds);
        }

        Register(profession);
        return profession;
    }
}

[Serializable]
public sealed class ProductionProfessionDefinition
{
    public string id;
    public string name;
    public int tier;
    public int requiredExperience;
    public string description;
    public List<string> promotionIds = new();

    public ProductionProfessionDefinition(string definitionId, string definitionName,
        int definitionTier, int experienceRequired, string definitionDescription)
    {
        id = definitionId;
        name = definitionName;
        tier = Mathf.Clamp(definitionTier, 1, 4);
        requiredExperience = Mathf.Max(0, experienceRequired);
        description = definitionDescription ?? "";
    }
}

/// <summary>生产职业只表示制作师的职业阶段，不限制生产技能树的学习和解锁。</summary>
public static class ProductionProfessionRegistry
{
    private static readonly List<ProductionProfessionDefinition> professions = new();

    static ProductionProfessionRegistry()
    {
        RegisterProduction("production_apprentice", "制作学徒", 1, 0,
            "掌握基础生产知识，可以学习并使用低阶生产技能。", "production_adept");
        RegisterProduction("production_adept", "熟练工匠", 2, 1000,
            "能够独立完成稳定的锻造、加工、采集和建造工作。", "production_master");
        RegisterProduction("production_master", "大师工匠", 3, 5000,
            "精通多种生产技艺，能够承担高阶制作和大型工程。", "production_legend");
        RegisterProduction("production_legend", "传奇制作师", 4, 20000,
            "生产技艺登峰造极，可以完成最高阶配方和传奇工程。");
    }

    public static IReadOnlyList<ProductionProfessionDefinition> Professions => professions;

    public static ProductionProfessionDefinition Find(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        foreach (ProductionProfessionDefinition profession in professions)
        {
            if (profession.id == id) return profession;
        }
        return null;
    }

    public static ProductionProfessionDefinition FindByName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        foreach (ProductionProfessionDefinition profession in professions)
        {
            if (profession.name == name) return profession;
        }
        return null;
    }

    public static List<ProductionProfessionDefinition> FindPromotions(string id)
    {
        var result = new List<ProductionProfessionDefinition>();
        ProductionProfessionDefinition current = Find(id);
        if (current == null) return result;
        foreach (string promotionId in current.promotionIds)
        {
            ProductionProfessionDefinition promotion = Find(promotionId);
            if (promotion != null) result.Add(promotion);
        }
        return result;
    }

    private static void RegisterProduction(string id, string name, int tier,
        int requiredExperience, string description, params string[] promotionIds)
    {
        var profession = new ProductionProfessionDefinition(id, name, tier,
            requiredExperience, description);
        if (promotionIds != null) profession.promotionIds.AddRange(promotionIds);
        professions.Add(profession);
    }
}
