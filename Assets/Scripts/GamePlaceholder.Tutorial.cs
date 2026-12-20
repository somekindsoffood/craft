using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum Lesson
{
    Audience, ForgeStation, Swords, DeliverSwords,
    HireMaker, AssignMaker, Bows, DeliverBows,
    Stock, List, Sell, Counter,
    Market, Practice, Hammer,
    Hero, Team, Transfer, Water, Wind, Mine, Home,
    Processing, HireSmith, AssignSmith, Gift, Polish,
    Equip, Soldiers, Escort, March, Fight, Harvest, Return, Graduate, Complete
}

[Serializable]
public sealed class TutorialProgress
{
    public Lesson step;
    public int count;
    public Vector2Int[] sites;
    public float[] refill = new float[3];
    [System.Runtime.Serialization.OptionalField] public int delivered;
    [System.Runtime.Serialization.OptionalField] public string[] kitIds;
    public Vector2Int deposit;
    public string depositId;
}

public sealed partial class GamePlaceholder
{
    private TutorialProgress LessonState => campaign?.tutorial;
    private bool Teaching => LessonState != null && LessonState.step != Lesson.Complete;
    private static readonly SiteKind[] lessonKinds = { SiteKind.Watermill, SiteKind.Windmill, SiteKind.Mine };
    private WorldLocation[] lessonSites;
    private WorldLocation lessonDeposit;
    private const string Sword = "iron_sword_001", Bow = EquipmentRegistry.HunterBowId;
    private const string SmithId = "lesson_smith", MakerId = "lesson_maker", RefinerId = "lesson_refiner";
    private GameCharacter Apprentice(string id) => playerTeams.Base.Characters.Members.First(c => c.id == id);

    private void ChooseTutorialCity()
    {
        // 与地点生成共用沿陆地的三步搜索，优先选择无需改变地形的起点。
        List<Vector2Int> best = null;
        foreach (var city in world.regionCities)
        {
            if (city.race != SettlementRace.Human) continue;
            var cells = SiteTiles(city.tile, 3, null, 1).Select(entry => entry.tile).ToList();
            if (cells.Count < 4) continue;
            int high = 0, flat = 0;
            foreach (var p in cells)
            {
                var terrain = world.terrain[p.y * world.width + p.x];
                if (AdventureSite.TerrainFor(SiteKind.Mine).Allows(terrain)) high++;
                if (terrain == TerrainType.Plains) flat++;
            }
            if (high >= 2 && flat >= 4)
            {
                world.playerSpawnTile = city.tile;
                return;
            }
            if (best != null && cells.Count <= best.Count) continue;
            best = cells;
            world.playerSpawnTile = city.tile;
        }
        // 极端地貌下只补足开局三座设施和采集点需要的空地，不覆盖城市和已有地点。
        if (best == null) throw new InvalidOperationException("教学地图缺少适合的起点。");
        foreach (var type in new[] { TerrainType.Hills, TerrainType.Plains, TerrainType.Plains, TerrainType.Plains })
        {
            int index = best.FindIndex(p => world.terrain[p.y * world.width + p.x] == type);
            if (index < 0) index = best.Count - 1;
            var tile = best[index];
            world.terrain[tile.y * world.width + tile.x] = type;
            best.RemoveAt(index);
        }
    }

    private GameCharacter ApprenticeHire(string id, string skill)
    {
        var artisan = CharacterRegistry.CreateCraftsman(id,UnitRace.Human);
        if (!ArtisanGrowth.Train(artisan,skill)) throw new InvalidOperationException(skill);
        playerTeams.Recruit(playerTeams.Base,artisan);
        return artisan;
    }

    private void StartTutorial(Vector2Int tile)
    {
        gold = 0;
        campaign.tutorial = new TutorialProgress();
        var city = world.regionCities.Find(c => c.tile == tile);
        playerTeams.SetBaseCity(city,TileCenter(tile));
        ApprenticeHire(SmithId,"production_forging_forging_1");
    }

