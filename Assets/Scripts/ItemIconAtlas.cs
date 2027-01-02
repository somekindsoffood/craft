using System.Collections.Generic;
using UnityEngine;

/// <summary>透明物品图集。每格按原图像素取景，物品和槽位各自保持比例。</summary>
internal static class ItemIconAtlas
{
    private sealed class Sheet
    {
        private readonly string path;
        private Texture2D texture;
        internal readonly RectInt[] cells;
        internal Sheet(string name, params RectInt[] cells)
        {
            path = "UI/Items/" + name;
            this.cells = cells;
        }
        internal Texture2D Texture => texture ? texture : texture = Resources.Load<Texture2D>(path);
    }

    private static readonly Dictionary<string, (Sheet sheet, RectInt cell, float size)> icons = new();

    static ItemIconAtlas()
    {
        void Add(string id, Sheet sheet, int index, float size = .9f) =>
            icons.Add(id, (sheet, sheet.cells[index], size));

        void Materials(Sheet sheet, params string[] names)
        {
            for (int i = 0; i < names.Length; i++) Add(ItemRegistry.GetMaterialId(names[i]), sheet, i);
        }
        Materials(Harvest,
            "铁矿", "黑铁矿", "龙血铁", "永恒精金",
            "铜矿", "秘银矿", "星陨铁", "坍缩之核",
            "松木", "白蜡木", "月桂木", "时光古木",
            "橡木", "紫杉木", "龙骨木", "不朽古木",
            "生鞣兽皮", "白鹿软革", "翼龙翼膜", "芬里尔之皮");
        Materials(Wild,
            "碎兽骨", "盘羊角", "猛犸巨骨", "贝希摩斯之骨",
            "魔晶碎片", "魔力结晶", "龙息魔石", "混沌魔石",
            "野鼬绒", "霜隼羽", "狮鹫羽", "不死鸟羽",
            "兽血", "狮王之血", "狮鹫之血", "泰坦之血",
            "荧火残灵", "幽蓝冷焰", "星坠之忆", "万象回响");
        Materials(Building,
            "粗石", "灰岩", "花岗岩", "大理石", "黑曜石", "龙鳞瓦", "天界石",
            "黏土", "硬砖", "方砖", "琉璃瓦", "彩绘玻璃", "奥术石", "星辉瓦",
            "茅草", "木方", "铁栓", "铁柱", "秘银柱", "精金柱", "永恒柱");

        void Supplies(Sheet sheet, params ProcessingSupplyKind[] rows)
        {
            for (int row = 0; row < rows.Length; row++)
            for (int col = 0; col < 4; col++)
                Add(ProcessingSupplyRules.ItemId(rows[row], col + 1), sheet, row * 4 + col);
        }
        Supplies(Finish, ProcessingSupplyKind.Whetstone, ProcessingSupplyKind.BladeOil,
            ProcessingSupplyKind.Sandpaper, ProcessingSupplyKind.Borax);
        Supplies(Refine, ProcessingSupplyKind.TemperingGrease, ProcessingSupplyKind.Beeswax,
            ProcessingSupplyKind.Charcoal, ProcessingSupplyKind.PicklingSolution);
        for (int race = 0; race < 3; race++)
        for (int col = 0; col < 4; col++)
            Add($"deco_item_{race}_{col + 1}", Trims, race * 4 + col);
        Add(EquipmentBlueprintItemRules.ScrollId, Trims, 15);
        Add(ItemRegistry.EventPriorityScroll, Trims, 15);
        Add(ItemRegistry.ArtisanScroll, Trims, 15);

        // 每阶三个主题，按列排布。每行对应一种箱体大小。
        var sheets = new[] { Chests1, Chests2, Chests3 };
        for (int theme = 0; theme < 21; theme++)
        for (int size = 0; size < 4; size++)
            Add(TreasureChest.ThemeId(theme / 3 + 1, theme % 3, (ChestSize)size),
                sheets[theme / 7], size * 7 + theme % 7, .72f + size * .08f);
    }

    private static Texture2D shardAtlas;
    private static Texture2D ShardAtlas => shardAtlas ? shardAtlas :
        shardAtlas=Resources.Load<Texture2D>("UI/Items/ManaShardAtlas");

