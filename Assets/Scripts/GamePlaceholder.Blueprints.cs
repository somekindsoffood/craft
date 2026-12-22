using UnityEngine;

public sealed partial class GamePlaceholder
{
    private bool blueprintUpgradeOpen;
    private bool gemDetailsOpen;

    private void OpenGemDetails()
    {
        gemDetailsOpen = true;
        blueprintDetailScroll = Vector2.zero;
    }

    private void DrawGemBlueprintDetails(Rect rect, GemDefinition gem)
    {
        partySkin.Panel(rect);
        GUI.Label(new Rect(rect.x + 22, rect.y + 12, 220, 32), "宝石图纸详情", headingStyle);
        if (PageCloseButton(rect)) gemDetailsOpen = false;
        Rect area = PartySkin.Inset(rect, 16);
        area.yMin += 44;
        float width = Mathf.Min(area.width * .32f, area.height * .78f);
        Rect portrait = new Rect(area.x, area.y, width, area.height);
        partySkin.Panel(portrait, true);
        float size = width * .8f;
        GUI.DrawTexture(new Rect(portrait.center.x - size / 2, portrait.center.y - size / 2 - 20, size, size),
            GetItemIcon(gem.id), ScaleMode.ScaleToFit);
        GUI.Label(new Rect(portrait.x, portrait.yMax - 52, width, 28), "已解锁", partySkin.strong);
        area.xMin = portrait.xMax + 12;
        partySkin.Panel(area, true);
        DrawGemBlueprintInspector(area, gem);
    }

    private bool blueprintCraftOpen;
    private string hoveredMaterialId;

    private void SourceHint(Rect cell, string id)
    {
        if (GUI.enabled && Event.current.type == EventType.Repaint && cell.Contains(Event.current.mousePosition))
            hoveredMaterialId = id;
    }

    private void DrawMaterialHint()
    {
        if (hoveredMaterialId == null || Event.current.type != EventType.Repaint) return;
        var lines = MaterialSources.For(hoveredMaterialId, out string title);
        if (lines.Count == 0) return;
        float w = Mathf.Min(GameUi.Width - 16, 512);
        var content = new GUIContent(string.Join("\n",lines));
        var style = new GUIStyle(partySkin.body) { wordWrap = true };
        float h = style.CalcHeight(content, w - 28) + 54;
        var mouse = Event.current.mousePosition;
        float x = mouse.x + w + 20 < GameUi.Width ? mouse.x + 14 : mouse.x - w - 14;
        var box = new Rect(Mathf.Max(8,x), Mathf.Clamp(mouse.y+12,8,GameUi.Height-h-8),w,h);
        partySkin.Panel(box);
        GUI.Label(new Rect(box.x+14,box.y+9,w-28,26),title,partySkin.heading);
        GUI.Label(new Rect(box.x+14,box.y+38,w-28,h-44),content,style);
    }

    private int selectedUpgrade;
    private GUIStyle upgradeTitleStyle;
    private GUIStyle upgradeTextStyle;
    private static readonly string[] trackNames = { "材料 · 物尽其用", "品质 · 精益求精", "商业 · 财源广进" };
    private static readonly Color[] trackColors =
    {
        new(0.15f, 0.52f, 0.39f), new(0.19f, 0.44f, 0.68f), new(0.81f, 0.49f, 0.12f)
    };

