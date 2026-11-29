using System.Collections.Generic;
using UnityEngine;

public enum TraversalState { Surface, Air, Line }

/// Moves the spider over any surface (floor, wall, ceiling) and through the air on web lines.
/// Input comes from TraversalLab.Current; feet are placed by SurfaceGait; the view is TraversalCamera.
[DefaultExecutionOrder(-100)]
public class SpiderTraversal : MonoBehaviour
{
    [Header("References")]
    public TraversalCamera view;
    public WebAim aim;
    public SurfaceGait gait;
    [Tooltip("Body bone that carries weight shift, lean and the landing dip.")]
    public Transform visualBody;

    [Header("Ground movement")]
    public float walkSpeed = 2.6f, sprintSpeed = 4.8f, crawlSpeed = 1.1f;
    public float acceleration = 24f, braking = 32f;
    [Tooltip("How quickly the body closes the gap to the view heading (seconds), once the feet allow it.")]
    public float turnTime = 0.07f;
    [Tooltip("Fastest the body may turn, degrees per second. Stretched feet slow it further.")]
    public float maxTurnSpeed = 420f;
    [Tooltip("Turns larger than this start with the feet: the body waits until a foot is visibly lifted into the turn.")]
    public float footLeadAngle = 12f;
    public float hoverHeight = 0.35f, crawlHoverHeight = 0.22f;
    [Tooltip("The model faces -Z, so its forward is the root's forward turned by this.")]
    public float modelForwardYaw = 180f;
    public LayerMask surfaceMask = ~(1 << 2);
    [Tooltip("How quickly the body tilts onto a new surface.")]
    public float surfaceAlign = 14f;

    [Header("Body weight")]
    [Tooltip("Degrees of lean per m/s² of acceleration (into the direction of travel).")]
    public float leanPerAccel = 0.5f;
    public float maxLean = 8f;
    [Tooltip("Degrees of roll per 100°/s of turning.")]
    public float rollPerTurn = 1.2f;
    public float stepBob = 0.035f;

    [Header("Air")]
    public float gravity = 20f, jumpSpeed = 6f, airControl = 5f;
    [Tooltip("Seconds ahead the spider looks for its landing surface.")]
    public float landingLookahead = 0.5f;

    [Header("Web line")]
    public float zipSpeed = 16f, reelSpeed = 3.5f, swingPush = 6f;
    [Tooltip("Hold the fire button longer than this to swing instead of zip.")]
    public float swingHoldDelay = 0.18f;
    public float maxLineLength = 26f;
    public float rappelDamping = 3f;
    [Tooltip("How quickly the rappel line's pay-out speed changes (m/s per second).")]
    public float reelAccel = 40f;
    [Tooltip("Right after dropping onto a rappel line it pays out to this length by itself.")]
    public float rappelSettleLength = 1.6f;
    [Tooltip("Strongest braking the rappel line applies (m/s per second); more than gravity.")]
    public float rappelBrake = 30f;
    float reelRate;

    public enum LineMode { None, Pending, Zip, Swing, Rappel }

    public TraversalState State { get; private set; }
    public LineMode Mode { get; private set; }
    public Vector3 Up { get; private set; } = Vector3.up;              // surface normal under the spider
    public Vector3 Velocity { get; private set; }
    public Vector3 Heading { get; private set; } = Vector3.forward;   // where the head points, on the surface plane
    public float HeadingError { get; private set; }                   // degrees the body still has to turn
    public float TurnRate { get; private set; }                       // degrees per second, this frame
    public bool IsCrawling { get; private set; }
    public bool IsSprinting { get; private set; }
    public Vector3 LineAnchor { get; private set; }
    public float LineLength { get; private set; }
    public bool LineVisible => Mode != LineMode.None;
    /// Points where the line bends around geometry, from the anchor toward the spider.
    public IReadOnlyList<Vector3> LineWraps => wraps;
    public Vector3 SurfacePoint { get; private set; }
    public float LastLandingSpeed { get; private set; }
    /// Degrees between the body's up and the surface at the moment of the last landing.
    public float LastLandingMisalignment { get; private set; }
    public float AirTime { get; private set; }
    public bool LandingAhead { get; private set; }
    public Vector3 LandingPoint { get; private set; }
    public Vector3 LandingNormal { get; private set; }
    public float TimeToLanding { get; private set; }
    public string Notice { get; private set; }

