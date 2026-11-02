using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class PlayFromMainMenu
{
    private const string MainMenuPath = "Assets/Scenes/main_menu.unity";

    static PlayFromMainMenu()
    {
        SceneAsset mainMenu = AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuPath);
        if (mainMenu == null)
        {
            Debug.LogError($"Main menu scene was not found at {MainMenuPath}.");
            return;
        }

        EditorSceneManager.playModeStartScene = mainMenu;
    }
}
