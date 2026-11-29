using UnityEngine;

/// <summary>
/// Procedural 3-bone spider-leg IK — hinge rig, mirror-safe, rest-preserving.
///
/// THE GUARANTEE THIS VERSION ADDS:
///   Feed the solver the REST foot position and it reproduces the AUTHORED REST POSE
///   EXACTLY — on both left and right legs. The rest pose is a fixed point of the
///   solve. Everything else deviates smoothly from it. That is what makes the play
///   pose match the pose you built in the editor.
///
/// THREE BUGS FIXED (all were visible as: right leg Stub X flips to 180 and the leg
/// mirrors into the left leg's configuration; tarsus angle jumps -50 -> -25 on play):
///
///   1. MIRRORED LEGS / 180 STUB FLIP.
///      Old code derived the rest plane normal from the hinge axis, but the runtime
///      normal from geometry (Cross(chord, bend)). On a mirrored rig those disagree
///      in sign on ONE side, rolling that stub by 180. Now BOTH are computed with
///      the SAME geometric formula, so they agree by construction on every leg.
///
///   2. HINGE AXIS SIGN is now AUTO-DETECTED per joint (dot against the rest plane
///      normal). Left and right legs can share the same hingeAxisLocal value in the
///      inspector — no manual negation, no per-side prefab tweaking.
///
///   3. FOOT ARTICULATION is anchored at rest AND normalized over the leg's ACTUAL
///      working span. At restReach the foot sits at its authored angle; extending
///      toward maxReach straightens it, compressing toward minReach tucks it.
///      Crucially, extension is measured from restReach (NOT minReach): a spider's
///      rest leg is already ~85-90% extended, so normalizing over the full
///      anatomical range flattens the response and the foot looks RIGID.
///      Knobs: straightenDegrees / tuckDegrees / extendSensitivity.
///
///   Bonus: the knee BEND SIDE is auto-detected from the rest pose, so knee-up or
///   knee-down rigs both reproduce correctly.
///
/// HIERARCHY:  stub -> joints[0] femur -> joints[1] tibia -> joints[2] tarsus -> joints[3] tip
///
/// Run in LateUpdate, after body movement and foot-target placement.
/// </summary>
[DisallowMultipleComponent]
public class SpiderLegIK : MonoBehaviour
{
    [Header("Rig (parented: stub -> joints[0..3])")]
    public Transform stub;
    [Tooltip("0=femur, 1=tibia, 2=tarsus (hinges), 3=foot tip (leaf).")]
    public Transform[] joints = new Transform[4];

    [Header("Targets")]
    public Transform target;
    [Tooltip("Optional bend hint. If null, worldBendAxis is used.")]
    public Transform pole;
    [Tooltip("Fallback knee direction (world). Up = knees bend upward.")]
    public Vector3 worldBendAxis = Vector3.up;

    [Header("Hinge")]
    [Tooltip("Local axis the joints bend about. The SIGN is auto-detected per joint, " +
             "so the same value works on both left and right legs.")]
    public Vector3 hingeAxisLocal = new Vector3(0f, 0f, 1f);

    [Header("Foot articulation (anchored at rest)")]
    [Tooltip("Degrees the foot STRAIGHTENS (toward the leg chord) at full extension. " +
             "Rest angle is captured automatically. e.g. rest -50 + straighten 45 => -5 fully extended. " +
             "RAISE THIS if the foot looks rigid.")]
    public float straightenDegrees = 45f;
    [Tooltip("Degrees the foot TUCKS further at full compression.")]
    public float tuckDegrees = 20f;
    [Tooltip("Easing shape for the articulation (0..1 -> 0..1).")]
    public AnimationCurve footResponse = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [Tooltip(">1 = foot straightens sooner / more aggressively over the extension range. " +
             "RAISE THIS if the foot still looks rigid during walking.")]
    public float extendSensitivity   = 1f;
    [Tooltip(">1 = foot tucks sooner over the compression range.")]
    public float compressSensitivity = 1f;
    [Tooltip("Lower bound for the compression range, as a fraction of full leg length.")]
    [Range(0f, 1f)] public float minReachFraction = 0.25f;