    float hover, holdTimer, landDip, landDipVelocity, noticeTime;
    float detachTime = -10f;
    Vector3 detachNormal;
    WebAim.Target lineTarget;
    readonly List<Vector3> wraps = new List<Vector3>();
    Vector3 bodyRestLocal, lastVelocity, smoothAccel;
    Quaternion bodyRestLocalRotation;
    float bodyLift, roll;

    void Awake()
    {
        hover = hoverHeight;
        Up = transform.up;
        Heading = ModelForward(transform.rotation);
        if (visualBody) { bodyRestLocal = visualBody.localPosition; bodyRestLocalRotation = visualBody.localRotation; }
        if (!gait) gait = GetComponent<SurfaceGait>();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        TraversalInput input = TraversalLab.Current;
        IsCrawling = input.crawl && State == TraversalState.Surface;
        IsSprinting = input.sprint && !IsCrawling;

        HandleLineInput(input, dt);
        switch (State)
        {
            case TraversalState.Surface: UpdateSurface(input, dt); break;
            case TraversalState.Air: UpdateAir(input, dt); break;
            case TraversalState.Line: UpdateLine(input, dt); break;
        }
        noticeTime -= dt;
        if (noticeTime <= 0f) Notice = null;
    }

    void LateUpdate()
    {
        // After the gait (Update) and before the leg IK solves: shift the body's weight.
        float dt = Time.deltaTime;
        if (dt > 0f) UpdateBodyWeight(dt);
    }

    // ---------------------------------------------------------------- on a surface

    void UpdateSurface(TraversalInput input, float dt)
    {
        LandingAhead = false;
        Vector3 viewForward = OnPlane(view ? view.YawForward : Heading, Up, Heading);
        HeadingError = Vector3.SignedAngle(Heading, viewForward, Up);

        // Feet lead sharp turns: the body waits until a foot is visibly lifted into the turn, then
        // follows at a bounded rate that drops further when the planted feet are stretched.
        bool feetLeading = !gait || Mathf.Abs(HeadingError) < footLeadAngle || gait.TurnLeadReady;
        float limit = maxTurnSpeed * (gait ? gait.SupportScale : 1f);
        float rate = feetLeading ? Mathf.Clamp(HeadingError / turnTime, -limit, limit) : 0f;
        float turn = rate * dt;
        if (Mathf.Abs(turn) > Mathf.Abs(HeadingError)) turn = HeadingError;
        TurnRate = turn / dt;
        Heading = Quaternion.AngleAxis(turn, Up) * OnPlane(Heading, Up, viewForward);

        // WASD relative to the view, on the surface plane. Hard acceleration and braking: no skating.
        Vector3 right = Vector3.Cross(Up, viewForward);
        Vector3 wish = Vector3.ClampMagnitude(right * input.move.x + viewForward * input.move.y, 1f);
        float speed = IsCrawling ? crawlSpeed : IsSprinting ? sprintSpeed : walkSpeed;
        Vector3 velocity = Vector3.ProjectOnPlane(Velocity, Up);
        Vector3 target = wish * speed;
        bool speedingUp = target.sqrMagnitude > velocity.sqrMagnitude && Vector3.Dot(target, velocity) >= 0f;
        float accel = (speedingUp ? acceleration : braking) * Mathf.Max(1f, speed / walkSpeed);
        Velocity = Vector3.MoveTowards(velocity, target, accel * dt);

        hover = Mathf.MoveTowards(hover, IsCrawling ? crawlHoverHeight : hoverHeight, dt * 1.5f);

        Vector3 pos = transform.position;
        Vector3 step = Velocity * dt;
        // Never push into what is ahead: go as far as it allows, then carry on along its face.
        // The surface probe turns the spider onto that face over the next few frames.
        if (step.sqrMagnitude > 1e-8f &&
            Physics.SphereCast(pos, 0.2f, step.normalized, out RaycastHit block, step.magnitude + 0.2f, surfaceMask, QueryTriggerInteraction.Ignore))
        {
            Vector3 free = step.normalized * Mathf.Max(0f, block.distance - 0.2f);
            step = free + Vector3.ProjectOnPlane(step - free, block.normal);
        }
        pos += step;

        if (!ProbeSurface(pos, out Vector3 contact, out Vector3 normal)) { EnterAir(); return; }
        Up = Vector3.Slerp(Up, normal, 1f - Mathf.Exp(-surfaceAlign * dt)).normalized;
        SurfacePoint = contact;
        pos = Vector3.Lerp(pos, contact + Up * hover, 1f - Mathf.Exp(-25f * dt));

        // Keep heading and speed on the (possibly new) surface plane, so corners don't eat momentum.
        Heading = OnPlane(Heading, Up, viewForward);
        float keep = Velocity.magnitude;
        Velocity = Vector3.ProjectOnPlane(Velocity, Up).normalized * keep;
        transform.SetPositionAndRotation(pos, Orientation(Heading, Up));

        if (input.jumpPressed) Jump();
    }

