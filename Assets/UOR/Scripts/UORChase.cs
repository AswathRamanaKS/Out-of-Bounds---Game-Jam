using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// The ending of the demo, after the insect hunt:
///   Reveal   - lightning at the window throws the spider's shadow huge across the room; the human on the
///              couch sees it, turns to the window, spots the tiny spider and panics.
///   Chase    - 20-30 s of play: he hunts the spider through the living room with telegraphed slipper
///              attacks (red ring = where it lands). A marked escape route ends in a corner nook.
///              One hit restarts the chase from the window (no intro replay).
///   Cornered - the nook is a dead end: he catches up, and the final scene plays.
///   Finale   - monster fades back to the dark silhouette; he raises the slipper; lightning from behind the
///              spider throws HIS shadow across the room; he sees it, looks back at the cowering spider,
///              lowers his hand. Only then, in a flash, he is revealed as an ordinary man.
///   End      - he steps away, the spider creeps out, he is back on the couch. Closing line, title, credits.
/// Looks of the human (how the spider sees him): silhouette -> monster -> silhouette -> ordinary man.
public class UORChase : MonoBehaviour
{
    public enum Phase { Idle, Reveal, Chase, Cornered, Finale, End }

    public static UORChase Instance { get; private set; }
    /// True while a scripted beat owns the camera and the spider's controls.
    public static bool Scripted { get; private set; }

    public UORGame game;
    public HumanActor human;
    public UORNight night;
    public Camera mainCamera;
    public TraversalLab lab;
    [Tooltip("The ordinary man (cartoon model), shown only after he lowers his hand.")]
    public Transform ordinaryHuman;
    public float ordinaryYaw = 0f;     // extra yaw if the model's forward is not +Z

    [Header("Places (world units)")]
    public Vector3 standUpSpot = new Vector3(-266f, 0f, -172f);
    [Tooltip("On the web in the living-room window: where the spider sits for the shadow flash.")]
    public Vector3 webPerch = new Vector3(-264f, 27f, -260.5f);
    [Tooltip("Checkpoint right before the chase: where the spider restarts after a hit.")]
    public Vector3 chaseRestart = new Vector3(-264f, 2f, -250f);
    [Tooltip("Escape route markers, last one is the nook where the spider gets cornered.")]
    public Vector3[] route =
    {
        new Vector3(-300f, 1f, -228f),   // past the window seat
        new Vector3(-312f, 1f, -196f),   // in front of the TV
        new Vector3(-348f, 1f, -165f),   // between the TV and the fireplace
        new Vector3(-374f, 1f, -146f),   // the nook: fireplace side, wall behind, nowhere to go
    };
    public float routeRadius = 12f;
    [Tooltip("Floor area (x, z) the human may walk in: the living room.")]
    public Rect room = Rect.MinMaxRect(-356f, -252f, -188f, -84f);

    [Header("Chase tuning")]
    public float chaseSpeed = 8f;
    public float attackRange = 24f;
    public float slamRadius = 4f, swipeRadius = 5.5f;
    public float slamWindup = 1.0f, swipeWindup = 1.3f, attackCooldown = 0.9f;
    public int maxHits = 1;

    public Phase State { get; private set; }
    public int Hits { get; private set; }
    public int RouteIndex { get; private set; }
    public float ChaseTime { get; private set; }
    /// Name of the scripted beat playing now (for tests and debugging).
    public string Beat { get; private set; } = "";

    // look of the human
    struct Look { public Color baseCol, revealCol, rim; public float rimStrength, reveal, eyes, scale; }
    static readonly Look Silhouette = new Look { baseCol = new Color(0.05f, 0.052f, 0.06f), revealCol = new Color(0.24f, 0.23f, 0.225f), rim = new Color(0.38f, 0.5f, 0.8f), rimStrength = 0.55f, reveal = 0.08f, eyes = 0f, scale = 1f };
    static readonly Look Monster = new Look { baseCol = new Color(0.02f, 0.012f, 0.012f), revealCol = new Color(0.1f, 0.03f, 0.03f), rim = new Color(1f, 0.14f, 0.06f), rimStrength = 1.9f, reveal = 0f, eyes = 1f, scale = 1.15f };
    static readonly int ColorId = Shader.PropertyToID("_Color"), RevealColorId = Shader.PropertyToID("_RevealColor"),
        RimId = Shader.PropertyToID("_RimColor"), RimStrengthId = Shader.PropertyToID("_RimStrength");

    Camera cine;
    Light flashLight;
    Transform slipper, ring, eyeL, eyeR;
    Material ringMat;
    AudioSource sfx; AudioClip thud, whoosh;
    Vector3 baseScale, couchPos; Quaternion couchRot;
    float nextAttack, redFlash, fade, whiteFlash;
    bool attacking, walking, helpWasOn;
    float gaitSpeed = -1f;
    string caption; float captionUntil; string endTitle;
    readonly List<Rect> obstacles = new List<Rect>();
    GUIStyle bigStyle, smallStyle, titleStyle;

    Vector3 Nook => route[route.Length - 1];
    Vector3 Head => human.head ? human.head.position : human.transform.position + Vector3.up * 36f;

    void Awake() { Instance = this; }

