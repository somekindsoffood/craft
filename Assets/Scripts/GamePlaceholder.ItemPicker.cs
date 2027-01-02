using System.Collections.Generic;
using UnityEngine;
using System.Linq;

public sealed partial class GamePlaceholder
{
    private MissionInstance deliveryMission;
    private LordNeed deliveryLordNeed;
    private InventoryItem deliveryStack;
    private GuildOrder guildDelivery;
    private GuildOffice deliveryOffice;
    private EquipmentQuality deliveryLimit;
    private bool DeliveryOpen => deliveryMission != null || guildDelivery != null || visitorDelivery != null;
    private int NeedDelivery => deliveryLordNeed?.Due ?? (guildDelivery != null ? guildDelivery.target - guildDelivery.done :
        deliveryMission.requestedQuantity - deliveryMission.submittedQuantity);
    private EquipmentQuality DeliveryMinimum => guildDelivery?.spec.quality ?? deliveryMission.minimumQuality;

    private void OpenGuildDelivery(GuildOffice issuer, GuildOrder order)
    {
        guildDelivery = order;
        deliveryOffice = issuer;
        deliveryBag = inventory;
        deliveryLimit = EquipmentQuality.Holy;
        deliveryBag.OpenAtFirstPage(InventoryCategory.All);
        deliveryItems.Clear();
        deliveryError = guildMessage = null;
    }

    private InventorySystem deliveryBag;
    private readonly Dictionary<InventoryItem, int> deliveryItems = new();
    private string deliveryError;

    // 城内和图纸页共用顶层窗口。打开期间，底层只重绘，不接收点击和滚轮。
    private void DrawGameplayWithPicker()
    {
        RefreshLearnedPlans();
        bool exhibit=shopOverlay==ShopOverlay.Board && boardPicker==BoardPicker.Exhibit;
        if (!exhibit && !DeliveryOpen && relicPickerRecipe == null && shardPickerGear==null && designPickerGear==null && !GemDialogOpen)
        {
            pickerEntrance = default;
            DrawGameplay();
            return;
        }
        EnsureStyles();
        var screen = new Rect(0, 0, GameUi.Width, GameUi.Height);
        if (Event.current.type == EventType.Repaint)
        {
            bool enabled = GUI.enabled;
            GUI.enabled = false;
            DrawGameplay();
            GUI.enabled = enabled;
            craftTip = null;
            GUI.DrawTexture(screen, settingsOverlayTexture);
        }

        using var entrance = pickerEntrance.BeginPanelMotion(PanelKind.Picker, 0, screen);
        if(exhibit) { workshopHover=null; DrawExhibitInventory(screen); return; }
        if(designPickerGear!=null)
        {
            workshopHover=null;
            DrawDesignPicker(screen);
            return;
        }
        if(GemDialogOpen)
        {
            workshopHover=null;
            DrawGemDialog(screen);
            return;
        }
        if (shardPickerGear!=null)
        {
            workshopHover=null;
            DrawShardPicker(screen);
            return;
        }
        if (DeliveryOpen)
        {
            DrawDeliveryPicker(screen);
            return;
        }
        float scale = Mathf.Min(1, screen.width / 800f, screen.height / 580f);
        Matrix4x4 previous = GUI.matrix;
        GameUi.ScaleAt(scale, screen.center);
        try
        {
            Rect panel = new Rect(screen.center.x - 380, screen.center.y - 266, 760, 532);
            DrawRelicPicker(panel);
        }
        finally { GUI.matrix = previous; }
    }

    private void OpenDelivery(MissionInstance mission, LordNeed lordNeed = null)
    {
        deliveryMission = mission;
        deliveryLordNeed = lordNeed;
        deliveryLimit = EquipmentQuality.Holy;
        deliveryBag = lordNeed != null || playerTeams.AtBase(activeTeam) ? inventory : TeamBag;
        deliveryItems.Clear();
        deliveryBag.OpenAtFirstPage(InventoryCategory.All);
        deliveryError = missionNotice = null;
    }

    private void CloseDelivery()
    {
        visitorDelivery = null;
        deliveryMission = null;
        deliveryLordNeed = null;
        deliveryStack = null;
        guildDelivery = null;
        deliveryOffice = null;
        deliveryBag = null;
        deliveryItems.Clear();
    }

    private bool DeliveryActive() => deliveryLordNeed != null ? CanHandLord(deliveryMission, deliveryLordNeed) :
        guildDelivery != null ?
        guildHall && deliveryOffice == office && guildDelivery.accepted && deliveryOffice.board.Contains(guildDelivery) &&
        guilds.day < guildDelivery.end && NeedDelivery > 0 : deliveryMission != null && deliveryBag != null &&
        (deliveryBag == TeamBag || deliveryBag == inventory && playerTeams.AtBase(activeTeam)) && cityInterfaceOpen && activeBuildingIndex == 2 &&
        deliveryMission.publisher == cityInterfaceLocation && missionManager.IsAccepted(deliveryMission) &&
        deliveryMission.state == MissionState.Accepted && missionManager.IsTargetValid(deliveryMission) &&
        deliveryMission.project?.Building != true;

