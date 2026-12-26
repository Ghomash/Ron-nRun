using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Runtime-built overlay UI (sorting order 1500): HUD with live drift score,
/// menu quick actions, results, pause, settings, how-to, leaderboard and garage.
/// Works with unscaled time so it stays responsive during pause and hit-stop.
/// </summary>
public class GameUi : MonoBehaviour, IGameStateController
{
    public static GameUi instance { get; private set; }
    public static bool IsPaused { get; private set; }

    private enum ModalKind { None, Results, Pause, HowTo, Leaderboard, Settings, Shop }

    // --- Layout constants (reference resolution 800x600, match height) -----
    private const int CanvasSortingOrder = 1500;
    private const float ModalPopTime = 0.22f;
    private const float ModalPopStartScale = 0.88f;

    // --- HUD tuning --------------------------------------------------------
    private const float GoBannerDuration = 0.85f;
    private const float HintDuration = 5.5f;
    private const float HintFadeTime = 0.8f;
    private const float ScoreLerpRate = 12f;
    private const float PunchDecayRate = 7f;
    private const float PopupLife = 0.95f;
    private const float PopupRise = 46f;
    private const int PopupPoolSize = 14;
    private const int MaxFlashesPerSecond = 3;
    private const float FlashWindow = 1f;
    private const float LowFuelThreshold = 0.22f;
    private const float LowFuelEnterThreshold = 0.28f;
    private const float DamageFadeRate = 3.2f;
    private const float BoostFadeRate = 2.4f;
    private const float ResultCountDuration = 0.9f;

    // --- Confetti tuning ---------------------------------------------------
    private const int ConfettiPoolSize = 56;
    private const float ConfettiGravity = 380f;
    private const float ConfettiDrag = 0.9f;

    // --- Unlock banner tuning ----------------------------------------------
    private const float BannerEnterTime = 0.22f;
    private const float BannerHoldTime = 1.9f;
    private const float BannerExitTime = 0.35f;
    private const float BannerTopY = -36f;

    // --- Shop layout constants ---------------------------------------------
    private const int ShopStatCount = 4;
    private const float ShopBarLerpRate = 9f;

    // --- Root references ---------------------------------------------------
    private RectTransform _canvasRect;
    private RectTransform _safeArea;
    private RectTransform _vignetteLayer;
    private RectTransform _popupLayer;
    private RectTransform _modalLayer;
    private RectTransform _fxLayer;

    // --- HUD ---------------------------------------------------------------
    private RectTransform _hudRoot;
    private RectTransform _scoreCardRect;
    private TextMeshProUGUI _scoreDigits;
    private RectTransform _driftCardRect;
    private TextMeshProUGUI _driftMultiplierText;
    private TextMeshProUGUI _driftPendingText;
    private RectTransform _driftBarFill;
    private Image _driftBarImage;
    private TextMeshProUGUI _driftStatusText;
    private Button _pauseButton;
    private TextMeshProUGUI _goBannerText;
    private CanvasGroup _goGroup;
    private TextMeshProUGUI _hintText;
    private CanvasGroup _hintGroup;
    private RectTransform _fuelBarFill;
    private Image _fuelBarFillImage;
    private TextMeshProUGUI _fuelLabel;

    private float _shownScore;
    private int _lastScoreInt = -1;
    private int _lastPendingInt = -1;
    private int _lastCombo = -1;
    private int _lastDriftStatus = -1;
    private float _scorePunch;
    private float _driftCardPunch;
    private float _goTimer = -1f;
    private float _hintTimer = -1f;
    private float _fuelPulse;
    private float _fuelAlpha;
    private int _lastFuelLabelState = -1;
    private bool _lowFuelLatched;

    // --- Vignettes & flash gate -------------------------------------------
    private Image _damageVignette;
    private Image _fuelVignette;
    private Image _boostVignette;
    private Image _refuelVignette;
    private float _damageAlpha;
    private float _boostAlpha;
    private float _refuelAlpha;
    private readonly float[] _flashTimes = new float[MaxFlashesPerSecond];
    private int _flashCursor;

    // --- Menu overlay ------------------------------------------------------
    private RectTransform _menuRoot;
    private TextMeshProUGUI _bestChipDigits;

    // --- Popups ------------------------------------------------------------
    private class PopupEntry
    {
        public RectTransform rt;
        public TextMeshProUGUI text;
        public Vector2 start;
        public float age;
        public float life;
        public float rise;
        public bool active;
    }

    private PopupEntry[] _popups;
    private int _popupCursor;

    // --- UI confetti -------------------------------------------------------
    private class ConfettiEntry
    {
        public RectTransform rt;
        public Image image;
        public Vector2 pos;
        public Vector2 vel;
        public float rot;
        public float rotSpeed;
        public float age;
        public float life;
        public float width;
        public float height;
        public Color color;
        public bool active;
    }

    private RectTransform _confettiRoot;
    private ConfettiEntry[] _confetti;
    private int _confettiCursor;

    // --- Unlock banner -----------------------------------------------------
    private RectTransform _unlockBannerRoot;
    private CanvasGroup _unlockBannerGroup;
    private TextMeshProUGUI _unlockBannerName;
    private float _bannerTime = -1f;

    // --- Modal state -------------------------------------------------------
    private ModalKind _activeModal = ModalKind.None;
    private float _modalT = 1f;
    private ModalKind _settingsReturn = ModalKind.None;
    private ModalKind _leaderboardReturn = ModalKind.None;
    private ModalKind _shopReturn = ModalKind.None;

    // --- Results -----------------------------------------------------------
    private RectTransform _resultsRoot, _resultsPanel;
    private CanvasGroup _resultsGroup;
    private RunSummary _resultsSummary;
    private RunSummary _resultsPresentedSummary;
    private TextMeshProUGUI _resultScoreText;
    private Image _resultRibbonImage;
    private TextMeshProUGUI _resultRibbonText;
    private TextMeshProUGUI _resultRankText;
    private TextMeshProUGUI _resultMetaText;
    private readonly TextMeshProUGUI[] _resultStatValues = new TextMeshProUGUI[4];
    private float _resultCountShown;
    private float _resultCountTime;
    private int _lastResultScoreInt = -1;

    // --- Pause -------------------------------------------------------------
    private RectTransform _pauseRoot, _pausePanel;
    private CanvasGroup _pauseGroup;
    private TextMeshProUGUI _pauseSummaryText;

    // --- Settings ----------------------------------------------------------
    private RectTransform _settingsRoot, _settingsPanel;
    private CanvasGroup _settingsGroup;
    private Slider _settingsShakeSlider;
    private TextMeshProUGUI _settingsShakeValueText;
    private readonly List<Action> _settingsRefreshers = new List<Action>();

    // --- How to ------------------------------------------------------------
    private RectTransform _howToRoot, _howToPanel;
    private CanvasGroup _howToGroup;

    // --- Leaderboard -------------------------------------------------------
    private RectTransform _lbRoot, _lbPanel;
    private CanvasGroup _lbGroup;
    private TextMeshProUGUI _lbSummaryScore, _lbSummaryDist, _lbSummaryRuns;
    private TextMeshProUGUI _lbEmptyLabel;
    private readonly RectTransform[] _lbRowRoots = new RectTransform[LeaderboardSystem.MaxEntries];
    private readonly Image[] _lbRowBgs = new Image[LeaderboardSystem.MaxEntries];
    private readonly TextMeshProUGUI[] _lbRowRanks = new TextMeshProUGUI[LeaderboardSystem.MaxEntries];
    private readonly TextMeshProUGUI[] _lbRowNames = new TextMeshProUGUI[LeaderboardSystem.MaxEntries];
    private readonly TextMeshProUGUI[] _lbRowDist = new TextMeshProUGUI[LeaderboardSystem.MaxEntries];
    private readonly TextMeshProUGUI[] _lbRowScores = new TextMeshProUGUI[LeaderboardSystem.MaxEntries];
    private Button _lbBackButton;

    // --- Shop --------------------------------------------------------------
    private class ShopRow
    {
        public RectTransform root;
        public Image bg;
        public Image sprite;
        public TextMeshProUGUI name;
        public TextMeshProUGUI status;
        public Button button;
    }

    private RectTransform _shopRoot, _shopPanel;
    private CanvasGroup _shopGroup;
    private TextMeshProUGUI _shopMoneyDigits;
    private ShopRow[] _shopRows;
    private Image _shopPreviewImage;
    private TextMeshProUGUI _shopNameText;
    private TextMeshProUGUI _shopTaglineText;
    private Image _shopStateBg;
    private TextMeshProUGUI _shopStateText;
    private readonly RectTransform[] _shopStatFills = new RectTransform[ShopStatCount];
    private readonly TextMeshProUGUI[] _shopStatValues = new TextMeshProUGUI[ShopStatCount];
    private readonly float[] _shopStatCurrent = new float[ShopStatCount];
    private readonly float[] _shopStatTarget = new float[ShopStatCount];
    private Button _shopActionButton;
    private TextMeshProUGUI _shopActionLabel;
    private int _shopSelectedIndex;
    private int _shopDenyIndex = -1;

    private static readonly Color[] ConfettiPalette =
    {
        UiPalette.Gold, UiPalette.Amber, UiPalette.Cyan, UiPalette.Green,
        new Color(1f, 0.42f, 0.72f, 1f), new Color(0.68f, 0.48f, 1f, 1f), UiPalette.Text
    };

