using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Bench=BlacksmithFunction;
using Grade=EquipmentQuality;

public sealed partial class GamePlaceholder
{
    // 记录实际控件的绘制位置，组内坐标、卷轴和店铺缩放都由当帧坐标变换处理。
    private enum Hint
    {
        Home,Team,Forge,Polish,Close,Card,Make,Five,High,Precise,Fine,Perfect,Capacity,Start,PolishAction,Blank,
        Board,Sign,Choose,Slot,Display,Bell,Guest,Main,Extra,Bargain,Price,Accept,Deliver,Join,Manual,
        Day,Confirm,Hero,Equip,Filter,Manufacture,Grind,Equipment,Choice,Normal,Ten,Plans,PlanCard,Details,Node,
        Upgrade,PlanClose,Market,Basic,Material,Buy,Hall,Contracts,Pact,Supply,Artisan,Tree,Skill,
        District,Source,Offer,Amount,Mine,Find,Needed,NextShelf
    }
    private readonly Dictionary<Hint,Rect> lessonTargets=new();
    private Rect lessonFold,lessonSkip,lessonNext,lessonBox;
    private bool lessonLeaving,lessonContinue;
    private string lessonTitle,lessonBody;
    private Hint lessonFocus;
    private Vector2 lessonOrigin;
    private GUIStyle lessonText,lessonHeading,lessonSmall;
    private static readonly Color32 JadeInk=new(11,35,32,254), Leaf=new(153,255,161,255), Trim=new(222,184,111,255);

    private void Mark(Hint key,Rect rect)
    {
        if(!Learning || Event.current.type!=EventType.Repaint || !GUI.enabled || lessonTargets.ContainsKey(key)) return;
        lessonTargets[key]=GameUi.RootRect(rect,lessonOrigin);
    }
    private static void LessonLock(Rect cell)
    {
        if(Event.current.type!=EventType.Repaint) return;
        float size=Mathf.Clamp(Mathf.Min(cell.width,cell.height)*.66f,32,50);
        var pos=cell.center-Vector2.one*size*.5f;
        void Plate(float x,float y,float w,float h,Color32 ink,float radius)
        {
            float k=size/40f;
            PartySkin.Fill(new Rect(pos.x+x*k,pos.y+y*k,w*k,h*k),ink,radius*k);
        }
        Color32 umber=new(48,29,19,255),brass=new(183,123,56,255),sun=new(255,227,143,255);
        Plate(8,0,24,29,umber,12);Plate(10,2,20,25,sun,10);Plate(13,5,14,21,brass,7);Plate(15,7,10,18,umber,5);
        Plate(2,15,36,25,umber,6);Plate(4,17,32,20,sun,4);Plate(5,19,30,17,brass,3);
        Plate(7,20,26,13,new Color32(236,177,87,255),2);
        Plate(16,21,8,8,umber,4);Plate(18,26,4,7,umber,1);
        Plate(9,24,3,3,sun,2);Plate(28,24,3,3,sun,2);
    }

    private static Texture2D guideArrow;
    private static void LeafArrow(Rect target,Rect view)
    {
        if(target.width<1 || !target.Overlaps(view)) return;
        guideArrow??=Resources.Load<Texture2D>("UI/GuideArrow");
        if(!guideArrow) return;
        Vector2 tip=target.center;
        float direction;
        if(target.center.y>view.center.y && target.y-view.y>108)
        {
            tip.y=target.y+4; direction=90;
        }
        else if(target.center.y<view.y+view.height*.30f && view.yMax-target.yMax>108)
        {
            tip.y=target.yMax-4; direction=-90;
        }
        else if(target.center.x<view.center.x){tip.x=target.xMax-4;direction=180;}
        else {tip.x=target.x+4;direction=0;}
        var m=GUI.matrix;
        GUIUtility.RotateAroundPivot(direction,tip);
        GUI.DrawTexture(new Rect(tip.x-94+Mathf.Sin(Time.unscaledTime*4)*3,tip.y-25,100,50),guideArrow,ScaleMode.ScaleToFit);
        GUI.matrix=m;
    }

    private bool LessonToolOpen=>cityTool!=CityTool.None && !(ShopChapter>=9 && cityTool==CityTool.Blueprints)
        && !(ShopChapter==11 && cityTool is CityTool.Artisan or CityTool.Skills);

    private void BeginLessonPaint()
    {
        if(!Learning) return;
        var e=Event.current;
        if(e.type==EventType.Repaint)
        {
            UpdateLessonProgress();
            lessonTargets.Clear();
            lessonOrigin=e.mousePosition;
        }
        if(e.type!=EventType.MouseDown || e.button!=0 || gameSettingsOpen || LessonToolOpen) return;
        // 只有提示自身接收鼠标，既不吞键盘，也不增加全屏拦截层。
        if(lessonFold.Contains(e.mousePosition)) {apprentice.collapsed=!apprentice.collapsed;lessonLeaving=false;}
        else if(lessonSkip.Contains(e.mousePosition)) lessonLeaving=!lessonLeaving;
        else if(lessonNext.Contains(e.mousePosition))
        {
            if(lessonLeaving) apprentice.finished=true;
            else if(lessonContinue) apprentice.introduction++;
        }
        else if(!lessonBox.Contains(e.mousePosition)) return;
        e.Use();
    }

