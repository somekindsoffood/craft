using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

internal enum SeasonEvent { None, Harvest, Veins, Mana, Beasts, Trade, War, Winter, Stars, Invasion, Festival }

internal sealed class WorldActivities
{
    internal SalesPolicy sales = new();
    internal static readonly (string name, int days, string effect)[] Events =
    {
        ("平静期",0,""),
        ("丰收季",15,"采集额外产量 +30%"),
        ("矿脉涌现",10,"新矿区偏向富矿与宝藏矿"),
        ("魔力潮汐",12,"魔石和灵魂资源点更常出现"),
        ("兽潮",15,"各地出现兽群和额外营地"),
        ("商贸盛会",10,"商人增多，访客提供更多货物"),
        ("大陆战争",30,"城市势力主动宣战倾向提高"),
        ("寒冬",20,"木材、皮革、毛皮采集速度降低 25%"),
        ("星陨之夜",7,"宝石商人增加，采集偶遇陨星宝石"),
        ("深渊入侵",20,"野外出现高阶深渊卫队"),
        ("工匠盛典",10,"红炉工匠协会发布额外限时制造委托")
    };
    internal Random rng;
    internal int day = -1, ends, nextDay;
    internal SeasonEvent current, next;
    internal List<SeasonEvent> bag = new();
    internal HashSet<WorldLocation> extraSites = new();
    internal List<MapWarband> raiders = new();
    internal Dictionary<string,int> cooldown = new();
    internal Dictionary<BattleEncounter,string> challenges = new();
    internal EquipmentItem lot;
    internal int price, rivalLimit, raises;
    internal int ReadyIn(string id, int today) => cooldown.TryGetValue(id,out int d) ? Math.Max(0,d-today) : 0;
    internal string Forecast => $"第 {nextDay+1} 天 · {Events[(int)next].name} · 持续 {Events[(int)next].days} 天";
    internal void Schedule(int today,bool districts=false)
    {
        if (bag.Count == 0)
            for (int i=1; i<Events.Length; i++)
            {
                var kind=(SeasonEvent)i;
                bag.Add(kind);
            }
        int index;
        if (districts && today==0 && day<0 && bag.Count==Events.Length-1)
        {
            // 第一场全局活动优先提供物资和交易机会。依然从本轮十项中移除，后续不重复。
            int roll=rng.Next(100);
            var opening=roll<30 ? SeasonEvent.Harvest : roll<55 ? SeasonEvent.Trade :
                roll<70 ? SeasonEvent.Veins : roll<85 ? SeasonEvent.Festival :
                roll<95 ? SeasonEvent.Mana : SeasonEvent.Stars;
            index=bag.IndexOf(opening);
        }
        else index=rng.Next(bag.Count);
        if (bag[index] == current && bag.Count > 1) index = (index+1)%bag.Count;
        next = bag[index];
        bag.RemoveAt(index);
        nextDay = Math.Max(ends+1, districts ? Math.Max(today,ends)+rng.Next(3,7) : today + rng.Next(20,36));
    }

    internal bool Advance(int today,int seed,bool districts=false)
    {
        if (rng == null)
        {
            rng = new Random(seed ^ 0x415D2);
            Schedule(today,districts);
        }
        if (day == today) return false;
        day = today;
        if (today >= ends) current = SeasonEvent.None;
        if (today < nextDay) return false;
        current = next;
        ends = today + Events[(int)current].days;
        Schedule(today,districts);
        return true;
    }
}

public sealed partial class GamePlaceholder
{
    private WorldActivities activities = new();
    private float autoSaveSeconds, stockSeconds;
    private bool During(SeasonEvent e) => activities.current == e;

    private bool NeededGear(EquipmentItem e)
    {
        if (visitors.accepted.Any(v=>v.lines.Any(x=>x.Left>0 && x.Matches(e,EquipmentQuality.Holy,true)))) return true;
        foreach (var contract in fealty.Contracts)
            foreach (var supply in contract.orders)
                if (supply.Left > 0 && supply.Matches(e)) return true;
        foreach (var job in fealty.temporary.active)
            foreach (var supply in job.delivery.orders)
                if (supply.Left > 0 && supply.Matches(e)) return true;
        if (missionManager != null)
            foreach (var m in missionManager.Accepted)
                if (m.state == MissionState.Accepted && (MissionManager.MatchesDelivery(m,e) || m.commission?.needs.Any(n=>n.Left>0 && n.Matches(e))==true)) return true;
        if (guilds != null)
            foreach (var g in guilds.offices)
                foreach (var t in g.board)
                    if (t.accepted && t.FitsGear(e)) return true;
        return false;
    }

    private void BindEquipmentTools(InventorySystem bag)
    {
        var tools = new GearBrowser { rosters=playerTeams, needed=NeededGear };
        bag.GearTools=()=>tools;
    }

    private void TickPlayerServices(float dt)
    {
        stockSeconds += dt;
        if (stockSeconds >= 1)
        {
            stockSeconds = 0;
            if (inventory.Pending.Count > 0) inventory.CollectPending();

        }
        if (!readyToSave) return;
        if (SaveInterval(ref autoSaveSeconds, dt)) SavePlayerTeams();
    }

    internal static bool SaveInterval(ref float elapsed, float seconds)
    {
        elapsed += seconds;
        if (elapsed < 300f) return false;
        elapsed %= 300f;
        return true;
    }

    private void EventMerchant(SiteKind kind)
    {
        int n=adventureSites.Count;
        SpawnSite(kind,Mathf.FloorToInt(SiteTime));
        if (adventureSites.Count>n) activities.extraSites.Add(adventureSites[n]);
    }

