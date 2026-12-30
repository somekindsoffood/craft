using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static GuildGoal;

internal enum GuildGoal
{
    MineSites, Exhausted, Rescue, Minerals, MagicMining, PureOre, MineralsFound, HiddenSeam, PerfectOre,
    NatureHunt, Hides, Logging, Hunt, Samples, Camps, PerfectHide, Kills, Elite,
    Variety, Forged, Excellent, Precision, Repeat, Crafts, Epic, Styled, Points, Legendary,
    RawTypes, Cut, Luster, Pattern, Clarity, Socket, Series, Flawless, GrandCut, Masterpiece,
    Essence, RuneStudy, Origin, Vessel, Resonance, DualResonance, Ancient, Armed, Six, Ritual,
    Arms, Wins, Matched, Troops, FineArms, Champion, Inferior, Victories, Slayer,
    Sites, Survey, Floors, Clear, Journey, Opened, Themes, Deep, Abyss, Timber, Masonry
}

internal enum GuildTarget { None, Beast, Dragon, Champion, Raiders, Vanguard, Army }

// 委托发布时冻结具体要求，接取时才放置专属战队。完成标记只进不退。
internal sealed class GuildRequirements
{
    internal string[] recipes;
    internal EquipmentQuality quality;
    internal int minPower, gemRank=1, stat, pieces=3;
    internal bool met,legacy;
    internal GuildTarget targetKind;
    internal MapWarband enemy;
}

internal sealed class GuildOrder
{
    internal GuildGoal goal;
    internal string title, text;
    internal int grade, tier, fame, target, done, end, minRank;
    // 只用于读取旧存档中的同名字段，委托金币始终由位阶和难度决定。
    [NonSerialized] internal int openingGold;
    internal int RewardGold => GuildOffice.Scale(GuildOffice.GoldByGrade[grade],tier);
    internal bool accepted;
    internal GuildRequirements spec=new();
    internal bool Completed => accepted && (Gear ? done >= target : spec.met || (!Delivery && done>=target));
    internal bool FitsGear(EquipmentItem item) => Gear && item != null && !item.isBroken && !item.isLocked &&
        item.rank >= minRank && Matches(item) && item.quality >= spec.quality &&
        item.socketedGems.Count == 0 && item.socketedRunes.Count == 0 && item.decorationStyleRank == 0;
    internal bool Gear => goal is Arms or FineArms;
    internal bool RequiresForge => Gear || goal is Variety or Repeat or Crafts or Forged or Precision or Points
        or Troops or Excellent or Epic or Legendary;
    internal bool MatchesRecipe(string id) => spec.recipes==null ||
        Array.IndexOf(spec.recipes,EquipmentRegistry.CanonicalId(id))>=0;
    internal bool Matches(EquipmentItem item) => MatchesRecipe(item.definitionId);
    internal string TimeLabel(int day) => !accepted ? $"限时 {GuildOffice.Deadlines[grade]} 天" :
        Completed ? (Delivery && !Gear ? "已达标 · 待交货" : "已完成 · 待领奖") : $"剩余 {end-day} 天";
    internal string Requirement => Completed && spec.targetKind!=GuildTarget.None ? $"已击败指定的{GuildHunt.Name(spec.targetKind)}" :
        spec.enemy==null ? text :
        $"击败{spec.enemy.displayName}  ·  坐标 {spec.enemy.tile.x},{spec.enemy.tile.y}  ·  战力 {NpcPolicy.Power(spec.enemy):N0}";
    internal Dictionary<string,int> groups = new();

    internal bool Delivery => IsDelivery(goal);
    internal static bool IsDelivery(GuildGoal goal) => goal is Minerals or PureOre or PerfectOre or Hides or Samples
        or PerfectHide or Essence or Arms or FineArms or Masonry or Timber;
    internal void Step(int n=1,string key=null)
    {
        if (done>=target) return;
        if (key==null) { done=Math.Min(target,done+n); return; }
        groups.TryGetValue(key,out int old);
        groups[key]=old+n;
        done=Math.Min(target,goal switch {
            Repeat or Origin=>Math.Max(done,old+n),
            Variety=>groups.Count(x=>x.Value>=spec.pieces),
            _=>groups.Count
        });
    }

