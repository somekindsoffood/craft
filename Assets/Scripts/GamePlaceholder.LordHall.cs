using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Q=EquipmentQuality;
using G=LordGoal;

public sealed partial class GamePlaceholder
{
    private Vector2 lordScroll;
    private MissionInstance lordView;
    private LordNeed[][] lordRows;
    private LordNeed lordConfirm,lordFocus;
    private bool lordProtect=true,lordAbandon;
    private Q lordCap;
    private bool lordFolded;
    private Rect lordAnchor;
    private string lordStory;
    private Vector2 lordDraftScroll;
    private DistrictOrder lordDraft;
    private GUIStyle lordLetter,lordNumber;

    private static Seal LordSeal(LordCommission j) => j.kind switch
    {
        LordKind.矿区开拓=>Seal.Mine,LordKind.肃清匪患=>Seal.Patrol,LordKind.战役支援=>Seal.Army,
        LordKind.城防换装=>Seal.Uniform,LordKind.领主珍藏=>Seal.Crown,LordKind.军需储备=>Seal.Reserve,_=>Seal.Hunt
    };

    private void DrawLordOrder(Rect view,MissionInstance m)
    {
        var j=m.commission;
        bool accepted=missionManager.IsAccepted(m), open=accepted && !m.IsComplete;
        if(lordView!=m)
        {
            lordView=m;
            lordScroll=Vector2.zero;
            lordAbandon=false;
            lordProtect=true;
            lordCap=(Q)Math.Max((int)Q.Fine,j.needs.Max(n=>(int)n.quality));
            lordFolded=false;
            lordStory=LordStories.For(j);
            lordRows=j.Staged ? j.needs.GroupBy(n=>n.goal).Select(g=>g.ToArray()).ToArray()
                : j.needs.Select(n=>new[]{n}).ToArray();
            CloseLordChoice();
        }
        if(lordFocus!=null && !j.needs.Contains(lordFocus)) CloseLordChoice();
        GUI.BeginGroup(view);
        var bounds=new Rect(Vector2.zero,view.size);
        try
        {
            if(lordDraft!=null && Event.current.type!=EventType.Repaint)
            {
                DrawLordRoster(bounds);
                return;
            }
            float w=view.width-44;
            lordLetter??=PartySkin.Label(16,PaperInk,false,false,true);
            lordNumber??=PartySkin.Label(15,PaperInk,true,true);
            HallGlyph(new Rect(14,8,40,40),LordSeal(j));
            if(j.summons) LordMandatory(new Rect(55,16,46,24));
            float titleX=j.summons?108:60;
            GUI.Label(new Rect(titleX,8,w-titleX-100,40),m.title,partySkin.heading);
            if(partySkin.Button(new Rect(w-86,11,102,34),lordFolded?"展开来信":"收起来信"))
            {
                lordFolded=!lordFolded;
                lordScroll=Vector2.zero;
                CloseLordChoice();
            }
            string due=m.IsComplete?j.failedBattle?"失利 · 贡献减半":"已完成 · 等待领奖":j.operation!=null?
                $"第 {j.operation.executeDay} 回合执行":accepted?$"第 {m.expiresDay+1} 回合截止":$"接取后 {j.Days} 回合";
            float width=partySkin.strong.CalcSize(new GUIContent(due)).x+5;
            IconText(new Rect(w-width-132,13,width+35,30),Seal.Time,due,"委托时限");

            // 来信和需求在同一个滚动区。操作气泡独占右侧，选项切换时不挤动图标或奖励。
            bool combo=j.Total>1;
            float footer=view.height-59, rewardY=footer-82, barY=rewardY-(combo?54:0);
            var port=new Rect(10,52,view.width-19,barY-82);
            const float pitch=112;
            var letter=new GUIContent(lordStory);
            lordLetter.fontSize=16;
            if(!lordFolded && lordLetter.CalcHeight(letter,w-66)+pitch+26>port.height) lordLetter.fontSize=15;
            float storyHeight=lordFolded?0:22+lordLetter.CalcHeight(letter,w-66);
            var rows=lordRows;
            float top=storyHeight>0?storyHeight+12:2;
            float content=top+rows.Length*pitch;
            bool inside=port.Contains(Event.current.mousePosition);
            lordScroll.y=Mathf.Clamp(lordScroll.y,0,Mathf.Max(0,content-port.height));
            lordScroll=GUI.BeginScrollView(port,lordScroll,new Rect(0,0,w,content));
            if(storyHeight>0)
            {
                StockLedger.Seam(20,storyHeight-3,w-40);
                GUI.Label(new Rect(35,9,w-66,storyHeight-14),letter,lordLetter);
            }
            else top+=Mathf.Max(0,(port.height-content)*.5f);
            bool visible=false;
            for(int i=0;i<rows.Length;i++)
            {
                var row=new Rect(18,top+i*pitch,w-226,pitch-8);
                if(row.yMax<lordScroll.y || row.y>lordScroll.y+port.height) continue;
                var needs=rows[i];
                bool hover=inside && row.Contains(Event.current.mousePosition) && lordDraft==null;
                bool focused=lordFocus!=null && needs.Contains(lordFocus);
                DrawChoiceBackground(row,false,hover || focused);
                if(open) PartySkin.Fill(PartySkin.Inset(row,3),new Color32(102,191,94,49),5);
                float span=(row.width-18)/needs.Length;
                for(int k=0;k<needs.Length;k++)
                {
                    var n=needs[k];
                    var hit=needs.Length==1 ? row : new Rect(row.x+9+k*span,row.y,span,row.height);
                    if(k>0) DemandDivider(row,hit.x,false,false);
                    DrawLordNeed(hit,n,needs.Length>1,hover && lordFocus==null && hit.Contains(Event.current.mousePosition));
                    if(GUI.Button(hit,GUIContent.none,GUIStyle.none))
                    {
                        bool toggle=lordFocus==n;
                        CloseLordChoice();
                        lordAbandon=false;
                        if(!toggle) lordFocus=n;
                    }
                    if(lordFocus!=n)continue;
                    visible=true;
                    lordAnchor=hit;
                    lordAnchor.position+=port.position-lordScroll;
                    lordAnchor.yMin=Mathf.Max(port.y,lordAnchor.y);
                    lordAnchor.yMax=Mathf.Min(port.yMax,lordAnchor.yMax);
                }
            }
            GUI.EndScrollView();
            if(!visible) CloseLordChoice();

            string hint=j.Staged ? $"{m.targetName}  ·  任一档即可履约，每档计 1 Combo，行动结束后领奖" :
                j.needs.Count>1 ? "每项单独记录进度，全部达成后领奖" : "点击需求查看可用操作";
            var line=new Rect(16,barY-28,w,27);
            GUI.Label(line,hint,partySkin.hint);
            if(j.Staged && line.Contains(Event.current.mousePosition))
                craftTip="军饷、装备每档提高全军攻防 2.5%。兵力按出战时结算。战败保留已达档贡献的一半。";
            DrawLordRewards(new Rect(14,rewardY,view.width-28,76),m);
            if(combo)
            {
                var bar=new Rect(14,barY,view.width-28,50);
                ComboStrip(bar,j.Finished,j.Total,false,(x,step,_)=>LordComboHover(bar,x,step,m));
            }
            var bottom=new Rect(12,footer,view.width-24,44);
            Rect Button(float width=156)=>AtCenter(bottom.center,Mathf.Min(width,bottom.width),42);
            if(!accepted)
            {
                var reason=LordBlocked(m);
                if(PactButton(Button(reason==null?156:252),reason??"接受委托",reason==null)) AcceptLordView(m);
            }
            else if(m.IsComplete)
            {
                if(PactButton(Button(),"领取奖励",true)) ClaimLordView(m);
            }
            else if(j.summons)
                GUI.Label(bottom,j.Finished>0?"已达标 · 出战前仍可追加支援":"强制支援 · 任选一项完成首档，不占自选委托名额",partySkin.strong);
            else if(partySkin.Button(Button(lordAbandon?316:156),lordAbandon?"确认放弃 · 已交物资不退并扣除声望":"放弃委托"))
            {
                CloseLordChoice();
                if(lordAbandon){EndLordOrder(m,false,true);selectedMission=null;}
                else lordAbandon=true;
            }
            if(lordDraft!=null) DrawLordRoster(bounds);
            else if(lordFocus!=null) DrawLordChoices(port,m);
        }
        finally { GUI.EndGroup(); }
    }