    [Header("Debug")]
    public bool drawGizmos = true;
    public bool logCalibration = false;

    // ---- cached rest data ----
    float l0, l1, l2, fullLength, minReach, maxReach;
    Quaternion stubAlignOffset;
    Quaternion[] jointRestLocal = new Quaternion[3];
    Vector3[]    hingeSigned    = new Vector3[3];   // hinge axis, sign-corrected per joint
    float ra0, ra1, ra2;                            // rest hinge angles (vs parent bone)
    float restFootAngle;                            // rest tarsus angle measured off the chord
    float restFootSign;                             // sign of restFootAngle (mirror-safe)
    float restReach;                                // root->tip distance at rest (THE anchor)
    float restKneeSign;                             // which side the knee bends at rest
    bool ready;

    Vector3 sRoot, sP1, sP2, sTip, sAnkle;

    void Awake()      { CaptureRest(); }
    void OnValidate() { if (Application.isPlaying) CaptureRest(); }

    [ContextMenu("Capture Rest Pose")]
    public void CaptureRest()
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
            Debug.LogWarning($"{name}: zero-length bone. Assign the leg in a spread rest pose.", this);
            return;
        }
        maxReach = fullLength * 0.999f;
        minReach = Mathf.Max(0.01f, fullLength * minReachFraction);

        // --- Rest plane, built with the SAME formula Solve() uses (fix #1) ---
        Vector3 restChord = (r3 - r0).normalized;
        Vector3 restBend  = BendDir(r0, restChord);
        Vector3 restN     = Vector3.Cross(restChord, restBend).normalized;

        // --- Hinge axis sign, auto-detected per joint (fix #2) ---
        // Probed by actually rotating the joint: under negative-scale parents (e.g. Blender
        // imports) transform.rotation/TransformDirection report the axis flipped.
        Vector3 hLocal = hingeAxisLocal.normalized;
        for (int i = 0; i < 3; i++)
        {
            Quaternion q = joints[i].localRotation;
            Vector3 before = joints[i + 1].position - joints[i].position;
            joints[i].localRotation = q * Quaternion.AngleAxis(1f, hLocal);
            Vector3 after = joints[i + 1].position - joints[i].position;
            joints[i].localRotation = q;
            hingeSigned[i] = (Vector3.SignedAngle(before, after, restN) < 0f) ? -hLocal : hLocal;
        }

        // --- Stub offset: reproduces the rest stub rotation exactly at rest ---
        stubAlignOffset = Quaternion.Inverse(Quaternion.LookRotation(restChord, restN)) * stub.rotation;

        for (int i = 0; i < 3; i++) jointRestLocal[i] = joints[i].localRotation;

        // --- Rest hinge angles, each relative to its parent bone, about restN ---
        Vector3 rd0 = (r1 - r0).normalized, rd1 = (r2 - r1).normalized, rd2 = (r3 - r2).normalized;
        ra0 = Vector3.SignedAngle(restChord, rd0, restN);
        ra1 = Vector3.SignedAngle(rd0, rd1, restN);
        ra2 = Vector3.SignedAngle(rd1, rd2, restN);

        // --- Knee side at rest (bonus: supports knee-up and knee-down rigs) ---
        restKneeSign = Mathf.Sign(Vector3.Dot(rd0, restBend));
        if (Mathf.Approximately(restKneeSign, 0f)) restKneeSign = 1f;

        // --- Rest foot angle + THE REST REACH ANCHOR (fix #3) ---
        // restReach is the anchor the articulation is measured from. Normalizing from
        // HERE (not from minReach) is what keeps the foot responsive: a spider's rest
        // leg is already ~85-90% extended, so the useful span is restReach..maxReach,
        // which is a thin sliver of the full anatomical range.
        restFootAngle = Vector3.SignedAngle(restChord, rd2, restN);
        restFootSign  = Mathf.Sign(restFootAngle);
        if (Mathf.Approximately(restFootSign, 0f)) restFootSign = 1f;
        restReach     = Vector3.Distance(r0, r3);

        ready = true;

        if (logCalibration)
            Debug.Log($"{name}: restFootAngle={restFootAngle:F1} kneeSign={restKneeSign} " +
                      $"restReach={restReach:F3} of full={fullLength:F3} " +
                      $"({(restReach / fullLength * 100f):F0}% extended at rest) " +
                      $"extendSpan={(maxReach - restReach):F3}", this);
    }

    // Bend direction (knee side), perpendicular to the chord. Same in capture and solve.
    Vector3 BendDir(Vector3 root, Vector3 chordDir)
    {
        Vector3 poleDir = pole ? (pole.position - root) : worldBendAxis;
        Vector3 b = Vector3.ProjectOnPlane(poleDir, chordDir);
        if (b.sqrMagnitude < 1e-6f) b = Vector3.ProjectOnPlane(Vector3.up,    chordDir);
        if (b.sqrMagnitude < 1e-6f) b = Vector3.ProjectOnPlane(Vector3.right, chordDir);
        return b.normalized;
    }

    bool Valid() => stub && joints != null && joints.Length == 4 &&
                    joints[0] && joints[1] && joints[2] && joints[3] && target;

    void LateUpdate()
    {
        if (!ready) { CaptureRest(); if (!ready) return; }
        Solve();
    }

    public void Solve()
    {
        Vector3 root      = joints[0].position;
        Vector3 targetPos = target.position;

        Vector3 toTarget = targetPos - root;
        if (toTarget.sqrMagnitude < 1e-8f) return;
        Vector3 chordDir = toTarget.normalized;

        // ---- Plane (identical formula to CaptureRest) ------------------------
        Vector3 bendDir = BendDir(root, chordDir);
        Vector3 n       = Vector3.Cross(chordDir, bendDir).normalized;

        // ---- Foot angle: anchored at rest, normalized over the ACTUAL span ----
        // At reach == restReach the foot sits at its AUTHORED angle (rest preserved).
        // Extending toward maxReach straightens it; compressing toward minReach tucks it.
        // Both ranges are measured FROM REST, so the response fills the band the leg
        // really uses instead of being flattened across the full anatomical range.
        float reach = toTarget.magnitude;
        float footAngle;

        if (reach >= restReach)
        {
            float span = Mathf.Max(1e-4f,
                (maxReach - restReach) / Mathf.Max(0.01f, extendSensitivity));
            float e = footResponse.Evaluate(Mathf.Clamp01((reach - restReach) / span));
            footAngle = restFootAngle - restFootSign * straightenDegrees * e;   // toward the chord
        }
        else
        {
            float span = Mathf.Max(1e-4f,
                (restReach - minReach) / Mathf.Max(0.01f, compressSensitivity));
            float c = footResponse.Evaluate(Mathf.Clamp01((restReach - reach) / span));
            footAngle = restFootAngle + restFootSign * tuckDegrees * c;         // away from the chord
        }

        Vector3 footDir = Quaternion.AngleAxis(footAngle, n) * chordDir;
        Vector3 ankle   = targetPos - footDir * l2;

        // ---- Analytic two-bone: root -> ankle -------------------------------
        Vector3 toAnkle  = ankle - root;
        float    a       = toAnkle.magnitude;
        Vector3 ankleDir = (a > 1e-6f) ? toAnkle / a : chordDir;

        float aClamped = Mathf.Clamp(a, Mathf.Abs(l0 - l1) + 1e-4f, (l0 + l1) - 1e-4f);   // clamp 1
        Vector3 ankleClamped = root + ankleDir * aClamped;

        float cos0 = (l0 * l0 + aClamped * aClamped - l1 * l1) / (2f * l0 * aClamped);
        cos0 = Mathf.Clamp(cos0, -1f, 1f);                                                 // clamp 2
        float angle0 = Mathf.Acos(cos0) * Mathf.Rad2Deg;

        // Knee on the same side it was authored on.
        Vector3 bone0Dir = Quaternion.AngleAxis(angle0, n) * ankleDir;
        if (Mathf.Sign(Vector3.Dot(bone0Dir, bendDir)) != restKneeSign)
            bone0Dir = Quaternion.AngleAxis(-angle0, n) * ankleDir;

        Vector3 p1  = root + bone0Dir * l0;
        Vector3 p2  = ankleClamped;
        Vector3 tip = p2 + footDir * l2;

        // ---- Decompose into stub rotation + 1-DOF hinges ---------------------
        Vector3 cd0 = bone0Dir, cd1 = (p2 - p1).normalized, cd2 = footDir;
        float a0 = Vector3.SignedAngle(chordDir, cd0, n);
        float a1 = Vector3.SignedAngle(cd0, cd1, n);
        float a2 = Vector3.SignedAngle(cd1, cd2, n);

        stub.rotation = Quaternion.LookRotation(chordDir, n) * stubAlignOffset;

        joints[0].localRotation = jointRestLocal[0] * Quaternion.AngleAxis(a0 - ra0, hingeSigned[0]);
        joints[1].localRotation = jointRestLocal[1] * Quaternion.AngleAxis(a1 - ra1, hingeSigned[1]);
        joints[2].localRotation = jointRestLocal[2] * Quaternion.AngleAxis(a2 - ra2, hingeSigned[2]);

        sRoot = root; sP1 = p1; sP2 = p2; sTip = tip; sAnkle = ankle;
    }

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

