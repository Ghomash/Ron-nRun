using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Threading.Tasks;
using System.Threading;

namespace Amulay.Rob
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class CarController : MonoBehaviour
    {
        [Header("Options")]
        [SerializeField] private CarData data;
        [SerializeField] private Vector3 shadowOffset;

        [Header("Components")]
        [SerializeField] private BaseCarInput input;
        [SerializeField] private SpriteRenderer carSpriteRenderer;
        [SerializeField] private SpriteRenderer shadowSpriteRenderer;
        [Header("Effects")]
        [SerializeField] private TrailRenderer[] tireTrail;
        [SerializeField] private ParticleSystem smokeParticle;
        [SerializeField] private ParticleSystem boostParticle;

        ///Components Refrences
        private Rigidbody2D rb;

        ///Local Variables
        private float currentAcceleration;
        private float currentSpeed;
        private float currentAngularVelocity;
        private CarItemExteraEffect exteraEffect;

        ///Public Properties
        public new Rigidbody2D rigidbody => rb;
        public bool drifting { get; protected set; }
        public bool boosing { get; protected set; }
        public List<Item> items { get; protected set; } = new List<Item>();

        ///Static Properties
        public static List<CarController> cars { get; protected set; } = new List<CarController>();

        private void Awake()
        {
            Init();
        }

        private void Init()
        {
            input = input ?? GetComponent<BaseCarInput>();
            rb = GetComponent<Rigidbody2D>();
            rb.mass = data.mass;
            rb.linearDamping = data.linearDrag;
            rb.angularDamping = data.angularDrag;
            drifting = false;
            exteraEffect = new CarItemExteraEffect(0);
            cars.Add(this);
        }

        private void FixedUpdate()
        {
            //TODO: move this func to update;
            drifting = CheckDirifting();
            Movement();
            TireTrailUpdate();
            ShadowPostionUpdate();
        }

        private void TireTrailUpdate()
        {
            foreach (var trail in tireTrail)
            {
                trail.emitting = drifting;
            }
        }

        private void ShadowPostionUpdate()
        {
            shadowSpriteRenderer.transform.position = transform.position + shadowOffset;
            shadowSpriteRenderer.transform.rotation = transform.rotation;
        }

        private bool CheckDirifting()
        {
            return Vector2.Angle(transform.up, rb.linearVelocity) > data.diriftingAngle;
        }

        private void Movement()
        {
            ///movement
            currentAcceleration = (input.gas * exteraEffect.gasCoefficient) * (data.accelerationPower + exteraEffect.accelerationPower);
            rb.AddRelativeForce(new Vector2(0, currentAcceleration));
            currentSpeed = rb.linearVelocity.magnitude;

            ///steering wheel
            currentAngularVelocity = Mathf.Lerp(0, ((input.steer * exteraEffect.steerCoefficient) * (data.steeringPower + exteraEffect.steeringPower)), currentSpeed / data.minSpeedForSteering);
            rb.AddTorque(-currentAngularVelocity);

            ///direct steering
            //rb.angularVelocity = currentAngularVelocity;
            ///test
            //direction = Mathf.Sign(Vector2.Dot(rb.velocity, rb.GetRelativeVector(Vector2.up)));
            //rb.rotation += steerInput * steeringPower * rb.velocity.magnitude * direction;
            //rb.AddRelativeForce(-Vector2.right * rb.velocity.magnitude * steeringAmount / 2);
        }

        #region ItemExteraEffect
        public async void AddItemEffect(Item item, float lifeTime = 0)
        {
            if (item == null)
                return;
            print($"AddItem {item}");

            items.Add(item);
            UpdateItemExteraEffect();

            if (lifeTime > 0)
            {
                ///set delay- if gameobject will be destroyed then return
                await Task.Delay((int)(lifeTime * 1000));
                if (this == null)
                    return;
                RemoveItemEffect(item);
            }
        }

        public bool RemoveItemEffect(Item item)
        {
            // print($"RemoveItem {item}");
            bool exist = items.Remove(item);
            if (exist)
                UpdateItemExteraEffect();
            return exist;
        }

        private void UpdateItemExteraEffect()
        {
            exteraEffect = new CarItemExteraEffect(0);
            foreach (var item in items)
                exteraEffect += item.data;
        }
        #endregion


#if UNITY_EDITOR
        private void OnValidate()
        {
            // Init();
            rb = GetComponent<Rigidbody2D>();
            rb.mass = data.mass;
            rb.linearDamping = data.linearDrag;
            rb.angularDamping = data.angularDrag;
            ShadowPostionUpdate();
        }
#endif
    }

    [System.Serializable]
    public struct CarData
    {
        public float accelerationPower;
        public float steeringPower;
        public float minSpeedForSteering;
        public float diriftingAngle;
        public float mass;
        public float linearDrag;
        public float angularDrag;
    }

    [System.Serializable]
    public struct CarItemExteraEffect
    {
        public float accelerationPower;
        public float steeringPower;
        public float gasCoefficient;
        public float steerCoefficient;
        public float linearDrag;
        public float angularDrag;

        public CarItemExteraEffect(float accelerationPower = 0, float steeringPower = 0, float gasCoefficient = 1, float steerCoefficient = 1, float linearDrag = 0, float angularDrag = 0)
        {
            this.accelerationPower = accelerationPower;
            this.steeringPower = steeringPower;
            this.gasCoefficient = gasCoefficient;
            this.steerCoefficient = steerCoefficient;
            this.linearDrag = linearDrag;
            this.angularDrag = angularDrag;
        }

        public static CarItemExteraEffect operator +(CarItemExteraEffect c1, CarItemExteraEffect c2)
        {
            return new CarItemExteraEffect()
            {
                accelerationPower = c1.accelerationPower + c2.accelerationPower,
                steeringPower = c1.steeringPower + c2.steeringPower,
                gasCoefficient = c1.gasCoefficient * c2.gasCoefficient,
                steerCoefficient = c1.steerCoefficient * c2.steerCoefficient,
                linearDrag = c1.linearDrag + c2.linearDrag,
                angularDrag = c1.angularDrag + c2.angularDrag,
            };
        }
    }
}