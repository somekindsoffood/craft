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

    // 各柜图只提供背景取样坐标。商品、名称和点击区域共用同一套 4×3 布局。
    private static readonly (int top,int first,int second,int third,int bottom)[] ShelfLayout =
    {
        (  1,209, 371, 548, 596), // 深岩
        (600,844,1005,1194,1252), // 苍林
        (  1,222, 392, 566, 616), // 红炉
        (625,835,1005,1179,1252), // 七曜
        (  1,239, 405, 582, 611), // 星环
        (627,863,1030,1212,1252), // 白银
        (  1,221, 378, 542, 619), // 远行者
        (626,845,1005,1168,1252)  // 领主府
    };

    private static float ShelfGrid(Rect cabinet,int row) =>
        Mathf.Round(cabinet.y+cabinet.height*(.362f+row*.277f));

    private Rect DrawShelves(Rect area,int kind)
    {
        float width=Mathf.Min(area.width,area.height*2.05f);
        var cabinet=AtCenter(area.center,width,area.height);
        if(Event.current.type!=EventType.Repaint) return cabinet;

        int page=kind/2;
        if(!guildShelves[page]) guildShelves[page]=Resources.Load<Texture2D>("UI/GuildShelves"+page);
        var sheet=guildShelves[page];
        var layout=ShelfLayout[kind];
        float top=cabinet.y, sourceTop=layout.top;
        // 整行对齐搁板，接缝向下延伸一个屏幕像素并同步延长取样，避免缩放时露出底色。
        float overlap=1f/GameUi.Scale;
        for(int row=0;row<4;row++)
        {
            float bottom=row<3 ? ShelfGrid(cabinet,row) : cabinet.yMax;
            float sourceBottom=row switch {0=>layout.first,1=>layout.second,2=>layout.third,_=>layout.bottom};
            float height=bottom-top;
            float drawHeight=height+(row<3 ? overlap : 0);
            DrawCutout(new Rect(cabinet.x,top,cabinet.width,drawHeight),sheet,
                new Rect(0,sourceTop,1254,(sourceBottom-sourceTop)*drawHeight/height));
            top=bottom;
            sourceTop=sourceBottom;
        }
        return cabinet;
    }

    private static Rect GuildCell(Rect cabinet,int slot)
    {
        // 预留两侧吊灯和顶饰的空间，所有行会切换时保持相同尺寸。
        float stride=cabinet.width*.71f/4;
        float width=Mathf.Min(144,stride-8);
        float height=Mathf.Min(100,Mathf.Floor(cabinet.height*.207f));
        float center=cabinet.center.x+(slot%4-1.5f)*stride;
        return new Rect(Mathf.Round(center-width/2),ShelfGrid(cabinet,slot/4)-height,width,height);
    }
}
