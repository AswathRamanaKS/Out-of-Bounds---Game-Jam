using System;
using System.Collections.Generic;
using UnityEngine;

/// Lets the player spin a triangular net between three spots on solid surfaces.
///
/// Controls: B toggles build mode. Aim with the view centre; LMB places a point (the third valid
/// point finishes the net), RMB takes back the last point, Esc (or B) cancels. Walking and looking
/// still work; while building, the mouse buttons never reach the spider (no zip/swing/aim), and
/// after finishing they stay blocked until LMB is released, so one click can't do two things.
///
/// Every point is checked before it is accepted: something solid under the reticle, within reach
/// of the spider and visible from it; strands between points no shorter than minSpan and no longer
/// than maxSpan; the triangle at least minArea (so not three points in a line); nothing across any
/// of the three edges or anywhere inside the triangle (a fan of test lines covers the inside); and
/// the net not lying flat against a surface. The reason a spot is refused is shown on screen (Problem).
///
/// Points already placed are re-checked every frame and again on the final click: each remembers
/// its spot on the object it was placed on, and if that object was disabled, destroyed or moved
/// (more than 2 cm), that point and the ones after it are dropped and must be placed again. On the
/// final click all three points must also still be within reach of the spider.
/// The finished net is woven in over weaveTime and catches nothing until it is done.
public class WebBuilder : MonoBehaviour
{
    [Tooltip("The spider: reach and line of sight are measured from here. Defaults to this transform.")]
    public Transform origin;
    [Tooltip("The view whose centre aims. Defaults to Camera.main.")]
    public Camera view;
    public float reach = 7f;
    public float minSpan = 0.8f, maxSpan = 6f;
    [Tooltip("Smallest net area (m²). Stops nets from three points almost in a line.")]
    public float minArea = 0.6f;
    [Tooltip("What a net can be attached to. Layer 2 (the spider, flies) never counts.")]
    public LayerMask anchorSurfaces = ~(1 << 2);

    [Header("Nets")]
    [Tooltip("Most nets at once; making one more removes the oldest (its flies go free).")]
    public int maxWebs = 4;
    public float weaveTime = 0.6f;
    public int netCapacity = 3;
    [Tooltip("Seconds a fly struggles in a player net before breaking free (0 = never).")]
    public float netEscapeTime = 12f;
    [Tooltip("Optional: nets only catch flies of this volume.")]
    public FlightVolume netScope;
    public Material strandMaterial;
    [Tooltip("Remove all player nets when the level is reset (R).")]
    public bool clearWebsOnReset = true;
    [Tooltip("Preview strand width and point marker size (world units). Raise them in big levels so the preview reads.")]
    public float previewWidth = 0.02f, markerSize = 0.12f;
    public bool showHelp = true;

    public bool Building { get; private set; }
    public int PointCount => count;
    /// Why the spot under the reticle can't take the next point ("" when it can).
    public string Problem { get; private set; } = "";
    public bool CandidateValid { get; private set; }
    /// Set when placed points had to be dropped (their surface moved or went away); cleared by the next placement.
    public string Notice => dropped;
    public IReadOnlyList<SpiderNet> Webs => webs;

    public event Action<SpiderNet> WebCreated;

    const float Lift = 0.06f;        // strands are tested this far off their surfaces
    readonly Vector3[] points = new Vector3[3];
    readonly Vector3[] normals = new Vector3[3];
    readonly Transform[] supports = new Transform[3];
    readonly Vector3[] localPoints = new Vector3[3];
    string dropped = "";
    readonly Vector3[] linePoints = new Vector3[4];
    readonly List<SpiderNet> webs = new List<SpiderNet>();
    int count, made;
    bool lastAim, blockUntilRelease;
    Vector3 candidate, candidateNormal;
    Transform candidateSupport;
    LineRenderer previewLine;
    Transform[] markers;
    Transform previewRoot;

    void OnEnable()
    {
        TraversalLab.EscapeHandler = HandleEscape;
        TraversalLab.ResetPerformed += OnLevelReset;
    }

    void OnDisable()
    {
        if (TraversalLab.EscapeHandler == HandleEscape) TraversalLab.EscapeHandler = null;
        TraversalLab.ResetPerformed -= OnLevelReset;
        Cancel();
        TraversalLab.BlockShots = false;
    }

