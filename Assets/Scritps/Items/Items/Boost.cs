using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Amulay.Utility;

namespace Amulay.Rob
{
    public class Boost : MonoBehaviour
    {
        [SerializeField] private ParticleSystem boostParticle;
        protected static readonly CarItemExteraEffect effect = new CarItemExteraEffect(500, 0, 1.2f, 1, 0);
        private static Pool<ParticleSystem> boostPool;

        private void Awake()
        {
            if (boostPool == null)
            {
                boostPool = new Pool<ParticleSystem>(boostParticle, true, 1, new GameObject("[ boostPool ]").transform, true);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.gameObject.layer == LayerUtility.layer_car)
            {
                var car = other.attachedRigidbody.GetComponent<CarController>() ?? other.gameObject.GetComponentInParent<CarController>();
                car.rigidbody.AddRelativeForce(new Vector2(0, 100 * car.rigidbody.mass));
                car.AddItemEffect(new Item(effect), 1);
                boostPool.Get(2f).transform.position = transform.position;
            }
        }
    }
}