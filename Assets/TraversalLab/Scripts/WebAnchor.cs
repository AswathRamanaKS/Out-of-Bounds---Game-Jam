using System.Collections.Generic;
using UnityEngine;

/// A glowing point that web aim snaps to. Its up axis points away from the surface it sits on.
public class WebAnchor : MonoBehaviour
{
    public static readonly List<WebAnchor> All = new List<WebAnchor>();

    public Transform glow;
    public bool Highlighted { get; set; }
    Vector3 glowScale = Vector3.one;

    void Awake() { if (glow) glowScale = glow.localScale; }
    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void Update()
    {
        if (!glow) return;
        float pulse = Highlighted ? 1.45f + 0.15f * Mathf.Sin(Time.unscaledTime * 10f) : 1f;
        glow.localScale = glowScale * pulse;
    }
}
