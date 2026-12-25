using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Road : MonoBehaviour
{
    public Transform endPoint;

    [SerializeField] private int _RoadTypeIndex;
    public int roadTypeIndex => _RoadTypeIndex;



#if UNITY_EDITOR
    //private void OnDrawGizmos()
    //{
    //    if (!Application.isPlaying) return;

    //    var vec = new Vector3[10];
    //    vec[0] = this.transform.position;
    //    vec[9] = this.endPoint.position;

    //    Gizmos.DrawWireSphere(vec[0], .1f);

    //    for (int i = 1; i < 9; i++)
    //    {
    //        vec[i] = (vec[0] * (9 - i) + vec[9] * i) / 9f;
    //        Gizmos.color = Color.cyan;
    //        Gizmos.DrawWireSphere(vec[i], .1f);
    //        Gizmos.color = Color.magenta;

    //        float x = ((i - 4.5f) * (i - 4.5f) / 10f) - 2;
    //        if (endPoint.transform.eulerAngles.z - transform.eulerAngles.z == 90)
    //        {
    //            Gizmos.color = Color.green;
    //            x = -x;
    //        }
    //        if (endPoint.transform.eulerAngles.z - transform.eulerAngles.z == -270)
    //        {
    //            Gizmos.color = Color.blue;
    //            x = -x;
    //        }
    //        Gizmos.DrawWireSphere(vec[i] + (Vector3)Vector2.Perpendicular(vec[i - 1] - vec[i]) * x, .1f);
    //    }
    //    Gizmos.DrawWireSphere(vec[9], .1f);

    //}
#endif
}
