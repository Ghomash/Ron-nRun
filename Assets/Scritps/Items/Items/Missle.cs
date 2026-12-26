using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Amulay.Utility;
using UnityEngine.Rendering;
namespace Amulay.Rob
{
    public class Missle : MonoBehaviour
    {
        protected static readonly CarItemExteraEffect effect = new CarItemExteraEffect(0, 0, .3f, .3f, 7);
        public static Pool<Missle> pool { get; private set; }
        public static Pool<ParticleSystem> explosionParticlePool { get; private set; }
        [SerializeField] private Missle prefab;
        [SerializeField] private ParticleSystem explosionParticle;

        [SerializeField] private float speed;
        [SerializeField] private float explosionForce = 2000;
        [SerializeField] private float explosionRadius = 3;
        private CarController owner;
        private new Rigidbody2D rigidbody;
        private Transform target;

        private void Awake()
        {
            if (explosionParticlePool == null)
            {
                explosionParticlePool = new Pool<ParticleSystem>(explosionParticle, true, 3, container: new GameObject("[ ExplosionParticle Pool ]").transform);
                pool = new Pool<Missle>(prefab, true, 3, container: new GameObject("[ Missle Pool ]").transform);
            }

            rigidbody = GetComponent<Rigidbody2D>();
        }

        public void Shoot(CarController owner)
        {
            this.owner = owner;
            var cars = new List<CarController>(CarController.cars);
            cars.Remove(owner);

            var position = transform.position;
            var directon = transform.up;

            float nearestCarDistance = float.PositiveInfinity;
            int nearestCarIndex = 0;
            for (int i = 0; i < cars.Count; i++)
            {
                /// ignore cars in behind
                if (Vector2.Angle(directon, (cars[i].transform.position - position).normalized) > 70)
                {
                    cars.RemoveRange(i, 1);
                    i--;
                    continue;
                }

                ///find nearest car
                float distance = (cars[i].transform.position - position).sqrMagnitude;
                if (distance < nearestCarDistance)
                {
                    nearestCarDistance = distance;
                    nearestCarIndex = i;
                }
            }

            if (cars.Count != 0)
                target = cars[nearestCarIndex].transform;
            else
            {
                rigidbody = rigidbody ?? GetComponent<Rigidbody2D>();
                rigidbody.linearVelocity = transform.up * speed;
            }
        }

        private void FixedUpdate()
        {
            if (target != null)
            {
                var direction = (target.position - transform.position).normalized;
                transform.up = Vector3.Lerp(transform.up, direction, 10 * Time.fixedDeltaTime);
                rigidbody.linearVelocity = transform.up * speed;
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.gameObject == owner.gameObject)
                return;

            if (other.gameObject.layer == LayerUtility.layer_car)
            {
                var car = other.attachedRigidbody.GetComponent<CarController>() ?? other.gameObject.GetComponentInParent<CarController>();
                car.rigidbody.AddExplosionForce(explosionForce, transform.position, explosionRadius);
                car.AddItemEffect(new Item(effect), 1.5f);
            }

            explosionParticlePool.Get(3f).transform.position = transform.position;
            pool.Relese(this);
            // Destroy(gameObject);
        }
    }
}