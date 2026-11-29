using UnityEngine;

/// Third-person orbit camera for a spider that walks on floors, walls and ceilings.
///
/// Each frame it solves ONE pose, in this order:
///   1. boom direction: the mouse's yaw/pitch around the orbit up, plus an automatic lift when the
///      view from there would be crowded or hidden (never while aiming);
///   2. collision: walls behind push the camera in, a lip or pillar hiding the body pulls it in a
///      little (never closer than minBodyDistance), a tight corner makes it rise;
///   3. smoothing: boom length and rise ease (a wall behind still pushes in at once); the boom
///      direction follows the mouse exactly, so turning never lags;
///   4. direction: it looks at the spider from wherever it ended up (aiming instead looks exactly
///      where the mouse points, so the reticle is honest);
///   5. horizon: rolls gently toward the surface's up at a bounded speed.
/// Because the direction is derived from the final position, the spider cannot end up off screen
/// while the camera has a clear view of it.
[DefaultExecutionOrder(50)]
public class TraversalCamera : MonoBehaviour
{
    public SpiderTraversal spider;
    public float distance = 5.5f, aimDistance = 3.2f, aimShoulder = 0.7f, pivotHeight = 0.8f;
    public float sensitivity = 2.2f, minPitch = -60f, maxPitch = 70f;
    [Tooltip("Degrees looking down at the start.")]
    public float pitch = 18f;
    [Tooltip("How quickly the view's up follows a new surface.")]
    public float upFollow = 5f;
    public float collisionRadius = 0.3f;
    public LayerMask collisionMask = ~(1 << 2);
    [Tooltip("Below this distance the camera looks from higher up rather than crowding the spider.")]
    public float comfortDistance = 2.4f;
    [Tooltip("The camera keeps at least this far from the body.")]
    public float minBodyDistance = 2.5f;
    [Tooltip("Seconds the camera's rise takes to settle (its boom length growing back takes three times this).")]
    public float positionSmoothing = 0.1f;
    [Tooltip("The camera looks at this point above the body (along the orbit up); same as pivotHeight keeps the open-space view identical to a plain orbit.")]
    public float lookHeight = 0.8f;
    [Tooltip("After this long without mouse movement, a view left looking upward eases back to the rest pitch.")]
    public float recenterDelay = 0.6f, recenterSpeed = 50f;
    [Tooltip("Fastest the horizon may roll (degrees per second), and how fast that speed builds up.")]
    public float maxUpTurn = 120f, upTurnAccel = 240f;
    [Tooltip("Fastest the orbit may swing to a new up (degrees per second), and how fast that speed builds up.")]
    public float maxOrbitTurn = 360f, orbitTurnAccel = 1440f;

    /// The horizon on screen lines up with this. Turns slowly.
    public Vector3 FrameUp { get; private set; } = Vector3.up;
    /// The up the camera orbits around (where it sits, and what mouse yaw turns around). Turns
    /// faster than the horizon, so after leaving a ceiling the camera swings round to above the
    /// spider, out of the floor's way, while the horizon still rolls over gently.
    public Vector3 OrbitUp { get; private set; } = Vector3.up;
    public Vector3 YawForward { get; private set; } = Vector3.forward;
    public float CurrentDistance { get; private set; }
    public Vector3 Pivot { get; private set; }

    Vector3 pivotVelocity;
    float reachVelocity, currentRise, riseVelocity;
    float aimBlend, autoLift, autoLiftVelocity, autoYaw, autoYawVelocity, restPitch, idleLook;
    [Tooltip("Fastest the camera swings sideways on its own to find a clear view (degrees per second).")]
    public float maxAutoYaw = 90f;
    float upTurnSpeed, orbitTurnSpeed;

    void Awake() => restPitch = pitch;

    void Start() => Snap();

    public void Snap()
    {
        if (!spider) return;
        FrameUp = OrbitUp = spider.Up;
        upTurnSpeed = orbitTurnSpeed = 0f;
        YawForward = SpiderTraversal.OnPlane(spider.Heading, OrbitUp, Vector3.forward);
        Pivot = SafePivot();
        pivotVelocity = Vector3.zero;
        reachVelocity = riseVelocity = currentRise = 0f;
        autoLift = autoLiftVelocity = autoYaw = autoYawVelocity = 0f;
        Place(0f);
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || !spider) return;
        TraversalInput input = TraversalLab.Current;