    internal GuildProduct[] Products => goal switch {
        Minerals=>new[]{GuildProduct.Ore,GuildProduct.Crystal},
        Hides=>new[]{GuildProduct.Hide,GuildProduct.Fur},
        Samples=>new[]{GuildProduct.Bone,GuildProduct.Blood},
        Essence=>new[]{GuildProduct.Crystal,GuildProduct.Soul},
        PerfectHide=>new[]{GuildProduct.Hide},
        Arms or FineArms=>new[]{GuildProduct.Gear},
        Masonry=>new[]{GuildProduct.Building},
        Timber=>new[]{GuildProduct.Timber},
        _=>new[]{GuildProduct.Ore}
    };
    internal ItemQuality Minimum => goal switch {
        PerfectHide or PerfectOre=>ItemQuality.Perfect,
        PureOre=>ItemQuality.Fine,
        _ when tier>=6 && goal!=Masonry && !spec.legacy => ItemQuality.Fine,
        _=>ItemQuality.Normal
    };
    internal List<(InventoryItem item,int count)> Take(InventorySystem bag)
    {
        var result=new List<(InventoryItem,int)>();
        var items=bag.GetItems();
        foreach (var p in Products)
        {
            int need=Gear ? target-done : target/Products.Length;
            if (need<=0) continue;
            foreach (var x in items.Where(x=>GuildSupply.Product(x)==p)
                .OrderBy(x=>x.equipment?.rank ?? x.item.rank).ThenBy(x=>x.equipment?.SalePrice ?? (int)x.item.quality))
            {
                if (x.equipment is EquipmentItem e)
                {
                    if (!FitsGear(e)) continue;
                }
                else if (x.item.rank<minRank || x.item.quality<Minimum) continue;
                int n=Math.Min(need,x.quantity);
                result.Add((x,n));
                need-=n;
                if (need==0) break;
            }
        }
        return result;
    }
    internal int Progress(InventorySystem bag)
    {
        if (!Delivery || Gear) return done;
        int progress=Take(bag).Sum(x=>x.count);
        if (accepted && progress>=target) spec.met=true;
        return progress;
    }
    internal bool Ready(InventorySystem bag) => Gear ? done + Take(bag).Sum(x=>x.count) >= target : Progress(bag)>=target;
    internal bool HandOverGear(InventorySystem bag, IReadOnlyDictionary<InventoryItem,int> batch)
    {
        if (!accepted || !Gear || batch == null || batch.Count == 0) return false;
        int count = 0;
        foreach (var pair in batch)
        {
            if (!bag.ContainsItem(pair.Key) || !FitsGear(pair.Key.equipment) || pair.Value <= 0 ||
                pair.Value > pair.Key.quantity || pair.Value > target - done - count) return false;
            count += pair.Value;
        }
        foreach (var pair in batch) bag.TryRemoveItemQuantity(pair.Key,pair.Value);
        done += count;
        return true;
    }
    internal bool Deliver(InventorySystem bag)
    {
        if (!Delivery) return true;
        var selected=Take(bag);
        if (Gear && done>=target) return true;
        if (selected.Sum(x=>x.count)!=(Gear ? target-done : target)) return false;
        if (Gear) return HandOverGear(bag,selected.ToDictionary(x=>x.item,x=>x.count));
        foreach(var pair in selected) bag.TryRemoveItemQuantity(pair.item,pair.count);
        return true;
    }
}

