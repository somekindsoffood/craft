using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private readonly Dictionary<string,string> rosterReference = new();

    // 按 units.txt 的口径在模板副本上试算。装备、精炼和技能解锁不会改变玩家编队。
    private string RosterReferencePower(string id)
    {
        if (rosterReference.TryGetValue(id,out var text)) return text;
        var sample = UnitRegistry.CreateInstance(id);
        if (sample == null) return "—";
        int n = sample.formationCount = sample.maxFormationCount;
        int bare = sample.EstimateFormationPower(n);
        foreach (var slot in sample.equipmentSlots)
        {
            var recipe = EquipmentRegistry.Definitions.FirstOrDefault(d =>
                d.rank == sample.rank && d.category == slot.CategoryLabel);
            if (recipe == null) return rosterReference[id] = "—";
            var item = recipe.CreateInstance();
            item.SetQuality(EquipmentQuality.Fine);
            if (slot.AddEquipmentStack(item,n,n)!=n) return rosterReference[id] = "—";
        }
        int fine = sample.EstimateFormationPower(n);
        foreach (var slot in sample.equipmentSlots)
            for (int i=0;i<4;i++) slot.RefinementGain(n,true);
        return rosterReference[id] = $"{bare:N0}   /   {fine:N0}   /   {sample.EstimateFormationPower(n):N0}";
    }

    private static int RosterPower(TeamMember member) => member.Unit is GameUnit unit
        ? unit.EstimateFormationPower(unit.formationCount) : member.Character.CombatPower;

    // 同一属性在队伍和来访英雄详情使用同一图案。角标区分近远程、次数和效率。
    private void StatValue(Rect cell, string label, string value)
    {
        float size=Mathf.Min(32,cell.height-2);
        var art=new Rect(cell.x,cell.center.y-size/2,size,size);
        switch(label)
        {
            case "魔攻力": RosterGlyph(art,RosterIcon.Magic); break;
            case "士气": case "敌方士气": partySkin.DrawEmblem(art,PartySkin.Emblem.Banner); break;
            case "护盾": case "初始护盾按生命上限": partySkin.DrawEmblem(art,PartySkin.Emblem.Shield); break;
            case "最大回复率": partySkin.DrawEmblem(art,PartySkin.Emblem.Healing); break;
            case "攻击次数": ActionGlyph(art,8); break;
            case "攻击距离": case "远程减伤": ActionGlyph(art,9); break;
            case "攻击效率": ActionGlyph(art,2); break;
            case "守护效率": ActionGlyph(art,6); break;
            case "暴击率": ActionGlyph(art,12); break;
            case "暴击伤害": partySkin.DrawEmblem(art,PartySkin.Emblem.Fire); break;
            case "物防": case "物理减伤": partySkin.DrawEmblem(art,PartySkin.Emblem.Armor); break;
            case "攻击类型": partySkin.DrawEmblem(art,PartySkin.Emblem.Orb); break;
            case "品质要求": RosterGlyph(art,RosterIcon.Diamond); break;
            case "当前武装度": case "100% 武装度": RosterGlyph(art,RosterIcon.Equip); break;
            case "近战反击次数": case "近战反击效率": case "远程反击次数": case "远程反击效率":
                ActionGlyph(art,label.StartsWith("近战")?10:11); break;
            default:
                HallGlyph(art,label switch {
                    "战力估算" or "满编参考战力"=>Seal.Power, "位置" or "定位"=>Seal.Route,
                    "生命" or "生命力" or "生命上限" or "状态"=>Seal.Health, "速度"=>Seal.Speed,
                    "攻击方式"=>Seal.Hunt, "攻击力" or "近战减伤"=>Seal.Attack, "攻击目标数"=>Seal.Accuracy,
                    "魔防" or "魔法减伤"=>Seal.Resist, "突破效率"=>Seal.Patrol,
                    "最大编队数量"=>Seal.Team, "单兵招募价"=>Seal.Recruit, "满编招募费"=>Seal.Gold,
                    "满编日维护费"=>Seal.Daily, "职业" or "战斗职业"=>Seal.Requisition,
                    "等级" or "经验" or "升级经验"=>Seal.Experience, "可装备位阶" or "位阶"=>Seal.Rank,
                    "种族"=>Seal.Allegiance, "名称"=>Seal.Mark, "装备类型"=>Seal.Uniform, _=>Seal.Equipment
                });
                break;
        }
        var corner=new Rect(art.xMax-size*.4f,art.yMax-size*.52f,size*.57f,size*.57f);
        if(label.EndsWith("减伤")) HallGlyph(corner,Seal.Defend);
        if(label.EndsWith("反击效率")) ActionGlyph(corner,2);
        if(label.EndsWith("反击次数")) ActionGlyph(corner,8);
        GUI.Label(new Rect(art.xMax+9,cell.y,cell.width-size-10,cell.height),value,partySkin.body);
        if(GUI.enabled && cell.Contains(Event.current.mousePosition)) craftTip=label+"  ·  "+value;
    }

    private void RosterStats(Rect r, TeamMember card)
    {
        var u = card.Unit;
        var h = card.Character;
        IconText(new Rect(r.x,r.y,124,37),Seal.Power,RosterPower(card).ToString("N0"),u!=null ? "当前编队战力估算" : "英雄战力估算");
        GUI.Label(new Rect(r.x+128,r.y,r.width-525,37),card.Name,partySkin.heading);
        var raceIcon=new Rect(r.xMax-395,r.y+1,34,34);
        RosterGlyph(raceIcon,RosterIcon.Human+(int)(u?.race ?? h.race));
        if(raceIcon.Contains(Event.current.mousePosition)) craftTip=u?.RaceLabel ?? h.RaceLabel;
        IconText(new Rect(r.xMax-349,r.y,78,37),Seal.Rank,RosterRank(card).ToString(),"位阶");
        if (partySkin.Button(new Rect(r.xMax-262,r.y,127,37),"战斗属性",!rosterProfile)) rosterProfile = false;
        if (partySkin.Button(new Rect(r.xMax-127,r.y,127,37),u!=null ? "编队资料" : "英雄资料",rosterProfile)) rosterProfile = true;
        PartySkin.Fill(new Rect(r.x,r.y+46,r.width,1),PartySkin.Rule);
        GUI.DrawTexture(new Rect(r.x+3,r.y+55,192,192),MemberPortrait(card),ScaleMode.ScaleToFit);
        if(u!=null)
        {
            IconText(new Rect(r.x+3,r.y+254,122,38),Seal.Troops,$"{u.formationCount}/{u.maxFormationCount}",
                $"可战人数 / 满编　单独出战相当于 {u.formationCount * BattleSystem.AttackWeight(u.formationCount):0.##} 人输出\n同兵种合计，前 6 人全额，第 7～12 人贡献 80%，第 13～20 人贡献 65%，之后贡献 50%。");
            IconText(new Rect(r.x+126,r.y+254,72,38),Seal.Wounded,u.injuredCount.ToString(),"负伤");
        }
        else
        {
            IconText(new Rect(r.x,r.y+251,127,38),Seal.Requisition,h.profession,"职业");
            IconText(new Rect(r.x+128,r.y+251,78,38),Seal.Experience,h.level.ToString(),
                "每升 1 级，主攻与双防各 +1，生命和攻击效率各增加当前职业初始值的 2%。");
            if(h.IsInjured) IconText(new Rect(r.x+4,r.y+205,122,34),Seal.Wounded,$"{h.RestTurns} 回合","疗养中");
        }
        var grid = new Rect(r.x+212,r.y+54,r.width-212,r.height-54);
        if (rosterProfile) RosterProfile(grid,card);
        else RosterCombatGrid(grid,card);
    }

    private void RosterCombatGrid(Rect r, TeamMember card)
    {
        var u = card.Unit;
        var h = card.Character;
        var a = u==null ? BattleActor.FromCharacter(h,BattleTeam.Left,0) : BattleActor.FromUnit(u,BattleTeam.Left,0);
        float w = r.width/4, step = (r.height-35)/7;
        void Heading(int col, int icon, string name)
        {
            float x = r.x+col*w;
            ActionGlyph(new Rect(x+7,r.y,30,30),icon);
            GUI.Label(new Rect(x+43,r.y,w-45,31),name,partySkin.section);
            if (col!=0) PartySkin.Fill(new Rect(x,r.y,1,r.height-3),PartySkin.Rule);
        }
        for (int row=0;row<7;row+=2)
        {
            var tint = PartySkin.Teal;
            tint.a = .065f;
            PartySkin.Fill(new Rect(r.x,r.y+35+step*row,r.width,step),tint);
        }
        void Stat(int col,int row,string label,object value)
        {
            float x=r.x+col*w, y=r.y+35+row*step;
            StatValue(new Rect(x+12,y,w-17,step),label,value.ToString());
        }
        Heading(0,13,u==null ? "英雄状态" : "单兵状态");
        Stat(0,0,"位置",(u?.PositionLabel ?? h.PositionLabel)+"排");
        Stat(0,1,"生命",$"{a.health}/{a.maxHealth}");
        Stat(0,2,"士气",$"{a.morale}/{a.maxMorale}");
        Stat(0,3,"护盾",a.TotalShield);
        Stat(0,4,"速度",a.speed);
        Stat(0,5,"最大回复率",a.maxRecoveryRate+"%");
        Stat(0,6,"攻击距离",a.attackRange);
        Heading(1,8,"攻击");
        Stat(1,0,"攻击方式",a.AttackMethodLabel);
        Stat(1,1,"攻击类型",a.AttackTypeLabel);
        Stat(1,2,"攻击力",a.attackPower);
        Stat(1,3,"魔攻力",a.magicPower);
        Stat(1,4,"攻击次数",a.attackCount);
        Stat(1,5,"攻击效率",a.attackEfficiency+"%");
        Stat(1,6,"攻击目标数",a.attackTargetCount);
        Heading(2,6,"防御");
        Stat(2,0,"物防",a.physicalDefense);
        Stat(2,1,"魔防",a.magicDefense);
        Stat(2,2,"物理减伤",a.physicalDamageReduction+"%");
        Stat(2,3,"魔法减伤",a.magicDamageReduction+"%");
        Stat(2,4,"近战减伤",a.meleeDamageReduction+"%");
        Stat(2,5,"远程减伤",a.rangedDamageReduction+"%");
        Stat(2,6,"守护效率",a.guardEfficiency+"%");
        Heading(3,10,"反击与暴击");
        Stat(3,0,"近战反击次数",a.meleeCounterCount);
        Stat(3,1,"近战反击效率",a.meleeCounterEfficiency+"%");
        Stat(3,2,"远程反击次数",a.rangedCounterCount);
        Stat(3,3,"远程反击效率",a.rangedCounterEfficiency+"%");
        Stat(3,4,"突破效率",a.breakthroughEfficiency+"%");
        Stat(3,5,"暴击率",a.criticalChance+"%");
        Stat(3,6,"暴击伤害",a.criticalDamage+"%");
    }

    private void RosterProfile(Rect r,TeamMember card)
    {
        var u = card.Unit;
        var h = card.Character;
        var slots = u?.equipmentSlots ?? h.equipmentSlots;
        float w = r.width/2;
        void Entry(int row, int col, string label, string value, bool wide=false)
        {
            float x = r.x+col*w+8, y = r.y+row*35;
            StatValue(new Rect(x,y,(wide ? r.width : w)-12,33),label,value);
        }
        if (u!=null)
        {
            int n = u.maxFormationCount, cost = n*u.RecruitmentCost;
            Entry(0,0,"最大编队数量",n+" 人");
            Entry(0,1,"单兵招募价",$"{u.RecruitmentCost:N0} 金币");
            Entry(1,0,"满编招募费",$"{cost:N0} 金币");
            Entry(1,1,"满编日维护费",$"{(float)cost/NpcPolicy.UpkeepDivisor:#,0.##} 金币");
            Entry(2,0,"满编装备需求",$"{n*slots.Count} 件  ·  每栏 {n} 件");
            Entry(2,1,"单兵装备栏",slots.Count+" 栏");
            Entry(3,0,"满编参考战力",RosterReferencePower(u.id)+"     （裸装 / 100% / 200%）",true);
        }
        else
        {
            Entry(0,0,"职业",h.profession);
            Entry(0,1,"等级",$"{h.level} / {HeroGrowth.MaxLevel}");
            Entry(1,0,"升级经验",HeroGrowth.Progress(h),true);
            Entry(2,0,"装备栏",slots.Count+" 栏");
            Entry(2,1,"位置",h.PositionLabel+"排");
            Entry(3,0,"状态",h.IsInjured ? $"疗养中  ·  {h.RestTurns} 回合" : RosterBusy(card) ? "派遣中" : "可出战");
        }
        PartySkin.Fill(new Rect(r.x,r.y+139,r.width,1),PartySkin.Rule);
        if (slots.Count==0) return;
        var slot = slots[0];
        Entry(4,0,"可装备位阶",$"{slot.minRank}–{slot.maxRank} 阶");
        Entry(4,1,"品质要求",slot.minimumQuality==EquipmentQuality.Damaged ? "不限" :
            EquipmentQualityRules.Label(slot.minimumQuality)+"及以上");
        Entry(5,0,"100% 武装度",$"{slot.rank} 阶{EquipmentQualityRules.Label(slot.fullArmamentQuality)}");
        Entry(5,1,"当前武装度",$"{u?.TotalArmamentPercent ?? h.TotalArmamentPercent:0.#}%");
        Entry(6,0,"装备类型",string.Join("  ·  ",slots.Select(s=>s.CategoryLabel)),true);
    }
}
