using UnityEngine;

/// <summary>
/// Spider gait — ALTERNATING TETRAPOD (fixed: real striding + strict alternation).
///
/// Two groups (assign diagonally: L1,R2,L3,R4 = group 0 ; R1,L2,R3,L4 = group 1).
/// One group swings together while the other holds a four-point base, then they
/// SWAP — strictly. Neither group can lead twice in a row, so both actually stride
/// forward instead of one leading and the other just catching up.
///
/// Two fixes over the previous version:
///   1. STRIDE: a swing now reaches a real MINIMUM distance ahead of home in the
///      movement direction (minStride), scaled up by speed to maxReachAhead. Feet
///      land AHEAD of the body instead of re-centering on it, so it reads as walking
///      rather than resetting to the rest stance after every step.
///   2. STRICT ALTERNATION: whenever any leg has drifted (i.e. the body is moving),
///      the group whose TURN it is swings — always the opposite of the last group.
///      No same-group fallback, no fixed leader.
///
/// When the body is stopped, nothing drifts, nothing steps, and the legs sit in
/// their captured rest pose. That settling is correct — it only used to look wrong
/// because the moving case wasn't striding.
///
/// Homes are captured from the authored rest pose. REQUIRES a ground collider on
/// groundMask. Writes targets in Update; SpiderLegIK reads them in LateUpdate.
/// </summary>
public class SpiderGait : MonoBehaviour
{
    [System.Serializable]
    public class Leg
    {
        public SpiderLegIK ik;
        public Transform  target;
        public Transform  homeOverride;
        [Tooltip("Tetrapod group 0 or 1 (L1,R2,L3,R4 = 0 ; R1,L2,R3,L4 = 1).")]
        public int group;

        [HideInInspector] public Vector3 homeLocal;
        [HideInInspector] public Vector3 footPos;
        [HideInInspector] public bool    stepping;
        [HideInInspector] public float   stepT;
        [HideInInspector] public Vector3 stepFrom, stepTo;
        [System.NonSerialized] public float swingDuration, liftHeight;
    }

    [Header("Body")]
    public Transform body;

    [Header("Legs")]
    public Leg[] legs;

    [Header("Ground")]
    public LayerMask groundMask = ~0;
    public float rayUp = 1.5f, rayDown = 4f;

    [Header("Stepping")]
    [Tooltip("A group swings when any of its legs drifts this far from home. ~0.2-0.4 x leg length.")]
    public float stepThreshold = 0.4f;
    public float stepDuration  = 0.14f;
    public float stepHeight     = 0.3f;

    [Header("Stride (forward reach)")]
    [Tooltip("Speed -> reach factor.")]
    public float reachAhead    = 0.5f;
    [Tooltip("Minimum reach ahead of home while moving, so steps stride instead of re-centering. " +
             "Set to roughly stepThreshold. THIS is the knob that stops the 'reset to rest' look.")]
    public float minStride     = 0.35f;
    [Tooltip("Maximum reach ahead (caps stride at high speed).")]
    public float maxReachAhead = 0.9f;
    [Tooltip("Below this body speed the spider is treated as standing still (settles to rest).")]
    public float moveDeadzone  = 0.05f;
    [Range(0f, 1f)] public float velocitySmoothing = 0.2f;

    [Header("Foot-led mouse steering (opt-in)")]
    public bool footLedTurning;
    [Range(5f, 30f)] public float degreesPerTurnStep = 22f;
    [Min(0.05f)] public float turnStepDuration = 0.18f;
    [Min(0.05f)] public float bodyFollowDuration = 0.16f;
    [Min(0.1f)] public float headingDeadzone = 2f;
    public float HeadingError => body ? Mathf.DeltaAngle(body.eulerAngles.y, desiredYaw) : 0f;
    public bool IsTurnStep => turnPhase != 0;

    float desiredYaw, turnProgress;
    int turnPhase; // 0: normal gait, 1: leading feet, 2: body follows their landing
    Quaternion turnStart, turnEnd;

    public void RequestHeading(float worldYaw) => desiredYaw = worldYaw;

