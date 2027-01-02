using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private int equipmentSlotIndex = -1;
    private Vector2 equipmentPickerScroll;
    private readonly List<InventoryItem> equipmentSelection = new();
    private string equipmentNotice;
    private int quickMinArmament, quickMaxArmament = 200;
    private bool quickHighFirst = true;
    private bool choosingArmament;

    private void ApplyQuickEquip(PlayerTeam team, TeamMember member, int? index)
    {
        int count = playerTeams.QuickEquip(team, member, index, quickMinArmament, quickMaxArmament, quickHighFirst);
        if (count == 0)
        {
            string reason = !playerTeams.AtBase(team) ? "请先返回基地。" :
                member.Unit == null ? "没有符合条件的空栏或可升级的装备。" : "已配满或背包中没有符合条件的装备。";
            if (equipmentSlotIndex >= 0) equipmentNotice = reason;
            else teamNotice = reason;
            return;
        }
        CloseEquipmentPicker();
        teamNotice = $"{member.Name}  ·  已{(member.Unit == null ? "穿戴" : "配发")} {count} 件装备";
    }

    private bool DrawQuickEquip(Rect area, PlayerTeam team, TeamMember member, int? index)
    {
        if (choosingArmament && index.HasValue == (equipmentSlotIndex >= 0))
        {
            DrawArmamentRange(area);
            return false;
        }

        bool home = playerTeams.AtBase(team);
        var range = new Rect(area.x, area.y, area.width - 108, area.height);
        if (EquipmentAction(range, 2, "设置单件装备对本栏的武装度贡献范围", $"{quickMinArmament}–{quickMaxArmament}%"))
            choosingArmament = true;
        if (EquipmentAction(new Rect(area.xMax - 102, area.y, 44, area.height), quickHighFirst ? 0 : 1,
            quickHighFirst ? "优先高品质 · 点击切换为低品质优先" : "优先低品质 · 点击切换为高品质优先"))
        {
            quickHighFirst = !quickHighFirst;
            equipmentNotice = null;
        }
        var spot = new Rect(area.xMax - 52, area.y - 2, 52, area.height + 4);
        if(!index.HasValue) Mark(Hint.Equip,spot);
        bool clicked = EquipmentAction(spot, 3, !home ? "回到基地后可一键装备" :
            index.HasValue ? "本栏一键装备" : "一键装备当前成员的所有栏位 · 右键装备格可单独配装", available: home);
        if (clicked) ApplyQuickEquip(team, member, index);
        return clicked;
    }

    internal static void AddEquipmentEffectSamples(InventorySystem warehouse)
    {
        string[] runes =
        {
            "rune_battle_attack", "rune_battle_eff", "rune_destruction_counter",
            "rune_destruction_break", "rune_battle_thor", "rune_destruction_doom",
            "rune_destruction_attack"
        };
        var usedGems = new HashSet<string>();
        void Add(string id, EquipmentQuality quality = EquipmentQuality.Qualified,
            int gemPower = 0, int runeCount = 0, DecorationStyle style = null, string gemId = "gem_6",
            string[] inscriptions = null)
        {
            if (inscriptions != null) runeCount = inscriptions.Length;
            var gear = EquipmentRegistry.Find(id).CreateInstance();
            gear.SetQuality(quality);
            // 组合样本同时展示两种剩余次数，单层对照仍使用相同起点。
            gear.processingPoints = style != null && gemPower > 0 ? style.rank - 1 : EquipmentProcessingRules.DefaultProcessingPoints;
            gear.decorationPoints = style != null && runeCount > 0 ? Mathf.Min(5, style.rank) : 0;
            if (style != null && gemPower == 0 && runeCount == 0) gear.processingPoints = 0;
            gear.SetDecorationStyle(style);
            gear.socketCount = 0;
            if (gemPower > 0)
            {
                var gem = GemRegistry.CreateInstance(gemId, new GemAttributes
                    { quality = gemPower, luster = gemPower, pattern = gemPower });
                usedGems.Add(gem.definitionId);
                gear.socketCount = gem.rank;
                gear.socketedGems.Add(gem);
                gear.socketedCount = gear.GetUsedSocketCount();
            }
            if (runeCount > 0)
            {
                gear.magicCapacity = EquipmentProcessingRules.MaxMagicValue;
                for (int i = 0; i < System.Math.Min(runeCount,gear.runeSlotCount); i++)
                    if (!RuneSocketSystem.TrySocketRuneDirect(gear, RuneRegistry.Find((inscriptions ?? runes)[i]).CreateInstance(), out var error))
                        throw new System.InvalidOperationException(error);
            }
            if (!warehouse.AddItemToEnd(gear.ToInventoryItem()))
                throw new System.InvalidOperationException($"装备特效样本入库失败：{gear.displayName}");
        }

        warehouse.EnsureFreeSlots(28 + 2 * DecorationRegistry.Styles.Count);
        // 单层对照使用相同底图，包含三种无品质光的装备。
        for (var quality = EquipmentQuality.Damaged; quality <= EquipmentQuality.Holy; quality++)
            Add("doc_sword_04", quality);
        foreach (int power in new[] { 10, 100, 200, 300 }) Add("doc_armor_315", gemPower: power);
        foreach (int count in new[] { 1, 2, 4, 7 }) Add("doc_armor_322", runeCount: count);

        // 六种双层、四种三层和一种四层组合。
        var human = DecorationRegistry.Find("deco_human_7");
        var elf = DecorationRegistry.Find("deco_elf_7");
        var dwarf = DecorationRegistry.Find("deco_dwarf_7");
        Add("doc_sword_03", EquipmentQuality.Fine, gemPower: 260, gemId: "gem_1");
        Add("doc_sword_05", EquipmentQuality.Excellent, inscriptions: new[]
            { "rune_battle_attack", "rune_guardian_guard", "rune_battle_fang", "rune_life_shield" });
        Add("doc_armor_321", EquipmentQuality.Epic, style: dwarf);
        Add("doc_armor_317", gemPower: 240, gemId: "gem_11", inscriptions: new[]
            { "rune_destruction_counter", "rune_curse_enemy_morale", "rune_arcane_faceless", "rune_life_shield" });
        Add("doc_sword_07", gemPower: 270, style: elf, gemId: "gem_16");
        var cheapest = RuneRegistry.Definitions.OrderBy(r => r.magic).ToArray();
        Add("doc_armor_322", style: human, inscriptions: cheapest.GroupBy(r => r.origin).Select(g => g.First().id).ToArray());
        Add("doc_sword_06", EquipmentQuality.Legendary, 280, gemId: "gem_21", inscriptions: new[]
            { "rune_guardian_guard", "rune_guardian_bridge", "rune_life_deer", "rune_life_shield" });
        Add("doc_armor_321", EquipmentQuality.Mythic, 300, style: human, gemId: "gem_26");
        Add("doc_sword_07", EquipmentQuality.Holy, style: elf,
            inscriptions: cheapest.GroupBy(r => r.runeType).Select(g => g.First().id).ToArray());
        Add("doc_armor_322", gemPower: 300, runeCount: 7, style: dwarf, gemId: "gem_31");
        Add("doc_sword_07", EquipmentQuality.Holy, 300, 7, human, "gem_5");

        // 每个装饰各有一件纯边框和一件叠加样品。同一对使用相同底图，覆盖背包的装备类型筛选。
        var categories = EquipmentSpecializationRules.Definitions.Where(d => d.category != "剑" && d.category != "盾牌").ToArray();
        var remainingGems = GemRegistry.Definitions.Where(g => !usedGems.Contains(g.id)).ToArray();
        // 按每组共鸣的最低触发数挑选。起源样品优先混搭不同类型，避免同数量的类型共鸣抢占角标。
        var groups = RuneResonanceRules.Levels.Where(l => !l.Special).GroupBy(l => l.IconIndex).Select(g =>
        {
            var candidates = cheapest.Where(r => g.Key == (int)r.runeType || g.Key == ManaShard.OriginAffinity(r.origin));
            return candidates.GroupBy(r => r.runeType).Select(t => t.First()).Union(candidates)
                .Take(g.Min(l => l.requiredCount)).Select(r => r.id).ToArray();
        }).ToArray();
        foreach (bool combined in new[] { false, true })
        {
            int index = 0;
            foreach (var style in DecorationRegistry.Styles)
            {
                int tier = style.rank;
                var category = categories[index % categories.Length].category;
                var group = index > 0 && index <= groups.Length ? groups[index - 1] : null;
                int minRank = (group?.Length ?? tier) - 1;
                var gear = EquipmentRegistry.Definitions.Where(d => d.category == category)
                    .OrderBy(d => Mathf.Abs(d.rank - Mathf.Max(tier, minRank))).First();
                if (!combined) Add(gear.id, style: style);
                else
                {
                    string gem = index < remainingGems.Length ? remainingGems[index].id : "gem_1";
                    Add(gear.id, EquipmentQuality.Fine + tier - 1, 60 + 34 * tier, tier, style, gem, group);
                }
                index++;
            }
        }
    }

    private static EquipmentDefinition SlotDefinition(UnitEquipmentSlot slot, int rank)
    {
        foreach (EquipmentDefinition definition in EquipmentRegistry.Definitions)
        {
            if ((rank == 0 || definition.rank == rank) && definition.type == slot.type &&
                (slot.allowedNames == null || slot.allowedNames.Count == 0 || slot.allowedNames.Contains(definition.category)))
                return definition;
        }
        return null;
    }

    private void CloseEquipmentPicker()
    {
        choosingArmament = false;
        equipmentSlotIndex = -1;
        equipmentPickerScroll = Vector2.zero;
        equipmentSelection.Clear();
        equipmentNotice = null;
    }

    private void DrawMemberEquipment(Rect area, Rect header, TeamMember member, bool inline = false)
    {
        GameUnit unit = member.Unit;
        var slots = unit?.equipmentSlots ?? member.Character.equipmentSlots;
        float total = unit?.TotalArmamentPercent ?? member.Character.TotalArmamentPercent;
        if (!inline) PartySkin.Fill(new Rect(area.x - 7f, area.y, 1f, area.height), PartySkin.Rule);
        header.y += (header.height - 32f) * .5f;
        header.height = 32f;
        GUI.DrawTexture(new Rect(header.x, header.y, 32f, 32f), GetBlacksmithProgressRing(total / 100f));
        GUI.DrawTexture(new Rect(header.x + 6f, header.y + 6f, 20f, 20f),
            GetEquipmentIcon(EquipmentRegistry.Find("doc_armor_309")), ScaleMode.ScaleToFit);
        GUI.Label(new Rect(header.x + 36f, header.y, 130f, 32f),
            $"总武装度 {total:0.#}%", memberHeadingStyle);

        if (slots.Count == 0)
        {
            GUI.Label(area, "暂无装备栏", partySkin.strong);
            return;
        }
        PlayerTeam owner = inspectLower ? lowerTeam : upperTeam;
        Rect controls = new Rect(header.xMax - 300, header.y - 3, 300, 38);
        DrawQuickEquip(controls, owner, member, null);
        string help = unit == null ? "右键单栏装备" : "配发后不可卸下";
        // 按实际行列分配空间，空栏和士兵装备预留底部说明。
        int columnsPerRow = slots.Count == 4 ? 2 : 3;
        int rows = Mathf.CeilToInt(slots.Count / (float)columnsPerRow);
        float width = Mathf.Min(area.width / columnsPerRow, 194f);
        float height = Mathf.Min(width + 12f, area.height / rows);
        float top = area.center.y - height * rows / 2f;
        for (int i = 0; i < slots.Count; i++)
        {
            var slot = slots[i];
            int row = i / columnsPerRow;
            int columns = Mathf.Min(columnsPerRow, slots.Count - row * columnsPerRow);
            float left = area.center.x - columns * width / 2f;
            Rect cell = new Rect(left + (i % columnsPerRow) * width + 2f, top + row * height,
                width - 4f, height - 4f);
            bool hover = GUI.enabled && cell.Contains(Event.current.mousePosition);
            if (hover && playerTeams.AtBase(owner))
            {
                help = unit == null ? "右键一键装备" : $"右键补齐 · 缺{slot.Remaining(unit.formationCount)}";
                if (Event.current.type == EventType.MouseDown && Event.current.button == 1)
                {
                    Event.current.Use();
                    ApplyQuickEquip(owner, member, i);
                }
            }
            var item = slot.equippedItem;
            if (hover) hoveredEquipment = item;
            var definition = item == null ? SlotDefinition(slot, 1) ?? SlotDefinition(slot, 0) : EquipmentRegistry.Find(item.definitionId);
            bool hasCaption = unit != null || item == null || item.isBroken;
            float space=hasCaption ? InventorySystem.SlotGrid.CaptionHeight : 0;
            float size=Mathf.Min(cell.width,cell.height-space);
            var art=AtCenter(cell.center-Vector2.up*(space*.5f),size,size);
            StockLedger.Slot(art,hover:hover,empty:item==null);
            if (item != null) partySkin.DrawQuality(art,item);
            var icon = PartySkin.Inset(art, PartySkin.EquipmentPadding(art)+2);
            Color old = GUI.color;
            if (slot.equippedQuantity == 0 && !hover) GUI.color = new Color(1f, 1f, 1f, 0.64f);
            GUI.DrawTexture(icon,
                GetEquipmentIcon(definition), ScaleMode.ScaleToFit, true);
            GUI.color = old;
            if (item?.isBroken == true)
            {
                PartySkin.Fill(art, new Color32(58, 35, 25, 102), 5);
                Rect warning = new Rect(art.x+3,art.yMax,art.width-6,21);
                PartySkin.Fill(warning, new Color32(143, 56, 38, 240), 4);
                GUI.Label(warning, "已损坏", partySkin.onJade);
            }
            else if (item != null) partySkin.DrawEquipmentOverlay(art,item,false,GetItemIcon);
            if (hasCaption && item?.isBroken != true)
            {
                string caption = unit == null ? definition?.category ?? slot.TypeLabel :
                    $"{definition?.category ?? slot.TypeLabel}  {slot.armamentPercent:0.#}%";
                GUI.Label(new Rect(cell.x,art.yMax+1,cell.width,20),caption,partySkin.caption);
            }
            if (Step == Lesson.Equip && member.Character?.id == CaptainId && i < 3 && !Kit(item))
                Guide(cell,"点击雷恩的装备栏，选择对应装备。",8);
            if (GUI.Button(cell, GUIContent.none, GUIStyle.none))
            {
                CloseEquipmentPicker();
                equipmentSlotIndex = i;
            }
        }
        if (!inline && header.width >= 600)
            GUI.Label(new Rect(header.x + 164, header.y, controls.x - header.x - 168, header.height), help, partySkin.caption);
    }

    private static string GearGems(EquipmentItem equipment)
    {
        if (equipment.socketedGems == null || equipment.socketedGems.Count == 0) return "";
        return "  宝石技能 " + string.Join("、", equipment.GemSkills.ConvertAll(s => s.Ability.art.ToString()));
    }

    private void DrawEquipmentPicker(Rect view)
    {
        TeamMember member = InspectedMember;
        PlayerTeam team = inspectLower ? lowerTeam : upperTeam;
        var slots = member.Unit?.equipmentSlots ?? member.Character?.equipmentSlots;
        if (team == null || !member.BelongsTo(team) || slots == null || equipmentSlotIndex >= slots.Count)
        {
            CloseEquipmentPicker();
            return;
        }

        InventorySystem inventory = team.Bag;
        UnitEquipmentSlot slot = slots[equipmentSlotIndex];
        GameUnit unit = member.Unit;
        bool issuing = unit != null;
        int remaining = issuing ? slot.Remaining(unit.formationCount) : 1;
        bool locked = team.encounter != null;
        bool broken = !issuing && slot.equippedItem?.isBroken == true;
        Rect panel = new Rect(view.center.x - 385f, view.center.y - 264f, 770f, 528f);
        GUI.DrawTexture(view, settingsOverlayTexture);
        StockLedger.Board(panel,panel.y+92,panel.yMax-106);
        if (WorkshopCards.CloseButton(new Rect(panel.xMax-81,panel.y+10,46,46)))
        {
            CloseEquipmentPicker();
            return;
        }

        float left = panel.x + 35f;
        GUI.Label(new Rect(left, panel.y + 14f, panel.width - 158f, 32f),
            $"{member.Name}   /   {slot.CategoryLabel}", partySkin.heading);
        string detail = issuing
            ? $"{slot.minRank}–{slot.maxRank}阶   品质不限   已配发 {slot.equippedQuantity}/{unit.formationCount}   还可配发 {remaining} 件\n" +
              $"{slot.rank}阶{EquipmentQualityRules.Label(slot.fullArmamentQuality)}贡献 100%，位阶和品质每差一级各增减 {EquipmentQualityRules.ArmamentStep} 个百分点"
            : slot.equippedItem == null ? "当前为空，选择符合职业要求的装备。" :
            broken ? $"已损坏  {slot.equippedItem.DecoratedName}   {slot.equippedItem.rank}阶  {slot.equippedItem.QualityLabel}    所有加成已停用\n" +
                $"回基地即时修复需 {slot.equippedItem.RepairCost:N0} 金币，持有 {gold:N0} 金币。" :
              $"已穿戴  {slot.equippedItem.DecoratedName}   {slot.equippedItem.rank}阶  {slot.equippedItem.QualityLabel}{GearGems(slot.equippedItem)}    " +
              string.Join("   ", slot.equippedItem.HeroStats.FormatParts());
        GUI.Label(new Rect(left, panel.y + 52f, panel.width - 48f, 42f), detail, partySkin.hint);

        var warehouse = playerTeams.EquipmentWarehouse(team);
        var candidates = playerTeams.EquipmentStock(team);
        candidates.RemoveAll(entry => !slot.Accepts(entry.equipment));
        if (Step == Lesson.Equip) candidates.RemoveAll(entry => !Kit(entry.equipment));
        equipmentSelection.RemoveAll(entry => !candidates.Contains(entry));
        if (equipmentSelection.Count > remaining) equipmentSelection.Clear();
        Rect viewport = new Rect(left, panel.y + 98f, panel.width - 70f, 318f);
        if (candidates.Count == 0 || remaining == 0)
            GUI.Label(viewport, remaining == 0 ? "此栏已配满" : "背包中暂无符合要求的装备", partySkin.strong);
        else
        {
            Rect content = new Rect(0f, 0f, viewport.width - 20f, candidates.Count * 68f);
            bool overList = GUI.enabled && viewport.Contains(Event.current.mousePosition);
            if (Step == Lesson.Equip && equipmentSelection.Count == 0)
            {
                int target = candidates.FindIndex(c => Kit(c.equipment));
                if (target >= 0) Guide(new Rect(viewport.x+4,viewport.y+target*68+3-equipmentPickerScroll.y,content.width-8,62),
                    "选择刚精锻的" + candidates[target].equipment.displayName + "。",10);
            }
            equipmentPickerScroll = GUI.BeginScrollView(viewport, equipmentPickerScroll, content);
            for (int i = 0; i < candidates.Count; i++)
            {
                InventoryItem entry = candidates[i];
                EquipmentItem equipment = entry.equipment;
                Rect row = new Rect(4f, i * 68f + 3f, content.width - 8f, 62f);
                bool selected = equipmentSelection.Contains(entry);
                bool hover = overList && row.Contains(Event.current.mousePosition);
                DrawChoiceBackground(row,false,hover);
                if (hover)
                {
                    hoveredEquipment = equipment;
                    comparisonEquipment = issuing ? null : slot.equippedItem;
                }
                Rect picture = new Rect(row.x + 4f, row.y + 2f, 58f, 58f);
                inventory.DrawEquipmentSlot(partySkin, picture, equipment);
                if(selected) StockLedger.Focus(picture);
                bool stored = warehouse?.ContainsItem(entry) == true;
                string listed = equipment.isLocked ? "   已上锁" : "";
                string contribution = issuing ? $"    武装贡献 {slot.Contribution(equipment):0}%" : "";
                GUI.Label(new Rect(row.x + 68f, row.y + 4f, row.width - 150f, 24f),
                    $"{equipment.DecoratedName}    {equipment.rank}阶   {equipment.QualityLabel}{contribution}{listed}{(issuing ? "" : GearGems(equipment))}", partySkin.body);
                GUI.Label(new Rect(row.x + 68f, row.y + 28f, row.width - 154f, 32f),
                    string.Join("   ", (issuing ? equipment.CombatStats : equipment.HeroStats).FormatParts()), partySkin.hint);
                GUI.Label(new Rect(row.xMax - 86f, row.y, 80f, row.height),
                    selected ? "已选" : stored ? "基地仓库" : team.IsBase ? "选择" : "随队背包", partySkin.caption);
                if (GUI.Button(row, GUIContent.none, GUIStyle.none))
                {
                    equipmentNotice = null;
                    if (selected) equipmentSelection.Remove(entry);
                    else
                    {
                        if (!issuing) equipmentSelection.Clear();
                        if (equipmentSelection.Count < remaining) equipmentSelection.Add(entry);
                    }
                }
            }
            GUI.EndScrollView();
        }

        float bottom = panel.yMax - 60f;
        float preview = slot.equippedArmamentTotal;
        foreach (var item in equipmentSelection) preview += slot.Contribution(item.equipment);
        string hint = issuing
            ? $"配发后不可卸下    本栏武装度 {slot.armamentPercent:0.#}% → {preview / Mathf.Max(1, unit.formationCount):0.#}%"
            : broken ? "直接替换将销毁损坏装备及其宝石、符文，无法取回。" : "换装时旧装备返回新装备的来源，卸下时放入背包。";
        GUI.Label(new Rect(left, bottom - 43f, panel.width - 48f, 40f),
            locked ? "交战中，暂时无法调整装备。" : equipmentNotice ?? hint, partySkin.body);
        if (locked) return;
        if (broken)
        {
            bool atBase = playerTeams.AtBase(team);
            bool canPay = gold >= slot.equippedItem.RepairCost;
            bool previous = GUI.enabled;
            GUI.enabled = previous && atBase && canPay;
            bool repair = partySkin.Button(new Rect(left, bottom, 194f, 36f),
                !atBase ? "回基地修复" : !canPay ? "修复金币不足" : $"修复  {slot.equippedItem.RepairCost:N0} 金币", true);
            GUI.enabled = previous;
            if (repair && playerTeams.TryRepairEquipment(team, member.Character, equipmentSlotIndex, ref gold))
            {
                CloseEquipmentPicker();
                return;
            }
        }
        else if (!issuing && slot.equippedItem != null &&
            partySkin.Button(new Rect(left, bottom, 118f, 36f), "卸下"))
        {
            if (inventory.TryChangeHeroEquipment(member.Character, equipmentSlotIndex, null))
                CloseEquipmentPicker();
            else equipmentNotice = "背包空间不足，无法卸下。";
            return;
        }
        if (!broken && DrawQuickEquip(new Rect(panel.x + 194, bottom, 330, 36), team, member, equipmentSlotIndex))
            return;
        if (issuing && partySkin.Button(new Rect(left, bottom, 118f, 36f), "清空选择"))
            equipmentSelection.Clear();
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && equipmentSelection.Count > 0;
        if (Step == Lesson.Equip && equipmentSelection.Count > 0)
            Guide(new Rect(panel.xMax-215,bottom,180,36),"确认穿戴。",12);
        bool confirm = partySkin.Button(new Rect(panel.xMax - 215f, bottom, 180f, 36f),
            issuing ? $"确认配发 {equipmentSelection.Count} 件" : slot.equippedItem == null ? "确认穿戴" : broken ? "替换并销毁旧装备" : "确认替换", true);
        GUI.enabled = enabled;
        if (confirm)
        {
            bool changed = playerTeams.EquipFromStock(team, member, equipmentSlotIndex, equipmentSelection);
            if (changed)
            {
                CloseEquipmentPicker();
            }
            else equipmentNotice = "装备或编队人数已变化，请重新选择。";
        }
    }
}
