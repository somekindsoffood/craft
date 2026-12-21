using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class MainMenuController : MonoBehaviour
{
    private Texture2D backgroundTexture;
    private Texture2D titleTexture;
    private PartySkin skin;
    private GUIStyle primary, secondary, header, message, input, sliderThumb;
    private enum Page { Home, World, Tests, Settings, Load }
    private SaveSlotPanel slots;
    private Page page;
    private string statusMessage = "";
    private WorldGenerationSettings worldSettings;
    private string seedText;
    private string companyNameText;
    private float volume = 0.8f;
    private bool fastMode;
    private bool fullscreen = true;

    private void Awake()
    {
        Application.targetFrameRate = 60;
        volume = PlayerPrefs.GetFloat("Craft.Volume", AudioListener.volume);
        AudioListener.volume = volume;
        fastMode = PlayerPrefs.GetInt("Craft.FastMode", 0) == 1;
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
        if (page == Page.Settings) PlayerPrefs.Save();
        slots = null;
        GUIUtility.keyboardControl = 0;
        page = Page.Home;
    }

    private void EnsureStyles()
    {
        if (skin != null) return;
        skin = new PartySkin();
        primary = new GUIStyle(skin.action) { fontSize = 19 };
        secondary = new GUIStyle(skin.control) { fontSize = 17 };
        header = PartySkin.Label(23, PartySkin.Teal, true);
        message = PartySkin.Label(15, PartySkin.Cream, false, true);
        sliderThumb = new GUIStyle { fixedWidth = 16, fixedHeight = 18 };
        input = new GUIStyle(skin.search) { fontSize = 16, padding = new RectOffset(12, 12, 0, 0) };
    }

    private void OnGUI() => DrawScreen(Screen.width, Screen.height);

    private void DrawScreen(float width, float height)
    {
        if (width <= 0 || height <= 0) return;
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
        float scale = Mathf.Min(width / 1280f, height / 720f);
        Matrix4x4 previous = GUI.matrix;
        GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), Vector2.zero);
        try
        {
            float w = width / scale, h = height / scale;
            switch (page)
            {
                case Page.Load:
                    if (slots.Draw(skin, w, h)) GoBack();
                    break;
                case Page.World: DrawWorldSetup(w, h); break;
                case Page.Tests: DrawTestMenu(w, h); break;
                case Page.Settings: DrawSettings(w, h); break;
                default: DrawMenu(w, h); break;
            }
        }
        finally { GUI.matrix = previous; }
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
        if (GUI.Button(new Rect(left, y, 224, 50), "新游戏", primary))
        {
            fastMode = false;
            worldSettings.fogOfWar = false;
            page = Page.World;
        }
        if (GUI.Button(new Rect(left, y + 62, 224, 46), "读取存档", secondary))
        {
            slots = new SaveSlotPanel(null, false);
            page = Page.Load;
        }
        if (GUI.Button(new Rect(left, y + 120, 224, 46), "游戏设置", secondary))
            page = Page.Settings;
        if (GUI.Button(new Rect(left, y + 178, 106, 42), "测试项", secondary))
            page = Page.Tests;
        if (GUI.Button(new Rect(left + 118, y + 178, 106, 42), "退出", secondary))
            QuitGame();

        if (page != Page.Home) statusMessage = "";
        if (statusMessage.Length > 0)
            GUI.Label(new Rect(left, y + 282, 224, 30), statusMessage, message);
    }

    private void StartNewGame()
    {
        worldSettings.testScenario = WorldGenerationSettings.NoTestScenario;
        worldSettings.terrainVersion = WorldGenerationSettings.CurrentTerrainVersion;
        PlayerPrefs.SetInt("Craft.TestScenario", WorldGenerationSettings.NoTestScenario);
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
        statusMessage = "正在创建世界…";
        SceneManager.LoadScene("Game");
    }

    private static readonly (int scenario, string title, string description)[] TestScenarios =
    {
        (WorldGenerationSettings.ResourceGatheringTest, "资源采集1",
            "在 24×24 的小地图上采集资源。\n出生点附近有八类基础资源点。"),
        (WorldGenerationSettings.ForgingTest, "锻造1",
            "单人工匠已解锁四系制造技能。\n备有全套完美品质材料。"),
        (WorldGenerationSettings.ForgingProcessingTest, "加工1",
            "锻造与加工技能全开，备有各类加工道具 100 件。\n1–7 阶的剑和盾每种各 2 件。"),
        (WorldGenerationSettings.GemTest, "宝石1",
            "用 4 件装备和 1 颗宝石测试七阶镶嵌。\n另有 21 种原石各 10 块、35 张宝石图纸。"),
        (WorldGenerationSettings.EnchantTest, "附魔1",
            "在城内用 45 种符文为 1–7 阶剑盾附魔。\n另有软革甲一件，战斗与创世共鸣各 4 级。"),
        (WorldGenerationSettings.DecorationTest, "装饰1",
            "在城内测试装饰风格与共鸣。\n备有各类装饰品 200 件、1–7 阶剑各一把。"),
        (WorldGenerationSettings.AllItemsTest, "物品1",
            "浏览十类物品，按装备图标筛选细类。\n基础材料和建材均包含五档品质。"),
        (WorldGenerationSettings.EquipmentEffectsTest, "装备特效1",
            "查看 70 件装备的品质闪光、宝石与符文效果。\n对比 21 款种族边框和多层特效组合。"),
        (WorldGenerationSettings.BlueprintTest, "图纸1",
            "已学会全部装备图纸，每种另有 9 张。\n使用升星卷轴可将图纸升至满级。"),
        (WorldGenerationSettings.HeroEquipmentTest, "英雄装备1",
            "随机获得一名 1 阶英雄和六件对应的 1 阶装备。\n打开队伍界面，逐栏试穿。"),
        (WorldGenerationSettings.SaleTest, "出售1",
            "备有 84 种装备各 3 件，在铁匠铺标记后可售卖。\n顾客会前来购买，也可到邻镇测试搬迁。"),
        (WorldGenerationSettings.SiteTest, "地点1",
            "出生区可体验全部地点和六种地下城。\n顶部切换草地、沙漠、雪地，对照查看地块。"),
        (WorldGenerationSettings.TeamTest, "队伍1",
            "3 名英雄、10 队士兵和 3 名工匠，队伍科技已满。\n将邻城设为基地后即可组建和调整队伍。"),
        (WorldGenerationSettings.GuildTest, "行会兑换1",
            "打开兑换页，各组织满声望、100 万贡献和 100 张专属刷新卷。\n可测试常驻图纸、补货和行会科技。"),
        (WorldGenerationSettings.BlacksmithTest, "铁匠铺1",
            "带 200 万金币进入铁匠铺。\n在工艺科技中逐级解锁六种工艺和柜台。"),
    };

    private Rect Dialog(float width, float height, float w, float h, string title)
    {
        var panel = new Rect(Mathf.Round((width - w) / 2), Mathf.Round((height - h) / 2), w, h);
        skin.Panel(panel);
        var area = PartySkin.Inset(panel, 26);
        GUI.Label(new Rect(area.x, area.y, area.width - 100, 36), title, header);
        if (skin.Button(new Rect(area.xMax - 86, area.y, 86, 36), "返回")) GoBack();
        PartySkin.Fill(new Rect(area.x, area.y + 51, area.width, 1), PartySkin.Rule);
        return area;
    }

    private void DrawTestMenu(float width, float height)
    {
        int rows = (TestScenarios.Length + 1) / 2;
        var area = Dialog(width, height, 1064, 110 + rows * 80, "测试项");
        float column = (area.width + 12) / 2;
        for (int i = 0; i < TestScenarios.Length; i++)
        {
            var test = TestScenarios[i];
            bool fullRow = i == TestScenarios.Length - 1 && i % 2 == 0;
            var rect = new Rect(area.x + i % 2 * column, area.y + 66 + i / 2 * 80,
                fullRow ? area.width : column - 12, 72);
            skin.Tile(rect, false, rect.Contains(Event.current.mousePosition));
            GUI.Label(new Rect(rect.x + 4, rect.y, 108, rect.height), test.title, skin.strong);
            PartySkin.Fill(new Rect(rect.x + 112, rect.y + 15, 1, 42), PartySkin.Rule);
            GUI.Label(new Rect(rect.x + 126, rect.y + 2, rect.width - 140, 68), test.description, skin.body);
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) StartTestScenario(test.scenario);
        }
    }

    private void StartTestScenario(int scenario)
    {
        PlayerPrefs.SetInt("Craft.TestScenario", scenario);
        PlayerPrefs.SetInt("Craft.FastMode", fastMode ? 1 : 0);
        PlayerPrefs.Save();
        ApplyDayDuration();
        statusMessage = "正在进入测试…";
        SceneManager.LoadScene("Game");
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

    private void DrawWorldSetup(float width, float height)
    {
        var area = Dialog(width, height, 600, 680, "新游戏");
        float x = area.x, y = area.y + 66;
        GUI.Label(new Rect(x, y, 102, 40), "选择剧本", skin.section);
        if (skin.Button(new Rect(x + 112, y, 208, 40), "自由世界", !worldSettings.tutorial))
            worldSettings.tutorial = false;
        if (skin.Button(new Rect(x + 330, y, 218, 40), "剧本一 · 新手教学", worldSettings.tutorial))
            worldSettings.tutorial = true;
        y += 52;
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
        for (int i = 0; i < MapSizes.Length; i++)
            if (skin.Button(new Rect(x + 112 + i * 148, y + 104, 140, 40), MapSizes[i], worldSettings.mapSize == i))
                worldSettings.mapSize = i;

        GUI.Label(new Rect(x, y + 156, 102, 40), "游戏节奏", skin.section);
        fastMode = Switch(new Rect(x + 112, y + 156, 140, 40), fastMode, "快速", "普通");
        float seconds = fastMode ? CityEconomy.FastModeDayDurationSeconds : CityEconomy.NormalModeDayDurationSeconds;
        GUI.Label(new Rect(x + 270, y + 156, 265, 40), $"游戏内每天持续 {seconds} 秒", skin.body);

        GUI.Label(new Rect(x, y + 208, 102, 40), "战争迷雾", skin.section);
        worldSettings.fogOfWar = Switch(new Rect(x + 112, y + 208, 140, 40), worldSettings.fogOfWar, "开启", "关闭");
        GUI.Label(new Rect(x + 270, y + 208, 265, 40),
            worldSettings.fogOfWar ? "探索后揭示地图" : "全图可见", skin.body);

        PartySkin.Fill(new Rect(x, y + 266, area.width, 1), PartySkin.Rule);
        worldSettings.waterLevel = Slider(new Rect(x, y + 276, area.width, 41),
            "水域", worldSettings.waterLevel, 0.28f, 0.50f, true);
        worldSettings.mountainLevel = 1f - Slider(new Rect(x, y + 317, area.width, 41),
            "山地", 1f - worldSettings.mountainLevel, 0.18f, 0.38f, true);
        worldSettings.settlementCount = Mathf.RoundToInt(Slider(new Rect(x, y + 358, area.width, 41),
            "城镇数量", worldSettings.settlementCount, 6, 24));
        worldSettings.landmarkCount = Mathf.RoundToInt(Slider(new Rect(x, y + 399, area.width, 41),
            "重要地点", worldSettings.landmarkCount, 3, 18));
        if (GUI.Button(new Rect(x + 162, area.yMax - 48, 224, 48), "创建世界", primary)) StartNewGame();
    }

    private void DrawSettings(float width, float height)
    {
        var area = Dialog(width, height, 508, 292, "游戏设置");
        float nextVolume = Slider(new Rect(area.x, area.y + 66, area.width, 44), "主音量", volume, 0, 1, true);
        if (volume != nextVolume)
        {
            volume = nextVolume;
            AudioListener.volume = volume;
            PlayerPrefs.SetFloat("Craft.Volume", volume);
        }

        GUI.Label(new Rect(area.x, area.y + 124, 102, 40), "显示模式", skin.section);
        bool nextFullscreen = Switch(new Rect(area.x + 112, area.y + 124, 140, 40), fullscreen, "全屏", "窗口");
        if (nextFullscreen != fullscreen)
        {
            fullscreen = nextFullscreen;
            ApplyFullscreen(fullscreen);
            PlayerPrefs.SetInt("Craft.Fullscreen", fullscreen ? 1 : 0);
        }
        if (GUI.Button(new Rect(area.center.x - 90, area.yMax - 44, 180, 44), "完成", primary)) GoBack();
    }

    private void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    internal static void ApplyFullscreen(bool fullscreen)
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        if (fullscreen)
        {
            // 窗口铺满桌面时，Unity 仍可能沿用之前的小窗口渲染尺寸。
            var display = Screen.mainWindowDisplayInfo;
            var desktop = Screen.currentResolution;
            int width = display.width > 0 ? display.width : desktop.width;
            int height = display.height > 0 ? display.height : desktop.height;
            Screen.SetResolution(width, height, FullScreenMode.FullScreenWindow);
        }
        else Screen.fullScreenMode = FullScreenMode.Windowed;
#else
        Screen.fullScreenMode = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
#endif
    }
}
