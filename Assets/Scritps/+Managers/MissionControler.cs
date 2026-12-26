using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Tracks the curated mission list, persists progress in PlayerPrefs and awards
/// coin rewards when the player claims a completed mission. The serialized
/// <see cref="missionObject"/> reference is kept so existing scenes stay valid.
/// </summary>
public class MissionControler : MonoBehaviour , IGameStateController
{
    public static MissionControler instance { get; private set; }
    [SerializeField] private MissionObject missionObject;

    public const int MissionCount = 6;

    public sealed class MissionDef
    {
        public string id;
        public string title;
        public string description;
        public string badge;
        public int target;
        public int reward;
        public Color color;
    }

    private const int IndexDistanceShort = 0;
    private const int IndexDistanceLong = 1;
    private const int IndexDriftBank = 2;
    private const int IndexNearMiss = 3;
    private const int IndexChain = 4;
    private const int IndexRefuel = 5;

    private static readonly MissionDef[] Defs =
    {
        new MissionDef
        {
            id = "dist500", title = "First Miles", description = "Drive 500 m in total",
            badge = "KM", target = 500, reward = 100, color = new Color(0.36f, 0.9f, 1f, 1f)
        },
        new MissionDef
        {
            id = "dist2000", title = "Road Regular", description = "Drive 2,000 m in total",
            badge = "KM", target = 2000, reward = 250, color = new Color(0.36f, 0.9f, 1f, 1f)
        },
        new MissionDef
        {
            id = "drift3000", title = "Drift Banker", description = "Bank 3,000 drift points",
            badge = "DR", target = 3000, reward = 150, color = new Color(1f, 0.82f, 0.25f, 1f)
        },
        new MissionDef
        {
            id = "near5", title = "Close Call", description = "Land 5 near misses",
            badge = "NM", target = 5, reward = 120, color = new Color(1f, 0.58f, 0.18f, 1f)
        },
        new MissionDef
        {
            id = "chain4", title = "Chain Master", description = "Reach a x3.0 chain (4 drifts) in one run",
            badge = "CH", target = 4, reward = 180, color = new Color(0.42f, 0.95f, 0.52f, 1f)
        },
        new MissionDef
        {
            id = "refuel3", title = "Pit Stop", description = "Refuel 3 times",
            badge = "RF", target = 3, reward = 100, color = new Color(0.68f, 0.48f, 1f, 1f)
        }
    };

    private static readonly int[] Progress = new int[MissionCount];
    private static readonly bool[] Claimed = new bool[MissionCount];
    private static bool _loaded;

    public static event Action OnMissionsChanged;

    private ScoreManager _boundScore;

    // =======================================================================
    //  Static mission API
    // =======================================================================
    public static int Count => MissionCount;

    public static string GetTitle(int index) => Valid(index) ? Defs[index].title : string.Empty;
    public static string GetDescription(int index) => Valid(index) ? Defs[index].description : string.Empty;
    public static string GetBadge(int index) => Valid(index) ? Defs[index].badge : string.Empty;
    public static int GetTarget(int index) => Valid(index) ? Defs[index].target : 0;
    public static int GetReward(int index) => Valid(index) ? Defs[index].reward : 0;
    public static Color GetColor(int index) => Valid(index) ? Defs[index].color : Color.white;

    public static int GetProgress(int index)
    {
        EnsureLoaded();
        return Valid(index) ? Progress[index] : 0;
    }

    public static float GetProgress01(int index)
    {
        if (!Valid(index)) return 0f;
        int target = Mathf.Max(1, Defs[index].target);
        return Mathf.Clamp01(GetProgress(index) / (float)target);
    }

    public static bool IsClaimed(int index)
    {
        EnsureLoaded();
        return Valid(index) && Claimed[index];
    }

    public static bool IsClaimable(int index)
    {
        EnsureLoaded();
        return Valid(index) && !Claimed[index] && Progress[index] >= Defs[index].target;
    }