    /// Rays fan out under and ahead of the body. Their averaged normal turns the spider onto a wall
    /// it walks into (inner corners). When nothing is underneath, a ray wraps back around the edge
    /// (outer corners). Returns false when there is nothing to hold on to.
    bool ProbeSurface(Vector3 pos, out Vector3 contact, out Vector3 normal)
    {
        Vector3 up = Up;
        Vector3 forward = Velocity.sqrMagnitude > 0.01f ? Vector3.ProjectOnPlane(Velocity, up).normalized : Heading;
        Vector3 side = Vector3.Cross(up, forward);
        Vector3 origin = pos + up * 0.3f;
        float reach = 0.3f + hover + 0.6f;
        Vector3 sum = Vector3.zero;
        contact = pos - up * hover;
        normal = up;

        bool grounded = Cast(origin, -up, reach, out RaycastHit down);
        if (grounded) { sum += down.normal * 2f; contact = down.point; }

        foreach (Vector3 dir in new[] { -up + forward, -up - forward, -up + side, -up - side })
            if (Cast(origin, dir.normalized, reach * 1.3f, out RaycastHit h))
                sum += h.normal * (1f - h.distance / (reach * 1.3f));

        float aheadReach = 0.55f + hover + Velocity.magnitude * 0.08f;
        if (Cast(origin, forward, aheadReach, out RaycastHit ahead))
        {
            // Inner corner: the closer the face ahead, the more it decides which way is up.
            // Within touching distance it takes over completely, so the spider commits to the climb.
            float closeness = 1f - ahead.distance / aheadReach;
            sum += ahead.normal * (ahead.distance < hover + 0.3f ? 20f : 3f * closeness);
        }

        if (!grounded)
        {
            // Outer corner: from just below the edge, look back under the body for the face we are rounding.
            Vector3 under = pos - up * (hover + 0.3f) + forward * 0.1f;
            if (Cast(under, -forward, 1.2f, out RaycastHit wrap))
            {
                sum += wrap.normal * 3f;
                contact = wrap.point;
                grounded = true;
            }
        }
        if (!grounded) return false;
        normal = sum.sqrMagnitude > 1e-6f ? sum.normalized : up;
        return true;
    }

    bool Cast(Vector3 origin, Vector3 dir, float length, out RaycastHit hit) =>
        Physics.Raycast(origin, dir, out hit, length, surfaceMask, QueryTriggerInteraction.Ignore);

    // Remember the surface we are leaving, so we don't grab it again a moment later.
    void MarkDetach() { detachTime = Time.time; detachNormal = Up; }
    bool JustLeft(Vector3 normal) => Time.time - detachTime < 0.3f && Vector3.Dot(normal, detachNormal) > 0.7f;

