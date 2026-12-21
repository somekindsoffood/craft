using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 战斗界面（观察者）：展示地图上已存在的交战状态（BattleEncounter）。
/// 战斗由 BattleEncounter 在后台按 1 秒一个单位行动的节奏推进，
/// 本界面只负责渲染阵型、日志与攻击撞击动画，不推进战斗。
/// </summary>
public sealed class BattleScreen : MonoBehaviour
{
    private const float AttackAnimSeconds = 0.6f;

    private BattleEncounter encounter;
    private BattleSystem battle;
    private BattleActor hoveredActor;
    private string leftName = "我方";
    private string rightName = "敌方";

    // 攻击撞击动画
    private float attackAnimStart = -1f;
    private int attackAnimSourceId = -1;
    private int attackAnimTargetId = -1;

    private Texture2D panelTexture;
    private Texture2D panelLightTexture;
    private Texture2D accentTexture;
    private Texture2D dividerTexture;
    private Texture2D playerIcon;
    internal Func<GameCharacter, Texture2D> HeroPortrait;
    private GUIStyle headingStyle;
    private GUIStyle labelStyle;
    private GUIStyle smallStyle;
    private GUIStyle logStyle;
    private GUIStyle buttonStyle;
    private GUIStyle statusStyle;
    private GUIStyle iconStyle;

    private Vector2 logScroll;
    private readonly Vector2[] formationScroll = new Vector2[6];
    private Action onClosed;

    /// <summary>
    /// 接管一个交战状态的显示。战斗由 encounter 在后台推进。
    /// </summary>
    public void Attach(BattleEncounter source, Action closedCallback = null)
    {
        if (source == null || source.Battle == null)
        {
            Destroy(this);
            return;
        }

        encounter = source;
        battle = source.Battle;
        leftName = source.leftName;
        rightName = source.rightName;
        onClosed = closedCallback;

        battle.EventRaised += OnBattleEvent;
        CreateTextures();
    }

    private void Awake()
    {
        Application.targetFrameRate = 60;
    }

    private void OnDestroy()
    {
        onClosed?.Invoke();
        onClosed = null;

        if (battle != null)
        {
            battle.EventRaised -= OnBattleEvent;
            battle = null;
        }
        encounter = null;

        Destroy(panelTexture);
        Destroy(panelLightTexture);
        Destroy(accentTexture);
        Destroy(dividerTexture);
        Destroy(playerIcon);
    }

    private void CreateTextures()
    {
        panelTexture = MakeSolid(new Color(0.035f, 0.043f, 0.041f, 0.99f));
        panelLightTexture = MakeSolid(new Color(0.075f, 0.086f, 0.078f, 1f));
        accentTexture = MakeSolid(new Color(0.72f, 0.55f, 0.23f, 1f));
        dividerTexture = MakeSolid(new Color(0.10f, 0.11f, 0.10f, 1f));
        playerIcon = MakeSolid(new Color(0.82f, 0.78f, 0.6f, 1f));
    }

    private static Texture2D MakeSolid(Color color)
    {
        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }

