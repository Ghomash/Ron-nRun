using UnityEngine;

/// <summary>One same-direction traffic car. Its lane and cruise speed are
/// fixed; motion follows the streamed road at constant lane distance.</summary>
public sealed class TaxiTraffic : MonoBehaviour
{
    private Rigidbody2D _body;
    private CapsuleCollider2D _collider;
    private SpriteRenderer _sprite;
    private SpriteRenderer _flash;
    private VehicleLightAnimator _lights;
    private RoadCreator _road;
    private float _lane;
    private float _speed;
    private float _damageTimer;
    private float _contactCooldown;
    private bool _contactLatched;
    private bool _lowerFloor;
    private float _turn;

    public float Arc { get; private set; }

    public static TaxiTraffic Spawn(RoadCreator road, Transform parent, Sprite bodySprite,
        Sprite lightSprite, float arc, float lane, float speed)
    {
        if (road == null || bodySprite == null) return null;
        GameObject go = new GameObject("Traffic Taxi");
        go.transform.SetParent(parent, false);
        TaxiTraffic taxi = go.AddComponent<TaxiTraffic>();
        taxi._road = road;
        taxi.Arc = arc;
        taxi._lane = lane;
        taxi._speed = Mathf.Max(0.1f, speed);
        taxi._sprite = go.AddComponent<SpriteRenderer>();
        taxi._sprite.sprite = bodySprite;
        taxi._sprite.sortingOrder = 14;
        // Match the player's visual width using the existing taxi-like sprite.
        float scale = 0.91f / Mathf.Max(0.01f, bodySprite.bounds.size.x);
        go.transform.localScale = Vector3.one * scale;

        if (lightSprite != null)
        {
            GameObject flash = new GameObject("FlashLight");
            flash.transform.SetParent(go.transform, false);
            flash.transform.localPosition = new Vector3(0f, bodySprite.bounds.size.y * 0.57f, 0f);
            taxi._flash = flash.AddComponent<SpriteRenderer>();
            taxi._flash.sprite = lightSprite;
            taxi._flash.sortingOrder = 16;
            taxi._lights = new VehicleLightAnimator(taxi._flash);
        }

        taxi._body = go.AddComponent<Rigidbody2D>();
        taxi._body.bodyType = RigidbodyType2D.Kinematic;
        taxi._body.gravityScale = 0f;
        taxi._body.interpolation = RigidbodyInterpolation2D.Interpolate;
        taxi._body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        taxi._collider = go.AddComponent<CapsuleCollider2D>();
        taxi._collider.direction = CapsuleDirection2D.Vertical;
        taxi._collider.size = new Vector2(bodySprite.bounds.size.x * 0.9f, bodySprite.bounds.size.y * 0.92f);
        taxi._collider.isTrigger = true; // explicit damage, no uncontrolled pushing

        Vector2 pos = taxi.LanePosition(arc, out Vector2 tangent, out _);
        taxi._body.position = pos;
        taxi._body.rotation = Angle(tangent);
        taxi.SetFloor(road.IsLowerTrackAtArc(arc));
        return taxi;
    }

    private static float Angle(Vector2 heading) => Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg - 90f;

    private Vector2 LanePosition(float arc, out Vector2 tangent, out float turn)
    {
        _road.TryGetRoadFrame(arc, out Vector2 center, out tangent, out turn);
        return center + new Vector2(tangent.y, -tangent.x) * _lane;
    }

    public void Tick(float dt)
    {
        if (_body == null || _road == null || dt <= 0f) return;
        // Arc length is measured at the road centre. Correct for the longer
        // outer lane and shorter inner lane to maintain world-space cruise speed.
        float probe = 0.25f;
        Vector2 p = LanePosition(Arc, out _, out _);
        Vector2 q = LanePosition(Arc + probe, out _, out _);
        float laneRatio = Mathf.Clamp(Vector2.Distance(p, q) / probe, 0.5f, 1.8f);
        Arc += _speed * dt / laneRatio;
        Vector2 next = LanePosition(Arc, out Vector2 tangent, out _turn);
        Vector2 travel = next - _body.position;
        // The lane itself curves more/less than the centre-line.
        if (travel.sqrMagnitude > 0.0001f) tangent = travel.normalized;
        _body.MovePosition(next);
        _body.MoveRotation(Mathf.MoveTowardsAngle(_body.rotation, Angle(tangent), 300f * dt));
        SetFloor(_road.IsLowerTrackAtArc(Arc));
        _damageTimer = Mathf.Max(0f, _damageTimer - dt);
        _contactCooldown = Mathf.Max(0f, _contactCooldown - dt);
    }

    private void SetFloor(bool lower)
    {
        if (_lowerFloor == lower) return;
        _lowerFloor = lower;
        gameObject.layer = lower ? LayerMask.NameToLayer("NegativeFloor") : 0;
        _sprite.sortingOrder = lower ? 4 : 14;
        if (_flash != null) _flash.sortingOrder = lower ? 6 : 16;
    }

    private void LateUpdate()
    {
        VehicleLightMode mode = _damageTimer > 0f ? VehicleLightMode.Damage :
            Mathf.Abs(_turn) >= 12f ? VehicleLightMode.TaxiSignal : VehicleLightMode.Taxi;
        _lights?.Tick(mode, Time.deltaTime);
    }

    private void OnTriggerEnter2D(Collider2D other) => CheckContact(other);
    private void OnTriggerStay2D(Collider2D other) => CheckContact(other);

    private void CheckContact(Collider2D other)
    {
        Car car = other != null ? other.GetComponentInParent<Car>() : null;
        if (car == null || car != Car.instance || other != car.BodyCollider || _contactLatched) return;
        if (_road == null || !_road.CarArcValid || Mathf.Abs(_road.CarArc - Arc) > 2.5f) return;
        if (GameManager.gameState != GameState.Play || !car.isEngineOn) return;
        // If a protected nitro rush overlaps a taxi, do not charge a delayed
        // hit when the invulnerability ends: let that contact finish first.
        _contactLatched = true;
        if (car.IsPhaseAutopilot || car.isAutoDrive || _contactCooldown > 0f) return;
        _contactCooldown = 0.85f;
        _damageTimer = 1.25f;
        car.NotifyTaxiCollision(_collider.ClosestPoint(car.transform.position));
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        Car car = other != null ? other.GetComponentInParent<Car>() : null;
        if (car != null && car == Car.instance && other == car.BodyCollider)
            _contactLatched = false;
    }
}
