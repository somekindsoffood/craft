using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed partial class GamePlaceholder
{
    // 只保留游戏状态。临时菜单、输入、贴图和 GUI 对象在新场景重建。
    private static readonly string[] SaveFields =
    {
        nameof(settings), nameof(world), nameof(playerName), nameof(campaign),
        nameof(worldTimeSeconds), nameof(previousBuildingDays), nameof(lastEconomyDay), nameof(lastFactionRecruitDay),
        nameof(lastPatrolDay), nameof(wildPatrolDay), nameof(playerUpkeepRemainder), nameof(gold),
        nameof(missionExperience), nameof(playerTeams), nameof(activeTeam), nameof(inventory),
        nameof(blacksmithWorkshop), nameof(craftBlessing), nameof(cityBuildingSystems), nameof(tavernSystems),
        nameof(mapWarbands), nameof(campManager), nameof(missionManager), nameof(cityPatrolSerials),
        nameof(patrolGatherers), nameof(convoys), nameof(conflicts), nameof(battleEncounters),
        nameof(lessonSites), nameof(lessonDeposit), nameof(lessonOrder), nameof(exploration),
        nameof(lastSeen), nameof(adventureSites), nameof(siteDrawOrder), nameof(siteCityIndex),
        nameof(decision), nameof(decidingTeam), nameof(deferred), nameof(patrolRandom),
        nameof(gatheringRandom), nameof(siteRandom), nameof(npcLootRandom), nameof(playerLootRandom),
        nameof(pan), nameof(zoom), nameof(centeredOnPlayer), nameof(quickMinArmament),
        nameof(quickHighFirst), nameof(blacksmithMaterialQualityMasks), nameof(blacksmithPreferHighQualityMaterials), nameof(guilds), nameof(activities), nameof(arena), nameof(playerUpkeepHundredths),
        nameof(favoritePlans), nameof(watchedPlans), nameof(autoSell), nameof(fealty), nameof(pendingPactDay), nameof(industries), nameof(districtEvents), nameof(ledger), nameof(visitors), nameof(quickMaxArmament), nameof(progression),
        nameof(watchedRefinements), nameof(recentBlueprints), nameof(recentEnchantments), nameof(openingLine), nameof(apprentice),
    };

    private sealed class SharedState
    {
        public List<Faction> factions;
        public List<BattleReport> reports;
        public HashSet<string> names;
        public System.Random nameRandom, chestRandom;
        public UnityEngine.Random.State unityRandom;
        public float daySeconds, clock;
    }

    internal sealed class Session
    {
        private SharedState shared;
        private bool legacyFormations;
        private readonly Dictionary<string, object> values = new();
        private static readonly FieldInfo[] fields = SaveFields.Select(name =>
            typeof(GamePlaceholder).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)).ToArray();

        public static void Write(BinaryWriter writer, GamePlaceholder game)
        {
            var archive = new WorldArchive(writer);
            archive.Transfer(typeof(SharedState), new SharedState
            {
                factions = new List<Faction>(FactionRegistry.Factions),
                reports = new List<BattleReport>(BattleReportStore.Reports),
                names = CharacterNameRegistry.usedNames, nameRandom = CharacterNameRegistry.fallbackRandom,
                chestRandom = TreasureChest.random, unityRandom = UnityEngine.Random.state,
                daySeconds = CityEconomy.GameDayDurationSeconds, clock = Time.time
            });
            foreach (var field in fields)
            {
                writer.Write(field.Name);
                archive.Transfer(field.FieldType, field.GetValue(game));
            }
        }

        public Session(BinaryReader reader)
        {
            var archive = new WorldArchive(reader);
            shared = (SharedState)archive.Transfer(typeof(SharedState));
            foreach (var field in fields)
            {
                // 老存档已经开始经营，无论日期和契约状态都不追加开场。
                if (field.Name==nameof(apprentice) && reader.BaseStream.Position==reader.BaseStream.Length)
                {
                    values.Add(field.Name,null);
                    continue;
                }
                if (field.Name==nameof(openingLine) && reader.BaseStream.Position==reader.BaseStream.Length)
                {
                    values.Add(field.Name,0);
                    continue;
                }
                if ((field.Name == nameof(recentBlueprints) || field.Name == nameof(recentEnchantments)) &&
                    reader.BaseStream.Position == reader.BaseStream.Length)
                {
                    values.Add(field.Name, new List<string>());
                    continue;
                }
                if (field.Name == nameof(ledger) && reader.BaseStream.Position == reader.BaseStream.Length)
                {
                    values.Add(field.Name,new TurnLedger());
                    continue;
                }
                if (field.Name == nameof(districtEvents) && reader.BaseStream.Position == reader.BaseStream.Length)
                {
                    values.Add(field.Name, new DistrictCalendar());
                    continue;
                }
                if (field.Name == nameof(industries) && reader.BaseStream.Position == reader.BaseStream.Length)
                {
                    values.Add(field.Name,new List<IndustryLedger>());
                    continue;
                }
                if (field.Name == nameof(pendingPactDay) && reader.BaseStream.Position == reader.BaseStream.Length)
                {
                    values.Add(field.Name,-1);
                    continue;
                }
                if (field.Name == nameof(fealty) && reader.BaseStream.Position == reader.BaseStream.Length)
                {
                    values.Add(field.Name, new Fealty());
                    ((CampaignProgress)values[nameof(campaign)])?.tutorial?.practice?.UpgradeLegacyTasks();
                    continue;
                }
                if ((field.Name == nameof(favoritePlans) || field.Name == nameof(watchedPlans) ||
                     field.Name == nameof(watchedRefinements) || field.Name == nameof(autoSell)) &&
                    reader.BaseStream.Position == reader.BaseStream.Length)
                {
                    values.Add(field.Name, field.Name == nameof(autoSell) ? (object)false : new HashSet<string>());
                    continue;
                }
                if (field.Name == nameof(playerUpkeepHundredths) && reader.BaseStream.Position == reader.BaseStream.Length)
                {
                    values.Add(field.Name, 0);
                    legacyFormations = true;
                    continue;
                }
                // 尾部添加的新区域在旧存档中不存在。
                if ((field.Name == nameof(guilds) || field.Name == nameof(activities) || field.Name == nameof(arena)) &&
                    reader.BaseStream.Position == reader.BaseStream.Length)
                {
                    values.Add(field.Name, field.Name == nameof(activities) ? new WorldActivities() : null);
                    continue;
                }
                if (field.Name == nameof(visitors) && reader.BaseStream.Position == reader.BaseStream.Length)
                {
                    values.Add(field.Name,new VisitorBook());
                    continue;
                }
                if (field.Name == nameof(quickMaxArmament) && reader.BaseStream.Position == reader.BaseStream.Length)
                {
                    values.Add(field.Name, 200);
                    continue;
                }
                if(field.Name==nameof(progression) && reader.BaseStream.Position==reader.BaseStream.Length)
                {
                    values.Add(field.Name,new ShopProgress{legacy=true});
                    continue;
                }
                string savedName = reader.ReadString();
                if (field.Name == nameof(quickMinArmament) && savedName == "quickMaxRank")
                {
                    archive.Transfer(typeof(int)); // 旧版的位阶上限无法换算为武装度，默认不限。
                    values.Add(field.Name, 0);
                    continue;
                }
                if (field.Name == nameof(playerUpkeepHundredths) && savedName == "playerUpkeepFraction")
                {
                    values.Add(field.Name, GlobalTechnology.LegacyPayrollFraction((int)archive.Transfer(typeof(int))));
                    continue;
                }
                if (savedName != field.Name) throw new InvalidDataException("存档字段版本不匹配");
                values.Add(field.Name, archive.Transfer(field.FieldType));
            }
            var map = (GeneratedWorld)values[nameof(world)];
            var teams = (PlayerTeamSystem)values[nameof(playerTeams)];
            var bag = (InventorySystem)values[nameof(inventory)];
            if (map?.terrain == null || map.width < 1 || map.height < 1 || (long)map.width * map.height != map.terrain.Length ||
                values[nameof(settings)] == null || teams == null || bag == null || shared.daySeconds <= 0 ||
                !teams.Teams.Contains((PlayerTeam)values[nameof(activeTeam)]) ||
                (teams.Base != null && teams.Base.Bag != bag) ||
                (teams.BaseCity != null && !map.locations.Contains(teams.BaseCity)) ||
                !shared.factions.Exists(f => f.id == FactionRegistry.PlayerFactionId))
                throw new InvalidDataException("世界或队伍数据不完整");
        }

        public void Apply(GamePlaceholder game)
        {
            foreach (var field in fields) field.SetValue(game, values[field.Name]);
            FactionRegistry.RestoreFactions(shared.factions);
            BattleReportStore.RestoreReports(shared.reports);
            // 先完成角色模板的静态初始化，避免第一次招募时消耗已恢复的名字。
            _ = CharacterRegistry.Characters;
            CharacterNameRegistry.usedNames = shared.names;
            CharacterNameRegistry.fallbackRandom = shared.nameRandom;
            TreasureChest.random = shared.chestRandom;
            CityEconomy.GameDayDurationSeconds = shared.daySeconds;
            if (legacyFormations)
            {
                foreach (var team in game.playerTeams.Teams)
                    foreach (var unit in team.Units.Members) UnitRegistry.RefreshFormationSkills(unit);
                foreach (var army in game.mapWarbands)
                    foreach (var unit in army.Members) UnitRegistry.RefreshFormationSkills(unit);
            }
            game.RestoreRuntime(Time.time - shared.clock);
            UnityEngine.Random.state = shared.unityRandom;
        }
    }

    private static Session pendingSession;
    private static SaveSlots.Legacy pendingLegacy;
    internal static void LoadLegacy()
    {
        pendingLegacy = SaveSlots.OldWorld();
        SceneManager.LoadScene("Game");
    }
    private bool readyToSave, skipExitSave;
    private SaveSlotPanel slots;

    private void RestoreRuntime(float clockShift)
    {
        // 旧版的“完成”和“跳过”共用了一个开关，保留已达成目标的章节记录。
        if(apprentice is {finished:true, supplied:true, trained:true, completedChapter:0})
        {
            apprentice.completedChapter=11;
            apprentice.finished=false;
        }
        foreach (var id in blacksmithMaterialQualityMasks.Keys.ToArray())
            blacksmithMaterialQualityMasks[id] = ItemQualityRules.RestoreMask(blacksmithMaterialQualityMasks[id]);
        fealty.RestoreContract();
        if (fealty.realm != null) RefreshPactRelations();
        activities.cooldown.Remove("Gate");
        playerTeams.TechnologyTree.UpgradeGuildCapacity();
        inventory.Blueprints.LearnLegacyCopies();
        world.districts=DistrictMode;
        districtShowcase=settings.testScenario==(int)DistrictSample.All || TradeSample || LordSample;
        AllocateEstate();
        ProceduralWorldGenerator.RenderSavedWorld(world);
        InitializeExploration();
        if (exploration != null)
            foreach (int id in exploration.Known)
                PaintFogTile(new Vector2Int(id % world.width, id / world.width));
        foreach (var loc in adventureSites)
        {
            var site = loc.site;
            site.equipmentProgress = site.IsMerchant ? MerchantProgress : SiteEquipmentProgress;
            if (site.IsYield) site.RefreshYield(SiteTime);
        }
        upperTeam = activeTeam;
        lowerTeam = activeTeam.IsBase ? (playerTeams.TeamCount > 0 ? playerTeams.FirstTeam : null) : playerTeams.Base;
        void RestoreBag(InventorySystem bag)
        {
            gold+=bag.RetireBuildingStock();
            BindStorage(bag);
            bag.UpgradeStorage();
            bag.CreateTextures();
            bag.EquipmentIconProvider = GetEquipmentIcon;
            bag.ItemIconProvider = GetItemIcon;
        }
        blacksmithWorkshop.RestoreDesigns(inventory);
        missionManager.RetireOldOrders();
        foreach(var city in world.regionCities)
        {
            city.marketGoods.RemoveAll(g=>g?.definitionId?.StartsWith("bm_",StringComparison.Ordinal)==true);
            if(city.project is CityProject p){p.accepted=false;p.deadline=-1;}
        }
        foreach(var c in playerTeams.Teams.SelectMany(t=>t.Characters.Members).Append(blacksmithWorkshop?.Artisan))
            c?.skills?.RemoveAll(s=>s?.id?.StartsWith("production_construction",StringComparison.Ordinal)==true);
        guilds?.Restore(inventory);
        RestoreBag(inventory);
        RestoreCampaigns();
        foreach (var team in playerTeams.Teams)
        {
            if (!team.IsBase) RestoreBag(team.Bag);
            if (team.isMoving) team.stepStartTime += clockShift;
        }
        foreach (var encounter in battleEncounters) encounter.Resume(clockShift);
        BindCampEvents();
        missionManager.localTier = LocalCityStrength;
        BindWorkshopEvents();
        PrepareTurnWorld(pendingPactDay<0, resuming:true);
        presentTurn=pendingPactDay>0;
        PrepareDistrictEvents();
        inventory.Counter?.RetireListings();
        visitors.SeatOrders(inventory.Counter?.OpenSlots ?? 0);
        foreach (var v in visitors.slots.Concat(visitors.accepted))
        {
            if (v?.type==VisitorType.Soldier && v.deal==null && v.lines.Count>0) v.story=PatrolRequest(v.style);
            if (v?.deal is {HasGiftTier:true,lockedGift:null} deal)
            {
                var giftRandom=new System.Random(deal.seed);
                // 旧版六项订单到店时没有抽取谢礼，沿用访客原有的稀有判定。
                if(deal.Total==6 && deal.gift.Count==0) RollGuestGift(v,giftRandom);
                else LockGuestGift(v,giftRandom);
            }
        }
        autoSell=false;
        activities.sales=new SalesPolicy();
        visitors.board.RestoreExhibits(inventory);
        visitors.board.RestoreNotices(Today);
        RefreshVisitors();
        reconciledPlanCount=-1;
        RefreshLearnedPlans();
        OpenBooks();
    }

    internal void WriteSlot(int slot)
    {
        if (!readyToSave) throw new InvalidOperationException("世界尚未准备就绪");
        string mode = ChestShowcase ? "宝箱1" : EffectsShowcase ? "制造效果1" : SkillShowcase ? "技能1" : ToolShowcase ? "工具1" : BagShowcase ? "背包1" : WorkshopShowcase ? "工艺1" : settings.testScenario==OldProcessingId ? "加工1" : settings.testScenario==OldEnchantId ? "附魔1" : VisitorShowcase ? "访客UI1" : TradeSample ? "领地事件交易类1" : LordSample ? "领主委托" : districtShowcase ? "领地事件1" : TeamShowcase ? "队伍1" : StarterScenario ? "新手教程" : "自由世界";
        string details = $"{mode}   ·   第 {Today} 天{(pendingPactDay>0 ? "（待交付）" : "")}   ·   {gold:N0} 金币";
        SaveSlots.Write(slot, playerName, details, writer => Session.Write(writer, this));
    }

    internal static void LoadSlot(int slot, GamePlaceholder current)
    {
        // 完成文件校验和整份反序列化后才允许卸载旧场景。
        var next = SaveSlots.Read(slot);
        if (current != null)
        {
            current.skipExitSave = true;
            current.CloseGameSettings();
        }
        pendingSession = next;
        SceneManager.LoadScene("Game");
    }

    private bool SavePlayerTeams()
    {
        if (!readyToSave || skipExitSave || districtShowcase || InventoryShowcase) return true;
        try { WriteSlot(0); return true; }
        catch (Exception error)
        {
            Debug.LogException(error);
            notice = "自动存档失败，请检查磁盘空间并手动保存。";
            return false;
        }
    }
}