    public static int ClaimableCount
    {
        get
        {
            EnsureLoaded();
            int count = 0;
            for (int i = 0; i < MissionCount; i++)
            {
                if (!Claimed[i] && Progress[i] >= Defs[i].target) count++;
            }
            return count;
        }
    }

    public static bool ClaimMission(int index)
    {
        EnsureLoaded();
        if (!Valid(index)) return false;
        if (Claimed[index] || Progress[index] < Defs[index].target) return false;

        Claimed[index] = true;
        PlayerPrefs.SetInt(ClaimedKey(index), 1);
        PlayerPrefs.Save();
        GameManager.AddMoney(Defs[index].reward, true);
        OnMissionsChanged?.Invoke();
        return true;
    }

    private static bool Valid(int index) => index >= 0 && index < MissionCount;

    private static string ProgressKey(int index) => "Mission.Progress." + Defs[index].id;
    private static string ClaimedKey(int index) => "Mission.Claimed." + Defs[index].id;

    private static void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;
        for (int i = 0; i < MissionCount; i++)
        {
            Progress[i] = Mathf.Clamp(PlayerPrefs.GetInt(ProgressKey(i), 0), 0, Defs[i].target);
            Claimed[i] = PlayerPrefs.GetInt(ClaimedKey(i), 0) == 1;
        }
    }

    private static void AddProgress(int index, int delta, bool save = false)
    {
        if (!Valid(index) || delta <= 0) return;
        EnsureLoaded();
        if (Claimed[index]) return;
        int target = Defs[index].target;
        if (Progress[index] >= target) return;

        int next = Mathf.Clamp(Progress[index] + delta, 0, target);
        if (next == Progress[index]) return;

        Progress[index] = next;
        PlayerPrefs.SetInt(ProgressKey(index), next);
        if (save || next >= target) PlayerPrefs.Save();
        OnMissionsChanged?.Invoke();
    }

    private static void SetProgressMax(int index, int value)
    {
        if (!Valid(index)) return;
        EnsureLoaded();
        if (Claimed[index]) return;
        int target = Defs[index].target;
        int clamped = Mathf.Clamp(value, 0, target);
        if (clamped <= Progress[index]) return;

        Progress[index] = clamped;
        PlayerPrefs.SetInt(ProgressKey(index), clamped);
        if (clamped >= target) PlayerPrefs.Save();
        OnMissionsChanged?.Invoke();
    }

    // =======================================================================
    //  Instance lifecycle
    // =======================================================================
    private void Awake()
    {
        if (instance == null) instance = this; else Destroy(this);

        EnsureLoaded();
        GameManager.OnInitializeGameStateController(this);
    }

    private void Start()
    {
        EnsureLoaded();
        DailyMissionSystem.EnsureToday();
        BindScoreManager();
    }

    private void Update()
    {
        BindScoreManager();
        DailyMissionSystem.EnsureToday();
    }

    private void OnDestroy()
    {
        UnbindScoreManager();
        if (instance == this) instance = null;
        GameManager.OnDeleteGameStateController(this);
    }

    private void BindScoreManager()
    {
        ScoreManager score = ScoreManager.instance;
        if (ReferenceEquals(score, _boundScore)) return;
        UnbindScoreManager();
        if (score == null) return;
        _boundScore = score;
        score.DriftBanked += HandleDriftBanked;
        score.NearMiss += HandleNearMiss;
        score.Refueled += HandleRefueled;
        score.RunCompleted += HandleRunCompleted;
    }

    private void UnbindScoreManager()
    {
        if (_boundScore == null) return;
        _boundScore.DriftBanked -= HandleDriftBanked;
        _boundScore.NearMiss -= HandleNearMiss;
        _boundScore.Refueled -= HandleRefueled;
        _boundScore.RunCompleted -= HandleRunCompleted;
        _boundScore = null;
    }

    private static void HandleDriftBanked(int points, int combo)
    {
        AddProgress(IndexDriftBank, points, false);
        SetProgressMax(IndexChain, combo);
        DailyMissionSystem.NotifyDriftBanked(points, combo);
    }

    private static void HandleNearMiss(int bonus)
    {
        AddProgress(IndexNearMiss, 1, false);
        DailyMissionSystem.NotifyNearMiss();
    }

    private static void HandleRefueled(int bonus)
    {
        AddProgress(IndexRefuel, 1, false);
        DailyMissionSystem.NotifyRefueled();
    }

    private static void HandleRunCompleted(RunSummary summary)
    {
        if (summary == null) return;
        AddProgress(IndexDistanceShort, summary.distanceMeters, false);
        AddProgress(IndexDistanceLong, summary.distanceMeters, false);
        SetProgressMax(IndexChain, summary.maxCombo);
        PlayerPrefs.Save();
        DailyMissionSystem.NotifyRunCompleted(summary);
    }

    // =======================================================================
    //  IGameStateController
    // =======================================================================
    #region IGameStateController
    public void OnInitializeAction(GameState previousState)
    {
        
    }

    public void OnMenuAction(GameState previousState)
    {
        
    }

    public void OnPlayAction(GameState previousState)
    {
        
    }

    public void OnWaitForLoseAction(GameState previousState)
    {
        
    }

    public void OnShowAdAction(GameState previousState)
    {
        
    }

    public void OnContnueAction(GameState previousState)
    {
        
    }

    public void OnFinishAction(GameState previousState)
    {
        
    }

    public void OnRestartAction(GameState previousState)
    {
        
    }

    #endregion
}

