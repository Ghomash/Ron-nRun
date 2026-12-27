using System.Collections;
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

    private const float PressureSpeedBonus = 4.2f;
    private const float PressureAccelFactor = 0.55f;
    private const float PotholeSnapDistance = 5.5f;
    private const float PotholeSnapAmount = 3f;
    private const float ChaserTrailStart = 5f;
    private const float ChaserTrailStep = 2f;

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
        Police prefab = GetPrefab();
        if (prefab == null) return;
        if (polices == null) polices = new List<Police>();

        for (int i = 0; i < count; i++)
        {
            Police spawned = Instantiate(prefab, position, Quaternion.identity, this.transform);
            if (spawned != null) polices.Add(spawned);
        }
    }

    /// <summary>Keeps at least the desired number of active chasers on the car's trail.</summary>
    public void EnsureChasers(Car car, int desired)
    {
        if (car == null || desired <= 0) return;
        Police prefab = GetPrefab();
        if (prefab == null) return;
        if (polices == null) polices = new List<Police>();

        for (int i = polices.Count - 1; i >= 0; i--)
        {
            if (polices[i] == null) polices.RemoveAt(i);
        }

        int active = 0;
        for (int i = 0; i < polices.Count; i++)
        {
            Police p = polices[i];
            if (p != null && p.enabled) active++;
        }

        int missing = desired - active;
        for (int i = 0; i < missing; i++)
        {
            Vector2 pos = car.GetTrailPointBehindCar(ChaserTrailStart + (active + i) * ChaserTrailStep);
            Police spawned = Instantiate(prefab, new Vector3(pos.x, pos.y, 0f),
                Quaternion.identity, this.transform);
            if (spawned != null) polices.Add(spawned);
        }
    }

    /// <summary>Snaps nearby chasers forward along the trail when a pothole is hit.</summary>
    public void OnPotholePressure(float pressure, Vector2 carPos)
    {
        _pressure = Mathf.Clamp01(pressure);
        Car car = Car.instance;
        if (car == null) return;

        float snap = PotholeSnapAmount * _pressure;
        for (int i = 0; i < polices.Count; i++)
        {
            Police police = polices[i];
            if (police == null || !police.enabled) continue;
            if (Vector2.Distance(police.transform.position, carPos) <= PotholeSnapDistance) continue;
            police.SnapTowards(car.GetTrailPointBehindCar(3f), snap);
        }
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
