using UnityEngine;

public sealed partial class GamePlaceholder
{
    private int lordPage, charterPage;
    private bool confirmOath;
    private string oathMessage;
    private EquipmentQuality supplyCap = EquipmentQuality.Fine;
    private readonly Vector2[] hallScroll = new Vector2[2];
    private static readonly string[] hallPages = { "效忠势力", "契约", "领主委托", "单位征用" };
    private const float HallColumn = 244, HallStep = HallColumn + 10;
    private Texture2D hallOrders, hallRights;

    // 两张 4×4 图集，前四枚为导航，随后依次对应长期契约等级与 ShortKind。
    private enum Seal
    {
        Allegiance, Contract, Commission, Requisition, Oath, Border, Army, Crown,
        Militia, Uniform, Trial, Mine, Levy, Hunt, Muster, Camp,
        Credit, Standing, Market, Troops, Chest, Alliance, Penalty, Daily,
        Gold, Experience, Route, Time, Equipment, Power, Wounded, Mark,
        Rank, Recruit, Training, Attack, Defend, Assist, Patrol, Beast,
        Harvest, Reserve, Floors, Loot, Speed, Health, Accuracy, Resist, Team, City, MagicPower
    }

    private void HallGlyph(Rect r, Seal sign)
    {
        if (sign == Seal.Credit) { DrawGuildCoin(r); return; }
        if (sign == Seal.MagicPower) { RosterGlyph(r, RosterIcon.Magic); return; }
        if (sign >= Seal.Rank)
        {
            int index = (int)sign - (int)Seal.Rank;
            DrawCitySprite(r, index < 16 ? 2 : 1, index < 16 ? index : index - 2);
            return;
        }
        if (!hallOrders) hallOrders = Resources.Load<Texture2D>("UI/HallOrders");
        if (!hallRights) hallRights = Resources.Load<Texture2D>("UI/HallRights");
        var sheet = (int)sign < 16 ? hallOrders : hallRights;
        if (!sheet) return;
        float size = sheet.width / 4f;
        int cell = (int)sign % 16;
        DrawCutout(r, sheet, new Rect(cell % 4 * size, cell / 4 * size, size, size));
    }

    private void IconText(Rect area,Seal sign,string value,string label)
    {
        float side=Mathf.Min(40,area.height-2);
        HallGlyph(new Rect(area.x,area.center.y-side/2,side,side),sign);
        GUI.Label(new Rect(area.x+side+5,area.y,area.width-side-5,area.height),value,partySkin.body);
        if (GUI.enabled && area.Contains(Event.current.mousePosition)) craftTip=label+"  ·  "+value;
    }

    private void HallValue(Rect icon, string value)
    {
        if (string.IsNullOrEmpty(value)) return;
        var hallNumber = partySkin.iconValue;
        var hallShade = partySkin.iconOutline;
        Rect n = new(icon.xMax - 77, icon.yMax - 19, 81, 24);
        GUI.Label(new Rect(n.x - 1, n.y - 1, n.width, n.height), value, hallShade);
        GUI.Label(new Rect(n.x + 1, n.y - 1, n.width, n.height), value, hallShade);
        GUI.Label(new Rect(n.x - 1, n.y + 1, n.width, n.height), value, hallShade);
        GUI.Label(new Rect(n.x + 1, n.y + 1, n.width, n.height), value, hallShade);
        GUI.Label(n, value, hallNumber);
    }

    private void HallStamp(float x, float y, Seal sign, string value, string label, string tip = null,
        string resource = null, bool ready = false)
    {
        Rect icon = new(x + 18, y, 56, 56);
        if (resource == null) HallGlyph(icon, sign);
        else DrawResource(icon, resource);
        HallValue(icon, value);
        if (ready) RequirementCheck(icon);
        GUI.Label(new Rect(x - 4, y + 59, 100, 22), label, partySkin.caption);
        if (new Rect(x, y, 92, 82).Contains(Event.current.mousePosition)) craftTip = tip ?? label;
    }

    // 右上角留给达标勾，避开原料追踪与右下角数量。
    private static Texture2D requirementBadge;
    private static void RequirementCheck(Rect item)
    {
        if(Event.current.type!=EventType.Repaint) return;
        float side=Mathf.Clamp(item.width*.37f,19,39);
        var center=new Vector2(item.xMax-side*.37f,item.height<32 ? item.center.y : item.y+side*.41f);
        if(!requirementBadge) requirementBadge=MakeRequirementBadge();
        GUI.DrawTexture(AtCenter(center,side,side),requirementBadge);
    }

