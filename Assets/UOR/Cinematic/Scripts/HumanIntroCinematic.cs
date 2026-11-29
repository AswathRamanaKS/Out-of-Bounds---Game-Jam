using System;
using System.Collections;
using UnityEngine;

/// "Someone comes home" — the real-time intro of the human, played once when the spider reaches the
/// front entrance. A lightweight scripted sequencer: everything (blocking, props, lights, cameras) is a
/// function of the cinematic clock T, plus a few one-shot events (clip changes, sounds).
///
/// Shots (seconds):
///   1  0.0- 4.6  Threshold   low tele shot down the hall: the door opens, lightning, a dark shape steps in
///   2  4.6- 7.4  The drop    low by the bench: the bag thuds down, the door swings shut behind him
///   3  7.4-10.8  Passage     from the dark dining room: his silhouette crosses the lit arch
///   4 10.8-13.2  Kitchen     he crosses the dark kitchen to the fridge
///   5 13.2-16.4  Cold light  from inside the fridge: its light finds an ordinary, tired face
///   6 16.4-22.2  Home        from where the TV stands: he trudges round the couch and drops onto it
///   7 22.2-26.2  Glow        slow push-in: remote, the TV comes on and stays on
public class HumanIntroCinematic : MonoBehaviour
{
    public static bool Playing { get; private set; }
    public static bool HasPlayed { get; private set; }
    public event Action Finished;

    [Header("Cast and crew")]
    public HumanActor human;
    public Camera cineCamera;
    public Camera gameplayCamera;
    public Transform spiderRoot;
    public TraversalLab lab;
    public UORNight night;
    public UORTVSet tv;

    [Header("Props")]
    public Transform frontDoorHinge;
    public Transform bag;
    public Transform bottle;
    public Transform remote;
    public Transform fridgeDoorHinge;
    public GameObject fridgeProxy;     // proxy door + lit interior, only shown while it is in use
    public GameObject fridgeInterior;
    public Light fridgeLight;
    public Vector3 benchRest = new Vector3(-129f, 13.2f, -254f);
    public Vector3 bottleShelf = new Vector3(8.4f, 24.5f, 56f);
    public Vector3 remoteRest = new Vector3(-252f, 10.6f, -158f);

    public const float Length = 26.2f;
    [Header("Debug")]
    [Tooltip("Editor testing: freeze time (timeScale 0) when T passes this. -1 = off.")]
    public float pauseAt = -1f;
    public float T { get; private set; }

    // ---- Blocking -------------------------------------------------------------------------------------
    struct Leg { public float t0, speed; public Vector3[] pts; public bool cut, sidestep; }
    static Vector3 P(float x, float z) => new Vector3(x, 0f, z);

    const float WalkSpeed = 22f;
    static readonly Vector3 StartPos = P(-101f, -275.6f);
    static readonly Vector3 SitApproach = P(-266f, -172f);
    static readonly Vector3 SitRoot = P(-259.4f, -172f);
    const float SitYaw = -90f;

    static readonly Leg[] Legs =
    {
        new Leg { t0 = 1.9f, speed = WalkSpeed * 0.85f, pts = new[] { StartPos, P(-99f, -262f), P(-104f, -253f), P(-115f, -250f) } },
        new Leg { t0 = 5.6f, speed = WalkSpeed * 0.85f, pts = new[] { P(-115f, -250f), P(-99f, -240f), P(-70f, -229f), P(-40f, -224f), P(-12f, -212f), P(0f, -185f) } },
        new Leg { t0 = 10.8f, speed = WalkSpeed * 0.9f, cut = true, pts = new[] { P(-6f, 2f), P(-2f, 20f), P(0f, 34f) } },
        new Leg { t0 = 13.9f, speed = 14f, sidestep = true, pts = new[] { P(0f, 34f), P(3f, 43f) } },
        new Leg { t0 = 15.3f, speed = 14f, sidestep = true, pts = new[] { P(3f, 43f), P(0f, 35f) } },
        new Leg { t0 = 16.4f, speed = WalkSpeed * 0.9f, cut = true, pts = new[] { P(-232f, -222f), P(-262f, -217f), P(-270f, -196f), SitApproach } },
    };

