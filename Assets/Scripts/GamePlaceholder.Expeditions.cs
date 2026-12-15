using UnityEngine;

public sealed partial class GamePlaceholder
{
    private void DrawSiteRecruits(AdventureSite site)
    {
        int slots = playerTeams.CombatCapacity - activeTeam.CombatCount;
        GUI.Label(new Rect(320, 95, 440, 32),
            $"{activeTeam.Name}  ·  可用战斗名额  {slots} / {playerTeams.CombatCapacity}", sitePrice);
        float start = (790 - site.recruits.Count * 250 + 12) * 0.5f;
        for (int i = 0; i < site.recruits.Count; i++)
        {
            float x = start + 250 * i;
            var offer = site.recruits[i];
            var unit = offer.unit;
            FantasyUITheme.DrawPanel(new Rect(x, 138, 238, 316), true);
            GUI.Label(new Rect(x + 15, 148, 208, 35), unit.displayName, siteTitle);
            GUI.Label(new Rect(x + 16, 183, 210, 24),
                $"{unit.RaceLabel}  ·  {unit.rank} 阶  ·  {unit.formationCount} / {unit.maxFormationCount} 人", siteCaption);
            GUI.DrawTexture(new Rect(x + 42, 211, 154, 136), GetUnitPortrait(unit), ScaleMode.ScaleToFit, true);
            GUI.Label(new Rect(x + 14, 352, 208, 30),
                $"{unit.RecruitmentCost:N0} × {unit.formationCount} 人  ·  {offer.Price:N0} 金币", siteCaption);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !offer.hired && slots > 0 && gold >= offer.Price;
            string action = offer.hired ? "已招募" : slots <= 0 ? "战斗名额已满" :
                gold < offer.Price ? "金币不足" : "招募整队";
            if (GUI.Button(new Rect(x + 14, 393, 210, 44), action, buttonStyle))
                if (site.Hire(offer, SiteTime, playerTeams, activeTeam, ref gold, out siteNotice))
                    missionManager?.NotifySiteAction(site);
            GUI.enabled = enabled;
        }
    }

    private static bool HasDungeonHeroes(PlayerTeam team)
    {
        foreach (var person in team.Characters.Members)
            if (person.CanFight) return true;
        return false;
    }

    private bool StartDungeonStage(WorldLocation location)
    {
        if (!CanVisit(location) || location.site.kind != SiteKind.Dungeon) return false;
        var site = location.site;
        if (!site.BeginStage(activeTeam, location.tile, SiteTime, CreateBattleRules(), out siteNotice,
            battle => craftBlessing.ApplyToBattle(activeTeam.Number, battle))) return false;
        activeTeam.StopGathering();
        activeTeam.ClearOrder();
        activeTeam.encounter = site.DungeonBattle;
        battleEncounters.Add(site.DungeonBattle);
        notice = siteNotice;
        CloseSite();
        return true;
    }

    private void DrawDungeon(AdventureSite site)
    {
        GUI.Label(new Rect(312, 95, 448, 32),
            $"探索进度  {site.ClearedStages} / {site.stages.Count} 层", sitePrice);
        DrawProgressBar(new Rect(26, 130, 738, 5), site.ClearedStages / (float)site.stages.Count);
        float height = Mathf.Min(72f, 304f / site.stages.Count);
        for (int i = 0; i < site.stages.Count; i++)
        {
            var stage = site.stages[i];
            float y = 147 + i * height;
            bool current = stage == site.CurrentStage;
            GUI.DrawTexture(new Rect(26, y, 414, height - 5),
                current ? navigationActiveTexture : panelLightTexture);
            GUI.DrawTexture(new Rect(32, y + 3, 42, height - 11),
                GetUnitPortrait(stage.guard), ScaleMode.ScaleToFit, true);
            bool last = i == site.stages.Count - 1;
            string chance = last ? "必奖" : $"{AdventureSite.IntermediateRewardChance + craftBlessing.RewardBonus}%";
            string status = stage.awarded.HasValue ? (stage.awarded.Value ? "已获奖" : "已通关")
                : current ? "当前" : "未开启";
            GUI.Label(new Rect(81, y, 340, 21),
                $"第 {i + 1} 层  ·  {stage.guard.displayName} ×{stage.guard.formationCount}", siteText);
            GUI.Label(new Rect(332, y, 96, 21), status, sitePrice);
            string detail = stage.awarded == false ? "本层没有奖励" :
                $"{(stage.awarded == true ? "已得" : chance)}  {stage.RewardLabel}";
            GUI.Label(new Rect(81, y + 19, 356, 20), detail, siteCaption);
        }

        FantasyUITheme.DrawPanel(new Rect(452, 147, 313, 299), true);
        GUI.Label(new Rect(470, 160, 278, 30), $"{activeTeam.Name}  ·  出战英雄", siteTitle);
        int row = 0;
        foreach (var person in activeTeam.Characters.Members)
        {
            if (!person.CanFight) continue;
            float y = 198 + row++ * 46;
            GUI.DrawTexture(new Rect(468, y, 42, 42), MemberPortrait(new TeamMember(person)),
                ScaleMode.ScaleToFit, true);
            GUI.Label(new Rect(518, y, 230, 42), $"{person.displayName}  ·  {person.profession}", siteText);
        }
        GUI.Label(new Rect(469, 337, 278, 50), "普通编队与工匠留守。每层都要战斗，末层胜利必获奖励。", siteCaption);
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && site.CurrentStage != null && site.DungeonBattle == null && row > 0;
        string action = site.CurrentStage == null ? "已通关" : site.DungeonBattle != null ? "其他队伍正在挑战" :
            row == 0 ? "没有可出战的英雄" : $"挑战第 {site.ClearedStages + 1} 层";
        if (GUI.Button(new Rect(470, 392, 278, 42), action, buttonStyle) && StartDungeonStage(visitedSite))
            OpenBattleView(activeTeam.encounter);
        GUI.enabled = enabled;
    }
}
