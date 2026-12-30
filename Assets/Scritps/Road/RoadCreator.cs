using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Generates the endless road out of prefab pieces, keeps an arc-length map
/// of the active track, and places fuel stations and pursuit hazards.
/// </summary>
public class RoadCreator : MonoBehaviour, IGameStateController
{
    public static RoadCreator instance { get; private set; }

    [SerializeField] private Road[] roadPrefabs;
    [SerializeField] private LineRenderer[] pathPrefabs;
    [SerializeField] private RoadBlocker[] blockerPrefabs;
    [SerializeField] private GameObject fuleStationPrefab;
    [SerializeField] private Vector3 roadSize = Vector3.one;
    [Header("Moving taxi traffic")]
    [SerializeField] private Sprite taxiSprite;
    [SerializeField] private Sprite taxiFlashLightSprite;
    [SerializeField, Min(0.1f)] private float taxiCruiseSpeed = 4.5f;

    private const int TaxiStartPhase = 3;
    private const float TaxiLaneOffset = 1.22f;
    private const float TaxiMinSpawnAhead = 22f;
    private const float TaxiMaxSpawnAhead = 37f;
    private const float TaxiSpacing = 13f;
    private readonly List<TaxiTraffic> _taxis = new List<TaxiTraffic>();
    private float _taxiSpawnTimer;
    private int _taxiLaneIndex;
    private bool _reserveStraight;

    // --- Road building ------------------------------------------------------
    private const int MaxActiveRoads = 30;
    private const int MaxBuildAttempts = 24;
    private const float MenuRoadAhead = 20f;
    private const float PlayRoadAhead = 40f;
    private const int MaxPlayRoadsPerStep = 10;
    private const float CarArcHintWindow = 8f;

    // --- Stations -----------------------------------------------------------
    private const float FirstStationDistance = 17f;
    private const float FuelStationInterval = 28f;
    private const int StraightRoad = 0;
    private const float StationCoverDepth = 5.2f;
    private const float StationClearAheadRange = 7.2f;
    private const float EmergencyFuelThreshold = 0.35f;
    private const float MinimumStationSpacing = 21f;

    // --- Hazards ------------------------------------------------------------
    private const float PotholeLocalStart = 0.32f;
    private const float PotholeLocalEnd = 0.68f;
    private const float BlockerLocalStart = 0.35f;
    private const float BlockerLocalEnd = 0.70f;
    private const float HazardMinLocalArc = 2.8f;
    private const float HazardMaxLocalArc = 7.3f;
    private const float HazardUsableTail = 1.5f;
    private const float PotholeLateralRange = 1.15f;
    private const float BlockerLateralRange = 1.25f;
    private const float PotholeScale = 1.15f;
    private const float PotholeBaseChance = 0.35f;
    private const float PotholeChancePerPhase = 0.065f;
    private const float PotholeMaxChance = 0.8f;
    private const float BlockerBaseChance = 0.28f;
    private const float BlockerChancePerPhase = 0.04f;
    private const float BlockerMaxChance = 0.6f;

    public class HazardEntry
    {
        public GameObject gameObject;
        public float arc;
    }

    public class RoadInfo
    {
        public Road road;
        public Vector2[] world;
        public float[] cum;
        public float length;
        public float arcStart;
        public float arcEnd;
        public bool hasStation;
        public float stationArc;
        public GameObject stationObject;
        public readonly List<HazardEntry> hazards = new List<HazardEntry>();
    }

    private Transform startPoint;
    private Transform _runtimeRoot;
    private readonly List<RoadInfo> _active = new List<RoadInfo>();
    private readonly Dictionary<Road, RoadInfo> _infoByRoad = new Dictionary<Road, RoadInfo>();
    private readonly List<Transform> dengerRoad = new List<Transform>();
    private Vector2[][] paths;

    private long createdRoadCount;
    private float _trackArc;
    private float _carArc;
    private Vector2 _carTangent = Vector2.up;
    private bool _carArcValid;
    private float _lastStationArc = float.NegativeInfinity;
    private float _nextStationArc = -1f;
    private float _noHazardUntilArc;

    // --- Public state -------------------------------------------------------
    public float CarArc => _carArc;
    public Vector2 CarTangent => _carTangent;
    public bool CarArcValid => _carArcValid;
    public float NextStationArc => _nextStationArc;
    public IReadOnlyList<RoadInfo> ActiveRoads => _active;
    public long CreatedRoadCount => createdRoadCount;
    public int SpawnedPotholeCount { get; private set; }
    public int SpawnedBlockerCount { get; private set; }
    public int SpawnedFuelStationCount { get; private set; }