        // Both ups ease toward the surface (world up in the air), each at its own bounded speed.
        // The orbit carries the yaw along, so there is no snap at corners.
        Vector3 targetUp = spider.State == TraversalState.Surface ? spider.Up : Vector3.up;
        Quaternion orbitTurn = TurnToward(OrbitUp, targetUp, ref orbitTurnSpeed, maxOrbitTurn, orbitTurnAccel, dt);
        YawForward = orbitTurn * YawForward;
        OrbitUp = (orbitTurn * OrbitUp).normalized;
        FrameUp = (TurnToward(FrameUp, targetUp, ref upTurnSpeed, maxUpTurn, upTurnAccel, dt) * FrameUp).normalized;

        YawForward = Quaternion.AngleAxis(input.look.x * sensitivity, OrbitUp) * YawForward;
        YawForward = SpiderTraversal.OnPlane(YawForward, OrbitUp, transform.forward);
        pitch = Mathf.Clamp(pitch - input.look.y * sensitivity, minPitch, maxPitch);

        // A view left looking up (after aiming at an anchor overhead, say) drifts back down once the
        // mouse rests. Looking down is left alone.
        idleLook = input.look.sqrMagnitude > 1e-6f || input.aimHeld ? 0f : idleLook + dt;
        if (idleLook > recenterDelay && pitch < restPitch)
            pitch = Mathf.MoveTowards(pitch, restPitch, recenterSpeed * dt);

