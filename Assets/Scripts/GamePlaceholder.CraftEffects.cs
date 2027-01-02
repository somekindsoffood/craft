using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    // 局部坐标只在本次绘制中有效。飞入动画用上一帧可见的圆槽位置作为起点。
    private readonly Dictionary<BlacksmithJob,Rect> productionOrigins=new();
    private Vector2 productionScreenOrigin;
    private float productionScale=1;

    private Rect CraftRootRect(Rect local)
    {
        Vector2 min=(GUIUtility.GUIToScreenPoint(local.min)-productionScreenOrigin)/productionScale;
        Vector2 max=(GUIUtility.GUIToScreenPoint(local.max)-productionScreenOrigin)/productionScale;
        return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
    }
    private Vector2? craftBagTarget;
    private const float CraftFlightTime=.55f, LandTime=.19f;
    private sealed class CraftArrival
    {
        internal Vector2 origin;
        internal string icon;
        internal EquipmentQuality quality;
        internal float age;
        internal bool deliver, showQuality;
        internal float FlashTime=>.32f+.058f*(int)quality;
    }
    private readonly List<CraftArrival> craftArrivals=new();

    private void BeginProductionPaint()
    {
        if(Event.current.type!=EventType.Repaint) return;
        productionScreenOrigin=GUIUtility.GUIToScreenPoint(Vector2.zero);
        productionScale=Mathf.Max(.01f,GUI.matrix.MultiplyVector(Vector2.right).magnitude);
        productionOrigins.Clear();
        craftBagTarget=null;
    }

    // 工艺页和回合结算不显示背包，沿用铁匠铺的坐标变换定位，不额外绘制图标。
    private Vector2 ShopBagTarget()
    {
        float scale=ShopViewScale(GameUi.Width,GameUi.Height);
        var previous=GUI.matrix;
        try
        {
            GUIUtility.ScaleAroundPivot(Vector2.one*scale,Vector2.zero);
            return CraftRootRect(ShopBagBounds(GameUi.Height/scale)).center;
        }
        finally { GUI.matrix=previous; }
    }

    private void TickWorkshop(float dt)
    {
        if(gameSettingsOpen) return;
        AdvanceCraftEffects(dt);
        blacksmithWorkshop?.AdvanceProduction(dt,inventory);
    }

    private void AdvanceCraftEffects(float dt)
    {
        for(int i=craftArrivals.Count-1;i>=0;i--)
        {
            var fx=craftArrivals[i];
            fx.age+=dt;
            if(fx.age>=(fx.deliver ? fx.FlashTime+CraftFlightTime+LandTime : fx.FlashTime))
                craftArrivals.RemoveAt(i);
        }
    }

    private void ShowWorkshopOutput(BlacksmithJob job) => AddCraftEffect(job,true);
    private void ShowWorkshopStep(BlacksmithJob job) => AddCraftEffect(job,false);

    private void AddCraftEffect(BlacksmithJob job,bool stored)
    {
        // 回收展示真实回收物。中途刻印和待选符文仅闪光，不伪报入库。
        bool recovered=job.salvage && job.salvageDrops?.Count>0;
        var item=job.CutStone?.item ?? (recovered ? job.salvageDrops[0].item : job.IsGemBlueprintJob ? job.gem : null);
        if(job.stoneCut.HasValue && job.CutStone==selectedRaw)
        {
            cutResults=job.cutResults;
            if(!stored)
            {
                lostStone=$"{job.DisplayName} · {job.ProcessingLabel}\n原石已完全损毁";
                selectedRaw=null;
            }
        }
        string icon=item?.definitionId ?? (job.designOrder ? DecorationDesign.Id(job.decorationRace) :
            job.equipment?.definitionId ?? job.blueprintId);
        var quality=item!=null ? item.quality switch {
            ItemQuality.Perfect=>EquipmentQuality.Legendary, ItemQuality.Fine=>EquipmentQuality.Excellent,
            _=>EquipmentQuality.Qualified } : job.equipment?.quality??EquipmentQuality.Qualified;
        var pos=productionOrigins.TryGetValue(job,out var rect) ? rect.center : ProductionSlot(job.function).center;
        // 手动附魔在候选生成时提示一次，确认收货不再重复播放。
        if((stored || !job.stoneCut.HasValue) && !(stored && job.ShardCount>0 && !job.randomRunes))
            CraftAudio.Play(CompletionCue(job));
        var station=(int)BlacksmithFunctionRules.Station(job.function);
        if(settlingCrafts && settledFlashes[station]?.quality>=quality) return;
        var effect=new CraftArrival{origin=pos,icon=icon,quality=quality,
            showQuality=EffectsShowcase && job.IsBlueprintJob && !job.IsGemBlueprintJob,
            deliver=stored && (!job.salvage || recovered || job.SocketRecovery)};
        if(settlingCrafts) settledFlashes[station]=effect;
        else craftArrivals.Add(effect);
    }

    private static Cue CompletionCue(BlacksmithJob job)
    {
        if(job.designOrder || job.function==BlacksmithFunction.Decoration) return Cue.FinishDecoration;
        if(job.function==BlacksmithFunction.Enchanting || job.salvage && job.runes?.Count>0) return Cue.FinishRune;
        if(job.IsGemBlueprintJob || job.stoneCut.HasValue || job.function==BlacksmithFunction.Socketing ||
            job.salvage && job.gem!=null) return Cue.FinishGem;
        return Cue.FinishEquipment;
    }

    // 同帧日结可能处理几百件。每个工位只保留本次结算中最亮的一次入库动画。
    private bool settlingCrafts;
    private readonly CraftArrival[] settledFlashes=new CraftArrival[BlacksmithWorkshopSystem.FunctionCount];
    private void FinishWorkshopDay()
    {
        settlingCrafts=true;
        try { blacksmithWorkshop.FinishDay(inventory); }
        finally
        {
            settlingCrafts=false;
            foreach(var effect in settledFlashes)
                if(effect!=null) craftArrivals.Add(effect);
            System.Array.Clear(settledFlashes,0,settledFlashes.Length);
        }
    }

    private Rect ProductionSlot(BlacksmithFunction function)
    {
        int i=System.Array.IndexOf(BlacksmithFunctionRules.Stations,BlacksmithFunctionRules.Station(function));
        return AtCenter(new Vector2(GameUi.Width*.5f+(i-1)*74,58),55,55);
    }

    private static readonly float[] flashDiameters={84,106,134,168,212,274,348,456,610};
    internal static float QualityDiameter(EquipmentQuality quality) => flashDiameters[(int)quality];
    private static Texture2D forgeRays;
    private static Texture2D ForgeRays()
    {
        if(forgeRays) return forgeRays;
        const int side=320;
        var pixels=new Color32[side*side];
        for(int i=0;i<pixels.Length;i++)
        {
            float x=(i%side+.5f)*2/side-1,y=(i/side+.5f)*2/side-1;
            float r=Mathf.Sqrt(x*x+y*y);
            if(r>=1) continue;
            float a=Mathf.Atan2(y,x);
            float broad=Mathf.Pow(Mathf.Abs(Mathf.Cos(7*a)),9);
            float glint=Mathf.Pow(Mathf.Abs(Mathf.Sin(13*a+.5f)),40);
            float needle=Mathf.Pow(Mathf.Abs(Mathf.Cos(4*a)),92);
            float fade=1-Mathf.SmoothStep(0,1,r);
            pixels[i]=new Color(1,1,1,fade*(.48f*broad+.42f*glint+needle));
        }
        forgeRays=new Texture2D(side,side,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
        forgeRays.SetPixels32(pixels);
        forgeRays.Apply(true,true);
        return forgeRays;
    }

    // 只记录结算后的表现，动画不参与物品转移或发奖。
    private sealed class CommissionEffect
    {
        internal float start;
        internal int cash;
        internal string item, reward;
        internal Visitor guest;
        internal VisitUnit unit;
        internal bool close;
        internal Vector2 scroll;
    }
    private readonly List<CommissionEffect> commissionEffects=new();
    private void CommissionPaid(int coins,string item=null,Visitor guest=null,VisitUnit unit=null,string reward=null)
    {
        commissionEffects.Add(new CommissionEffect
        {
            start=Time.unscaledTime,cash=coins,item=item,guest=guest,unit=unit,reward=reward,
            close=guest?.deal?.finished==true && selectedRequest==guest,scroll=visitScroll
        });
    }

    private void DrawCommissionEffects()
    {
        if(commissionEffects.Count==0) return;
        float now=Time.unscaledTime;
        commissionEffects.RemoveAll(f=>now-f.start>=1.48f);
        if(commissionEffects.Count==0) return;
        var bag=craftBagTarget??ShopBagTarget();
        float scale=ShopViewScale(GameUi.Width,GameUi.Height);
        var wallet=bag+Vector2.right*78*scale;
        var center=new Vector2(GameUi.Width*.5f,GameUi.Height*.47f);
        var matrix=GUI.matrix;
        var color=GUI.color;
        bool enabled=GUI.enabled;
        GUI.enabled=false;
        try
        {
            foreach(var fx in commissionEffects)
            {
                float t=now-fx.start;
                var from=center;
                float close=Mathf.SmoothStep(0,1,(t-.31f)/.36f);
                float stamp=Mathf.SmoothStep(0,1,t/.15f);
                if(fx.unit!=null && fx.close && selectedRequest==null && blacksmithInterfaceOpen && selectedBlacksmithFunction<0 &&
                    shopOverlay==ShopOverlay.None && cityTool==CityTool.None)
                {
                    var view=new Rect(0,0,GameUi.Width/scale,GameUi.Height/scale);
                    var layout=new DealLayout(fx.guest.deal,Mathf.Min(view.height-16,864));
                    var box=AtCenter(view.center,DealLayout.Width,layout.height);
                    var row=layout.Row(fx.guest.deal.units.IndexOf(fx.unit));
                    row.position+=layout.viewport.position-fx.scroll;
                    row.y=Mathf.Clamp(row.y,12,box.height-row.height-12);
                    from=(box.position+row.center)*scale;
                    if(close<1)
                    {
                        ShopFill(new Rect(0,0,GameUi.Width,GameUi.Height),new Color(0,0,0,.55f*(1-close)));
                        GUI.color=color*new Color(1,1,1,1-close);
                        GUIUtility.ScaleAroundPivot(Vector2.one*scale,Vector2.zero);
                        GUIUtility.ScaleAroundPivot(Vector2.one*(1-close*.88f),from/scale);
                        GUI.BeginGroup(box);
                        try
                        {
                            VisitorPortrait(AtCenter(new Vector2(layout.portraitX,layout.height*.5f-120),270,270),fx.guest);
                            SpeechPaper(row,unit:fx.unit);
                            DemandCard(new Rect(row.x,row.y,row.width,DealLayout.RowHeight),fx.guest,fx.unit,false);
                            var seal=AtCenter(new Vector2(row.center.x,row.yMax-31),192,46);
                            PartySkin.Fill(seal,new Color32(31,79,51,255),19);
                            PartySkin.CheckMark(AtCenter(new Vector2(seal.x+32,seal.center.y),61*stamp,61*stamp));
                            partySkin.OutlinedValue(seal.center+Vector2.right*20,22,"委托完成",PartySkin.Cream);
                        }
                        finally { GUI.EndGroup(); GUI.matrix=matrix; }
                    }
                }
                else if(fx.guest!=null) from.y=GameUi.Height*.23f;
                if(!fx.close && close<1)
                {
                    GUI.color=color*new Color(1,1,1,1-close);
                    partySkin.Glow(from,184*stamp,new Color(.16f,.96f,.48f,.82f));
                    GUIUtility.ScaleAroundPivot(Vector2.one*(1.2f+stamp*.85f),from);
                    var face=AtCenter(from,92,92);
                    HallGlyph(face,Seal.Commission);
                    PartySkin.CheckMark(face);
                    GUI.matrix=matrix;
                }
                GUI.color=color;
                void Fly(Vector2 start,Vector2 end,string id,float delay,float bend)
                {
                    float u=(t-delay)/.56f;
                    if(u<0 || u>1) return;
                    float wave=Mathf.Sin(Mathf.PI*u);
                    var pos=Vector2.Lerp(start,end,Mathf.SmoothStep(0,1,u))-Vector2.up*(wave*bend);
                    float side=(id==null?29:45)+wave*(id==null?15:27);
                    partySkin.Glow(pos,side*1.7f,PartySkin.Gold);
                    var r=AtCenter(pos,side,side);
                    if(id==null) HallGlyph(r,Seal.Gold);
                    else DrawWorkshopResource(r,id);
                }
                if(!string.IsNullOrEmpty(fx.item)) Fly(bag,from,fx.item,0,102);
                if(!string.IsNullOrEmpty(fx.reward)) Fly(from,bag,fx.reward,.56f,118);
                if(fx.cash<=0) continue;
                for(int i=0;i<5;i++) Fly(from,wallet,null,.52f+i*.062f,60+i*23);
                if(t>.5f)
                {
                    GUI.color=color*new Color(1,1,1,Mathf.Clamp01((1.45f-t)*4));
                    partySkin.OutlinedValue(from-Vector2.up*(40+(t-.5f)*54),30,"+"+fx.cash.ToString("N0"),PartySkin.Gold);
                    GUI.color=color;
                }
            }
        }
        finally { GUI.enabled=enabled; GUI.matrix=matrix; GUI.color=color; }
    }

    private void DrawCraftEffects()
    {
        if(Event.current.type!=EventType.Repaint || blacksmithWorkshop==null || partySkin==null) return;
        DrawCommissionEffects();
        foreach(var station in BlacksmithFunctionRules.Stations)
        {
            var job=blacksmithWorkshop.ActiveOrder(station);
            if(job==null || productionOrigins.ContainsKey(job)) continue;
            var slot=ProductionSlot(station);
            productionOrigins[job]=slot;
            DrawQueueIcon(slot,job,job.QueueCount);
        }
        if(craftArrivals.Count==0) return;
        var target=craftBagTarget??ShopBagTarget();
        foreach(var fx in craftArrivals) DrawCraftArrival(fx,target);
    }

    private void DrawCraftArrival(CraftArrival fx,Vector2 target)
    {
        float travel=Mathf.Clamp01((fx.age-fx.FlashTime)/CraftFlightTime);
        float t=travel*travel*(3-2*travel);
        float flash=Mathf.Clamp01(fx.age/fx.FlashTime);
        float pulse=Mathf.Sin(flash*Mathf.PI);
        int grade=Mathf.Clamp((int)fx.quality,0,flashDiameters.Length-1);
        float diameter=flashDiameters[grade];
        Color hue=PartySkin.QualityHue(fx.quality);
        Vector2 Point(float progress)
        {
            Vector2 point=Vector2.Lerp(fx.origin,target,progress);
            float lift=fx.origin.y>GameUi.Height-170 ? 62 : 130;
            point.y-=Mathf.Min(lift,Mathf.Max(0,fx.origin.y-58))*4*progress*(1-progress);
            return point;
        }
        if(travel>=1)
        {
            float remaining=Mathf.Clamp01(1-(fx.age-fx.FlashTime-CraftFlightTime)/LandTime);
            partySkin.Glow(target,128,hue*new Color(1,1,1,remaining));
            return;
        }
        Vector2 center=Point(t);
        if(pulse>0)
        {
            // 队列通常靠近屏幕底边，光晕随物品升起，飞行时回到原轨迹。
            float inset=Mathf.Min(diameter*.42f,GameUi.Height*.45f);
            center=Vector2.Lerp(center,new Vector2(Mathf.Clamp(center.x,inset,GameUi.Width-inset),
                Mathf.Clamp(center.y,inset,GameUi.Height-inset)),pulse);
            QualityBurst(partySkin,center,grade,diameter,hue,flash);
        }
        if(travel>0)
        {
            float step=Mathf.Min(.014f,7f/Mathf.Max(1,Vector2.Distance(fx.origin,target)));
            for(int i=1;i<=18 && t>step*i;i++)
            {
                float amount=1-i/19f;
                Vector2 trail=Point(t-step*i);
                var tail=hue;
                tail.a=.76f*amount;
                partySkin.Glow(trail,20+29*amount,tail);
                partySkin.Glow(trail,8+13*amount,new Color(1,.97f,.74f,amount));
            }
        }
        float size=Mathf.Lerp(61+(10+grade*5)*pulse,16,t*t);
        if(travel>0) partySkin.Glow(center,size*2.1f,new Color(.13f,.055f,.022f,.86f));
        partySkin.Glow(center,size*(1.25f+grade*.10f),hue);
        if(grade>1) partySkin.Glow(center,size*1.3f,Color.Lerp(hue,Color.white,.44f));
        var face=AtCenter(center,size,size);
        if(!string.IsNullOrEmpty(fx.icon)) DrawWorkshopResource(face,fx.icon);
        if(flash>=1) return;
        if(fx.showQuality && pulse>.26f)
            partySkin.OutlinedValue(center-Vector2.up*(size*.54f+6),20,EquipmentQualityRules.Label(fx.quality),PartySkin.Cream);
        QualityStars(partySkin,center,grade,diameter,hue,flash);
    }

    internal static void QualityBurst(PartySkin skin,Vector2 center,int grade,float diameter,Color hue,float flash)
    {
        float pulse=Mathf.Sin(flash*Mathf.PI);
        float span=diameter*(.7f+.35f*flash+.14f*pulse);
        skin.Glow(center,span,hue*new Color(1,1,1,pulse));
        if(grade>=3)
        {
            var matrix=GUI.matrix;
            try
            {
                GUIUtility.RotateAroundPivot(-12+24*flash,center);
                var ray=Color.Lerp(hue,Color.white,.38f);
                ray.a=pulse*(.24f+grade*.095f);
                GUI.DrawTexture(AtCenter(center,span,span),ForgeRays(),ScaleMode.StretchToFill,true,0,ray,0,0);
                if(grade>=7)
                {
                    GUIUtility.RotateAroundPivot(42-60*flash,center);
                    GUI.DrawTexture(AtCenter(center,span*.8f,span*.8f),ForgeRays(),
                        ScaleMode.StretchToFill,true,0,new Color(1,.94f,.61f,pulse*.83f),0,0);
                }
            }
            finally { GUI.matrix=matrix; }
        }
    }

    internal static void QualityStars(PartySkin skin,Vector2 center,int grade,float diameter,Color hue,float flash)
    {
        float pulse=Mathf.Sin(flash*Mathf.PI);
        // 使用固定轨迹，不消耗制作、掉落或访客的随机数。
        int stars=5+grade*3;
        for(int i=0;i<stars;i++)
        {
            float angle=(i*.618034f+flash*.045f)*Mathf.PI*2;
            var point=center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*(22+flash*diameter*(.29f+.066f*(i%3)));
            var c=Color.Lerp(hue,Color.white,i%2==0?.84f:.35f);
            c.a=pulse;
            float len=(7+grade*1.6f+i%3*3)*pulse;
            skin.Glow(point,len*1.6f,c);
            PartySkin.Fill(AtCenter(point,1.8f,len),c);
            PartySkin.Fill(AtCenter(point,len*.69f,1.8f),c);
        }
    }
}
