using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Fabriktrial : MonoBehaviour
{    
    [SerializeField] GameObject goalPoint;
    [SerializeField] GameObject startPoint;
    [SerializeField] Vector3[] InitialPoints;
    [SerializeField] Vector3[] dash;
    [SerializeField] Vector3[] ddash;
    [SerializeField] GameObject[] joints;
    [SerializeField] GameObject[] points;
    [SerializeField] Vector3 vec;
    [SerializeField] Vector3 movedirpos;
    [SerializeField] float threshold;
    [SerializeField] float angle1;
    [SerializeField] float angle2;
    [SerializeField] float Distance;

    void Start()
    {
        InitialPoints[0] = points[0].transform.position;
        InitialPoints[1] = points[1].transform.position;
        InitialPoints[2] = points[2].transform.position;
        InitialPoints[3] = points[3].transform.position;
        huristicfun(points[2].transform.position, points[3].transform.position, goalPoint.transform.position, joints[2], true);
        print("2---------------------");
        huristicfun(InitialPoints[1], dash[2], joints[1]);
        print("1---------------------");
        //huristicfun(InitialPoints[0], dash[1], joints[0]);
        //print("0---------------------");
        /*
        for(int n = 0; n< 1; n++)
        {
            InitialPoints[0] = points[0].transform.position;
            InitialPoints[1] = points[1].transform.position;
            InitialPoints[2] = points[2].transform.position;
            InitialPoints[3] = points[3].transform.position;
            for (int i = 2; i >= 0; i--)
            {
                if (i == 2)
                {
                    huristicfun(InitialPoints[i], InitialPoints[i+1],goalPoint.transform.position,joints[i], true);
                    //dash[3] = points[3].transform.position;
                    dash[i] = points[i].transform.position;
                    //print("Line b/w p" + i + " & pG" + ",which gives p" + i + "dash");
                    //print("Move in the direction of J3");
                }
                else
                {
                    huristicfun(InitialPoints[i], dash[i+1], joints[i]);
                    dash[i] = points[i].transform.position;
                    //print("Line b/w p" + i + " & p" + (i + 1) + " dash, which gives p" + i + " dash");
                }
            }
            for (int j = 0; j <= 2; j++)
            {
                if (j == 0)
                {
                    huristicfun(InitialPoints[j], InitialPoints[j],dash[j+1], joints[j], true);
                    //ddash[0] = points[0].transform.position;
                    ddash[j+1] = points[j+1].transform.position;
                    //print("Line b/w p" + j + " & p" + (j + 1) + " dash, which gives p" + (j + 1) + " doubdash");
                    //print("Move in the direction of J1");
                }
                else if (j == 1)
                {
                    huristicfun(ddash[j], dash[j + 1], joints[j]);
                    ddash[j] = points[j].transform.position;
                    //print("Line b/w p" + j + " & p" + (j + 1) + " dash, which gives p" + (j + 1) + " doubdash");
                }
                else
                {
                    huristicfun(ddash[j], goalPoint.transform.position, joints[j]);
                    ddash[j] = points[j].transform.position;
                    //print("Line b/w p" + j + " & p" + (j + 1) + " dash, which gives pG");
                }
            }
        }
        */

    }

    void huristicfun(Vector3 pointstart,Vector3 distpoint, Vector3 goal, GameObject joint, bool shldmove)
    {
        // line
        vec = (goal - pointstart).normalized;
        angle1 = Vector3.Angle(vec, joint.transform.up);
        joint.transform.eulerAngles = new Vector3(0, 90, 90 - angle1);        
        // moving
        if (shldmove)
        {
            Distance = Vector3.Distance(goal, distpoint);
            print(Distance);
            print(joint.transform.up);
            print(joint.transform.up * Distance);
            if (Vector3.Distance(pointstart, goal) > 2.8f)
            {
                gameObject.transform.Translate(joint.transform.up * Distance * 0.1f, Space.World);
            }
            else if (Vector3.Distance(pointstart, goal) < 2.8f)
            {
                gameObject.transform.Translate(joint.transform.up * Distance * -0.1f, Space.World);
            }
        }        
    }
    void huristicfun(Vector3 pointstart,Vector3 goal, GameObject joint)
    {
        // line
        vec = (goal - pointstart).normalized;
        angle1 = Vector3.Angle(vec, joint.transform.up);
        print("Rotated by" + angle1);
        joint.transform.eulerAngles = new Vector3(0, 90, 90 - angle1);
    }

}
