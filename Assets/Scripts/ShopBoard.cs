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
        internal int rank,first,last;
    }
    internal int level=1,nextSignDay;
    internal S sign;
    internal List<EquipmentItem> exhibits=new();
    internal List<Posting> notices=new();
    internal int Slots=>level+1;
    internal int Posts=>(level+1)/2;
    internal int UpgradePrice=>new[]{0,3000,10000,30000,80000,0}[level];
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
    internal static int Days(N kind)=>kind is N.承接急单 or N.收购原料 or N.库存清仓 or N.欢迎议价 or N.薄利多销?3:5;
    internal static int Fee(N kind,int rank)=>Days(kind)*(rank switch {1=>30,2=>75,_=>150});
    internal bool Post(N kind,int rank,int today,ref int gold)
    {
        notices.RemoveAll(x=>x.last<=today);
        if(rank<1 || rank>3 || !Enum.IsDefined(typeof(N),kind) || notices.Count>=Posts ||
           notices.Any(x=>x.kind==kind) || gold<Fee(kind,rank)) return false;
        gold-=Fee(kind,rank);
        notices.Add(new Posting{kind=kind,rank=rank,first=today+1,last=today+Days(kind)});
        return true;
    }
    internal bool Exhibit(InventorySystem bag,InventoryItem item)
    {
        if(exhibits.Count>=Slots || item?.equipment is not EquipmentItem e || item.quantity!=1 || !e.playerCrafted ||
           e.isLocked || e.isBroken || exhibits.Contains(e) || !bag.GetItems().Contains(item) ||
           !bag.TryRemoveItemQuantity(item,1)) return false;
        exhibits.Add(e);
        return true;
    }
    internal bool Return(InventorySystem bag,EquipmentItem item)
    {
        if(!exhibits.Remove(item)) return false;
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

    // 同件只取最强匹配。相同图纸只计最强两件，第二件折算 30%。
    private static readonly int[] Quality={50,60,70,85,100,125,160,200,250};
    internal int Appeal(Func<EquipmentItem,int> match)
    {
        return Math.Min(150,exhibits.GroupBy(e=>e.definitionId).Sum(group=>
        {
            var values=group.Select(e=>match(e)*Quality[(int)e.quality]).OrderByDescending(n=>n).Take(2).ToArray();
            return VisitUnit.Round((values[0]+(values.Length==2?values[1]*.3:0))/100);
        }));
    }
    // 与 GemRegistry 的 gem_1…gem_35 编号一致，每五阶属于同一系列。
    internal static int GemSeries(string id)=>id!=null && id.StartsWith("gem_",StringComparison.Ordinal)
        && int.TryParse(id.Substring(4),out int number) && number>0?(number-1)/5:-1;

    internal int GearAppeal(EquipmentDefinition plan,BlueprintTraits? current=null)
    {
        var traits=current??BlueprintCatalog.For(plan.id);
        return Appeal(e=>e.definitionId==plan.id?80:e.category==plan.category?15:
            e.traits.Level(traits.first)>=0 || e.traits.Level(traits.second)>=0 || e.traits.Level(traits.third)>=0?10:0);
    }

    internal static readonly string[] Signs={
        "每位访客首项成交额外回充 7 点",
        "士兵权重 +56%，士兵采购量 +21%，英雄权重 −21%",
        "领主府权重 +70%，其基础贡献 +10%，更偏好高品质",
        "英雄权重 +70%，英雄多停留 1 回合，士兵权重 −28%",
        "出售权重 +70%，采购权重 −18%",
        "宝石协会权重 +105%，宝石需求 +70%，采购权重 −10%",
        "法师议会权重 +105%，符文需求 +70%，采购权重 −10%",
        "装饰需求权重 +105%，装饰附加报酬 +18%，更重风格",
        "加工权重 +84%，加工报价 +10%，采购权重 −20%",
        "偏好低阶低品质，采购量 +35%，报价 −7%",
        "偏好高品质，采购报价 +14%，采购量 −20%",
        "远行者权重 +84%，基础奖励偏向宝箱，领主府权重 −28%"
    };
    internal static string Effect(N n,int rank)
    {
        int boost=rank*40;
        return n switch {
            N.大宗订单=>$"采购量 +{rank*15}%",
            N.承接急单=>$"加急权重 +{boost}%，加急报酬 +{rank*10}%",
            N.承接精锻=>$"精锻服务权重 +{rank*50}%",
            N.宝石镶嵌=>$"镶嵌、换宝石权重 +{rank*50}%",
            N.符文刻印=>$"刻印、扩槽、附魔及共鸣权重 +{boost}%",
            N.私人订制=>$"指定装饰风格权重 +{rank*50}%",
            N.收购原料=>$"基础材料售货权重 +{rank*50}%",
            N.收购珍品=>$"宝石、圣遗物、宝箱售货权重 +{boost}%",
            N.库存清仓=>$"库存款采购权重 +{rank*60}%，报价 −10%",
            N.军备供应=>$"制式图纸权重 +{boost}%",
            N.广招英杰=>$"英雄来访权重 +{rank*25}%",
            N.行会合作=>$"行会来访权重 +{rank*20}%",
            N.欢迎议价=>$"讲价充能消耗 −{rank*10}%，报价 −5%",
            N.来料加工=>$"来料加工权重 +{boost}%",
            N.精品专售=>$"有 {rank*20}% 机会择优取品质，采购报价 +{rank*3}%",
            _=>$"有 {rank*10}% 机会多一项需求，报价 −10%"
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
