using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Amulay.Rob
{
    public class PoliceCarInput : AICarInput
    {
        [SerializeField] private float range = 3;
        [SerializeField] CarController target;
        private void Update()
        {
            base.InputUpdate();
            if (Vector2.Distance(target.transform.position, transform.position) < range)
            {
                var angle = Vector2.SignedAngle(transform.up, target.transform.position + target.transform.up - transform.position);
                Debug.DrawLine(transform.position, target.transform.position + target.transform.up, Color.red);

                gas = 1f;
                steer = -angle;
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.DrawWireSphere(transform.position, range);
        }
    }
}
