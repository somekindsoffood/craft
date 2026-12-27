using UnityEngine;

public sealed partial class GamePlaceholder
{
    private readonly Texture2D[] guildRepresentatives = new Texture2D[2];
    private readonly Texture2D[] guildShelves = new Texture2D[4];
    private readonly Texture2D[] courtEnvoys = new Texture2D[3];
    private Texture2D guildRewards;

    private enum GuildSymbol { Contribution, Scroll, Ledger, Regular, Rare, Special, Lock, Scout, Refresh }

    private void DrawGuildSymbol(Rect rect, GuildSymbol symbol)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (!guildRewards) guildRewards = Resources.Load<Texture2D>("UI/GuildRewards");
        int i = (int)symbol;
        // 望远镜比其余图标偏左，左移取样范围以保留镜头。
        int x = symbol == GuildSymbol.Scout ? 405 : i%3*418;
        DrawCutout(rect, guildRewards, new Rect(x+1, i/3*418+1, symbol==GuildSymbol.Lock ? 399 : 416, 416));
    }

    private void DrawGuildCoin(Rect rect) => DrawGuildSymbol(rect, GuildSymbol.Contribution);

    // 按存档中的组织顺序分配同族使者，不随滚动、筛选或清算期改变。
    private int EnvoyIndex(GuildOffice issuer)
    {
        int index=0;
        foreach(var g in guilds.offices)
        {
            if(g==issuer) break;
            if(g.kind==Guild.Lord && g.race==issuer.race) index++;
        }
        return index % (issuer.race==(int)SettlementRace.Human ? 10 : 9);
    }

    private void DrawGuildOfficer(Rect rect, GuildOffice issuer)
    {
        if (Event.current.type != EventType.Repaint) return;
        int i = (int)issuer.kind;
        if (issuer.kind==Guild.Lord && (uint)issuer.race<courtEnvoys.Length)
        {
            int cell=EnvoyIndex(issuer);
            // 第一位人类代表与七位行业代表同图，其他使者按族分图。
            if (issuer.race==(int)SettlementRace.Human) cell--;
            if (cell>=0)
            {
                int race=issuer.race;
                if (!courtEnvoys[race])
                    courtEnvoys[race]=Resources.Load<Texture2D>("UI/GuildEnvoys"+(SettlementRace)race);
                var source = new Rect(cell%3*418+2, cell/3*418+2, 414, 414);
                // 精灵图集左列的留白偏左，矮人末排的帽檐略高，缩小时避免采到相邻肖像。
                if (race == (int)SettlementRace.Elf)
                {
                    if (cell%3 == 0) source.xMax = 408;
                    if (cell%3 == 1) source.xMin = 410;
                }
                if (race == (int)SettlementRace.Dwarf && cell/3 == 1) source.yMax = 832;
                DrawCutout(rect, courtEnvoys[race], source);
                return;
            }
        }
        int page = i/4;
        if (!guildRepresentatives[page])
            guildRepresentatives[page] = Resources.Load<Texture2D>("UI/GuildOfficers" + page);
        DrawCutout(rect, guildRepresentatives[page], new Rect(i%2*627+1, i/2%2*627+1, 625, 625));
    }

    // 图集中每个柜台的上沿、下沿、两侧立柱宽度及三层搁板的纵坐标。
    private static readonly (int top, int bottom, int side, int first, int second, int third)[] ShelfLayout =
    {
        (   1,  596, 101, 214,  375,  561), // 深岩
        ( 600, 1252, 110, 849, 1010, 1207), // 苍林
        (   1,  616,  96, 227,  398,  576), // 红炉
        ( 625, 1252,  96, 840, 1010, 1195), // 七曜
        (   1,  611,  79, 243,  409,  598), // 星环
        ( 627, 1252,  90, 866, 1033, 1222), // 白银
        (   1,  619,  96, 226,  384,  550), // 远行者
        ( 626, 1252,  96, 850, 1009, 1183)  // 领主府
    };

    private Rect DrawShelves(Rect area, int kind)
    {
        float width = Mathf.Min(area.width, area.height * 2.05f);
        var cabinet = AtCenter(area.center, width, area.height);
        int page = kind/2;
        if (Event.current.type == EventType.Repaint)
        {
            if (!guildShelves[page]) guildShelves[page] = Resources.Load<Texture2D>("UI/GuildShelves" + page);
            var layout = ShelfLayout[kind];
            DrawCutout(cabinet, guildShelves[page], new Rect(0,layout.top,1254,layout.bottom-layout.top));
        }
        return cabinet;
    }

    private static Rect GuildCell(Rect cabinet, int kind, int slot)
    {
        var layout = ShelfLayout[kind];
        int shelf = (slot/4) switch { 0 => layout.first, 1 => layout.second, _ => layout.third };
        float inset = layout.side * cabinet.width/1254f;
        float width = (cabinet.width - inset*2)/4;
        float height = cabinet.height*0.244f;
        float y = cabinet.y + (shelf-layout.top)*cabinet.height/(layout.bottom-layout.top);
        return new Rect(cabinet.x+inset+slot%4*width, y-height+4, width, height);
    }
}
