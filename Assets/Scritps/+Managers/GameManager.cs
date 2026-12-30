using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
//use hash 128
[RequireComponent(typeof(ServerManager),typeof(AdvertiseManager),typeof(MissionControler))]
public class GameManager : MonoBehaviour
{
    public static GameManager instance { get; private set; }

    private static Action<GameState> OnInitialize, OnMenu, OnPlay, OnWaitForLose, OnShowAd, OnContnue, OnFinish, OnRestart;

    [SerializeField] private Car[] carsPrefabs;
    [SerializeField] private Sprite[] garageIcons;
    public Sprite GetGarageStatIcon(int index) =>
        garageIcons != null && index >= 0 && index < garageIcons.Length ? garageIcons[index] : null;

    private static int _money = 0;
    public static int money
    {
        get { return _money; }
        private set
        {
            if (_money == value) return;
            _money = value;
            if (MenuManager.instance != null) MenuManager.instance.UpdateMoneyText();
            OnMoneyChanged?.Invoke(_money);
        }
    }
    public static event Action<int> OnMoneyChanged;
    public static GameState gameState { get; private set; } = GameState.Initialize;
    public static int selectedCarIndex { get; private set; } = 0;
    public int CarCount => carsPrefabs != null ? carsPrefabs.Length : 0;
    public static float levelStartTime { get; private set; } = -1;

    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        InitializeGame();
    }
    private IEnumerator Start()
    {
        yield return null;
        //SwitchGameState(GameState.Initialize);
    }
    private void InitializeGame()
    {
        // if first time to play lock all car
        if (PlayerPrefs.GetInt("FirstPlay", -1) == -1)
        {
            for (int i = 1; i < carsPrefabs.Length; i++)
            {
                carsPrefabs[i].SetCarData(false);
            }
            PlayerPrefs.SetInt("FirstPlay", 0);
        }

        // Restore ownership: the first car is always free, every other car is
        // unlocked through PlayerPrefs by BuyCar.
        for (int i = 0; i < carsPrefabs.Length; i++)
        {
            if (carsPrefabs[i] == null) continue;
            bool unlocked = i == 0 || PlayerPrefs.GetInt("CarUnlocked_" + i, 0) == 1;
            carsPrefabs[i].SetCarData(unlocked);
        }

        int savedCar = PlayerPrefs.GetInt("SelectedCarIndex", 0);
        if (carsPrefabs.Length == 0) savedCar = 0;
        else
        {
            savedCar = Mathf.Clamp(savedCar, 0, carsPrefabs.Length - 1);
            if (!carsPrefabs[savedCar].GetCarData().IsUnlock) savedCar = 0;
        }
        selectedCarIndex = savedCar;
        _money = PlayerPrefs.GetInt("Money", 1000);

        if (Car.instance == null && carsPrefabs.Length > 0)
            Instantiate(carsPrefabs[selectedCarIndex], Vector3.zero, Quaternion.identity);

        SwitchGameState(GameState.Menu);
    }



    #region IGameController

    public static void OnInitializeGameStateController(IGameStateController controller)
    {
        OnInitialize += controller.OnInitializeAction;
        OnMenu += controller.OnMenuAction;
        OnPlay += controller.OnPlayAction;
        OnWaitForLose += controller.OnWaitForLoseAction;
        OnShowAd += controller.OnShowAdAction;
        OnContnue += controller.OnContnueAction;
        OnFinish += controller.OnFinishAction;
        OnRestart += controller.OnRestartAction;
    }

    private void SwitchGameState(GameState gameState)
    {
        var previousGameState = GameManager.gameState;
        GameManager.gameState = gameState;
        switch (gameState)
        {
            case GameState.Initialize:
                OnInitialize?.Invoke(previousGameState);
                break;
            case GameState.Menu:
                OnMenu?.Invoke(GameState.Initialize);
                break;
            case GameState.Play:
                OnPlay?.Invoke(previousGameState);
                break;
            case GameState.WaitLose:
                OnWaitForLose?.Invoke(previousGameState);
                break;
            case GameState.Contnue:
                OnContnue?.Invoke(previousGameState);
                break;
            case GameState.ShowAd:
                OnShowAd?.Invoke(previousGameState);
                break;
            case GameState.Finish:
                OnFinish?.Invoke(previousGameState);
                break;
            case GameState.Restart:
                OnRestart?.Invoke(previousGameState);
                break;
        }
    }

    private IEnumerator SwitchGameState(GameState gameState, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        if (Dashboard.instance != null) Dashboard.instance.OnPlayAction(GameState.Contnue);
        yield return new WaitForSecondsRealtime(1); ///*
        SwitchGameState(GameState.Play);
    }

    public static void OnDeleteGameStateController(IGameStateController controller)
    {
        OnInitialize -= controller.OnInitializeAction;
        OnMenu -= controller.OnMenuAction;
        OnPlay -= controller.OnPlayAction;
        OnWaitForLose -= controller.OnWaitForLoseAction;
        OnShowAd -= controller.OnShowAdAction;
        OnContnue -= controller.OnContnueAction;
        OnFinish -= controller.OnFinishAction;
        OnRestart -= controller.OnRestartAction;
    }

    private static void OnClearGameStateController()
    {
        OnInitialize = null;
        OnMenu = null;
        OnPlay = null;
        OnWaitForLose = null;
        OnShowAd = null;
        OnContnue = null;
        OnFinish = null;
        OnRestart = null;
    }

    #endregion

    #region PublicMethod
    #region Menu
    public void StartLevel()
    {
        if (gameState != GameState.Menu && gameState != GameState.Initialize) return;
        levelStartTime = Time.time;

        SwitchGameState(GameState.Play);
        //MenuManager.instance.gameObject.SetActive(false);
    }
    #endregion

    #region CarSelections
    public void SetSelectCarIndex(int carIndex)
    {
        if (carIndex < 0 || carIndex >= carsPrefabs.Length) return;
        if (carsPrefabs[carIndex] == null) return;
        if (Car.instance == null) return;

        Car oldCar = Car.instance;
        Rigidbody2D oldBody = oldCar.GetComponent<Rigidbody2D>();
        Vector2 vec = oldBody != null ? oldBody.linearVelocity : Vector2.zero;
        Vector3 position = oldCar.transform.position;
        Quaternion rotation = oldCar.transform.rotation;

        var newCar = Instantiate(carsPrefabs[carIndex], position, rotation, null);
        Rigidbody2D newBody = newCar != null ? newCar.GetComponent<Rigidbody2D>() : null;
        if (newBody != null) newBody.linearVelocity = vec;

        selectedCarIndex = carIndex;
        PlayerPrefs.SetInt("SelectedCarIndex", selectedCarIndex);
    }

    public CarData GetCarData(int carIndex)
    {
        if (carsPrefabs != null && carIndex >= 0 && carIndex < carsPrefabs.Length && carsPrefabs[carIndex] != null)
        {
            return carsPrefabs[carIndex].GetCarData();
        }
        return null;
    }

    public bool BuyCar(int carIndex)
    {
        if (carsPrefabs == null || carIndex < 0 || carIndex >= carsPrefabs.Length || carsPrefabs[carIndex] == null)
            return false;

        CarData data = carsPrefabs[carIndex].GetCarData();
        if (data == null) return false;
        if (data.IsUnlock)
        {
            SetSelectCarIndex(carIndex);
            SaveData();
            return true;
        }

        /// check can buy
        int price = carsPrefabs[carIndex].GetCarPrice();
        if (money >= price)
        {
            money -= price;

            carsPrefabs[carIndex].SetCarData(true);
            PlayerPrefs.SetInt("CarUnlocked_" + carIndex, 1);
            SetSelectCarIndex(carIndex);
            SaveData();
            return true;
        }
        else
        {
            return false;
        }

    }
    #endregion

    #region WaitForLose
    public void OpenWaitForLosePanel() //call from car when hit road
    {
        JuiceRuntime.CancelHitStop(false);
        Time.timeScale = .2f;
        SwitchGameState(GameState.WaitLose);
       
    }

    public void ShowAdvertise()
    {
        JuiceRuntime.CancelHitStop(false);
        SwitchGameState(GameState.ShowAd);
        Time.timeScale = 0;
        if (AdvertiseManager.instance != null)
        {
            AdvertiseManager.instance.RequestRewarded(AdPlacement.Revive, AdvertiseReward);
        }
        else
        {
            AdvertiseReward(false);
        }
    }

    public void AdvertiseReward(bool rewarded)
    {
        JuiceRuntime.CancelHitStop(false);
        Time.timeScale = 1;

        if (rewarded)
        {
            AddMoney(100, true);
            SwitchGameState(GameState.Contnue);

            StartCoroutine(SwitchGameState(GameState.Play, 5));

        }
        else
        {
            LoseGame();
        }

    }

    /// <summary>
    /// Adds (or removes) coins from the persistent wallet and notifies listeners
    /// (menu money label, garage, results and mission badges). Does not touch the
    /// FirstPlay counter the way SaveData does.
    /// </summary>
    public static void AddMoney(int amount, bool save = true)
    {
        if (amount == 0) return;
        int next = Mathf.Max(0, _money + amount);
        if (next != _money)
        {
            money = next;
        }
        else
        {
            // Keep listeners in sync even when clamped at zero.
            if (MenuManager.instance != null) MenuManager.instance.UpdateMoneyText();
            OnMoneyChanged?.Invoke(_money);
        }
        PlayerPrefs.SetInt("Money", _money);
        if (save) PlayerPrefs.Save();
    }

    public void LoseGame()
    {
        JuiceRuntime.CancelHitStop(false);
        Time.timeScale = 1f;
        if (GameManager.gameState != GameState.Finish) SwitchGameState(GameState.Finish);
        OnClearGameStateController();
        //Car.instance.Lose();
    }
    #endregion

    #region LosePanel
    public void RestartGame(bool openCarSelectionMenu)
    {
        if (openCarSelectionMenu)
        {

        }
        else
        {
            JuiceRuntime.CancelHitStop(false);
            GameUi.ResetForReload();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SaveData();
            // Pause-menu restart used to leave old scene callbacks subscribed.
            // Notify live listeners and clear them before the new scene Awakes.
            SwitchGameState(GameState.Restart);
            OnClearGameStateController();
            SceneManager.LoadScene(0);
        }
    }

    public void Retry()
    {
    }
    #endregion

    #region Car
    public void SetDriftingLength(float drigtingLength)
    {
        if (drigtingLength >.5f)
        {
            money += 1;
        }
    }
    #endregion
    #endregion

    private void SaveData()
    {
        PlayerPrefs.SetInt("FirstPlay", PlayerPrefs.GetInt("FirstPlay", 0) + 1);
        PlayerPrefs.SetInt("Money", _money);
        PlayerPrefs.SetInt("SelectedCarIndex", selectedCarIndex);
        PlayerPrefs.Save();
    }

    private void OnApplicationQuit()
    {
        SaveData();
    }

}

