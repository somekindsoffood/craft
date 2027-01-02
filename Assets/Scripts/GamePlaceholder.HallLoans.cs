using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private PlayerTeam loanRecipient;
    private GameUnit hallUnit;

    private void DrawHallLoans(WorldLocation city, float w, float h)
    {
        bool member = OwnLord(city);
        var teams = playerTeams.Teams.Where(t => CanReceiveLoan(city, t)).ToList();
        if (!teams.Contains(loanRecipient)) loanRecipient = teams.Contains(activeTeam) ? activeTeam : teams.FirstOrDefault();
        var candidates = member ? UnlockedTroops(city, GetOrCreateCityBuildingSystem(city))
            .Select(plan => (plan, unit: UnitRegistry.Units.FirstOrDefault(u => u.id == plan.unitId)))
            .Where(c => c.unit != null).ToList() : new();
        var loans = fealty.loans;
        if (!loans.Exists(l => l.unit == hallUnit) && !candidates.Exists(c => c.unit == hallUnit))
            hallUnit = loans.FirstOrDefault()?.unit ?? candidates.FirstOrDefault().unit;
        for (int col = 0; col < 2; col++)
        {
            bool borrowed = col == 0;
            int count = borrowed ? loans.Count : candidates.Count;
            float width = HallList(col, h, borrowed ? "已征用" : "可征用", count, 109,
                borrowed ? "暂无征用单位" : member ? "本城尚未解锁兵种" : "请先效忠该势力");
            for (int i = 0; i < count; i++)
            {
                GameUnit u = borrowed ? loans[i].unit : candidates[i].unit;
                if (HallRow(i, 109, width, u == hallUnit, u.displayName, $"{u.rank} 阶    ×{u.formationCount}",
                    Seal.Troops, unit: u))
                {
                    hallUnit = u;
                    oathMessage = null;
                }
            }
            GUI.EndScrollView();
        }
        w = HallSheet(w, h).width;
        if (hallUnit == null)
        {
            HallGlyph(new Rect(w / 2 - 70, h / 2 - 129, 140, 140), Seal.Requisition);
            GUI.Label(new Rect(18, h / 2 + 28, w - 36, 32), member ? "当前没有可征用的单位" : $"签署{Fealty.Titles[0]}后，可用贡献点招募本城兵种。", partySkin.strong);
            if (!member && partySkin.Button(new Rect(w / 2 - 95, h / 2 + 83, 190, 42), "查看效忠契约", true)) ResetHallPage(0);
            GUI.EndGroup();
            return;
        }
        var unit = hallUnit;
        var loan = loans.Find(l => l.unit == unit);
        var holder = loan == null ? null : Holder(loan);
        var plan = candidates.Find(c => c.unit == unit).plan;
        int power = Fealty.Power(unit);
        int price = loan?.power ?? LoanPrice(unit);
        GUI.Label(new Rect(0, 24, w, 36), $"{unit.displayName}    ·    {unit.rank} 阶", partySkin.strong);
        GUI.DrawTexture(new Rect(w / 2 - 130, 65, 260, 260), GetUnitPortrait(unit), ScaleMode.ScaleToFit);
        GUI.Label(new Rect(0, 326, w, 32), plan?.buildingName ?? $"当前编入    {holder?.Name}", partySkin.strong);
        float x = w / 2 - 299;
        HallStamp(x, 376, Seal.Troops, "×" + unit.formationCount, "编队人数");
        HallStamp(x + 101, 376, Seal.Wounded, unit.injuredCount.ToString(), "伤员");
        HallStamp(x + 202, 376, Seal.Power, power.ToString(), "战力");
        HallStamp(x + 303, 376, Seal.Equipment, $"{unit.TotalArmamentPercent:0}%", "武装度");
        HallStamp(x + 404, 376, Seal.Credit, price.ToString(), price < power ? "折后征用费" : "征用费用");
        HallStamp(x + 505, 376, Seal.Daily, $"{(double)(loan?.CostBasis ?? price) / Fealty.RentDivisor:0.###}", "每日维护");
        GUI.Label(new Rect(20, h - 139, w - 40, 32), loan != null ? "归还后移除编队及配发装备，不退还贡献点。" :
            $"直接招募满编新兵，不占训练场名额。每回合维护为征用费的 1/{Fealty.RentDivisor}。", partySkin.caption);
        if (loan != null)
        {
            bool busy = holder?.encounter != null || AssignedUnit(unit) || loan.recalled;
            if (PactButton(new Rect(w / 2 - 105, h - 89, 210, 46), busy ? "派遣或战斗中" : "归还单位", !busy))
            {
                loan.recalled = true;
                SettleReturns();
                oathMessage = $"已归还 {unit.displayName}。";
            }
        }
        else
        {
            if (PactButton(new Rect(w / 2 - 237, h - 89, 222, 46), loanRecipient == null ? "暂无可用队伍" :
                $"编入   {loanRecipient.Name}" + (teams.Count > 1 ? "   ›" : ""), teams.Count > 1, false))
                loanRecipient = teams[(teams.IndexOf(loanRecipient) + 1) % teams.Count];
            if (PactButton(new Rect(w / 2, h - 89, 237, 46), price > fealty.Credit ? "贡献点不足" : $"征用   −{price:N0}",
                price <= fealty.Credit && loanRecipient != null && !loans.Exists(l => l.recalled)))
                oathMessage = RecruitWithCredit(city, plan.id, loanRecipient) != null ?
                    $"已将 {unit.displayName} 编入{loanRecipient.Name}，消耗 {price} 贡献点。" : "暂时无法征用。";
        }
        GUI.EndGroup();
    }
}
