using System;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private void PickAid(DistrictOrder o,AidKind kind)
    {
        aidChoice=new CityAid{order=o,kind=kind,defense=Incoming(o)};
        aidScroll=Vector2.zero;
        activeBuildingIndex=AdventurePage;
    }
    private static Seal AidSign(AidKind kind) => kind switch
    {
        AidKind.Defend=>Seal.Defend, AidKind.Attack=>Seal.Attack,
        AidKind.Hero=>Seal.Requisition, AidKind.Arms=>Seal.Equipment, _=>Seal.Gold
    };

    private void AidMenu(Rect r,DistrictOrder order)
    {
        if(LordSupport(order) is MissionInstance campaign)
        {
            if(partySkin.Button(r,campaign.IsSummons?"战役支援【强制】":"战役支援 · 查看委托"))
            {
                VisitTownBuilding(2);
                ResetHallPage(2);
                selectedMission=campaign;
            }
            return;
        }
        var aid=ledger.aid.Find(a=>a.order==order);
        if(aid!=null)
        {
            CityStat(new Rect(r.x,r.y,r.width-93,r.height),AidSign(aid.kind),AidName(aid.kind),"已确认协作");
            if(partySkin.Button(new Rect(r.xMax-89,r.y,89,r.height),"撤回")) ReturnAid(aid);
            return;
        }
        var first=Incoming(order)?AidKind.Defend:AidKind.Attack;
        if(CityIconButton(new Rect(r.x,r.y,r.width*.5f-4,r.height),order.goal.Combat?AidSign(first):Seal.Alliance,order.goal.Combat?AidName(first):"参与占领",true))
            PickAid(order,first);
        if(CityIconButton(new Rect(r.center.x+4,r.y,r.width*.5f-4,r.height),Seal.Assist,"支援资助"))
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
        CityStat(new Rect(x,y,w-468,38),IncidentSign(e),title,"行动目标");
        CityStat(new Rect(x+w-451,y,274,38),Seal.Power,(a.defense?"敌军  ":"友军  ")+o.Power.ToString("N0"),"战力");
        if(partySkin.Button(new Rect(x+w-156,y,156,36),"返回领地事件")) {aidChoice=null;return;}
        y+=55;
        var kinds=new[]{a.defense?AidKind.Defend:AidKind.Attack,AidKind.Hero,AidKind.Arms,AidKind.Funds};
        float unit=w/4;
        for(int i=0;i<4;i++)
        {
            var k=kinds[i];
            if(CityIconButton(new Rect(x+unit*i,y,unit-6,43),!e.Combat && i==0?Seal.Harvest:AidSign(k),!e.Combat && i==0?"参与占领":AidName(k),k==a.kind))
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
            partySkin.Tile(row,selected,row.Contains(Event.current.mousePosition));
            if(GUI.Button(row,GUIContent.none,GUIStyle.none))
            {
                a.soldiers=u; a.hero=h; a.equipment=it; a.price=eq?.SalePrice??0;
            }
            var ico=new Rect(6,row.y+2,60,60);
            if(eq!=null) inventory.DrawEquipmentSlot(partySkin,ico,eq,RequestEquipmentIcon(eq));
            else if(h!=null || u!=null) GUI.DrawTexture(ico,h!=null?HeroPortrait(h):GetUnitPortrait(u),ScaleMode.ScaleToFit);
            else HallGlyph(ico,Seal.Gold);
            string label=send?$"{u.displayName} ×{u.formationCount}":h!=null?$"{h.displayName}   {h.profession}":
                eq!=null?$"{eq.rank} 阶 {eq.displayName}    {eq.QualityLabel}":$"拨付军费   {AidCost(o):N0}";
            GUI.Label(new Rect(78,row.y,row.width-261,64),label,partySkin.strong);
            string value=send?$"{u.EstimateFormationPower(u.formationCount):N0}":h!=null?$"{h.CombatPower:N0}":
                eq!=null?$"{eq.SalePrice:N0}":$"持有 {gold:N0}";
            CityStat(new Rect(row.xMax-177,row.y+14,175,37),h!=null || send?Seal.Power:Seal.Gold,value,
                h!=null || send?"战力":eq!=null?"装备售价":"可用金币");
        }
        GUI.EndScrollView();
        x+=left+25; w-=left+25;
        string cost=(e.Combat?"军事点 ×1  ·  ":"工匠点 ×1  ·  ")+(a.kind switch {
            AidKind.Arms=>$"交付 1 件 ≥{Math.Max(1,e.rank-1)} 阶完好装备。排除锁定、任务及镶嵌或装饰装备。",
            AidKind.Funds=>$"消耗 {AidCost(o)} 金币。",
            _=>"成员锁定至行动结束，战斗会产生伤亡和装备损耗。"
        });
        string effect=!e.Combat?"占领成功时城市开采进度额外提高 25%。":
            a.kind==AidKind.Funds?"本场友方攻击与双防提高 8%。":
            a.kind==AidKind.Arms?"本场友方攻击与双防提高 15%。":"与驻军共同作战，胜利可推进相关战斗委托。";
        partySkin.Panel(new Rect(x-12,y,w+12,height));
        x+=6; w-=23;
        GUI.Label(new Rect(x,y+14,w,32),"协作条件",partySkin.heading);
        IncidentNote(new Rect(x,y+50,w,60),AidSign(a.kind),cost);
        IncidentNote(new Rect(x,y+114,w,47),e.Combat?Seal.Attack:Seal.Harvest,effect);
        PartySkin.Fill(new Rect(x,y+174,w,1),PartySkin.Rule);
        GUI.Label(new Rect(x,y+186,w,32),"行动奖励",partySkin.heading);
        float rewardX=x;
        void Reward(Seal icon,string n,string caption)
        {
            HallStamp(rewardX,y+228,icon,n,caption);
            rewardX+=116;
        }
        Reward(Seal.Standing,"+"+AidFame(a.kind),"声望");
        if(a.kind==AidKind.Arms && a.equipment==null) Reward(Seal.Gold,"","所选装备售价");
        else if(AidGold(a)>0) Reward(Seal.Gold,AidGold(a).ToString("N0"),"金币");
        if(OwnLord(playerTeams.BaseCity)) Reward(Seal.Credit,"+"+10*AidFame(a.kind),"贡献点");
        if(a.kind==AidKind.Hero && e.Combat) Reward(Seal.Experience,"50%","参战经验");
        IncidentNote(new Rect(x,y+329,w,41),Seal.Penalty,"失利时获得 1 点声望，已投入的物资不退回。");
        bool can=CanSend(a);
        string reason=MissingPoint(e) ?? (send || a.kind==AidKind.Hero ?
            a.hero==null && a.soldiers==null?"选择成员":"驻军战斗或英雄名额已满":
            a.kind==AidKind.Funds?"金币不足":"选择军备");
        if(PactButton(new Rect(x,r.yMax-92,w,52),can?$"确认协作 · 第 {Math.Max(Today,o.executeDay)} 回合末执行":reason,can) && can) PledgeAid(a);
    }
}