    private void ShowLesson(Rect view)
    {
        if(!Learning || Event.current.type!=EventType.Repaint) return;
        lessonFold=lessonSkip=lessonNext=lessonBox=default;
        if(commissionEffects.Exists(f=>f.close && Time.unscaledTime-f.start<.68f)) return;
        if(gameSettingsOpen || LessonToolOpen || !cityInterfaceOpen || decision!=null || battleViewOpen ||
            deliveryBag!=null || blueprintUpgradeOpen && ShopChapter<9 || equipmentSlotIndex>=0 || reportOpen) return;
        lessonContinue=false;
        if(lessonLeaving) Tip(Hint.Choice,"结束引导？","将开放所有页面并保留当前进度。已经接到的委托仍可交付，之后按正常规则迎客。");
        else if(!ChooseLessonHint()) return;
        lessonTargets.TryGetValue(lessonFocus,out var target);
        bool fold=apprentice.collapsed;
        float width=Mathf.Min(686,view.width-60),height=146;
        lessonText??=PartySkin.Label(20,new Color32(255,246,219,255),false,false,true);
        lessonHeading??=PartySkin.Label(23,Leaf,true);
        lessonSmall??=PartySkin.Label(16,Trim,true,true);
        float bodyHeight=lessonText.CalcHeight(new GUIContent(lessonBody),width-56);
        height=Mathf.Max(128,bodyHeight+78);
        var box=AtCenter(new Vector2(view.center.x,view.yMax-height*.5f-Mathf.Clamp(view.height*.115f,70,150)),width,height);
        if(fold) box=AtCenter(new Vector2(view.center.x,view.yMax-47),215,48);
        if(target.width>0 && PartySkin.Inset(box,-102).Overlaps(target))
        {
            float above=target.y-box.height-112;
            box.y=above>=view.y+14 ? above : Mathf.Min(view.yMax-box.height-12,target.yMax+106);
        }
        lessonBox=box;
        Color32 dark=new(13,20,21,225);
        PartySkin.Fill(new Rect(box.x+1,box.y+5,box.width,box.height),new Color32(0,0,0,110),20);
        PartySkin.Fill(box,dark,20);
        PartySkin.Fill(PartySkin.Inset(box,2),Trim,18);
        PartySkin.Fill(PartySkin.Inset(box,4),JadeInk,16);
        if(fold)
        {
            lessonFold=box;
            GUI.Label(box,$"展开引导     {ShopChapter} / {LastLessonChapter}    ▲",lessonSmall);
        }
        else
        {
            var num=new Rect(box.x+18,box.y+14,74,33);
            PartySkin.Fill(num,new Color32(33,76,56,255),16);
            GUI.Label(num,$"{ShopChapter} / {LastLessonChapter}",lessonSmall);
            GUI.Label(new Rect(num.xMax+12,num.y-3,width-307,38),lessonTitle,lessonHeading);
            lessonFold=new Rect(box.xMax-87,box.y+12,73,36);
            lessonSkip=new Rect(lessonFold.x-80,lessonFold.y,78,36);
            if(lessonContinue || lessonLeaving)
            {
                lessonNext=new Rect(lessonSkip.x-83,lessonSkip.y,82,36);
                PartySkin.Fill(lessonNext,new Color32(48,98,64,255),12);
                GUI.Label(lessonNext,lessonLeaving?"确认结束":"下一条",lessonSmall);
            }
            GUI.Label(lessonSkip,lessonLeaving?"继续引导":"跳过引导",lessonSmall);
            GUI.Label(lessonFold,"收起  ▼",lessonSmall);
            PartySkin.Fill(new Rect(box.x+24,box.y+54,width-48,1),new Color32(219,183,120,100),0);
            GUI.Label(new Rect(box.x+28,box.y+62,width-56,height-72),lessonBody,lessonText);
        }
        LeafArrow(target,view);
    }

    private bool Tip(Hint focus,string title,string body,bool more=false)
    {
        lessonFocus=focus;
        lessonTitle=title;
        lessonBody=body;
        lessonContinue=more;
        return true;
    }

