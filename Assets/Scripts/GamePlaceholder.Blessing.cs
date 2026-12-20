using UnityEngine;

public sealed partial class GamePlaceholder
{
    private static readonly BlessingKind[] BlessingKinds =
        { BlessingKind.Forge, BlessingKind.Battle, BlessingKind.Abundance, BlessingKind.Luck };
    private readonly Texture2D[] blessingIcons = new Texture2D[BlessingKinds.Length];

    private static string BlessingName(BlessingKind kind) => kind switch
    {
        BlessingKind.Forge => "锻造",
        BlessingKind.Battle => "战斗",
        BlessingKind.Abundance => "丰饶",
        BlessingKind.Luck => "幸运",
        _ => ""
    };

    private static Rect GetBlessingRect(Rect viewport)
    {
        float cell = Mathf.Clamp(viewport.height * .095f, 64f, 86f);
        float width = Mathf.Min(cell * BlessingKinds.Length, viewport.width - 120f);
        float left = viewport.xMax - 16f - width;
        float top = left < viewport.center.x + 260f ? viewport.y + 50f : viewport.y + 12f;
        return new Rect(left, top, width, width / BlessingKinds.Length);
    }

    private void DrawBlessingIcon(Rect rect, BlessingKind kind)
    {
        int index = (int)kind;
        if (blessingIcons[index] == null)
            blessingIcons[index] = Resources.Load<Texture2D>("UI/Blessings/" + kind);
        float fraction = (float)craftBlessing.ChargeFor(kind) / craftBlessing.CapacityFor(kind);
        if (fraction > 0f)
            GUI.DrawTexture(ShopInset(rect, -rect.width * 0.28f), navigationGlowTexture,
                ScaleMode.ScaleToFit, true, 0f, new Color(1f, 1f, 1f, fraction), 0f, 0f);
        Color tint = craftBlessing.Ready(kind) || craftBlessing.InEffect(kind)
            ? Color.white : Color.Lerp(new Color(0.82f, 0.86f, 0.9f), Color.white, fraction);
        if (blessingIcons[index] != null)
            GUI.DrawTexture(rect, blessingIcons[index], ScaleMode.ScaleToFit, true, 0f, tint, 0f, 0f);
        else GUI.Label(rect, BlessingName(kind), mapLabelStyle);
    }

    private string BlessingMeterText => $"{craftBlessing.Charge}/{craftBlessing.CapacityFor(BlessingKind.Forge)}";
    private bool blessingPanelOpen;

    private static string BlessingTime(float seconds)
    {
        int left = Mathf.CeilToInt(seconds);
        return $"{left / 60}:{left % 60:00}";
    }

