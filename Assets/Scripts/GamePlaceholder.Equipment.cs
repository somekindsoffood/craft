using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private int equipmentSlotIndex = -1;
    private Vector2 equipmentPickerScroll;
    private readonly List<InventoryItem> equipmentSelection = new();
    private string equipmentNotice;
    private int quickMaxRank = EquipmentQualityRules.MaxRank;
    private bool quickHighFirst = true;
    private bool choosingQuickRank;

    private void ApplyQuickEquip(PlayerTeam team, TeamMember member, int? index)
    {
        int count = playerTeams.QuickEquip(team, member, index, quickMaxRank, quickHighFirst);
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
        if (choosingQuickRank && index.HasValue == (equipmentSlotIndex >= 0))
        {
            GUI.Label(new Rect(area.x, area.y, 68, area.height), "最高位阶", partySkin.caption);
            float step = (area.width - 68) / EquipmentQualityRules.MaxRank;
            for (int rank = EquipmentQualityRules.MinRank; rank <= EquipmentQualityRules.MaxRank; rank++)
            {
                Rect option = new Rect(area.x + 68 + (rank - 1) * step, area.y, step - 2, area.height);
                if (!partySkin.Button(option, rank.ToString(), rank == quickMaxRank)) continue;
                quickMaxRank = rank;
                choosingQuickRank = false;
                equipmentNotice = null;
            }
            if (GUI.enabled && Event.current.type == EventType.MouseDown && !area.Contains(Event.current.mousePosition))
                choosingQuickRank = false;
            return false;
        }
        if (partySkin.Button(new Rect(area.x, area.y, 90, area.height), $"最高 {quickMaxRank} 阶"))
            choosingQuickRank = true;
        if (partySkin.Button(new Rect(area.x + 96, area.y, 92, area.height), quickHighFirst ? "从高到低" : "从低到高"))
        {
            quickHighFirst = !quickHighFirst;
            equipmentNotice = null;
        }
        bool enabled = GUI.enabled;
        bool atBase = playerTeams.AtBase(team);
        GUI.enabled = enabled && atBase;
        bool clicked = partySkin.Button(new Rect(area.x + 194, area.y, area.width - 194, area.height),
            !atBase ? "回基地配装" : index.HasValue ? "本栏一键装备" : "一键装备", true);
        GUI.enabled = enabled;
        if (clicked) ApplyQuickEquip(team, member, index);
        return clicked;
    }

    // 装备特效1 用真实实例按对照顺序入库，避免默认类型排序打散样本。
    internal static void AddEquipmentEffectSamples(InventorySystem warehouse)
    {
        string[] runes =
        {
            "rune_battle_attack", "rune_battle_eff", "rune_destruction_counter",
            "rune_destruction_break", "rune_battle_thor", "rune_destruction_doom",
            "rune_destruction_attack"
        };
        void Add(string id, EquipmentQuality quality = EquipmentQuality.Qualified,
            int gemPower = 0, int runeCount = 0, DecorationStyle style = null, int gemNumber = 6)
        {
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
                var gem = GemRegistry.CreateInstance($"gem_{gemNumber}", new GemAttributes
                    { quality = gemPower, luster = gemPower, pattern = gemPower });
                gear.socketCount = gem.rank;
                gear.socketedGems.Add(gem);
                gear.socketedCount = gear.GetUsedSocketCount();
            }
            if (runeCount > 0)
            {
                gear.magicCapacity = EquipmentProcessingRules.MaxMagicValue;
                gear.runeSlotCount = EquipmentProcessingRules.MaxRuneSlotCount;
                for (int i = 0; i < runeCount; i++)
                    if (!RuneSocketSystem.TrySocketRuneDirect(gear, RuneRegistry.Find(runes[i]).CreateInstance(), out var error))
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
        foreach (int count in new[] { 1, 2, 4, 7 }) Add("doc_armor_198", runeCount: count);

        // 六种双层、四种三层和一种四层组合。
        var human = DecorationRegistry.Find("deco_human_7");
        var elf = DecorationRegistry.Find("deco_elf_7");
        var dwarf = DecorationRegistry.Find("deco_dwarf_7");
        Add("doc_sword_03", EquipmentQuality.Fine, gemPower: 260, gemNumber: 1);
        Add("doc_sword_05", EquipmentQuality.Excellent, runeCount: 4);
        Add("doc_armor_321", EquipmentQuality.Epic, style: dwarf);
        Add("doc_armor_317", gemPower: 240, runeCount: 4, gemNumber: 11);
        Add("doc_sword_07", gemPower: 270, style: elf, gemNumber: 16);
        Add("doc_armor_322", runeCount: 7, style: human);
        Add("doc_sword_06", EquipmentQuality.Legendary, 280, 7, gemNumber: 21);
        Add("doc_armor_321", EquipmentQuality.Mythic, 300, style: human, gemNumber: 26);
        Add("doc_sword_07", EquipmentQuality.Holy, runeCount: 7, style: elf);
        Add("doc_armor_322", gemPower: 300, runeCount: 7, style: dwarf, gemNumber: 31);
        Add("doc_sword_07", EquipmentQuality.Holy, 300, 7, human, 5);

        // 相同顺序展示全部边框与四层叠加，按种族和阶位一一对照。
        foreach (bool combined in new[] { false, true })
        foreach (var style in DecorationRegistry.Styles)
        {
            int tier = style.rank;
            string sword = tier == 1 ? "doc_sword_01_short" : $"doc_sword_0{tier}";
            if (!combined) Add(sword, style: style);
            else
            {
                int family = (tier - 1 + (int)style.race) % RawGemRules.SeriesCount;
                int gem = 5 * family + Mathf.Min(tier, EquipmentProcessingRules.MaxSocketLevel);
                Add(sword, EquipmentQuality.Fine + Mathf.Min(tier - 1, 5), 60 + 34 * tier, tier, style, gem);
            }
        }
    }

    private static CharacterPartySystem CreateHeroEquipmentTest(InventorySystem bag, System.Random random)
    {
        var choices = new List<ProfessionDefinition>();
        foreach (var profession in ProfessionRegistry.Professions)
            if (profession.tier == 1) choices.Add(profession);
        var chosen = choices[random.Next(choices.Count)];
        var hero = CharacterRegistry.CreateProfessionInstance(chosen.id, chosen.race);
        var characters = new CharacterPartySystem(null);
        characters.Add(hero);
        characters.SelectRole(CharacterRole.Hero);
        foreach (UnitEquipmentSlot slot in hero.equipmentSlots)
        {
            EquipmentDefinition definition = SlotDefinition(slot, 1);
            if (definition == null || !bag.AddItem(definition.CreateInstance().ToInventoryItem()))
                throw new System.InvalidOperationException($"无法生成测试装备 {chosen.name} / {slot.CategoryLabel}");
        }
        return characters;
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
        choosingQuickRank = false;
        equipmentSlotIndex = -1;
        equipmentPickerScroll = Vector2.zero;
        equipmentSelection.Clear();
        equipmentNotice = null;
    }

    private void DrawMemberEquipment(Rect area, Rect header, TeamMember member)
    {
        GameUnit unit = member.Unit;
        var slots = unit?.equipmentSlots ?? member.Character.equipmentSlots;
        float total = unit?.TotalArmamentPercent ?? member.Character.TotalArmamentPercent;
        PartySkin.Fill(new Rect(area.x - 7f, area.y, 1f, area.height), PartySkin.Rule);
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
        Rect controls = new Rect(header.xMax - 312, header.y, 312, header.height);
        DrawQuickEquip(controls, owner, member, null);
        string help = unit == null ? "同阶按品质" : "配发后不可卸下";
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
            partySkin.Tile(cell, false, hover);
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
            if (item != null) partySkin.DrawQuality(cell, item);
            var definition = item == null ? SlotDefinition(slot, 1) ?? SlotDefinition(slot, 0) : EquipmentRegistry.Find(item.definitionId);
            bool hasCaption = unit != null || item == null || item.isBroken;
            var icon = PartySkin.Inset(cell, 3);
            if (hasCaption) icon.yMax -= 19;
            Color old = GUI.color;
            if (slot.equippedQuantity == 0 && !hover) GUI.color = new Color(1f, 1f, 1f, 0.64f);
            GUI.DrawTexture(icon,
                GetEquipmentIcon(definition), ScaleMode.ScaleToFit, true);
            GUI.color = old;
            if (item?.isBroken == true)
            {
                PartySkin.Fill(cell, new Color32(58, 35, 25, 102), 5);
                Rect warning = new Rect(cell.x + 3, cell.yMax - 23, cell.width - 6, 21);
                PartySkin.Fill(warning, new Color32(143, 56, 38, 240), 4);
                GUI.Label(warning, "已损坏", partySkin.onJade);
            }
            else if (item != null) partySkin.DrawEquipmentOverlay(cell, item, hasCaption, GetItemIcon);
            if (hasCaption && item?.isBroken != true)
            {
                string caption = unit == null ? definition?.category ?? slot.TypeLabel :
                    $"{definition?.category ?? slot.TypeLabel}  {slot.armamentPercent:0.#}%";
                GUI.Label(new Rect(cell.x, cell.yMax - 21f, cell.width, 20f), caption, partySkin.caption);
            }
            if (Step == Lesson.Equip && member.Character?.id == CaptainId && i < 3 && !Kit(item))
                Guide(cell,"点击雷恩的装备栏，选择对应装备。",8);
            if (GUI.Button(cell, GUIContent.none, GUIStyle.none))
            {
                CloseEquipmentPicker();
                equipmentSlotIndex = i;
            }
        }
        if (header.width >= 600)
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
        partySkin.Panel(panel);
        if (partySkin.Button(new Rect(panel.xMax - 112f, panel.y + 14f, 88f, 32f), "关闭"))
        {
            CloseEquipmentPicker();
            return;
        }

        float left = panel.x + 24f;
        GUI.Label(new Rect(left, panel.y + 14f, panel.width - 158f, 32f),
            $"{member.Name}   /   {slot.CategoryLabel}", partySkin.heading);
        string detail = issuing
            ? $"{slot.minRank}–{slot.maxRank}阶   品质不限   已配发 {slot.equippedQuantity}/{unit.formationCount}   还可配发 {remaining} 件\n" +
              $"{slot.rank}阶{EquipmentQualityRules.Label(slot.fullArmamentQuality)}贡献 100%，位阶和品质每差一级各增减 {EquipmentQualityRules.ArmamentStep} 个百分点"
            : slot.equippedItem == null ? "当前为空，选择符合职业要求的装备。" :
            broken ? $"已损坏  {slot.equippedItem.DecoratedName}   {slot.equippedItem.rank}阶  {slot.equippedItem.QualityLabel}    所有加成已停用\n" +
                $"回基地即时修复需 {slot.equippedItem.SalePrice:N0} 金币，持有 {gold:N0} 金币。" :
              $"已穿戴  {slot.equippedItem.DecoratedName}   {slot.equippedItem.rank}阶  {slot.equippedItem.QualityLabel}{GearGems(slot.equippedItem)}    " +
              string.Join("   ", slot.equippedItem.CombatStats.FormatParts());
        GUI.Label(new Rect(left, panel.y + 52f, panel.width - 48f, 42f), detail, partySkin.hint);

        var warehouse = playerTeams.EquipmentWarehouse(team);
        var candidates = playerTeams.EquipmentStock(team);
        candidates.RemoveAll(entry => !slot.Accepts(entry.equipment));
        if (Step == Lesson.Equip) candidates.RemoveAll(entry => !Kit(entry.equipment));
        equipmentSelection.RemoveAll(entry => !candidates.Contains(entry));
        if (equipmentSelection.Count > remaining) equipmentSelection.Clear();
        Rect viewport = new Rect(left, panel.y + 98f, panel.width - 48f, 318f);
        partySkin.Panel(viewport, true);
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
                partySkin.Tile(row, selected, hover);
                if (hover)
                {
                    hoveredEquipment = equipment;
                    comparisonEquipment = issuing ? null : slot.equippedItem;
                }
                Rect picture = new Rect(row.x + 4f, row.y + 2f, 58f, 58f);
                inventory.DrawEquipmentSlot(partySkin, picture, equipment);
                bool stored = warehouse?.ContainsItem(entry) == true;
                string listed = equipment.isLocked ? "   已上锁" : (stored ? warehouse : inventory).Counter?.IsListed(entry) == true ? "   待售" : "";
                string contribution = issuing ? $"    武装贡献 {slot.Contribution(equipment):0}%" : "";
                GUI.Label(new Rect(row.x + 68f, row.y + 4f, row.width - 150f, 24f),
                    $"{equipment.DecoratedName}    {equipment.rank}阶   {equipment.QualityLabel}{contribution}{listed}{(issuing ? "" : GearGems(equipment))}", partySkin.body);
                GUI.Label(new Rect(row.x + 68f, row.y + 28f, row.width - 154f, 32f),
                    string.Join("   ", equipment.CombatStats.FormatParts()), partySkin.hint);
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
            bool canPay = gold >= slot.equippedItem.SalePrice;
            bool previous = GUI.enabled;
            GUI.enabled = previous && atBase && canPay;
            bool repair = partySkin.Button(new Rect(left, bottom, 194f, 36f),
                !atBase ? "回基地修复" : !canPay ? "修复金币不足" : $"修复  {slot.equippedItem.SalePrice:N0} 金币", true);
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
            Guide(new Rect(panel.xMax-204,bottom,180,36),"确认穿戴。",12);
        bool confirm = partySkin.Button(new Rect(panel.xMax - 204f, bottom, 180f, 36f),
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
