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
        if(Event.current!=null) GUI.FocusControl(null);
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
                DrawGlobalTechnology(view);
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

    private static Rect ShopBagBounds(float height) => new(TownRailWidth+12,height-85,70,70);

    private void TownBagShortcut(Rect rect)
    {
        if(Event.current.type==EventType.Repaint) craftBagTarget=CraftRootRect(rect).center;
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

    private Material artisanMedallion;

    private static Rect ArtisanSkillSlot(Rect portrait,int slot)
    {
        float angle=(slot-1)*32f*Mathf.Deg2Rad;
        var center=portrait.center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*111;
        return AtCenter(center,56,56);
    }

    private void DrawArtisanMedallion(Rect portrait,GameCharacter artisan,bool hover)
    {
        if(Event.current.type!=EventType.Repaint) return;
        if(!forgeGuild) forgeGuild=Resources.Load<Texture2D>("UI/ForgeGuild");
        if(!artisanMedallion) artisanMedallion=new Material(Resources.Load<Shader>("UI/ArtisanMedallion"));
        Rect cell=GuildSpriteCell(ArtisanPortraitIndex(artisan));
        artisanMedallion.SetVector("_Region",new Vector4(cell.x/forgeGuild.width,1f-cell.yMax/forgeGuild.height,
            cell.width/forgeGuild.width,cell.height/forgeGuild.height));
        if(hover) partySkin.Glow(portrait.center,portrait.width*1.32f,PartySkin.Gold);
        artisanMedallion.SetFloat("_Style",hover?1:0);
        Graphics.DrawTexture(portrait,forgeGuild,artisanMedallion);

        // 前两格由工匠技能占用，第三格预留。
        artisanMedallion.SetFloat("_Style",2);
        for(int i=0;i<3;i++)
            Graphics.DrawTexture(ArtisanSkillSlot(portrait,i),Texture2D.whiteTexture,artisanMedallion);
    }

    private void DrawShopShortcuts(Rect view)
    {
        var bag=ShopBagBounds(view.yMax);
        TownBagShortcut(bag);
        ShopBudgetShortcut(new Rect(bag.xMax+8,bag.y,bag.width,bag.height));
        void Shortcut(int index,AtelierIcon icon,string help,ShopOverlay overlay,CityTool tool=CityTool.None)
        {
            // 头像沿用工匠入口，技能点提示避开右侧技能槽。
            const float side=60, step=66;
            var cell=icon==AtelierIcon.Artisan
                ? new Rect(view.x+TownRailWidth+14,view.y+11,168,168)
                : new Rect(view.xMax-14-side-(5-index)*step,view.y+12,side,side);
            if(icon==AtelierIcon.Artisan && ShopChapter==11) Mark(Hint.Artisan,cell);
            if(icon==AtelierIcon.Plans && ShopChapter>=9) Mark(Hint.Plans,cell);
            if(Learning && icon!=AtelierIcon.Artisan && !(icon==AtelierIcon.Orders && ShopChapter>=4)
                && !(icon==AtelierIcon.Plans && ShopChapter>=9))
            {
                var tint=GUI.color;
                GUI.color*=new Color(.65f,.65f,.65f,.6f);
                AtelierGlyph(PartySkin.Inset(cell,2),icon);
                GUI.color=tint;
                LessonLock(cell);
                if(GUI.enabled && cell.Contains(Event.current.mousePosition)) craftTip=help+"  ·  尚未开放";
                return;
            }
            bool hover=GUI.enabled && (icon==AtelierIcon.Artisan
                ? (Event.current.mousePosition-cell.center).sqrMagnitude<cell.width*cell.width*.226f
                : cell.Contains(Event.current.mousePosition));
            var art=PartySkin.Inset(cell,hover?0:2);
            bool lit=icon==AtelierIcon.Divine && craftBlessing.AnyReady;
            if(lit)
            {
                BlessingHalo(cell);
                help="神灵技能  ·  可开启";
                foreach(var kind in BlessingKinds)
                    if(craftBlessing.Ready(kind)) help+="\n"+BlessingName(kind)+"之神";
            }
            if(icon==AtelierIcon.Artisan && selectedCraftsman!=null)
            {
                DrawArtisanMedallion(cell,selectedCraftsman,hover);
                DrawArtisanActions(cell);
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
            if(lit)
            {
                int count=0;
                foreach(var kind in BlessingKinds) if(craftBlessing.Ready(kind)) count++;
                partySkin.OutlinedValue(new Vector2(cell.xMax-6,cell.yMax-9),28,count.ToString(),new Color32(255,232,104,255));
            }
            if(hover) craftTip=help;
            if(icon==AtelierIcon.Artisan)
            {
                SkillMark(new Rect(cell.x+6,cell.y+1,33,55),selectedCraftsman);
            }
            if(icon==AtelierIcon.Research && Step is Lesson.Counter or Lesson.Processing)
                Guide(cell,"打开科技，选择工坊科技。",9);
            if(Learning && icon==AtelierIcon.Artisan && ShopChapter<11) return;
            if(!ClickPart(cell,hover)) return;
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
            if(forgeToolsOpen) forgeToolsOpen=false;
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
