using System;
using System.Collections.Generic;
using System.Linq;
using S=ShopSign;
using N=ShopNotice;

internal enum ShopSign
{
    老铁匠铺,百炼军械,皇家御造,英雄工坊,万货商行,七曜珠宝,星环秘坊,金丝华庭,精工修造,平价铁铺,珍品阁,冒险者之家
}
internal enum ShopNotice
{
    大宗订单,承接急单,承接精锻,宝石镶嵌,符文刻印,私人订制,收购原料,收购珍品,
    库存清仓,军备供应,广招英杰,行会合作,欢迎议价,来料加工,精品专售,薄利多销
}

// 只存放玩家已从仓库取出的展品。看板不读取工艺工具或模块。
internal sealed class ShopBoard
{
    internal sealed class Posting
    {
        internal N kind;
        internal int rank;
        // 沿用旧存档的预付区间。新公告 first 为 0，last 是已付费至哪一回合。
        internal int first,last;
        internal int Fee=>ShopBoard.Fee(rank);
        internal bool Due(int today)=>first<=today && last<today;
    }
    internal int level=1,nextSignDay;
    internal S sign;
    internal List<EquipmentItem> exhibits=new();
    internal List<Posting> notices=new();
    internal const int Columns=4, Rows=3;
    internal int Slots=>4+2*(level-1);
    // 只保存已占用格子的编号，让留空的展示位在取下物品、读档后保持原位。
    private List<int> positions=new();
    internal void RestorePositions() => positions??=Enumerable.Range(0,exhibits.Count).ToList();
    internal EquipmentItem At(int slot)
    {
        int index=positions.IndexOf(slot);
        return index<0?null:exhibits[index];
    }
    internal int Posts=>(level+1)/2;
    internal int UpgradePrice=>level switch {1=>1000,2=>3000,3=>6000,4=>10000,_=>0};
    internal bool Upgrade(ref int gold)
    {
        if(level>=5 || gold<UpgradePrice) return false;
        gold-=UpgradePrice;
        level++;
        return true;
    }
    internal bool Change(S choice,int today)
    {
        if(today<nextSignDay || choice==sign || !Enum.IsDefined(typeof(S),choice)) return false;
        sign=choice;
        nextSignDay=today+3;
        return true;
    }
    internal static int Fee(int rank)=>rank switch {1=>30,2=>75,_=>150};
    internal bool Post(N kind,int rank,Posting replace=null)
    {
        if(rank<1 || rank>3 || !Enum.IsDefined(typeof(N),kind)) return false;
        int index=replace==null?notices.Count:notices.IndexOf(replace);
        if(index<0 || index>=Posts || replace?.kind==kind && replace.rank==rank ||
            notices.Any(x=>x!=replace && x.kind==kind)) return false;
        var posting=new Posting{kind=kind,rank=rank};
        if(replace==null) notices.Add(posting);
        else notices[index]=posting;
        return true;
    }

    internal void RestoreNotices(int today)
    {
        // 旧档换帖时可能同时保留当日结束的旧帖和次日生效的新帖。优先保留已预付的新帖。
        if(!notices.Any(n=>n.first>0)) return;
        notices=notices.Where(n=>n.first==0 || n.last>=today)
            .OrderByDescending(n=>n.first==0 || n.last>today)
            .GroupBy(n=>n.kind).Select(g=>g.First()).Take(Posts).ToList();
        foreach(var n in notices)
            // 旧版主动撤下的帖子也会留到当天结束，不能让它在次日恢复扣款。
            if(n.first<=today && n.last>today) n.first=0;
    }

    internal int Due(int today)=>notices.Where(n=>n.Due(today)).Sum(n=>n.Fee);

    internal int PayNotices(int today,ref int gold)
    {
        int before=gold;
        foreach(var n in notices)
        {
            if(!n.Due(today) || gold<n.Fee) continue;
            gold-=n.Fee;
            n.last=today;
        }
        return before-gold;
    }

    internal const int MaxPerPlan=3;
    internal bool DisplayLimitReached(EquipmentItem item)=>
        exhibits.Count(e=>e.definitionId==item.definitionId)>=MaxPerPlan;

    // 旧档可能已有四件或更多同图纸展品。保留品质最高的三件及其原位，其余按原件入库。
    internal void RestoreExhibits(InventorySystem bag)
    {
        var overflow=exhibits.GroupBy(e=>e.definitionId)
            .SelectMany(g=>g.OrderByDescending(e=>e.quality).Skip(MaxPerPlan)).ToArray();
        foreach(var item in overflow) Return(bag,item);
    }

