using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Amulay.Rob
{
    public class CameraMovement : MonoBehaviour
    {
        public static Camera main { get; private set; }
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 offset;
        [SerializeField] private Vector3 bounds;
        [SerializeField] private float speed;

        private void Awake()
        {
            main = Camera.main;
        }

        private void Update()
        {
            FixMovement();
        }

        private void NewMethod()
        {
            Vector3 target = this.target.transform.position + offset;
            float sqrDistance = (main.transform.position - target).sqrMagnitude;
            main.transform.position = Vector3.MoveTowards(main.transform.position, target, sqrDistance * speed * Time.deltaTime);
        }

        private void FixMovement()
        {
            main.transform.position = target.position + offset;
        }
    }
}