    // 图集为四行，末两格分别为魔力、刻印槽。留出边缘避免缩小时相邻格串色。
    private static readonly RectInt[] shardCells={
        new(58,16,240,302), new(364,15,230,302), new(670,15,241,303), new(986,15,239,301),
        new(53,324,238,305), new(352,325,243,303), new(671,326,247,302), new(976,330,249,296),
        new(48,638,239,291), new(332,638,278,294), new(670,636,247,294), new(974,635,251,295),
        new(48,939,238,297), new(353,940,241,296), new(675,953,216,278), new(957,955,278,277)
    };
    internal static void MagicStat(Rect rect,bool sockets) =>
        PartySkin.DrawCutout(rect,ShardAtlas,shardCells[sockets ? 15 : 14]);

    private static Texture2D resonanceSets;
    internal static void Resonance(Rect area,RuneResonanceLevel level)
    {
        if(!level.Special)
        {
            PartySkin.DrawCutout(area,ShardAtlas,shardCells[level.IconIndex]);
            return;
        }
        if(!resonanceSets) resonanceSets=Resources.Load<Texture2D>("UI/Items/ResonanceSets");
        int i=level.IconIndex-ManaShard.Affinities;
        PartySkin.DrawCutout(area,resonanceSets,new RectInt(69+i%3*480,17+i/3*512,440,478));
    }

    private static Texture2D shardNumbers;
    private static readonly RectInt[] numberCells={
        new(149,64,252,428),new(589,64,348,428),new(1084,64,348,428),
        new(94,552,348,438),new(591,552,348,438),new(1085,552,348,438)
    };

    private static void DrawShard(Rect rect,ManaShard shard)
    {
        if(Event.current.type!=EventType.Repaint) return;
        float size=Mathf.Min(rect.width,rect.height);
        PartySkin.DrawCutout(rect,ShardAtlas,shardCells[shard.affinity],size<40 ? 1f : .66f);
        if(size<40) return;
        // 容量与装备点数一样靠左上，右上留给交易价格。
        if(!shardNumbers) shardNumbers=Resources.Load<Texture2D>("UI/Items/ShardNumbers");
        float side=Mathf.Clamp(Mathf.Round(size*.20f),12,23);
        float inset=PartySkin.EquipmentPadding(rect);
        PartySkin.DrawCutout(new Rect(rect.x+inset,rect.y+inset,side,side),shardNumbers,numberCells[shard.capacity-1]);
    }

    internal static bool TryDraw(Rect area, string id)
    {
        if(DecorationDesign.TryRace(id,out var race))
        {
            DesignInsignia.Scroll(area,race);
            return true;
        }
        if(ManaShard.Find(id) is ManaShard shard)
        {
            if(!ShardAtlas) return false;
            DrawShard(area,shard);
            return true;
        }
        if (!icons.TryGetValue(id, out var icon)) return false;
        var texture = icon.sheet.Texture;
        if (!texture) return false;
        PartySkin.DrawCutout(area, texture, icon.cell, icon.size);
        return true;
    }

#if UNITY_EDITOR
    internal static bool HasIcon(string id)
    {
        if(DecorationDesign.TryRace(id,out _)) return true;
        if(ManaShard.Find(id) is ManaShard shard) return ShardAtlas && shard.affinity<shardCells.Length-2;
        if (!icons.TryGetValue(id, out var icon)) return false;
        var texture = icon.sheet.Texture;
        return texture && icon.cell.xMin >= 0 && icon.cell.yMin >= 0 &&
            icon.cell.xMax <= texture.width && icon.cell.yMax <= texture.height;
    }
#endif

