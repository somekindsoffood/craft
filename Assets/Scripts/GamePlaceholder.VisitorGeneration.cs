using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random=System.Random;
using static GuildProduct;

public sealed partial class GamePlaceholder
{
    private VisitorBook visitors=new();

    private void RecordVisitorProcessing(BlacksmithJob job)
    {
        if(job.function>=BlacksmithFunction.Processing) RememberWork(job.function.ToString());
    }
    private void RecordVisitorCraft(EquipmentItem item,float seconds)
    {
        RememberWork(item.category);
        if(item.quality>=EquipmentQuality.Excellent) RememberWork("精品");
        if(item.quality>=EquipmentQuality.Legendary) RememberWork("传世");
    }
    private void RememberWork(string key)
    {
        var s=visitors.samples.FindLast(x=>x.day==Today && x.category==key);
        if(s==null) visitors.samples.Add(s=new VisitorBook.WorkSample{day=Today,category=key});
        s.count++;
    }

    private void RefreshVisitors()
    {
        if(playerTeams.BaseCity==null || visitors.lastDay==Today) return;
        if(visitors.lastDay==0 && DistrictMode)
        {
            missionManager?.RetirePurchases();
            foreach(var g in guilds.offices)
            {
                int quota=g.issued;
                g.issued=Math.Max(0,quota-g.board.RemoveAll(t=>!t.accepted && t.Delivery));
                if(g.issued<quota && g.closed<0) guilds.Fill(g,quota);
            }
        }
        visitors.lastDay=Today;
        visitors.samples.RemoveAll(x=>Today-x.day>=30);
        foreach(var v in visitors.accepted.Where(v=>!v.Complete && Today>v.due).ToArray())
            CancelVisit(v,true);
        var state=UnityEngine.Random.state;
        try
        {
            var rng=new Random(unchecked(settings.seed ^ Today*413711));
            int open=inventory.Counter.OpenSlots;
            for(int i=0;i<open;i++)
            {
                var guest=visitors.slots[i];
                if(guest==null || guest.AwaitingRecruitment || visitors.accepted.Contains(guest)) continue;
                if(Today>guest.staysUntil || guest.office?.lord!=null && !Welcomes(guest.office))
                    visitors.slots[i]=null;
            }
            visitors.SeatOrders(open);
            for(int i=0;i<open;i++)
            {
                if(visitors.slots[i]!=null) continue;
                bool introduction=StarterScenario && Today==1 && i==0 && visitors.lastHero==0;
                var v=visitors.slots[i]=introduction ? NewVisit(rng,VisitorType.Hero) : NewVisit(rng);
                if(v.hero!=null && v.lines.Count>0) visitors.lastHero=Today;
                else if(i==0)
                {
                    // 保底只预留首个柜台，不缩短其他柜台的停留。
                    v.staysUntil=Math.Max(Today,Math.Min(v.staysUntil,visitors.lastHero==0?2:visitors.lastHero+7));
                }
            }
        }
        finally { UnityEngine.Random.state=state; }
    }

    private static bool Welcomes(GuildOffice g) => g.closed<0 &&
        (g.lord==null || g.lord.ActiveCity && !FactionRegistry.Player.IsEnemy(g.lord.id));
    private static bool Favours(Guild kind,string c) => kind switch {
        Guild.Mine=>c is "锤" or "斧" or "头盔",
        Guild.Forest=>c is "弓" or "弩" or "匕首" or "轻甲",
        Guild.Jewel=>c is "Socketing" or "戒指" or "项链",
        Guild.Magic=>c is "法杖" or "法袍" or "Enchanting",
        Guild.Knight=>c is "剑" or "盾" or "重甲",
        Guild.Explorer=>c is "轻甲" or "匕首" or "Decoration",
        Guild.Forge=>c is "精品" or "Processing", _=>true
    };
    private static T WeightedVisit<T>(IList<T> options,Func<T,int> weight,Random rng)
    {
        int roll=rng.Next(options.Sum(weight));
        foreach(var x in options) if((roll-=weight(x))<0) return x;
        return options[0];
    }

