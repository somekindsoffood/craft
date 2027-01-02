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
        bool ready = craftBlessing.Ready(kind);
        float fraction = (float)craftBlessing.StoredCharge(kind) / craftBlessing.CapacityFor(kind);
        if (ready) BlessingHalo(rect);
        Color tint = ready || craftBlessing.InEffect(kind)
            ? Color.white : Color.Lerp(new Color(0.82f, 0.86f, 0.9f), Color.white, fraction);
        if (blessingIcons[index] != null)
            GUI.DrawTexture(rect, blessingIcons[index], ScaleMode.ScaleToFit, true, 0f, tint, 0f, 0f);
        else GUI.Label(rect, BlessingName(kind), mapLabelStyle);
    }

    private bool blessingPanelOpen;

    private void BlessingHalo(Rect icon)
    {
        if (Event.current.type != EventType.Repaint) return;
        float pulse = .5f + .5f * Mathf.Sin(Time.realtimeSinceStartup * 3.4f);
        partySkin.Glow(icon.center,icon.width*(2.15f+.22f*pulse),new Color(1f,.64f,.08f,.91f));
        partySkin.Glow(icon.center,icon.width*1.62f,new Color(1f,.94f,.48f,.82f));
        var ring = PartySkin.Inset(icon,1);
        GUI.DrawTexture(ring,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,
            new Color(1f,.88f,.39f,.78f+.22f*pulse),2f,ring.width/2);
    }

    private void DrawBlessingPanel(Rect viewport, bool inShop=false)
    {
        const float w=942,h=450;
        if(!inShop) ShopFill(viewport, new Color32(4, 8, 14, 156), 0f);
        float scale = Mathf.Min(1f, viewport.width / (w + 20f), viewport.height / (h + 20f));
        Matrix4x4 previous = GUI.matrix;
        GameUi.ScaleAt(scale, viewport.center);
        GUI.BeginGroup(new Rect(viewport.center - new Vector2(w, h) * 0.5f, new Vector2(w, h)));
        try
        {
            Rect panel = new Rect(0, 0, w, h);
            StockLedger.Board(panel,68,h-17);
            var b = craftBlessing;
            LedgerHeading(new Rect(0,0,w-100,68),AtelierIcon.Divine,"神灵技能",
                $"发展阶段 {b.DevelopmentStage:0.##}    ·    同阶图纸掌握 30% 达到该阶段    ·    赐福生效期间该神暂停充能");
            if(WorkshopCards.CloseButton(LedgerCloseArea(panel,68)))
            {
                if(inShop) shopOverlay=ShopOverlay.None;
                else blessingPanelOpen=false;
            }

            bool Row(float y, BlessingKind kind, string effect, string detail, string status = null)
            {
                y+=9;
                if(y>90) StockLedger.Seam(24,y-4,w-48);
                bool ready = b.Ready(kind);
                if (ready)
                {
                    ShopFill(new Rect(20,y+2,w-40,72),new Color32(255,196,60,55),12);
                    ShopFill(new Rect(19,y+14,4,48),new Color32(246,179,48,238),2);
                }
                DrawBlessingIcon(new Rect(27,y+5,66,66),kind);
                double charge = b.StoredCharge(kind);
                GUI.Label(new Rect(98, y + 9, 122, 29), BlessingName(kind) + "之神", headingStyle);
                GUI.Label(new Rect(94, y + 36, 126, 20), $"{charge:0.###} / {b.CapacityFor(kind)}", partySkin.caption);
                partySkin.MasteryBar(new Rect(94,y+56,120,11),(float)charge/b.CapacityFor(kind));
                int cost = CraftBlessing.Cost(kind);
                string action = status ?? (ready ? "开启赐福" : "充能不足");
                GUI.Label(new Rect(238, y + 9, w-403, 30), effect, labelStyle);
                GUI.Label(new Rect(238, y + 43, w-403, 23), detail, smallStyle);
                bool enabled = GUI.enabled;
                GUI.enabled = enabled && ready;
                bool clicked=WorkshopChoice(new Rect(w-152,y+9,117,36),action,ready);
                GUI.enabled = enabled;
                GUI.Label(new Rect(w-158,y+47,130,20), status != null ? "暂停充能" :
                    ready ? $"可用 {b.ChargeFor(kind)/cost} 次" : $"每次 {cost} 点", partySkin.caption);
                return clicked;
            }

            double forgeRate=b.ForgeRate(blacksmithWorkshop?.Forge.Incense==true);
            string GainFor(EquipmentQuality q) => (CraftBlessing.ForgeCharge(q)*forgeRate).ToString("0.####");
            if (Row(74, BlessingKind.Forge, $"接下来 {b.ForgeUses} 件装备的品质评分 +{b.ForgeBonus:0.##}",
                b.Remaining>0 ? $"本次还可使用 {b.Available} 次，队列已预留 {b.Reserved} 次" :
                $"合格 +{GainFor(EquipmentQuality.Qualified)}   优质 / 精良 +{GainFor(EquipmentQuality.Fine)}   史诗 / 传说 +{GainFor(EquipmentQuality.Epic)}   神话 / 圣灵 +{GainFor(EquipmentQuality.Holy)}",
                b.Remaining > 0 ? $"剩余 {b.Remaining} 件" : null) && b.TryActivate())
                notice = $"锻造之神已赐福，接下来 {b.ForgeUses} 件装备品质评分 +{b.ForgeBonus:0.##}。";

            bool pending = b.InEffect(BlessingKind.Battle);
            if (Row(158, BlessingKind.Battle, $"全局生效 {b.BattleUses} 场，暴击率 +{b.CritChance}%，暴击伤害 +{b.CritDamage}%",
                $"获胜并击败 {b.BattleReference:0} 战力约 +{10*b.ChargeRate(BlessingKind.Battle):0.#} 点    ·    单场最多 +{20*b.ChargeRate(BlessingKind.Battle):0.#} 点",
                pending ? $"剩余 {b.BattlesLeft} 场" : null) && b.TryActivateBattle())
                notice = $"战斗之神已赐福，所有队伍共享 {b.BattlesLeft} 场。";

            if (Row(242, BlessingKind.Abundance, $"接下来 {b.AbundanceUses} 单访客任务奖励 ×{b.AbundanceMultiplier:0.#}",
                $"按订单价值充能，每单 {b.MinVisitorCharge*b.ChargeRate(BlessingKind.Abundance):0.##}–{10*b.ChargeRate(BlessingKind.Abundance):0.##} 点    ·    连单与谢礼另计",
                b.OrdersLeft > 0 ? $"剩余 {b.OrdersLeft} 单" : null) && b.TryActivateAbundance())
                notice = $"丰饶之神已赐福，接下来 {b.OrdersLeft} 单访客任务奖励 ×{b.VisitorMultiplier:0.#}。";
            double Gain(ChestSize size) => CraftBlessing.ChargePerChest(size) * b.ChargeRate(BlessingKind.Luck);
            string size = TreasureChest.SizeLabel(b.BonusChestSize);
            if (Row(326, BlessingKind.Luck, $"接下来获得的 {b.LuckUses} 个宝箱，各额外赠送同类同阶的{size}宝箱",
                $"含购买和兑换    小 +{Gain(ChestSize.Small):0.##}    中 +{Gain(ChestSize.Medium):0.##}    大 +{Gain(ChestSize.Large):0.##}    超大 +{Gain(ChestSize.Huge):0.##}",
                b.LuckyChestsLeft > 0 ? $"剩余 {b.LuckyChestsLeft} 次" : null)
                && b.TryActivateLuck())
                notice = $"幸运之神已赐福，接下来获得的 {b.LuckyChestsLeft} 个宝箱各赠同类同阶的{size}宝箱。";
        }
        finally
        {
            GUI.EndGroup();
            GUI.matrix = previous;
        }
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
            double charge = craftBlessing.StoredCharge(kind);
            if (GUI.enabled && cell.Contains(Event.current.mousePosition))
            {
                float top = area.yMax + 6;
                Rect tip = new Rect(area.xMax - 222, top, 222, 48);
                ShopFill(tip, PartySkin.Teal, 6f);
                GUI.Label(new Rect(tip.x, tip.y + 3, tip.width, 21),
                    $"{BlessingName(kind)}之神  ·  充能 {charge:0.###}/{craftBlessing.CapacityFor(kind)}", mapLabelStyle);
                GUI.Label(new Rect(tip.x, tip.y + 23, tip.width, 21),
                    craftBlessing.InEffect(kind) ? "生效中 · 暂停充能" :
                    $"已储备 {(int)charge / CraftBlessing.Cost(kind)} 次 · 点击查看", mapLabelStyle);
            }
        }
    }
}
