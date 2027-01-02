using UnityEngine;

// 筛选行与工艺使用同一格距。先按可用宽度排好所有行，再决定显示哪些图标。
internal readonly struct StockFilters
{
    internal const float Side=34, Pitch=Side+3, Top=50;
    internal const int Categories=(int)InventoryCategory.Designs+1;
    private readonly Rect first;
    private readonly int columns, typeColumns;
    internal readonly float TypeY, Divider;
    internal readonly int TypeRows;

    internal StockFilters(Rect row,int actions=Categories,float reserve=0)
    {
        first=row;
        columns=Mathf.Max(1,Mathf.FloorToInt(row.width/Side));
        TypeY=row.y+Pitch*((actions+columns-1)/columns);
        int count=EquipmentSpecializationRules.Definitions.Count+1;
        int capacity=Mathf.Max(1,Mathf.FloorToInt((row.width-reserve)/Side));
        TypeRows=(count+capacity-1)/capacity;
        typeColumns=(count+TypeRows-1)/TypeRows;
        Divider=TypeY+(TypeRows-1)*Pitch+Side+7;
    }

    internal Rect Action(int index) => new(first.x+index%columns*Side,first.y+index/columns*Pitch,Side,Side);
    internal Rect Type(int index) => new(first.x+index%typeColumns*Side,TypeY+index/typeColumns*Pitch,Side,Side);
    internal static InventoryCategory Category(int i) => i==0 ? InventoryCategory.All :
        i==Categories-1 ? InventoryCategory.Designs : (InventoryCategory)(i-1);
}

// 仓库、交易和交付共用的装订底图。分隔木条跟随过滤器和操作栏，不随屏幕拉长边角。
internal static class StockLedger
{
    private static Texture2D ledger, slots;
    private static readonly float[] SourceX={0,110,1426,1536};
    private static readonly float[] SourceY={0,108,165,196,888,919,1024};
    private static readonly RectInt[] Cells={
        new(31,28,586,589),new(637,28,586,589),new(32,637,586,583),new(639,639,584,575)
    };

    internal static void Board(Rect panel,float headerBottom,float footerTop,float spine=0,bool sidebar=false)
    {
        if(Event.current.type!=EventType.Repaint) return;
        if(!ledger) ledger=Resources.Load<Texture2D>("UI/ArtisanLedger");
        if(!ledger) return;

        void Slice(Rect dst,float x,float y,float width,float height)
        {
            if(dst.width<=0 || dst.height<=0) return;
            var uv=new Rect(x/1536,1-(y+height)/1024,width/1536,height/1024);
            GUI.DrawTextureWithTexCoords(PartySkin.PixelBounds(dst),ledger,uv);
        }

        System.Span<float> dx=stackalloc float[]{panel.x,panel.x+56,panel.xMax-56,panel.xMax};
        System.Span<float> dy=stackalloc float[]{panel.y,panel.y+Mathf.Min(56,headerBottom-panel.y-12),
            headerBottom-6,headerBottom+6,footerTop-6,footerTop+6,panel.yMax};
        for(int i=0;i<dx.Length-1;i++)
        for(int j=0;j<dy.Length-1;j++)
        {
            var cell=Rect.MinMaxRect(dx[i],dy[j],dx[i+1],dy[j+1]);
            float width=SourceX[i+1]-SourceX[i];
            if(j==5 && cell.height>60)
            {
                // 双行操作区只延展上方的空白，底角与单行页脚保持相同比例。
                Slice(new Rect(cell.x,cell.y,cell.width,cell.height-49),SourceX[i],919,width,12);
                Slice(new Rect(cell.x,cell.yMax-49,cell.width,49),SourceX[i],931,width,93);
            }
            else Slice(cell,SourceX[i],SourceY[j],width,SourceY[j+1]-SourceY[j]);
        }

        if(spine<=panel.x || spine>=panel.xMax) return;
        if(sidebar)
        {
            // 横向题栏旋转后整段铺满左栏，保留角饰和木边，标题下方无需拼接。
            var matrix=GUI.matrix;
            var bottom=new Vector3(panel.x,footerTop-6,0);
            GUI.matrix=matrix*Matrix4x4.TRS(bottom,Quaternion.Euler(0,0,-90),Vector3.one);
            float length=bottom.y-panel.y;
            const float edge=56;
            Slice(new Rect(0,0,length,edge),110,0,1426,108);
            Slice(new Rect(0,edge,length,spine-panel.x-edge),110,108,1426,57);
            GUI.matrix=matrix;
        }
        // 竖梁在底栏的木边处收口，不再把外框的宝石角饰贴在接缝上。
        Divider(spine,panel.y+6,footerTop-4);
    }

