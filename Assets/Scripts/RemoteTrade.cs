using System;
using System.Collections.Generic;
using UnityEngine;

public enum Standing { Stranger, Friendly, Trusted, Respected }

// 车队只持有已付款的货物。路径以当前地块为起点，不依赖出发城市或原领主继续存在。
[Serializable]
public sealed class TradeConvoy
{
    public const float SecondsPerTile = 5f;
    public const float CooldownDays = 5f;
    public static float OrderDelay(WorldLocation city,string realm,int tier) =>
        !string.IsNullOrEmpty(realm) && city?.ownerFactionId==realm ? CooldownDays-tier : CooldownDays;
    public string originName, factionId;
    public Vector2Int origin, tile, destination;
    public List<InventoryItem> cargo = new();
    // 仅用于旧存档中已付款且尚未送达的图纸。
    [System.Runtime.Serialization.OptionalField] public List<MarketGood> blueprints;
    public int CargoCount => cargo.Count + (blueprints?.Count ?? 0);

    public string Contents()
    {
        var names = cargo.ConvertAll(x => $"{x.displayName}×{x.quantity}");
        if (blueprints != null)
            foreach (var p in blueprints) names.Add($"{p.displayName}×{p.quantity}");
        return string.Join("、", names);
    }

    public void Deliver(InventorySystem warehouse)
    {
        foreach (var item in cargo)
        {
            if (BlueprintOffer.Find(item.item?.definitionId) is BlueprintOffer plan)
                warehouse.Blueprints.Grant(plan.id, item.quantity);
            else warehouse.Receive(item);
        }
        if (blueprints != null)
            foreach (var p in blueprints)
                if (BlueprintOffer.Find(p.definitionId) is BlueprintOffer plan)
                    warehouse.Blueprints.Grant(plan.id, p.quantity);
        cargo.Clear();
        blueprints?.Clear();
    }
    public List<Vector2Int> route;
    public int next;
    public float elapsed;
    public float Remaining => route == null ? -1 : Mathf.Max(0, (route.Count - next) * SecondsPerTile - elapsed);

    public bool Advance(float seconds, Vector2Int goal, Func<Vector2Int, Vector2Int, List<Vector2Int>> find)
    {
        if (destination != goal)
        {
            destination = goal;
            route = find(tile, goal);
            next = 0;
            elapsed = 0;
        }
        if (route == null) return false;
        elapsed += seconds;
        while (next < route.Count && elapsed >= SecondsPerTile)
        {
            elapsed -= SecondsPerTile;
            tile = route[next++];
        }
        return tile == goal;
    }

    public static bool Eligible(WorldLocation city, WorldLocation home)
    {
        if (home == null || city?.IsSettlement != true || city.tile == home.tile) return false;
        var owner = FactionRegistry.Find(city.ownerFactionId);
        return owner?.ActiveCity == true && owner.PlayerStanding >= Standing.Friendly &&
            !owner.IsEnemy(FactionRegistry.PlayerFactionId);
    }

    public static bool Dispatch(WorldLocation city, WorldLocation home, float day,
        Dictionary<MarketGood, (int price, int quantity)> cart, ref int gold,
        Func<Vector2Int, Vector2Int, List<Vector2Int>> find, List<TradeConvoy> convoys, out string message, string swornRealm = null, int tier=0)
    {
        if (!Eligible(city, home)) { message = "仅可向基地以外的友善城市下单。"; return false; }
        if (day < city.nextRemoteOrder) { message = "该城市的远程采购尚在冷却。"; return false; }
        if (cart.Count == 0) { message = "请选择商品。"; return false; }
        long total = 0;
        foreach (var entry in cart)
        {
            var good = entry.Key;
            int price = CitySupply.PurchasePrice(city,good,swornRealm,tier);
            if (!city.marketGoods.Contains(good) || good.price < 0 || good.quantity <= 0 ||
                entry.Value != (price, good.quantity))
            {
                message = "货架已更新，请重新确认商品。";
                return false;
            }
            total += price;
        }
        if (gold < total) { message = "金币不足。"; return false; }
        var path = find(city.tile, home.tile);
        if (path == null || path.Count == 0) { message = "没有通往基地的陆路。"; return false; }
        var convoy = new TradeConvoy { originName = city.name, factionId = city.ownerFactionId,
            origin = city.tile, tile = city.tile, destination = home.tile, route = path };
        foreach (var good in cart.Keys)
        {
            var item = good.Purchase();
            if (item == null) { message = "无法装载该商品，请重新选择。"; return false; }
            convoy.cargo.Add(item);
        }
        foreach (var good in cart.Keys) city.marketGoods.Remove(good);
        gold -= (int)total;
        city.nextRemoteOrder = day + OrderDelay(city,swornRealm,tier);
        convoys.Add(convoy);
        message = $"{city.name}已发车，采购 {cart.Count} 组，共 {total:N0} 金币。";
        return true;
    }
}
