using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spawns, recycles and steers the pursuing police cars. Adds a shared
/// pursuit pressure value driven by pothole heat, which makes chasers faster
/// and pulls them toward the player's trail.
/// </summary>
public class PoliceCenter : MonoBehaviour, IGameStateController
{
    public static PoliceCenter instance { get; private set; }

    private const float ChaserTrailStart = 5f;
    private const float ChaserTrailStep = 2.4f;
    private const int MaxActiveChasers = 3;

    [SerializeField] private Police[] policePrefab;
    [SerializeField] private List<Police> polices = new List<Police>();

    private float _pressure;

    public float Pressure => _pressure;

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

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        GameManager.OnDeleteGameStateController(this);
    }

    private Police GetPrefab()
    {
        if (policePrefab == null) return null;
        for (int i = 0; i < policePrefab.Length; i++)
        {
            if (policePrefab[i] != null) return policePrefab[i];
        }
        return null;
    }

    public void InstenceNewPolice(Vector2 position, int count)
    {
        Car car = Car.instance;
        if (car != null)
        {
            // The loss sequence extends the existing pursuit instead of
            // stacking a second group on the same spot.
            EnsureChasers(car, Mathf.Clamp(count, 0, MaxActiveChasers));
            return;
        }

        Police prefab = GetPrefab();
        if (prefab == null) return;
        for (int i = 0; i < Mathf.Min(count, MaxActiveChasers); i++)
        {
            Police spawned = Instantiate(prefab, position - Vector2.up * i * ChaserTrailStep,
                Quaternion.identity, transform);
            if (spawned != null) polices.Add(spawned);
        }
    }

    /// <summary>Keeps the requested number of police on the road behind the car.</summary>
    public void EnsureChasers(Car car, int desired)
    {
        if (car == null || desired <= 0) return;
        Police prefab = GetPrefab();
        if (prefab == null) return;
        if (polices == null) polices = new List<Police>();

        for (int i = polices.Count - 1; i >= 0; i--)
            if (polices[i] == null) polices.RemoveAt(i);

        int active = 0;
        int occupiedSlots = 0;
        for (int i = 0; i < polices.Count; i++)
        {
            Police police = polices[i];
            if (police == null || !police.isActiveAndEnabled) continue;
            active++;
            if (police.Slot >= 0) occupiedSlots |= 1 << police.Slot;
        }

        desired = Mathf.Clamp(desired, 0, MaxActiveChasers);
        RoadCreator road = RoadCreator.instance;
        bool initialPack = active == 0;
        for (int slot = 0; slot < desired; slot++)
        {
            if ((occupiedSlots & (1 << slot)) != 0 || active >= desired) continue;
            float gap = ChaserTrailStart + slot * ChaserTrailStep;
            Vector2 pos = (Vector2)car.transform.position - (Vector2)car.transform.up * gap;
            Vector2 tangent = car.transform.up;
            float initialArc = 0f;
            bool arcValid = road != null && road.ActiveRoads.Count > 0;
            if (arcValid)
            {
                float carArc = road.TrackArc(car.transform.position, road.CarArc, 12f);
                // Later reinforcements approach from behind the normal
                // gameplay camera instead of appearing next to the player.
                float spawnGap = initialPack ? gap : Mathf.Max(gap, 14f + slot * ChaserTrailStep);
                // The initial pack should be visible behind the player. A
                // replacement/reinforcement spawns farther back, not inside it.
                if (carArc - road.ActiveRoads[0].arcStart < gap - 0.2f) continue;
                initialArc = Mathf.Max(road.ActiveRoads[0].arcStart, carArc - spawnGap);
                pos = road.EvaluateTrackArc(initialArc, out tangent);
            }

            float angle = Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg - 90f;
            Police spawned = Instantiate(prefab, new Vector3(pos.x, pos.y, 0f),
                Quaternion.Euler(0f, 0f, angle), transform);
            if (spawned == null) continue;
            spawned.ConfigurePursuit(slot, gap, initialArc, arcValid);
            foreach (Police other in polices) spawned.IgnoreChaser(other);
            polices.Add(spawned);
            active++;
            occupiedSlots |= 1 << slot;
        }
    }

    /// <summary>Apply pressure continuously through speed and following distance.</summary>
    public void OnPotholePressure(float pressure, Vector2 carPos)
    {
        // Never teleport a visible police car towards the player's car.
        SetPursuitPressure(pressure);
    }

    public void SetPursuitPressure(float pressure)
    {
        _pressure = Mathf.Clamp01(pressure);
    }

    public void BreakAll()
    {
        _pressure = 0f;
        Car car = Car.instance;
        for (int i = 0; i < polices.Count; i++)
        {
            Police police = polices[i];
            if (police == null || !police.enabled) continue;
            police.enabled = false;
            Destroy(police.gameObject, 2f);
            Rigidbody2D body = police.GetComponent<Rigidbody2D>();
            if (body == null || car == null) continue;
            Vector2 away = ((Vector2)police.transform.position - (Vector2)car.transform.position).normalized;
            body.AddForce(away * 30f, ForceMode2D.Impulse);
        }
    }

    /// <summary>Destroys every spawned police car and clears the registry.</summary>
    public void ClearAll()
    {
        _pressure = 0f;
        for (int i = 0; i < polices.Count; i++)
        {
            Police police = polices[i];
            if (police == null) continue;
            police.gameObject.SetActive(false);
            Destroy(police.gameObject);
        }
        polices.Clear();
    }

    public void I_AM_DEAD(Police police)
    {
        polices.Remove(police);
    }

    #region IGameController
    public void OnInitializeAction(GameState previousState)
    {
    }

    public void OnMenuAction(GameState previousState)
    {
        ClearAll();
    }

    public void OnPlayAction(GameState previousState)
    {
        _pressure = 0f;
        if (previousState != GameState.Contnue) ClearAll();
    }

    public void OnWaitForLoseAction(GameState previousState)
    {
        _pressure = 0f;
    }

    public void OnShowAdAction(GameState previousState)
    {
        _pressure = 0f;
    }

    public void OnContnueAction(GameState previousState)
    {
        BreakAll();
    }

    public void OnFinishAction(GameState previousState)
    {
        ClearAll();
    }

    public void OnRestartAction(GameState previousState)
    {
        ClearAll();
    }
    #endregion
}