        Pivot = Vector3.SmoothDamp(Pivot, SafePivot(), ref pivotVelocity, 0.05f, Mathf.Infinity, dt);
        aimBlend = Mathf.MoveTowards(aimBlend, input.aimHeld ? 1f : 0f, dt * 6f);
        Place(dt);
    }

    void Place(float dt)
    {
        bool aiming = TraversalLab.Current.aimHeld;
        float wanted = Mathf.Lerp(distance, aimDistance, aimBlend);
        Vector3 body = spider.transform.position + spider.Up * 0.2f;

        // 1. Boom direction.
        Vector2 needed = aiming ? Vector2.zero : FindView(wanted);
        // When the current view is badly blocked (the boom would collapse onto the body), move to the
        // clear view quickly; otherwise gently.
        bool cramped = !aiming && Clearance(pitch + autoLift, autoYaw, wanted) < 1.2f;
        float liftTime = aiming ? 0.06f : cramped ? 0.12f : needed.x > autoLift ? 0.3f : 0.6f;
        autoLift = dt <= 0f ? needed.x
            : Mathf.SmoothDamp(autoLift, needed.x, ref autoLiftVelocity, liftTime, cramped ? 720f : 200f, dt);
        float yawTarget = autoYaw + Mathf.DeltaAngle(autoYaw, needed.y);
        autoYaw = dt <= 0f ? needed.y
            : Mathf.SmoothDamp(autoYaw, yawTarget, ref autoYawVelocity, aiming ? 0.06f : cramped ? 0.12f : 0.4f, aiming || cramped ? 1000f : maxAutoYaw, dt);
        Quaternion boom = Rotation(Mathf.Clamp(pitch + autoLift, -85f, 85f), autoYaw);
        Vector3 back = boom * Vector3.back;
        Vector3 origin = Pivot;
        Vector3 shoulder = boom * Vector3.right * (aimShoulder * aimBlend);
        if (shoulder.sqrMagnitude > 1e-6f &&
            Physics.SphereCast(origin, collisionRadius, shoulder.normalized, out RaycastHit side, shoulder.magnitude, collisionMask, QueryTriggerInteraction.Ignore))
            shoulder = shoulder.normalized * Mathf.Max(0f, side.distance - 0.05f);
        origin += shoulder;

        // 2-3. Collision, with the boom length and the rise eased (the boom direction itself follows
        // the mouse 1:1, so turning the view never lags). A wall behind still pushes in at once.
        float wallLimit = Clearance(origin, back, wanted);
        float reach = wallLimit;
        if (Physics.Linecast(body, origin + back * reach, out RaycastHit cover, collisionMask, QueryTriggerInteraction.Ignore))
            reach = Mathf.Min(reach, Mathf.Max(minBodyDistance, Vector3.Distance(origin, cover.point) - 0.3f));
        CurrentDistance = dt <= 0f ? reach
            : Mathf.Min(wallLimit, Mathf.SmoothDamp(CurrentDistance, reach, ref reachVelocity, reach < CurrentDistance ? 0.08f : positionSmoothing * 3f, Mathf.Infinity, dt));
        Vector3 position = origin + back * CurrentDistance;
        float rise = Mathf.Max(0f, minBodyDistance - Vector3.Distance(position, body));
        currentRise = dt <= 0f ? rise : Mathf.SmoothDamp(currentRise, rise, ref riseVelocity, positionSmoothing, Mathf.Infinity, dt);
        if (currentRise > 0f && Physics.SphereCast(position, collisionRadius * 0.8f, OrbitUp, out RaycastHit above, currentRise + 0.05f, collisionMask, QueryTriggerInteraction.Ignore))
            currentRise = Mathf.Min(currentRise, Mathf.Max(0f, above.distance - 0.05f));
        position += OrbitUp * currentRise;

        // 4. Direction: at the spider, or exactly along the mouse while aiming.
        Vector3 toLook = body + OrbitUp * lookHeight - position;
        // (The boom's own up is the hint: unlike OrbitUp it never lines up with the look direction,
        // so looking down from overhead cannot flip the view around.)
        Quaternion lookAtBody = toLook.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(toLook, boom * Vector3.up) : boom;
        Quaternion view = Quaternion.Slerp(lookAtBody, boom, aimBlend);

        // 5. Horizon. Carry last frame's camera up over onto the new view direction (so a change of
        // direction alone never rolls the picture), then roll it toward the surface's up by at most
        // maxUpTurn this frame. This caps the roll actually seen, whatever the frames underneath do.
        Vector3 forward = view * Vector3.forward;
        Vector3 carried = Vector3.ProjectOnPlane(dt <= 0f ? FrameUp : transform.up, forward);
        if (carried.sqrMagnitude < 0.01f) carried = Vector3.ProjectOnPlane(view * Vector3.up, forward);
        Vector3 surfaceUp = Vector3.ProjectOnPlane(FrameUp, forward);
        Vector3 up = carried.normalized;
        if (surfaceUp.sqrMagnitude > 0.01f)
        {
            float roll = Vector3.SignedAngle(up, surfaceUp, forward);
            if (dt > 0f) roll = Mathf.Clamp(roll, -maxUpTurn * dt, maxUpTurn * dt);
            up = Quaternion.AngleAxis(roll, forward) * up;
        }
        transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, up));
    }

    /// The point the camera orbits: pivotHeight above the body along the orbit up, but never inside
    /// geometry (under a lip or a ceiling it stops short), so the boom never starts inside a wall.
    Vector3 SafePivot()
    {
        Vector3 body = spider.transform.position;
        float height = pivotHeight;
        if (Physics.SphereCast(body, collisionRadius, OrbitUp, out RaycastHit hit, pivotHeight, collisionMask, QueryTriggerInteraction.Ignore))
            height = Mathf.Max(0f, hit.distance - 0.05f);
        return body + OrbitUp * height;
    }

    /// Extra (pitch, yaw) that gives an uncrowded, unhidden view. First a little higher or lower,
    /// then further, up to near-overhead (next to a pillar or in a corner). Only if no height works
    /// (e.g. hanging below a lip with the view pointing into the wall) does it swing sideways too.
    /// Lower helps while still upside down after a ceiling.
    Vector2 FindView(float wanted)
    {
        float comfort = Mathf.Min(comfortDistance, wanted);
        if (GoodView(pitch, 0f, wanted, comfort)) return Vector2.zero;
        Vector2 best = Vector2.zero;
        float bestClearance = -1f;
        for (float extra = 10f; extra <= 170f; extra += 10f)
            foreach (float sign in new[] { 1f, -1f })
            {
                float tryPitch = pitch + sign * extra;
                if (tryPitch > 85f || tryPitch < -85f) continue;
                if (GoodView(tryPitch, 0f, wanted, comfort)) return new Vector2(sign * extra, 0f);
                float c = Clearance(tryPitch, 0f, wanted);
                if (c > bestClearance) { bestClearance = c; best = new Vector2(sign * extra, 0f); }
            }
        for (float yaw = 30f; yaw <= 180f; yaw += 30f)
            foreach (float sign in new[] { 1f, -1f })
                for (float extra = 0f; extra <= 40f; extra += 20f)
                {
                    float tryPitch = Mathf.Min(pitch + extra, 85f);
                    if (GoodView(tryPitch, sign * yaw, wanted, comfort)) return new Vector2(tryPitch - pitch, sign * yaw);
                    float c = Clearance(tryPitch, sign * yaw, wanted);
                    if (c > bestClearance + 0.5f) { bestClearance = c; best = new Vector2(tryPitch - pitch, sign * yaw); }
                }
        return best;
    }

    Quaternion Rotation(float viewPitch, float yawOffset = 0f) =>
        Quaternion.LookRotation(Quaternion.AngleAxis(yawOffset, OrbitUp) * SpiderTraversal.OnPlane(YawForward, OrbitUp, transform.forward), OrbitUp)
        * Quaternion.Euler(viewPitch, 0f, 0f);

    /// One frame's turn of an up vector toward a target: the turning speed builds up and eases off
    /// gradually and never exceeds `max` degrees per second.
    Quaternion TurnToward(Vector3 from, Vector3 to, ref float speed, float max, float accel, float dt)
    {
        float angle = Vector3.Angle(from, to);
        speed = Mathf.MoveTowards(speed, Mathf.Min(angle * upFollow, max), accel * dt);
        float step = Mathf.Min(angle, speed * dt);
        if (step < 1e-3f) return Quaternion.identity;
        Vector3 axis = Vector3.Cross(from, to);
        // Exactly upside down: turn about the view direction, keeping where the player looks.
        if (axis.sqrMagnitude < 1e-6f) axis = YawForward;
        return Quaternion.AngleAxis(step, axis.normalized);
    }

    float Clearance(float viewPitch, float yaw, float wanted) => Clearance(Pivot, Rotation(viewPitch, yaw) * Vector3.back, wanted);

    /// Room for the camera at this pitch, and a clear line from there to the body.
    bool GoodView(float viewPitch, float yaw, float wanted, float comfort)
    {
        float room = Clearance(viewPitch, yaw, wanted);
        if (room < comfort) return false;
        Vector3 cameraAt = Pivot + Rotation(viewPitch, yaw) * Vector3.back * room;
        Vector3 body = spider.transform.position + spider.Up * 0.2f;
        return !Physics.Linecast(body, cameraAt, collisionMask, QueryTriggerInteraction.Ignore);
    }

    float Clearance(Vector3 origin, Vector3 back, float wanted) =>
        Physics.SphereCast(origin, collisionRadius, back, out RaycastHit hit, wanted, collisionMask, QueryTriggerInteraction.Ignore)
            ? Mathf.Max(0.4f, hit.distance - 0.05f) : wanted;

    /// Turns the view so its centre points at a world position (used by tests and scripted shots).
    public void AimAt(Vector3 point)
    {
        Vector3 d = point - Pivot;
        YawForward = SpiderTraversal.OnPlane(d, OrbitUp, YawForward);
        float elevation = Mathf.Asin(Mathf.Clamp(Vector3.Dot(d.normalized, OrbitUp), -1f, 1f)) * Mathf.Rad2Deg;
        pitch = Mathf.Clamp(-elevation, minPitch, maxPitch);
        autoLift = autoLiftVelocity = autoYaw = autoYawVelocity = 0f;
        Place(0f);
    }
}
