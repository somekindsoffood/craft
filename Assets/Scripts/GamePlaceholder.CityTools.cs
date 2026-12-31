using UnityEngine;

public sealed partial class GamePlaceholder
{
    // 城内打开的工具独立于地图底栏。返回时保留当前建筑和它的选中项。
    private enum CityTool { None, Technology, Blueprints, Artisan, Skills, Encyclopedia, Bag, Budget }
    private CityTool cityTool;

    private void OpenCityTool(CityTool tool)
    {
        if((tool==CityTool.Artisan || tool==CityTool.Skills) && selectedCraftsman==null) return;
        if(cityTool!=CityTool.None) CloseCityTool();
        cityTool=tool;
        GUI.FocusControl(null);
        switch(tool)
        {
            case CityTool.Bag:
                viewingBase=true;
                storageTeam=activeTeam;
                inventory.OpenAtFirstPage();
                break;
            case CityTool.Artisan:
                artisanProfileScroll=Vector2.zero;
                break;
            case CityTool.Technology:
                researchTeam=activeTeam;
                technologyScroll=Vector2.zero;
                break;
            case CityTool.Blueprints:
                CloseBottomTab(2);
                workshopUpgrade=null;
                break;
            case CityTool.Skills:
                BeginSkillSession();
                SelectArtisanPage(Step==Lesson.Hammer ? ProductionSkillTreeType.Forging : selectedProductionSkillTree,
                    Step!=Lesson.Hammer && showSpecializations);
                break;
            case CityTool.Encyclopedia:
                ResetEncyclopedia();
                break;
        }
    }

    private void ResetEncyclopedia()
    {
        catalogQuery="";
        ResetCatalogEquipment();
        encyclopediaConcept=0;
        catalogDetailScroll=Vector2.zero;
    }

    private void CloseCityTool()
    {
        if(cityTool==CityTool.Blueprints) CloseBottomTab(2);
        if(cityTool==CityTool.Bag) CloseBottomTab(1);
        cityTool=CityTool.None;
    }

    private void DrawCityTool(Rect view)
    {
        switch(cityTool)
        {
            case CityTool.Budget:
                if(Event.current.type==EventType.Repaint)
                {
                    bool enabled=GUI.enabled;
                    GUI.enabled=false;
                    if(blacksmithInterfaceOpen) DrawBlacksmithInterface();
                    else DrawCityInterface();
                    GUI.enabled=enabled;
                }
                DrawBudget(view);
                break;
            case CityTool.Bag:
                if (DrawStorage(DrawPartyPage(view,"物品"))) CloseCityTool();
                else DisplayedBag.DrawTooltipOverlay();
                break;
            case CityTool.Technology:
                DrawGlobalTechnology(InfoPage(view,PartySkin.Scene.Technology,"全局科技",$"可用金币   {gold:N0}"));
                break;
            case CityTool.Blueprints: DrawEquipmentRecipePanel(view); break;
            case CityTool.Artisan:
                if(selectedCraftsman==null) CloseCityTool();
                else DrawArtisanProfile(view,selectedCraftsman);
                break;
            case CityTool.Skills:
                if(selectedCraftsman==null) CloseCityTool();
                else DrawArtisanTree(view);
                break;
            case CityTool.Encyclopedia: DrawEncyclopediaPanel(view); break;
        }
    }

    private void TownBagShortcut(Rect rect)
    {
        bool hover=GUI.enabled && rect.Contains(Event.current.mousePosition);
        if(hover)
        {
            craftTip="背包 · 查看基地仓库和队伍物品";
            partySkin.Glow(rect.center,rect.width*1.6f,PartySkin.Gold);
        }
        BagGlyph(rect);
        if(GUI.Button(rect,GUIContent.none,GUIStyle.none)) OpenCityTool(CityTool.Bag);
    }

