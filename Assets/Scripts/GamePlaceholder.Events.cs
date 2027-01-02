using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private PlayerTeam storageTeam;
    private bool viewingBase;
    private InventorySystem TeamBag => activeTeam?.Bag ?? inventory;
    private InventorySystem DisplayedBag => viewingBase ? inventory : (storageTeam ?? activeTeam).Bag;

    private bool DrawStorage(Rect panel)
    {
        storageTeam ??= activeTeam;
        var displayed=DisplayedBag;
        displayed.DrawStockBoard(panel,136,rules:displayed.GearTools!=null);
        bool hidden = displayed.HideStorageControls;
        float left = panel.x + 13, top = panel.y + 14;
        GUI.Label(new Rect(left+9,top,105,32),"查看背包",partySkin.center);
        int index = 0;
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && !hidden;
        foreach (var candidate in playerTeams.Teams)
        {
            if (candidate.Bag == null || (candidate.IsBase && playerTeams.BaseCity == null)) continue;
            bool selected = DisplayedBag == candidate.Bag;
            var slot = new Rect(left,top + 45 + index++ * 72,116,65);
            if (WorkshopChoice(slot, "",selected) && !selected)
            {
                DisplayedBag.CloseDrag();
                viewingBase = candidate.IsBase;
                if (!viewingBase) storageTeam = candidate;
                DisplayedBag.OpenAtFirstPage();
            }
            var name = new Rect(slot.x+5,slot.y+6,slot.width-10,25);
            GUI.Label(name,candidate.IsBase ? "基地仓库" : candidate.Name,selected ? partySkin.onJade : partySkin.center);
            name.y += 26;
            GUI.Label(name,$"{candidate.Bag.Used}/{candidate.Bag.Capacity} 格",selected ? partySkin.onJade : partySkin.center);
        }
        GUI.enabled = enabled;
        panel.xMin += 136;
        var bag = DisplayedBag;
        bag.CollectPending();
        if (hidden) return bag.Draw(panel,partySkin);

        // 视角不改变地图选队。基地页面只提供当前真正驻扎的队伍作为存取对象。
        if (viewingBase && (storageTeam.IsBase || !playerTeams.AtBase(storageTeam)))
            foreach (var team in playerTeams.Teams)
                if (!team.IsBase && playerTeams.AtBase(team)) { storageTeam = team; break; }

        bool atBase = !storageTeam.IsBase && playerTeams.AtBase(storageTeam);
        var field = storageTeam.Bag;
        float x = panel.x + 20;
        if (atBase)
        {
            if (field != bag) field.CollectPending();
            if (inventory != bag) inventory.CollectPending();
            var deposit = new Rect(x,top,172,32);
            if (Step is Lesson.Home or Lesson.Return && HaveCargo)
                Guide(deposit,"把队伍收集的物资存入仓库。");
            if (WorkshopChoice(deposit,storageTeam.Name+"全部入库"))
                if (!field.DepositAll(inventory)) notice = "仓库或材料已满，余下物资留队。";
            if (viewingBase)
            {
                GUI.Label(new Rect(x+182,top,300,32),"Alt 存取对象 · "+storageTeam.Name,partySkin.body);
            }
            else if (field.ExpansionCost > 0)
            {
                GUI.enabled = enabled && gold >= field.ExpansionCost;
                if (TradeButton(new Rect(x+184,top,200,32),$"扩容 +{InventorySystem.ExpansionSlots} 格",field.ExpansionCost))
                    field.Expand(ref gold);
                GUI.enabled = enabled;
            }
        }
        else if (bag.IsWarehouse)
            GUI.Label(new Rect(x,top,360,32),"基地仓库",partySkin.section);
        else
            GUI.Label(new Rect(x,top,360,32),"队伍驻扎基地后可存取物品和扩容",partySkin.body);
        float offset=atBase ? 394 : bag.IsWarehouse ? 108 : 276;
        return bag.Draw(panel,partySkin,false,atBase ? (viewingBase ? field : inventory) : null,
            balance:GoldBalance,hintOffset:offset);
    }
}

public enum LocationEventKind { None, Attack, Seam, Cache, GuardedCache }

