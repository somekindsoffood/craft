using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class CraftRelic
{
    public const int MaxTier = 6;
    public const int VariantsPerTier = 3;
    public readonly string id;
    public readonly int tier;
    public readonly UnitRace race;
    public readonly string displayName;
    public readonly string lore;

    public string RaceLabel => race switch
    {
        UnitRace.Human => "人类",
        UnitRace.Elf => "精灵",
        UnitRace.Dwarf => "矮人",
        _ => race.ToString()
    };
    public int Value => EconomyRules.RewardValue(tier);
    public string Label => $"{tier}阶{RaceLabel}圣遗物";
    public string Effect => $"制造装备时消耗一件，品质评分 +{Score(tier):0.##}";

    private CraftRelic(string id, int tier, UnitRace race, string displayName, string lore)
    {
        this.id = id;
        this.tier = tier;
        this.race = race;
        this.displayName = displayName;
        this.lore = lore;
    }

    // 每阶按人类、精灵、矮人排列。沿用存档 ID，旧龙骑士遗物对应精灵，矮人保留原 ID。
    private static readonly CraftRelic[] entries =
    {
        new("craft_relic_1", 1, UnitRace.Human, "赤狮盾徽", "盾牌早已朽烂，铜狮背后还歪歪扭扭地刻着小公主的名字。"),
        new("craft_relic_dove", 1, UnitRace.Elf, "银叶发簪", "簪尾折断了，银叶上却还留着第一场秋霜的纹路。"),
        new("craft_relic_manna", 1, UnitRace.Dwarf, "矿工铜环", "铜环被落石砸扁了。贴近岩壁，偶尔能听见三声轻叩。"),

        new("craft_relic_2", 2, UnitRace.Human, "游骑马刺", "王城陷落那晚，老骑士跑丢了一只马刺，怀里还抱着个孩子。"),
        new("craft_relic_almond", 2, UnitRace.Elf, "晨露耳坠", "只剩左耳的一枚。水晶裂缝里，一滴晨露藏着整片森林的倒影。"),
        new("craft_relic_bethel", 2, UnitRace.Dwarf, "寻脉指环", "戒面上的秘银针折了半截，针尖仍指向群山深处。"),

        new("craft_relic_3", 3, UnitRace.Human, "禁卫断剑", "剑尖留在了城门的绞盘里，替最后一骑多争取了片刻。"),
        new("craft_relic_sea", 3, UnitRace.Elf, "逐风弓梢", "半截白蜡木弓，风穿过旧弦槽时，会吹出巡林人的暗号。"),
        new("craft_relic_bethlehem", 3, UnitRace.Dwarf, "黑铁护目镜", "左镜片碎了，右镜片上刻着通往山腹的十二道岔路。"),

        new("craft_relic_4", 4, UnitRace.Human, "蔷薇胸针", "流亡的公主用折断的针尖，在酒馆的木桌上刻出了王城的密道。"),
        new("craft_relic_eden", 4, UnitRace.Elf, "月桂残冠", "林中最后一位女王留下的半顶桂冠，枝条的断口泛着月光。"),
        new("craft_relic_jericho", 4, UnitRace.Dwarf, "熔火臂铠", "矮人炉匠留下的左臂铠，熔穿的掌心嵌着一粒跳动的星陨铁。"),

        new("craft_relic_5", 5, UnitRace.Human, "摄政印戒", "裂开的戒面曾在两封信上合成一对赤狮。一封召集旧部，一封劝降守军。"),
        new("craft_relic_seal", 5, UnitRace.Elf, "星辉断弦", "精灵射手在漫长的极夜里射出了最后一箭，断弦上缠着几缕星光。"),
        new("craft_relic_seraph", 5, UnitRace.Dwarf, "裂山锤首", "锤柄断在最后一击。山壁轰然洞开，露出一座仍在运转的铸城。"),

        new("craft_relic_6", 6, UnitRace.Human, "末代王冠", "末代女王收复故土后，命金匠用老骑士的铜盾徽补上了王冠的缺口。"),
        new("craft_relic_trumpet", 6, UnitRace.Elf, "永夜蝶翼冠", "冠上只剩一片蝶翼。展开时，翅脉之间浮现出故乡失落的星空。"),
        new("craft_relic_tree", 6, UnitRace.Dwarf, "山王的独眼镜", "透过缺了一角的镜片，能看见铸城门前的小矿工正举镐轻叩。"),
    };

    public static CraftRelic Get(int tier, int variant = 0) =>
        tier >= 1 && tier <= MaxTier && variant >= 0 && variant < VariantsPerTier
            ? entries[(tier - 1) * VariantsPerTier + variant] : null;

    public static CraftRelic Find(string id)
    {
        if (id == null || !id.StartsWith("craft_relic_", StringComparison.Ordinal)) return null;
        foreach (var relic in entries)
            if (relic.id == id) return relic;
        return null;
    }

    public static string Id(int tier, int variant = 0) => Get(tier, variant)?.id;
    public static int Tier(string id) => Find(id)?.tier ?? 0;
    public static float Score(int tier) => tier >= 1 && tier <= MaxTier ? tier * 0.25f : 0f;
}

public enum BlessingKind { Forge, Battle, Abundance, Luck }

// 各神明独立充能。旧存档的 charge 归锻造之神，读档时释放未完成的制造预留。
[Serializable]
public sealed class CraftBlessing
{
    public const int Capacity = 100;
    public const int UsesPerActivation = 5;
    [System.Runtime.Serialization.OptionalField] private bool forgeUpgraded;
    public bool ForgeUpgraded => forgeUpgraded;
    public float ForgeBonus => forgeUpgraded ? 1f : 0.5f;
    public float ActiveForgeBonus => Active ? ForgeBonus : 0f;

