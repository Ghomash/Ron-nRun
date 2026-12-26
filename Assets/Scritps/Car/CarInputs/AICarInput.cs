using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Amulay.Rob
{
    [RequireComponent(typeof(CarController))]
    public class AICarInput : BaseCarInput
    {
        private new Rigidbody2D rigidbody;
        [SerializeField] private Amulay.Utility.PathCreator path;
        [Header("AI Factors")]
        [SerializeField, Range(1, 90)] private float angleToSteerRato = 45;
        [SerializeField] private int targetIndexMinOffset = 2;
        [SerializeField] private int targetIndexMaxOffset = 10;
        [SerializeField, Range(0, 3)] private float addToTargetIndexPerVelocityRato = .1f;
        [SerializeField, Range(0, 3)] private float addToTargetIndexPerVelocityRatoSecondPoint = .1f;
        private Vector2[] points;
        private int targetPointIndex;
        private Vector2 lastPosition;
        private int t_targetOffsetRange;


        private void Awake()
        {
            Init();
        }

        private void Init()
        {
            t_targetOffsetRange = targetIndexMaxOffset - targetIndexMinOffset;
            rigidbody = GetComponent<Rigidbody2D>();
            points = path.path.CalculateEvenlySpacedPoints(2, 1);
            targetPointIndex = FindNearestPonitIndexInArray(transform.position, points);
            lastPosition = transform.position;
        }

        private void Update()
        {
            InputUpdate();
        }

        protected void InputUpdate()
        {
            Vector2 position = transform.position;
            float deltaTime = Time.deltaTime;
            float velocity = rigidbody.linearVelocity.magnitude;
            int nearestPointIndex = FindNearestPonitIndexInArray(position, points);

            ///calculate first point
            int addToTargetIndexPerVelocity = (int)(t_targetOffsetRange * Mathf.Clamp01(velocity * addToTargetIndexPerVelocityRato));
            int targetIndex1 = (
                    nearestPointIndex +
                    targetIndexMinOffset +
                    addToTargetIndexPerVelocity
                ) % points.Length;
            var firstPoint = points[targetIndex1];

            ///calculate secoundPoint
            int addToTargetIndexPerVelocitySecondPoint = (int)(t_targetOffsetRange * Mathf.Clamp01(velocity * addToTargetIndexPerVelocityRatoSecondPoint));
            int targetIndex2 = (
                    nearestPointIndex +
                    targetIndexMinOffset +
                    addToTargetIndexPerVelocitySecondPoint
                ) % points.Length;
            var secondPoint = points[targetIndex2];

            var targetPoint = (firstPoint + secondPoint) / 2f;
            var angle = Vector2.SignedAngle(transform.up, targetPoint - (Vector2)position);

            gas = 1f;
            steer = -angle / angleToSteerRato;
            lastPosition = position;

#if UNITY_EDITOR
            if (drawGizmos)
            {
                Debug.DrawLine(position, targetPoint);
                Debug.DrawLine(position, firstPoint);
                Debug.DrawLine(position, secondPoint);
                Debug.DrawLine(firstPoint, secondPoint);
            }
#endif
        }

        //TODO: Fix Performance
        private int FindNearestPonitIndexInArray(Vector2 currentPosition, Vector2[] points)
        {
            int nearestPointIndex = 0;
            float nearestPointDistanceP2 = float.PositiveInfinity;
            for (int i = 0; i < points.Length; i++)
            {
                float dis = (currentPosition - points[i]).sqrMagnitude;
                if (dis < nearestPointDistanceP2)
                {
                    nearestPointDistanceP2 = dis;
                    nearestPointIndex = i;
                }
            }
            return nearestPointIndex;
        }

#if UNITY_EDITOR
        //TODO: RemoveThis
        [SerializeField] private bool drawGizmos = false;
        private void OnDrawGizmos()
        {
            if (Application.isPlaying == false || !drawGizmos)
                return;
            Gizmos.color = Color.red;
            Gizmos.DrawSphere(points[FindNearestPonitIndexInArray(transform.position, points)], .5f);
            Gizmos.DrawSphere(points[(FindNearestPonitIndexInArray(transform.position, points) + targetIndexMinOffset) % points.Length], .5f);
            Gizmos.DrawSphere(points[(FindNearestPonitIndexInArray(transform.position, points) + targetIndexMaxOffset) % points.Length], .5f);

            int targetIndex = (
                  FindNearestPonitIndexInArray(transform.position, points) +
                  targetIndexMinOffset +
                  (int)(t_targetOffsetRange * Mathf.Clamp01(rigidbody.linearVelocity.magnitude * addToTargetIndexPerVelocityRato))
              ) % points.Length;

            int targetIndex2 = (
                            FindNearestPonitIndexInArray(transform.position, points) +
                            targetIndexMinOffset +
                            (int)(t_targetOffsetRange * Mathf.Clamp01(rigidbody.linearVelocity.magnitude * addToTargetIndexPerVelocityRatoSecondPoint))
                        ) % points.Length;

            Gizmos.color = Color.blue;
            Gizmos.DrawSphere(points[targetIndex], .5f);
            Gizmos.DrawSphere(points[targetIndex2], .5f);
        }


        private void OnValidate()
        {
            targetIndexMinOffset = Mathf.Min(targetIndexMinOffset, targetIndexMaxOffset);
            t_targetOffsetRange = targetIndexMaxOffset - targetIndexMinOffset;
        }
#endif

    }
}