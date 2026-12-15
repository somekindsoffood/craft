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
        if (!playerTeams.AtBase(activeTeam))
        {
            viewingBase = false;
            storageTeam = activeTeam;
        }
        bool atBase = playerTeams.AtBase(activeTeam);
        if (storageTeam == null || !playerTeams.AtBase(storageTeam)) storageTeam = activeTeam;
        float x = panel.x + 100f, y = panel.y + 12f;
        var field = storageTeam.Bag;
        field.CollectPending();
        if (DisplayedBag.HideStorageControls) return DisplayedBag.Draw(panel);
        if (atBase)
        {
            if (GUI.Button(new Rect(x, y, 106f, 32f), viewingBase ? storageTeam.Name + "背包" : "基地仓库", buttonStyle))
            {
                DisplayedBag.CloseDrag();
                viewingBase = !viewingBase;
                DisplayedBag.OpenAtFirstPage();
            }
            if (GUI.Button(new Rect(x + 114f, y, 106f, 32f), "全部入库", buttonStyle))
                field.DepositAll(inventory);
            if (playerTeams.TeamCount > 1 && GUI.Button(new Rect(x + 228f, y, 116f, 32f), "切换驻队", buttonStyle))
            {
                DisplayedBag.CloseDrag();
                for (int i = 1; i <= playerTeams.TeamCount; i++)
                {
                    var other = playerTeams.Teams[(storageTeam.Number - 1 + i) % playerTeams.TeamCount + 1];
                    if (!playerTeams.AtBase(other)) continue;
                    storageTeam = other;
                    break;
                }
                viewingBase = false;
                DisplayedBag.OpenAtFirstPage();
                field = storageTeam.Bag;
            }
        }
        bool canExpand = atBase && !viewingBase && field.ExpansionCost > 0;
        if (canExpand)
        {
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && gold >= field.ExpansionCost;
            if (GUI.Button(new Rect(panel.xMax - 304f, y, 180f, 32f),
                $"扩容 +{InventorySystem.ExpansionSlots} 格  {field.ExpansionCost} 金币", buttonStyle))
                field.Expand(ref gold);
            GUI.enabled = enabled;
        }
        float captionX = x + (!atBase ? 0 : playerTeams.TeamCount > 1 ? 352 : 228);
        if (captionX + 138f <= panel.xMax - (canExpand ? 310f : viewingBase ? 250f : 116f))
            GUI.Label(new Rect(captionX, y, 138f, 30f),
                viewingBase ? $"仓库 ↔ {storageTeam.Name}" : storageTeam.Name + "背包", smallStyle);
        return DisplayedBag.Draw(panel, false, atBase ? (viewingBase ? field : inventory) : null);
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
    private readonly bool luckySeam, luckyCache;
    public int Rank { get; }
    public LocationEventKind Pending { get; private set; }
    public int ExtraPercent { get; private set; }
    public InventoryItem Prize { get; private set; }
    public bool Fighting { get; set; }
    public bool Finished { get; private set; }
    public string SeamName(GatheringLocationState state) => seamNames[(int)state.Definition.resourceType];

    public LocationEventState(int seed, GatheringLocationState gathering, int rank)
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
        int r = (int)gathering.richness;
        // 预掷额外的 5% 区间，是否有赐福要到采集进度越过触发点时才判定。
        // 额外触发点使用独立随机源，不改变原种子下的正常事件。
        float Point(int index, int start, int end, out bool needsLuck)
        {
            int margin = rng.Next(100) - odds[r,index];
            needsLuck = index != 0 && margin >= 0 && margin < CraftBlessing.LuckyBonus;
            if (margin < 0) return rng.Next(start, end + 1) / 100f;
            return needsLuck ? new System.Random(seed ^ (index * 7919)).Next(start, end + 1) / 100f : 2f;
        }
        attackAt = Point(0, 15, 39, out _);
        seamAt = Point(1, 40, 69, out luckySeam);
        cacheAt = Point(2, 70, 95, out luckyCache);
    }

    public void Check(GatheringLocationState state, int rewardBonus = 0)
    {
        if (state.inExtraSeam || Pending != LocationEventKind.None || Fighting) return;
        float progress = state.miningProgress + 0.00001f;
        if (progress >= attackAt)
        {
            attackAt = 2f;
            Pending = LocationEventKind.Attack;
            return;
        }
        if (progress >= seamAt)
        {
            seamAt = 2f;
            if (!luckySeam || rewardBonus > 0)
            {
                int scale = rng.Next(100);
                ExtraPercent = scale < 60 ? 15 : scale < 90 ? 30 : scale < 99 ? 50 : 100;
                Pending = LocationEventKind.Seam;
                return;
            }
        }
        if (progress >= cacheAt || cacheAt <= 1f && progress + state.ProgressPerCycle >= 1f)
        {
            // 最后一轮前触发，避免枯竭移除尚未处理的箱子。
            cacheAt = 2f;
            if (luckyCache && rewardBonus == 0) return;
            int rankRoll = rng.Next(100), size = rng.Next(100), theme = rng.Next(100);
            int tier = Mathf.Clamp(Rank + (rankRoll < 30 ? -1 : rankRoll < 95 ? 0 : 1), 1, 7);
            int r = (int)state.richness;
            Prize = TreasureChest.Create(theme < 65 ? 0 : theme < 75 ? 1 : 2,
                size < sizes[r,0] ? ChestSize.Small : size < sizes[r,1] ? ChestSize.Medium :
                size < sizes[r,2] ? ChestSize.Large : ChestSize.Huge, tier, rng);
            Pending = LocationEventKind.Cache;
        }
    }

    public void Decide(GatheringLocationState state, InventorySystem bag, bool accept)
    {
        if (Fighting || Pending == LocationEventKind.None || Pending == LocationEventKind.Attack ||
            Pending == LocationEventKind.GuardedCache && accept) return;
        if (accept && Pending == LocationEventKind.Seam)
        {
            state.extraReserve = Mathf.Max(1, Mathf.RoundToInt(state.maxReserve * ExtraPercent / 100f));
            state.extraQuality = ExtraPercent == 100 ? 15 : ExtraPercent == 50 ? 10 : ExtraPercent == 30 ? 5 : 0;
        }
        if (accept && Pending == LocationEventKind.Cache) bag.Receive(Prize);
        Finish(state);
    }

    private void Finish(GatheringLocationState state)
    {
        Pending = LocationEventKind.None;
        Prize = null;
        if (state == null) Finished = true;
    }

    private List<GameUnit> guards;
    public GameWarband BuildGuards()
    {
        if (guards == null)
        {
            guards = new List<GameUnit>();
            var candidates = new List<GameUnit>();
            foreach (var unit in UnitRegistry.Units)
                if (unit.rank >= minRank[Rank-1] && unit.rank <= Rank) candidates.Add(unit);
            int count = rng.Next(minCount[Rank-1], maxCount[Rank-1]+1);
            for (int i = 0; i < count; i++)
            {
                var guard = candidates[rng.Next(candidates.Count)].Copy();
                guard.formationCount = Mathf.Max(1, Mathf.RoundToInt(guard.maxFormationCount * rng.Next(30,61) / 100f));
                guards.Add(guard);
            }
        }
        var band = new GameWarband("location_guards", "野外袭击者");
        foreach (var guard in guards) band.AddUnit(guard.Copy(), guard.formationCount, guard.formationCount);
        return band;
    }

    public string Resolve(bool victory, GatheringLocationState state, InventorySystem bag, int rewardBonus = 0)
    {
        if (!Fighting) return "";
        Fighting = false;
        if (!victory) return "守卫仍占据此地，可再次挑战。";
        string reward = "";
        if (state != null)
        {
            var material = GatheringLocationSystem.PickMaterial(state.Definition.resourceType, Rank, rng);
            if (material != null)
            {
                var stack = material.CreateInstance().ToInventoryItem(rng.Next(2,6));
                reward = stack.displayName + " ×" + stack.quantity;
                bag.Receive(stack);
            }
            if (rng.Next(100) < 10 + rewardBonus) Prize = TreasureChest.Create(rng.Next(3), ChestSize.Small, Rank, rng);
        }
        if (Prize != null)
        {
            reward += (reward.Length > 0 ? "、" : "") + Prize.displayName;
            bag.Receive(Prize);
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

    private LocationEventState LocationEvents(WorldLocation location)
    {
        int seed = settings.seed ^ (location.tile.x * 7919) ^ (location.tile.y * 104729);
        return location.events ??= new LocationEventState(seed, location.gathering,
            location.gathering?.Definition.rank ?? Mathf.RoundToInt(SiteEquipmentProgress()));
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
                decision.events.Finished || Input.GetKeyDown(KeyCode.Escape)) DeferDecision();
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
        FantasyUITheme.DrawPanel(panel);
        float x = panel.x + 22f, y = panel.y;
        GUI.Label(new Rect(x,y+14,width-110,34),
            seam ? ev.SeamName(location.gathering) : challenge ? "守卫的宝箱" : "隐藏宝箱", headingStyle);
        if (GUI.Button(new Rect(panel.xMax-76,y+12,62,30), "关闭", buttonStyle))
        {
            DeferDecision();
            return;
        }
        GUI.Label(new Rect(x,y+60,width-44,25), $"{team.Name} · {location.name}", labelStyle);
        GUI.Label(new Rect(x,y+92,width-44,25), seam ?
            $"额外储量 +{ev.ExtraPercent}% ，原有储量采完后继续开采。" :
            $"{ev.Prize.displayName}    装备钥匙  {ev.Prize.key.Label}", labelStyle);
        GUI.Label(new Rect(x,y+124,width-44,25), challenge ? "选择挑战后立即开战，胜利获得宝箱。" :
            "关闭可稍后处理。放弃后无法再次获得。", smallStyle);
        float buttonWidth = (width - 68f) / 3;
        if (GUI.Button(new Rect(x,y+172,buttonWidth,38), "稍后处理", buttonStyle)) DeferDecision();
        if (GUI.Button(new Rect(x+buttonWidth+12,y+172,buttonWidth,38), "放弃", buttonStyle))
        {
            ev.Decide(location.gathering, team.Bag, false);
            decision = null;
        }
        if (GUI.Button(new Rect(x+2*buttonWidth+24,y+172,buttonWidth,38),
            challenge ? "挑战守卫" : seam ? "继续勘探" : "收取宝箱", buttonStyle))
        {
            decision = null;
            if (challenge) BeginEventBattle(team, location);
            else
            {
                ev.Decide(location.gathering, team.Bag, true);
                notice = seam ? "已标记隐藏资源。" : "宝箱已交给" + team.Name;
            }
        }
    }

    private void BeginEventBattle(PlayerTeam team, WorldLocation location)
    {
        var ev = location.events;
        if (team.encounter != null || ev.Fighting ||
            ev.Pending != LocationEventKind.Attack && ev.Pending != LocationEventKind.GuardedCache) return;
        if (team == activeTeam)
        {
            if (visitedSite != null) CloseSite();
            if (cityInterfaceOpen) CloseCityInterface();
            if (activeBottomTab >= 0) SetActiveBottomTab(-1);
            DeferDecision();
        }
        ev.Fighting = true;
        team.CancelMovement();
        var encounter = new BattleEncounter(BuildPlayerBattleWarband(team), ev.BuildGuards(),
            CreateBattleRules(), gatheringRandom.Next(), team.currentTile, eventLocation: location,
            beforeFirstRound: battle => craftBlessing.ApplyToBattle(team.Number, battle));
        team.encounter = encounter;
        battleEncounters.Add(encounter);
        notice = $"{team.Name} 在{location.name}遭遇守卫！";
        if (team == activeTeam && !battleViewOpen && !encounter.finished) OpenBattleView(encounter);
    }
}
