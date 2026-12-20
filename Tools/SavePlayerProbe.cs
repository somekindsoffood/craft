using System;
using System.Linq;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

// 只加入独立验证工程。用 -saveProbe 和 -loadProbe 先后启动两次，验证退出前后进度。
public sealed partial class GamePlaceholder
{
    private static bool loading;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartSaveProbe()
    {
        var args = Environment.GetCommandLineArgs();
        loading = args.Contains("-loadProbe");
        if (!loading && !args.Contains("-saveProbe")) return;
        if (Application.companyName != "CraftLocalTesting") throw new Exception("隔离测试工程限定");
        try
        {
            SceneManager.sceneLoaded += CheckState;
            if (loading) LoadSlot(1,null);
            else
            {
                PlayerPrefs.SetInt("Craft.TestScenario",0);
                new WorldGenerationSettings { tutorial = true, settlementCount = 20, mapSize = 1,
                    seed = 317021, fogOfWar = true }.Save();
                SceneManager.LoadScene("Game");
            }
        }
        catch(Exception e) { Debug.LogException(e); Application.Quit(1); }
    }

    private static void CheckState(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "Game") return;
        try
        {
            var game = FindObjectOfType<GamePlaceholder>();
            game.CheckSlot();
            game.skipExitSave = true;
            Debug.Log(loading ? "RELOAD PASS" : "WRITE PASS");
            Application.Quit(0);
        }
        catch(Exception e) { Debug.LogException(e); Application.Quit(1); }
    }

    private void CheckSlot()
    {
        void Check(bool condition,string reason)
        {
            if (!condition) throw new Exception(reason);
        }
        var workshop = blacksmithWorkshop;
        var forge = BlacksmithFunction.Forging;
        if (!loading)
        {
            Check(missionManager.Accept(lessonOrder),"accept");
            ObserveLesson();
            Check(workshop.AssignWorker(forge,Apprentice(SmithId),out var message),message);
            ObserveLesson();
            var def = EquipmentRegistry.Find(Sword);
            Check(workshop.TryEnqueueBlueprint(forge,def,inventory,out message),message);
            workshop.Tick(3.125f,inventory);
            inventory.Receive(def.CreateInstance().ToInventoryItem());
            inventory.Counter.SetListed(inventory.GetItems().First(i=>i.equipment!=null),true);
            inventory.Counter.Tick(5);
            gold=87654;
            worldTimeSeconds=332.5f;
            WriteSlot(1);
            gold=43;
            WriteSlot(2);
            WriteSlot(3);
            gold=10;
            WriteSlot(3);
            File.WriteAllText(SaveSlots.PathFor(3),"truncated");
            Check(SaveSlots.Describe(3).backup, "backup missing");
            SaveSlots.Read(3);
            Check(SaveSlots.Describe(2).details.Contains("43"),"slot mix");
            try
            {
                SaveSlots.Write(1,"x","x",w=>throw new IOException("test"));
                throw new Exception("failed write");
            }
            catch(IOException) { }
            SaveSlots.Read(1);
        }
        else
        {
            Check(gold==87654 && worldTimeSeconds==332.5f && settings.seed==317021 && exploration!=null,"clock");
            Check(Step==Lesson.Swords && missionManager.IsAccepted(lessonOrder),"mission");
            var job=workshop.GetQueue(forge).Single();
            Check(job.worker==Apprentice(SmithId) && job.elapsedSeconds==3.125f,"worker or time");
            var item=inventory.GetItems().Single(i=>i.equipment!=null);
            Check(inventory.Counter.IsListed(item),"listing");
            workshop.Tick(100,inventory);
            Check(inventory.GetItems().Count(i=>i.equipment!=null)>=2,"completion");
            Check(playerTeams.BaseCity==world.regionCities.First(c=>c.tile==playerTeams.BaseCity.tile),"home");
            Check(lessonSites.All(site=>world.locations.Contains(site)),"sites");
            Check(mapWarbands.All(w=>FactionRegistry.Find(w.faction.id)==w.faction),"factions");
        }
    }
}

