using UnityEngine;

public sealed partial class GamePlaceholder
{
    private bool blueprintCollectionOpen;
    private int collectionRank = 1;
    private Vector2 collectionScroll;

    private bool DrawEquipmentCollection(Rect panel)
    {
        FantasyUITheme.DrawPanel(panel);
        FantasyUITheme.DrawPageBackground(panel);
        GUI.Label(new Rect(panel.x + 20, panel.y + 12, 135, 32), "装备收藏室", headingStyle);
        if (PageCloseButton(panel)) return false;
        if (panel.width > 690)
            GUI.Label(new Rect(panel.x + 168, panel.y + 17, panel.width - 295, 25),
                "每张图纸的每种品质首次制成时得分，重复制造只累计件数。", smallStyle);

        var collection = blacksmithWorkshop.BlueprintProficiency.Collection;
        float left = panel.x + 20;
        float width = panel.width - 40;
        float step = (width + 5) / EquipmentQualityRules.MaxRank;
        for (int rank = 1; rank <= EquipmentQualityRules.MaxRank; rank++)
        {
            var progress = collection.ForRank(rank);
            Rect tab = new Rect(left + (rank - 1) * step, panel.y + 53, step - 5, 61);
            bool selected = rank == collectionRank;
            FantasyUITheme.DrawSelection(tab, selected, tab.Contains(Event.current.mousePosition));
            GUI.Label(new Rect(tab.x, tab.y + 3, tab.width, 24), $"{rank} 阶", selected ? activeTabStyle : tabStyle);
            GUI.Label(new Rect(tab.x, tab.y + 25, tab.width, 20),
                $"{progress.Completion * 100f:0.##}%", mapLabelStyle);
            Rect track = new Rect(tab.x + 10, tab.yMax - 11, tab.width - 20, 4);
            ShopFill(track, FantasyUITheme.Background);
            if (progress.Points > 0)
                ShopFill(new Rect(track.x, track.y, Mathf.Max(1, track.width * progress.Completion), 4), FantasyUITheme.Gold);
            if (GUI.Button(tab, GUIContent.none, GUIStyle.none) && !selected)
            {
                collectionRank = rank;
                collectionScroll = Vector2.zero;
            }
        }

        var tier = collection.ForRank(collectionRank);
        GUI.Label(new Rect(left, panel.y + 121, width, 25),
            $"{collectionRank} 阶  ·  {tier.Blueprints.Count} 张图纸    制成 {tier.Produced:N0} 件    " +
            $"收藏 {tier.Points:N0} / {tier.TotalPoints:N0} 点", labelStyle);
        GUI.Label(new Rect(left, panel.y + 147, width, 22),
            $"本阶制造评分 +{tier.ScoreBonus:0.####}    收藏进度达到 50% 时加成封顶 +0.5，之后仍可继续收集。", smallStyle);

        // 窄屏允许横向滚动，表头与数据始终对齐。
        Rect viewport = new Rect(left, panel.y + 217, width, panel.height - 236);
        if (viewport.height <= 0) return true;
        const float nameWidth = 222, rowHeight = 46;
        float tableWidth = Mathf.Max(792, width - 18);
        float column = (tableWidth - nameWidth) / (EquipmentCollection.QualityCount + 1);
        Rect content = new Rect(0, 0, tableWidth, tier.Blueprints.Count * rowHeight);
        collectionScroll = GUI.BeginScrollView(viewport, collectionScroll, content);
        int first = Mathf.Max(0, Mathf.FloorToInt(collectionScroll.y / rowHeight));
        for (int i = first; i < tier.Blueprints.Count && i * rowHeight < collectionScroll.y + viewport.height; i++)
        {
            var definition = tier.Blueprints[i];
            float top = i * rowHeight;
            var row = new Rect(0, top, tableWidth, rowHeight - 1);
            ShopFill(row, row.Contains(Event.current.mousePosition) ? new Color(0.74f, 0.58f, 0.29f, 0.19f)
                : new Color(0, 0, 0, i % 2 == 0 ? 0.24f : 0.1f));
            GUI.DrawTexture(new Rect(6, top + 3, 39, 39), GetEquipmentIcon(definition), ScaleMode.ScaleToFit);
            bool learned = blacksmithWorkshop.BlueprintProficiency.IsUnlocked(definition.id);
            GUI.Label(new Rect(51, top + 2, nameWidth - 52, 23), definition.displayName, labelStyle);
            GUI.Label(new Rect(51, top + 24, nameWidth - 52, 19),
                $"#{i + 1:00}  {definition.category}  ·  {(learned ? "已学习" : "未学习")}", smallStyle);
            GUI.Label(new Rect(nameWidth, top, column, rowHeight), collection.Total(definition.id).ToString(), activeTabStyle);
            for (int q = 0; q < EquipmentCollection.QualityCount; q++)
            {
                int count = collection.Count(definition.id, (EquipmentQuality)q);
                Rect cell = new Rect(nameWidth + column * (q + 1), top, column, rowHeight);
                if (count > 0)
                    ShopFill(ShopInset(cell, 4), new Color(0.27f, 0.55f, 0.45f, 0.25f), 4);
                GUI.Label(cell, count > 0 ? count.ToString() : "—", count > 0 ? playerLabelStyle : tabStyle);
            }
        }
        GUI.EndScrollView();

        GUI.BeginGroup(new Rect(left, panel.y + 174, width, 42));
        ShopFill(new Rect(0, 0, width, 42), FantasyUITheme.Surface);
        float x = -collectionScroll.x;
        GUI.Label(new Rect(x, 0, nameWidth, 42), "装备图纸", tabStyle);
        GUI.Label(new Rect(x + nameWidth, 0, column, 42), "总数", activeTabStyle);
        for (int q = 0; q < EquipmentCollection.QualityCount; q++)
        {
            var grade = (EquipmentQuality)q;
            float cellX = x + nameWidth + column * (q + 1);
            GUI.Label(new Rect(cellX, 0, column, 22), EquipmentQualityRules.Label(grade), mapLabelStyle);
            GUI.Label(new Rect(cellX, 20, column, 20), $"+{EquipmentCollection.FirstCraftPoints(grade)} 点", activeTabStyle);
        }
        GUI.EndGroup();
        return true;
    }
}
