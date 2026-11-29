using UnityEngine;

/// The round orange bird: hops around its patch of lawn, pecks and looks about. Spots a spider on the
/// ground, gives a startled pause, then hops after it and pecks. Can't follow up walls or plants.
public class HopperBirdAI : UORCreature
{
    public Vector3 areaCenter;
    [Header("House metres")]
    public float areaRadius = 1.6f;
    public float detectRange = 0.75f;
    public float hopDistance = 0.10f, chaseHopDistance = 0.15f;
    public float groundTolerance = 0.25f;
    public float catchRadius = 0.11f;

    const float HopTime = 14f / 24f;
    enum S { Idle, Hop, Alert, Chase, Peck }
    S state;
    float timer, wait;
    Vector3 hopFrom, hopTo, wanderGoal;
    bool chasing, pecked;

    protected override string IdleState => "OrangeBird_Idle";

    protected override void Start()
    {
        base.Start();
        if (areaCenter == Vector3.zero) areaCenter = transform.position;
        Ground(ref homePos);
        transform.position = homePos;
        wait = Random.Range(1f, 2.5f);
        PickWander();
    }

    bool Ground(ref Vector3 p)
    {
        if (Physics.Raycast(p + Vector3.up * M(0.6f), Vector3.down, out RaycastHit hit, M(1.5f), solidMask, QueryTriggerInteraction.Ignore))
        { p = hit.point; return true; }
        return false;
    }

    void PickWander()
    {
        Vector2 r = Random.insideUnitCircle * M(areaRadius);
        wanderGoal = areaCenter + new Vector3(r.x, 0f, r.y);
        Ground(ref wanderGoal);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        timer += dt;
        Vector3 eye = transform.position + Vector3.up * M(0.12f);
        bool spiderLow = HasSpider && SpiderPos.y - transform.position.y < M(groundTolerance) + 1f;
        bool spiderNear = HasSpider && Vector3.Distance(Flat(SpiderPos), Flat(areaCenter)) < M(areaRadius * 1.6f);
        bool sees = spiderLow && spiderNear && CanSee(eye, M(detectRange));

        switch (state)
        {
            case S.Idle:
                if (sees) { Go(S.Alert); break; }
                if (timer > wait)
                {
                    if (Vector3.Distance(transform.position, wanderGoal) < M(hopDistance)) { PickWander(); RandomIdleAct(); break; }
                    StartHop(wanderGoal, M(hopDistance), false);
                }
                break;
            case S.Hop:
                float k = Mathf.Clamp01(timer / (chasing ? HopTime * 0.75f : HopTime));
                transform.position = Vector3.Lerp(hopFrom, hopTo, Mathf.SmoothStep(0, 1, k)) + Vector3.up * Mathf.Sin(k * Mathf.PI) * M(0.05f);
                if (k >= 1f)
                {
                    transform.position = hopTo;
                    if (chasing) state = S.Chase; else { state = S.Idle; timer = 0f; wait = Random.Range(0.1f, 0.6f); }
                }
                break;
            case S.Alert:
                if (HasSpider) TurnTowards(SpiderPos, Vector3.up, 360f);
                if (timer > 1.0f) { if (sees) Go(S.Chase); else Go(S.Idle); }
                break;
            case S.Chase:
                if (!sees && timer > 0.2f) { chasing = false; Go(S.Idle); break; }
                if (DistTo(transform.position) < M(catchRadius) + M(0.1f)) { Go(S.Peck); break; }
                StartHop(SpiderPos, M(chaseHopDistance), true);
                break;
            case S.Peck:
                if (!pecked && timer > 0.28f) { pecked = true; TryCatch(transform.position + transform.forward * M(0.08f), M(catchRadius) + 0.5f); }
                if (timer > 0.7f) { chasing = false; Go(S.Idle); }
                break;
        }
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    void StartHop(Vector3 toward, float length, bool chase)
    {
        Vector3 d = Flat(toward - transform.position);
        if (d.sqrMagnitude < 1e-4f) { state = S.Idle; return; }
        Vector3 goal = transform.position + d.normalized * Mathf.Min(length, d.magnitude);
        if (Vector3.Distance(Flat(goal), Flat(areaCenter)) > M(areaRadius * 1.6f)) { chasing = false; PickWander(); state = S.Idle; return; }
        Ground(ref goal);
        transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        hopFrom = transform.position; hopTo = goal; chasing = chase;
        state = S.Hop; timer = 0f;
        Play("OrangeBird_Hop", 0.05f, true);
    }

    void RandomIdleAct()
    {
        float r = Random.value;
        Play(r < 0.4f ? "OrangeBird_Peck" : r < 0.7f ? "OrangeBird_LookAround" : IdleState, 0.15f, true);
        wait = r < 0.4f ? 0.8f : r < 0.7f ? 2.0f : Random.Range(1f, 2.5f);
        timer = 0f;
    }

    void Go(S next)
    {
        state = next; timer = 0f;
        switch (next)
        {
            case S.Alert: Play("OrangeBird_Alert", 0.08f, true); break;
            case S.Peck: pecked = false; if (HasSpider) TurnTowards(SpiderPos, Vector3.up, 9999f); Play("OrangeBird_Peck", 0.05f, true); break;
            case S.Idle: Play(IdleState, 0.2f); wait = Random.Range(0.8f, 2f); break;
        }
    }

    public override void ResetCreature()
    {
        base.ResetCreature();
        state = S.Idle; chasing = false; timer = 0f; wait = 1f;
    }
}
