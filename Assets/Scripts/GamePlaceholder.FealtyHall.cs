using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private int lordPage, charterPage, loanFilter, benefitPage;
    private bool confirmOath;
    private string oathMessage;
    private Vector2 loanScroll;
    private PlayerTeam loanRecipient;
    private EquipmentQuality supplyCap = EquipmentQuality.Fine;
    private static readonly string[] hallPages = { "领主委托", "效忠势力", "交付军需", "租借编队", "领取补给", "临时契约" };
    private static readonly string[] loanViews = { "城市驻军", "野战队", "已租借" };
    private GUIStyle pactText;
    private bool PactButton(Rect r,string text,bool enabled,bool primary=true)
    {
        bool prev = GUI.enabled;
        GUI.enabled = prev && enabled;
        bool pressed = partySkin.Button(r,text,primary);
        GUI.enabled = prev;
        return pressed;
    }

    private bool DrawFealtyHall(Rect area)
    {
        var city = cityInterfaceLocation;
        var lord = LocationFaction(city);
        if (lord==null) return false;
        for (int i=0;i<hallPages.Length;i++)
        {
            Rect tab = new(area.x+174+i*154,area.y+8,146,36);
            var caption=i==4 && fealty.career.benefits.Count>0 ? $"领取补给 ({fealty.career.benefits.Count})" : hallPages[i];
            if (!partySkin.Button(tab,caption,lordPage==i)) continue;
            lordPage=i;
            confirmShort=null;
            confirmOath=false;
            charterPage=lordPage==2 ? fealty.Contracts.OrderBy(c=>c.deadline).FirstOrDefault()?.tier ?? 0 : fealty.Tier;
            benefitPage=0;
            oathMessage=null;
            loanScroll=Vector2.zero;
        }
        if (lordPage==0) return false;
        pactText ??= PartySkin.Label(16,PartySkin.Ink,false,false,true);
        GUI.BeginGroup(area);
        float w=area.width, h=area.height;
        bool member = fealty.realm!=null;
        bool own = OwnLord(city);
        var patron = fealty.Lord;
        var band = new Rect(18,66,w-36,64);
        partySkin.Banner(band);
        DrawFactionBanner(new Rect(38,74,34,48),patron ?? lord);
        GUI.Label(new Rect(84,71,w-110,28),
            member ? $"效忠 {patron.displayName}  ·  长期 {fealty.Contracts.Count} 份 · 临时 {fealty.temporary.active.Count}/{ShortLimit}    ·    {patron.StandingText}    ·    {DiplomaticStatus(patron)}" :
            $"尚未效忠    ·    本城领主  {lord.displayName}    ·    {lord.StandingText}",partySkin.subtitle);
        GUI.Label(new Rect(84,99,w-110,25),member ?
            $"贡献点  {fealty.Credit:N0}     每日 +{fealty.DailyTotal}    租兵维护 −{fealty.Maintenance} / 日     已租 {fealty.loans.Count} 队    "+
                string.Join("    ",fealty.Contracts.Select(c=>$"{c.Title.Substring(0,2)} {c.Delivered}/{c.Target}")) :
            "仅能向基地所在城市的领主宣誓。同一时间只能效忠一个势力。",partySkin.subtitle);
        Rect body = new(18,144,w-36,h-210);
        GUI.BeginGroup(body);
        if (lordPage==1) DrawCharters(city,lord,body.width,body.height);
        else if (!own)
        {
            GUI.Label(new Rect(0,58,body.width,42),member ? "请到效忠势力的城市办理军需和租借。" : "请先在基地领主大厅签署基础契约。",partySkin.strong);
            if (partySkin.Button(new Rect(body.width/2-100,119,200,42),"查看效忠契约",true)) lordPage=1;
        }
        else if (lordPage==2) DrawSupplyOrders(city,body.width,body.height);
        else if (lordPage==3) DrawArmyLoans(city,body.width,body.height);
        else if(lordPage==4) DrawBenefits(city,body.width,body.height);
        else DrawShortBoard(city,body.width,body.height);
        GUI.EndGroup();
        GUI.Label(new Rect(24,h-57,w-48,52),oathMessage ?? fealty.statement ?? "",pactText);
        GUI.EndGroup();
        return true;
    }

    private void DrawCharters(WorldLocation city,Faction lord,float w,float h)
    {
        float sidebar = 292;
        var patron = fealty.Lord;
        bool member = patron!=null;
        for(int i=0;i<4;i++)
        {
            Rect row = new(0,i*86,sidebar,78);
            bool selected=charterPage==i;
            if (partySkin.Button(row,"",selected))
            {
                charterPage=i;
                confirmOath=false;
                oathMessage=null;
            }
            GUI.Label(new Rect(0,row.y+10,sidebar,28),Fealty.Titles[i],selected?partySkin.onJade:partySkin.strong);
            var current=fealty.Find(i);
            string state=current!=null ? $"第 {current.deadline+1} 天结算 · {(current.stopAfterPeriod?"到期结束":"履行中")}" :
                i==3 ? "尊敬 · 预留" : Fealty.Ranks[i];
            GUI.Label(new Rect(0,row.y+41,sidebar,24),state,selected?partySkin.bright:partySkin.caption);
        }
        Rect page = new(sidebar+16,0,w-sidebar-16,h);
        partySkin.Panel(page,true);
        GUI.BeginGroup(page);
        float width=page.width-48;
        GUI.Label(new Rect(24,14,width,32),Fealty.Titles[charterPage],partySkin.heading);
        if (charterPage==1 || charterPage==2)
        {
            DrawExtraContract(city,width,h);
            GUI.EndGroup();
            return;
        }
        if (charterPage>2)
        {
            GUI.Label(new Rect(24,65,width,50),$"声望要求   {Fealty.Ranks[charterPage]}。本契约暂未开放签署。",pactText);
            GUI.EndGroup();
            return;
        }
        int initial = fealty.signed.Contains(lord.id) ? 0 : Fealty.InitialInfluence;
        GUI.Label(new Rect(24,53,width,56),member ?
            "已加入该势力，共享宣战与停战关系。军需和租借可在所属势力的领主大厅办理。" :
            $"宣誓获得 {Fealty.JoinReputation} 声望。加入后不得攻击己方，将继承该势力的战争与停战关系。",pactText);
        GUI.Label(new Rect(24,97,width,24),"义务  ·  每十天交付两类军需",partySkin.section);
        GUI.Label(new Rect(24,126,width,68),
            "从本族一阶军备中抽两类，各 30 件，须亲手制造。可分批交付，交齐获 20 声望。到期按实交数量和品质为本势力部队配装，按缺额比例扣除最多 5 天的贡献点收入。",pactText);
        GUI.Label(new Rect(24,196,width,24),DistrictMode ? "权利  ·  租借城市驻军  ·  本势力交易区材料九折" : "权利  ·  租借驻军和野战队兵牌  ·  本势力交易区材料九折",partySkin.section);
        string grant = member ? $"当前贡献点 {fealty.Credit:N0}" : initial==0 ? "曾在此势力领过初始额度，重新宣誓不再发放" : $"初始贡献点 {initial:N0}";
        GUI.Label(new Rect(24,225,width,90),
            $"{grant}，每日 +{Fealty.DailyIncome}，可累积。借出扣实际战力，归还不退款。每日维护消耗租借贡献点的 1/{Fealty.RentDivisor}，伤员仍计费，阵亡按比例减费。贡献点为负会收到警告，降至 −50 归还全部租兵，降至 −100 强制解约并扣 150 声望。",pactText);
        GUI.Label(new Rect(24,h-98,width,30),member ?
            $"解除全部契约将损失 {Fealty.LeaveReputation} 声望，保留本势力贡献点和欠款，清空交付进度和待领补给，并归还全部租兵。" :
            AtLord(city) ? "签约即开始首个十天周期。初始贡献点每势力仅发一次。解约时损失 150 声望，保留本势力贡献点和欠款。" : "请在基地城市的领主大厅宣誓。",partySkin.body);
        if (confirmOath)
        {
            if (partySkin.Button(new Rect(24,h-60,204,42),member?"确认解约":"确认签约",true))
            {
                if (member) { EndOath(true); oathMessage="已解除效忠。"; }
                else if (SwearOath(city)) { lordPage=2; oathMessage="已签约。可在租借编队页选择部队。"; }
                else oathMessage="暂时无法签约，请确认已抵达基地并结束有关战斗。";
                confirmOath=false;
            }
            if (partySkin.Button(new Rect(240,h-60,120,42),"取消")) confirmOath=false;
        }
        else if (PactButton(new Rect(24,h-60,216,42),member?"解除全部契约":"签署基础契约",
            member ? OwnLord(city)||city==playerTeams.BaseCity : AtLord(city)&&fealty.loans.Count==0))
            confirmOath=true;
        GUI.EndGroup();
    }

    private void DrawExtraContract(WorldLocation city,float width,float h)
    {
        int next=charterPage;
        bool border=next==1;
        var contract=fealty.Find(next);
        string requirements=border ? "友善 50 · 完整履行基础契约 1 期 · 学会二阶装备图纸" :
            "信赖 200 · 完整履行边防契约 3 期 · 工坊能制造三、四阶装备";
        GUI.Label(new Rect(24,54,width,36),requirements,pactText);
        GUI.Label(new Rect(24,96,width,26),$"每十天交付自制装备  ·  交齐声望 +{Fealty.StandingGain[next]}",partySkin.section);
        GUI.Label(new Rect(24,128,width,58),border ?
            "一阶 1 类 ×30，二阶 2 类各 15 件，全部至少合格。共 60 件。" :
            "二阶 1 类 ×20、三阶 2 类各 12 件，至少合格。另交四阶 1 类 ×6，至少优质。共 50 件。",pactText);
        int grant=fealty.Bonus(next);
        GUI.Label(new Rect(24,188,width,28),$"每日贡献点 +{Fealty.Income[next]}  ·  "+(grant>0 ? $"首次签署 +{grant:N0}" : "已领签约奖励"),partySkin.section);
        GUI.Label(new Rect(24,223,width,104),
            $"独立结算，收入相加，优惠取最优。本势力材料{Fealty.Discounts[next]}。"+ (DistrictMode ? "" : $"远程采购冷却 {5-next} 天。")+
            (border ? "达成八成军需可领取边防补给，基础材料、加工材料、二阶小宝箱三选一。" :
            "训练场每日兵源 +25%。达成八成军需可从军械库抽出的三份补给中任选一份，含材料、装备、宝箱或升星卷轴。")+
            "按缺额比例扣最多 5 天的贡献点。",pactText);
        if (contract!=null)
        {
            GUI.Label(new Rect(24,h-102,width,40),
                $"已交 {contract.Delivered}/{contract.Target}，第 {contract.deadline+1} 天单独结算。"+(contract.stopAfterPeriod?"本期结束后不续签。":"到期自动续签。"),pactText);
            if (partySkin.Button(new Rect(24,h-60,204,42),"查看本期军需",true)) lordPage=2;
            if (OwnLord(city) && partySkin.Button(new Rect(246,h-60,210,42),contract.stopAfterPeriod?"恢复续签":"本期后停止续签"))
                contract.stopAfterPeriod=!contract.stopAfterPeriod;
            return;
        }
        string reason=!OwnLord(city) ? "请在效忠势力的领主大厅签约。" : SigningRequirement(next);
        GUI.Label(new Rect(24,h-102,width,40),reason ?? "签署后立即生效，每 10 天单独结算，原有契约继续履行。",pactText);
        if (!confirmOath)
        {
            if (PactButton(new Rect(24,h-60,210,42),"签署"+Fealty.Titles[next],reason==null)) confirmOath=true;
        }
        else
        {
            if (PactButton(new Rect(24,h-60,204,42),"确认签署",reason==null))
            {
                if (SignContract(city,next))
                {
                    lordPage=2;
                    oathMessage=$"已签署{Fealty.Titles[next]}，获得 {grant} 贡献点。";
                }
                confirmOath=false;
            }
            if (partySkin.Button(new Rect(240,h-60,120,42),"取消")) confirmOath=false;
        }
    }

    private void DrawBenefits(WorldLocation city,float w,float h)
    {
        var earned=fealty.career.benefits;
        if (earned.Count==0)
        {
            GUI.Label(new Rect(12,56,w-24,72),"暂无待领补给。边防供给或常备军契约每期完成至少 80%，结算后即可在本势力任一城市三选一。",pactText);
            return;
        }
        benefitPage=Mathf.Clamp(benefitPage,0,earned.Count-1);
        if (PactButton(new Rect(w-212,0,98,38),"上一份",benefitPage>0)) benefitPage--;
        if (PactButton(new Rect(w-104,0,98,38),"下一份",benefitPage+1<earned.Count)) benefitPage++;
        var benefit=earned[benefitPage];
        GUI.Label(new Rect(10,0,w-240,38),$"第 {benefit.day+1} 天  ·  {(benefit.tier==1?"边防补给":"军械库")}   {benefitPage+1}/{earned.Count}   ·   三选一",partySkin.heading);
        float gap=14, width=(w-gap*2)/3;
        for (int i=0;i<benefit.choices.Count;i++)
        {
            var choice=benefit.choices[i];
            float x=i*(width+gap);
            partySkin.Panel(new Rect(x,54,width,h-98),true);
            GUI.Label(new Rect(x+20,68,width-40,34),choice.name,partySkin.heading);
            for (int k=0;k<choice.items.Count;k++)
            {
                var item=choice.items[k];
                float row=108+k*60;
                GuildIcon(new Rect(x+16,row,50,50),item);
                GUI.Label(new Rect(x+76,row,width-90,56),Describe(item,item.quantity),pactText);
            }
            if (partySkin.Button(new Rect(x+20,h-102,width-40,42),"领取"+choice.name,true) &&
                ClaimBenefit(city,benefit,choice))
            {
                oathMessage=$"已领取{choice.name}。";
                break;
            }
        }
        GUI.Label(new Rect(10,h-37,w-20,32),$"发至{(city==playerTeams.BaseCity?"基地仓库":"当前队伍背包")}，超出容量的物资保留待领取。解约会清空未领取的补给。",pactText);
    }

    private void DrawSupplyOrders(WorldLocation city,float w,float h)
    {
        var contract=fealty.Find(charterPage) ?? fealty.Contracts.First();
        int slot=0;
        foreach(var current in fealty.Contracts)
        {
            if (partySkin.Button(new Rect(slot++*147,0,140,38),current.Title,current==contract))
            {
                charterPage=current.tier;
                contract=current;
                oathMessage=null;
            }
        }
        GUI.Label(new Rect(452,0,w-910,38),$"第 {contract.deadline+1} 天结算 · 预计扣 {contract.Penalty} 贡献点",partySkin.strong);
        GUI.Label(new Rect(w-452,0,170,38),"交付品质上限（含）",partySkin.strong);
        if (partySkin.Button(new Rect(w-270,0,48,38),"−") && supplyCap>EquipmentQuality.Damaged) supplyCap--;
        GUI.Label(new Rect(w-220,0,158,38),EquipmentQualityRules.Label(supplyCap),partySkin.strong);
        if (partySkin.Button(new Rect(w-58,0,48,38),"+") && supplyCap<EquipmentQuality.Holy) supplyCap++;
        for (int i=0;i<contract.orders.Count;i++)
        {
            var order=contract.orders[i];
            var def=order.Definition;
            int stock=SupplyCount(order,supplyCap);
            float stride=Mathf.Min(136,(h-120)/contract.orders.Count);
            float y=50+i*stride;
            float icon=stride-26;
            partySkin.Panel(new Rect(0,y,w,stride-7),true);
            DrawResource(new Rect(12,y+9,icon,icon),def.id);
            string grade=order.minimum==EquipmentQuality.Damaged ? "品质不限" : EquipmentQualityRules.Label(order.minimum)+"及以上";
            GUI.Label(new Rect(138,y+5,w-465,28),$"{def.rank} 阶  ·  {def.category}    {grade}    已交 {order.delivered} / {order.required}",partySkin.heading);
            GUI.Label(new Rect(138,y+34,w-465,26),$"参考图纸  {def.displayName}   ·   {(inventory.Blueprints.HasBlueprint(def.id)?"已学会":"未学会")}   ·   可交 {stock} 件",pactText);
            PartySkin.Meter(new Rect(138,y+stride-23,w-482,8),order.delivered,order.required,PartySkin.Teal);
            int count=Mathf.Min(order.Left,stock);
            if (PactButton(new Rect(w-296,y+(stride-57)/2,266,50),order.Left==0?"已交齐":$"交付 {count} 件{def.category}",count>0))
            {
                int n=SupplyLord(city,order,supplyCap);
                oathMessage=$"已向 {fealty.Lord.displayName} 交付 {def.category} ×{n}。";
            }
        }
        GUI.Label(new Rect(10,h-64,w-20,64),
            $"从{(city==playerTeams.BaseCity?"基地仓库":"当前队伍背包")}交付，按品质从低到高扣除。仅限自制且完好的装备，跳过上锁物品。\n到期按实交件数和品质换发适合兵种的同阶装备。缺额比例 × 每日收入 × 5 为扣款。交付后无法取回。",pactText);
    }

    private void DrawArmyLoans(WorldLocation city,float w,float h)
    {
        if (!CanReceiveLoan(city,loanRecipient))
            loanRecipient=CanReceiveLoan(city,activeTeam) ? activeTeam : playerTeams.Teams.FirstOrDefault(t=>CanReceiveLoan(city,t));
        for(int i=0;i<loanViews.Length;i++)
            if ((!DistrictMode || i!=1) && partySkin.Button(new Rect((DistrictMode && i==2 ? 1 : i)*135,0,126,36),loanViews[i],loanFilter==i))
            { loanFilter=i; loanScroll=Vector2.zero; oathMessage=null; }
        if (loanFilter!=2)
        {
            float x=442;
            GUI.Label(new Rect(x,0,98,36),"编入",partySkin.strong);
            foreach (var team in playerTeams.Teams)
            {
                if (!CanReceiveLoan(city,team)) continue;
                x+=104;
                if (partySkin.Button(new Rect(x,0,98,36),team.Name,team==loanRecipient)) loanRecipient=team;
            }
        }
        GUI.Label(new Rect(4,44,w-8,32),loanFilter==2 ?
            "归还整张兵牌及已配发装备，保留战损，贡献点不退。交战中的部队需等战斗结束。" :
            $"按当前战力扣贡献点，每日维护为租借费用的 1/{Fealty.RentDivisor}。原队至少保留一个可战斗单位。巡逻队、英雄和有订单的编队不可租借。{(loanRecipient==null?"没有可接收的队伍。":"")}",partySkin.body);
        var rows=mapWarbands.Where(a=>loanFilter!=2 && SuppliesFrom(a) && (loanFilter==0?a.isGarrison:a.isFieldArmy))
            .SelectMany(a=>a.Members.Where(u=>CanLend(a,u)).Select(u=>(army:a,unit:u))).ToList();
        int count=loanFilter==2 ? fealty.loans.Count : rows.Count;
        if (count==0) { GUI.Label(new Rect(0,125,w,40),loanFilter==2?"当前没有租借编队":"暂无可租借编队",partySkin.strong); return; }
        float width=w-22;
        var view=new Rect(0,82,w,h-82);
        loanScroll=GUI.BeginScrollView(view,loanScroll,new Rect(0,0,width,count*78));
        for (int i=0;i<count;i++)
        {
            float y=i*78;
            if (y+78<loanScroll.y || y>loanScroll.y+view.height) continue;
            var loan=loanFilter==2?fealty.loans[i]:null;
            var army=loan==null?rows[i].army:null;
            var unit=loan?.unit??rows[i].unit;
            var holder=loan==null?null:Holder(loan);
            int power=Fealty.Power(unit);
            int price=loan?.power ?? LoanPrice(unit);
            partySkin.Tile(new Rect(0,y,width,72),false,false);
            GUI.DrawTexture(new Rect(8,y+2,68,68),GetUnitPortrait(unit),ScaleMode.ScaleToFit);
            GUI.Label(new Rect(90,y+7,358,28),$"{unit.rank} 阶   {unit.displayName}   ×{unit.formationCount}    伤 {unit.injuredCount}",partySkin.heading);
            GUI.Label(new Rect(90,y+38,358,26),army?.displayName ?? $"编入 {holder?.Name}   ·   借出消耗 {loan.power}",partySkin.body);
            GUI.Label(new Rect(458,y+9,width-680,26),$"战力  {power:N0}     武装度  {unit.TotalArmamentPercent:0}%",partySkin.section);
            GUI.Label(new Rect(458,y+39,width-680,24),$"维护  {(double)(loan?.CostBasis ?? price)/Fealty.RentDivisor:0.###} 贡献点 / 日",partySkin.body);
            var action=new Rect(width-215,y+15,200,42);
            if (loan==null)
            {
                if (PactButton(action,$"{(price<power?"七折":"")}租借  −{price:N0}",price<=fealty.Credit && loanRecipient!=null))
                {
                    oathMessage=BorrowStack(city,army,unit,loanRecipient)?$"已将 {unit.displayName} 编入{loanRecipient.Name}，消耗 {price} 贡献点。":"暂时无法租借。";
                    break;
                }
            }
            else if (PactButton(action,loan.recalled?"等待战后归还":AssignedUnit(unit)?"派遣中":"归还兵牌",holder?.encounter==null && !loan.recalled && !AssignedUnit(unit)))
            {
                loan.recalled=true;
                SettleReturns();
                oathMessage=$"已归还 {unit.displayName}。";
                break;
            }
        }
        GUI.EndScrollView();
    }
}
