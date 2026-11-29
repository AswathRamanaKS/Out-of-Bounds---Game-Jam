using UnityEngine;

/// Places the eight feet on whatever surface the spider is on. Feet are planted in world space and
/// only move during a step, so they never slide. Steps aim ahead of the body (by its velocity and by
/// the turn it is about to make). Sharp turns start here: feet lift into the turn first and the body
/// (SpiderTraversal) only follows once one is visibly up, at a rate limited by how stretched the
/// planted feet are.
[DefaultExecutionOrder(-50)]
public class SurfaceGait : MonoBehaviour
{
    [System.Serializable]
    public class Leg
    {
        public SpiderLegIK ik;
        public Transform target;
        public Transform home;
        [System.NonSerialized] public Vector3 foot, footNormal, from, to, fromNormal, toNormal;
        [System.NonSerialized] public bool stepping;
        [System.NonSerialized] public float t, duration, delay, height, length;
        [System.NonSerialized] public int plantedFrames;
    }

    public SpiderTraversal spider;
    [Tooltip("Order: L1..L4 then R1..R4 (front to back).")]
    public Leg[] legs;
    public LayerMask surfaceMask = ~(1 << 2);

    [Header("Steps")]
    public float stepDistance = 0.45f;
    public float stepTime = 0.12f;
    public float stepHeight = 0.25f;
    [Tooltip("Seconds of travel the feet are placed ahead of the body.")]
    public float leadTime = 0.12f;
    [Tooltip("Share of the remaining turn the feet pre-rotate into (more for sharp turns).")]
    public float turnLead = 0.6f;
    [Tooltip("When standing still, feet this far off their rest spot tidy up.")]
    public float settleDistance = 0.1f;
    [Tooltip("A planted foot further than this share of the leg's full length from its hip must step.")]
    [Range(0.6f, 1f)] public float reachLimit = 0.9f;

    public int StepsTaken { get; private set; }
    public int Airborne { get; private set; }
    /// True once a foot is visibly lifted into the current sharp turn.
    public bool TurnLeadReady { get; private set; }
    /// 1 when the planted feet are relaxed, dropping toward 0.25 as they near full stretch.
    public float SupportScale { get; private set; } = 1f;
    /// Average height of planted feet above the plane the body expects them on (for weight settle).
    public float PlantedHeightOffset { get; private set; }
    /// Highest swing-foot lift this frame, along the body's up.
    public float MaxLift { get; private set; }
    /// Largest gap between a planted foot's target and its leg tip after the IK solved (end of frame).
    public float ContactError { get; set; }

    TraversalState lastState;
    float idleTime;

    void Start()
    {
        foreach (var leg in legs)
        {
            var j = leg.ik.joints;
            leg.length = Vector3.Distance(j[0].position, j[1].position) + Vector3.Distance(j[1].position, j[2].position) + Vector3.Distance(j[2].position, j[3].position);
        }
        if (!GetComponent<GaitContactMonitor>()) gameObject.AddComponent<GaitContactMonitor>().gait = this;
        ResetFeet();
    }

    public void ResetFeet()
    {
        if (!spider) return;
        Vector3 up = spider.transform.up;
        foreach (var leg in legs)
        {
            FindFoothold(leg.home.position, up, spider.transform.position, out leg.foot, out leg.footNormal);
            leg.stepping = false;
            leg.target.position = leg.foot;
            leg.plantedFrames = 0;
        }
        Airborne = 0;
        TurnLeadReady = false;
        SupportScale = 1f;
        lastState = TraversalState.Surface;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || !spider) return;
        Transform root = spider.transform;
        Vector3 up = root.up;
        foreach (var leg in legs) leg.ik.worldBendAxis = up;

        if (spider.State != TraversalState.Surface)
        {
            Tuck(root, dt);
            lastState = spider.State;
            return;
        }
        if (lastState != TraversalState.Surface) Replant(root);
        lastState = spider.State;

        Vector3 velocity = spider.Velocity;
        float pace = Mathf.Max(1f, velocity.magnitude / spider.walkSpeed);
        float error = spider.HeadingError;
        bool sharpTurn = Mathf.Abs(error) >= spider.footLeadAngle;
        bool moving = velocity.magnitude > 0.05f || Mathf.Abs(error) > 3f;
        idleTime = moving ? 0f : idleTime + dt;

        AdvanceSteps(dt);