    private Visitor NewVisit(Random rng,VisitorType? force=null)
    {
        int stage=Mathf.Clamp(guilds.forge,1,7);
        int Work(Func<string,bool> match)=>Math.Min(20,visitors.samples.Where(x=>match(x.category)).Sum(x=>x.count));
        int fine=Work(c=>c=="精品"), bulk=Work(c=>true);
        int prestige=Work(c=>c=="传世");
        bool festival=During(SeasonEvent.Festival), war=During(SeasonEvent.War);
        var offices=guilds.offices.Where(Welcomes).ToList();
        var lords=offices.Where(o=>o.lord!=null).ToList();
        var unions=offices.Where(o=>o.lord==null).ToList();
        int Weight(GuildOffice g)
        {
            int n=new[]{100,125,160,200}[g.Level]*(20+Work(c=>Favours(g.kind,c)))/20;
            if(g.lord!=null && g.lord==fealty.Lord) n*=2;
            if(During(SeasonEvent.Stars) && g.kind is Guild.Jewel or Guild.Magic) n*=2;
            return n;
        }
        int a=(65-20*(stage-1)/6)*(war?130:100);
        int b=unions.Count==0?0:(22+8*(stage-1)/6)*unions.Sum(Weight)/unions.Count;
        int c=(10+5*(stage-1)/6)*(100+fine*5)*(festival?2:1);
        int d=lords.Count==0?0:(3+7*(stage-1)/6)*lords.Sum(Weight)/lords.Count*(20+bulk)/20*(war?2:1);
        int roll=rng.Next(a+b+c+d);
        bool first=visitors.lastHero==0;
        bool guarantee=first ? Today>=3 : Today-visitors.lastHero>=8;
        bool opening=DistrictMode && Today==1 && stage==1 && (force==null || force==VisitorType.Soldier);
        var type=force ?? (opening ? VisitorType.Soldier : guarantee ? VisitorType.Hero : roll<a ? VisitorType.Soldier :
            roll<a+b ? VisitorType.Guild : roll<a+b+c ? VisitorType.Hero : VisitorType.Lord);
        int behavior=rng.Next(100);
        bool wants=opening || behavior<65 || behavior>=80 || type==VisitorType.Hero && (first || guarantee);
        bool sells=behavior>=65;
        int shift=rng.Next(100);
        int tier=Mathf.Clamp(stage+(shift<10?-2:shift<35?-1:shift<90?0:1),1,7);
        var collection=blacksmithWorkshop.BlueprintProficiency.Collection;
        if(tier!=stage && rng.NextDouble()<collection.ForRank(stage).Completion*.5) tier=stage;
        var v=new Visitor{type=type,tier=tier};
        bool hero=type==VisitorType.Hero;
        bool soldier=type==VisitorType.Soldier;
        if(type is VisitorType.Guild or VisitorType.Lord)
        {
            var g=v.office=WeightedVisit(type==VisitorType.Guild?unions:lords,Weight,rng);
            v.style=Visitor.Officer(g.Level,rng.Next(100));
            v.name=type==VisitorType.Lord ?
                (war?"战时特使":new[]{"征募官","军需官","骑士侍从","宫廷使者"}[v.style]) : Visitor.Titles[v.style];
            v.rate=rng.Next(90,111);
            v.story=type==VisitorType.Lord ?
                "城防军要换防了。北门那批守军刚从边境撤下来，辎重车还陷在山道上。我带来了领主盖过印的清单，劳烦您照着备一份，交给我带去城楼。" :
                "行会刚接下一桩远途的差事。头一拨人已经出发了，剩下的还在等这批货。同行都说您的铺子守信用，我就带着清单找来了。";
        }
        if(hero)
        {
            v.rate=rng.Next(130,161);
            v.story="上回穿过山隘，我才知道趁手的装备有多要紧。这次想请您亲手打造。要是您这里也缺人，我愿意带上新装备留下来效力。";
        }
        if(soldier)
        {
            int rollStyle=rng.Next(100)+4*(stage-1)+fine;
            v.style=rollStyle<52?0:rollStyle<89?1:2;
            if(opening) v.style=0;
            v.rate=v.style==0 ? 100 : v.style==1?rng.Next(105,116):rng.Next(115,131);
            v.story=PatrolRequest(v.style);
        }

        if(type==VisitorType.Guild && rng.Next(100)<new[]{65,60,20,65,55,20,40}[(int)v.office.kind] ||
            type==VisitorType.Lord && rng.Next(100)<20)
        {
            if(wants) RequestGoods(v,rng);
        }
        else if(wants || soldier || hero) RequestEquipment(v,rng,stage,first && hero,prestige,festival);
        if(wants && v.lines.Count==0) { wants=false; sells=true; }
        if(!wants)
        {
            v.lines.Clear();
            v.story="旅途中带回了一些货物，想在启程前换些路费。可以直接用金币买下。";
        }
        if(hero || soldier) v.tier=v.lines.FirstOrDefault()?.Gear?.rank ?? tier;
        int stay;
        if(soldier)
        {
            stay=rng.Next(v.style==0?1:2,3+v.style);
            v.duration=v.style==0?rng.Next(3,6):v.style==1?rng.Next(4,8):rng.Next(6,11);
            if(DistrictMode && stage==1) v.duration=Math.Max(7,v.duration);
        }
        else
        {
            bool senior=hero ? v.hero.rank>=3 : v.style>=2;
            stay=type==VisitorType.Lord?rng.Next(3,6):senior?(hero?rng.Next(5,8):rng.Next(4,7)):rng.Next(3,6);
            v.duration=type==VisitorType.Lord?rng.Next(10,19):senior?rng.Next(12,21):rng.Next(8,16);
        }
        v.staysUntil=Today+stay-1;
        if(v.lines.Count>0)
        {
            if(v.lines.Count>1 && !hero)
            {
                v.duration+=2*(v.lines.Count-1);
                v.rate+=10*(v.lines.Count-1);
            }
            v.grade=Mathf.Clamp(Math.Max(v.style,(int)v.lines.Max(l=>l.quality)-(int)EquipmentQuality.Fine)
                +(!hero && v.lines.Count>1?1:0)
                +(v.lines.Any(x=>x.finish!=FinishRequest.Plain)?1:0),0,4);
            v.fame=new[]{3,6,10,16,25}[v.grade];
            VisitorRewards(v,rng);
        }
        if(sells) StockVisitor(v,rng);
        return v;
    }

