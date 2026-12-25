using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private Vector2 technologyScroll;
    private int technologyGroup;
    private PlayerTeam researchTeam;
    private string[] savedStationWorkers;
    private string savedBlueprintProgress;
    private string teamNotice;

    private void LoadPlayerTeams()
    {
        string data = PlayerPrefs.GetString(PlayerTeamSystem.SaveKey, "");
        if (string.IsNullOrEmpty(data)) return;
        try
        {
            var save = PlayerTeamSystem.Snapshot.Deserialize(data);
            if (!playerTeams.Restore(save, tile => TileCenter(tile), world.locations)) return;
            activeTeam = playerTeams.TeamCount == 0 || settings.tutorial && save.activeNumber == 0
                ? playerTeams.Base : playerTeams.Teams[Mathf.Clamp(save.activeNumber, 1, playerTeams.TeamCount)];
            if (save.exploredTiles != null && exploration != null)
                foreach (int id in save.exploredTiles)
                    if (id >= 0 && id < world.width * world.height)
                        exploration.Reveal(new Vector2Int(id % world.width, id / world.width), 0, PaintFogTile);
            gold = Mathf.Max(0, save.gold);
            savedStationWorkers = save.stationWorkers;
            savedBlueprintProgress = save.blueprintProgress;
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
    private PartySkin partySkin;
    private GUIStyle memberTextStyle, memberHeadingStyle;
    private readonly HashSet<string> lowerProductionTiers = new();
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
    private int splitCount;
    private bool inspectLower, showCraftsmen, revealPicks;
    private bool showCombatDetails;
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

    private EquipmentItem hoveredEquipment, comparisonEquipment;

    private void DrawTeamPanel(Rect rect)
    {
        if (rect.width <= 0 || rect.height <= 0) return;
        float scale = Mathf.Min(rect.width / 1100f, rect.height / 680f,
            Mathf.Max(1f, Mathf.Min(rect.width / 1560f, rect.height / 904f)));
        bool enabled = GUI.enabled;
        Matrix4x4 previous = GUI.matrix;
        GameUi.ScaleAt(scale, rect.position);
        try
        {
            Rect view = new Rect(rect.position, rect.size / scale);
            if (showCraftTree && selectedCharacter?.HasProductionProfession == true)
            {
                DrawArtisanTree(view);
                return;
            }
            Event current = Event.current;
            if (cardMenuPosition.HasValue)
            {
                if (current.type == EventType.MouseDown && !CardMenuBounds(view, cardMenuPosition.Value).Contains(current.mousePosition))
                {
                    cardMenuPosition = null;
                    current.Use();
                }
                else if (current.type == EventType.ScrollWheel) current.Use();
            }
            GUI.enabled = enabled && equipmentSlotIndex < 0 && !(cardMenuPosition.HasValue && current.isMouse);
            hoveredEquipment = comparisonEquipment = null;
            DrawTeamWorkspace(view);
            GUI.enabled = enabled;
            if (equipmentSlotIndex >= 0) DrawEquipmentPicker(view);
            else if (cardMenuPosition.HasValue) DrawCardMenu(CardMenuBounds(view, cardMenuPosition.Value));
            if (enabled && !cardMenuPosition.HasValue && hoveredEquipment != null)
                partySkin.DrawEquipmentTip(hoveredEquipment, view, GetItemIcon, comparisonEquipment);
        }
        finally { GUI.enabled = enabled; GUI.matrix = previous; }
    }

    private void DrawTeamWorkspace(Rect panel)
    {
        Rect header = new Rect(panel.x, panel.y, panel.width, Mathf.Clamp(panel.height * 0.13f, 82f, 140f));
        partySkin.Backdrop(panel, header, DistrictMode ? "驻军管理" : "队伍管理");
        float left = panel.x + 18f, right = panel.xMax - 18f;
        float buttonTop = header.center.y - 18f;
        if (partySkin.Button(new Rect(right - 84f, buttonTop, 84f, 36f), "关闭"))
        {
            SetActiveBottomTab(-1);
            return;
        }
        float width = right - left;
        if (DistrictMode) { upperTeam=playerTeams.Base; lowerTeam=null; inspectLower=false; }
        PlayerTeam focusedTeam = inspectLower ? lowerTeam : upperTeam;
        string status = focusedTeam == null ? "点击队伍名称显示或收起兵牌" :
            focusedTeam.IsBase ? $"基地   ·   {playerTeams.BaseCity?.name ?? "尚未选址"}   ·   容量不限" :
            $"{focusedTeam.Name}   ·   {TeamStatus(focusedTeam)}   ({focusedTeam.currentTile.x}, {focusedTeam.currentTile.y})";
        GUI.Label(new Rect(left + Mathf.Min(102f, header.height - 4f) + 12f, header.center.y + 4f,
            width - 370f, 30f), status, partySkin.subtitle);
        if (focusedTeam?.IsDeployed == true && partySkin.Button(new Rect(right - 222f, buttonTop, 128f, 36f),
            focusedTeam.encounter != null ? "查看战斗" : "定位并指挥", true))
        {
            activeTeam = focusedTeam;
            SetActiveBottomTab(-1);
            ClearMapSelection();
            CenterOnPlayer(GetMapViewport());
            if (activeTeam.encounter != null) OpenBattleView(activeTeam.encounter);
            return;
        }

        float rowHeight = Mathf.Clamp(panel.height * 0.174f, 112f, 166f);
        float rowTop = panel.yMax - 12f - rowHeight * 2 - 8f;
        float sidebar = Mathf.Clamp(width * 0.155f, 176f, 220f);
        if (DistrictMode)
        {
            rowTop = panel.yMax - rowHeight - 12;
            DrawTeamMemberInfo(new Rect(left,header.yMax+10,width,rowTop-58-header.yMax));
            DrawExchangeBar(new Rect(left,rowTop-40,width,32));
            DrawCardRow(new Rect(left,rowTop,width,rowHeight),sidebar,false);
            if (Event.current.type==EventType.Repaint) revealPicks=false;
            return;
        }
        Rect list = new Rect(left, header.yMax + 10f, sidebar, rowTop - 58f - header.yMax);
        DrawTeamSelector(list);
        DrawTeamMemberInfo(new Rect(list.xMax + 10f, list.y, right - list.xMax - 10f, list.height));
        DrawExchangeBar(new Rect(left, rowTop - 40f, width, 32f));
        DrawCardRow(new Rect(left, rowTop, width, rowHeight), sidebar, false);
        DrawCardRow(new Rect(left, rowTop + rowHeight + 8f, width, rowHeight), sidebar, true);
        if (Event.current.type == EventType.Repaint) revealPicks = false;
    }

    private void DrawTeamSelector(Rect rect)
    {
        partySkin.Panel(rect);
        GUI.Label(new Rect(rect.x, rect.y + 7f, rect.width, 26f), "队伍列表", partySkin.strong);
        int count = GlobalTechnology.Limit(Technology.Teams) + (playerTeams.Base == null ? 0 : 1);
        float step = Mathf.Min(76f, (rect.height - 42f) / count);
        float size = Mathf.Min(26f, step - 12f);
        for (int i = 0; i < count; i++)
        {
            Rect row = new Rect(rect.x + 10f, rect.y + 34f + step * i, rect.width - 20f, step - 5f);
            if (i == playerTeams.Teams.Count && playerTeams.TeamCount < playerTeams.TeamCapacity)
            {
                bool enabled = GUI.enabled;
                bool canCreate = playerTeams.CanCreateTeam(activeTeam);
                GUI.enabled = enabled && canCreate;
                string label = canCreate ? $"组建队伍{playerTeams.TeamCount + 1}" :
                    playerTeams.BaseCity == null ? "请先设立基地" : "返回基地后组建";
                if (Step == Lesson.Team) Guide(row,"创建第一支外勤队伍。");
                if (partySkin.Button(row, label, true))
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
            bool compact = row.height < 54f;
            float textWidth = team == null ? row.width : row.width - (compact ? size * 2 + 12f : size + 10f);
            Rect nameButton = new Rect(row.x, row.y, textWidth, row.height);
            bool hover = GUI.enabled && nameButton.Contains(Event.current.mousePosition);
            if (assigned) partySkin.Banner(row);
            else partySkin.Tile(row, false, hover, team != null);
            if (team != null && GUI.Button(nameButton, GUIContent.none, GUIStyle.none))
                ToggleTeam(team);
            int number = playerTeams.Base == null ? i + 1 : i;
            GUI.Label(new Rect(row.x, row.center.y - 18f, textWidth, 20f),
                team?.Name ?? $"队伍{number}", assigned ? partySkin.onJade : partySkin.center);
            GUI.Label(new Rect(row.x, row.center.y, textWidth, 17f), state, assigned ? partySkin.bright : partySkin.small);

            if (team == null) continue;
            Rect upper = new Rect(row.xMax - size - 7f, row.center.y - size - 1f, size, size);
            if (compact) upper.position = new Vector2(upper.x - size - 3f, row.center.y - size / 2);
            Rect lower = upper;
            if (compact) lower.x += size + 3f;
            else lower.y += size + 2f;
            if (DrawTeamRowButton(upper, "上", team == upperTeam)) ToggleTeamRow(team, false);
            if (DrawTeamRowButton(lower, "下", team == lowerTeam)) ToggleTeamRow(team, true);
        }
    }

    private bool DrawTeamRowButton(Rect rect, string label, bool selected)
    {
        bool hover = GUI.enabled && rect.Contains(Event.current.mousePosition);
        float radius = rect.width * 0.5f;
        PartySkin.Fill(rect, PartySkin.Rule, radius);
        PartySkin.Fill(PartySkin.Inset(rect, 1f), selected || hover ? PartySkin.Gold : PartySkin.Cream, radius - 1f);
        GUI.Label(rect, label, selected ? partySkin.onGold : partySkin.caption);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    private bool CanExchange => upperTeam != lowerTeam &&
        playerTeams.AtBase(upperTeam) && playerTeams.AtBase(lowerTeam);

    private void DrawExchangeBar(Rect rect)
    {
        if (Step == Lesson.Hammer && !showCraftsmen)
            Guide(new Rect(rect.x+150,rect.y,84,32),"查看工匠兵牌。");
        if (Step is Lesson.Transfer or Lesson.Equip && showCraftsmen)
            Guide(new Rect(rect.x,rect.y,144,32),"切换到英雄与战斗单位。");
        bool combat = partySkin.Button(new Rect(rect.x, rect.y, 144f, 32f), "英雄与战斗单位", false, !showCraftsmen);
        bool workers = partySkin.Button(new Rect(rect.x + 150f, rect.y, 84f, 32f), "工匠", false, showCraftsmen);
        if ((combat && showCraftsmen) || (workers && !showCraftsmen))
        {
            showCraftsmen = workers;
            ResetTeamCards();
        }
        if (DistrictMode)
        {
            GUI.Label(new Rect(rect.x+248,rect.y,rect.width-254,32),
                teamNotice ?? "驻军   ·   Shift 连选，右键拆分或合并兵牌", partySkin.subtitle);
            return;
        }
        string hint = teamNotice != null ? teamNotice :
            playerTeams.BaseCity == null ? "请先进入城市设立基地，再组建或调整队伍。" :
            upperTeam == null || lowerTeam == null ? "点击队伍名称填入空排，再次点击可收起。" :
            upperTeam == lowerTeam ? "选择两支不同的队伍后即可调动。" :
            upperTeam.encounter != null || lowerTeam.encounter != null ? "交战中的队伍暂时不能调动。" :
            !CanExchange ? $"调动双方都需驻在基地「{playerTeams.BaseCity.name}」。" :
            "Shift 连选  ·  Ctrl 单张调动  ·  右键调动、拆分或合并";
        GUI.Label(new Rect(rect.x + 248f, rect.y, rect.width - 574f, 32f), hint, partySkin.subtitle);
        bool enabled = GUI.enabled;
        if (Step == Lesson.Transfer)
        {
            bool fromTop = upperTeam == playerTeams.Base;
            if ((fromTop ? upperSelection : lowerSelection).Focus.Character?.id == CaptainId)
                Guide(new Rect(rect.xMax-(fromTop ? 312 : 206),rect.y,100,32),"将选中的成员调入队伍 1。",8);
        }
        GUI.enabled = enabled && CanExchange && upperSelection.Focus.Present;
        if (partySkin.Button(new Rect(rect.xMax - 312f, rect.y, 100f, 32f), "移至下排", true))
            MoveCards(false, false);
        GUI.enabled = enabled && CanExchange && lowerSelection.Focus.Present;
        if (partySkin.Button(new Rect(rect.xMax - 206f, rect.y, 100f, 32f), "移至上排", true))
            MoveCards(true, false);
        GUI.enabled = enabled && CanExchange && upperSelection.Focus.Present && lowerSelection.Focus.Present;
        if (partySkin.Button(new Rect(rect.xMax - 100f, rect.y, 100f, 32f), "互换兵牌", true))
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

    private Rect CardMenuBounds(Rect panel, Vector2 point)
    {
        const float width = 206f, gap = 4f;
        var selected = menuFromLower ? lowerSelection : upperSelection;
        float height = selected.Focus.Unit == null || selected.Focus.Unit.OnLoan ? 154f : selected.Cards.Count > 1 ? 194f : 271f;
        if (DistrictMode) height-=76;
        float x = point.x + gap + width <= panel.xMax ? point.x + gap : point.x - width - gap;
        float y = point.y + gap + height <= panel.yMax ? point.y + gap : point.y - height - gap;
        return new Rect(Mathf.Clamp(x, panel.x, panel.xMax - width),
            Mathf.Clamp(y, panel.y, panel.yMax - height), width, height);
    }

    private void DrawCardMenu(Rect rect)
    {
        CardSelection source = menuFromLower ? lowerSelection : upperSelection;
        CardSelection other = menuFromLower ? upperSelection : lowerSelection;
        partySkin.Panel(rect);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 6f, rect.width - 46f, 26f),
            $"已选 {source.Cards.Count} 张兵牌", partySkin.body);
        if (partySkin.Button(new Rect(rect.xMax - 32f, rect.y + 6f, 24f, 24f), "×"))
            cardMenuPosition = null;

        bool enabled = GUI.enabled;
        Rect action = new Rect(rect.x + 9f, rect.y + 36f, rect.width - 18f, 33f);
        if (DistrictMode) action.y -= 38;
        else
        {
            GUI.enabled = enabled && CanExchange;
            if (partySkin.Button(action, menuFromLower ? "移至上排" : "移至下排"))
            {
                cardMenuPosition = null;
                MoveCards(menuFromLower, false);
            }
            action.y += 38f;
            GUI.enabled = enabled && CanExchange && other.Cards.Count > 0;
            if (partySkin.Button(action, $"互换兵牌（对排 {other.Cards.Count} 张）"))
            {
                cardMenuPosition = null;
                MoveCards(menuFromLower, true);
            }
        }
        if (source.Focus.Unit is GameUnit troop && !troop.OnLoan)
        {
            PlayerTeam owner = menuFromLower ? lowerTeam : upperTeam;
            bool here = playerTeams.AtBase(owner) && !AssignedUnit(troop);
            GUI.enabled = enabled && here;
            action.y += 38;
            if (partySkin.Button(action, !here ? (DistrictMode ? "派遣中，暂不可合并" : "驻基地后合并") :
                source.Cards.Count > 1 ? "合并所选兵牌" : "合并同兵种"))
            {
                if (playerTeams.MergeFormations(owner,troop,source.Cards,out teamNotice))
                {
                    source.Reset(new TeamMember(troop));
                    if (upperTeam == lowerTeam) other.Reset();
                    InspectCard(menuFromLower);
                }
                cardMenuPosition = null;
                GUI.enabled = enabled;
                return;
            }
            if (source.Cards.Count == 1)
            {
                int max = troop.formationCount - 1;
                GUI.enabled = enabled && here && max >= 1;
                action.y += 38;
                if (max > 1) splitCount = Mathf.RoundToInt(GUI.HorizontalSlider(
                    new Rect(action.x+3,action.y+8,action.width-6,20),splitCount,1,max));
                else GUI.Label(action, max == 1 ? "每队各 1 人" : "至少需要 2 人", partySkin.small);
                action.y += 35;
                if (partySkin.Button(action, max > 0 ? $"拆出 {splitCount} 人  ·  留 {troop.formationCount-splitCount} 人" : "拆分编队"))
                {
                    if (playerTeams.SplitFormation(owner,troop,splitCount,out var added,out teamNotice))
                    {
                        source.Reset(new TeamMember(added));
                        revealPicks = true;
                        InspectCard(menuFromLower);
                    }
                    cardMenuPosition = null;
                }
            }
        }
        GUI.enabled = enabled;
        action.y += 38f;
        if (partySkin.Button(action, "取消选择"))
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
            splitCount = Mathf.Max(1,(member.Unit?.formationCount ?? 0)/2);
            cardMenuPosition = pointer;
        }
        else if (control && !DistrictMode) MoveCards(lower, false);
    }

    private void DrawCardRow(Rect rect, float sidebar, bool lower)
    {
        PlayerTeam team = lower ? lowerTeam : upperTeam;
        partySkin.Panel(rect);
        string rowName = lower ? "下" : "上";
        if (team == null)
        {
            partySkin.Empty(rect, $"点击队伍名称或「{rowName}」按钮显示兵牌");
            return;
        }
        CardSelection selection = lower ? lowerSelection : upperSelection;
        bool multiple = selection.Cards.Count > 1;
        partySkin.Banner(new Rect(rect.x + 6f, rect.y + 6f, sidebar - 6f, rect.height - 12f));
        float centerY = rect.center.y - (multiple ? 9f : 0f);
        GUI.Label(new Rect(rect.x + 4f, centerY - 40f, sidebar - 8f, 30f),
            DistrictMode ? "基地驻军" : $"{rowName}排  ·  {team.Name}", partySkin.bright);
        string Count(int current, int max) => team.IsBase ? current.ToString() : $"{current}/{max}";
        GUI.Label(new Rect(rect.x + 5f, centerY - 7f, sidebar - 10f, 22f),
            showCraftsmen ? $"工匠  {Count(team.Characters.CraftsmanCount, team.CraftsmanCapacity)}"
                          : $"战斗  {Count(team.CombatCount, team.CombatCapacity)}", partySkin.onJade);
        GUI.Label(new Rect(rect.x + 5f, centerY + 16f, sidebar - 10f, 22f),
            showCraftsmen ? TeamStatus(team) : $"英雄  {Count(team.Characters.HeroCount, team.HeroCapacity)}", partySkin.onJade);
        Rect view = new Rect(rect.x + sidebar + 10f, rect.y + 8f, rect.width - sidebar - 20f, rect.height - 16f);
        BuildCardRow(team);
        int count = rowCards.Count;
        if (multiple)
            GUI.Label(new Rect(rect.x + 4f, centerY + 39f, sidebar - 8f, 18f),
                $"已选 {selection.Cards.Count} 张", partySkin.bright);
        if (count == 0)
        {
            partySkin.Empty(view, showCraftsmen ? "暂无工匠" : "暂无英雄或战斗单位");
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
        if (Teaching)
        {
            string wanted = Step switch
            {
                Lesson.Hammer => SmithId, Lesson.Transfer or Lesson.Equip => CaptainId, _ => null
            };
            int target = wanted == null ? -1 : rowCards.FindIndex(c => c.member.Character?.id == wanted);
            if (target >= 0 && !selection.Cards.Contains(rowCards[target].member))
                Guide(new Rect(view.x + target * stride - scroll.x,view.y,stride - 5,cardHeight),
                    "选中" + rowCards[target].member.Name + "的兵牌。",6);
        }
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
            partySkin.Tile(card, selected, GUI.enabled && view.Contains(pointer) && card.Contains(current.mousePosition));
            if (GUI.enabled && current.type == EventType.MouseDown && (current.button == 0 || current.button == 1)
                && view.Contains(pointer) && card.Contains(current.mousePosition))
                clicked = slot;
            float side = Mathf.Min(card.width - 8f, card.height - 46f);
            Rect image = new Rect(card.center.x - side / 2f, (card.height - 40f - side) / 2f, side, side);
            GameUnit unit = member.Unit;
            if (unit == null) DrawMemberMedallion(image, member);
            else
            {
                GUI.DrawTexture(image, MemberPortrait(member), ScaleMode.ScaleToFit, true);
                PartySkin.Meter(new Rect(card.x + 7f, card.yMax - 41f, card.width - 14f, 3f),
                    unit.formationCount, unit.maxFormationCount, PartySkin.Teal);
            }
            if (unit?.OnLoan == true)
            {
                var tag = new Rect(card.x+3,card.y+7,36,18);
                PartySkin.Fill(tag,PartySkin.Teal,4);
                GUI.Label(tag,"租借",partySkin.level);
            }
            if (DistrictMode && !showCraftsmen && (unit!=null?AssignedUnit(unit):AssignedHero(member.Character)))
            {
                var assignment=new Rect(card.xMax-39,card.y+7,36,18);
                PartySkin.Fill(assignment,CraftBlue,4);
                GUI.Label(assignment,"派遣",partySkin.level);
            }
            if (showCraftsmen && unit==null) SkillMark(new Rect(card.xMax-23,card.y+2,21,21),member.Character);
            string caption = unit != null ? $"{unit.rank}阶  ×{unit.formationCount}" :
                showCraftsmen ? $"工匠  Lv.{member.Character.level}" : member.Character.profession;
            if (unit == null && !showCraftsmen)
            {
                // 职业独占一行，五字职业名在窄兵牌上也能完整显示。
                Rect badge = new Rect(card.x + 4f, image.yMax - 15f, 36f, 16f);
                PartySkin.Fill(badge, PartySkin.Teal, 5f);
                GUI.Label(badge, $"Lv.{member.Character.level}", partySkin.level);
            }
            GUI.Label(new Rect(card.x + 2f, card.yMax - 39f, card.width - 4f, 19f), member.Name, partySkin.caption);
            GUI.Label(new Rect(card.x + 2f, card.yMax - 21f, card.width - 4f, 18f), caption, partySkin.small);
            if (selected)
                PartySkin.Fill(new Rect(card.x + 10f, 3f, card.width - 20f, 4f), PartySkin.Teal, 2f);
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

    private void DrawMemberMedallion(Rect rect, TeamMember member)
    {
        if (member.Character == null)
        {
            partySkin.Portrait(rect, MemberPortrait(member), false);
            return;
        }
        var portrait = member.Role == CharacterRole.Craftsman
            ? ArtisanPortrait(member.Character) : HeroPortrait(member.Character);
        partySkin.Portrait(rect, null, false);
        DrawMaskedPortrait(PartySkin.Inset(rect, rect.width * .05f), portrait);
    }

    // 复用现有的种族半身像。用固定标识选取，让同一位工匠在工位、队伍和读档后保持一致。
    private Texture2D ArtisanPortrait(GameCharacter worker)
    {
        uint index = 0;
        foreach (var c in worker.id ?? worker.displayName ?? "") index = unchecked(index * 31 + c);
        string id = (worker.race, index % 3) switch
        {
            (UnitRace.Dwarf, 0) => "dwarf_blacksmith",
            (UnitRace.Dwarf, 1) => "dwarf_mechanic_apprentice",
            (UnitRace.Elf, 0) => "elf_chanter",
            (UnitRace.Elf, 1) => "elf_nature_child",
            (UnitRace.Human, 0) => "human_mage_apprentice",
            (UnitRace.Human, 1) => "human_ranger",
            _ => ProfessionRegistry.NomadId(worker.race)
        };
        return ProfessionPortrait(id);
    }

    private Texture2D MemberPortrait(TeamMember member)
    {
        if (member.Unit != null) return GetUnitPortrait(member.Unit);
        if (member.Role == CharacterRole.Craftsman) return productionCharacterTexture;
        return HeroPortrait(member.Character);
    }

    // 每个职业共用一张半身像，转职后直接用新职业查找，不缓存角色或队伍的旧头像。
    private readonly Dictionary<string, Texture2D> heroPortraits = new();

    private Texture2D HeroPortrait(GameCharacter hero)
    {
        if (hero == null) return playerTexture;
        string id = hero.professionId;
        if (string.IsNullOrEmpty(id))
            id = hero.profession == "游民" ? ProfessionRegistry.NomadId(hero.race)
                : ProfessionRegistry.FindByName(hero.profession)?.id ?? ProfessionRegistry.NomadId(hero.race);
        return ProfessionPortrait(id);
    }

    private Texture2D ProfessionPortrait(string id)
    {
        if (heroPortraits.TryGetValue(id, out var portrait)) return portrait;
        portrait = Resources.Load<Texture2D>("UI/Heroes/" + id);
        if (portrait) unitBusts.Add(portrait);
        else portrait = playerTexture;
        heroPortraits[id] = portrait;
        return portrait;
    }

    // 简略和详细模式共用同一组栏位。窄屏给肖像和属性预留空间，技能独立滚动。
    private static (Rect info, Rect equipment, Rect skills) MemberColumns(Rect body, bool worker)
    {
        const float gap = 12f;
        // 工匠没有装备，生产技能可用属性栏以外的全部空间。
        float skillWidth = worker ? body.width - 468f - gap : Mathf.Clamp(body.width * 0.245f, 200f, 320f);
        Rect skills = new Rect(body.xMax - skillWidth, body.y, skillWidth, body.height);
        body.xMax = skills.x - gap;
        if (worker) return (body, default, skills);

        float width = Mathf.Min(body.width - gap - 270f, body.width * 0.515f);
        width = Mathf.Min(width, Mathf.Min(body.height * 2.1f, 548f));
        Rect equipment = new Rect(body.xMax - width, body.y, width, body.height);
        body.xMax = equipment.x - gap;
        return (body, equipment, skills);
    }

    private void DrawTeamMemberInfo(Rect rect)
    {
        partySkin.Panel(rect);
        TeamMember member = InspectedMember;
        if (!member.Present)
        {
            partySkin.Empty(rect, "选择下方兵牌查看属性和技能");
            return;
        }
        GameUnit unit = member.Unit;
        GameCharacter person = member.Character;
        bool worker = member.Role == CharacterRole.Craftsman;
        string type = unit != null ? unit.OnLoan ? "租借编队" : "普通编队" : worker ? "工匠" : "英雄";
        PlayerTeam owner = inspectLower ? lowerTeam : upperTeam;
        memberTextStyle = partySkin.body;
        memberHeadingStyle = partySkin.section;
        Rect body = new Rect(rect.x + 12f, rect.y + 51f, rect.width - 24f, rect.height - 59f);
        var columns = MemberColumns(body, worker);
        float barWidth = rect.width >= 1020 ? 600 : 478;
        Rect armament = new Rect(rect.xMax - 222 - barWidth, rect.y + 10f, barWidth, 32f);
        float titleWidth = (worker ? rect.xMax - 224f : armament.x) - rect.x - 18f;
        string title = $"{member.Name}  ·  {type} / {owner.Name}";
        if (partySkin.heading.CalcSize(new GUIContent(title)).x > titleWidth)
            title = $"{member.Name} · {type}";
        if (partySkin.heading.CalcSize(new GUIContent(title)).x > titleWidth) title = member.Name;
        GUI.Label(new Rect(rect.x + 14f, rect.y + 10f, titleWidth, 32f), title, partySkin.heading);
        if (worker)
        {
            SkillMark(new Rect(rect.xMax-178,rect.y+14,24,24),member.Character);
            if (Step == Lesson.Hammer && member.Character.id == SmithId)
                Guide(new Rect(rect.xMax-150,rect.y+10,134,32),"打开初始工匠的技能树。",8);
            if (partySkin.Button(new Rect(rect.xMax - 150f, rect.y + 10f, 134f, 32f), "查看技能树", true))
                showCraftTree = true;
        }
        else
        {
            if (partySkin.Button(new Rect(rect.xMax - 214f, rect.y + 10f, 92f, 32f), "简略", !showCombatDetails))
                showCombatDetails = false;
            if (partySkin.Button(new Rect(rect.xMax - 116f, rect.y + 10f, 100f, 32f), "详细", showCombatDetails))
                showCombatDetails = true;
            DrawMemberEquipment(columns.equipment, armament, member);
        }
        PartySkin.Fill(new Rect(rect.x + 12f, rect.y + 46f, rect.width - 24f, 1f), PartySkin.Rule);
        DrawMemberSkills(columns.skills, member, !worker && showCombatDetails);
        body = columns.info;
        if (!worker && showCombatDetails)
        {
            if (unit != null) DrawDetailedCatalogUnit(body, unit, false);
            else DrawHeroDetails(body);
            return;
        }

        bool stacked = body.height >= 300f && !worker;
        float size = stacked ? Mathf.Min(170f, body.height - 189f) : Mathf.Min(body.width - 204f, body.width * 0.34f, body.height * 0.7f);
        Rect portrait = stacked
            ? new Rect(body.center.x - size / 2, body.y + 4f, size, size)
            : new Rect(body.x + 2f, body.center.y - size / 2, size, size);
        DrawMemberMedallion(portrait, member);
        Rect stats = body;
        if (stacked)
        {
            stats.xMin += 14f;
            stats.xMax -= 14f;
            stats.yMin = portrait.yMax + 6f;
        }
        else
        {
            stats.xMin = portrait.xMax + 6f;
            stats.yMin += Mathf.Max(0f, (stats.height - (worker ? 98f : 165f)) / 2f);
        }
        GUI.Label(new Rect(stats.x, stats.y, stats.width, 23f),
            unit != null ? $"{unit.RaceLabel}   {unit.rank}阶   {unit.PositionLabel}" : CharacterProfessionLabel(person),
            memberHeadingStyle);
        GUI.Label(new Rect(stats.x, stats.y + 23f, stats.width, 22f),
            unit != null ? $"兵力 {unit.formationCount}/{unit.maxFormationCount}   负伤 {unit.injuredCount}" :
            !worker && person.IsInjured
                ? (DistrictMode ? $"疗养中 · {person.RestTurns} 次结算后可参战" : playerTeams.AtBase(owner) ? $"基地疗养中 · 剩余 {Mathf.CeilToInt(person.BaseRecoveryRemaining / CityEconomy.GameDayDurationSeconds)} 天" : "负伤 · 返回基地疗养")
                : CharacterSummary(person), memberTextStyle);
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
            float step = Mathf.Min(27f, (stats.height - 48f) / 5);
            void MeterRow(int row, string label, int current, int max, Color tint)
            {
                float y = stats.y + 47f + row * step;
                GUI.Label(new Rect(stats.x, y, 38f, step), label, memberTextStyle);
                PartySkin.Meter(new Rect(stats.x + 40f, y + step / 2 - 4f, stats.width - 132f, 8f), current, max, tint);
                GUI.Label(new Rect(stats.xMax - 90f, y, 90f, step), $"{Mathf.Min(current, max)}/{max}", partySkin.caption);
            }
            MeterRow(0, "生命", hp, maxHp, new Color32(190, 81, 55, 255));
            MeterRow(1, "士气", morale, maxMorale, PartySkin.Teal);
            string[] values =
            {
                $"攻击  {statsActor?.attackPower ?? unit.attackPower + gear.attackPower}",
                $"物防  {statsActor?.physicalDefense ?? unit.physicalDefense + gear.physicalDefense}",
                $"魔攻  {statsActor?.magicPower ?? unit.magicPower + gear.magicPower}",
                $"魔防  {statsActor?.magicDefense ?? unit.magicDefense + gear.magicDefense}",
                $"速度  {statsActor?.speed ?? unit.speed + gear.speed}",
                $"护盾  {statsActor?.shield ?? unit.shield + gear.shield}"
            };
            for (int i = 0; i < values.Length; i++)
            {
                float y = stats.y + 47f + (2 + i / 2) * step;
                if (i % 4 == 0) PartySkin.Fill(new Rect(stats.x, y, stats.width, step), new Color32(173, 128, 68, 26), 3f);
                GUI.Label(new Rect(stats.x + 4f + i % 2 * stats.width / 2, y, stats.width / 2 - 4f, step), values[i], memberTextStyle);
            }
        }
    }



    private void DrawMemberSkills(Rect body, TeamMember member, bool detailed)
    {
        GameUnit unit = member.Unit;
        GameCharacter person = member.Character;
        bool worker = member.Role == CharacterRole.Craftsman;
        PartySkin.Fill(new Rect(body.x - 6f, body.y, 1f, body.height), PartySkin.Rule);
        float traits = TraitRow(person, body.y, body.width, false);
        if (traits > 0)
        {
            GUI.BeginGroup(body);
            TraitRow(person, 0, body.width, true);
            GUI.EndGroup();
            body.yMin += traits;
        }
        Rect skills = new Rect(body.x, body.y + 25f, body.width, body.height - 25f);
        GUI.Label(new Rect(skills.x, body.y, skills.width, 23f), worker ? "生产技能" : "战斗技能", memberHeadingStyle);
        var entries = unit != null ? unit.skills : person.skills;
        SkillType kind = worker ? SkillType.Production : SkillType.Combat;
        memberSkillRows.Clear();
        if (worker && !detailed)
            ProductionSkillTreeRegistry.CollectLowerTiers(entries, lowerProductionTiers);
        var sets = detailed && person != null && !worker ? new List<string>() : null;
        var resonance = sets == null ? null : DecorationRegistry.EvaluateResonance(person.equipmentSlots, sets);
        float labelWidth = skills.width - 18f - 52f;
        float height = 0f;
        foreach (GameSkill skill in entries)
        {
            if (skill == null || skill.type != kind) continue;
            if (worker && !detailed && (skill.level <= 0 || lowerProductionTiers.Contains(skill.id))) continue;
            bool unlocked = unit != null ? unit.IsSkillUnlocked(skill) : person.IsSkillUnlocked(skill);
            string text = unlocked ? skill.DisplayLabel : skill.DisplayLabel + "（未激活）";
            if (worker && ProductionSkillTreeRegistry.FindNode(skill.id) is { } node &&
                node.branchId != "equipment_specialization" && !ArtisanGrowth.IsTalentBranch(node.branchId))
                text = $"{node.displayName}  ·  {node.tier}阶";
            if (worker && ArtisanGrowth.Effect(skill.id, skill.level) is string bonusText)
                text += $"  ·  {bonusText}";
            if (person != null && HeroSkills.Find(skill.id) is HeroSkillDefinition heroSkill)
                text = detailed ? skill.DisplayLabel + "\n" + heroSkill.Detail(person.rank, resonance, person.trait.Bonus(TraitId.灵感))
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
            float rowHeight = Mathf.Max(48f, memberTextStyle.CalcHeight(new GUIContent(text), labelWidth) + 12f);
            memberSkillRows.Add((skill, text, rowHeight));
            height += rowHeight;
        }
        string summary = sets != null && sets.Count > 0 ? "装饰套装\n" + string.Join("\n", sets) : null;
        if (unit != null) summary = TroopTactics.Description(TroopTactics.Role(unit.id));
        if (person != null && !worker)
        {
            var gems = person.GemSkills;
            if (gems.Count > 0)
            {
                string text = detailed ? string.Join("\n", gems.ConvertAll(g => g.Describe(resonance, person.trait.Bonus(TraitId.灵感)))) :
                    string.Join("、", gems.ConvertAll(g => g.Ability.art.ToString()));
                summary = (summary == null ? "" : summary + "\n") + "宝石技能\n" + text;
            }
        }
        float summaryHeight = summary == null ? 0f :
            memberTextStyle.CalcHeight(new GUIContent(summary), skills.width - 18f) + 6f;
        height += summaryHeight;
        if (height <= 0f)
        {
            GUI.Label(new Rect(skills.x, skills.y, skills.width, 24f),
                worker ? "尚未学习技能，点击「查看技能树」分配技能点。" : "暂无技能", memberTextStyle);
            return;
        }
        bool canTrain = detailed && person != null && !worker && person.rank > 0 &&
            (inspectLower ? lowerTeam : upperTeam)?.encounter == null;
        var promotions = canTrain && person.level >= HeroGrowth.MaxLevel
            ? ProfessionRegistry.FindPromotions(person.professionId) : null;
        if (promotions != null) height += 32f * promotions.Count;
        Rect content = new Rect(0f, 0f, skills.width - 18f, height);
        memberSkillScroll = GUI.BeginScrollView(skills, memberSkillScroll, content);
        float y = 0f;
        if (promotions != null)
        {
            foreach (var next in promotions)
            {
                var choice = new Rect(0, y, content.width, 29f);
                bool promote = partySkin.Button(choice, $"转职 · {next.name}", true);
                if (choice.width >= 172f)
                    DrawMaskedPortrait(new Rect(4, y + 1f, 27, 27), ProfessionPortrait(next.id));
                if (promote)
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
            PartySkin.Fill(new Rect(0f, y + row.height - 1, content.width, 1f), PartySkin.Rule);
            Rect icon = new Rect(1f, y + 4f, 40f, 40f);
            if (worker && ProductionSkillTreeRegistry.FindNode(row.skill.id) is { } node)
            {
                DrawProductionIcon(icon, node, row.skill.level);
                if (GUI.Button(new Rect(0f, y, content.width, row.height), GUIContent.none, GUIStyle.none))
                {
                    SelectArtisanPage(node.tree, IsSpecialization(node));
                    selectedArtisanNode = node;
                    revealArtisanSelection = true;
                    showCraftTree = true;
                }
            }
            else partySkin.Skill(icon, row.skill);
            GUI.Label(new Rect(48f, y, labelWidth, row.height), row.text, memberTextStyle);
            y += row.height;
        }
        if (summary != null)
            GUI.Label(new Rect(0, y, content.width, summaryHeight), summary, memberTextStyle);
        GUI.EndScrollView();
    }

    private static readonly string[] technologyNames = { "队伍数量", "战斗容量", "英雄容量" };
    private static readonly string[] technologyDetails =
    {
        "增加一个队伍名额。返回基地后，在队伍栏组建新队伍。",
        "只扩充所选队伍，普通编队与英雄共用战斗名额。",
        "所选队伍可多带一名英雄，仍受战斗总容量限制。",
    };

    private BlessingKind divineTab;
    private static readonly string[] researchTabs = { "队伍编制", "铁匠铺", "神明赐福", "营造", "行会", "仓储" };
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
            Technology.BattleUses => ("不落战旗", "所有队伍共享的赐福场数 1 → 2 → 3。"),
            Technology.BattlePower => ("雷霆战意", "暴击率 +15% → +20% → +25%，暴击伤害 +20% → +30% → +40%。"),
            Technology.BattleCharge => ("战鼓回响", charge),
            Technology.AbundanceDuration => ("长夏之歌", "丰饶赐福作用于接下来完成的 1 → 2 → 3 单访客任务。"),
            Technology.AbundancePrice => ("金穗满仓", "访客任务的金币、谢礼、贡献和声望 ×2 → ×2.5 → ×3。"),
            Technology.AbundanceCharge => ("丰饶之角", charge),
            Technology.LuckDuration => ("星夜未央", "幸运持续时间 1 → 2 → 3 回合。"),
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
        var goldLine = PartySkin.Teal;
        var darkLine = PartySkin.Rule;
        var track = new Rect(area.x + 16f, area.center.y - 1, spacing * (before + after), 2);
        ShopFill(track, darkLine);
        track.width = spacing * before;
        if (before > 0) ShopFill(track, goldLine);
        for (int i = 0; i <= before + after; i++)
        {
            int amount = i < before ? start + i * step : Mathf.Min(limit, level + (i - before) * step);
            Rect node = new Rect(area.x + i * spacing, area.y, 32, area.height);
            ShopFill(node, i <= before ? goldLine : darkLine, 6);
            ShopFill(ShopInset(node, 1.5f), i == before ? PartySkin.Gold :
                i < before ? PartySkin.Teal : PartySkin.Cream, 5);
            GUI.Label(node, amount.ToString(), i == before ? partySkin.onGold : i < before ? partySkin.onJade : partySkin.dim);
        }
    }

    private void DrawGlobalTechnology(Rect rect)
    {
        var tree = playerTeams.TechnologyTree;
        float tabWidth = Mathf.Min(142, rect.width / (researchTabs.Length + 1.5f));
        for (int i = 0; i < researchTabs.Length; i++)
        {
            if (Step is Lesson.Counter or Lesson.Processing && technologyGroup != 1 && i == 1)
                Guide(new Rect(rect.x+i*tabWidth,rect.y,tabWidth-6,34),"打开工坊科技。");
            if (partySkin.Button(new Rect(rect.x + i * tabWidth, rect.y, tabWidth - 6, 34),
                DistrictMode && i==0 ? "驻军" : researchTabs[i],
                false, technologyGroup == i) && technologyGroup != i)
            {
                technologyGroup = i;
                technologyScroll = Vector2.zero;
            }
        }
        bool divine = technologyGroup == 2;
        if (technologyGroup == 0 && !DistrictMode)
        {
            if (researchTeam == null || researchTeam.IsBase) researchTeam = playerTeams.TeamCount > 0 ? playerTeams.FirstTeam : null;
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
                if (partySkin.Button(tab, caption, team == researchTeam))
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
                if (Step is Lesson.Counter or Lesson.Processing && counterTab == (Step == Lesson.Counter) && counterTab != counterResearch)
                    Guide(tab,counterTab ? "切换到商店柜台。" : "切换到工艺工位。");
                if (partySkin.Button(tab, counterTab ? "商店柜台" : "工艺产能",
                    counterTab == counterResearch) && counterTab != counterResearch)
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
                if (partySkin.Button(tab, BlessingName(kind) + "之神", divineTab == kind))
                {
                    divineTab = kind;
                    technologyScroll = Vector2.zero;
                }
                DrawBlessingIcon(new Rect(tab.x + 6, tab.y + 1, 36, 36), kind);
            }
            rect.yMin += 48;
        }
        Rect viewport = new Rect(rect.x, rect.y + 46f, rect.width, Mathf.Max(1f, rect.height - 48f));
        partySkin.Panel(viewport);
        viewport = PartySkin.Inset(viewport, 10);
        bool stations = technologyGroup == 1 && !counterResearch;
        int count = technologyGroup == 0 ? (DistrictMode ? 1 : technologyNames.Length + 1) :
            stations ? BlacksmithWorkshopSystem.FunctionCount : divine ? 3 : technologyGroup >= 4 ? 2 : 1;
        Rect content = new Rect(0, 0, viewport.width - 18f, count * ResearchRowHeight);
        technologyScroll = GUI.BeginScrollView(viewport, technologyScroll, content);
        for (int index = 0; index < count; index++)
        {
            var function = (BlacksmithFunction)index;
            bool logistics = technologyGroup == 0 && (DistrictMode || index == technologyNames.Length);
            var tech = logistics ? Technology.Logistics : technologyGroup == 0 ? (Technology)index :
                stations ? GlobalTechnology.Station(function) : Technology.Counter;
            string title = logistics ? "全局  ·  军需统筹" : technologyGroup == 0 ? technologyNames[index] :
                stations ? BlacksmithFunctionRules.Label(function) + "产能" : "访客柜台";
            string detail = logistics
                ? $"基地与全队维护费每级降低 {GlobalTechnology.LogisticsStep}%，最高 25%，当前减免 {GlobalTechnology.PayrollScale - tree.PayrollFactor}%。"
                : technologyGroup == 0 ? technologyDetails[index] : stations
                ?  $"当前 {blacksmithWorkshop.DailyCapacity(function)} 产能 / 天。每级增加 120，只影响该工艺。"
                : "增加一个柜台并扩充委托簿。下回合接待新访客。";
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
            else if (technologyGroup == 4)
            {
                tech = index == 0 ? Technology.GuildContracts : Technology.GuildBoard;
                title = index == 0 ? "多方缔约" : "行会联络网";
                detail = index == 0 ? "所有行会与领主府共用的接取上限 +1。" : "每个组织每期新发委托 +1，下一期生效。";
            }
            else if (technologyGroup == 5)
            {
                tech = index == 0 ? Technology.MaterialStacks : Technology.WarehouseSlots;
                title = index == 0 ? "分级封装" : "库房扩建";
                int current = InventorySystem.StorageLimit(tech, tree[tech]);
                detail = index == 0 ? $"基地和各队同种同品质材料限一格，当前 {current} 件，每级 +50。" :
                    $"基地仓库当前 {current} 格，每级增加 50 格。";
            }
            PlayerTeam target = GlobalTechnology.IsTeamCapacity(tech) ? researchTeam : null;
            if (target != null) title = $"{target.Name}  ·  {title}";
            else if (tech == Technology.Teams) title = "全局  ·  队伍数量";
            int value = tree.Level(tech, target);
            int limit = GlobalTechnology.Limit(tech);
            int cost = tree.ResearchCost(tech, target);
            bool maxed = value >= limit;
            Rect row = new Rect(0, index * ResearchRowHeight, content.width, 94f);
            if (index > 0) PartySkin.Fill(new Rect(4, row.y - 3, row.width - 8, 1), PartySkin.Rule);
            Rect symbol = new Rect(12, row.y + 12, 70, 70);
            if (divine) DrawBlessingIcon(PartySkin.Inset(symbol, -5f), divineTab);
            else
            {
                var emblem = technologyGroup switch
                {
                    0 => index switch { 0 => PartySkin.Emblem.Banner, 1 => PartySkin.Emblem.Swords,
                        2 => PartySkin.Emblem.Shield, _ => PartySkin.Emblem.Forge },
                    4 => PartySkin.Emblem.Book,
                    1 when !stations => PartySkin.Emblem.Book,
                    1 => function switch
                    {
                        BlacksmithFunction.Forging => PartySkin.Emblem.Forge,
                        BlacksmithFunction.Crafting => PartySkin.Emblem.Armor,
                        BlacksmithFunction.Processing => PartySkin.Emblem.Shield,
                        BlacksmithFunction.Socketing => PartySkin.Emblem.Gem,
                        BlacksmithFunction.Enchanting => PartySkin.Emblem.Orb,
                        _ => PartySkin.Emblem.Banner
                    },
                    _ => PartySkin.Emblem.Build
                };
                partySkin.DrawEmblem(symbol, emblem);
            }
            GUI.Label(new Rect(98, row.y + 6f, row.width - 315f, 25f),
                $"{title}    {value} / {limit}", partySkin.section);
            GUI.Label(new Rect(98, row.y + 30f, row.width - 315f, 28f),
                detail, smallStyle);
            DrawTechnologyLevels(new Rect(98, row.y + 61f, row.width - 325f, 23f), tech, value);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !maxed && gold >= cost;
            string label = maxed ? "已达上限" : gold < cost ? $"金币不足 · 需 {cost:N0}" :
                stations ? $"+120  ·  {cost:N0} 金币" : $"研究 +{tree.ResearchGain(tech, target)}  ·  {cost:N0} 金币";
            if (Step == Lesson.Counter && tech == Technology.Counter || Step == Lesson.Processing && tech == Technology.Processing)
                Guide(new Rect(row.xMax-202,row.y+24,182,44),Step == Lesson.Counter ? "研究第二个柜台。" : "解锁加工工艺。");
            if (partySkin.Button(new Rect(row.xMax - 202f, row.y + 24f, 182f, 44f), label, true))
                if (tree.Research(tech, ref gold, target))
                {
                    if (technologyGroup == 5)
                    {
                        inventory.UpgradeStorage();
                        foreach (var team in playerTeams.Teams)
                            if (!team.IsBase) team.Bag.CollectPending();
                    }
                    SavePlayerTeams();
                }
            GUI.enabled = enabled;
        }
        GUI.EndScrollView();
    }
}
