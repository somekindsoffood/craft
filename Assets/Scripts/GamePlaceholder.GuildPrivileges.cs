using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private static readonly string[] PrivilegeColumns =
        { "声望等级", "最高难度", "常规货位", "稀有货位", "特供货位", "首达赠卷", "专属特权" };

    private void DrawGuildPrivileges(Rect page)
    {
        PartySkin.Fill(page,new Color(0,0,0,.52f));
        var box=AtCenter(page.center,982,612);
        partySkin.Panel(box);
        GUI.BeginGroup(box);
        DrawOfficer(new Rect(23,9,64,64),office);
        GUI.Label(new Rect(98,10,688,34),office.Name+"   ·   声望特权",partySkin.heading);
        GUI.Label(new Rect(99,44,682,25),$"{GuildOffice.Ranks[office.Level]}   ·   当前声望 {office.Fame:N0} / 1,000",partySkin.body);
        if(partySkin.Button(new Rect(858,22,101,38),"关闭")) showGuildPrivileges=false;
        PartySkin.Fill(new Rect(22,80,938,1),PartySkin.Rule);

        float Column(int i) => i==0 ? 32 : i==1 ? 189 : i==6 ? 759 : 334+(i-2)*106;
        for(int i=0;i<PrivilegeColumns.Length;i++)
            GUI.Label(new Rect(Column(i),85,i==6 ? 185 : 105,29),PrivilegeColumns[i],partySkin.section);
        for(int level=0;level<4;level++)
        {
            float y=118+level*66;
            var row=new Rect(21,y,940,62);
            if(level==office.Level) partySkin.ChoiceFrame(row,false,true);
            else PartySkin.Fill(new Rect(row.x+5,row.yMax,row.width-10,1),PartySkin.Rule);

            void Cell(int col,GuildSymbol symbol,string value,string help,bool empty=false,int sample=-1)
            {
                float x=Column(col);
                var icon=new Rect(x,y+9,43,43);
                var old=GUI.color;
                if(empty) GUI.color*=new Color(1,1,1,.28f);
                if(sample>=0 && sample<office.lots.Count && office.lots[sample].goods.Count>0 && !office.lots[sample].OwnedPlan(inventory))
                    GuildIcon(icon,office.lots[sample].goods[0]);
                else DrawGuildSymbol(icon,symbol);
                GUI.color=old;
                float width=col==6 ? 198 : col==1 ? 140 : 104;
                GUI.Label(new Rect(x+48,y+12,width-48,38),value,empty ? partySkin.hint : partySkin.strong);
                if(new Rect(x,y,width,62).Contains(Event.current.mousePosition)) guildTip=help;
            }

            HallGlyph(new Rect(32,y+11,39,39),Seal.Standing);
            GUI.Label(new Rect(78,y+5,104,28),GuildOffice.Ranks[level],partySkin.strong);
            GUI.Label(new Rect(78,y+31,107,25),GuildOffice.Thresholds[level]+" 声望",partySkin.hint);
            string grade=GuildOffice.Grades[level+1];
            Cell(1,GuildSymbol.Ledger,grade,"此声望等级最高可接取"+grade+"委托。");
            for(int quality=0;quality<3;quality++)
            {
                int count=0;
                for(int i=0;i<12;i++)
                    if(office.OpenAt(i)<=level && GuildOffice.Quality(i)==quality) count++;
                Cell(quality+2,GuildSymbol.Regular+quality,"×"+count,
                    $"本级可用{PrivilegeColumns[quality+2]} {count} 格",count==0);
            }
            Cell(5,GuildSymbol.Scroll,"×"+level,level==0 ? "首次提升声望等级后获赠刷新卷。" :
                $"首次达到{GuildOffice.Ranks[level]}时获得 {office.SealName} ×{level}",level==0);
            var (symbol,benefit,sample)=GuildBenefit(office.kind,level);
            if(benefit!=null)
            {
                string help=sample>=0 ? $"每期第 {sample+1} 格供应{benefit}。" : benefit;
                if(office.kind==Guild.Knight && level==3) help="特供装备优先匹配已有英雄，最后一格固定供应圣遗物。";
                Cell(6,symbol,benefit,help,sample:sample);
            }
        }

        string Pool(bool primary)=>string.Join("、",Enumerable.Range(0,GuildSupply.Labels.Length)
            .Where(i=>GuildSupply.Offers(office.kind,(GuildProduct)i) && (GuildSupply.Map[i,0]==office.kind)==primary)
            .Select(i=>GuildSupply.Labels[i]));
        GUI.Label(new Rect(34,391,907,29),office.lord==null ? "主供    "+Pool(true) : "本地领主府按势力独立供货，共用所属势力声望。",partySkin.body);
        GUI.Label(new Rect(34,422,907,29),"次供    "+Pool(false),partySkin.body);
        PartySkin.Fill(new Rect(22,462,938,1),PartySkin.Rule);
        DrawGuildPreference();
        GUI.EndGroup();
    }

    // 固定货位使用本期实物的图标，偏好和情报使用功能图标。
    private static (GuildSymbol icon,string label,int sample) GuildBenefit(Guild kind,int level)
    {
        if(kind==Guild.Lord && level==0) return (GuildSymbol.Scroll,"装备图纸",1);
        if(level==0) return default;
        return (kind,level) switch
        {
            (Guild.Mine,2) => (GuildSymbol.Rare,"完美矿物",7),
            (Guild.Forest,2) => (GuildSymbol.Scout,"精英营地情报",-1),
            (Guild.Forge,2 or 3) => (GuildSymbol.Scroll,"优先未学图纸",level==2 ? 7 : 11),
            (Guild.Jewel,2) => (GuildSymbol.Rare,"高属性原石",7),
            (Guild.Jewel,3) => (GuildSymbol.Scroll,"宝石图纸",11),
            (Guild.Magic,2) => (GuildSymbol.Refresh,"可选残片倾向",-1),
            (Guild.Magic,3) => (GuildSymbol.Special,"同倾向残片组合",11),
            (Guild.Knight,2) => (GuildSymbol.Rare,"史诗装备",7),
            (Guild.Knight,3) => (GuildSymbol.Special,"英雄装备与圣遗物",11),
            (Guild.Explorer,1) => (GuildSymbol.Regular,"中型宝箱",5),
            (Guild.Explorer,2) => (GuildSymbol.Rare,"大型宝箱",7),
            (Guild.Explorer,3) => (GuildSymbol.Special,"超大宝箱",11),
            _ when level==GuildSupply.FocusRank(kind) => (GuildSymbol.Refresh,"自选供应偏好",-1),
            _ => default
        };
    }

    private void DrawGuildPreference()
    {
        int need=GuildSupply.FocusRank(office.kind);
        GUI.Label(new Rect(34,473,192,35),"供应偏好",partySkin.section);
        GUI.Label(new Rect(146,474,779,32),GuildOffice.Ranks[need]+"解锁   ·   下次补货或用卷刷新时生效",partySkin.hint);
        var choices=GuildSupply.Choices[(int)office.kind];
        if(office.kind==Guild.Magic && office.Level<2) choices=choices.Take(7).ToArray();
        if(office.kind==Guild.Explorer)
            choices=Enumerable.Range(0,3).Select(i=>ChestRewards.Themes[office.supplyTier-1,i].name).ToArray();
        bool unlocked=office.Level>=need;
        if(PactButton(new Rect(33,522,121,44),"上一项",unlocked,false))
            office.focus=(office.focus+choices.Length)%(choices.Length+1);
        GUI.Label(new Rect(164,524,235,40),office.focus<=0 || office.focus>choices.Length ? "不限" : choices[office.focus-1],partySkin.center);
        if(PactButton(new Rect(408,522,121,44),"下一项",unlocked,false))
            office.focus=(office.focus+1)%(choices.Length+1);
        if(office.kind==Guild.Forest && office.Level>=2)
        {
            var camp=campManager?.Camps.Where(c=>c.isElite && c.warband!=null)
                .OrderBy(c=>MapExploration.HexRange(playerTeams.BaseCity.tile,c.warband.tile)).FirstOrDefault();
            DrawGuildSymbol(new Rect(560,523,42,42),GuildSymbol.Scout);
            GUI.Label(new Rect(610,524,340,40),camp==null ? "暂无精英营地情报" :
                $"精英营地  {camp.warband.tile.x}, {camp.warband.tile.y}   ·   {camp.definition.rank}阶",partySkin.body);
        }
    }
}
