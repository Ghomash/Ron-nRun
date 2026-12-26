using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TapsellSDK;
using System;

/// <summary>Where the rewarded ad reward is going to be used.</summary>
public enum AdPlacement
{
    Revive,
    ShopCoins,
    DoubleRunReward
}

public class AdvertiseManager : MonoBehaviour , IGameStateController
{
    public static AdvertiseManager instance { get; private set; }
    private const string appKey = "ehsqltfpnjtipppkdbicenldpphjttdqsrpakhnpdjdppgbhnaqkehcptdtlbprehrdkti";
    private const string zoneId = "5d73c28952bcdd00010ddf9a";

    // A request that never fills and an ad that never closes must never leave
    // a UI button stuck in its "loading" state.
    private const float RequestTimeout = 12f;
    private const float ShownTimeout = 95f;

    private bool _pending;
    private bool _shown;
    private AdPlacement _placement;
    private Action<bool> _callback;
    private float _deadline;

    public bool IsBusy => _pending;
    public AdPlacement CurrentPlacement => _placement;

    /// <summary>Tapsell only serves ads on Android/iOS device builds.</summary>
    public static bool AdsSupported
    {
        get
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            return true;
#else
            return false;
#endif
        }
    }

    private void Awake()
    {
        if (instance == null) instance = this; else Destroy(this);

        GameManager.OnInitializeGameStateController(this);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        // Never invoke a callback on a destroyed game object's owner.
        _pending = false;
        _callback = null;
    }

    void Start()
    {
        Tapsell.Initialize(appKey);
    }

    private void Update()
    {
        if (!_pending) return;
        if (Time.unscaledTime >= _deadline)
        {
            Debug.Log("Ad request timed out (" + _placement + ")");
            Finish(false);
        }
    }

    private void OnAdAvailableAction(TapsellAd ad)
    {
        Debug.Log("Action: onAdAvailable");
        if (!_pending || _shown) return;
        if (ad == null)
        {
            Finish(false);
            return;
        }
        Show(ad);
    }

    private void OnNoAdAvailableAction(string zoneId)
    {
        Debug.Log("No Ad Available");
        if (!_pending || _shown) return;
        Finish(false);
    }

    private void OnErrorAction(TapsellError error)
    {
        Debug.Log(error != null ? error.message : "Ad error");
        if (!_pending || _shown) return;
        Finish(false);
    }

    private void OnNoNetworkAction(string zoneId)
    {
        Debug.Log("No Network");
        if (!_pending || _shown) return;
        Finish(false);
    }

    private void OnExpiringAction(TapsellAd ad)
    {
        Debug.Log("Expiring");
        if (!_pending || _shown) return;
        Finish(false);
    }

    private void RewardListener(TapsellAdFinishedResult result)
    {
        if (!_pending || !_shown) return;
        bool rewarded = result != null && result.completed && result.rewarded;
        Debug.Log("Reward :" + (result != null && result.completed) + " " + (result != null && result.rewarded));
        Finish(rewarded);
    }

    /// <summary>
    /// Requests one rewarded ad for the given placement. The callback is always
    /// invoked exactly once with true (reward earned) or false (no ad / timeout / error).
    /// </summary>
    public void RequestRewarded(AdPlacement placement, Action<bool> onFinished)
    {
        if (_pending)
        {
            if (onFinished != null) onFinished(false);
            return;
        }

        _pending = true;
        _shown = false;
        _placement = placement;
        _callback = onFinished;
        _deadline = Time.unscaledTime + RequestTimeout;

        Tapsell.RequestAd(
            zoneId, false,
            OnAdAvailableAction,
            OnNoAdAvailableAction,
            OnErrorAction,
            OnNoNetworkAction,
            OnExpiringAction
        );
    }

    private void Finish(bool success)
    {
        Action<bool> callback = _callback;
        _callback = null;
        _pending = false;
        _shown = false;

        if (callback == null) return;
        try
        {
            callback(success);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
        }
    }

    /// <summary>Legacy revive entry point kept for existing callers.</summary>
    public void Reques(bool cached)
    {
        RequestRewarded(AdPlacement.Revive, rewarded =>
        {
            if (GameManager.instance != null) GameManager.instance.AdvertiseReward(rewarded);
        });
    }

    public void Show(TapsellAd ad)
    {
        if (!_pending) return;
        _shown = true;
        _deadline = Time.unscaledTime + ShownTimeout;

        TapsellShowOptions showOptions = new TapsellShowOptions();
        showOptions.backDisabled = false;
        showOptions.immersiveMode = false;
        showOptions.rotationMode = TapsellShowOptions.ROTATION_UNLOCKED;
        showOptions.showDialog = true;

        // Listener must be registered before showing so fast completions are not missed.
        Tapsell.SetRewardListener(RewardListener);
        Tapsell.ShowAd(ad, showOptions);
    }

    #region IGameController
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
