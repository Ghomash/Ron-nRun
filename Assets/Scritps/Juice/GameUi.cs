using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Runtime-built portrait overlay UI (sorting order 1500) designed for a
/// 720x1280 logical canvas matched to screen width. Contains the gameplay HUD,
/// menu overlay, results (with coin reward + rewarded-ad double), pause,
/// settings, how-to, leaderboard, garage/shop (reusing the original shop detail
/// clips), missions and daily reward. Works with unscaled time so it stays
/// responsive during pause and hit-stop.
/// </summary>
public class GameUi : MonoBehaviour, IGameStateController
{
    public static GameUi instance { get; private set; }
    public static bool IsPaused { get; private set; }

    private enum ModalKind { None, Results, Pause, HowTo, Leaderboard, Settings, Shop, Missions, Daily }

    // --- Layout constants (portrait reference 720x1280, match width) --------
    private const int CanvasSortingOrder = 1500;
    private const float CanvasWidth = 720f;
    private const float CanvasHeight = 1280f;
    private const float ModalPopTime = 0.22f;
    private const float ModalPopStartScale = 0.88f;

    // --- HUD tuning --------------------------------------------------------
    private const float GoBannerDuration = 0.85f;
    private const float GoBannerDelay = 0.4f;
    private const float HintDuration = 5.5f;
    private const float HintFadeTime = 0.8f;
    private const float ScoreLerpRate = 12f;
    private const float PunchDecayRate = 7f;
    private const float PopupLife = 0.95f;
    private const float PopupMinLife = 1.1f;
    private const float PopupRise = 92f;
    private const int PopupPoolSize = 20;
    private const int PopupSparkCount = 8;
    private const int MaxFlashesPerSecond = 3;
    private const float FlashWindow = 1f;
    private const float LowFuelThreshold = 0.22f;
    private const float LowFuelEnterThreshold = 0.28f;
    private const float DamageFadeRate = 3.2f;
    private const float BoostFadeRate = 2.4f;
    private const float ResultCountDuration = 0.9f;

    // --- Phase / nitro / edge-drift presentation ---------------------------
    private const float PhaseBannerEnter = 0.22f;
    private const float PhaseBannerHold = 1.55f;
    private const float PhaseBannerExit = 0.35f;
    private const float PhaseBannerY = -232f;
    private const float PhaseBannerWidth = 560f;
    private const float PhaseBannerHeight = 104f;
    private const int NitroLineCount = 20;
    private const float NitroLineFadeIn = 5f;
    private const float NitroLineFadeOut = 3.5f;

    // --- Confetti tuning ---------------------------------------------------
    private const int ConfettiPoolSize = 64;
    private const float ConfettiGravity = 480f;
    private const float ConfettiDrag = 0.9f;

    // --- Unlock banner tuning ----------------------------------------------
    private const float BannerEnterTime = 0.22f;
    private const float BannerHoldTime = 1.9f;
    private const float BannerExitTime = 0.35f;
    private const float BannerTopY = -120f;

    // --- Shop layout constants ---------------------------------------------
    private const int DetailStatCount = 5;
    private const float ShopBarLerpRate = 9f;
    public const int ShopAdCoinReward = 150;
    private const float DetailShowDuration = 1.5f;
    private const float DetailIdleDuration = 1f;
    private const float BuyShowDuration = 2.0833334f;
    private const float ResultsStatusDuration = 3f;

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
    private Image _continueWordmark;
    private CanvasGroup _goGroup;
    private Image _goGlow;
    private Image _driftChipImage;
    private bool _driftChipArt;
    private TextMeshProUGUI _hintText;
    private CanvasGroup _hintGroup;
    private RectTransform _fuelBarFill;
    private Image _fuelBarFillImage;
    private TextMeshProUGUI _fuelLabel;

    // --- Phase card HUD ----------------------------------------------------
    private RectTransform _phaseCardRect;
    private TextMeshProUGUI _phaseLabelText;
    private TextMeshProUGUI _phaseNameText;
    private RectTransform _phaseBarFill;
    private Image _phaseBarImage;
    private float _phaseCardPunch;
    private float _phaseRushBlend;
    private int _shownPhase = -1;

    private float _shownScore;
    private int _lastScoreInt = -1;
    private int _lastPendingInt = -1;
    private int _lastCombo = -1;
    private int _lastDriftStatus = -1;
    private float _scorePunch;
    private float _driftCardPunch;
    private float _goTimer = -1f;
    private float _goDelay;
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
    private Image _nitroVignette;
    private float _damageAlpha;
    private float _boostAlpha;
    private float _refuelAlpha;
    private float _nitroVignetteAlpha;
    private readonly float[] _flashTimes = new float[MaxFlashesPerSecond];
    private int _flashCursor;

    // --- Nitro speed lines --------------------------------------------------
    private class NitroLineEntry
    {
        public RectTransform rt;
        public Image image;
        public Vector2 start;
        public float length;
        public float speed;
        public float phase;
        public float baseAlpha;
        public Color tint;
    }

    private RectTransform _nitroLinesRoot;
    private NitroLineEntry[] _nitroLines;
    private float _nitroFxAlpha;

    // --- Menu overlay ------------------------------------------------------
    private RectTransform _menuRoot;
    private CanvasGroup _menuGroup;
    private Button _menuPlayButton;
    private const float MenuSlideDuration = 0.46f;
    private const float MenuSlideStagger = 0.055f;
    private float _menuEntranceTime;
    private bool _menuEntranceActive;
    private Vector2 _menuLayoutSize;

    private sealed class MenuSlideEntry
    {
        public RectTransform rect;
        public Vector2 target;
        public int side;
        public int row;
    }
    private readonly List<MenuSlideEntry> _menuSlides = new List<MenuSlideEntry>(7);
    private TextMeshProUGUI _bestChipDigits;
    private RectTransform _missionsBadge;
    private TextMeshProUGUI _missionsBadgeText;
    private RectTransform _dailyBadge;
    private TextMeshProUGUI _dailyBadgeText;
    private Button _dailyButton;
    private Image _garageIcon;

    // --- Popups ------------------------------------------------------------
    private class PopupEntry
    {
        public RectTransform rt;
        public Image glow;
        public Image art;
        public string artKey;
        public int priority;
        public bool burstGlow;
        public TextMeshProUGUI text;
        public TextMeshProUGUI shadow;
        public readonly Image[] sparks = new Image[PopupSparkCount];
        public readonly RectTransform[] sparkRts = new RectTransform[PopupSparkCount];
        public Vector2 start;
        public float age;
        public float life;
        public float rise;
        public float seed;
        public Color mainColor;
        public bool active;
    }

    private PopupEntry[] _popups;
    private int _popupCursor;
    private bool _noticeLowFuel, _wasRush, _wasIntercept;
    private float _nextNitroNotice;
    private Vector2 _popupTravel;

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
    private TextMeshProUGUI _unlockBannerName, _unlockBannerTitle;
    private Image _unlockBannerArt;
    private float _bannerTime = -1f;

    // --- Phase banner -------------------------------------------------------
    private RectTransform _phaseBannerRoot;
    private CanvasGroup _phaseBannerGroup;
    private TextMeshProUGUI _phaseBannerTitle;
    private TextMeshProUGUI _phaseBannerSub;
    private float _phaseBannerTime = -1f;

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
    private TextMeshProUGUI _resultRewardValue;
    private TextMeshProUGUI _resultStatusText;
    private Button _resultDoubleButton;
    private TextMeshProUGUI _resultDoubleLabel;
    private Image _resultDoubleIcon;
    private Button _resultGarageButton;
    private bool _resultsRewardGranted;
    private bool _resultsDoubleClaimed;
    private bool _resultsDoubleBusy;
    private int _resultsBaseReward;
    private float _resultsStatusTimer;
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
    private ScrollRect _shopCarousel;
    private RectTransform _shopCarouselContent;
    private RectTransform _shopCarouselViewport;
    private Button _shopPrev, _shopNext;
    private TextMeshProUGUI _shopTitle;
    private Image _phaseStatusIcon;
    private RectTransform _shopPreviewRoot;
    private Image _shopPreviewImage;
    private Image _shopPreviewShadow;
    private Image _shopPreviewGlow;
    private TextMeshProUGUI _shopNameText;
    private TextMeshProUGUI _shopTaglineText;
    private TextMeshProUGUI _shopPriceText;
    private Image _shopStateBg;
    private TextMeshProUGUI _shopStateText;
    private readonly RectTransform[] _shopStatFills = new RectTransform[DetailStatCount];
    private readonly TextMeshProUGUI[] _shopStatValues = new TextMeshProUGUI[DetailStatCount];
    private readonly float[] _shopStatCurrent = new float[DetailStatCount];
    private readonly float[] _shopStatTarget = new float[DetailStatCount];
    private readonly RectTransform[] _shopStatIconRoots = new RectTransform[DetailStatCount];
    private readonly RectTransform[] _shopStatIconChildren = new RectTransform[DetailStatCount];
    private readonly Image[] _shopStatIconImages = new Image[DetailStatCount];
    private readonly TextMeshProUGUI[] _shopStatIconFallbacks = new TextMeshProUGUI[DetailStatCount];
    private Button _shopAdButton;
    private TextMeshProUGUI _shopAdLabel;
    private Image _shopAdIcon;
    private float _shopPreviewSpin;
    private bool _shopPreviewGlowArt;
    private bool _shopAdBusy;
    private string _shopAdFeedback = string.Empty;
    private bool _shopAdFeedbackGood;
    private float _shopAdFeedbackTimer;
    private Button _shopActionButton;
    private TextMeshProUGUI _shopActionLabel;
    private int _shopSelectedIndex;
    private int _shopDenyIndex = -1;

    // --- Original shop animation clips + sampling proxy ---------------------
    private RectTransform _proxyRoot, _proxyUnlock, _proxyCarImage, _proxyShadow, _proxyGlow;
    private readonly RectTransform[] _proxyImge = new RectTransform[DetailStatCount];
    private readonly RectTransform[] _proxyIcon = new RectTransform[DetailStatCount];
    private AnimationClip _clipDetailShow, _clipDetailIdle, _clipBuyCar;
    private float _detailShowTime = -1f;
    private float _shopIdleTime;
    private float _buyAnimTime = -1f;

    // --- Missions ----------------------------------------------------------
    private class MissionRow
    {
        public RectTransform root;
        public Image bg;
        public Image badgeBg;
        public TextMeshProUGUI badgeText;
        public TextMeshProUGUI title;
        public TextMeshProUGUI desc;
        public RectTransform trackFill;
        public TextMeshProUGUI progressText;
        public Button button;
        public TextMeshProUGUI buttonLabel;
    }

    private class DailyMissionRow
    {
        public RectTransform root;
        public Image bg;
        public Image iconBg;
        public Image icon;
        public TextMeshProUGUI title;
        public TextMeshProUGUI desc;
        public RectTransform trackFill;
        public Image trackFillImage;
        public TextMeshProUGUI progressText;
        public Image rewardChipBg;
        public TextMeshProUGUI rewardText;
        public Button button;
        public TextMeshProUGUI buttonLabel;
        public RectTransform doneRoot;
    }

    private const int MissionsTabDaily = 0;
    private const int MissionsTabCareer = 1;

    private RectTransform _missionsRoot, _missionsPanel;
    private CanvasGroup _missionsGroup;
    private TextMeshProUGUI _missionsSubtitle;
    private TextMeshProUGUI _missionsCountdown;
    private RectTransform _missionsDailyRoot, _missionsCareerRoot;
    private Button _missionsDailyTab, _missionsCareerTab;
    private Image _missionsDailyTabIcon, _missionsCareerTabIcon;
    private RectTransform _missionsDailyBadge, _missionsCareerBadge;
    private TextMeshProUGUI _missionsDailyBadgeText, _missionsCareerBadgeText;
    private int _missionsTab = MissionsTabDaily;
    private int _lastCountdownSeconds = -1;
    private readonly MissionRow[] _missionRows = new MissionRow[MissionControler.MissionCount];
    private readonly DailyMissionRow[] _dailyMissionRows = new DailyMissionRow[DailyMissionSystem.Count];

    // --- Mission-ready popup tracking ----------------------------------------
    private int _lastCareerClaimable;
    private int _lastDailyClaimable;

    // --- Daily reward ------------------------------------------------------
    private class DailyCard
    {
        public RectTransform root;
        public Image bg;
        public Image icon;
        public TextMeshProUGUI day;
        public TextMeshProUGUI value;
        public TextMeshProUGUI state;
    }