    struct Face { public float t; public float yaw; }
    static readonly Face[] Facing =
    {
        new Face { t = 0f, yaw = 0f },
        new Face { t = 4.0f, yaw = -105f },  // to the bench
        new Face { t = 12.4f, yaw = 90f },   // the fridge
        new Face { t = 20.2f, yaw = SitYaw },
    };

    // ---- Cameras --------------------------------------------------------------------------------------
    struct Shot { public float t0, t1, fov0, fov1, track, headY; public Vector3 pos0, pos1, look0, look1; }
    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
    static readonly Shot[] Shots =
    {
        new Shot { t0 = 0f,    t1 = 4.6f,  pos0 = V(-99f, 7.5f, -198f), pos1 = V(-100f, 7.5f, -208f), look0 = V(-94f, 27f, -264f), look1 = V(-101f, 27f, -256f), fov0 = 40f, fov1 = 37f, track = 0.35f, headY = 30f },
        new Shot { t0 = 4.6f,  t1 = 7.4f,  pos0 = V(-137f, 7f, -238f),  pos1 = V(-135f, 7.5f, -240f), look0 = V(-114f, 22f, -253f), look1 = V(-108f, 24f, -246f), fov0 = 46f, fov1 = 45f, track = 0.4f,  headY = 24f },
        new Shot { t0 = 7.4f,  t1 = 10.8f, pos0 = V(12f, 10f, -196f),   pos1 = V(10f, 10.5f, -199f),  look0 = V(-40f, 26f, -226f),  look1 = V(-24f, 26f, -218f),  fov0 = 42f, fov1 = 42f, track = 0.55f, headY = 30f },
        new Shot { t0 = 10.8f, t1 = 13.15f, pos0 = V(14f, 16f, 14f),    pos1 = V(12f, 17f, 17f),      look0 = V(-2f, 27f, 36f),     look1 = V(2f, 28f, 40f),      fov0 = 50f, fov1 = 47f, track = 0.4f,  headY = 32f },
        new Shot { t0 = 13.15f, t1 = 16.4f, pos0 = V(8.6f, 25.5f, 51f), pos1 = V(8.6f, 26.5f, 49f),   look0 = V(1.5f, 30f, 37f),    look1 = V(1.5f, 30.5f, 38f),  fov0 = 60f, fov1 = 54f, track = 0.3f,  headY = 33f },
        new Shot { t0 = 16.4f, t1 = 22.2f, pos0 = V(-345f, 10f, -205f), pos1 = V(-343f, 10.5f, -200f), look0 = V(-262f, 22f, -205f), look1 = V(-262f, 18f, -180f), fov0 = 52f, fov1 = 50f, track = 0.35f, headY = 26f },
        new Shot { t0 = 22.2f, t1 = Length, pos0 = V(-293f, 23f, -152f), pos1 = V(-286f, 22f, -157f), look0 = V(-258f, 18f, -172f), look1 = V(-258f, 17f, -172f), fov0 = 40f, fov1 = 35f, track = 0.15f, headY = 20f },
    };

    // ---- Runtime state --------------------------------------------------------------------------------
    int shotIndex = -1;
    Vector3 headSmooth, headVel;
    float fade = 1f;
    bool bagDropped, bottleTaken, remoteTaken;
    Vector3 bagFrom;
    Renderer[] spiderRenderers;
    bool[] spiderWasOn;
    bool helpWasOn;
    AudioSource sfx, hum;
    AudioClip creak, thud, shut, fridgeHum, seal;
    Texture2D black;
    readonly bool[] fired = new bool[32];

    [ContextMenu("Play now")]
    public void Play()
    {
        if (Playing) return;
        StartCoroutine(Run());
    }

    void Awake()
    {
        if (human) human.gameObject.SetActive(false);
        if (cineCamera) cineCamera.enabled = false;
        if (fridgeProxy) fridgeProxy.SetActive(false);
    }

