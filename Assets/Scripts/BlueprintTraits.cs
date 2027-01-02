using System;
using System.Collections.Generic;
using UnityEngine;
using T = BlueprintTrait;

public enum BlueprintTrait { 普通, 简易, 制式, 实用, 潜力, 英雄, 魔法, 闪耀, 时尚, 奢华 }

// 值类型快照。入队时复制，制成、双生和读档均不查询图纸的最新等级。
[Serializable]
public struct BlueprintTraits
{
    public T first, second, third;
    internal bool armyMaster;
    public int firstLevel, secondLevel, thirdLevel;

    public BlueprintTraits(T first, T second = T.普通)
    {
        this=default;
        this.first = first;
        this.second = second;
        firstLevel = secondLevel = 0;
    }

    public int Count => first == T.普通 ? 0 : second == T.普通 ? 1 : third == T.普通 ? 2 : 3;
    public T At(int index) => index switch {0=>first,1=>second,2=>third,_=>T.普通};
    internal bool Append(T value)
    {
        if(value==T.普通 || Level(value)>=0 || Count==3) return false;
        switch(Count) {case 0:first=value; break;case 1:second=value;break;default:third=value;break;}
        return true;
    }
    public string Label => Count==3 ? $"{first}＋{second}＋{third}" : Count < 2 ? first.ToString() : $"{first}＋{second}";
    public string Levels => Count==3 ? $"{first}{firstLevel} · {second}{secondLevel} · {third}{thirdLevel}" : Count == 2 ? $"{first} {firstLevel} · {second} {secondLevel}" :
        Count == 1 ? $"{first} {firstLevel}" : "普通";
    public int Level(T trait) => trait == T.普通 ? -1 :
        first == trait ? firstLevel : second == trait ? secondLevel : third == trait ? thirdLevel : -1;

    static int Step(int level, int a, int b, int c, int d) =>
        level switch { 0 => a, 1 => b, 2 => c, 3 => d, _ => 0 };

    public int Materials => Step(Level(T.简易), 15, 20, 25, 30) + (armyMaster && Level(T.简易)>=0 ? 10 : 0);
    public int Capacity => Step(Level(T.简易), 15, 18, 21, 25) + (armyMaster && Level(T.简易)>=0 ? 12 : 0);
    public int Armament => Step(Level(T.制式), 20, 30, 45, 60) + (armyMaster && Level(T.制式)>=0 ? 15 : 0);
    public int Practical => Step(Level(T.实用), 10, 15, 20, 25);
    public int Magic => Step(Level(T.魔法), 20, 30, 45, 60);
    public int Shine => Step(Level(T.闪耀), 20, 30, 45, 60);
    public int Style => Step(Level(T.时尚), 15, 20, 25, 30);

    private int OnePoint => Step(Level(T.潜力), 50, 80, 75, 50);
    private int TwoPoints => Step(Level(T.潜力), 0, 0, 25, 50);
    private int DecorPoint => Step(Level(T.潜力), 50, 65, 85, 100);
    internal void ApplyPotential(EquipmentItem item, int processingRoll, int decorRoll)
    {
        item.processingPoints += processingRoll < TwoPoints ? 2 :
            processingRoll < TwoPoints + OnePoint ? 1 : 0;
        if (decorRoll < DecorPoint) item.decorationPoints++;
    }

    public int Hero(EquipmentQuality quality)
    {
        int level = Level(T.英雄);
        return quality switch
        {
            EquipmentQuality.Excellent => Step(level, 8, 10, 12, 15),
            EquipmentQuality.Epic => Step(level, 15, 18, 21, 25),
            EquipmentQuality.Legendary => Step(level, 22, 28, 34, 40),
            EquipmentQuality.Mythic => Step(level, 30, 38, 46, 55),
            EquipmentQuality.Holy => Step(level, 60, 90, 120, 150),
            _ => 0
        };
    }

    public int HolyBonus(EquipmentQuality quality) =>
        quality == EquipmentQuality.Holy ? Step(Level(T.英雄), 12, 18, 24, 30) : 0;

    public int LuxuryBase => Step(Level(T.奢华), 25, 28, 31, 35);
    private int LuxuryStyle => Step(Level(T.奢华), 8, 10, 12, 15);
    private int LuxuryStep => Step(Level(T.奢华), 2, 3, 4, 5);

    public int Premium(EquipmentItem item)
    {
        if (LuxuryBase == 0) return 0;
        int kinds = 0;
        if (item.socketedRunes != null && item.socketedRunes.Count > 0)
        {
            var ids = new HashSet<string>();
            foreach (var rune in item.socketedRunes)
                if (rune != null && ids.Add(rune.definitionId) && ++kinds == 5) break;
        }
        return LuxuryBase + (item.DecorationStyle != null ? LuxuryStyle : 0) +
            LuxuryStep * (kinds + Mathf.Clamp(item.SocketedGem?.rank ?? 0, 0, 5));
    }

    internal static readonly string[,] Names =
    {
        { "", "", "" }, { "省料", "快制", "简工" }, { "合规", "统型", "列装" },
        { "趁手", "坚实", "精造" }, { "留胚", "留饰", "巧构" }, { "英名", "战勋", "传奇" },
        { "刻印", "谐振", "秘法" }, { "切光", "聚辉", "璀璨" }, { "裁艺", "雅制", "风尚" },
        { "华饰", "珠光", "铭金" }
    };

    internal static string Describe(T trait, int level, bool detail = false,bool armyMaster=false)
    {
        var b = new BlueprintTraits(trait) { firstLevel = level,armyMaster=armyMaster };
        int holy = b.HolyBonus(EquipmentQuality.Holy);
        return trait switch
        {
            T.简易 => $"材料 −{b.Materials}% · 产能 −{b.Capacity}%",
            T.制式 => $"武装度 +{b.Armament} 个百分点",
            T.实用 => $"装备本体属性 +{b.Practical}%",
            T.潜力 when detail => $"额外 1 / 2 加工点概率分别为 {b.OnePoint}% / {b.TwoPoints}%，独立 {b.DecorPoint}% 获得 1 装饰点",
            T.潜力 => $"加工 +{(b.OnePoint+2*b.TwoPoints)/100f:0.##}（均）· 装饰 {b.DecorPoint}%",
            T.英雄 when detail => $"英雄穿戴精良至圣灵本体依次 +{b.Hero(EquipmentQuality.Excellent)}/{b.Hero(EquipmentQuality.Epic)}/{b.Hero(EquipmentQuality.Legendary)}/{b.Hero(EquipmentQuality.Mythic)}/{b.Hero(EquipmentQuality.Holy)}%，圣灵符文、宝石 +{holy}%，装饰 +{holy/2}%",
            T.英雄 => $"圣灵本体 +{b.Hero(EquipmentQuality.Holy)}%",
            T.魔法 => $"符文槽 +1（最多7槽），符文与共鸣 +{b.Magic}%",
            T.闪耀 => $"宝石三维 +{b.Shine}%",
            T.时尚 => $"装饰 +{b.Style}%（同套取平均）",
            T.奢华 when detail => $"基础售价 +{b.LuxuryBase}%，装饰 +{b.LuxuryStyle}%，每阶宝石、每种符文各 +{b.LuxuryStep}%（最多 5 种符文）",
            T.奢华 => $"售价 +{b.LuxuryBase}%～{b.LuxuryBase+b.LuxuryStyle+10*b.LuxuryStep}%",
            _ => "普通"
        };
    }
}
