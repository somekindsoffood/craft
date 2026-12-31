using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private HashSet<string> favoritePlans = new(), watchedPlans = new(), watchedRefinements = new();
    private readonly HashSet<string> demand = new();
    private readonly Dictionary<string,int> taskPlans = new(), recipeStock = new(), gemRequests = new();
    private bool? taskFilter;
    private bool TaskFilterActive => taskFilter ?? taskPlans.Count > 0;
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

    private void RecipeMarks(Rect card,string id)
    {
        float size=Mathf.Clamp(Mathf.Round(card.width*.14f),22,31);
        var fav=new Rect(card.x+6,card.y+5,size,size);
        var pin=new Rect(card.xMax-size-7,card.y+5,size,size);
        if(RecipeSwitch(fav,8,favoritePlans.Contains(id),"收藏图纸 · 在工坊中优先显示"))
        {
            if (!favoritePlans.Add(id)) favoritePlans.Remove(id);
        }
        if(RecipeSwitch(pin,9,watchedPlans.Contains(id),"显示材料 · 在库存、货架和采集点标记所需材料"))
            ToggleRecipeWatch(watchedPlans,id);
        if (EquipmentRegistry.Find(id) is not EquipmentDefinition gear) return;
        var wheel=new Rect(pin.x-size-3,pin.y,size,size);
        string tip="显示加工品 · 精锻所需";
        if (GUI.enabled && wheel.Contains(Event.current.mousePosition))
            foreach (var part in RefinementSupplies(gear))
                tip+=$"\n{part.level}级 {part.DisplayName}    库存 {inventory.GetConsumableQuantity(part.ItemId)}";
        if (IconToggle(wheel,watchedRefinements.Contains(id),tip,r=>DrawBenchIcon(r,BlacksmithFunction.Processing)))
            ToggleRecipeWatch(watchedRefinements,id);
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
    private void DrawRecipeTip()
    {
        if (Event.current.type!=EventType.Repaint || string.IsNullOrEmpty(craftTip) || gameSettingsOpen) return;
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
        GUI.Label(new Rect(area.xMax-139,area.y,42,area.height),"类型",partySkin.hint);
        GUI.Label(new Rect(area.xMax-97,area.y,97,area.height),name,partySkin.section);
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
                    if(!inventory.TryDrawItemIcon(r,"rune_battle_attack")) HallGlyph(r,Seal.Mark);
                    break;
                case InventoryCategory.Chests: HallGlyph(r,Seal.Chest); break;
                case InventoryCategory.Relics: partySkin.Relic(r,CraftRelic.Get(1)); break;
                default: partySkin.DrawEmblem(r,PartySkin.Emblem.Orb); break;
            }
        }
        float size=Mathf.Min(42,hit.width-2);
        return IconToggle(AtCenter(hit.center,size,size),active,InventorySystem.CategoryLabel(category),Draw,hit);
    }

    private bool EquipmentTypeButton(Rect hit,int index,bool active)
    {
        float size=Mathf.Min(32,hit.width-2);
        var cell=AtCenter(hit.center,size,size);
        string label=index==0?"全部装备":EquipmentSpecializationRules.Definitions[index-1].category;
        return IconToggle(cell,active,label,r=>DrawCitySprite(r,index/16,index%16),hit);
    }

    private void EquipmentCategories(Rect area)
    {
        var types=EquipmentSpecializationRules.Definitions;
        float pitch=Mathf.Min(36,(area.width-150)/(types.Count+1));
        for(int i=0;i<=types.Count;i++)
        {
            string type=i==0?null:types[i-1].category;
            var hit=new Rect(area.x+i*pitch,area.y,pitch,area.height);
            if(EquipmentTypeButton(hit,i,type==workshopCategory) && workshopCategory!=type)
            {
                workshopCategory=type;
                gemEquipmentId=null;
                blacksmithOperationScroll=gemEquipmentScroll=gemChoiceScroll=Vector2.zero;
                ResetBlacksmithEnchantSelection();
            }
        }
        ShowFilterName(area,workshopCategory??"全部装备");
    }

    private void RecipeToggles(Rect area)
    {
        if(selectedBlacksmithFunction==(int)BlacksmithFunction.Forging && !string.IsNullOrWhiteSpace(blacksmithNotice))
            GUI.Label(new Rect(area.x+178,area.y,area.width-180,30),blacksmithNotice,partySkin.hint);
        void Change(int index,string label,ref bool flag)
        {
            var cell=new Rect(area.x+index*40+2,area.y,32,32);
            if(!IconToggle(cell,flag,label,r=>WorkshopGlyph(r,index))) return;
            flag=!flag;
            blacksmithOperationScroll=Vector2.zero;
        }
        Change(0,"只看收藏",ref favoritesOnly);
        Change(1,"材料充足",ref suppliesOnly);
        Change(2,"按可制数排序",ref sortByStock);
        if(selectedBlacksmithFunction==(int)BlacksmithFunction.Forging &&
           IconToggle(new Rect(area.x+122,area.y,32,32),TaskFilterActive,"任务需求 · 已接契约、访客和行会订单",r=>HallGlyph(r,Seal.Commission)))
        {
            taskFilter=!TaskFilterActive;
            blacksmithOperationScroll=Vector2.zero;
        }
    }

    private void WorkshopFilters(ref Rect rect, BlacksmithFunction station)
    {
        // 锻造显示两行，宝石加工只用图纸开关，其余工艺共用一行装备类型。
        bool forge = station == BlacksmithFunction.Forging;
        bool gems = station == BlacksmithFunction.Processing &&
            selectedBlacksmithProcessingOption == EquipmentProcessingOption.GemCraft;
        BeginWorkshopFilter(forge ? (int)station : 100 + (int)station * 16 + (int)selectedBlacksmithProcessingOption);
        partySkin.Panel(rect);
        var row = new Rect(rect.x + 10, rect.y + 8, rect.width - 20, 32);
        if (forge && !Teaching)
        {
            ForgePages(row);
            RecipeToggles(new Rect(row.x+224,row.y,row.width-224,row.height));
        }
        else if (forge || gems) RecipeToggles(row);
        if (forge) row.y += 34;
        if (!gems) EquipmentCategories(row);
        rect.yMin = row.yMax + 4;
    }

    private void CraftFilters(bool gems, List<EquipmentDefinition> gear, List<GemDefinition> stones)
    {
        void Sort<T>(List<T> list,Func<T,string> id,Func<T,int> amount)
        {
            if (Teaching) return;
            if (favoritesOnly) list.RemoveAll(d=>!favoritePlans.Contains(id(d)));
            if (!suppliesOnly && !sortByStock && favoritePlans.Count==0) return;
            var ordered=list.Select(d=>(d,n:suppliesOnly||sortByStock?amount(d):0))
                .Where(v=>!suppliesOnly || v.n>0).OrderByDescending(v=>sortByStock?v.n:0)
                .ThenByDescending(v=>favoritePlans.Contains(id(v.d))).Select(v=>v.d).ToList();
            list.Clear();list.AddRange(ordered);
        }
        if (gems) Sort(stones,g=>g.id,g=>BlacksmithWorkshopSystem.GetGemMaterialCraftableCount(g,inventory));
        else
        {
            if (!Teaching && TaskFilterActive) gear.RemoveAll(d=>!taskPlans.ContainsKey(d.id));
            if (workshopCategory!=null) gear.RemoveAll(d=>d.category!=workshopCategory);
            Sort(gear,d=>d.id,d=>BlacksmithWorkshopSystem.GetMaterialCraftableCount(d,inventory,
                GetBlacksmithMaterialQualityMask(d.id),blacksmithWorkshop.BlueprintProficiency.GetUpgrades(d.id),
                blacksmithWorkshop.OptionsFor(d.id)));
        }
    }

    private void MaterialRow(Rect area,List<(string id,string name,int held,int amount)> parts,float cost,bool hover)
    {
        string amount=cost.ToString("0.##");
        float price=Mathf.Min(area.width*.38f,34+partySkin.strong.CalcSize(new GUIContent(amount)).x);
        float step=Mathf.Min(59,(area.width-price-6)/Mathf.Max(1,parts.Count));
        float x=area.center.x-(price+6+step*parts.Count)*.5f;
        var capacity=new Rect(x,area.y,price,area.height);
        float emblem=Mathf.Clamp(price-amount.Length*9-6,20,30);
        CapacityIcon(new Rect(x,area.center.y-emblem/2,emblem,emblem));
        GUI.Label(new Rect(x+emblem+1,area.y,price-emblem,area.height),amount,partySkin.strong);
        if(hover && capacity.Contains(Event.current.mousePosition)) craftTip="每件消耗 "+FormatCraftDuration(cost);
        x+=price+6;
        PartySkin.Fill(new Rect(x-4,area.y+5,1,area.height-10),PaperGold);
        foreach(var p in parts)
        {
            var cell=new Rect(x,area.y,step,area.height);
            float size=Mathf.Min(area.height-1,step-5);
            var icon=AtCenter(cell.center-new Vector2(3,1),size,size);
            DrawResource(icon,p.id);
            float digits=Mathf.Min(CountdownSize(),step*.56f);
            float offset=p.amount>=10?digits*.53f:digits*.34f;
            DrawMapCount(new Vector2(Mathf.Min(icon.xMax,cell.xMax-offset),area.yMax-7),digits,p.amount,CountdownInk,"*");
            if(hover && cell.Contains(Event.current.mousePosition))
                craftTip=$"{ItemKinds.Hover(p.id,p.name)}    持有 {p.held} / 需要 {p.amount}"+(p.held<p.amount?"    材料不足":"");
            x+=step;
        }
    }

    private void CraftIcons(Rect area,string id,int mask)
    {
        // 三个材料开关和三个制造选项分组排列，点击范围覆盖图标之间的留白。
        float pitch=Mathf.Min(40,area.width/6.35f);
        float size=Mathf.Min(34,pitch-2);
        Rect Cell(int i)=>AtCenter(new Vector2(area.center.x+(i-2.5f+(i<3?-.175f:.175f))*pitch,area.center.y),size,size);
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
            else relicPickerRecipe=id;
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
    private void RecipeCaption(Rect picture,string name,string id,float target,bool pointerInList)
    {
        var cell=picture;
        cell.yMax+=InventorySystem.SlotGrid.CaptionHeight;
        partySkin.ItemCaption(cell,name);
        var meter=new Rect(picture.x+16,cell.yMax+1,picture.width-32,7);
        float points=Mathf.Min(target,blacksmithWorkshop.GetBlueprintMasteryPoints(id));
        if(pointerInList && meter.Contains(Event.current.mousePosition))
            craftTip=$"熟练度  {points:0.##} / {target:0.#}";
        PartySkin.Meter(meter,points,target,points>=target ? new Color32(206,132,32,255) : PartySkin.Teal);
    }

    // 从列表上下留白中各借出 7 像素给环饰，保持原图绘制尺寸和整行可见性。
    private const float RecipeRingPadding=7;
    private const float RecipeControlsHeight=141;
    private static Rect WorkshopPicture(Rect card)
    {
        card.yMax-=RecipeControlsHeight+RecipeCaptionHeight;
        return card;
    }

    private void RecipeAmounts(Rect card,string id,int available,bool hover)
    {
        recipeStock.TryGetValue(id,out int held);
        if(!taskPlans.TryGetValue(id,out int need)) gemRequests.TryGetValue(id,out need);
        float Width(string value)=>Mathf.Ceil(partySkin.strong.CalcSize(new GUIContent(value)).x)+3;
        float a=Width(held.ToString())+26,b=Width(need.ToString())+26,c=Width(available.ToString())+26;
        float y=card.yMax-RecipeControlsHeight;
        float x=card.center.x-(a+b+c+10)*.5f;
        void Amount(float width,int number,string hint,Action<Rect> draw)
        {
            var cell=new Rect(x,y,width,24);
            draw(new Rect(x,y,24,24));
            GUI.Label(new Rect(x+25,y,width-25,24),number.ToString(),partySkin.strong);
            if(hover && cell.Contains(Event.current.mousePosition)) craftTip=hint+"  "+number;
            x+=width+5;
        }
        Amount(a,held,"基地持有",BagGlyph);
        Amount(b,need,"任务剩余需求",r=>HallGlyph(r,Seal.Commission));
        Amount(c,available,"按当前选项可造",r=>DrawBenchIcon(r,BlacksmithFunction.Forging));
    }
}
