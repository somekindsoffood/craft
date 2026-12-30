using System;
using System.Linq;
using UnityEngine;

public sealed partial class GamePlaceholder
{
    private GuildLeague guilds;
    private bool showGuildJournal;
    private Vector2 journalScroll;

    private void DrawGuildJournal(Rect panel)
    {
        partySkin.Panel(panel);
        var viewport=ShopInset(panel,10);
        journalScroll=GUI.BeginScrollView(viewport,journalScroll,new Rect(0,0,viewport.width-22,guilds.Active*108+32));
        int y=0;
        foreach(var g in guilds.offices)
        foreach(var t in g.board)
        {
            if(!t.accepted) continue;
            QuestArt.Order(new Rect(10,y+15,62,62),g.kind,t);
            GUI.Label(new Rect(84,y+3,viewport.width-121,31),
                $"{g.Name}    ·    {t.title}     {t.Progress(inventory)}/{t.target}    ·    {t.TimeLabel(BuildingDay)}",labelStyle);
            GUI.Label(new Rect(84,y+34,viewport.width-121,60),t.Requirement,new GUIStyle(smallStyle){wordWrap=true});
            GUI.DrawTexture(new Rect(12,y+98,viewport.width-60,1),navigationDividerTexture);
            y+=108;
        }
        foreach (var v in visitors.accepted.Where(v=>v.office!=null))
        {
            GUI.Label(new Rect(16,y,viewport.width-50,32),$"{v.Title}   ·   铁匠铺委托簿   ·   截止第 {v.due} 回合",labelStyle);
            GUI.Label(new Rect(16,y+35,viewport.width-50,63),string.Join("、",v.lines.Select(l=>$"{l.Label} {l.delivered}/{l.amount}")),new GUIStyle(smallStyle){wordWrap=true});
            y+=108;
        }
        GUI.Label(new Rect(12,y,viewport.width-50,30),"访客订单在铁匠铺委托簿交付，其他委托在基地行会大厅办理。",smallStyle);
        GUI.EndScrollView();
    }
    private GuildOffice office;
    private bool guildHall, showGuildPrivileges;
    private int guildTab;
    private bool LocalOffice(GuildOffice g) => g!=null &&
        (g.lord==null || g.lord.id==(cityInterfaceLocation??playerTeams.BaseCity)?.ownerFactionId);

    // 只排列大厅的显示顺序，存档、刷新与访客生成保留组织原有索引。
    private System.Collections.Generic.IEnumerable<GuildOffice> LocalOffices =>
        guilds.offices.Where(LocalOffice).OrderByDescending(g=>g.lord!=null);
    private GuildOffice FirstOffice=>LocalOffices.First(g=>g.CanExchange(BuildingDay));

    private Vector2 guildConfirmScroll;
    private string guildMessage, guildPrompt, guildTip;
    private Func<string> guildConfirm;
    private static readonly string[] GuildOfficers = {"勘探长 · 铁脊","巡林官 · 芙蕾","铸造师 · 布洛克","鉴定师 · 露芙",
        "书记官 · 星芒","军需官 · 罗兰","领航员 · 艾登","领主使者"};
    private static readonly string[] GuildPages = {"委托","贡献兑换"};

    private void OnGuildSiteAction(AdventureSite site)
    {
        missionManager?.NotifySiteAction(site);
        if(selectedIncident?.Visit?.site==site) CompleteVisit(selectedIncident);
        else guilds?.Visit(visitedSite);
    }
    private bool HeroCanWearSupply(EquipmentDefinition d)
    {
        foreach(var team in playerTeams.Teams)
        foreach(var hero in team.Characters.Members)
            if(hero.Role==CharacterRole.Hero && hero.equipmentSlots.Exists(slot=>slot.type==d.type &&
                slot.minRank<=d.rank && slot.maxRank>=d.rank && (slot.allowedNames==null || slot.allowedNames.Count==0 ||
                slot.allowedNames.Contains(d.category)))) return true;
        return false;
    }

