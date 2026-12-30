using UnityEngine;
public class Police : MonoBehaviour
{
    [SerializeField] private Rigidbody2D rigidbody;
    [SerializeField] private SpriteRenderer carSpriteRenderer, flashLightSpriteRenderer;
    [SerializeField] private ParticleSystemRenderer smokeParticle;
    [SerializeField] private float movemetAcceleration = 2500;
    [SerializeField] private float movementMaxSpeed = 7;

    private const float MaxPoliceSpeed = 30f;
    private const float PursuitTurnRate = 420f;
    private const float GapGain = 1.65f;
    private const float BrakeAcceleration = 36f;
    private const float MinPlayerGap = 2.8f;

    private Vector2 followPoint;
    private float _trailGap = 5f;
    private float _roadArc;
    private bool _roadArcValid;
    private VehicleLightAnimator _lights;
    private VehicleLightMode _lightMode = VehicleLightMode.Patrol;
    private Car _ignoredCar;
    private bool _canContactPlayer;
    private float _interceptSide;
    public int Slot { get; private set; } = -1;

    public void ConfigurePursuit(int slot, float trailGap, float initialArc, bool arcValid)
    {
        Slot = slot;
        _trailGap = Mathf.Max(MinPlayerGap, trailGap);
        _roadArc = initialArc;
        _roadArcValid = arcValid;
        SetPlayerContact(Car.instance, false);
    }

    private void SetPlayerContact(Car car, bool allow)
    {
        if (car == null || (car == _ignoredCar && allow == _canContactPlayer)) return;
        _ignoredCar = car;
        _canContactPlayer = allow;
        Collider2D own = GetComponent<Collider2D>();
        if (own == null) return;
        foreach (Collider2D col in car.GetComponentsInChildren<Collider2D>())
            if (col != null) Physics2D.IgnoreCollision(own, col, !allow);
    }

    public void IgnoreChaser(Police other)
    {
        if (other == null) return;
        Collider2D own = GetComponent<Collider2D>();
        Collider2D theirs = other.GetComponent<Collider2D>();
        if (own != null && theirs != null) Physics2D.IgnoreCollision(own, theirs);
    }

    private void Start()
    {
        _lights = new VehicleLightAnimator(flashLightSpriteRenderer);
        if (rigidbody != null)
        {
            rigidbody.interpolation = RigidbodyInterpolation2D.Interpolate;
            rigidbody.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rigidbody.linearDamping = 0.1f;
        }
    }

    private void LateUpdate()
    {
        _lights?.Tick(_lightMode, Time.deltaTime);
    }

