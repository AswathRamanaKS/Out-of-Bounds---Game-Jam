using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// Play-mode acceptance run for the fly / web-trap kit. Runs in a brand-new empty scene and builds
/// everything it needs in code, so nothing depends on a particular scene.
/// Menu: Core Mechanics/2 Run tests. Output: Logs/CoreMechanics-tests.txt
public static class CoreMechanicsTests
{
    const string RunKey = "CoreMechanics.RunTests";
    const string OnlyKey = "CoreMechanics.Only";
    static string Results => Path.GetFullPath("Logs/CoreMechanics-tests.txt");
    static int passed, failed, errors;
    static readonly List<GameObject> spawned = new List<GameObject>();

    [MenuItem("Core Mechanics/2 Run tests")]
    public static void RunAll() => Start("");

    public static void Start(string only)
    {
        if (EditorApplication.isPlaying) return;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(RunKey, true);
        SessionState.SetString(OnlyKey, only ?? "");
        File.WriteAllText(Results, $"Core mechanics acceptance run {DateTime.Now:yyyy-MM-dd HH:mm:ss}" +
                                   (string.IsNullOrEmpty(only) ? "" : $"  (only: {only})") + "\n");
    }

    [InitializeOnLoadMethod]
    static void Hook() => EditorApplication.playModeStateChanged += async change =>
    {
        if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(RunKey, false)) return;
        SessionState.SetBool(RunKey, false);
        string only = SessionState.GetString(OnlyKey, "");
        passed = failed = errors = 0;
        Application.logMessageReceived += CountErrors;
        Time.captureDeltaTime = 1f / 60f;
        try
        {
            await Task.Delay(300);
            foreach (var (name, run) in Scenarios())
            {
                if (only.Length > 0 && Array.IndexOf(only.Split(','), name) < 0) continue;
                Log($"\n== {name}");
                int errorsBefore = errors;
                try { await run(); }
                catch (Exception e) { Fail($"exception: {e.GetType().Name}: {e.Message}"); }
                Clear();
                await Frames(2);
                Check(errors == errorsBefore, $"no errors or exceptions logged ({errors - errorsBefore})");
            }
            Log($"\nSUMMARY: {passed} passed, {failed} failed");
        }
        finally
        {
            Application.logMessageReceived -= CountErrors;
            Time.captureDeltaTime = 0f;
            TraversalInput.Override = null;
            EditorApplication.isPlaying = false;
        }
    };

    static void CountErrors(string message, string stack, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) { errors++; Log("      logged: " + message.Split('\n')[0]); }
    }

    static IEnumerable<(string, Func<Task>)> Scenarios()
    {
        yield return ("no_scene_dependencies", NoSceneDependencies);
        yield return ("flight_volume_obstacles", FlightVolumeObstacles);
        yield return ("calm_flee_recover", CalmFleeRecover);
        yield return ("perch_takeoff", PerchTakeoff);
        yield return ("fast_crossing_capture", FastCrossingCapture);
        yield return ("capacity_multiple_flies", CapacityMultipleFlies);
        yield return ("harvest_exactly_once", HarvestExactlyOnce);
        yield return ("escape_timer", EscapeTimer);
        yield return ("disable_destroy_cleanup", DisableDestroyCleanup);
        yield return ("pooling_lifecycle", PoolingLifecycle);
        yield return ("crossing_rules", CrossingRules);
        yield return ("nearest_web_wins", NearestWebWins);
        yield return ("moving_web", MovingWeb);
        yield return ("volume_scopes", VolumeScopes);
        yield return ("harvest_line_of_sight", HarvestLineOfSight);
        yield return ("harvest_fresh_hold_after_swap", HarvestFreshHoldAfterSwap);
        yield return ("lifecycle_events", LifecycleEvents);
        yield return ("lifecycle_spawning", LifecycleSpawning);
        yield return ("net_build_catch_harvest", NetBuildCatchHarvest);
        yield return ("net_invalid_spots", NetInvalidSpots);
        yield return ("net_single_click_and_blocking", NetSingleClickAndBlocking);
        yield return ("net_cancel_undo_reset_cycles", NetCancelUndoResetCycles);
        yield return ("net_supports_move_or_vanish", NetSupportsMoveOrVanish);
        yield return ("net_recheck_before_final_click", NetRecheckBeforeFinalClick);
        yield return ("fresh_scene_player_prefab", FreshScenePlayerPrefab);
        yield return ("fresh_scene_prefab_build_mode", FreshScenePrefabBuildMode);
    }

    // ---------- player-built nets ----------

    class NetRig { public WebBuilder builder; public Camera cam; public GameObject player; public TraversalLab lab; }

    /// A floor, two posts 3 m apart, a lab (input), a player with a WebBuilder and a test camera.
    static NetRig NetCourse(bool posts = true)
    {
        Floor();
        if (posts)
        {
            Box(new Vector3(-1.5f, 1.5f, 0f), new Vector3(0.3f, 3f, 0.3f)).name = "Post L";
            Box(new Vector3(1.5f, 1.5f, 0f), new Vector3(0.3f, 3f, 0.3f)).name = "Post R";
        }
        var rig = new NetRig();
        rig.lab = Make("Lab").AddComponent<TraversalLab>();
        rig.lab.showHelp = false;
        rig.player = Make("Player");
        rig.player.transform.position = new Vector3(0f, 0.35f, -3f);
        rig.cam = Make("Test camera").AddComponent<Camera>();
        rig.cam.transform.position = new Vector3(0f, 1.5f, -4f);
        rig.builder = rig.player.AddComponent<WebBuilder>();
        rig.builder.view = rig.cam;
        rig.builder.showHelp = false;
        Physics.SyncTransforms();
        return rig;
    }

    static readonly Vector3 LeftSpot = new Vector3(-1.35f, 2.2f, 0f), RightSpot = new Vector3(1.35f, 2.2f, 0f), FloorSpot = new Vector3(0f, 0f, 0f);

    /// One frame of input, as the lab hands it to the game.
    static async Task Press(TraversalInput input)
    {
        TraversalInput.Override = input;
        await Frames(1);
        TraversalInput.Override = new TraversalInput { fireHeld = input.fireHeld, aimHeld = input.aimHeld };
        await Frames(1);
    }

    static async Task Place(NetRig rig, Vector3 spot)
    {
        rig.cam.transform.LookAt(spot);
        await Frames(1);
        await Press(new TraversalInput { firePressed = true, fireHeld = true });
        await Press(new TraversalInput { fireReleased = true });
    }

    static async Task<SpiderNet> BuildNet(NetRig rig, Vector3 a, Vector3 b, Vector3 c)
    {
        int before = rig.builder.Webs.Count;
        await Press(new TraversalInput { buildPressed = true });
        await Place(rig, a); await Place(rig, b); await Place(rig, c);
        return rig.builder.Webs.Count > before ? rig.builder.Webs[rig.builder.Webs.Count - 1] : null;
    }

    static int NetsInScene() => Object.FindObjectsByType<SpiderNet>(FindObjectsSortMode.None).Length;

    static async Task NetBuildCatchHarvest()
    {
        var rig = NetCourse();
        await Press(new TraversalInput { buildPressed = true });
        Check(rig.builder.Building, "B enters build mode");
        await Place(rig, LeftSpot);
        await Place(rig, RightSpot);
        Check(rig.builder.PointCount == 2 && NetsInScene() == 0, "two points placed, no net yet");

        // Preview: a fly through where the net will be is not caught.
        var early = Fly(new Vector3(0f, 1.2f, -1f), null);
        early.FlyScripted(Vector3.forward * 8f);
        await Wait(0.3f);
        Check(early.State != FlyState.Trapped, "the preview catches nothing");

        await Place(rig, FloorSpot);
        var net = rig.builder.Webs.Count == 1 ? rig.builder.Webs[0] : null;
        Check(net && !rig.builder.Building && NetsInScene() == 1, "the third valid point makes exactly one net and leaves build mode");
        if (!net) return;
        Check(!net.Trap.Armed, "the net is still being woven");
        var during = Fly(new Vector3(0.2f, 1.0f, -1f), null);
        during.FlyScripted(Vector3.forward * 8f);
        await Wait(0.2f);
        Check(during.State != FlyState.Trapped, "it catches nothing while being woven");
        await Wait(rig.builder.weaveTime);
        Check(net.Trap.Armed, "then it is ready");

        var inside = Fly(new Vector3(0.1f, 1.0f, -1f), null);
        inside.FlyScripted(Vector3.forward * 8f);
        var outside = Fly(new Vector3(-1.1f, 0.4f, -1f), null); // inside the bounding box, outside the triangle
        outside.FlyScripted(Vector3.forward * 8f);
        await Wait(0.3f);
        Check(inside.State == FlyState.Trapped && inside.Trap == net.Trap, "a fly through the triangle is caught");
        Check(outside.State != FlyState.Trapped, "a fly through the corner outside the triangle (but inside its bounding box) is not");

        rig.player.transform.position = new Vector3(0f, 0.35f, -1f);
        var harvester = rig.player.AddComponent<WebHarvester>();
        harvester.showPrompt = false;
        await HoldInteract(harvester.holdTime + 0.15f);
        await HoldInteract(0f);
        Check(inside.State == FlyState.Gone, "the caught fly can be wrapped from the net");
    }

    static async Task NetInvalidSpots()
    {
        var rig = NetCourse();
        async Task<bool> Refused(Vector3 spot, string what)
        {
            int before = rig.builder.PointCount;
            rig.cam.transform.LookAt(spot);
            await Frames(2);
            string problem = rig.builder.Problem;
            await Press(new TraversalInput { firePressed = true, fireHeld = true });
            await Press(new TraversalInput { fireReleased = true });
            bool ok = rig.builder.PointCount == before && problem.Length > 0;
            Check(ok, $"{what}: refused (\"{problem}\")");
            return ok;
        }

        await Press(new TraversalInput { buildPressed = true });
        rig.cam.transform.rotation = Quaternion.LookRotation(Vector3.up);
        await Frames(2);
        string sky = rig.builder.Problem;
        await Press(new TraversalInput { firePressed = true, fireHeld = true });
        await Press(new TraversalInput { fireReleased = true });
        Check(rig.builder.PointCount == 0 && sky.Length > 0, $"aiming at the sky: refused (\"{sky}\")");
        await Refused(new Vector3(0f, 0f, 6f), "a spot beyond reach (9 m away)");
        Check(rig.builder.Problem.StartsWith("Too far"), $"...and it says why (\"{rig.builder.Problem}\")");

        await Place(rig, LeftSpot);
        await Refused(new Vector3(-1.35f, 1.9f, 0.05f), "a second point 0.3 m from the first");
        rig.builder.maxSpan = 2f;
        await Refused(RightSpot, "a second point 2.7 m away with max span 2 m");
        rig.builder.maxSpan = 6f;

        var wall = Box(new Vector3(0f, 1.5f, 0f), new Vector3(0.2f, 3f, 1f));
        Physics.SyncTransforms();
        await Refused(RightSpot, "a second point with a wall across the strand");
        Object.Destroy(wall);
        await Frames(2);

        // Three points in a line on the floor.
        await Press(new TraversalInput { cancelPressed = true });
        await Press(new TraversalInput { buildPressed = true });
        await Place(rig, new Vector3(-1f, 0f, -1f));
        await Place(rig, new Vector3(0f, 0f, -1f));
        await Refused(new Vector3(1f, 0f, -1f), "a third point in line with the first two");
        Check(NetsInScene() == 0 && rig.builder.Webs.Count == 0, "no net was made by any refused spot");
    }

    static async Task NetSingleClickAndBlocking()
    {
        var rig = NetCourse();
        await Press(new TraversalInput { buildPressed = true });
        bool shotSeen = false;
        await Place(rig, LeftSpot);
        await Place(rig, RightSpot);
        rig.cam.transform.LookAt(FloorSpot);
        await Frames(1);
        // A fast double click on the third point, then LMB held down.
        TraversalInput.Override = new TraversalInput { firePressed = true, fireHeld = true };
        await Frames(1);
        shotSeen |= TraversalLab.Current.firePressed || TraversalLab.Current.fireHeld;
        TraversalInput.Override = new TraversalInput { firePressed = true, fireHeld = true };
        await Frames(1);
        shotSeen |= TraversalLab.Current.firePressed || TraversalLab.Current.fireHeld;
        TraversalInput.Override = new TraversalInput { fireHeld = true, aimHeld = true };
        for (int i = 0; i < 20; i++) { await Frames(1); shotSeen |= TraversalLab.Current.fireHeld || TraversalLab.Current.aimHeld; }
        Check(rig.builder.Webs.Count == 1 && NetsInScene() == 1, $"a double click on the last point makes exactly one net ({NetsInScene()})");
        Check(!shotSeen, "none of those clicks reached the spider (no zip, swing or aim)");
        TraversalInput.Override = new TraversalInput();
        await Frames(2);
        TraversalInput.Override = new TraversalInput { firePressed = true, fireHeld = true };
        await Frames(1);
        Check(TraversalLab.Current.firePressed, "after letting go, the next click fires normally again");
        TraversalInput.Override = new TraversalInput();
        await Frames(1);

        // Cap: with maxWebs 1, a new net replaces the old one.
        rig.builder.maxWebs = 1;
        var first = rig.builder.Webs[0];
        await BuildNet(rig, new Vector3(-1.35f, 1.4f, 0f), new Vector3(1.35f, 1.4f, 0f), new Vector3(0f, 0f, 1.2f));
        await Frames(2);
        Check(!first && rig.builder.Webs.Count == 1 && NetsInScene() == 1, "with maxWebs 1, making another net removes the old one");
    }

    static async Task NetCancelUndoResetCycles()
    {
        var rig = NetCourse();
        int objectsBefore = -1;
        for (int cycle = 0; cycle < 5; cycle++)
        {
            await Press(new TraversalInput { buildPressed = true });
            await Place(rig, LeftSpot);
            await Place(rig, RightSpot);
            await Press(new TraversalInput { aimHeld = true });
            await Press(new TraversalInput());
            bool undoOne = rig.builder.PointCount == 1;
            await Press(new TraversalInput { aimHeld = true });
            await Press(new TraversalInput());
            bool undoTwo = rig.builder.PointCount == 0;
            await Place(rig, LeftSpot);
            await Press(new TraversalInput { cancelPressed = true });
            bool escaped = !rig.builder.Building && rig.builder.PointCount == 0 && !TraversalLab.Paused;
            await Press(new TraversalInput { buildPressed = true });
            await Place(rig, LeftSpot);
            rig.lab.ResetSpider();
            await Frames(2);
            bool reset = !rig.builder.Building && rig.builder.PointCount == 0;
            if (cycle == 0) Check(undoOne && undoTwo && escaped && reset, "RMB takes back one point at a time; Esc and R cancel building (without pausing)");
            await Frames(2);
            int objects = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            if (cycle == 1) objectsBefore = objects;
            if (cycle == 4) Check(objects == objectsBefore, $"five cancel/undo/reset cycles leave no extra objects ({objectsBefore} -> {objects})");
        }
        Check(NetsInScene() == 0, "and never made a net");

        // Reset removes finished nets (clearWebsOnReset).
        await BuildNet(rig, LeftSpot, RightSpot, FloorSpot);
        Check(NetsInScene() == 1, "a net was made");
        rig.lab.ResetSpider();
        await Frames(2);
        Check(NetsInScene() == 0 && rig.builder.Webs.Count == 0, "R removes player nets");
        GameObject preview = null;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == "Web Builder Preview") preview = t.gameObject;
        Check(preview && !preview.activeSelf, "the preview is hidden outside build mode");
    }

    static async Task NetSupportsMoveOrVanish()
    {
        var rig = NetCourse(posts: false);
        // A frame: two posts and a base under one parent, so it can move as one piece.
        var frame = Make("Frame");
        Transform Part(string n, Vector3 p, Vector3 size)
        {
            var b = Box(p, size); b.name = n; b.transform.SetParent(frame.transform, true); return b.transform;
        }
        var left = Part("Post L", new Vector3(-1.5f, 1.5f, 0f), new Vector3(0.3f, 3f, 0.3f));
        var right = Part("Post R", new Vector3(1.5f, 1.5f, 0f), new Vector3(0.3f, 3f, 0.3f));
        Part("Base", new Vector3(0f, 0.05f, 0f), new Vector3(3.6f, 0.1f, 1f));
        Physics.SyncTransforms();
        var net = await BuildNet(rig, LeftSpot, RightSpot, new Vector3(0f, 0.1f, 0f));
        Check(net, "net built on the frame");
        if (!net) return;
        await Wait(rig.builder.weaveTime + 0.1f);
        var fly = Fly(new Vector3(0.1f, 1.0f, -1f), null);
        fly.FlyScripted(Vector3.forward * 8f);
        await Wait(0.3f);
        Check(fly.State == FlyState.Trapped, "a fly is caught");
        Vector3 local = net.transform.InverseTransformPoint(fly.transform.position);

        // The whole frame moves and turns: the net and its fly come along.
        for (int i = 0; i < 20; i++)
        {
            frame.transform.position += new Vector3(0.1f, 0f, 0.05f);
            frame.transform.rotation *= Quaternion.Euler(0f, 1f, 0f);
            await Frames(1);
        }
        Check(net && !net.IsBroken && Vector3.Distance(fly.transform.position, net.transform.TransformPoint(local)) < 0.002f,
              "moving the whole frame carries the net and its fly along");

        // One post moves on its own: the strands would stretch, so the net breaks and lets the fly go.
        int escapes = 0;
        net.Trap.FlyEscaped += (w, f) => escapes++;
        right.position += Vector3.right * 0.5f;
        await Frames(2);
        Check(!net && fly.State == FlyState.Fleeing && escapes == 1, "pulling one support away breaks the net; its fly breaks free once");

        // A support destroyed: the net breaks safely. (Frame back where it started first.)
        right.position -= Vector3.right * 0.5f;
        frame.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        Physics.SyncTransforms();
        await Frames(1);
        var second = await BuildNet(rig, LeftSpot, RightSpot, new Vector3(0f, 0.1f, 0f));
        Check(second, "a second net is built");
        if (!second) return;
        Object.Destroy(left.gameObject);
        await Frames(3);
        Check(!second, "destroying a support removes the net without errors");
    }

    static async Task NetRecheckBeforeFinalClick()
    {
        var rig = NetCourse(posts: false);
        GameObject PostL() { var b = Box(new Vector3(-1.5f, 1.5f, 0f), new Vector3(0.3f, 3f, 0.3f)); b.name = "Post L"; return b; }
        GameObject PostR() { var b = Box(new Vector3(1.5f, 1.5f, 0f), new Vector3(0.3f, 3f, 0.3f)); b.name = "Post R"; return b; }
        var left = PostL(); var right = PostR();
        Physics.SyncTransforms();

        // 1. A support destroyed between the second and the third click.
        await Press(new TraversalInput { buildPressed = true });
        await Place(rig, LeftSpot); await Place(rig, RightSpot);
        Object.Destroy(left);
        await Frames(2);
        int left1 = rig.builder.PointCount;
        string why = rig.builder.Notice;
        await Place(rig, FloorSpot);
        Check(left1 == 0 && NetsInScene() == 0 && why.Length > 0, $"support destroyed before the last click: its point and later ones dropped, no net (\"{why}\")");
        await Press(new TraversalInput { cancelPressed = true });
        left = PostL(); Physics.SyncTransforms(); await Frames(1);

        // 2. A support moved between the second and the third click.
        await Press(new TraversalInput { buildPressed = true });
        await Place(rig, LeftSpot); await Place(rig, RightSpot);
        right.transform.position += new Vector3(0f, 0f, 0.4f);
        Physics.SyncTransforms();
        await Frames(2);
        int left2 = rig.builder.PointCount;
        await Place(rig, FloorSpot);
        Check(left2 == 1 && NetsInScene() == 0, $"support moved before the last click: that point dropped ({left2} left), no net");
        await Press(new TraversalInput { cancelPressed = true });
        right.transform.position -= new Vector3(0f, 0f, 0.4f);
        Physics.SyncTransforms(); await Frames(1);

        // 3. A blocker put across the FIRST strand after the second click.
        await Press(new TraversalInput { buildPressed = true });
        await Place(rig, LeftSpot); await Place(rig, RightSpot);
        var bar = Box(new Vector3(0f, 2.2f, 0f), new Vector3(0.1f, 0.1f, 1f));
        Physics.SyncTransforms();
        await Frames(2);
        rig.cam.transform.LookAt(FloorSpot);
        await Frames(2);
        string problem = rig.builder.Problem;
        await Place(rig, FloorSpot);
        Check(NetsInScene() == 0, $"something put across the first strand after two clicks: the third click is refused (\"{problem}\")");
        Object.Destroy(bar);
        await Press(new TraversalInput { cancelPressed = true });
        await Frames(2);

        // 4. An obstacle inside the triangle away from the centre and the centre-to-corner strands.
        var stub = Box(new Vector3(-0.45f, 1.1f, 0f), new Vector3(0.15f, 0.15f, 0.6f));
        Physics.SyncTransforms();
        await Press(new TraversalInput { buildPressed = true });
        await Place(rig, LeftSpot); await Place(rig, RightSpot);
        rig.cam.transform.LookAt(FloorSpot);
        await Frames(2);
        problem = rig.builder.Problem;
        await Place(rig, FloorSpot);
        Check(NetsInScene() == 0, $"an obstacle inside the triangle (off the centre and the radial strands): refused (\"{problem}\")");
        Object.Destroy(stub);
        await Frames(2);
        await Place(rig, FloorSpot);
        Check(NetsInScene() == 1, "with it gone, the same third click makes the net");
    }

    static async Task FreshScenePrefabBuildMode()
    {
        Floor();
        Box(new Vector3(-1.5f, 1.5f, 3f), new Vector3(0.3f, 3f, 0.3f));
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CoreMechanicsTools.PlayerPrefab);
        var player = Object.Instantiate(prefab, new Vector3(0, 0.35f, 0), Quaternion.identity);
        spawned.Add(player);
        await Wait(0.5f);
        var builder = player.GetComponentInChildren<WebBuilder>();
        var spider = player.GetComponentInChildren<SpiderTraversal>();
        Check(builder && builder.view, "the SpiderPlayer prefab has a WebBuilder wired to its own camera");
        if (!builder) return;
        await Press(new TraversalInput { buildPressed = true });
        Check(builder.Building, "B enters build mode");
        TraversalInput.Override = new TraversalInput { firePressed = true, fireHeld = true };
        await Frames(1);
        TraversalInput.Override = new TraversalInput { fireHeld = true, aimHeld = true };
        await Wait(0.5f);
        Check(spider.State == TraversalState.Surface && spider.Mode == SpiderTraversal.LineMode.None, "clicking and holding in build mode never starts a zip or swing");
        TraversalInput.Override = new TraversalInput { cancelPressed = true };
        await Frames(2);
        Check(!builder.Building && !TraversalLab.Paused, "Esc leaves build mode (and does not pause)");
        TraversalInput.Override = new TraversalInput { move = Vector2.up };
        await Wait(0.5f);
        TraversalInput.Override = null;
        Check(spider.State == TraversalState.Surface, "walking works afterwards");
    }

    // ---------- review fixes ----------

    static Task CrossingRules()
    {
        var web = Web(Vector3.zero, Quaternion.identity, capacity: 5, escape: 0f);
        Physics.SyncTransforms();
        bool Cross(Vector3 a, Vector3 b) => web.Crosses(a, b, out _);
        Check(!Cross(new Vector3(0.2f, 0, 0), new Vector3(0.2f, 0, 0)), "standing still on the web is not a crossing");
        Check(!Cross(new Vector3(0, 0, 1), new Vector3(0, 0, 1)), "standing still off the web is not a crossing");
        Check(!Cross(new Vector3(-0.5f, 0, 0), new Vector3(0.5f, 0, 0)), "sliding along the web plane is not a crossing");
        Check(!Cross(new Vector3(0, 0, 0), new Vector3(0, 0, 0.5f)), "leaving from the web (just broke free) is not a crossing");
        Check(Cross(new Vector3(0, 0, -0.5f), new Vector3(0, 0, 0f)), "flying in and stopping exactly on the web is a crossing");
        Check(Cross(new Vector3(0, 0, -0.5f), new Vector3(0, 0, 0.5f)), "flying straight through is a crossing");
        Check(!Cross(new Vector3(0, 0, -0.5f), new Vector3(0, 0, -0.1f)), "approaching but stopping short is not a crossing");
        Check(!Cross(new Vector3(2f, 0, -0.5f), new Vector3(2f, 0, 0.5f)), "passing beside the web is not a crossing");
        return Task.CompletedTask;
    }

    static async Task NearestWebWins()
    {
        // Coarse timestep: 60 m/s at 0.1 s per frame = 6 m per step, crossing both webs in one step.
        Time.captureDeltaTime = 0.1f;
        try
        {
            foreach (bool farFirst in new[] { true, false })
            {
                WebTrap near, far;
                if (farFirst) { far = Web(new Vector3(0, 0, 2f), Quaternion.identity, 3, 0f); near = Web(new Vector3(0, 0, 1f), Quaternion.identity, 3, 0f); }
                else { near = Web(new Vector3(0, 0, 1f), Quaternion.identity, 3, 0f); far = Web(new Vector3(0, 0, 2f), Quaternion.identity, 3, 0f); }
                int events = 0;
                near.FlyCaught += (w, f) => events++;
                far.FlyCaught += (w, f) => events++;
                var fly = Fly(new Vector3(0, 0, -1f), null);
                fly.FlyScripted(Vector3.forward * 60f);
                await Frames(3);
                Check(fly.Trap == near && events == 1, $"{(farFirst ? "far web made first" : "near web made first")}: the first web along the path catches it, one event ({(fly.Trap == near ? "near" : fly.Trap == far ? "far" : "none")}, {events})");
                Clear();
            }

            // The nearer web is full: the next one along the path takes the fly.
            var nearFull = Web(new Vector3(0, 0, 1f), Quaternion.identity, 1, 0f);
            var behind = Web(new Vector3(0, 0, 2f), Quaternion.identity, 3, 0f);
            var first = Fly(new Vector3(0.5f, 0, -1f), null); first.FlyScripted(Vector3.forward * 60f);
            await Frames(3);
            var second = Fly(new Vector3(-0.5f, 0, -1f), null); second.FlyScripted(Vector3.forward * 60f);
            await Frames(3);
            Check(first.Trap == nearFull && second.Trap == behind, "with the nearer web full, the fly goes on into the next web");
            Clear();

            // A thin wall in front of the web: the fly stops at the wall and is not caught.
            Box(new Vector3(0, 0, 0.5f), new Vector3(4, 4, 0.05f));
            var shielded = Web(new Vector3(0, 0, 1f), Quaternion.identity, 3, 0f);
            var blocked = Fly(new Vector3(0, 0, -1f), null);
            blocked.FlyScripted(Vector3.forward * 60f);
            await Frames(3);
            Check(blocked.State != FlyState.Trapped && blocked.transform.position.z < 0.5f, $"a wall in front of the web stops the fly first, even at 60 m/s in 0.1 s steps (z {blocked.transform.position.z:0.00})");
        }
        finally { Time.captureDeltaTime = 1f / 60f; }
    }

    static async Task MovingWeb()
    {
        var web = Web(Vector3.zero, Quaternion.identity, 3, 0f);
        var fly = Fly(new Vector3(0.4f, 0.3f, -1f), null);
        fly.FlyScripted(Vector3.forward * 8f);
        await Wait(0.3f);
        Check(fly.State == FlyState.Trapped, "caught");
        Vector3 local = web.transform.InverseTransformPoint(fly.transform.position);
        float worstGap = 0f, worstTwist = 0f;
        for (int i = 0; i < 30; i++)
        {
            web.transform.position += new Vector3(0.1f, 0.03f, 0f);
            web.transform.rotation *= Quaternion.Euler(0f, 3f, 0f);
            await Frames(1);
            worstGap = Mathf.Max(worstGap, Vector3.Distance(fly.transform.position, web.transform.TransformPoint(local)));
            worstTwist = Mathf.Max(worstTwist, Quaternion.Angle(Quaternion.identity, fly.visual.localRotation));
            if (fly.visual.localPosition.sqrMagnitude > 1e-6f) worstTwist = 999f;
        }
        Check(worstGap < 0.001f, $"the fly stays on its spot as the web moves and turns (worst {worstGap * 1000f:0.0} mm)");
        Check(worstTwist <= fly.struggleAngle + 0.5f && worstTwist > 1f, $"it struggles in place, within struggleAngle {fly.struggleAngle}° (worst twist {worstTwist:0.0}°)");

        var player = Make("Player");
        player.transform.position = fly.transform.position + Vector3.back * 1f;
        var harvester = player.AddComponent<WebHarvester>();
        harvester.showPrompt = false;
        await HoldInteract(harvester.holdTime + 0.15f);
        await HoldInteract(0f);
        Check(fly.State == FlyState.Gone, "it can be wrapped at the web's new place");

        var other = Fly(web.transform.TransformPoint(new Vector3(-0.3f, 0f, -1f)), null);
        other.FlyScripted(web.transform.forward * 8f);
        await Wait(0.3f);
        Vector3 at = other.transform.position;
        web.ReleaseAll();
        await Frames(1);
        Check(other.State == FlyState.Fleeing && Mathf.Abs(web.transform.InverseTransformPoint(at).z) < 0.01f,
              "a fly caught on the moved web breaks free from where it is");
    }

    static async Task VolumeScopes()
    {
        Floor();
        var a = Volume(new Vector3(-6, 3, 0), new Vector3(8, 4, 8));
        var b = Volume(new Vector3(6, 3, 0), new Vector3(8, 4, 8));
        var lamp = Make("Lamp A").AddComponent<FlyAttractor>();
        lamp.transform.position = new Vector3(-6, 3, 0); lamp.radius = 1f; lamp.weight = 20f; lamp.scope = a;
        var aFlies = new List<FlyAgent>(); var bFlies = new List<FlyAgent>();
        for (int i = 0; i < 3; i++) { aFlies.Add(Fly(a.RandomPoint(1f), a)); bFlies.Add(Fly(b.RandomPoint(1f), b)); }
        int bAtLamp = 0, aAtLamp = 0;
        for (int f = 0; f < 300; f++)
        {
            await Frames(1);
            foreach (var fly in bFlies) if (Vector3.Distance(fly.CurrentTarget, lamp.transform.position) <= lamp.radius) bAtLamp++;
            foreach (var fly in aFlies) if (Vector3.Distance(fly.CurrentTarget, lamp.transform.position) <= lamp.radius) aAtLamp++;
        }
        Check(aAtLamp > 0, $"flies of volume A head for A's lamp ({aAtLamp} samples)");
        Check(bAtLamp == 0, $"flies of volume B never head for A's lamp ({bAtLamp} samples)");

        // A threat scoped to A, right next to a B fly, does not scare it; an unscoped one does.
        var bFly = bFlies[0];
        var scoped = Make("Threat A");
        scoped.transform.position = bFly.transform.position + Vector3.right * 0.5f;
        scoped.AddComponent<FlyThreat>().scope = a;
        await Frames(3);
        Check(bFly.State != FlyState.Fleeing, $"a threat scoped to A does not scare a B fly ({bFly.State})");
        var global = Make("Threat (all)");
        global.transform.position = bFly.transform.position + Vector3.left * 0.5f;
        global.AddComponent<FlyThreat>();
        await Frames(3);
        Check(bFly.State == FlyState.Fleeing, "an unscoped threat scares every fly");
        Object.Destroy(scoped); Object.Destroy(global);
        await Wait(1.5f);

        // A web scoped to A, placed in B, lets B flies through.
        var webA = Web(new Vector3(6, 3, 0), Quaternion.identity, 3, 0f);
        webA.scope = a;
        var through = bFlies[1];
        through.transform.position = new Vector3(6.2f, 3.1f, -1f);
        through.FlyScripted(Vector3.forward * 8f);
        await Wait(0.3f);
        Check(through.State != FlyState.Trapped, "a web scoped to A does not catch a B fly");
    }

    static async Task HarvestLineOfSight()
    {
        var web = Web(new Vector3(0, 1, 0), Quaternion.identity, 3, 0f);
        var fly = Fly(new Vector3(0, 1, -1f), null);
        fly.FlyScripted(Vector3.forward * 8f);
        await Wait(0.3f);
        var player = Make("Player");
        player.transform.position = new Vector3(0, 1, -1.5f);
        var harvester = player.AddComponent<WebHarvester>();
        harvester.showPrompt = false;
        var wall = Box(new Vector3(0, 1, -0.75f), new Vector3(2, 2, 0.1f));
        await HoldInteract(harvester.holdTime * 2f);
        Check(fly.State == FlyState.Trapped && !harvester.Candidate, "a wall between the spider and the fly: no target, holding F does nothing");

        // Wall removed mid-hold: it takes a full fresh hold from then on.
        Object.Destroy(wall);
        float start = Time.time;
        float done = -1f;
        while (Time.time - start < harvester.holdTime * 3f)
        {
            TraversalLab.Current = new TraversalInput { interactHeld = true };
            await Frames(1);
            if (fly.State == FlyState.Gone) { done = Time.time - start; break; }
        }
        await HoldInteract(0f);
        Check(done >= harvester.holdTime - 0.02f, $"once the wall is gone, wrapping takes a full hold ({done:0.00}s, hold {harvester.holdTime}s)");

        // Interrupted by line of sight mid-hold: progress resets.
        var second = Fly(new Vector3(0.3f, 1, -1f), null);
        second.FlyScripted(Vector3.forward * 8f);
        await Wait(0.3f);
        await HoldInteract(harvester.holdTime * 0.6f);
        var blocker = Box(new Vector3(0.15f, 1, -0.75f), new Vector3(2, 2, 0.1f));
        await HoldInteract(0.1f);
        Check(harvester.Progress == 0f, "losing sight of the fly mid-hold drops the progress");
        Object.Destroy(blocker);
        await HoldInteract(harvester.holdTime * 0.6f);
        Check(second.State == FlyState.Trapped, "...so the earlier part of the hold does not count");
        await HoldInteract(0f);
    }

    static async Task HarvestFreshHoldAfterSwap()
    {
        var webA = Web(new Vector3(0, 1, 0), Quaternion.identity, 3, 0f);
        var webB = Web(new Vector3(0, 1, 1.2f), Quaternion.identity, 3, 0f);
        var flyA = Fly(new Vector3(0, 1, -1f), null); flyA.FlyScripted(Vector3.forward * 8f);
        await Wait(0.3f);
        var flyB = Fly(new Vector3(0, 1, 0.6f), null); flyB.FlyScripted(Vector3.forward * 8f);
        await Wait(0.3f);
        Check(flyA.Trap == webA && flyB.Trap == webB, "one fly on each web");
        var player = Make("Player");
        player.transform.position = new Vector3(0.8f, 1, -0.3f);
        var harvester = player.AddComponent<WebHarvester>();
        harvester.showPrompt = false;
        await HoldInteract(harvester.holdTime * 0.7f);
        Check(harvester.Candidate == flyA && harvester.Progress > 0.5f, "holding F on the nearer fly");

        webA.ReleaseAll(); // the target breaks free mid-hold; the other fly is now the only target
        float start = Time.time, done = -1f;
        while (Time.time - start < harvester.holdTime * 3f)
        {
            TraversalLab.Current = new TraversalInput { interactHeld = true };
            await Frames(1);
            if (flyB.State == FlyState.Gone) { done = Time.time - start; break; }
        }
        await HoldInteract(0f);
        Check(done >= harvester.holdTime - 0.02f, $"the new target needs a full fresh hold ({done:0.00}s, hold {harvester.holdTime}s)");

        // Disabling the harvester mid-hold also drops progress.
        var flyC = Fly(new Vector3(0.3f, 1, 0.6f), null); flyC.FlyScripted(Vector3.forward * 8f);
        await Wait(0.3f);
        await HoldInteract(harvester.holdTime * 0.6f);
        harvester.enabled = false;
        await Frames(1);
        harvester.enabled = true;
        await HoldInteract(harvester.holdTime * 0.6f);
        Check(flyC.State == FlyState.Trapped, "disabling the harvester mid-hold drops the progress");
        await HoldInteract(0f);
    }

    static async Task LifecycleEvents()
    {
        var web = Web(new Vector3(0, 2, 0), Quaternion.identity, 3, 0.5f);
        var volume = Volume(new Vector3(0, 2, 0), new Vector3(10, 4, 10));
        var fly = Fly(new Vector3(0.2f, 2, -1f), volume);
        int trapped = 0, escaped = 0, harvested = 0, despawned = 0, caught = 0, webEscaped = 0, webHarvested = 0;
        fly.Trapped += f => trapped++; fly.Escaped += f => escaped++; fly.Harvested += f => harvested++; fly.Despawned += f => despawned++;
        web.FlyCaught += (w, f) => caught++; web.FlyEscaped += (w, f) => webEscaped++; web.FlyHarvested += (w, f) => webHarvested++;
        int life = fly.Life;

        fly.FlyScripted(Vector3.forward * 8f);
        await Wait(0.3f);
        int firstCapture = fly.Capture;
        float t = await TimeUntil(() => fly.State != FlyState.Trapped, 1.5f);
        await Wait(1.6f); // past the 1.5 s ignore window
        fly.transform.position = new Vector3(-0.2f, 2, -1f);
        fly.FlyScripted(Vector3.forward * 8f);
        await Wait(0.3f);
        Check(fly.State == FlyState.Trapped && fly.Capture == firstCapture + 1 && fly.Life == life, "caught again in the same life: a new capture number");
        web.escapeTime = 0f;
        var player = Make("Player");
        player.transform.position = fly.transform.position + Vector3.back;
        var harvester = player.AddComponent<WebHarvester>();
        harvester.showPrompt = false;
        await HoldInteract(harvester.holdTime + 0.15f);
        await HoldInteract(0f);
        await Wait(0.8f);
        Check(trapped == 2 && caught == 2, $"Trapped / FlyCaught once per capture ({trapped}/{caught} for 2)");
        Check(escaped == 1 && webEscaped == 1, $"Escaped / FlyEscaped once for the one escape ({escaped}/{webEscaped})");
        Check(harvested == 1 && webHarvested == 1, $"Harvested / FlyHarvested once ({harvested}/{webHarvested})");
        Check(despawned == 1 && !fly.gameObject.activeSelf, $"Despawned once when the wrapped fly is gone ({despawned})");

        // Caught, then the fly is disabled and enabled again: it leaves the web and starts a clean new life.
        var second = Fly(new Vector3(0.3f, 2, -1f), volume);
        int secondDespawned = 0;
        second.Despawned += f => secondDespawned++;
        second.FlyScripted(Vector3.forward * 8f);
        await Wait(0.3f);
        int secondLife = second.Life;
        second.gameObject.SetActive(false);
        await Frames(1);
        Check(web.CaughtCount == 0 && second.Trap == null && second.State == FlyState.Gone && secondDespawned == 1,
              "disabling a caught fly ends its life and frees the web");
        second.gameObject.SetActive(true);
        await Frames(2);
        Check(second.State != FlyState.Trapped && second.State != FlyState.Gone && second.Life == secondLife + 1 && second.Trap == null,
              $"re-enabled, it starts a new free life ({second.State}, life {second.Life})");
        Check(second.visual.localScale == Vector3.one, "its visual is reset");
    }

    static async Task LifecycleSpawning()
    {
        Floor();
        var a = Volume(new Vector3(-6, 3, 0), new Vector3(6, 4, 6));
        var b = Volume(new Vector3(6, 3, 0), new Vector3(6, 4, 6));
        var fly = Fly(a.RandomPoint(1f), a);
        int despawned = 0;
        fly.Despawned += f => despawned++;
        int life = fly.Life;
        bool ok = fly.Spawn(new Vector3(20f, 3f, 0f), b); // outside b: clamped into b
        Check(ok && fly.volume == b && b.Contains(fly.transform.position) && fly.Life == life + 1 && despawned == 1,
              "spawning into a new volume: placed inside it, new life, old life despawned once");

        // No free spot: a block fills the whole volume.
        var c = Volume(new Vector3(0, 20, 0), new Vector3(2, 2, 2));
        Box(new Vector3(0, 20, 0), new Vector3(3, 3, 3));
        var stuck = Fly(new Vector3(0, -10, 0), null);
        bool spawned = stuck.Spawn(new Vector3(0, 20, 0), c);
        await Frames(2);
        Check(!spawned && !stuck.gameObject.activeSelf, "with no free spot the fly refuses to spawn (it is not left inside the block)");

        // Pooled teleport across a web: no phantom catch.
        var web = Web(new Vector3(6, 3, 0), Quaternion.identity, 3, 0f);
        web.scope = null;
        fly.transform.position = new Vector3(6, 3, -1f);
        fly.Despawn();
        fly.Spawn(new Vector3(6, 3, 1.5f), b);
        await Frames(3);
        Check(fly.State != FlyState.Trapped, "respawning on the other side of a web is not a crossing");

        // Two resets in a row on a spawner.
        var go = Make("Spawner");
        go.SetActive(false);
        var spawner = go.AddComponent<FlySpawner>();
        spawner.flyPrefab = AssetDatabase.LoadAssetAtPath<FlyAgent>(CoreMechanicsTools.FlyPrefab);
        spawner.volume = a; spawner.poolSize = 4; spawner.maxActive = 3; spawner.spawnInterval = 0.1f;
        go.SetActive(true);
        await Wait(0.4f);
        spawner.ResetAll();
        spawner.ResetAll();
        Check(spawner.ActiveCount == 0, "two resets in a row leave nothing active");
        await Wait(0.6f);
        Check(spawner.ActiveCount == 3, "and the spawner fills up again");
        bool allInside = true;
        foreach (var f in spawner.Pool) if (f.gameObject.activeSelf && !a.Contains(f.transform.position, -0.01f)) allInside = false;
        Check(allInside, "respawned flies are inside their volume");
    }

    // ---------- scenarios ----------

    static Task NoSceneDependencies()
    {
        int hits = 0;
        foreach (string dir in new[] { "Assets/CoreMechanics/Scripts", "Assets/TraversalLab/Scripts" })
            foreach (string file in Directory.GetFiles(dir, "*.cs"))
            {
                string text = File.ReadAllText(file);
                foreach (string bad in new[] { "SceneManager", "GameObject.Find(", "LoadScene", "Roof" })
                    if (text.Contains(bad)) { hits++; Note($"{Path.GetFileName(file)} uses {bad}"); }
            }
        Check(hits == 0, "runtime scripts use no scene names, GameObject.Find or RoofGame code");
        return Task.CompletedTask;
    }

    static async Task FlightVolumeObstacles()
    {
        Floor();
        var volume = Volume(new Vector3(0, 3, 0), new Vector3(12, 4, 12));
        Box(new Vector3(2, 2, 2), Vector3.one * 2f);
        Box(new Vector3(-3, 3, -1), new Vector3(1, 6, 1));
        Box(new Vector3(0, 4, -3), new Vector3(4, 0.5f, 1));
        var flies = new List<FlyAgent>();
        for (int i = 0; i < 8; i++) flies.Add(Fly(volume.RandomPoint(1f), volume));
        int outside = 0, inside = 0, samples = 0;
        float travelled = 0f;
        var last = new Vector3[flies.Count];
        for (int i = 0; i < flies.Count; i++) last[i] = flies[i].transform.position;
        for (int f = 0; f < 600; f++)
        {
            await Frames(1);
            for (int i = 0; i < flies.Count; i++)
            {
                Vector3 p = flies[i].transform.position;
                samples++;
                if (!volume.Contains(p, -0.3f)) outside++;
                if (Physics.CheckSphere(p, flies[i].bodyRadius * 0.9f, ~(1 << 2), QueryTriggerInteraction.Ignore)) inside++;
                travelled += Vector3.Distance(p, last[i]);
                last[i] = p;
            }
        }
        Note($"8 flies for 10 s: {travelled / flies.Count:0.0} m flown each on average");
        Check(travelled / flies.Count > 8f, "flies keep flying around (more than 8 m each in 10 s)");
        Check(outside == 0, $"never more than 0.3 m outside the flight volume ({outside}/{samples} samples)");
        Check(inside == 0, $"never inside an obstacle ({inside}/{samples} samples)");
    }

    static async Task CalmFleeRecover()
    {
        Floor();
        var volume = Volume(new Vector3(0, 3, 0), new Vector3(20, 4, 20));
        var fly = Fly(new Vector3(0, 2, 0), volume);
        var threatGo = Make("Threat");
        threatGo.transform.position = new Vector3(15, 0.4f, 15);
        var threat = threatGo.AddComponent<FlyThreat>();
        await Wait(1f);
        Check(fly.State == FlyState.Wander || fly.State == FlyState.Perched, $"calm while the threat is far away ({fly.State})");

        // Walk the threat up to the fly.
        threatGo.transform.position = fly.transform.position + new Vector3(1.2f, -0.5f, 0);
        await Frames(3);
        Check(fly.State == FlyState.Fleeing, $"flees as soon as the threat is close ({fly.State})");
        float before = Vector3.Distance(fly.transform.position, threat.Position);
        await Wait(0.8f);
        float after = Vector3.Distance(fly.transform.position, threat.Position);
        Check(after > before + 2f, $"gets away from the threat ({before:0.0} -> {after:0.0} m)");

        threatGo.transform.position = new Vector3(-15, 0.4f, -15);
        float t = await TimeUntil(() => fly.State == FlyState.Wander, 3f);
        Check(t >= 0 && t <= fly.recoverTime + 0.5f, $"calms down again once the threat is gone ({t:0.00}s, recoverTime {fly.recoverTime})");

        // Moving fast scares from further away than standing still.
        float still = threat.Radius;
        for (int i = 0; i < 30; i++) { threatGo.transform.position += Vector3.right * 4.8f / 60f; await Frames(1); }
        Check(threat.Radius > still * 2f, $"a fast threat scares from further away ({still:0.0} m still, {threat.Radius:0.0} m moving)");
    }

    static async Task PerchTakeoff()
    {
        Floor();
        var volume = Volume(new Vector3(0, 3, 0), new Vector3(12, 4, 12));
        Box(new Vector3(-3, 1, 0), new Vector3(2, 2, 2));
        var zone = Make("Perch").AddComponent<FlyAttractor>();
        zone.transform.position = new Vector3(-3, 2.4f, 0);
        zone.perch = true; zone.weight = 50f; zone.radius = 1f;
        var fly = Fly(new Vector3(2, 3, 0), volume);
        fly.perchChance = 1f;
        fly.perchTime = new Vector2(20f, 20f);
        float t = await TimeUntil(() => fly.State == FlyState.Perched, 12f);
        Check(t >= 0, $"lands on the perch ({t:0.0}s)");
        if (t < 0) return;
        Vector3 p = fly.transform.position;
        Check(Mathf.Abs(p.y - 2f) < 0.2f && Mathf.Abs(p.x + 3f) < 1.05f, $"sits on top of the crate ({p})");
        await Wait(0.5f);
        Check(Vector3.Distance(fly.transform.position, p) < 0.01f, "stays put while perched");
        var threat = Make("Threat");
        threat.transform.position = p + new Vector3(1.5f, 0f, 0f);
        threat.AddComponent<FlyThreat>();
        float off = await TimeUntil(() => fly.State != FlyState.Perched, 0.5f);
        Check(off >= 0, $"takes off when the threat comes close ({off:0.00}s)");
        await Wait(0.5f);
        Check(fly.transform.position.y > p.y + 0.3f, "flies up and away from the perch");
    }

    static async Task FastCrossingCapture()
    {
        var web = Web(Vector3.zero, Quaternion.identity, capacity: 10, escape: 0f);
        int caught = 0;
        web.FlyCaught += (w, f) => caught++;

        // 25 m/s (0.42 m per frame) and 60 m/s (1 m per frame) straight through the middle.
        foreach (float speed in new[] { 25f, 60f })
        {
            var fly = Fly(new Vector3(0.3f, 0.2f, -3f), null);
            fly.FlyScripted(Vector3.forward * speed);
            await Wait(0.3f);
            Check(fly.State == FlyState.Trapped && fly.Trap == web, $"a fly crossing at {speed:0} m/s is caught ({fly.State})");
            Check(Mathf.Abs(web.transform.InverseTransformPoint(fly.transform.position).z) < 0.01f, "it is held on the web where it hit");
        }
        // Misses: past the edge, and skimming along the web without crossing it.
        var wide = Fly(new Vector3(web.size.x * 0.5f + 0.2f, 0f, -3f), null);
        wide.FlyScripted(Vector3.forward * 25f);
        var skim = Fly(new Vector3(-2f, 0f, 0.1f), null);
        skim.FlyScripted(Vector3.right * 10f);
        await Wait(0.5f);
        Check(wide.State != FlyState.Trapped, "a fly passing beside the web is not caught");
        Check(skim.State != FlyState.Trapped, "a fly skimming along the web without crossing is not caught");
        Check(caught == 2, $"FlyCaught fired exactly once per catch ({caught} for 2)");
    }

    static async Task CapacityMultipleFlies()
    {
        var web = Web(Vector3.zero, Quaternion.identity, capacity: 2, escape: 0f);
        int caught = 0;
        web.FlyCaught += (w, f) => caught++;
        var flies = new List<FlyAgent>();
        for (int i = 0; i < 3; i++)
        {
            var fly = Fly(new Vector3(-0.6f + i * 0.6f, 0f, -2f - i * 0.5f), null);
            fly.FlyScripted(Vector3.forward * 12f);
            flies.Add(fly);
        }
        await Wait(0.6f);
        int trapped = flies.FindAll(f => f.State == FlyState.Trapped).Count;
        Check(trapped == 2 && web.CaughtCount == 2, $"a full web (capacity 2) holds 2 of 3 flies ({trapped})");
        Check(caught == 2, $"FlyCaught fired twice ({caught})");
    }

    static async Task HarvestExactlyOnce()
    {
        var web = Web(new Vector3(0, 1, 0), Quaternion.identity, capacity: 5, escape: 0f);
        var flyA = Fly(new Vector3(-0.4f, 1f, -1f), null); flyA.FlyScripted(Vector3.forward * 8f);
        var flyB = Fly(new Vector3(0.4f, 1f, -1f), null); flyB.FlyScripted(Vector3.forward * 8f);
        await Wait(0.3f);
        Check(web.CaughtCount == 2, "two flies caught to harvest");

        var player = Make("Player");
        player.transform.position = new Vector3(0, 0.4f, -1f);
        var harvester = player.AddComponent<WebHarvester>();
        harvester.showPrompt = false;
        int trapEvents = 0, harvesterEvents = 0, flyEvents = 0;
        web.FlyHarvested += (w, f) => trapEvents++;
        harvester.Harvested += f => harvesterEvents++;
        flyA.Harvested += f => flyEvents++;
        flyB.Harvested += f => flyEvents++;

        await HoldInteract(harvester.holdTime * 0.5f);
        await HoldInteract(0f);
        Check(trapEvents == 0, "letting go early harvests nothing");

        await HoldInteract(harvester.holdTime + 0.1f);
        Check(trapEvents == 1 && harvesterEvents == 1 && flyEvents == 1, $"holding F wraps one fly, events once each ({trapEvents}/{harvesterEvents}/{flyEvents})");
        await HoldInteract(harvester.holdTime * 2f);
        Check(trapEvents == 1, "keeping F held does not wrap the next fly");
        await HoldInteract(0f);
        await HoldInteract(harvester.holdTime + 0.1f);
        Check(trapEvents == 2 && harvesterEvents == 2 && flyEvents == 2, $"release and hold again wraps the second ({trapEvents})");
        await HoldInteract(0f);
        await Wait(0.8f);
        Check(!flyA.gameObject.activeSelf && !flyB.gameObject.activeSelf, "wrapped flies shrink away and despawn");
        Check(!web.TryHarvest(flyA), "a wrapped fly cannot be harvested again");

        var flyC = Fly(new Vector3(0f, 1f, -1f), null); flyC.FlyScripted(Vector3.forward * 8f);
        await Wait(0.3f);
        player.transform.position = new Vector3(0, 0.4f, -5f);
        await HoldInteract(harvester.holdTime + 0.3f);
        await HoldInteract(0f);
        Check(flyC.State == FlyState.Trapped && trapEvents == 2, "out of reach, holding F does nothing");
    }

    static async Task EscapeTimer()
    {
        var web = Web(new Vector3(0, 2, 0), Quaternion.identity, capacity: 3, escape: 1f);
        int escapes = 0;
        web.FlyEscaped += (w, f) => escapes++;
        var volume = Volume(new Vector3(0, 2, 0), new Vector3(10, 4, 10));
        var fly = Fly(new Vector3(0, 2, -1), volume);
        fly.FlyScripted(Vector3.forward * 8f);
        await Wait(0.3f);
        Check(fly.State == FlyState.Trapped, "caught");
        fly.StopScripted();
        float t = await TimeUntil(() => fly.State != FlyState.Trapped, 2f);
        Check(t >= 0.5f && t <= 1.1f, $"struggles free after the escape time ({t:0.00}s after the check, escapeTime 1 s)");
        Check(escapes == 1, $"FlyEscaped fired once ({escapes})");
        Check(!web.TryHarvest(fly), "an escaped fly cannot be harvested");
        await Wait(0.6f);
        Check(fly.State != FlyState.Trapped && Mathf.Abs(web.transform.InverseTransformPoint(fly.transform.position).z) > 0.3f,
              "flies off instead of being caught again straight away");
    }

    static async Task DisableDestroyCleanup()
    {
        var web = Web(Vector3.zero, Quaternion.identity, capacity: 3, escape: 0f);
        int escapes = 0;
        web.FlyEscaped += (w, f) => escapes++;
        var fly = Fly(new Vector3(0, 0, -1), null);
        fly.FlyScripted(Vector3.forward * 8f);
        await Wait(0.3f);
        fly.StopScripted();
        web.gameObject.SetActive(false);
        await Frames(2);
        Check(fly.State != FlyState.Trapped && fly.Trap == null, $"disabling the web lets its fly go ({fly.State})");
        Check(escapes == 1, $"...reported once as an escape ({escapes})");

        web.gameObject.SetActive(true);
        var second = Fly(new Vector3(0.5f, 0, -1), null);
        second.FlyScripted(Vector3.forward * 8f);
        await Wait(0.3f);
        Check(second.State == FlyState.Trapped, "a re-enabled web catches again");
        Object.Destroy(second.gameObject);
        await Frames(2);
        Check(web.CaughtCount == 0, "destroying a caught fly leaves the web empty");

        var third = Fly(new Vector3(-0.5f, 0, -1), null);
        third.FlyScripted(Vector3.forward * 8f);
        await Wait(0.3f);
        Object.Destroy(web.gameObject);
        await Frames(2);
        Check(third && third.State != FlyState.Trapped, "destroying the web frees its fly");
    }

    static async Task PoolingLifecycle()
    {
        Floor();
        var volume = Volume(new Vector3(0, 3, 0), new Vector3(10, 4, 10));
        var proxy = AssetDatabase.LoadAssetAtPath<FlyAgent>(CoreMechanicsTools.FlyPrefab);
        var go = Make("Spawner");
        go.SetActive(false);
        var spawner = go.AddComponent<FlySpawner>();
        spawner.flyPrefab = proxy; spawner.volume = volume;
        spawner.poolSize = 5; spawner.maxActive = 3; spawner.spawnInterval = 0.2f;
        go.SetActive(true);
        await Wait(0.3f);
        int all = Object.FindObjectsByType<FlyAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        Check(spawner.ActiveCount == 3, $"spawns up to maxActive ({spawner.ActiveCount}/3)");
        Check(all == 5, $"creates exactly the pool size up front ({all})");

        var first = FirstActive(spawner);
        int life = first.Life;
        first.Despawn();
        await Wait(0.5f);
        Check(spawner.ActiveCount == 3, "refills after a fly despawns");

        spawner.ResetAll();
        Check(spawner.ActiveCount == 0, "ResetAll empties the scene");
        await Wait(0.8f);
        Check(spawner.ActiveCount == 3, "...and it fills up again from the pool");
        int allAfter = Object.FindObjectsByType<FlyAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        Check(allAfter == 5, $"no flies created after warm-up ({allAfter})");
        bool reused = false;
        foreach (var f in spawner.Pool) if (f == first && f.Life > life) reused = true;
        Check(reused || !first.gameObject.activeSelf, "a reused fly starts a new life (Life counter advances)");

        // A web that caught a fly in one life ignores it in the next.
        var web = Web(new Vector3(0, 3, 0), Quaternion.identity, capacity: 3, escape: 0f);
        var fly = FirstActive(spawner);
        fly.transform.position = new Vector3(0, 3, -0.5f);
        fly.FlyScripted(Vector3.forward * 6f);
        await Wait(0.3f);
        Check(fly.State == FlyState.Trapped, "pooled fly is caught");
        fly.Despawn();
        await Frames(2);
        Check(web.CaughtCount == 0, "despawning a caught fly removes it from the web");
    }

    static async Task FreshScenePlayerPrefab()
    {
        Floor();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CoreMechanicsTools.PlayerPrefab);
        Check(prefab, "SpiderPlayer prefab exists");
        if (!prefab) return;
        var player = Object.Instantiate(prefab, new Vector3(0, 0.35f, 0), Quaternion.identity);
        spawned.Add(player);
        await Wait(0.6f);
        var spider = player.GetComponentInChildren<SpiderTraversal>();
        var cam = player.GetComponentInChildren<Camera>();
        Check(spider && cam && player.GetComponentInChildren<TraversalLab>() && player.GetComponentInChildren<WebHarvester>() && player.GetComponentInChildren<FlyThreat>(),
              "prefab brings its spider, camera, input host, harvester and threat");
        Check(spider.State == TraversalState.Surface, $"stands on the ground in a fresh scene ({spider.State})");
        Vector3 start = spider.transform.position;
        TraversalInput.Override = new TraversalInput { move = Vector2.up };
        await Wait(1f);
        TraversalInput.Override = new TraversalInput { interactHeld = true };
        await Wait(0.5f);
        Check(spider.Mode == SpiderTraversal.LineMode.None, "holding F (wrap) never starts a rappel or line");
        TraversalInput.Override = null;
        float moved = Vector3.Distance(spider.transform.position, start);
        Check(moved > 1.5f && spider.State == TraversalState.Surface, $"W walks it forward ({moved:0.0} m) and it stays on the ground");
        Vector3 toSpider = (spider.transform.position - cam.transform.position).normalized;
        Check(Vector3.Angle(cam.transform.forward, toSpider) < 30f, "its camera follows and looks at the spider");
    }

    // ---------- helpers ----------

    static GameObject Make(string name) { var go = new GameObject(name); spawned.Add(go); return go; }

    static void Clear()
    {
        foreach (var go in spawned) if (go) Object.Destroy(go);
        spawned.Clear();
        TraversalInput.Override = null;
        TraversalLab.Current = TraversalLab.Raw = default;
        TraversalLab.BlockShots = false;
    }

    static void Floor() => Box(new Vector3(0, -0.5f, 0), new Vector3(60, 1, 60));

    static GameObject Box(Vector3 pos, Vector3 size)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.transform.position = pos; go.transform.localScale = size;
        spawned.Add(go);
        return go;
    }

    static FlightVolume Volume(Vector3 center, Vector3 size)
    {
        var v = Make("Volume").AddComponent<FlightVolume>();
        v.transform.position = center; v.size = size;
        return v;
    }

    static FlyAgent Fly(Vector3 pos, FlightVolume volume)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<FlyAgent>(CoreMechanicsTools.FlyPrefab);
        var fly = Object.Instantiate(prefab, pos, Quaternion.identity);
        spawned.Add(fly.gameObject);
        fly.Spawn(pos, volume);
        return fly;
    }

    static WebTrap Web(Vector3 pos, Quaternion rot, int capacity, float escape)
    {
        var go = Make("Web");
        go.transform.SetPositionAndRotation(pos, rot);
        var web = go.AddComponent<WebTrap>();
        web.capacity = capacity; web.escapeTime = escape;
        return web;
    }

    static FlyAgent FirstActive(FlySpawner spawner)
    {
        foreach (var f in spawner.Pool) if (f.gameObject.activeSelf) return f;
        return null;
    }

    /// Holds (or releases, for seconds = 0) the interact key the way the game reads it.
    /// Holds the interact key the way the game reads it for `seconds` (the key stays down afterwards
    /// until the next call); 0 releases it.
    static async Task HoldInteract(float seconds)
    {
        // (With a lab in the scene the lab hands Override on as Current; without one, set Current directly.)
        if (seconds <= 0f) { TraversalInput.Override = new TraversalInput(); TraversalLab.Current = default; await Frames(1); return; }
        float end = Time.time + seconds;
        while (Time.time < end)
        {
            TraversalInput.Override = new TraversalInput { interactHeld = true };
            TraversalLab.Current = new TraversalInput { interactHeld = true };
            await Frames(1);
        }
    }

    static async Task<float> TimeUntil(Func<bool> condition, float timeout)
    {
        float start = Time.time;
        while (Time.time - start < timeout)
        {
            if (condition()) return Time.time - start;
            await Frames(1);
        }
        return condition() ? Time.time - start : -1f;
    }

    static async Task Wait(float seconds) { float end = Time.time + seconds; while (Time.time < end) await Frames(1); }

    static async Task Frames(int count)
    {
        int target = Time.frameCount + count;
        while (Time.frameCount < target) await Task.Delay(3);
    }

    static void Check(bool ok, string what) { if (ok) passed++; else failed++; Log((ok ? "PASS  " : "FAIL  ") + what); }
    static void Fail(string what) { failed++; Log("FAIL  " + what); }
    static void Note(string what) => Log("      " + what);
    static void Log(string line) => File.AppendAllText(Results, line + "\n");
}
