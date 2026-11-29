using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SpiderFABRIK : MonoBehaviour
{
    [SerializeField] float[] length;
    [SerializeField] GameObject[] Points;
    [SerializeField] Vector3[] PointsPos;
    [SerializeField] float[] Distance;

    [SerializeField] float Tolerance;
    [SerializeField] int iterations;
    [SerializeField] int itercounts;
    [SerializeField] float DistFG;

    [SerializeField] GameObject startpoint;
    [SerializeField] GameObject goalpoint;
    [SerializeField] GameObject target;

    [SerializeField] Vector3[] InitialPoints;
    [SerializeField] Vector3[] dash;
    [SerializeField] Vector3[] ddash;


    [Header("Obj Tracking")]
    [SerializeField] float interval;
    [SerializeField] float counter;
    [SerializeField] Vector3 laststartpos;
    [SerializeField] Vector3 lastendpos;
    void Start()
    {
        
    }

    void Update()
    {
        
    }
}