    private void Awake()
    {
        if (instance == null) instance = this;
        else
        {
            Destroy(this);
            return;
        }

        paths = new Vector2[pathPrefabs != null ? pathPrefabs.Length : 0][];
        for (int i = 0; i < paths.Length; i++)
        {
            LineRenderer lr = pathPrefabs[i];
            if (lr == null) { paths[i] = new Vector2[0]; continue; }
            var points = new Vector3[lr.positionCount];
            lr.GetPositions(points);
            paths[i] = new Vector2[points.Length];
            for (int j = 0; j < points.Length; j++) paths[i][j] = points[j];
        }

        GameObject rootGo = new GameObject("RoadRuntime");
        _runtimeRoot = rootGo.transform;
        _runtimeRoot.SetParent(transform, false);

        GameManager.OnInitializeGameStateController(this);
    }

    private void Start()
    {
        startPoint = transform;
        CreateRoad(5, 1);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        ClearTaxiTraffic();
        _infoByRoad.Clear();
        _active.Clear();
        dengerRoad.Clear();
        if (_runtimeRoot != null) Destroy(_runtimeRoot.gameObject);
        GameManager.OnDeleteGameStateController(this);
    }

    // =======================================================================
    //  Road building
    // =======================================================================
    /// <summary>
    /// Legacy entry point kept for save/mission hooks. Hazards and stations are
    /// now scheduled by arc length while the run is in Play.
    /// </summary>
    public void CreateRoad(int roadCount = 15, int roadMaxType = 10, int percentChanceOfMakingBlocks = 0, int percentChanceOfMakingFuleStation = 0)
    {
        if (startPoint == null || roadPrefabs == null || roadPrefabs.Length == 0) return;
        roadMaxType = Mathf.Clamp(roadMaxType, 1, roadPrefabs.Length);
        for (int i = 0; i < roadCount; i++)
        {
            if (!BuildOneRoad(roadMaxType)) break;
        }
    }

    private bool BuildOneRoad(int roadMaxType)
    {
        for (int attempt = 0; attempt < MaxBuildAttempts; attempt++)
        {
            if (startPoint == null) return false;

            // Reserve straights for both safe handoff and fuel stations.
            bool stationDue = _nextStationArc >= 0f && _trackArc >= _nextStationArc;
            int randomRoadType = (_reserveStraight && attempt < 8) || (stationDue && attempt == 0) ? StraightRoad : Random.Range(0, roadMaxType);
            Road prefab = roadPrefabs[Mathf.Clamp(randomRoadType, 0, roadPrefabs.Length - 1)];
            if (prefab == null) continue;

            Road road = Instantiate(prefab, startPoint.position,
                Quaternion.Euler(0f, 0f, Mathf.Round(startPoint.eulerAngles.z)), transform);
            road.transform.localScale = roadSize;

            if (Random.Range(0, 2) == 1) FlipRoadX(road);

            float preFlipZ = road.endPoint.eulerAngles.z;
            bool preFlipFlipped = Mathf.Abs(Mathf.DeltaAngle(preFlipZ, 180f)) < 0.5f;
            if (preFlipFlipped || road.endPoint.position.y < road.transform.position.y)
                FlipRoadX(road);

            float endZ = road.endPoint.eulerAngles.z;
            bool conflict = false;
            for (int j = dengerRoad.Count - 1; j >= 0; j--)
            {
                Transform danger = dengerRoad[j];
                if (danger == null)
                {
                    dengerRoad.RemoveAt(j);
                    continue;
                }
                if (Mathf.Abs(road.endPoint.position.y - danger.position.y) > 21f)
                {
                    dengerRoad.RemoveAt(j);
                    continue;
                }
            }

            if (Mathf.Abs(Mathf.DeltaAngle(endZ, 0f)) > 0.5f)
            {
                for (int j = 0; j < dengerRoad.Count; j++)
                {
                    Transform danger = dengerRoad[j];
                    if (danger == null) continue;
                    float dangerZ = danger.eulerAngles.z;
                    bool zDifferent = Mathf.Abs(Mathf.DeltaAngle(endZ, dangerZ)) > 1f;
                    if (zDifferent && Mathf.Abs(road.endPoint.position.x - danger.position.x) < 12f)
                    {
                        conflict = true;
                        break;
                    }
                }
            }

            if (conflict)
            {
                Destroy(road.gameObject);
                continue;
            }

            if (Mathf.Abs(Mathf.DeltaAngle(endZ, 90f)) < 1f || Mathf.Abs(Mathf.DeltaAngle(endZ, 270f)) < 1f)
                dengerRoad.Add(road.endPoint);

            RoadInfo info = BuildRoadInfo(road);
            if (info == null)
            {
                Destroy(road.gameObject);
                continue;
            }

            info.arcStart = _trackArc;
            info.arcEnd = info.arcStart + info.length;
            _trackArc = info.arcEnd;
            _active.Add(info);
            _infoByRoad[road] = info;
            startPoint = road.endPoint;
            createdRoadCount++;
            if (randomRoadType == 0) _reserveStraight = false;

            EvictOldRoads();

            if (GameManager.gameState == GameState.Play)
            {
                TryPlaceNextStation();
                if (!info.hasStation) SpawnHazardOnRoad(info);
            }
            return true;
        }
        return false;
    }