    void Jump()
    {
        MarkDetach();
        Velocity += Up * jumpSpeed;
        transform.position += Up * 0.05f;
        EnterAir();
    }

    void EnterAir()
    {
        State = TraversalState.Air;
        AirTime = 0f;
        HeadingError = 0f;
        TurnRate = 0f;
    }

    // ---------------------------------------------------------------- in the air

    void UpdateAir(TraversalInput input, float dt)
    {
        AirTime += dt;
        Vector3 forward = OnPlane(view ? view.YawForward : Heading, Vector3.up, Heading);
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 wish = Vector3.ClampMagnitude(right * input.move.x + forward * input.move.y, 1f);
        Velocity += (Vector3.down * gravity + wish * airControl) * dt;

        // Right itself, then turn to meet the surface it is about to land on.
        PredictLanding(true);
        Vector3 wantUp = Vector3.up;
        float rate = 4f;
        if (LandingAhead && TimeToLanding < 0.35f) { wantUp = LandingNormal; rate = 10f; }
        Up = Vector3.Slerp(Up, wantUp, 1f - Mathf.Exp(-rate * dt)).normalized;
        Heading = OnPlane(forward, Up, Heading);
        if (MoveAndCatch(dt)) return;
        OrientInFlight(dt);
    }

    /// Looks ahead along the flight path for the surface the spider will reach.
    void PredictLanding(bool withGravity)
    {
        LandingAhead = false;
        Vector3 p = transform.position, v = Velocity;
        const float slice = 0.05f;
        for (float t = 0f; t < landingLookahead; t += slice)
        {
            Vector3 next = p + v * slice;
            Vector3 d = next - p;
            if (d.sqrMagnitude > 1e-8f &&
                Physics.SphereCast(p, 0.3f, d.normalized, out RaycastHit hit, d.magnitude, surfaceMask, QueryTriggerInteraction.Ignore) &&
                !JustLeft(hit.normal))
            {
                LandingAhead = true;
                LandingPoint = hit.point;
                LandingNormal = hit.normal;
                TimeToLanding = t + slice * hit.distance / d.magnitude;
                return;
            }
            p = next;
            if (withGravity) v += Vector3.down * gravity * slice;
        }
    }

    /// Moves by the current velocity and grabs the first surface in the way.
    bool MoveAndCatch(float dt)
    {
        Vector3 step = Velocity * dt;
        Vector3 pos = transform.position;
        if (step.sqrMagnitude > 1e-10f &&
            Physics.SphereCast(pos, 0.3f, step.normalized, out RaycastHit hit, step.magnitude + 0.05f, surfaceMask, QueryTriggerInteraction.Ignore))
        {
            // On a rappel line the spider hangs: it slides along walls it brushes and along the face
            // its line is stuck to (the line keeps hold); it only grabs other ground below it, or a
            // wall it is swung into hard.
            // (A sphere touching the lip reports a slanted edge normal, so test the contact point
            // against the anchor's plane rather than the normal alone.)
            bool anchorFace = Vector3.Dot(hit.normal, lineTarget.normal) > 0.3f &&
                              Mathf.Abs(Vector3.Dot(hit.point - LineAnchor, lineTarget.normal)) < 0.1f;
            bool brush = Mode == LineMode.Rappel &&
                         (anchorFace || hit.normal.y < 0.5f && Vector3.Dot(Velocity, -hit.normal) < 3f);
            if (!JustLeft(hit.normal) && !brush)
            {
                Land(hit.point, hit.normal);
                return true;
            }
            // Brush along the surface we just left instead of grabbing it again.
            Velocity = Vector3.ProjectOnPlane(Velocity, hit.normal);
            step = Vector3.ProjectOnPlane(step, hit.normal) + hit.normal * 0.02f;
        }
        transform.position = pos + step;
        return false;
    }