    private static readonly (string name, string effect, string detail, PartySkin.Emblem icon)[] upgradeNodes =
    {
        ("快工", "制造时间 −20%", "装备基础制造耗时缩短 20%，与工匠提速相乘。", PartySkin.Emblem.Speed),
        ("巧裁", "材料需求 −20%", "每种材料用量减少 20%，四舍五入，至少保留 1 份。", PartySkin.Emblem.Harvest),
        ("固本", "破损率 −20%", "破损率按原值降低 20%，合格级从 6% 降至 4.8%，圣灵级从 0.5% 降至 0.4%。", PartySkin.Emblem.Shield),
        ("余力", "25% 概率强化点 +1", "制造时有 25% 概率额外获得 1 点强化点，可用于后续加工。", PartySkin.Emblem.Forge),
        ("淬炼", "属性倍率 +10 个百分点", "装备基础属性的品质倍率增加 10 个百分点，例如圣灵级从 250% 提高至 260%。", PartySkin.Emblem.Gem),
        ("匠心", "品质评分 +0.5", "在查询品质概率表前加 0.5 分，仍须满足高品质的材料和熟练度条件。", PartySkin.Emblem.Aim),
        ("溢价", "售价 +15%", "新制装备的出售价格提高 15%，不改变材料价值。", PartySkin.Emblem.Banner),
        ("择优", "低档品质提升一级", "可出品质从低到高，前三档分别有 100%、50%、25% 概率升一级，不超过当前最高档。", PartySkin.Emblem.Book),
        ("双生", "10% 概率产出两件", "有 10% 概率获得两件完全相同的装备。只扣一次材料，累计一次熟练度。", PartySkin.Emblem.Swords)
    };

    private void GrantBlueprintTestItems()
    {
        int scrolls = 0;
        foreach (EquipmentDefinition definition in EquipmentRegistry.Definitions)
        {
            scrolls += 9 * EquipmentBlueprintItemRules.ScrollCost(definition.rank);
        }
        InventoryItem supply = ItemRegistry.CreateInstance(EquipmentBlueprintItemRules.ScrollId)
            .ToInventoryItem(scrolls);
        inventory.EnsureCapacityFor(supply);
        inventory.Receive(supply);
    }

    private void ToggleBlueprintCraft()
    {
        blueprintCraftOpen = !blueprintCraftOpen;
        blueprintDetailScroll = Vector2.zero;
        craftNotice = null;
    }

