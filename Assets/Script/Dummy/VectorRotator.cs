using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class VectorRotator : MonoBehaviour
{
    [SerializeField] GameObject p1; // Origin point
    [SerializeField] GameObject p2; // Point to rotate
    [SerializeField] GameObject p3; // Resultant rotated point
    [SerializeField] GameObject pD; // Resultant rotated point
    [SerializeField] Vector3 rotationAxis; // Rotation axis in 3D
    [SerializeField] float angle; // Angle in degrees
    [SerializeField] float distance; // Angle in degrees

    void Start()
    {
        float projdis = Vector3.Dot(p3.transform.position-p1.transform.position,p1.transform.forward);
        Vector3 projpos = p1.transform.forward * projdis + p1.transform.position;
        float b = Vector3.Distance(projpos, p3.transform.position);
        float c = Mathf.Sqrt((6*6) - (b*b));
        p2.transform.position = projpos + ((p1.transform.position - projpos).normalized * c);
        print(Vector3.Distance(p3.transform.position, p2.transform.position));



        /*
         float dummy = Vector3.Dot(p3.transform.position-p1.transform.position,p1.transform.forward);
        pD.transform.position = p1.transform.forward * dummy + p1.transform.position;
        float b = Vector3.Distance(pD.transform.position, p3.transform.position);
        float c = Mathf.Sqrt((6*6) - (b*b));
        p2.transform.position = pD.transform.position + ((p1.transform.position - pD.transform.position).normalized * c);
        distance = Vector3.Distance(p3.transform.position, p2.transform.position);
         
         */


    }

    private void OnDrawGizmos()
    {
        // Draw the lines between the points
        Gizmos.color = Color.red;
        Gizmos.DrawLine(p1.transform.position, p2.transform.position);

        Gizmos.color = Color.green;
        Gizmos.DrawLine(p1.transform.position, p3.transform.position);
    }
}

// 3D
/*
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class VectorRotator : MonoBehaviour
{
    [SerializeField] GameObject p1; // Origin point
    [SerializeField] GameObject p2; // Point to rotate
    [SerializeField] GameObject p3; // Resultant rotated point
    [SerializeField] Vector3 rotationAxis; // Rotation axis in 3D
    [SerializeField] float angle; // Angle in degrees

    void Start()
    {
        // Calculate the offset of p2 relative to p1
        Vector3 p2Offset = p2.transform.position - p1.transform.position;

        // Create a quaternion representing the rotation
        Quaternion rotation = Quaternion.AngleAxis(angle, p1.transform.right);

        // Rotate the vector using the quaternion
        Vector3 rotatedOffset = rotation * p2Offset;

        // Set p3's position to the rotated point
        p3.transform.position = p1.transform.position + rotatedOffset;
    }

    private void OnDrawGizmos()
    {
        // Draw the lines between the points
        Gizmos.color = Color.red;
        Gizmos.DrawLine(p1.transform.position, p2.transform.position);

        Gizmos.color = Color.green;
        Gizmos.DrawLine(p1.transform.position, p3.transform.position);
    }
}


*/
/*
//Clean
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class VectorRotator : MonoBehaviour
{
    [SerializeField] GameObject p1;
    [SerializeField] GameObject p2;
    [SerializeField] GameObject p3;
    [SerializeField] float angle;

    void Start()
    {
        float radang = angle * Mathf.Deg2Rad;
        Vector3 p2Offset = p2.transform.position - p1.transform.position; 
        float z = p2Offset.z * Mathf.Cos(radang) - p2Offset.y * Mathf.Sin(radang);
        float y = p2Offset.z * Mathf.Sin(radang) + p2Offset.y * Mathf.Cos(radang);
        p3.transform.position = new Vector3(p2.transform.position.x, p1.transform.position.y + y, p1.transform.position.z + z);
    }
    private void OnDrawGizmos()
    {
        // Draw the lines between the points
        Gizmos.color = Color.red;
        Gizmos.DrawLine(p1.transform.position, p2.transform.position);

        Gizmos.color = Color.green;
        Gizmos.DrawLine(p1.transform.position, p3.transform.position);
    }
}
*/