    void Start()
    {
        sfx = gameObject.AddComponent<AudioSource>(); sfx.playOnAwake = false; sfx.spatialBlend = 0f;
        thud = MakeThud(0.4f, 60f); whoosh = MakeWhoosh();
        if (ordinaryHuman) ordinaryHuman.gameObject.SetActive(false);
    }

    // ===================================================================================== entry point
    /// Called by UORGame when the last insect is wrapped.
    public void Begin()
    {
        if (State != Phase.Idle || !human) return;
        couchPos = human.transform.position; couchRot = human.transform.rotation;
        baseScale = human.transform.localScale;
        FindObstacles();
        MakeProps();
        StartCoroutine(RevealBeat());
    }

    // ===================================================================================== 1. first shadow
    IEnumerator RevealBeat()
    {
        State = Phase.Reveal;
        SetScripted(true);
        // The spider settles on its web in the window for the flash (its shadow then clears the couch).
        Vector3 sp = webPerch;
        if (game.spider)
        {
            game.spider.ResetTo(sp, Quaternion.LookRotation(Vector3.up, Vector3.forward));
            if (game.spider.view) game.spider.view.Snap();
            game.spider.enabled = false;   // hold it on the web (no gravity) until the chase starts
        }
        sp = game.SpiderPos;
        Vector3 wall = new Vector3(sp.x, sp.y + 4f, -74f);
        // Wide shot from behind the couch: the back wall (where the shadow lands) and the man on the couch.
        ShowCine(new Vector3(-215f, 48f, -222f), new Vector3(-262f, 26f, -100f), 66f);
        yield return new WaitForSeconds(1.0f);

        // lightning right behind the spider: its shadow is thrown huge across the ceiling and back wall
        Vector3 lightPos = sp + Vector3.back * 2.5f + Vector3.down * 0.5f;
        StartFlash(lightPos, wall, 70f, 3.4f, 3.2f, 1.2f);
        if (night) night.Lightning(1.4f, 0.6f);
        Beat = "spider shadow";
        yield return new WaitForSeconds(0.5f);
        human.lookTarget = wall; human.lookWeight = 1f;           // he sees the shadow
        yield return new WaitForSeconds(1.0f);
        StartFlash(lightPos, wall, 70f, 2.4f, 1.6f);   // a second strike: it was not imagined
        yield return new WaitForSeconds(0.6f);

        // he turns to the window and finds the real, tiny spider
        Beat = "spots spider";
        ShowCine(sp + new Vector3(10f, -8f, 26f), sp, 40f);   // what he looks at: the spider on its web
        human.lookTarget = sp;
        yield return new WaitForSeconds(1.4f);

        // he jumps up (sit-down played backwards) and steps clear of the couch
        ShowCine(new Vector3(-300f, 20f, -160f), Head, 55f);
        human.Play(HumanActor.Clip.SitDown, 0.2f, -1.8f, false, human.ClipLength(HumanActor.Clip.SitDown));
        Vector3 from = human.transform.position;
        for (float t = 0f; t < 1.0f; t += Time.deltaTime)
        {
            human.transform.position = Vector3.Lerp(from, Floor(standUpSpot), Smooth(t / 1.0f));
            human.slump = Mathf.Lerp(0.25f, 0f, t);
            human.FaceTowards(sp, 200f);
            yield return null;
        }
        human.Play(HumanActor.Clip.LookAround, 0.2f, 2f);   // panicked glance around for something to hit with
        yield return new WaitForSeconds(0.6f);
        StartChase(first: true);
    }

    void StartChase(bool first)
    {
        Beat = "chase";
        human.Play(HumanActor.Clip.Idle, 0.2f);
        if (game.spider) game.spider.enabled = true;
        RouteIndex = 0; ChaseTime = 0f; Hits = 0; attacking = false;
        nextAttack = Time.time + 0.8f;   // he goes for it straight away: the first dodge
        State = Phase.Chase;
        SetScripted(false);
        StartCoroutine(BecomeMonster());
        game.Show(first ? "RUN!\nRed ring = where the slipper lands. Get out of it!" : "Again. Run!", 3f);
    }

    /// Once he gives chase, the spider sees him as a monster.
    IEnumerator BecomeMonster()
    {
        for (float t = 0f; t < 0.8f; t += Time.deltaTime) { SetLook(Silhouette, Monster, Smooth(t / 0.8f)); yield return null; }
        SetLook(Silhouette, Monster, 1f);
    }

    // ===================================================================================== 2. chase
    void Update()
    {
        if (redFlash > 0f) redFlash = Mathf.Max(0f, redFlash - Time.deltaTime * 2.5f);
        if (whiteFlash > 0f) whiteFlash = Mathf.Max(0f, whiteFlash - Time.deltaTime * 2f);
        if (Scripted) TraversalInput.Override = new TraversalInput();   // the spider holds still during beats
        if (State == Phase.Chase) ChaseTick();
    }