    // =======================================================================
    //  Lifecycle
    // =======================================================================
    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(this);
            return;
        }
        instance = this;
        IsPaused = false;

        BuildCanvas();
        BuildHud();
        BuildMenuOverlay();
        BuildVignettes();
        BuildPopupLayer();
        BuildFxLayer();
        BuildModalLayer();

        GameManager.OnInitializeGameStateController(this);
    }

    private void Start()
    {
        ScoreManager score = ScoreManager.instance;
        if (score != null)
        {
            score.DriftBanked += HandleDriftBanked;
            score.DriftBroken += HandleDriftBroken;
            score.NearMiss += HandleNearMiss;
            score.Refueled += HandleRefueled;
            score.RunCompleted += HandleRunFinished;
        }
        GameManager.OnMoneyChanged += HandleMoneyChanged;

        ApplyState(GameManager.gameState);
    }

    private void OnDestroy()
    {
        ScoreManager score = ScoreManager.instance;
        if (score != null)
        {
            score.DriftBanked -= HandleDriftBanked;
            score.DriftBroken -= HandleDriftBroken;
            score.NearMiss -= HandleNearMiss;
            score.Refueled -= HandleRefueled;
            score.RunCompleted -= HandleRunFinished;
        }
        GameManager.OnMoneyChanged -= HandleMoneyChanged;
        GameManager.OnDeleteGameStateController(this);

        if (instance == this)
        {
            instance = null;
            if (IsPaused)
            {
                IsPaused = false;
                AudioListener.pause = false;
            }
        }
    }

    private void Update()
    {
        float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (Input.GetKeyDown(KeyCode.Escape)) HandleEscape();

        UpdateModalAnimation(udt);
        UpdateHud(udt);
        UpdateVignettes(udt);
        UpdatePopups(udt);
        UpdateConfetti(udt);
        UpdateUnlockBanner(udt);
        UpdateShopBars(udt);
        UpdateResultsCount(udt);
    }

    /// <summary>Clears pause state right before a scene reload.</summary>
    public static void ResetForReload()
    {
        IsPaused = false;
        AudioListener.pause = false;
    }

    // =======================================================================
    //  State machine
    // =======================================================================
    private void ApplyState(GameState state)
    {
        bool inPlay = state == GameState.Play;
        bool inRun = inPlay || state == GameState.WaitLose;
        _hudRoot.gameObject.SetActive(inRun);
        _menuRoot.gameObject.SetActive(state == GameState.Menu);
        _pauseButton.gameObject.SetActive(inPlay);

        if (state == GameState.Menu)
        {
            RefreshBestChip();
        }
        else if (inPlay)
        {
            ResetHudRunValues();
            StartGoAndHint();
            Sfx.PlayStart();
        }
    }

    private void ResetHudRunValues()
    {
        _shownScore = 0f;
        _lastScoreInt = -1;
        _lastPendingInt = -1;
        _lastCombo = -1;
        _lastDriftStatus = -1;
        _scorePunch = 0f;
        _driftCardPunch = 0f;
        _lowFuelLatched = false;
        _damageAlpha = 0f;
        _boostAlpha = 0f;
        _refuelAlpha = 0f;
        if (_lastScoreInt != 0 && _scoreDigits != null) _scoreDigits.text = "0";
    }

    private void StartGoAndHint()
    {
        _goTimer = 0f;
        _hintTimer = HintDuration;
        if (_goBannerText != null) _goBannerText.text = "GO!";
    }

    public void OnInitializeAction(GameState previousState) { }

    public void OnMenuAction(GameState previousState)
    {
        ForceUnpause();
        if (_activeModal != ModalKind.None) HideModal();
        _hudRoot.gameObject.SetActive(false);
        _menuRoot.gameObject.SetActive(true);
        _pauseButton.gameObject.SetActive(false);
        RefreshBestChip();
    }

    public void OnPlayAction(GameState previousState)
    {
        ForceUnpause();
        if (_activeModal != ModalKind.None) HideModal();
        if (previousState == GameState.Menu || previousState == GameState.Initialize)
        {
            ResetHudRunValues();
        }
        _menuRoot.gameObject.SetActive(false);
        _hudRoot.gameObject.SetActive(true);
        _pauseButton.gameObject.SetActive(true);
        StartGoAndHint();
        Sfx.PlayStart();
    }

    public void OnWaitForLoseAction(GameState previousState)
    {
        ForceUnpause();
        if (_activeModal != ModalKind.None) HideModal();
        _pauseButton.gameObject.SetActive(false);
    }

    public void OnShowAdAction(GameState previousState)
    {
        ForceUnpause();
        HideModal();
        _hudRoot.gameObject.SetActive(false);
        _menuRoot.gameObject.SetActive(false);
        _pauseButton.gameObject.SetActive(false);
    }

    public void OnContnueAction(GameState previousState) { }

    public void OnFinishAction(GameState previousState)
    {
        ForceUnpause();
        if (_activeModal != ModalKind.None) HideModal();
        _hudRoot.gameObject.SetActive(false);
        _menuRoot.gameObject.SetActive(false);
        _pauseButton.gameObject.SetActive(false);
        if (_resultsSummary != null) PresentResults(true);
    }

    public void OnRestartAction(GameState previousState)
    {
        ForceUnpause();
        HideModal();
    }

    private void ForceUnpause()
    {
        if (!IsPaused) return;
        IsPaused = false;
        AudioListener.pause = false;
    }

    // =======================================================================
    //  Pause / escape
    // =======================================================================
    private void PauseGame()
    {
        if (IsPaused || GameManager.gameState != GameState.Play) return;
        IsPaused = true;
        JuiceRuntime.CancelHitStop(false);
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Sfx.PlayPause();
        RefreshPauseSummary();
        ShowModal(ModalKind.Pause);
    }

    private void ResumeGame()
    {
        if (IsPaused)
        {
            IsPaused = false;
            AudioListener.pause = false;
            JuiceRuntime.CancelHitStop(false);
            Time.timeScale = 1f;
            Sfx.PlayResume();
        }
        HideModal();
    }

    private void RefreshPauseSummary()
    {
        if (_pauseSummaryText == null) return;
        int score = ScoreManager.instance != null ? ScoreManager.instance.DisplayScore : 0;
        _pauseSummaryText.text = "SCORE " + score.ToString("N0", CultureInfo.InvariantCulture)
            + "   •   BEST " + LeaderboardSystem.GetBestScore().ToString("N0", CultureInfo.InvariantCulture);
    }

    private void HandleEscape()
    {
        if (_activeModal != ModalKind.None)
        {
            switch (_activeModal)
            {
                case ModalKind.Pause: ResumeGame(); break;
                case ModalKind.HowTo: Sfx.PlayBack(); HideModal(); break;
                case ModalKind.Settings: CloseSettings(); break;
                case ModalKind.Leaderboard: CloseLeaderboard(); break;
                case ModalKind.Shop: CloseShop(); break;
                case ModalKind.Results: break;
            }
            return;
        }
        if (GameManager.gameState == GameState.Play) PauseGame();
    }

    private void HandleMoneyChanged(int amount)
    {
        if (_shopRoot != null && _shopRoot.gameObject.activeSelf)
        {
            RefreshShopMoney();
            RefreshShopAction();
        }
    }

    // =======================================================================
    //  ScoreManager events
    // =======================================================================
    private static string FormatMultiplier(int combo)
    {
        float mult = Mathf.Min(4f, 1f + 0.5f * combo);
        return mult.ToString("0.0", CultureInfo.InvariantCulture);
    }

    private Vector3 CarWorldPosition()
    {
        return Car.instance != null ? Car.instance.transform.position : Vector3.zero;
    }

    private void HandleDriftBanked(int points, int combo)
    {
        _scorePunch = 1f;
        Vector3 pos = CarWorldPosition();
        ShowPopup("+" + points.ToString(CultureInfo.InvariantCulture), UiPalette.Gold, pos + Vector3.up * 0.8f, 28f);
        if (combo >= 2)
        {
            ShowPopup("CHAIN x" + FormatMultiplier(combo), UiPalette.Cyan, pos + Vector3.up * 1.55f, 18f, 1f, false);
        }
    }

    private void HandleDriftBroken(int lost)
    {
        Vector3 pos = CarWorldPosition();
        if (lost > 0)
        {
            _driftCardPunch = 1f;
            ShowPopup("DRIFT LOST  -" + lost.ToString(CultureInfo.InvariantCulture), UiPalette.Red, pos + Vector3.up * 0.8f, 21f, 1.1f, false);
        }
        else if (ScoreManager.instance != null && ScoreManager.instance.Combo == 0)
        {
            ShowPopup("CHAIN BROKEN", UiPalette.Amber, pos + Vector3.up * 0.8f, 19f, 0.95f, false);
        }
    }

    private void HandleNearMiss(int bonus)
    {
        ShowPopup("NEAR MISS  +" + bonus.ToString(CultureInfo.InvariantCulture), UiPalette.Cyan, CarWorldPosition() + Vector3.up * 0.9f, 21f, 1f, false);
    }

    private void HandleRefueled(int bonus)
    {
        ShowPopup("REFUEL  +" + bonus.ToString(CultureInfo.InvariantCulture), UiPalette.Green, CarWorldPosition() + Vector3.up * 0.9f, 23f, 1.1f, false);
        _fuelPulse = 1f;
        _refuelAlpha = 1f;
        if (_fuelBarFillImage != null) _fuelBarFillImage.color = UiPalette.Green;
    }

    private void HandleRunFinished(RunSummary summary)
    {
        _resultsSummary = summary;
        if (GameManager.gameState == GameState.Finish) PresentResults(true);
    }

    // =======================================================================
    //  Public feedback hooks (called from Car / other gameplay scripts)
    // =======================================================================
    public void PulseDamage()
    {
        if (!TryFlash()) return;
        _damageAlpha = 1f;
    }

    public void PulseBoost()
    {
        _boostAlpha = Mathf.Max(_boostAlpha, 0.8f);
    }

    public void ShowPopup(string text, Color color, Vector3 worldPos, float fontSize = 24f, float life = PopupLife, bool displayFont = true)
    {
        if (_popups == null) return;
        Camera cam = CameraManager.mainCamera;
        if (cam == null || _popupLayer == null) return;
        Vector3 screen = cam.WorldToScreenPoint(worldPos);
        if (screen.z < 0f)
        {
            screen = new Vector3(Screen.width * 0.5f, Screen.height * 0.55f, 0f);
        }
        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_popupLayer, screen, null, out local))
        {
            local = Vector2.zero;
        }

        PopupEntry entry = null;
        for (int i = 0; i < _popups.Length; i++)
        {
            int idx = (_popupCursor + i) % _popups.Length;
            if (!_popups[idx].active) { entry = _popups[idx]; _popupCursor = (idx + 1) % _popups.Length; break; }
        }
        if (entry == null)
        {
            entry = _popups[_popupCursor];
            _popupCursor = (_popupCursor + 1) % _popups.Length;
        }

        entry.active = true;
        entry.age = 0f;
        entry.life = Mathf.Max(0.2f, life);
        entry.start = local;
        entry.rise = JuiceSettings.ReduceMotion ? PopupRise * 0.35f : PopupRise;
        entry.text.font = displayFont ? UiFonts.Display : UiFonts.Body;
        entry.text.fontStyle = displayFont ? FontStyles.Normal : FontStyles.Bold;
        entry.text.fontSize = fontSize;
        entry.text.color = color;
        entry.text.text = text;
        entry.rt.anchoredPosition = local;
        entry.rt.localScale = Vector3.one;
        entry.rt.gameObject.SetActive(true);
    }

    /// <summary>Rolling 1-second window: at most three full-screen flash pulses.</summary>
    private bool TryFlash()
    {
        if (!JuiceSettings.FlashesAllowed) return false;
        float now = Time.unscaledTime;
        int count = 0;
        for (int i = 0; i < _flashTimes.Length; i++)
        {
            if (now - _flashTimes[i] < FlashWindow) count++;
        }
        if (count >= MaxFlashesPerSecond) return false;
        _flashTimes[_flashCursor] = now;
        _flashCursor = (_flashCursor + 1) % _flashTimes.Length;
        return true;
    }

    public void ShowUnlockBanner(string carName)
    {
        if (_unlockBannerRoot == null) return;
        _unlockBannerName.text = carName;
        _unlockBannerRoot.gameObject.SetActive(true);
        _unlockBannerRoot.SetAsLastSibling();
        _bannerTime = 0f;
        _unlockBannerGroup.alpha = 0f;
        _unlockBannerRoot.anchoredPosition = new Vector2(0f, BannerTopY + 26f);
    }

    // =======================================================================
    //  Layout helpers
    // =======================================================================
    private static RectTransform Anchor(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        RectTransform rt = Ui.Rect(name, parent);
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    private static RectTransform NewTL(Transform p, string n, float x, float y, float w, float h) =>
        Anchor(p, n, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, h));
    private static RectTransform NewTC(Transform p, string n, float x, float y, float w, float h) =>
        Anchor(p, n, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(w, h));
    private static RectTransform NewTR(Transform p, string n, float x, float y, float w, float h) =>
        Anchor(p, n, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(x, y), new Vector2(w, h));
    private static RectTransform NewMC(Transform p, string n, float x, float y, float w, float h) =>
        Anchor(p, n, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(w, h));
    private static RectTransform NewBC(Transform p, string n, float x, float y, float w, float h) =>
        Anchor(p, n, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(x, y), new Vector2(w, h));
    private static RectTransform NewBL(Transform p, string n, float x, float y, float w, float h) =>
        Anchor(p, n, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(x, y), new Vector2(w, h));
    private static RectTransform NewBR(Transform p, string n, float x, float y, float w, float h) =>
        Anchor(p, n, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(x, y), new Vector2(w, h));

    private static void PlaceTL(RectTransform rt, float x, float y, float w, float h) => SetPlace(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), x, y, w, h);
    private static void PlaceTC(RectTransform rt, float x, float y, float w, float h) => SetPlace(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), x, y, w, h);
    private static void PlaceTR(RectTransform rt, float x, float y, float w, float h) => SetPlace(rt, new Vector2(1f, 1f), new Vector2(1f, 1f), x, y, w, h);
    private static void PlaceMC(RectTransform rt, float x, float y, float w, float h) => SetPlace(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), x, y, w, h);
    private static void PlaceBC(RectTransform rt, float x, float y, float w, float h) => SetPlace(rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), x, y, w, h);
    private static void PlaceBL(RectTransform rt, float x, float y, float w, float h) => SetPlace(rt, new Vector2(0f, 0f), new Vector2(0f, 0f), x, y, w, h);
    private static void PlaceBR(RectTransform rt, float x, float y, float w, float h) => SetPlace(rt, new Vector2(1f, 0f), new Vector2(1f, 0f), x, y, w, h);

    private static void SetPlace(RectTransform rt, Vector2 anchor, Vector2 pivot, float x, float y, float w, float h)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
    }

    private static void DisableRaycasts(GameObject go)
    {
        Graphic[] graphics = go.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++) graphics[i].raycastTarget = false;
    }

    private static RectTransform SetupBarFill(RectTransform track, string name, Color color)
    {
        RectTransform fill = Ui.Rect(name, track);
        fill.anchorMin = new Vector2(0f, 0f);
        fill.anchorMax = new Vector2(0f, 1f);
        fill.pivot = new Vector2(0f, 0.5f);
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;
        Ui.AddPanel(fill, color, false, true);
        return fill;
    }

    private static void SetBarFill(RectTransform fill, float value)
    {
        if (fill == null) return;
        float t = Mathf.Clamp01(value);
        fill.anchorMin = new Vector2(0f, 0f);
        fill.anchorMax = new Vector2(t, 1f);
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;
    }

    // =======================================================================
    //  Canvas
    // =======================================================================
    private void BuildCanvas()
    {
        GameObject canvasGo = new GameObject("[GameUiCanvas]", typeof(RectTransform));
        canvasGo.layer = 5;
        canvasGo.transform.SetParent(transform, false);

        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = CanvasSortingOrder;
        canvas.pixelPerfect = false;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(800f, 600f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1f;
        scaler.referencePixelsPerUnit = 100f;

        canvasGo.AddComponent<GraphicRaycaster>();

        _canvasRect = (RectTransform)canvasGo.transform;

        _safeArea = Ui.Rect("SafeArea", _canvasRect);
        _safeArea.Stretch();
        _safeArea.gameObject.AddComponent<SafeAreaFitter>();
        _vignetteLayer = Ui.Rect("VignetteLayer", _canvasRect);
        _vignetteLayer.Stretch();
        _popupLayer = Ui.Rect("PopupLayer", _canvasRect);
        _popupLayer.Stretch();
        _modalLayer = Ui.Rect("ModalLayer", _canvasRect);
        _modalLayer.Stretch();
        _fxLayer = Ui.Rect("FxLayer", _canvasRect);
        _fxLayer.Stretch();
    }

    // =======================================================================
    //  HUD
    // =======================================================================
    private void BuildHud()
    {
        _hudRoot = Ui.Rect("Hud", _safeArea);
        _hudRoot.Stretch();

        // --- Score card (top center, below the persistent Money display) ---
        _scoreCardRect = Ui.Card(_hudRoot, "ScoreCard", new Color(0.055f, 0.07f, 0.13f, 0.82f), UiPalette.Border, 1.5f);
        PlaceTC(_scoreCardRect, 0f, -50f, 186f, 54f);
        TextMeshProUGUI scoreLabel = Ui.Text(_scoreCardRect, "Label", "SCORE", 10f, UiPalette.Muted, TextAlignmentOptions.Left, false, true);
        PlaceTL(scoreLabel.rectTransform, 12f, -6f, 90f, 14f);
        _scoreDigits = Ui.Text(_scoreCardRect, "Digits", "0", 30f, UiPalette.Text, TextAlignmentOptions.Right, true);
        PlaceTL(_scoreDigits.rectTransform, 34f, -16f, 140f, 34f);

        // --- Drift card (top left, under the speed gauge) -------------------
        _driftCardRect = Ui.Card(_hudRoot, "DriftCard", new Color(0.055f, 0.07f, 0.13f, 0.82f), UiPalette.Border, 1.5f);
        PlaceTL(_driftCardRect, 10f, -108f, 164f, 82f);
        TextMeshProUGUI driftLabel = Ui.Text(_driftCardRect, "Label", "DRIFT", 10f, UiPalette.Muted, TextAlignmentOptions.Left, false, true);
        PlaceTL(driftLabel.rectTransform, 10f, -6f, 80f, 14f);

        RectTransform chip = NewTR(_driftCardRect, "MultiplierChip", -8f, -5f, 54f, 18f);
        Ui.AddPanel(chip, UiPalette.Ink3, false, true);
        _driftMultiplierText = Ui.Text(chip, "Text", "x1.0", 11.5f, UiPalette.Muted, TextAlignmentOptions.Center, false, true);
        _driftMultiplierText.rectTransform.Stretch();

        _driftPendingText = Ui.Text(_driftCardRect, "Pending", "0", 28f, UiPalette.Gold, TextAlignmentOptions.Left, true);
        PlaceTL(_driftPendingText.rectTransform, 10f, -20f, 130f, 28f);

        RectTransform driftTrack = NewTL(_driftCardRect, "BankTrack", 10f, -53f, 144f, 7f);
        Ui.AddPanel(driftTrack, new Color(1f, 1f, 1f, 0.1f), false, true);
        _driftBarFill = SetupBarFill(driftTrack, "Fill", UiPalette.Gold);
        _driftBarImage = _driftBarFill.GetComponent<Image>();

        _driftStatusText = Ui.Text(_driftCardRect, "Status", "NO CHAIN", 9.5f, UiPalette.Muted, TextAlignmentOptions.Left, false, true);
        PlaceTL(_driftStatusText.rectTransform, 10f, -63f, 144f, 14f);

        // --- Fuel bar (top right, under the fuel gauge) ---------------------
        RectTransform fuelCard = Ui.Card(_hudRoot, "FuelCard", new Color(0.055f, 0.07f, 0.13f, 0.82f), UiPalette.Border, 1.5f);
        PlaceTR(fuelCard, -8f, -108f, 164f, 34f);
        _fuelLabel = Ui.Text(fuelCard, "Label", "FUEL", 10f, UiPalette.Muted, TextAlignmentOptions.Left, false, true);
        PlaceTL(_fuelLabel.rectTransform, 10f, -4f, 110f, 13f);
        RectTransform fuelTrack = NewTL(fuelCard, "Track", 10f, -20f, 144f, 8f);
        Ui.AddPanel(fuelTrack, new Color(1f, 1f, 1f, 0.1f), false, true);
        _fuelBarFill = SetupBarFill(fuelTrack, "Fill", UiPalette.Cyan);
        _fuelBarFillImage = _fuelBarFill.GetComponent<Image>();
        SetBarFill(_fuelBarFill, 1f);

        // --- GO banner & control hint ---------------------------------------
        _goBannerText = Ui.Text(_hudRoot, "GoBanner", "GO!", 88f, UiPalette.Gold, TextAlignmentOptions.Center, false, true);
        PlaceMC(_goBannerText.rectTransform, 0f, 40f, 420f, 120f);
        _goGroup = _goBannerText.gameObject.AddComponent<CanvasGroup>();
        _goGroup.alpha = 0f;

        _hintText = Ui.Text(_hudRoot, "Hint", "Hold & drag the wheel to steer  •  Drift, chain and bank your score", 11f, UiPalette.Muted, TextAlignmentOptions.Center, false, false);
        PlaceTC(_hintText.rectTransform, 0f, -108f, 500f, 20f);
        _hintGroup = _hintText.gameObject.AddComponent<CanvasGroup>();
        _hintGroup.alpha = 0f;

        DisableRaycasts(_hudRoot.gameObject);

        // --- Pause button (kept outside the raycast-free HUD root) -----------
        _pauseButton = Ui.Button(_safeArea, "PauseButton", "", 42f, 42f, new Color(0.1f, 0.135f, 0.23f, 0.92f), UiPalette.Text, 16f, PauseGame, false, true);
        PlaceTL((RectTransform)_pauseButton.transform, 104f, -6f, 42f, 42f);
        RectTransform bar1 = NewMC(_pauseButton.transform, "Bar1", -5f, 0f, 5f, 16f);
        Ui.AddImage(bar1, UiSprites.RoundedSmall, UiPalette.Text, false, Image.Type.Sliced);
        RectTransform bar2 = NewMC(_pauseButton.transform, "Bar2", 5f, 0f, 5f, 16f);
        Ui.AddImage(bar2, UiSprites.RoundedSmall, UiPalette.Text, false, Image.Type.Sliced);
        _pauseButton.gameObject.SetActive(false);
    }

    private void UpdateHud(float udt)
    {
        if (_hudRoot == null) return;

        // GO banner.
        if (_goGroup != null)
        {
            if (_goTimer >= 0f)
            {
                _goTimer += udt;
                if (_goTimer >= GoBannerDuration)
                {
                    _goTimer = -1f;
                    _goGroup.alpha = 0f;
                }
                else
                {
                    float t = _goTimer / GoBannerDuration;
                    float pop = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.25f), 3f);
                    float fade = t > 0.55f ? 1f - Mathf.Clamp01((t - 0.55f) / 0.45f) : 1f;
                    _goGroup.alpha = fade;
                    float scale = JuiceSettings.ReduceMotion ? 1f : Mathf.Lerp(0.55f, 1.08f, pop) - 0.08f * Mathf.Clamp01((t - 0.25f) / 0.75f);
                    _goBannerText.rectTransform.localScale = Vector3.one * scale;
                }
            }
        }

        // Control hint fade.
        if (_hintGroup != null)
        {
            if (_hintTimer > 0f)
            {
                _hintTimer -= udt;
                _hintGroup.alpha = Mathf.Clamp01(_hintTimer / HintFadeTime);
                if (_hintTimer <= 0f) _hintTimer = -1f;
            }
        }

        if (!_hudRoot.gameObject.activeSelf) return;

        ScoreManager score = ScoreManager.instance;
        Car car = Car.instance;

        // --- Score count-up ------------------------------------------------
        float targetScore = score != null ? score.DisplayScore : 0f;
        _shownScore = Mathf.Lerp(_shownScore, targetScore, 1f - Mathf.Exp(-ScoreLerpRate * udt));
        if (Mathf.Abs(targetScore - _shownScore) < 0.6f) _shownScore = targetScore;
        int shownInt = Mathf.FloorToInt(_shownScore + 0.001f);
        if (shownInt != _lastScoreInt)
        {
            _lastScoreInt = shownInt;
            _scoreDigits.text = shownInt.ToString("N0", CultureInfo.InvariantCulture);
        }
        _scorePunch *= Mathf.Exp(-PunchDecayRate * udt);
        float scoreScale = 1f + (JuiceSettings.ReduceMotion ? 0f : 0.12f * _scorePunch);
        _scoreDigits.rectTransform.localScale = Vector3.one * scoreScale;

        // --- Drift card ----------------------------------------------------
        if (score != null)
        {
            int combo = score.Combo;
            if (combo != _lastCombo)
            {
                _lastCombo = combo;
                _driftMultiplierText.text = "x" + FormatMultiplier(combo);
                _driftMultiplierText.color = combo > 0 ? UiPalette.Gold : UiPalette.Muted;
            }

            int pending = score.PendingPoints;
            if (pending != _lastPendingInt)
            {
                _lastPendingInt = pending;
                _driftPendingText.text = pending.ToString(CultureInfo.InvariantCulture);
                _driftPendingText.color = pending > 0 ? UiPalette.Gold : new Color(0.68f, 0.73f, 0.85f, 0.55f);
            }

            bool driftActive = score.DriftActive;
            float bankFill = score.BankFill;
            float chainFill = score.ChainFill;
            int status;
            if (_driftCardPunch > 0.3f) status = 4;
            else if (driftActive) status = 0;
            else if (pending >= 8 && bankFill > 0f) status = 1;
            else if (combo > 0 && chainFill > 0f) status = 2;
            else status = 3;

            if (status != _lastDriftStatus)
            {
                _lastDriftStatus = status;
                switch (status)
                {
                    case 0: _driftStatusText.text = "DRIFTING"; _driftStatusText.color = UiPalette.Amber; break;
                    case 1: _driftStatusText.text = "BANKING..."; _driftStatusText.color = UiPalette.Gold; break;
                    case 2: _driftStatusText.text = "CHAIN READY"; _driftStatusText.color = UiPalette.Cyan; break;
                    case 4: _driftStatusText.text = "CHAIN BROKEN"; _driftStatusText.color = UiPalette.Red; break;
                    default: _driftStatusText.text = "NO CHAIN"; _driftStatusText.color = UiPalette.Muted; break;
                }
            }

            bool bankPhase = pending >= 8 && !driftActive;
            if (bankPhase)
            {
                SetBarFill(_driftBarFill, bankFill);
                _driftBarImage.color = UiPalette.Gold;
            }
            else
            {
                SetBarFill(_driftBarFill, combo > 0 ? chainFill : (pending >= 8 ? 1f : 0f));
                _driftBarImage.color = pending >= 8 ? UiPalette.Gold : UiPalette.Cyan;
            }
        }

        _driftCardPunch *= Mathf.Exp(-4.5f * udt);
        float driftScale = 1f + (JuiceSettings.ReduceMotion ? 0f : 0.05f * _driftCardPunch);
        _driftCardRect.localScale = Vector3.one * driftScale;

        // --- Fuel bar ------------------------------------------------------
        float fuel = car != null ? Mathf.Clamp01(car.fule) : 0f;
        SetBarFill(_fuelBarFill, fuel);
        bool low = fuel <= LowFuelEnterThreshold;
        int labelState = low ? 1 : 0;
        if (labelState != _lastFuelLabelState)
        {
            _lastFuelLabelState = labelState;
            _fuelLabel.text = low ? "LOW FUEL" : "FUEL";
            _fuelLabel.color = low ? UiPalette.Red : UiPalette.Muted;
        }
        _fuelPulse *= Mathf.Exp(-4f * udt);
        if (_fuelPulse < 0.01f) _fuelPulse = 0f;
        Color fuelColor = low ? UiPalette.Red : UiPalette.Cyan;
        if (_fuelPulse > 0f) fuelColor = Color.Lerp(fuelColor, UiPalette.Green, _fuelPulse);
        _fuelBarFillImage.color = fuelColor;
    }

    // =======================================================================
    //  Menu overlay
    // =======================================================================
    private void BuildMenuOverlay()
    {
        _menuRoot = Ui.Rect("MenuOverlay", _safeArea);
        _menuRoot.Stretch();

        Color cornerBg = new Color(0.1f, 0.135f, 0.23f, 0.92f);

        Button help = Ui.Button(_menuRoot, "HelpButton", "?", 42f, 42f, cornerBg, UiPalette.Text, 20f, OpenHowToFromMenu, false, true);
        PlaceTL((RectTransform)help.transform, 8f, -8f, 42f, 42f);

        Button settings = Ui.Button(_menuRoot, "SettingsButton", "SETTINGS", 104f, 42f, cornerBg, UiPalette.Text, 12f, OpenSettingsFromMenu, false, true);
        PlaceTR((RectTransform)settings.transform, -8f, -8f, 104f, 42f);

        Button board = Ui.Button(_menuRoot, "LeaderboardButton", "LEADERBOARD", 132f, 34f, new Color(0.16f, 0.2f, 0.32f, 0.92f), UiPalette.Text, 11.5f, OpenLeaderboardFromMenu, false, true);
        PlaceTL((RectTransform)board.transform, 8f, -56f, 132f, 34f);

        // Best score chip below the Money display.
        RectTransform bestChip = Ui.Card(_menuRoot, "BestChip", new Color(0.055f, 0.07f, 0.13f, 0.8f), UiPalette.Border, 1.5f);
        PlaceTC(bestChip, 0f, -56f, 170f, 30f);
        TextMeshProUGUI bestLabel = Ui.Text(bestChip, "Label", "BEST", 10.5f, UiPalette.Gold, TextAlignmentOptions.Left, false, true);
        PlaceTL(bestLabel.rectTransform, 12f, -7f, 50f, 16f);
        _bestChipDigits = Ui.Text(bestChip, "Digits", "0", 18f, UiPalette.Text, TextAlignmentOptions.Right, true);
        PlaceTL(_bestChipDigits.rectTransform, 58f, -4f, 98f, 22f);
        DisableRaycasts(bestChip.gameObject);

        // Caption buttons for the original corner icons.
        Button garage = Ui.Button(_menuRoot, "GarageButton", "GARAGE", 112f, 32f, UiPalette.ButtonPrimary, UiPalette.ButtonTextDark, 13f, OpenShop, false, true);
        PlaceBL((RectTransform)garage.transform, 10f, 208f, 112f, 32f);

        Button shop = Ui.Button(_menuRoot, "ShopButton", "SHOP", 112f, 32f, new Color(0.17f, 0.23f, 0.4f, 1f), UiPalette.Text, 13f, OpenShop, false, true);
        PlaceBR((RectTransform)shop.transform, -10f, 208f, 112f, 32f);

        TextMeshProUGUI hint = Ui.Text(_menuRoot, "MenuHint", "Tap PLAY to start  •  Drift, chain and bank for a high score", 11f, UiPalette.Muted, TextAlignmentOptions.Center, false, false);
        PlaceBC(hint.rectTransform, 0f, 12f, 520f, 20f);

        HookOriginalMenuButtons();
    }

    private void HookOriginalMenuButtons()
    {
        if (MenuManager.instance == null) return;
        Transform root = MenuManager.instance.transform;

        Transform carT = root.Find("Buttons/CarSelection");
        if (carT != null)
        {
            Button b = carT.GetComponent<Button>();
            if (b != null) b.onClick.AddListener(HandleOriginalGarageButtonClick);
        }

        Transform shopT = root.Find("Buttons/Shop");
        if (shopT != null)
        {
            Button b = shopT.GetComponent<Button>();
            if (b != null) b.onClick.AddListener(HandleOriginalShopButtonClick);
        }
    }

    private void HandleOriginalGarageButtonClick()
    {
        if (GameManager.gameState != GameState.Menu) return;
        if (MenuManager.instance != null) MenuManager.instance.OnCarSelectionCloseButtonClick();
        DeactivateOriginalCarPanel();
        OpenShop();
    }

    private void HandleOriginalShopButtonClick()
    {
        if (GameManager.gameState != GameState.Menu) return;
        if (MenuManager.instance != null) MenuManager.instance.OnCarSelectionCloseButtonClick();
        DeactivateOriginalCarPanel();
        OpenShop();
    }

    private void DeactivateOriginalCarPanel()
    {
        if (MenuManager.instance == null) return;
        Transform panel = MenuManager.instance.transform.Find("CarSelectionPanel");
        if (panel != null && panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
    }

    private void RefreshBestChip()
    {
        if (_bestChipDigits == null) return;
        _bestChipDigits.text = LeaderboardSystem.GetBestScore().ToString("N0", CultureInfo.InvariantCulture);
    }

    private void OpenHowToFromMenu()
    {
        Sfx.PlayClick();
        ShowModal(ModalKind.HowTo);
    }

    private void OpenSettingsFromMenu()
    {
        Sfx.PlayClick();
        OpenSettings(ModalKind.None);
    }

    private void OpenLeaderboardFromMenu()
    {
        Sfx.PlayClick();
        OpenLeaderboard(ModalKind.None);
    }

    // =======================================================================
    //  Vignettes
    // =======================================================================
    private Image CreateVignetteImage(string name, Color color)
    {
        RectTransform rt = Ui.Rect(name, _vignetteLayer);
        rt.Stretch();
        return Ui.AddImage(rt, UiSprites.Vignette, new Color(color.r, color.g, color.b, 0f), false, Image.Type.Simple);
    }

    private void BuildVignettes()
    {
        _damageVignette = CreateVignetteImage("DamageVignette", UiPalette.Red);
        _fuelVignette = CreateVignetteImage("FuelVignette", UiPalette.Amber);
        _boostVignette = CreateVignetteImage("BoostVignette", UiPalette.Cyan);
        _refuelVignette = CreateVignetteImage("RefuelVignette", UiPalette.Green);
    }

    private static void SetImageAlpha(Image image, float alpha)
    {
        if (image == null) return;
        Color c = image.color;
        c.a = Mathf.Clamp01(alpha);
        image.color = c;
    }

    private void UpdateVignettes(float udt)
    {
        _damageAlpha *= Mathf.Exp(-DamageFadeRate * udt);
        if (_damageAlpha < 0.01f) _damageAlpha = 0f;
        SetImageAlpha(_damageVignette, _damageAlpha * 0.55f);

        _boostAlpha *= Mathf.Exp(-BoostFadeRate * udt);
        if (_boostAlpha < 0.01f) _boostAlpha = 0f;
        SetImageAlpha(_boostVignette, _boostAlpha * 0.4f);

        _refuelAlpha *= Mathf.Exp(-BoostFadeRate * udt);
        if (_refuelAlpha < 0.01f) _refuelAlpha = 0f;
        SetImageAlpha(_refuelVignette, _refuelAlpha * 0.42f);

        Car car = Car.instance;
        bool inRun = GameManager.gameState == GameState.Play || GameManager.gameState == GameState.WaitLose;
        float target = 0f;
        if (car != null && inRun)
        {
            float fuel = Mathf.Clamp01(car.fule);
            if (fuel > LowFuelEnterThreshold + 0.05f) _lowFuelLatched = false;
            else if (fuel <= LowFuelThreshold) _lowFuelLatched = true;
            if (_lowFuelLatched)
            {
                float pulse = JuiceSettings.ReduceMotion ? 0f : 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.2f);
                target = 0.14f + 0.12f * pulse;
            }
        }
        _fuelAlpha = Mathf.Lerp(_fuelAlpha, target, 1f - Mathf.Exp(-4f * udt));
        if (_fuelAlpha < 0.005f) _fuelAlpha = 0f;
        SetImageAlpha(_fuelVignette, _fuelAlpha);
    }

    // =======================================================================
    //  Popups
    // =======================================================================
    private void BuildPopupLayer()
    {
        _popups = new PopupEntry[PopupPoolSize];
        for (int i = 0; i < PopupPoolSize; i++)
        {
            TextMeshProUGUI text = Ui.Text(_popupLayer, "Popup_" + i, "", 24f, UiPalette.Gold, TextAlignmentOptions.Center, true, false, false);
            RectTransform rt = text.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(360f, 46f);
            rt.anchoredPosition = Vector2.zero;
            rt.gameObject.SetActive(false);
            _popups[i] = new PopupEntry { rt = rt, text = text, active = false };
        }
    }

    private void UpdatePopups(float udt)
    {
        if (_popups == null) return;
        for (int i = 0; i < _popups.Length; i++)
        {
            PopupEntry p = _popups[i];
            if (!p.active) continue;
            p.age += udt;
            float t = p.age / p.life;
            if (t >= 1f)
            {
                p.active = false;
                p.rt.gameObject.SetActive(false);
                continue;
            }
            float ease = 1f - (1f - t) * (1f - t);
            p.rt.anchoredPosition = p.start + new Vector2(0f, p.rise * ease);
            float scale;
            if (JuiceSettings.ReduceMotion) scale = 1f;
            else if (t < 0.16f) scale = Mathf.Lerp(0.6f, 1.14f, t / 0.16f);
            else scale = Mathf.Lerp(1.14f, 1f, Mathf.Clamp01((t - 0.16f) / 0.14f));
            p.rt.localScale = Vector3.one * scale;

            Color c = p.text.color;
            c.a = t < 0.12f ? t / 0.12f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, t));
            p.text.color = c;
        }
    }

    // =======================================================================
    //  FX layer: UI confetti & unlock banner
    // =======================================================================
    private void BuildFxLayer()
    {
        _confettiRoot = Ui.Rect("ConfettiRoot", _fxLayer);
        _confettiRoot.Stretch();
        _confetti = new ConfettiEntry[ConfettiPoolSize];
        for (int i = 0; i < ConfettiPoolSize; i++)
        {
            RectTransform rt = Ui.Rect("Confetti_" + i, _confettiRoot);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(9f, 6f);
            Image img = Ui.AddImage(rt, UiSprites.RoundedSmall, Color.white, false, Image.Type.Simple);
            rt.gameObject.SetActive(false);
            _confetti[i] = new ConfettiEntry { rt = rt, image = img, active = false };
        }

        _unlockBannerRoot = Ui.Card(_fxLayer, "UnlockBanner", new Color(0.1f, 0.135f, 0.23f, 0.97f), UiPalette.Gold, 2f);
        PlaceTC(_unlockBannerRoot, 0f, BannerTopY, 340f, 74f);
        _unlockBannerGroup = _unlockBannerRoot.gameObject.AddComponent<CanvasGroup>();
        _unlockBannerGroup.alpha = 0f;
        _unlockBannerGroup.interactable = false;
        _unlockBannerGroup.blocksRaycasts = false;

        TextMeshProUGUI title = Ui.Text(_unlockBannerRoot, "Title", "NEW CAR UNLOCKED", 11f, UiPalette.Gold, TextAlignmentOptions.Center, false, true);
        PlaceTC(title.rectTransform, 0f, -9f, 300f, 16f);
        _unlockBannerName = Ui.Text(_unlockBannerRoot, "Name", "", 24f, UiPalette.Text, TextAlignmentOptions.Center, false, true);
        PlaceTC(_unlockBannerName.rectTransform, 0f, -30f, 316f, 32f);
        DisableRaycasts(_unlockBannerRoot.gameObject);
        _unlockBannerRoot.gameObject.SetActive(false);
    }

    private void EmitConfetti(int count)
    {
        if (_confetti == null) return;
        if (JuiceSettings.ReduceMotion) count = Mathf.Min(count, 8);
        for (int i = 0; i < count; i++)
        {
            ConfettiEntry entry = null;
            for (int j = 0; j < _confetti.Length; j++)
            {
                int idx = (_confettiCursor + j) % _confetti.Length;
                if (!_confetti[idx].active) { entry = _confetti[idx]; _confettiCursor = (idx + 1) % _confetti.Length; break; }
            }
            if (entry == null)
            {
                entry = _confetti[_confettiCursor];
                _confettiCursor = (_confettiCursor + 1) % _confetti.Length;
            }

            float x = UnityEngine.Random.Range(-300f, 300f);
            float y = UnityEngine.Random.Range(190f, 285f);
            entry.pos = new Vector2(x, y);
            entry.vel = new Vector2(UnityEngine.Random.Range(-140f, 140f) - x * 0.22f, UnityEngine.Random.Range(-260f, -70f));
            entry.width = UnityEngine.Random.Range(7f, 12f);
            entry.height = UnityEngine.Random.Range(5f, 9f);
            entry.rot = UnityEngine.Random.Range(0f, 360f);
            entry.rotSpeed = JuiceSettings.ReduceMotion ? 0f : UnityEngine.Random.Range(-420f, 420f);
            entry.age = 0f;
            entry.life = UnityEngine.Random.Range(1.6f, 2.5f);
            entry.color = ConfettiPalette[UnityEngine.Random.Range(0, ConfettiPalette.Length)];
            entry.rt.sizeDelta = new Vector2(entry.width, entry.height);
            entry.rt.anchoredPosition = entry.pos;
            entry.rt.localRotation = Quaternion.Euler(0f, 0f, entry.rot);
            entry.image.color = entry.color;
            entry.rt.gameObject.SetActive(true);
            entry.active = true;
        }
    }

    private void UpdateConfetti(float udt)
    {
        if (_confetti == null) return;
        for (int i = 0; i < _confetti.Length; i++)
        {
            ConfettiEntry c = _confetti[i];
            if (!c.active) continue;
            c.age += udt;
            if (c.age >= c.life)
            {
                c.active = false;
                c.rt.gameObject.SetActive(false);
                continue;
            }
            c.vel.y -= ConfettiGravity * udt;
            c.vel *= Mathf.Max(0f, 1f - ConfettiDrag * udt);
            c.pos += c.vel * udt;
            c.rot += c.rotSpeed * udt;
            c.rt.anchoredPosition = c.pos;
            c.rt.localRotation = Quaternion.Euler(0f, 0f, c.rot);
            Color col = c.color;
            float t = c.age / c.life;
            if (t > 0.72f) col.a = 1f - (t - 0.72f) / 0.28f;
            c.image.color = col;
        }
    }

    private void UpdateUnlockBanner(float udt)
    {
        if (_bannerTime < 0f || _unlockBannerRoot == null) return;
        _bannerTime += udt;
        float enter = Mathf.Clamp01(_bannerTime / BannerEnterTime);
        float exit = Mathf.Clamp01((_bannerTime - (BannerEnterTime + BannerHoldTime)) / BannerExitTime);
        float ease = 1f - Mathf.Pow(1f - enter, 3f);
        _unlockBannerGroup.alpha = ease * (1f - exit);
        _unlockBannerRoot.anchoredPosition = new Vector2(0f, BannerTopY + (1f - ease) * 26f);
        float scale = JuiceSettings.ReduceMotion ? 1f : Mathf.Lerp(0.86f, 1f, ease);
        _unlockBannerRoot.localScale = Vector3.one * scale;
        if (exit >= 1f)
        {
            _bannerTime = -1f;
            _unlockBannerRoot.gameObject.SetActive(false);
        }
    }

    // =======================================================================
    //  Modal infrastructure
    // =======================================================================
    private void BuildModalLayer()
    {
        BuildResults();
        BuildPause();
        BuildHowTo();
        BuildLeaderboard();
        BuildSettings();
        BuildShop();
    }

    private RectTransform CreateModalRoot(string name, float width, float height, Vector2 center, out CanvasGroup group, out RectTransform panel)
    {
        RectTransform root = Ui.Rect(name, _modalLayer);
        root.Stretch();
        Ui.AddImage(root, UiSprites.White, UiPalette.Dim, true);
        group = root.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = true;
        group.blocksRaycasts = true;
        panel = Ui.Card(root, "Panel", UiPalette.Ink2, UiPalette.Border, 2f);
        PlaceMC(panel, center.x, center.y, width, height);
        root.gameObject.SetActive(false);
        return root;
    }

    private static readonly ModalKind[] AllModals =
    {
        ModalKind.Results, ModalKind.Pause, ModalKind.HowTo,
        ModalKind.Leaderboard, ModalKind.Settings, ModalKind.Shop
    };

    private RectTransform RootFor(ModalKind kind)
    {
        switch (kind)
        {
            case ModalKind.Results: return _resultsRoot;
            case ModalKind.Pause: return _pauseRoot;
            case ModalKind.HowTo: return _howToRoot;
            case ModalKind.Leaderboard: return _lbRoot;
            case ModalKind.Settings: return _settingsRoot;
            case ModalKind.Shop: return _shopRoot;
            default: return null;
        }
    }

    private CanvasGroup GroupFor(ModalKind kind)
    {
        switch (kind)
        {
            case ModalKind.Results: return _resultsGroup;
            case ModalKind.Pause: return _pauseGroup;
            case ModalKind.HowTo: return _howToGroup;
            case ModalKind.Leaderboard: return _lbGroup;
            case ModalKind.Settings: return _settingsGroup;
            case ModalKind.Shop: return _shopGroup;
            default: return null;
        }
    }

    private RectTransform PanelFor(ModalKind kind)
    {
        switch (kind)
        {
            case ModalKind.Results: return _resultsPanel;
            case ModalKind.Pause: return _pausePanel;
            case ModalKind.HowTo: return _howToPanel;
            case ModalKind.Leaderboard: return _lbPanel;
            case ModalKind.Settings: return _settingsPanel;
            case ModalKind.Shop: return _shopPanel;
            default: return null;
        }
    }

    private CanvasGroup ActiveGroup() => GroupFor(_activeModal);
    private RectTransform ActivePanel() => PanelFor(_activeModal);

    private void SetModalVisible(ModalKind kind, bool visible)
    {
        RectTransform root = RootFor(kind);
        if (root == null) return;
        CanvasGroup group = GroupFor(kind);
        if (visible)
        {
            root.gameObject.SetActive(true);
            if (group != null)
            {
                group.alpha = 1f;
                group.interactable = true;
                group.blocksRaycasts = true;
            }
        }
        else
        {
            if (group != null) group.alpha = 0f;
            root.gameObject.SetActive(false);
        }
    }

    private void ShowModal(ModalKind kind)
    {
        if (kind == ModalKind.None)
        {
            HideModal();
            return;
        }

        if (_activeModal != ModalKind.None && _activeModal != kind)
        {
            // Settings and Leaderboard can be opened on top of the Pause / Results modal.
            bool keepUnder = ((kind == ModalKind.Settings || kind == ModalKind.Leaderboard) && _activeModal == ModalKind.Results)
                             || (kind == ModalKind.Settings && _activeModal == ModalKind.Pause)
                             || (kind == ModalKind.Shop && _activeModal == ModalKind.Results);
            if (!keepUnder) SetModalVisible(_activeModal, false);
        }

        _activeModal = kind;
        _modalT = 0f;
        RectTransform root = RootFor(kind);
        if (root == null) return;
        root.gameObject.SetActive(true);
        root.SetAsLastSibling();

        CanvasGroup group = GroupFor(kind);
        if (group != null)
        {
            group.alpha = 0f;
            group.interactable = true;
            group.blocksRaycasts = true;
        }
        RectTransform panel = PanelFor(kind);
        if (panel != null) panel.localScale = Vector3.one * ModalPopStartScale;
    }

    private void HideModal()
    {
        for (int i = 0; i < AllModals.Length; i++) SetModalVisible(AllModals[i], false);
        _activeModal = ModalKind.None;
        _modalT = 1f;
        _settingsReturn = ModalKind.None;
        _leaderboardReturn = ModalKind.None;
        _shopReturn = ModalKind.None;
    }

    private void UpdateModalAnimation(float udt)
    {
        if (_activeModal == ModalKind.None) return;
        CanvasGroup group = ActiveGroup();
        if (group == null) return;
        RectTransform panel = ActivePanel();

        if (_modalT < 1f)
        {
            _modalT = Mathf.Min(1f, _modalT + udt / ModalPopTime);
            float ease = 1f - Mathf.Pow(1f - _modalT, 3f);
            group.alpha = ease;
            if (panel != null)
            {
                float scale = JuiceSettings.ReduceMotion ? 1f : Mathf.Lerp(ModalPopStartScale, 1f, ease);
                panel.localScale = Vector3.one * scale;
            }
        }
        else
        {
            group.alpha = 1f;
            if (panel != null) panel.localScale = Vector3.one;
        }
    }

    private void ReturnToModal(ModalKind returnTo)
    {
        if (returnTo == ModalKind.None) { _activeModal = ModalKind.None; return; }
        RectTransform root = RootFor(returnTo);
        if (root == null || !root.gameObject.activeSelf) { _activeModal = ModalKind.None; return; }
        _activeModal = returnTo;
        _modalT = 1f;
        CanvasGroup group = GroupFor(returnTo);
        if (group != null)
        {
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;
        }
        RectTransform panel = PanelFor(returnTo);
        if (panel != null) panel.localScale = Vector3.one;
    }

    private void HideCurrentModalKeepUnderlying()
    {
        if (_activeModal != ModalKind.None) SetModalVisible(_activeModal, false);
    }

    // =======================================================================
    //  Results modal
    // =======================================================================
    private void BuildResults()
    {
        _resultsRoot = CreateModalRoot("ResultsModal", 600f, 336f, new Vector2(0f, 46f), out _resultsGroup, out _resultsPanel);

        RectTransform ribbon = NewTC(_resultsPanel, "Ribbon", 0f, 22f, 280f, 38f);
        _resultRibbonImage = Ui.AddPanel(ribbon, UiPalette.Gold, false);
        _resultRibbonText = Ui.Text(ribbon, "Text", "RUN COMPLETE", 17f, UiPalette.ButtonTextDark, TextAlignmentOptions.Center, false, true);
        _resultRibbonText.rectTransform.Stretch();
        DisableRaycasts(ribbon.gameObject);

        TextMeshProUGUI scoreLabel = Ui.Text(_resultsPanel, "ScoreLabel", "FINAL SCORE", 10.5f, UiPalette.Muted, TextAlignmentOptions.Center, false, true);
        PlaceTC(scoreLabel.rectTransform, 0f, -28f, 240f, 16f);

        _resultScoreText = Ui.Text(_resultsPanel, "ScoreValue", "0", 68f, UiPalette.Gold, TextAlignmentOptions.Center, true);
        PlaceTC(_resultScoreText.rectTransform, 0f, -42f, 500f, 78f);

        _resultRankText = Ui.Text(_resultsPanel, "Rank", "", 14f, UiPalette.Gold, TextAlignmentOptions.Center, false, true);
        PlaceTC(_resultRankText.rectTransform, 0f, -124f, 520f, 20f);

        string[] labels = { "DISTANCE", "BEST CHAIN", "BEST DRIFT", "TIME" };
        for (int i = 0; i < 4; i++)
        {
            float x = -204f + i * 136f;
            RectTransform box = Ui.Card(_resultsPanel, "Stat_" + labels[i], new Color(1f, 1f, 1f, 0.055f), UiPalette.Border, 1.2f);
            PlaceTC(box, x, -150f, 128f, 64f);
            TextMeshProUGUI label = Ui.Text(box, "Label", labels[i], 9.5f, UiPalette.Muted, TextAlignmentOptions.Center, false, true);
            PlaceTC(label.rectTransform, 0f, -9f, 116f, 14f);
            _resultStatValues[i] = Ui.Text(box, "Value", "0", 24f, UiPalette.Text, TextAlignmentOptions.Center, false, true);
            PlaceTC(_resultStatValues[i].rectTransform, 0f, -28f, 118f, 28f);
        }

        _resultMetaText = Ui.Text(_resultsPanel, "Meta", "", 11.5f, UiPalette.Muted, TextAlignmentOptions.Center, false, false);
        PlaceTC(_resultMetaText.rectTransform, 0f, -222f, 540f, 18f);

        Button garage = Ui.Button(_resultsPanel, "GarageButton", "GARAGE", 220f, 40f, new Color(0.17f, 0.23f, 0.4f, 1f), UiPalette.Text, 14f, OpenShopFromResults, false, true);
        PlaceBC((RectTransform)garage.transform, -116f, 16f, 220f, 40f);

        Button board = Ui.Button(_resultsPanel, "LeaderboardButton", "LEADERBOARD", 220f, 40f, new Color(0.17f, 0.23f, 0.4f, 1f), UiPalette.Text, 14f, OpenLeaderboardFromResults, false, true);
        PlaceBC((RectTransform)board.transform, 116f, 16f, 220f, 40f);

        Button retry = Ui.Button(_resultsRoot, "RetryButton", "RETRY", 236f, 58f, UiPalette.ButtonPrimary, UiPalette.ButtonTextDark, 24f, RestartRun, false, true);
        PlaceBC((RectTransform)retry.transform, 0f, 92f, 236f, 58f);
    }

    private void PresentResults(bool animate)
    {
        if (_resultsSummary == null) return;
        _hudRoot.gameObject.SetActive(false);
        _pauseButton.gameObject.SetActive(false);

        bool fresh = !ReferenceEquals(_resultsPresentedSummary, _resultsSummary);
        if (fresh)
        {
            _resultsPresentedSummary = _resultsSummary;
            FillResultsContent();
            _resultCountShown = animate ? 0f : _resultsSummary.score;
            _resultCountTime = animate ? 0f : ResultCountDuration;
            _lastResultScoreInt = -1;
            UpdateResultScoreText();
            ShowModal(ModalKind.Results);
            if (animate && _resultsSummary.isTop10)
            {
                if (_resultsSummary.isNewBest)
                {
                    Sfx.PlayUnlock();
                    EmitConfetti(40);
                }
                else
                {
                    EmitConfetti(18);
                }
            }
        }
        else if (_resultsRoot != null && !_resultsRoot.gameObject.activeSelf)
        {
            ShowModal(ModalKind.Results);
        }
    }

    private static string FormatRunTime(int totalSeconds)
    {
        int seconds = Mathf.Max(0, totalSeconds);
        int minutes = seconds / 60;
        return minutes.ToString(CultureInfo.InvariantCulture) + ":" + (seconds % 60).ToString("00", CultureInfo.InvariantCulture);
    }

    private void FillResultsContent()
    {
        RunSummary summary = _resultsSummary;
        if (summary == null) return;

        if (summary.isNewBest)
        {
            _resultRibbonText.text = "NEW PERSONAL BEST!";
            _resultRibbonImage.color = UiPalette.Gold;
            _resultRibbonText.color = UiPalette.ButtonTextDark;
        }
        else if (summary.isTop10)
        {
            _resultRibbonText.text = "TOP 10 FINISH";
            _resultRibbonImage.color = UiPalette.Cyan;
            _resultRibbonText.color = UiPalette.Ink;
        }
        else
        {
            _resultRibbonText.text = "RUN COMPLETE";
            _resultRibbonImage.color = UiPalette.Button;
            _resultRibbonText.color = UiPalette.Text;
        }

        _resultScoreText.color = summary.isNewBest ? UiPalette.Gold : UiPalette.Text;
        if (summary.isTop10)
        {
            _resultRankText.text = summary.isNewBest
                ? "RANK #" + summary.rank.ToString(CultureInfo.InvariantCulture) + "  •  NEW RECORD"
                : "RANK #" + summary.rank.ToString(CultureInfo.InvariantCulture) + "  •  ON THE BOARD";
            _resultRankText.color = summary.isNewBest ? UiPalette.Gold : UiPalette.Cyan;
        }
        else
        {
            _resultRankText.text = "OUTSIDE TOP 10  •  KEEP DRIFTING";
            _resultRankText.color = UiPalette.Muted;
        }

        _resultMetaText.text = summary.carName + "  •  " + (summary.continued ? "continued run" : "clean run");
        _resultStatValues[0].text = summary.distanceMeters.ToString("N0", CultureInfo.InvariantCulture) + " m";
        _resultStatValues[1].text = "x" + FormatMultiplier(summary.maxCombo);
        _resultStatValues[2].text = summary.bestDrift.ToString("N0", CultureInfo.InvariantCulture);
        _resultStatValues[3].text = FormatRunTime(summary.durationSeconds);
    }

    private void UpdateResultScoreText()
    {
        if (_resultScoreText == null || _resultsSummary == null) return;
        int shown = _resultCountTime >= ResultCountDuration
            ? _resultsSummary.score
            : Mathf.FloorToInt(_resultCountShown + 0.0001f);
        if (shown == _lastResultScoreInt) return;
        _lastResultScoreInt = shown;
        _resultScoreText.text = shown.ToString("N0", CultureInfo.InvariantCulture);
    }

    private void UpdateResultsCount(float udt)
    {
        if (_resultsSummary == null || _resultsRoot == null || !_resultsRoot.gameObject.activeSelf) return;
        if (_resultCountTime >= ResultCountDuration) return;
        _resultCountTime = Mathf.Min(ResultCountDuration, _resultCountTime + udt);
        float t = Mathf.Clamp01(_resultCountTime / ResultCountDuration);
        float eased = 1f - Mathf.Pow(1f - t, 3f);
        _resultCountShown = _resultsSummary.score * eased;
        UpdateResultScoreText();
        if (_resultCountTime >= ResultCountDuration)
        {
            _resultCountShown = _resultsSummary.score;
            UpdateResultScoreText();
            if (!JuiceSettings.ReduceMotion && _resultsSummary.isTop10) EmitConfetti(_resultsSummary.isNewBest ? 16 : 8);
        }
    }

    private void OpenShopFromResults()
    {
        Sfx.PlayClick();
        OpenShop();
    }

    private void OpenLeaderboardFromResults()
    {
        Sfx.PlayClick();
        OpenLeaderboard(ModalKind.Results);
    }

    // =======================================================================
    //  Pause modal
    // =======================================================================
    private void BuildPause()
    {
        _pauseRoot = CreateModalRoot("PauseModal", 460f, 338f, Vector2.zero, out _pauseGroup, out _pausePanel);

        TextMeshProUGUI title = Ui.Text(_pausePanel, "Title", "PAUSED", 30f, UiPalette.Text, TextAlignmentOptions.Center, false, true);
        PlaceTC(title.rectTransform, 0f, -22f, 360f, 40f);

        _pauseSummaryText = Ui.Text(_pausePanel, "Summary", "", 13f, UiPalette.Gold, TextAlignmentOptions.Center, false, true);
        PlaceTC(_pauseSummaryText.rectTransform, 0f, -70f, 420f, 22f);

        Button resume = Ui.Button(_pausePanel, "ResumeButton", "RESUME", 280f, 46f, UiPalette.ButtonPrimary, UiPalette.ButtonTextDark, 17f, ResumeGame, false, true);
        PlaceTC((RectTransform)resume.transform, 0f, -108f, 280f, 46f);

        Button settings = Ui.Button(_pausePanel, "SettingsButton", "SETTINGS", 280f, 44f, new Color(0.17f, 0.23f, 0.4f, 1f), UiPalette.Text, 15f, OpenSettingsFromPause, false, true);
        PlaceTC((RectTransform)settings.transform, 0f, -166f, 280f, 44f);

        Button restart = Ui.Button(_pausePanel, "RestartButton", "RESTART RUN", 280f, 44f, UiPalette.ButtonDanger, UiPalette.Text, 15f, RestartRun, false, true);
        PlaceTC((RectTransform)restart.transform, 0f, -222f, 280f, 44f);

        TextMeshProUGUI hint = Ui.Text(_pausePanel, "Hint", "Score is safe while paused  •  ESC to resume", 10.5f, UiPalette.Muted, TextAlignmentOptions.Center, false, false);
        PlaceTC(hint.rectTransform, 0f, -288f, 400f, 18f);
    }

    private void OpenSettingsFromPause()
    {
        Sfx.PlayClick();
        OpenSettings(ModalKind.Pause);
    }

    private void RestartRun()
    {
        if (IsPaused)
        {
            IsPaused = false;
            AudioListener.pause = false;
            JuiceRuntime.CancelHitStop(false);
            Time.timeScale = 1f;
        }
        HideModal();
        if (GameManager.instance != null) GameManager.instance.RestartGame(false);
    }

    // =======================================================================
    //  Settings modal
    // =======================================================================
    private void BuildSettings()
    {
        _settingsRoot = CreateModalRoot("SettingsModal", 500f, 444f, Vector2.zero, out _settingsGroup, out _settingsPanel);

        TextMeshProUGUI title = Ui.Text(_settingsPanel, "Title", "SETTINGS", 26f, UiPalette.Text, TextAlignmentOptions.Center, false, true);
        PlaceTC(title.rectTransform, 0f, -14f, 360f, 34f);

        TextMeshProUGUI shakeLabel = Ui.Text(_settingsPanel, "ShakeLabel", "CAMERA SHAKE", 13f, UiPalette.Text, TextAlignmentOptions.Left, false, true);
        PlaceTL(shakeLabel.rectTransform, 36f, -60f, 220f, 18f);

        _settingsShakeValueText = Ui.Text(_settingsPanel, "ShakeValue", "100%", 14f, UiPalette.Gold, TextAlignmentOptions.Right, false, true);
        PlaceTR(_settingsShakeValueText.rectTransform, -36f, -60f, 110f, 18f);

        _settingsShakeSlider = Ui.Slider(_settingsPanel, "ShakeSlider", JuiceSettings.ShakeScale, HandleShakeSliderChanged);
        PlaceTL((RectTransform)_settingsShakeSlider.transform, 36f, -82f, 428f, 28f);

        AddSettingRow("Reduce Motion", "Turns off shake, flashes and big animations", 0, () => JuiceSettings.ReduceMotion, v => JuiceSettings.ReduceMotion = v);
        AddSettingRow("Hit Stop", "Short freeze frames on impacts", 1, () => JuiceSettings.HitStopEnabled, v => JuiceSettings.HitStopEnabled = v);
        AddSettingRow("Screen Flashes", "Damage and refuel screen pulses", 2, () => JuiceSettings.Flashes, v => JuiceSettings.Flashes = v);
        AddSettingRow("Haptics", "Vibration feedback on phones", 3, () => JuiceSettings.Haptics, v => JuiceSettings.Haptics = v);
        AddSettingRow("Sound", "UI and feedback sound cues", 4, () => JuiceSettings.SoundEnabled, v => JuiceSettings.SoundEnabled = v);

        Button done = Ui.Button(_settingsPanel, "DoneButton", "DONE", 200f, 44f, UiPalette.ButtonPrimary, UiPalette.ButtonTextDark, 16f, CloseSettings, false, true);
        PlaceBC((RectTransform)done.transform, 0f, 16f, 200f, 44f);
    }

    private void AddSettingRow(string title, string description, int index, Func<bool> getter, Action<bool> setter)
    {
        RectTransform row = Ui.Rect("Row_" + title, _settingsPanel);
        PlaceTL(row, 36f, -118f - index * 46f, 428f, 42f);
        Ui.AddPanel(row, new Color(1f, 1f, 1f, 0.055f), false, true);

        TextMeshProUGUI label = Ui.Text(row, "Label", title, 12.5f, UiPalette.Text, TextAlignmentOptions.Left, false, true);
        PlaceTL(label.rectTransform, 14f, -5f, 300f, 17f);

        TextMeshProUGUI desc = Ui.Text(row, "Desc", description, 9.5f, UiPalette.Muted, TextAlignmentOptions.Left, false, false);
        PlaceTL(desc.rectTransform, 14f, -23f, 326f, 14f);

        Button toggle = Ui.Button(row, "Toggle", "ON", 68f, 30f, UiPalette.ButtonGood, UiPalette.Text, 12f, null, false, true);
        PlaceTR((RectTransform)toggle.transform, -10f, -6f, 68f, 30f);
        toggle.onClick.AddListener(() =>
        {
            Sfx.PlayClick();
            setter(!getter());
            RefreshSettings();
        });

        _settingsRefreshers.Add(() =>
        {
            bool on = getter();
            Ui.SetButtonLabel(toggle, on ? "ON" : "OFF");
            Ui.SetButtonBg(toggle, on ? UiPalette.ButtonGood : UiPalette.ButtonMuted);
            TextMeshProUGUI toggleLabel = toggle.GetComponentInChildren<TextMeshProUGUI>();
            if (toggleLabel != null) toggleLabel.color = on ? UiPalette.Text : UiPalette.Muted;
        });
    }

    private void HandleShakeSliderChanged(float value)
    {
        JuiceSettings.ShakeScale = Mathf.Clamp01(value);
        RefreshSettings();
    }

    private void RefreshSettings()
    {
        bool reduced = JuiceSettings.ReduceMotion;
        if (_settingsShakeSlider != null)
        {
            _settingsShakeSlider.SetValueWithoutNotify(JuiceSettings.ShakeScale);
            _settingsShakeSlider.interactable = !reduced;
        }
        if (_settingsShakeValueText != null)
        {
            if (reduced)
            {
                _settingsShakeValueText.text = "MUTED";
                _settingsShakeValueText.color = UiPalette.Muted;
            }
            else
            {
                _settingsShakeValueText.text = Mathf.RoundToInt(JuiceSettings.ShakeScale * 100f).ToString(CultureInfo.InvariantCulture) + "%";
                _settingsShakeValueText.color = UiPalette.Gold;
            }
        }
        for (int i = 0; i < _settingsRefreshers.Count; i++) _settingsRefreshers[i]?.Invoke();
    }

    private void OpenSettings(ModalKind returnTo)
    {
        _settingsReturn = returnTo;
        RefreshSettings();
        ShowModal(ModalKind.Settings);
    }

    private void CloseSettings()
    {
        JuiceSettings.Save();
        Sfx.PlayBack();
        HideCurrentModalKeepUnderlying();
        ModalKind ret = _settingsReturn;
        _settingsReturn = ModalKind.None;
        ReturnToModal(ret);
    }

    // =======================================================================
    //  How-to modal
    // =======================================================================
    private void BuildHowTo()
    {
        _howToRoot = CreateModalRoot("HowToModal", 540f, 456f, Vector2.zero, out _howToGroup, out _howToPanel);

        TextMeshProUGUI title = Ui.Text(_howToPanel, "Title", "HOW TO PLAY", 26f, UiPalette.Text, TextAlignmentOptions.Center, false, true);
        PlaceTC(title.rectTransform, 0f, -14f, 360f, 34f);

        string[] titles =
        {
            "STEER",
            "DRIFT",
            "BANK & CHAIN",
            "FUEL",
            "HAZARDS",
            "NEAR MISS"
        };
        string[] descriptions =
        {
            "Hold and drag the steering wheel at the bottom of the screen.",
            "Flick the wheel at speed and hold the slide to charge drift points.",
            "Straighten out and wait for the gold bar to bank. Chain drifts within 3 seconds to climb to x4.",
            "Grab fuel canisters before the tank empties. Refuels award +100 and protect your chain.",
            "Hitting an obstacle costs 20% RPM and your pending drift. Wrecking ends the run.",
            "Squeeze past road blockers at speed for near-miss bonus points."
        };
        Color[] badgeColors =
        {
            UiPalette.Cyan, UiPalette.Gold, UiPalette.Amber,
            UiPalette.Green, UiPalette.Red, new Color(0.68f, 0.48f, 1f, 1f)
        };

        for (int i = 0; i < titles.Length; i++)
        {
            RectTransform row = Ui.Rect("Row_" + i, _howToPanel);
            PlaceTL(row, 24f, -56f - i * 54f, 492f, 50f);
            Ui.AddPanel(row, new Color(1f, 1f, 1f, 0.05f), false, true);

            RectTransform badge = Anchor(row, "Badge", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(28f, 28f));
            Ui.AddImage(badge, UiSprites.Circle, badgeColors[i], false);
            TextMeshProUGUI num = Ui.Text(badge, "Num", (i + 1).ToString(CultureInfo.InvariantCulture), 15f, UiPalette.Ink, TextAlignmentOptions.Center, true);
            num.rectTransform.Stretch();

            TextMeshProUGUI rowTitle = Ui.Text(row, "Title", titles[i], 12.5f, UiPalette.Text, TextAlignmentOptions.TopLeft, false, true);
            PlaceTL(rowTitle.rectTransform, 48f, -4f, 420f, 16f);

            TextMeshProUGUI rowDesc = Ui.Text(row, "Desc", descriptions[i], 10f, UiPalette.Muted, TextAlignmentOptions.TopLeft, false, false, true);
            PlaceTL(rowDesc.rectTransform, 48f, -20f, 432f, 28f);
        }

        Button done = Ui.Button(_howToPanel, "DoneButton", "GOT IT", 190f, 40f, UiPalette.ButtonPrimary, UiPalette.ButtonTextDark, 15f, CloseHowTo, false, true);
        PlaceBC((RectTransform)done.transform, 0f, 14f, 190f, 40f);
    }

    private void CloseHowTo()
    {
        Sfx.PlayBack();
        HideModal();
    }

    // =======================================================================
    //  Leaderboard modal
    // =======================================================================
    private void BuildLeaderboard()
    {
        _lbRoot = CreateModalRoot("LeaderboardModal", 600f, 470f, Vector2.zero, out _lbGroup, out _lbPanel);

        TextMeshProUGUI title = Ui.Text(_lbPanel, "Title", "LEADERBOARD", 26f, UiPalette.Text, TextAlignmentOptions.Center, false, true);
        PlaceTC(title.rectTransform, 0f, -14f, 420f, 34f);

        string[] summaries = { "BEST SCORE", "BEST DISTANCE", "TOTAL RUNS" };
        for (int i = 0; i < 3; i++)
        {
            float x = -182f + i * 182f;
            RectTransform box = Ui.Rect("Summary_" + summaries[i], _lbPanel);
            PlaceTC(box, x, -52f, 170f, 48f);
            Ui.AddPanel(box, new Color(1f, 1f, 1f, 0.055f), false, true);
            TextMeshProUGUI label = Ui.Text(box, "Label", summaries[i], 9f, UiPalette.Muted, TextAlignmentOptions.Center, false, true);
            PlaceTC(label.rectTransform, 0f, -5f, 156f, 12f);
            TextMeshProUGUI value = Ui.Text(box, "Value", "0", 18f, UiPalette.Text, TextAlignmentOptions.Center, false, true);
            PlaceTC(value.rectTransform, 0f, -19f, 156f, 24f);
            if (i == 0) _lbSummaryScore = value;
            else if (i == 1) _lbSummaryDist = value;
            else _lbSummaryRuns = value;
        }

        TextMeshProUGUI hdrRank = Ui.Text(_lbPanel, "HdrRank", "#", 10f, UiPalette.Muted, TextAlignmentOptions.Center, false, true);
        PlaceTL(hdrRank.rectTransform, 22f, -110f, 34f, 16f);
        TextMeshProUGUI hdrCar = Ui.Text(_lbPanel, "HdrCar", "CAR", 10f, UiPalette.Muted, TextAlignmentOptions.Left, false, true);
        PlaceTL(hdrCar.rectTransform, 66f, -110f, 180f, 16f);
        TextMeshProUGUI hdrDist = Ui.Text(_lbPanel, "HdrDist", "DISTANCE", 10f, UiPalette.Muted, TextAlignmentOptions.Right, false, true);
        PlaceTR(hdrDist.rectTransform, -130f, -110f, 90f, 16f);
        TextMeshProUGUI hdrScore = Ui.Text(_lbPanel, "HdrScore", "SCORE", 10f, UiPalette.Muted, TextAlignmentOptions.Right, false, true);
        PlaceTR(hdrScore.rectTransform, -20f, -110f, 100f, 16f);

        for (int i = 0; i < LeaderboardSystem.MaxEntries; i++)
        {
            RectTransform row = NewTC(_lbPanel, "Row_" + i, 0f, -130f - i * 27f, 560f, 25f);
            _lbRowBgs[i] = Ui.AddImage(row, UiSprites.RoundedSmall, new Color(1f, 1f, 1f, 0.045f), false, Image.Type.Sliced);
            _lbRowRoots[i] = row;

            _lbRowRanks[i] = Ui.Text(row, "Rank", "#1", 14f, UiPalette.Text, TextAlignmentOptions.Center, true);
            PlaceTL(_lbRowRanks[i].rectTransform, 4f, -3.5f, 34f, 18f);

            _lbRowNames[i] = Ui.Text(row, "Name", "", 12.5f, UiPalette.Text, TextAlignmentOptions.Left, false, true);
            PlaceTL(_lbRowNames[i].rectTransform, 46f, -4f, 200f, 18f);

            _lbRowDist[i] = Ui.Text(row, "Dist", "", 11.5f, UiPalette.Muted, TextAlignmentOptions.Right, false, false);
            PlaceTR(_lbRowDist[i].rectTransform, -120f, -4f, 96f, 18f);

            _lbRowScores[i] = Ui.Text(row, "Score", "", 15f, UiPalette.Text, TextAlignmentOptions.Right, true);
            PlaceTR(_lbRowScores[i].rectTransform, -10f, -3f, 104f, 18f);
        }

        _lbEmptyLabel = Ui.Text(_lbPanel, "Empty", "No runs yet.\nHit PLAY and set the first record!", 15f, UiPalette.Muted, TextAlignmentOptions.Center, false, true, true);
        PlaceTC(_lbEmptyLabel.rectTransform, 0f, -228f, 520f, 64f);

        _lbBackButton = Ui.Button(_lbPanel, "BackButton", "CLOSE", 210f, 40f, UiPalette.ButtonPrimary, UiPalette.ButtonTextDark, 14f, CloseLeaderboard, false, true);
        PlaceBC((RectTransform)_lbBackButton.transform, 0f, 14f, 210f, 40f);
    }

    private void RefreshLeaderboard()
    {
        LeaderboardSummary summary = LeaderboardSystem.GetSummary();
        List<RunRecord> top = LeaderboardSystem.GetTop();

        if (_lbSummaryScore != null) _lbSummaryScore.text = summary.bestScore.ToString("N0", CultureInfo.InvariantCulture);
        if (_lbSummaryDist != null) _lbSummaryDist.text = summary.bestDistance.ToString("N0", CultureInfo.InvariantCulture) + " m";
        if (_lbSummaryRuns != null) _lbSummaryRuns.text = summary.totalRuns.ToString("N0", CultureInfo.InvariantCulture);

        bool fromResults = _leaderboardReturn == ModalKind.Results && _resultsSummary != null && _resultsSummary.isTop10;
        int highlight = fromResults ? _resultsSummary.entryIndex : -1;
        Color secondPlace = new Color(0.8f, 0.88f, 1f, 1f);
        Color thirdPlace = new Color(1f, 0.62f, 0.35f, 1f);

        for (int i = 0; i < LeaderboardSystem.MaxEntries; i++)
        {
            bool has = i < top.Count && top[i] != null;
            if (_lbRowRoots[i] != null) _lbRowRoots[i].gameObject.SetActive(has);
            if (!has) continue;

            RunRecord record = top[i];
            bool highlighted = i == highlight;
            _lbRowBgs[i].color = highlighted
                ? new Color(1f, 0.82f, 0.25f, 0.2f)
                : (i % 2 == 0 ? new Color(1f, 1f, 1f, 0.06f) : new Color(1f, 1f, 1f, 0.025f));

            _lbRowRanks[i].text = "#" + (i + 1).ToString(CultureInfo.InvariantCulture);
            Color rankColor = i == 0 ? UiPalette.Gold : (i == 1 ? secondPlace : (i == 2 ? thirdPlace : UiPalette.Muted));
            _lbRowRanks[i].color = rankColor;

            _lbRowNames[i].text = string.IsNullOrEmpty(record.carName) ? CarCatalog.Name(record.carIndex) : record.carName;
            _lbRowNames[i].color = highlighted ? UiPalette.Gold : UiPalette.Text;

            _lbRowDist[i].text = record.distanceMeters.ToString("N0", CultureInfo.InvariantCulture) + " m";
            _lbRowDist[i].color = highlighted ? UiPalette.Text : UiPalette.Muted;

            _lbRowScores[i].text = record.score.ToString("N0", CultureInfo.InvariantCulture);
            _lbRowScores[i].color = highlighted ? UiPalette.Gold : UiPalette.Text;
        }

        if (_lbEmptyLabel != null) _lbEmptyLabel.gameObject.SetActive(top.Count == 0);
        if (_lbBackButton != null)
        {
            Ui.SetButtonLabel(_lbBackButton, _leaderboardReturn == ModalKind.Results ? "BACK TO RESULTS" : "CLOSE");
        }
    }

    private void OpenLeaderboard(ModalKind returnTo)
    {
        _leaderboardReturn = returnTo;
        RefreshLeaderboard();
        ShowModal(ModalKind.Leaderboard);
    }

    private void CloseLeaderboard()
    {
        Sfx.PlayBack();
        HideCurrentModalKeepUnderlying();
        ModalKind ret = _leaderboardReturn;
        _leaderboardReturn = ModalKind.None;
        ReturnToModal(ret);
        if (GameManager.gameState == GameState.Menu) RefreshBestChip();
    }

    // =======================================================================
    //  Garage / shop modal
    // =======================================================================
    private void BuildShop()
    {
        _shopRoot = CreateModalRoot("ShopModal", 640f, 478f, Vector2.zero, out _shopGroup, out _shopPanel);

        TextMeshProUGUI title = Ui.Text(_shopPanel, "Title", "GARAGE", 24f, UiPalette.Text, TextAlignmentOptions.Left, false, true);
        PlaceTL(title.rectTransform, 22f, -16f, 200f, 32f);

        RectTransform moneyChip = NewTR(_shopPanel, "MoneyChip", -56f, -17f, 142f, 32f);
        Ui.AddPanel(moneyChip, new Color(0f, 0f, 0f, 0.28f), false, true);
        RectTransform coin = Anchor(moneyChip, "Coin", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(16f, 16f));
        Ui.AddImage(coin, UiSprites.Circle, UiPalette.Gold, false);
        RectTransform coinInner = Anchor(coin, "Inner", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f));
        Ui.AddImage(coinInner, UiSprites.Circle, UiPalette.ButtonTextDark, false);
        _shopMoneyDigits = Ui.Text(moneyChip, "Digits", "0", 18f, UiPalette.Gold, TextAlignmentOptions.Right, true);
        PlaceTL(_shopMoneyDigits.rectTransform, 30f, -5f, 102f, 22f);
        DisableRaycasts(moneyChip.gameObject);

        Button close = Ui.Button(_shopPanel, "CloseButton", "X", 32f, 32f, UiPalette.ButtonMuted, UiPalette.Text, 15f, CloseShop, false, true);
        PlaceTR((RectTransform)close.transform, -16f, -17f, 32f, 32f);

        // --- Car list (left column) ----------------------------------------
        int count = Mathf.Max(1, CarCatalog.KnownCount);
        _shopRows = new ShopRow[count];
        for (int i = 0; i < count; i++)
        {
            RectTransform row = NewTL(_shopPanel, "CarRow_" + i, 20f, -62f - i * 68f, 214f, 62f);
            Image bg = Ui.AddPanel(row, new Color(1f, 1f, 1f, 0.055f), true, false);

            Button button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.transition = Selectable.Transition.None;
            Navigation nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            int captured = i;
            button.onClick.AddListener(() => SelectShopIndex(captured));
            row.gameObject.AddComponent<UiPressFx>();

            RectTransform spriteRt = Anchor(row, "Sprite", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(68f, 46f));
            Image sprite = Ui.AddImage(spriteRt, null, Color.white, false, Image.Type.Simple);
            sprite.preserveAspect = true;

            TextMeshProUGUI name = Ui.Text(row, "Name", CarCatalog.Name(i), 12.5f, UiPalette.Text, TextAlignmentOptions.Left, false, true);
            PlaceTL(name.rectTransform, 80f, -11f, 128f, 18f);

            TextMeshProUGUI status = Ui.Text(row, "Status", "", 9.5f, UiPalette.Muted, TextAlignmentOptions.Left, false, true);
            PlaceTL(status.rectTransform, 80f, -32f, 128f, 15f);

            _shopRows[i] = new ShopRow
            {
                root = row,
                bg = bg,
                sprite = sprite,
                name = name,
                status = status,
                button = button
            };
        }

        // --- Preview & details (right column) ------------------------------
        RectTransform previewBox = Ui.Card(_shopPanel, "PreviewBox", new Color(0f, 0f, 0f, 0.22f), UiPalette.Border, 1.2f);
        PlaceTL(previewBox, 246f, -62f, 374f, 150f);
        RectTransform previewRt = Anchor(previewBox, "Preview", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(326f, 130f));
        _shopPreviewImage = Ui.AddImage(previewRt, null, Color.white, false, Image.Type.Simple);
        _shopPreviewImage.preserveAspect = true;
        DisableRaycasts(previewBox.gameObject);

        _shopNameText = Ui.Text(_shopPanel, "CarName", "", 20f, UiPalette.Text, TextAlignmentOptions.Left, false, true);
        PlaceTL(_shopNameText.rectTransform, 248f, -218f, 252f, 28f);

        RectTransform stateBg = NewTR(_shopPanel, "StateBadge", -20f, -221f, 98f, 24f);
        _shopStateBg = Ui.AddPanel(stateBg, UiPalette.ButtonMuted, false, true);
        _shopStateText = Ui.Text(stateBg, "Text", "LOCKED", 10.5f, UiPalette.Muted, TextAlignmentOptions.Center, false, true);
        _shopStateText.rectTransform.Stretch();
        DisableRaycasts(stateBg.gameObject);

        _shopTaglineText = Ui.Text(_shopPanel, "Tagline", "", 11.5f, UiPalette.Muted, TextAlignmentOptions.TopLeft, false, false, true);
        PlaceTL(_shopTaglineText.rectTransform, 248f, -250f, 356f, 36f);

        string[] statLabels = { "TOP SPEED", "ACCELERATION", "HANDLING", "FUEL ECO" };
        Color[] barColors = { UiPalette.Gold, UiPalette.Cyan, UiPalette.Amber, UiPalette.Green };
        for (int i = 0; i < ShopStatCount; i++)
        {
            float top = -290f - i * 30f;
            TextMeshProUGUI statLabel = Ui.Text(_shopPanel, "StatLabel_" + i, statLabels[i], 10.5f, UiPalette.Muted, TextAlignmentOptions.Left, false, true);
            PlaceTL(statLabel.rectTransform, 248f, top, 96f, 16f);

            RectTransform track = NewTL(_shopPanel, "StatTrack_" + i, 348f, top - 4f, 158f, 8f);
            Ui.AddPanel(track, new Color(1f, 1f, 1f, 0.1f), false, true);
            _shopStatFills[i] = SetupBarFill(track, "Fill", barColors[i]);

            _shopStatValues[i] = Ui.Text(_shopPanel, "StatValue_" + i, "-", 11.5f, UiPalette.Text, TextAlignmentOptions.Right, false, true);
            PlaceTR(_shopStatValues[i].rectTransform, -22f, top, 84f, 16f);
        }

        _shopActionButton = Ui.Button(_shopPanel, "ActionButton", "SELECT", 374f, 46f, UiPalette.ButtonPrimary, UiPalette.ButtonTextDark, 16f, HandleShopActionClick, false, true);
        PlaceBC((RectTransform)_shopActionButton.transform, 113f, 18f, 374f, 46f);
        _shopActionLabel = _shopActionButton.GetComponentInChildren<TextMeshProUGUI>();
    }

    private void OpenShop()
    {
        if (GameManager.gameState != GameState.Menu && GameManager.gameState != GameState.Finish) return;
        if (_shopRoot == null) return;

        if (_activeModal == ModalKind.Results) _shopReturn = ModalKind.Results;
        else if (GameManager.gameState == GameState.Finish && _resultsRoot != null && _resultsRoot.gameObject.activeSelf) _shopReturn = ModalKind.Results;
        else _shopReturn = ModalKind.None;

        int count = _shopRows != null ? _shopRows.Length : 0;
        _shopSelectedIndex = count > 0 ? Mathf.Clamp(GameManager.selectedCarIndex, 0, count - 1) : 0;
        _shopDenyIndex = -1;
        for (int i = 0; i < _shopStatCurrent.Length; i++) _shopStatCurrent[i] = 0f;

        RefreshShopSelection();
        ShowModal(ModalKind.Shop);
    }

    private void CloseShop()
    {
        Sfx.PlayBack();
        HideCurrentModalKeepUnderlying();
        ModalKind ret = _shopReturn;
        _shopReturn = ModalKind.None;
        ReturnToModal(ret);
        if (GameManager.gameState == GameState.Menu) RefreshBestChip();
    }

    private void SelectShopIndex(int index)
    {
        if (_shopRows == null || index < 0 || index >= _shopRows.Length) return;
        if (GameManager.instance == null || GameManager.instance.GetCarData(index) == null) return;
        if (index != _shopSelectedIndex)
        {
            _shopSelectedIndex = index;
            _shopDenyIndex = -1;
            for (int i = 0; i < _shopStatCurrent.Length; i++) _shopStatCurrent[i] = 0f;
        }
        Sfx.PlayClick();
        RefreshShopSelection();
    }

    private void RefreshShopSelection()
    {
        if (_shopRows == null) return;
        int selected = GameManager.selectedCarIndex;
        Color rowIdle = new Color(1f, 1f, 1f, 0.055f);
        Color rowPreview = new Color(1f, 0.82f, 0.25f, 0.22f);

        for (int i = 0; i < _shopRows.Length; i++)
        {
            ShopRow row = _shopRows[i];
            CarData data = GameManager.instance != null ? GameManager.instance.GetCarData(i) : null;
            bool exists = data != null;
            if (row.root != null) row.root.gameObject.SetActive(exists);
            if (row.button != null) row.button.interactable = exists;
            if (!exists) continue;

            bool owned = data.IsUnlock;
            bool isSelected = i == selected;
            row.bg.color = i == _shopSelectedIndex ? rowPreview : rowIdle;
            row.sprite.sprite = data.CarSprite;
            row.name.text = CarCatalog.Name(i);

            if (isSelected)
            {
                row.status.text = "SELECTED";
                row.status.color = UiPalette.Gold;
                row.sprite.color = Color.white;
            }
            else if (owned)
            {
                row.status.text = "OWNED";
                row.status.color = UiPalette.Cyan;
                row.sprite.color = new Color(1f, 1f, 1f, 0.88f);
            }
            else
            {
                row.status.text = "LOCKED  •  " + data.PriceCoin.ToString(CultureInfo.InvariantCulture) + " COINS";
                row.status.color = UiPalette.Muted;
                row.sprite.color = new Color(0.62f, 0.66f, 0.74f, 0.9f);
            }
        }

        RefreshShopDetail();
        RefreshShopAction();
        RefreshShopMoney();
    }

    private void RefreshShopDetail()
    {
        CarData data = GameManager.instance != null ? GameManager.instance.GetCarData(_shopSelectedIndex) : null;

        if (_shopPreviewImage != null)
        {
            _shopPreviewImage.sprite = data != null ? data.CarSprite : null;
            _shopPreviewImage.enabled = _shopPreviewImage.sprite != null;
        }
        if (_shopNameText != null) _shopNameText.text = data != null ? CarCatalog.Name(_shopSelectedIndex) : "UNAVAILABLE";
        if (_shopTaglineText != null) _shopTaglineText.text = data != null ? CarCatalog.Tagline(_shopSelectedIndex) : "";

        if (data == null)
        {
            for (int i = 0; i < ShopStatCount; i++)
            {
                _shopStatTarget[i] = 0f;
                if (_shopStatValues[i] != null) _shopStatValues[i].text = "-";
            }
            RefreshShopStateBadge(false, false);
            return;
        }

        CarStatInfo[] stats = CarCatalog.BuildStats(data);
        for (int i = 0; i < ShopStatCount && i < stats.Length; i++)
        {
            _shopStatTarget[i] = stats[i].normalized;
            if (_shopStatValues[i] != null) _shopStatValues[i].text = stats[i].displayValue;
        }
        RefreshShopStateBadge(data.IsUnlock, _shopSelectedIndex == GameManager.selectedCarIndex);
    }

    private void RefreshShopStateBadge(bool owned, bool selected)
    {
        if (_shopStateBg == null || _shopStateText == null) return;
        if (selected)
        {
            _shopStateBg.color = UiPalette.ButtonPrimary;
            _shopStateText.text = "SELECTED";
            _shopStateText.color = UiPalette.ButtonTextDark;
        }
        else if (owned)
        {
            _shopStateBg.color = new Color(0.18f, 0.46f, 0.62f, 1f);
            _shopStateText.text = "OWNED";
            _shopStateText.color = UiPalette.Text;
        }
        else
        {
            _shopStateBg.color = UiPalette.ButtonMuted;
            _shopStateText.text = "LOCKED";
            _shopStateText.color = UiPalette.Muted;
        }
    }

    private void RefreshShopMoney()
    {
        if (_shopMoneyDigits != null) _shopMoneyDigits.text = GameManager.money.ToString("N0", CultureInfo.InvariantCulture);
    }

    private void SetShopAction(string label, Color bg, Color text, bool interactable)
    {
        if (_shopActionButton == null) return;
        _shopActionButton.interactable = interactable;
        Ui.SetButtonBg(_shopActionButton, bg);
        Ui.SetButtonLabel(_shopActionButton, label);
        if (_shopActionLabel != null) _shopActionLabel.color = text;
    }

    private void RefreshShopAction()
    {
        if (_shopActionButton == null) return;
        CarData data = GameManager.instance != null ? GameManager.instance.GetCarData(_shopSelectedIndex) : null;
        if (data == null)
        {
            SetShopAction("UNAVAILABLE", UiPalette.ButtonMuted, UiPalette.Muted, false);
            return;
        }

        if (_shopSelectedIndex == GameManager.selectedCarIndex)
        {
            SetShopAction("SELECTED", UiPalette.ButtonPrimary, UiPalette.ButtonTextDark, true);
            return;
        }

        if (data.IsUnlock)
        {
            SetShopAction("SELECT", UiPalette.ButtonGood, UiPalette.Text, true);
            return;
        }

        int price = data.PriceCoin;
        if (GameManager.money >= price)
        {
            SetShopAction("BUY  •  " + price.ToString(CultureInfo.InvariantCulture) + " COINS",
                UiPalette.ButtonPrimary, UiPalette.ButtonTextDark, true);
        }
        else
        {
            bool denied = _shopDenyIndex == _shopSelectedIndex;
            SetShopAction(denied ? "NOT ENOUGH COINS" : "NEED " + price.ToString(CultureInfo.InvariantCulture) + " COINS",
                UiPalette.ButtonMuted, denied ? UiPalette.Red : UiPalette.Muted, false);
        }
    }

    private void UpdateShopBars(float udt)
    {
        if (_shopStatFills == null) return;
        float t = 1f - Mathf.Exp(-ShopBarLerpRate * Mathf.Min(udt, 0.05f));
        for (int i = 0; i < _shopStatFills.Length; i++)
        {
            _shopStatCurrent[i] = Mathf.Lerp(_shopStatCurrent[i], _shopStatTarget[i], t);
            if (Mathf.Abs(_shopStatCurrent[i] - _shopStatTarget[i]) < 0.002f) _shopStatCurrent[i] = _shopStatTarget[i];
            SetBarFill(_shopStatFills[i], _shopStatCurrent[i]);
        }
    }

    private void HandleShopActionClick()
    {
        if (GameManager.instance == null) return;
        CarData data = GameManager.instance.GetCarData(_shopSelectedIndex);
        if (data == null) return;
        if (_shopSelectedIndex == GameManager.selectedCarIndex) return;

        if (data.IsUnlock)
        {
            Sfx.PlaySelect();
            if (MenuManager.instance != null) MenuManager.instance.SelectCar(_shopSelectedIndex);
            else GameManager.instance.SetSelectCarIndex(_shopSelectedIndex);
            RefreshShopSelection();
            return;
        }

        int price = data.PriceCoin;
        if (GameManager.money < price)
        {
            _shopDenyIndex = _shopSelectedIndex;
            Sfx.PlayDeny();
            RefreshShopAction();
            return;
        }

        bool bought = MenuManager.instance != null
            ? MenuManager.instance.BuyCar(_shopSelectedIndex)
            : GameManager.instance.BuyCar(_shopSelectedIndex);

        if (bought)
        {
            _shopDenyIndex = -1;
            Sfx.PlayUnlock();
            ShowUnlockBanner(CarCatalog.Name(_shopSelectedIndex));
            EmitConfetti(36);
            RefreshShopSelection();
        }
        else
        {
            _shopDenyIndex = _shopSelectedIndex;
            Sfx.PlayDeny();
            RefreshShopAction();
        }
    }
}
