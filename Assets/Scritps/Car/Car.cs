using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class Car : MonoBehaviour,IGameStateController
{
    #region v
    public static Car instance { get; private set; }

    [SerializeField]
    private CarData carData;

    [SerializeField]
    private SpriteRenderer carSpriteRenderer,
                           shadowSpriteRenderer,
                           flashLightSpriteRenderer;

    [SerializeField, Space(5)]
    private TrailRenderer[] wheelsTrace;

    public AudioSource crashAudioSource,
                       tireScreechAudioSource;
    public AudioClip[] tireScreechAudioClips;
    public ParticleSystem smokeParticle,
                          boostParticle,
                          EMPParticle;


    protected new Rigidbody2D rigidbody;
    protected new CapsuleCollider2D collider2D;

    private const float  steeringWheelMaxAngle = 150f/*carMovementMaxSpeed = 8, */;
    private readonly Vector3 shadowOffset = new Vector3(0, -.4f);

    public float steeringWheelAngle { get; protected set; } = 0;
    public float movementSpeed { get; private set; }
    public float fule { get; private set; } = 1;

    public bool isEngineOn { get; private set; } = false;
    public bool isAutoDrive { get; private set; } = false;
    public bool drifting { get; private set; } = false;
    public bool boosting { get; private set; } = false;

    [HideInInspector] public float rpm = 0;
    private float rpmPerSecend = .05f;

    private Vector2 steeringWheelPosition; //get from game manager

    private Vector2[] followPoints = new Vector2[30];
    private int fIndex = 0;
    private Vector2Int pointIndexOnRoad = Vector2Int.left;

    private float driftStartTime = -1;
    private bool lastFrameDrifting = false;
    #endregion

    #region start
    private void Awake()
    {
        //if ((this.GetType() != typeof(PoliceCar)))
        if (instance == null) instance = this; else { Destroy(instance.gameObject); instance = this; }

        rigidbody = GetComponent<Rigidbody2D>();
        collider2D = GetComponent<CapsuleCollider2D>();

        GameManager.OnInitializeGameStateController(this);
    }
    private void Start()
    {
        Initialize();
        isEngineOn = true;

        for (int i = 0; i < followPoints.Length; i++)
        {
            followPoints[i] = new Vector2(0, i - followPoints.Length);
        }
        fIndex = followPoints.Length - 2;
    }
    private void Initialize()
    {
        rigidbody.mass = carData.Mass;

        shadowSpriteRenderer.sprite = carData.CarSprite;
        GetComponent<SpriteRenderer>().sprite = carData.CarSprite;
        steeringWheelPosition = Dashboard.instance.steeringWheelPosition;

        rpmPerSecend = carData.MovementMaxSpeed * carData.MovementMaxSpeed / 1000f;
    }
    #endregion

    #region UpdateMethod
    private void Update()
    {
        RoadCreator.instance.GetNearestPoint(transform.position, ref pointIndexOnRoad);

      
        if (GameManager.gameState == GameState.Play)
        {
            isAutoDrive = false;
            SteeringWheelInput();
            fule = Mathf.MoveTowards(fule, 0, carData.FuelConsumption * Time.deltaTime);
        }
        else if (GameManager.gameState == GameState.Contnue)
        {
            Vector2 vec = RoadCreator.instance.GetNearestPoint(transform.position, ref pointIndexOnRoad);
            Vector2 dirc = vec - (Vector2)transform.position;
            float f = Mathf.Atan2(-dirc.x, dirc.y) * Mathf.Rad2Deg;
            transform.eulerAngles = new Vector3(0, 0, Mathf.MoveTowardsAngle(transform.eulerAngles.z, f, carData.RotationMaxSpeed *Time.deltaTime * 500));// =new Vector3(0,0 ,Mathf.MoveTowards(transform.eulerAngles.z,f, carData.RotationMaxSpeed * Time.deltaTime));
            Debug.DrawLine(transform.position, vec, Color.white);

            rigidbody.angularVelocity = 0;
            steeringWheelAngle = 0;

        }


        movementSpeed = rigidbody.linearVelocity.magnitude;
        rpm = Mathf.MoveTowards(rpm, carData.MaxRpm, rpmPerSecend * Time.deltaTime);

        if (fule == 0)
        {
            if(isEngineOn)
            Lose();
        }
        //Shadow
        shadowSpriteRenderer.transform.position = transform.position + shadowOffset;
        shadowSpriteRenderer.transform.rotation = transform.rotation;
    }

    private void FixedUpdate()
    {
        //FollowPoints
        followPoints[fIndex] = (Vector2)transform.position + rigidbody.linearVelocity.normalized;/*+transform.up;*/
        if (Vector2.Distance(followPoints[fIndex], followPoints[(fIndex - 1 < 0) ? followPoints.Length - 1 : fIndex - 1]) > 1.5f)
        {
            fIndex = (fIndex + 1) % followPoints.Length;
            followPoints[fIndex] = transform.position + transform.up;
        }


        //CheckDrifting
        drifting = Vector2.Angle(transform.up, rigidbody.linearVelocity) > 30;

        CheckBoosing();

        if (isEngineOn)
        {
            Movement();
            Effects();
            CheckActions();
        }
    }

    private void Effects()
    {

        if (drifting)
        {
            if (boosting)
            {
                if (!boostParticle.isPlaying)
                    boostParticle.Play();
            }
            else
            {
                if (boostParticle.isPlaying)
                    boostParticle.Stop();
            }

            if (!tireScreechAudioSource.isPlaying)
            {
                tireScreechAudioSource.clip = tireScreechAudioClips[Random.Range(0, tireScreechAudioClips.Length)];
                tireScreechAudioSource.Play();
            }

        }
        else
        {

            if (boosting)
            {
                if (!boostParticle.isPlaying)
                    boostParticle.Play();
            }
            else
            {
                if (boostParticle.isPlaying)
                    boostParticle.Stop();
            }

            tireScreechAudioSource.Stop();

        }

        for (int i = 0; i < wheelsTrace.Length; i++)
        {
            wheelsTrace[i].emitting = drifting;
        }
    }

    private void Movement()
    {
        rigidbody.MoveRotation(transform.rotation.eulerAngles.z +
            steeringWheelAngle / steeringWheelMaxAngle * carData.RotationMaxSpeed *
            rigidbody.linearVelocity.magnitude / carData.MovementMaxSpeed * Time.fixedDeltaTime);

        rigidbody.AddRelativeForce(Vector2.up * carData.MovemetAcceleration * Time.fixedDeltaTime);

        if (drifting)
        {
            if (!boosting)
            {
                rigidbody.linearVelocity = Vector2.MoveTowards(rigidbody.linearVelocity, Vector2.zero, 5 * Time.fixedDeltaTime);
            }
            else
            {
                float v = Vector2.Angle(transform.up, rigidbody.linearVelocity);
                rigidbody.linearVelocity *= 1.05f;
                rigidbody.AddRelativeForce(Vector2.up * carData.MovemetAcceleration / 2 * Time.fixedDeltaTime);
                // rigidbody.AddRelativeForce(Vector2.up * carData.movemetAcceleration / 2);
            }

        }
        if (!boosting)
        {
            if (rigidbody.linearVelocity.magnitude > carData.MovementMaxSpeed)
                rigidbody.linearVelocity = Vector2.ClampMagnitude(rigidbody.linearVelocity, carData.MovementMaxSpeed);

        }
        else
        {
            if (rigidbody.linearVelocity.magnitude > carData.MovementMaxSpeed * 1.1f)
                rigidbody.linearVelocity = Vector2.ClampMagnitude(rigidbody.linearVelocity, carData.MovementMaxSpeed * 1.1f);
        }


        Debug.DrawLine(transform.position, transform.position + transform.up * 5, Color.red);
        Debug.DrawLine(transform.position, transform.position + (Vector3)rigidbody.linearVelocity, Color.green);

    }

    private void CheckActions()
    {
        if (drifting != lastFrameDrifting)
        {
            if (drifting)
            {
                driftStartTime = Time.time;
            }
            else
            {
                //check dontCrash
                print("drifting: " + ((Time.time - driftStartTime) + "   ").ToString().Substring(0, 3)); //dangerous
                GameManager.instance.SetDriftingLength(Time.time - driftStartTime);
                driftStartTime = -1;
            }
            lastFrameDrifting = drifting;
        }
        else
        {

        }

    }

    protected virtual void SteeringWheelInput()
    {
#if UNITY_EDITOR
        if (Input.GetButton("Horizontal"))
        {
            steeringWheelAngle = Mathf.MoveTowards(steeringWheelAngle, steeringWheelMaxAngle * -Input.GetAxis("Horizontal"), carData.RotationMaxSpeed * Time.deltaTime);
        }
        else
#endif

        //Streering wheel rotation;
        if (Input.GetMouseButton(0))
        {
            Vector2 dirc = (Vector2)Input.mousePosition - Dashboard.instance.steeringWheelPosition; ///* fix this;
            //Vector2 dirc = (Vector2)Input.mousePosition - steeringWheelPosition;

            // steeringWheelAngle = Mathf.Lerp(steeringWheelAngle, angle, carData.rotationMaxSpeed * Time.deltaTime);
            steeringWheelAngle = Mathf.MoveTowards(steeringWheelAngle, Mathf.Atan2(-dirc.x, dirc.y) * Mathf.Rad2Deg, carData.RotationMaxSpeed * Time.deltaTime);
        }
        else
        {
            // steeringWheelAngle = Mathf.Lerp(steeringWheelAngle, 0, carData.rotationMaxSpeed * 2f * Time.deltaTime);
            steeringWheelAngle = Mathf.MoveTowards(steeringWheelAngle, 0, carData.RotationMaxSpeed * 3f * Time.deltaTime);

        }

    }

    private void CheckBoosing()
    {
        if (drifting)
        {
            //var collider = Physics2D.OverlapPoint(transform.position + transform.TransformDirection(.5f, -2f, 0));
            var collider = Physics2D.Raycast(transform.position + transform.TransformDirection(.7f, -.5f, 0), -transform.up, (boosting) ? 2.5f : 1.5f).collider;

            if (collider != null && collider.CompareTag("Road"))
            {
                boosting = true;
            }
            else
            {
                collider = Physics2D.Raycast(transform.position + transform.TransformDirection(-.7f, -.5f, 0), -transform.up, (boosting) ? 2.5f : 1.5f).collider;
                if (collider != null && collider.CompareTag("Road"))
                {
                    boosting = true;
                }
                else
                {
                    boosting = false;
                }
            }
        }
        else
        {

            boosting = false;
        }

        //debug
        {
            Debug.DrawRay(transform.position + transform.TransformDirection(.7f, -.5f, 0), -transform.up * ((boosting) ? 2.5f : 1.5f), Color.gray);
            Debug.DrawRay(transform.position + transform.TransformDirection(-.7f, -.5f, 0), -transform.up * ((boosting) ? 2.5f : 1.5f), Color.gray);
        }
    }
    #endregion
    private void Lose()
    {
        EngineTurnOff();
        GameManager.instance.OpenWaitForLosePanel();
        PoliceCenter.instance.InstenceNewPolice(followPoints[(fIndex + 20) % followPoints.Length], 3);

    }

    private void EngineTurnOff()
    {
        isEngineOn = false;
        drifting = false;
        boosting = false;

        driftStartTime = Time.time;
        
        Effects();
        CheckActions();

        rigidbody.mass = carData.Mass + 20;
        rigidbody.linearDamping = 2;
        rigidbody.angularDamping = 2;
    }

    private void EngineTurnOn()
    {
        isEngineOn = true;
        rigidbody.mass = carData.Mass;
        rigidbody.linearDamping = .1f;
        rigidbody.angularDamping = .05f;
    }

    #region Collision

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (isEngineOn && !isAutoDrive)
            if (other.CompareTag("RoadBlocker"))
            {
                rpm -= .2f;
                crashAudioSource.Play();
                if (rpm <= 0)
                {
                    rpm = 0;
                    Lose();
                }
                CameraManager.instance.AddNoise(.3f, 5, .2f);
            }
            else if (other.CompareTag("FuelStation"))
            {
                fule = 1;
            }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("SteepRoad"))
        {
            if (this.gameObject.layer == LayerMask.NameToLayer("Default"))
            {
                this.gameObject.layer = LayerMask.NameToLayer("NegativeFloor");

                ChangeRendererSortingOrder(-10);

            }
            else if (this.gameObject.layer == LayerMask.NameToLayer("NegativeFloor"))
            {
                this.gameObject.layer = LayerMask.NameToLayer("Default");
                ChangeRendererSortingOrder(10);
            }
        }
    }

    private void ChangeRendererSortingOrder(int dis)  //dangerous
    {
        carSpriteRenderer.sortingOrder += dis;
        shadowSpriteRenderer.sortingOrder += dis;
        flashLightSpriteRenderer.sortingOrder += dis;
        boostParticle.GetComponent<ParticleSystemRenderer>().sortingOrder += dis;
        smokeParticle.GetComponent<ParticleSystemRenderer>().sortingOrder += dis;
        for (int i = 0; i < wheelsTrace.Length; i++)
        {
            wheelsTrace[i].sortingOrder += dis;
            //Instantiate(wheelsTrace[i],transform);
            //wheelsTrace[i].Clear();
        }
    }

    private void OnCollisionEnter2D(Collision2D other)
    {
        if (isEngineOn && !isAutoDrive)
            if (other.gameObject.tag == "Road")
            {
                rpm = 0;
                crashAudioSource.Play();
                Lose();
                CameraManager.instance.AddNoise(.05f, 20, .1f);
                Handheld.Vibrate();
            }

    }

    #endregion

    #region public Get Set interaction // fix this part

    public CarData GetCarData() => carData;

    public int GetCarPrice() => carData.PriceCoin;

    public void SetCarData(bool isUnlocked = true)
    {
        carData.IsUnlock = isUnlocked;
    }

    public Sprite GetStreeringWheelSprite() => carData.SteeringWheelSprite;

    public Vector2 GetNearestPoint(Vector2 pos, ref int lastIndex)
    {

        if (lastIndex < 0)
        {
            lastIndex = 1;
            float dis = Vector2.Distance(pos, followPoints[(1 + fIndex) % followPoints.Length]);
            for (int i = 1; i < followPoints.Length; i++)
            {
                float nDIs = Vector2.Distance(pos, followPoints[(i + 1 + fIndex) % followPoints.Length]);
                if (nDIs < dis)
                {
                    lastIndex = i + 1;
                    dis = nDIs;
                }
            }
            return followPoints[(lastIndex + fIndex) % followPoints.Length];
        }
        //because is too far from rob car
        else if (lastIndex == 1 && Vector2.Distance(pos, followPoints[(lastIndex + fIndex) % followPoints.Length]) > 15f)
        {
            lastIndex = -2;
            return Vector2.zero;
        }
        else
        {
            float dis = Vector2.Distance(pos, followPoints[(lastIndex + fIndex) % followPoints.Length]);
            if (lastIndex % followPoints.Length != 0 && dis < 2)
            {
                lastIndex++;
            }
            else if (lastIndex % followPoints.Length != 1 && dis > 5)
            {
                lastIndex--;
            }
            return followPoints[(lastIndex + fIndex) % followPoints.Length];
        }


    }

    public void ContnueDriving()
    {
        isAutoDrive = true;
        //pointIndexOnRoad = Vector2Int.left;
        EngineTurnOn();
        rigidbody.linearVelocity = Vector2.zero;
        rigidbody.angularVelocity = 0;
        for (int i = 0; i < 3; i++)
        {
            Instantiate(EMPParticle, transform.position, Quaternion.identity);
        }
        CameraManager.instance.AddNoise(.05f, 20, .1f);
    }
    #endregion

    #region debug
