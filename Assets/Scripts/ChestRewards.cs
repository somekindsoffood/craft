using System;
using System.Collections.Generic;
using System.Linq;
using Random = System.Random;
using static ChestRewards.Reward;

// 开箱独立于商店和锻造。箱阶决定属性区间，每一抽的奖励阶决定物品与数量。
internal static class ChestRewards
{
    internal enum Reward { Materials, Gear, Blueprint, Rune, Raw, Gem, GemPlan, Scroll, Supplies, Decoration, Relic, Module, Tool }
    private static readonly string[] labels =
        { "制造材料", "成品装备", "装备图纸", "符文", "原石", "成品宝石", "宝石图纸", "升星卷轴", "加工品", "装饰材料", "圣遗物", "工具模块", "主工具" };
    // 行与 ChestType 一致，列与 Reward 一致。
    private static readonly int[][] weights =
    {
        new[] {11,10,16,9,12,1,5,10,9,4,2,9,2},
        new[] {6,26,20,9,4,1,2,9,8,5,2,6,2},
        new[] {3,4,26,5,4,1,7,15,13,4,3,12,3},
        new[] {4,3,6,8,27,5,17,8,6,4,2,8,2},
        new[] {4,8,14,10,8,3,8,10,9,8,6,9,3},
        new[] {4,5,9,32,8,2,6,9,8,3,3,9,2}
    };
    private static readonly int[] themeCounts = {1,1,2,3};

    internal readonly struct Option
    {
        public readonly Reward reward;
        public readonly int weight;
        public readonly string label;
        public readonly Func<RuneDefinition, bool> rune;
        public readonly EquipmentQuality minimum;
        public readonly Func<EquipmentDefinition, bool> equipment;
        public readonly int? family;

        public Option(Reward reward, int weight, string label = null,
            Func<RuneDefinition, bool> rune = null, EquipmentQuality minimum = EquipmentQuality.Fine,
            Func<EquipmentDefinition, bool> equipment = null, int? family = null)
        {
            this.reward = reward;
            this.weight = weight;
            this.label = label ?? labels[(int)reward];
            this.rune = rune;
            this.minimum = minimum;
            this.equipment = equipment;
            this.family = family;
        }
    }

    private static Option ByType(int weight, RuneType type) =>
        new(Rune, weight, RuneRules.TypeLabel(type) + "符文", d => d.runeType == type);
    private static Option ByOrigin(int weight, RuneOrigin origin) =>
        new(Rune, weight, RuneRules.OriginLabel(origin) + "符文", d => d.origin == origin);
    private static bool Dragon(RuneDefinition d) => d.displayName is "龙牙" or "龙息" or "逆鳞" or "龙珠" or "霜龙";

    private static bool Ranged(EquipmentDefinition d) => d.category is "弓" or "弩" or "火枪" or "大炮";
    private static bool Armor(EquipmentDefinition d) =>
        d.type is EquipmentType.Armor or EquipmentType.Helmet or EquipmentType.Shield;
    private static bool Heavy(EquipmentDefinition d) =>
        d.category is "战兽爪牙" or "战兽护甲" or "战锤" or "战斧" or "大炮";

