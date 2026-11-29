// Brute Force
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FabrikTrial2 : MonoBehaviour
{
    [SerializeField] float[] length;
    [SerializeField] float[] Obtainedlength;
    [SerializeField] GameObject[] Points;
    [SerializeField] GameObject[] AnglePoints; //ShldDelete ? 
    [SerializeField] Vector3[] PointsPos;

    [SerializeField] int iterations;
    [SerializeField] int itercounts;
    [SerializeField] float Tolerance;
    [SerializeField] float DistFG;

    [SerializeField] GameObject startpoint;
    [SerializeField] public Vector3 goalpoint;
    [SerializeField] public GameObject GoalObject;
    [SerializeField] public GameObject RefAxis;

    [SerializeField] float dummyangle;
    [SerializeField] float[] CurrAngles;
    [SerializeField] float[] ConstraintAngle;
    [SerializeField] float[] ObtainedAngle;
    [SerializeField] Vector3[] InitialPoints;
    [SerializeField] Vector3[] dash;
    [SerializeField] Vector3[] ddash;


    [Header("Obj Tracking")]
    [SerializeField] float interval;
    [SerializeField] float counter;
    [SerializeField] Vector3 laststartpos;
    [SerializeField] Vector3 lastendpos;

    [Header("AngleMarks")]
    [SerializeField] GameObject P0;
    [SerializeField] GameObject P1;
    [SerializeField] GameObject P2;
    [SerializeField] GameObject P3;
    [SerializeField] GameObject AU0;
    [SerializeField] GameObject AL0;
    [SerializeField] GameObject AU1;
    [SerializeField] GameObject AL1;
    [SerializeField] GameObject AU2;
    [SerializeField] GameObject AL2;
    [SerializeField] GameObject AU3;
    [SerializeField] GameObject AL3;

    private void Awake()
    {
        //goalpoint = GoalObject.transform.position;
        //laststartpos = startpoint.transform.position;
       // lastendpos = goalpoint;
        for (int i = 0; i < Points.Length; i++)
        {
            PointsPos[i] = Points[i].transform.position;
        }
        for (int i = 0; i < length.Length; i++)
        {
            length[i] = Vector3.Distance(PointsPos[i], PointsPos[i + 1]);
        }
    }

    private void Start()
    {
        itercounts = 0;
        if (goalpoint != Vector3.zero)
        {
            //performik();
        }
        DistFG = Vector3.Distance(goalpoint, ddash[3]);
        // NOTE TO TMR ME, WHILE ROTATING(OR MOVING A POINT), ROTATE ITS CHILDRENS 
        // SUBTRACT THE PREVIOUS JOINT'S ANGLE FROM THE ANGLE CALCULATED IN THE VECTOR ROTATOR
        // NOW THE PROBLEM IS, HOW TO CALCULATE EACH ANGLE OF THE JOINT WITHOUT USING THOSE GAME OBJECTS ?
        //  0.0005996823   0.3027797   8.647675

        //---------------------------------------------------------------

        /*
        for (int j = 0; j < Points.Length; j++)
        {
            InitialPoints[j] = Points[j].transform.position;
        }
        dash[3] = goalpoint;
        RefAxis.transform.position = InitialPoints[2];
        (dummyangle, dash[3]) = fwdvecrotator(ConstraintAngle[2], InitialPoints[2], dash[3], CurrAngles[1]);
        Points[3].transform.position = dash[3];

        dash[2] = dash[3] - (dash[3] - InitialPoints[2]).normalized * length[2];
        RefAxis.transform.position = InitialPoints[1];
        Points[2].transform.position = dash[2];
        //float closdist = Vector3.Cross((dash[3] - RefAxis.transform.position), RefAxis.transform.forward).magnitude)/RefAxis.transform.forward.magnitude;
        //Vector3 closestpt = RefAxis.transform.position + (Vector3.Dot((dash[3] - RefAxis.transform.position), RefAxis.transform.forward)/Mathf.Pow(RefAxis.transform.forward.magnitude,2)) * RefAxis.transform.forward;


        
        dash[1] = dash[2] - (dash[2] - InitialPoints[1]).normalized * length[1];
        RefAxis.transform.position = InitialPoints[0];
        (dummyangle, dash[1]) = backvecrotator(ConstraintAngle[0], InitialPoints[0], dash[1],dash[2], 0);
        Points[1].transform.position = dash[1];
        dash[0] = dash[1] - (dash[1] - InitialPoints[0]).normalized * length[0];
        Points[0].transform.position = dash[0];
        

        RefAxis.transform.position = InitialPoints[0];
        CurrAngles[0] = Vector3.SignedAngle(dash[1]-dash[0],RefAxis.transform.forward, RefAxis.transform.right);
        RefAxis.transform.position = InitialPoints[1];
        CurrAngles[1] = Vector3.SignedAngle(dash[2]-dash[1],RefAxis.transform.forward, RefAxis.transform.right) - CurrAngles[0];
        RefAxis.transform.position = InitialPoints[2];
        CurrAngles[2] = Vector3.SignedAngle(dash[3]-dash[2],RefAxis.transform.forward, RefAxis.transform.right) - CurrAngles[1];
        

        //---------------------------------------------------------------
        
        ddash[0] = InitialPoints[0];
        Points[0].transform.position = ddash[0];
        RefAxis.transform.position = ddash[0];
        ddash[1] = ddash[0] - ((ddash[0] - dash[1]).normalized * length[0]);
        RefAxis.transform.position = ddash[0];
        (dummyangle, ddash[1]) = fwdvecrotator(ConstraintAngle[0], ddash[0], ddash[1],0);
        Points[1].transform.position = ddash[1];        

        ddash[2] = ddash[1] - ((ddash[1] - dash[2]).normalized * length[1]);
        RefAxis.transform.position = ddash[1];
        (dummyangle, ddash[2]) = fwdvecrotator(ConstraintAngle[1], ddash[1], ddash[2],CurrAngles[0]);
        Points[2].transform.position = ddash[2];
                                                                                                        
        ddash[3] = ddash[2] - ((ddash[2] - dash[3]).normalized * length[2]);
        RefAxis.transform.position = ddash[2];
        (dummyangle, ddash[3]) = fwdvecrotator(ConstraintAngle[2], ddash[2], ddash[3],CurrAngles[1]);
        Points[3].transform.position = ddash[3];

        RefAxis.transform.position = InitialPoints[0];
        CurrAngles[0] = Vector3.SignedAngle(ddash[1] - ddash[0], RefAxis.transform.forward, RefAxis.transform.right);
        //Points[0].transform.Rotate(0, 0, CurrAngles[0], Space.Self);
        RefAxis.transform.position = InitialPoints[1];
        CurrAngles[1] = Vector3.SignedAngle(ddash[2] - ddash[1], RefAxis.transform.forward, RefAxis.transform.right) - CurrAngles[0];
        //Points[1].transform.Rotate(0, 0, CurrAngles[1], Space.Self);
        RefAxis.transform.position = InitialPoints[2];
        CurrAngles[2] = Vector3.SignedAngle(ddash[3] - ddash[2], RefAxis.transform.forward, RefAxis.transform.right) - CurrAngles[1];
        //Points[2].transform.Rotate(0, 0, CurrAngles[2], Space.Self);



        //---------------------------------------------------------------

        print("2nd Iter");

        for (int j = 0; j < Points.Length; j++)
        {
            InitialPoints[j] = Points[j].transform.position;
        }
        dash[3] = goalpoint;
        RefAxis.transform.position = InitialPoints[2];
        (dummyangle, dash[3]) = fwdvecrotator(ConstraintAngle[2], InitialPoints[2], dash[3], CurrAngles[2]);
        Points[3].transform.position = dash[3];

        

        dash[2] = dash[3] - (dash[3] - InitialPoints[2]).normalized * length[2];
        RefAxis.transform.position = InitialPoints[1];
        (dummyangle, dash[2]) = backvecrotator(ConstraintAngle[1], InitialPoints[1], dash[2], dash[3], CurrAngles[1]);
        Points[2].transform.position = dash[2];


        dash[1] = dash[2] - (dash[2] - InitialPoints[1]).normalized * length[1];
        RefAxis.transform.position = InitialPoints[0];
        (dummyangle, dash[1]) = backvecrotator(ConstraintAngle[0], InitialPoints[0], dash[1], dash[2], 0);
        Points[1].transform.position = dash[1];
        dash[0] = dash[1] - (dash[1] - InitialPoints[0]).normalized * length[0];
        Points[0].transform.position = dash[0];


        RefAxis.transform.position = InitialPoints[0];
        CurrAngles[0] = Vector3.SignedAngle(dash[1] - dash[0], RefAxis.transform.forward, RefAxis.transform.right);
        RefAxis.transform.position = InitialPoints[1];
        CurrAngles[1] = Vector3.SignedAngle(dash[2] - dash[1], RefAxis.transform.forward, RefAxis.transform.right) - CurrAngles[0];
        RefAxis.transform.position = InitialPoints[2];
        CurrAngles[2] = Vector3.SignedAngle(dash[3] - dash[2], RefAxis.transform.forward, RefAxis.transform.right) - CurrAngles[1];


        //---------------------------------------------------------------
            
        ddash[0] = InitialPoints[0];
        Points[0].transform.position = ddash[0];
        RefAxis.transform.position = ddash[0];
        ddash[1] = ddash[0] - ((ddash[0] - dash[1]).normalized * length[0]);
        RefAxis.transform.position = ddash[0];
        (dummyangle, ddash[1]) = fwdvecrotator(ConstraintAngle[0], ddash[0], ddash[1], 0);
        Points[1].transform.position = ddash[1];

        ddash[2] = ddash[1] - ((ddash[1] - dash[2]).normalized * length[1]);
        RefAxis.transform.position = ddash[1];
        (dummyangle, ddash[2]) = fwdvecrotator(ConstraintAngle[1], ddash[1], ddash[2], CurrAngles[0]);
        Points[2].transform.position = ddash[2];

        ddash[3] = ddash[2] - ((ddash[2] - dash[3]).normalized * length[2]);
        RefAxis.transform.position = ddash[2];
        (dummyangle, ddash[3]) = fwdvecrotator(ConstraintAngle[2], ddash[2], ddash[3], CurrAngles[1]);
        Points[3].transform.position = ddash[3];

        RefAxis.transform.position = InitialPoints[0];
        CurrAngles[0] = Vector3.SignedAngle(ddash[1] - ddash[0], RefAxis.transform.forward, RefAxis.transform.right);
        Points[0].transform.Rotate(0, 0, CurrAngles[0], Space.Self);
        RefAxis.transform.position = InitialPoints[1];
        CurrAngles[1] = Vector3.SignedAngle(ddash[2] - ddash[1], RefAxis.transform.forward, RefAxis.transform.right) - CurrAngles[0];
        Points[1].transform.Rotate(0, 0, CurrAngles[1], Space.Self);
        RefAxis.transform.position = InitialPoints[2];
        CurrAngles[2] = Vector3.SignedAngle(ddash[3] - ddash[2], RefAxis.transform.forward, RefAxis.transform.right) - CurrAngles[1];
        Points[2].transform.Rotate(0, 0, CurrAngles[2], Space.Self);
        
        */



        /*
        for (int n = 0; n < 10; n++)
        {
            print(n);
            print(DistFG > 1.0f);            
            if (DistFG > 1.0f)
            {
                print("Entered");
                // Added New
                for (int j = 0; j < Points.Length; j++)
                {
                    InitialPoints[j] = Points[j].transform.position;
                }
                dash[3] = goalpoint;
                RefAxis.transform.position = InitialPoints[2];
                dash[3] = vecrotator(ConstraintAngle[2], InitialPoints[2], dash[3]);
                Points[3].transform.position = dash[3];

                dash[2] = dash[3] - (dash[3] - InitialPoints[2]).normalized * length[2];
                RefAxis.transform.position = InitialPoints[1];
                dash[2] = vecrotator(ConstraintAngle[1], InitialPoints[1], dash[2]);
                Points[2].transform.position = dash[2];

                dash[1] = dash[2] - (dash[2] - InitialPoints[1]).normalized * length[1];
                RefAxis.transform.position = InitialPoints[0];
                dash[1] = vecrotator(ConstraintAngle[0], InitialPoints[0], dash[1]);
                Points[1].transform.position = dash[1];
                dash[0] = dash[1] - (dash[1] - InitialPoints[0]).normalized * length[0];
                Points[0].transform.position = dash[0];

                //---------------------------------------------------------------

                ddash[0] = InitialPoints[0];
                Points[0].transform.position = ddash[0];
                RefAxis.transform.position = ddash[0];
                ddash[1] = ddash[0] - ((ddash[0] - dash[1]).normalized * length[0]);
                RefAxis.transform.position = ddash[0];
                ddash[1] = vecrotator(ConstraintAngle[0], ddash[0], ddash[1]);
                Points[1].transform.position = ddash[1];

                ddash[2] = ddash[1] - ((ddash[1] - dash[2]).normalized * length[1]);
                RefAxis.transform.position = ddash[1];
                ddash[2] = vecrotator(ConstraintAngle[1], ddash[1], ddash[2]);
                Points[2].transform.position = ddash[2];

                ddash[3] = ddash[2] - ((ddash[2] - dash[3]).normalized * length[2]);
                RefAxis.transform.position = ddash[2];
                ddash[3] = vecrotator(ConstraintAngle[2], ddash[2], ddash[3]);
                Points[3].transform.position = ddash[3];
            }
            DistFG = Vector3.Distance(goalpoint, ddash[3]);
        }

        */


    }
    /*
    void performik()
    {
        for (int j = 0; j < Points.Length; j++)
        {
            InitialPoints[j] = Points[j].transform.position;
        }
        itercounts++;

        Vector3 direction = goalpoint - transform.position;
        direction.y = 0;
        if (direction.magnitude > 0)
        {
            Quaternion initialRotation = transform.rotation;
            Quaternion rotation = Quaternion.LookRotation(direction);
            //transform.rotation = Quaternion.Euler(initialRotation.eulerAngles.x, rotation.eulerAngles.y - 90, initialRotation.eulerAngles.z); //Use this for spider
            transform.rotation = Quaternion.Euler(initialRotation.eulerAngles.x, rotation.eulerAngles.y, initialRotation.eulerAngles.z); // This for Experimenting
        }

        dash[3] = goalpoint;
        RefAxis.transform.position = InitialPoints[2];
        dash[3] = vecrotator(ConstraintAngle[2], InitialPoints[2], dash[3]);


        for (int j = 2; j >= 0; j--)
        {
            dash[j] = dash[j + 1] - (dash[j + 1] - InitialPoints[j]).normalized * length[j];
            if (j != 0)
            {
                RefAxis.transform.position = InitialPoints[j - 1];
                dash[j] = vecrotator(ConstraintAngle[j - 1], InitialPoints[j - 1], dash[j]);
            }
        }

        ddash[0] = startpoint.transform.position;
        ddash[0] = vecrotator(ConstraintAngle[0], ddash[0], dash[1]);

        for (int j = 1; j < ddash.Length; j++)
        {
            ddash[j] = ddash[j - 1] + ((ddash[j-1] - dash[j]).normalized * length[j - 1]);
            if (j != 3)
            {
                RefAxis.transform.position = dash[j + 1];
                ddash[j] = vecrotator(ConstraintAngle[j], ddash[j], dash[j + 1]);
            }
            /*
            do
            {
                ddash[j] = ddash[j - 1] + ((dash[j] - InitialPoints[j - 1]).normalized * length[j - 1]);
            }
            while (Vector3.Distance(ddash[j], ddash[j - 1]) > 2.9f && Vector3.Distance(ddash[j], ddash[j - 1]) > 3.1f);
            //Use for spider 
        }
        DistFG = Vector3.Distance(goalpoint, ddash[3]);

        if (DistFG > Tolerance && itercounts < iterations)
        {

            for (int j = 0; j < ddash.Length; j++)
            {
                InitialPoints[j] = ddash[j];
            }

            //performik();
        }
        else
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 dir = ddash[i + 1] - ddash[i];
                if (dir.magnitude > 0)
                {
                    dir.Normalize();
                    Quaternion rot = Quaternion.FromToRotation(Vector3.right, dir);
                    Points[i].transform.rotation = rot;
                }
            }
            lastendpos = goalpoint;
            laststartpos = startpoint.transform.position;
        }
    }
    */
    /*
    Vector3 vecrotator(float maxangle, Vector3 p1, Vector3 p2)
     {
        Vector3 p2Offset = p2 - p1;
        float Anglediff = Vector3.SignedAngle(p2Offset, RefAxis.transform.forward, RefAxis.transform.right);
        print(Anglediff);
        if (Anglediff > maxangle)
        {
            Anglediff = Anglediff - maxangle;
            Quaternion rotation = Quaternion.AngleAxis(Anglediff, RefAxis.transform.right);
            Vector3 rotatedOffset = p1 + (rotation * p2Offset);
            return rotatedOffset;
        }
        else if (Anglediff < 0)
        {
            Quaternion rotation = Quaternion.AngleAxis(Anglediff, RefAxis.transform.right);
            Vector3 rotatedOffset = p1 + (rotation * p2Offset);
            return rotatedOffset;
        }
        else
        {
            return p2;
        }
     }
    */

    (float, Vector3) fwdvecrotator(float maxangle, Vector3 p1, Vector3 p2, float prevangle)
    {
        Vector3 p2Offset = p2 - p1;
        float MesurAngle = Vector3.SignedAngle(p2Offset, RefAxis.transform.forward, RefAxis.transform.right) - prevangle;
        print(MesurAngle);
        float Anglediff;
        if (MesurAngle > maxangle)
        {
            Anglediff = MesurAngle - maxangle;
            Quaternion rotation = Quaternion.AngleAxis(Anglediff, RefAxis.transform.right);
              Vector3 rotatedOffset = p1 + (rotation * p2Offset);
            return (Anglediff, rotatedOffset);
        }
        else if (MesurAngle < 0)
        {
            Vector3 forward = RefAxis.transform.forward;
            Vector3 p1ToP3 = p2 - RefAxis.transform.position;
            // Project p1ToP3 onto the forward vector to find the closest point on the forward vector to p3
            float projection = Vector3.Dot(p1ToP3, forward);
            float distanceSquared = 6 * 6 - Vector3.Dot(p1ToP3, p1ToP3) + projection * projection;
            float distanceAlongForward = projection - Mathf.Sqrt(distanceSquared);
            Vector3 targetPosition = RefAxis.transform.position + forward * distanceAlongForward;
            return (0, targetPosition);
        }
        else
        {
            //print("Just Returning");
            return (MesurAngle, p2);
        }
    }

    (float, Vector3) backvecrotator(float maxangle, Vector3 p1, Vector3 p2,Vector3 p3 , float prevangle)
    {
        Vector3 p2Offset = p2 - p1;
        float MesurAngle = Vector3.SignedAngle(p2Offset, RefAxis.transform.forward, RefAxis.transform.right) - prevangle;
        float Anglediff;
        if (MesurAngle > maxangle)
        {
            Anglediff = MesurAngle - maxangle;
            Quaternion rotation = Quaternion.AngleAxis(Anglediff, RefAxis.transform.right);
            Vector3 rotatedOffset = p1 + (rotation * p2Offset);
            return (Anglediff, rotatedOffset);
        }
        else if (MesurAngle < 0)
        {
            float projdis = Vector3.Dot(p3 - RefAxis.transform.position, RefAxis.transform.forward);
            Vector3 projpos = RefAxis.transform.forward * projdis + RefAxis.transform.position;
            float b = Vector3.Distance(projpos, p3);
            float c = Mathf.Sqrt((6 * 6) - (b * b));
            Vector3 targetPosition = projpos + ((RefAxis.transform.position - projpos).normalized * c);
            //print(Vector3.Distance(p3, targetPosition));
            return (0, targetPosition);
        }
        else
        {
            //print("Just Returning");        
            return (MesurAngle, p2);
        }
    }
    /*
     * 
     * TAKEN FROM FABRIKTRIAL3
         (float, Vector3) fwdvecrotator(float maxangle, Vector3 p1, Vector3 p2, float prevangle)
    {
        Vector3 p2Offset = p2 - p1;
        float MesurAngle = Vector3.SignedAngle(p2Offset, RefAxis.transform.forward, RefAxis.transform.right) - prevangle;
        float Anglediff;
        if (MesurAngle > maxangle)
        {
            Anglediff = MesurAngle - maxangle;
            Quaternion rotation = Quaternion.AngleAxis(Anglediff, RefAxis.transform.right);
            Vector3 rotatedOffset = p1 + (rotation * p2Offset);
            return (Anglediff, rotatedOffset);
        }
        else if (MesurAngle < 0)
        {
            Quaternion rotation = Quaternion.AngleAxis(MesurAngle, RefAxis.transform.right);
            Vector3 rotatedOffset = p1 + (rotation * p2Offset);
            return (0, rotatedOffset);
        }
        else
        {
            return (MesurAngle, p2);
        }
    }

    (float, Vector3) backvecrotator(float maxangle, Vector3 p1, Vector3 p2,Vector3 p3 , float prevangle)
    {
        Vector3 p2Offset = p2 - p1;
        float MesurAngle = Vector3.SignedAngle(p2Offset, RefAxis.transform.forward, RefAxis.transform.right) - prevangle;
        float Anglediff;
        if (MesurAngle > maxangle)
        {
            Anglediff = MesurAngle - maxangle;
            Quaternion rotation = Quaternion.AngleAxis(Anglediff, RefAxis.transform.right);
            Vector3 rotatedOffset = p1 + (rotation * p2Offset);
            return (Anglediff, rotatedOffset);
        }
        else if (MesurAngle < 0)
        {
            float projdis = Vector3.Dot(p3 - RefAxis.transform.position, RefAxis.transform.forward);
            Vector3 projpos = RefAxis.transform.forward * projdis + RefAxis.transform.position;
            float b = Vector3.Distance(projpos, p3);
            float c = Mathf.Sqrt((6 * 6) - (b * b));
            Vector3 targetPosition = projpos + ((RefAxis.transform.position - projpos).normalized * c);
            return (0, targetPosition);
        }
        else
        {      
            return (MesurAngle, p2);
        }
    }   
     
     */
    /*
    // Not Modified
    (float, Vector3) vecrotator(float maxangle, Vector3 p1, Vector3 p2, float prevangle)
    {
        Vector3 p2Offset = p2 - p1;
        float MesurAngle = Vector3.SignedAngle(p2Offset, RefAxis.transform.forward, RefAxis.transform.right) - prevangle;
        float Anglediff;
        if (MesurAngle > maxangle)
        {
            Anglediff = MesurAngle - maxangle;
            Quaternion rotation = Quaternion.AngleAxis(Anglediff, RefAxis.transform.right);
            Vector3 rotatedOffset = p1 + (rotation * p2Offset);
            return (Anglediff, rotatedOffset);
        }
        else if (MesurAngle < 0)
        {
            print("Less than 0");
            Quaternion rotation = Quaternion.AngleAxis(MesurAngle, RefAxis.transform.right);
            Vector3 rotatedOffset = p1 + (rotation * p2Offset);
            return (0, rotatedOffset);
        }
        else
        {
            print("Just Returning");
            return (MesurAngle, p2);
        }
    }

    */

    /*
    void Update()
    {
        goalpoint = GoalObject.transform.position;

        CurrAngles[2] = CurrAngles[2] - CurrAngles[1];
        CurrAngles[1] = CurrAngles[1] - CurrAngles[0];

        for (int i = 0; i < Points.Length; i++)
        {
            PointsPos[i] = Points[i].transform.position;
        }
        for (int i = 0; i < Points.Length - 1; i++)
        {
            Obtainedlength[i] = Vector3.Distance(PointsPos[i], PointsPos[i + 1]);
        }
        //Should Delete
        //P0.transform.position = PointsPos[0];
        //P1.transform.position = PointsPos[1];
        //P2.transform.position = PointsPos[2];
        //P3.transform.position = PointsPos[3];
        if (Vector3.Distance(lastendpos, goalpoint) > 0f || Vector3.Distance(laststartpos, startpoint.transform.position) > 0f)
        {
            itercounts = 0;
            //performik();
        }
        for (int i = 0; i < Points.Length - 1; i++)
        {
            ObtainedAngle[i] = Vector3.SignedAngle(PointsPos[i + 1] - PointsPos[i], Vector3.forward, Vector3.right);
        }
    }
    */

    private void OnDrawGizmos()
    {
        /*
        Gizmos.color = Color.green;
        Gizmos.DrawLine(PointsPos[0], PointsPos[1]);
        Gizmos.DrawLine(PointsPos[1], PointsPos[2]);
        Gizmos.DrawLine(PointsPos[2], PointsPos[3]);
        Gizmos.color = Color.red;
        Gizmos.DrawLine(P0.transform.position, AU0.transform.position); 
        Gizmos.DrawLine(P0.transform.position, AL0.transform.position);
        Gizmos.DrawLine(P1.transform.position, AU1.transform.position);
        Gizmos.DrawLine(P1.transform.position, AL1.transform.position);
        Gizmos.DrawLine(P2.transform.position, AU2.transform.position);
        Gizmos.DrawLine(P2.transform.position, AL2.transform.position);
        */
    }
}

