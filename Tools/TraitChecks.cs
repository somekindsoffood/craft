// 与游戏脚本一起复制到隔离工程的 Assets，运行 Unity -executeMethod TraitChecks.Run。
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using static TraitId;
using Random = System.Random;

public static class TraitChecks
{
    static int checks;
    static void Check(bool ok, string text)
    {
        if (!ok) throw new InvalidOperationException("TRAIT " + text);
        checks++;
    }
    static void Near(float actual, float expected, string text) =>
        Check(Mathf.Abs(actual - expected) < .0001f, $"{text} {actual} / {expected}");
    static GameCharacter Worker(TraitId t)
    {
        var c = CharacterRegistry.CreateCraftsman(Guid.NewGuid().ToString(), UnitRace.Human);
        c.trait = new CharacterTrait(t);
        return c;
    }
    static GameCharacter Hero(TraitId t, int level=3)
    {
        var c = CharacterRegistry.CreateInstance("character_001");
        c.trait = new CharacterTrait(t, level);
        return c;
    }
    static BattleActor Actor(TraitId t, int level=3) => BattleActor.FromCharacter(Hero(t,level),BattleTeam.Left,0);
    static void Registry()
    {
        Check(TraitPool.All.Count == 54, "pool size");
        foreach (var pair in TraitPool.All)
        {
            var d = pair.Value;
            Check(d.At(1)>0 && !d.Summary.Contains("#") && (pair.Key>=炉火纯青 ||
                d.At(3)>d.At(2) && d.At(2)>d.At(1)), pair.Key.ToString());
        }
        var rng = new Random(3657);
        var counts = new int[4];
        var seen = new HashSet<TraitId>();
        var c = Hero(迅猛);
        var w = Worker(好学);
        for (int i=0;i<10000;i++)
        {
            var hero = TraitPool.Roll(c,rng);
            var worker = TraitPool.Roll(w,rng);
            counts[hero.level]++;
            seen.Add(hero.id);
            seen.Add(worker.id);
            Check(hero.id < 炉火纯青 && hero.level > 0 && worker.id >= 炉火纯青 && worker.level == 0,"role");
        }
        Check(seen.Count == 54 && Math.Abs(counts[3]-1000)<100 && Math.Abs(counts[1]-6000)<200, "distribution");
        Debug.Log("TRAIT distribution " + string.Join("/",counts));
        HeroGrowth.Gain(c,900);
        Check(CharacterRegistry.TryPromoteHero(c,ProfessionRegistry.FindPromotions(c.professionId)[0].id,out _) &&
            c.trait.id==迅猛 && c.trait.level==3 && c.Copy().trait.id==迅猛, "promotion");
        using var stream = new MemoryStream();
        var writer = new WorldArchive(new BinaryWriter(stream));
        writer.Transfer(typeof(GameCharacter),c);
        writer.Transfer(typeof(GameCharacter),w);
        stream.Position=0;
        var reader = new WorldArchive(new BinaryReader(stream));
        var saved = (GameCharacter)reader.Transfer(typeof(GameCharacter));
        Check(saved.trait.id==迅猛 && saved.trait.level==3 &&
            ((GameCharacter)reader.Transfer(typeof(GameCharacter))).trait.id==好学, "archive");
        // 按旧版字段次序构造缺少 trait 的实际字节流，验证新存档读取器能识别。
        using var legacy = new MemoryStream();
        var binary = new BinaryWriter(legacy);
        var fields = typeof(GameCharacter).GetFields(System.Reflection.BindingFlags.Public |
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .Where(f => f.Name != nameof(GameCharacter.trait) && f.Name!="master").OrderBy(f=>f.Name,StringComparer.Ordinal).ToArray();
        binary.Write(1);
        binary.Write("GameCharacter|" + string.Join("|", fields.Select(f=>f.Name + ":" + f.FieldType)));
        var old = new GameCharacter { id="old", displayName="old", professionId="human_warrior", level=4,
            skills=null, equipmentSlots=null, health=170, maxHealth=280 };
        var oldWriter = new WorldArchive(binary);
        foreach (var field in fields) oldWriter.Transfer(field.FieldType,field.GetValue(old));
        legacy.Position=0;
        var migrated = (GameCharacter)new WorldArchive(new BinaryReader(legacy)).Transfer(typeof(GameCharacter));
        Check(migrated.trait.id != None && migrated.trait.level > 0 && migrated.health==170 &&
            migrated.level==4 && legacy.Position==legacy.Length, "legacy layout");
        var other = c.Copy();
        c.trait = other.trait = default;
        TraitPool.Ensure(c); TraitPool.Ensure(other);
        Check(c.trait.id!=None && c.trait.Equals(other.trait), "stable migration");
    }

    static void Battles()
    {
        var plain = Actor(None);
        Check(Actor(强健).maxHealth == plain.maxHealth + Mathf.RoundToInt(plain.maxHealth*.16f), "hp");
        Near(Actor(坚韧,2).TypeReduction(true),14.5f,"fractional reduction");
        Check(Actor(精准).criticalChance == plain.criticalChance+8 && Actor(敏捷).speed == plain.speed+3,"attributes");
        var inspired = Actor(灵感);
        Check(inspired.ActiveChanceBonus==7 && inspired.skillChanceBonus==0, "active only");
        var calm=Actor(冷静);
        Check(Enumerable.Range(0,5).Sum(i=>calm.MoraleCost(2))==6, "fractional morale");
        Check(BattleSystem.TraitDamage(Actor(迅猛),plain,100,2,false)==116 &&
            BattleSystem.TraitDamage(Actor(迅猛),plain,100,3,false)==100 &&
            BattleSystem.TraitDamage(Actor(善战),plain,100,3,false)==112 &&
            BattleSystem.TraitDamage(Actor(复仇心),plain,100,1,true)==135, "round, counter");
        var lucky=Actor(幸运儿);
        lucky.TakeDamage(99999,new Random(1),out _);
        Check(lucky.health==1 && lucky.luckUsed, "lethal save");
        lucky.TakeDamage(99999,new Random(1),out _);
        Check(!lucky.IsAlive, "single roll");
        using var l=new GameWarband("a","a");
        using var r=new GameWarband("b","b");
        int i=0;
        foreach (var hero in new[]{Hero(领袖,1),Hero(领袖,3),Hero(庇护者)})
        {
            hero.id="h"+i++;
            Check(l.AddCharacter(hero),"add");
        }
        var u=UnitRegistry.CreateInstance("human_militia");
        l.AddUnit(u);
        r.AddUnit(UnitRegistry.CreateInstance("human_militia"));
        using var battle=new BattleSystem(l,r,randomSeed:5);
        Check(battle.Start(),"battle");
        var a=battle.Actors.Single(x=>!x.isCharacter && x.team==BattleTeam.Left);
        var b=battle.Actors.Single(x=>x.team==BattleTeam.Right);
        Check(a.morale==b.morale+8 && a.magicDamageReduction==b.magicDamageReduction+4 &&
            battle.Actors.First().magicDamageReduction==10, "aura");
    }

    static void Workshop()
    {
        var tree=new GlobalTechnology();
        var smith=new BlacksmithWorkshopSystem(false,tree);
        const BlacksmithFunction forge=BlacksmithFunction.Forging, magic=BlacksmithFunction.Enchanting;
        tree.Maximize(Technology.Forging);
        tree.Maximize(GlobalTechnology.Station(magic));
        foreach(var id in new[]{炉火纯青,炉火纯青,勤勉,精益求精})
            Check(smith.AssignWorker(forge,Worker(id),out _),"assignment");
        Near(smith.ManufactureTraits(forge,false),.77f,"same counted once");
        Near(smith.ManufactureTraits(forge,true),.62f,"precise");
        Near(smith.ManufactureTraits(magic,false),1,"isolated");
        foreach(var id in new[]{精雕细琢,符文通晓,符文通晓})
            Check(smith.AssignWorker(magic,Worker(id),out _),"magic");
        Near(smith.ProcessingTraits(magic,EquipmentProcessingOption.Engrave),.55f,"engrave");
        Near(smith.ProcessingTraits(magic,EquipmentProcessingOption.Enchant),.75f,"rune");
        var worker=smith.GetWorkers(forge)[0];
        worker.AddProductionExperience(20000);
        foreach (var page in ProductionSkillTreeRegistry.Pages)
        foreach (var branch in page.branches)
        foreach (var node in branch.nodes)
            if (node.IsBase && worker.GetSkillLevel(node.id, SkillType.Production)==0)
                worker.AddSkill(SkillRegistry.CreateInstance(node.id, node.tree==ProductionSkillTreeType.Processing?node.tier:1));
        var recipe=EquipmentRegistry.Find("iron_sword_001");
        var bag=new InventorySystem(1,false);
        smith.BlueprintProficiency.Unlock(recipe.id);
        foreach(var item in recipe.materialRequirements) bag.Receive(ItemRegistry.CreateInstance(item.id).ToInventoryItem(100));
        float time=smith.GetBlueprintDurationSeconds(forge,recipe,bag);
        Near(time,recipe.craftTimeSeconds*.77f,"preview");
        for(int n=0;n<4;n++) Check(smith.TryEnqueueBlueprint(forge,recipe,bag,out var msg),msg);
        var jobs=smith.GetQueue(forge);
        Check(jobs.Count==4 && jobs.All(j=>j.durationSeconds==time && j.qualityScore==jobs[0].qualityScore),"jobs");
        smith.Tick(time+.5f,bag);
        Check(jobs.Count==3,"one shared forge budget");
        smith.Tick(time*3,bag);
        Check(jobs.Count==0,"finish remaining FIFO jobs");
        Near(BlacksmithWorkshopSystem.SocketChance(Worker(开孔能手)),.6f,"socket");
        Check(BlacksmithWorkshopSystem.DecorationCost(7,Worker(艺术家))==595,"decoration");
        Near(new GemCutRisk(Worker(火眼金睛)).ChanceFor(0),21,"loss");
        var ore=ItemRegistry.CreateInstance("iron_ore_001");
        ore.SetQuality(ItemQuality.Perfect);
        var refunds=new InventorySystem(1,false);
        Check(BlacksmithWorkshopSystem.ReturnScraps(new List<InventoryItem>{ore.ToInventoryItem(9)},refunds)==4 &&
            refunds.GetItems().Single().item.quality==ItemQuality.Perfect,"scraps");
        refunds.Dispose(); bag.Dispose();
    }

    static void Expedition()
    {
        var group=new PlayerTeamSystem(default,default,new CharacterPartySystem(),new PartySystem(false));
        var team=group.FirstTeam;
        var worker=team.Characters.SelectedCraftsman;
        worker.trait=new CharacterTrait(建筑师);
        Check(CityProject.Reduction(team,group.TechnologyTree)==20,"builder");
        worker.trait=new CharacterTrait(老练);
        Check(ArtisanGrowth.Points(worker)==4,"points");
        worker.trait=new CharacterTrait(好学);
        worker.AddProductionExperience(100);
        Check(worker.productionExperience==125,"artisan xp");
        worker.trait=new CharacterTrait(山林之子);
        Check(ArtisanGrowth.ExtraPercent(worker,GatheringResourceType.Wood)==20 &&
            ArtisanGrowth.ExtraPercent(worker,GatheringResourceType.MagicStone)==0,"gather");
        worker.trait=new CharacterTrait(寻宝者);
        worker.skills.Add(SkillRegistry.CreateInstance(ArtisanGrowth.Treasure,10));
        team.Characters.Add(Worker(寻宝者));
        team.Characters.Add(Worker(拾荒者));
        Near((float)ArtisanGrowth.ChestChance(15,team),22.5f,"treasure");
        Check(ArtisanGrowth.LootPercent(team)==15,"salvage");
    }

    public static void Run()
    {
        checks=0;
        Registry();
        Battles();
        Workshop();
        Expedition();
        Debug.Log("TRAIT PASS "+checks);
    }
}
