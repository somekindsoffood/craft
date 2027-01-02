using System;
using System.Collections.Generic;
using UnityEngine;
using static ForgeId;
using T = BlueprintTrait;
using F = BlacksmithFunction;
using Op = EquipmentProcessingOption;
using Rng = UnityEngine.Random;

public sealed partial class BlacksmithWorkshopSystem
{
    private ForgeRack magicRack;
    internal ForgeRack MagicTools => magicRack ??= new ForgeRack();
    internal bool CanChangeMagic => magicSpent<=0 && QueueFor(F.Enchanting).Count==0;
    internal MagicPlan MagicFor(EquipmentItem gear=null) => new MagicPlan(MagicTools,gear,Artisan);
    internal int StyleCost(EquipmentItem gear, DecorationDesign design) =>
        MagicFor(gear).MaterialCost(DecorationCost(gear.rank,NextWorker(F.Decoration)),design,gear.rank);
    internal float DrawingCost => DesignCapacity*MagicFor().Factor(F.Decoration,Op.None,true);
}

// 入队后不再读取当前工具。附魔成功后，装备保留最后一套快照，按实际组合重算。
[Serializable]
internal sealed class MagicPlan
{
    internal ForgeId main;
    private ForgeId[] modules;
    private bool plain, legion, arcane, court, spirit;
    // 与工具一起冻结下单时的专长，后续升级不改变待选符文或在制设计图。
    internal readonly int runeRank, affinity, engraving, drafting, focus;
    internal MagicPlan(ForgeRack rack, EquipmentItem gear, GameCharacter worker=null)
    {
        runeRank=ArtisanGrowth.Skill(worker,ArtisanGrowth.RuneRank);
        affinity=ArtisanGrowth.Skill(worker,ArtisanGrowth.Affinity);
        engraving=ArtisanGrowth.Skill(worker,ArtisanGrowth.Engraving);
        drafting=ArtisanGrowth.Skill(worker,ArtisanGrowth.Drafting);
        focus=ArtisanGrowth.Skill(worker,ArtisanGrowth.Focus);
        main=rack.main;
        modules=(ForgeId[])rack.modules.Clone();
        if(gear==null) return;
        var t=gear.traits;
        bool Trait(T kind)=>t.Level(kind)>=0;
        plain=Has(素纹印板) && (t.Count==0 || Trait(T.简易));
        legion=Has(军团纹章) && (Trait(T.制式)||Trait(T.实用));
        arcane=Has(秘法星盘) && (Trait(T.魔法)||Trait(T.闪耀));
        court=Has(宫廷画架) && (Trait(T.时尚)||Trait(T.奢华));
        spirit=Has(英灵圣印) && (Trait(T.英雄)||Trait(T.潜力));
    }
    internal bool Has(ForgeId id)=>Array.IndexOf(modules,id)>=0;
    private static bool Hit(int chance)=>chance>0 && Rng.Range(0,100)<chance;
    internal float Factor(F function, Op op, bool drawing=false)
    {
        bool engrave=op==Op.Engrave, enchant=op==Op.Enchant;
        bool decorate=function==F.Decoration && !drawing;
        int cost=main switch
        {
            彩羽画笔 when engrave||enchant => 25,
            双环铭刻仪 when engrave => 20,
            百花织机 => drawing?30:decorate?-30:0,
            星轨法阵 when enchant => 35,
            大师绘图台 => drawing?50:decorate?25:0,
            万象魔典 => engrave||enchant?60:40,
            神彩天工台 => decorate?50:drawing?0:40,
            _ => 0
        };
        foreach(var id in modules)
            cost+=id switch
            {
                魔力传导器 or 永动星核 => -10,
                聚魔透镜 when engrave => 10,
                回旋刻轮 when engrave => 20,
                深渊魔眼 when engrave => 35,
                虚空容器 when enchant => 30,
                流金丝线 when decorate => 15,
                留白画框 when decorate => 25,
                神来之笔 when decorate => 35,
                加厚羊皮纸 when drawing => 10,
                灵感画架 or 万彩图册 when drawing => 30,
                _ => 0
            };
        if(plain && !drawing) cost-=25;
        if(spirit && (engrave||decorate)) cost+=25;
        return Math.Max(40,100+cost)/100f;
    }

    internal bool RefundFirst(EquipmentItem gear,ProcessMark mark)=>spirit && (gear.processMarks&mark)==0;
    internal string Tooltip()
    {
        string text=main==空 ? "未装配主工具" : main+" · "+ForgePart.Get(main).text;
        foreach(var id in modules)
            if(id!=空) text+="\n"+id+" · "+ForgePart.Get(id).text;
        if(engraving>0) text+=$"\n聚魔刻印 · {engraving * ArtisanGrowth.EngravingPerLevel}% 概率额外增加 1 点魔力";
        return text;
    }

    internal string Engrave(EquipmentItem gear)
    {
        bool first=(gear.processMarks&ProcessMark.Engraved)==0;
        gear.processMarks|=ProcessMark.Engraved;
        int RollMagic()=>Rng.Range(EquipmentProcessingRules.EngraveMinMagic,EquipmentProcessingRules.EngraveMaxMagic+1);
        int mana=RollMagic();
        if(main==星轨法阵) mana=Math.Max(mana,RollMagic());
        if(main==秘银刻刀 || (Has(紫铜刻针)&&mana==1)) mana=Math.Max(3,mana);
        if(main==双环铭刻仪) mana+=Hit(30)?2:1;
        if(main==万象魔典) mana+=2;
        if(first && (main==万象魔典 || main==秘银刻刀 && Hit(50))) mana++;
        if(first && legion) mana+=3;
        if(Has(聚魔透镜)) mana++;
        if(Has(分叉刻针) && Hit(25)) mana++;
        if(Has(空间刻刀) && gear.runeSlotCount<=3) mana++;
        if(Has(深渊魔眼) && Hit(25)) mana*=2;
        if(Hit(engraving*ArtisanGrowth.EngravingPerLevel)) mana++;
        mana=Math.Min(mana,EquipmentProcessingRules.MaxMagicValue-gear.magicCapacity);
        gear.magicCapacity+=mana;
        bool keep=Has(回旋刻轮)&&Hit(15);
        if(first && spirit && Hit(50)) keep=true;
        if(!keep) gear.processingPoints--;
        return $"魔力上限+{mana}（当前 {gear.magicCapacity}）"+(keep?"，保留加工点":"");
    }

