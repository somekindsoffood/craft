using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>只观察已有遭遇。战斗时钟、选敌与结算均由 BattleEncounter 负责。</summary>
public sealed class BattleScreen : MonoBehaviour
{
    private const int RowsPerColumn = 5;
    private const int RanksPerSide = 3;
    // 每排最后一列可能没站满。20 队最多占 6 列（例如 6、6、8）。
    private const int MaxColumns = (WarbandLimits.Combat + RowsPerColumn - 1) / RowsPerColumn + RanksPerSide - 1;
    private const float NameplateSpace = 20f;
    private const float Impact = .19f, Lifetime = .69f;
    internal Func<GameCharacter, Texture2D> HeroPortrait;
    internal Func<GameUnit, Texture2D> UnitPortrait;
    private BattleEncounter encounter;
    private BattleSystem battle;
    private Action onClosed;
    private Texture2D landscape;
    private GUIStyle title, heading, label, caption, logStyle, tooltip, damageStyle, buttonStyle, followStyle;
    private Vector2 logScroll;
    private bool follow = true;
    private BattleActor hoveredActor, lastActor;
    private readonly List<float> logOffsets = new() { 0 };
    private float logWidth;
    private string firstLog;
    private static readonly Color Ink = new Color32(24, 32, 32, 247);
    private static readonly Color Brass = new Color32(222, 180, 99, 255);
    private static readonly Color Blue = new Color32(30, 103, 107, 244);
    private static readonly Color Red = new Color32(139, 55, 39, 244);
    private static readonly Color Jade = new Color32(88, 221, 176, 255);
    private static readonly Color Coral = new Color32(255, 125, 91, 255);
    private static readonly string[] Ranks = { "后排", "中排", "前排", "前排", "中排", "后排" };

    private sealed class Line
    {
        internal readonly List<BattleActor> actors = new();
        internal int Columns => Mathf.Max(1, (actors.Count + RowsPerColumn - 1) / RowsPerColumn);
    }

    private struct Motion
    {
        public BattleActor source, target;
        public float start;
        public BattleEventType type;
        public int value;
        public bool Heal => type == BattleEventType.Healed;
        public bool Miss => type == BattleEventType.AttackMissed;
    }

    private readonly Line[] lines = { new(), new(), new(), new(), new(), new() };
    private readonly List<Motion> motions = new();
    private readonly Dictionary<BattleActor, Rect> cells = new();
    private readonly Dictionary<BattleActor, Texture2D> portraits = new();
    private readonly HashSet<BattleActor> mirrored = new();
    private readonly Dictionary<BattleActor, (int hp, int count, bool routed)> beforeAction = new();
    private readonly Dictionary<int, BattleActor> byId = new();

    private static int Column(BattleActor actor) =>
        actor.team == BattleTeam.Left ? 2 - (int)actor.position : 3 + (int)actor.position;

    public void Attach(BattleEncounter source, Action closedCallback = null)
    {
        if (source?.Battle == null) { Destroy(this); return; }
        encounter = source;
        battle = source.Battle;
        onClosed = closedCallback;
        landscape = Resources.Load<Texture2D>("UI/Battlefield");
        foreach (var actor in battle.Actors)
        {
            byId[actor.runtimeId] = actor;
            lines[Column(actor)].actors.Add(actor);
            var entry = actor.SourceFormation;
            // 多数肖像面向右侧，这些兵种的原画朝左。营地编号与武装版本不影响朝向。
            bool facesLeft = entry?.unit != null && GamePlaceholder.UnitPortraitKey(entry.unit) is
                "human_thug" or "elf_forest_wolf" or "elf_mountain_giant" or "elf_moon_dragon" or
                "dwarf_gunner" or "dwarf_firework" or "dwarf_steam_tank" or "dwarf_airship";
            if (facesLeft != (actor.team == BattleTeam.Right)) mirrored.Add(actor);
            portraits[actor] = entry?.character != null ? HeroPortrait?.Invoke(entry.character) :
                entry?.unit != null ? UnitPortrait?.Invoke(entry.unit) : null;
        }
        battle.EventRaised += OnBattleEvent;
    }

