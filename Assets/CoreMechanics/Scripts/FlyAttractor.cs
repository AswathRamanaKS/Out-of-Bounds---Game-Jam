using System.Collections.Generic;
using UnityEngine;

/// A place flies like to go (a lamp, food). If `perch` is on, flies may land on surfaces inside
/// the sphere and sit there for a while.
public class FlyAttractor : MonoBehaviour
{
    public static readonly List<FlyAttractor> All = new List<FlyAttractor>();

    public float radius = 1.5f;
    [Tooltip("How much more likely flies are to head here than to a random spot (0 = ignored).")]
    public float weight = 1f;
    public bool perch;
    [Tooltip("Only flies of this volume are drawn here. Empty = every fly.")]
    public FlightVolume scope;
    public LayerMask perchSurfaces = ~(1 << 2);

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public Vector3 RandomPoint() => transform.position + Random.insideUnitSphere * radius;

    /// Finds a spot on a surface inside the zone to land on.
    public bool TryFindPerch(out Vector3 point, out Vector3 normal)
    {
        for (int i = 0; i < 4; i++)
        {
            Vector3 from = transform.position + Random.insideUnitSphere * radius * 0.5f + Vector3.up * radius;
            if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, radius * 2.5f, perchSurfaces, QueryTriggerInteraction.Ignore))
            {
                point = hit.point; normal = hit.normal;
                return true;
            }
        }
        point = normal = Vector3.zero;
        return false;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = perch ? new Color(0.5f, 1f, 0.4f, 0.4f) : new Color(1f, 0.85f, 0.3f, 0.4f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
