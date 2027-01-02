using System;
using System.Linq;
using UnityEngine.SceneManagement;

public sealed partial class GamePlaceholder
{
    private const int VisitorShowcaseId=0x565331;
    private static bool openVisitorShowcase;
    private bool VisitorShowcase=>settings?.testScenario==VisitorShowcaseId;

    internal static void OpenVisitorShowcase()
    {
        openVisitorShowcase=true;
        SceneManager.LoadScene("Game");
    }

    private void PopulateVisitorShowcase()
    {
        playerTeams.TechnologyTree.Maximize(Technology.Counter);
        var worker=blacksmithWorkshop.Artisan;
        worker.scrollSkillPoints+=4;
        foreach(var branch in ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing).branches
            .Where(b=>b.id is "craftsmanship" or "runes" or "gem" or "art"))
            if(!VisitSkill(branch.id,1)) ArtisanGrowth.Train(worker,branch.nodes[0].id);
        ledger.openingGold=gold=50000;
        visitors=new VisitorBook{lastDay=Today,lastBellDay=Today,bellsUsed=1,lastHero=Today,charge=100};
        var rng=new System.Random(7311);
        void Seat(int seat,VisitorType type,int style,params DemandKind[] kinds)
        {
            var v=visitors.slots[seat]=NewVisit(rng,type);
            v.style=style;
            v.staysUntil=Today+5;
            v.tier=1;
            if(type==VisitorType.Lord) v.name=style>=2?"领主":"领地骑士";
            if(type==VisitorType.Guild) v.name=Visitor.Titles[style];
            var d=v.deal;
            d.units.Clear();
            d.gift.Clear();
            d.lockedGift=null;
            foreach(var kind in kinds)
            {
                int n=seat==0?0:seat==1?1:2;
                var u=MakeUnit(v,kind,rng,1,n);
                d.units.Add(u);
            }
            v.grade=d.units.Max(u=>u.order.grade);
            v.duration=d.units.Max(u=>u.order.duration);
            v.story=DealStory(v);
            RollGuestGift(v,rng);
            SyncDeal(v);
        }
        const DemandKind buy=DemandKind.采购,sell=DemandKind.出售,service=DemandKind.加工;
        Seat(0,VisitorType.Soldier,0,buy);
        Seat(1,VisitorType.Soldier,2,buy,sell);
        Seat(2,VisitorType.Guild,1,service,sell,buy);
        Seat(3,VisitorType.Hero,0,buy,buy);
        Seat(4,VisitorType.Lord,1,buy,service);
        Seat(5,VisitorType.Lord,3,buy,buy,buy,buy,buy);

        // 所有需求确定后再备货，避免库存反过来影响下一位访客的选品。
        playerTeams.TechnologyTree.Maximize(Technology.WarehouseSlots);
        foreach(var v in visitors.slots)
            if(v!=null)
                foreach(var u in v.deal.units)
                    if(!u.Selling) StockVisitorDelivery(u);
    }

    private void StockVisitorDelivery(VisitUnit u)
    {
        var line=u.Line;
        int count=line.amount+u.extras.Where(x=>x.kind==ExtraKind.追加).Sum(x=>x.amount);
        int upgrades=u.extras.Count(x=>x.kind==ExtraKind.提质);
        if(line.Gear==null)
        {
            for(int i=0;i<count;i++)
            {
                if(u.Design)
                {
                    var sheet=DecorationDesign.Create((DecorationRace)line.target,inventory.Designs,blacksmithWorkshop.Ingenuity,relicTier:1);
                    inventory.Designs.Add(sheet);
                    inventory.Receive(sheet.AsItem());
                    continue;
                }
                var item=GemRegistry.Find(line.id)!=null ? GemRegistry.CreateInstance(line.id,null) :
                    ManaShard.Find(line.id)?.item.CreateInstance() ?? ItemRegistry.CreateInstance(line.id);
                if(line.materialQuality>=0)
                    item.SetQuality(ItemQualityRules.Qualities[Math.Min(2,ItemQualityRules.Score(line.materialQuality)+upgrades)]);
                inventory.Receive(item.ToInventoryItem());
            }
            return;
        }

        // 普通验收和追加交货各有足量库存，附加加工另备一批，兼容一键交付的加工品保护。
        void Batch(bool bonus,int quantity)
        {
            var gear=line.Gear.CreateInstance();
            gear.SetQuality(line.quality+(bonus?upgrades:0));
            if(line.service==ServiceKind.凹槽) gear.socketCount=line.target;
            if(line.service==ServiceKind.刻印) gear.magicCapacity=line.target;
            VisitExtra Find(ExtraKind first,ExtraKind last)=>bonus ?
                u.extras.FirstOrDefault(x=>x.kind>=first && x.kind<=last) : null;
            var gem=Find(ExtraKind.镶宝石,ExtraKind.宝石成色);
            if(line.finish==FinishRequest.Gem || gem!=null)
            {
                int rank=Math.Max(line.finish==FinishRequest.Gem?line.level:1,gem?.kind==ExtraKind.镶宝石?gem.target:1);
                var def=gem?.kind==ExtraKind.指定宝石?GemRegistry.Find(gem.id):GemRegistry.Definitions.First(g=>g.rank==rank);
                gear.socketCount=Math.Max(gear.SocketLevel,def.rank);
                gear.socketedGems.Add(GemRegistry.CreateInstance(def.id,new GemAttributes{quality=180,luster=180,pattern=180}));
                gear.socketedCount=gear.GetUsedSocketCount();
            }
            var rune=Find(ExtraKind.镶符文,ExtraKind.指定符文);
            if(line.finish==FinishRequest.Rune || rune!=null)
            {
                int n=Math.Max(line.finish==FinishRequest.Rune?line.level:1,rune?.kind==ExtraKind.镶符文?rune.target:1);
                var def=rune?.kind==ExtraKind.指定符文?RuneRegistry.Find(rune.id):
                    RuneRegistry.Definitions.First(r=>r.magic==Math.Max(1,line.MinRuneMagic));
                gear.magicCapacity=Math.Max(gear.magicCapacity,n*def.magic);
                for(int i=0;i<n;i++) RuneSocketSystem.TrySocketRuneDirect(gear,def.CreateInstance(),out _);
            }
            var decor=Find(ExtraKind.装饰,ExtraKind.指定风格);
            if(line.finish==FinishRequest.Decoration || decor!=null)
            {
                int rank=Math.Max(line.finish==FinishRequest.Decoration?line.level:1,decor?.kind==ExtraKind.高阶风格?decor.target:1);
                gear.SetDecorationStyle(DecorationRegistry.Styles.First(s=>s.rank>=rank &&
                    (decor?.kind!=ExtraKind.种族 || (int)s.race==decor.target) &&
                    (decor?.kind!=ExtraKind.指定风格 || s.id==decor.id)));
            }
            inventory.Receive(gear.ToInventoryItem());
            for(int i=1;i<quantity;i++) inventory.Receive(gear.Duplicate().ToInventoryItem());
        }
        Batch(false,count);
        if(u.extras.Any(x=>x.kind is not (ExtraKind.加急 or ExtraKind.追加))) Batch(true,line.amount);
    }
}
