using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lightweight world-space particle bursts for impacts, refuels, drift sparks,
/// score banks and confetti. Uses a fixed pool of SpriteRenderers and generated
/// textures so no extra packages or assets are required.
/// </summary>
public class JuiceFx : MonoBehaviour
{
    public static JuiceFx instance { get; private set; }

    public static readonly Color Gold = new Color(1f, 0.82f, 0.25f, 1f);
    public static readonly Color Amber = new Color(1f, 0.56f, 0.14f, 1f);
    public static readonly Color Cyan = new Color(0.36f, 0.9f, 1f, 1f);
    public static readonly Color Green = new Color(0.45f, 1f, 0.5f, 1f);
    public static readonly Color Red = new Color(1f, 0.3f, 0.22f, 1f);
    public static readonly Color White = new Color(1f, 1f, 1f, 1f);
    public static readonly Color Pink = new Color(1f, 0.42f, 0.72f, 1f);
    public static readonly Color Purple = new Color(0.68f, 0.48f, 1f, 1f);

    private enum Shape
    {
        Circle,
        Ring,
        Star,
        Diamond,
        Square
    }

    private class Particle
    {
        public Transform transform;
        public SpriteRenderer renderer;
        public Vector2 position;
        public Vector2 velocity;
        public float angle;
        public float angularVelocity;
        public float gravity;
        public float drag;
        public float age;
        public float life;
        public float startSize;
        public float endSize;
        public float startAlpha;
        public float endAlpha;
        public Color color;
        public bool active;
    }

    private const int PoolSize = 240;
    private const int SortingOrder = 28;
    private const float HitStopFxStep = 0.15f;
    private const float MaxFrameDt = 0.05f;

    private Particle[] _pool;
    private int _cursor;
    private Transform _fxRoot;
    private Material _material;

    private Sprite _circle;
    private Sprite _ring;
    private Sprite _star;
    private Sprite _diamond;
    private Sprite _square;

