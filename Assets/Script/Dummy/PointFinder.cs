using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PointFinder : MonoBehaviour
{
    public bool stop;
    public float Dist;
    public GameObject p1;
    public GameObject p2;
    public GameObject p3;
    public GameObject mover;

    private void Start()
    {
        mover.transform.position = p1.transform.position;
    }

    void Update()
    {
        if (!stop)
        {
            mover.transform.position += p1.transform.forward * Time.deltaTime;
            if(Vector3.Distance(p3.transform.position,mover.transform.position) == 6)
            {
                stop = true;
                p2.transform.position = mover.transform.position;
            }
        }
        Dist = Vector3.Distance(p3.transform.position, p2.transform.position);
        print(Vector3.Distance(p3.transform.position, mover.transform.position));
    }

    Vector3 pythgo(Vector3 refax , Vector3 origin)
    {   


    

        return Vector3.zero;
    }
}



/*

Vector3 forward = p1.transform.forward; //refAxis.transform.forward
Vector3 p1ToP3 = p3.transform.position - refAxis.transform.position;

// Project p1ToP3 onto the forward vector to find the closest point on the forward vector to p3
float projection = Vector3.Dot(p1ToP3, forward);

// Use the Pythagorean theorem to find the distance along the forward vector
float distanceSquared = 6 * 6 - Vector3.Dot(p1ToP3, p1ToP3) + projection * projection;
if (distanceSquared < 0)
{
    Debug.LogError("No solution exists: The forward vector does not intersect a sphere of radius 6 around p3.");
    return;
}

float distanceAlongForward = projection - Mathf.Sqrt(distanceSquared);

// Calculate the target position
Vector3 targetPosition = refAxis.transform.position  + forward * distanceAlongForward;

// Set the position of p2 to the calculated target position
p2.transform.position = targetPosition;

*/