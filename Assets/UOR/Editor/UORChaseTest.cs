using UnityEditor;
using UnityEngine;

/// Test helper: while playing, takes a screenshot shortly after every new ending beat (no round trips).
public static class UORChaseTest
{
    public static string Log = "";
    static string last;
    static float pendingAt = -1f;
    static string pendingName;
    static int n;

    public static void Watch() { Log = ""; last = null; n = 0; pendingAt = -1f; EditorApplication.update -= Tick; EditorApplication.update += Tick; }
    public static void Stop() => EditorApplication.update -= Tick;

    static void Tick()
    {
        if (!Application.isPlaying) { Stop(); return; }
        var c = UORChase.Instance;
        if (!c) return;
        string key = c.State + "/" + c.Beat;
        if (key != last)
        {
            last = key;
            Log += $"{Time.time:0.0}s {key}\n";
            pendingAt = Time.time + 0.9f;
            pendingName = $"beat{n++}_{c.State}_{c.Beat.Replace(' ', '_')}";
        }
        if (pendingAt > 0f && Time.time >= pendingAt)
        {
            pendingAt = -1f;
            var ending = GameObject.Find("Ending camera");
            Camera cam = ending && ending.GetComponent<Camera>().enabled ? ending.GetComponent<Camera>() : Camera.main;
            UORDebug.Shot(pendingName, cam);
        }
    }
}