    private void FixedUpdate()
    {
        if (rigidbody == null) return;
        Car car = Car.instance;
        if (car == null) return;
        PursuitDirector director = PursuitDirector.instance;
        bool intercept = Slot == 0 && director != null && director.InterceptActive &&
            !car.IsPhaseAutopilot && car.isEngineOn;
        SetPlayerContact(car, intercept);

        float dt = Time.fixedDeltaTime;
        bool crashed = !car.isEngineOn || GameManager.gameState == GameState.WaitLose;
        float pressure = PoliceCenter.instance != null ? Mathf.Clamp01(PoliceCenter.instance.Pressure) : 0f;
        _lightMode = crashed ? VehicleLightMode.PoliceStop :
            intercept || pressure > 0.02f ? VehicleLightMode.PolicePressure : VehicleLightMode.Patrol;
        float gap = crashed ? 2.2f + Mathf.Max(0, Slot) * 2.4f :
            intercept ? -1.65f : Mathf.Lerp(_trailGap, Mathf.Max(MinPlayerGap, _trailGap - 2.2f), pressure);

        RoadCreator road = RoadCreator.instance;
        Vector2 position = rigidbody.position;
        Vector2 currentVelocity = rigidbody.linearVelocity;
        Vector2 desiredVelocity = Vector2.zero;
        Vector2 heading = transform.up;
        float cap = Mathf.Min(MaxPoliceSpeed, Mathf.Max(movementMaxSpeed,
            car.BaseMaxSpeed * (PursuitDirector.RushSpeedMultiplier + 0.25f)));

        if (road != null && road.ActiveRoads.Count > 0)
        {
            _roadArc = road.TrackArc(position, _roadArcValid ? _roadArc : road.CarArc - gap, 6f);
            _roadArcValid = true;
            SetRoadFloor(road.IsLowerTrackAtArc(_roadArc));
            float carArc = road.CarArcValid ? road.CarArc : road.TrackArc(car.transform.position, _roadArc + gap, 12f);
            road.TryGetRoadFrame(carArc, out Vector2 playerCenter, out Vector2 playerTangent, out _);
            road.TryGetRoadFrame(_roadArc, out Vector2 center, out Vector2 tangent, out float turn);
            road.TryGetRoadFrame(_roadArc + 2f, out _, out _, out float aheadTurn);
            float actualGap = carArc - _roadArc;
            float playerSpeed = Mathf.Max(0f, Vector2.Dot(car.velocity, playerTangent));
            // Follow the player's forward speed plus signed gap error. No
            // pressure is created by a fast car, drift, phase-up or clean run.
            float error = actualGap - gap;
            if (Mathf.Abs(error) < 0.15f) error = 0f;
            float desiredSpeed = Mathf.Clamp(playerSpeed + GapGain * error, 0f, cap);
            // Healthy and recovering players get a non-reversing gap guard.
            // An authorized lead interceptor passes beside the player and
            // deliberately merges ahead, enabling real collision capture.
            float guard = crashed ? gap - 0.25f : gap - 0.35f;
            if (!intercept)
            {
                float closingAllowance = Mathf.Sqrt(2f * BrakeAcceleration * Mathf.Max(0f, actualGap - guard));
                desiredSpeed = Mathf.Min(desiredSpeed, playerSpeed + closingAllowance);
                if (actualGap < guard) desiredSpeed = Mathf.Min(desiredSpeed, Mathf.Max(0f, playerSpeed - 2f));
            }
            else
            {
                desiredSpeed = Mathf.Min(desiredSpeed, car.BaseMaxSpeed * 1.65f);
                if (actualGap < -0.5f)
                    desiredSpeed = Mathf.Min(desiredSpeed, Mathf.Max(0f, playerSpeed - 1.1f));
            }
            float curvature = Mathf.Max(Mathf.Abs(turn), Mathf.Abs(aheadTurn)) * Mathf.Deg2Rad / 4f;
            desiredSpeed = Mathf.Min(desiredSpeed, Mathf.Sqrt(24f / Mathf.Max(curvature, 0.01f)));

            Vector2 right = new Vector2(tangent.y, -tangent.x);
            float cross = Vector2.Dot(position - center, right);
            float laneTarget = 0f;
            if (intercept)
            {
                Vector2 playerRight = new Vector2(playerTangent.y, -playerTangent.x);
                float playerCross = Vector2.Dot((Vector2)car.transform.position - playerCenter, playerRight);
                if (Mathf.Abs(_interceptSide) < 0.5f) _interceptSide = playerCross >= 0f ? -1f : 1f;
                float merge = Mathf.InverseLerp(0.65f, -1.5f, actualGap);
                laneTarget = Mathf.Lerp(_interceptSide * 1.25f, Mathf.Clamp(playerCross, -1.2f, 1.2f),
                    Mathf.SmoothStep(0f, 1f, merge));
            }
            // Stagger the normal convoy slightly without using the opposite
            // lane as a second blocker. Followers never collide with the player.
            else if (!crashed)
            {
                if (Slot == 0 && Mathf.Abs(_interceptSide) > 0.5f && actualGap < gap - 0.8f)
                    laneTarget = _interceptSide * 1.15f; // yield after a missed attempt
                else
                {
                    _interceptSide = 0f;
                    laneTarget = Slot == 1 ? -0.36f : Slot == 2 ? 0.36f : 0f;
                }
            }
            float lateralSpeed = Mathf.Clamp((laneTarget - cross) * 3f, -3.2f, 3.2f);
            desiredVelocity = tangent * desiredSpeed + right * lateralSpeed;
            heading = desiredSpeed > 0.2f ? desiredVelocity.normalized : tangent;
            followPoint = road.EvaluateTrackArc(Mathf.Max(_roadArc, carArc - gap), out _);
        }
        else
        {
            _roadArcValid = false;
            followPoint = car.GetTrailPointBehindCar(gap);
            Vector2 toTarget = followPoint - position;
            float forward = Mathf.Max(0f, Vector2.Dot(toTarget, heading));
            desiredVelocity = heading * Mathf.Min(cap, forward * GapGain);
        }

        // Separate acceleration from braking; bounded lateral and longitudinal
        // motion plus smooth steering prevent oscillation and sudden reversals.
        float accel = Mathf.Clamp(movemetAcceleration * 0.008f / Mathf.Max(0.1f, rigidbody.mass), 16f, 32f);
        float rate = Vector2.Dot(desiredVelocity - currentVelocity, currentVelocity) < 0f ? BrakeAcceleration : accel;
        rigidbody.linearVelocity = Vector2.MoveTowards(currentVelocity, desiredVelocity, rate * dt);
        if (heading.sqrMagnitude > 0.01f)
        {
            float angle = Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg - 90f;
            rigidbody.MoveRotation(Mathf.MoveTowardsAngle(rigidbody.rotation, angle, PursuitTurnRate * dt));
        }
        rigidbody.angularVelocity = 0f;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (!_canContactPlayer || collision == null || Slot != 0) return;
        Car car = collision.collider != null ? collision.collider.GetComponentInParent<Car>() : null;
        if (car == null || car != Car.instance || PursuitDirector.instance == null) return;
        Vector2 hitPoint = collision.contactCount > 0 ? collision.GetContact(0).point : (Vector2)transform.position;
        PursuitDirector.instance.TryPoliceContact(car, hitPoint);
    }

    private void SetRoadFloor(bool lower)
    {
        int layer = lower ? LayerMask.NameToLayer("NegativeFloor") : 0;
        if (gameObject.layer == layer) return;
        gameObject.layer = layer;
        int delta = lower ? -10 : 10;
        if (smokeParticle != null) smokeParticle.sortingOrder += delta;
        if (carSpriteRenderer != null) carSpriteRenderer.sortingOrder += delta;
        if (flashLightSpriteRenderer != null) flashLightSpriteRenderer.sortingOrder += delta;
    }

    private void OnDestroy()
    {
        if (PoliceCenter.instance != null) PoliceCenter.instance.I_AM_DEAD(this);
    }
#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (GameManager.instance == null) return;
        
        Gizmos.color = Color.blue;
        Gizmos.DrawLine(transform.position,followPoint);
        Gizmos.DrawWireSphere(transform.position, 4f);
    }

#endif

}
