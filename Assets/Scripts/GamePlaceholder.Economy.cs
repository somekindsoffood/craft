using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

internal sealed class ShopProgress
{
    public bool legacy;
    public int deliveries, gifts;
    public HashSet<string> earned=new();
    public List<Choice> choices=new();
    public List<string> log=new();
    public sealed class Choice
    {
        public string label;
        public int tier;
        public bool plan,main;
        public List<string> options=new();
    }
}

public sealed partial class GamePlaceholder
{
    private ShopProgress progression=new();

    // 批量兑换或发奖可能一次学习多张图纸。交易完成后、下一次界面绘制前统一下架，
    // 避免在购买循环中改动正在遍历的供应、访客需求和奖励。
    private int reconciledPlanCount=-1;

    private void RefreshLearnedPlans()
    {
        if(inventory==null || inventory.Blueprints.LearnedCount==reconciledPlanCount) return;
        var book=inventory.Blueprints;
        reconciledPlanCount=book.LearnedCount;
        bool Learned(InventoryItem item) => BlueprintOffer.Find(item?.item?.definitionId) is BlueprintOffer p && book.HasBlueprint(p.id);
        void RemovePapers(AdventureSite site)
        {
            site?.offers.RemoveAll(o=>o.blueprint!=null ? book.HasBlueprint(o.blueprint.id) : Learned(o.item));
        }
        foreach(var loc in adventureSites) RemovePapers(loc.site);
        foreach(var city in districtEvents.cities)
            foreach(var incident in city.entries) RemovePapers(incident.Visit?.site);
        if(guilds!=null)
            foreach(var g in guilds.offices)
                for(int i=0;i<g.lots.Count;i++)
                {
                    var lot=g.lots[i];
                    if(!lot.OwnedPlan(inventory)) continue;
                    // 保留货位序号，避免后面的特供货品移入低声望栏位。
                    g.lots[i]=new GuildLot {product=lot.product,tier=lot.tier,sold=true};
                }

        InventoryItem Scrolls(int n)=>ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId).ToInventoryItem(n);
        if(missionManager!=null)
            foreach(var j in missionManager.OutstandingCommissions)
                foreach(var prize in j.prizes)
                    if(Learned(prize.item)) prize.item=Scrolls(10);
        void UpdatePrizes(List<InventoryItem> rewards)
        {
            for(int i=0;i<rewards.Count;i++)
                if(Learned(rewards[i])) rewards[i]=Scrolls(3*rewards[i].quantity);
        }
        foreach(var v in visitors.slots.Concat(visitors.accepted).Where(v=>v!=null).Distinct().ToArray())
        {
            UpdatePrizes(v.prize);
            if(v.deal==null)
            {
                if(v.wares.RemoveAll(l=>l.OwnedPlan(inventory))>0 && v.wares.Count==0 && v.lines.Count==0)
                {
                    visitors.Remove(v);
                    if(v==selectedRequest) selectedRequest=null;
                }
                continue;
            }
            var d=v.deal;
            UpdatePrizes(d.gift);
            foreach(var unit in d.units)
            {
                if(unit.more?.OwnedPlan(inventory)==true) unit.more=null;
                UpdatePrizes(unit.order.prize);
                foreach(var extra in unit.extras) UpdatePrizes(extra.prize);
            }
            // 已成交的条目保留完成进度，不再展示图纸实物。未成交的同款撤下。
            bool Withdraw(VisitUnit unit)
            {
                if(!unit.Selling || !unit.Sale.OwnedPlan(inventory))return false;
                if(!unit.done) return true;
                unit.order.wares[0]=new GuildLot{sold=true,price=unit.Sale.price,product=unit.Sale.product};
                return false;
            }
            if(d.units.RemoveAll(Withdraw)==0) continue;
            if(v==selectedRequest) { demandIndex=0; demandPopup=false; demandMode=""; }
            SyncDeal(v);
            if(d.finished && v==selectedRequest) selectedRequest=null;
        }
        foreach(var choice in progression.choices)
            if(choice.plan) choice.options.RemoveAll(book.HasBlueprint);
    }

    private void MigrateShop(GameCharacter smith)
    {
        if(!progression.legacy) return;
        progression.legacy=false;
        int[] old={0,90,200,350,540,760,1000,1250,1500,1750,2010,2280,2550,2890,3260,3650,4070,4520,5000,5490,
            5990,6500,7020,7550,8100,8670,9260,9870,10500,11160,11860,12600,13380,14200,15060,15960,16900,17890,18920,20000};
        int xp=Math.Max(0,smith.productionExperience);
        int i=Array.FindLastIndex(old,x=>x<=xp);
        int start=ArtisanGrowth.ExperienceForLevel(i+1);
        smith.productionExperience=start+(i==39?0:(xp-old[i])*(ArtisanGrowth.ExperienceForLevel(i+2)-start)/(old[i+1]-old[i]));
        smith.scrollSkillPoints+=i;
        smith.level=i+1;
    }

    private string NoteLoot(string source,string what)
    {
        progression.log.Add(source+" · "+what);
        return " · "+what;
    }

    private IEnumerable<EquipmentDefinition> MissingPlans(int rank) =>
        EquipmentRegistry.Definitions.Where(d=>d.rank==rank && !inventory.Blueprints.HasBlueprint(d.id));

    private string BonusPlan(int rank,Func<EquipmentDefinition,bool> prefer=null)
    {
        rank=Math.Clamp(rank,1,7);
        var plans=MissingPlans(rank).ToList();
        if(prefer!=null && plans.Any(prefer)) plans=plans.Where(prefer).ToList();
        if(plans.Count==0) return WorkshopLoot.Scrolls(inventory,EquipmentBlueprintItemRules.ScrollCost(rank));
        var def=plans[gatheringRandom.Next(plans.Count)];
        inventory.Blueprints.Grant(def.id);
        return def.displayName+"图纸";
    }

    private void CollectionLoot(EquipmentItem item,float seconds)
    {
        if(item==null) return;
        int rank=item.rank;
        float percent=inventory.Blueprints.Collection.ForRank(rank).Completion*100;
        foreach(int mark in new[]{10,25,50})
            if(percent>=mark && progression.earned.Add($"collection{rank}-{mark}"))
                NoteLoot($"{rank}阶收藏 {mark}%",BonusPlan(rank,d=>BlueprintCatalog.For(d.id).Count>=(mark==50?2:mark==25?1:0)));
    }

    private void OfferChoice(string label,int tier,bool plan=false,bool main=true)
    {
        var choice=new ShopProgress.Choice{label=label,tier=tier,plan=plan,main=main};
        if(plan) choice.options=MissingPlans(tier).OrderBy(_=>gatheringRandom.Next()).Take(3).Select(d=>d.id).ToList();
        else
        {
            var pool=WorkshopLoot.Available(blacksmithWorkshop,main,tier).OrderBy(_=>gatheringRandom.Next()).ToList();
            choice.options=pool.GroupBy(p=>p.Station).Select(g=>g.First()).Concat(pool).Distinct().Take(3).Select(p=>p.Name).ToList();
        }
        if(choice.options.Count==0)
        {
            NoteLoot(label,plan?BonusPlan(tier):WorkshopLoot.Grant(inventory,main,7,null,gatheringRandom,tier));
            return;
        }
        progression.choices.Add(choice);
        NoteLoot(label,"前往铁匠铺领取成长奖励");
    }

    private void LevelLoot(int level)
    {
        if(level%5==0) OfferChoice($"工匠 {level} 级",ArtisanGrowth.RecipeRank(level),true);
        if(level is 9 or 17 or 25) OfferChoice($"工匠 {level} 级",1+level/8);
    }

    private string ClaimChoice(ShopProgress.Choice c,string id)
    {
        bool exhausted=c.plan && c.options.Count==0 && id==null;
        if(!exhausted && !c.options.Contains(id)) return "";
        if(!progression.choices.Remove(c)) return "";
        string result;
        if(c.plan) result=id!=null && !inventory.Blueprints.HasBlueprint(id) && inventory.Blueprints.Grant(id)?EquipmentRegistry.Find(id).displayName+"图纸":BonusPlan(c.tier);
        else result=blacksmithWorkshop.UnlockPart(Enum.Parse<ForgeId>(id))?"解锁"+id:
            WorkshopLoot.Grant(inventory,c.main,7,null,gatheringRandom,c.tier);
        return NoteLoot(c.label,result);
    }

    private void DrawRewardChoices(Rect view)
    {
        var r=AtCenter(view.center,Math.Min(740,view.width-28),335);
        ShopFill(r,Walnut,10);
        if(PageCloseButton(r)){shopOverlay=ShopOverlay.None;return;}
        var c=progression.choices.FirstOrDefault();
        if(c==null){shopOverlay=ShopOverlay.None;return;}
        GUI.Label(new Rect(r.x+24,r.y+14,r.width-92,36),$"{c.label}   ·   {c.tier}阶"+(c.plan?"图纸":c.main?"主工具":"模块")+"   任选一项",partySkin.body);
        if(c.plan && c.options.Count==0)
        {
            bool full=!MissingPlans(c.tier).Any();
            string text=full ? $"领取升星卷轴 ×{EquipmentBlueprintItemRules.ScrollCost(c.tier)}" : "领取同阶未学图纸";
            if(partySkin.Button(AtCenter(r.center,264,48),text,true)) notice=ClaimChoice(c,null);
            return;
        }
        float w=(r.width-40)/Math.Max(1,c.options.Count);
        for(int i=0;i<c.options.Count;i++)
        {
            string id=c.options[i];
            var def=c.plan?EquipmentRegistry.Find(id):null;
            var part=c.plan?null:ForgePart.Get(Enum.Parse<ForgeId>(id));
            bool got=!c.plan && blacksmithWorkshop.RackFor(part.Station).owned.Contains(part.id);
            var b=new Rect(r.x+22+i*w,r.y+64,w-6,52);
            if(partySkin.Button(b,def?.displayName??id,true))
            {
                notice=ClaimChoice(c,id);
                if(progression.choices.Count==0) shopOverlay=ShopOverlay.None;
                return;
            }
            GUI.Label(new Rect(b.x+4,b.yMax+8,w-13,165),got?"已拥有，改抽同类奖励":part?.text??def?.category,new GUIStyle(partySkin.body){wordWrap=true,alignment=TextAnchor.UpperLeft});
        }
        GUI.Label(new Rect(r.x+22,r.yMax-46,r.width-44,36),"待领 "+progression.choices.Count+" 份    ·    工具和模块永久解锁，在对应工艺中装配",partySkin.caption);
    }

    private string ExtraLoot(string source,int rank,int plans,int tools,int modules,string bias=null)
    {
        string rewards="";
        if(plans>0 && gatheringRandom.Next(100)<plans) rewards+=NoteLoot(source,BonusPlan(rank));
        if(tools>0 && gatheringRandom.Next(100)<tools) rewards+=NoteLoot(source,WorkshopLoot.Grant(inventory,true,rank,bias,gatheringRandom));
        if(modules>0 && gatheringRandom.Next(100)<modules) rewards+=NoteLoot(source,WorkshopLoot.Grant(inventory,false,rank,bias,gatheringRandom));
        return rewards;
    }

    internal static string GuildBias(Guild kind) => kind switch {
        Guild.Mine or Guild.Forest=>"材料", Guild.Forge or Guild.Knight=>"锻造", Guild.Jewel=>"宝石", Guild.Magic=>"魔法", _=>null };

    private static (int tool,int module) PerfectLootChances(Visitor v)=>v.type switch
    {
        VisitorType.Hero=>(3,12), VisitorType.Guild=>(5,20), VisitorType.Lord=>(5,15), _=>(0,0)
    };

    private string VisitLoot(Visitor v,bool perfect)
    {
        int tier=Math.Min(4,1+(blacksmithWorkshop.ForgeLevel-1)/8);
        if(perfect)
        {
            int n=++progression.gifts;
            if(n%10==0) OfferChoice($"完美谢礼 ×{n}",tier,main:false);
            if(n%50==0) OfferChoice($"完美谢礼 ×{n}",tier);
            return "";
        }
        int count=++progression.deliveries;
        if(count%20==0) OfferChoice($"完成 {count} 项委托",tier);
        return count%5==0 ? NoteLoot("访客委托",WorkshopLoot.Grant(inventory,false,v.tier,null,gatheringRandom)):"";
    }

    private string DungeonLoot(AdventureSite site)
    {
        bool last=site.CurrentStage==null, abyss=last && site.kind==SiteKind.Abyss;
        int floors=site.stages.Count;
        string reward=ExtraLoot("地下城",Math.Clamp(floors,1,7),abyss?100:last?35:5,abyss?20:last?8:1,abyss?60:last?30:5);
        if(last && floors is 3 or 5 or 7 && progression.earned.Add("dungeon"+floors))
            reward+=NoteLoot($"{floors}层首通",WorkshopLoot.Grant(inventory,false,floors,null,gatheringRandom,floors==3?1:floors==5?3:4));
        return reward;
    }
}
