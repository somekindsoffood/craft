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
                StartWithLesson=true;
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
        Check(settings.seed==317021 && StarterScenario && Today==1 && exploration!=null,"scenario, day, fog");
        if(!loading) RingVisitorBell();
        var guest=visitors.slots[0];
        Check(guest?.deal!=null && guest.hero==null && guest.lines.Count>0,"first visitor");
        var city=districtEvents.At(playerTeams.BaseCity);
        if(!loading)
        {
            var materials=ItemRegistry.Definitions.Where(d=>InventorySystem.IsMaterial(d.type)).ToList();
            Check(materials.Count(d=>d.rank==1)==13 && materials.All(d=>
                inventory.GetQuantity(d.id)==(d.rank==1 ? 100 : 0) &&
                inventory.GetQuantity(d.id,ItemQuality.Normal)==inventory.GetQuantity(d.id)) &&
                inventory.Pending.Count==0,"only rank one materials, 100 normal each");
            AcceptUnit(guest,guest.deal.units[0]);
            Check(inventory.Blueprints.HasBlueprint(guest.lines[0].id) && visitors.accepted.Contains(guest),"first unit order");
            Check(districtEvents.military==2 && districtEvents.artisan==1,"starting points");
            var visit=city.entries.First(e=>e.Visit!=null);
            selectedIncident=visit;
            Check(CanUseVisit(visit.Visit.site),"site available");
            CompleteVisit(visit);
            CompleteVisit(visit);
            Check(districtEvents.artisan==0 && CanUseVisit(visit.Visit.site),"single point for repeat visit");
            workshop.Artisan.trait=new CharacterTrait(TraitId.建筑师);
            var def=EquipmentRegistry.Find(Sword);
            foreach(var part in def.materialRequirements)
                inventory.Receive(ItemRegistry.CreateInstance(part.id).ToInventoryItem(part.amount*11));
            for(int batch=0;batch<2;batch++)
                Check(workshop.TryEnqueueBlueprint(forge,def,inventory,ItemQualityRules.AllMask,false,
                    out var reason,batch==1?1:10),reason);
            Check(workshop.GetQueue(forge).Count==11 && ledger.products==0,"reserved only");
            workshop.ExecuteQueue(forge,inventory);
            Check(workshop.GetQueue(forge).Count==1 && ledger.products==10 && workshop.AvailableCapacity(forge)==0 && workshop.GetQueue(forge)[0].elapsedSeconds==5,
                "manual batch and overflow");
            inventory.GetItems().First(i=>i.equipment!=null).equipment.isLocked=true;
            gold=87654;
            Check(SavePlayerTeams(),"autosave");
            for(int slot=1;slot<=SaveSlots.ManualSlots;slot++)
            {
                gold=87653+slot;
                WriteSlot(slot);
            }
            gold=10;
            WriteSlot(3);
            File.WriteAllText(SaveSlots.PathFor(3),"truncated");
            Check(SaveSlots.Describe(3).backup,"backup missing");
            try
            {
                SaveSlots.Write(1,"x","x",w=>throw new IOException("test"));
                throw new Exception("failed write accepted");
            }
            catch(IOException) { }
            SaveSlots.Read(1);
        }
        else
        {
            Check(gold==87654 && worldTimeSeconds==0 && visitors.accepted.Single()==guest,"clock, gold and order identity");
            Check(playerTeams.Base.Bag==inventory && playerTeams.BaseCity==world.regionCities.First(c=>c.tile==playerTeams.BaseCity.tile),"home");
            Check(mapWarbands.All(w=>FactionRegistry.Find(w.faction.id)==w.faction),"factions");
            Check(districtEvents.military==2 && districtEvents.artisan==0 &&
                city.entries.Count(e=>e.Visit!=null && e.lastDay==Today)==1,"saved visit and points");
            var orders=workshop.GetQueue(forge);
            Check(orders.Count==1 && orders.All(j=>j.worker==workshop.Artisan) && workshop.AvailableCapacity(forge)==0 && workshop.GetQueue(forge)[0].elapsedSeconds==5,"queue");
            workshop.CollectFinished(inventory);
            Check(orders.Count==1 && ledger.products==10 && inventory.GetItems().Count(i=>i.equipment?.isLocked==true)==1,
                "no double production or unlock");
            Check(SaveSlots.Describe(3).backup,"backup after restart");
            var root=new GameObject("Load checks");
            root.SetActive(false);
            for(int slot=0;slot<=SaveSlots.ManualSlots;slot++)
            {
                var copy=root.AddComponent<GamePlaceholder>();
                SaveSlots.Read(slot).Apply(copy);
                Check(copy.gold==(slot==0?87654:87653+slot) && copy.visitors.accepted.Single()==copy.visitors.slots[0] &&
                    copy.blacksmithWorkshop.GetQueue(forge).Count==1,"slot "+slot);
            }
            // 恢复原槽的全局势力与随机状态，再验证推进。
            var next=root.AddComponent<GamePlaceholder>();
            SaveSlots.Read(1).Apply(next);
            Check(next.BeginNextTurn() && next.Today==2 && next.ledger.products==0 &&
                next.blacksmithWorkshop.AvailableCapacity(forge)==105,"fresh production budget");
            next.blacksmithWorkshop.ExecuteQueue(forge,next.inventory);
            Check(next.ledger.products==1 && next.blacksmithWorkshop.AvailableCapacity(forge)==100 &&
                next.districtEvents.military==2 && next.districtEvents.artisan==1,"next day exactly once");
            DestroyImmediate(root);
        }
    }
}

