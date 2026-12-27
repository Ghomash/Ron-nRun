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
    private const float EdgeTargetDistance = 1.05f;
    private const float EdgeEntryDistance = 1.38f;
    private const float EdgeReleaseDistance = 1.65f;
    private const float PhaseAutopilotLookAhead = 1.15f;
    private float _edgeSide;
    private float _slideSign;
    private float _edgeCooldown;
    private float _sparkTimer;
    private float _phaseArc;
    private bool _heldThroughRush;
    private float _heldSteeringAngle;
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
    private readonly RaycastHit2D[] _edgeHits = new RaycastHit2D[EdgeHitCapacity];
    private readonly ContactFilter2D _edgeFilter = new ContactFilter2D { useTriggers = false };

    public bool IsPhaseAutopilot => _phaseAutopilot;
    public bool PhaseDecayActive => _phaseDecayTimer > 0f;
    public bool PotholeSlowed => _potholeSlowTimer > 0f;
    public float EdgeProximity => _edgeProximity;
    public bool EdgeDrifting => drifting && isEngineOn && _edgeSide != 0f;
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
            followPoints[i] = new Vector2(0, i - followPoints.Length);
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
                if (_heldThroughRush && !ReadSteering(out _)) _heldThroughRush = false;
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

        //CheckDrifting
        UpdateDriftState(rigidbody.linearVelocity);

        CheckBoosing();
        UpdateEdgeProximity();

        if (isEngineOn)
        {
            if (_phaseAutopilot) PhaseAutopilotMovement();
            else if (PhaseDecayActive) HandBackControl();
            else if (!EdgeDrifting) Movement();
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
        RoadCreator road = RoadCreator.instance;
        if (road == null || !road.CarArcValid)
        {
            EndPhaseAutopilot(0f);
            return;
        }

        // Advance along the same branch even when another lane passes directly overhead.
        _phaseArc += _phaseAutopilotSpeed * dt;
        Vector2 next = road.EvaluateTrackArc(_phaseArc, out Vector2 tangent);
        Vector2 delta = next - pos;
        rigidbody.linearVelocity = Vector2.ClampMagnitude(delta / dt, _phaseAutopilotSpeed * 1.2f);
        rigidbody.angularVelocity = 0f;
        rigidbody.MoveRotation(Vector2.SignedAngle(Vector2.up, tangent));
    }

    private void HandBackControl()
    {
        RoadCreator road = RoadCreator.instance;
        if (road == null || !road.CarArcValid)
        {
            Movement();
            return;
        }

        float dt = Time.fixedDeltaTime;
        float progress = 1f - _phaseDecayTimer / _phaseDecayDuration;
        float manual = Mathf.SmoothStep(0f, 1f, progress);
        float speed = Mathf.Lerp(_phaseAutopilotSpeed, BaseMaxSpeed, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, progress * 2f)));
        if (PotholeSlowed) speed = BaseMaxSpeed * PotholeSlowCapFactor;
        Vector2 pos = rigidbody.position;
        float arc = road.TrackArc(pos, road.CarArc, 3f);
        Vector2 ahead = road.EvaluateTrackArc(arc + PhaseAutopilotLookAhead, out Vector2 tangent);
        Vector2 guide = (ahead - pos).normalized;
        if (guide.sqrMagnitude < 0.01f) guide = tangent;

        // Fade the correction rate as well as the speed. A held input builds authority gradually.
        float turn = Mathf.Clamp(steeringWheelAngle / steeringWheelMaxAngle, -1f, 1f);
        float angle = rigidbody.rotation + turn * carData.RotationMaxSpeed * dt * manual;
        // Retain more guidance through tight bends while the driver is still centred.
        float neutralGuidance = 24f * (1f - progress * progress);
        float steeringGuidance = 14f * (1f - manual);
        float guidance = Mathf.Lerp(neutralGuidance, steeringGuidance, Mathf.Abs(turn));
        float correction = 1f - Mathf.Exp(-guidance * dt);
        angle = Mathf.LerpAngle(angle, Vector2.SignedAngle(Vector2.up, guide), correction);
        rigidbody.MoveRotation(angle);
        Vector2 heading = Quaternion.Euler(0f, 0f, angle) * Vector3.up;
        rigidbody.linearVelocity = Vector2.Lerp(guide, heading, manual).normalized * speed;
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

        RoadCreator track = RoadCreator.instance;
        _phaseArc = track != null && rigidbody != null ? track.TrackArc(rigidbody.position, track.CarArc, 3f) : 0f;
        _edgeSide = 0f;
        _heldThroughRush = ReadSteering(out _heldSteeringAngle);
        _phaseAutopilot = true;
        _phaseAutopilotSpeed = Mathf.Max(0.01f, speed);
        _phaseAutopilotTimer = Mathf.Max(0f, duration);
        _phaseDecayTimer = 0f;
        _phaseDecayDuration = 0f;
        _potholeSlowTimer = 0f;
        isAutoDrive = true;
        drifting = false;
        boosting = false;
        _edgeProximity = 0f;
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
        _edgeSide = 0f;
        _heldThroughRush = false;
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

    private void UpdateEdgeProximity()
    {
        float dt = Time.fixedDeltaTime;
        _edgeCooldown = Mathf.Max(0f, _edgeCooldown - dt);
        bool riding = _edgeSide != 0f;
        _edgeProximity = 0f;
        RoadCreator road = RoadCreator.instance;
        if (!drifting || !isEngineOn || isAutoDrive || PhaseDecayActive || PotholeSlowed ||
            GameManager.gameState != GameState.Play || road == null || !road.CarArcValid ||
            _edgeCooldown > 0f || DriftAngle > 58f || rigidbody.linearVelocity.magnitude < 2.5f)
        {
            _edgeSide = 0f;
            return;
        }

        Vector2 forward = road.CarTangent;
        Vector2 right = new Vector2(forward.y, -forward.x);
        Vector2 velocity = rigidbody.linearVelocity;
        float limit = riding ? EdgeReleaseDistance : EdgeEntryDistance;
        for (int side = -1; side <= 1; side += 2)
        {
            if (riding && side != _edgeSide) continue;
            int count = Physics2D.Raycast(rigidbody.position, right * side, _edgeFilter, _edgeHits, limit);
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = _edgeHits[i];
                if (hit.distance <= 0f || !hit.collider.CompareTag("Road")) continue;
                if (Physics2D.GetIgnoreLayerCollision(gameObject.layer, hit.collider.gameObject.layer)) continue;
                Vector2 normal = hit.normal;
                Vector2 along = new Vector2(normal.y, -normal.x) * side;
                if (Vector2.Dot(along, forward) < 0.8f || Vector2.Dot(velocity.normalized, along) < 0.76f) continue;
                // Positive steering rotates left. Steering away always wins over the assist.
                if (steeringWheelAngle * side > steeringWheelMaxAngle * 0.38f) continue;
                if (!riding)
                {
                    if (Vector2.Dot(velocity.normalized, normal) > 0.18f) continue;
                    _edgeSide = side;
                    _slideSign = Mathf.Sign(Vector2.SignedAngle(along, transform.up));
                    _sparkTimer = 0f;
                    if (!JuiceSettings.ReduceMotion && CameraManager.instance != null)
                        CameraManager.instance.AddKick(normal * 0.08f, side * 0.65f, 0.07f);
                    JuiceSettings.HapticLight();
                    Sfx.PlayEdgeBonus();
                }

                float clearance = Vector2.Dot(rigidbody.position - hit.point, normal);
                _edgeProximity = Mathf.Clamp01(1f - clearance / EdgeReleaseDistance);
                float correction = Mathf.Clamp((EdgeTargetDistance - clearance) * 7f, -1.6f, 2.5f);
                float speed = Mathf.MoveTowards(velocity.magnitude, BaseMaxSpeed * (boosting ? 1.1f : 1f), 4f * dt);
                rigidbody.linearVelocity = along * speed + normal * correction;
                float slideAngle = Vector2.SignedAngle(Vector2.up, along) + _slideSign * 32f;
                rigidbody.MoveRotation(Mathf.MoveTowardsAngle(rigidbody.rotation, slideAngle, 380f * dt));
                _sparkTimer -= dt;
                if (_sparkTimer <= 0f && JuiceFx.instance != null && !JuiceSettings.ReduceMotion)
                {
                    JuiceFx.instance.DriftSparks(hit.point + normal * 0.12f, velocity, JuiceFx.Cyan, riding ? 2 : 7);
                    _sparkTimer = 0.075f;
                }
                return;
            }
        }
        if (riding) _edgeCooldown = 0.35f;
        _edgeSide = 0f;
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
        DriftAngle = speed > 0.05f ? Vector2.Angle(transform.up, vel) : 0f;

        if (_phaseAutopilot)
        {
            drifting = false;
            return;
        }

        if (!isEngineOn || speed < DriftExitMinSpeed)
        {
            drifting = false;
            return;
        }

        if (drifting)
        {
            if (_edgeSide == 0f && DriftAngle < DriftExitAngle) drifting = false;
        }
        else if (DriftAngle >= DriftEnterAngle && speed >= DriftEnterMinSpeed)
        {
            drifting = true;
        }
    }

    private void Effects()
    {
        bool boostActive = (boosting || _phaseAutopilot) && isEngineOn;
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
            if (drifting && isEngineOn)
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
                if (wheelsTrace[i] != null) wheelsTrace[i].emitting = drifting || _phaseAutopilot;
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

        if (drifting)
        {
            if (!boosting)
            {
                // Gentle speed bleed plus a soft pull of the velocity toward the
                // nose: drifts stay alive but stay controllable.
                Vector2 next = Vector2.MoveTowards(rigidbody.linearVelocity, Vector2.zero, DriftDrag * dt);
                float speed = next.magnitude;
                if (speed > 0.01f)
                {
                    float grip = 1f - Mathf.Exp(-DriftGripRate * dt);
                    next = Vector2.Lerp(next, (Vector2)transform.up * speed, grip);
                }
                rigidbody.linearVelocity = next;
            }
            else
            {
                rigidbody.AddRelativeForce(Vector2.up * carData.MovemetAcceleration * BoostDriftForceFactor * dt);
            }
        }

        float maxSpeed = maxSpeedBase * (boosting ? 1.1f : 1f);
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

    private static bool ReadSteering(out float angle)
    {
#if UNITY_EDITOR
        if (Input.GetButton("Horizontal"))
        {
            angle = -Input.GetAxisRaw("Horizontal") * steeringWheelMaxAngle;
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
        angle = 0f;
        return false;
    }

    protected virtual void SteeringWheelInput()
    {
        bool held = ReadSteering(out float angle);
        // A finger resting on the wheel before nitro should not initiate a hard turn on exit.
        if (_heldThroughRush)
        {
            if (!held || Mathf.Abs(angle - _heldSteeringAngle) > 12f)
                _heldThroughRush = false;
            else
                angle = 0f;
        }
        float rate = carData.RotationMaxSpeed * (held ? 1f : 3f);
        steeringWheelAngle = Mathf.MoveTowards(steeringWheelAngle, angle, rate * Time.deltaTime);
    }

    private void CheckBoosing()
    {
        if (_phaseAutopilot)
        {
            boosting = false;
            return;
        }
        bool wasBoosting = boosting;
        if (drifting)
        {
            //var collider = Physics2D.OverlapPoint(transform.position + transform.TransformDirection(.5f, -2f, 0));
            var collider = Physics2D.Raycast(transform.position + transform.TransformDirection(.7f, -.5f, 0), -transform.up, (boosting) ? 2.5f : 1.5f).collider;

            if (collider != null && collider.CompareTag("Road"))
            {
                boosting = true;
            }
            else
            {
                collider = Physics2D.Raycast(transform.position + transform.TransformDirection(-.7f, -.5f, 0), -transform.up, (boosting) ? 2.5f : 1.5f).collider;
                if (collider != null && collider.CompareTag("Road"))
                {
                    boosting = true;
                }
                else
                {
                    boosting = false;
                }
            }
        }
        else
        {
            boosting = false;
        }

        // Rising edge only: a short burst/vignette, not a loop while boosting.
        if (boosting && !wasBoosting && isEngineOn)
        {
            if (JuiceFx.instance != null) JuiceFx.instance.BoostBurst(transform.position);
            if (GameUi.instance != null) GameUi.instance.PulseBoost();
            if (CameraManager.instance != null) CameraManager.instance.AddTrauma(BoostTrauma, BoostZoomPunch);
        }

        //debug
        {
            Debug.DrawRay(transform.position + transform.TransformDirection(.7f, -.5f, 0), -transform.up * ((boosting) ? 2.5f : 1.5f), Color.gray);
            Debug.DrawRay(transform.position + transform.TransformDirection(-.7f, -.5f, 0), -transform.up * ((boosting) ? 2.5f : 1.5f), Color.gray);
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
        _edgeProximity = 0f;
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
        _edgeProximity = 0f;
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
        if (!isEngineOn || other == null) return;
        if (isAutoDrive && !(_phaseAutopilot && other.CompareTag("FuelStation"))) return;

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
            if (!other.enabled) return;
            other.enabled = false;
            if (fule < RefuelThreshold)
            {
                fule = 1f;
                if (ScoreManager.instance != null) ScoreManager.instance.NotifyRefuel();
                if (JuiceFx.instance != null) JuiceFx.instance.Refuel(transform.position, 18);
            }
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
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
        _edgeProximity = 0f;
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
