using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

/// Scripted acceptance run for the traversal lab. Drives the spider through TraversalInput.Override,
/// samples its state, checks each behaviour and saves frame sequences as motion evidence.
/// Output: Logs/Traversal-tests.txt, Logs/TraversalTrace/*.txt, Logs/TraversalShots/<scenario>/*.jpg
public static class TraversalLabTests
{
    const string RunKey = "TraversalLab.RunTests";
    const string OnlyKey = "TraversalLab.Only";
    static string Results => Path.GetFullPath("Logs/Traversal-tests.txt");
    static string TraceDir => Path.GetFullPath("Logs/TraversalTrace");
    static string ShotDir => Path.GetFullPath("Logs/TraversalShots");

    static SpiderTraversal spider;
    static SurfaceGait gait;
    static TraversalCamera view;
    static TraversalLab lab;
    static StringBuilder trace;
    static int passed, failed;
    static string scenario, shotFolder;
    static int shotIndex;
    static float nextShot, shotInterval = 0.1f;
    // Per-scenario quality metrics, sampled every frame.
    static int frames, wellFramed, penetrations, ropeClips, contactFrames;
    static float worstContact, worstFraming;
    static Transform[] bodyPoints;
    static int[] offscreen = new int[11], hidden = new int[11];
    static string[] hiddenBy = new string[11];
    // Comfort metrics: how close the camera gets, how much of the screen the body fills, how fast the
    // view turns or rolls on its own (frames without mouse input), and how hard a rappel line catches.
    static float closestCamera, mostFill, fastestAutoTurn, fastestRoll, rappelTopSpeed, rappelTopAccel;
    static Quaternion lastCamRotation; static bool cameraTracked;
    static Vector3 lastVelocity, lastSpiderPosition; static bool lastWasRappel;
    static float wallStart; static int frameStart;

    [MenuItem("Traversal Lab/2  Run acceptance tests")]
    static void RunAll() => Start("");

    public static void Start(string only)
    {
        if (EditorApplication.isPlaying) { Debug.LogError("[Traversal] Stop Play mode first."); return; }
        SessionState.SetBool(RunKey, true);
        SessionState.SetString(OnlyKey, only ?? "");
        Directory.CreateDirectory(TraceDir);
        File.WriteAllText(Results, $"Traversal acceptance run {DateTime.Now:yyyy-MM-dd HH:mm:ss}{(string.IsNullOrEmpty(only) ? "" : "  (only: " + only + ")")}\n");
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    static void Hook() => EditorApplication.playModeStateChanged += async change =>
    {
        if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(RunKey, false)) return;
        SessionState.SetBool(RunKey, false);
        string only = SessionState.GetString(OnlyKey, "");
        passed = failed = 0;
        Time.captureDeltaTime = 1f / 60f; // every frame is exactly 1/60 s of game time: motion reviewed as at 60 fps
        try
        {
            await Task.Delay(500);
            spider = UnityEngine.Object.FindFirstObjectByType<SpiderTraversal>();
            gait = UnityEngine.Object.FindFirstObjectByType<SurfaceGait>();
            view = UnityEngine.Object.FindFirstObjectByType<TraversalCamera>();
            lab = UnityEngine.Object.FindFirstObjectByType<TraversalLab>();
            var points = new List<Transform> { spider.visualBody, spider.aim.spinneret };
            foreach (var t in spider.GetComponentsInChildren<Transform>()) if (t.name == "Head_blade_49") points.Add(t);
            foreach (var leg in gait.legs) points.Add(leg.ik.joints[3]);
            bodyPoints = points.ToArray();
            foreach (var (name, run) in Scenarios())
            {
                if (only.Length > 0 && Array.IndexOf(only.Split(','), name) < 0) continue;
                await RunScenario(name, run);
            }
            Log($"\nSUMMARY: {passed} passed, {failed} failed");
        }
        catch (Exception e) { Log("RUN ABORTED: " + e); }
        finally
        {
            TraversalInput.Override = null;
            Time.timeScale = 1f;
            Time.captureDeltaTime = 0f;
            EditorApplication.isPlaying = false;
        }
    };

    static IEnumerable<(string, Func<Task>)> Scenarios()
    {
        yield return ("start_stop", StartStop);
        yield return ("reversal", Reversal);
        yield return ("stationary_turn", StationaryTurn);
        yield return ("flick_turn", FlickTurn);
        yield return ("moving_flick", MovingFlick);
        yield return ("moving_turn", MovingTurn);
        yield return ("sprint_crawl", SprintCrawl);
        yield return ("floor_wall_ceiling", FloorWallCeiling);
        yield return ("outer_corner", OuterCorner);
        yield return ("slope", Slope);
        yield return ("curve", Curve);
        yield return ("gap_zip", GapZip);
        yield return ("gap_swing", GapSwing);
        yield return ("miss_release_reattach", MissReleaseReattach);
        yield return ("rappel", Rappel);
        yield return ("ledge_rappel", LedgeRappel);
        yield return ("ceiling_drop", CeilingDrop);
        yield return ("jump_to_wall", JumpToWall);
        yield return ("camera_obstacles", CameraObstacles);
        yield return ("pause_resume", PauseResume);
        yield return ("reset", ResetTest);
    }