    IEnumerator Run()
    {
        Playing = true;
        black = new Texture2D(1, 1); black.SetPixel(0, 0, Color.black); black.Apply();
        // Fade the garden out.
        for (fade = 0f; fade < 1f; fade += Time.unscaledDeltaTime / 0.7f) yield return null;
        fade = 1f;

        Setup();
        T = 0f;
        while (T < Length)
        {
            Tick(T);
            yield return null;
            T += Time.deltaTime;
            if (pauseAt >= 0f && T >= pauseAt) { pauseAt = -1f; Time.timeScale = 0f; }
        }
        Tick(Length);
        Teardown();
        HasPlayed = true;
        Playing = false;
        Finished?.Invoke();
        for (fade = 1f; fade > 0f; fade -= Time.unscaledDeltaTime / 0.7f) yield return null;
        fade = 0f;
    }

    void Setup()
    {
        if (night) night.SetNight();
        if (spiderRoot)
        {
            spiderRenderers = spiderRoot.GetComponentsInChildren<Renderer>(true);
            spiderWasOn = new bool[spiderRenderers.Length];
            for (int i = 0; i < spiderRenderers.Length; i++) { spiderWasOn[i] = spiderRenderers[i].enabled; spiderRenderers[i].enabled = false; }
        }
        if (lab) { helpWasOn = lab.showHelp; lab.showHelp = false; }
        if (gameplayCamera) gameplayCamera.enabled = false;
        cineCamera.enabled = true;
        human.gameObject.SetActive(true);
        human.Place(StartPos, 0f);
        human.Play(HumanActor.Clip.Idle, 0f);
        human.SetReveal(0f);
        human.slump = 0.6f;
        if (fridgeProxy) fridgeProxy.SetActive(true);
        if (fridgeInterior) fridgeInterior.SetActive(false);
        if (fridgeLight) { fridgeLight.intensity = 0f; fridgeLight.gameObject.SetActive(true); }
        if (bottle) { bottle.gameObject.SetActive(true); bottle.SetPositionAndRotation(bottleShelf, Quaternion.identity); }
        if (remote) { remote.gameObject.SetActive(true); remote.SetPositionAndRotation(remoteRest, Quaternion.Euler(0f, 30f, 0f)); }
        if (bag) bag.gameObject.SetActive(true);
        sfx = gameObject.AddComponent<AudioSource>(); sfx.playOnAwake = false;
        hum = gameObject.AddComponent<AudioSource>(); hum.playOnAwake = false; hum.loop = true;
        creak = Synth.Creak(); thud = Synth.Thud(0.35f, 70f); shut = Synth.Thud(0.5f, 52f); fridgeHum = Synth.Hum(); seal = Synth.Thud(0.25f, 120f);
        hum.clip = fridgeHum;
        Array.Clear(fired, 0, fired.Length);
        bagDropped = bottleTaken = remoteTaken = false;
        shotIndex = -1;
    }

    void Teardown()
    {
        // The human stays on the couch watching TV; the TV stays on; night stays.
        human.reachWeightR = human.reachWeightL = 0f;
        if (spiderRenderers != null)
            for (int i = 0; i < spiderRenderers.Length; i++) if (spiderRenderers[i]) spiderRenderers[i].enabled = spiderWasOn[i];
        if (lab) lab.showHelp = helpWasOn;
        cineCamera.enabled = false;
        if (gameplayCamera) gameplayCamera.enabled = true;
        if (fridgeProxy) fridgeProxy.SetActive(false);
        if (fridgeLight) fridgeLight.gameObject.SetActive(false);
        if (hum) hum.Stop();
        TraversalInput.Override = null;
    }

    void Update()
    {
        // Spider controls are off for the whole sequence (including the fades).
        if (Playing) TraversalInput.Override = new TraversalInput();
    }

