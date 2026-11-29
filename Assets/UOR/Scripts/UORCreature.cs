using UnityEngine;

/// Shared bits for the garden creatures: animation by state name, seeing and catching the spider.
/// Sizes are given in house metres and multiplied by `scale` (the world scale of the level).
public abstract class UORCreature : MonoBehaviour
{
    public Animator animator;
    public float scale = 20f;
    public string displayName = "creature";
    [Tooltip("Layers that block sight and that creatures stand on (everything but Ignore Raycast).")]
    public LayerMask solidMask = ~(1 << 2);

    protected UORGame game;
    protected Vector3 homePos;
    protected Quaternion homeRot;
    string current;

    protected virtual void Awake()
    {
        if (!animator) animator = GetComponentInChildren<Animator>();
        homePos = transform.position;
        homeRot = transform.rotation;
    }

    protected virtual void Start()
    {
        game = UORGame.Instance;
        Play(IdleState, 0f, true);
    }

    protected abstract string IdleState { get; }

    public virtual void ResetCreature()
    {
        transform.SetPositionAndRotation(homePos, homeRot);
        Play(IdleState, 0f, true);
    }

    public void Play(string state, float fade = 0.15f, bool restart = false)
    {
        if (!animator || !animator.runtimeAnimatorController) return;
        if (!restart && current == state) return;
        current = state;
        animator.CrossFadeInFixedTime(state, fade, 0, 0f);
    }

    protected float M(float houseMetres) => houseMetres * scale;
    protected bool HasSpider => game && game.spider && !game.Respawning;
    protected Vector3 SpiderPos => game ? game.SpiderPos : Vector3.zero;
    protected float DistTo(Vector3 p) => Vector3.Distance(p, SpiderPos);

    /// Crawling spiders are hard to notice, sprinting ones easy.
    protected float Noticed(float range)
    {
        if (!HasSpider) return 0f;
        if (game.spider.IsCrawling) return range * 0.5f;
        if (game.spider.IsSprinting) return range * 1.3f;
        return range;
    }

    protected bool CanSee(Vector3 eye, float range)
    {
        if (!HasSpider) return false;
        Vector3 to = SpiderPos - eye;
        float d = to.magnitude;
        if (d > Noticed(range)) return false;
        if (d < 0.01f) return true;
        return !Physics.Raycast(eye, to / d, d - 0.4f, solidMask, QueryTriggerInteraction.Ignore);
    }

    protected bool TryCatch(Vector3 point, float radius)
    {
        if (!HasSpider || DistTo(point) > radius) return false;
        game.Caught(displayName);
        return true;
    }

    protected void TurnTowards(Vector3 target, Vector3 up, float degreesPerSecond)
    {
        Vector3 d = Vector3.ProjectOnPlane(target - transform.position, up);
        if (d.sqrMagnitude < 1e-6f) return;
        var goal = Quaternion.LookRotation(d, up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, degreesPerSecond * Time.deltaTime);
    }

    protected float AngleTo(Vector3 target, Vector3 up)
    {
        Vector3 d = Vector3.ProjectOnPlane(target - transform.position, up);
        return d.sqrMagnitude < 1e-6f ? 0f : Vector3.Angle(Vector3.ProjectOnPlane(transform.forward, up), d);
    }

    /// Nearest surface around a point (used to find which wall/ceiling a creature clings to).
    protected bool NearestSurface(Vector3 p, float search, out Vector3 point, out Vector3 normal)
    {
        point = p; normal = Vector3.up;
        float best = float.MaxValue; bool found = false;
        Vector3[] dirs = { Vector3.down, Vector3.up, Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
        foreach (var d in dirs)
        {
            if (Physics.Raycast(p - d * search * 0.5f, d, out RaycastHit hit, search * 1.5f, solidMask, QueryTriggerInteraction.Ignore))
            {
                float dist = Vector3.Distance(hit.point, p);
                if (dist < best) { best = dist; point = hit.point; normal = hit.normal; found = true; }
            }
        }
        return found;
    }
}
