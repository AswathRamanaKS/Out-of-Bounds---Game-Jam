using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class posresolver : MonoBehaviour
{
    [Header("Parent")]
    [SerializeField] GameObject Parent;

    [Header("Child1")]

    [SerializeField] GameObject Child1;
    [SerializeField] Vector3 LPos1;    
    [SerializeField] Vector3 LPosWP1;    
    [SerializeField] Vector3 GPosWP1;
    [SerializeField] Vector3 GPos1;

    [Header("Child2")]

    [SerializeField] GameObject Child2;
    [SerializeField] Vector3 LPosWP2;
    [SerializeField] Vector3 LPosWC2;
    [SerializeField] Vector3 GPosWP2;
    [SerializeField] Vector3 GPosWC2;
    [SerializeField] Vector3 GPos2;
    [SerializeField] Vector3 LPos2;


    void Start()
    {
        
    }
    void Update()
    {        
        LPos1 = Child1.transform.localPosition;
        GPosWP1 = Parent.transform.TransformPoint(LPosWP1);
        GPos1 = Child1.transform.position;
        LPosWP1 = Parent.transform.InverseTransformPoint(GPos1);

        GPos2 = Child2.transform.position;
        LPos2 = Child2.transform.localPosition;
        GPosWP2 = Parent.transform.TransformPoint(LPos2);
        GPosWC2 = Child1.transform.TransformPoint(LPos2);
        LPosWP2 = Parent.transform.InverseTransformPoint(GPos2);
        LPosWC2 = Child1.transform.InverseTransformPoint(GPos2);
    }
}
