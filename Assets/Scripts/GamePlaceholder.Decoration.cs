using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    bool designPage, designByUses;
    int designFilter;
    Vector2 designScroll;
    DecorationDesign selectedDesign;
    EquipmentItem stylePreview;

    void DrawDesignControls(Rect area)
    {
        var shop=blacksmithWorkshop;
        var race=selectedBlacksmithDecorationRace;
        if (selectedDesign!=null && (!shop.Designs.Contains(selectedDesign) ||
            !new DecorationOdds(race, shop.Ingenuity, selectedDesign,shop.MagicFor()).applicable)) selectedDesign=null;
        int value=DecorationItemRegistry.GetDecorationValue(inventory,race);
        int cost=BlacksmithWorkshopSystem.DecorationCost(1,shop.Artisan);
        DrawResource(new Rect(area.x,area.y,32,32),$"deco_item_{(int)race}_4");
        GUI.Label(new Rect(area.x+36,area.y,178,32),$"装饰值 {value:N0}",partySkin.body);
        if (designPage)
        {
            if (partySkin.Button(new Rect(area.x+196,area.y,126,32),designByUses?"次数从多到少":"最近获得"))
                designByUses=!designByUses;
            GUI.Label(new Rect(area.x+342,area.y,264,32),shop.CanDesign ?
                $"每张 {cost} 装饰值  ·  {shop.DrawingCost:0.##} 产能" : "需要学习一阶装饰",partySkin.body);
            bool enabled=GUI.enabled;
            GUI.enabled=enabled && shop.CanDesign && value>=cost;
            if (partySkin.Button(new Rect(area.xMax-172,area.y,172,32),"绘制设计图  +1",true))
                shop.TryEnqueueDesign(inventory,race,out blacksmithNotice);
            GUI.enabled=enabled;
        }
        else
        {
            string info=selectedDesign==null ? "不使用设计图" : $"《{selectedDesign.title}》 · 剩余 {selectedDesign.uses} 次";
            GUI.Label(new Rect(area.x+194,area.y,310,32),info,partySkin.section);
            if (partySkin.Button(new Rect(area.xMax-278,area.y,168,32),"选择设计图")) designPage=true;
            if (selectedDesign!=null && partySkin.Button(new Rect(area.xMax-102,area.y,102,32),"移除")) selectedDesign=null;
        }
    }

    GUIStyle failLabel, lockedLabel, raisedLabel;

    void DrawDecorationOdds(Rect area)
    {
        var odds=new DecorationOdds(selectedBlacksmithDecorationRace,blacksmithWorkshop.Ingenuity,selectedDesign,blacksmithWorkshop.MagicFor(stylePreview));
        partySkin.Panel(area,true);
        GUI.Label(new Rect(area.x+12,area.y+5,198,26),$"独具匠心  {odds.maxRank-1}/3",partySkin.section);
        failLabel ??= new GUIStyle(partySkin.body) { normal = { textColor = new Color(.78f,.23f,.18f) } };
        lockedLabel ??= new GUIStyle(partySkin.body) { normal = { textColor = Color.gray } };
        raisedLabel ??= new GUIStyle(partySkin.body) { normal = { textColor = new Color(.08f,.51f,.27f) } };
        GUI.Label(new Rect(area.xMax-130,area.y+5,122,26),$"失败率  {odds.failure}%",odds.failure>0 ? failLabel : partySkin.body);
        float step=(area.height-68)/odds.styles.Count;
        for(int i=0;i<odds.styles.Count;i++)
        {
            var style=odds.styles[i];
            var r=new Rect(area.x+8,area.y+34+i*step,area.width-16,step-1);
            bool locked=style.rank>odds.maxRank;
            bool boosted=!locked && selectedDesign!=null && Array.IndexOf(selectedDesign.targets,style.id)>=0;
            bool chosen=designPage && designFilter==i+1;
            if (chosen || r.Contains(Event.current.mousePosition)) PartySkin.Fill(r,PartySkin.Rule,5);
            if (designPage && GUI.Button(r,GUIContent.none,GUIStyle.none))
            {
                designFilter=chosen?0:i+1;
                designScroll=Vector2.zero;
            }
            var label=locked ? lockedLabel : boosted ? raisedLabel : partySkin.body;
            partySkin.DrawSetCrest(new Rect(r.x+4,r.y+1,32,r.height-2),style);
            GUI.Label(new Rect(r.x+44,r.y,204,r.height),$"{style.rank}阶   {style.displayName}",label);
            GUI.Label(new Rect(r.xMax-98,r.y,98,r.height),locked ? "未解锁" :
                $"{odds.chance[i]:0.##}%"+(boosted?" ↑":""),label);
            if(r.Contains(Event.current.mousePosition))
            {
                var lines=new List<string>{style.displayName+" · "+style.motif};
                style.AppendBonuses(lines);
                craftTip=string.Join("\n",lines);
            }
        }
        GUI.Label(new Rect(area.x+12,area.yMax-31,area.width-24,25),designPage ?
            "点击风格筛选设计图，再次点击取消" : stylePreview==null?"悬停装备查看实际概率，悬停风格查看套装":"当前装备 · "+stylePreview.displayName,partySkin.hint);
    }

    void DrawDesignLibrary(Rect area)
    {
        var shop=blacksmithWorkshop;
        var race=selectedBlacksmithDecorationRace;
        var styles=DecorationRegistry.StylesFor(race);
        var plan=shop.MagicFor();
        var sheets=shop.Designs.FindAll(d=>d.race==race &&
            (designFilter==0 || Array.IndexOf(d.targets,styles[designFilter-1].id)>=0));
        sheets.Reverse();
        if (designByUses) sheets.Sort((a,b)=>b.uses.CompareTo(a.uses));
        partySkin.Panel(area,true);
        if (sheets.Count==0)
        {
            GUI.Label(PartySkin.Inset(area,20),designFilter==0 ?
                "暂无该种族的设计图。点击「绘制设计图」加入工艺队列。" : "暂无对应设计图，点击右侧选中的风格取消筛选。",partySkin.strong);
            return;
        }
        float width=area.width-23;
        int columns=Mathf.Max(1,(int)(width/330));
        float w=width/columns;
        const float h=202;
        designScroll=GUI.BeginScrollView(area,designScroll,new Rect(0,0,width,((sheets.Count+columns-1)/columns)*h));
        for (int i=0;i<sheets.Count;i++)
        {
            var sheet=sheets[i];
            var r=new Rect(i%columns*w+6,i/columns*h+6,w-10,h-10);
            if (r.yMax<designScroll.y || r.y>designScroll.y+area.height) continue;
            partySkin.Panel(r,sheet!=selectedDesign);
            partySkin.DrawSetCrest(new Rect(r.x+9,r.y+7,40,32),DecorationRegistry.Find(sheet.targets[0]));
            GUI.Label(new Rect(r.x+55,r.y+9,r.width-60,28),$"《{sheet.title}》  {sheet.Kind}设计图",partySkin.section);
            for (int j=0;j<sheet.targets.Length;j++)
            {
                var style=DecorationRegistry.Find(sheet.targets[j]);
                string note=style.rank>shop.Ingenuity+1 ? "  未解锁" : "";
                GUI.Label(new Rect(r.x+14,r.y+44+j*25,r.width-20,24),
                    $"{style.rank}阶  {style.displayName}   +{sheet.boosts[j]}%{note}",partySkin.body);
            }
            GUI.Label(new Rect(r.x+14,r.yMax-42,130,32),$"剩余  {sheet.uses}/{sheet.initialUses} 次",partySkin.body);
            bool enabled=GUI.enabled;
            bool valid=new DecorationOdds(race,shop.Ingenuity,sheet,plan).applicable;
            GUI.enabled=enabled && valid;
            if (partySkin.Button(new Rect(r.xMax-160,r.yMax-42,148,32),valid?"用于装饰":"暂无有效加成",true))
            {
                selectedDesign=sheet;
                designPage=false;
                blacksmithNotice=null;
            }
            GUI.enabled=enabled;
        }
        GUI.EndScrollView();
    }
}
