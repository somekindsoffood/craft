using UnityEngine;
using SlotGrid = InventorySystem.SlotGrid;

public sealed partial class GamePlaceholder
{
    private bool forgeToolsOpen;
    private int forgeSlot = -1; // -1 为主工具，其余为当前工具的模块槽序号。
    private bool includeLockedParts;
    private Vector2 forgeCatalogScroll;
    private string forgeMessage;

    private static ForgePart[] StationParts(BlacksmithFunction station) => station switch
    {
        BlacksmithFunction.Processing => ForgePart.ProcessingParts,
        BlacksmithFunction.Enchanting => ForgePart.MagicParts,
        _ => ForgePart.All
    };

    // 各图集按存档编号顺序排列。使用原图透明轮廓的外接矩形，避免相邻部件露边。
    private sealed class ToolSheet
    {
        private readonly string path;
        private readonly RectInt[] cells;
        private Texture2D texture;

        internal ToolSheet(string path, params RectInt[] cells)
        {
            this.path=path;
            this.cells=cells;
        }

        internal void Draw(Rect area,int index)
        {
            if(!texture) texture=Resources.Load<Texture2D>(path);
            PartySkin.DrawCutout(area,texture,cells[index],.88f);
        }
    }

    private static readonly ToolSheet AtelierTools = new("UI/AtelierTools",
        new RectInt(9,21,233,226), new RectInt(273,15,219,233), new RectInt(519,9,238,242), new RectInt(780,7,229,244), new RectInt(1038,13,226,238), new RectInt(1299,7,220,246),
        new RectInt(6,263,244,238), new RectInt(269,265,231,235), new RectInt(519,269,240,236), new RectInt(771,263,248,246), new RectInt(1032,283,244,216), new RectInt(1290,262,241,246),
        new RectInt(8,524,237,235), new RectInt(287,520,195,238), new RectInt(517,516,236,246), new RectInt(784,514,212,248), new RectInt(1032,525,240,230), new RectInt(1287,525,241,227),
        new RectInt(9,774,230,241), new RectInt(254,778,252,239), new RectInt(526,779,225,238), new RectInt(753,780,266,236), new RectInt(1032,779,236,235), new RectInt(1293,772,231,246));

    private static readonly ToolSheet AtelierForge = new("UI/AtelierForge",
        new RectInt(24,16,188,190), new RectInt(235,27,185,165), new RectInt(429,10,195,202), new RectInt(643,12,184,190), new RectInt(843,10,173,199), new RectInt(1046,9,195,191),
        new RectInt(11,233,199,171), new RectInt(221,219,197,189), new RectInt(427,220,199,188), new RectInt(639,226,186,182), new RectInt(843,225,189,187), new RectInt(1049,237,200,167),
        new RectInt(13,428,191,195), new RectInt(220,443,200,157), new RectInt(431,427,191,192), new RectInt(636,422,193,189), new RectInt(840,436,191,165), new RectInt(1047,433,205,178),
        new RectInt(11,628,201,199), new RectInt(230,627,174,199), new RectInt(424,633,201,187), new RectInt(643,633,175,187), new RectInt(841,628,197,191), new RectInt(1053,626,198,201),
        new RectInt(20,827,177,201), new RectInt(224,835,184,191), new RectInt(448,832,154,194), new RectInt(636,832,186,194), new RectInt(839,834,195,191), new RectInt(1041,831,214,193),
        new RectInt(11,1030,200,202), new RectInt(218,1037,204,183), new RectInt(437,1034,177,192));

