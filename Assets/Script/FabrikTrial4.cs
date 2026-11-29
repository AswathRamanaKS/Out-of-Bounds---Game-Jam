using UnityEngine;

/// <summary>
/// Procedural 3-bone spider-leg IK — HINGE VERSION.
///
/// Two responsibilities, cleanly separated (this is the fix for joint twisting):
///
///   * STUB (parent aim joint) gets a FULL rotation each frame that aims the leg
///     plane at the target — direction + height. This is the coxa: it swings the
///     whole leg and decides which way the knee faces.
///
///   * joints[0..2] are PURE 1-DOF HINGES. Each one only ever receives
///         localRotation = restLocal * AngleAxis(angle, hingeAxisLocal)
///     so it physically cannot rotate on any axis except hingeAxisLocal. No twist,
///     ever, regardless of how the solver moves.
///
/// The reach is still solved analytically (plane -> reach-ratio foot angle ->
/// virtual ankle -> law-of-cosines two-bone). We then DECOMPOSE that single
/// solution into one stub rotation + three hinge angles. Zero iteration.
///
/// HIERARCHY (parented):
///     stub                         <- assign to 'stub'. Its pivot is the attachment.
///       └ joints[0]  femur         <- hinge
///           └ joints[1]  tibia      <- hinge
///               └ joints[2] tarsus   <- hinge (foot)
///                   └ joints[3] tip   <- leaf, no mesh, marks the foot point
///
/// THE ONE KNOB YOU MUST SET: hingeAxisLocal — the local axis your joints bend
/// about. To find it: in the editor set the gizmo to 'Local', select a leg joint,
/// and rotate it by hand; the axis it pivots around cleanly (staying in the leg
/// plane) is the one. Enter that as (1,0,0), (0,1,0) or (0,0,1). If the whole leg
/// flips or the knee points DOWN, negate it (e.g. (0,0,1) -> (0,0,-1)).
///
/// REST POSE: assign the leg in a natural rest pose (roughly in its bend plane;
/// straight is fine). It's captured on Awake. Use the context menu to recapture
/// if you re-pose the rig. Keep the stub's pivot AT the attachment point so aiming
/// it doesn't slide the leg base noticeably.
///
/// Run in LateUpdate, AFTER body movement and foot-target placement.
/// </summary>
[DisallowMultipleComponent]
public class FabrikTrial4 : MonoBehaviour
{
    [Header("Rig (parented: stub -> joints[0] -> ... -> joints[3])")]
    [Tooltip("The small aim stub the leg is attached to. Gets a full rotation to set the plane.")]
    public Transform stub;
    [Tooltip("0=femur, 1=tibia, 2=tarsus (each a hinge), 3=foot tip (leaf).")]
    public Transform[] joints = new Transform[4];

    [Header("Targets")]
    [Tooltip("Where the foot TIP should land (your terrain-raycast point).")]
    public Transform target;
    [Tooltip("Optional bend hint. Knee bends toward it. If null, worldBendAxis is used.")]
    public Transform pole;
    [Tooltip("Fallback knee direction (world). Up = knees bend upward on every leg. " +
             "For wall/ceiling walking, feed the body's up vector instead.")]
    public Vector3 worldBendAxis = Vector3.up;

    [Header("The one critical knob")]
    [Tooltip("Local axis the joints hinge about. See the class summary for how to find it. " +
             "Negate it if the leg flips or the knee points down.")]
    public Vector3 hingeAxisLocal = new Vector3(0f, 0f, 1f);

    [Header("Foot angle from reach ratio")]
    [Tooltip("x = reach ratio 0..1 (compressed -> extended), y = foot angle (deg) off the chord.")]
    public AnimationCurve footAngleByReach = AnimationCurve.Linear(0f, -50f, 1f, -5f);
    public bool flipFootAngle = false;
    [Range(0f, 1f)] public float minReachFraction = 0.25f;

    [Header("Debug")]
    public bool drawGizmos = true;

    // ---- cached rest data ----
    float l0, l1, l2, fullLength, minReach, maxReach;
    Quaternion stubAlignOffset;         // stub's local convention -> plane frame
    Quaternion[] jointRestLocal = new Quaternion[3];
    float ra0, ra1, ra2;                // rest hinge angles (relative to parent bone)
    bool ready;