    // ---------------------------------------------------------------------------------------------------
    void Tick(float t)
    {
        Events(t);
        Block(t);
        Props(t);
        Arms(t);
        CameraTick(t);
        float reveal = Ramp(t, 13.3f, 16.0f) * 0.4f + Ramp(t, 16.4f, 22f) * 0.05f + Ramp(t, 23.4f, 24.8f) * 0.25f;
        human.SetReveal(reveal);
        human.slump = t < 5.2f ? 0.6f : t < 6f ? 0.9f : t < 20.75f ? 0.6f : 0.25f;
        // Fade in from the night cut, out at the end.
        fade = Mathf.Max(1f - Ramp(t, 0f, 0.8f), Ramp(t, Length - 0.6f, Length));
    }

    bool Once(int id, float t, float at)
    {
        if (fired[id] || t < at) return false;
        fired[id] = true;
        return true;
    }

    void Events(float t)
    {
        var C = HumanActor.Clip.Idle;
        if (Once(0, t, 0.5f)) human.Play(HumanActor.Clip.PushDoor, 0.25f, 0.9f, false);
        if (Once(1, t, 0.85f)) sfx.PlayOneShot(creak, 0.45f);
        if (Once(2, t, 1.4f) && night) night.Lightning(1f, 0.7f);
        if (Once(3, t, 1.9f)) human.Play(HumanActor.Clip.Walk, 0.3f, 0.85f);
        if (Once(4, t, 4.1f)) human.Play(C, 0.35f);
        if (Once(5, t, 4.95f)) { bagDropped = true; bagFrom = bag ? bag.position : benchRest; }
        if (Once(6, t, 5.22f)) sfx.PlayOneShot(thud, 0.7f);
        if (Once(7, t, 5.6f)) human.Play(HumanActor.Clip.Walk, 0.3f, 0.85f);
        if (Once(8, t, 5.95f)) sfx.PlayOneShot(shut, 0.55f);
        if (Once(9, t, 10.8f)) human.Play(HumanActor.Clip.Walk, 0f, 0.9f);
        if (Once(10, t, 12.45f)) human.Play(C, 0.3f);
        if (Once(11, t, 13.25f)) { sfx.PlayOneShot(seal, 0.5f); hum.volume = 0.18f; hum.Play(); }
        if (Once(12, t, 13.9f)) human.Play(HumanActor.Clip.Walk, 0.2f, 0.6f);
        if (Once(13, t, 14.5f)) human.Play(C, 0.25f);
        if (Once(14, t, 15.0f)) bottleTaken = true;
        if (Once(15, t, 15.3f)) human.Play(HumanActor.Clip.Walk, 0.2f, 0.6f);
        if (Once(16, t, 15.85f)) human.Play(C, 0.25f);
        if (Once(17, t, 16.2f)) { sfx.PlayOneShot(seal, 0.6f); hum.Stop(); }
        if (Once(18, t, 16.4f)) human.Play(HumanActor.Clip.Walk, 0f, 0.9f);
        if (Once(19, t, 20.2f)) human.Play(C, 0.25f);
        if (Once(20, t, 20.75f)) human.Play(HumanActor.Clip.SitDown, 0.15f, 1.25f, false);
        if (Once(21, t, 21.45f)) sfx.PlayOneShot(thud, 0.5f);
        if (Once(22, t, 22.05f)) human.Play(HumanActor.Clip.SitIdle, 0.35f, 0.7f);
        if (Once(23, t, 22.85f)) remoteTaken = true;
        if (Once(24, t, 23.4f) && tv) tv.TurnOn();
    }

