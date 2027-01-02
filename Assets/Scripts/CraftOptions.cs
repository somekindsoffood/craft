using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class CraftRelic
{
    public const int MaxTier = 5;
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
    public string Effect => tier == 1 ? "1 阶装备评分 +1，每升一阶少 0.25，最低为 0" :
        $"{2*tier-3} 阶及以下装备评分 +1.5，之后每阶少 0.25";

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
    };

    public static CraftRelic Get(int tier, int variant = 0) =>
        tier >= 1 && tier <= MaxTier && variant >= 0 && variant < VariantsPerTier
            ? entries[(tier - 1) * VariantsPerTier + variant] : null;

    // 旧六阶遗物按原种族归入五阶，旧编号仅在读档和查询时使用。
    internal static string CanonicalId(string id) => id switch
    {
        "craft_relic_6" => Id(MaxTier,0),
        "craft_relic_trumpet" => Id(MaxTier,1),
        "craft_relic_tree" => Id(MaxTier,2),
        _ => id
    };

    public static CraftRelic Find(string id)
    {
        if (id == null || !id.StartsWith("craft_relic_", StringComparison.Ordinal)) return null;
        id = CanonicalId(id);
        foreach (var relic in entries)
            if (relic.id == id) return relic;
        return null;
    }

    public static string Id(int tier, int variant = 0) => Get(tier, variant)?.id;
    public static int Tier(string id) => Find(id)?.tier ?? 0;
    public static float Score(int tier, int equipmentRank) => tier >= 1 && tier <= MaxTier
        ? Mathf.Clamp(1f + .5f * (tier - 1) - .25f * (Math.Max(1, equipmentRank) - 1), 0f, 1.5f) : 0f;
}

public enum BlessingKind { Forge, Battle, Abundance, Luck }

// 各神明独立充能。旧存档的 charge 归锻造之神，读档时释放未完成的制造预留。
[Serializable]
public sealed class CraftBlessing
{
    // 科技由队伍快照统一保存，神明只记录储量和剩余效果。
    [NonSerialized] private GlobalTechnology tree;
    [NonSerialized] private HashSet<BattleSystem> blessedBattles;
    [System.Runtime.Serialization.OptionalField] private bool forgeUpgraded;
    [System.Runtime.Serialization.OptionalField] private int battleTeam;
    [System.Runtime.Serialization.OptionalField] private int battleUses;
    [System.Runtime.Serialization.OptionalField] private float abundance;
    [System.Runtime.Serialization.OptionalField] private float luck;
    [System.Runtime.Serialization.OptionalField] private int charge;
    [System.Runtime.Serialization.OptionalField] private int battleCharge;
    [System.Runtime.Serialization.OptionalField] private int abundanceCharge;
    [System.Runtime.Serialization.OptionalField] private int luckCharge;
    [System.Runtime.Serialization.OptionalField] private double[] fractions;

    // 进度从当前图纸簿实时取得，读档后重新绑定，不在存档中重复保存。
    [NonSerialized] private Func<double> readStage;
    internal void BindBlueprints(BlueprintProficiencyTracker book) => readStage = book.DevelopmentStage;
    public double DevelopmentStage => readStage?.Invoke() ?? 1;
    private static readonly int[] battlePower = { 300, 550, 900, 1450, 2200, 3200, 4500 };
    private static readonly int[] orderValue = { 600, 900, 1700, 3100, 5500, 10000, 18000 };

    private static double AtStage(int[] curve, double stage)
    {
        int lower = Math.Min((int)stage, curve.Length - 1);
        return curve[lower - 1] + (curve[lower] - curve[lower - 1]) * (stage - lower);
    }

    public double BattleReference => AtStage(battlePower, DevelopmentStage);
    private static int OrderMinimum(double stage) => (int)Math.Ceiling(9 - stage);
    public int MinVisitorCharge => OrderMinimum(DevelopmentStage);
    internal double BattleChargeFor(double power) => power <= 0 ? 0 :
        Math.Min(20, 10 * Math.Sqrt(power / BattleReference));

    public void BindTechnology(GlobalTechnology technology)
    {
        tree = technology;
        // 旧版剩余回合转成剩余触发次数，沿用原字段以兼容世界存档。
        luck = Mathf.Clamp(Mathf.Ceil(luck), 0, LuckUses);
        abundanceCharge = Math.Min(abundanceCharge, CapacityFor(BlessingKind.Abundance));
        if (forgeUpgraded)
        {
            tree.Maximize(Technology.ForgeQuality);
            forgeUpgraded = false;
        }
    }