internal sealed partial class GuildLeague
{
    // 每行按五档排列，同一目标可由不同发布人提出不同规模的要求。
    internal static readonly (GuildGoal goal,string title)[][] Catalog = {
        new[]{(MineSites,"矿脉调查"),(Minerals,"战略储备"),(Exhausted,"深层开采"),(MagicMining,"魔石勘探"),
            (Rescue,"矿区复工"),(PureOre,"精纯矿藏"),(MineralsFound,"矿区远征"),(HiddenSeam,"隐藏矿脉"),(PerfectOre,"无瑕矿藏"),(Exhausted,"大地之心")},
        new[]{(NatureHunt,"林地巡猎"),(Hides,"猎人的储备"),(Logging,"古木采伐"),(Samples,"血色样本"),
            (Hunt,"猛兽追踪"),(Camps,"林区肃清"),(PerfectHide,"完美兽皮"),(Kills,"狩猎季"),(Elite,"巨兽猎手"),(Hunt,"荒野之王")},
        new[]{(Variety,"工坊试单"),(Forged,"制式装备"),(Excellent,"品质检验"),(Precision,"精工锻造"),
            (Repeat,"熟能生巧"),(Crafts,"百工之长"),(Epic,"锻造大师"),(Styled,"华丽武装"),(Points,"极致工艺"),(Legendary,"传世之作")},
        new[]{(RawTypes,"原石样本"),(Cut,"宝石雕琢"),(Luster,"流光溢彩"),(Pattern,"天然纹理"),
            (Clarity,"坚实晶体"),(Socket,"精准镶嵌"),(Series,"七彩收藏"),(Flawless,"无瑕之作"),(GrandCut,"大师雕刻"),(Masterpiece,"星辰瑰宝")},
        new[]{(Essence,"魔力样本"),(RuneStudy,"符文研究"),(Origin,"起源追溯"),(Vessel,"魔力容器"),
            (Resonance,"初次共鸣"),(DualResonance,"双重共鸣"),(Ancient,"古代符文"),(Armed,"魔法武装"),(Six,"六重共鸣"),(Ritual,"星环仪式")},
        new[]{(Arms,"新兵武装"),(Wins,"骑士训练"),(Matched,"荣耀试炼"),(Troops,"制式军备"),
            (FineArms,"精锐武装"),(Champion,"骑士授勋"),(Elite,"精英讨伐"),(Inferior,"以少胜多"),(Victories,"荣耀远征"),(Slayer,"屠龙者")},
        new[]{(Sites,"初次远行"),(Survey,"地图测绘"),(Camps,"营地清剿"),(Floors,"地下探险"),
            (Clear,"遗迹调查"),(Journey,"跨境远征"),(Opened,"宝藏猎人"),(Themes,"未知领域"),(Deep,"绝境探索"),(Abyss,"深渊挑战")},
        new[]{(Masonry,"城墙修缮"),(Timber,"木料征集"),(Arms,"军需补给"),(Camps,"边境清剿"),
            (FineArms,"近卫换装"),(Hides,"冬季储备"),(Elite,"边境威胁"),(Styled,"卫队礼装"),(Victories,"王国远征"),(Epic,"领主珍藏")}
    };
    // 每个新栏位先独立判定交货订单，其余从行业模板抽取。
    internal static readonly int[] GearChance={12,15,30,10,12,35,10,25};
    private static readonly string[] GearTitle={"矿队配装","猎装订制","工坊供货","鉴定师订单","秘法器具","骑士军需","远行装备","领主军备"};
    internal Func<bool> districtRules;

    internal void Fill(GuildOffice g, int limit, int firstSlot=0)
    {
        int stage=g.boardTier;
        int max=Math.Min(g.Level+1,(stage+1)/2);
        int normal=Math.Min(max,stage/2);
        while (g.issued<limit)
        {
            int grade=rng.Next(5)==0 ? Math.Min(max,normal+1) : Math.Min(firstSlot+g.issued,normal);
            var all=Catalog[(int)g.kind];
            if (districtRules?.Invoke()==true)
            {
                // 采购已迁往柜台。只使用进度许可的非交货模板，避免低阶抽到高阶目标。
                var pool=Enumerable.Range(0,2*(max+1))
                    .Where(i=>!GuildOrder.IsDelivery(all[i].goal) && !g.board.Any(t=>t.goal==all[i].goal))
                    .OrderBy(i=>Math.Abs(i/2-grade)).ThenBy(_=>rng.Next()).ToList();
                if(pool.Count>0) g.board.Add(Create(g.kind,pool[0],stage));
                else
                {
                    // 低阶领主府原有三张采购模板。空栏用同难度的驻军、探索任务补齐，
                    // 避免同一目标一次行动重复结算多份贡献。
                    var fallback=new[]{(Guild.Explorer,0),(Guild.Knight,1),(Guild.Explorer,1),
                        (Guild.Explorer,2),(Guild.Forest,0),(Guild.Mine,0),(Guild.Forge,0)};
                    var free=fallback.Where(x=>!g.board.Any(t=>t.goal==Catalog[(int)x.Item1][x.Item2].goal))
                        .OrderBy(_=>rng.Next()).ToArray();
                    if(free.Length==0) break;
                    g.board.Add(Create(free[0].Item1,free[0].Item2,stage));
                }
                g.issued++;
                continue;
            }
            bool supply=rng.Next(100)<GearChance[(int)g.kind];
            var choices=Enumerable.Range(0,2*(max+1))
                .Where(i=>all[i].goal is not (Arms or FineArms) && !g.board.Any(t=>t.title==all[i].title || t.goal==Journey && all[i].goal==Journey))
                .OrderBy(i=>Math.Abs(i/2-grade)).ThenBy(_=>rng.Next()).ToList();
            if (supply || choices.Count==0)
            {
                var t=NewOrder(grade>=2 ? FineArms : Arms,GearTitle[(int)g.kind],grade,stage);
                var original=Enumerable.Range(grade*2,2).FirstOrDefault(i=>all[i].goal is Arms or FineArms);
                if(all[original].goal is Arms or FineArms && original/2==grade) t.title=all[original].title;
                SpecifyGear(t,g);
                g.board.Add(t);
            }
            else g.board.Add(Create(g.kind,choices[0],stage));
            g.issued++;
        }
    }

