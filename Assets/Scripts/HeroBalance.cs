using System;
using System.Collections.Generic;
using UnityEngine;
using static HeroRole;
using static HeroFocus;

// 1～3 阶提高前期生存和转职起点，4 阶沿用原模板。
public enum HeroRole { 坦克, 输出, 刺客, 射手, 法师, 治疗, 指挥 }
public enum HeroFocus { 均衡, 坚阵, 耐力, 反击, 冲锋, 迅捷, 精准, 强攻, 重击, 信念, 号令 }

public static class HeroBalance
{
    public const int Version = 5;
    public const int Reduction = 10;
    private static readonly (int life, int power, int armor, int ward, int speed, int efficiency, int guard, int pierce)[] tiers =
    {
        (240, 43, 26, 24, 7, 125, 33, 31),
        (385, 54, 32, 29, 8, 136, 31, 46),
        (595, 62, 44, 36, 8, 148, 73, 77),
        (865, 76, 67, 70, 9, 143, 196, 178)
    };

    // 生命、主攻、物防、魔防、守护、突破为基线百分比。速度和效率为加数。
    private static readonly Dictionary<HeroRole, (int hp, int atk, int def, int mdef, int guard, int pierce,
        int speed, int eff, int crit, int critDamage, int recover, int shield, int near, int far)> budgets = new()
        {
            [坦克] = (126, 81, 125, 110, 160, 55, -2, -10, 4, 145, 50, 6, 75, 20),
            [输出] = (105, 109, 103, 88, 90, 108, 0, 6, 8, 160, 50, 0, 60, 0),
            [刺客] = (81, 110, 78, 84, 50, 165, 4, 5, 16, 180, 45, 0, 40, 0),
            [射手] = (87, 106, 84, 90, 63, 134, 2, 4, 11, 165, 50, 0, 0, 60),
            [法师] = (83, 111, 71, 121, 58, 120, 0, 4, 6, 160, 50, 4, 0, 45),
            [治疗] = (95, 83, 89, 122, 85, 70, -1, -8, 5, 150, 65, 4, 0, 35),
            [指挥] = (108, 91, 108, 106, 127, 88, 1, -4, 5, 150, 55, 2, 50, 25)
        };