    private void DrawBlessingPanel(Rect viewport)
    {
        const float w = 748, h = 416;
        ShopFill(viewport, new Color32(4, 8, 14, 156), 0f);
        float scale = Mathf.Min(1f, viewport.width / (w + 20f), viewport.height / (h + 20f));
        Matrix4x4 previous = GUI.matrix;
        GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), viewport.center);
        GUI.BeginGroup(new Rect(viewport.center - new Vector2(w, h) * 0.5f, new Vector2(w, h)));
        try
        {
            Rect panel = new Rect(0, 0, w, h);
            partySkin.Panel(panel);
            GUI.Label(new Rect(24, 14, 160, 32), "神明赐福", headingStyle);
            GUI.Label(new Rect(172, 19, 485, 26), "生效期间仅该神明暂停充能   ·   在全局科技中升级", labelStyle);
            GUI.DrawTexture(new Rect(24, 56, w - 48, 1), navigationDividerTexture);
            if (PageCloseButton(panel)) blessingPanelOpen = false;

            bool Row(float y, BlessingKind kind, string effect, string detail, string status = null, float height = 76)
            {
                ShopFill(new Rect(20, y, w - 40, height), new Color32(192, 148, 69, 36), 6f);
                DrawBlessingIcon(new Rect(24, y + 4, 68, 68), kind);
                int charge = craftBlessing.ChargeFor(kind);
                GUI.Label(new Rect(98, y + 9, 122, 29), BlessingName(kind) + "之神", headingStyle);
                GUI.Label(new Rect(97, y + 36, 104, 20), $"{charge} / {craftBlessing.CapacityFor(kind)}", partySkin.caption);
                DrawProgressBar(new Rect(97, y + 58, 104, 4), (float)charge / craftBlessing.CapacityFor(kind));
                bool ready = craftBlessing.Ready(kind) && status == null;
                int cost = CraftBlessing.Cost(kind);
                string action = status ?? (ready ? $"开启一次" : "充能不足");
                GUI.Label(new Rect(224, y + 9, 380, 30), effect, labelStyle);
                GUI.Label(new Rect(225, y + 43, 380, 23), detail, smallStyle);
                bool enabled = GUI.enabled;
                GUI.enabled = enabled && ready;
                bool clicked = GUI.Button(new Rect(w - 134, y + 9, 98, 36), action, mapInfoButtonStyle);
                GUI.enabled = enabled;
                GUI.Label(new Rect(w - 138, y + 47, 106, 20), $"每次 {cost} 点", partySkin.caption);
                return clicked;
            }

            var b = craftBlessing;
            if (Row(74, BlessingKind.Forge, $"接下来 {b.ForgeUses} 件装备的品质评分 +{b.ForgeBonus:0.##}",
                $"精良及以上每件 +{b.ChargeRate(BlessingKind.Forge):0.##} 点   ·   可用 {b.Available} 次，预留 {b.Reserved} 次",
                b.Remaining > 0 ? "生效中" : null) && b.TryActivate())
                notice = $"锻造之神已赐福，接下来 {b.ForgeUses} 件装备品质评分 +{b.ForgeBonus:0.##}。";

            bool pending = b.InEffect(BlessingKind.Battle);
            if (Row(158, BlessingKind.Battle, $"全局生效 {b.BattleUses} 场，暴击率 +{b.CritChance}%，暴击伤害 +{b.CritDamage}%",
                pending ? $"剩余 {b.BattlesLeft} 场，各队共享" : $"胜利时击败战力 ×0.015，最多 50 点 ×{b.ChargeRate(BlessingKind.Battle):0.##}",
                pending ? "生效中" : null) && b.TryActivateBattle())
                notice = $"战斗之神已赐福，所有队伍共享 {b.BattlesLeft} 场。";

            if (Row(242, BlessingKind.Abundance, $"铁匠铺顾客来访速度 ×1.5，售价 +{b.SaleBonus}%",
                $"持续 {b.AbundanceDuration} 秒   ·   售卖充能 ×{b.ChargeRate(BlessingKind.Abundance):0.##}，每件最多 3 点",
                b.AbundanceSeconds > 0 ? BlessingTime(b.AbundanceSeconds) : null) && b.TryActivateAbundance())
                notice = $"丰饶之神已赐福，铁匠铺加成持续 {b.AbundanceDuration} 秒。";
            if (Row(326, BlessingKind.Luck, $"获得宝箱时有 {b.DoubleChestChance}% 概率获得双倍宝箱",
                $"持续 {b.LuckDuration} 秒   ·   每获得一个新宝箱 +{CraftBlessing.ChargePerChest * b.ChargeRate(BlessingKind.Luck):0.##} 点",
                b.LuckSeconds > 0 ? BlessingTime(b.LuckSeconds) : null)
                && b.TryActivateLuck())
                notice = $"幸运之神已赐福，{b.LuckDuration} 秒内获得宝箱有 {b.DoubleChestChance}% 概率获得双倍。";
        }
        finally
        {
            GUI.EndGroup();
            GUI.matrix = previous;
        }
    }

    // 图纸、工位与铁匠铺总览共用同一状态，生效期间不可暂停或反复开启。
    private void DrawCraftBlessing(Rect area)
    {
        if (GUI.Button(area, GUIContent.none, GUIStyle.none)) craftBlessing.TryActivate();
        bool ready = craftBlessing.CanActivate;
        bool hover = ready && GUI.enabled && area.Contains(Event.current.mousePosition);
        ShopFill(area, hover ? new Color32(38, 125, 125, 255) : PartySkin.Teal, 5f);
        string text = ready ? $"开启后 {craftBlessing.ForgeUses} 次 +{craftBlessing.ForgeBonus:0.##}" :
            craftBlessing.Remaining == 0 ? $"充能 {BlessingMeterText}" :
            $"可用 {craftBlessing.Available}  预留 {craftBlessing.Reserved}";
        GUI.Label(area, $"锻造之神  ·  {text}", ready ? partySkin.bright : mapLabelStyle);
        DrawProgressBar(new Rect(area.x + 4f, area.yMax - 4f, area.width - 8f, 3f), craftBlessing.Fraction);
    }

    private void DrawBlessingMeter(Rect viewport)
    {
        Rect area = GetBlessingRect(viewport);
        float width = area.width / BlessingKinds.Length;
        for (int i = 0; i < BlessingKinds.Length; i++)
        {
            var kind = BlessingKinds[i];
            Rect cell = new Rect(area.x + width * i, area.y, width, area.height);
            if (GUI.Button(cell, GUIContent.none, GUIStyle.none))
            {
                blessingPanelOpen = true;
            }
            if (Event.current.type != EventType.Repaint) continue;
            DrawBlessingIcon(new Rect(cell.x + 1, cell.y, width - 2, width - 2), kind);
            int charge = craftBlessing.ChargeFor(kind);
            if (GUI.enabled && cell.Contains(Event.current.mousePosition))
            {
                float top = area.yMax + 6;
                Rect tip = new Rect(area.xMax - 222, top, 222, 48);
                ShopFill(tip, PartySkin.Teal, 6f);
                GUI.Label(new Rect(tip.x, tip.y + 3, tip.width, 21),
                    $"{BlessingName(kind)}之神  ·  充能 {charge}/{craftBlessing.CapacityFor(kind)}", mapLabelStyle);
                GUI.Label(new Rect(tip.x, tip.y + 23, tip.width, 21),
                    craftBlessing.InEffect(kind) ? "生效中 · 暂停充能" :
                    $"已储备 {charge / CraftBlessing.Cost(kind)} 次 · 点击查看", mapLabelStyle);
            }
        }
    }
}