    private void UpdateGuilds()
    {
        if (guilds==null || guilds.day==BuildingDay) return;
        guilds.forge=Math.Max(guilds.forge,campaign?.strongestCraft ?? 1);
        foreach(var person in playerTeams.Teams.SelectMany(t=>t.Characters.Members).Append(blacksmithWorkshop?.Artisan))
            {
                if(person==null) continue;
                if (person.Role==CharacterRole.Hero)
                    guilds.battle=Math.Max(guilds.battle,2*person.rank-1);
                else foreach (var skill in person.skills)
                {
                    var node=ProductionSkillTreeRegistry.FindNode(skill?.id);
                    if (node==null || skill.level<=0) continue;
                    if (node.branchId=="gem") guilds.gem=Math.Max(guilds.gem,node.tier);
                    if (node.IsBase && node.tree==ProductionSkillTreeType.Forging) guilds.forge=Math.Max(guilds.forge,node.tier);
                }
            }
        // 供货抽样不能改变战斗和工坊使用的 Unity 随机序列。
        var state=UnityEngine.Random.state;
        try { guilds.Tick(BuildingDay,inventory,world.regionCities,playerTeams.BaseCity?.ownerFactionId); }
        finally { UnityEngine.Random.state=state; }
    }
    private void OpenGuildHall()
    {
        UpdateGuilds();
        guildHall=tradeHallOpen=true;
        CraftAudio.Play(Cue.Guild);
        hallScroll[0]=hallScroll[1]=portraitScroll=Vector2.zero;
        selectedOrder=readingOrder=null;
        guildVisit=null;
        SelectOffice(FirstOffice,0);
    }
    private void SelectOffice(GuildOffice g,int tab)
    {
        showGuildPrivileges=false;
        office=g;
        guildTab=tab;
        guildPrompt=guildMessage=null;
        guildConfirm=null;
    }
    private void AskGuild(string prompt,Func<string> action)
    {
        guildConfirmScroll=Vector2.zero;
        guildConfirm=action;
        guildPrompt=prompt;
    }
    private void DrawGuildHall()
    {
        UpdateGuilds();
        if (!LocalOffice(office) || !office.Visible(BuildingDay)) SelectOffice(FirstOffice,guildTab);
        var screen = new Rect(TownRailWidth+8,12,GameUi.Width-TownRailWidth-26,GameUi.Height-24);
        float w=screen.width, h=screen.height;
        bool enabled=GUI.enabled;
        guildTip=null;
        GUI.enabled=enabled && guildConfirm==null && !showGuildPrivileges;
        partySkin.Panel(screen,true);
        GUI.BeginGroup(screen);
        var page=new Rect(0,0,w,h);
        RoomPainting(page,Room.Guild);
        PartySkin.Fill(new Rect(16,91,w-32,2),PartySkin.Rule);
        guildHallIcon ??= Resources.Load<Texture2D>("UI/Town/GuildHall");
        GUI.DrawTexture(new Rect(18,12,70,70),guildHallIcon,ScaleMode.ScaleToFit);
        GUI.Label(new Rect(98,15,300,32),"行会大厅",partySkin.heading);
        GUI.Label(new Rect(98,47,w/2-300,29),"承接各地委托，积累声望，用贡献兑换物资。",partySkin.body);
        for(int i=0;i<GuildPages.Length;i++)
        {
            var tab=PartySkin.TabCell((w-PartySkin.TabSpan(GuildPages.Length))/2,10,i);
            if(partySkin.IconTab(tab,GuildPages[i],guildTab==i,out var icon))
            {
                if(i==1) portraitScroll=Vector2.zero;
                SelectOffice(i==1 ? FirstOffice : office,i);
            }
            if(i==0) HallGlyph(icon,Seal.Commission);
            else DrawGuildCoin(icon);
        }
        var sheet=new Rect(15,97,w-30,h-144);
        GUI.BeginGroup(sheet);
        if(guildTab==0) DrawGuildOrders(sheet.width,sheet.height);
        else DrawContribution(sheet.width,sheet.height);
        GUI.EndGroup();

        var backing=PartySkin.Paper;
        backing.a=.88f;
        PartySkin.Fill(new Rect(w-290,13,270,69),backing,8);
        if(guildTab==0)
        {
            HallGlyph(new Rect(w-279,24,45,45),Seal.Time);
            GUI.Label(new Rect(w-224,16,196,31),$"已接委托   {guilds.Active} / {guilds.Capacity}",partySkin.section);
            GUI.Label(new Rect(w-224,48,196,26),$"{GuildLeague.Period-guilds.day%GuildLeague.Period} 天后换榜",partySkin.hint);
        }
        else
        {
            DrawGuildCoin(new Rect(w-279,24,45,45));
            GUI.Label(new Rect(w-224,16,196,31),$"贡献   {office.credit:N0}",partySkin.section);
            GUI.Label(new Rect(w-224,48,196,26),office.Name,partySkin.hint);
        }
        string hint=guildTab==0 ? "换榜时保留已接委托。行会与领主府的访客委托共用接取名额。" :
            "各组织的贡献分别结算。点击货物可核对明细，兑换后送入基地仓库。";
        GUI.Label(new Rect(16,h-44,w-32,39),guildMessage ?? hint,partySkin.strong);
        GUI.enabled=enabled && guildConfirm==null;
        if(showGuildPrivileges) DrawGuildPrivileges(page);
        GUI.enabled=enabled;
        if(guildConfirm!=null) DrawGuildConfirmation(page);
        else if(!string.IsNullOrEmpty(guildTip)) craftTip=guildTip;
        GUI.EndGroup();
    }