    private RectTransform _dailyRoot, _dailyPanel;
    private CanvasGroup _dailyGroup;
    private TextMeshProUGUI _dailySubtitle;
    private Button _dailyClaimButton;
    private TextMeshProUGUI _dailyClaimLabel;
    private Image _dailyClaimIcon;
    private readonly DailyCard[] _dailyCards = new DailyCard[DailyRewardSystem.Count];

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
        BuildNitroLines();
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
            score.EdgeDriftBanked += HandleEdgeDriftBanked;
            score.RunCompleted += HandleRunFinished;
        }
        PursuitDirector director = PursuitDirector.instance;
        if (director != null)
        {
            director.PhaseChanged += HandlePhaseChanged;
            director.PotholeHit += HandlePotholeHit;
        }
        GameManager.OnMoneyChanged += HandleMoneyChanged;
        MissionControler.OnMissionsChanged += HandleMissionsChanged;
        DailyRewardSystem.OnDailyChanged += HandleDailyChanged;
        _lastCareerClaimable = MissionControler.ClaimableCount;
        _lastDailyClaimable = DailyMissionSystem.ClaimableCount;
        DailyMissionSystem.OnDailyMissionsChanged += HandleDailyMissionsChanged;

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
            score.EdgeDriftBanked -= HandleEdgeDriftBanked;
            score.RunCompleted -= HandleRunFinished;
        }
        PursuitDirector director = PursuitDirector.instance;
        if (director != null)
        {
            director.PhaseChanged -= HandlePhaseChanged;
            director.PotholeHit -= HandlePotholeHit;
        }
        GameManager.OnMoneyChanged -= HandleMoneyChanged;
        MissionControler.OnMissionsChanged -= HandleMissionsChanged;
        DailyRewardSystem.OnDailyChanged -= HandleDailyChanged;
        DailyMissionSystem.OnDailyMissionsChanged -= HandleDailyMissionsChanged;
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
        RefreshMenuLayout();
        UpdateMenuEntrance(udt);
        UpdateHud(udt);
        UpdateVignettes(udt);
        UpdateNitroLines(udt);
        UpdatePopups(udt);
        UpdateConfetti(udt);
        UpdateUnlockBanner(udt);
        UpdatePhaseBanner(udt);
        UpdateShopBars(udt);
        UpdateShopAnimation(udt);
        UpdateShopAdFeedback(udt);
        UpdateResultsCount(udt);
        UpdateResultsStatus(udt);
        UpdateDailyBadgePulse();
        UpdateMissionsCountdown();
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
        SetMenuVisible(state == GameState.Menu);
        _pauseButton.gameObject.SetActive(inPlay);

        if (state == GameState.Menu)
        {
            RefreshBestChip();
            RefreshMenuBadges();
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
        _noticeLowFuel = _wasRush = _wasIntercept = false;
        _nextNitroNotice = 0f;
        _shownScore = 0f;
        _lastScoreInt = -1;
        _lastPendingInt = -1;
        _lastCombo = -1;
        _lastDriftStatus = -1;
        _scorePunch = 0f;
        _driftCardPunch = 0f;
        _phaseCardPunch = 0f;
        _phaseRushBlend = 0f;
        _shownPhase = -1;
        _nitroFxAlpha = 0f;
        _nitroVignetteAlpha = 0f;
        _phaseBannerTime = -1f;
        if (_phaseBannerRoot != null)
        {
            _phaseBannerRoot.gameObject.SetActive(false);
            if (_phaseBannerGroup != null) _phaseBannerGroup.alpha = 0f;
        }
        if (_nitroLinesRoot != null) _nitroLinesRoot.gameObject.SetActive(false);
        _lowFuelLatched = false;
        _damageAlpha = 0f;
        _boostAlpha = 0f;
        _refuelAlpha = 0f;
        if (_lastScoreInt != 0 && _scoreDigits != null) _scoreDigits.text = "0";
    }

    private void StartGoAndHint()
    {
        _goTimer = 0f;
        _goDelay = GoBannerDelay;
        _hintTimer = HintDuration;
        if (_goBannerText != null) _goBannerText.text = "GO!";
        if (_goGroup != null) _goGroup.alpha = 0f;
        if (_hintGroup != null) _hintGroup.alpha = 0f;
    }

    /// <summary>Immediately clears the GO banner / control hint when the run leaves Play.</summary>
    private void StopRunIntro()
    {
        _goTimer = -1f;
        _goDelay = 0f;
        _hintTimer = -1f;
        if (_goGroup != null) _goGroup.alpha = 0f;
        if (_goGlow != null) SetImageAlpha(_goGlow, 0f);
        if (_hintGroup != null) _hintGroup.alpha = 0f;
        StopPhaseBanner();
        _nitroFxAlpha = 0f;
        if (_nitroLinesRoot != null) _nitroLinesRoot.gameObject.SetActive(false);
        _nitroVignetteAlpha = 0f;
        SetImageAlpha(_nitroVignette, 0f);
    }

    private void StopPhaseBanner()
    {
        _phaseBannerTime = -1f;
        if (_phaseBannerRoot != null)
        {
            _phaseBannerRoot.gameObject.SetActive(false);
            if (_phaseBannerGroup != null) _phaseBannerGroup.alpha = 0f;
        }
    }

    public void OnInitializeAction(GameState previousState) { }

    public void OnMenuAction(GameState previousState)
    {
        ClearPopups();
        _wasRush = _wasIntercept = false;
        if (_unlockBannerRoot != null) _unlockBannerRoot.gameObject.SetActive(false);
        _bannerTime = -1f;
        ForceUnpause();
        if (_activeModal != ModalKind.None) HideModal();
        StopRunIntro();
        _hudRoot.gameObject.SetActive(false);
        SetMenuVisible(true);
        _pauseButton.gameObject.SetActive(false);
        RefreshBestChip();
        RefreshMenuBadges();
    }

    public void OnPlayAction(GameState previousState)
    {
        ClearPopups();
        _wasRush = _wasIntercept = false;
        if (_unlockBannerRoot != null) _unlockBannerRoot.gameObject.SetActive(false);
        _bannerTime = -1f;
        ForceUnpause();
        if (_activeModal != ModalKind.None) HideModal();
        if (previousState == GameState.Menu || previousState == GameState.Initialize)
        {
            ResetHudRunValues();
        }
        SetMenuVisible(false);
        _hudRoot.gameObject.SetActive(true);
        _pauseButton.gameObject.SetActive(true);
        StartGoAndHint();
        Sfx.PlayStart();
    }

    public void OnWaitForLoseAction(GameState previousState)
    {
        ClearPopups(true);
        _wasRush = _wasIntercept = false;
        ForceUnpause();
        if (_activeModal != ModalKind.None) HideModal();
        StopRunIntro();
        _pauseButton.gameObject.SetActive(false);
    }

    public void OnShowAdAction(GameState previousState)
    {
        ClearPopups();
        _wasRush = _wasIntercept = false;
        if (_unlockBannerRoot != null) _unlockBannerRoot.gameObject.SetActive(false);
        _bannerTime = -1f;
        ForceUnpause();
        HideModal();
        StopRunIntro();
        _hudRoot.gameObject.SetActive(false);
        SetMenuVisible(false);
        _pauseButton.gameObject.SetActive(false);
    }

    public void OnContnueAction(GameState previousState)
    {
        ClearPopups();
        _wasRush = _wasIntercept = false;
        if (_unlockBannerRoot != null) _unlockBannerRoot.gameObject.SetActive(false);
        _bannerTime = -1f;
        StopRunIntro();
        StopPhaseBanner();
    }

    public void OnFinishAction(GameState previousState)
    {
        ClearPopups();
        _wasRush = _wasIntercept = false;
        if (_unlockBannerRoot != null) _unlockBannerRoot.gameObject.SetActive(false);
        _bannerTime = -1f;
        ForceUnpause();
        if (_activeModal != ModalKind.None) HideModal();
        StopRunIntro();
        _hudRoot.gameObject.SetActive(false);
        SetMenuVisible(false);
        _pauseButton.gameObject.SetActive(false);
        if (_resultsSummary != null) PresentResults(true);
    }

    public void OnRestartAction(GameState previousState)
    {
        ClearPopups();
        _wasRush = _wasIntercept = false;
        if (_unlockBannerRoot != null) _unlockBannerRoot.gameObject.SetActive(false);
        _bannerTime = -1f;
        ForceUnpause();
        HideModal();
        StopRunIntro();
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
        ClearPopups();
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
            + "  •  BEST " + LeaderboardSystem.GetBestScore().ToString("N0", CultureInfo.InvariantCulture);
    }

    private void HandleEscape()
    {
        if (_activeModal != ModalKind.None)
        {
            switch (_activeModal)
            {
                case ModalKind.Pause: ResumeGame(); break;
                case ModalKind.HowTo: Sfx.PlayBack(); CloseHowTo(); break;
                case ModalKind.Settings: CloseSettings(); break;
                case ModalKind.Leaderboard: CloseLeaderboard(); break;
                case ModalKind.Shop: CloseShop(); break;
                case ModalKind.Missions: Sfx.PlayBack(); HideModal(); break;
                case ModalKind.Daily: Sfx.PlayBack(); HideModal(); break;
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
            RefreshShopDetailTextOnly();
        }
    }

    private void HandleMissionsChanged()
    {
        RefreshMenuBadges();
        if (_activeModal == ModalKind.Missions) RefreshMissionsModal();
        int claimable = MissionControler.ClaimableCount;
        CheckMissionReadyPopup(_lastCareerClaimable, claimable);
        _lastCareerClaimable = claimable;
    }

    private void HandleDailyMissionsChanged()
    {
        RefreshMenuBadges();
        if (_activeModal == ModalKind.Missions) RefreshMissionsModal();
        int claimable = DailyMissionSystem.ClaimableCount;
        CheckMissionReadyPopup(_lastDailyClaimable, claimable);
        _lastDailyClaimable = claimable;
    }

    private void HandleDailyChanged()
    {
        RefreshMenuBadges();
        if (_activeModal == ModalKind.Daily) RefreshDailyModal();
    }

    /// <summary>Celebrates a mission becoming claimable while driving.</summary>
    private void CheckMissionReadyPopup(int before, int after)
    {
        if (after <= before) return;
        if (GameManager.gameState != GameState.Play || _activeModal != ModalKind.None) return;
        ShowPopup("MISSION READY!", UiPalette.Green, CarWorldPosition() + Vector3.up * 1.3f, 26f, 1.25f, true);
        Sfx.PlaySelect();
    }

    private static string FormatCountdown(int totalSeconds)
    {
        int seconds = Mathf.Max(0, totalSeconds);
        int hours = seconds / 3600;
        int minutes = (seconds % 3600) / 60;
        int secs = seconds % 60;
        return hours.ToString("00", CultureInfo.InvariantCulture) + ":" + minutes.ToString("00", CultureInfo.InvariantCulture) + ":" + secs.ToString("00", CultureInfo.InvariantCulture);
    }

    private void UpdateMissionsCountdown()
    {
        if (_activeModal != ModalKind.Missions || _missionsTab != MissionsTabDaily || _missionsCountdown == null) return;
        int seconds = DailyMissionSystem.SecondsUntilReset;
        if (seconds == _lastCountdownSeconds) return;
        _lastCountdownSeconds = seconds;
        _missionsCountdown.text = "NEW MISSIONS IN  " + FormatCountdown(seconds);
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
        ShowPopup("+" + points.ToString(CultureInfo.InvariantCulture), UiPalette.Gold, pos + Vector3.up * 0.8f, 30f);
        if (combo >= 2)
        {
            ShowPopup("CHAIN x" + FormatMultiplier(combo), UiPalette.Cyan, pos + Vector3.up * 1.55f, 20f, 1.05f, false);
        }
    }

    private void HandleDriftBroken(int lost)
    {
        Vector3 pos = CarWorldPosition();
        if (lost > 0)
        {
            _driftCardPunch = 1f;
            ShowPopup("DRIFT LOST  -" + lost.ToString(CultureInfo.InvariantCulture), UiPalette.Red, pos + Vector3.up * 0.8f, 23f, 1.15f, false);
        }
        else if (ScoreManager.instance != null && ScoreManager.instance.Combo == 0)
        {
            ShowPopup("CHAIN BROKEN", UiPalette.Amber, pos + Vector3.up * 0.8f, 21f, 1.05f, false);
        }
    }

    private void HandleNearMiss(int bonus)
    {
        ShowPopup("NEAR MISS  +" + bonus.ToString(CultureInfo.InvariantCulture), UiPalette.Cyan, CarWorldPosition() + Vector3.up * 0.9f, 23f, 1.05f, false);
    }

    private void HandleRefueled(int bonus)
    {
        ShowPopup("REFUEL  +" + bonus.ToString(CultureInfo.InvariantCulture), UiPalette.Green, CarWorldPosition() + Vector3.up * 0.9f, 25f, 1.15f, false);
        _fuelPulse = 1f;
        _refuelAlpha = 1f;
        if (_fuelBarFillImage != null) _fuelBarFillImage.color = UiPalette.Green;
    }

    private void HandleEdgeDriftBanked(int bonus)
    {
        _driftCardPunch = 1f;
        ShowPopup("EDGE DRIFT  +" + bonus.ToString(CultureInfo.InvariantCulture), UiPalette.Cyan,
            CarWorldPosition() + Vector3.up * 1.2f, 25f, 1.15f, false);
    }

    private void HandlePhaseChanged(int phase, int bonus)
    {
        _scorePunch = 1f;
        _phaseCardPunch = 1f;
        if (_phaseBannerRoot != null)
        {
            _phaseBannerTitle.text = "PHASE " + phase.ToString(CultureInfo.InvariantCulture)
                + " • " + PursuitDirector.PhaseName(phase);
            _phaseBannerSub.text = "NITRO RUSH!  +" + bonus.ToString(CultureInfo.InvariantCulture) + " BONUS";
            _phaseBannerRoot.gameObject.SetActive(true);
            _phaseBannerRoot.SetAsLastSibling();
            _phaseBannerTime = 0f;
            _phaseBannerGroup.alpha = 0f;
            _phaseBannerRoot.anchoredPosition = new Vector2(0f, PhaseBannerY + 30f);
        }
        EmitConfetti(JuiceSettings.ReduceMotion ? 8 : 28);
    }

    private void HandlePotholeHit(Vector2 hitPoint)
    {
        Vector3 world = new Vector3(hitPoint.x, hitPoint.y, 0f) + Vector3.up * 0.95f;
        PursuitDirector director = PursuitDirector.instance;
        bool escalated = director != null && director.PotholeHeatCount == 0;
        ShowPopup(escalated ? "POLICE CLOSING IN!" : "POTHOLE", escalated ? UiPalette.Red : UiPalette.Amber,
            world, 24f, 1.2f, true);
        PulseDamage();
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
        if (Car.instance != null && !Car.instance.IsPhaseAutopilot &&
            GameManager.gameState == GameState.Play && !IsPaused && Time.unscaledTime >= _nextNitroNotice)
        {
            _nextNitroNotice = Time.unscaledTime + 2.5f;
            ShowPopup("NITRO", UiPalette.Cyan, CarWorldPosition() + Vector3.up, 24f, 1.0f);
        }
    }

    // Fixed wordmarks are separated from live score / penalty numbers.
    private static string PopupArtFor(string message, out string detail, out int priority)
    {
        detail = "";
        priority = 1;
        if (message.StartsWith("+", StringComparison.Ordinal)) { detail = message; return "popup_drift"; }
        if (message.StartsWith("CHAIN x", StringComparison.Ordinal)) { detail = message.Substring(6); return "popup_chain"; }
        if (message.StartsWith("DRIFT LOST", StringComparison.Ordinal)) { detail = message.Substring(10).Trim(); priority = 2; return "popup_drift_lost"; }
        if (message.StartsWith("NEAR MISS", StringComparison.Ordinal)) { detail = message.Substring(9).Trim(); return "popup_near_miss"; }
        if (message.StartsWith("EDGE DRIFT", StringComparison.Ordinal)) { detail = message.Substring(10).Trim(); return "popup_edge_drift"; }
        if (message.StartsWith("REFUEL", StringComparison.Ordinal)) { detail = message.Substring(6).Trim(); return "popup_refuel"; }
        if (message.StartsWith("TAXI!", StringComparison.Ordinal)) { detail = message.Substring(5).Trim(); priority = 2; return "popup_taxi_hit"; }
        if (message.StartsWith("RPM -", StringComparison.Ordinal)) { detail = message; priority = 2; return "popup_rpm_loss"; }
        switch (message)
        {
            case "CHAIN BROKEN": priority = 2; return "popup_chain_broken";
            case "MISSION READY!": return "popup_mission_ready";
            case "NITRO": return "popup_nitro";
            case "SAFE EXIT": return "popup_safe_exit";
            case "POTHOLE": priority = 2; return "popup_pothole";
            case "POLICE CLOSING IN!": detail = "POTHOLE"; priority = 2; return "popup_police_alert";
            case "INTERCEPT": priority = 2; return "popup_intercept";
            case "LOW FUEL": priority = 2; return "popup_low_fuel";
            case "CRASH!": priority = 3; return "popup_crash";
            case "WRECKED!": priority = 3; return "popup_wrecked";
            case "CAUGHT BY POLICE!": priority = 3; return "popup_caught";
            case "OUT OF FUEL!": priority = 3; return "popup_out_of_fuel";
            default: return null;
        }
    }

    private void ClearPopups(bool keepTerminal = false)
    {
        if (_popups == null) return;
        foreach (PopupEntry p in _popups)
        {
            if (keepTerminal && p.active && p.priority == 3)
            {
                p.start = new Vector2(0f, _popupTravel.y * 0.65f);
                continue;
            }
            p.active = false;
            p.rt.gameObject.SetActive(false);
        }
    }

    public void ShowPopup(string text, Color color, Vector3 worldPos, float fontSize = 24f, float life = PopupLife, bool displayFont = true)
    {
        if (_popups == null) return;
        // Floating gameplay text only belongs to the driving state - never over the
        // revive prompt, pause modal or results screen.
        if (GameManager.gameState != GameState.Play || IsPaused || string.IsNullOrEmpty(text)) return;
        string artKey = PopupArtFor(text, out string detail, out int priority);
        Sprite wordmark = artKey != null ? RacingArt.Get(artKey) : null;
        if (priority == 3) ClearPopups();
        if (wordmark == null) detail = text;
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
        // Keep the whole popup (including glow and sparks) inside the canvas.
        UpdatePopupTravel();
        local.x = Mathf.Clamp(local.x, -_popupTravel.x, _popupTravel.x);
        local.y = Mathf.Clamp(local.y, -_popupTravel.y, _popupTravel.y);

        PopupEntry oldest = null;
        int activeCount = 0;
        foreach (PopupEntry other in _popups)
        {
            if (!other.active) continue;
            activeCount++;
            if (artKey != null && other.artKey == artKey && other.age < 0.4f && string.IsNullOrEmpty(detail)) return;
            if (other.priority <= priority && (oldest == null || other.priority < oldest.priority ||
                (other.priority == oldest.priority && other.age > oldest.age))) oldest = other;
            if (Mathf.Abs(local.x - other.rt.anchoredPosition.x) < 280f &&
                Mathf.Abs(local.y - other.rt.anchoredPosition.y) < 110f)
                local.y = Mathf.Clamp(other.rt.anchoredPosition.y - 115f, -_popupTravel.y, _popupTravel.y);
        }
        if (activeCount >= 3 && oldest == null) return;
        PopupEntry entry = activeCount >= 3 ? oldest : null;
        for (int i = 0; entry == null && i < _popups.Length; i++)
        {
            int idx = (_popupCursor + i) % _popups.Length;
            if (!_popups[idx].active) { entry = _popups[idx]; _popupCursor = (idx + 1) % _popups.Length; break; }
        }
        if (entry == null)
        {
            entry = _popups[_popupCursor];
            _popupCursor = (_popupCursor + 1) % _popups.Length;
        }

        float boostedSize = Mathf.Clamp(fontSize * 1.5f, 34f, 72f);
        entry.active = true;
        entry.artKey = artKey;
        entry.priority = priority;
        entry.art.sprite = wordmark;
        entry.art.enabled = wordmark != null;
        entry.art.color = Color.white;
        bool hasDetail = !string.IsNullOrEmpty(detail);
        entry.art.rectTransform.anchoredPosition = new Vector2(0f, hasDetail ? 19f : 0f);
        entry.art.rectTransform.sizeDelta = new Vector2(330f, hasDetail ? 74f : 104f);
        entry.text.enabled = entry.shadow.enabled = hasDetail;
        float detailY = wordmark != null ? -36f : 0f;
        entry.text.rectTransform.anchoredPosition = new Vector2(0f, detailY);
        entry.shadow.rectTransform.anchoredPosition = new Vector2(0f, detailY - 5f);
        entry.text.rectTransform.sizeDelta = entry.shadow.rectTransform.sizeDelta = new Vector2(440f, wordmark != null ? 44f : 110f);
        if (wordmark != null) boostedSize = Mathf.Clamp(boostedSize, 28f, 42f);
        entry.age = 0f;
        entry.life = Mathf.Max(PopupMinLife, life);
        entry.start = local;
        entry.rise = JuiceSettings.ReduceMotion ? PopupRise * 0.4f : PopupRise;
        entry.seed = UnityEngine.Random.Range(0f, 10f);
        entry.mainColor = color;

        entry.text.font = displayFont ? UiFonts.Display : UiFonts.Body;
        entry.text.fontStyle = displayFont ? FontStyles.Normal : FontStyles.Bold;
        entry.text.fontSize = boostedSize;
        entry.text.characterSpacing = 4f;
        entry.text.color = color;
        entry.text.text = detail;

        entry.shadow.font = entry.text.font;
        entry.shadow.fontStyle = entry.text.fontStyle;
        entry.shadow.fontSize = boostedSize;
        entry.shadow.characterSpacing = 4f;
        entry.shadow.color = new Color(0f, 0f, 0f, 0.6f);
        entry.shadow.text = detail;

        entry.glow.color = new Color(color.r, color.g, color.b, entry.burstGlow ? 0.3f : 0.4f);
        entry.glow.rectTransform.localScale = Vector3.one;
        entry.glow.rectTransform.localRotation = Quaternion.identity;

        for (int i = 0; i < entry.sparks.Length; i++)
        {
            if (entry.sparks[i] == null) continue;
            entry.sparks[i].color = new Color(1f, 1f, 1f, 0f);
            entry.sparks[i].gameObject.SetActive(false);
        }

        entry.rt.anchoredPosition = local;
        entry.rt.localScale = Vector3.one * (JuiceSettings.ReduceMotion ? 1f : 0.4f);
        entry.rt.localRotation = Quaternion.identity;
        entry.rt.gameObject.SetActive(true);
        entry.rt.SetAsLastSibling();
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
        ShowRewardBanner("popup_car_unlocked", "NEW CAR UNLOCKED", carName);
    }

    private void ShowRewardBanner(string key, string fallback, string detail)
    {
        if (_unlockBannerRoot == null) return;
        Sprite sprite = RacingArt.Get(key);
        _unlockBannerArt.sprite = sprite;
        _unlockBannerArt.enabled = sprite != null;
        _unlockBannerTitle.enabled = sprite == null;
        _unlockBannerTitle.text = fallback;
        _unlockBannerName.text = detail;
        _unlockBannerRoot.gameObject.SetActive(true);
        _unlockBannerRoot.SetAsLastSibling();
        _bannerTime = 0f;
        _unlockBannerGroup.alpha = 0f;
        _unlockBannerRoot.anchoredPosition = new Vector2(0f, BannerTopY + 40f);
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

    private static void AddWordmark(TextMeshProUGUI label, string key)
    {
        Sprite sprite = RacingArt.Get(key);
        if (sprite == null) return;
        RectTransform rt = Ui.Rect("Wordmark", label.transform);
        rt.Stretch();
        Image image = Ui.AddImage(rt, sprite, Color.white, false, Image.Type.Simple);
        image.preserveAspect = true;
        label.enabled = false;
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

    private static void MakeBadge(Transform parent, out RectTransform badge, out TextMeshProUGUI badgeText, Color bg, Color textColor, int fontSize)
    {
        badge = Anchor(parent, "Badge", new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-4f, -4f), new Vector2(42f, 42f));
        Ui.AddImage(badge, UiSprites.Circle, bg, false);
        badgeText = Ui.Text(badge, "Text", "1", fontSize, textColor, TextAlignmentOptions.Center, false, true);
        badgeText.rectTransform.Stretch();
    }

    // =======================================================================
    //  In-game art helpers (tiles, icons, panels)
    // =======================================================================
    private const float TileBorder = 28f;
    private static readonly Color TileTextOutline = new Color(0.03f, 0.045f, 0.09f, 0.95f);
    private static readonly Color PanelArtTint = new Color(0.30f, 0.37f, 0.60f, 0.985f);
    private static readonly Color DarkTileText = new Color(0.115f, 0.075f, 0.02f, 1f);
    private static readonly Color LightTileText = new Color(0.96f, 0.97f, 1f, 1f);
    private static readonly Color SoftLightText = new Color(0.90f, 0.94f, 1f, 0.92f);

    /// <summary>Adds a dark outline (per-text material instance, handled by TMP).</summary>
    private static void OutlineText(TextMeshProUGUI text, float width = 0.16f)
    {
        if (text == null || width <= 0f) return;
        if (!text.gameObject.activeInHierarchy || text.canvasRenderer == null || text.fontSharedMaterial == null) return;
        text.outlineWidth = Mathf.Clamp01(width);
        text.outlineColor = TileTextOutline;
    }

    /// <summary>Creates a decorative image from the game's art. Returns null when the art is missing.</summary>
    private static Image AddArt(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color? color = null)
    {
        Sprite sprite = UiArt.Get(name);
        if (sprite == null) return null;
        RectTransform rt = Anchor(parent, "Art_" + name, anchor, pivot, pos, size);
        Image img = Ui.AddImage(rt, sprite, color ?? Color.white, false, Image.Type.Simple);
        img.preserveAspect = true;
        return img;
    }

    private static float TileLift(RectTransform rt)
    {
        return Mathf.Clamp(rt.sizeDelta.y * 0.05f, 1.5f, 5f);
    }

    /// <summary>
    /// Restyles a procedurally-built button with one of the game's illustrated
    /// tiles (9-sliced) and an optional icon on the left. Returns the icon image
    /// (or null). When art is unavailable the button keeps its flat fallback.
    /// </summary>
    private static Image StyleTileButton(Button button, string tileArt, string iconArt = null, bool iconOnly = false, bool darkText = false,
        float fontSize = 0f, float border = TileBorder, float iconSize = 34f, float iconLeft = 10f, float outline = 0.16f)
    {
        if (button == null) return null;
        Image img = button.targetGraphic as Image;
        if (img == null) return null;
        Sprite tile = UiArt.GetSliced(tileArt, border, border);
        if (tile == null) return null;

        img.sprite = tile;
        img.type = Image.Type.Sliced;
        img.color = Color.white;

        RectTransform rt = (RectTransform)button.transform;
        float lift = TileLift(rt);
        TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label != null)
        {
            label.color = darkText ? DarkTileText : LightTileText;
            if (!darkText) OutlineText(label, outline);
            if (fontSize > 0f) label.fontSize = fontSize;
            if (iconOnly)
            {
                label.gameObject.SetActive(false);
            }
            else
            {
                // Keep the text out of the icon's reserved area, including
                // narrow mobile buttons and long localized labels.
                float textInset = iconArt != null ? Mathf.Max(8f, iconLeft + iconSize + 4f) : 8f;
                label.rectTransform.offsetMin = new Vector2(textInset, 2f + lift);
                label.rectTransform.offsetMax = new Vector2(-8f, -2f + lift);
            }
        }

        if (iconArt == null) return null;
        Sprite iconSprite = UiArt.Get(iconArt);
        if (iconSprite == null) return null;
        RectTransform iconRt = iconOnly
            ? Anchor(rt, "TileIcon", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, lift), new Vector2(iconSize, iconSize))
            : Anchor(rt, "TileIcon", new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(iconLeft + iconSize * 0.5f, lift), new Vector2(iconSize, iconSize));
        Image icon = Ui.AddImage(iconRt, iconSprite, Color.white, false, Image.Type.Simple);
        icon.preserveAspect = true;
        return icon;
    }

    private static bool ApplyRacingFace(Button button, string face, bool darkText = false)
    {
        Image image = button != null ? button.targetGraphic as Image : null;
        Sprite sprite = RacingArt.Get(face);
        if (image == null || sprite == null) return false;
        image.sprite = sprite;
        image.type = Image.Type.Simple;
        image.color = Color.white;
        TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label != null)
        {
            label.color = darkText ? new Color(0.08f, 0.1f, 0.12f, 1f) : Color.white;
            if (!darkText) OutlineText(label, 0.2f);
        }
        return true;
    }

    /// <summary>Attaches an arbitrary sprite (e.g. a car) as a tile button icon, replacing the generated one.</summary>
    private static Image SetButtonCustomIcon(Button button, Sprite sprite, float size, float left, float lift)
    {
        if (button == null || sprite == null) return null;
        RectTransform rt = (RectTransform)button.transform;
        Transform existing = rt.Find("TileIcon");
        Image icon;
        if (existing != null)
        {
            // Reuse the existing icon slot so repeated refreshes never stack icons.
            RectTransform ert = (RectTransform)existing;
            icon = existing.GetComponent<Image>();
            if (icon == null) icon = existing.gameObject.AddComponent<Image>();
            ert.anchorMin = ert.anchorMax = new Vector2(0f, 0.5f);
            ert.pivot = new Vector2(0.5f, 0.5f);
            ert.anchoredPosition = new Vector2(left + size * 0.5f, lift);
            ert.sizeDelta = new Vector2(size, size);
            ert.localScale = Vector3.one;
        }
        else
        {
            RectTransform iconRt = Anchor(rt, "TileIcon", new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(left + size * 0.5f, lift), new Vector2(size, size));
            icon = Ui.AddImage(iconRt, sprite, Color.white, false, Image.Type.Simple);
        }
        icon.sprite = sprite;
        icon.type = Image.Type.Simple;
        icon.preserveAspect = true;
        icon.color = Color.white;
        icon.raycastTarget = false;
        TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label != null && label.gameObject.activeSelf)
        {
            Vector2 min = label.rectTransform.offsetMin;
            label.rectTransform.offsetMin = new Vector2(Mathf.Max(8f, left + size + 4f), min.y);
        }
        return icon;
    }

    /// <summary>Switches the visual state of an art-tiled button (normal/disabled/claimable ...).</summary>
    private static void SetTileState(Button button, string tileArt, Color fallback, Color labelColor, float fontSize = 0f, float border = TileBorder)
    {
        if (button == null) return;
        Image img = button.targetGraphic as Image;
        if (img != null)
        {
            Sprite tile = UiArt.GetSliced(tileArt, border, border);
            if (tile != null)
            {
                img.sprite = tile;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
            }
            else
            {
                img.sprite = UiSprites.Rounded;
                img.type = Image.Type.Sliced;
                img.color = fallback;
            }
        }
        TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label != null)
        {
            label.color = labelColor;
            if (fontSize > 0f) label.fontSize = fontSize;
        }
    }

    /// <summary>Applies a 9-sliced tile to a plain Image (cards, rows). Returns false when art is missing.</summary>
    private static bool SetImageTile(Image img, string tileArt, float border = TileBorder)
    {
        if (img == null) return false;
        Sprite tile = UiArt.GetSliced(tileArt, border, border);
        if (tile == null) return false;
        img.sprite = tile;
        img.type = Image.Type.Sliced;
        img.color = Color.white;
        return true;
    }

    /// <summary>Applies one of the game's pills (silver/gold) to an Image.</summary>
    private static bool SetPillArt(Image img, string pillArt, Color tint, float hBorder = 36f, float vBorder = 15f)
    {
        if (img == null) return false;
        Sprite pill = UiArt.GetSliced(pillArt, hBorder, vBorder);
        if (pill == null) return false;
        img.sprite = pill;
        img.type = Image.Type.Sliced;
        img.color = tint;
        return true;
    }

    /// <summary>Renders the modal panel with the game's achievement-popup frame, tinted to the overlay's navy.</summary>
    private static bool ApplyPanelArt(Image img)
    {
        if (img == null) return false;
        Sprite racing = RacingArt.GetPanel("menu_glass_panel");
        if (racing != null)
        {
            img.sprite = racing;
            img.type = Image.Type.Sliced;
            img.color = new Color(0.84f, 0.88f, 0.98f, 1f);
            return true;
        }
        Sprite art = UiArt.GetSliced("panel", 56f, 56f);
        if (art == null) return false;
        img.sprite = art;
        img.type = Image.Type.Sliced;
        img.color = PanelArtTint;
        return true;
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

        // Portrait-first: logical width is always 720; height grows on taller phones.
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(CanvasWidth, CanvasHeight);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0f;
        scaler.referencePixelsPerUnit = 100f;

        canvasGo.AddComponent<GraphicRaycaster>();

        _canvasRect = (RectTransform)canvasGo.transform;

        // Layer order (bottom to top): safe area UI, vignettes, modals, popups, FX.
        _safeArea = Ui.Rect("SafeArea", _canvasRect);
        _safeArea.Stretch();
        _safeArea.gameObject.AddComponent<SafeAreaFitter>();
        _vignetteLayer = Ui.Rect("VignetteLayer", _canvasRect);
        _vignetteLayer.Stretch();
        _modalLayer = Ui.Rect("ModalLayer", _canvasRect);
        _modalLayer.Stretch();
        _popupLayer = Ui.Rect("PopupLayer", _canvasRect);
        _popupLayer.Stretch();
        _popupLayer.gameObject.AddComponent<SafeAreaFitter>();
        _fxLayer = Ui.Rect("FxLayer", _canvasRect);
        _fxLayer.Stretch();
    }

    // =======================================================================
    //  HUD
    // =======================================================================
    private void BuildNitroLines()
    {
        if (_safeArea == null) return;
        _nitroLinesRoot = Ui.Rect("NitroLines", _safeArea);
        _nitroLinesRoot.Stretch();
        _nitroLinesRoot.SetAsFirstSibling();

        _nitroLines = new NitroLineEntry[NitroLineCount];
        for (int i = 0; i < NitroLineCount; i++)
        {
            bool white = i % 3 == 0;
            Color tint = white ? new Color(1f, 1f, 1f, 1f) : new Color(0.36f, 0.9f, 1f, 1f);
            float width = UnityEngine.Random.Range(2f, 5f);
            float length = UnityEngine.Random.Range(90f, 230f);
            RectTransform rt = Anchor(_nitroLinesRoot, "Streak_" + i, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(width, length));
            Image image = Ui.AddImage(rt, UiSprites.White, new Color(tint.r, tint.g, tint.b, 0f), false, Image.Type.Simple);
            Vector2 start = new Vector2(UnityEngine.Random.Range(-330f, 330f), UnityEngine.Random.Range(-1260f, 40f));
            rt.anchoredPosition = start;
            rt.gameObject.SetActive(false);
            _nitroLines[i] = new NitroLineEntry
            {
                rt = rt,
                image = image,
                start = start,
                length = length,
                speed = UnityEngine.Random.Range(1.9f, 3.3f),
                phase = UnityEngine.Random.value,
                baseAlpha = UnityEngine.Random.Range(0.12f, 0.28f),
                tint = tint
            };
        }
        DisableRaycasts(_nitroLinesRoot.gameObject);
        _nitroLinesRoot.gameObject.SetActive(false);
    }

    private void UpdateNitroLines(float udt)
    {
        if (_nitroLinesRoot == null || _nitroLines == null) return;

        PursuitDirector director = PursuitDirector.instance;
        bool rushing = director != null && director.IsRushActive && !IsPaused
            && GameManager.gameState == GameState.Play;
        float target = rushing ? 1f : 0f;
        float rate = rushing ? NitroLineFadeIn : NitroLineFadeOut;
        _nitroFxAlpha = Mathf.MoveTowards(_nitroFxAlpha, target, rate * udt);

        if (_nitroFxAlpha <= 0.001f)
        {
            if (_nitroLinesRoot.gameObject.activeSelf) _nitroLinesRoot.gameObject.SetActive(false);
            return;
        }
        if (!_nitroLinesRoot.gameObject.activeSelf) _nitroLinesRoot.gameObject.SetActive(true);

        bool reduce = JuiceSettings.ReduceMotion;
        for (int i = 0; i < _nitroLines.Length; i++)
        {
            NitroLineEntry line = _nitroLines[i];
            if (line == null || line.rt == null || line.image == null) continue;

            float alpha;
            if (reduce)
            {
                line.rt.anchoredPosition = line.start;
                line.rt.sizeDelta = new Vector2(line.rt.sizeDelta.x, line.length);
                alpha = line.baseAlpha * _nitroFxAlpha;
            }
            else
            {
                float p = line.phase + line.speed * udt;
                if (p >= 1f) p -= 1f;
                line.phase = p;
                float y = 50f - p * 1380f;
                float x = line.start.x + Mathf.Sin((p + line.speed) * 7f) * 8f;
                line.rt.anchoredPosition = new Vector2(x, y);
                float stretch = 0.7f + 0.6f * Mathf.Sin(p * Mathf.PI);
                line.rt.sizeDelta = new Vector2(line.rt.sizeDelta.x, line.length * stretch);
                alpha = line.baseAlpha * _nitroFxAlpha * Mathf.Sin(p * Mathf.PI);
            }
            if (!line.rt.gameObject.activeSelf) line.rt.gameObject.SetActive(true);
            line.image.color = new Color(line.tint.r, line.tint.g, line.tint.b, Mathf.Clamp01(alpha));
        }
    }

    private void BuildHud()
    {
        _hudRoot = Ui.Rect("Hud", _safeArea);
        _hudRoot.Stretch();
        Sprite continueSprite = RacingArt.Get("popup_continue");
        if (continueSprite != null)
        {
            RectTransform prompt = Anchor(_hudRoot, "ContinueWordmark", new Vector2(0.5f, 0.65f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 92f));
            _continueWordmark = Ui.AddImage(prompt, continueSprite, Color.white, false, Image.Type.Simple);
            _continueWordmark.preserveAspect = true;
            _continueWordmark.gameObject.SetActive(false);
        }

        // --- Score card (top center, between the original gauges) -----------
        _scoreCardRect = Ui.Card(_hudRoot, "ScoreCard", new Color(0.055f, 0.07f, 0.13f, 0.86f), UiPalette.Border, 2f);
        PlaceTC(_scoreCardRect, 0f, -100f, 280f, 96f);
        TextMeshProUGUI scoreLabel = Ui.Text(_scoreCardRect, "Label", "SCORE", 16f, UiPalette.Muted, TextAlignmentOptions.Left, false, true);
        PlaceTL(scoreLabel.rectTransform, 90f, -10f, 110f, 22f);
        _scoreDigits = Ui.Text(_scoreCardRect, "Digits", "0", 46f, UiPalette.Text, TextAlignmentOptions.Right, true);
        PlaceTL(_scoreDigits.rectTransform, 88f, -30f, 178f, 54f);

        // --- Phase card (under the score card) ------------------------------
        _phaseCardRect = Ui.Card(_hudRoot, "PhaseCard", new Color(0.055f, 0.07f, 0.13f, 0.86f), UiPalette.Border, 2f);
        PlaceTC(_phaseCardRect, 0f, -204f, 280f, 58f);
        _phaseLabelText = Ui.Text(_phaseCardRect, "PhaseLabel", "PHASE 1/8", 16f, UiPalette.Text, TextAlignmentOptions.Left, false, true);
        PlaceTL(_phaseLabelText.rectTransform, 16f, -7f, 122f, 22f);
        _phaseNameText = Ui.Text(_phaseCardRect, "PhaseName", "WARM-UP", 16f, UiPalette.Cyan, TextAlignmentOptions.Right, false, true);
        PlaceTL(_phaseNameText.rectTransform, 118f, -7f, 146f, 22f);
        RectTransform phaseTrack = NewTL(_phaseCardRect, "PhaseTrack", 16f, -36f, 248f, 10f);
        Ui.AddPanel(phaseTrack, new Color(1f, 1f, 1f, 0.1f), false, true);
        _phaseBarFill = SetupBarFill(phaseTrack, "Fill", UiPalette.Cyan);
        _phaseBarImage = _phaseBarFill.GetComponent<Image>();
        RectTransform statusIconRect = Anchor(_phaseCardRect, "PursuitStatus",
            new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(5f, 0f), new Vector2(47f, 47f));
        _phaseStatusIcon = Ui.AddImage(statusIconRect, RacingArt.Get("hud_police"), Color.white, false, Image.Type.Simple);
        _phaseStatusIcon.preserveAspect = true;
        _phaseStatusIcon.gameObject.SetActive(false);

        // --- Drift card (left column below the speed gauge) ------------------
        _driftCardRect = Ui.Card(_hudRoot, "DriftCard", new Color(0.055f, 0.07f, 0.13f, 0.86f), UiPalette.Border, 2f);
        PlaceTL(_driftCardRect, 16f, -280f, 320f, 144f);
        Image driftStar = AddArt(_driftCardRect, "race_icons_drift", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -8f), new Vector2(26f, 26f));
        TextMeshProUGUI driftLabel = Ui.Text(_driftCardRect, "Label", "DRIFT", 16f, UiPalette.Muted, TextAlignmentOptions.Left, false, true);
        PlaceTL(driftLabel.rectTransform, driftStar != null ? 46f : 18f, -11f, 120f, 22f);

        RectTransform chip = NewTR(_driftCardRect, "MultiplierChip", -14f, -8f, 98f, 34f);
        _driftChipImage = Ui.AddPanel(chip, UiPalette.Ink3, false, true);
        _driftChipArt = SetPillArt(_driftChipImage, "pill_grey", new Color(0.95f, 0.96f, 1f, 1f), 40f, 15f);
        _driftMultiplierText = Ui.Text(chip, "Text", "x1.0", _driftChipArt ? 19f : 20f, _driftChipArt ? new Color(0.17f, 0.21f, 0.31f) : UiPalette.Muted, TextAlignmentOptions.Center, false, true);
        _driftMultiplierText.rectTransform.Stretch(0f, 3f, 0f, 1f);

        _driftPendingText = Ui.Text(_driftCardRect, "Pending", "0", 48f, UiPalette.Gold, TextAlignmentOptions.Left, true);
        PlaceTL(_driftPendingText.rectTransform, 18f, -30f, 250f, 52f);

        RectTransform driftTrack = NewTL(_driftCardRect, "BankTrack", 18f, -86f, 284f, 12f);
        Ui.AddPanel(driftTrack, new Color(1f, 1f, 1f, 0.1f), false, true);
        _driftBarFill = SetupBarFill(driftTrack, "Fill", UiPalette.Gold);
        _driftBarImage = _driftBarFill.GetComponent<Image>();

        _driftStatusText = Ui.Text(_driftCardRect, "Status", "NO CHAIN", 15f, UiPalette.Muted, TextAlignmentOptions.Left, false, true);
        PlaceTL(_driftStatusText.rectTransform, 18f, -104f, 284f, 24f);

        // --- Fuel card (right column below the fuel gauge) -------------------
        RectTransform fuelCard = Ui.Card(_hudRoot, "FuelCard", new Color(0.055f, 0.07f, 0.13f, 0.86f), UiPalette.Border, 2f);
        PlaceTR(fuelCard, -16f, -280f, 320f, 88f);
        _fuelLabel = Ui.Text(fuelCard, "Label", "FUEL", 16f, UiPalette.Muted, TextAlignmentOptions.Left, false, true);
        PlaceTL(_fuelLabel.rectTransform, 18f, -11f, 200f, 24f);
        RectTransform fuelTrack = NewTL(fuelCard, "Track", 18f, -50f, 284f, 16f);
        Ui.AddPanel(fuelTrack, new Color(1f, 1f, 1f, 0.1f), false, true);
        _fuelBarFill = SetupBarFill(fuelTrack, "Fill", UiPalette.Cyan);
        _fuelBarFillImage = _fuelBarFill.GetComponent<Image>();
        SetBarFill(_fuelBarFill, 1f);
        AddArt(fuelCard, "race_icons_fuel", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -4f), new Vector2(44f, 44f));

        // --- GO banner & control hint ---------------------------------------
        RectTransform goGlowRt = NewMC(_hudRoot, "GoGlow", 0f, 40f, 360f, 360f);
        _goGlow = Ui.AddImage(goGlowRt, UiArt.Get("glow_burst"), new Color(1f, 0.82f, 0.25f, 0f), false, Image.Type.Simple);
        if (_goGlow.sprite == null) goGlowRt.gameObject.SetActive(false);
        _goBannerText = Ui.Text(_hudRoot, "GoBanner", "GO!", 150f, UiPalette.Gold, TextAlignmentOptions.Center, false, true);
        PlaceMC(_goBannerText.rectTransform, 0f, 40f, 640f, 200f);
        AddWordmark(_goBannerText, "popup_go");
        _goGroup = _goBannerText.gameObject.AddComponent<CanvasGroup>();
        _goGroup.alpha = 0f;

        RectTransform hintPill = NewTC(_hudRoot, "HintPill", 0f, -434f, 616f, 42f);
        Ui.AddPanel(hintPill, new Color(0.035f, 0.05f, 0.095f, 0.8f), false, true);
        _hintText = Ui.Text(hintPill, "Hint", "Hold & drag the wheel to steer  •  Drift, chain and bank your score", 17f, SoftLightText, TextAlignmentOptions.Center, false, true);
        _hintText.rectTransform.Stretch(12f, 3f, 12f, 3f);
        _hintGroup = hintPill.gameObject.AddComponent<CanvasGroup>();
        _hintGroup.alpha = 0f;

        DisableRaycasts(_hudRoot.gameObject);

        // --- Pause button (built after raycast disable, embedded in score card)
        _pauseButton = Ui.Button(_scoreCardRect, "PauseButton", "", 66f, 66f, new Color(0.1f, 0.135f, 0.23f, 0.95f), UiPalette.Text, 16f, PauseGame, false, true);
        PlaceTL((RectTransform)_pauseButton.transform, 10f, -15f, 66f, 66f);
        StyleTileButton(_pauseButton, "tile_blue", null, border: 22f);
        if (!ApplyRacingFace(_pauseButton, "menu_pause"))
        {
            RectTransform bar1 = NewMC(_pauseButton.transform, "Bar1", -8f, 2f, 8f, 26f);
            Ui.AddImage(bar1, UiSprites.RoundedSmall, UiPalette.Text, false, Image.Type.Sliced);
            RectTransform bar2 = NewMC(_pauseButton.transform, "Bar2", 8f, 2f, 8f, 26f);
            Ui.AddImage(bar2, UiSprites.RoundedSmall, UiPalette.Text, false, Image.Type.Sliced);
        }
        _pauseButton.gameObject.SetActive(false);
    }

    private void UpdateHud(float udt)
    {
        if (_hudRoot == null) return;
        if (_continueWordmark != null) _continueWordmark.gameObject.SetActive(GameManager.gameState == GameState.WaitLose);

        // GO banner and control hint wait briefly so the original menu title can clear.
        if (_goDelay > 0f) _goDelay = Mathf.Max(0f, _goDelay - udt);

        // GO banner.
        if (_goGroup != null && _goDelay <= 0f)
        {
            if (_goTimer >= 0f)
            {
                _goTimer += udt;
                if (_goTimer >= GoBannerDuration)
                {
                    _goTimer = -1f;
                    _goGroup.alpha = 0f;
                    if (_goGlow != null) SetImageAlpha(_goGlow, 0f);
                }
                else
                {
                    float t = _goTimer / GoBannerDuration;
                    float pop = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.25f), 3f);
                    float fade = t > 0.55f ? 1f - Mathf.Clamp01((t - 0.55f) / 0.45f) : 1f;
                    _goGroup.alpha = fade;
                    float scale = JuiceSettings.ReduceMotion ? 1f : Mathf.Lerp(0.55f, 1.08f, pop) - 0.08f * Mathf.Clamp01((t - 0.25f) / 0.75f);
                    _goBannerText.rectTransform.localScale = Vector3.one * scale;
                    if (_goGlow != null)
                    {
                        bool reduce = JuiceSettings.ReduceMotion;
                        float pulse = reduce ? 1f : 0.9f + 0.16f * Mathf.Sin(_goTimer * 22f);
                        _goGlow.color = new Color(1f, 0.82f, 0.25f, fade * (0.5f + 0.25f * pop));
                        _goGlow.rectTransform.localScale = Vector3.one * (scale * (reduce ? 1f : 0.85f + 0.3f * pop) * pulse);
                        _goGlow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, reduce ? 0f : _goTimer * 150f);
                    }
                }
            }
        }

        // Control hint fade.
        if (_hintGroup != null && _goDelay <= 0f)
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

        // --- Phase card ----------------------------------------------------
        PursuitDirector director = PursuitDirector.instance;
        ScoreManager scoreForPhase = score;
        int phase = director != null
            ? director.Phase
            : (scoreForPhase != null ? PursuitDirector.PhaseForDistance(scoreForPhase.DistanceMeters) : 1);
        if (phase != _shownPhase)
        {
            _shownPhase = phase;
            if (_phaseLabelText != null)
                _phaseLabelText.text = "PHASE " + phase.ToString(CultureInfo.InvariantCulture) + "/" + PursuitDirector.MaxPhase.ToString(CultureInfo.InvariantCulture);
            if (_phaseNameText != null)
                _phaseNameText.text = PursuitDirector.PhaseName(phase);
        }
        float phaseMeters = scoreForPhase != null ? scoreForPhase.DistanceMeters : 0f;
        SetBarFill(_phaseBarFill, PursuitDirector.PhaseProgress(phaseMeters));
        bool rush = director != null && director.IsRushActive;
        _phaseRushBlend = Mathf.MoveTowards(_phaseRushBlend, rush ? 1f : 0f, udt * 6f);
        _phaseCardPunch *= Mathf.Exp(-PunchDecayRate * udt);
        if (_phaseCardRect != null)
        {
            float phasePulse = rush && !JuiceSettings.ReduceMotion
                ? 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 12f)
                : 1f;
            float phaseScale = 1f + (JuiceSettings.ReduceMotion ? 0f : 0.055f * _phaseCardPunch + 0.035f * _phaseRushBlend * phasePulse);
            _phaseCardRect.localScale = Vector3.one * phaseScale;
        }
        bool intercept = director != null && director.InterceptActive;
        if (GameManager.gameState == GameState.Play && !IsPaused && car != null && car.isEngineOn)
        {
            if (_wasRush && !rush && !car.IsPhaseAutopilot)
                ShowPopup("SAFE EXIT", UiPalette.Cyan, CarWorldPosition() + Vector3.up, 25f, 1.3f);
            if (!_wasIntercept && intercept)
                ShowPopup("INTERCEPT", UiPalette.Red, CarWorldPosition() + Vector3.up * 1.4f, 26f, 1.4f);
            _wasRush = rush;
            _wasIntercept = intercept;
        }
        if (_phaseNameText != null)
            _phaseNameText.text = intercept ? "INTERCEPT!" : director != null && director.IsWaitingForStraight ? "STRAIGHT EXIT" : rush ? "AUTO DRIVE" : PursuitDirector.PhaseName(phase);
        if (_phaseStatusIcon != null)
        {
            _phaseStatusIcon.sprite = intercept ? RacingArt.Get("hud_police") : RacingArt.Get("icons_nitro");
            _phaseStatusIcon.gameObject.SetActive((intercept || rush) && _phaseStatusIcon.sprite != null);
        }
        Color phaseAccent = intercept ? UiPalette.Red : rush ? UiPalette.Gold : UiPalette.Cyan;
        if (_phaseBarImage != null) _phaseBarImage.color = phaseAccent;
        if (_phaseNameText != null) _phaseNameText.color = phaseAccent;
        if (_phaseLabelText != null) _phaseLabelText.color = rush ? Color.Lerp(UiPalette.Text, UiPalette.Gold, _phaseRushBlend) : UiPalette.Text;

        // --- Drift card ----------------------------------------------------
        if (score != null)
        {
            int combo = score.Combo;
            if (combo != _lastCombo)
            {
                _lastCombo = combo;
                _driftMultiplierText.text = "x" + FormatMultiplier(combo);
                if (_driftChipArt && _driftChipImage != null)
                {
                    _driftChipImage.color = combo > 0 ? new Color(1f, 0.86f, 0.42f, 1f) : new Color(0.95f, 0.96f, 1f, 1f);
                    _driftMultiplierText.color = combo > 0 ? DarkTileText : new Color(0.17f, 0.21f, 0.31f);
                }
                else
                {
                    _driftMultiplierText.color = combo > 0 ? UiPalette.Gold : UiPalette.Muted;
                }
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
            else if (car != null && car.EdgeBoosted) status = 6;
            else if (car != null && car.EdgeDrifting) status = 5;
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
                    case 5: _driftStatusText.text = "EDGE DRIFT"; _driftStatusText.color = UiPalette.Cyan; break;
                    case 6: _driftStatusText.text = "EDGE BOOST"; _driftStatusText.color = UiPalette.Gold; break;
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
        if (GameManager.gameState == GameState.Play && !IsPaused && car != null && car.isEngineOn)
        {
            if (fuel > LowFuelEnterThreshold + 0.07f) _noticeLowFuel = false;
            else if (low && !_noticeLowFuel)
            {
                _noticeLowFuel = true;
                ShowPopup("LOW FUEL", UiPalette.Amber, CarWorldPosition() + Vector3.up, 24f, 1.4f);
            }
        }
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
        _menuGroup = _menuRoot.gameObject.AddComponent<CanvasGroup>();

        Color cornerBg = new Color(0.1f, 0.135f, 0.23f, 0.92f);

        Button help = Ui.Button(_menuRoot, "HelpButton", "?", 76f, 76f, cornerBg, UiPalette.Text, 36f, OpenHowToFromMenu, false, true);
        PlaceTL((RectTransform)help.transform, 16f, -24f, 76f, 76f);
        StyleTileButton(help, "tile_blue", "info", iconOnly: true, iconSize: 42f, border: 24f);
        ApplyRacingFace(help, "menu_button_dark");
        RegisterMenuSlide(help, -1, 0);

        Button settings = Ui.Button(_menuRoot, "SettingsButton", "SETTINGS", 150f, 76f, cornerBg, UiPalette.Text, 16f, OpenSettingsFromMenu, false, true);
        PlaceTR((RectTransform)settings.transform, -16f, -24f, 150f, 76f);
        StyleTileButton(settings, "tile_blue", "race_hud_gear", fontSize: 14f, iconSize: 28f, iconLeft: 7f, outline: 0.2f);
        ApplyRacingFace(settings, "menu_button_dark");
        RegisterMenuSlide(settings, 1, 0);

        RectTransform bestChip = Ui.Card(_menuRoot, "BestChip", new Color(0.055f, 0.07f, 0.13f, 0.85f), UiPalette.Border, 2f);
        // Position below the legacy title, whose bottom is ~27.5% of
        // the viewport height. Relative anchoring avoids overlapping it on
        // taller devices while keeping the central Play clear.
        SetPlace(bestChip, new Vector2(0.5f, 0.69f), new Vector2(0.5f, 1f), 0f, 0f, 250f, 56f);
        Image bestTrophy = AddArt(bestChip, "race_icons_trophy", new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(28f, 1f), new Vector2(34f, 34f));
        TextMeshProUGUI bestLabel = Ui.Text(bestChip, "Label", "BEST", 16f, UiPalette.Gold, TextAlignmentOptions.Left, false, true);
        PlaceTL(bestLabel.rectTransform, bestTrophy != null ? 50f : 20f, -16f, 70f, 24f);
        _bestChipDigits = Ui.Text(bestChip, "Digits", "0", 28f, UiPalette.Text, TextAlignmentOptions.Right, true);
        PlaceTL(_bestChipDigits.rectTransform, 96f, -10f, 136f, 36f);
        DisableRaycasts(bestChip.gameObject);

        // Recreate the legacy side-entry layout without covering the central
        // Play action. All newer destinations remain accessible.
        Button garage = Ui.Button(_menuRoot, "GarageButton", "GARAGE", 204f, 78f, UiPalette.ButtonPrimary, UiPalette.ButtonTextDark, 20f, OpenShop, false, true);
        PlaceBL((RectTransform)garage.transform, 16f, 250f, 204f, 78f);
        StyleTileButton(garage, "tile_green", "race_icons_garage", fontSize: 20f, iconSize: 34f, iconLeft: 12f);
        ApplyRacingFace(garage, "menu_button_green", true);
        RegisterMenuSlide(garage, -1, 1);
        RefreshGarageIcon();

        Button shop = Ui.Button(_menuRoot, "ShopButton", "SHOP", 204f, 78f, UiPalette.Button, UiPalette.Text, 20f, OpenCarShop, false, true);
        PlaceBR((RectTransform)shop.transform, -16f, 250f, 204f, 78f);
        StyleTileButton(shop, "tile_blue", "race_icons_coins", fontSize: 20f, iconSize: 36f, iconLeft: 14f);
        ApplyRacingFace(shop, "menu_button_blue", true);
        RegisterMenuSlide(shop, 1, 1);

        Button missions = Ui.Button(_menuRoot, "MissionsButton", "MISSIONS", 204f, 78f, UiPalette.Button, UiPalette.Text, 18f, OpenMissionsFromMenu, false, true);
        PlaceBL((RectTransform)missions.transform, 16f, 156f, 204f, 78f);
        StyleTileButton(missions, "tile_blue", "race_icons_missions", fontSize: 18f, iconSize: 32f, iconLeft: 9f);
        ApplyRacingFace(missions, "menu_button_blue", true);
        RegisterMenuSlide(missions, -1, 2);
        MakeBadge(missions.transform, out _missionsBadge, out _missionsBadgeText, UiPalette.Red, UiPalette.Text, 22);

        Button daily = Ui.Button(_menuRoot, "DailyButton", "DAILY REWARD", 204f, 78f, UiPalette.ButtonPrimary, UiPalette.ButtonTextDark, 17f, OpenDailyFromMenu, false, true);
        PlaceBR((RectTransform)daily.transform, -16f, 156f, 204f, 78f);
        StyleTileButton(daily, "tile_gold", "race_icons_gift", darkText: true, fontSize: 17f, iconSize: 34f, iconLeft: 8f);
        ApplyRacingFace(daily, "menu_button_amber", true);
        RegisterMenuSlide(daily, 1, 2);
        _dailyButton = daily;
        MakeBadge(daily.transform, out _dailyBadge, out _dailyBadgeText, UiPalette.Red, UiPalette.Text, 26);

        Button board = Ui.Button(_menuRoot, "LeaderboardButton", "RANKING", 204f, 68f, UiPalette.Button, UiPalette.Text, 18f, OpenLeaderboardFromMenu, false, true);
        PlaceBL((RectTransform)board.transform, 16f, 70f, 204f, 68f);
        StyleTileButton(board, "tile_blue", "race_icons_trophy", fontSize: 18f, iconSize: 32f, iconLeft: 12f);
        ApplyRacingFace(board, "menu_button_blue", true);
        RegisterMenuSlide(board, -1, 3);

        BuildCentralPlay();
        SuppressLegacyMenuControls();

        _menuRoot.gameObject.SetActive(false);
    }

    private void BuildCentralPlay()
    {
        // The original authored play icon still exists at Menu/Buttons/Play
        // in MainLevel. Use its exact sprite; no generated replacement art.
        Image original = null;
        if (MenuManager.instance != null)
        {
            Transform legacy = MenuManager.instance.transform.Find("Buttons/Play");
            if (legacy != null) original = legacy.GetComponent<Image>();
        }

        _menuPlayButton = Ui.Button(_menuRoot, "PlayButton", "PLAY", 240f, 240f,
            UiPalette.ButtonPrimary, UiPalette.ButtonTextDark, 40f, StartFromMenu, false, true);
        PlaceMC((RectTransform)_menuPlayButton.transform, 0f, 0f, 240f, 240f);
        if (original != null && original.sprite != null)
        {
            Image image = (Image)_menuPlayButton.targetGraphic;
            image.sprite = original.sprite;
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.color = new Color(original.color.r, original.color.g, original.color.b, 1f);
            Ui.SetButtonLabel(_menuPlayButton, string.Empty);
        }
        else
        {
            if (ApplyRacingFace(_menuPlayButton, "menu_play")) Ui.SetButtonLabel(_menuPlayButton, string.Empty);
            else StyleTileButton(_menuPlayButton, "tile_green", "play", fontSize: 34f, iconSize: 76f, iconLeft: 20f);
        }
        _menuPlayButton.transform.SetAsLastSibling();
    }

    private void StartFromMenu()
    {
        if (GameManager.gameState != GameState.Menu || _activeModal != ModalKind.None || GameManager.instance == null)
            return;

        if (_menuGroup != null)
        {
            _menuGroup.interactable = false;
            _menuGroup.blocksRaycasts = false;
        }
        // Keep the original MenuHide animation and all StartLevel state hooks.
        if (MenuManager.instance != null) MenuManager.instance.OnPlayButtonClick();
        else GameManager.instance.StartLevel();
    }

    private void SuppressLegacyMenuControls()
    {
        if (MenuManager.instance == null) return;
        Transform root = MenuManager.instance.transform.Find("Buttons");
        if (root == null) return;
        // The animator still owns this hierarchy (title, background and
        // result panels). Only disable the superseded controls/locked tiles.
        string[] names = { "Play", "Info", "Setting", "CarSelection", "Shop", "LockedLevel", "LockedLevel (1)" };
        foreach (string name in names)
        {
            Transform control = root.Find(name);
            if (control == null) continue;
            CanvasGroup group = control.GetComponent<CanvasGroup>();
            if (group == null) group = control.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
        }
    }

    private void RegisterMenuSlide(Button button, int side, int row)
    {
        RectTransform rect = (RectTransform)button.transform;
        _menuSlides.Add(new MenuSlideEntry { rect = rect, target = rect.anchoredPosition, side = side, row = row });
    }

    private void SetMenuVisible(bool visible)
    {
        if (_menuRoot == null) return;
        bool wasVisible = _menuRoot.gameObject.activeSelf;
        _menuRoot.gameObject.SetActive(visible);
        if (!visible)
        {
            _menuEntranceActive = false;
            _menuGroup.interactable = false;
            _menuGroup.blocksRaycasts = false;
            return;
        }

        _menuGroup.interactable = true;
        _menuGroup.blocksRaycasts = true;
        RefreshMenuLayout();
        if (!wasVisible)
        {
            _menuEntranceTime = 0f;
            _menuEntranceActive = true;
            UpdateMenuEntrance(0f);
        }
    }

    private void RefreshMenuLayout()
    {
        if (_menuRoot == null || !_menuRoot.gameObject.activeSelf || _safeArea == null) return;
        Vector2 available = _safeArea.rect.size;
        if (available.x <= 0f || available.y <= 0f || available == _menuLayoutSize) return;
        _menuLayoutSize = available;

        // Preserve the anchored corner layout on short/wide or notched
        // screens without modifying the gameplay HUD's canvas scaler.
        float scale = Mathf.Min(1f, Mathf.Min(available.x / CanvasWidth, available.y / 900f));
        scale = Mathf.Max(0.1f, scale);
        _menuRoot.localScale = Vector3.one * scale;
        _menuRoot.sizeDelta = available * (1f / scale - 1f);
    }

    private void UpdateMenuEntrance(float udt)
    {
        if (!_menuEntranceActive) return;
        _menuEntranceTime += udt;
        bool complete = true;
        foreach (MenuSlideEntry entry in _menuSlides)
        {
            float t = JuiceSettings.ReduceMotion ? 1f :
                Mathf.Clamp01((_menuEntranceTime - entry.row * MenuSlideStagger) / MenuSlideDuration);
            float ease = 1f - Mathf.Pow(1f - t, 3f);
            float travel = entry.rect.rect.width + Mathf.Abs(entry.target.x) + 60f;
            entry.rect.anchoredPosition = entry.target + Vector2.right * (entry.side * travel * (1f - ease));
            if (t < 1f) complete = false;
        }
        _menuEntranceActive = !complete;
    }

    private void RefreshBestChip()
    {
        if (_bestChipDigits != null)
        {
            _bestChipDigits.text = LeaderboardSystem.GetBestScore().ToString("N0", CultureInfo.InvariantCulture);
        }
        RefreshGarageIcon();
    }

    /// <summary>Uses the currently equipped car sprite as the Garage button icon.</summary>
    private void RefreshGarageIcon()
    {
        if (_menuRoot == null) return;
        Transform garageT = _menuRoot.Find("GarageButton");
        if (garageT == null) return;
        Button button = garageT.GetComponent<Button>();
        if (button == null) return;
        CarData data = GameManager.instance != null ? GameManager.instance.GetCarData(GameManager.selectedCarIndex) : null;
        Sprite carSprite = data != null ? data.CarSprite : null;
        if (carSprite != null) _garageIcon = SetButtonCustomIcon(button, carSprite, 58f, 2f, 3f);
    }

    private void RefreshMenuBadges()
    {
        int claimable = MissionControler.ClaimableCount + DailyMissionSystem.ClaimableCount;
        if (_missionsBadge != null)
        {
            bool show = claimable > 0;
            if (_missionsBadge.gameObject.activeSelf != show) _missionsBadge.gameObject.SetActive(show);
            if (_missionsBadgeText != null) _missionsBadgeText.text = claimable > 9 ? "9+" : claimable.ToString(CultureInfo.InvariantCulture);
        }
        if (_dailyBadge != null)
        {
            bool show = !DailyRewardSystem.ClaimedToday;
            if (_dailyBadge.gameObject.activeSelf != show) _dailyBadge.gameObject.SetActive(show);
            if (_dailyBadgeText != null) _dailyBadgeText.text = "!";
        }
    }

    private void UpdateDailyBadgePulse()
    {
        bool animate = !JuiceSettings.ReduceMotion && _menuRoot != null && _menuRoot.gameObject.activeSelf;
        float s = animate ? 1f + 0.1f * Mathf.Sin(Time.unscaledTime * 5.2f) : 1f;
        if (_dailyBadge != null && _dailyBadge.gameObject.activeSelf) _dailyBadge.localScale = new Vector3(s, s, 1f);
        if (_missionsBadge != null && _missionsBadge.gameObject.activeSelf)
        {
            float ms = animate ? 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 5.2f + 1.4f) : 1f;
            _missionsBadge.localScale = new Vector3(ms, ms, 1f);
        }

        // A gentle heartbeat on today's reward card while the daily modal is open.
        if (_activeModal == ModalKind.Daily && _dailyCards != null && !DailyRewardSystem.ClaimedToday)
        {
            int today = DailyRewardSystem.ActiveIndex;
            float pulse = JuiceSettings.ReduceMotion ? 1f : 1f + 0.035f * Mathf.Sin(Time.unscaledTime * 5f);
            for (int i = 0; i < _dailyCards.Length; i++)
            {
                DailyCard card = _dailyCards[i];
                if (card == null || card.root == null) continue;
                float scale = i == today ? pulse : 1f;
                card.root.localScale = new Vector3(scale, scale, 1f);
            }
        }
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

    private void OpenMissionsFromMenu()
    {
        Sfx.PlayClick();
        _missionsTab = MissionsTabDaily;
        _lastCountdownSeconds = -1;
        RefreshMissionsModal();
        ShowModal(ModalKind.Missions);
    }

    private void OpenDailyFromMenu()
    {
        Sfx.PlayClick();
        RefreshDailyModal();
        ShowModal(ModalKind.Daily);
        if (!DailyRewardSystem.ClaimedToday)
            ShowRewardBanner("popup_reward_ready", "REWARD READY", "+" + DailyRewardSystem.Reward(DailyRewardSystem.ActiveIndex) + " COINS");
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
        _nitroVignette = CreateVignetteImage("NitroVignette", UiPalette.Cyan);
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

        PursuitDirector director = PursuitDirector.instance;
        bool rushing = director != null && director.IsRushActive && !IsPaused
            && GameManager.gameState == GameState.Play;
        _nitroVignetteAlpha = Mathf.MoveTowards(_nitroVignetteAlpha, rushing ? 1f : 0f, 5f * udt);
        float nitroPulse = JuiceSettings.ReduceMotion ? 0.5f : 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 10f);
        SetImageAlpha(_nitroVignette, _nitroVignetteAlpha * (0.13f + 0.09f * nitroPulse));
    }

    // =======================================================================
    //  Popups (bigger display text, glow, shadow, bounce and spark burst)
    // =======================================================================
    private void UpdatePopupTravel()
    {
        Vector2 half = _popupLayer.rect.size * 0.5f;
        if (half.x < 1f || half.y < 1f) half = new Vector2(CanvasWidth * 0.5f, CanvasHeight * 0.5f);
        _popupTravel = new Vector2(Mathf.Max(0f, half.x - 235f), Mathf.Max(0f, half.y - 150f));
    }

    private static float EaseOutBack(float u)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float x = u - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }

    private void BuildPopupLayer()
    {
        _popups = new PopupEntry[PopupPoolSize];
        for (int i = 0; i < PopupPoolSize; i++)
        {
            RectTransform root = Ui.Rect("Popup_" + i, _popupLayer);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(440f, 110f);
            root.anchoredPosition = Vector2.zero;
            root.gameObject.SetActive(false);

            PopupEntry entry = new PopupEntry { rt = root, active = false };

            Sprite burst = UiArt.Get("glow_burst");
            entry.burstGlow = burst != null;
            RectTransform glowRt = NewMC(root, "Glow", 0f, 0f, burst != null ? 218f : 380f, burst != null ? 200f : 132f);
            entry.glow = Ui.AddImage(glowRt, burst != null ? burst : UiSprites.SoftCircle, new Color(1f, 0.82f, 0.25f, 0.4f), false, Image.Type.Simple);

            for (int j = 0; j < PopupSparkCount; j++)
            {
                RectTransform srt = Ui.Rect("Spark_" + j, root);
                srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0.5f);
                srt.pivot = new Vector2(0.5f, 0.5f);
                srt.anchoredPosition = Vector2.zero;
                Sprite sparkArt = UiArt.Get(j % 2 == 0 ? "sparkle" : "sparkle_thin");
                float sparkSize = sparkArt != null ? 24f : 13f;
                srt.sizeDelta = new Vector2(sparkSize, sparkSize);
                Image simg = Ui.AddImage(srt, sparkArt != null ? sparkArt : (j % 2 == 0 ? UiSprites.Circle : UiSprites.RoundedSmall), new Color(1f, 1f, 1f, 0f), false, Image.Type.Simple);
                srt.gameObject.SetActive(false);
                entry.sparks[j] = simg;
                entry.sparkRts[j] = srt;
            }

            entry.art = Ui.AddImage(NewMC(root, "Wordmark", 0f, 0f, 330f, 90f), null, Color.white, false, Image.Type.Simple);
            entry.art.preserveAspect = true;
            entry.art.enabled = false;
            entry.shadow = Ui.Text(root, "Shadow", "", 40f, new Color(0f, 0f, 0f, 0.6f), TextAlignmentOptions.Center, true, false, false);
            entry.shadow.rectTransform.anchorMin = entry.shadow.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            entry.shadow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            entry.shadow.rectTransform.anchoredPosition = new Vector2(0f, -5f);
            entry.shadow.rectTransform.sizeDelta = new Vector2(440f, 110f);

            entry.text = Ui.Text(root, "Text", "", 40f, UiPalette.Gold, TextAlignmentOptions.Center, true, false, false);
            entry.text.rectTransform.anchorMin = entry.text.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            entry.text.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            entry.text.rectTransform.anchoredPosition = Vector2.zero;
            entry.text.rectTransform.sizeDelta = new Vector2(440f, 110f);

            _popups[i] = entry;
        }
        UpdatePopupTravel();
    }

    private void UpdatePopups(float udt)
    {
        if (_popups == null) return;
        bool reduce = JuiceSettings.ReduceMotion;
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

            float fadeIn = Mathf.Clamp01(p.age / 0.08f);
            float fadeOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1f, t));
            float alphaMul = fadeIn * fadeOut;

            // Eased rise with a gentle sway.
            float riseT = 1f - Mathf.Pow(1f - t, 2.2f);
            float sway = reduce ? 0f : Mathf.Sin(p.age * 5.5f + p.seed) * 12f * t;
            Vector2 pos = p.start + new Vector2(sway, p.rise * riseT);
            p.rt.anchoredPosition = new Vector2(Mathf.Clamp(pos.x, -_popupTravel.x, _popupTravel.x),
                Mathf.Clamp(pos.y, -_popupTravel.y, _popupTravel.y));

            // Overshoot pop-in, then a subtle breathing scale.
            float scale;
            if (reduce) scale = 1f;
            else if (p.age < 0.24f) scale = 0.35f + 0.65f * EaseOutBack(Mathf.Clamp01(p.age / 0.24f));
            else scale = 1f + 0.035f * Mathf.Sin((p.age - 0.24f) * 9f) * (1f - t);
            p.rt.localScale = new Vector3(scale, scale, 1f);

            float rot = reduce || p.art.enabled ? 0f : Mathf.Sin(p.age * 11f + p.seed * 1.7f) * 4.5f * (1f - t * 0.65f);
            p.rt.localRotation = Quaternion.Euler(0f, 0f, rot);

            Color mc = p.mainColor;
            mc.a = alphaMul;
            p.art.color = new Color(1f, 1f, 1f, alphaMul);
            p.text.color = mc;
            p.shadow.color = new Color(0f, 0f, 0f, 0.6f * alphaMul);

            Color gc = p.mainColor;
            if (p.burstGlow)
            {
                gc = Color.Lerp(p.mainColor, Color.white, 0.25f);
                gc.a = (0.26f + 0.08f * Mathf.Sin(p.age * 10f + p.seed)) * alphaMul;
                float bs = 0.94f + (reduce ? 0f : 0.1f * Mathf.Sin(p.age * 8f + p.seed));
                p.glow.rectTransform.localScale = new Vector3(bs, bs, 1f);
                p.glow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, reduce ? 0f : p.age * 58f + p.seed * 37f);
            }
            else
            {
                gc.a = (0.32f + 0.1f * Mathf.Sin(p.age * 10f + p.seed)) * alphaMul;
                float gs = 1f + (reduce ? 0f : 0.07f * Mathf.Sin(p.age * 8f + p.seed));
                p.glow.rectTransform.localScale = new Vector3(gs, gs, 1f);
            }
            if (p.art.enabled) gc.a *= 0.35f;
            p.glow.color = gc;

            // Radiating spark burst.
            float sparkLife = Mathf.Min(0.6f, p.life * 0.5f);
            float sparkT = p.age / sparkLife;
            int sparkCount = reduce ? 0 : p.art.enabled ? 3 : PopupSparkCount;
            for (int j = 0; j < PopupSparkCount; j++)
            {
                Image sp = p.sparks[j];
                RectTransform srt = p.sparkRts[j];
                if (sp == null || srt == null) continue;
                bool on = j < sparkCount && sparkT < 1f;
                if (sp.gameObject.activeSelf != on) sp.gameObject.SetActive(on);
                if (!on) continue;

                float ang = (j / (float)sparkCount) * Mathf.PI * 2f + p.seed * 1.9f;
                float se = 1f - Mathf.Pow(1f - sparkT, 3f);
                float dist = Mathf.Lerp(34f, reduce ? 80f : 146f, se);
                srt.anchoredPosition = new Vector2(Mathf.Cos(ang) * dist * 1.15f, Mathf.Sin(ang) * dist * 0.62f);
                float ss = Mathf.Lerp(1.25f, 0.3f, sparkT);
                srt.localScale = new Vector3(ss, ss, 1f);
                Color sc = Color.Lerp(Color.white, p.mainColor, 0.35f);
                sc.a = (1f - sparkT) * 0.95f * alphaMul;
                sp.color = sc;
                srt.localRotation = Quaternion.Euler(0f, 0f, reduce ? 0f : (ang * Mathf.Rad2Deg + p.age * 160f));
            }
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
            rt.sizeDelta = new Vector2(12f, 8f);
            Image img = Ui.AddImage(rt, UiSprites.RoundedSmall, Color.white, false, Image.Type.Simple);
            rt.gameObject.SetActive(false);
            _confetti[i] = new ConfettiEntry { rt = rt, image = img, active = false };
        }

        _unlockBannerRoot = Ui.Card(_fxLayer, "UnlockBanner", new Color(0.1f, 0.135f, 0.23f, 0.97f), UiPalette.Gold, 2.5f);
        PlaceTC(_unlockBannerRoot, 0f, BannerTopY, 560f, 112f);
        _unlockBannerGroup = _unlockBannerRoot.gameObject.AddComponent<CanvasGroup>();
        _unlockBannerGroup.alpha = 0f;
        _unlockBannerGroup.interactable = false;
        _unlockBannerGroup.blocksRaycasts = false;

        AddArt(_unlockBannerRoot, "star_gold", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-168f, -31f), new Vector2(28f, 28f));
        AddArt(_unlockBannerRoot, "star_gold", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(168f, -31f), new Vector2(28f, 28f));
        _unlockBannerTitle = Ui.Text(_unlockBannerRoot, "Title", "NEW CAR UNLOCKED", 22f, UiPalette.Gold, TextAlignmentOptions.Center, false, true);
        PlaceTC(_unlockBannerTitle.rectTransform, 0f, -16f, 500f, 30f);
        _unlockBannerArt = Ui.AddImage(NewTC(_unlockBannerRoot, "Wordmark", 0f, -4f, 300f, 52f), null, Color.white, false, Image.Type.Simple);
        _unlockBannerArt.preserveAspect = true;
        _unlockBannerName = Ui.Text(_unlockBannerRoot, "Name", "", 40f, UiPalette.Text, TextAlignmentOptions.Center, false, true);
        PlaceTC(_unlockBannerName.rectTransform, 0f, -50f, 520f, 52f);
        DisableRaycasts(_unlockBannerRoot.gameObject);
        _unlockBannerRoot.gameObject.SetActive(false);

        _phaseBannerRoot = Ui.Card(_fxLayer, "PhaseBanner", new Color(0.06f, 0.085f, 0.16f, 0.97f), UiPalette.Gold, 2.5f);
        PlaceTC(_phaseBannerRoot, 0f, PhaseBannerY, PhaseBannerWidth, PhaseBannerHeight);
        _phaseBannerGroup = _phaseBannerRoot.gameObject.AddComponent<CanvasGroup>();
        _phaseBannerGroup.alpha = 0f;
        _phaseBannerGroup.interactable = false;
        _phaseBannerGroup.blocksRaycasts = false;
        AddArt(_phaseBannerRoot, "star_gold", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-238f, -30f), new Vector2(26f, 26f));
        AddArt(_phaseBannerRoot, "star_gold", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(238f, -30f), new Vector2(26f, 26f));
        _phaseBannerTitle = Ui.Text(_phaseBannerRoot, "Title", "", 28f, UiPalette.Gold, TextAlignmentOptions.Center, false, true);
        PlaceTC(_phaseBannerTitle.rectTransform, 0f, -12f, 520f, 40f);
        _phaseBannerSub = Ui.Text(_phaseBannerRoot, "Sub", "", 21f, UiPalette.Cyan, TextAlignmentOptions.Center, false, true);
        PlaceTC(_phaseBannerSub.rectTransform, 0f, -54f, 520f, 30f);
        Sprite levelWordmark = RacingArt.Get("popup_level_up");
        if (levelWordmark != null)
        {
            Image art = Ui.AddImage(NewTC(_phaseBannerRoot, "LevelUpArt", 0f, -2f, 260f, 43f), levelWordmark, Color.white, false, Image.Type.Simple);
            art.preserveAspect = true;
            PlaceTC(_phaseBannerTitle.rectTransform, 0f, -44f, 520f, 29f);
            PlaceTC(_phaseBannerSub.rectTransform, 0f, -74f, 520f, 26f);
        }
        DisableRaycasts(_phaseBannerRoot.gameObject);
        _phaseBannerRoot.gameObject.SetActive(false);
    }

    private void UpdatePhaseBanner(float udt)
    {
        if (_phaseBannerTime < 0f || _phaseBannerRoot == null) return;
        _phaseBannerTime += udt;
        float enter = Mathf.Clamp01(_phaseBannerTime / PhaseBannerEnter);
        float exit = Mathf.Clamp01((_phaseBannerTime - (PhaseBannerEnter + PhaseBannerHold)) / PhaseBannerExit);
        float ease = 1f - Mathf.Pow(1f - enter, 3f);
        _phaseBannerGroup.alpha = ease * (1f - exit);
        _phaseBannerRoot.anchoredPosition = new Vector2(0f, PhaseBannerY + (1f - ease) * 30f);
        float scale = JuiceSettings.ReduceMotion ? 1f : Mathf.Lerp(0.86f, 1f, ease) * (1f - 0.06f * exit);
        _phaseBannerRoot.localScale = Vector3.one * scale;
        if (exit >= 1f)
        {
            _phaseBannerTime = -1f;
            _phaseBannerRoot.gameObject.SetActive(false);
        }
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

            float x = UnityEngine.Random.Range(-330f, 330f);
            float y = UnityEngine.Random.Range(240f, 330f);
            entry.pos = new Vector2(x, y);
            entry.vel = new Vector2(UnityEngine.Random.Range(-180f, 180f) - x * 0.22f, UnityEngine.Random.Range(-320f, -90f));
            entry.width = UnityEngine.Random.Range(10f, 16f);
            entry.height = UnityEngine.Random.Range(7f, 12f);
            entry.rot = UnityEngine.Random.Range(0f, 360f);
            entry.rotSpeed = JuiceSettings.ReduceMotion ? 0f : UnityEngine.Random.Range(-420f, 420f);
            entry.age = 0f;
            entry.life = UnityEngine.Random.Range(1.7f, 2.6f);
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
        _unlockBannerRoot.anchoredPosition = new Vector2(0f, BannerTopY + (1f - ease) * 40f);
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
        BuildMissions();
        BuildDaily();
        // All modal roots stay active while their children are constructed (TMP needs an
        // active canvas hierarchy to build its material/canvas renderer), then are hidden.
        for (int i = 0; i < AllModals.Length; i++) SetModalVisible(AllModals[i], false);
        _activeModal = ModalKind.None;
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
        panel = Ui.Rect("Panel", root);
        PlaceMC(panel, center.x, center.y, width, height);
        Image panelImg = Ui.AddImage(panel, UiSprites.Rounded, UiPalette.Ink2, true, Image.Type.Sliced);
        ApplyPanelArt(panelImg);
        return root;
    }

    private static readonly ModalKind[] AllModals =
    {
        ModalKind.Results, ModalKind.Pause, ModalKind.HowTo,
        ModalKind.Leaderboard, ModalKind.Settings, ModalKind.Shop,
        ModalKind.Missions, ModalKind.Daily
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
            case ModalKind.Missions: return _missionsRoot;
            case ModalKind.Daily: return _dailyRoot;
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
            case ModalKind.Missions: return _missionsGroup;
            case ModalKind.Daily: return _dailyGroup;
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
            case ModalKind.Missions: return _missionsPanel;
            case ModalKind.Daily: return _dailyPanel;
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
        if (panel != null) panel.localScale = Vector3.one * ModalFit(panel) * ModalPopStartScale;
    }

    private void HideModal()
    {
        for (int i = 0; i < AllModals.Length; i++) SetModalVisible(AllModals[i], false);
        _activeModal = ModalKind.None;
        _modalT = 1f;
        _settingsReturn = ModalKind.None;
        _leaderboardReturn = ModalKind.None;
        _shopReturn = ModalKind.None;
        StopShopAnimations();
    }

    private float ModalFit(RectTransform panel)
    {
        if (panel == null || _safeArea == null) return 1f;
        Vector2 available = _safeArea.rect.size - new Vector2(24f, 24f);
        if (available.x <= 0f || available.y <= 0f) return 1f;
        return Mathf.Clamp(Mathf.Min(available.x / Mathf.Max(1f, panel.rect.width),
            available.y / Mathf.Max(1f, panel.rect.height)), 0.1f, 1f);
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
                panel.localScale = Vector3.one * ModalFit(panel) * scale;
            }
        }
        else
        {
            group.alpha = 1f;
            if (panel != null) panel.localScale = Vector3.one * ModalFit(panel);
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
        if (panel != null) panel.localScale = Vector3.one * ModalFit(panel);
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
        _resultsRoot = CreateModalRoot("ResultsModal", 680f, 920f, Vector2.zero, out _resultsGroup, out _resultsPanel);

        RectTransform ribbon = NewTC(_resultsPanel, "Ribbon", 0f, 8f, 386f, 100f);
        _resultRibbonImage = Ui.AddImage(ribbon, UiArt.Get("ribbon_red"), Color.white, false, Image.Type.Simple);
        _resultRibbonText = Ui.Text(ribbon, "Text", "RUN COMPLETE", 24f, UiPalette.Text, TextAlignmentOptions.Center, false, true);
        if (_resultRibbonImage.sprite != null)
        {
            _resultRibbonImage.preserveAspect = true;
            _resultRibbonText.rectTransform.Stretch(10f, 30f, 10f, 16f);
            OutlineText(_resultRibbonText, 0.22f);
        }
        else
        {
            _resultRibbonImage.sprite = UiSprites.Rounded;
            _resultRibbonImage.type = Image.Type.Sliced;
            _resultRibbonImage.color = UiPalette.Gold;
            _resultRibbonText.rectTransform.Stretch();
            _resultRibbonText.color = UiPalette.ButtonTextDark;
        }
        DisableRaycasts(ribbon.gameObject);

        TextMeshProUGUI scoreLabel = Ui.Text(_resultsPanel, "ScoreLabel", "FINAL SCORE", 16f, UiPalette.Muted, TextAlignmentOptions.Center, false, true);
        PlaceTC(scoreLabel.rectTransform, 0f, -92f, 340f, 22f);

        _resultScoreText = Ui.Text(_resultsPanel, "ScoreValue", "0", 112f, UiPalette.Gold, TextAlignmentOptions.Center, true);
        PlaceTC(_resultScoreText.rectTransform, 0f, -112f, 600f, 116f);

        _resultRankText = Ui.Text(_resultsPanel, "Rank", "", 19f, UiPalette.Gold, TextAlignmentOptions.Center, false, true);
        PlaceTC(_resultRankText.rectTransform, 0f, -230f, 600f, 28f);

        string[] labels = { "DISTANCE", "BEST CHAIN", "BEST DRIFT", "TIME" };
        for (int i = 0; i < 4; i++)
        {
            float x = -240f + i * 160f;
            RectTransform box = Ui.Card(_resultsPanel, "Stat_" + labels[i], new Color(1f, 1f, 1f, 0.055f), UiPalette.Border, 1.5f);
            PlaceTC(box, x, -276f, 150f, 96f);
            TextMeshProUGUI label = Ui.Text(box, "Label", labels[i], 13f, UiPalette.Muted, TextAlignmentOptions.Center, false, true);
            PlaceTC(label.rectTransform, 0f, -13f, 136f, 20f);
            _resultStatValues[i] = Ui.Text(box, "Value", "0", 30f, UiPalette.Text, TextAlignmentOptions.Center, false, true);
            PlaceTC(_resultStatValues[i].rectTransform, 0f, -40f, 140f, 44f);
        }

        // --- Run reward + rewarded-ad double ---------------------------------
        RectTransform rewardCard = Ui.Card(_resultsPanel, "RewardCard", new Color(1f, 0.82f, 0.25f, 0.1f), new Color(1f, 0.82f, 0.25f, 0.4f), 2f);
        PlaceTC(rewardCard, 0f, -398f, 620f, 132f);
        TextMeshProUGUI rewardTitle = Ui.Text(rewardCard, "RewardTitle", "RUN REWARD", 15f, UiPalette.Muted, TextAlignmentOptions.Left, false, true);
        PlaceTL(rewardTitle.rectTransform, 22f, -14f, 260f, 22f);
        RectTransform rewardIconRt = NewTL(rewardCard, "RewardIcon", 16f, -48f, 60f, 68f);
        Image rewardBill = Ui.AddImage(rewardIconRt, UiArt.Get("banknote"), Color.white, false, Image.Type.Simple);
        rewardBill.preserveAspect = true;
        if (rewardBill.sprite == null) rewardIconRt.gameObject.SetActive(false);
        _resultRewardValue = Ui.Text(rewardCard, "RewardValue", "+0 COINS", 34f, UiPalette.Gold, TextAlignmentOptions.Left, true);
        PlaceTL(_resultRewardValue.rectTransform, 80f, -52f, 200f, 58f);

        _resultDoubleButton = Ui.Button(rewardCard, "DoubleButton", "DOUBLE REWARD", 320f, 84f, UiPalette.ButtonPrimary, UiPalette.ButtonTextDark, 25f, HandleDoubleRewardClick, false, true);
        PlaceTR((RectTransform)_resultDoubleButton.transform, -14f, -24f, 320f, 84f);
        _resultDoubleIcon = StyleTileButton(_resultDoubleButton, "tile_gold", "ad", darkText: true, iconSize: 40f, iconLeft: 12f, outline: 0.18f);
        _resultDoubleLabel = _resultDoubleButton.GetComponentInChildren<TextMeshProUGUI>();
        if (_resultDoubleLabel != null)
        {
            // Reserve the left strip for the film icon so the two-line label never touches it.
            _resultDoubleLabel.rectTransform.offsetMin = new Vector2(58f, 6f);
            _resultDoubleLabel.rectTransform.offsetMax = new Vector2(-8f, 2f);
        }

        _resultStatusText = Ui.Text(_resultsPanel, "RewardStatus", "", 17f, UiPalette.Amber, TextAlignmentOptions.Center, false, true);
        PlaceTC(_resultStatusText.rectTransform, 0f, -540f, 620f, 28f);

        _resultMetaText = Ui.Text(_resultsPanel, "Meta", "", 16f, UiPalette.Muted, TextAlignmentOptions.Center, false, false);
        PlaceTC(_resultMetaText.rectTransform, 0f, -572f, 620f, 26f);

        Button garage = Ui.Button(_resultsPanel, "GarageButton", "GARAGE", 300f, 68f, new Color(0.17f, 0.23f, 0.4f, 1f), UiPalette.Text, 20f, OpenShopFromResults, false, true);
        PlaceBC((RectTransform)garage.transform, -162f, 162f, 300f, 68f);
        StyleTileButton(garage, "tile_blue", null, fontSize: 21f, border: 26f);
        _resultGarageButton = garage;

        Button board = Ui.Button(_resultsPanel, "LeaderboardButton", "LEADERBOARD", 300f, 68f, new Color(0.17f, 0.23f, 0.4f, 1f), UiPalette.Text, 20f, OpenLeaderboardFromResults, false, true);
        PlaceBC((RectTransform)board.transform, 162f, 162f, 300f, 68f);
        StyleTileButton(board, "tile_blue", "trophy", fontSize: 20f, iconSize: 34f, iconLeft: 14f, border: 26f);

        Button retry = Ui.Button(_resultsPanel, "RetryButton", "RETRY", 480f, 86f, UiPalette.ButtonPrimary, UiPalette.ButtonTextDark, 32f, RestartRun, false, true);
        PlaceBC((RectTransform)retry.transform, 0f, 44f, 480f, 86f);
        StyleTileButton(retry, "tile_green", "retry", fontSize: 32f, iconSize: 44f, iconLeft: 36f);
    }

    /// <summary>Puts the equipped car's sprite on the results Garage button.</summary>
    private void RefreshResultsGarageIcon()
    {
        if (_resultGarageButton == null) return;
        CarData data = GameManager.instance != null ? GameManager.instance.GetCarData(GameManager.selectedCarIndex) : null;
        if (data != null && data.CarSprite != null)
        {
            SetButtonCustomIcon(_resultGarageButton, data.CarSprite, 74f, 12f, 3f);
        }
    }

    private static int ComputeBaseRunReward(RunSummary summary)
    {
        if (summary == null) return 0;
        int raw = summary.score / 80 + summary.distanceMeters / 150;
        return Mathf.Clamp(Mathf.Max(5, raw), 5, 300);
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

            // Grant the base run reward exactly once per run summary.
            _resultsBaseReward = ComputeBaseRunReward(_resultsSummary);
            _resultsRewardGranted = false;
            _resultsDoubleClaimed = false;
            _resultsDoubleBusy = false;
            _resultsStatusTimer = 0f;
            if (_resultStatusText != null) _resultStatusText.text = string.Empty;
            if (_resultsBaseReward > 0)
            {
                GameManager.AddMoney(_resultsBaseReward, true);
                _resultsRewardGranted = true;
            }

            FillResultsContent();
            RefreshResultsGarageIcon();
            RefreshDoubleRewardUI();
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
        else
        {
            RefreshDoubleRewardUI();
            if (_resultsRoot != null && !_resultsRoot.gameObject.activeSelf)
            {
                ShowModal(ModalKind.Results);
            }
        }
    }

    private void RefreshDoubleRewardUI()
    {
        if (_resultRewardValue != null)
        {
            int coins = _resultsDoubleClaimed ? _resultsBaseReward * 2 : _resultsBaseReward;
            _resultRewardValue.text = "+" + coins.ToString(CultureInfo.InvariantCulture) + " COINS";
            _resultRewardValue.color = _resultsDoubleClaimed ? UiPalette.Green : UiPalette.Gold;
        }
        if (_resultDoubleButton == null) return;

        if (_resultsDoubleClaimed)
        {
            Ui.SetButtonLabel(_resultDoubleButton, "<size=25>DOUBLED!</size>\n<size=15>BONUS ADDED TO WALLET</size>");
            SetTileState(_resultDoubleButton, "tile_grey", UiPalette.ButtonGood, UiPalette.Green);
            if (_resultDoubleLabel != null) _resultDoubleLabel.color = UiPalette.Green;
            if (_resultDoubleIcon != null) _resultDoubleIcon.gameObject.SetActive(false);
            _resultDoubleButton.interactable = false;
        }
        else if (_resultsDoubleBusy)
        {
            Ui.SetButtonLabel(_resultDoubleButton, "LOADING AD...");
            SetTileState(_resultDoubleButton, "tile_grey", UiPalette.ButtonMuted, UiPalette.Muted);
            if (_resultDoubleLabel != null) _resultDoubleLabel.color = UiPalette.Muted;
            if (_resultDoubleIcon != null)
            {
                _resultDoubleIcon.gameObject.SetActive(true);
                _resultDoubleIcon.color = new Color(1f, 1f, 1f, 0.45f);
            }
            _resultDoubleButton.interactable = false;
        }
        else
        {
            Ui.SetButtonLabel(_resultDoubleButton,
                "<size=25>DOUBLE REWARD</size>\n<size=15>WATCH AD  •  +" + _resultsBaseReward.ToString(CultureInfo.InvariantCulture) + " COINS</size>");
            SetTileState(_resultDoubleButton, "tile_gold", UiPalette.ButtonPrimary, DarkTileText);
            if (_resultDoubleLabel != null) _resultDoubleLabel.color = DarkTileText;
            if (_resultDoubleIcon != null)
            {
                _resultDoubleIcon.gameObject.SetActive(true);
                _resultDoubleIcon.color = Color.white;
            }
            _resultDoubleButton.interactable = _resultsRewardGranted && _resultsBaseReward > 0;
        }
    }

    private void SetResultsStatus(string message, Color color)
    {
        if (_resultStatusText == null) return;
        _resultStatusText.text = message;
        _resultStatusText.color = color;
        _resultsStatusTimer = ResultsStatusDuration;
    }

    private void UpdateResultsStatus(float udt)
    {
        if (_resultsStatusTimer <= 0f) return;
        _resultsStatusTimer -= udt;
        if (_resultsStatusTimer > 0f) return;
        _resultsStatusTimer = 0f;
        if (_resultStatusText != null) _resultStatusText.text = string.Empty;
    }

    private void HandleDoubleRewardClick()
    {
        if (_resultsDoubleBusy || _resultsDoubleClaimed || !_resultsRewardGranted) return;
        if (AdvertiseManager.instance == null)
        {
            Sfx.PlayDeny();
            SetResultsStatus("NO AD AVAILABLE RIGHT NOW", UiPalette.Amber);
            return;
        }
        Sfx.PlayClick();
        _resultsDoubleBusy = true;
        RefreshDoubleRewardUI();
        AdvertiseManager.instance.RequestRewarded(AdPlacement.DoubleRunReward, HandleDoubleRewardResult);
        // The request may complete synchronously (Editor / no fill); keep the UI in sync.
        if (_resultsDoubleBusy) RefreshDoubleRewardUI();
    }

    private void HandleDoubleRewardResult(bool success)
    {
        _resultsDoubleBusy = false;
        if (success && !_resultsDoubleClaimed && _resultsBaseReward > 0)
        {
            _resultsDoubleClaimed = true;
            GameManager.AddMoney(_resultsBaseReward, true);
            Sfx.PlayUnlock();
            if (!JuiceSettings.ReduceMotion) EmitConfetti(36);
            if (_activeModal == ModalKind.Results) ShowRewardBanner("popup_ad_reward", "AD REWARD", "+" + _resultsBaseReward + " COINS");
            SetResultsStatus("DOUBLE REWARD  +" + _resultsBaseReward.ToString(CultureInfo.InvariantCulture) + " COINS", UiPalette.Gold);
        }
        else
        {
            Sfx.PlayDeny();
            SetResultsStatus("NO AD AVAILABLE RIGHT NOW", UiPalette.Amber);
        }
        RefreshDoubleRewardUI();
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

        Sprite wordmark = RacingArt.Get(summary.isNewBest ? "popup_new_record" : "popup_run_over");
        _resultRibbonText.enabled = wordmark == null;
        _resultRibbonImage.sprite = wordmark != null ? wordmark : UiArt.Get("ribbon_red");
        if (wordmark != null)
        {
            _resultRibbonImage.type = Image.Type.Simple;
            _resultRibbonImage.preserveAspect = true;
            _resultRibbonImage.color = Color.white;
        }
        else if (_resultRibbonImage.sprite == null || _resultRibbonImage.sprite.name != "ribbon_red")
        {
            // Flat fallback when the ribbon art is unavailable.
            _resultRibbonImage.sprite = UiSprites.Rounded;
            _resultRibbonImage.type = Image.Type.Sliced;
            _resultRibbonImage.preserveAspect = false;
            _resultRibbonText.rectTransform.Stretch();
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
        }
        else
        {
            // Illustrated ribbon: warm tint for a new record, neutral otherwise.
            if (summary.isNewBest)
            {
                _resultRibbonText.text = "NEW PERSONAL BEST!";
                _resultRibbonImage.color = new Color(1f, 0.95f, 0.66f, 1f);
                _resultRibbonText.color = UiPalette.Gold;
            }
            else if (summary.isTop10)
            {
                _resultRibbonText.text = "TOP 10 FINISH";
                _resultRibbonImage.color = Color.white;
                _resultRibbonText.color = UiPalette.Cyan;
            }
            else
            {
                _resultRibbonText.text = "RUN COMPLETE";
                _resultRibbonImage.color = new Color(0.86f, 0.88f, 0.96f, 1f);
                _resultRibbonText.color = UiPalette.Text;
            }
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
        _pauseRoot = CreateModalRoot("PauseModal", 560f, 540f, Vector2.zero, out _pauseGroup, out _pausePanel);

        AddArt(_pausePanel, "star_gold", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-132f, -52f), new Vector2(30f, 30f));
        AddArt(_pausePanel, "star_gold", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(132f, -52f), new Vector2(30f, 30f));
        TextMeshProUGUI title = Ui.Text(_pausePanel, "Title", "PAUSED", 42f, UiPalette.Text, TextAlignmentOptions.Center, false, true);
        PlaceTC(title.rectTransform, 0f, -26f, 480f, 56f);
        AddWordmark(title, "popup_paused");

        _pauseSummaryText = Ui.Text(_pausePanel, "Summary", "", 18f, UiPalette.Gold, TextAlignmentOptions.Center, false, true);
        PlaceTC(_pauseSummaryText.rectTransform, 0f, -94f, 520f, 28f);

        Button resume = Ui.Button(_pausePanel, "ResumeButton", "RESUME", 420f, 76f, UiPalette.ButtonPrimary, UiPalette.ButtonTextDark, 24f, ResumeGame, false, true);
        PlaceTC((RectTransform)resume.transform, 0f, -142f, 420f, 76f);
        StyleTileButton(resume, "tile_green", "play", fontSize: 26f, iconSize: 38f, iconLeft: 64f);

        Button settings = Ui.Button(_pausePanel, "SettingsButton", "SETTINGS", 420f, 68f, new Color(0.17f, 0.23f, 0.4f, 1f), UiPalette.Text, 20f, OpenSettingsFromPause, false, true);
        PlaceTC((RectTransform)settings.transform, 0f, -234f, 420f, 68f);
        StyleTileButton(settings, "tile_blue", "cog", fontSize: 23f, iconSize: 34f, iconLeft: 66f);

        Button restart = Ui.Button(_pausePanel, "RestartButton", "RESTART RUN", 420f, 68f, UiPalette.ButtonDanger, UiPalette.Text, 20f, RestartRun, false, true);
        PlaceTC((RectTransform)restart.transform, 0f, -318f, 420f, 68f);
        StyleTileButton(restart, "tile_grey", "retry", fontSize: 23f, iconSize: 36f, iconLeft: 58f);

        TextMeshProUGUI hint = Ui.Text(_pausePanel, "Hint", "Score is safe while paused  •  ESC to resume", 16f, UiPalette.Muted, TextAlignmentOptions.Center, false, false);
        PlaceTC(hint.rectTransform, 0f, -414f, 520f, 26f);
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
        _settingsRoot = CreateModalRoot("SettingsModal", 660f, 800f, Vector2.zero, out _settingsGroup, out _settingsPanel);

        TextMeshProUGUI title = Ui.Text(_settingsPanel, "Title", "SETTINGS", 38f, UiPalette.Text, TextAlignmentOptions.Center, false, true);
        PlaceTC(title.rectTransform, 0f, -22f, 480f, 52f);

        TextMeshProUGUI shakeLabel = Ui.Text(_settingsPanel, "ShakeLabel", "CAMERA SHAKE", 18f, UiPalette.Text, TextAlignmentOptions.Left, false, true);
        PlaceTL(shakeLabel.rectTransform, 40f, -92f, 300f, 26f);

        _settingsShakeValueText = Ui.Text(_settingsPanel, "ShakeValue", "100%", 20f, UiPalette.Gold, TextAlignmentOptions.Right, false, true);
        PlaceTR(_settingsShakeValueText.rectTransform, -40f, -92f, 160f, 26f);

        _settingsShakeSlider = Ui.Slider(_settingsPanel, "ShakeSlider", JuiceSettings.ShakeScale, HandleShakeSliderChanged);
        PlaceTL((RectTransform)_settingsShakeSlider.transform, 40f, -122f, 580f, 40f);

        AddSettingRow("Reduce Motion", "Turns off shake, flashes and big animations", 0, () => JuiceSettings.ReduceMotion, v => JuiceSettings.ReduceMotion = v);
        AddSettingRow("Hit Stop", "Short freeze frames on impacts", 1, () => JuiceSettings.HitStopEnabled, v => JuiceSettings.HitStopEnabled = v);
        AddSettingRow("Screen Flashes", "Damage and refuel screen pulses", 2, () => JuiceSettings.Flashes, v => JuiceSettings.Flashes = v);
        AddSettingRow("Haptics", "Vibration feedback on phones", 3, () => JuiceSettings.Haptics, v => JuiceSettings.Haptics = v);
        AddSettingRow("Sound", "UI and feedback sound cues", 4, () => JuiceSettings.SoundEnabled, v => JuiceSettings.SoundEnabled = v);

        Button done = Ui.Button(_settingsPanel, "DoneButton", "DONE", 320f, 72f, UiPalette.ButtonPrimary, UiPalette.ButtonTextDark, 22f, CloseSettings, false, true);
        PlaceBC((RectTransform)done.transform, 0f, 26f, 320f, 72f);
        StyleTileButton(done, "tile_green", null, fontSize: 24f);
    }

    private void AddSettingRow(string title, string description, int index, Func<bool> getter, Action<bool> setter)
    {
        RectTransform row = Ui.Rect("Row_" + title, _settingsPanel);
        PlaceTL(row, 40f, -186f - index * 84f, 580f, 74f);
        Ui.AddPanel(row, new Color(1f, 1f, 1f, 0.055f), false, true);

        TextMeshProUGUI label = Ui.Text(row, "Label", title, 18f, UiPalette.Text, TextAlignmentOptions.Left, false, true);
        PlaceTL(label.rectTransform, 18f, -10f, 380f, 26f);

        TextMeshProUGUI desc = Ui.Text(row, "Desc", description, 13f, UiPalette.Muted, TextAlignmentOptions.Left, false, false);
        PlaceTL(desc.rectTransform, 18f, -38f, 420f, 22f);

        Button toggle = Ui.Button(row, "Toggle", "ON", 116f, 44f, UiPalette.ButtonGood, UiPalette.Text, 16f, null, false, true);
        PlaceTR((RectTransform)toggle.transform, -14f, -18f, 116f, 44f);
        StyleTileButton(toggle, "tile_green", null, fontSize: 17f, border: 20f, outline: 0.2f);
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
            SetTileState(toggle, on ? "tile_green" : "tile_grey", on ? UiPalette.ButtonGood : UiPalette.ButtonMuted,
                on ? LightTileText : SoftLightText, 17f, 20f);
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
        _howToRoot = CreateModalRoot("HowToModal", 660f, 1010f, Vector2.zero, out _howToGroup, out _howToPanel);

        TextMeshProUGUI title = Ui.Text(_howToPanel, "Title", "HOW TO PLAY", 38f, UiPalette.Text, TextAlignmentOptions.Center, false, true);
        PlaceTC(title.rectTransform, 0f, -20f, 480f, 52f);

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
            "Slide along the outside of a corner, with the nose angled in, for edge Nitro.",
            "Straighten out and wait for the gold bar to bank. Chain drifts within 3 seconds to climb to x4.",
            "Grab fuel canisters before the tank empties. Refuels award +100 and protect your chain.",
            "Avoid taxis, potholes and blockers. A hit allows the lead police car to intercept; contact means capture.",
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
            PlaceTL(row, 24f, -78f - i * 138f, 612f, 126f);
            Ui.AddPanel(row, new Color(1f, 1f, 1f, 0.05f), false, true);

            RectTransform badge = Anchor(row, "Badge", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(56f, 56f));
            Ui.AddImage(badge, UiSprites.Circle, badgeColors[i], false);
            TextMeshProUGUI num = Ui.Text(badge, "Num", (i + 1).ToString(CultureInfo.InvariantCulture), 26f, UiPalette.Ink, TextAlignmentOptions.Center, true);
            num.rectTransform.Stretch();

            TextMeshProUGUI rowTitle = Ui.Text(row, "Title", titles[i], 20f, UiPalette.Text, TextAlignmentOptions.TopLeft, false, true);
            PlaceTL(rowTitle.rectTransform, 102f, -14f, 480f, 28f);

            TextMeshProUGUI rowDesc = Ui.Text(row, "Desc", descriptions[i], 15f, UiPalette.Muted, TextAlignmentOptions.TopLeft, false, false, true);
            PlaceTL(rowDesc.rectTransform, 102f, -44f, 490f, 74f);
        }

        Button done = Ui.Button(_howToPanel, "DoneButton", "GOT IT", 320f, 68f, UiPalette.ButtonPrimary, UiPalette.ButtonTextDark, 22f, CloseHowTo, false, true);
        PlaceBC((RectTransform)done.transform, 0f, 22f, 320f, 68f);
        StyleTileButton(done, "tile_green", null, fontSize: 24f);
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
        _lbRoot = CreateModalRoot("LeaderboardModal", 680f, 980f, Vector2.zero, out _lbGroup, out _lbPanel);

        TextMeshProUGUI title = Ui.Text(_lbPanel, "Title", "LEADERBOARD", 38f, UiPalette.Text, TextAlignmentOptions.Center, false, true);
        PlaceTC(title.rectTransform, 0f, -22f, 500f, 52f);

        string[] summaries = { "BEST SCORE", "BEST DISTANCE", "TOTAL RUNS" };
        for (int i = 0; i < 3; i++)
        {
            float x = -215f + i * 215f;
            RectTransform box = Ui.Rect("Summary_" + summaries[i], _lbPanel);
            PlaceTC(box, x, -86f, 200f, 84f);
            Ui.AddPanel(box, new Color(1f, 1f, 1f, 0.055f), false, true);
            TextMeshProUGUI label = Ui.Text(box, "Label", summaries[i], 13f, UiPalette.Muted, TextAlignmentOptions.Center, false, true);
            PlaceTC(label.rectTransform, 0f, -10f, 184f, 20f);
            TextMeshProUGUI value = Ui.Text(box, "Value", "0", 28f, UiPalette.Text, TextAlignmentOptions.Center, false, true);
            PlaceTC(value.rectTransform, 0f, -34f, 190f, 40f);
            if (i == 0)
            {
                _lbSummaryScore = value;
                if (RacingArt.Get("popup_best_score") != null)
                {
                    PlaceTC(label.rectTransform, 0f, -3f, 170f, 34f);
                    AddWordmark(label, "popup_best_score");
                }
            }
            else if (i == 1) _lbSummaryDist = value;
            else _lbSummaryRuns = value;
        }

        TextMeshProUGUI hdrRank = Ui.Text(_lbPanel, "HdrRank", "#", 14f, UiPalette.Muted, TextAlignmentOptions.Center, false, true);
        PlaceTL(hdrRank.rectTransform, 28f, -186f, 50f, 22f);
        TextMeshProUGUI hdrCar = Ui.Text(_lbPanel, "HdrCar", "CAR", 14f, UiPalette.Muted, TextAlignmentOptions.Left, false, true);
        PlaceTL(hdrCar.rectTransform, 92f, -186f, 240f, 22f);
        TextMeshProUGUI hdrDist = Ui.Text(_lbPanel, "HdrDist", "DISTANCE", 14f, UiPalette.Muted, TextAlignmentOptions.Right, false, true);
        PlaceTR(hdrDist.rectTransform, -160f, -186f, 140f, 22f);
        TextMeshProUGUI hdrScore = Ui.Text(_lbPanel, "HdrScore", "SCORE", 14f, UiPalette.Muted, TextAlignmentOptions.Right, false, true);
        PlaceTR(hdrScore.rectTransform, -28f, -186f, 120f, 22f);

        for (int i = 0; i < LeaderboardSystem.MaxEntries; i++)
        {
            RectTransform row = NewTL(_lbPanel, "Row_" + i, 24f, -212f - i * 58f, 632f, 52f);
            _lbRowBgs[i] = Ui.AddImage(row, UiSprites.RoundedSmall, new Color(1f, 1f, 1f, 0.045f), false, Image.Type.Sliced);
            _lbRowRoots[i] = row;

            _lbRowRanks[i] = Ui.Text(row, "Rank", "#1", 24f, UiPalette.Text, TextAlignmentOptions.Center, true);
            PlaceTL(_lbRowRanks[i].rectTransform, 6f, -11f, 48f, 30f);

            _lbRowNames[i] = Ui.Text(row, "Name", "", 18f, UiPalette.Text, TextAlignmentOptions.Left, false, true);
            PlaceTL(_lbRowNames[i].rectTransform, 66f, -12f, 270f, 28f);

            _lbRowDist[i] = Ui.Text(row, "Dist", "", 16f, UiPalette.Muted, TextAlignmentOptions.Right, false, false);
            PlaceTR(_lbRowDist[i].rectTransform, -152f, -13f, 132f, 26f);

            _lbRowScores[i] = Ui.Text(row, "Score", "", 24f, UiPalette.Text, TextAlignmentOptions.Right, true);
            PlaceTR(_lbRowScores[i].rectTransform, -18f, -10f, 132f, 32f);
        }

        _lbEmptyLabel = Ui.Text(_lbPanel, "Empty", "No runs yet.\nHit PLAY and set the first record!", 24f, UiPalette.Muted, TextAlignmentOptions.Center, false, true, true);
        PlaceTC(_lbEmptyLabel.rectTransform, 0f, -420f, 560f, 110f);

        _lbBackButton = Ui.Button(_lbPanel, "BackButton", "CLOSE", 340f, 72f, UiPalette.ButtonPrimary, UiPalette.ButtonTextDark, 20f, CloseLeaderboard, false, true);
        PlaceBC((RectTransform)_lbBackButton.transform, 0f, 24f, 340f, 72f);
        StyleTileButton(_lbBackButton, "tile_green", null, fontSize: 24f);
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
    //  Garage / shop modal (portrait, original shop clip driven)
    // =======================================================================
    private static readonly string[] DetailPaths = { "RMP", "Fule", "SteeringWheel", "Speed", "Acceleration" };
    private static readonly string[] DetailLabels = { "RPM", "FUEL USE", "STEERING", "SPEED", "ACCEL" };
    private static readonly string[] DetailGlyphs = { "R", "F", "SW", "SP", "AC" };
    // These Resources/UiArt files are byte-identical copies of the original
    // Sprites/UI/CarSelectionPanel artwork; preserve its original colors.
    private static readonly string[] DetailArt = { "item_gears", "item_fueltank", "item_springs", "item_cooler", "item_turbo" };
    private static readonly Color[] DetailColors =
    {
        UiPalette.Gold, UiPalette.Cyan, UiPalette.Green, UiPalette.Amber, new Color(1f, 0.45f, 0.72f, 1f)
    };

    private void BuildShop()
    {
        _shopRoot = CreateModalRoot("ShopModal", 680f, 1072f, Vector2.zero, out _shopGroup, out _shopPanel);

        _shopTitle = Ui.Text(_shopPanel, "Title", "GARAGE", 34f, UiPalette.Text, TextAlignmentOptions.Left, false, true);
        PlaceTL(_shopTitle.rectTransform, 24f, -20f, 220f, 46f);

        RectTransform moneyChip = NewTR(_shopPanel, "MoneyChip", -88f, -20f, 190f, 52f);
        Image moneyChipImg = Ui.AddPanel(moneyChip, new Color(0f, 0f, 0f, 0.3f), false, true);
        SetPillArt(moneyChipImg, "pill_grey", new Color(0.30f, 0.34f, 0.45f, 0.95f), 36f, 15f);
        RectTransform billRt = Anchor(moneyChip, "Bill", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 1f), new Vector2(42f, 26f));
        Image billImg = Ui.AddImage(billRt, UiArt.Get("banknote"), Color.white, false, Image.Type.Simple);
        billImg.preserveAspect = true;
        if (billImg.sprite == null) billRt.gameObject.SetActive(false);
        _shopMoneyDigits = Ui.Text(moneyChip, "Digits", "0", 24f, UiPalette.Gold, TextAlignmentOptions.Right, true);
        PlaceTL(_shopMoneyDigits.rectTransform, 54f, -12f, 126f, 30f);
        DisableRaycasts(moneyChip.gameObject);

        Button close = Ui.Button(_shopPanel, "CloseButton", "X", 56f, 56f, UiPalette.ButtonMuted, UiPalette.Text, 24f, CloseShop, false, true);
        PlaceTR((RectTransform)close.transform, -18f, -18f, 56f, 56f);
        StyleTileButton(close, "tile_grey", null, fontSize: 26f, border: 22f);
        if (ApplyRacingFace(close, "menu_close")) Ui.SetButtonLabel(close, string.Empty);

        // --- Showroom card (preview + name + tagline + price) ----------------
        RectTransform showroom = Ui.Card(_shopPanel, "Showroom", new Color(0f, 0f, 0f, 0.24f), UiPalette.Border, 2f);
        PlaceTL(showroom, 20f, -88f, 640f, 250f);

        _shopPreviewRoot = Anchor(showroom, "PreviewRoot", new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(168f, 0f), new Vector2(300f, 230f));
        Sprite shopGlowArt = UiArt.Get("glow_burst");
        _shopPreviewGlowArt = shopGlowArt != null;
        RectTransform glowRt = NewMC(_shopPreviewRoot, "Glow", 0f, 0f, shopGlowArt != null ? 250f : 280f, shopGlowArt != null ? 250f : 230f);
        _shopPreviewGlow = Ui.AddImage(glowRt, shopGlowArt != null ? shopGlowArt : UiSprites.SoftCircle, new Color(1f, 0.82f, 0.25f, 0.34f), false, Image.Type.Simple);
        RectTransform shadowRt = NewMC(_shopPreviewRoot, "Shadow", 0f, -12f, 200f, 180f);
        _shopPreviewShadow = Ui.AddImage(shadowRt, null, new Color(0f, 0f, 0f, 0.35f), false, Image.Type.Simple);
        _shopPreviewShadow.preserveAspect = true;
        RectTransform previewRt = NewMC(_shopPreviewRoot, "Preview", 0f, 0f, 200f, 180f);
        _shopPreviewImage = Ui.AddImage(previewRt, null, Color.white, false, Image.Type.Simple);
        _shopPreviewImage.preserveAspect = true;
        DisableRaycasts(showroom.gameObject);

        _shopNameText = Ui.Text(showroom, "CarName", "", 30f, UiPalette.Text, TextAlignmentOptions.TopLeft, false, true);
        PlaceTL(_shopNameText.rectTransform, 336f, -24f, 290f, 42f);

        RectTransform stateBg = NewTL(showroom, "StateBadge", 336f, -76f, 156f, 38f);
        _shopStateBg = Ui.AddPanel(stateBg, UiPalette.ButtonMuted, false, true);
        _shopStateText = Ui.Text(stateBg, "Text", "LOCKED", 16f, UiPalette.Muted, TextAlignmentOptions.Center, false, true);
        _shopStateText.rectTransform.Stretch(0f, 3f, 0f, 1f);
        DisableRaycasts(stateBg.gameObject);

        _shopTaglineText = Ui.Text(showroom, "Tagline", "", 16f, UiPalette.Muted, TextAlignmentOptions.TopLeft, false, false, true);
        PlaceTL(_shopTaglineText.rectTransform, 336f, -122f, 288f, 84f);

        _shopPriceText = Ui.Text(showroom, "Price", "", 17f, UiPalette.Gold, TextAlignmentOptions.BottomLeft, false, true);
        PlaceTL(_shopPriceText.rectTransform, 336f, -208f, 290f, 28f);

        // --- Animated detail card (5 stat rows, original icon sprites) -------
        RectTransform detailCard = Ui.Card(_shopPanel, "DetailCard", new Color(0f, 0f, 0f, 0.22f), UiPalette.Border, 2f);
        PlaceTL(detailCard, 20f, -352f, 640f, 336f);

        for (int i = 0; i < DetailStatCount; i++)
        {
            Color col = DetailColors[i];
            RectTransform row = NewTL(detailCard, "DetailRow_" + i, 12f, -12f - i * 63f, 616f, 60f);
            Ui.AddPanel(row, new Color(1f, 1f, 1f, 0.035f), false, true);

            RectTransform pill = NewTL(row, "LabelPill", 6f, -10f, 140f, 40f);
            Image pillImg = Ui.AddPanel(pill, new Color(col.r, col.g, col.b, 0.16f), false, true);
            bool pillArt = SetPillArt(pillImg, "reward_label", Color.Lerp(col, Color.white, 0.2f), 44f, 16f);
            TextMeshProUGUI lbl = Ui.Text(pill, "Label", DetailLabels[i], pillArt ? 15f : 16f, pillArt ? DarkTileText : col, TextAlignmentOptions.Center, false, true);
            lbl.rectTransform.Stretch(0f, pillArt ? 3f : 0f, 0f, pillArt ? 1f : 0f);

            RectTransform track = NewTL(row, "Track", 160f, -22f, 270f, 16f);
            Ui.AddPanel(track, new Color(1f, 1f, 1f, 0.1f), false, true);
            _shopStatFills[i] = SetupBarFill(track, "Fill", col);
            SetBarFill(_shopStatFills[i], 0f);

            _shopStatValues[i] = Ui.Text(row, "Value", "-", 18f, UiPalette.Text, TextAlignmentOptions.Right, false, true);
            PlaceTR(_shopStatValues[i].rectTransform, -86f, -12f, 88f, 36f);

            // "Imge" mirrors the original animated node; "Image" is its rotating child.
            RectTransform iconRoot = Anchor(row, "Imge", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(46f, 46f));
            _shopStatIconRoots[i] = iconRoot;
            RectTransform iconChild = NewMC(iconRoot, "Image", 0f, 0f, 44f, 44f);
            _shopStatIconChildren[i] = iconChild;
            Sprite detailSprite = GameManager.instance != null ? GameManager.instance.GetGarageStatIcon(i) : null;
            if (detailSprite == null) detailSprite = UiArt.Get(DetailArt[i]);
            Image iconImg = Ui.AddImage(iconChild, detailSprite, Color.white, false, Image.Type.Simple);
            iconImg.enabled = detailSprite != null;
            iconImg.preserveAspect = true;
            _shopStatIconImages[i] = iconImg;
            TextMeshProUGUI glyph = Ui.Text(iconRoot, "Glyph", DetailGlyphs[i], 15f, col, TextAlignmentOptions.Center, false, true);
            glyph.rectTransform.Stretch();
            glyph.gameObject.SetActive(detailSprite == null);
            _shopStatIconFallbacks[i] = glyph;
        }
        DisableRaycasts(detailCard.gameObject);

        // --- Rewarded ad coin button ------------------------------------------
        _shopAdButton = Ui.Button(_shopPanel, "AdCoinsButton", "", 640f, 84f, new Color(0.16f, 0.56f, 0.42f, 1f), UiPalette.Text, 26f, HandleShopAdClick, false, true);
        PlaceTL((RectTransform)_shopAdButton.transform, 20f, -700f, 640f, 84f);
        _shopAdIcon = StyleTileButton(_shopAdButton, "tile_gold", "ad", darkText: true, iconSize: 40f, iconLeft: 80f, outline: 0.18f);
        _shopAdLabel = _shopAdButton.GetComponentInChildren<TextMeshProUGUI>();

        // --- Drag-scroll selector: clip cards inside the garage panel and
        // support all actual vehicle prefabs, not only the five named cars.
        int count = Mathf.Max(1, GameManager.instance != null && GameManager.instance.CarCount > 0
            ? GameManager.instance.CarCount : CarCatalog.KnownCount);
        _shopRows = new ShopRow[count];
        const float cardW = 132f;
        const float cardGap = 10f;
        RectTransform carousel = NewTL(_shopPanel, "CarCarousel", 59f, -795f, 562f, 146f);
        _shopCarousel = carousel.gameObject.AddComponent<ScrollRect>();
        _shopCarousel.horizontal = true;
        _shopCarousel.vertical = false;
        _shopCarousel.movementType = ScrollRect.MovementType.Clamped;
        _shopCarousel.inertia = true;
        _shopCarousel.decelerationRate = 0.12f;
        _shopCarousel.scrollSensitivity = 28f;
        _shopCarouselViewport = Ui.Rect("Viewport", carousel);
        _shopCarouselViewport.Stretch();
        Ui.AddPanel(_shopCarouselViewport, new Color(0f, 0f, 0f, 0.02f), true, false);
        _shopCarouselViewport.gameObject.AddComponent<RectMask2D>();
        _shopCarouselContent = NewTL(_shopCarouselViewport, "Content", 0f, 0f,
            Mathf.Max(562f, count * (cardW + cardGap) - cardGap + 12f), 146f);
        _shopCarousel.viewport = _shopCarouselViewport;
        _shopCarousel.content = _shopCarouselContent;
        _shopPrev = Ui.Button(_shopPanel, "PrevCar", "<", 38f, 108f, UiPalette.ButtonMuted, UiPalette.Text, 25f,
            () => StepShopSelection(-1), false, true);
        PlaceTL((RectTransform)_shopPrev.transform, 20f, -813f, 38f, 108f);
        _shopNext = Ui.Button(_shopPanel, "NextCar", ">", 38f, 108f, UiPalette.ButtonMuted, UiPalette.Text, 25f,
            () => StepShopSelection(1), false, true);
        PlaceTL((RectTransform)_shopNext.transform, 622f, -813f, 38f, 108f);
        for (int i = 0; i < count; i++)
        {
            RectTransform card = NewTL(_shopCarouselContent, "CarCard_" + i, 6f + i * (cardW + cardGap), -6f, cardW, 134f);
            Image bg = Ui.AddPanel(card, new Color(1f, 1f, 1f, 0.06f), true, false);

            Button button = card.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.transition = Selectable.Transition.None;
            Navigation nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            int captured = i;
            button.onClick.AddListener(() => SelectShopIndex(captured));
            card.gameObject.AddComponent<UiPressFx>();

            RectTransform spriteRt = NewTC(card, "Sprite", 0f, -14f, 90f, 64f);
            Image sprite = Ui.AddImage(spriteRt, null, Color.white, false, Image.Type.Simple);
            sprite.preserveAspect = true;

            TextMeshProUGUI name = Ui.Text(card, "Name", CarCatalog.ShortName(i), 13f, UiPalette.Text, TextAlignmentOptions.Center, false, true);
            PlaceTC(name.rectTransform, 0f, -77f, 120f, 20f);

            TextMeshProUGUI status = Ui.Text(card, "Status", "", 11f, UiPalette.Muted, TextAlignmentOptions.Center, false, true);
            PlaceTC(status.rectTransform, 0f, -99f, 120f, 20f);

            _shopRows[i] = new ShopRow
            {
                root = card,
                bg = bg,
                sprite = sprite,
                name = name,
                status = status,
                button = button
            };
        }

        _shopActionButton = Ui.Button(_shopPanel, "ActionButton", "SELECT", 640f, 88f, UiPalette.ButtonPrimary, UiPalette.ButtonTextDark, 26f, HandleShopActionClick, false, true);
        PlaceBC((RectTransform)_shopActionButton.transform, 0f, 22f, 640f, 88f);
        StyleTileButton(_shopActionButton, "tile_green", null, fontSize: 26f);
        _shopActionLabel = _shopActionButton.GetComponentInChildren<TextMeshProUGUI>();

        BuildShopAnimationProxy();
        ResolveShopClips();
        RefreshShopAdButton();
    }

    // --- Original clip sampling proxy ----------------------------------------
    private void BuildShopAnimationProxy()
    {
        _proxyRoot = Ui.Rect("ShopAnimProxy", _canvasRect);
        _proxyRoot.anchorMin = _proxyRoot.anchorMax = new Vector2(0.5f, 0.5f);
        _proxyRoot.pivot = new Vector2(0.5f, 0.5f);
        _proxyRoot.anchoredPosition = new Vector2(4000f, 4000f);
        _proxyRoot.sizeDelta = Vector2.zero;

        RectTransform panel = Ui.Rect("CarSelectionPanel", _proxyRoot);
        RectTransform detail = Ui.Rect("Detail", panel);
        for (int i = 0; i < DetailStatCount; i++)
        {
            RectTransform row = Ui.Rect(DetailPaths[i], detail);
            RectTransform imge = Ui.Rect("Imge", row);
            imge.sizeDelta = new Vector2(30f, 30f);
            RectTransform icon = Ui.Rect("Image", imge);
            _proxyImge[i] = imge;
            _proxyIcon[i] = icon;
        }

        _proxyUnlock = Ui.Rect("UnLockNewCar", panel);
        _proxyCarImage = Ui.Rect("CarImage", _proxyUnlock);
        _proxyShadow = Ui.Rect("Shadow", _proxyUnlock);
        _proxyGlow = Ui.Rect("Glow", _proxyUnlock);
    }

    private static AnimationClip FindClip(string clipName)
    {
        AnimationClip[] clips = Resources.FindObjectsOfTypeAll<AnimationClip>();
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] != null && clips[i].name == clipName) return clips[i];
        }
        return null;
    }

    private void ResolveShopClips()
    {
        _clipDetailShow = FindClip("DetailShow");
        _clipDetailIdle = FindClip("DetailIdel");
        _clipBuyCar = FindClip("CarSelectionBuyCar");
    }

    private void ResetProxy()
    {
        if (_proxyRoot == null) return;
        if (!_proxyRoot.gameObject.activeSelf) _proxyRoot.gameObject.SetActive(true);
        for (int i = 0; i < DetailStatCount; i++)
        {
            RectTransform imge = _proxyImge[i];
            RectTransform icon = _proxyIcon[i];
            if (imge != null)
            {
                imge.localScale = Vector3.one;
                imge.localRotation = Quaternion.identity;
                imge.anchoredPosition = Vector2.zero;
                imge.sizeDelta = new Vector2(30f, 30f);
            }
            if (icon != null)
            {
                icon.localScale = Vector3.one;
                icon.localRotation = Quaternion.identity;
                icon.anchoredPosition = Vector2.zero;
            }
        }
        ResetUnlockProxy();
    }

    private void ResetUnlockProxy()
    {
        if (_proxyUnlock == null) return;
        if (!_proxyUnlock.gameObject.activeSelf) _proxyUnlock.gameObject.SetActive(true);
        ResetProxyNode(_proxyCarImage, Vector2.zero);
        ResetProxyNode(_proxyShadow, new Vector2(0f, -11.3f));
        ResetProxyNode(_proxyGlow, Vector2.zero);
    }

    private static void ResetProxyNode(RectTransform rt, Vector2 basePos)
    {
        if (rt == null) return;
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
        rt.anchoredPosition = basePos;
    }

    private void ResetPreviewTransforms()
    {
        if (_shopPreviewImage != null)
        {
            Transform t = _shopPreviewImage.transform;
            t.localScale = Vector3.one;
            t.localRotation = Quaternion.identity;
            t.localPosition = Vector3.zero;
        }
        if (_shopPreviewShadow != null)
        {
            Transform t = _shopPreviewShadow.transform;
            t.localScale = Vector3.one;
            t.localRotation = Quaternion.identity;
            t.localPosition = Vector3.zero;
            ((RectTransform)t).anchoredPosition = new Vector2(0f, -12f);
        }
        if (_shopPreviewGlow != null)
        {
            Transform t = _shopPreviewGlow.transform;
            t.localScale = Vector3.one;
            t.localRotation = Quaternion.identity;
        }
    }

    private void StopShopAnimations()
    {
        _detailShowTime = -1f;
        _buyAnimTime = -1f;
        _shopIdleTime = 0f;
        ResetPreviewTransforms();
        for (int i = 0; i < DetailStatCount; i++)
        {
            if (_shopStatIconRoots[i] == null) continue;
            _shopStatIconRoots[i].localScale = Vector3.one;
            _shopStatIconRoots[i].sizeDelta = new Vector2(46f, 46f);
            if (_shopStatIconChildren[i] != null) _shopStatIconChildren[i].localEulerAngles = Vector3.zero;
        }
    }

    private void StartShopShow()
    {
        _detailShowTime = 0f;
        _shopIdleTime = 0f;
        _buyAnimTime = -1f;
        ResetProxy();
        ResetPreviewTransforms();
    }

    private void StartBuyShow()
    {
        _buyAnimTime = 0f;
        ResetProxy();
        ResetPreviewTransforms();
    }

    private void UpdateShopAnimation(float udt)
    {
        if (_shopRoot == null || !_shopRoot.gameObject.activeSelf || _shopStatIconRoots[0] == null) return;

        if (_shopPreviewGlowArt && _shopPreviewGlow != null)
        {
            if (!JuiceSettings.ReduceMotion)
            {
                _shopPreviewSpin = Mathf.Repeat(_shopPreviewSpin + udt * 24f, 360f);
            }
            _shopPreviewGlow.rectTransform.localEulerAngles = new Vector3(0f, 0f, _shopPreviewSpin);
        }

        if (JuiceSettings.ReduceMotion)
        {
            StopShopAnimations();
            return;
        }

        float showEnd = _clipDetailShow != null && _clipDetailShow.length > 0.01f ? _clipDetailShow.length : DetailShowDuration;
        if (_detailShowTime >= 0f)
        {
            _detailShowTime += udt;
            float t = Mathf.Min(_detailShowTime, showEnd);
            if (_clipDetailShow != null)
            {
                ResetProxy();
                _clipDetailShow.SampleAnimation(_proxyRoot.gameObject, t);
                ApplyDetailFromProxy();
            }
            else
            {
                ApplyDetailFallback(true, t);
            }
            if (_detailShowTime >= showEnd)
            {
                _detailShowTime = -1f;
                _shopIdleTime = 0f;
            }
        }
        else
        {
            float idleLen = _clipDetailIdle != null && _clipDetailIdle.length > 0.01f ? _clipDetailIdle.length : DetailIdleDuration;
            _shopIdleTime = Mathf.Repeat(_shopIdleTime + udt, idleLen);
            if (_clipDetailIdle != null)
            {
                ResetProxy();
                _clipDetailIdle.SampleAnimation(_proxyRoot.gameObject, _shopIdleTime);
                ApplyDetailFromProxy();
            }
            else
            {
                ApplyDetailFallback(false, _shopIdleTime);
            }
        }

        if (_buyAnimTime >= 0f)
        {
            _buyAnimTime += udt;
            float buyLen = _clipBuyCar != null && _clipBuyCar.length > 0.01f ? _clipBuyCar.length : BuyShowDuration;
            float t = Mathf.Min(_buyAnimTime, buyLen);
            if (_clipBuyCar != null)
            {
                ResetUnlockProxy();
                _clipBuyCar.SampleAnimation(_proxyRoot.gameObject, t);
                ApplyPreviewFromProxy();
            }
            else
            {
                ApplyPreviewFallback(t / buyLen);
            }
            if (_buyAnimTime >= buyLen)
            {
                _buyAnimTime = -1f;
                ResetPreviewTransforms();
            }
        }
    }

    private void ApplyDetailFromProxy()
    {
        for (int i = 0; i < DetailStatCount; i++)
        {
            RectTransform root = _shopStatIconRoots[i];
            RectTransform child = _shopStatIconChildren[i];
            if (root == null || child == null) continue;

            Vector3 s = _proxyImge[i].localScale;
            float sc = Mathf.Clamp(s.x, 0.20f, 1.15f);
            root.localScale = new Vector3(sc, sc, 1f);

            Vector2 sd = _proxyImge[i].sizeDelta;
            float sx = Mathf.Clamp(sd.x / 30f, 0.5f, 1.6f);
            float sy = Mathf.Clamp(sd.y / 30f, 0.5f, 1.6f);
            root.sizeDelta = new Vector2(46f * sx, 46f * sy);

            child.localEulerAngles = new Vector3(0f, 0f, _proxyIcon[i].localEulerAngles.z);
        }
    }

    private static readonly float[] DetailFallbackStarts = { 180f, 168f, 42f, -60f, -90f };

    private void ApplyDetailFallback(bool show, float time)
    {
        float phase = time * Mathf.PI * 2f;
        for (int i = 0; i < DetailStatCount; i++)
        {
            RectTransform root = _shopStatIconRoots[i];
            RectTransform child = _shopStatIconChildren[i];
            if (root == null || child == null) continue;

            float delay = i * 0.04f;
            float popT = show ? Mathf.Clamp01((time - delay) / 0.3f) : 1f;
            float scale;
            if (popT <= 0f) scale = 0.2f;
            else if (popT < 0.5f) scale = Mathf.Lerp(0.2f, 1.2f, popT / 0.5f);
            else scale = Mathf.Lerp(1.2f, 1f, (popT - 0.5f) / 0.5f);

            float rot;
            if (show) rot = Mathf.Lerp(DetailFallbackStarts[i], 0f, 1f - Mathf.Pow(1f - popT, 3f));
            else if (i <= 1) rot = Mathf.Sin(phase * 2f + i) * 8f;
            else if (i == 2) rot = Mathf.Sin(phase) * 6f;
            else rot = 0f;

            float pulse = (!show && i >= 3) ? 1f + 0.08f * Mathf.Sin(phase * 2f + i) : 1f;
            root.localScale = Vector3.one * (scale * pulse);
            root.sizeDelta = new Vector2(46f, 46f);
            child.localEulerAngles = new Vector3(0f, 0f, rot);
        }
    }

    private void ApplyPreviewFromProxy()
    {
        if (_shopPreviewImage != null)
        {
            Vector3 cs = _proxyCarImage.localScale;
            float sc = Mathf.Clamp(cs.x, 0.05f, 1.3f);
            _shopPreviewImage.transform.localScale = new Vector3(sc, sc, 1f);
            _shopPreviewImage.transform.localEulerAngles = new Vector3(0f, 0f, _proxyCarImage.localEulerAngles.z);
        }
        if (_shopPreviewShadow != null)
        {
            Vector3 ss = _proxyShadow.localScale;
            float sc = Mathf.Clamp(ss.x, 0.05f, 1.3f);
            _shopPreviewShadow.transform.localScale = new Vector3(sc, sc, 1f);
            _shopPreviewShadow.transform.localEulerAngles = new Vector3(0f, 0f, _proxyShadow.localEulerAngles.z);
        }
        if (_shopPreviewGlow != null)
        {
            Vector3 gs = _proxyGlow.localScale;
            float sc = Mathf.Clamp(gs.x, 0.1f, 1.3f);
            _shopPreviewGlow.transform.localScale = new Vector3(sc, sc, 1f);
        }
    }

    private void ApplyPreviewFallback(float u)
    {
        float sc;
        if (u < 0.32f) sc = Mathf.Lerp(0.3f, 1.2f, u / 0.32f);
        else if (u < 0.42f) sc = Mathf.Lerp(1.2f, 0.85f, (u - 0.32f) / 0.1f);
        else if (u < 0.76f) sc = Mathf.Lerp(0.85f, 1f, (u - 0.42f) / 0.34f);
        else sc = Mathf.Lerp(1f, 0.25f, Mathf.Clamp01((u - 0.76f) / 0.24f));

        float rot = Mathf.Lerp(0f, -360f, 1f - Mathf.Pow(1f - Mathf.Clamp01(u / 1.84f), 2f));
        if (_shopPreviewImage != null)
        {
            _shopPreviewImage.transform.localScale = new Vector3(sc, sc, 1f);
            _shopPreviewImage.transform.localEulerAngles = new Vector3(0f, 0f, rot);
        }
        if (_shopPreviewShadow != null)
        {
            _shopPreviewShadow.transform.localScale = new Vector3(sc, sc, 1f);
            _shopPreviewShadow.transform.localEulerAngles = new Vector3(0f, 0f, rot);
        }
        if (_shopPreviewGlow != null)
        {
            float gs = 0.4f + 0.68f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 3f));
            _shopPreviewGlow.transform.localScale = new Vector3(gs, gs, 1f);
        }
    }

    // --- Shop state ----------------------------------------------------------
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
        _shopAdBusy = false;
        _shopAdFeedback = string.Empty;
        _shopAdFeedbackTimer = 0f;
        for (int i = 0; i < _shopStatCurrent.Length; i++) _shopStatCurrent[i] = 0f;

        if (_shopTitle != null) _shopTitle.text = "GARAGE";
        RefreshShopSelection(true);
        RefreshShopAdButton();
        ShowModal(ModalKind.Shop);
        RevealShopCar(_shopSelectedIndex);
    }

    private void OpenCarShop()
    {
        OpenShop();
        if (_activeModal != ModalKind.Shop) return;
        if (_shopTitle != null) _shopTitle.text = "CAR SHOP";
        for (int i = 0; _shopRows != null && i < _shopRows.Length; i++)
        {
            CarData data = GameManager.instance != null ? GameManager.instance.GetCarData(i) : null;
            if (data != null && !data.IsUnlock) { SelectShopIndex(i); return; }
        }
    }

    private void StepShopSelection(int direction)
    {
        for (int i = _shopSelectedIndex + direction; _shopRows != null && i >= 0 && i < _shopRows.Length; i += direction)
        {
            if (GameManager.instance != null && GameManager.instance.GetCarData(i) != null)
            { SelectShopIndex(i); return; }
        }
    }

    private void RevealShopCar(int index)
    {
        if (_shopCarousel == null || _shopCarouselContent == null || _shopCarouselViewport == null ||
            _shopRows == null || index < 0 || index >= _shopRows.Length || _shopRows[index].root == null) return;
        Canvas.ForceUpdateCanvases();
        float view = _shopCarouselViewport.rect.width;
        float range = Mathf.Max(0f, _shopCarouselContent.rect.width - view);
        if (range <= 0.01f) { _shopCarousel.horizontalNormalizedPosition = 0f; return; }
        RectTransform card = _shopRows[index].root;
        float center = card.anchoredPosition.x + card.rect.width * 0.5f;
        _shopCarousel.StopMovement();
        _shopCarousel.horizontalNormalizedPosition = Mathf.Clamp01((center - view * 0.5f) / range);
    }

    private void CloseShop()
    {
        Sfx.PlayBack();
        StopShopAnimations();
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
        RefreshShopSelection(true);
        RevealShopCar(index);
    }

    private void RefreshShopSelection(bool replayDetail)
    {
        if (_shopRows == null) return;
        int selected = GameManager.selectedCarIndex;
        Color cardIdle = new Color(1f, 1f, 1f, 0.06f);
        Color cardOwned = new Color(1f, 1f, 1f, 0.09f);
        Color cardPicked = new Color(1f, 0.82f, 0.25f, 0.28f);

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
            bool picked = i == _shopSelectedIndex;
            string cardTile = picked ? "tile_gold" : (owned ? "tile_blue" : "tile_grey");
            Sprite frame = RacingArt.Get(picked ? "menu_card_green" : "menu_card_blue");
            if (frame != null)
            {
                row.bg.sprite = frame;
                row.bg.type = Image.Type.Simple;
                row.bg.color = !owned && !picked ? new Color(0.67f, 0.72f, 0.78f, 1f) : Color.white;
            }
            else if (!SetImageTile(row.bg, cardTile, 22f))
            {
                row.bg.color = picked ? cardPicked : (owned ? cardOwned : cardIdle);
            }
            row.sprite.sprite = data.CarSprite;
            row.name.text = CarCatalog.ShortName(i);
            row.name.color = frame != null ? Color.white : picked ? DarkTileText : LightTileText;

            if (isSelected)
            {
                row.status.text = "SELECTED";
                row.status.color = frame != null ? UiPalette.Green : picked ? DarkTileText : UiPalette.Gold;
                row.sprite.color = Color.white;
            }
            else if (owned)
            {
                row.status.text = "OWNED";
                row.status.color = frame != null ? new Color(0.86f, 0.96f, 1f, 1f) : picked ? DarkTileText : new Color(0.86f, 0.96f, 1f, 1f);
                row.sprite.color = new Color(1f, 1f, 1f, 0.9f);
            }
            else
            {
                bool afford = GameManager.money >= data.PriceCoin;
                row.status.text = data.PriceCoin.ToString(CultureInfo.InvariantCulture) + " COINS";
                row.status.color = frame != null ? UiPalette.Gold : picked ? DarkTileText : (afford ? new Color(1f, 0.9f, 0.55f, 1f) : SoftLightText);
                row.sprite.color = frame != null ? new Color(0.86f, 0.89f, 0.94f, 0.95f) : new Color(0.62f, 0.66f, 0.74f, 0.9f);
            }
        }

        if (_shopPrev != null) _shopPrev.interactable = _shopSelectedIndex > 0;
        if (_shopNext != null) _shopNext.interactable = _shopSelectedIndex < _shopRows.Length - 1;
        RefreshShopDetail();
        RefreshShopAction();
        RefreshShopMoney();
        RefreshShopAdButton();
        if (replayDetail) StartShopShow();
    }

    private void RefreshShopDetail()
    {
        CarData data = GameManager.instance != null ? GameManager.instance.GetCarData(_shopSelectedIndex) : null;

        Sprite carSprite = data != null ? data.CarSprite : null;
        if (_shopPreviewImage != null)
        {
            _shopPreviewImage.sprite = carSprite;
            _shopPreviewImage.enabled = carSprite != null;
        }
        if (_shopPreviewShadow != null)
        {
            _shopPreviewShadow.sprite = carSprite;
            _shopPreviewShadow.enabled = carSprite != null;
        }
        if (_shopPreviewGlow != null)
        {
            _shopPreviewGlow.color = data != null
                ? new Color(1f, 0.82f, 0.25f, 0.34f)
                : new Color(1f, 1f, 1f, 0.08f);
        }
        if (_shopNameText != null) _shopNameText.text = data != null ? CarCatalog.Name(_shopSelectedIndex) : "UNAVAILABLE";
        if (_shopTaglineText != null) _shopTaglineText.text = data != null ? CarCatalog.Tagline(_shopSelectedIndex) : "";

        if (data == null)
        {
            for (int i = 0; i < DetailStatCount; i++)
            {
                _shopStatTarget[i] = 0f;
                if (_shopStatValues[i] != null) _shopStatValues[i].text = "-";
            }
            RefreshShopDetailTextOnly();
            return;
        }

        // Same stat set as the original CarSelectionPanel detail sliders:
        // RPM, Fuel consumption, Steering (rotation speed), Speed, Acceleration.
        float rpm = Mathf.Clamp01(data.MaxRpm / CarData.MaxRPM);
        float fuel = Mathf.Clamp01(data.FuelConsumption / CarData.MaxFuelConsumption);
        float steer = Mathf.Clamp01(data.RotationMaxSpeed / CarData.MaxRotationSpeed);
        float speed = Mathf.Clamp01(data.MovementMaxSpeed / CarData.MaxMovementSpeed);
        float accel = Mathf.Clamp01(data.MovemetAcceleration / CarData.MaxMovemetAcceleration);

        _shopStatTarget[0] = rpm;
        _shopStatTarget[1] = fuel;
        _shopStatTarget[2] = steer;
        _shopStatTarget[3] = speed;
        _shopStatTarget[4] = accel;

        SetStatValue(0, Mathf.RoundToInt(rpm * 100f).ToString(CultureInfo.InvariantCulture) + "%");
        SetStatValue(1, (data.FuelConsumption * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%/s");
        SetStatValue(2, Mathf.RoundToInt(data.RotationMaxSpeed).ToString(CultureInfo.InvariantCulture));
        SetStatValue(3, data.MovementMaxSpeed.ToString("0.0", CultureInfo.InvariantCulture));
        SetStatValue(4, Mathf.RoundToInt(data.MovemetAcceleration).ToString(CultureInfo.InvariantCulture));

        RefreshShopDetailTextOnly();
    }

    private void SetStatValue(int index, string text)
    {
        if (_shopStatValues[index] != null) _shopStatValues[index].text = text;
    }

    private void RefreshShopDetailTextOnly()
    {
        CarData data = GameManager.instance != null ? GameManager.instance.GetCarData(_shopSelectedIndex) : null;
        if (_shopPriceText != null)
        {
            if (data == null)
            {
                _shopPriceText.text = string.Empty;
            }
            else if (_shopSelectedIndex == GameManager.selectedCarIndex)
            {
                _shopPriceText.text = "CURRENTLY SELECTED";
                _shopPriceText.color = UiPalette.Gold;
            }
            else if (data.IsUnlock)
            {
                _shopPriceText.text = "OWNED  •  READY TO SELECT";
                _shopPriceText.color = UiPalette.Cyan;
            }
            else
            {
                bool afford = GameManager.money >= data.PriceCoin;
                _shopPriceText.text = "PRICE  " + data.PriceCoin.ToString(CultureInfo.InvariantCulture) + " COINS";
                _shopPriceText.color = afford ? UiPalette.Gold : UiPalette.Red;
            }
        }
        RefreshShopStateBadge(data != null && data.IsUnlock, data != null && _shopSelectedIndex == GameManager.selectedCarIndex);
    }

    private void RefreshShopStateBadge(bool owned, bool selected)
    {
        if (_shopStateBg == null || _shopStateText == null) return;
        if (selected)
        {
            if (!SetPillArt(_shopStateBg, "pill_gold", Color.white, 36f, 15f)) _shopStateBg.color = UiPalette.ButtonPrimary;
            _shopStateText.text = "SELECTED";
            _shopStateText.color = DarkTileText;
        }
        else if (owned)
        {
            if (!SetPillArt(_shopStateBg, "pill_grey", new Color(0.62f, 0.86f, 1f, 1f), 36f, 15f)) _shopStateBg.color = new Color(0.18f, 0.46f, 0.62f, 1f);
            _shopStateText.text = "OWNED";
            _shopStateText.color = new Color(0.07f, 0.15f, 0.26f, 1f);
        }
        else
        {
            if (!SetPillArt(_shopStateBg, "pill_grey", new Color(0.40f, 0.43f, 0.50f, 1f), 36f, 15f)) _shopStateBg.color = UiPalette.ButtonMuted;
            _shopStateText.text = "LOCKED";
            _shopStateText.color = SoftLightText;
        }
    }

    private void RefreshShopMoney()
    {
        if (_shopMoneyDigits != null) _shopMoneyDigits.text = GameManager.money.ToString("N0", CultureInfo.InvariantCulture);
    }

    private void SetShopAction(string label, string tileArt, Color bg, Color text, bool interactable)
    {
        if (_shopActionButton == null) return;
        _shopActionButton.interactable = interactable;
        SetTileState(_shopActionButton, tileArt, bg, text, 26f);
        Ui.SetButtonLabel(_shopActionButton, label);
        if (_shopActionLabel != null) _shopActionLabel.color = text;
    }

    private void RefreshShopAction()
    {
        if (_shopActionButton == null) return;
        CarData data = GameManager.instance != null ? GameManager.instance.GetCarData(_shopSelectedIndex) : null;
        if (data == null)
        {
            SetShopAction("UNAVAILABLE", "tile_grey", UiPalette.ButtonMuted, SoftLightText, false);
            return;
        }

        if (_shopSelectedIndex == GameManager.selectedCarIndex)
        {
            SetShopAction("SELECTED", "tile_blue", UiPalette.ButtonPrimary, LightTileText, false);
            return;
        }

        if (data.IsUnlock)
        {
            SetShopAction("SELECT", "tile_green", UiPalette.ButtonGood, LightTileText, true);
            return;
        }

        int price = data.PriceCoin;
        if (GameManager.money >= price)
        {
            SetShopAction("BUY  •  " + price.ToString(CultureInfo.InvariantCulture) + " COINS",
                "tile_gold", UiPalette.ButtonPrimary, DarkTileText, true);
        }
        else
        {
            bool denied = _shopDenyIndex == _shopSelectedIndex;
            SetShopAction(denied ? "NOT ENOUGH COINS" : "NEED " + price.ToString(CultureInfo.InvariantCulture) + " COINS",
                "tile_grey", UiPalette.ButtonMuted, denied ? new Color(1f, 0.62f, 0.56f, 1f) : SoftLightText, false);
        }
    }

    private void UpdateShopBars(float udt)
    {
        if (_shopStatFills == null) return;
        float t = JuiceSettings.ReduceMotion ? 1f : 1f - Mathf.Exp(-ShopBarLerpRate * Mathf.Min(udt, 0.05f));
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
            RefreshShopSelection(true);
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
            RefreshShopSelection(false);
            StartBuyShow();
        }
        else
        {
            _shopDenyIndex = _shopSelectedIndex;
            Sfx.PlayDeny();
            RefreshShopAction();
        }
    }

    // --- Rewarded ad coin button ---------------------------------------------
    private void RefreshShopAdButton()
    {
        if (_shopAdButton == null || _shopAdLabel == null) return;
        Color goodBg = new Color(0.16f, 0.56f, 0.42f, 1f);

        if (_shopAdBusy)
        {
            Ui.SetButtonLabel(_shopAdButton, "LOADING AD...");
            SetTileState(_shopAdButton, "tile_grey", UiPalette.ButtonMuted, UiPalette.Muted);
            if (_shopAdLabel != null) _shopAdLabel.color = UiPalette.Muted;
            if (_shopAdIcon != null)
            {
                _shopAdIcon.gameObject.SetActive(true);
                _shopAdIcon.color = new Color(1f, 1f, 1f, 0.45f);
            }
            _shopAdButton.interactable = false;
        }
        else if (!string.IsNullOrEmpty(_shopAdFeedback))
        {
            Ui.SetButtonLabel(_shopAdButton, _shopAdFeedback);
            if (_shopAdFeedbackGood)
            {
                SetTileState(_shopAdButton, "tile_green", goodBg, LightTileText);
                if (_shopAdLabel != null) _shopAdLabel.color = LightTileText;
            }
            else
            {
                SetTileState(_shopAdButton, "tile_grey", UiPalette.ButtonMuted, UiPalette.Amber);
                if (_shopAdLabel != null) _shopAdLabel.color = UiPalette.Amber;
            }
            if (_shopAdIcon != null) _shopAdIcon.gameObject.SetActive(false);
            _shopAdButton.interactable = true;
        }
        else
        {
            Ui.SetButtonLabel(_shopAdButton,
                "<size=26>WATCH AD</size>  •  +<color=#C77800>" + ShopAdCoinReward.ToString(CultureInfo.InvariantCulture) + " COINS</color>");
            SetTileState(_shopAdButton, "tile_gold", goodBg, DarkTileText);
            if (_shopAdLabel != null) _shopAdLabel.color = DarkTileText;
            if (_shopAdIcon != null)
            {
                _shopAdIcon.gameObject.SetActive(true);
                _shopAdIcon.color = Color.white;
            }
            _shopAdButton.interactable = true;
        }
    }

    private void HandleShopAdClick()
    {
        if (_shopAdBusy) return;
        if (AdvertiseManager.instance == null)
        {
            SetShopAdFeedback("NO AD AVAILABLE RIGHT NOW", false);
            RefreshShopAdButton();
            Sfx.PlayDeny();
            return;
        }
        Sfx.PlayClick();
        _shopAdBusy = true;
        _shopAdFeedback = string.Empty;
        _shopAdFeedbackTimer = 0f;
        RefreshShopAdButton();
        AdvertiseManager.instance.RequestRewarded(AdPlacement.ShopCoins, HandleShopAdResult);
        // The request can complete synchronously (Editor / no fill).
        if (_shopAdBusy) RefreshShopAdButton();
    }

    private void HandleShopAdResult(bool success)
    {
        _shopAdBusy = false;
        if (success)
        {
            GameManager.AddMoney(ShopAdCoinReward, true);
            Sfx.PlayUnlock();
            if (!JuiceSettings.ReduceMotion) EmitConfetti(20);
            if (_activeModal == ModalKind.Shop) ShowRewardBanner("popup_ad_reward", "AD REWARD", "+" + ShopAdCoinReward + " COINS");
            SetShopAdFeedback("+" + ShopAdCoinReward.ToString(CultureInfo.InvariantCulture) + " COINS ADDED!", true);
        }
        else
        {
            Sfx.PlayDeny();
            SetShopAdFeedback("NO AD AVAILABLE RIGHT NOW", false);
        }
        RefreshShopAdButton();
    }

    private void SetShopAdFeedback(string message, bool good)
    {
        _shopAdFeedback = message;
        _shopAdFeedbackGood = good;
        _shopAdFeedbackTimer = 2.6f;
    }

    private void UpdateShopAdFeedback(float udt)
    {
        if (_shopAdFeedbackTimer <= 0f) return;
        _shopAdFeedbackTimer -= udt;
        if (_shopAdFeedbackTimer > 0f) return;
        _shopAdFeedbackTimer = 0f;
        _shopAdFeedback = string.Empty;
        if (_shopRoot != null && _shopRoot.gameObject.activeSelf) RefreshShopAdButton();
    }

    // =======================================================================
    //  Missions modal (two tabs: rotating daily missions + career missions)
    // =======================================================================
    private void BuildMissions()
    {
        _missionsRoot = CreateModalRoot("MissionsModal", 680f, 900f, Vector2.zero, out _missionsGroup, out _missionsPanel);

        TextMeshProUGUI title = Ui.Text(_missionsPanel, "Title", "MISSIONS", 36f, UiPalette.Text, TextAlignmentOptions.Center, false, true);
        PlaceTC(title.rectTransform, 0f, -20f, 480f, 52f);

        _missionsSubtitle = Ui.Text(_missionsPanel, "Subtitle", "Fresh missions every day - claim before midnight!", 17f, UiPalette.Muted, TextAlignmentOptions.Center, false, false);
        PlaceTC(_missionsSubtitle.rectTransform, 0f, -74f, 600f, 28f);

        Button close = Ui.Button(_missionsPanel, "CloseButton", "X", 56f, 56f, UiPalette.ButtonMuted, UiPalette.Text, 24f, CloseMissions, false, true);
        PlaceTR((RectTransform)close.transform, -18f, -18f, 56f, 56f);
        StyleTileButton(close, "tile_grey", null, fontSize: 26f, border: 22f);

        // --- Tabs -----------------------------------------------------------
        _missionsDailyTab = Ui.Button(_missionsPanel, "DailyTab", "DAILY", 296f, 52f, UiPalette.ButtonPrimary, UiPalette.ButtonTextDark, 19f, () => SwitchMissionsTab(MissionsTabDaily), false, true);
        PlaceTC((RectTransform)_missionsDailyTab.transform, -154f, -110f, 296f, 52f);
        _missionsDailyTabIcon = StyleTileButton(_missionsDailyTab, "tile_gold", "star_gold", darkText: true, fontSize: 19f, border: 20f, iconSize: 30f, iconLeft: 22f);
        MakeBadge(_missionsDailyTab.transform, out _missionsDailyBadge, out _missionsDailyBadgeText, UiPalette.Red, UiPalette.Text, 18);
        _missionsDailyBadge.sizeDelta = new Vector2(34f, 34f);
        _missionsDailyBadge.anchoredPosition = new Vector2(-2f, -2f);

        _missionsCareerTab = Ui.Button(_missionsPanel, "CareerTab", "CAREER", 296f, 52f, new Color(0.17f, 0.23f, 0.4f, 1f), UiPalette.Text, 19f, () => SwitchMissionsTab(MissionsTabCareer), false, true);
        PlaceTC((RectTransform)_missionsCareerTab.transform, 154f, -110f, 296f, 52f);
        _missionsCareerTabIcon = StyleTileButton(_missionsCareerTab, "tile_gold", "trophy", darkText: true, fontSize: 19f, border: 20f, iconSize: 30f, iconLeft: 22f);
        MakeBadge(_missionsCareerTab.transform, out _missionsCareerBadge, out _missionsCareerBadgeText, UiPalette.Red, UiPalette.Text, 18);
        _missionsCareerBadge.sizeDelta = new Vector2(34f, 34f);
        _missionsCareerBadge.anchoredPosition = new Vector2(-2f, -2f);

        // --- Daily tab content (3 rotating daily missions) --------------------
        _missionsDailyRoot = Ui.Rect("DailyRoot", _missionsPanel);
        _missionsDailyRoot.Stretch();

        for (int i = 0; i < DailyMissionSystem.Count; i++)
        {
            int captured = i;
            RectTransform card = NewTL(_missionsDailyRoot, "DailyCard_" + i, 20f, -174f - i * 218f, 640f, 204f);
            Image bg = Ui.AddPanel(card, new Color(1f, 1f, 1f, 0.055f), false);

            RectTransform disc = NewTL(card, "IconDisc", 24f, -58f, 88f, 88f);
            Image iconBg = Ui.AddImage(disc, UiSprites.Circle, new Color(0.08f, 0.11f, 0.2f, 0.85f), false, Image.Type.Simple);
            RectTransform iconRt = NewTL(card, "Icon", 35f, -69f, 66f, 66f);
            Image icon = Ui.AddImage(iconRt, UiArt.Get("star_gold"), Color.white, false, Image.Type.Simple);
            icon.preserveAspect = true;

            TextMeshProUGUI rowTitle = Ui.Text(card, "Title", "Mission", 24f, UiPalette.Text, TextAlignmentOptions.Left, false, true);
            PlaceTL(rowTitle.rectTransform, 126f, -18f, 322f, 34f);

            TextMeshProUGUI rowDesc = Ui.Text(card, "Desc", "Description", 15f, UiPalette.Muted, TextAlignmentOptions.TopLeft, false, false, true);
            PlaceTL(rowDesc.rectTransform, 126f, -54f, 322f, 46f);

            RectTransform track = NewTL(card, "Track", 126f, -108f, 314f, 14f);
            Ui.AddPanel(track, new Color(0f, 0f, 0f, 0.38f), false, true);
            RectTransform fill = SetupBarFill(track, "Fill", UiPalette.Gold);
            SetBarFill(fill, 0f);

            TextMeshProUGUI progressText = Ui.Text(card, "Progress", "0 / 0", 15f, UiPalette.Muted, TextAlignmentOptions.Left, false, true);
            PlaceTL(progressText.rectTransform, 126f, -128f, 322f, 24f);

            RectTransform chip = NewTR(card, "RewardChip", -14f, -14f, 168f, 38f);
            Image chipBg = Ui.AddPanel(chip, new Color(0f, 0f, 0f, 0.3f), false, true);
            RectTransform billRt = Anchor(chip, "Bill", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 1f), new Vector2(34f, 22f));
            Image billImg = Ui.AddImage(billRt, UiArt.Get("banknote"), Color.white, false, Image.Type.Simple);
            billImg.preserveAspect = true;
            if (billImg.sprite == null) billRt.gameObject.SetActive(false);
            TextMeshProUGUI rewardText = Ui.Text(chip, "Text", "+0 COINS", 16f, UiPalette.Gold, TextAlignmentOptions.Right, false, true);
            rewardText.rectTransform.Stretch(46f, 3f, 10f, 2f);

            Button claim = Ui.Button(card, "ClaimButton", "CLAIM", 150f, 54f, UiPalette.ButtonPrimary, UiPalette.ButtonTextDark, 20f, null, false, true);
            PlaceTR((RectTransform)claim.transform, -14f, -100f, 150f, 54f);
            StyleTileButton(claim, "tile_green", null, fontSize: 20f, border: 24f);
            claim.onClick.AddListener(() => ClaimDailyMissionClick(captured));
            TextMeshProUGUI claimLabel = claim.GetComponentInChildren<TextMeshProUGUI>();

            RectTransform done = NewTR(card, "Done", -14f, -104f, 150f, 44f);
            RectTransform doneStarRt = Anchor(done, "Star", new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(16f, 0f), new Vector2(28f, 28f));
            Image doneStar = Ui.AddImage(doneStarRt, UiArt.Get("star_gold"), Color.white, false, Image.Type.Simple);
            doneStar.preserveAspect = true;
            if (doneStar.sprite == null) doneStarRt.gameObject.SetActive(false);
            TextMeshProUGUI doneText = Ui.Text(done, "Text", "CLAIMED", 20f, new Color(0.74f, 1f, 0.72f, 1f), TextAlignmentOptions.Left, false, true);
            PlaceTL(doneText.rectTransform, doneStar.sprite != null ? 34f : 0f, -8f, 116f, 28f);
            done.gameObject.SetActive(false);

            _dailyMissionRows[i] = new DailyMissionRow
            {
                root = card,
                bg = bg,
                iconBg = iconBg,
                icon = icon,
                title = rowTitle,
                desc = rowDesc,
                trackFill = fill,
                trackFillImage = fill.GetComponent<Image>(),
                progressText = progressText,
                rewardChipBg = chipBg,
                rewardText = rewardText,
                button = claim,
                buttonLabel = claimLabel,
                doneRoot = done
            };
        }

        _missionsCountdown = Ui.Text(_missionsDailyRoot, "Countdown", "NEW MISSIONS IN  00:00:00", 16f, UiPalette.Muted, TextAlignmentOptions.Center, false, true);
        PlaceBC(_missionsCountdown.rectTransform, 0f, 34f, 560f, 26f);

        // --- Career tab content (6 long-term missions) ------------------------
        _missionsCareerRoot = Ui.Rect("CareerRoot", _missionsPanel);
        _missionsCareerRoot.Stretch();

        for (int i = 0; i < MissionControler.MissionCount; i++)
        {
            int captured = i;
            RectTransform row = NewTL(_missionsCareerRoot, "MissionRow_" + i, 20f, -174f - i * 114f, 640f, 104f);
            Image bg = Ui.AddPanel(row, new Color(1f, 1f, 1f, 0.055f), false, true);

            RectTransform badgeBack = Anchor(row, "BadgeBack", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(62f, 62f));
            Ui.AddImage(badgeBack, UiSprites.Circle, new Color(0.04f, 0.06f, 0.11f, 0.55f), false);
            RectTransform badge = Anchor(row, "Badge", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(54f, 54f));
            Image badgeBg = Ui.AddImage(badge, UiSprites.Circle, UiPalette.ButtonMuted, false);
            TextMeshProUGUI badgeText = Ui.Text(badge, "Text", "KM", 19f, UiPalette.Text, TextAlignmentOptions.Center, false, true);
            badgeText.rectTransform.Stretch();

            TextMeshProUGUI rowTitle = Ui.Text(row, "Title", "Mission", 21f, UiPalette.Text, TextAlignmentOptions.Left, false, true);
            PlaceTL(rowTitle.rectTransform, 88f, -8f, 374f, 28f);

            TextMeshProUGUI rowDesc = Ui.Text(row, "Desc", "Description", 14f, UiPalette.Muted, TextAlignmentOptions.Left, false, false, false);
            PlaceTL(rowDesc.rectTransform, 88f, -36f, 374f, 22f);

            RectTransform track = NewTL(row, "Track", 88f, -62f, 270f, 12f);
            Ui.AddPanel(track, new Color(0f, 0f, 0f, 0.32f), false, true);
            RectTransform fill = SetupBarFill(track, "Fill", UiPalette.Gold);
            SetBarFill(fill, 0f);

            TextMeshProUGUI progressText = Ui.Text(row, "Progress", "0 / 0", 14f, UiPalette.Muted, TextAlignmentOptions.Right, false, true);
            PlaceTL(progressText.rectTransform, 362f, -56f, 112f, 24f);

            Button claim = Ui.Button(row, "ClaimButton", "CLAIM", 150f, 58f, UiPalette.ButtonPrimary, UiPalette.ButtonTextDark, 19f, null, false, true);
            PlaceTR((RectTransform)claim.transform, -12f, -21f, 150f, 58f);
            StyleTileButton(claim, "tile_green", null, fontSize: 19f, border: 24f);
            claim.onClick.AddListener(() => ClaimMissionClick(captured));
            TextMeshProUGUI claimLabel = claim.GetComponentInChildren<TextMeshProUGUI>();

            _missionRows[i] = new MissionRow
            {
                root = row,
                bg = bg,
                badgeBg = badgeBg,
                badgeText = badgeText,
                title = rowTitle,
                desc = rowDesc,
                trackFill = fill,
                progressText = progressText,
                button = claim,
                buttonLabel = claimLabel
            };
        }

        RefreshMissionsModal();
    }

    private void SwitchMissionsTab(int tab)
    {
        if (_missionsTab == tab) return;
        _missionsTab = tab;
        Sfx.PlayClick();
        RefreshMissionsModal();
    }

    private void CloseMissions()
    {
        Sfx.PlayBack();
        HideModal();
    }

    private static void RefreshTabBadge(RectTransform badge, TextMeshProUGUI badgeText, int count)
    {
        if (badge == null) return;
        bool show = count > 0;
        if (badge.gameObject.activeSelf != show) badge.gameObject.SetActive(show);
        if (badgeText != null) badgeText.text = count > 9 ? "9+" : count.ToString(CultureInfo.InvariantCulture);
    }

    private void RefreshMissionsTabBadges()
    {
        int dailyClaimable = DailyMissionSystem.ClaimableCount;
        int careerClaimable = MissionControler.ClaimableCount;
        bool daily = _missionsTab == MissionsTabDaily;

        if (_missionsDailyTab != null)
        {
            SetTileState(_missionsDailyTab, daily ? "tile_gold" : "tile_grey",
                daily ? UiPalette.ButtonPrimary : UiPalette.ButtonMuted,
                daily ? DarkTileText : SoftLightText, 19f, 20f);
        }
        if (_missionsCareerTab != null)
        {
            SetTileState(_missionsCareerTab, daily ? "tile_grey" : "tile_gold",
                daily ? UiPalette.ButtonMuted : UiPalette.ButtonPrimary,
                daily ? SoftLightText : DarkTileText, 19f, 20f);
        }
        if (_missionsDailyTabIcon != null) _missionsDailyTabIcon.color = daily ? Color.white : new Color(1f, 1f, 1f, 0.78f);
        if (_missionsCareerTabIcon != null) _missionsCareerTabIcon.color = daily ? new Color(1f, 1f, 1f, 0.78f) : Color.white;

        RefreshTabBadge(_missionsDailyBadge, _missionsDailyBadgeText, dailyClaimable);
        RefreshTabBadge(_missionsCareerBadge, _missionsCareerBadgeText, careerClaimable);

        if (_missionsDailyRoot != null) _missionsDailyRoot.gameObject.SetActive(daily);
        if (_missionsCareerRoot != null) _missionsCareerRoot.gameObject.SetActive(!daily);
    }

    private void RefreshMissionsModal()
    {
        if (_missionsPanel == null) return;
        RefreshMissionsTabBadges();

        bool daily = _missionsTab == MissionsTabDaily;
        int claimable = daily ? DailyMissionSystem.ClaimableCount : MissionControler.ClaimableCount;
        if (_missionsSubtitle != null)
        {
            if (claimable > 0)
            {
                _missionsSubtitle.text = claimable == 1
                    ? "1 reward ready to claim!"
                    : claimable.ToString(CultureInfo.InvariantCulture) + " rewards ready to claim!";
                _missionsSubtitle.color = new Color(1f, 0.86f, 0.4f, 1f);
            }
            else
            {
                _missionsSubtitle.text = daily ? "Fresh missions every day - claim before midnight!" : "Complete missions to earn coins";
                _missionsSubtitle.color = UiPalette.Muted;
            }
        }

        if (daily) RefreshDailyMissionRows();
        else RefreshCareerMissionRows();

        _lastCountdownSeconds = -1;
        UpdateMissionsCountdown();
    }

    private void RefreshDailyMissionRows()
    {
        if (_dailyMissionRows == null) return;
        for (int i = 0; i < _dailyMissionRows.Length; i++)
        {
            DailyMissionRow row = _dailyMissionRows[i];
            if (row == null || row.root == null) continue;

            bool claimed = DailyMissionSystem.IsClaimed(i);
            bool canClaim = DailyMissionSystem.IsClaimable(i);
            int progress = DailyMissionSystem.GetProgress(i);
            int target = Mathf.Max(1, DailyMissionSystem.GetTarget(i));
            int reward = DailyMissionSystem.GetReward(i);
            float p01 = DailyMissionSystem.GetProgress01(i);
            Color col = DailyMissionSystem.GetColor(i);

            string tile = claimed ? "tile_grey" : (canClaim ? "tile_gold" : "tile_blue");
            if (!SetImageTile(row.bg, tile, 26f))
            {
                row.bg.color = claimed ? new Color(0.34f, 0.37f, 0.42f, 0.95f) : (canClaim ? new Color(0.88f, 0.7f, 0.14f, 0.96f) : new Color(0.16f, 0.34f, 0.56f, 0.95f));
            }

            if (row.iconBg != null)
            {
                row.iconBg.color = claimed
                    ? new Color(0.07f, 0.08f, 0.1f, 0.5f)
                    : new Color(col.r * 0.26f + 0.03f, col.g * 0.26f + 0.04f, col.b * 0.26f + 0.07f, 0.86f);
            }
            if (row.icon != null)
            {
                Sprite art = UiArt.Get(DailyMissionSystem.GetArt(i));
                row.icon.sprite = art != null ? art : UiArt.Get("star_gold");
                row.icon.color = claimed ? new Color(1f, 1f, 1f, 0.6f) : Color.white;
            }

            Color titleCol, descCol, progCol;
            if (canClaim)
            {
                titleCol = DarkTileText;
                descCol = new Color(0.25f, 0.17f, 0.04f, 0.9f);
                progCol = DarkTileText;
            }
            else if (claimed)
            {
                titleCol = new Color(0.9f, 0.93f, 0.96f, 0.82f);
                descCol = new Color(0.86f, 0.9f, 0.94f, 0.66f);
                progCol = new Color(0.74f, 1f, 0.72f, 1f);
            }
            else
            {
                titleCol = LightTileText;
                descCol = SoftLightText;
                progCol = LightTileText;
            }

            row.title.text = DailyMissionSystem.GetTitle(i);
            row.title.color = titleCol;
            row.desc.text = DailyMissionSystem.GetDescription(i);
            row.desc.color = descCol;

            SetBarFill(row.trackFill, claimed ? 1f : p01);
            if (row.trackFillImage != null)
            {
                row.trackFillImage.color = claimed ? new Color(0.62f, 0.92f, 0.6f, 1f) : Color.Lerp(col, Color.white, 0.2f);
            }
            if (claimed)
            {
                row.progressText.text = "DONE";
                row.progressText.color = progCol;
            }
            else
            {
                row.progressText.text = progress.ToString(CultureInfo.InvariantCulture) + " / " + target.ToString(CultureInfo.InvariantCulture);
                row.progressText.color = canClaim ? DarkTileText : progCol;
            }

            Color chipTint;
            Color rewardCol;
            if (canClaim)
            {
                chipTint = new Color(0.21f, 0.17f, 0.11f, 0.92f);
                rewardCol = new Color(1f, 0.86f, 0.42f, 1f);
            }
            else if (claimed)
            {
                chipTint = new Color(0.24f, 0.26f, 0.3f, 0.92f);
                rewardCol = new Color(0.8f, 0.94f, 0.8f, 1f);
            }
            else
            {
                chipTint = new Color(0.11f, 0.17f, 0.29f, 0.9f);
                rewardCol = new Color(1f, 0.86f, 0.42f, 1f);
            }
            if (row.rewardChipBg != null && !SetPillArt(row.rewardChipBg, "pill_grey", chipTint, 36f, 15f))
            {
                row.rewardChipBg.color = chipTint;
            }
            if (row.rewardText != null)
            {
                row.rewardText.text = "+" + reward.ToString(CultureInfo.InvariantCulture) + " COINS";
                row.rewardText.color = rewardCol;
            }

            if (row.doneRoot != null) row.doneRoot.gameObject.SetActive(claimed);
            if (row.button != null)
            {
                row.button.gameObject.SetActive(!claimed);
                if (!claimed)
                {
                    row.button.interactable = canClaim;
                    if (canClaim)
                    {
                        Ui.SetButtonLabel(row.button, "CLAIM +" + reward.ToString(CultureInfo.InvariantCulture));
                        SetTileState(row.button, "tile_green", UiPalette.ButtonPrimary, LightTileText, 20f, 24f);
                    }
                    else
                    {
                        Ui.SetButtonLabel(row.button, "IN PROGRESS");
                        SetTileState(row.button, "tile_grey", UiPalette.ButtonMuted, SoftLightText, 16f, 24f);
                    }
                    if (row.buttonLabel != null)
                    {
                        row.buttonLabel.color = canClaim ? LightTileText : SoftLightText;
                        row.buttonLabel.fontSize = canClaim ? 20f : 16f;
                    }
                }
            }
        }
    }

    private void RefreshCareerMissionRows()
    {
        if (_missionRows == null) return;
        for (int i = 0; i < _missionRows.Length; i++)
        {
            MissionRow row = _missionRows[i];
            if (row == null || row.root == null) continue;

            bool claimed = MissionControler.IsClaimed(i);
            bool canClaim = MissionControler.IsClaimable(i);
            int progress = MissionControler.GetProgress(i);
            int target = Mathf.Max(1, MissionControler.GetTarget(i));
            int reward = MissionControler.GetReward(i);
            float p01 = MissionControler.GetProgress01(i);
            Color col = MissionControler.GetColor(i);

            string tile = claimed ? "tile_grey" : (canClaim ? "tile_gold" : "tile_blue");
            if (SetImageTile(row.bg, tile, 24f))
            {
                row.bg.color = claimed
                    ? new Color(0.44f, 0.48f, 0.55f, 1f)
                    : (canClaim ? new Color(1f, 0.97f, 0.84f, 1f) : new Color(0.30f, 0.35f, 0.52f, 1f));
            }
            else
            {
                row.bg.color = canClaim
                    ? new Color(col.r, col.g, col.b, 0.18f)
                    : (claimed ? new Color(1f, 1f, 1f, 0.028f) : new Color(1f, 1f, 1f, 0.055f));
            }

            Color titleCol, descCol, progCol;
            if (canClaim)
            {
                titleCol = DarkTileText;
                descCol = new Color(0.25f, 0.17f, 0.04f, 0.9f);
                progCol = DarkTileText;
            }
            else if (claimed)
            {
                titleCol = new Color(0.76f, 0.82f, 0.9f, 0.8f);
                descCol = new Color(0.7f, 0.76f, 0.86f, 0.58f);
                progCol = new Color(0.74f, 1f, 0.72f, 1f);
            }
            else
            {
                titleCol = LightTileText;
                descCol = SoftLightText;
                progCol = LightTileText;
            }

            row.badgeBg.color = claimed
                ? UiPalette.ButtonGood
                : (canClaim ? Color.Lerp(col, Color.white, 0.12f) : new Color(col.r, col.g, col.b, 0.34f));
            row.badgeText.text = claimed ? "OK" : MissionControler.GetBadge(i);
            row.badgeText.color = (claimed || canClaim) ? DarkTileText : Color.Lerp(col, Color.white, 0.25f);

            row.title.text = MissionControler.GetTitle(i);
            row.title.color = titleCol;
            row.desc.text = MissionControler.GetDescription(i);
            row.desc.color = descCol;

            SetBarFill(row.trackFill, claimed ? 1f : p01);
            Image fillImg = row.trackFill != null ? row.trackFill.GetComponent<Image>() : null;
            if (fillImg != null)
            {
                fillImg.color = claimed ? new Color(0.62f, 0.92f, 0.6f, 1f) : Color.Lerp(col, Color.white, 0.15f);
            }

            if (claimed)
            {
                row.progressText.text = "DONE";
                row.progressText.color = progCol;
            }
            else
            {
                row.progressText.text = progress.ToString(CultureInfo.InvariantCulture) + " / " + target.ToString(CultureInfo.InvariantCulture);
                row.progressText.color = canClaim ? DarkTileText : progCol;
            }

            if (row.button != null)
            {
                row.button.interactable = canClaim;
                if (canClaim)
                {
                    Ui.SetButtonLabel(row.button, "CLAIM +" + reward.ToString(CultureInfo.InvariantCulture));
                    SetTileState(row.button, "tile_green", UiPalette.ButtonPrimary, LightTileText, 19f, 24f);
                    if (row.buttonLabel != null)
                    {
                        row.buttonLabel.color = LightTileText;
                        row.buttonLabel.fontSize = 19f;
                    }
                }
                else if (claimed)
                {
                    Ui.SetButtonLabel(row.button, "CLAIMED");
                    SetTileState(row.button, "tile_grey", UiPalette.ButtonMuted, new Color(0.74f, 1f, 0.72f, 1f), 17f, 24f);
                    if (row.buttonLabel != null)
                    {
                        row.buttonLabel.color = new Color(0.74f, 1f, 0.72f, 1f);
                        row.buttonLabel.fontSize = 17f;
                    }
                }
                else
                {
                    Ui.SetButtonLabel(row.button, "IN PROGRESS");
                    SetTileState(row.button, "tile_grey", UiPalette.ButtonMuted, SoftLightText, 14f, 24f);
                    if (row.buttonLabel != null)
                    {
                        row.buttonLabel.color = SoftLightText;
                        row.buttonLabel.fontSize = 14f;
                    }
                }
            }
        }
    }

    private void ClaimMissionClick(int index)
    {
        int before = GameManager.money;
        if (MissionControler.ClaimMission(index))
        {
            ShowRewardBanner("popup_reward_claimed", "REWARD CLAIMED", "+" + (GameManager.money - before) + " COINS");
            Sfx.PlayUnlock();
            if (!JuiceSettings.ReduceMotion) EmitConfetti(24);
        }
        else
        {
            Sfx.PlayDeny();
        }
        RefreshMissionsModal();
    }

    private void ClaimDailyMissionClick(int index)
    {
        int before = GameManager.money;
        if (DailyMissionSystem.Claim(index))
        {
            ShowRewardBanner("popup_reward_claimed", "REWARD CLAIMED", "+" + (GameManager.money - before) + " COINS");
            Sfx.PlayUnlock();
            if (!JuiceSettings.ReduceMotion) EmitConfetti(24);
        }
        else
        {
            Sfx.PlayDeny();
        }
        RefreshMissionsModal();
    }

    // =======================================================================
    //  Daily reward modal
    // =======================================================================
    private void BuildDaily()
    {
        _dailyRoot = CreateModalRoot("DailyModal", 660f, 640f, Vector2.zero, out _dailyGroup, out _dailyPanel);

        AddArt(_dailyPanel, "star_gold", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-186f, -45f), new Vector2(32f, 32f));
        AddArt(_dailyPanel, "star_gold", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(186f, -45f), new Vector2(32f, 32f));
        TextMeshProUGUI title = Ui.Text(_dailyPanel, "Title", "DAILY REWARD", 34f, UiPalette.Text, TextAlignmentOptions.Center, false, true);
        PlaceTC(title.rectTransform, 0f, -20f, 480f, 50f);

        Button close = Ui.Button(_dailyPanel, "CloseButton", "X", 52f, 52f, UiPalette.ButtonMuted, UiPalette.Text, 22f, CloseDaily, false, true);
        PlaceTR((RectTransform)close.transform, -16f, -16f, 52f, 52f);
        StyleTileButton(close, "tile_grey", null, fontSize: 24f, border: 22f);

        _dailySubtitle = Ui.Text(_dailyPanel, "Subtitle", "", 16f, UiPalette.Muted, TextAlignmentOptions.Center, false, false);
        PlaceTC(_dailySubtitle.rectTransform, 0f, -72f, 600f, 26f);

        for (int i = 0; i < DailyRewardSystem.Count; i++)
        {
            float x;
            float y;
            if (i < 4)
            {
                x = -228f + i * 152f;
                y = -110f;
            }
            else
            {
                x = -152f + (i - 4) * 152f;
                y = -272f;
            }

            RectTransform card = Ui.Rect("DailyCard_" + i, _dailyPanel);
            PlaceTC(card, x, y, 140f, 150f);
            Image bg = Ui.AddPanel(card, new Color(1f, 1f, 1f, 0.055f), false);

            TextMeshProUGUI day = Ui.Text(card, "Day", "DAY " + (i + 1).ToString(CultureInfo.InvariantCulture), 14f, UiPalette.Muted, TextAlignmentOptions.Center, false, true);
            PlaceTC(day.rectTransform, 0f, -8f, 128f, 20f);

            RectTransform iconRt = NewTC(card, "Icon", 0f, -26f, 38f, 38f);
            Image icon = Ui.AddImage(iconRt, null, Color.white, false, Image.Type.Simple);
            icon.preserveAspect = true;
            iconRt.gameObject.SetActive(false);

            TextMeshProUGUI value = Ui.Text(card, "Value", "+" + DailyRewardSystem.Reward(i).ToString(CultureInfo.InvariantCulture), 28f, UiPalette.Gold, TextAlignmentOptions.Center, true);
            PlaceTC(value.rectTransform, 0f, -64f, 132f, 34f);

            TextMeshProUGUI state = Ui.Text(card, "State", "LOCKED", 13f, UiPalette.Muted, TextAlignmentOptions.Center, false, true);
            PlaceTC(state.rectTransform, 0f, -98f, 128f, 18f);

            OutlineText(day, 0.18f);
            OutlineText(value, 0.18f);
            OutlineText(state, 0.18f);

            _dailyCards[i] = new DailyCard
            {
                root = card,
                bg = bg,
                icon = icon,
                day = day,
                value = value,
                state = state
            };
        }

        TextMeshProUGUI hint = Ui.Text(_dailyPanel, "Hint", "Claim every day to climb the streak  •  A missed day resets to Day 1", 14f, UiPalette.Muted, TextAlignmentOptions.Center, false, false);
        PlaceBC(hint.rectTransform, 0f, 116f, 600f, 24f);

        _dailyClaimButton = Ui.Button(_dailyPanel, "ClaimButton", "CLAIM", 560f, 78f, UiPalette.ButtonPrimary, UiPalette.ButtonTextDark, 26f, ClaimDailyClick, false, true);
        PlaceBC((RectTransform)_dailyClaimButton.transform, 0f, 26f, 560f, 78f);
        _dailyClaimIcon = StyleTileButton(_dailyClaimButton, "tile_gold", "gift", darkText: true, fontSize: 26f, iconSize: 42f, iconLeft: 30f);
        _dailyClaimLabel = _dailyClaimButton.GetComponentInChildren<TextMeshProUGUI>();

        RefreshDailyModal();
    }

    private void CloseDaily()
    {
        Sfx.PlayBack();
        HideModal();
    }

    private void RefreshDailyModal()
    {
        if (_dailyCards == null) return;
        int count = DailyRewardSystem.Count;
        int today = DailyRewardSystem.ActiveIndex;
        bool claimedToday = DailyRewardSystem.ClaimedToday;
        int claimedCount = DailyRewardSystem.ClaimedCount;

        for (int i = 0; i < _dailyCards.Length; i++)
        {
            DailyCard card = _dailyCards[i];
            if (card == null || card.root == null) continue;
            card.root.localScale = Vector3.one;

            bool claimed = i < claimedCount;
            bool isToday = !claimedToday && i == today;
            string tile = claimed ? "tile_green" : (isToday ? "tile_gold" : "tile_grey");
            if (!SetImageTile(card.bg, tile, 22f))
            {
                card.bg.color = claimed
                    ? new Color(0.16f, 0.52f, 0.34f, 0.9f)
                    : (isToday ? new Color(0.9f, 0.72f, 0.15f, 0.95f) : new Color(1f, 1f, 1f, 0.055f));
            }

            if (card.icon != null)
            {
                Sprite iconSprite = UiArt.Get(claimed ? "star_gold" : (isToday ? "gift" : "lock"));
                card.icon.sprite = iconSprite;
                card.icon.gameObject.SetActive(iconSprite != null);
                card.icon.color = claimed
                    ? Color.white
                    : (isToday ? Color.white : new Color(1f, 1f, 1f, 0.5f));
            }

            card.day.text = "DAY " + (i + 1).ToString(CultureInfo.InvariantCulture);
            if (claimed)
            {
                card.day.color = new Color(0.93f, 0.98f, 0.94f, 0.95f);
                card.value.color = new Color(0.93f, 1f, 0.9f, 1f);
                card.state.text = "CLAIMED";
                card.state.color = new Color(0.86f, 1f, 0.84f, 1f);
            }
            else if (isToday)
            {
                card.day.color = DarkTileText;
                card.value.color = DarkTileText;
                card.state.text = "TODAY";
                card.state.color = DarkTileText;
            }
            else
            {
                card.day.color = SoftLightText;
                card.value.color = new Color(0.93f, 0.95f, 1f, 0.8f);
                card.state.text = "LOCKED";
                card.state.color = new Color(0.86f, 0.9f, 1f, 0.72f);
            }
        }

        if (_dailySubtitle != null)
        {
            if (claimedToday)
            {
                int nextDay = today >= count - 1 ? 0 : today + 1;
                _dailySubtitle.text = "Day " + (today + 1).ToString(CultureInfo.InvariantCulture) + " claimed  •  Come back tomorrow for "
                    + DailyRewardSystem.Reward(nextDay).ToString(CultureInfo.InvariantCulture) + " coins";
                _dailySubtitle.color = UiPalette.Green;
            }
            else
            {
                _dailySubtitle.text = "Day " + (today + 1).ToString(CultureInfo.InvariantCulture) + " of " + count.ToString(CultureInfo.InvariantCulture)
                    + "  •  Claim " + DailyRewardSystem.Reward(today).ToString(CultureInfo.InvariantCulture) + " coins";
                _dailySubtitle.color = UiPalette.Muted;
            }
        }

        if (_dailyClaimButton != null)
        {
            if (claimedToday)
            {
                _dailyClaimButton.interactable = false;
                Ui.SetButtonLabel(_dailyClaimButton, "CLAIMED  •  COME BACK TOMORROW");
                SetTileState(_dailyClaimButton, "tile_grey", UiPalette.ButtonMuted, SoftLightText, 20f);
                if (_dailyClaimIcon != null) _dailyClaimIcon.gameObject.SetActive(false);
                if (_dailyClaimLabel != null)
                {
                    _dailyClaimLabel.color = SoftLightText;
                    _dailyClaimLabel.fontSize = 20f;
                }
            }
            else
            {
                _dailyClaimButton.interactable = true;
                Ui.SetButtonLabel(_dailyClaimButton, "CLAIM +" + DailyRewardSystem.Reward(today).ToString(CultureInfo.InvariantCulture) + " COINS");
                SetTileState(_dailyClaimButton, "tile_gold", UiPalette.ButtonPrimary, DarkTileText, 26f);
                if (_dailyClaimIcon != null)
                {
                    _dailyClaimIcon.gameObject.SetActive(true);
                    _dailyClaimIcon.color = Color.white;
                }
                if (_dailyClaimLabel != null)
                {
                    _dailyClaimLabel.color = DarkTileText;
                    _dailyClaimLabel.fontSize = 26f;
                }
            }
        }
    }

    private void ClaimDailyClick()
    {
        int before = GameManager.money;
        if (DailyRewardSystem.Claim())
        {
            ShowRewardBanner("popup_reward_claimed", "REWARD CLAIMED", "+" + (GameManager.money - before) + " COINS");
            Sfx.PlayUnlock();
            if (!JuiceSettings.ReduceMotion) EmitConfetti(30);
        }
        else
        {
            Sfx.PlayDeny();
        }
        RefreshDailyModal();
    }
}
