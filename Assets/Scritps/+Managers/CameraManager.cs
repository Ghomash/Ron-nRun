using UnityEngine;
// using Cinemachine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Follows the car with smoothed zoom, speed look-ahead and additive camera
/// shake/kick impulses. All follow motion runs in LateUpdate so the camera
/// always reads the final car pose for the frame.
/// </summary>
public class CameraManager : MonoBehaviour, IGameStateController
{
    public static CameraManager instance { get; private set; }
    public static Camera mainCamera;

    // --- Tuning constants -------------------------------------------------
    private const float MenuOrthoBase = 5f;
    private const float MenuOrthoNoise = 1f;
    private const float MenuOrthoSmoothRate = 2.4f;
    private const float PlayOrthoRpmLow = 7.0f;
    private const float PlayOrthoRpmHigh = 8.7f;
    private const float PlayOrthoDriftBonus = 0.3f;
    private const float PlayOrthoBoostBonus = 0.42f;
    private const float PlayOrthoMin = 6.2f;
    private const float PlayOrthoMax = 9.9f;
    private const float OrthoSmoothRate = 3.4f;
    private const float ZoomKickMin = 5.6f;
    private const float ZoomKickMax = 10.6f;

    private const float FollowSmoothRate = 8f;
    private const float LookAheadFactor = 0.28f;
    private const float LookAheadMax = 2.4f;
    private const float LookAheadSmoothRate = 4.5f;
    private const float TeleportSnapDistance = 6f;
    private const float CameraZ = -10f;

    // Intro is an additive framing offset, not a displacement of the follow
    // target. The regular teleport guard therefore cannot cancel it.
    [SerializeField, Min(0f)] private float pursuitIntroBackOffset = 15f;
    [SerializeField, Min(0f)] private float pursuitIntroHold = 0.25f;
    [SerializeField, Min(0.1f)] private float pursuitIntroReturn = 1.35f;
    [SerializeField, Min(9f)] private float pursuitIntroOrtho = 13f;
    // Keep the car below the HUD in a portrait view; 15 is the maximum
    // requested Y offset, not a mandatory shift that would hide the car.
    private const float IntroMaxBackFraction = 0.52f;
    private float _introElapsed;
    private bool _introActive;

    private const float MaxShakeOffset = 0.42f;
    private const float MaxShakeRoll = 1.7f;
    private const float TraumaDecayPerSecond = 1.35f;
    private const float ShakeTimeRate = 26f;
    private const float KickDecayRate = 6.5f;
    private const float MaxKickOffset = 2.5f;
    private const float MaxKickRoll = 8f;
    private const float MaxKickZoom = 1.6f;
    private const float MaxUnscaledStep = 0.05f;

    // --- Nitro rush camera --------------------------------------------------
    private const float NitroIntensityRate = 5f;
    private const float NitroOrthoBonus = 1.0f;
    private const float NitroLookAheadBonus = 0.12f;
    private const float NitroLookAheadMax = 1.1f;
    private const float NitroRumbleOffset = 0.035f;
    private const float NitroRumbleRoll = 0.35f;
    private const float NitroRumbleRate = 22f;

    // --- Inspector / existing API ----------------------------------------
    private int selectedCameraIndex = 0;
    private float backgorundColorOffset;
    public float cameraMoveSpeed = 12f;
    [SerializeField] private Transform PoliceSiren;

    // --- Runtime state ----------------------------------------------------
    private Vector3 _basePosition;
    private Quaternion _baseRotation = Quaternion.identity;
    private float _orthoSize = MenuOrthoBase;
    private Vector2 _lookAhead;
    private bool _initialized;

    private float _trauma;
    private float _kickRoll;
    private float _kickZoom;
    private Vector2 _kickOffset;
    private float _shakeTime;
    private float _nitroTarget;
    private float _nitroIntensity;

    private void Awake()
    {
        if (instance == null) instance = this;
        else
        {
            Destroy(this);
            return;
        }

        mainCamera = GetComponent<Camera>();
        _baseRotation = transform.rotation;
        _basePosition = transform.position;
        _basePosition.z = CameraZ;
        if (mainCamera != null) _orthoSize = mainCamera.orthographicSize;

        GameManager.OnInitializeGameStateController(this);
    }

    private void Start()
    {
        backgorundColorOffset = Random.Range(0f, 1f);
        if (mainCamera == null) mainCamera = GetComponent<Camera>();
        _baseRotation = transform.rotation;
        ResetSmoothing(true);
    }

