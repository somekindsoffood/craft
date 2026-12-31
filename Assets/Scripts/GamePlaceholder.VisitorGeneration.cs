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
        var traits=item.traits;
        if(traits.Count>0) RememberWork("图纸/"+traits.first);
        if(traits.Count>1) RememberWork("图纸/"+traits.second);
        if(traits.Count>2) RememberWork("图纸/"+traits.third);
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
        visitors.board.RestoreNotices(Today);
        visitors.samples.RemoveAll(x=>Today-x.day>=30);
        foreach(var v in visitors.slots.Concat(visitors.accepted).Where(v=>v?.deal!=null).Distinct().ToArray())
            ExpireDemands(v);
        foreach(var v in visitors.accepted.Where(v=>v.deal==null && !v.Complete && Today>v.due).ToArray())
            CancelVisit(v,true);
        int open=inventory.Counter.OpenSlots;
        for(int i=0;i<visitors.slots.Length;i++)
        {
            var guest=visitors.slots[i];
            if(guest==null || guest.AwaitingRecruitment || visitors.accepted.Contains(guest)) continue;
            if(Today>guest.staysUntil || guest.office?.lord!=null && !Welcomes(guest.office))
                visitors.slots[i]=null;
        }
        visitors.SeatOrders(open);
    }

    private bool IntroHeroDue => Today==3 ? visitors.lastHero!=Today : Today>3 && visitors.introHeroes==0;
    private bool HeroDue => IntroHeroDue || (visitors.lastHero==0 ? Today>=3 : Today-visitors.lastHero>=8);
    private bool CanRingBell => visitors.lastBellDay!=Today && playerTeams.BaseCity!=null &&
        (IntroHeroDue || Array.IndexOf(visitors.slots,null,0,inventory.Counter.OpenSlots)>=0);

    private int RingVisitorBell()
    {
        if(!CanRingBell) return 0;
        SettleNotices();
        var state=UnityEngine.Random.state;
        int count=0;
        try
        {
            var rng=new Random(unchecked(visitors.arrivalSeed ^ settings.seed ^ Today*413711));
            int open=inventory.Counter.OpenSlots;
            // 首次保底满柜时临时加座，不顶掉已接的委托，也不增加日常刷新名额。
            if(IntroHeroDue && Array.IndexOf(visitors.slots,null,0,open)<0)
            {
                if(open>=visitors.slots.Length) Array.Resize(ref visitors.slots,open+1);
                open++;
            }
            for(int i=0;i<open;i++)
            {
                if(visitors.slots[i]!=null) continue;
                // 英雄保底优先使用空位。
                bool guaranteeSoldier=Today<=10 && !visitors.slots.Any(x=>x?.deal?.arrival==Today && x.type==VisitorType.Soldier)
                    && !HeroDue;
                var v=visitors.slots[i]=NewVisit(rng,guaranteeSoldier ? VisitorType.Soldier : null,arrival:true);
                count++;
                if(v.hero!=null && (v.lines.Count>0 || v.deal!=null)) visitors.lastHero=Today;
                else if(i==0)
                {
                    // 保底只预留首个柜台，不缩短其他柜台的停留。
                    v.staysUntil=Math.Max(Today,Math.Min(v.staysUntil,visitors.lastHero==0?2:visitors.lastHero+7));
                }
            }
        }
        finally { UnityEngine.Random.state=state; }
        if(count>0) visitors.lastBellDay=Today;
        return count;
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

    // 士兵和英雄的来访保底另行判断。
    private int[] VisitorWeights(ShopOffer offer,out int fine,out int prestige,out List<GuildOffice> lords,
        out List<GuildOffice> unions,out Func<GuildOffice,int> officeWeight)
    {
        int stage=Mathf.Clamp(guilds.forge,1,7);
        int Work(Func<string,bool> match)=>Math.Min(20,visitors.samples.Where(x=>!x.category.StartsWith("图纸/") && match(x.category)).Sum(x=>x.count));
        fine=Work(c=>c=="精品"); int bulk=Work(c=>true);
        prestige=Work(c=>c=="传世");
        bool festival=During(SeasonEvent.Festival), war=During(SeasonEvent.War);
        var offices=guilds.offices.Where(Welcomes).ToList();
        lords=offices.Where(o=>o.lord!=null).ToList();
        unions=offices.Where(o=>o.lord==null).ToList();
        int Weight(GuildOffice g)
        {
            int n=new[]{100,125,160,200}[g.Level]*(20+Work(c=>Favours(g.kind,c)))/20;
            int orders=visitors.samples.Where(s=>s.category.StartsWith("图纸/") &&
                Enum.TryParse<BlueprintTrait>(s.category.Substring(3),out var t) && VisitDeal.Prefers(g.kind,t)).Sum(s=>s.count);
            n=n*(100+Math.Min(40,orders*4))/100;
            if(g.lord!=null && g.lord==fealty.Lord) n*=2;
            if(During(SeasonEvent.Stars) && g.kind is Guild.Jewel or Guild.Magic) n*=2;
            return n*offer.OfficeRate(g.kind)/100;
        }
        officeWeight=Weight;
        // 随机访客的初始权重为 60 / 25 / 10 / 5，七阶仍为 45 / 30 / 15 / 10。
        int growth=5*(stage-1)/6;
        int soldierWeight=(60-15*(stage-1)/6)*(war?130:100);
        int guildWeight=unions.Count==0?0:(25+growth)*unions.Sum(Weight)/unions.Count;
        int heroWeight=(10+growth)*(100+fine*5)*(festival?2:1);
        int lordWeight=lords.Count==0?0:(5+growth)*lords.Sum(Weight)/lords.Count*(20+bulk)/20*(war?2:1);
        var weights=new[]{soldierWeight,guildWeight,heroWeight,lordWeight};
        for(int i=0;i<weights.Length;i++) weights[i]=weights[i]*offer.TypeRate((VisitorType)i)/100;
        return weights;
    }

    private Visitor NewVisit(Random rng,VisitorType? force=null,bool arrival=false)
    {
        var offer=visitors.board.Offer(Today);
        var weights=VisitorWeights(offer,out var fine,out var prestige,out var lords,out var unions,out var weight);
        int stage=Mathf.Clamp(guilds.forge,1,7);
        bool festival=During(SeasonEvent.Festival);
        int roll=DemandRoll(rng,weights);
        var type=force ?? (HeroDue ? VisitorType.Hero : (VisitorType)roll);
        int shift=rng.Next(100);
        int tier=Mathf.Clamp(stage+(shift<10?-2:shift<35?-1:shift<90?0:1),1,7);
        var collection=blacksmithWorkshop.BlueprintProficiency.Collection;
        if(tier!=stage && rng.NextDouble()<collection.ForRank(stage).Completion*.5) tier=stage;
        var v=new Visitor{type=type,tier=tier,deal=VisitDeal.Create(rng,Today)};
        var d=v.deal;
        d.offer=offer;
        d.bargainDiscount=offer[ShopNotice.欢迎议价]*10;
        if(offer.sign==ShopSign.平价铁铺) v.tier=Math.Max(1,v.tier-1);
        if(d.Has(GuestNature.节俭)) v.tier=Math.Max(1,tier-1);
        bool hero=type==VisitorType.Hero;
        bool soldier=type==VisitorType.Soldier;
        bool intro=arrival && hero && Today>=3 && visitors.introHeroes<VisitorBook.IntroLimit;
        if(type is VisitorType.Guild or VisitorType.Lord)
        {
            var g=v.office=WeightedVisit(type==VisitorType.Guild?unions:lords,weight,rng);
            v.style=Visitor.Officer(g.Level,rng.Next(100));
            v.name=type==VisitorType.Lord ?
                (v.style>=2?"领主":"领地骑士") : Visitor.Titles[v.style];
            v.rate=rng.Next(90,111);
            v.story=type==VisitorType.Lord ?
                "城防军要换防了。北门那批守军刚从边境撤下来，辎重车还陷在山道上。我带来了领主盖过印的清单，劳烦您照着备一份，交给我带去城楼。" :
                "行会刚接下一桩远途的差事。头一拨人已经出发了，剩下的还在等这批货。同行都说您的铺子守信用，我就带着清单找来了。";
        }
        if(hero)
        {
            v.rate=rng.Next(130,161);
            v.story="上回穿过山隘，我才知道趁手的装备有多要紧。这次想请您亲手打造。办妥清单上所有需求后，我愿留下效力。";
        }
        if(soldier)
        {
            int rollStyle=rng.Next(100)+4*(stage-1)+fine;
            v.style=rollStyle<52?0:rollStyle<89?1:2;
            v.rate=v.style==0 ? 100 : v.style==1?rng.Next(105,116):rng.Next(115,131);
            v.story=PatrolRequest(v.style);
        }

        if(d.Has(GuestNature.慷慨)) v.rate=VisitUnit.Round(v.rate*1.15);
        if(d.Has(GuestNature.吝啬)) v.rate=VisitUnit.Round(v.rate*.9);
        d.firstBonus=(offer.sign==ShopSign.老铁匠铺?7:0)+(d.Has(GuestNature.豪爽)?25:0)+10*Math.Max(0,(v.office?.Level??0)-1);
        v.rate=VisitUnit.Round(v.rate*offer.OrderRate/100d);
        if(soldier || hero) RequestEquipment(v,rng,stage,prestige,festival,intro);
        bool senior=hero ? v.hero.rank>=3 : v.style>=2;
        int stay=soldier?rng.Next(v.style==0?1:2,3+v.style):type==VisitorType.Lord?rng.Next(3,6):
            senior?(hero?rng.Next(5,8):rng.Next(4,7)):rng.Next(3,6);
        if(d.Has(GuestNature.急躁)) stay=Math.Max(1,stay-1);
        if(d.Has(GuestNature.耐心)) stay++;
        if(hero && offer.sign==ShopSign.英雄工坊) stay++;
        v.staysUntil=Today+stay-1;
        if(intro)
        {
            visitors.introHeroes++;
            v.staysUntil=Today+4;
            v.tier=1;
            v.story="我想先试两件趁手的装备。接单后每项提前一回合交齐，我就愿意加入你的驻军。";
        }
        BuildDemands(v,rng,stage,intro);
        return v;
    }

    // 复用订单种子，反复进出柜台不重抽台词，也不推进订单随机序列。
    private static string DealStory(Visitor v)
    {
        int i=(int)((uint)v.deal.seed%4);
        if(v.deal.units.All(u=>u.Selling))
            return i switch {
                0=>"我从外地带来了一批货物，想换些路费。还缺什么，尽管开口问。",
                1=>"驮马走瘸了一匹，山路又长。这批货若合您的眼缘，就在这儿卸车吧。",
                2=>"隔壁铺子只收成箱的货。我这几件倒是能拆开谈，您先看看成色。",
                _=>"行囊里这些东西跟了我一路。愿意收下几样吗？我还得赶最后一班渡船。"};
        if(i==0 && !string.IsNullOrWhiteSpace(v.story)) return v.story;
        if(v.deal.units.Exists(u=>u.kind==DemandKind.加工) && i==1 && v.hero==null)
            return "东西我自己带来了。同行说您做细活有耐心，清单上这几处，还请您格外留心。";
        return v.type switch {
            VisitorType.Soldier=>i switch {
                1=>"昨夜桥头换岗，风大得把火把都吹熄了。队长让我天一亮就来补给，弟兄们还在营门口等我。",
                2=>"明早要去护送粮车。上次出门有人半路折返借装备，这回总得在出发前把清单点齐。",
                _=>"我跑了三条街，才有人指给我看您门口的招牌。我们要的东西写在这张纸上，麻烦您过目。"},
            VisitorType.Hero=>i switch {
                1=>"有人把我的旧装备挂在酒馆里，说那是屠龙的证物。其实我只是摔下了山。帮我备齐这一单，我就留下来和您并肩作战。",
                2=>"从北境回来后，我一直在找能把细节做对的师傅。若这张单子能全数办妥，往后的战斗尽管叫上我。",
                _=>"我想在这里歇歇脚，也想见识一下您的手艺。替我把这几件事都办成，我就愿意加入驻军。"},
            VisitorType.Guild=>i switch {
                1=>"总会要盘点了，账本上还有几处空白。我把最急着办的写在前头，交货时记得叫我来验收。",
                2=>"上一趟商队回得晚，仓里已经见底。我特意绕路来您这里，总得带点好消息回去。",
                _=>"我们几个在行会里争了一早上，最后一致同意把这单交给您。报酬都列清了，您慢慢看。"},
            _=>i switch {
                1=>"城楼的钟敲了三次，军需官也来催了三次。我把盖了印的清单带来了，请您看看。",
                2=>"领主今早亲自点验了库房。这是他留下的清单，我得带着回执去复命。",
                _=>"下一批补给要分给几处哨所。您每办妥一项，我就能先让一辆车出城。"}};
    }

    private static string PatrolRequest(int style) => style switch
    {
        0 => "师傅，这袋钱是我们几个新兵凑的。下次巡逻要走北边的山路，听说入夜后常有狼群出没。\n\n队里还有人得轮着用装备，您能帮我们把缺的补齐吗？结实耐用就好。",
        1 => "我们小队快换防了。昨晚点过一遍军械，才发现上次护送商队时折损的那一批还没补上。\n\n往后一个月，弟兄们都得守在河谷那头，想在动身前从您这儿带齐。",
        _ => "上回在隘口遇袭，亏得您铺里打的装备，几个弟兄才平安回来。\n\n这趟要护送一支满载粮草的车队，沿途连个修补的地方都没有。我替老伙计们再订一批，还是信您的手艺。"
    };

    // 原来宝石协会有 65% × 1/2 的成品宝石订单，法师议会有 55% × 1/3 的符文订单。
    // 原材料订单改选装备，保留两类成品订单的原有占比。
    private bool RequestFinishedGoods(Visitor v,Random rng,InventorySystem bag,int stage)
    {
        GuildProduct product;
        if(v.office?.kind==Guild.Jewel && rng.Next(200)<65) product=Stone;
        else if(v.office?.kind==Guild.Magic && rng.Next(300)<55) product=Rune;
        else return false;
        var preference=visitors.board.Preference;
        int tier=v.tier;
        if(tier<stage && ShopBoard.DisplayPreference.Roll(product==Stone?preference.gem:preference.rune,rng))
            tier++;
        var item=GuildSupply.Roll(v.office,0,bag,rng,true,-1,product,tier).goods[0].item;
        v.lines.Add(new VisitorLine{id=item.definitionId,requestedName=item.displayName,itemValue=Math.Max(2,item.value),
            amount=1,materialQuality=ItemQuality.None});
        return true;
    }

    private static bool FitsPlan(UnitEquipmentSlot slot,EquipmentDefinition d) =>
        d.type==slot.type && d.rank>=slot.minRank && d.rank<=slot.maxRank &&
        (slot.allowedNames==null || slot.allowedNames.Count==0 || slot.allowedNames.Contains(d.category));

    private enum PlanSource { Stock, Recent, Learned, Expanded }
    private static PlanSource SelectPlanSource(bool soldier,int roll)
    {
        // 士兵 35 / 30 / 30 / 5，英雄 10 / 50 / 35 / 5。缺少对应候选时再回退。
        if(roll<(soldier?35:10)) return PlanSource.Stock;
        if(roll<(soldier?65:60)) return PlanSource.Recent;
        return roll<95?PlanSource.Learned:PlanSource.Expanded;
    }

    private void RequestEquipment(Visitor v,Random rng,int stage,int prestige,bool festival,bool intro=false)
    {
        var all=EquipmentRegistry.Definitions;
        bool Known(EquipmentDefinition d)=>inventory.Blueprints.HasBlueprint(d.id);
        var stock=inventory.GetItems().Where(x=>x.equipment!=null && !x.equipment.isLocked && !x.equipment.isBroken &&
            x.equipment.decorationStyleRank==0 && x.equipment.socketedGems.Count==0 && x.equipment.socketedRunes.Count==0)
            .GroupBy(x=>x.equipment.definitionId).ToDictionary(g=>g.Key,g=>g.ToArray());
        var recent=visitors.samples.Select(x=>x.category).ToHashSet();
        bool soldier=v.type==VisitorType.Soldier;
        var source=SelectPlanSource(soldier,rng.Next(100));
        bool match=source==PlanSource.Stock;
        var options=all.Where(x=>Known(x) || stock.ContainsKey(x.id) ||
            stage>=3 && source==PlanSource.Expanded && x.rank<=stage+1).ToList();
        if(options.Count==0) options=all.Where(x=>x.rank==1).ToList();
        if(v.type==VisitorType.Hero)
        {
            // 入门委托只招募一阶一级英雄。
            int limit=intro || visitors.lastHero==0?0:Math.Min(39,(stage-1)*5+rng.Next(6)+Math.Min(4,prestige));
            int progress=Math.Max(0,limit-rng.Next(3));
            int rank=1+progress/HeroGrowth.MaxLevel;
            // 英雄职业、技能和等级不按订单装备筛选。
            var p=ProfessionRegistry.Professions.Where(x=>x.tier==rank).OrderBy(_=>rng.Next()).First();
            var h=CharacterRegistry.CreateProfessionInstance(p.id,p.race,random:rng);
            h.level=1+progress%HeroGrowth.MaxLevel;
            CharacterRegistry.ApplyProfessionStats(h,p.id,rng);
            h.heroRecruitPrice=TavernRecruitmentSystem.HeroCost(h);
            v.hero=h;
            if(intro) return;
        }
        while(options.Count>0)
        {
            var preferred=match ? options.Where(x=>stock.ContainsKey(x.id)).ToList() :
                source==PlanSource.Recent ? options.Where(x=>recent.Contains(x.category) && Known(x)).ToList():new();
            if(preferred.Count==0 && source!=PlanSource.Expanded) preferred=options.Where(Known).ToList();
            var pool=preferred.Count==0?options:preferred;
            int distance=pool.Min(x=>Math.Abs(x.rank-v.tier));
            var plan=ShopPlan(v,pool.Where(x=>Math.Abs(x.rank-v.tier)==distance).ToList(),
                x=>v.deal.PlanWeight(v,x,KnownTraits(x.id))*(match && stock.TryGetValue(x.id,out var list)?1+Math.Min(8,list.Length):1),rng);
            var line=new VisitorLine{id=plan.id,amount=1};
            if(soldier)
            {
                // 同批优先不同的士兵，并保证每位来客都能穿戴自己要的装备。
                var troops=UnitRegistry.Units.Where(u=>u.equipmentSlots.Any(s=>FitsPlan(s,plan)))
                    .OrderBy(u=>visitors.slots.Any(x=>x?.soldierId==u.id))
                    .ThenBy(u=>Math.Abs(u.rank-plan.rank)).ThenBy(_=>rng.Next()).ToList();
                if(troops.Count==0) { options.Remove(plan); continue; }
                v.soldierId=troops[0].id;
                v.name=troops[0].displayName;
                line.amount=Visitor.Quantity(plan.rank,rng);
                line.quality=Visitor.Minimum(v.style,rng.Next(100));
                if(match && stock.TryGetValue(plan.id,out var goods))
                    line.quality=(EquipmentQuality)Math.Min((int)line.quality,Math.Max((int)EquipmentQuality.Poor,goods.Max(x=>(int)x.equipment.quality)));
            }
            else
            {
                line.quality=Visitor.HeroQuality(v.hero.rank,rng.Next(10000));
                if(stage<6 && line.quality>EquipmentQuality.Legendary) line.quality=EquipmentQuality.Legendary;
                if(Today<450 && line.quality==EquipmentQuality.Holy) line.quality=EquipmentQuality.Legendary;
                AddFinish(line,v,stage,festival,rng,v.deal.offer);
            }
            line.itemValue=EquipmentQualityRules.Price(plan.value,line.quality,0);
            v.tier=plan.rank;
            v.lines.Add(line);
            return;
        }
    }

    private void AddFinish(VisitorLine line,Visitor v,int stage,bool festival,Random rng,ShopOffer offer)
    {
        int chance=new[]{2,5,12,20,30,42,55}[stage-1];
        if(stage>=3) chance+=v.style*3+(festival?10:0)+Math.Min(10,visitors.samples.Where(s=>s.category=="Processing").Sum(s=>s.count));
        bool usual=rng.Next(100)<chance;
        var preference=visitors.board.Preference;
        if(!usual && preference.gem+preference.rune+preference.decor==0) return;
        var pool=new List<FinishRequest>();
        if(VisitSkill("gem",line.Gear.rank)) pool.Add(FinishRequest.Gem);
        if(VisitSkill("runes",line.Gear.rank)) pool.Add(FinishRequest.Rune);
        if(VisitSkill("art",line.Gear.rank)) pool.Add(FinishRequest.Decoration);
        if(pool.Count==0) return;
        // 额外触发只从展示过且工匠已解锁的类别中抽取。
        if(!usual)
        {
            int points=pool.Sum(f=>preference.For(f));
            if(points==0 || rng.Next(100*ShopBoard.Columns*ShopBoard.Rows)>=points) return;
            pool.RemoveAll(f=>preference.For(f)==0);
        }
        line.finish=WeightedVisit(pool,f=>preference.For(f)+(f switch {
            FinishRequest.Gem when offer.sign==ShopSign.七曜珠宝=>170,
            FinishRequest.Rune when offer.sign==ShopSign.星环秘坊=>170,
            FinishRequest.Decoration when offer.sign==ShopSign.金丝华庭=>205,_=>100}),rng);
        line.level=line.finish==FinishRequest.Gem?Math.Min(3,1+(stage-1)/3):1;
        if(ShopBoard.DisplayPreference.Roll(preference.For(line.finish),rng))
        {
            // 加工要求仍受当前进度约束。符文用单枚魔力衡量，原有枚数要求不变。
            switch(line.finish)
            {
                case FinishRequest.Gem:
                    if(line.level<1+stage/2 && VisitSkill("gem",line.level+1)) line.level++;
                    break;
                case FinishRequest.Rune:
                    if(stage>=2) line.target=rng.Next(2,Math.Min(4,1+stage/2)+1);
                    break;
                case FinishRequest.Decoration:
                    if(blacksmithWorkshop.Ingenuity>0) line.level=rng.Next(2,blacksmithWorkshop.Ingenuity+2);
                    break;
            }
        }
        line.amount=Math.Min(2,line.amount);
    }
}
