using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Grade = EquipmentQuality;
using Bench = BlacksmithFunction;

public sealed partial class GamePlaceholder
{
    // 存档保留订单和英雄的对象引用。重新打开页面、回看剧情或读档均不会重新发奖。
    private sealed class ShopLesson
    {
        internal int swords, firstDay, introduction;
        internal bool sign, displayed, first, fine, usedPrecision, polished, viewed, finished, collapsed;
        internal bool equipped, scrollHelp, studied, supplied, trained;
        internal int boughtDay, completedChapter;
        internal Visitor[] guests=new Visitor[4];
        internal GameCharacter hero;
        internal HashSet<string> blanks=new(), refined=new(), gifts=new();
    }
    private ShopLesson apprentice;
    // 此处是当前教学内容的停靠点。跳过引导才会写入 finished。
    private const int LastLessonChapter=11;
    private bool Learning=>apprentice is {finished:false} a && a.completedChapter<LastLessonChapter;

    private void ReachLessonCheckpoint()
    {
        apprentice.completedChapter=11;
        lessonTargets.Clear();
        lessonFold=lessonSkip=lessonNext=lessonBox=default;
        lessonLeaving=lessonContinue=false;
        AlertPlayer("第 11 步完成 · 军需已交齐，教学限制已解除。可以自由经营了！");
    }

    private int ShopChapter
    {
        get
        {
            if(!Learning) return 0;
            var a=apprentice;
            if(openingLine>0) return 1;
            if(a.swords<5) return 2;
            if(!a.sign || !a.displayed) return 3;
            if(!a.first || !a.fine) return 4;
            if(Today<=a.firstDay) return 5;
            if(!a.polished) return 6;
            if(a.hero==null || !a.viewed) return 7;
            if(!a.equipped) return 8;
            if(!a.studied) return 9;
            if(a.boughtDay==0 || Today<=a.boughtDay) return 10;
            return 11;
        }
    }

    private bool LessonBuildingLocked(int index)=>Learning && index!=1 && !(index==TeamInfoSlot && apprentice.hero!=null)
        && !(index==4 && ShopChapter>=10) && !((index==2 || index==AdventurePage) && ShopChapter>=11);

    private void UpdateLessonProgress()
    {
        if(!Learning) return;
        var a=apprentice;
        if(!a.equipped && ShopChapter==8 && a.gifts.Count>0 && a.hero.equipmentSlots.Any(s=>
            s.equippedItem is {isBroken:false,playerCrafted:true,quality:>=Grade.Fine})) a.equipped=true;
        if(ShopChapter==9 && !a.scrollHelp)
        {
            string id=EquipmentBlueprintItemRules.ScrollId;
            int missing=EquipmentBlueprintItemRules.ScrollCost(1)-inventory.GetConsumableQuantity(id);
            if(missing>0) inventory.Receive(ItemRegistry.CreateInstance(id).ToInventoryItem(missing));
            a.scrollHelp=true;
        }
        if(ShopChapter>=10)
        {
            if(fealty.Find(0)?.Fulfilled==true) a.supplied=true;
            PlanLessonMaterials();
            if(ShopChapter==11 && a.supplied && LessonTrained)
                ReachLessonCheckpoint();
        }
    }

    // 同一份契约可能跨日交付。按当前仓库、品质上限和实交量计算缺口。
    private int LessonStockFor(Fealty.Supply line)=>inventory.GetItems().Where(i=>
        line.Matches(i.equipment) && i.equipment.quality<=supplyCap).Sum(i=>i.quantity);
    private Fealty.Supply LessonSupply()
    {
        var contract=fealty.Find(0);
        if(contract==null) return null;
        Fealty.Supply waiting=null,available=null;
        var forge=blacksmithWorkshop;
        foreach(var line in contract.orders)
        {
            if(line.Left<=LessonStockFor(line)) continue;
            // 先提示完成已投料的一批。某一类缺货时，还能安排另一类。
            if(forge.GetQueue(Bench.Forging).Any(j=>j.blueprintId==line.recipe)) return line;
            waiting??=line;
            if(available==null && forge.CanEnqueueBlueprint(Bench.Forging,line.Definition,inventory,ItemQualityRules.AllMask,out int count,out _) && count>0)
                available=line;
        }
        return available??waiting;
    }
    private string LessonRecipe=>ShopChapter==11 ? LessonSupply()?.recipe??Sword : Sword;
    // 只读取本期契约、已备货与真实货架。收集提示不刷新商店，不派遣队伍，也不赠送材料。
    private readonly Dictionary<string,int> lessonShortages=new();
    private DistrictIncident lessonSource;
    private string lessonMaterial, lessonMarketItem;
    private bool LessonNeeds(string id)=>ShopChapter>=10 && id!=null && lessonShortages.ContainsKey(id);
    private bool LessonOffer(AdventureSite.Offer offer)=>offer.item?.item!=null &&
        LessonNeeds(offer.item.item.definitionId) && offer.payment==null && VisitAffordable(offer);