        // Desired footholds: rest pose, carried ahead by velocity and rotated into the coming turn.
        // For sharp turns the feet rotate the whole way (up to 45°): they lead, the body follows.
        Vector3 lead = Vector3.ClampMagnitude(velocity * leadTime, 0.4f);
        float anticipation = sharpTurn ? Mathf.Clamp(error, -45f, 45f) : Mathf.Clamp(error, -30f, 30f) * turnLead;
        Quaternion turn = Quaternion.AngleAxis(anticipation, up);
        float threshold = stepDistance * (spider.IsSprinting ? 1.25f : spider.IsCrawling ? 0.7f : 1f);
        if (sharpTurn) threshold *= 0.6f;
        int maxAirborne = spider.IsCrawling ? 2 : 4;
        bool settling = !moving && idleTime > 0.25f;
        if (settling) { threshold = settleDistance; maxAirborne = 2; }

        // Feet that are about to run out of reach step first, whatever the pattern says.
        for (int i = 0; i < legs.Length; i++)
        {
            var leg = legs[i];
            if (leg.stepping || Airborne >= 6) continue;
            if (Vector3.Distance(leg.ik.joints[0].position, leg.foot) > reachLimit * leg.length)
            {
                FindFoothold(Desired(leg, root, turn, lead), up, root.position, out Vector3 p, out Vector3 n);
                StartStep(leg, p, n, StepDuration(pace) * 0.8f, 0f);
            }
        }

        while (Airborne < maxAirborne)
        {
            int pick = -1;
            float best = 1f;
            Vector3 bestPoint = Vector3.zero, bestNormal = up;
            for (int i = 0; i < legs.Length; i++)
            {
                var leg = legs[i];
                if (leg.stepping || NeighbourStepping(i)) continue;
                FindFoothold(Desired(leg, root, turn, lead), up, root.position, out Vector3 point, out Vector3 normal);
                float score = Vector3.Distance(leg.foot, point) / threshold;
                // A foot left on a surface the body has turned away from must move.
                if (Vector3.Angle(leg.footNormal, up) > 50f && Vector3.Angle(normal, up) < 30f) score += 1f;
                if (score <= best) continue;
                best = score; pick = i; bestPoint = point; bestNormal = normal;
            }
            if (pick < 0) break;
            StartStep(legs[pick], bestPoint, bestNormal, StepDuration(pace), 0f);
        }

        // Turn lead: ready once a foot is visibly up (a third of the way through its swing), then
        // stays ready until the turn is done, so the body keeps flowing between waves of steps.
        bool lifted = false;
        foreach (var leg in legs) if (leg.stepping && leg.delay <= 0f && leg.t > 0.3f) lifted = true;
        TurnLeadReady = sharpTurn && (TurnLeadReady || lifted);

