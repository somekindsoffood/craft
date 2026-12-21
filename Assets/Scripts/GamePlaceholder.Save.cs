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
        nameof(pan), nameof(zoom), nameof(centeredOnPlayer), nameof(quickMaxRank),
        nameof(quickHighFirst), nameof(blacksmithMaterialQualityMasks), nameof(blacksmithPreferHighQualityMaterials), nameof(guilds), nameof(activities), nameof(arena),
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
                // 尾部添加的新区域在旧存档中不存在。
                if ((field.Name == nameof(guilds) || field.Name == nameof(activities) || field.Name == nameof(arena)) &&
                    reader.BaseStream.Position == reader.BaseStream.Length)
                {
                    values.Add(field.Name, field.Name == nameof(activities) ? new WorldActivities() : null);
                    continue;
                }
                if (reader.ReadString() != field.Name) throw new InvalidDataException("存档字段版本不匹配");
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
        activities.cooldown.Remove("Gate");
        playerTeams.TechnologyTree.UpgradeGuildCapacity();
        ProceduralWorldGenerator.RenderSavedWorld(world);
        InitializeExploration();
        if (exploration != null)
            foreach (int id in exploration.Known)
                PaintFogTile(new Vector2Int(id % world.width, id / world.width));
        foreach (var loc in adventureSites)
        {
            var site = loc.site;
            site.equipmentProgress = site.IsMerchant ? MerchantProgress : SiteEquipmentProgress;
            if (!siteLayers.ContainsKey(site.kind))
                siteLayers.Add(site.kind, ProceduralWorldGenerator.CreateSiteLayer(site.kind));
        }
        upperTeam = activeTeam;
        lowerTeam = activeTeam.IsBase ? (playerTeams.TeamCount > 0 ? playerTeams.FirstTeam : null) : playerTeams.Base;
        void RestoreBag(InventorySystem bag)
        {
            BindStorage(bag);
            bag.UpgradeStorage();
            bag.CreateTextures();
            bag.EquipmentIconProvider = GetEquipmentIcon;
            bag.ItemIconProvider = GetItemIcon;
        }
        guilds?.Restore();
        RestoreBag(inventory);
        foreach (var team in playerTeams.Teams)
        {
            if (!team.IsBase) RestoreBag(team.Bag);
            if (team.isMoving) team.stepStartTime += clockShift;
        }
        foreach (var encounter in battleEncounters) encounter.Resume(clockShift);
        BindCampEvents();
        if (!settings.IsTestScenario) missionManager.localTier = LocalCityStrength;
        BindWorkshopEvents();
        if (Teaching) BindTeachingEvents();
    }

    internal void WriteSlot(int slot)
    {
        if (!readyToSave) throw new InvalidOperationException("世界尚未准备就绪");
        string mode = settings.IsTestScenario ? "测试 " + settings.testScenario : settings.tutorial ? "新手教学" : "自由世界";
        string details = $"{mode}   ·   第 {Mathf.FloorToInt(worldTimeSeconds / CityEconomy.GameDayDurationSeconds)} 天   ·   {gold:N0} 金币";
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
        if (!readyToSave || skipExitSave || settings.IsTestScenario) return true;
        try { WriteSlot(0); return true; }
        catch (Exception error)
        {
            Debug.LogException(error);
            notice = "自动存档失败，请检查磁盘空间并手动保存。";
            return false;
        }
    }
}
