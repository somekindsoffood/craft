using UnityEngine;

public sealed partial class GamePlaceholder
{
    private void DrawSiteRecruits(AdventureSite site)
    {
        bool local=selectedIncident?.Visit?.site==site && activeTeam==playerTeams.Base;
        int slots = activeTeam.CombatCapacity - activeTeam.CombatCount;
        CityStat(new Rect(359,95,405,32),Seal.Team,local?"加入基地驻军":
            $"{activeTeam.Name}   {slots} / {activeTeam.CombatCapacity}","可用战斗名额");
        float start = (790 - site.recruits.Count * 250 + 12) * 0.5f;
        for (int i = 0; i < site.recruits.Count; i++)
        {
            float x = start + 250 * i;
            var offer = site.recruits[i];
            var unit = offer.unit;
            partySkin.Panel(new Rect(x, 138, 238, 316), true);
            GUI.Label(new Rect(x + 15, 148, 208, 35), unit.displayName, siteTitle);
            CityStat(new Rect(x+15,183,114,28),Seal.Rank,$"{unit.RaceLabel} {unit.rank}阶","兵种");
            CityStat(new Rect(x+130,183,102,28),Seal.Troops,$"{unit.formationCount}/{unit.maxFormationCount}","人数");
            GUI.DrawTexture(new Rect(x + 42, 211, 154, 136), GetUnitPortrait(unit), ScaleMode.ScaleToFit, true);
            CityStat(new Rect(x+36,349,185,32),Seal.Gold,offer.Price.ToString("N0"),$"单价 {unit.RecruitmentCost:N0} × {unit.formationCount} 人");
            bool enabled = GUI.enabled;
            int room = PlayerTeamSystem.RecruitRoom(activeTeam,unit);
            bool fits = local || slots > 0 || room >= unit.TotalUnitCount;
            GUI.enabled = enabled && CanUseVisit(site) && !offer.hired && fits && gold >= offer.Price;
            string action = offer.hired ? "已招募" : !fits ? "战斗名额已满" :
                gold < offer.Price ? "金币不足" : room > 0 ? "招募并补员" : "招募整队";
            if (GUI.Button(new Rect(x + 14, 393, 210, 44), action, buttonStyle))
            {
                if(local)
                {
                    if(!offer.hired && gold>=offer.Price && SiteTime<site.ReadyAt &&
                        playerTeams.Recruit(activeTeam,unit.Copy())!=null)
                    {
                        offer.hired=true;
                        gold-=offer.Price;
                        siteNotice=$"{unit.displayName} ×{unit.formationCount} 已加入基地驻军。";
                        OnGuildSiteAction(site);
                    }
                }
                else if (site.Hire(offer, SiteTime, activeTeam, ref gold, out siteNotice))
                    OnGuildSiteAction(site);
            }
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
        if (!CanVisit(location) || location.site.kind is not (SiteKind.Dungeon or SiteKind.Abyss)) return false;
        var site = location.site;
        if (!site.BeginStage(activeTeam, location.tile, SiteTime, CreateBattleRules(), out siteNotice,
            craftBlessing.ApplyToBattle)) return false;
        activeTeam.StopGathering();
        activeTeam.ClearOrder();
        activeTeam.encounter = site.DungeonBattle;
        battleEncounters.Add(site.DungeonBattle);
        CraftAudio.Play(Cue.Battle);
        NotifyBattle(activeTeam);
        notice = siteNotice;
        // 交战在后台推进，玩家可随时从地下城查看。
        return true;
    }

    private void DrawDungeon(AdventureSite site)
    {
        GUI.Label(new Rect(312, 95, 448, 32),
            $"推荐 {site.RecommendedHeroTier} 阶英雄   ·   进度 {site.ClearedStages}/{site.stages.Count} 层  ·  {site.DungeonStatus}", sitePrice);
        DrawProgressBar(new Rect(26, 130, 738, 5), site.ClearedStages / (float)site.stages.Count);
        float height = Mathf.Min(72f, 304f / site.stages.Count);
        int preview = Mathf.Min(site.ClearedStages, site.stages.Count - 1);
        double chestChance = AdventureSite.IntermediateChestChance(activeTeam);
        for (int i = 0; i < site.stages.Count; i++)
        {
            var stage = site.stages[i];
            float y = 147 + i * height;
            bool current = stage == site.CurrentStage;
            var area = new Rect(26, y, 414, height - 5);
            if (area.Contains(Event.current.mousePosition)) preview = i;
            GUI.DrawTexture(area, current ? navigationActiveTexture : panelLightTexture);
            GUI.DrawTexture(new Rect(32, y + 3, 42, height - 11),
                stage.enemyHero != null ? MemberPortrait(new TeamMember(stage.enemyHero)) :
                GetUnitPortrait(stage.guards[0]), ScaleMode.ScaleToFit, true);
            bool last = i == site.stages.Count - 1;
            string status = stage.awardedSupplies.HasValue ? (stage.HasReward ? "已获奖" : "已通关")
                : !site.CanProgress ? "已封闭" : current ? "当前" : "未开启";
            GUI.Label(new Rect(81, y, 246, 21),
                $"{i + 1}  {stage.name} · {stage.guards.Count} 队" + (stage.enemyHero == null ? "" : " + 英雄"), siteText);
            if (current && site.CanProgress && Event.current.type == EventType.Repaint)
            {
                var icon = new Rect(346, y, 19, 19);
                int level = Outlook(heroPower, StagePower(stage));
                DrawMapSymbol(icon, level, true);
                if (icon.Contains(Event.current.mousePosition))
                    GUI.Label(new Rect(369, y, 70, 20), outlookNames[level], siteCaption);
            }
            else GUI.Label(new Rect(332, y, 96, 21), status, sitePrice);
            float left = 81;
            bool rolled = stage.awardedSupplies.HasValue;
            if (!rolled || stage.awardedSupplies == true)
            {
                DrawResource(new Rect(left,y+19,19,19),CoinId);
                GUI.Label(new Rect(left+21,y+19,53,20),stage.gold.ToString("N0"),siteCaption);
                left += 75;
                DrawGoodsIcon(new Rect(left,y+19,19,19),stage.reward);
                string rate = rolled ? "" : last ? "必得" : $"{AdventureSite.IntermediateSupplyChance}%";
                GUI.Label(new Rect(left+21,y+19,102,20),$"×{stage.reward.quantity}  {rate}",siteCaption);
                left += 104;
            }
            if (!rolled || stage.awardedChestLabel != null)
            {
                DrawGoodsIcon(new Rect(left,y+19,19,19),stage.chest);
                GUI.Label(new Rect(left+21,y+19,154,20),rolled ? stage.awardedChestLabel :
                    (last ? "必得 " : $"{chestChance:0.##}% ")+stage.chest.displayName,siteCaption);
            }
            if (rolled && !stage.HasReward) GUI.Label(new Rect(81,y+19,356,20),stage.RewardLabel,siteCaption);
        }

        partySkin.Panel(new Rect(452, 147, 313, 299), true);
        var shown = site.stages[preview];
        GUI.Label(new Rect(468, 152, 80, 24), shown.name, siteText);
        GUI.Label(new Rect(548, 152, 208, 24), $"攻防 {site.GuardTrainingPercent}%  生命与攻效 {shown.guardPercent}%", siteCaption);
        int line = 0;
        foreach (var guard in shown.guards)
        {
            float y = 176 + 24 * line++;
            GUI.DrawTexture(new Rect(468, y, 24, 24), GetUnitPortrait(guard), ScaleMode.ScaleToFit, true);
            GUI.Label(new Rect(498, y, 250, 24),
                $"{guard.rank} 阶  {guard.displayName}  ×{guard.formationCount}", siteCaption);
        }
        if (shown.enemyHero != null)
        {
            var enemy = shown.enemyHero;
            float y = 176 + 24 * line;
            GUI.DrawTexture(new Rect(468, y, 24, 24), MemberPortrait(new TeamMember(enemy)), ScaleMode.ScaleToFit, true);
            GUI.Label(new Rect(498, y, 250, 24), $"英雄  ·  {enemy.rank} 阶 {enemy.profession}", siteCaption);
        }
        GUI.Label(new Rect(460, 273, 302, 22), site.ThemeRule, siteCaption);
        GUI.Label(new Rect(468, 299, 280, 24), $"{activeTeam.Name}  ·  出战英雄", siteText);
        int row = 0;
        foreach (var person in activeTeam.Characters.Members)
        {
            if (!person.CanFight) continue;
            float y = 323 + row++ * 22;
            GUI.DrawTexture(new Rect(468, y, 22, 22), MemberPortrait(new TeamMember(person)),
                ScaleMode.ScaleToFit, true);
            GUI.Label(new Rect(498, y, 250, 22), $"{person.displayName}  ·  {person.profession}", siteCaption);
        }
        bool enabled = GUI.enabled;
        var actionRect = new Rect(470, 392, 278, 42);
        if (site.DungeonBattle != null && activeTeam.encounter == site.DungeonBattle)
        {
            if (GUI.Button(actionRect, "查看战斗", buttonStyle)) OpenBattleView(site.DungeonBattle);
            return;
        }
        GUI.enabled = enabled && site.CanProgress && site.DungeonBattle == null && row > 0;
        string action = !site.CanProgress ? site.DungeonStatus : site.DungeonBattle != null ? "其他队伍正在挑战" :
            row == 0 ? "没有可出战的英雄" : site.AttemptActive ? $"继续第 {site.ClearedStages + 1} 层" :
            site.AttemptsUsed == 0 ? "进入地下城（消耗 1 次）" : $"再入第 {site.ClearedStages + 1} 层（最后一次）";
        if (GUI.Button(actionRect, action, buttonStyle)) StartDungeonStage(visitedSite);
        GUI.enabled = enabled;
    }
}
