using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private MissionInstance deliveryMission;
    private InventorySystem deliveryBag;
    private readonly Dictionary<InventoryItem, int> deliveryItems = new();
    private string deliveryError;

    // 城内和图纸页共用顶层窗口。打开期间，底层只重绘，不接收点击和滚轮。
    private void DrawGameplayWithPicker()
    {
        if (deliveryMission == null && relicPickerRecipe == null)
        {
            DrawGameplay();
            return;
        }
        EnsureStyles();
        var screen = new Rect(0, 0, Screen.width, Screen.height);
        if (Event.current.type == EventType.Repaint)
        {
            bool enabled = GUI.enabled;
            GUI.enabled = false;
            DrawGameplay();
            GUI.enabled = enabled;
            GUI.DrawTexture(screen, settingsOverlayTexture);
        }

        if (deliveryMission != null)
        {
            DrawDeliveryPicker(screen);
            return;
        }
        float scale = Mathf.Min(1, screen.width / 800f, screen.height / 580f);
        Matrix4x4 previous = GUI.matrix;
        GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), screen.center);
        try
        {
            Rect panel = new Rect(screen.center.x - 380, screen.center.y - 266, 760, 532);
            partySkin.Panel(panel);
            DrawRelicPicker(panel);
        }
        finally { GUI.matrix = previous; }
    }

    private void OpenDelivery(MissionInstance mission)
    {
        deliveryMission = mission;
        deliveryBag = playerTeams.AtBase(activeTeam) ? inventory : TeamBag;
        deliveryItems.Clear();
        deliveryBag.OpenAtFirstPage();
        deliveryError = missionNotice = null;
    }

    private void CloseDelivery()
    {
        deliveryMission = null;
        deliveryBag = null;
        deliveryItems.Clear();
    }

    private bool DeliveryActive() => deliveryMission != null && deliveryBag != null &&
        (deliveryBag == TeamBag || deliveryBag == inventory && playerTeams.AtBase(activeTeam)) && cityInterfaceOpen && activeBuildingIndex == 2 &&
        deliveryMission.publisher == cityInterfaceLocation && missionManager.IsAccepted(deliveryMission) &&
        deliveryMission.state == MissionState.Accepted && missionManager.IsTargetValid(deliveryMission) &&
        deliveryMission.project?.Building != true;

    private bool DeliveryCandidate(InventoryItem item)
    {
        if (deliveryMission.project is not CityProject project)
            return MissionManager.MatchesDelivery(deliveryMission, item.equipment);
        return item.item?.IsConsumableItem == true &&
            (item.item.definitionId == project.First.id || item.item.definitionId == project.Second.id);
    }

    private int SelectedAmount(string id = null)
    {
        int count = 0;
        foreach (var pair in deliveryItems)
            if (id == null || id == pair.Key.item?.definitionId) count += pair.Value;
        return count;
    }

    private void ConfirmDelivery()
    {
        if (!DeliveryActive() || deliveryItems.Count == 0) return;
        var order = deliveryMission;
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

        if (order.project != null)
        {
            if (!order.project.Start(world, WorldDays, deliveryBag, ConstructionReduction,
                out deliveryError, deliveryItems)) return;
            order.expiresDay = Mathf.CeilToInt(SiteTime + order.project.durationDays);
            missionNotice = deliveryError;
        }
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
        selectedInventoryItemIndex = -1;
        CloseDelivery();
    }

    private void PickDeliveryItem(Rect cell, InventoryItem entry)
    {
        var order = deliveryMission;
        var project = order.project;
        bool selected = deliveryItems.TryGetValue(entry, out int amount);
        int needed = project == null ? order.requestedQuantity - order.submittedQuantity - SelectedAmount() :
            project.Amount - SelectedAmount(entry.item?.definitionId);
        if (!selected && (needed <= 0 || !DeliveryCandidate(entry)))
        {
            PartySkin.Fill(cell, new Color32(54, 43, 29, 78), 5);
            return;
        }
        deliveryBag.DrawItemFrame(cell, selected ? PartySkin.Teal : PartySkin.Gold);
        if (selected)
        {
            var badge = new Rect(cell.x + 4, cell.y + 4, 68, 21);
            PartySkin.Fill(badge, PartySkin.Teal, 4);
            GUI.Label(badge, $"已选 ×{amount}", partySkin.level);
        }
        else if (order == lessonOrder && deliveryItems.Count == 0)
            Guide(cell, $"选择要交给领主的{order.targetName}。", 12);
        var ev = Event.current;
        if (!GUI.enabled || ev.type != EventType.MouseDown || ev.button != 0 || !cell.Contains(ev.mousePosition)) return;
        if (selected) deliveryItems.Remove(entry);
        else deliveryItems.Add(entry, Mathf.Min(needed, entry.quantity));
        deliveryError = null;
        ev.Use();
    }

    private void DrawDeliveryPicker(Rect screen)
    {
        if (!DeliveryActive())
        {
            missionNotice = "任务状态已变化，请重新查看。";
            CloseDelivery();
            return;
        }
        var order = deliveryMission;
        var project = order.project;
        int remaining = order.requestedQuantity - order.submittedQuantity;
        var panel = partySkin.Page(screen, PartySkin.Scene.Inventory, "物品", "任务交付  ·  " + order.title);
        partySkin.Panel(panel);
        float left = panel.x + 22;
        if (playerTeams.AtBase(activeTeam) && TeamBag != inventory &&
            GUI.Button(new Rect(left, panel.y + 12, 190, 32), deliveryBag == inventory ? "基地仓库 · 切换背包" : "队伍背包 · 切换仓库", buttonStyle))
        {
            deliveryItems.Clear();
            deliveryError = null;
            deliveryBag = deliveryBag == inventory ? TeamBag : inventory;
            deliveryBag.OpenAtFirstPage();
        }
        var bag = deliveryBag;
        var body = panel;
        body.yMax -= 77;
        if (bag.Draw(body, partySkin, pickItem: PickDeliveryItem))
        {
            CloseDelivery();
            return;
        }
        int count = SelectedAmount();
        bool ready = project == null ? count > 0 && count <= remaining :
            SelectedAmount(project.First.id) == project.Amount && SelectedAmount(project.Second.id) == project.Amount;
        string progress = project == null ? $"本次已选 {count} / {remaining} 件" :
            $"{project.First.displayName} {SelectedAmount(project.First.id)}/{project.Amount}    " +
            $"{project.Second.displayName} {SelectedAmount(project.Second.id)}/{project.Amount}";
        GUI.Label(new Rect(left, panel.yMax - 77, panel.width - 230, 32),
            deliveryError ?? project?.Requirements ?? order.RequirementLabel, partySkin.hint);
        GUI.Label(new Rect(left, panel.yMax - 44, panel.width - 230, 34), progress, partySkin.body);
        var confirm = new Rect(panel.xMax - 196, panel.yMax - 58, 174, 38);
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && ready;
        if (order == lessonOrder && ready) Guide(confirm, "确认交付选中的装备。", 12);
        bool clicked = partySkin.Button(confirm, project == null ? $"确认交付 {count} 件" : "交付并开工", true);
        GUI.enabled = enabled;
        if (clicked) ConfirmDelivery();
        bag.DrawTooltipOverlay();
    }
}
