using UnityEngine;

/// The window guard. Perches above the broken pane, now and then hops down to the sill and pecks there
/// (the gap is blocked while it does). If it spots the spider out in the open it puffs up (a clear warning)
/// and then dives at where the spider was.
public class RobinAI : UORCreature
{
    public Transform perch, sill;
    [Tooltip("A point out in the garden the bird looks toward while perched.")]
    public Vector3 lookOut;
    [Header("House metres")]
    [Tooltip("Watches the porch within this horizontal radius of the sill. It never looks up: the ceiling is safe from it.")]
    public float guardRadius = 1.3f;
    public float diveSpeed = 1.1f, flySpeed = 0.7f;
    public float catchRadius = 0.12f;
    public float sillGuardRadius = 0.18f;
    public float viewDegrees = 110f;

    enum S { Perched, ToSill, OnSill, ToPerch, Warn, Dive, DiveRecover }
    S state;
    float timer, stateTime;
    Vector3 from, to, diveTarget;
    bool pecked;

    protected override string IdleState => "Robin_land_idle_A0";

    protected override void Start()
    {
        base.Start();
        if (perch) { transform.position = homePos = perch.position; }
        FaceLookOut(1000f);
        homeRot = transform.rotation;
        stateTime = Random.Range(3f, 5f);
    }

    void FaceLookOut(float speed) => TurnTowards(lookOut, Vector3.up, speed);

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        timer += dt;
        Vector3 eye = transform.position + Vector3.up * M(0.09f);
        bool sees = Watching(eye, 1f) && AngleTo(SpiderPos, Vector3.up) < viewDegrees;

        switch (state)
        {
            case S.Perched:
                FaceLookOut(90f);
                if (sees) { Go(S.Warn); break; }
                if (timer > stateTime) { Fly(S.ToSill, sill ? sill.position : transform.position); break; }
                // fidget: little idle turns
                Play(timer % 4f < 3f ? IdleState : "Robin_land_idle_A1");
                break;
            case S.ToSill:
            case S.ToPerch:
            case S.DiveRecover:
                float dur = Vector3.Distance(from, to) / Mathf.Max(M(flySpeed), 0.01f) + 0.2f;
                float k = Mathf.Clamp01(timer / dur);
                Vector3 p = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * M(0.12f);
                TurnTowards(to, Vector3.up, 600f);
                transform.position = p;
                if (k >= 1f)
                {
                    if (state == S.ToSill) { Go(S.OnSill); stateTime = Random.Range(2.5f, 4f); }
                    else { Go(S.Perched); stateTime = Random.Range(3f, 5.5f); }
                }
                break;
            case S.OnSill:
                FaceLookOut(200f);
                Play("Robin_Peck");
                if (timer % 1.0f < dt) Play("Robin_Peck", 0.05f, true);
                TryCatch(transform.position, M(sillGuardRadius));
                if (sees && DistTo(eye) > M(sillGuardRadius)) { Go(S.Warn); break; }
                if (timer > stateTime) Fly(S.ToPerch, perch ? perch.position : homePos);
                break;
            case S.Warn:
                if (HasSpider) TurnTowards(SpiderPos, Vector3.up, 360f);
                if (timer > 1.25f)
                {
                    if (Watching(eye, 1.2f)) { diveTarget = SpiderPos; from = transform.position; Go(S.Dive); }
                    else Fly(S.ToPerch, perch ? perch.position : homePos);
                }
                break;
            case S.Dive:
                Vector3 d = diveTarget - transform.position;
                float step = M(diveSpeed) * dt;
                TurnTowards(diveTarget, Vector3.up, 720f);
                if (d.magnitude <= step + 0.05f)
                {
                    transform.position = diveTarget;
                    if (!pecked) { pecked = true; Play("Robin_Peck", 0.05f, true); TryCatch(transform.position, M(catchRadius) + 0.6f); }
                    if (timer > 0.2f + d.magnitude / Mathf.Max(M(diveSpeed), 0.01f) + 0.5f || pecked && timer > 0.6f)
                        Fly(S.DiveRecover, perch ? perch.position : homePos);
                }
                else
                {
                    transform.position += d.normalized * step;
                    Play("Robin_air_fly_A2", 0.1f);
                    if (TryCatch(transform.position, M(catchRadius))) pecked = true;
                }
                break;
        }
    }

    bool Watching(Vector3 eye, float extra)
    {
        if (!HasSpider) return false;
        Vector3 c = sill ? sill.position : homePos;
        Vector3 d = SpiderPos - c; d.y = 0f;
        if (d.magnitude > Noticed(M(guardRadius) * extra)) return false;   // crawling halves it
        if (SpiderPos.y > eye.y + M(0.05f)) return false;      // birds don't look up
        return CanSee(eye, 9999f);
    }

    void Fly(S next, Vector3 target)
    {
        from = transform.position; to = target;
        state = next; timer = 0f;
        Play("Robin_air_fly_A0", 0.1f);
    }

    void Go(S next)
    {
        state = next; timer = 0f;
        switch (next)
        {
            case S.Warn: Play("Robin_Threat", 0.08f, true); break;
            case S.Dive: pecked = false; Play("Robin_air_fly_A2", 0.1f, true); break;
            case S.OnSill: Play("Robin_Peck", 0.15f, true); break;
            default: Play(IdleState, 0.2f); break;
        }
    }

    public override void ResetCreature()
    {
        base.ResetCreature();
        state = S.Perched; timer = 0f; stateTime = Random.Range(3f, 5f);
    }
}
