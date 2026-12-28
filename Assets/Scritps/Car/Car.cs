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
    private const float EdgeProbeLateral = 0.2f;
    private const float EdgeProbeForward = 0.5f;
    private const float EdgeProbeNormalLength = 1.55f;
    private const float EdgeProbeBoostLength = 2.0f;
    private const float EdgeEnterThreshold = 0.18f;
    private const float EdgeExitThreshold = 0.07f;
    private const float EdgeBoostEnterThreshold = 0.28f;
    private const float EdgeBoostExitThreshold = 0.12f;
    private const float EdgeApproachTime = 0.12f;
    private const float EdgeReleaseTime = 0.22f;
    private const float PhaseAutopilotLookAhead = 1.15f;
    private const float PhaseAutopilotMinTurnRate = 720f;
    private const float PhaseAutopilotMinAlign = 0.55f;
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
            _phaseAutopilotTimer -= dt;
            if (_phaseAutopilotTimer <= 0f)
                EndPhaseAutopilot(PursuitDirector.RushDecaySeconds);
        }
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
        Vector2 pos = rigidbody.position;
        Vector2 target = pos + (Vector2)transform.up * PhaseAutopilotLookAhead;
        Vector2 tangent = Vector2.up;

        RoadCreator road = RoadCreator.instance;
        bool sampled = road != null && road.SamplePath(pos, PhaseAutopilotLookAhead, out target, out tangent);
        Vector2 toTarget = target - pos;
        if (!sampled || toTarget.sqrMagnitude < 0.0001f)
        {
            Vector2 vel = rigidbody.linearVelocity;
            tangent = vel.sqrMagnitude > 0.01f ? vel.normalized : (Vector2)transform.up;
        }
        else
        {
            tangent = toTarget.normalized;
        }

        float targetAngle = Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg - 90f;
        float turnRate = Mathf.Max(PhaseAutopilotMinTurnRate, carData.RotationMaxSpeed * 3f);
        float nextAngle = Mathf.MoveTowardsAngle(rigidbody.rotation, targetAngle, turnRate * dt);
        rigidbody.MoveRotation(nextAngle);
        rigidbody.angularVelocity = 0f;

        float rad = nextAngle * Mathf.Deg2Rad;
        Vector2 heading = new Vector2(-Mathf.Sin(rad), Mathf.Cos(rad));
        float align = Mathf.Clamp(Vector2.Dot(heading, tangent), PhaseAutopilotMinAlign, 1f);
        rigidbody.linearVelocity = heading * _phaseAutopilotSpeed * align;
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

        if (rigidbody != null)
        {
            Vector2 pos = rigidbody.position;
            if (RoadCreator.instance != null &&
                RoadCreator.instance.SamplePath(pos, PhaseAutopilotLookAhead, out Vector2 target, out Vector2 tangent) &&
                tangent.sqrMagnitude > 0.0001f)
            {
                float angle = Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg - 90f;
                rigidbody.MoveRotation(angle);
            }
            rigidbody.angularVelocity = 0f;
        }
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
        RestorePhaseColliders();
    }

    public void ApplyPotholeSlow()
    {
        _potholeSlowTimer = PotholeSlowDuration;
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
        if (!isEngineOn || _phaseAutopilot)
        {
            ResetHandlingBlend();
            return;
        }
        float dt = Time.fixedDeltaTime;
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
            if (!col.CompareTag("Road")) continue;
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
        if (drifting)
        {
            // Use the physical pose rather than the interpolated visual pose.
            float rad = rigidbody.rotation * Mathf.Deg2Rad;
            Vector2 forward = new Vector2(-Mathf.Sin(rad), Mathf.Cos(rad));
            Vector2 right = new Vector2(forward.y, -forward.x);
            Vector2 rear = rigidbody.position - forward * EdgeProbeForward;
            float len = _edgeLatched ? EdgeProbeBoostLength : EdgeProbeNormalLength;
            for (int side = -1; side <= 1; side += 2)
            {
                best = Mathf.Max(best, ProbeRoadWall(rear + right * (side * EdgeProbeLateral), right * side, len));
                // Keep the original rear-quarter boost probe to support both
                // drifting alongside a wall and sliding tail-first near it.
                best = Mathf.Max(best, ProbeRoadWall(rear + right * (side * 0.7f), -forward, len));
            }
        }

        float dt = Time.fixedDeltaTime;
        _edgeProximity = Mathf.MoveTowards(_edgeProximity, best,
            dt / (best > _edgeProximity ? EdgeApproachTime : EdgeReleaseTime));
        if (!drifting) _edgeLatched = false;
        else if (_edgeLatched) _edgeLatched = _edgeProximity > EdgeExitThreshold;
        else _edgeLatched = _edgeProximity >= EdgeEnterThreshold;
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

    protected virtual void SteeringWheelInput()
    {
#if UNITY_EDITOR
        if (Input.GetButton("Horizontal"))
        {
            steeringWheelAngle = Mathf.MoveTowards(steeringWheelAngle, steeringWheelMaxAngle * -Input.GetAxis("Horizontal"), carData.RotationMaxSpeed * Time.deltaTime);
        }
        else
#endif

        //Streering wheel rotation;
        if (Input.GetMouseButton(0) && Dashboard.instance != null)
        {
            Vector2 dirc = (Vector2)Input.mousePosition - Dashboard.instance.steeringWheelPosition; ///* fix this;
            //Vector2 dirc = (Vector2)Input.mousePosition - steeringWheelPosition;

            // steeringWheelAngle = Mathf.Lerp(steeringWheelAngle, angle, carData.rotationMaxSpeed * Time.deltaTime);
            steeringWheelAngle = Mathf.MoveTowards(steeringWheelAngle, Mathf.Atan2(-dirc.x, dirc.y) * Mathf.Rad2Deg, carData.RotationMaxSpeed * Time.deltaTime);
        }
        else
        {
            // steeringWheelAngle = Mathf.Lerp(steeringWheelAngle, 0, carData.rotationMaxSpeed * 2f * Time.deltaTime);
            steeringWheelAngle = Mathf.MoveTowards(steeringWheelAngle, 0, carData.RotationMaxSpeed * 3f * Time.deltaTime);

        }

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
    /// <summary>Second pothole inside the heat window: police end the run.</summary>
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
            Vector2 hitPoint = other.ClosestPoint(transform.position);
            rpm = Mathf.Max(0f, rpm - ObstacleRpmPenalty);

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
                GameUi.instance.ShowPopup("RPM -20%", UiPalette.Amber, transform.position + Vector3.up * PopupHeight, 24f, 1.0f, true);
                GameUi.instance.PulseDamage();
            }
            JuiceSettings.HapticLight();
        }
        else if (other.CompareTag("FuelStation"))
        {
            if (fule < RefuelThreshold)
            {
                fule = 1f;
                if (ScoreManager.instance != null) ScoreManager.instance.NotifyRefuel();
                if (JuiceFx.instance != null) JuiceFx.instance.Refuel(transform.position, 18);
                if (CameraManager.instance != null) CameraManager.instance.AddTrauma(0.22f, 0.1f);
            }
        }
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