    private static string PatrolRequest(int style) => style switch
    {
        0 => "师傅，这袋钱是我们几个新兵凑的。下次巡逻要走北边的山路，听说入夜后常有狼群出没。\n\n队里还有人得轮着用装备，您能帮我们把缺的补齐吗？结实耐用就好。",
        1 => "我们小队快换防了。昨晚点过一遍军械，才发现上次护送商队时折损的那一批还没补上。\n\n往后一个月，弟兄们都得守在河谷那头，想在动身前从您这儿带齐。",
        _ => "上回在隘口遇袭，亏得您铺里打的装备，几个弟兄才平安回来。\n\n这趟要护送一支满载粮草的车队，沿途连个修补的地方都没有。我替老伙计们再订一批，还是信您的手艺。"
    };

    private void RequestGoods(Visitor v,Random rng)
    {
        var pool=v.office.kind switch {
            Guild.Mine=>new[]{Ore,Crystal}, Guild.Forest=>new[]{Hide,Fur,Bone,Blood},
            Guild.Jewel=>new[]{Raw,Stone}, Guild.Magic=>new[]{Rune,Crystal,Soul},
            Guild.Forge=>new[]{GuildProduct.Kit,Decor}, Guild.Lord=>new[]{GuildProduct.Building,Timber},
            _=>new[]{Timber,Ore,Hide}
        };
        var p=pool[rng.Next(pool.Length)];
        var lot=GuildSupply.Roll(v.office,0,inventory,rng,true,-1,p,v.tier);
        var item=lot.goods[0].item;
        bool material=p<=GuildProduct.Building;
        if(v.type==VisitorType.Lord) v.name="城市总管";
        v.lines.Add(new VisitorLine{id=item.definitionId,requestedName=item.displayName,itemValue=Math.Max(2,item.value),
            amount=material ? rng.Next(10,21)+v.style*10 : p==GuildProduct.Kit?rng.Next(2,6):1,
            materialQuality=material ? (v.style>=2?ItemQuality.Fine:ItemQuality.Normal):ItemQuality.None});
    }