// 同一地点只掷一次。事件跟随地点，换队、暂停采集或关闭窗口都不会重抽。
public sealed class LocationEventState
{
    private static readonly int[,] odds = { {8,5,3}, {15,10,8}, {25,20,15}, {40,35,30} };
    private static readonly string[] seamNames = {
        "隐藏矿脉", "隐秘林地", "隐藏兽穴", "远古骨冢", "魔晶核心", "隐秘巢穴", "鲜血源泉", "灵魂裂隙"
    };
    private static readonly int[] minRank = {1,1,2,2,3,4,5};
    private static readonly int[] minCount = {1,1,2,2,3,3,4};
    private static readonly int[] maxCount = {2,3,3,4,5,6,7};
    private static readonly int[,] sizes = { {90,100,100}, {75,97,100}, {55,90,99}, {30,75,95} };
    private readonly System.Random rng;
    private float attackAt, seamAt, cacheAt;
    public int Rank { get; }
    public LocationEventKind Pending { get; private set; }
    public int ExtraPercent { get; private set; }
    public InventoryItem Prize { get; private set; }
    public bool Fighting { get; set; }
    public bool Finished { get; private set; }
    public string SeamName(GatheringLocationState state) => seamNames[(int)state.Definition.resourceType];

    private readonly int wealth = -1;
    public LocationEventState(int seed, GatheringLocationState gathering, int rank, bool tutorial = false, GameCharacter worker = null, int guardGrade=0)
    {
        rng = new System.Random(seed);
        Rank = Mathf.Clamp(rank, 1, 7);
        if (gathering == null)
        {
            int roll = rng.Next(100);
            Pending = roll < 20 ? LocationEventKind.Attack :
                roll < 60 ? LocationEventKind.GuardedCache : LocationEventKind.Cache;
            Prize = TreasureChest.Create(rng.Next(3), Pending == LocationEventKind.Cache ?
                ChestSize.Small : ChestSize.Medium, Rank, rng);
            return;
        }
        int r = wealth = (int)gathering.richness;
        if (tutorial)
        {
            Pending = LocationEventKind.Attack;
            attackAt = seamAt = cacheAt = 2f;
            return;
        }
        float Point(int index, int start, int end) => rng.Next(100) < odds[r,index] ?
            rng.Next(start, end + 1) / 100f : 2f;
        attackAt = Point(0, 15, 39);
        // 首次开始采集时锁定本地点的判定，换人或重新进场不重抽。
        int discovery = TraitPool.WorkBonus(worker, TraitId.寻矿者);
        seamAt = discovery == 0 ? Point(1, 40, 69) :
            rng.Next(10000) < odds[r,1] * (100 + discovery) ? rng.Next(40,70) / 100f : 2f;
        cacheAt = guardGrade>0 ? (rng.Next(100)<5+15*guardGrade ? rng.Next(70,96)/100f : 2f) : Point(2, 70, 95);
    }

    public void Check(GatheringLocationState state, float speed=1f)
    {
        if (state.inExtraSeam || Pending != LocationEventKind.None || Fighting) return;
        float progress = state.miningProgress + 0.00001f;
        if (progress >= attackAt)
        {
            attackAt = 2f;
            Pending = LocationEventKind.Attack;
        }
        else if (progress >= seamAt)
        {
            seamAt = 2f;
            int scale = rng.Next(100);
            ExtraPercent = scale < 60 ? 15 : scale < 90 ? 30 : scale < 99 ? 50 : 100;
            Pending = LocationEventKind.Seam;
        }
        else if (progress >= cacheAt || cacheAt <= 1f && progress + state.ProgressPerCycle*speed >= 1f)
        {
            // 最后一轮前触发，避免枯竭移除尚未处理的箱子。
            cacheAt = 2f;
            int rankRoll = rng.Next(100), size = rng.Next(100), theme = rng.Next(100);
            int tier = Mathf.Clamp(Rank + (rankRoll < 30 ? -1 : rankRoll < 95 ? 0 : 1), 1, 7);
            int r = (int)state.richness;
            Prize = TreasureChest.Create(theme < 65 ? 0 : theme < 75 ? 1 : 2,
                size < sizes[r,0] ? ChestSize.Small : size < sizes[r,1] ? ChestSize.Medium :
                size < sizes[r,2] ? ChestSize.Large : ChestSize.Huge, tier, rng);
            Pending = LocationEventKind.Cache;
        }
    }

    public string Decide(GatheringLocationState state, InventorySystem bag, bool accept, CraftBlessing blessing = null)
    {
        if (Fighting || Pending == LocationEventKind.None || Pending == LocationEventKind.Attack ||
            Pending == LocationEventKind.GuardedCache && accept) return null;
        if (accept && Pending == LocationEventKind.Seam)
        {
            state.extraReserve = Mathf.Max(1, Mathf.RoundToInt(state.maxReserve * ExtraPercent / 100f));
            state.extraQuality = ExtraPercent == 100 ? 15 : ExtraPercent == 50 ? 10 : ExtraPercent == 30 ? 5 : 0;
        }
        string received = accept && Pending == LocationEventKind.Cache
            ? TreasureChest.Award(bag, Prize, blessing) : null;
        Finish(state);
        return received;
    }

