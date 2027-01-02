using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private bool rawCutOpen;
    private InventoryItem selectedRaw;
    private Vector2 cutScroll;
    private StoneChange[] cutResults;
    private string lostStone;
    private GemFinish gemFinish=GemFinish.打磨;
    private Texture2D stonecraftModes;

    private void StoneModeIcon(Rect icon,int index,bool raw)
    {
        stonecraftModes??=Resources.Load<Texture2D>("UI/StonecraftModes");
        float edge=index==2?1010:index*512;
        float end=index==1?1010:(index+1)*512;
        var uv=new Rect(edge/1536f,raw ? .5f : 0,(end-edge)/1536f,.5f);
        GUI.DrawTextureWithTexCoords(icon,stonecraftModes,uv);
    }

    private void StoneOptions(Rect row,bool raw)
    {
        float side=Mathf.Min(row.height-20,(row.width-12)/3,62);
        for(int i=0;i<3;i++)
        {
            var mode=(StoneCut)i;
            var finish=(GemFinish)(i+1);
            bool active=!raw && gemFinish==finish;
            Rect cell=BatchCell(row,i);
            bool hover=GUI.enabled && cell.Contains(Event.current.mousePosition);
            var icon=AtCenter(new Vector2(cell.center.x,cell.y+side*.5f),side,side);
            if(hover) craftTip=raw ? RawGemRules.CutHint(mode,selectedCraftsman) : GemCraftingSystem.FinishHint(finish,selectedCraftsman);
            if(Event.current.type==EventType.Repaint)
            {
                var tint=GUI.color;
                if(active||hover) partySkin.Glow(icon.center,side*1.52f,active?PartySkin.Teal:new Color(1,.74f,.28f));
                if(!active&&!hover) GUI.color*=new Color(.95f,.94f,.92f,.92f);
                StoneModeIcon(icon,i,raw);
                GUI.color=tint;
                if(active) PartySkin.CheckMark(AtCenter(new Vector2(icon.xMax-6,icon.yMax-7),32,32));
            }
            GUI.Label(new Rect(cell.x,icon.yMax,cell.width,21),raw?mode.ToString():finish.ToString(),partySkin.center);
            if(GUI.Button(cell,GUIContent.none,GUIStyle.none))
            {
                if(raw)
                {
                    if(blacksmithWorkshop.TryEnqueueCut(selectedRaw,mode,inventory,out blacksmithNotice))
                        cutResults=null;
                }
                else gemFinish=finish;
            }
        }
    }

    private void DrawStoneCutting(Rect list,Rect detail)
    {
        if(!WorkshopCards.Desk){partySkin.Panel(list,true);partySkin.Panel(detail,true);}
        var stock=inventory.GetItems().FindAll(i=>i.item?.type==ItemType.RawGem && i.item.rawGemAttributes!=null && i.quantity==1);
        var pending=selectedRaw==null ? null : blacksmithWorkshop.GetQueue(BlacksmithFunction.Processing)
            .FirstOrDefault(j=>j.CutStone==selectedRaw);
        var current=pending!=null || stock.Contains(selectedRaw) ? selectedRaw :
            lostStone!=null ? null : stock.Find(i=>i.item.StonePoints>0)??stock.FirstOrDefault();
        current=WorkshopGrid(PartySkin.Inset(list,1),stock,ref cutScroll,i=>i==current,
            "背包中没有原石",side:-1,onDesk:WorkshopCards.Desk)??current;
        if(current!=selectedRaw) {selectedRaw=current;pending=null;cutResults=null;lostStone=null;blacksmithNotice=null;}
        if(current==null) {EmptyDetail(detail,lostStone??"请选择原石");return;}

        var box=PartySkin.Inset(detail,14);
        var stone=current.item;
        var frame=DetailFrame(box);
        bool hover=GUI.enabled && frame.Contains(Event.current.mousePosition);
        StockLedger.Slot(frame,hover:hover);
        inventory.DrawStockItem(partySkin,frame,current,caption:false,showKind:false);
        if(hover) workshopHover=current;
        DetailIdentity(box,stone.displayName,$"{stone.rank}阶原石    ·    强化点 {stone.StonePoints} / {RawGemRules.MaxStonePoints}",0);
        var options=new Rect(box.x,box.yMax-87,box.width,84);
        float top=box.y+DetailHeight+3;
        var stats=new Rect(box.x,top,box.width,36);
        DrawGemStats(stats,stone);
        if(cutResults!=null)
        {
            for(int i=0;i<3;i++)
            {
                var change=cutResults[i];
                Rect cell=BatchCell(new Rect(box.x,stats.yMax,box.width,22),i);
                GUI.Label(cell,change.result.ToString(),partySkin.center);
                var color=change.delta<0 ? new Color(1f,.43f,.31f) : new Color(.50f,1f,.56f);
                partySkin.OutlinedValue(new Vector2(cell.center.x,cell.yMax+10),17,change.delta.ToString("+0;-0;0"),color);
            }
        }
        else
        {
            string hint=pending!=null ? $"{pending.ProcessingLabel} · {(pending.scheduled ? pending.ProgressLabel : "已加入队列")}" :
                stone.StonePoints<=0 ? "强化点已用完" : "点击切割方式入队 · 消耗 1 强化点";
            GUI.Label(new Rect(box.x,stats.yMax,box.width,options.y-stats.yMax),hint,partySkin.center);
        }
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && pending==null && stone.StonePoints>0;
        StoneOptions(options,true);
        GUI.enabled=enabled;
    }

    private GemDefinition gemPicker;
    private GemPick gemPick;
    private List<InventoryItem> chosenStones;
    private int stoneSlot;
    private bool autoPickStones;
    private Vector2 stoneScroll;

    private EquipmentItem gemDialogGear;
    private string gemSocketReference;
    private InventoryItem gemDraft;
    private Vector2 gemChoiceScroll;
    private GemMaterialRequirement[] stoneSlots;
    private bool GemDialogOpen=>gemPicker!=null || gemDialogGear!=null;

    private void ResetGemTarget()
    {
        socketTarget=null;
        socketGem=null;
        CloseGemDialog();
    }

    private void CloseGemDialog()
    {
        gemDialogGear=null;
        gemDraft=null;
        gemPicker=null;
        chosenStones=null;
        stoneSlots=null;
    }

    private void OpenGemPicker(GemDefinition gem)
    {
        stoneSlot=0;
        stoneScroll=Vector2.zero;
        blacksmithNotice=null;
        gemPicker=gem;
        stoneSlots=gem.materialRequirements.SelectMany(part=>Enumerable.Repeat(part,part.amount)).ToArray();
        autoPickStones=false;
        chosenStones=new List<InventoryItem>(new InventoryItem[stoneSlots.Length]);
    }

    private void FocusEmptyStone()
    {
        int next=chosenStones.IndexOf(null);
        if(next<0) return;
        if(stoneSlots[next].definitionId!=stoneSlots[stoneSlot].definitionId) stoneScroll=Vector2.zero;
        stoneSlot=next;
    }

    private void RefillStones()
    {
        inventory.SelectGemMaterials(gemPicker,gemPick,null,out chosenStones,showMissing:true);
    }

    private void DrawGemDialog(Rect screen)
    {
        if(gemDialogGear!=null) DrawSocketPicker(AtCenter(screen.center,1000,619));
        else DrawGemPicker(AtCenter(screen.center,1160,stoneSlots.Length<=3 ? 610 : 777));
    }

    private void DrawSocketPicker(Rect area)
    {
        var gear=gemDialogGear;
        DrawTray(area,TrayArt.Gems,88,113);
        var box=PartySkin.Inset(area,34);
        if(CloseWorkshopDialog(new Rect(area.xMax-75,area.y+25,44,44))) {CloseGemDialog();return;}
        GUI.Label(new Rect(box.x+5,box.y-2,box.width-254,35),"选择宝石    ·    "+WorkshopName(gear),partySkin.heading);
        GUI.Label(new Rect(box.xMax-220,box.y-2,152,35),$"宝石凹槽  {gear.SocketLevel} 级",partySkin.section);
        var view=Rect.MinMaxRect(box.x,area.y+102,box.xMax,area.yMax-127);
        var stock=inventory.GetItems().FindAll(i=>GemCraftingSystem.CanSocketGem(gear,i,out _));
        var clicked=DrawGemStock(view,stock,ref gemChoiceScroll,i=>i==gemDraft,"暂无适合此凹槽的宝石。");
        if(clicked!=null) gemDraft=clicked;
        if(gemDraft!=null)
        {
            GUI.Label(new Rect(box.x,box.yMax-48,195,44),gemDraft.displayName,partySkin.heading);
            DrawGemStats(new Rect(box.x+203,box.yMax-46,286,38),gemDraft.item);
        }
        else GUI.Label(new Rect(box.x,box.yMax-48,490,44),"从上方挑选要镶嵌的宝石",partySkin.body);
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && gemDraft!=null && stock.Contains(gemDraft);
        if(OrderButton(new Rect(box.xMax-200,box.yMax-55,200,53),OrderArt.Confirm,"确认选中的宝石",0,"确认选择"))
        {
            socketGem=gemDraft;
            CloseGemDialog();
        }
        GUI.enabled=enabled;
    }

    private void GemStatIcon(Rect icon,int index)
    {
        DrawInlay(icon,3+index);
        if(GUI.enabled && icon.Contains(Event.current.mousePosition)) craftTip=GemCutRisk.AttributeName(index);
    }

    private void DrawGemStats(Rect area,GameItem item,GemMix mix=null,bool onLeather=false)
    {
        bool compact=area.width<210;
        float pitch=area.width/3;
        float side=compact ? 20 : 31;
        for(int i=0;i<3;i++)
        {
            int value=mix!=null ? mix.values[i] : GemMix.Value(item,i);
            string text=value.ToString();
            // 固定预留三位数宽度，切换宝石时图标不随数值移动。
            float inset=compact || mix!=null ? 0 : Mathf.Max(0,(pitch-side-42)*.5f);
            var icon=new Rect(area.x+i*pitch+inset,area.center.y-side*.5f,side,side);
            GemStatIcon(icon,i);
            var label=new Rect(icon.xMax,area.y,pitch-side-inset,area.height);
            if(onLeather) WoodLabel(label,text,partySkin.small,true);
            else GUI.Label(label,text,compact ? partySkin.small : partySkin.section);
        }
    }

    private bool DrawStoneCell(Rect cell,InventoryItem entry,bool selected,bool inside,GemMaterialRequirement requirement=null)
    {
        const float size=InventorySystem.SlotGrid.ItemSide;
        var art=new Rect(cell.center.x-size/2,cell.y,size,size);
        bool hover=inside && cell.Contains(Event.current.mousePosition);
        bool socket=requirement!=null;
        if(entry==null)
        {
            StockLedger.Slot(art,hover:hover,empty:true);
            float side=hover?58:54;
            DrawInlay(AtCenter(art.center,side,side),6);
            if(selected) StockLedger.Focus(art);
            var name=new Rect(cell.x,art.yMax,cell.width,InventorySystem.SlotGrid.CaptionHeight);
            partySkin.ItemCaption(name,requirement.displayName,WorkshopCards.Desk);
        }
        else
        {
            var itemCell=new Rect(art.x,art.y,size,size+InventorySystem.SlotGrid.CaptionHeight);
            inventory.DrawStockSlot(partySkin,itemCell,entry,hover,selected,dark:WorkshopCards.Desk,showKind:false);
            if(hover) workshopHover=entry;
        }
        if(selected && !socket) PartySkin.SelectionMark(art);
        var stats=new Rect(cell.center.x-72,art.yMax+24,144,24);
        if(entry!=null) DrawGemStats(stats,entry.item,onLeather:WorkshopCards.Desk);
        else if(selected) WoodLabel(stats,"从右侧选择",partySkin.center,true,true);
        return GUI.Button(cell,GUIContent.none,GUIStyle.none);
    }

    private InventoryItem DrawGemStock(Rect panel,List<InventoryItem> stock,ref Vector2 scroll,
        Func<InventoryItem,bool> selected,string empty)
    {
        var view=PartySkin.Inset(panel,5);
        if(!WorkshopCards.Desk)
        {
            partySkin.Panel(panel,true);
            partySkin.StockPainting(view,.26f,side:1);
        }
        if(stock.Count==0)
        {
            if(WorkshopCards.Desk) GUI.Label(view,empty,WorkshopCards.Notice);
            else partySkin.Empty(view,empty);
            scroll=Vector2.zero;
            return null;
        }
        int columns=Mathf.Max(1,Mathf.FloorToInt((view.width-18)/144));
        int rows=(stock.Count+columns-1)/columns;
        const float pitch=InventorySystem.SlotGrid.RowPitch+30;
        bool overflow=rows*pitch+6>view.height;
        var content=new Rect(0,0,view.width-(overflow?18:0),Mathf.Max(view.height,rows*pitch+6));
        float width=content.width/columns;
        bool inside=GUI.enabled && view.Contains(Event.current.mousePosition);
        scroll.y=Mathf.Clamp(scroll.y,0,content.height-view.height);
        InventoryItem clicked=null;
        scroll=GUI.BeginScrollView(view,scroll,content);
        for(int i=0;i<stock.Count;i++)
        {
            var cell=new Rect(i%columns*width,7+i/columns*pitch,width,pitch-5);
            if(cell.yMax<scroll.y || cell.y>=scroll.y+view.height) continue;
            if(DrawStoneCell(cell,stock[i],selected(stock[i]),inside)) clicked=stock[i];
        }
        GUI.EndScrollView();
        return clicked;
    }

    private string GemPreview(GemDefinition recipe,IReadOnlyList<InventoryItem> manual)
    {
        var plan=blacksmithWorkshop.GemPlan(recipe.rank);
        var skills=blacksmithWorkshop.StationSkills(BlacksmithFunction.Processing);
        if(!inventory.SelectGemMaterials(recipe,gemPick,manual,out var selected) ||
            !GemCraftingSystem.Preview(recipe,selected,skills,plan,out var mix))
            return "原料不足或已移动，请重新选料";
        return $"{plan.main} · 损耗前\n"+mix.Description+"\n"+GemCraftingSystem.FinishHint(gemFinish,selectedCraftsman);
    }

    private void DrawGemPicker(Rect area)
    {
        float divider=area.x+area.width*.547f;
        float top=area.y+312,foot=area.yMax-109;
        DrawGemDesk(area,divider,top,foot,area.y+127);
        var left=Rect.MinMaxRect(area.x+41,area.y+40,divider-28,area.yMax-33);
        var right=Rect.MinMaxRect(divider+27,area.y+40,area.xMax-38,area.yMax-39);
        var recipe=gemPicker;
        var shop=blacksmithWorkshop;
        var target=new Rect(left.x,left.y,132,132);
        DrawWorkshopResource(target,recipe.id);
        if(target.Contains(Event.current.mousePosition))
            craftTip=recipe.ability.Describe()+(chosenStones.Contains(null)?"":"\n"+GemPreview(recipe,chosenStones));
        float x=target.xMax+14,y=left.y,w=left.xMax-x;
        GUI.Label(new Rect(x,y+4,w-106,36),recipe.displayName+"  ·  合成选料",partySkin.heading);
        CapacityCost(new Rect(left.xMax-105,y+6,105,30),shop.GetGemBlueprintDurationSeconds(recipe,inventory),partySkin.section);
        var plan=shop.GemPlan(recipe.rank);
        if(!chosenStones.Contains(null) && GemCraftingSystem.Preview(recipe,chosenStones,
            shop.StationSkills(BlacksmithFunction.Processing),plan,out var mix))
        {
            var stats=new Rect(x,y+44,w,38);
            DrawGemStats(stats,null,mix);
            for(int i=0;i<3;i++)
            {
                var loss=new Rect(x+i*w/3,y+85,w/3,28);
                GUI.Label(loss,mix.protectedIndex==i ? "免损" : $"损耗 {mix.Chance(i):0.##}%",partySkin.body);
                if(loss.Contains(Event.current.mousePosition)) craftTip=mix.Description;
            }
        }
        else GUI.Label(new Rect(x,y+48,w,60),"选齐原料后可预览属性和损耗。\n也可点击下方偏好自动选料。",partySkin.body);
        var skill=recipe.ability.DescriptionParts();
        GUI.Label(new Rect(left.x+2,y+128,left.width-4,29),"宝石技能  ·  "+recipe.ability.art+"    "+skill.condition,partySkin.section);
        var effect=new Rect(left.x+2,y+156,left.width-4,55);
        GUI.Label(effect,skill.bonus,partySkin.body);
        if(effect.Contains(Event.current.mousePosition)) craftTip=recipe.ability.Describe()+"\n"+recipe.ability.ScalingLabel;
        var modes=(GemPick[])Enum.GetValues(typeof(GemPick));
        float col=left.width/modes.Length;
        for(int i=0;i<modes.Length;i++)
        {
            var button=new Rect(left.x+i*col,left.y+218,col-5,40);
            bool active=autoPickStones && gemPick==modes[i];
            bool click=WorkshopChoice(button,i<3 ? modes[i].ToString() : "",active);
            if(i>=3)
            {
                GemStatIcon(AtCenter(button.center,32,32),i-3);
                if(button.Contains(Event.current.mousePosition)) craftTip="优先选择"+GemCutRisk.AttributeName(i-3)+"最高的原料";
            }
            if(click)
            {
                gemPick=modes[i];
                blacksmithNotice=null;
                autoPickStones=true;
                RefillStones();
                FocusEmptyStone();
            }
        }
        float columns=Mathf.Min(3,stoneSlots.Length);
        for(int i=0;i<stoneSlots.Length;i++)
        {
            float pitch=left.width/columns;
            float step=(foot-top)/Mathf.Ceil(stoneSlots.Length/3f);
            var cell=AtCenter(new Vector2(left.x+(i%3+.5f)*pitch,top+(i/3+.5f)*step),154,InventorySystem.SlotGrid.RowPitch+22);
            if(DrawStoneCell(cell,chosenStones[i],i==stoneSlot,true,stoneSlots[i]))
            {
                if(chosenStones[i]!=null)
                {
                    chosenStones[i]=null;
                    autoPickStones=false;
                }
                stoneSlot=i;
                stoneScroll=Vector2.zero;
            }
        }
        var current=stoneSlots[stoneSlot];
        GUI.Label(new Rect(right.x+8,right.y+2,right.width-120,37),current.label+"    ·    库存",partySkin.heading);
        if(CloseWorkshopDialog(new Rect(right.xMax-47,right.y,44,44))) {CloseGemDialog();return;}
        GUI.Label(new Rect(right.x+8,right.y+45,right.width-14,26),"点击库存放入原料，再点已选原料可取下。",partySkin.body);
        var view=Rect.MinMaxRect(right.x,right.y+99,right.xMax,right.yMax);
        var stock=inventory.GetItems().FindAll(e=>e.item?.definitionId==current.definitionId && e.quantity==1 && GemMix.Valid(e.item));
        var replacement=DrawGemStock(view,stock,ref stoneScroll,chosenStones.Contains,"仓库中没有这种原料。");
        if(replacement!=null)
        {
            autoPickStones=false;
            int used=chosenStones.IndexOf(replacement);
            if(used>=0)
            {
                chosenStones[used]=null;
                stoneSlot=used;
            }
            else
            {
                chosenStones[stoneSlot]=replacement;
                FocusEmptyStone();
            }
            blacksmithNotice=null;
        }
        bool can=shop.CanEnqueueGemBlueprint(recipe,inventory,out int count,out var reason);
        float bottom=left.yMax;
        var options=new Rect(left.x,bottom-71,222,68);
        StoneOptions(options,false);
        var info=new Rect(options.xMax+7,bottom-68,left.xMax-options.xMax-99,30);
        GUI.Label(info,can ? $"可合成 {count} 件" : reason,partySkin.center);
        info.y+=27;
        GUI.Label(info,$"{GemCutRisk.AttributeName((int)gemFinish-1)} · {GemCraftingSystem.FinishPercent(selectedCraftsman)}%  +{GemCraftingSystem.FinishMin}～{GemCraftingSystem.FinishMax}",partySkin.center);
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && can && !chosenStones.Contains(null);
        if(OrderButton(new Rect(left.xMax-90,bottom-67,90,56),OrderArt.Cut,"按当前选料合成一件\n"+GemCraftingSystem.FinishHint(gemFinish,selectedCraftsman))) QueuePickedGem();
        GUI.enabled=enabled;
    }

    private bool QueuePickedGem()
    {
        if(gemPicker==null || chosenStones.Contains(null) ||
            !blacksmithWorkshop.TryEnqueueGemBlueprint(gemPicker,inventory,out blacksmithNotice,1,gemPick,chosenStones,gemFinish)) return false;
        // 只有主动选择过偏好时，下一单才从剩余库存重新配料。
        if(autoPickStones) RefillStones();
        else chosenStones=new List<InventoryItem>(new InventoryItem[stoneSlots.Length]);
        FocusEmptyStone();
        return true;
    }
}
