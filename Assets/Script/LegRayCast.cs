using System.Collections;
using UnityEngine;

public class LegRayCast : MonoBehaviour
{
    [Header("RayCast")]
    RaycastHit hit;
    [SerializeField] float radius;
    [SerializeField] float maxdistance;
    [SerializeField] float hitdistance;
    [SerializeField] float distanceThreshold;
    [SerializeField] FabrikTrial2 ik;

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
        if(Physics.SphereCast(transform.position,radius,transform.right,out hit, maxdistance))
        {
            hitdistance = hit.distance;
            currhitpoint = hit.point;
        }
        else
        {
            contactpoint = Vector3.zero;
        }
        if(prevhitpoint != Vector3.zero)
        {
            Vector3 dummycurr = currhitpoint;
            dummycurr.y = prevhitpoint.y;
            if (Vector3.Distance(prevhitpoint, dummycurr) > distanceThreshold && !interpolating)
            {
                interpolating = true;
                StartCoroutine(MoveAlongCurve());
            }
        }
        else
        {
            contactpoint = currhitpoint;
            prevhitpoint = currhitpoint;
        }

        ik.goalpoint = contactpoint;
    }

    IEnumerator MoveAlongCurve()
    {
        float elapsedTime = 0f;

        while (elapsedTime < duration)
        {
            elapsedTime += Time.deltaTime;
            float t = Mathf.Clamp01(elapsedTime / duration);
            Vector3 linearPosition = Vector3.Lerp(prevhitpoint,currhitpoint, t);
            float curveOffset = Mathf.Sin(t * Mathf.PI) * curveHeight;
            curvedPosition = linearPosition + axis.normalized * curveOffset;
            contactpoint = curvedPosition;
            yield return null;
        }
        contactpoint = currhitpoint;
        prevhitpoint = currhitpoint;
        interpolating = false;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        //Gizmos.DrawWireSphere(transform.position - transform.up * maxdistance, radius);
        Gizmos.DrawWireSphere(transform.position + transform.right *hitdistance  , radius);
        Gizmos.color = Color.green;
        //Gizmos.DrawWireSphere(transform.position - transform.up * maxdistance, radius);
        Gizmos.DrawWireSphere(contactpoint, radius);
    }
}


/*
 using System.Collections;
using UnityEngine;

public class LegRayCast : MonoBehaviour
{
    [Header("RayCast")]
    RaycastHit hit;
    [SerializeField] float radius;
    [SerializeField] float maxdistance;
    [SerializeField] float hitdistance;
    [SerializeField] float distanceThreshold;
    [SerializeField] FabrikTrial2 ik;

    [SerializeField] Vector3 prevhitpoint;
    [SerializeField] Vector3 currhitpoint;

    [Header("Interpolate")]

    public float curveHeight = 2f; 
    public float duration = 2f; 
    public Vector3 axis = Vector3.up;

    void Update()
    {
        if(Physics.SphereCast(transform.position,radius,transform.right,out hit, maxdistance))
        {
            hitdistance = hit.distance;
            currhitpoint = hit.point;
        }
        else
        {
            ik.goalpoint = Vector3.zero;
        }
        if(prevhitpoint != Vector3.zero)
        {
            Vector3 dummycurr = currhitpoint;
            dummycurr.y = prevhitpoint.y;
            if (Vector3.Distance(prevhitpoint, dummycurr) > distanceThreshold)
            {
                //ik.goalpoint = currhitpoint;
                //prevhitpoint = currhitpoint;
                MoveAlongCurve();
            }
        }
        else
        {
            ik.goalpoint = currhitpoint;
            prevhitpoint = currhitpoint;
        }        
    }

    void MoveAlongCurve()
    {
        float elapsedTime = 0f;

        while (elapsedTime < duration)
        {
            elapsedTime += Time.deltaTime;
            float t = Mathf.Clamp01(elapsedTime / duration);
            Vector3 linearPosition = Vector3.Lerp(prevhitpoint,currhitpoint, t);
            float curveOffset = Mathf.Sin(t * Mathf.PI) * curveHeight;
            Vector3 curvedPosition = linearPosition + axis.normalized * curveOffset;
            ik.goalpoint = curvedPosition;
        }
        ik.goalpoint = currhitpoint;
        prevhitpoint = currhitpoint;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        //Gizmos.DrawWireSphere(transform.position - transform.up * maxdistance, radius);
        Gizmos.DrawWireSphere(transform.position + transform.right *hitdistance  , radius);
    }
}

 
 */