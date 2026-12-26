using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Amulay.Rob
{
    public class Test_CarBoostCheker : MonoBehaviour
    {
        CarController car;
        [SerializeField] Transform rayPointA;
        [SerializeField] Transform rayPointB;
        [SerializeField] ParticleSystem boostParticle;
        [SerializeField] private float range = 2;
        [SerializeField] private LayerMask mask;

        private void Awake()
        {
            car = GetComponent<CarController>();
        }

        private void Update()
        {
            boostParticle.Stop(true);
            if (car.drifting)
            {
                var road = Physics2D.Raycast(rayPointA.position, rayPointA.up, range, mask);
                if (road.collider != null)
                {
                    boostParticle.Play(true);
                    Debug.DrawRay(rayPointA.transform.position, rayPointA.transform.up * range, Color.blue);
                }
                else
                {
                    Debug.DrawRay(rayPointA.transform.position, rayPointA.transform.up * range, Color.red);
                }
            }

        }
    }
}