    [Header("Flowing gait (prototype opt-in)")]
    public bool flowingGait;
    [Min(0.01f)] public float footfallSpacing = 0.045f;
    [Min(0.05f)] public float flowingStepDuration = 0.2f;
    [Min(0.01f)] public float flowingStepHeight = 0.12f;
    [Min(0.05f)] public float flowingStepThreshold = 0.27f;
    [Min(1f)] public float flowingTurnSpeed = 55f;
    [Min(0.05f)] public float turnSmoothing = 0.22f;
    public float AngularSpeed { get; private set; }
    [System.NonSerialized] public float LocomotionPace = 1f;
    // Translation yields to overextended support feet; steering must never be hard-locked
    // by the trailing feet that normal forward locomotion creates.
    public float SupportSpeedScale => flowingGait ? Mathf.Lerp(1f, 0.35f, SupportStrain()) : 1f;
    float yawVelocity, nextFootfall, turnLead;
    bool turnPrimed;
    int lastFoot = -1;

    [Header("Debug")]
    public bool drawGizmos = true;

    Vector3 lastBodyPos, bodyVelocity;
    int lastGroup = 1;   // so group 0 leads the very first step; alternates strictly after

    void Start()
    {
        if (!body) body = transform;
        lastBodyPos = body.position;
        desiredYaw = body.eulerAngles.y;

        foreach (var leg in legs)
        {
            if (leg == null || !leg.target) continue;

            Vector3 restFoot;
            if (leg.homeOverride)                       restFoot = leg.homeOverride.position;
            else if (leg.ik && leg.ik.joints != null &&
                     leg.ik.joints.Length == 4 && leg.ik.joints[3])
                                                         restFoot = leg.ik.joints[3].position;
            else                                         restFoot = leg.target.position;

            leg.homeLocal = body.InverseTransformPoint(restFoot);
            leg.footPos   = ProjectToGround(restFoot);
            leg.target.position = leg.footPos;
        }
    }

    void Update()
    {
        if (!body) body = transform;

        Vector3 instV = (body.position - lastBodyPos) / Mathf.Max(Time.deltaTime, 1e-5f);
        bodyVelocity  = Vector3.Lerp(instV, bodyVelocity, velocitySmoothing);
        lastBodyPos   = body.position;

        if (flowingGait)
        {
            UpdateFlowingGait();
            return;
        }

        bool anyStepping = false;
        foreach (var leg in legs)
            if (Ready(leg) && leg.stepping) { AdvanceStep(leg); anyStepping = true; }

        if (footLedTurning && turnPhase == 1 && !anyStepping)
        {
            // The leading feet have landed. Their new support permits the body to follow.
            turnPhase = 2;
            turnProgress = 0f;
            turnStart = body.rotation;
        }
        if (footLedTurning && turnPhase == 2)
        {
            turnProgress = Mathf.Min(1f, turnProgress + Time.deltaTime / Mathf.Max(0.05f, bodyFollowDuration));
            float ease = turnProgress * turnProgress * (3f - 2f * turnProgress);
            body.rotation = Quaternion.Slerp(turnStart, turnEnd, ease);
            if (turnProgress >= 1f) turnPhase = 0;
        }

        if (!anyStepping && turnPhase == 0)
        {
            // Forward stride: real distance ahead of home, along movement, when moving.
            Vector3 v = bodyVelocity; v.y = 0f;
            float speed = v.magnitude;
            Vector3 ahead = (speed > moveDeadzone)
                ? v.normalized * Mathf.Clamp(speed * reachAhead, minStride, maxReachAhead)
                : Vector3.zero;

            // Strict alternation: if anything needs to step, the OTHER group's turn comes up.
            if (footLedTurning && Mathf.Abs(HeadingError) > headingDeadzone)
                StepIntoTurn(1 - lastGroup, ahead);
            else if (GroupNeedsStep(0) || GroupNeedsStep(1))
                StepGroup(1 - lastGroup, ahead);
        }

        foreach (var leg in legs)
            if (Ready(leg)) leg.target.position = leg.footPos;
    }

    // Feet choose reachable placements ahead of the body. The torso follows continuously;
    // it does not finish a separate rotation clip after every landing.
    void UpdateFlowingGait()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        int airborne = 0;
        bool footLeadWasVisible = false;
        foreach (var leg in legs)
        {
            if (!Ready(leg) || !leg.stepping) continue;
            if (leg.stepT > 0.04f && leg.stepT < 1f) footLeadWasVisible = true;
            leg.stepT = Mathf.Min(1f, leg.stepT + dt / leg.swingDuration);
            float t = leg.stepT;
            float horizontal = t * t * (3f - 2f * t);
            leg.footPos = Vector3.Lerp(leg.stepFrom, leg.stepTo, horizontal);
            // A low, rounded arc has zero vertical velocity at lift-off and landing.
            float arc = Mathf.Sin(Mathf.PI * t);
            leg.footPos.y += arc * arc * leg.liftHeight;
            if (t >= 1f) { leg.footPos = leg.stepTo; leg.stepping = false; }
            else airborne++;
        }