    private void AcceptLordView(MissionInstance m)
    {
        missionNotice=AcceptHallMission(m)?"已接取委托":"委托已失效";
    }

    private void ClaimLordView(MissionInstance m)
    {
        if(!missionManager.TrySettle(m,out var reward,out _)) return;
        CloseLordChoice();
        GrantMissionReward(reward,m);
        selectedMission=null;
        missionNotice=reward.extraSummary;
        AlertPlayer(missionNotice);
    }

    private void LordNeedIcon(Rect icon,LordNeed n,int amount,bool done)
    {
        if(n.goal==G.装备)
        {
            partySkin.DrawQuality(icon,n.quality,n.id??n.name,background:false);
            if(!n.AnyGear && EquipmentRegistry.Find(n.id) is EquipmentDefinition def)
            {
                BlueprintArt.Draw(icon,GetEquipmentIcon(def));
                ItemKinds.Draw(icon,ItemKinds.Kind.装备);
            }
            else HallGlyph(icon,Seal.Equipment);
        }
        else if(n.goal==G.物资) DrawResource(icon,n.id);
        else if(n.goal==G.宝石) RosterGlyph(icon,RosterIcon.Diamond);
        else if(n.goal==G.符文) DrawResource(icon,ManaShard.Get(1,1,(int)RuneType.Arcane).item.id);
        else HallGlyph(icon,n.goal switch {
            G.战力=>Seal.Power,G.军饷=>Seal.Gold,G.编队=>Seal.Troops,G.英雄=>Seal.Requisition,
            G.击败 when n.name.Contains("营地")=>Seal.Camp,G.击败=>Seal.Attack,_=>Seal.Mine});
        if(n.goal==G.击败 && n.name.Contains("精英"))
            HallGlyph(new Rect(icon.x-2,icon.y,24,24),Seal.Crown);
        StackBadge(icon,amount);
        if(done) RequirementCheck(icon);
    }

