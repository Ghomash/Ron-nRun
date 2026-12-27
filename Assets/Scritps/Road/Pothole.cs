using UnityEngine;

/// <summary>
/// One-shot pothole hazard. The first hit in a short window slows the car and
/// brings the police closer; a second hit lets them catch the player.
/// </summary>
public class Pothole : MonoBehaviour
{
    private const float HitTrauma = 0.52f;
    private const float HitTraumaDuration = 0.12f;
    private const float HitKick = 0.24f;

    private bool _consumed;
    private Collider2D _collider;

    private void Awake()
    {
        _collider = GetComponent<Collider2D>();
        if (_collider != null) _collider.isTrigger = true;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (_consumed || other == null) return;
        if (GameManager.gameState != GameState.Play) return;

        Car car = other.GetComponentInParent<Car>();
        if (car == null || car != Car.instance) return;
        if (!car.isEngineOn || car.isAutoDrive || car.IsPhaseAutopilot) return;

        PursuitDirector director = PursuitDirector.instance;
        if (director == null || director.IsRushActive) return;

        _consumed = true;
        if (_collider != null) _collider.enabled = false;

        Vector2 hitPoint = transform.position;
        Vector2 carPos = car.transform.position;
        bool caught = director.NotifyPotholeHit(hitPoint, carPos);
        if (caught) return;

        car.ApplyPotholeSlow();
        Sfx.PlayPothole();
        if (JuiceFx.instance != null) JuiceFx.instance.PotholeBurst(hitPoint);

        Vector2 dir = (carPos - hitPoint).normalized;
        if (dir == Vector2.zero) dir = car.velocity.sqrMagnitude > 0.01f ? car.velocity.normalized : Vector2.up;
        if (CameraManager.instance != null)
        {
            CameraManager.instance.AddTrauma(HitTrauma, HitTraumaDuration);
            CameraManager.instance.AddKick(dir * HitKick, Random.Range(-2.2f, 2.2f));
        }
        JuiceSettings.HapticLight();
    }
}
