using System;
using UnityEngine;

/// <summary>
/// Drives the escalating police pursuit: distance phases, the short nitro
/// autopilot rush on every phase-up, pothole pressure and chaser cadence.
/// Attached per scene by JuiceBootstrap after ScoreManager.
/// </summary>
public class PursuitDirector : MonoBehaviour, IGameStateController
{
    public static PursuitDirector instance { get; private set; }

    // --- Tuning constants -------------------------------------------------
    public const int MaxPhase = 8;
    public const int PotholePhase = 2;
    public const float RushDuration = 3f;
    public const float RushDecaySeconds = 0.75f;
    public const float RushSpeedMultiplier = 1.75f;

    private const float PotholeWindow = 5f;
    private const float PressurePerPothole = 0.42f;
    private const float PressureDecayPerSecond = 0.16f;
    private const float ChaserSyncInterval = 1f;
    private const int MaxChasers = 3;

    private static readonly float[] PhaseThresholds =
    {
        0f, 360f, 900f, 1600f, 2450f, 3350f, 4250f, 5200f
    };

    private static readonly string[] PhaseNames =
    {
        "WARM-UP",
        "HEAT",
        "PURSUIT",
        "LOCKDOWN",
        "MANHUNT",
        "CRACKDOWN",
        "DRAGNET",
        "FINAL SWEEP"
    };

    // --- Live state -------------------------------------------------------
    private bool _active;
    private int _phaseIndex;
    private float _rushTimer;
    private bool _rushHandoffPending;
    private float _interceptTimer;
    private float _potholeWindowTimer;
    private int _potholeHits;
    private float _pressure;
    private float _chaserSyncTimer;
    private bool _catchLocked;

    public int Phase => _phaseIndex + 1;
    public int PhaseIndex => _phaseIndex;
    public bool IsRushActive => _rushTimer > 0f || _rushHandoffPending;
    public bool IsWaitingForStraight => _rushHandoffPending && _rushTimer <= 0f;
    public bool IsPhaseAutopilot => IsRushActive || (Car.instance != null && Car.instance.IsPhaseAutopilot);
    public int PotholeHeatCount => _potholeHits;
    public float Pressure => _pressure;
    public bool InterceptActive => _active && _interceptTimer > 0f && !IsPhaseAutopilot && !_catchLocked;

    public event Action<int, int> PhaseChanged;
    public event Action<Vector2> PotholeHit;

    // =======================================================================
    //  Static phase helpers (shared with HUD and tests)
    // =======================================================================
    public static int PhaseForDistance(float meters)
    {
        int phase = 1;
        for (int i = 1; i < PhaseThresholds.Length; i++)
        {
            if (meters >= PhaseThresholds[i]) phase = i + 1;
            else break;
        }
        return phase;
    }

    public static int PhaseBonusFor(int phase)
    {
        phase = Mathf.Clamp(phase, 1, MaxPhase);
        return 100 + (phase - 1) * 100;
    }

    public static string PhaseName(int phase)
    {
        int index = Mathf.Clamp(phase, 1, MaxPhase) - 1;
        return PhaseNames[index];
    }

    /// <summary>Fraction of the way from this phase's threshold to the next.</summary>
    public static float PhaseProgress(float meters)
    {
        if (meters >= PhaseThresholds[PhaseThresholds.Length - 1]) return 1f;
        for (int i = 0; i < PhaseThresholds.Length - 1; i++)
        {
            if (meters < PhaseThresholds[i + 1])
            {
                float span = Mathf.Max(0.01f, PhaseThresholds[i + 1] - PhaseThresholds[i]);
                return Mathf.Clamp01((meters - PhaseThresholds[i]) / span);
            }
        }
        return 1f;
    }

    public static int DesiredChasers(int phase)
    {
        // The chase is part of the opening fantasy, even though potholes
        // remain locked until phase 2. Add one more police car in later heat.
        return Mathf.Clamp(phase >= 5 ? 3 : 2, 1, MaxChasers);
    }

    // =======================================================================
    //  Lifecycle
    // =======================================================================
    private void Awake()
    {
        if (instance == null) instance = this;
        else
        {
            Destroy(this);
            return;
        }
        GameManager.OnInitializeGameStateController(this);
    }

    private void Start()
    {
        if (GameManager.gameState == GameState.Play && !_active)
            BeginFreshRun();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        GameManager.OnDeleteGameStateController(this);
    }