    private void OnDestroy()
    {
        if (battle != null) battle.EventRaised -= OnBattleEvent;
        onClosed?.Invoke();
        onClosed = null;
    }

    private void OnBattleEvent(BattleEvent e)
    {
        if (e == null) return;
        if (e.type == BattleEventType.RoundStarted) lastActor = null;
        if (!byId.TryGetValue(e.sourceId, out var source)) return;
        if (e.type == BattleEventType.ActionStarted)
        {
            // 普攻也会发 ActionStarted。只在整次行动开始时记录血条，等打击落下再刷新。
            if (battle.Phase == BattlePhase.ActionStart)
                foreach (var a in battle.Actors)
                    beforeAction[a] = (a.health, a.RemainingStackCount, a.IsRouted);
            lastActor = source;
            return;
        }
        if (e.type is not (BattleEventType.AttackHit or BattleEventType.CounterAttack or
            BattleEventType.AttackMissed or BattleEventType.SkillTriggered or BattleEventType.Healed)) return;
        // 反击预告、施法和冷却变化的数值为零，只有实际命中才播放受击反馈。
        if (e.value <= 0 && e.type != BattleEventType.AttackMissed) return;
        if (!byId.TryGetValue(e.targetId, out var target)) return;
        float start = Time.time;
        // 同一行动内群攻并行播放，反击稍后到达，同帧同一目标的连击合计显示。
        if (e.type == BattleEventType.CounterAttack) start += .21f;
        for (int i = motions.Count - 1; i >= 0; i--)
        {
            var other = motions[i];
            if (other.source != source || other.target != target || other.type != e.type ||
                !Mathf.Approximately(start, other.start)) continue;
            other.value += e.value;
            motions[i] = other;
            return;
        }
        motions.Add(new Motion { source = source, target = target, start = start, value = e.value, type = e.type });
    }

    private void EnsureStyles()
    {
        if (title != null) return;
        title = PartySkin.Label(20, PartySkin.Cream, true, true);
        heading = PartySkin.Label(16, PartySkin.Gold, true, true);
        label = PartySkin.Label(14, PartySkin.Cream, true, true);
        caption = PartySkin.Label(12, Color.white, true, true);
        logStyle = PartySkin.Label(13, PartySkin.Cream, false, false, true);
        tooltip = PartySkin.Label(14, PartySkin.Cream, false, false, true);
        damageStyle = PartySkin.Label(22, Color.white, true, true);
        buttonStyle = FantasyUITheme.CreateButtonStyle(15);
        followStyle = new GUIStyle(buttonStyle)
        {
            fontSize = 13, wordWrap = false, padding = new RectOffset(3, 3, 0, 0),
            alignment = TextAnchor.MiddleCenter
        };
    }

    private bool InDungeon => encounter?.Dungeon?.AttemptActive == true;
    private string ExitLabel => encounter.IsArena && encounter.finished ? "返回竞技场" :
        !InDungeon ? "返回地图" : encounter.finished ? "返回地下城" : "离开地下城";

    private string Result => encounter.resultStatus switch
    {
        BattleStatus.LeftVictory => encounter.leftName + " 获胜",
        BattleStatus.RightVictory => encounter.rightName + " 获胜",
        BattleStatus.Draw => "战斗平局",
        _ => "战斗结束"
    };

    internal bool ShowTutorialExit;
    private readonly TutorialGuide tutorialGuide = new();

    private void OnGUI()
    {
        var previous = GameUi.Begin();
        int control = CraftAudio.BeginClick();
        try { DrawFrame(); }
        finally { GUI.matrix = previous; CraftAudio.EndClick(control); }
    }

