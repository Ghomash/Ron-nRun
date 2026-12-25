using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using System;
public class ServerManager : MonoBehaviour ,IGameStateController
{
    public static ServerManager instance { get; private set; }
    private const string timeApiUrl = "http://worldtimeapi.org/api/timezone/Asia/Tehran";
    private void Awake()
    {
        if (instance == null) instance = this; else Destroy(this);

        //GameManager.OnInitializeGameStateController(this);
    }
    private void Start()
    {
        if (Application.internetReachability == NetworkReachability.NotReachable)
        {
            Debug.Log("Error. Check internet connection!");
        }

        StartCoroutine(GetRequest(timeApiUrl));
    }
    IEnumerator GetRequest(string uri)
    {
        using (UnityWebRequest webRequest = UnityWebRequest.Get(uri))
        {
            // Request and wait for the desired page.
            yield return webRequest.SendWebRequest();

            string[] pages = uri.Split('/');
            int page = pages.Length - 1;

            if (webRequest.isNetworkError)
            {
                Debug.Log(pages[page] + ": Error: " + webRequest.error);
            }
            else
            {
                Debug.Log(pages[page] + ":\nReceived: " + webRequest.downloadHandler.text);
            }
        }
    }

    private IEnumerator GetOnlineTime()
    {
        UnityWebRequest webRequest = new UnityWebRequest();








        WWW www = new WWW("http://worldtimeapi.org/api/timezone/Asia/Tehran");

        yield return www;
        if (www.error!= null)
        {
            Debug.Log($"Check Connection, error: {www.error}");
            
        }
        else
        {
            Debug.Log(www.text);
            TimeData timeData = JsonUtility.FromJson<TimeData>(www.text) ;
            Debug.Log($"Connected, time: {timeData.dateTime}");
            //timeData.dateTime.Subtract()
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
[Serializable]
public struct TimeData
{
    //public int week_number;
    //public string utc_offset;
    //public DateTime utc_datetime;
    //public int unixtime;
    //public string timezone;
    //public int raw_offset;
    //public object dst_until;
    //public int dst_offset;
    //public object dst_from;
    //public bool dst;
    //public int day_of_year;
    //public int day_of_week;
    [SerializeField] private string datetime;
    //public string client_ip;
    //public string abbreviation;

    public DateTime dateTime => DateTime.Parse(datetime);
}