    static async Task RunScenario(string name, Func<Task> run)
    {
        scenario = name;
        trace = new StringBuilder("t\tstate\tmode\tpos\tup\tspeed\theadingErr\tturnRate\tmaxLift\tsteps\tairborne\tcontactErr\tframing\tcamDist\twraps\tlineLen\tclip\tvelocity\tcamToBody\n");
        shotFolder = null;
        frames = wellFramed = penetrations = ropeClips = contactFrames = 0;
        worstContact = 0f; worstFraming = 1f;
        offscreen = new int[11]; hidden = new int[11]; hiddenBy = new string[11];
        closestCamera = float.MaxValue; mostFill = fastestAutoTurn = fastestRoll = rappelTopSpeed = rappelTopAccel = 0f;
        cameraTracked = lastWasRappel = false;
        wallStart = Time.realtimeSinceStartup; frameStart = Time.frameCount;
        Log($"\n== {name}");
        try { await run(); }
        catch (Exception e) { Fail("exception: " + e.Message); }
        Note($"metrics: contact gap worst {worstContact:0.000} m (planted feet, end of frame) · body framed (>=70% of 11 points visible) " +
             $"{(frames > 0 ? 100f * wellFramed / frames : 0f):0}% of {frames} frames, worst {worstFraming * 100f:0}% · penetrations {penetrations} · line clipping {ropeClips}");
        var missed = new StringBuilder();
        for (int i = 0; i < 11; i++)
            if (offscreen[i] + hidden[i] > 0)
                missed.Append($" {bodyPoints[i].name}: off {offscreen[i]}, hidden {hidden[i]} ({hiddenBy[i]});");
        if (missed.Length > 0) Note("unseen points:" + missed);
        Note($"comfort: closest camera {closestCamera:0.00} m · body spans at most {mostFill * 100f:0}% of the screen · " +
             $"view turns on its own at most {fastestAutoTurn:0}°/s · horizon roll at most {fastestRoll:0}°/s" +
             (rappelTopSpeed > 0f ? $" · rappel top speed {rappelTopSpeed:0.0} m/s, top acceleration {rappelTopAccel:0} m/s²" : ""));
        float wall = Time.realtimeSinceStartup - wallStart;
        int count = Time.frameCount - frameStart;
        Note($"timing: {count} frames of fixed 1/60 s game time in {wall:0.0} s wall clock = {count / Mathf.Max(wall, 1e-3f):0} fps actual in the Editor");
        TraversalInput.Override = null;
        File.WriteAllText(Path.Combine(TraceDir, name + ".txt"), trace.ToString());
    }

    // ------------------------------------------------------------------ scenarios

    static async Task StartStop()
    {
        Place(new Vector3(0, 0, -6), Vector3.up, Vector3.forward);
        await Idle(0.6f);
        float t90 = await TimeUntil(new TraversalInput { move = Vector2.up }, () => spider.Velocity.magnitude >= 0.9f * spider.walkSpeed, 2f);
        Check(t90 >= 0 && t90 < 0.25f, $"reaches 90% walk speed quickly (t90 = {t90:0.00}s)");
        float worstContact = await HoldTracking(new TraversalInput { move = Vector2.up }, 1.2f, () => gait.ContactError);
        Check(worstContact < 0.2f, $"planted feet stay under the leg tips while walking (worst gap {worstContact:0.000})");
        Vector3 at = spider.transform.position;
        float tStop = await TimeUntil(default, () => spider.Velocity.magnitude < 0.05f, 2f);
        float slide = Vector3.Distance(at, spider.transform.position);
        Check(tStop >= 0 && tStop < 0.2f, $"stops quickly (t = {tStop:0.00}s)");
        Check(slide < 0.25f, $"short stopping distance, no skating ({slide:0.00} m)");
        int steps = gait.StepsTaken;
        await Idle(1.2f);
        Check(gait.Airborne == 0, "all feet planted after settling");
        Note($"settle steps after stop: {gait.StepsTaken - steps}");
    }

    static async Task Reversal()
    {
        Place(new Vector3(0, 0, -6), Vector3.up, Vector3.forward);
        await Hold(new TraversalInput { move = Vector2.up }, 1f);
        Vector3 fwd = spider.Heading;
        float t = await TimeUntil(new TraversalInput { move = Vector2.down }, () => Vector3.Dot(spider.Velocity, fwd) < -0.9f * spider.walkSpeed, 2f);
        Check(t >= 0 && t < 0.3f, $"full reversal W->S (t = {t:0.00}s)");
        float tA = await TimeUntil(new TraversalInput { move = Vector2.left }, () => Vector3.Dot(spider.Velocity, -Vector3.Cross(spider.Up, fwd)) > 0.9f * spider.walkSpeed, 2f);
        Check(tA >= 0 && tA < 0.35f, $"strafe change S->A (t = {tA:0.00}s)");
        await Hold(default, 0.5f);
    }

    static async Task StationaryTurn()
    {
        Place(new Vector3(0, 0, -6), Vector3.up, Vector3.forward);
        await Idle(0.6f);
        StartShots();
        int steps = gait.StepsTaken;
        Vector3 start = spider.transform.position;
        await Turn(default, 180f, 0.5f);
        float t = await TimeUntil(default, () => Mathf.Abs(spider.HeadingError) < 5f, 1.5f);
        Check(t >= 0 && t < 0.35f, $"body finishes a 180° mouse turn soon after the mouse stops (t = {t:0.00}s)");
        Check(Vector3.Dot(spider.Heading, Vector3.back) > 0.98f, "faces the new direction");
        Check(gait.StepsTaken - steps >= 6, $"legs step through the turn ({gait.StepsTaken - steps} steps)");
        Check(Vector3.Distance(start, spider.transform.position) < 0.15f, "turns on the spot without drifting");
        await Idle(0.6f);
        StopShots();
    }

    static async Task MovingTurn()
    {
        Place(new Vector3(0, 0, -8), Vector3.up, Vector3.forward);
        await Hold(new TraversalInput { move = Vector2.up }, 0.8f);
        StartShots();
        float worst = 0f;
        await Turn(new TraversalInput { move = Vector2.up }, 90f, 0.6f, () => worst = Mathf.Max(worst, Mathf.Abs(spider.HeadingError)));
        await Hold(new TraversalInput { move = Vector2.up }, 0.6f);
        Check(Vector3.Dot(spider.Heading, Vector3.right) > 0.97f || Vector3.Dot(spider.Heading, Vector3.left) > 0.97f, "heading follows a 90° mouse turn while walking");
        Check(worst < 45f, $"body lag behind the mouse stays small (worst {worst:0}°)");
        Check(spider.Velocity.magnitude > 0.9f * spider.walkSpeed, "keeps walking speed through the turn");
        StopShots();
        await Hold(default, 0.4f);
    }

