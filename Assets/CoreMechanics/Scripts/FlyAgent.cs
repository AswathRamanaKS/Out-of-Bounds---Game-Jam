using System;
using System.Collections.Generic;
using UnityEngine;

public enum FlyState { Wander, Perched, Fleeing, Trapped, Gone }

/// A fly: wanders inside a FlightVolume, drifts toward attractors, lands on perches, flees from
/// FlyThreats and avoids obstacles. Web traps catch it (see WebTrap). It has no collider of its
/// own, so it never pushes physics objects around.
///
/// Identity and events:
///   - A *life* runs from Spawn until the fly is despawned, disabled or destroyed. `Life` counts lives.
///   - Trapped / Escaped fire once per *capture*; a fly that escapes can be caught again in the same life.
///   - Harvested fires at most once per life (it ends the life); Despawned fires exactly once per life.
/// Subscribers are never cleared by the fly; pooled flies keep their listeners across lives.
public class FlyAgent : MonoBehaviour
{
    public static readonly List<FlyAgent> Active = new List<FlyAgent>();

    [Header("Flight")]
    [Tooltip("The volume this fly lives in. Also its scope: attractors, threats and webs scoped to another volume ignore it.")]
    public FlightVolume volume;
    public float cruiseSpeed = 2.2f, fleeSpeed = 6.5f;
    [Tooltip("How fast the fly can change velocity (m/s per second).")]
    public float acceleration = 10f;
    [Tooltip("Fastest the flight direction turns (degrees per second).")]
    public float turnRate = 300f;
    [Tooltip("Seconds between picking new wander spots (randomised ±50%).")]
    public float wanderInterval = 1.6f;
    [Tooltip("Small random wobble on top of the flight path, for a buzzing look.")]
    public float jitter = 0.6f;
    public float volumeMargin = 0.6f;

    [Header("Obstacles")]
    public float lookAhead = 1.2f;
    public float bodyRadius = 0.08f;
    public LayerMask obstacles = ~(1 << 2);

    [Header("Perching")]
    [Range(0f, 1f)] public float perchChance = 0.35f;
    public Vector2 perchTime = new Vector2(2f, 5f);

    [Header("Fear")]
    [Tooltip("After the threat is gone, keep fleeing this long before calming down.")]
    public float recoverTime = 1.2f;

    [Header("Visual (optional)")]
    [Tooltip("Child that banks into turns and struggles when trapped; leave empty for none.")]
    public Transform visual;
    public Transform leftWing, rightWing;
    public float flapRate = 28f, flapAngle = 55f, maxBank = 40f;
    [Tooltip("Largest twist of the visual while struggling in a web (degrees).")]
    public float struggleAngle = 30f;

    public FlyState State { get; private set; } = FlyState.Gone;
    public Vector3 Velocity { get; private set; }
    /// Where the fly was at the start of this frame's movement.
    public Vector3 PreviousPosition { get; private set; }
    public WebTrap Trap { get; private set; }
    /// Counts lives (1 after the first spawn). Anything holding an old Life value knows the fly moved on.
    public int Life { get; private set; }
    /// Counts captures over all lives (each capture gets a new number).
    public int Capture { get; private set; }
    /// Where the fly is currently heading (wander or perch target).
    public Vector3 CurrentTarget => target;

    public event Action<FlyAgent> Trapped, Escaped, Harvested, Despawned;

    Vector3 target, perchNormal, lastVelocity;
    float retargetTimer, perchTimer, fearTimer, flapPhase, seed, bankAngle, cocoonTimer = -1f;
    bool scripted, lifeEnded = true, spawnBlocked;
    FlyAttractor perchTarget;
    readonly Dictionary<WebTrap, float> ignoreTrapUntil = new Dictionary<WebTrap, float>();

    void OnEnable()
    {
        if (!Active.Contains(this)) Active.Add(this);
        // Placed in a scene, or re-enabled after being disabled: start a new life where it is.
        // (If that spot is inside geometry it despawns on its first update instead.)
        if (lifeEnded) Spawn(transform.position, volume);
    }

