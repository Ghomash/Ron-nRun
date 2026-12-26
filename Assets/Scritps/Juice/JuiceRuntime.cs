using UnityEngine;

/// <summary>
/// Persistent driver for real-time systems that must survive a scene reload:
/// hit-stop (freeze frames) and the pooled SFX voices hosted as children.
/// </summary>
public sealed class JuiceRuntime : MonoBehaviour
{
    private static JuiceRuntime _instance;
    private static bool _hitStopped;
    private static float _hitStopRemaining;
    private static float _hitStopRestoreScale = 1f;
    private static float _hitStopReadyAt;

    public static JuiceRuntime Instance => Ensure();
    public static bool IsHitStopped => _hitStopped;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        Ensure();
    }

    public static JuiceRuntime Ensure()
    {
        if (_instance != null) return _instance;
        GameObject go = new GameObject("[JuiceRuntime]");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<JuiceRuntime>();
        return _instance;
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
    }

    /// <summary>
    /// Freeze the game for a few real-time milliseconds so an impact reads.
    /// Only ever runs during Play and is always cancelled by state changes.
    /// </summary>
    public static void HitStop(float realSeconds, float cooldown = 0.06f)
    {
        if (!JuiceSettings.HitStopEnabled) return;
        if (GameManager.instance == null || GameManager.gameState != GameState.Play) return;
        if (GameUi.IsPaused) return;
        if (realSeconds <= 0f) return;
        if (Time.timeScale <= 0.0001f) return;
        if (Time.unscaledTime < _hitStopReadyAt) return;

        _hitStopRestoreScale = Mathf.Clamp(Time.timeScale, 0.01f, 1f);
        _hitStopRemaining = realSeconds;
        _hitStopReadyAt = Time.unscaledTime + realSeconds + cooldown;
        _hitStopped = true;
        Time.timeScale = 0f;
    }

    /// <summary>
    /// Cancel hit-stop. Restore only when Play is still active and not paused;
    /// callers that are about to set their own timeScale pass restore = false.
    /// </summary>
    public static void CancelHitStop(bool restore = true)
    {
        if (!_hitStopped) return;
        _hitStopped = false;
        _hitStopRemaining = 0f;
        if (restore && GameManager.instance != null && GameManager.gameState == GameState.Play && !GameUi.IsPaused)
        {
            Time.timeScale = _hitStopRestoreScale > 0f ? _hitStopRestoreScale : 1f;
        }
    }

    private void Update()
    {
        if (!_hitStopped) return;

        if (GameManager.instance == null || GameManager.gameState != GameState.Play || GameUi.IsPaused)
        {
            CancelHitStop(false);
            return;
        }

        _hitStopRemaining -= Time.unscaledDeltaTime;
        if (_hitStopRemaining <= 0f)
        {
            _hitStopped = false;
            _hitStopRemaining = 0f;
            Time.timeScale = _hitStopRestoreScale > 0f ? _hitStopRestoreScale : 1f;
        }
    }

    private void OnApplicationQuit()
    {
        if (_hitStopped)
        {
            _hitStopped = false;
            Time.timeScale = 1f;
        }
        _hitStopReadyAt = 0f;
    }
}