    static async Task SprintCrawl()
    {
        Place(new Vector3(-6, 0, -8), Vector3.up, Vector3.forward);
        await Hold(new TraversalInput { move = Vector2.up, sprint = true }, 1f);
        float sprint = spider.Velocity.magnitude;
        Check(Mathf.Abs(sprint - spider.sprintSpeed) < 0.2f, $"sprint speed {sprint:0.00}");
        await Hold(new TraversalInput { move = Vector2.up, crawl = true }, 1.2f);
        float crawl = spider.Velocity.magnitude;
        float height = Vector3.Dot(spider.transform.position - spider.SurfacePoint, spider.Up);
        Check(Mathf.Abs(crawl - spider.crawlSpeed) < 0.15f, $"crawl speed {crawl:0.00}");
        Check(height < spider.hoverHeight - 0.08f, $"crawl lowers the body (height {height:0.00})");
        await Hold(default, 0.4f);
    }

    static async Task FloorWallCeiling()
    {
        Place(new Vector3(0, 0, 7), Vector3.up, Vector3.forward);
        StartShots();
        bool fell = false;
        float tWall = await TimeUntil(new TraversalInput { move = Vector2.up }, () => Vector3.Dot(spider.Up, Vector3.back) > 0.95f, 6f, () => fell |= spider.State != TraversalState.Surface);
        Check(tWall >= 0, $"climbs from floor onto the wall (inner corner, t = {tWall:0.0}s)");
        float tCeil = await TimeUntil(new TraversalInput { move = Vector2.up }, () => Vector3.Dot(spider.Up, Vector3.down) > 0.95f, 8f, () => fell |= spider.State != TraversalState.Surface);
        Check(tCeil >= 0, $"continues from wall onto the ceiling (inner corner, t = {tCeil:0.0}s)");
        await Hold(new TraversalInput { move = Vector2.up }, 0.8f, () => fell |= spider.State != TraversalState.Surface);
        // And back: turn around on the ceiling and walk home.
        await Turn(default, 180f, 0.6f);
        float tBackWall = await TimeUntil(new TraversalInput { move = Vector2.up }, () => Vector3.Dot(spider.Up, Vector3.back) > 0.95f, 8f, () => fell |= spider.State != TraversalState.Surface);
        Check(tBackWall >= 0, $"walks back from the ceiling onto the wall (t = {tBackWall:0.0}s)");
        float tBackFloor = await TimeUntil(new TraversalInput { move = Vector2.up }, () => Vector3.Dot(spider.Up, Vector3.up) > 0.95f, 8f, () => fell |= spider.State != TraversalState.Surface);
        Check(tBackFloor >= 0, $"and down onto the floor (t = {tBackFloor:0.0}s)");
        Check(!fell, "never lets go during the whole loop");
        CheckContact(0.3f, "through inner corners");
        CheckFraming();
        await Hold(default, 0.4f);
        StopShots();
    }

    static async Task OuterCorner()
    {
        // Ledge block top is y = 4, x from -17 to -11. Walk off its -x edge, down its side, onto the floor.
        Place(new Vector3(-13, 4, 2), Vector3.up, Vector3.left);
        StartShots();
        bool fell = false;
        float tSide = await TimeUntil(new TraversalInput { move = Vector2.up }, () => Vector3.Dot(spider.Up, Vector3.left) > 0.95f, 6f, () => fell |= spider.State != TraversalState.Surface);
        Check(tSide >= 0, $"wraps over the outer edge onto the side face (t = {tSide:0.0}s)");
        float tFloor = await TimeUntil(new TraversalInput { move = Vector2.up }, () => Vector3.Dot(spider.Up, Vector3.up) > 0.95f && spider.transform.position.y < 1f, 8f, () => fell |= spider.State != TraversalState.Surface);
        Check(tFloor >= 0, $"walks down the side and onto the floor (t = {tFloor:0.0}s)");
        Check(!fell, "stays attached over the outer edge");
        CheckContact(0.3f, "over the outer edge");
        CheckFraming();
        CheckComfort();
        await Hold(default, 0.4f);
        StopShots();
    }

    static async Task Slope()
    {
        Place(new Vector3(13, 0, -10), Vector3.up, Vector3.forward);
        bool fell = false;
        Vector3 rampUp = Quaternion.Euler(-16f, 0f, 0f) * Vector3.up;
        float t = await TimeUntil(new TraversalInput { move = Vector2.up }, () => Vector3.Angle(spider.Up, rampUp) < 4f && spider.transform.position.y > 1f, 6f, () => fell |= spider.State != TraversalState.Surface);
        Check(t >= 0, $"follows the 16° ramp (t = {t:0.0}s)");
        await Hold(new TraversalInput { move = Vector2.up }, 1f, () => fell |= spider.State != TraversalState.Surface);
        Check(!fell, "stays attached on the slope and its top edge");
        await Hold(default, 0.4f);
    }

    static async Task Curve()
    {
        // Hump: half cylinder, axis along x at y = 0, z = 10, radius 2. Walk over it in +z.
        Place(new Vector3(13, 0, 5.5f), Vector3.up, Vector3.forward);
        StartShots();
        bool fell = false;
        float tTop = await TimeUntil(new TraversalInput { move = Vector2.up }, () => spider.transform.position.y > 2.2f, 6f, () => fell |= spider.State != TraversalState.Surface);
        Check(tTop >= 0, $"climbs onto the curved hump (t = {tTop:0.0}s)");
        float tOver = await TimeUntil(new TraversalInput { move = Vector2.up }, () => spider.transform.position.z > 12.3f && spider.transform.position.y < 0.6f, 8f, () => fell |= spider.State != TraversalState.Surface);
        Check(tOver >= 0, $"follows the curve over and down the far side (t = {tOver:0.0}s)");
        Check(!fell, "stays attached around the curve");
        await Hold(default, 0.4f);
        CheckFraming();
        CheckComfort();
        StopShots();
    }

