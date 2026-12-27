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
        var candidates = mapWarbands.Where(a => member && SuppliesFrom(a) && (a.isGarrison || !DistrictMode && a.isFieldArmy))
            .SelectMany(a => a.Members.Where(u => CanLend(a, u)).Select(u => (army: a, unit: u))).ToList();
        var loans = fealty.loans;
        if (!loans.Exists(l => l.unit == hallUnit) && !candidates.Exists(c => c.unit == hallUnit))
            hallUnit = loans.FirstOrDefault()?.unit ?? candidates.FirstOrDefault().unit;
        for (int col = 0; col < 2; col++)
        {
            bool borrowed = col == 0;
            int count = borrowed ? loans.Count : candidates.Count;
            float width = HallList(col, h, borrowed ? "已征用" : "可征用", count, 109,
                borrowed ? "暂无征用单位" : member ? "没有可征用的驻军" : "请先效忠该势力");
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
            GUI.Label(new Rect(18, h / 2 + 28, w - 36, 32), member ? "当前没有可征用的单位" : "签署基础效忠契约后，可征用所属势力的驻军。", partySkin.strong);
            if (!member && partySkin.Button(new Rect(w / 2 - 95, h / 2 + 83, 190, 42), "查看效忠契约", true)) ResetHallPage(0);
            GUI.EndGroup();
            return;
        }
        var unit = hallUnit;
        var loan = loans.Find(l => l.unit == unit);
        var holder = loan == null ? null : Holder(loan);
        var army = candidates.Find(c => c.unit == unit).army;
        int power = Fealty.Power(unit);
        int price = loan?.power ?? LoanPrice(unit);
        GUI.Label(new Rect(0, 24, w, 36), $"{unit.displayName}    ·    {unit.rank} 阶", partySkin.strong);
        GUI.DrawTexture(new Rect(w / 2 - 130, 65, 260, 260), GetUnitPortrait(unit), ScaleMode.ScaleToFit);
        GUI.Label(new Rect(0, 326, w, 32), army?.displayName ?? $"当前编入    {holder?.Name}", partySkin.strong);
        float x = w / 2 - 299;
        HallStamp(x, 376, Seal.Troops, "×" + unit.formationCount, "编队人数");
        HallStamp(x + 101, 376, Seal.Wounded, unit.injuredCount.ToString(), "伤员");
        HallStamp(x + 202, 376, Seal.Power, power.ToString(), "战力");
        HallStamp(x + 303, 376, Seal.Equipment, $"{unit.TotalArmamentPercent:0}%", "武装度");
        HallStamp(x + 404, 376, Seal.Credit, price.ToString(), price < power ? "折后征用费" : "征用费用");
        HallStamp(x + 505, 376, Seal.Daily, $"{(double)(loan?.CostBasis ?? price) / Fealty.RentDivisor:0.###}", "每日维护");
        GUI.Label(new Rect(20, h - 139, w - 40, 32), loan != null ? "归还时一并交还配发装备，保留战损。" :
            $"以贡献点征用整支编队，日维护为征用费的 1/{Fealty.RentDivisor}。原驻军至少保留一个可战斗单位。", partySkin.caption);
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
                oathMessage = BorrowStack(city, army, unit, loanRecipient) ?
                    $"已将 {unit.displayName} 编入{loanRecipient.Name}，消耗 {price} 贡献点。" : "暂时无法征用。";
        }
        GUI.EndGroup();
    }
}
