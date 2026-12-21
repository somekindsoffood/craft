using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    // 已接任务由原任务结算，只有无委托的野外胜利才计入当地势力。
    internal static int WildReputation(MapWarband enemy, CampInstance camp, IReadOnlyList<MissionInstance> accepted)
    {
        if (camp == null && enemy?.faction != FactionRegistry.Wild) return 0;
        if (accepted != null)
            foreach (var mission in accepted)
                if ((camp != null && mission.targetCamp == camp) ||
                    (enemy != null && mission.targetWarband == enemy)) return 0;
        return camp == null ? 3 : camp.isElite ? 5 : 2;
    }

    private void AwardLocalStanding(BattleEncounter battle, int amount)
    {
        if (amount == 0 || world.regionOwner == null) return;
        int region = world.regionOwner[battle.tile.y * world.width + battle.tile.x];
        if (region < 0 || region >= world.regionCities.Count) return;
        var owner = LocationFaction(world.regionCities[region]);
        int gain = owner?.GainReputation(amount) ?? 0;
        if (gain == 0) return;
        guilds?.RefreshStanding(owner,inventory);
        string result = $"{owner.displayName}声望 +{gain}（{owner.StandingText}）";
        battle.Report?.AddLine(result);
        notice += "  " + result;
    }
}
