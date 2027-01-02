using System.Linq;
using UnityEngine;
using Skill = ArtisanAction;

public sealed partial class GamePlaceholder
{
    private Skill pendingAction;
    private Skill BlueprintAction => cityTool == CityTool.Blueprints && blacksmithInterfaceOpen &&
        pendingAction is Skill.神来一笔 or Skill.触类旁通 ? pendingAction : Skill.None;
    private static Texture2D artisanActionArt;
    private static readonly RectInt[] actionCells =
    {
        new(24,36,453,432), new(546,9,423,479), new(1038,16,488,470),
        new(47,507,412,494), new(522,517,459,481), new(1021,515,505,485)
    };
    private GUIStyle actionClock;

    internal static void DrawActionMedal(Rect r, Skill skill)
    {
        if (Event.current.type!=EventType.Repaint || skill==Skill.None) return;
        if (!artisanActionArt) artisanActionArt=Resources.Load<Texture2D>("UI/ArtisanActions");
        PartySkin.DrawCutout(r,artisanActionArt,actionCells[(int)skill-1]);
    }

    // 选择工匠和工匠简介使用相同的图标顺序和解锁说明。
    internal static Skill DrawMasterSkills(Rect row,ArtisanMaster master,GUIStyle label)
    {
        float width=row.width/2;
        var hovered=Skill.None;
        for(int slot=0;slot<2;slot++)
        {
            var skill=ArtisanActions.For(master,slot==1);
            var cell=new Rect(row.x+width*slot,row.y,width,row.height);
            DrawActionMedal(new Rect(cell.x,cell.y,cell.height,cell.height),skill);
            if(GUI.enabled && cell.Contains(Event.current.mousePosition)) hovered=skill;
            cell.xMin+=cell.height+3;
            GUI.Label(cell,(slot==0?"初始 · ":$"{ArtisanActions.UnlockLevel} 级 · ")+skill,label);
        }
        return hovered;
    }

    private void DrawArtisanActions(Rect portrait)
    {
        var smith=blacksmithWorkshop.Artisan;
        if (smith==null || smith.master==ArtisanMaster.None) return;
        var actions=blacksmithWorkshop.Actions;
        for (int slot=0;slot<2;slot++)
        {
            var skill=ArtisanActions.For(smith.master,slot==1);
            var cell=ArtisanSkillSlot(portrait,slot);
            bool locked=slot==1 && smith.level<ArtisanActions.UnlockLevel;
            int cd=actions.Remaining(skill);
            bool ready=actions.Ready(smith,skill);
            bool hover=GUI.enabled && (Event.current.mousePosition-cell.center).sqrMagnitude<cell.width*cell.width*.226f;
            string active=actions.ActiveLabel(skill);
            if (hover)
            {
                string state=locked ? "工匠 10 级解锁" : ready ? "点击使用" : $"还需 {cd} 回合";
                craftTip=$"{skill}  ·  冷却 {ArtisanActions.Cooldown(skill)} 回合\n{ArtisanActions.Description(skill)}\n"+
                    (active==null ? state : "本回合生效中 · "+active+"\n"+state);
            }
            if (active!=null || hover && ready)
                partySkin.Glow(cell.center,cell.width*1.65f,active==null?PartySkin.Gold:PartySkin.Teal);
            var tint=GUI.color;
            if (!ready && active==null) GUI.color*=new Color(.45f,.45f,.49f,.91f);
            DrawActionMedal(PartySkin.Inset(cell,hover && ready ? 6 : 8),skill);
            GUI.color=tint;
            if (!ready)
            {
                actionClock??=PartySkin.Label(14,CountdownInk,true,true);
                var tag=AtCenter(new Vector2(cell.center.x,cell.yMax-10),38,18);
                ShopFill(tag,active!=null ? PartySkin.Teal : Walnut,6);
                GUI.Label(tag,locked ? "Lv10" : active!=null ? "生效" : cd.ToString(),actionClock);
            }
            if (!ready || !ClickPart(cell,hover)) continue;
            if (skill is Skill.神来一笔 or Skill.触类旁通)
            {
                OpenCityTool(CityTool.Blueprints);
                selectedBlueprintTypeFilter=-1;
                blueprintGalleryScroll=blueprintDetailScroll=Vector2.zero;
            }
            else shopOverlay=ShopOverlay.Master;
            pendingAction=skill;
            craftTip=null;
        }
    }

