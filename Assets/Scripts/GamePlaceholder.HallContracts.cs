using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private bool viewingBenefits;
    private Vector2 benefitScroll;
    private readonly Dictionary<Fealty.Benefit, int> benefitSelections = new();

    private void SelectCharter(int tier, ShortContract job = null)
    {
        charterPage = tier;
        shortSelection = job;
        viewingBenefits = confirmOath = false;
        oathMessage = null;
    }

    private void DrawHallContracts(WorldLocation city, float w, float h)
    {
        bool member = OwnLord(city);
        var board = fealty.temporary;
        if (member) board.Refresh(BuildingDay, settings.seed, SupplyPriority, DistrictMode);
        if (!member || shortSelection != null && !board.active.Contains(shortSelection) && !board.offers.Contains(shortSelection))
            shortSelection = null;
        for (int col = 0; col < 2; ++col)
        {
            bool current = col == 0;
            var jobs = current ? board.active : board.offers;
            var tiers = Enumerable.Range(0, 3).Where(t => (member && fealty.Find(t) != null) == current);
            int count = tiers.Count() + (member ? jobs.Count : 0);
            float width = HallList(col, h, current ? "已生效契约" : "可选契约", count, 78,
                current ? "暂无生效的契约" : "暂无新契约");
            int row = 0;
            foreach (int tier in tiers)
            {
                var p = current ? fealty.Find(tier) : null;
                if (HallRow(row++, 78, width, !viewingBenefits && shortSelection == null && tier == charterPage,
                    Fealty.Titles[tier], current ? $"已交付 {p.Delivered}/{p.Target}" : Fealty.Ranks[tier],
                    Seal.Oath + tier)) SelectCharter(tier);
            }
            if (member)
                foreach (var job in jobs)
                    if (HallRow(row++, 78, width, !viewingBenefits && shortSelection == job, job.Title,
                        current ? job.Completed ? "本期已完成" : $"进度 {job.Done}/{job.Goal}" :
                        $"{job.Periods} 期 × {job.Length} 天", Seal.Militia + (int)job.kind)) SelectCharter(0, job);
            GUI.EndScrollView();
        }
        w = HallSheet(w, h).width;
        int pending = member ? fealty.career.benefits.Count : 0;
        HallGlyph(new Rect(20, 10, 41, 41), Seal.Chest);
        GUI.Label(new Rect(72, 10, w - 396, 40), pending == 0 ? "契约奖励   ·   暂无待领" : $"待领 {pending} 份   ·   未改选时默认第一项", partySkin.section);
        if (PactButton(new Rect(w - 319, 11, 139, 38), viewingBenefits ? "返回详情" : "选择奖励",
            pending > 0 || viewingBenefits, false))
        {
            viewingBenefits = !viewingBenefits;
            confirmOath = false;
            oathMessage = null;
        }
        if (PactButton(new Rect(w - 171, 11, 151, 38), "一键领取", pending > 0)) CollectHallBenefits(city);
        PartySkin.Fill(new Rect(18, 59, w - 36, 1), PartySkin.Rule);
        if (viewingBenefits && member) DrawBenefitChoices(city, w, h);
        else if (shortSelection != null) DrawShortTerms(city, shortSelection, w, h);
        else DrawCharter(city, w, h, 68);
        GUI.EndGroup();
    }

    private void DrawCharter(WorldLocation city, float w, float h, float y)
    {
        int tier = charterPage;
        bool member = OwnLord(city);
        var pact = member ? fealty.Find(tier) : null;
        var lord = LocationFaction(city);
        bool delivery = lordPage == 1 && pact != null;
        HallGlyph(new Rect(22, y + 3, 55, 55), Seal.Oath + tier);
        GUI.Label(new Rect(91, y, w - 119, 28), Fealty.Titles[tier] + (pact == null ? "" :
            $"    ·    第 {pact.deadline} 回合末结算    ·    已交 {pact.Delivered}/{pact.Target}"), partySkin.heading);
        string description = tier switch
        {
            0 => "共享外交、禁止攻击己方。战役支援有 50% 概率强制接取，完成任一首档即可。",
            1 => "向边境哨所增援军备。需友善 50、完整履行基础契约 1 期，并学会二阶图纸。",
            2 => "为常备军提供精良军械。需信赖 200、完整履行边防契约 3 期，并能制造三、四阶装备。",
            _ => "王庭将向声望达到尊敬的工坊征集军需。具体条款尚未开放。"
        };
        GUI.Label(new Rect(91, y + 30, w - 110, 34), description, partySkin.body);
        if (tier >= 3)
        {
            HallStamp(22, y + 89, Seal.Standing, "500", "尊敬");
            return;
        }
        int bonus = tier == 0 ? fealty.signed.Contains(lord.id) ? 0 : Fealty.InitialInfluence : fealty.Bonus(tier);
        GUI.Label(new Rect(23, y + 84, 64, 34), "权利", partySkin.section);
        float x = 76;
        void Right(Seal icon, string value, string label, string tip = null)
        {
            HallStamp(x, y + 70, icon, value, label, tip);
            x += 94;
        }
        if (bonus > 0) Right(Seal.Credit, "+" + bonus, "首次签约", "每个势力仅发一次签约贡献点");
        Right(Seal.Daily, "+" + Fealty.Income[tier], "每日贡献");
        Right(Seal.Market, $"{90 - 5 * tier}%", "材料价格", "本势力交易区购买材料，折扣取最优");
        Right(Seal.Standing, "+" + Fealty.StandingGain[tier], "交齐声望");
        if (tier == 0)
        {
            Right(Seal.Troops, "", "贡献征兵", $"每日维护为征用费用的 1/{Fealty.RentDivisor}");
            Right(Seal.Alliance, "", "共享外交");
            if (!member) Right(Seal.Standing, "+" + Fealty.JoinReputation, "宣誓声望");
        }
        else
        {
            Right(Seal.Chest, "80%", "补给三选一", "交付满八成，结算时获得一份可选补给");
            if (tier == 2) Right(Seal.Troops, "+25%", "训练场兵源");
            if (!DistrictMode) Right(Seal.Route, $"{5 - tier}天", "远程采购");
        }
        PartySkin.Fill(new Rect(22, y + 162, w - 44, 1), PartySkin.Rule);
        GUI.Label(new Rect(22, y + 169, w - 290, 35), $"义务    ·    每 {Fealty.Period} 天交付自制军需{(tier==0?"、响应强制支援":"")}", partySkin.section);
        if (delivery)
        {
            SupplyCeiling(w, y + 169);
            for (int i = 0; i < pact.orders.Count; i++)
                DrawOrder(city, w, y + 211 + i * 59, pact.orders[i], true);
        }
        else
        {
            float left = 15;
            if (pact != null)
            {
                foreach (var line in pact.orders)
                {
                    HallStamp(left, y + 213, Seal.Equipment, $"{line.delivered}/{line.required}",
                        $"{line.Definition.rank}阶{line.Definition.category}", line.Definition.displayName, line.recipe,
                        line.Left<=0 || SupplyCount(line,supplyCap)>=line.Left);
                    left += 100;
                }
            }
            else
            {
                void Gear(int rank, int count, string label)
                {
                    HallStamp(left, y + 213, Seal.Equipment, "×" + count, $"{rank}阶 · {label}");
                    left += 100;
                }
                if (tier == 0) { Gear(1, 30, "不限"); Gear(1, 30, "不限"); }
                if (tier == 1) { Gear(1, 30, "合格"); Gear(2, 15, "合格"); Gear(2, 15, "合格"); }
                if (tier == 2) { Gear(2, 20, "合格"); Gear(3, 12, "合格"); Gear(3, 12, "合格"); Gear(4, 6, "优质"); }
            }
            HallStamp(left, y + 213, Seal.Penalty, "−" + (pact?.Penalty ?? Fealty.Income[tier] * 5),
                pact != null ? "预计扣除" : "最高扣除", "到期按缺额比例扣除贡献点，最多扣 5 天收入");
            GUI.Label(new Rect(24, y + 308, w - 48, 51), tier switch
            {
                0 => "每期抽取两种不同军需，每类 30 件。贡献点降到 −50 时召回全部征用单位，降到 −100 时强制解约并扣 150 声望。",
                1 => "共三类 60 件，均需合格及以上。达标后可从基础材料、加工材料和二阶小宝箱中任选一份。",
                _ => "共四类 50 件，四阶至少优质，其余至少合格。达标后可从军械库的三份补给中任选一份。"
            }, partySkin.body);
        }
        string reason = tier == 0 ? fealty.realm != null && !member ? "已效忠其他势力。" :
            !AtLord(city) || fealty.loans.Count > 0 ? "请在基地城市的领主大厅宣誓。" : null :
            member ? SigningRequirement(tier) : "请先效忠该势力。";
        string notice = pact == null ? reason ?? "签署后立即生效，每期独立结算。到期按缺额比例扣除最多 5 天的贡献点。" :
            confirmOath && tier == 0 ? $"解除全部契约将损失 {Fealty.LeaveReputation} 声望，清空军需进度和待领奖励，归还征用单位，保留贡献和欠款。" :
            $"当前缺额预计扣除 {pact.Penalty} 贡献点。"+(pact.stopAfterPeriod ? "本期结束后不续签。" : "本期结束后自动续签。");
        GUI.Label(new Rect(24, h - 110, w - 48, 45), notice, partySkin.body);
        Rect action = new(22, h - 58, 198, 40);
        Rect alt = new(232, h - 58, 158, 40);
        if (pact == null)
        {
            if (PactButton(action, "签署" + Fealty.Titles[tier], reason == null))
            {
                if (tier == 0 ? SwearOath(city) : SignContract(city, tier))
                {
                    ResetHallPage(1);
                    SelectCharter(tier);
                    oathMessage = $"已签署{Fealty.Titles[tier]}。";
                }
                else oathMessage = "暂时无法签约，请检查签约条件与战斗状态。";
            }
        }
        else if (confirmOath && tier == 0)
        {
            if (partySkin.Button(action, "确认解约", true))
            {
                EndOath(true);
                ResetHallPage(0);
                oathMessage = "已解除效忠。";
            }
            if (partySkin.Button(alt, "取消")) confirmOath = false;
        }
        else
        {
            if (lordPage == 0 && partySkin.Button(alt, "查看本期军需", true))
            {
                ResetHallPage(1);
                SelectCharter(tier);
            }
            if (tier == 0)
            {
                if (partySkin.Button(action, "解除全部契约")) confirmOath = true;
            }
            else if (partySkin.Button(action, pact.stopAfterPeriod ? "恢复续签" : "本期后停止续签"))
                pact.stopAfterPeriod = !pact.stopAfterPeriod;
        }
    }

    private int BenefitIndex(Fealty.Benefit b) => benefitSelections.TryGetValue(b, out int i) && i < b.choices.Count ? i : 0;

    private void CollectHallBenefits(WorldLocation city, Fealty.Benefit single = null)
    {
        int collected = 0;
        // ClaimBenefit 先从存档中的待领列表移除该份，再按原有背包和宝箱规则发放。
        foreach (var b in fealty.career.benefits.ToArray())
        {
            if (single != null && b != single || b.choices.Count == 0) continue;
            if (!ClaimBenefit(city, b, b.choices[BenefitIndex(b)])) continue;
            benefitSelections.Remove(b);
            ++collected;
        }
        if (fealty.career.benefits.Count == 0) viewingBenefits = false;
        oathMessage = collected > 0 ? $"已领取 {collected} 份契约奖励。" : "请在效忠势力的城市内领取。";
    }

    private void DrawBenefitChoices(WorldLocation city, float w, float h)
    {
        GUI.Label(new Rect(20, 69, w - 40, 26), "每份奖励任选一项，默认第一项。一键领取会按当前选择发放全部奖励。", partySkin.body);
        var pending = fealty.career.benefits;
        float width = w - 60;
        benefitScroll = GUI.BeginScrollView(new Rect(20, 102, w - 40, h - 122), benefitScroll,
            new Rect(0, 0, width, pending.Count * 190));
        Fealty.Benefit claim = null;
        int row = 0;
        foreach (var b in pending)
        {
            float top = row++ * 190;
            GUI.Label(new Rect(4, top, width - 156, 33), $"{Fealty.Titles[b.tier]}    ·    第 {b.day + 1} 天", partySkin.section);
            if (partySkin.Button(new Rect(width - 133, top, 132, 33), "领取本份")) claim = b;
            float step = width / Mathf.Max(1, b.choices.Count);
            for (int i = 0; i < b.choices.Count; i++)
            {
                var pack = b.choices[i];
                Rect slot = new(step * i, top + 40, step - 6, 136);
                bool selected = BenefitIndex(b) == i;
                partySkin.ChoiceFrame(slot, selected, slot.Contains(Event.current.mousePosition));
                GUI.Label(new Rect(slot.x, slot.y + 4, slot.width, 30), pack.name, selected ? partySkin.onJade : partySkin.strong);
                int columns = Mathf.Min(4, pack.items.Count);
                for (int k = 0; k < pack.items.Count; k++)
                {
                    var item = pack.items[k];
                    float size = pack.items.Count > 4 ? 42 : 51;
                    Rect icon = new(slot.center.x - columns * 28 + 4 + k % 4 * 56, slot.y + (size == 42 ? 37 : 48) + k / 4 * 46, size, size);
                    GuildIcon(icon, item);
                    HallValue(icon, "×" + item.quantity);
                    if (icon.Contains(Event.current.mousePosition)) craftTip = Describe(item, item.quantity);
                }
                if (GUI.Button(slot, GUIContent.none, GUIStyle.none)) benefitSelections[b] = i;
            }
        }
        GUI.EndScrollView();
        if (claim != null) CollectHallBenefits(city, claim);
    }
}