    private int Level(Technology tech) => tree?[tech] ?? 0;
    public float ForgeBonus => forgeUpgraded ? 2f : 1f + 0.5f * Level(Technology.ForgeQuality);
    public float ActiveForgeBonus => Active ? ForgeBonus : 0f;
    public int ForgeUses => 5 + 3 * Level(Technology.ForgeUses);
    public int BattleUses => 1 + Level(Technology.BattleUses);
    public int CritChance => 15 + 5 * Level(Technology.BattlePower);
    public int CritDamage => 20 + 10 * Level(Technology.BattlePower);
    public int AbundanceUses => 1 + Level(Technology.AbundanceDuration);
    public double AbundanceMultiplier => 2 + 0.5 * Level(Technology.AbundancePrice);
    public double VisitorMultiplier => OrdersLeft > 0 ? AbundanceMultiplier : 1;
    public int VisitorReward(int amount) => (int)Math.Round(amount * VisitorMultiplier, MidpointRounding.AwayFromZero);
    public int LuckUses => 1 + Level(Technology.LuckDuration);
    public ChestSize BonusChestSize => (ChestSize)Level(Technology.LuckChance);
    // 旧存档按队伍编号标记待生效状态。读入后把剩余场次转为全队共享。
    [System.Runtime.Serialization.OnDeserialized]
    private void RestoreBattleUses(System.Runtime.Serialization.StreamingContext context)
    {
        if (battleTeam > 0) battleUses = Math.Max(1, battleUses);
        battleTeam = 0;
    }

    public int BattlesLeft => battleUses;
    public int OrdersLeft => Mathf.CeilToInt(abundance);
    public int LuckyChestsLeft => Mathf.CeilToInt(luck);

    public static int Cost(BlessingKind kind) => 100;
    public int CapacityFor(BlessingKind kind) => Cost(kind) * (1 + Level(GlobalTechnology.ChargeTech(kind)));
    public double ChargeRate(BlessingKind kind) => 1 + 0.25 * Level(GlobalTechnology.ChargeTech(kind));
    public bool InEffect(BlessingKind kind) => kind switch
    {
        BlessingKind.Forge => remaining > 0, // 全部已预留时仍在生效
        BlessingKind.Battle => battleUses > 0,
        BlessingKind.Abundance => abundance > 0f,
        BlessingKind.Luck => luck > 0f,
        _ => false
    };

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
    public double StoredCharge(BlessingKind kind) => ChargeFor(kind) + (fractions?[(int)kind] ?? 0);
    public bool AnyReady => Ready(BlessingKind.Forge) || Ready(BlessingKind.Battle) ||
        Ready(BlessingKind.Abundance) || Ready(BlessingKind.Luck);
    public bool IsFull(BlessingKind kind) => ChargeFor(kind) >= CapacityFor(kind);
    public bool Ready(BlessingKind kind) => !InEffect(kind) && ChargeFor(kind) >= Cost(kind);

    // 保留小数，避免单次 +1 在 1.25 倍时每次都被取整。满储量不留溢出。
    public void AddCharge(BlessingKind kind, double amount) => Accumulate(kind, amount * ChargeRate(kind));

    // 与实际入账共用满额截断和小数结转规则，只预览本次增加的整数点数。
    private int ChargeGain(BlessingKind kind, double total) =>
        InEffect(kind) ? 0 : (int)Math.Min(CapacityFor(kind) - ChargeFor(kind), Math.Floor(total + 1e-9));

    public int PreviewVisitorCharge(int value)
    {
        const BlessingKind kind = BlessingKind.Abundance;
        double carry = fractions?[(int)kind] ?? 0;
        return ChargeGain(kind, carry + VisitorCharge(value) * ChargeRate(kind));
    }

    private void Accumulate(BlessingKind kind, double amount)
    {
        if (amount <= 0 || InEffect(kind) || IsFull(kind)) return;
        ref int value = ref Meter(kind);
        int index = (int)kind;
        fractions ??= new double[4];
        double total = fractions[index] + amount;
        int whole = ChargeGain(kind, total);
        value += whole;
        fractions[index] = IsFull(kind) ? 0 : Math.Max(0, total - whole);
    }

    public static int ChargePerChest(ChestSize size) => size switch
    {
        ChestSize.Small => 5,
        ChestSize.Medium => 7,
        ChestSize.Large => 10,
        ChestSize.Huge => 13,
        _ => throw new ArgumentOutOfRangeException(nameof(size))
    };

    public static double ForgeCharge(EquipmentQuality quality) => quality switch
    {
        EquipmentQuality.Qualified => .5,
        EquipmentQuality.Fine or EquipmentQuality.Excellent => 1,
        EquipmentQuality.Epic or EquipmentQuality.Legendary => 1.5,
        EquipmentQuality.Mythic or EquipmentQuality.Holy => 2,
        _ => 0
    };

    public double ForgeRate(bool incense) => ChargeRate(BlessingKind.Forge) + (incense ? .5 : 0);

    public void RecordCraft(EquipmentQuality quality, int count, bool incense = false) =>
        Accumulate(BlessingKind.Forge, count * ForgeCharge(quality) * ForgeRate(incense));

