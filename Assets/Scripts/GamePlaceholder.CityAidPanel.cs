using System;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private void PickAid(DistrictOrder o,AidKind kind)
    {
        aidChoice=new CityAid{order=o,kind=kind,defense=Incoming(o)};
        aidScroll=Vector2.zero;
        activeBuildingIndex=BattlePage;
    }
    private void AidMenu(Rect r,DistrictOrder order)
    {
        var aid=ledger.aid.Find(a=>a.order==order);
        if(aid!=null)
        {
            GUI.Label(new Rect(r.x,r.y,r.width-93,r.height),"已确认 · "+AidName(aid.kind),partySkin.strong);
            if(partySkin.Button(new Rect(r.xMax-89,r.y,89,r.height),"撤回")) ReturnAid(aid);
            return;
        }
        var first=Incoming(order)?AidKind.Defend:AidKind.Attack;
        if(partySkin.Button(new Rect(r.x,r.y,r.width*.5f-4,r.height),order.goal.Combat?AidName(first):"参与占领",true))
            PickAid(order,first);
        if(partySkin.Button(new Rect(r.center.x+4,r.y,r.width*.5f-4,r.height),"支援 / 资助"))
            PickAid(order,AidKind.Funds);
    }

    private void DrawAidPage(Rect r)
    {
        var a=aidChoice;
        var o=a.order;
        if(!AidAvailable(o)) {aidChoice=null;return;}
        var e=o.goal;
        float x=r.x+26,y=r.y+75,w=r.width-52;
        var attacker=FactionRegistry.Find(o.lord);
        string title=a.defense?attacker.displayName+"来袭   ·   防守"+e.targetCity.name:e.name;
        GUI.Label(new Rect(x,y,w-190,36),title+"    /    "+(a.defense?"敌军":"友军")+$"战力 {o.Power:N0}",partySkin.heading);
        if(partySkin.Button(new Rect(x+w-156,y,156,36),"返回城市事件")) {aidChoice=null;return;}
        y+=55;
        var kinds=new[]{a.defense?AidKind.Defend:AidKind.Attack,AidKind.Hero,AidKind.Arms,AidKind.Funds};
        float unit=w/4;
        for(int i=0;i<4;i++)
        {
            var k=kinds[i];
            if(partySkin.Button(new Rect(x+unit*i,y,unit-6,43),!e.Combat && i==0?"参与占领":AidName(k),k==a.kind))
            { PickAid(o,k);return; }
        }
        y+=61;
        float left=w*.54f;
        var items=inventory.GetItems().Where(it=>AidWeapon(it,o)).OrderBy(it=>it.equipment.SalePrice).ToList();
        var troops=playerTeams.Base.Units.Members.Where(u=>ReadyUnit(u) && !AssignedUnit(u)).ToList();
        var heroes=playerTeams.Base.Characters.Members.Where(h=>h.CanFight && !AssignedHero(h)).ToList();
        bool send=a.kind is AidKind.Attack or AidKind.Defend;
        int total=send?troops.Count:a.kind==AidKind.Hero?heroes.Count:a.kind==AidKind.Arms?items.Count:1;
        float height=r.yMax-y-33;
        partySkin.Panel(new Rect(x,y,left,height));
        aidScroll=GUI.BeginScrollView(new Rect(x+12,y+12,left-24,height-24),aidScroll,
            new Rect(0,0,left-45,Mathf.Max(total*70,100)));
        if(total==0) GUI.Label(new Rect(10,10,left-70,80),a.kind==AidKind.Arms?"基地仓库没有符合条件的装备。":"没有可派出的驻军成员。",partySkin.body);
        for(int i=0;i<total;i++)
        {
            var row=new Rect(0,i*70,left-45,65);
            var u=send?troops[i]:null;
            var h=a.kind==AidKind.Hero?heroes[i]:null;
            var it=a.kind==AidKind.Arms?items[i]:null;
            var eq=it?.equipment;
            bool selected=send?a.soldiers==u:h!=null?a.hero==h:it==null || it==a.equipment;
            if(partySkin.Button(row,"",selected))
            {
                a.soldiers=u; a.hero=h; a.equipment=it; a.price=eq?.SalePrice??0;
            }
            var ico=new Rect(6,row.y+2,60,60);
            if(eq!=null) inventory.DrawEquipmentSlot(partySkin,ico,eq,RequestEquipmentIcon(eq));
            else if(h!=null || u!=null) GUI.DrawTexture(ico,h!=null?HeroPortrait(h):GetUnitPortrait(u),ScaleMode.ScaleToFit);
            string label=send?$"{u.displayName} ×{u.formationCount}     战力 {u.EstimateFormationPower(u.formationCount):N0}":
                h!=null?$"{h.displayName}   {h.profession}   战力 {h.CombatPower:N0}":
                eq!=null?$"{eq.rank} 阶 {eq.displayName}    {eq.QualityLabel}":$"拨付军费   {AidCost(o)} 金币    /    持有 {gold:N0}";
            GUI.Label(new Rect(72,row.y,row.width-80,64),label,selected?partySkin.onJade:partySkin.center);
        }
        GUI.EndScrollView();
        x+=left+25; w-=left+25;
        string cost=a.kind switch {
            AidKind.Arms=>$"交付 1 件 ≥{Math.Max(1,e.rank-1)} 阶完好装备。排除锁定、任务及镶嵌或装饰装备。",
            AidKind.Funds=>$"消耗 {AidCost(o)} 金币。",
            _=>"消耗 1 军事点。派出成员锁定至行动结束，战斗会产生伤亡及装备损耗。"
        };
        string effect=!e.Combat?"占领成功时城市开采进度额外提高 25%。":
            a.kind==AidKind.Funds?"本场友方攻击与双防提高 8%。":
            a.kind==AidKind.Arms?"本场友方攻击与双防提高 15%。":"与驻军共同作战，胜利可推进相关战斗委托。";
        GUI.Label(new Rect(x,y+4,w,32),"协作条件",partySkin.heading);
        GUI.Label(new Rect(x,y+47,w,104),cost+"\n"+effect,partySkin.body);
        GUI.Label(new Rect(x,y+163,w,32),"行动奖励",partySkin.heading);
        var reward=a.kind==AidKind.Arms && a.equipment==null?"所选装备售价":AidGold(a)>0?AidGold(a)+" 金币":"";
        GUI.Label(new Rect(x,y+202,w,102),$"成功    声望 +{AidFame(a.kind)}   {reward}"+
            (OwnLord(playerTeams.BaseCity)?$"   贡献点 +{10*AidFame(a.kind)}":"")+
            (a.kind==AidKind.Hero && e.Combat?"\n参战英雄获得本场经验池的 50%。":"")+
            "\n失利    声望 +1，已投入的物资不退回。",partySkin.body);
        bool can=CanSend(a);
        string reason=send || a.kind==AidKind.Hero ?
            districtEvents.military<1?"军事点不足":a.hero==null && a.soldiers==null?"选择成员":"驻军战斗或英雄名额已满":
            a.kind==AidKind.Funds?"金币不足":"选择军备";
        if(PactButton(new Rect(x,r.yMax-92,w,52),can?$"确认协作 · 第 {Math.Max(Today,o.executeDay)} 回合末执行":reason,can) && can) PledgeAid(a);
    }
}
