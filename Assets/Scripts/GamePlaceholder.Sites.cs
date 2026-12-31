using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private readonly List<WorldLocation> adventureSites = new();
    // 单独维护绘制顺序，避免影响临时地点迁移时的遍历顺序及随机数序列。
    private readonly List<WorldLocation> siteDrawOrder = new();
    private readonly Dictionary<SiteKind, Texture2D> siteIcons = new();
    private readonly List<InventoryItem> siteSales = new();
    private System.Random siteRandom;
    private int siteCityIndex;
    private WorldLocation visitedSite;
    private WorldLocation ActiveVisit => selectedIncident?.Visit ?? visitedSite;
    private int siteChoice;
    private int visitShelfPage, visitBuyCount=1;
    private Vector2 siteScroll;
    private string siteNotice;
    private float SiteTime => worldTimeSeconds / CityEconomy.GameDayDurationSeconds;
    private void InitializeSites()
    {
        if (DistrictMode) { InitializeDistrictLandmarks(); return; }
        siteRandom = new System.Random(settings.seed ^ 0x31d78fa);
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
        if (DistrictMode) return;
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
        int researched = DistrictMode ? 0 : playerTeams.TeamCapacity - 1 + best;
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
        int skill = blacksmithWorkshop?.Artisan is GameCharacter smith ? ArtisanGrowth.HighestBaseTier(smith) : 1;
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
        var site = new AdventureSite(kind, day, siteRandom.Next(), SiteEquipmentProgress, MerchantProgress, theme, inventory.Blueprints.HasBlueprint, buyer:inventory);
        var location = new WorldLocation { name = site.Name, type = WorldLocationType.Adventure,
            tile = tile, site = site };
        adventureSites.Add(location);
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
            SpawnSite(site.kind, day, loc.tile);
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
        ResetSiteSelection();
    }

    private void ResetSiteSelection()
    {
        siteChoice = -1;
        siteScroll = Vector2.zero;
        siteSales.Clear();
        ResetVisitMarket();
    }

    private void CloseSite()
    {
        if ((visitedSite?.site.kind is SiteKind.Dungeon or SiteKind.Abyss) && visitedSite.site.AttemptActive && visitedSite.site.DungeonBattle == null)
        {
            visitedSite.site.LeaveDungeon();
            CheckAbyssEnd(visitedSite.site);
            notice = $"已离开{visitedSite.site.Name}，{visitedSite.site.DungeonStatus}。";
        }
        if(visitedSite?.site.IsMerchant==true) ResetVisitMarket();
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
        if(loc.site.kind==SiteKind.Dungeon) return DungeonArt(loc.site.Theme);
        return SiteArtwork(loc.site.kind);
    }

    private readonly Texture2D[] dungeonArt=new Texture2D[DungeonThemes.Count];

    private Texture2D DungeonArt(DungeonTheme theme)
    {
        int i=(int)theme;
        if(dungeonArt[i]) return dungeonArt[i];
        var sheet=Resources.Load<Texture2D>("UI/ThemeGates");
        int side=sheet.width/3;
        var art=new Texture2D(side,side,TextureFormat.RGBA32,true)
        {
            name=theme.ToString(),wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,mipMapBias=-.65f
        };
        art.SetPixels(sheet.GetPixels(i%3*side,(1-i/3)*side,side,side));
        art.Apply(true,true);
        return dungeonArt[i]=art;
    }

    private Texture2D SiteArtwork(SiteKind kind)
    {
        if (!siteIcons.TryGetValue(kind, out Texture2D texture))
        {
            texture = kind==SiteKind.Caravan ? Resources.Load<Texture2D>("UI/CaravanOffer") :
                Resources.Load<Texture2D>(ProceduralWorldGenerator.SiteResource(kind));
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
        return $"{Mathf.CeilToInt(Mathf.Max(0, deadline - SiteTime))} 天";
    }

    private string SiteStatus(AdventureSite site) =>
        AdventureSite.IsWonder(site.kind) ? "世界奇观" :
        site.kind == SiteKind.MercenaryCamp ? $"永久  ·  {SiteCountdown(site.ReadyAt)} 后补充" :
        site.DungeonBattle != null ? "地下城  ·  交战中" :
        !site.Permanent ? $"限时  ·  剩余 {SiteCountdown(site.Expires)}" :
        !site.IsYield ? "永久" :
        SiteTime >= site.ReadyAt ? $"可领取 {site.Available:N0} {(site.kind == SiteKind.Watermill ? "金币" : "份物资")}" :
        $"剩余 0  ·  {SiteCountdown(site.ReadyAt)} 后补充";
    private void SitePortrait(Rect area, WorldLocation location)
    {
        var site = location.site;
        if (selectedIncident?.Visit != location || site.kind == SiteKind.Caravan)
            GUI.DrawTexture(area, LocationIcon(location), ScaleMode.ScaleToFit);
        else if (site.IsRecruitment && site.recruits.Count > 0)
            GUI.DrawTexture(area, GetUnitPortrait(site.recruits[0].unit), ScaleMode.ScaleToFit);
        else HallGlyph(area, VisitorSign(site));
    }

    private GUIStyle siteTitle, siteText, siteCaption, sitePrice;

    private void DrawSiteWindow(Rect viewport,DistrictIncident visit=null)
    {
        if (visit==null && !CanVisit(visitedSite)) { CloseSite(); return; }
        var location = visit?.Visit ?? visitedSite;
        AdventureSite site = location.site;
        siteTitle ??= new GUIStyle(headingStyle) { fontSize = 22, alignment = TextAnchor.MiddleLeft };
        siteText ??= new GUIStyle(labelStyle) { fontSize = 16, wordWrap = true, alignment = TextAnchor.MiddleLeft };
        siteCaption ??= new GUIStyle(smallStyle) { fontSize = 14, wordWrap = true, alignment = TextAnchor.MiddleLeft };
        sitePrice ??= new GUIStyle(siteText) { alignment = TextAnchor.MiddleRight,
            normal = { textColor = PartySkin.Teal } };
        PartySkin.Tint(siteTitle,PartySkin.Teal);
        PartySkin.Tint(siteText,PartySkin.Ink);
        PartySkin.Tint(siteCaption,PartySkin.Muted);
        PartySkin.Tint(sitePrice,PartySkin.Teal);
        if(site.IsMerchant)
        {
            partySkin.Panel(viewport,true);
            DrawSiteMarket(viewport,location,visit);
            return;
        }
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
            SitePortrait(new Rect(22, 11, 70, 70), location);
            GUI.Label(new Rect(102, 15, small ? 188 : 218, 32), visit?.name ?? site.Name, siteTitle);
            if (visit!=null)
            {
                var symbol = new Rect(100,48,30,30);
                HallGlyph(symbol,site.IsRecruitment ? Seal.Recruit : site.kind == SiteKind.Refinery ? Seal.Training : Seal.Market);
                if (symbol.Contains(Event.current.mousePosition)) craftTip=site.Description;
                GUI.Label(new Rect(138,44,w-170,37),site.Description,siteCaption);
            }
            else GUI.Label(new Rect(103, 47, w - 138, 25), site.Description, siteCaption);
            CityStat(new Rect(w-248,15,150,31),Seal.Gold,gold.ToString("N0"),"持有金币");
            if (Teaching && visitedSite != Destination) Guide(new Rect(w-88,15,68,32),"领取成功，关闭地点窗口。");
            if (GUI.Button(new Rect(w - 88, 15, 68, 32), site.AttemptActive ? "离开" : "关闭", mapInfoButtonStyle))
            {
                if(visit!=null) ClearResponseSelection();
                else CloseSite();
                return;
            }
            GUI.DrawTexture(new Rect(22, 88, w - 44, 1), navigationDividerTexture);
            if (visit==null) GUI.Label(new Rect(26,95,280,32),SiteStatus(site),siteText);
            else
            {
                CityStat(new Rect(26,95,134,32),Seal.Time,$"{visit.until-Today} 回合","剩余停留时间");
                float pointX=small?164:w-438, pointY=small?95:14;
                PointOrb(pointX,pointY+6,CanUseVisit(site)?CraftBlue:PartySkin.Ink);
                GUI.Label(new Rect(pointX+27,pointY,small?117:154,34),visit.lastDay>0 ? "已付工匠点" :
                    CanUseVisit(site) ? "首次成交 ×1" : "工匠点不足",siteCaption);
            }
            if (activeTeam.encounter != null && activeTeam.encounter != site.DungeonBattle)
            {
                if (GUI.Button(new Rect(26, 154, 180, 40), "查看战斗", buttonStyle)) OpenBattleView(activeTeam.encounter);
            }
            else if (site.IsRecruitment) DrawSiteRecruits(site);
            else if (site.kind == SiteKind.Dungeon) DrawDungeon(site);
            else if (site.IsYield) DrawReward(site);
            else DrawSiteService(site);
            GUI.Label(new Rect(26, h - 50, w - 52, 36),
                siteNotice ?? (site.kind == SiteKind.Dungeon ? "悬停楼层查看守军。查看入口不消耗次数，点击进入后立即开战。" :
                    visit!=null ? $"{cityInterfaceLocation.name}  ·  使用基地仓库和驻军" :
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
                RecordIncome(gold-beforeClaim);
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
            if (pitch >= 88)
                GUI.Label(new Rect(x+size+2,row.y,pitch-size-2,row.height),name,smallStyle);
            else if (new Rect(x,row.y,pitch,row.height).Contains(Event.current.mousePosition))
                craftTip = $"收购{name} · 按装备售价的 {site.CaravanRate}% 结算";
        }
    }

    private static string SitePartLabel(ForgePart part, bool detailed = false) =>
        $"{part.tier} 阶 · " + (detailed ? BlacksmithFunctionRules.StationTitle(part.Station) + " · " : "") +
        (part.Main ? "主工具" : ForgePart.Kind(part.kind) + "模块");

    private void DrawSitePartIcon(Rect area, ForgePart part)
    {
        if (part.Main) DrawBenchIcon(area, part.Station);
        else WorkshopGlyph(area, 3);
    }

    private bool TradeAtVisit(AdventureSite site,AdventureSite.Offer offer,InventoryItem item,bool sell,int? amount=null)
    {
        if(sell!=site.BuysItems || (sell ? item==null : offer==null)) return false;
        if(!CanUseVisit(site)) {siteNotice="工匠点不足";return false;}
        int before=gold;
        bool traded=sell ? site.Sell(item,SiteTime,TeamBag,ref gold,out siteNotice)
                         : site.Buy(offer,amount??offer.Units,SiteTime,TeamBag,ref gold,out siteNotice);
        if(!traded) return false;
        if(sell) RecordIncome(gold-before);
        OnGuildSiteAction(site);
        return true;
    }

    private static string SiteItemType(InventoryItem entry)
    {
        if (entry.equipment != null) return $"{entry.equipment.rank} 阶  ·  {entry.equipment.QualityLabel}";
        GameItem item = entry.item;
        if (CraftRelic.Find(item.definitionId) is CraftRelic relic) return relic.Label;
        if (item.quality == ItemQuality.None) return $"{item.rank} 阶  ·  {item.TypeLabel}";
        return $"{item.rank} 阶  ·  {item.QualityLabel}  ·  {item.TypeLabel}";
    }

    private string VisitDetails(InventoryItem entry)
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
        return info;
    }
}
