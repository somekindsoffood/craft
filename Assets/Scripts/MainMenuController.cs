using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class MainMenuController : MonoBehaviour
{
    private Texture2D backgroundTexture;
    private Texture2D accentTexture;
    private Texture2D titleTexture;
    private Texture2D buttonTexture;
    private GUIStyle titleStyle;
    private GUIStyle subtitleStyle;
    private GUIStyle buttonStyle;
    private GUIStyle startButtonStyle;
    private GUIStyle labelStyle;
    private GUIStyle smallStyle;
    private GUIStyle toggleStyle;
    private GUIStyle textFieldStyle;
    private bool settingsOpen;
    private bool worldSetupOpen;
    private bool testMenuOpen;
    private int testMenuPage;
    private string statusMessage = "SELECT AN OPTION";
    private WorldGenerationSettings worldSettings;
    private string seedText;
    private string companyNameText;
    private float volume = 0.8f;
    private bool fastMode = true;
    private bool fullscreen = true;

    private void Awake()
    {
        Application.targetFrameRate = 60;
        volume = PlayerPrefs.GetFloat("Craft.Volume", AudioListener.volume);
        AudioListener.volume = volume;
        fastMode = PlayerPrefs.GetInt("Craft.FastMode", 1) == 1;
        fullscreen = PlayerPrefs.GetInt("Craft.Fullscreen", 1) == 1;
        ApplyFullscreen(fullscreen);
        worldSettings = WorldGenerationSettings.Load();
        seedText = worldSettings.seed.ToString();
        companyNameText = PlayerPrefs.GetString("Craft.PlayerName", "THE WAYFARERS");
        CreateTextures();
    }

    private void OnDestroy()
    {
        Destroy(accentTexture);
    }

    private void OnGUI()
    {
        float width = Screen.width;
        float height = Screen.height;
        EnsureStyles();

        if (backgroundTexture != null)
        {
            GUI.DrawTexture(new Rect(0f, 0f, width, height), backgroundTexture,
                ScaleMode.StretchToFill);
        }
        if (width >= 1120f && height >= 620f)
        {
            DrawBrand(width, height);
        }

        if (worldSetupOpen)
        {
            DrawWorldSetup(width, height);
        }
        else if (testMenuOpen)
        {
            DrawTestMenu(width, height);
        }
        else if (settingsOpen)
        {
            DrawSettings(width, height);
        }
        else
        {
            DrawMenu(width, height);
        }

    }

    private void DrawBrand(float width, float height)
    {
        if (titleTexture == null) return;

        float titleWidth = Mathf.Min(width * 0.63f, titleTexture.width);
        float titleHeight = titleWidth * ((float)titleTexture.height / titleTexture.width);
        float titleX = Mathf.Round((width - titleWidth) * 0.5f);
        float titleY = Mathf.Round(height * 0.145f);
        GUI.DrawTexture(new Rect(titleX, titleY, titleWidth, titleHeight),
            titleTexture, ScaleMode.ScaleToFit, true);

        GUI.Label(
            new Rect(0f, titleY + titleHeight + 8f, width, 34f),
            "BUILD A WORLD WORTH REMEMBERING",
            subtitleStyle);
        GUI.Label(new Rect(24f, height - 74f, 500f, 30f),
            "PRE-ALPHA  /  LOCAL BUILD", smallStyle);
    }

    private void DrawMenu(float width, float height)
    {
        float buttonWidth = Mathf.Max(220f, width * 0.19f);
        float buttonHeight = Mathf.Max(52f, height * 0.095f);
        float buttonX = Mathf.Round(width * 0.512f - buttonWidth * 0.5f);
        float[] buttonTops =
        {
            height * 0.635f - buttonHeight * 0.5f,
            height * 0.735f - buttonHeight * 0.5f,
            height * 0.835f - buttonHeight * 0.5f,
            height * 0.935f - buttonHeight * 0.5f
        };

        if (DrawStartButton(new Rect(buttonX, buttonTops[0], buttonWidth, buttonHeight),
            "NEW GAME"))
        {
            // 新世界默认全图可见。只有确认生成时才写入存档。
            worldSettings.fogOfWar = false;
            worldSetupOpen = true;
            statusMessage = "CONFIGURE A NEW WORLD";
        }

        if (DrawStartButton(new Rect(buttonX, buttonTops[1], buttonWidth, buttonHeight),
            "LOAD GAME"))
        {
            LoadGame();
        }

        if (DrawStartButton(new Rect(buttonX, buttonTops[2], buttonWidth, buttonHeight),
            "SETTINGS"))
        {
            settingsOpen = true;
        }

        if (DrawStartButton(new Rect(buttonX, buttonTops[3], buttonWidth, buttonHeight),
            "EXIT GAME"))
        {
            QuitGame();
        }

        if (GUI.Button(new Rect(24f, height - 116f, 140f, 42f), "测试项", buttonStyle))
        {
            testMenuPage = 0;
            testMenuOpen = true;
            statusMessage = "SELECT A TEST SCENARIO";
        }

        GUI.Label(new Rect(buttonX, height * 0.935f + buttonHeight * 0.5f + 8f,
            buttonWidth, 24f), statusMessage, smallStyle);
    }

    private bool DrawStartButton(Rect rect, string label)
    {
        bool hovered = rect.Contains(Event.current.mousePosition);
        if (buttonTexture != null)
        {
            Color previous = GUI.color;
            GUI.color = hovered
                ? new Color(1.15f, 1.05f, 0.88f, 1f)
                : Color.white;
            GUI.DrawTexture(rect, buttonTexture, ScaleMode.StretchToFill, true);
            GUI.color = previous;
        }
        return GUI.Button(rect, label, startButtonStyle);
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
        PlayerPrefs.DeleteKey(PlayerTeamSystem.SaveKey);
        BlueprintProficiencyTracker.ClearSavedProgress();
        PlayerPrefs.SetInt("Craft.FastMode", fastMode ? 1 : 0);
        PlayerPrefs.Save();
        ApplyDayDuration();
        statusMessage = "STARTING A NEW GAME";
        SceneManager.LoadScene("Game");
    }

    private static readonly (int scenario, string title, string description)[] TestScenarios =
    {
        (WorldGenerationSettings.ResourceGatheringTest, "资源采集1",
            "24x24 小型地图，出生点附近配置八类基础资源点。"),
        (WorldGenerationSettings.ForgingTest, "锻造1",
            "单人生产角色，四系制造技能全部解锁；拥有全阶铁匠铺工具和全部完美材料。"),
        (WorldGenerationSettings.ForgingProcessingTest, "加工1",
            "单人角色，锻造技能全部解锁；拥有全套工具、全部加工道具各100件，以及1-7阶剑和盾各2件。"),
        (WorldGenerationSettings.GemTest, "宝石1",
            "21种原石各10块、35张宝石图纸、1–5阶加工工具、科学工具和3件装备。"),
        (WorldGenerationSettings.EnchantTest, "附魔1",
            "出生在城市，拥有全套工具、45种符文、1–7阶剑盾和一件已达战斗4、创世4的软革甲。"),
        (WorldGenerationSettings.DecorationTest, "装饰1",
            "出生在城市地块上；拥有全部装饰品各200、1-7阶剑各一把及7阶装饰工具，可在装饰工艺中测试风格与共鸣。"),
        (WorldGenerationSettings.BlueprintTest, "图纸1",
            "已学习全部装备图纸，每种另有9张同名图纸和足够升满的升星卷轴。"),
        (WorldGenerationSettings.HeroEquipmentTest, "英雄装备1",
            "随机获得一名1阶英雄。背包内有六件对应的1阶装备，打开队伍可逐栏试穿。"),
        (WorldGenerationSettings.SaleTest, "出售1",
            "84 种装备各 3 件。进入铁匠铺选择待售装备，标记后顾客才会前来。邻镇可测试搬迁。"),
        (WorldGenerationSettings.SiteTest, "地点1",
            "出生点附近每种地点各有一处。带英雄探索地下城，预留 4 个战斗名额招募编队，附带金币和交易物资。"),
        (WorldGenerationSettings.TeamTest, "队伍1",
            "开局仅有队伍1，带领 3 名英雄、10 个不同兵种各一队和 3 名工匠。队伍科技全满，将邻城设为基地后可组建和调整队伍。"),
    };

    private static int TestsPerPage(float height) =>
        Mathf.Clamp(Mathf.FloorToInt((height - 32f - 164f) / 94f), 1, 6);

    private void DrawTestMenu(float width, float height)
    {
        if (width <= 0 || height <= 0) return;
        float scale = Mathf.Min(1f, width / 552f, height / 384f);
        Matrix4x4 previous = GUI.matrix;
        GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), Vector2.zero);
        try
        {
            DrawTestPage(width / scale, height / scale);
        }
        finally { GUI.matrix = previous; }
    }

    private void DrawTestPage(float width, float height)
    {
        int perPage = TestsPerPage(height);
        int pages = (TestScenarios.Length + perPage - 1) / perPage;
        testMenuPage = Mathf.Clamp(testMenuPage, 0, pages - 1);
        int first = testMenuPage * perPage;
        float panelHeight = 164f + perPage * 94f;
        float left = Mathf.Round((width - 520f) * 0.5f);
        float top = Mathf.Round((height - panelHeight) * 0.5f);
        FantasyUITheme.DrawPanel(new Rect(left, top, 520f, panelHeight));
        if (GUI.Button(new Rect(left + 408f, top + 16f, 92f, 34f), "关闭", buttonStyle))
        {
            testMenuOpen = false;
            statusMessage = "SELECT AN OPTION";
            return;
        }
        GUI.Label(new Rect(left + 42f, top + 22f, 330f, 32f), "测试项", labelStyle);
        GUI.Label(new Rect(left + 42f, top + 60f, 436f, 22f), "TEST SCENARIOS", smallStyle);
        for (int row = 0; row < perPage && first + row < TestScenarios.Length; row++)
        {
            var test = TestScenarios[first + row];
            float y = top + 94f + row * 94f;
            if (GUI.Button(new Rect(left + 42f, y, 436f, 42f), test.title, buttonStyle))
                StartTestScenario(test.scenario);
            GUI.Label(new Rect(left + 54f, y + 46f, 412f, 46f), test.description, smallStyle);
        }

        float bottom = top + panelHeight - 58f;
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && testMenuPage > 0;
        if (GUI.Button(new Rect(left + 42f, bottom, 128f, 42f), "上一页", buttonStyle))
            testMenuPage--;
        GUI.enabled = enabled && testMenuPage + 1 < pages;
        if (GUI.Button(new Rect(left + 350f, bottom, 128f, 42f), "下一页", buttonStyle))
            testMenuPage++;
        GUI.enabled = enabled;
        GUI.Label(new Rect(left + 218f, bottom, 128f, 42f), $"第 {testMenuPage + 1} / {pages} 页", labelStyle);
    }

    private void StartTestScenario(int scenario)
    {
        PlayerPrefs.SetInt("Craft.TestScenario", scenario);
        PlayerPrefs.SetInt("Craft.FastMode", fastMode ? 1 : 0);
        PlayerPrefs.Save();
        ApplyDayDuration();
        statusMessage = "STARTING TEST SCENARIO";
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

    private void DrawWorldSetup(float width, float height)
    {
        if (width <= 0 || height <= 0) return;
        const float panelWidth = 520f;
        const float panelHeight = 780f;
        float scale = Mathf.Min(1f, width / (panelWidth + 32f), height / (panelHeight + 32f));
        Matrix4x4 previous = GUI.matrix;
        GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), Vector2.zero);
        try
        {
            DrawWorldSetupPanel(width / scale, height / scale, panelWidth, panelHeight);
        }
        finally { GUI.matrix = previous; }
    }

    private void DrawWorldSetupPanel(float width, float height, float panelWidth, float panelHeight)
    {
        float left = Mathf.Round(Mathf.Max(16f, (width - panelWidth) * 0.5f));
        float top = Mathf.Round(Mathf.Max(16f, (height - panelHeight) * 0.5f));

        FantasyUITheme.DrawPanel(new Rect(left, top, panelWidth, panelHeight));
        if (GUI.Button(new Rect(left + panelWidth - 112f, top + 16f, 92f, 34f), "关闭", buttonStyle))
        {
            worldSetupOpen = false;
            return;
        }
        GUI.Label(new Rect(left + 42f, top + 28f, 436f, 34f), "CREATE WORLD", labelStyle);

        GUI.Label(new Rect(left + 42f, top + 82f, 180f, 26f), "WORLD SEED", smallStyle);
        seedText = GUI.TextField(new Rect(left + 42f, top + 110f, 292f, 40f), seedText, 24, textFieldStyle);
        if (GUI.Button(new Rect(left + 348f, top + 110f, 130f, 40f), "RANDOM", buttonStyle))
        {
            worldSettings.seed = UnityEngine.Random.Range(100000, 999999999);
            seedText = worldSettings.seed.ToString();
        }

        GUI.Label(new Rect(left + 42f, top + 166f, 220f, 26f), "COMPANY NAME", smallStyle);
        companyNameText = GUI.TextField(new Rect(left + 42f, top + 194f, 436f, 40f), companyNameText, 24, textFieldStyle);

        GUI.Label(new Rect(left + 42f, top + 254f, 180f, 26f), "MAP SIZE", smallStyle);
        string[] sizes = { "SMALL", "MEDIUM", "LARGE" };
        worldSettings.mapSize = GUI.SelectionGrid(
            new Rect(left + 42f, top + 282f, 436f, 42f),
            worldSettings.mapSize,
            sizes,
            3,
            buttonStyle);

        bool newFastMode = GUI.Toggle(
            new Rect(left + 42f, top + 340f, 210f, 32f),
            fastMode, "  FAST MODE", toggleStyle);
        if (newFastMode != fastMode)
        {
            fastMode = newFastMode;
            PlayerPrefs.SetInt("Craft.FastMode", fastMode ? 1 : 0);
            PlayerPrefs.Save();
        }
        GUI.Label(new Rect(left + 42f, top + 374f, 210f, 22f),
            fastMode ? "每日 30 秒，游戏节奏更快" : "每日 240 秒，标准节奏", smallStyle);

        worldSettings.fogOfWar = GUI.Toggle(
            new Rect(left + 268f, top + 340f, 210f, 32f),
            worldSettings.fogOfWar, "  战争迷雾", toggleStyle);
        GUI.Label(new Rect(left + 268f, top + 374f, 210f, 22f),
            worldSettings.fogOfWar ? "已开启，探索后揭示地图" : "已关闭，全图可见", smallStyle);

        GUI.Label(new Rect(left + 42f, top + 410f, 436f, 26f),
            $"WATER  {Mathf.RoundToInt(worldSettings.waterLevel * 100f)}%", smallStyle);
        worldSettings.waterLevel = GUI.HorizontalSlider(
            new Rect(left + 42f, top + 444f, 436f, 24f),
            worldSettings.waterLevel,
            0.28f,
            0.50f);

        GUI.Label(new Rect(left + 42f, top + 484f, 436f, 26f),
            $"MOUNTAINS  {Mathf.RoundToInt((1f - worldSettings.mountainLevel) * 100f)}%", smallStyle);
        worldSettings.mountainLevel = GUI.HorizontalSlider(
            new Rect(left + 42f, top + 518f, 436f, 24f),
            worldSettings.mountainLevel,
            0.62f,
            0.82f);

        GUI.Label(new Rect(left + 42f, top + 558f, 436f, 26f),
            $"SETTLEMENTS  {worldSettings.settlementCount}", smallStyle);
        worldSettings.settlementCount = Mathf.RoundToInt(GUI.HorizontalSlider(
            new Rect(left + 42f, top + 592f, 436f, 24f),
            worldSettings.settlementCount,
            6f,
            24f));

        GUI.Label(new Rect(left + 42f, top + 632f, 436f, 26f),
            $"IMPORTANT LOCATIONS  {worldSettings.landmarkCount}", smallStyle);
        worldSettings.landmarkCount = Mathf.RoundToInt(GUI.HorizontalSlider(
            new Rect(left + 42f, top + 666f, 436f, 24f),
            worldSettings.landmarkCount,
            3f,
            18f));

        if (GUI.Button(new Rect(left + 42f, top + 702f, 278f, 52f), "GENERATE WORLD", buttonStyle))
        {
            StartNewGame();
        }

        if (GUI.Button(new Rect(left + 334f, top + 702f, 144f, 52f), "BACK", buttonStyle))
        {
            worldSetupOpen = false;
        }
    }

    private void LoadGame()
    {
        if (PlayerPrefs.GetInt("Craft.HasSave", 0) == 0)
        {
            statusMessage = "NO SAVE DATA FOUND";
            return;
        }

        statusMessage = "LOADING YOUR GAME";
        PlayerPrefs.SetInt("Craft.TestScenario", WorldGenerationSettings.NoTestScenario);
        PlayerPrefs.Save();
        fastMode = PlayerPrefs.GetInt("Craft.FastMode", 1) == 1;
        ApplyDayDuration();
        SceneManager.LoadScene("Game");
    }

    private void DrawSettings(float width, float height)
    {
        const float panelWidth = 440f;
        const float panelHeight = 400f;
        float left = GetPanelLeft(width, panelWidth);
        float top = Mathf.Round(Mathf.Max(16f, (height - panelHeight) * 0.5f));

        FantasyUITheme.DrawPanel(new Rect(left, top, panelWidth, panelHeight));
        if (GUI.Button(new Rect(left + panelWidth - 112f, top + 16f, 92f, 34f), "关闭", buttonStyle))
        {
            PlayerPrefs.Save();
            settingsOpen = false;
            return;
        }
        GUI.Label(new Rect(left + 42f, top + 38f, 340f, 34f), "SETTINGS", labelStyle);
        GUI.Label(new Rect(left + 42f, top + 105f, 340f, 28f), $"MASTER VOLUME  {Mathf.RoundToInt(volume * 100f)}%", smallStyle);

        volume = GUI.HorizontalSlider(new Rect(left + 42f, top + 148f, 356f, 24f), volume, 0f, 1f);
        AudioListener.volume = volume;
        PlayerPrefs.SetFloat("Craft.Volume", volume);

        bool fullscreenSetting = GUI.Toggle(
            new Rect(left + 42f, top + 205f, 356f, 32f),
            fullscreen, "  FULLSCREEN", toggleStyle);
        if (fullscreenSetting != fullscreen)
        {
            fullscreen = fullscreenSetting;
            ApplyFullscreen(fullscreen);
            PlayerPrefs.SetInt("Craft.Fullscreen", fullscreen ? 1 : 0);
        }

        if (GUI.Button(new Rect(left + 42f, top + 286f, 356f, 58f), "BACK", buttonStyle))
        {
            PlayerPrefs.Save();
            settingsOpen = false;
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

    private static void ApplyFullscreen(bool fullscreen)
    {
        if (fullscreen)
        {
            // macOS 使用全屏窗口模式；Windows 全屏独占会覆盖所有显示
            Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
            Screen.fullScreen = true;
        }
        else
        {
            Screen.fullScreen = false;
            Screen.fullScreenMode = FullScreenMode.Windowed;
        }
    }

    private static float GetPanelLeft(float width, float panelWidth)
    {
        float left = width >= 1120f
            ? width - panelWidth - Mathf.Max(72f, width * 0.08f)
            : (width - panelWidth) * 0.5f;
        return Mathf.Round(Mathf.Max(16f, left));
    }

    private void DrawGrid(float width, float height)
    {
        Color previousColor = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, 0.045f);

        for (float x = 0f; x < width; x += 72f)
        {
            GUI.DrawTexture(new Rect(x, 0f, 1f, height), accentTexture);
        }

        for (float y = 0f; y < height; y += 72f)
        {
            GUI.DrawTexture(new Rect(0f, y, width, 1f), accentTexture);
        }

        GUI.color = previousColor;
    }

    private void EnsureStyles()
    {
        if (titleStyle != null)
        {
            return;
        }

        titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 82,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = FantasyUITheme.Text }
        };

        subtitleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 17,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.UpperLeft,
            normal = { textColor = FantasyUITheme.Gold }
        };

        labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = FantasyUITheme.Text }
        };

        smallStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            wordWrap = true,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = FantasyUITheme.MutedText }
        };

        toggleStyle = new GUIStyle(GUI.skin.toggle)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = Color.white },
            hover = { textColor = Color.white }
        };

        buttonStyle = FantasyUITheme.CreateMainMenuButtonStyle(16, TextAnchor.MiddleLeft);
        buttonStyle.padding = new RectOffset(24, 16, 0, 0);
        startButtonStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 20,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal =
            {
                textColor = new Color32(70, 45, 20, 255)
            },
            hover =
            {
                textColor = new Color32(45, 28, 10, 255)
            },
            active =
            {
                textColor = new Color32(45, 28, 10, 255)
            }
        };
        textFieldStyle = FantasyUITheme.CreateTextFieldStyle();
    }

    private void CreateTextures()
    {
        backgroundTexture = Resources.Load<Texture2D>("UI/Begin/背景_精修");
        titleTexture = Resources.Load<Texture2D>("UI/Begin/标题_精修");
        buttonTexture = Resources.Load<Texture2D>("UI/Begin/按钮_精修");
        if (backgroundTexture != null)
        {
            backgroundTexture.wrapMode = TextureWrapMode.Clamp;
            backgroundTexture.filterMode = FilterMode.Bilinear;
        }
        accentTexture = CreateTexture(FantasyUITheme.Gold);
    }

    private static Texture2D CreateTexture(Color color)
    {
        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }
}
