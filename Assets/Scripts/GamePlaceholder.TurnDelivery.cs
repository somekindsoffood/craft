using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    // 仅用于旧版已经进入交付阶段的存档，避免加载后直接扣款。
    private bool CanSupplyAtHandoff(Fealty.Contract contract,ShortContract job) =>
        pendingPactDay>0 && fealty.Lord?.ActiveCity==true &&
        (job!=null ? job.Deadline : contract.deadline)<=pendingPactDay;

    private void DrawPactHandoff()
    {
        PartySkin.Fill(new Rect(0,0,GameUi.Width,GameUi.Height),new Color32(22,34,35,255));
        var panel=new Rect((GameUi.Width-1020)*.5f,(GameUi.Height-690)*.5f,1020,690);
        partySkin.Panel(panel);
        GUI.BeginGroup(panel);
        GUI.Label(new Rect(26,16,600,40),$"第 {pendingPactDay} 回合末   ·   契约交付",partySkin.heading);
        GUI.Label(new Rect(26,60,620,28),"旧存档本回合生产已结束。可交付基地材料及未锁定的完好自制装备。",partySkin.body);
        if (PactButton(new Rect(674,47,42,38),"−",supplyCap>EquipmentQuality.Damaged)) supplyCap--;
        GUI.Label(new Rect(720,47,220,38),"品质上限 · "+EquipmentQualityRules.Label(supplyCap),partySkin.strong);
        if (PactButton(new Rect(946,47,42,38),"+",supplyCap<EquipmentQuality.Holy)) supplyCap++;
        var longTerms=fealty.Contracts.Where(c=>c.deadline<=pendingPactDay).ToList();
        var shortTerms=fealty.temporary.active.Where(c=>c.Deadline<=pendingPactDay).ToList();
        int rows=longTerms.Sum(c=>c.orders.Count)+shortTerms.Sum(c=>c.kind==ShortKind.Levy?2:c.delivery.orders.Count);
        float height=48*(longTerms.Count+shortTerms.Count)+58*rows;
        pactDeliveryScroll=GUI.BeginScrollView(new Rect(24,106,972,456),pactDeliveryScroll,new Rect(0,0,948,height));
        float y=0;
        void Line(Fealty.Contract contract,ShortContract job)
        {
            string title=job==null?contract.Title:job.Title+"契约";
            int done=job?.Done??contract.Delivered, target=job?.Goal??contract.Target;
            partySkin.Banner(new Rect(0,y,944,40));
            GUI.Label(new Rect(16,y,900,40),$"{title}    ·    {done}/{target}    ·    "+
                (done==target?"已达标":job!=null && job.delivery.orders.Count==0 && job.kind!=ShortKind.Levy?
                    "本期目标未完成":"可继续交付"),partySkin.bright);
            y+=48;
            bool levy=job?.kind==ShortKind.Levy;
            for (int i=0;i<(levy?2:contract.orders.Count);i++)
            {
                var part=levy?null:contract.orders[i];
                var id=levy?job.materials[i]:part.recipe;
                DrawResource(new Rect(10,y+3,46,46),id);
                string label=levy?ItemRegistry.Find(id).displayName+" · 普通及以上":
                    $"{part.Definition.rank}阶 {(part.exact?part.Definition.displayName:part.Definition.category)} · {EquipmentQualityRules.Label(part.minimum)}及以上";
                int total=levy?50:part.required;
                int sent=levy?job.submitted[i]:part.delivered;
                int stock=levy?inventory.GetItems().Where(e=>e.item?.definitionId==id && e.item.quality>=ItemQuality.Normal)
                    .Sum(e=>e.quantity):SupplyCount(part,supplyCap);
                if(sent+stock>=total) RequirementCheck(new Rect(10,y+3,46,46));
                int n=Mathf.Min(total-sent,stock);
                GUI.Label(new Rect(66,y,530,52),label,partySkin.strong);
                GUI.Label(new Rect(604,y,138,52),$"{sent} / {total}",partySkin.body);
                if (PactButton(new Rect(755,y+5,181,40),sent==total?"已交齐":n==0?"无可交付":"交付 ×"+n,n>0))
                {
                    if (levy) SubmitLevy(null,job,i);
                    else SupplyLord(null,part,supplyCap);
                }
                y+=58;
            }
        }
        foreach(var c in longTerms) Line(c,null);
        foreach(var job in shortTerms) Line(job.delivery,job);
        GUI.EndScrollView();
        int fine=longTerms.Sum(c=>c.Penalty)+shortTerms.Where(c=>!c.Completed).Sum(c=>((c.Collected+c.Income)*3+1)/2);
        GUI.Label(new Rect(26,580,700,36),$"预计扣除 {fine:N0} 贡献点    ·    本次确认后无法补交",partySkin.section);
        GUI.Label(new Rect(26,626,684,32),ledger.aid.Exists(a=>a.order.Left(Today)==0)?"先结算本回合到期的协作，达标后免除对应违约扣款。":"确认后结算本期收入、维护及违约费用，进入新的一天。",partySkin.body);
        if (PactButton(new Rect(728,595,258,58),fine>0?"确认结算并扣款":"确认结算",!confirmSettlement))
            confirmSettlement=true;
        GUI.EndGroup();
    }
}