    private int LessonOrderIndex=>ShopChapter switch
    {
        4=>apprentice.first?1:0,6=>2,7=>3,_=>-1
    };
    private bool LessonWaiting(int index)=>index>=0 && apprentice.guests[index] is Visitor v &&
        (visitors.Waiting(v) || visitors.accepted.Contains(v));
    private bool LessonStock(Func<EquipmentItem,bool> test)=>inventory.GetItems().Any(i=>
        i.equipment is {isLocked:false,isBroken:false} e && test(e));
    private bool LessonGift(EquipmentItem e)=>e.quality>=Grade.Fine && apprentice.gifts.Contains(e.instanceId);
    private bool ChooseLessonHint()
    {
        int step=ShopChapter,k=LessonOrderIndex;
        var a=apprentice;
        var forge=blacksmithWorkshop;
        bool station=blacksmithInterfaceOpen && selectedBlacksmithFunction>=0;
        bool smith=station && (Bench)selectedBlacksmithFunction==Bench.Forging;
        bool polish=station && (Bench)selectedBlacksmithFunction==Bench.Processing;
        bool hasGuest=LessonWaiting(k);
        bool blank=step==6 && LessonStock(e=>LessonPolish(e) && e.processingPoints>0);
        bool refined=step==6 && LessonStock(e=>a.refined.Contains(e.instanceId));
        bool fine=step==4 && k==1 && a.usedPrecision && LessonStock(e=>e.definitionId==Sword && e.quality>=Grade.Fine);
        bool gift=step==8 && LessonStock(LessonGift);
        bool sword=LessonStock(e=>e.definitionId==Sword && e.quality>=Grade.Qualified);
        int left=Mathf.FloorToInt(forge.AvailableCapacity(Bench.Forging));
        bool close=station || shopOverlay!=ShopOverlay.None || selectedRequest!=null;
        bool queued=forge.GetQueue(Bench.Forging).Any(j=>j.blueprintId==Sword);
        bool polishing=forge.GetQueue(Bench.Processing).Any(j=>j.guaranteedPolish);
        bool Back(string reason)=>Tip(Hint.Close,"返回铁匠铺",reason+"  点右上角的叉号或按 Esc 返回。");
        bool Turn(string body)=>Tip(Hint.Day,"收好工具，结束今天",body+"  点「下一回合」，确认后结算。");
        bool Produce(string body)=>Tip(Hint.Forge,"打开锻造工艺",body);
        bool SeeGuest(string body)=>Tip(Hint.Guest,"听听来客的请求",body);
        bool CheckBell()=>CanRingBell
            ?Tip(Hint.Bell,"摇铃迎客",step==6?"摇铃接待今天的客人。加工与宝石已经开放，这次需要你亲手精锻一把剑。":
                "铃铛旁是本回合剩余次数和总次数。初始每天一次，只填空柜台，老访客会留下。")
            :Turn("今天的摇铃次数已用完。未完成的练习会在后续摇铃时补上。");

        if(station && forgeToolsOpen) return Back("先关闭工具选择。");
        if(smith && salvageOpen) return Tip(Hint.Manufacture,"切换到装备制造","点击左侧装备制造图标，回到图纸列表。");
        if(polish && selectedBlacksmithProcessingOption!=EquipmentProcessingOption.Polish)
            return Tip(Hint.Grind,"切换到精锻与打磨","点击左侧精锻与打磨，找到本次委托的新剑。");
        if(polish && rawCutOpen) return Tip(Hint.Equipment,"切换到装备","点击装备过滤图标，选择带红球的铁剑。");
        if(shopOverlay==ShopOverlay.EndTurn && step==11 && fealty.Find(0) is Fealty.Contract pact && !pact.Fulfilled)
        {
            string timing=Today>=pact.deadline ? "今天是最后一天。确认后未交齐的部分将按契约扣除贡献点，下一期重新备货。"
                : $"本期已交 {pact.Delivered}/{pact.Target} 件，请在第 {pact.deadline} 回合结束前交齐。";
            return Tip(Hint.Confirm,"结算前核对军需",timing+" 生产队列会自动消耗剩余产能，成品还需要亲自交给领主。可取消返回。");
        }
        if(shopOverlay==ShopOverlay.EndTurn)
            return Tip(Hint.Confirm,"确认进入下一回合","今天剩余的产能会自动用于队列，未完成的订单会保留。新的一天会恢复产能和摇铃次数。");
        if(step>=9) return AdvancedLesson(step,station,smith,left);
        if(!blacksmithInterfaceOpen)
        {
            if(activeBuildingIndex!=TeamInfoSlot) return Tip(Hint.Home,"回到铁匠铺","点左侧铁砧，继续经营店铺。");
            if(a.hero!=null && InspectedMember.Character!=a.hero)
                return Tip(Hint.Hero,"选择雷恩","点左侧英雄肖像，右边能看到等级、战力、生命、攻击、装备和技能。");
            if(gift) return Tip(Hint.Equip,"给雷恩换上新装备","点一键装备，优先选用高品质装备。也可以点武器格，手动选择刚锻造的优质铁剑。");
            return Tip(Hint.Home,"看看雷恩的本领","上方是战力和各项属性，下方是装备槽和技能。悬停可查看详情。点左侧铁砧，给他打造一件优质装备。");
        }
        if(shopOverlay==ShopOverlay.Board && step==3)
        {
            if(boardPicker==BoardPicker.Sign) return Tip(Hint.Choose,"挂一块招牌","悬停可看招牌效果，点喜欢的一块。更换后需等三回合才能再换，保留原招牌也可以。");
            if(boardPicker==BoardPicker.Exhibit)
                return lessonTargets.ContainsKey(Hint.Display)
                ?Tip(Hint.Display,"把作品放进展柜","可在装备背包中筛选、翻页，悬停查看详情。点一把自己的铁剑。展品会从背包移到柜中，取下后才能交货，每种图纸最多展示三件。")
                :Back("没有可展示的成品。先造一把未上锁的铁剑。");
            if(!a.sign) return Tip(Hint.Sign,"决定店铺的招牌","左侧招牌决定店铺吸引哪类客人。点击图案，从弹窗里挑选。下方的公告是另一种宣传方式。");
            return Tip(Hint.Slot,"挑一个展示位","一级展柜开放四个位置。点击空位选择展品，日后来客更容易看中同款或同类装备。");
        }
        if(shopOverlay!=ShopOverlay.None) return Back("这里的操作已经完成。");
        if(selectedRequest!=null)
        {
            var v=selectedRequest;
            if(!LessonGuest(v) || k<0 || a.guests[k]!=v) return Back("可以先完成当前操作，再回到引导。");
            if(visitHeroDetails) return Back("看过天赋和职业后，回到委托。");
            if(v.AwaitingRecruitment) return Tip(Hint.Join,"邀请雷恩加入","委托已经结清。点「邀请加入」让这位人类战士加入驻军，不会扣除委托报酬。");
            var u=v.deal.units[0];
            if(demandPopup)
            {
                if(demandMode=="讲价") return Tip(Hint.Price,"尝试一次小幅讲价","每档都要消耗互动充能。前两档失败仍维持原价，后两档失败可能被反价。选第一档试试。");
                if(!string.IsNullOrEmpty(demandMode)) return Tip(Hint.Main,"查看委托选项","按 Esc 回到委托，讲价和接取都在交互选项里。");
                if(k==0 && u.Editable && !u.haggled)
                    return Tip(Hint.Bargain,"先谈价钱","点「讲价」看看能多赚多少。每个需求只能讲一次，接单后不能再议价。也可以直接交付。");
                if(u.Editable) return Tip(Hint.Accept,"接下委托","点「接取委托」锁定订单。沙漏表示剩余期限，绿色委托已接取，可以回铁匠铺再制作。");
                return Tip(Hint.Main,"收起交互选项","再点一次需求图，回到交付栏。");
            }
            if(k==0 && u.Editable && !u.haggled)
            {
                if(a.introduction==0) return Tip(Hint.Main,"读懂基本需求","左边要求一把合格或以上的铁剑。金币是基础报酬，下方亮起的一键交付表示有货。点「下一条」看附加需求。",true);
                return Tip(Hint.Extra,"附加需求和讲价","飞靴代表加急，提前一回合交齐可多拿金币。点需求图打开交互选项，试试讲价。");
            }
            if(k!=0 && u.Editable) return Tip(Hint.Main,k==1?"优质铁剑有额外报酬":k==2?"这次要亲手精锻":"雷恩的试剑委托",
                k==1?"基本要求仍是合格，右边的升阶图标要求品质提高一档，达到优质。点需求图接单，再用高品质原料和精密制造拿到两份报酬。":
                k==2?"这位客人指定了精锻。先点铁剑接单，再锻造一把新剑，精锻到优质后交付。":
                "点头像可以查看英雄详情。点铁剑接单，交齐一把合格铁剑，他就愿意留下。");
            if(k==1 && !fine) return Back("别急着交普通剑，先去锻造一把优质铁剑。");
            if(k==2 && !refined) return Back(blank?"到加工与宝石工位精锻新剑。":"先锻造新的铁剑，再去精锻。");
            if(!sword) return Back("先锻造一把可交付的铁剑。");
            return Tip(Hint.Deliver,"交付委托",k==1?"一键交付会优先选择满足附加要求的铁剑。也可手动交付，选择优质或更高品质的剑。":
                "点「一键交付」自动挑货，或手动挑选。右边两个小图标控制品质上限和加工品保护。");
        }
        if(step==3 && a.sign && !a.displayed && !LessonStock(e=>e.playerCrafted))
        {
            if(!station) return Produce("展柜需要一件自制装备。再做一把铁剑，或者在背包解锁一件作品。");
            if(queued) return QueueLesson(Bench.Forging);
            return Tip(Hint.Make,"补一件展品","挑一张能制作的图纸，点击 +1 再做一件装备。");
        }
        if(step==3) return close ? Back("五把铁剑已经做好，去布置店铺。") :
            Tip(Hint.Board,"让客人认识这家铺子","点店门上方的招牌打开经营看板。先选招牌，再从刚打好的铁剑中挑一把展示。");
        if(step==5)
        {
            if(station && left>0 && forge.WorkRemaining(Bench.Forging)<left)
            {
                if(lessonTargets.ContainsKey(Hint.Normal) && (GetBlacksmithMaterialQualityMask(selectedForgePlan)&ItemQualityRules.Bit(ItemQuality.Normal))==0)
                    return Tip(Hint.Normal,"开启原料","点亮第一枚图标，允许使用普通材料，再安排生产。");
                if(selectedForgePlan==Sword && (forge.OptionsFor(Sword).precise || blacksmithPreferHighQualityMaterials.Contains(Sword)))
                    return Tip(forge.OptionsFor(Sword).precise ? Hint.Precise : Hint.High,"留些好料给明天","点亮的精密制造和优先高级会沿用上次的选择。先关闭这两项，再用普通材料补充库存。");
                if(!lessonTargets.ContainsKey(Hint.Make)) return Back("这张图纸的原料不足。可换一张图纸，也可直接结束回合。");
                return Tip(Hint.Make,"自由安排剩余产能",$"还剩 {left} 点。挑喜欢的图纸消耗余下的产能。例如用 +1 再做几把铁剑，也可以直接返回结束回合。");
            }
            if(station) return Back("今日产能已经用完或排满。");
            if(left>0 && forge.WorkRemaining(Bench.Forging)<left && forge.CanEnqueueBlueprint(Bench.Forging,EquipmentRegistry.Find(Sword),inventory,out int craftable,out _) && craftable>0)
                return Tip(Hint.Forge,"再做一点库存",$"两份委托已完成，精锻辅料已入库。还有 {left} 点锻造产能，随意做点装备，或点右下角进入下一回合。");
            return Turn("本回合的生产已经安排好。");
        }
        if((step==7 && a.hero!=null) || gift)
            return station ? Back("到队伍页面查看雷恩。") :
                Tip(Hint.Team,"打开队伍",gift?"优质装备已入库。打开队伍，给雷恩换上新装备。":"点左侧队伍图标，查看新加入的战士雷恩。");
        if(step==7 && Today<3) return station ? Back("精锻委托已完成。") : Turn("下一位客人会在第三回合来访。");
        if(k>=0 && !hasGuest)
        {
            if(station) return Back("回到柜台，摇铃迎客。");
            if(k==1 && a.guests[1]?.deal?.units[0].done==true && !CanRingBell)
                return Turn("基本需求已交付。下次摇铃还有机会用优质剑完成附加需求，领取精锻辅料。");
            return CheckBell();
        }
        if(k>=0 && hasGuest && !a.guests[k].deal.units[0].Active && !station)
            return SeeGuest(k==0?"点第一位士兵的肖像查看需求。肖像下面的沙漏是他还会停留的回合数。":
                k==1?"第二位客人想要更好的剑。点他的肖像，看一看品质要求。":k==2?"点来客查看今天的精锻任务。":"英雄雷恩来了。点肖像查看职业、等级、天赋和他的委托。");
        if(k>=0 && (k==1?fine:k==2?refined:sword))
            return station ? Back("货已备齐，回柜台交付。") : SeeGuest("货已备齐。点击对应肖像，再点击交付。");
        if(blank || polishing)
        {
            if(smith) return Back("新剑带有红色强化点，可以精锻。");
            if(!polish) return Tip(Hint.Polish,"打开加工与宝石","精锻能提高装备品质。点加工与宝石，进入精锻与打磨。装备左上角的红球是剩余强化点，数字为零就不能继续精锻。");
            if(polishing) return QueueLesson(Bench.Processing);
            return lessonTargets.ContainsKey(Hint.PolishAction)?
                Tip(Hint.PolishAction,"精锻新剑","每次精锻消耗 1 点强化点、右栏列出的辅料和加工产能。点击底部图标加入队列。这把练习剑必定成功，品质提高一档后即可交付。"):
                Tip(Hint.Blank,"选中刚锻造的铁剑","在左侧找到刚打好的铁剑，左上角红球里的数字代表剩余强化点。点选铁剑，右侧会列出所需辅料和加工产能。");
        }
        if(!station && left<=0) return Turn("产能不足以继续锻造。");
        if(!smith) return station ? Back("先去锻造工位制作铁剑。") :
            Produce(step==2?"先打五把一阶铁剑试手。点铁砧进入锻造，工位下方是剩余产能和本回合总产能。":
            step==6?"点锻造做一把新铁剑。本次练习会为新剑保留至少一点强化点。":
            step==8?"用优质以上的原料为雷恩锻造一把优质铁剑，也可以制作他能穿戴的其他优质装备。":"用高品质材料和精密制造再打一把铁剑。");
        if(queued) return QueueLesson(Bench.Forging);
        if(left<=0) return Back("产能已用完，结束回合后再继续。");
        if(!lessonTargets.ContainsKey(Hint.Card) && selectedForgePlan!=Sword) return Tip(lessonTargets.ContainsKey(Hint.Filter)?Hint.Filter:Hint.Manufacture,"找到铁剑","切回装备制造，取消最近使用、收藏或类型筛选，向上滚动找到一阶铁剑。");
        if(selectedForgePlan!=Sword) return Tip(Hint.Card,"选中铁剑图纸","点铁剑图案。卡片下方先显示每件产能，再显示每种原料的需要数 / 已选品质库存数。右栏名称下方依次是基地持有、任务缺口、可造数量和基础价值。");
        bool high=blacksmithPreferHighQualityMaterials.Contains(Sword),precise=forge.OptionsFor(Sword).precise;
        if(!LessonPrecision && (GetBlacksmithMaterialQualityMask(Sword)&ItemQualityRules.Bit(ItemQuality.Normal))==0)
            return Tip(Hint.Normal,"允许使用普通原料","右侧第一枚原料图标控制普通材料。点亮它，卡片下方斜线右侧的可用库存就会重新计入普通材料。");
        if(LessonPrecision)
        {
            if((GetBlacksmithMaterialQualityMask(Sword)&ItemQualityRules.Bit(ItemQuality.Fine))==0)
                return Tip(Hint.Fine,"允许使用优质材料","右侧前三个图标依次代表普通、优质和完美。灰暗表示禁止使用。先点亮第二个，允许用优质原料。");
            if((GetBlacksmithMaterialQualityMask(Sword)&ItemQualityRules.Bit(ItemQuality.Perfect))==0)
                return Tip(Hint.Perfect,"允许使用完美材料","左边三个原料图标分别允许普通、优质、完美材料。点亮第三个。");
            if(!high) return Tip(Hint.High,"优先使用高品质材料","前三个图标决定可用的原料品质。点亮第四个，消耗顺序会从完美、优质到普通。");
            if(!precise) return Tip(Hint.Precise,"开启精密制造","点亮第五个图标，以更多原料和产能提高品质。最后一个位置可以选圣遗物，本次留空。");
        }
        else if(step==6 && (precise || high)) return Tip(precise?Hint.Precise:Hint.High,"先做一把剑坯","关闭精密制造和优先高级，使用普通原料打造，再靠精锻提高品质。");
        if(!lessonTargets.ContainsKey(Hint.Make))
            return Tip(Hint.Close,"核对原料与产能","请查看右栏的缺料提示和卡片的需要数 / 库存数。允许使用更多品质，或先返回铁匠铺调整计划。");
        return step==2?Tip(a.swords==0?Hint.Five:Hint.Make,$"锻造铁剑    {a.swords} / 5",
            a.swords==0?"点右下角的 +5 一次排入五把。+1、+5、+10 表示件数，每件完成需要三秒。":"点 +1 补齐剩下的铁剑，也可以继续批量下单。"):
            Tip(Hint.Make,"锻造一把铁剑",step==6?"点 +1 制造剑坯，完成后到加工与宝石工位精锻。":"点 +1 制造一把剑。用高品质材料配合精密制造，本次练习至少能得到优质成品。");
    }