    private void LateUpdate()
    {
        if (mainCamera == null) return;
        if (GameUi.IsPaused) return;
        if (Car.instance == null) return;

        if (!_initialized)
        {
            ResetSmoothing(true);
            _orthoSize = mainCamera.orthographicSize;
        }

        float udt = Mathf.Min(Time.unscaledDeltaTime, MaxUnscaledStep);
        float dt = Mathf.Min(Time.deltaTime, MaxUnscaledStep);

        bool inPlay = GameManager.gameState == GameState.Play;
        if (!inPlay)
        {
            _nitroTarget = 0f;
            _introActive = false;
        }
        if (JuiceSettings.ReduceMotion) _introActive = false;
        _nitroIntensity = Mathf.MoveTowards(_nitroIntensity, inPlay ? _nitroTarget : 0f, NitroIntensityRate * udt);

        Car car = Car.instance;
        Vector2 carPosition = car.transform.position;

        // Teleport / respawn guard: never let the camera sweep across the map.
        Vector2 baseXy = _basePosition;
        if (Vector2.Distance(baseXy, carPosition) > TeleportSnapDistance)
        {
            _basePosition = new Vector3(carPosition.x, carPosition.y, CameraZ);
            _lookAhead = Vector2.zero;
            baseXy = carPosition;
        }

        if (GameManager.gameState == GameState.Menu)
        {
            float targetOrtho = MenuOrthoBase + Mathf.PerlinNoise(Time.time, Time.time) * MenuOrthoNoise;
            _orthoSize = Mathf.Lerp(_orthoSize, targetOrtho, 1f - Mathf.Exp(-MenuOrthoSmoothRate * udt));

            Vector2 next = Vector2.MoveTowards(baseXy, carPosition, cameraMoveSpeed * 0.5f * udt);
            _basePosition = new Vector3(next.x, next.y, CameraZ);
            _lookAhead = Vector2.Lerp(_lookAhead, Vector2.zero, 1f - Mathf.Exp(-LookAheadSmoothRate * udt));
        }
        else
        {
            CarData data = car.GetCarData();
            float maxRpm = data != null ? Mathf.Max(0.01f, data.MaxRpm) : 1f;
            float rpm01 = Mathf.Clamp01(car.rpm / maxRpm);
            float targetOrtho = Mathf.Lerp(PlayOrthoRpmLow, PlayOrthoRpmHigh, rpm01);
            targetOrtho += PlayOrthoDriftBonus * car.DriftBlend;
            targetOrtho += PlayOrthoBoostBonus * car.BoostBlend;
            if (_nitroIntensity > 0.001f) targetOrtho += NitroOrthoBonus * _nitroIntensity;
            targetOrtho = Mathf.Clamp(targetOrtho, PlayOrthoMin, PlayOrthoMax);
            _orthoSize = Mathf.Lerp(_orthoSize, targetOrtho, 1f - Mathf.Exp(-OrthoSmoothRate * dt));

            float lookFactor = LookAheadFactor + NitroLookAheadBonus * _nitroIntensity;
            float lookMax = LookAheadMax + NitroLookAheadMax * _nitroIntensity;
            Vector2 desiredLook = Vector2.ClampMagnitude(car.velocity * lookFactor, lookMax);
            _lookAhead = Vector2.Lerp(_lookAhead, desiredLook, 1f - Mathf.Exp(-LookAheadSmoothRate * dt));
            Vector2 next = Vector2.Lerp(baseXy, carPosition + _lookAhead, 1f - Mathf.Exp(-FollowSmoothRate * dt));
            _basePosition = new Vector3(next.x, next.y, CameraZ);
        }

        // --- Additive shake & kick impulses (real-time so hit-stop still rumbles)
        _trauma = Mathf.Max(0f, _trauma - TraumaDecayPerSecond * udt);
        _shakeTime += udt * ShakeTimeRate;

        float shake = _trauma * _trauma * JuiceSettings.EffectiveShakeScale;
        Vector2 shakeOffset = Vector2.zero;
        float shakeRoll = 0f;
        if (shake > 0.0001f)
        {
            float nx = Mathf.PerlinNoise(_shakeTime, 0.37f) * 2f - 1f;
            float ny = Mathf.PerlinNoise(0.71f, _shakeTime) * 2f - 1f;
            float nr = Mathf.PerlinNoise(_shakeTime + 13.1f, _shakeTime * 0.5f + 4.7f) * 2f - 1f;
            shakeOffset = new Vector2(nx, ny) * (MaxShakeOffset * shake);
            shakeRoll = nr * MaxShakeRoll * shake;
        }

        // Nitro rumble rides on top of the shake budget and obeys the same gates.
        float nitro = _nitroIntensity * JuiceSettings.EffectiveShakeScale;
        Vector2 nitroOffset = Vector2.zero;
        float nitroRoll = 0f;
        if (nitro > 0.0001f)
        {
            float nt = Time.unscaledTime * NitroRumbleRate;
            float nx = Mathf.PerlinNoise(nt, 11.3f) * 2f - 1f;
            float ny = Mathf.PerlinNoise(23.7f, nt) * 2f - 1f;
            float nr = Mathf.PerlinNoise(nt + 5.1f, nt * 0.6f + 8.3f) * 2f - 1f;
            nitroOffset = new Vector2(nx, ny) * (NitroRumbleOffset * nitro);
            nitroRoll = nr * NitroRumbleRoll * nitro;
        }

        float kickT = 1f - Mathf.Exp(-KickDecayRate * udt);
        _kickOffset = Vector2.Lerp(_kickOffset, Vector2.zero, kickT);
        _kickRoll = Mathf.Lerp(_kickRoll, 0f, kickT);
        _kickZoom = Mathf.Lerp(_kickZoom, 0f, kickT);

        float impulseScale = JuiceSettings.EffectiveShakeScale;
        Vector2 totalOffset = shakeOffset + nitroOffset + _kickOffset * impulseScale;
        float totalRoll = shakeRoll + nitroRoll + _kickRoll * impulseScale;

        float ortho = _orthoSize;
        if (GameManager.gameState != GameState.Menu)
        {
            ortho = Mathf.Clamp(_orthoSize + _kickZoom * impulseScale, ZoomKickMin, ZoomKickMax);
        }
        // Start farther down the road while keeping the player in view.
        // Blend to the normal camera in scaled gameplay time (pause/hit-stop
        // does not consume the reveal). Camera depth remains unchanged.
        float introWeight = 0f;
        if (_introActive)
        {
            float progress = Mathf.Clamp01((_introElapsed - pursuitIntroHold) / Mathf.Max(0.1f, pursuitIntroReturn));
            introWeight = 1f - Mathf.SmoothStep(0f, 1f, progress);
            _introElapsed += dt;
            if (progress >= 1f) _introActive = false;
        }
        Vector2 framedPosition = (Vector2)_basePosition - Vector2.up * (IntroBackOffset * introWeight);
        float introOrtho = Mathf.Max(ortho, pursuitIntroOrtho);
        ortho = Mathf.Lerp(ortho, introOrtho, introWeight);
        mainCamera.orthographicSize = ortho;
        mainCamera.transform.position = new Vector3(framedPosition.x + totalOffset.x, framedPosition.y + totalOffset.y, CameraZ);
        mainCamera.transform.rotation = _baseRotation * Quaternion.Euler(0f, 0f, totalRoll);

        if (PoliceSiren != null)
        {
            Vector3 sirenPos = PoliceSiren.position;
            PoliceSiren.position = new Vector3(mainCamera.transform.position.x, mainCamera.transform.position.y - mainCamera.orthographicSize - 1f * car.rpm * 10f, sirenPos.z);
        }
    }

