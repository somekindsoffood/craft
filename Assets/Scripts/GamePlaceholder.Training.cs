using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private GameUnit trainingUnit;
    private GameCharacter trainingHero;

    private static System.Collections.Generic.List<RecruitmentBuildingDefinition> UnlockedTroops(
        WorldLocation city, RecruitmentBuildingSystem system) =>
        RecruitmentBuildingRegistry.FindByRace(city.race).Where(d => d.IsBuilt(system))
            .OrderBy(d => d.rank).ThenBy(d => d.buildingName, System.StringComparer.Ordinal).ToList();

    private void DrawRecruitmentPanel(Rect rect)
    {
        var city = cityInterfaceLocation;
        var system = GetOrCreateCityBuildingSystem(city);
        if (system == null || activeTeam == null) return;
        var standing = LocationFaction(city)?.PlayerStanding ?? Standing.Stranger;
        var available = UnlockedTroops(city, system);

        GUI.BeginGroup(rect);
        float w = rect.width;
        RoomPainting(new Rect(0,0,w,rect.height), Room.Training);
        PartySkin.Fill(new Rect(16, 91, w - 32, 2), PartySkin.Rule);
        HallGlyph(new Rect(26, 15, 65, 65), Seal.Training);
        GUI.Label(new Rect(105, 13, 178, 36), "训练场", partySkin.heading);
        GUI.Label(new Rect(105, 50, 200, 26), city.name, partySkin.section);
        float x = 290;
        void Stat(Seal seal, string value, string caption, float width)
        {
            HallGlyph(new Rect(x, 24, 48, 48), seal);
            GUI.Label(new Rect(x + 57, 18, width - 57, 27), caption, partySkin.body);
            GUI.Label(new Rect(x + 57, 44, width - 57, 29), value, partySkin.section);
            x += width;
        }
        Stat(Seal.Recruit, RecruitmentBuildingSystem.RecruitPercent(standing) + "%", "基础名额", 168);
        Stat(Seal.Power, $"{RecruitmentTradition}  ·  ×{RecruitmentBuildingSystem.MilitaryPercent(RecruitmentTradition):0.#}%", "军事传统", 218);
        Stat(Seal.Daily, "7 天", "兵源积攒上限", 188);
        if (RegularArmyBonus) Stat(Seal.Army, "+25%", "常备军契约", 166);
        if (BarracksBonus) Stat(Seal.Border, "+15%", "军营补员", 156);

        var body = new Rect(15, 97, w - 30, rect.height - 115);
        GUI.BeginGroup(body);
        var troops = activeTeam.Units.Members;
        var heroes = activeTeam.Characters.Members.Where(c => c.Role == CharacterRole.Hero).ToList();
        if (trainingUnit != null && !troops.Contains(trainingUnit)) trainingUnit = null;
        if (trainingHero != null && !heroes.Contains(trainingHero)) trainingHero = null;
        if (selectedRecruitmentBuildingIndex >= available.Count) selectedRecruitmentBuildingIndex = -1;
        int count = troops.Count + heroes.Count;
        const float stride = 108;
        float width = HallList(0, body.height, "当前队伍", count, stride, "队伍暂无成员");
        int row = 0;
        foreach (var hero in heroes)
        {
            if (!HallRow(row++, stride, width, trainingHero == hero, hero.displayName,
                hero.rank > 0 ? $"{hero.rank} 阶   Lv.{hero.level}" : $"{hero.profession}  Lv.{hero.level}", Seal.Team, hero:hero)) continue;
            trainingHero = hero;
            trainingUnit = null;
            selectedRecruitmentBuildingIndex = -1;
            buildNotice = null;
        }
        foreach (var u in troops)
        {
            if (!HallRow(row++, stride, width, trainingUnit == u, u.displayName,
                $"{u.rank} 阶    ×{u.formationCount}", Seal.Troops, unit:u)) continue;
            trainingUnit = u;
            trainingHero = null;
            selectedRecruitmentBuildingIndex = -1;
            buildNotice = null;
        }
        GUI.EndScrollView();

        width = HallList(1, body.height, "可招募单位", available.Count, stride, "暂无招募建筑");
        bool browsing = trainingUnit != null || trainingHero != null;
        int choice = browsing ? -1 : Mathf.Max(0, selectedRecruitmentBuildingIndex);
        for (int i = 0; i < available.Count; i++)
        {
            var d = available[i];
            var unit = UnitRegistry.CreateInstance(d.unitId);
            if (unit == null) continue;
            int left = system.PlayerQuota(unit, standing, RecruitmentTradition, BuildingDay, RegularArmyBonus, BarracksBonus).remaining;
            if (Step == Lesson.Soldiers && d.unitId == "human_militia" && selectedRecruitmentBuildingIndex != i)
                Guide(new Rect(0, i * stride, width, stride - 6), "选择武装民兵，补充队伍。");
            if (!HallRow(i, stride, width, choice == i, unit.displayName, $"{unit.rank} 阶   可招 {left} 人",
                Seal.Recruit, unit:unit)) continue;
            trainingHero = null;
            trainingUnit = null;
            selectedRecruitmentBuildingIndex = choice = i;
            recruitQuantity = Step == Lesson.Soldiers ? 8 : 1;
            buildNotice = null;
        }
        GUI.EndScrollView();
        float pane = HallSheet(body.width, body.height).width;
        if (choice >= 0 && choice < available.Count)
        {
            var d = available[choice];
            var recruit = UnitRegistry.CreateInstance(d.unitId);
            if (recruit != null) DrawDrillDetail(pane, body.height, recruit, null, d, system, standing);
        }
        else if (trainingUnit != null || trainingHero != null)
            DrawDrillDetail(pane, body.height, trainingUnit, trainingHero, null, system, standing);
        else
            GUI.Label(new Rect(20, body.height / 2 - 23, pane - 40, 46),
                DistrictMode ? "可在领地的「城内建设与奇观」建造招募建筑。" : "请先建造招募建筑。", partySkin.strong);
        GUI.EndGroup();
        GUI.EndGroup();
        GUI.EndGroup();
    }

    private void DrawDrillDetail(float w, float h, GameUnit unit, GameCharacter hero,
        RecruitmentBuildingDefinition definition, RecruitmentBuildingSystem system, Standing standing)
    {
        bool recruit = definition != null;
        int rank = hero?.rank ?? unit.rank;
        string source = recruit ? definition.buildingName : activeTeam.Name;
        string kind = rank > 0 ? $"{rank} 阶" : hero?.profession;
        GUI.Label(new Rect(12, 13, w - 24, 33), $"{hero?.displayName ?? unit.displayName}    ·    {kind}    ·    {source}", partySkin.strong);
        float size = Mathf.Min(316, h - 390);
        GUI.DrawTexture(new Rect((w - size) / 2, 50, size, size),
            hero != null ? HeroPortrait(hero) : GetUnitPortrait(unit), ScaleMode.ScaleToFit);
        float y = size + 56;
        float Start(int count) => (w - (count - 1) * 116 - 92) / 2;
        float x = Start(6);
        void Value(Seal icon, int n, string caption)
        {
            HallStamp(x, y, icon, n.ToString("N0"), caption);
            x += 116;
        }
        Value(Seal.Health, hero?.maxHealth ?? unit.maxHealth, "生命");
        Value(Seal.Attack, hero?.attackPower ?? unit.attackPower, "物攻");
        Value(Seal.MagicPower, hero?.magicPower ?? unit.magicPower, "魔攻");
        Value(Seal.Defend, hero?.physicalDefense ?? unit.physicalDefense, "物防");
        Value(Seal.Resist, hero?.magicDefense ?? unit.magicDefense, "魔防");
        Value(Seal.Power, hero?.CombatPower ?? unit.CombatPower, "单体战力");
        PartySkin.Fill(new Rect(24, y + 91, w - 48, 1), PartySkin.Rule);
        y += 106;
        if (!recruit)
        {
            x = Start(hero != null ? 3 : 4);
            Value(Seal.Health, hero?.health ?? unit.health, "当前生命");
            if (hero != null) Value(Seal.Experience, hero.level, "英雄等级");
            else Value(Seal.Troops, unit.formationCount, "可战人数");
            HallStamp(x, y, Seal.Equipment, $"{hero?.TotalArmamentPercent ?? unit.TotalArmamentPercent:0}%", "武装度");
            x += 116;
            if (unit != null) Value(Seal.Wounded, unit.injuredCount, "伤员");
            GUI.Label(new Rect(20, h - 83, w - 40, 32), "选择可招募单位补充兵力。", partySkin.caption);
            return;
        }

        var (remaining, limit) = system.PlayerQuota(unit, standing, RecruitmentTradition, BuildingDay, RegularArmyBonus, BarracksBonus);
        int max = Mathf.Min(remaining, unit.maxFormationCount);
        recruitQuantity = max == 0 ? 0 : Mathf.Clamp(recruitQuantity, 1, max);
        x = Start(4);
        Value(Seal.Gold, unit.RecruitmentCost, "单价");
        Value(Seal.Team, unit.maxFormationCount, "满编人数");
        Value(Seal.Daily, limit / 7, "每日补员");
        HallStamp(x, y, Seal.Recruit, $"{remaining}/{limit}", "可招募");
        recruitQuantity = QuantityBar(new Rect(37, h - 143, w - 74, 39), recruitQuantity, max, "人");

        int total = unit.RecruitmentCost * recruitQuantity;
        int vacancies = playerTeams.AtBase(activeTeam) ? PlayerTeamSystem.RecruitRoom(activeTeam, unit) : 0;
        var target = vacancies > 0 ? activeTeam : playerTeams.RecruitTarget(activeTeam, null);
        string label = max == 0 ? "暂无兵源" : target == null ? "请先设立基地" : total > gold ? "金币不足" :
            vacancies > 0 && !activeTeam.IsBase && activeTeam.CombatCount >= activeTeam.CombatCapacity && vacancies < recruitQuantity
                ? $"补员 {vacancies} 人，余下送基地" : $"招募至{target.Name}";
        CityStat(new Rect(w / 2 - 230, h - 90, 166, 44), Seal.Gold, total.ToString("N0"), "招募总价");
        var button = new Rect(w / 2 - 55, h - 90, 278, 44);
        if (Step == Lesson.Soldiers && definition.unitId == "human_militia" && selectedRecruitmentBuildingIndex >= 0)
            Guide(button, $"支付 {total} 金币，招募 {recruitQuantity} 名民兵。", 9);
        if (PactButton(button, label, max > 0 && target != null && total <= gold))
            buildNotice = RecruitSoldiers(definition, recruitQuantity);
        if (!string.IsNullOrEmpty(buildNotice))
            GUI.Label(new Rect(12, h - 40, w - 24, 30), buildNotice, partySkin.caption);
    }
}
