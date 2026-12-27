using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

[Serializable]
public class RunSummary
{
    public int score;
    public int distanceMeters;
    public int maxCombo;
    public int bestDrift;
    public int durationSeconds;
    public string carName;
    public int carIndex;
    public int rank;
    public bool isNewBest;
    public bool isTop10;
    public bool continued;
    public int entryIndex = -1;
}

/// <summary>
/// Owns the run's score: live drift charging, chain multiplier, bank window,
/// distance points, near-miss and refuel bonuses, and the final leaderboard submit.
/// Attached per scene by JuiceBootstrap.
/// </summary>
public class ScoreManager : MonoBehaviour, IGameStateController
{
    public static ScoreManager instance { get; private set; }

    // --- Tuning constants -------------------------------------------------
    private const float BankWindow = 2.35f;              // time to bank after leaving a drift
    private const float ChainHoldWindow = 3.0f;          // time to start the next drift before combo resets
    private const float MaxMultiplier = 4f;
    private const float MultiplierStep = 0.5f;           // x1.0, x1.5, x2.0 ... capped at x4.0
    private const float BaseDriftScorePerSecond = 78f;
    private const float MinDriftSpeed = 1.6f;
    private const float MinBankPoints = 8f;
    private const float DistanceScorePerMeter = 1.25f;
    private const float MetersPerUnit = 4f;
    private const float MaxTeleportStep = 5f;
    private const int NearMissBonus = 80;
    private const int RefuelBonus = 100;
    private const float EdgeDriftRateFactor = 1.6f;
    private const int EdgeDriftBankBonus = 120;
    private const float NearMissEnterDistance = 1.15f;
    private const float NearMissExitDistance = 1.9f;
    private const float NearMissMinSpeed = 3.5f;
    private const float DriftSparkInterval = 0.065f;

    // --- Live state -------------------------------------------------------
    private bool _runActive;
    private bool _runFinished;
    private bool _continued;
    private int _bankedScore;
    private int _combo;
    private float _pendingDrift;
    private float _bankTimer;
    private float _chainTimer;
    private bool _driftActive;
    private float _distanceMeters;
    private float _runDuration;
    private float _distanceScoreAccumulator;
    private int _maxCombo;
    private int _bestDrift;
    private float _sparkTimer;
    private bool _edgeDriftUsed;

    private Vector2 _lastCarPosition;
    private bool _hasLastCarPosition;

    private readonly Dictionary<RoadBlocker, float> _armedNearMissDot = new Dictionary<RoadBlocker, float>();
    private Collider2D _cachedPlayerCollider;
    private Car _cachedColliderCar;

    public RunSummary LastSummary { get; private set; }
    public bool RunActive => _runActive;
    public bool RunFinished => _runFinished;
    public int RunScore => _bankedScore;
    public int DisplayScore => _bankedScore + Mathf.FloorToInt(_pendingDrift);
    public int PendingPoints => Mathf.FloorToInt(_pendingDrift);
    public float PendingDrift => _pendingDrift;
    public int Combo => _combo;
    public float Multiplier => Mathf.Min(MaxMultiplier, 1f + MultiplierStep * _combo);
    public bool DriftActive => _driftActive;
    public float BankFill => _pendingDrift >= MinBankPoints ? Mathf.Clamp01(_bankTimer / BankWindow) : 0f;
    public float ChainFill => Mathf.Clamp01(_chainTimer / ChainHoldWindow);
    public float DistanceMeters => _distanceMeters;
    public float RunDuration => _runDuration;
    public int MaxCombo => _maxCombo;
    public int BestDrift => _bestDrift;
    public int BankWindowMs => Mathf.RoundToInt(BankWindow * 1000f);
    public int Phase => PursuitDirector.PhaseForDistance(DistanceMeters);