        Vector3 flatVelocity = Vector3.ProjectOnPlane(bodyVelocity, Vector3.up);
        float pace = Mathf.Max(1f, LocomotionPace);
        Vector3 ahead = Vector3.ClampMagnitude(flatVelocity * (0.15f / pace), 0.48f);
        float error = footLedTurning ? HeadingError : 0f;
        bool wantsTurn = Mathf.Abs(error) > headingDeadzone;
        // Anticipatory foot placement is bounded, even after a large mouse flick.
        float leadAngle = wantsTurn ? Mathf.Clamp(error, -20f, 20f) : 0f;
        Quaternion anticipation = Quaternion.AngleAxis(leadAngle, Vector3.up);
        nextFootfall -= dt;
        if (airborne < 3 && nextFootfall <= 0f)
        {
            int choice = -1;
            float best = 1f;
            Vector3 placement = Vector3.zero;
            for (int i = 0; i < legs.Length; i++)
            {
                var leg = legs[i];
                if (!Ready(leg) || leg.stepping || !HasSupportFor(leg)) continue;
                Vector3 proposed = body.position + anticipation * (HomeWorld(leg) - body.position) + ahead;
                if (!TryGround(proposed, out Vector3 ground)) continue;
                float distance = HorizontalDist(leg.footPos, ground);
                // Small deterministic differences break the metronomic four-feet-at-once beat.
                float threshold = flowingStepThreshold * (0.92f + 0.055f * (i % 4));
                if (wantsTurn && turnLead < 0.06f)
                {
                    float radius = Vector3.ProjectOnPlane(HomeWorld(leg) - body.position, Vector3.up).magnitude;
                    threshold = Mathf.Min(threshold, Mathf.Max(0.008f,
                        Mathf.Abs(leadAngle) * Mathf.Deg2Rad * radius * 0.65f));
                }
                float score = distance / threshold;
                score += Mathf.Max(0f, HorizontalDist(leg.footPos, HomeWorld(leg)) - 0.4f) * 3f;
                if (lastFoot >= 0 && leg.group != legs[lastFoot].group) score *= 1.12f;
                if (score <= best) continue;
                best = score; choice = i; placement = ground;
            }
            if (choice >= 0)
            {
                var leg = legs[choice];
                float stride = HorizontalDist(leg.footPos, placement);
                leg.stepFrom = leg.footPos;
                leg.stepTo = placement;
                leg.stepT = 0f;
                leg.stepping = true;
                leg.swingDuration = flowingStepDuration * (0.94f + 0.04f * (choice % 4)) / pace;
                leg.liftHeight = flowingStepHeight * Mathf.Clamp(stride / 0.55f, 0.2f, 1.2f);
                lastFoot = choice;
                nextFootfall = footfallSpacing / pace;
                airborne++;
            }
        }

