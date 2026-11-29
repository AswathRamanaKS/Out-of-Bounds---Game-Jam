using System.Collections;
using UnityEngine;

/// Level flow for the demo:
///   1. Garden: get in through the broken kitchen window (checkpoint, respawn moves to the kitchen).
///   2. Roam the house while the evening falls (day -> sunset -> night over `roamSeconds`).
///   3. Night: go to the front entrance -> the human intro plays (HumanIntroCinematic).
///   4. The TV glow draws insects in through the living-room window: build webs there and wrap `fliesToCatch` of them.
/// Getting caught respawns at the last checkpoint.
[DefaultExecutionOrder(-400)]   // after TraversalLab (-500), before the WebBuilder: the web spot takes the B press first
public class UORGame : MonoBehaviour
{
    public static UORGame Instance { get; private set; }

    public TraversalLab lab;
    public SpiderTraversal spider;
    [Tooltip("TraversalLab.startPoint points here; moved to the kitchen when the window is reached.")]
    public Transform respawn;
    public Transform windowGoal;
    public float goalRadius = 2.5f;
    [Tooltip("World-space box covering the whole broken window opening (inside face). Walking, zipping or swinging through it counts.")]
    public Bounds windowZone;
    public Transform kitchenSpawn;

    [Header("Evening falls while you explore")]
    public float roamSeconds = 100f;
    public Light sun;
    public UORNight night;
    public Camera viewCamera;

    [Header("House: entrance -> human intro -> web by the window")]
    public Transform entranceGoal;
    public float entranceRadius = 9f;
    public HumanIntroCinematic intro;
    public Transform webGoal;

    [Header("Web mission")]
    public FlySpawner nightFlies;
    public WebHarvester harvester;
    public int fliesToCatch = 2;
    public float insectScale = 10f;   // moths must read in the dark at spider scale
    public WebBuilder builder;
    [Tooltip("Three points across the living-room window: pressing B near them spins a net there.")]
    public Transform[] webSpot = new Transform[3];
    public float webSpotRadius = 30f;
    public Transform mothEntry;        // just outside the window: moths appear here
    public float mothInterval = 2.5f;
    public int mothsAtOnce = 2;
    public Material mothGlow;

    [Header("Ending: shadow, chase, shelter, realization")]
    public UORChase chase;

    public bool ReachedWindow { get; private set; }
    public bool NightFallen { get; private set; }
    public bool ReachedEntrance { get; private set; }
    public bool WebObjective { get; private set; }
    public bool Complete { get; private set; }
    public int Catches { get; private set; }
    public int Wrapped { get; private set; }
    public bool Respawning { get; private set; }

    string message;
    float messageUntil, startTime, finishTime = -1f, caughtLock, roamStart = -1f, completeTime;
    Vector3 lastSpider, lastSafe;
    float safeTimer, mothTimer;
    public float mothLife = 20f;      // seconds a free moth hangs around before leaving
    readonly System.Collections.Generic.Dictionary<FlyAgent, float> mothBorn = new System.Collections.Generic.Dictionary<FlyAgent, float>();
    bool spotNetMade;
    GUIStyle big, small;

    // daylight captured at start, blended toward the night look while roaming
    Color dSun, dSky, dEq, dGround, dFog, dBg; float dSunI; Quaternion dSunRot;

    void Awake() { Instance = this; }

    void Start()
    {
        startTime = Time.time;
        Show("Find a way into the house.\nThe kitchen window is broken...", 6f);
        if (intro) intro.Finished += OnIntroFinished;
        if (harvester) harvester.Harvested += OnHarvested;
        if (nightFlies)
        {
            nightFlies.enabled = false;   // moths are released by Moths(), at the window
        }
        if (sun) { dSun = sun.color; dSunI = sun.intensity; dSunRot = sun.transform.rotation; }
        dSky = RenderSettings.ambientSkyColor; dEq = RenderSettings.ambientEquatorColor; dGround = RenderSettings.ambientGroundColor;
        dFog = RenderSettings.fogColor; dBg = viewCamera ? viewCamera.backgroundColor : dFog;
        lastSpider = lastSafe = SpiderPos;
    }

