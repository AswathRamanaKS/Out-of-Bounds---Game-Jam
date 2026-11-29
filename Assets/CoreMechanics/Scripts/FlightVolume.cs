using UnityEngine;

/// An axis-aligned box that flies stay inside. Place it in the scene and scale it with `size`.
public class FlightVolume : MonoBehaviour
{
    public Vector3 size = new Vector3(20f, 5f, 20f);

    public Bounds Bounds => new Bounds(transform.position, size);

    public bool Contains(Vector3 point, float margin = 0f)
    {
        Bounds b = Bounds;
        b.Expand(-2f * margin);
        return b.Contains(point);
    }

    /// A random point at least `margin` inside the box.
    public Vector3 RandomPoint(float margin = 0.5f)
    {
        Bounds b = Bounds;
        Vector3 half = Vector3.Max(b.extents - Vector3.one * margin, Vector3.zero);
        return b.center + Vector3.Scale(half, new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)));
    }

    /// Direction back toward the inside, stronger the further past the margin the point is (zero when well inside).
    public Vector3 ReturnForce(Vector3 point, float margin)
    {
        Bounds b = Bounds;
        Vector3 min = b.min + Vector3.one * margin, max = b.max - Vector3.one * margin;
        Vector3 force = Vector3.zero;
        for (int i = 0; i < 3; i++)
        {
            if (point[i] < min[i]) force[i] = (min[i] - point[i]) / margin;
            else if (point[i] > max[i]) force[i] = (max[i] - point[i]) / margin;
        }
        return force;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.35f);
        Gizmos.DrawWireCube(transform.position, size);
    }
}
