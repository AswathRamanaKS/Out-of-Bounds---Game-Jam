using UnityEngine;

public class IKSolver : MonoBehaviour
{
    [Header("Hierarchy")]
    public Transform facingRoot; // rotates toward target (visual only)
    public Transform ikRoot;     // NEVER rotates

    [Header("Chain (children of ikRoot)")]
    public Transform[] joints;
    public Vector2[] angleLimits; // min/max per joint (degrees)

    [Header("Target")]
    public Transform target;

    [Header("Solver")]
    public int iterations = 20;
    public float tolerance = 0.001f;

    private int count;
    private float[] lengths;
    private float totalLength;
    private Vector2[] pos;

    void Awake()
    {
        count = joints.Length;
        lengths = new float[count - 1];
        pos = new Vector2[count];

        totalLength = 0f;
        for (int i = 0; i < count - 1; i++)
        {
            lengths[i] = Vector2.Distance(
                joints[i].localPosition,
                joints[i + 1].localPosition
            );
            totalLength += lengths[i];
        }
    }

    void LateUpdate()
    {
        RotateFacingRoot();
        SolveIK2D();
        ApplyPositions();
    }

    // ===============================
    // VISUAL ROTATION ONLY
    // ===============================
    void RotateFacingRoot()
    {
        Vector3 dir = target.position - facingRoot.position;
        dir.z = 0f;

        if (dir.sqrMagnitude < 0.0001f)
            return;

        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        facingRoot.rotation = Quaternion.Euler(0, 0, angle);
    }

    // ===============================
    // PURE 2D FABRIK
    // ===============================
    void SolveIK2D()
    {
        for (int i = 0; i < count; i++)
            pos[i] = joints[i].localPosition;

        Vector2 localTarget =
            ikRoot.InverseTransformPoint(target.position);

        // Unreachable
        if (localTarget.magnitude > totalLength)
        {
            Vector2 dir = localTarget.normalized;
            pos[0] = Vector2.zero;

            for (int i = 0; i < count - 1; i++)
                pos[i + 1] = pos[i] + dir * lengths[i];

            return;
        }

        for (int it = 0; it < iterations; it++)
        {
            Backward(localTarget);
            Forward();

            if ((pos[count - 1] - localTarget).sqrMagnitude <
                tolerance * tolerance)
                break;
        }
    }

    void Backward(Vector2 target)
    {
        pos[count - 1] = target;

        for (int i = count - 2; i >= 0; i--)
        {
            Vector2 child = pos[i + 1];
            Vector2 curr = pos[i];
            Vector2 parent = (i > 0) ? pos[i - 1] : Vector2.zero;

            float rootAngle = Angle(parent, curr);
            float diff = Angle(curr, child) - rootAngle;
            diff = Mathf.DeltaAngle(0, diff);

            float clamped = Mathf.Clamp(diff,
                angleLimits[i].x,
                angleLimits[i].y);

            float final = rootAngle + clamped;

            Vector2 dir = Dir(final + 180f);
            pos[i] = child + dir * lengths[i];
        }
    }

    void Forward()
    {
        pos[0] = Vector2.zero;
        float rootAngle = 0f;

        for (int i = 0; i < count - 1; i++)
        {
            Vector2 curr = pos[i];
            Vector2 child = pos[i + 1];

            float diff = Angle(curr, child) - rootAngle;
            diff = Mathf.DeltaAngle(0, diff);

            float clamped = Mathf.Clamp(diff,
                angleLimits[i].x,
                angleLimits[i].y);

            float final = rootAngle + clamped;

            Vector2 dir = Dir(final);
            pos[i + 1] = curr + dir * lengths[i];

            rootAngle = final;
        }
    }

    void ApplyPositions()
    {
        for (int i = 0; i < count; i++)
            joints[i].localPosition = pos[i];
    }

    // ===============================
    // MATH
    // ===============================
    float Angle(Vector2 a, Vector2 b)
    {
        Vector2 d = (b - a).normalized;
        return Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
    }

    Vector2 Dir(float angle)
    {
        float r = angle * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(r), Mathf.Sin(r));
    }

    void OnDrawGizmos()
    {
        if (joints == null) return;

        Gizmos.color = Color.green;
        for (int i = 0; i < joints.Length - 1; i++)
            Gizmos.DrawLine(joints[i].position, joints[i + 1].position);
    }
}
