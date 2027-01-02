using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;
using static Guild;
using static GuildProduct;

internal enum GuildProduct
{
    Ore, Timber, Hide, Fur, Bone, Blood, Crystal, Soul, Building, Plan, GemPlan,
    Star, Kit, Decor, Raw, Stone, Rune, Gear, Relic, Chest
}

internal sealed class GuildLot
{
    internal GuildProduct product;
    internal int price, tier;
    internal bool sold, secondary;
    internal List<InventoryItem> goods = new();
    internal bool OwnedPlan(InventorySystem bag) =>
        goods.Count>0 && product is GuildProduct.Plan or GuildProduct.GemPlan &&
        BlueprintOffer.Find(goods[0].item?.definitionId) is BlueprintOffer plan && bag.Blueprints.HasBlueprint(plan.id);
    internal string Label => string.Join("、",goods.Select(i=>$"{i.displayName} ×{i.quantity}"));
}

internal static class GuildSupply
{
    // 列顺序固定为主供、三个次供。领主府按组织类型计一次，各势力的库存独立。
    internal static readonly Guild[,] Map =
    {
        {Mine, Forge, Knight, Lord}, {Forest, Mine, Forge, Lord},
        {Forest, Forge, Knight, Explorer}, {Forest, Forge, Magic, Lord},
        {Forest, Magic, Knight, Explorer}, {Forest, Magic, Jewel, Explorer},
        {Mine, Magic, Jewel, Forge}, {Magic, Forest, Jewel, Explorer},
        {Mine, Forge, Knight, Lord}, {Forge, Knight, Explorer, Lord},
        {Jewel, Magic, Forge, Explorer}, {Forge, Jewel, Explorer, Lord},
        {Forge, Mine, Jewel, Knight}, {Forge, Forest, Jewel, Lord},
        {Jewel, Mine, Magic, Explorer}, {Jewel, Magic, Knight, Forge},
        {Magic, Jewel, Knight, Explorer}, {Knight, Forge, Forest, Lord},
        {Knight, Magic, Explorer, Lord}, {Explorer, Mine, Knight, Lord}
    };
    internal static readonly string[] Labels = {"矿物","木材","皮革","毛皮","骨骼","血液","魔石","灵魂","建材","装备图纸",
        "宝石图纸","升星卷轴","加工品","装饰","原石","宝石","魔力残片","装备","圣遗物","宝箱"};
    private static readonly ItemType[] Types = { ItemType.Mineral,ItemType.Wood,ItemType.Leather,ItemType.Fur,
        ItemType.Bone,ItemType.Blood,ItemType.MagicStone,ItemType.Soul };
    internal static bool Offers(Guild g,GuildProduct p) =>
        p!=Building && (Map[(int)p,0]==g || Map[(int)p,1]==g || Map[(int)p,2]==g || Map[(int)p,3]==g);

    internal static GuildProduct? Product(InventoryItem x)
    {
        if (x.equipment != null) return Gear;
        if (x.item == null) return null;
        return Product(x.item.type,x.item.definitionId);
    }

    internal static GuildProduct? Product(ItemType type,string id)
    {
        int index=Array.IndexOf(Types,type);
        if (index>=0) return (GuildProduct)index;
        return type switch {
            ItemType.ProcessingSupply=>Kit, ItemType.Decoration=>Decor, ItemType.RawGem=>Raw,
            ItemType.Gem=>Stone, ItemType.ManaShard=>Rune,
            _ when CraftRelic.Tier(id)>0 => Relic,
            _ when id==EquipmentBlueprintItemRules.ScrollId => Star,
            _=>null
        };
    }

    internal static readonly string[][] Choices = {
        new[]{"矿物","魔石","加工品"}, new[]{"木材","皮革","毛皮","骨骼","血液"},
        EquipmentRegistry.Definitions.Select(d=>d.category).Distinct().ToArray(),
        Enumerable.Range(1,7).Select(n=>ItemRegistry.Find("raw_gem_"+n).displayName).ToArray(),
        Enum.GetValues(typeof(RuneType)).Cast<RuneType>().Select(t=>"类型·"+RuneRules.TypeLabel(t))
            .Concat(Enum.GetValues(typeof(RuneOrigin)).Cast<RuneOrigin>().Select(o=>"起源·"+RuneRules.OriginLabel(o))).ToArray(),
        EquipmentRegistry.Definitions.Select(d=>d.category).Distinct().ToArray(),
        new[]{"主题一","主题二","主题三"}, new[]{"军需","加工品","宝箱"}
    };
    internal static int FocusRank(Guild kind) => kind switch {Mine or Forest or Knight or Explorer=>3, _=>1};
    internal static int Shift(int quality, int roll) => quality switch {
        0 => roll<10 ? -2 : roll<35 ? -1 : roll<95 ? 0 : 1,
        1 => roll<15 ? -1 : roll<85 ? 0 : 1,
        _ => roll<5 ? -1 : roll<80 ? 0 : 1
    };
    private static T Pick<T>(IEnumerable<T> items,Random rng)
    {
        var list=items.ToList();
        return list[rng.Next(list.Count)];
    }

