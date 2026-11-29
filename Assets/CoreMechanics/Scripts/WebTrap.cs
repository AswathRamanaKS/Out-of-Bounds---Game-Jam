using System;
using System.Collections.Generic;
using UnityEngine;

/// A finite web: a rectangle (or a triangle, for player-built nets) in the trap's local X/Y plane
/// (it faces along local Z). The catching area is exactly the visible web. A fly whose
/// path this frame crosses the rectangle is caught, however fast it flies: each fly tests the path
/// it actually flew (after obstacles) against every web, and only the first web along that path
/// that can take it catches it (so the result never depends on which web was created first).
/// A caught fly stays at the spot it hit, following the web if the web moves or turns.
///
/// Events, once per capture: FlyCaught, then one of FlyEscaped / FlyHarvested (or nothing if the
/// fly is despawned or destroyed while caught). Scoring is up to the game: listen to the events.
public class WebTrap : MonoBehaviour
{
    public static readonly List<WebTrap> All = new List<WebTrap>();

    public enum Shape { Rectangle, Triangle }
    public Shape shape = Shape.Rectangle;
    [Tooltip("Width and height of the web (metres), for the rectangle shape.")]
    public Vector2 size = new Vector2(2.4f, 2.4f);
    [Tooltip("Corners in the web's local X/Y plane, for the triangle shape.")]
    public Vector2 cornerA, cornerB, cornerC;
    /// False while the web is still being woven (or switched off): it catches nothing until armed.
    public bool Armed { get; set; } = true;
    public event Action<WebTrap> Woven;
    [Tooltip("How many flies the web can hold at once; more fly through.")]
    public int capacity = 3;
    [Tooltip("Seconds a trapped fly struggles before breaking free (0 = never).")]
    public float escapeTime = 10f;
    [Tooltip("Only catches flies of this volume. Empty = catches any fly.")]
    public FlightVolume scope;
    [Tooltip("Optional strand material; a plain white one is made if empty.")]
    public Material strandMaterial;

    public event Action<WebTrap, FlyAgent> FlyCaught, FlyEscaped, FlyHarvested;

    class Catch { public FlyAgent fly; public int capture; public float time; public Vector3 localPoint; public Quaternion localRotation; }
    readonly List<Catch> caught = new List<Catch>();

    public int CaughtCount { get { Prune(); return caught.Count; } }
    public bool IsFull => CaughtCount >= capacity;
    public IEnumerable<FlyAgent> CaughtFlies { get { Prune(); foreach (var c in caught) yield return c.fly; } }

    const float Skin = 0.02f;

    void Awake() => BuildVisual();
    void OnEnable() { if (!All.Contains(this)) All.Add(this); }

    void OnDisable()
    {
        All.Remove(this);
        ReleaseAll(); // a web that goes away lets its flies go (no fly is left stuck to nothing)
    }

    void Update()
    {
        if (weaveClock >= 0f)
        {
            weaveClock += Time.deltaTime;
            ShowStrands(weaveClock / weaveTime);
            if (weaveClock >= weaveTime) { weaveClock = -1f; ShowStrands(1f); Armed = true; Woven?.Invoke(this); }
        }
        Prune();
        if (escapeTime <= 0f) return;
        for (int i = caught.Count - 1; i >= 0; i--)
            if (Time.time - caught[i].time >= escapeTime) Release(i);
    }

    void LateUpdate()
    {
        // Caught flies ride along with the web (after the flies' own Update).
        Prune();
        foreach (var c in caught)
        {
            c.fly.transform.SetPositionAndRotation(transform.TransformPoint(c.localPoint), transform.rotation * c.localRotation);
        }
    }

    /// Called by a fly after it moves: catches it on the first web its path crosses (nearest along
    /// the path, ties broken by instance id), skipping webs that are full, out of scope or that it
    /// just escaped from. True if caught.
    public static bool CatchFirstAlong(FlyAgent fly, Vector3 from, Vector3 to)
    {
        if (fly.State == FlyState.Trapped || fly.State == FlyState.Gone) return false;
        WebTrap best = null;
        float bestT = float.MaxValue;
        Vector3 bestPoint = to;
        foreach (var web in All)
        {
            if (!web || !web.isActiveAndEnabled || !web.Armed || web.IsFull || !fly.InScope(web.scope) || fly.IgnoresTrap(web)) continue;
            if (!web.Crosses(from, to, out Vector3 point, out float t)) continue;
            if (t < bestT - 1e-5f || (Mathf.Abs(t - bestT) <= 1e-5f && best && web.GetInstanceID() < best.GetInstanceID()))
            {
                best = web; bestT = t; bestPoint = point;
            }
        }
        return best && best.Take(fly, bestPoint);
    }