    private static readonly ToolSheet AtelierCut = new("UI/AtelierCut",
        new RectInt(17,12,197,223), new RectInt(241,18,210,211), new RectInt(468,16,215,219), new RectInt(702,10,205,225), new RectInt(930,13,203,218), new RectInt(1166,12,191,220),
        new RectInt(16,254,197,210), new RectInt(246,250,196,212), new RectInt(465,267,221,190), new RectInt(715,262,182,190), new RectInt(930,253,200,207), new RectInt(1156,251,205,200),
        new RectInt(13,477,207,212), new RectInt(247,481,200,201), new RectInt(459,489,224,192), new RectInt(694,487,212,186), new RectInt(921,474,218,212), new RectInt(1151,489,219,192),
        new RectInt(9,704,213,202), new RectInt(237,706,213,199), new RectInt(460,707,221,198), new RectInt(699,693,197,215), new RectInt(918,697,219,210), new RectInt(1156,699,194,215),
        new RectInt(9,926,217,212), new RectInt(238,928,210,203), new RectInt(470,930,194,201), new RectInt(695,922,200,213), new RectInt(921,925,218,210));

    private static readonly ToolSheet AtelierArcane = new("UI/AtelierArcane",
        new RectInt(21,9,189,215), new RectInt(245,8,213,215), new RectInt(478,7,195,212), new RectInt(696,7,212,217), new RectInt(936,16,201,207), new RectInt(1162,12,206,216),
        new RectInt(11,247,206,206), new RectInt(240,242,218,209), new RectInt(469,239,213,216), new RectInt(693,243,209,212), new RectInt(923,238,220,215), new RectInt(1168,240,198,214),
        new RectInt(9,465,212,209), new RectInt(252,467,172,217), new RectInt(480,466,172,216), new RectInt(697,467,201,211), new RectInt(931,469,203,209), new RectInt(1154,483,214,184),
        new RectInt(16,696,201,213), new RectInt(236,693,204,211), new RectInt(464,696,215,210), new RectInt(693,696,217,210), new RectInt(945,694,181,212), new RectInt(1164,687,196,225),
        new RectInt(6,929,216,209), new RectInt(248,927,192,211), new RectInt(477,913,191,226), new RectInt(693,919,218,220), new RectInt(936,919,185,220), new RectInt(1151,919,219,220));

    internal static void DrawToolPart(Rect area,ForgePart part)
    {
        if(Event.current.type!=EventType.Repaint) return;
        int id=(int)part.id;
        if(part.Main)
        {
            int index=id>=200 ? id-200+16 : id>=100 ? id-100+8 : id-1;
            AtelierTools.Draw(area,index);
        }
        else if(id>=208) AtelierArcane.Draw(area,id-208);
        else if(id>=108) AtelierCut.Draw(area,id-108);
        else AtelierForge.Draw(area,id-9);
    }

    private void ResetToolPicker(BlacksmithFunction station)
    {
        var rack=blacksmithWorkshop.RackFor(station);
        int first=System.Array.IndexOf(rack.modules,ForgeId.空);
        PickToolSlot(first>=0 ? first : rack.modules.Length>0 ? 0 : -1);
        includeLockedParts=false;
    }

    private void PickToolSlot(int slot)
    {
        forgeSlot=slot;
        forgeCatalogScroll=Vector2.zero;
        forgeMessage=null;
    }

    private void FitToolPart(BlacksmithFunction station,ForgeId id,int slot)
    {
        if(blacksmithWorkshop.ChangeForge(id,slot,out var message,station) && slot<0)
            ResetToolPicker(station);
        forgeMessage=message;
    }

    internal static string ToolTipFor(ForgePart part)
    {
        string slots=part.Main ? $"\n产能 {part.capacity:+0;-0;0}   维护 {part.upkeep} 金币 / 回合\n模块槽  {string.Join(" · ",part.slots.ToCharArray())}" : "";
        return $"{part.Name}  ·  {part.tier} 阶{ForgePart.Kind(part.kind)}  ·  工匠 {part.Level} 级{slots}\n{part.text}";
    }

    private GUIStyle toolCaption,toolTitle,toolEffect;
    private ForgePart describedTool;
    private float descriptionWidth;
    private GUIContent toolDescription;

