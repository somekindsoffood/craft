using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private Vector2 technologyScroll;
    private int technologyGroup;
    private PlayerTeam researchTeam;
    private string[] savedStationWorkers;
    private string teamNotice;

    private void SavePlayerTeams()
    {
        if (settings == null || settings.IsTestScenario || playerTeams == null || activeTeam == null) return;
        var snapshot = playerTeams.Capture(activeTeam.Number, gold);
        if (exploration != null) snapshot.exploredTiles = new List<int>(exploration.Known);
        if (missionManager != null) SaveCities(snapshot);
        snapshot.stationWorkers = blacksmithWorkshop?.CaptureWorkers();
        snapshot.campaign = campaign;
        snapshot.blessing = craftBlessing;
        snapshot.bag = inventory?.GetItems();
        // 工坊队列不跨世界保存。只在快照中返还在制物和已扣除的材料。
        if (snapshot.bag != null && blacksmithWorkshop != null)
            for (int i = 0; i < BlacksmithWorkshopSystem.FunctionCount; i++)
                foreach (var job in blacksmithWorkshop.GetQueue((BlacksmithFunction)i))
                {
                    if (job.consumedMaterials != null) snapshot.bag.AddRange(job.consumedMaterials);
                    if (!job.IsBlueprintJob && job.equipment != null) snapshot.bag.Add(job.equipment.ToInventoryItem());
                }
        PlayerPrefs.SetString(PlayerTeamSystem.SaveKey, snapshot.Serialize());
        PlayerPrefs.Save();
    }

    private void LoadPlayerTeams()
    {
        string data = PlayerPrefs.GetString(PlayerTeamSystem.SaveKey, "");
        if (string.IsNullOrEmpty(data)) return;
        try
        {
            var save = PlayerTeamSystem.Snapshot.Deserialize(data);
            if (!playerTeams.Restore(save, tile => TileCenter(tile), world.locations)) return;
            activeTeam = playerTeams.Teams[Mathf.Clamp(save.activeNumber, 1, playerTeams.TeamCount)];
            if (save.exploredTiles != null && exploration != null)
                foreach (int id in save.exploredTiles)
                    if (id >= 0 && id < world.width * world.height)
                        exploration.Reveal(new Vector2Int(id % world.width, id / world.width), 0, PaintFogTile);
            gold = Mathf.Max(0, save.gold);
            savedStationWorkers = save.stationWorkers;
            savedCities = save.cities;
            savedNpcWorld = save.npcWorld;
            previousBuildingDays = save.buildingDays;
            campaign = save.campaign ?? new CampaignProgress();
            craftBlessing = save.blessing ?? new CraftBlessing();
            if (save.bag != null)
            {
                restoredInventory = true;
                inventory.Dispose();
                inventory = new InventorySystem(2, false);
                foreach (var item in save.bag)
                    if (item != null && item.quantity > 0) inventory.Receive(item);
            }
        }
        catch (System.Runtime.Serialization.SerializationException error)
        {
            Debug.LogWarning($"队伍数据读取失败，使用初始编制。{error.Message}");
        }
    }

    private PlayerTeam upperTeam, lowerTeam;
    private GUIStyle teamStatusStyle, rowButtonStyle, selectedRowButtonStyle;
    private GUIStyle memberTextStyle, memberHeadingStyle;
    private readonly List<(GameSkill skill, string text, float height)> memberSkillRows = new();
    private sealed class CardSelection
    {
        public readonly List<TeamMember> Cards = new();
        public TeamMember Focus;
        private TeamMember anchor;

        public void Reset(TeamMember member = default)
        {
            Cards.Clear();
            Focus = anchor = member;
            if (member.Present) Cards.Add(member);
        }

        // 按整排兵牌的显示顺序连选，滚动后仍以第一次点击的那张为起点。
        public void SelectRange(List<(TeamMember member, int rosterIndex)> row, int end)
        {
            int start = row.FindIndex(card => card.member.Equals(anchor));
            if (start < 0)
            {
                Reset(row[end].member);
                return;
            }
            Cards.Clear();
            Focus = row[end].member;
            for (int i = Mathf.Min(start, end); i <= Mathf.Max(start, end); i++)
                Cards.Add(row[i].member);
        }
    }

    private CardSelection upperSelection = new(), lowerSelection = new();
    private readonly List<(TeamMember member, int rosterIndex)> rowCards = new();
    private Vector2? cardMenuPosition;
    private bool menuFromLower;
    private bool inspectLower, showCraftsmen, revealPicks;
    private bool showCombatDetails, showCraftTree;
    private Vector2 upperCardsScroll, lowerCardsScroll, memberSkillScroll;
    private TeamMember InspectedMember => (inspectLower ? lowerSelection : upperSelection).Focus;

    private void ToggleTeam(PlayerTeam team)
    {
        if (team == null) return;
        if (team == upperTeam || team == lowerTeam)
        {
            if (team == upperTeam) ToggleTeamRow(team, false);
            if (team == lowerTeam) ToggleTeamRow(team, true);
            return;
        }
        // 上排空时优先填上排。两排都满时保留上排，替换下排。
        ToggleTeamRow(team, upperTeam != null);
    }

    private void ToggleTeamRow(PlayerTeam team, bool lower)
    {
        // 只修改点中的一排，保留另一排的队伍、兵牌选中状态和滚动位置。
        if (lower)
        {
            lowerTeam = lowerTeam == team ? null : team;
            lowerSelection.Reset(FirstCard(lowerTeam));
            lowerCardsScroll = Vector2.zero;
        }
        else
        {
            upperTeam = upperTeam == team ? null : team;
            upperSelection.Reset(FirstCard(upperTeam));
            upperCardsScroll = Vector2.zero;
        }
        teamNotice = null;
        bool cleared = (lower ? lowerTeam : upperTeam) == null;
        if (cleared && inspectLower != lower) return;
        if (cleared)
        {
            if (lower && !upperSelection.Focus.Present) upperSelection.Reset(FirstCard(upperTeam));
            if (!lower && !lowerSelection.Focus.Present) lowerSelection.Reset(FirstCard(lowerTeam));
        }
        InspectCard(cleared ? !lower : lower);
    }

    private void ResetTeamCards()
    {
        teamNotice = null;
        cardMenuPosition = null;
        upperCardsScroll = lowerCardsScroll = Vector2.zero;
        revealPicks = true;
        upperSelection.Reset(FirstCard(upperTeam));
        lowerSelection.Reset(upperSelection.Focus.Present ? default : FirstCard(lowerTeam));
        InspectCard(!upperSelection.Focus.Present && lowerTeam != null);
    }

    private TeamMember FirstCard(PlayerTeam team)
    {
        if (team == null) return default;
        if (showCraftsmen) return new TeamMember(team.Characters.SelectedCraftsman);
        foreach (GameCharacter person in team.Characters.Members)
            if (person.Role == CharacterRole.Hero) return new TeamMember(person);
        return new TeamMember(team.Units.SelectedUnit);
    }

    private void InspectCard(bool lower)
    {
        CloseEquipmentPicker();
        inspectLower = lower;
        memberSkillScroll = catalogDetailScroll = Vector2.zero;
        ResetCharacterDetails();
    }

    private static string TeamStatus(PlayerTeam team)
    {
        if (team.IsBase) return "容量不限";
        if (!team.IsDeployed) return "待编组";
        if (team.encounter != null) return "交战中";
        if (team.isMoving) return "行军中";
        if (team.playerGatheringLocation != null) return "采集中";
        return "待命";
    }

    private void DrawTeamPanel(Rect rect)
    {
        if (rect.width <= 0 || rect.height <= 0) return;
        float scale = Mathf.Min(1f, rect.width / 1000f, rect.height / 640f);
        Matrix4x4 previous = GUI.matrix;
        GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), rect.position);
        try
        {
            Rect view = new Rect(rect.position, rect.size / scale);
            bool enabled = GUI.enabled;
            Event current = Event.current;
            if (cardMenuPosition.HasValue)
            {
                if ((current.type == EventType.KeyDown && current.keyCode == KeyCode.Escape) ||
                    (current.type == EventType.MouseDown && !CardMenuBounds(view, cardMenuPosition.Value).Contains(current.mousePosition)))
                {
                    cardMenuPosition = null;
                    current.Use();
                }
                else if (current.type == EventType.ScrollWheel) current.Use();
            }
            GUI.enabled = enabled && equipmentSlotIndex < 0 && !(cardMenuPosition.HasValue && current.isMouse);
            DrawTeamWorkspace(view);
            GUI.enabled = enabled;
            if (equipmentSlotIndex >= 0) DrawEquipmentPicker(view);
            else if (cardMenuPosition.HasValue) DrawCardMenu(CardMenuBounds(view, cardMenuPosition.Value));
        }
        finally { GUI.matrix = previous; }
    }

    private void DrawTeamWorkspace(Rect rect)
    {
        Rect panel = DrawPartyPage(rect, "队伍");
        if (PageCloseButton(panel))
        {
            SetActiveBottomTab(-1);
            return;
        }
        float left = panel.x + 16f, right = panel.xMax - 16f;
        float width = right - left;
        PlayerTeam focusedTeam = inspectLower ? lowerTeam : upperTeam;
        string status = focusedTeam == null ? "点击队伍名称显示或收起兵牌" :
            focusedTeam.IsBase ? $"基地   ·   {playerTeams.BaseCity?.name ?? "尚未选址"}   ·   容量不限" :
            $"{focusedTeam.Name}   ·   {TeamStatus(focusedTeam)}   ({focusedTeam.currentTile.x}, {focusedTeam.currentTile.y})";
        GUI.Label(new Rect(left + 88f, panel.y + 14f, width - 336f, 30f), status, labelStyle);
        if (focusedTeam?.IsDeployed == true && GUI.Button(new Rect(right - 230f, panel.y + 12f, 124f, 32f),
            focusedTeam.encounter != null ? "查看战斗" : "定位并指挥", mapInfoButtonStyle))
        {
            activeTeam = focusedTeam;
            SetActiveBottomTab(-1);
            ClearMapSelection();
            CenterOnPlayer(GetMapViewport());
            if (activeTeam.encounter != null) OpenBattleView(activeTeam.encounter);
            return;
        }

        float rowHeight = Mathf.Clamp(panel.height * 0.185f, 112f, 164f);
        float rowTop = panel.yMax - 16f - rowHeight * 2 - 6f;
        float sidebar = Mathf.Clamp(width * 0.17f, 180f, 230f);
        Rect list = new Rect(left, panel.y + 54f, sidebar, rowTop - 48f - panel.y - 54f);
        DrawTeamSelector(list);
        DrawTeamMemberInfo(new Rect(list.xMax + 10f, list.y, right - list.xMax - 10f, list.height));
        DrawExchangeBar(new Rect(left, rowTop - 40f, width, 32f));
        DrawCardRow(new Rect(left, rowTop, width, rowHeight), sidebar, false);
        DrawCardRow(new Rect(left, rowTop + rowHeight + 6f, width, rowHeight), sidebar, true);
        if (Event.current.type == EventType.Repaint) revealPicks = false;
    }

    private void DrawTeamSelector(Rect rect)
    {
        DrawListPanelBackground(rect, unitListBackgroundTexture);
        teamStatusStyle ??= new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleCenter };
        int count = GlobalTechnology.Limit(Technology.Teams) + (playerTeams.Base == null ? 0 : 1);
        float step = (rect.height - 16f) / count;
        const float gap = 2f;
        float size = Mathf.Floor(Mathf.Min(22f, (step - 4f - gap) * 0.5f));
        rowButtonStyle ??= new GUIStyle(tabStyle);
        selectedRowButtonStyle ??= new GUIStyle(activeNavigationTabStyle);
        rowButtonStyle.fontSize = selectedRowButtonStyle.fontSize = size < 20f ? 11 : 12;
        for (int i = 0; i < count; i++)
        {
            Rect row = new Rect(rect.x + 10f, rect.y + 10f + step * i, rect.width - 20f, step - 4f);
            if (i == playerTeams.Teams.Count && playerTeams.TeamCount < playerTeams.TeamCapacity)
            {
                bool enabled = GUI.enabled;
                bool canCreate = playerTeams.CanCreateTeam(activeTeam);
                GUI.enabled = enabled && canCreate;
                string label = canCreate ? $"组建队伍{playerTeams.TeamCount + 1}" :
                    playerTeams.BaseCity == null ? "请先设立基地" : "返回基地后组建";
                if (GUI.Button(row, label, mapInfoButtonStyle))
                {
                    lowerTeam = playerTeams.CreateTeam(activeTeam);
                    BindBag(lowerTeam.Bag);
                    lowerSelection.Reset();
                    lowerCardsScroll = Vector2.zero;
                    InspectCard(false);
                    teamNotice = $"已组建{lowerTeam.Name}，可从上排调入成员。";
                }
                GUI.enabled = enabled;
                break;
            }
            PlayerTeam team = i < playerTeams.Teams.Count ? playerTeams.Teams[i] : null;
            bool assigned = team != null && (team == upperTeam || team == lowerTeam);
            string state = team == null ? "未解锁" :
                team.IsDeployed && playerTeams.AtBase(team) ? (team == activeTeam ? "指挥中 · 基地" : "驻守基地") :
                team == activeTeam && team.IsDeployed ? "指挥中" : TeamStatus(team);
            float textWidth = row.width - size - 16f;
            Rect nameButton = new Rect(row.x, row.y, textWidth + 6f, row.height);
            if (team != null && GUI.enabled && nameButton.Contains(Event.current.mousePosition))
                GUI.DrawTexture(nameButton, panelLightTexture);
            if (team != null && GUI.Button(nameButton, GUIContent.none, GUIStyle.none))
                ToggleTeam(team);
            GUI.Label(new Rect(row.x, row.center.y - 18f, textWidth, 20f),
                team?.Name ?? $"队伍{i}", assigned ? activeTabStyle : tabStyle);
            GUI.Label(new Rect(row.x, row.center.y + 2f, textWidth, 16f), state, teamStatusStyle);

            float x = row.xMax - size - 8f;
            Rect upper = new Rect(x, row.center.y - size - gap * 0.5f, size, size);
            Rect lower = new Rect(x, upper.yMax + gap, size, size);
            if (DrawTeamRowButton(upper, "上", team != null, team == upperTeam)) ToggleTeamRow(team, false);
            if (DrawTeamRowButton(lower, "下", team != null, team == lowerTeam)) ToggleTeamRow(team, true);
        }
    }

    private bool DrawTeamRowButton(Rect rect, string label, bool unlocked, bool selected)
    {
        float radius = rect.width * 0.5f;
        bool inside = (Event.current.mousePosition - rect.center).sqrMagnitude <= radius * radius;
        bool active = unlocked && selected;
        bool hovered = GUI.enabled && unlocked && inside;
        if (Event.current.type == EventType.Repaint)
        {
            Color rim = !unlocked ? new Color32(72, 75, 68, 255) :
                active || hovered ? new Color32(255, 217, 133, 255) : new Color32(153, 127, 77, 255);
            Color fill = active ? new Color32(225, 183, 104, 255) :
                hovered ? new Color32(78, 67, 44, 255) : new Color32(30, 35, 32, 255);
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, rim, 0f, radius);
            Rect inner = new Rect(rect.x + 1f, rect.y + 1f, rect.width - 2f, rect.height - 2f);
            GUI.DrawTexture(inner, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, fill, 0f, radius - 1f);
        }
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && unlocked;
        bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        GUI.Label(rect, label, active ? selectedRowButtonStyle : rowButtonStyle);
        GUI.enabled = enabled;
        return clicked && hovered;
    }

    private bool CanExchange => upperTeam != lowerTeam &&
        playerTeams.AtBase(upperTeam) && playerTeams.AtBase(lowerTeam);

    private void DrawExchangeBar(Rect rect)
    {
        bool combat = DrawCatalogSelection(new Rect(rect.x, rect.y, 144f, 32f), "英雄与战斗单位", !showCraftsmen);
        bool workers = DrawCatalogSelection(new Rect(rect.x + 150f, rect.y, 84f, 32f), "工匠", showCraftsmen);
        if ((combat && showCraftsmen) || (workers && !showCraftsmen))
        {
            showCraftsmen = workers;
            ResetTeamCards();
        }
        string hint = settings.IsTestScenario && teamNotice != null ? teamNotice :
            playerTeams.BaseCity == null ? "请先进入城市设立基地，再组建或调整队伍。" :
            upperTeam == null || lowerTeam == null ? "点击队伍名称填入空排，再次点击可收起。" :
            upperTeam == lowerTeam ? "选择两支不同的队伍后即可调动。" :
            upperTeam.encounter != null || lowerTeam.encounter != null ? "交战中的队伍暂时不能调动。" :
            !CanExchange ? $"调动双方都需驻在基地「{playerTeams.BaseCity.name}」。" :
            teamNotice ?? "Shift 连选  ·  Ctrl 单张调动  ·  右键批量操作";
        GUI.Label(new Rect(rect.x + 248f, rect.y, rect.width - 574f, 32f), hint, smallStyle);
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && CanExchange && upperSelection.Focus.Present;
        if (GUI.Button(new Rect(rect.xMax - 312f, rect.y, 100f, 32f), "移至下排", mapInfoButtonStyle))
            MoveCards(false, false);
        GUI.enabled = enabled && CanExchange && lowerSelection.Focus.Present;
        if (GUI.Button(new Rect(rect.xMax - 206f, rect.y, 100f, 32f), "移至上排", mapInfoButtonStyle))
            MoveCards(true, false);
        GUI.enabled = enabled && CanExchange && upperSelection.Focus.Present && lowerSelection.Focus.Present;
        if (GUI.Button(new Rect(rect.xMax - 100f, rect.y, 100f, 32f), "互换兵牌", mapInfoButtonStyle))
            MoveCards(false, true);
        GUI.enabled = enabled;
    }

    private void MoveCards(bool fromLower, bool swap)
    {
        if (!CanExchange) return;
        PlayerTeam from = fromLower ? lowerTeam : upperTeam;
        PlayerTeam to = fromLower ? upperTeam : lowerTeam;
        CardSelection source = fromLower ? lowerSelection : upperSelection;
        CardSelection target = fromLower ? upperSelection : lowerSelection;
        if (swap && target.Cards.Count == 0) return;
        if (!playerTeams.ExchangeCards(from, to, source.Cards, swap ? target.Cards : null, out teamNotice)) return;
        if (!swap) target.Reset();
        (upperSelection, lowerSelection) = (lowerSelection, upperSelection);
        revealPicks = true;
        InspectCard(swap ? !inspectLower : !fromLower);
        if (!activeTeam.IsDeployed)
        {
            foreach (PlayerTeam team in playerTeams.Teams)
                if (team.IsDeployed) { activeTeam = team; break; }
        }
    }

    private static Rect CardMenuBounds(Rect panel, Vector2 point)
    {
        const float width = 180f, height = 154f, gap = 4f;
        float x = point.x + gap + width <= panel.xMax ? point.x + gap : point.x - width - gap;
        float y = point.y + gap + height <= panel.yMax ? point.y + gap : point.y - height - gap;
        return new Rect(Mathf.Clamp(x, panel.x, panel.xMax - width),
            Mathf.Clamp(y, panel.y, panel.yMax - height), width, height);
    }

    private void DrawCardMenu(Rect rect)
    {
        CardSelection source = menuFromLower ? lowerSelection : upperSelection;
        CardSelection other = menuFromLower ? upperSelection : lowerSelection;
        FantasyUITheme.DrawPanel(rect);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 6f, rect.width - 46f, 26f),
            $"已选 {source.Cards.Count} 张兵牌", smallStyle);
        if (GUI.Button(new Rect(rect.xMax - 32f, rect.y + 6f, 24f, 24f), "×", mapInfoButtonStyle))
            cardMenuPosition = null;

        bool enabled = GUI.enabled;
        Rect action = new Rect(rect.x + 9f, rect.y + 36f, rect.width - 18f, 33f);
        GUI.enabled = enabled && CanExchange;
        if (GUI.Button(action, menuFromLower ? "移至上排" : "移至下排", mapInfoButtonStyle))
        {
            cardMenuPosition = null;
            MoveCards(menuFromLower, false);
        }
        action.y += 38f;
        GUI.enabled = enabled && CanExchange && other.Cards.Count > 0;
        if (GUI.Button(action, $"互换兵牌（对排 {other.Cards.Count} 张）", mapInfoButtonStyle))
        {
            cardMenuPosition = null;
            MoveCards(menuFromLower, true);
        }
        GUI.enabled = enabled;
        action.y += 38f;
        if (GUI.Button(action, "取消选择", mapInfoButtonStyle))
        {
            cardMenuPosition = null;
            source.Reset();
            teamNotice = null;
            InspectCard(other.Focus.Present ? !menuFromLower : menuFromLower);
        }
    }

    private void BuildCardRow(PlayerTeam team)
    {
        rowCards.Clear();
        for (int i = 0; i < team.Characters.Members.Count; i++)
        {
            GameCharacter person = team.Characters.Members[i];
            if (person.HasProductionProfession == showCraftsmen)
                rowCards.Add((new TeamMember(person), i));
        }
        if (!showCraftsmen)
            for (int i = 0; i < team.Units.Members.Count; i++)
                rowCards.Add((new TeamMember(team.Units.Members[i]), i));
    }

    private void HandleCardClick(bool lower, int slot, bool right, bool control, bool shift, Vector2 pointer)
    {
        var (member, rosterIndex) = rowCards[slot];
        PlayerTeam team = lower ? lowerTeam : upperTeam;
        CardSelection selection = lower ? lowerSelection : upperSelection;
        if (right && selection.Cards.Contains(member)) selection.Focus = member;
        else if (!right && !control && shift) selection.SelectRange(rowCards, slot);
        else selection.Reset(member);

        if (member.Character != null) team.Characters.Select(rosterIndex);
        else team.Units.Select(rosterIndex);
        teamNotice = null;
        InspectCard(lower);
        if (right)
        {
            menuFromLower = lower;
            cardMenuPosition = pointer;
        }
        else if (control) MoveCards(lower, false);
    }

    private void DrawCardRow(Rect rect, float sidebar, bool lower)
    {
        PlayerTeam team = lower ? lowerTeam : upperTeam;
        DrawListPanelBackground(rect, unitListBackgroundTexture);
        string rowName = lower ? "下" : "上";
        if (team == null)
        {
            GUI.Label(rect, $"点击队伍名称或「{rowName}」按钮显示兵牌", tabStyle);
            return;
        }
        CardSelection selection = lower ? lowerSelection : upperSelection;
        bool multiple = selection.Cards.Count > 1;
        float centerY = rect.center.y - (multiple ? 9f : 0f);
        GUI.Label(new Rect(rect.x + 4f, centerY - 40f, sidebar - 8f, 30f),
            $"{rowName}排  ·  {team.Name}", activeTabStyle);
        string Count(int current, int max) => team.IsBase ? current.ToString() : $"{current}/{max}";
        GUI.Label(new Rect(rect.x + 5f, centerY - 7f, sidebar - 10f, 22f),
            showCraftsmen ? $"工匠  {Count(team.Characters.CraftsmanCount, team.CraftsmanCapacity)}"
                          : $"战斗  {Count(team.CombatCount, team.CombatCapacity)}", tabStyle);
        GUI.Label(new Rect(rect.x + 5f, centerY + 16f, sidebar - 10f, 22f),
            showCraftsmen ? TeamStatus(team) : $"英雄  {Count(team.Characters.HeroCount, team.HeroCapacity)}", tabStyle);
        GUI.DrawTexture(new Rect(rect.x + sidebar, rect.y + 10f, 1f, rect.height - 20f), navigationDividerTexture);
        Rect view = new Rect(rect.x + sidebar + 10f, rect.y + 8f, rect.width - sidebar - 20f, rect.height - 16f);
        BuildCardRow(team);
        int count = rowCards.Count;
        if (multiple)
            GUI.Label(new Rect(rect.x + 4f, centerY + 39f, sidebar - 8f, 18f),
                $"已选 {selection.Cards.Count} 张", teamStatusStyle);
        if (count == 0)
        {
            GUI.Label(view, showCraftsmen ? "暂无工匠" : "暂无英雄或战斗单位", tabStyle);
            return;
        }
        float stride = Mathf.Clamp(view.width / Mathf.Max(count, 1), 78f, Mathf.Min(108f, view.height));
        bool overflow = count * stride > view.width + 0.1f;
        float cardHeight = view.height - (overflow ? 18f : 0f);
        Rect content = new Rect(0, 0, overflow ? count * stride : view.width, cardHeight);
        Vector2 scroll = lower ? lowerCardsScroll : upperCardsScroll;
        Event current = Event.current;
        Vector2 pointer = current.mousePosition;
        if (GUI.enabled && overflow && current.type == EventType.ScrollWheel && view.Contains(pointer))
        {
            Vector2 delta = Event.current.delta;
            scroll.x += (delta.x + delta.y) * 28f;
            Event.current.Use();
        }
        scroll.x = Mathf.Clamp(scroll.x, 0f, content.width - view.width);
        scroll = GUI.BeginScrollView(view, scroll, content);
        int clicked = -1;
        for (int slot = 0; slot < count; slot++)
        {
            TeamMember member = rowCards[slot].member;
            Rect card = new Rect(slot * stride, 0, stride - 5f, cardHeight);
            if (revealPicks && overflow && member.Equals(selection.Focus))
                scroll.x = Mathf.Clamp(scroll.x, card.xMax - view.width, card.x);
            if (card.xMax < scroll.x || card.x > scroll.x + view.width) continue;
            bool selected = selection.Cards.Contains(member);
            DrawCharacterSelection(card, selected, slot);
            if (GUI.enabled && current.type == EventType.MouseDown && (current.button == 0 || current.button == 1)
                && view.Contains(pointer) && card.Contains(current.mousePosition))
                clicked = slot;
            Rect image = new Rect(card.x + 4f, 4f, card.width - 8f, card.height - 42f);
            GUI.DrawTexture(image, MemberPortrait(member), ScaleMode.ScaleToFit, true);
            GameUnit unit = member.Unit;
            if (unit != null)
                DrawProgressBar(new Rect(card.x + 5f, card.yMax - 42f, card.width - 10f, 3f),
                    unit.formationCount / (float)Mathf.Max(1, unit.maxFormationCount));
            else if (!showCraftsmen)
                GUI.DrawTexture(new Rect(card.x + 4f, card.y + 6f, 4f, image.height - 4f), accentTexture);
            string caption = unit != null ? $"{unit.rank}阶  ×{unit.formationCount}" :
                showCraftsmen ? $"工匠  Lv.{member.Character.level}" : $"英雄  Lv.{member.Character.level}";
            GUI.Label(new Rect(card.x + 2f, card.yMax - 39f, card.width - 4f, 19f), member.Name, characterRowNameStyle);
            GUI.Label(new Rect(card.x + 2f, card.yMax - 21f, card.width - 4f, 18f), caption, characterRowDetailStyle);
            if (selected)
                GUI.DrawTexture(new Rect(card.x + 2f, 2f, card.width - 4f, 4f), accentTexture);
        }
        GUI.EndScrollView();
        if (lower) lowerCardsScroll = scroll;
        else upperCardsScroll = scroll;
        // 离开滚动区域后再处理调动，避免遍历时修改队伍，并使用页面坐标定位菜单。
        if (clicked >= 0)
        {
            HandleCardClick(lower, clicked, current.button == 1, current.control, current.shift, pointer);
            current.Use();
        }
    }

    private Texture2D MemberPortrait(TeamMember member)
    {
        if (member.Unit != null) return GetUnitPortrait(member.Unit);
        if (member.Role == CharacterRole.Craftsman) return productionCharacterTexture;
        // 兵牌与地图共用英雄立绘。没有完全匹配的兵种时，优先保留种族和攻击类型。
        GameCharacter hero = member.Character;
        GameUnit fallback = null;
        for (int i = 0; i < UnitRegistry.Units.Count; i++)
        {
            GameUnit template = UnitRegistry.Units[i];
            if (template.race != hero.race || template.rank < 2) continue;
            if (template.attackType == hero.attackType && template.attackMethod == hero.attackMethod)
                return GetUnitPortrait(template);
            if (fallback == null || (fallback.attackType != hero.attackType && template.attackType == hero.attackType))
                fallback = template;
        }
        return fallback != null ? GetUnitPortrait(fallback) : playerTexture;
    }

    // 简略和详细模式共用同一组栏位。窄屏给肖像和属性预留空间，技能独立滚动。
    private static (Rect info, Rect equipment, Rect skills) MemberColumns(Rect body, bool worker)
    {
        const float gap = 12f;
        // 工匠没有装备，生产技能可用属性栏以外的全部空间。
        float skillWidth = worker ? body.width - 468f - gap : Mathf.Clamp(body.width * 0.15f, 128f, 184f);
        Rect skills = new Rect(body.xMax - skillWidth, body.y, skillWidth, body.height);
        body.xMax = skills.x - gap;
        if (worker) return (body, default, skills);

        float width = Mathf.Min(body.width - gap - 270f, body.width * 0.60f);
        width = Mathf.Min(width, Mathf.Min(body.height * 2.4f, 768f));
        Rect equipment = new Rect(body.xMax - width, body.y, width, body.height);
        body.xMax = equipment.x - gap;
        return (body, equipment, skills);
    }

    private void DrawTeamMemberInfo(Rect rect)
    {
        DrawListPanelBackground(rect, characterPanelBackgroundTexture);
        TeamMember member = InspectedMember;
        if (!member.Present)
        {
            GUI.Label(rect, "选择下方兵牌查看属性和技能", tabStyle);
            return;
        }
        GameUnit unit = member.Unit;
        GameCharacter person = member.Character;
        bool worker = member.Role == CharacterRole.Craftsman;
        string type = unit != null ? "普通编队" : worker ? "工匠" : "英雄";
        PlayerTeam owner = inspectLower ? lowerTeam : upperTeam;
        ref bool showMemberDetails = ref (worker ? ref showCraftTree : ref showCombatDetails);
        memberTextStyle ??= new GUIStyle(smallStyle)
        {
            fontSize = 15, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(1, 1, 0, 0),
            normal = { textColor = FantasyUITheme.Text }
        };
        memberHeadingStyle ??= new GUIStyle(labelStyle)
        {
            fontSize = 17, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(1, 1, 0, 0)
        };
        Rect body = new Rect(rect.x + 12f, rect.y + 51f, rect.width - 24f, rect.height - 59f);
        var columns = MemberColumns(body, worker);
        float headerX = Mathf.Min(rect.xMax - 474f, columns.equipment.center.x - 126f);
        Rect armament = new Rect(headerX, rect.y + 10f, 252f, 32f);
        float titleWidth = (worker ? rect.xMax - 224f : armament.x) - rect.x - 18f;
        string title = $"{member.Name}  ·  {type} / {owner.Name}";
        if (headingStyle.CalcSize(new GUIContent(title)).x > titleWidth)
            title = $"{member.Name} · {type}";
        GUI.Label(new Rect(rect.x + 14f, rect.y + 10f, titleWidth, 32f), title, headingStyle);
        if (DrawCatalogSelection(new Rect(rect.xMax - 214f, rect.y + 10f, 92f, 32f), "简略", !showMemberDetails))
            showMemberDetails = false;
        if (DrawCatalogSelection(new Rect(rect.xMax - 116f, rect.y + 10f, 100f, 32f),
            worker ? "技能树" : "详细", showMemberDetails))
            showMemberDetails = true;
        GUI.DrawTexture(new Rect(rect.x + 12f, rect.y + 46f, rect.width - 24f, 1f), navigationDividerTexture);
        if (worker && showMemberDetails)
        {
            DrawCharacterProductionInfo(body);
            return;
        }
        if (!worker) DrawMemberEquipment(columns.equipment, armament, member);
        DrawMemberSkills(columns.skills, member, showMemberDetails);
        body = columns.info;
        if (showMemberDetails)
        {
            if (unit != null) DrawDetailedCatalogUnit(body, unit, false);
            else DrawHeroDetails(body);
            return;
        }

        float portraitWidth = Mathf.Min(body.width - 202f, body.width * 0.3f, body.height * 0.8f, 185f);
        Rect portrait = new Rect(body.x, body.y, portraitWidth, body.height);
        GUI.DrawTexture(portrait, MemberPortrait(member), ScaleMode.ScaleToFit, true);
        float middle = portrait.xMax + 8f;
        Rect stats = new Rect(middle, body.y, Mathf.Min(body.xMax - middle, 320f), body.height);
        GUI.Label(new Rect(stats.x, stats.y, stats.width, 23f),
            unit != null ? $"{unit.RaceLabel}   {unit.rank}阶   {unit.PositionLabel}" : CharacterProfessionLabel(person),
            memberHeadingStyle);
        GUI.Label(new Rect(stats.x, stats.y + 23f, stats.width, 22f),
            unit != null ? $"兵力 {unit.formationCount}/{unit.maxFormationCount}   负伤 {unit.injuredCount}" :
            CharacterSummary(person), memberTextStyle);
        if (worker)
        {
            GUI.Label(new Rect(stats.x, stats.y + 47f, stats.width, 24f), ArtisanGrowth.Progress(person), memberTextStyle);
            GUI.Label(new Rect(stats.x, stats.y + 70f, stats.width, 24f), $"可用技能点  {ArtisanGrowth.Points(person)}", memberTextStyle);
        }
        else
        {
            var statsActor = unit == null ? BattleActor.FromCharacter(person, BattleTeam.Left, 0) : null;
            var gear = unit != null ? unit.GetEquipmentCombatStats() : default;
            int hp = statsActor?.health ?? (unit.health <= 0 ? 0 : unit.health + gear.health);
            int maxHp = statsActor?.maxHealth ?? (unit.maxHealth + gear.health);
            int morale = statsActor?.morale ?? (unit.morale + gear.morale);
            int maxMorale = statsActor?.maxMorale ?? (unit.maxMorale + gear.morale);
            string[] values =
            {
                $"生命  {Mathf.Min(maxHp, hp)}/{maxHp}",
                $"士气  {Mathf.Min(morale, maxMorale)}/{maxMorale}",
                $"攻击  {statsActor?.attackPower ?? unit.attackPower + gear.attackPower}",
                $"魔攻  {statsActor?.magicPower ?? unit.magicPower + gear.magicPower}",
                $"物防  {statsActor?.physicalDefense ?? unit.physicalDefense + gear.physicalDefense}",
                $"魔防  {statsActor?.magicDefense ?? unit.magicDefense + gear.magicDefense}",
                $"护盾  {statsActor?.shield ?? unit.shield + gear.shield}",
                $"速度  {statsActor?.speed ?? unit.speed + gear.speed}"
            };
            // 左列为生命、士气等较长数值，右列为防御、速度等短数值。
            float first = stats.width * 0.59f;
            for (int i = 0; i < values.Length; i++)
                GUI.Label(new Rect(stats.x + (i < 4 ? 0f : first), stats.y + 48f + i % 4 * 22f,
                    i < 4 ? first : stats.width - first, 22f), values[i], memberTextStyle);
        }
    }

    private void DrawMemberSkills(Rect body, TeamMember member, bool detailed)
    {
        GameUnit unit = member.Unit;
        GameCharacter person = member.Character;
        bool worker = member.Role == CharacterRole.Craftsman;
        GUI.DrawTexture(new Rect(body.x - 6f, body.y, 1f, body.height), navigationDividerTexture);
        Rect skills = new Rect(body.x, body.y + 25f, body.width, body.height - 25f);
        GUI.Label(new Rect(skills.x, body.y, skills.width, 23f), worker ? "生产技能" : "战斗技能", memberHeadingStyle);
        var entries = unit != null ? unit.skills : person.skills;
        SkillType kind = worker ? SkillType.Production : SkillType.Combat;
        memberSkillRows.Clear();
        var sets = detailed && person != null && !worker ? new List<string>() : null;
        var resonance = sets == null ? null : DecorationRegistry.EvaluateResonance(person.equipmentSlots, sets);
        float labelWidth = skills.width - 18f - 28f;
        float height = 0f;
        foreach (GameSkill skill in entries)
        {
            if (skill == null || skill.type != kind) continue;
            bool unlocked = unit != null ? unit.IsSkillUnlocked(skill) : person.IsSkillUnlocked(skill);
            string text = unlocked ? skill.DisplayLabel : skill.DisplayLabel + "（未激活）";
            if (worker && ArtisanGrowth.Effect(skill.id, skill.level) is string bonusText)
                text += $"  ·  {bonusText}";
            if (person != null && HeroSkills.Find(skill.id) is HeroSkillDefinition heroSkill)
                text = detailed ? skill.DisplayLabel + "\n" + heroSkill.Detail(person.rank, resonance)
                    : $"{(heroSkill.Signature ? "专属" : heroSkill.KindLabel)} · {skill.DisplayLabel}";
            if (detailed && person != null && HeroSkills.Find(skill.id)?.IsMastery == true)
            {
                var bonus = person.EquipmentMasteryBonus();
                text += bonus == null || bonus.IsEmpty ? "\n当前未获得额外属性" :
                    "\n当前额外获得 " + string.Join("、", bonus.FormatParts());
            }
            if (detailed && !string.IsNullOrWhiteSpace(skill.unlockDescription))
                text += "\n" + skill.unlockDescription;
            if (unit != null && skill.armamentThreshold > 0 && detailed)
                text += "\n" + unit.SkillEffectLabel(skill);
            float rowHeight = Mathf.Max(29f, memberTextStyle.CalcHeight(new GUIContent(text), labelWidth) + 3f);
            memberSkillRows.Add((skill, text, rowHeight));
            height += rowHeight;
        }
        string summary = sets != null && sets.Count > 0 ? "装饰套装\n" + string.Join("\n", sets) : null;
        if (person != null && !worker)
        {
            var gems = person.GemSkills;
            if (gems.Count > 0)
            {
                string text = detailed ? string.Join("\n", gems.ConvertAll(g => g.Describe(resonance))) :
                    string.Join("、", gems.ConvertAll(g => g.Ability.art.ToString()));
                summary = (summary == null ? "" : summary + "\n") + "宝石技能\n" + text;
            }
        }
        float summaryHeight = summary == null ? 0f :
            memberTextStyle.CalcHeight(new GUIContent(summary), skills.width - 18f) + 6f;
        height += summaryHeight;
        if (height <= 0f)
        {
            GUI.Label(new Rect(skills.x, skills.y, skills.width, 24f), "暂无技能", memberTextStyle);
            return;
        }
        bool canTrain = detailed && person != null && !worker && person.rank > 0 &&
            (inspectLower ? lowerTeam : upperTeam)?.encounter == null;
        bool testTraining = canTrain && settings.IsTestScenario && person.level < HeroGrowth.MaxLevel;
        var promotions = canTrain && person.level >= HeroGrowth.MaxLevel
            ? ProfessionRegistry.FindPromotions(person.professionId) : null;
        if (testTraining) height += 32f;
        if (promotions != null) height += 32f * promotions.Count;
        Rect content = new Rect(0f, 0f, skills.width - 18f, height);
        memberSkillScroll = GUI.BeginScrollView(skills, memberSkillScroll, content);
        float y = 0f;
        if (testTraining)
        {
            if (GUI.Button(new Rect(0, y, content.width, 29f), "测试 · 升至 10 级", mapInfoButtonStyle))
            {
                HeroGrowth.Gain(person, int.MaxValue);
                memberSkillScroll = Vector2.zero;
            }
            y += 32f;
        }
        if (promotions != null)
        {
            foreach (var next in promotions)
            {
                if (GUI.Button(new Rect(0, y, content.width, 29f), $"转职 · {next.name}", mapInfoButtonStyle))
                {
                    if (CharacterRegistry.TryPromoteHero(person, next.id, out teamNotice))
                    {
                        CloseEquipmentPicker();
                        memberSkillScroll = Vector2.zero;
                    }
                }
                y += 32f;
            }
        }
        foreach (var row in memberSkillRows)
        {
            GUI.DrawTexture(new Rect(0f, y + (row.height - 24f) / 2f, 24f, 24f),
                GetSkillIcon(row.skill), ScaleMode.ScaleToFit);
            GUI.Label(new Rect(28f, y, labelWidth, row.height), row.text, memberTextStyle);
            y += row.height;
        }
        if (summary != null)
            GUI.Label(new Rect(0, y, content.width, summaryHeight), summary, memberTextStyle);
        GUI.EndScrollView();
    }

    private static readonly string[] technologyNames = { "队伍数量", "战斗容量", "英雄容量", "工匠容量" };
    private static readonly string[] technologyDetails =
    {
        "增加一个队伍名额。返回基地后，在队伍栏组建新队伍。",
        "只扩充所选队伍，普通编队与英雄共用战斗名额。",
        "所选队伍可多带一名英雄，仍受战斗总容量限制。",
        "所选队伍可多带一名工匠，不占用战斗名额。"
    };

    private BlessingKind divineTab;
    private static readonly string[] researchTabs = { "队伍编制", "铁匠铺", "神明赐福", "营造" };
    private bool counterResearch;
    private const float ResearchRowHeight = 100f;

    private static (string title, string detail) DivineResearch(Technology tech)
    {
        const string charge = "充能速度 ×1 → ×1.25 → ×1.5，最多储备 1 → 2 → 3 次。";
        return tech switch
        {
            Technology.ForgeQuality => ("天工神火", "制造品质评分加成 +0.5 → +0.75 → +1。"),
            Technology.ForgeUses => ("千锤百炼", "每次赐福覆盖的装备制造次数 5 → 8 → 11。"),
            Technology.ForgeCharge => ("不熄炉心", charge),
            Technology.BattleUses => ("不落战旗", "指定队伍获得加成的战斗场数 1 → 2 → 3。"),
            Technology.BattlePower => ("雷霆战意", "暴击率 +15% → +20% → +25%，暴击伤害 +20% → +30% → +40%。"),
            Technology.BattleCharge => ("战鼓回响", charge),
            Technology.AbundanceDuration => ("长夏之歌", "丰饶持续时间 120 → 180 → 240 秒。"),
            Technology.AbundancePrice => ("金穗满仓", "铁匠铺柜台售价加成 +20% → +35% → +50%。"),
            Technology.AbundanceCharge => ("丰饶之角", charge),
            Technology.LuckDuration => ("星夜未央", "幸运持续时间 120 → 180 → 240 秒。"),
            Technology.LuckChance => ("命运双星", "额外获得同类宝箱的概率 5% → 10% → 15%。"),
            Technology.LuckCharge => ("许愿之泉", charge),
            _ => throw new System.ArgumentOutOfRangeException(nameof(tech))
        };
    }

    private void DrawTechnologyLevels(Rect area, Technology tech, int level)
    {
        int start = GlobalTechnology.Initial(tech);
        int limit = GlobalTechnology.Limit(tech);
        int step = GlobalTechnology.Step(tech);
        // 旧档的非整档战斗容量也要有当前节点，之后按实际购买步长排列。
        int before = (level - start + step - 1) / step;
        int after = (limit - level + step - 1) / step;
        float spacing = Mathf.Min(76f, (area.width - 32f) / (before + after));
        if (spacing < 32f)
        {
            DrawProgressBar(new Rect(area.x, area.center.y - 3, area.width, 6), level / (float)limit);
            return;
        }
        var goldLine = new Color32(216, 172, 91, 255);
        var darkLine = new Color32(87, 84, 75, 255);
        var track = new Rect(area.x + 16f, area.center.y - 1, spacing * (before + after), 2);
        ShopFill(track, darkLine);
        track.width = spacing * before;
        if (before > 0) ShopFill(track, goldLine);
        for (int i = 0; i <= before + after; i++)
        {
            int amount = i < before ? start + i * step : Mathf.Min(limit, level + (i - before) * step);
            Rect node = new Rect(area.x + i * spacing, area.y, 32, area.height);
            ShopFill(node, i <= before ? goldLine : darkLine, 6);
            ShopFill(ShopInset(node, 1.5f), i == before ? new Color32(133, 83, 26, 255) :
                new Color32(29, 31, 36, 255), 5);
            GUI.Label(node, amount.ToString(), mapLabelStyle);
        }
    }

    private void DrawGlobalTechnology(Rect rect)
    {
        var tree = playerTeams.TechnologyTree;
        float tabWidth = Mathf.Min(142, rect.width / (researchTabs.Length + 1.5f));
        for (int i = 0; i < researchTabs.Length; i++)
        {
            if (GUI.Button(new Rect(rect.x + i * tabWidth, rect.y, tabWidth - 6, 34),
                researchTabs[i],
                technologyGroup == i ? buttonStyle : mapInfoButtonStyle) && technologyGroup != i)
            {
                technologyGroup = i;
                technologyScroll = Vector2.zero;
            }
        }
        GUI.Label(new Rect(rect.x + researchTabs.Length * tabWidth + 8, rect.y, rect.width - researchTabs.Length * tabWidth - 8, 34),
            $"金币 {gold:N0}", labelStyle);
        bool divine = technologyGroup == 2;
        if (technologyGroup == 0)
        {
            if (researchTeam == null || researchTeam.IsBase) researchTeam = playerTeams.FirstTeam;
            int maximum = GlobalTechnology.Limit(Technology.Teams);
            float cell = rect.width / maximum;
            for (int number = 1; number <= maximum; number++)
            {
                var team = number <= playerTeams.TeamCount
                    ? playerTeams.Teams[number - (playerTeams.Base == null ? 1 : 0)] : null;
                Rect tab = new Rect(rect.x + cell * (number - 1), rect.y + 44, cell - 6, 38);
                string caption = team == null
                    ? $"队伍{number} · {(number <= playerTeams.TeamCapacity ? "未组建" : "未解锁")}"
                    : team.Name + (team == activeTeam ? " · 指挥中" : "");
                bool enabled = GUI.enabled;
                GUI.enabled = enabled && team != null;
                if (team == researchTeam) ShopFill(tab, new Color32(97, 70, 33, 240), 6);
                if (GUI.Button(tab, caption, team == researchTeam ? activeTabStyle : mapInfoButtonStyle))
                    researchTeam = team;
                GUI.enabled = enabled;
            }
            rect.yMin += 48;
        }
        else if (technologyGroup == 1)
        {
            float cell = Mathf.Min(204f, rect.width / 2);
            for (int i = 0; i < 2; i++)
            {
                Rect tab = new Rect(rect.x + i * cell, rect.y + 44, cell - 6, 38);
                bool counterTab = i == 1;
                if (GUI.Button(tab, counterTab ? "商店柜台" : "工艺工位",
                    counterTab == counterResearch ? activeTabStyle : mapInfoButtonStyle) && counterTab != counterResearch)
                {
                    counterResearch = counterTab;
                    technologyScroll = Vector2.zero;
                }
            }
            rect.yMin += 48;
        }
        else if (divine)
        {
            float cell = rect.width / BlessingKinds.Length;
            foreach (var kind in BlessingKinds)
            {
                Rect tab = new Rect(rect.x + cell * (int)kind, rect.y + 44, cell - 6, 38);
                if (GUI.Button(tab, BlessingName(kind) + "之神", divineTab == kind ? activeTabStyle : mapInfoButtonStyle))
                {
                    divineTab = kind;
                    technologyScroll = Vector2.zero;
                }
                DrawBlessingIcon(new Rect(tab.x + 6, tab.y + 4, 30, 30), kind);
            }
            rect.yMin += 48;
        }
        Rect viewport = new Rect(rect.x, rect.y + 46f, rect.width, Mathf.Max(1f, rect.height - 48f));
        bool stations = technologyGroup == 1 && !counterResearch;
        int count = technologyGroup == 0 ? technologyNames.Length :
            stations ? BlacksmithWorkshopSystem.FunctionCount : divine ? 3 : 1;
        Rect content = new Rect(0, 0, viewport.width - 18f, count * ResearchRowHeight);
        technologyScroll = GUI.BeginScrollView(viewport, technologyScroll, content);
        for (int index = 0; index < count; index++)
        {
            var function = (BlacksmithFunction)index;
            var tech = technologyGroup == 0 ? (Technology)index :
                stations ? GlobalTechnology.Station(function) : Technology.Counter;
            string title = technologyGroup == 0 ? technologyNames[index] :
                stations ? BlacksmithFunctionRules.Label(function) + "工位" : "售卖柜台";
            string detail = technologyGroup == 0 ? technologyDetails[index] : stations
                ? "增加一个并行栏位，需指派工匠。同工艺每项技能取最高等级。"
                : "增加一个独立接待顾客的柜台，顾客只需求已标记的待售装备。";
            if (divine)
            {
                tech = GlobalTechnology.ChargeTech(divineTab) - (2 - index);
                (title, detail) = DivineResearch(tech);
            }
            else if (technologyGroup == 3)
            {
                tech = Technology.Construction;
                title = "协同营造";
                detail = $"每级缩短协建工期 {CityProject.TechReduction}%，与随队工匠的建造减时相加。";
            }
            PlayerTeam target = GlobalTechnology.IsTeamCapacity(tech) ? researchTeam : null;
            if (target != null) title = $"{target.Name}  ·  {title}";
            else if (tech == Technology.Teams) title = "全局  ·  队伍数量";
            int value = tree.Level(tech, target);
            int limit = GlobalTechnology.Limit(tech);
            int cost = tree.ResearchCost(tech, target);
            bool maxed = value >= limit;
            bool locked = stations && value == 0;
            if (locked) detail = "解锁首个工位后，可在铁匠铺指派一名工匠开工。";
            Rect row = new Rect(0, index * ResearchRowHeight, content.width, 94f);
            FantasyUITheme.DrawPanel(row, true);
            GUI.Label(new Rect(18, row.y + 6f, row.width - 235f, 25f),
                $"{title}    {value} / {limit}", labelStyle);
            GUI.Label(new Rect(18, row.y + 30f, row.width - 235f, 28f),
                detail, smallStyle);
            DrawTechnologyLevels(new Rect(18, row.y + 61f, row.width - 245f, 23f), tech, value);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !maxed && gold >= cost;
            string label = maxed ? "已达上限" : gold < cost ? $"金币不足 · 需 {cost:N0}" :
                locked ? $"解锁  ·  {cost:N0} 金币" : $"研究 +{tree.ResearchGain(tech, target)}  ·  {cost:N0} 金币";
            if (GUI.Button(new Rect(row.xMax - 202f, row.y + 24f, 182f, 44f), label, mapInfoButtonStyle))
                if (tree.Research(tech, ref gold, target)) SavePlayerTeams();
            GUI.enabled = enabled;
        }
        GUI.EndScrollView();
    }
}
