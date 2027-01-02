using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private Visitor visitorDelivery;

    private void OpenVisitDelivery(Visitor v)
    {
        visitorDelivery=v;
        deliveryBag=inventory;
        deliveryBag.OpenAtFirstPage(InventoryCategory.All);
        deliveryItems.Clear();
        deliveryError=null;
    }

    // 手选时允许玩家明确交出高品质或带额外加工的物品，上锁、损坏和不符合要求的物品仍不可选。
    private VisitorLine VisitLineFor(Visitor order,InventoryItem item) =>
        order.lines.Find(line=>line.Left>0 && LessonItemAllowed(order,item) && line.Matches(item,EquipmentQuality.Holy,true));

    private int VisitStillNeeded(Visitor order,InventoryItem item)
    {
        var line=VisitLineFor(order,item);
        if(line==null) return 0;
        int left=line.Left;
        foreach(var pair in deliveryItems)
            if(line.Matches(pair.Key,EquipmentQuality.Holy,true)) left-=pair.Value;
        return left;
    }

    private void DrawVisitDeliveryPicker(Rect screen,Visitor v)
    {
        var guest=selectedRequest;
        var unit=guest?.deal?.units.Find(u=>u.order==v);
        if (!blacksmithInterfaceOpen || deliveryBag!=inventory || guest==null ||
            (unit!=null ? !Present(guest,unit) : guest!=v || !visitors.Waiting(v) && !visitors.accepted.Contains(v)))
        {
            CloseDelivery();
            return;
        }
        var panel=partySkin.Page(screen,PartySkin.Scene.Inventory,"物品","访客交付");
        partySkin.Panel(panel);
        var body=panel;
        body.yMax-=96;
        if(inventory.Draw(body,partySkin,pickItem:PickDeliveryItem,eligible:DeliveryCandidate))
        {
            CloseDelivery();
            return;
        }
        var batch=PreviewVisit(v,EquipmentQuality.Holy,true,deliveryItems);
        int count=SelectedAmount();
        bool partial=unit!=null?unit.Active && !unit.done:visitors.accepted.Contains(v);
        bool ready=count>0 && (batch.Ready || partial) && batch.picks.Sum(p=>p.count)==count;
        float left=panel.x+22,top=panel.yMax-87;
        VisitProgress(new Rect(left,top,panel.width-242,30),v,batch);
        var info=new Rect(left,top+35,panel.width-242,32);
        if(deliveryError!=null) GUI.Label(info,deliveryError,partySkin.hint);
        else if(batch.Ready)
        {
            if(unit!=null) batch.quote=UnitQuote(guest,unit,Earnable(unit,batch));
            DrawPlotMark(new Rect(left,info.y,34,34),PlotMark.Coins);
            GUI.Label(new Rect(left+39,info.y,190,32),$"× {batch.quote:N0}",partySkin.heading);
            if(unit!=null) GUI.Label(new Rect(left+216,info.y,690,32),DemandSummary(unit,batch),partySkin.body);
            else if(v.hero!=null) GUI.Label(new Rect(left+216,info.y,430,32),"交齐后可选择是否招募，均付全款",partySkin.body);
        }
        else GUI.Label(info,partial ? "本次所选将暂存给访客，放弃或逾期后退还。" :
            "请选齐所需物品。接单后可分批交付。",partySkin.hint);
        var confirm=new Rect(panel.xMax-201,panel.yMax-68,178,44);
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && ready;
        bool miss=unit!=null && guest.hero!=null && !unit.done && batch.Ready &&
            Earnable(unit,batch).Count()<unit.extras.Count(x=>x.kind!=ExtraKind.追加);
        bool deliver=partySkin.Button(confirm,miss?"放弃招募并交付":$"确认交付 {count} 件",true);
        GUI.enabled=enabled;
        if(deliver)
        {
            var message=unit==null?DeliverVisit(v,EquipmentQuality.Holy,true,selected:deliveryItems):
                SubmitUnit(guest,unit,EquipmentQuality.Holy,true,deliveryItems);
            CloseDelivery();
            if(unit?.closed==true) demandPopup=false;
            VisitFeedback(message);
            return;
        }
        inventory.DrawTooltipOverlay();
    }
}