#region OtherUtils
public static class Rigidbody2DExtension
{
    public static void AddExplosionForce(this Rigidbody2D body, float explosionForce, Vector3 explosionPosition, float explosionRadius)
    {
        var dir = (body.transform.position - explosionPosition);
        float wearoff = 1 - (dir.magnitude / explosionRadius);
        body.AddForce(dir.normalized * (wearoff <= 0f ? 0f : explosionForce) * wearoff);
    }

    public static void AddExplosionForce(this Rigidbody2D body, float explosionForce, Vector3 explosionPosition, float explosionRadius, float upliftModifier)
    {
        var dir = (body.transform.position - explosionPosition);
        float wearoff = 1 - (dir.magnitude / explosionRadius);
        Vector3 baseForce = dir.normalized * (wearoff <= 0f ? 0f : explosionForce) * wearoff;
        body.AddForce(baseForce);

        float upliftWearoff = 1 - upliftModifier / explosionRadius;
        Vector3 upliftForce = Vector2.up * explosionForce * upliftWearoff;
        body.AddForce(upliftForce);
    }
}

public static class GameplaySetting
{
    //public static Vector2 steeringWheelPosition { get; private set; } = new Vector2(Screen.width / 2f, Screen.height / 5f);
    //public static float steeringWheelPosition { get; private set; } =  Screen.height / 5f;


}

public enum GameState
{
    Initialize,
    Menu,
    Play,
    WaitLose,
    Contnue,
    ShowAd,
    Finish,
    Restart
}

public interface IGameStateController
{
    void OnInitializeAction(GameState previousState);
    void OnMenuAction(GameState previousState);
    void OnPlayAction(GameState previousState);
    void OnWaitForLoseAction(GameState previousState);
    void OnShowAdAction(GameState previousState);
    void OnContnueAction(GameState previousState);
    void OnFinishAction(GameState previousState);
    void OnRestartAction(GameState previousState);
}
#endregion