        float stretch = 0f, height = 0f;
        int planted = 0;
        foreach (var leg in legs)
        {
            if (leg.stepping) { leg.plantedFrames = 0; continue; }
            leg.target.position = leg.foot;
            leg.plantedFrames++;
            stretch = Mathf.Max(stretch, Vector3.Distance(leg.ik.joints[0].position, leg.foot) / leg.length);
            height += Vector3.Dot(leg.foot - (root.position - up * spider.hoverHeight), up);
            planted++;
        }
        SupportScale = Mathf.Lerp(1f, 0.25f, Mathf.InverseLerp(0.72f, reachLimit, stretch));
        PlantedHeightOffset = planted > 0 ? height / planted : 0f;
    }

    Vector3 Desired(Leg leg, Transform root, Quaternion turn, Vector3 lead) =>
        root.position + turn * (leg.home.position - root.position) + lead;

    float StepDuration(float pace) => stepTime / Mathf.Sqrt(pace) * (spider.IsCrawling ? 1.3f : 1f);

    void StartStep(Leg leg, Vector3 point, Vector3 normal, float duration, float delay)
    {
        leg.from = leg.target.position;
        leg.fromNormal = leg.footNormal;
        leg.to = point;
        leg.toNormal = normal;
        leg.t = 0f;
        leg.duration = Mathf.Max(0.05f, duration);
        leg.delay = delay;
        leg.height = stepHeight * Mathf.Clamp(Vector3.Distance(leg.from, point) / stepDistance, 0.4f, 1.2f);
        leg.stepping = true;
        Airborne++;
        StepsTaken++;
    }

    void AdvanceSteps(float dt)
    {
        float maxLift = 0f;
        foreach (var leg in legs)
        {
            if (!leg.stepping) continue;
            if (leg.delay > 0f) { leg.delay -= dt; continue; }
            leg.t = Mathf.Min(1f, leg.t + dt / leg.duration);
            float e = leg.t * leg.t * (3f - 2f * leg.t);
            float arc = Mathf.Sin(leg.t * Mathf.PI) * leg.height;
            leg.target.position = Vector3.Lerp(leg.from, leg.to, e) + Vector3.Slerp(leg.fromNormal, leg.toNormal, e) * arc;
            maxLift = Mathf.Max(maxLift, arc);
            if (leg.t >= 1f)
            {
                leg.foot = leg.to;
                leg.footNormal = leg.toNormal;
                leg.stepping = false;
                Airborne--;
            }
        }
        MaxLift = maxLift;
    }

    bool NeighbourStepping(int i)
    {
        int side = i / 4, index = i % 4;
        if (index > 0 && legs[side * 4 + index - 1].stepping) return true;
        if (index < 3 && legs[side * 4 + index + 1].stepping) return true;
        return false;
    }

    // Airborne: legs draw in, then reach out toward the surface the spider is about to land on.
    void Tuck(Transform root, float dt)
    {
        Airborne = 0;
        TurnLeadReady = false;
        MaxLift = 0f;
        float k = 1f - Mathf.Exp(-12f * dt);
        float reach = spider.LandingAhead ? Mathf.Clamp01(1f - spider.TimeToLanding / 0.4f) : 0f;
        Quaternion align = spider.LandingAhead ? Quaternion.FromToRotation(root.up, spider.LandingNormal) : Quaternion.identity;
        Vector3 landingCenter = spider.LandingPoint + spider.LandingNormal * spider.hoverHeight;
        foreach (var leg in legs)
        {
            leg.stepping = false;
            Vector3 tucked = root.position + (leg.home.position - root.position) * 0.6f + root.up * 0.15f;
            Vector3 goal = tucked;
            if (reach > 0f)
            {
                // Where this foot will stand: its rest spot, carried to the landing pose, on that surface.
                Vector3 p = landingCenter + align * (leg.home.position - root.position);
                p -= spider.LandingNormal * Vector3.Dot(p - spider.LandingPoint, spider.LandingNormal);
                goal = Vector3.Lerp(tucked, p, reach);
            }
            leg.target.position = Vector3.Lerp(leg.target.position, goal, k);
        }
    }

    void Replant(Transform root)
    {
        Airborne = 0;
        Vector3 up = root.up;
        for (int i = 0; i < legs.Length; i++)
        {
            var leg = legs[i];
            leg.footNormal = up;
            FindFoothold(leg.home.position, up, root.position, out Vector3 point, out Vector3 normal);
            StartStep(leg, point, normal, 0.1f, (i % 4) * 0.025f);
        }
    }

    /// Finds where a foot can stand near 'desired': on a surface between the body and the spot
    /// (inner corner), straight down onto the surface, or around an outer edge back toward the body.
    /// The candidate closest to the desired spot wins, so on curves the foot lands where the
    /// surface really is near it rather than far below along the body's up.
    public bool FindFoothold(Vector3 desired, Vector3 up, Vector3 center, out Vector3 point, out Vector3 normal)
    {
        var candidates = new RaycastHit[3];
        int count = 0;
        Vector3 from = center + up * 0.15f;
        Vector3 toSpot = desired + up * 0.15f - from;
        if (Cast(from, toSpot, toSpot.magnitude, out RaycastHit hit)) candidates[count++] = hit;   // inner corner
        if (Cast(desired + up * 0.8f, -up, 1.6f, out hit)) candidates[count++] = hit;              // straight below
        Vector3 below = desired - up * 0.5f;
        Vector3 back = center - up * 0.5f - below;
        if (Cast(below, back, back.magnitude, out hit)) candidates[count++] = hit;                  // around an outer edge

        point = desired;
        normal = up;
        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            float d = Vector3.Distance(candidates[i].point, desired);
            if (d >= best) continue;
            best = d; point = candidates[i].point; normal = candidates[i].normal;
        }
        return count > 0;
    }

    bool Cast(Vector3 origin, Vector3 dir, float length, out RaycastHit hit) =>
        Physics.Raycast(origin, dir.normalized, out hit, length, surfaceMask, QueryTriggerInteraction.Ignore);
}