/// <summary>
/// Seven day login streak. The reward advances one step when the player claims on
/// consecutive days and resets to day 1 after a missed day.
/// </summary>
public static class DailyRewardSystem
{
    private static readonly int[] Rewards = { 100, 150, 200, 300, 400, 500, 1000 };
    private const string LastDateKey = "Daily.LastDate";
    private const string DayKey = "Daily.Day";

    public static event Action OnDailyChanged;

    public static int Count => Rewards.Length;

    public static int Reward(int day)
    {
        return Rewards[Mathf.Clamp(day, 0, Rewards.Length - 1)];
    }

    private static string DateKey(DateTime date)
    {
        return date.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
    }

    public static bool ClaimedToday
    {
        get { return PlayerPrefs.GetString(LastDateKey, string.Empty) == DateKey(DateTime.Now); }
    }

    /// <summary>Day card (0..6) that is currently claimable / was claimed today.</summary>
    public static int ActiveIndex
    {
        get
        {
            string last = PlayerPrefs.GetString(LastDateKey, string.Empty);
            DateTime today = DateTime.Now.Date;
            if (last == DateKey(today))
            {
                return Mathf.Clamp(PlayerPrefs.GetInt(DayKey, 0), 0, Rewards.Length - 1);
            }
            if (last == DateKey(today.AddDays(-1)))
            {
                int savedDay = Mathf.Clamp(PlayerPrefs.GetInt(DayKey, 0), 0, Rewards.Length - 1);
                return (savedDay + 1) % Rewards.Length;
            }
            return 0;
        }
    }

    /// <summary>How many day cards (from day 1) are marked as claimed in the current streak.</summary>
    public static int ClaimedCount
    {
        get
        {
            if (ClaimedToday)
            {
                return Mathf.Clamp(PlayerPrefs.GetInt(DayKey, 0), 0, Rewards.Length - 1) + 1;
            }
            return ActiveIndex;
        }
    }

    public static bool Claim()
    {
        if (ClaimedToday) return false;
        int day = ActiveIndex;
        PlayerPrefs.SetString(LastDateKey, DateKey(DateTime.Now));
        PlayerPrefs.SetInt(DayKey, day);
        PlayerPrefs.Save();
        GameManager.AddMoney(Reward(day), true);
        OnDailyChanged?.Invoke();
        return true;
    }
}