    internal bool Exhibit(InventorySystem bag,InventoryItem item,int slot=-1)
    {
        if(slot==-1) slot=Enumerable.Range(0,Slots).FirstOrDefault(i=>!positions.Contains(i));
        if(slot<0 || slot>=Slots || positions.Contains(slot) || exhibits.Count>=Slots ||
           item?.equipment is not EquipmentItem e || item.quantity!=1 || !e.playerCrafted ||
           e.isLocked || e.isBroken || exhibits.Contains(e) || DisplayLimitReached(e) || !bag.GetItems().Contains(item) ||
           !bag.TryRemoveItemQuantity(item,1)) return false;
        exhibits.Add(e);
        positions.Add(slot);
        return true;
    }
    internal bool Return(InventorySystem bag,EquipmentItem item)
    {
        int index=exhibits.IndexOf(item);
        if(index<0) return false;
        exhibits.RemoveAt(index);
        positions.RemoveAt(index);
        bag.Receive(item.ToInventoryItem());
        return true;
    }
    internal ShopOffer Offer(int day)
    {
        var result=new ShopOffer{sign=sign};
        foreach(var x in notices)
            if(day>=x.first && day<=x.last) result.ranks[(int)x.kind]=x.rank;
        return result;
    }

    // 每件按最强匹配独立计入，再叠加所有展品。件数上限在展出和读档时统一执行。
    private static readonly int[] Quality={50,60,70,85,100,125,160,200,250};
    internal int Appeal(Func<EquipmentItem,int> match)=>
        exhibits.Sum(e=>VisitUnit.Round(match(e)*Quality[(int)e.quality]/100d));

    // 整柜的品质偏好独立于同款吸引力。按展品现状计算，不写入存档或已生成的委托。
    internal readonly struct DisplayPreference
    {
        internal readonly int gear,gem,rune,decor;
        internal DisplayPreference(List<EquipmentItem> items)
        {
            gear=gem=rune=decor=0;
            foreach(var e in items)
            {
                gear+=(int)e.quality;
                if(e.SocketedGem is GameItem stone)
                {
                    var a=stone.gemAttributes;
                    int color=a==null?0:(a.quality+a.luster+a.pattern)/300;
                    gem+=Math.Clamp(stone.rank+color,0,8);
                }
                int magic=0;
                if(e.socketedRunes!=null)
                    foreach(var t in e.socketedRunes) magic+=t?.runeAttributes?.magic??0;
                rune+=Math.Min(8,magic);
                decor+=Math.Clamp(2*e.decorationStyleRank,0,8);
            }
        }
        internal int For(FinishRequest kind)=>kind switch {
            FinishRequest.Gem=>gem, FinishRequest.Rune=>rune, FinishRequest.Decoration=>decor, _=>0};
        internal int For(ExtraKind kind)=>kind switch {
            >=ExtraKind.镶宝石 and <=ExtraKind.宝石成色=>gem,
            >=ExtraKind.镶符文 and <=ExtraKind.特殊共鸣=>rune,
            >=ExtraKind.装饰 and <=ExtraKind.指定风格=>decor, _=>0};
        internal static bool Roll(int points,Random rng)=>points>0 && rng.Next(100)<points;
    }
    internal DisplayPreference Preference=>new(exhibits);

    // 与 GemRegistry 的 gem_1…gem_35 编号一致，每五阶属于同一系列。
    internal static int GemSeries(string id)=>id!=null && id.StartsWith("gem_",StringComparison.Ordinal)
        && int.TryParse(id.Substring(4),out int number) && number>0?(number-1)/5:-1;

    internal int GearAppeal(EquipmentDefinition plan,BlueprintTraits? current=null)
    {
        var traits=current??BlueprintCatalog.For(plan.id);
        return Appeal(e=>e.definitionId==plan.id?80:e.category==plan.category?15:
            e.traits.Level(traits.first)>=0 || e.traits.Level(traits.second)>=0 || e.traits.Level(traits.third)>=0?10:0);
    }

    // 只描述相对倾向。实际来访和选款还取决于候选范围、生产进度与保底规则。
    internal static string SignSummary(S sign)=>sign switch {
        S.老铁匠铺=>"每位访客的首项基础需求成交后，额外恢复互动充能。",
        S.百炼军械=>"士兵更常来访，采购装备的数量也会增加。英雄来访的机会略有降低。",
        S.皇家御造=>"领主府更常派人来访，委托的基础贡献略有增加。采购装备时也更偏好高品质。",
        S.英雄工坊=>"明显提高英雄来访的机会，英雄也愿意多停留一段时间。士兵来访的机会降低。",
        S.万货商行=>"访客更常带货来卖，向你采购的机会略有降低。",
        S.七曜珠宝=>"七曜宝石协会更常来访。宝石加工、镶嵌和换宝石的需求增多，普通采购略有减少。",
        S.星环秘坊=>"星环法师议会更常来访。刻印、扩槽、附魔和符文共鸣需求增多，普通采购略有减少。",
        S.金丝华庭=>"更常收到装饰和风格设计委托，尤其是指定风格的要求。完成装饰附加条件可多赚金币。",
        S.精工修造=>"明显提高加工委托出现的机会，加工报酬略有提高。普通采购相应减少。",
        S.平价铁铺=>"访客偏爱低阶装备，品质要求更宽松、采购量更大，基础报价略有降低。",
        S.珍品阁=>"访客更可能要求高品质装备，采购报价提高，但每单采购量减少。",
        S.冒险者之家=>"远行者公会更常来访，普通实物奖励有机会换成宝箱。领主府来访的机会降低。",
        _=>""
    };

