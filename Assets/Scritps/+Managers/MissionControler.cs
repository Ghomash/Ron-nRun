using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MissionControler : MonoBehaviour , IGameStateController
{
    public static MissionControler instance { get; private set; }
    [SerializeField] private MissionObject missionObject;
    private Mission[] missions => missionObject.missions;
    private Mission activeMission;
    private int activeMisstionIndex=0;
    delegate float calculation();
    calculation c;
    private void Awake()
    {
        if (instance == null) instance = this; else Destroy(this);

        GameManager.OnInitializeGameStateController(this);
    }
    private void Start()
    {
        Initialize();
    }
    private void Initialize()
    {
        //load actice mission index;
        c = DistanceMissionLogic;
        activeMission = missions[activeMisstionIndex].Clone();
    }
    private void Update()
    {
        //calculation();
    }
    private void Calculate()
    {
        if (activeMission.timesCount > 0)
        {
            if (activeMission.roandCount > 0)
            {
                if (activeMission.value > c())
                {

                }
                else
                {
                    //done round
                }
            }
        }
    }
    private float DistanceMissionLogic()
    {
        return 0;
    }
    private void OnLevelEnd()
    {

    }
    private void MisstionDone()
    {
        
    }
    //private new void ToString(Mission m)
    //{
        
    //}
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
