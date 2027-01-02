using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private Texture2D benchIcons;
    private Texture2D workshopTools;
    private void BenchGlyph(Rect area,int index)
    {
        if(Event.current.type!=EventType.Repaint) return;
        benchIcons ??= Resources.Load<Texture2D>("UI/BenchControls");
        float cell=benchIcons.width/4f;
        DrawCutout(area,benchIcons,new Rect(index%4*cell+2,index/4*cell+2,cell-4,cell-4));
    }

    // 材料档位与图集中的旧编号分开。完美使用金锭和星光，颜色沿用交易区的品质标记。
    private void MaterialGradeGlyph(Rect area,ItemQuality grade)
    {
        if(grade!=ItemQuality.Perfect)
        {
            BenchGlyph(area,grade==ItemQuality.Normal ? 1 : 2);
            return;
        }
        Color previous=GUI.color;
        GUI.color*=new Color(1f,.77f,.22f);
        BenchGlyph(area,1);
        GUI.color=previous;
        float star=area.width*.53f;
        BenchGlyph(new Rect(area.x,area.y,star,star),8);
    }

    private void DrawBenchIcon(Rect area,BlacksmithFunction station)
    {
        BenchGlyph(area,station switch
        {
            BlacksmithFunction.Processing=>11,
            BlacksmithFunction.Enchanting=>12,
            _=>10
        });
    }

    private void WorkshopGlyph(Rect area,int index)
    {
        if(Event.current.type!=EventType.Repaint) return;
        workshopTools ??= Resources.Load<Texture2D>("UI/WorkshopTools");
        float cell=workshopTools.width/4f;
        DrawCutout(area,workshopTools,new Rect(index%4*cell+2,index/4*cell+2,cell-4,cell-4));
    }

    private enum AtelierIcon { Capacity, Orders, Progress, Collection, Research, Plans, Skills, Library, System, Artisan, Divine, Journal }
    private Texture2D atelierSymbols,atelierSigns;
    private void AtelierGlyph(Rect area,AtelierIcon icon)
    {
        if(Event.current.type!=EventType.Repaint) return;
        if(icon>=AtelierIcon.Artisan)
        {
            DrawGuildSprite(area, (int)icon-(int)AtelierIcon.Artisan);
            return;
        }
        atelierSymbols ??= Resources.Load<Texture2D>("UI/AtelierSymbols");
        int i=(int)icon;
        float cell=atelierSymbols.width/3f;
        DrawCutout(area,atelierSymbols,new Rect(i%3*cell+2,i/3*cell+2,cell-4,cell-4));
    }

    private void CapacityIcon(Rect area) => AtelierGlyph(area,AtelierIcon.Capacity);

    // 类型选中时放大原图，并在右上角加一枚小金勾。保持图案透明。
    private bool IconToggle(Rect cell,bool active,string tip,System.Action<Rect> paint,Rect? hitArea=null,bool onRibbon=false)
    {
        var hit=hitArea??cell;
        bool hover=GUI.enabled && hit.Contains(Event.current.mousePosition);
        if(hover) craftTip=tip+(active?"（已开启）":"（未开启）");
        if(Event.current.type==EventType.Repaint)
        {
            var tint=GUI.color;
            if(!active) GUI.color*=onRibbon ? new Color(.92f,.93f,.95f,hover ? 1f : .84f) :
                new Color(.73f,.73f,.75f,hover ? .79f : .41f);
            paint(PartySkin.Inset(cell,hover ? 0 : 1));
            GUI.color=tint;
        }
        return GUI.Button(hit,GUIContent.none,GUIStyle.none);
    }

    private bool RecipeSwitch(Rect cell,int index,bool active,string description,CraftRelic relic=null,bool onRibbon=false) =>
        IconToggle(cell,active,description,r=>{
            if(relic==null) BenchGlyph(r,index);
            else partySkin.Relic(r,relic);
        },onRibbon:onRibbon);

    private void CapacityCost(Rect rect,float cost,GUIStyle style,float maxSide=30)
    {
        float size=Mathf.Min(rect.height,maxSide);
        CapacityIcon(new Rect(rect.x,rect.center.y-size*.5f,size,size));
        GUI.Label(new Rect(rect.x+size+4,rect.y,rect.width-size-4,rect.height),$"{Mathf.Max(0,cost):0.##}",style);
        if(GUI.enabled && rect.Contains(Event.current.mousePosition)) craftTip="消耗 "+FormatCraftDuration(cost);
    }

    // 右栏所有消耗共用刻印次数旁的图标、数字和间距。
    private const float CostSide=48, CostGap=4;
    private float CostHeaderHeight=>DetailHeight+CostSide-26;
    private void CapacityCost(Rect area,float cost)
    {
        area=AtCenter(area.center,area.width,CostSide);
        CapacityCost(area,cost,partySkin.section,CostSide);
    }

    private void MaterialCost(Rect area,string text,string tip,string id=null)
    {
        var icon=new Rect(area.x,area.center.y-CostSide*.5f,CostSide,CostSide);
        if(id!=null) DrawWorkshopResource(icon,id);
        else DrawOrderArt(icon,OrderArt.Decorate);
        GUI.Label(new Rect(icon.xMax+CostGap,icon.y,area.width-CostSide-CostGap,CostSide),text,partySkin.section);
        if(GUI.enabled && area.Contains(Event.current.mousePosition)) craftTip=tip;
    }

    private string CapacityText(BlacksmithFunction station)
    {
        int daily=blacksmithWorkshop.DailyCapacity(station);
        return $"{blacksmithWorkshop.AvailableCapacity(station):0.#} / {daily}";
    }

    private Texture2D queueCancelIcon;

    // 两条圆头白线，透明底。与进度环一样缓存，避免每帧生成纹理。
    private static Texture2D CreateQueueCancelIcon()
    {
        const int size=64;
        var icon=new Texture2D(size,size,TextureFormat.RGBA32,true)
            {name="取消工艺",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
        var pixels=new Color[size*size];
        for(int i=0;i<pixels.Length;i++)
        {
            float x=Mathf.Abs(i%size-31.5f),y=Mathf.Abs(i/size-31.5f);
            float t=Mathf.Min(22,(x+y)*.5f);
            float d=Mathf.Sqrt((x-t)*(x-t)+(y-t)*(y-t));
            pixels[i]=new Color(1,1,1,Mathf.Clamp01(5.6f-d));
        }
        icon.SetPixels(pixels);
        icon.Apply(true,true);
        return icon;
    }

    private void QueueAction(Rect button,BlacksmithFunction station)
    {
        var jobs=blacksmithWorkshop.GetQueue(station);
        int next=0;
        while(next<jobs.Count && jobs[next].pendingEngrave) next++;
        bool running=blacksmithWorkshop.ActiveOrder(station)!=null;
        bool ready=blacksmithWorkshop.NeedsStart(station);
        if(ready) Mark(Hint.Start,button);
        bool hover=GUI.enabled && button.Contains(Event.current.mousePosition);
        if(hover) craftTip=jobs.Count==0 ? "队列为空" : next==jobs.Count ? (jobs[0].pendingEngrave ? "请在刻印页确认待执行的刻印" : "点击已完成的附魔订单选择符文") : jobs[next].Progress>=1 ? "请腾出仓库空间" :
            running ? "制作中 · 每件 3 秒" : !ready ? "本回合暂无可用产能" : "按顺序制作，每件 3 秒。\n结束回合时各工艺会自动执行。";
        if(Event.current.type==EventType.Repaint)
        {
            var tint=GUI.color;
            if(ready) partySkin.Glow(button.center,button.width*1.3f,new Color(1,.78f,.23f,hover?.98f:.48f));
            else GUI.color*=new Color(.72f,.68f,.65f,.72f);
            if(hover && ready) GUI.color*=new Color(1.16f,1.16f,1.16f,1);
            DrawOrderArt(button,OrderArt.Execute);
            GUI.color=tint;
        }
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && ready;
        if(GUI.Button(button,GUIContent.none,GUIStyle.none))
            blacksmithWorkshop.StartQueue(station);
        GUI.enabled=enabled;
        QueueSwitch(false,blacksmithWorkshop.AutoStart(station));
        QueueSwitch(true,blacksmithWorkshop.AutoCarry(station));

        void QueueSwitch(bool crossDay,bool on)
        {
            float height=Mathf.Clamp(button.height*.49f,28,40);
            var hit=new Rect(button.xMax+4,button.center.y+(crossDay?1:-height-1),97,height);
            var center=new Vector2(hit.x+height*.47f,hit.center.y);
            string name=crossDay?"跨回合":"入队";
            bool lit=GUI.enabled && hit.Contains(Event.current.mousePosition);
            if(lit) craftTip=$"{name}自动执行 · {(on?"已开启":"已关闭")}\n"+
                (crossDay ? "开启后，新回合自动续做剩余工单。" : "开启后，已确认的新订单自动开工。");
            if(Event.current.type==EventType.Repaint)
            {
                var old=GUI.color;
                if(on || lit) partySkin.Glow(center,65,new Color(.65f,1,.44f,lit?.92f:.6f));
                else GUI.color*=new Color(.64f,.61f,.57f,.86f);
                var art=AtCenter(center,height-2,height-2);
                if(crossDay) HallGlyph(art,Seal.Daily);
                else HallGlyph(art,Seal.Speed);
                GUI.color=old;
                if(on) PartySkin.CheckMark(AtCenter(art.max-Vector2.one*5,25,25));
                partySkin.OutlinedValue(new Vector2(hit.xMax-28,hit.center.y),16,name,on?PartySkin.Cream:Trim);
            }
            if(GUI.Button(hit,GUIContent.none,GUIStyle.none)) blacksmithWorkshop.ToggleAutomatic(station,crossDay);
        }
    }

    // 每个图标引用真实队列中的任务。非连续的同配置锻造也能共用图标，实际执行顺序不变。
    private struct QueueStack
    {
        internal BlacksmithJob first,last;
        internal int count,position;
    }

    private readonly List<QueueStack> queueStacks=new();
    private readonly Dictionary<(string recipe,int mask,bool high,bool precise,string relic,bool blessed,
        BlueprintUpgrades upgrades,float cost,bool finished),int> forgeStacks=new();
    private readonly Vector2[] overviewScroll=new Vector2[BlacksmithWorkshopSystem.FunctionCount];

    private void GroupQueue(IReadOnlyList<BlacksmithJob> jobs)
    {
        queueStacks.Clear();
        forgeStacks.Clear();
        for(int i=0;i<jobs.Count;i++)
        {
            var job=jobs[i];
            if(job==null) continue;
            if(job.function==BlacksmithFunction.Forging && !string.IsNullOrEmpty(job.blueprintId) &&
                !job.IsGemBlueprintJob && job.materialQualityMask!=0)
            {
                var key=(job.blueprintId,job.materialQualityMask,job.preferHighQuality,job.options.precise,
                    job.options.relic?.id,job.blessed,job.upgrades,job.durationSeconds,job.Progress>=1f);
                if(forgeStacks.TryGetValue(key,out int index))
                {
                    var stack=queueStacks[index];
                    stack.last=job;
                    stack.count++;
                    queueStacks[index]=stack;
                    continue;
                }
                forgeStacks.Add(key,queueStacks.Count);
            }
            queueStacks.Add(new QueueStack{first=job,last=job,count=job.QueueCount,position=i+1});
        }
    }

    private void DrawQueueIcons(Rect area,BlacksmithFunction function,IReadOnlyList<BlacksmithJob> jobs,bool overview)
    {
        GroupQueue(jobs);
        float size=overview ? Mathf.Clamp(area.height-10,36,62) : WorkshopItemSide;
        float stride=size+16;
        int columns=overview ? Mathf.Max(1,Mathf.FloorToInt((area.width-18)/stride)) : Mathf.Max(1,queueStacks.Count);
        var scrolls=overview ? overviewScroll : blacksmithQueueScroll;
        int slot=(int)function;
        var scroll=scrolls[slot];
        if(overview)
        {
            int rows=(queueStacks.Count+columns-1)/columns;
            var content=new Rect(0,0,area.width-18,Mathf.Max(area.height,rows*(size+10)));
            scroll.y=Mathf.Clamp(scroll.y,0,content.height-area.height);
            scrolls[slot]=GUI.BeginScrollView(area,scroll,content);
        }
        else
        {
            // 工艺页只排一行，执行键固定在右端；滚轮逐格查看超出栏宽的订单。
            float width=area.width;
            if(queueStacks.Count*stride>area.width)
            {
                const float arrow=24;
                int slots=Mathf.Max(1,Mathf.FloorToInt((area.width-2*arrow)/(size+11)));
                stride=(area.width-2*arrow)/slots;
                int start=Mathf.Clamp(Mathf.RoundToInt(scroll.x/stride),0,queueStacks.Count-slots);
                var e=Event.current;
                if(GUI.enabled && e.type==EventType.ScrollWheel && area.Contains(e.mousePosition))
                {
                    start+=(e.delta.y!=0 ? e.delta.y : e.delta.x)>0 ? 1 : -1;
                    e.Use();
                }
                bool Move(float x,string glyph)
                {
                    var hit=new Rect(x,area.center.y-28,arrow,56);
                    WoodLabel(hit,glyph,partySkin.center,false,true);
                    return GUI.Button(hit,GUIContent.none,GUIStyle.none);
                }
                if(start>0 && Move(area.x,"‹")) start--;
                if(start<queueStacks.Count-slots && Move(area.xMax-arrow,"›")) start++;
                area.xMin+=arrow;
                area.xMax-=arrow;
                width=queueStacks.Count*stride;
                scroll.x=start*stride;
            }
            scroll=new Vector2(Mathf.Clamp(scroll.x,0,width-area.width),0);
            scrolls[slot]=GUI.BeginScrollView(area,scroll,new Rect(0,0,width,area.height),GUIStyle.none,GUIStyle.none);
        }
        var visible=new Rect(scrolls[slot],area.size);
        float y0=overview ? 4 : (area.height-size)*.5f;
        for(int i=0;i<queueStacks.Count;i++)
        {
            var stack=queueStacks[i];
            var job=stack.first;
            var icon=new Rect(5+i%columns*stride,y0+i/columns*(size+10),size,size);
            if(!icon.Overlaps(visible)) continue;
            var cancel=AtCenter(new Vector2(icon.xMax-7,icon.y+9),24,24);
            bool editable=!overview && stack.last.Progress<1 && stack.last.secondsLeft<=0;
            var mouse=Event.current.mousePosition;
            bool hover=GUI.enabled && visible.Contains(mouse) && (icon.Contains(mouse) || editable && cancel.Contains(mouse));
            if(Event.current.type==EventType.Repaint)
            {
                if(visible.Contains(icon.center))
                    productionOrigins[job]=CraftRootRect(icon);
                DrawQueueIcon(icon,job,stack.count,inQueue:!overview,editable:editable);
                if(hover) craftTip=QueueTip(stack,editable);
                if(editable)
                {
                    if(!queueCancelIcon) queueCancelIcon=CreateQueueCancelIcon();
                    GUI.DrawTexture(PartySkin.Inset(cancel,hover && cancel.Contains(mouse)?0:2),queueCancelIcon);
                }
            }
            if(!editable) continue;
            bool rightClick=hover && Event.current.type==EventType.MouseDown && Event.current.button==1;
            if(GUI.Button(cancel,GUIContent.none,GUIStyle.none) || rightClick)
            {
                if(rightClick) Event.current.Use();
                // 从同组最后一件撤销，优先保留已经投入产能的队首。
                blacksmithWorkshop.TryCancelJob(function,stack.last.id,inventory,out blacksmithNotice);
                craftTip=null;
                break;
            }
        }
        GUI.EndScrollView();
    }

    private void DrawQueueIcon(Rect icon,BlacksmithJob job,int count,bool inQueue=false,bool editable=false)
    {
        GUI.DrawTexture(icon,QueueProgressRing(job.Progress));
        if(job.secondsLeft>0)
        {
            float angle=job.Progress*2*Mathf.PI;
            Vector2 tip=icon.center+new Vector2(Mathf.Sin(angle),-Mathf.Cos(angle))*icon.width*.444f;
            partySkin.Glow(tip,icon.width*.26f,new Color(.43f,1,.55f,.9f));
            partySkin.Glow(tip,icon.width*.13f,Color.white);
        }
        string id=job.CutStone?.item?.definitionId ?? (job.designOrder ? DecorationDesign.Id(job.decorationRace) : job.IsGemBlueprintJob ? job.gemBlueprintId : job.IsBlueprintJob ? job.blueprintId : job.equipment?.definitionId);
        if(!string.IsNullOrEmpty(id))
        {
            var art=PartySkin.Inset(icon,icon.width*(job.IsGemBlueprintJob ? .16f : .115f));
            if(inQueue && EquipmentRegistry.Find(id)!=null)
            {
                var frame=WorkshopCards.Desk ? PartySkin.Inset(icon,5) : icon;
                art=PartySkin.Inset(frame,PartySkin.EquipmentPadding(frame)+2);
            }
            DrawWorkshopResource(art,id);
        }
        else DrawBenchIcon(PartySkin.Inset(icon,icon.width*.16f),job.function);
        float badge=icon.width*.34f;
        var left=new Rect(icon.x-1,icon.yMax-badge,badge,badge);
        if(job.stoneCut is StoneCut mode) StoneModeIcon(left,(int)mode,true);
        else if(job.SocketRecovery)
            DrawWorkshopResource(left,(job.gem??job.runes[0]).definitionId);
        else if(job.salvage) ForgeOperationIcon(left,1);
        else if(job.DesignRelic is CraftRelic relic) partySkin.Relic(left,relic);
        else if(job.options.relic!=null) DrawWorkshopResource(left,job.options.relic.id);
        else if(job.function==BlacksmithFunction.Socketing && job.consumedMaterials.Count>0)
            DrawWorkshopResource(left,job.consumedMaterials[0].item?.definitionId);
        else if(job.Shard is ManaShard shard)
            DrawWorkshopResource(left,shard.item.id);
        else if(job.runes!=null && job.runes.Count>0) DrawWorkshopResource(left,job.runes[0]?.definitionId);
        var corner=new Rect(icon.x-1,icon.y,badge,badge);
        if(job.options.precise) { BenchGlyph(corner,6); corner.y+=badge; }
        if(job.blessed) DrawBlessingIcon(corner,BlessingKind.Forge);
        if(job.preferHighQuality)
            BenchGlyph(new Rect(icon.xMax-badge+1-(editable?21:0),icon.y,badge,badge),5);
        if(job.materialQualityMask!=0 && job.materialQualityMask!=ItemQualityRules.AllMask)
        {
            float small=badge*.68f;
            var mark=new Rect(icon.center.x-small*.5f,icon.yMax-small,small,small);
            foreach(var grade in ItemQualityRules.Qualities)
                if(ItemQualityRules.Includes(job.materialQualityMask,grade))
                {
                    MaterialGradeGlyph(mark,grade);
                    mark.x-=small*.84f;
                }
        }
        if(count>1)
            DrawMapCount(new Vector2(icon.xMax-7,icon.yMax-6),Mathf.Min(CountdownSize(),icon.width*.42f),count,CountdownInk,"*");
    }

    private static string QueueTip(QueueStack stack,bool editable)
    {
        var job=stack.first;
        string text=job.DisplayName+(stack.count>1 ? $"  ×{stack.count}" : "");
        text+=$"\n队列第 {stack.position} 件    {job.ProgressLabel}";
        if(job.stoneCut.HasValue) text+=$"    {BlacksmithWorkshopSystem.SecondsPerItem:0} 秒 · 1 强化点";
        else text+=$"    产能 {job.elapsedSeconds:0.#}/{job.durationSeconds:0.#}";
        if(job.salvage && job.salvageDrops!=null)
            text+="\n等待入库 · "+EquipmentSalvage.Contents(job.salvageDrops);
        if(job.processingPlan!=null) text+="\n"+job.processingPlan.main;
        if(job.IsGemBlueprintJob && job.gemFinish!=GemFinish.无) text+="\n"+GemCraftingSystem.FinishHint(job.gemFinish,job.gemSkillsAtStart);
        if(job.IsGemBlueprintJob && job.gem!=null)
            text+=$"\n{job.gem.gemAttributes?.Format()}\n产出 ×{job.OutputCount}   ·   入库需要 {job.OutputCount} 个空位";
        if(job.IsBlueprintJob && !job.IsGemBlueprintJob)
        {
            if(job.options.plan!=null)
                text+=$"\n{job.options.plan.main}   ·   {(stack.count>1?"首单":"本单")}评分 {job.qualityScore:0.###}";
            if(job.Progress>=1 && job.equipment!=null)
                text+=$"\n{job.equipment.QualityLabel} ×{job.OutputCount}   ·   入库需要 {job.OutputCount} 个空位";
            if(job.materialQualityMask!=0)
            {
                string grades=string.Join("、",ItemQualityRules.Qualities.Where(q=>ItemQualityRules.Includes(job.materialQualityMask,q)).Select(ItemQualityRules.Label));
                text+="\n"+grades+(job.preferHighQuality?"  ·  高品质优先":"  ·  低品质优先");
            }
            if(job.options.precise) text+="\n精密制造";
            if(job.blessed) text+="\n锻造赐福";
            if(job.options.relic!=null) text+="\n"+job.options.relic.displayName;
        }
        else if(job.function==BlacksmithFunction.Decoration)
        {
            if(job.designOrder)
            {
                if(job.DesignRelic is CraftRelic relic)
                    text+=$"\n{relic.displayName} · {BlacksmithWorkshopSystem.DesignPrice(relic)} 装饰值";
                text+="\n完工后收入基地背包";
            }
            else text+="\n"+DecorationRegistry.RaceLabel(job.decorationRace)+" · "+
                (job.design==null ? "不使用设计图" : $"《{job.design.title}》 · 已预留 1 次");
        }
        else if(!job.IsBlueprintJob)
        {
            if(job.function==BlacksmithFunction.Socketing && job.consumedMaterials.Count>0)
                text+="\n镶嵌 "+job.consumedMaterials[0].displayName;
            else text+="\n"+job.ProcessingLabel;
            if(job.SocketRecovery && job.gem!=null) text+="  "+job.gem.displayName;
            if(!string.IsNullOrEmpty(job.RuneLabel)) text+="  "+job.RuneLabel;
        }
        if(editable) text+=stack.count>1 ? "\n右键或点击 × 取消本组最后一件" : "\n右键或点击 × 取消这一件";
        return text;
    }

    // 进度从正上方顺时针绘制。复用工坊纹理缓存，另留原来的金色环给装备界面。
    private Texture2D QueueProgressRing(float progress)
    {
        int percent=progress>=1 ? 100 : progress<=0 ? 0 : Mathf.Clamp(Mathf.RoundToInt(progress*100),1,99);
        int key=101+percent;
        if(blacksmithProgressRingCache.TryGetValue(key,out var cached) && cached!=null) return cached;
        const int size=128;
        var pixels=new Color32[size*size];
        Color shade=new Color32(34,41,39,255),light=new Color32(102,92,66,255);
        Color brass=new Color32(203,166,102,255),track=new Color32(27,38,34,255);
        Color jade=new Color32(77,230,126,255);
        for(int y=0;y<size;y++)
        for(int x=0;x<size;x++)
        {
            float dx=x-63.5f,dy=y-63.5f,d=Mathf.Sqrt(dx*dx+dy*dy);
            if(d>=63) continue;
            Color c=Color.Lerp(light,shade,d/54);
            if(d>51)
            {
                float angle=Mathf.Atan2(dx,dy)*Mathf.Rad2Deg;
                if(angle<0) angle+=360;
                float arc=percent==100 ? 1 : percent==0 ? 0 : Mathf.Clamp01(percent*3.6f-angle+.5f);
                c=Color.Lerp(c,brass,d-51);
                c=Color.Lerp(c,Color.Lerp(track,jade,arc),d-53);
                c=Color.Lerp(c,brass,d-60);
                c.a=Mathf.Clamp01(63-d);
            }
            pixels[y*size+x]=c;
        }
        var ring=new Texture2D(size,size,TextureFormat.RGBA32,true){filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
        ring.SetPixels32(pixels);
        ring.Apply(true,true);
        blacksmithProgressRingCache[key]=ring;
        return ring;
    }

    private Texture2D forgeOperations,workshopDetails;

    // 原画中的外接框含少量透明留白。按原图尺寸计算 UV，兼容导入时缩小的图集。
    private static void RailArt(Rect area,Texture2D sheet,int w,int h,RectInt source)
    {
        if(!sheet) return;
        float fit=Mathf.Min(area.width/source.width,area.height/source.height);
        var art=AtCenter(area.center,source.width*fit,source.height*fit);
        var uv=new Rect((float)source.x/w,1f-(float)source.yMax/h,(float)source.width/w,(float)source.height/h);
        GUI.DrawTextureWithTexCoords(art,sheet,uv);
    }

    private void ForgeOperationIcon(Rect area,int index)
    {
        if(Event.current.type!=EventType.Repaint) return;
        forgeOperations ??= Resources.Load<Texture2D>("UI/ForgeOperations");
        RailArt(area,forgeOperations,1774,887,index==0 ? new RectInt(60,12,738,863) : new RectInt(896,118,850,733));
    }

    private enum StationSymbol { Forge, Salvage, RecoverGem, RecoverRune, SetGem, Decorate, Drill, CutGem,
        Polish, Engrave, Enchant, Design }

    private void DrawStationSymbol(Rect area,StationSymbol symbol)
    {
        switch(symbol)
        {
            case StationSymbol.Forge:
            case StationSymbol.Salvage:
                ForgeOperationIcon(area,symbol==StationSymbol.Forge ? 0 : 1);
                break;
            case StationSymbol.Polish:
            case StationSymbol.Engrave:
            case StationSymbol.Enchant:
            case StationSymbol.Design:
                workshopTools ??= Resources.Load<Texture2D>("UI/WorkshopTools");
                RailArt(area,workshopTools,1448,1086,symbol switch
                {
                    StationSymbol.Polish => new RectInt(9,377,343,331),
                    StationSymbol.Engrave => new RectInt(17,731,333,336),
                    StationSymbol.Enchant => new RectInt(394,731,263,336),
                    _ => new RectInt(1100,737,331,326)
                });
                break;
            default:
                workshopDetails ??= Resources.Load<Texture2D>("UI/WorkshopDetails");
                RailArt(area,workshopDetails,1536,1024,symbol switch
                {
                    StationSymbol.RecoverGem => new RectInt(114,77,331,384),
                    StationSymbol.RecoverRune => new RectInt(563,69,372,396),
                    StationSymbol.SetGem => new RectInt(1081,66,380,407),
                    StationSymbol.Decorate => new RectInt(78,540,376,427),
                    StationSymbol.Drill => new RectInt(539,530,433,440),
                    StationSymbol.CutGem => new RectInt(1067,541,388,412),
                    _ => throw new System.ArgumentOutOfRangeException(nameof(symbol))
                });
                break;
        }
    }

    private void DrawWorkshopToolSign(Rect area,BlacksmithFunction station)
    {
        var tool=blacksmithWorkshop.RackFor(station).Main;
        bool hover=GUI.enabled && area.Contains(Event.current.mousePosition);
        if(hover)
            craftTip=tool==null ? "工具与模块  ·  未装配主工具" : $"{tool.Name}  ·  {tool.tier} 阶\n{tool.text}";
        if(Event.current.type==EventType.Repaint)
        {
            int index=station==BlacksmithFunction.Processing?1:station==BlacksmithFunction.Enchanting?2:0;
            var art=StationMount(area,tool?.Name??"工具与模块",forgeToolsOpen,hover);
            if(tool==null) DrawInlay(art,index);
            else DrawToolPart(art,tool);
        }
        if(!GUI.Button(area,GUIContent.none,GUIStyle.none)) return;
        ResetGemTarget();
        shelfFavorites=null;
        forgeToolsOpen=!forgeToolsOpen;
        if(forgeToolsOpen) ResetToolPicker(station);
    }

    // 木纹和皮革上的标题用浅色压印，羊皮纸与经典布局继续沿用主题字体。
    private GUIStyle deskTitle,deskSmall;
    private void WoodLabel(Rect area,string text,GUIStyle original,bool small=false,bool centered=false)
    {
        if(!WorkshopCards.Desk){GUI.Label(area,text,original);return;}
        if(Event.current.type!=EventType.Repaint) return;
        var style=small ? deskSmall??=PartySkin.Label(14,Color.white,true,false,true)
                        : deskTitle??=PartySkin.Label(16,Color.white,true);
        style.alignment=centered?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
        CardLetter(area,text,style);
    }

    private bool DrawWorkshopRail(Rect rail,BlacksmithFunction station,BlacksmithFunction current,Rect close)
    {
        var title=BlacksmithFunctionRules.StationTitle(station);
        float left=rail.center.x-(38+partySkin.section.CalcSize(new GUIContent(title)).x)*.5f;
        DrawBenchIcon(new Rect(left,rail.y+5,34,34),station);
        WoodLabel(new Rect(left+38,rail.y+5,rail.xMax-left-38,34),title,partySkin.section);
        var capacity=new Rect(rail.x,rail.y+48,rail.width,32);
        Mark(Hint.Capacity,capacity);
        Mark(Hint.Close,close);
        var amount=CapacityText(station);
        float numberWidth=partySkin.strong.CalcSize(new GUIContent(amount)).x;
        var font=numberWidth>rail.width-35 ? partySkin.caption : partySkin.strong;
        float w=Mathf.Min(rail.width-35,font.CalcSize(new GUIContent(amount)).x+2);
        float x=rail.center.x-(w+34)/2;
        CapacityIcon(new Rect(x,capacity.y,30,30));
        WoodLabel(new Rect(x+34,capacity.y,w,capacity.height),amount,font,font==partySkin.caption,true);
        if(GUI.enabled && capacity.Contains(Event.current.mousePosition)) craftTip="本回合剩余产能 / 日产能";
        float tabY=rail.y+83;
        float step=Mathf.Min(136,(rail.yMax-tabY-40)/(Teaching?4:5));
        if(!Teaching)
        {
            DrawWorkshopToolSign(new Rect(rail.x,tabY,rail.width,step),station);
            tabY+=step;
        }
        DrawStationTabs(new Rect(rail.x,tabY,rail.width,rail.yMax-tabY-40),station,current,step);
        var orders=blacksmithWorkshop.GetQueue(station);
        string status=null;
        if(orders.Count>0)
        {
            float work=blacksmithWorkshop.WorkRemaining(station)-blacksmithWorkshop.AvailableCapacity(station);
            int daily=blacksmithWorkshop.DailyCapacity(station);
            status=blacksmithWorkshop.NeedsStart(station) ? "等待执行" :
                blacksmithWorkshop.ActiveOrder(station) is BlacksmithJob producing ? $"制作中 · {producing.Progress:P0}" :
                orders[0].pendingEngrave ? null : orders[0].Progress>=1 ? "满仓 · 等待入库" :
                blacksmithWorkshop.Artisan?.CanWork!=true || daily<=0 ? "暂时停产" :
                work>0 ? $"还需 {Mathf.CeilToInt(work/daily)} 回合" : null;
        }
        if(status!=null) WoodLabel(new Rect(rail.x,rail.yMax-37,rail.width,29),status,partySkin.caption,true,true);
        if(Teaching && (LessonTab!=BlacksmithShortcut || Step is Lesson.List or Lesson.Sell or Lesson.Hammer or Lesson.Counter or Lesson.Processing || current!=LessonStation))
            Guide(close,"返回铁匠铺大厅。");
        bool hoverClose=GUI.enabled && close.Contains(Event.current.mousePosition);
        if(hoverClose) craftTip=forgeToolsOpen?"返回工艺":"关闭";
        if(!WorkshopCards.CloseButton(close)) return false;
        if(forgeToolsOpen) forgeToolsOpen=false;
        else selectedBlacksmithFunction=-1;
        return true;
    }
}
