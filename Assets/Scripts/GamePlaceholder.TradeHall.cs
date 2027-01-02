using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private readonly List<TradeConvoy> convoys = new();
    private readonly Dictionary<MarketGood, (int price, int quantity)> remoteCart = new();
    private bool tradeHallOpen;
    private WorldLocation remoteCity;
    private Vector2 remoteCityScroll, remoteStockScroll, shipmentScroll;
    private string orderNotice;
    private int routeLength;
    private float TradeDay => previousBuildingDays + SiteTime;

    private static string TravelTime(float seconds)
    {
        if (seconds < 0) return "等待通路";
        return $"{Mathf.CeilToInt(seconds / CityEconomy.GameDayDurationSeconds)} 天";
    }

    private void TickConvoys(float delta)
    {
        var home = playerTeams.BaseCity;
        if (home == null) return;
        for (int i = convoys.Count - 1; i >= 0; i--)
        {
            var cart = convoys[i];
            if (!cart.Advance(delta, home.tile, FindPath)) continue;
            int delivered = cart.CargoCount;
            cart.Deliver(inventory);
            notice = $"{cart.originName}的车队已抵达{home.name}，{delivered} 组商品已收取。";
            if (tradeHallOpen) orderNotice = notice;
            convoys.RemoveAt(i);
        }
    }

    private void DrawConvoys(Rect map, bool overview = false)
    {
        foreach (var cart in convoys)
        {
            var pos = TileCenter(cart.tile);
            if (cart.route != null && cart.next < cart.route.Count)
                pos = Vector2.Lerp(pos, TileCenter(cart.route[cart.next]), cart.elapsed / TradeConvoy.SecondsPerTile);
            var p = MapPointToScreen(pos, map);
            float size = Mathf.Clamp(map.width / world.width * .66f, overview ? 10 : 19, 56);
            var rect = new Rect(p.x - size * .5f, p.y - size * .15f, size, size);
            // 帆布篷、木车厢、双轮与发车势力的旗帜。
            void Part(float x, float y, float w, float h, Color c, float rounding = 0) =>
                ShopFill(new Rect(rect.x + size*x, rect.y + size*y, size*w, size*h), c, size*rounding);
            var rim = new Color32(48, 30, 19, 255);
            Part(.09f,.07f,.79f,.57f,rim,.18f);
            Part(.14f,.11f,.69f,.5f,new Color32(249,220,167,255),.16f);
            Part(.02f,.48f,.94f,.25f,rim,.04f);
            Part(.06f,.51f,.85f,.12f,new Color32(190,112,47,255));
            for (int w = 0; w < 2; w++)
            {
                float x = .1f + w*.48f;
                Part(x,.59f,.30f,.30f,rim,.15f);
                Part(x+.08f,.67f,.14f,.14f,Brass,.07f);
            }
            DrawFactionBanner(new Rect(rect.xMax-size*.24f,rect.y-size*.23f,size*.32f,size*.49f),
                FactionRegistry.Find(cart.factionId));
            if (!overview && rect.Contains(Event.current.mousePosition))
                GUI.Label(new Rect(p.x-150,rect.yMax,300,24),
                    $"{cart.originName} → 基地  ·  {cart.CargoCount}组  {TravelTime(cart.Remaining)}", mapLabelStyle);
        }
    }

    private void SelectSupplier(WorldLocation city)
    {
        remoteCity = city;
        remoteCart.Clear();
        remoteStockScroll = Vector2.zero;
        orderNotice = null;
        routeLength = city == null ? -1 : FindPath(city.tile, playerTeams.BaseCity.tile)?.Count ?? -1;
        if (city != null) RefreshCityMarket(city);
    }

    private void OpenTradeHall()
    {
        if (DistrictMode) return;
        guildHall = false;
        tradeHallOpen = true;
        CraftAudio.Play(Cue.Market);
        remoteCityScroll = shipmentScroll = Vector2.zero;
        SelectSupplier(world.regionCities.Find(c => TradeConvoy.Eligible(c, playerTeams.BaseCity)));
    }

    // 两本账簿的内部坐标保留原有滚动区，居中时只计算移除页头后的实际纸面。
    private Vector2 BeginTownLedger(float scale,float header)
    {
        var paper=new Rect(((GameUi.Width+TownRailWidth)/scale-1140)/2,
            (GameUi.Height/scale-660+header)/2,1140,660-header);
        partySkin.Panel(paper);
        RoomPainting(paper, guildHall ? Room.Guild : Room.Market);
        paper.yMin-=header;
        GUI.BeginGroup(paper);
        return paper.position*scale;
    }

    private void DrawTradeHall()
    {
        if (guildHall) { DrawGuildHall(); return; }
        var prev = GUI.matrix;
        float scale = Mathf.Min((GameUi.Width - TownRailWidth) / 1160f, GameUi.Height / 680f);
        GUIUtility.ScaleAroundPivot(Vector2.one * scale, Vector2.zero);
        var origin=BeginTownLedger(scale,36);
        GUI.Label(new Rect(26,52,1100,26),$"友善及以上外城可远程采购，每城独立冷却 5 天{(fealty.Tier>0 ? $"，效忠势力 {5-fealty.Tier} 天" : "")}。车队在日结时运输，到达后自动入库。",smallStyle);
        var home = playerTeams.BaseCity;
        if (remoteCity != null && !TradeConvoy.Eligible(remoteCity, home))
        {
            SelectSupplier(null);
            orderNotice = "供应城市的关系已改变，请重新选择。";
        }
        int count = 0;
        foreach (var city in world.regionCities) if (TradeConvoy.Eligible(city, home)) count++;
        GUI.Label(new Rect(26,87,290,28), $"可采购城市  ·  {count}",labelStyle);
        remoteCityScroll = GUI.BeginScrollView(new Rect(24,122,300,363), remoteCityScroll,
            new Rect(0,0,278,Mathf.Max(360,count*67)));
        int y = 0;
        foreach (var city in world.regionCities)
        {
            if (!TradeConvoy.Eligible(city, home)) continue;
            var row = new Rect(0,y,272,61);
            if (city == remoteCity) GUI.DrawTexture(row,navigationActiveTexture);
            if (GUI.Button(row,GUIContent.none,GUIStyle.none)) SelectSupplier(city);
            var owner = LocationFaction(city);
            DrawFactionBanner(new Rect(9,y+11,24,35),owner);
            GUI.Label(new Rect(43,y+3,227,26),city.name,labelStyle);
            string cd = city.nextRemoteOrder > TradeDay
                ? $"冷却 {TravelTime((city.nextRemoteOrder-TradeDay)*CityEconomy.GameDayDurationSeconds)}" : "可采购";
            GUI.Label(new Rect(43,y+29,227,24),$"{owner.StandingLabel} · {owner.PlayerReputation}    {cd}",smallStyle);
            y += 67;
        }
        GUI.EndScrollView();
        if (remoteCity != null) DrawSupplier();
        else GUI.Label(new Rect(330,194,766,72),count == 0 ?
            "暂无友好外城。为其他城市完成委托，势力声望达到 50 后即可远程采购。" : "选择左侧城市查看实时库存。", labelStyle);
        GUI.Label(new Rect(26,493,1090,27),orderNotice ?? "",smallStyle);
        GUI.DrawTexture(new Rect(24,525,1092,1),navigationDividerTexture);
        GUI.Label(new Rect(26,530,1086,27),$"运输中  ·  {convoys.Count} 支车队",labelStyle);
        shipmentScroll = GUI.BeginScrollView(new Rect(26,562,1088,82),shipmentScroll,new Rect(0,0,1060,convoys.Count*28));
        for (int i=0; i<convoys.Count; i++)
        {
            var cart=convoys[i];
            GUI.Label(new Rect(2,28*i,1052,26),
                $"{cart.originName}  →  {home.name}     {cart.CargoCount} 组    ·    {TravelTime(cart.Remaining)}    ·    " +
                cart.Contents(),smallStyle);
        }
        GUI.EndScrollView();
        GUI.EndGroup();
        GUI.matrix=prev;
        // 账簿按窗口额外缩放。离开账簿分组后再绘制货架，避免内层滚动条被外层裁剪。
        if(remoteCity!=null) DrawSupplierGoods(new Rect(origin.x+340*scale,origin.y+122*scale,774*scale,306*scale));
    }

    private void DrawSupplierGoods(Rect view)
    {
        var goods=remoteCity.marketGoods;
        StockLedger.Shelf(view);
        var layout=new InventorySystem.SlotGrid(new Rect(0,0,view.width-20,view.height));
        int rows=Mathf.Max(1,Mathf.CeilToInt(goods.Count/(float)layout.columns));
        var content=new Rect(0,0,view.width-20,8+rows*InventorySystem.SlotGrid.RowPitch);
        var grid=new InventorySystem.SlotGrid(content);
        remoteStockScroll=GUI.BeginScrollView(view,remoteStockScroll,content);
        for(int i=0;i<goods.Count;i++)
        {
            var cell=grid.Cell(i/grid.columns,i%grid.columns);
            if(cell.yMax<remoteStockScroll.y || cell.y>remoteStockScroll.y+view.height) continue;
            var good=goods[i];
            var art=InventorySystem.SlotGrid.Art(cell);
            bool chosen=remoteCart.ContainsKey(good);
            bool hover=cell.Contains(Event.current.mousePosition);
            int quote=RemotePrice(good);
            StockLedger.Slot(art,chosen,hover);
            DrawMarketStockCell(cell,good,chosen,quote,good.quantity);
            if(hover)
            {
                string grade=good.isEquipment ? EquipmentQualityRules.Label((EquipmentQuality)good.quality) :
                    ItemQualityRules.Label((ItemQuality)good.quality);
                string attributes=good.soldGem?.rawGemAttributes is RawGemAttributes raw
                    ? $"\n强化点 {good.soldGem.StonePoints}   质量 {raw.quality}   光泽 {raw.luster}   花纹 {raw.pattern}"
                    : good.soldGem?.gemAttributes is GemAttributes gem
                        ? $"\n质量 {gem.quality}   光泽 {gem.luster}   花纹 {gem.pattern}" : "";
                craftTip=$"{good.soldEquipment?.DecoratedName??good.displayName}    {good.rank}阶 {grade}{attributes}\n"+
                    $"整组 {good.quantity} 件   {quote:N0} 金币  "+(quote<good.price ? Fealty.Discounts[fealty.Tier] : "");
            }
            if(GUI.Button(cell,GUIContent.none,GUIStyle.none))
            {
                if(chosen) remoteCart.Remove(good);
                else remoteCart.Add(good,(quote,good.quantity));
                orderNotice=null;
            }
        }
        GUI.EndScrollView();
    }

    private int RemotePrice(MarketGood good) => CitySupply.PurchasePrice(remoteCity,good,fealty.realm,fealty.Tier);

    private void DrawSupplier()
    {
        var goods = remoteCity.marketGoods;
        bool outdated = false;
        foreach (var entry in remoteCart)
            if (!goods.Contains(entry.Key) || entry.Value != (RemotePrice(entry.Key),entry.Key.quantity))
            {
                outdated = true;
                break;
            }
        if (outdated)
        {
            remoteCart.Clear();
            orderNotice = "库存发生变化，请重新选择。";
        }
        string route = routeLength < 0 ? "无陆路" : $"{routeLength} 格  ·  预计 {TravelTime(routeLength*TradeConvoy.SecondsPerTile)}";
        GUI.Label(new Rect(346,87,770,26),$"{remoteCity.name}  ·  {LocationFaction(remoteCity).displayName}    {route}",labelStyle);
        long price=0;
        foreach (var item in remoteCart.Values) price+=item.price;
        GUI.Label(new Rect(346,447,408,30),$"已选 {remoteCart.Count} 组    共 {price:N0} 金币",labelStyle);
        if (WorkshopChoice(new Rect(775,442,120,40),"清空选择")) remoteCart.Clear();
        bool enabled=GUI.enabled;
        bool cooling = remoteCity.nextRemoteOrder > TradeDay;
        GUI.enabled = enabled && !cooling && routeLength>0 && remoteCart.Count>0 && price<=gold;
        if (WorkshopChoice(new Rect(910,442,194,40),cooling ? "采购冷却中" : price > gold ? "金币不足" : "确认采购",true)
            && !DistrictMode && TradeConvoy.Dispatch(remoteCity,playerTeams.BaseCity,TradeDay,remoteCart,ref gold,FindPath,convoys,out orderNotice,fealty.realm,fealty.Tier))
        {
            remoteCart.Clear();
            SavePlayerTeams();
        }
        GUI.enabled=enabled;
    }
}