/// <summary>
/// Three rotating daily missions, picked deterministically from a pool by the
/// local date. Progress resets at midnight and is stored per day in PlayerPrefs,
/// so the same day always yields the same missions and nothing carries over.
/// </summary>
public static class DailyMissionSystem
{
    public const int Count = 3;

    // Mission kinds used by the progress tracker.
    private const int KindDriftTotal = 0;     // drift points banked today
    private const int KindNearMissTotal = 1;  // near misses today
    private const int KindRefuelTotal = 2;    // refuels today
    private const int KindDistanceTotal = 3;  // meters driven today
    private const int KindDistanceRun = 4;    // best single run distance today
    private const int KindChainRun = 5;       // best chain (drift count) in one run today
    private const int KindDriftRun = 6;       // best single drift bank today
    private const int KindScoreRun = 7;       // best score in one run today
    private const int KindRunsTotal = 8;      // runs completed today

    public sealed class DailyDef
    {
        public string id;
        public string title;
        public string description;
        public string art;
        public int kind;
        public int target;
        public int reward;
        public Color color;
    }

    private static readonly DailyDef[] Pool =
    {
        new DailyDef { id = "d_drift", title = "Drift Rush", description = "Bank 1,500 drift points today", art = "star_gold", kind = KindDriftTotal, target = 1500, reward = 90, color = new Color(1f, 0.82f, 0.25f, 1f) },
        new DailyDef { id = "d_drift_big", title = "Slide Master", description = "Bank 3,000 drift points today", art = "star_gold", kind = KindDriftTotal, target = 3000, reward = 140, color = new Color(1f, 0.82f, 0.25f, 1f) },
        new DailyDef { id = "d_miles", title = "Daily Miles", description = "Drive 1,200 m today", art = "gauge_speed", kind = KindDistanceTotal, target = 1200, reward = 90, color = new Color(0.36f, 0.9f, 1f, 1f) },
        new DailyDef { id = "d_marathon", title = "Road Marathon", description = "Drive 2,500 m today", art = "gauge_speed", kind = KindDistanceTotal, target = 2500, reward = 140, color = new Color(0.36f, 0.9f, 1f, 1f) },
        new DailyDef { id = "d_near", title = "Close Calls", description = "Land 3 near misses today", art = "item_springs", kind = KindNearMissTotal, target = 3, reward = 80, color = new Color(1f, 0.58f, 0.18f, 1f) },
        new DailyDef { id = "d_near5", title = "Near Miss Expert", description = "Land 5 near misses today", art = "item_springs", kind = KindNearMissTotal, target = 5, reward = 110, color = new Color(1f, 0.58f, 0.18f, 1f) },
        new DailyDef { id = "d_refuel", title = "Pit Stop", description = "Refuel 2 times today", art = "item_fueltank", kind = KindRefuelTotal, target = 2, reward = 70, color = new Color(0.42f, 0.95f, 0.52f, 1f) },
        new DailyDef { id = "d_sprint", title = "Daily Sprint", description = "Drive 600 m in a single run", art = "gauge_speed", kind = KindDistanceRun, target = 600, reward = 100, color = new Color(0.36f, 0.9f, 1f, 1f) },
        new DailyDef { id = "d_chain", title = "Chain Reaction", description = "Reach a 5-drift chain (x3.5) in one run", art = "item_turbo", kind = KindChainRun, target = 5, reward = 110, color = new Color(0.42f, 0.95f, 0.52f, 1f) },
        new DailyDef { id = "d_bigdrift", title = "Big Slide", description = "Bank 900 drift points in a single run", art = "item_cooler", kind = KindDriftRun, target = 900, reward = 110, color = new Color(1f, 0.82f, 0.25f, 1f) },
        new DailyDef { id = "d_score", title = "High Roller", description = "Score 1,800 points in a single run", art = "trophy", kind = KindScoreRun, target = 1800, reward = 120, color = new Color(1f, 0.82f, 0.25f, 1f) },
        new DailyDef { id = "d_runs", title = "Road Tripper", description = "Complete 2 runs today", art = "hand", kind = KindRunsTotal, target = 2, reward = 80, color = new Color(0.36f, 0.9f, 1f, 1f) }
    };

