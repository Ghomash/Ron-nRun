using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PoliceCenter : MonoBehaviour,IGameStateController
{
    public static PoliceCenter instance { get; private set; }
    [SerializeField] private Police[] policePrefab;
    [SerializeField] private List<Police> polices= new List<Police>();
    private void Awake()
    {
        if (instance == null) instance = this; else Destroy(this);

        GameManager.OnInitializeGameStateController(this);
    }
    public void InstenceNewPolice(Vector2 position , int count)
    {
        for (int i = 0; i < count; i++)
        {
           polices.Add(Instantiate(policePrefab[0], position, Quaternion.identity, this.transform));
        }
    }
    public void BreakAll()
    {
        for (int i = 0; i < polices.Count; i++)
        {
            polices[i].enabled = false;
            polices[i].GetComponent<Rigidbody2D>().AddForce((Car.instance.transform.position-polices[i].transform.position).normalized*-30, ForceMode2D.Impulse);
        }
    }
    public void I_AM_DEAD(Police police)
    {
        polices.Remove(police);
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
        BreakAll();
    }

    public void OnFinishAction(GameState previousState)
    {
        
    }
   
    public void OnRestartAction(GameState previousState)
    {
        
    }
    #endregion
}
