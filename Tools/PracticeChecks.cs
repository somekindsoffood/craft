// 随脚本在隔离工程执行 Unity -executeMethod PracticeChecks.Run。
using System;
using System.IO;
using System.Linq;
using UnityEngine;

public static class PracticeChecks
{
    internal static void Check(bool pass,string name)
    {
        if (!pass) throw new InvalidOperationException(name);
    }
    public static void Run()
    {
        var obj = new GameObject("Practice checks");
        obj.SetActive(false);
        try { obj.AddComponent<GamePlaceholder>().VerifyPractice(); }
        finally { UnityEngine.Object.DestroyImmediate(obj); }

        CheckAudio();
        Debug.Log("PRACTICE PASS 10 stages, legacy + current save, 15 cues and music");
    }

    public static void CheckAudio()
    {
        foreach (Cue id in Enum.GetValues(typeof(Cue)))
        {
            var cue = Resources.Load<AudioClip>("Audio/"+id);
            Check(cue != null && cue.samples>1000 && cue.channels==1,id.ToString());
        }
        var music = CraftAudio.LoadMusic();
        Check(music != null && music.name=="AnvilMarch" && music.channels==2 &&
            music.frequency==48000 && Mathf.Abs(music.length-128)<.01f,"Anvil March loop");
        var backup = Resources.Load<AudioClip>("Audio/Wayfarers");
        Check(backup != null && backup.channels==2 && Mathf.Abs(backup.length-80)<.1f,"Wayfarers fallback");
        Debug.Log($"AUDIO PASS {music.name} {music.samples} samples at {music.frequency} Hz, fallback and 15 cues");
    }
}