    private void PlanLessonMaterials()
    {
        lessonShortages.Clear();
        lessonSource=null;
        lessonMarketItem=lessonMaterial=null;
        var contract=fealty.Find(0);
        if(apprentice.supplied || contract==null) return;
        var shop=blacksmithWorkshop;
        foreach(var line in contract.orders)
        {
            int n=line.Left-LessonStockFor(line)-shop.GetQueue(Bench.Forging).Where(j=>j.blueprintId==line.recipe).Sum(j=>j.OutputCount);
            if(n<=0) continue;
            var upgrades=shop.BlueprintProficiency.GetUpgrades(line.recipe);
            foreach(var part in line.Definition.materialRequirements)
            {
                lessonShortages.TryGetValue(part.id,out int before);
                lessonShortages[part.id]=before+n*upgrades.RequiredAmount(part.amount);
            }
        }
        foreach(string id in lessonShortages.Keys.ToArray())
        {
            int remaining=lessonShortages[id]-inventory.GetConsumableQuantity(id);
            if(remaining<=0) lessonShortages.Remove(id);
            else lessonShortages[id]=remaining;
        }
        if(lessonShortages.Count==0) return;
        var city=playerTeams.BaseCity;
        var board=ShopChapter==11?districtEvents.At(city):null;
        int best=0;
        if(board!=null)
        foreach(var e in board.entries)
        {
            if(e.done) continue;
            if(e.Visit?.site is AdventureSite site && site.IsMerchant && !site.BuysItems && e.until>Today && SiteTime<site.Expires)
            {
                var o=site.offers.FirstOrDefault(LessonOffer);
                if(o!=null && best<4){lessonSource=e;lessonMaterial=o.item.item.definitionId;best=4;}
            }
            if(e.Node==null || e.Combat || e.Node.IsDepleted || e.owner==Claim.City || board.Plan(e)!=null) continue;
            bool find=e.Pending is LocationEventKind.Seam or LocationEventKind.Cache;
            if(!find && (e.dispatch!=null ? e.dispatch.Left(Today)>0 : BlockResponse(board,e,false)!=null)) continue;
            foreach(string id in lessonShortages.Keys)
            {
                var def=ItemRegistry.Find(id);
                if(def==null || !GatheringLocationSystem.Supplies(e.Node.Definition,def)) continue;
                int score=find || e.dispatch!=null ? 5 :
                    GatheringLocationSystem.ToItemType(e.Node.Definition.resourceType)==def.type?3:1;
                if(score<=best) continue;
                best=score;
                lessonSource=e;
                lessonMaterial=id;
            }
        }
        lessonMarketItem=city.marketGoods.Where(g=>g.Tradable && g.IsBasicMaterial && LessonNeeds(g.definitionId)
            && g.price<=gold*(long)g.quantity).OrderBy(g=>g.quality).Select(g=>g.definitionId).FirstOrDefault();
        if(best<2 && lessonMarketItem!=null) lessonSource=null;
        if(lessonSource==null) lessonMaterial=lessonMarketItem??lessonShortages.Keys.First();
    }

    private bool LessonTrained=>ArtisanGrowth.Level(blacksmithWorkshop.Artisan.productionExperience)>=2 &&
        apprentice.trained;
    private bool LessonStationLocked(Bench station)=>Learning &&
        station!=Bench.Forging && (station!=Bench.Processing || ShopChapter<6);
    private bool LessonPrecision => ShopChapter==8 || ShopChapter==4 && apprentice.first && !apprentice.fine;
    private bool LessonGuest(Visitor v)=>Learning && v!=null && Array.IndexOf(apprentice.guests,v)>=0;
    private bool LessonPolish(EquipmentItem item)=>Learning && ShopChapter==6 && item!=null &&
        apprentice.blanks.Contains(item.instanceId) && !apprentice.refined.Contains(item.instanceId);