    void Block(float t)
    {
        // Position: the leg in progress, or where the last one ended.
        Vector3 pos = StartPos; Vector3 heading = Vector3.zero; bool walking = false, snap = false, sidestep = false;
        foreach (var leg in Legs)
        {
            if (t < leg.t0) break;
            float len = PathLength(leg.pts);
            float s = (t - leg.t0) * leg.speed;
            pos = PathPoint(leg.pts, Mathf.Min(s, len), out heading);
            walking = s < len;
            snap = leg.cut && t - leg.t0 < 0.05f;
            sidestep = leg.sidestep;
        }
        // The flop onto the couch slides the root back as the clip sits him down.
        float sit = Smooth(Ramp(t, 20.75f, 21.6f));
        if (sit > 0f) pos = Vector3.Lerp(SitApproach, SitRoot, sit);
        human.Place(pos, human.transform.eulerAngles.y);

        float yaw;
        if (walking && !sidestep && heading.sqrMagnitude > 1e-4f) yaw = Quaternion.LookRotation(heading).eulerAngles.y;
        else
        {
            yaw = Facing[0].yaw;
            foreach (var f in Facing) if (t >= f.t) yaw = f.yaw;
            if (t < 4.0f && t >= 1.9f) yaw = human.transform.eulerAngles.y; // keep last walking heading
        }
        if (snap || t < 0.02f) human.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        else human.transform.rotation = Quaternion.RotateTowards(human.transform.rotation, Quaternion.Euler(0f, yaw, 0f), (walking ? 240f : 200f) * Time.deltaTime);

        // Head: look into the fridge, then at the TV.
        human.lookTarget = t < 17f ? bottleShelf : (tv ? tv.transform.position + Vector3.up * 8f : human.lookTarget);
        human.lookWeight = Ramp(t, 13.8f, 14.3f) * (1f - Ramp(t, 15.3f, 15.8f)) * 0.6f + Ramp(t, 22.0f, 22.8f) * 0.75f;
    }