#if UNITY_EDITOR
    private void OnDrawGizmos()
    {

        // Gizmos.color = Color.black;
        // Gizmos.DrawSphere(transform.position + transform.up * -1.5f + transform.right * .5f, .1f);
        // Gizmos.DrawSphere(transform.position + transform.up * -1.5f - transform.right * .5f, .1f);


        // Vector3 vec = mainCamera.ScreenToWorldPoint(Input.mousePosition + Vector3.forward * mainCamera.transform.position.z) - transform.position;
        // Debug.Log((Mathf.Atan(vec.y / vec.x) * Mathf.Rad2Deg - transform.eulerAngles.z));
        Gizmos.color = Color.red;
        for (int i = 1; i < followPoints.Length; i++)
        {
            Gizmos.DrawLine(followPoints[(fIndex + i) % followPoints.Length], followPoints[(fIndex + i + 1) % followPoints.Length]);
            Gizmos.DrawWireSphere(followPoints[(fIndex + i) % followPoints.Length], .1f);
        }
    }
#endif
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
        fule = 1;
        ContnueDriving();
    }

    public void OnFinishAction(GameState previousState)
    {
        
    }
   
    public void OnRestartAction(GameState previousState)
    {
        
    }
    #endregion
    private void OnDestroy()
    {
        GameManager.OnDeleteGameStateController(this);
    }
}


