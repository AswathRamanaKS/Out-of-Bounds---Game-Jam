// Brute Force
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FabrikTrial3 : MonoBehaviour
{
    [SerializeField] float[] length;
    [SerializeField] float[] Obtainedlength;
    [SerializeField] GameObject[] Points;   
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
    [SerializeField] Vector2[] ConstraintAngles;
    [SerializeField] float[] ObtainedAngle;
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
        DistFG = Vector3.Distance(goalpoint, ddash[3]);

        Vector3 direction = goalpoint - transform.position;
        direction.y = 0;
        if (direction.magnitude > 0)
        {
            Quaternion initialRotation = transform.rotation;
            Quaternion rotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.Euler(initialRotation.eulerAngles.x, rotation.eulerAngles.y - 90, initialRotation.eulerAngles.z); //Use this for spider
            //transform.rotation = Quaternion.Euler(initialRotation.eulerAngles.x, rotation.eulerAngles.y, initialRotation.eulerAngles.z); // This for Experimenting
        }

        //---------------------------------------------------------------

        
        for (int j = 0; j < Points.Length; j++)
        {
            InitialPoints[j] = Points[j].transform.position;
        }
        itercounts++;

        

        dash[3] = goalpoint;
        RefAxis.transform.position = InitialPoints[2];
        dash[3] = fwdvecrotator(ConstraintAngles[2], InitialPoints[2], dash[3], CurrAngles[1]);
        Points[3].transform.position = dash[3];

        
        
        dash[2] = dash[3] - (dash[3] - InitialPoints[2]).normalized * length[2];
        RefAxis.transform.position = InitialPoints[1];
        dash[2] = backvecrotator(ConstraintAngles[1], InitialPoints[1], dash[2], dash[3], length[2], CurrAngles[1]);
        Points[2].transform.position = dash[2];
        /*
        
        dash[1] = dash[2] - (dash[2] - InitialPoints[1]).normalized * length[1];
        RefAxis.transform.position = InitialPoints[0];
        dash[1] = backvecrotator(ConstraintAngles[0], InitialPoints[0], dash[1], dash[2], length[1], 0);
        Points[1].transform.position = dash[1];
        dash[0] = dash[1] - (dash[1] - InitialPoints[0]).normalized * length[0];
        Points[0].transform.position = dash[0];

        RefAxis.transform.position = InitialPoints[0];
        CurrAngles[0] = Vector3.SignedAngle(dash[1] - dash[0], RefAxis.transform.forward, RefAxis.transform.right);
        RefAxis.transform.position = InitialPoints[1];
        CurrAngles[1] = Vector3.SignedAngle(dash[2] - dash[1], RefAxis.transform.forward, RefAxis.transform.right) - CurrAngles[0];
        RefAxis.transform.position = InitialPoints[2];
        CurrAngles[2] = Vector3.SignedAngle(dash[3] - dash[2], RefAxis.transform.forward, RefAxis.transform.right) - CurrAngles[1];
        */
        
   
        

        //---------------------------------------------------------------

        /*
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
        //Points[0].transform.Rotate(0, 0, CurrAngles[0], Space.Self);
        RefAxis.transform.position = InitialPoints[1];
        CurrAngles[1] = Vector3.SignedAngle(ddash[2] - ddash[1], RefAxis.transform.forward, RefAxis.transform.right) - CurrAngles[0];
        //Points[1].transform.Rotate(0, 0, CurrAngles[1], Space.Self);
        RefAxis.transform.position = InitialPoints[2];
        CurrAngles[2] = Vector3.SignedAngle(ddash[3] - ddash[2], RefAxis.transform.forward, RefAxis.transform.right) - CurrAngles[1];
        //Points[2].transform.Rotate(0, 0, CurrAngles[2], Space.Self);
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
        (dummyangle, dash[3]) = fwdvecrotator(ConstraintAngle[2], InitialPoints[2], dash[3],CurrAngles[1]);


        for (int j = 2; j >= 0; j--)
        {
            dash[j] = dash[j + 1] - (dash[j + 1] - InitialPoints[j]).normalized * length[j];
            if (j == 2)
            {
                RefAxis.transform.position = InitialPoints[j - 1];
                (dummyangle, dash[j]) = backvecrotator(ConstraintAngle[j-1], InitialPoints[j-1], dash[j], dash[j+1], CurrAngles[j-1]);
            }
            else if (j == 1)
            {
                RefAxis.transform.position = InitialPoints[j - 1];
                (dummyangle, dash[j]) = backvecrotator(ConstraintAngle[j - 1], InitialPoints[j - 1], dash[j], dash[j + 1], 0);
            }
        }

        ddash[0] = startpoint.transform.position;
        //ddash[0] = vecrotator(ConstraintAngle[0], ddash[0], dash[1]);

        for (int j = 1; j < ddash.Length; j++)
        {
            ddash[j] = ddash[j - 1] + ((ddash[j-1] - dash[j]).normalized * length[j - 1]);
            if (j == 1)
            {
                RefAxis.transform.position = dash[j + 1];
                (dummyangle, ddash[j]) = fwdvecrotator(ConstraintAngle[j-1], ddash[j-1], ddash[j], 0);
            }
            else
            {
                RefAxis.transform.position = dash[j + 1];
                (dummyangle, ddash[j]) = fwdvecrotator(ConstraintAngle[j - 1], ddash[j - 1], ddash[j], CurrAngles[j-2]);
            }
            /*
            do
            {
                ddash[j] = ddash[j - 1] + ((dash[j] - InitialPoints[j - 1]).normalized * length[j - 1]);
            }
            while (Vector3.Distance(ddash[j], ddash[j - 1]) > 2.9f && Vector3.Distance(ddash[j], ddash[j - 1]) > 3.1f);
            //Use for spider 
            
        }

        RefAxis.transform.position = InitialPoints[0];
        CurrAngles[0] = Vector3.SignedAngle(ddash[1] - ddash[0], RefAxis.transform.forward, RefAxis.transform.right);
        //Points[0].transform.Rotate(0, 0, CurrAngles[0], Space.Self);
        RefAxis.transform.position = InitialPoints[1];
        CurrAngles[1] = Vector3.SignedAngle(ddash[2] - ddash[1], RefAxis.transform.forward, RefAxis.transform.right) - CurrAngles[0];
        //Points[1].transform.Rotate(0, 0, CurrAngles[1], Space.Self);
        RefAxis.transform.position = InitialPoints[2];
        CurrAngles[2] = Vector3.SignedAngle(ddash[3] - ddash[2], RefAxis.transform.forward, RefAxis.transform.right) - CurrAngles[1];
        //Points[2].transform.Rotate(0, 0, CurrAngles[2], Space.Self);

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
    
    

    Vector3 fwdvecrotator(Vector2 constraintangles, Vector3 p1, Vector3 p2, float prevangle)
    {
        Vector3 p2Offset = p2 - p1;
        float MesurAngle = Vector3.SignedAngle(p2Offset, RefAxis.transform.right, RefAxis.transform.forward) - prevangle;
        print(MesurAngle);
        float Anglediff;
        if (MesurAngle > constraintangles[1])
        {
            Anglediff = MesurAngle - constraintangles[1];
            Quaternion rotation = Quaternion.AngleAxis(Anglediff, RefAxis.transform.forward);
            Vector3 rotatedOffset = p1 + (rotation * p2Offset);
            return  rotatedOffset;
        }
        else if (MesurAngle < constraintangles[0])
        {
            Anglediff = MesurAngle - constraintangles[0];
            Quaternion rotation = Quaternion.AngleAxis(MesurAngle, RefAxis.transform.forward);
            Vector3 rotatedOffset = p1 + (rotation * p2Offset);
            return rotatedOffset;
        }
        else
        {
            return p2;
        }
    }

    Vector3 backvecrotator(Vector2 constraintangles, Vector3 p1, Vector3 p2,Vector3 p3 , float length,float prevangle)
    {
        RefAxis.transform.position = p1;
        Vector3 p2Offset = p2 - p1;
        float MesurAngle = Vector3.SignedAngle(p2Offset, RefAxis.transform.right, RefAxis.transform.forward) - prevangle;
        float Anglediff;
        if (MesurAngle < constraintangles[0])
        {            
            Vector3 MinRotated = maxminang(RefAxis.transform,constraintangles[0] ,true);
            print(MinRotated);
            float proj = Vector3.Dot(p3-p1, MinRotated);
            Vector3 projpos = MinRotated * proj + p1;
            float b = Vector3.Distance(p3, projpos);
            float c = Mathf.Sqrt((length * length) - (b * b));
            Vector3 targetPosition = projpos + ((p1 - projpos).normalized * c);
            print(targetPosition);
            return targetPosition;
        }   
        else if (MesurAngle <  constraintangles[1])
        {
            Vector3 MaxRotated = maxminang(RefAxis.transform, constraintangles[0], false);
            print(MaxRotated);
            float proj = Vector3.Dot(p3 - p1, MaxRotated);
            print(proj);
            Vector3 projpos = MaxRotated * proj + p1;
            print(projpos);
            float b = Vector3.Distance(p3, projpos);
            print(b);
            float c = Mathf.Sqrt((length * length) - (b * b));
            print(c);
            Vector3 targetPosition = projpos + ((p1 - projpos).normalized * c);
            print(targetPosition);
            return targetPosition;
        }
        else
        {
            print(p2);
            return p2;
        }

    }   

    Vector3 maxminang (Transform refax, float consAng, bool Minang)
    {
        float X = refax.forward.x;
        float Y = refax.forward.y;
        float Z = refax.forward.z;
        float cos = Mathf.Cos(Mathf.Deg2Rad * consAng);
        float sin = Mathf.Sin(Mathf.Deg2Rad * consAng);

        if (Minang)
        {
            Vector3 MinRotated = new Vector3(Z, (X * sin + Y * cos), (X * cos - Y * sin));
            return MinRotated;
        }
        else
        {
            Vector3 MaxRotated = new Vector3(Z, (X * sin + Y * cos), (X * cos - Y * sin));
            return MaxRotated;
        }
    }

    void Update()
    {
        goalpoint = GoalObject.transform.position;

        //CurrAngles[2] = CurrAngles[2] - CurrAngles[1];
        //CurrAngles[1] = CurrAngles[1] - CurrAngles[0];

        for (int i = 0; i < Points.Length; i++)
        {
            PointsPos[i] = Points[i].transform.position;
        }
        for (int i = 0; i < Points.Length - 1; i++)
        {
            Obtainedlength[i] = Vector3.Distance(PointsPos[i], PointsPos[i + 1]);
        }
        if (Vector3.Distance(lastendpos, goalpoint) > 0f || Vector3.Distance(laststartpos, startpoint.transform.position) > 0f)
        {
            itercounts = 0;
            //performik();
        }
        for (int i = 0; i < Points.Length - 1; i++)
        {
            RefAxis.transform.position = PointsPos[i];
            ObtainedAngle[i] = Vector3.SignedAngle(PointsPos[i + 1] - PointsPos[i],RefAxis.transform.right, RefAxis.transform.forward);
        }
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawLine(PointsPos[0], PointsPos[1]);
        Gizmos.DrawLine(PointsPos[1], PointsPos[2]);
        Gizmos.DrawLine(PointsPos[2], PointsPos[3]);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(goalpoint, 0.05f);
    }
}

