using UnityEditor;
using UnityEngine;

/// Plays the whole demo in the editor by itself (teleports between objectives, real systems for the rest):
/// garden window -> evening -> front door -> intro -> web -> wrap 2 moths -> reveal -> chase -> shelter
/// repair -> finale -> end. Read UORFullRunTest.Log while it runs; Result is "PASS" or "FAIL: ...".
public static class UORFullRunTest
{
    public static string Log = "", Result = "";
    static int step;
    static float stepStart, t0;
    static int framesHeld;

    public static void Run()
    {
        Log = ""; Result = "running"; step = 0; stepStart = -1f;
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
    }

    static void Next(string what) { Log += $"{Time.time - t0,6:0.0}s  ok: {what}\n"; step++; stepStart = Time.time; framesHeld = 0; }
    static void Fail(string why) { Result = "FAIL: " + why; Log += "FAIL: " + why + "\n"; TraversalInput.Override = null; EditorApplication.update -= Tick; }

    static void Tick()
    {
        if (!Application.isPlaying) { if (Result == "running") Fail("play mode stopped"); EditorApplication.update -= Tick; return; }
        var g = UORGame.Instance; var c = UORChase.Instance;
        if (!g || !c || !g.spider) return;
        if (stepStart < 0f) { stepStart = t0 = Time.time; foreach (var cr in Object.FindObjectsByType<UORCreature>(FindObjectsSortMode.None)) cr.gameObject.SetActive(false); }
        float inStep = Time.time - stepStart;
        switch (step)
        {
            case -1: break;
            case 0:   // into the kitchen through the broken window (the prologue is tested separately)
                { var pro = Object.FindFirstObjectByType<UORPrologue>(); if (pro && UORPrologue.Active) pro.SkipToGarden(); }
                if (inStep > 1f) { g.spider.ResetTo(g.windowZone.center, Quaternion.identity); }
                if (g.ReachedWindow) Next("window checkpoint");
                else if (inStep > 6f) Fail("window not detected");
                break;
            case 1:   // evening falls (shortened)
                g.roamSeconds = 4f;
                if (g.NightFallen) Next("nightfall");
                else if (inStep > 20f) Fail("no nightfall");
                break;
            case 2:   // the front door starts the intro
                if (inStep > 1f && !g.ReachedEntrance) g.spider.ResetTo(g.entranceGoal.position + Vector3.up * 1f, Quaternion.identity);
                if (g.ReachedEntrance) Next("front door -> intro");
                else if (inStep > 8f) Fail("entrance not reached");
                break;
            case 3:
                if (!HumanIntroCinematic.Playing && g.WebObjective) Next("intro finished, web objective");
                else if (inStep > 40f) Fail("intro did not finish");
                break;
            case 4:   // B at the web spot
            {
                var spot = (g.webSpot[0].position + g.webSpot[1].position + g.webSpot[2].position) / 3f;
                if (framesHeld == 0) g.spider.ResetTo(new Vector3(spot.x, 16f, -258f), Quaternion.identity);
                framesHeld++;
                TraversalInput.Override = framesHeld > 20 && framesHeld < 24 ? new TraversalInput { buildPressed = true } : (TraversalInput?)null;
                if (g.builder.Webs.Count > 0) { TraversalInput.Override = null; Next("net spun at the window"); }
                else if (inStep > 6f) Fail("no net");
                break;
            }
            case 5:   // wait for a moth in the net, wrap it from the sill, twice
            {
                FlyAgent caught = null;
                foreach (var w in g.builder.Webs) foreach (var f in w.Trap.CaughtFlies) { caught = f; break; }
                if (caught)
                {
                    if (framesHeld++ == 0 && Physics.Raycast(new Vector3(caught.transform.position.x, 25f, -267f), Vector3.down, out var hit, 30f, ~(1 << 2)))
                        g.spider.ResetTo(hit.point + Vector3.up * 0.4f, Quaternion.identity);
                    TraversalInput.Override = new TraversalInput { interactHeld = framesHeld % 150 < 130 };   // release between wraps, like a player
                }
                else { framesHeld = 0; TraversalInput.Override = null; }
                if (c.State != UORChase.Phase.Idle) { TraversalInput.Override = null; Next($"wrapped {g.Wrapped} insects -> ending starts"); }
                else if (inStep > 90f) Fail($"only wrapped {g.Wrapped}");
                break;
            }
            case 6:
                if (c.State == UORChase.Phase.Chase && !UORChase.Scripted) Next("shadow reveal done, chase on");
                else if (inStep > 15f) Fail("reveal stuck in " + c.State);
                break;
            case 7:   // the chase: run the escape route (teleport hops between markers, ~2.5 s each)
                if (c.State == UORChase.Phase.Chase && inStep - framesHeld * 2.5f > 2.5f)
                {
                    framesHeld++;
                    var p = c.route[Mathf.Min(c.RouteIndex, c.route.Length - 1)];
                    g.spider.ResetTo(p + Vector3.up * 0.5f, Quaternion.identity);
                }
                if (c.State == UORChase.Phase.Cornered || c.State == UORChase.Phase.Finale) Next($"cornered in the nook after {c.ChaseTime:0.0}s of chase");
                else if (inStep > 60f) Fail("never cornered, route marker " + c.RouteIndex + " state " + c.State);
                break;
            case 8:
                if (c.Beat == "reveal" || c.Beat == "steps away") Next("he lowered his hand -> ordinary man revealed (" + (c.ordinaryHuman && c.ordinaryHuman.gameObject.activeSelf ? "cartoon model" : "fallback look") + ")");
                else if (inStep > 40f) Fail("finale stuck at beat " + c.Beat);
                break;
            case 9:
                if (c.State == UORChase.Phase.End) Next("ending: back on the couch -> closing line and credits");
                else if (inStep > 40f) Fail("finale stuck at beat " + c.Beat);
                break;
            case 10:
                if (!UORChase.Scripted) { Next("control returned for free roam"); Result = "PASS"; EditorApplication.update -= Tick; }
                else if (inStep > 20f) Fail("never returned control");
                break;
        }
    }
}