    private static void FlipRoadX(Road road)
    {
        Vector3 scale = road.transform.localScale;
        scale.x = -scale.x;
        road.transform.localScale = scale;
    }

    private RoadInfo BuildRoadInfo(Road road)
    {
        int type = Mathf.Clamp(road.roadTypeIndex, 0, paths.Length - 1);
        Vector2[] local = paths.Length > 0 ? paths[type] : null;
        if (local == null || local.Length < 2) return null;

        Vector2[] world = new Vector2[local.Length];
        float[] cum = new float[local.Length];
        Transform rt = road.transform;
        for (int i = 0; i < local.Length; i++)
        {
            world[i] = rt.TransformPoint(new Vector3(local[i].x, local[i].y, 0f));
            if (i > 0) cum[i] = cum[i - 1] + Vector2.Distance(world[i - 1], world[i]);
        }

        float length = cum[cum.Length - 1];
        if (length < 0.05f) return null;

        return new RoadInfo
        {
            road = road,
            world = world,
            cum = cum,
            length = length
        };
    }

    private void EvictOldRoads()
    {
        while (_active.Count > MaxActiveRoads)
        {
            RoadInfo oldest = _active[0];
            _active.RemoveAt(0);
            DropRoadInfo(oldest);
        }
    }

    private void DropRoadInfo(RoadInfo info)
    {
        if (info == null) return;
        ClearHazardsOnRoad(info);
        DestroyStation(info);
        if (info.road != null)
        {
            _infoByRoad.Remove(info.road);
            Destroy(info.road.gameObject);
        }
    }

    private void FixedUpdate()
    {
        Car car = Car.instance;
        if (car != null)
        {
            _carArc = TrackArc(car.transform.position, _carArc, CarArcHintWindow);
            _carArcValid = _active.Count > 0;
            if (_carArcValid) EvaluateTrackArc(_carArc, out _carTangent);
            else _carTangent = Vector2.up;
        }

        if (startPoint == null || car == null) return;

        if (GameManager.gameState == GameState.Menu)
        {
            if (Vector2.Distance(startPoint.position, car.transform.position) < MenuRoadAhead)
                CreateRoad(1, 1);
        }
        else if (GameManager.gameState == GameState.Play)
        {
            int built = 0;
            while (built < MaxPlayRoadsPerStep &&
                   Vector2.Distance(startPoint.position, car.transform.position) < PlayRoadAhead)
            {
                CreateRoad(1, roadPrefabs != null ? roadPrefabs.Length : 1);
                built++;
            }

            if (_nextStationArc < 0f && _carArcValid)
                _nextStationArc = _carArc + FirstStationDistance;

            if (car.fule < EmergencyFuelThreshold && _lastStationArc + StationCoverDepth < _carArc)
            {
                float earliest = Mathf.Max(_lastStationArc + MinimumStationSpacing, _carArc + 8f);
                _nextStationArc = Mathf.Min(_nextStationArc, earliest);
            }
            TryPlaceNextStation();
            TickTaxiTraffic(car);
        }
    }