    // 暂停页也在主界面的逻辑坐标中调用此方法。
    internal void DrawFrame()
    {
        if (battle == null) return;
        EnsureStyles();
        DrawScene(GameUi.Width, GameUi.Height);
    }

    private void DrawScene(float width, float height)
    {
        float foot = Mathf.Clamp(Mathf.Round(height * .135f), 88, 148);
        float bottom = height - foot;
        var field = new Rect(0, 54, width, bottom - 54);
        if (encounter.finished && !string.IsNullOrEmpty(encounter.DungeonResult))
        {
            var reward = new GUIContent(encounter.DungeonResult);
            float h = logStyle.CalcHeight(reward, width - 40) + 14;
            field.yMax -= h;
            PartySkin.Fill(new Rect(0, field.yMax, width, h), Ink);
            GUI.Label(new Rect(20, field.yMax + 7, width - 40, h - 14), reward, logStyle);
        }
        if (landscape)
        {
            // 宽屏裁切时保留上方地平线。
            float aspect = (float)landscape.width / landscape.height;
            float w = Mathf.Min(1, width / field.height / aspect);
            float h = Mathf.Min(1, field.height * aspect / width);
            GUI.DrawTextureWithTexCoords(field, landscape, new Rect((1-w)/2, 1-h, w, h));
        }
        else PartySkin.Fill(field, new Color32(114, 108, 61, 255));
        PartySkin.Fill(new Rect(0, 0, width, 55), Ink);
        PartySkin.Fill(new Rect(0, 53, width, 2), Brass);
        float half = width / 2;
        DrawSideHeader(new Rect(0, 0, half - 104, 53), BattleTeam.Left, encounter.leftName);
        DrawSideHeader(new Rect(half + 104, 0, half - 104, 53), BattleTeam.Right, encounter.rightName);
        PartySkin.Fill(new Rect(half - 101, 0, 202, 57), Brass, 8);
        PartySkin.Fill(new Rect(half - 99, 0, 198, 55), Ink, 7);
        GUI.Label(new Rect(half - 99, 0, 198, 53), encounter.finished ? "战斗结束" : $"第 {battle.Round} 回合", heading);
        hoveredActor = null;
        float time = Time.time;
        for (int i = motions.Count - 1; i >= 0; i--)
            if (time - motions[i].start >= Lifetime) motions.RemoveAt(i);
        cells.Clear();
        LayoutFormation(field, bottom - field.y);
        foreach (var pair in cells) DrawActor(pair.Key, pair.Value, time);
        foreach (var motion in motions) DrawEffect(motion, time - motion.start);
        DrawLog(new Rect(0, bottom, width, foot));
        if (hoveredActor != null) DrawTooltip(width, height);
    }

    private void DrawSideHeader(Rect r, BattleTeam team, string name)
    {
        int total = 0, alive = 0;
        foreach (var a in battle.Actors)
            if (a.team == team) { total++; if (a.IsActive) alive++; }
        bool left = team == BattleTeam.Left;
        PartySkin.Fill(r, left ? Blue : Red);
        GUI.Label(new Rect(r.x + 6, 0, r.width - 12, r.height), $"{name}    {alive} / {total}", title);
    }

