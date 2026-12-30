using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Creates the per-scene gameplay UI/score/FX objects after every scene load,
/// and makes sure the persistent hit-stop/SFX host exists.
/// </summary>
public static class JuiceBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InitialBoot()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        BootScene();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) BootScene();
    }

    private static void BootScene()
    {
        JuiceRuntime.Ensure();
        if (GameManager.instance == null) return;
        if (Object.FindAnyObjectByType<GameUi>() != null) return;

        GameObject go = new GameObject("[GameJuice]");
        go.AddComponent<ScoreManager>();
        go.AddComponent<JuiceFx>();
        go.AddComponent<GameUi>();
        go.AddComponent<PursuitDirector>();
        go.AddComponent<ArcadeRoad>();
    }
}
