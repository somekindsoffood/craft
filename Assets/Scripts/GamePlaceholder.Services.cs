using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private void DrawSiteService(AdventureSite site)
    {
        if (site.kind == SiteKind.Post) DrawPost();
        else if (site.kind is SiteKind.Monastery or SiteKind.Refinery) DrawPaidService(site);
        else if (site.IsHunt) DrawHunt(site);
        else DrawObservation(site);
    }

    private void DrawPost()
    {
        var bag = TeamBag;
        var items = bag.GetItems();
        bool ready = playerTeams.BaseCity != null && inventory.IsWarehouse;
        GUI.Label(new Rect(260, 95, 500, 32), ready ? $"目的地 · {playerTeams.BaseCity.name}" : "请先设立基地", sitePrice);
        Rect view = new Rect(24, 139, 742, 253);
        siteScroll = GUI.BeginScrollView(view, siteScroll, new Rect(0, 0, 718, items.Count * 42));
        for (int i = 0; i < items.Count; i++)
        {
            var entry = items[i];
            string text = $"{SiteItemType(entry)}  ·  {entry.displayName} ×{entry.quantity}";
            DrawGoodsIcon(new Rect(0,i*42+1,38,38),entry);
            if (DrawCatalogSelection(new Rect(43, i * 42, 675, 40), text, siteSales.Contains(entry)))
            {
                if (!siteSales.Remove(entry)) siteSales.Add(entry);
            }
        }
        GUI.EndScrollView();
        GUI.Label(new Rect(26, 405, 270, 42), $"已选 {siteSales.Count} 组 · 待领取 {bag.Pending.Count} 组", siteCaption);
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && ready && siteSales.Count > 0;
        if (GUI.Button(new Rect(300, 405, 202, 42), "送回所选", buttonStyle))
        {
            int sent = 0;
            foreach (var entry in siteSales) if (bag.TransferTo(inventory, entry)) sent++;
            if (sent > 0) guilds?.Visit(visitedSite);
            siteNotice = $"已送回 {sent} 组物品。";
            siteSales.Clear();
            bag.CollectPending();
        }
        GUI.enabled = enabled && ready && (bag.Used > 0 || bag.Pending.Count > 0);
        if (GUI.Button(new Rect(518, 405, 245, 42), "全部送回（含待领取）", buttonStyle))
        {
            bool all = bag.DepositAll(inventory);
            siteSales.Clear();
            guilds?.Visit(visitedSite);
            siteNotice = all ? "物品已送入基地仓库。" : "仓库或材料已满，余下物资留队。";
        }
        GUI.enabled = enabled;
    }

    private void DrawPaidService(AdventureSite site)
    {
        bool refine = site.kind == SiteKind.Refinery;
        var candidates = new List<TeamMember>();
        if (!refine)
            foreach (var person in activeTeam.Characters.Members)
                if (person.Role == CharacterRole.Hero && person.IsInjured) candidates.Add(new TeamMember(person));
        foreach (var unit in activeTeam.Units.Members)
            if ((refine || unit.injuredCount > 0) && !(DistrictMode && AssignedUnit(unit)))
                candidates.Add(new TeamMember(unit));
        if (candidates.Count == 0)
        {
            HallGlyph(new Rect(351,195,88,88),refine ? Seal.Team : Seal.Wounded);
            GUI.Label(new Rect(32,293,720,46),refine ? "当前队伍没有普通编队。" : "当前队伍没有负伤成员。", tabStyle);
            return;
        }
        Rect list = new Rect(24, 140, 300, 310);
        siteScroll = GUI.BeginScrollView(list, siteScroll, new Rect(0, 0, 278, candidates.Count * 49));
        for (int i = 0; i < candidates.Count; i++)
        {
            var target = candidates[i];
            var row = new Rect(0, i*49, 278, 46);
            partySkin.Tile(row, siteChoice == i, row.Contains(Event.current.mousePosition));
            GUI.DrawTexture(new Rect(4,row.y+1,44,44),target.Unit==null ? HeroPortrait(target.Character) :
                GetUnitPortrait(target.Unit),ScaleMode.ScaleToFit);
            GUI.Label(new Rect(51,row.y,126,46),target.Name,siteText);
            CityStat(new Rect(178,row.y+7,96,32),refine?Seal.Equipment:Seal.Wounded,
                refine?$"{target.Unit.TotalArmamentPercent:0.#}%":$"×{target.Unit?.injuredCount ?? 1}",
                refine?"武装度":"负伤人数");
            if (GUI.Button(row,GUIContent.none,GUIStyle.none))
            {
                siteChoice = i;
                siteNotice = null;
            }
        }
        GUI.EndScrollView();
        partySkin.Panel(new Rect(332, 140, 434, 310), true);
        if (siteChoice < 0 || siteChoice >= candidates.Count)
        {
            GUI.Label(new Rect(342, 244, 414, 60), refine ? "选择要精炼的编队" : "选择要治疗的成员", tabStyle);
            return;
        }
        var member = candidates[siteChoice];
        CityStat(new Rect(350,150,396,32),refine?Seal.Equipment:Seal.Health,member.Name,refine?"精炼编队":"治疗成员");
        int price;
        if (refine)
        {
            var unit = member.Unit;
            price = AdventureSite.RefinementPrice(unit);
            float gain = AdventureSite.RefinementGain(unit);
            GUI.Label(new Rect(350, 184, 396, 27),
                $"总武装度  {unit.TotalArmamentPercent:0.#}% → {unit.TotalArmamentPercent + gain:0.#}%", siteText);
            float y = 215;
            foreach (var slot in unit.equipmentSlots)
            {
                float after = slot.armamentPercent + slot.RefinementGain(unit.formationCount);
                GUI.Label(new Rect(350, y, 396, 24),
                    $"{slot.CategoryLabel}  {slot.equippedQuantity}/{unit.formationCount}    {slot.armamentPercent:0.#}% → {after:0.#}%", siteCaption);
                y += 24;
            }
            GUI.Label(new Rect(350, 359, 395, 26), price == 0 ? "没有可精炼装备，或已达到上限。" :
                "现有装备每件提升最多 30 点，数量不变。", siteCaption);
        }
        else
        {
            price = AdventureSite.TreatmentPrice(member);
            string effect = member.Unit == null ? $"解除负伤，恢复至 {member.Character.maxHealth} 点生命。" :
                $"治疗 {member.Unit.injuredCount} 名伤员，可战斗人数 {member.Unit.formationCount} → {member.Unit.TotalUnitCount}。";
            GUI.Label(new Rect(350, 202, 395, 65), effect, siteText);
        }
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && CanUseVisit(site) && price > 0 && price <= gold;
        string action = price > gold ? "金币不足" : refine ? "确认精炼" : "确认治疗";
        CityStat(new Rect(350,393,165,40),Seal.Gold,price.ToString("N0"),"费用");
        if (partySkin.Button(new Rect(520,393,228,40), action, true))
        {
            bool done = refine ? site.Refine(member.Unit, SiteTime, ref gold) : site.Treat(member, ref gold);
            if (done && selectedIncident?.Visit?.site==site) CompleteVisit(selectedIncident);
            else if (done) guilds?.Visit(visitedSite);
            siteNotice = done ? $"{member.Name}已完成{(refine ? "精炼" : "治疗")}，花费 {price:N0} 金币。" : "当前无法操作。";
            siteChoice = -1;
        }
        GUI.enabled = enabled;
    }

    private void DrawHunt(AdventureSite site)
    {
        var target = site.Target;
        string text = target == null ? "在附近寻找野兽，击败标记目标后可额外获得材料。" :
            $"{target.displayName}   ·   {target.tile.x}, {target.tile.y}    ·    {GatheringLocationSystem.ResourceLabel(site.HuntMaterial)}";
        GUI.Label(new Rect(38, 195, 714, 80), text, tabStyle);
        if (target == null && GUI.Button(new Rect(267, 306, 256, 50), "追踪野兽", buttonStyle))
        {
            var tiles = new List<Vector2Int>();
            foreach (var candidate in SiteTiles(visitedSite.tile, 6))
                if (MapExploration.HexRange(visitedSite.tile, candidate.tile) >= 3 &&
                    !battleEncounters.Exists(b => b.tile == candidate.tile))
                    tiles.Add(candidate.tile);
            if (tiles.Count == 0) { siteNotice = "附近没有可放置目标的空地。"; return; }
            var beast = site.StartHunt(tiles[siteRandom.Next(tiles.Count)], Mathf.RoundToInt(SiteEquipmentProgress()));
            beast.displayPosition = TileCenter(beast.tile);
            mapWarbands.Add(beast);
            guilds?.Visit(visitedSite);
            siteNotice = $"已在地图标记 {beast.displayName}。";
        }
        else if (target != null && mapWarbands.Contains(target) &&
            GUI.Button(new Rect(267, 306, 256, 50), "前往狩猎", buttonStyle))
        {
            CloseSite();
            BeginWarbandContextAction(target, ContextActionType.AttackWarband);
        }
    }
}
