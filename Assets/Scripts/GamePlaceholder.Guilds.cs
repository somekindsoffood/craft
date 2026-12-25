using System;
using System.Linq;
using System.Collections.Generic;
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
    private GuildBranch guildShop;
    private bool guildHall, guildSelling;
    private int guildTab;
    private Vector2 guildListScroll, guildScroll, guildConfirmScroll;
    private string guildMessage, guildPrompt, guildTip;
    private Func<string> guildConfirm;
    private readonly Dictionary<Guild,GameUnit> guildPortraits = new();
    private static readonly string[] GuildFaces = {"dwarf_miner","elf_huntress","dwarf_longbeard","elf_scout",
        "elf_charm_witch","human_templar_knight","human_skirmisher","archer_001"};
    private static readonly string[] GuildOfficers = {"勘探长 · 铁脊","巡林官 · 芙蕾","铸造师 · 布洛克","鉴定师 · 露芙",
        "书记官 · 星芒","军需官 · 罗兰","领航员 · 艾登","领主使者"};
    private static readonly string[] GuildPages = {"委托书","贡献兑换","商品交易","声望奖励"};

    private void OnGuildSiteAction(AdventureSite site)
    {
        missionManager?.NotifySiteAction(site);
        guilds?.Visit(visitedSite);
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
        foreach (var team in playerTeams.Teams)
            foreach (var person in team.Characters.Members)
            {
                if (person.Role==CharacterRole.Hero)
                    guilds.battle=Math.Max(guilds.battle,2*person.rank-1);
                else foreach (var skill in person.skills)
                {
                    var node=ProductionSkillTreeRegistry.FindNode(skill?.id);
                    if (node==null || skill.level<=0) continue;
                    if (node.branchId=="gem") guilds.gem=Math.Max(guilds.gem,node.tier);
                    if (node.branchId is "forging" or "crafting") guilds.forge=Math.Max(guilds.forge,node.tier);
                }
            }
        // 供货抽样不能改变战斗和工坊使用的 Unity 随机序列。
        var state=UnityEngine.Random.state;
        try { guilds.Tick(BuildingDay,inventory,world.regionCities); }
        finally { UnityEngine.Random.state=state; }
    }
    private void OpenGuildHall()
    {
        UpdateGuilds();
        guildHall=tradeHallOpen=true;
        CraftAudio.Play(Cue.Guild);
        guildListScroll=portraitScroll=Vector2.zero;
        guildFilter=0;
        var first=guilds.offices.FirstOrDefault(g=>g.board.Any(t=>t.accepted)) ?? guilds.offices[0];
        SelectOffice(first,0);
    }
    private void SelectOffice(GuildOffice g,int tab)
    {
        if (office!=g) selectedOrder=null;
        office=g;
        guildTab=tab;
        guildPrompt=guildMessage=null;
        guildConfirm=null;
        guildScroll=Vector2.zero;
        guildSelling=false;
        guildShop=null;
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
        if (!office.Visible(BuildingDay)) SelectOffice(guilds.offices[0],0);
        var matrix=GUI.matrix;
        float scale=Mathf.Min((GameUi.Width-TownRailWidth)/1160f,GameUi.Height/680f);
        GUIUtility.ScaleAroundPivot(Vector2.one*scale,Vector2.zero);
        var panel=new Rect(((GameUi.Width+TownRailWidth)/scale-1140)/2,(GameUi.Height/scale-660)/2,1140,660);
        partySkin.Panel(panel);
        GUI.BeginGroup(panel);
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && guildConfirm==null;
        guildTip=null;
        GUI.Label(new Rect(24,12,960,38),$"行会大厅     ·     {playerTeams.BaseCity.name}     ·     {gold:N0} 金币",headingStyle);
        if (PageCloseButton(new Rect(0,0,1140,660))) tradeHallOpen=false;
        DrawGuildSidebar();
        for (int i=0;i<4;i++)
        {
            var tab=new Rect(320+199*i,63,190,39);
            if(partySkin.Button(tab,GuildPages[i],i==guildTab)) SelectOffice(office,i);
        }
        DrawGuildSeal(new Rect(321,107,33,33),office);
        GUI.Label(new Rect(363,107,561,33),$"{office.Name}    ·    {GuildOfficers[(int)office.kind]}    ·    {GuildOffice.Ranks[office.Level]}  {office.Fame}/{GuildOffice.Thresholds[office.Level+1]}",labelStyle);
        DrawGuildCoin(new Rect(925,111,24,24));
        GUI.Label(new Rect(956,107,160,33),$"贡献  {office.credit:N0}",partySkin.section);
        if (office.closed>=0 && guildTab!=0 && (guildTab!=1 || !office.CanExchange(BuildingDay)))
            GUI.Label(new Rect(322,170,770,60),"该势力已灭亡。已完成委托仍可结算，剩余供应限 30 天内兑换。",labelStyle);
        else switch(guildTab)
        {
            case 0: DrawGuildOrders(); break;
            case 1: DrawContribution(); break;
            case 2: DrawGuildTrade(); break;
            case 3: DrawGuildRanks(); break;
        }
        GUI.Label(new Rect(319,604,805,45),guildMessage ?? (guildTab==0 ?
            "点击左侧委托阅读详情，点击人物肖像进入该组织的兑换货柜。" :
            "贡献仅在所属组织使用。交货、兑换与刷新卷均使用基地仓库。"),smallStyle);
        GUI.enabled=enabled;
        if (guildConfirm!=null)
        {
            ShopFill(new Rect(0,0,1140,660),new Color(0,0,0,.67f));
            var box=new Rect(260,162,620,335);
            partySkin.Panel(box);
            GUI.Label(new Rect(285,177,500,36),"确认操作",headingStyle);
            var wrap=new GUIStyle(labelStyle){wordWrap=true};
            var desc=new GUIContent(guildPrompt);
            float height=wrap.CalcHeight(desc,533);
            guildConfirmScroll=GUI.BeginScrollView(new Rect(287,224,567,191),guildConfirmScroll,new Rect(0,0,536,height));
            GUI.Label(new Rect(0,0,533,height),desc,wrap);
            GUI.EndScrollView();
            if (PageCloseButton(box) || GUI.Button(new Rect(420,433,132,40),"取消",mapInfoButtonStyle)) guildConfirm=null;
            if (GUI.Button(new Rect(591,433,132,40),"确认",mapInfoButtonStyle) && guildConfirm!=null)
            {
                guildMessage=guildConfirm();
                guildConfirm=null;
            }
        }
        else if(!string.IsNullOrEmpty(guildTip))
        {
            var mouse=Event.current.mousePosition;
            var style=new GUIStyle(smallStyle){wordWrap=true};
            float h=Mathf.Min(400,style.CalcHeight(new GUIContent(guildTip),370)+22);
            var tip=new Rect(Mathf.Min(740,mouse.x+12),Mathf.Min(650-h,mouse.y+16),395,h);
            partySkin.Panel(tip);
            GUI.Label(ShopInset(tip,10),guildTip,style);
        }
        GUI.EndGroup();
        GUI.matrix=matrix;
    }

    private static string Describe(InventoryItem x,int n)
    {
        string detail=x.equipment is EquipmentItem e ? $"{e.rank}阶 {e.QualityLabel} · 强化点 {e.processingPoints}" :
            x.key!=null ? "钥匙 "+x.key.Label :
            x.item.rawGemAttributes is RawGemAttributes raw ? $"{x.item.rank}阶  质量 {raw.quality} 光泽 {raw.luster} 花纹 {raw.pattern}" :
            x.item.gemAttributes?.Format() ?? x.item.runeAttributes?.BonusText ?? $"{x.item.rank}阶 {x.item.QualityLabel}";
        return $"{x.displayName} ×{n}    {detail}";
    }
    private static string Bundle(GuildLot lot) => string.Join("\n",lot.goods.Select(x=>Describe(x,x.quantity)));
    private void GuildIcon(Rect r,InventoryItem x)
    {
        if (x.equipment!=null) GUI.DrawTexture(r,GetEquipmentIcon(EquipmentRegistry.Find(x.equipment.definitionId)),ScaleMode.ScaleToFit);
        else DrawTradingItemIcon(r,x.item.definitionId,x.displayName,Color.white);
    }
    private void DrawContribution()
    {
        int day=guilds.day;
        bool enabled=GUI.enabled;
        if(office.closed>=0) GUI.Label(new Rect(322,148,720,35),$"势力已灭亡，剩余 {office.closed+30-day} 天清算期。",labelStyle);
        else
        {
            GUI.Label(new Rect(321,151,390,29),$"{7-day%7} 天后补货    {office.SealName} ×{inventory.GetQuantity(office.Seal)}",smallStyle);
            GUI.enabled=enabled && !office.boughtSeal && office.credit>=60;
            if(GUI.Button(new Rect(697,146,217,36),office.boughtSeal ? "本期已兑换刷新卷" : "60 贡献兑换刷新卷",mapInfoButtonStyle))
                AskGuild("消耗 60 贡献兑换 1 张"+office.SealName+"。每个自然补货期仅限一次。",()=>{
                    if(!office.BuySeal(inventory)) return "无法兑换。";
                    return "刷新卷已入库。";
                });
            GUI.enabled=enabled && inventory.HasItem(office.Seal);
            if(GUI.Button(new Rect(923,146,177,36),"用卷刷新供应",mapInfoButtonStyle))
                AskGuild($"消耗 1 张{office.SealName}，替换本组织全部兑换货品。自然补货日期不变。",()=>
                    office.Reroll(inventory,guilds.rng) ? "已刷新贡献供应。" : "无法刷新。");
            GUI.enabled=enabled;
        }
        DrawGuildCabinet();
    }
    private void DrawGuildRanks()
    {
        string Pool(bool primary)=>string.Join("、",Enumerable.Range(0,GuildSupply.Labels.Length)
            .Where(i=>GuildSupply.Offers(office.kind,(GuildProduct)i) && (GuildSupply.Map[i,0]==office.kind)==primary)
            .Select(i=>GuildSupply.Labels[i]));
        for (int i=0;i<4;i++)
        {
            float y=155+i*55;
            if(i==office.Level) GUI.DrawTexture(new Rect(316,y,790,50),navigationActiveTexture);
            GUI.Label(new Rect(332,y+11,767,30),$"{GuildOffice.Ranks[i]}   {GuildOffice.Thresholds[i]}     ·     最高 {GuildOffice.Grades[i+1]}     ·     常规 {4+i}    稀有 {i}    特供 {Math.Max(0,i-1)}     ·     首达送卷 {i}",labelStyle);
        }
        var wrap=new GUIStyle(smallStyle){wordWrap=true};
        GUI.Label(new Rect(327,384,774,91),(office.lord==null ? "主供  "+Pool(true) : "本地领主府按势力独立供货")+"\n次供  "+Pool(false),wrap);
        int need=GuildSupply.FocusRank(office.kind);
        GUI.Label(new Rect(327,472,755,29),$"供应偏好    ·    {GuildOffice.Ranks[need]}解锁    ·    下次补货或用卷刷新时生效",labelStyle);
        var choices=GuildSupply.Choices[(int)office.kind];
        if (office.kind==Guild.Magic && office.Level<2) choices=choices.Take(7).ToArray();
        if (office.kind==Guild.Explorer)
            choices=Enumerable.Range(0,3).Select(i=>ChestRewards.Themes[office.supplyTier-1,i].name).ToArray();
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && office.Level>=need;
        if (GUI.Button(new Rect(322,513,108,39),"上一项",mapInfoButtonStyle)) office.focus=(office.focus+choices.Length)%(choices.Length+1);
        GUI.Label(new Rect(465,518,326,32),office.focus==0 ? "不限" : choices[office.focus-1],labelStyle);
        if (GUI.Button(new Rect(587,513,108,39),"下一项",mapInfoButtonStyle)) office.focus=(office.focus+1)%(choices.Length+1);
        GUI.enabled=enabled;
        string benefit = office.kind switch {
            Guild.Mine=>"信赖保底完美矿物，尊敬可偏向矿物、魔石或建材。",
            Guild.Forest=>"信赖开放精英营地情报，尊敬可指定常规栏兽材或木材。",
            Guild.Forge=>"友善可选类别，信赖与尊敬增加查缺补漏的图纸栏。",
            Guild.Jewel=>"友善可选系列，信赖保底高属性原石，尊敬保底宝石图纸。",
            Guild.Magic=>"友善可选符文类型，信赖可选起源，尊敬保底同起源组合。",
            Guild.Knight=>"信赖保底史诗装备，尊敬特供装备优先匹配现有英雄，并保底圣遗物。",
            Guild.Explorer=>"友善、信赖、尊敬分别保底中型、大型、超大宝箱。主题随实际供应阶位变化。",
            _=>"共用所属势力声望和兑换库存，每期第 2 格固定供应一张装备图纸。"
        };
        GUI.Label(new Rect(327,564,765,29),benefit,smallStyle);
        if(office.kind==Guild.Forest && office.Level>=2)
        {
            var camp=campManager?.Camps.Where(c=>c.isElite && c.warband!=null)
                .OrderBy(c=>MapExploration.HexRange(playerTeams.BaseCity.tile,c.warband.tile)).FirstOrDefault();
            GUI.Label(new Rect(716,518,381,32),camp==null ? "暂无精英营地情报" :
                $"精英营地  {camp.warband.tile.x}, {camp.warband.tile.y}   ·   {camp.definition.rank}阶",smallStyle);
        }
    }

    private InventorySystem GuildTradeBag(WorldLocation city) =>
        city==playerTeams.BaseCity ? inventory :
        city==cityInterfaceLocation && IsPlayerAtLocation(city) && !activeTeam.isMoving ? TeamBag : null;

    private void DrawGuildTrade()
    {
        var home=playerTeams.BaseCity;
        var options=office.branches.Where(b=>office.lord==null || office.lord.id==b.city.ownerFactionId)
            .OrderByDescending(b=>b.city==cityInterfaceLocation).ThenByDescending(b=>b.city==home).ThenByDescending(b=>TradeConvoy.Eligible(b.city,home)).ToList();
        if (options.Count==0)
        {
            GUI.Label(new Rect(325,175,735,70),"暂时没有开业的分会。",labelStyle);
            return;
        }
        if(!options.Contains(guildShop)) guildShop=options[0];
        int at=options.IndexOf(guildShop);
        if(GUI.Button(new Rect(320,146,80,35),"上城",mapInfoButtonStyle))
        { guildShop=options[(at+options.Count-1)%options.Count]; guildSelling=false; guildScroll=Vector2.zero; }
        if(GUI.Button(new Rect(623,146,80,35),"下城",mapInfoButtonStyle))
        { guildShop=options[(at+1)%options.Count]; guildSelling=false; guildScroll=Vector2.zero; }
        var branch=guildShop;
        var city=branch.city;
        var bag=GuildTradeBag(city);
        bool local=bag!=null;
        if(!local) guildSelling=false;
        bool enabled=GUI.enabled;
        GUI.Label(new Rect(413,150,209,30),$"{city.name}  {options.IndexOf(branch)+1}/{options.Count}",labelStyle);
        if(GUI.Button(new Rect(766,146,151,35),"采购商品",mapInfoButtonStyle)) { guildSelling=false; guildScroll=Vector2.zero; }
        GUI.enabled=enabled && local;
        if(GUI.Button(new Rect(930,146,165,35),city==home ? "出售仓库物品" : "出售随队物品",mapInfoButtonStyle)) { guildSelling=true; guildScroll=Vector2.zero; }
        GUI.enabled=enabled;
        bool can=local || !DistrictMode && TradeConvoy.Eligible(city,home) && city.nextRemoteOrder<=TradeDay;
        GUI.Label(new Rect(320,192,796,31),$"{3-guilds.day%3} 天后换货    ·    "+(local ? $"{(city==home ? "基地仓库" : "随队背包")}   ·   剩余收购 {branch.remaining} 组" :
            DistrictMode ? "远程采购暂停，仅限本地交易" : !TradeConvoy.Eligible(city,home) ? "友善城市可远程采购，出售需到当地" :
            !can ? $"车队冷却 {city.nextRemoteOrder-TradeDay:0.0} 天" : $"远程采购由车队配送，与贸易大厅共用 {TradeConvoy.OrderDelay(city,fealty.realm,fealty.Tier)} 天冷却"),smallStyle);
        var items=guildSelling ? bag.GetItems().Where(x=>GuildBranch.Buys(office,bag,x)).ToList() : null;
        int count=items?.Count ?? branch.stock.Count;
        if(count==0) GUI.Label(new Rect(329,243,720,37),"暂无符合本组织采购偏好的物品。",labelStyle);
        guildScroll=GUI.BeginScrollView(new Rect(316,228,804,366),guildScroll,new Rect(0,0,780,count*81));
        for (int i=0;i<count;i++)
        {
            var lot=guildSelling ? null : branch.stock[i];
            var x=lot?.goods[0] ?? items[i];
            int quantity=x.quantity;
            int price=lot?.price ?? GuildBranch.Value(x)*quantity*3/4;
            int y=i*81;
            partySkin.Panel(new Rect(0,y,772,75),true);
            GuildIcon(new Rect(7,y+7,60,60),x);
            GUI.Label(new Rect(79,y+7,462,30),lot?.Label ?? $"{x.displayName} ×{quantity}",labelStyle);
            GUI.Label(new Rect(79,y+40,510,27),Describe(x,quantity),smallStyle);
            GUI.enabled=enabled && (lot==null ? branch.remaining>0 && local : !lot.sold && can && gold>=price);
            if(GUI.Button(new Rect(580,y+16,177,43),lot?.sold==true ? "售罄" : $"{(lot==null ? "卖出" : "买入")} {price:N0} 金币",mapInfoButtonStyle))
            {
                if (lot!=null) AskGuild($"支付 {price} 金币"+(local ? (city==home ? "，直接入库" : "，放入随队背包") : "，由车队运回基地")+"\n"+Bundle(lot),
                    ()=>BuyGuildGoods(branch,lot));
                else AskGuild($"整组出售，获得 {price} 金币\n"+Describe(x,quantity),()=>
                {
                    if (GuildTradeBag(branch.city)!=bag || !office.branches.Contains(branch) ||
                        !branch.Sell(office,bag,x,quantity,price,ref gold)) return "货物或分会已变化，请重新选择。";
                    PracticeAction(PracticeEvent.Income,price);
                    return $"已出售，获得 {price:N0} 金币。";
                });
            }
            GUI.enabled=enabled;
        }
        GUI.EndScrollView();
    }

    private string BuyGuildGoods(GuildBranch branch,GuildLot lot)
    {
        var city=branch.city;
        var home=playerTeams.BaseCity;
        if(!office.branches.Contains(branch) || !branch.stock.Contains(lot) || lot.sold ||
            office.lord!=null && office.lord.id!=city.ownerFactionId) return "分会已换货，请重新选择。";
        if(gold<lot.price) return "金币不足。";
        var destination=GuildTradeBag(city);
        if (destination!=null)
        {
            if (!destination.CanStoreBatch(lot.goods)) return "储物空间或材料堆叠余量不足，未扣款。";
            foreach(var item in lot.goods) destination.Receive(item);
        }
        else
        {
            if(DistrictMode || !TradeConvoy.Eligible(city,home) || TradeDay<city.nextRemoteOrder) return "当前无法从该城市发车。";
            var path=FindPath(city.tile,home.tile);
            if (path==null || path.Count==0) return "没有通往基地的陆路。";
            var cart=new TradeConvoy{originName=city.name,factionId=city.ownerFactionId,origin=city.tile,
                tile=city.tile,destination=home.tile,route=path};
            cart.cargo.AddRange(lot.goods);
            convoys.Add(cart);
            city.nextRemoteOrder=TradeDay+TradeConvoy.OrderDelay(city,fealty.realm,fealty.Tier);
        }
        gold-=lot.price;
        lot.sold=true;
        return city==home ? "商品已送入基地仓库。" : destination!=null ? "已交给当前队伍。" : "车队已出发，可在贸易大厅查看。";
    }
}