    static async Task GapZip()
    {
        Place(new Vector3(0, 4, -15), Vector3.up, Vector3.back);
        await Idle(0.4f);
        StartShots();
        var beam = Nearest(new Vector3(0, 8.68f, -23.5f));
        await AimAt(beam.transform.position);
        Check(spider.aim.Current.valid && spider.aim.Current.anchor == beam, "aim snaps to the beam anchor");
        await Tap();
        float t = await TimeUntil(default, () => spider.State == TraversalState.Surface && spider.Up.y < -0.9f, 3f);
        Check(t >= 0, $"zips to the beam and clings under it (t = {t:0.00}s)");
        await Idle(1f); // let the view settle onto the new surface before aiming
        var platformB = Nearest(new Vector3(0, 4.02f, -30f));
        await AimAt(platformB.transform.position);
        Check(spider.aim.Current.anchor == platformB, "aim snaps to the platform B anchor");
        await Tap();
        float t2 = await TimeUntil(default, () => spider.State == TraversalState.Surface && spider.Up.y > 0.9f, 3f);
        Vector3 p = spider.transform.position;
        Check(t2 >= 0 && p.z < -26.5f && p.z > -33.5f && p.y > 3.9f, $"zips across and lands on platform B (pos {p:F1})");
        await Idle(1.2f);
        Check(gait.Airborne == 0, "feet replanted after the landing");
        CheckFraming();
        CheckComfort();
        StopShots();
    }

    static async Task GapSwing()
    {
        Place(new Vector3(0, 4, -19.4f), Vector3.up, Vector3.back); // at the edge of platform A
        await Idle(0.4f);
        StartShots();
        var beam = Nearest(new Vector3(0, 8.68f, -23.5f));
        await AimAt(beam.transform.position);
        TraversalInput.Override = new TraversalInput { firePressed = true, fireHeld = true };
        await Frames(1);
        float t = await TimeUntil(new TraversalInput { fireHeld = true, move = Vector2.up }, () => spider.Mode == SpiderTraversal.LineMode.Swing, 1f);
        Check(t >= 0, "holding fire starts a swing");
        // Swing, then let go past the bottom of the arc toward platform B.
        float tRelease = await TimeUntil(new TraversalInput { fireHeld = true, move = Vector2.up }, () => spider.transform.position.z < -24.5f && spider.Velocity.z < -1f, 4f);
        Note($"released at {spider.transform.position:F1} with velocity {spider.Velocity:F1}");
        float tLand = await TimeUntil(new TraversalInput { move = Vector2.up }, () => spider.State == TraversalState.Surface, 4f);
        Vector3 p = spider.transform.position;
        Check(tRelease >= 0 && tLand >= 0, $"swing, release and land (landed at {p:F1}, surface up {spider.Up:F1})");
        bool directlyOnTop = p.z < -26.5f && p.y > 3.9f && spider.Up.y > 0.9f;
        await Hold(new TraversalInput { move = Vector2.up }, 1.5f);
        p = spider.transform.position;
        Check(p.z < -26.5f && p.y > 3.9f && spider.Up.y > 0.9f, $"the swing carries it onto platform B ({(directlyOnTop ? "landed on top" : "caught the face, climbed over the lip")})");
        CheckFraming(0.9f);
        Check(ropeClips == 0 && penetrations == 0, $"no line clipping or body penetration ({ropeClips}/{penetrations})");
        await Idle(0.6f);
        StopShots();
    }

    static async Task MissReleaseReattach()
    {
        Place(new Vector3(0, 4, -15), Vector3.up, Vector3.back);
        await Idle(0.4f);
        // Miss: nothing in range straight up and away from the course.
        view.AimAt(spider.transform.position + new Vector3(40, 15, 0)); // open space beside the course
        await Frames(2);
        float missBefore = spider.aim.LastMissTime;
        await Tap();
        await Frames(3);
        Check(spider.State == TraversalState.Surface && spider.aim.LastMissTime > missBefore, "a miss shows a strand and leaves the spider where it was");
        // Swing from the edge, release mid-air, then reattach to a second anchor before landing.
        Place(new Vector3(0, 4, -19.4f), Vector3.up, Vector3.back);
        await Idle(1f);
        var beam = Nearest(new Vector3(0, 8.68f, -23.5f));
        await AimAt(beam.transform.position);
        StartShots();
        TraversalInput.Override = new TraversalInput { firePressed = true, fireHeld = true };
        await Frames(1);
        await Hold(new TraversalInput { fireHeld = true }, 0.7f);
        await Hold(default, 0.2f);
        Check(spider.State == TraversalState.Air, "releasing the button lets go of the line");
        var second = Nearest(new Vector3(-3, 8.68f, -23.5f));
        await AimAt(second.transform.position, 0f); // quick re-aim while falling
        TraversalInput.Override = new TraversalInput { firePressed = true, fireHeld = true };
        await Frames(1);
        float t = await TimeUntil(new TraversalInput { fireHeld = true }, () => spider.Mode == SpiderTraversal.LineMode.Swing, 1f);
        Check(t >= 0 && Vector3.Distance(spider.LineAnchor, second.transform.position) < 0.5f, "reattaches to a second anchor in mid-air");
        await Hold(new TraversalInput { fireHeld = true }, 0.6f);
        float tLand = await TimeUntil(default, () => spider.State == TraversalState.Surface, 4f);
        Check(tLand >= 0, "lands after letting go");
        StopShots();
    }

