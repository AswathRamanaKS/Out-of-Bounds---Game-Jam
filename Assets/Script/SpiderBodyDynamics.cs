using UnityEngine;

/// <summary>
/// Spider BODY DYNAMICS — the "weight" layer. Sits on a BODY transform that is a
/// CHILD of the transform your movement script drives.
///
///     SpiderRoot      <- movement script + SpiderGait   (gait.body = SpiderRoot)
///       └ Body        <- THIS COMPONENT   (mesh + leg stubs parented here)
///           └ stub -> femur -> tibia -> tarsus -> tip   (SpiderLegIK)
///
/// Why a child? This writes localPosition/localRotation. If it wrote to the same
/// transform your mover drives, the sway offset would feed back into locomotion and
/// accumulate. As a child, the mover stays clean and the body floats on top of it.
///
/// WHAT IT DOES (in rough order of how much each one buys you):
///
///  1. SETTLE  — body rides at a fixed height above the AVERAGE OF THE PLANTED FEET.
///               As the support shifts, the body sinks and rises with it. This is
///               most of "weight". Nothing else matters as much.
///  2. TILT    — least-squares plane fit through the planted feet gives the body its
///               pitch/roll, so it leans into slopes and into its own stance.
///  3. SWAY    — gait-synced rocking. Group 0 swings -> body shifts/rolls one way;
///               group 1 swings -> the other way. They alternate, so the body rocks
///               at the step frequency. This is the visible "swaying".
///  4. BOB     — small rise through each swing, settle at the plant (push-off).
///  5. LEAN    — pitches into acceleration.
///  6. NOISE   — Perlin micro-motion so nothing is ever perfectly still or periodic.
///
/// Everything is AUTO-CALIBRATED from the authored rest pose at Start: ride height,
/// rest tilt, and the body's base local pose. So at rest it reproduces exactly the
/// pose you built, and all motion is a damped deviation from it. All damping is
/// frame-rate independent.
///
/// Reads planted-foot state straight off SpiderGait — no changes needed there.
/// Runs BEFORE SpiderLegIK (execution order -10) so the legs solve to the settled body.
/// </summary>
[DefaultExecutionOrder(-10)]
[DisallowMultipleComponent]
public class SpiderBodyDynamics : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The gait driving the legs. Planted-foot state is read from it.")]
    public SpiderGait gait;
    [Tooltip("The transform your movement script drives. Defaults to this body's parent.")]
    public Transform mover;

    [Header("1. Settle (weight on the planted feet)")]
    [Tooltip("How fast the body settles onto its support. Lower = heavier / more sag.")]
    public float settleDamping = 8f;
    [Tooltip("0 = ignore foot height, 1 = fully follow the planted-feet average.")]
    [Range(0f, 1f)] public float settleAmount = 1f;

    [Header("2. Tilt (lean into the stance / terrain)")]
    [Range(0f, 1f)] public float tiltAmount = 0.7f;
    [Tooltip("Degrees. Caps how far the body can pitch/roll off its rest attitude.")]
    public float maxTilt = 18f;
    public float tiltDamping = 6f;

    [Header("3. Sway (gait-synced rocking) — THE MAIN KNOB")]
    [Tooltip("Lateral shift, in world units, as the groups alternate. Start small: 0.02-0.08.")]
    public float swayDistance = 0.04f;
    [Tooltip("Body roll, in degrees, that accompanies the shift. Negate to rock the other way.")]
    public float swayRollDegrees = 3.5f;
    [Tooltip("How quickly the rock follows the gait. Lower = looser, more lag, more weight.")]
    public float swayDamping = 5f;

    [Header("4. Bob (push-off through each swing)")]
    public float bobHeight = 0.025f;

    [Header("5. Lean into acceleration")]
    [Tooltip("Degrees of forward pitch per unit of speed. Negate to lean back.")]
    public float leanPerSpeed = 1.5f;
    public float maxLean = 7f;

    [Header("6. Micro-noise (never perfectly still)")]
    public float noiseAmount = 0.006f;
    public float noiseRollDegrees = 0.8f;
    public float noiseSpeed = 0.5f;

    [Header("Speed scaling")]
    [Tooltip("Speed at which sway/bob/lean reach full strength. Below this they fade out, " +
             "so a standing spider sits still (minus the noise).")]
    public float fullEffectSpeed = 1.2f;

    [Header("Debug")]
    public bool drawGizmos = false;

    // ---- rest calibration ----
    Vector3    baseLocalPos;
    Quaternion baseLocalRot;
    float      restCentroidLocalY;
    Vector3    restLocalNormal = Vector3.up;
    bool       ready;

    // ---- runtime state ----
    float   swaySign;          // damped, alternates with the gait
    float   speedSmooth;
    Vector3 lastMoverPos;
    float   noiseSeed;
    Vector3 dbgCentroid;
    Vector3 dbgNormal;

    void Start()
    {
        if (!mover) mover = transform.parent;
        if (!gait)  gait  = GetComponentInParent<SpiderGait>();
        if (!mover || !gait)
        {
            Debug.LogError($"{name}: needs a SpiderGait and a parent 'mover' transform. " +
                           "This component must sit on a CHILD of the transform your movement " +
                           "script drives.", this);
            enabled = false;
            return;
        }

        baseLocalPos = transform.localPosition;
        baseLocalRot = transform.localRotation;
        lastMoverPos = mover.position;
        noiseSeed    = Random.value * 100f;

        // Calibrate ride height + rest attitude from the authored stance.
        if (GetSupport(out Vector3 centroid, out Vector3 normalLocal))
        {
            restCentroidLocalY = mover.InverseTransformPoint(centroid).y;
            restLocalNormal    = normalLocal;
        }
        else
        {
            restCentroidLocalY = mover.InverseTransformPoint(transform.position).y - 1f;
        }

        ready = true;
    }

    void LateUpdate()
    {
        if (!ready) return;

        float dt = Time.deltaTime;
        if (dt < 1e-6f) return;

        // ---- speed (drives how strongly sway/bob/lean express) ----
        Vector3 v = (mover.position - lastMoverPos) / dt;
        lastMoverPos = mover.position;
        v.y = 0f;
        speedSmooth = Mathf.Lerp(speedSmooth, v.magnitude, 1f - Mathf.Exp(-8f * dt));
        float speedFactor = Mathf.Clamp01(speedSmooth / Mathf.Max(0.01f, fullEffectSpeed));
        if (gait.flowingGait)
            speedFactor = Mathf.Max(speedFactor, Mathf.Clamp01(Mathf.Abs(gait.AngularSpeed) / 55f));

        // ---- 3. sway: which group is in the air right now? ----
        // Groups alternate, so this sign flips every step -> the body rocks in time.
        int   swinging     = SwingingGroup();
        float swayTarget   = (swinging < 0) ? 0f : (swinging == 0 ? 1f : -1f);
        swaySign = Mathf.Lerp(swaySign, swayTarget * speedFactor,
                              1f - Mathf.Exp(-swayDamping * dt));

        // ---- 4. bob: rise through the swing, settle at the plant ----
        float bob = Mathf.Sin(SwingProgress() * Mathf.PI) * bobHeight * speedFactor;

        // ---- 1 & 2. settle + tilt onto the planted feet ----
        float      desiredY     = baseLocalPos.y;
        Quaternion tiltDelta    = Quaternion.identity;

        if (GetSupport(out Vector3 centroid, out Vector3 normalLocal))
        {
            float centroidLocalY = mover.InverseTransformPoint(centroid).y;
            // Follow CHANGES in support height, relative to rest. Auto-calibrated ride height.
            desiredY = baseLocalPos.y + (centroidLocalY - restCentroidLocalY) * settleAmount;

            Quaternion full = Quaternion.FromToRotation(restLocalNormal, normalLocal);
            tiltDelta = Quaternion.Slerp(Quaternion.identity, full, tiltAmount);
            tiltDelta = ClampAngle(tiltDelta, maxTilt);
        }

        // ---- 5. lean into acceleration ----
        float leanDeg = Mathf.Clamp(speedSmooth * leanPerSpeed, -maxLean, maxLean);

        // ---- 6. micro-noise ----
        float t  = Time.time * noiseSpeed;
        float n1 = (Mathf.PerlinNoise(noiseSeed,        t) - 0.5f) * 2f;
        float n2 = (Mathf.PerlinNoise(noiseSeed + 13f,  t) - 0.5f) * 2f;
        float n3 = (Mathf.PerlinNoise(noiseSeed + 27f,  t) - 0.5f) * 2f;
        float noiseScale = 0.35f + 0.65f * speedFactor;   // subtle at rest, alive when moving

        // ---- compose target local pose ----
        Vector3 desiredPos = new Vector3(
            baseLocalPos.x + swaySign * swayDistance + n1 * noiseAmount * noiseScale,
            desiredY       + bob                     + n2 * noiseAmount * noiseScale,
            baseLocalPos.z                           + n3 * noiseAmount * noiseScale);

        Quaternion desiredRot =
            baseLocalRot
            * tiltDelta
            * Quaternion.AngleAxis(leanDeg, Vector3.right)                                  // pitch
            * Quaternion.AngleAxis(swaySign * swayRollDegrees +
                                   n3 * noiseRollDegrees * noiseScale, Vector3.forward);    // roll

        if (gait.flowingGait)
        {
            // A small lean follows the load of the turn; damping gives the abdomen lag.
            float turnLean = Mathf.Clamp(gait.AngularSpeed / 55f, -1f, 1f) * 2f;
            desiredRot *= Quaternion.AngleAxis(-turnLean, Vector3.forward);
        }

        // ---- damped, frame-rate independent ----
        float kPos = 1f - Mathf.Exp(-settleDamping * dt);
        float kRot = 1f - Mathf.Exp(-tiltDamping   * dt);
        transform.localPosition = Vector3.Lerp(transform.localPosition, desiredPos, kPos);
        transform.localRotation = Quaternion.Slerp(transform.localRotation, desiredRot, kRot);
    }

    /// <summary>
    /// Centroid + least-squares plane normal (in MOVER-LOCAL space) through the
    /// currently PLANTED feet. Falls back to all feet if somehow none are planted.
    /// </summary>
    bool GetSupport(out Vector3 centroid, out Vector3 normalLocal)
    {
        centroid    = Vector3.zero;
        normalLocal = Vector3.up;
        if (gait == null || gait.legs == null || gait.legs.Length == 0) return false;

        // Collect planted feet (fall back to all if none).
        int n = 0;
        Vector3 sum = Vector3.zero;
        foreach (var leg in gait.legs)
        {
            if (leg == null || leg.target == null) continue;
            if (leg.stepping) continue;
            sum += leg.footPos; n++;
        }
        if (n == 0)
        {
            foreach (var leg in gait.legs)
            {
                if (leg == null || leg.target == null) continue;
                sum += leg.footPos; n++;
            }
        }
        if (n == 0) return false;

        centroid = sum / n;
        dbgCentroid = centroid;

        // Least-squares fit  y = a*x + b*z  over mover-local, centroid-relative coords.
        float sxx = 0f, szz = 0f, sxz = 0f, sxy = 0f, szy = 0f;
        Vector3 cLocal = mover.InverseTransformPoint(centroid);
        foreach (var leg in gait.legs)
        {
            if (leg == null || leg.target == null) continue;
            if (n > 0 && leg.stepping && HasPlanted()) continue;

            Vector3 p = mover.InverseTransformPoint(leg.footPos) - cLocal;
            sxx += p.x * p.x; szz += p.z * p.z; sxz += p.x * p.z;
            sxy += p.x * p.y; szy += p.z * p.y;
        }

        float det = sxx * szz - sxz * sxz;
        if (Mathf.Abs(det) > 1e-6f)
        {
            float a = ( szz * sxy - sxz * szy) / det;
            float b = ( sxx * szy - sxz * sxy) / det;
            normalLocal = new Vector3(-a, 1f, -b).normalized;   // plane normal, mover-local
        }
        dbgNormal = mover.TransformDirection(normalLocal);
        return true;
    }

    bool HasPlanted()
    {
        foreach (var leg in gait.legs)
            if (leg != null && leg.target != null && !leg.stepping) return true;
        return false;
    }

    int SwingingGroup()
    {
        foreach (var leg in gait.legs)
            if (leg != null && leg.target != null && leg.stepping) return leg.group;
        return -1;
    }

    float SwingProgress()
    {
        foreach (var leg in gait.legs)
            if (leg != null && leg.target != null && leg.stepping) return Mathf.Clamp01(leg.stepT);
        return 0f;
    }

    // Clamp a rotation to a maximum angle.
    static Quaternion ClampAngle(Quaternion q, float maxDeg)
    {
        q.ToAngleAxis(out float angle, out Vector3 axis);
        if (angle > 180f) angle -= 360f;
        angle = Mathf.Clamp(angle, -maxDeg, maxDeg);
        return Quaternion.AngleAxis(angle, axis);
    }

    void OnDrawGizmos()
    {
        if (!drawGizmos || !Application.isPlaying || !ready) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(dbgCentroid, 0.08f);
        Gizmos.DrawLine(dbgCentroid, dbgCentroid + dbgNormal * 0.6f);
    }
}