    void ChaseTick()
    {
        ChaseTime += Time.deltaTime;
        Vector3 sp = game.SpiderPos;
        // the escape route: reach each marker in turn; the last one is the nook (a dead end)
        if (Vector3.Distance(Flat(sp), Flat(route[RouteIndex])) < routeRadius && sp.y < 20f)
        {
            if (RouteIndex == route.Length - 1) { StartCoroutine(FinaleBeat()); return; }
            RouteIndex++;
            if (RouteIndex == route.Length - 1) game.Show("Into the corner... there is nowhere left to go.", 2.5f);
        }

        human.lookTarget = sp; human.lookWeight = 1f;
        if (attacking) { human.FaceTowards(sp, 200f); return; }
        float flat = Flat(sp - human.transform.position).magnitude;
        MoveHuman(sp, chaseSpeed, attackRange * 0.6f);
        if (flat < attackRange && Time.time > nextAttack && sp.y < 62f)
            StartCoroutine(Attack(Random.value < 0.6f));
    }

    IEnumerator Attack(bool slam)
    {
        attacking = true;
        // aims a little ahead of a running spider, so standing still or running straight both get punished
        Vector3 lead = game.spider && game.spider.Velocity.sqrMagnitude > 1f ? game.spider.Velocity * 0.35f : Vector3.zero;
        Vector3 target = game.SpiderPos + lead;
        Vector3 n = game.spider ? game.spider.Up : Vector3.up;
        float radius = slam ? slamRadius : swipeRadius, windup = slam ? slamWindup : swipeWindup;
        SetGait(0f);
        ring.gameObject.SetActive(true);
        ring.SetPositionAndRotation(target + n * 0.25f, Quaternion.FromToRotation(Vector3.up, n));
        // wind up: the slipper goes up high, the ring pulses faster and redder
        for (float t = 0f; t < windup; t += Time.deltaTime)
        {
            if (State != Phase.Chase) break;
            float k = t / windup;
            human.reachWeightR = Mathf.Min(1f, k * 3f);
            human.reachTargetR = Head + Vector3.up * 9f + human.transform.forward * 2f;
            human.reachPoleR = human.transform.position + human.transform.right * 25f + Vector3.up * 20f;
            float pulse = 1f + 0.12f * Mathf.Sin(t * Mathf.Lerp(10f, 30f, k));
            ring.localScale = new Vector3(radius * 2f * pulse, 0.05f, radius * 2f * pulse);
            ringMat.color = new Color(1f, 0.15f, 0.08f, Mathf.Lerp(0.25f, 0.7f, k));
            yield return null;
        }
        if (State == Phase.Chase)
        {
            // slam: the slipper leaves the hand and smacks the marked spot
            sfx.PlayOneShot(whoosh, 0.6f);
            slipper.SetParent(null, true);
            Vector3 a = slipper.position; Quaternion ra = slipper.rotation;
            Quaternion rb = Quaternion.LookRotation(Vector3.ProjectOnPlane(human.transform.forward, n).normalized + n * 0.01f, n);
            human.reachTargetR = target;
            for (float t = 0f; t < 0.14f; t += Time.deltaTime)
            {
                slipper.SetPositionAndRotation(Vector3.Lerp(a, target + n * 0.4f, t / 0.14f), Quaternion.Slerp(ra, rb, t / 0.14f));
                yield return null;
            }
            slipper.SetPositionAndRotation(target + n * 0.4f, rb);
            sfx.PlayOneShot(thud, 0.9f);
            ringMat.color = new Color(1f, 0.9f, 0.8f, 0.8f);
            if (Vector3.Distance(game.SpiderPos, target) < radius) Hit();
            yield return new WaitForSeconds(0.4f);
        }
        ring.gameObject.SetActive(false);
        for (float t = 0f; t < 0.25f; t += Time.deltaTime) { human.reachWeightR = 1f - t / 0.25f; yield return null; }
        human.reachWeightR = 0f;
        HoldSlipper();
        nextAttack = Time.time + attackCooldown;
        attacking = false;
    }

    void Hit()
    {
        Hits++;
        redFlash = 1f;
        if (Hits >= maxHits) { StartCoroutine(Retry()); return; }
        game.Show($"SMACK! {maxHits - Hits} more and he gets you.", 1.6f);
    }

    /// A hit restarts the chase at the window (the checkpoint right before it), no intro replay.
    IEnumerator Retry()
    {
        State = Phase.Reveal;   // nothing moves while we reset
        SetScripted(true);
        Caption("SMACK! Try again.", 1.6f);
        for (fade = 0f; fade < 1f; fade += Time.deltaTime / 0.4f) yield return null;
        fade = 1f;
        StopAttackNow();
        game.spider.ResetTo(chaseRestart, Quaternion.LookRotation(Vector3.forward));
        if (game.spider.view) game.spider.view.Snap();
        human.transform.position = Floor(standUpSpot);
        human.FaceTowards(chaseRestart, 1000f);
        yield return new WaitForSeconds(0.4f);
        for (fade = 1f; fade > 0f; fade -= Time.deltaTime / 0.4f) yield return null;
        fade = 0f;
        StartChase(first: false);
    }

    void StopAttackNow()
    {
        StopAllCoroutinesExcept();
        human.reachWeightR = 0f; HoldSlipper(); ring.gameObject.SetActive(false); attacking = false;
    }

    // Attack coroutines watch State and finish by themselves; nothing else to stop here.
    void StopAllCoroutinesExcept() { }

