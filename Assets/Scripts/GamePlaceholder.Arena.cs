using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private ArenaSeries arena;
    private readonly List<GameCharacter> arenaLineup = new();
    private bool confirmRetire;

    private ArenaSeries CurrentArena()
    {
        if (arena == null)
        {
            arena = new ArenaSeries();
            arena.RollFormat(activities.rng);
        }
        if (arena.npcLevel == 0)
        {
            var city = visitingBuilding?.city;
            int stage = city == null ? Mathf.RoundToInt(EnemyStrength()) :
                NpcRecruitmentStage(city, GetOrCreateCityBuildingSystem(city), RecruitmentBuildingRegistry.FindByRace(city.race));
            int limit = TavernRecruitmentSystem.ProgressLimit(playerTeams, stage);
            // NPC 从上限、低一级和低两级中等概率抽取。取中位数，再转为从 1 开始的连续等级。
            arena.npcLevel = Mathf.Max(0, limit - 1) + 1;
        }
        return arena;
    }

    private void DrawArena(float width, float height)
    {
        if (activities.challenges.Count != 0)
        {
            GUI.Label(new Rect(26, 176, width-52, 32), "竞技场正在交战，请等待本场结束。", labelStyle);
            return;
        }
        var series = CurrentArena();
        var heroes = activeTeam.Characters.Members.Where(h => h.CanFight && !AssignedHero(h)).ToList();
        arenaLineup.RemoveAll(h => !heroes.Contains(h));
        if (arenaLineup.Count > series.size) arenaLineup.RemoveRange(series.size, arenaLineup.Count-series.size);
        if (arenaLineup.Count == 0) arenaLineup.AddRange(heroes.Take(series.size));
        bool owner = series.entrant == null || series.entrant == activeTeam;
        int tier = series.entrant == null ? WonderTier : series.tier;
        int match = series.Match;
        float w = width - 52;
        GUI.Label(new Rect(26, 151, w, 29), $"{series.Format}  ·  第 {match} / 5 场    对手 {series.HeroRank} 阶 {series.HeroLevel} 级    奖励 {tier} 阶    本届结束冷却 45 天", labelStyle);
        for (int i = 1; i <= ArenaSeries.Length; i++)
        {
            float cell = w / ArenaSeries.Length;
            var box = new Rect(26 + cell*(i-1), 187, cell-4, 64);
            if (i == match) partySkin.Banner(box);
            else partySkin.Tile(box, i == series.wins, false);
            var style = i == match ? partySkin.onJade : partySkin.center;
            string state = i == series.wins ? $"可领 · {i} 胜" : i == match ? $"本场 · {i} 胜" : $"{i} 胜";
            GUI.Label(new Rect(box.x, box.y+5, box.width, 24), state, style);
            DrawResource(new Rect(box.x+3,box.y+30,27,27),TreasureChest.ThemeId(tier,0,(ChestSize)Mathf.Min(3,i-1)));
            GUI.Label(new Rect(box.x+29, box.y+31, box.width-30, 23), ArenaSeries.PrizeLabel(i), style);
        }
        var kit = series.Kit;
        GUI.Label(new Rect(26, 257, w, 26),
            $"{tier} 阶装备 · {kit.QualityLabel}    {kit.RankLabel} 阶宝石（三项 {kit.gemMin}–{kit.GemMax}）    每件 {kit.RankLabel} 枚符文    {kit.pieces} 件套", smallStyle);

        float group = w / 3;
        for (int i = 0; i < heroes.Count; i++)
        {
            var hero = heroes[i];
            bool chosen = arenaLineup.Contains(hero);
            string label = (chosen ? "出战 " : "替补 ") + hero.displayName + $" · {hero.rank}阶";
            if (partySkin.Button(new Rect(26+i*group, 293, group-5, 43), label, chosen))
            {
                confirmRetire = false;
                if (chosen) arenaLineup.Remove(hero);
                else
                {
                    if (arenaLineup.Count == series.size) arenaLineup.RemoveAt(0);
                    arenaLineup.Add(hero);
                }
            }
        }
        bool hasPrize = series.wins > 0;
        string hint = !owner ? $"本届由{series.entrant.Name}参赛，请带原队伍回来继续或领奖。" :
            heroes.Count < series.size ? $"还缺 {series.size - heroes.Count} 名可战英雄。可暂离补员，赛制与连胜保留。" :
            $"已选 {arenaLineup.Count}/{series.size} 人 · 仅结算最高连胜档。落败保留上一档，五胜自动领奖。";
        if (confirmRetire) hint = hasPrize ? $"将领取{series.wins}胜奖励「{ArenaSeries.PrizeLabel(series.wins)}」并结束本届，冷却 45 天。" :
            "放弃后本届结束，无连胜奖励，冷却 45 天。仅关闭窗口可保留赛制。";
        GUI.Label(new Rect(26, 342, w, 30), hint, smallStyle);
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && owner && (confirmRetire || arenaLineup.Count == series.size);
        bool start = GUI.Button(new Rect(26, height-136, w*.61f, 48),
            confirmRetire ? "返回选择" : $"挑战第 {match} 场  ·  {series.Format}", buttonStyle);
        if (start && confirmRetire)
        {
            start = false;
            confirmRetire = false;
        }
        GUI.enabled = enabled && owner;
        string claim = hasPrize ? $"领取 {series.wins} 胜奖励" : "放弃本届";
        if (GUI.Button(new Rect(36+w*.61f, height-136, w*.39f-10, 48),
            confirmRetire ? "确认" + claim : claim, mapInfoButtonStyle))
        {
            if (confirmRetire) serviceNotice = FinishArena(activeTeam, hasPrize ? "提前领奖" : "已放弃本届");
            else confirmRetire = true;
        }
        GUI.enabled = enabled;
        if (string.IsNullOrEmpty(serviceNotice) && arena != null)
            GUI.Label(new Rect(26, height-72, w, 36),
                $"五胜奖品    {tier} 阶超大宝箱 ×1    {tier} 阶大型宝箱 ×1    {Mathf.Min(CraftRelic.MaxTier, tier)} 阶圣遗物 ×1", partySkin.caption);
        if (start)
        {
            var encounter = BeginArenaMatch(arenaLineup);
            if (encounter == null) return;
            CloseCityInterface();
            OpenBattleView(encounter);
        }
    }

    private BattleEncounter BeginArenaMatch(IReadOnlyList<GameCharacter> fighters)
    {
        if (activities.ReadyIn("Arena", BuildingDay) != 0 || activities.challenges.Count > 0 ||
            activeTeam.encounter != null || (activeTeam.IsBase && !DistrictMode) || activeTeam.isMoving) return null;
        var series = CurrentArena();
        if (series.entrant != null && series.entrant != activeTeam || fighters.Count != series.size ||
            fighters.Distinct().Count() != fighters.Count ||
            fighters.Any(h => AssignedHero(h) || !h.CanFight || !activeTeam.Characters.Members.Contains(h))) return null;
        if (series.entrant == null)
        {
            series.entrant = activeTeam;
            series.tier = WonderTier;
        }
        var rng = activities.rng;
        var left = new GameWarband("arena-player", activeTeam.Name + " · " + series.Format);
        var right = new GameWarband("arena-rival", $"大竞技场 · 第 {series.Match} 场");
        for (int i = 0; i < fighters.Count; i++)
        {
            var hero = fighters[i];
            hero.FinishRecovery();
            left.AddCharacter(hero);
            right.AddCharacter(series.Rival(i, rng));
        }
        var battle = new BattleEncounter(left, right, CreateBattleRules(), rng.Next(), activeTeam.currentTile,
            beforeFirstRound: craftBlessing.ApplyToBattle);
        activeTeam.CancelMovement();
        activeTeam.StopGathering();
        activeTeam.encounter = battle;
        activities.challenges.Add(battle, "Arena");
        battleEncounters.Add(battle);
        CraftAudio.Play(Cue.Battle);
        NotifyBattle(activeTeam);
        return battle;
    }

    // 连胜只提高可领档位。提前领取、落败、平局和五胜共用同一个一次性结算入口。
    private string FinishArena(PlayerTeam team, string reason)
    {
        if (arena == null || activities.challenges.Count > 0 || arena.entrant != null && arena.entrant != team)
            return "当前无法结算。";
        int wins = arena.wins;
        int tier = arena.tier;
        CoolWonder("Arena");
        arena = null;
        arenaLineup.Clear();
        confirmRetire = false;
        if (wins == 0) return reason + "，未取得连胜奖励。";
        string prize;
        if (wins == ArenaSeries.Length)
            prize = WonderPrize("Arena", team.Bag, tier);
        else
        {
            var rng = activities.rng;
            var chest = TreasureChest.Create(rng.Next(3), (ChestSize)(wins-1), tier, rng);
            int pending = team.Bag.Pending.Count;
            prize = "获得 " + TreasureChest.Award(team.Bag, chest, craftBlessing, rng);
            AlertPlayer("竞技场奖励",new(){(chest.item.definitionId,prize.Contains("×2") ? 2 : 1)});
            if (team.Bag.Pending.Count > pending) prize += "（溢出待领取）";
        }
        return $"{reason} · 结算 {wins} 胜档，{prize}";
    }

    private string SettleArena(PlayerTeam team, BattleEncounter battle)
    {
        foreach (var entry in battle.LeftWarband.CombatFormations)
            entry.character?.FinishRecovery();
        bool won = battle.resultStatus == BattleStatus.LeftVictory;
        // 旧版存档内已开战的单场决斗，按原先承诺结算。
        if (arena == null) return won ? "决斗胜利！" + WonderPrize("Arena", team.Bag, WonderTier) : "决斗结束，本届未获奖。";
        if (!won)
        {
            string outcome = battle.resultStatus == BattleStatus.Draw ? "平局" : "败北";
            return FinishArena(team, $"第 {arena.Match} 场{outcome}");
        }
        arena.wins++;
        if (arena.wins == ArenaSeries.Length) return FinishArena(team, "五场全胜");
        arena.RollFormat(activities.rng);
        arenaLineup.Clear();
        return $"{arena.wins} 连胜，已锁定{ArenaSeries.PrizeLabel(arena.wins)}。英雄已恢复，下一场 {arena.Format}。";
    }

    private void ReturnToArena(BattleEncounter encounter)
    {
        if (!this || !isActiveAndEnabled || activeTeam == null || activeTeam.currentTile != encounter.tile || activeTeam.isMoving) return;
        var marker = DistrictMode
            ? playerTeams.BaseCity?.buildings.Find(b => b.kind == CityBuildingKind.Arena)?.marker
            : world.locations.Find(l => l.tile == encounter.tile && l.building?.kind == CityBuildingKind.Arena);
        if (marker == null) return;
        OpenCityInterface(DistrictMode ? playerTeams.BaseCity : marker);
        visitingBuilding = marker.building;
        serviceNotice = notice;
    }
}
