using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
public class MenuManager : MonoBehaviour ,IGameStateController
{
    public static MenuManager instance { get; private set; }
    [SerializeField] private Animator animator;
    [SerializeField] private TMPro.TextMeshProUGUI moneyText;

    [SerializeField, Header("CarSelection"), Space(5)]
    private GameObject carSelectionPanel;
    [SerializeField] private CarDetail_UI[] carDetails;
    [SerializeField] private Image unlockCarImage, unlockCarShadowImage,streeringWheelImage;
    [SerializeField,Tooltip("RPM,Fule,SW,SP,AC")] Slider[] carSelectionDetailBars;
    private Coroutine carSelectionPanelBarsAimation;
    private Coroutine _moneyTextAnim;
    private Coroutine _slowMotionRoutine;


    private void Awake()
    {
        if (instance == null) instance = this;
        else
        {
            Destroy(this);
            return;
        }
        _slowMotionRoutine = StartCoroutine(SlowMotion());

        GameManager.OnInitializeGameStateController(this);
    }
    
    private void Start()
    {
        UpdateMoneyText();

        if (carDetails != null && GameManager.instance != null)
        {
            for (int i = 0; i < carDetails.Length; i++)
            {
                if (carDetails[i] != null) carDetails[i].SetDetail(GameManager.instance.GetCarData(i), i);
            }
        }
    }
    private void Update()
    {
        ///event Mode
    }
    public void UpdateMoneyText()
    {
        if (moneyText == null) return;
        moneyText.text = "<sprite index=\"0\">" + GameManager.money.ToString();
        if (!isActiveAndEnabled)
        {
            moneyText.transform.localScale = Vector3.one;
            return;
        }
        if (_moneyTextAnim != null) StopCoroutine(_moneyTextAnim);
        _moneyTextAnim = StartCoroutine(MoneyTextAnimation());
    }
    private IEnumerator MoneyTextAnimation()
    {
        float scale = 1f;
        if (moneyText == null) { _moneyTextAnim = null; yield break; }
        moneyText.transform.localScale = Vector3.one;
        while (scale < 1.3f)
        {
            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            scale += udt * 5f;
            if (moneyText == null) { _moneyTextAnim = null; yield break; }
            moneyText.transform.localScale = Vector3.one * scale;
            yield return null;
        }
        while (scale > 1f)
        {
            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            scale -= udt * 3f;
            if (moneyText == null) { _moneyTextAnim = null; yield break; }
            moneyText.transform.localScale = Vector3.one * Mathf.Max(1f, scale);
            yield return null;
        }
        if (moneyText != null) moneyText.transform.localScale = Vector3.one;
        _moneyTextAnim = null;
    }
    private IEnumerator SlowMotion()
    {
        Time.timeScale = .5f;
        do
        {
            Time.timeScale = Mathf.MoveTowards(Time.timeScale, 1f, Mathf.Min(Time.unscaledDeltaTime, 0.05f) * 0.35f);
            yield return null;
        } while (Time.timeScale < 1 && JuiceRuntime.IsHitStopped == false);
        if (!JuiceRuntime.IsHitStopped) Time.timeScale = 1;
        _slowMotionRoutine = null;
    }

    #region Menu
    public void OnPlayButtonClick()
    {
        if (GameManager.gameState != GameState.Menu || GameManager.instance == null) return;
        if (animator != null) animator.SetTrigger("MenuHide");

        if (_slowMotionRoutine != null)
        {
            StopCoroutine(_slowMotionRoutine);
            _slowMotionRoutine = null;
        }
        GameManager.instance.StartLevel();

        Time.timeScale = 1;
        this.enabled = false;
    }
    #endregion
    #region CarSelection