    internal static GuildProduct Choose(GuildOffice g,int index,Random rng,bool gold)
    {
        Guild kind=g.kind;
        int grade=gold ? 0 : GuildOffice.Quality(index);
        bool focus=g.focus>0 && g.Level>=FocusRank(kind) && !gold;
        if (!gold)
        {
            if (kind==Lord && index==1 || kind==Forge && index is 1 or 2) return Plan;
            if (index==7) return kind switch { Mine=>Ore,Forest=>Hide,Forge=>Plan,Jewel=>Raw,Magic=>Rune,
                Knight=>Gear,Explorer=>Chest,_=>Gear };
            if (index==11) return kind switch {Mine=>Crystal,Forest=>Fur,Forge=>Plan,Jewel=>GemPlan,
                Magic=>Rune,Knight=>Relic,Explorer=>Chest,_=>Gear};
            if (index==5 && kind==Explorer) return Chest;
            if (focus && index==0) return kind switch {Mine=>new[]{Ore,Crystal,Kit}[g.focus-1],
                Forest=>(GuildProduct)g.focus, Forge=>Plan,Jewel=>Raw,Magic=>Rune,Knight=>Gear,Explorer=>Chest,
                _=>new[]{Gear,Kit,Chest}[g.focus-1]};
        }
        var main=new List<GuildProduct>();
        var other=new List<GuildProduct>();
        for (int i=0;i<Labels.Length;i++)
        {
            var p=(GuildProduct)i;
            if (!Offers(kind,p) || (gold && p is Plan or GemPlan or Chest or Relic or Star) ||
                (p==Relic && grade==0)) continue;
            var pool=Map[i,0]==kind ? main : other;
            pool.Add(p);
            if (p is Gear or Plan or Raw or Rune or Ore && pool==main) pool.Add(p);
            // 领主府只有次供，军需、矿产、战利品占大头，避免小池子反超主供。
            if (kind==Lord && p is Gear or Ore or Plan or Chest) { pool.Add(p); pool.Add(p); }
        }
        var selected=main.Count>0 && (other.Count==0 || rng.Next(100)<(kind==Explorer ? 67 : 75)) ? main : other;
        return Pick(selected,rng);
    }

