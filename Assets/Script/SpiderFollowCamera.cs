using UnityEngine;

/// <summary>
/// SpiderFollowCamera
/// ------------------
/// A cinematic third-person follow camera for a procedurally animated character
/// (built with a spider in mind, but works for any critter/biped).
///
/// Design goals:
///   * Smoothly trails the target from behind and slightly above.
///   * Keeps the target framed while orbiting to match its heading/facing.
///   * Adds *subtle* procedural motion (sway, bob, micro-shake) from layered
///     Perlin noise, scaled by movement speed, so the rig feels alive without
///     inducing motion sickness.
///   * Uses critically-damped smoothing (SmoothDamp) plus frame-rate-independent
///     exponential smoothing, so it reads as a lightweight physical rig with a
///     little inertia rather than being rigidly locked to the target.
///
/// Attach this to the Camera. Assign 'target' to the spider's body/root transform.
/// Runs in LateUpdate so it reads the target's final, post-animation pose.
/// </summary>
[DisallowMultipleComponent]
public class SpiderFollowCamera : MonoBehaviour
{
    // ----------------------------------------------------------------------
    // Target
    // ----------------------------------------------------------------------
    [Header("Target")]
    [Tooltip("The transform the camera follows — the spider's body/root.")]
    public Transform target;

    [Tooltip("Local-space point on the target the camera aims at. Raise it a " +
             "little so the camera frames the body rather than the feet.")]
    public Vector3 lookAtOffset = new Vector3(0f, 0.4f, 0f);

    // ----------------------------------------------------------------------
    // Follow rig geometry
    // ----------------------------------------------------------------------
    [Header("Follow Rig")]
    [Tooltip("Horizontal distance the camera trails behind the target (metres).")]
    [Min(0f)] public float followDistance = 4f;

    [Tooltip("Height of the camera above the target (metres).")]
    [Min(0f)] public float followHeight = 1.8f;

    [Tooltip("If true, the rig orbits to sit behind the target's movement " +
             "direction while it is clearly moving, and HOLDS that heading when " +
             "slow or stopped. If false, it always sits behind the target's " +
             "facing (transform.forward) — the most stable option.")]
    public bool orbitFollowsMovement = true;

    [Tooltip("Minimum planar speed (m/s) before the rig re-orients to the " +
             "movement direction. Below this the heading is held, so slowing " +
             "down or stopping never swings the camera to the side or front. " +
             "Set it around 15–20% of your walk speed. Ignored when " +
             "orbitFollowsMovement is off.")]
    [Min(0f)] public float headingUpdateSpeed = 0.6f;

    // ----------------------------------------------------------------------
    // Smoothing / inertia
    // ----------------------------------------------------------------------
    [Header("Smoothing / Inertia")]
    [Tooltip("SmoothDamp time for position. Larger = softer, laggier follow.")]
    [Min(0f)] public float positionSmoothTime = 0.22f;

    [Tooltip("How fast the rig's orbit angle catches up to the target heading. " +
             "Lower = more trailing lag / inertia.")]
    [Min(0.01f)] public float orbitSharpness = 5f;

    [Tooltip("How fast the camera's look direction tracks the target. " +
             "Lower = softer, laggier aim.")]
    [Min(0.01f)] public float lookSharpness = 12f;

    // ----------------------------------------------------------------------
    // Speed response
    // ----------------------------------------------------------------------
    [Header("Speed Response")]
    [Tooltip("Target speed (m/s) at which procedural motion reaches full amplitude.")]
    [Min(0.01f)] public float referenceSpeed = 3.5f;

    [Tooltip("Smoothing for the measured speed so amplitude changes don't pop.")]
    [Min(0.01f)] public float speedSharpness = 4f;

    [Tooltip("Optional velocity source (e.g. a Rigidbody). If null, velocity is " +
             "measured from target position deltas. (Unity 6+: property is named " +
             "linearVelocity — swap it below if you upgrade.)")]
    public Rigidbody targetBody;

    // ----------------------------------------------------------------------
    // Procedural motion module (see the serializable class at the bottom)
    // ----------------------------------------------------------------------
    [Header("Procedural Motion")]
    public ProceduralCameraMotion procedural = new ProceduralCameraMotion();