    void OnDisable()
    {
        Active.Remove(this);
        EndLife(); // disabling or destroying ends the life, and the fly leaves its web
    }

    /// Starts a new life at (or as near as possible to) a position. Returns false, and does not
    /// start a life, if no free spot is found there: a fly never spawns inside geometry.
    public bool Spawn(Vector3 position, FlightVolume inVolume)
    {
        if (inVolume) volume = inVolume; // first, so the free-spot search stays inside the new volume
        EndLife();                       // a fly that is still alive finishes its old life first
        if (!FindFreeSpot(position, out Vector3 spot))
        {
            if (gameObject.activeInHierarchy) spawnBlocked = true; // deactivated on its next update
            return false;
        }

        Life++;
        lifeEnded = false;
        spawnBlocked = false;
        transform.position = PreviousPosition = target = spot;
        Velocity = UnityEngine.Random.onUnitSphere * cruiseSpeed * 0.5f;
        lastVelocity = Velocity;
        State = FlyState.Wander;
        Trap = null;
        scripted = false;
        perchTarget = null;
        cocoonTimer = -1f;
        fearTimer = perchTimer = retargetTimer = flapPhase = bankAngle = 0f;
        ignoreTrapUntil.Clear();
        seed = UnityEngine.Random.value * 100f;
        ResetVisual();
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        return true;
    }

    /// Ends this life (Despawned fires once) and deactivates the fly; a FlySpawner reuses it.
    public void Despawn()
    {
        EndLife();
        if (gameObject.activeSelf) gameObject.SetActive(false);
    }

    void EndLife()
    {
        if (lifeEnded) return;
        lifeEnded = true;
        if (Trap) Trap.Forget(this);
        Trap = null;
        State = FlyState.Gone;
        Despawned?.Invoke(this);
    }

    public bool IgnoresTrap(WebTrap trap) => ignoreTrapUntil.TryGetValue(trap, out float until) && Time.time < until;

    /// Called by a WebTrap. Returns false if the fly can't be caught right now.
    public bool GetTrapped(WebTrap trap, Vector3 point)
    {
        if (State == FlyState.Trapped || State == FlyState.Gone) return false;
        State = FlyState.Trapped;
        Trap = trap;
        Capture++;
        scripted = false;
        perchTarget = null;
        transform.position = PreviousPosition = point;
        Velocity = Vector3.zero;
        Trapped?.Invoke(this);
        return true;
    }

    /// Breaks free of its web and flies off (escape timer, web disabled/destroyed, ReleaseAll).
    public void Escape()
    {
        if (State != FlyState.Trapped) return;
        Vector3 away = UnityEngine.Random.onUnitSphere;
        if (Trap)
        {
            ignoreTrapUntil[Trap] = Time.time + 1.5f;
            away = Trap.transform.forward * (UnityEngine.Random.value < 0.5f ? -1f : 1f);
        }
        Trap = null;
        State = FlyState.Fleeing;
        fearTimer = recoverTime;
        Velocity = (away + Vector3.up * 0.5f).normalized * fleeSpeed * 0.6f;
        ResetVisual();
        Escaped?.Invoke(this);
    }

    /// Wrapped up by the spider: fires Harvested, shrinks into its cocoon, then despawns.
    public void Harvest()
    {
        if (State != FlyState.Trapped) return;
        Trap = null;
        State = FlyState.Gone;
        Harvested?.Invoke(this);
        cocoonTimer = 0.5f;
    }

    /// Flies in a straight line at this velocity, ignoring its own steering (cutscenes, tests).
    /// Obstacles and webs still apply. StopScripted hands control back.
    public void FlyScripted(Vector3 velocity) { scripted = true; Velocity = velocity; }
    public void StopScripted() => scripted = false;