    // 每行按存档 theme0/1/2 排列。具名品类限定主题抽，普通抽只偏向指定系列。
    internal static readonly Pool[,] Themes =
    {
        {
            new(ChestType.Supplies, "松木", new(Materials,30), new(Blueprint,30), new(Scroll,15), new(Supplies,15), new(Module,10,"材料模块"))
                { gear = d => d.category is "弓" or "法杖" or "长矛" },
            new(ChestType.Arsenal, "赤铜", new(Gear,45), new(Materials,10), new(Decoration,10), new(Blueprint,20), new(Module,15,"锻造模块"))
                { gear = d => d.category is "剑" or "战斧" or "头盔" or "盾牌" },
            new(ChestType.Workshop, "学徒", new(Blueprint,50), new(Scroll,20), new(Supplies,5), new(Module,15), new(Tool,10))
        },
        {
            new(ChestType.Supplies, "青藤", new(Materials,25), ByOrigin(25,RuneOrigin.Nature), new(Raw,20,"森语原石", family:2), new(Blueprint,15), new(Module,15,"材料模块"))
                { gear = d => d.category is "皮甲" or "鞋子" or "弓", series = new[] {2}, race = DecorationRace.Elf },
            new(ChestType.Arsenal, "猎鹰", new(Gear,35,"远程装备",equipment:Ranged), new(Blueprint,35,"远程图纸",equipment:Ranged), ByType(15,RuneType.Battle), new(Module,15,"锻造模块"))
                { gear = Ranged, race = DecorationRace.Elf },
            new(ChestType.Jewels, "琥珀", new(Raw,40), new(GemPlan,30), new(Gem,10), new(Module,15,"宝石模块"), new(Tool,5,"加工主工具"))
                { series = new[] {4,2} }
        },
        {
            new(ChestType.Supplies, "黑铁", new(Materials,20), new(Gear,30,"防具",equipment:Armor), new(Blueprint,20,"防具图纸",equipment:Armor), ByOrigin(15,RuneOrigin.Earth), new(Module,15,"加工模块"))
                { gear = d => d.category is "铠甲" or "装甲" or "盾牌" or "战锤", race = DecorationRace.Dwarf, rune = d => d.runeType == RuneType.Guardian },
            new(ChestType.Arsenal, "战旗", new(Gear,35), ByType(20,RuneType.Battle), ByType(15,RuneType.Guardian), new(Blueprint,20,"制式图纸",equipment:d=>BlueprintCatalog.For(d.id).Level(BlueprintTrait.制式)>=0), new(Module,10,"锻造模块"))
                { gear = d => d.category is "剑" or "战斧" or "长矛" or "护手", race = DecorationRace.Human },
            new(ChestType.Runes, "符文", new(Rune,65), new(Scroll,10), new(Module,20,"符文模块"), new(Tool,5,"魔法主工具")) { gear = d => d.category is "法杖" or "戒指" or "护身符" }
        },
        {
            new(ChestType.Jewels, "冰霜", new(Raw,30,"霜蓝原石",family:1), ByType(25,RuneType.Element), new(Gem,15,"霜蓝宝石",family:1), new(GemPlan,15), new(Module,15,"宝石模块"))
                { gear = d => d.category is "法杖" or "法袍" or "戒指", series = new[] {1}, rune = d => d.origin == RuneOrigin.Void },
            new(ChestType.Dungeon, "黄金", new(Raw,25,"曜金原石",family:4), new(Gear,25,"精良以上装备",minimum:EquipmentQuality.Excellent), new(Decoration,15), new(Module,20,"装饰模块"), new(Tool,5), new(Scroll,10))
                { gear = d => d.category is "戒指" or "护身符" or "铠甲", series = new[] {4}, race = DecorationRace.Human,
                  rune = d => d.origin is RuneOrigin.StarSea or RuneOrigin.Creation },
            new(ChestType.Workshop, "秘匠", new(Blueprint,35), new(Scroll,25), new(Supplies,10), new(Module,20), new(Tool,10))
                { gear = d => d.category is "科学部件" or "强化石", race = DecorationRace.Dwarf }
        },
        {
            new(ChestType.Supplies, "龙骨", new(Materials,20), new(Rune,25,"龙族符文",Dragon), new(Gear,20,"重型装备",equipment:Heavy), new(Blueprint,20,"重型图纸",equipment:Heavy), new(Module,15,"锻造模块"))
                { gear = Heavy, series = new[] {0}, race = DecorationRace.Dwarf },
            new(ChestType.Runes, "血月", ByType(30,RuneType.Curse), ByType(25,RuneType.Destruction), new(Raw,15,"暮紫原石",family:3), new(Module,20,"符文模块"), new(Relic,10))
                { gear = d => d.category is "匕首" or "剑" or "法杖", series = new[] {3,5}, rune = d => d.origin == RuneOrigin.Underworld },
            new(ChestType.Jewels, "星辉", new(Raw,25), new(GemPlan,30), new(Gem,15), new(Module,20,"宝石模块"), new(Tool,10,"加工主工具"))
                { gear = d => d.category is "法杖" or "戒指" or "护身符", series = new[] {5,4}, race = DecorationRace.Elf, rune = d => d.origin == RuneOrigin.StarSea }
        },
        {
            new(ChestType.Runes, "深渊", ByOrigin(25,RuneOrigin.Void), ByOrigin(25,RuneOrigin.Chaos), new(Raw,15,"虚空原石",family:6), new(Relic,15), new(Module,20,"魔法模块"))
                { gear = d => d.category is "匕首" or "法杖" or "法袍", series = new[] {6} },
            new(ChestType.Arsenal, "王冠", new(Gear,30,"精良以上装备",minimum:EquipmentQuality.Excellent), new(Decoration,15), new(Blueprint,25,"特殊图纸",equipment:d=>BlueprintCatalog.For(d.id).Count>0), new(Module,20,"装饰模块"), new(Tool,10))
                { gear = d => d.category is "头盔" or "戒指" or "护身符", race = DecorationRace.Human,
                  rune = d => d.origin == RuneOrigin.Creation || d.runeType == RuneType.Guardian },
            new(ChestType.Dungeon, "万象", new(Blueprint,25), new(Rune,20), new(GemPlan,20), new(Scroll,15), new(Module,15), new(Tool,5))
        },
        {
            new(ChestType.Supplies, "创世", new(Materials,20), ByOrigin(25,RuneOrigin.Creation), new(Raw,15), new(Blueprint,20,"特殊图纸",equipment:d=>BlueprintCatalog.For(d.id).Count>0), new(Relic,10), new(Module,10))
                { series = new[] {0,2} },
            new(ChestType.Arsenal, "圣辉", new(Gear,40,"史诗以上装备",minimum:EquipmentQuality.Epic), ByType(15,RuneType.Guardian), ByType(15,RuneType.Battle), new(Blueprint,15,"英雄图纸",equipment:d=>BlueprintCatalog.For(d.id).Level(BlueprintTrait.英雄)>=0), new(Module,15,"锻造模块"))
                { gear = d => d.type == EquipmentType.Weapon || d.category is "铠甲" or "盾牌", race = DecorationRace.Human, series = new[] {4} },
            new(ChestType.Workshop, "永恒", new(Blueprint,30,"特殊图纸",equipment:d=>BlueprintCatalog.For(d.id).Count>0), new(Scroll,25), new(GemPlan,15), new(Module,15,"四阶模块"), new(Tool,10,"四阶主工具"), new(Relic,5))
        }
    };