    [Tooltip("Optional gait phase [0..1] from your locomotion/step system. When " +
             ">= 0 it drives an extra vertical bob for true gait sync; leave at " +
             "-1 to fall back to pure time-based noise.")]
    [Range(-1f, 1f)] public float gaitPhase01 = -1f;

    // ----------------------------------------------------------------------
    // Camera collision (optional)
    // ----------------------------------------------------------------------
    [Header("Camera Collision (optional)")]
    [Tooltip("Sphere-cast from the target to the camera and pull in on obstruction.")]
    public bool resolveCollision = false;
    public LayerMask collisionMask = ~0;
    [Min(0f)] public float collisionRadius = 0.25f;
    [Min(0f)] public float collisionBuffer = 0.15f;

    // ----------------------------------------------------------------------
    // Public read-only state (useful for other systems / debugging)
    // ----------------------------------------------------------------------
    public float CurrentSpeed01 { get; private set; }

    // ----------------------------------------------------------------------
    // Internal state
    // ----------------------------------------------------------------------
    Vector3    _positionVelocity;   // SmoothDamp scratch
    Vector3    _basePosition;       // rig position before procedural offset
    Quaternion _orbitRotation;      // smoothed orbit (yaw) of the rig
    Vector3    _orbitHeading;       // latched world-space heading the rig sits behind
    Quaternion _lookRotation;       // smoothed aim rotation
    Vector3    _prevTargetPos;
    float      _smoothedSpeed;
    bool       _initialised;

    void OnEnable() => InitialiseImmediate();

    /// <summary>Snap the rig to a valid pose so frame 1 doesn't lerp in from the origin.</summary>
    void InitialiseImmediate()
    {
        if (target == null) return;

        _prevTargetPos = target.position;
        Vector3 f0 = target.forward; f0.y = 0f;
        _orbitHeading  = f0.sqrMagnitude > 1e-6f ? f0.normalized : Vector3.forward;
        _orbitRotation = GetFlatFacing(_orbitHeading);
        _basePosition  = target.position + _orbitRotation * new Vector3(0f, followHeight, -followDistance);
        _lookRotation  = Quaternion.LookRotation(
            (target.position + target.TransformVector(lookAtOffset)) - _basePosition);

        transform.SetPositionAndRotation(_basePosition, _lookRotation);
        _initialised = true;
    }

    void LateUpdate()
    {
        if (target == null) return;
        if (!_initialised) InitialiseImmediate();

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // --- 1. Measure & smooth speed -----------------------------------
        Vector3 velocity = targetBody != null
            ? targetBody.linearVelocity                        // Unity 6+: targetBody.linearVelocity
            : (target.position - _prevTargetPos) / dt;
        _prevTargetPos = target.position;

        // Ignore vertical component so the spider's own bob doesn't inflate "speed".
        float rawSpeed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
        _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, rawSpeed, ExpFactor(speedSharpness, dt));
        CurrentSpeed01 = Mathf.Clamp01(_smoothedSpeed / referenceSpeed);

        // --- 2. Orbit: the rig's yaw trails a STABLE heading -------------
        // The heading only updates from the movement direction while the spider
        // is clearly moving; below headingUpdateSpeed it is held. This is the
        // fix for the camera swinging to the side (gait wobble dominating the
        // tiny residual velocity) or flipping to the front (a final settle
        // reversing it) as the spider slows or stops.
        if (orbitFollowsMovement)
        {
            if (rawSpeed > headingUpdateSpeed)
            {
                Vector3 flatVel = new Vector3(velocity.x, 0f, velocity.z);
                _orbitHeading = flatVel.normalized;   // latch the last "real" heading
            }
            // else: keep _orbitHeading unchanged (held).
        }
        else
        {
            // Always sit behind the spider's facing — fully speed-independent.
            Vector3 f = target.forward; f.y = 0f;
            if (f.sqrMagnitude > 1e-6f) _orbitHeading = f.normalized;
        }

