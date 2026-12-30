using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Procedurally generated UI sprites (9-sliced rounded panels, circles, vignette).</summary>
public static class UiSprites
{
    private static Sprite _rounded;
    private static Sprite _roundedSmall;
    private static Sprite _circle;
    private static Sprite _softCircle;
    private static Sprite _vignette;
    private static Sprite _white;
    private static readonly List<Texture2D> Textures = new List<Texture2D>();
    private static readonly List<Sprite> Sprites = new List<Sprite>();

    public static Sprite Rounded => _rounded != null ? _rounded : (_rounded = CreateRounded("UiRounded", 32, 10, 11));
    public static Sprite RoundedSmall => _roundedSmall != null ? _roundedSmall : (_roundedSmall = CreateRounded("UiRoundedSmall", 24, 7, 8));
    public static Sprite Circle => _circle != null ? _circle : (_circle = CreateCircle("UiCircle", 64));
    public static Sprite SoftCircle => _softCircle != null ? _softCircle : (_softCircle = CreateSoftCircle("UiSoftCircle", 64));
    public static Sprite Vignette => _vignette != null ? _vignette : (_vignette = CreateVignette("UiVignette", 128));
    public static Sprite White => _white != null ? _white : (_white = CreateSolid("UiWhite"));

    private static Sprite MakeSprite(Texture2D tex, Vector4 border = default)
    {
        Sprite sprite = border == default
            ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect)
            : Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        Sprites.Add(sprite);
        return sprite;
    }

    private static Texture2D NewTexture(string name, int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        Textures.Add(tex);
        return tex;
    }

    private static Sprite CreateRounded(string name, int size, float radius, float border)
    {
        Texture2D tex = NewTexture(name + "Tex", size, size);
        Color[] pixels = new Color[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f - half;
                float py = y + 0.5f - half;
                float qx = Mathf.Max(Mathf.Abs(px) - (half - radius), 0f);
                float qy = Mathf.Max(Mathf.Abs(py) - (half - radius), 0f);
                float d = Mathf.Sqrt(qx * qx + qy * qy) - radius;
                float a = Mathf.Clamp01(0.5f - d);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply(false, true);
        return MakeSprite(tex, new Vector4(border, border, border, border));
    }

    private static Sprite CreateCircle(string name, int size)
    {
        Texture2D tex = NewTexture(name + "Tex", size, size);
        Color[] pixels = new Color[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - half;
                float dy = y + 0.5f - half;
                float d = Mathf.Sqrt(dx * dx + dy * dy) - (half - 1.5f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d));
            }
        }
        tex.SetPixels(pixels);
        tex.Apply(false, true);
        return MakeSprite(tex);
    }

    private static Sprite CreateSoftCircle(string name, int size)
    {
        Texture2D tex = NewTexture(name + "Tex", size, size);
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                float a = Mathf.Pow(1f - d, 2.2f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply(false, true);
        return MakeSprite(tex);
    }

    private static Sprite CreateVignette(string name, int size)
    {
        Texture2D tex = NewTexture(name + "Tex", size, size);
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.SmoothStep(0.48f, 1.02f, d);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply(false, true);
        return MakeSprite(tex);
    }

    private static Sprite CreateSolid(string name)
    {
        Texture2D tex = NewTexture(name + "Tex", 4, 4);
        Color[] pixels = new Color[16];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
        tex.SetPixels(pixels);
        tex.Apply(false, true);
        return MakeSprite(tex);
    }
}

/// <summary>
/// Loads the game's own artwork (copied to Resources/UiArt) at runtime so the
/// overlay can use the same icons, tiles and panels as the original game UI.
/// Every lookup is null-safe: callers keep their procedural fallback when art
/// is missing.
/// </summary>
public static class UiArt
{
    private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
    private static readonly Dictionary<string, Sprite> SlicedCache = new Dictionary<string, Sprite>();
    private static readonly HashSet<string> Missing = new HashSet<string>();

    public static Sprite Get(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (name.StartsWith("race_")) return RacingArt.Get(name.Substring(5));
        Sprite sprite;
        if (Cache.TryGetValue(name, out sprite)) return sprite;
        if (Missing.Contains(name)) return null;
        Texture2D tex = Resources.Load<Texture2D>("UiArt/" + name);
        if (tex == null)
        {
            Missing.Add(name);
            return null;
        }
        sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        sprite.name = name;
        Cache[name] = sprite;
        return sprite;
    }

