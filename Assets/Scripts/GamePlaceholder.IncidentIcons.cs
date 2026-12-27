using System.Collections.Generic;
using UnityEngine;
using D = DistrictKind;

public sealed partial class GamePlaceholder
{
    private static Seal IncidentSign(DistrictIncident e)
    {
        if (e.Visit?.site is AdventureSite site) return VisitorSign(site);
        if (e.Pending == LocationEventKind.Cache) return Seal.Loot;
        if (e.Pending == LocationEventKind.Seam) return Seal.Mine;
        return e.kind switch
        {
            D.Camp => Seal.Camp, D.Beast => Seal.Beast, D.Patrol => Seal.Patrol,
            D.Dungeon => Seal.Floors, D.War => Seal.Attack,
            _ => e.Attack ? Seal.Defend : e.guarded ? Seal.Power : Seal.Harvest
        };
    }

    private static Seal VisitorSign(AdventureSite site) => site.kind switch
    {
        SiteKind.Jeweler => Seal.Trial, SiteKind.BlackMarket => Seal.Chest,
        SiteKind.Exchange => Seal.Alliance, SiteKind.Blueprint => Seal.Contract,
        SiteKind.Refinery => Seal.Equipment, SiteKind.Caravan => Seal.Reserve,
        SiteKind.Goblin => Seal.Gold, SiteKind.Wanderer => Seal.Route,
        SiteKind.DwarfExpedition => Seal.Army, SiteKind.ElfRetreat => Seal.Hunt,
        SiteKind.HumanExiles => Seal.Militia, SiteKind.Monastery => Seal.Health,
        _ => site.IsRecruitment ? Seal.Recruit : Seal.Market
    };

    private void IncidentNote(Rect row, Seal sign, string text)
    {
        float size = Mathf.Min(30, row.height);
        HallGlyph(new Rect(row.x, row.center.y - size / 2, size, size), sign);
        GUI.Label(new Rect(row.x + size + 8, row.y, row.width - size - 8, row.height), text, partySkin.body);
    }

    private void IncidentParty(Rect row, string heading, IReadOnlyList<GameCharacter> heroes,
        IReadOnlyList<GameUnit> units)
    {
        int count = heroes.Count + units.Count;
        GUI.Label(new Rect(row.x, row.y, 78, row.height), heading, partySkin.section);
        if (count == 0) return;
        float size = Mathf.Min(52, row.height - 3);
        float step = Mathf.Min(size + 8, (row.width - 88 - size) / Mathf.Max(1, count - 1));
        for (int i = 0; i < count; i++)
        {
            GameCharacter hero = i < heroes.Count ? heroes[i] : null;
            GameUnit unit = hero == null ? units[i - heroes.Count] : null;
            var face = new Rect(row.x + 84 + i * step, row.center.y - size / 2, size, size);
            GUI.DrawTexture(face, hero != null ? HeroPortrait(hero) : GetUnitPortrait(unit), ScaleMode.ScaleToFit);
            HallValue(face, hero != null ? "Lv." + hero.level : "×" + unit.formationCount);
            if (face.Contains(Event.current.mousePosition))
                craftTip = hero != null ? $"{hero.displayName}  ·  {hero.profession}  ·  战力 {hero.CombatPower:N0}" :
                    $"{unit.displayName}  ×{unit.formationCount}  ·  战力 {unit.EstimateFormationPower(unit.formationCount):N0}";
        }
    }

    private void IncidentTitle(Rect area, DistrictIncident e, CityAgenda board, bool dungeon)
    {
        var marker = new Rect(area.x + 3, area.y + 1, 70, 70);
        var picture = EventPicture(e);
        if (dungeon) HallGlyph(marker,Seal.Floors);
        else if (picture) GUI.DrawTexture(marker,picture,ScaleMode.ScaleToFit);
        else HallGlyph(marker,IncidentSign(e));
        TaskMark(new Rect(marker.x - 5, marker.y, 28, 28), e);
        float x = area.x + 89;
        int bounty=DistrictCalendar.Bounty(e);
        GUI.Label(new Rect(x,area.y,area.xMax-x-(bounty>0?132:0),31),e.name,partySkin.heading);
        if(bounty>0) CityStat(new Rect(area.xMax-125,area.y,125,31),Seal.Gold,"+"+bounty,"清剿赏金");
        CityStat(new Rect(x, area.y + 36, 96, 32), Seal.Rank, e.rank + " 阶", "事件等级");
        CityStat(new Rect(x + 99, area.y + 36, 130, 32), Seal.Daily,
            e.Retained ? "持续中" : Mathf.Max(0, e.until - Today) + " 回合", "剩余时间");
        if (e.Combat)
            CityStat(new Rect(x + 234, area.y + 36, area.width - 323, 32), Seal.Power, DistrictPower(e).ToString("N0"), "敌方战力");
        else
            CityStat(new Rect(x + 234, area.y + 36, area.width - 323, 32), Seal.City,
                e.owner == Claim.City ? "本城占领" : e.owner == Claim.Player ? "我方占领" : "未占领", "归属");
        if (marker.Contains(Event.current.mousePosition)) craftTip = e.Action + "  ·  " + MarkerText(board, e);
    }