    private void BagGlyph(Rect rect)
    {
        if(bottomNavigationIcons?[1]!=null)
            GUI.DrawTextureWithTexCoords(rect,bottomNavigationIcons[1],new Rect(.04f,.04f,.92f,.92f));
        else HallGlyph(rect,Seal.Chest);
    }

    private void GoldBalance(Rect rect) => CityStat(rect,Seal.Gold,gold.ToString("N0"),"持有金币");

    private void DrawShopShortcuts(Rect view)
    {
        TownBagShortcut(new Rect(TownRailWidth+12,view.yMax-85,70,70));
        bool hasActions=blacksmithWorkshop.Artisan is { master: not ArtisanMaster.None };
        BudgetShortcut(new Rect(TownRailWidth+90,view.yMax-79,hasActions ? 141 : 215,58));
        if (hasActions) DrawArtisanActions(new Rect(TownRailWidth+235,view.yMax-69,47,47));
        void Shortcut(int index,AtelierIcon icon,string help,ShopOverlay overlay,CityTool tool=CityTool.None)
        {
            // 左侧保留城内导航。工匠按钮与柜台访客使用相同的肖像尺寸。
            const float side=60, step=66;
            var cell=icon==AtelierIcon.Artisan
                ? new Rect(view.x+TownRailWidth+12,view.y+10,142,142)
                : new Rect(view.xMax-14-side-(5-index)*step,view.y+12,side,side);
            bool hover=GUI.enabled && cell.Contains(Event.current.mousePosition);
            var art=PartySkin.Inset(cell,hover?0:2);
            if(icon==AtelierIcon.Artisan && selectedCraftsman!=null)
            {
                if(hover) partySkin.Glow(cell.center,198,PartySkin.Gold);
                DrawGuildSprite(art,ArtisanPortraitIndex(selectedCraftsman));
                if(hover)
                {
                    var person=selectedCraftsman;
                    help=person.displayName+"   ·   工匠 Lv."+person.level;
                    if(person.master!=ArtisanMaster.None)
                    {
                        var spec=MasterRoster.Get(person.master);
                        help+="\n"+spec.talent+"   "+spec.effect;
                        help+=$"\n初始 · {ArtisanActions.For(person.master,false)}    10 级 · {ArtisanActions.For(person.master,true)}";
                    }
                    if(person.trait.id!=TraitId.None) help+="\n"+person.trait.Label+"   "+person.trait.Effect;
                }
            }
            else AtelierGlyph(art,icon);
            if(hover) craftTip=help;
            if(icon==AtelierIcon.Artisan)
            {
                SkillMark(new Rect(cell.xMax-28,cell.y+5,24,24),selectedCraftsman);
            }
            if(icon==AtelierIcon.Research && Step is Lesson.Counter or Lesson.Processing)
                Guide(cell,"打开科技，选择工坊科技。",9);
            if(!GUI.Button(cell,GUIContent.none,GUIStyle.none)) return;
            if(tool!=CityTool.None) OpenCityTool(tool);
            else shopOverlay=overlay;
        }
        Shortcut(0,AtelierIcon.Orders,"委托簿 · 已接 "+visitors.accepted.Count,ShopOverlay.Orders);
        Shortcut(1,AtelierIcon.Progress,"工艺进度",ShopOverlay.Progress);
        Shortcut(2,AtelierIcon.Collection,"收藏室",ShopOverlay.Collection);
        Shortcut(3,AtelierIcon.Research,"科技",ShopOverlay.None,CityTool.Technology);
        Shortcut(4,AtelierIcon.Plans,"图纸",ShopOverlay.None,CityTool.Blueprints);
        Shortcut(5,AtelierIcon.Divine,"神灵技能",ShopOverlay.Blessings);
        Shortcut(0,AtelierIcon.Artisan,"工匠",ShopOverlay.None,CityTool.Artisan);
    }