/*
// With Angle Constraint
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FabrikTrial2 : MonoBehaviour
{
    [SerializeField] float[] length;
    [SerializeField] GameObject[] Points;
    [SerializeField] GameObject[] AnglePoints; //ShldDelete ? 
    [SerializeField] Vector3[] PointsPos;

    [SerializeField] int iterations;
    [SerializeField] int itercounts;
    [SerializeField] float Tolerance;
    [SerializeField] float DistFG;

    [SerializeField] GameObject startpoint;
    [SerializeField] public Vector3 goalpoint;
    [SerializeField] public GameObject GoalObject;
    [SerializeField] public GameObject RefAxis;

    [SerializeField] float[] ConstraintAngle;
    [SerializeField] float[] ObtainedAngle;
    [SerializeField] Vector3[] InitialPoints;
    [SerializeField] Vector3[] dash;
    [SerializeField] Vector3[] ddash;


    [Header("Obj Tracking")]
    [SerializeField] float interval;
    [SerializeField] float counter;
    [SerializeField] Vector3 laststartpos;
    [SerializeField] Vector3 lastendpos;

    [Header("AngleMarks")]
    [SerializeField] GameObject P0;
    [SerializeField] GameObject P1;
    [SerializeField] GameObject P2;
    [SerializeField] GameObject P3;
    [SerializeField] GameObject AU0;
    [SerializeField] GameObject AL0;
    [SerializeField] GameObject AU1;
    [SerializeField] GameObject AL1;
    [SerializeField] GameObject AU2;
    [SerializeField] GameObject AL2;
    [SerializeField] GameObject AU3;
    [SerializeField] GameObject AL3;

    private void Awake()
    {
        goalpoint = GoalObject.transform.position;
        laststartpos = startpoint.transform.position;
        lastendpos = goalpoint;
        for (int i = 0; i < Points.Length; i++)
        {
            PointsPos[i] = Points[i].transform.position;
        }
        for (int i = 0; i < length.Length; i++)
        {
            length[i] = Vector3.Distance(PointsPos[i], PointsPos[i + 1]);
        }
    }

    private void Start()
    {
        itercounts = 0;
        if (goalpoint != Vector3.zero)
        {
            //performik();
        }

        // Added New
        for (int j = 0; j < Points.Length; j++)
        {
            InitialPoints[j] = Points[j].transform.position;
        }
        dash[3] = goalpoint;
        RefAxis.transform.position = InitialPoints[2];
        dash[3] = vecrotator(ConstraintAngle[2], InitialPoints[2], dash[3]);
        Points[3].transform.position = dash[3];
    }
    void performik()
    {
        for (int j = 0; j < Points.Length; j++)
        {
            InitialPoints[j] = Points[j].transform.position;
        }
        itercounts++;

        Vector3 direction = goalpoint - transform.position;
        direction.y = 0;
        if (direction.magnitude > 0)
        {
            Quaternion initialRotation = transform.rotation;
            Quaternion rotation = Quaternion.LookRotation(direction);
            //transform.rotation = Quaternion.Euler(initialRotation.eulerAngles.x, rotation.eulerAngles.y - 90, initialRotation.eulerAngles.z); //Use this for spider
            transform.rotation = Quaternion.Euler(initialRotation.eulerAngles.x, rotation.eulerAngles.y, initialRotation.eulerAngles.z); // This for Experimenting
        }

        dash[3] = goalpoint;
        RefAxis.transform.position = InitialPoints[2];
        dash[3] = vecrotator(ConstraintAngle[2], InitialPoints[2], dash[3]);
             

        for (int j = 2; j >= 0; j--)
        {
            dash[j] = dash[j + 1] - (dash[j + 1] - InitialPoints[j]).normalized * length[j];
            if (j != 0)
            {
                RefAxis.transform.position = InitialPoints[j - 1];
                dash[j] = vecrotator(ConstraintAngle[j - 1], InitialPoints[j - 1], dash[j]);
            }
        }

        ddash[0] = startpoint.transform.position;
        ddash[0] = vecrotator(ConstraintAngle[0], ddash[0], dash[1]);

        for (int j = 1; j < ddash.Length; j++)
        {
            ddash[j] = ddash[j - 1] + ((dash[j] - InitialPoints[j - 1]).normalized * length[j - 1]);
            if (j != 3)
            {
                RefAxis.transform.position = dash[j + 1];
                ddash[j] = vecrotator(ConstraintAngle[j], ddash[j], dash[j + 1]);
            }
            /*
            do
            {
                ddash[j] = ddash[j - 1] + ((dash[j] - InitialPoints[j - 1]).normalized * length[j - 1]);
            }
            while (Vector3.Distance(ddash[j], ddash[j - 1]) > 2.9f && Vector3.Distance(ddash[j], ddash[j - 1]) > 3.1f);
            //Use for spider
        }
        DistFG = Vector3.Distance(goalpoint, ddash[3]);

        if (DistFG > Tolerance && itercounts < iterations)
        {

            for (int j = 0; j < ddash.Length; j++)
            {
                InitialPoints[j] = ddash[j];
            }

            performik();
        }
        else
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 dir = ddash[i + 1] - ddash[i];
                if (dir.magnitude > 0)
                {
                    dir.Normalize();
                    Quaternion rot = Quaternion.FromToRotation(Vector3.right, dir);
                    Points[i].transform.rotation = rot;
                }
            }
            lastendpos = goalpoint;
            laststartpos = startpoint.transform.position;
        }
    }
    
    Vector3 vecrotator(float maxangle, Vector3 p1, Vector3 p2)
    {
        Vector3 p2Offset = p2 - p1;
        float Anglediff = Vector3.SignedAngle(p2Offset, RefAxis.transform.forward, RefAxis.transform.right);
        if (Anglediff > maxangle)
        {
            Anglediff =  Anglediff - maxangle;
            Quaternion rotation = Quaternion.AngleAxis(Anglediff, RefAxis.transform.right);
            Vector3 rotatedOffset = p1 + (rotation * p2Offset);
            return rotatedOffset;
        }
        else if (Anglediff < 0)
        {
            Anglediff = -1 * Anglediff ;
            Quaternion rotation = Quaternion.AngleAxis(Anglediff, RefAxis.transform.right);
            Vector3 rotatedOffset = p1 + (rotation * p2Offset);
            return rotatedOffset;
        }
        else
        {
            return p2;
        }        
    }

    void Update()
    {
        goalpoint = GoalObject.transform.position;
        for (int i = 0; i < Points.Length; i++)
        {
            PointsPos[i] = Points[i].transform.position;
        }

        //Should Delete
        P0.transform.position = PointsPos[0];
        P1.transform.position = PointsPos[1];
        P2.transform.position = PointsPos[2];
        P3.transform.position = PointsPos[3];
        if (Vector3.Distance(lastendpos, goalpoint) > 0f || Vector3.Distance(laststartpos, startpoint.transform.position) > 0f)
        {
            itercounts = 0;
            //performik();
        }
        for (int i = 0; i < Points.Length - 1; i++)
        {
            ObtainedAngle[i] = Vector3.SignedAngle(PointsPos[i + 1] - PointsPos[i], Vector3.forward, Vector3.right);
        }
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawLine(PointsPos[0], PointsPos[1]);
        Gizmos.DrawLine(PointsPos[1], PointsPos[2]);
        Gizmos.DrawLine(PointsPos[2], PointsPos[3]);
        Gizmos.color = Color.red;
        Gizmos.DrawLine(P0.transform.position, AU0.transform.position);
        Gizmos.DrawLine(P0.transform.position, AL0.transform.position);
        Gizmos.DrawLine(P1.transform.position, AU1.transform.position);
        Gizmos.DrawLine(P1.transform.position, AL1.transform.position);
        Gizmos.DrawLine(P2.transform.position, AU2.transform.position);
        Gizmos.DrawLine(P2.transform.position, AL2.transform.position);
    }
}
*/