    private static bool FitsPlan(UnitEquipmentSlot slot,EquipmentDefinition d) =>
        d.type==slot.type && d.rank>=slot.minRank && d.rank<=slot.maxRank &&
        (slot.allowedNames==null || slot.allowedNames.Count==0 || slot.allowedNames.Contains(d.category));

    private void RequestEquipment(Visitor v,Random rng,int stage,bool starter,int prestige,bool festival)
    {
        var all=EquipmentRegistry.Definitions;
        bool Known(EquipmentDefinition d)=>inventory.Blueprints.HasBlueprint(d.id);
        var stock=inventory.GetItems().Where(x=>x.equipment!=null && !x.equipment.isLocked && !x.equipment.isBroken &&
            x.equipment.decorationStyleRank==0 && x.equipment.socketedGems.Count==0 && x.equipment.socketedRunes.Count==0)
            .GroupBy(x=>x.equipment.definitionId).ToDictionary(g=>g.Key,g=>g.ToArray());
        var recent=visitors.samples.Select(x=>x.category).ToHashSet();
        int roll=rng.Next(100);
        bool soldier=v.type==VisitorType.Soldier;
        bool match=roll<(soldier?40:10);
        var options=all.Where(x=>Known(x) || !starter && (stock.ContainsKey(x.id) ||
            stage>=3 && roll>=95 && x.rank<=stage+1)).ToList();
        if(options.Count==0) options=all.Where(x=>x.rank==1).ToList();
        bool smallOrder=DistrictMode && stage==1 && soldier;
        int batch=Today==1 ? 2 : 3+v.style;
        if(starter || smallOrder)
        {
            v.tier=1;
            var learned=options.Where(d=>d.rank==1 && Known(d) &&
                BlacksmithWorkshopSystem.WorkerMeetsRequirements(BlueprintSkills(d),d)).ToList();
            if(learned.Count>0) options=learned;
            if(smallOrder && Today==1 && options.Count>0)
            {
                var supply=industries.SelectMany(a=>a.stock).GroupBy(x=>x.item.definitionId)
                    .ToDictionary(g=>g.Key,g=>g.Sum(x=>x.quantity));
                int Possible(EquipmentDefinition d)=>d.materialRequirements.GroupBy(m=>m.id)
                    .Select(g=>supply.TryGetValue(g.Key,out int n) ? n/g.Sum(m=>m.amount) : 0).DefaultIfEmpty().Min();
                int best=options.Max(Possible);
                options=options.Where(d=>Possible(d)>=Math.Min(6,best)).ToList();
            }
        }
        // 低阶订单优先要库存里已有、或现有材料能生产一小批的装备。
        if(smallOrder && Today>1 && options.Count>0)
        {
            // 普通材料做出劣质以上成品的基础概率为 25%，为每件需求预留四次制造机会。
            int Readiness(EquipmentDefinition d)
            {
                int ready=stock.TryGetValue(d.id,out var items) ? items.Count(x=>x.equipment.quality>=EquipmentQuality.Poor) : 0;
                return ready*4+BlacksmithWorkshopSystem.GetMaterialCraftableCount(d,inventory);
            }
            int best=options.Max(Readiness);
            options=options.Where(d=>Readiness(d)>=Math.Min(batch*4,best)).ToList();
        }
        int count=1;
        if(v.type==VisitorType.Hero)
        {
            int limit=starter?0:Math.Min(39,(stage-1)*5+rng.Next(6)+Math.Min(4,prestige));
            int progress=Math.Max(0,limit-rng.Next(3));
            int rank=1+progress/HeroGrowth.MaxLevel;
            var candidates=ProfessionRegistry.Professions.Where(p=>p.tier<=rank)
                .OrderByDescending(p=>p.tier).ThenBy(_=>rng.Next());
            foreach(var p in candidates)
            {
                // 先检查职业槽，再生成有姓名、特质与技能的实际英雄。
                var categories=CharacterRegistry.HeroLoadout(p.id).Split(' ','|').ToHashSet();
                var fitting=options.Where(d=>categories.Contains(d.category)).ToList();
                if(fitting.Count==0) continue;
                var h=CharacterRegistry.CreateProfessionInstance(p.id,p.race,random:rng);
                h.level=p.tier==rank ? 1+progress%HeroGrowth.MaxLevel : 1;
                CharacterRegistry.ApplyProfessionStats(h,p.id,rng);
                h.heroRecruitPrice=TavernRecruitmentSystem.HeroCost(h);
                v.hero=h;
                options=fitting;
                break;
            }
            if(v.hero==null)
            {
                v.hero=CharacterRegistry.CreateRandomProfessionInstance(UnitRace.Human,1,rng);
                options=all.Where(d=>d.rank==1 && v.hero.equipmentSlots.Any(s=>FitsPlan(s,d))).ToList();
            }
            count=starter?1:rng.Next(v.hero.rank>=3?2:1,v.hero.rank==1?3:v.hero.rank==4?5:4);
        }
        // 大单优先找高阶访客，入门期仍只接一种。额外需求只从已知图纸或现货中选。
        else if(!starter && stage>=2 && options.Count>1)
        {
            int chance=soldier ? v.style==2?40:v.style==1?15:0 :
                v.type==VisitorType.Lord ? 40+v.style*12 : 16+v.style*16;
            if(rng.Next(100)<chance)
                count=stage>=5 && v.style>=2 && rng.Next(100)<35 ? 3 : 2;
        }
        var used=new HashSet<int>();
        for(int i=0;i<count && options.Count>0;i++)
        {
            if(i>0 && v.hero==null)
            {
                options.RemoveAll(d=>!Known(d) && !stock.ContainsKey(d.id));
                if(options.Count==0) break;
            }
            var preferred=match ? options.Where(x=>stock.ContainsKey(x.id)).ToList() :
                roll< (soldier?76:60) ? options.Where(x=>recent.Contains(x.category) && Known(x)).ToList():new();
            if(preferred.Count==0 && roll<95) preferred=options.Where(Known).ToList();
            var pool=preferred.Count==0?options:preferred;
            var plan=pool.OrderBy(x=>Math.Abs(x.rank-v.tier))
                .ThenByDescending(x=>v.office!=null && Favours(v.office.kind,x.category))
                .ThenByDescending(x=>match && stock.ContainsKey(x.id)?stock[x.id].Length:0)
                .ThenBy(_=>rng.Next()).First();
            var line=new VisitorLine{id=plan.id,amount=1};
            if(soldier)
            {
                var troops=UnitRegistry.Units.Where(u=>u.equipmentSlots.Any(s=>FitsPlan(s,plan)))
                    .OrderBy(u=>Math.Abs(u.rank-plan.rank)).ThenBy(_=>rng.Next()).ToList();
                if(troops.Count==0) { options.Remove(plan); i--; continue; }
                if(i==0)
                {
                    v.soldierId=troops[0].id;
                    v.name=troops[0].displayName;
                }
                line.amount=smallOrder ? batch : Visitor.Quantity(plan.rank,rng);
                if(i>0) line.amount=Math.Max(1,line.amount/2);
                line.quality=smallOrder ? EquipmentQuality.Poor : Visitor.Minimum(v.style,rng.Next(100));
                if(match && stock.TryGetValue(plan.id,out var goods))
                    line.quality=(EquipmentQuality)Math.Min((int)line.quality,Math.Max((int)EquipmentQuality.Poor,goods.Max(x=>(int)x.equipment.quality)));
            }
            else if(v.hero!=null)
            {
                line.heroSlot=Enumerable.Range(0,v.hero.equipmentSlots.Count)
                    .First(j=>!used.Contains(j) && FitsPlan(v.hero.equipmentSlots[j],plan));
                used.Add(line.heroSlot);
                line.quality=starter ? (DistrictMode && stage==1 ? EquipmentQuality.Qualified : EquipmentQuality.Fine) :
                    i==0?Visitor.HeroQuality(v.hero.rank,rng.Next(10000)):
                    (EquipmentQuality)Math.Max(3,(int)v.lines[0].quality-rng.Next(1,3));
            }
            else
            {
                line.quality=guilds.OrderQuality(v.office,plan.rank,rng.Next(10000));
                line.amount=v.type==VisitorType.Lord ? rng.Next(5,11+5*v.style):rng.Next(1,4+v.style);
                if(line.quality>=EquipmentQuality.Epic) line.amount=line.quality==EquipmentQuality.Epic?rng.Next(1,4):1;
            }
            if(!soldier && !starter && i<2)
            {
                if(stage<6 && line.quality>EquipmentQuality.Legendary) line.quality=EquipmentQuality.Legendary;
                if(Today<450 && line.quality==EquipmentQuality.Holy) line.quality=EquipmentQuality.Legendary;
                AddFinish(line,v,stage,festival,rng);
            }
            line.itemValue=EquipmentQualityRules.Price(plan.value,line.quality,0);
            if(i==0) v.tier=plan.rank;
            v.lines.Add(line);
            options.Remove(plan);
            if(v.hero!=null) options.RemoveAll(d=>!v.hero.equipmentSlots.Where((s,j)=>!used.Contains(j)).Any(s=>FitsPlan(s,d)));
        }
    }