    // 装备相对箱阶低一阶、同阶、高一阶。优质至圣灵，单位为万分之一。
    private static readonly int[][] qualities =
    {
        new[] {1780,5400,2400,300,105,15},
        new[] {2920,5000,1800,200, 70,10},
        new[] {4060,4600,1200,100, 35, 5}
    };
    private static readonly int[][] points =
    {
        new[] {20,75, 5, 0}, new[] {15,75,10,0}, new[] {10,75,15,0}, new[] {8,70,20,2},
        new[] { 5,65,26, 4}, new[] { 3,57,33,7}, new[] { 0,50,40,10}
    };
    private static readonly int[][] magic =
    {
        new[] {75,25, 0, 0}, new[] {55,35,10, 0}, new[] {35,40,22, 3}, new[] {25,35,32,8},
        new[] {15,30,40,15}, new[] {10,25,40,25}, new[] { 8,17,40,35}
    };
    private static readonly int[][] rawRanks =
    {
        new[] {100,0,0}, new[] {70,30,0}, new[] {55,35,10}, new[] {40,40,20},
        new[] {30,40,30}, new[] {20,40,40}, new[] {15,30,55}
    };
    private static readonly int[][] gemRanks =
    {
        new[] {100,0,0,0,0}, new[] {85,15,0,0,0}, new[] {60,35,5,0,0}, new[] {35,45,20,0,0},
        new[] {20,40,35,5,0}, new[] {10,30,45,15,0}, new[] {5,20,45,29,1}
    };
    private static readonly int[][] planRanks =
    {
        new[] {100,0,0,0,0}, new[] {60,40,0,0,0}, new[] {30,50,20,0,0}, new[] {10,35,45,10,0},
        new[] {0,20,45,30,5}, new[] {0,10,35,40,15}, new[] {0,0,25,45,30}
    };
    private static readonly (int min, int max)[] rawStats =
        { (10,150), (10,175), (20,200), (30,225), (40,250), (55,275), (70,300) };
    private static readonly (int min, int max)[] gemStats =
        { (40,90), (55,110), (70,135), (90,155), (110,180), (130,200), (150,220) };