    private static readonly Dictionary<string, (HeroRole role, HeroFocus focus, bool magic)> jobs = new()
    {
        ["human_warrior"] = (坦克, 反击, false), // 战士
        ["human_elite_swordsman"] = (输出, 反击, false), // 精英剑士
        ["human_knight"] = (坦克, 冲锋, false), // 骑士
        ["human_legion_commander"] = (指挥, 坚阵, false), // 军团指挥官
        ["human_duel_master"] = (输出, 迅捷, false), // 决斗大师
        ["human_shock_knight"] = (输出, 冲锋, false), // 冲击骑士
        ["human_beast_knight"] = (坦克, 耐力, false), // 巨兽骑士
        ["human_empire_marshal"] = (指挥, 号令, false), // 帝国元帅
        ["human_hero"] = (输出, 反击, false), // 勇者
        ["human_templar_knight"] = (坦克, 信念, false), // 圣殿骑士
        ["human_dragon_knight"] = (输出, 坚阵, false), // 龙骑士
        ["human_mage_apprentice"] = (法师, 均衡, true), // 法师学徒
        ["human_mage"] = (法师, 强攻, true), // 法师
        ["human_priest"] = (治疗, 信念, true), // 牧师
        ["human_elemental_mage"] = (法师, 强攻, true), // 元素法师
        ["human_arcane_mage"] = (法师, 迅捷, true), // 秘法师
        ["human_archbishop"] = (治疗, 信念, true), // 大主教
        ["human_saint"] = (治疗, 强攻, true), // 圣徒
        ["human_flame_archmage"] = (法师, 强攻, true), // 烈焰魔导师
        ["human_grand_archmage"] = (法师, 信念, true), // 大魔导师
        ["human_pope"] = (治疗, 信念, true), // 教皇
        ["human_proxy"] = (治疗, 强攻, true), // 代行者
        ["human_ranger"] = (射手, 均衡, false), // 游侠
        ["human_sharpshooter"] = (射手, 精准, false), // 神射手
        ["human_stalker"] = (刺客, 迅捷, false), // 潜行者
        ["human_monster_hunter"] = (射手, 强攻, false), // 怪物猎人
        ["human_royal_guard"] = (坦克, 坚阵, false), // 王都守卫
        ["human_phantom_thief"] = (刺客, 迅捷, false), // 怪盗
        ["human_death_master"] = (刺客, 精准, false), // 死亡大师
        ["human_dragonslayer"] = (射手, 强攻, false), // 屠龙者
        ["human_empire_wall"] = (坦克, 坚阵, false), // 帝国之壁
        ["human_ethereal_thief"] = (刺客, 迅捷, false), // 虚灵大盗
        ["human_death"] = (刺客, 精准, false), // 死神
        ["elf_warrior"] = (输出, 迅捷, false), // 精灵战士
        ["elf_blade_dancer"] = (输出, 精准, false), // 剑舞者
        ["elf_guardian"] = (坦克, 信念, false), // 精灵守卫
        ["elf_elf_lord"] = (指挥, 迅捷, false), // 精灵领主
        ["elf_twin_moon_swordsman"] = (输出, 精准, false), // 双月剑士
        ["elf_ancient_tree_guard"] = (坦克, 耐力, false), // 古树卫士
        ["elf_elk_knight"] = (输出, 冲锋, false), // 麋鹿骑士
        ["elf_elf_prince"] = (指挥, 迅捷, false), // 精灵王子
        ["elf_moonlight_holy_blade"] = (输出, 精准, false), // 月华圣剑
        ["elf_eternal_guardian"] = (坦克, 坚阵, false), // 永恒守卫
        ["elf_unicorn_knight"] = (输出, 信念, false), // 独角兽骑士
        ["elf_ranger"] = (射手, 迅捷, false), // 巡林者
        ["elf_windstrider"] = (射手, 迅捷, false), // 逐风者
        ["elf_nature_child"] = (刺客, 强攻, false), // 自然之子
        ["elf_windwalker"] = (射手, 迅捷, false), // 风行者
        ["elf_moon_knight"] = (刺客, 冲锋, false), // 月之骑士
        ["elf_beast_lord"] = (指挥, 冲锋, false), // 兽王
        ["elf_tree_guardian"] = (治疗, 耐力, true), // 树人
        ["elf_wind_god_archer"] = (射手, 迅捷, false), // 风神射手
        ["elf_moon_god_knight"] = (刺客, 冲锋, false), // 月神骑士
        ["elf_forest_will"] = (指挥, 强攻, false), // 森林意志
        ["elf_tree_elder"] = (治疗, 耐力, true), // 树精长老
        ["elf_chanter"] = (治疗, 均衡, true), // 精灵吟唱者
        ["elf_druid"] = (治疗, 强攻, true), // 德鲁伊
        ["elf_nature_mage"] = (法师, 信念, true), // 自然法师
        ["elf_soul_druid"] = (治疗, 迅捷, true), // 灵魂德鲁伊
        ["elf_beast_druid"] = (输出, 强攻, false), // 野兽德鲁伊
        ["elf_life_shepherd"] = (治疗, 信念, true), // 生命牧者
        ["elf_thorn_herald"] = (法师, 坚阵, true), // 荆棘使者
        ["elf_dream_walker"] = (法师, 迅捷, true), // 梦境行者
        ["elf_forest_calamity"] = (输出, 重击, false), // 森林灾厄
        ["elf_song_of_life"] = (治疗, 信念, true), // 生命之歌
        ["elf_thorn_king"] = (法师, 坚阵, true), // 荆棘之王
        ["dwarf_warrior"] = (坦克, 坚阵, false), // 矮人战士
        ["dwarf_heavy_infantry"] = (坦克, 坚阵, false), // 重甲步兵
        ["dwarf_berserker"] = (输出, 强攻, false), // 狂战士
        ["dwarf_mountain_guard"] = (坦克, 反击, false), // 山岭卫士
        ["dwarf_phalanx"] = (坦克, 坚阵, false), // 矮人方阵
        ["dwarf_ale_berserker"] = (输出, 强攻, false), // 烈酒狂战
        ["dwarf_warhammer_master"] = (输出, 重击, false), // 战锤大师
        ["dwarf_mountain_king"] = (坦克, 反击, false), // 山脉之王
        ["dwarf_iron_wall"] = (坦克, 坚阵, false), // 钢铁长城
        ["dwarf_rage_lord"] = (输出, 强攻, false), // 狂暴领主
        ["dwarf_thunder_hammer"] = (输出, 重击, false), // 雷霆战锤
        ["dwarf_blacksmith"] = (指挥, 强攻, false), // 矮人铁匠
        ["dwarf_forge_master"] = (指挥, 坚阵, false), // 锻造大师
        ["dwarf_weapon_smith"] = (输出, 反击, false), // 武器匠
        ["dwarf_rune_smith"] = (指挥, 信念, true), // 符文铁匠
        ["dwarf_mithril_smith"] = (指挥, 耐力, false), // 秘钢工匠
        ["dwarf_legendary_smith"] = (指挥, 强攻, false), // 传说匠师
        ["dwarf_armor_smith"] = (坦克, 信念, false), // 装甲匠
        ["dwarf_rune_grandmaster"] = (指挥, 信念, true), // 符文宗师
        ["dwarf_mithril_forgegod"] = (指挥, 耐力, false), // 秘钢铸神
        ["dwarf_artifact_smith"] = (指挥, 强攻, false), // 神器匠师
        ["dwarf_divine_armorer"] = (坦克, 信念, false), // 神甲匠
        ["dwarf_apprentice"] = (射手, 重击, false), // 矮人学徒
        ["dwarf_mechanic_apprentice"] = (射手, 重击, false), // 机械学徒
        ["dwarf_rune_apprentice"] = (治疗, 坚阵, true), // 符文学徒
        ["dwarf_steam_engineer"] = (射手, 坚阵, false), // 蒸汽技师
        ["dwarf_powder_smith"] = (射手, 强攻, false), // 火药匠
        ["dwarf_rune_scribe"] = (法师, 精准, true), // 刻印师
        ["dwarf_magitek_engineer"] = (射手, 重击, false), // 魔导技师
        ["dwarf_steam_master"] = (射手, 坚阵, false), // 蒸汽大师
        ["dwarf_explosion_master"] = (射手, 强攻, false), // 爆破宗师
        ["dwarf_rune_engraver"] = (法师, 精准, true), // 刻印宗师
        ["dwarf_magitek_master"] = (射手, 重击, false), // 魔导大师
    };