    // 左上角像素坐标和尺寸。保留原图的透明间隙，避免相邻物品串入图标。
    private static readonly Sheet Harvest = new("Harvest",
        new(21,45,243,204), new(303,38,234,218), new(576,39,244,218), new(855,37,247,216),
        new(22,307,244,225), new(300,307,247,221), new(574,306,250,228), new(854,305,247,228),
        new(13,579,257,234), new(296,582,250,229), new(573,576,252,237), new(848,578,260,233),
        new(13,862,255,237), new(294,864,252,234), new(572,859,248,239), new(843,846,264,252),
        new(13,1150,255,223), new(288,1150,259,218), new(570,1146,255,227), new(840,1137,274,242));
    private static readonly Sheet Wild = new("Wild",
        new(21,16,240,256), new(300,26,247,234), new(572,11,251,260), new(851,11,258,260),
        new(27,309,223,221), new(313,288,216,255), new(576,307,243,224), new(851,288,255,255),
        new(15,569,257,254), new(308,572,227,253), new(573,571,251,249), new(859,568,251,257),
        new(34,847,217,251), new(357,837,132,265), new(590,840,216,258), new(888,834,194,266),
        new(33,1130,230,244), new(329,1123,189,252), new(573,1137,250,225), new(852,1127,248,240));
    private static readonly Sheet Building = new("Building",
        new(16,29,251,230), new(293,35,241,220), new(563,28,243,231), new(832,28,250,231), new(1104,21,246,238), new(1371,32,266,224), new(1659,32,238,222),
        new(11,302,250,214), new(286,298,251,228), new(551,299,262,228), new(818,301,267,218), new(1120,284,235,251), new(1390,298,233,219), new(1641,299,268,215),
        new(10,555,264,236), new(289,558,256,233), new(562,559,244,232), new(867,543,183,262), new(1142,541,178,265), new(1412,542,181,265), new(1690,536,172,270));
    private static readonly Sheet Finish = new("Finish",
        new(18,41,280,245), new(338,46,271,235), new(650,45,271,236), new(956,45,282,241),
        new(84,333,148,275), new(364,329,213,282), new(686,331,196,278), new(985,326,237,286),
        new(13,660,285,255), new(323,664,289,250), new(639,659,291,258), new(953,655,278,265),
        new(16,963,278,266), new(329,993,283,222), new(647,961,274,269), new(960,960,273,269));
    private static readonly Sheet Refine = new("Refine",
        new(23,51,268,238), new(332,48,279,242), new(651,31,270,260), new(961,15,265,283),
        new(22,335,274,270), new(333,367,271,218), new(648,356,270,236), new(952,349,282,243),
        new(20,653,269,260), new(324,656,289,247), new(639,659,286,250), new(954,653,280,247),
        new(43,950,226,293), new(369,953,198,288), new(667,960,230,282), new(976,944,237,294));
    private static readonly Sheet Trims = new("Trims",
        new(12,38,279,256), new(329,43,280,240), new(638,19,290,278), new(953,40,282,225),
        new(51,336,213,257), new(327,345,281,250), new(667,321,229,286), new(944,355,300,214),
        new(18,663,280,228), new(328,659,277,253), new(645,646,277,272), new(950,635,294,292),
        new(10,972,295,258), new(326,979,290,238), new(639,963,284,261), new(950,956,285,274));
    private static readonly Sheet Chests1 = new("Chests1",
        new(64,65,128,106), new(298,65,128,105), new(532,65,129,106), new(756,53,141,118), new(995,62,134,109), new(1232,65,129,106), new(1468,62,129,110),
        new(39,280,177,147), new(277,280,174,145), new(510,280,176,146), new(734,267,188,163), new(977,279,179,147), new(1215,280,173,146), new(1446,278,178,151),
        new(23,497,209,172), new(259,497,210,173), new(493,497,210,174), new(720,485,219,187), new(961,494,211,178), new(1197,496,208,172), new(1430,493,213,179),
        new(10,711,231,208), new(251,709,228,207), new(487,711,224,202), new(718,707,228,210), new(954,710,227,205), new(1190,703,222,210), new(1423,701,231,214));
    private static readonly Sheet Chests2 = new("Chests2",
        new(77,58,132,104), new(313,56,130,105), new(538,54,133,108), new(766,50,138,112), new(997,53,138,109), new(1229,52,138,110), new(1465,51,138,112),
        new(49,250,178,139), new(285,246,179,142), new(516,246,182,142), new(749,244,180,145), new(982,249,181,140), new(1215,242,182,147), new(1450,247,180,142),
        new(30,467,217,175), new(271,467,213,172), new(500,466,215,175), new(733,460,217,181), new(967,468,217,174), new(1201,460,217,181), new(1435,464,215,177),
        new(14,688,235,215), new(254,696,231,205), new(490,669,225,232), new(720,671,232,230), new(959,689,229,212), new(1193,678,229,224), new(1425,688,234,217));
    private static readonly Sheet Chests3 = new("Chests3",
        new(72,83,133,108), new(305,84,135,108), new(535,83,134,108), new(765,83,132,108), new(995,84,134,107), new(1223,82,135,109), new(1454,83,134,108),
        new(52,286,169,140), new(283,285,171,141), new(512,285,174,142), new(743,286,174,140), new(972,285,175,142), new(1202,284,179,143), new(1436,285,174,141),
        new(30,487,213,175), new(262,489,212,173), new(494,487,213,175), new(726,488,209,174), new(954,487,211,175), new(1188,486,213,176), new(1418,487,215,175),
        new(15,691,230,225), new(249,693,231,223), new(482,686,230,230), new(715,691,227,225), new(946,699,228,217), new(1179,692,227,224), new(1410,690,235,227));
}