    private void DrawLordNeed(Rect row,LordNeed n,bool compact,bool hover)
    {
        if(hover)
        {
            craftTip=n.Label+$"\n进度 {n.done:N0}/{n.amount:N0}"+
                (n.Stages>1?$"    已达 {n.Earned}/3 档":"")+
                (n.AnyGear?"\n只看位阶和品质，可混交不同种类。":n.goal==G.装备 && !inventory.Blueprints.HasBlueprint(n.id)?"\n尚未学会此图纸，可交付其他来源的成品。":"");
        }
        if(compact)
        {
            if(lordFocus==n) PartySkin.Fill(PartySkin.Inset(row,7),new Color32(255,225,135,210),5);
            var icon=AtCenter(new Vector2(row.center.x,row.y+41),72,72);
            LordNeedIcon(icon,n,n.amount,n.Left==0);
            string label=$"{n.rank}阶 · {EquipmentQualityRules.Label(n.quality)}及以上";
            if(n.done>0) label+=$"  {n.done}/{n.amount}";
            GUI.Label(new Rect(row.x,row.y+76,row.width,23),label,partySkin.caption);
            return;
        }
        if(n.stageSize>0)
        {
            float caption=Mathf.Min(158,row.width*.31f);
            float step=(row.width-caption-10)/3;
            GUI.Label(new Rect(row.x+8,row.y+13,caption-16,27),n.name,lordNumber);
            GUI.Label(new Rect(row.x+8,row.y+40,caption-16,23),
                n.goal==G.装备?EquipmentQualityRules.Label(n.quality)+"及以上":$"已达 {n.Earned}/3 档",partySkin.caption);
            GUI.Label(new Rect(row.x+8,row.y+64,caption-16,25),$"{n.done:N0} / {n.amount:N0}",lordNumber);
            for(int i=0;i<3;i++)
            {
                float x=row.x+caption+i*step;
                DemandDivider(row,x,i==0,false);
                float side=Mathf.Min(84,step-9);
                var icon=AtCenter(new Vector2(x+step/2,row.center.y),side,side);
                LordNeedIcon(icon,n,n.stageSize*(i+1),i<n.Earned);
            }
            return;
        }
        var main=AtCenter(new Vector2(row.x+62,row.center.y),88,88);
        LordNeedIcon(main,n,n.amount,n.Left==0);
        int extras=(n.gems>0?1:0)+(n.runes>0?1:0)+(n.decorated?1:0);
        float width=Mathf.Min(72,(row.width-244)/3);
        float left=row.xMax-12-width*extras;
        if(extras>0) DemandDivider(row,left,true,false);
        void Extra(Seal? sign,int amount)
        {
            var icon=AtCenter(new Vector2(left+width/2,row.center.y),width-10,width-10);
            if(sign==null) RosterGlyph(icon,RosterIcon.Diamond);
            else HallGlyph(icon,sign.Value);
            StackBadge(icon,amount);
            if(n.Left==0) RequirementCheck(icon);
            left+=width;
        }
        var title=new Rect(main.xMax+8,row.y+16,left-main.xMax-16,38);
        GUI.Label(title,n.name,partySkin.center);
        string grade=n.goal==G.装备?EquipmentQualityRules.Label(n.quality)+"及以上   ":"";
        GUI.Label(new Rect(title.x,row.y+55,title.width,29),$"{grade}{n.done:N0} / {n.amount:N0}",lordNumber);
        if(n.gems>0) Extra(null,n.gems);
        if(n.runes>0) Extra(Seal.Mark,n.runes);
        if(n.decorated) Extra(Seal.Uniform,1);
    }

