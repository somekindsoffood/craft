using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class MainMenuController : MonoBehaviour
{
    private Texture2D backgroundTexture;
    private Texture2D accentTexture;
    private GUIStyle titleStyle;
    private GUIStyle subtitleStyle;
    private GUIStyle buttonStyle;
    private GUIStyle labelStyle;
    private GUIStyle smallStyle;
    private GUIStyle toggleStyle;
    private GUIStyle textFieldStyle;
    private bool settingsOpen;
    private bool worldSetupOpen;
    private bool testMenuOpen;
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
        Destroy(backgroundTexture);
        Destroy(accentTexture);
    }

    private void OnGUI()
    {
        float width = Screen.width;
        float height = Screen.height;
        EnsureStyles();

        GUI.DrawTexture(new Rect(0f, 0f, width, height), backgroundTexture, ScaleMode.StretchToFill);
        DrawGrid(width, height);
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
        float left = Mathf.Round(Mathf.Max(72f, width * 0.08f));
        float top = Mathf.Round(Mathf.Max(70f, height * 0.12f));

        FantasyUITheme.DrawDivider(new Rect(left, top + 8f, 160f, 12f));
        GUI.Label(new Rect(left, top + 34f, 620f, 110f), "CRAFT", titleStyle);
        GUI.Label(
            new Rect(left + 4f, top + 145f, 580f, 70f),
            "BUILD A WORLD WORTH REMEMBERING",
            subtitleStyle);

        GUI.Label(new Rect(left + 4f, height - 92f, 500f, 30f), "PRE-ALPHA  /  LOCAL BUILD", smallStyle);
    }

    private void DrawMenu(float width, float height)
    {
        const float panelWidth = 390f;
        const float panelHeight = 574f;
        float left = GetPanelLeft(width, panelWidth);
        float top = Mathf.Round(Mathf.Max(16f, (height - panelHeight) * 0.5f));

        FantasyUITheme.DrawPanel(new Rect(left, top, panelWidth, panelHeight));
        GUI.Label(new Rect(left + 42f, top + 32f, 300f, 34f), "MAIN MENU", labelStyle);

        if (GUI.Button(new Rect(left + 42f, top + 92f, 306f, 58f), "NEW GAME", buttonStyle))
        {
            worldSetupOpen = true;
            statusMessage = "CONFIGURE A NEW WORLD";
        }

        if (GUI.Button(new Rect(left + 42f, top + 166f, 306f, 58f), "LOAD GAME", buttonStyle))
        {
            LoadGame();
        }

        if (GUI.Button(new Rect(left + 42f, top + 240f, 306f, 58f), "测试项", buttonStyle))
        {
            testMenuOpen = true;
            statusMessage = "SELECT A TEST SCENARIO";
        }

        if (GUI.Button(new Rect(left + 42f, top + 314f, 306f, 58f), "SETTINGS", buttonStyle))
        {
            settingsOpen = true;
        }

        if (GUI.Button(new Rect(left + 42f, top + 388f, 306f, 58f), "EXIT GAME", buttonStyle))
        {
            QuitGame();
        }

        GUI.Label(new Rect(left + 42f, top + 500f, 306f, 24f), statusMessage, smallStyle);
    }

    private void StartNewGame()
    {
        worldSettings.testScenario = WorldGenerationSettings.NoTestScenario;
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
        statusMessage = "STARTING A NEW GAME";
        SceneManager.LoadScene("Game");
    }

    private void DrawTestMenu(float width, float height)
    {
        const float panelWidth = 520f;
        const float panelHeight = 900f;
        float left = Mathf.Round(Mathf.Max(16f, (width - panelWidth) * 0.5f));
        float top = Mathf.Round(Mathf.Max(16f, (height - panelHeight) * 0.5f));

        FantasyUITheme.DrawPanel(new Rect(left, top, panelWidth, panelHeight));
        GUI.Label(new Rect(left + 42f, top + 30f, 436f, 34f), "测试项", labelStyle);
        GUI.Label(new Rect(left + 42f, top + 76f, 436f, 24f),
            "TEST SCENARIOS", smallStyle);

        if (GUI.Button(new Rect(left + 42f, top + 122f, 436f, 66f),
                "资源采集1", buttonStyle))
        {
            StartTestScenario(WorldGenerationSettings.ResourceGatheringTest);
        }
        GUI.Label(new Rect(left + 54f, top + 198f, 412f, 52f),
            "24x24 小型地图，出生点附近配置八类基础资源点。", smallStyle);

        if (GUI.Button(new Rect(left + 42f, top + 254f, 436f, 66f),
                "锻造1", buttonStyle))
        {
            StartTestScenario(WorldGenerationSettings.ForgingTest);
        }
        GUI.Label(new Rect(left + 54f, top + 330f, 412f, 52f),
            "单人生产角色，四系制造技能全部解锁；拥有全阶铁匠铺工具和全部完美材料。", smallStyle);

        if (GUI.Button(new Rect(left + 42f, top + 386f, 436f, 66f),
                "加工1", buttonStyle))
        {
            StartTestScenario(WorldGenerationSettings.ForgingProcessingTest);
        }
        GUI.Label(new Rect(left + 54f, top + 462f, 412f, 52f),
            "单人角色，锻造技能全部解锁；拥有全套工具、全部加工道具各100件，以及1-7阶剑和盾各2件。", smallStyle);

        if (GUI.Button(new Rect(left + 42f, top + 550f, 436f, 66f),
                "宝石1", buttonStyle))
        {
            StartTestScenario(WorldGenerationSettings.GemTest);
        }
        GUI.Label(new Rect(left + 54f, top + 626f, 412f, 42f),
            "七种原石各10个；拥有全部35张宝石图纸、3件装备、加工开槽工具和科学工具。", smallStyle);

        if (GUI.Button(new Rect(left + 42f, top + 690f, 436f, 66f),
                "图纸1", buttonStyle))
        {
            StartTestScenario(WorldGenerationSettings.BlueprintTest);
        }
        GUI.Label(new Rect(left + 54f, top + 766f, 412f, 42f),
            "图纸测试地图，进入后自动拥有全部装备图纸。", smallStyle);

        if (GUI.Button(new Rect(left + 42f, top + 830f, 436f, 58f), "BACK", buttonStyle))
        {
            testMenuOpen = false;
            statusMessage = "SELECT AN OPTION";
        }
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
        const float panelWidth = 520f;
        const float panelHeight = 760f;
        float left = Mathf.Round(Mathf.Max(16f, (width - panelWidth) * 0.5f));
        float top = Mathf.Round(Mathf.Max(16f, (height - panelHeight) * 0.5f));

        FantasyUITheme.DrawPanel(new Rect(left, top, panelWidth, panelHeight));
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
            new Rect(left + 42f, top + 340f, 436f, 32f),
            fastMode,
            $"  FAST MODE  ({CityEconomy.FastModeDayDurationSeconds} 秒/天)",
            labelStyle);
        if (newFastMode != fastMode)
        {
            fastMode = newFastMode;
            PlayerPrefs.SetInt("Craft.FastMode", fastMode ? 1 : 0);
            PlayerPrefs.Save();
        }
        GUI.Label(new Rect(left + 42f, top + 374f, 436f, 22f),
            fastMode ? "每日 30 秒，游戏节奏更快" : "每日 240 秒，标准节奏", smallStyle);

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
        textFieldStyle = FantasyUITheme.CreateTextFieldStyle();
    }

    private void CreateTextures()
    {
        backgroundTexture = CreateTexture(FantasyUITheme.Background);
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
