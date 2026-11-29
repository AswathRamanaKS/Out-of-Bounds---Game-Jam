using System;
using UnityEngine;

/// A triangular net the player built (see WebBuilder). It owns a triangle-shaped WebTrap, so it
/// catches, holds, lets go and gets harvested exactly like any other web.
///
/// Attachment: each corner remembers its spot on the object it was attached to. Every frame the
/// corners are re-read from those objects:
///   - if they moved together (a moving platform carrying all three, say) the net follows;
///   - if one moved on its own and the strands would stretch or sag by more than `stretchTolerance`,
///     or a support was disabled or destroyed, the net breaks: its flies break free (FlyEscaped)
///     and it disappears. Breaking is the documented choice; nets are never silently deformed.
[DefaultExecutionOrder(-10)] // moves before the web places its caught flies
public class SpiderNet : MonoBehaviour
{
    [Tooltip("How much any strand may change length (metres) before the net breaks.")]
    public float stretchTolerance = 0.05f;

    public WebTrap Trap { get; private set; }
    public bool IsBroken { get; private set; }
    public string BreakReason { get; private set; }
    public event Action<SpiderNet> Broken;

    readonly Transform[] supports = new Transform[3];
    readonly Vector3[] localPoints = new Vector3[3];
    readonly Vector3[] world = new Vector3[3];
    readonly float[] spans = new float[3];

    /// Sets up the net between three world points, each held by a support transform.
    public void Attach(Transform[] onto, Vector3[] points)
    {
        for (int i = 0; i < 3; i++)
        {
            supports[i] = onto[i];
            localPoints[i] = onto[i].InverseTransformPoint(points[i]);
            world[i] = points[i];
        }
        for (int i = 0; i < 3; i++) spans[i] = Vector3.Distance(points[i], points[(i + 1) % 3]);
        transform.SetPositionAndRotation(Centre(points[0], points[1], points[2]), Frame(points[0], points[1], points[2]));
    }

    /// Where a net between three points sits: centre at the middle, facing along the triangle's normal,
    /// local X along the first edge. Both the builder and the net use this, so corners stay put.
    public static Vector3 Centre(Vector3 a, Vector3 b, Vector3 c) => (a + b + c) / 3f;

    public static Quaternion Frame(Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 right = (b - a).normalized;
        Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
        return Quaternion.LookRotation(normal, Vector3.Cross(normal, right));
    }

    void Awake() => Trap = GetComponent<WebTrap>();

    void LateUpdate()
    {
        if (IsBroken) return;
        for (int i = 0; i < 3; i++)
        {
            if (!supports[i] || !supports[i].gameObject.activeInHierarchy) { Break("a support is gone"); return; }
            world[i] = supports[i].TransformPoint(localPoints[i]);
        }
        for (int i = 0; i < 3; i++)
            if (Mathf.Abs(Vector3.Distance(world[i], world[(i + 1) % 3]) - spans[i]) > stretchTolerance) { Break("pulled apart"); return; }
        transform.SetPositionAndRotation(Centre(world[0], world[1], world[2]), Frame(world[0], world[1], world[2]));
    }

    /// Lets the flies go and removes the net.
    public void Break(string reason)
    {
        if (IsBroken) return;
        IsBroken = true;
        BreakReason = reason;
        if (Trap) Trap.ReleaseAll();
        Broken?.Invoke(this);
        Destroy(gameObject);
    }
}