    void Update()
    {
        float dt = Time.deltaTime;
        PreviousPosition = transform.position;
        if (dt <= 0f) return;
        if (spawnBlocked) { spawnBlocked = false; Despawn(); return; }

        if (State == FlyState.Gone)
        {
            // Harvested: shrink away, then go back to the pool.
            if (cocoonTimer >= 0f)
            {
                cocoonTimer -= dt;
                if (visual) visual.localScale = Vector3.one * Mathf.Max(0.05f, cocoonTimer / 0.5f);
                if (cocoonTimer < 0f) Despawn();
            }
            return;
        }

        if (State == FlyState.Trapped) { Struggle(dt); return; } // the web keeps the fly in place
        if (scripted) { Move(Velocity * dt); AnimateVisual(dt, false); return; }

        FlyThreat threat = NearestThreat();
        if (threat) fearTimer = recoverTime;
        else fearTimer -= dt;

        if (State == FlyState.Perched)
        {
            perchTimer -= dt;
            if (threat || perchTimer <= 0f) TakeOff(threat);
            else { AnimateVisual(dt, true); return; }
        }

        State = fearTimer > 0f ? FlyState.Fleeing : FlyState.Wander;
        Vector3 desired = State == FlyState.Fleeing ? FleeVelocity(threat) : WanderVelocity(dt);
        if (State == FlyState.Perched) { AnimateVisual(dt, true); return; } // just landed
        if (volume) desired += volume.ReturnForce(transform.position, volumeMargin) * cruiseSpeed * 2f;
        // Heading in to land: the perch surface itself is not an obstacle.
        float clearTo = perchTarget != null && State == FlyState.Wander ? Vector3.Distance(target, transform.position) - 0.1f : float.MaxValue;
        desired = AvoidObstacles(desired, clearTo);

        // Turn at a limited rate, change speed at a limited rate.
        Vector3 dir = Velocity.sqrMagnitude > 1e-4f ? Velocity.normalized : desired.normalized;
        if (desired.sqrMagnitude > 1e-4f)
            dir = Vector3.RotateTowards(dir, desired.normalized, turnRate * Mathf.Deg2Rad * dt, 0f);
        float speed = Mathf.MoveTowards(Velocity.magnitude, desired.magnitude, acceleration * dt);
        Velocity = dir * speed;

        Move(Velocity * dt);
        AnimateVisual(dt, false);
    }

    /// True if something scoped to `scope` applies to this fly. Unscoped (null) applies to every fly.
    public bool InScope(FlightVolume scope) => scope == null || scope == volume;

    FlyThreat NearestThreat()
    {
        FlyThreat best = null;
        float bestDistance = float.MaxValue;
        foreach (var t in FlyThreat.All)
        {
            if (!InScope(t.scope)) continue;
            float d = Vector3.Distance(t.Position, transform.position);
            if (d < t.Radius && d < bestDistance) { best = t; bestDistance = d; }
        }
        return best;
    }

    Vector3 WanderVelocity(float dt)
    {
        retargetTimer -= dt;
        bool headingToPerch = perchTarget != null;
        if ((retargetTimer <= 0f && !headingToPerch) || (!headingToPerch && (target - transform.position).sqrMagnitude < 0.25f))
        {
            retargetTimer = wanderInterval * UnityEngine.Random.Range(0.5f, 1.5f);
            target = PickWanderTarget();
        }
        Vector3 to = target - transform.position;
        if (perchTarget != null && to.magnitude < 0.2f) { Land(); return Vector3.zero; }
        // Give up on a perch that can't be reached in time.
        if (perchTarget != null && retargetTimer < -6f) { perchTarget = null; retargetTimer = 0f; }
        Vector3 wobble = new Vector3(Mathf.PerlinNoise(Time.time * 3f, seed) - 0.5f,
                                     Mathf.PerlinNoise(seed, Time.time * 3f) - 0.5f,
                                     Mathf.PerlinNoise(Time.time * 3f + 7f, seed) - 0.5f) * 2f * jitter;
        float speed = perchTarget != null ? Mathf.Min(cruiseSpeed, to.magnitude * 3f) : cruiseSpeed;
        if (perchTarget != null) wobble *= Mathf.Clamp01(to.magnitude - 0.2f); // settle in for the landing
        return to.normalized * speed + wobble;
    }