    private void EnsureStyles()
    {
        headingStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 22,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(0.96f, 0.92f, 0.79f) }
        };
        labelStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(0.92f, 0.89f, 0.82f) }
        };
        smallStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            wordWrap = true,
            normal = { textColor = new Color(0.82f, 0.80f, 0.74f) }
        };
        logStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            wordWrap = true,
            normal = { textColor = new Color(0.76f, 0.78f, 0.72f) }
        };
        buttonStyle ??= FantasyUITheme.CreateButtonStyle(15);
        statusStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(0.95f, 0.78f, 0.3f) }
        };
        iconStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 20,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(0.2f, 0.16f, 0.1f) }
        };
    }

    private void OnGUI() => DrawFrame();

    internal void DrawFrame()
    {
        EnsureStyles();
        Rect screenRect = new Rect(0f, 0f, Screen.width, Screen.height);
        Rect contentRect = FantasyUITheme.GetFullScreenContentRect(screenRect);
        GUI.BeginGroup(contentRect);
        float width = contentRect.width;
        float height = contentRect.height;

        GUI.DrawTexture(new Rect(0f, 0f, width, height), panelTexture);

        DrawHeader(width);
        hoveredActor = null;
        DrawBattlefield(width, height);
        DrawLog(width, height);
        DrawControls(width, height);
        if (hoveredActor != null)
        {
            var a = hoveredActor;
            var mouse = Event.current.mousePosition;
            string skillStatus = battle.HeroSkillStatus(a);
            if (a.trait.id != TraitId.None)
                skillStatus = $"\n特质 · {a.trait.Label}\n{a.trait.Effect}" + skillStatus;
            float tipHeight = a.isCharacter ? 188 : 166;
            foreach (char c in skillStatus) if (c == '\n') tipHeight += 22;
            Rect tip = new Rect(Mathf.Clamp(mouse.x + 14, 0, width - 312),
                Mathf.Clamp(mouse.y + 14, 56, height - tipHeight - 8), 308, tipHeight);
            GUI.DrawTexture(tip, panelTexture);
            string status = a.isCharacter
                ? $"入场生命 {a.StartingHealth}"
                : $"参战 {a.RemainingStackCount}    负伤 {a.WoundedCount}    阵亡 {a.DeadCount}";
            string speed = battle.Round > 0 ? $"本轮速度 {a.RoundSpeed}" : $"速度 {a.EffectiveSpeed}";
            GUI.Label(new Rect(tip.x + 10, tip.y + 6, tip.width - 20, tip.height - 12),
                $"{a.displayName}    士气 {a.morale}    {speed}\n{status}\n" +
                $"生命 {a.health}/{a.maxHealth}    剩余护盾 {a.TotalShield}\n" +
                $"突破 {a.breakthroughEfficiency}    守护效率 {a.guardEfficiency}    剩余 {a.ActiveGuard}\n" +
                $"暴击率 {a.criticalChance}%    暴击伤害 {a.criticalDamage}%\n" +
                $"最大回复率 {a.maxRecoveryRate}%    当前可治疗 {a.RecoverableHealth}\n" +
                $"本场已回复 {a.RecoveredHealth} / {a.RecoveryLimit}{skillStatus}", smallStyle);
        }
        if (GUI.Button(new Rect(width - 108f, 10f, 92f, 34f), InDungeon ? ExitLabel : "关闭", buttonStyle))
            ExitBattle();
        GUI.EndGroup();

        // BattleScreen is a separate OnGUI owner while an encounter is open;
        // keep it inside the same safe opening and frame it at the final layer.
        FantasyUITheme.DrawFullScreenBorder(screenRect);
    }

    private bool InDungeon => encounter?.Dungeon?.AttemptActive == true;
    private string ExitLabel => encounter?.IsArena == true && encounter.finished ? "返回竞技场" :
        !InDungeon ? "返回地图" :
        encounter.finished ? "返回地下城" : "离开地下城";

    private void DrawHeader(float width)
    {
        float headerHeight = 56f;
        GUI.DrawTexture(new Rect(0f, 0f, width, headerHeight), panelLightTexture);
        GUI.DrawTexture(new Rect(0f, headerHeight - 3f, width, 3f), accentTexture);
        string roundText = battle == null ? "战斗未开始"
            : encounter != null && encounter.finished ? (encounter.DungeonResult ?? GetResultText())
            : $"第 {battle.Round} 回合";
        GUI.Label(new Rect(0f, 4f, width, 30f), "战斗", headingStyle);
        GUI.Label(new Rect(0f, 32f, width, 20f), roundText, statusStyle);
    }

    private string GetResultText()
    {
        return encounter.resultStatus switch
        {
            BattleStatus.LeftVictory => $"{leftName} 获胜！",
            BattleStatus.RightVictory => $"{rightName} 获胜！",
            BattleStatus.Draw => "战斗平局",
            _ => "战斗结束"
        };
    }

    // ==================== 单一场地：双方兵种同台陈列 ====================

    private void DrawBattlefield(float width, float height)
    {
        float fieldTop = 62f;
        float fieldBottom = height * 0.56f;
        Rect field = new Rect(4f, fieldTop, width - 8f, fieldBottom - fieldTop);

        FantasyUITheme.DrawPanel(field);

        // 双方战队名
        float halfX = field.x + field.width * 0.5f;
        GUI.DrawTexture(new Rect(halfX - 1f, field.y + 6f, 2f, 34f), dividerTexture);
        GUI.Label(new Rect(field.x + 8f, field.y + 10f, halfX - field.x - 16f, 26f),
            leftName, labelStyle);
        GUI.Label(new Rect(halfX + 8f, field.y + 10f, field.xMax - halfX - 16f, 26f),
            rightName, labelStyle);

        Rect formations = new Rect(field.x, field.y + 38f, field.width, field.height - 46f);
        DrawFieldSide(formations, BattleTeam.Left);
        DrawFieldSide(formations, BattleTeam.Right);
    }

    private void DrawFieldSide(Rect field, BattleTeam team)
    {
        if (battle == null) return;

        float halfX = field.x + field.width * 0.5f;
        bool isLeft = team == BattleTeam.Left;
        Rect sideArea = isLeft
            ? new Rect(field.x, field.y, halfX - field.x, field.height)
            : new Rect(halfX, field.y, field.xMax - halfX, field.height);

        // 前中后排垂直排列为三列：
        // 前排靠近中线，后排远离中线；每列内的单位纵向堆叠。
        DrawFieldColumn(sideArea, team, UnitPosition.Back, "后排", 0);
        DrawFieldColumn(sideArea, team, UnitPosition.Middle, "中排", 1);
        DrawFieldColumn(sideArea, team, UnitPosition.Front, "前排", 2);
    }

    private void DrawFieldColumn(Rect sideArea, BattleTeam team, UnitPosition position,
        string columnLabel, int columnIndex)
    {
        bool isLeft = team == BattleTeam.Left;
        float labelWidth = 44f;
        float columnGap = 4f;
        float usableWidth = sideArea.width - labelWidth - columnGap * 2f;
        float columnWidth = usableWidth / 3f;

        // 左方：后排靠左、前排靠右（靠近中线）；右方：后排靠右、前排靠左
        float x = isLeft
            ? sideArea.x + labelWidth + columnGap + columnIndex * (columnWidth + columnGap)
            : sideArea.xMax - labelWidth - columnGap - columnWidth -
                columnIndex * (columnWidth + columnGap);

        // 列标题
        float titleY = sideArea.y + 4f;
        int guard = battle.GetRowGuard(team, position);
        GUI.Label(new Rect(x, titleY, columnWidth, 20f), $"{columnLabel}  守护 {guard}", smallStyle);

        var actors = GetLineActors(team, position);
        float cellWidth = columnWidth - 6f;
        float cellHeight = 82f;
        float cellGapY = 4f;
        float startY = sideArea.y + 26f;
        float height = actors.Count * (cellHeight + cellGapY);
        Rect viewport = new Rect(x, startY, columnWidth, sideArea.yMax - startY);
        bool scroll = height > viewport.height;
        if (scroll)
        {
            int slot = (isLeft ? 0 : 3) + columnIndex;
            cellWidth -= 18f;
            formationScroll[slot] = GUI.BeginScrollView(viewport, formationScroll[slot],
                new Rect(0, 0, cellWidth + 6f, height));
            x = 0f;
            startY = 0f;
        }

        for (int index = 0; index < actors.Count; index++)
        {
            BattleActor actor = actors[index];
            // 单位在列内垂直堆叠（从上到下）
            float y = startY + index * (cellHeight + cellGapY);
            Vector2 basePos = new Vector2(x + 3f, y);
            Vector2 offset = GetAttackAnimOffset(actor, isLeft);
            Rect cellRect = new Rect(basePos.x + offset.x, basePos.y + offset.y,
                cellWidth, cellHeight);
            DrawActorCell(cellRect, actor, isLeft);
        }

        if (scroll) GUI.EndScrollView();
        if (actors.Count == 0)
        {
            GUI.Label(new Rect(x + 3f, startY, cellWidth, 20f), "无", smallStyle);
        }
    }

    private List<BattleActor> GetLineActors(BattleTeam team, UnitPosition position)
    {
        var result = new List<BattleActor>();
        foreach (BattleActor actor in battle.Actors)
        {
            if (actor.team == team && actor.position == position) result.Add(actor);
        }
        return result;
    }

    private Vector2 GetAttackAnimOffset(BattleActor actor, bool isLeft)
    {
        // 仅当该单位正在攻击且当前处于撞击阶段时产生偏移
        if (attackAnimSourceId >= 0 && actor.runtimeId == attackAnimSourceId)
        {
            float t = Time.time - attackAnimStart;
            if (t < AttackAnimSeconds)
            {
                float phase = t / AttackAnimSeconds;
                float push;
                if (phase < 0.4f)
                {
                    push = Mathf.SmoothStep(0f, 1f, phase / 0.4f);
                }
                else
                {
                    push = Mathf.SmoothStep(1f, 0.2f, (phase - 0.4f) / 0.2f);
                }
                float direction = isLeft ? 1f : -1f;
                return new Vector2(direction * push * 34f, 0f);
            }
        }

        return Vector2.zero;
    }

    private void DrawActorCell(Rect rect, BattleActor actor, bool isLeft)
    {
        if (rect.Contains(Event.current.mousePosition)) hoveredActor = actor;
        bool dead = !actor.IsAlive;
        bool routed = actor.IsRouted;
        Color old = GUI.color;

        FantasyUITheme.DrawPanel(rect, true);
        Color iconColor = dead
            ? new Color(0.3f, 0.3f, 0.3f)
            : isLeft ? new Color(0.3f, 0.62f, 0.5f) : new Color(0.78f, 0.32f, 0.28f);
        GUI.color = iconColor;
        GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + 4f, rect.width - 12f, 38f), playerIcon);
        GUI.color = old;

        if (routed && !dead) GUI.color = new Color(0.6f, 0.55f, 0.5f);
        var hero = actor.SourceFormation?.character;
        var portrait = hero != null ? HeroPortrait?.Invoke(hero) : null;
        if (portrait)
        {
            if (dead) GUI.color = Color.gray;
            GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + 4f, rect.width - 12f, 38f),
                portrait, ScaleMode.ScaleToFit);
            GUI.color = old;
        }
        else
        {
            GUI.Label(new Rect(rect.x + 2f, rect.y + 6f, rect.width - 4f, 30f),
                actor.IsActive && battle.IsBlackforgeGun(actor)
                    ? (battle.Round % 2 == 0 ? "齐射" : "装填")
                    : FirstCharacter(actor.displayName), iconStyle);
        }
        GUI.Label(new Rect(rect.x + 2f, rect.y + 42f, rect.width - 4f, 18f),
            actor.displayName, smallStyle);
        GUI.Label(new Rect(rect.x + 2f, rect.y + 58f, rect.width - 4f, 16f),
            actor.isCharacter ? $"生命 {actor.health}/{actor.maxHealth}" :
                $"{actor.RemainingStackCount}/{actor.stackCount}  伤 {actor.WoundedCount}", smallStyle);
        GUI.color = old;

        // 当前行动单位高亮
        if (battle != null && battle.CurrentActor == actor && !dead)
        {
            GUI.color = new Color(1f, 0.85f, 0.3f, 0.9f);
            GUI.DrawTexture(new Rect(rect.x, rect.y, 3f, rect.height), accentTexture);
            GUI.DrawTexture(new Rect(rect.xMax - 3f, rect.y, 3f, rect.height), accentTexture);
            GUI.color = old;
        }
    }

    private static string FirstCharacter(string text)
    {
        return string.IsNullOrWhiteSpace(text) ? "?" : text.Substring(0, 1);
    }

    // ==================== 日志与操作 ====================

    private void DrawLog(float width, float height)
    {
        float logTop = height * 0.56f;
        float controlsHeight = 64f;
        Rect logArea = new Rect(4f, logTop, width - 8f, height - logTop - controlsHeight - 8f);
        FantasyUITheme.DrawPanel(logArea, true);
        GUI.Label(new Rect(logArea.x + 10f, logArea.y + 4f, 200f, 22f), "战斗日志", labelStyle);
        GUI.DrawTexture(new Rect(logArea.x + 8f, logArea.y + 28f, logArea.width - 16f, 1f), dividerTexture);

        IReadOnlyList<string> logs = encounter?.LogLines;
        int lineCount = logs?.Count ?? 0;
        Rect scrollRect = new Rect(logArea.x + 8f, logArea.y + 32f,
            logArea.width - 16f, logArea.height - 38f);
        float contentHeight = Mathf.Max(scrollRect.height, lineCount * 20f);
        Rect content = new Rect(0f, 0f, scrollRect.width - 18f, contentHeight);
        logScroll = GUI.BeginScrollView(scrollRect, logScroll, content);
        for (int i = 0; i < lineCount; i++)
        {
            GUI.Label(new Rect(0f, i * 20f, content.width, 20f), logs[i], logStyle);
        }
        GUI.EndScrollView();
        if (encounter != null && !encounter.finished && lineCount > 0)
        {
            logScroll.y = contentHeight;
        }
    }

    private void DrawControls(float width, float height)
    {
        float controlsTop = height - 60f;
        Rect bar = new Rect(4f, controlsTop, width - 8f, 54f);
        GUI.DrawTexture(bar, panelLightTexture);

        float buttonWidth = Mathf.Min(170f, (bar.width - 24f) / 3f);
        float x = bar.x + 8f;
        float y = bar.y + 8f;

        if (encounter != null && encounter.finished)
        {
            GUI.Label(new Rect(x, y, buttonWidth * 2f, 38f), GetResultText(), statusStyle);
            x += buttonWidth * 2f + 4f;
        }
        else
        {
            GUI.Label(new Rect(x, y, buttonWidth * 2f, 38f), "战斗进行中…", statusStyle);
            x += buttonWidth * 2f + 4f;
        }

        if (encounter?.EventLocation?.playerOnly == true && encounter.finished)
            GamePlaceholder.GuideArrow(new Vector2(x - 10, y + 19));
        if (GUI.Button(new Rect(x, y, buttonWidth, 38f), ExitLabel, buttonStyle))
        {
            ExitBattle();
        }
    }

    private void OnBattleEvent(BattleEvent battleEvent)
    {
        if (battleEvent == null) return;

        // 记录攻击撞击动画（普通攻击命中 / 反击）
        if ((battleEvent.type == BattleEventType.AttackHit ||
             battleEvent.type == BattleEventType.CounterAttack) &&
            battleEvent.sourceId >= 0 && battleEvent.targetId >= 0)
        {
            attackAnimSourceId = battleEvent.sourceId;
            attackAnimTargetId = battleEvent.targetId;
            attackAnimStart = Time.time;
        }
    }

    internal void ExitBattle()
    {
        // 主动离开会结束连续挑战，已经开战的一层仍由后台结算。
        if (InDungeon && !encounter.finished) encounter.Dungeon.LeaveDungeon();
        if (battle != null)
        {
            battle.EventRaised -= OnBattleEvent;
            battle = null;
        }
        encounter = null;
        Destroy(this);
    }
}