    void OnDestroy() { if (previewRoot) Destroy(previewRoot.gameObject); }

    void Update()
    {
        TraversalInput input = TraversalLab.Raw;
        if (input.buildPressed) { if (Building) Cancel(); else Begin(); }

        if (!input.fireHeld) blockUntilRelease = false;
        TraversalLab.BlockShots = Building || blockUntilRelease;

        if (!Building) { lastAim = input.aimHeld; return; }

        // RMB: take back the last point.
        if (input.aimHeld && !lastAim && count > 0) count--;
        lastAim = input.aimHeld;

        RecheckPlacedPoints();
        CandidateValid = Probe();
        if (input.firePressed && CandidateValid)
        {
            points[count] = candidate; normals[count] = candidateNormal; supports[count] = candidateSupport;
            localPoints[count] = candidateSupport.InverseTransformPoint(candidate);
            count++;
            dropped = "";
            if (count == 3)
            {
                // Final check of the whole net, then make it (or drop back if it no longer holds).
                RecheckPlacedPoints();
                if (count == 3 && WholeNetProblem() is string problem && problem.Length == 0) Finish();
                else if (count == 3) { count = 2; Problem = WholeNetProblem(); }
            }
        }
        if (Building) DrawPreview();
    }

    public void Begin()
    {
        Building = true;
        count = 0;
        Problem = dropped = "";
        EnsurePreview();
    }

    /// Leaves build mode and drops any points placed (no net is made).
    public void Cancel()
    {
        Building = false;
        count = 0;
        Problem = "";
        CandidateValid = false;
        if (previewRoot) previewRoot.gameObject.SetActive(false);
    }

    /// Removes every player net (their flies break free).
    public void ClearWebs()
    {
        foreach (var net in webs.ToArray()) if (net) net.Break("cleared");
        webs.Clear();
    }

    bool HandleEscape()
    {
        if (!Building) return false;
        Cancel();
        return true;
    }

    void OnLevelReset()
    {
        Cancel();
        if (clearWebsOnReset) ClearWebs();
    }

    /// Drops placed points whose support is gone or has moved (and every point after them).
    void RecheckPlacedPoints()
    {
        for (int i = 0; i < count; i++)
        {
            Transform support = supports[i];
            bool gone = !support || !support.gameObject.activeInHierarchy;
            if (gone || (support.TransformPoint(localPoints[i]) - points[i]).sqrMagnitude > 0.0004f)
            {
                dropped = $"Point {i + 1}'s surface {(gone ? "is gone" : "moved")}: place it again";
                count = i;
                return;
            }
        }
    }

    /// Everything about the three placed points together: reach, spans, area, edges, inside, centre.
    string WholeNetProblem()
    {
        Transform from = origin ? origin : transform;
        for (int i = 0; i < 3; i++)
            if (Vector3.Distance(from.position, points[i]) > reach) return $"Point {i + 1} is now out of reach";
        return TriangleProblem(points[0], normals[0], points[1], normals[1], points[2], normals[2]);
    }

    string TriangleProblem(Vector3 a, Vector3 na, Vector3 b, Vector3 nb, Vector3 c, Vector3 nc)
    {
        float ab = Vector3.Distance(a, b), bc = Vector3.Distance(b, c), ca = Vector3.Distance(c, a);
        if (Mathf.Min(ab, Mathf.Min(bc, ca)) < minSpan) return $"Strands too short (min {minSpan:0.0} m)";
        if (Mathf.Max(ab, Mathf.Max(bc, ca)) > maxSpan) return $"Strands too long (max {maxSpan:0.0} m)";
        float area = Vector3.Cross(b - a, c - a).magnitude * 0.5f;
        if (area < minArea) return $"Too thin: the points are almost in a line (area {area:0.00} < {minArea:0.0} m²)";
        if (Blocked(a, na, b, nb) || Blocked(b, nb, c, nc) || Blocked(c, nc, a, na)) return "Something is in the way of a strand";
        Vector3 centre = (a + b + c) / 3f;
        if (Physics.CheckSphere(centre, 0.1f, anchorSurfaces, QueryTriggerInteraction.Ignore)) return "The net would lie against a surface";
        if (InsideBlocked(a + na * Lift, b + nb * Lift, c + nc * Lift)) return "Something is in the way inside the net";
        return "";
    }