        Quaternion desiredOrbit = GetFlatFacing(_orbitHeading);
        _orbitRotation = Quaternion.Slerp(_orbitRotation, desiredOrbit, ExpFactor(orbitSharpness, dt));

        // --- 3. Desired rig anchor (behind + above), damped --------------
        Vector3 anchor = target.position + _orbitRotation * new Vector3(0f, followHeight, -followDistance);
        _basePosition  = Vector3.SmoothDamp(_basePosition, anchor, ref _positionVelocity,
                                            positionSmoothTime, Mathf.Infinity, dt);

        // --- 4. Smoothed look rotation toward the target -----------------
        Vector3    lookPoint    = target.position + target.TransformVector(lookAtOffset);
        Quaternion desiredLook  = Quaternion.LookRotation(lookPoint - _basePosition);
        _lookRotation = Quaternion.Slerp(_lookRotation, desiredLook, ExpFactor(lookSharpness, dt));

        // --- 5. Procedural sway + micro-shake ----------------------------
        procedural.Evaluate(Time.time, CurrentSpeed01, gaitPhase01,
                            out Vector3 swayOffset, out Vector3 shakeEuler);

        // Sway is applied in VIEW space: x = screen-right, y = screen-up, z = toward/away.
        Vector3    worldSway = _lookRotation * swayOffset;
        Vector3    finalPos  = _basePosition + worldSway;
        Quaternion finalRot  = _lookRotation * Quaternion.Euler(shakeEuler);

        // --- 6. Optional collision resolve -------------------------------
        if (resolveCollision)
            finalPos = ResolveCollision(lookPoint, finalPos);

        transform.SetPositionAndRotation(finalPos, finalRot);
    }

    /// <summary>Pull the camera in if something sits between it and the target.</summary>
    Vector3 ResolveCollision(Vector3 from, Vector3 desired)
    {
        Vector3 dir  = desired - from;
        float   dist = dir.magnitude;
        if (dist < 1e-4f) return desired;
        dir /= dist;

        if (Physics.SphereCast(from, collisionRadius, dir, out RaycastHit hit,
                               dist, collisionMask, QueryTriggerInteraction.Ignore))
            return from + dir * Mathf.Max(0f, hit.distance - collisionBuffer);

        return desired;
    }

    /// <summary>Flatten a direction to the horizontal plane and build a yaw-only rotation.</summary>
    static Quaternion GetFlatFacing(Vector3 dir)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 1e-6f) dir = Vector3.forward;
        return Quaternion.LookRotation(dir.normalized, Vector3.up);
    }

    /// <summary>
    /// Frame-rate-independent smoothing factor for Lerp/Slerp.
    /// Equivalent to an exponential decay toward the target: higher 'sharpness'
    /// converges faster. Using this instead of a raw (speed * dt) keeps the feel
    /// identical at 30, 60 or 144 fps.
    /// </summary>
    static float ExpFactor(float sharpness, float dt) => 1f - Mathf.Exp(-sharpness * dt);

    void OnDrawGizmosSelected()
    {
        if (target == null) return;
        Vector3 lookPoint = target.position + target.TransformVector(lookAtOffset);
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.9f);
        Gizmos.DrawWireSphere(lookPoint, 0.1f);
        Gizmos.DrawLine(transform.position, lookPoint);
    }
}


/// <summary>
/// ProceduralCameraMotion
/// ----------------------
/// Generates subtle, organic camera motion from layered Perlin noise: a
/// positional offset (sway + bob) and a small rotational offset (micro-shake),
/// both scaled by normalized movement speed.
///
/// Everything is deliberately small (centimetres / fractions of a degree) and
/// C1-continuous (Perlin, not per-frame random), so it reads as "alive" rather
/// than jittery — which is what keeps it comfortable to watch.
///
/// Kept as a separate [Serializable] class so it drops into any camera rig and
/// can be tuned as its own foldout in the Inspector. Split it into its own file
/// if you prefer.
/// </summary>
[System.Serializable]
public class ProceduralCameraMotion
{
    [Header("Positional sway / bob (metres, view space)")]
    [Tooltip("Max offset per axis at full speed. X = side sway, Y = vertical bob, Z = push/pull.")]
    public Vector3 swayAmplitude = new Vector3(0.05f, 0.04f, 0.02f);