    // 按赐福、招募折算之前的金额计算。开局每项 8–10 点，阶段越高同价订单回充越少。
    public int VisitorCharge(int value)
    {
        if (value <= 0) return 0;
        double stage = DevelopmentStage;
        return Math.Clamp((int)(9 * Math.Sqrt(value / AtStage(orderValue, stage))), OrderMinimum(stage), 10);
    }

    public void CompleteVisitor(int value)
    {
        if (value <= 0) return;
        if (OrdersLeft > 0) abundance = OrdersLeft - 1;
        else AddCharge(BlessingKind.Abundance, VisitorCharge(value));
    }

    internal void ConsumeLuckyChest()
    {
        if (LuckyChestsLeft > 0) luck = LuckyChestsLeft - 1;
    }

    internal void ConvertLegacyDurations()
    {
        abundance = Mathf.Clamp(Mathf.Ceil(abundance/240f),0,AbundanceUses);
        luck = Mathf.Clamp(Mathf.Ceil(luck/240f),0,LuckUses);
    }

    public bool TryActivateAbundance()
    {
        if (!Ready(BlessingKind.Abundance)) return false;
        abundanceCharge -= Cost(BlessingKind.Abundance);
        abundance = AbundanceUses;
        return true;
    }

    public bool TryActivateLuck()
    {
        if (!Ready(BlessingKind.Luck)) return false;
        luckCharge -= Cost(BlessingKind.Luck);
        luck = LuckUses;
        return true;
    }

    public bool TryActivateBattle()
    {
        if (!Ready(BlessingKind.Battle)) return false;
        battleCharge -= Cost(BlessingKind.Battle);
        battleUses = BattleUses;
        return true;
    }

    // 按各队开战顺序占用场次，结算才扣次。并行战斗不能重复使用同一次赐福。
    public void ApplyToBattle(BattleSystem battle)
    {
        if (battleUses <= 0 || battle?.Status != BattleStatus.Running) return;
        blessedBattles ??= new HashSet<BattleSystem>();
        if (blessedBattles.Count >= battleUses || !blessedBattles.Add(battle)) return;
        foreach (var actor in battle.Actors)
        {
            if (actor.team != BattleTeam.Left) continue;
            actor.criticalChance = Mathf.Min(100, actor.criticalChance + CritChance);
            actor.criticalDamage += CritDamage;
        }
    }

    // 由玩家遭遇战的统一结算入口调用。最后一场也要先屏蔽充能，再结束赐福。
    public void SettleBattle(BattleSystem battle)
    {
        if (battle == null || battle.Status is BattleStatus.NotStarted or BattleStatus.Running) return;
        if (blessedBattles?.Remove(battle) == true)
        {
            battleUses--;
            return;
        }
        if (battle.Status != BattleStatus.LeftVictory || InEffect(BlessingKind.Battle)) return;
        double power = 0;
        foreach (var actor in battle.Actors)
        {
            if (actor.team != BattleTeam.Right || actor.StartingHealth <= 0 || actor.stackCount <= 0) continue;
            int defeated = actor.stackCount - actor.RemainingStackCount;
            power += (double)actor.StartingPower * defeated / actor.stackCount;
        }
        AddCharge(BlessingKind.Battle, BattleChargeFor(power));
    }

    // 锻造专用接口，所有工位共用同一批预留次数。
    private int remaining;
    [NonSerialized] private int reserved;

    public int Charge => charge;
    public float Fraction => (float)charge / CapacityFor(BlessingKind.Forge);
    public int Remaining => remaining;
    public int Reserved => reserved;
    public int Available => remaining - reserved;
    public bool Active => Available > 0;
    public bool CanActivate => Ready(BlessingKind.Forge);

    public void AddCharge(int amount) => AddCharge(BlessingKind.Forge, amount);

    public bool TryActivate()
    {
        if (!CanActivate) return false;
        charge -= Cost(BlessingKind.Forge);
        remaining = ForgeUses;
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
    internal readonly ForgePlan plan;
    internal CraftOptions(CraftOptions raw, ForgePlan plan)
    {
        precise=raw.precise;
        relic=raw.relic;
        this.plan=plan;
    }
    public int relicTier => relic?.tier ?? 0;

    public CraftOptions(bool precise, int relicTier) : this(precise, CraftRelic.Get(relicTier)) { }

    public CraftOptions(bool precise, CraftRelic relic)
    {
        this.precise = precise;
        this.relic = relic;
        plan = null;
    }

    public float RelicScore(int equipmentRank) => CraftRelic.Score(relicTier, equipmentRank);
    public float DurationFactor => precise ? (plan?.Moon == true ? 1.4f : 2f) : 1f;

    public int RequiredAmount(BlueprintUpgrades upgrades, int amount)
    {
        return upgrades.RequiredAmount(amount,plan?.MaterialExtra(precise) ?? (precise ? 50 : 0));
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