    private void DrawEquipmentBlueprintPreview(Rect rect, EquipmentDefinition gear)
    {
        Rect inner = PartySkin.Inset(rect, 16f);
        Rect icon = new Rect(inner.x, inner.y, 72, 72);
        partySkin.Panel(icon, true);
        GUI.DrawTexture(PartySkin.Inset(icon, 3), GetEquipmentIcon(gear), ScaleMode.ScaleToFit, true);
        float x = icon.xMax + 14;
        float textWidth = inner.xMax - x - 174f;
        GUI.Label(new Rect(x, inner.y + 6, textWidth, 30), gear.displayName, partySkin.heading);
        GUI.Label(new Rect(x, inner.y + 39, textWidth, 24), $"{gear.rank} 阶    ·    {gear.TypeLabel}", labelStyle);
        if (partySkin.Button(new Rect(inner.xMax - 168, inner.y + 17, 80, 36),
            blueprintCraftOpen ? "返回配方" : "制造"))
            ToggleBlueprintCraft();
        if (partySkin.Button(new Rect(inner.xMax - 80, inner.y + 17, 80, 36), "详情", true))
            OpenBlueprintUpgradePanel(gear);

        inner.yMin = icon.yMax + 12;
        if (inner.height <= 0) return;
        var upgrades = blacksmithWorkshop.BlueprintProficiency.GetUpgrades(gear.id);
        bool hasStation = BlacksmithFunctionRules.TryGetBlueprintFunction(gear, out var station);
        float duration = hasStation ? blacksmithWorkshop.GetBlueprintDurationSeconds(station, gear, inventory)
            : gear.craftTimeSeconds;
        if (blueprintCraftOpen)
        {
            DrawBlueprintCraftControls(inner, gear, upgrades, duration);
            return;
        }

        // 用普通品质预览固定属性，不创建会随机开启凹槽的装备实例。
        const EquipmentQuality quality = EquipmentQualityRules.DefaultQuality;
        int value = EquipmentQualityRules.Price(gear.value, quality, upgrades.SaleBonus);
        float multiplier = EquipmentQualityRules.AttributeMultiplier(quality) + upgrades.AttributeBonus;
        string attributes = gear.baseCombatStats.Scaled(multiplier).Format();
        var options = blacksmithWorkshop.OptionsFor(gear.id);
        int skills = 0;
        foreach (var requirement in gear.craftRequirements)
            if (!requirement.isTool) skills++;

        float width = inner.width - 18;
        bool compact = inner.height < 300;
        int columns = Mathf.Max(1, Mathf.FloorToInt(width / (compact ? 140f : 166f)));
        if (skills > 0) columns = Mathf.Max(1, Mathf.FloorToInt(width / 192f));
        float cell = width / columns;
        float row = compact ? 40 : 48;
        float materialsY = compact ? 48 : 56;
        float materialRows = Mathf.Max(1, Mathf.CeilToInt(gear.materialRequirements.Count / (float)columns));
        float statsY = materialsY + (compact ? 32 : 36) + materialRows * row;
        float statsHeight = Mathf.Max(compact ? 22 : 28, partySkin.body.CalcHeight(new GUIContent(attributes), width - 24));
        float skillsY = statsY + (compact ? 34 : 48) + statsHeight;
        float height = skillsY + 30 + Mathf.Max(1, Mathf.CeilToInt(skills / (float)columns)) * row;
        blueprintDetailScroll = GUI.BeginScrollView(inner, blueprintDetailScroll, new Rect(0, 0, width, height));

        PartySkin.Fill(new Rect(0, 0, width, 44), new Color32(225, 201, 148, 105), 6);
        GUI.Label(new Rect(12, 0, 93, 44), "价值（普通）", labelStyle);
        GUI.Label(new Rect(105, 0, width * .5f - 108, 44), $"{value:N0} 金币", partySkin.section);
        PartySkin.Fill(new Rect(width * .5f, 8, 1, 28), PartySkin.Rule);
        GUI.Label(new Rect(width * .5f + 14, 0, 76, 44), "制造耗时", labelStyle);
        GUI.Label(new Rect(width * .5f + 90, 0, width * .5f - 92, 44), FormatCraftDuration(duration), partySkin.section);

        void Section(float y, string name)
        {
            GUI.Label(new Rect(0, y, width, 26), name, partySkin.section);
            float start = Mathf.Min(width, partySkin.section.CalcSize(new GUIContent(name)).x + 10);
            PartySkin.Fill(new Rect(start, y + 13, width - start, 1), PartySkin.Rule);
        }
        Rect Requirement(float y, int index)
        {
            Rect tile = new Rect(index % columns * cell, y + 30 + index / columns * row, cell - 6, row - 6);
            partySkin.Tile(tile, false, false);
            return tile;
        }

        Section(materialsY, "需要材料  ·  悬停查看来源");
        int i = 0;
        foreach (var material in gear.materialRequirements)
        {
            int amount = options.RequiredAmount(upgrades, material.amount);
            Rect tile = Requirement(materialsY, i++);
            SourceHint(tile, material.id);
            Rect badge = new Rect(tile.xMax - 50, tile.center.y - 12, 43, 24);
            PartySkin.Fill(badge, PartySkin.Teal, 5);
            GUI.Label(badge, $"×{amount}", partySkin.onJade);
            float side = Mathf.Min(tile.height - 4, Mathf.Max(20, tile.width - 126));
            var art = new Rect(tile.x + 4, tile.center.y - side * .5f, side, side);
            float nameX = inventory.TryDrawItemIcon(art, material.id) ? art.xMax + 4 : tile.x + 10;
            GUI.Label(new Rect(nameX, tile.y, badge.x - nameX - 2, tile.height), material.displayName,
                compact || badge.x - nameX < 84 ? partySkin.notes : labelStyle);
        }
        if (i == 0) GUI.Label(new Rect(10, materialsY + 30, width, 36), "无", labelStyle);
        Section(statsY, "属性加成");
        GUI.Label(new Rect(12, statsY + 30, width - 24, statsHeight), attributes, partySkin.body);
        var workers = BlueprintSkills(gear);
        Section(skillsY, workers == null ? "制造技能需求  ·  暂无可用工匠" : "制造技能需求  ·  当前 / 要求");
        i = 0;
        foreach (var skill in gear.craftRequirements)
        {
            if (skill.isTool) continue;
            Rect tile = Requirement(skillsY, i++);
            int have = workers?.GetSkillLevel(skill.id, SkillType.Production) ?? 0;
            bool missing = have < skill.level;
            if (missing) PartySkin.Fill(tile, new Color32(244, 202, 164, 255), 5);
            GUI.Label(new Rect(tile.x + row - 3, tile.y, tile.width - row, tile.height),
                $"{skill.displayName}  {have}/{skill.level}" + (missing ? " 缺" : ""), partySkin.notes);
            Rect art = new Rect(tile.x + 5, tile.y + 3, row - 12, row - 12);
            var node = ProductionSkillTreeRegistry.FindNode(skill.id);
            if (node != null) DrawProductionIcon(art, node, skill.level);
            else partySkin.DrawEmblem(art, PartySkin.Emblem.Book);
        }
        if (i == 0) GUI.Label(new Rect(10, skillsY + 30, width, 36), "无", labelStyle);
        GUI.EndScrollView();
    }