    internal static int RollRuneMagic(int rank, Random rng) => 1 + Pick(magic[rank-1],rng);

    private static int Pick(int[] row, Random rng, int total = 100)
    {
        int roll = rng.Next(total);
        for (int i = 0; i < row.Length; i++)
            if ((roll -= row[i]) < 0) return i;
        throw new InvalidOperationException("宝箱权重不足");
    }
    private static T One<T>(IList<T> options, Random rng) => options[rng.Next(options.Count)];

    internal sealed class Pool
    {
        public readonly string name;
        private readonly Option[] themes;
        private readonly int[] themeWeights;
        private readonly int[] common;
        public Func<EquipmentDefinition, bool> gear;
        public int[] series;
        public DecorationRace? race;
        public Func<RuneDefinition, bool> rune;

        public Pool(ChestType type, string name = null, params Option[] themes)
        {
            this.name = name;
            this.themes = themes;
            themeWeights = themes.Select(x => x.weight).ToArray();
            common = weights[(int)type];
            if (common.Length != labels.Length || common.Sum() != 100 || (themes.Length > 0 && themeWeights.Sum() != 100))
                throw new InvalidOperationException($"宝箱权重合计错误 {name}");
        }

        private int ThemeDraws(ChestSize size) => themes.Length == 0 ? 0 : themeCounts[(int)size];

        public void Describe(ChestSize size, List<string> lines)
        {
            if (themes.Length > 0)
            {
                lines.Add($"含 {ThemeDraws(size)} 次主题抽");
                foreach (var option in themes) lines.Add($"{option.label} {option.weight}%");
            }
            lines.Add("通用抽 · 每抽独立决定位阶");
            for (int i = 0; i < common.Length; i += 2)
            {
                string line = $"{labels[i]} {common[i]}%";
                if (i + 1 < common.Length) line += $"    {labels[i+1]} {common[i+1]}%";
                lines.Add(line);
            }
        }