/*
// Working IK with not working Angle Constraint
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FabrikTrial2 : MonoBehaviour
{
    [SerializeField] float[] length;
    [SerializeField] GameObject[] Points;
    [SerializeField] GameObject[] AnglePoints; //ShldDelete ? 
    [SerializeField] Vector3[] PointsPos;

    [SerializeField] int iterations;
    [SerializeField] int itercounts;
    [SerializeField] float Tolerance;
    [SerializeField] float DistFG;

    [SerializeField] GameObject startpoint;
    [SerializeField] public Vector3 goalpoint;
    [SerializeField] public GameObject GoalObject;

    [SerializeField] float[] ConstraintAngle;
    [SerializeField] float[] ObtainedAngle;
    [SerializeField] Vector3[] InitialPoints;
    [SerializeField] Vector3[] dash;
    [SerializeField] Vector3[] ddash;


    [Header("Obj Tracking")]
    [SerializeField] float interval;
    [SerializeField] float counter;
    [SerializeField] Vector3 laststartpos;
    [SerializeField] Vector3 lastendpos;

    [Header("AngleMarks")]
    [SerializeField] GameObject P0;
    [SerializeField] GameObject P1;
    [SerializeField] GameObject P2;
    [SerializeField] GameObject P3;
    [SerializeField] GameObject AU0;
    [SerializeField] GameObject AL0;
    [SerializeField] GameObject AU1;
    [SerializeField] GameObject AL1;
    [SerializeField] GameObject AU2;
    [SerializeField] GameObject AL2;
    [SerializeField] GameObject AU3;
    [SerializeField] GameObject AL3;

    private void Awake()
    {
        goalpoint = GoalObject.transform.position;
        laststartpos = startpoint.transform.position;
        lastendpos = goalpoint;
        for (int i = 0; i < Points.Length; i++)
        {
            PointsPos[i] = Points[i].transform.position;
        }
        for (int i = 0; i < length.Length; i++)
        {
            length[i] = Vector3.Distance(PointsPos[i], PointsPos[i + 1]);
        }

    }

    private void Start()
    {
        itercounts = 0;
        if (goalpoint != Vector3.zero)
        {
            performik();
        }
    }
    void performik()
    {        
        
        //dash[3] = vecrotator(ConstraintAngle[2], InitialPoints[2], dash[3]);
        Vector3 direction = goalpoint - transform.position;
        direction.y = 0;
        if (direction.magnitude > 0)
        {
            Quaternion initialRotation = transform.rotation;
            Quaternion rotation = Quaternion.LookRotation(direction);
            //transform.rotation = Quaternion.Euler(initialRotation.eulerAngles.x, rotation.eulerAngles.y - 90, initialRotation.eulerAngles.z); //Use this for spider
            transform.rotation = Quaternion.Euler(initialRotation.eulerAngles.x, rotation.eulerAngles.y, initialRotation.eulerAngles.z); // This for Experimenting
        }

        itercounts++;
        for (int j = 0; j < Points.Length; j++)
        {
            InitialPoints[j] = Points[j].transform.position;
        }
        dash[3] = goalpoint;

        for (int j = 2; j >= 0; j--)
        {
            dash[j] = dash[j + 1] - (dash[j + 1] - InitialPoints[j]).normalized * length[j];
            if(j!= 0)
            {
                //dash[j] = vecrotator(ConstraintAngle[j - 1],InitialPoints[j-1] ,dash[j]);
            }            
        }

        ddash[0] = startpoint.transform.position;
        //ddash[0] = vecrotator(ConstraintAngle[0], ddash[0], dash[1]);
        
        for (int j = 1; j < ddash.Length; j++)
        {
            //ddash[j] = ddash[j - 1] + ((dash[j] - InitialPoints[j - 1]).normalized * length[j - 1]); // IS THIS CORRECT ?
            ddash[j] = ddash[j - 1] - ((ddash[j - 1] - dash[j]).normalized * length[j - 1]);

            if (j!= 3)
            { 
                //ddash[j] = vecrotator(ConstraintAngle[j], ddash[j], dash[j + 1]);
            }
            /*
            do
            {
                ddash[j] = ddash[j - 1] + ((dash[j] - InitialPoints[j - 1]).normalized * length[j - 1]);
            }
            while (Vector3.Distance(ddash[j], ddash[j - 1]) > 2.9f && Vector3.Distance(ddash[j], ddash[j - 1]) > 3.1f);
            //Shld add comment here   //Use for spider
            
        }
        DistFG = Vector3.Distance(goalpoint, ddash[3]);
        
        if (DistFG > Tolerance && itercounts < iterations)
        {

            for (int j = 0; j < ddash.Length; j++)
            {
                InitialPoints[j] = ddash[j];
            }   

            performik();
        }
        else
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 dir = ddash[i + 1] - ddash[i];
                if (dir.magnitude > 0)  
                {
                    dir.Normalize();
                    Quaternion rot = Quaternion.FromToRotation(Vector3.right, dir);
                    Points[i].transform.rotation = rot;
                }
            }
            lastendpos = goalpoint;
            laststartpos = startpoint.transform.position;
        }        
    }

    Vector3 vecrotator(float maxangle,Vector3 p1, Vector3 p2)
    {

        Vector3 p2Offset = p2 - p1;
        Vector3 mesvec = new Vector3(p2Offset.x,0,p2Offset.z);
        Vector3 refvec = new Vector3(0,0, p2Offset.z);
        //float Anglediff = Vector3.SignedAngle(p2-p1, mesvec, refvec);
        float Anglediff = Vector3.SignedAngle(p2-p1, mesvec, Vector3.right);
        if(Anglediff > maxangle)
        {
            float radang = (maxangle - Anglediff) * Mathf.Deg2Rad;
            // Choose Axis based on need
            float x = p2Offset.x * Mathf.Cos(radang) - p2Offset.y * Mathf.Sin(radang);
            float y = p2Offset.x * Mathf.Sin(radang) + p2Offset.y * Mathf.Cos(radang);
            Vector3 rotvec = new Vector3(p1.x + x, p1.y + y, p2.z);
            return rotvec;
            
        }
        else if(Anglediff < 0)
        {
            float radang = -1 * Anglediff * Mathf.Deg2Rad;
            // Choose Axis based on need
            float x = p2Offset.x * Mathf.Cos(radang) - p2Offset.y * Mathf.Sin(radang);
            float y = p2Offset.x * Mathf.Sin(radang) + p2Offset.y * Mathf.Cos(radang);
            Vector3 rotvec = new Vector3(p1.x + x, p1.y + y, p2.z);
            return rotvec;
        }
        else
        {
            return p2;
        }


    }

    void Update()
    {
        goalpoint = GoalObject.transform.position;
        for (int i = 0; i < Points.Length; i++)
        {
            PointsPos[i] = Points[i].transform.position;            
        }
        //Should Delete
        P0.transform.position = PointsPos[0];
        P1.transform.position = PointsPos[1];
        P2.transform.position = PointsPos[2];
        P3.transform.position = PointsPos[3];
        if (Vector3.Distance(lastendpos, goalpoint) > 0f || Vector3.Distance(laststartpos, startpoint.transform.position) > 0f)
        {
            itercounts = 0;
            performik();
        }

        for(int i = 0; i < Points.Length - 1; i++)
        {
            ObtainedAngle[i] = Vector3.SignedAngle(PointsPos[i + 1] - PointsPos[i], Vector3.forward, Vector3.right); 
        }
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawLine(PointsPos[0], PointsPos[1]);
        Gizmos.DrawLine(PointsPos[1], PointsPos[2]);
        Gizmos.DrawLine(PointsPos[2], PointsPos[3]);
        Gizmos.color = Color.red;
        Gizmos.DrawLine(P0.transform.position, AU0.transform.position);
        Gizmos.DrawLine(P0.transform.position, AL0.transform.position);
        Gizmos.DrawLine(P1.transform.position, AU1.transform.position);
        Gizmos.DrawLine(P1.transform.position, AL1.transform.position);
        Gizmos.DrawLine(P2.transform.position, AU2.transform.position);
        Gizmos.DrawLine(P2.transform.position, AL2.transform.position);
    }
}
*/

