using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private ShortContract shortSelection;

    private void SupplyCeiling(float w, float y)
    {
        if (partySkin.Button(new Rect(w - 266, y, 39, 33), "−") && supplyCap > EquipmentQuality.Damaged) supplyCap--;
        GUI.Label(new Rect(w - 226, y, 163, 33), "交付上限 · " + EquipmentQualityRules.Label(supplyCap), partySkin.strong);
        if (partySkin.Button(new Rect(w - 62, y, 39, 33), "+") && supplyCap < EquipmentQuality.Holy) supplyCap++;
    }

    private void DrawOrder(WorldLocation city, float w, float y, Fealty.Supply line, bool active,
        ShortContract levy = null, int index = 0)
    {
        bool gear = line != null;
        string id = gear ? line.recipe : levy.materials[index];
        var def = line?.Definition;
        int done = gear ? line.delivered : levy.submitted[index];
        int target = gear ? line.required : 50;
        Rect icon = new(24, y, 51, 51);
        DrawResource(icon, id);
        HallValue(icon, "×" + target);
        int stock = gear ? SupplyCount(line, supplyCap) : SupplyBag.GetItems().Where(x =>
            x.item?.definitionId == id && x.item.quality >= ItemQuality.Normal).Sum(x => x.quantity);
        if (done + stock >= target) RequirementCheck(icon);
        string name = gear ? $"{def.rank} 阶  {(line.exact ? def.displayName : def.category)}" : ItemRegistry.Find(id).displayName;
        string grade = !gear ? "普通及以上" : line.minimum == EquipmentQuality.Damaged ? "品质不限" :
            EquipmentQualityRules.Label(line.minimum) + "及以上";
        GUI.Label(new Rect(92, y, w - 305, 26), $"{name}    ·    {grade}     {done}/{target}", partySkin.section);
        string hint = gear ? (line.exact ? "指定图纸" : "参考图纸") + "  " + def.displayName +
            (inventory.Blueprints.HasBlueprint(id) ? "" : "（未学会）") + "   ·   " : "";
        GUI.Label(new Rect(92, y + 26, w - 305, 24), hint + $"可交 {stock} 件", partySkin.hint);
        if (!active) return;
        int n = Mathf.Min(target - done, stock);
        if(gear && n>0 && fealty.Find(0)?.orders.Contains(line)==true) Mark(Hint.Supply,new Rect(w-197,y+5,175,40));
        if (PactButton(new Rect(w - 197, y + 5, 175, 40), done >= target ? "已交齐" : $"交付 {n} 件", n > 0))
        {
            int sent = gear ? SupplyLord(city, line, supplyCap) : SubmitLevy(city, levy, index);
            oathMessage = $"已交付 {name} ×{sent}。";
        }
    }

    private void DrawShortTerms(WorldLocation city, ShortContract job, float w, float h)
    {
        bool active = fealty.temporary.active.Contains(job);
        var term = ShortContract.Terms[(int)job.kind];
        var symbol = Seal.Militia + (int)job.kind;
        HallGlyph(new Rect(22, 73, 58, 58), symbol);
        GUI.Label(new Rect(96, 73, w - 121, 27), job.Title + "契约    ·    " + (active ?
            $"第 {job.period}/{job.Periods} 期    ·    本期已发 {job.Collected} 贡献点" : $"{job.Periods} 期 × {job.Length} 天"), partySkin.heading);
        GUI.Label(new Rect(96, 102, w - 121, 32), term.benefit, partySkin.body);
        GUI.Label(new Rect(22, 142, 65, 32), "权利", partySkin.section);
        HallStamp(75, 140, Seal.Daily, "+" + job.Income, "每日贡献");
        HallStamp(170, 140, Seal.Standing, "+" + term.standing, "履约声望");
        switch (job.kind)
        {
            case ShortKind.Militia: HallStamp(265, 140, Seal.Levy, "3×20", "基础材料", term.prize); break;
            case ShortKind.Uniform: HallStamp(265, 140, Seal.Trial, "×5", "升星卷轴", term.prize, EquipmentBlueprintItemRules.ScrollId); break;
            case ShortKind.Trial: HallStamp(265, 140, Seal.Trial, "×1", "二阶图纸", term.prize); break;
            case ShortKind.Mine: HallStamp(265, 140, Seal.Mine, "×1", "一阶原石"); break;
            case ShortKind.Muster: HallStamp(265, 140, Seal.Troops, "70%", "征用费用", term.benefit); break;
            case ShortKind.Hunt: HallStamp(265, 140, Seal.Hunt, "×30", "动物材料", term.prize); break;
            default: HallStamp(265, 140, Seal.Chest, "×1", "小型宝箱", term.prize); break;
        }
        GUI.Label(new Rect(375, 148, w - 398, 69), job.Completed ? "已发放  " + job.receipt : term.prize, partySkin.body);
        PartySkin.Fill(new Rect(22, 235, w - 44, 1), PartySkin.Rule);
        GUI.Label(new Rect(22, 248, w - 300, 34), "义务    ·    " + (job.delivery.orders.Count > 0 ?
            "仅限自制、完好、未上锁的装备" : $"进度  {job.Done}/{job.Goal}"), partySkin.section);
        GUI.Label(new Rect(22, 285, w - 44, 39), term.task, partySkin.body);
        if (job.delivery.orders.Count > 0)
        {
            SupplyCeiling(w, 248);
            for (int i = 0; i < job.delivery.orders.Count; i++) DrawOrder(city, w, 330 + i * 63, job.delivery.orders[i], active);
        }
        else if (job.kind == ShortKind.Levy)
        {
            for (int i = 0; i < 2; i++) DrawOrder(city, w, 330 + i * 63, null, active, job, i);
        }
        else
        {
            HallStamp(14, 334, symbol, job.kind == ShortKind.Hunt ? $"{job.victories}/2" : $"{job.Done}/{job.Goal}", job.Title,
                ready:job.kind == ShortKind.Hunt ? job.victories >= 2 : job.Done >= job.Goal);
            if (job.kind == ShortKind.Hunt) HallStamp(120, 334, Seal.Levy, $"{job.harvested}/30", "采集兽材",ready:job.harvested>=30);
            if (active && job.camp != null && !job.Completed && partySkin.Button(new Rect(135, 345, 185, 42), "定位营地", true))
            {
                if (DistrictMode)
                {
                    ClearResponseSelection(districtEvents.At(city)?.entries.Find(e => e.guards?.camp == job.camp));
                    activeBuildingIndex = AdventurePage;
                    return;
                }
                CloseCityInterface();
                var view = GetMapViewport();
                pan = Vector2.zero;
                pan = ClampPan(view.size * .5f - MapPointToScreen(TileCenter(job.camp.warband.tile), GetMapRect(view)), view);
                ApplySelection(new SelectionOption { type = SelectionTargetType.Warband, warband = job.camp.warband });
            }
        }
        HallGlyph(new Rect(22, h - 115, 36, 36), job.Completed ? Seal.Daily : Seal.Penalty);
        GUI.Label(new Rect(72, h - 117, w - 95, 42), job.Completed ? "本期已达标，剩余天数继续发放贡献点。" :
            $"到期未完成将扣回本期已发贡献点的 150%（整期 {(job.Income * job.Length * 3 + 1) / 2} 点），另扣 0–15 声望。", partySkin.body);
        Rect action = new(22, h - 59, 203, 40);
        if (active) GUI.Label(new Rect(22, h - 59, w - 44, 40), $"第 {job.Deadline} 回合末结算    ·    " +
            (job.period == job.Periods ? "本期结束后自动终止" : "结算后开始下一期"), partySkin.section);
        else
        {
            bool free = fealty.temporary.active.Count < ShortLimit;
            if (PactButton(action, free ? "签署契约" : "短期契约名额已满", free)) SignShort(city, job);
        }
    }
}
