using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// 仅自动管理规则接管的上架记录。手动撤销对这件装备有效，重新应用规则时重置。
internal sealed class SalesPolicy
{
    internal int ceiling = -1, reserve = 1;
    internal bool rare = true, contracts = true;
    internal HashSet<InventoryItem> automatic = new(), excluded = new();

    internal void Manual(InventoryItem entry, bool listed)
    {
        if (entry?.equipment == null) return;
        automatic.Remove(entry);
        if (!listed && ceiling >= 0) excluded.Add(entry);
        else excluded.Remove(entry);
    }

    internal void Apply(InventorySystem bag, Func<EquipmentItem, bool> needed)
    {
        var counter = bag.Counter;
        if (counter == null || ceiling < 0 && automatic.Count == 0) return;
        var gear = bag.GetItems().Where(x => x.equipment != null).ToList();
        var keep = new HashSet<InventoryItem>();
        excluded.RemoveWhere(x => !gear.Contains(x));
        if (ceiling >= 0)
        {
            foreach (var group in gear.GroupBy(x => EquipmentRegistry.CanonicalId(x.equipment.definitionId)))
            {
                // 手动上架的物品不算保留库存。优先售出低品质、低价值的多余成品。
                var stock = group.Where(x => !counter.IsListed(x) || automatic.Contains(x)).ToList();
                int sellable = Math.Max(0, stock.Count - reserve);
                foreach (var x in stock.OrderBy(x => x.equipment.quality).ThenBy(x => x.equipment.SalePrice))
                {
                    if (sellable == 0) break;
                    var item = x.equipment;
                    if (item.isLocked || item.isBroken || excluded.Contains(x) || (int)item.quality > ceiling ||
                        rare && item.quality >= EquipmentQuality.Legendary || contracts && needed(item)) continue;
                    keep.Add(x);
                    sellable--;
                }
            }
        }
        foreach (var x in automatic) if (!keep.Contains(x)) counter.Withdraw(x);
        foreach (var x in keep) counter.AutoList(x);
        automatic = keep;
    }
}

internal sealed class GearBrowser
{
    internal bool open;
    internal PlayerTeamSystem rosters;
    internal Func<EquipmentItem, bool> needed;
    internal SalesPolicy rules;
    internal Action apply;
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
        float value = EquipmentQualityRules.CalculateArmamentPercent(item.rank, item.quality, item.rank, EquipmentQuality.Fine);
        if (unit != null)
        {
            var slot = unit.equipmentSlots.Find(s => s.Remaining(unit.formationCount) > 0 && s.Accepts(item));
            if (slot == null || item.isBroken) return false;
            value = slot.Contribution(item);
        }
        if (hero != null && (item.isBroken || !hero.equipmentSlots.Exists(s => s.Accepts(item)))) return false;
        return arms == 0 || value >= (arms-1)*20;
    }

    internal void Draw(Rect panel, PartySkin skin, GUIStyle button)
    {
        float x = panel.x+20, w = panel.width-40;
        GUI.Label(new Rect(x, panel.y+12,w-210,32),"装备筛选与自动待售",skin.heading);
        if (GUI.Button(new Rect(x+w-200,panel.y+12,94,32),"重置筛选",button))
        {
            Reset();
            open = true;
        }
        if (GUI.Button(new Rect(x+w-98,panel.y+12,98,32),"返回装备",button)) open = false;
        Rect view = new Rect(x,panel.y+58,w,panel.height-72);
        float width = w-20, half = width*.5f;
        scroll = GUI.BeginScrollView(view,scroll,new Rect(0,0,width,rules == null ? 272 : 443));
        int Field(int row,int col,string title,int value,int size,Func<int,string> text,bool wide=false)
        {
            float left = col*half, right = left+(wide ? width : half)-8, y = row*38;
            GUI.Label(new Rect(left,y,98,32),title,skin.caption);
            if (GUI.Button(new Rect(left+96,y,32,32),"‹",button)) value=(value+size-1)%size;
            GUI.Label(new Rect(left+128,y,right-left-160,32),text(value),skin.center);
            if (GUI.Button(new Rect(right-32,y,32,32),"›",button)) value=(value+1)%size;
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
        GUI.Label(new Rect(0,226,width,30),"类别在装备页用图标选择。普通编队按空缺装备栏计算武装度，其他情况按同阶优质折算。",skin.caption);
        if (rules != null)
        {
            PartySkin.Fill(new Rect(0,260,width,1),PartySkin.Rule);
            GUI.Label(new Rect(0,267,width,26),"基地自动待售  ·  设置即时生效",skin.heading);
            int threshold = Field(8,0,"品质上限",rules.ceiling+1,10,v=>v==0?"关闭":Quality(v)+"及以下")-1;
            int reserve = Field(8,1,"每款保留",rules.reserve,101,v=>v+" 件");
            bool rare = Field(9,0,"保护传说+",rules.rare?1:0,2,v=>v==0?"关闭":"开启")==1;
            bool tasks = Field(9,1,"保护任务",rules.contracts?1:0,2,v=>v==0?"关闭":"开启")==1;
            if (threshold!=rules.ceiling || reserve!=rules.reserve || rare!=rules.rare || tasks!=rules.contracts)
            {
                rules.ceiling=threshold; rules.reserve=reserve; rules.rare=rare; rules.contracts=tasks;
                apply();
            }
            GUI.Label(new Rect(0,380,width,28),"锁定、损坏品不自动上架。保留件数按同图纸合并各品质计算，优先出售低品质。",skin.caption);
            if (GUI.Button(new Rect(0,410,212,30),"重新应用自动规则",button))
            {
                rules.excluded.Clear();
                apply();
            }
        }
        if (rules!=null) GUI.Label(new Rect(218,410,width-218,30),"手动上架可覆盖保护。手动撤销后，重新应用才会再上架。",skin.caption);
        GUI.EndScrollView();
    }
}
