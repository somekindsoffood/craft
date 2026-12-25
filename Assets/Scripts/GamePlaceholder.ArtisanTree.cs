using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private bool showCraftTree, showSpecializations;
    private ProductionSkillTreeType selectedProductionSkillTree = ProductionSkillTreeType.Forging;
    private ProductionSkillTreeNode selectedArtisanNode;
    private Vector2 artisanScroll;
    private bool revealArtisanSelection, showProcessingOdds;

    private static bool IsSpecialization(ProductionSkillTreeNode node) =>
        node.branchId == "equipment_specialization";

    private void SelectArtisanPage(ProductionSkillTreeType tree, bool specializations = false)
    {
        selectedProductionSkillTree = tree;
        showSpecializations = specializations;
        selectedArtisanNode = null;
        showProcessingOdds = false;
        artisanScroll = Vector2.zero;
        revealArtisanSelection = false;
    }

    // 按装备类别和实际阶位选图。缓存定义，贴图沿用装备页的缓存和释放逻辑。
    private readonly Dictionary<(string category, int rank), EquipmentDefinition> artisanEquipment = new();

    private Texture2D ArtisanEquipmentIcon(string category, int rank)
    {
        if (artisanEquipment.Count == 0)
            foreach (var definition in EquipmentRegistry.Definitions)
                artisanEquipment.TryAdd((definition.category, definition.rank), definition);
        return artisanEquipment.TryGetValue((category, rank), out var item) ? GetEquipmentIcon(item) : null;
    }

    private static int IconRank(int level, int max) =>
        1 + Mathf.RoundToInt(6 * Mathf.InverseLerp(1, max, level));

    private void DrawProductionIcon(Rect rect, ProductionSkillTreeNode node, int level)
    {
        if (Event.current.type != EventType.Repaint) return;
        bool learned = level > 0;
        Texture2D icon = null;
        int index = -1;
        if (node.IsSpeed)
        {
            partySkin.SpeedIcon(rect, node.branchId, node.tier, learned);
            return;
        }
        if (node.tree == ProductionSkillTreeType.Processing)
        {
            if (ArtisanGrowth.IsProcessingTalent(node) && node.id != ArtisanGrowth.Precision)
            {
                partySkin.BonusIcon(rect, node.id, level, learned);
                return;
            }
            int tier = node.id == ArtisanGrowth.Precision ? IconRank(level, ArtisanGrowth.SkillCap(node.id)) : node.tier;
            partySkin.ProcessingIcon(rect, node.branchId, tier, learned);
            return;
        }
        if (node.tree == ProductionSkillTreeType.Construction) index = node.tier - 1;
        else if (IsSpecialization(node))
        {
            foreach (var spec in EquipmentSpecializationRules.Definitions)
                if (spec.skillId == node.id)
                {
                    int rank = IconRank(level, EquipmentSpecializationRules.MaxLevel);
                    icon = ArtisanEquipmentIcon(spec.category, rank);
                    break;
                }
        }
        else if (node.tree == ProductionSkillTreeType.Forging && node.tier >= 4)
        {
            int row = node.branchId switch { "forging" => 0, "crafting" => 1, "science" => 2, _ => 3 };
            index = 16 + row * 4 + node.tier - 4;
        }
        else if (ArtisanGrowth.IsTalentBranch(node.branchId))
        {
            index = node.id switch
            {
                ArtisanGrowth.OreWood => 12,
                ArtisanGrowth.Hides => 13,
                ArtisanGrowth.BoneBlood => 14,
                ArtisanGrowth.Treasure => 15,
                _ => -1
            };
            if (index < 0)
            {
                int rank = IconRank(level, ArtisanGrowth.SkillCap(node.id));
                icon = ArtisanEquipmentIcon(node.id switch
                {
                    ArtisanGrowth.MagicSoul => "强化石",
                    ArtisanGrowth.Salvage => "剑",
                    _ => "手套"
                }, rank);
            }
        }
        else
        {
            icon = node.branchId switch
            {
                "crafting" => ArtisanEquipmentIcon("弓", node.tier),
                "science" => ArtisanEquipmentIcon("科学部件", node.tier),
                "magic" => ArtisanEquipmentIcon("法杖", node.tier),
                _ => ArtisanEquipmentIcon("战锤", node.tier)
            };
        }
        partySkin.ProductionIcon(rect, icon, index, learned);
    }

    private void DrawArtisanTree(Rect view)
    {
        Rect header = new Rect(view.x, view.y, view.width, Mathf.Clamp(view.height * .105f, 78, 102));
        partySkin.Backdrop(view, header, "工匠技能树");
        float left = view.x + 18, right = view.xMax - 18;
        float titleX = header.x + Mathf.Min(102f, header.height - 4f) + 30;
        GUI.Label(new Rect(titleX, header.center.y + 3, 480, 30),
            $"{selectedCharacter.displayName}    Lv.{selectedCharacter.level}    {ArtisanGrowth.Progress(selectedCharacter)}",
            partySkin.subtitle);
        if (Teaching && Step != Lesson.Hammer)
            Guide(new Rect(right-136,header.center.y-18,136,36),"快锤已学会，返回队伍。",8);
        if (partySkin.Button(new Rect(right - 136, header.center.y - 18, 136, 36), "返回队伍", true))
        {
            showProcessingOdds = false;
            showCraftTree = false;
            return;
        }

        float tabsY = header.yMax + 8;
        float tabWidth = Mathf.Min(146, (view.width - 390) / 5);
        int col = 0;
        void Tab(ProductionSkillTreeType tree, string label, bool spec = false)
        {
            Rect tab = new Rect(left + col++ * (tabWidth + 6), tabsY, tabWidth, 34);
            bool active = selectedProductionSkillTree == tree && showSpecializations == spec;
            if (partySkin.Button(tab, label, false, active) && !active) SelectArtisanPage(tree, spec);
        }
        foreach (var page in ProductionSkillTreeRegistry.Pages)
        {
            Tab(page.type, page.displayName);
            if (page.type == ProductionSkillTreeType.Forging) Tab(page.type, "装备专精", true);
        }
        PartySkin.Fill(new Rect(right - 306, tabsY + 12, 10, 10), PartySkin.Gold, 5);
        GUI.Label(new Rect(right - 292, tabsY, 56, 34), "已学", partySkin.onJade);
        PartySkin.Fill(new Rect(right - 228, tabsY + 12, 10, 10), new Color32(173, 177, 173, 255), 5);
        GUI.Label(new Rect(right - 214, tabsY, 56, 34), "未学", partySkin.onJade);
        SkillMark(new Rect(right-153,tabsY+6,22,22),selectedCharacter);
        GUI.Label(new Rect(right - 132, tabsY, 132, 34), $"可用技能点   {ArtisanGrowth.Points(selectedCharacter)}", partySkin.bright);

        Rect details = new Rect(left, view.yMax - 91, right - left, 80);
        Rect table = new Rect(left, tabsY + 42, right - left, details.y - tabsY - 50);
        partySkin.Panel(table);
        if (selectedProductionSkillTree == ProductionSkillTreeType.Construction)
            partySkin.Landscape(table, .16f, new Rect(0, 0, 1, 1));
        partySkin.Panel(details);
        if (selectedProductionSkillTree == ProductionSkillTreeType.Processing)
        {
            if (partySkin.Button(new Rect(details.xMax - 145, details.center.y - 20, 128, 40),
                showProcessingOdds ? "返回技能树" : "打造加成概率", false, true))
                showProcessingOdds = !showProcessingOdds;
            details.width -= 140;
            if (showProcessingOdds)
            {
                DrawProcessingOdds(PartySkin.Inset(table, 12));
                GUI.Label(details, "各项独立判定，取打造工位对应技能的最高等级。+0 表示本次未获得额外加成。", partySkin.center);
                return;
            }
        }
        DrawArtisanBranches(PartySkin.Inset(table, 12), ProductionSkillTreeRegistry.Find(selectedProductionSkillTree));
        DrawArtisanDetails(details);
    }

    private void DrawArtisanBranches(Rect bounds, ProductionSkillTreePage page)
    {
        // 所有分类使用装备专精的八列、四行作为尺寸基准，新增行只增加滚动范围。
        const int columns = 8;
        float iconSize = Mathf.Floor(Mathf.Min(bounds.width / columns * .68f, bounds.height / 4f - 24f, 116f));
        var specialty = page.branches.Find(b => b.id == "equipment_specialization");
        int rows = 0, selectedRow = 0;
        if (showSpecializations)
        {
            rows = Mathf.CeilToInt(specialty.nodes.Count / (float)columns);
            if (revealArtisanSelection) selectedRow = specialty.nodes.IndexOf(selectedArtisanNode) / columns;
        }
        else foreach (var branch in page.branches)
        {
            if (branch == specialty || branch.nodes.Count == 0) continue;
            if (revealArtisanSelection && selectedArtisanNode?.branchId == branch.id) selectedRow = rows;
            rows++;
        }
        if (rows == 0) return;

        float rowHeight = bounds.height / Mathf.Min(4, rows);
        float contentHeight = rows * rowHeight;
        float scrollRange = Mathf.Max(0f, contentHeight - bounds.height);
        float width = bounds.width - (scrollRange > 0 ? 20f : 0f);
        if (revealArtisanSelection && selectedArtisanNode != null)
        {
            artisanScroll.y = (selectedRow + .5f) * rowHeight - bounds.height * .5f;
            revealArtisanSelection = false;
        }
        artisanScroll.y = Mathf.Clamp(artisanScroll.y, 0f, scrollRange);
        artisanScroll = GUI.BeginScrollView(bounds, artisanScroll, new Rect(0, 0, width, contentHeight),
            false, scrollRange > 0, GUIStyle.none, GUI.skin.verticalScrollbar);
        if (showSpecializations)
        {
            float cellWidth = width / columns;
            for (int i = 0; i < specialty.nodes.Count; ++i)
            {
                Rect cell = new Rect(i % columns * cellWidth, i / columns * rowHeight, cellWidth, rowHeight);
                DrawArtisanNode(cell, specialty.nodes[i], iconSize);
            }
        }
        else
        {
            int row = 0;
            foreach (var branch in page.branches)
            {
                if (branch == specialty || branch.nodes.Count == 0) continue;
                // 加工专长的前置随技能等级改变，六项技能共用一行，按技能均分列宽。
                var first = branch.nodes[0];
                var parent = ArtisanGrowth.IsProcessingTalent(first) ? null : ProductionSkillTreeRegistry.FindNode(first.prerequisiteId);
                var basis = parent == null ? null : page.branches.Find(b => b.id == parent.branchId);
                DrawArtisanRow(new Rect(0, row++ * rowHeight, width, rowHeight), branch, basis, iconSize);
            }
        }
        GUI.EndScrollView();
    }

    private void DrawArtisanRow(Rect row, ProductionSkillTreeBranch branch, ProductionSkillTreeBranch basis, float iconSize)
    {
        float labelWidth = Mathf.Clamp(row.width * .09f, 104f, 148f);
        float width = (row.width - labelWidth) / (basis ?? branch).nodes.Count;
        Rect Cell(int column) => new Rect(row.x + labelWidth + column * width, row.y, width, row.height);

        if (basis != null)
        {
            // 衍生技能沿用基础行的列宽，按真实前置节点定位，不能按衍生技能的数量均分。
            foreach (var node in branch.nodes)
            {
                var parent = ProductionSkillTreeRegistry.FindNode(node.prerequisiteId);
                Rect cell = Cell(basis.nodes.IndexOf(parent));
                Color line = SkillLevel(parent) > 0 ? PartySkin.Teal : PartySkin.Rule;
                float gap = row.height - iconSize - 22;
                float link = gap + (node.IsSpeed ? 13f : 6f);
                PartySkin.Fill(new Rect(cell.center.x - 1, row.y - gap / 2 + 1, 2, link), line);
                DrawArtisanNode(cell, node, iconSize);
            }
            return;
        }

        if (row.y > 0) PartySkin.Fill(new Rect(row.x, row.y, row.width, 1), PartySkin.Rule);
        GUI.Label(new Rect(row.x, row.y, labelWidth, row.height), branch.displayName, partySkin.strong);
        for (int j = 0; j < branch.nodes.Count; j++)
        {
            Rect cell = Cell(j);
            var node = branch.nodes[j];
            if (j > 0 && node.prerequisiteId == branch.nodes[j - 1].id)
            {
                float length = Mathf.Max(0f, width - iconSize - 18f);
                PartySkin.Fill(new Rect(cell.x - length / 2, cell.center.y - 11, length, 2),
                    SkillLevel(node) > 0 ? PartySkin.Teal : PartySkin.Rule);
            }
            DrawArtisanNode(cell, node, iconSize);
        }
    }

    private void DrawProcessingOdds(Rect bounds)
    {
        float step = bounds.height / 15f;
        void Table(float y, string id, string title)
        {
            int columns = CraftBonusRules.Maximum(id, 5) + 2;
            float width = bounds.width / columns;
            GUI.Label(new Rect(bounds.x, y, bounds.width, step), title, partySkin.strong);
            for (int level = 0; level <= 5; level++)
            {
                Rect row = new Rect(bounds.x, y + step * (level + 1), bounds.width, step);
                if (level == 0) PartySkin.Fill(row, PartySkin.Teal, 4);
                else if (level % 2 == 1) PartySkin.Fill(row, new Color32(183, 130, 53, 23));
                for (int column = 0; column < columns; column++)
                {
                    int amount = column - 1;
                    int chance = CraftBonusRules.Chance(id, level, amount);
                    string value = level == 0 ? (column == 0 ? "技能等级" : $"+{amount}") :
                        column == 0 ? $"{level} 级" : chance > 0 ? $"{chance}%" : "—";
                    GUI.Label(new Rect(row.x + column * width, row.y, width, step), value,
                        level == 0 ? partySkin.onJade : column == 0 ? partySkin.strong :
                        amount == 0 || chance == 0 ? partySkin.dim : partySkin.center);
                }
            }
        }
        Table(bounds.y, ArtisanGrowth.Reinforce, "强化点  ·  凹槽等级  ·  符文槽  ·  装饰点");
        Table(bounds.y + step * 7.6f, ArtisanGrowth.Mana, "魔力上限");
    }

    private int SkillLevel(ProductionSkillTreeNode node) =>
        selectedCharacter.GetSkillLevel(node.id, SkillType.Production);

    private void DrawArtisanNode(Rect cell, ProductionSkillTreeNode node, float iconSize)
    {
        int level = SkillLevel(node);
        bool learned = level > 0;
        float w = Mathf.Min(200, cell.width), h = Mathf.Min(iconSize + 24, cell.height);
        Rect hit = new Rect(cell.center.x - w / 2, cell.center.y - h / 2, w, h);
        bool hover = GUI.enabled && hit.Contains(Event.current.mousePosition);
        if (Step == Lesson.Hammer && node.id == HammerId && selectedArtisanNode != node) Guide(hit,"选中快锤 1 级。");
        if (GUI.Button(hit, GUIContent.none, GUIStyle.none)) selectedArtisanNode = node;
        bool selected = selectedArtisanNode == node;
        Rect icon = new Rect(cell.center.x - iconSize / 2, cell.center.y - iconSize / 2 - 10, iconSize, iconSize);
        DrawProductionIcon(icon, node, level);
        Rect label = new Rect(cell.x, icon.yMax, cell.width, 21);
        string caption = node.displayName;
        if (node.IsSpeed || node.branchId == ArtisanGrowth.GemCare || ArtisanGrowth.IsProcessingTalent(node))
            caption += $"  {level}/{ArtisanGrowth.SkillCap(node.id)}";
        else if (ArtisanGrowth.IsTalentBranch(node.branchId) || IsSpecialization(node)) caption += $"  Lv.{level}";
        else caption = $"{node.tier}阶  {caption}";
        GUI.Label(label, caption, learned ? partySkin.learnedLabel : partySkin.inactiveLabel);
        if (node.tree == ProductionSkillTreeType.Gathering)
        {
            int cap = ArtisanGrowth.SkillCap(node.id);
            for (int i = 0; i < cap; i++)
            {
                float x = cell.center.x - cap * 13f / 2 + i * 13f;
                PartySkin.Fill(new Rect(x, label.yMax + 7, 10, 4), level > i ? PartySkin.Teal : PartySkin.Rule, 2);
            }
        }
        if (selected || hover)
        {
            float length = Mathf.Min(cell.width - 12, selected ? 100 : 72);
            PartySkin.Fill(new Rect(cell.center.x - length / 2, label.yMax - 2, length, 2),
                selected ? PartySkin.Teal : PartySkin.Rule, 1);
        }
    }

    private void DrawArtisanDetails(Rect rect)
    {
        var node = selectedArtisanNode;
        if (node == null)
        {
            string hint = showSpecializations ? "专精升至 10 级需要工匠达到 20 级，且至少一项基础技能达到 5 阶。" : selectedProductionSkillTree switch
            {
                ProductionSkillTreeType.Forging => "每项提速可学 2 级，每级降低对应制造产能消耗 3%。点满后可学习下一项。",
                ProductionSkillTreeType.Processing => "第二行是加工衍生技能。升到几级就需要几阶加工，点击图标查看升级条件。",
                ProductionSkillTreeType.Gathering => "工匠每升 4 级可多学一级采集专长，每升 2 级可多学一级寻宝或战利品搜集。",
                _ => "点击建筑查看协建加成和学习条件。"
            };
            GUI.Label(rect, hint, partySkin.center);
            return;
        }

        int level = SkillLevel(node);
        int max = ArtisanGrowth.SkillCap(node.id);
        DrawProductionIcon(new Rect(rect.x + 16, rect.y + 8, 64, 64), node, level);
        float left = rect.x + 96, width = rect.width - 288;
        string title = node.displayName;
        int target = Mathf.Min(level + 1, max);
        var parent = ArtisanGrowth.Prerequisite(node, target);
        bool full = level >= target;
        bool locked = target > ArtisanGrowth.UnlockedCap(selectedCharacter, node.id);
        int required = ArtisanGrowth.RequiredLevel(node, target);
        title += max == 1 ? $"   {node.tier} 阶" : $"    {level}/{max}";
        string condition = $"工匠 {required} 级";
        if (IsSpecialization(node))
            condition += $"  ·  任一基础技能 {(target + 1) / 2} 阶（当前最高 {ArtisanGrowth.HighestBaseTier(selectedCharacter)} 阶）";
        else if (parent != null) condition += $"  ·  {parent.displayName}";
        if (ArtisanGrowth.IsProcessingTalent(node) && !full) title += $"    下一级 {target} 级";
        if (node.IsSpeed && node.tier > 1)
        {
            var previous = ProductionSkillTreeRegistry.FindNode(ArtisanGrowth.SpeedId(node.branchId, node.tier - 1));
            if (SkillLevel(previous) < ArtisanGrowth.LevelsPerTier) condition += $"  ·  {previous.displayName}满级";
        }
        string effect = node.IsBase ? node.branchId switch
        {
            "craftsmanship" => "精锻、凹槽升级", "gem" => "宝石合成、镶嵌", "runes" => "刻印、附魔",
            "art" => "装饰", _ => "装备制造"
        } : ArtisanGrowth.Effect(node.id, target);
        if (node.IsSpeed)
            title += $"    当前累计提速 {ArtisanGrowth.TotalSpeed(selectedCharacter, node.branchId) * 3}%";
        string detail = full ? effect : $"{effect}     需要 {condition}";
        bool hasPoint = ArtisanGrowth.Points(selectedCharacter) > 0;
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && selectedCharacter.CanWork && hasPoint && !locked && !full;
        string action = full ? (max == 1 ? "已掌握" : "已满级") : locked ? "未解锁" :
            !hasPoint ? "技能点不足" : level == 0 ? "学习  ·  1 点" : "升级  ·  1 点";
        if (Step == Lesson.Hammer && node.id == HammerId)
            Guide(new Rect(rect.xMax-164,rect.center.y-20,144,40),"花费一个技能点学习快锤。",9);
        if (partySkin.Button(new Rect(rect.xMax - 164, rect.center.y - 20, 144, 40), action, true))
            ArtisanGrowth.Train(selectedCharacter, node.id);
        GUI.enabled = enabled;
        GUI.Label(new Rect(left, rect.y + 9, width, 30), title, partySkin.heading);
        GUI.Label(new Rect(left, rect.y + 39, width, 34), detail, partySkin.body);
    }
}