    /// A fan of test lines from two corners across to the opposite edges: anything solid crossing
    /// the inside of the triangle (not just its centre) hits one of them.
    bool InsideBlocked(Vector3 a, Vector3 b, Vector3 c)
    {
        const int lines = 12;
        for (int i = 1; i < lines; i++)
        {
            float f = i / (float)lines;
            if (Physics.Linecast(c, Vector3.Lerp(a, b, f), anchorSurfaces, QueryTriggerInteraction.Ignore)) return true;
            if (Physics.Linecast(a, Vector3.Lerp(b, c, f), anchorSurfaces, QueryTriggerInteraction.Ignore)) return true;
        }
        return false;
    }

    /// Checks the spot under the reticle as the next point. Sets candidate and Problem.
    bool Probe()
    {
        Camera cam = view ? view : Camera.main;
        Transform from = origin ? origin : transform;
        Problem = "";
        candidateSupport = null;
        if (!cam) { Problem = "No camera"; return false; }

        // Look well past reach, so a far surface is reported as too far rather than as nothing.
        float range = Vector3.Distance(cam.transform.position, from.position) + reach + 30f;
        if (!Physics.Raycast(cam.transform.position, cam.transform.forward, out RaycastHit hit, range, anchorSurfaces, QueryTriggerInteraction.Ignore))
        { Problem = "Aim at a solid surface"; return false; }
        candidate = hit.point; candidateNormal = hit.normal; candidateSupport = hit.collider.transform;

        if (Vector3.Distance(from.position, candidate) > reach) { Problem = $"Too far from the spider (reach {reach:0} m)"; return false; }
        if (Physics.Linecast(from.position, candidate + candidateNormal * Lift, anchorSurfaces, QueryTriggerInteraction.Ignore))
        { Problem = "The spider can't see that spot"; return false; }

        for (int i = 0; i < count; i++)
        {
            float d = Vector3.Distance(points[i], candidate);
            if (d < minSpan) { Problem = $"Too close to point {i + 1} (min {minSpan:0.0} m)"; return false; }
            if (d > maxSpan) { Problem = $"Too far from point {i + 1} (max {maxSpan:0.0} m)"; return false; }
        }
        if (count >= 1 && Blocked(points[count - 1], normals[count - 1], candidate, candidateNormal))
        { Problem = "Something is in the way of that strand"; return false; }

        if (count == 2)
        {
            Problem = TriangleProblem(points[0], normals[0], points[1], normals[1], candidate, candidateNormal);
            if (Problem.Length > 0) return false;
        }
        return true;
    }

    bool Blocked(Vector3 a, Vector3 na, Vector3 b, Vector3 nb) =>
        Physics.Linecast(a + na * Lift, b + nb * Lift, anchorSurfaces, QueryTriggerInteraction.Ignore) ||
        Physics.Linecast(b + nb * Lift, a + na * Lift, anchorSurfaces, QueryTriggerInteraction.Ignore);


    void Finish()
    {
        made++;
        var go = new GameObject($"Spider Net {made}");
        go.SetActive(false);
        var trap = go.AddComponent<WebTrap>();
        var net = go.AddComponent<SpiderNet>();
        net.Attach(supports, points);
        Vector3 la = go.transform.InverseTransformPoint(points[0]), lb = go.transform.InverseTransformPoint(points[1]), lc = go.transform.InverseTransformPoint(points[2]);
        trap.shape = WebTrap.Shape.Triangle;
        trap.cornerA = la; trap.cornerB = lb; trap.cornerC = lc;
        trap.capacity = netCapacity;
        trap.escapeTime = netEscapeTime;
        trap.scope = netScope;
        trap.strandMaterial = strandMaterial;
        go.SetActive(true);
        trap.Weave(weaveTime);
        webs.RemoveAll(w => !w);
        webs.Add(net);
        net.Broken += n => webs.Remove(n);
        while (webs.Count > Mathf.Max(1, maxWebs)) webs[0].Break("too many nets");

        count = 0;
        Building = false;
        blockUntilRelease = true; // the finishing click must not also fire a line
        if (previewRoot) previewRoot.gameObject.SetActive(false);
        WebCreated?.Invoke(net);
    }