    public Vector3 SpiderPos => spider ? spider.transform.position : new Vector3(0f, -9999f, 0f);
    public bool CanBeCaught => spider && !Respawning && Time.time > caughtLock && !TraversalLab.Paused && !HumanIntroCinematic.Playing;

    void Update()
    {
        Vector3 p = SpiderPos;
        if (!ReachedWindow && spider && (InWindow(lastSpider, p) || (windowGoal && Vector3.Distance(p, windowGoal.position) < goalRadius)))
            ReachWindow();
        lastSpider = p;

        if (ReachedWindow && !NightFallen) Evening();

        if (NightFallen && !ReachedEntrance && entranceGoal && spider && Vector3.Distance(p, entranceGoal.position) < entranceRadius)
            ReachEntrance();

        if (WebObjective) { WebSpot(); Moths(); }
        SafetyNet();
    }

    // ---- never lose the spider under a floor: back to the last place it stood
    void SafetyNet()
    {
        if (!spider || Respawning || HumanIntroCinematic.Playing) return;
        if (spider.State == TraversalState.Surface && spider.Up.y > 0.6f)
        {
            safeTimer += Time.deltaTime;
            if (safeTimer > 0.4f) { safeTimer = 0f; lastSafe = spider.transform.position; }
        }
        if (spider.transform.position.y < -6f)
        {
            spider.ResetTo(lastSafe + Vector3.up * 0.5f, spider.transform.rotation);
            if (spider.view) spider.view.Snap();
            lastSpider = SpiderPos;
            Show("Oops, slipped through. Back you go.", 1.5f);
        }
    }

    Vector3 WebSpotCentre => webSpot[0] && webSpot[1] && webSpot[2] ? (webSpot[0].position + webSpot[1].position + webSpot[2].position) / 3f : (webGoal ? webGoal.position : Vector3.zero);

    // ---- guided net: B near the window spot spins the net across the window
    void WebSpot()
    {
        if (!builder || !webSpot[0] || !webSpot[1] || !webSpot[2]) return;
        bool near = Vector3.Distance(SpiderPos, WebSpotCentre) < webSpotRadius;
        if (near && TraversalLab.Raw.buildPressed)
        {
            var raw = TraversalLab.Raw; raw.buildPressed = false; TraversalLab.Raw = raw;   // not a build-mode toggle
            var net = builder.BuildNetNow(new[] { webSpot[0].position, webSpot[1].position, webSpot[2].position }, webSpot);
            if (net)
            {
                net.Trap.capacity = 6; net.Trap.escapeTime = 0f;
                spotNetMade = true;
                mothTimer = mothInterval;   // first moth comes right away
                Show("Web spun across the window! Moths are coming in toward the TV.\nWait for one to hit the web, then hold F next to it to wrap it.", 6f);
            }
        }
    }