// 类别放左下，左上给需求标记，右下给数量。格子里已有名称时由调用方先扣除标题高度。
// 同一张透明图集，按实际轮廓裁切。数字由界面绘制，不随贴图缩放。
internal static class DesignInsignia
{
    private static Texture2D atlas;
    private static Texture2D Atlas=>atlas ? atlas : atlas=Resources.Load<Texture2D>("UI/DesignInsignia");
    private static readonly RectInt[] scrolls={
        new(18,512,485,493),new(527,512,481,493),new(1033,512,484,493)
    };
    internal static void Filter(Rect r) =>
        PartySkin.DrawCutout(r,Atlas,new RectInt(1043,12,470,466));
    internal static void Scroll(Rect r,DecorationRace race) =>
        PartySkin.DrawCutout(r,Atlas,scrolls[(int)race],.91f);
}

internal static class ItemKinds
{
    internal enum Kind { 无=-1, 基础材料, 加工品, 装备, 符文, 装饰品, 原石, 宝石, 图纸, 特殊物品, 设计图 }
    // 按原图轮廓取景，让窄瓶、剑尖和扁宝石在小角标中保持各自比例。
    private static readonly RectInt[] cells =
    {
        new(36,56,359,342), new(487,24,280,388), new(859,24,369,379),
        new(54,431,320,378), new(432,430,390,373), new(877,431,336,376),
        new(24,876,382,321), new(427,839,392,388), new(851,841,370,373)
    };
    private static Texture2D sheet;
    private static readonly Dictionary<string,Kind> byId=new();
    internal static Kind Identify(string id)
    {
        if (string.IsNullOrEmpty(id)) return Kind.无;
        if (byId.TryGetValue(id,out var known)) return known;
        if (DecorationDesign.TryRace(id,out _)) return byId[id]=Kind.设计图;
        if (BlueprintOffer.Find(id)!=null) return byId[id]=Kind.图纸;
        if (EquipmentRegistry.Find(id)!=null) return byId[id]=Kind.装备;
        if (RuneRegistry.Find(id)!=null) return byId[id]=Kind.符文;
        if (GemRegistry.Find(id)!=null) return byId[id]=Kind.宝石;
        // 行会凭证可能在第一次查询后才注册，不缓存未识别的物品。
        var item=ItemRegistry.Find(id);
        if(item==null) return Kind.无;
        return byId[id]=item.type switch
        {
            ItemType.ProcessingSupply=>Kind.加工品,
            ItemType.Rune or ItemType.ManaShard=>Kind.符文,
            ItemType.Decoration=>Kind.装饰品,
            ItemType.RawGem=>Kind.原石,
            ItemType.Gem=>Kind.宝石,
            ItemType.Special=>Kind.特殊物品,
            ItemType.Miscellaneous when TreasureChest.IsChest(id)=>Kind.特殊物品,
            ItemType t when CitySupply.Basic(t)=>Kind.基础材料,
            _=>Kind.无
        };
    }

    internal static string Hover(string id,string name) =>
        ManaShard.Find(id)?.Help ?? (Identify(id)==Kind.基础材料 ? $"{name}  ·  {ItemRegistry.Find(id).TypeLabel}" : name);

    internal static string HoveredType { get; private set; }
    internal static void ClearHover() => HoveredType=null;

    internal static void Draw(Rect rect,string id)
    {
        if (Event.current.type==EventType.Repaint) Draw(rect,Identify(id),id);
    }
    internal static void Draw(Rect rect,Kind kind,string id=null)
    {
        float size=Mathf.Min(rect.width,rect.height);
        if (Event.current.type!=EventType.Repaint || kind==Kind.无 || size<26) return;
        if (!sheet) sheet=Resources.Load<Texture2D>("UI/ItemKinds");
        if (!sheet) return;
        var badge=PartySkin.ItemBadge(rect,left:true);
        if(kind==Kind.设计图) DesignInsignia.Filter(badge);
        else PartySkin.DrawCutout(badge,sheet,cells[(int)kind],mirrorX:kind==Kind.装备);
        if(GUI.enabled && badge.Contains(Event.current.mousePosition))
            HoveredType=kind==Kind.符文 && ManaShard.Find(id)!=null ? "魔力残片" : kind.ToString();
    }
}
