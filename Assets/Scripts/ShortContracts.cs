using System;
using System.Collections.Generic;
using System.Linq;
using Random = System.Random;

internal enum ShortKind { Militia, Uniform, Trial, Mine, Levy, Hunt, Muster, Camp }

[Serializable]
internal sealed class ShortContract
{
    internal static readonly (string title,int periods,int income,int standing,string task,string benefit,string prize)[] Terms =
    {
        ("民兵武装",1,60,10,"交付 20 件指定一阶武器，品质不限。","到期为所属势力配装。","普通基础材料 3 种，各 20 份"),
        ("新兵换装",2,70,10,"每期交付两类一阶防具各 12 件，合格及以上。","到期为所属势力配装。","升星卷轴 ×5"),
        ("精锐试制",1,50,15,"交付 5 件指定二阶装备，优质及以上。","到期为所属势力配装。","未学会的二阶装备图纸 ×1，集齐后改发升星卷轴 ×10"),
        ("矿区开拓",2,40,10,"每期采集矿物、木材合计 60 份，无需上交。","本势力领地内矿物、木材产量 +20%。","一阶原石 ×1"),
        ("战备征收",1,80,10,"交付两种指定一阶基础材料各 50 份，普通及以上。","可分批交付，优先扣除低品质材料。","二阶小型宝箱 ×1"),
        ("猎场承包",2,55,10,"每期击败 2 支野兽队伍，采集皮革、毛绒、骨质或血液合计 30 份。","追击领地内的游荡兽群。野兽战斗普通材料 +20%。","随机优质动物材料 ×30"),
        ("临时征召",2,100,10,"每期击败 2 支野怪队伍。","一、二阶编队租借费七折，维护仍按租借时实付价计算。","声望奖励"),
        ("营地清剿",2,90,15,"每期清剿 1 座指定低阶营地。签约后可定位。","清剿营地的常规战利品 +15%。","随机一或二阶小型宝箱 ×1")
    };

    internal ShortKind kind;
    internal int start, period, paidDays, harvested, victories;
    internal Fealty.Contract delivery = new();
    internal string[] materials;
    internal int[] submitted;
    internal CampInstance camp;
    internal string receipt;
    internal string Title => Terms[(int)kind].title;
    internal int Income => Terms[(int)kind].income;
    internal int Periods => Terms[(int)kind].periods;
    // 未记录周期长度的旧约继续使用签约时的十回合规则。
    internal int term;
    internal int Length => term>0 ? term : Fealty.Period;
    internal static int Duration(ShortKind kind) => kind switch {
        ShortKind.Mine or ShortKind.Muster=>5,
        ShortKind.Hunt or ShortKind.Militia or ShortKind.Levy=>6,
        ShortKind.Camp or ShortKind.Uniform=>7,
        _=>8
    };
    internal int Deadline => start + period * Length;
    internal bool Completed => receipt!=null;
    internal int Collected => paidDays*Income;
    internal int Fine => (Collected*3+1)/2;
    internal int Goal => kind switch {
        ShortKind.Mine=>60, ShortKind.Hunt=>32, ShortKind.Muster=>2, ShortKind.Camp=>1,
        ShortKind.Levy=>100, _=>delivery.Target
    };
    internal int Done => kind switch {
        ShortKind.Levy=>submitted.Sum(), ShortKind.Mine=>harvested, ShortKind.Hunt=>victories+harvested,
        ShortKind.Muster or ShortKind.Camp=>victories, _=>delivery.Delivered
    };
    internal static bool Animal(ItemType type) => type is ItemType.Leather or ItemType.Fur or ItemType.Bone or ItemType.Blood;
    internal static bool Ore(ItemType type) => type is ItemType.Mineral or ItemType.Wood;
    internal void Generate(Random rng,Func<EquipmentDefinition,int> priority)
    {
        harvested=victories=paidDays=0;
        receipt=null;
        delivery=new Fealty.Contract();
        camp=null;
        if(kind==ShortKind.Levy)
        {
            materials=ItemRegistry.Definitions.Where(d=>d.rank==1 && CitySupply.Basic(d.type))
                .OrderBy(_=>rng.Next()).Select(d=>d.id).Take(2).ToArray();
            submitted=new int[2];
        }
        if(kind>ShortKind.Trial) return;
        bool uniform=kind==ShortKind.Uniform;
        int rank=kind==ShortKind.Trial ? 2 : 1;
        var pool=EquipmentRegistry.Definitions.Where(d=>d.rank==rank && d.materialRequirements.Count>0 &&
            (uniform ? d.category is "铠甲" or "皮甲" or "头盔" or "帽子" or "鞋子" or "战靴" :
            rank==2 || d.type==EquipmentType.Weapon));
        foreach(var d in pool.OrderByDescending(priority).ThenBy(_=>rng.Next())
            .GroupBy(d=>d.category).Select(g=>g.First()).Take(uniform?2:1))
            delivery.orders.Add(new Fealty.Supply {recipe=d.id,exact=!uniform,required=uniform?12:rank==2?5:20,
                minimum=uniform?EquipmentQuality.Qualified:rank==2?EquipmentQuality.Fine:EquipmentQuality.Damaged});
    }
}

[Serializable]
internal sealed class ShortBoard
{
    internal int batch=-1;
    internal List<ShortContract> offers=new(), active=new();
    internal bool Has(ShortKind kind) => active.Exists(c=>c.kind==kind);
    internal int Daily => active.Sum(c=>c.Income);
    internal void Refresh(int day,int seed,Func<EquipmentDefinition,int> priority,bool districts=false)
    {
        int next=day/Fealty.Period;
        if(batch==next) return;
        batch=next;
        offers.Clear();
        var rng=new Random(unchecked(seed ^ next*82343 ^ 30191));
        int count=rng.Next(3,6);
        var pool=Enum.GetValues(typeof(ShortKind)).Cast<ShortKind>().Where(k=>!Has(k)).OrderBy(_=>rng.Next());
        foreach(var k in pool.Take(count))
        {
            var offer=new ShortContract{kind=k,term=districts?ShortContract.Duration(k):Fealty.Period};
            offer.Generate(rng,priority);
            offers.Add(offer);
        }
    }
}