    static async Task Rappel()
    {
        Place(new Vector3(0, 8, 6.5f), Vector3.down, Vector3.forward);
        await Idle(0.5f);
        StartShots();
        TraversalInput.Override = new TraversalInput { rappelPressed = true };
        await Frames(2);
        Check(spider.Mode == SpiderTraversal.LineMode.Rappel, "E drops from the ceiling on a line");
        await Hold(default, 0.6f);
        float l0 = spider.LineLength;
        await Hold(new TraversalInput { move = Vector2.down }, 1.2f);
        float l1 = spider.LineLength;
        Check(l1 > l0 + 3f, $"S lowers the spider ({l0:0.0} -> {l1:0.0} m)");
        await Hold(new TraversalInput { move = Vector2.up }, 0.5f);
        float l2 = spider.LineLength;
        Check(l2 < l1 - 1f, $"W climbs back up ({l1:0.0} -> {l2:0.0} m)");
        Check(spider.transform.position.y < 8f - l2 + 0.6f, "hangs at the line's length (no stretch)");
        TraversalInput.Override = new TraversalInput { rappelPressed = true };
        await Frames(1);
        float t = await TimeUntil(default, () => spider.State == TraversalState.Surface, 3f);
        Check(t >= 0 && spider.Up.y > 0.9f, "E lets go and it lands on the floor");
        Check(ropeClips == 0, "the line never passes through geometry");
        await Idle(0.5f);
        CheckRappelCatch();
        CheckFraming();
        CheckComfort();
        StopShots();
    }

    static async Task CameraObstacles()
    {
        // Pillar at (5, 3, -3), 1.2 wide. Stand just past it with the view looking back past the pillar.
        Place(new Vector3(5, 0, -1.6f), Vector3.up, Vector3.forward);
        await Idle(0.4f);
        StartShots();
        int inside = 0, hidden = 0, samples = 0;
        Action watch = () =>
        {
            samples++;
            if (Physics.CheckSphere(view.transform.position, 0.12f, ~(1 << 2), QueryTriggerInteraction.Ignore)) inside++;
            if (Physics.Linecast(view.transform.position, view.Pivot, ~(1 << 2), QueryTriggerInteraction.Ignore)) hidden++;
        };
        await Turn(default, 360f, 3f, watch);
        // Under the ceiling, right in the wall corner.
        Place(new Vector3(0, 8, 12.2f), Vector3.down, Vector3.back);
        await Idle(0.4f);
        await Turn(default, 360f, 3f, watch);
        Check(inside == 0, $"camera never inside geometry ({inside}/{samples} samples)");
        Check(hidden <= samples / 20, $"spider stays visible ({hidden}/{samples} samples blocked)");
        CheckFraming();
        CheckComfort();
        StopShots();
    }

    static async Task PauseResume()
    {
        Place(new Vector3(0, 0, -6), Vector3.up, Vector3.forward);
        TraversalInput.Override = new TraversalInput { move = Vector2.up };
        await Wait(0.5f);
        lab.Pause();
        Vector3 p = spider.transform.position;
        await Task.Delay(600);
        Check(Time.timeScale == 0f && Vector3.Distance(p, spider.transform.position) < 1e-4f, "pause freezes the spider");
        lab.Resume();
        await Wait(0.4f);
        Check(Time.timeScale == 1f && Vector3.Distance(p, spider.transform.position) > 0.3f, "resume continues where it left off");
        TraversalInput.Override = default(TraversalInput);
        await Hold(default, 0.3f);
    }

    static async Task ResetTest()
    {
        Place(new Vector3(0, 8, 6.5f), Vector3.down, Vector3.forward);
        await Idle(0.3f);
        lab.ResetSpider();
        await Frames(3);
        Check(Vector3.Distance(spider.transform.position, lab.startPoint.position) < 0.1f && spider.State == TraversalState.Surface && spider.Up.y > 0.99f,
            "R puts the spider back at the start, upright and planted");
    }

    static async Task FlickTurn()
    {
        Place(new Vector3(0, 0, -6), Vector3.up, Vector3.forward);
        await Idle(0.8f);
        worstContact = 0f;
        StartShots(1f / 60f);
        await Flick(default, 90f);
        CheckContact(0.2f, "through the flick");
        StopShots();
    }

    static async Task MovingFlick()
    {
        Place(new Vector3(0, 0, -10), Vector3.up, Vector3.forward);
        await Hold(new TraversalInput { move = Vector2.up }, 0.8f);
        worstContact = 0f;
        StartShots(1f / 60f);
        await Flick(new TraversalInput { move = Vector2.up }, 120f);
        Check(spider.Velocity.magnitude > 0.8f * spider.walkSpeed, $"keeps moving through a 120° flick ({spider.Velocity.magnitude:0.0} m/s)");
        CheckContact(0.25f, "through the moving flick");
        StopShots();
        await Hold(default, 0.4f);
    }

    /// One-frame mouse flick of 'degrees'; checks that feet lift before the body turns and that the
    /// body then follows at a bounded speed. Logs the first frames for review.
    static async Task Flick(TraversalInput input, float degrees)
    {
        Vector3 startHeading = spider.Heading;
        var flick = input;
        flick.look = new Vector2(degrees / view.sensitivity, 0f);
        TraversalInput.Override = flick;
        float start = Time.time, done = -1f, peakRate = 0f, yawAtFirstLift = -1f;
        var frameLog = new StringBuilder("      frame: body yaw / highest swing-foot lift");
        for (int f = 1; Time.time - start < 1f; f++)
        {
            await Frames(1);
            TraversalInput.Override = input;
            float yaw = Vector3.Angle(startHeading, spider.Heading);
            if (yawAtFirstLift < 0f && gait.MaxLift > 0.05f) yawAtFirstLift = yaw;
            peakRate = Mathf.Max(peakRate, Mathf.Abs(spider.TurnRate));
            if (done < 0f && yaw > degrees - 5f) done = Time.time - start;
            if (f <= 10) frameLog.Append($" | f{f}: {yaw:0.0}° / {gait.MaxLift:0.00} m");
        }
        Note(frameLog.ToString());
        Check(yawAtFirstLift >= 0f && yawAtFirstLift < 3f, $"feet lift into the flick before the body turns (body yaw when a foot first shows lift: {yawAtFirstLift:0.0}°)");
        Check(peakRate <= spider.maxTurnSpeed * 1.02f, $"body turn speed stays bounded (peak {peakRate:0}°/s, limit {spider.maxTurnSpeed:0})");
        Check(done >= 0f && done < 0.55f, $"body completes the {degrees:0}° flick promptly (t = {done:0.00}s)");
    }

