using UnityEngine;

internal enum ArtisanMaster { None, Edrick, Bruen, Vera }

internal static class MasterRoster
{
    internal static (string name,string profession,string talent,string effect,string story,int portrait)
        Get(ArtisanMaster id) => id switch
    {
        ArtisanMaster.Edrick => ("埃德里克·霍恩","人类 · 工匠大师","军械宗师",
            "简易装备材料 −10%、产能 −12%。制式装备双产率 +18 个百分点、武装度 +15 个百分点。两类制造经验 +15%，只计一次。",
            "曾任王国第三军团的军械总管。他最得意的作品是一批赶在出征前夜交付的军械，让整支军团换上了新装。",3),
        ArtisanMaster.Bruen => ("布鲁恩·铜须","矮人 · 工匠大师","千锤百炼",
            "精锻可达史诗。精锻成功率 +7、失败保点率 +18、免耗辅料率 +10 个百分点。精锻、凹槽升级和刻印（含扩槽）产能 −10%。",
            "在熔山深处的地下工坊工作了七十余年。他相信即使是一把满是缺口的旧剑，也值得再挥上几锤。",5),
        ArtisanMaster.Vera => ("薇拉·莱恩","人类 · 图纸大师","灵感迸发",
            "每阶首次解锁装备图纸，可从三份随机特性升级图中选一份，永久改造一张同阶已学图纸。每张限改一次，最多三特性。",
            "曾是王都工匠学院最年轻的图纸研究员。她习惯在旧配方旁画满草图，尝试把几种看似不相容的技法融进同一把剑。",6),
        _ => default
    };

    internal static void Apply(GameCharacter smith,ArtisanMaster id)
    {
        smith.master=id;
        smith.displayName=Get(id).name;
        smith.race=id==ArtisanMaster.Bruen ? UnitRace.Dwarf : UnitRace.Human;
    }
}

public sealed partial class GamePlaceholder
{
    internal static ArtisanMaster openingMaster;
    private BlueprintTraits KnownTraits(string id) => blacksmithWorkshop.BlueprintProficiency.GetUpgrades(id).traits;
}

public sealed partial class MainMenuController
{
    private ArtisanMaster chosenMaster=ArtisanMaster.Edrick;

    private void DrawMasterChoice(float width,float height)
    {
        Rect area=Dialog(width,height,Mathf.Min(1140,width-24),Mathf.Min(696,height-24),"选择工匠");
        float w=(area.width-24)/3;
        var text=new GUIStyle(skin.body){wordWrap=true,alignment=TextAnchor.UpperLeft};
        var center=new GUIStyle(skin.heading){alignment=TextAnchor.MiddleCenter};
        for(int i=0;i<3;i++)
        {
            var id=(ArtisanMaster)(i+1);
            var m=MasterRoster.Get(id);
            var card=new Rect(area.x+(w+12)*i,area.y+64,w,area.height-124);
            skin.Panel(card,true);
            if(chosenMaster==id) PartySkin.Fill(new Rect(card.x+5,card.y+2,card.width-10,4),PartySkin.Teal);
            float h=Mathf.Clamp(card.height-354,44,182);
            GamePlaceholder.DrawGuildSprite(new Rect(card.center.x-h/2,card.y+6,h,h),m.portrait);
            float x=card.x+18,y=card.y+h+9;
            GUI.Label(new Rect(x,y,w-36,32),m.name,center);
            GUI.Label(new Rect(x,y+33,w-36,28),m.profession+"   ·   "+m.talent,skin.section);
            GUI.Label(new Rect(x,y+68,w-36,87),m.story,text);
            PartySkin.Fill(new Rect(x,y+154,w-36,1),PartySkin.Rule);
            GUI.Label(new Rect(x,y+164,w-36,102),m.effect,text);
            GUI.Label(new Rect(x,card.yMax-82,w-36,28),
                $"初始 · {ArtisanActions.For(id,false)}     10 级 · {ArtisanActions.For(id,true)}",skin.section);
            if(skin.Button(new Rect(x,card.yMax-48,w-36,36),chosenMaster==id?"已选择":"选择",chosenMaster==id)
                || (Event.current.type==EventType.MouseDown && Event.current.button==0 && card.Contains(Event.current.mousePosition)))
            {
                chosenMaster=id;
                if(Event.current.type==EventType.MouseDown) Event.current.Use();
            }
        }
        GUI.Label(new Rect(area.x,area.yMax-44,area.width-220,40),"每位大师另有一项随机普通特质。开局后无法更换工匠。",skin.body);
        if(GUI.Button(new Rect(area.xMax-200,area.yMax-44,200,42),"确认 · 世界选项",primary)) page=Page.World;
    }
}
