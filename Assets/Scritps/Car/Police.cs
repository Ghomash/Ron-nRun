using UnityEngine;
public class Police : MonoBehaviour
{
    [SerializeField] private Rigidbody2D rigidbody;
    [SerializeField] private SpriteRenderer carSpriteRenderer, flashLightSpriteRenderer;
    [SerializeField] private ParticleSystemRenderer smokeParticle;
    [SerializeField] private float movemetAcceleration = 2500;
    [SerializeField] private float movementMaxSpeed = 7;

    private const float PressureSpeedBonus = 4.2f;
    private const float MaxPoliceSpeed = 40f;
    private const float PursuitLookAhead = 2.5f;
    private const float PursuitTurnRate = 360f;
    private const float ArrivalGain = 4f;
    private const float MinPlayerGap = 2.8f;

    private Vector2 followPoint;
    private float _trailGap = 5f;
    private float _roadArc;
    private bool _roadArcValid;

    public void ConfigurePursuit(float trailGap, float initialArc, bool arcValid)
    {
        _trailGap = Mathf.Max(MinPlayerGap, trailGap);
        _roadArc = initialArc;
        _roadArcValid = arcValid;
    }

    private void Start()
    {
        if (rigidbody != null)
        {
            rigidbody.interpolation = RigidbodyInterpolation2D.Interpolate;
            rigidbody.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }
    }

    private void FixedUpdate()
    {
        if (rigidbody == null) return;
        Car car = Car.instance;
        if (car == null) return;

        float dt = Time.fixedDeltaTime;
        float pressure = PoliceCenter.instance != null ? Mathf.Clamp01(PoliceCenter.instance.Pressure) : 0f;
        float gap = Mathf.Lerp(_trailGap, Mathf.Max(MinPlayerGap, _trailGap - 2f), pressure);
        float maxSpeed = Mathf.Min(MaxPoliceSpeed, Mathf.Max(movementMaxSpeed, car.BaseMaxSpeed * 1.12f) + pressure * PressureSpeedBonus);
        RoadCreator road = RoadCreator.instance;
        Vector2 position = rigidbody.position;
        float remainingArc = -1f;

        // Follow the centre-line by arc length. Steering directly to the car
        // cut inside curves, could send a chaser towards world origin, and
        // left the sprite pointing sideways during a pursuit.
        if (road != null && road.ActiveRoads.Count > 0)
        {
            _roadArc = road.TrackArc(position, _roadArcValid ? _roadArc : road.CarArc, 12f);
            _roadArcValid = true;
            float carArc = road.CarArcValid ? road.CarArc : road.TrackArc(car.transform.position, _roadArc, 16f);
            float goalArc = Mathf.Max(road.ActiveRoads[0].arcStart, carArc - gap);
            remainingArc = Mathf.Max(0f, goalArc - _roadArc);
            float targetArc = Mathf.Min(goalArc, _roadArc + PursuitLookAhead);
            followPoint = road.EvaluateTrackArc(targetArc, out _);
        }
        else
        {
            _roadArcValid = false;
            followPoint = car.GetTrailPointBehindCar(gap);
        }

        Vector2 toTarget = followPoint - position;
        float desiredSpeed = remainingArc >= 0f
            ? Mathf.Min(maxSpeed, Mathf.Max(remainingArc * ArrivalGain, toTarget.magnitude * 2f))
            : Mathf.Min(maxSpeed, toTarget.magnitude * ArrivalGain);
        Vector2 desiredVelocity = toTarget.normalized * desiredSpeed;
        float accel = Mathf.Clamp(movemetAcceleration * 0.008f / Mathf.Max(0.1f, rigidbody.mass), 12f, 35f);
        rigidbody.linearVelocity = Vector2.MoveTowards(rigidbody.linearVelocity, desiredVelocity, accel * dt);

        Vector2 velocity = rigidbody.linearVelocity;
        if (velocity.sqrMagnitude > 0.04f)
        {
            float angle = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg - 90f;
            rigidbody.MoveRotation(Mathf.MoveTowardsAngle(rigidbody.rotation, angle, PursuitTurnRate * dt));
        }
        rigidbody.angularVelocity = 0f;
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        //defult = 0;
        //NegativeFloor = 8;
        if (other.CompareTag("SteepRoad"))
        {
            if (this.gameObject.layer == 0)
            {
                this.gameObject.layer = 8;

                if (smokeParticle != null) smokeParticle.sortingOrder -= 10;
                if (carSpriteRenderer != null) carSpriteRenderer.sortingOrder -= 10;
                if (flashLightSpriteRenderer != null) flashLightSpriteRenderer.sortingOrder -= 10;

            }
            else if (this.gameObject.layer == 8)
            {
                this.gameObject.layer = 0;

                if (smokeParticle != null) smokeParticle.sortingOrder += 10;
                if (carSpriteRenderer != null) carSpriteRenderer.sortingOrder += 10;
                if (flashLightSpriteRenderer != null) flashLightSpriteRenderer.sortingOrder += 10;

            }
        }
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