    private bool DeliveryCandidate(InventoryItem item)
    {
        if (visitorDelivery!=null) return VisitLineFor(visitorDelivery,item)!=null;
        if (deliveryLordNeed != null) return LordItem(deliveryLordNeed, item, EquipmentQuality.Holy, false);
        return item.equipment != null && item.equipment.quality <= deliveryLimit &&
            (guildDelivery?.FitsGear(item.equipment) ?? MissionManager.MatchesDelivery(deliveryMission, item.equipment));
    }

    private int SelectedAmount(string id = null)
    {
        int count = 0;
        foreach (var pair in deliveryItems)
            if (id == null || id == pair.Key.item?.definitionId) count += pair.Value;
        return count;
    }

    internal static void FillDelivery(InventorySystem bag, System.Func<InventoryItem,bool> eligible,
        int needed, Dictionary<InventoryItem,int> selected)
    {
        selected.Clear();
        if (needed <= 0) return;
        foreach (var entry in bag.GetItems().Where(eligible).OrderBy(x => x.equipment.quality)
            .ThenBy(x => x.equipment.rank).ThenBy(x => x.equipment.SalePrice))
        {
            int n = Mathf.Min(needed, entry.quantity);
            selected.Add(entry,n);
            needed -= n;
            if (needed == 0) break;
        }
    }

    private void ConfirmDelivery()
    {
        if (!DeliveryActive() || deliveryItems.Count == 0) return;
        var order = deliveryMission;
        if (deliveryLordNeed != null)
        {
            int count = SelectedAmount();
            if (!HandLord(order, deliveryLordNeed, EquipmentQuality.Holy, false, deliveryItems))
            {
                deliveryError = "库存或需求已变化，请重新选择。";
                deliveryItems.Clear();
                deliveryStack = null;
                return;
            }
            missionNotice = $"已交付 {count} 件。";
            CloseDelivery();
            CloseLordChoice();
            return;
        }
        foreach (var pair in deliveryItems)
        {
            if (!deliveryBag.ContainsItem(pair.Key) || !DeliveryCandidate(pair.Key) ||
                pair.Value <= 0 || pair.Value > pair.Key.quantity)
            {
                deliveryItems.Clear();
                deliveryError = "背包已变化，请重新选择。";
                return;
            }
        }

        if (guildDelivery != null)
        {
            if (!guildDelivery.HandOverGear(deliveryBag, deliveryItems))
            {
                deliveryError = "装备或订单已变化，请重新选择。";
                deliveryItems.Clear();
                return;
            }
            guildMessage = $"已交付 {guildDelivery.done}/{guildDelivery.target} 件。" +
                (guildDelivery.Completed ? "可领取报酬。" : "可继续分批交付。");
            CloseDelivery();
            return;
        }
        if (order?.project != null) return;
        else
        {
            int quantity = SelectedAmount();
            if (quantity > order.requestedQuantity - order.submittedQuantity) return;
            foreach (var pair in deliveryItems)
            {
                if (!missionManager.SubmitEquipment(order, pair.Key.equipment, pair.Value, deliveryBag, out deliveryError))
                {
                    missionNotice = deliveryError;
                    CloseDelivery();
                    return;
                }
                if (order == lessonOrder) LessonState.delivered = order.submittedQuantity;
            }
            missionNotice = $"已提交 {quantity} 件装备。{order.ProgressLabel}";
        }
        CloseDelivery();
    }

    private void PickDeliveryItem(Rect cell, InventoryItem entry)
    {
        var order = deliveryMission;
        var project = order?.project;
        bool selected = deliveryItems.TryGetValue(entry, out int amount);
        int needed = visitorDelivery!=null ? VisitStillNeeded(visitorDelivery,entry) :
            NeedDelivery - SelectedAmount();
        if (!selected && (needed <= 0 || !DeliveryCandidate(entry)))
        {
            PartySkin.Fill(cell, new Color32(54, 43, 29, 78), 5);
            return;
        }
        deliveryBag.DrawItemFrame(cell, selected ? PartySkin.Teal : PartySkin.Gold);
        if (selected)
        {
            PartySkin.SelectionMark(cell);
            var badge = new Rect(cell.x + 4, cell.y + 4, 68, 21);
            PartySkin.Fill(badge, PartySkin.Teal, 4);
            GUI.Label(badge, $"已选 ×{amount}", partySkin.level);
        }
        else if (order != null && order == lessonOrder && deliveryItems.Count == 0)
            Guide(cell, $"选择要交给领主的{order.targetName}。", 12);
        var ev = Event.current;
        if (!GUI.enabled || ev.type != EventType.MouseDown || ev.button != 0 || !cell.Contains(ev.mousePosition)) return;
        if (selected)
        {
            deliveryItems.Remove(entry);
            if (entry == deliveryStack) deliveryStack = deliveryItems.Keys.LastOrDefault(x => x.quantity > 1);
        }
        else
        {
            deliveryItems.Add(entry, Mathf.Min(needed, entry.quantity));
            if (deliveryLordNeed != null && entry.quantity > 1) deliveryStack = entry;
        }
        deliveryError = null;
        ev.Use();
    }

