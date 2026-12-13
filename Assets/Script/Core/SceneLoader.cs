using UnityEngine;
using UnityEngine.SceneManagement;

public static class SceneLoader
{
    private const string LoadingSceneName = "LoadingScreen";

    public static string TargetScene { get; private set; }

    public static void Load(string sceneName)
    {
        TargetScene = sceneName;
        Time.timeScale = 1f;

        // Al volver al menú principal termina cualquier partida cooperativa.
        // Así la siguiente partida en solitario no hereda la sala anterior.
        if (sceneName == "MainMenu")
            GameData.ClearCoopSession();
        SceneManager.LoadScene(LoadingSceneName);
    }
}