    private static readonly DailyDef[] Active = new DailyDef[Count];
    private static readonly int[] Progress = new int[Count];
    private static readonly bool[] Claimed = new bool[Count];
    private static int _dayId;
    private static bool _loaded;
    private static int _runDrift;

    public static event Action OnDailyMissionsChanged;

    private static int DateId(DateTime date) => date.Year * 10000 + date.Month * 100 + date.Day;

    private static void BuildForDate(DateTime date)
    {
        // Deterministic shuffle: the same calendar day always picks the same three missions.
        int seed = unchecked(DateId(date) * 73856093 ^ 0x2f6e2b1);
        System.Random rng = new System.Random(seed);
        int[] order = new int[Pool.Length];
        for (int i = 0; i < order.Length; i++) order[i] = i;
        for (int i = order.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            int tmp = order[i];
            order[i] = order[j];
            order[j] = tmp;
        }

        // Pick three missions with different kinds so the day feels varied.
        int picked = 0;
        for (int n = 0; n < order.Length && picked < Count; n++)
        {
            DailyDef candidate = Pool[order[n]];
            bool duplicateKind = false;
            for (int p = 0; p < picked; p++)
            {
                if (Active[p].kind == candidate.kind) { duplicateKind = true; break; }
            }
            if (duplicateKind) continue;
            Active[picked++] = candidate;
        }
        for (int p = picked; p < Count; p++) Active[p] = Pool[p];
    }

    private static string ProgressKey(int index) => "DailyMission.Progress." + _dayId.ToString(CultureInfo.InvariantCulture) + "." + Active[index].id;
    private static string ClaimedKey(int index) => "DailyMission.Claimed." + _dayId.ToString(CultureInfo.InvariantCulture) + "." + Active[index].id;

    /// <summary>Reloads the mission set if the local date rolled over (midnight).</summary>
    public static void EnsureToday()
    {
        DateTime now = DateTime.Now;
        int today = DateId(now);
        if (_loaded && today == _dayId) return;

        _dayId = today;
        _loaded = true;
        BuildForDate(now);
        for (int i = 0; i < Count; i++)
        {
            Progress[i] = Mathf.Clamp(PlayerPrefs.GetInt(ProgressKey(i), 0), 0, Active[i].target);
            Claimed[i] = PlayerPrefs.GetInt(ClaimedKey(i), 0) == 1;
        }
        OnDailyMissionsChanged?.Invoke();
    }

    private static bool Valid(int index) => index >= 0 && index < Count;

    public static string GetId(int index) { EnsureToday(); return Valid(index) ? Active[index].id : string.Empty; }
    public static string GetTitle(int index) { EnsureToday(); return Valid(index) ? Active[index].title : string.Empty; }
    public static string GetDescription(int index) { EnsureToday(); return Valid(index) ? Active[index].description : string.Empty; }
    public static string GetArt(int index) { EnsureToday(); return Valid(index) ? Active[index].art : "star_gold"; }
    public static int GetTarget(int index) { EnsureToday(); return Valid(index) ? Active[index].target : 0; }
    public static int GetReward(int index) { EnsureToday(); return Valid(index) ? Active[index].reward : 0; }
    public static Color GetColor(int index) { EnsureToday(); return Valid(index) ? Active[index].color : Color.white; }

    public static int GetProgress(int index)
    {
        EnsureToday();
        return Valid(index) ? Progress[index] : 0;
    }