/*
 * 
 * Unclean
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class VectorRotator : MonoBehaviour
{
    [SerializeField] GameObject p1;
    [SerializeField] GameObject p2;
    [SerializeField] GameObject p3;
    [SerializeField] float angle;
    [SerializeField] float Anglep2;
    [SerializeField] float Anglep3W1;
    [SerializeField] float Anglep3W2;
    [SerializeField] float Len12;
    [SerializeField] float Len13;

    void Start()
    {
        // Convert angle to radians
        float radang = angle * Mathf.Deg2Rad;
        Vector3 p2Offset = p2.transform.position - p1.transform.position;  // Get the offset from p1
        float z = p2Offset.z * Mathf.Cos(radang) - p2Offset.y * Mathf.Sin(radang);
        float y = p2Offset.z * Mathf.Sin(radang) + p2Offset.y * Mathf.Cos(radang);

        // Apply the new position to p3 (keeping the same distance from p1 as p2)
        p3.transform.position = new Vector3(p2.transform.position.x, p1.transform.position.y + y,p1.transform.position.z + z);

        // Calculate the angles between the vectors
        Anglep2 = Vector3.Angle(p1.transform.forward, (p2.transform.position - p1.transform.position));
        Anglep3W1 = Vector3.Angle(p1.transform.forward, (p3.transform.position - p1.transform.position));
        Anglep3W2 = Vector3.Angle((p2.transform.position - p1.transform.position), (p3.transform.position - p1.transform.position));

        // Calculate the distances between points
        Len12 = Vector3.Distance(p2.transform.position, p1.transform.position);
        Len13 = Vector3.Distance(p3.transform.position, p1.transform.position);
    }

    private void OnDrawGizmos()
    {
        // Draw the lines between the points
        Gizmos.color = Color.red;
        Gizmos.DrawLine(p1.transform.position, p2.transform.position);

        Gizmos.color = Color.green;
        Gizmos.DrawLine(p1.transform.position, p3.transform.position);
    }
}

*/

/*

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class VectorRotator : MonoBehaviour
{
    [SerializeField] GameObject p1;
    [SerializeField] GameObject p2;
    [SerializeField] GameObject p3;
    [SerializeField] float angle;
    [SerializeField] float Anglep2;
    [SerializeField] float Anglep3W1;
    [SerializeField] float Anglep3W2;
    [SerializeField] float Len12;
    [SerializeField] float Len13;


    void Start()
    {
        float radang = angle * Mathf.Deg2Rad;
        Vector3 offset = p2.transform.position = p1.transform.position;
        float zd = (offset.z * Mathf.Cos(radang)) - (offset.y * Mathf.Sin(radang));
        float yd = (offset.z * Mathf.Sin(radang)) + (offset.y * Mathf.Cos(radang));
        p3.transform.position = new Vector3(p3.transform.position.x, yd,zd );

        Anglep2 = Vector3.Angle(p1.transform.forward, (p2.transform.position - p1.transform.position));
        Anglep3W1 = Vector3.Angle(p1.transform.forward, (p3.transform.position - p1.transform.position));
        Anglep3W2 = Vector3.Angle((p2.transform.position - p1.transform.position), (p3.transform.position - p1.transform.position));
        Len12 = Vector3.Distance(p2.transform.position, p1.transform.position);
        Len13 = Vector3.Distance(p3.transform.position, p1.transform.position);
    }


    private void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawLine(p1.transform.position, p2.transform.position);
        Gizmos.color = Color.green;
        Gizmos.DrawLine(p1.transform.position, p3.transform.position);
    }
}

// x = xcos(theta) - ysin(theta)
// y = xsin(theta) + ysin(theta)

*/