    void Land(Vector3 point, Vector3 normal)
    {
        LastLandingSpeed = Mathf.Max(0f, Vector3.Dot(Velocity, -normal));
        LastLandingMisalignment = Vector3.Angle(Up, normal);
        State = TraversalState.Surface;
        Mode = LineMode.None;
        wraps.Clear();
        LandingAhead = false;
        Up = Vector3.Slerp(Up, normal, 0.6f).normalized;
        Heading = OnPlane(view ? view.YawForward : Heading, Up, Heading);
        Velocity = Vector3.ProjectOnPlane(Velocity, normal) * 0.35f;
        SurfacePoint = point;
        transform.SetPositionAndRotation(point + normal * hover, Orientation(Heading, Up));
        landDip = Mathf.Clamp(LastLandingSpeed * 0.02f, 0.03f, 0.16f);
    }

    void OrientInFlight(float dt)
    {
        Quaternion target = Orientation(OnPlane(Heading, Up, transform.forward), Up);
        transform.rotation = Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-10f * dt));
    }

    // ---------------------------------------------------------------- web lines

    void HandleLineInput(TraversalInput input, float dt)
    {
        if (input.rappelPressed)
        {
            if (State == TraversalState.Line && Mode == LineMode.Rappel) Release(false);
            else if (State == TraversalState.Surface) StartRappel();
        }
        if (input.jumpPressed && State == TraversalState.Line) Release(true);

        if (input.firePressed)
        {
            WebAim.Target target = aim ? aim.Current : default;
            if (!target.valid) { if (aim) aim.ShowMiss(); Tell("No surface in range"); }
            else
            {
                lineTarget = target;
                LineAnchor = target.point;
                LineLength = Vector3.Distance(transform.position, target.point);
                wraps.Clear();
                Mode = LineMode.Pending;
                holdTimer = 0f;
                if (aim) aim.ShowShot();
            }
        }

        if (Mode == LineMode.Pending)
        {
            holdTimer += dt;
            if (!input.fireHeld) BeginZip();
            else if (holdTimer >= swingHoldDelay) BeginSwing();
        }
        else if (Mode == LineMode.Swing && !input.fireHeld) ReleaseSwing();
    }

    void BeginZip()
    {
        Mode = LineMode.Zip;
        if (State == TraversalState.Surface) { MarkDetach(); transform.position += Up * 0.1f; }
        State = TraversalState.Line;
    }

    void BeginSwing()
    {
        Mode = LineMode.Swing;
        if (State == TraversalState.Surface)
        {
            MarkDetach();
            // From the ground the line yanks the spider up into the swing.
            Velocity += Up * jumpSpeed * 0.5f;
            transform.position += Up * 0.15f;
            LineLength *= 0.85f;
        }
        // Keep the bottom of the arc clear of whatever is under the anchor.
        if (Physics.Raycast(LineAnchor + lineTarget.normal * 0.05f, Vector3.down, out RaycastHit ground, 60f, surfaceMask, QueryTriggerInteraction.Ignore))
            LineLength = Mathf.Min(LineLength, Mathf.Max(1.5f, LineAnchor.y - ground.point.y - 1.8f));
        State = TraversalState.Line;
    }

    void StartRappel()
    {
        bool ledge = Up.y > 0.5f && !Physics.Raycast(transform.position + Heading * 0.8f, Vector3.down, hover + 1.5f, surfaceMask, QueryTriggerInteraction.Ignore);
        if (Up.y > 0.5f && !ledge) { Tell("Rappel from a wall, ceiling or ledge edge"); return; }
        LineAnchor = SurfacePoint;
        LineLength = hover + 0.6f;
        reelRate = ledge ? reelSpeed * 0.5f : 0f; // off a ledge the line is already running out
        lineTarget = new WebAim.Target { valid = true, point = SurfacePoint, normal = Up };
        wraps.Clear();
        Mode = LineMode.Rappel;
        MarkDetach();
        // Off a ledge, push out far enough to clear the lip; the line then bends over the edge.
        Velocity = Up * (ledge ? 1.0f : 1.2f) + (ledge ? Heading * 2.4f : Vector3.zero);
        State = TraversalState.Line;
        if (aim) aim.ShowShot();
    }

    /// A rappel line works like a braked descender: the line is always taut (slack is taken up at
    /// once, so there is no free fall), the spider moves along it at the pay-out speed, and any
    /// faster motion is braked at a bounded rate instead of stopped dead.
    void HoldRappel(Vector3 fromPin, float length, float free, float dt)
    {
        if (length < 1e-3f) return;
        if (length < free) { LineLength = WrappedLength() + Mathf.Max(0.5f, length); free = length; }
        Vector3 n = fromPin / length;
        float wanted = reelRate - (length - free) * 4f; // pay-out speed, plus a gentle pull back to length
        float radial = Vector3.Dot(Velocity, n);
        if (radial > wanted) Velocity -= n * Mathf.Min(radial - wanted, rappelBrake * dt);
    }

    /// On a rappel line the spider settles against walls instead of bumping into them: whatever part
    /// of its motion heads into a wall it will reach within 0.15 s is braked (at most rappelBrake),
    /// so it arrives slowly rather than being stopped dead by the collision.
    void EaseIntoWalls(float dt)
    {
        float speed = Velocity.magnitude;
        if (speed < 0.05f) return;
        if (!Physics.SphereCast(transform.position, 0.3f, Velocity / speed, out RaycastHit hit, speed * 0.15f + 0.05f, surfaceMask, QueryTriggerInteraction.Ignore)) return;
        // Ground below is a landing, except the face the line is stuck to (crossing a ledge top).
        bool anchorFace = Vector3.Dot(hit.normal, lineTarget.normal) > 0.3f &&
                          Mathf.Abs(Vector3.Dot(hit.point - LineAnchor, lineTarget.normal)) < 0.1f;
        if (hit.normal.y >= 0.5f && !anchorFace) return;
        float into = Vector3.Dot(Velocity, -hit.normal);
        if (into > 0f) Velocity += hit.normal * Mathf.Min(into, rappelBrake * dt);
    }

    // Letting go of a swing gives a small upward pop, so the arc carries over a lip instead of into it.
    void ReleaseSwing()
    {
        Velocity += Vector3.up * 2.5f;
        Mode = LineMode.None;
        wraps.Clear();
        EnterAir();
    }

    public void Release(bool boost)
    {
        if (boost) Velocity += Vector3.up * 3f + Velocity.normalized * 1.5f;
        Mode = LineMode.None;
        wraps.Clear();
        EnterAir();
    }

    // The line is held just off the surface it is stuck to, so line-of-sight tests start in free space.
    Vector3 AnchorPoint => LineAnchor + lineTarget.normal * 0.05f;
    Vector3 Pin => wraps.Count > 0 ? wraps[wraps.Count - 1] : AnchorPoint;

    float WrappedLength()
    {
        float length = 0f;
        Vector3 previous = AnchorPoint;
        foreach (var w in wraps) { length += Vector3.Distance(previous, w); previous = w; }
        return length;
    }

    void UpdateLine(TraversalInput input, float dt)
    {
        Vector3 forward = OnPlane(view ? view.YawForward : Heading, Vector3.up, Heading);
        Vector3 right = Vector3.Cross(Vector3.up, forward);

        if (Mode == LineMode.Zip)
        {
            Vector3 toAnchor = LineAnchor - transform.position;
            float distance = toAnchor.magnitude;
            Vector3 dir = toAnchor / Mathf.Max(distance, 1e-4f);
            Velocity = Vector3.MoveTowards(Velocity, dir * zipSpeed, 60f * dt);
            LineLength = distance;
            if (distance < hover + 0.45f) { Land(lineTarget.point, lineTarget.normal); return; }
            Heading = OnPlane(dir, Up, Heading);
            Up = Vector3.Slerp(Up, OnPlane(Vector3.up, dir, -lineTarget.normal), 1f - Mathf.Exp(-8f * dt)).normalized;
            if (MoveAndCatch(dt)) return;
            // Something got between us and the target: let go cleanly instead of pulling through it.
            if (Physics.Linecast(transform.position, AnchorPoint, surfaceMask, QueryTriggerInteraction.Ignore))
            { Tell("Line snagged"); Release(false); return; }
            OrientInFlight(dt);
            return;
        }

        Vector3 push = right * input.move.x;
        if (Mode == LineMode.Rappel)
        {
            // Line is paid out (or reeled in) at a rate that eases toward what the player asks for, so
            // starting and stopping the descent is smooth. Right after dropping, it pays out a little on
            // its own so the spider settles a body length below where it left.
            float wanted = -input.move.y * reelSpeed;
            if (input.move.y == 0f && LineLength < rappelSettleLength) wanted = reelSpeed * 0.5f;
            reelRate = Mathf.MoveTowards(reelRate, wanted, reelAccel * dt);
            LineLength = Mathf.Clamp(LineLength + reelRate * dt, WrappedLength() + 0.5f, maxLineLength);
        }
        else
            push += forward * input.move.y;
        Velocity += (Vector3.down * gravity + push * swingPush) * dt;
        Velocity *= 1f - 0.1f * dt;
        // A rappel is a controlled descent, not a pendulum: sideways motion dies out quickly, so the
        // spider settles hanging beside the wall instead of swinging back into it.
        if (Mode == LineMode.Rappel)
        {
            Velocity -= Vector3.ProjectOnPlane(Velocity, Vector3.up) * (1f - Mathf.Exp(-rappelDamping * dt));
            EaseIntoWalls(dt);
        }

        PredictLanding(true);
        if (MoveAndCatch(dt)) return;

        // The line bends around anything it now passes through, and straightens when that clears.
        Vector3 body = transform.position;
        if (Physics.Linecast(Pin, body, out RaycastHit snag, surfaceMask, QueryTriggerInteraction.Ignore) && snag.distance > 0.05f)
            wraps.Add(snag.point + snag.normal * 0.05f);
        else if (wraps.Count > 0)
        {
            Vector3 before = wraps.Count > 1 ? wraps[wraps.Count - 2] : AnchorPoint;
            if (!Physics.Linecast(before, body, surfaceMask, QueryTriggerInteraction.Ignore)) wraps.RemoveAt(wraps.Count - 1);
        }

        float free = Mathf.Max(0.3f, LineLength - WrappedLength());
        Vector3 fromPin = body - Pin;
        float length = fromPin.magnitude;
        if (Mode == LineMode.Rappel)
            HoldRappel(fromPin, length, free, dt);
        // Keep within the line's free length around the last bend. The correction is swept, so it
        // can never pull the spider into geometry: if something is in the way, it grabs that instead.
        else if (length > free)
        {
            Vector3 n = fromPin / length;
            Vector3 corrected = Pin + n * free;
            Vector3 move = corrected - body;
            if (Physics.SphereCast(body, 0.25f, move.normalized, out RaycastHit stop, move.magnitude, surfaceMask, QueryTriggerInteraction.Ignore) &&
                !JustLeft(stop.normal))
            {
                // Rappelling, the line just holds the spider against the wall it hangs beside.
                if (Mode != LineMode.Rappel) { Land(stop.point, stop.normal); return; }
                corrected = body + move.normalized * Mathf.Max(0f, stop.distance - 0.01f);
                Velocity = Vector3.ProjectOnPlane(Velocity, stop.normal);
            }
            transform.position = corrected;
            if (Vector3.Dot(Velocity, n) > 0f) Velocity = Vector3.ProjectOnPlane(Velocity, n);
        }

        // Hang with the back toward the line, turning to meet a surface it is about to reach.
        Vector3 toPin = (Pin - transform.position).normalized;
        bool willGrab = LandingAhead && TimeToLanding < 0.3f && (Mode != LineMode.Rappel || LandingNormal.y >= 0.5f);
        Vector3 wantUp = willGrab ? LandingNormal : toPin;
        Up = Vector3.Slerp(Up, wantUp, 1f - Mathf.Exp(-6f * dt)).normalized;
        Heading = OnPlane(forward, Up, Heading);
        OrientInFlight(dt);
    }

    // ---------------------------------------------------------------- body weight

    /// The torso rides on its legs: it settles toward the planted feet, rises a little while feet
    /// swing, leans into acceleration, rolls into turns and dips on landing.
    void UpdateBodyWeight(float dt)
    {
        Vector3 accel = (Velocity - lastVelocity) / dt;
        lastVelocity = Velocity;
        smoothAccel = Vector3.Lerp(smoothAccel, accel, 1f - Mathf.Exp(-8f * dt));
        landDip = Mathf.SmoothDamp(landDip, 0f, ref landDipVelocity, 0.12f, Mathf.Infinity, dt);
        if (!visualBody) return;

        bool onSurface = State == TraversalState.Surface;
        float lift = 0f;
        if (onSurface && gait)
            lift = gait.PlantedHeightOffset * 0.5f + stepBob * Mathf.Clamp01(gait.Airborne / 4f);
        bodyLift = Mathf.Lerp(bodyLift, lift, 1f - Mathf.Exp(-12f * dt));

        Vector3 lateral = onSurface ? Vector3.ProjectOnPlane(smoothAccel, Up) : Vector3.zero;
        float leanAngle = Mathf.Min(maxLean, lateral.magnitude * leanPerAccel);
        Quaternion lean = leanAngle > 0.01f ? Quaternion.AngleAxis(leanAngle, Vector3.Cross(Up, lateral.normalized)) : Quaternion.identity;
        roll = Mathf.Lerp(roll, onSurface ? Mathf.Clamp(-TurnRate * rollPerTurn / 100f, -6f, 6f) : 0f, 1f - Mathf.Exp(-10f * dt));
        Quaternion turnRoll = Quaternion.AngleAxis(roll, Heading);

        visualBody.localPosition = bodyRestLocal;
        visualBody.localRotation = bodyRestLocalRotation;
        visualBody.position += transform.up * (bodyLift - landDip);
        visualBody.rotation = lean * turnRoll * visualBody.rotation;
    }

    // ---------------------------------------------------------------- shared

    public void ResetTo(Vector3 position, Quaternion rotation)
    {
        State = TraversalState.Surface;
        Mode = LineMode.None;
        wraps.Clear();
        Velocity = lastVelocity = smoothAccel = Vector3.zero;
        Up = rotation * Vector3.up;
        Heading = ModelForward(rotation);
        HeadingError = TurnRate = 0f;
        LandingAhead = false;
        hover = hoverHeight;
        transform.SetPositionAndRotation(position, rotation);
        if (ProbeSurface(position, out Vector3 contact, out _)) SurfacePoint = contact;
    }

    void Tell(string text) { Notice = text; noticeTime = 1.5f; }

    public Vector3 ModelForward(Quaternion rotation) => rotation * Quaternion.Euler(0f, modelForwardYaw, 0f) * Vector3.forward;
    public Quaternion Orientation(Vector3 forward, Vector3 up) =>
        Quaternion.LookRotation(forward, up) * Quaternion.Euler(0f, -modelForwardYaw, 0f);

    /// Direction v flattened onto the plane with normal n; falls back when v is (nearly) along n.
    public static Vector3 OnPlane(Vector3 v, Vector3 n, Vector3 fallback)
    {
        Vector3 p = Vector3.ProjectOnPlane(v, n);
        if (p.sqrMagnitude < 1e-4f) p = Vector3.ProjectOnPlane(fallback, n);
        if (p.sqrMagnitude < 1e-4f) p = Vector3.ProjectOnPlane(Vector3.forward, n);
        if (p.sqrMagnitude < 1e-4f) p = Vector3.ProjectOnPlane(Vector3.right, n);
        return p.normalized;
    }
}