    private bool GuideLessonMaterials(bool station,int capacity,Fealty.Contract contract,Fealty.Supply line)
    {
        if(lessonMaterial==null) return false;
        bool At(Hint key)=>lessonTargets.ContainsKey(key);
        string name=ItemRegistry.Find(lessonMaterial).displayName;
        string stock=$"还缺 {name} ×{lessonShortages[lessonMaterial]}"+(lessonShortages.Count>1?" 等原料":"")+$"，军需须在第 {contract.deadline} 回合结束前交齐。";
        bool market=activeBuildingIndex==4;
        bool events=activeBuildingIndex==AdventurePage;
        if(market || events)
        {
            if(At(Hint.Buy) && gold<500) return Tip(Hint.Buy,"留足经营资金",$"目前有 {gold} 金币。可用加减键少量买入，给日常开支留些余钱。也能先去开采，或回店接单再来。");
            if(At(Hint.Amount)) return Tip(Hint.Amount,"按库存选量","这批现货不超过军需缺口。可点最大，再核对金币和数量，也可用加减键分批购买。");
            if(At(Hint.Buy)) return Tip(Hint.Buy,"购入原料","确认数量和金币后点购买。库存不足时分几轮补货，也可以去领地事件开采或向商人购料。");
        }
        if(events && selectedIncident!=null)
        {
            if(At(Hint.NextShelf) && !At(Hint.Offer)) return Tip(Hint.NextShelf,"商人还有其他货品","点击下页查找需要的材料。");
            if(At(Hint.Offer)) return Tip(Hint.Offer,"向来访商人采购","右侧是商人的限时货物。选择军需用料，查看价格和剩余库存。");
            if(At(Hint.Find)) return Tip(Hint.Find,"处理采集发现","采集时发现了宝箱或矿脉。点击收取或勘探，处理后可以继续开采。");
            if(At(Hint.Mine) && selectedIncident==lessonSource)
                return Tip(Hint.Mine,"开采资源","点击下方的采集按钮。准备完成后要再点执行开采。材料会进入基地仓库，每轮产出可能不同，遇袭需要先清剿。");
            if(At(Hint.Close)) return Tip(Hint.Close,"查看其他货源",selectedIncident.dispatch!=null ?
                "这处采集正在准备。记住剩余回合数，就绪后回来执行。现在可以去别处备料。":"可以点返回或按 Esc 关闭，查看其他资源点、商人和交易区。");
            return false;
        }
        if(market && lessonMarketItem!=null)
        {
            if(!goodsFilter.basic) return Tip(Hint.Basic,"按契约备料",stock+" 筛选基础材料，优先买普通品质，分批补足。");
            if(At(Hint.Needed)) return Tip(Hint.Needed,"选购军需原料",stock+" 选择有货的原料，优先消耗普通品质。也可去领地事件查看商人和资源点。");
            if(At(Hint.NextShelf)) return Tip(Hint.NextShelf,"查看其余货架","别的货架上有需要的材料。点击下页或用滚轮翻页。");
            return Tip(Hint.Home,"调整筛选或继续备货","当前筛选条件下没有合适的原料。可清除其他筛选或点击铁砧回店，先使用现有库存。");
        }
        if(events && At(Hint.Source))
            return Tip(Hint.Source,lessonSource.Visit!=null?"有商人带来了原料":"寻找可采集的资源点",
                stock+" 点击"+lessonSource.name+(lessonSource.Visit!=null?"查看货物。":"。资源点有机会产出所需材料，可以跨回合开采。"));
        if(station || blacksmithWorkshop.GetQueue(Bench.Forging).Count>0 && capacity>0 && blacksmithInterfaceOpen) return false;
        if(lessonSource!=null && !events && At(Hint.District))
            return Tip(Hint.District,"从领地事件收集材料",stock+" 前往领地事件查看"+lessonSource.name+"。商人可以购料，资源点可以开采，也能直接去交易区。");
        if(lessonMarketItem!=null && !market && At(Hint.Market))
            return Tip(Hint.Market,"先收集契约原料",stock+" 点击交易区分批购入。也可到领地事件向商人购买，或在资源点开采。");
        if(!blacksmithInterfaceOpen) return false;
        bool enough=blacksmithWorkshop.CanEnqueueBlueprint(Bench.Forging,line.Definition,inventory,ItemQualityRules.AllMask,out int available,out _) && available>0;
        if(capacity>0 && enough) return false;
        return Tip(Hint.Day,"分回合备货",stock+(gold<500 ?
            $" 只剩 {gold} 金币，建议先摇铃接单，或出售不需要的存货。准备好后再结束回合。" :
            " 暂时没有合适的货源或产能。可先接单挣钱、交付已有成品，下一回合再检查商店和领地事件。"));
    }