    private void PlaceTutorialSites()
    {
        var state = LessonState;
        lessonSites = new WorldLocation[3];
        bool initial = state.sites == null;
        if (initial) state.sites = new Vector2Int[3];
        // 先给地形受限的矿坑选址。
        for (int i = 2; i >= 0; i--)
        {
            var kind = lessonKinds[i];
            if (initial)
                state.sites[i] = SiteTiles(playerTeams.BaseCity.tile,3,null,1)
                    .First(c => AdventureSite.TerrainFor(kind).Allows(world.terrain[c.tile.y*world.width+c.tile.x])).tile;
            var loc = lessonSites[i] = AddSite(kind,0,state.sites[i]);
            loc.site.RestoreRefill(state.refill[i] + SiteTime);
        }
        if (state.step >= Lesson.Escort && state.step <= Lesson.Return) SpawnLessonDeposit();
    }

    private void SpawnLessonDeposit()
    {
        var state = LessonState;
        if (state.depositId == null)
        {
            foreach (var (tile,_,_) in SiteTiles(playerTeams.BaseCity.tile,3,null,1))
            {
                var terrain = world.terrain[tile.y * world.width + tile.x];
                var def = GatheringLocationSystem.Definitions.FirstOrDefault(d => d.EncounterRank == 1 && d.allowedTerrain.Allows(terrain));
                if (def == null) continue;
                state.deposit = tile;
                state.depositId = def.id;
                break;
            }
        }
        var definition = GatheringLocationSystem.Definitions.First(d => d.id == state.depositId);
        lessonDeposit = world.locations.Find(l => l.playerOnly && l.tile == state.deposit);
        if (lessonDeposit == null)
        {
            var deposit = GatheringLocationSystem.CreateState(definition,GatheringRichness.Barren,new System.Random(settings.seed));
            lessonDeposit = new WorldLocation { tile = state.deposit, type = WorldLocationType.Gathering,
                name = "贫瘠的" + definition.displayName, gathering = deposit, playerOnly = true };
            world.locations.Add(lessonDeposit);
        }
        lessonDeposit.events = new LocationEventState(settings.seed,lessonDeposit.gathering,1,state.step <= Lesson.Fight);
    }

    private void IssueMaterials()
    {
        foreach (var type in new[] { ItemType.Mineral, ItemType.Wood, ItemType.Leather, ItemType.Bone,
            ItemType.MagicStone, ItemType.Fur, ItemType.Blood, ItemType.Soul })
        {
            var item = ItemRegistry.Definitions.First(d => d.type == type && (type != ItemType.Wood || d.displayName == "橡木") && d.rank == ItemRegistry.MaterialTier(1) && d.IsStackable).CreateInstance();
            item.SetQuality(ItemQuality.Normal);
            inventory.Receive(item.ToInventoryItem(100));
        }
    }

    // 旧教学存档只记录了精锻和穿戴的件数，按英雄栏位找回已经赠送的三件装备。
    private void RestoreLessonKit()
    {
        if (Step is not (Lesson.Polish or Lesson.Equip) || LessonState.kitIds != null || Captain == null) return;
        var bag = inventory.GetItems().Concat(TeamBag.GetItems()).Select(i => i.equipment)
            .Where(e => e != null && e.rank == 1 && !e.playerCrafted &&
                (e.quality == EquipmentQuality.Qualified && e.processingPoints == 1 ||
                 e.quality == EquipmentQuality.Fine && e.processingPoints == 0)).ToList();
        LessonState.kitIds = Captain.equipmentSlots.Take(3).Select(slot =>
            (slot.equippedItem ?? bag.FirstOrDefault(e => slot.Accepts(e)))?.instanceId).ToArray();
    }