    private GuildOrder NewOrder(GuildGoal goal,string title,int d,int tier) => new()
    {
        goal=goal,title=title,grade=d,tier=tier,minRank=Math.Max(1,tier-1),
        fame=rng.Next(new[]{8,15,25,40,80}[d],new[]{13,21,36,61,101}[d])
    };

    internal GuildOrder Create(Guild kind,int k,int tier)
    {
        var def=Catalog[(int)kind][k];
        var t=NewOrder(def.goal,def.title,k/2,tier);
        if(t.goal==Forged && tier==1 && districtRules?.Invoke()==true)
        {
            t.target=6;
            t.text="制造任意装备 6 件，成品无需上交";
        }
        else if (t.Gear) SpecifyGear(t,offices.Find(g=>g.kind==kind) ?? new GuildOffice{kind=kind});
        else Configure(t,kind);
        if(districtRules?.Invoke()==true)
        {
            if(t.goal==Journey) { t.title="并肩远征"; t.target=2; t.text="协助驻军成功执行两次城市计划，出兵、英雄、军备或资助均可"; }
            if(t.goal==Survey) { t.target=3; t.text="响应三类不同的领地事件"; }
            if(t.goal==Sites) t.text="处理不同的领地事件";
            if(t.goal==Hunt && t.spec.targetKind==GuildTarget.None) t.text="击败领地兽群";
            if(t.goal==Elite && t.spec.targetKind==GuildTarget.None) t.target=1;
            if(t.goal==Rescue) { t.target=1; t.text="清剿资源点守卫或击退开采袭击"; }
            if(t.spec.targetKind!=GuildTarget.None) t.text=t.text.Replace("地图生成","领地事件中生成");
        }
        return t;
    }

