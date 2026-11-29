using System.Collections;
using UnityEngine;

/// Opening "Domino Protocol" before the garden mission. One player action (a silk line on the flexible branch)
/// sets off a chain: the branch whips -> the perched bird is startled -> it hunts the most exposed spider.
/// Where the player is when it strikes decides the outcome:
///   near the other spider  -> the bird takes the other spider (prologue failure, Retry)
///   drawn away + grab on   -> the bird carries our spider off and drops it into the garden (garden mission)
/// Remove this component (or untick it) to start straight in the garden as before.
public class UORPrologue : MonoBehaviour
{
    public enum Phase { Explore, Alert, Hunt, Lost, Carried, Done }

    public static bool Active { get; private set; }

    public UORGame game;
    public SpiderTraversal spider;
    public Transform start;            // on our branch
    public Transform otherSpider;      // the stationary second spider
    public Transform flexBranch;       // pivot of the flexible branch (rotates when the silk pulls it)
    public Collider flexCollider;
    public Transform bird;             // robin model root
    public Animator birdAnim;
    public Transform birdPerch;
    public Transform gardenDrop;       // existing garden spawn

    [Header("Tuning")]
    public float exposeRadius = 30f;   // our spider this close to the other one -> the other one is the easy target
    public float birdSpeed = 34f;
    public float grabRadius = 7f;      // silk anchor or body this close to the bird = we cling on
    public float catchRadius = 4f;

    public Phase State { get; private set; }
    public string Target { get; private set; } = "";

    Vector3 otherHome, birdHome; Quaternion branchRest;
    float branchShake, stateTime, passTime;
    Vector3 swoopEnd; bool swooping;
    readonly Vector3[] trail = new Vector3[60]; int trailIdx;
    string msg; float msgUntil; float fade;
    GUIStyle big, btn;

    Transform spiderParent, gardenStart; TraversalLab lab;

    void Start()
    {
        spiderParent = spider.transform.parent;
        lab = FindFirstObjectByType<TraversalLab>();
        if (lab) { gardenStart = lab.startPoint; lab.startPoint = start; }   // R resets to the branch, not the garden
        otherHome = otherSpider.position; birdHome = bird.position; branchRest = flexBranch.localRotation;
        ResetPrologue();
    }

    public void ResetPrologue()
    {
        StopAllCoroutines();
        Active = true;
        fade = 0f;
        State = Phase.Explore; stateTime = 0f; branchShake = 0f; swooping = false;
        for (int i = 0; i < trail.Length; i++) trail[i] = new Vector3(0f, -9999f, 0f);
        otherSpider.SetParent(null, true); otherSpider.position = otherHome; otherSpider.gameObject.SetActive(true);
        bird.SetParent(null, true); bird.SetPositionAndRotation(birdHome, Quaternion.LookRotation(Vector3.left)); bird.gameObject.SetActive(true);
        Anim("Robin_land_idle_A0");
        flexBranch.localRotation = branchRest;
        spider.transform.SetParent(spiderParent, true);
        spider.enabled = true;
        spider.ResetTo(start.position, start.rotation);
        if (spider.view) spider.view.Snap();
        TraversalInput.Override = null;
        if (game) game.Show("", 0f);
        Say("Reach the other spider.", 5f);
    }