    /// <summary>Re-centres follow smoothing (and optionally snaps to the car) after teleports or state changes.</summary>
    public void ResetSmoothing(bool snap)
    {
        if (snap && Car.instance != null)
        {
            Vector3 carPos = Car.instance.transform.position;
            _basePosition = new Vector3(carPos.x, carPos.y, CameraZ);
        }
        else
        {
            _basePosition.z = CameraZ;
        }
        _lookAhead = Vector2.zero;
        _initialized = true;
    }

    private float IntroBackOffset => Mathf.Min(Mathf.Max(0f, pursuitIntroBackOffset),
        Mathf.Max(9f, pursuitIntroOrtho) * IntroMaxBackFraction);

    private void BeginPursuitIntro()
    {
        _introElapsed = 0f;
        _introActive = !JuiceSettings.ReduceMotion && pursuitIntroBackOffset > 0f;
        _orthoSize = PlayOrthoRpmLow;
        if (mainCamera == null || !_introActive) return;
        mainCamera.transform.position = _basePosition - Vector3.up * IntroBackOffset;
        mainCamera.orthographicSize = Mathf.Max(_orthoSize, pursuitIntroOrtho);
    }

    private void ClearImpulses()
    {
        _trauma = 0f;
        _kickOffset = Vector2.zero;
        _kickRoll = 0f;
        _kickZoom = 0f;
    }

