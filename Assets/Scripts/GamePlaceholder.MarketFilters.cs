using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private enum TradeField { Rank, Quality, Sort }
    private static readonly string[] TradeSortNames = { "名称", "品质", "位阶", "总价" };
    private readonly TradeFilter salesFilter = new(), goodsFilter = new();
    private TradeFilter openTradeFilter;
    private TradeField tradeField;
    private Rect tradeAnchor, tradeOptions;

    // 品质枚举有重叠。装备、材料分别占用独立的位，其余物品按位阶展示。
    private const int MaterialStart = (int)EquipmentQuality.Holy + 1;
    private static int Ungraded => MaterialStart + ItemQualityRules.Qualities.Count;
    private static int TradeGrade(InventoryCategory category, int quality)
    {
        if (category == InventoryCategory.Equipment) return Mathf.Clamp(quality, 0, MaterialStart - 1);
        if (category == InventoryCategory.Materials && quality != (int)ItemQuality.None)
            return MaterialStart + ItemQualityRules.Score((ItemQuality)quality);
        return Ungraded;
    }

    private static string GradeName(int grade) => grade < MaterialStart
        ? EquipmentQualityRules.Label((EquipmentQuality)grade)
        : grade == Ungraded ? "无品质" : ItemQualityRules.Label(ItemQualityRules.Qualities[grade - MaterialStart]);

    private sealed class TradeFilter
    {
        public string query = "", equipmentType;
        public int categories, ranks, grades, sort;
        public bool descending, available, basic;

        public void Reset()
        {
            query = "";
            equipmentType=null;
            categories = ranks = grades = sort = 0;
            descending = available = basic = false;
        }

        public static bool Includes(int mask, int index) => (mask & (1 << index)) != 0;
        public bool Accepts(InventoryCategory category, int rank, int quality, string name, string type)
        {
            return (categories == 0 || Includes(categories, (int)category)) &&
                (category!=InventoryCategory.Equipment || equipmentType==null || type==equipmentType) &&
                (ranks == 0 || Includes(ranks, Mathf.Clamp(rank, 0, EquipmentQualityRules.MaxRank))) &&
                (grades == 0 || Includes(grades, TradeGrade(category, quality))) &&
                (query.Length == 0 || name?.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    type?.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public List<T> Order<T>(IEnumerable<T> items, Func<T,string> name, Func<T,int> grade, Func<T,int> rank, Func<T,int> price)
        {
            if (sort == 0)
                return (descending ? items.OrderByDescending(name,StringComparer.Ordinal) : items.OrderBy(name,StringComparer.Ordinal))
                    .ThenByDescending(grade).ToList();
            var key = sort == 1 ? grade : sort == 2 ? rank : price;
            return (descending ? items.OrderByDescending(key) : items.OrderBy(key)).ThenBy(name,StringComparer.Ordinal).ToList();
        }
    }

    private static int StockGrade(InventoryItem i) => i.equipment != null ? (int)i.equipment.quality : (int)(i.item?.quality ?? ItemQuality.None);
    private static int StockRank(InventoryItem i) => i.equipment?.rank ?? i.item?.rank ?? 0;
    private static string StockName(InventoryItem i) => i.equipment?.displayName ?? i.displayName;

    private List<InventoryItem> OrderedStock()
    {
        bool Visible(InventoryItem i) => (!salesFilter.available || CalculateSellPrice(i) > 0) &&
            salesFilter.Accepts(InventorySystem.CategoryOf(i), StockRank(i), StockGrade(i),
                StockName(i), i.equipment?.category ?? i.item?.TypeLabel);
        return salesFilter.Order(MarketBag.GetItems().Where(Visible), StockName, StockGrade, StockRank, CalculateSellPrice);
    }

    private List<MarketGood> OrderedGoods()
    {
        bool Visible(MarketGood g)
        {
            if ((goodsFilter.basic && !g.IsBasicMaterial) || (goodsFilter.available && StockCost(g,1) > gold)) return false;
            if (g.isEquipment)
                return goodsFilter.Accepts(InventoryCategory.Equipment, g.rank, g.quality, g.displayName,
                    g.soldEquipment?.category ?? EquipmentRegistry.Find(g.definitionId)?.category);
            var def = ItemRegistry.Find(g.definitionId);
            var type = g.soldGem?.type ?? def?.type ?? ItemType.Special;
            return goodsFilter.Accepts(InventorySystem.CategoryOf(type, g.definitionId), g.rank, g.quality,
                g.displayName, g.soldGem?.TypeLabel ?? def?.TypeLabel);
        }
        return goodsFilter.Order(StockRows().Where(Visible), g=>g.displayName, g=>g.quality, g=>g.rank, g=>StockCost(g,StockCount(g)));
    }

    private void OnTradeFilterChange(TradeFilter filter)
    {
        if(!TradeFilter.Includes(filter.categories,(int)InventoryCategory.Equipment)) filter.equipmentType=null;
        if (filter == visitBagFilter) visitBagPage = 0;
        else if (filter == visitGoodsFilter) visitShelfPage = 0;
        else if (filter == goodsFilter) marketPage = 0;
        else tradeBagPage = 0;
        tradeInfoSide = tradeMenuSide = 0;
        tradingNotice = null;
    }

    private static string RankName(int rank) => rank == 0 ? "无位阶" : rank + " 阶";
    private static string FilterName(int mask, string name, Func<int,string> label)
    {
        if (mask == 0) return "全部" + name;
        int n = 0, last = 0;
        for (int i=0; mask>0; i++, mask>>=1)
            if ((mask & 1) != 0) { n++; last=i; }
        return n == 1 ? label(last) : name + " · " + n;
    }

    private void TradeSymbol(Rect r,int index,bool selling)
    {
        switch(index)
        {
            case 1: HallGlyph(r,Seal.Rank); break;
            case 2: RosterGlyph(r,RosterIcon.Diamond); break;
            case 3: HallGlyph(r,selling?Seal.Market:Seal.Gold); break;
            case 4: WorkshopGlyph(r,2); break;
            case 5: ActionGlyph(r,11); break;
            case 6: WorkshopGlyph(r,1); break;
        }
    }

    // 两侧保留相同的筛选区，切换类别时不移动货架或改变每页容量。
    private static StockFilters TradeFilters(Rect rect) =>
        new(new Rect(rect.x+6,rect.y+StockFilters.Top-13,rect.width-12,StockFilters.Side),StockFilters.Categories+5);

    private void TradeToolbar(Rect rect, TradeFilter filter,string title)
    {
        bool selling = filter == salesFilter || filter == visitBagFilter;
        var source = new Rect(rect.x + 6, rect.y + 2, 106, 30);
        bool FilterIcon(Rect cell,int index,string tip,bool active=false,string count=null)
        {
            bool hover=GUI.enabled && cell.Contains(Event.current.mousePosition);
            bool open=active || hover;
            float side=StockFilters.Side-(hover?2:4);
            var graphic=AtCenter(cell.center,side,side);
            if(open) partySkin.Glow(graphic.center,48,active?PartySkin.Gold:PartySkin.Teal);
            TradeSymbol(graphic,index,selling);
            if(!string.IsNullOrEmpty(count)) HallValue(new Rect(graphic.xMax-15,graphic.yMax-18,18,18),count);
            if(hover) craftTip=tip;
            return GUI.Button(cell,GUIContent.none,GUIStyle.none);
        }
        if(title!=null) GUI.Label(source,title,partySkin.strong);
        else if (selling)
        {
            if (!AtHomeMarket) GUI.Label(source,"我的背包",partySkin.strong);
            else if (WorkshopChoice(source, tradeFromField ? "驻队 · 切换" : "仓库 · 切换"))
            {
                tradeFromField = !tradeFromField;
                lastTradeBag = MarketBag;
                tradeSales.Clear();
                OnTradeFilterChange(filter);
            }
        }
        else
        {
            if(filter==goodsFilter) Mark(Hint.Basic,source);
            if (filter==goodsFilter && Step == Lesson.Market && !filter.basic) Guide(source,"筛选基础材料。");
            if (FilterIcon(source,6,"只看基础材料",filter.basic))
            {
                bool enable = !filter.basic;
                if (enable) filter.categories = 0;
                if (filter==goodsFilter && Step == Lesson.Market) filter.Reset();
                filter.basic = enable;
                OnTradeFilterChange(filter);
            }
        }

        var search = new Rect(source.xMax + 7, source.y, rect.width-318, 30);
        partySkin.Panel(search, true);
        var field = new Rect(search.x+9, search.y+3, search.width-41, 24);
        string key = selling ? "sellSearch" : "buySearch";
        GUI.SetNextControlName(key);
        var query = GUI.TextField(field,filter.query,32,partySkin.search);
        if (query.Length == 0)
        {
            if (GUI.GetNameOfFocusedControl()!=key) GUI.Label(field,"搜索名称或类型",partySkin.hint);
        }
        else if (GUI.Button(new Rect(search.xMax-31,search.y,30,30),"×",partySkin.strong)) query="";
        if (query != filter.query)
        {
            filter.query = query;
            OnTradeFilterChange(filter);
        }

        var filters=TradeFilters(rect);
        for(int i=0;i<StockFilters.Categories;i++)
        {
            var category=StockFilters.Category(i);
            bool all=category==InventoryCategory.All;
            bool active=all ? filter.categories==0 && !filter.basic : TradeFilter.Includes(filter.categories,(int)category);
            if(!BagCategoryButton(filters.Action(i),category,active)) continue;
            filter.categories=all ? 0 : filter.categories ^ (1<<(int)category);
            filter.basic=false;
            GUI.FocusControl(null);
            OnTradeFilterChange(filter);
        }
        if(TradeFilter.Includes(filter.categories,(int)InventoryCategory.Equipment))
        {
            string before=filter.equipmentType;
            InventorySystem.DrawEquipmentFilters(filters,ref filter.equipmentType,StockTypeButton,partySkin);
            if(before!=filter.equipmentType) OnTradeFilterChange(filter);
        }

        Rect Tab(int i) => filters.Action(StockFilters.Categories+i-1);
        void Dropdown(int i, TradeField kind, string label, bool active)
        {
            var tab = Tab(i);
            bool opened = openTradeFilter == filter && tradeField == kind;
            int mask=kind==TradeField.Rank ? filter.ranks : filter.grades;
            int n=0;
            for(int bits=mask;bits!=0;bits&=bits-1) n++;
            string amount=kind==TradeField.Sort ? (filter.descending?"↓":"↑") : n>0?n.ToString():null;
            string name=kind switch {TradeField.Rank=>"位阶",TradeField.Quality=>"品质",_=>"排序"};
            if (!FilterIcon(tab,i,name+" · "+label,active || opened,amount)) return;
            openTradeFilter = opened ? null : filter;
            tradeField = kind;
            tradeAnchor = tab;
            tradeOptions = new Rect(rect.x+6,tab.yMax+4,rect.width-12,
                kind == TradeField.Quality ? 183 : 132);
            GUI.FocusControl(null);
        }
        Dropdown(1, TradeField.Rank, FilterName(filter.ranks,"位阶",RankName), filter.ranks!=0);
        Dropdown(2, TradeField.Quality, FilterName(filter.grades,"品质",GradeName), filter.grades!=0);
        if (FilterIcon(Tab(3),3,filter==visitBagFilter ? ActiveVisit?.site.BuysItems==true ? "只看可出售的物品" : "只看交易相关物品" :
            filter==visitGoodsFilter && ActiveVisit?.site.BuysItems==true ? "只看有可售装备的类别" :
            selling ? "只看可出售的物品" : "只看买得起的物品",filter.available))
        {
            filter.available = !filter.available;
            OnTradeFilterChange(filter);
        }
        Dropdown(4, TradeField.Sort, TradeSortNames[filter.sort] + (filter.descending ? " ↓" : " ↑"), filter.sort!=0 || filter.descending);
        if (FilterIcon(Tab(5),5,"重置筛选和排序"))
        {
            filter.Reset();
            GUI.FocusControl(null);
            OnTradeFilterChange(filter);
        }
    }

    private void TradePager(Rect r, int pages, ref int page)
    {
        page = Mathf.Clamp(page,0,pages-1);
        if (openTradeFilter==null && tradeMenuSide==0 && GameUi.PageByWheel(r,pages,ref page))
            tradeInfoSide=0;
        DrawPageButtons(r,pages,ref page);
    }

    private void DrawPageButtons(Rect r,int pages,ref int page)
    {
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && pages>1;
        if (WorkshopChoice(new Rect(r.xMax-190,r.y+2,56,30),"上页")) page = (page+pages-1)%pages;
        if (WorkshopChoice(new Rect(r.xMax-62,r.y+2,56,30),"下页")) page = (page+1)%pages;
        GUI.enabled = enabled;
        GUI.Label(new Rect(r.xMax-134,r.y+2,72,30), $"{page+1} / {pages}", partySkin.caption);
    }

    // 按下时先拦截弹层范围内的事件，绘制时最后覆盖货架，避免点到下方商品。
    private void TradeFilterPopup()
    {
        var f = openTradeFilter;
        if (f == null || !GUI.enabled) return;
        var e = Event.current;
        var box = tradeOptions;
        bool paint = e.type == EventType.Repaint;
        if (!paint)
        {
            if (e.type != EventType.MouseDown) return;
            if (!box.Contains(e.mousePosition))
            {
                if (!tradeAnchor.Contains(e.mousePosition))
                {
                    openTradeFilter = null;
                    if (e.mousePosition.y > tradeAnchor.yMax) e.Use();
                }
                return;
            }
            e.Use();
            if (e.button != 0) { openTradeFilter = null; return; }
        }

        bool Option(Rect r, string label, bool selected, int id=-1)
        {
            bool over = r.Contains(e.mousePosition);
            if (!paint) return over;
            partySkin.ChoiceFrame(r,selected,over);
            if(id>=0 && r.width>=89)
            {
                var g=new Rect(r.x+5,r.y+4,26,26);
                if(tradeField==TradeField.Quality)
                {
                    if(id<MaterialStart)
                    {
                        partySkin.Glow(g.center,38,PartySkin.QualityHue((EquipmentQuality)id));
                        RosterGlyph(g,RosterIcon.Diamond);
                    }
                    else MaterialGradeGlyph(g,ItemQualityRules.Qualities[id-MaterialStart]);
                }
                else if(tradeField==TradeField.Rank) HallGlyph(g,Seal.Rank);
                else if(id==1) RosterGlyph(g,RosterIcon.Diamond);
                else HallGlyph(g,id==0?Seal.Contract:id==2?Seal.Rank:Seal.Gold);
                r.xMin+=31;
            }
            GUI.Label(r,label,selected?partySkin.onJade:partySkin.center);
            return false;
        }
        Rect Cell(int i,int cols,float y) => new(box.x+12+i%cols*(box.width-20)/cols,
            box.y+y+39*(i/cols),(box.width-20)/cols-4,34);
        void Multi(ref int mask, int id, Rect r, string label)
        {
            if (!Option(r,label,TradeFilter.Includes(mask,id),id==Ungraded?-1:id)) return;
            mask ^= 1 << id;
            OnTradeFilterChange(f);
        }

        if (paint)
        {
            PartySkin.Fill(box, PartySkin.Paper, 8);
            partySkin.Panel(box);
            string title=tradeField switch {
                TradeField.Quality=>"物品品质 · 可多选",
                TradeField.Rank=>"物品位阶 · 可多选", _=>"排序方式" };
            GUI.Label(new Rect(box.x+18,box.y+8,box.width-205,32),title,partySkin.section);
            PartySkin.Fill(new Rect(box.x+13,box.y+45,box.width-26,1),PartySkin.Rule);
        }
        if (Option(new Rect(box.xMax-84,box.y+8,72,30),"完成",true)) openTradeFilter=null;
        if (tradeField!=TradeField.Sort && Option(new Rect(box.xMax-162,box.y+8,72,30),"不限",false))
        {
            if (tradeField==TradeField.Rank) f.ranks=0;
            if (tradeField==TradeField.Quality) f.grades=0;
            OnTradeFilterChange(f);
        }
        switch (tradeField)
        {
            case TradeField.Rank:
                for(int i=0;i<=EquipmentQualityRules.MaxRank;i++)
                {
                    int rank=(i+1)%(EquipmentQualityRules.MaxRank+1);
                    Multi(ref f.ranks,rank,Cell(i,4,52),RankName(rank));
                }
                break;
            case TradeField.Quality:
                for(int i=0;i<MaterialStart;i++) Multi(ref f.grades,i,Cell(i,5,52),GradeName(i));
                if (paint) PartySkin.Fill(new Rect(box.x+13,box.y+131,box.width-26,1),PartySkin.Rule);
                Multi(ref f.grades,Ungraded,new Rect(box.xMax-240,box.y+8,72,30),GradeName(Ungraded));
                for(int i=MaterialStart;i<Ungraded;i++) Multi(ref f.grades,i,Cell(i-MaterialStart,ItemQualityRules.Qualities.Count,141),GradeName(i));
                break;
            case TradeField.Sort:
                for (int i=0;i<8;i++)
                {
                    bool desc = i>=4;
                    int order = i%4;
                    if (!Option(Cell(i,4,52),TradeSortNames[order]+(desc?" ↓":" ↑"),f.sort==order && f.descending==desc,order)) continue;
                    f.sort=order;
                    f.descending=desc;
                    openTradeFilter=null;
                    OnTradeFilterChange(f);
                }
                break;
        }
    }
}
