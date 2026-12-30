using System;
using System.Linq;
using UnityEngine;

// 每个行动至多签一份协作，直接引用已公布的计划，不复制驻军。
public sealed partial class GamePlaceholder
{
    private CityAid aidChoice;
    private Vector2 aidScroll;
    private bool AssignedHero(GameCharacter h)=>ledger.aid.Exists(a=>a.hero==h) ||
        districtEvents.At(playerTeams.BaseCity)?.entries.Any(e=>e.dispatch?.heroes.Contains(h)==true)==true;
    private bool AssignedUnit(GameUnit u)=>ledger.aid.Exists(a=>a.soldiers==u) ||
        districtEvents.At(playerTeams.BaseCity)?.entries.Any(e=>e.dispatch?.units.Contains(u)==true)==true;
    private static string AidName(AidKind k)=>k switch {
        AidKind.Attack=>"加入进攻",AidKind.Defend=>"协助防守",AidKind.Hero=>"英雄支援",
        AidKind.Funds=>"资助行动",_=>"提供军备"
    };
    private bool Incoming(DistrictOrder order)=>order.goal.targetCity==playerTeams.BaseCity;
    private bool LocalPlan(DistrictOrder order)=>districtEvents.At(playerTeams.BaseCity)?.orders.Contains(order)==true;
    private bool AidAvailable(DistrictOrder order)=>order!=null &&
        (LocalPlan(order) || Incoming(order) && districtEvents.cities.Any(c=>c.orders.Contains(order)));
    private static int AidCost(DistrictOrder o)=>75+25*o.goal.rank;
    private static int AidGold(CityAid a)
    {
        int rank=a.order.goal.rank;
        return a.kind switch {
            AidKind.Attack=>100+50*rank,AidKind.Defend=>150+60*rank,AidKind.Hero=>80+40*rank,
            AidKind.Arms=>a.price, _=>0
        };
    }
    private static int AidFame(AidKind k)=>k switch {
        AidKind.Attack=>6,AidKind.Defend=>10,AidKind.Hero=>8,AidKind.Arms=>5,_=>4
    };
    private bool AidWeapon(InventoryItem item,DistrictOrder order)=>item?.equipment is EquipmentItem eq &&
        !eq.isLocked && !eq.isBroken &&
        eq.rank>=Math.Max(1,order.goal.rank-1) && eq.socketedGems.Count==0 && eq.socketedRunes.Count==0 &&
        eq.decorationStyleRank==0 && !NeededGear(eq);
    private bool CanSend(CityAid a)
    {
        var o=a.order;
        if(MissingPoint(o.goal)!=null) return false;
        if(a.kind==AidKind.Arms) return a.equipment!=null && inventory.ContainsItem(a.equipment) && AidWeapon(a.equipment,o);
        if(a.kind==AidKind.Funds) return gold>=AidCost(o);
        var city=CityGuard(playerTeams.BaseCity);
        int count=a.defense ? city.CombatCount : o.units.Count+o.heroes.Count;
        if(count>=WarbandLimits.Combat) return false;
        if(a.kind==AidKind.Hero)
            return a.hero!=null && a.hero.CanFight && !AssignedHero(a.hero) &&
                playerTeams.Base.Characters.Members.Contains(a.hero) &&
                (a.defense?city.HeroCount:o.heroes.Count)<WarbandLimits.Heroes;
        return a.defense==(a.kind==AidKind.Defend) && a.soldiers!=null && !AssignedUnit(a.soldiers) &&
            ReadyUnit(a.soldiers) && playerTeams.Base.Units.Members.Contains(a.soldiers);
    }