    // =======================================================================
    //  Arc-length path queries
    // =======================================================================
    private Vector2 PointAtLocalArc(RoadInfo info, float localArc, out Vector2 tangent)
    {
        if (info == null || info.world == null || info.world.Length < 2)
        {
            tangent = Vector2.up;
            return info != null && info.road != null ? (Vector2)info.road.transform.position : Vector2.zero;
        }

        localArc = Mathf.Clamp(localArc, 0f, info.length);
        int i1 = 1;
        while (i1 < info.cum.Length - 1 && info.cum[i1] < localArc) i1++;
        int i0 = i1 - 1;
        float segLen = info.cum[i1] - info.cum[i0];
        float t = segLen > 0.0001f ? Mathf.Clamp01((localArc - info.cum[i0]) / segLen) : 0f;
        Vector2 a = info.world[i0];
        Vector2 b = info.world[i1];
        Vector2 ab = b - a;
        tangent = ab.sqrMagnitude > 0.000001f ? ab.normalized : Vector2.up;
        return Vector2.Lerp(a, b, t);
    }

    public Vector2 EvaluateTrackArc(float arc, out Vector2 tangent)
    {
        if (_active.Count == 0)
        {
            tangent = Vector2.up;
            return Vector2.zero;
        }

        RoadInfo chosen = _active[_active.Count - 1];
        if (arc <= _active[0].arcStart) chosen = _active[0];
        else if (arc < _active[_active.Count - 1].arcEnd)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                if (arc <= _active[i].arcEnd)
                {
                    chosen = _active[i];
                    break;
                }
            }
        }
        return PointAtLocalArc(chosen, arc - chosen.arcStart, out tangent);
    }

    /// <summary>A smoothed, directed centre-line frame. Positive turn = left,
    /// including when road prefabs are mirrored or rotated.</summary>
    public bool TryGetRoadFrame(float arc, out Vector2 center, out Vector2 tangent, out float signedTurn)
    {
        center = EvaluateTrackArc(arc, out tangent);
        signedTurn = 0f;
        if (_active.Count == 0) return false;
        tangent = SmoothTangent(arc);
        signedTurn = Vector2.SignedAngle(SmoothTangent(arc - 2f), SmoothTangent(arc + 2f));
        return true;
    }

    private Vector2 SmoothTangent(float arc)
    {
        Vector2 a = EvaluateTrackArc(arc - 0.45f, out _);
        Vector2 b = EvaluateTrackArc(arc + 0.45f, out Vector2 fallback);
        Vector2 span = b - a;
        return span.sqrMagnitude > 0.0001f ? span.normalized : fallback;
    }

    /// <summary>Release control only at the start of a clear straight
    /// corridor with enough reaction distance for a human driver.</summary>
    public bool IsSafeHandoff(float arc)
    {
        if (_active.Count == 0 || arc + 5.2f > _active[_active.Count - 1].arcEnd) return false;
        RoadInfo straight = null;
        foreach (RoadInfo info in _active)
            if (arc >= info.arcStart && arc < info.arcEnd) { straight = info; break; }
        if (straight == null || straight.road == null || straight.road.roadTypeIndex != StraightRoad ||
            arc - straight.arcStart > 2.2f) return false;
        Vector2 first = SmoothTangent(arc);
        for (float d = 0f; d <= 5.2f; d += 0.65f)
        {
            if (RoadTypeAtArc(arc + d) == 4 || Vector2.Angle(first, SmoothTangent(arc + d)) > 6f)
                return false;
        }
        foreach (RoadInfo info in _active)
            foreach (HazardEntry hazard in info.hazards)
                if (hazard != null && hazard.gameObject != null && hazard.arc >= arc - 0.8f &&
                    hazard.arc <= arc + 6f) return false;
        foreach (TaxiTraffic taxi in _taxis)
            if (taxi != null && taxi.Arc >= arc - 1.6f && taxi.Arc <= arc + 7f) return false;
        return true;
    }

    public void ReserveStraightForHandoff(float arc)
    {
        // Use natural straights first; if none is available in the next stretch,
        // bias the road generator toward a new straight piece, avoiding a long
        // uncontrolled chain of corners.
        for (float d = 0f; d <= 22f; d += 1f)
        {
            if (IsSafeHandoff(arc + d)) { _reserveStraight = false; return; }
        }
        _reserveStraight = true;
    }

    public void CancelStraightReservation() => _reserveStraight = false;

    public int RoadTypeAtArc(float arc)
    {
        for (int i = 0; i < _active.Count; i++)
            if (arc <= _active[i].arcEnd && _active[i].road != null)
                return _active[i].road.roadTypeIndex;
        return -1;
    }

    // Road 4 passes underneath itself on its first vertical leg. The prefab's
    // floor-change trigger is near local y=9.79 (approximately 9.5 arc units).
    // Sampling the arc prevents a vehicle on the crossing from selecting the
    // wrong floor solely because it occupies the same XY position.
    public bool IsLowerTrackAtArc(float arc)
    {
        for (int i = 0; i < _active.Count; i++)
        {
            RoadInfo info = _active[i];
            if (arc > info.arcEnd || info.road == null) continue;
            return info.road.roadTypeIndex == 4 && arc - info.arcStart < 9.5f;
        }
        return false;
    }

    public Vector2 EvaluateRoad(Road road, float localArc, out Vector2 tangent)
    {
        if (road != null && _infoByRoad.TryGetValue(road, out RoadInfo info))
            return PointAtLocalArc(info, localArc, out tangent);
        tangent = Vector2.up;
        return road != null ? (Vector2)road.transform.position : Vector2.zero;
    }

    private float NearestArcOnInfo(RoadInfo info, Vector2 pos, out float sqrDist, float minArc = float.NegativeInfinity, float maxArc = float.PositiveInfinity)
    {
        float bestDist = float.MaxValue;
        float bestArc = info.arcStart;
        for (int i = 0; i < info.world.Length - 1; i++)
        {
            float segStart = info.arcStart + info.cum[i];
            float segEnd = info.arcStart + info.cum[i + 1];
            if (segEnd < minArc || segStart > maxArc) continue;
            Vector2 a = info.world[i];
            Vector2 b = info.world[i + 1];
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;
            float t = len2 > 0.000001f ? Mathf.Clamp01(Vector2.Dot(pos - a, ab) / len2) : 0f;
            float length = segEnd - segStart;
            if (length > 0.0001f)
                t = Mathf.Clamp(t, Mathf.Clamp01((minArc - segStart) / length),
                    Mathf.Clamp01((maxArc - segStart) / length));
            Vector2 q = a + ab * t;
            float d = (pos - q).sqrMagnitude;
            if (d < bestDist)
            {
                bestDist = d;
                bestArc = info.arcStart + Mathf.Lerp(info.cum[i], info.cum[i + 1], t);
            }
        }
        sqrDist = bestDist;
        return bestArc;
    }

    public float TrackArc(Vector2 pos, float hintArc, float window)
    {
        if (_active.Count == 0) return hintArc;
        window = Mathf.Max(0f, window);
        float minArc = hintArc - window;
        float maxArc = hintArc + window;

        bool found = false;
        float bestDist = float.MaxValue;
        float bestArc = hintArc;

        // Pass 1: nearby arc segments around the hint. A zero window is
        // an explicit global lookup (initial placement).
        for (int i = 0; window > 0f && i < _active.Count; i++)
        {
            RoadInfo info = _active[i];
            if (info.arcEnd < minArc || info.arcStart > maxArc) continue;
            float arc = NearestArcOnInfo(info, pos, out float d, minArc, maxArc);
            if (d < bestDist) { bestDist = d; bestArc = arc; found = true; }
        }

        float passOneMaxDist = 4f;
        if (found && bestDist <= passOneMaxDist * passOneMaxDist) return bestArc;

        // Pass 2: global fallback (initial placement / teleports).
        bestDist = float.MaxValue;
        found = false;
        for (int i = 0; i < _active.Count; i++)
        {
            float arc = NearestArcOnInfo(_active[i], pos, out float d);
            if (d < bestDist) { bestDist = d; bestArc = arc; found = true; }
        }
        return found ? bestArc : hintArc;
    }

    public bool SamplePath(Vector2 position, float lookAhead, out Vector2 target, out Vector2 tangent)
    {
        if (_active.Count == 0)
        {
            target = position;
            tangent = Vector2.up;
            return false;
        }
        float arc = TrackArc(position, _carArc, CarArcHintWindow);
        float targetArc = arc + Mathf.Max(0f, lookAhead);
        target = EvaluateTrackArc(targetArc, out tangent);
        return true;
    }

    // =======================================================================
    //  Moving traffic
    // =======================================================================
    private void TickTaxiTraffic(Car car)
    {
        if (!_carArcValid || _active.Count == 0) return;
        float dt = Time.fixedDeltaTime;
        float firstArc = _active[0].arcStart;
        float lastArc = _active[_active.Count - 1].arcEnd;
        for (int i = _taxis.Count - 1; i >= 0; i--)
        {
            TaxiTraffic taxi = _taxis[i];
            if (taxi == null || taxi.Arc < firstArc || taxi.Arc > lastArc - 1f ||
                (taxi.Arc < _carArc - 15f && !IsTrafficVisible(taxi.transform.position)) ||
                taxi.Arc < _carArc - 45f)
            {
                if (taxi != null)
                {
                    taxi.gameObject.SetActive(false);
                    Destroy(taxi.gameObject);
                }
                _taxis.RemoveAt(i);
                continue;
            }
            taxi.Tick(dt);
        }

        int phase = PursuitDirector.instance != null ? PursuitDirector.instance.Phase : 1;
        if (phase < TaxiStartPhase || taxiSprite == null || car.IsPhaseAutopilot || !car.isEngineOn) return;
        int desired = phase >= 7 ? 3 : phase >= 5 ? 2 : 1;
        if (_taxis.Count >= desired) return;
        _taxiSpawnTimer -= dt;
        if (_taxiSpawnTimer > 0f) return;
        _taxiSpawnTimer = 0.7f; // retry later if no fair spawn slot is available

        for (float distance = TaxiMinSpawnAhead; distance <= TaxiMaxSpawnAhead; distance += 2.5f)
        {
            float arc = _carArc + distance;
            if (arc > lastArc - 4f || RoadTypeAtArc(arc) == 4) continue;
            if (!TryGetRoadFrame(arc, out Vector2 center, out Vector2 tangent, out float turn) ||
                Mathf.Abs(turn) > 35f) continue;
            bool spaced = true;
            foreach (TaxiTraffic taxi in _taxis)
            {
                if (taxi != null && Mathf.Abs(taxi.Arc - arc) < TaxiSpacing) { spaced = false; break; }
            }
            if (!spaced || !TaxiSpawnClear(arc)) continue;
            float lane = (_taxiLaneIndex % 2 == 0 ? 1f : -1f) * TaxiLaneOffset;
            Vector2 spawn = center + new Vector2(tangent.y, -tangent.x) * lane;
            if (Vector2.Distance(spawn, car.transform.position) < 12f || IsTrafficVisible(spawn)) continue;

            TaxiTraffic spawned = TaxiTraffic.Spawn(this, _runtimeRoot, taxiSprite, taxiFlashLightSprite,
                arc, lane, taxiCruiseSpeed);
            if (spawned == null) return;
            _taxis.Add(spawned);
            _taxiLaneIndex++;
            _taxiSpawnTimer = 2.5f;
            return;
        }
    }

    private static bool IsTrafficVisible(Vector2 position)
    {
        Camera cam = Camera.main;
        if (cam == null) return false;
        Vector3 viewport = cam.WorldToViewportPoint(position);
        return viewport.z > 0f && viewport.x > -0.15f && viewport.x < 1.15f &&
            viewport.y > -0.15f && viewport.y < 1.15f;
    }

    private bool TaxiSpawnClear(float arc)
    {
        foreach (RoadInfo info in _active)
        {
            if (info.hasStation && arc >= info.stationArc - 4f &&
                arc <= info.stationArc + StationCoverDepth + 4f) return false;
            foreach (HazardEntry hazard in info.hazards)
                if (hazard != null && hazard.gameObject != null && Mathf.Abs(hazard.arc - arc) < 5f) return false;
        }
        return true;
    }

    private void ClearTaxiTraffic()
    {
        foreach (TaxiTraffic taxi in _taxis)
        {
            if (taxi == null) continue;
            taxi.gameObject.SetActive(false);
            Destroy(taxi.gameObject);
        }
        _taxis.Clear();
        _taxiSpawnTimer = 0f;
        _taxiLaneIndex = 0;
        _reserveStraight = false;
    }

    // =======================================================================
    //  Fuel stations
    // =======================================================================
    private void TryPlaceNextStation()
    {
        if (_nextStationArc < 0f || _active.Count == 0 || fuleStationPrefab == null) return;

        foreach (RoadInfo info in _active)
        {
            if (info.hasStation || info.road.roadTypeIndex != StraightRoad) continue;
            if (info.arcStart < _nextStationArc || info.arcStart < _carArc + 6f) continue;
            if (info.length < StationCoverDepth) continue;

            // The prefab's artwork is already centred 3.37 units ahead of its root.
            PlaceStation(info, info.arcStart);
            _lastStationArc = info.arcStart;
            _nextStationArc = _lastStationArc + FuelStationInterval;
            return;
        }
    }

    private void PlaceStation(RoadInfo info, float globalArc)
    {
        if (info == null || fuleStationPrefab == null) return;
        // Keep the station approach clear of hazards that were pre-spawned ahead.
        ClearHazardsOnRoad(info);
        ClearHazardsAhead(globalArc - 0.5f, StationClearAheadRange);
        _noHazardUntilArc = Mathf.Max(_noHazardUntilArc, globalArc + StationCoverDepth + 1f);
        float localArc = Mathf.Clamp(globalArc - info.arcStart, 0f, info.length);
        Vector2 point = PointAtLocalArc(info, localArc, out Vector2 tangent);
        float angle = Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg - 90f;
        GameObject go = Instantiate(fuleStationPrefab, new Vector3(point.x, point.y, 0f),
            Quaternion.Euler(0f, 0f, angle), _runtimeRoot);
        go.name = "FuelStation_" + Mathf.RoundToInt(globalArc);
        go.tag = "FuelStation";

        // The child artwork carries a legacy capsule. Only the lane-wide box grants fuel.
        foreach (Collider2D child in go.GetComponentsInChildren<Collider2D>(true))
            if (child.gameObject != go) child.enabled = false;

        BoxCollider2D trigger = go.GetComponent<BoxCollider2D>();
        if (trigger == null) trigger = go.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        trigger.size = new Vector2(4.6f, StationCoverDepth);
        trigger.offset = new Vector2(0f, info.length * 0.5f);

        info.hasStation = true;
        info.stationArc = globalArc;
        info.stationObject = go;
        SpawnedFuelStationCount++;
    }

    private void DestroyStation(RoadInfo info)
    {
        if (info == null) return;
        if (info.stationObject != null)
        {
            info.stationObject.SetActive(false);
            Destroy(info.stationObject);
        }
        info.stationObject = null;
        info.hasStation = false;
        info.stationArc = 0f;
    }

    // =======================================================================
    //  Potholes & road blockers
    // =======================================================================
    private void SpawnHazardOnRoad(RoadInfo info)
    {
        if (info == null || InfoHasHazard(info)) return;
        ScoreManager score = ScoreManager.instance;
        if (score == null || score.Phase < PursuitDirector.PotholePhase) return;
        if (PursuitDirector.instance != null && PursuitDirector.instance.IsRushActive) return;

        int phase = score.Phase;
        float potholeChance = Mathf.Min(PotholeMaxChance, PotholeBaseChance + PotholeChancePerPhase * (phase - 2));
        if (Random.value <= potholeChance)
        {
            float arc = PickHazardLocalArc(info, PotholeLocalStart, PotholeLocalEnd);
            if (info.arcStart + arc >= _noHazardUntilArc) SpawnPothole(info, arc);
            return;
        }

        float blockerChance = Mathf.Min(BlockerMaxChance, BlockerBaseChance + BlockerChancePerPhase * phase);
        if (Random.value <= blockerChance)
        {
            float arc = PickHazardLocalArc(info, BlockerLocalStart, BlockerLocalEnd);
            if (info.arcStart + arc >= _noHazardUntilArc) SpawnBlocker(info, arc);
        }
    }

    private static bool InfoHasHazard(RoadInfo info)
    {
        for (int i = 0; i < info.hazards.Count; i++)
        {
            if (info.hazards[i] != null && info.hazards[i].gameObject != null) return true;
        }
        return false;
    }

    private static float PickHazardLocalArc(RoadInfo info, float startFraction, float endFraction)
    {
        float lo = info.length * startFraction;
        float hi = info.length * endFraction;
        float maxUsable = Mathf.Max(lo, Mathf.Min(HazardMaxLocalArc, info.length - HazardUsableTail));
        return Mathf.Clamp(Random.Range(lo, hi), HazardMinLocalArc, maxUsable);
    }

    private Vector2 HazardWorldPoint(RoadInfo info, float localArc, float lateralRange)
    {
        Vector2 point = PointAtLocalArc(info, localArc, out Vector2 tangent);
        Vector2 right = new Vector2(tangent.y, -tangent.x);
        return point + right * Random.Range(-lateralRange, lateralRange);
    }

    private void SpawnPothole(RoadInfo info, float localArc)
    {
        if (blockerPrefabs == null || blockerPrefabs.Length == 0 || blockerPrefabs[0] == null) return;
        Vector2 pos = HazardWorldPoint(info, localArc, PotholeLateralRange);
        RoadBlocker prefab = blockerPrefabs[0];
        RoadBlocker instance = Instantiate(prefab, new Vector3(pos.x, pos.y, 0f),
            Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)), _runtimeRoot);
        GameObject go = instance.gameObject;
        go.name = "Pothole";
        go.transform.localScale = Vector3.one * PotholeScale;

        RoadBlocker blocker = go.GetComponent<RoadBlocker>();
        if (blocker != null)
        {
            blocker.enabled = false;
            Destroy(blocker);
        }
        go.tag = "Untagged";
        if (go.GetComponent<Pothole>() == null) go.AddComponent<Pothole>();

        info.hazards.Add(new HazardEntry { gameObject = go, arc = info.arcStart + localArc });
        SpawnedPotholeCount++;
    }

    private void SpawnBlocker(RoadInfo info, float localArc)
    {
        if (blockerPrefabs == null || blockerPrefabs.Length < 2) return;
        int variantCount = Mathf.Max(1, Mathf.Min(2, blockerPrefabs.Length - 1));
        int index = 1 + Random.Range(0, variantCount);
        if (index >= blockerPrefabs.Length) index = blockerPrefabs.Length - 1;
        RoadBlocker prefab = blockerPrefabs[index];
        if (prefab == null) return;

        Vector2 pos = HazardWorldPoint(info, localArc, BlockerLateralRange);
        RoadBlocker instance = Instantiate(prefab, new Vector3(pos.x, pos.y, 0f),
            Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)), _runtimeRoot);
        instance.transform.localScale = Vector3.one * Random.Range(0.85f, 1.15f);
        info.hazards.Add(new HazardEntry { gameObject = instance.gameObject, arc = info.arcStart + localArc });
        SpawnedBlockerCount++;
    }

    public void ClearHazardsAhead(float fromArc, float range)
    {
        float toArc = fromArc + Mathf.Max(0f, range);
        for (int r = 0; r < _active.Count; r++)
        {
            List<HazardEntry> hazards = _active[r].hazards;
            for (int i = hazards.Count - 1; i >= 0; i--)
            {
                HazardEntry h = hazards[i];
                if (h == null || h.gameObject == null) { hazards.RemoveAt(i); continue; }
                if (h.arc < fromArc || h.arc > toArc) continue;
                h.gameObject.SetActive(false);
                Destroy(h.gameObject);
                hazards.RemoveAt(i);
            }
        }
    }

    public void ClearHazardsOnRoad(RoadInfo info)
    {
        if (info == null) return;
        List<HazardEntry> hazards = info.hazards;
        for (int i = hazards.Count - 1; i >= 0; i--)
        {
            HazardEntry h = hazards[i];
            if (h != null && h.gameObject != null)
            {
                h.gameObject.SetActive(false);
                Destroy(h.gameObject);
            }
            hazards.RemoveAt(i);
        }
    }

    // =======================================================================
    //  Legacy helpers & game-state hooks
    // =======================================================================
    public Vector2 GetNearestPoint(Vector2 pos, ref Vector2Int lastIndex)
    {
        if (_active.Count == 0) return pos;
        float window = Mathf.Max(CarArcHintWindow, lastIndex.x >= 0 ? 14f : CarArcHintWindow);
        float arc = TrackArc(pos, _carArc, window);
        Vector2 result = EvaluateTrackArc(arc, out Vector2 tangent);
        lastIndex.x = Mathf.Clamp(Mathf.RoundToInt(arc), 0, int.MaxValue);
        lastIndex.y = tangent.y >= 0f ? 1 : -1;
        return result;
    }

    #region IGameController
    public void OnInitializeAction(GameState previousState)
    {
    }

    public void OnMenuAction(GameState previousState)
    {
        _lastStationArc = float.NegativeInfinity;
        ClearTaxiTraffic();
        _nextStationArc = -1f;
        _noHazardUntilArc = 0f;
    }

    public void OnPlayAction(GameState previousState)
    {
        if (_nextStationArc < 0f)
            _nextStationArc = _carArc + FirstStationDistance;

        if (previousState != GameState.Contnue)
        {
            _noHazardUntilArc = 0f;
            TryPlaceNextStation();
        }
    }

    public void OnWaitForLoseAction(GameState previousState)
    {
    }

    public void OnShowAdAction(GameState previousState)
    {
    }

    public void OnContnueAction(GameState previousState)
    {
        ClearTaxiTraffic();
    }

    public void OnFinishAction(GameState previousState)
    {
        ClearTaxiTraffic();
    }

    public void OnRestartAction(GameState previousState)
    {
        _lastStationArc = float.NegativeInfinity;
        ClearTaxiTraffic();
        _nextStationArc = -1f;
        _noHazardUntilArc = 0f;
    }
    #endregion
}