/*
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SpiderLegIK : MonoBehaviour
{
    [SerializeField] float[] length;
    [SerializeField] float[] Obtainedlength;
    [SerializeField] GameObject[] Points;   
    [SerializeField] Vector3[] PointsPos;

    [SerializeField] int iterations;
    [SerializeField] int itercounts;
    [SerializeField] float Tolerance;
    [SerializeField] float DistFG;

    [SerializeField] GameObject startpoint;
    [SerializeField] public Vector3 goalpoint;
    [SerializeField] public GameObject GoalObject;
    [SerializeField] public GameObject RefAxis;

    [SerializeField] float dummyangle;
    [SerializeField] float[] CurrAngles;
    [SerializeField] float[] ConstraintAngle;
    [SerializeField] float[] ObtainedAngle;
    [SerializeField] Vector3[] InitialPoints;
    [SerializeField] Vector3[] dash;
    [SerializeField] Vector3[] ddash;


    [Header("Obj Tracking")]
    [SerializeField] float interval;
    [SerializeField] float counter;
    [SerializeField] Vector3 laststartpos;
    [SerializeField] Vector3 lastendpos;

    private void Awake()
    {
        goalpoint = GoalObject.transform.position;
        laststartpos = startpoint.transform.position;
        lastendpos = goalpoint;
        for (int i = 0; i < Points.Length; i++)
        {
            PointsPos[i] = Points[i].transform.position;
        }
        for (int i = 0; i < length.Length; i++)
        {
            length[i] = Vector3.Distance(PointsPos[i], PointsPos[i + 1]);
        }
    }
    // Problem with angle calculation
    private void Start()
    {
        itercounts = 0;
        if (goalpoint != Vector3.zero)
        {
            //performik();
        }
        DistFG = Vector3.Distance(goalpoint, ddash[3]);

        Vector3 direction = goalpoint - transform.position;
        direction.y = 0;
        if (direction.magnitude > 0)
        {
            Quaternion initialRotation = transform.rotation;
            Quaternion rotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.Euler(initialRotation.eulerAngles.x, rotation.eulerAngles.y - 90, initialRotation.eulerAngles.z); //Use this for spider
            //transform.rotation = Quaternion.Euler(initialRotation.eulerAngles.x, rotation.eulerAngles.y, initialRotation.eulerAngles.z); // This for Experimenting
        }

        //---------------------------------------------------------------

        // 70 - 110

        
        for (int j = 0; j < Points.Length; j++)
        {
            InitialPoints[j] = Points[j].transform.position;
        }
        itercounts++;
        
        

        // dash[3] = goalpoint;
        // RefAxis.transform.position = InitialPoints[2];
        // (dummyangle, dash[3]) = fwdvecrotator(ConstraintAngle[2], InitialPoints[2], dash[3], CurrAngles[1]);

        

        // dash[2] = dash[3] - (dash[3] - InitialPoints[2]).normalized * length[2];
        // RefAxis.transform.position = InitialPoints[1];
        // (dummyangle, dash[2]) = backvecrotator(ConstraintAngle[1], InitialPoints[1], dash[2], dash[3], CurrAngles[1]);

        
        // dash[1] = dash[2] - (dash[2] - InitialPoints[1]).normalized * length[1];
        // RefAxis.transform.position = InitialPoints[0];
        // (dummyangle, dash[1]) = backvecrotator(ConstraintAngle[0], InitialPoints[0], dash[1], dash[2], 0);
        // dash[0] = dash[1] - (dash[1] - InitialPoints[0]).normalized * length[0];

        // RefAxis.transform.position = InitialPoints[0];
        // CurrAngles[0] = Vector3.SignedAngle(dash[1] - dash[0], RefAxis.transform.forward, RefAxis.transform.right);
        // RefAxis.transform.position = InitialPoints[1];
        // CurrAngles[1] = Vector3.SignedAngle(dash[2] - dash[1], RefAxis.transform.forward, RefAxis.transform.right) - CurrAngles[0];
        // RefAxis.transform.position = InitialPoints[2];
        // CurrAngles[2] = Vector3.SignedAngle(dash[3] - dash[2], RefAxis.transform.forward, RefAxis.transform.right) - CurrAngles[1];
        
        
        

        // //---------------------------------------------------------------

        
        // ddash[0] = InitialPoints[0];
        // RefAxis.transform.position = ddash[0];
        // ddash[1] = ddash[0] - ((ddash[0] - dash[1]).normalized * length[0]);
        // RefAxis.transform.position = ddash[0];
        // (dummyangle, ddash[1]) = fwdvecrotator(ConstraintAngle[0], ddash[0], ddash[1], 0);

        // ddash[2] = ddash[1] - ((ddash[1] - dash[2]).normalized * length[1]);
        // RefAxis.transform.position = ddash[1];
        // (dummyangle, ddash[2]) = fwdvecrotator(ConstraintAngle[1], ddash[1], ddash[2], CurrAngles[0]);

        // ddash[3] = ddash[2] - ((ddash[2] - dash[3]).normalized * length[2]);
        // RefAxis.transform.position = ddash[2];
        // (dummyangle, ddash[3]) = fwdvecrotator(ConstraintAngle[2], ddash[2], ddash[3], CurrAngles[1]);

        // RefAxis.transform.position = InitialPoints[0];
        // CurrAngles[0] = Vector3.SignedAngle(ddash[1] - ddash[0], RefAxis.transform.forward, RefAxis.transform.right);
        // //Points[0].transform.Rotate(0, 0, CurrAngles[0], Space.Self);
        // RefAxis.transform.position = InitialPoints[1];
        // CurrAngles[1] = Vector3.SignedAngle(ddash[2] - ddash[1], RefAxis.transform.forward, RefAxis.transform.right) - CurrAngles[0];
        // //Points[1].transform.Rotate(0, 0, CurrAngles[1], Space.Self);
        // RefAxis.transform.position = InitialPoints[2];
        // CurrAngles[2] = Vector3.SignedAngle(ddash[3] - ddash[2], RefAxis.transform.forward, RefAxis.transform.right) - CurrAngles[1];
        // //Points[2].transform.Rotate(0, 0, CurrAngles[2], Space.Self);
        

    }


    void performik()
    {
        for (int j = 0; j < Points.Length; j++)
        {
            InitialPoints[j] = Points[j].transform.position;
        }
        itercounts++;

        Vector3 direction = goalpoint - transform.position;
        direction.y = 0;
        if (direction.magnitude > 0)
        {
            Quaternion initialRotation = transform.rotation;
            Quaternion rotation = Quaternion.LookRotation(direction);
            //transform.rotation = Quaternion.Euler(initialRotation.eulerAngles.x, rotation.eulerAngles.y - 90, initialRotation.eulerAngles.z); //Use this for spider
            transform.rotation = Quaternion.Euler(initialRotation.eulerAngles.x, rotation.eulerAngles.y, initialRotation.eulerAngles.z); // This for Experimenting
        }

        dash[3] = goalpoint;
        RefAxis.transform.position = InitialPoints[2];
        (dummyangle, dash[3]) = fwdvecrotator(ConstraintAngle[2], InitialPoints[2], dash[3],CurrAngles[1]);


        for (int j = 2; j >= 0; j--)
        {
            dash[j] = dash[j + 1] - (dash[j + 1] - InitialPoints[j]).normalized * length[j];
            if (j == 2)
            {
                RefAxis.transform.position = InitialPoints[j - 1];
                (dummyangle, dash[j]) = backvecrotator(ConstraintAngle[j-1], InitialPoints[j-1], dash[j], dash[j+1], CurrAngles[j-1]);
            }
            else if (j == 1)
            {
                RefAxis.transform.position = InitialPoints[j - 1];
                (dummyangle, dash[j]) = backvecrotator(ConstraintAngle[j - 1], InitialPoints[j - 1], dash[j], dash[j + 1], 0);
            }
        }

        ddash[0] = startpoint.transform.position;
        //ddash[0] = vecrotator(ConstraintAngle[0], ddash[0], dash[1]);

        for (int j = 1; j < ddash.Length; j++)
        {
            ddash[j] = ddash[j - 1] + ((ddash[j-1] - dash[j]).normalized * length[j - 1]);
            if (j == 1)
            {
                RefAxis.transform.position = dash[j + 1];
                (dummyangle, ddash[j]) = fwdvecrotator(ConstraintAngle[j-1], ddash[j-1], ddash[j], 0);
            }
            else
            {
                RefAxis.transform.position = dash[j + 1];
                (dummyangle, ddash[j]) = fwdvecrotator(ConstraintAngle[j - 1], ddash[j - 1], ddash[j], CurrAngles[j-2]);
            }
            
            // do
            // {
            //     ddash[j] = ddash[j - 1] + ((dash[j] - InitialPoints[j - 1]).normalized * length[j - 1]);
            // }
            // while (Vector3.Distance(ddash[j], ddash[j - 1]) > 2.9f && Vector3.Distance(ddash[j], ddash[j - 1]) > 3.1f);
            // //Use for spider 
            
        }

        RefAxis.transform.position = InitialPoints[0];
        CurrAngles[0] = Vector3.SignedAngle(ddash[1] - ddash[0], RefAxis.transform.forward, RefAxis.transform.right);
        //Points[0].transform.Rotate(0, 0, CurrAngles[0], Space.Self);
        RefAxis.transform.position = InitialPoints[1];
        CurrAngles[1] = Vector3.SignedAngle(ddash[2] - ddash[1], RefAxis.transform.forward, RefAxis.transform.right) - CurrAngles[0];
        //Points[1].transform.Rotate(0, 0, CurrAngles[1], Space.Self);
        RefAxis.transform.position = InitialPoints[2];
        CurrAngles[2] = Vector3.SignedAngle(ddash[3] - ddash[2], RefAxis.transform.forward, RefAxis.transform.right) - CurrAngles[1];
        //Points[2].transform.Rotate(0, 0, CurrAngles[2], Space.Self);

        DistFG = Vector3.Distance(goalpoint, ddash[3]);

        if (DistFG > Tolerance && itercounts < iterations)
        {

            for (int j = 0; j < ddash.Length; j++)
            {
                InitialPoints[j] = ddash[j];
            }

            //performik();
        }
        else
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 dir = ddash[i + 1] - ddash[i];
                if (dir.magnitude > 0)
                {
                    dir.Normalize();
                    Quaternion rot = Quaternion.FromToRotation(Vector3.right, dir);
                    Points[i].transform.rotation = rot;
                }
            }
            lastendpos = goalpoint;
            laststartpos = startpoint.transform.position;
        }
    }
    
    

    (float, Vector3) fwdvecrotator(float maxangle, Vector3 p1, Vector3 p2, float prevangle)
    {
        Vector3 p2Offset = p2 - p1;
        float MesurAngle = Vector3.SignedAngle(p2Offset, RefAxis.transform.forward, RefAxis.transform.right) - prevangle;
        float Anglediff;
        if (MesurAngle > maxangle)
        {
            Anglediff = MesurAngle - maxangle;
            Quaternion rotation = Quaternion.AngleAxis(Anglediff, RefAxis.transform.right);
            Vector3 rotatedOffset = p1 + (rotation * p2Offset);
            return (Anglediff, rotatedOffset);
        }
        else if (MesurAngle < 0)
        {
            Quaternion rotation = Quaternion.AngleAxis(MesurAngle, RefAxis.transform.right);
            Vector3 rotatedOffset = p1 + (rotation * p2Offset);
            return (0, rotatedOffset);
        }
        else
        {
            return (MesurAngle, p2);
        }
    }

    (float, Vector3) backvecrotator(float maxangle, Vector3 p1, Vector3 p2,Vector3 p3 , float prevangle)
    {
        Vector3 p2Offset = p2 - p1;
        float MesurAngle = Vector3.SignedAngle(p2Offset, RefAxis.transform.forward, RefAxis.transform.right) - prevangle;
        float Anglediff;
        if (MesurAngle > maxangle)
        {
            Anglediff = MesurAngle - maxangle;
            Quaternion rotation = Quaternion.AngleAxis(Anglediff, RefAxis.transform.right);
            Vector3 rotatedOffset = p1 + (rotation * p2Offset);
            return (Anglediff, rotatedOffset);
        }
        else if (MesurAngle < 0)
        {
            float projdis = Vector3.Dot(p3 - RefAxis.transform.position, RefAxis.transform.forward);
            Vector3 projpos = RefAxis.transform.forward * projdis + RefAxis.transform.position;
            float b = Vector3.Distance(projpos, p3);
            float c = Mathf.Sqrt((6 * 6) - (b * b));
            Vector3 targetPosition = projpos + ((RefAxis.transform.position - projpos).normalized * c);
            return (0, targetPosition);
        }
        else
        {      
            return (MesurAngle, p2);
        }
    }   

    void Update()
    {
        goalpoint = GoalObject.transform.position;

        //CurrAngles[2] = CurrAngles[2] - CurrAngles[1];
        //CurrAngles[1] = CurrAngles[1] - CurrAngles[0];

        for (int i = 0; i < Points.Length; i++)
        {
            PointsPos[i] = Points[i].transform.position;
        }
        for (int i = 0; i < Points.Length - 1; i++)
        {
            Obtainedlength[i] = Vector3.Distance(PointsPos[i], PointsPos[i + 1]);
        }
        if (Vector3.Distance(lastendpos, goalpoint) > 0f || Vector3.Distance(laststartpos, startpoint.transform.position) > 0f)
        {
            itercounts = 0;
            //performik();
        }
        for (int i = 0; i < Points.Length - 1; i++)
        {
            RefAxis.transform.position = PointsPos[i];
            ObtainedAngle[i] = Vector3.SignedAngle(PointsPos[i + 1] - PointsPos[i], RefAxis.transform.right, RefAxis.transform.forward);
        }
    }
}
*/