    Vector3 PickWanderTarget()
    {
        perchTarget = null;
        float total = 1f;
        foreach (var a in FlyAttractor.All) if (InScope(a.scope)) total += a.weight;
        float roll = UnityEngine.Random.value * total;
        foreach (var a in FlyAttractor.All)
        {
            if (!InScope(a.scope)) continue;
            roll -= a.weight;
            if (roll >= 0f) continue;
            if (a.perch && UnityEngine.Random.value < perchChance && a.TryFindPerch(out Vector3 p, out Vector3 n))
            {
                perchTarget = a;
                perchNormal = n;
                return p + n * bodyRadius * 1.5f;
            }
            return a.RandomPoint();
        }
        return volume ? volume.RandomPoint(volumeMargin) : transform.position + UnityEngine.Random.insideUnitSphere * 3f;
    }

    void Land()
    {
        transform.position = target; // settle exactly on the spot picked on the surface
        State = FlyState.Perched;
        perchTimer = UnityEngine.Random.Range(perchTime.x, perchTime.y);
        Velocity = Vector3.zero;
        perchTarget = null;
    }

    void TakeOff(FlyThreat threat)
    {
        State = threat ? FlyState.Fleeing : FlyState.Wander;
        Velocity = (perchNormal + UnityEngine.Random.insideUnitSphere * 0.3f).normalized * cruiseSpeed;
        retargetTimer = 0f;
    }

    Vector3 FleeVelocity(FlyThreat threat)
    {
        Vector3 away = threat ? transform.position - threat.Position : Velocity;
        away.y = Mathf.Max(away.y, 0.3f * away.magnitude); // escape upward too
        return away.normalized * fleeSpeed;
    }

    Vector3 AvoidObstacles(Vector3 desired, float ignoreBeyond)
    {
        float speed = desired.magnitude;
        if (speed < 1e-3f) return desired;
        Vector3 dir = desired / speed;
        float reach = lookAhead + Velocity.magnitude * 0.25f;
        if (!Physics.SphereCast(transform.position, bodyRadius * 2f, dir, out RaycastHit hit, reach, obstacles, QueryTriggerInteraction.Ignore)
            || hit.distance > ignoreBeyond)
            return desired;
        // Slide along the obstacle, pushing off harder the closer it is.
        float urgency = 1f - hit.distance / reach;
        Vector3 along = Vector3.ProjectOnPlane(dir, hit.normal);
        if (along.sqrMagnitude < 1e-3f) along = Vector3.Cross(hit.normal, Vector3.up);
        return (along.normalized + hit.normal * urgency * 2f).normalized * speed;
    }

    /// `position` itself if nothing is there, else the nearest free spot found around it (inside the
    /// volume if there is one). False if there is none.
    bool FindFreeSpot(Vector3 position, out Vector3 spot)
    {
        Physics.SyncTransforms(); // obstacles placed this frame must count
        if (volume) position = volume.Bounds.ClosestPoint(position);
        spot = position;
        if (!Physics.CheckSphere(position, bodyRadius, obstacles, QueryTriggerInteraction.Ignore)) return true;
        for (int i = 1; i <= 40; i++)
        {
            Vector3 p = position + UnityEngine.Random.onUnitSphere * (0.25f * i);
            if (volume) p = volume.Bounds.ClosestPoint(p);
            if (!Physics.CheckSphere(p, bodyRadius, obstacles, QueryTriggerInteraction.Ignore)) { spot = p; return true; }
        }
        return false;
    }