    static async Task CeilingDrop()
    {
        // Let go of the ceiling (Space) and fall 8 m to the floor: the view must turn upright gently
        // and keep looking the same way.
        Place(new Vector3(0, 8, 8), Vector3.down, Vector3.back);
        await Idle(0.6f);
        StartShots();
        Vector3 lookBefore = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
        TraversalInput.Override = new TraversalInput { jumpPressed = true };
        await Frames(1);
        float t = await TimeUntil(default, () => spider.State == TraversalState.Surface && spider.Up.y > 0.9f, 3f);
        Check(t >= 0, $"drops off the ceiling and lands upright on the floor (t = {t:0.00}s)");
        await Idle(1.2f);
        Vector3 lookAfter = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
        float turned = Vector3.Angle(lookBefore, lookAfter);
        Check(turned < 30f, $"the view still faces the same way after the drop (turned {turned:0}°)");
        CheckFraming();
        CheckComfort();
        StopShots();
    }

    static async Task LedgeRappel()
    {
        // Ledge block: top y = 4, x from -17 to -11. Stand at the -x edge, facing out.
        Place(new Vector3(-16.4f, 4, 2), Vector3.up, Vector3.left);
        await Idle(0.6f);
        StartShots();
        TraversalInput.Override = new TraversalInput { rappelPressed = true };
        await Frames(1);
        Check(spider.Mode == SpiderTraversal.LineMode.Rappel, "E at a ledge edge drops onto a line");
        // Pay out about 2 m of line, then hang: well clear of the floor 4 m below.
        await Hold(new TraversalInput { move = Vector2.down }, 0.5f);
        await Idle(1.0f);
        int bends = spider.LineWraps.Count;
        Vector3 p = spider.transform.position;
        Check(bends >= 1, $"the line bends over the ledge edge ({bends} bend(s))");
        Check(p.y < 3.4f && p.x < -17.1f, $"hangs below the lip beside the block ({p:F1})");
        Check(ropeClips == 0, "the line never passes through the block");
        TraversalInput.Override = new TraversalInput { rappelPressed = true };
        await Frames(1);
        float t = await TimeUntil(default, () => spider.State == TraversalState.Surface, 3f);
        Check(t >= 0, "lets go and lands");
        Check(penetrations == 0, "the body never enters geometry");
        await Idle(0.5f);
        CheckRappelCatch();
        CheckFraming();
        CheckComfort();
        StopShots();
    }

    static async Task JumpToWall()
    {
        // Climb wall front face at z = 13.
        Place(new Vector3(0, 0, 10.8f), Vector3.up, Vector3.forward);
        await Idle(0.5f);
        StartShots();
        await Hold(new TraversalInput { move = Vector2.up }, 0.25f);
        TraversalInput.Override = new TraversalInput { jumpPressed = true, move = Vector2.up };
        await Frames(1);
        bool reached = false;
        float t = await TimeUntil(new TraversalInput { move = Vector2.up }, () => spider.State == TraversalState.Surface, 3f, () =>
        {
            if (spider.State == TraversalState.Air && spider.LandingAhead && spider.TimeToLanding < 0.12f)
            {
                float d = 0f;
                foreach (var leg in gait.legs) d += Mathf.Abs(Vector3.Dot(leg.target.position - spider.LandingPoint, spider.LandingNormal));
                if (d / gait.legs.Length < 0.35f) reached = true;
            }
        });
        Check(t >= 0 && spider.Up.z < -0.7f, $"jumps and clings to the wall (up {spider.Up:F2})");
        Check(spider.LastLandingMisalignment < 35f, $"turns to meet the wall before contact (off by {spider.LastLandingMisalignment:0}° at contact)");
        Check(reached, "legs reach out toward the wall before contact");
        await Idle(0.6f);
        Check(gait.Airborne == 0, "settles planted on the wall");
        StopShots();
    }

    // ------------------------------------------------------------------ helpers

    static void Place(Vector3 surfacePoint, Vector3 up, Vector3 facing)
    {
        TraversalInput.Override = default(TraversalInput);
        Vector3 forward = SpiderTraversal.OnPlane(facing, up, Vector3.forward);
        spider.ResetTo(surfacePoint + up * spider.hoverHeight, spider.Orientation(forward, up));
        gait.ResetFeet();
        view.Snap();
        cameraTracked = false;
    }

    static WebAnchor Nearest(Vector3 p)
    {
        WebAnchor best = null;
        foreach (var a in WebAnchor.All) if (!best || (a.transform.position - p).sqrMagnitude < (best.transform.position - p).sqrMagnitude) best = a;
        return best;
    }

    static async Task Tap()
    {
        TraversalInput.Override = new TraversalInput { firePressed = true, fireHeld = true, aimHeld = true };
        await Frames(1);
        TraversalInput.Override = new TraversalInput { aimHeld = true };
        await Frames(1);
    }

