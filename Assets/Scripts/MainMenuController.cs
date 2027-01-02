using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed partial class MainMenuController : MonoBehaviour
{
    private Texture2D backgroundTexture;
    private Texture2D titleTexture;
    private PartySkin skin;
    private GUIStyle primary, secondary, header, message, input, sliderThumb;
    private enum Page { Home, Scenario, Master, World, Settings, Load }
    private SaveSlotPanel slots;
    private Page page;
    private string statusMessage = "";
    private WorldGenerationSettings worldSettings;
    private string seedText;
    private string companyNameText;
    private float volume = 0.8f;
    private bool fastMode;
    private bool fullscreen = true;
    private bool map3D;
    private const string WidthKey = "Craft.ResolutionWidth", HeightKey = "Craft.ResolutionHeight";
    private List<Vector2Int> resolutions;
    private int resolutionIndex;

    private void Awake()
    {
        Application.targetFrameRate = 60;
        volume = PlayerPrefs.GetFloat("Craft.Volume", AudioListener.volume);
        AudioListener.volume = volume;
        CraftAudio.Start();
        fastMode = false;
        fullscreen = PlayerPrefs.GetInt("Craft.Fullscreen", 1) == 1;
        ApplyFullscreen(fullscreen);
        worldSettings = WorldGenerationSettings.Load();
        SaveSlots.RememberLegacy(fastMode);
        seedText = worldSettings.seed.ToString();
        companyNameText = PlayerPrefs.GetString("Craft.PlayerName", "THE WAYFARERS");
        backgroundTexture = Resources.Load<Texture2D>("UI/Begin/背景_精修");
        titleTexture = Resources.Load<Texture2D>("UI/Begin/标题_精修");
    }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    private System.Collections.IEnumerator Start()
    {
        yield return null;
        Debug.Log($"Display {Screen.fullScreenMode}, rendering {Screen.width}x{Screen.height}, desktop {Screen.currentResolution}");
    }
#endif

    private void OnDestroy() => skin?.Dispose();

    private void GoBack()
    {
        if (page == Page.Settings)
        {
            fullscreen = PlayerPrefs.GetInt("Craft.Fullscreen", 1) == 1;
            PlayerPrefs.Save();
        }
        slots = null;
        GUIUtility.keyboardControl = 0;
        page = page switch { Page.World=>Page.Master, Page.Master=>Page.Scenario, _=>Page.Home };
    }

    private void EnsureStyles()
    {
        if (skin != null && !skin.RefreshTheme()) return;
        skin ??= new PartySkin { MenuFeedback = true };
        primary = new GUIStyle(skin.action) { fontSize = 19 };
        secondary = new GUIStyle(skin.control) { fontSize = 17 };
        header = PartySkin.Label(23, PartySkin.Teal, true);
        message = PartySkin.Label(15, PartySkin.Cream, false, true);
        sliderThumb = new GUIStyle { fixedWidth = 16, fixedHeight = 18 };
        input = new GUIStyle(skin.search) { fontSize = 16, padding = new RectOffset(12, 12, 0, 0) };
    }

    private void OnGUI()
    {
        int control = CraftAudio.BeginClick();
        try { DrawScreen(Screen.width, Screen.height); }
        finally { CraftAudio.EndClick(control); }
    }

    private void DrawScreen(float width, float height)
    {
        if (width <= 0 || height <= 0) return;
        var pointer = Event.current.mousePosition;
        if (page != Page.Home && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
        {
            GoBack();
            Event.current.Use();
        }
        EnsureStyles();
        var screen = new Rect(0, 0, width, height);
        if (backgroundTexture != null)
        {
            // 窄屏优先保留画面左侧的菜单留白。
            float aspect = (float)backgroundTexture.width / backgroundTexture.height;
            float u = Mathf.Min(1f, width / (height * aspect));
            float v = Mathf.Min(1f, height * aspect / width);
            GUI.DrawTextureWithTexCoords(screen, backgroundTexture,
                new Rect((1f - u) * 0.25f, (1f - v) * 0.5f, u, v));
        }
        else PartySkin.Fill(screen, PartySkin.Teal);

        if (page != Page.Home) PartySkin.Fill(screen, new Color32(8, 37, 42, 140));
        float scale = GameUi.ScaleFor(width, height);
        Matrix4x4 previous = GUI.matrix;
        GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), Vector2.zero);
        try
        {
            // 切换 GUI 矩阵会重新取鼠标坐标。绘制和点击都沿用本次事件在菜单内的位置。
            Event.current.mousePosition = pointer / scale;
            float w = width / scale, h = height / scale;
            switch (page)
            {
                case Page.Load:
                    if (slots.Draw(skin, w, h)) GoBack();
                    break;
                case Page.Scenario: DrawScenarios(w, h); break;
                case Page.Master: DrawMasterChoice(w,h); break;
                case Page.World: DrawWorldSetup(w, h); break;
                case Page.Settings: DrawSettings(w, h); break;
                default: DrawMenu(w, h); break;
            }
        }
        finally
        {
            GUI.matrix = previous;
            Event.current.mousePosition = pointer;
        }
    }

    private void DrawMenu(float width, float height)
    {
        float center = Mathf.Round(width * 0.157f);
        float y = Mathf.Round(height * 0.5f - 67f);
        var brand = new Rect(center - 141f, y - 122f, 282f, 100f);
        if (titleTexture != null)
            GUI.DrawTexture(brand, titleTexture, ScaleMode.ScaleToFit);
        else GUI.Label(brand, "传奇工匠", skin.title);

        float left = center - 112f;
        if (skin.MenuButton(new Rect(left, y, 224, 50), "新游戏", primary))
        {
            fastMode = false;
            page = Page.Scenario;
        }
        if (skin.MenuButton(new Rect(left, y + 62, 224, 46), "读取存档", secondary))
        {
            slots = new SaveSlotPanel(null, false);
            page = Page.Load;
        }
        if (skin.MenuButton(new Rect(left, y + 120, 224, 46), "游戏设置", secondary))
        {
            resolutions = DisplaySizes();
            resolutionIndex = Mathf.Max(0, resolutions.IndexOf(SavedSize));
            map3D = MapScene3D.Enabled;
            page = Page.Settings;
        }
        if (skin.MenuButton(new Rect(left, y + 178, 224, 46), "退出", secondary))
            QuitGame();

        if (page != Page.Home) statusMessage = "";
        if (statusMessage.Length > 0)
            GUI.Label(new Rect(left, y + 282, 224, 30), statusMessage, message);
    }

    private void StartNewGame()
    {
        worldSettings.terrainVersion = WorldGenerationSettings.CurrentTerrainVersion;
        PlayerPrefs.DeleteKey("Craft.TestScenario");
        if (!int.TryParse(seedText, out worldSettings.seed))
        {
            worldSettings.seed = CreateStableSeed(seedText);
        }

        worldSettings.Save();
        companyNameText = string.IsNullOrWhiteSpace(companyNameText) ? "THE WAYFARERS" : companyNameText.Trim();
        PlayerPrefs.SetString("Craft.PlayerName", companyNameText.ToUpperInvariant());
        PlayerPrefs.SetInt("Craft.Progress", 0);
        BlueprintProficiencyTracker.ClearSavedProgress();
        PlayerPrefs.SetInt("Craft.FastMode", fastMode ? 1 : 0);
        PlayerPrefs.Save();
        ApplyDayDuration();
        GamePlaceholder.openingMaster=chosenMaster;
        GamePlaceholder.StartWithLesson = worldSettings.tutorial;
        statusMessage = "正在创建世界…";
        SceneManager.LoadScene("Game");
    }

    private Rect Dialog(float width, float height, float w, float h, string title)
    {
        var panel = new Rect(Mathf.Round((width - w) / 2), Mathf.Round((height - h) / 2), w, h);
        skin.Panel(panel);
        skin.Panorama(new Rect(panel.x+12,panel.y+7,panel.width-24,65),.68f);
        var area = PartySkin.Inset(panel, 26);
        GUI.Label(new Rect(area.x, area.y, area.width - 100, 36), title, header);
        if (skin.Button(new Rect(area.xMax - 86, area.y, 86, 36), "返回")) GoBack();
        PartySkin.Fill(new Rect(area.x, area.y + 51, area.width, 1), PartySkin.Rule);
        return area;
    }

    private void ApplyDayDuration()
    {
        CityEconomy.GameDayDurationSeconds = fastMode
            ? CityEconomy.FastModeDayDurationSeconds
            : CityEconomy.NormalModeDayDurationSeconds;
    }

    private static int CreateStableSeed(string text)
    {
        unchecked
        {
            uint hash = 2166136261;
            foreach (char character in text)
            {
                hash ^= character;
                hash *= 16777619;
            }

            return (int)(hash & 0x7fffffff);
        }
    }

    private string Field(Rect rect, string value)
    {
        skin.Panel(rect, true);
        return GUI.TextField(rect, value, 24, input);
    }

    private bool Switch(Rect rect, bool value, string on, string off)
    {
        if (skin.Button(rect, value ? on : off, value)) return !value;
        return value;
    }

    private float Slider(Rect row, string label, float value, float min, float max, bool percent = false)
    {
        GUI.Label(new Rect(row.x, row.y, 96, row.height), label, skin.section);
        var track = new Rect(row.x + 112, row.center.y - 9, row.width - 174, 18);
        float result = GUI.HorizontalSlider(track, value, min, max, GUIStyle.none, sliderThumb);
        float fill = (track.width - sliderThumb.fixedWidth) * Mathf.InverseLerp(min, max, result);
        var rail = new Rect(track.x + 8, track.center.y - 2, track.width - 16, 4);
        PartySkin.Fill(rail, PartySkin.Rule, 2);
        PartySkin.Fill(new Rect(rail.x, rail.y, fill, 4), PartySkin.Teal, 2);
        var knob = new Rect(rail.x + fill - 8, track.center.y - 8, 16, 16);
        PartySkin.Fill(knob, PartySkin.Teal, 8);
        PartySkin.Fill(PartySkin.Inset(knob, 2), track.Contains(Event.current.mousePosition)
            ? PartySkin.Cream : PartySkin.Gold, 6);
        string text = percent ? $"{Mathf.RoundToInt(result * 100)}%" : Mathf.RoundToInt(result).ToString();
        GUI.Label(new Rect(row.xMax - 50, row.y, 50, row.height), text, skin.strong);
        return result;
    }

    private static readonly string[] MapSizes = { "小型", "中型", "大型" };

    private void DrawScenarios(float width, float height)
    {
        var area = Dialog(width, height, 660, 776, "选择剧本");
        bool Choice(int index,string title,string description)
        {
            float rowHeight=(area.height-58)/14;
            float top=area.y+58+index*rowHeight;
            bool clicked=skin.Button(new Rect(area.x,top,area.width,rowHeight-25),title,index==0);
            GUI.Label(new Rect(area.x+5,top+rowHeight-25,area.width-10,25),description,skin.body);
            return clicked;
        }
        if (Choice(0,"自由世界","一名工匠、5,000 金币，从基地城市开启你的工坊。"))
        {
            worldSettings.tutorial=false;
            if(worldSettings.settlementCount<6) worldSettings.settlementCount=12;
            worldSettings.fogOfWar=true;
            page=Page.Master;
        }
        if (Choice(1,"新手教程","三城小地图 · 从一间铁匠铺起步，跟随八步引导招募英雄。"))
        {
            worldSettings.tutorial=true;
            worldSettings.fogOfWar=true;
            worldSettings.mapSize=0;
            worldSettings.settlementCount=3;
            page=Page.Master;
        }
        if (Choice(2,"地形1  ·  测试","查看地形、资源、建筑与地点。可缩放和点选，不写入存档。"))
            GamePlaceholder.OpenTerrainGallery();
        if (Choice(3,"领地事件1  ·  测试","查看全部事件、临时商人与守军。不会覆盖自动存档。"))
            GamePlaceholder.OpenDistrictShowcase();
        if (Choice(4,"队伍1  ·  测试","测试换装、拆分合并、训练场招募和贡献点征用。不会覆盖自动存档。"))
            GamePlaceholder.OpenTeamShowcase();
        if (Choice(5,"访客UI1  ·  测试","六位访客，含五项需求、十项附加的满单。不会覆盖自动存档。"))
            GamePlaceholder.OpenVisitorShowcase();
        if (Choice(6,"领地事件交易类1  ·  测试","七种交易事件各一处，备有金币和交易物资。"))
            GamePlaceholder.OpenDistrictShowcase(GamePlaceholder.DistrictSample.Trade);
        if (Choice(7,"领主委托  ·  测试","七类自选委托和一份强制战役支援，备有兵力和交付物资。"))
            GamePlaceholder.OpenDistrictShowcase(GamePlaceholder.DistrictSample.Lords);
        if (Choice(8,"工艺1  ·  测试","加工、附魔、装饰与回收，含 0～5 点原石、复合宝石和多符文装备。不会覆盖自动存档。"))
            GamePlaceholder.OpenWorkshopShowcase();
        if (Choice(9,"背包1  ·  测试","直接查看全类物品及装备品质、符文、宝石、装饰效果。不会覆盖自动存档。"))
            GamePlaceholder.OpenBagShowcase();
        if (Choice(10,"工具1  ·  测试","三组工艺的全套工具和模块，可测试换装与生产。不会覆盖自动存档。"))
            GamePlaceholder.OpenToolShowcase();
        if (Choice(11,"技能1  ·  测试","满级人类工匠大师，已解锁人物技能，技能点足够学满全树。不覆盖自动存档。"))
            GamePlaceholder.OpenSkillShowcase();
        if (Choice(12,"制造效果1  ·  测试","装备从破损到圣灵依次循环，备齐四类工艺材料与产能。不覆盖自动存档。"))
            GamePlaceholder.OpenEffectsShowcase();
        if (Choice(13,"宝箱1  ·  测试","基地仓库备齐 1–7 阶、全部主题和尺寸的宝箱。双击预览，逐件开箱。"))
            GamePlaceholder.OpenChestShowcase();
    }

    private void DrawWorldSetup(float width, float height)
    {
        var area = Dialog(width, height, 600, 628, worldSettings.tutorial ? "新手教程 · 世界选项" : "自由世界 · 世界选项");
        float x = area.x, y = area.y + 66;
        GUI.Label(new Rect(x, y, 102, 40), "世界种子", skin.section);
        seedText = Field(new Rect(x + 112, y, 338, 40), seedText);
        if (skin.Button(new Rect(x + 462, y, 86, 40), "随机"))
        {
            worldSettings.seed = Random.Range(100000, 999999999);
            seedText = worldSettings.seed.ToString();
            GUI.FocusControl(null);
        }

        GUI.Label(new Rect(x, y + 52, 102, 40), "商队名称", skin.section);
        companyNameText = Field(new Rect(x + 112, y + 52, 436, 40), companyNameText);
        GUI.Label(new Rect(x, y + 104, 102, 40), "地图大小", skin.section);
        if(worldSettings.tutorial) GUI.Label(new Rect(x+112,y+104,434,40),"小型   ·   人类主城、人类邻城与矮人城",skin.body);
        else for (int i = 0; i < MapSizes.Length; i++)
            if (skin.Button(new Rect(x + 112 + i * 148, y + 104, 140, 40), MapSizes[i], worldSettings.mapSize == i))
            {
                worldSettings.mapSize = i;
                worldSettings.settlementCount = i == 0 ? 12 : i == 1 ? 24 : 40;
            }

        GUI.Label(new Rect(x, y + 156, 102, 40), "游戏节奏", skin.section);
        GUI.Label(new Rect(x + 112, y + 156, 420, 40), "回合制   ·   点击「下一回合」推进一天", skin.body);

        GUI.Label(new Rect(x, y + 208, 102, 40), "战争迷雾", skin.section);
        worldSettings.fogOfWar = Switch(new Rect(x + 112, y + 208, 140, 40), worldSettings.fogOfWar, "开启", "关闭");
        GUI.Label(new Rect(x + 270, y + 208, 265, 40),
            worldSettings.fogOfWar ? "探索后揭示地图" : "全图可见", skin.body);

        PartySkin.Fill(new Rect(x, y + 266, area.width, 1), PartySkin.Rule);
        worldSettings.waterLevel = Slider(new Rect(x, y + 276, area.width, 41),
            "水域", worldSettings.waterLevel, 0.28f, 0.50f, true);
        worldSettings.mountainLevel = 1f - Slider(new Rect(x, y + 317, area.width, 41),
            "山地", 1f - worldSettings.mountainLevel, 0.18f, 0.38f, true);
        if(worldSettings.tutorial)
            GUI.Label(new Rect(x,y+358,area.width,41),"3 座城镇   ·   各辖 15 / 12 / 15 格   ·   初始无个人领地",skin.section);
        else
        {
        worldSettings.settlementCount = Mathf.RoundToInt(Slider(new Rect(x, y + 358, area.width, 41),
            "城镇数量", worldSettings.settlementCount, 6, 64));
        GUI.Label(new Rect(x, y + 399, area.width, 41), "每城一片领地  ·  5–20 格  ·  城内「领地事件」每回合更新", skin.body);
        }
        if (skin.MenuButton(new Rect(x + 162, area.yMax - 48, 224, 48), "创建世界", primary)) StartNewGame();
    }

    private void DrawSettings(float width, float height)
    {
        var area = Dialog(width, height, 608, 754, "游戏设置");
        float nextVolume = Slider(new Rect(area.x, area.y + 66, area.width, 44), "主音量", volume, 0, 1, true);
        if (volume != nextVolume)
        {
            volume = nextVolume;
            AudioListener.volume = volume;
            PlayerPrefs.SetFloat("Craft.Volume", volume);
        }

        GUI.Label(new Rect(area.x, area.y + 124, 102, 40), "显示模式", skin.section);
        bool nextFullscreen = Switch(new Rect(area.x + 112, area.y + 124, 140, 40), fullscreen, "全屏", "窗口");
        float y = area.y + 180;
        GUI.Label(new Rect(area.x, y, 102, 40), "分辨率", skin.section);
        if (skin.Button(new Rect(area.x + 112, y, 48, 40), "‹"))
            resolutionIndex = (resolutionIndex + resolutions.Count - 1) % resolutions.Count;
        if (skin.Button(new Rect(area.xMax - 48, y, 48, 40), "›"))
            resolutionIndex = (resolutionIndex + 1) % resolutions.Count;
        var size = resolutions[resolutionIndex];
        GUI.Label(new Rect(area.x + 168, y, area.width - 224, 40),
            size == Vector2Int.zero ? "自动适配" : $"{size.x} × {size.y}", skin.strong);
        GUI.Label(new Rect(area.x, y + 48, area.width, 30),
            $"当前画面 {Screen.width} × {Screen.height}　选择后点击应用", skin.body);
        fullscreen = nextFullscreen;
        y += 92;
        GUI.Label(new Rect(area.x, y, 102, 40), "地图模式", skin.section);
        float optionWidth = (area.width - 124) / 2;
        if (skin.Button(new Rect(area.x + 112, y, optionWidth, 40), "2D 地图", !map3D)) map3D = false;
        if (skin.Button(new Rect(area.xMax - optionWidth, y, optionWidth, 40), "3D 地图", map3D)) map3D = true;
        skin.ThemeChooser(new Rect(area.x,y+54,area.width,98));
        WorkshopCards.Chooser(new Rect(area.x,y+159,area.width,205),skin);
        if (skin.MenuButton(new Rect(area.center.x - 100, area.yMax - 44, 200, 44), "应用并返回", primary))
        {
            MapScene3D.Enabled = map3D;
            PlayerPrefs.SetInt(WidthKey, size.x);
            PlayerPrefs.SetInt(HeightKey, size.y);
            PlayerPrefs.SetInt("Craft.Fullscreen", fullscreen ? 1 : 0);
            ApplyFullscreen(fullscreen);
            GoBack();
        }
    }

    private void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private static Vector2Int SavedSize => new(PlayerPrefs.GetInt(WidthKey), PlayerPrefs.GetInt(HeightKey));

    private static Vector2Int DesktopSize()
    {
        var desktop = Screen.currentResolution;
#if !UNITY_EDITOR && UNITY_STANDALONE
        var display = Screen.mainWindowDisplayInfo;
        if (display.width > 0 && display.height > 0) return new Vector2Int(display.width, display.height);
#endif
        return new Vector2Int(desktop.width > 0 ? desktop.width : Screen.width,
            desktop.height > 0 ? desktop.height : Screen.height);
    }

    internal static List<Vector2Int> AvailableSizes(Vector2Int desktop, Resolution[] supported)
    {
        var sizes = new List<Vector2Int> { Vector2Int.zero };
        void Add(int w, int h)
        {
            var size = new Vector2Int(w,h);
            if (w >= 800 && h >= 540 && w <= desktop.x && h <= desktop.y && !sizes.Contains(size))
                sizes.Add(size);
        }
        foreach (var r in supported) Add(r.width, r.height);
        Add(960,540); Add(1024,768); Add(1280,720); Add(1280,800); Add(1366,768);
        Add(1440,810); Add(1440,900); Add(1600,900); Add(1920,1080); Add(1920,1200);
        Add(2560,1440); Add(2560,1600); Add(3840,2160); Add(desktop.x,desktop.y);
        sizes.Sort((a,b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        return sizes;
    }

    private static List<Vector2Int> DisplaySizes() => AvailableSizes(DesktopSize(), Screen.resolutions);

    internal static void ApplyFullscreen(bool fullscreen)
    {
        var desktop = DesktopSize();
        var size = SavedSize;
        // 上次使用的显示器可能已断开，自动模式下给窗口标题栏留出空间。
        if (size.x <= 0 || size.y <= 0 || size.x > desktop.x || size.y > desktop.y)
            size = fullscreen ? desktop : Vector2Int.RoundToInt((Vector2)desktop * .8f);
        if (size.x > 0 && size.y > 0)
            Screen.SetResolution(size.x, size.y, fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
    }
}