    public static float GetProgress01(int index)
    {
        EnsureToday();
        if (!Valid(index)) return 0f;
        return Mathf.Clamp01(Progress[index] / (float)Mathf.Max(1, Active[index].target));
    }

    public static bool IsClaimed(int index)
    {
        EnsureToday();
        return Valid(index) && Claimed[index];
    }

    public static bool IsClaimable(int index)
    {
        EnsureToday();
        return Valid(index) && !Claimed[index] && Progress[index] >= Active[index].target;
    }

    public static int ClaimableCount
    {
        get
        {
            EnsureToday();
            int count = 0;
            for (int i = 0; i < Count; i++)
            {
                if (!Claimed[i] && Progress[i] >= Active[i].target) count++;
            }
            return count;
        }
    }

    /// <summary>Seconds left until the daily missions roll over at local midnight.</summary>
    public static int SecondsUntilReset
    {
        get
        {
            DateTime now = DateTime.Now;
            DateTime next = now.Date.AddDays(1);
            return Mathf.Max(0, (int)Math.Ceiling((next - now).TotalSeconds));
        }
    }

    public static bool Claim(int index)
    {
        EnsureToday();
        if (!Valid(index)) return false;
        if (Claimed[index] || Progress[index] < Active[index].target) return false;

        Claimed[index] = true;
        PlayerPrefs.SetInt(ClaimedKey(index), 1);
        PlayerPrefs.Save();
        GameManager.AddMoney(Active[index].reward, true);
        OnDailyMissionsChanged?.Invoke();
        return true;
    }

    // =======================================================================
    //  Progress hooks (called from MissionControler's ScoreManager handlers)
    // =======================================================================
    private static void AddByKind(int kind, int delta)
    {
        if (delta <= 0) return;
        bool changed = false;
        for (int i = 0; i < Count; i++)
        {
            if (Active[i].kind != kind || Claimed[i] || Progress[i] >= Active[i].target) continue;
            int next = Mathf.Clamp(Progress[i] + delta, 0, Active[i].target);
            if (next == Progress[i]) continue;
            Progress[i] = next;
            PlayerPrefs.SetInt(ProgressKey(i), next);
            changed = true;
        }
        if (changed) OnDailyMissionsChanged?.Invoke();
    }

    private static void MaxByKind(int kind, int value)
    {
        if (value <= 0) return;
        bool changed = false;
        for (int i = 0; i < Count; i++)
        {
            if (Active[i].kind != kind || Claimed[i]) continue;
            int next = Mathf.Clamp(value, 0, Active[i].target);
            if (next <= Progress[i]) continue;
            Progress[i] = next;
            PlayerPrefs.SetInt(ProgressKey(i), next);
            changed = true;
        }
        if (changed) OnDailyMissionsChanged?.Invoke();
    }

    public static void NotifyDriftBanked(int points, int combo)
    {
        EnsureToday();
        AddByKind(KindDriftTotal, points);
        _runDrift += Mathf.Max(0, points);
        MaxByKind(KindDriftRun, _runDrift);
        MaxByKind(KindChainRun, combo);
    }

    public static void NotifyNearMiss()
    {
        EnsureToday();
        AddByKind(KindNearMissTotal, 1);
    }

    public static void NotifyRefueled()
    {
        EnsureToday();
        AddByKind(KindRefuelTotal, 1);
    }

    public static void NotifyRunCompleted(RunSummary summary)
    {
        if (summary == null) return;
        EnsureToday();
        AddByKind(KindDistanceTotal, summary.distanceMeters);
        AddByKind(KindRunsTotal, 1);
        MaxByKind(KindDistanceRun, summary.distanceMeters);
        MaxByKind(KindChainRun, summary.maxCombo);
        MaxByKind(KindDriftRun, Mathf.Max(_runDrift, summary.bestDrift));
        MaxByKind(KindScoreRun, summary.score);
        _runDrift = 0;
        PlayerPrefs.Save();
    }
}
