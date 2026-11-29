using System.Collections.Generic;
using UnityEngine;

/// Put this on anything flies should be afraid of (the player spider). The scare radius grows with
/// speed: crawling up slowly gets much closer than sprinting.
public class FlyThreat : MonoBehaviour
{
    public static readonly List<FlyThreat> All = new List<FlyThreat>();

    [Tooltip("Scare radius when still, and at full speed.")]
    public float stillRadius = 2.2f, fastRadius = 8f;
    [Tooltip("Speed (m/s) that counts as full speed.")]
    public float fastSpeed = 4.8f;
    [Tooltip("Scare radius multiplier while the spider crawls.")]
    public float crawlFactor = 0.6f;
    [Tooltip("Optional: read speed and crawling from the traversal controller. Otherwise speed comes from movement.")]
    public SpiderTraversal spider;
    [Tooltip("Only scares flies of this volume. Empty = scares every fly (the usual case for the player).")]
    public FlightVolume scope;

    public float Radius { get; private set; }
    public Vector3 Position => transform.position;

    Vector3 lastPosition;
    float speed;

    void OnEnable() { All.Add(this); lastPosition = transform.position; Radius = stillRadius; }
    void OnDisable() => All.Remove(this);

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        float measured = spider ? spider.Velocity.magnitude : (transform.position - lastPosition).magnitude / dt;
        lastPosition = transform.position;
        speed = Mathf.Lerp(speed, measured, 1f - Mathf.Exp(-8f * dt));
        Radius = Mathf.Lerp(stillRadius, fastRadius, speed / fastSpeed);
        if (spider && spider.IsCrawling) Radius *= crawlFactor;
    }
}