    public static Sprite GetSliced(string name, float border)
    {
        return GetSliced(name, border, border);
    }

    /// <summary>9-sliced variant: corners keep their size, the middle stretches.</summary>
    public static Sprite GetSliced(string name, float horizontal, float vertical)
    {
        if (string.IsNullOrEmpty(name)) return null;
        string key = name + "#" + horizontal + "#" + vertical;
        Sprite sprite;
        if (SlicedCache.TryGetValue(key, out sprite)) return sprite;
        Texture2D tex = Resources.Load<Texture2D>("UiArt/" + name);
        if (tex == null)
        {
            Missing.Add(name);
            return null;
        }
        float hx = Mathf.Min(horizontal, tex.width * 0.45f);
        float vy = Mathf.Min(vertical, tex.height * 0.45f);
        sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
            new Vector4(hx, vy, hx, vy));
        sprite.name = key;
        SlicedCache[key] = sprite;
        return sprite;
    }
}

public static class UiFonts
{
    private static TMP_FontAsset _display;
    private static TMP_FontAsset _body;

    public static TMP_FontAsset Display
    {
        get
        {
            if (_display == null)
            {
                _display = Resources.Load<TMP_FontAsset>("Fonts/digital-7 (mono) SDF");
                if (_display == null) _display = TMP_Settings.defaultFontAsset;
            }
            return _display;
        }
    }

    public static TMP_FontAsset Body
    {
        get
        {
            if (_body == null)
            {
                _body = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
                if (_body == null) _body = TMP_Settings.defaultFontAsset;
                if (_body == null) _body = Display;
            }
            return _body;
        }
    }
}

public static class UiPalette
{
    public static readonly Color Ink = new Color(0.055f, 0.07f, 0.13f, 0.95f);
    public static readonly Color Ink2 = new Color(0.1f, 0.135f, 0.23f, 0.97f);
    public static readonly Color Ink3 = new Color(0.16f, 0.2f, 0.32f, 0.97f);
    public static readonly Color Border = new Color(1f, 1f, 1f, 0.12f);
    public static readonly Color Gold = new Color(1f, 0.82f, 0.25f, 1f);
    public static readonly Color Amber = new Color(1f, 0.58f, 0.18f, 1f);
    public static readonly Color Cyan = new Color(0.36f, 0.9f, 1f, 1f);
    public static readonly Color Green = new Color(0.42f, 0.95f, 0.52f, 1f);
    public static readonly Color Red = new Color(1f, 0.36f, 0.3f, 1f);
    public static readonly Color Text = new Color(0.96f, 0.97f, 1f, 1f);
    public static readonly Color Muted = new Color(0.68f, 0.73f, 0.85f, 1f);
    public static readonly Color Dim = new Color(0.02f, 0.03f, 0.07f, 0.78f);
    public static readonly Color Button = new Color(0.17f, 0.23f, 0.4f, 1f);
    public static readonly Color ButtonPrimary = new Color(1f, 0.74f, 0.18f, 1f);
    public static readonly Color ButtonGood = new Color(0.18f, 0.62f, 0.42f, 1f);
    public static readonly Color ButtonDanger = new Color(0.68f, 0.24f, 0.26f, 1f);
    public static readonly Color ButtonMuted = new Color(0.22f, 0.26f, 0.36f, 1f);
    public static readonly Color ButtonTextDark = new Color(0.09f, 0.07f, 0.02f, 1f);
}