    internal static bool TryRole(string id, out HeroRole role)
    {
        if (id != null && jobs.TryGetValue(id, out var job)) { role = job.role; return true; }
        role = default;
        return false;
    }

    public static string Label(string id) => id != null && jobs.TryGetValue(id, out var j)
        ? $"{j.role} · {j.focus}" : "";

    public static CharacterStatTemplate Build(ProfessionDefinition p)
    {
        var (role, focus, magic) = jobs[p.id];
        var b = budgets[role];
        var t = tiers[p.tier - 1];
        // 同一定位的职业保留种族差异，再按专属技能的用途重新分配部分预算。
        if (p.race == UnitRace.Elf) { b.speed++; b.pierce += 6; b.hp -= 4; b.def -= 3; }
        if (p.race == UnitRace.Dwarf) { b.speed--; b.def += 6; b.hp += 4; b.pierce -= 7; }
        // 保留职业原有的反击距离和效率。专精反击与决斗的职业能应付更多次围攻。
        int counters = role switch
        {
            治疗 or 指挥 => 2,
            _ when focus == 反击 || p.id == "human_duel_master" => 4,
            _ => 3
        };
        switch (focus)
        {
            case 坚阵: b.def += 8; b.guard += 15; b.pierce -= 10; b.speed--; break;
            case 耐力: b.hp += 9; b.atk -= 3; b.speed--; break;
            case 反击: b.near -= 15; b.eff -= 5; break;
            case 冲锋: b.pierce += 22; b.guard -= 12; b.speed++; b.def -= 5; break;
            case 迅捷: b.speed += 2; b.hp -= 5; b.crit += 2; break;
            case 精准: b.crit += 5; b.critDamage += 10; b.eff -= 5; break;
            case 强攻: b.atk += 5; b.def -= 6; b.mdef -= 4; break;
            case 重击: b.eff += 11; b.speed--; b.crit -= 2; break;
            case 信念: b.mdef += 9; b.recover += 5; b.atk -= 3; break;
            case 号令: b.guard += 15; b.speed++; b.eff -= 6; break;
        }
        bool ranged = role == 射手 || magic;
        int Scale(int value, int pct) => Mathf.RoundToInt(value * pct / 100f);
        int NearestFive(int value) => Mathf.RoundToInt(value / 5f) * 5;
        return new CharacterStatTemplate
        {
            health = NearestFive(Scale(t.life, b.hp)),
            shield = Scale(t.life, b.shield),
            attackPower = Scale(t.power, magic ? 24 : b.atk),
            magicPower = Scale(t.power, magic ? b.atk : role == 指挥 ? 25 : 0),
            physicalDefense = Scale(t.armor, b.def),
            magicDefense = Scale(t.ward, b.mdef),
            guardEfficiency = Scale(t.guard, b.guard),
            breakthroughEfficiency = Scale(t.pierce, b.pierce),
            speed = t.speed + b.speed,
            attackEfficiency = NearestFive(t.efficiency + b.eff),
            meleeCounterCount = b.near > 0 ? counters : 0,
            meleeCounterEfficiency = b.near,
            rangedCounterCount = b.far == 0 ? 0 : ranged ? counters : 2,
            rangedCounterEfficiency = b.far,
            attackType = magic ? AttackType.Magic : AttackType.Physical,
            attackMethod = ranged ? AttackMethod.Ranged : AttackMethod.Melee,
            position = role == 指挥 || role == 刺客 ? UnitPosition.Middle : ranged ? UnitPosition.Back : UnitPosition.Front,
            attackRange = ranged ? 3 : role == 刺客 || role == 指挥 ? 2 : 1,
            maxRecoveryRate = b.recover,
            criticalChance = b.crit,
            criticalDamage = b.critDamage
        };
    }
}