    bool Take(FlyAgent fly, Vector3 point)
    {
        if (!fly.GetTrapped(this, point)) return false;
        caught.Add(new Catch
        {
            fly = fly, capture = fly.Capture, time = Time.time,
            localPoint = transform.InverseTransformPoint(point),
            localRotation = Quaternion.Inverse(transform.rotation) * fly.transform.rotation,
        });
        FlyCaught?.Invoke(this, fly);
        return true;
    }

    /// Does the path from a to b fly into the web rectangle? It must start off the web and either
    /// pass through it or end on it. Standing still, sliding along the web, or starting on it (a
    /// fly that just broke free) never counts. `t` is how far along the path it hits (0..1).
    public bool Crosses(Vector3 a, Vector3 b, out Vector3 point, out float t)
    {
        point = b; t = 1f;
        if ((b - a).sqrMagnitude < 1e-10f) return false;
        Vector3 la = transform.InverseTransformPoint(a), lb = transform.InverseTransformPoint(b);
        if (Mathf.Abs(la.z) <= Skin) return false;                                     // starts on the web
        bool reaches = Mathf.Abs(lb.z) <= Skin || Mathf.Sign(la.z) != Mathf.Sign(lb.z);
        if (!reaches) return false;
        t = Mathf.Clamp01(la.z / (la.z - lb.z));
        Vector3 hit = Vector3.Lerp(la, lb, t);
        if (!Contains(new Vector2(hit.x, hit.y))) return false;
        point = transform.TransformPoint(new Vector3(hit.x, hit.y, 0f));
        return true;
    }

    public bool Crosses(Vector3 a, Vector3 b, out Vector3 point) => Crosses(a, b, out point, out _);

    /// Is a point (local X/Y) on the web itself?
    public bool Contains(Vector2 p)
    {
        if (shape == Shape.Rectangle) return Mathf.Abs(p.x) <= size.x * 0.5f && Mathf.Abs(p.y) <= size.y * 0.5f;
        float d1 = Side(p, cornerA, cornerB), d2 = Side(p, cornerB, cornerC), d3 = Side(p, cornerC, cornerA);
        bool negative = d1 < 0f || d2 < 0f || d3 < 0f, positive = d1 > 0f || d2 > 0f || d3 > 0f;
        return !(negative && positive);
    }

    static float Side(Vector2 p, Vector2 a, Vector2 b) => (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);

    /// Draws the strands in one by one over `seconds` (silk being woven); the web catches nothing
    /// until it is finished, then raises Woven.
    public void Weave(float seconds)
    {
        weaveTime = Mathf.Max(0.01f, seconds);
        weaveClock = 0f;
        Armed = false;
        ShowStrands(0f);
    }

    float weaveTime, weaveClock = -1f;
    readonly List<(LineRenderer line, Vector3 a, Vector3 b)> strands = new List<(LineRenderer, Vector3, Vector3)>();

    void ShowStrands(float progress)
    {
        float perStrand = 1f / Mathf.Max(1, strands.Count);
        for (int i = 0; i < strands.Count; i++)
        {
            var (line, a, b) = strands[i];
            float f = Mathf.Clamp01((progress - i * perStrand) / perStrand);
            line.enabled = f > 0f;
            line.SetPosition(1, Vector3.Lerp(a, b, f));
        }
    }

    /// Rebuilds the strands after changing the shape or corners.
    public void RebuildVisual()
    {
        Transform old = transform.Find("WebVisual");
        if (old) { old.SetParent(null); Destroy(old.gameObject); }
        strands.Clear();
        BuildVisual();
    }

    /// Wraps up a trapped fly (called by WebHarvester). True only once per capture.
    public bool TryHarvest(FlyAgent fly)
    {
        Prune();
        int index = caught.FindIndex(c => c.fly == fly);
        if (index < 0) return false;
        caught.RemoveAt(index);
        fly.Harvest();
        FlyHarvested?.Invoke(this, fly);
        return true;
    }