    private void IssueArmor()
    {
        LessonState.kitIds = new string[3];
        for (int i = 0; i < 3; i++)
        {
            var slot = Captain.equipmentSlots[i];
            var gear = EquipmentRegistry.Definitions.First(d => d.rank == 1 && slot.allowedNames.Contains(d.category)).CreateInstance();
            gear.SetQuality(EquipmentQuality.Qualified);
            LessonState.kitIds[i] = gear.instanceId;
            gear.processingPoints = 1;
            inventory.Receive(gear.ToInventoryItem());
            foreach (var part in EquipmentRefinementRules.GetRequirements(gear))
                inventory.Receive(ItemRegistry.CreateInstance(part.ItemId).ToInventoryItem(part.amount));
        }
    }

    private static int Bonus(Lesson step) => step switch
    {
        Lesson.Audience => 3000, Lesson.DeliverSwords => 1800, Lesson.DeliverBows => 2400,
        Lesson.Sell => 1500, Lesson.Counter => 1200, Lesson.Hammer => 2500,
        Lesson.Home => 3000, Lesson.Polish => 3000, Lesson.Return => 5000,
        _ => 100
    };

    private void AdvanceLesson()
    {
        gold += Bonus(LessonState.step);
        LessonState.count = 0;
        LessonState.step++;
        if (LessonState.step == Lesson.Escort) LessonState.step = Lesson.March;
    }

    private const string CaptainId = "lesson_captain";
    private GameCharacter Captain => activeTeam.Characters.Members.FirstOrDefault(c => c.id == CaptainId);
    private Lesson Step => LessonState?.step ?? Lesson.Complete;
    private MissionInstance lessonOrder;
    private bool Kit(EquipmentItem e) => e?.instanceId != null && LessonState?.kitIds?.Contains(e.instanceId) == true;
    private bool GuaranteedPolish(EquipmentItem e) => Step == Lesson.Polish && Kit(e);
    private bool Stationed(BlacksmithFunction f, string id) => blacksmithWorkshop.GetWorkers(f).Any(c => c.id == id);
    private bool InBase(string id) => playerTeams.Base.Characters.Members.Any(c => c.id == id);
    private string RecruitId => Step switch
    {
        Lesson.HireMaker => MakerId, Lesson.HireSmith => RefinerId, Lesson.Hero => CaptainId, _ => null
    };
    private void OfferRecruit(TavernRecruitmentSystem tavern)
    {
        string id = RecruitId;
        if (id == null || cityInterfaceLocation != playerTeams.BaseCity || InBase(id) ||
            tavern.Recruits.Any(r => r.character.id == id)) return;
        bool hero = id == CaptainId;
        var person = hero ? CharacterRegistry.CreateProfessionInstance("human_warrior",UnitRace.Human,id,new System.Random(settings.seed))
            : CharacterRegistry.CreateCraftsman(id,UnitRace.Human);
        if (hero) person.displayName = "雷恩";
        else ArtisanGrowth.Train(person,id == MakerId ? "production_forging_crafting_1" :
            ProductionSkillTreeRegistry.Find(ProductionSkillTreeType.Processing).branches.First(b => b.id == "craftsmanship").nodes[0].id);
        tavern.Offer(new TavernRecruit { character = person, cost = hero ? TavernRecruitmentSystem.HeroCost(person) : 300 });
        selectedTavernRecruitIndex = -1;
        tavernListScroll = Vector2.zero;
    }

    // 普通委托池会随城市刷新，读档时根据教学进度重建领主订单。
    private void PrepareLessonOrder()
    {
        if (Step > Lesson.DeliverSwords && Step is not (Lesson.Bows or Lesson.DeliverBows)) return;
        bool first = Step <= Lesson.DeliverSwords;
        var def = EquipmentRegistry.Find(first ? Sword : Bow);
        const int amount = 1;
        LessonState.delivered = Mathf.Min(amount, LessonState.delivered);
        lessonOrder = new MissionInstance
        {
            id = "lesson_order_" + def.id, publisher = playerTeams.BaseCity,
            type = MissionType.CraftOrder, settlementMode = MissionSettlementMode.AllRequired,
            title = first ? "边境急报 · 一把铁剑" : "斥候补给 · 一把猎弓",
            recipeId = def.id, targetName = def.displayName, equipmentType = def.type, equipmentCategory = def.category,
            rank = 1, requestedRank = 1, requestedQuantity = amount, submittedQuantity = LessonState.delivered,
            minimumQuality = EquipmentQuality.Damaged, expiresDay = int.MaxValue,
            reward = new MissionReward { gold = Bonus(first ? Lesson.DeliverSwords : Lesson.DeliverBows) }
        };
        missionManager.PostPriorityOrder(lessonOrder);
        // 旧档可能已交付部分铁剑，达到新数量即可直接领奖。
        if (Step != Lesson.Audience && missionManager.Accept(lessonOrder) && lessonOrder.IsComplete)
            lessonOrder.state = MissionState.ReadyToTurnIn;
    }

