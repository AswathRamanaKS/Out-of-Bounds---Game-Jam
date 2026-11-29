using System.Collections;
using System.Collections.Generic;
using UnityEngine;
public class RayCastDummy : MonoBehaviour
{
    [Header("RayCast")]
    RaycastHit hit;
    [SerializeField] float radius;
    [SerializeField] float maxdistance;
    [SerializeField] float hitdistance;
    [SerializeField] float distanceThreshold;

    [SerializeField] Vector3 prevhitpoint;
    [SerializeField] Vector3 currhitpoint;
    [SerializeField] Vector3 contactpoint;

    [Header("Interpolate")]

    public float curveHeight = 2f;
    public float duration = 2f;
    public Vector3 axis = Vector3.up;
    Vector3 curvedPosition;
    public GameObject cube;
    bool interpolating = false;

    void Update()
    {
        if (Physics.SphereCast(transform.position, radius, -transform.up, out hit, maxdistance))
        {
            hitdistance = hit.distance;
            currhitpoint = hit.point;
        }
        else
        {
            contactpoint = Vector3.zero;
        }
        if (prevhitpoint != Vector3.zero)
        {
            Vector3 dummycurr = currhitpoint;
            dummycurr.y = prevhitpoint.y;
            if (Vector3.Distance(prevhitpoint, dummycurr) > distanceThreshold && !interpolating)
            {
                //ik.goalpoint = currhitpoint;
                //prevhitpoint = currhitpoint;
                interpolating = true;
                StartCoroutine(MoveAlongCurve(prevhitpoint,currhitpoint));
            }
        }
        else
        {
            print("Contact point set");
            prevhitpoint = currhitpoint;
            contactpoint = prevhitpoint;
        }
        
    }

    IEnumerator MoveAlongCurve(Vector3 startp,Vector3 stopp)
    {
        float elapsedTime = 0f;

        //print(prevhitpoint +" "+currhitpoint);
        while (elapsedTime < duration)
        {
            elapsedTime += Time.deltaTime;
            float t = Mathf.Clamp01(elapsedTime / duration);
            Vector3 linearPosition = Vector3.Lerp(startp, stopp, t);
            float curveOffset = Mathf.Sin(t * Mathf.PI) * curveHeight;
            curvedPosition = linearPosition + axis.normalized * curveOffset;
            contactpoint = curvedPosition;
            yield return null;
        }
        prevhitpoint = currhitpoint;
        contactpoint = prevhitpoint;
        interpolating = false;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position - transform.up * hitdistance, radius);
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(contactpoint, radius);
    }
}
