using UnityEngine;

public sealed partial class GamePlaceholder
{
    private void DrawHallMissions(WorldLocation city, float w, float h)
    {
        var accepted = missionManager.GetAccepted(city);
        var available = missionManager.GetAvailable(city);
        if (!accepted.Contains(selectedMission) && !available.Contains(selectedMission))
            selectedMission = lessonOrder != null && (accepted.Contains(lessonOrder) || available.Contains(lessonOrder))
                ? lessonOrder : accepted.Count > 0 ? accepted[0] : available.Count > 0 ? available[0] : null;

        for (int col = 0; col < 2; col++)
        {
            var list = col == 0 ? accepted : available;
            float width = HallList(col, h, col == 0 ? "已领取委托" : "可领取委托", list.Count, 91,
                col == 0 ? "尚未领取委托" : "暂无新委托");
            for (int i = 0; i < list.Count; i++)
            {
                var m = list[i];
                string note = m.IsComplete ? "可以领奖" : m.expiresDay == int.MaxValue ? "长期有效" : m.expiresDay <= BuildingDay ? "本回合截止" :
                    $"剩余 {m.expiresDay - BuildingDay} 回合";
                if (m.type == MissionType.DistrictAid && !m.IsComplete && CommissionTarget(m) is DistrictIncident goal &&
                    districtEvents.At(city).Plan(goal) is DistrictOrder order)
                    note = $"驻军 {order.Left(Today)} 回合后出发";
                if(m.commission is LordCommission job)
                    note=m.IsComplete?"可以领奖":m.IsAccepted?$"完成 {job.Finished}/{job.Required} · 第 {m.expiresDay+1} 回合截止":
                        (job.operation?.Timing(Today) ?? $"{job.Days} 回合 · 贡献 {job.credit}");
                if(m.commission?.Staged==true && !m.IsComplete)
                    note=$"{m.commission.Finished}/{m.commission.Total} 档 · 第{m.commission.operation.executeDay}回合";
                if (HallRow(i, 91, width, selectedMission == m, m.title, note, Seal.Commission, m))
                {
                    CloseLordChoice();
                    selectedMission = m;
                    missionNotice = null;
                }
            }
            GUI.EndScrollView();
        }
        var detail=new Rect(HallStep*2,0,w-HallStep*2,h);
        if(selectedMission?.commission!=null) DrawLordOrder(detail,selectedMission);
        else DrawMissionDetail(detail);
    }

    private void DrawHallReward(float y, float width, MissionReward reward)
    {
        float x = 0;
        void Grant(Seal icon, int count, string label)
        {
            if (count <= 0) return;
            HallStamp(x, y, icon, "+" + count, label);
            x += 105;
        }
        Grant(Seal.Gold, reward.gold, "金币");
        Grant(Seal.Standing, reward.reputation, "势力声望");
        Grant(Seal.Experience, reward.experience, "任务经验");
        if (!string.IsNullOrEmpty(reward.extraSummary))
            GUI.Label(new Rect(x + 8, y, width - x - 12, 76), reward.extraSummary, partySkin.body);
    }
}