public sealed partial class GamePlaceholder
{
    internal void VerifyPractice()
    {
        void Test(bool b,string s)=>PracticeChecks.Check(b,s);
        void Restore()
        {
            using var stream=new MemoryStream();
            new WorldArchive(new BinaryWriter(stream)).Transfer(typeof(CampaignProgress),campaign);
            stream.Position=0;
            campaign=(CampaignProgress)new WorldArchive(new BinaryReader(stream)).Transfer(typeof(CampaignProgress));
        }
        campaign=new CampaignProgress();
        Test(PracticeState==null,"not in free mode");
        campaign.tutorial=new TutorialProgress {step=Lesson.Return};
        Test(PracticeState==null,"not before graduation");
        using (var old=new MemoryStream())
        {
            var writer=new BinaryWriter(old);
            writer.Write(1);
            writer.Write("TutorialProgress|count:System.Int32|delivered:System.Int32|deposit:UnityEngine.Vector2Int|depositId:System.String|kitIds:System.String[]|refill:System.Single[]|sites:UnityEngine.Vector2Int[]|step:Lesson");
            writer.Write(0);writer.Write(0);
            new WorldArchive(writer).Transfer(typeof(Vector2Int),new Vector2Int(2,3));
            writer.Write(false);writer.Write(0);writer.Write(0);writer.Write(0);writer.Write((int)Lesson.Complete);
            old.Position=0;
            campaign.tutorial=(TutorialProgress)new WorldArchive(new BinaryReader(old)).Transfer(typeof(TutorialProgress));
        }
        using (var old=new MemoryStream())
        {
            var writer=new BinaryWriter(old);
            writer.Write(1);
            writer.Write("PracticeProgress|amount:System.Int32|dismissed:System.Boolean|folded:System.Boolean|scrollFallback:System.Boolean|stage:Practice");
            writer.Write(0);writer.Write(false);writer.Write(true);writer.Write(true);writer.Write((int)Practice.Gem);
            old.Position=0;
            var legacy=(PracticeProgress)new WorldArchive(new BinaryReader(old)).Transfer(typeof(PracticeProgress));
            Test(legacy.folded && legacy.Reward(3).Contains("升星卷轴") && legacy.stage==Practice.Gem,"legacy receipts");
        }
        inventory=new InventorySystem(2,false);
        inventory.SetWarehouse();
        inventory.Blueprints.Grant(Sword);
        inventory.Blueprints.Grant(Bow);
        gold=0;
        Test(!Teaching && PracticeState.stage==Practice.Gather && PracticeState.Intro.Length>12,"nonblocking graduation");
        PracticeAction(PracticeEvent.Camp);
        Test(gold==0,"cannot skip");
        var previews=Enum.GetValues(typeof(Practice)).Cast<Practice>().Where(s=>s!=Practice.Finished)
            .Select(s=>PracticeReward(s,false)).ToArray();
        Test(inventory.Used==0 && gold==0 && previews.All(s=>s.Length>0),"reward previews have no side effects");
        PracticeAction(PracticeEvent.Harvest);
        Test(inventory.GetItems().Where(i=>i.item?.type==ItemType.ProcessingSupply).Sum(i=>i.quantity)==12,"supplies");
        var item=EquipmentRegistry.Definitions.First().CreateInstance();
        PracticeJob(new BlacksmithJob{function=BlacksmithFunction.Processing,equipment=item,processingOption=EquipmentProcessingOption.Polish});
        int NormalCount(string id) => inventory.GetItems().Concat(inventory.Pending)
            .Where(i=>i.item?.definitionId==id && i.item.quality==ItemQuality.Normal).Sum(i=>i.quantity);
        var helmet=EquipmentRegistry.Definitions.First(d=>d.type==EquipmentType.Helmet && inventory.Blueprints.HasBlueprint(d.id));
        Test(gold==0 && PracticeState.amount==0 && PracticeState.Reward(1)==previews[1] &&
            helmet.materialRequirements.All(p=>NormalCount(p.id)==10*p.amount),"new plan and ten normal kits");
        var sword=EquipmentRegistry.Find(Sword);
        var beforeIncome=sword.materialRequirements.ToDictionary(p=>p.id,p=>NormalCount(p.id));
        EarnGold(3700);
        gold-=3100;
        PracticeState.folded=true;
        Restore();
        Test(PracticeState.folded && PracticeState.amount==3700 && PracticeState.stage==Practice.Earn,"save progress");
        EarnGold(1300);
        Test(PracticeState.stage==Practice.Quality && sword.materialRequirements.All(p=>
            NormalCount(p.id)==beforeIncome[p.id]+16*p.amount),"gross income and sixteen normal kits");
        var guide=PracticeProgress.Tasks[(int)Practice.Quality].guide;
        Test(guide.Contains("图纸熟练度") && guide.Contains("精密制造") && !guide.Contains("评分")
            && !guide.Contains("%") && !guide.Contains("概率"),"quality guidance");
        var job=new BlacksmithJob{blueprintId=item.definitionId,equipment=item};
        item.SetQuality(EquipmentQuality.Fine);
        PracticeJob(job);
        Test(PracticeState.stage==Practice.Quality,"quality floor");
        item.SetQuality(EquipmentQuality.Excellent);
        PracticeJob(job);
        Test(PracticeState.stage==Practice.Gem && inventory.Blueprints.HasBlueprint("gem_1") &&
            inventory.GetItems().Any(i=>i.item?.type==ItemType.RawGem),"gem lesson materials");
        var gem=GemRegistry.CreateInstance("gem_1",new GemAttributes());
        item.socketedGems.Add(gem);
        var socket=new BlacksmithJob{equipment=item,function=BlacksmithFunction.Socketing};
        PracticeJob(socket);
        Test(PracticeState.amount==0,"cut first");
        PracticeJob(new BlacksmithJob{gemBlueprintId="gem_1",gem=gem});
        Restore();
        PracticeJob(socket);
        Test(PracticeState.stage==Practice.Allegiance,"gem and socket");
        PracticeAction(PracticeEvent.Borrow);
        Test(PracticeState.stage==Practice.Camp,"borrow before camp");
        var legacyPractice = new PracticeProgress { stage=(Practice)5, receipts=new string[9] };
        legacyPractice.UpgradeLegacyTasks();
        Test(legacyPractice.stage==Practice.Camp && legacyPractice.receipts.Length==10 && legacyPractice.Intro.Contains("已跳过"),"preserve camp stage");
        PracticeAction(PracticeEvent.Camp);
        PracticeAction(PracticeEvent.Exchange);
        PracticeAction(PracticeEvent.Exchange);
        Restore();
        Test(PracticeState.stage==Practice.Guild && PracticeState.amount==2,"guild dedup");
        PracticeAction(PracticeEvent.Commission);
        item.decorationStyleRank=1;
        PracticeJob(new BlacksmithJob{equipment=item,function=BlacksmithFunction.Decoration});
        var shard=inventory.GetItems().First(i=>i.item?.type==ItemType.ManaShard).item;
        Test(ManaShard.Find(shard.definitionId)==ManaShard.Get(1,3,0),"教学残片");
        var rune=RuneRegistry.Find("rune_battle_attack").CreateInstance();
        var enchant=new BlacksmithJob{function=BlacksmithFunction.Enchanting,equipment=item,
            runes=new(){rune},processingOption=EquipmentProcessingOption.Enchant};
        PracticeJob(enchant);
        Test(PracticeState.stage==Practice.Rune,"failed enchant");
        item.socketedRunes.Add(rune);
        PracticeJob(enchant);
        Restore();
        PracticeJob(enchant);
        Test(practiceDialogs.Count==10 && practiceDialogs.All(d=>d.icons.Count>0) &&
            practiceDialogs.Count(d=>d.icons.Contains((CoinId,1000)))==3,"ten receipts with icons and coins");
        Test(PracticeState.Finished && gold==4900 && PracticeState.receipts.SequenceEqual(previews)
            && inventory.GetItems().Count(i=>TreasureChest.IsChest(i.item?.definitionId))==3
            && inventory.GetItems().Any(i=>i.item?.type==ItemType.Decoration && i.quantity==40) &&
            PracticeState.Intro.Contains("炉火"),"final reward only once");
        campaign.tutorial.practice=new PracticeProgress {stage=Practice.Quality};
        PracticeJob(job);
        Test(inventory.GetItems().Where(i=>i.item?.definitionId==EquipmentBlueprintItemRules.ScrollId)
            .Sum(i=>i.quantity)==25,"known gem recipe fallback");
        inventory.Blueprints.UnlockAllBlueprints();
        Test(PracticeReward(Practice.Process,true).Contains("升星卷轴") &&
            inventory.GetQuantity(EquipmentBlueprintItemRules.ScrollId)==30,"all equipment known");
        inventory.Dispose();
        inventory=new InventorySystem(1,false);
        LessonPayout(Lesson.Hammer,true);
        Test(sword.materialRequirements.All(p=>NormalCount(p.id)==8*p.amount),"hammer normal kits");
        inventory.Dispose();
        inventory=new InventorySystem(1,false);
        inventory.WarehouseSize=()=>1;
        inventory.SetWarehouse();
        LessonPayout(Lesson.Return,true);
        Test(TreasureChest.IsChest(inventory.GetItems().Single().item?.definitionId) && inventory.Blueprints.HasBlueprint("doc_ring_01"),"chapter seven");
        PracticeReward(Practice.Gem,true);
        Test(TreasureChest.IsChest(inventory.Pending.Single().item?.definitionId),"full warehouse keeps chest");
        inventory.Dispose();
        inventory=null;
    }
}