    // 首单缩至一把，补齐教学经验，保留备货三把、练习一把后升到二级的节奏。
    private int FirstOrderTraining => Mathf.Max(0, ArtisanGrowth.ExperienceForLevel(2)
        - 4 * ArtisanGrowth.CraftExperience(1) - Apprentice(SmithId).productionExperience);

    private void SettleLessonOrder(MissionInstance order)
    {
        if (order != lessonOrder) return;
        if (Step == Lesson.DeliverSwords) GrantProductionExperience(Apprentice(SmithId), FirstOrderTraining);
        // 金币已经通过委托系统结算。
        lessonOrder = null;
        LessonState.delivered = LessonState.count = 0;
        LessonState.step = Step == Lesson.DeliverSwords ? Lesson.HireMaker : Lesson.Stock;
    }

    private BlacksmithFunction LessonStation => Step switch
    {
        Lesson.AssignMaker or Lesson.Bows => BlacksmithFunction.Crafting,
        Lesson.AssignSmith or Lesson.Polish => BlacksmithFunction.Processing,
        _ => BlacksmithFunction.Forging
    };
    private string WorkerId => Step switch
    {
        Lesson.AssignMaker => MakerId,
        Lesson.AssignSmith => RefinerId, _ => SmithId
    };
    private bool Assigning => Step is Lesson.ForgeStation or Lesson.AssignMaker or Lesson.AssignSmith;
    private string Recipe => Step switch
    {
        Lesson.Swords or Lesson.Stock or Lesson.Practice => Sword, Lesson.Bows => Bow, _ => null
    };
    private int Goal => Step switch
    {
        Lesson.Stock => 3,
        Lesson.Practice => 1,
        _ => lessonOrder.requestedQuantity
    };
    private int Queued => blacksmithWorkshop.GetQueue(LessonStation).Count(j => j.blueprintId == Recipe);
    private int Listed => inventory.GetItems().Where(i => i.equipment?.definitionId == Sword &&
        inventory.Counter.IsListed(i)).Sum(i => i.quantity);
    private bool NeedsListing => Step == Lesson.List || (Step == Lesson.Sell && Listed + LessonState.count < 3);
    private bool AtHome => playerTeams.AtBase(activeTeam);
    private bool HaveCargo => TeamBag.GetItems().Count > 0;
    private string HammerId => ArtisanGrowth.SpeedId(ArtisanGrowth.Forging,1);