    private void DrawBlueprintCraftControls(Rect area, EquipmentDefinition gear, BlueprintUpgrades upgrades,
        float duration)
    {
        float width = area.width - 18;
        const float materialsTop = 46 + CraftOptionsHeight;
        float top = materialsTop + gear.materialRequirements.Count * 24;
        blueprintDetailScroll = GUI.BeginScrollView(area, blueprintDetailScroll,
            new Rect(0, 0, width, top + 130));
        DrawCraftBlessing(new Rect(0, 0, 258, 30));
        DrawCraftOptions(new Rect(0, 38, width, CraftOptionsHeight), gear.id);
        var options = blacksmithWorkshop.OptionsFor(gear.id);
        float y = materialsTop;
        foreach (var material in gear.materialRequirements)
        {
            SourceHint(new Rect(0,y,width,24),material.id);
            GUI.Label(new Rect(0, y, width, 24),
                $"{material.displayName}    {inventory.GetConsumableQuantity(material.id)} / {options.RequiredAmount(upgrades, material.amount)}", labelStyle);
            y += 24;
        }
        var skills = BlueprintSkills(gear);
        bool learned = blacksmithWorkshop.BlueprintProficiency.IsUnlocked(gear.id);
        bool locked = BlacksmithFunctionRules.TryGetBlueprintFunction(gear, out var station) &&
            blacksmithWorkshop.GetUnlockedWorkerSlots(station) == 0;
        string worker = locked ? $"请先解锁{BlacksmithFunctionRules.Label(station)}工位" :
            skills?.displayName ?? "请先在铁匠铺指派工匠";
        GUI.Label(new Rect(0, top, width, 27), $"{worker}    ·    制造耗时 {FormatCraftDuration(duration)}", labelStyle);
        DrawCraftOrders(new Rect(0, top + 32, width, 36), gear, learned, skills);
        if (!string.IsNullOrEmpty(craftNotice))
            GUI.Label(new Rect(0, top + 74, width, 52), craftNotice, partySkin.body);
        GUI.EndScrollView();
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
            { alignment = TextAnchor.MiddleCenter, fontSize = 13, normal = { textColor = PartySkin.Ink } };
        DrawUpgradeTint(viewport, new Color(0.01f, 0.016f, 0.025f, 0.78f));
        const float width = 964f, height = 538f;
        float margin = Mathf.Min(16f, Mathf.Min(viewport.width, viewport.height) * 0.05f);
        float scale = Mathf.Min(1.5f, (viewport.width - 2f * margin) / width,
            (viewport.height - 2f * margin) / height);
        Matrix4x4 previous = GUI.matrix;
        GameUi.ScaleAt(scale, viewport.center);
        GUI.BeginGroup(new Rect(viewport.center.x - width / 2, viewport.center.y - height / 2, width, height));
        Rect frame = new Rect(0, 0, width, height);
        partySkin.Panel(frame);
        GUI.Label(new Rect(24, 14, 300, 30), "装备图纸升级", headingStyle);
        GUI.Label(new Rect(266, 20, 568, 22), "三条路线可独立升级，每条路线从左到右依次解锁", smallStyle);
        if (GUI.Button(new Rect(855, 14, 86, 32), "关闭", mapInfoButtonStyle))
            blueprintUpgradeOpen = false;

        BlueprintProficiencyTracker tracker = blacksmithWorkshop.BlueprintProficiency;
        BlueprintUpgrades upgrades = tracker.GetUpgrades(definition.id);
        int scrolls = inventory.GetConsumableQuantity(EquipmentBlueprintItemRules.ScrollId);

        partySkin.Panel(new Rect(20, 57, 226, 360), true);
        GUI.Label(new Rect(28, 70, 210, 28), definition.displayName, upgradeTitleStyle);
        GUI.Label(new Rect(28, 98, 210, 20), $"{definition.TypeLabel}  /  {definition.rank}阶", upgradeTextStyle);
        Rect art = new Rect(45, 128, 176, 176);
        partySkin.Panel(art);
        GUI.DrawTexture(new Rect(53, 136, 160, 160), GetEquipmentIcon(definition), ScaleMode.ScaleToFit, true);
        GUI.Label(new Rect(26, 313, 214, 24),
            $"升级进度 {upgrades.material + upgrades.quality + upgrades.commerce} / 9", upgradeTextStyle);
        FantasyUITheme.DrawDivider(new Rect(42, 343, 182, 2));
        GUI.Label(new Rect(28, 352, 210, 22), "升级只需升星卷轴", upgradeTextStyle);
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
                bool next = col == current;
                bool selected = index == selectedUpgrade;
                if (col > 0)
                    DrawUpgradeTint(new Rect(card.x - 16, card.center.y, 16, 2),
                        col <= current ? tint : Color.gray);
                partySkin.Tile(card, selected, card.Contains(Event.current.mousePosition));
                if (GUI.Button(card, GUIContent.none, GUIStyle.none)) selectedUpgrade = index;
                if (selected) DrawUpgradeTint(new Rect(card.x + 6, card.yMax - 5, card.width - 12, 2), tint);
                Color previousTint = GUI.color;
                if (!active && !next) GUI.color = new Color(.72f, .72f, .72f, .68f);
                partySkin.DrawEmblem(new Rect(card.x + 50, card.y + 4, 32, 32), upgradeNodes[index].icon);
                GUI.color = previousTint;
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
        bool enough = scrolls >= cost;
        GUI.Label(new Rect(26, 442, 912, 26), upgradeNodes[selectedUpgrade].detail, labelStyle);
        string hint = done ? "此项已解锁，后续制造自动生效。" : locked ? "请先解锁本路线左侧的升级。" :
            $"本次消耗    升星卷轴 × {cost}    （{definition.rank} 阶 × 5）";
        GUI.Label(new Rect(26, 481, 660, 26), hint, labelStyle);
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && !locked && !done && enough;
        string action = done ? "已解锁" : locked ? "前置未解锁" :
            !enough ? "材料不足" : $"升级 · {upgradeNodes[selectedUpgrade].name}";
        if (GUI.Button(new Rect(727, 472, 211, 42), action, mapInfoButtonStyle))
        {
            if (tracker.TryUpgrade(definition.id, track, level, inventory)) SavePlayerTeams();
        }
        GUI.enabled = enabled;
        GUI.EndGroup();
        GUI.matrix = previous;
    }
}