    private void UnlockLessonBench()
    {
        if(!Learning || ShopChapter<6) return;
        var worker=blacksmithWorkshop.Artisan;
        var node=ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing)
            .branches.Find(b=>b.id=="craftsmanship").nodes[0];
        if(worker.GetSkillLevel(node.id,SkillType.Production)==0)
            worker.AddSkill(SkillRegistry.CreateInstance(node.id,1));
    }

    // 只对练习指定的铁剑保底，仍要实付原料、产能，等生产队列完成。
    private void PrepareLessonSword(BlacksmithJob job)
    {
        if(!Learning || job.blueprintId!=Sword) return;
        var e=job.equipment;
        if(ShopChapter==6 && LessonWaiting(2) && e.quality<EquipmentProcessingRules.LimitFor(job.worker) &&
           !LessonStock(x=>LessonPolish(x) || apprentice.refined.Contains(x.instanceId)))
        {
            if(e.quality<Grade.Qualified) e.SetQuality(Grade.Qualified);
            e.processingPoints=Math.Max(1,e.processingPoints);
            apprentice.blanks.Add(e.instanceId);
        }
        else if(ShopChapter==2 || ShopChapter==4 || ShopChapter==7 || ShopChapter==8)
        {
            bool precise=job.options.precise && EquipmentCraftQualityRules.CalculateMaterialScore(job.consumedMaterials)>=1;
            var minimum=precise && ShopChapter>=4 ? Grade.Fine : Grade.Qualified;
            if(e.quality<minimum) e.SetQuality(minimum);
        }
    }

    private void LessonStored(BlacksmithJob job)
    {
        if(!Learning || job.equipment==null) return;
        var e=job.equipment;
        if(job.blueprintId==Sword)
        {
            apprentice.swords+=job.OutputCount;
            if(ShopChapter==4 && job.options.precise && e.quality>=Grade.Fine &&
                EquipmentCraftQualityRules.CalculateMaterialScore(job.consumedMaterials)>=1)
                apprentice.usedPrecision=true;
        }
        if(job.guaranteedPolish && LessonPolish(e) && e.quality>=Grade.Fine)
            apprentice.refined.Add(e.instanceId);
        if(apprentice.hero!=null && e.playerCrafted && e.quality>=Grade.Fine &&
           apprentice.hero.equipmentSlots.Any(s=>FitsPlan(s,EquipmentRegistry.Find(e.definitionId))))
            apprentice.gifts.Add(e.instanceId);
    }

    private bool LessonItemAllowed(Visitor v, InventoryItem item)=>!Learning || v!=apprentice.guests[2]?.deal?.units[0].order ||
        item.equipment!=null && apprentice.refined.Contains(item.equipment.instanceId);
    private bool PreferLessonFine(Visitor v)=>Learning && v!=null && v==apprentice.guests[1]?.deal?.units[0].order;

    // 已过期或主动谢绝的来客会在下次摇铃补位，不占用新的引导步骤。
    private bool NeedGuest(int i)
    {
        var a=apprentice;
        if(a.guests[i] is Visitor v && (visitors.Waiting(v) || visitors.accepted.Contains(v))) return false;
        return i switch
        {
            0=>!a.first, 1=>!a.fine, 2=>ShopChapter==6, 3=>Today>=3 && a.hero==null, _=>false
        };
    }
    private bool LessonBell=>ShopChapter>=4 && (NeedGuest(0) || NeedGuest(1) || NeedGuest(2) || NeedGuest(3));
    // 第三天英雄主动登门，不消耗当天摇铃，不顶掉柜台的未结订单。
    private void WelcomeLessonHero()
    {
        if(!Learning || Today!=3 || !NeedGuest(3)) return;
        SeatLessonGuest(3,new System.Random(settings.seed^0x4C5353));
    }
    private void SeatLessonGuest(int i,System.Random rng)
    {
        int seat=Array.IndexOf(visitors.slots,null);
        if(seat<0){seat=visitors.slots.Length;Array.Resize(ref visitors.slots,seat+1);}
        var v=apprentice.guests[i]=visitors.slots[seat]=CreateLessonOrder(i,rng);
        if(v.hero!=null) visitors.lastHero=Today;
    }
    private int RingLessonBell(System.Random rng)
    {
        int count=0;
        for(int i=0;i<4;i++)
        {
            if(!NeedGuest(i)) continue;
            SeatLessonGuest(i,rng);
            count++;
        }
        if(count>0) visitors.RecordRing(Today);
        return count;
    }

    private Visitor CreateLessonOrder(int index,System.Random rng)
    {
        bool hero=index==3;
        var recipe=EquipmentRegistry.Find(Sword);
        var guest=new Visitor{type=hero?VisitorType.Hero:VisitorType.Soldier,style=index==1?1:0,
            rate=hero?140:100,tier=1,staysUntil=Today+4,duration=4,
            deal=new VisitDeal{arrival=Today,seed=rng.Next(),offer=visitors.board.Offer(Today),
                firstNature=new[]{GuestNature.豪爽,GuestNature.识货,GuestNature.耐心,GuestNature.务实}[index]}};
        if(hero)
        {
            var h=CharacterRegistry.CreateProfessionInstance("human_warrior",UnitRace.Human,random:rng);
            h.displayName="雷恩";
            h.heroRecruitPrice=TavernRecruitmentSystem.HeroCost(h);
            guest.hero=h;
        }
        else
        {
            var soldiers=UnitRegistry.Units.Where(x=>x.race==UnitRace.Human && x.equipmentSlots.Any(s=>FitsPlan(s,recipe)))
                .OrderBy(x=>x.rank).ToArray();
            var unit=soldiers[index%soldiers.Length];
            guest.soldierId=unit.id;
            guest.name=unit.displayName;
        }
        guest.story=index switch
        {
            0=>"城门口刚换了岗，我那把旧剑就断在了鞘里。给我一把合格的铁剑吧，赶在下一班岗前送来，我再添些钱。",
            1=>"听说你这里的剑不错。合格的就能交差，不过要是有优质的，我愿多付一笔。还带了些精锻辅料给你试手。",
            2=>"上次的剑救了我一命。这回想要把新打的铁剑，请你亲手再精锻一道，至少做到优质。我等得起。",
            _=>"我叫雷恩。城外的路越来越难走了，想找个靠得住的工匠同行。给我一把合格的铁剑试试手，合适的话，我就留下来。"
        };
        var grade=index==2 ? Grade.Fine : Grade.Qualified;
        var line=new VisitorLine{id=Sword,quality=grade,amount=1,itemValue=EquipmentQualityRules.Price(recipe.value,grade,0),
            service=index==2?ServiceKind.精锻:ServiceKind.无};
        var order=new Visitor{type=guest.type,hero=guest.hero,soldierId=guest.soldierId,name=guest.name,rate=guest.rate,
            staysUntil=guest.staysUntil,duration=4,style=guest.style,tier=1,lines={line}};
        var u=new VisitUnit{order=order,arrival=Today,kind=DemandKind.采购,value=new[]{120,130,260,200}[index]};
        guest.deal.units.Add(u);
        if(index==0) u.extras.Add(new VisitExtra{kind=ExtraKind.加急,label="提前 1 回合交齐",target=1,coins=30});
        if(index==1)
        {
            u.extras.Add(new VisitExtra{kind=ExtraKind.提质,target=1,label="优质及以上",coins=100});
            foreach(var part in EquipmentRefinementRules.GetRequirements(recipe.category,recipe.type,1))
                u.extras[0].prize.Add(ItemRegistry.CreateInstance(part.ItemId).ToInventoryItem(part.amount*5));
        }
        SyncDeal(guest);
        return guest;
    }

    private void LessonSubmitted(Visitor v,VisitUnit u)
    {
        if(!LessonGuest(v)) return;
        var a=apprentice;
        switch(Array.IndexOf(a.guests,v))
        {
            case 0:a.first=true;break;
            case 1:a.fine=u.extras.Any(x=>x.kind==ExtraKind.提质 && x.earned);break;
            case 2:a.polished=true;break;
        }
        if(a.first && a.fine && a.firstDay==0) a.firstDay=Today;
    }
}