    internal void Record(GuildGoal goal,int n=1,string key=null,int rank=7,int power=int.MaxValue)
    {
        foreach (var t in Tracking(goal))
            if(t.minRank<=rank && power>=t.spec.minPower) t.Step(n,key);
    }
    private IEnumerable<GuildOrder> Tracking(GuildGoal goal)
    {
        foreach(var g in offices)
            foreach(var t in g.board)
                if(t.accepted && t.goal==goal && t.spec.targetKind==GuildTarget.None && day<t.end && !t.Completed)
                    yield return t;
    }
    internal void Gather(WorldLocation location,GatheringResult result,string key=null)
    {
        var state=location.gathering;
        int rank=state.Definition.rank;
        var type=GatheringLocationSystem.ToItemType(state.Definition.resourceType);
        if (type is ItemType.Mineral or ItemType.MagicStone)
        {
            mining=Math.Max(mining,state.Definition.EncounterRank);
            Record(MineSites,key:key??location.tile.ToString(),rank:rank);
            Record(MineralsFound,result.totalQuantity,rank:rank);
            Record(HiddenSeam,result.totalQuantity,rank:rank);
            if (state.IsDepleted) Record(Exhausted,rank:rank);
            if (type==ItemType.MagicStone) Record(MagicMining,result.totalQuantity,rank:rank);
        }
        else
        {
            hunting=Math.Max(hunting,state.Definition.EncounterRank);
            if (type==ItemType.Wood) Record(Logging,result.totalQuantity,rank:rank);
        }
    }
    internal void DiscoverSeam(int rank)
    {
        foreach (var t in Tracking(HiddenSeam))
            if(rank>=t.minRank) t.Step(t.target);
    }
    private void VisitRegion(Vector2Int tile)
    {
        int id=region?.Invoke(tile) ?? -1;
        foreach(var t in Tracking(Journey))
            if (t.spec.legacy) t.Step(key:tile.ToString());
            else if (id>=0) t.Step(key:id.ToString());
    }
    internal void Visit(WorldLocation site)
    {
        if (site?.site==null) return;
        Record(Sites,key:site.tile.ToString());
        VisitRegion(site.tile);
        Record(Survey,key:site.site.kind.ToString());
    }
    internal void DefeatTarget(MapWarband target)
    {
        if (target==null) return;
        foreach (var g in offices)
            foreach (var t in g.board)
                if (t.accepted && t.spec.enemy==target && day<t.end)
                {
                    t.Step();
                    t.spec.enemy=null;
                }
    }
    internal void Win(BattleEncounter e,int rank,bool district=false)
    {
        var enemies=e.Battle.Actors.Where(a=>a.team==BattleTeam.Right).ToList();
        int enemy=enemies.Sum(a=>a.StartingPower);
        int ally=e.Battle.Actors.Where(a=>a.team==BattleTeam.Left).Sum(a=>a.StartingPower);
        battle=Math.Max(battle,rank);
        DefeatTarget(e.SourceWarband);
        void Victory(GuildGoal goal)=>Record(goal,rank:rank,power:enemy);
        Victory(Wins); Victory(Victories);
        if (enemy>=ally && enemy>0) Victory(Matched);
        if (enemy>=ally*1.25f && enemy>0) Victory(Slayer);
        if (e.LeftFormationCount<e.RightFormationCount) Victory(Inferior);
        if (enemies.Any(a=>a.isCharacter)) Victory(Champion);
        Record(Kills,enemies.Where(a=>!a.isCharacter).Sum(a=>a.stackCount-a.RemainingStackCount),rank:rank,power:enemy);
        if (e.SourceCamp!=null || e.SourceWarband?.faction==FactionRegistry.Wild) Victory(NatureHunt);
        if (e.SourceCamp!=null)
        {
            Victory(Camps);
            if (e.SourceCamp.isElite) Victory(Elite);
        }
        if (e.SourceWarband?.huntOrigin!=null) Record(Hunt);
        if (e.EventLocation?.gathering!=null) Record(Rescue);
        if (e.Dungeon==null) return;
        var site=e.Dungeon;
        Record(Floors);
        if(!district) {Record(Sites,key:e.tile.ToString()); VisitRegion(e.tile); Record(Survey,key:site.kind.ToString());}
        if (site.ClearedStages+1!=site.stages.Count) return;
        dungeon=Math.Max(dungeon,site.stages.Count);
        Record(Clear); Record(Themes,key:site.Theme.ToString());
        if (site.stages.Count>=6) Record(Deep);
        if (site.stages.Count==7) Record(Abyss);
    }
    internal void CampaignVictory(BattleSystem fight,DistrictIncident e,BattleTeam foes)
    {
        var enemy=fight.Actors.Where(a=>a.team==foes).ToList();
        var allies=fight.Actors.Where(a=>a.team!=foes).ToList();
        int power=enemy.Sum(x=>x.StartingPower);
        battle=Math.Max(battle,e.rank);
        void WinGoal(GuildGoal goal)=>Record(goal,rank:e.rank,power:power);
        WinGoal(Wins);
        WinGoal(Victories);
        if(power>=allies.Sum(x=>x.StartingPower)) WinGoal(Matched);
        if(allies.Count<enemy.Count) WinGoal(Inferior);
        Record(Kills,enemy.Where(a=>!a.isCharacter).Sum(a=>a.stackCount-a.RemainingStackCount),rank:e.rank,power:power);
        if(e.guards?.faction==FactionRegistry.Wild) WinGoal(NatureHunt);
        if(e.kind==DistrictKind.Camp)
        {
            WinGoal(Camps);
            if(e.elite) WinGoal(Elite);
        }
    }

