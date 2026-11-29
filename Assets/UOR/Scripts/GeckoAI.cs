using UnityEngine;

/// Clings to one wall/ceiling/post and patrols between two points on it. Chases a spider that is on
/// the same surface (or just off it) and bites when close. Never leaves its surface.
public class GeckoAI : UORCreature
{
    public Transform pointA, pointB;
    [Tooltip("Which way the clinging surface faces. Zero = find the nearest surface.")]
    public Vector3 surfaceNormal;
    [Header("House metres (speeds per second)")]
    public float walkSpeed = 0.07f, runSpeed = 0.24f;
    public float detectRange = 0.75f;
    public float sameSurfaceTolerance = 0.12f;
    public float leash = 1.0f;
    public float lungeRange = 0.13f, catchRadius = 0.09f;

    Vector3 a, b, normal;
    float t;          // 0..1 along the patrol
    int dir = 1;
    float pause, timer;
    enum S { Patrol, Chase, Lunge, Return }
    S state;
    bool bit;

    protected override string IdleState => "Gecko_Idle";

    protected override void Start()
    {
        base.Start();
        a = pointA ? pointA.position : transform.position;
        b = pointB ? pointB.position : transform.position + transform.forward * M(1f);
        if (surfaceNormal != Vector3.zero)
        {
            normal = surfaceNormal.normalized;
            if (Physics.Raycast(a + normal * M(0.2f), -normal, out RaycastHit hit, M(0.6f), solidMask, QueryTriggerInteraction.Ignore)) a = hit.point;
        }
        else if (NearestSurface(a, M(0.25f), out Vector3 pa, out Vector3 n)) { a = pa; normal = n; }
        else normal = Vector3.up;
        // keep the whole patrol on the plane through A
        b = b - Vector3.Project(b - a, normal);
        transform.position = a;
        homePos = a;
        transform.rotation = homeRot = Quaternion.LookRotation(Flat(b - a, transform.forward), normal);
    }

    Vector3 Flat(Vector3 v, Vector3 fallback)
    {
        v = Vector3.ProjectOnPlane(v, normal);
        return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.ProjectOnPlane(fallback, normal).normalized;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        timer += dt;
        Vector3 mid = (a + b) * 0.5f;
        float half = Vector3.Distance(a, b) * 0.5f + M(leash);
        Vector3 head = transform.position + transform.forward * M(0.12f) + normal * M(0.02f);

        bool onPlane = HasSpider && Mathf.Abs(Vector3.Dot(SpiderPos - a, normal)) < M(sameSurfaceTolerance) + 1.2f;
        bool inLeash = HasSpider && Vector3.Distance(Vector3.ProjectOnPlane(SpiderPos - mid, normal), Vector3.zero) < half;
        bool hunt = onPlane && inLeash && CanSee(transform.position + normal * M(0.04f), M(detectRange));

        switch (state)
        {
            case S.Patrol:
                if (hunt) { state = S.Chase; break; }
                if (pause > 0f) { pause -= dt; Play(IdleState); break; }
                Vector3 target = dir > 0 ? b : a;
                if (MoveTo(target, M(walkSpeed), dt, "Gecko_Walk")) { dir = -dir; pause = Random.Range(1.2f, 2.5f); }
                break;
            case S.Chase:
                if (!hunt) { state = S.Return; break; }
                Vector3 goal = SpiderPos - Vector3.Project(SpiderPos - a, normal);
                if (Vector3.Distance(head, SpiderPos) < M(lungeRange) + 0.6f) { state = S.Lunge; timer = 0f; bit = false; Play("Gecko_Lunge", 0.05f, true); break; }
                MoveTo(goal, M(runSpeed), dt, "Gecko_Run");
                break;
            case S.Lunge:
                if (!bit && timer > 0.33f) { bit = true; TryCatch(head + transform.forward * M(0.05f), M(catchRadius) + 0.5f); }
                if (timer > 1.0f) state = hunt ? S.Chase : S.Return;
                break;
            case S.Return:
                if (hunt) { state = S.Chase; break; }
                Vector3 back = ClosestOnSegment(transform.position);
                if (MoveTo(back, M(walkSpeed) * 1.5f, dt, "Gecko_Walk")) state = S.Patrol;
                break;
        }
    }

    bool MoveTo(Vector3 target, float speed, float dt, string anim)
    {
        Vector3 d = Vector3.ProjectOnPlane(target - transform.position, normal);
        float dist = d.magnitude;
        if (dist < 0.05f) { Play(IdleState); return true; }
        Vector3 fwd = d / dist;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(fwd, normal), 360f * dt);
        float facing = Vector3.Dot(transform.forward, fwd);
        transform.position += fwd * Mathf.Min(dist, speed * Mathf.Clamp01(facing) * dt);
        Play(anim);
        return false;
    }

    Vector3 ClosestOnSegment(Vector3 p)
    {
        Vector3 ab = b - a;
        float k = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
        return a + ab * k;
    }

    public override void ResetCreature() { base.ResetCreature(); state = S.Patrol; dir = 1; pause = 0.5f; }
}