    // 书脊与库存页使用同一段木边，可单独隔开正文两栏而不切穿题栏。
    internal static void Divider(float x,float top,float bottom)
    {
        if(Event.current.type!=EventType.Repaint || bottom<=top) return;
        if(!ledger) ledger=Resources.Load<Texture2D>("UI/ArtisanLedger");
        if(!ledger) return;
        GUI.DrawTextureWithTexCoords(PartySkin.PixelBounds(Rect.MinMaxRect(x-5,top,x+5,bottom)),ledger,
            new Rect(0,1-863f/1024,17f/1536,650f/1024));
    }

    // 工艺台上的丝绒、铜包边与纸页分开取样，保留卷角的比例，避开中央的铁砧印记。
    private static Texture2D binding;
    private static void Binding(Rect rect,float x,float y,float w,float h)
    {
        if(rect.width<=0 || rect.height<=0) return;
        if(!binding) binding=Resources.Load<Texture2D>("UI/ArtisanWorkbench");
        if(binding) GUI.DrawTextureWithTexCoords(PartySkin.PixelBounds(rect),binding,
            new Rect(x/1050f,1-(y+h)/628f,w/1050f,h/628f));
    }

    internal static void Index(Rect panel,float heading)
    {
        if(Event.current.type!=EventType.Repaint) return;
        float split=panel.y+heading;
        var body=Rect.MinMaxRect(panel.x,split,panel.xMax,panel.yMax);
        // 对折绘制左侧花纹，窄栏和宽栏的上下角饰均不会被拉长。
        float half=body.width*.5f;
        for(int i=0;i<2;i++)
        {
            float x=body.x+half*i,u=i==0 ? 142 : 297,w=i==0 ? 155 : -155;
            Binding(new Rect(x,body.y,half,58),u,84,w,74);
            Binding(new Rect(x,body.y+58,half,body.height-116),u,158,w,250);
            Binding(new Rect(x,body.yMax-58,half,58),u,408,w,80);
        }
        Binding(new Rect(panel.x,panel.y,panel.width,heading+2),147,20,520,67);
        Spine(panel.x,panel);
        Spine(panel.xMax-8,panel);
    }

    private static void Spine(float x,Rect panel)
    {
        Binding(new Rect(x,panel.y,8,22),764,87,15,31);
        Binding(new Rect(x,panel.y+22,8,panel.height-44),764,118,15,327);
        Binding(new Rect(x,panel.yMax-22,8,22),764,445,15,41);
    }

    internal static void Seam(float x,float y,float width)
    {
        if(Event.current.type!=EventType.Repaint) return;
        var tint=GUI.color;
        GUI.color*=new Color(1,1,1,.46f);
        Binding(new Rect(x,y-1,width,3),233,484,400,8);
        GUI.color=tint;
    }

    internal static void Shelf(Rect area)
    {
        if(Event.current.type!=EventType.Repaint) return;
        if(!ledger) ledger=Resources.Load<Texture2D>("UI/ArtisanLedger");
        if(ledger) GUI.DrawTextureWithTexCoords(area,ledger,new Rect(0,.115f,1,.7f));
    }

    internal static void Slot(Rect art,bool selected=false,bool hover=false,bool empty=false,bool dark=false)
    {
        if(Event.current.type!=EventType.Repaint) return;
        if(!slots) slots=Resources.Load<Texture2D>("UI/ArtisanStockSlots");
        if(!slots) return;
        var tint=GUI.color;
        if(!hover) GUI.color*=new Color(1,1,1,empty ? .43f : dark ? 1 : .72f);
        PartySkin.DrawCutout(art,slots,Cells[hover?1:empty?2:0]);
        GUI.color=tint;
        if(selected) Focus(art);
    }

    internal static void Focus(Rect art)
    {
        if(Event.current.type!=EventType.Repaint) return;
        if(!slots) slots=Resources.Load<Texture2D>("UI/ArtisanStockSlots");
        if(slots) PartySkin.DrawCutout(art,slots,Cells[3]);
    }
}