    private readonly List<Texture2D> _generatedTextures = new List<Texture2D>();
    private readonly List<Sprite> _generatedSprites = new List<Sprite>();

    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
        }
        else
        {
            enabled = false;
            return;
        }

        BuildSprites();
        BuildPool();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        for (int i = 0; i < _generatedSprites.Count; i++)
        {
            if (_generatedSprites[i] != null) Destroy(_generatedSprites[i]);
        }
        for (int i = 0; i < _generatedTextures.Count; i++)
        {
            if (_generatedTextures[i] != null) Destroy(_generatedTextures[i]);
        }
        if (_material != null) Destroy(_material);
    }

    // --- Setup ------------------------------------------------------------
    private void BuildSprites()
    {
        Shader shader = Shader.Find("Sprites/Default");
        _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };

        _circle = CreateSprite("JuiceCircle", 32, 32, (x, y) =>
        {
            float dx = (x - 0.5f) * 2f;
            float dy = (y - 0.5f) * 2f;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            return Mathf.Clamp01((1f - d) / 0.35f);
        }, 32f);

        _ring = CreateSprite("JuiceRing", 64, 64, (x, y) =>
        {
            float dx = (x - 0.5f) * 2f;
            float dy = (y - 0.5f) * 2f;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float outer = Mathf.Clamp01((0.98f - d) / 0.08f);
            float inner = Mathf.Clamp01((d - 0.7f) / 0.08f);
            return outer * inner;
        }, 64f);

        _star = CreateSprite("JuiceStar", 32, 32, (x, y) =>
        {
            float dx = Mathf.Abs((x - 0.5f) * 2f);
            float dy = Mathf.Abs((y - 0.5f) * 2f);
            float diamond = dx + dy;
            float core = Mathf.Clamp01((0.95f - diamond) / 0.35f);
            float crossX = Mathf.Clamp01(1f - dx * 14f) * Mathf.Clamp01((0.9f - dy) / 0.35f);
            float crossY = Mathf.Clamp01(1f - dy * 14f) * Mathf.Clamp01((0.9f - dx) / 0.35f);
            return Mathf.Clamp01(Mathf.Max(core, Mathf.Max(crossX, crossY)));
        }, 32f);

        _diamond = CreateSprite("JuiceDiamond", 32, 32, (x, y) =>
        {
            float dx = Mathf.Abs((x - 0.5f) * 2f);
            float dy = Mathf.Abs((y - 0.5f) * 2f);
            return Mathf.Clamp01((0.96f - (dx + dy)) / 0.18f);
        }, 32f);

        _square = CreateSprite("JuiceSquare", 16, 16, (x, y) =>
        {
            float edge = Mathf.Min(Mathf.Min(x, 1f - x), Mathf.Min(y, 1f - y));
            return Mathf.Clamp01(edge / 0.12f);
        }, 16f);
    }

    private Sprite CreateSprite(string name, int width, int height, System.Func<float, float, float> alphaFunc, float pixelsPerUnit)
    {
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = name + "Tex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        Color[] pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            float v = (y + 0.5f) / height;
            for (int x = 0; x < width; x++)
            {
                float u = (x + 0.5f) / width;
                float a = Mathf.Clamp01(alphaFunc(u, v));
                pixels[y * width + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply(false, true);
        _generatedTextures.Add(tex);

        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), pixelsPerUnit, 0, SpriteMeshType.FullRect);
        sprite.name = name;
        sprite.hideFlags = HideFlags.HideAndDontSave;
        _generatedSprites.Add(sprite);
        return sprite;
    }

    private void BuildPool()
    {
        _fxRoot = new GameObject("JuiceFxPool").transform;
        _fxRoot.SetParent(transform, false);
        _pool = new Particle[PoolSize];
        for (int i = 0; i < PoolSize; i++)
        {
            GameObject go = new GameObject("Fx_" + i);
            go.transform.SetParent(_fxRoot, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sharedMaterial = _material;
            sr.sortingOrder = SortingOrder;
            sr.enabled = false;
            _pool[i] = new Particle { transform = go.transform, renderer = sr };
        }
    }

    private Sprite SpriteFor(Shape shape)
    {
        switch (shape)
        {
            case Shape.Ring: return _ring;
            case Shape.Star: return _star;
            case Shape.Diamond: return _diamond;
            case Shape.Square: return _square;
            default: return _circle;
        }
    }

    // --- Emission ---------------------------------------------------------
    private void Emit(Vector2 position, Vector2 velocity, Shape shape, Color color,
        float startSize, float endSize, float life, float gravity = 0f, float drag = 0f,
        float angle = 0f, float angularVelocity = 0f, float endAlpha = 0f, int sortingOrder = SortingOrder)
    {
        if (_pool == null) return;
        Particle p = null;
        for (int i = 0; i < _pool.Length; i++)
        {
            int index = (_cursor + i) % _pool.Length;
            if (!_pool[index].active)
            {
                p = _pool[index];
                _cursor = (index + 1) % _pool.Length;
                break;
            }
        }
        if (p == null)
        {
            p = _pool[_cursor];
            _cursor = (_cursor + 1) % _pool.Length;
        }

        p.active = true;
        p.position = position;
        p.velocity = velocity;
        p.angle = angle;
        p.angularVelocity = angularVelocity;
        p.gravity = gravity;
        p.drag = drag;
        p.age = 0f;
        p.life = Mathf.Max(0.02f, life);
        p.startSize = startSize;
        p.endSize = endSize;
        p.startAlpha = color.a;
        p.endAlpha = endAlpha;
        p.color = new Color(color.r, color.g, color.b, 1f);

        p.transform.position = new Vector3(position.x, position.y, 0f);
        p.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        p.transform.localScale = Vector3.one * startSize;
        p.renderer.sprite = SpriteFor(shape);
        p.renderer.sortingOrder = sortingOrder;
        p.renderer.color = color;
        p.renderer.enabled = true;
    }

    private static Vector2 RandomDirection()
    {
        float a = Random.Range(0f, Mathf.PI * 2f);
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
    }

    private static Color WithAlpha(Color c, float a)
    {
        c.a = a;
        return c;
    }

    public void Impact(Vector2 position, Color color, int count = 12, float power = 1f)
    {
        Emit(position, Vector2.zero, Shape.Ring, WithAlpha(color, 0.9f), 0.4f, 2.3f * power, 0.28f, 0f, 0f, 0f, 0f, 0f, SortingOrder + 1);
        Emit(position, Vector2.zero, Shape.Ring, WithAlpha(White, 0.85f), 0.25f, 1.2f * power, 0.18f, 0f, 0f, 0f, 0f, 0f, SortingOrder + 1);
        for (int i = 0; i < count; i++)
        {
            Vector2 dir = RandomDirection();
            float speed = Random.Range(2.4f, 6.8f) * power;
            Color c = i % 3 == 0 ? White : color;
            Shape shape = i % 4 == 0 ? Shape.Star : Shape.Circle;
            Emit(position + dir * Random.Range(0f, 0.35f), dir * speed, shape, c,
                Random.Range(0.16f, 0.36f) * power, Random.Range(0.02f, 0.1f), Random.Range(0.26f, 0.52f),
                gravity: 4.5f, drag: 2.2f, angle: Random.Range(0f, 360f), angularVelocity: Random.Range(-420f, 420f));
        }
        for (int i = 0; i < 4; i++)
        {
            Vector2 dir = RandomDirection();
            Emit(position, dir * Random.Range(1f, 2.5f) * power, Shape.Star, WithAlpha(Gold, 1f),
                Random.Range(0.15f, 0.26f), 0f, Random.Range(0.2f, 0.32f), 0f, 3f, Random.Range(0f, 360f), 200f);
        }
    }

    public void Refuel(Vector2 position, int count = 18)
    {
        Emit(position, Vector2.zero, Shape.Ring, WithAlpha(Green, 0.9f), 0.7f, 3.4f, 0.55f, 0f, 0f, 0f, 0f, 0f, SortingOrder + 1);
        Emit(position, Vector2.zero, Shape.Ring, WithAlpha(Cyan, 0.75f), 0.4f, 2.1f, 0.38f, 0f, 0f, 0f, 0f, 0f, SortingOrder + 1);
        Color[] palette = { Green, Cyan, White, Gold };
        for (int i = 0; i < count; i++)
        {
            Vector2 start = position + RandomDirection() * Random.Range(0.2f, 1.1f);
            Vector2 vel = new Vector2(Random.Range(-1.7f, 1.7f), Random.Range(1.4f, 4.8f));
            Color c = palette[i % palette.Length];
            Shape shape = i % 3 == 0 ? Shape.Star : Shape.Circle;
            Emit(start, vel, shape, c, Random.Range(0.16f, 0.32f), 0.02f, Random.Range(0.5f, 0.95f),
                gravity: -0.8f, drag: 1.1f, angle: Random.Range(0f, 360f), angularVelocity: Random.Range(-240f, 240f));
        }
    }

    public void DriftSparks(Vector2 position, Vector2 baseVelocity, Color color, int count = 2)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 back = baseVelocity.sqrMagnitude > 0.01f ? -baseVelocity.normalized : Vector2.down;
            Vector2 side = new Vector2(-back.y, back.x) * Random.Range(-1.6f, 1.6f);
            Vector2 vel = back * Random.Range(0.6f, 2.2f) + side + Random.insideUnitCircle * 0.8f;
            Color c = i == 0 ? color : WithAlpha(Gold, 1f);
            Emit(position + Random.insideUnitCircle * 0.16f, vel, Shape.Circle, c,
                Random.Range(0.1f, 0.22f), 0.02f, Random.Range(0.22f, 0.46f), gravity: 3.8f, drag: 1.8f);
        }
        if (Random.value < 0.35f)
        {
            Emit(position, Random.insideUnitCircle * 1.3f, Shape.Star, WithAlpha(color, 1f),
                Random.Range(0.14f, 0.24f), 0f, 0.32f, 0f, 2.5f, Random.Range(0f, 360f), 180f);
        }
    }

    public void ScoreBank(Vector2 position, Color color, int combo)
    {
        int starCount = Mathf.Clamp(6 + combo * 2, 8, 22);
        float ringScale = 1f + Mathf.Min(combo, 8) * 0.06f;
        Emit(position, Vector2.zero, Shape.Ring, WithAlpha(color, 0.95f), 0.55f, 2.3f * ringScale, 0.36f, 0f, 0f, 0f, 0f, 0f, SortingOrder + 1);
        Emit(position, Vector2.zero, Shape.Ring, WithAlpha(White, 0.8f), 0.3f, 1.3f * ringScale, 0.24f, 0f, 0f, 0f, 0f, 0f, SortingOrder + 1);
        for (int i = 0; i < starCount; i++)
        {
            Vector2 dir = RandomDirection();
            float speed = Random.Range(1.6f, 4.8f) * ringScale;
            Shape shape = i % 3 == 0 ? Shape.Star : (i % 3 == 1 ? Shape.Circle : Shape.Diamond);
            Color c = i % 4 == 0 ? White : color;
            Emit(position + dir * 0.15f, dir * speed, shape, c,
                Random.Range(0.16f, 0.32f), 0.02f, Random.Range(0.42f, 0.78f),
                gravity: 2.2f, drag: 1.7f, angle: Random.Range(0f, 360f), angularVelocity: Random.Range(-320f, 320f));
        }
    }

    public void NearMiss(Vector2 position)
    {
        Emit(position, Vector2.zero, Shape.Ring, WithAlpha(Cyan, 0.8f), 0.35f, 1.9f, 0.26f, 0f, 0f, 0f, 0f, 0f, SortingOrder + 1);
        for (int i = 0; i < 5; i++)
        {
            Vector2 dir = RandomDirection();
            Emit(position, dir * Random.Range(2f, 4.2f), Shape.Star, i == 0 ? White : Cyan,
                Random.Range(0.12f, 0.22f), 0f, Random.Range(0.24f, 0.4f), 0f, 2.4f, Random.Range(0f, 360f), 220f);
        }
    }

    public void BoostBurst(Vector2 position)
    {
        for (int i = 0; i < 7; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            Emit(position + dir * 0.2f, dir * Random.Range(1.2f, 3f), Shape.Circle, i % 2 == 0 ? Cyan : Amber,
                Random.Range(0.14f, 0.28f), 0.02f, Random.Range(0.25f, 0.45f), 0f, 2f);
        }
    }

    public void Confetti(Vector2 position, int count = 38)
    {
        if (JuiceSettings.ReduceMotion) count = Mathf.Min(count, 8);
        Color[] palette = { Gold, Pink, Cyan, Green, Purple, Amber, White };
        for (int i = 0; i < count; i++)
        {
            Vector2 start = position + Random.insideUnitCircle * 0.8f;
            Vector2 vel = new Vector2(Random.Range(-4.6f, 4.6f), Random.Range(4.5f, 9.5f));
            Shape shape = i % 4 == 0 ? Shape.Diamond : (i % 4 == 1 ? Shape.Square : (i % 4 == 2 ? Shape.Circle : Shape.Star));
            Color c = palette[i % palette.Length];
            Emit(start, vel, shape, c, Random.Range(0.12f, 0.26f), Random.Range(0.08f, 0.2f), Random.Range(1.1f, 1.9f),
                gravity: 9.5f, drag: 1.25f, angle: Random.Range(0f, 360f), angularVelocity: Random.Range(-560f, 560f));
        }
    }

    /// <summary>Phase-up nitro rush burst: expanding cyan/gold rings and a forward jet of sparks.</summary>
    public void PhaseRush(Vector2 position)
    {
        bool reduce = JuiceSettings.ReduceMotion;
        Emit(position, Vector2.zero, Shape.Ring, WithAlpha(Cyan, 0.95f), 0.55f, 3.4f, 0.42f, 0f, 0f, 0f, 0f, 0f, SortingOrder + 1);
        Emit(position, Vector2.zero, Shape.Ring, WithAlpha(Gold, 0.9f), 0.36f, 2.3f, 0.33f, 0f, 0f, 0f, 0f, 0f, SortingOrder + 1);
        if (reduce)
        {
            for (int i = 0; i < 5; i++)
            {
                Vector2 dir = RandomDirection();
                Emit(position, dir * Random.Range(1.2f, 2.6f), Shape.Star, i % 2 == 0 ? Gold : Cyan,
                    Random.Range(0.14f, 0.24f), 0f, 0.32f, 0f, 2.4f, Random.Range(0f, 360f), 180f);
            }
            return;
        }

        int radial = 14;
        for (int i = 0; i < radial; i++)
        {
            float a = (i / (float)radial) * Mathf.PI * 2f + Random.Range(-0.12f, 0.12f);
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            float speed = Random.Range(2.6f, 6.2f);
            Shape shape = i % 3 == 0 ? Shape.Star : (i % 3 == 1 ? Shape.Circle : Shape.Diamond);
            Color c = i % 4 == 0 ? White : (i % 2 == 0 ? Cyan : Gold);
            Emit(position + dir * 0.15f, dir * speed, shape, c,
                Random.Range(0.16f, 0.34f), 0.02f, Random.Range(0.34f, 0.62f),
                gravity: 2.4f, drag: 1.8f, angle: Random.Range(0f, 360f), angularVelocity: Random.Range(-340f, 340f));
        }
        for (int i = 0; i < 10; i++)
        {
            float spread = Random.Range(-0.45f, 0.45f);
            Vector2 dir = new Vector2(Mathf.Sin(spread), Mathf.Cos(spread));
            Color c = i % 2 == 0 ? Cyan : White;
            Emit(position + Random.insideUnitCircle * 0.3f, dir * Random.Range(5.5f, 10.5f), Shape.Circle, c,
                Random.Range(0.12f, 0.24f), 0.02f, Random.Range(0.24f, 0.44f), gravity: 1.2f, drag: 2.4f);
        }
    }

    /// <summary>Pothole impact: amber ring and kicking asphalt debris.</summary>
    public void PotholeBurst(Vector2 position)
    {
        bool reduce = JuiceSettings.ReduceMotion;
        Emit(position, Vector2.zero, Shape.Ring, WithAlpha(Amber, 0.9f), 0.45f, 2.8f, 0.36f, 0f, 0f, 0f, 0f, 0f, SortingOrder + 1);
        Emit(position, Vector2.zero, Shape.Ring, WithAlpha(White, 0.7f), 0.25f, 1.4f, 0.22f, 0f, 0f, 0f, 0f, 0f, SortingOrder + 1);

        int debris = reduce ? 8 : 24;
        Color[] colors = { Amber, Gold, White, new Color(0.62f, 0.5f, 0.4f, 1f) };
        for (int i = 0; i < debris; i++)
        {
            Vector2 dir = RandomDirection();
            float speed = Random.Range(1.8f, 6.4f);
            Shape shape = i % 3 == 0 ? Shape.Square : (i % 3 == 1 ? Shape.Diamond : Shape.Circle);
            Color c = colors[i % colors.Length];
            Emit(position + dir * Random.Range(0f, 0.35f), dir * speed, shape, c,
                Random.Range(0.14f, 0.32f), Random.Range(0.02f, 0.08f), Random.Range(0.3f, 0.62f),
                gravity: 8.5f, drag: 1.3f, angle: Random.Range(0f, 360f), angularVelocity: Random.Range(-520f, 520f));
        }
        for (int i = 0; i < (reduce ? 2 : 5); i++)
        {
            Vector2 dir = RandomDirection();
            Emit(position, dir * Random.Range(1.2f, 3.2f), Shape.Star, WithAlpha(Gold, 1f),
                Random.Range(0.14f, 0.24f), 0f, Random.Range(0.2f, 0.34f), 0f, 2.6f, Random.Range(0f, 360f), 200f);
        }
    }

    // --- Tick -------------------------------------------------------------
    private void Update()
    {
        if (_pool == null) return;

        float dt;
        if (GameManager.instance == null || GameManager.gameState == GameState.Menu)
        {
            dt = Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt);
        }
        else if (Time.timeScale > 0f)
        {
            dt = Mathf.Min(Time.deltaTime, MaxFrameDt);
        }
        else if (JuiceRuntime.IsHitStopped && !GameUi.IsPaused && GameManager.gameState == GameState.Play)
        {
            dt = Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt) * HitStopFxStep;
        }
        else
        {
            return;
        }

        if (dt <= 0f) return;

        for (int i = 0; i < _pool.Length; i++)
        {
            Particle p = _pool[i];
            if (!p.active) continue;

            p.age += dt;
            float t = p.age / p.life;
            if (t >= 1f)
            {
                p.active = false;
                p.renderer.enabled = false;
                continue;
            }

            p.velocity.y += -p.gravity * dt;
            if (p.drag > 0f) p.velocity *= Mathf.Max(0f, 1f - p.drag * dt);
            p.position += p.velocity * dt;
            p.angle += p.angularVelocity * dt;

            float eased = 1f - (1f - t) * (1f - t);
            float size = Mathf.Lerp(p.startSize, p.endSize, eased);
            p.transform.position = new Vector3(p.position.x, p.position.y, 0f);
            p.transform.rotation = Quaternion.Euler(0f, 0f, p.angle);
            p.transform.localScale = Vector3.one * size;

            Color c = p.color;
            c.a = Mathf.Lerp(p.startAlpha, p.endAlpha, t);
            p.renderer.color = c;
        }
    }
}