    private void Update()
    {
        if (!_active || GameManager.gameState != GameState.Play) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Car car = Car.instance;
        if (car == null || !car.isEngineOn) return;

        ScoreManager score = ScoreManager.instance;
        if (score != null && !score.RunFinished)
        {
            int target = PhaseForDistance(score.DistanceMeters);
            while (_phaseIndex + 1 < target && _phaseIndex + 1 < MaxPhase)
                AdvancePhase(car, score);
        }

        if (_rushTimer > 0f) _rushTimer = Mathf.Max(0f, _rushTimer - dt);
        // Keep protection and phase presentation active until the Car physics
        // controller confirms the straight-road handoff.
        if (_rushHandoffPending && _rushTimer <= 0f && !car.IsPhaseAutopilot)
        {
            _rushHandoffPending = false;
            EndRush(car);
        }
        if (!_rushHandoffPending)
            _interceptTimer = Mathf.Max(0f, _interceptTimer - dt);

        if (_potholeWindowTimer > 0f)
        {
            _potholeWindowTimer -= dt;
            if (_potholeWindowTimer <= 0f)
            {
                _potholeWindowTimer = 0f;
                _potholeHits = 0;
            }
        }

        if (_pressure > 0f)
        {
            _pressure = Mathf.Max(0f, _pressure - PressureDecayPerSecond * dt);
            if (PoliceCenter.instance != null)
                PoliceCenter.instance.SetPursuitPressure(_pressure);
        }

        if (!IsRushActive)
        {
            _chaserSyncTimer -= dt;
            if (_chaserSyncTimer <= 0f)
            {
                _chaserSyncTimer = ChaserSyncInterval;
                SyncChasers(car);
            }
        }
    }

    // =======================================================================
    //  Phase-up nitro rush
    // =======================================================================
    private void AdvancePhase(Car car, ScoreManager score)
    {
        _phaseIndex = Mathf.Clamp(_phaseIndex + 1, 0, MaxPhase - 1);
        int phase = _phaseIndex + 1;
        int bonus = PhaseBonusFor(phase);

        if (score != null) score.NotifyPhaseUp(phase, bonus);
        PhaseChanged?.Invoke(phase, bonus);

        if (car == null) return;
        float baseSpeed = Mathf.Max(0.01f, car.BaseMaxSpeed);
        float rushSpeed = baseSpeed * RushSpeedMultiplier;

        RoadCreator road = RoadCreator.instance;
        if (road != null)
        {
            float carArc = road.CarArcValid ? road.CarArc : road.TrackArc(car.transform.position, 0f, 0f);
            road.ClearHazardsAhead(carArc - 1f, rushSpeed * RushDuration + 24f);
        }

        // The level-up is a clean escape reward. No old interception is
        // allowed to surprise the player just as control returns.
        _interceptTimer = 0f;
        _potholeHits = 0;
        _potholeWindowTimer = 0f;
        PushPressure(0f);
        car.BeginPhaseAutopilot(rushSpeed, RushDuration);
        _rushTimer = RushDuration;
        _rushHandoffPending = true;
        _chaserSyncTimer = 0f;

        if (JuiceFx.instance != null) JuiceFx.instance.PhaseRush(car.transform.position);
        Sfx.PlayPhaseUp();
        Sfx.PlayNitro();
        if (CameraManager.instance != null)
        {
            CameraManager.instance.SetNitroRush(1f);
            CameraManager.instance.AddTrauma(0.28f, 0.12f);
        }
        JuiceSettings.HapticLight();
    }

    private void EndRush(Car car)
    {
        _rushTimer = 0f;
        _rushHandoffPending = false;
        if (CameraManager.instance != null) CameraManager.instance.SetNitroRush(0f);
        if (car == null) car = Car.instance;
        if (car != null) car.EndPhaseAutopilot(RushDecaySeconds);
        _chaserSyncTimer = ChaserSyncInterval;
        if (_active && GameManager.gameState == GameState.Play && car != null && car.isEngineOn)
            SyncChasers(car);
    }

    /// <summary>Stops any active rush immediately without touching the phase.</summary>
    private void CancelRushOnly()
    {
        _rushTimer = 0f;
        _rushHandoffPending = false;
        if (CameraManager.instance != null) CameraManager.instance.SetNitroRush(0f);
        Car car = Car.instance;
        if (car != null) car.CancelPhaseRush();
    }

