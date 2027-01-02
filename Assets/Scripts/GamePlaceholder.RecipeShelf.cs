using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private HashSet<string> favoritePlans = new(), watchedPlans = new(), watchedRefinements = new();
    // 只冻结筛选用的收藏集合。星标、存档和库存数值仍即时更新。
    private HashSet<string> shelfFavorites;
    private readonly HashSet<string> demand = new();
    private readonly Dictionary<string,int> taskPlans = new(), recipeStock = new(), gemRequests = new();
    private bool taskFilter, recentFilter = true;
    private bool TaskFilterActive => taskFilter && !Teaching;
    private List<string> recentBlueprints = new(), recentEnchantments = new();
    private static void RememberUse(List<string> entries,string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        entries.Remove(id);
        entries.Insert(0,id);
        if (entries.Count>12) entries.RemoveAt(12);
    }

    private void PrioritizeEnchantment(BlacksmithJob job)
    {
        if (job.processingOption!=EquipmentProcessingOption.Enchant || job.equipment==null) return;
        RememberUse(recentEnchantments,job.equipment.instanceId);
        if (selectedBlacksmithFunction!=(int)BlacksmithFunction.Enchanting || !IsEnchantMode(BlacksmithFunction.Enchanting)) return;
        selectedBlacksmithEquipmentItemId=null;
        blacksmithEnchantEquipmentScroll=Vector2.zero;
    }

    private int demandFrame=-1;

    // 在一次 IMGUI 帧内共享同一批未交齐需求。接单、交付、放弃和读档后重新从订单计算。
    private void RefreshTaskDemand()
    {
        taskPlans.Clear();
        gemRequests.Clear();
        void Include(EquipmentDefinition d,int remaining)
        {
            if (d==null || remaining<=0) return;
            taskPlans.TryGetValue(d.id,out int prior);
            taskPlans[d.id]=prior+remaining;
        }
        void Orders(Fealty.Contract contract)
        {
            if (contract==null) return;
            foreach(var line in contract.orders)
            {
                if(line.delivered>=line.required || line.Definition is not EquipmentDefinition target) continue;
                if(line.exact) Include(target,line.Left);
                else foreach(var gear in EquipmentRegistry.Definitions)
                    if(gear.rank==target.rank && gear.category==target.category) Include(gear,line.Left);
            }
        }
        if(fealty?.career!=null)
        {
            foreach(var contract in fealty.Contracts) Orders(contract);
            foreach(var job in fealty.temporary.active) Orders(job.delivery);
        }
        if(visitors!=null) foreach(var visitor in visitors.accepted)
            foreach(var line in visitor.lines)
            {
                if(line.Left<=0) continue;
                if(line.Gear is EquipmentDefinition gear) Include(gear,line.Left);
                else if(GemRegistry.Find(line.id)!=null)
                {
                    gemRequests.TryGetValue(line.id,out int prior);
                    gemRequests[line.id]=prior+line.Left;
                }
            }
        if(guilds!=null) foreach(var office in guilds.offices)
            foreach(var order in office.board)
            {
                if(!order.accepted || order.Completed || order.end<=guilds.day || !order.RequiresForge) continue;
                foreach(var gear in EquipmentRegistry.Definitions)
                {
                    if(gear.rank<order.minRank || !order.MatchesRecipe(gear.id)) continue;
                    order.groups.TryGetValue(gear.id,out int done);
                    Include(gear,order.goal switch {
                        GuildGoal.Variety=>order.spec.pieces-done,
                        GuildGoal.Repeat=>order.target-done,
                        GuildGoal.Crafts=>order.groups.ContainsKey(gear.category)?0:1,
                        _=>order.target-order.done
                    });
                }
            }
        if(missionManager!=null) foreach(var mission in missionManager.Accepted)
        {
            if(mission.commission is LordCommission order && !mission.IsComplete)
            {
                foreach(var n in order.needs)
                {
                    if(n.Left<=0)continue;
                    if(n.AnyGear)
                    {
                        foreach(var recipe in EquipmentRegistry.Definitions)
                            if(recipe.rank==n.rank) Include(recipe,n.Due);
                    }
                    else if(n.goal==LordGoal.装备)Include(EquipmentRegistry.Find(n.id),n.Due);
                }
                continue;
            }
            if(!mission.IsDelivery || mission.submittedQuantity>=mission.requestedQuantity) continue;
            int left=mission.requestedQuantity-mission.submittedQuantity;
            if(mission.type==MissionType.CraftOrder) Include(EquipmentRegistry.Find(mission.recipeId),left);
            else foreach(var gear in EquipmentRegistry.Definitions)
                if(gear.type==mission.equipmentType && gear.rank==mission.requestedRank &&
                    (string.IsNullOrWhiteSpace(mission.equipmentCategory) || gear.category==mission.equipmentCategory)) Include(gear,left);
        }
    }

    private string workshopCategory, craftTip;
    private bool favoritesOnly, suppliesOnly, sortByStock;
    private int lastWorkshop = -1;

    private static IReadOnlyList<EquipmentRefinementRequirement> RefinementSupplies(EquipmentDefinition gear) =>
        EquipmentRefinementRules.GetRequirements(gear.category, gear.type, gear.rank);

    private void ToggleRecipeWatch(HashSet<string> plans, string id)
    {
        if (!plans.Add(id)) plans.Remove(id);
        RefreshDemand();
    }

    private void RefreshDemand()
    {
        demand.Clear();
        foreach (var id in watchedPlans)
        {
            if (EquipmentRegistry.Find(id) is EquipmentDefinition d)
                foreach (var p in d.materialRequirements) demand.Add(p.id);
            else if (GemRegistry.Find(id) is GemDefinition g)
                foreach (var p in g.materialRequirements) demand.Add(p.definitionId);
        }
        foreach (var id in watchedRefinements)
            if (EquipmentRegistry.Find(id) is EquipmentDefinition gear)
                foreach (var part in RefinementSupplies(gear)) demand.Add(part.ItemId);
    }
    private bool TrackedSite(GatheringLocationDefinition site)
    {
        if (site == null || demand.Count == 0) return false;
        foreach (string id in demand)
            if (ItemRegistry.Find(id) is ItemDefinition def && GatheringLocationSystem.Supplies(site,def)) return true;
        return false;
    }
    private void DemandMark(Rect area, string id)
    {
        if (Event.current.type!=EventType.Repaint || id==null) return;
        if(!demand.Contains(id)) return;
        float size=Mathf.Clamp(Mathf.Min(area.width,area.height)*.45f,14,19);
        var r=new Rect(area.x,area.y,size,size);
        bool refinement=ItemRegistry.Find(id)?.type==ItemType.ProcessingSupply;
        if (refinement) DrawBenchIcon(r,BlacksmithFunction.Processing);
        else DrawPin(r);
        if (r.Contains(Event.current.mousePosition))
            craftTip=refinement ? "已追踪的装备精锻需要此加工品" : "已追踪的图纸需要此材料";
    }
    private void DrawPin(Rect r) => BenchGlyph(r,9);

    private const float ForgeIconSide=30;

    private static float RecipeMarkSize(Rect card) => Mathf.Clamp(Mathf.Round(card.width*.14f),22,ForgeIconSide);

    // 返回名称两侧需要预留的等宽区域，装备比宝石多一个精锻材料标记。
    private float RecipeMarks(Rect card,string id,string ribbonText=null,bool inWorkshop=false)
    {
        bool banner=ribbonText!=null;
        bool gearPlan=EquipmentRegistry.Find(id)!=null;
        float size=banner ? Mathf.Clamp(card.width*(ribbonText.Length>=6 ? .124f : .14f),16,28) : RecipeMarkSize(card);
        float y=banner ? card.center.y-size*.5f+1 : card.y+Mathf.Min(5,(card.height-size)*.5f);
        float markWidth=gearPlan?size*2+1:size;
        float reserve=banner ? Mathf.Min(card.width*.5f-markWidth-6,ribbonText.Length*8.3f+5) : 0;
        var fav=new Rect(banner ? card.center.x-reserve-size : card.x+6,y,size,size);
        var pin=new Rect(banner ? card.center.x+reserve+markWidth-size : card.xMax-size-7,y,size,size);
        if(RecipeSwitch(fav,8,favoritePlans.Contains(id),"收藏图纸 · 在工坊中优先显示",onRibbon:banner))
        {
            if(inWorkshop) shelfFavorites??=new HashSet<string>(favoritePlans);
            if (!favoritePlans.Add(id)) favoritePlans.Remove(id);
        }
        if(RecipeSwitch(pin,9,watchedPlans.Contains(id),"显示材料 · 在库存、货架和采集点标记所需材料",onRibbon:banner))
            ToggleRecipeWatch(watchedPlans,id);
        if(EquipmentRegistry.Find(id) is not EquipmentDefinition gear)
            return banner ? card.width*.5f-reserve+2 : card.xMax-pin.x;
        var wheel=new Rect(pin.x-size-(banner?1:3),pin.y,size,size);
        string tip="显示加工品 · 精锻所需";
        if (GUI.enabled && wheel.Contains(Event.current.mousePosition))
            foreach (var part in RefinementSupplies(gear))
                tip+=$"\n{part.level}级 {part.DisplayName}    库存 {inventory.GetConsumableQuantity(part.ItemId)}";
        if (IconToggle(wheel,watchedRefinements.Contains(id),tip,r=>DrawBenchIcon(r,BlacksmithFunction.Processing),onRibbon:banner))
            ToggleRecipeWatch(watchedRefinements,id);
        return banner ? card.width*.5f-reserve+2 : card.xMax-wheel.x;
    }
    private bool Mini(Rect r,string symbol,bool selected,string description)
    {
        bool hover=r.Contains(Event.current.mousePosition);
        partySkin.Tile(r,selected,hover);
        if (selected) PartySkin.Fill(new Rect(r.x+2,r.yMax-3,r.width-4,3),PartySkin.Gold,1);
        if (symbol.Length>0) GUI.Label(r,symbol,selected?partySkin.onJade:partySkin.strong);
        if (hover) craftTip=description+(selected?"（已开启）":"");
        return GUI.Button(r,GUIContent.none,GUIStyle.none);
    }
    private GUIStyle recipeTipStyle;
    private readonly GameUi.HoverTimer iconHoverTimer=new();
    private void DrawRecipeTip()
    {
        if (Event.current.type!=EventType.Repaint || gameSettingsOpen) return;
        if(ItemKinds.HoveredType!=null) craftTip=ItemKinds.HoveredType;
        if(string.IsNullOrEmpty(craftTip))
        {
            if(workshopHover!=null) inventory.DrawTooltip(workshopHover);
            return;
        }
        if(!iconHoverTimer.Ready(craftTip)) return;
        recipeTipStyle ??= PartySkin.Label(15,PartySkin.Ink,false,false,true);
        recipeTipStyle.richText = true;
        PartySkin.Tint(recipeTipStyle,PartySkin.Ink);
        string tip=craftTip.Trim();
        int split=tip.IndexOf('\n');
        bool heading=split>0 && split<24 && !tip.Substring(0,split).Contains("<");
        string title=heading ? tip.Substring(0,split).Trim() : "";
        var text=new GUIContent(heading ? tip.Substring(split+1).Trim() : tip);
        float min=heading ? Mathf.Max(206,partySkin.onJade.CalcSize(new GUIContent(title)).x+40) : 112;
        float w=Mathf.Clamp(recipeTipStyle.CalcSize(text).x+40,min,432);
        float top=heading?40:10;
        float h=Mathf.Min(GameUi.Height-20,Mathf.Ceil(recipeTipStyle.CalcHeight(text,w-36))+top+11);
        Rect r=PartySkin.HoverBounds(w,h);
        partySkin.HoverPaper(r,heading);
        if(heading) GUI.Label(new Rect(r.x+12,r.y+4,w-24,28),title,partySkin.onJade);
        GUI.Label(new Rect(r.x+21,r.y+top,w-36,h-top-10),text,recipeTipStyle);
    }

    private void BeginWorkshopFilter(int key)
    {
        if(key==lastWorkshop && !Teaching) return;
        lastWorkshop=key;
        workshopCategory=null;
        if(Teaching) favoritesOnly=suppliesOnly=sortByStock=false;
    }

    // 图标旁始终显示当前类型，长按或悬停前就能辨认当前筛选。
    private void ShowFilterName(Rect area,string name)
    {
        GUI.Label(new Rect(area.xMax-102,area.y,32,area.height),"类型",partySkin.hint);
        GUI.Label(new Rect(area.xMax-70,area.y,70,area.height),name,partySkin.section);
    }

    private bool BagCategoryButton(Rect hit,InventoryCategory category,bool active)
    {
        void Draw(Rect r)
        {
            switch(category)
            {
                case InventoryCategory.All: RosterGlyph(r,RosterIcon.All); break;
                case InventoryCategory.Equipment: HallGlyph(r,Seal.Equipment); break;
                case InventoryCategory.Materials: HallGlyph(r,Seal.Reserve); break;
                case InventoryCategory.Processing: DrawBenchIcon(r,BlacksmithFunction.Processing); break;
                case InventoryCategory.Decoration: HallGlyph(r,Seal.Uniform); break;
                case InventoryCategory.RawGems:
                    if(!inventory.TryDrawItemIcon(r,"raw_gem_1")) HallGlyph(r,Seal.Mine);
                    break;
                case InventoryCategory.Gems: RosterGlyph(r,RosterIcon.Diamond); break;
                case InventoryCategory.Runes:
                    if(!inventory.TryDrawItemIcon(r,ManaShard.Get(1,1,0).item.id)) HallGlyph(r,Seal.Mark);
                    break;
                case InventoryCategory.Chests: HallGlyph(r,Seal.Chest); break;
                case InventoryCategory.Relics: partySkin.Relic(r,CraftRelic.Get(1)); break;
                case InventoryCategory.Designs: DesignInsignia.Filter(r); break;
                default: partySkin.DrawEmblem(r,PartySkin.Emblem.Orb); break;
            }
        }
        float size=Mathf.Min(StockFilters.Side-2,Mathf.Min(hit.width,hit.height)-2);
        var cell=AtCenter(hit.center,size,size);
        if(active) partySkin.Glow(cell.center,size*1.6f,PartySkin.Teal);
        return IconToggle(cell,active,InventorySystem.CategoryLabel(category),Draw,hit,true);
    }

    private bool EquipmentTypeButton(Rect hit,int index,bool active)=>EquipmentTypeButton(hit,index,active,false);

    private bool StockTypeButton(Rect cell,int index,bool active)
    {
        if(active) partySkin.Glow(cell.center,44,PartySkin.Teal);
        return EquipmentTypeButton(cell,index,active,true);
    }

    private bool EquipmentTypeButton(Rect hit,int index,bool active,bool onDesk)
    {
        float size=Mathf.Min(StockFilters.Side-2,hit.width-2);
        var cell=AtCenter(hit.center,size,size);
        string label=index==0?"全部装备":EquipmentSpecializationRules.Definitions[index-1].category;
        return IconToggle(cell,active,label,r=>DrawCitySprite(r,index/16,index%16),hit,onDesk);
    }

    // 各子页只替换内容，不根据筛选行数、物品数量或当前工艺重新排版。
    private readonly struct WorkshopLayout
    {
        public readonly Rect actions, types, main, summary, items, left, right, queue;
        private const float Step=StockFilters.Side;

        public WorkshopLayout(Rect panel)
        {
            float x=panel.x+10, width=panel.width-20;
            actions=new Rect(x+9,panel.y+12,width-78,Step);
            types=new Rect(x+9,actions.y+StockFilters.Pitch,width-18,Step);
            float queueHeight=Mathf.Clamp(panel.height-648,112,152);
            queue=new Rect(x,panel.yMax-10-queueHeight,width,queueHeight);
            main=Rect.MinMaxRect(x,types.yMax+15,queue.xMax,queue.y-8);
            summary=new Rect(x,main.y,width,94);
            items=Rect.MinMaxRect(x,summary.yMax+8,main.xMax,main.yMax);
            left=new Rect(x,items.y,(width-8)*.5f,items.height);
            right=new Rect(left.xMax+8,items.y,left.width,items.height);
        }

        public void SplitEquipment(out Rect list,out Rect details)
        {
            list=details=main;
            details.xMin=details.xMax-Mathf.Max(332,Mathf.Round(right.width*.5f));
            list.xMax=details.x-8;
        }

        public static Rect FilterCell(Rect row,int index)
        {
            int count=EquipmentSpecializationRules.Definitions.Count+1;
            float pitch=Mathf.Min(Step,(row.width-105)/count);
            return new Rect(row.x+index*pitch,row.center.y-Step/2,Step,Step);
        }
    }

    private bool EquipmentCategories(Rect area,ref string category)
    {
        var types=EquipmentSpecializationRules.Definitions;
        bool changed=false;
        for(int i=0;i<=types.Count;i++)
        {
            string type=i==0?null:types[i-1].category;
            var hit=WorkshopLayout.FilterCell(area,i);
            if(i==0 && category!=null) Mark(Hint.Filter,hit);
            if(!EquipmentTypeButton(hit,i,type==category,WorkshopCards.Desk)) continue;
            shelfFavorites=null;
            if(type==category) continue;
            category=type;
            changed=true;
        }
        ShowFilterName(area,category??"全部装备");
        return changed;
    }

    private void RecipeToggles(Rect area)
    {
        bool Toggle(int index,bool active,string label,Action<Rect> draw)
        {
            var hit=new Rect(area.x+index*area.height,area.y,area.height,area.height);
            if(active) Mark(Hint.Filter,hit);
            if(!IconToggle(PartySkin.Inset(hit,1),active,label,draw,hit,WorkshopCards.Desk)) return false;
            shelfFavorites=null;
            return true;
        }
        void Change(int index,string label,ref bool flag)
        {
            if(!Toggle(index,flag,label,r=>WorkshopGlyph(r,index))) return;
            flag=!flag;
            blacksmithOperationScroll=Vector2.zero;
        }
        Change(0,"只看收藏",ref favoritesOnly);
        Change(1,"材料充足",ref suppliesOnly);
        Change(2,"按可制数排序",ref sortByStock);
        if(selectedBlacksmithFunction!=(int)BlacksmithFunction.Forging) return;
        if(Toggle(3,TaskFilterActive,"任务需求 · 已接契约、访客和行会订单",r=>HallGlyph(r,Seal.Commission)))
        {
            taskFilter=!TaskFilterActive;
            if(taskFilter) recentFilter=false;
            blacksmithOperationScroll=Vector2.zero;
        }
        if(!Teaching && Toggle(4,recentFilter,"最近使用",r=>DrawPlotMark(r,PlotMark.Sandglass)))
        {
            recentFilter=!recentFilter;
            if(recentFilter) taskFilter=false;
            blacksmithOperationScroll=Vector2.zero;
        }
    }

    private void WorkshopFilters(WorkshopLayout layout,BlacksmithFunction station,bool gems)
    {
        bool forge=station==BlacksmithFunction.Forging;
        BeginWorkshopFilter(forge ? (int)station : 100+(int)station*16+(int)selectedBlacksmithProcessingOption);
        if(forge || gems) RecipeToggles(layout.actions);
        if(station==BlacksmithFunction.Processing && selectedBlacksmithProcessingOption==EquipmentProcessingOption.Polish)
        {
            Rect filter=layout.actions;
            filter.width=StockFilters.Side;
            if(rawCutOpen) Mark(Hint.Equipment,filter);
            bool equipment=BagCategoryButton(filter,InventoryCategory.Equipment,!rawCutOpen);
            filter.x+=StockFilters.Pitch;
            bool stone=BagCategoryButton(filter,InventoryCategory.RawGems,rawCutOpen);
            if(equipment || stone) rawCutOpen=stone;
            if(rawCutOpen) return;
        }
        if(gems || !EquipmentCategories(layout.types,ref workshopCategory)) return;
        blacksmithOperationScroll=Vector2.zero;
        ResetBlacksmithEnchantSelection();
    }

    private void CraftFilters(bool gems, List<EquipmentDefinition> gear, List<GemDefinition> stones)
    {
        void Sort<T>(List<T> list,Func<T,string> id,Func<T,int> amount)
        {
            if (Teaching) return;
            var favorites=shelfFavorites??favoritePlans;
            if (favoritesOnly) list.RemoveAll(d=>!favorites.Contains(id(d)));
            bool recent=!gems && recentFilter && recentBlueprints.Count>0;
            if (!suppliesOnly && !sortByStock && (recent || favorites.Count==0)) return;
            var ordered=list.Select(d=>(d,n:suppliesOnly||sortByStock?amount(d):0))
                .Where(v=>!suppliesOnly || v.n>0).OrderByDescending(v=>sortByStock?v.n:0)
                .ThenByDescending(v=>!recent && favorites.Contains(id(v.d))).Select(v=>v.d).ToList();
            list.Clear();list.AddRange(ordered);
        }
        if (gems) Sort(stones,g=>g.id,g=>BlacksmithWorkshopSystem.GetGemMaterialCraftableCount(g,inventory));
        else
        {
            if (TaskFilterActive) gear.RemoveAll(d=>!taskPlans.ContainsKey(d.id));
            else if (!Teaching && recentFilter && recentBlueprints.Count>0)
            {
                gear.RemoveAll(d=>!recentBlueprints.Contains(d.id));
                gear.Sort((a,b)=>recentBlueprints.IndexOf(a.id).CompareTo(recentBlueprints.IndexOf(b.id)));
            }
            if (workshopCategory!=null) gear.RemoveAll(d=>d.category!=workshopCategory);
            Sort(gear,d=>d.id,d=>BlacksmithWorkshopSystem.GetMaterialCraftableCount(d,inventory,
                GetBlacksmithMaterialQualityMask(d.id),blacksmithWorkshop.BlueprintProficiency.GetUpgrades(d.id),
                blacksmithWorkshop.OptionsFor(d.id)));
        }
    }

    private static float ForgeRowPitch(Rect area,int count)=>Mathf.Min(58,Mathf.Floor(area.width/count));

    private void MaterialRow(Rect area,List<(string id,string name,int held,int amount)> parts,float cost,bool hover)
    {
        // 产能与每种原料占相同宽度，数量贴在各自图标右下角。
        int count=parts.Count+1;
        int rows=count>4 && area.height>=70 ? 2 : 1;
        int cols=(count+rows-1)/rows;
        float pitch=Mathf.Min(68,area.width/cols);
        float height=area.height/rows;
        float size=Mathf.Min(48,Mathf.Min(pitch-3,height-4));
        for(int i=0;i<count;i++)
        {
            int line=i/cols, n=Mathf.Min(cols,count-line*cols);
            var center=new Vector2(area.center.x+(i%cols-(n-1)*.5f)*pitch,area.y+(line+.5f)*height);
            var cell=AtCenter(center,pitch,Mathf.Min(height,size+8));
            var icon=AtCenter(center-Vector2.up*2,size,size);
            string text;
            bool over=hover && cell.Contains(Event.current.mousePosition);
            if(i==0)
            {
                CapacityIcon(icon);
                text=cost.ToString("0.##");
                if(over) craftTip="每件消耗 "+FormatCraftDuration(cost);
            }
            else
            {
                var p=parts[i-1];
                DrawWorkshopResource(icon,p.id);
                text=$"{p.amount}/{p.held}";
                if(over) craftTip=$"{ItemKinds.Hover(p.id,p.name)}    持有 {p.held} / 需要 {p.amount}"+(p.held<p.amount?"    材料不足":"");
            }
            DrawCardCount(cell,icon,text);
        }
    }

    private void DrawCardCount(Rect cell,Rect icon,string text)
    {
        float digits=Mathf.Min(CountdownSize(),cell.width*.54f);
        float width=partySkin.NumberWidth(text,digits);
        if(width>cell.width-3)
        {
            digits*=(cell.width-3)/width;
            width=partySkin.NumberWidth(text,digits);
        }
        var position=new Vector2(Mathf.Min(icon.xMax,cell.xMax-width*.5f-1),cell.yMax-7);
        partySkin.OutlinedValue(position,digits,text,CountdownInk);
    }

    private void CraftIcons(Rect area,string id,int mask)
    {
        float pitch=ForgeRowPitch(area,6);
        float size=Mathf.Min(area.height,pitch-3);
        Rect Cell(int i)=>AtCenter(new Vector2(area.center.x+(i-2.5f)*pitch,area.center.y),size,size);
        int index=0;
        foreach(var grade in ItemQualityRules.Qualities)
        {
            int bit=ItemQualityRules.Bit(grade);
            bool active=(mask&bit)!=0;
            Rect cell=Cell(index++);
            var hit=AtCenter(cell.center,pitch,cell.height);
            if(IconToggle(cell,active,ItemQualityRules.Label(grade)+"原料",r=>MaterialGradeGlyph(r,grade),hit))
                blacksmithMaterialQualityMasks[id]=mask^bit;
            if(GUI.enabled && hit.Contains(Event.current.mousePosition) && Event.current.type==EventType.Repaint)
            {
                var recipe=EquipmentRegistry.Find(id);
                var upgrades=blacksmithWorkshop.BlueprintProficiency.GetUpgrades(id);
                var settings=blacksmithWorkshop.OptionsFor(id);
                foreach(var part in recipe.materialRequirements)
                    craftTip+=$"\n{part.displayName}    持有 {inventory.GetConsumableQuantity(part.id,bit)} / 需要 {settings.RequiredAmount(upgrades,part.amount)}";
            }
        }
        if(Learning)
        {
            Mark(Hint.Normal,Cell(0));
            Mark(Hint.High,Cell(3));
            Mark(Hint.Precise,Cell(4));
            Mark(Hint.Perfect,Cell(2));
            Mark(Hint.Fine,Cell(1));
        }
        if(RecipeSwitch(Cell(3),5,blacksmithPreferHighQualityMaterials.Contains(id),"优先使用高品质原料"))
            if(!blacksmithPreferHighQualityMaterials.Add(id)) blacksmithPreferHighQualityMaterials.Remove(id);
        var opt=blacksmithWorkshop.OptionsFor(id);
        if(RecipeSwitch(Cell(4),6,opt.precise,PrecisionText(opt)) && (opt.precise || opt.plan?.noPrecision!=true))
            blacksmithWorkshop.SetOptions(id,new CraftOptions(!opt.precise,opt.relic));
        string tip = opt.relic == null ? "添加圣遗物" :
            $"{opt.relic.displayName}  ·  本图纸品质评分 +{opt.RelicScore(EquipmentRegistry.Find(id).rank):0.##}";
        if(opt.plan?.noRelic==true) tip=opt.relic==null ? "当前配置禁用圣遗物" : "当前配置禁用圣遗物，点击移除";
        if(RecipeSwitch(Cell(5),7,opt.relic!=null,tip,opt.relic))
        {
            if(opt.plan?.noRelic==true) blacksmithWorkshop.SetOptions(id,new CraftOptions(opt.precise,0));
            else { relicScroll=Vector2.zero; relicPickerRecipe=id; }
        }
    }

    // 数量按基地库存统计，同一图纸不同品质、加工和锁定状态都计入持有。
    private void RefreshRecipeStock()
    {
        recipeStock.Clear();
        foreach(var entry in inventory.GetItems())
        {
            string id=entry.equipment!=null ? EquipmentRegistry.CanonicalId(entry.equipment.definitionId) : entry.item?.definitionId;
            if(string.IsNullOrEmpty(id)) continue;
            recipeStock.TryGetValue(id,out int prior);
            recipeStock[id]=prior+entry.quantity;
        }
    }

    private void DrawPlanArt(Rect area,Texture2D icon,string id,Rect? limits=null)
    {
        float size=Mathf.Min(area.width,area.height);
        BlueprintArt.Draw(PartySkin.Inset(area,Mathf.Max(0,(size-165)*.12f)),icon,KnownTraits(id),limits);
    }

    // 按锻造台的图样框比例等比排版，列距、名称和熟练度条不参与缩放。
    private const float GearPictureHeightRatio=1.05f;
    private static Rect GearPicture(Rect bounds)
    {
        float width=Mathf.Min(bounds.width,bounds.height/GearPictureHeightRatio);
        return AtCenter(bounds.center,width,width*GearPictureHeightRatio);
    }

    private void DrawGearPicture(Rect picture,EquipmentDefinition gear) =>
        DrawPlanArt(PartySkin.Inset(picture,picture.width*.05f),GetEquipmentIcon(gear),gear.id,picture);

    // 名称和熟练度独立占行，选中底色和图纸点击区都只覆盖图样。
    private const float RecipeCaptionHeight = InventorySystem.SlotGrid.CaptionHeight + 14;
    private void DrawRecipeMastery(Rect meter,string id,float target,bool pointerInList)
    {
        float points=Mathf.Min(target,blacksmithWorkshop.GetBlueprintMasteryPoints(id));
        if(pointerInList && meter.Contains(Event.current.mousePosition))
            craftTip=$"熟练度  {points:0.##} / {target:0.#}";
        partySkin.MasteryBar(meter,Mathf.Clamp01(points/Mathf.Max(1,target)));
    }

    private void RecipeAmounts(Rect card,string id,int available,int value)
    {
        recipeStock.TryGetValue(id,out int held);
        if(!taskPlans.TryGetValue(id,out int need)) gemRequests.TryGetValue(id,out need);
        float pitch=card.width/4;
        void Amount(int index,int number,string hint,Action<Rect> draw)
        {
            var cell=AtCenter(new Vector2(card.x+(index+.5f)*pitch,card.center.y),pitch,36);
            var icon=AtCenter(cell.center-Vector2.up*2,ForgeIconSide,ForgeIconSide);
            draw(icon);
            DrawCardCount(cell,icon,number.ToString());
            if(GUI.enabled && cell.Contains(Event.current.mousePosition)) craftTip=hint+"  "+number;
        }
        Amount(0,held,"基地持有",BagGlyph);
        Amount(1,need,"任务剩余需求",r=>HallGlyph(r,Seal.Commission));
        Amount(2,available,"按当前选项可造",r=>DrawBenchIcon(r,BlacksmithFunction.Forging));
        Amount(3,value,"基础价值",r=>HallGlyph(r,Seal.Gold));
    }
}
