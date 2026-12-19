using UnityEngine;

public sealed partial class GamePlaceholder
{
    private bool blueprintUpgradeOpen;
    private int selectedUpgrade;
    private GUIStyle upgradeTitleStyle;
    private GUIStyle upgradeTextStyle;
    private static readonly string[] trackNames = { "材料 · 物尽其用", "品质 · 精益求精", "商业 · 财源广进" };
    private static readonly Color[] trackColors =
    {
        new(0.53f, 0.88f, 0.67f), new(0.61f, 0.79f, 1f), new(1f, 0.79f, 0.39f)
    };

    // 每行七位，每一位对应一个像素。图标与节点按材料、品质、商业三行排列。
    private static readonly (string name, string effect, string detail, byte[] icon)[] upgradeNodes =
    {
        ("快工", "制造时间 −20%", "装备基础制造耗时缩短 20%，与工匠提速相乘。",
            new byte[] { 62, 65, 73, 77, 65, 65, 62 }),
        ("巧裁", "材料需求 −20%", "每种材料用量减少 20%，四舍五入，至少保留 1 份。",
            new byte[] { 0, 28, 34, 62, 54, 73, 127 }),
        ("固本", "破损率 −20%", "破损率按原值降低 20%，合格级从 6% 降至 4.8%，圣灵级从 0.5% 降至 0.4%。",
            new byte[] { 8, 62, 107, 73, 42, 28, 8 }),
        ("余力", "25% 概率强化点 +1", "制造时有 25% 概率额外获得 1 点强化点，可用于后续加工。",
            new byte[] { 8, 8, 28, 127, 28, 8, 8 }),
        ("淬炼", "属性倍率 +10 个百分点", "装备基础属性的品质倍率增加 10 个百分点，例如圣灵级从 250% 提高至 260%。",
            new byte[] { 62, 85, 127, 42, 20, 8, 0 }),
        ("匠心", "品质评分 +0.5", "在查询品质概率表前加 0.5 分，仍须满足高品质的材料和熟练度条件。",
            new byte[] { 8, 28, 127, 62, 28, 54, 34 }),
        ("溢价", "售价 +15%", "新制装备的出售价格提高 15%，不改变材料价值。",
            new byte[] { 62, 73, 93, 85, 93, 73, 62 }),
        ("择优", "低档品质提升一级", "可出品质从低到高，前三档分别有 100%、50%、25% 概率升一级，不超过当前最高档。",
            new byte[] { 8, 28, 62, 107, 8, 8, 62 }),
        ("双生", "10% 概率产出两件", "有 10% 概率获得两件完全相同的装备。只扣一次材料，累计一次熟练度。",
            new byte[] { 120, 72, 79, 73, 121, 9, 15 })
    };