    private bool BackFromBlueprint()
    {
        if(blueprintUpgradeOpen) blueprintUpgradeOpen=false;
        else if(gemDetailsOpen) gemDetailsOpen=false;
        else if(blueprintCollectionOpen) blueprintCollectionOpen=false;
        else if(blueprintCraftOpen) ToggleBlueprintCraft();
        else return false;
        return true;
    }

    private void HandleEscape()
    {
        if(slots!=null)
        {
            if(slots.Back()) slots=null;
            return;
        }
        if(gameSettingsOpen) {ToggleGameSettings();return;}
        if(cityInterfaceOpen)
        {
            if(BackFromCityInteraction()) return;
            if(blacksmithInterfaceOpen && !tradeHallOpen) ToggleGameSettings();
            else if(cityInterfaceLocation==playerTeams.BaseCity) VisitTownBuilding(1);
            else {tradeHallOpen=false;OpenBaseBlacksmith();}
            return;
        }
        if(activeBottomTab>=0 || HasMapSelection) BackOneLayer();
        else if(!CloseFrontDialog()) OpenBaseBlacksmith();
    }

    // Esc 只收起最上层交互。退格键还可从建筑回到城镇、从城镇返回地图。
    private void BackFromCityTool()
    {
        if(cityTool==CityTool.Bag && DisplayedBag.Back()) return;
        if(cityTool==CityTool.Blueprints && BackFromBlueprint()) return;
        if(cityTool==CityTool.Skills)
        {
            cityTool=CityTool.Artisan;
            return;
        }
        CloseCityTool();
    }

    private bool BackFromCityInteraction()
    {
        if(CloseFrontDialog()) return true;
        if(cityTool!=CityTool.None)
        {
            BackFromCityTool();
            return true;
        }
        if(tradeHallOpen)
        {
            if(!guildHall) return false;
            if(guildConfirm!=null) guildConfirm=null;
            else if(showGuildPrivileges) showGuildPrivileges=false;
            else return false;
            return true;
        }
        if(blacksmithInterfaceOpen)
        {
            if(gemPicker!=null) gemPicker=null;
            else if(forgeToolsOpen) forgeToolsOpen=false;
            else if(BackFromSalvage()) return true;
            else if(blueprintUpgradeOpen) blueprintUpgradeOpen=false;
            else if(selectedRequest!=null) BackFromVisit();
            else if(shopOverlay==ShopOverlay.Board && boardPicker!=BoardPicker.None) CloseBoardPicker();
            else if(shopOverlay!=ShopOverlay.None) shopOverlay=ShopOverlay.None;
            else if(selectedBlacksmithFunction>=0) selectedBlacksmithFunction=-1;
            else return false;
            return true;
        }
        if(visitingBuilding!=null)
        {
            if(confirmRetire) confirmRetire=false;
            else if(DistrictMode) visitingBuilding=null;
            else CloseCityInterface();
            return true;
        }
        if(activeBuildingIndex==AdventurePage) return BackFromIncident();
        if(activeBuildingIndex==EstatePage)
        {
            if(estateConstruction && constructionTab!=0) {constructionTab=0;return true;}
            if(holdingSummary && buyingLand) {buyingLand=false;return true;}
            return BackFromHoldings();
        }
        switch(activeBuildingIndex)
        {
            case TeamInfoSlot: return BackFromRoster();
            case 2:
                if(BackFromLordChoice()) return true;
                else if(confirmOath) confirmOath=false;
                else if(viewingBenefits) viewingBenefits=false;
                else return false; // 顶栏页签与栏内选择保留，只有弹窗由 Esc 收起。
                break;
            case 3:
                return false;
            case 4:
                if(openTradeFilter!=null) openTradeFilter=null;
                else if(tradeMenuSide!=0) tradeMenuSide=0;
                else return false;
                break;
            case 5:
                if(constructionTab==0) return false;
                constructionTab=0;
                break;
            default: return false;
        }
        return true;
    }
}
