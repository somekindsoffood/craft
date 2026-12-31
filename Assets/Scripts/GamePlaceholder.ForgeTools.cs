using UnityEngine;

public sealed partial class GamePlaceholder
{
    private bool forgeToolsOpen;
    private int forgeSlot;
    private char forgeTab='主';
    private Vector2 forgeCatalogScroll;
    private string forgeMessage;

    private void ForgeTab(char tab)
    {
        forgeTab=tab;
        forgeCatalogScroll=Vector2.zero;
    }

    private void DrawForgeTools(Rect area,BlacksmithFunction station)
    {
        var shop=blacksmithWorkshop;
        bool magic=station==BlacksmithFunction.Enchanting, processing=station==BlacksmithFunction.Processing;
        var rack=shop.RackFor(station);
        var parts=magic?ForgePart.MagicParts:processing?ForgePart.ProcessingParts:ForgePart.All;
        bool unlocked=magic?shop.CanChangeMagic:processing?shop.CanChangeProcessing:shop.CanChangeForge;
        var tool=rack.Main;
        forgeSlot=Mathf.Clamp(forgeSlot,0,Mathf.Max(0,rack.modules.Length-1));
        float left=Mathf.Clamp(area.width*.33f,340,430);
        var current=new Rect(area.x,area.y,left,area.height);
        partySkin.Panel(current,true);
        float x=current.x+16, y=current.y+14, w=current.width-32;
        DrawBenchIcon(new Rect(x,y,48,48),station);
        GUI.Label(new Rect(x+56,y,w-56,28),tool==null ? "未装配主工具" : $"{tool.tier}阶   {tool.Name}",partySkin.heading);
        GUI.Label(new Rect(x+56,y+29,w-56,24),$"产能 {rack.Capacity:+0;-0;0} / 回合     维护 {rack.Upkeep} 金币",partySkin.strong);
        GUI.Label(new Rect(x,y+58,w,78),tool?.text??"可直接使用全部已学工艺。完成委托、探索或开启宝箱可获得工具。",partySkin.body);
        if(tool!=null && unlocked && partySkin.Button(new Rect(x+w-85,y,85,28),"卸下"))
        {
            shop.ChangeForge(ForgeId.空,-1,out forgeMessage,station);
            return;
        }
        if (rack.main==ForgeId.泰坦锻造机)
            GUI.Label(new Rect(x,y+125,w,24),$"连续生产   {EquipmentRegistry.Find(rack.lastRecipe)?.displayName ?? "未开始"}   {rack.consecutive}/5",partySkin.strong);
        GUI.Label(new Rect(x,y+154,w,26),tool==null?"装配主工具后开启模块槽":"模块槽    ·    点击选择安装位置",partySkin.section);
        float step=Mathf.Clamp((current.height-314)/5,45,65);
        bool enabled=GUI.enabled;
        for(int i=0;i<rack.modules.Length;i++)
        {
            var m=ForgePart.Get(rack.modules[i]);
            float sy=y+189+step*i;
            Rect btn=new Rect(x,sy,w-77,37);
            if(partySkin.Button(btn,$"{i+1}   {ForgePart.Kind(tool.slots[i])}   ·   {m?.Name ?? "空槽"}",i==forgeSlot))
            {
                forgeSlot=i;
                ForgeTab(tool.slots[i]=='万' ? '专' : tool.slots[i]);
                forgeMessage=null;
            }
            if(m!=null && btn.Contains(Event.current.mousePosition)) craftTip=m.Name+"\n"+m.text;
            GUI.enabled=enabled && unlocked && m!=null;
            if(partySkin.Button(new Rect(x+w-71,sy,71,37),"卸下"))
                shop.ChangeForge(ForgeId.空,i,out forgeMessage,station);
            GUI.enabled=enabled;
        }
        GUI.Label(new Rect(x,current.yMax-106,w,90),
            "模块位阶不能超过主工具，同名只装一件。万用槽接受任意类型。换主工具会卸下全部模块。"+(magic||processing?"\n":"泰坦连产计数会重置。\n")+
            (unlocked ? "当前可以更换，工具和模块永久保留。" : "暂时锁定，须本回合未使用该组产能且队列为空。"),partySkin.body);

        Rect right=new Rect(current.xMax+14,area.y,area.width-left-14,area.height);
        string tabs=magic?"主动刻符饰绘专":processing?"主动研钻晶专":"主动材精专";
        float tabWidth=(right.width-202)/tabs.Length;
        for(int i=0;i<tabs.Length;i++)
        {
            char c=tabs[i];
            if(partySkin.Button(new Rect(right.x+i*tabWidth,right.y,tabWidth-6,36),ForgePart.Kind(c),forgeTab==c))
            {
                ForgeTab(c);
                if(tool!=null && c!='主' && tool.slots[forgeSlot]!='万' && tool.slots[forgeSlot]!=c)
                {
                    int target=tool.slots.IndexOf(c);
                    if(target<0) target=tool.slots.IndexOf('万');
                    if(target>=0) forgeSlot=target;
                }
                forgeMessage=null;
            }
        }
        GoldBalance(new Rect(right.xMax-194,right.y,190,36));
        string context=forgeTab=='主' ? "选择主工具" :
            tool==null ? "需先装配主工具" : tool.slots[forgeSlot]!=forgeTab && tool.slots[forgeSlot]!='万' ? "当前主工具没有匹配槽位" : $"目标   {forgeSlot+1} 号{ForgePart.Kind(tool.slots[forgeSlot])}槽";
        GUI.Label(new Rect(right.x+6,right.y+40,right.width-12,30),
            forgeMessage ?? $"工匠 Lv.{shop.ForgeLevel}     {context}     ·     委托、战斗、宝箱或黑市解锁",partySkin.strong);

        Rect view=right;
        view.yMin+=75;
        int count=0;
        foreach(var p in parts) if(p.kind==forgeTab) count++;
        float row=magic && forgeTab=='主' ? 148 : forgeTab=='主' ? 119 : 91;
        float width=view.width-20;
        forgeCatalogScroll=GUI.BeginScrollView(view,forgeCatalogScroll,new Rect(0,0,width,count*row));
        float top=0;
        foreach(var part in parts)
        {
            if(part.kind!=forgeTab) continue;
            bool worn=part.Main ? rack.main==part.id : System.Array.IndexOf(rack.modules,part.id)>=0;
            bool owned=rack.owned.Contains(part.id);
            bool fits=part.Main || rack.Fits(part,forgeSlot);
            Rect tile=new Rect(0,top,width,row-6);
            partySkin.Tile(tile,worn,tile.Contains(Event.current.mousePosition));
            if(tile.Contains(Event.current.mousePosition)) craftTip=part.Name+"\n"+part.text+"\n来源  "+(part.Main?"工匠成长、完美谢礼、营地、地下城、宝箱":"访客与行会委托、野外战斗、宝箱");
            GUI.Label(new Rect(16,top+6,width-184,28),
                $"{part.tier}阶    {part.Name}      ·      工匠 Lv.{part.Level}",partySkin.section);
            if(part.Main)
                GUI.Label(new Rect(16,top+34,width-184,23),$"日产能 +{part.capacity}     模块槽   {string.Join(" · ",part.slots.ToCharArray())}",partySkin.strong);
            GUI.Label(new Rect(16,top+(part.Main?56:30),width-184,part.Main?row-62:52),part.text+(part.upkeep>0 && magic?$"  维护{part.upkeep}/回合":""),partySkin.body);
            float middle=tile.center.y;
            GUI.Label(new Rect(width-160,middle-32,150,24),
                owned ? (worn?"已装配":"已拥有") : "未获得",partySkin.center);
            GUI.enabled=enabled && owned && !worn && fits && unlocked && shop.ForgeLevel>=part.Level;
            string action=!owned ? "未解锁" : shop.ForgeLevel<part.Level ? "等级不足" :
                worn ? "使用中" : !fits ? tool==null?"需主工具":(part.tier>tool.tier?"主工具阶位低":"槽位不符") : !unlocked ? "已锁定" : part.Main ? "换用" : $"装入 {forgeSlot+1} 号槽";
            if(partySkin.Button(new Rect(width-152,middle-4,134,32),action,owned,!owned))
            {
                if(shop.ChangeForge(part.id,forgeSlot,out forgeMessage,station) && part.Main) forgeSlot=0;
            }
            GUI.enabled=enabled;
            top+=row;
        }
        GUI.EndScrollView();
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