    void Props(float t)
    {
        // Front door: pushed open, then swings shut behind him.
        if (frontDoorHinge)
        {
            float open = Smooth(Ramp(t, 0.85f, 2.5f)) * (1f - Smooth(Ramp(t, 4.6f, 5.95f)));
            frontDoorHinge.localRotation = Quaternion.Euler(0f, 88f * open, 0f);
        }
        // Bag: hangs from the left hand, dropped onto the bench.
        if (bag)
        {
            if (!bagDropped)
            {
                Vector3 hand = human.handL ? human.handL.position : human.transform.position + Vector3.up * 18f;
                float sway = Mathf.Sin(t * 5.3f) * 4f;
                bag.SetPositionAndRotation(hand + Vector3.down * 4.6f, Quaternion.Euler(sway, human.transform.eulerAngles.y + 90f, 0f));
            }
            else
            {
                float k = Mathf.Clamp01((t - 4.95f) / 0.27f);
                Vector3 p = Vector3.Lerp(bagFrom, benchRest, k);
                p.y = Mathf.Lerp(bagFrom.y, benchRest.y, k * k);
                float settle = Mathf.Clamp01((t - 5.22f) / 0.25f);
                float tilt = Mathf.Lerp(0f, 84f, k) + Mathf.Sin(settle * Mathf.PI) * 6f * (1f - settle);
                bag.SetPositionAndRotation(p, Quaternion.Euler(tilt, -20f, 0f));
            }
        }
        // Fridge: proxy door swings open on its hinge, the cold light and interior come with it.
        float fridgeOpen = Smooth(Ramp(t, 13.2f, 14.0f)) * (1f - Smooth(Ramp(t, 15.75f, 16.2f)));
        if (fridgeDoorHinge) fridgeDoorHinge.localRotation = Quaternion.Euler(0f, 105f * fridgeOpen, 0f);
        if (fridgeInterior) fridgeInterior.SetActive(fridgeOpen > 0.02f);
        if (fridgeLight) fridgeLight.intensity = 1.4f * Mathf.Clamp01(fridgeOpen * 1.6f) * (t < 13.45f && t > 13.3f ? 0.5f : 1f);
        // Bottle in the left hand once taken.
        // Bottle gripped in the left palm: centred a little past the wrist along the forearm, standing upright.
        if (bottle && bottleTaken && human.handL)
        {
            Vector3 along = human.forearmL ? (human.handL.position - human.forearmL.position).normalized : Vector3.down;
            Vector3 palm = human.handL.position + along * 1.7f;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, along);
            if (up.sqrMagnitude < 1e-4f) up = human.transform.forward;
            bottle.SetPositionAndRotation(palm - up.normalized * 0.6f, Quaternion.LookRotation(Vector3.ProjectOnPlane(human.transform.forward, up.normalized), up.normalized));
        }
        // Remote in the right hand once picked up from the arm of the couch.
        if (remote && remoteTaken && human.handR && human.forearmR)
        {
            Vector3 along = (human.handR.position - human.forearmR.position).normalized;
            remote.SetPositionAndRotation(human.handR.position + along * 1.4f, Quaternion.LookRotation(along, Vector3.up));
        }
    }

    void Arms(float t)
    {
        Transform tr = human.transform;
        Vector3 fwd = tr.forward, right = tr.right;
        // Left: drop the bag, then reach into the fridge.
        float bagReach = Ramp(t, 4.2f, 4.85f) * (1f - Ramp(t, 5.0f, 5.5f));
        float grab = Ramp(t, 14.45f, 14.95f) * (1f - Ramp(t, 15.05f, 15.5f));
        if (bagReach > 0f)
        {
            human.reachTargetL = new Vector3(-124f, 19f, -252f);
            human.reachWeightL = Smooth(bagReach) * 0.9f;
        }
        else if (grab > 0f)
        {
            human.reachTargetL = bottleShelf + Vector3.down * 1f;
            human.reachWeightL = Smooth(grab) * 0.95f;
        }
        else if (t > 21.6f)
        {
            human.reachTargetL = Lap(-2.8f);
            human.reachWeightL = Smooth(Ramp(t, 21.6f, 22.3f)) * 0.75f;
        }
        else human.reachWeightL = 0f;
        human.reachPoleL = tr.position + Vector3.up * 10f - right * 14f - fwd * 6f;

        // Right: fridge handle, push the fridge shut, the remote, point it at the TV.
        float handle = Ramp(t, 12.75f, 13.2f) * (1f - Ramp(t, 13.55f, 14.0f));
        float push = Ramp(t, 15.6f, 15.85f) * (1f - Ramp(t, 16.0f, 16.35f));
        float pick = Ramp(t, 22.3f, 22.8f) * (1f - Ramp(t, 22.9f, 23.1f));
        float point = Ramp(t, 22.9f, 23.35f);
        human.reachPoleR = tr.position + Vector3.up * 10f + right * 14f - fwd * 6f;
        if (handle > 0f) { human.reachTargetR = new Vector3(7.0f, 28f, 39.5f); human.reachWeightR = Smooth(handle); }
        else if (push > 0f) { human.reachTargetR = new Vector3(6f, 27f, 47f); human.reachWeightR = Smooth(push) * 0.8f; }
        else if (pick > 0f) { human.reachTargetR = remoteRest + Vector3.up * 1.5f; human.reachWeightR = Smooth(pick) * 0.9f; }
        else if (point > 0f && tv && human.upperArmR)
        {
            Vector3 sh = human.upperArmR.position;
            Vector3 to = (tv.transform.position + Vector3.up * 6f - sh).normalized;
            float settle = Smooth(Ramp(t, 23.9f, 24.7f));
            human.reachTargetR = Vector3.Lerp(sh + to * 14f, Lap(2.6f), settle);
            human.reachWeightR = Smooth(point) * (1f - 0.25f * settle);
        }
        else human.reachWeightR = 0f;
    }

    Vector3 Lap(float side)
    {
        var tr = human.transform;
        return tr.position + tr.forward * 3f + Vector3.up * 14.5f + tr.right * side;
    }

    void CameraTick(float t)
    {
        int i = 0;
        while (i < Shots.Length - 1 && t >= Shots[i].t1) i++;
        var s = Shots[i];
        float u = Mathf.Clamp01((t - s.t0) / (s.t1 - s.t0));
        float e = Mathf.SmoothStep(0f, 1f, u) * 0.6f + u * 0.4f; // steady dolly, soft ends
        Vector3 pos = Vector3.Lerp(s.pos0, s.pos1, e);
        Vector3 look = Vector3.Lerp(s.look0, s.look1, e);
        Vector3 headNow = human.transform.position + Vector3.up * s.headY;
        if (i != shotIndex) { shotIndex = i; headSmooth = headNow; headVel = Vector3.zero; }
        else headSmooth = Vector3.SmoothDamp(headSmooth, headNow, ref headVel, 0.45f);
        look = Vector3.Lerp(look, headSmooth, s.track);
        var ct = cineCamera.transform;
        ct.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Vector3.up));
        cineCamera.fieldOfView = Mathf.Lerp(s.fov0, s.fov1, e);
    }

    // ---- Helpers ---------------------------------------------------------------------------------------
    static float Ramp(float t, float a, float b) => Mathf.Clamp01((t - a) / (b - a));
    static float Smooth(float x) => x * x * (3f - 2f * x);

    static float PathLength(Vector3[] p)
    {
        float l = 0f;
        for (int i = 1; i < p.Length; i++) l += Vector3.Distance(p[i - 1], p[i]);
        return l;
    }

    static Vector3 PathPoint(Vector3[] p, float s, out Vector3 heading)
    {
        heading = p.Length > 1 ? p[1] - p[0] : Vector3.forward;
        for (int i = 1; i < p.Length; i++)
        {
            float d = Vector3.Distance(p[i - 1], p[i]);
            if (s <= d || i == p.Length - 1)
            {
                heading = p[i] - p[i - 1];
                // Round the corners: blend toward the next segment's direction near its start.
                if (i < p.Length - 1 && d - s < 5f) heading = Vector3.Lerp(heading.normalized, (p[i + 1] - p[i]).normalized, 1f - (d - s) / 5f);
                return Vector3.Lerp(p[i - 1], p[i], d > 0f ? Mathf.Clamp01(s / d) : 1f);
            }
            s -= d;
        }
        return p[p.Length - 1];
    }

    void OnGUI()
    {
        if (!Playing && fade <= 0f) return;
        if (!black) return;
        if (Playing)
        {
            float bar = Screen.height * 0.11f;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, bar), black);
            GUI.DrawTexture(new Rect(0, Screen.height - bar, Screen.width, bar), black);
        }
        if (fade > 0f)
        {
            var old = GUI.color;
            GUI.color = new Color(0, 0, 0, fade);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), black);
            GUI.color = old;
        }
    }

    void OnDisable()
    {
        if (Playing) { Playing = false; TraversalInput.Override = null; }
    }

    /// Tiny synthesized sound effects (no audio assets to import).
    static class Synth
    {
        const int Rate = 22050;
        static AudioClip Make(string name, float len, Func<float, System.Random, float> f)
        {
            var d = new float[(int)(Rate * len)];
            var r = new System.Random(name.GetHashCode());
            for (int i = 0; i < d.Length; i++) d[i] = f((float)i / Rate, r);
            var c = AudioClip.Create(name, d.Length, 1, Rate, false); c.SetData(d, 0); return c;
        }
        public static AudioClip Thud(float len, float freq)
        {
            float lp = 0f;
            return Make("Thud" + freq, len, (t, r) =>
            {
                lp = 0.9f * lp + 0.1f * ((float)r.NextDouble() * 2f - 1f);
                return (Mathf.Sin(t * 2f * Mathf.PI * freq * (1f - t)) * 0.8f + lp * 2f) * Mathf.Exp(-t * 14f);
            });
        }
        public static AudioClip Creak()
        {
            return Make("Creak", 1.3f, (t, r) =>
            {
                float f = 180f + 90f * Mathf.Sin(t * 3.2f) + 40f * Mathf.Sin(t * 17f);
                float saw = Mathf.Repeat(t * f, 1f) * 2f - 1f;
                float env = Mathf.Min(1f, t / 0.08f) * Mathf.Clamp01((1.3f - t) / 0.3f);
                return saw * 0.12f * env * (0.6f + 0.4f * (float)r.NextDouble());
            });
        }
        public static AudioClip Hum()
        {
            return Make("Fridge hum", 2f, (t, r) => Mathf.Sin(t * 2f * Mathf.PI * 60f) * 0.25f + Mathf.Sin(t * 2f * Mathf.PI * 120f) * 0.12f + ((float)r.NextDouble() - 0.5f) * 0.03f);
        }
    }
}