    public void OnCarSelectionButtonClick()
    {
        animator.SetTrigger("CarSelection");
        carSelectionPanel.gameObject.SetActive(true);
        SelectCar(GameManager.selectedCarIndex);
    }
    public void OnCarSelectionCloseButtonClick()
    {
        animator.SetTrigger("MenuShow");
        carSelectionPanel.gameObject.SetActive(false);

    }
    public void SelectCar(int index)
    {
        if (carDetails == null || index < 0 || index >= carDetails.Length) return;
        if (index != GameManager.selectedCarIndex)
        {
            if (carDetails[GameManager.selectedCarIndex] != null) carDetails[GameManager.selectedCarIndex].Deselect();
            GameManager.instance.SetSelectCarIndex(index);
            if (streeringWheelImage != null && carDetails[index] != null && carDetails[index].carData != null)
            {
                streeringWheelImage.sprite = carDetails[index].carData.SteeringWheelSprite;
            }
            if (animator != null) animator.SetTrigger("SelectCar");
        }
        if (carDetails[index] == null || carDetails[index].carData == null) return;
        if (carSelectionPanelBarsAimation != null) StopCoroutine(carSelectionPanelBarsAimation);
        if (isActiveAndEnabled)
            carSelectionPanelBarsAimation = StartCoroutine(CarSelectionPanelBarsAnimation(carDetails[index].carData));
    }
    public bool BuyCar(int index)
    {
        int lastCar = GameManager.selectedCarIndex;

        var canBuy = GameManager.instance.BuyCar(index);
        if (canBuy)
        {
            if (animator != null) animator.SetTrigger("UnlockCar");
            CarData data = GameManager.instance.GetCarData(index);
            if (unlockCarImage != null && unlockCarShadowImage != null && data != null)
            {
                unlockCarImage.sprite = unlockCarShadowImage.sprite = data.CarSprite;
            }
            if (carDetails != null && lastCar >= 0 && lastCar < carDetails.Length && carDetails[lastCar] != null)
            {
                carDetails[lastCar].Deselect();
            }
            if (streeringWheelImage != null && data != null) streeringWheelImage.sprite = data.SteeringWheelSprite;
        }

        return canBuy;
    }
    private IEnumerator CarSelectionPanelBarsAnimation(CarData carData)
    {
        float[] targets = new float[] {
            carData.MaxRpm / CarData.MaxRPM,
            carData.FuelConsumption/CarData.MaxFuelConsumption,
            carData.RotationMaxSpeed / CarData.MaxRotationSpeed,
            carData.MovementMaxSpeed / CarData.MaxMovementSpeed,
            carData.MovemetAcceleration/CarData.MaxMovemetAcceleration};

        float[] velocitys = new float[carSelectionDetailBars.Length];

        float startTime = Time.time;
        do
        {
            for (int i = 0; i < carSelectionDetailBars.Length; i++)
            {
                carSelectionDetailBars[i].value = Mathf.SmoothDamp(carSelectionDetailBars[i].value, targets[i], ref velocitys[i], 1);
                carSelectionDetailBars[i].targetGraphic.color = Color.HSVToRGB(Mathf.Clamp01(carSelectionDetailBars[i].value/2f-.1f),1,1);
            }
            yield return null;
        } while (Time.time-startTime<1.2f);
    }

    #endregion
    #region WaitForLose
    public void OpenWaitForLosePanel()
    {
        animator.SetTrigger("WaitForLose");
    }
    public void OnShowAdvertiseButtonClick()
    {
        GameManager.instance.ShowAdvertise();
    }
    public void CloseWaitForLosePanel()
    {
        animator.SetTrigger("MenuHide");
    }

    public void WaitForLoseTimeOut() // callFrom Animation//animation Event
    {
        GameManager.instance.LoseGame();
    }
    #endregion
    #region LosePanel
    public void OpenLosePanel()
    {
        animator.SetTrigger("Lose");
    }
    public void OnRetryButtonClick()
    {
        //GameManager.instance.Retry();
        /// change
        GameManager.instance.RestartGame(false);
    }
    #endregion

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        GameManager.OnDeleteGameStateController(this);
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
        OpenWaitForLosePanel();
    }

    public void OnShowAdAction(GameState previousState)
    {
        
    }

    public void OnContnueAction(GameState previousState)
    {
        CloseWaitForLosePanel();
    }

    public void OnFinishAction(GameState previousState)
    {
        OpenLosePanel();
    }

    public void OnRestartAction(GameState previousState)
    {
        
    }
    #endregion

}
