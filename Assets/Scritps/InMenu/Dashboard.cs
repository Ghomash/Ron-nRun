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
    public Vector2 steeringWheelPosition => CameraManager.mainCamera.WorldToScreenPoint(steeringWheelImage.transform.position);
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
        steeringWheelImage.transform.eulerAngles = new Vector3(0, 0, Car.instance.steeringWheelAngle);

        speedHand.transform.eulerAngles = new Vector3(0, 0, 180 - Car.instance.rpm * 180);
        fuleHand.transform.eulerAngles = new Vector3(0, 0, 180 - Car.instance.fule * 180);

        ///GC Problem
        string text = ("0000" + ((int)((Time.time - GameManager.levelStartTime) * 10f)).ToString());
        odometerText.text = text.Substring(text.Length - 4, 4);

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
            steeringWheelImage.sprite = Car.instance.GetStreeringWheelSprite();
        }
        animator.SetBool("Dashboard", true);
        gameObject.SetActive(true);
    }

    public void OnWaitForLoseAction(GameState previousState)
    {
        animator.SetBool("Dashboard", false);
    }

    public void OnShowAdAction(GameState previousState)
    {
        
    }

    public void OnContnueAction(GameState previousState)
    {

    }

    public void OnFinishAction(GameState previousState)
    {
        animator.SetBool("Dashboard", false);
    }

    public void OnRestartAction(GameState previousState)
    {
        
    }
    #endregion
}