    private void DrawGuildConfirmation(Rect page)
    {
        PartySkin.Fill(page,new Color(0,0,0,.61f));
        var box=AtCenter(page.center,620,335);
        partySkin.Panel(box);
        GUI.BeginGroup(box);
        GUI.Label(new Rect(25,15,500,36),"确认操作",partySkin.heading);
        var desc=new GUIContent(guildPrompt);
        float height=partySkin.body.CalcHeight(desc,533);
        guildConfirmScroll=GUI.BeginScrollView(new Rect(27,62,567,191),guildConfirmScroll,new Rect(0,0,536,height));
        GUI.Label(new Rect(0,0,533,height),desc,partySkin.body);
        GUI.EndScrollView();
        if(partySkin.Button(new Rect(164,271,132,40),"取消")) guildConfirm=null;
        if(partySkin.Button(new Rect(324,271,132,40),"确认",true) && guildConfirm!=null)
        {
            guildMessage=guildConfirm();
            guildConfirm=null;
        }
        GUI.EndGroup();
    }

    private static string Describe(InventoryItem x,int n)
    {
        if(BlueprintOffer.Find(x.item?.definitionId) is BlueprintOffer plan)
        {
            if(plan.gem) return $"{plan.name} ×{n}    {plan.rank}阶 · 宝石图纸";
            var gear=EquipmentRegistry.Find(plan.id);
            var traits=BlueprintCatalog.For(plan.id);
            string text=$"{gear.displayName}图纸 ×{n}    {gear.rank}阶 · {gear.TypeLabel}";
            if(traits.Count==0) return text+" · 普通图纸";
            text+=" · 特殊图纸";
            for(int i=0;i<traits.Count;i++)
            {
                var trait=traits.At(i);
                text+=$"\n{trait}   {BlueprintTraits.Describe(trait,0,true)}";
            }
            return text;
        }
        string detail=x.equipment is EquipmentItem e ? $"{e.rank}阶 {e.QualityLabel} · 强化点 {e.processingPoints}" :
            TreasureChest.IsChest(x.item?.definitionId) ? "基地仓库可直接开启" :
            x.item.rawGemAttributes is RawGemAttributes raw ? $"{x.item.rank}阶  质量 {raw.quality} 光泽 {raw.luster} 花纹 {raw.pattern}" :
            x.item.gemAttributes?.Format() ?? x.item.runeAttributes?.BonusText ?? $"{x.item.rank}阶 {x.item.QualityLabel}";
        return $"{x.displayName} ×{n}    {detail}";
    }
    private static string Bundle(GuildLot lot) => string.Join("\n",lot.goods.Select(x=>Describe(x,x.quantity)));
    private void GuildIcon(Rect r,InventoryItem x)
    {
        if (x.equipment!=null) GUI.DrawTexture(r,GetEquipmentIcon(EquipmentRegistry.Find(x.equipment.definitionId)),ScaleMode.ScaleToFit);
        else DrawResource(r,x.item.definitionId);
    }
}