        float previousYaw = body.eulerAngles.y;
        if (wantsTurn && airborne > 0) turnLead += dt;
        else if (!wantsTurn) { turnLead = 0f; turnPrimed = false; }
        if (wantsTurn && footLeadWasVisible && turnLead >= 0.06f) turnPrimed = true;
        // The first foot leads by a short beat, then body and legs overlap.
        float targetYaw = wantsTurn && turnPrimed ? desiredYaw : previousYaw;
        float supportedTurnSpeed = flowingTurnSpeed * Mathf.Lerp(1f, 0.75f, SupportStrain());
        float nextYaw = Mathf.SmoothDampAngle(previousYaw, targetYaw, ref yawVelocity,
            turnSmoothing, supportedTurnSpeed, dt);
        body.rotation = Quaternion.AngleAxis(Mathf.DeltaAngle(previousYaw, nextYaw), Vector3.up) * body.rotation;
        AngularSpeed = Mathf.DeltaAngle(previousYaw, nextYaw) / dt;
        foreach (var leg in legs) if (Ready(leg)) leg.target.position = leg.footPos;
    }

    float SupportStrain()
    {
        if (!body || legs == null) return 0f;
        float extension = 0f;
        foreach (var leg in legs)
            if (Ready(leg) && !leg.stepping)
                extension = Mathf.Max(extension, HorizontalDist(leg.footPos, HomeWorld(leg)));
        return Mathf.InverseLerp(0.45f, 0.9f, extension);
    }

    bool HasSupportFor(Leg candidate)
    {
        int sameSidePlanted = 0;
        float side = Mathf.Sign(candidate.homeLocal.x);
        foreach (var leg in legs)
            if (Ready(leg) && !leg.stepping && Mathf.Sign(leg.homeLocal.x) == side) sameSidePlanted++;
        return sameSidePlanted >= 3; // Never lift the last two supports on either side.
    }

    bool TryGround(Vector3 pos, out Vector3 point)
    {
        if (Physics.Raycast(pos + Vector3.up * rayUp, Vector3.down, out RaycastHit hit,
            rayUp + rayDown, groundMask, QueryTriggerInteraction.Ignore))
        { point = hit.point; return true; }
        point = pos;
        return false;
    }

    bool GroupNeedsStep(int g)
    {
        foreach (var leg in legs)
            if (Ready(leg) && leg.group == g &&
                HorizontalDist(leg.footPos, HomeWorld(leg)) > stepThreshold)
                return true;
        return false;
    }

    void StepGroup(int g, Vector3 ahead)
    {
        foreach (var leg in legs)
            if (Ready(leg) && leg.group == g)
            {
                leg.stepping = true;
                leg.stepT    = 0f;
                leg.stepFrom = leg.footPos;
                leg.stepTo   = ProjectToGround(HomeWorld(leg) + ahead);
            }
        lastGroup = g;
    }

    void AdvanceStep(Leg leg)
    {
        float duration = turnPhase == 1 ? turnStepDuration : stepDuration;
        leg.stepT += Time.deltaTime / Mathf.Max(duration, 1e-4f);
        if (leg.stepT >= 1f) { leg.footPos = leg.stepTo; leg.stepping = false; return; }

        float e = leg.stepT * leg.stepT * (3f - 2f * leg.stepT);
        Vector3 p = Vector3.Lerp(leg.stepFrom, leg.stepTo, e);
        p.y += Mathf.Sin(leg.stepT * Mathf.PI) * stepHeight;
        leg.footPos = p;
    }

    void StepIntoTurn(int group, Vector3 ahead)
    {
        float delta = Mathf.Clamp(HeadingError, -degreesPerTurnStep, degreesPerTurnStep);
        Quaternion rotationDelta = Quaternion.AngleAxis(delta, Vector3.up);
        turnEnd = rotationDelta * body.rotation;
        int count = 0;
        foreach (var leg in legs)
        {
            if (!Ready(leg) || leg.group != group) continue;
            Vector3 futureHome = body.position + rotationDelta * (HomeWorld(leg) - body.position);
            leg.stepping = true;
            leg.stepT = 0f;
            leg.stepFrom = leg.footPos;
            leg.stepTo = ProjectToGround(futureHome + ahead);
            count++;
        }
        if (count == 0) return;
        lastGroup = group;
        turnPhase = 1;
    }

    Vector3 HomeWorld(Leg leg) =>
        leg.homeOverride ? leg.homeOverride.position : body.TransformPoint(leg.homeLocal);

    Vector3 ProjectToGround(Vector3 pos)
    {
        Vector3 origin = pos + Vector3.up * rayUp;
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, rayUp + rayDown, groundMask))
            return hit.point;
        return pos;
    }

    static float HorizontalDist(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }
    static bool  Ready(Leg l) => l != null && l.target;

    void OnDrawGizmos()
    {
        if (!drawGizmos || legs == null || !body) return;
        foreach (var leg in legs)
        {
            if (leg == null) continue;
            if (Application.isPlaying)
            {
                Gizmos.color = leg.group == 0 ? new Color(0.4f, 0.7f, 1f) : new Color(1f, 0.7f, 0.4f);
                Gizmos.DrawWireSphere(HomeWorld(leg), 0.06f);
                Gizmos.color = leg.stepping ? Color.red : Color.green;
                Gizmos.DrawSphere(leg.footPos, 0.06f);
            }
        }
    }
}