    private bool AdvancedLesson(int step,bool station,bool smith,int capacity)
    {
        var a=apprentice;
        bool Back(string text)=>Tip(blueprintUpgradeOpen?Hint.PlanClose:Hint.Close,"返回上一页",text+" 点右上角的叉号或按 Esc 返回。");
        bool Home(string text)=>Tip(Hint.Home,"回到铁匠铺",text+" 点击左侧铁砧。");
        bool End(string text)=>Tip(Hint.Day,"进入下一回合",text+" 点击右下角的下一回合，确认后结算。");
        if(blueprintUpgradeOpen)
        {
            if(step!=9) return Back("图纸已经升星，后续制造会自动应用加成。");
            if(lessonTargets.ContainsKey(Hint.Upgrade))
                return Tip(Hint.Upgrade,"确认升星","每行是一条升级路线，按从左到右的顺序解锁。先读下方效果，再点升级。每次升级一阶图纸要用 5 张卷轴，已为你补足首次所需。");
            if(lessonTargets.ContainsKey(Hint.Node))
                return Tip(Hint.Node,"挑选可升级节点","每行从左侧开始。选择标有可选升级的格子，查看它会怎样改变后续制作。");
            return Back("这张图纸暂时无法升级，可以换一张一阶装备图纸。");
        }
        if(cityTool==CityTool.Blueprints)
        {
            if(step!=9) return Back("图纸升级成功，接下来去交易区补货。");
            if(lessonTargets.ContainsKey(Hint.Details) && FindSelectedBlueprint()?.rank==1)
                return Tip(Hint.Details,"查看图纸详情","左边列出已掌握的图纸，右侧可查看选中装备的基础属性、原料和技能要求。点击详情查看升级路线。");
            return Tip(Hint.PlanCard,"选择一阶装备图纸","在左边选一张一阶装备图纸，例如铁剑。双击也可直接查看升级路线。如果正在看收藏室，先按 Esc 返回。");
        }
        if(cityTool==CityTool.Artisan || cityTool==CityTool.Skills)
        {
            if(LessonTrained) return cityTool==CityTool.Skills ? Tip(Hint.Close,"加点成功","点击右上角返回工匠，再关闭工匠简介。接下来核对本期契约的军需。") : Back("加点已生效，接下来核对本期契约的军需。");
            if(ArtisanGrowth.Points(blacksmithWorkshop.Artisan)<=0) return Back("当前没有可用技能点，继续制造装备积攒经验。");
            if(cityTool==CityTool.Artisan)
                return Tip(Hint.Tree,"工匠等级与技能点","制造装备会累积经验，升级后自动获得 2 点技能点。点击技能树查看可学的专长。");
            return Tip(Hint.Skill,"花费一个技能点","悬停查看技能条件和下一级效果，点击可学习的技能即可投入一点。想调整时，回退可撤销本次打开技能树后的学习。");
        }
        if(shopOverlay!=ShopOverlay.None || selectedRequest!=null) return Back("可以先处理手上的事务，再继续引导。");
        if(step==9)
        {
            if(station) return Back("接下来要查看图纸的升级路线。");
            if(!blacksmithInterfaceOpen) return Home("雷恩已经穿戴上你的作品。接下来学习升级图纸。");
            return Tip(Hint.Plans,"让图纸更好用","点击右上角的图纸。图纸升级会永久改善以后制作的同款装备，已经入库的成品保持原样。");
        }
        if(step==10)
        {
            if(station) return Back("可以自行尝试制造、整理仓库或迎客。");
            if(a.boughtDay>0)
            {
                if(!blacksmithInterfaceOpen) return Home("材料已入库。本回合剩余时间可以自由探索。准备好后回铁匠铺结束回合。");
                return End("购料完成。这个回合由你自由安排，可以试试刚升级的配方或摇铃接单。准备好后再结算。");
            }
            if(activeBuildingIndex!=4) return Tip(Hint.Market,"前往交易区","点左侧交易区。接下来买一些基础原料，为平民契约的两类军需备货。");
        }
        if(step==10 && activeBuildingIndex==4)
        {
            if(lessonTargets.ContainsKey(Hint.Amount)) return Tip(Hint.Amount,"选择采购数量","这批现货正好可以用来备货，点击最大，或用加减键分批买入。下方会显示所需的金币。");
            if(lessonTargets.ContainsKey(Hint.Buy)) return Tip(Hint.Buy,"确认购买","可用加减键调数量，金币图标旁是实际花费。点购买才会扣款并将材料送入仓库。");
            if(!goodsFilter.basic || !lessonTargets.ContainsKey(Hint.Material)) return Tip(Hint.Basic,"筛选基础材料","左边是自己的仓库，右边是商店。点击商店上方的基础材料筛选。若结果为空，清除其他筛选或等待补货。");
            return Tip(lessonTargets.ContainsKey(Hint.Needed)?Hint.Needed:Hint.Material,"选择要买的原料","点击一格基础材料，查看库存和报价。可以只买一份，也可以为军需多备一些。");
        }
        var worker=blacksmithWorkshop.Artisan;
        var contract=fealty.Find(0);
        var line=a.supplied ? null : LessonSupply();
        bool train=(a.supplied || contract?.Delivered>0 || lessonShortages.Count==0 || Today>a.boughtDay+1) &&
            ArtisanGrowth.Level(worker.productionExperience)>=2 && ArtisanGrowth.Points(worker)>0 && !LessonTrained;
        var queue=blacksmithWorkshop.GetQueue(Bench.Forging);
        bool queued=queue.Count>0;
        bool blocked=queued && queue[0].Progress>=1;
        bool handIn=contract!=null && contract.orders.Any(l=>
        {
            if(l.Left<=0) return false;
            int stock=LessonStockFor(l);
            return stock>0 && (stock>=l.Left || stock>=10 || Today>=contract.deadline || blocked || !inventory.HasFreeSlot);
        });
        if(!a.supplied && contract!=null && line!=null && (!station || !queued) && !train && activeBuildingIndex!=2 && !handIn &&
            GuideLessonMaterials(station,capacity,contract,line)) return true;
        if(station && (!smith || train)) return Back(train?"工匠已经升级，可以加点。":"接下来需要锻造装备。");
        if(train)
            return blacksmithInterfaceOpen ? Tip(Hint.Artisan,"工匠升级了","点左上角工匠头像。旁边的感叹号表示还有技能点可以使用。")
                :Home("工匠已经升级，先为工匠学习一项技能。");
        if(!a.supplied && contract!=null && (line==null || activeBuildingIndex==2 || handIn))
        {
            if(station) return Back("这一批已经备好，去领主大厅分批交货，腾出仓库位置。");
            if(activeBuildingIndex!=2) return Tip(Hint.Hall,"前往领主大厅","点击左侧领主大厅交付军需。允许分批交货，记得在本期最后一回合结束前交齐。");
            if(lordPage!=1) return Tip(Hint.Contracts,"查看生效契约","点击上方第二项契约，在左侧已生效契约中找到平民契约。");
            if(charterPage!=0 || shortSelection!=null || viewingBenefits) return Tip(Hint.Pact,"选择平民契约","点击左栏的平民契约，查看本期军需和交付期限。");
            if(lessonTargets.ContainsKey(Hint.Supply)) return Tip(Hint.Supply,"按品类交付军需","逐行点击交付。按钮显示实际可交件数，品质上限会保护高品质装备。两类都交齐才算履行本期义务。");
        }
        if(blocked && !station)
            return Tip(Hint.Market,"先腾出仓库位置","有成品在等候入库。去交易区出售不需要的存货，或在背包整理物品，再回到锻造工位收取成品。");
        if(!blacksmithInterfaceOpen) return Home("可以分批制造和交货。自制的同阶同类装备都可以交付。");
        var plan=line?.Definition??EquipmentRegistry.Find(Sword);
        int need=line==null ? 1 : line.Left-LessonStockFor(line);
        string goal=line==null ? "继续制作装备积攒升级经验。" :
            $"第 {contract.deadline} 回合结束前，需再备 {need} 件{plan.category}。已交 {contract.Delivered}/{contract.Target} 件。";
        if(!station) return capacity<=0 ? End(goal+" 今日产能已用完。") : Tip(Hint.Forge,"准备契约军需",goal+" 点锻造，先做"+plan.displayName+"。");
        var forge=blacksmithWorkshop;
        if(forge.GetQueue(Bench.Forging).Any(j=>j.blueprintId==plan.id)) return QueueLesson(Bench.Forging);
        if(capacity<=0) return Back("今天的锻造产能已用完，明天再继续。");
        if(selectedForgePlan!=plan.id)
            return Tip(lessonTargets.ContainsKey(Hint.Card)?Hint.Card:lessonTargets.ContainsKey(Hint.Filter)?Hint.Filter:Hint.Manufacture,"选择"+plan.displayName,goal+" 如果没看到图纸，清除过滤条件。");
        if((GetBlacksmithMaterialQualityMask(plan.id)&ItemQualityRules.Bit(ItemQuality.Normal))==0)
            return Tip(Hint.Normal,"使用普通材料",goal+" 点亮第一枚图标，允许使用普通库存。");
        if(forge.OptionsFor(plan.id).precise || blacksmithPreferHighQualityMaterials.Contains(plan.id))
            return Tip(forge.OptionsFor(plan.id).precise?Hint.Precise:Hint.High,"节省优质原料","本期军需不限品质。可以关闭精密制造和优先高级，用普通原料备货。");
        if(!lessonTargets.ContainsKey(Hint.Make)) return Back("核对卡牌下方的原料与库存，缺料时可以到交易区购买。");
        return Tip(need>=10?Hint.Ten:need>=5?Hint.Five:Hint.Make,"批量制造"+plan.displayName,goal+" 用 +10、+5 或 +1 安排生产。产能耗尽时可结束回合，明天继续。");
    }

    private bool QueueLesson(Bench bench)
    {
        if(blacksmithWorkshop.GetQueue(bench).FirstOrDefault()?.Progress>=1)
            return Tip(Hint.Close,"成品等待入库","仓库空间不足。先交付已备好的军需或整理背包，腾出位置后即可入库。");
        if(blacksmithWorkshop.AvailableCapacity(bench)>0 && blacksmithWorkshop.NeedsStart(bench)) return Tip(Hint.Start,"启动生产","上一回合留下的订单需要点击执行。可在队列右侧开启跨回合自动执行。");
        if(blacksmithWorkshop.AvailableCapacity(bench)<=0) return Tip(Hint.Close,"今日产能已用完","关闭工艺界面，进入下一回合，再点击执行继续生产。");
        return Tip(Hint.Capacity,"等待工匠完工"+(ShopChapter==2?$"    {apprentice.swords} / 5":""),
            "绿色圆环表示当前进度，数字是队列件数。产能会随生产扣除，成品自动收入左下角的背包。");
    }
}
