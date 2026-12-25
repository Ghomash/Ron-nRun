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

    private static int _money=0;
    public static int money { get { return _money; } private set { _money = value;MenuManager.instance.UpdateMoneyText(); } }
    public static GameState gameState { get; private set; } = GameState.Initialize;
    public static int selectedCarIndex { get; private set; } = 0;
    public static float levelStartTime { get; private set; } = -1;

    private void Awake()
    {
        if (instance == null) instance = this; else Destroy(instance);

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
        selectedCarIndex = PlayerPrefs.GetInt("SelectedCarIndex", 0);
        _money = PlayerPrefs.GetInt("Money", 1000);

        if (Car.instance == null)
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
                OnInitialize(previousGameState);
                break;
            case GameState.Menu:
                OnMenu(GameState.Initialize);
                break;
            case GameState.Play:
                OnPlay(previousGameState);
                break;
            case GameState.WaitLose:
                OnWaitForLose(previousGameState);
                break;
            case GameState.Contnue:
                OnContnue(previousGameState);
                break;
            case GameState.ShowAd:
                OnShowAd(previousGameState);
                break;
            case GameState.Finish:
                OnFinish(previousGameState);
                break;
            case GameState.Restart:
                OnRestart(previousGameState);
                break;
        }
    }

    private IEnumerator SwitchGameState(GameState gameState, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        Dashboard.instance.OnPlayAction(GameState.Contnue);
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
        levelStartTime = Time.time;

        SwitchGameState(GameState.Play);
        //MenuManager.instance.gameObject.SetActive(false);
    }
    #endregion

    #region CarSelections
    public void SetSelectCarIndex(int carIndex)
    {
        Vector2 vec = Car.instance.GetComponent<Rigidbody2D>().linearVelocity;
        var newCar = Instantiate(carsPrefabs[carIndex], Car.instance.transform.position, Car.instance.transform.rotation, null);
        newCar.GetComponent<Rigidbody2D>().linearVelocity = vec;

        selectedCarIndex = carIndex;
    }

    public CarData GetCarData(int carIndex)
    {
        if (carIndex >= 0 && carIndex < carsPrefabs.Length)
        {
            return carsPrefabs[carIndex].GetCarData();
        }
        return null;
    }

    public bool BuyCar(int carIndex)
    {
        /// check can buy
        int price = carsPrefabs[carIndex].GetCarPrice();
        if (money >= price)
        {
            money -= price;

            carsPrefabs[carIndex].SetCarData(true);
            SetSelectCarIndex(carIndex);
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
        Time.timeScale = .2f;
        SwitchGameState(GameState.WaitLose);
       
    }

    public void ShowAdvertise()
    {
        SwitchGameState(GameState.ShowAd);
        Time.timeScale = 0;
        //AdvertiseReward(true); ///* for test
        //return;
        AdvertiseManager.instance.Reques(false);
    }

    public void AdvertiseReward(bool rewarded)
    {
        Time.timeScale = 1;

        if (rewarded)
        {
            money += 100;
            SwitchGameState(GameState.Contnue);

            StartCoroutine(SwitchGameState(GameState.Play, 5));

        }
        else
        {
            SwitchGameState(GameState.Finish);

            LoseGame();
        }

    }

    public void LoseGame()
    {
        print("Lose");
        Time.timeScale = 1f;
        SwitchGameState(GameState.Finish);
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
            SaveData();
            Application.LoadLevel(0);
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
        PlayerPrefs.SetInt("FirstPlay", PlayerPrefs.GetInt("FirstPlay") + 1);
        PlayerPrefs.SetInt("Money", _money);
        PlayerPrefs.SetInt("SelectedCarIndex", selectedCarIndex);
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