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
    private bool IconToggle(Rect cell,bool active,string tip,System.Action<Rect> paint,Rect? hitArea=null)
    {
        var hit=hitArea??cell;
        bool hover=GUI.enabled && hit.Contains(Event.current.mousePosition);
        if(hover) craftTip=tip+(active?"（已开启）":"（未开启）");
        if(Event.current.type==EventType.Repaint)
        {
            var tint=GUI.color;
            if(!active) GUI.color*=new Color(.73f,.73f,.75f,hover ? .79f : .41f);
            paint(PartySkin.Inset(cell,hover ? 0 : 1));
            GUI.color=tint;
        }
        return GUI.Button(hit,GUIContent.none,GUIStyle.none);
    }

    private bool RecipeSwitch(Rect cell,int index,bool active,string description,CraftRelic relic=null) =>
        IconToggle(cell,active,description,r=>{
            if(relic==null) BenchGlyph(r,index);
            else partySkin.Relic(r,relic);
        });

    private void CapacityCost(Rect rect,float cost,GUIStyle style)
    {
        float size=Mathf.Min(rect.height,30);
        CapacityIcon(new Rect(rect.x,rect.center.y-size*.5f,size,size));
        GUI.Label(new Rect(rect.x+size+4,rect.y,rect.width-size-4,rect.height),$"{Mathf.Max(0,cost):0.##}",style);
        if(GUI.enabled && rect.Contains(Event.current.mousePosition)) craftTip="消耗 "+FormatCraftDuration(cost);
    }

    private string CapacityText(BlacksmithFunction station)
    {
        int daily=blacksmithWorkshop.DailyCapacity(station);
        return $"{blacksmithWorkshop.AvailableCapacity(station):0.#} / {daily}";
    }

    private Texture2D executeIcon;
    private static Texture2D CreateExecuteIcon()
    {
        const int size=96;
        var icon=new Texture2D(size,size,TextureFormat.RGBA32,true) {name="执行队列",wrapMode=TextureWrapMode.Clamp};
        var pixels=new Color[size*size];
        for(int i=0;i<pixels.Length;i++)
        {
            float x=i%size-47.5f,y=i/size-47.5f,d=Mathf.Sqrt(x*x+y*y);
            var bronze=Color.Lerp(new Color(.64f,.34f,.12f),new Color(1,.88f,.52f),.5f+y/92);
            var face=Color.Lerp(new Color(.06f,.19f,.22f),new Color(.17f,.54f,.45f),.5f+y/80);
            var color=d>44 || d>38 && d<40 ? new Color(.18f,.11f,.08f) : d>=40 ? bronze : face;
            float triangle=Mathf.Max(-13-x,Mathf.Abs(y)+.62f*x-14);
            if(triangle<0) color=Color.Lerp(new Color(1,.73f,.3f),Color.white,.5f+y/40);
            else if(triangle<2) color=Color.black;
            color.a=Mathf.Clamp01(47-d);
            pixels[i]=color;
        }
        icon.SetPixels(pixels);
        icon.Apply(true,true);
        return icon;
    }

    private void QueueAction(Rect button,BlacksmithFunction station)
    {
        var jobs=blacksmithWorkshop.GetQueue(station);
        bool ready=jobs.Count>0 && jobs[0].Progress<1 && jobs[0].worker?.CanWork==true &&
            blacksmithWorkshop.AvailableCapacity(station)>0;
        bool hover=GUI.enabled && button.Contains(Event.current.mousePosition);
        if(hover) craftTip=jobs.Count==0 ? "队列为空" : jobs[0].Progress>=1 ? "请腾出仓库空间" :
            !ready ? "本回合暂无可用产能" : "执行该队列，按顺序使用本回合剩余产能。\n结束回合时各工艺会自动执行。";
        if(Event.current.type==EventType.Repaint)
        {
            if(!executeIcon) executeIcon=CreateExecuteIcon();
            var tint=GUI.color;
            GUI.color*=ready ? Color.white : new Color(.68f,.68f,.68f,.52f);
            GUI.DrawTexture(PartySkin.Inset(button,hover && ready ? 0 : 2),executeIcon);
            GUI.color=tint;
        }
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && ready;
        if(GUI.Button(button,GUIContent.none,GUIStyle.none))
            blacksmithWorkshop.ExecuteQueue(station,inventory);
        GUI.enabled=enabled;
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
            queueStacks.Add(new QueueStack{first=job,last=job,count=1,position=i+1});
        }
    }

    private void DrawQueueIcons(Rect area,BlacksmithFunction function,IReadOnlyList<BlacksmithJob> jobs,bool overview)
    {
        GroupQueue(jobs);
        float size=Mathf.Clamp(area.height-10,36,overview ? 62 : 78);
        float stride=size+16;
        int columns=Mathf.Max(1,Mathf.FloorToInt((area.width-18)/stride));
        int rows=(queueStacks.Count+columns-1)/columns;
        float height=rows*(size+10);
        var scrolls=overview ? overviewScroll : blacksmithQueueScroll;
        int slot=(int)function;
        var content=new Rect(0,0,area.width-18,Mathf.Max(area.height,height));
        var scroll=scrolls[slot];
        scroll.y=Mathf.Clamp(scroll.y,0,content.height-area.height);
        scrolls[slot]=GUI.BeginScrollView(area,scroll,content);
        var visible=new Rect(scrolls[slot],area.size);
        float y0=overview ? 4 : Mathf.Max(4,(area.height-height)*.5f+4);
        for(int i=0;i<queueStacks.Count;i++)
        {
            var stack=queueStacks[i];
            var job=stack.first;
            var icon=new Rect(5+i%columns*stride,y0+i/columns*(size+10),size,size);
            if(!icon.Overlaps(visible)) continue;
            var cancel=AtCenter(new Vector2(icon.xMax-4,icon.y+6),22,22);
            bool editable=!overview && stack.last.Progress<1;
            var mouse=Event.current.mousePosition;
            bool hover=GUI.enabled && visible.Contains(mouse) && (icon.Contains(mouse) || editable && cancel.Contains(mouse));
            if(Event.current.type==EventType.Repaint)
            {
                DrawQueueIcon(icon,job,stack.count);
                if(hover)
                {
                    craftTip=QueueTip(stack,editable);
                    if(editable)
                    {
                        PartySkin.Fill(cancel,cancel.Contains(mouse)?new Color32(167,53,31,255):Walnut,11);
                        GUI.Label(cancel,"×",partySkin.onJade);
                    }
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

    private void DrawQueueIcon(Rect icon,BlacksmithJob job,int count)
    {
        GUI.DrawTexture(icon,QueueProgressRing(job.Progress));
        string id=job.designOrder ? $"deco_item_{(int)job.decorationRace}_4" : job.IsGemBlueprintJob ? job.gemBlueprintId : job.IsBlueprintJob ? job.blueprintId : job.equipment?.definitionId;
        if(!string.IsNullOrEmpty(id)) DrawResource(PartySkin.Inset(icon,icon.width*(job.IsGemBlueprintJob ? .12f : .02f)),id);
        else DrawBenchIcon(PartySkin.Inset(icon,icon.width*.16f),job.function);
        float badge=icon.width*.34f;
        var left=new Rect(icon.x-1,icon.yMax-badge,badge,badge);
        if(job.salvage)
        {
            PartySkin.Fill(left,Walnut,5);
            GUI.Label(left,"收",partySkin.onJade);
        }
        else if(job.options.relic!=null) DrawResource(left,job.options.relic.id);
        else if(job.function==BlacksmithFunction.Socketing && job.consumedMaterials.Count>0)
            DrawResource(left,job.consumedMaterials[0].item?.definitionId);
        else if(job.runes!=null && job.runes.Count>0) DrawResource(left,job.runes[0]?.definitionId);
        var corner=new Rect(icon.x-1,icon.y,badge,badge);
        if(job.options.precise) { BenchGlyph(corner,6); corner.y+=badge; }
        if(job.blessed) DrawBlessingIcon(corner,BlessingKind.Forge);
        if(job.preferHighQuality) BenchGlyph(new Rect(icon.xMax-badge+1,icon.y,badge,badge),5);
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
        text+=$"\n队列第 {stack.position} 件    {job.ProgressLabel}    产能 {job.elapsedSeconds:0.#}/{job.durationSeconds:0.#}";
        if(job.salvage && job.salvageDrops!=null)
            text+="\n等待入库 · "+EquipmentSalvage.Contents(job.salvageDrops);
        if(job.processingPlan!=null) text+="\n"+job.processingPlan.main;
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
            if (job.designOrder) text+="\n完工后收入设计图收藏";
            else text+="\n"+DecorationRegistry.RaceLabel(job.decorationRace)+" · "+
                (job.design==null ? "不使用设计图" : $"《{job.design.title}》 · 已预留 1 次");
        }
        else if(!job.IsBlueprintJob)
        {
            if(job.function==BlacksmithFunction.Socketing && job.consumedMaterials.Count>0)
                text+="\n镶嵌 "+job.consumedMaterials[0].displayName;
            else text+="\n"+job.ProcessingLabel;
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

    private void CapacityReadout(Rect r, BlacksmithFunction station)
    {
        float pending=blacksmithWorkshop.WorkRemaining(station);
        CapacityIcon(new Rect(r.x,r.y,32,32));
        GUI.Label(new Rect(r.x+35,r.y,116,32),CapacityText(station),partySkin.strong);
        DrawPlotMark(new Rect(r.x+169,r.y+2,28,28),PlotMark.Sandglass);
        GUI.Label(new Rect(r.x+199,r.y,72,32),$"{pending:0.#}",partySkin.strong);
        if(GUI.enabled && r.Contains(Event.current.mousePosition))
            craftTip=$"今日剩余产能 / 日产能    ·    待产 {pending:0.#}";
    }
}
