using System.Collections;
using System.Collections.Generic;
using UnityEngine;
// using Cinemachine;
#if UNITY_EDITOR
using UnityEditor;
#endif
public class CameraManager : MonoBehaviour , IGameStateController
{
    public static CameraManager instance { get; private set; }
    public static Camera mainCamera;
    // private CinemachineBrain cinemachineBrain;
    // [SerializeField] private Cinemachine.CinemachineVirtualCamera[] virtualCameras;
    private int selectedCameraIndex = 0;
    private float backgorundColorOffset;
    public float cameraMoveSpeed = 12f;
    [SerializeField] private Transform PoliceSiren;
    private void Awake()
    {
        if (instance == null) instance = this; else Destroy(this);

        mainCamera = GetComponent<Camera>();
        // cinemachineBrain = GetComponent<CinemachineBrain>();

        GameManager.OnInitializeGameStateController(this);

    }
    private void Start()
    {
        //this.enabled = false;

        // for (int i = 0; i < virtualCameras.Length; i++)
        // {
        //     virtualCameras[i].enabled = true;
        //     virtualCameras[i].Priority = 0;

        //     virtualCameras[i].Follow = Car.instance.transform;
        //     virtualCameras[i].LookAt = Car.instance.transform;

        // }
        // virtualCameras[selectedCameraIndex].Priority = 1;

        // virtualCameras[selectedCameraIndex].m_Lens.FieldOfView = 60;

        backgorundColorOffset = Random.Range(0, 1f);

    }
    private void FixedUpdate()
    {
        if(GameManager.gameState == GameState.Menu)
        {
            mainCamera.orthographicSize = 5 + Mathf.PerlinNoise(Time.time, Time.time);
            //mainCamera.transform.position = (Vector3)Vector2.SmoothDamp(mainCamera.transform.position, Car.instance.transform.position,ref vector, cameraMoveSpeed * Time.deltaTime) - Vector3.forward * 10;
            mainCamera.transform.position = (Vector3)Vector2.MoveTowards(mainCamera.transform.position, Car.instance.transform.position, cameraMoveSpeed * .5f * Time.deltaTime) - Vector3.forward * 10;
        }
        else
        {
            mainCamera.orthographicSize = Mathf.SmoothStep(mainCamera.orthographicSize, 5 + Car.instance.rpm * 15f, 10f * Time.deltaTime);
            mainCamera.transform.position = (Vector3)Vector2.MoveTowards(mainCamera.transform.position, Car.instance.transform.position, cameraMoveSpeed * Time.deltaTime) - Vector3.forward * 10;

        }

        // mainCamera.transform.position = (Vector3)Vector2.Lerp(mainCamera.transform.position, Car.instance.transform.position, 1) - Vector3.forward;


        // CameraManager.mainCamera.backgroundColor = Color.HSVToRGB(((Time.time / 30f) + backgorundColorOffset) % 1, 1, 1);

        // int index = 1;
        // for (int i = 1; i < RoadCreator.instance.roads.Length; i++)
        // {
        //     if (Mathf.Abs(RoadCreator.instance.roads[i].endPoint.position.y - PoliceSiren.position.y) < Mathf.Abs(RoadCreator.instance.roads[index].endPoint.position.y - PoliceSiren.position.y))
        //     {
        //         index = i;
        //     }
        // }


        PoliceSiren.position = new Vector3(mainCamera.transform.position.x, mainCamera.transform.position.y + -mainCamera.orthographicSize + -1 * Car.instance.rpm * 10);


        #region del
        // #if UNITY_EDITOR
        //         if (Input.GetKeyDown(KeyCode.M))
        //         {
        //             SwitchCamera(selectedCameraIndex + 1);
        //         }
        //         else if (Input.GetKeyDown(KeyCode.N))
        //         {
        //             SwitchCamera(selectedCameraIndex - 1);
        //         }
        // #endif



        // if (Car.instance.score < .25)
        // {
        //     SwitchCamera(0);
        // }
        // else if (Car.instance.score < .5)
        // {
        //     SwitchCamera(1);
        // }
        // else if (Car.instance.score < .75)
        // {
        //     SwitchCamera(2);

        // }
        // else if (Car.instance.score < 1f)
        // {
        //     SwitchCamera(3);
        // }

        //     virtualCameras[selectedCameraIndex].m_Lens.FieldOfView = Mathf.LerpUnclamped(virtualCameras[selectedCameraIndex].m_Lens.FieldOfView,
        //    60 + Car.instance.score * 40, 100f * Time.deltaTime);

        //     virtualCameras[selectedCameraIndex].m_Lens.FieldOfView = Mathf.SmoothStep(virtualCameras[selectedCameraIndex].m_Lens.FieldOfView,
        //    60 + Car.instance.score * 40, 100f * Time.deltaTime);

        //     virtualCameras[selectedCameraIndex].m_Lens.OrthographicSize = Mathf.SmoothStep(virtualCameras[selectedCameraIndex].m_Lens.OrthographicSize,
        //   5 + Car.instance.score * 15f, 10f * Time.deltaTime);

        // int index = 0;

        // for (int i = 1; i < RoadCreator.instance.roads.Length; i++)
        // {
        //     if (Mathf.Abs(RoadCreator.instance.roads[i].endPoint.position.y - PoliceSiren.position.y) < Mathf.Abs(RoadCreator.instance.roads[index].endPoint.position.y - PoliceSiren.position.y))
        //     {
        //         index = i;
        //     }
        // }


        // PoliceSiren.position = new Vector3(RoadCreator.instance.roads[index].endPoint.position.x, mainCamera.transform.position.y + -mainCamera.orthographicSize + -1 * Car.instance.score * 10);

        // Debug.Log(virtualCameras[selectedCameraIndex].m_Lens.FieldOfView);
    }
    private void SwitchCamera(int newCamIndex)
    {
        // if (newCamIndex >= 0 && newCamIndex < virtualCameras.Length && newCamIndex != selectedCameraIndex)
        // {
        //     virtualCameras[newCamIndex].Priority = 1;
        //     virtualCameras[selectedCameraIndex].Priority = 0;
        //     selectedCameraIndex = newCamIndex;
        // }
    }
    public void AddNoise(float size , float power , float time)
    {
        StartCoroutine(ShakeAnimation(size, power, time));
    }
    private IEnumerator ShakeAnimation(float size,float power,float time)
    {
        float startTime = Time.unscaledTime;
        float t;
        do
        {
            yield return null;
            t = Time.unscaledTime;
            mainCamera.transform.position += new Vector3(Mathf.PerlinNoise(t * power, -t * power) * size, Mathf.PerlinNoise(-t * power, t * power) * size);
        } while (t - startTime < time);
    }
    #endregion
    #region IGameController
    public void OnInitializeAction(GameState previousState)
    {
        
    }