    // 教学只观察正常系统的结果。入队、候选人预览、打开地点等都不算完成。
    private void ObserveLesson()
    {
        var state = LessonState;
        switch (Step)
        {
            case Lesson.Audience:
                if (!missionManager.IsAccepted(lessonOrder)) return;
                IssueMaterials();
                blacksmithWorkshop.BlueprintProficiency.Learn(Sword);
                break;
            case Lesson.ForgeStation: case Lesson.AssignMaker: case Lesson.AssignSmith:
                if (!Stationed(LessonStation,WorkerId)) return;
                if (Step == Lesson.AssignMaker)
                {
                    blacksmithWorkshop.BlueprintProficiency.Learn(Bow);
                    AdvanceLesson();
                    PrepareLessonOrder();
                    return;
                }
                break;
            case Lesson.Swords: case Lesson.Bows: case Lesson.Stock:
                state.count = inventory.GetItems().Where(i => i.equipment?.definitionId == Recipe &&
                    i.equipment.playerCrafted).Sum(i => i.quantity) + state.delivered;
                if (state.count < Goal) return;
                break;
            case Lesson.Practice:
                if (state.count < 1 || Apprentice(SmithId).level < 2) return;
                break;
            case Lesson.HireMaker: case Lesson.HireSmith: case Lesson.Hero:
                if (!InBase(RecruitId)) return;
                break;
            case Lesson.List: if (Listed < 3) return; break;
            case Lesson.Sell: if (state.count < 3) return; break;
            case Lesson.Counter: if (playerTeams.TechnologyTree[Technology.Counter] < 2) return; break;
            case Lesson.Hammer:
                if (Apprentice(SmithId).GetSkillLevel(HammerId,SkillType.Production) < 1) return;
                break;
            case Lesson.Team: if (playerTeams.TeamCount < 1) return; break;
            case Lesson.Transfer: if (activeTeam.IsBase || Captain == null) return; break;
            case Lesson.Home: case Lesson.Return: if (!AtHome || HaveCargo) return; break;
            case Lesson.Processing: if (playerTeams.TechnologyTree[Technology.Processing] < 1) return; break;
            case Lesson.Gift: IssueArmor(); break;
            case Lesson.Polish:
                state.count = inventory.GetItems().Count(i => Kit(i.equipment) && i.equipment.processingPoints == 0);
                if (state.count < 3) return;
                break;
            case Lesson.Equip:
                if (Captain == null || Captain.equipmentSlots.Count(s => Kit(s.equippedItem)) < 3) return;
                break;
            case Lesson.Escort: break; // 兼容旧存档，采集无需调离工匠。
            case Lesson.March: case Lesson.Fight:
                if (activeTeam.playerGatheringLocation != lessonDeposit) return;
                if (Step == Lesson.Fight && (activeTeam.encounter != null || lessonDeposit.events.Pending == LocationEventKind.Attack)) return;
                break;
            case Lesson.Harvest: if (lessonDeposit.gathering.miningProgress <= 0) return; break;
            case Lesson.Graduate:
                if (activeBottomTab >= 0) return;
                notice = "教学完成！领主奖励 5000 金币。现在可以自由经营，在领主大厅接取新的委托。";
                break;
            default: return;
        }
        AdvanceLesson();
    }
    private static readonly string[] chapterNames = { "边境急报", "第二位工匠", "开门迎客", "快锤入门", "第一次远行", "精锻护具", "保卫采集队" };
    internal static void GuideArrow(Vector2 tip)
    {
        tip.x += Mathf.Sin(Time.time*5f)*4;
        for (int outline = 2; outline >= 0; outline -= 2)
        {
            Color color = outline > 0 ? new Color32(79,40, 14,255) : new Color32(255,207,58,255);
            PartySkin.Fill(new Rect(tip.x-46-outline,tip.y-5-outline,32+2*outline,10+2*outline),color,3);
            for (int k = 0; k < 18; k++)
                PartySkin.Fill(new Rect(tip.x-k-outline,tip.y-k-outline,2+2*outline,2*k+1+2*outline),color,0);
        }
    }



