using System;
using UnityEngine;

internal sealed class TurnReceipt
{
    internal int opening,closing,sales,maintenance,rent,tax,counters,notices;
    internal long income;
    internal long Spending=>opening+income-closing;
    internal long OtherCosts=>Spending-maintenance-rent-tax-counters-notices;
}

public sealed partial class GamePlaceholder
{
    private GUIStyle walletValue, budgetNumber;
    private int NoticeFeesDue=>visitors.lastBellDay==Today?0:visitors.board.Due(Today);
    private long ExpectedSpending=>PlayerUpkeep()+ShopRent+ShopTax+CounterFee+NoticeFeesDue;

    private void BudgetShortcut(Rect r)
    {
        bool over=GUI.enabled && r.Contains(Event.current.mousePosition);
        if(over) craftTip="金币预算\n查看上回合收支与本回合预计支出";
        if(GUI.Button(r,GUIContent.none,GUIStyle.none)) OpenCityTool(CityTool.Budget);
        if(Event.current.type!=EventType.Repaint) return;
        walletValue??=PartySkin.Label(25,CountdownInk,true);
        var number=new GUIContent(gold.ToString("N0"));
        float side=r.height, x=r.x+side+4;
        walletValue.fontSize=Mathf.RoundToInt(side*.47f);
        while(walletValue.fontSize>13 && walletValue.CalcSize(number).x>r.xMax-x-7) walletValue.fontSize--;
        float width=walletValue.CalcSize(number).x;
        ShopFill(new Rect(r.x+side*.41f,r.y+side*.14f,width+side*.62f+17,side*.72f),
            over?new Color32(119,68,26,245):Walnut,9);
        HallGlyph(new Rect(r.x,r.y,side,side),Seal.Gold);
        GUI.Label(new Rect(x,r.y,width+5,r.height),number,walletValue);
    }

    private void ShopBudgetShortcut(Rect r)
    {
        var hit=GoldWithAmount(r,gold,126,"金币预算\n查看上回合收支与本回合预计支出",true);
        if(GUI.Button(hit,GUIContent.none,GUIStyle.none)) OpenCityTool(CityTool.Budget);
    }

    // 金币图标固定在槽位内，金额由图标右下角向外延展。
    private Rect GoldWithAmount(Rect r,int amount,float maxWidth,string tip,bool glow=false)
    {
        string number=amount.ToString("N0");
        float size=Mathf.Clamp(r.height*.55f,19,30);
        while(size>15 && partySkin.NumberWidth(number,size)>maxWidth) size-=1;
        float width=partySkin.NumberWidth(number,size);
        var center=new Vector2(Mathf.Max(r.xMax-Mathf.Min(5,r.width*.1f),r.x+5+width*.5f),
            r.yMax-Mathf.Min(9,r.height*.16f));
        var hit=r;
        hit.xMax=Mathf.Max(hit.xMax,center.x+width*.5f+3);
        if(GUI.enabled && hit.Contains(Event.current.mousePosition))
        {
            craftTip=tip;
            if(glow) partySkin.Glow(r.center,r.width*1.6f,PartySkin.Gold);
        }
        HallGlyph(r,Seal.Gold);
        partySkin.OutlinedValue(center,size,number,CountdownInk);
        return hit;
    }

    private void DrawBudget(Rect view)
    {
        PartySkin.Fill(view,new Color32(17,12,8,165));
        var panel=AtCenter(view.center,886,526);
        StockLedger.Board(panel,panel.y+66,panel.yMax-18);
        StockLedger.Divider(panel.center.x,panel.y+69,panel.yMax-21);
        GUI.BeginGroup(panel);
        HallGlyph(new Rect(24,12,46,46),Seal.Gold);
        GUI.Label(new Rect(78,13,450,42),$"金币预算      持有  {gold:N0}",partySkin.heading);
        if(PageCloseButton(new Rect(0,0,panel.width,panel.height))) CloseCityTool();
        budgetNumber??=new GUIStyle(partySkin.section){alignment=TextAnchor.MiddleRight};
        const float left=22,right=450,w=414;
        void Column(float x,string title)
        {
            GUI.Label(new Rect(x+7,74,w-14,38),title,partySkin.strong);
            StockLedger.Seam(x+10,112,w-20);
        }
        void Row(float x,int i,string label,string value,bool bold=false)
        {
            float y=116+34*i;
            if(bold) PartySkin.Fill(new Rect(x+13,y,w-26,35),new Color32(157,112,52,34),4);
            GUI.Label(new Rect(x+25,y,220,35),label,bold?partySkin.section:partySkin.body);
            GUI.Label(new Rect(x+216,y,w-242,35),value,budgetNumber);
        }
        string Coins(long amount)=>amount.ToString("N0");
        var p=ledger.previous;
        Column(left,ledger.lastDay>0?$"第 {ledger.lastDay} 回合    实际收支":"上回合实际收支");
        if(p!=null)
        {
            Row(left,0,"收入合计",Coins(p.income),true);
            Row(left,1,"访客委托与谢礼",Coins(p.sales));
            Row(left,2,"其他收入",Coins(p.income-p.sales));
            Row(left,3,"支出合计",Coins(p.Spending),true);
            Row(left,4,"军队与工具维护",Coins(p.maintenance));
            Row(left,5,"店租与炉火",Coins(p.rent));
            Row(left,6,"商业税",Coins(p.tax));
            Row(left,7,"柜台维护",Coins(p.counters));
            Row(left,8,"店铺公告",Coins(p.notices));
            Row(left,9,"采购与其他支出",Coins(p.OtherCosts));
            Row(left,10,"净收支",((long)p.closing-p.opening).ToString("+#,0;-#,0;0"),true);
        }
        else if(ledger.lastDay>0)
        {
            for(int i=0;i<Math.Min(3,ledger.summary.Count);i++)
                GUI.Label(new Rect(left+25,146+89*i,w-50,82),ledger.summary[i].Split(new[]{"   开店"},StringSplitOptions.None)[0],partySkin.body);
        }
        else GUI.Label(new Rect(left,256,w,64),"首回合结束后显示收支明细",partySkin.strong);
        Column(right,$"第 {Today} 回合    预计支出");
        long expected=ExpectedSpending;
        Row(right,0,"预计支出合计",Coins(expected),true);
        Row(right,1,"军队维护",Coins(PlayerPayroll()/PlayerDivisor));
        Row(right,2,"工具维护",Coins(blacksmithWorkshop.ToolUpkeep));
        Row(right,3,"店租与炉火",Coins(ShopRent));
        Row(right,4,"商业税",Coins(ShopTax));
        Row(right,5,"柜台维护",Coins(CounterFee));
        Row(right,6,"店铺公告",Coins(NoticeFeesDue));
        GUI.Label(new Rect(right+25,365,w-50,76),"按当前驻军、工具、柜台、公告和已完成的访客交易估算。已付费用不再扣除，后续交易和违约金未计入。",partySkin.hint);
        Row(right,10,gold>=expected?"预计结余":"预计缺口",Coins(Math.Abs(gold-expected)),true);
        GUI.EndGroup();
    }
}