    internal void ClearDistrictAttack() { Fighting=false; Pending=LocationEventKind.None; }

    private void Finish(GatheringLocationState state)
    {
        Pending = LocationEventKind.None;
        Prize = null;
        if (state == null) Finished = true;
    }

    private List<GameUnit> guards;
    private int? guardPower;
    public int GuardPower
    {
        get
        {
            if (guardPower.HasValue) return guardPower.Value;
            using var band = BuildGuards();
            guardPower = band.CombatPower;
            return guardPower.Value;
        }
    }
    public GameWarband BuildGuards()
    {
        if (guards == null)
        {
            guards = new List<GameUnit>();
            var candidates = new List<GameUnit>();
            foreach (var unit in UnitRegistry.Units)
                if (wealth >= 0 ? unit.rank == Rank : unit.rank >= minRank[Rank-1] && unit.rank <= Rank) candidates.Add(unit);
            int count = wealth < 0 ? rng.Next(minCount[Rank-1], maxCount[Rank-1]+1)
                : Mathf.Min(7, 1 + (Rank - 1) / 2 + wealth);
            for (int i = 0; i < count; i++)
            {
                var guard = candidates[rng.Next(candidates.Count)].Copy();
                guard.formationCount = wealth < 0
                    ? Mathf.Max(1, Mathf.RoundToInt(guard.maxFormationCount * rng.Next(30,61) / 100f))
                    : Mathf.Clamp(2 * Rank + wealth * 3, 1, guard.maxFormationCount);
                guards.Add(guard);
            }
        }
        var band = new GameWarband("location_guards", "野外袭击者");
        foreach (var guard in guards) band.AddUnit(guard.Copy(), guard.formationCount, guard.formationCount);
        return band;
    }

    public string Resolve(bool victory, GatheringLocationState state, InventorySystem bag, CraftBlessing blessing = null,
        BattleEncounter encounter = null, PlayerTeam team = null)
    {
        if (!Fighting) return "";
        Fighting = false;
        if (!victory) return "守卫仍占据此地，可再次挑战。";
        string reward = "";
        if (state != null)
        {
            var material = GatheringLocationSystem.PickMaterial(state.Definition.resourceType, state.Definition.rank, rng);
            if (material != null)
            {
                var stack = material.CreateInstance().ToInventoryItem(rng.Next(2,6));
                if (encounter != null)
                {
                    encounter.BonusDrops.Add(stack);
                    reward = "额外材料（合入战利品）";
                }
                else
                {
                    reward = stack.displayName + " ×" + stack.quantity;
                    bag.Receive(stack);
                }
            }
            if (rng.NextDouble() * 100 < ArtisanGrowth.ChestChance(10, team)) Prize = TreasureChest.Create(rng.Next(3), ChestSize.Small, Rank, rng);
        }
        if (Prize != null)
        {
            reward += (reward.Length > 0 ? "、" : "") + TreasureChest.Award(bag, Prize, blessing);
        }
        Finish(state);
        return "击败守卫，获得" + reward;
    }
}

public sealed partial class GamePlaceholder
{
    private WorldLocation decision;
    private PlayerTeam decidingTeam;
    private readonly HashSet<WorldLocation> deferred = new();

    private LocationEventState LocationEvents(WorldLocation location, GameCharacter worker = null)
    {
        int seed = settings.seed ^ (location.tile.x * 7919) ^ (location.tile.y * 104729);
        return location.events ??= new LocationEventState(seed, location.gathering,
            location.gathering?.Definition.EncounterRank ?? Mathf.RoundToInt(SiteEquipmentProgress()), worker:worker);
    }

    private void VisitLandmark(WorldLocation location, PlayerTeam team)
    {
        var state = LocationEvents(location);
        if (state.Finished || state.Fighting)
        {
            notice = state.Finished ? "这里已经探索完毕。" : "这里正在交战。";
            return;
        }
        if (state.Pending == LocationEventKind.Attack) BeginEventBattle(team, location);
        else ShowDecision(location, team);
    }

    private void ShowDecision(WorldLocation location, PlayerTeam team)
    {
        deferred.Remove(location);
        if (team != activeTeam || decision != null || battleViewOpen || cityInterfaceOpen ||
            activeBottomTab >= 0 || visitedSite != null || gameSettingsOpen)
        {
            notice = $"{team.Name} 在{location.name}有待处理的发现。";
            return;
        }
        ClearMapSelection();
        contextActionOptions.Clear();
        dragging = false;
        decision = location;
        decidingTeam = team;
    }

