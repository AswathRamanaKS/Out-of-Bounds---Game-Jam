using UnityEngine;

/// Ambusher: sits still in the plants, turns to track the spider, flares a threat display once,
/// and strikes when the spider is close and in front.
public class MantisAI : UORCreature
{
    [Header("House metres")]
    public float detectRange = 0.55f;
    public float strikeRange = 0.30f;
    public float catchRadius = 0.11f;
    public float turnSpeed = 140f;
    public float strikeConeDegrees = 40f;

    enum S { Idle, Threat, Strike, Recover }
    S state;
    float timer, lastThreat = -99f;
    bool strikeChecked;

    protected override string IdleState => "Mantis_Idle";

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        timer += dt;
        Vector3 up = transform.up;
        Vector3 eye = transform.position + up * M(0.12f);
        bool sees = CanSee(eye, M(detectRange)) || (HasSpider && DistTo(eye) < M(strikeRange));   // leaves don't hide you at arm's length
        switch (state)
        {
            case S.Idle:
                if (sees)
                {
                    TurnTowards(SpiderPos, up, turnSpeed);
                    if (DistTo(eye) < M(strikeRange) && AngleTo(SpiderPos, up) < strikeConeDegrees) Go(S.Strike);
                    else if (Time.time - lastThreat > 8f) { lastThreat = Time.time; Go(S.Threat); }
                    else Play(AngleTo(SpiderPos, up) > 10f ? "Mantis_Walk" : IdleState);
                }
                else Play(IdleState);
                break;
            case S.Threat:
                if (sees) TurnTowards(SpiderPos, up, turnSpeed * 0.5f);
                if (sees && timer > 0.4f && DistTo(eye) < M(strikeRange) && AngleTo(SpiderPos, up) < strikeConeDegrees) Go(S.Strike);
                else if (timer > 1.5f) Go(S.Idle);
                break;
            case S.Strike:
                if (!strikeChecked && timer > 0.27f)
                {
                    strikeChecked = true;
                    Vector3 claws = transform.position + transform.forward * M(0.17f) + up * M(0.08f);
                    TryCatch(claws, M(catchRadius));
                }
                if (timer > 0.95f) Go(S.Recover);
                break;
            case S.Recover:
                if (timer > 1.1f) Go(S.Idle);
                break;
        }
    }

    void Go(S next)
    {
        state = next; timer = 0f;
        switch (next)
        {
            case S.Threat: Play("Mantis_Threat", 0.1f, true); break;
            case S.Strike: strikeChecked = false; Play("Mantis_Strike", 0.05f, true); break;
            case S.Recover:
            case S.Idle: Play(IdleState, 0.2f); break;
        }
    }

    public override void ResetCreature() { base.ResetCreature(); state = S.Idle; timer = 0f; }
}
