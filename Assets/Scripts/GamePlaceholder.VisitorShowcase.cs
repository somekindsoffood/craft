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
        visitors=new VisitorBook{lastDay=Today,lastBellDay=Today,lastHero=Today,charge=100};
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
                if(kind==DemandKind.采购 && u.Line.Gear!=null)
                {
                    for(int i=0;i<u.Line.amount;i++)
                    {
                        var e=u.Line.Gear.CreateInstance();
                        e.SetQuality(u.Line.quality);
                        inventory.Receive(e.ToInventoryItem());
                    }
                }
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
    }
}