    private void DeferDecision()
    {
        if (decision != null) deferred.Add(decision);
        decision = null;
        decidingTeam = null;
    }

    private void CheckDecision()
    {
        if (decision != null)
        {
            if (decidingTeam != activeTeam || decidingTeam.encounter != null ||
                decidingTeam.currentTile != decision.tile || decision.events.Fighting ||
                decision.events.Finished) DeferDecision();
            return;
        }
        if (activeTeam?.encounter != null || activeTeam == null || activeTeam.isMoving ||
            activeBottomTab >= 0 || cityInterfaceOpen || visitedSite != null || battleViewOpen) return;
        var current = activeTeam.playerGatheringLocation;
        if (current?.events != null && current.events.Pending != LocationEventKind.None &&
            current.events.Pending != LocationEventKind.Attack && !deferred.Contains(current))
            ShowDecision(current, activeTeam);
    }

    private void DrawLocationDecision(Rect viewport)
    {
        var location = decision;
        var team = decidingTeam;
        var ev = location.events;
        bool seam = ev.Pending == LocationEventKind.Seam;
        bool challenge = ev.Pending == LocationEventKind.GuardedCache;
        float width = Mathf.Min(548f, viewport.width - 28f);
        var panel = new Rect(viewport.center.x - width/2, viewport.center.y - 116f, width, 232f);
        partySkin.Panel(panel);
        float x = panel.x + 22f, y = panel.y;
        GUI.Label(new Rect(x,y+14,width-110,34),
            seam ? ev.SeamName(location.gathering) : challenge ? "守卫的宝箱" : "隐藏宝箱", headingStyle);
        if (WorkshopChoice(new Rect(panel.xMax-76,y+12,62,30), "关闭"))
        {
            DeferDecision();
            return;
        }
        GUI.Label(new Rect(x,y+60,width-44,25), $"{team.Name} · {location.name}", labelStyle);
        if (!seam) DrawGoodsIcon(new Rect(x,y+88,32,32),ev.Prize);
        GUI.Label(new Rect(seam ? x : x+39,y+92,width-(seam ? 44 : 83),25), seam ?
            $"额外储量 +{ev.ExtraPercent}% ，原有储量采完后继续开采。" :
            $"{ev.Prize.displayName}    领取后存入背包", labelStyle);
        GUI.Label(new Rect(x,y+124,width-44,25), challenge ? "选择挑战后立即开战，胜利获得宝箱。" :
            "关闭可稍后处理。放弃后无法再次获得。", smallStyle);
        float buttonWidth = (width - 68f) / 3;
        if (WorkshopChoice(new Rect(x,y+172,buttonWidth,38), "稍后处理")) DeferDecision();
        if (WorkshopChoice(new Rect(x+buttonWidth+12,y+172,buttonWidth,38), "放弃"))
        {
            ev.Decide(location.gathering, team.Bag, false);
            decision = null;
        }
        if (WorkshopChoice(new Rect(x+2*buttonWidth+24,y+172,buttonWidth,38),
            challenge ? "挑战守卫" : seam ? "继续勘探" : "收取宝箱"))
        {
            decision = null;
            if (challenge) BeginEventBattle(team, location);
            else
            {
                string received = ev.Decide(location.gathering, team.Bag, true, craftBlessing);
                if (seam) guilds?.DiscoverSeam(location.gathering.Definition.rank);
                notice = seam ? "已标记隐藏资源。" : $"{team.Name}获得{received}。";
            }
        }
    }

    private void BeginEventBattle(PlayerTeam team, WorldLocation location)
    {
        var ev = location.events;
        if (team.encounter != null || ev.Fighting ||
            ev.Pending != LocationEventKind.Attack && ev.Pending != LocationEventKind.GuardedCache) return;
        if (decision == location && decidingTeam == team) DeferDecision();
        ev.Fighting = true;
        team.CancelMovement();
        var encounter = new BattleEncounter(BuildPlayerBattleWarband(team), ev.BuildGuards(),
            CreateBattleRules(), gatheringRandom.Next(), team.currentTile, eventLocation: location,
            beforeFirstRound: craftBlessing.ApplyToBattle);
        team.encounter = encounter;
        battleEncounters.Add(encounter);
        CraftAudio.Play(Cue.Battle);
        NotifyBattle(team);
        notice = $"{team.Name} 在{location.name}遭遇守卫！";
    }
}