    private int Chapter => Step <= Lesson.DeliverSwords ? 1 : Step <= Lesson.DeliverBows ? 2 :
        Step <= Lesson.Counter ? 3 : Step <= Lesson.Hammer ? 4 : Step <= Lesson.Home ? 5 :
        Step <= Lesson.Polish ? 6 : 7;
    private int Building => Step switch
    {
        Lesson.Audience or Lesson.DeliverSwords or Lesson.DeliverBows => 2,
        Lesson.Market => 4, Lesson.Soldiers => 3, _ => RecruitId != null ? 0 : -1
    };
    private WorldLocation Destination => Step switch
    {
        Lesson.Water => lessonSites[0], Lesson.Wind => lessonSites[1], Lesson.Mine => lessonSites[2],
        Lesson.Home or Lesson.Return => AtHome ? null : playerTeams.BaseCity,
        Lesson.March or Lesson.Fight or Lesson.Harvest => lessonDeposit,
        _ => Building >= 0 ? playerTeams.BaseCity : null
    };
    private ContextActionType GuideAction => Building >= 0 ? ContextActionType.EnterCity :
        Step is Lesson.Home or Lesson.Return ? ContextActionType.MoveOnly :
        Step >= Lesson.March ? ContextActionType.Gather : ContextActionType.EnterLocation;
    private int LessonTab => Step switch
    {
        Lesson.Counter or Lesson.Processing => TechnologyTab,
        Lesson.Hammer or Lesson.Team or Lesson.Transfer or Lesson.Equip => 0,
        Lesson.Home or Lesson.Return => AtHome ? 1 : -1,
        Lesson.List or Lesson.Sell or Lesson.Polish => BlacksmithShortcut,
        _ => Assigning || Recipe != null ? BlacksmithShortcut : -1
    };

    // 控件在自身的 GUI 分组中报告位置，保留弹窗、缩放和滚动后的真实坐标。
    private Vector2 guideOrigin;
    private Rect guideRect;
    private string guideHint;
    private int guidePriority;
    private bool guideRightClick;
    private GUIStyle guideStyle;
    private void Guide(Rect rect, string text, int priority = 5)
    {
        if (!Teaching || Event.current.type != EventType.Repaint || priority <= guidePriority || !GUI.enabled) return;
        guidePriority = priority;
        guideHint = text;
        guideRect = new Rect(GUIUtility.GUIToScreenPoint(rect.position) - guideOrigin,
            GUIUtility.GUIToScreenPoint(rect.max) - GUIUtility.GUIToScreenPoint(rect.min));
    }

    private void OnGUI()
    {
        if (!Teaching || gameSettingsOpen || battleViewOpen || decision != null)
        {
            DrawGameUI();
            return;
        }
        var ev = Event.current;
        if (ev.type == EventType.Repaint)
        {
            guideOrigin = GUIUtility.GUIToScreenPoint(Vector2.zero);
            guidePriority = 0;
            guideRightClick = false;
            guideHint = null;
            guideRect = default;
        }
        // 防止误点消耗教学物资。保留设置、滚动和退格键返回。
        if (ev.type == EventType.MouseDown && guideHint != null &&
            !GetSettingsButtonRect(GetMapViewport()).Contains(ev.mousePosition) &&
            (!guideRect.Contains(ev.mousePosition) || ev.button != (guideRightClick ? 1 : 0)))
            ev.Use();
        DrawGameUI();
        if (!Teaching || ev.type != EventType.Repaint || gameSettingsOpen || battleViewOpen) return;
        if (activeBottomTab < 0 && !MapOverlayOpen && visitedSite == null &&
            Destination is WorldLocation dest && guidePriority == 0)
        {
            if (activeTeam.isMoving) Guide(default,"正在前往" + dest.name + "，请等待队伍抵达。");
            else if (activeTeam.encounter != null) Guide(default,"守卫正在抵抗，等待战斗结束。");
            else if (activeTeam.playerGatheringLocation == lessonDeposit && lessonDeposit != null && dest == lessonDeposit)
                Guide(default,"正在采集，请等待第一批资源进入背包。");
            else
            {
                var p = TileToMapPoint(dest.tile,GetMapRect(GetMapViewport()));
                guideRightClick = true;
                string action = GuideAction == ContextActionType.EnterLocation ? "访问" : ContextActionLabel(GuideAction);
                Guide(new Rect(p.x-20,p.y-22,40,40),"右键点击" + dest.name + "，选择「" + action + "」。");
            }
        }
        DrawGuide();
    }

