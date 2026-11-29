using UnityEngine;

public class AngleResolver : MonoBehaviour
{
    [Header("Necessary")]
    [SerializeField] Transform Goal;
    [SerializeField] Transform Axis;
    [SerializeField] Transform Point;
    [SerializeField] Transform RefAxis;
    [SerializeField] float Angle;
    [SerializeField] float length;
    [SerializeField] float Obvlength;
    [SerializeField] Vector2 ConstraintAngles;
    [SerializeField] Vector3 MaxRotated;
    [SerializeField] Vector3 MinRotated;
    Vector3 projpos;

    [Header("Additional")]
    [SerializeField] Transform MaxAng;
    [SerializeField] Transform MinAng;


    private void Awake()
    {
        RefAxis.position = Axis.position;
        float X = RefAxis.forward.x;
        float Y = RefAxis.forward.y;
        float Z = RefAxis.forward.z;
        float cos0 = Mathf.Cos(Mathf.Deg2Rad * ConstraintAngles[0]);
        float cos1 = Mathf.Cos(Mathf.Deg2Rad * ConstraintAngles[1]);
        float sin0 = Mathf.Sin(Mathf.Deg2Rad * ConstraintAngles[0]);
        float sin1 = Mathf.Sin(Mathf.Deg2Rad * ConstraintAngles[1]);
        MinRotated = new Vector3(Z,(X*sin0 + Y*cos0), (X * cos0 - Y * sin0));
        MaxRotated = new Vector3(Z,(X*sin1 + Y*cos1), (X * cos1 - Y * sin1));
        print((MinAng.position - Axis.position).normalized);
    }

    private void Update()
    {
        // Goal Point
        // Axis
        // RefAxis
        // ConstraintAngles
        //
        Angle = Vector3.SignedAngle(Goal.position - Axis.position, RefAxis.right,-RefAxis.forward);
        
        if (Angle > ConstraintAngles[1])
        {
            float proj = Vector3.Dot(Goal.position - Axis.position,MaxRotated);
            projpos = MaxRotated * proj + Axis.position;
            float b = Vector3.Distance(Goal.position, projpos);
            float c = Mathf.Sqrt((length * length)-(b*b));
            Point.position = projpos + ((Axis.position - projpos).normalized * c);

        }
        else if(Angle < ConstraintAngles[0])
        {
            float proj = Vector3.Dot(Goal.position - Axis.position, MinRotated);
            projpos = MinRotated * proj + Axis.position;    
            float b = Vector3.Distance(Goal.position, projpos);
            float c = Mathf.Sqrt((length * length) - (b * b));
            Point.position = projpos + ((Axis.position - projpos).normalized * c);
        }
        else
        {
            Point.position = Goal.position - (Goal.position - Axis.position).normalized * length;
        }

        Obvlength = Vector3.Distance(Goal.position, Point.position);
    }

    private void OnDrawGizmos()
    {
        if(Angle >= ConstraintAngles[0] && Angle <= ConstraintAngles[1])
        {
            Gizmos.color = Color.green;
            Gizmos.DrawLine(Axis.position, Point.position);
            Gizmos.color = Color.blue;
            Gizmos.DrawLine(Point.position, Goal.position);
        }
        else
        {
            Gizmos.color = Color.green;
            Gizmos.DrawLine(Axis.position, Point.position);
            Gizmos.color = Color.blue;
            Gizmos.DrawLine(Point.position, Goal.position);
            Gizmos.color = Color.red;
            Gizmos.DrawLine(Axis.position, Goal.position);
            Gizmos.color = Color.white;
            Gizmos.DrawLine(Goal.position, projpos);
        }

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(Axis.position, MaxAng.position);
        Gizmos.DrawLine(Axis.position, MinAng.position);
        
    }
}



/*
 Needed :
P1,P2,P3,RefAxis


Workflow : 
If angle exceeds constraint angles, then
Find the imaginary line that runs along the constraint angle(by rotating the ref axis to the max angle).
Project the line connecting axis and goal onto the constrainted line(Dot product between contrainted and this line)
Perform pythagoras theorem.
 
 */


/*
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AngleResolver : MonoBehaviour
{
    [SerializeField] GameObject p;
    [SerializeField] GameObject AU;
    [SerializeField] GameObject AL;
    [SerializeField] GameObject obj;
    [SerializeField] GameObject empty;
    [SerializeField] GameObject PlaceObj;
    [SerializeField] GameObject RefAxis;
    [SerializeField] bool fwd;
    [SerializeField] float Anglediff;
    [SerializeField] float LO;
    [SerializeField] float LP;
    [SerializeField] Vector3 vec;
    [SerializeField] Vector3 mesvec;
    [SerializeField] Vector3 refvec;
    void Start()
    {
        
    }

    void Update()
    {
        //Angle = Vector3.SignedAngle(obj.transform.position - p.transform.position, p.transform.forward,p.transform.right);
        //Anglediff = Vector3.SignedAngle(obj.transform.position - p.transform.position, Vector3.forward,Vector3.right);
        empty.transform.position =  vecrotator(45, p.transform.position, obj.transform.position);
        if (fwd)
        {
            PlaceObj.transform.position = p.transform.position+ (empty.transform.position - p.transform.position).normalized *6 ;  
        }
        else
        {
            PlaceObj.transform.position = empty.transform.position - (empty.transform.position - p.transform.position).normalized * 6;
        }
        LO = Vector3.Distance(p.transform.position, PlaceObj.transform.position);
        LP = Vector3.Distance(empty.transform.position, PlaceObj.transform.position);
    }

    Vector3 vecrotator(float maxangle, Vector3 p1, Vector3 p2)
    {
        Vector3 p2Offset = p2 - p1;
        Anglediff = Vector3.SignedAngle(p2Offset, RefAxis.transform.forward, RefAxis.transform.right);
        if (Anglediff > maxangle)
        {
            Anglediff = Anglediff - maxangle;
            Quaternion rotation = Quaternion.AngleAxis(Anglediff, RefAxis.transform.right);
            Vector3 rotatedOffset = p1 + (rotation * p2Offset);
            return rotatedOffset;
        }
        else if (Anglediff < 0)
        {
            //  Anglediff = -1 * Anglediff;
            Quaternion rotation = Quaternion.AngleAxis(Anglediff, RefAxis.transform.right);
            Vector3 rotatedOffset = p1 + (rotation * p2Offset);
            return rotatedOffset;
        }
        else
        {
            return p2;
        }
    }
    private void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawLine(p.transform.position, AU.transform.position);
        Gizmos.DrawLine(p.transform.position, AL.transform.position);
        Gizmos.color = Color.green;
        Gizmos.DrawLine(p.transform.position, obj.transform.position);
        Gizmos.color = Color.blue;
        Gizmos.DrawLine(p.transform.position, empty.transform.position);
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(p.transform.position, p.transform.position+ mesvec);
        Gizmos.DrawLine(p.transform.position, p.transform.position+  refvec);
        //Gizmos.DrawCube(p.transform.position + mesvec, new Vector3(0.5f,1,6));
        //Gizmos.DrawCube(p.transform.position+ refvec, new Vector3(6, 1, 0.5f));
    }
}
*/