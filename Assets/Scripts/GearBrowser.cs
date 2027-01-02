using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// 只用于反序列化旧版 WorldActivities，旧引用在加载后释放。
internal sealed class SalesPolicy
{
    internal int ceiling = -1, reserve = 1;
    internal bool rare = true, contracts = true;
    internal HashSet<InventoryItem> automatic = new(), excluded = new();

}

internal sealed class GearBrowser
{
    internal bool open;
    internal PlayerTeamSystem rosters;
    internal Func<EquipmentItem, bool> needed;
    private Vector2 scroll;
    private int rank, quality, points, arms, gem, rune, decor, task, set;
    private GameUnit unit;
    private GameCharacter hero;

    internal bool Filtering => rank+quality+points+arms+gem+rune+decor+task+set > 0 || unit != null || hero != null;
    internal void Reset()
    {
        open = false;
        scroll = Vector2.zero;
        rank = quality = points = arms = gem = rune = decor = task = set = 0;
        unit = null;
        hero = null;

    }

    private static bool Test(int value, bool yes) => value == 0 || (value == 1) == yes;

    // 图鉴仅在涉及成品属性时要求仓库有匹配的实物。位阶、交货目标和栏位能直接按图纸判断。
    internal bool RequiresStock => quality + points + arms + gem + rune + decor + set > 0;

    internal bool MatchesPlan(int tier, bool requested, Func<UnitEquipmentSlot,bool> accepts) =>
        (rank==0 || rank==tier) && Test(task,requested) &&
        (unit==null || unit.equipmentSlots.Exists(s=>s.Remaining(unit.formationCount)>0 && accepts(s))) &&
        (hero==null || hero.equipmentSlots.Exists(s=>accepts(s)));

    internal bool Matches(EquipmentItem item)
    {
        if (!Filtering) return true;
        if (item == null || rank > 0 && item.rank != rank ||
            quality > 0 && (int)item.quality != quality - 1 ||
            points > 0 && Math.Min(6, item.processingPoints) != points - 1 ||
            !Test(gem, item.socketedGems.Count > 0) || !Test(rune, item.socketedRunes.Count > 0) ||
            !Test(decor, item.decorationStyleRank > 0) || task > 0 && !Test(task, needed(item))) return false;
        if (set == 1 && item.DecorationStyle == null || set >= 2 &&
            item.decorationStyleId != DecorationRegistry.Styles[set - 2].id) return false;
        float value = EquipmentQualityRules.CalculateArmamentPercent(item.rank, item.quality, item.rank, EquipmentQuality.Fine) + item.traits.Armament;
        if (unit != null)
        {
            var slot = unit.equipmentSlots.Find(s => s.Remaining(unit.formationCount) > 0 && s.Accepts(item));
            if (slot == null || item.isBroken) return false;
            value = slot.Contribution(item);
        }
        if (hero != null && (item.isBroken || !hero.equipmentSlots.Exists(s => s.Accepts(item)))) return false;
        return arms == 0 || value >= (arms-1)*20;
    }

    internal void Draw(Rect panel, PartySkin skin, bool catalog=false)
    {
        float x = panel.x+20, w = panel.width-40;
        GUI.Label(new Rect(x, panel.y+12,w-210,32),"装备筛选",skin.heading);
        if (GamePlaceholder.WorkshopChoice(new Rect(x+w-200,panel.y+12,94,32),"重置筛选"))
        {
            Reset();
            open = true;
        }
        if (GamePlaceholder.WorkshopChoice(new Rect(x+w-98,panel.y+12,98,32),"返回装备")) open = false;
        Rect view = new Rect(x,panel.y+58,w,panel.height-72);
        float width = w-20, half = width*.5f;
        scroll = GUI.BeginScrollView(view,scroll,new Rect(0,0,width,272));
        int Field(int row,int col,string title,int value,int size,Func<int,string> text,bool wide=false)
        {
            float left = col*half, right = left+(wide ? width : half)-8, y = row*38;
            GUI.Label(new Rect(left,y,98,32),title,skin.caption);
            if (GamePlaceholder.WorkshopChoice(new Rect(left+96,y,32,32),"‹")) value=(value+size-1)%size;
            GUI.Label(new Rect(left+128,y,right-left-160,32),text(value),skin.center);
            if (GamePlaceholder.WorkshopChoice(new Rect(right-32,y,32,32),"›")) value=(value+1)%size;
            return value;
        }
        string Quality(int v) => v == 0 ? "不限" : EquipmentQualityRules.Label((EquipmentQuality)(v-1));
        string YesNo(int v) => v == 0 ? "不限" : v == 1 ? "有" : "无";
        rank = Field(0,0,"装备位阶",rank,8,v=>v==0?"不限":v+" 阶");
        quality = Field(0,1,"装备品质",quality,10,Quality);
        points = Field(1,0,"剩余强化点",points,8,v=>v==0?"不限":v==7?"6 及以上":(v-1).ToString());
        arms = Field(1,1,"最低武装度",arms,12,v=>v==0?"不限":((v-1)*20)+"%");
        gem = Field(2,0,"镶嵌宝石",gem,3,YesNo);
        rune = Field(2,1,"附魔符文",rune,3,YesNo);
        decor = Field(3,0,"已有装饰",decor,3,YesNo);
        task = Field(3,1,"已接交货单",task,3,v=>v==0?"不限":v==1?"满足":"不满足");
        set = Field(4,0,"装饰套装",set,DecorationRegistry.Styles.Count+2,
            v=>v==0?"不限":v==1?"任意套装":DecorationRegistry.Styles[v-2].displayName,true);
        var actors = new List<(string name,GameUnit u,GameCharacter h)> { ("不限部队",null,null) };
        foreach (var team in rosters.Teams)
        {
            int number = 0;
            foreach (var u in team.Units.Members)
                actors.Add(($"{team.Name} · 编队 {++number} · {u.displayName}",u,null));
            foreach (var h in team.Characters.Members)
                if (h.Role == CharacterRole.Hero) actors.Add(($"{team.Name} · {h.displayName}",null,h));
        }
        int current = actors.FindIndex(a=>a.u == unit && a.h == hero);
        int next = Field(5,0,"可装备给",Math.Max(0,current),actors.Count,v=>actors[v].name,true);
        (_,unit,hero) = actors[next];
        GUI.Label(new Rect(0,226,width,30),catalog
            ? "位阶、交货单和部队可直接筛选图纸。选择品质、强化点、武装度、镶嵌或装饰条件后，仅显示基地仓库中有符合条件成品的图纸。"
            : "类别在装备页用图标选择。普通编队按空缺装备栏计算武装度，其他情况按同阶优质折算。",skin.caption);
        GUI.EndScrollView();
    }
}
