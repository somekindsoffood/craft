using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private int equipmentSlotIndex = -1;
    private Vector2 equipmentPickerScroll;
    private readonly List<InventoryItem> equipmentSelection = new();
    private string equipmentNotice;
    private GUIStyle gearCaptionStyle;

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
            if (definition.rank == rank && definition.type == slot.type &&
                (slot.allowedNames == null || slot.allowedNames.Count == 0 || slot.allowedNames.Contains(definition.category)))
                return definition;
        }
        return null;
    }

    private void CloseEquipmentPicker()
    {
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
        gearCaptionStyle ??= new GUIStyle(memberTextStyle)
        {
            fontSize = 14, alignment = TextAnchor.MiddleCenter, wordWrap = false,
            clipping = TextClipping.Clip, normal = { textColor = FantasyUITheme.Text }
        };
        GUI.DrawTexture(new Rect(area.x - 7f, area.y, 1f, area.height), navigationDividerTexture);
        GUI.DrawTexture(new Rect(header.x, header.y, 32f, 32f), GetBlacksmithProgressRing(total / 100f));
        GUI.DrawTexture(new Rect(header.x + 6f, header.y + 6f, 20f, 20f),
            GetEquipmentIcon(EquipmentRegistry.Find("doc_armor_309")), ScaleMode.ScaleToFit);
        GUI.Label(new Rect(header.x + 36f, header.y, 130f, 32f),
            $"总武装度 {total:0.#}%", memberHeadingStyle);

        float width = area.width / 3f;
        float height = Mathf.Min(width + 20f, area.height / 2f);
        for (int i = 0; i < slots.Count; i++)
        {
            var slot = slots[i];
            Rect cell = new Rect(area.x + (i % 3) * width + 2f, area.y + (i / 3) * height,
                width - 4f, height - 4f);
            bool hover = GUI.enabled && cell.Contains(Event.current.mousePosition);
            FantasyUITheme.DrawSlot(cell, hover);
            if (hover && unit != null)
                GUI.Label(new Rect(header.xMax - 86f, header.y, 86f, 32f),
                    $"还可配 {slot.Remaining(unit.formationCount)} 件", gearCaptionStyle);
            var item = slot.equippedItem;
            var definition = item == null ? SlotDefinition(slot, slot.rank) : EquipmentRegistry.Find(item.definitionId);
            float side = Mathf.Min(cell.width - 6f, cell.height - 21f);
            Rect icon = new Rect(cell.center.x - side / 2f, cell.y + 2f, side, side);
            GUI.DrawTexture(icon, GetBlacksmithProgressRing(slot.armamentPercent / 100f));
            float inset = side * 0.15f;
            Color old = GUI.color;
            if (slot.equippedQuantity == 0 && !hover) GUI.color = new Color(1f, 1f, 1f, 0.42f);
            GUI.DrawTexture(new Rect(icon.x + inset, icon.y + inset, side - inset * 2f, side - inset * 2f),
                GetEquipmentIcon(definition), ScaleMode.ScaleToFit, true);
            GUI.color = old;
            string caption = unit == null ? item?.displayName ?? definition?.category ?? slot.TypeLabel :
                $"{slot.armamentPercent:0.#}%";
            GUI.Label(new Rect(cell.x, cell.yMax - 21f, cell.width, 20f), caption, gearCaptionStyle);
            if (GUI.Button(cell, GUIContent.none, GUIStyle.none))
            {
                CloseEquipmentPicker();
                equipmentSlotIndex = i;
            }
        }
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
        Rect panel = new Rect(view.center.x - 385f, view.center.y - 264f, 770f, 528f);
        GUI.DrawTexture(view, settingsOverlayTexture);
        FantasyUITheme.DrawPanel(panel);
        if (PageCloseButton(panel))
        {
            CloseEquipmentPicker();
            return;
        }

        float left = panel.x + 24f;
        GUI.Label(new Rect(left, panel.y + 14f, panel.width - 158f, 32f),
            $"{member.Name}   /   {slot.CategoryLabel}", headingStyle);
        string detail = issuing
            ? $"{slot.minRank}–{slot.maxRank}阶   品质不限   已配发 {slot.equippedQuantity}/{unit.formationCount}   还可配发 {remaining} 件\n" +
              $"{slot.rank}阶{EquipmentQualityRules.Label(slot.fullArmamentQuality)}贡献 100%，位阶和品质每差一级各增减 {EquipmentQualityRules.ArmamentStep} 个百分点"
            : slot.equippedItem == null ? "当前为空，选择背包内符合职业要求的装备。" :
              $"已穿戴  {slot.equippedItem.displayName}   {slot.equippedItem.rank}阶  {slot.equippedItem.QualityLabel}   {slot.equippedItem.DecorationStyle?.displayName}{GearGems(slot.equippedItem)}    " +
              string.Join("   ", slot.equippedItem.CombatStats.FormatParts());
        GUI.Label(new Rect(left, panel.y + 52f, panel.width - 48f, 42f), detail, smallStyle);

        var candidates = inventory.GetItems();
        candidates.RemoveAll(entry => !slot.Accepts(entry.equipment));
        equipmentSelection.RemoveAll(entry => !candidates.Contains(entry));
        if (equipmentSelection.Count > remaining) equipmentSelection.Clear();
        Rect viewport = new Rect(left, panel.y + 98f, panel.width - 48f, 318f);
        FantasyUITheme.DrawPanel(viewport, true);
        if (candidates.Count == 0 || remaining == 0)
            GUI.Label(viewport, remaining == 0 ? "此栏已配满" : "背包中暂无符合要求的装备", tabStyle);
        else
        {
            Rect content = new Rect(0f, 0f, viewport.width - 20f, candidates.Count * 68f);
            equipmentPickerScroll = GUI.BeginScrollView(viewport, equipmentPickerScroll, content);
            for (int i = 0; i < candidates.Count; i++)
            {
                InventoryItem entry = candidates[i];
                EquipmentItem equipment = entry.equipment;
                Rect row = new Rect(4f, i * 68f + 3f, content.width - 8f, 62f);
                bool selected = equipmentSelection.Contains(entry);
                FantasyUITheme.DrawSelection(row, selected, row.Contains(Event.current.mousePosition));
                GUI.DrawTexture(new Rect(row.x + 8f, row.y + 6f, 50f, 50f),
                    GetEquipmentIcon(EquipmentRegistry.Find(equipment.definitionId)), ScaleMode.ScaleToFit);
                string listed = inventory.Counter?.IsListed(entry) == true ? "   待售" : "";
                string contribution = issuing ? $"    武装贡献 {slot.Contribution(equipment):0}%" : "";
                GUI.Label(new Rect(row.x + 68f, row.y + 4f, row.width - 150f, 24f),
                    $"{entry.displayName}    {equipment.rank}阶   {equipment.QualityLabel}{contribution}{listed}   {equipment.DecorationStyle?.displayName}{(issuing ? "" : GearGems(equipment))}", labelStyle);
                GUI.Label(new Rect(row.x + 68f, row.y + 28f, row.width - 154f, 32f),
                    string.Join("   ", equipment.CombatStats.FormatParts()), smallStyle);
                GUI.Label(new Rect(row.xMax - 86f, row.y, 80f, row.height),
                    selected ? "已选" : "选择", gearCaptionStyle);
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
            : "替换或卸下的装备会返回背包。";
        GUI.Label(new Rect(left, bottom - 43f, panel.width - 48f, 40f),
            locked ? "交战中，暂时无法调整装备。" : equipmentNotice ?? hint, labelStyle);
        if (locked) return;
        if (!issuing && slot.equippedItem != null &&
            GUI.Button(new Rect(left, bottom, 118f, 36f), "卸下", mapInfoButtonStyle))
        {
            if (inventory.TryChangeHeroEquipment(member.Character, equipmentSlotIndex, null))
                CloseEquipmentPicker();
            else equipmentNotice = "背包空间不足，无法卸下。";
            return;
        }
        if (issuing && GUI.Button(new Rect(left, bottom, 118f, 36f), "清空选择", mapInfoButtonStyle))
            equipmentSelection.Clear();
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && equipmentSelection.Count > 0;
        bool confirm = GUI.Button(new Rect(panel.xMax - 204f, bottom, 180f, 36f),
            issuing ? $"确认配发 {equipmentSelection.Count} 件" : slot.equippedItem == null ? "确认穿戴" : "确认替换",
            mapInfoButtonStyle);
        GUI.enabled = enabled;
        if (confirm)
        {
            bool changed = issuing
                ? inventory.TrySupplyFormation(unit, equipmentSlotIndex, equipmentSelection)
                : inventory.TryChangeHeroEquipment(member.Character, equipmentSlotIndex, equipmentSelection[0]);
            if (changed)
            {
                selectedInventoryItemIndex = -1;
                CloseEquipmentPicker();
            }
            else equipmentNotice = "装备或编队人数已变化，请重新选择。";
        }
    }
}
