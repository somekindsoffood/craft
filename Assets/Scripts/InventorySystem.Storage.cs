using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class InventorySystem
{
    public bool IsWarehouse { get; private set; }
    public bool Limited { get; private set; }
    public const int InitialCapacity = 20;
    public const int ExpansionSlots = 10;
    public const int MaxFieldCapacity = 100;
    private int fieldCapacity;
    internal Func<Technology, int> StorageLevel;
    // 图鉴测试需容纳全部样品，与正式科技上限分开。
    internal const int SampleSlots = 1100;
    internal Func<int> WarehouseSize;
    internal static int StorageLimit(Technology tech, int level) =>
        (tech == Technology.MaterialStacks ? MaterialStackLimit : 100) + 50 * level;
    private int StorageLimit(Technology tech) => StorageLimit(tech, StorageLevel?.Invoke(tech) ?? 0);
    internal int StackLimit => StorageLimit(Technology.MaterialStacks);
    public int Capacity => Limited ? fieldCapacity :
        IsWarehouse ? (WarehouseSize?.Invoke() ?? StorageLimit(Technology.WarehouseSlots)) : pages.Length * SlotsPerPage;
    public int ExpansionCost => Limited && Capacity < MaxFieldCapacity ? ((Capacity - InitialCapacity) / ExpansionSlots + 1) * 100 : 0;
    public int Used => Capacity - CountFreeSlots();
    public IReadOnlyList<InventoryItem> Pending => pending;
    private readonly List<InventoryItem> pending = new();
    private InventoryItem openingChest;
    public bool HideStorageControls => discard != null || GearTools?.Invoke().open == true ||
        markingSales && activeCategory == InventoryCategory.Equipment;
    private bool transferFailed;
    private int keyPage;
    private bool showingRewards;
    private Vector2 rewardsScroll; // 保留旧档字段布局。
    private ChestRun chestRun;
    [NonSerialized] private float revealAt, collectedAt;
    [NonSerialized] private int collectedBatch;
    [NonSerialized] private GUIStyle chestTitle, prizeTitle, prizeCaption;
    internal bool ChestActive => openingChest!=null || showingRewards;
    internal Action<Rect,string> DrawRewardIcon;

    public static InventorySystem FieldBag() =>
        new InventorySystem(1, false) { Limited = true, fieldCapacity = InitialCapacity };

    internal void RestoreCapacity(int saved)
    {
        if (!Limited) return;
        fieldCapacity = Mathf.Clamp(saved, InitialCapacity, MaxFieldCapacity);
        while (pages.Length * SlotsPerPage < fieldCapacity)
        {
            Array.Resize(ref pages, pages.Length + 1);
            pages[pages.Length - 1] = new InventoryItem[SlotsPerPage];
        }
    }

    public bool Expand(ref int gold)
    {
        int cost = ExpansionCost;
        if (cost <= 0 || gold < cost) return false;
        gold -= cost;
        RestoreCapacity(Capacity + ExpansionSlots);
        CollectPending();
        return true;
    }

    // 同一材料定义和品质只占一个格子。原石和成品宝石等有独立属性，仍逐个存放。
    private static bool SingleStack(InventoryItem entry) => CanStack(entry) &&
        (IsMaterial(entry.item.type) || entry.item.type is ItemType.ProcessingSupply or ItemType.Decoration);

    private int StackRoom(InventoryItem item, out bool exists)
    {
        foreach (var page in pages)
            foreach (var other in page)
                if (CanMerge(other, item))
                {
                    exists = true;
                    return Math.Max(0, GetMaxStackSize(item) - other.quantity);
                }
        exists = false;
        return GetMaxStackSize(item);
    }

    // 主动交易需能一次放下整批货物，合并同类项后再核算格数和单堆上限。
    internal bool CanStoreBatch(IEnumerable<InventoryItem> items)
    {
        int free = CountFreeSlots();
        var stacks = new List<InventoryItem>();
        foreach (var entry in items)
        {
            if (entry?.item?.type==ItemType.Rune) return false;
            if (!CanStack(entry))
            {
                free -= GetAdditionalSlotsRequired(entry);
                continue;
            }
            var stack = stacks.Find(x => CanMerge(x, entry));
            if (stack == null)
                stacks.Add(new InventoryItem(entry.id, entry.displayName, entry.quantity, entry.color, entry.item));
            else stack.quantity += entry.quantity;
        }
        foreach (var stack in stacks) free -= GetAdditionalSlotsRequired(stack);
        return free >= 0;
    }

    internal void UpgradeStorage()
    {
        if (Limited && Capacity < InitialCapacity) RestoreCapacity(InitialCapacity);
        while (IsWarehouse && pages.Length * SlotsPerPage < Capacity)
        {
            Array.Resize(ref pages, pages.Length + 1);
            pages[pages.Length - 1] = new InventoryItem[SlotsPerPage];
        }
        // 重排旧档，沿用物品实例，移出超限部分，优先保留原本在库的物品。
        var all = GetItems();
        foreach (var page in pages) Array.Clear(page, 0, page.Length);
        foreach (var entry in all)
        {
            if (StoreAvailable(entry)) continue;
            pending.Add(entry);
        }
        CollectPending();
    }

    public void SetWarehouse()
    {
        IsWarehouse = true;
        UpgradeStorage();
    }

    // 返回是否全部放入。部分接收时只修改尚未入库的原堆。
    private bool StoreAvailable(InventoryItem item)
    {
        if (!SingleStack(item)) return AddItem(item);
        int n = Math.Min(item.quantity, StackRoom(item, out bool exists));
        if (n == 0 || (!exists && !HasFreeSlot)) return false;
        if (n == item.quantity) return AddItem(item);
        if (AddItem(CreateSplitStack(item, n, false))) item.quantity -= n;
        return false;
    }

    // 被动结算不得丢物。满载后的奖励留给原队，不能消费，腾出空间后领取。
    public void Receive(InventoryItem item)
    {
        // 旧存档的仓库和随队背包都经此入口恢复，已取消的工具不再占格或进入待领取队列。
        if (item == null || item.quantity <= 0 || item.item?.IsTool == true || item.item?.type==ItemType.Rune) return;
        if (TreasureChest.IsChest(item.item?.definitionId) && item.quantity > 1)
        {
            // 旧存档中同种宝箱可以堆叠。拆为单箱独立入库。
            int count = item.quantity;
            item.quantity = 1;
            Receive(item);
            for (int i = 1; i < count; i++)
            {
                var copy = item.item.Copy();
                copy.instanceId = Guid.NewGuid().ToString("N");
                Receive(copy.ToInventoryItem());
            }
            return;
        }
        if (!Limited) EnsureCapacityFor(item);
        if (!StoreAvailable(item)) pending.Add(item);
    }

    public void CollectPending()
    {
        for (int i = 0; i < pending.Count;)
        {
            if (StoreAvailable(pending[i])) pending.RemoveAt(i);
            else i++;
        }
    }

    public bool TransferTo(InventorySystem target, InventoryItem entry)
    {
        if (target == null || target == this || target.IsWarehouse == IsWarehouse ||
            !ContainsItem(entry) || draggedItem != null || target.draggedItem != null) return false;
        if (SingleStack(entry))
        {
            int n = Math.Min(entry.quantity, target.StackRoom(entry, out _));
            if (n == 0) return false;
            if (n < entry.quantity)
            {
                if (!target.AddItem(CreateSplitStack(entry, n, false))) return false;
                entry.quantity -= n;
                return true;
            }
        }
        if (target.GetAdditionalSlotsRequired(entry) > target.CountFreeSlots()) return false;
        if (!RemoveItem(entry)) return false;
        if (target.AddItem(entry)) return true;
        AddItem(entry);
        return false;
    }

    public bool DepositAll(InventorySystem warehouse, bool sendOverflowToBase = false)
    {
        if (!Limited || warehouse?.IsWarehouse != true || warehouse.draggedItem != null) return false;
        CloseDrag();
        foreach (var entry in GetItems()) TransferTo(warehouse, entry);
        for (int i = 0; i < pending.Count;)
            if (warehouse.StoreAvailable(pending[i])) pending.RemoveAt(i); else i++;
        if (sendOverflowToBase)
        {
            // 教学返程时，已尝试入库的余量改由基地保管，仍受单堆和仓库容量限制。
            foreach (var entry in GetItems())
                if (RemoveItem(entry)) warehouse.pending.Add(entry);
            warehouse.pending.AddRange(pending);
            pending.Clear();
        }
        else CollectPending();
        return Used == 0 && pending.Count == 0;
    }

    internal System.Action ChestOpened;

    internal Func<BlacksmithWorkshopSystem> Workshop;

    private void ShowChest(InventoryItem entry)
    {
        if(chestRun?.More==true) { ResumeChest(); return; }
        CloseDrag();
        hoveredItem=null;
        openingChest=entry;
        chestResult=null;
        chestRun=null;
        showingRewards=false;
        ResetChestView();
    }

    private void ResetChestView()
    {
        keyPage=-1;
        rewardsScroll=Vector2.zero;
        revealAt=collectedAt=float.NegativeInfinity;
    }

    private void ResumeChest()
    {
        CloseDrag();
        hoveredItem=null;
        openingChest=null;
        showingRewards=true;
        ResetChestView();
    }

    private void LeaveChest()
    {
        openingChest=null;
        showingRewards=false;
        if(chestRun?.More!=true) chestRun=null;
    }

    // 双击只进入开箱画面。首次揭晓固定全箱结果，只消耗选中的一个实例。
    private bool UnsealCurrent()
    {
        if(!IsWarehouse) return false;
        if(chestRun!=null && chestRun.revealed<chestRun.prizes.Count) return true;
        // 旧版连开存档在玩家主动开始下一箱时才消耗它。
        var chest=openingChest;
        if(chest==null && chestRun?.More==true)
            chest=GetItems().Find(entry=>entry.item?.definitionId==chestRun.chestId);
        if(chest==null || !ContainsItem(chest))
        {
            if(chestRun!=null) chestRun.total=chestRun.opened;
            LeaveChest();
            return false;
        }
        var prizes=new List<ChestPrize>();
        if(!TreasureChest.Unseal(this,chest,chestRandom,out chestResult,null,prizes)) return false;
        chestRun??=new ChestRun {name=chest.displayName,chestId=chest.item.definitionId,tier=chest.item.rank,total=1};
        chestRun.opened++;
        chestRun.prizes=prizes;
        chestRun.revealed=0;
        ResumeChest();
        return true;
    }

    private void RevealPrize()
    {
        var run=chestRun;
        int end=run.revealed+run.BatchCount;
        for(int i=run.revealed;i<end;i++) run.prizes[i].Prepare(this,run.tier,chestRandom);
        run.displaying=true;
    }

    private void CollectPrize()
    {
        var run=chestRun;
        collectedBatch=run.BatchCount;
        int end=run.revealed+collectedBatch;
        for(int i=run.revealed;i<end;i++) run.prizes[i].Grant(this,run.tier);
        run.revealed=end;
        run.displaying=false;
    }

    private void AdvanceChest(bool all)
    {
        if(!UnsealCurrent()) return;
        keyPage=-1;
        var run=chestRun;
        if(all)
        {
            // 手动展示到一半改用一键开启时，先收取眼前这件，跳过所有飞行动画。
            while(run.revealed<run.prizes.Count)
            {
                if(!run.displaying) RevealPrize();
                CollectPrize();
            }
            keyPage=0;
            revealAt=collectedAt=float.NegativeInfinity;
            CraftAudio.Play(Cue.ChestReveal);
        }
        else if(run.displaying)
        {
            CollectPrize();
            collectedAt=Time.unscaledTime;
        }
        else
        {
            RevealPrize();
            revealAt=Time.unscaledTime;
            CraftAudio.Play(Cue.ChestReveal);
        }
    }

    private static Rect ChestSquare(Vector2 center,float size) =>
        new(center.x-size*.5f,center.y-size*.5f,size,size);

    private void PrizeArt(Rect rect,ChestPrize prize)
    {
        if(prize.part!=ForgeId.空) GamePlaceholder.DrawToolPart(rect,ForgePart.Get(prize.part));
        else if(DrawRewardIcon!=null) DrawRewardIcon(rect,prize.icon);
        else TryDrawItemIcon(rect,prize.icon,false);
    }

    private void DrawChestArt(Vector2 center,string id,float side,bool animate)
    {
        var amber=new Color(1f,.64f,.16f,.87f);
        float now=Time.unscaledTime;
        float pulse=animate ? .5f+.5f*Mathf.Sin(now*3.1f) : 0;
        float flash=animate?Mathf.Clamp01(1-(now-revealAt)/.4f):0;
        skin.Glow(center,side*(2.26f+.24f*pulse),new Color(1f,.48f,.05f,.47f));
        skin.Glow(center,side*1.78f,amber);
        if(animate)
        {
            GamePlaceholder.QualityBurst(skin,center,5,side*2.1f,amber,.16f+.13f*pulse+.21f*flash);
            GamePlaceholder.QualityStars(skin,center,6,side*1.8f,amber,.57f+.22f*Mathf.Sin(now*1.9f));
        }
        var art=ChestSquare(center,side*(1+.055f*flash));
        if(!TryDrawItemIcon(art,id,false))
            TryDrawItemIcon(art,TreasureChest.ChestArtId(id),false);
        if(animate)
        {
            var latch=center+new Vector2(0,side*.05f);
            skin.Glow(latch,side*(.34f+.36f*pulse+flash),new Color(1f,.84f,.38f,.26f+.36f*pulse));
            if(flash>0) skin.Glow(center,side*1.6f,new Color(1f,.92f,.66f,flash));
        }
    }

    // 同一抽在宝箱左侧居中排列，材料较多时自动增加行数。绘制和悬浮共用坐标。
    private static Rect PrizePosition(Vector2 display,float side,int count,int index)
    {
        if(count==1) return ChestSquare(display,side);
        int cols=count>7 ? Mathf.CeilToInt(Mathf.Sqrt(1.42f*count)) :
            count==4?2:count<=3?count:(count+1)/2;
        int rows=(count+cols-1)/cols, row=index/cols;
        int inRow=Math.Min(cols,count-row*cols);
        float pitch=Mathf.Min(side*1.42f/cols,side/rows);
        var offset=new Vector2(index%cols-(inRow-1)*.5f,row-(rows-1)*.5f);
        return ChestSquare(display+offset*pitch,pitch*.94f);
    }

    private ChestPrize DrawFlyingPrize(Vector2 center,Vector2 display,Vector2 bag,float side,ChestPrize inspect,Vector2 mouse)
    {
        var run=chestRun;
        if(run?.Current==null) return null;
        if(inspect!=null && !run.displaying)
        {
            skin.Glow(display,side*1.45f,PartySkin.QualityHue(inspect.quality));
            PrizeArt(ChestSquare(display,side),inspect);
            DrawPrizeCaption(inspect,display,side);
            return null;
        }
        float age=Mathf.Max(0,Time.unscaledTime-(run.displaying?revealAt:collectedAt));
        if(!run.displaying && age>=.36f) return null;
        int count=run.displaying?run.BatchCount:collectedBatch;
        int first=run.VisibleCount-count;
        ChestPrize hovered=null;
        float bottom=0;
        for(int i=0;i<count;i++)
        {
            var prize=run.prizes[first+i];
            var rect=PrizePosition(display,side,count,i);
            bottom=Mathf.Max(bottom,rect.yMax-display.y);
            AnimatePrize(prize,center,rect.center,bag,rect.width,age,run.displaying);
            if(run.displaying && rect.Contains(mouse)) hovered=prize;
            if(run.displaying && count>1 && prize.count>1 && age>=.42f)
                skin.OutlinedValue(rect.max-Vector2.one*11,17,prize.count.ToString(),PartySkin.Cream);
        }
        if(run.displaying && age>=.42f*.92f)
        {
            var head=run.prizes[first];
            if(count>1 && head.goods?.equipment==null && hovered==null)
            {
                int amount=0;
                for(int i=first;i<first+count;i++) amount+=run.prizes[i].count;
                string kind=head.Kind==ItemKinds.Kind.加工品?"加工品":"制造材料";
                GUI.Label(new Rect(display.x-205,display.y+bottom+5,410,32),
                    $"{kind}   ·   {count} 种   共 {amount} 个",prizeTitle);
            }
            else DrawPrizeCaption(hovered??head,display,bottom*2,hovered==null?count:1);
        }
        return hovered;
    }

    private void AnimatePrize(ChestPrize prize,Vector2 center,Vector2 display,Vector2 bag,float side,float age,bool showing)
    {
        var hue=PartySkin.QualityHue(prize.quality);
        float t=Mathf.Clamp01(age/(showing ? .42f : .36f));
        float ease=Mathf.SmoothStep(0,1,t);
        var from=showing?center:display;
        var to=showing?display:bag;
        Vector2 Point(float u) => Vector2.Lerp(from,to,u)-Vector2.up*(Mathf.Sin(u*Mathf.PI)*(showing?134:72));
        var point=Point(ease);
        float size=showing ? side*Mathf.Lerp(.24f,1,1-Mathf.Pow(1-t,3)) : Mathf.Lerp(side,12,Mathf.Sqrt(ease));
        for(int k=1;k<=9 && ease<1 && ease>k*.023f;k++)
        {
            var trail=hue;
            trail.a=.66f-k*.064f;
            skin.Glow(Point(ease-k*.023f),(74-k*5)*side/234f,trail);
        }
        int grade=(int)prize.quality;
        float span=side*(1+GamePlaceholder.QualityDiameter(prize.quality)*.68f/234f);
        float flash=Mathf.Clamp01((age-.25f)/(.36f+.04f*grade));
        skin.Glow(point,size*1.75f,new Color(hue.r,hue.g,hue.b,.62f));
        if(showing && flash>0 && flash<1)
            GamePlaceholder.QualityBurst(skin,point,grade,span,hue,flash);
        PrizeArt(ChestSquare(point,size),prize);
        if(showing && flash>0 && flash<1) GamePlaceholder.QualityStars(skin,point,grade,span,hue,flash);
    }

    private void DrawPrizeCaption(ChestPrize prize,Vector2 display,float side,int count=1)
    {
        var label=new Rect(display.x-205,display.y+side*.53f,410,32);
        GUI.Label(label,count>1?$"{prize.title} ×{count}":PrizeName(prize),prizeTitle);
        label.y+=31;
        string type=prize.TypeLabel;
        GUI.Label(label,prize.part!=ForgeId.空 || prize.plan!=null ? prize.detail : type+"   ·   "+prize.detail,prizeCaption);
    }

    private static string PrizeName(ChestPrize prize) =>
        prize.title+(prize.count>1?$" ×{prize.count}":"");

    private ChestPrize DrawChestHistory(Rect area,int rows,Vector2 pointer)
    {
        var run=chestRun;
        int seen=run.VisibleCount;
        float pitch=rows==1?84:74;
        int perPage=rows*Mathf.Max(1,Mathf.FloorToInt((area.width-116)/pitch));
        int pages=(seen+perPage-1)/perPage;
        int page=keyPage<0 ? (seen-1)/perPage : Mathf.Min(keyPage,pages-1);
        if(pages>1)
        {
            GameUi.PageByWheel(area,pages,ref page);
            if(GamePlaceholder.WorkshopChoice(new Rect(area.x,area.center.y-20,48,40),"‹")) page=(page+pages-1)%pages;
            if(GamePlaceholder.WorkshopChoice(new Rect(area.xMax-48,area.center.y-20,48,40),"›")) page=(page+1)%pages;
            keyPage=page;
        }
        int start=page*perPage,count=Mathf.Min(perPage,seen-start);
        int cols=(count+rows-1)/rows;
        ChestPrize hover=null;
        for(int i=0;i<count;i++)
        {
            int index=start+i;
            var prize=run.prizes[index];
            int row=i/cols, rowCount=Math.Min(cols,count-row*cols);
            var offset=new Vector2(i%cols-(rowCount-1)*.5f,row-(rows-1)*.5f);
            var r=ChestSquare(area.center+offset*pitch,pitch-4);
            bool over=r.Contains(pointer);
            if(over) hover=prize;
            StockLedger.Slot(r,run.displaying && index>=run.revealed,over,dark:true);
            if(Event.current.type!=EventType.Repaint) continue;
            if(prize.goods!=null)
            {
                DrawStockItem(skin,r,prize.goods,caption:false);
                continue;
            }
            skin.DrawQuality(r,prize.quality,prize.icon??prize.part.ToString());
            PrizeArt(PartySkin.Inset(r,7),prize);
            if(prize.part!=ForgeId.空)
                skin.DrawEmblem(PartySkin.ItemBadge(r,left:true),prize.main?PartySkin.Emblem.Forge:PartySkin.Emblem.Build);
            else ItemKinds.Draw(r,prize.Kind,prize.icon);
            if(prize.count>1) skin.OutlinedValue(r.max-Vector2.one*13,19,prize.count.ToString(),PartySkin.Cream);
        }
        string line=run.DrawProgress()+(pages>1?$"      第 {page+1} / {pages} 页":"")+
            (pending.Count>0?"      仓库已满，溢出物品待领取":"");
        if(hover!=null && run.displaying) line+="      "+PrizeName(hover)+"   ·   "+hover.TypeLabel;
        GUI.Label(new Rect(area.x,area.y-34,area.width,32),line,prizeCaption);
        return hover;
    }

    [NonSerialized] private GameUi.HoverTimer chestHover;
    private void DrawChestDetails(ChestPrize prize,Rect view)
    {
        if(prize==null || !(chestHover??=new GameUi.HoverTimer()).Ready(prize)) return;
        EnsureStyles();
        if(prize.goods?.equipment is EquipmentItem gear)
        {
            new PartySkin.EquipmentTip(skin,gear,ItemIconProvider,EquipmentDetailsHeld,typeLabel:prize.TypeLabel).Draw(PartySkin.Inset(view,8));
            return;
        }
        if(prize.goods?.item!=null)
        {
            DrawItemDetails(prize.goods,prize.TypeLabel);
            return;
        }

        // 工具和图纸直接解锁，没有可供背包悬浮的库存对象。
        var lines=new List<string> { "类型   "+prize.TypeLabel };
        if(prize.part!=ForgeId.空)
        {
            var part=ForgePart.Get(prize.part);
            lines.AddRange(GamePlaceholder.ToolTipFor(part).Split('\n'));
            lines.Add($"价值  {part.price:N0} 金币");
        }
        else if(prize.plan!=null && BlueprintOffer.Find(prize.icon) is BlueprintOffer plan)
        {
            lines.Add($"{plan.Label}    价值 {plan.value:N0} 金币");
            if(plan.gem)
            {
                var gem=GemRegistry.Find(plan.id);
                lines.Add(gem.ability.Describe());
                lines.AddRange(gem.ability.ScalingLabel.Split('\n'));
                foreach(var req in gem.skillRequirements) lines.Add($"技能    {req.displayName} {req.level}级");
                foreach(var mat in gem.materialRequirements) lines.Add($"材料    {mat.displayName} ×{mat.amount}");
            }
            else
            {
                var def=EquipmentRegistry.Find(plan.id);
                lines.Add($"{def.TypeLabel}    基础属性    {def.baseCombatStats.Format()}");
                var traits=BlueprintCatalog.For(plan.id);
                if(traits.Count>0) lines.Add("图纸特性    "+traits.Label);
                foreach(var req in def.craftRequirements) lines.Add($"{req.KindLabel}    {req.displayName} {req.level}级");
                foreach(var mat in def.materialRequirements) lines.Add($"材料    {mat.displayName} ×{mat.amount}");
            }
        }
        else lines.Add(prize.detail); // 旧开箱记录只保留了简要描述。
        DrawInfoLines(PrizeName(prize),lines);
    }

    internal void DrawChestStage(Rect view,PartySkin theme,Vector2 bagTarget)
    {
        skin=theme;
        hoveredItem=null;
        var run=chestRun;
        var center=view.center;
        var close=new Rect(view.xMax-76,view.y+21,50,50);
        var quick=new Rect(center.x+195,center.y-29,166,58);
        var display=center+new Vector2(-302,26);
        const float prizeSize=234;
        var history=new Rect(view.x+52,view.yMax-136,view.width-104,100);
        int rows=run?.VisibleCount*84>history.width-116 ? 2 : 1;
        if(rows==2) history=new Rect(history.x,view.yMax-172,history.width,152);
        var ev=Event.current;
        bool done=run!=null && !run.More;
        chestTitle??=PartySkin.Label(32,new Color32(255,222,153,255),true,true);
        prizeTitle??=PartySkin.Label(23,PartySkin.Cream,true,true);
        prizeCaption??=PartySkin.Label(17,new Color32(249,222,173,255),true,true);
        PartySkin.Fill(view,new Color32(9,7,15,232));
        if(WorkshopCards.CloseButton(close)) { LeaveChest(); return; }
        if(run==null && openingChest==null)
        {
            // 旧版只存有已领取的文字收据，不能再次发放。
            GUI.Label(new Rect(view.x+60,center.y-40,view.width-120,80),chestResult??"宝箱奖励已领取",prizeTitle);
            if(GamePlaceholder.WorkshopChoice(new Rect(center.x-80,center.y+60,160,50),"完成",true)) LeaveChest();
            return;
        }
        var pointer=ev.mousePosition;
        ChestPrize overDisplay=null;
        var inspect=run?.VisibleCount>0 ? DrawChestHistory(history,rows,pointer) : null;
        if(ev.type==EventType.Repaint)
        {
            string title=run?.name??openingChest.displayName;
            GUI.Label(new Rect(center.x-420,center.y-294,840,55),title,chestTitle);
            DrawChestArt(center,run?.chestId??openingChest.item.definitionId,294,!done);
            overDisplay=DrawFlyingPrize(center,display,bagTarget,prizeSize,inspect,pointer);
            string hint=!IsWarehouse ? "请先将宝箱存入基地仓库" : done ? "已全部收取" :
                run?.displaying==true ? (run.BatchCount>1?"点击收取整批物品":"点击收取物品") : run==null ? "点击开启宝箱" :
                run.revealed==run.prizes.Count ? "点击开启下一箱" : "点击揭晓下一抽";
            GUI.Label(new Rect(center.x-148,center.y+148,296,38),hint,prizeCaption);
        }
        if(!IsWarehouse) return;
        if(GamePlaceholder.WorkshopChoice(quick,done?"完成":"一键开启",true))
        {
            if(done) LeaveChest();
            else AdvanceChest(true);
            return;
        }
        if(ev.type==EventType.Repaint)
        {
            // 光效绘制会旋转 GUI 矩阵，详情窗口仍跟随命中物品时的指针。
            ev.mousePosition=pointer;
            DrawChestDetails(overDisplay??inspect,view);
        }
        // 双击进入时只剩一次 MouseUp，不能顺带消耗箱子。下方的物品栏只用于查看。
        if(GUI.enabled && !done && ev.type==EventType.MouseDown && ev.button==0 &&
            !close.Contains(ev.mousePosition) && !quick.Contains(ev.mousePosition) &&
            (run==null || ev.mousePosition.y<history.y-34))
        {
            ev.Use();
            AdvanceChest(false);
        }
    }
}