    /// The fly ended its life (despawned, disabled or destroyed) while caught: just drop it.
    public void Forget(FlyAgent fly) => caught.RemoveAll(c => c.fly == fly);

    /// Lets every trapped fly go (FlyEscaped for each) and empties the web, e.g. on a level reset.
    public void ReleaseAll()
    {
        Prune();
        for (int i = caught.Count - 1; i >= 0; i--) Release(i);
    }

    void Release(int index)
    {
        var c = caught[index];
        caught.RemoveAt(index);
        c.fly.Escape();
        FlyEscaped?.Invoke(this, c.fly);
    }

    /// Drops entries whose fly was destroyed, moved on to another capture or life, or isn't ours any more.
    void Prune() => caught.RemoveAll(c => !c.fly || c.fly.Trap != this || c.fly.Capture != c.capture || c.fly.State != FlyState.Trapped);

    void BuildVisual()
    {
        if (transform.Find("WebVisual")) return;
        var root = new GameObject("WebVisual").transform;
        root.SetParent(transform, false);
        Material mat = strandMaterial ? strandMaterial : new Material(Shader.Find("Sprites/Default")) { color = new Color(1f, 1f, 1f, 0.55f) };
        if (shape == Shape.Triangle) { BuildTriangle(root, mat); return; }
        Vector2 half = size * 0.5f;
        // Radial strands from the centre to the edges, and a few rings joining them.
        const int spokes = 8;
        var ends = new Vector3[spokes];
        for (int i = 0; i < spokes; i++)
        {
            float angle = i * Mathf.PI * 2f / spokes;
            Vector2 d = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float scale = Mathf.Min(half.x / Mathf.Max(Mathf.Abs(d.x), 1e-3f), half.y / Mathf.Max(Mathf.Abs(d.y), 1e-3f));
            ends[i] = d * scale;
            Strand(root, mat, Vector3.zero, ends[i]);
        }
        for (float ring = 0.3f; ring < 1f; ring += 0.23f)
            for (int i = 0; i < spokes; i++)
                Strand(root, mat, ends[i] * ring, ends[(i + 1) % spokes] * ring);
    }

    /// Radial strands from the centre to the corners and edge middles, the three edges, and rings of
    /// smaller triangles: everything drawn lies inside the catching triangle.
    void BuildTriangle(Transform root, Material mat)
    {
        Vector3 a = cornerA, b = cornerB, c = cornerC, centre = (a + b + c) / 3f;
        foreach (var corner in new[] { a, b, c }) Strand(root, mat, centre, corner);
        foreach (var middle in new[] { (a + b) * 0.5f, (b + c) * 0.5f, (c + a) * 0.5f }) Strand(root, mat, centre, middle);
        Strand(root, mat, a, b); Strand(root, mat, b, c); Strand(root, mat, c, a);
        for (float ring = 0.25f; ring < 0.9f; ring += 0.22f)
        {
            Vector3 ra = Vector3.Lerp(centre, a, ring), rb = Vector3.Lerp(centre, b, ring), rc = Vector3.Lerp(centre, c, ring);
            Strand(root, mat, ra, rb); Strand(root, mat, rb, rc); Strand(root, mat, rc, ra);
        }
    }

    void Strand(Transform parent, Material mat, Vector3 a, Vector3 b)
    {
        var line = new GameObject("Strand").AddComponent<LineRenderer>();
        line.transform.SetParent(parent, false);
        line.useWorldSpace = false;
        line.positionCount = 2;
        line.SetPosition(0, a);
        line.SetPosition(1, b);
        line.widthMultiplier = 0.012f;
        line.sharedMaterial = mat;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        strands.Add((line, a, b));
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 1f, 1f, 0.6f);
        Gizmos.matrix = transform.localToWorldMatrix;
        if (shape == Shape.Triangle)
        {
            Gizmos.DrawLine(cornerA, cornerB); Gizmos.DrawLine(cornerB, cornerC); Gizmos.DrawLine(cornerC, cornerA);
            return;
        }
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(size.x, size.y, 0.01f));
    }
}
