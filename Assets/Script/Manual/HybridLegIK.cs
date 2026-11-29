using UnityEngine;

public class HybridLegIK : MonoBehaviour
{
    public Transform LegEndGoal;
    public Transform startBone;    
    public Transform refPoint;

    [SerializeField] Vector3 initialDir;
    void Start()
    {
        initialDir = Vector3.ProjectOnPlane(Vector3.Normalize(LegEndGoal.position - refPoint.position),refPoint.forward);     
    }

    // Update is called once per frame
    void Update()
    {
        Vector3 Dir = Vector3.ProjectOnPlane(Vector3.Normalize(LegEndGoal.position -  refPoint.position),refPoint.forward);
        float signAngle = Vector3.SignedAngle(initialDir,Dir,refPoint.forward);
        print(signAngle);
        startBone.rotation = Quaternion.AngleAxis(signAngle,refPoint.forward);
    }
}



/*

using UnityEngine;

public class HybridLegIK : MonoBehaviour
{
    public Transform LegEndGoal;
    public Transform startBone;    
    public Transform refPoint;

    [SerializeField] Vector3 initialDir;
    void Start()
    {
        initialDir = Vector3.ProjectOnPlane(Vector3.Normalize(LegEndGoal.position - startBone.position),refPoint.forward);     
    }

    // Update is called once per frame
    void Update()
    {
        Vector3 Dir = Vector3.ProjectOnPlane(Vector3.Normalize(LegEndGoal.position -  startBone.position),refPoint.forward);
        float signAngle = Vector3.SignedAngle(initialDir,Dir,refPoint.forward);
        print(signAngle);
        //startBone.localRotation  = Quaternion.LookRotation(Dir, Vector3.forward);
        //transform.rotation = Quaternion.AngleAxis(signAngle,transform.forward);
    }
}


*/