using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;
public class RoadCreator : MonoBehaviour , IGameStateController
{
    public static RoadCreator instance { get; private set; }

    [SerializeField] private Road[] roadPrefabs;
    [SerializeField] private LineRenderer[] pathPrefabs;
    [SerializeField] private RoadBlocker [] blockerPrefabs;
    [SerializeField] private GameObject fuleStationPrefab;
    [SerializeField] private Vector3 roadSize = Vector3.one;

    private Transform startPoint;
    private Road[] roads = new Road[30];
    private Vector2[][] paths;
    private List<Transform> dengerRoad = new List<Transform>();

    private long  createdRoadCount;
    private int lastRoadIndex=-1;
    private float lastBlockCreateTime = 0;
    private const float distanceBetweenBlocks = 7;
    private float lastFuleStatioCreateTime = 0;
    private const float distanceBetweenFuels = 7;

    private void Awake()
    {
        if (instance == null) instance = this; else Destroy(this);

        //set paths from pathprefabs
        paths = new Vector2[pathPrefabs.Length][];
        for (int i = 0; i < pathPrefabs.Length; i++)
        {
            var points = new Vector3[pathPrefabs[i].positionCount];
            pathPrefabs[i].GetPositions(points);
            paths[i] = new Vector2[points.Length];
            for (int j = 0; j < points.Length; j++)
            {
                paths[i][j] = points[j];
            }
        }

        GameManager.OnInitializeGameStateController(this);
    }

    private void Start()
    {
        startPoint = this.transform;
        CreateRoad(5, 1);
    }

    /// <summary>
    /// 
    /// </summary>
    /// <param name="roadCount"></param>
    /// <param name="roadMaxType"></param>
    /// <param name="percentChanceOfMakingHoles">between 0 and 100, if is 0 never make blocks</param>
    public void CreateRoad(int roadCount = 15, int roadMaxType = 10, int percentChanceOfMakingBlocks = 0, int percentChanceOfMakingFuleStation = 0)
    {
        roadMaxType = Mathf.Clamp(roadMaxType, 1, roadPrefabs.Length);
        percentChanceOfMakingBlocks = Mathf.Clamp(percentChanceOfMakingBlocks, 0, 100);
        percentChanceOfMakingFuleStation = Mathf.Clamp(percentChanceOfMakingFuleStation, 0, 100);
        for (int i = 0; i < roadCount; i++)
        {
            int randomRoadType = Random.Range(0, roadMaxType);

            Road road = Instantiate(roadPrefabs[randomRoadType], startPoint.position, Quaternion.Euler(0, 0, Mathf.Round(startPoint.eulerAngles.z)), transform);
            road.transform.localScale = roadSize;

            if (percentChanceOfMakingBlocks > 0 && Random.Range(0, 101 - percentChanceOfMakingBlocks) == 0)
                AddObjectOnRoad(road);
            if (percentChanceOfMakingFuleStation > 0 && Random.Range(0, 101 - percentChanceOfMakingFuleStation) == 0)
                AddObjectOnRoad(road,1);

            if (Random.Range(0, 2) == 1)
            {
                road.transform.localScale = new Vector3(-road.transform.localScale.x, road.transform.localScale.y, road.transform.localScale.z);
            }

            if (road.endPoint.rotation.eulerAngles.z == 180 ||
                road.endPoint.rotation.eulerAngles.z == -180 ||
                road.endPoint.transform.position.y < road.transform.position.y)
            {
                road.transform.localScale = new Vector3(-road.transform.localScale.x, road.transform.localScale.y, road.transform.localScale.z);
            }

            // check dont touch last road
            if (road.endPoint.eulerAngles.z != 0)
                for (int j = 0; j < dengerRoad.Count; j++)
                {
                    if (Mathf.Abs(road.endPoint.position.y - dengerRoad[j].position.y) > 21)
                    {
                        dengerRoad.RemoveRange(j, 1);
                        j--;

                    }
                    else
                    {
                        if (road.endPoint.eulerAngles.z != dengerRoad[j].eulerAngles.z && (Mathf.Abs(road.endPoint.position.x - dengerRoad[j].position.x) < 12))
                        {
                            Destroy(road.gameObject);
                            CreateRoad(roadCount - i, roadMaxType);
                            return;
                        }
                    }
                }

            if (road.endPoint.eulerAngles.z == 90 || road.endPoint.eulerAngles.z == 270)
                dengerRoad.Add(road.endPoint);


            startPoint = road.endPoint;

            lastRoadIndex = (lastRoadIndex + 1) % roads.Length;

            if (roads[lastRoadIndex] != null)
            {
                Destroy(roads[lastRoadIndex].gameObject);
            }
            roads[lastRoadIndex] = road;

            createdRoadCount++;
            //var l = Instantiate(roadPaths[road.roadTypIndex], road.transform.position, road.transform.rotation, road.transform);
            //l.transform.localScale = Vector3.one;
        }
    }