    // ---- solved state (gizmos) ----
    Vector3 sRoot, sP1, sP2, sTip, sAnkle;

    void Awake()      { CaptureRest(); }
    void OnValidate() { if (Application.isPlaying) CaptureRest(); }

    [ContextMenu("Capture Rest Pose")]
    void CaptureRest()
    {
        ready = false;
        if (!Valid()) return;

        Vector3 r0 = joints[0].position, r1 = joints[1].position,
                r2 = joints[2].position, r3 = joints[3].position;

        l0 = Vector3.Distance(r0, r1);
        l1 = Vector3.Distance(r1, r2);
        l2 = Vector3.Distance(r2, r3);
        fullLength = l0 + l1 + l2;
        if (l0 < 1e-5f || l1 < 1e-5f || l2 < 1e-5f)
        {
            Debug.LogWarning($"{name}: a bone has ~zero length. Assign the leg in a spread rest pose.", this);
            return;
        }
        maxReach = fullLength * 0.999f;
        minReach = Mathf.Max(0.01f, fullLength * minReachFraction);

        // Rest plane frame (world at capture; the derived offset is body-independent).
        Vector3 restChord = (r3 - r0).normalized;
        Vector3 hWorld    = joints[0].TransformDirection(hingeAxisLocal.normalized);
        Vector3 restN     = Vector3.ProjectOnPlane(hWorld, restChord).normalized; // hinge axis ⟂ chord
        if (restN.sqrMagnitude < 1e-6f)                                            // hinge ∥ chord: use bone geometry
            restN = Vector3.Cross(r1 - r0, r2 - r0).normalized;
        if (restN.sqrMagnitude < 1e-6f)
            restN = Vector3.ProjectOnPlane(Vector3.up, restChord).normalized;

        // Offset so that  stub.rotation = LookRotation(chord, n) * offset  reproduces rest.
        stubAlignOffset = Quaternion.Inverse(Quaternion.LookRotation(restChord, restN)) * stub.rotation;

        for (int i = 0; i < 3; i++) jointRestLocal[i] = joints[i].localRotation;

        // Rest hinge angles, each relative to its parent bone, about restN.
        Vector3 rd0 = (r1 - r0).normalized, rd1 = (r2 - r1).normalized, rd2 = (r3 - r2).normalized;
        ra0 = Vector3.SignedAngle(restChord, rd0, restN);
        ra1 = Vector3.SignedAngle(rd0, rd1, restN);
        ra2 = Vector3.SignedAngle(rd1, rd2, restN);

        ready = true;
    }

    bool Valid()
    {
        return stub && joints != null && joints.Length == 4 &&
               joints[0] && joints[1] && joints[2] && joints[3] && target;
    }

    void LateUpdate()
    {
        if (!ready) { CaptureRest(); if (!ready) return; }
        Solve();
    }