    private void LayoutFormation(Rect field, float fieldHeight)
    {
        // 只按视口定尺寸，两军共用行高、列距和名牌宽度。
        float size = Mathf.Floor(Mathf.Min((field.width / 2 - 26) / (MaxColumns + 1.45f),
            (fieldHeight - 70) / RowsPerColumn - NameplateSpace));
        float cellHeight = size + NameplateSpace;
        float pitch = Mathf.Min(cellHeight, (field.height - 62) / RowsPerColumn);
        float skew = Mathf.Round(size * .13f);
        float span = skew * (RowsPerColumn - 1);
        float gap = Mathf.Round(size * .30f);
        float available = field.width / 2 - 26 - span - gap * (RanksPerSide - 1);

        int leftCols = 0, rightCols = 0, height = 1;
        for (int i = 0; i < lines.Length; i++)
        {
            int cols = lines[i].Columns;
            if (i < RanksPerSide) leftCols += cols;
            else rightCols += cols;
            height = Mathf.Max(height, (lines[i].actors.Count + cols - 1) / cols);
        }
        float step = Mathf.Floor(Mathf.Min(available / Mathf.Max(leftCols, rightCols), size * 1.32f));
        float centerY = Mathf.Round(field.center.y + 22);
        for (int side = 0; side < 2; side++)
        {
            bool left = side == 0;
            int direction = left ? 1 : -1;
            int columns = left ? leftCols : rightCols;
            float extra = (available - columns * step) / RanksPerSide;
            float x = (left ? 9 : field.width - 9) + direction * (span + extra + step) / 2;
            for (int rank = 0; rank < RanksPerSide; rank++)
            {
                int index = left ? rank : lines.Length - 1 - rank;
                var line = lines[index];
                int count = line.actors.Count, cols = line.Columns;
                float mid = x + direction * (cols - 1) * step / 2;
                DrawRankTab(index, mid, field.y + 12, step);

                // 从靠近对手的一列开始补齐，每列只移动整行。所有同一横行的肖像和血条对齐。
                int actor = 0;
                for (int col = 0; col < cols; col++)
                {
                    int rows = count / cols + (col < count % cols ? 1 : 0);
                    int firstRow = (height - rows) / 2;
                    float columnX = x + direction * (cols - 1 - col) * step;
                    for (int row = 0; row < rows; row++)
                    {
                        float offset = firstRow + row - (height - 1) * .5f;
                        float cx = columnX - direction * offset * skew;
                        float cy = centerY + offset * pitch;
                        cells[line.actors[actor++]] = new Rect(cx - step / 2, cy - cellHeight / 2, step, cellHeight);
                    }
                }
                x += direction * (cols * step + gap + extra);
            }
        }
    }

    private void DrawRankTab(int index, float mid, float y, float step)
    {
        var line = lines[index];
        float width = Mathf.Min(78, step - 5);
        var tab = new Rect(mid - width / 2, y, width, 26);
        if (line.Columns > 1)
        {
            float span = (line.Columns - 1) * step;
            PartySkin.Fill(new Rect(mid - span / 2, tab.center.y - 1, span, 2), Brass);
        }
        PartySkin.Fill(tab, Brass, 8);
        PartySkin.Fill(PartySkin.Inset(tab, 1), line.actors.Count == 0 ? Ink : index < RanksPerSide ? Blue : Red, 7);
        GUI.Label(tab, Ranks[index], label);
    }

