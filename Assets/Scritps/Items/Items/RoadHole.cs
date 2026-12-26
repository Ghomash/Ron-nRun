using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Amulay.Utility;

namespace Amulay.Rob
{
    public class RoadHole : MonoBehaviour
    {
        // [SerializeField] private float explostionForce = 2000;
        // [SerializeField] private float explosionRadius = 3;
        // [SerializeField] private ParticleSystem explosionParticle;
        protected static readonly CarItemExteraEffect effect = new CarItemExteraEffect(-500, 0, .7f, 1.2f, 7);

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.gameObject.layer == LayerUtility.layer_car)
            {
                print(other.gameObject.name);
                var car = other.attachedRigidbody.GetComponent<CarController>() ?? other.gameObject.GetComponentInParent<CarController>();
                // car.rigidbody.AddTorque(Random.value * 250);
                // car.rigidbody.AddForce(-car.rigidbody.velocity, ForceMode2D.Force);
                car.AddItemEffect(new Item(effect), 1.5f);
                car.AddItemEffect(new Item(new CarItemExteraEffect(steerCoefficient: -1)), .5f);

                // Instantiate(explosionParticle, transform.position, Quaternion.identity);
                // Destroy(gameObject);
            }
        }
    }
}