    internal int ExtraUses => (main==大师绘图台?2:main==彩羽画笔?1:0)+(Has(加厚羊皮纸)?1:0);
    internal bool ExtraSheet()=>Has(万彩图册)&&Hit(20);
    // 绘图工具只增强抽到的词条，不替换圣遗物的数量分布或强抽未解锁风格。
    internal int DrawingBonus(int index,int rank) =>
        (index==0 ? (main==大师绘图台?6:0)+(Has(专注墨水)?3:0) : 0)
        +(rank>=3 && Has(灵感画架)?4:0);
    internal int FailureCut => (main==彩羽画笔?20:0)+(Has(柔毛笔尖)?10:0);
    internal int HighRank => (main==百花织机?15:0)+(Has(流金丝线)?10:0);
    internal int Primary => (main==神彩天工台?12:0)+(Has(神来之笔)?8:0)+(court?6:0);
    internal int StyleBonus => (main==神彩天工台?15:0)+(court?10:0);
    internal int MaterialCost(int cost,DecorationDesign design,int rank) =>
        main==神彩天工台 && design==null ? cost+50*rank : cost;
    internal int FreeMaterials => Math.Min(30,(main==百花织机?20:0)+(Has(节彩墨盒)?15:0));
    internal int KeepStyle(bool failed,bool missed)
    {
        int chance=(main==彩羽画笔 && failed || main==神彩天工台 && missed) ? 40:0;
        if(Has(留白画框)) chance+=20;
        return Math.Min(50,chance);
    }
    internal string Decorate(BlacksmithJob job, DecorationStyle style)
    {
        var gear=job.equipment;
        bool first=(gear.processMarks&ProcessMark.Decorated)==0;
        gear.processMarks|=ProcessMark.Decorated;
        bool missed=job.design!=null && (style==null || Array.IndexOf(job.design.targets,style.id)<0);
        bool keep=Hit(KeepStyle(style==null,missed));
        if(first && spirit && Hit(50)) keep=true;
        if(!keep) gear.decorationPoints--;
        job.waived=Hit(FreeMaterials);
        if(style!=null)
        {
            gear.SetDecorationStyle(style);
            gear.styleBonus=StyleBonus;
        }
        return (style==null?"装饰失败，原风格不变":$"{DecorationRegistry.RaceLabel(job.decorationRace)}·{style.displayName}（{style.rank}阶）")
            +(keep?"，保留装饰点":"")+(job.waived?"，材料免耗":"");
    }

    internal static int OriginCount(List<GameItem> runes)
    {
        int mask=0, count=0;
        foreach(var item in runes)
        {
            if(item?.runeAttributes is not RuneDefinition rune) continue;
            int bit=1<<(int)rune.origin;
            if((mask & bit)!=0) continue;
            mask|=bit;
            count++;
        }
        return count;
    }

    internal int RuneBoost(RuneDefinition rune, bool repeated, int origins)
    {
        int bonus=arcane?15:0;
        if(main==星轨法阵) bonus+=origins*5;
        if(main==万象魔典) bonus-=15;
        if(Has(微光符盘) && rune.magic==1) bonus+=25;
        if(Has(重纹印章) && repeated) bonus+=35;
        return Math.Min(60,bonus);
    }

    internal int ResonanceBoost(RuneResonanceLevel level,int count,int specials)
    {
        int bonus=arcane?15:0;
        if(main==星轨法阵 && count>=3) bonus+=25;
        if(main==万象魔典) bonus+=level.requiredCount>=6?75:level.requiredCount>=4?40:0;
        if(!level.Special)
        {
            if(Has(起源罗盘)) bonus+=level.Origin?20:-10;
            if(Has(元素棱镜)) bonus+=level.Origin?-10:30;
        }
        if(Has(创世残页)) bonus+=level.Special?(specials>=2?70:50):-15;
        return Math.Min(100,bonus);
    }

    // 按百分之一属性累加全部同类来源，最后统一取整，避免小数加成逐枚丢失。
    internal EquipmentCombatStats Bonuses(EquipmentItem gear,bool resonance,int blueprint,bool hero)
    {
        var sum=new EquipmentCombatStats();
        if(resonance)
        {
            var levels=gear.ActiveResonances;
            int special=levels.FindAll(l=>l.Special).Count;
            foreach(var level in levels)
                sum.Add(level.Bonuses,100+blueprint+ResonanceBoost(level,levels.Count,special));
        }
        else
        {
            int origins=OriginCount(gear.socketedRunes);
            var seen=new HashSet<string>();
            foreach(var item in gear.socketedRunes)
                if(item?.runeAttributes is RuneDefinition r)
                {
                    sum.Add(hero ? r.HeroBonuses : r.Bonuses,100+blueprint+RuneBoost(r,!seen.Add(r.id),origins));
                }
        }
        return sum.DividedBy(100);
    }
}