    public void Solve()
    {
        Vector3 root      = joints[0].position;
        Vector3 targetPos = target.position;

        // ---- 1. Reach ratio -> foot angle -----------------------------------
        float t = Mathf.InverseLerp(minReach, maxReach, Vector3.Distance(root, targetPos));
        float footAngle = footAngleByReach.Evaluate(t) * (flipFootAngle ? -1f : 1f);

        // ---- 2. Plane -------------------------------------------------------
        Vector3 toTarget = targetPos - root;
        if (toTarget.sqrMagnitude < 1e-8f) return;
        Vector3 chordDir = toTarget.normalized;

        Vector3 poleDir = pole ? (pole.position - root) : worldBendAxis;
        Vector3 bendDir = Vector3.ProjectOnPlane(poleDir, chordDir);
        if (bendDir.sqrMagnitude < 1e-6f) bendDir = Vector3.ProjectOnPlane(Vector3.up,    chordDir);
        if (bendDir.sqrMagnitude < 1e-6f) bendDir = Vector3.ProjectOnPlane(Vector3.right, chordDir);
        bendDir.Normalize();

        Vector3 n = Vector3.Cross(chordDir, bendDir).normalized;   // hinge axis / plane normal

        // ---- 3. Foot direction + virtual ankle ------------------------------
        Vector3 footDir = Quaternion.AngleAxis(footAngle, n) * chordDir;
        Vector3 ankle   = targetPos - footDir * l2;

        // ---- 4. Analytic two-bone: root -> ankle ----------------------------
        Vector3 toAnkle  = ankle - root;
        float    a       = toAnkle.magnitude;
        Vector3 ankleDir = (a > 1e-6f) ? toAnkle / a : chordDir;

        float aClamped = Mathf.Clamp(a, Mathf.Abs(l0 - l1) + 1e-4f, (l0 + l1) - 1e-4f);       // clamp #1
        Vector3 ankleClamped = root + ankleDir * aClamped;

        float cos0 = (l0 * l0 + aClamped * aClamped - l1 * l1) / (2f * l0 * aClamped);
        cos0 = Mathf.Clamp(cos0, -1f, 1f);                                                    // clamp #2
        float angle0 = Mathf.Acos(cos0) * Mathf.Rad2Deg;

        Vector3 bone0Dir = Quaternion.AngleAxis(angle0, n) * ankleDir;
        if (Vector3.Dot(bone0Dir, bendDir) < 0f)                    // keep knee on the pole side
            bone0Dir = Quaternion.AngleAxis(-angle0, n) * ankleDir;

        Vector3 p1  = root + bone0Dir * l0;
        Vector3 p2  = ankleClamped;
        Vector3 tip = p2 + footDir * l2;

        // ---- 5. Decompose into stub rotation + hinge angles ------------------
        // Current hinge angles, each relative to its parent bone, about n.
        Vector3 cd0 = bone0Dir, cd1 = (p2 - p1).normalized, cd2 = footDir;
        float a0 = Vector3.SignedAngle(chordDir, cd0, n);   // femur vs stub aim (= chord)
        float a1 = Vector3.SignedAngle(cd0, cd1, n);        // tibia vs femur
        float a2 = Vector3.SignedAngle(cd1, cd2, n);        // tarsus vs tibia

        // Stub: aim its convention onto the current plane frame.
        stub.rotation = Quaternion.LookRotation(chordDir, n) * stubAlignOffset;

        // Hinges: rest + a single-axis bend delta. Pure 1-DOF — cannot twist.
        joints[0].localRotation = jointRestLocal[0] * Quaternion.AngleAxis(a0 - ra0, hingeAxisLocal);
        joints[1].localRotation = jointRestLocal[1] * Quaternion.AngleAxis(a1 - ra1, hingeAxisLocal);
        joints[2].localRotation = jointRestLocal[2] * Quaternion.AngleAxis(a2 - ra2, hingeAxisLocal);

        sRoot = root; sP1 = p1; sP2 = p2; sTip = tip; sAnkle = ankle;
    }

    // ---------------------------------------------------------------------------
    // OPTIONAL, wire in later:
    //   * Terrain-flat foot: while planted, blend footDir toward the ground normal
    //     before computing 'ankle':  footDir = Vector3.Slerp(footDir, -groundNormal, planted);
    //   * Hinge limits: clamp (a0-ra0), (a1-ra1), (a2-ra2) to authored ranges. This
    //     trades exact reach for limit compliance, so only clamp near hyperextension.
    // ---------------------------------------------------------------------------

    void OnDrawGizmos()
    {
        if (!drawGizmos || !Application.isPlaying || !ready) return;
        float r = 0.03f * Mathf.Max(0.001f, fullLength);

        Gizmos.color = Color.cyan;   Gizmos.DrawLine(sRoot, sP1); Gizmos.DrawLine(sP1, sP2);
        Gizmos.color = Color.yellow; Gizmos.DrawLine(sP2, sTip);
        Gizmos.color = Color.white;
        Gizmos.DrawSphere(sRoot, r); Gizmos.DrawSphere(sP1, r);
        Gizmos.DrawSphere(sP2, r);   Gizmos.DrawSphere(sTip, r);
        Gizmos.color = Color.magenta; Gizmos.DrawWireSphere(sAnkle, r * 1.3f);
        if (target) { Gizmos.color = Color.green; Gizmos.DrawWireSphere(target.position, r * 1.6f); }
    }
}