    // 徽章在局部坐标内一次绘好，滚动、缩放和嵌套窗口共用同一张透明图。
    private static Texture2D MakeRequirementBadge()
    {
        const int size=64;
        var icon=new Texture2D(size,size,TextureFormat.RGBA32,true) {
            name="Requirement met",hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp
        };
        float Stroke(Vector2 p,Vector2 a,Vector2 b)
        {
            Vector2 v=b-a;
            return Vector2.Distance(p,a+v*Mathf.Clamp01(Vector2.Dot(p-a,v)/v.sqrMagnitude));
        }
        var joint=new Vector2(27,21);
        for(int y=0;y<size;y++) for(int x=0;x<size;x++)
        {
            Vector2 p=new(x+.5f,y+.5f);
            float d=Vector2.Distance(p,new Vector2(32,32));
            Color color=Color.Lerp(new Color32(12,113,65,255),new Color32(44,174,93,255),y/64f);
            float stroke=Mathf.Min(Stroke(p,new Vector2(15,33),joint),Stroke(p,joint,new Vector2(49,44)));
            color=Color.Lerp(color,Color.white,4.2f-stroke);
            color=Color.Lerp(color,new Color32(255,237,174,255),d-25);
            color=Color.Lerp(color,new Color32(37,74,43,255),d-28);
            color.a=Mathf.Clamp01(32-d);
            icon.SetPixel(x,y,color);
        }
        icon.Apply(true,true);
        return icon;
    }

    private bool PactButton(Rect r, string text, bool enabled, bool primary = true)
    {
        bool prev = GUI.enabled;
        GUI.enabled = prev && enabled;
        bool pressed = partySkin.Button(r, text, primary && enabled);
        GUI.enabled = prev;
        return pressed;
    }

    private void ResetHallPage(int page)
    {
        lordPage = page;
        confirmOath = viewingBenefits = false;
        shortSelection = null;
        oathMessage = missionNotice = null;
        loanRecipient = null;
        hallUnit = null;
        selectedMission = null;
        charterPage = 0;
        benefitScroll = hallScroll[0] = hallScroll[1] = Vector2.zero;
        if (fealty?.career?.benefits == null || fealty.career.benefits.Count == 0) benefitSelections.Clear();
    }

    private bool DrawFealtyHall(Rect area)
    {
        var city = cityInterfaceLocation;
        var lord = LocationFaction(city);
        if (lord == null) return false;
        GUI.BeginGroup(area);
        float w = area.width, h = area.height;
        RoomPainting(new Rect(0,0,w,h), Room.Hall);
        PartySkin.Fill(new Rect(16, 91, w - 32, 2), PartySkin.Rule);
        DrawFactionBanner(new Rect(21, 10, 54, 74), lord);
        GUI.Label(new Rect(82, 17, 212, 30), lord.displayName, partySkin.heading);
        GUI.Label(new Rect(82, 49, 212, 24), lord.StandingText, partySkin.hint);
        for (int i = 0; i < hallPages.Length; ++i)
        {
            Rect tab = PartySkin.TabCell((w - PartySkin.TabSpan(hallPages.Length)) / 2, 10, i);
            bool pressed = partySkin.IconTab(tab, hallPages[i], lordPage == i, out var icon);
            HallGlyph(icon, (Seal)i);
            if (i == 2 && Teaching && LessonBuilding == 2 && lordPage != 2)
                Guide(tab, "打开领主委托。");
            if (pressed) ResetHallPage(i);
        }
        Color backing = PartySkin.Paper;
        backing.a = .88f;
        PartySkin.Fill(new Rect(w - 234, 13, 211, 69), backing, 8);
        HallGlyph(new Rect(w - 225, 23, 48, 48), Seal.Credit);
        GUI.Label(new Rect(w - 169, 16, 145, 32), $"贡献点  {fealty.Credit:N0}", partySkin.section);
        GUI.Label(new Rect(w - 169, 48, 145, 26), OwnLord(city)
            ? $"每日 +{fealty.DailyTotal}   维护 −{fealty.Maintenance}" : "尚未效忠该势力", partySkin.hint);
        var sheet = new Rect(15, 97, w - 30, h - 144);
        GUI.BeginGroup(sheet);
        switch (lordPage)
        {
            case 0: DrawAllegiance(city, lord, sheet.width, sheet.height); break;
            case 1: DrawHallContracts(city, sheet.width, sheet.height); break;
            case 2: DrawHallMissions(city, sheet.width, sheet.height); break;
            case 3: DrawHallLoans(city, sheet.width, sheet.height); break;
        }
        GUI.EndGroup();
        string hint = lordPage switch
        {
            0 => "效忠后可在契约页交付军需，在单位征用页调遣驻军。",
            1 => "达标的补给可任选一份。贡献点、声望和履约报酬自动入账。",
            2 => "领地事件中的信封表示可领取委托，红色叹号旗表示已领取委托。完成后返回大厅结算。",
            _ => "归还单位不返还征用费用。伤员照常计费，阵亡后按比例减费。"
        };
        GUI.Label(new Rect(16, h - 43, w - 32, 38), oathMessage ?? hint, partySkin.strong);
        GUI.EndGroup();
        return true;
    }

