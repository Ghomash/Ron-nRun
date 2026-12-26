using System.Collections;
using System.Collections.Generic;
using Amulay.Utility;
using UnityEngine;

namespace Amulay.Rob
{

    [RequireComponent(typeof(Rigidbody2D))]
    public class ExplotionBullet : MonoBehaviour
    {

        [SerializeField] private float lifeTime = 3;
        [SerializeField] private float shootPower = 30;
        [SerializeField] private float radius = 30;
        [SerializeField] private LayerMask layerMask;
        [SerializeField] private float explosionForce;

        private Coroutine lifeTimerCoroutine;

        private new Rigidbody2D rigidbody;

        private void Awake()
        {
            rigidbody = GetComponent<Rigidbody2D>();
            lifeTimerCoroutine = Invoker.DoCoroutine(lifeTime, Destroy);
        }

        private void Start()
        {
            rigidbody.AddRelativeForce(new Vector2(0, shootPower));
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            Invoker.Kill(lifeTimerCoroutine);
            Destroy();
        }

        private void Destroy()
        {
            gameObject.SetActive(false);

            Vector2 explotionPoint = transform.position;
            var items = Physics2D.OverlapCircleAll(explotionPoint, radius, layerMask);

            foreach (var item in items)
            {
                if (item.gameObject == gameObject)
                    continue;
                item.attachedRigidbody.AddExplosionForce(explosionForce, explotionPoint, radius);
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, radius);
        }
#endif
    }
}