    private void CloseLordChoice()
    {
        lordFocus=lordConfirm=null;
        lordDraft=null;
    }

    private bool BackFromLordChoice()
    {
        if(lordDraft!=null) lordDraft=null;
        else if(lordConfirm!=null) lordConfirm=null;
        else if(lordFocus!=null) CloseLordChoice();
        else return false;
        return true;
    }

    private bool LordChoice(Rect r,string text,Seal sign,bool available=true,bool accent=false,string tip=null) =>
        ChoiceBubble(r,new GuestChoice(text,sign,null,tip,0,accent,0),available);

    private Rect LordBubble(Rect bounds,float width,float height)
    {
        width=Mathf.Min(bounds.width-24,width);
        float above=lordAnchor.y-19,below=bounds.height-lordAnchor.yMax-19;
        bool down=below<height+17 && above>below;
        float y=down?above-height:lordAnchor.yMax+19;
        var box=new Rect(Mathf.Clamp(lordAnchor.center.x-width/2,12,bounds.width-width-12),
            Mathf.Clamp(y,17,bounds.height-height-17),width,height);
        SpeechPaper(box,pointerX:lordAnchor.center.x,down:down);
        return box;
    }

    private void DrawLordChoices(Rect port,MissionInstance m)
    {
        var n=lordFocus;
        var j=m.commission;
        bool accepted=missionManager.IsAccepted(m);
        bool active=accepted && !m.IsComplete && n.Left>0;
        bool gear=active && n.goal==G.装备;
        bool field=n.goal is G.击败 or G.采集;
        bool fighter=n.goal==G.战力;
        var e=Event.current;
        bool manual=active && n.ItemDelivery;
        float height=(gear?160:46)+(manual?53:0);
        var menu=new Rect(port.xMax-222,Mathf.Clamp(lordAnchor.center.y-height/2,port.y,port.yMax-height),196,height);
        if(GUI.enabled && e.type==EventType.MouseDown && (e.button==1 || !menu.Contains(e.mousePosition)))
        {
            CloseLordChoice();
            if(e.button==1)e.Use();
            return;
        }
        var action=new Rect(menu.x,menu.y,menu.width,46);
        if(!accepted)
        {
            string reason=LordBlocked(m);
            string next=fighter?"派遣":field?"前往":"交付";
            if(LordChoice(action,"接取后"+next,Seal.Commission,reason==null,true,reason??"接受此委托，再选择具体操作。"))
                AcceptLordView(m);
            return;
        }
        if(m.IsComplete)
        {
            if(LordChoice(action,"领取奖励",Seal.Chest,true,true)) ClaimLordView(m);
            return;
        }
        if(!active)
        {
            if(LordChoice(action,"已完成",Seal.Commission)) CloseLordChoice();
            return;
        }
        if(fighter)
        {
            if(LordChoice(action,j.escort==null?"派遣":"追加派遣",Seal.Army,AidAvailable(j.operation),true,
                $"选择出战头像，下一档需要 {n.Next:N0} 战力")) OpenLordRoster(m);
            return;
        }
        if(field)
        {
            var target=j.targets.FirstOrDefault(t=>!t.done && (n.goal==G.采集?n.id==t.CommissionKey:
                j.kind==LordKind.讨伐强敌 || t.name.EndsWith(n.name)));
            if(LordChoice(action,"前往目标",Seal.Route,target!=null,true,target?.name))
            {
                CloseLordChoice();
                ClearResponseSelection(target);
                activeBuildingIndex=AdventurePage;
            }
            return;
        }

        bool funds=n.goal==G.军饷;
        int held=funds?gold:inventory.GetItems().Where(x=>LordItem(n,x,lordCap,lordProtect)).Sum(x=>x.quantity);
        bool can=funds?held>=n.Due:held>0;
        int quantity=funds?n.Due:Math.Min(n.Due,held);
        if(manual)
        {
            if(LordChoice(action,"交付",Seal.Reserve,true,true,"从背包选择符合本项要求的物品，可分批提交。"))
            {
                lordConfirm=null;
                OpenDelivery(m,n);
                return;
            }
            action.y+=53;
        }
        if(gear)
        {
            ChoiceGroup(new Rect(menu.x,action.y,menu.width,160));
            action=new Rect(menu.x+8,action.y+8,menu.width-16,45);
        }
        string title=lordConfirm==n?"确认交付":funds?"拨付军饷":"一键交付";
        if(funds || can) title+=$" ×{quantity:N0}";
        string tip=n.Label+$"\n可用 {held:N0}   还需 {n.Due:N0}";
        if(gear && lordProtect && (n.gems>0 || n.runes>0 || n.decorated))
            tip+="\n一键交付需先允许交付加工装备。";
        if(LordChoice(action,title,funds?Seal.Gold:Seal.Reserve,can,true,tip))
        {
            if(lordConfirm!=n)lordConfirm=n;
            else
            {
                bool done=HandLord(m,n,lordCap,lordProtect);
                missionNotice=done?"已提交":"无法提交，请检查库存与行动状态";
                lordConfirm=null;
                if(done) CloseLordChoice();
            }
            return;
        }
        if(!gear) return;
        action.y+=49;
        if(LordChoice(action,"上限 · "+EquipmentQualityRules.Label(lordCap),Seal.Rank,true,false,"点击切换一键交付的品质上限"))
        {
            lordCap=lordCap==Q.Holy?n.quality:lordCap+1;
            lordConfirm=null;
        }
        action.y+=49;
        if(LordChoice(action,lordProtect?"保护已加工装备":"允许交付加工装备",Seal.Equipment,true,lordProtect))
        {
            lordProtect=!lordProtect;
            lordConfirm=null;
        }
    }

