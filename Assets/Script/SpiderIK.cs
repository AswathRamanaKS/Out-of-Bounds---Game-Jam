using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SpiderIK : MonoBehaviour
{
    [SerializeField] GameObject LeftLegFrame;
    [SerializeField] GameObject LeftLegP1;
    [SerializeField] GameObject LeftLegP1Frame;
    [SerializeField] GameObject LeftLegP2;
    [SerializeField] GameObject LeftLegP2Frame;
    [SerializeField] GameObject LeftLegP3;
    [SerializeField] GameObject LeftLegP3Frame;
    [SerializeField] GameObject LeftLegEndEff;
    [SerializeField] GameObject LeftLegEndEffFrame;




    [Header("Left")]
    [SerializeField] GameObject[] LLeg1;
    [SerializeField] GameObject[] LLeg2;
    [SerializeField] GameObject[] LLeg3;
    [SerializeField] GameObject[] LLeg4;

    [Header("Right")]
    [SerializeField] GameObject[] RLeg1;
    [SerializeField] GameObject[] RLeg2;
    [SerializeField] GameObject[] RLeg3;
    [SerializeField] GameObject[] RLeg4;


    // Start is called before the first frame update
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
