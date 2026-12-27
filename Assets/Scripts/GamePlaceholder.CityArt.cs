using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    // 按实际轮廓留出透明边距，避免按等分网格截断旗杆或混入相邻建筑。
    private readonly struct BuildingArt
    {
        public readonly string resource;
        public readonly Rect uv;

        public BuildingArt(string atlas, int x, int y, int width, int height)
        {
            const float size = 1254f;
            resource = "UI/CityIcons" + atlas;
            uv = new Rect(x / size, 1 - (y + height) / size, width / size, height / size);
        }
    }

    private static readonly Dictionary<string, BuildingArt> RecruitmentArt = new()
    {
        ["human_militia"] = new("Human", 24, 56, 281, 250), // 民兵营
        ["human_skirmisher"] = new("Human", 325, 39, 292, 269), // 散兵营地
        ["human_thug"] = new("Human", 638, 7, 289, 298), // 黑帮窝点
        ["guard_001"] = new("Human", 974, 2, 262, 304), // 卫戍哨所
        ["archer_001"] = new("Human", 8, 334, 295, 270), // 靶场
        ["human_legion_infantry"] = new("Human", 311, 346, 324, 254), // 军团兵营
        ["human_pikeman"] = new("Human", 642, 305, 281, 302), // 方阵军械库
        ["human_ranger"] = new("Human", 933, 324, 314, 280), // 游骑营
        ["human_musketeer"] = new("Human", 9, 624, 297, 292), // 火枪工坊
        ["human_crusader"] = new("Human", 313, 629, 298, 285), // 圣战军堡
        ["human_catapult"] = new("Human", 629, 641, 308, 272), // 攻城工坊
        ["human_royal_griffin"] = new("Human", 957, 630, 285, 290), // 狮鹫巢穴
        ["human_priest"] = new("Human", 8, 926, 283, 318), // 圣堂祈祷所
        ["human_spellblade"] = new("Human", 318, 922, 290, 320), // 魔剑学院
        ["human_shadow_assassin"] = new("Human", 632, 932, 300, 310), // 暗影行会
        ["elf_scout"] = new("Elf", 27, 2, 252, 310), // 哨兵林地
        ["elf_sprite"] = new("Elf", 328, 22, 285, 276), // 妖精花园
        ["elf_fairy"] = new("Elf", 636, 7, 299, 292), // 妖精舞池
        ["elf_young_warrior"] = new("Elf", 950, 19, 299, 275), // 猎手营地
        ["elf_forest_wolf"] = new("Elf", 7, 323, 305, 279), // 狼穴
        ["elf_charm_witch"] = new("Elf", 324, 317, 294, 300), // 魅惑树屋
        ["elf_centaur"] = new("Elf", 631, 332, 302, 275), // 半人马营地
        ["elf_warrior"] = new("Elf", 945, 316, 303, 298), // 巡林者营地
        ["elf_huntress"] = new("Elf", 6, 637, 299, 289), // 猎手小屋
        ["elf_treant"] = new("Elf", 314, 630, 309, 296), // 古树之林
        ["elf_raven_prophet"] = new("Elf", 639, 634, 297, 295), // 渡鸦巢穴
        ["elf_nature_spirit"] = new("Elf", 948, 630, 299, 296), // 自然圣林
        ["elf_war_dancer"] = new("Elf", 7, 949, 304, 289), // 战舞殿堂
        ["elf_elementalist"] = new("Elf", 329, 943, 278, 299), // 元素祭坛
        ["elf_stag_knight"] = new("Elf", 622, 947, 314, 281), // 巨鹿林场
        ["dwarf_miner"] = new("Dwarf", 19, 52, 291, 231), // 矿工棚屋
        ["dwarf_probe_robot"] = new("Dwarf", 337, 15, 252, 283), // 机械探测站
        ["dwarf_hound"] = new("Dwarf", 627, 67, 294, 216), // 猎犬舍
        ["dwarf_warrior"] = new("Dwarf", 946, 14, 290, 270), // 战士工坊
        ["dwarf_gunner"] = new("Dwarf", 13, 326, 284, 280), // 火力测试场
        ["dwarf_mine_cart"] = new("Dwarf", 314, 327, 301, 292), // 矿车工厂
        ["dwarf_spider"] = new("Dwarf", 632, 332, 302, 262), // 机械车间
        ["dwarf_cannon"] = new("Dwarf", 948, 331, 292, 273), // 加农炮台
        ["dwarf_balloon"] = new("Dwarf", 7, 631, 284, 285), // 气球港
        ["dwarf_longbeard"] = new("Dwarf", 302, 628, 327, 290), // 长须大厅
        ["dwarf_demolitionist"] = new("Dwarf", 631, 652, 304, 265), // 爆破工场
        ["dwarf_rune_warrior"] = new("Dwarf", 944, 630, 302, 287), // 符文工坊
        ["dwarf_giant_butcher"] = new("Dwarf", 5, 945, 306, 284), // 巨人屠宰场
        ["dwarf_firework"] = new("Dwarf", 328, 938, 281, 297), // 烟花工厂
        ["dwarf_nanobot"] = new("Dwarf", 623, 955, 298, 275), // 纳米维修站
        ["human_templar_knight"] = new("EliteSix", 14, 5, 399, 403), // 大教堂
        ["human_artillery_mage"] = new("EliteSix", 431, 20, 370, 382), // 奥术炮台
        ["human_champion_swordsman"] = new("EliteSix", 834, 70, 415, 318), // 冠军竞技场
        ["elf_mountain_giant"] = new("EliteSix", 10, 430, 406, 378), // 远古祭坛
        ["elf_wind_guardian"] = new("EliteSix", 427, 410, 379, 398), // 风之圣殿
        ["elf_unicorn"] = new("EliteSix", 820, 466, 429, 332), // 独角兽林地
        ["dwarf_steam_tank"] = new("EliteSix", 9, 831, 397, 387), // 蒸汽机库
        ["dwarf_hammerer"] = new("EliteSix", 415, 829, 405, 404), // 铸锤大厅
        ["dwarf_steel_ram"] = new("EliteSix", 826, 873, 418, 342), // 钢羊牧场
        ["human_battle_angel"] = new("EliteSeven", 15, 7, 391, 394), // 天启圣所
        ["human_arcane_guardian"] = new("EliteSeven", 440, 6, 375, 398), // 秘法图书馆
        ["human_dragon_knight"] = new("EliteSeven", 849, 5, 394, 398), // 龙骑士殿堂
        ["elf_ancient_treant"] = new("EliteSeven", 14, 420, 389, 388), // 月神殿
        ["elf_moon_dragon"] = new("EliteSeven", 430, 426, 394, 378), // 月龙巢穴
        ["elf_dream_guardian"] = new("EliteSeven", 855, 417, 384, 390), // 梦境圣所
        ["dwarf_airship"] = new("EliteSeven", 23, 873, 391, 352), // 空艇码头
        ["dwarf_alchemy_giant"] = new("EliteSeven", 435, 833, 382, 395), // 炼金实验室
        ["dwarf_war_mountain"] = new("EliteSeven", 836, 836, 409, 394), // 战争熔炉
    };

    private static readonly Dictionary<CityBuildingKind, BuildingArt> DistrictArt = new()
    {
        [CityBuildingKind.Manor] = new("Human", 937, 955, 313, 283),
        [CityBuildingKind.Hospice] = new("Elf", 944, 942, 305, 294),
        [CityBuildingKind.Academy] = new("Dwarf", 942, 938, 306, 298),
        [CityBuildingKind.Farm] = new("Civic", 14, 38, 293, 253),
        [CityBuildingKind.Forest] = new("Civic", 321, 11, 296, 282),
        [CityBuildingKind.Caravan] = new("Civic", 633, 13, 298, 280),
        [CityBuildingKind.Pasture] = new("Civic", 946, 40, 297, 249),
        [CityBuildingKind.Mine] = new("Civic", 8, 320, 299, 299),
        [CityBuildingKind.Workshop] = new("Civic", 320, 330, 293, 277),
        [CityBuildingKind.Leather] = new("Civic", 630, 335, 297, 271),
        [CityBuildingKind.Altar] = new("Civic", 945, 321, 300, 287),
        [CityBuildingKind.Guild] = new("Civic", 7, 628, 301, 300),
        [CityBuildingKind.Barracks] = new("Civic", 326, 633, 288, 282),
        [CityBuildingKind.Exchange] = new("Civic", 630, 634, 297, 290),
        [CityBuildingKind.Auction] = new("Civic", 942, 635, 306, 287),
        [CityBuildingKind.Furnace] = new("Civic", 6, 943, 304, 302),
        [CityBuildingKind.Anvil] = new("Civic", 321, 936, 299, 305),
        [CityBuildingKind.Mirror] = new("Civic", 634, 937, 298, 306),
        [CityBuildingKind.Arena] = new("Civic", 942, 975, 309, 264),
        [CityBuildingKind.SiteWatermill] = new("Sites", 11, 26, 294, 278),
        [CityBuildingKind.SiteWindmill] = new("Sites", 342, 9, 250, 295),
        [CityBuildingKind.SiteMine] = new("Sites", 635, 32, 293, 269),
        [CityBuildingKind.SiteWanderer] = new("Sites", 957, 9, 287, 289),
        [CityBuildingKind.SiteBlackMarket] = new("Sites", 7, 316, 295, 294),
        [CityBuildingKind.SiteGoblin] = new("Sites", 330, 325, 288, 284),
        [CityBuildingKind.SiteJeweler] = new("Sites", 646, 317, 275, 290),
        [CityBuildingKind.SiteBlueprint] = new("Sites", 965, 315, 268, 299),
        [CityBuildingKind.SiteExchange] = new("Sites", 7, 641, 296, 269),
        [CityBuildingKind.SiteRefinery] = new("Sites", 322, 631, 284, 289),
        [CityBuildingKind.SiteCaravan] = new("Sites", 634, 641, 298, 266),
        [CityBuildingKind.SiteDwarfExpedition] = new("Sites", 949, 634, 299, 285),
        [CityBuildingKind.SiteElfRetreat] = new("Sites", 4, 950, 304, 282),
        [CityBuildingKind.SiteHumanExiles] = new("Sites", 321, 933, 285, 295),
        [CityBuildingKind.SiteMercenaryCamp] = new("Sites", 626, 948, 309, 280),
        [CityBuildingKind.SitePost] = new("Sites", 947, 956, 302, 268),
        [CityBuildingKind.SiteWatchtower] = new("Industry", 60, 2, 232, 302),
        [CityBuildingKind.SiteSurvey] = new("Industry", 310, 25, 292, 276),
        [CityBuildingKind.SiteHunter] = new("Industry", 638, 39, 292, 252),
        [CityBuildingKind.SiteMonastery] = new("Industry", 947, 0, 294, 292),
        [CityBuildingKind.OreWorks] = new("Industry", 6, 325, 305, 285),
        [CityBuildingKind.BoneWorks] = new("Industry", 314, 319, 305, 284),
        [CityBuildingKind.HideWorks] = new("Industry", 638, 324, 293, 277),
        [CityBuildingKind.SpiritWorks] = new("Industry", 976, 315, 247, 287),
        [CityBuildingKind.GemWorks] = new("Industry", 8, 630, 298, 282),
        [CityBuildingKind.RelicWorks] = new("Industry", 316, 625, 302, 290),
        [CityBuildingKind.BorderPost] = new("Industry", 625, 655, 314, 255),
        [CityBuildingKind.FrontierFort] = new("Industry", 945, 631, 306, 274),
        [CityBuildingKind.MerchantFair] = new("Industry", 4, 975, 305, 259),
        [CityBuildingKind.StarTower] = new("Industry", 321, 942, 292, 293),
        [CityBuildingKind.GeologyHall] = new("Industry", 626, 943, 309, 292),
    };

    private static readonly BuildingArt WorksiteArt = new("Industry", 948, 934, 300, 302);
    private readonly Dictionary<string, Texture2D> buildingSheets = new();

    private void RegisterArt(Rect area, object entry)
    {
        if (Event.current.type != EventType.Repaint) return;
        BuildingArt art = entry switch
        {
            RecruitmentBuildingDefinition d when RecruitmentArt.TryGetValue(d.unitId, out var icon) => icon,
            CityBuilding b when b.level == 0 => WorksiteArt,
            CityBuilding b when DistrictArt.TryGetValue(b.kind, out var icon) => icon,
            CityBuildingPlan p when DistrictArt.TryGetValue(p.kind, out var icon) => icon,
            _ => default
        };
        if (art.resource == null)
        {
            RosterGlyph(area, RosterIcon.Build);
            return;
        }
        if (!buildingSheets.TryGetValue(art.resource, out var sheet))
            buildingSheets[art.resource] = sheet = Resources.Load<Texture2D>(art.resource);
        if (!sheet) { RosterGlyph(area, RosterIcon.Build); return; }
        var size = art.uv.size * Mathf.Min(area.width / art.uv.width, area.height / art.uv.height);
        GUI.DrawTextureWithTexCoords(new Rect(area.center - size * .5f, size), sheet, art.uv);
    }
}