    // --- Discrete events for presentation ---------------------------------
    public event Action<int, int> DriftBanked;      // points banked, combo count after bank
    public event Action<int> DriftBroken;           // pending points lost
    public event Action<int> NearMiss;              // bonus points
    public event Action<int> Refueled;              // bonus points
    public event Action<int> EdgeDriftBanked;       // edge-drift bonus points
    public event Action<RunSummary> RunCompleted;

    // --- State machine hooks ---------------------------------------------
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
        // Boot happens after GameManager.Awake, so sync if the scene somehow starts mid-run.
        if (GameManager.gameState == GameState.Play && !_runActive) BeginRun();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        GameManager.OnDeleteGameStateController(this);
    }

    public void OnInitializeAction(GameState previousState) { }

    public void OnMenuAction(GameState previousState) { }

    public void OnPlayAction(GameState previousState)
    {
        if (_runFinished) return;
        if (previousState == GameState.Contnue && _runActive)
        {
            _hasLastCarPosition = false;
            _driftActive = false;
            _bankTimer = 0f;
            _edgeDriftUsed = false;
            ClearNearMissTracking();
            return;
        }
        BeginRun();
    }

    public void OnWaitForLoseAction(GameState previousState)
    {
        if (!_runActive || _runFinished) return;
        ClearNearMissTracking();
        int hadCombo = _combo;
        int lost = Mathf.FloorToInt(_pendingDrift);
        _pendingDrift = 0f;
        _bankTimer = 0f;
        _chainTimer = 0f;
        _combo = 0;
        _driftActive = false;
        _hasLastCarPosition = false;
        _edgeDriftUsed = false;
        if (lost > 0 || hadCombo > 0) DriftBroken?.Invoke(lost);
    }

    public void OnShowAdAction(GameState previousState)
    {
        ClearNearMissTracking();
        _driftActive = false;
        _hasLastCarPosition = false;
        _edgeDriftUsed = false;
    }

    public void OnContnueAction(GameState previousState)
    {
        _continued = true;
        _pendingDrift = 0f;
        _bankTimer = 0f;
        _combo = 0;
        _driftActive = false;
        _hasLastCarPosition = false;
        _edgeDriftUsed = false;
        ClearNearMissTracking();
    }

    public void OnFinishAction(GameState previousState)
    {
        FinishRun();
    }

    public void OnRestartAction(GameState previousState) { }

    // --- Frame update -----------------------------------------------------
    private void Update()
    {
        if (!_runActive || _runFinished) return;
        if (GameManager.gameState != GameState.Play) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return; // hit-stop or pause

        Car car = Car.instance;
        if (car == null || !car.isEngineOn) return;

        _runDuration += dt;
        UpdateDistanceAndScore(car, dt);
        UpdateDrift(car, dt);
        UpdateNearMiss(car);
    }

    private void BeginRun()
    {
        _runActive = true;
        _runFinished = false;
        _continued = false;
        _bankedScore = 0;
        _combo = 0;
        _pendingDrift = 0f;
        _bankTimer = 0f;
        _chainTimer = 0f;
        _driftActive = false;
        _distanceMeters = 0f;
        _runDuration = 0f;
        _distanceScoreAccumulator = 0f;
        _maxCombo = 0;
        _bestDrift = 0;
        _sparkTimer = 0f;
        _hasLastCarPosition = false;
        _edgeDriftUsed = false;
        LastSummary = null;
        ClearNearMissTracking();
        if (Car.instance != null)
        {
            _lastCarPosition = Car.instance.transform.position;
            _hasLastCarPosition = true;
        }
    }

    private void UpdateDistanceAndScore(Car car, float dt)
    {
        Vector2 pos = car.transform.position;
        if (_hasLastCarPosition)
        {
            float step = Vector2.Distance(pos, _lastCarPosition);
            if (step < MaxTeleportStep)
            {
                float meters = step * MetersPerUnit;
                _distanceMeters += meters;
                _distanceScoreAccumulator += meters * DistanceScorePerMeter;
                if (_distanceScoreAccumulator >= 1f)
                {
                    int whole = Mathf.FloorToInt(_distanceScoreAccumulator);
                    _distanceScoreAccumulator -= whole;
                    _bankedScore += whole;
                }
            }
        }
        _lastCarPosition = pos;
        _hasLastCarPosition = true;
    }

    private void UpdateDrift(Car car, float dt)
    {
        bool canDrift = car.drifting && car.isEngineOn && car.movementSpeed >= MinDriftSpeed;
        if (canDrift)
        {
            _driftActive = true;
            _chainTimer = ChainHoldWindow;
            _bankTimer = BankWindow;

            float angle = Vector2.Angle(car.transform.up, car.velocity);
            float angleFactor = Mathf.Clamp01(Mathf.InverseLerp(18f, 55f, angle));
            float maxSpeed = car.GetCarData() != null ? Mathf.Max(1f, car.GetCarData().MovementMaxSpeed) : 8f;
            float speedFactor = Mathf.Clamp01(car.movementSpeed / maxSpeed);
            bool edge = car.EdgeDrifting;
            if (edge) _edgeDriftUsed = true;
            float boostFactor = car.boosting ? 1.2f : 1f;
            float rate = BaseDriftScorePerSecond
                         * (0.65f + 0.55f * angleFactor)
                         * (0.75f + 0.35f * speedFactor)
                         * boostFactor
                         * (edge ? EdgeDriftRateFactor : 1f)
                         * Multiplier;
            _pendingDrift += rate * dt;

            _sparkTimer -= dt;
            if (_sparkTimer <= 0f)
            {
                _sparkTimer = DriftSparkInterval;
                EmitDriftSparks(car);
            }
        }
        else if (_driftActive)
        {
            _driftActive = false;
            if (_pendingDrift < MinBankPoints)
            {
                _pendingDrift = 0f;
                _bankTimer = 0f;
                _edgeDriftUsed = false;
            }
        }

        if (!_driftActive && _pendingDrift >= MinBankPoints)
        {
            _bankTimer -= dt;
            if (_bankTimer <= 0f) BankDrift(car);
        }
        else if (!_driftActive && _pendingDrift < MinBankPoints && _chainTimer > 0f)
        {
            _chainTimer -= dt;
            if (_chainTimer <= 0f)
            {
                _combo = 0;
                _chainTimer = 0f;
                _edgeDriftUsed = false;
            }
        }
    }

    private void BankDrift(Car car)
    {
        int points = Mathf.RoundToInt(_pendingDrift);
        bool edge = _edgeDriftUsed;
        _edgeDriftUsed = false;
        _pendingDrift = 0f;
        _bankTimer = 0f;
        _chainTimer = ChainHoldWindow;
        if (points <= 0 || points < MinBankPoints) return;

        int bonus = edge ? EdgeDriftBankBonus : 0;
        int total = points + bonus;
        _bankedScore += total;
        _combo++;
        if (_combo > _maxCombo) _maxCombo = _combo;
        if (total > _bestDrift) _bestDrift = total;

        DriftBanked?.Invoke(total, _combo);
        if (edge)
        {
            EdgeDriftBanked?.Invoke(bonus);
            Sfx.PlayEdgeBonus();
        }
        else
        {
            Sfx.PlayBank(_combo);
        }
        JuiceSettings.HapticLight();
        Vector3 carPos = car != null ? car.transform.position : Vector3.zero;
        if (JuiceFx.instance != null)
        {
            JuiceFx.instance.ScoreBank(carPos, edge ? JuiceFx.Cyan : JuiceFx.Gold, _combo);
        }
        if (CameraManager.instance != null)
        {
            float trauma = Mathf.Min(0.22f + _combo * 0.035f, 0.48f);
            float zoom = 0.12f + Mathf.Min(_combo, 6) * 0.025f;
            if (edge)
            {
                trauma = Mathf.Min(trauma + 0.2f, 0.7f);
                zoom += 0.08f;
            }
            CameraManager.instance.AddTrauma(trauma, zoom);
        }
    }

    /// <summary>Adds the phase-up bonus to the banked score.</summary>
    public void NotifyPhaseUp(int phase, int bonus)
    {
        if (!_runActive || _runFinished) return;
        if (bonus <= 0) return;
        _bankedScore += bonus;
    }

    private void EmitDriftSparks(Car car)
    {
        if (JuiceFx.instance == null) return;
        float side = UnityEngine.Random.value < 0.5f ? -0.55f : 0.55f;
        Vector3 local = new Vector3(side, -0.7f, 0f);
        Vector2 world = car.transform.TransformPoint(local);
        Color color = car.boosting ? JuiceFx.Cyan : JuiceFx.Amber;
        JuiceFx.instance.DriftSparks(world, car.velocity, color, 2);
    }

    /// <summary>Called by Car when a road blocker damages rpm. Breaks the drift chain.</summary>
    public void NotifyObstacleHit(Vector2 hitPoint, bool fatal)
    {
        if (!_runActive || _runFinished) return;
        ClearNearMissTracking();
        int hadCombo = _combo;
        int lost = Mathf.FloorToInt(_pendingDrift);
        _pendingDrift = 0f;
        _bankTimer = 0f;
        _chainTimer = 0f;
        _combo = 0;
        _driftActive = false;
        _edgeDriftUsed = false;
        if (lost > 0 || hadCombo > 0) DriftBroken?.Invoke(lost);
    }

    /// <summary>Called by Car on fatal crash or fuel loss.</summary>
    public void NotifyCrash()
    {
        if (!_runActive || _runFinished) return;
        ClearNearMissTracking();
        int hadCombo = _combo;
        int lost = Mathf.FloorToInt(_pendingDrift);
        _pendingDrift = 0f;
        _bankTimer = 0f;
        _chainTimer = 0f;
        _combo = 0;
        _driftActive = false;
        _hasLastCarPosition = false;
        _edgeDriftUsed = false;
        if (lost > 0 || hadCombo > 0) DriftBroken?.Invoke(lost);
    }

    /// <summary>Called by Car when the tank is topped up at a station.</summary>
    public void NotifyRefuel()
    {
        if (!_runActive || _runFinished) return;
        _bankedScore += RefuelBonus;
        Refueled?.Invoke(RefuelBonus);
        Sfx.PlayRefuel();
        JuiceSettings.HapticLight();
        if (CameraManager.instance != null) CameraManager.instance.AddTrauma(0.16f, 0.1f);
    }

    // --- Near miss --------------------------------------------------------
    private void ClearNearMissTracking()
    {
        _armedNearMissDot.Clear();
    }

    private Collider2D GetPlayerCollider(Car car)
    {
        if (_cachedColliderCar != car)
        {
            _cachedColliderCar = car;
            _cachedPlayerCollider = car.BodyCollider;
        }
        if (_cachedPlayerCollider == null) _cachedPlayerCollider = car.BodyCollider;
        return _cachedPlayerCollider;
    }

    private void UpdateNearMiss(Car car)
    {
        IReadOnlyList<RoadBlocker> blockers = RoadBlocker.Active;
        if (blockers == null || blockers.Count == 0)
        {
            if (_armedNearMissDot.Count > 0) _armedNearMissDot.Clear();
            return;
        }

        Collider2D playerCollider = GetPlayerCollider(car);
        if (playerCollider == null) return;
        Vector2 carPos = car.transform.position;
        Vector2 vel = car.velocity;
        float speed = vel.magnitude;

        // Remove entries for blockers that were destroyed/disabled.
        if (_armedNearMissDot.Count > 0)
        {
            _nearMissScratch.Clear();
            foreach (KeyValuePair<RoadBlocker, float> pair in _armedNearMissDot) _nearMissScratch.Add(pair.Key);
            for (int i = 0; i < _nearMissScratch.Count; i++)
            {
                RoadBlocker key = _nearMissScratch[i];
                bool found = false;
                if (key != null)
                {
                    for (int j = 0; j < blockers.Count; j++)
                    {
                        if (ReferenceEquals(blockers[j], key)) { found = true; break; }
                    }
                }
                if (!found) _armedNearMissDot.Remove(key);
            }
        }

        for (int i = 0; i < blockers.Count; i++)
        {
            RoadBlocker blocker = blockers[i];
            if (blocker == null) continue;
            Collider2D blockerCollider = blocker.BlockerCollider;
            if (blockerCollider == null || blockerCollider == playerCollider) continue;

            ColliderDistance2D info = Physics2D.Distance(playerCollider, blockerCollider);
            if (!info.isValid) continue;

            float distance = info.isOverlapped ? 0f : info.distance;
            Vector2 toBlocker = (Vector2)blockerCollider.bounds.center - carPos;
            float dot = Vector2.Dot(toBlocker, vel);

            if (!_armedNearMissDot.TryGetValue(blocker, out float armedDot))
            {
                if (distance <= NearMissEnterDistance && speed >= NearMissMinSpeed)
                {
                    _armedNearMissDot[blocker] = dot;
                }
            }
            else
            {
                if (distance > NearMissExitDistance)
                {
                    _armedNearMissDot.Remove(blocker);
                    if (armedDot > 0f && dot < 0f && speed >= NearMissMinSpeed)
                    {
                        AwardNearMiss(car, blockerCollider.bounds.center);
                    }
                }
            }
        }
    }

    private readonly List<RoadBlocker> _nearMissScratch = new List<RoadBlocker>();

    private void AwardNearMiss(Car car, Vector3 blockerCenter)
    {
        int bonus = Mathf.RoundToInt(NearMissBonus * Multiplier);
        _bankedScore += bonus;
        NearMiss?.Invoke(bonus);
        Sfx.PlayNearMiss();
        if (JuiceFx.instance != null)
        {
            Vector3 midpoint = (car.transform.position + blockerCenter) * 0.5f;
            JuiceFx.instance.NearMiss(midpoint);
        }
        if (CameraManager.instance != null) CameraManager.instance.AddTrauma(0.2f, 0.05f);
    }

    // --- End of run -------------------------------------------------------
    private void FinishRun()
    {
        if (!_runActive || _runFinished) return;
        _runFinished = true;
        _runActive = false;
        _driftActive = false;
        _edgeDriftUsed = false;
        // Unbanked drift points are never counted; only banked score, distance,
        // near-miss and refuel bonuses make up the final run score.
        _pendingDrift = 0f;
        _bankTimer = 0f;
        ClearNearMissTracking();

        int carIndex = GameManager.selectedCarIndex;
        string carName = CarCatalog.Name(carIndex);

        RunRecord record = new RunRecord
        {
            score = _bankedScore,
            distanceMeters = Mathf.FloorToInt(_distanceMeters),
            maxCombo = _maxCombo,
            bestDrift = _bestDrift,
            durationSeconds = Mathf.FloorToInt(_runDuration),
            carIndex = carIndex,
            carName = carName,
            date = DateTime.Now.ToString("MMM dd", CultureInfo.InvariantCulture),
            continued = _continued
        };

        LeaderboardSubmitResult result = LeaderboardSystem.Submit(record);
        LastSummary = new RunSummary
        {
            score = record.score,
            distanceMeters = record.distanceMeters,
            maxCombo = record.maxCombo,
            bestDrift = record.bestDrift,
            durationSeconds = record.durationSeconds,
            carName = record.carName,
            carIndex = record.carIndex,
            rank = result.rank,
            isNewBest = result.isNewBest,
            isTop10 = result.isTop10,
            continued = record.continued,
            entryIndex = result.entryIndex
        };
        RunCompleted?.Invoke(LastSummary);
    }
}