    void Move(Vector3 step)
    {
        float length = step.magnitude;
        if (length < 1e-6f) return;
        Vector3 from = transform.position;
        // Never fly into anything: stop short and slide. A sweep can't see what it starts inside, so
        // also never step into anything (unless already stuck inside: then let it get out).
        if (Physics.SphereCast(from, bodyRadius, step / length, out RaycastHit hit, length + 0.01f, obstacles, QueryTriggerInteraction.Ignore))
        {
            transform.position = from + step / length * Mathf.Max(0f, hit.distance - 0.01f);
            Velocity = Vector3.ProjectOnPlane(Velocity, hit.normal);
        }
        else if (Physics.CheckSphere(from + step, bodyRadius, obstacles, QueryTriggerInteraction.Ignore) &&
                 !Physics.CheckSphere(from, bodyRadius, obstacles, QueryTriggerInteraction.Ignore))
        {
            Velocity *= 0.5f;
            return;
        }
        else transform.position = from + step;

        // The flight volume is a hard limit (steering keeps flies well inside it; this only catches
        // overshoots, e.g. fleeing at full speed toward the edge).
        if (volume && !volume.Bounds.Contains(transform.position))
        {
            Vector3 inside = volume.Bounds.ClosestPoint(transform.position);
            Velocity = Vector3.ProjectOnPlane(Velocity, (transform.position - inside).normalized);
            transform.position = inside;
        }

        // Webs: the path actually flown this frame (after obstacles) is tested against every web;
        // the first one along it that can take the fly gets it. Teleports (Spawn) never sweep.
        WebTrap.CatchFirstAlong(this, from, transform.position);
    }

    void ResetVisual()
    {
        if (visual)
        {
            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.identity;
            visual.localScale = Vector3.one;
        }
        if (leftWing) leftWing.localRotation = Quaternion.identity;
        if (rightWing) rightWing.localRotation = Quaternion.identity;
    }

    void Struggle(float dt)
    {
        flapPhase += dt * flapRate * 1.6f;
        if (visual)
        {
            // Twists about its own centre only, never more than struggleAngle (a wobbling axis and a
            // bounded angle); the web decides where the fly is.
            float t = Time.time * 9f + seed;
            Vector3 axis = new Vector3(Mathf.Sin(t), Mathf.Sin(t * 1.3f) + 0.2f, Mathf.Sin(t * 0.7f));
            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.AngleAxis(Mathf.Sin(t * 1.7f) * struggleAngle, axis.normalized);
        }
        Flap(1f);
    }

    void AnimateVisual(float dt, bool perched)
    {
        flapPhase += dt * flapRate;
        Flap(perched ? 0f : 1f);
        if (!visual || perched) return;
        // Face the flight direction and bank into turns (from the sideways part of the acceleration).
        Vector3 forward = Velocity.sqrMagnitude > 0.01f ? Velocity.normalized : transform.forward;
        Vector3 accel = (Velocity - lastVelocity) / Mathf.Max(dt, 1e-4f);
        lastVelocity = Velocity;
        Vector3 side = Vector3.Cross(Vector3.up, forward);
        float sideways = side.sqrMagnitude > 1e-4f ? Vector3.Dot(accel, side.normalized) : 0f;
        float bank = Mathf.Clamp(-sideways * 4f, -maxBank, maxBank);
        bankAngle = Mathf.Lerp(bankAngle, bank, 1f - Mathf.Exp(-6f * dt));
        Quaternion look = Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(0f, 0f, bankAngle);
        visual.rotation = Quaternion.Slerp(visual.rotation, look, 1f - Mathf.Exp(-12f * dt));
    }

    void Flap(float amount)
    {
        float angle = Mathf.Sin(flapPhase * Mathf.PI * 2f) * flapAngle * amount;
        if (leftWing) leftWing.localRotation = Quaternion.Euler(0f, 0f, angle);
        if (rightWing) rightWing.localRotation = Quaternion.Euler(0f, 0f, -angle);
    }
}