    private void DrawActor(BattleActor actor, Rect cell, float time)
    {
        bool left = actor.team == BattleTeam.Left;
        bool acting = actor == lastActor && !encounter.finished && actor.IsActive;
        float lunge = 0, recoil = 0, flash = 0;
        float firstHit = float.PositiveInfinity;
        foreach (var motion in motions)
        {
            float t = time - motion.start;
            if (actor == motion.target) firstHit = Mathf.Min(firstHit, motion.start + Impact);
            if (t < 0 || motion.Heal) continue;
            if (actor == motion.source && t < .36f)
                lunge = Mathf.Max(lunge, Mathf.Sin(Mathf.PI * t / .36f));
            if (actor != motion.target || t < Impact || t > Impact + .27f) continue;
            float u = (t - Impact) / .27f;
            recoil = Mathf.Sin(u * Mathf.PI) * (motion.Miss ? 1.5f : 1f);
            if (!motion.Miss) flash = Mathf.Max(flash, Mathf.Max(0, 1 - u * 2));
        }

        var stateNow = (hp: actor.health, count: actor.RemainingStackCount, routed: actor.IsRouted);
        if (time < firstHit && firstHit < float.PositiveInfinity && beforeAction.TryGetValue(actor, out var prior))
            stateNow = prior;
        bool down = stateNow.hp <= 0 || stateNow.routed;
        float size = cell.height - NameplateSpace;
        float dx = (lunge * (actor.attackMethod == AttackMethod.Melee ? .28f : .12f) - recoil * .14f) * size;
        var center = new Vector2(cell.center.x + (left ? dx : -dx), cell.center.y - 10 - lunge * 7);
        var art = new Rect(Mathf.Round(center.x - size / 2), Mathf.Round(center.y - size / 2), size, size);
        float w = Mathf.Min(cell.width - 8, size + 25);
        var tag = new Rect(Mathf.Round(cell.center.x - w / 2), Mathf.Round(cell.yMax - 24), w, 22);
        bool over = GUI.enabled && (art.Contains(Event.current.mousePosition) || tag.Contains(Event.current.mousePosition));
        if (over) hoveredActor = actor;
        var baseRect = new Rect(art.x + size * .04f, art.yMax - size * .19f, size * .92f, size * .22f);
        PartySkin.Fill(baseRect, new Color32(37, 27, 17, 133), 30);
        if (acting || over || lunge > 0)
        {
            PartySkin.Fill(baseRect, PartySkin.Gold, 30);
            PartySkin.Fill(PartySkin.Inset(baseRect, 3), left ? Blue : Red, 30);
        }

        if (portraits.TryGetValue(actor, out var image) && image)
        {
            var tint = GUI.color;
            var baseColor = down ? new Color(.51f, .49f, .45f, .75f) : Color.white;
            GUI.color = Color.Lerp(baseColor, new Color(1, .31f, .26f), flash);
            float fit = Mathf.Min(art.width / image.width, art.height / image.height);
            var dimensions = new Vector2(image.width, image.height) * fit;
            var uv = mirrored.Contains(actor) ? new Rect(1, 0, -1, 1) : new Rect(0, 0, 1, 1);
            GUI.DrawTextureWithTexCoords(new Rect(art.center - dimensions * .5f, dimensions), image, uv);
            GUI.color = tint;
        }
        else GUI.Label(art, actor.displayName, label);
        string state = stateNow.hp <= 0 ? "阵亡" : stateNow.routed ? "溃退" :
            battle.IsBlackforgeGun(actor) ? (battle.Round % 2 == 0 ? "齐射" : "装填") :
            actor.isCharacter ? "英雄" : "×" + stateNow.count;
        if (acting || over || lunge > 0) PartySkin.Fill(PartySkin.Inset(tag,-2), PartySkin.Gold, 6);
        PartySkin.Fill(tag, down ? Ink : left ? Blue : Red, 5);
        DrawCaption(tag, actor.displayName, state);
        var bar = new Rect(tag.x + 4, tag.yMax - 6, tag.width - 8, 4);
        PartySkin.Fill(bar, Ink, 2);
        bar.width *= Mathf.Clamp01(stateNow.hp / (float)Mathf.Max(1, actor.maxHealth));
        if (bar.width > 0) PartySkin.Fill(bar, left ? Jade : Coral, 2);
    }

    private void DrawCaption(Rect tag, string name, string state)
    {
        if (Event.current.type != EventType.Repaint) return;
        // 狭窄列优先保留人数和状态，悬停可查看完整名称。
        float width = tag.width - 4;
        var text = new GUIContent($"{name} {state}");
        caption.fontSize = 12;
        while (caption.fontSize > 8 && caption.CalcSize(text).x > width) caption.fontSize--;
        if (caption.CalcSize(text).x > width)
        {
            text.text = name + state;
            for (int n = name.Length - 1; n > 0 && caption.CalcSize(text).x > width; n--)
                text.text = name.Substring(0, n) + "…" + state;
        }
        GUI.Label(new Rect(tag.x + 2, tag.y, width, 16), text, caption);
    }

