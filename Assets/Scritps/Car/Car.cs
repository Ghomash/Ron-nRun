using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class Car : MonoBehaviour,IGameStateController
{
    #region v
    public static Car instance { get; private set; }

    [SerializeField]
    private CarData carData;

    [SerializeField]
    private SpriteRenderer carSpriteRenderer,
                           shadowSpriteRenderer,
                           flashLightSpriteRenderer;

    [SerializeField, Space(5)]
    private TrailRenderer[] wheelsTrace;

    public AudioSource crashAudioSource,
                       tireScreechAudioSource;
    public AudioClip[] tireScreechAudioClips;
    public ParticleSystem smokeParticle,
                          boostParticle,
                          EMPParticle;


    protected Rigidbody2D rigidbody;
    protected CapsuleCollider2D collider2D;
    private Collider2D fallbackCollider;

    private const float  steeringWheelMaxAngle = 150f/*carMovementMaxSpeed = 8, */;
    private readonly Vector3 shadowOffset = new Vector3(0, -.4f);

    // --- Drift & feel tuning ---------------------------------------------
    private const float DriftEnterAngle = 26f;
    private const float DriftExitAngle = 20f;
    private const float DriftEnterMinSpeed = 1.5f;
    private const float DriftExitMinSpeed = 1.1f;
    private const float DriftDrag = 2.2f;
    private const float DriftGripRate = 3.2f;
    private const float BoostDriftForceFactor = 0.55f;
    private const float DriftExitGrace = 0.12f;
    private const float DriftEnterBlendTime = 0.16f;
    private const float DriftExitBlendTime = 0.24f;
    private const float BoostEnterBlendTime = 0.18f;
    private const float BoostExitBlendTime = 0.27f;
    private const float BoostFeedbackCooldown = 0.65f;

    // --- Feedback tuning --------------------------------------------------
    private const float ObstacleRpmPenalty = 0.2f;
    private const float ObstacleHitStop = 0.05f;
    private const float TireScreechMinPitch = 0.9f;
    private const float TireScreechMaxPitch = 1.15f;
    private const float CrashMinPitch = 0.85f;
    private const float CrashMaxPitch = 1.1f;
    private const float RefuelThreshold = 0.995f;
    private const float PopupHeight = 0.9f;
    private const float BoostTrauma = 0.12f;
    private const float BoostZoomPunch = 0.1f;

    // --- Phase rush / pothole / edge-drift tuning -------------------------
    private const float EdgeProbeForward = 0.5f;
    private const float EdgeProbeNormalLength = 1.55f;
    private const float EdgeProbeBoostLength = 2.0f;
    private const float EdgeEnterThreshold = 0.18f;
    private const float EdgeExitThreshold = 0.07f;
    private const float EdgeBoostEnterThreshold = 0.28f;
    private const float EdgeBoostExitThreshold = 0.12f;
    private const float EdgeApproachTime = 0.12f;
    private const float EdgeReleaseTime = 0.22f;
    private const float OutsideTurnEnter = 9f;
    private const float OutsideTurnExit = 5f;
    private const float OutsideRearOffset = 0.65f;
    private const float PhaseEntrySeconds = 0.9f;
    private const float PhaseEntrySlip = 23f;
    private const float PhaseAcceleration = 32f;
    private const float PhaseYawRate = 300f;
    private const float PhaseLateralAcceleration = 24f;
    private const float HandoffAssistSeconds = 0.75f;
    private const float HandoffSpeedFactor = 0.78f;
    private const float PotholeSlowDuration = 1.15f;
    private const float PotholeSlowCapFactor = 0.55f;
    private const int EdgeHitCapacity = 8;

    public float steeringWheelAngle { get; protected set; } = 0;
    public float movementSpeed { get; private set; }
    public float fule { get; private set; } = 1;

    public bool isEngineOn { get; private set; } = false;
    public bool isAutoDrive { get; private set; } = false;
    public bool drifting { get; private set; } = false;
    public bool boosting { get; private set; } = false;

    // --- Phase rush, pothole slow and edge-drift state --------------------
    private bool _phaseAutopilot;
    private float _phaseAutopilotSpeed;
    private float _phaseAutopilotTimer;
    private float _phaseElapsed;
    private float _phaseEntrySign;
    private float _phaseReserveTimer;
    private float _handoffAssistTimer;
    private bool _handoffInputHeld;
    private float _handoffHeldAngle;
    private float _phaseArc;
    private bool _phaseArcValid;
    private float _damageLightTimer;
    private VehicleLightAnimator _lights;
    private float _phaseDecayTimer;
    private float _phaseDecayDuration;
    private float _potholeSlowTimer;
    private Collider2D[] _savedColliders;
    private bool[] _savedColliderTriggers;
    private float _edgeProximity;
    private bool _edgeLatched;
    private float _driftExitTimer;
    private float _driftBlend;
    private float _boostBlend;
    private float _boostFeedbackTimer;
    private readonly RaycastHit2D[] _edgeHits = new RaycastHit2D[EdgeHitCapacity];
    private ContactFilter2D _edgeFilter;
    private bool _edgeFilterReady;

    public bool IsPhaseAutopilot => _phaseAutopilot;
    public bool PhaseDecayActive => _phaseDecayTimer > 0f;
    public bool PotholeSlowed => _potholeSlowTimer > 0f;
    public float EdgeProximity => _edgeProximity;
    public float DriftBlend => _driftBlend;
    public float BoostBlend => _boostBlend;
    public bool EdgeDrifting => drifting && isEngineOn && _edgeLatched;
    public bool EdgeBoosted => EdgeDrifting && boosting;
    public float BaseMaxSpeed => carData != null ? Mathf.Max(0.01f, carData.MovementMaxSpeed) : 8f;

    /// <summary>Current angle between the car's nose and its velocity (degrees).</summary>
    public float DriftAngle { get; private set; } = 0f;

    /// <summary>Current rigidbody velocity (Vector2.zero if the body is missing).</summary>
    public Vector2 velocity => rigidbody != null ? rigidbody.linearVelocity : Vector2.zero;

    /// <summary>Main body collider used by scoring systems for near-miss checks.</summary>
    public Collider2D BodyCollider => collider2D != null ? (Collider2D)collider2D : fallbackCollider;

    [HideInInspector] public float rpm = 0;
    private float rpmPerSecend = .05f;

    private Vector2 steeringWheelPosition; //get from game manager

    private Vector2[] followPoints = new Vector2[30];
    private int fIndex = 0;
    private Vector2Int pointIndexOnRoad = Vector2Int.left;

    private float driftStartTime = -1;
    private bool lastFrameDrifting = false;
    #endregion

    #region start
    private void Awake()
    {
        //if ((this.GetType() != typeof(PoliceCar)))
        if (instance == null) instance = this; else { Destroy(instance.gameObject); instance = this; }

        rigidbody = GetComponent<Rigidbody2D>();
        collider2D = GetComponent<CapsuleCollider2D>();
        fallbackCollider = collider2D != null ? (Collider2D)collider2D : GetComponent<Collider2D>();

        // Physics runs on the fixed timestep while rendering runs per frame.
        // Interpolating the body removes the visible stepping/stutter on high
        // refresh-rate displays and during slow-motion/hit-stop transitions.
        if (rigidbody != null)
        {
            rigidbody.interpolation = RigidbodyInterpolation2D.Interpolate;
        }

        if (crashAudioSource != null) crashAudioSource.loop = false;
        _lights = new VehicleLightAnimator(flashLightSpriteRenderer);

        GameManager.OnInitializeGameStateController(this);
    }
    private void Start()
    {
        Initialize();
        isEngineOn = true;

        for (int i = 0; i < followPoints.Length; i++)
        {
            followPoints[i] = (Vector2)transform.position + (Vector2)transform.up * (i - followPoints.Length + 2);
        }
        fIndex = followPoints.Length - 2;
    }
    private void Initialize()
    {
        if (carData == null) return;
        if (rigidbody != null) rigidbody.mass = carData.Mass;

        if (shadowSpriteRenderer != null) shadowSpriteRenderer.sprite = carData.CarSprite;
        SpriteRenderer bodyRenderer = GetComponent<SpriteRenderer>();
        if (bodyRenderer == null) bodyRenderer = carSpriteRenderer;
        if (bodyRenderer != null) bodyRenderer.sprite = carData.CarSprite;
        if (Dashboard.instance != null) steeringWheelPosition = Dashboard.instance.steeringWheelPosition;

        rpmPerSecend = carData.MovementMaxSpeed * carData.MovementMaxSpeed / 1000f;
    }
    #endregion

    #region UpdateMethod
    private void Update()
    {
        if (Time.timeScale <= 0f) return;
        if (carData == null) return;

        UpdatePhaseTimers(Time.deltaTime);

        if (RoadCreator.instance != null)
            RoadCreator.instance.GetNearestPoint(transform.position, ref pointIndexOnRoad);

        if (GameManager.gameState == GameState.Play)
        {
            if (_phaseAutopilot)
            {
                isAutoDrive = true;
                steeringWheelAngle = Mathf.MoveTowards(steeringWheelAngle, 0f, carData.RotationMaxSpeed * 3f * Time.deltaTime);
            }
            else
            {
                isAutoDrive = false;
                SteeringWheelInput();
                fule = Mathf.MoveTowards(fule, 0, carData.FuelConsumption * Time.deltaTime);
            }
        }
        else if (GameManager.gameState == GameState.Contnue)
        {
            Vector2 vec = RoadCreator.instance != null
                ? RoadCreator.instance.GetNearestPoint(transform.position, ref pointIndexOnRoad)
                : (Vector2)transform.position;
            Vector2 dirc = vec - (Vector2)transform.position;
            float f = Mathf.Atan2(-dirc.x, dirc.y) * Mathf.Rad2Deg;
            if (rigidbody != null)
            {
                rigidbody.MoveRotation(Mathf.MoveTowardsAngle(rigidbody.rotation, f, carData.RotationMaxSpeed * Time.deltaTime * 500));
                rigidbody.angularVelocity = 0;
            }
            else
            {
                transform.eulerAngles = new Vector3(0, 0, Mathf.MoveTowardsAngle(transform.eulerAngles.z, f, carData.RotationMaxSpeed * Time.deltaTime * 500));
            }
            Debug.DrawLine(transform.position, vec, Color.white);
            steeringWheelAngle = 0;

        }


        movementSpeed = rigidbody != null ? rigidbody.linearVelocity.magnitude : 0f;
        rpm = Mathf.MoveTowards(rpm, carData.MaxRpm, rpmPerSecend * Time.deltaTime);

        if (fule <= 0f && !_phaseAutopilot)
        {
            if (isEngineOn)
                Lose("OUT OF FUEL!", UiPalette.Amber, transform.position);
        }
    }

    private void UpdatePhaseTimers(float dt)
    {
        if (_phaseAutopilot)
        {
            // The timer is the minimum rush duration, not a release command.
            // FixedUpdate will hand steering back only on a safe straight.
            _phaseAutopilotTimer = Mathf.Max(0f, _phaseAutopilotTimer - dt);
        }
        _handoffAssistTimer = Mathf.Max(0f, _handoffAssistTimer - dt);
        if (_phaseDecayTimer > 0f)
        {
            _phaseDecayTimer -= dt;
            if (_phaseDecayTimer < 0f) _phaseDecayTimer = 0f;
        }
        if (_potholeSlowTimer > 0f)
        {
            _potholeSlowTimer -= dt;
            if (_potholeSlowTimer < 0f) _potholeSlowTimer = 0f;
        }
    }

    private void LateUpdate()
    {
        _damageLightTimer = Mathf.Max(0f, _damageLightTimer - Time.deltaTime);
        VehicleLightMode lightMode = !isEngineOn ? VehicleLightMode.Damage :
            _damageLightTimer > 0f ? VehicleLightMode.Damage :
            _phaseAutopilot ? VehicleLightMode.Rush :
            boosting ? VehicleLightMode.Boost :
            drifting ? VehicleLightMode.Drift : VehicleLightMode.Drive;
        _lights?.Tick(lightMode, Time.deltaTime);

        // Follow the interpolated body pose after physics/rendering has settled
        // so the shadow never lags a frame behind the car.
        if (shadowSpriteRenderer != null)
        {
            Transform shadow = shadowSpriteRenderer.transform;
            shadow.position = transform.position + shadowOffset;
            shadow.rotation = transform.rotation;
        }
    }

    private void FixedUpdate()
    {
        if (rigidbody == null) return;

        //FollowPoints
        followPoints[fIndex] = (Vector2)transform.position + rigidbody.linearVelocity.normalized;/*+transform.up;*/
        if (Vector2.Distance(followPoints[fIndex], followPoints[(fIndex - 1 < 0) ? followPoints.Length - 1 : fIndex - 1]) > 1.5f)
        {
            fIndex = (fIndex + 1) % followPoints.Length;
            followPoints[fIndex] = transform.position + transform.up;
        }

        // A single, stable wall signal drives physical boost, score and HUD.
        // Blend the physical response independently of the discrete scoring state.
        UpdateDriftState(rigidbody.linearVelocity);
        UpdateEdgeProximity();
        CheckBoosing();
        UpdateHandlingBlend();

        if (isEngineOn)
        {
            if (_phaseAutopilot) PhaseAutopilotMovement();
            else Movement();
            Effects();
            CheckActions();
        }
    }

    // =======================================================================
    //  Phase rush autopilot, pothole slow and edge drift
    // =======================================================================
    private void PhaseAutopilotMovement()
    {
        if (rigidbody == null || carData == null) return;
        float dt = Time.fixedDeltaTime;
        _phaseElapsed += dt;
        Vector2 pos = rigidbody.position;
        Vector2 vel = rigidbody.linearVelocity;
        float angleRad = rigidbody.rotation * Mathf.Deg2Rad;
        Vector2 heading = new Vector2(-Mathf.Sin(angleRad), Mathf.Cos(angleRad));
        Vector2 desiredDirection = vel.sqrMagnitude > 0.04f ? vel.normalized : heading;
        float desiredSpeed = _phaseAutopilotSpeed;
        float slip = 0f;

        RoadCreator road = RoadCreator.instance;
        if (road != null && road.ActiveRoads.Count > 0)
        {
            _phaseArc = road.TrackArc(pos, _phaseArcValid ? _phaseArc : road.CarArc, 8f);
            _phaseArcValid = true;
            SetRoadFloor(road.IsLowerTrackAtArc(_phaseArc));
            if (road.TryGetRoadFrame(_phaseArc, out Vector2 center, out Vector2 tangent, out float turn))
            {
                Vector2 right = new Vector2(tangent.y, -tangent.x);
                float lateral = Vector2.Dot(pos - center, right);
                // Brake before sharp corners; never cut across the inside wall
                // simply to reach a distant path sample. Steer with velocity error.
                road.TryGetRoadFrame(_phaseArc + 2f, out _, out _, out float aheadTurn);
                float curvature = Mathf.Max(Mathf.Abs(turn), Mathf.Abs(aheadTurn)) * Mathf.Deg2Rad / 4f;
                desiredSpeed = Mathf.Min(desiredSpeed,
                    Mathf.Sqrt(PhaseLateralAcceleration / Mathf.Max(curvature, 0.01f)));
                float endBlend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_phaseAutopilotTimer / 0.65f));
                desiredSpeed = Mathf.Lerp(Mathf.Min(BaseMaxSpeed * HandoffSpeedFactor, desiredSpeed), desiredSpeed, endBlend);

                // On entry, the rear steps outward while the nose turns in.
                // Keep the existing velocity and yaw, then let grip recover.
                if (Mathf.Abs(_phaseEntrySign) < 0.5f)
                {
                    float signSource = Mathf.Abs(turn) >= 5f ? turn :
                        Mathf.Abs(aheadTurn) >= 5f ? aheadTurn :
                        Mathf.Abs(Vector2.SignedAngle(desiredDirection, heading)) > 4f ?
                        Vector2.SignedAngle(desiredDirection, heading) :
                        Mathf.Abs(lateral) > 0.15f ? lateral : 1f;
                    _phaseEntrySign = Mathf.Sign(signSource);
                }
                float entry = Mathf.Clamp01(_phaseElapsed / PhaseEntrySeconds);
                float envelope = (1f - Mathf.SmoothStep(0f, 1f, entry)) *
                    Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_phaseElapsed / 0.15f));
                slip = _phaseEntrySign * PhaseEntrySlip * envelope;
                float crossSpeed = Mathf.Clamp(-lateral * 3.2f + _phaseEntrySign * envelope * 0.8f, -5f, 5f);
                // Compensate for the velocity controller's response time on
                // curved roads; the force still acts over multiple physics steps.
                road.TryGetRoadFrame(_phaseArc + Mathf.Clamp(desiredSpeed / 10f, 0.3f, 1.3f),
                    out _, out Vector2 leadTangent, out _);
                Vector2 desired = leadTangent * desiredSpeed + right * crossSpeed;
                if (_phaseAutopilotTimer <= 0f)
                {
                    if (road.IsSafeHandoff(_phaseArc) &&
                        Mathf.Abs(lateral) <= 0.38f &&
                        Vector2.Angle(heading, tangent) <= 9f &&
                        vel.sqrMagnitude > 0.2f && Vector2.Angle(vel, tangent) <= 9f &&
                        vel.magnitude <= BaseMaxSpeed * HandoffSpeedFactor * 1.12f)
                    {
                        EndPhaseAutopilot(0f);
                        return;
                    }
                    _phaseReserveTimer -= dt;
                    if (_phaseReserveTimer <= 0f)
                    {
                        _phaseReserveTimer = 0.35f;
                        road.ReserveStraightForHandoff(_phaseArc);
                    }
                }
                desiredDirection = desired.normalized;
                desiredSpeed = desired.magnitude;
            }
        }

        // Force and angular acceleration, not a velocity/rotation snap.
        // Include damping compensation to keep the speed controller responsive.
        Vector2 desiredVelocity = desiredDirection * desiredSpeed;
        Vector2 acceleration = Vector2.ClampMagnitude((desiredVelocity - vel) * 7f +
            vel * rigidbody.linearDamping, PhaseAcceleration);
        rigidbody.AddForce(acceleration * rigidbody.mass, ForceMode2D.Force);

        Vector2 nose = Quaternion.Euler(0f, 0f, slip) * desiredDirection;
        float targetAngle = Mathf.Atan2(nose.y, nose.x) * Mathf.Rad2Deg - 90f;
        float yawRate = Mathf.Clamp(Mathf.DeltaAngle(rigidbody.rotation, targetAngle) * 9f, -PhaseYawRate, PhaseYawRate);
        rigidbody.angularVelocity = Mathf.MoveTowards(rigidbody.angularVelocity, yawRate, 1100f * dt);
    }

    /// <summary>Starts a collider-safe nitro rush toward the road ahead.</summary>
    public void BeginPhaseAutopilot(float speed, float duration)
    {
        if (carData == null) return;
        if (_savedColliders == null) SavePhaseColliders();
        if (_savedColliders != null)
        {
            for (int i = 0; i < _savedColliders.Length; i++)
            {
                if (_savedColliders[i] != null) _savedColliders[i].isTrigger = true;
            }
        }

        _phaseAutopilot = true;
        _phaseAutopilotSpeed = Mathf.Max(0.01f, speed);
        _phaseAutopilotTimer = Mathf.Max(0f, duration);
        _phaseElapsed = 0f;
        _phaseEntrySign = 0f;
        _phaseReserveTimer = 0f;
        _handoffAssistTimer = 0f;
        _handoffInputHeld = false;
        _phaseArcValid = false;
        _phaseDecayTimer = 0f;
        _phaseDecayDuration = 0f;
        _potholeSlowTimer = 0f;
        isAutoDrive = true;
        drifting = false;
        boosting = false;
        ResetHandlingBlend();
        steeringWheelAngle = 0f;
        lastFrameDrifting = false;
        driftStartTime = -1f;

        // Momentum and body rotation deliberately remain unchanged here.
        // The fixed-step controller performs the drift entry and recentring.
    }

    /// <summary>
    /// Ends the rush (idempotent) and fades the temporary speed cap back to
    /// normal over the decay window.
    /// </summary>
    public void EndPhaseAutopilot(float decaySeconds)
    {
        if (!_phaseAutopilot) return;
        _phaseAutopilot = false;
        _phaseAutopilotTimer = 0f;
        RestorePhaseColliders();
        isAutoDrive = false;
        _phaseDecayDuration = Mathf.Max(0f, decaySeconds);
        _phaseDecayTimer = _phaseDecayDuration;
        _handoffAssistTimer = HandoffAssistSeconds;
        _handoffInputHeld = TryReadSteeringIntent(out _handoffHeldAngle);
        if (RoadCreator.instance != null) RoadCreator.instance.CancelStraightReservation();
    }

    /// <summary>Aborts rush/decay/slow state without touching isAutoDrive.</summary>
    public void CancelPhaseRush()
    {
        _phaseAutopilot = false;
        _phaseAutopilotTimer = 0f;
        _phaseAutopilotSpeed = 0f;
        _phaseDecayTimer = 0f;
        _phaseDecayDuration = 0f;
        _potholeSlowTimer = 0f;
        _handoffAssistTimer = 0f;
        _handoffInputHeld = false;
        if (RoadCreator.instance != null) RoadCreator.instance.CancelStraightReservation();
        RestorePhaseColliders();
    }

    public void ApplyPotholeSlow()
    {
        _potholeSlowTimer = PotholeSlowDuration;
        _damageLightTimer = 1.2f;
        if (rigidbody != null) rigidbody.linearVelocity *= PotholeSlowCapFactor;
    }

    private void SavePhaseColliders()
    {
        _savedColliders = GetComponentsInChildren<Collider2D>(true);
        _savedColliderTriggers = new bool[_savedColliders.Length];
        for (int i = 0; i < _savedColliders.Length; i++)
            _savedColliderTriggers[i] = _savedColliders[i] != null && _savedColliders[i].isTrigger;
    }

    private void RestorePhaseColliders()
    {
        if (_savedColliders != null && _savedColliderTriggers != null)
        {
            for (int i = 0; i < _savedColliders.Length; i++)
            {
                Collider2D col = _savedColliders[i];
                if (col != null) col.isTrigger = _savedColliderTriggers[i];
            }
        }
        _savedColliders = null;
        _savedColliderTriggers = null;
    }

    private void ResetHandlingBlend()
    {
        _edgeProximity = 0f;
        _edgeLatched = false;
        _driftExitTimer = 0f;
        _driftBlend = 0f;
        _boostBlend = 0f;
        _boostFeedbackTimer = 0f;
    }

    private void UpdateHandlingBlend()
    {
        if (!isEngineOn)
        {
            ResetHandlingBlend();
            return;
        }
        float dt = Time.fixedDeltaTime;
        if (_phaseAutopilot)
        {
            _driftBlend = Mathf.MoveTowards(_driftBlend,
                Mathf.InverseLerp(6f, DriftEnterAngle, DriftAngle), dt / DriftEnterBlendTime);
            _boostBlend = 0f;
            return;
        }
        _driftBlend = Mathf.MoveTowards(_driftBlend, drifting ? 1f : 0f,
            dt / (drifting ? DriftEnterBlendTime : DriftExitBlendTime));
        // Release boost just as gradually as it arrived; no speed-cap snap.
        _boostBlend = Mathf.MoveTowards(_boostBlend, boosting ? 1f : 0f,
            dt / (boosting ? BoostEnterBlendTime : BoostExitBlendTime));
    }

    private float ProbeRoadWall(Vector2 origin, Vector2 direction, float length)
    {
        float best = 0f;
        int count = Physics2D.Raycast(origin, direction, _edgeFilter, _edgeHits, length);
        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = _edgeHits[i];
            Collider2D col = hit.collider;
            if (col == null || col.attachedRigidbody == rigidbody || col.isTrigger) continue;
            if (!col.CompareTag("Road") || Physics2D.GetIgnoreLayerCollision(gameObject.layer, col.gameObject.layer)) continue;
            best = Mathf.Max(best, Mathf.Clamp01(1f - hit.distance / length));
        }
        return best;
    }

    private void UpdateEdgeProximity()
    {
        if (!isEngineOn || _phaseAutopilot)
        {
            _edgeProximity = 0f;
            _edgeLatched = false;
            return;
        }

        if (!_edgeFilterReady)
        {
            _edgeFilter = new ContactFilter2D { useTriggers = false, useLayerMask = false, useDepth = false };
            _edgeFilterReady = true;
        }

        float best = 0f;
        bool eligible = false;
        RoadCreator road = RoadCreator.instance;
        if (drifting && road != null && road.CarArcValid)
        {
            float rad = rigidbody.rotation * Mathf.Deg2Rad;
            Vector2 forward = new Vector2(-Mathf.Sin(rad), Mathf.Cos(rad));
            Vector2 travel = rigidbody.linearVelocity.normalized;
            Vector2 rear = rigidbody.position - forward * EdgeProbeForward;
            float arc = road.TrackArc(rigidbody.position, road.CarArc, 5f);
            float rearArc = road.TrackArc(rear, arc, 3f);
            if (road.TryGetRoadFrame(arc, out _, out Vector2 tangent, out float turn) &&
                road.TryGetRoadFrame(rearArc, out Vector2 rearCenter, out Vector2 rearTangent, out _))
            {
                float turnSign = Mathf.Sign(turn);
                // Left corner -> right outer wall; right corner -> left outer wall.
                Vector2 outer = new Vector2(rearTangent.y, -rearTangent.x) * turnSign;
                float outside = Vector2.Dot(rear - rearCenter, outer);
                float signedSlip = Vector2.SignedAngle(travel, forward) * turnSign;
                eligible = Mathf.Abs(turn) >= (_edgeLatched ? OutsideTurnExit : OutsideTurnEnter) &&
                    outside >= OutsideRearOffset &&
                    Vector2.Dot(travel, tangent) > 0.35f &&
                    signedSlip >= (_edgeLatched ? DriftExitAngle : DriftEnterAngle) &&
                    signedSlip <= (_edgeLatched ? 82f : 72f);
                if (eligible)
                {
                    float len = _edgeLatched ? EdgeProbeBoostLength : EdgeProbeNormalLength;
                    best = ProbeRoadWall(rear, outer, len);
                    best = Mathf.Max(best, ProbeRoadWall(rear, (outer - rearTangent * 0.32f).normalized, len));
                }
            }
        }

        // Invalid side/direction immediately loses eligibility; only the
        // physical boost/visual blend is allowed to fade out gradually.
        float dt = Time.fixedDeltaTime;
        if (!eligible)
        {
            _edgeLatched = false;
            _edgeProximity = 0f;
            return;
        }
        _edgeProximity = Mathf.MoveTowards(_edgeProximity, best,
            dt / (best > _edgeProximity ? EdgeApproachTime : EdgeReleaseTime));
        if (_edgeLatched) _edgeLatched = best > 0f && _edgeProximity > EdgeExitThreshold;
        else _edgeLatched = best > 0f && _edgeProximity >= EdgeEnterThreshold;
    }

    /// <summary>Returns a point roughly the given distance behind the car along its recent trail.</summary>
    public Vector2 GetTrailPointBehindCar(float distance)
    {
        Vector2 newest = followPoints[fIndex];
        if (distance <= 0f) return newest;

        int len = followPoints.Length;
        float remaining = distance;
        for (int k = 1; k < len; k++)
        {
            Vector2 newer = followPoints[(fIndex - (k - 1) + len * 2) % len];
            Vector2 older = followPoints[(fIndex - k + len * 2) % len];
            float seg = Vector2.Distance(newer, older);
            if (seg < 0.0001f) continue;
            if (remaining <= seg) return Vector2.Lerp(newer, older, remaining / seg);
            remaining -= seg;
        }
        return followPoints[(fIndex - (len - 1) + len * 2) % len];
    }

    /// <summary>
    /// Drift detection with hysteresis: entering needs a slightly sharper angle
    /// than staying in the slide, so the state does not flicker on the edge.
    /// </summary>
    private void UpdateDriftState(Vector2 vel)
    {
        float speed = vel.magnitude;
        float rad = rigidbody.rotation * Mathf.Deg2Rad;
        Vector2 heading = new Vector2(-Mathf.Sin(rad), Mathf.Cos(rad));
        DriftAngle = speed > 0.05f ? Vector2.Angle(heading, vel) : 0f;

        if (_phaseAutopilot || !isEngineOn || speed < DriftExitMinSpeed)
        {
            drifting = false;
            _driftExitTimer = 0f;
            return;
        }

        if (drifting)
        {
            // Small one-tick changes in angle no longer drop a drift or restart
            // the boost feedback; a genuine sustained straightening still banks.
            if (DriftAngle < DriftExitAngle)
            {
                _driftExitTimer += Time.fixedDeltaTime;
                if (_driftExitTimer >= DriftExitGrace)
                {
                    drifting = false;
                    _driftExitTimer = 0f;
                }
            }
            else _driftExitTimer = 0f;
        }
        else if (DriftAngle >= DriftEnterAngle && speed >= DriftEnterMinSpeed)
        {
            drifting = true;
            _driftExitTimer = 0f;
        }
    }

    private void Effects()
    {
        bool boostActive = (_boostBlend > 0.08f || _phaseAutopilot) && isEngineOn;
        if (boostParticle != null)
        {
            if (boostActive)
            {
                if (!boostParticle.isPlaying) boostParticle.Play();
            }
            else if (boostParticle.isPlaying)
            {
                boostParticle.Stop();
            }
        }

        if (smokeParticle != null)
        {
            if (_driftBlend > 0.08f && isEngineOn)
            {
                if (!smokeParticle.isPlaying) smokeParticle.Play();
            }
            else if (smokeParticle.isPlaying)
            {
                smokeParticle.Stop();
            }
        }

        if (drifting && isEngineOn)
        {
            if (tireScreechAudioSource != null && tireScreechAudioClips != null && tireScreechAudioClips.Length > 0)
            {
                if (!tireScreechAudioSource.isPlaying)
                {
                    AudioClip clip = tireScreechAudioClips[Random.Range(0, tireScreechAudioClips.Length)];
                    if (clip != null)
                    {
                        tireScreechAudioSource.clip = clip;
                        tireScreechAudioSource.pitch = Random.Range(TireScreechMinPitch, TireScreechMaxPitch);
                        tireScreechAudioSource.Play();
                    }
                }
            }
        }
        else if (tireScreechAudioSource != null && tireScreechAudioSource.isPlaying)
        {
            tireScreechAudioSource.Stop();
        }

        if (wheelsTrace != null)
        {
            for (int i = 0; i < wheelsTrace.Length; i++)
            {
                if (wheelsTrace[i] != null) wheelsTrace[i].emitting = isEngineOn && (_driftBlend > 0.08f || _phaseAutopilot);
            }
        }
    }

    private void Movement()
    {
        if (rigidbody == null || carData == null) return;
        float dt = Time.fixedDeltaTime;
        float maxSpeedBase = Mathf.Max(0.01f, carData.MovementMaxSpeed);

        // Use the physics body angle (not the interpolated visual transform)
        // so interpolation never feeds back into the steering integration.
        rigidbody.MoveRotation(rigidbody.rotation +
            steeringWheelAngle / steeringWheelMaxAngle * carData.RotationMaxSpeed *
            rigidbody.linearVelocity.magnitude / maxSpeedBase * dt);

        rigidbody.AddRelativeForce(Vector2.up * carData.MovemetAcceleration * dt);

        float gripWeight = _driftBlend * (1f - _boostBlend);
        if (gripWeight > 0.001f)
        {
            Vector2 next = Vector2.MoveTowards(rigidbody.linearVelocity, Vector2.zero, DriftDrag * gripWeight * dt);
            float speed = next.magnitude;
            if (speed > 0.01f)
            {
                float rad = rigidbody.rotation * Mathf.Deg2Rad;
                Vector2 heading = new Vector2(-Mathf.Sin(rad), Mathf.Cos(rad));
                float grip = 1f - Mathf.Exp(-DriftGripRate * gripWeight * dt);
                next = Vector2.Lerp(next, heading * speed, grip);
            }
            rigidbody.linearVelocity = next;
        }
        if (_boostBlend > 0.001f)
            rigidbody.AddRelativeForce(Vector2.up * carData.MovemetAcceleration * BoostDriftForceFactor * _boostBlend * dt);

        float maxSpeed = maxSpeedBase * Mathf.Lerp(1f, 1.1f, _boostBlend);
        if (_phaseDecayTimer > 0f && _phaseDecayDuration > 0f)
        {
            float decay01 = Mathf.Clamp01(_phaseDecayTimer / _phaseDecayDuration);
            maxSpeed *= 1f + (PursuitDirector.RushSpeedMultiplier - 1f) * decay01;
        }
        if (_handoffAssistTimer > 0f)
            maxSpeed *= Mathf.Lerp(HandoffSpeedFactor, 1f, 1f - _handoffAssistTimer / HandoffAssistSeconds);
        if (_potholeSlowTimer > 0f) maxSpeed *= PotholeSlowCapFactor;
        if (rigidbody.linearVelocity.magnitude > maxSpeed)
            rigidbody.linearVelocity = Vector2.ClampMagnitude(rigidbody.linearVelocity, maxSpeed);

        Debug.DrawLine(transform.position, transform.position + transform.up * 5, Color.red);
        Debug.DrawLine(transform.position, transform.position + (Vector3)rigidbody.linearVelocity, Color.green);

    }

    private void CheckActions()
    {
        if (drifting == lastFrameDrifting) return;

        if (drifting)
        {
            driftStartTime = Time.time;
        }
        else
        {
            if (driftStartTime >= 0f)
            {
                float length = Mathf.Max(0f, Time.time - driftStartTime);
                if (GameManager.instance != null) GameManager.instance.SetDriftingLength(length);
            }
            driftStartTime = -1f;
        }
        lastFrameDrifting = drifting;
    }

    private bool TryReadSteeringIntent(out float angle)
    {
        angle = 0f;
#if UNITY_EDITOR || UNITY_STANDALONE
        if (Input.GetButton("Horizontal"))
        {
            angle = steeringWheelMaxAngle * -Input.GetAxisRaw("Horizontal");
            return true;
        }
#endif
        if (Input.GetMouseButton(0) && Dashboard.instance != null)
        {
            Vector2 direction = (Vector2)Input.mousePosition - Dashboard.instance.steeringWheelPosition;
            angle = Mathf.Clamp(Mathf.Atan2(-direction.x, direction.y) * Mathf.Rad2Deg,
                -steeringWheelMaxAngle, steeringWheelMaxAngle);
            return true;
        }
        return false;
    }

    protected virtual void SteeringWheelInput()
    {
        bool held = TryReadSteeringIntent(out float target);
        if (_handoffInputHeld)
        {
            if (!held || Mathf.Abs(Mathf.DeltaAngle(_handoffHeldAngle, target)) > 12f)
                _handoffInputHeld = false;
            else target = 0f;
        }
        float blend = _handoffAssistTimer > 0f ?
            Mathf.SmoothStep(0.35f, 1f, 1f - _handoffAssistTimer / HandoffAssistSeconds) : 1f;
        steeringWheelAngle = Mathf.MoveTowards(steeringWheelAngle, target * blend,
            carData.RotationMaxSpeed * (held ? 1f : 3f) * Time.deltaTime);
    }

    private void CheckBoosing()
    {
        _boostFeedbackTimer = Mathf.Max(0f, _boostFeedbackTimer - Time.fixedDeltaTime);
        bool wasBoosting = boosting;
        boosting = EdgeDrifting && !_phaseAutopilot &&
            _edgeProximity >= (wasBoosting ? EdgeBoostExitThreshold : EdgeBoostEnterThreshold);

        // Only meaningful new boost entries create an accent. Short sensor
        // fluctuations cannot spam camera impulses or particle bursts.
        if (boosting && !wasBoosting && _boostFeedbackTimer <= 0f)
        {
            _boostFeedbackTimer = BoostFeedbackCooldown;
            if (JuiceFx.instance != null) JuiceFx.instance.BoostBurst(transform.position);
            if (GameUi.instance != null) GameUi.instance.PulseBoost();
            if (CameraManager.instance != null) CameraManager.instance.AddTrauma(BoostTrauma, BoostZoomPunch);
        }
    }
    #endregion

    // =======================================================================
    //  End-of-run flow
    // =======================================================================
    /// <summary>Actual contact with an authorized police interceptor ends the run.</summary>
    public void CatchByPolice(Vector2 hitPoint)
    {
        if (!isEngineOn) return;
        rpm = 0f;
        Lose("CAUGHT BY POLICE!", UiPalette.Red, hitPoint);
    }

    private void Lose(string message, Color popupColor, Vector2 effectPoint)
    {
        if (!isEngineOn) return;

        EngineTurnOff();

        if (crashAudioSource != null && crashAudioSource.clip != null)
        {
            crashAudioSource.pitch = Random.Range(CrashMinPitch, CrashMaxPitch);
            crashAudioSource.PlayOneShot(crashAudioSource.clip);
        }
        Sfx.PlayCrash();
        if (ScoreManager.instance != null) ScoreManager.instance.NotifyCrash();
        if (JuiceFx.instance != null) JuiceFx.instance.Impact(effectPoint, JuiceFx.Red, 20, 1.5f);
        if (CameraManager.instance != null)
        {
            CameraManager.instance.AddTrauma(0.95f, 0.2f);
            CameraManager.instance.AddKick(new Vector2(Random.Range(-0.3f, 0.3f), 0.35f), Random.Range(-2.2f, 2.2f));
        }
        if (GameUi.instance != null)
        {
            GameUi.instance.ShowPopup(message, popupColor, transform.position + Vector3.up * PopupHeight, 30f, 1.6f, true);
        }
        JuiceSettings.HapticHeavy();
        if (GameManager.instance != null) GameManager.instance.OpenWaitForLosePanel();
        if (PoliceCenter.instance != null)
            PoliceCenter.instance.InstenceNewPolice(followPoints[(fIndex + 20) % followPoints.Length], 3);
    }

    private void EngineTurnOff()
    {
        CancelPhaseRush();
        ResetHandlingBlend();
        isEngineOn = false;
        drifting = false;
        boosting = false;

        // Reports the length of a drift that was interrupted by the crash.
        CheckActions();
        lastFrameDrifting = false;
        driftStartTime = -1f;

        Effects();

        if (rigidbody != null && carData != null)
        {
            rigidbody.mass = carData.Mass + 20;
            rigidbody.linearDamping = 2;
            rigidbody.angularDamping = 2;
        }
    }

    private void EngineTurnOn()
    {
        CancelPhaseRush();
        ResetHandlingBlend();
        isEngineOn = true;
        lastFrameDrifting = false;
        driftStartTime = -1f;
        if (rigidbody != null && carData != null)
        {
            rigidbody.mass = carData.Mass;
            rigidbody.linearDamping = .1f;
            rigidbody.angularDamping = .05f;
        }
    }

    #region Collision

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!isEngineOn || isAutoDrive || other == null) return;

        if (other.CompareTag("RoadBlocker"))
        {
            ApplyObstacleImpact(other.ClosestPoint(transform.position), ObstacleRpmPenalty, "RPM -20%", false);
        }
        else if (other.CompareTag("FuelStation"))
        {
            if (fule < RefuelThreshold)
            {
                fule = 1f;
                other.enabled = false;
                if (ScoreManager.instance != null) ScoreManager.instance.NotifyRefuel();
                if (JuiceFx.instance != null) JuiceFx.instance.Refuel(transform.position, 18);
                if (CameraManager.instance != null) CameraManager.instance.AddTrauma(0.22f, 0.1f);
            }
        }
    }

    public void NotifyTaxiCollision(Vector2 hitPoint)
    {
        if (!isEngineOn || isAutoDrive || _phaseAutopilot || GameManager.gameState != GameState.Play) return;
        ApplyObstacleImpact(hitPoint, Mathf.Max(0.01f, carData.MaxRpm * 0.25f), "TAXI! RPM -25%", true);
    }

    private void ApplyObstacleImpact(Vector2 hitPoint, float penalty, string label, bool taxi)
    {
        _damageLightTimer = 1.2f;
        if (PursuitDirector.instance != null) PursuitDirector.instance.NotifyObstacleImpact();
        rpm = Mathf.Max(0f, rpm - penalty);
        if (taxi && rigidbody != null) rigidbody.linearVelocity *= 0.72f;

        if (crashAudioSource != null && crashAudioSource.clip != null)
        {
            crashAudioSource.pitch = Random.Range(CrashMinPitch, CrashMaxPitch);
            crashAudioSource.PlayOneShot(crashAudioSource.clip, 0.8f);
        }

        if (rpm <= 0f)
        {
            rpm = 0f;
            Lose("WRECKED!", UiPalette.Red, hitPoint);
            return;
        }

        Sfx.PlayImpact();
        if (ScoreManager.instance != null) ScoreManager.instance.NotifyObstacleHit(hitPoint, false);
        JuiceRuntime.HitStop(ObstacleHitStop, 0.05f);
        if (CameraManager.instance != null)
        {
            CameraManager.instance.AddTrauma(0.55f, 0.06f);
            Vector2 dir = ((Vector2)transform.position - hitPoint).normalized;
            if (dir == Vector2.zero) dir = -transform.up;
            CameraManager.instance.AddKick(dir * 0.26f, Random.Range(-1.8f, 1.8f));
        }
        if (JuiceFx.instance != null) JuiceFx.instance.Impact(hitPoint, JuiceFx.Amber, 10, 0.9f);
        if (GameUi.instance != null)
        {
            GameUi.instance.ShowPopup(label, UiPalette.Amber, transform.position + Vector3.up * PopupHeight, 24f, 1.0f, true);
            GameUi.instance.PulseDamage();
        }
        JuiceSettings.HapticLight();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (isAutoDrive || _phaseAutopilot) return;
        if (other.CompareTag("SteepRoad"))
        {
            if (this.gameObject.layer == LayerMask.NameToLayer("Default"))
            {
                this.gameObject.layer = LayerMask.NameToLayer("NegativeFloor");

                ChangeRendererSortingOrder(-10);

            }
            else if (this.gameObject.layer == LayerMask.NameToLayer("NegativeFloor"))
            {
                this.gameObject.layer = LayerMask.NameToLayer("Default");
                ChangeRendererSortingOrder(10);
            }
        }
    }

    private void SetRoadFloor(bool lower)
    {
        int layer = lower ? LayerMask.NameToLayer("NegativeFloor") : 0;
        if (gameObject.layer == layer) return;
        gameObject.layer = layer;
        ChangeRendererSortingOrder(lower ? -10 : 10);
    }

    private void ChangeRendererSortingOrder(int dis)  //dangerous
    {
        if (carSpriteRenderer != null) carSpriteRenderer.sortingOrder += dis;
        if (shadowSpriteRenderer != null) shadowSpriteRenderer.sortingOrder += dis;
        if (flashLightSpriteRenderer != null) flashLightSpriteRenderer.sortingOrder += dis;
        if (boostParticle != null)
        {
            ParticleSystemRenderer r = boostParticle.GetComponent<ParticleSystemRenderer>();
            if (r != null) r.sortingOrder += dis;
        }
        if (smokeParticle != null)
        {
            ParticleSystemRenderer r = smokeParticle.GetComponent<ParticleSystemRenderer>();
            if (r != null) r.sortingOrder += dis;
        }
        if (wheelsTrace != null)
        {
            for (int i = 0; i < wheelsTrace.Length; i++)
            {
                if (wheelsTrace[i] != null) wheelsTrace[i].sortingOrder += dis;
            }
        }
    }

    private void OnCollisionEnter2D(Collision2D other)
    {
        if (!isEngineOn || isAutoDrive || other == null || other.gameObject == null) return;
        if (other.gameObject.tag != "Road") return;

        Vector2 impactPoint = other.contactCount > 0 ? other.GetContact(0).point : (Vector2)transform.position;
        rpm = 0f;
        Lose("CRASH!", UiPalette.Red, impactPoint);
    }

    #endregion

    #region public Get Set interaction // fix this part

    public CarData GetCarData() => carData;

    public int GetCarPrice() => carData != null ? carData.PriceCoin : 0;

    public void SetCarData(bool isUnlocked = true)
    {
        if (carData != null) carData.IsUnlock = isUnlocked;
    }

    public Sprite GetStreeringWheelSprite() => carData != null ? carData.SteeringWheelSprite : null;

    public Vector2 GetNearestPoint(Vector2 pos, ref int lastIndex)
    {

        if (lastIndex < 0)
        {
            lastIndex = 1;
            float dis = Vector2.Distance(pos, followPoints[(1 + fIndex) % followPoints.Length]);
            for (int i = 1; i < followPoints.Length; i++)
            {
                float nDIs = Vector2.Distance(pos, followPoints[(i + 1 + fIndex) % followPoints.Length]);
                if (nDIs < dis)
                {
                    lastIndex = i + 1;
                    dis = nDIs;
                }
            }
            return followPoints[(lastIndex + fIndex) % followPoints.Length];
        }
        //because is too far from rob car
        else if (lastIndex == 1 && Vector2.Distance(pos, followPoints[(lastIndex + fIndex) % followPoints.Length]) > 15f)
        {
            lastIndex = -2;
            return Vector2.zero;
        }
        else
        {
            float dis = Vector2.Distance(pos, followPoints[(lastIndex + fIndex) % followPoints.Length]);
            if (lastIndex % followPoints.Length != 0 && dis < 2)
            {
                lastIndex++;
            }
            else if (lastIndex % followPoints.Length != 1 && dis > 5)
            {
                lastIndex--;
            }
            return followPoints[(lastIndex + fIndex) % followPoints.Length];
        }


    }

    public void ContnueDriving()
    {
        CancelPhaseRush();
        isAutoDrive = true;
        //pointIndexOnRoad = Vector2Int.left;
        EngineTurnOn();
        drifting = false;
        boosting = false;

        if (rigidbody != null)
        {
            rigidbody.linearVelocity = Vector2.zero;
            rigidbody.angularVelocity = 0;
        }
        if (EMPParticle != null)
        {
            int count = JuiceSettings.ReduceMotion ? 1 : 3;
            for (int i = 0; i < count; i++)
            {
                Instantiate(EMPParticle, transform.position, Quaternion.identity);
            }
        }
        if (CameraManager.instance != null) CameraManager.instance.AddTrauma(0.3f, 0.12f);
        Effects();
    }
    #endregion

    #region debug
