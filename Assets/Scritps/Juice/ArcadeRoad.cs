using UnityEngine;

// Road coins share a fixed pool. Collecting a coin immediately removes it
// from pickup checks, even while its visual is still flying to the car.
public sealed class ArcadeRoad : MonoBehaviour
{
    const float GroupSpacing = 14f;
    const float CoinSpacing = 1.7f;
    const float CoinScale = 1.05f;
    const float CollectDuration = .26f;
    const float HopHeight = .85f;
    const float PopScale = 1.45f;
    const float ChainWindow = .55f;
    const int SparkCount = 8;
    const float FirstGroupDistance = 16f;
    const float SideHop = 1.15f;

    class Slot
    {
        public SpriteRenderer image;
        public float arc;
        public float remaining;
        public Vector3 origin;
    }

    readonly Slot[] pool = new Slot[18];
    Sprite coin;
    int cursor, chain;
    float nextGroup, lastPickup;
    bool running, dirty;

    void Start()
    {
        var atlas = Resources.Load<Texture2D>("ArcadeAtlas");
        if (atlas == null)
        {
            enabled = false;
            return;
        }

        int width = atlas.width / 4;
        int height = atlas.height / 4;
        var rect = new Rect(2, 3 * height + 2, width - 4, height - 4);
        coin = Sprite.Create(atlas, rect, Vector2.one * .5f, width, 0, SpriteMeshType.FullRect);
        for (int i = 0; i < pool.Length; i++)
        {
            var obj = new GameObject("Road coin");
            obj.transform.SetParent(transform, false);
            var image = obj.AddComponent<SpriteRenderer>();
            image.sprite = coin;
            image.enabled = false;
            pool[i] = new Slot { image = image };
        }
    }

    void Flush()
    {
        if (!dirty) return;
        PlayerPrefs.Save();
        dirty = false;
    }

    void OnApplicationPause(bool paused) { if (paused) Flush(); }
    void OnDestroy()
    {
        if (coin != null) Destroy(coin);
        Flush();
    }

    static bool Clear(RoadCreator track, float arc)
    {
        if (track.RoadTypeAtArc(arc) == 4) return false;
        foreach (var road in track.ActiveRoads)
        {
            if (road.arcEnd < arc - 4 || road.arcStart > arc + 4) continue;
            if (road.hasStation && Mathf.Abs(road.stationArc - arc) < 4f) return false;
            foreach (var hazard in road.hazards)
                if (hazard.gameObject != null && Mathf.Abs(hazard.arc - arc) < 2.5f) return false;
        }
        return true;
    }

    void Spawn(RoadCreator track, float arc)
    {
        if (!Clear(track, arc)) return;
        var slot = pool[cursor++ % pool.Length];
        slot.arc = arc;
        slot.remaining = 0f;
        var image = slot.image;
        image.transform.position = track.EvaluateTrackArc(arc, out _);
        image.transform.localScale = Vector3.one * CoinScale;
        image.sortingOrder = 12;
        image.enabled = true;
    }

    void Collect(Slot slot)
    {
        var image = slot.image;
        slot.origin = image.transform.position;
        bool animate = !JuiceSettings.ReduceMotion;
        slot.remaining = animate ? CollectDuration : 0f;
        image.enabled = animate;
        image.sortingOrder = 27;

        GameManager.AddMoney(1, false);
        dirty = true;
        chain = Time.time - lastPickup < ChainWindow ? chain + 1 : 0;
        lastPickup = Time.time;
        Sfx.PlayCoin(chain);
        JuiceSettings.HapticLight();
        if (!animate) return;

        if (JuiceFx.instance != null)
            JuiceFx.instance.Impact(slot.origin, JuiceFx.Gold, SparkCount, .7f);
    }

    static void AnimatePickup(Slot slot, Car car)
    {
        slot.remaining = Mathf.Max(0f, slot.remaining - Time.deltaTime);
        if (slot.remaining == 0f || JuiceSettings.ReduceMotion)
        {
            slot.image.enabled = false;
            return;
        }

        float t = 1f - slot.remaining / CollectDuration;
        float hop = Mathf.Sin(t * Mathf.PI);
        var visual = slot.image.transform;
        var offset = new Vector3(SideHop, HopHeight, 0f) * hop;
        visual.position = Vector3.Lerp(slot.origin, car.transform.position, t * t) + offset;
        visual.localScale = Vector3.one * (CoinScale * (1f - t) + PopScale * hop);
    }

    void LateUpdate()
    {
        if (GameManager.gameState != GameState.Play)
        {
            Flush();
            if (running && (GameManager.gameState == GameState.Menu || GameManager.gameState == GameState.Restart))
            {
                foreach (var slot in pool) slot.image.enabled = false;
                running = false;
                chain = 0;
            }
            return;
        }
        var car = Car.instance;
        var track = RoadCreator.instance;
        if (GameUi.IsPaused || Time.deltaTime <= 0 || car == null || !car.isEngineOn) return;
        if (track == null || !track.CarArcValid || track.ActiveRoads.Count == 0) return;
        float here = track.CarArc;
        if (here < 0f) return;
        if (!running) nextGroup = here + FirstGroupDistance;
        else if (nextGroup < here - GroupSpacing) nextGroup = here + 4f;
        running = true;
        float end = Mathf.Min(here + 28f, track.ActiveRoads[track.ActiveRoads.Count - 1].arcEnd - 14f);
        while (nextGroup <= end)
        {
            for (int i = 0; i < 3; i++) Spawn(track, nextGroup + i * CoinSpacing);
            nextGroup += GroupSpacing;
        }
        foreach (var slot in pool)
        {
            if (!slot.image.enabled) continue;
            if (slot.remaining > 0f)
            {
                AnimatePickup(slot, car);
                continue;
            }
            float delta = slot.arc - here;
            if (delta < -12f) slot.image.enabled = false;
            if (Mathf.Abs(delta) > 1.25f) continue;
            float reach = car.IsPhaseAutopilot ? 2f : 1.4f;
            if ((slot.image.transform.position - car.transform.position).sqrMagnitude > reach * reach) continue;
            Collect(slot);
        }
    }
}
