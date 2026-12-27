using System;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private int WonderTier => Mathf.Clamp(Mathf.RoundToInt(MerchantProgress()),1,7);

    internal static int WonderDelay(string id) => id switch
    {
        "Gate" => 0, "Furnace" => 30, "Observatory" or "Exchange" => 35,
        "Auction" or "Mirror" => 40, "Arena" or "Anvil" => 45, _ => 60
    };

    private void CoolWonder(string id)
    {
        if (id != "Gate") activities.cooldown[id] = BuildingDay + WonderDelay(id);
    }

    private string WonderPrize(string id, InventorySystem bag, int tier)
    {
        if (id == "Gate") return string.Empty;
        var rng = activities.rng;
        int rolls = id == "Abyss" ? 3 : id is "Arena" or "Exchange" ? 2 : 1;
        var labels = new System.Collections.Generic.List<string>();
        var icons = new System.Collections.Generic.List<(string,int)>();
        for (int i=0;i<rolls;i++)
        {
            var size = id == "Abyss" || id == "Arena" && i==0 ? ChestSize.Huge : ChestSize.Large;
            var chest = TreasureChest.Create(rng.Next(3),size,tier,rng);
            string label = TreasureChest.Award(bag,chest,craftBlessing,rng);
            labels.Add(label);
            icons.Add((chest.item.definitionId,label.Contains("×2") ? 2 : 1));
        }
        void Give(GameItem item,int count=1)
        {
            bag.Receive(item.ToInventoryItem(count));
            labels.Add(item.displayName+" ×"+count);
            icons.Add((item.definitionId,count));
        }
        switch (id)
        {
            case "Furnace":
                var metal = GatheringLocationSystem.PickMaterial(GatheringResourceType.Mineral,ItemRegistry.MaterialTier(tier),rng).CreateInstance();
                metal.SetQuality(ItemQuality.Perfect);
                Give(metal,30+5*tier);
                break;
            case "Mirror":
            case "Observatory":
                for (int i=0;i<2;i++)
                {
                    var raw=ItemRegistry.CreateInstance("raw_gem_"+(7*((tier-1)/3)+rng.Next(1,8)));
                    raw.rawGemAttributes=new RawGemAttributes {quality=rng.Next(140,301),luster=rng.Next(140,301),pattern=rng.Next(140,301)};
                    Give(raw);
                }
                break;
            case "Arena":
            case "Abyss":
                Give(ItemRegistry.CreateInstance(CraftRelic.Id(Math.Min(CraftRelic.MaxTier,tier),rng.Next(3))));
                break;
            case "Exchange":
                int coins=EconomyRules.RewardValue(tier)*4;
                EarnGold(coins);
                icons.Add((CoinId,coins));
                labels.Add(coins+" 金币");
                break;
            default:
                Give(ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId),5*tier);
                break;
        }
        AlertPlayer("奇观奖励",icons);
        return "获得 "+string.Join("、",labels)+(bag.Pending.Count>0 ? "（溢出待领取）" : "");
    }

    private void CheckAbyssEnd(AdventureSite site)
    {
        if (site.kind==SiteKind.Abyss && !site.CanProgress && activities.ReadyIn("Abyss",BuildingDay)==0)
            CoolWonder("Abyss");
    }

    // 预览只标识奖励类别，具体宝箱主题、原石种类在领取时抽取。
    private void DrawWonderPreview(float x, float y, string id, int tier)
    {
        if (Event.current.type != EventType.Repaint) return;
        DrawResource(new Rect(x,y,34,34),TreasureChest.ThemeId(tier,0,ChestSize.Large));
        Rect extra = new(x+38,y,34,34);
        if (id is "Mirror" or "Observatory") partySkin.ItemEmblem(extra,ItemType.RawGem);
        else if (id == "Furnace") partySkin.ItemEmblem(extra,ItemType.Mineral);
        else DrawResource(extra,id == "Exchange" ? CoinId : EquipmentBlueprintItemRules.ScrollId);
    }

    private void DrawWorldWonder(AdventureSite site)
    {
        string id=site.kind.ToString();
        bool gate = site.kind == SiteKind.Gate;
        int wait = gate ? 0 : activities.ReadyIn(id,BuildingDay);
        if (!gate && activities.rng==null) return;
        if (site.kind==SiteKind.Abyss && wait==0)
        {
            if (site.stages.Count==0 || !site.CanProgress) site.OpenAbyss(activities.rng.Next());
            DrawDungeon(site);
            return;
        }
        GUI.DrawTexture(new Rect(314,128,162,162),LocationIcon(visitedSite),ScaleMode.ScaleToFit);
        var other=gate ? adventureSites.Find(loc=>loc!=visitedSite && loc.site.kind==SiteKind.Gate) : null;
        string title=gate ? (other==null ? "另一扇门尚未发现" : $"另一扇门位于 ({other.tile.x}, {other.tile.y})，可随时往返")
            : site.kind==SiteKind.Observatory ? activities.Forecast : "裂口正在闭合，守军将在下一轮重生。";
        GUI.Label(new Rect(28,297,734,36),title,partySkin.center);
        if (site.kind==SiteKind.Observatory) DrawWonderPreview(148,333,id,WonderTier);
        GUI.Label(new Rect(28,335,734,30),gate ? "队伍与随身物资一同传送 · 无冷却 · 无奖励" :
            site.kind==SiteKind.Observatory ? "观测奖励 · 大型宝箱和两颗星辉原石" : "仅限英雄参战",partySkin.center);
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && wait==0 && (!gate || other!=null) && activeTeam.encounter==null;
        if (GUI.Button(new Rect(215,379,360,48),wait>0 ? $"冷却剩余 {wait} 天" :
            gate ? "穿过永恒之门" : $"观测星象  ·  冷却 {WonderDelay(id)} 天",buttonStyle))
        {
            guilds?.Visit(visitedSite);
            if (gate)
            {
                TravelThroughGate(other);
                ClearMapSelection();
                CloseSite();
                CenterOnPlayer(GetMapViewport());
            }
            else
            {
                CoolWonder(id);
                siteNotice=WonderPrize(id,TeamBag,WonderTier);
            }
        }
        GUI.enabled=enabled;
    }

    private void TravelThroughGate(WorldLocation destination)
    {
        activeTeam.StopGathering();
        activeTeam.CancelMovement();
        activeTeam.currentTile=destination.tile;
        activeTeam.displayPos=TileCenter(destination.tile);
        notice=$"已穿过永恒之门，抵达 ({destination.tile.x}, {destination.tile.y})。";
    }

    private void DrawCityWonder(CityBuilding b,float w,float h)
    {
        var a=activities;
        if (a.rng==null) return;
        string id=b.kind.ToString();
        int wait=a.ReadyIn(id,BuildingDay);
        var enabled=GUI.enabled;
        bool ready=wait==0 && activeTeam.encounter==null;
        string remaining=$"冷却剩余 {wait} 天";
        if (b.kind==CityBuildingKind.Auction && ready) DrawAuction(w);
        else if (b.kind==CityBuildingKind.Arena && ready) DrawArena(w,h);
        else if (b.kind is CityBuildingKind.Auction or CityBuildingKind.Arena)
            GUI.Label(new Rect(26,184,w-52,36),wait>0?remaining:"队伍交战中",labelStyle);
        else
        {
            string prize=b.kind switch {
                CityBuildingKind.Exchange=>"万国博览会 · 两只大型宝箱、金币",
                CityBuildingKind.Anvil=>"锻造庆典 · 大型宝箱、升星卷轴",
                CityBuildingKind.Mirror=>"星光鉴赏 · 大型宝箱、两颗原石",
                _=>"熔山出炉 · 大型宝箱、完美矿物"
            };
            DrawWonderPreview(26,h-102,id,WonderTier);
            GUI.enabled=enabled && ready;
            if (GUI.Button(new Rect(106,h-106,w-132,42),prize+"    "+(wait>0?remaining:$"领取 · 冷却 {WonderDelay(id)} 天"),buttonStyle))
            {
                CoolWonder(id);
                serviceNotice=WonderPrize(id,TeamBag,WonderTier);
            }
        }
        GUI.enabled=enabled;
        GUI.Label(new Rect(26,h-60,w-52,58),serviceNotice ?? "",new GUIStyle(smallStyle){wordWrap=true});
    }

    private void DrawAuction(float w)
    {
        var a=activities;
        if (a.lot==null)
        {
            var list=EquipmentRegistry.Definitions.Where(e=>e.rank==WonderTier).ToList();
            a.lot=list[a.rng.Next(list.Count)].CreateInstance();
            a.lot.SetQuality(a.rng.Next(10)==0 ? EquipmentQuality.Legendary : EquipmentQuality.Epic);
            a.price=Math.Max(1,a.lot.SalePrice*3/4);
            a.rivalLimit=a.price*a.rng.Next(95,181)/100;
            a.raises=0;
        }
        int bid=a.price;
        DrawGoodsIcon(new Rect(26,153,64,64),a.lot.ToInventoryItem());
        GUI.Label(new Rect(100,163,w-126,32),$"本期拍品    {a.lot.rank} 阶 {a.lot.DecoratedName}  ·  {a.lot.QualityLabel}  ·  强化点 {a.lot.processingPoints}",labelStyle);
        DrawWonderPreview(100,199,"Auction",a.lot.rank);
        GUI.Label(new Rect(181,202,w-207,28),"每次加价约 10%，仅成交扣款。成交附赠大型宝箱和卷轴。冷却 40 天。",smallStyle);
        GUI.Label(new Rect(26,245,w-52,32),$"持有 {gold:N0} 金币    ·    {(a.raises==0?"即将开拍":"对手已跟价")}    ·    第 {a.raises+1} 轮",labelStyle);
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && gold>=bid;
        bool offer=GUI.Button(new Rect(26,302,w*.55f,44),$"出价 {bid:N0} 金币",buttonStyle);
        GUI.enabled=enabled;
        if (offer)
        {
            if (bid >= a.rivalLimit)
            {
                gold-=bid;
                TeamBag.Receive(a.lot.ToInventoryItem());
                serviceNotice="竞得"+a.lot.DecoratedName+"。"+WonderPrize("Auction",TeamBag,a.lot.rank);
                a.lot=null;
                CoolWonder("Auction");
            }
            else
            {
                a.raises++;
                a.price=bid+Math.Max(1,bid/10);
            }
        }
        else if (GUI.Button(new Rect(w*.6f,302,w*.4f-26,44),"放弃本期拍品",buttonStyle))
        {
            a.lot=null;
            CoolWonder("Auction");
            serviceNotice="本期拍卖结束，未扣款。";
        }
    }
}
