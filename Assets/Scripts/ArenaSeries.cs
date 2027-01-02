using System;
using System.Linq;
using UnityEngine;
using Random = System.Random;

// 赛事与地图战斗分开保存，每场独立抽取人数，关闭窗口、补员和读档不重抽当前场。
internal sealed class ArenaSeries
{
    internal const int Length = 5;
    internal int size, tier, wins;
    internal PlayerTeam entrant;
    internal int Match => wins + 1;
    internal string Format => $"{size}v{size}";
    internal void RollFormat(Random rng) => size = rng.Next(1, 4);
    internal static string PrizeLabel(int wins) => wins switch
    {
        1 => "小型宝箱", 2 => "中型宝箱", 3 => "大型宝箱", 4 => "超大宝箱",
        Length => "双箱＋圣遗物", _ => "暂无奖品"
    };

    // 与 NPC 招募共用连续等级，1 表示一阶 1 级，11 表示二阶 1 级。0 为旧档未锁定。
    internal int npcLevel;
    internal int HeroRank => (npcLevel - 1) / HeroGrowth.MaxLevel + 1;
    internal int HeroLevel => (npcLevel - 1) % HeroGrowth.MaxLevel + 1;

    // 每行描述一名英雄的六件装备。混合档位按件数分配，避免六次独立抽取导致整场跳档。
    internal readonly struct Loadout
    {
        internal readonly EquipmentQuality quality;
        internal readonly int improved, baseRank, advanced, gemMin, pieces;
        internal Loadout(EquipmentQuality quality, int improved, int baseRank, int advanced, int gemMin, int pieces)
        {
            this.quality = quality;
            this.improved = improved;
            this.baseRank = baseRank;
            this.advanced = advanced;
            this.gemMin = gemMin;
            this.pieces = pieces;
        }
        internal int GemMax => gemMin + 30;
        internal EquipmentQuality Quality(int position) => position < improved ? quality + 1 : quality;
        internal int GemRank(int position) => position < advanced ? baseRank + 1 : baseRank;
        internal int RuneCount(int position) => GemRank(5 - position);
        internal string QualityLabel => improved == 0 ? $"全{EquipmentQualityRules.Label(quality)}" :
            $"{6-improved}{EquipmentQualityRules.Label(quality)}" +
            $"＋{improved}{EquipmentQualityRules.Label(quality+1)}";
        internal string RankLabel => advanced == 0 ? baseRank.ToString() : $"{baseRank}–{baseRank+1}";
    }

    private static readonly Loadout[] rounds =
    {
        // 品质、提高一级的件数、宝石与符文基础档、提高一档的件数、成色下限、套装件数
        new(EquipmentQuality.Fine,      3, 1, 0,  90, 2),
        new(EquipmentQuality.Fine,      5, 1, 3, 110, 2),
        new(EquipmentQuality.Excellent, 3, 2, 0, 130, 2),
        new(EquipmentQuality.Epic,      0, 2, 3, 150, 4),
        new(EquipmentQuality.Legendary, 0, 3, 0, 170, 4)
    };
    internal Loadout Kit => rounds[wins];

    private static readonly string[] physical = { "battle_attack", "battle_eff", "battle_lionheart" };
    private static readonly string[] magical = { "element_morale", "element_storm", "element_magic" };
    private static readonly string[] defense = { "guardian_bridge", "guardian_shield", "guardian_treant" };

    internal GameCharacter Rival(int index, Random rng)
    {
        UnitRace race = (UnitRace)rng.Next(3);
        var hero = CharacterRegistry.CreateRandomProfessionInstance(race, HeroRank, rng, $"arena-{Match}-{index}");
        HeroGrowth.Gain(hero, Enumerable.Range(1, HeroLevel - 1).Sum(level => HeroGrowth.Required(hero.rank, level)));
        var sets = DecorationRegistry.StylesFor((DecorationRace)race).FindAll(s => s.rank == (tier+1)/2);
        var set = sets[rng.Next(sets.Count)];
        var kit = Kit;
        var gems = GemRegistry.Definitions.Where(g => g.rank == kit.baseRank ||
            (kit.advanced > 0 && g.rank == kit.baseRank + 1)).GroupBy(g => g.rank)
            .ToDictionary(group => group.Key, group => group.ToList());
        int Stat() => rng.Next(kit.gemMin, kit.GemMax + 1);
        // 随机分配优质槽位，宝石和符文错开提升。
        int[] order = { 0, 1, 2, 3, 4, 5 };
        for (int i = order.Length-1; i > 0; i--)
        {
            int j = rng.Next(i+1);
            (order[i], order[j]) = (order[j], order[i]);
        }
        for (int i = 0; i < hero.equipmentSlots.Count; i++)
        {
            var slot = hero.equipmentSlots[i];
            var choices = EquipmentRegistry.Definitions.Where(e => e.rank == tier && e.type == slot.type &&
                slot.allowedNames.Contains(e.category)).ToList();
            var gear = choices[rng.Next(choices.Count)].CreateInstance();
            gear.SetQuality(kit.Quality(order[i]));
            if (i < kit.pieces) gear.SetDecorationStyle(set);

            // 六个槽位用不同种宝石，避免同名的主动或被动失效。
            var pool = gems[kit.GemRank(order[i])];
            int pick = rng.Next(pool.Count);
            var gem = pool[pick];
            pool.RemoveAt(pick);
            gear.socketCount = gem.RequiredSocketLevel;
            gear.socketedGems.Add(GemRegistry.CreateInstance(gem.id, new GemAttributes
                { quality = Stat(), luster = Stat(), pattern = Stat(), sourceStoneCount = gem.RequiredSocketLevel }));
            gear.socketedCount = gear.GetUsedSocketCount();

            var runes = i % 3 == 1 ? defense : hero.attackType == AttackType.Magic ? magical : physical;
            int count = Math.Min(gear.runeSlotCount,kit.RuneCount(order[i]));
            gear.magicCapacity = Math.Min(EquipmentProcessingRules.MaxMagicValue,count * 3);
            for (int j = 0; j < count; j++)
            {
                var rune = RuneRegistry.Find("rune_" + runes[j]).CreateInstance();
                if (!RuneSocketSystem.TrySocketRuneDirect(gear, rune, out var error))
                    throw new InvalidOperationException(error);
            }
            if (!slot.Accepts(gear)) throw new InvalidOperationException($"竞技场配装不符 {hero.profession} {gear.displayName}");
            slot.SetHeroItem(gear);
        }
        return hero;
    }
}