    // ===================================================================================== 3. cornered + finale
    IEnumerator FinaleBeat()
    {
        State = Phase.Cornered;
        SetScripted(true);
        Beat = "cornered";
        // let a running attack finish its swing before the camera takes over
        while (attacking) yield return null;
        ring.gameObject.SetActive(false);
        SetGait(0f);
        Vector3 sp = game.SpiderPos;
        if (game.spider) game.spider.enabled = false;
        Vector3 into = Flat(sp - human.transform.position).normalized;   // from him toward the corner
        Vector3 spot = Contain(Flat(sp) - into * 26f);
        Vector3 spiderEye = sp - into * 3f + Vector3.up * 2f;           // the spider's view, from the nook

        // Beat 1: the monster approaches; as the camera settles he is the dark silhouette again
        ShowCine(spiderEye, Head + Vector3.up * 2f, 70f);
        Vector3 from = human.transform.position;
        float dist = Flat(spot - from).magnitude;
        State = Phase.Finale;
        Beat = "approach";
        SetGait(6f);
        float walkTime = Mathf.Clamp(dist / 10f, 1.2f, 3f);
        for (float t = 0f; t < walkTime; t += Time.deltaTime)
        {
            human.transform.position = Floor(Vector3.Lerp(from, spot, Smooth(t / walkTime)));
            human.FaceTowards(sp, 240f);
            human.lookTarget = sp;
            cine.transform.rotation = Quaternion.Slerp(cine.transform.rotation, Quaternion.LookRotation(Head + Vector3.up * 2f - spiderEye), 4f * Time.deltaTime);
            yield return null;
        }
        human.transform.position = Floor(spot);
        human.transform.rotation = Quaternion.LookRotation(Flat(sp - human.transform.position));
        SetGait(0f);
        HoldSlipper();

        // Beat 2: the threat. He raises the slipper; the spider shrinks back into the corner.
        Beat = "raise";
        ShowCine(spiderEye, Head + Vector3.up * 6f, 70f);
        Vector3 spiderFrom = game.spider.transform.position;
        for (float t = 0f; t < 2.6f; t += Time.deltaTime)
        {
            human.reachWeightR = Smooth(t / 1.2f);
            human.reachTargetR = Head + Vector3.up * 11f + human.transform.forward * 1f;
            human.reachPoleR = human.transform.position + human.transform.right * 25f + Vector3.up * 20f;
            human.lookTarget = sp;
            // recoil: pressed back into the corner, trembling
            float k = Smooth(t / 0.8f);
            game.spider.transform.position = spiderFrom + into * (1.6f * k) + Random.insideUnitSphere * 0.05f * k;
            yield return null;
        }

        // Beat 3: the second shadow. Same light as the first: lightning from right behind the spider.
        Beat = "shadow";
        Vector3 lightPos = game.SpiderPos + into * 2.5f + Vector3.up * 1f;
        Vector3 chest = human.transform.position + Vector3.up * 26f;
        Vector3 dir = (chest - lightPos).normalized;
        Vector3 shadowAt = Physics.Raycast(chest + dir * 12f, dir, out var hit, 500f, ~(1 << 2)) ? hit.point : chest + dir * 150f;
        if (night) night.Lightning(1.6f, 0.5f);
        StartFlash(lightPos, chest, 80f, 3.6f, 3.6f, 1.2f);
        // wide, like the first shadow: the room, and his huge shadow on the far wall
        ShowCine(lightPos + Vector3.up * 22f - dir * 4f, Vector3.Lerp(chest, shadowAt, 0.6f), 78f);
        yield return new WaitForSeconds(1.6f);

        // he notices it and turns to look at his own shadow
        Beat = "sees";
        ShowCine(Flat(human.transform.position) - Flat(dir).normalized * 16f + Vector3.Cross(Vector3.up, Flat(dir).normalized) * 9f + Vector3.up * 30f, shadowAt + Vector3.up * 18f, 76f);
        StartFlash(lightPos, chest, 80f, 3.4f, 3f, 1.4f);
        Quaternion faceShadow = Quaternion.LookRotation(Flat(shadowAt - human.transform.position));
        for (float t = 0f; t < 1.3f; t += Time.deltaTime)
        {
            human.transform.rotation = Quaternion.RotateTowards(human.transform.rotation, faceShadow, 120f * Time.deltaTime);
            human.lookTarget = shadowAt + Vector3.up * 20f;
            yield return null;
        }
        yield return new WaitForSeconds(1.6f);

        // ... then back at the tiny spider, cowering
        Beat = "looks back";
        Quaternion faceSpider = Quaternion.LookRotation(Flat(sp - human.transform.position));
        for (float t = 0f; t < 1.2f; t += Time.deltaTime)
        {
            human.transform.rotation = Quaternion.RotateTowards(human.transform.rotation, faceSpider, 150f * Time.deltaTime);
            human.lookTarget = sp;
            yield return null;
        }
        // over his shoulder down at the spider: how small it is
        ShowCine(Head + Vector3.up * 4f - into * 6f + Vector3.Cross(Vector3.up, into) * 5f, game.SpiderPos, 45f);
        yield return new WaitForSeconds(1.6f);

        // Beat 4: he hesitates ... and slowly lowers his hand. A choice, not a magic trick.
        Beat = "lower";
        ShowCine(spiderEye, Head, 58f);
        yield return new WaitForSeconds(1.0f);   // hesitation
        Vector3 handHigh = human.reachTargetR;
        for (float t = 0f; t < 3.2f; t += Time.deltaTime)
        {
            float k = Smooth(t / 3.2f);
            human.reachTargetR = Vector3.Lerp(handHigh, human.transform.position + Vector3.up * 18f + human.transform.forward * 5f, k);
            human.reachWeightR = 1f - Smooth(Mathf.Clamp01((t - 2.0f) / 1.2f));
            human.slump = Mathf.Lerp(0f, 0.6f, k);   // the shoulders drop with it
            SetLook(Monster, Silhouette, k);          // the monster fades back to a dark shape
            if (t > 1.6f && slipper.parent) DropSlipper();
            yield return null;
        }
        human.reachWeightR = 0f;
        yield return new WaitForSeconds(0.8f);

        // Beat 5: the reveal. A lightning flash hides the swap: the silhouette was only ever a man.
        Beat = "reveal";
        whiteFlash = 1f;
        if (night) night.Lightning(1.2f, 0.4f);
        yield return null;
        Transform man = ShowOrdinaryMan(human.transform.position, human.transform.rotation, sitting: false);
        human.gameObject.SetActive(false);
        Vector3 manHead = man ? man.position + Vector3.up * 34f : Head;
        ShowCine(spiderEye, manHead, 58f);
        yield return new WaitForSeconds(2.2f);

        // ===================================================================================== 4. ending
        // he steps back and away; the spider creeps out of its corner
        Beat = "steps away";
        if (man)
        {
            Vector3 m0 = man.position, m1 = m0 - into * 12f;
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                man.position = Vector3.Lerp(m0, m1, Smooth(t / 1.6f));
                yield return null;
            }
        }
        Vector3 s0 = game.spider.transform.position, s1 = s0 - into * 5f;
        ShowCine(s0 - into * 14f + Vector3.up * 6f + Vector3.Cross(Vector3.up, into) * 6f, s0, 50f);
        for (float t = 0f; t < 2.2f; t += Time.deltaTime)
        {
            float k = Smooth(t / 2.2f);
            // cautious: a few steps, a pause, a few more
            game.spider.transform.position = Vector3.Lerp(s0, s1, k < 0.4f ? k : k < 0.6f ? 0.4f : k);
            yield return null;
        }

