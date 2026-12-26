using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class Dashboard : MonoBehaviour,IGameStateController
{
    public static Dashboard instance { get; private set; }
    [SerializeField] private Animator animator;
    [SerializeField] private Image steeringWheelImage;
    [SerializeField] private Transform speedHand, fuleHand;
    public Vector2 steeringWheelPosition
    {
        get
        {
            if (CameraManager.mainCamera == null || steeringWheelImage == null) return Vector2.zero;
            return CameraManager.mainCamera.WorldToScreenPoint(steeringWheelImage.transform.position);
        }
    }
    //[SerializeField] private static Vector2 steeringWheelPosition { get; } = new Vector2();

    [SerializeField] private TMPro.TextMeshProUGUI odometerText;

    private void Awake()
    {
        if (instance == null) instance = this; else Destroy(this);

        GameManager.OnInitializeGameStateController(this);
    }
    private void Start()
    {
        enabled = false;
        gameObject.SetActive(false);
    }
    private void Update()
    {
        Car car = Car.instance;
        if (car == null) return;

        if (steeringWheelImage != null)
            steeringWheelImage.transform.eulerAngles = new Vector3(0, 0, car.steeringWheelAngle);

        if (speedHand != null)
            speedHand.transform.eulerAngles = new Vector3(0, 0, 180 - car.rpm * 180);
        if (fuleHand != null)
            fuleHand.transform.eulerAngles = new Vector3(0, 0, 180 - car.fule * 180);

        if (odometerText != null)
        {
            float elapsed = GameManager.levelStartTime >= 0f ? Mathf.Max(0f, Time.time - GameManager.levelStartTime) : 0f;
            int odometer = Mathf.FloorToInt(elapsed * 10f) % 10000;
            if (odometer < 0) odometer += 10000;
            odometerText.SetText("{0:0000}", (float)odometer);
        }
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
        if(previousState == GameState.Menu)
        {
            this.enabled = true;
            if (steeringWheelImage != null && Car.instance != null)
                steeringWheelImage.sprite = Car.instance.GetStreeringWheelSprite();
        }
        if (animator != null) animator.SetBool("Dashboard", true);
        gameObject.SetActive(true);
    }

    public void OnWaitForLoseAction(GameState previousState)
    {
        if (animator != null) animator.SetBool("Dashboard", false);
    }

    public void OnShowAdAction(GameState previousState)
    {
        
    }

    public void OnContnueAction(GameState previousState)
    {

    }

    public void OnFinishAction(GameState previousState)
    {
        if (animator != null) animator.SetBool("Dashboard", false);
    }

    public void OnRestartAction(GameState previousState)
    {
        
    }
    #endregion
}
