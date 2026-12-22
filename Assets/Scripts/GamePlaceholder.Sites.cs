using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private readonly List<WorldLocation> adventureSites = new();
    // 单独维护绘制顺序，避免影响临时地点迁移时的遍历顺序及随机数序列。
    private readonly List<WorldLocation> siteDrawOrder = new();
    private readonly Dictionary<SiteKind, Texture2D> siteLayers = new();
    private readonly Dictionary<SiteKind, Texture2D> siteIcons = new();
    private readonly List<InventoryItem> siteSales = new();
    private System.Random siteRandom;
    private int siteCityIndex;
    private WorldLocation visitedSite;
    private int siteChoice;
    private bool sellingAtSite;
    private Vector2 siteScroll;
    private string siteNotice;
    private float SiteTime => worldTimeSeconds / CityEconomy.GameDayDurationSeconds;
    private bool SiteTest => settings.testScenario == WorldGenerationSettings.SiteTest;

    private void InitializeSites()
    {
        if (settings.IsTestScenario && !SiteTest) return;
        siteRandom = new System.Random(settings.seed ^ 0x31d78fa);
        if (SiteTest)
        {
            gold = 1000000;
            // 用同一支半配发、有伤员的编队验证精炼和治疗。
            var militia = UnitRegistry.CreateInstance("human_militia");
            militia.formationCount = 8;
            militia.injuredCount = 2;
            var sword = EquipmentRegistry.Find("iron_sword_001").CreateInstance();
            sword.SetQuality(EquipmentQuality.Fine);
            militia.EquipEquipment(0, sword, 4);
            activeTeam.Units.AddUnit(militia);
            // 样箱放在行旅测试镇的仓库，给队伍留出原有的交易物资格子。
            var sampleRandom = new System.Random(settings.seed ^ 0x43721);
            for (int tier = 1; tier <= 7; tier++)
            {
                var chest = TreasureChest.Create((tier - 1) % 3, (ChestSize)((tier - 1) % 4), tier, sampleRandom);
                inventory.Receive(chest);
                foreach (var recipe in EquipmentRegistry.Definitions)
                {
                    if (recipe.rank != chest.key.rank || recipe.category != chest.key.category) continue;
                    var gear = recipe.CreateInstance();
                    gear.SetQuality(chest.key.quality);
                    inventory.Receive(gear.ToInventoryItem());
                    break;
                }
            }
            var origin = world.playerSpawnTile ?? activeTeam.currentTile;
            var tiles = new List<Vector2Int>();
            foreach (var candidate in SiteTiles(origin, int.MaxValue)) tiles.Add(candidate.tile);
            bool Fits(SiteKind kind, Vector2Int tile) =>
                AdventureSite.TerrainFor(kind).Allows(world.terrain[tile.y * world.width + tile.x]);
            // 优先给地形要求严格的地点分配附近的格子。
            var kinds = new List<SiteKind>(AdventureSite.Kinds);
            var counts = new Dictionary<SiteKind, int>();
            foreach (var kind in kinds) counts[kind] = tiles.FindAll(tile => Fits(kind, tile)).Count;
            kinds.Sort((a, b) => counts[a] != counts[b] ? counts[a].CompareTo(counts[b]) : a.CompareTo(b));
            foreach (var kind in kinds)
            {
                AdventureSite site = null;
                int copies = kind == SiteKind.Dungeon ? DungeonThemes.Count : Mathf.Max(1, AdventureSite.WonderCount(kind));
                for (int i = 0; i < copies; i++)
                {
                    int index = tiles.FindIndex(tile => Fits(kind, tile));
                    if (index < 0)
                        throw new System.InvalidOperationException($"地点测试地图没有合适地形可放置 {kind}。");
                    site = AddSite(kind, 0, tiles[index], kind == SiteKind.Dungeon ? (DungeonTheme)i : null).site;
                    tiles.RemoveAt(index);
                }
                if (site.kind == SiteKind.Exchange)
                    foreach (var offer in site.offers)
                        TeamBag.AddItem(offer.payment.CreateInstance().ToInventoryItem(3));
                if (site.kind == SiteKind.Caravan)
                    foreach (string category in site.wanted)
                        foreach (var d in EquipmentRegistry.Definitions)
                            if (d.category == category)
                            {
                                TeamBag.AddItem(d.CreateInstance().ToInventoryItem());
                                break;
                            }
            }
            if (tiles.Count > 0) campManager.CreateTestCamp(tiles[0]);
            PrepareSiteSamples();
            return;
        }

        if (settings.tutorial) PlaceTutorialSites();
        int cities = world.regionCities.Count;
        if (cities == 0) return;
        siteCityIndex = siteRandom.Next(cities);
        var permanent = new List<SiteKind>();
        foreach (var kind in AdventureSite.Kinds)
            if (AdventureSite.IsPermanent(kind) && !AdventureSite.IsWonder(kind)) permanent.Add(kind);
        for (int i = 0; permanent.Count > 0 && i < Mathf.Max(permanent.Count, cities); i++)
            SpawnSite(permanent[i % permanent.Count], 0);
        foreach (var kind in AdventureSite.Kinds)
            if (!AdventureSite.IsPermanent(kind)) SpawnSite(kind, 0);
        foreach (var kind in AdventureSite.Kinds)
            for (int i = 0; i < AdventureSite.WonderCount(kind); i++) SpawnSite(kind, 0);
    }

    private void SpawnSite(SiteKind kind, int day, Vector2Int? previous = null)
    {
        for (int attempt = 0; attempt < world.regionCities.Count; attempt++)
        {
            var city = world.regionCities[siteCityIndex++ % world.regionCities.Count];
            var tile = FindSiteTile(city.tile, kind, previous);
            if (!tile.HasValue) continue;
            AddSite(kind, day, tile.Value);
            return;
        }
    }

    // 开局已赠送 1–7 阶普通兵种，不能用玩家的最高兵种位阶衡量进度。
    private static int SiteProfessionRank(GameCharacter person)
    {
        return person.HasProductionProfession ? ArtisanGrowth.RecipeRank(person.level) :
            EquipmentQualityRules.ClampRank(2 * person.rank - 1);
    }

    private float SiteEquipmentProgress()
    {
        // 只取编制投入最多的一支队伍，切换队伍和组建新队都不会拉低地点档位。
        int best = 0;
        foreach (var team in playerTeams.Teams)
            if (!team.IsBase)
                best = Mathf.Max(best, team.CombatCapacity - 5 + team.HeroCapacity - 1 + team.CraftsmanCapacity - 1);
        int researched = playerTeams.TeamCapacity - 1 + best;
        int total = GlobalTechnology.Limit(Technology.Teams) - 1
            + GlobalTechnology.Limit(Technology.Combat) - 5
            + GlobalTechnology.Limit(Technology.Heroes) - 1
            + GlobalTechnology.Limit(Technology.Craftsmen) - 1;
        float player = Mathf.Lerp(1f, 7f, researched / (float)total);
        foreach (var team in playerTeams.Teams)
            foreach (var person in team.Characters.Members)
                player = Mathf.Max(player, SiteProfessionRank(person));

        float npc = AverageCityStrength(player);
        return player + Mathf.Clamp((npc - player) / 3f, -1f, 1f);
    }

    private float EnemyStrength() => campaign == null ? SiteEquipmentProgress() :
        campaign.NpcStrength(AverageCityStrength(campaign.ReferenceStrength));

    private float AverageCityStrength(float fallback)
    {
        // 每座 NPC 城市只计一次，排除野怪营地、野战队和巡逻队。
        int sum = 0, cities = 0;
        foreach (var city in world.regionCities)
        {
            var owner = FactionRegistry.Find(city.ownerFactionId);
            if (owner == null || owner.isPlayer || owner.isEvil) continue;
            int rank = GetCityLevel(city);
            var garrison = FindCityGarrison(owner, city);
            if (garrison != null)
            {
                foreach (var unit in garrison.Members)
                    if (unit.formationCount > 0) rank = Mathf.Max(rank, unit.rank);
                foreach (var person in garrison.Characters)
                    rank = Mathf.Max(rank, SiteProfessionRank(person));
            }
            sum += EquipmentQualityRules.ClampRank(rank);
            cities++;
        }
        return cities == 0 ? fallback : sum / (float)cities;
    }

    // 商品只使用已完成的生产记录和工匠能力，不以 NPC 战斗强度解锁货物。
    private float MerchantProgress()
    {
        int craft = Mathf.Max(1, campaign?.strongestCraft ?? 1);
        int skill = 1;
        foreach (var team in playerTeams.Teams)
            foreach (var person in team.Characters.Members)
                if (person.HasProductionProfession) skill = Mathf.Max(skill, SiteProfessionRank(person));
        float time = Mathf.Lerp(1, 7, (float)(campaign?.elapsedSeconds ?? 0) / (50 * 3600f));
        float target = 0.45f * craft + 0.30f * skill + 0.15f * AverageCityStrength(craft) + 0.10f * time;
        return Mathf.Clamp(target, Mathf.Max(1, craft - 1), Mathf.Min(7, craft + 1));
    }

    private WorldLocation AddSite(SiteKind kind, int day, Vector2Int tile, DungeonTheme? theme = null)
    {
        if (!AdventureSite.TerrainFor(kind).Allows(world.terrain[tile.y * world.width + tile.x]))
            throw new System.InvalidOperationException($"{kind} 不允许放置在 {tile} 的地形上。");
        var site = new AdventureSite(kind, day, siteRandom.Next(), SiteEquipmentProgress, MerchantProgress, theme, inventory.Blueprints.HasBlueprint);
        var location = new WorldLocation { name = site.Name, type = WorldLocationType.Adventure,
            tile = tile, site = site };
        adventureSites.Add(location);
        if (!siteLayers.ContainsKey(kind))
            siteLayers.Add(kind, ProceduralWorldGenerator.CreateSiteLayer(kind));
        siteDrawOrder.Add(location);
        siteDrawOrder.Sort((a, b) => TileCenter(b.tile).y.CompareTo(TileCenter(a.tile).y));
        world.locations.Add(location);
        return location;
    }

    // 从第二圈起按可通行距离由近到远枚举，每个空地仅返回一次。
    private IEnumerable<(Vector2Int tile, bool water, bool mountain)> SiteTiles(
        Vector2Int origin, int maxDistance, Vector2Int? previous = null, int minimumDistance = 2)
    {
        var blocked = new HashSet<Vector2Int>();
        if (previous.HasValue) blocked.Add(previous.Value);
        foreach (var loc in world.locations) blocked.Add(loc.tile);
        foreach (var city in world.regionCities)
            if (city.project != null) blocked.Add(city.project.Tile);
        if (playerTeams != null)
            foreach (var team in playerTeams.Teams) blocked.Add(team.currentTile);
        foreach (var band in mapWarbands) blocked.Add(band.tile);
        var visited = new HashSet<Vector2Int> { origin };
        var queue = new Queue<(Vector2Int tile, int distance)>();
        queue.Enqueue((origin, 0));
        while (queue.Count > 0)
        {
            var (tile, distance) = queue.Dequeue();
            bool water = false, mountain = false;
            foreach (var dir in GetNeighborDirections(tile.x))
            {
                Vector2Int next = tile + dir;
                if (next.x < 0 || next.y < 0 || next.x >= world.width || next.y >= world.height) continue;
                var terrain = world.terrain[next.y * world.width + next.x];
                if (ProceduralWorldGenerator.IsWater(terrain)) { water = true; continue; }
                if (ProceduralWorldGenerator.IsMountain(terrain)) mountain = true;
                if (distance < maxDistance && visited.Add(next)) queue.Enqueue((next, distance + 1));
            }
            if (distance >= minimumDistance && !blocked.Contains(tile)) yield return (tile, water, mountain);
        }
    }

    private Vector2Int? FindSiteTile(Vector2Int origin, SiteKind kind, Vector2Int? previous)
    {
        float bestScore = -1f;
        Vector2Int? best = null;
        foreach (var (tile, water, mountain) in SiteTiles(origin, 10, previous))
        {
            int index = tile.y * world.width + tile.x;
            TerrainType ground = world.terrain[index];
            if (!AdventureSite.TerrainFor(kind).Allows(ground)) continue;
            bool preferred = kind switch
            {
                SiteKind.Watermill => water,
                SiteKind.Windmill => ground is TerrainType.Plains or TerrainType.Garden,
                SiteKind.Mine => mountain || ProceduralWorldGenerator.IsMountain(ground),
                _ => false
            };
            float score = (preferred ? 1f : 0f) + (float)siteRandom.NextDouble();
            if (score <= bestScore) continue;
            best = tile;
            bestScore = score;
        }
        return best;
    }

    private void TickSites()
    {
        float now = SiteTime;
        for (int i = adventureSites.Count - 1; i >= 0; i--)
        {
            WorldLocation loc = adventureSites[i];
            AdventureSite site = loc.site;
            if (site.IsYield) site.RefreshYield(now);
            if (site.kind == SiteKind.MercenaryCamp && now >= site.ReadyAt)
            {
                site.RefreshMercenaries(now);
                if (visitedSite == loc) siteNotice = "新一批雇佣兵已抵达。";
            }
            // 允许已开始的地下城战斗完成结算，到期后禁止新挑战。
            if (site.DungeonBattle != null) continue;
            if (now < site.Expires) continue;
            if (visitedSite == loc)
            {
                CloseSite();
                notice = $"{loc.name} 已离场。";
            }
            if (selectedLocation == loc) ClearMapSelection();
            pendingSelectionOptions.RemoveAll(option => option.location == loc);
            contextActionOptions.RemoveAll(option => option.location == loc);
            foreach (PlayerTeam team in playerTeams.Teams)
            {
                if (team.pendingLocationInteraction != loc) continue;
                team.ClearOrder();
                notice = $"{loc.name} 已离场，{team.Name} 仍将抵达原地块。";
            }
            adventureSites.RemoveAt(i);
            siteDrawOrder.Remove(loc);
            world.locations.Remove(loc);
            int day = Mathf.FloorToInt(now);
            if (activities.extraSites.Remove(loc)) continue;
            if (SiteTest) AddSite(site.kind, day, loc.tile, site.kind == SiteKind.Dungeon ? site.Theme : null);
            else SpawnSite(site.kind, day, loc.tile);
        }
        if (battleViewOpen && (visitedSite?.site.kind is SiteKind.Dungeon or SiteKind.Abyss)) return;
        if (visitedSite != null && !CanVisit(visitedSite)) CloseSite();
    }

    private bool CanVisit(WorldLocation loc) => loc?.site != null && SiteTime < loc.site.Expires &&
        world.locations.Contains(loc) && (IsPlayerAtLocation(loc) ||
            (visitedSite == loc && activeTeam.encounter != null && activeTeam.currentTile == loc.tile)) && !activeTeam.isMoving &&
        activeTeam.displayPos == TileCenter(loc.tile);

    private void VisitSite(WorldLocation loc, PlayerTeam team)
    {
        if (team != activeTeam || activeBottomTab >= 0 || battleViewOpen || cityInterfaceOpen ||
            gameSettingsOpen || !CanVisit(loc))
        {
            notice = $"{team.Name} 需在此地停留并被选中后才能访问。";
            return;
        }
        if (loc.site.kind == SiteKind.Dungeon && !HasDungeonHeroes(team))
        {
            notice = "地下城仅限英雄进入，队伍中没有可出战的英雄。";
            return;
        }
        ClearMapSelection();
        contextActionOptions.Clear();
        dragging = false;
        visitedSite = loc;
        if (loc.site.kind == SiteKind.Watchtower && exploration != null)
        {
            exploration.Reveal(loc.tile, 5, PaintFogTile);
            RecordIntel(loc.tile);
        }
        siteNotice = null;
        SetSiteMode(loc.site.kind == SiteKind.Caravan);
    }

    private void SetSiteMode(bool selling)
    {
        sellingAtSite = selling;
        siteChoice = -1;
        siteScroll = Vector2.zero;
        siteSales.Clear();
        if (selling)
            foreach (var item in TeamBag.GetItems())
                if (visitedSite.site.Quote(item) > 0) siteSales.Add(item);
    }

    private void CloseSite()
    {
        if ((visitedSite?.site.kind is SiteKind.Dungeon or SiteKind.Abyss) && visitedSite.site.AttemptActive && visitedSite.site.DungeonBattle == null)
        {
            visitedSite.site.LeaveDungeon();
            CheckAbyssEnd(visitedSite.site);
            notice = $"已离开{visitedSite.site.Name}，{visitedSite.site.DungeonStatus}。";
        }
        visitedSite = null;
        siteSales.Clear();
    }

    private readonly Dictionary<(WorldLocationType, int), Texture2D> locationLayers = new();

    // 按地点种类缓存，施工、竣工、资源轮换时重新选择对应前景。
    private Texture2D LocationLayer(WorldLocationType type, int variant = 0)
    {
        var key = (type, variant);
        if (locationLayers.TryGetValue(key, out var layer)) return layer;
        string name = type switch
        {
            WorldLocationType.CityBuilding when variant < 0 => "Construction",
            WorldLocationType.CityBuilding => $"Building_{(CityBuildingKind)variant}",
            WorldLocationType.Gathering => $"Gather_{(GatheringResourceType)variant}",
            WorldLocationType.Camp => $"Camp_{(UnitRace)variant}",
            _ => type.ToString()
        };
        return locationLayers[key] = Resources.Load<Texture2D>($"Images/plot/Landmarks/{name}");
    }

    private Texture2D LocationIcon(WorldLocation loc)
    {
        if (loc.construction != null) return BuildingIcon(ConstructionIcon);
        if (loc.building != null) return BuildingIcon(loc.building);
        if (loc.IsSettlement) return CityLayer(loc.race);
        if (loc.site == null)
        {
            if (loc.type == WorldLocationType.Gathering)
                return loc.gathering?.Definition is { } def
                    ? LocationLayer(loc.type, (int)def.resourceType) ?? gatheringTexture : gatheringTexture;
            if (loc.camp?.definition is { } camp)
                return LocationLayer(loc.type, (int)camp.race) ?? landmarkTexture;
            return LocationLayer(loc.type) ?? landmarkTexture;
        }
        SiteKind kind = loc.site.kind;
        if (!siteIcons.TryGetValue(kind, out Texture2D texture))
        {
            texture = Resources.Load<Texture2D>(ProceduralWorldGenerator.SiteResource(kind));
            if (texture == null) texture = Resources.Load<Texture2D>($"Images/plot/Landmarks/{kind}");
            if (texture == null) texture = SiteIcons.Create(kind);
            siteIcons.Add(kind, texture);
        }
        return texture != null ? texture : landmarkTexture;
    }

    private bool InsideSiteTile(Vector2 delta, Rect mapRect)
    {
        float x = Mathf.Abs(delta.x) * world.texture.width / mapRect.width;
        float y = Mathf.Abs(delta.y) * world.texture.height / mapRect.height;
        float v = y / ProceduralWorldGenerator.HexVerticalRadius;
        return v <= 1f && x <= ProceduralWorldGenerator.HexHorizontalStep * (2f - v) / 3f;
    }

    private string SiteCountdown(float deadline)
    {
        int seconds = Mathf.CeilToInt(Mathf.Max(0, deadline - SiteTime) * CityEconomy.GameDayDurationSeconds);
        return $"{seconds / 60:00}:{seconds % 60:00}";
    }

    private string SiteStatus(AdventureSite site) =>
        AdventureSite.IsWonder(site.kind) ? "世界奇观" :
        site.kind == SiteKind.MercenaryCamp ? $"永久  ·  {SiteCountdown(site.ReadyAt)} 后补充" :
        site.DungeonBattle != null ? "地下城  ·  交战中" :
        !site.Permanent ? $"限时  ·  剩余 {SiteCountdown(site.Expires)}" :
        !site.IsYield ? "永久" :
        SiteTime >= site.ReadyAt ? $"可领取 {site.Available:N0} {(site.kind == SiteKind.Watermill ? "金币" : "份物资")}" :
        $"剩余 0  ·  {SiteCountdown(site.ReadyAt)} 后补充";
    private GUIStyle siteTitle, siteText, siteCaption, sitePrice;

    private void DrawSiteWindow(Rect viewport)
    {
        if (!CanVisit(visitedSite)) { CloseSite(); return; }
        var location = visitedSite;
        AdventureSite site = location.site;
        siteTitle ??= new GUIStyle(headingStyle) { fontSize = 22, alignment = TextAnchor.MiddleLeft };
        siteText ??= new GUIStyle(labelStyle) { fontSize = 16, wordWrap = true, alignment = TextAnchor.MiddleLeft };
        siteCaption ??= new GUIStyle(smallStyle) { fontSize = 14, wordWrap = true, alignment = TextAnchor.MiddleLeft };
        sitePrice ??= new GUIStyle(siteText) { alignment = TextAnchor.MiddleRight,
            normal = { textColor = PartySkin.Teal } };
        GUI.DrawTexture(viewport, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
            new Color(0.02f, 0.04f, 0.05f, 0.55f), 0f, 0f);
        bool small = site.IsYield;
        float w = small ? 550 : 790;
        float h = small ? 354 : 514;
        float scale = Mathf.Min(1f, viewport.width / (w + 20f), viewport.height / (h + 20f));
        Matrix4x4 previous = GUI.matrix;
        GameUi.ScaleAt(scale, viewport.center);
        GUI.BeginGroup(new Rect(viewport.center - new Vector2(w, h) * 0.5f, new Vector2(w, h)));
        try
        {
            Rect panel = new Rect(0, 0, w, h);
            partySkin.Panel(panel);
            GUI.DrawTexture(new Rect(22, 14, 68, 68), LocationIcon(location));
            GUI.Label(new Rect(102, 15, small ? 200 : 340, 32), site.Name, siteTitle);
            GUI.Label(new Rect(103, 47, w - 138, 25), site.Description, siteCaption);
            GUI.Label(new Rect(w - 315, 16, Teaching && small ? 151 : 207, 30), $"金币  {gold:N0}", sitePrice);
            if (Teaching && visitedSite != Destination) Guide(new Rect(w-88,15,68,32),"领取成功，关闭地点窗口。");
            if (GUI.Button(new Rect(w - 88, 15, 68, 32), site.AttemptActive ? "离开" : "关闭", mapInfoButtonStyle))
            {
                CloseSite();
                return;
            }
            GUI.DrawTexture(new Rect(22, 88, w - 44, 1), navigationDividerTexture);
            GUI.Label(new Rect(26, 95, 280, 32), SiteStatus(site), siteText);
            if (activeTeam.encounter != null && activeTeam.encounter != site.DungeonBattle)
            {
                if (GUI.Button(new Rect(26, 154, 180, 40), "查看战斗", buttonStyle)) OpenBattleView(activeTeam.encounter);
            }
            else if (site.IsRecruitment) DrawSiteRecruits(site);
            else if (site.kind == SiteKind.Dungeon) DrawDungeon(site);
            else if (site.IsYield) DrawReward(site);
            else if (site.IsMerchant) DrawSiteMarket(site);
            else DrawSiteService(site);
            GUI.Label(new Rect(26, h - 50, w - 52, 36),
                siteNotice ?? (site.kind == SiteKind.Dungeon ? "悬停楼层查看守军。查看入口不消耗次数，点击进入后立即开战。" :
                    $"{activeTeam.Name}  ·  {location.tile.x}, {location.tile.y}"), siteCaption);
        }
        finally
        {
            GUI.EndGroup();
            GUI.matrix = previous;
        }
    }

    private void DrawReward(AdventureSite site)
    {
        bool ready = SiteTime >= site.ReadyAt;
        var reward = site.Reward;
        GUI.Label(new Rect(295, 95, 228, 32), $"每 {site.Period} 天补充", sitePrice);
        partySkin.Panel(new Rect(24, 137, 502, 90), true);
        if (!ready)
            GUI.Label(new Rect(34, 160, 482, 40), "已领完 · 当前库存为 0", partySkin.strong);
        else if (reward == null)
        {
            DrawMapSymbol(new Rect(50, 145, 72, 72), (int)LocationSymbol.Economy, false);
            GUI.Label(new Rect(144, 146, 340, 28), "当前库存", siteCaption);
            GUI.Label(new Rect(144, 174, 340, 36), $"金币 ×{site.GoldReward}", siteTitle);
        }
        else
        {
            var parts = site.supplies;
            float stride = 490f / (1 + parts.Count);
            for (int i = 0; i <= parts.Count; i++)
            {
                var entry = i == 0 ? reward : parts[i - 1];
                string id = entry.item.definitionId;
                int amount = entry.quantity;
                var cell = new Rect(30 + i * stride, 141, stride - 3, 81);
                partySkin.Tile(cell, false, false);
                DrawResource(new Rect(cell.center.x - 26, cell.y + 3, 52, 52),id);
                DemandMark(cell,id);
                GUI.Label(new Rect(cell.x, cell.yMax - 26, cell.width, 24),
                    $"{ItemRegistry.Find(id).displayName} ×{amount}", partySkin.caption);
            }
        }
        DrawProgressBar(new Rect(26, 234, 498, 5), Mathf.Clamp01(1f - (site.ReadyAt - SiteTime) / site.Period));
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && ready;
        string action = site.kind == SiteKind.Watermill ? "领取金币" : site.kind == SiteKind.Mine ? "取走矿物" : "领取材料";
        if (Teaching && visitedSite == Destination) Guide(new Rect(150,256,250,42),action + "。");
        if (GUI.Button(new Rect(150, 256, 250, 42), ready ? action : "等待补充", buttonStyle))
        {
            int beforeClaim = gold;
            if (site.Claim(SiteTime, TeamBag, ref gold, out siteNotice))
            {
                PracticeAction(PracticeEvent.Income,gold-beforeClaim);
                OnGuildSiteAction(site);
                if (Teaching && visitedSite == Destination) AdvanceLesson();
            }
        }
        GUI.enabled = enabled;
    }

    private void DrawCaravanDemand(Rect row, AdventureSite site)
    {
        var types = EquipmentSpecializationRules.Definitions;
        GUI.Label(new Rect(row.x,row.y,40,row.height),"收购",smallStyle);
        float pitch = (row.width-42) / Mathf.Max(1,site.wanted.Count);
        float size = Mathf.Min(row.height,26);
        for (int i=0; i<site.wanted.Count; i++)
        {
            string name = site.wanted[i];
            float x = row.x+42+i*pitch;
            for(int j=0; j<types.Count; j++)
                if(types[j].category == name)
                {
                    partySkin.EquipmentFilterIcon(new Rect(x,row.center.y-size/2,size,size),j+1);
                    break;
                }
            GUI.Label(new Rect(x+size+2,row.y,pitch-size-2,row.height),name,smallStyle);
        }
    }

    private void DrawSiteMarket(AdventureSite site)
    {
        if (site.kind == SiteKind.Caravan)
        {
            DrawCaravanDemand(new Rect(256,94,376,36),site);
            GUI.Label(new Rect(632,94,128,36),$"剩余 {site.RemainingOrders} 件",sitePrice);
        }
        else if (site.BuysItems)
        {
            if (DrawCatalogSelection(new Rect(540, 95, 106, 32), "购买", !sellingAtSite)) SetSiteMode(false);
            if (DrawCatalogSelection(new Rect(654, 95, 106, 32), "出售", sellingAtSite)) SetSiteMode(true);
        }
        else GUI.Label(new Rect(360, 95, 400, 32),
            site.kind == SiteKind.Exchange ? "普通品质  ·  3 份换 2 份" : "本次停留期间限量供应", sitePrice);

        Rect list = new Rect(24, 140, 382, 318);
        int count = sellingAtSite ? siteSales.Count : site.offers.Count;
        if (count == 0)
            GUI.Label(list, site.kind == SiteKind.Caravan && site.RemainingOrders == 0 ? "本次收购已完成" :
                "背包中暂无符合条件的商品", tabStyle);
        const float step = 53;
        float width = list.width - (count * step > list.height ? 18 : 0);
        siteScroll = GUI.BeginScrollView(list, siteScroll, new Rect(0, 0, width, count * step));
        for (int i = 0; i < count; i++)
        {
            float y = i * step;
            if (y + step < siteScroll.y || y > siteScroll.y + list.height) continue;
            AdventureSite.Offer offer = sellingAtSite ? null : site.offers[i];
            InventoryItem item = sellingAtSite ? siteSales[i] : offer.item;
            Rect row = new Rect(0, y, width, step - 3);
            if (DrawCatalogSelection(row, "", i == siteChoice))
            {
                siteChoice = i;
                siteNotice = null;
            }
            string price = sellingAtSite ? $"{site.Quote(item):N0} 金币" : offer.sold ? "已成交" :
                offer.blueprint != null && TeamBag.Blueprints.HasBlueprint(offer.blueprint.id) ? "已获得" :
                offer.payment != null ? $"{offer.payment.displayName} ×3" : $"{offer.price:N0} 金币";
            string title = offer?.blueprint?.name ?? item.displayName + (item.quantity > 1 ? $" ×{item.quantity}" : "");
            DrawGoodsIcon(new Rect(4,y+3,44,44),item,offer?.blueprint?.listingId);
            GUI.Label(new Rect(54,y+1,width-62,24),title,siteText);
            GUI.Label(new Rect(54,y+24,width-184,23),offer?.blueprint?.Label ?? SiteItemType(item),siteCaption);
            float priceWidth = Mathf.Min(122,sitePrice.CalcSize(new GUIContent(price)).x+4);
            if (sellingAtSite || !offer.sold && (offer.blueprint == null || !TeamBag.Blueprints.HasBlueprint(offer.blueprint.id)))
                DrawResource(new Rect(width-priceWidth-31,y+25,21,21),offer?.payment?.id ?? CoinId);
            GUI.Label(new Rect(width-priceWidth-7,y+23,priceWidth,24),price,sitePrice);
        }
        GUI.EndScrollView();

        partySkin.Panel(new Rect(418, 140, 348, 318), true);
        if (siteChoice < 0 || siteChoice >= count)
        {
            GUI.DrawTexture(new Rect(532, 192, 120, 120), LocationIcon(visitedSite));
            GUI.Label(new Rect(430, 332, 324, 48), sellingAtSite ? "选择背包中的物品查看报价" :
                site.kind == SiteKind.Exchange ? "选择材料查看兑换条件" : "选择商品查看详情", tabStyle);
            return;
        }
        AdventureSite.Offer chosen = sellingAtSite ? null : site.offers[siteChoice];
        InventoryItem current = sellingAtSite ? siteSales[siteChoice] : chosen.item;
        if (chosen?.blueprint is BlueprintOffer plan)
        {
            DrawGoodsIcon(new Rect(435,156,74,74),null,plan.listingId);
            GUI.Label(new Rect(520, 153, 229, 50), plan.name, siteText);
            GUI.Label(new Rect(520, 201, 229, 34), plan.Label, siteCaption);
            GUI.Label(new Rect(435, 249, 314, 84), TeamBag.Blueprints.HasBlueprint(plan.id) ? "已获得此配方，无需重复购买。" : "购买后自动学习，永久解锁此配方。", siteCaption);
        }
        else DrawSiteItem(current, 435, 148, 314);
        bool paid = chosen?.payment != null;
        string detail = sellingAtSite ? (TeamBag.Counter?.IsListed(current) == true ? "出售后将撤销铁匠铺待售标记" : "确认后交付所选整组物品") :
            paid ? $"需普通{chosen.payment.displayName} ×3   持有 {TeamBag.GetQuantity(chosen.payment.id, ItemQuality.Normal)}" :
            $"购买数量  ×{current?.quantity ?? 1}";
        if (paid) DrawResource(new Rect(435,350,32,32),chosen.payment.id);
        GUI.Label(new Rect(paid ? 472 : 435,350,paid ? 277 : 314,36),detail,siteCaption);
        bool owned = !sellingAtSite && chosen?.blueprint != null && TeamBag.Blueprints.HasBlueprint(chosen.blueprint.id);
        string action = sellingAtSite ? $"确认出售   +{site.Quote(current):N0} 金币" :
            chosen.sold ? "已成交" : owned ? "已获得" : paid ? "确认兑换" : $"购买   {chosen.price:N0} 金币";
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && !owned && (sellingAtSite || !chosen.sold);
        if (GUI.Button(new Rect(435, 396, 314, 44), action, buttonStyle))
        {
            if (sellingAtSite)
            {
                int beforeSale = gold;
                if (site.Sell(current, SiteTime, TeamBag, ref gold, out siteNotice, craftBlessing))
                {
                    PracticeAction(PracticeEvent.Income,gold-beforeSale);
                    OnGuildSiteAction(site);
                    SetSiteMode(true);
                }
            }
            else if (site.Buy(chosen, SiteTime, TeamBag, ref gold, out siteNotice))
            {
                OnGuildSiteAction(site);
                siteChoice = -1;
            }
        }
        GUI.enabled = enabled;
    }

    private static string SiteItemType(InventoryItem entry)
    {
        if (entry.equipment != null) return $"{entry.equipment.rank} 阶  ·  {entry.equipment.QualityLabel}";
        GameItem item = entry.item;
        if (CraftRelic.Find(item.definitionId) is CraftRelic relic) return relic.Label;
        if (item.quality == ItemQuality.None) return $"{item.rank} 阶  ·  {item.TypeLabel}";
        return $"{item.rank} 阶  ·  {item.QualityLabel}  ·  {item.TypeLabel}";
    }

    private void DrawSiteItem(InventoryItem entry, float x, float y, float width)
    {
        EquipmentItem gear = entry.equipment;
        GameItem item = entry.item;
        string info = "";
        if (gear != null)
        {
            info = $"{gear.category}   强化点 {gear.processingPoints}   {gear.SocketLabel}\n{gear.CombatStats.Format()}";
        }
        else if (item.type == ItemType.Gem)
        {
            info = item.gemAttributes?.Format() + "\n" + BoundGemSkill.DescribeItem(item);
        }
        else if (item.type == ItemType.RawGem)
        {
            info = RawGemRules.AttributeText(item);
        }
        else if (item.type == ItemType.Rune && item.runeAttributes != null)
        {
            var lines = new List<string>();
            item.runeAttributes.AppendTooltipLines(lines);
            info = string.Join("\n", lines);
        }
        else if (CraftRelic.Find(item.definitionId) is CraftRelic relic)
            info = $"{relic.Effect}\n{relic.lore}";
        else if (item.definitionId == EquipmentBlueprintItemRules.ScrollId) info = "升级已学习的图纸，每次消耗图纸位阶 × 5 张。";
        else info = $"背包中同品质数量  {TeamBag.GetQuantity(item.definitionId, item.quality)}";
        var art = new Rect(x, y + 8, 74, 74);
        DrawGoodsIcon(art,entry);
        GUI.Label(new Rect(x + 85, y + 5, width - 85, 50), entry.displayName, siteText);
        GUI.Label(new Rect(x + 85, y + 53, width - 85, 34), SiteItemType(entry), siteCaption);
        GUI.DrawTexture(new Rect(x, y + 94, width, 1), navigationDividerTexture);
        GUI.Label(new Rect(x, y + 101, width, 98), info, siteCaption);
    }
}