/*
 // Backup BeforeConstraints
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FabrikTrial2 : MonoBehaviour
{
    [SerializeField] float[] length;
    [SerializeField] GameObject[] Points;
    [SerializeField] Vector3[] PointsPos;

    [SerializeField] int iterations;
    [SerializeField] int itercounts;
    [SerializeField] float Tolerance;
    [SerializeField] float DistFG;

    [SerializeField] GameObject startpoint;
    [SerializeField] public Vector3 goalpoint;

    [SerializeField] float[] ConstraintAngle;
    [SerializeField] Vector3[] defaultPoints;
    [SerializeField] Vector3[] InitialPoints;
    [SerializeField] Vector3[] dash;
    [SerializeField] Vector3[] ddash;


    [Header("Obj Tracking")]
    [SerializeField] float interval;
    [SerializeField] float counter;
    [SerializeField] Vector3 laststartpos;
    [SerializeField] Vector3 lastendpos;

    private void Awake()
    {
        laststartpos = startpoint.transform.position;
        lastendpos = goalpoint;
        for (int i = 0; i < Points.Length; i++)
        {
            PointsPos[i] = Points[i].transform.position;
            defaultPoints[i] = transform.InverseTransformPoint(PointsPos[i]);
        }
        for (int i = 0; i < length.Length; i++)
        {
            length[i] = Vector3.Distance(PointsPos[i], PointsPos[i + 1]);
        }

    }

    private void Start()
    {
        itercounts = 0;
        if (goalpoint != Vector3.zero)
        {
            performik(false);
        }
    }
    void performik(bool iter)
    {
        if (!iter)
        {
            print("Setting to default position");
            for (int j = 0; j < Points.Length; j++)
            {
                InitialPoints[j] = transform.InverseTransformPoint(defaultPoints[j]);
            }
            print(InitialPoints);
        }
        else
        {
            for (int j = 0; j < Points.Length; j++)
            {
                InitialPoints[j] = Points[j].transform.position;
            }
        }
        itercounts++;
        dash[3] = goalpoint;
        Vector3 direction = goalpoint - transform.position;
        direction.y = 0;
        if (direction.magnitude > 0)
        {
            Quaternion initialRotation = transform.rotation;
            Quaternion rotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.Euler(initialRotation.eulerAngles.x, rotation.eulerAngles.y - 90, initialRotation.eulerAngles.z);
        }

        for (int j = 2; j >= 0; j--)
        {
            dash[j] = dash[j + 1] - (dash[j + 1] - InitialPoints[j]).normalized * length[j];
        }

        ddash[0] = startpoint.transform.position;

        for (int j = 1; j < ddash.Length; j++)
        {
            do
            {
                ddash[j] = ddash[j - 1] + ((dash[j] - InitialPoints[j - 1]).normalized * length[j - 1]);
            }
            while (Vector3.Distance(ddash[j], ddash[j - 1]) > 2.9f && Vector3.Distance(ddash[j], ddash[j - 1]) > 3.1f);
        }
        DistFG = Vector3.Distance(goalpoint, ddash[3]);

        if (DistFG > Tolerance && itercounts < iterations)
        {

            for (int j = 0; j < ddash.Length; j++)
            {
                InitialPoints[j] = ddash[j];
            }

            performik(true);
            iter = true;
        }
        else
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 dir = ddash[i + 1] - ddash[i];
                if (dir.magnitude > 0)
                {
                    dir.Normalize();
                    Quaternion rot = Quaternion.FromToRotation(Vector3.right, dir);
                    Points[i].transform.rotation = rot;
                }
            }
            lastendpos = goalpoint;
            laststartpos = startpoint.transform.position;
        }
    }   

    void Update()
    {
        for (int i = 0; i < Points.Length; i++)
        {
            PointsPos[i] = Points[i].transform.position;
        }
        if (Vector3.Distance(lastendpos, goalpoint) > 0f || Vector3.Distance(laststartpos, startpoint.transform.position) > 0f)
        {
            itercounts = 0;
            performik(false);
        }

    }
}
 
 */