    internal static GuildLot Roll(GuildOffice g,int index,InventorySystem bag,Random rng,bool gold=false,int race=-1, GuildProduct? requested=null, int? fixedTier=null)
    {
        GuildProduct p=requested ?? Choose(g,index,rng,gold);
        if (p==Building) p=Kit; // 兼容旧档货位
        int grade=gold ? 0 : GuildOffice.Quality(index);
        bool secondary=Map[(int)p,0]!=g.kind;
        int tier=fixedTier ?? Mathf.Clamp(g.supplyTier+Shift(grade,rng.Next(100)),1,7);
        // 同阶和允许的低阶都已学齐时，保留货位的价格档，不再从已学池回抽。
        GuildLot ScrollLot()=>Roll(g,index,bag,rng,gold,race,Star,tier);
        var lot=new GuildLot{product=p,tier=tier,secondary=secondary};
        int focus=!gold && g.Level>=FocusRank(g.kind) ? g.focus-1 : -1;
        int Count(int n) => secondary ? Mathf.Max(1,n/2) : n;
        int price;
        int material=ItemRegistry.MaterialTier(tier);
        void Add(GameItem item,int count=1) => lot.goods.Add(item.ToInventoryItem(count));
        int variant=race>=0 ? race : g.lord!=null ? g.race : rng.Next(3);
        switch (p)
        {
            case Plan: case Gear: case Kit:
                var all=EquipmentRegistry.Definitions.Where(d=>d.rank==tier).ToList();
                if (p==Plan)
                {
                    var missing=all.FindAll(d=>!bag.Blueprints.HasBlueprint(d.id));
                    if(!gold && g.kind==Forge && index==2 && g.lots.Count>=2 && g.lots[1].product==Plan && g.lots[1].goods.Count>0)
                    {
                        string prior=g.lots[1].goods[0].item.definitionId;
                        missing.RemoveAll(d=>EquipmentBlueprintItemRules.GetItemId(d.id)==prior);
                        if(missing.Count==0) missing=EquipmentRegistry.Definitions.Where(d=>d.rank<=Math.Min(7,tier+1) &&
                            !bag.Blueprints.HasBlueprint(d.id) && EquipmentBlueprintItemRules.GetItemId(d.id)!=prior)
                            .OrderBy(d=>Math.Abs(d.rank-tier)).Take(10).ToList();
                    }
                    if (missing.Count==0 && !gold && requested==null)
                    {
                        var lower=EquipmentRegistry.Definitions.Where(d=>d.rank<tier && !bag.Blueprints.HasBlueprint(d.id))
                            .OrderByDescending(d=>d.rank).ToList();
                        if (lower.Count>0) missing=lower.FindAll(d=>d.rank==lower[0].rank);
                    }
                    if (missing.Count==0) return ScrollLot();
                    all=missing;
                }
                if (!gold && p==Gear && g.kind==Knight && grade==2 && g.heroGear!=null)
                {
                    var usable=all.FindAll(d=>g.heroGear(d));
                    if (usable.Count>0) all=usable;
                }
                var options=focus>=0 && g.kind is Forge or Knight
                    ? all.FindAll(d=>d.category==Choices[(int)g.kind][focus]) : null;
                var definition=Pick(options?.Count>0 ? options : all,rng);
                if (p==Plan)
                {
                    Add(Paper(EquipmentBlueprintItemRules.GetItemId(definition.id)));
                    price=grade==0 ? 70 : grade==1 ? 130 : 280;
                    lot.tier=definition.rank;
                }
                else if (p==Kit)
                {
                    int n=Count(rng.Next(5,11));
                    foreach(var part in EquipmentRefinementRules.GetRequirements(definition.category,definition.type,tier))
                        Add(ItemRegistry.CreateInstance(part.ItemId),part.amount*n);
                    price=80;
                }
                else
                {
                    var gear=definition.CreateInstance();
                    gear.SetQuality(grade==2 ? EquipmentQuality.Legendary : grade==1 ? EquipmentQuality.Epic :
                        rng.Next(3)==0 ? EquipmentQuality.Excellent : EquipmentQuality.Fine);
                    gear.processingPoints=rng.Next(2,6);
                    lot.goods.Add(gear.ToInventoryItem());
                    price=gear.quality switch { EquipmentQuality.Legendary=>450,EquipmentQuality.Epic=>200,
                        EquipmentQuality.Excellent=>100,_=>70};
                }
                break;
            case GemPlan: case Raw: case Stone:
                int family=g.kind==Jewel && focus>=0 ? focus : rng.Next(7);
                int level=Math.Min(p==Stone ? 4 : 5,1+(tier-1)*2/3 + (grade==2 ? 1 : 0));
                string id="gem_"+(family*5+level);
                if (p==GemPlan)
                {
                    if (bag.Blueprints.HasBlueprint(id))
                    {
                        var missing=GemRegistry.Definitions.Where(d=>d.rank==level && !bag.Blueprints.HasBlueprint(d.id)).ToList();
                        if (missing.Count==0) return ScrollLot();
                        id=Pick(missing,rng).id;
                    }
                    Add(Paper(GemBlueprintItemRules.GetItemId(id)));
                    price=level==5 ? 480 : 90;
                }
                else if (p==Raw)
                {
                    int raw=Math.Min(3,1+(tier-1)/2);
                    int n=Count(grade>0 || raw==3 ? 1 : rng.Next(3-raw,5-raw));
                    for (int i=0;i<n;i++)
                    {
                        var x=ItemRegistry.CreateInstance("raw_gem_"+((raw-1)*7+family+1));
                        int[] stats={rng.Next(10,301),rng.Next(10,301),rng.Next(10,301)};
                        int axis=rng.Next(3);
                        if (grade>0) stats[axis]=rng.Next(220,301);
                        if (grade==2)
                        {
                            stats[(axis+1)%3]=rng.Next(200,301);
                            stats[(axis+2)%3]=rng.Next(160,301);
                        }
                        x.rawGemAttributes=new RawGemAttributes{quality=stats[0],luster=stats[1],pattern=stats[2]};
                        Add(x);
                    }
                    price=grade==2 ? 280 : grade==1 ? 140 : new[]{50,80,150}[raw-1];
                }
                else
                {
                    var x=GemRegistry.CreateInstance(id,null);
                    x.SetGemAttributes(new GemAttributes{quality=rng.Next(90,241),luster=rng.Next(90,241),
                        pattern=rng.Next(90,241),sourceStoneCount=level});
                    Add(x);
                    price=level==4 ? 420 : 160;
                }
                break;
            case Rune:
                int power=Mathf.Clamp(material+grade,1,4);
                bool bundle=grade==2 && !secondary;
                int affinity=g.kind==Magic && focus>=0 && focus<ManaShard.Affinities ? focus :
                    bundle ? ManaShard.RandomOrigin(rng) :
                    rng.Next(ManaShard.Affinities);
                if(bundle || !gold && g.kind==Magic && index==7)
                {
                    // 同倾向组合提供三种不同规格，定向补货仍优先选库存中没有的规格。
                    var shards=new List<ManaShard>();
                    for(int c=1;c<=6;c++)
                    for(int l=1;l<=ManaShard.MaxAffinityLevel;l++)
                        shards.Add(ManaShard.Get(power,c,affinity,l));
                    if(!bundle)
                    {
                        var missing=shards.FindAll(s=>bag.GetQuantity(s.item.id)==0);
                        if(missing.Count>0) shards=missing;
                    }
                    for(int i=0;i<(bundle?3:1);i++)
                    {
                        int j=rng.Next(shards.Count);
                        Add(shards[j].item.CreateInstance());
                        shards.RemoveAt(j);
                    }
                }
                else Add(ManaShard.Roll(power,rng,affinity));
                price=bundle ? 350 : new[]{40,75,130,220}[power-1];
                break;
            case Star:
                Add(ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId),
                    Count(grade==2 ? rng.Next(75,121) : grade==1 ? rng.Next(30,61) : rng.Next(10,21)));
                price=grade==2 ? 400 : grade==1 ? 190 : 80;
                break;
            case Decor:
                var decor=ItemRegistry.Definitions.Where(d=>d.type==ItemType.Decoration && d.rank==material &&
                    (int)d.decorationAttributes.race==variant).First();
                Add(decor.CreateInstance(),Count(rng.Next(3,7)));
                price=75;
                break;
            case Relic:
                int rank=Mathf.Clamp(tier-(grade==1 ? 1 : 0),1,CraftRelic.MaxTier);
                lot.tier=rank;
                Add(ItemRegistry.CreateInstance(CraftRelic.Id(rank,variant)));
                price=rank<=3 ? 180 : 400;
                break;
            case Chest:
                int size=index==11 ? 3 : index==7 ? 2 : index==5 && g.kind==Explorer ? 1 : grade==2 ? rng.Next(2,4) :
                    grade==1 ? rng.Next(1,3) : rng.Next(2);
                lot.goods.Add(TreasureChest.Create(g.kind==Explorer && focus>=0 ? focus : rng.Next(3),(ChestSize)size,tier,rng));
                price=new[]{70,130,260,480}[size];
                break;
            default:
                var mat=CitySupply.Pick(Types[(int)p],material,rng);
                mat.SetQuality(gold ? ItemQuality.Normal : grade>0 ? ItemQuality.Perfect : ItemQuality.Fine);
                int amount=grade==2 ? rng.Next(40,61) :
                    grade==1 ? rng.Next(20,36) : p==Ore ? rng.Next(30,51) : rng.Next(25,46);
                Add(mat,Count(amount));
                price=grade==2 ? 320 : grade==1 ? 150 : g.kind==Forest ? 75 : 80;
                break;
        }
        lot.price=gold ? lot.goods.Sum(x=>GuildBranch.Value(x)*x.quantity)*5/4 :
            GuildOffice.Scale(price,lot.tier)*(g.kind==Lord ? 2 : 1);
        return lot;
    }

    private static GameItem Paper(string id)
    {
        var def=BlueprintOffer.Find(id);
        return new ItemDefinition{id=id,displayName=def.name,type=ItemType.Special,rank=def.rank,value=def.value}.CreateInstance();
    }
}

// 旧版存档会引用分会和已售商品。保留序列化结构，访客交易仍共用物品估价。
internal sealed class GuildBranch
{
    internal WorldLocation city;
    internal List<GuildLot> stock=new();
    internal int remaining=10;
    internal static int Value(InventoryItem x) => Math.Max(2,x.equipment?.SalePrice ?? x.item.value);
}