        public string Draw(int tier, ChestSize size, int index, Random rng, BlueprintProficiencyTracker owned,
            List<InventoryItem> items, List<string> blueprints, Action<bool,string> awardPart=null)
        {
            bool Unavailable(string id) => owned.HasBlueprint(id) || blueprints.Contains(id);
            int roll = rng.Next(100);
            int rank = Math.Clamp(tier + (roll < 20 ? -1 : roll < 80 ? 0 : 1), 1, 7);
            bool themed = index < ThemeDraws(size);
            Option option = themed ? themes[Pick(themeWeights,rng)] : new Option((Reward)Pick(common,rng),100);
            string prefix = $"{index + 1}. {(themed ? "主题" : "通用")}抽  ";
            switch (option.reward)
            {
                case Tool:
                case Module:
                    awardPart?.Invoke(option.reward==Tool,option.label);
                    return prefix+option.label;
                case Materials:
                    int count = rng.Next(4,6);
                    var bundle = MaterialBundle(rank,count,rng);
                    var details = new List<string>();
                    foreach (var pair in bundle)
                    {
                        GameItem mat = ItemRegistry.CreateInstance(pair.Key);
                        mat.SetQuality(rng.Next(100) < 5 + rank * 5 ? ItemQuality.Perfect : ItemQuality.Fine);
                        items.Add(mat.ToInventoryItem(pair.Value));
                        string text = $"{mat.QualityLabel}{mat.displayName} ×{pair.Value}";
                        if (details.Count > 0 && details[details.Count-1].Length < 18)
                            details[details.Count-1] += "    " + text;
                        else details.Add("    " + text);
                    }
                    return prefix + $"{rank}阶制造材料（{count} 件配方）\n" + string.Join("\n",details);
                case Supplies:
                    var recipe = One(Recipes(rank),rng);
                    var supplies = EquipmentRefinementRules.GetRequirements(recipe.category, recipe.type, recipe.rank);
                    var kit = new List<string>();
                    foreach (var part in supplies)
                    {
                        int amount = 10 * part.amount;
                        items.Add(ItemRegistry.CreateInstance(part.ItemId).ToInventoryItem(amount));
                        kit.Add($"{part.DisplayName} ×{amount}");
                    }
                    return prefix + $"{rank}阶{recipe.category}精锻 10 次\n    " + string.Join("，",kit);
                case Blueprint:
                    var planDefinition = Equipment(rank,option,rng,Unavailable);
                    if (planDefinition == null)
                    {
                        int amount = EquipmentBlueprintItemRules.ScrollCost(rank);
                        items.Add(ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId).ToInventoryItem(amount));
                        return prefix + $"同阶图纸已集齐，升星卷轴 ×{amount}";
                    }
                    blueprints.Add(planDefinition.id);
                    return prefix + $"{rank}阶图纸：{planDefinition.displayName} ×1";
                case Gear:
                    var definition = Equipment(rank,option,rng);
                    var item = definition.CreateInstance();
                    int quality = (int)EquipmentQuality.Fine + Pick(qualities[rank-tier+1],rng,10000);
                    item.SetQuality((EquipmentQuality)Math.Max((int)option.minimum,quality));
                    item.processingPoints = 2 + Pick(points[rank-1],rng);
                    int limit = item.quality switch
                    {
                        EquipmentQuality.Fine => 7,
                        EquipmentQuality.Excellent => 5,
                        EquipmentQuality.Epic => 3,
                        _ => 1
                    };
                    int copies = limit == 1 ? 1 : rng.Next(1, limit + 1);
                    items.Add(item.ToInventoryItem());
                    for (int i = 1; i < copies; i++) items.Add(item.Duplicate().ToInventoryItem());
                    return prefix + $"{rank}阶{item.QualityLabel}{item.displayName} ×{copies} · 强化点 {item.processingPoints}";
                case Rune:
                    items.Add(ChooseRune(rank,option,rng).CreateInstance().ToInventoryItem());
                    break;
                case Raw:
                case Gem:
                case GemPlan:
                    var stone = Stone(tier,rank,option,Unavailable,rng,out string plan);
                    if (plan != null)
                    {
                        blueprints.Add(plan);
                        return prefix + $"宝石图纸：{GemRegistry.Find(plan).displayName} ×1";
                    }
                    items.Add(stone.ToInventoryItem());
                    return prefix + $"{stone.rank}阶{stone.displayName} ×1";
                case Scroll:
                    items.Add(ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId)
                        .ToInventoryItem(rng.Next(5*rank,8*rank+1)));
                    break;
                case Relic:
                    // 圣遗物与装饰种族均按人类、精灵、矮人排列。最高获得五阶圣遗物。
                    var relic = CraftRelic.Get(Math.Min(rank, CraftRelic.MaxTier), (int)RollRace(rng));
                    items.Add(ItemRegistry.CreateInstance(relic.id).ToInventoryItem());
                    return prefix + $"{relic.Label} · {relic.displayName} ×1  {relic.Effect}";
                case Decoration:
                    int level = rng.Next((rank+1)/2,rank/2+2);
                    var style = RollRace(rng);
                    var decor = ItemRegistry.Definitions.First(d => d.type == ItemType.Decoration &&
                        d.rank == level && d.decorationAttributes.race == style);
                    int unit = decor.decorationAttributes.decorationValue;
                    items.Add(decor.CreateInstance().ToInventoryItem((rng.Next(100*rank,200*rank+1)+unit-1)/unit));
                    break;
                default: throw new ArgumentOutOfRangeException();
            }
            var result = items[items.Count-1];
            return prefix + $"{result.displayName} ×{result.quantity}";
        }

        private DecorationRace RollRace(Random rng) =>
            race.HasValue && rng.Next(100) < 60 ? race.Value : (DecorationRace)rng.Next(3);

        private static List<EquipmentDefinition> Recipes(int rank) =>
            EquipmentRegistry.Definitions.Where(d => d.rank == rank).ToList();

        private EquipmentDefinition Equipment(int rank, Option option, Random rng, Func<string,bool> unavailable = null)
        {
            var all = Recipes(rank);
            if (unavailable != null) all.RemoveAll(d => unavailable(d.id));
            if (all.Count == 0) return null;
            if (option.equipment != null)
            {
                var matching = all.FindAll(d => option.equipment(d));
                return One(matching.Count > 0 ? matching : all, rng);
            }
            if (gear == null || rng.Next(100) >= 60) return One(all, rng);
            var preferred = all.FindAll(d => gear(d));
            return One(preferred.Count == 0 ? all : preferred,rng);
        }

        private RuneDefinition ChooseRune(int rank, Option option, Random rng)
        {
            int cost = RollRuneMagic(rank,rng);
            if (option.rune != null)
            {
                var matches = RuneRegistry.Definitions.Where(option.rune).ToList();
                int delta = matches.Min(d => Math.Abs(d.magic-cost));
                return One(matches.FindAll(d => Math.Abs(d.magic-cost) == delta),rng);
            }
            var all = RuneRegistry.Definitions.Where(d => d.magic == cost).ToList();
            if (rng.Next(100) < 60)
            {
                var preferred = all.FindAll(d => rune?.Invoke(d) == true || themes.Any(t => t.rune?.Invoke(d) == true));
                if (preferred.Count > 0) return One(preferred,rng);
            }
            return One(all,rng);
        }

        private GameItem Stone(int tier, int rank, Option option, Func<string,bool> unavailable, Random rng, out string plan)
        {
            plan = null;
            var table = option.reward == Raw ? rawRanks : option.reward == Gem ? gemRanks : planRanks;
            int level = 1 + Pick(table[rank-1],rng);
            // 原石按位阶连续编号，宝石按系列连续编号。
            string GemId(int s) => $"gem_{5*s+level}";
            var choices = Enumerable.Range(0,RawGemRules.SeriesCount).ToList();
            bool raw = option.reward == Raw;
            if (option.reward == GemPlan)
            {
                var missing = choices.FindAll(s => !unavailable(GemId(s)));
                if (missing.Count > 0) choices = missing;
                else raw = true;
            }
            if (option.family.HasValue && choices.Contains(option.family.Value)) choices = new List<int> {option.family.Value};
            else if (series != null && rng.Next(100) < 60)
            {
                var preferred = choices.FindAll(s => series.Contains(s));
                if (preferred.Count > 0) choices = preferred;
            }
            int family = One(choices,rng);
            if (!raw && option.reward == GemPlan)
            {
                plan = GemId(family);
                return null;
            }
            var range = (raw ? rawStats : gemStats)[tier-1];
            int Stat() => rng.Next(range.min,range.max+1);
            if (raw)
            {
                int number = (Math.Min(3,level)-1)*RawGemRules.SeriesCount + family + 1;
                var stone = ItemRegistry.CreateInstance($"raw_gem_{number}");
                stone.rawGemAttributes = new RawGemAttributes { quality = Stat(), luster = Stat(), pattern = Stat() };
                return stone;
            }
            var gem = GemRegistry.CreateInstance(GemId(family),null);
            gem.SetGemAttributes(new GemAttributes
                { quality = Stat(), luster = Stat(), pattern = Stat(), sourceStoneCount = level });
            return gem;
        }

        // 优先分散装备类别，保留完整配方的用量。最多重抽三次，避免集中到单一主材。
        private static Dictionary<string,int> MaterialBundle(int rank, int count, Random rng)
        {
            var recipes = Recipes(rank);
            Dictionary<string,int> best = null;
            double bestPenalty = double.MaxValue;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                var candidates = new List<EquipmentDefinition>(recipes);
                var bundle = new Dictionary<string,int>();
                for (int i = 0; i < count; i++)
                {
                    var selected = One(candidates,rng);
                    candidates.RemoveAll(d => d.category == selected.category);
                    foreach (var part in selected.materialRequirements)
                    {
                        bundle.TryGetValue(part.id,out int previous);
                        bundle[part.id] = previous + part.amount;
                    }
                }
                double fraction = bundle.Values.Max() / (double)bundle.Values.Sum();
                double penalty = Math.Abs(bundle.Count - Math.Clamp(bundle.Count,6,12)) + Math.Max(0,fraction-0.3)*10;
                if (penalty == 0) return bundle;
                if (penalty >= bestPenalty) continue;
                bestPenalty = penalty;
                best = bundle;
            }
            return best;
        }
    }
}