    /// Holds RMB (aim) and points the view at a world position, the way a player lines up a shot.
    static async Task AimAt(Vector3 point, float settle = 0.3f)
    {
        if (settle > 0f) await Hold(new TraversalInput { aimHeld = true }, settle);
        view.AimAt(point);
        cameraTracked = false; // AimAt stands in for a mouse movement
        TraversalInput.Override = new TraversalInput { aimHeld = true };
        await Frames(2);
    }

    static Task Idle(float seconds) => Hold(default, seconds);

    static async Task Hold(TraversalInput input, float seconds, Action each = null)
    {
        float end = Time.time + seconds;
        while (Time.time < end)
        {
            TraversalInput.Override = input;
            await Frames(1);
            each?.Invoke();
        }
    }

    static async Task<float> HoldTracking(TraversalInput input, float seconds, Func<float> value)
    {
        float worst = 0f;
        await Hold(input, seconds, () => worst = Mathf.Max(worst, value()));
        return worst;
    }

    /// Holds the input until the condition is true; returns the game time it took, or -1 on timeout.
    static async Task<float> TimeUntil(TraversalInput input, Func<bool> done, float timeout, Action each = null)
    {
        float start = Time.time;
        while (Time.time - start < timeout)
        {
            TraversalInput.Override = input;
            await Frames(1);
            each?.Invoke();
            if (done()) return Time.time - start;
        }
        return -1f;
    }

    /// Mouse turn: spreads 'degrees' of yaw over 'seconds', like a steady mouse sweep.
    static async Task Turn(TraversalInput input, float degrees, float seconds, Action each = null)
    {
        float start = Time.time, turned = 0f;
        while (turned < degrees - 0.01f)
        {
            float target = Mathf.Min(degrees, degrees * (Time.time - start + Time.deltaTime) / seconds);
            var frame = input;
            frame.look = new Vector2((target - turned) / view.sensitivity, 0f);
            turned = target;
            TraversalInput.Override = frame;
            await Frames(1);
            each?.Invoke();
        }
    }

    static async Task Wait(float seconds) { float end = Time.time + seconds; while (Time.time < end) await Frames(1); }

    static async Task Frames(int count)
    {
        int target = Time.frameCount + count;
        while (Time.frameCount < target) await Task.Delay(3);
        Sample();
    }

    static void Sample()
    {
        if (!spider || trace == null) return;
        var ci = CultureInfo.InvariantCulture;
        float framing = Framing();
        frames++;
        if (framing >= 0.7f) wellFramed++;
        worstFraming = Mathf.Min(worstFraming, framing);
        if (spider.State == TraversalState.Surface) worstContact = Mathf.Max(worstContact, gait.ContactError);
        if (Physics.CheckSphere(spider.transform.position, 0.12f, ~(1 << 2), QueryTriggerInteraction.Ignore)) penetrations++;
        bool clips = LineClips();
        if (clips) ropeClips++;
        SampleComfort();
        trace.AppendLine(string.Format(ci, "{0:0.000}\t{1}\t{2}\t{3:F2}\t{4:F2}\t{5:0.00}\t{6:0}\t{7:0}\t{8:0.000}\t{9}\t{10}\t{11:0.000}\t{12:0.00}\t{13:0.00}\t{14}\t{15:0.00}\t{16}\t{17:F3}\t{18:0.00}",
            Time.time, spider.State, spider.Mode, spider.transform.position, spider.Up, spider.Velocity.magnitude,
            spider.HeadingError, spider.TurnRate, gait.MaxLift, gait.StepsTaken, gait.Airborne, gait.ContactError, framing, view.CurrentDistance,
            spider.LineWraps.Count, spider.LineLength, clips ? 1 : 0, spider.Velocity,
            Vector3.Distance(view.transform.position, spider.transform.position + spider.Up * 0.2f)));
        if (shotFolder != null && Time.time >= nextShot) { nextShot = Time.time + shotInterval - 0.0001f; Shot(); }
    }