    private void AddFinish(VisitorLine line,Visitor v,int stage,bool festival,Random rng)
    {
        int chance=new[]{2,5,12,20,30,42,55}[stage-1];
        if(stage>=3) chance+=v.style*3+(festival?10:0)+Math.Min(10,visitors.samples.Where(s=>s.category=="Processing").Sum(s=>s.count));
        if(rng.Next(100)>=chance) return;
        bool Ready(BlacksmithFunction f,string id)
        {
            if(playerTeams.TechnologyTree[GlobalTechnology.Station(f)]==0) return false;
            var branch=ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing).branches.Find(x=>x.id==id);
            return branch!=null && blacksmithWorkshop.Artisan?.GetSkillLevel(branch.nodes[line.Gear.rank-1].id,SkillType.Production)>0;
        }
        var pool=new List<FinishRequest>();
        if(Ready(BlacksmithFunction.Socketing,"gem")) pool.Add(FinishRequest.Gem);
        if(Ready(BlacksmithFunction.Enchanting,"runes")) pool.Add(FinishRequest.Rune);
        if(Ready(BlacksmithFunction.Decoration,"art")) pool.Add(FinishRequest.Decoration);
        if(pool.Count==0) return;
        line.finish=pool[rng.Next(pool.Count)];
        line.level=line.finish==FinishRequest.Gem?Math.Min(3,1+(stage-1)/3):1;
        line.amount=Math.Min(2,line.amount);
    }
}
