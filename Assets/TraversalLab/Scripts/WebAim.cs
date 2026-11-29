using UnityEngine;

/// Picks the web target under the screen centre (snapping to nearby anchors), draws the reticle,
/// the target marker and the silk line.
[DefaultExecutionOrder(100)]
public class WebAim : MonoBehaviour
{
    public struct Target
    {
        public bool valid;
        public Vector3 point, normal;
        public WebAnchor anchor;
    }

    public SpiderTraversal spider;
    public Camera viewCamera;
    [Tooltip("Where silk leaves the body (abdomen tip).")]
    public Transform spinneret;
    public LineRenderer line;
    public float range = 24f;
    [Tooltip("Anchors within this many degrees of the screen centre are snapped to (more while aiming).")]
    public float assistAngle = 9f, aimAssistAngle = 14f;
    public float surfaceRadius = 0.35f;
    public LayerMask surfaceMask = ~(1 << 2);
    public Color anchorColor = new Color(1f, 0.78f, 0.35f), surfaceColor = new Color(0.65f, 0.95f, 0.9f), idleColor = new Color(1f, 1f, 1f, 0.45f);

    public Target Current { get; private set; }
    public float LastMissTime { get; private set; } = -10f;

    Texture2D ring, dot;
    float shotTime = -10f;
    Vector3 missDirection;
    WebAnchor highlighted;

    void Awake()
    {
        ring = MakeRing(64, 0.78f);
        dot = MakeRing(32, 0f);
    }

    void LateUpdate()
    {
        if (!viewCamera || !spider) return;
        Current = FindTarget();
        if (highlighted && highlighted != Current.anchor) highlighted.Highlighted = false;
        highlighted = Current.anchor;
        if (highlighted) highlighted.Highlighted = true;
        DrawLine();
    }

    Target FindTarget()
    {
        Ray ray = viewCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 from = spinneret ? spinneret.position : spider.transform.position;
        float cone = TraversalLab.Current.aimHeld ? aimAssistAngle : assistAngle;

        Target best = default;
        float bestAngle = cone;
        foreach (var anchor in WebAnchor.All)
        {
            Vector3 p = anchor.transform.position;
            if ((p - from).sqrMagnitude > range * range) continue;
            float angle = Vector3.Angle(ray.direction, p - ray.origin);
            if (angle >= bestAngle) continue;
            Vector3 toward = (p - from).normalized;
            if (Physics.Linecast(from, p - toward * 0.3f, surfaceMask, QueryTriggerInteraction.Ignore)) continue;
            bestAngle = angle;
            best = new Target { valid = true, point = p, normal = anchor.transform.up, anchor = anchor };
        }
        if (best.valid) return best;

        // Any surface along the view, starting level with the spider so geometry behind it is ignored.
        float skip = Mathf.Max(0f, Vector3.Dot(spider.transform.position - ray.origin, ray.direction));
        Vector3 start = ray.origin + ray.direction * skip;
        if (Physics.SphereCast(start, surfaceRadius, ray.direction, out RaycastHit hit, range, surfaceMask, QueryTriggerInteraction.Ignore))
        {
            Vector3 point = hit.point;
            Vector3 normal = hit.normal;
            if (Physics.Linecast(from, point + normal * 0.05f, out RaycastHit blocked, surfaceMask, QueryTriggerInteraction.Ignore))
            { point = blocked.point; normal = blocked.normal; }
            float distance = Vector3.Distance(from, point);
            if (distance <= range && distance > 1.2f)
                return new Target { valid = true, point = point, normal = normal };
        }
        return default;
    }

    public void ShowShot() => shotTime = Time.time;

    public void ShowMiss()
    {
        LastMissTime = Time.time;
        missDirection = viewCamera ? viewCamera.transform.forward : spider.transform.forward;
    }

    void DrawLine()
    {
        if (!line) return;
        Vector3 from = spinneret ? spinneret.position : spider.transform.position;
        float sinceMiss = Time.time - LastMissTime;
        if (spider.LineVisible)
        {
            // The silk shoots out over a few frames, then stays taut to the anchor.
            float shot = Mathf.Clamp01((Time.time - shotTime) / 0.08f);
            line.enabled = true;
            line.startColor = line.endColor = surfaceColor;
            // Spinneret -> bends around geometry (nearest first) -> anchor.
            var wraps = spider.LineWraps;
            line.positionCount = wraps.Count + 2;
            line.SetPosition(0, from);
            for (int i = 0; i < wraps.Count; i++) line.SetPosition(i + 1, wraps[wraps.Count - 1 - i]);
            line.SetPosition(wraps.Count + 1, Vector3.Lerp(from, spider.LineAnchor, shot));
        }
        else if (sinceMiss < 0.3f)
        {
            // A miss: a short strand flicks out and falls back.
            float reach = Mathf.Sin(sinceMiss / 0.3f * Mathf.PI) * 6f;
            line.enabled = true;
            line.startColor = line.endColor = idleColor;
            line.positionCount = 2;
            line.SetPosition(0, from);
            line.SetPosition(1, from + missDirection * reach + Vector3.down * sinceMiss * 2f);
        }
        else line.enabled = false;
    }

    void OnGUI()
    {
        if (TraversalLab.BlockShots) return; // building a web: the builder draws its own reticle
        if (!viewCamera || TraversalLab.Paused) return;
        Target t = Current;
        Color color = t.valid ? (t.anchor ? anchorColor : surfaceColor) : idleColor;
        float size = TraversalLab.Current.aimHeld ? 30f : 18f;
        GUI.color = color;
        GUI.DrawTexture(new Rect(Screen.width * 0.5f - size * 0.5f, Screen.height * 0.5f - size * 0.5f, size, size), ring);
        if (t.valid)
        {
            Vector3 s = viewCamera.WorldToScreenPoint(t.point);
            if (s.z > 0f)
            {
                float m = t.anchor ? 16f : 9f;
                GUI.DrawTexture(new Rect(s.x - m * 0.5f, Screen.height - s.y - m * 0.5f, m, m), t.anchor ? ring : dot);
            }
        }
        GUI.color = Color.white;
    }

    static Texture2D MakeRing(int size, float inner)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                float a = Mathf.Clamp01((1f - d) * r) * Mathf.Clamp01((d - inner) * r);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        return tex;
    }
}
