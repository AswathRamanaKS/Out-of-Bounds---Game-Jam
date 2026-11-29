using UnityEngine;

/// Measures foot contact after everything else has run (the leg IK solves in LateUpdate):
/// the largest gap between a planted foot's target and the leg tip it actually reached.
[DefaultExecutionOrder(32000)]
public class GaitContactMonitor : MonoBehaviour
{
    public SurfaceGait gait;

    void LateUpdate()
    {
        if (!gait || !gait.spider) return;
        float worst = 0f;
        if (gait.spider.State == TraversalState.Surface)
            foreach (var leg in gait.legs)
                if (leg.plantedFrames > 1)
                    worst = Mathf.Max(worst, Vector3.Distance(leg.ik.joints[3].position, leg.target.position));
        gait.ContactError = worst;
    }
}