#if UNITY_EDITOR
    private void OnDrawGizmos()
    {

        // Gizmos.color = Color.black;
        // Gizmos.DrawSphere(transform.position + transform.up * -1.5f + transform.right * .5f, .1f);
        // Gizmos.DrawSphere(transform.position + transform.up * -1.5f - transform.right * .5f, .1f);


        // Vector3 vec = mainCamera.ScreenToWorldPoint(Input.mousePosition + Vector3.forward * mainCamera.transform.position.z) - transform.position;
        // Debug.Log((Mathf.Atan(vec.y / vec.x) * Mathf.Rad2Deg - transform.eulerAngles.z));
        Gizmos.color = Color.red;
        for (int i = 1; i < followPoints.Length; i++)
        {
            Gizmos.DrawLine(followPoints[(fIndex + i) % followPoints.Length], followPoints[(fIndex + i + 1) % followPoints.Length]);
            Gizmos.DrawWireSphere(followPoints[(fIndex + i) % followPoints.Length], .1f);
        }
    }
#endif
    #endregion

    #region IGameController
    public void OnInitializeAction(GameState previousState)
    {
        
    }

    public void OnMenuAction(GameState previousState)
    {
        
    }

    public void OnPlayAction(GameState previousState)
    {
        this.enabled = true;
        if (previousState == GameState.Contnue) return;
        CancelPhaseRush();
        ResetHandlingBlend();
        drifting = false;
        boosting = false;
        isAutoDrive = false;
    }

    public void OnWaitForLoseAction(GameState previousState)
    {
        
    }

    public void OnShowAdAction(GameState previousState)
    {
        
    }

    public void OnContnueAction(GameState previousState)
    {
        fule = 1;
        ContnueDriving();
    }

    public void OnFinishAction(GameState previousState)
    {
        
    }
   
    public void OnRestartAction(GameState previousState)
    {
        
    }
    #endregion
    private void OnDestroy()
    {
        GameManager.OnDeleteGameStateController(this);
    }
}