    private void CommitAction(BlacksmithFunction? station=null,EquipmentDefinition gear=null,
        BlueprintTrack track=BlueprintTrack.Material,int level=0)
    {
        if (!blacksmithWorkshop.Actions.Activate(blacksmithWorkshop,pendingAction,station,gear?.id,track,level)) return;
        string target=station.HasValue ? BlacksmithFunctionRules.StationTitle(station.Value)+"产能 +50%" :
            gear!=null ? gear.displayName : "本回合生效";
        shopNotice=$"{pendingAction}  ·  {target}";
        shopNoticeUntil=Time.unscaledTime+3;
        pendingAction=Skill.None;
        shopOverlay=ShopOverlay.None;
        if (cityTool==CityTool.Blueprints) CloseCityTool();
        SavePlayerTeams();
    }

    private void DrawActionDialog(Rect view)
    {
        var panel=AtCenter(view.center,594,272);
        StockLedger.Board(panel,panel.y+112,panel.yMax-98);
        if (PageCloseButton(panel)) {pendingAction=Skill.None;shopOverlay=ShopOverlay.None;return;}
        DrawActionMedal(new Rect(panel.x+28,panel.y+25,88,88),pendingAction);
        GUI.Label(new Rect(panel.x+136,panel.y+32,315,34),pendingAction.ToString(),partySkin.heading);
        GUI.Label(new Rect(panel.x+136,panel.y+71,344,28),$"冷却 {ArtisanActions.Cooldown(pendingAction)} 回合",partySkin.body);
        GUI.Label(new Rect(panel.x+32,panel.y+120,530,52),ArtisanActions.Description(pendingAction),partySkin.body);
        if (pendingAction==Skill.百工齐作)
        {
            int i=0;
            foreach (var station in BlacksmithFunctionRules.Stations)
            {
                int normal=blacksmithWorkshop.NormalCapacity(station);
                var rect=new Rect(panel.x+22+185*i++,panel.y+183,176,65);
                if (partySkin.Button(rect,"",true)) CommitAction(station);
                DrawBenchIcon(new Rect(rect.x+7,rect.y+12,40,40),station);
                GUI.Label(new Rect(rect.x+48,rect.y+5,124,26),BlacksmithFunctionRules.StationTitle(station),partySkin.onJade);
                GUI.Label(new Rect(rect.x+48,rect.y+31,124,26),$"{normal} → {ArtisanActions.Boosted(normal)}",partySkin.onJade);
            }
        }
        else if (partySkin.Button(AtCenter(new Vector2(panel.center.x,panel.y+215),212,46),"确认启用",true))
            CommitAction();
    }

    private void DrawStudyDialog(Rect view,EquipmentDefinition gear)
    {
        var tracker=blacksmithWorkshop.BlueprintProficiency;
        float points=tracker.GetMasteryPoints(gear.id);
        int related=EquipmentRegistry.Definitions.Count(d=>d!=gear && d.category==gear.category && tracker.IsUnlocked(d.id)
            && tracker.GetMasteryPoints(d.id)<BlueprintProficiencyTracker.MasteryLimit);
        var panel=AtCenter(view.center,556,290);
        ShopFill(view,new Color(0,0,0,.58f));
        StockLedger.Board(panel,panel.y+83,panel.yMax-80);
        if (PageCloseButton(panel)) {blueprintUpgradeOpen=false;return;}
        DrawActionMedal(new Rect(panel.x+24,panel.y+16,65,65),Skill.触类旁通);
        GUI.Label(new Rect(panel.x+105,panel.y+30,304,32),"触类旁通  ·  "+gear.displayName,partySkin.heading);
        DrawPlanArt(new Rect(panel.x+30,panel.y+91,108,108),GetEquipmentIcon(gear),gear.id);
        float after=Mathf.Min(BlueprintProficiencyTracker.MasteryLimit,points+ArtisanActions.MainStudy);
        GUI.Label(new Rect(panel.x+160,panel.y+92,374,30),$"熟练度    {points:0.##} → {after:0.##} / 100",partySkin.section);
        GUI.Label(new Rect(panel.x+160,panel.y+130,368,65),$"另有 {related} 张「{gear.category}」图纸各增加 {ArtisanActions.RelatedStudy} 点熟练度，最高 100 点。",partySkin.body);
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && after>points;
        if (partySkin.Button(new Rect(panel.center.x-105,panel.yMax-66,210,42),after>points?"确认研习":"该图纸熟练度已满",true))
            CommitAction(gear:gear);
        GUI.enabled=enabled;
    }
}
