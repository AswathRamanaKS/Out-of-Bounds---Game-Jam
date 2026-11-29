using UnityEngine;
using System.Collections.Generic;

public class InverseKinematics2D : MonoBehaviour
{
    private const float BIAS = 3f;
    private const int ITERATIONS = 32;

    private enum LimbData
    {
        LEN,
        MIN,
        MAX
    }

    public Vector2 basePoint = new Vector2(140, 135);
    public float lerpAmount = 1f;

    // limb: [length, minAngle, maxAngle] (angles in radians)
    private List<Vector3> limbs = new List<Vector3>
    {
        new Vector3(80, -Mathf.Deg2Rad * 65, Mathf.Deg2Rad * 65),
        new Vector3(60, -Mathf.Deg2Rad * 65, Mathf.Deg2Rad * 65),
        new Vector3(80, -Mathf.Deg2Rad * 65, Mathf.Deg2Rad * 65)
    };

    private List<Vector2> joints = new List<Vector2>();
    private int limbCount;
    private float totalLimbLength;

    private void Start()
    {
        limbCount = limbs.Count;
        joints = new List<Vector2>(new Vector2[limbCount + 1]);
        joints[0] = basePoint;

        for (int i = 0; i < limbCount; i++)
        {
            totalLimbLength += limbs[i].x;
            joints[i + 1] = joints[i] + new Vector2(limbs[i].x, 0);
        }
    }

    private void Update()
    {
        Vector2 target = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        UpdateIK(target);
    }

    private void UpdateIK(Vector2 target)
    {
        var jointsPrev = new List<Vector2>(joints);
        float dist = SolveIK(target);

        if (dist > BIAS * BIAS)
        {
            joints = jointsPrev;
            Vector2 direction = (target - basePoint).normalized;
            float reach = Vector2.Distance(basePoint, joints[limbCount]);
            SolveIK(basePoint + direction * reach);
            return;
        }

        if (lerpAmount != 1f)
        {
            for (int i = 0; i <= limbCount; i++)
            {
                joints[i] = Vector2.Lerp(jointsPrev[i], joints[i], lerpAmount);
            }
        }
    }

    private float SolveIK(Vector2 target)
    {
        float distToTarget = (basePoint - target).sqrMagnitude;
        int iterations = 0;

        if (distToTarget > totalLimbLength * totalLimbLength)
        {
            BackwardPass(target);
            ForwardPass();
            return 0f;
        }

        float minDist = float.PositiveInfinity;
        List<Vector2> bestJoints = null;

        while (iterations++ < ITERATIONS)
        {
            BackwardPass(target);
            ForwardPass();

            float currentDist = (joints[limbCount] - target).sqrMagnitude;
            if (currentDist < minDist)
            {
                minDist = currentDist;
                bestJoints = new List<Vector2>(joints);
            }
            else
                break;
        }

        if ((joints[limbCount] - target).sqrMagnitude > minDist && bestJoints != null)
        {
            joints = bestJoints;
        }

        return (joints[limbCount] - target).sqrMagnitude;
    }

    private void ForwardPass()
    {
        Vector2 a, b;
        float angle = 0f;
        joints[0] = basePoint;

        for (int i = 0; i < limbCount; i++)
        {
            Vector3 limb = limbs[i];
            a = joints[i];
            b = joints[i + 1];

            float rawDeltaAngle = Mathf.DeltaAngle(Mathf.Rad2Deg * angle, Mathf.Rad2Deg * (a - b).normalized.Angle()) * Mathf.Deg2Rad;
            float clamped = Mathf.Clamp(rawDeltaAngle, limb.y, limb.z);
            angle += clamped;

            joints[i + 1] = a + new Vector2(limb.x, 0).Rotate(angle);
        }
    }

    private void BackwardPass(Vector2 target)
    {
        joints[limbCount] = target;

        for (int i = limbCount; i > 0; i--)
        {
            Vector3 limb = limbs[i - 1];
            Vector2 a = joints[i];
            Vector2 b = joints[i - 1];
            Vector2 c = i > 1 ? joints[i - 2] : basePoint;

            float rootAngle = (c - b).Angle();
            float deltaAngle = ((b - a).Angle() - rootAngle);
            float clamped = Mathf.Clamp(deltaAngle, limb.y, limb.z);
            float angle = rootAngle + clamped;

            joints[i - 1] = a + new Vector2(limb.x, 0).Rotate(angle + Mathf.PI);
        }
    }

    private void OnDrawGizmos()
    {
        if (joints == null || joints.Count == 0)
            return;

        Gizmos.color = Color.white;
        for (int i = 0; i < joints.Count; i++)
        {
            Gizmos.DrawSphere(joints[i], 0.05f);
            if (i > 0)
            {
                Gizmos.DrawLine(joints[i - 1], joints[i]);

                Vector2 refVec = (i > 1) ? (joints[i - 1] - joints[i - 2]) : Vector2.right;
                Vector2 minVec = refVec.Rotate(limbs[i - 1].y).normalized * 0.5f;
                Vector2 maxVec = refVec.Rotate(limbs[i - 1].z).normalized * 0.5f;

                Gizmos.color = Color.yellow;
                Gizmos.DrawLine(joints[i - 1], joints[i - 1] + minVec);
                Gizmos.DrawLine(joints[i - 1], joints[i - 1] + maxVec);
                Gizmos.color = Color.white;
            }
        }
    }
}


public static class Vector2Extensions
{
    public static float Angle(this Vector2 v) => Mathf.Atan2(v.y, v.x);
    public static Vector2 Rotate(this Vector2 v, float angle)
    {
        float cos = Mathf.Cos(angle);
        float sin = Mathf.Sin(angle);
        return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
    }
}
