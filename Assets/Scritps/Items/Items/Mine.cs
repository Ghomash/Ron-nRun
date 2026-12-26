using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Amulay.Utility;

namespace Amulay.Rob
{
    public class Mine : MonoBehaviour
    {
        [SerializeField] private float explostionForce = 2000;
        [SerializeField] private float explosionRadius = 3;
        [SerializeField] private ParticleSystem explosionParticle;
        protected static readonly CarItemExteraEffect effect = new CarItemExteraEffect(0, 0, .3f, .3f, 7);
        private static Pool<ParticleSystem> explosionParticlePool;

        private void Awake()
        {
            if (explosionParticlePool == null)
            {
                explosionParticlePool = new Pool<ParticleSystem>(explosionParticle, true, 1, new GameObject("[ ExplosionParticlePool ]").transform, true);
            }
        }

      private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.gameObject.layer == LayerUtility.layer_car)
            {
                var car = other.attachedRigidbody.GetComponent<CarController>() ?? other.gameObject.GetComponentInParent<CarController>();
                car.rigidbody.AddExplosionForce(explostionForce, transform.position, explosionRadius);
                car.AddItemEffect(new Item(effect), 1.5f);
                explosionParticlePool.Get(2f).transform.position = transform.position;
                Destroy(gameObject);
            }
        }
    }
}