    private void DrawGuide()
    {
        guideStyle ??= new GUIStyle(labelStyle) { fontSize = 15, wordWrap = true, alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color32(255,241,201,255) } };
        string message = $"教学 {Chapter}/7 · {chapterNames[Chapter-1]}　  " + (guideHint ?? "按退格键返回，继续教学。");
        var content = new GUIContent(message);
        float w = Mathf.Min(Screen.width-28,524);
        float h = Mathf.Max(44,guideStyle.CalcHeight(content,w-32)+20);
        float top = guideRect.yMin < h+40 && guideRect.height > 0 ? Screen.height-h-88 : 14;
        if (blacksmithInterfaceOpen && selectedBlacksmithFunction < 0 && shopOverlay == ShopOverlay.None &&
            selectedRequest == null && !tradeHallOpen && top == 14)
            top = 62 * Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
        var panel = new Rect((Screen.width-w)/2,top,w,h);
        var amber = new Color32(255,202,83,255);
        PartySkin.Fill(panel,amber,8);
        PartySkin.Fill(PartySkin.Inset(panel,2),new Color32(52,35,28,247),7);
        GUI.Label(new Rect(panel.x+16,panel.y+8,w-32,h-16),content,guideStyle);
        if (guideRect.width <= 0) return;
        var r = guideRect;
        PartySkin.Fill(new Rect(r.x-2,r.y-2,r.width+4,2),amber,0);
        PartySkin.Fill(new Rect(r.x-2,r.yMax,r.width+4,2),amber,0);
        PartySkin.Fill(new Rect(r.x-2,r.y,2,r.height),amber,0);
        PartySkin.Fill(new Rect(r.xMax,r.y,2,r.height),amber,0);
        if (r.xMin > 60) GuideArrow(new Vector2(r.xMin-4,r.center.y));
        else
        {
            var previous = GUI.matrix;
            var tip = new Vector2(r.xMax+5,r.center.y);
            GUIUtility.RotateAroundPivot(180,tip);
            GuideArrow(tip);
            GUI.matrix = previous;
        }
    }

    private void GuideNavigation(Rect button,int tab,string label)
    {
        if (!Teaching || cityInterfaceOpen || visitedSite != null) return;
        int next = LessonTab;
        if (tab == next && tab != activeBottomTab) Guide(button,"打开「" + label + "」。",1);
        if (next == -1 && tab == activeBottomTab)
            Guide(button,Step == Lesson.Graduate ? "物资已入库，返回地图完成教学。" : "再次点击「" + label + "」，返回地图。",1);
    }

    private void GuideInventory(Rect r, string control, InventoryItem item)
    {
        if (control == "关闭" && Step == Lesson.Sell && !NeedsListing) Guide(r,"返回柜台，等顾客挑好商品。",10);
        if (control == "待售" && NeedsListing) Guide(r,"把选中的铁剑设为待售。",12);
        if (control == "物品" && NeedsListing && item?.equipment?.definitionId == Sword && !inventory.Counter.IsListed(item))
            Guide(r,$"选择铁剑，准备上架（{Listed + (Step == Lesson.Sell ? LessonState.count : 0)}/3）。",10);
    }

    private Lesson inspectedRecipe;
    private string RecipeHint(string name) => Step switch
    {
        Lesson.Bows => "领主追加了一把猎弓的订单。点击猎弓图纸。",
        Lesson.Stock => "为柜台备货，点击铁剑图纸，再锻造三把。",
        Lesson.Practice => "点击铁剑图纸，再锻造一把，让初始工匠升到 2 级。",
        _ => $"先核对材料和工时，再点击{name}图纸。"
    };

    private void GuideCraft(Rect rect, EquipmentDefinition def)
    {
        if (def.id != Recipe || inspectedRecipe != Step || Assigning || selectedBlacksmithFunction != (int)LessonStation) return;
        int done = LessonState.count, queued = Queued;
        if (done + queued < Goal) Guide(rect,$"选择{def.displayName}加入队列，已完成 {done}/{Goal}，队列中 {queued}。");
        else Guide(default,$"{def.displayName}已排产，请等待工匠完成（{done}/{Goal}）。");
    }
}