    private void DrawDeliveryPicker(Rect screen)
    {
        if (visitorDelivery != null)
        {
            DrawVisitDeliveryPicker(screen,visitorDelivery);
            return;
        }
        if (!DeliveryActive())
        {
            missionNotice = "任务状态已变化，请重新查看。";
            CloseDelivery();
            return;
        }
        var order = deliveryMission;
        var project = order?.project;
        int remaining = NeedDelivery;
        bool lord = deliveryLordNeed != null;
        string title = lord ? "领主委托  ·  " : "任务交付  ·  ";
        var panel = partySkin.Page(screen, PartySkin.Scene.Inventory, "物品", title + (guildDelivery?.title ?? order.title));
        partySkin.Panel(panel);
        float left = panel.x + 22;
        if (!lord && guildDelivery == null && playerTeams.AtBase(activeTeam) && TeamBag != inventory &&
            WorkshopChoice(new Rect(left, panel.y + 12, 190, 32), deliveryBag == inventory ? "基地仓库 · 切换背包" : "队伍背包 · 切换仓库"))
        {
            deliveryItems.Clear();
            deliveryError = null;
            deliveryBag = deliveryBag == inventory ? TeamBag : inventory;
            deliveryBag.OpenAtFirstPage(InventoryCategory.All);
        }
        var bag = deliveryBag;
        var body = panel;
        body.yMax -= lord || project != null ? 77 : 122;
        if (!lord && project == null)
        {
            float y = body.yMax + 3;
            int level = (int)deliveryLimit;
            if (partySkin.Button(new Rect(left, y, 42, 34), "−")) level--;
            GUI.Label(new Rect(left + 45, y, 162, 34), $"品质 ≤ {EquipmentQualityRules.Label(deliveryLimit)}", partySkin.center);
            if (partySkin.Button(new Rect(left + 210, y, 42, 34), "+")) level++;
            level = Mathf.Clamp(level, (int)DeliveryMinimum, (int)EquipmentQuality.Holy);
            if (level != (int)deliveryLimit)
            {
                deliveryLimit = (EquipmentQuality)level;
                deliveryItems.Clear();
                deliveryError = null;
            }
            GUI.Label(new Rect(left + 264, y, panel.width - 510, 34), "低品质优先 · 最多交到需求数", partySkin.hint);
            if (partySkin.Button(new Rect(panel.xMax - 196, y, 174, 34), "一键交付", true))
            {
                FillDelivery(bag, DeliveryCandidate, remaining, deliveryItems);
                if (deliveryItems.Count == 0) deliveryError = "该品质范围内没有可交付的装备。";
                else { ConfirmDelivery(); return; }
            }
        }
        if (bag.Draw(body, partySkin, pickItem: PickDeliveryItem, eligible: DeliveryCandidate))
        {
            CloseDelivery();
            return;
        }
        if (lord && deliveryStack != null && deliveryItems.TryGetValue(deliveryStack, out int amount))
        {
            int max = Mathf.Min(deliveryStack.quantity, remaining - SelectedAmount() + amount);
            var area = new Rect(panel.xMax - 590, panel.yMax - 56, 378, 34);
            if (max > 1)
            {
                GUI.Label(new Rect(area.x, area.y - 24, area.width, 24), deliveryStack.displayName + " · 交付数量", partySkin.center);
                if (AmountButtons(area, max, ref amount)) deliveryItems[deliveryStack] = amount;
            }
        }
        int count = SelectedAmount();
        bool ready = count > 0 && count <= remaining;
        string progress = $"本次已选 {count} / {remaining} 件";
        if (lord) progress += $"    已交付 {deliveryLordNeed.done} / {deliveryLordNeed.amount} 件";
        GUI.Label(new Rect(left, panel.yMax - 77, panel.width - (deliveryStack != null ? 624 : 230), 32),
            deliveryError ?? deliveryLordNeed?.Label ?? guildDelivery?.Requirement ?? order.RequirementLabel, partySkin.hint);
        GUI.Label(new Rect(left, panel.yMax - 44, panel.width - 230, 34), progress, partySkin.body);
        var confirm = new Rect(panel.xMax - 196, panel.yMax - 58, 174, 38);
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && ready;
        if (order != null && order == lessonOrder && ready) Guide(confirm, "确认交付选中的装备。", 12);
        bool clicked = partySkin.Button(confirm, $"确认交付 {count} 件", true);
        GUI.enabled = enabled;
        if (clicked) ConfirmDelivery();
        bag.DrawTooltipOverlay();
    }
}
