using System;
using UnityEngine;
using T=BlueprintTrait;

// 升级图纸属于当前世界的图纸夹。候选在首次解锁时固定，选取和使用可以分开。
internal sealed class MasterDesignBook
{
    private readonly int seed;
    private readonly T[] candidates=new T[24], chosen=new T[8];
    private readonly string[] applied=new string[8];
    internal MasterDesignBook(int seed) { this.seed=seed; }
    internal T Option(int rank,int index)=>candidates[rank*3+index];
    internal T Picked(int rank)=>chosen[rank];
    internal string Target(int rank)=>applied[rank];
    internal bool Available(int rank)=>rank is >=1 and <=7 && Option(rank,0)!=0 && applied[rank]==null;
    internal static readonly string[] Titles={"","极简构造图","军械标准图","改良构造图","深层结构图","英杰铸造图","奥术回路图","星辉嵌合图","华饰设计图","皇家典藏图"};

    internal void Offer(EquipmentDefinition definition)
    {
        int rank=definition?.rank??0;
        if(rank<1 || rank>7 || Option(rank,0)!=0) return;
        int[] weights=rank switch
        {
            <=2=>new[]{20,20,15,10,0,10,10,10,5},
            <=4=>new[]{14,14,12,12,8,10,10,10,10},
            <=6=>new[]{10,8,12,12,12,12,12,10,10},
            _=>new[]{5,5,10,10,20,15,15,10,10}
        };
        var rng=new System.Random(unchecked(seed ^ (rank*7919)));
        int total=100;
        for(int i=0;i<3;i++)
        {
            int roll=rng.Next(total);
            for(int j=0;j<weights.Length;j++)
            {
                roll-=weights[j];
                if(roll>=0) continue;
                candidates[rank*3+i]=(T)(j+1);
                total-=weights[j];
                weights[j]=0;
                break;
            }
        }
    }

    internal bool Pick(int rank,int index)
    {
        if(!Available(rank) || chosen[rank]!=0 || index<0 || index>2) return false;
        chosen[rank]=Option(rank,index);
        return true;
    }
    internal void MarkUsed(int rank,string id)=>applied[rank]=id;
}

public sealed partial class BlueprintProficiencyTracker
{
    internal MasterDesignBook designs;
    internal Func<bool> ArmyMaster;
    internal Action DesignChanged;
    internal void EnableDesigns(int seed)
    {
        designs ??= new MasterDesignBook(seed);
        foreach(string id in unlockedBlueprints) designs.Offer(EquipmentRegistry.Find(id));
    }

    internal bool ApplyDesign(int rank,string id)
    {
        if(designs==null || !designs.Available(rank) || !IsUnlocked(id)) return false;
        id=EquipmentRegistry.CanonicalId(id);
        if(EquipmentRegistry.Find(id)?.rank!=rank) return false;
        var current=GetUpgrades(id);
        if(current.traits.Count!=BlueprintCatalog.For(id).Count || !current.traits.Append(designs.Picked(rank))) return false;
        upgrades[id]=current;
        designs.MarkUsed(rank,id);
        DesignChanged?.Invoke();
        Save();
        return true;
    }
}

public sealed partial class GamePlaceholder
{
    private bool designMode,confirmDesign;
    private void DrawMasterDesign(BlueprintProficiencyTracker tracker,EquipmentDefinition gear)
    {
        int rank=gear.rank;
        var book=tracker.designs;
        var picked=book.Picked(rank);
        var traits=tracker.GetUpgrades(gear.id).traits;
        GUI.Label(new Rect(278,17,556,28),$"灵感迸发    /    {rank} 阶图纸夹    /    每阶限用一份",partySkin.heading);
        partySkin.Panel(new Rect(24,66,916,124),true);
        GUI.DrawTexture(new Rect(40,76,104,104),GetEquipmentIcon(gear),ScaleMode.ScaleToFit);
        GUI.Label(new Rect(168,86,744,34),gear.displayName+"    ·    "+traits.Levels,partySkin.heading);
        GUI.Label(new Rect(168,132,744,34),"选定的升级图纸可长期保留。要改造其他装备，请返回并打开对应的同阶图纸。",partySkin.body);
        if(!book.Available(rank))
        {
            var target=book.Target(rank)==null ? null : EquipmentRegistry.Find(book.Target(rank));
            GUI.Label(new Rect(48,232,864,40),target==null?"首次解锁该阶装备图纸后开放。":$"{MasterDesignBook.Titles[(int)picked]} 已用于 {target.displayName}。",partySkin.heading);
            return;
        }
        if(picked==0)
        {
            GUI.Label(new Rect(30,198,900,32),"选择一份升级图纸，未选的两份将消失。选择后仍需确认改造目标。",partySkin.section);
            for(int i=0;i<3;i++)
            {
                T t=book.Option(rank,i);
                float y=240+i*88;
                partySkin.Panel(new Rect(24,y,916,80),true);
                GUI.Label(new Rect(40,y+6,736,31),MasterDesignBook.Titles[(int)t]+"   ·   "+t+(traits.Level(t)>=0?"   （当前图纸已有）":""),partySkin.section);
                GUI.Label(new Rect(40,y+36,736,38),BlueprintTraits.Describe(t,0),partySkin.body);
                if(partySkin.Button(new Rect(788,y+18,132,42),"选取并保留") && book.Pick(rank,i)) SavePlayerTeams();
            }
            return;
        }
        GUI.Label(new Rect(42,222,880,36),MasterDesignBook.Titles[(int)picked]+"   ·   "+BlueprintTraits.Describe(picked,0),partySkin.section);
        if(!traits.Append(picked))
        {
            GUI.Label(new Rect(42,286,880,40),"当前图纸已有此特性或特性已满，请另选同阶装备。",partySkin.body);
            return;
        }
        GUI.Label(new Rect(42,282,880,36),"改造后    "+gear.displayName+"    ·    "+traits.Levels,partySkin.heading);
        GUI.Label(new Rect(42,340,880,36),"改造永久生效，新路线从 0 级开始。已入队订单与成品保持原样。",partySkin.body);
        if(partySkin.Button(new Rect(630,428,284,46),confirmDesign?"确认消耗并永久改造":"使用升级图纸",true))
        {
            if(!confirmDesign) confirmDesign=true;
            else if(tracker.ApplyDesign(rank,gear.id)) {designMode=false;SavePlayerTeams();}
        }
    }
}