/*
 * 
 * V3.0
 * 
 * 
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FabrikTrial2 : MonoBehaviour
{
    [SerializeField] float[] length;
    [SerializeField] GameObject[] Points;
    [SerializeField] Vector3[] PointsPos;
    
    [SerializeField] int iterations;
    [SerializeField] int itercounts;
    [SerializeField] float Tolerance;
    [SerializeField] float DistFG;

    [SerializeField] GameObject startpoint;
    [SerializeField] public Vector3 goalpoint;

    [SerializeField] Vector3[] defaultPoints;
    [SerializeField] Vector3[] InitialPoints;
    [SerializeField] Vector3[] dash;
    [SerializeField] Vector3[] ddash;


    [Header("Obj Tracking")]
    [SerializeField] float interval;
    [SerializeField] float counter;
    [SerializeField] Vector3 laststartpos;
    [SerializeField] Vector3 lastendpos;

    private void Awake()
    {
        laststartpos = startpoint.transform.position;
        lastendpos = goalpoint;
        for (int i = 0; i < Points.Length; i++)
        {
            PointsPos[i] = Points[i].transform.position;
            defaultPoints[i] = transform.InverseTransformPoint(PointsPos[i]);
        }
        for (int i = 0; i < length.Length; i++)
        {
            length[i] = Vector3.Distance(PointsPos[i], PointsPos[i + 1]);
        }
        
    }

    private void Start()
    {
        itercounts = 0;    
        if(goalpoint != Vector3.zero)
        {
            performik(false);
        }        
    }

    void performik(bool iter)
    {
        if (!iter)
        {
            print("Setting to default position");
            for (int j = 0; j < Points.Length; j++)
            {
                InitialPoints[j] = transform.InverseTransformPoint(defaultPoints[j]);                
            }
            print(InitialPoints);
        }
        else
        {
            for (int j = 0; j < Points.Length; j++)
            {
                InitialPoints[j] = Points[j].transform.position;
            }
        }
        itercounts++;
        dash[3] = goalpoint;
        Vector3 direction = goalpoint - transform.position;
        direction.y = 0;
        if (direction.magnitude > 0)  
        {
            Quaternion initialRotation = transform.rotation;
            Quaternion rotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.Euler(initialRotation.eulerAngles.x, rotation.eulerAngles.y -90, initialRotation.eulerAngles.z);
        }
        for (int j = 2; j >= 0; j--)
        {
            dash[j] = dash[j + 1] - (dash[j + 1] - InitialPoints[j]).normalized * length[j];
        }
        
        ddash[0] = startpoint.transform.position;
        
        for (int j = 1; j < ddash.Length; j++)
        {            
            do
            {
                ddash[j] = ddash[j - 1] + ((dash[j] - InitialPoints[j - 1]).normalized * length[j - 1]);
            }
            while (Vector3.Distance(ddash[j],ddash[j-1]) >2.9f && Vector3.Distance(ddash[j], ddash[j - 1]) > 3.1f);
        }
        DistFG = Vector3.Distance(goalpoint, ddash[3]);
        
        if (DistFG > Tolerance && itercounts < iterations)
        {
            
            for (int j = 0; j < ddash.Length; j++)
            {
                InitialPoints[j] = ddash[j];
            }      
            
            performik(true);
            iter = true;
        }
        else 
        {
            for(int i = 0; i < 3; i++)
            {
                Vector3 dir = ddash[i+1] - ddash[i];
                if (dir.magnitude > 0)
                {
                    dir.Normalize();
                    Quaternion rot = Quaternion.FromToRotation(Vector3.right, dir);
                    Points[i].transform.rotation = rot;
                }   
            }
            lastendpos = goalpoint;
            laststartpos = startpoint.transform.position;
        }     
    } 
    void Update()
    {
        for (int i = 0; i < Points.Length; i++)
        {
            PointsPos[i] = Points[i].transform.position;
        }
        if (Vector3.Distance(lastendpos, goalpoint) > 0f || Vector3.Distance(laststartpos, startpoint.transform.position) > 0f)
        {
            itercounts = 0;
            performik(false);
        }
        
    }
}
*/