    internal static string NoticeSummary(N kind,int rank)
    {
        string strength=rank switch {1=>"略微",2=>"明显",_=>"大幅"};
        return kind switch {
            N.大宗订单=>$"访客采购装备时，单笔采购量{strength}增加。英雄和部分高品质订单仍有数量限制。",
            N.承接急单=>$"附带加急要求的机会{strength}提高。提前交货达成加急条件时，还能获得更多额外金币。",
            N.承接精锻=>$"承接加工时，访客委托精锻装备的机会{strength}提高。",
            N.宝石镶嵌=>$"承接加工时，访客委托镶嵌或更换宝石的机会{strength}提高。",
            N.符文刻印=>$"符文刻印、扩槽和附魔委托出现的机会{strength}提高，装备订单也更常附带共鸣要求。",
            N.私人订制=>$"访客提出装饰要求时，点名特定风格的机会{strength}提高。",
            N.收购原料=>$"访客带货出售时，带来矿石、木材和皮革等基础材料的机会{strength}提高。",
            N.收购珍品=>$"访客带来原石、宝石和宝箱的机会{strength}提高。能出售圣遗物的访客也更常带来圣遗物。",
            N.库存清仓=>$"访客选中仓库现货同款装备的机会{strength}提高。只计算完好、未上锁的装备，基础报价略有降低。",
            N.军备供应=>$"访客挑选装备时，选中带有「制式」特性的图纸的机会{strength}提高。",
            N.广招英杰=>$"英雄来访的机会{strength}提高。满足英雄的全部需求后，可以邀请其加入队伍。",
            N.行会合作=>$"行会代表来访的机会{strength}提高，更容易接到行会的采购和加工委托。",
            N.欢迎议价=>$"讲价消耗的互动充能{strength}减少，访客的基础报价略有降低。",
            N.来料加工=>$"访客自备材料、委托你加工的机会{strength}提高。具体工艺取决于工坊已掌握的技能。",
            N.精品专售=>$"访客要求高品质装备的机会{strength}提高，采购报价也会略有提高。",
            N.薄利多销=>$"委托中出现更多基础需求的机会{strength}提高，访客的基础报价略有降低。",
            _=>""
        };
    }
}

// 每位访客到店时锁定当期招牌和公告，已生成的报价、讲价和奖励不随换牌变化。
internal sealed class ShopOffer
{
    internal S sign;
    internal int[] ranks=new int[16];
    internal int this[N n]=>ranks[(int)n];
    internal int OrderRate=>100-(this[N.库存清仓]>0?10:0)-(this[N.欢迎议价]>0?5:0)
        -(this[N.薄利多销]>0?10:0)-(sign==S.平价铁铺?7:0);
    internal int OfficeRate(Guild guild)=>100+((sign,guild) switch {
        (S.七曜珠宝,Guild.Jewel) or (S.星环秘坊,Guild.Magic)=>105,
        (S.冒险者之家,Guild.Explorer)=>84,_=>0
    });
    internal int TypeRate(VisitorType type)=>100+(type switch {
        VisitorType.Soldier=>sign==S.百炼军械?56:sign==S.英雄工坊?-28:0,
        VisitorType.Lord=>sign==S.皇家御造?70:sign==S.冒险者之家?-28:0,
        VisitorType.Hero=>this[N.广招英杰]*25+(sign==S.英雄工坊?70:sign==S.百炼军械?-21:0),
        _=>this[N.行会合作]*20
    });
    internal int ServiceRate(ServiceKind service)=>100+(service switch {
        ServiceKind.精锻=>50*this[N.承接精锻],
        ServiceKind.镶嵌 or ServiceKind.换宝石=>50*this[N.宝石镶嵌]+(sign==S.七曜珠宝?70:0),
        ServiceKind.宝石加工=>sign==S.七曜珠宝?70:0,
        ServiceKind.刻印 or ServiceKind.扩槽 or ServiceKind.附魔=>40*this[N.符文刻印]+(sign==S.星环秘坊?70:0),
        ServiceKind.装饰 or ServiceKind.风格设计=>sign==S.金丝华庭?105:0,_=>0
    });
    internal int TermRate(ExtraKind k)
    {
        int bonus=0;
        if(k==ExtraKind.加急) bonus+=40*this[N.承接急单];
        if(k is >=ExtraKind.镶宝石 and <=ExtraKind.宝石成色 && sign==S.七曜珠宝) bonus+=70;
        if(k is >=ExtraKind.镶符文 and <=ExtraKind.特殊共鸣 && sign==S.星环秘坊) bonus+=70;
        if(k is >=ExtraKind.类型共鸣 and <=ExtraKind.特殊共鸣) bonus+=40*this[N.符文刻印];
        if(k is >=ExtraKind.装饰 and <=ExtraKind.指定风格 && sign==S.金丝华庭) bonus+=105;
        if(k==ExtraKind.指定风格) bonus+=50*this[N.私人订制]+(sign==S.金丝华庭?35:0);
        return 100+bonus;
    }
}
