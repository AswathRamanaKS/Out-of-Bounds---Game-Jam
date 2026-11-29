using UnityEngine;
using System.Collections;

public class Manipulator : MonoBehaviour
{
    [SerializeField] float Angle;
    [SerializeField] float SetAngle;
    [SerializeField] float L1;
    [SerializeField] float L2;
    [SerializeField] GameObject Link1;
    [SerializeField] GameObject EndEff;
    [SerializeField] GameObject Frame1;
    [SerializeField] GameObject Frame2;
    [SerializeField] GameObject EndEffFrame;
    [SerializeField] Vector3 Link1orientation;
    [SerializeField] Vector3 Link2orientation;
    [SerializeField] Vector3 EndpPosition;
    [SerializeField] Vector3 EndpPosition2;
    [SerializeField] Vector2 calcpos;
    [SerializeField] Vector3 JointPosition;
    public void Start()
    {
        Link1orientation = Frame1.transform.up;
        Link2orientation = Frame2.transform.forward;
        //Link1orientation = Frame1.transform.right;
        //Link2orientation = Frame2.transform.right;
        L1 = Link1.GetComponent<Renderer>().bounds.size.z;
        JointPosition = Frame2.transform.position;
        //print(Vector3.Distance(Frame1.transform.position, EndEffFrame.transform.position));
    }
    private void Update()
    {
        Link1orientation = Frame1.transform.up;
        Link2orientation = Frame2.transform.forward;
        Angle = Vector3.Angle(Link1orientation, Link2orientation);
        EndpPosition = EndEffFrame.transform.position - JointPosition;          
        EndpPosition2 = gameObject.transform.InverseTransformPoint(EndEffFrame.transform.position) - JointPosition;

        calcpos = new Vector2((Mathf.Sin(Angle) * L1),-1*(Mathf.Cos(Angle) * L1));
        //print(Vector3.Distance(Frame1.transform.position, EndEffFrame.transform.position));
        //print(EndpPosition);

    }
}


















/*
using UnityEngine;
using UnityEditor;

[InitializeOnLoad]
public class Startup
{
    [SerializeField] GameObject link1;
    [SerializeField] GameObject link2;
    static Startup()
    {
        Debug.Log("Up and running");
    }
}
*/
