using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AngleCalculator : MonoBehaviour
{
    [SerializeField] GameObject P0;
    [SerializeField] GameObject P1;
    [SerializeField] GameObject P2;
    [SerializeField] GameObject P3;
    [SerializeField] GameObject RefAxis;
    [SerializeField] float A1;
    [SerializeField] float A2;
    [SerializeField] float A3;


    void Update()
    {
        RefAxis.transform.position = P0.transform.position;
        A1 = Vector3.SignedAngle(P1.transform.position - P0.transform.position, RefAxis.transform.right, RefAxis.transform.forward);
        RefAxis.transform.position = P1.transform.position;
        A2 = Vector3.SignedAngle(P2.transform.position - P1.transform.position, RefAxis.transform.right, RefAxis.transform.forward);
        RefAxis.transform.position = P2.transform.position;
        A3 = Vector3.SignedAngle(P3.transform.position - P2.transform.position, RefAxis.transform.right, RefAxis.transform.forward);

    }
}