    public void OnMenuAction(GameState previousState)
    {
        this.enabled = true;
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
    #region Editor
#if UNITY_EDITOR

    [CustomEditor(typeof(CameraManager))]
    public class CameraManagerEditor : Editor
    {

        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();
            if (!Application.isEditor) return;
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+", GUILayout.MaxWidth(20)))
            {
                CameraManager.instance.SwitchCamera(CameraManager.instance.selectedCameraIndex + 1);
            }
            if (GUILayout.Button("-", GUILayout.MaxWidth(20)))
            {
                CameraManager.instance.SwitchCamera(CameraManager.instance.selectedCameraIndex - 1);
            }
            EditorGUILayout.EndHorizontal();
        }
    }

    private void OnDrawGizmos()
    {
        if (!Application.isEditor) return;
        // Gizmos.DrawSphere(mainCamera.plane)
        // Gizmos.color = Color.red;
        // Gizmos.DrawSphere(mainCamera.transform.position + new Vector3(0, -mainCamera.orthographicSize) + -Vector3.up * Car.instance.score * 30, 1);

        // int index = 0;

        // for (int i = 1; i < RoadCreator.instance.roads.Length; i++)
        // {
        //     if (Mathf.Abs(RoadCreator.instance.roads[i].endPoint.position.y - PoliceSiren.position.y) < Mathf.Abs(RoadCreator.instance.roads[index].endPoint.position.y - PoliceSiren.position.y))
        //     {
        //         index = i;
        //     }
        // }
        // draw
    }
#endif
    #endregion
}