    public bool TryUpgradeForge()
    {
        if (forgeUpgraded) return false;
        forgeUpgraded = true;
        return true;
    }

    public const float Duration = 120f;
    public const int LuckyBonus = 5;
    [System.Runtime.Serialization.OptionalField] private int battleTeam;
    [System.Runtime.Serialization.OptionalField] private float abundance;
    [System.Runtime.Serialization.OptionalField] private float luck;

    public int BattleTeamNumber => battleTeam;
    public float AbundanceSeconds => abundance;
    public float LuckSeconds => luck;
    public int RewardBonus => luck > 0f ? LuckyBonus : 0;
    [System.Runtime.Serialization.OptionalField] private int charge;
    [System.Runtime.Serialization.OptionalField] private int battleCharge;
    [System.Runtime.Serialization.OptionalField] private int abundanceCharge;
    [System.Runtime.Serialization.OptionalField] private int luckCharge;

    private ref int Meter(BlessingKind kind)
    {
        switch (kind)
        {
            case BlessingKind.Forge: return ref charge;
            case BlessingKind.Battle: return ref battleCharge;
            case BlessingKind.Abundance: return ref abundanceCharge;
            case BlessingKind.Luck: return ref luckCharge;
            default: throw new ArgumentOutOfRangeException(nameof(kind));
        }
    }

    public int ChargeFor(BlessingKind kind) => Meter(kind);
    public bool IsFull(BlessingKind kind) => ChargeFor(kind) == Capacity;

    public void AddCharge(BlessingKind kind, int amount)
    {
        if (amount <= 0) return;
        ref int value = ref Meter(kind);
        value += Math.Min(amount, Capacity - value);
    }

    public void Tick(float seconds)
    {
        if (seconds <= 0f) return;
        abundance = Mathf.Max(0f, abundance - seconds);
        luck = Mathf.Max(0f, luck - seconds);
    }

    public bool TryActivateAbundance()
    {
        if (!IsFull(BlessingKind.Abundance) || abundance > 0f) return false;
        abundanceCharge = 0;
        abundance = Duration;
        return true;
    }

    public bool TryActivateLuck()
    {
        if (!IsFull(BlessingKind.Luck) || luck > 0f) return false;
        luckCharge = 0;
        luck = Duration;
        return true;
    }

    public bool TryActivateBattle(PlayerTeam team)
    {
        if (!IsFull(BlessingKind.Battle) || battleTeam != 0 || team == null || !team.CanFight || team.encounter != null)
            return false;
        battleCharge = 0;
        battleTeam = team.Number;
        return true;
    }

    // 在首回合技能触发前，仅修改本场战斗的临时角色。
    public void ApplyToBattle(int teamNumber, BattleSystem battle)
    {
        if (battleTeam == 0 || battleTeam != teamNumber || battle.Status != BattleStatus.Running) return;
        foreach (var actor in battle.Actors)
        {
            if (actor.team != BattleTeam.Left) continue;
            actor.criticalChance = Mathf.Min(100, actor.criticalChance + 15);
            actor.criticalDamage += 20;
        }
        battleTeam = 0;
    }

    // 锻造专用接口，所有工位共用同一批预留次数。
    private int remaining;
    [NonSerialized] private int reserved;

    public int Charge => charge;
    public float Fraction => (float)charge / Capacity;
    public int Remaining => remaining;
    public int Reserved => reserved;
    public int Available => remaining - reserved;
    public bool Active => Available > 0;
    public bool CanActivate => IsFull(BlessingKind.Forge) && remaining == 0;

    // 预留给任务等系统。允许在上一轮生效期间积攒下一轮，不叠加激活。
    public void AddCharge(int amount) => AddCharge(BlessingKind.Forge, amount);

    public bool TryActivate()
    {
        if (!CanActivate) return false;
        charge = 0;
        remaining = UsesPerActivation;
        return true;
    }

    internal bool Reserve()
    {
        if (!Active) return false;
        reserved++;
        return true;
    }

    internal void Release(bool completed)
    {
        if (reserved == 0) return;
        reserved--;
        if (completed) remaining--;
    }
}

// 当前图纸的选择。入队后只使用任务保存的副本。
public readonly struct CraftOptions
{
    public readonly bool precise;
    public readonly CraftRelic relic;
    public int relicTier => relic?.tier ?? 0;

    public CraftOptions(bool precise, int relicTier) : this(precise, CraftRelic.Get(relicTier)) { }

    public CraftOptions(bool precise, CraftRelic relic)
    {
        this.precise = precise;
        this.relic = relic;
    }

    public float RelicScore => CraftRelic.Score(relicTier);
    public float DurationFactor => precise ? 2f : 1f;

    public int RequiredAmount(BlueprintUpgrades upgrades, int amount)
    {
        int normal = upgrades.RequiredAmount(amount);
        return precise ? Mathf.CeilToInt(normal * 1.5f) : normal;
    }

    public int RelicStock(InventorySystem inventory) => relicTier == 0
        ? int.MaxValue : inventory.GetConsumableQuantity(relic.id);

    // 圣遗物单独计分，在材料加权计算完毕后才加入取消时的返还清单。
    public bool TakeRelic(InventorySystem inventory, List<InventoryItem> refunds)
    {
        if (relicTier == 0) return true;
        if (!inventory.TryConsumeItem(relic.id, 1, out var spent)) return false;
        refunds.AddRange(spent);
        return true;
    }
}
