using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TapsellSDK;
using System;
public class AdvertiseManager : MonoBehaviour , IGameStateController
{
    public static AdvertiseManager instance { get; private set; }
    private const string appKey = "ehsqltfpnjtipppkdbicenldpphjttdqsrpakhnpdjdppgbhnaqkehcptdtlbprehrdkti";
    private const string zoneId = "5d73c28952bcdd00010ddf9a";
    private bool cached = false;

    private void Awake()
    {
        if (instance == null) instance = this; else Destroy(this);

        GameManager.OnInitializeGameStateController(this);
    }

    void Start()
    {
        Tapsell.Initialize(appKey);
    }

    private void OnAdAvailableAction(TapsellAd ad)
    {
        Debug.Log("Action: onAdAvailable");
        Show(ad);
    }
    private void OnNoAdAvailableAction(string zoneId)
    {
        // onNoAdAvailable
        Debug.Log("No Ad Available");
    }
    private void OnErrorAction(TapsellError error)
    {
        // onError
        Debug.Log(error.message);
    }
    private void OnNoNetworkAction(string zoneId)
    {
        // onNoNetwork
        Debug.Log("No Network");
    }
    private void OnExpiringAction(TapsellAd ad)
    {
        // onExpiring
        Debug.Log("Expiring");
        // this ad is expired, you must download a new ad for this zone
    }

    private void RewardListener(TapsellAdFinishedResult result)
    {
        // you may give rewards to user if result.completed and
        // result.rewarded are both true
        GameManager.instance.AdvertiseReward(result.completed && result.rewarded);
        Debug.Log("Reward :" + result.completed + " " + result.rewarded);
    }

    public void Reques(bool cached )
    {
        Tapsell.RequestAd(
           zoneId, cached,
           OnAdAvailableAction,
           OnNoAdAvailableAction,
           OnErrorAction,
           OnNoNetworkAction,
           OnExpiringAction
           );
    }
    public void Show(TapsellAd ad)
    {
        TapsellShowOptions showOptions = new TapsellShowOptions();
        showOptions.backDisabled = false;
        showOptions.immersiveMode = false;
        showOptions.rotationMode = TapsellShowOptions.ROTATION_UNLOCKED;
        showOptions.showDialog = true;

        Tapsell.ShowAd(ad, showOptions);

        Tapsell.SetRewardListener(RewardListener);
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


/*Tapsell.RequestAd(zoneId, cached, 
    (TapsellAd result) => {
       // onAdAvailable
       Debug.Log("Action: onAdAvailable");
       TapsellAd ad = result; // store this to show the ad later
    },

    (string zoneId) => {
        // onNoAdAvailable
        Debug.Log("No Ad Available");
    },

    (TapsellError error) => {
        // onError
        Debug.Log(error.error);
    },

    (string zoneId) => {
        // onNoNetwork
        Debug.Log("No Network");
    },

    (TapsellAd result) => {
        // onExpiring
        Debug.Log("Expiring");
        // this ad is expired, you must download a new ad for this zone
    }
);*/
