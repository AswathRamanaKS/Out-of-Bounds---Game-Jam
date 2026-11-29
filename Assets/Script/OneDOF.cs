using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class OneDOF : MonoBehaviour
{
    [SerializeField] GameObject Frame0;
    [SerializeField] GameObject Frame1;
    [SerializeField] GameObject Frame2;
    [SerializeField] GameObject Link;

    [SerializeField] float Angle;
    [SerializeField] float SetAngle;
    [SerializeField] float Length;

    [SerializeField] Vector2 FKPos;
    [SerializeField] Vector3 EndeffPos;
    [SerializeField] Vector3 Cross;
    void Start()
    {
        Length = Vector3.Distance(Frame1.transform.position, Frame2.transform.position);
        float signedAngle = GetSignedAngle(Frame0.transform.forward, Frame1.transform.forward);
        Debug.Log("Signed Angle: " + signedAngle);
    }

    void Update()
    {        
        Angle = Vector3.Angle(Frame0.transform.forward, Frame1.transform.forward);
        Link.transform.eulerAngles = new Vector3(SetAngle,180, 90);
        float AngleInRadians = Angle * Mathf.Deg2Rad;
        FKPos = new Vector2(Mathf.Sin(AngleInRadians) * Length, Mathf.Cos(AngleInRadians) * (-Length));
        EndeffPos = Frame2.transform.position;
        float signedAngle = GetSignedAngle(Frame0.transform.forward, Frame1.transform.forward);
        Debug.Log("Signed Angle: " + signedAngle);
    }

    float GetSignedAngle(Vector3 from, Vector3 to)
    {
        // Calculate the unsigned angle between the vectors
        float angle = Vector3.Angle(from, to);

        // Calculate the cross product to determine the rotation direction
        Vector3 cross = Vector3.Cross(from, to);

        Cross = cross;

        // Check if the cross product is pointing in a positive or negative direction
        // If the cross product points in a certain direction, return the signed angle
        if (cross.x < 0)  // Using the Z component to check rotation direction (for a 2D-like plane, i.e., X-Z)
        {
            return -angle;  // Negative if clockwise
        }
        else
        {
            return angle;   // Positive if counterclockwise
        }
    }
}