    /// <summary>Target nitro-rush camera intensity (0 = normal, 1 = full rush zoom/look-ahead/rumble).</summary>
    public void SetNitroRush(float target)
    {
        _nitroTarget = Mathf.Clamp01(target);
    }

    public float NitroIntensity => _nitroIntensity;

    private void ResetNitro()
    {
        _nitroTarget = 0f;
        _nitroIntensity = 0f;
    }

    /// <summary>Adds trauma (squared for shake) and an optional immediate zoom punch.</summary>
    public void AddTrauma(float amount, float zoomPunch = 0f)
    {
        if (amount > 0f) _trauma = Mathf.Clamp01(_trauma + amount);
        if (zoomPunch != 0f) _kickZoom = Mathf.Clamp(_kickZoom + zoomPunch, -MaxKickZoom, MaxKickZoom);
    }

    /// <summary>Adds a directional kick (world-space offset, roll in degrees, zoom punch).</summary>
    public void AddKick(Vector2 offset, float roll = 0f, float zoom = 0f)
    {
        _kickOffset = Vector2.ClampMagnitude(_kickOffset + offset, MaxKickOffset);
        _kickRoll = Mathf.Clamp(_kickRoll + roll, -MaxKickRoll, MaxKickRoll);
        if (zoom != 0f) _kickZoom = Mathf.Clamp(_kickZoom + zoom, -MaxKickZoom, MaxKickZoom);
    }

    /// <summary>Legacy noise API used by older gameplay scripts; mapped onto trauma.</summary>
    public void AddNoise(float size, float power, float time)
    {
        AddTrauma(Mathf.Clamp01(size * 0.9f + time * 1.4f + power * 0.006f));
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
            mainCamera = null;
        }
        GameManager.OnDeleteGameStateController(this);
    }

    private void SwitchCamera(int newCamIndex)
    {
        // Single camera rig in this scene; kept so the custom inspector buttons still resolve.
        selectedCameraIndex = Mathf.Max(0, newCamIndex);
    }

    #region IGameStateController
    public void OnInitializeAction(GameState previousState)
    {
    }

    public void OnMenuAction(GameState previousState)
    {
        enabled = true;
        _introActive = false;
        ClearImpulses();
        ResetNitro();
        ResetSmoothing(true);
    }

    public void OnPlayAction(GameState previousState)
    {
        if (previousState == GameState.Menu || previousState == GameState.Initialize)
        {
            ClearImpulses();
            ResetSmoothing(true);
            BeginPursuitIntro();
        }
        else
        {
            _introActive = false;
            ResetSmoothing(false);
        }
        ResetNitro();
    }

    public void OnWaitForLoseAction(GameState previousState)
    {
        _introActive = false;
        // Keep the crash shake alive through the slow-motion wait panel.
        ResetNitro();
        ResetSmoothing(false);
    }

    public void OnShowAdAction(GameState previousState)
    {
        _introActive = false;
        ClearImpulses();
        ResetNitro();
        ResetSmoothing(false);
    }

    public void OnContnueAction(GameState previousState)
    {
        _introActive = false;
        ResetNitro();
        ResetSmoothing(false);
    }

    public void OnFinishAction(GameState previousState)
    {
        _introActive = false;
        ClearImpulses();
        ResetNitro();
    }

    public void OnRestartAction(GameState previousState)
    {
        _introActive = false;
        ClearImpulses();
        ResetNitro();
        ResetSmoothing(true);
    }
    #endregion

    #region Editor
#if UNITY_EDITOR
    [CustomEditor(typeof(CameraManager))]
    public class CameraManagerEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();
            if (!Application.isEditor) return;
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+", GUILayout.MaxWidth(20)))
            {
                CameraManager.instance.SwitchCamera(CameraManager.instance.selectedCameraIndex + 1);
            }
            if (GUILayout.Button("-", GUILayout.MaxWidth(20)))
            {
                CameraManager.instance.SwitchCamera(CameraManager.instance.selectedCameraIndex - 1);
            }
            EditorGUILayout.EndHorizontal();
        }
    }

    private void OnDrawGizmos()
    {
        if (!Application.isEditor) return;
        // Scene keeps its original gizmo hooks; camera framing is driven at runtime.
    }
#endif
    #endregion
}
