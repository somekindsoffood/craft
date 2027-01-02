using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed partial class PartySkin
{
    readonly GUIStyle equipmentKey = Label(13, Teal, true);

    internal GameItem DrawRuneSlots(Rect row,EquipmentItem gear,Func<string,Texture2D> icons,bool compact=false)
    {
        int count=gear.runeSlotCount;
        if(!compact) GUI.Label(new Rect(row.x,row.y,100,row.height),$"符文槽位   {gear.runeSlotUsed}/{count}",equipmentKey);
        if(count==0) return null;
        float start=compact?0:100;
        float size=Mathf.Min(compact?34:30,Mathf.Floor((row.width-start+3)/count)-3);
        GameItem hover=null;
        for(int i=0;i<count;i++)
        {
            var slot=new Rect(row.x+start+i*(size+3),row.center.y-size/2,size,size);
            var rune=i<(gear.socketedRunes?.Count??0) ? gear.socketedRunes[i] : null;
            if(rune==null)
            {
                var previous=GUI.color;
                GUI.color=previous*new Color(1f,.96f,.88f,.44f);
                ItemIconAtlas.MagicStat(slot,true);
                GUI.color=previous;
                continue;
            }
            var icon=icons?.Invoke(rune.definitionId);
            if(icon) GUI.DrawTexture(Inset(slot,1),icon,ScaleMode.ScaleToFit);
            if(GUI.enabled && slot.Contains(Event.current.mousePosition)) hover=rune;
        }
        return hover;
    }

    // 用同一组行高计算布局和绘制，避免技能、共鸣或套装描述换行后被遮挡。
    internal sealed class EquipmentTip
    {
        readonly PartySkin skin;
        readonly EquipmentItem gear;
        readonly Func<string, Texture2D> icons;
        readonly bool expanded;
        readonly string basics, stats, skill, comparison;
        readonly GameItem gem;
        readonly DecorationStyle style;
        readonly List<RuneResonanceLevel> resonances;

        internal EquipmentTip(PartySkin skin, EquipmentItem gear, Func<string, Texture2D> icons, bool expanded, EquipmentItem baseline = null, string typeLabel = null)
        {
            this.skin = skin;
            this.gear = gear;
            this.icons = icons;
            this.expanded = expanded;
            basics = InventorySystem.EquipmentBasics(gear, expanded);
            if (!string.IsNullOrEmpty(typeLabel) && !expanded) basics = "类型   " + typeLabel + "\n" + basics;
            stats = string.Join("    ", gear.HeroStats.FormatParts());
            if (baseline != null && gear != baseline)
            {
                var previous = baseline.isBroken ? new EquipmentCombatStats() : baseline.HeroStats;
                var current = gear.isBroken ? new EquipmentCombatStats() : gear.HeroStats;
                comparison = $"相对 {baseline.DecoratedName}（{baseline.rank}阶{baseline.QualityLabel}）\n" +
                    current.CompareToGear(previous) + $"\n强化点 {gear.processingPoints-baseline.processingPoints:+0;-0;0}    凹槽等级 {gear.SocketLevel-baseline.SocketLevel:+0;-0;0}    符文槽 {gear.runeSlotCount-baseline.runeSlotCount:+0;-0;0}";
            }
            gem = gear.SocketedGem;
            style = gear.DecorationStyle;
            skill = BoundGemSkill.DescribeItem(gem, gear.GemBoost);
            if (expanded) resonances = gear.ActiveResonances;
        }

        // 高度为零时只测量。所有面板都在屏幕内定位后才绘制。
        struct Rows
        {
            readonly Rect box;
            public readonly bool paint;
            float y;
            public float Height => y - box.y + 10;
            public Rows(PartySkin skin, Rect box, string title, string note = "")
            {
                this.box = box;
                paint = box.height > 0;
                y = box.y + 33;
                if (paint)
                {
                    skin.HoverPaper(box, true);
                    float right = note.Length > 0 ? 125 : 12;
                    GUI.Label(new Rect(box.x + 14, box.y + 5, box.width - 14 - right, 26), title, skin.onJade);
                    if (note.Length > 0)
                        GUI.Label(new Rect(box.xMax - 128, box.y + 5, 120, 26), note, skin.bright);
                }
                y += 8;
            }

            public Rect Take(float height)
            {
                var row = new Rect(box.x + 14, y, box.width - 28, height);
                y += height;
                return row;
            }

            public void Divide()
            {
                y += 6;
                Rect line = Take(1);
                if (paint) Fill(line, Rule);
                y += 6;
            }

            public Rect Field(PartySkin skin, string key, string value, float indent, float min = 20)
            {
                Rect row = Text(value, skin.body, indent, min);
                if (paint)
                    GUI.Label(new Rect(row.x, row.y, indent - 2, min), key, skin.equipmentKey);
                return row;
            }

            public Rect Text(string text, GUIStyle font, float indent = 0, float minHeight = 0)
            {
                var content = new GUIContent(text);
                float height = Mathf.Ceil(font.CalcHeight(content, box.width - 28 - indent));
                Rect row = Take(Mathf.Max(height, minHeight));
                if (paint) GUI.Label(new Rect(row.x + indent, row.y, row.width - indent, row.height), content, font);
                return row;
            }
        }

        void Icon(Rect row, GameItem item, float size)
        {
            var icon = icons?.Invoke(item.definitionId);
            if (icon) GUI.DrawTexture(new Rect(row.x, row.center.y - size/2, size, size), icon, ScaleMode.ScaleToFit);
        }

        void Slots(Rect row) => skin.DrawRuneSlots(row,gear,icons);

        public float Summary(Rect box)
        {
            var rows = new Rows(skin, box, gear.DecoratedName, expanded ? "松开 Alt 收起" : "按住 Alt 查看详情");
            rows.Text(basics, skin.body);
            rows.Divide();
            if (comparison != null)
            {
                rows.Text(comparison, skin.body);
                rows.Divide();
            }
            rows.Field(skin, gear.traits.Hero(gear.quality) > 0 ? "英雄穿戴" : "属性加成", stats.Length > 0 ? stats : "无", 68);
            rows.Divide();
            if(gear.processMarks!=ProcessMark.None)
                rows.Field(skin,"加工记录",
                    ((gear.processMarks&ProcessMark.Recharge)!=0?"已补点  ":"")+
                    ((gear.processMarks&ProcessMark.Needle)!=0?"星纹刻针  ":"")+
                    (gear.ProcessBodyBonus>0?$"基础属性 +{gear.ProcessBodyBonus}%  ":"")+
                    ((gear.processMarks&ProcessMark.Crown)!=0?"宝石 +10%  ":"")+
                    ((gear.processMarks&ProcessMark.Setting)!=0?"镶座 +15%":""),68);
            if (gem == null) rows.Field(skin, "宝石", gear.SocketLabel, 68);
            else
            {
                Rect line = rows.Text(gem.displayName + (skill.Length > 0 ? "\n" + skill : ""), skin.body, 42, 36);
                if (rows.paint) Icon(line, gem, 36);
            }
            rows.Divide();
            Rect sockets = rows.Take(gear.runeSlotCount > 0 ? 32 : 19);
            if (rows.paint) Slots(sockets);
            rows.Divide();
            if (style == null) rows.Field(skin, "装饰", "无", 68);
            else
            {
                Rect set = rows.Text("装饰    " + style.displayName, skin.body, 42, 28);
                if (rows.paint) skin.DrawSetCrest(new Rect(set.x, set.y, 36, 28), style);
            }
            return rows.Height;
        }

        // 交易弹窗固定在点击处，展开的详情放在同一滚动区，避免盖住成交按钮。
        internal float TradeContents(Rect box)
        {
            if (!expanded) return Summary(box);
            float y = box.y;
            void Add(Func<Rect,float> section)
            {
                var part = new Rect(box.x, y, box.width, 0);
                part.height = section(part);
                if (box.height > 0) section(part);
                y += part.height + 8;
            }
            Add(Summary);
            Add(GemDetails);
            Add(RuneDetails);
            Add(SetDetails);
            return y - box.y - 8;
        }

        float GemDetails(Rect box)
        {
            var rows = new Rows(skin, box, "宝石详情");
            if (gem == null) rows.Text(gear.SocketLabel, skin.body);
            else
            {
                string description = $"{gem.displayName}    {gem.rank} 阶";
                if (gem.gemAttributes is GemAttributes attr)
                    description += $"\n质量 {attr.quality}    光泽 {attr.luster}    花纹 {attr.pattern}\n所需凹槽 {attr.sourceStoneCount} 级    当前凹槽 {gear.SocketLevel} 级";
                if (gear.GemBoost > 0 && gem.gemAttributes is GemAttributes source)
                {
                    int Effective(int v) => GemAbility.Effective(v, gear.GemBoost);
                    description += $"\n生效三维 {Effective(source.quality)} / {Effective(source.luster)} / {Effective(source.pattern)}";
                }
                Rect line = rows.Text(description, skin.body, 86, 76);
                if (rows.paint) Icon(line, gem, 76);
                rows.Divide();
                rows.Field(skin, "宝石技能", skill, 68);
            }
            return rows.Height;
        }

        float RuneDetails(Rect box)
        {
            var rows = new Rows(skin, box, "符文详情", $"已用魔力 {gear.magicValue}/{gear.magicCapacity}");
            int boost = gear.traits.Magic + gear.HolyBonus;
            if (boost > 0 && gear.runeSlotUsed > 0)
                rows.Text($"英雄穿戴时图纸额外增幅 +{boost}% · 下列为基础值", skin.body);
            if (gear.runeSlotUsed == 0) rows.Text(gear.runeSlotCount == 0 ? "尚未开启符文槽" : "尚未镶嵌符文", skin.body);
            if(gear.runeTools!=null)
                rows.Text($"附魔工具 · {gear.runeTools.main}    工具加成单列",skin.body);
            if (gear.socketedRunes != null)
            {
                int discounts=gear.runeTools?.Has(ForgeId.虚空容器)==true?2:0;
                int origins=MagicPlan.OriginCount(gear.socketedRunes);
                var seen=new HashSet<string>();
                foreach (GameItem rune in gear.socketedRunes)
                {
                    if (rune?.runeAttributes is not RuneDefinition def) continue;
                    string type = RuneRules.TypeLabel(def.runeType) + " · " + RuneRules.OriginLabel(def.origin);
                    int magic=def.magic;
                    if(magic==4 && discounts>0){discounts--;magic--;}
                    int bonus=gear.runeTools?.RuneBoost(def,!seen.Add(def.id),origins)??0;
                    string effect=(def.HeroBonusText == def.BonusText ? def.BonusText : "英雄 "+def.HeroBonusText)+(bonus==0?"":$"  工具 {bonus:+0;-0}%");
                    Rect line = rows.Text($"{rune.displayName}    {type}    消耗 {magic} 魔力\n{effect}", skin.body, 48, 42);
                    if (rows.paint) Icon(line, rune, 39);
                }
            }
            if (resonances.Count > 0)
            {
                rows.Divide();
                rows.Text("已激活共鸣", skin.section);
                int special=resonances.FindAll(r=>r.Special).Count;
                foreach (var resonance in resonances)
                {
                    int bonus=gear.runeTools?.ResonanceBoost(resonance,resonances.Count,special)??0;
                    rows.Text(resonance.DisplayText+(bonus==0?"":$"  工具 {bonus:+0;-0}%"),skin.body);
                }
            }
            return rows.Height;
        }

        float SetDetails(Rect box)
        {
            var rows = new Rows(skin, box, "装饰详情");
            if (style == null) rows.Text("尚未装饰", skin.body);
            else
            {
                Rect line = rows.Text($"{style.displayName}    {DecorationRegistry.RaceLabel(style.race)} · {style.rank} 阶\n{style.motif}",
                    skin.body, 86, 74);
                if (rows.paint) skin.DrawSetCrest(new Rect(line.x, line.y, 76, 74), style);
                rows.Divide();
                if (gear.DecorationBoost > 0)
                    rows.Text($"本件装饰 +{gear.DecorationBoost}% · 按同套件数取平均", skin.body);
                rows.Text("套装共鸣", skin.section);
                rows.Field(skin, "2 件", style.resonance2.Describe(), 38, 24);
                rows.Field(skin, "4 件", style.resonance4.Describe(), 38, 24);
                rows.Field(skin, "6 件", style.resonance6.Describe(), 38, 24);
            }
            return rows.Height;
        }

        internal void Draw(Rect bounds)
        {
            const float gap = 8;
            float width = Mathf.Max(376, skin.onJade.CalcSize(new GUIContent(gear.DecoratedName)).x + 150);
            Rect summary = new Rect(0, 0, width, 0);
            summary.height = Summary(summary);
            Rect set = default, gemPanel = default, runes = default;
            float height = summary.height;
            if (expanded)
            {
                set = new Rect(0, summary.yMax + gap, width, 0);
                set.height = SetDetails(set);
                gemPanel = new Rect(width + gap, 0, 408, 0);
                gemPanel.height = GemDetails(gemPanel);
                runes = new Rect(gemPanel.x, gemPanel.yMax + gap, gemPanel.width, 0);
                runes.height = RuneDetails(runes);
                height = Mathf.Max(set.yMax, runes.yMax);
                width = runes.xMax;
            }
            float scale = Mathf.Min(1, bounds.width / width, bounds.height / height);
            Vector2 mouse = Event.current.mousePosition;
            float x = mouse.x + 16, y = mouse.y + 14;
            if (x + width * scale > bounds.xMax) x = mouse.x - width * scale - 16;
            if (y + height * scale > bounds.yMax) y = mouse.y - height * scale - 14;
            var pos = new Vector2(Mathf.Clamp(x, bounds.x, bounds.xMax - width * scale),
                                  Mathf.Clamp(y, bounds.y, bounds.yMax - height * scale));
            var previous = GUI.matrix;
            try
            {
                if (scale < 1) GameUi.ScaleAt(scale, pos);
                summary.position += pos;
                Summary(summary);
                if (!expanded) return;
                set.position += pos;
                gemPanel.position += pos;
                runes.position += pos;
                SetDetails(set);
                GemDetails(gemPanel);
                RuneDetails(runes);
            }
            finally { GUI.matrix = previous; }
        }
    }

    private readonly GameUi.HoverTimer gearHoverTimer=new();
    internal void DrawEquipmentTip(EquipmentItem gear, Rect bounds, Func<string, Texture2D> icons, EquipmentItem baseline = null)
    {
        if (ItemKinds.HoveredType!=null || !gearHoverTimer.Ready(gear?.instanceId)) return;
        new EquipmentTip(this, gear, icons, InventorySystem.EquipmentDetailsHeld, baseline).Draw(Inset(bounds, 8));
    }
}
