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


    private void Awake()
    {
        if (instance == null) instance = this; else Destroy(instance);
        StartCoroutine(SlowMotion());

        GameManager.OnInitializeGameStateController(this);
    }
    
    private void Start()
    {
        UpdateMoneyText();

        for (int i = 0; i < carDetails.Length; i++)
        {
            carDetails[i].SetDetail(GameManager.instance.GetCarData(i), i);
        }
    }
    private void Update()
    {
        ///event Mode
    }
    public void UpdateMoneyText()
    {
        moneyText.text = "<sprite index=\"0\">" + GameManager.money.ToString();
        StartCoroutine(MoneyTextAnimation());
    }
    private IEnumerator MoneyTextAnimation()
    {
        float startTime = Time.time;
        float scale = 1;
        do
        {
             yield return null;
            moneyText.transform.localScale = Vector3.one * scale;
            scale += Time.deltaTime * 5;
        } while (scale<1.3f);
        do
        {
            yield return null;
            moneyText.transform.localScale = Vector3.one * scale;
            scale -= Time.deltaTime *3;
        } while (scale > 1f);
    }
    private IEnumerator SlowMotion()
    {
        Time.timeScale = .5f;
        do
        {
            Time.timeScale += Time.unscaledDeltaTime / 50f;
            yield return null;
        } while (Time.timeScale<1);
        Time.timeScale = 1;
    }

    #region Menu
    public void OnPlayButtonClick()
    {
        animator.SetTrigger("MenuHide");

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
        if(index != GameManager.selectedCarIndex)
        {
            carDetails[GameManager.selectedCarIndex].Deselect();
            GameManager.instance.SetSelectCarIndex(index);
            streeringWheelImage.sprite = carDetails[index].carData.SteeringWheelSprite;
            animator.SetTrigger("SelectCar");
        }
        if (carSelectionPanelBarsAimation != null) StopCoroutine(carSelectionPanelBarsAimation);
        carSelectionPanelBarsAimation = StartCoroutine(CarSelectionPanelBarsAnimation(carDetails[index].carData));

    }
    public bool BuyCar(int index)
    {
        int lastCar = GameManager.selectedCarIndex;

        var canBuy = GameManager.instance.BuyCar(index);
        if (canBuy)
        {
            animator.SetTrigger("UnlockCar");
            unlockCarImage.sprite = unlockCarShadowImage.sprite = GameManager.instance.GetCarData(index).CarSprite;
            carDetails[lastCar].Deselect();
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