    private string CalendarEffect(SeasonEvent kind) => (DistrictMode,kind) switch
    {
        (true,SeasonEvent.Trade)=>"黑市或图纸商人来访，访客提供更多货物",
        (true,SeasonEvent.Stars)=>"开采有机会发现原石或宝石",
        (true,SeasonEvent.Invasion)=>"每 5 回合领地出现裂隙卫队",
        (true,SeasonEvent.Beasts)=>"领地兽群增多，营地刷新加快",
        _=>WorldActivities.Events[(int)kind].effect
    };

    private void TickCalendar()
    {
        var a=activities;
        int day=BuildingDay;
        if (day == a.day) return;
        var prior=a.current;
        bool begins=a.Advance(day,settings.seed,DistrictMode);
        if (prior != a.current && prior != SeasonEvent.None)
        {
            notice=WorldActivities.Events[(int)prior].name+"结束。";
            if (prior == SeasonEvent.Festival)
                guilds.offices.Find(g=>g.kind==Guild.Forge)?.board.RemoveAll(t=>!t.accepted && t.title=="盛典献艺");
        }
        for (int i=a.raiders.Count-1; i>=0; i--)
        {
            var band=a.raiders[i];
            if (battleEncounters.Exists(b=>b.SourceWarband==band)) continue;
            if (!mapWarbands.Contains(band)) a.raiders.RemoveAt(i);
            else if (!During(SeasonEvent.Beasts) && !During(SeasonEvent.Invasion))
            {
                RemoveForce(band);
                a.raiders.RemoveAt(i);
            }
        }
        if (begins)
        {
            var e=WorldActivities.Events[(int)a.current];
            notice=$"{e.name}开始，持续 {e.days} 天。{CalendarEffect(a.current)}。";
        }
        int elapsed=day-a.ends+WorldActivities.Events[(int)a.current].days;
        if (!DistrictMode && During(SeasonEvent.Trade) && elapsed%4==0)
        {
            EventMerchant(SiteKind.Wanderer);
            EventMerchant(elapsed==0 ? SiteKind.BlackMarket : SiteKind.Blueprint);
        }
        if (!DistrictMode && During(SeasonEvent.Stars) && elapsed%3==0) EventMerchant(SiteKind.Jeweler);
        if (During(SeasonEvent.Festival) && (begins || day%GuildLeague.Period==0))
        {
            var g=guilds.offices.Find(x=>x.kind==Guild.Forge);
            if (g!=null && !g.board.Any(t=>t.title=="盛典献艺" && !t.accepted))
            {
                var t=guilds.Create(Guild.Forge,1,Math.Max(1,g.boardTier));
                t.grade=Math.Min(4,1+t.tier/2);
                t.fame=GuildOffice.Rewards[t.grade]/6;
                t.title="盛典献艺";
                g.board.Insert(0,t);
            }
        }
        if (!DistrictMode && (During(SeasonEvent.Beasts) || During(SeasonEvent.Invasion)))
        {
            bool elite=During(SeasonEvent.Invasion);
            if (elapsed%(elite ? 5 : 3)!=0) return;
            int n=elite ? 1 : 2;
            for (int i=0;i<n;i++)
            {
                var order=new GuildOrder{tier=Mathf.Clamp(Mathf.RoundToInt(EnemyStrength())+(elite?1:0),1,7),
                    grade=elite?4:1};
                order.spec.targetKind=elite ? GuildTarget.Dragon : GuildTarget.Beast;
                if (!SpawnGuildTarget(new GuildOffice(),order)) break;
                order.spec.enemy.displayName=elite ? "深渊入侵 · 裂隙卫队" : "兽潮 · 迁徙兽群";
                a.raiders.Add(order.spec.enemy);
            }
        }
    }

    private void DrawCalendar(Rect viewport)
    {
        var a=activities;
        if (a.current == SeasonEvent.None || activeBottomTab>=0 || MapOverlayOpen) return;
        var e=WorldActivities.Events[(int)a.current];
        float w=Mathf.Min(viewport.width-26,482);
        var line=new Rect(viewport.width*.5f-w*.5f,46,w,28);
        partySkin.Banner(line);
        GUI.Label(line,$"{e.name}  ·  剩余 {a.ends-a.day} 天    {CalendarEffect(a.current)}",mapLabelStyle);
    }

    private float GatherInterval(GatheringLocationDefinition site, GameCharacter worker)
    {
        float seconds = GatheringLocationSystem.CycleSeconds(site, worker);
        if (During(SeasonEvent.Winter) && site.resourceType is
            GatheringResourceType.Wood or GatheringResourceType.Fur or GatheringResourceType.Leather) seconds /= .75f;
        return seconds;
    }

    private void StarFind(PlayerTeam team, GatheringResult result)
    {
        if (!During(SeasonEvent.Stars) || !result.success || activities.rng.Next(100)>=20) return;
        var rng=activities.rng;
        int tier=Mathf.RoundToInt(MerchantProgress());
        GameItem item;
        if (rng.Next(4)==0)
        {
            var options=GemRegistry.Definitions.Where(d=>d.rank==Mathf.Clamp((tier+1)/2,1,4)).ToList();
            var gem=options[rng.Next(options.Count)];
            item=GemRegistry.CreateInstance(gem.id,new GemAttributes {quality=rng.Next(100,241),
                luster=rng.Next(100,241),pattern=rng.Next(100,241),sourceStoneCount=gem.RequiredSocketLevel});
        }
        else item=ItemRegistry.CreateInstance("raw_gem_"+(7*((tier-1)/3)+rng.Next(1,8)));
        team.Bag.Receive(item.ToInventoryItem());
        result.message+="  星陨之夜发现 "+item.displayName+"。";
    }
}
