using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private ShortContract shortSelection,confirmShort;
    private Vector2 shortScroll;

    private void DrawShortBoard(WorldLocation city,float w,float h)
    {
        var board=fealty.temporary;
        board.Refresh(BuildingDay,settings.seed,SupplyPriority,DistrictMode);
        var list=board.active.Concat(board.offers).ToList();
        if (!list.Contains(shortSelection)) shortSelection=list.FirstOrDefault();
        float left=340;
        GUI.Label(new Rect(6,0,left,35),$"履行中 {board.active.Count}/{ShortLimit}    ·    {Fealty.Period-BuildingDay%Fealty.Period} 天后换约",partySkin.section);
        shortScroll=GUI.BeginScrollView(new Rect(0,40,left,h-40),shortScroll,new Rect(0,0,left-22,list.Count*69));
        for(int i=0;i<list.Count;i++)
        {
            var c=list[i];
            var row=new Rect(0,69*i,left-22,62);
            bool selected=c==shortSelection;
            if(partySkin.Button(row,"",selected))
            {
                shortSelection=c;
                confirmShort=null;
                oathMessage=null;
            }
            var status=i>=board.active.Count ? $"可签署   ·   {c.Periods} 期" :
                $"{(c.Completed?"已达标":"履行中")}   ·   第 {c.Deadline+1} 天结算";
            GUI.Label(new Rect(0,row.y+4,row.width,26),$"{c.Title}     每日 +{c.Income}",selected?partySkin.onJade:partySkin.strong);
            GUI.Label(new Rect(0,row.y+32,row.width,24),status,selected?partySkin.bright:partySkin.caption);
        }
        GUI.EndScrollView();
        float width=w-left-16;
        var page=new Rect(left+16,0,width,h);
        partySkin.Panel(page,true);
        GUI.BeginGroup(page);
        if(shortSelection!=null) DrawShortTerms(city,shortSelection,width,h);
        else GUI.Label(new Rect(20,30,width-40,60),"本批契约已全部签署，请等待下次刷新。",pactText);
        GUI.EndGroup();
    }

    private void DrawShortTerms(WorldLocation city,ShortContract job,float w,float h)
    {
        bool active=fealty.temporary.active.Contains(job);
        var term=ShortContract.Terms[(int)job.kind];
        GUI.Label(new Rect(22,10,w-44,32),job.Title+"契约",partySkin.heading);
        GUI.Label(new Rect(w-390,10,370,32),active ?
            $"第 {job.period}/{job.Periods} 期    ·    本期已发 {job.Collected} 贡献点" :
            $"{job.Periods} 期 × {job.Length} 回合    ·    每日 +{job.Income} 贡献点",partySkin.strong);
        GUI.Label(new Rect(22,49,w-44,46),term.task,pactText);
        GUI.Label(new Rect(22,90,w-44,40),term.benefit,pactText);
        if(job.delivery.orders.Count>0 || job.kind==ShortKind.Levy)
        {
            bool gear=job.kind!=ShortKind.Levy;
            if(gear)
            {
                GUI.Label(new Rect(22,130,330,32),"仅限自制、完好、未上锁的装备",partySkin.body);
                if (partySkin.Button(new Rect(w-322,126,42,34),"−") && supplyCap>EquipmentQuality.Damaged) supplyCap--;
                GUI.Label(new Rect(w-274,126,204,34),"交付上限 · "+EquipmentQualityRules.Label(supplyCap),partySkin.strong);
                if (partySkin.Button(new Rect(w-64,126,42,34),"+") && supplyCap<EquipmentQuality.Holy) supplyCap++;
            }
            for(int i=0;i<(gear?job.delivery.orders.Count:2);i++)
            {
                float y=167+65*i;
                var line=gear?job.delivery.orders[i]:null;
                var id=gear?line.recipe:job.materials[i];
                DrawResource(new Rect(22,y,54,54),id);
                int done=gear?line.delivered:job.submitted[i];
                int target=gear?line.required:50;
                string label=gear?$"{line.Definition.rank}阶 {line.Definition.category}"+
                    (line.exact?" · "+line.Definition.displayName+(inventory.Blueprints.HasBlueprint(id)?"":"（未学会）"):" · 任意款式")
                    :ItemRegistry.Find(id).displayName;
                GUI.Label(new Rect(88,y,w-338,31),$"{label}     {done}/{target}",partySkin.strong);
                PartySkin.Meter(new Rect(88,y+39,w-346,8),done,target,PartySkin.Teal);
                if(!active)continue;
                int stock=gear?SupplyCount(line,supplyCap):SupplyBag.GetItems().Where(x=>x.item?.definitionId==id &&
                    x.item.quality>=ItemQuality.Normal).Sum(x=>x.quantity);
                int n=Mathf.Min(target-done,stock);
                if(PactButton(new Rect(w-220,y+5,196,42),done==target?"已交齐":$"交付 {n} 件",n>0))
                {
                    int sent=gear?SupplyLord(city,line,supplyCap):SubmitLevy(city,job,i);
                    oathMessage=$"已交付 {sent} 件。"+(job.Completed?"本期已完成。":"");
                }
            }
        }
        else if(active)
        {
            GUI.Label(new Rect(22,143,w-44,36),job.kind==ShortKind.Hunt?
                $"击败野兽 {job.victories}/2    ·    采集 {job.harvested}/30":$"本期进度   {job.Done}/{job.Goal}",partySkin.section);
            PartySkin.Meter(new Rect(22,190,w-44,12),job.Done,job.Goal,PartySkin.Teal);
            if(job.camp!=null && !job.Completed)
            {
                var tile=job.camp.warband.tile;
                GUI.Label(new Rect(22,220,w-260,36),$"{job.camp.warband.displayName}    ({tile.x}, {tile.y})",partySkin.strong);
                if(partySkin.Button(new Rect(w-216,216,194,42),"定位营地",true))
                {
                    if (DistrictMode)
                    {
                        ClearResponseSelection(districtEvents.At(cityInterfaceLocation)?.entries.Find(e=>e.guards?.camp==job.camp));
                        activeBuildingIndex=AdventurePage;
                        return;
                    }
                    CloseCityInterface();
                    var view=GetMapViewport();
                    pan=Vector2.zero;
                    pan=ClampPan(view.size*.5f-MapPointToScreen(TileCenter(tile),GetMapRect(view)),view);
                    ApplySelection(new SelectionOption {type=SelectionTargetType.Warband,warband=job.camp.warband});
                }
            }
        }
        string prize=job.Completed?"已获得  "+job.receipt : $"每期奖励  声望 +{term.standing}"+
            (job.kind==ShortKind.Muster?"":"，"+term.prize);
        GUI.Label(new Rect(22,h-166,w-44,52),prize,pactText);
        GUI.Label(new Rect(22,h-110,w-44,46),job.Completed?"本期已达标，剩余天数继续发放贡献点。":
            $"提前完成仍按日发放。到期未完成扣当期已发的 150%（整期 {(job.Income*job.Length*3+1)/2} 点），另扣 0–15 声望。",pactText);
        if(active)
            GUI.Label(new Rect(22,h-58,w-44,36),$"第 {job.Deadline+1} 天结算   ·   每日 +{job.Income}   ·   "+
                (job.period==job.Periods?"结算后自动结束":"结算后开始下一期"),partySkin.section);
        else if(confirmShort==job)
        {
            if(partySkin.Button(new Rect(22,h-59,210,40),"确认签约",true))
            {
                SignShort(city,job);
                confirmShort=null;
            }
            if(partySkin.Button(new Rect(248,h-59,138,40),"取消"))confirmShort=null;
        }
        else
        {
            bool available=fealty.temporary.active.Count<ShortLimit;
            if(PactButton(new Rect(22,h-59,244,40),available?"签署临时契约":"临时契约名额已满",available))confirmShort=job;
        }
    }
}