    private void GrantBlueprintTestItems()
    {
        int scrolls = 0;
        foreach (EquipmentDefinition definition in EquipmentRegistry.Definitions)
        {
            string id = EquipmentBlueprintItemRules.GetItemId(definition.id);
            InventoryItem paper = ItemRegistry.CreateInstance(id).ToInventoryItem(9);
            inventory.EnsureCapacityFor(paper);
            inventory.AddItem(paper);
            scrolls += 9 * EquipmentBlueprintItemRules.ScrollCost(definition.rank);
        }
        InventoryItem supply = ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId)
            .ToInventoryItem(scrolls);
        inventory.EnsureCapacityFor(supply);
        inventory.AddItem(supply);
    }

    private void OpenBlueprintUpgradePanel(EquipmentDefinition definition)
    {
        BlueprintUpgrades upgrades = blacksmithWorkshop.BlueprintProficiency.GetUpgrades(definition.id);
        selectedUpgrade = upgrades.material < 3 ? upgrades.material :
            upgrades.quality < 3 ? 3 + upgrades.quality : Mathf.Min(8, 6 + upgrades.commerce);
        blueprintUpgradeOpen = true;
    }

    private static void DrawUpgradeTint(Rect rect, Color tint)
    {
        if (Event.current.type != EventType.Repaint) return;
        Color previous = GUI.color;
        GUI.color = tint;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    private static void DrawUpgradeIcon(float x, float y, int index, Color tint)
    {
        if (Event.current.type != EventType.Repaint) return;
        byte[] pixels = upgradeNodes[index].icon;
        for (int row = 0; row < 7; row++)
            for (int col = 0; col < 7; col++)
                if ((pixels[row] & (64 >> col)) != 0)
                    DrawUpgradeTint(new Rect(x + col * 3, y + row * 3, 3, 3), tint);
    }

    private void DrawBlueprintUpgradePanel(Rect viewport)
    {
        EquipmentDefinition definition = FindSelectedBlueprint();
        if (definition == null || viewport.width <= 0f || viewport.height <= 0f)
        {
            blueprintUpgradeOpen = false;
            return;
        }

        upgradeTitleStyle ??= new GUIStyle(labelStyle)
            { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 15 };
        upgradeTextStyle ??= new GUIStyle(smallStyle)
            { alignment = TextAnchor.MiddleCenter, fontSize = 13, normal = { textColor = new Color(0.88f, 0.87f, 0.77f) } };
        DrawUpgradeTint(viewport, new Color(0.01f, 0.016f, 0.025f, 0.78f));
        const float width = 964f, height = 538f;
        float margin = Mathf.Min(16f, Mathf.Min(viewport.width, viewport.height) * 0.05f);
        float scale = Mathf.Min(1.5f, (viewport.width - 2f * margin) / width,
            (viewport.height - 2f * margin) / height);
        Matrix4x4 previous = GUI.matrix;
        GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), viewport.center);
        GUI.BeginGroup(new Rect(viewport.center.x - width / 2, viewport.center.y - height / 2, width, height));
        Rect frame = new Rect(0, 0, width, height);
        FantasyUITheme.DrawPanel(frame);
        FantasyUITheme.DrawPageBackground(frame);
        GUI.Label(new Rect(24, 14, 300, 30), "装备图纸升级", headingStyle);
        GUI.Label(new Rect(266, 20, 568, 22), "三条路线可独立升级，每条路线从左到右依次解锁", smallStyle);
        if (GUI.Button(new Rect(855, 14, 86, 32), "关闭", mapInfoButtonStyle))
            blueprintUpgradeOpen = false;

        BlueprintProficiencyTracker tracker = blacksmithWorkshop.BlueprintProficiency;
        BlueprintUpgrades upgrades = tracker.GetUpgrades(definition.id);
        bool learned = tracker.IsUnlocked(definition.id);
        string paper = EquipmentBlueprintItemRules.GetItemId(definition.id);
        int copies = inventory.GetConsumableQuantity(paper);
        int scrolls = inventory.GetConsumableQuantity(EquipmentBlueprintItemRules.ScrollId);

        FantasyUITheme.DrawPanel(new Rect(20, 57, 226, 360), true);
        GUI.Label(new Rect(28, 70, 210, 28), definition.displayName, upgradeTitleStyle);
        GUI.Label(new Rect(28, 98, 210, 20), $"{definition.TypeLabel}  /  {definition.rank}阶", upgradeTextStyle);
        Rect art = new Rect(45, 128, 176, 176);
        FantasyUITheme.DrawSlot(art, false);
        GUI.DrawTexture(new Rect(53, 136, 160, 160), GetEquipmentIcon(definition), ScaleMode.ScaleToFit, true);
        GUI.Label(new Rect(26, 313, 214, 24), learned
            ? $"已学习    升级进度 {upgrades.material + upgrades.quality + upgrades.commerce} / 9"
            : "未学习", upgradeTextStyle);
        FantasyUITheme.DrawDivider(new Rect(42, 343, 182, 2));
        GUI.Label(new Rect(28, 352, 210, 22), $"持有同名图纸  × {copies}", upgradeTextStyle);
        GUI.Label(new Rect(28, 377, 210, 22), $"持有升星卷轴  × {scrolls}", upgradeTextStyle);

        for (int row = 0; row < 3; row++)
        {
            float top = 55 + row * 122;
            int current = upgrades.Level((BlueprintTrack)row);
            Color tint = trackColors[row];
            DrawUpgradeTint(new Rect(266, top + 5, 3, 16), tint);
            GUI.Label(new Rect(277, top + 2, 400, 22), $"{trackNames[row]}    {current} / 3", labelStyle);
            for (int col = 0; col < 3; col++)
            {
                int index = row * 3 + col;
                Rect card = new Rect(266 + col * 230, top + 28, 214, 88);
                bool active = col < current;
                bool next = learned && col == current;
                bool selected = index == selectedUpgrade;
                if (col > 0)
                    DrawUpgradeTint(new Rect(card.x - 16, card.center.y, 16, 2),
                        col <= current ? tint : Color.gray);
                FantasyUITheme.DrawSelection(card, selected, card.Contains(Event.current.mousePosition));
                if (GUI.Button(card, GUIContent.none, GUIStyle.none)) selectedUpgrade = index;
                if (selected) DrawUpgradeTint(new Rect(card.x + 6, card.yMax - 5, card.width - 12, 2), tint);
                DrawUpgradeIcon(card.x + 58, card.y + 10, index, active || next ? tint : Color.gray);
                GUI.Label(new Rect(card.x + 82, card.y + 9, 66, 23), upgradeNodes[index].name, upgradeTitleStyle);
                GUI.Label(new Rect(card.x + 4, card.y + 34, 206, 21), upgradeNodes[index].effect, upgradeTextStyle);
                GUI.Label(new Rect(card.x + 4, card.y + 56, 206, 21),
                    active ? "已解锁" : next ? "可选升级" : "未解锁", upgradeTextStyle);
            }
        }

        FantasyUITheme.DrawDivider(new Rect(24, 429, 916, 2));
        BlueprintTrack track = (BlueprintTrack)(selectedUpgrade / 3);
        int level = selectedUpgrade % 3 + 1;
        int cost = EquipmentBlueprintItemRules.ScrollCost(definition.rank);
        bool done = upgrades.Level(track) >= level;
        bool locked = upgrades.Level(track) + 1 < level;
        bool enough = copies > 0 && scrolls >= cost;
        GUI.Label(new Rect(26, 442, 912, 26), upgradeNodes[selectedUpgrade].detail, labelStyle);
        string hint = !learned ? "学习消耗 1 张同名图纸，解锁此装备的制造和升级。" :
            done ? "此项已解锁，后续制造自动生效。" : locked ? "请先解锁本路线左侧的升级。" :
            $"本次消耗    同名图纸 × 1    升星卷轴 × {cost}    （{definition.rank} 阶 × 5）";
        GUI.Label(new Rect(26, 481, 660, 26), hint, labelStyle);
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && (learned ? !locked && !done && enough : copies > 0);
        string action = !learned ? "学习并解锁制造" : done ? "已解锁" : locked ? "前置未解锁" :
            !enough ? "材料不足" : $"升级 · {upgradeNodes[selectedUpgrade].name}";
        if (GUI.Button(new Rect(727, 472, 211, 42), action, mapInfoButtonStyle))
        {
            if (!learned) LearnBlueprintFromInventory(inventory.FindItem(paper));
            else tracker.TryUpgrade(definition.id, track, level, inventory);
        }
        GUI.enabled = enabled;
        GUI.EndGroup();
        GUI.matrix = previous;
    }
}