        // the man back on his couch, the spider safe in the same house
        Beat = "home";
        for (fade = 0f; fade < 1f; fade += Time.deltaTime / 1.0f) yield return null;
        fade = 1f;
        if (slipper) slipper.gameObject.SetActive(false);
        ShowOrdinaryMan(couchPos, couchRot, sitting: true);
        ShowCine(new Vector3(-322f, 58f, -236f), new Vector3(-262f, 16f, -150f), 60f);
        State = Phase.End;
        yield return new WaitForSeconds(0.3f);
        for (fade = 1f; fade > 0f; fade -= Time.deltaTime / 1.2f) yield return null;
        fade = 0f;
        yield return new WaitForSeconds(3.5f);
        for (fade = 0f; fade < 1f; fade += Time.deltaTime / 1.5f) yield return null;
        fade = 1f;
        Beat = "credits";
        endTitle = "<size=30><i>We were both just trying to feel safe at home.</i></size>";
        yield return new WaitForSeconds(4.5f);
        endTitle = "UNDER ONE ROOF\n<size=22>a game by xGT  ·  Out of Bounds Game Jam\n\nthanks for playing</size>";
        yield return new WaitForSeconds(6f);
        // hand the spider back: free roam in a house that is no longer hostile
        endTitle = null;
        if (game.spider) game.spider.enabled = true;
        SetScripted(false);
        for (fade = 1f; fade > 0f; fade -= Time.deltaTime / 1.0f) yield return null;
        fade = 0f;
        game.Show("You can keep exploring the house.", 4f);
    }

    // ===================================================================================== the ordinary man
    Transform ShowOrdinaryMan(Vector3 pos, Quaternion rot, bool sitting)
    {
        if (!ordinaryHuman) { SetLookOrdinaryFallback(); human.gameObject.SetActive(true); return null; }
        var m = ordinaryHuman;
        m.gameObject.SetActive(true);
        m.SetPositionAndRotation(Floor(pos), rot * Quaternion.Euler(0f, ordinaryYaw, 0f));
        PoseMan(m, sitting);
        // a soft warm light on his face: after the storm, he reads as a kind, ordinary person
        if (!m.Find("Warm face light"))
        {
            var l = new GameObject("Warm face light").AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, 0.85f, 0.7f); l.range = 70f; l.intensity = 1.3f; l.shadows = LightShadows.None;
            l.transform.SetParent(m, false);
            l.transform.position = m.position + Vector3.up * 34f + m.forward * 18f;
        }
        if (sitting) SitOnCushion(m, pos);
        return m;
    }

    /// Moves the seated man so his hips rest on the cushion top under the seat point.
    static void SitOnCushion(Transform m, Vector3 seat)
    {
        Transform pelvis = FindBone(m, "Pelvis") ?? FindBone(m, "Hip");
        if (!pelvis) { m.position += Vector3.up * 9f; return; }
        float top = Physics.Raycast(new Vector3(seat.x, 60f, seat.z), Vector3.down, out var hit, 70f, ~(1 << 2)) ? hit.point.y : 9f;
        Vector3 want = new Vector3(seat.x, top + 1.5f, seat.z);
        m.position += want - pelvis.position;
    }

    /// Arms down (the model comes in a T/A-pose); seated: thighs forward, shins down.
    void PoseMan(Transform m, bool sitting)
    {
        var anim = m.GetComponentInChildren<Animator>();
        if (anim) anim.enabled = false;
        Vector3 fwd = m.forward * (ordinaryYaw == 0f ? 1f : 1f);
        foreach (var side in new[] { "L", "R" })
        {
            Aim(m, $"{side}_Upperarm", $"{side}_Forearm", Vector3.down + (side == "L" ? -m.right : m.right) * 0.12f);
            Aim(m, $"{side}_Forearm", $"{side}_Hand", Vector3.down + fwd * 0.15f);
            if (sitting)
            {
                Aim(m, $"{side}_Thigh", $"{side}_Calf", fwd);
                Aim(m, $"{side}_Calf", $"{side}_Foot", Vector3.down);
            }
        }
    }

    static void Aim(Transform root, string bone, string child, Vector3 dir)
    {
        Transform b = FindBone(root, bone), c = FindBone(root, child);
        if (!b || !c) return;
        b.rotation = Quaternion.FromToRotation(c.position - b.position, dir.normalized) * b.rotation;
    }

    static Transform FindBone(Transform root, string part)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name.EndsWith(part) && !t.name.Contains("Twist") && !t.name.Contains("Share")) return t;
        return null;
    }

    void SetLookOrdinaryFallback()
    {
        var plain = new Look { baseCol = new Color(0.3f, 0.26f, 0.23f), revealCol = new Color(0.68f, 0.56f, 0.47f), rim = new Color(1f, 0.86f, 0.66f), rimStrength = 0.3f, reveal = 1f, eyes = 0f, scale = 1f };
        SetLook(plain, plain, 1f);
    }

    // ===================================================================================== human helpers
    void MoveHuman(Vector3 goal, float speed, float stopAt)
    {
        Vector3 hp = human.transform.position;
        Vector3 d = Flat(goal - hp);
        float dist = d.magnitude;
        float step = dist > stopAt ? Mathf.Min(speed * Time.deltaTime, dist - stopAt) : 0f;
        Vector3 np = Contain(hp + (dist > 0.01f ? d / dist : Vector3.zero) * step);
        human.transform.position = Floor(np);
        if (dist > 0.5f) human.FaceTowards(goal, 260f);
        SetGait(step > 0.0001f ? speed : 0f);
    }

    void SetGait(float speed)
    {
        bool walk = speed > 0.1f;
        if (walk == walking && Mathf.Abs(speed - gaitSpeed) < 0.5f) return;
        walking = walk; gaitSpeed = speed;
        if (walk) human.Play(HumanActor.Clip.Walk, 0.2f, Mathf.Clamp(speed / 12f, 0.5f, 1.2f));
        else human.Play(HumanActor.Clip.Idle, 0.25f);
    }

    /// Keep him inside the living room and out of the big furniture.
    Vector3 Contain(Vector3 p)
    {
        p.x = Mathf.Clamp(p.x, room.xMin, room.xMax);
        p.z = Mathf.Clamp(p.z, room.yMin, room.yMax);
        foreach (var r in obstacles)
        {
            if (!r.Contains(new Vector2(p.x, p.z))) continue;
            float l = p.x - r.xMin, rr = r.xMax - p.x, b = p.z - r.yMin, t = r.yMax - p.z;
            float m = Mathf.Min(Mathf.Min(l, rr), Mathf.Min(b, t));
            if (m == l) p.x = r.xMin; else if (m == rr) p.x = r.xMax; else if (m == b) p.z = r.yMin; else p.z = r.yMax;
        }
        return p;
    }

    void FindObstacles()
    {
        obstacles.Clear();
        var c = new Vector3(room.center.x, 15f, room.center.y);
        foreach (var col in Physics.OverlapBox(c, new Vector3(room.width * 0.5f, 14f, room.height * 0.5f)))
        {
            var b = col.bounds;
            if (b.min.y > 4f || b.size.y < 6f || b.size.x > 90f || b.size.z > 90f || b.size.x * b.size.z < 60f) continue;
            obstacles.Add(Rect.MinMaxRect(b.min.x - 5f, b.min.z - 5f, b.max.x + 5f, b.max.z + 5f));
        }
    }

    void SetLook(Look a, Look b, float k)
    {
        if (!human.body) return;
        var block = new MaterialPropertyBlock();
        human.body.GetPropertyBlock(block);
        block.SetColor(ColorId, Color.Lerp(a.baseCol, b.baseCol, k));
        block.SetColor(RevealColorId, Color.Lerp(a.revealCol, b.revealCol, k));
        block.SetColor(RimId, Color.Lerp(a.rim, b.rim, k));
        block.SetFloat(RimStrengthId, Mathf.Lerp(a.rimStrength, b.rimStrength, k));
        human.body.SetPropertyBlock(block);
        human.SetReveal(Mathf.Lerp(a.reveal, b.reveal, k));
        human.transform.localScale = baseScale * Mathf.Lerp(a.scale, b.scale, k);
        float e = Mathf.Lerp(a.eyes, b.eyes, k);
        if (eyeL) { eyeL.gameObject.SetActive(e > 0.02f); eyeR.gameObject.SetActive(e > 0.02f); float ps = eyeL.parent ? eyeL.parent.lossyScale.x : 1f; eyeL.localScale = eyeR.localScale = Vector3.one * e * eyeSize / Mathf.Max(0.001f, ps); }
    }

    /// Before the chase he is the unknown dark shape again (the intro left him half revealed).
    public void SilhouetteNow() { baseScale = human.transform.localScale; SetLook(Silhouette, Silhouette, 1f); }

    // ===================================================================================== props
    float eyeSize;
    void MakeProps()
    {
        if (slipper) return;
        var slipMat = new Material(FindShader("UOR/Toon", "Legacy Shaders/Diffuse")) { color = new Color(0.45f, 0.08f, 0.07f) };
        slipper = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        slipper.name = "Slipper";
        Destroy(slipper.GetComponent<Collider>());
        slipper.localScale = new Vector3(2.4f, 0.6f, 6f);
        slipper.GetComponent<Renderer>().sharedMaterial = slipMat;
        HoldSlipper();

        ringMat = new Material(Shader.Find("Sprites/Default")) { color = new Color(1f, 0.15f, 0.08f, 0.4f) };
        ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
        ring.name = "Attack marker";
        Destroy(ring.GetComponent<Collider>());
        ring.GetComponent<Renderer>().sharedMaterial = ringMat;
        ring.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ring.gameObject.SetActive(false);

        // glowing eyes for the monster look
        var eyeMat = new Material(FindShader("Unlit/Color", "Sprites/Default")) { color = new Color(1f, 0.25f, 0.1f) };
        Transform head = human.head ? human.head : human.transform;
        eyeSize = 0.9f;
        eyeL = MakeEye(head, eyeMat, -0.75f); eyeR = MakeEye(head, eyeMat, 0.75f);

        // the lightning spot (casts the big shadows)
        flashLight = new GameObject("Lightning spot").AddComponent<Light>();
        flashLight.type = LightType.Spot;
        flashLight.shadows = LightShadows.Hard;
        flashLight.shadowStrength = 1f;
        flashLight.shadowBias = 0.02f;
        flashLight.renderMode = LightRenderMode.ForcePixel;
        flashLight.color = new Color(0.82f, 0.88f, 1f);
        flashLight.range = 520f;
        flashLight.intensity = 0f;
        flashLight.enabled = false;
    }

    Transform MakeEye(Transform head, Material m, float side)
    {
        var e = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
        e.name = "Monster eye";
        Destroy(e.GetComponent<Collider>());
        e.GetComponent<Renderer>().sharedMaterial = m;
        e.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Vector3 f = human.transform.forward, r = human.transform.right;
        e.position = head.position + f * 2.3f + Vector3.up * 0.6f + r * side;
        e.SetParent(head, true);
        e.gameObject.SetActive(false);
        return e;
    }

    void HoldSlipper()
    {
        if (!slipper) return;
        Transform hand = human.handR ? human.handR : human.transform;
        slipper.gameObject.SetActive(true);
        slipper.SetParent(null, true);            // world scale stays 2.4 x 0.6 x 6 (the hand bone is scaled x20)
        slipper.localScale = new Vector3(2.4f, 0.6f, 6f);
        slipper.position = hand.position + (human.forearmR ? (hand.position - human.forearmR.position).normalized * 2.5f : Vector3.zero);
        slipper.rotation = Quaternion.LookRotation(human.forearmR ? (hand.position - human.forearmR.position).normalized : Vector3.down, human.transform.forward);
        slipper.SetParent(hand, true);
    }

    void DropSlipper()
    {
        slipper.SetParent(null, true);
        StartCoroutine(Fall(slipper));
    }

    IEnumerator Fall(Transform t)
    {
        float v = 0f;
        while (t && t.position.y > 1f)
        {
            v += 60f * Time.deltaTime;
            t.position += Vector3.down * v * Time.deltaTime;
            t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(Flat(t.forward) + Vector3.right * 0.01f), 200f * Time.deltaTime);
            yield return null;
        }
        if (t) { sfx.PlayOneShot(thud, 0.35f); t.position = new Vector3(t.position.x, 1f, t.position.z); }
    }

    // ===================================================================================== camera, light, fx
    void ShowCine(Vector3 pos, Vector3 look, float fov)
    {
        if (!cine)
        {
            cine = new GameObject("Ending camera").AddComponent<Camera>();
            cine.CopyFrom(mainCamera);
            cine.depth = mainCamera.depth + 1;
        }
        cine.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos));
        cine.fieldOfView = fov;
        cine.enabled = true;
        mainCamera.enabled = false;
    }

    void HideCine()
    {
        if (cine) cine.enabled = false;
        mainCamera.enabled = true;
    }

    Coroutine flashing; float baseShadowDistance = -1f;
    /// One lightning light: a new strike replaces the one still fading.
    void StartFlash(Vector3 from, Vector3 at, float angle, float peak, float length, float hold = 0f)
    {
        if (flashing != null) StopCoroutine(flashing);
        if (baseShadowDistance < 0f) baseShadowDistance = QualitySettings.shadowDistance;
        flashing = StartCoroutine(Flash(from, at, angle, peak, length, hold));
    }

    IEnumerator Flash(Vector3 from, Vector3 at, float angle, float peak, float length, float hold = 0f)
    {
        flashLight.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
        flashLight.spotAngle = angle;
        flashLight.enabled = true;
        QualitySettings.shadowDistance = 600f;
        for (float t = 0f; t < length; t += Time.deltaTime)
        {
            // double strike, then a flickering decay
            // (hold: the light stays up long enough for the shadow to be read)
            float k = t < 0.12f ? 1f : t < 0.22f ? 0.25f : t < 0.4f + hold ? 1f : Mathf.Exp(-(t - 0.4f - hold) * 3f) * (0.75f + 0.25f * Mathf.Sin(t * 50f));
            flashLight.intensity = peak * k;
            yield return null;
        }
        flashLight.intensity = 0f;
        flashLight.enabled = false;
        QualitySettings.shadowDistance = baseShadowDistance;
        flashing = null;
    }

    void SetScripted(bool on)
    {
        Scripted = on;
        if (lab) { if (on) { helpWasOn = lab.showHelp; lab.showHelp = false; } else lab.showHelp = helpWasOn; }
        if (!on)
        {
            TraversalInput.Override = null;
            HideCine();
            if (game.spider && game.spider.view) game.spider.view.Snap();
        }
    }

    void Caption(string text, float seconds) { caption = text; captionUntil = Time.time + seconds; }

    // ===================================================================================== HUD
    void OnGUI()
    {
        if (State == Phase.Idle) return;
        if (bigStyle == null)
        {
            bigStyle = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleCenter, richText = true, fontStyle = FontStyle.Bold, wordWrap = true };
            smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.UpperCenter, richText = true };
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 54, alignment = TextAnchor.MiddleCenter, richText = true, fontStyle = FontStyle.Bold, wordWrap = true };
        }
        float w = Screen.width, h = Screen.height;
        if (redFlash > 0f) Fill(new Color(0.7f, 0f, 0f, 0.35f * redFlash));
        if (!Scripted && State == Phase.Chase)
        {
            Label(new Rect(0, h - 36, w, 30), $"<b>RUN</b>  ·  dodge the red rings  ·  {ChaseTime:0}s", smallStyle);
            game.Waypoint(route[RouteIndex] + Vector3.up * 3f, RouteIndex == route.Length - 1 ? "corner" : "escape");
        }
        if (whiteFlash > 0f) Fill(new Color(0.9f, 0.94f, 1f, whiteFlash));
        if (fade > 0f) Fill(new Color(0f, 0f, 0f, fade));
        if (Time.time < captionUntil && !string.IsNullOrEmpty(caption))
            Label(new Rect(w * 0.1f, h * 0.78f, w * 0.8f, 80f), caption, bigStyle);
        if (!string.IsNullOrEmpty(endTitle))
            Label(new Rect(w * 0.1f, h * 0.3f, w * 0.8f, 220f), endTitle, titleStyle);
    }

    static void Fill(Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = o; }

    static void Label(Rect r, string text, GUIStyle style)
    {
        var old = style.normal.textColor;
        style.normal.textColor = new Color(0, 0, 0, 0.75f);
        GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, style);
        style.normal.textColor = new Color(1f, 0.96f, 0.86f);
        GUI.Label(r, text, style);
        style.normal.textColor = old;
    }

    // ===================================================================================== small utils
    /// Shaders that might be stripped from a web build fall back to ones that are always included.
    static Shader FindShader(string name, string fallback) => Shader.Find(name) ? Shader.Find(name) : Shader.Find(fallback);

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    Vector3 Floor(Vector3 p) { p.y = human.floorY; return p; }
    static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    static AudioClip MakeThud(float len, float freq)
    {
        const int rate = 22050;
        var d = new float[(int)(rate * len)];
        var rnd = new System.Random(3);
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / rate;
            d[i] = (Mathf.Sin(2f * Mathf.PI * freq * t * (1f - t)) * 0.8f + ((float)rnd.NextDouble() * 2f - 1f) * 0.3f * Mathf.Exp(-t * 30f)) * Mathf.Exp(-t * 9f);
        }
        var c = AudioClip.Create("Slipper thud", d.Length, 1, rate, false); c.SetData(d, 0); return c;
    }

    static AudioClip MakeWhoosh()
    {
        const int rate = 22050; const float len = 0.25f;
        var d = new float[(int)(rate * len)];
        var rnd = new System.Random(9);
        float lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / len / rate;
            lp = 0.7f * lp + 0.3f * ((float)rnd.NextDouble() * 2f - 1f);
            d[i] = lp * Mathf.Sin(Mathf.PI * t) * 0.6f;
        }
        var c = AudioClip.Create("Whoosh", d.Length, 1, rate, false); c.SetData(d, 0); return c;
    }
}
