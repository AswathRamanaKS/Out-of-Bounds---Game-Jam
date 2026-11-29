using System.IO;
using UnityEngine;

/// Editor-side helpers for checking the level: screenshots from the play camera or any viewpoint.
public static class UORDebug
{
    public static string Shot(string name, Camera cam = null, int w = 1280, int h = 720)
    {
        if (!cam) { var sp = Object.FindFirstObjectByType<SpiderTraversal>(); cam = sp && sp.view ? sp.view.GetComponent<Camera>() : Camera.main; }
        var rt = new RenderTexture(w, h, 24);
        var old = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = old;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        RenderTexture.active = null;
        Directory.CreateDirectory("Logs/Shots");
        string path = $"Logs/Shots/{name}.png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex); rt.Release();
        return path;
    }

    /// A temporary camera at `pos` looking at `target`.
    public static string ShotFrom(string name, Vector3 pos, Vector3 target, float fov = 60f)
    {
        var go = new GameObject("_shotcam");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = fov; cam.nearClipPlane = 0.05f; cam.farClipPlane = 2000f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = RenderSettings.fogColor;
        go.transform.position = pos; go.transform.LookAt(target);
        string p = Shot(name, cam);
        Object.DestroyImmediate(go);
        return p;
    }
}
