using System.Collections.Generic;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    // 按图纸编号记住选择，筛选或按可造数量重排时不会选中同一格的新图纸。
    private string selectedForgePlan;
    private const float ForgeCardSplit = .52f;
    private List<EquipmentDefinition> steadyForgePlans;
    private Rect steadyForgeButtons;
    private static float ForgeDivider(Rect card) => Mathf.Round(card.y+card.height*ForgeCardSplit);
    private string selectedGemPlan;
    private string guidedForgePlan;

    static readonly string[] CardLevels={"I","II","III","IV","V","VI","VII"};
    static readonly Color32[] Enamel={
        new(95,91,85,255),new(45,114,73,255),new(41,105,156,255),new(119,67,159,255),
        new(175,93,24,255),new(153,37,41,255),new(58,30,82,255)};
    static readonly Color32[] CardPool={
        new(183,154,112,255),new(85,176,92,255),new(57,159,215,255),new(160,105,210,255),
        new(251,169,41,255),new(225,72,62,255),new(140,73,183,255)};
    private readonly Texture2D[] pools=new Texture2D[7],rankSeals=new Texture2D[7];
    private GUIStyle rankName;
    private static GUIStyle ribbonName;
    static Color CardTint(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
    // 光晕位于图标下方。阶位取色不影响物品原图、特性圆环或原料。
    static Texture2D GradeWell(int rank)
    {
        const int side=96;
        var tex=new Texture2D(side,side,TextureFormat.RGBA32,true);
        var pixels=new Color32[side*side];
        for(int i=0;i<pixels.Length;i++)
        {
            float x=((i%side+.5f)/side-.5f)*2;
            float y=((i/side+.5f)/side-.5f)*2;
            float r=Mathf.Sqrt(x*x+y*y);
            if(r>1)continue;
            float angular=Mathf.Atan2(y,x);
            float beam=Mathf.Pow(Mathf.Abs(Mathf.Cos(angular*11+.4f)),8)*Mathf.SmoothStep(0,1,r);
            Color c=Color.Lerp(Color.white, CardPool[rank-1],Mathf.Clamp01(.03f+1.02f*r*r));
            if(rank==7)c=Color.Lerp(c,CardTint(0xffce60),Mathf.Clamp01((r-.88f)*11));
            c=Color.Lerp(c,CardTint(0xfff0b8),beam*(rank>4?.20f:.08f));
            c.a=Mathf.Clamp01((1-r)*190)*(.13f+.65f*r*r);
            pixels[i]=c;
        }
        tex.SetPixels32(pixels);tex.wrapMode=TextureWrapMode.Clamp;tex.Apply(true,true);
        return tex;
    }
    static Texture2D GradeSeal(int rank)
    {
        const int side=192;
        var tex=new Texture2D(side,side,TextureFormat.RGBA32,true);
        var pixels=new Color32[side*side];
        for(int i=0;i<pixels.Length;i++)
        {
            float x=(i%side+.5f)/side, y=(i/side+.5f)/side;
            float a=Mathf.Abs(x-.5f);
            float d=Mathf.Min(.46f-a,Mathf.Min(.95f-y,y-.025f-a*.47f));
            d=Mathf.Min(d,.87f-y+.15f-(a-.34f));
            if(d<0) continue;
            Color c=Enamel[rank-1];
            c=Color.Lerp(c,CardTint(0x221423),.34f*(1-y));
            c=Color.Lerp(c,Color.white,.19f*y*y);
            if(d<.023f)c=CardTint(0x452313);
            else if(d<.047f)c=CardTint(0xffecac);
            else if(d<.084f)c=Color.Lerp(CardTint(0x92542c),CardTint(0xffcd67),y);
            else if(d<.112f)c=CardTint(0x66381c);
            else if(d<.127f)c=CardTint(0xf2ce7a);
            else if(y>.70f)c=Color.Lerp(c,Color.white,.10f);
            else if(y<.245f && Mathf.Abs(x-.5f)+Mathf.Abs(y-.20f)<.05f)c=CardTint(0xffdf87);
            pixels[i]=c;
        }
        tex.SetPixels32(pixels);tex.wrapMode=TextureWrapMode.Clamp;tex.Apply(true,true);
        return tex;
    }


    private static void CardLetter(Rect cell,string text,GUIStyle font)
    {
        var previous=GUI.color;
        GUI.color=previous*CardTint(0x2b130c);
        GUI.Label(new Rect(cell.x+1,cell.y+1,cell.width,cell.height),text,font);
        GUI.color=previous*CardTint(0xffefc0);
        GUI.Label(cell,text,font);
        GUI.color=previous;
    }

    private void DrawCardImage(Rect card,Rect picture,Texture2D texture,int rank,BlueprintTraits traits)
    {
        if(Event.current.type!=EventType.Repaint) return;
        int level=Mathf.Clamp(rank,1,7)-1;
        float w=card.width;
        float radius=WorkshopCards.Rim(w);
        var halo=AtCenter(picture.center,radius*1.94f,radius*1.94f);
        GUI.DrawTexture(halo,pools[level]??=GradeWell(level+1));
        DrawCardRank(card,rank);
        BlueprintArt.DrawInFrame(picture,texture,traits,radius);
    }

    private void DrawCardRank(Rect card,int rank)
    {
        if(Event.current.type!=EventType.Repaint) return;
        int level=Mathf.Clamp(rank,1,7)-1;
        float size=Mathf.Max(17,card.width*.178f);
        if(card.width<130) size=Mathf.Max(17,card.width*.24f);
        float x=card.x+card.width*.012f;
        var seal=new Rect(x,card.y-card.width*.003f,size,size*1.04f);
        GUI.DrawTexture(seal,rankSeals[level]??=GradeSeal(level+1));
        rankName??=PartySkin.Label(15,Color.white,true,true);
        rankName.fontSize=Mathf.Clamp(Mathf.RoundToInt(size*(level==6?.40f:.46f)),9,17);
        seal.y-=size*.055f;
        CardLetter(seal,CardLevels[level],rankName);
    }

    private static void DrawRibbonName(Rect title,string name)
    {
        if(Event.current.type!=EventType.Repaint) return;
        ribbonName??=PartySkin.Label(16,Color.white,true,true);
        ribbonName.fontSize=16;
        var text=new GUIContent(name);
        while(ribbonName.fontSize>10 && ribbonName.CalcSize(text).x>title.width)
            ribbonName.fontSize--;
        CardLetter(title,name,ribbonName);
    }

    private void DrawForgeBackdrop(Rect rect)
    {
        if(Event.current.type!=EventType.Repaint) return;
        workshopInterior ??= Resources.Load<Texture2D>("UI/Town/shopBG");
        var area=PartySkin.Inset(rect,3);
        if(workshopInterior) GUI.DrawTexture(area,workshopInterior,ScaleMode.ScaleAndCrop);
        Color shade=Color.Lerp(PartySkin.Dark,Color.black,.50f);
        shade.a=.46f;
        PartySkin.Fill(area,shade,4);
    }

    private void DrawForgeCardFace(Rect card,bool highlight,bool selected)
    {
        if(Event.current.type!=EventType.Repaint) return;
        PartySkin.Fill(new Rect(card.x+2,card.y+4,card.width,card.height),new Color32(20,11,5,146),7);
        if(highlight && !selected) PartySkin.Fill(PartySkin.Inset(card,-2),PartySkin.Gold,7);
        WorkshopCards.Paint(card);
    }

    private void DrawForgeShelf(Rect rect,List<EquipmentDefinition> plans,BlacksmithFunction function,List<GemDefinition> gems)
    {
        var viewport=PartySkin.Inset(rect,3);
        const float gap=12;
        float across=viewport.width-19;
        float width=PlanWidth(rect.width,out int columns);
        float height=Mathf.Round(width*1.875f);
        float pitch=height+gap;
        int count=gems?.Count??plans.Count;
        int rows=(count+columns-1)/columns;
        float start=(across-columns*(width+gap)+gap)*.5f;
        var content=new Rect(0,0,across,Mathf.Max(viewport.height,rows*pitch+11));
        string lessonId=Learning ? LessonRecipe : null;
        string guide=gems==null && Teaching && function==LessonStation ? Recipe : null;
        if(gems==null && Learning) guide=lessonId;
        if(guide!=null && guide!=guidedForgePlan)
        {
            int target=plans.FindIndex(d=>d.id==guide);
            if(target>=0)
            {
                blacksmithOperationScroll.y=target/columns*pitch;
                if(!Learning) selectedForgePlan=guide;
            }
        }
        guidedForgePlan=guide;
        blacksmithOperationScroll.y=Mathf.Clamp(blacksmithOperationScroll.y,0,content.height-viewport.height);
        bool pointer=GUI.enabled && viewport.Contains(Event.current.mousePosition);
        blacksmithOperationScroll=GUI.BeginScrollView(viewport,blacksmithOperationScroll,content);
        for(int i=0;i<count;i++)
        {
            var card=new Rect(start+i%columns*(width+gap),11+i/columns*pitch,width,height);
            if(card.yMax<blacksmithOperationScroll.y || card.y>blacksmithOperationScroll.y+viewport.height) continue;
            bool hovered=pointer && card.Contains(Event.current.mousePosition);
            var header=Rect.MinMaxRect(card.x+3,card.y+3,card.xMax-3,ForgeDivider(card));
            var picture=WorkshopCards.Art(card);
            bool onImage=hovered && header.Contains(Event.current.mousePosition);
            var gear=gems==null ? plans[i] : null;
            var gem=gems?[i];
            string id=gear?.id??gem.id;
            bool selected=id==(gear!=null ? selectedForgePlan : selectedGemPlan);
            DrawForgeCardFace(card,hovered,selected);
            if(Learning && gear?.id==lessonId && picture.center.y>=blacksmithOperationScroll.y && picture.center.y<blacksmithOperationScroll.y+viewport.height) Mark(Hint.Card,picture);
            if(gear!=null) DrawBlacksmithBlueprintCard(card,picture,gear,function,hovered,onImage);
            else DrawBlacksmithGemBlueprintCard(card,picture,gem,hovered,onImage);
            if(selected) WorkshopCards.Selection(card);
            // 收藏及材料追踪已先处理点击。卡牌只更新选择，所有下单操作集中在右栏。
            var input=Event.current;
            if(!hovered || input.type!=EventType.MouseDown || input.button!=0) continue;
            if(gear!=null) selectedForgePlan=id;
            else selectedGemPlan=id;
            blacksmithNotice=null;
            input.Use();
        }
        GUI.EndScrollView();
    }

    private static Rect ForgeButtons(Rect box)=>new(box.x,box.yMax-47,box.width,47);

    // 工坊左栏和右栏共用一把尺，详情头部会随列数重排。
    private static float PlanWidth(float shelf,out int columns)
    {
        float across=shelf-37;
        columns=Mathf.Max(1,Mathf.FloorToInt((across+12)/186));
        return Mathf.Min(194,Mathf.Floor((across-12*(columns-1))/columns));
    }

    private float detailImageSide=182;
    private float DetailHeight=>detailImageSide+55;
    private Rect DetailFrame(Rect box)=>new Rect(box.center.x-detailImageSide*.5f,box.y,detailImageSide,detailImageSide);

    // 图像、名称与属性行依次居中，回收和其他工艺共用同一布局。
    private Rect DetailIdentity(Rect box,string name,string kind,float statsWidth,float height=26)
    {
        DetailName(new Rect(box.x,box.y+detailImageSide,box.width,26),name);
        var label=new Rect(box.x,box.y+detailImageSide+27,box.width-statsWidth,height);
        var text=new GUIContent(kind);
        var style=partySkin.center.CalcSize(text).x>label.width-4 ? partySkin.small : partySkin.center;
        GUI.Label(label,text,style);
        return new Rect(box.xMax-statsWidth,label.y,statsWidth,height);
    }

    private Rect DrawPlanPortrait(Rect frame,string id,int rank,Texture2D image,EquipmentItem item=null)
    {
        if(Event.current.type!=EventType.Repaint) return frame;
        if(item!=null)
        {
            StockLedger.Slot(frame,hover:GUI.enabled && frame.Contains(Event.current.mousePosition));
            inventory.DrawEquipmentSlot(partySkin,frame,item,image,showKind:false);
            return frame;
        }
        var art=WorkshopCards.Picture(frame);
        DrawCardImage(frame,art,image,rank,KnownTraits(id));
        return frame;
    }

    private Rect DetailPortrait(Rect box,EquipmentDefinition gear,GemDefinition gem,EquipmentItem item=null)
    {
        string id=gear?.id??gem.id;
        var frame=DetailFrame(box);
        var image=gear==null?GetItemIcon(id):GetEquipmentIcon(gear);
        DrawPlanPortrait(frame,id,gear?.rank??gem.rank,image,item);
        if(GUI.enabled && frame.Contains(Event.current.mousePosition) && item!=null)
            workshopHover=item.ToInventoryItem();
        return frame;
    }

    private GUIStyle fittedDetail;
    private void DetailName(Rect area,string name)
    {
        fittedDetail??=PartySkin.Label(19,Color.white,true,true);
        var content=new GUIContent(name);
        fittedDetail.fontSize=19;
        fittedDetail.wordWrap=false;
        while(fittedDetail.fontSize>13 && fittedDetail.CalcSize(content).x>area.width) fittedDetail.fontSize--;
        fittedDetail.wordWrap=true;
        PartySkin.Tint(fittedDetail,PartySkin.Ink);
        GUI.Label(area,content,fittedDetail);
        if(GUI.enabled && area.Contains(Event.current.mousePosition)) craftTip=name;
    }

    private void DrawForgeHeader(Rect box,EquipmentDefinition gear,GemDefinition gem,int value,int available)
    {
        DetailPortrait(box,gear,gem);
        string label=gear!=null ? $"{gear.displayName}  ·  {gear.rank}阶 {gear.TypeLabel}" : $"{gem.displayName}  ·  {gem.rank}阶 宝石";
        DetailName(new Rect(box.x,box.y+detailImageSide,box.width,26),label);
        RecipeAmounts(new Rect(box.x,box.y+detailImageSide+27,box.width,36),gear?.id??gem.id,available,value);
    }

    private void DrawForgeSkill(Rect line,string id,string name,int level,GameCharacter worker)
    {
        var art=new Rect(line.x,line.y,line.height,line.height);
        var node=ProductionSkillTreeRegistry.FindNode(id);
        if(node!=null) DrawProductionIcon(art,node,level);
        else partySkin.DrawEmblem(art,PartySkin.Emblem.Book);
        int have=worker?.GetSkillLevel(id,SkillType.Production)??0;
        GUI.Label(new Rect(art.xMax+6,line.y,line.width-art.width-6,line.height),
            $"{name}   {have}/{level}",partySkin.body);
        if(GUI.enabled && line.Contains(Event.current.mousePosition))
            craftTip=$"{name}    当前 {have} 级    需要 {level} 级";
    }

    private int DrawForgeActions(Rect row,bool ready,int available)
    {
        int result=0;
        bool enabled=GUI.enabled;
        bool canMake=enabled && ready && available>0;
        for(int i=0;i<3;i++)
        {
            var cell=BatchCell(row,i);
            int batch=i==0?1:i==1?5:10;
            if(Event.current.type==EventType.Repaint)
            {
                bool hover=canMake && cell.Contains(Event.current.mousePosition);
                var old=GUI.color;
                var center=cell.center-Vector2.right*6;
                if(hover) partySkin.Glow(center,80,new Color(1,.72f,.21f,.92f));
                if(!canMake) GUI.color*=new Color(.75f,.7f,.66f,.69f);
                float size=Mathf.Min(hover?60:55,row.height+(hover?3:0));
                WorkshopCards.ActionIcon(AtCenter(center,size,size),false);
                GUI.color=old;
                partySkin.OutlinedValue(new Vector2(cell.center.x+17,cell.yMax-14),28,"+"+batch,new Color32(255,241,174,255));
            }
            GUI.enabled=canMake;
            if(GUI.Button(cell,GUIContent.none,GUIStyle.none)) result=Mathf.Min(batch,available);
            GUI.enabled=enabled;
        }
        return result;
    }

    private void DrawForgeDetails(Rect box,EquipmentDefinition gear,BlacksmithFunction function,List<EquipmentDefinition> plans)
    {
        var shop=blacksmithWorkshop;
        var stats=BlueprintBaseStats(gear,shop.BlueprintProficiency.GetUpgrades(gear.id),false,out int value);
        int mask=GetBlacksmithMaterialQualityMask(gear.id);
        bool ready=shop.CanEnqueueBlueprint(function,gear,inventory,mask,out int available,out string reason);
        DrawForgeHeader(box,gear,null,value,ready?available:0);
        var buttons=new Rect(box.x,box.yMax-60,box.width,60);
        var options=new Rect(box.x,buttons.y-58,box.width,42);
        float baseY=box.y+DetailHeight+12;
        // 两行属性、两行技能和一行提示。行高只取决于面板尺寸。
        float pitch=Mathf.Min(28,(options.y-baseY-22)/4);
        int index=0;
        float half=box.width*.5f;
        stats.VisitParts((label,amount)=>
        {
            StatValue(new Rect(box.x+index%2*half,baseY+index/2*pitch,half,pitch),label,amount);
            index++;
        });
        if(index==0) GUI.Label(new Rect(box.x,baseY,box.width,30),"无属性加成",partySkin.body);
        var worker=shop.StationSkills(function);
        float top=baseY+pitch*2;
        int skill=0;
        foreach(var req in gear.craftRequirements)
        {
            if(req.isTool) continue;
            DrawForgeSkill(new Rect(box.x+skill%2*half,top+skill/2*pitch,half,Mathf.Min(pitch,26)),req.id,req.displayName,req.level,worker);
            skill++;
        }
        bool high=blacksmithPreferHighQualityMaterials.Contains(gear.id);
        if(!ready)
        {
            var hint=new Rect(box.x,options.y-22,box.width,22);
            GUI.Label(hint,reason,partySkin.hint);
            if(GUI.enabled && hint.Contains(Event.current.mousePosition)) craftTip=reason;
        }
        CraftIcons(options,gear.id,mask);
        GuideCraft(BatchCell(buttons,0),gear);
        if(ready && available>0) Mark(Hint.Make,BatchCell(buttons,0));
        if(ready && available>0) Mark(Hint.Ten,BatchCell(buttons,2));
        Mark(Hint.Five,BatchCell(buttons,1));
        int quantity=DrawForgeActions(buttons,ready,available);
        if(!ready && GUI.enabled && buttons.Contains(Event.current.mousePosition)) craftTip=reason;
        if(quantity<=0 || !shop.TryEnqueueBlueprint(function,gear,inventory,mask,high,out blacksmithNotice,quantity)) return;
        // 连点直到移开时再刷新列表，防止材料耗尽后对另一张图纸下单。
        steadyForgePlans=plans;
        steadyForgeButtons=buttons;
    }

    private void DrawGemPlanDetails(Rect box,GemDefinition gem)
    {
        bool ready=blacksmithWorkshop.CanEnqueueGemBlueprint(gem,inventory,out int available,out var reason);
        DrawForgeHeader(box,null,gem,gem.value,ready?available:0);
        var ability=gem.ability;
        var skillText=ability.DescriptionParts();
        var button=ForgeButtons(box);
        float start=box.y+DetailHeight+12;
        var skillBox=new Rect(box.x,start,box.width,Mathf.Min(124,button.y-start-88));
        partySkin.DrawEmblem(new Rect(box.x,skillBox.y,34,34),PartySkin.Emblem.Gem);
        GUI.Label(new Rect(box.x+41,skillBox.y,box.width-41,34),"宝石技能  ·  "+ability.art,partySkin.section);
        GUI.Label(new Rect(box.x,skillBox.y+35,box.width,26),skillText.condition,partySkin.body);
        var bonus=new Rect(box.x,skillBox.y+62,box.width,skillBox.height-62);
        var style=partySkin.body.CalcHeight(new GUIContent(skillText.bonus),bonus.width)>bonus.height ? partySkin.hint : partySkin.body;
        GUI.Label(bonus,skillText.bonus,style);
        if(GUI.enabled && skillBox.Contains(Event.current.mousePosition)) craftTip=ability.ScalingLabel;
        var stock=inventory.GetItems();
        var target=gemSocketReference==null?null:stock.Find(i=>i.equipment?.instanceId==gemSocketReference)?.equipment;
        if(target==null && gemSocketReference!=null)
            foreach(var pair in WornAtBase())
                if(pair.slot.equippedItem.instanceId==gemSocketReference) {target=pair.slot.equippedItem;break;}
        int current=0;
        if(target==null)
        {
            foreach(var item in stock)
                if(item.equipment!=null && item.equipment.SocketedGem==null)
                    current=Mathf.Max(current,item.equipment.SocketLevel);
        }
        else current=target.SocketLevel;
        var socketInfo=new Rect(box.x,skillBox.yMax+3,box.width,27);
        string context=target==null?"库存最高空槽":"当前装备凹槽";
        GUI.Label(socketInfo,$"{context} {current} 级    宝石需要 {gem.RequiredSocketLevel} 级",partySkin.section);
        if(GUI.enabled && socketInfo.Contains(Event.current.mousePosition))
            craftTip=target==null?"仓库中未镶嵌宝石的装备所拥有的最高凹槽等级。":WorkshopName(target)+$"    凹槽 {current} 级";
        var workers=blacksmithWorkshop.StationSkills(BlacksmithFunction.Processing);
        float y=skillBox.yMax+34;
        foreach(var skill in gem.skillRequirements)
        {
            DrawForgeSkill(new Rect(box.x,y,box.width,28),skill.id,skill.displayName,skill.level,workers);
            y+=30;
        }
        if(!ready)
        {
            float height=Mathf.Min(54,Mathf.Max(0,button.y-y-4));
            GUI.Label(new Rect(box.x,button.y-height-4,box.width,height),reason,partySkin.hint);
        }
        if(OrderButton(button,OrderArt.PickGem,"选择合成原料",0)) OpenGemPicker(gem);
    }
}