    private bool PledgeAid(CityAid a)
    {
        if(!AidAvailable(a.order) || Incoming(a.order)!=a.defense || ledger.aid.Any(x=>x.order==a.order) ||
           playerTeams.Base.encounter!=null || !CanSend(a)) return false;
        if(a.kind==AidKind.Funds)
        {
            a.price=AidCost(a.order);
            gold-=a.price;
        }
        else if(a.kind==AidKind.Arms)
        {
            a.price=a.equipment.equipment.SalePrice;
            if(!inventory.TryRemoveItemQuantity(a.equipment,1)) return false;
            a.equipment.quantity=1;
        }
        SpendPoint(a.order.goal);
        a.pledgedDay=Today;
        ledger.aid.Add(a);
        aidChoice=null;
        return true;
    }

    private void ReturnAid(CityAid a)
    {
        if(!ledger.aid.Remove(a)) return;
        if(a.kind==AidKind.Funds) { gold+=a.price; ledger.income+=a.price; }
        else if(a.kind==AidKind.Arms) inventory.Receive(a.equipment);
        if(a.pledgedDay==Today) RefundPoint(a.order.goal);
    }

    private CityAid DeployAid(DistrictOrder o,GameWarband side)
    {
        var a=ledger.aid.Find(x=>x.order==o);
        if(a==null) return null;
        if(a.hero!=null && (!a.hero.CanFight || !playerTeams.Base.Characters.Members.Contains(a.hero) ||
            !side.AddCharacter(a.hero))) return null;
        if(a.soldiers is GameUnit u && (!ReadyUnit(u) || !playerTeams.Base.Units.Members.Contains(u) ||
            !side.AddUnit(u,u.formationCount,u.formationCount))) return null;
        return a;
    }
    private static void SupportBonus(CityAid a,BattleSystem fight)
    {
        if(a==null || a.kind is not (AidKind.Funds or AidKind.Arms)) return;
        float scale=a.kind==AidKind.Funds?1.08f:1.15f;
        foreach(var actor in fight.Actors.Where(x=>x.team==(a.defense?BattleTeam.Right:BattleTeam.Left)))
        {
            actor.attackPower=Mathf.CeilToInt(actor.attackPower*scale);
            actor.magicPower=Mathf.CeilToInt(actor.magicPower*scale);
            actor.physicalDefense=Mathf.CeilToInt(actor.physicalDefense*scale);
            actor.magicDefense=Mathf.CeilToInt(actor.magicDefense*scale);
        }
    }

    private void SettleAid(CityAid a,bool victory,BattleSystem fight)
    {
        if(a==null || !ledger.aid.Remove(a)) return;
        var e=a.order.goal;
        var board=districtEvents.At(playerTeams.BaseCity);
        if(victory)
        {
            guilds.Record(GuildGoal.Journey);
            AdvanceLordMission(e, MissionType.DistrictAid);
        }
        int coins=victory?AidGold(a):0;
        int fame=LocationFaction(board.city).GainReputation(victory?AidFame(a.kind):1);
        if(coins>0) EarnGold(coins);
        if(victory && OwnLord(board.city)) fealty.Credit+=10*AidFame(a.kind);
        int xp=0;
        if(victory && fight!=null && (a.hero!=null || a.soldiers!=null))
        {
            var foes=a.defense ? BattleTeam.Left : BattleTeam.Right;
            guilds.CampaignVictory(fight,e,foes);
            campaign?.Win(e.rank);
            VisitIncident(e,true);
            ShortVictory(e.guards,e.guards?.camp,e);
            if(a.hero!=null)
            {
                xp=a.hero.trait.Experience(HeroGrowth.VictoryExperience(fight,out _,foes)/2);
                xp=HeroGrowth.Gain(a.hero,xp);
            }
        }
        if(victory && fight==null && e.Node!=null) e.Node.extraSpeed*=1.25f;
        board.Record(Today,AidName(a.kind)+" · "+e.name+(victory?" 胜利":" 失利")+
            $"   金币 +{coins}   声望 +{fame}"+(xp>0?$"   经验 +{xp}":"")+
            (victory && OwnLord(board.city)?$"   贡献点 +{10*AidFame(a.kind)}":""));
    }
}