/// <summary>Small builder helpers for the runtime UGUI overlay.</summary>
public static class Ui
{
    public static RectTransform Rect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;
        rt.localScale = Vector3.one;
        return rt;
    }

    public static RectTransform Stretch(this RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
        return rt;
    }

    public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        return rt;
    }

    public static Image AddImage(RectTransform rt, Sprite sprite, Color color, bool raycast = false, Image.Type type = Image.Type.Simple)
    {
        Image img = rt.gameObject.GetComponent<Image>();
        if (img == null) img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = raycast;
        img.type = type;
        return img;
    }

    /// <summary>Creates a rounded card root. Children are placed on top of the inner fill.</summary>
    public static RectTransform Card(Transform parent, string name, Color bg, Color border, float borderThickness = 1.5f)
    {
        RectTransform root = Rect(name, parent);
        AddImage(root, UiSprites.Rounded, border, true, Image.Type.Sliced);
        RectTransform fillRt = Rect("Fill", root);
        fillRt.Stretch(borderThickness, borderThickness, borderThickness, borderThickness);
        AddImage(fillRt, UiSprites.Rounded, bg, false, Image.Type.Sliced);
        return root;
    }

    public static Image AddPanel(RectTransform rt, Color color, bool raycast = false, bool small = false)
    {
        return AddImage(rt, small ? UiSprites.RoundedSmall : UiSprites.Rounded, color, raycast, Image.Type.Sliced);
    }

    public static TextMeshProUGUI Text(Transform parent, string name, string text, float fontSize, Color color,
        TextAlignmentOptions alignment = TextAlignmentOptions.Center, bool displayFont = false, bool bold = false, bool wrap = false)
    {
        RectTransform rt = Rect(name, parent);
        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.font = displayFont ? UiFonts.Display : UiFonts.Body;
        if (t.font == null) t.font = TMP_Settings.defaultFontAsset;
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = alignment;
        t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        t.richText = true;
        t.text = text;
        return t;
    }

    public static Button Button(Transform parent, string name, string label, float width, float height, Color bgColor, Color textColor,
        float fontSize, Action onClick, bool displayFont = true, bool boldLabel = false)
    {
        RectTransform rt = Rect(name, parent);
        rt.sizeDelta = new Vector2(width, height);
        Image img = AddImage(rt, UiSprites.Rounded, bgColor, true, Image.Type.Sliced);
        Button button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = img;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.92f, 0.95f, 1f, 1f);
        colors.pressedColor = new Color(0.76f, 0.8f, 0.88f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.55f, 0.58f, 0.64f, 0.65f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        Navigation nav = button.navigation;
        nav.mode = Navigation.Mode.None;
        button.navigation = nav;

        TextMeshProUGUI text = Text(rt, "Label", label, fontSize, textColor, TextAlignmentOptions.Center, displayFont, boldLabel, false);
        text.rectTransform.Stretch(8f, 2f, 8f, 2f);
        text.rectTransform.offsetMin = new Vector2(8f, 2f);
        text.rectTransform.offsetMax = new Vector2(-8f, -2f);

        rt.gameObject.AddComponent<UiPressFx>();
        if (onClick != null)
        {
            button.onClick.AddListener(() => onClick());
        }
        return button;
    }

    public static void SetButtonLabel(Button button, string text)
    {
        if (button == null) return;
        TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>();
        if (label != null) label.text = text;
    }

    public static void SetButtonBg(Button button, Color bgColor)
    {
        if (button == null) return;
        Image img = button.targetGraphic as Image;
        if (img != null) img.color = bgColor;
    }

    public static Slider Slider(Transform parent, string name, float value, Action<float> onChanged)
    {
        RectTransform root = Rect(name, parent);
        root.sizeDelta = new Vector2(200f, 28f);

        RectTransform hitRt = Rect("Hit", root);
        hitRt.Stretch();
        AddImage(hitRt, UiSprites.White, new Color(1f, 1f, 1f, 0.001f), true);

        RectTransform bgRt = Rect("Background", root);
        bgRt.anchorMin = new Vector2(0f, 0.5f);
        bgRt.anchorMax = new Vector2(1f, 0.5f);
        bgRt.pivot = new Vector2(0.5f, 0.5f);
        bgRt.sizeDelta = new Vector2(0f, 10f);
        bgRt.anchoredPosition = Vector2.zero;
        AddImage(bgRt, UiSprites.Rounded, new Color(1f, 1f, 1f, 0.12f), false, Image.Type.Sliced);

        RectTransform fillArea = Rect("Fill Area", root);
        fillArea.anchorMin = new Vector2(0f, 0f);
        fillArea.anchorMax = new Vector2(1f, 1f);
        fillArea.pivot = new Vector2(0.5f, 0.5f);
        fillArea.offsetMin = new Vector2(11f, 0f);
        fillArea.offsetMax = new Vector2(-11f, 0f);
        RectTransform fillRt = Rect("Fill", fillArea);
        fillRt.anchorMin = new Vector2(0f, 0.5f);
        fillRt.anchorMax = new Vector2(1f, 0.5f);
        fillRt.pivot = new Vector2(0.5f, 0.5f);
        fillRt.sizeDelta = new Vector2(0f, 10f);
        fillRt.anchoredPosition = Vector2.zero;
        Image fill = AddImage(fillRt, UiSprites.Rounded, UiPalette.Gold, false, Image.Type.Sliced);

        RectTransform handleArea = Rect("Handle Slide Area", root);
        handleArea.anchorMin = new Vector2(0f, 0f);
        handleArea.anchorMax = new Vector2(1f, 1f);
        handleArea.pivot = new Vector2(0.5f, 0.5f);
        handleArea.offsetMin = new Vector2(11f, 0f);
        handleArea.offsetMax = new Vector2(-11f, 0f);
        RectTransform handleRt = Rect("Handle", handleArea);
        handleRt.anchorMin = new Vector2(0f, 0f);
        handleRt.anchorMax = new Vector2(0f, 1f);
        handleRt.pivot = new Vector2(0.5f, 0.5f);
        handleRt.sizeDelta = new Vector2(24f, 0f);
        handleRt.anchoredPosition = Vector2.zero;
        Image handle = AddImage(handleRt, UiSprites.Circle, Color.white, true);
        RectTransform handleDot = Rect("Dot", handleRt);
        handleDot.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));
        AddImage(handleDot, UiSprites.Circle, UiPalette.Ink, false);

        Slider slider = root.gameObject.AddComponent<Slider>();
        slider.fillRect = fillRt;
        slider.handleRect = handleRt;
        slider.targetGraphic = handle;
        slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.value = Mathf.Clamp01(value);
        if (onChanged != null) slider.onValueChanged.AddListener(v => onChanged(v));
        return slider;
    }
}