/*
 * 
 * V2.0
 * 
 * 
 using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FabrikTrial2 : MonoBehaviour
{
    [SerializeField] float[] length;
    [SerializeField] GameObject[] Points;
    [SerializeField] Vector3[] PointsPos;

    [SerializeField] float Tolerance;
    [SerializeField] int iterations;
    [SerializeField] int itercounts;
    [SerializeField] float DistFG;

    [SerializeField] GameObject startpoint;
    [SerializeField] GameObject goalobj;
    [SerializeField] public Vector3 goalpoint;

    [SerializeField] Vector3[] InitialPoints;
    [SerializeField] Vector3[] dash;
    [SerializeField] Vector3[] ddash;


    [Header("Obj Tracking")]
    [SerializeField] float interval;
    [SerializeField] float counter;
    [SerializeField] Vector3 laststartpos;
    [SerializeField] Vector3 lastendpos;

    private void Awake()
    {
        laststartpos = startpoint.transform.position;
        lastendpos = goalpoint;
        for (int i = 0; i < Points.Length; i++)
        {
            PointsPos[i] = Points[i].transform.position;
        }
        for (int i = 0; i < length.Length; i++)
        {
            length[i] = Vector3.Distance(PointsPos[i], PointsPos[i + 1]);
        }
    }

    private void Start()
    {
        itercounts = 0;    
        if(goalpoint != Vector3.zero)
        {
            performik();
        }        
    }

    void performik()
    {
        itercounts++;
        dash[3] = goalpoint;
        Vector3 direction = goalpoint - transform.position;
        direction.y = 0;
        if (direction.magnitude > 0)  
        {
            Quaternion initialRotation = transform.rotation;
            Quaternion rotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.Euler(initialRotation.eulerAngles.x, rotation.eulerAngles.y -90, initialRotation.eulerAngles.z);
        }
        for (int j = 0; j < Points.Length; j++)
        {
            InitialPoints[j] = Points[j].transform.position;
        }
        for (int j = 2; j >= 0; j--)
        {
            dash[j] = dash[j + 1] - (dash[j + 1] - InitialPoints[j]).normalized * length[j];
        }
        
        ddash[0] = startpoint.transform.position;
        
        for (int j = 1; j < ddash.Length; j++)
        {            
            do
            {
                ddash[j] = ddash[j - 1] + ((dash[j] - InitialPoints[j - 1]).normalized * length[j - 1]);
            }
            while (Vector3.Distance(ddash[j],ddash[j-1]) >2.9f && Vector3.Distance(ddash[j], ddash[j - 1]) > 3.1f);
        }
        DistFG = Vector3.Distance(goalpoint, ddash[3]);
        
        if (DistFG > Tolerance && itercounts < iterations)
        {
            
            for (int j = 0; j < ddash.Length; j++)
            {
                InitialPoints[j] = ddash[j];
            }      
            
            performik();
        }
        else 
        {
            for(int i = 0; i < 3; i++)
            {
                Vector3 dir = ddash[i+1] - ddash[i];
                if (dir.magnitude > 0)
                {
                    dir.Normalize();
                    Quaternion rot = Quaternion.FromToRotation(Vector3.right, dir);
                    Points[i].transform.rotation = rot;
                }   
            }
            lastendpos = goalpoint;
            laststartpos = startpoint.transform.position;
        }     
    } 
    void Update()
    {
        for (int i = 0; i < Points.Length; i++)
        {
            PointsPos[i] = Points[i].transform.position;
        }
        if (Vector3.Distance(lastendpos, goalpoint) > 0f || Vector3.Distance(laststartpos, startpoint.transform.position) > 0f)
        {
            itercounts = 0;
            performik();
        }
        goalpoint = goalobj.transform.position;
        
    }
}
*/