    private static void Stroke(Vector2 from, Vector2 to, float width, Color color)
    {
        var delta = to - from;
        var previous = GUI.matrix;
        GameUi.RotateAt(Mathf.Atan2(delta.y,delta.x) * Mathf.Rad2Deg, from);
        PartySkin.Fill(new Rect(from.x, from.y - width / 2, delta.magnitude, width), color, width / 2);
        GUI.matrix = previous;
    }

    private void DrawEffect(Motion motion, float t)
    {
        if (Event.current.type != EventType.Repaint || t < 0 ||
            !cells.TryGetValue(motion.target, out var cell)) return;
        Vector2 end = cell.center - Vector2.up * 14;
        if (t < Impact)
        {
            if (motion.Heal || !cells.TryGetValue(motion.source, out var origin)) return;
            var start = origin.center - Vector2.up * 14;
            float u = t / Impact;
            Vector2 head = Vector2.Lerp(start, end, u);
            Vector2 tail = Vector2.Lerp(start, end, Mathf.Max(0, u - .17f));
            var light = motion.type == BattleEventType.SkillTriggered ? new Color(.54f,.97f,1) : PartySkin.Gold;
            Stroke(tail, head, 7, new Color(light.r,light.g,light.b,.45f));
            Stroke(tail, head, 3, light);
            PartySkin.Fill(new Rect(head.x - 4, head.y - 4, 8, 8), Color.white, 4);
            return;
        }
        float phase = (t - Impact) / (Lifetime - Impact);
        if (!motion.Miss && phase < .45f)
        {
            float radius = Mathf.Min(46, cell.height * .35f);
            Color spark = motion.Heal ? Jade : PartySkin.Gold;
            spark.a = 1 - phase / .45f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * .25f + .18f;
                var direction = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                Stroke(end + direction * (phase * 1.7f), end + direction * (phase * 1.7f + .43f), 3, spark);
            }
        }
        var number = new Rect(end.x - 72, end.y - 24 - phase * 35 + (motion.Heal ? 25 : 0), 144, 32);
        string text = motion.Miss ? "格挡" : motion.Heal ? "+" + motion.value :
            (motion.type == BattleEventType.CounterAttack ? "反击 " : "") + "−" + motion.value;
        float alpha = Mathf.Clamp01((1 - phase) * 4);
        damageStyle.normal.textColor = new Color(.12f, .06f, .04f, alpha);
        GUI.Label(number, text, damageStyle);
        number.y -= 2;
        Color color = motion.Heal ? Jade : motion.Miss ? Color.white : new Color(1,.89f,.46f);
        color.a = alpha;
        damageStyle.normal.textColor = color;
        GUI.Label(number, text, damageStyle);
    }

    private void DrawLog(Rect bar)
    {
        PartySkin.Fill(bar, Ink);
        PartySkin.Fill(new Rect(0, bar.y, bar.width, 2), Brass);
        GUI.Label(new Rect(5, bar.center.y - 31, 108, 25), "战斗日志", heading);
        if (GUI.Button(new Rect(13, bar.center.y, 92, 32), follow ? "暂停跟随" : "回到最新", followStyle))
            follow = !follow;
        var view = new Rect(119, bar.y + 10, bar.width - 367, bar.height - 18);
        var logs = encounter.LogLines;
        float contentWidth = view.width - 20;
        // 遭遇日志满 500 行后会移除头部。只有换行宽度或首行改变时才重排旧条目。
        string first = logs.Count > 0 ? logs[0] : null;
        if (logWidth != contentWidth || !ReferenceEquals(first, firstLog) || logOffsets.Count > logs.Count + 1)
        {
            logWidth = contentWidth;
            firstLog = first;
            logOffsets.Clear();
            logOffsets.Add(0);
        }
        for (int i = logOffsets.Count - 1; i < logs.Count; i++)
            logOffsets.Add(logOffsets[i] + logStyle.CalcHeight(new GUIContent(logs[i]), contentWidth) + 3);
        float total = logOffsets[logs.Count];
        float limit = Mathf.Max(0, total - view.height);
        var mouse = Event.current;
        if (view.Contains(mouse.mousePosition) && (mouse.type == EventType.ScrollWheel ||
            mouse.type == EventType.MouseDown || mouse.type == EventType.MouseDrag)) follow = false;
        if (follow) logScroll.y = limit;
        logScroll = GUI.BeginScrollView(view, logScroll, new Rect(0, 0, contentWidth, Mathf.Max(total, view.height)));
        int start = logOffsets.BinarySearch(logScroll.y);
        if (start < 0) start = Mathf.Max(0, ~start - 1);
        for (int i = start; i < logs.Count && logOffsets[i] < logScroll.y + view.height; i++)
        {
            float y = logOffsets[i], h = logOffsets[i + 1] - y;
            if (logOffsets[i + 1] > logScroll.y + 6)
                GUI.Label(new Rect(0, y, contentWidth, h), logs[i], logStyle);
        }
        GUI.EndScrollView();
        string status = encounter.finished ? Result : lastActor != null ?
            lastActor.displayName + " 行动中" : "战斗进行中";
        GUI.Label(new Rect(bar.xMax - 242, bar.center.y - 37, 236, 30), status, label);
        var exit = new Rect(bar.xMax - 195, bar.center.y, 148, 36);
        if (TutorialGuide.Enabled && ShowTutorialExit && encounter.finished && Event.current.type == EventType.Repaint)
            tutorialGuide.Draw(exit, false, ExitLabel, "教学 7 / 7　·　保卫采集队", "战斗结束，返回地图查看采集进度。");
        if (GUI.Button(exit, ExitLabel, buttonStyle)) ExitBattle();
    }

    private void DrawTooltip(float width, float height)
    {
        var a = hoveredActor;
        var mouse = Event.current.mousePosition;
        string skill = battle.HeroSkillStatus(a);
        if (a.Role != TroopRole.None) skill = "\n" + TroopTactics.Description(a.Role) + skill;
        if (a.trait.id != TraitId.None) skill = $"\n特质 · {a.trait.Label}\n{a.trait.Effect}" + skill;
        string status = a.isCharacter ? $"入场生命 {a.StartingHealth}" :
            $"参战 {a.RemainingStackCount}    负伤 {a.WoundedCount}    阵亡 {a.DeadCount}";
        string speed = battle.Round > 0 ? $"本轮速度 {a.RoundSpeed}" : $"速度 {a.EffectiveSpeed}";
        var content = new GUIContent($"{a.displayName}    士气 {a.morale}    {speed}\n{status}\n" +
            $"生命 {a.health}/{a.maxHealth}    剩余护盾 {a.TotalShield}\n" +
            $"突破 {a.breakthroughEfficiency}    守护效率 {a.guardEfficiency}    当前守护 {a.ActiveGuard}\n" +
            $"暴击率 {a.criticalChance}%    暴击伤害 {a.criticalDamage}%\n" +
            $"最大回复率 {a.maxRecoveryRate}%    当前可治疗 {a.RecoverableHealth}\n" +
            $"本场已回复 {a.RecoveredHealth} / {a.RecoveryLimit}{skill}");
        float h = Mathf.Min(height - 12, tooltip.CalcHeight(content, 314) + 24);
        var box = new Rect(Mathf.Clamp(mouse.x + 14, 4, width - 344),
            Mathf.Clamp(mouse.y + 14, 4, height - h - 6), 338, h);
        PartySkin.Fill(box, Brass, 6);
        PartySkin.Fill(PartySkin.Inset(box, 1), Ink, 6);
        GUI.Label(PartySkin.Inset(box, 12), content, tooltip);
    }

    internal void ExitBattle()
    {
        if (InDungeon && !encounter.finished) encounter.Dungeon.LeaveDungeon();
        if (battle != null) battle.EventRaised -= OnBattleEvent;
        battle = null;
        encounter = null;
        Destroy(this);
    }
}
