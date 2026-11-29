using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FabrikTrial1 : MonoBehaviour
{
    [SerializeField] GameObject goalPoint;
    [SerializeField] GameObject startPoint;
    [SerializeField] Vector3[] InitialPoints;
    [SerializeField] GameObject[] joints;
    [SerializeField] Vector3 vec;
    [SerializeField] float threshold;
    [SerializeField] float angle1;
    [SerializeField] float angle2;
    [SerializeField] float Distance;

    void Start()
    {
        InitialPoints[0] = joints[0].transform.position;
        InitialPoints[1] = joints[1].transform.position;
        InitialPoints[2] = joints[2].transform.position;
    }

    public void funcik()
    {
        InitialPoints[0] = joints[0].transform.position;
        InitialPoints[1] = joints[1].transform.position;
        InitialPoints[2] = joints[2].transform.position;
        huristicfunfwd(joints[2], goalPoint.transform.position);
        huristicfunfwd(joints[1], joints[2].transform.position);
        huristicfunfwd(joints[0], joints[1].transform.position);
        huristicfunbak(joints[0], startPoint.transform.position);
        huristicfunbak(joints[1], posreturn(joints[0]));
        huristicfunbak(joints[2], posreturn(joints[1]));
    }

    Vector3 posreturn(GameObject joint)
    {
        Vector3 dir = joint.transform.up;
        Vector3 ddpos = joint.transform.position + (dir * 2.8f);
        return ddpos;
    }

    void huristicfunfwd(GameObject joint, Vector3 goal)
    {
        Vector3 pointstart = joint.transform.position;
        vec = (goal - pointstart);
        angle1 = GetSignedAngle(joint.transform.up, vec);
        joint.transform.eulerAngles = new Vector3(0, 90, joint.transform.eulerAngles.z + angle1);
        Distance = Vector3.Distance(goal, pointstart) - 2.8f;
        joint.transform.Translate(joint.transform.up * Distance, Space.World);
    }

    void huristicfunbak(GameObject joint, Vector3 goal)
    {
        Vector3 pointstart = joint.transform.position;
        vec = (goal - pointstart);
        angle1 = GetSignedAngle(joint.transform.up, vec);
        joint.transform.eulerAngles = new Vector3(0, 90, joint.transform.eulerAngles.z + angle1);
        joint.transform.Translate(vec, Space.World);
    }

    float GetSignedAngle(Vector3 from, Vector3 to)
    {
        float angle = Vector3.Angle(from, to);
        Vector3 cross = Vector3.Cross(from, to);
        if (cross.x < 0)
        {
            return -angle;
        }
        else
        {
            return angle;
        }
    }
}