    /// Share of the body's 11 reference points (body, abdomen, head, 8 leg tips) that are on screen
    /// and not hidden behind geometry.
    static float Framing()
    {
        var cam = view.GetComponent<Camera>();
        int visible = 0;
        for (int i = 0; i < bodyPoints.Length; i++)
        {
            Vector3 point = bodyPoints[i].position;
            // A foot tip sits a few cm into the surface it grips; seen at a grazing angle the surface
            // itself would "hide" it. Test the claw 10 cm up the leg instead, which is what one sees.
            Transform shin = bodyPoints[i].parent;
            if (bodyPoints[i].name.StartsWith("EndPoint") && shin && (shin.position - point).sqrMagnitude > 0.01f)
                point += (shin.position - point).normalized * 0.1f;
            Vector3 v = cam.WorldToViewportPoint(point);
            if (v.z < 0.2f || v.x < 0.02f || v.x > 0.98f || v.y < 0.02f || v.y > 0.98f) { offscreen[i]++; continue; }
            // Stop just short of the point: foot tips sit on surfaces and would always "hit" them.
            Vector3 toCam = (cam.transform.position - point).normalized;
            if (Physics.Linecast(cam.transform.position, point + toCam * 0.12f, out RaycastHit hit, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                hidden[i]++;
                hiddenBy[i] = hit.collider.name + " " + Vector3.Distance(hit.point, point).ToString("0.00") + "m";
                continue;
            }
            visible++;
        }
        return visible / (float)bodyPoints.Length;
    }

    /// True if any straight piece of the web line passes through geometry.
    static bool LineClips()
    {
        if (!spider.LineVisible || spider.State != TraversalState.Line) return false;
        var points = new List<Vector3> { spider.transform.position };
        for (int i = spider.LineWraps.Count - 1; i >= 0; i--) points.Add(spider.LineWraps[i]);
        points.Add(spider.LineAnchor);
        for (int i = 0; i + 1 < points.Count; i++)
        {
            Vector3 a = points[i], b = points[i + 1], d = b - a;
            if (d.magnitude < 0.3f) continue;
            Vector3 n = d.normalized;
            if (Physics.Linecast(a + n * 0.15f, b - n * 0.15f, ~(1 << 2), QueryTriggerInteraction.Ignore)) return true;
        }
        return false;
    }

    static void CheckFraming(float share = 0.95f) =>
        Check(frames > 0 && wellFramed >= share * frames, $"body stays framed (>=70% of its points visible in {(frames > 0 ? 100f * wellFramed / frames : 0f):0}% of frames, worst {worstFraming * 100f:0}%)");

    static void SampleComfort()
    {
        var cam = view.GetComponent<Camera>();
        Vector3 body = spider.transform.position + spider.Up * 0.2f;
        closestCamera = Mathf.Min(closestCamera, Vector3.Distance(cam.transform.position, body));

        // Screen span of the body: bounding box of its reference points, clipped to the screen.
        float minX = 1f, maxX = 0f, minY = 1f, maxY = 0f;
        foreach (var t in bodyPoints)
        {
            Vector3 v = cam.WorldToViewportPoint(t.position);
            if (v.z <= 0f) continue;
            minX = Mathf.Min(minX, Mathf.Clamp01(v.x)); maxX = Mathf.Max(maxX, Mathf.Clamp01(v.x));
            minY = Mathf.Min(minY, Mathf.Clamp01(v.y)); maxY = Mathf.Max(maxY, Mathf.Clamp01(v.y));
        }
        if (maxX > minX) mostFill = Mathf.Max(mostFill, Mathf.Max(maxX - minX, maxY - minY));

        // Turning and rolling the camera does by itself (no mouse input this frame).
        var input = TraversalLab.Current; // what the game actually used this frame
        Quaternion rotation = cam.transform.rotation;
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        bool teleported = (spider.transform.position - lastSpiderPosition).sqrMagnitude > 1f;
        lastSpiderPosition = spider.transform.position;
        if (cameraTracked && !teleported && input.look.sqrMagnitude < 1e-6f)
        {
            fastestAutoTurn = Mathf.Max(fastestAutoTurn, Quaternion.Angle(lastCamRotation, rotation) / dt);
            Vector3 forward = rotation * Vector3.forward;
            Vector3 upBefore = Vector3.ProjectOnPlane(lastCamRotation * Vector3.up, forward);
            Vector3 upNow = Vector3.ProjectOnPlane(rotation * Vector3.up, forward);
            if (upBefore.sqrMagnitude > 1e-4f && upNow.sqrMagnitude > 1e-4f)
                fastestRoll = Mathf.Max(fastestRoll, Vector3.Angle(upBefore, upNow) / dt);
        }
        lastCamRotation = rotation; cameraTracked = true;

        bool rappel = spider.State == TraversalState.Line && spider.Mode == SpiderTraversal.LineMode.Rappel;
        if (rappel)
        {
            rappelTopSpeed = Mathf.Max(rappelTopSpeed, spider.Velocity.magnitude);
            if (lastWasRappel) rappelTopAccel = Mathf.Max(rappelTopAccel, (spider.Velocity - lastVelocity).magnitude / dt);
        }
        lastWasRappel = rappel; lastVelocity = spider.Velocity;
    }

    /// The view stays comfortable: never right on top of the body, the body never fills the screen,
    /// and the camera never whips or rolls on its own.
    static void CheckComfort()
    {
        Check(closestCamera >= 1.5f, $"camera keeps its distance (closest {closestCamera:0.00} m >= 1.5)");
        Check(mostFill <= 0.85f, $"body never fills the screen (widest {mostFill * 100f:0}% <= 85%)");
        Check(fastestAutoTurn <= 200f, $"view never whips round on its own (fastest {fastestAutoTurn:0}°/s <= 200)");
        Check(fastestRoll <= 150f, $"horizon never rolls abruptly (fastest {fastestRoll:0}°/s <= 150)");
    }

    static void CheckRappelCatch()
    {
        Check(rappelTopSpeed <= 5f, $"rappel descent stays controlled (top speed {rappelTopSpeed:0.0} m/s <= 5)");
        Check(rappelTopAccel <= 25f, $"the line never catches hard (top acceleration {rappelTopAccel:0} m/s² <= 25)");
    }

    static void CheckContact(float limit, string where) =>
        Check(worstContact < limit, $"planted feet reach their footholds {where} (worst end-of-frame gap {worstContact:0.000} m < {limit})");

    static void StartShots(float interval = 0.1f)
    {
        shotInterval = interval;
        shotFolder = Path.Combine(ShotDir, scenario);
        if (Directory.Exists(shotFolder)) Directory.Delete(shotFolder, true);
        Directory.CreateDirectory(shotFolder);
        shotIndex = 0;
        nextShot = 0f;
    }

    static void StopShots() => shotFolder = null;

    /// Renders the view camera at 640x360 straight to a JPG (no UI overlay).
    static void Shot()
    {
        var cam = view.GetComponent<Camera>();
        var rt = RenderTexture.GetTemporary(640, 360, 24);
        var previous = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = previous;
        var active = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(640, 360, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 640, 360), 0, 0);
        tex.Apply();
        RenderTexture.active = active;
        RenderTexture.ReleaseTemporary(rt);
        File.WriteAllBytes(Path.Combine(shotFolder, $"{shotIndex++:000}.jpg"), tex.EncodeToJPG(80));
        UnityEngine.Object.DestroyImmediate(tex);
    }

    static void Check(bool ok, string what)
    {
        if (ok) passed++; else failed++;
        Log((ok ? "PASS  " : "FAIL  ") + what);
    }

    static void Fail(string what) { failed++; Log("FAIL  " + what); }
    static void Note(string what) => Log("      " + what);
    static void Log(string line) { File.AppendAllText(Results, line + "\n"); }
}