    [Tooltip("Noise frequency per axis (approx. cycles/sec). Y is the bob rate.")]
    public Vector3 swayFrequency = new Vector3(0.9f, 1.6f, 0.7f);

    [Header("Rotational micro-shake (degrees)")]
    [Tooltip("Max rotation per axis at full speed. X = pitch, Y = yaw, Z = roll.")]
    public Vector3 shakeAmplitude = new Vector3(0.25f, 0.25f, 0.4f);

    [Tooltip("Noise frequency per axis (approx. cycles/sec).")]
    public Vector3 shakeFrequency = new Vector3(1.1f, 0.9f, 0.6f);

    [Header("Idle vs Moving")]
    [Tooltip("Fraction of amplitude kept while idle (0 = perfectly still, 1 = full sway at rest).")]
    [Range(0f, 1f)] public float idleAmount = 0.3f;

    [Tooltip("How much speed accelerates the noise (0 = constant rate, 1 = rate " +
             "doubles at full speed). Mimics a faster gait cadence.")]
    [Range(0f, 1f)] public float frequencySpeedInfluence = 0.5f;

    [Header("Gait Bob (optional)")]
    [Tooltip("Extra vertical bob (metres) driven by an external gait phase.")]
    [Min(0f)] public float gaitBobAmplitude = 0.03f;

    // Fixed, distinct per-axis seeds so the channels don't correlate.
    // Correlated channels make the motion look like a single mechanical wobble.
    static readonly Vector3 SwaySeed  = new Vector3(11.3f, 47.7f, 83.1f);
    static readonly Vector3 ShakeSeed = new Vector3(23.9f, 61.2f, 97.5f);

    /// <summary>
    /// Evaluate this frame's procedural offsets.
    /// </summary>
    /// <param name="time">Continuous time (Time.time).</param>
    /// <param name="speed01">Normalized movement speed [0..1].</param>
    /// <param name="gaitPhase01">External gait phase [0..1], or negative to disable.</param>
    /// <param name="posOffset">View-space positional offset (metres).</param>
    /// <param name="eulerOffset">Rotational offset (degrees).</param>
    public void Evaluate(float time, float speed01, float gaitPhase01,
                         out Vector3 posOffset, out Vector3 eulerOffset)
    {
        // Amplitude scales from idle -> full with speed.
        float amp = Mathf.Lerp(idleAmount, 1f, speed01);

        // Frequency accelerates slightly with speed to suggest a quicker gait.
        float freqScale = 1f + frequencySpeedInfluence * speed01;
        float t = time * freqScale;

        // --- Positional sway (bipolar Perlin per axis) ---
        posOffset = new Vector3(
            SignedNoise(SwaySeed.x, t * swayFrequency.x) * swayAmplitude.x,
            SignedNoise(SwaySeed.y, t * swayFrequency.y) * swayAmplitude.y,
            SignedNoise(SwaySeed.z, t * swayFrequency.z) * swayAmplitude.z
        ) * amp;

        // Optional gait-synced vertical bob: abs(sin) gives two dips per stride,
        // so the body settles as legs plant. Only used when a valid phase is fed in.
        if (gaitPhase01 >= 0f)
        {
            float bob = -Mathf.Abs(Mathf.Sin(gaitPhase01 * Mathf.PI)) * gaitBobAmplitude;
            posOffset.y += bob * amp;
        }

        // --- Rotational micro-shake ---
        eulerOffset = new Vector3(
            SignedNoise(ShakeSeed.x, t * shakeFrequency.x) * shakeAmplitude.x,
            SignedNoise(ShakeSeed.y, t * shakeFrequency.y) * shakeAmplitude.y,
            SignedNoise(ShakeSeed.z, t * shakeFrequency.z) * shakeAmplitude.z
        ) * amp;
    }

    /// <summary>Perlin noise remapped from [0,1] to roughly [-1,1].</summary>
    static float SignedNoise(float seed, float t) => Mathf.PerlinNoise(seed, t) * 2f - 1f;
}