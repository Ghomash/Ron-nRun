using System.Collections;
using System.Collections.Generic;
using UnityEngine;
public class Police : MonoBehaviour
{
    [SerializeField] private new Rigidbody2D rigidbody;
    [SerializeField] private SpriteRenderer carSpriteRenderer, flashLightSpriteRenderer;
    [SerializeField] private ParticleSystemRenderer smokeParticle;
    [SerializeField] private float movemetAcceleration = 2500;
    [SerializeField] private float movementMaxSpeed = 7;

    private int followPointIndex = -1;
    private Vector2 followPoint = Vector2.zero;
    private Vector2Int cc = Vector2Int.left;

    private Vector2 offset; //test
    private void Start()
    {
        offset = new Vector2(Random.Range(-1f, 1f), 0);
        RoadCreator.instance.GetNearestPoint(transform.position, ref cc);
        RoadCreator.instance.GetNearestPoint(transform.position, ref cc);
        RoadCreator.instance.GetNearestPoint(transform.position, ref cc);
        RoadCreator.instance.GetNearestPoint(transform.position, ref cc);
        RoadCreator.instance.GetNearestPoint(transform.position, ref cc);
        RoadCreator.instance.GetNearestPoint(transform.position, ref cc);
    }

    private void FixedUpdate()
    {
        followPoint = Car.instance.GetNearestPoint(transform.position, ref followPointIndex);
        rigidbody.AddForce((followPoint - (Vector2)transform.position).normalized * movemetAcceleration * Time.fixedDeltaTime);
        rigidbody.linearVelocity = Vector2.ClampMagnitude(rigidbody.linearVelocity, movementMaxSpeed);
        return;

        //followPoint = RoadCreator.instance.GetNearestPoint(transform.position, ref cc);
        followPoint += offset;

        //because is too far from rob car
        //if (followPointIndex < -1)
        //    Destroy(gameObject);

        if (Vector2.Distance(Car.instance.transform.position, transform.position) <4f)
        {
            //followPoint = Car.instance.transform.position;
            followPoint = Car.instance.GetNearestPoint(transform.position, ref followPointIndex);

            rigidbody.AddForce((followPoint - (Vector2)transform.position).normalized * movemetAcceleration * Time.fixedDeltaTime);
            rigidbody.linearVelocity = Vector2.ClampMagnitude(rigidbody.linearVelocity, movementMaxSpeed);
        }
        else
        {
            followPoint += offset;
            Vector2 dirc = followPoint - (Vector2)transform.position;
            float f = Mathf.Atan2(-dirc.x, dirc.y) * Mathf.Rad2Deg;
            transform.eulerAngles = new Vector3(0, 0, Mathf.MoveTowardsAngle(transform.eulerAngles.z, f, 300f * Time.deltaTime ));
            rigidbody.linearVelocity = transform.up*movementMaxSpeed;
        }
        //rigidbody.AddExplosionForce(-followForce, followPoint, 100);
    }
    private void OnTriggerExit2D(Collider2D other)
    {
        //defult = 0;
        //NegativeFloor = 8;
        if (other.CompareTag("SteepRoad"))
        {
            if (this.gameObject.layer == 0)
            {
                this.gameObject.layer = 8;

                smokeParticle.sortingOrder -= 10;
                carSpriteRenderer.sortingOrder -= 10;
                flashLightSpriteRenderer.sortingOrder -= 10;

            }
            else if (this.gameObject.layer == 8)
            {
                this.gameObject.layer = 0;

                smokeParticle.sortingOrder += 10;
                carSpriteRenderer.sortingOrder += 10;
                flashLightSpriteRenderer.sortingOrder += 10;

            }
        }
    }
    
    private void OnDestroy()
    {
        PoliceCenter.instance.I_AM_DEAD(this);
    }
#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (GameManager.instance == null) return;
        
        Gizmos.color = Color.blue;
        Gizmos.DrawLine(transform.position,followPoint);
        Gizmos.DrawWireSphere(transform.position, 4f);
    }

#endif

}