    private void FixedUpdate()
    {
        if(GameManager.gameState == GameState.Menu)
        {
            if (Vector2.Distance(startPoint.position, Car.instance.transform.position) < 20)
            {
                CreateRoad(1, 1);
                lastBlockCreateTime = Time.time;// for set levelstartime in lastcreatetime
            }
        }
        else
        {
            if (Vector2.Distance(startPoint.position, Car.instance.transform.position) < 40)
            {
                if ((Time.time - GameManager.levelStartTime) - lastFuleStatioCreateTime > distanceBetweenFuels)
                {
                    lastFuleStatioCreateTime = Time.time;
                    CreateRoad(1, 1, 0, 100);
                }
                else if ((Time.time - GameManager.levelStartTime) - lastBlockCreateTime > distanceBetweenBlocks)
                {
                    lastBlockCreateTime = Time.time;
                    CreateRoad(1, 10, 100);
                }
                else
                {
                    CreateRoad(1, 10);
                }
            }
        }
    }

    /// <summary>
    /// 
    /// </summary>
    /// <param name="road"></param>
    /// <param name="objectType"></param>
    /// <param name="position">if Postion <0 make in random pos</param>
    private void AddObjectOnRoad(Road road,int objectTypeIndex = 0)
    {
        int roadType = road.roadTypeIndex;

        if (objectTypeIndex==0)
        {
            int randomIndex = Random.Range(1, paths[roadType].Length);

            if (road.roadTypeIndex == 4) // dont create hole under floor
            {
                randomIndex = Random.Range(10, 25);
            }

            var p1 = paths[roadType][randomIndex - 1];
            var p2 = paths[roadType][randomIndex];

            var obj = Instantiate(blockerPrefabs[0],
                 road.transform.position + road.transform.TransformDirection(p2) +
                 (Vector3)Vector2.Perpendicular((p1 - p2)).normalized * Random.Range(-1.5f, 1.5f),
                 Quaternion.Euler(0, 0, Random.Range(0, 360f)), road.transform);

            obj.transform.localScale = Vector3.one * Mathf.Clamp((.5f + createdRoadCount/100f),.5f,1.2f);
            print(Vector3.one * Mathf.Clamp((.5f + createdRoadCount / 100f), .5f, 1.2f));
        }
        else
        {
            Instantiate(fuleStationPrefab,
               road.transform.position,
               road.transform.rotation, road.transform);
        }

      


        /*int roadType = road.roadTypeIndex;

        Vector3 r = roadPaths[roadType].GetPosition(0);
        for (int i = 1; i < roadPaths[roadType].positionCount; i++)
        {
            var rr = roadPaths[roadType].GetPosition(i);
            var n = Instantiate(blockerPrefabs[0], road.transform.position + road.transform.TransformDirection(rr)+(Vector3)Vector2.Perpendicular(r-rr), Quaternion.identity);
            n.transform.parent = road.transform;
            r = rr;
        }*/
    }
    
    /// <summary>
    /// 
    /// </summary>
    /// <param name="poition"></param>
    /// <param name="pointIndexOnRoad">should be defult value x<0 </param>
    /// <returns></returns>
    public Vector2 GetNearestPoint(Vector2 poition , ref Vector2Int pointIndexOnRoad )
    {
        if (pointIndexOnRoad.x < 0)
        {
            for (int i = 0; i < roads.Length; i++)
            {
                var r = roads[(i + lastRoadIndex + 1)%roads.Length];
                if (r == null) continue;
                var l= paths[r.roadTypeIndex];
                for (int j = 0; j < l.Length; j++)
                {
                    var p = l[j];
                    if (r.transform.localScale.x < 0) p.x = -p.x;
                    p= r.transform.TransformDirection(p)+r.transform.position;

                    if (Vector2.Distance(poition, p) < 2)
                    {
                        pointIndexOnRoad.Set((i + lastRoadIndex + 1) % roads.Length, j);
                        return p;
                    }
                }
            }
            pointIndexOnRoad = Vector2Int.left;
            return poition;
        }
        else
        {
            var r = roads[pointIndexOnRoad.x];
            if (r == null)
            {
                Debug.LogError("☻");
            }
            var l = paths[r.roadTypeIndex];
            var p = l[pointIndexOnRoad.y];
            if (r.transform.localScale.x < 0) p.x = -p.x;
            p = r.transform.TransformDirection(p) + r.transform.position;

            float dis = Vector2.Distance(poition, p);
            if (dis < 3)
            {
                if (pointIndexOnRoad.y + 2 < l.Length)
                {
                    pointIndexOnRoad.y++;
                }
                else
                {
                    pointIndexOnRoad.Set((pointIndexOnRoad.x + 1) % roads.Length, 1);
                }
            }
            else if (dis > 5.5f)
            {
                if (pointIndexOnRoad.y - 1 >=0)
                {
                    pointIndexOnRoad.y--;
                }
                else
                {
                    pointIndexOnRoad.x = (pointIndexOnRoad.x + roads.Length - 1) % roads.Length;
                    pointIndexOnRoad.y = paths[roads[pointIndexOnRoad.x].roadTypeIndex].Length - 1;
                }
            }

            return p;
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
        this.enabled = true;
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