    internal void Workshop(BlacksmithJob job)
    {
        if (job.IsGemBlueprintJob)
        {
            var x=job.gem;
            gem=Math.Max(gem,Math.Min(7,2*x.rank-1));
            var a=x.gemAttributes;
            void Gem(GuildGoal goal,int stat=0,int legacy=0,string key=null)
            {
                foreach(var t in Tracking(goal))
                    if(x.rank>=t.spec.gemRank && stat>=(t.spec.stat==0 ? legacy : t.spec.stat)) t.Step(job.OutputCount,key);
            }
            Gem(Cut);
            Gem(Series,key:((int.Parse(x.definitionId.Substring(4))-1)/5).ToString());
            foreach (var input in job.consumedMaterials)
                if(input.item?.type==ItemType.RawGem) Record(RawTypes,key:input.item.definitionId);
            Gem(Luster,a.luster,200);
            Gem(Pattern,a.pattern,230);
            Gem(Clarity,a.quality,250);
            Gem(Flawless,Math.Min(a.luster,Math.Min(a.pattern,a.quality)),180);
            if(x.rank>=4) Record(GrandCut,job.OutputCount);
            Gem(Masterpiece,a.quality+a.luster+a.pattern,700);
            return;
        }
        var gear=job.equipment;
        if(job.IsBlueprintJob)
        {
            forge=Math.Max(forge,gear.rank);
            int n=job.OutputCount;
            void Made(GuildGoal goal,string key=null)
            {
                foreach(var t in Tracking(goal))
                    if(gear.rank>=t.minRank && t.Matches(gear) && gear.quality>=t.spec.quality) t.Step(n,key);
            }
            Made(Variety,gear.definitionId); Made(Repeat,gear.definitionId); Made(Crafts,gear.category); Made(Forged);
            if(job.options.precise) Made(Precision);
            if(gear.processingPoints>=5) Made(Points);
            if(gear.quality>=EquipmentQuality.Fine) Made(Troops);
            if(gear.quality>=EquipmentQuality.Excellent) Made(Excellent);
            if(gear.quality>=EquipmentQuality.Epic) Made(Epic);
            if(gear.quality>=EquipmentQuality.Legendary) Made(Legendary);
            return;
        }
        if(job.function==BlacksmithFunction.Decoration && !job.decorationFailed && gear.decorationStyleRank>0) Record(Styled,rank:gear.rank);
        if(job.function==BlacksmithFunction.Socketing) Record(Socket,key:gear.instanceId,rank:gear.rank);
        if(job.function!=BlacksmithFunction.Enchanting) return;
        if(job.processingOption==EquipmentProcessingOption.Engrave) Record(Vessel,key:gear.instanceId,rank:gear.rank);
        if(job.processingOption!=EquipmentProcessingOption.Enchant || !job.runes.All(r=>gear.socketedRunes.Any(x=>x.instanceId==r.instanceId))) return;
        foreach(var r in job.runes)
        {
            Record(RuneStudy,key:r.definitionId);
            Record(Origin,key:r.runeAttributes.origin.ToString());
            if(r.runeAttributes.magic>=3) Record(Ancient);
        }
        if(gear.socketedRunes.Count>=3) Record(Armed,key:gear.instanceId,rank:gear.rank);
        if(gear.ActiveResonances.Count>=1) Record(Resonance,key:gear.instanceId,rank:gear.rank);
        if(gear.ActiveResonances.Count>=2) Record(DualResonance,key:gear.instanceId,rank:gear.rank);
        if(gear.ActiveResonances.Count>=3) Record(Ritual,key:gear.instanceId,rank:gear.rank);
        var distinct=gear.socketedRunes.GroupBy(r=>r.definitionId).Select(x=>x.First().runeAttributes).ToList();
        if(distinct.GroupBy(r=>r.runeType).Any(x=>x.Count()>=6) || distinct.GroupBy(r=>r.origin).Any(x=>x.Count()>=6)) Record(Six,rank:gear.rank);
    }
}
