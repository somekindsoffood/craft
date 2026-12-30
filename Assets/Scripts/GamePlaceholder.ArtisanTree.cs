using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private bool showSpecializations;
    private ProductionSkillTreeType selectedProductionSkillTree = ProductionSkillTreeType.Forging;
    private ProductionSkillTreeNode selectedArtisanNode;
    private Vector2 artisanScroll;
    private bool revealArtisanSelection;
    private ProductionSkillTreeNode hoveredArtisanNode;
    // 只记录本次打开后实际改过的技能，赠送技能和以前投入的点数不动。
    private readonly Dictionary<string,(GameSkill skill,int level,int paid)> skillChanges = new();
    private GameCharacter skillOwner;
    private void BeginSkillSession()
    {
        skillChanges.Clear();
        skillOwner = selectedCraftsman;
    }

    private bool LearnArtisanSkill(string id)
    {
        if (skillOwner != selectedCraftsman) BeginSkillSession();
        var skill = selectedCraftsman.skills.Find(s => s.id == id);
        var before = (skill, skill?.level ?? 0, skill?.trainingPoints ?? 0);
        if (!ArtisanGrowth.Train(selectedCraftsman, id)) return false;
        skillChanges.TryAdd(id, before);
        return true;
    }

    private void UndoArtisanSkills()
    {
        if (selectedCraftsman != skillOwner) return;
        foreach (var change in skillChanges)
        {
            var (skill, level, paid) = change.Value;
            if (skill == null) skillOwner.skills.RemoveAll(s => s.id == change.Key);
            else { skill.level = level; skill.trainingPoints = paid; }
        }
        skillChanges.Clear();
    }

    private static bool IsSpecialization(ProductionSkillTreeNode node) =>
        node.branchId == "equipment_specialization";

    private void SelectArtisanPage(ProductionSkillTreeType tree, bool specializations = false)
    {
        selectedProductionSkillTree = tree;
        showSpecializations = specializations;
        selectedArtisanNode = null;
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
        if (node.tree == ProductionSkillTreeType.Processing)
        {
            if (ArtisanGrowth.IsProcessingTalent(node) && node.id != ArtisanGrowth.Precision)
            {
                partySkin.BonusIcon(rect, node.id, level, learned);
                return;
            }
            int tier = node.id == ArtisanGrowth.Precision ? IconRank(level, ArtisanGrowth.SkillCap(node.id)) : node.tier;
            if (node.id == ArtisanGrowth.Ingenuity)
                partySkin.ProcessingIcon(rect, "art", 1+2*level, learned);
            else partySkin.ProcessingIcon(rect, node.branchId, tier, learned);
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
            $"{selectedCraftsman.displayName}    Lv.{selectedCraftsman.level}    {ArtisanGrowth.Progress(selectedCraftsman)}",
            partySkin.subtitle);
        if (partySkin.Button(new Rect(right - 136, header.center.y - 18, 136, 36), "返回工匠", true))
        {
            cityTool=CityTool.Artisan;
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
        SkillMark(new Rect(right-153,tabsY+6,22,22),selectedCraftsman);
        GUI.Label(new Rect(right - 132, tabsY, 132, 34), $"可用技能点   {ArtisanGrowth.Points(selectedCraftsman)}", partySkin.bright);

        Rect details = new Rect(left, view.yMax - 91, right - left, 80);
        Rect table = new Rect(left, tabsY + 42, right - left, details.y - tabsY - 50);
        partySkin.Panel(table);
        if (selectedProductionSkillTree == ProductionSkillTreeType.Construction)
            partySkin.Landscape(table, .16f, new Rect(0, 0, 1, 1));
        partySkin.Panel(details);
        hoveredArtisanNode = null;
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
                float link = gap + 6f;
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

    private int SkillLevel(ProductionSkillTreeNode node) =>
        selectedCraftsman.GetSkillLevel(node.id, SkillType.Production);

    private void DrawArtisanNode(Rect cell, ProductionSkillTreeNode node, float iconSize)
    {
        int level = SkillLevel(node);
        bool learned = level > 0;
        float w = Mathf.Min(200, cell.width), h = Mathf.Min(iconSize + 24, cell.height);
        Rect hit = new Rect(cell.center.x - w / 2, cell.center.y - h / 2, w, h);
        bool hover = GUI.enabled && hit.Contains(Event.current.mousePosition);
        if (hover) hoveredArtisanNode = node;
        if (GUI.Button(hit, GUIContent.none, GUIStyle.none))
        {
            selectedArtisanNode = node;
            LearnArtisanSkill(node.id);
        }
        bool selected = selectedArtisanNode == node;
        Rect icon = new Rect(cell.center.x - iconSize / 2, cell.center.y - iconSize / 2 - 10, iconSize, iconSize);
        if (selected || hover)
            partySkin.Glow(icon.center, iconSize * 1.45f, selected ? PartySkin.Gold : PartySkin.Teal);
        DrawProductionIcon(icon, node, level);
        Rect label = new Rect(cell.x, icon.yMax, cell.width, 21);
        string caption = node.displayName;
        if (IsSpecialization(node) || ArtisanGrowth.IsTalentBranch(node.branchId))
            caption += $"  {level}/{ArtisanGrowth.SkillCap(node.id)}";
        else caption = $"{node.tier}阶  {caption}";
        GUI.Label(label, caption, learned ? partySkin.learnedLabel : partySkin.inactiveLabel);
    }

    private void DrawArtisanDetails(Rect rect)
    {
        bool active = GUI.enabled;
        GUI.enabled = active && skillOwner == selectedCraftsman && skillChanges.Count > 0;
        var undo = new Rect(rect.xMax - 164, rect.center.y - 20, 144, 40);
        if (partySkin.Button(undo, "回退本次学习", true)) UndoArtisanSkills();
        if (GUI.enabled && undo.Contains(Event.current.mousePosition))
            craftTip = "回退本次学习\n撤销本次打开技能树后所有页面的学习和升级，返还所用技能点。";
        GUI.enabled = active;
        var node = hoveredArtisanNode ?? selectedArtisanNode;
        if (node == null)
        {
            string hint = showSpecializations ? "每类专精共 3 级，逐级提高该类各阶装备的制造品质。" : selectedProductionSkillTree switch
            {
                ProductionSkillTreeType.Forging => $"悬浮查看条件，点击学习。工匠每升 1 级获得 {ArtisanGrowth.PointsPerLevel} 点技能点，三组工艺的日产能各增加 {ArtisanGrowth.CapacityPerLevel} 点。",
                ProductionSkillTreeType.Processing => "第二行是加工衍生技能。升到几级就需要几阶加工，悬浮查看条件，点击学习。",
                ProductionSkillTreeType.Gathering => "采集专长每级增加 5% 产量，工匠每两级可学一级。寻宝与战利品搜集每级可学一级。",
                _ => "悬浮查看协建加成和学习条件，点击学习。"
            };
            rect.width -= 178;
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
        bool locked = target > ArtisanGrowth.UnlockedCap(selectedCraftsman, node.id);
        int required = ArtisanGrowth.RequiredLevel(node, target);
        title += max == 1 ? $"   {node.tier} 阶" : $"    {level}/{max}";
        string condition = $"工匠 {required} 级";
        if (IsSpecialization(node))
            condition += $"  ·  任一基础技能 {(target + 1) / 2} 阶（当前最高 {ArtisanGrowth.HighestBaseTier(selectedCraftsman)} 阶）";
        else if (parent != null) condition += $"  ·  {parent.displayName}";
        if (ArtisanGrowth.IsProcessingTalent(node) && !full) title += $"    下一级 {target} 级";
        string effect = node.IsBase ? node.branchId switch
        {
            "craftsmanship" => "精锻、凹槽升级", "gem" => "宝石合成、镶嵌", "runes" => "刻印、附魔",
            "art" => "装饰", _ => "装备制造"
        } : ArtisanGrowth.Effect(node.id, target);
        string detail = full ? effect : $"{effect}     需要 {condition}";
        bool hasPoint = ArtisanGrowth.Points(selectedCraftsman) > 0;
        if (hoveredArtisanNode != null)
        {
            string action = full ? (max == 1 ? "已掌握" : "已满级") : locked ? "尚未满足学习条件" :
                !selectedCraftsman.CanWork ? "工匠暂时无法学习" : !hasPoint ? "技能点不足" :
                level == 0 ? "点击学习  ·  1 点" : "点击升级  ·  1 点";
            craftTip = title + "\n" + effect + (full ? "" : "\n需要 " + condition) + "\n" + action;
        }
        GUI.Label(new Rect(left, rect.y + 9, width, 30), title, partySkin.heading);
        GUI.Label(new Rect(left, rect.y + 39, width, 34), detail, partySkin.body);
    }
}