    // 按效果分句换行，保证加成和百分数在同一行。
    private GUIContent ToolBonusText(ForgePart tool, float width)
    {
        if (describedTool == tool && Mathf.Approximately(width, descriptionWidth)) return toolDescription;
        describedTool = tool;
        descriptionWidth = width;
        string text = tool.text;
        var result = new System.Text.StringBuilder();
        int line = 0, clause = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (i + 1 < text.Length && text[i] is not ('，' or '。' or '、' or '；')) continue;
            if (clause > line && toolEffect.CalcSize(new GUIContent(text.Substring(line,i+1-line))).x > width)
            {
                result.AppendLine(text.Substring(line,clause-line));
                line = clause;
            }
            clause = i + 1;
        }
        result.Append(text.Substring(line));
        return toolDescription = new GUIContent(result.ToString());
    }
    private void DrawForgeTools(Rect area,BlacksmithFunction station)
    {
        var shop=blacksmithWorkshop;
        var rack=shop.RackFor(station);
        if(forgeSlot>=rack.modules.Length) PickToolSlot(-1);
        bool unlocked=station switch
        {
            BlacksmithFunction.Enchanting => shop.CanChangeMagic,
            BlacksmithFunction.Processing => shop.CanChangeProcessing,
            _ => shop.CanChangeForge
        };
        bool desk=WorkshopCards.Desk;
        var ink=new Color(.22f,.115f,.058f);
        toolCaption??=PartySkin.Label(14,ink,true,true);
        toolTitle??=PartySkin.Label(18,ink,true,true);
        var left=Rect.MinMaxRect(area.x+area.width*.023f,area.y+area.height*.062f,
            area.x+area.width*.30f,area.yMax-area.height*.065f);
        var right=Rect.MinMaxRect(area.x+area.width*.354f,area.y+area.height*.046f,
            area.xMax-area.width*.04f,area.yMax-area.height*.068f);
        if(!desk) partySkin.Panel(PartySkin.Inset(left,-8),true);
        if(DrawToolRack(left,station,rack,unlocked)) return;

        bool main=forgeSlot<0;
        char kind=main ? '主' : rack.Main.slots[forgeSlot];
        string heading=main ? "更换主工具" : ForgePart.Kind(kind)+"模块";
        var header=new Rect(right.x,right.y,right.width,area.height*.116f);
        GUI.Label(new Rect(header.x,header.y,140,header.height*.53f),heading,desk ? toolTitle : partySkin.center);
        var filter=new Rect(header.x+150,header.y+header.height*.27f-15,96,31);
        for(int i=0;i<2;i++)
        {
            if(WorkshopChoice(filter,i==0?"已拥有":"全部",includeLockedParts==(i==1)))
            {
                includeLockedParts=i==1;
                forgeCatalogScroll=Vector2.zero;
                forgeMessage=null;
            }
            filter.x+=102;
        }
        GoldWithAmount(new Rect(header.xMax-108,header.y+header.height*.27f-20,38,38),gold,100,"持有金币");
        var line=new Rect(header.x,header.center.y,header.width,header.height*.48f);
        string hint=main ? "更换主工具会收回原有模块" : $"第 {forgeSlot+1} 槽   ·   最高 {rack.Main.tier} 阶   ·   同名模块限装一件";
        string note=unlocked ? forgeMessage??$"工匠 {shop.ForgeLevel} 级     ·     {hint}" : "本回合已消耗产能或队列未清空，暂时无法更换";
        GUI.Label(line,note,desk ? toolCaption : partySkin.center);

        var parts=StationParts(station);
        bool Listed(ForgePart p) => p.Main==main && (kind=='万' || p.kind==kind) &&
            (includeLockedParts || rack.owned.Contains(p.id) && (main || rack.Fits(p,forgeSlot)));
        int count=0;
        foreach(var p in parts) if(Listed(p)) count++;
        var view=right;
        view.yMin=area.y+area.height*.211f;
        if(count==0)
        {
            WoodLabel(new Rect(view.x,view.center.y-20,view.width,40),main ? "尚未获得主工具，可切换到「全部」查看" :
                "暂无适合此槽位的模块，可切换到「全部」查看",partySkin.center,false,true);
            return;
        }

        var grid=EnchantGrid(view,count,out var content);
        forgeCatalogScroll.y=Mathf.Clamp(forgeCatalogScroll.y,0,Mathf.Max(0,content.height-view.height));
        bool inside=GUI.enabled && view.Contains(Event.current.mousePosition);
        ForgePart pick=null;
        forgeCatalogScroll=GUI.BeginScrollView(view,forgeCatalogScroll,content);
        int index=0;
        foreach(var p in parts)
        {
            if(!Listed(p)) continue;
            var cell=grid.Cell(index/grid.columns,index%grid.columns);
            index++;
            if(cell.yMax<forgeCatalogScroll.y || cell.y>=forgeCatalogScroll.y+view.height) continue;
            bool worn=main ? rack.main==p.id : System.Array.IndexOf(rack.modules,p.id)>=0;
            bool hover=inside && cell.Contains(Event.current.mousePosition);
            string blocked=!rack.owned.Contains(p.id) ? "未获得" :
                !main && !rack.Fits(p,forgeSlot) ? "主工具位阶不足" : shop.ForgeLevel<p.Level ? $"需工匠 {p.Level} 级" : null;
            var art=SlotGrid.Art(cell);
            StockLedger.Slot(art,hover:hover,dark:desk);
            var tint=GUI.color;
            if(blocked!=null) GUI.color*=new Color(.66f,.66f,.66f,.6f);
            DrawToolPart(art,p);
            GUI.color=tint;
            DrawCardRank(art,p.tier);
            if(worn) PartySkin.SelectionMark(art);
            else if(blocked!=null) WoodLabel(new Rect(art.x,art.yMax-26,art.width,23),blocked,partySkin.center,true,true);
            partySkin.ItemCaption(cell,p.Name,desk);
            if(hover) craftTip=ToolTipFor(p)+(blocked==null ? "" : "\n"+blocked);
            if(GUI.Button(cell,GUIContent.none,GUIStyle.none) && !worn && unlocked && blocked==null) pick=p;
        }
        GUI.EndScrollView();
        if(pick!=null) FitToolPart(station,pick.id,forgeSlot);
    }

    private bool DrawToolRack(Rect left,BlacksmithFunction station,ForgeRack rack,bool unlocked)
    {
        var tool=rack.Main;
        var caption=WorkshopCards.Desk ? toolCaption : partySkin.center;
        float x=left.center.x, y=left.y;
        float size=Mathf.Min(left.width*.71f,left.height*.285f,178);
        bool DrawSocket(Rect art,int slot,ForgePart part,string label)
        {
            bool hover=GUI.enabled && art.Contains(Event.current.mousePosition);
            bool main=slot<0;
            StockLedger.Slot(art,hover:hover,empty:part==null);
            if(part==null)
            {
                float side=art.width*(hover?.56f:.51f);
                DrawInlay(AtCenter(art.center,side,side),6);
            }
            else
            {
                DrawToolPart(art,part);
                DrawCardRank(art,part.tier);
            }
            if(slot==forgeSlot) StockLedger.Focus(art);
            float width=main ? left.width : left.width/3;
            var line=new Rect(art.center.x-width/2,art.yMax+2,width,24);
            if(main) GUI.Label(line,label,WorkshopCards.Desk ? toolTitle : partySkin.center);
            else partySkin.ItemCaption(line,label);
            if(hover)
            {
                craftTip=part==null ? (main?"选择主工具":"选择"+label+"模块") :
                    ToolTipFor(part)+"\n左键更换   ·   右键卸下"+(main?"主工具和全部模块":"模块");
                if(unlocked && part!=null && Event.current.type==EventType.MouseDown && Event.current.button==1)
                {
                    Event.current.Use();
                    FitToolPart(station,ForgeId.空,slot);
                    return true;
                }
            }
            if(GUI.Button(art,GUIContent.none,GUIStyle.none)) PickToolSlot(slot);
            return false;
        }

        if(DrawSocket(new Rect(x-size/2,y,size,size),-1,tool,tool?.Name??"装配主工具")) return true;
        if(tool==null) return false;
        y+=size+31;
        float gap=Mathf.Min(54,left.width*.205f);
        var capacity=new Rect(x-gap-37,y,28,28);
        CapacityIcon(capacity);
        var number=new Rect(capacity.xMax,y,50,capacity.height);
        GUI.Label(number,rack.Capacity.ToString("+0;-0;0"),caption);
        if(capacity.Contains(Event.current.mousePosition) || number.Contains(Event.current.mousePosition))
            craftTip="每回合产能变化";
        GoldWithAmount(new Rect(x+gap-25,y-3,30,30),rack.Upkeep,64,"每回合维护费用");
        y+=30;
        toolEffect ??= new GUIStyle(caption) { wordWrap=true, alignment=TextAnchor.MiddleCenter, fontSize=15 };
        var effect = ToolBonusText(tool,left.width);
        float effectHeight = Mathf.Ceil(toolEffect.CalcHeight(effect,left.width));
        GUI.Label(new Rect(left.x,y,left.width,effectHeight),effect,toolEffect);
        y+=effectHeight+8;
        if(rack.main==ForgeId.泰坦锻造机)
        {
            string recipe=EquipmentRegistry.Find(rack.lastRecipe)?.displayName??"连续生产";
            GUI.Label(new Rect(left.x,y,left.width,24),$"{recipe}    {rack.consecutive}/5",caption);
            y+=26;
        }
        int n=rack.modules.Length;
        int rows=(n+2)/3;
        float height=left.yMax-y-42;
        float pitch=left.width/3;
        float side=Mathf.Min(92,pitch-6,height/Mathf.Max(1,rows)-29);
        y+=Mathf.Max(0,(height-rows*(side+29))*.5f);
        for(int i=0;i<n;i++)
        {
            int row=i/3,cols=Mathf.Min(3,n-row*3);
            var art=new Rect(x+(i%3-(cols-1)*.5f)*pitch-side*.5f,y+row*(side+29),side,side);
            var mod=ForgePart.Get(rack.modules[i]);
            if(DrawSocket(art,i,mod,mod?.Name??ForgePart.Kind(tool.slots[i]))) return true;
        }
        if(unlocked && (forgeSlot<0 || rack.modules[forgeSlot]!=ForgeId.空) &&
            WorkshopChoice(new Rect(x-66,left.yMax-36,132,35),forgeSlot<0 ? "卸下主工具" : "卸下模块"))
        {
            FitToolPart(station,ForgeId.空,forgeSlot);
            return true;
        }
        return false;
    }

    private string ForgeDetails(BlacksmithFunction function,EquipmentDefinition gear,int mask,bool high)
    {
        var shop=blacksmithWorkshop;
        if(!shop.TryGetBlueprintQualityPreview(function,gear,inventory,mask,high,out var q,out _)) return "";
        var plan=shop.OptionsFor(gear.id).plan;
        bool twin=shop.BlueprintProficiency.GetUpgrades(gear.id).commerce>=3;
        string copies=shop.NextForgeGuaranteed(gear.id)
            ? (plan.standard ? "本单保底三件" : "本单至少两件")
            : $"双产 {plan.Double(twin)}%   三产 {plan.Triple}%";
        string result=$"\n{shop.Forge.Main?.Name??"无工具"}   评分 {q.totalScore:0.###}   工具 +{q.toolScore:0.##}   精研 +{q.researchScore:0.#}"+
            $"\n材料免耗 {plan.Waiver(q.materialScore>=2f)}%   {copies}   集中 {plan.focus}%";
        for(int i=0,n=0;i<q.probabilities.Length;i++)
            if(q.probabilities[i]>0)
                result+=(n++%3==0 ? "\n" : "    ")+EquipmentQualityRules.Label((EquipmentQuality)i)+$" {q.probabilities[i]:0.###}%";
        return result;
    }
}