    void Update()
    {
        if (!Active) return;
        stateTime += Time.deltaTime;
        if (Input.GetKeyDown(KeyCode.R) && State != Phase.Carried) { ResetPrologue(); return; }
        ShakeBranch();
        Vector3 sp = spider.transform.position;
        // fell off the trees: back onto our branch (not a failure)
        if (State != Phase.Carried && State != Phase.Lost)
            if (sp.y < start.position.y - 45f) { spider.ResetTo(start.position, start.rotation); if (spider.view) spider.view.Snap(); }

        switch (State)
        {
            case Phase.Explore:
                // 1. silk traversal -> 2. environment: a line on the flexible branch pulls it and makes it whip
                if (spider.State == TraversalState.Line && flexCollider.bounds.Contains(spider.LineAnchor))
                {
                    branchShake = 1f;
                    State = Phase.Alert; stateTime = 0f;
                    Anim("Robin_Threat");
                    Say("The branch whips... the bird is startled!", 2f);
                }
                break;
            case Phase.Alert:
                // 3. bird targeting starts after a short startle
                bird.rotation = Quaternion.Slerp(bird.rotation, Face(sp - bird.position), 6f * Time.deltaTime);
                if (stateTime > 1.1f)
                {
                    State = Phase.Hunt; stateTime = 0f; Anim("Robin_air_fly_A2");
                    Say("It's hunting! Don't lead it to the other spider.\nGrab onto it: silk (LMB) or jump onto it.", 4f);
                }
                break;
            case Phase.Hunt: Hunt(sp); break;
            case Phase.Lost:
                // click, Enter or R: the cursor stays locked in the browser, so no button to aim at
                if (!bird.gameObject.activeSelf && (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.R))) ResetPrologue();
                break;
        }
    }

    // ---- bird targeting: the easiest, most exposed spider in reach
    void Hunt(Vector3 sp)
    {
        bool otherExposed = Vector3.Distance(sp, otherSpider.position) < exposeRadius;
        Transform target = otherExposed ? otherSpider : spider.transform;
        Target = otherExposed ? "other spider" : "you";

        // 4. spider escape: cling to the bird (silk anchored on it, or touching it in the air)
        // the silk is shot at where the bird WAS (it flies on while the line travels): check its recent path
        trail[trailIdx = (trailIdx + 1) % trail.Length] = bird.position;
        bool lineOnBird = false;
        if (spider.State == TraversalState.Line)
            foreach (var p in trail) if (Vector3.Distance(spider.LineAnchor, p) < grabRadius) { lineOnBird = true; break; }
        bool touching = Vector3.Distance(sp, bird.position) < grabRadius * 0.6f && spider.State != TraversalState.Surface;
        if (!otherExposed && (lineOnBird || touching)) { StartCoroutine(Carried()); return; }

        if (otherExposed && Vector3.Distance(bird.position, otherSpider.position) < catchRadius) { StartCoroutine(TookOther()); return; }

        // the other spider can't run: the bird simply drops on it
        if (otherExposed)
        {
            Vector3 at = otherSpider.position + Vector3.up * 1f;
            bird.position = Vector3.MoveTowards(bird.position, at, birdSpeed * Time.deltaTime);
            bird.rotation = Quaternion.Slerp(bird.rotation, Face(at - bird.position), 8f * Time.deltaTime);
            swooping = false;
            return;
        }
        // swoop: dive through the target, overshoot, turn and come again (gives the player windows to dodge / grab)
        if (!swooping)
        {
            Vector3 dir = (target.position - bird.position); dir.y = 0f;
            swoopEnd = target.position + dir.normalized * 30f + Vector3.up * 14f;
            swooping = true; passTime = 0f;
        }
        passTime += Time.deltaTime;
        Vector3 aim = passTime < 0.1f || Vector3.Distance(bird.position, target.position) > 6f && Vector3.Dot(target.position - bird.position, swoopEnd - bird.position) > 0f
            ? target.position + Vector3.up * 1.5f : swoopEnd;
        bird.position = Vector3.MoveTowards(bird.position, aim, birdSpeed * Time.deltaTime);
        bird.rotation = Quaternion.Slerp(bird.rotation, Face(aim - bird.position), 8f * Time.deltaTime);
        if (Vector3.Distance(bird.position, swoopEnd) < 3f || passTime > 4f) swooping = false;
    }

    // ---- outcome A: the bird takes the other spider (prologue failure)
    IEnumerator TookOther()
    {
        State = Phase.Lost;
        spider.enabled = false;   // stays put on its branch, watching
        otherSpider.SetParent(bird, true);
        Anim("Robin_air_fly_A2");
        Vector3 away = bird.position + new Vector3(60f, 50f, 40f);
        for (float t = 0f; t < 2.2f; t += Time.deltaTime)
        {
            bird.position = Vector3.MoveTowards(bird.position, away, birdSpeed * Time.deltaTime);
            bird.rotation = Quaternion.Slerp(bird.rotation, Face(away - bird.position), 5f * Time.deltaTime);
            yield return null;
        }
        bird.gameObject.SetActive(false);
        Say("Your escape cost another life.\n<size=20>click or press Enter to retry</size>", 999f);
    }

    // ---- outcome B: carried off, shaken loose, dropped into the garden (5. mission progression)
    IEnumerator Carried()
    {
        State = Phase.Carried;
        spider.enabled = false;
        spider.transform.SetParent(bird, true);
        Say("You cling on!", 2f);
        Vector3 drop = gardenDrop.position;
        Vector3 up = bird.position + new Vector3(-20f, 40f, 30f);
        for (float t = 0f; t < 2.2f; t += Time.deltaTime)
        {
            bird.position = Vector3.MoveTowards(bird.position, up, birdSpeed * 1.2f * Time.deltaTime);
            bird.rotation = Quaternion.Slerp(bird.rotation, Face(up - bird.position), 4f * Time.deltaTime);
            fade = Mathf.Clamp01((t - 1.4f) / 0.8f);
            yield return null;
        }
        // far away, over the garden
        Vector3 over = drop + new Vector3(0f, 70f, 0f), from0 = drop + new Vector3(60f, 85f, 60f);
        bird.position = from0;
        if (spider.view) spider.view.Snap();
        for (float t = 0f; t < 2.2f; t += Time.deltaTime)
        {
            bird.position = Vector3.Lerp(from0, over, t / 2.2f);
            bird.rotation = Quaternion.Slerp(bird.rotation, Face(over - from0), 4f * Time.deltaTime);
            fade = 1f - Mathf.Clamp01(t / 0.6f);
            yield return null;
        }
        fade = 0f;
        // it banks hard and shakes: we lose our grip
        for (float t = 0f; t < 1.0f; t += Time.deltaTime)
        {
            bird.rotation = Face(bird.forward) * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 30f) * 50f);
            yield return null;
        }
        spider.transform.SetParent(spiderParent, true);
        Vector3 from = spider.transform.position;
        StartCoroutine(BirdLeaves());
        for (float t = 0f; t < 1.3f; t += Time.deltaTime)
        {
            float k = t / 1.3f;
            spider.transform.position = Vector3.Lerp(from, drop, k * k);
            yield return null;
        }
        spider.transform.position = drop;
        spider.enabled = true;
        spider.ResetTo(drop, gardenDrop.rotation);
        if (spider.view) spider.view.Snap();
        State = Phase.Done; Active = false;
        if (lab) lab.startPoint = gardenStart;
        game.Show("The other spider is safe. You landed in a garden.\nFind a way into the house... the kitchen window is broken.", 6f);
    }

    /// Test/fallback: end the prologue as if the escape succeeded (spider in the garden, normal game).
    public void SkipToGarden()
    {
        StopAllCoroutines();
        spider.transform.SetParent(spiderParent, true);
        spider.enabled = true;
        spider.ResetTo(gardenDrop.position, gardenDrop.rotation);
        if (spider.view) spider.view.Snap();
        bird.gameObject.SetActive(false);
        State = Phase.Done; Active = false;
        if (lab) lab.startPoint = gardenStart;
    }

    IEnumerator BirdLeaves()
    {
        Vector3 away = bird.position + new Vector3(-80f, 60f, 120f);
        for (float t = 0f; t < 3f; t += Time.deltaTime) { bird.position = Vector3.MoveTowards(bird.position, away, birdSpeed * Time.deltaTime); yield return null; }
        bird.gameObject.SetActive(false);
    }

    void ShakeBranch()
    {
        if (branchShake <= 0f) return;
        branchShake = Mathf.Max(0f, branchShake - Time.deltaTime * 0.6f);
        flexBranch.localRotation = branchRest * Quaternion.Euler(Mathf.Sin(Time.time * 18f) * 14f * branchShake, 0f, Mathf.Sin(Time.time * 11f) * 8f * branchShake);
    }

    static Quaternion Face(Vector3 d) => d.sqrMagnitude < 1e-4f ? Quaternion.identity : Quaternion.LookRotation(d);
    void Anim(string state) { if (birdAnim) birdAnim.CrossFade(state, 0.1f); }
    void Say(string t, float s) { msg = t; msgUntil = Time.time + s; }

    void OnGUI()
    {
        if (!Active) return;
        if (big == null)
        {
            big = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = true, richText = true };
            btn = new GUIStyle(GUI.skin.button) { fontSize = 24 };
        }
        if (Time.time < msgUntil)
        {
            var r = new Rect(Screen.width * 0.1f, Screen.height * 0.22f, Screen.width * 0.8f, 120f);
            big.normal.textColor = new Color(0, 0, 0, 0.7f); GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), msg, big);
            big.normal.textColor = new Color(1f, 0.95f, 0.85f); GUI.Label(r, msg, big);
        }
        if (State == Phase.Explore) game.Waypoint(otherSpider.position + Vector3.up * 3f, "other spider");
        if (fade > 0f) { var o = GUI.color; GUI.color = new Color(0f, 0f, 0f, fade); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = o; }
    }
}