    // =======================================================================
    //  Pothole heat & police pressure
    // =======================================================================
    /// <summary>
    /// Registers a pothole hit. Pursuit escalates; an actual police
    /// collision is required for capture.
    /// </summary>
    public void NotifyPotholeHit(Vector2 hitPoint, Vector2 carPos)
    {
        if (!_active || GameManager.gameState != GameState.Play) return;
        Car car = Car.instance;
        ScoreManager score = ScoreManager.instance;
        if (car == null || score == null || !car.isEngineOn || score.RunFinished) return;
        if (_catchLocked || _rushTimer > 0f || car.IsPhaseAutopilot) return;

        if (_potholeWindowTimer <= 0f) _potholeHits = 0;

        _potholeHits++;
        _potholeWindowTimer = PotholeWindow;
        _pressure = Mathf.Clamp01(_pressure + PressurePerPothole);
        if (PoliceCenter.instance != null)
            PoliceCenter.instance.OnPotholePressure(_pressure, carPos);

        // A mistake authorizes a real intercept. A second pothole raises
        // the threat, but only physical police contact can end the run.
        _interceptTimer = Mathf.Max(_interceptTimer, _potholeHits >= 2 ? 8f : 4.5f);
        if (_potholeHits >= 2)
        {
            _potholeHits = 0;
            _potholeWindowTimer = 0f;
            PushPressure(1f);
        }

        PotholeHit?.Invoke(hitPoint);
    }

    /// <summary>Traffic/road-blocker contact creates chase pressure, but
    /// does not count as a pothole in the escalating heat window.</summary>
    public void NotifyObstacleImpact()
    {
        if (!_active || GameManager.gameState != GameState.Play || _catchLocked || IsPhaseAutopilot) return;
        PushPressure(_pressure + 0.5f);
        _interceptTimer = Mathf.Max(_interceptTimer, 5f);
    }

    public bool TryPoliceContact(Car car, Vector2 hitPoint)
    {
        if (!InterceptActive || GameManager.gameState != GameState.Play ||
            car == null || car != Car.instance || !car.isEngineOn || car.IsPhaseAutopilot) return false;
        _catchLocked = true;
        car.CatchByPolice(hitPoint);
        return true;
    }

    private void PushPressure(float value)
    {
        _pressure = Mathf.Clamp01(value);
        if (PoliceCenter.instance != null)
            PoliceCenter.instance.SetPursuitPressure(_pressure);
    }

    private void SyncChasers(Car car)
    {
        if (car == null || PoliceCenter.instance == null) return;
        PoliceCenter.instance.EnsureChasers(car, DesiredChasers(Phase));
    }

    // =======================================================================
    //  Run resets
    // =======================================================================
    private void ResetTransientState()
    {
        _potholeWindowTimer = 0f;
        _potholeHits = 0;
        _interceptTimer = 0f;
        _catchLocked = false;
        _chaserSyncTimer = 0f;
        PushPressure(0f);
    }

    private void BeginFreshRun()
    {
        CancelRushOnly();
        _active = true;
        // Fresh runs always begin at phase 1; Continue keeps the current phase.
        _phaseIndex = 0;
        ResetTransientState();
        if (PoliceCenter.instance != null) PoliceCenter.instance.ClearAll();
        if (CameraManager.instance != null) CameraManager.instance.SetNitroRush(0f);
        SyncChasers(Car.instance);
    }

    private void FullReset()
    {
        _active = false;
        _rushTimer = 0f;
        _phaseIndex = 0;
        CancelRushOnly();
        ResetTransientState();
        if (PoliceCenter.instance != null) PoliceCenter.instance.ClearAll();
        if (CameraManager.instance != null) CameraManager.instance.SetNitroRush(0f);
    }

    public void OnInitializeAction(GameState previousState) { }

    public void OnMenuAction(GameState previousState)
    {
        FullReset();
    }

    public void OnPlayAction(GameState previousState)
    {
        if (previousState == GameState.Contnue)
        {
            CancelRushOnly();
            _active = true;
            ResetTransientState();
            Car car = Car.instance;
            if (CameraManager.instance != null) CameraManager.instance.SetNitroRush(0f);
            SyncChasers(car);
            return;
        }
        BeginFreshRun();
    }

    public void OnWaitForLoseAction(GameState previousState)
    {
        _active = false;
        CancelRushOnly();
        ResetTransientState();
    }

    public void OnShowAdAction(GameState previousState)
    {
        _active = false;
        CancelRushOnly();
        ResetTransientState();
    }

    public void OnContnueAction(GameState previousState)
    {
        CancelRushOnly();
        ResetTransientState();
    }

    public void OnFinishAction(GameState previousState)
    {
        _active = false;
        CancelRushOnly();
        ResetTransientState();
        if (PoliceCenter.instance != null) PoliceCenter.instance.ClearAll();
    }

    public void OnRestartAction(GameState previousState)
    {
        FullReset();
    }
}