    private void DepositFacts(Rect row, DistrictIncident e)
    {
        var n = e.Node;
        int baseYield=DistrictCalendar.MiningYieldPercent(n.richness)*n.QuantityMultiplier;
        CityStat(new Rect(row.x,row.y,204,34),Seal.Harvest,n.Definition.ResourceLabel+" · "+n.RichnessLabel,"采集类型与丰度");
        CityStat(new Rect(row.x+208,row.y,154,34),Seal.Reserve,$"{n.remainingReserve}/{n.maxReserve}","剩余储量");
        CityStat(new Rect(row.x+365,row.y,174,34),Seal.Speed,$"{MiningTurns(e)} 回合  {n.miningProgress:P0}","开采时间与进度");
        if(e.owner!=Claim.City)
            CityStat(new Rect(row.x+542,row.y,row.width-542,34),Seal.Loot,$"×{baseYield/100f:0.##}",$"每消耗 100 储量平均产出 {baseYield} 份，未计专长和丰收季");
        string status = e.Attack ? "开采遇袭，清剿成功前暂停。" : e.guarded ? "击败守卫后取得开采权。" :
            e.owner == Claim.City ? "本城开采，产物供应交易区和国库。" :
            e.owner == Claim.Player ? "已占领，可继续开采。" : "可派遣工匠开采。";
        GUI.Label(new Rect(row.x+4,row.y+38,row.width-8,29),status,partySkin.body);
    }

    private void OrderFacts(Rect area, DistrictOrder order, bool own)
    {
        PartySkin.Fill(new Rect(area.x,area.y,area.width,1),PartySkin.Rule);
        CityStat(new Rect(area.x,area.y+6,250,34),own?Seal.Route:Seal.Team,
            (own?"我方":"驻军")+" · "+order.goal.Action,"行动计划");
        if(order.Power>0)
            CityStat(new Rect(area.x+260,area.y+6,174,34),Seal.Army,order.Power.ToString("N0"),"派出战力");
        int left=order.Left(Today);
        CityStat(new Rect(area.xMax-188,area.y+6,188,34),Seal.Time,
            left==0?"准备就绪":$"准备中 · {left} 回合",order.Timing(Today));
        PreparationBar(new Rect(area.x,area.y+44,area.width,5),order);
        var row=new Rect(area.x,area.y+53,area.width,54);
        if(order.heroes.Count+order.units.Count>0)
            IncidentParty(row,"成员",order.heroes,order.units);
        else GUI.Label(row,"工匠已安排开采。",partySkin.body);
        GUI.Label(new Rect(area.x,area.y+108,area.width,25),own ?
            $"第 {order.started} 回合出发，预计第 {order.executeDay} 回合可执行。" :
            $"驻军将在第 {order.executeDay} 回合结束时行动。",partySkin.hint);
    }

    private void CostAndTime(Rect row, DistrictIncident e, int delay)
    {
        PointOrb(row.x + 4, row.center.y - 10, e.Combat ? MartialRed : CraftBlue);
        GUI.Label(new Rect(row.x + 32, row.y, 172, row.height), e.Combat ? $"军事点 × {RedPrice(e)}" : "工匠点 × 1", partySkin.section);
        CityStat(new Rect(row.x + 202, row.y, row.width - 202, row.height), Seal.Route,
            delay > 0 ? $"准备 {delay} 回合   ·   第 {Today + delay} 回合可执行" : "本回合可执行", "准备时间");
    }
}