/// <summary>Keeps a stretched RectTransform inside the device safe area.</summary>
public class SafeAreaFitter : MonoBehaviour
{
    private RectTransform _rt;
    private Rect _lastSafeArea;
    private Vector2Int _lastResolution;

    private void Awake()
    {
        _rt = (RectTransform)transform;
        Apply();
    }

    private void OnEnable()
    {
        Apply();
    }

    private void Update()
    {
        if (Screen.safeArea != _lastSafeArea || Screen.width != _lastResolution.x || Screen.height != _lastResolution.y)
        {
            Apply();
        }
    }

    private void Apply()
    {
        if (_rt == null) _rt = (RectTransform)transform;
        _lastSafeArea = Screen.safeArea;
        _lastResolution = new Vector2Int(Screen.width, Screen.height);
        if (Screen.width <= 0 || Screen.height <= 0) return;

        Rect safe = Screen.safeArea;
        Vector2 min = safe.position;
        Vector2 max = safe.position + safe.size;
        min.x /= Screen.width;
        min.y /= Screen.height;
        max.x /= Screen.width;
        max.y /= Screen.height;
        _rt.anchorMin = min;
        _rt.anchorMax = max;
        _rt.offsetMin = Vector2.zero;
        _rt.offsetMax = Vector2.zero;
    }
}

/// <summary>Unscaled hover/press scale feedback for buttons.</summary>
public class UiPressFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    private const float HoverScale = 1.035f;
    private const float PressScale = 0.94f;
    private const float Speed = 18f;

    private Selectable _selectable;
    private bool _hovered;
    private bool _pressed;
    private Vector3 _baseScale = Vector3.one;

    private void Awake()
    {
        _selectable = GetComponent<Selectable>();
        _baseScale = transform.localScale;
    }

    private void OnDisable()
    {
        _hovered = false;
        _pressed = false;
        transform.localScale = _baseScale;
    }

    public void OnPointerEnter(PointerEventData eventData) => _hovered = true;
    public void OnPointerExit(PointerEventData eventData)
    {
        _hovered = false;
        _pressed = false;
    }
    public void OnPointerDown(PointerEventData eventData)
    {
        if (_selectable == null || _selectable.IsInteractable()) _pressed = true;
    }
    public void OnPointerUp(PointerEventData eventData) => _pressed = false;

    private void Update()
    {
        bool interactable = _selectable == null || _selectable.IsInteractable();
        float target = 1f;
        if (interactable)
        {
            if (_pressed) target = PressScale;
            else if (_hovered) target = HoverScale;
        }
        float t = 1f - Mathf.Exp(-Speed * Time.unscaledDeltaTime);
        float current = transform.localScale.x / Mathf.Max(0.0001f, _baseScale.x);
        float next = Mathf.Lerp(current, target, t);
        transform.localScale = _baseScale * next;
    }
}