    /// Makes a net straight away between three points (each held by a support transform), skipping the
    /// placement rules — for scripted or guided spots in a level. Returns the net.
    public SpiderNet BuildNetNow(Vector3[] at, Transform[] heldBy)
    {
        if (at == null || heldBy == null || at.Length < 3 || heldBy.Length < 3) return null;
        Cancel();
        for (int i = 0; i < 3; i++)
        {
            points[i] = at[i]; supports[i] = heldBy[i];
            normals[i] = Vector3.up; localPoints[i] = heldBy[i].InverseTransformPoint(at[i]);
        }
        count = 3;
        Finish();
        return webs.Count > 0 ? webs[webs.Count - 1] : null;
    }

    // ---------- preview (made once, reused) ----------

    void EnsurePreview()
    {
        if (!previewRoot)
        {
            previewRoot = new GameObject("Web Builder Preview").transform;
            previewRoot.gameObject.layer = 2;
            previewLine = previewRoot.gameObject.AddComponent<LineRenderer>();
            previewLine.useWorldSpace = true;
            previewLine.widthMultiplier = previewWidth;
            previewLine.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
            previewLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            markers = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                var m = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                m.name = i < 3 ? $"Point {i + 1}" : "Candidate";
                Destroy(m.GetComponent<Collider>());
                m.layer = 2;
                m.transform.SetParent(previewRoot, false);
                m.transform.localScale = Vector3.one * markerSize;
                m.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Sprites/Default"));
                markers[i] = m.transform;
            }
        }
        previewRoot.gameObject.SetActive(true);
    }

    void DrawPreview()
    {
        Color colour = CandidateValid ? new Color(0.6f, 1f, 0.7f, 0.9f) : new Color(1f, 0.35f, 0.3f, 0.9f);
        previewLine.startColor = previewLine.endColor = colour;
        previewLine.sharedMaterial.color = Color.white;
        int n = 0;
        for (int i = 0; i < count; i++) linePoints[n++] = points[i];
        bool showCandidate = candidateSupport != null;
        if (showCandidate) linePoints[n++] = candidate;
        if (showCandidate && count == 2) linePoints[n++] = points[0]; // closing strand
        previewLine.positionCount = n;
        previewLine.SetPositions(linePoints);
        for (int i = 0; i < 3; i++)
        {
            markers[i].gameObject.SetActive(i < count);
            if (i < count) markers[i].position = points[i];
        }
        markers[3].gameObject.SetActive(showCandidate);
        if (showCandidate) markers[3].position = candidate;
        for (int i = 0; i < 3; i++) markers[i].GetComponent<Renderer>().sharedMaterial.color = new Color(0.55f, 0.85f, 1f);
        markers[3].GetComponent<Renderer>().sharedMaterial.color = colour;
    }

    void OnGUI()
    {
        if (!Building || !showHelp) return;
        var style = new GUIStyle(GUI.skin.label) { fontSize = 18, richText = true, alignment = TextAnchor.UpperCenter };
        string text = $"<b>BUILD NET</b>  point {Mathf.Min(count + 1, 3)} of 3   (aim the cross at a wall, frame or object)\n" +
                      (CandidateValid ? "<color=#99ffb3>GREEN: OK, click LMB to place a point here</color>" : "<color=#ff8866>RED: can't place here</color>") +
                      "\nLMB place · RMB undo last · B / Esc cancel";
        if (dropped.Length > 0) text += $"\n<color=#ffcc66>{dropped}</color>";
        if (!CandidateValid && Problem.Length > 0) text += $"\n<color=#ff8866>{Problem}</color>";
        GUI.Label(new Rect(Screen.width * 0.5f - 400f, Screen.height * 0.10f, 800f, 120f), text, style);
        // Reticle.
        float s = 16f, cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
        GUI.color = CandidateValid ? new Color(0.6f, 1f, 0.7f) : new Color(1f, 0.4f, 0.35f);
        GUI.DrawTexture(new Rect(cx - s, cy - 1f, s * 2f, 2f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(cx - 1f, cy - s, 2f, s * 2f), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }
}
