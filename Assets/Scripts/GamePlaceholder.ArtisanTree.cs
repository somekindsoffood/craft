using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private bool showSpecializations;
    private ProductionSkillTreeType selectedProductionSkillTree = ProductionSkillTreeType.Forging;
    private ProductionSkillTreeNode selectedArtisanNode;
    private Vector2 artisanScroll;
    private ProductionSkillTreeNode hoveredArtisanNode;
    // 只记录本次打开后实际改过的技能，赠送技能和以前投入的点数不动。
    private readonly Dictionary<string,(GameSkill skill,int level,int paid)> skillChanges = new();
    private GameCharacter skillOwner;
    private bool lessonTrainedBefore;
    private void BeginSkillSession()
    {
        skillChanges.Clear();
        skillOwner = selectedCraftsman;
        lessonTrainedBefore=Learning && apprentice.trained;
    }

    private bool LearnArtisanSkill(string id)
    {
        if (skillOwner != selectedCraftsman) BeginSkillSession();
        var skill = selectedCraftsman.skills.Find(s => s.id == id);
        var before = (skill, skill?.level ?? 0, skill?.trainingPoints ?? 0);
        if (!ArtisanGrowth.Train(selectedCraftsman, id)) return false;
        skillChanges.TryAdd(id, before);
        if(ShopChapter==11 && selectedCraftsman==blacksmithWorkshop.Artisan) apprentice.trained=true;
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
        if(Learning) apprentice.trained=lessonTrainedBefore;
        skillChanges.Clear();
    }

    private static bool IsSpecialization(ProductionSkillTreeNode node) =>
        node.branchId == "equipment_specialization";

    private void SelectArtisanPage(ProductionSkillTreeType tree, bool specializations = false)
    {
        selectedProductionSkillTree = tree == ProductionSkillTreeType.Processing ? ProductionSkillTreeType.Forging : tree;
        showSpecializations = specializations;
        selectedArtisanNode = null;
        artisanScroll = Vector2.zero;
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
        if (ArtisanGrowth.IsCapacity(node.id))
        {
            partySkin.CapacitySkillIcon(rect, node.id, level);
            return;
        }
        if (node.tree == ProductionSkillTreeType.Gathering)
        {
            int skill = node.id switch
            {
                ArtisanGrowth.OreWood => 0, ArtisanGrowth.Hides => 1, ArtisanGrowth.BoneBlood => 2,
                ArtisanGrowth.MagicSoul => 3, ArtisanGrowth.Treasure => 4, ArtisanGrowth.Salvage => 5,
                ArtisanGrowth.Steward => 6, ArtisanGrowth.Negotiation => 7, _ => -1
            };
            if (skill>=0) partySkin.EnterpriseIcon(rect,skill,level);
            return;
        }
        int talent = (node.branchId, node.tier) switch
        {
            ("science", 6) => 0, ("science", 7) => 1,
            ("magic", 6) => 2, ("magic", 7) => 3,
            _ => -1
        };
        if (talent >= 0)
        {
            partySkin.TalentIcon(rect, talent, learned);
            return;
        }
        Texture2D icon = null;
        int index = -1;
        if (node.tree == ProductionSkillTreeType.Processing)
        {
            int specialty = node.id switch
            {
                ArtisanGrowth.Polish => 0, ArtisanGrowth.Cutting => 1, ArtisanGrowth.Finishing => 2,
                ArtisanGrowth.RuneRank => 3, ArtisanGrowth.Affinity => 4, ArtisanGrowth.Engraving => 5,
                ArtisanGrowth.Drafting => 6, ArtisanGrowth.Focus => 7, _ => -1
            };
            if (specialty >= 0)
            {
                partySkin.WorkshopTalentIcon(rect, specialty, level);
                return;
            }
            if (ArtisanGrowth.IsProcessingTalent(node) && node.id != ArtisanGrowth.Precision)
            {
                partySkin.BonusIcon(rect, node.id, level, learned);
                return;
            }
            int tier = node.id == ArtisanGrowth.Precision ? IconRank(level, ArtisanGrowth.SkillCap(node.id)) : node.tier;
            if (node.id == ArtisanGrowth.Ingenuity)
                partySkin.IngenuityIcon(rect, level);
            else partySkin.ProcessingIcon(rect, node.branchId, tier, learned);
            return;
        }
        if (IsSpecialization(node))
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
        float left=view.x+23,right=view.xMax-23;
        StockLedger.Board(view,view.y+129,view.yMax-94);
        LedgerHeading(new Rect(view.x,view.y,view.width-245,82),AtelierIcon.Skills,"工匠技能树",
            $"{selectedCraftsman.displayName}    Lv.{selectedCraftsman.level}    {ArtisanGrowth.Progress(selectedCraftsman)}");
        Mark(Hint.Close,new Rect(right-158,view.y+22,138,39));
        if(WorkshopChoice(new Rect(right-158,view.y+22,138,39),"返回工匠"))
        {
            cityTool=CityTool.Artisan;
            return;
        }

        float tabsY=view.y+83;
        float tabWidth = Mathf.Min(160, (view.width - 300) / 3);
        int col = 0;
        void Tab(ProductionSkillTreeType tree, string label, bool spec = false)
        {
            Rect tab = new Rect(left + col++ * (tabWidth + 6), tabsY, tabWidth, 34);
            bool active = selectedProductionSkillTree == tree && showSpecializations == spec;
            if (partySkin.Button(tab, label, false, active) && !active) SelectArtisanPage(tree, spec);
        }
        foreach (var page in ProductionSkillTreeRegistry.Pages)
        {
            if (page.type == ProductionSkillTreeType.Processing) continue;
            Tab(page.type, page.type == ProductionSkillTreeType.Forging ? "锻造与加工" : page.displayName);
            if (page.type == ProductionSkillTreeType.Forging) Tab(page.type, "装备专精", true);
        }
        SkillMark(new Rect(right-192,tabsY-5,34,44),selectedCraftsman);
        GUI.Label(new Rect(right-155,tabsY,150,34),$"可用技能点   {ArtisanGrowth.Points(selectedCraftsman)}",partySkin.strong);
        Rect details=new Rect(left,view.yMax-92,right-left,80);
        Rect table=new Rect(left,view.y+134,right-left,details.y-view.y-140);
        hoveredArtisanNode = null;
        DrawArtisanBranches(PartySkin.Inset(table, 12), ProductionSkillTreeRegistry.Find(selectedProductionSkillTree));
        DrawArtisanDetails(details);
    }

    // 分组只管理展示顺序。保留每一阶原本的技能编号，配方、读档和回退仍可按阶位查找。
    private static class CraftGroups
    {
        private static ProductionSkillTreeNode Base(ProductionSkillTreeType tree, string id) =>
            ProductionSkillTreeRegistry.Find(tree).branches.Find(b => b.id == id).nodes[0];
        private static ProductionSkillTreeNode Talent(string id) => ProductionSkillTreeRegistry.FindNode(id);
        private const ProductionSkillTreeType Forge = ProductionSkillTreeType.Forging;
        private const ProductionSkillTreeType Process = ProductionSkillTreeType.Processing;

        internal static readonly (string name, ProductionSkillTreeNode[] skills)[] Gathering =
            ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Gathering).branches
                .ConvertAll(b => (b.displayName, b.nodes.ToArray())).ToArray();

        internal static readonly (string name, ProductionSkillTreeNode[] skills)[] All =
        {
            ("锻造与分解工艺", new[]
            {
                Base(Forge, "forging"), Base(Forge, "crafting"), Base(Forge, "science"), Base(Forge, "magic"),
                Talent(ArtisanGrowth.ForgeCapacity), Talent(ArtisanGrowth.Precision), Talent(ArtisanGrowth.Reinforce),
                Talent(ArtisanGrowth.Socket), Talent(ArtisanGrowth.Mana), Talent(ArtisanGrowth.Decoration)
            }),
            ("加工与宝石", new[]
            {
                Base(Process, "craftsmanship"), Base(Process, "gem"), Talent(ArtisanGrowth.ProcessingCapacity),
                Talent(ArtisanGrowth.Polish), Talent(ArtisanGrowth.Cutting), Talent(ArtisanGrowth.Finishing)
            }),
            ("魔法与装饰", new[]
            {
                Base(Process, "runes"), Base(Process, "art"), Talent(ArtisanGrowth.MagicCapacity), Talent(ArtisanGrowth.RuneRank),
                Talent(ArtisanGrowth.Affinity), Talent(ArtisanGrowth.Engraving), Talent(ArtisanGrowth.Ingenuity),
                Talent(ArtisanGrowth.Drafting), Talent(ArtisanGrowth.Focus)
            })
        };
    }

    private void DrawArtisanBranches(Rect bounds, ProductionSkillTreePage page)
    {
        const int columns = 8;
        float iconSize = Mathf.Floor(Mathf.Min(bounds.width / columns * .68f, bounds.height / 4f - 39f, 116f));
        if (!showSpecializations)
        {
            DrawMergedArtisan(bounds, iconSize, page.type == ProductionSkillTreeType.Gathering ? CraftGroups.Gathering : CraftGroups.All);
            return;
        }

        var specialty = page.branches.Find(b => b.id == "equipment_specialization");
        int rows = Mathf.CeilToInt(specialty.nodes.Count / (float)columns);
        float rowHeight = bounds.height / Mathf.Min(4, rows);
        float contentHeight = rows * rowHeight;
        bool scroll = contentHeight > bounds.height + .1f;
        float width = bounds.width - (scroll ? 20 : 0);
        artisanScroll = GUI.BeginScrollView(bounds, artisanScroll, new Rect(0, 0, width, contentHeight),
            false, scroll, GUIStyle.none, GUI.skin.verticalScrollbar);
        float cellWidth = width / columns;
        for (int i = 0; i < specialty.nodes.Count; ++i)
        {
            Rect cell = new Rect(i % columns * cellWidth, i / columns * rowHeight, cellWidth, rowHeight);
            DrawArtisanNode(cell, specialty.nodes[i], iconSize);
        }
        GUI.EndScrollView();
    }

    private void DrawMergedArtisan(Rect bounds, float iconSize, (string name, ProductionSkillTreeNode[] skills)[] groups)
    {
        const int columns = 7;
        int Rows(int count) => (count + columns - 1) / columns;
        int rows = 0;
        foreach (var group in groups) rows += Rows(group.skills.Length);
        float rowHeight = Mathf.Max(iconSize + 42, bounds.height / rows);
        float contentHeight = rows * rowHeight;
        bool scroll = contentHeight > bounds.height + .1f;
        // 两页始终预留同样的滚动条宽度，切换页面时各列对齐。
        float width = bounds.width - 20;
        artisanScroll.y = Mathf.Clamp(artisanScroll.y, 0, Mathf.Max(0, contentHeight - bounds.height));
        artisanScroll = GUI.BeginScrollView(bounds, artisanScroll, new Rect(0, 0, width, contentHeight),
            false, scroll, GUIStyle.none, GUI.skin.verticalScrollbar);
        float top = 0;
        foreach (var group in groups)
        {
            float height = rowHeight * Rows(group.skills.Length);
            if (top > 0) StockLedger.Seam(0, top, width);
            DrawArtisanGroup(new Rect(0, top, width, height), group.name, group.skills, columns, rowHeight, iconSize, bounds.height);
            top += height;
        }
        GUI.EndScrollView();
    }

    private void DrawArtisanGroup(Rect area, string label, IReadOnlyList<ProductionSkillTreeNode> nodes,
        int columns, float rowHeight, float iconSize, float viewportHeight = 0)
    {
        float labelWidth = Mathf.Clamp(area.width * .115f, 126, 170);
        float step = (area.width - labelWidth) / columns;
        float top = area.center.y - Mathf.CeilToInt(nodes.Count / (float)columns) * rowHeight * .5f;
        var heading = new Rect(area.x, area.y, labelWidth, area.height);
        if (viewportHeight > 0)
        {
            heading.yMin = Mathf.Max(area.y, artisanScroll.y);
            heading.yMax = Mathf.Min(area.yMax, artisanScroll.y + viewportHeight);
        }
        if (heading.height >= 26) GUI.Label(heading, label, partySkin.strong);
        for (int i = 0; i < nodes.Count; i++)
        {
            var cell = new Rect(area.x + labelWidth + i % columns * step, top + i / columns * rowHeight, step, rowHeight);
            DrawArtisanNode(cell, nodes[i], iconSize);
        }
    }

    // 点击始终指向下一阶，选中状态则绑定首阶。学成和撤销后从工匠身上重新读取展示图标。
    private readonly struct ArtisanSlot
    {
        internal readonly ProductionSkillTreeNode current, next;
        internal readonly int level, max;
        internal readonly string label;
        internal bool Full => level >= max;
        internal int Target => current.IsBase ? 1 : Mathf.Min(level + 1, max);

        internal ArtisanSlot(GameCharacter owner, ProductionSkillTreeNode node)
        {
            if (!node.IsBase)
            {
                current = next = node;
                level = owner.GetSkillLevel(node.id, SkillType.Production);
                max = ArtisanGrowth.SkillCap(node.id);
                label = node.displayName;
                return;
            }
            var branch = ProductionSkillTreeRegistry.Find(node.tree).branches.Find(b => b.id == node.branchId);
            label = branch.displayName;
            max = branch.nodes.Count;
            level = max;
            while (level > 0 && owner.GetSkillLevel(branch.nodes[level - 1].id, SkillType.Production) == 0) level--;
            current = branch.nodes[Mathf.Max(0, level - 1)];
            next = branch.nodes[Mathf.Min(level, max - 1)];
        }
    }

    private void DrawArtisanNode(Rect cell, ProductionSkillTreeNode node, float iconSize)
    {
        var slot = new ArtisanSlot(selectedCraftsman, node);
        bool learned = slot.level > 0;
        float w = Mathf.Min(200, cell.width), h = Mathf.Min(iconSize + 24, cell.height);
        Rect hit = new Rect(cell.center.x - w / 2, cell.center.y - h / 2, w, h);
        bool hover = GUI.enabled && hit.Contains(Event.current.mousePosition);
        if (hover) hoveredArtisanNode = node;
        if(Learning && !slot.Full && ArtisanGrowth.Points(selectedCraftsman)>0 &&
            selectedCraftsman.GetSkillLevel(slot.next.id,SkillType.Production)<ArtisanGrowth.UnlockedCap(selectedCraftsman,slot.next.id))
            Mark(Hint.Skill,hit);
        if (GUI.Button(hit, GUIContent.none, GUIStyle.none))
        {
            selectedArtisanNode = node;
            if (!slot.Full) LearnArtisanSkill(slot.next.id);
        }
        bool selected = selectedArtisanNode == node;
        Rect icon = new Rect(cell.center.x - iconSize / 2, cell.center.y - iconSize / 2 - 10, iconSize, iconSize);
        StockLedger.Slot(PartySkin.Inset(icon,-3),selected,hover,!learned);
        if(selected || hover) partySkin.Glow(icon.center,iconSize*1.38f,selected?PartySkin.Gold:PartySkin.Teal);
        var image=PartySkin.Inset(icon,5);
        DrawProductionIcon(image,slot.current,slot.level);
        Rect label=new Rect(cell.x,icon.yMax+5,cell.width,21);
        string caption = $"{slot.label}  {slot.level}/{slot.max}";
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
                ProductionSkillTreeType.Forging => $"悬浮查看条件，点击学习。工匠每升 1 级获得 {ArtisanGrowth.PointsPerLevel} 点技能点。",
                ProductionSkillTreeType.Gathering => "采集、寻宝和经营技能均为 3 级。悬浮查看效果和学习条件，点击学习。",
                _ => "悬浮查看技能效果和学习条件，点击学习。"
            };
            rect.width -= 178;
            GUI.Label(rect, hint, partySkin.center);
            return;
        }

        var slot = new ArtisanSlot(selectedCraftsman, node);
        node = slot.next;
        int level = slot.level, max = slot.max;
        DrawProductionIcon(new Rect(rect.x + 16, rect.y + 8, 64, 64), slot.current, level);
        float left = rect.x + 96, width = rect.width - 288;
        string title = $"{slot.label}    {level}/{max}";
        if (node.IsBase && level > 0) title += $"    {slot.current.displayName}";
        int target = slot.Target;
        var parent = ArtisanGrowth.Prerequisite(node, target);
        bool full = slot.Full;
        bool locked = target > ArtisanGrowth.UnlockedCap(selectedCraftsman, node.id);
        int required = ArtisanGrowth.RequiredLevel(node, target);
        string condition = $"工匠 {required} 级";
        if (IsSpecialization(node))
            condition += $"  ·  任一基础技能 {(target + 1) / 2} 阶（当前最高 {ArtisanGrowth.HighestBaseTier(selectedCraftsman)} 阶）";
        else if (parent != null) condition += $"  ·  {parent.displayName}";
        if (!full && node.IsBase) title += $"    →    {node.displayName}";
        if (!full && (ArtisanGrowth.IsProcessingTalent(node) || ArtisanGrowth.IsCapacity(node.id)))
            title += $"    下一级 {target} 级";
        string effect = node.IsBase ? node.branchId switch
        {
            "craftsmanship" => "精锻、凹槽升级", "gem" => "宝石合成、镶嵌", "runes" => "刻印、附魔",
            "art" => "装饰", _ => "装备制造"
        } : ArtisanGrowth.Effect(node.id, target);
        if (!full && ArtisanGrowth.IsCapacity(node.id))
            effect = $"每回合{node.displayName}  +{level * ArtisanGrowth.CapacityPerRank} → +{target * ArtisanGrowth.CapacityPerRank} 点";
        string detail = full ? effect : $"{effect}     需要 {condition}";
        bool hasPoint = ArtisanGrowth.Points(selectedCraftsman) > 0;
        if (hoveredArtisanNode != null)
        {
            string action = full ? "已满级" : locked ? "尚未满足学习条件" :
                !selectedCraftsman.CanWork ? "工匠暂时无法学习" : !hasPoint ? "技能点不足" :
                level == 0 ? "点击学习  ·  1 点" : "点击升级  ·  1 点";
            string preview = node.id==ArtisanGrowth.Ingenuity && level==0
                ? "当前 · "+ArtisanGrowth.Effect(node.id,0)+"\n学习后 · "+effect : effect;
            craftTip = title + "\n" + preview + (full ? "" : "\n需要 " + condition) + "\n" + action;
        }
        GUI.Label(new Rect(left, rect.y + 9, width, 30), title, partySkin.heading);
        GUI.Label(new Rect(left, rect.y + 39, width, 34), detail, partySkin.body);
    }
}