    private float HallList(int column, float h, string title, int count, float stride, string empty)
    {
        float x = column * HallStep;
        RoomPanel(new Rect(x, 0, HallColumn, h));
        PartySkin.Fill(new Rect(x + 12, 39, HallColumn - 24, 1), PartySkin.Rule);
        GUI.Label(new Rect(x, 5, HallColumn, 36), $"{title}   ·   {count}", partySkin.strong);
        if (count == 0) GUI.Label(new Rect(x + 6, 66, HallColumn - 12, 36), empty, partySkin.caption);
        float width = HallColumn - 16 - (count * stride > h - 54 ? 20 : 0);
        hallScroll[column] = GUI.BeginScrollView(new Rect(x + 8, 44, HallColumn - 16, h - 54),
            hallScroll[column], new Rect(0, 0, width, count * stride));
        return width;
    }

    private bool HallRow(int index, float stride, float width, bool selected, string title, string note,
        Seal seal, MissionInstance mission = null, GameUnit unit = null, GameCharacter hero = null)
    {
        Rect r = new(0, stride * index, width, stride - 6);
        bool over = r.Contains(Event.current.mousePosition);
        partySkin.ChoiceFrame(r, selected, over);
        float s = unit == null && hero == null ? 56 : 88;
        Rect icon = new(6, r.center.y - s / 2, s, s);
        if (unit != null) GUI.DrawTexture(icon, GetUnitPortrait(unit), ScaleMode.ScaleToFit);
        else if (hero != null) GUI.DrawTexture(icon, HeroPortrait(hero), ScaleMode.ScaleToFit);
        else if (mission != null) QuestArt.Mission(icon, mission, mission == lessonOrder);
        else HallGlyph(icon, seal);
        Rect label = new(icon.xMax + 2, r.center.y - 32, width - icon.xMax - 7, 41);
        string shown = title;
        if (mission != null)
        {
            int split = title.IndexOf(" · ", System.StringComparison.Ordinal);
            if (split > 0 && split <= 8 && title.Length - split <= 11)
                shown = title.Replace(" · ", "\n");
            else if (title.Length > 8)
                shown = (title.Length > 16 ? title.Substring(0, 15) + "…" : title).Insert(8, "\n");
        }
        GUI.Label(label, shown, selected ? partySkin.onJade : partySkin.strong);
        GUI.Label(new Rect(label.x, label.y + 41, label.width, 22), note, selected ? partySkin.bright : partySkin.caption);
        if (mission != null && mission == lessonOrder && selectedMission != mission && LessonBuilding == 2)
            Guide(r, "选择领主委托「" + mission.title + "」。");
        if (over) craftTip = (mission?.title ?? title) + "  ·  " + note;
        return GUI.Button(r, GUIContent.none, GUIStyle.none);
    }

    private Rect HallSheet(float w, float h, int columns = 2)
    {
        Rect pane = new(columns * HallStep, 0, w - columns * HallStep, h);
        RoomPanel(pane);
        GUI.BeginGroup(pane);
        return pane;
    }

    private static string FactionStory(NpcStyle style) => style switch
    {
        NpcStyle.Commercial => "商队带来四方的货物，领主依靠沿途的集市供养守军。工坊也常为商路上的护卫打造武器。",
        NpcStyle.Industrial => "矿石沿着驿道运抵城内，炉火昼夜不熄。领主最看重能按期交货的工匠。",
        NpcStyle.Expansionist => "开拓者把哨塔修到边境之外。每一支出发的队伍都需要可靠的军械和补给。",
        NpcStyle.Military => "城中的军号一响，各营便在旗下集结。精锐常备军是领主最倚重的力量。",
        NpcStyle.Defensive => "城墙与关隘护卫着周边村庄。守军常年驻防，需要工匠及时替换磨损的兵甲。",
        _ => "商人、工匠与驻军共同维系着城镇。领主在发展贸易的同时，也为边境储备军需。"
    };

    private void DrawAllegiance(WorldLocation city, Faction lord, float w, float h)
    {
        bool member = OwnLord(city);
        float width = HallList(0, h, "效忠契约", Fealty.Titles.Length, 104, "");
        for (int i = 0; i < Fealty.Titles.Length; i++)
        {
            var pact = member ? fealty.Find(i) : null;
            if (HallRow(i, 104, width, charterPage == i, Fealty.Titles[i],
                pact != null ? "已生效" : Fealty.Ranks[i], Seal.Oath + i)) SelectCharter(i);
        }
        GUI.EndScrollView();
        var pane = HallSheet(w, h, 1);
        w = pane.width;
        PartySkin.Fill(new Rect(12, 9, w - 24, 102), PartySkin.Wash, 5);
        DrawFactionBanner(new Rect(21, 13, 73, 95), lord);
        GUI.Label(new Rect(107, 12, w - 136, 30),
            $"{lord.displayName}    ·    {lord.StyleLabel}    ·    {DiplomaticStatus(lord)}", partySkin.heading);
        GUI.Label(new Rect(107, 42, w - 136, 40), FactionStory(lord.style), partySkin.body);
        GUI.Label(new Rect(107, 81, w - 136, 23), "势力特性    尚未开放", partySkin.hint);
        PartySkin.Fill(new Rect(22, 115, w - 44, 1), PartySkin.Rule);
        DrawCharter(city, w, h, 126);
        GUI.EndGroup();
    }
}