    private void LordMandatory(Rect r)
    {
        PartySkin.Fill(r,new Color32(153,46,29,255),6);
        GUI.Label(r,"强制",partySkin.onJade);
    }

    private void LordRewardIcon(Rect icon,LordPrize p)
    {
        if(p.item!=null) GuildIcon(icon,p.item);
        else DrawSitePartIcon(icon,ForgePart.Get(p.part));
    }

    private void DrawLordRewards(Rect r,MissionInstance m)
    {
        var j=m.commission;
        var rewards=new List<(Action<Rect> draw,string quantity,string tip,bool dim)>();
        void Coin(Seal type,int value,string hint)
        {
            if(value>0)rewards.Add((icon=>HallGlyph(icon,type),value.ToString("N0"),hint,false));
        }
        Coin(Seal.Credit,j.Staged && j.Finished==0?j.CreditAt(1):j.Credit,j.Staged && j.Finished==0?"首档可获贡献":"领主府贡献");
        Coin(Seal.Gold,m.reward.gold,"金币");
        Coin(Seal.Standing,m.reward.reputation,"势力声望");
        if(!j.failedBattle) foreach(var p in j.prizes)
        {
            string detail=p.item!=null?Describe(p.item,p.item.quantity):p.Label+"\n"+ForgePart.Get(p.part).text;
            if(p.threshold>j.Required)detail=$"Combo {p.threshold}\n"+detail;
            rewards.Add((icon=>LordRewardIcon(icon,p),"×"+(p.item?.quantity??1),detail,p.threshold>Math.Max(j.Finished,j.Required)));
        }
        PartySkin.Fill(r,new Color32(234,206,156,166),18);
        float pitch=Mathf.Min(85,(r.width-10)/Math.Max(1,rewards.Count));
        for(int i=0;i<rewards.Count;i++)
        {
            var (draw,count,hint,dim)=rewards[i];
            float x=r.center.x+(i-(rewards.Count-1)*.5f)*pitch;
            float side=Mathf.Min(48,pitch-4);
            var color=GUI.color;
            if(dim)GUI.color*=new Color(1,1,1,.4f);
            draw(AtCenter(new Vector2(x,r.y+27),side,side));
            GUI.Label(new Rect(x-pitch/2,r.y+52,pitch,23),count,lordNumber);
            GUI.color=color;
            if(new Rect(x-pitch/2,r.y,pitch,r.height).Contains(Event.current.mousePosition))craftTip=hint;
        }
    }

    private void LordComboHover(Rect bar,float anchor,int step,MissionInstance m)
    {
        var j=m.commission;
        if(j.failedBattle || step<j.Required)
        {
            craftTip=j.failedBattle?"战役失利，只保留已达档贡献的一半":$"还需完成 {j.Required-step} 项";
            return;
        }
        craftTip=null;
        var entries=new List<(Action<Rect> draw,string amount)>();
        int previous=step==j.Required?0:j.CreditAt(step-1);
        entries.Add((icon=>HallGlyph(icon,Seal.Credit),"+"+(j.CreditAt(step)-previous)));
        if(step==j.Required)
        {
            if(j.cash>0) entries.Add((icon=>HallGlyph(icon,Seal.Gold),"+"+j.cash));
            if(j.fame>0) entries.Add((icon=>HallGlyph(icon,Seal.Standing),"+"+j.fame));
        }
        foreach(var prize in j.prizes.Where(p=>p.threshold==step))
            entries.Add((icon=>LordRewardIcon(icon,prize),"×"+(prize.item?.quantity??1)));
        RewardPopover(bar,anchor,entries);
    }
}