    // ---- moths come in through the window toward the TV
    void Moths()
    {
        if (!nightFlies || Complete || !spotNetMade) return;   // no moths until the web is up
        // A moth that has flown around too long without hitting the web leaves, so new ones keep coming.
        int free = 0;
        foreach (var fly in nightFlies.Pool)
        {
            if (!fly || !fly.gameObject.activeSelf) continue;
            if (fly.State == FlyState.Trapped) continue;
            if (mothBorn.TryGetValue(fly, out float born) && Time.time - born > mothLife) { fly.Despawn(); continue; }
            free++;
        }
        mothTimer += Time.deltaTime;
        if (mothTimer < mothInterval || free >= mothsAtOnce) return;
        mothTimer = 0f;
        foreach (var fly in nightFlies.Pool)
        {
            if (!fly || fly.gameObject.activeSelf) continue;
            Vector3 at = mothEntry ? mothEntry.position + Random.insideUnitSphere * 6f : nightFlies.volume.RandomPoint();
            if (fly.Spawn(at, nightFlies.volume))
            {
                mothBorn[fly] = Time.time;
                fly.transform.localScale = Vector3.one * insectScale;
                if (mothGlow) foreach (var r in fly.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mothGlow;
            }
            break;
        }
    }

    bool InWindow(Vector3 from, Vector3 to)
    {
        if (windowZone.size == Vector3.zero) return false;
        if (windowZone.Contains(to)) return true;
        Vector3 d = to - from;
        float len = d.magnitude;
        if (len < 1e-4f || len > 40f) return false;   // a reset teleport is not a pass
        return windowZone.IntersectRay(new Ray(from, d / len), out float hit) && hit <= len;
    }

    void ReachWindow()
    {
        ReachedWindow = true;
        finishTime = Time.time - startTime;
        roamStart = Time.time;
        if (kitchenSpawn && respawn) respawn.SetPositionAndRotation(kitchenSpawn.position, kitchenSpawn.rotation);
        Show("CHECKPOINT\nYou slipped into the kitchen!\nExplore the house...", 7f);
    }

    // ---- evening: day -> sunset -> night over roamSeconds, then the night state (UORNight) takes over
    void Evening()
    {
        float k = Mathf.Clamp01((Time.time - roamStart) / Mathf.Max(roamSeconds, 1f));
        Color sunset = new Color(1f, 0.52f, 0.28f);
        Color nightMoon = night ? night.moonColor : new Color(0.5f, 0.6f, 1f);
        float nightI = night ? night.moonIntensity : 0.3f;
        float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / 0.55f));          // day -> sunset
        float b = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((k - 0.55f) / 0.45f)); // sunset -> night
        if (sun)
        {
            sun.color = Color.Lerp(Color.Lerp(dSun, sunset, a), nightMoon, b);
            sun.intensity = Mathf.Lerp(Mathf.Lerp(dSunI, dSunI * 0.75f, a), nightI, b);
            Vector3 dir = dSunRot * Vector3.forward;
            Vector3 flat = new Vector3(dir.x, 0f, dir.z).normalized;
            Quaternion low = Quaternion.LookRotation((flat * 0.95f + Vector3.down * 0.3f).normalized);
            sun.transform.rotation = Quaternion.Slerp(dSunRot, low, a);   // long sunset shadows
        }
        Color nSky = night ? night.sky : new Color(0.08f, 0.1f, 0.19f), nEq = night ? night.equator : new Color(0.05f, 0.06f, 0.11f), nGr = night ? night.ground : new Color(0.03f, 0.03f, 0.05f);
        Color nFog = night ? night.fog : new Color(0.035f, 0.047f, 0.085f), nBg = night ? night.background : nFog;
        Color sSky = new Color(0.78f, 0.55f, 0.48f), sEq = new Color(0.62f, 0.45f, 0.38f), sFog = new Color(0.86f, 0.58f, 0.45f);
        RenderSettings.ambientSkyColor = Color.Lerp(Color.Lerp(dSky, sSky, a), nSky, b);
        RenderSettings.ambientEquatorColor = Color.Lerp(Color.Lerp(dEq, sEq, a), nEq, b);
        RenderSettings.ambientGroundColor = Color.Lerp(dGround, nGr, b);
        RenderSettings.fogColor = Color.Lerp(Color.Lerp(dFog, sFog, a), nFog, b);
        if (viewCamera) viewCamera.backgroundColor = Color.Lerp(Color.Lerp(dBg, sFog, a), nBg, b);
        if (k >= 1f) Nightfall();
    }

    void Nightfall()
    {
        NightFallen = true;
        if (night) night.SetNight();
        Show("Night has fallen.\nSomeone is coming home... go to the front door.", 7f);
    }

    void ReachEntrance()
    {
        ReachedEntrance = true;
        if (intro && !HumanIntroCinematic.HasPlayed) intro.Play();
        else OnIntroFinished();
    }

    void OnIntroFinished()
    {
        WebObjective = true;
        if (chase) chase.SilhouetteNow();   // he is the unknown dark shape again until the chase
        caughtLock = Time.time + 2f;
        mothTimer = mothInterval;   // the first moth comes right away
        Show("Night insects will come in through the living-room window, drawn to the TV.\nGo to the glowing web spot and press B to spin a web first.", 8f);
    }

    void OnHarvested(FlyAgent fly)
    {
        if (!WebObjective || Complete) return;
        Wrapped++;
        if (Wrapped >= fliesToCatch)
        {
            Complete = true;
            completeTime = Time.time - startTime;
            if (chase) chase.Begin();
            else Show("DEMO COMPLETE\nA full belly on a stormy night. Thanks for playing!", 12f);
        }
        else Show($"Wrapped {Wrapped}/{fliesToCatch}", 2f);
    }

    public void Caught(string by)
    {
        if (!CanBeCaught) return;
        Catches++;
        StartCoroutine(Respawn(by));
    }

    IEnumerator Respawn(string by)
    {
        Respawning = true;
        Show($"Caught by the {by}!", 2.2f);
        yield return new WaitForSeconds(1.0f);
        if (lab) lab.ResetSpider();
        lastSpider = SpiderPos;
        foreach (var c in FindObjectsByType<UORCreature>(FindObjectsSortMode.None)) c.ResetCreature();
        caughtLock = Time.time + 2.0f;
        Respawning = false;
    }

    public void Show(string text, float seconds) { message = text; messageUntil = Time.time + seconds; }

    void OnGUI()
    {
        if (HumanIntroCinematic.Playing || UORChase.Scripted) return;
        if (big == null)
        {
            big = new GUIStyle(GUI.skin.label) { fontSize = 30, alignment = TextAnchor.MiddleCenter, richText = true, fontStyle = FontStyle.Bold };
            small = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.UpperCenter, richText = true };
        }
        float w = Screen.width;
        string goal;
        if (Complete) goal = $"<b>Demo complete</b>  ·  {completeTime / 60f:0}:{completeTime % 60f:00}  ·  caught {Catches}x";
        else if (WebObjective) goal = $"<b>Goal:</b> web the living-room window, wrap insects drawn to the TV  ·  {Wrapped}/{fliesToCatch}  ·  caught {Catches}x";
        else if (NightFallen) goal = $"<b>Goal:</b> go to the front door (down the hall)  ·  caught {Catches}x";
        else if (ReachedWindow) goal = $"<b>Inside</b>  ·  garden in {finishTime:0}s  ·  explore the house while the evening falls  ·  caught {Catches}x";
        else goal = $"<b>Goal:</b> get in through the broken kitchen window  ·  caught {Catches}x";
        bool ending = chase && chase.State != UORChase.Phase.Idle;
        if (!ending) Shadowed(new Rect(0, Screen.height - 36, w, 30), goal, small);
        // where to go: a marker on screen (or at the edge, pointing the way)
        if (ending) { }
        else if (WebObjective && !Complete) Waypoint(spotNetMade ? WebSpotCentre : WebSpotCentre, spotNetMade ? "web" : "web spot (B)");
        else if (NightFallen && !ReachedEntrance && entranceGoal) Waypoint(entranceGoal.position + Vector3.up * 6f, "front door");
        if (Time.time < messageUntil && !string.IsNullOrEmpty(message))
            Shadowed(new Rect(0, Screen.height * 0.32f, w, 130), message, big);
    }

    public void Waypoint(Vector3 world, string label)
    {
        var cam = viewCamera ? viewCamera : Camera.main;
        if (!cam || !cam.enabled) return;
        Vector3 sp = cam.WorldToScreenPoint(world);
        bool behind = sp.z < 0f;
        if (behind) { sp.x = Screen.width - sp.x; sp.y = Screen.height - sp.y; }
        float m = 40f;
        bool off = behind || sp.x < m || sp.x > Screen.width - m || sp.y < m || sp.y > Screen.height - m;
        float x = Mathf.Clamp(sp.x, m, Screen.width - m), y = Mathf.Clamp(Screen.height - sp.y, m, Screen.height - m);
        if (behind) y = Screen.height - m;
        float dist = HasSpiderPos() ? Vector3.Distance(SpiderPos, world) / 20f : 0f;   // in house metres
        var old = GUI.color;
        GUI.color = new Color(1f, 0.82f, 0.4f, 0.95f);
        GUI.DrawTexture(new Rect(x - 7f, y - 7f, 14f, 14f), Texture2D.whiteTexture);
        GUI.color = old;
        Shadowed(new Rect(x - 120f, y + 10f, 240f, 40f), $"{label}{(off ? " (this way)" : "")}  {dist:0.0} m", small);
    }

    bool HasSpiderPos() => spider;

    static void Shadowed(Rect r, string text, GUIStyle style)
    {
        var old = style.normal.textColor;
        style.normal.textColor = new Color(0, 0, 0, 0.7f);
        GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, style);
        style.normal.textColor = new Color(1f, 0.96f, 0.86f);
        GUI.Label(r, text, style);
        style.normal.textColor = old;
    }
}