/*
 * 
 * V1.0
 * 
 * 
 using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FabrikTrial2 : MonoBehaviour
{
    [SerializeField] float[] length;
    [SerializeField] GameObject[] Points;
    [SerializeField] Vector3[] PointsPos;

    [SerializeField] float Tolerance;
    [SerializeField] int iterations;
    [SerializeField] int itercounts;
    [SerializeField] float DistFG;

    [SerializeField] GameObject startpoint;
    [SerializeField] public Vector3 goalpoint;

    [SerializeField] Vector3[] InitialPoints;
    [SerializeField] Vector3[] dash;
    [SerializeField] Vector3[] ddash;


    [Header("Obj Tracking")]
    [SerializeField] float interval;
    [SerializeField] float counter;
    [SerializeField] Vector3 laststartpos;
    [SerializeField] Vector3 lastendpos;

    private void Awake()
    {
        laststartpos = startpoint.transform.position;
        lastendpos = goalpoint;
        for (int i = 0; i < Points.Length; i++)
        {
            PointsPos[i] = Points[i].transform.position;
        }
        for (int i = 0; i < length.Length; i++)
        {
            length[i] = Vector3.Distance(PointsPos[i], PointsPos[i + 1]);
        }
    }

    private void Start()
    {
        itercounts = 0;    
        if(goalpoint != Vector3.zero)
        {
            performik();
        }        
    }

    void performik()
    {
        itercounts++;
        dash[3] = goalpoint;
        Vector3 direction = goalpoint - transform.position;
        direction.y = 0;
        if (direction.magnitude > 0)  
        {
            Quaternion initialRotation = transform.rotation;
            Quaternion rotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.Euler(initialRotation.eulerAngles.x, rotation.eulerAngles.y -90, initialRotation.eulerAngles.z);
        }
        for (int j = 0; j < Points.Length; j++)
        {
            InitialPoints[j] = Points[j].transform.position;
        }
        for (int j = 2; j >= 0; j--)
        {
            dash[j] = dash[j + 1] - (dash[j + 1] - InitialPoints[j]).normalized * length[j];
        }
        
        ddash[0] = startpoint.transform.position;
        
        for (int j = 1; j < ddash.Length; j++)
        {            
            do
            {
                ddash[j] = ddash[j - 1] + ((dash[j] - InitialPoints[j - 1]).normalized * length[j - 1]);
            }
            while (Vector3.Distance(ddash[j],ddash[j-1]) >2.9f && Vector3.Distance(ddash[j], ddash[j - 1]) > 3.1f);
        }
        DistFG = Vector3.Distance(goalpoint, ddash[3]);
        
        if (DistFG > Tolerance && itercounts < iterations)
        {
            
            for (int j = 0; j < ddash.Length; j++)
            {
                InitialPoints[j] = ddash[j];
            }      
            
            performik();
        }
        else 
        {
            for(int i = 0; i < 3; i++)
            {
                Vector3 dir = ddash[i+1] - ddash[i];
                if (dir.magnitude > 0)
                {
                    dir.Normalize();
                    Quaternion rot = Quaternion.FromToRotation(Vector3.right, dir);
                    Points[i].transform.rotation = rot;
                }   
            }
            lastendpos = goalpoint;
            laststartpos = startpoint.transform.position;
        }     
    } 
    void Update()
    {
        for (int i = 0; i < Points.Length; i++)
        {
            PointsPos[i] = Points[i].transform.position;
        }
        
        counter += Time.deltaTime;
        
        if(counter >= interval)
        {
            counter = 0;
            if (Vector3.Distance(lastendpos, goalpoint) > 0f || Vector3.Distance(laststartpos, startpoint.transform.position) > 0f)
            {
                itercounts = 0;
                performik();                
            }
        }
        
    }
}

 
 */