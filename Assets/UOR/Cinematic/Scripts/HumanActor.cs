using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// Drives the intro human: blends the Human.fbx clips through a small PlayableGraph (manual clip times, so any
/// clip can loop or be held), walks along paths, and layers cheap procedural tweaks on top in LateUpdate
/// (tired slump, two-bone arm reaches, head look). No allocations per frame.
public class HumanActor : MonoBehaviour
{
    public enum Clip { Walk, Idle, PushDoor, SitDown, SitIdle, LookAround }

    public Animator animator;
    [Tooltip("In Clip enum order: Walk, Idle, PushDoor, SitDown, SitIdle, LookAround.")]
    public AnimationClip[] clips = new AnimationClip[6];
    public Renderer body;
    [Tooltip("World units the walk clip covers per second at speed 1 (feet planted).")]
    public float walkUnitsPerSecond = 26f;
    public float floorY = 0.5f;

    [Header("Bones")]
    public Transform spine, chest, neck, head;
    public Transform upperArmR, forearmR, handR, upperArmL, forearmL, handL;

    [Header("Procedural layers (driven by the director)")]
    [Range(0, 1)] public float slump = 0.6f;
    public Vector3 reachTargetR, reachPoleR;
    [Range(0, 1)] public float reachWeightR;
    public Vector3 reachTargetL, reachPoleL;
    [Range(0, 1)] public float reachWeightL;
    public Vector3 lookTarget;
    [Range(0, 1)] public float lookWeight;

    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    AnimationClipPlayable[] playables;
    readonly float[] weight = new float[6], target = new float[6], time = new float[6], speed = new float[6], fadeRate = new float[6];
    readonly bool[] loop = new bool[6];
    MaterialPropertyBlock block;
    static readonly int RevealId = Shader.PropertyToID("_Reveal");

    public float Reveal { get; private set; }
    public bool Ready => graph.IsValid();

    void OnEnable() => Build();

    void OnDisable()
    {
        if (graph.IsValid()) graph.Destroy();
    }

    void Build()
    {
        if (graph.IsValid() || !animator) return;
        animator.applyRootMotion = false;
        graph = PlayableGraph.Create("HumanActor");
        graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        mixer = AnimationMixerPlayable.Create(graph, clips.Length);
        playables = new AnimationClipPlayable[clips.Length];
        for (int i = 0; i < clips.Length; i++)
        {
            playables[i] = AnimationClipPlayable.Create(graph, clips[i]);
            playables[i].SetApplyFootIK(false);
            playables[i].Pause(); // time is set by hand every frame
            graph.Connect(playables[i], 0, mixer, i);
            mixer.SetInputWeight(i, 0f);
        }
        var output = AnimationPlayableOutput.Create(graph, "Human", animator);
        output.SetSourcePlayable(mixer);
        graph.Play();
        Play(Clip.Idle, 0f);
    }

    /// Crossfade to a clip. fade 0 snaps.
    public void Play(Clip clip, float fade, float playSpeed = 1f, bool looping = true, float startTime = 0f)
    {
        int c = (int)clip;
        for (int i = 0; i < target.Length; i++)
        {
            target[i] = i == c ? 1f : 0f;
            fadeRate[i] = fade > 0f ? 1f / fade : 1e6f;
        }
        if (weight[c] < 0.01f || !looping) time[c] = startTime;
        speed[c] = playSpeed;
        loop[c] = looping;
    }

    public float ClipLength(Clip clip) => clips[(int)clip] ? clips[(int)clip].length : 1f;

    public void SetReveal(float value)
    {
        Reveal = Mathf.Clamp01(value);
        if (!body) return;
        block ??= new MaterialPropertyBlock();
        body.GetPropertyBlock(block);
        block.SetFloat(RevealId, Reveal);
        body.SetPropertyBlock(block);
    }

    public void Place(Vector3 position, float yaw)
    {
        position.y = floorY;
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
    }

    public void FaceTowards(Vector3 point, float degreesPerSecond)
    {
        Vector3 d = point - transform.position; d.y = 0f;
        if (d.sqrMagnitude < 1e-4f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), degreesPerSecond * Time.deltaTime);
    }

    void Update()
    {
        if (!graph.IsValid()) return;
        float dt = Time.deltaTime;
        for (int i = 0; i < playables.Length; i++)
        {
            weight[i] = Mathf.MoveTowards(weight[i], target[i], fadeRate[i] * dt);
            if (weight[i] <= 0f && target[i] <= 0f) { mixer.SetInputWeight(i, 0f); continue; }
            float len = clips[i] ? clips[i].length : 1f;
            time[i] += dt * speed[i];
            float t = loop[i] ? Mathf.Repeat(time[i], len) : Mathf.Min(time[i], len - 0.001f);
            playables[i].SetTime(t);
            mixer.SetInputWeight(i, weight[i]);
        }
    }

    void LateUpdate()
    {
        if (!graph.IsValid()) return;
        // Tired posture: shoulders forward, head a little low.
        if (slump > 0f)
        {
            if (spine) spine.rotation = Quaternion.AngleAxis(6f * slump, transform.right) * spine.rotation;
            if (chest) chest.rotation = Quaternion.AngleAxis(7f * slump, transform.right) * chest.rotation;
            if (head) head.rotation = Quaternion.AngleAxis(8f * slump * (1f - lookWeight), transform.right) * head.rotation;
        }
        if (lookWeight > 0f && head)
        {
            Vector3 to = lookTarget - head.position;
            Vector3 flat = Vector3.ProjectOnPlane(to, Vector3.up);
            Vector3 fwd = transform.forward;
            float yaw = Mathf.Clamp(Vector3.SignedAngle(fwd, flat, Vector3.up), -70f, 70f) * lookWeight;
            if (neck) neck.rotation = Quaternion.AngleAxis(yaw * 0.4f, Vector3.up) * neck.rotation;
            head.rotation = Quaternion.AngleAxis(yaw * 0.6f, Vector3.up) * head.rotation;
        }
        TwoBone(upperArmR, forearmR, handR, reachTargetR, reachPoleR, reachWeightR);
        TwoBone(upperArmL, forearmL, handL, reachTargetL, reachPoleL, reachWeightL);
    }

    /// Aims a two-bone limb (a-b-c) at target, elbow bending toward pole, blended by w.
    static void TwoBone(Transform a, Transform b, Transform c, Vector3 target, Vector3 pole, float w)
    {
        if (w <= 0f || !a || !b || !c) return;
        Quaternion a0 = a.rotation, b0 = b.rotation;
        Vector3 A = a.position, B = b.position, C = c.position;
        float lab = Vector3.Distance(A, B), lbc = Vector3.Distance(B, C);
        Vector3 toT = target - A;
        float lat = Mathf.Clamp(toT.magnitude, 0.05f * (lab + lbc), (lab + lbc) * 0.999f);
        Vector3 n = toT.normalized;
        Vector3 p = Vector3.ProjectOnPlane(pole - A, n);
        if (p.sqrMagnitude < 1e-6f) p = Vector3.ProjectOnPlane(B - A, n);
        Vector3 u = p.normalized;
        float cosA = Mathf.Clamp((lab * lab + lat * lat - lbc * lbc) / (2f * lab * lat), -1f, 1f);
        float alpha = Mathf.Acos(cosA);
        Vector3 elbow = A + n * (lab * Mathf.Cos(alpha)) + u * (lab * Mathf.Sin(alpha));
        a.rotation = Quaternion.FromToRotation(B - A, elbow - A) * a.rotation;
        Vector3 hand = A + n * lat;
        b.rotation = Quaternion.FromToRotation(c.position - b.position, hand - b.position) * b.rotation;
        if (w < 1f)
        {
            Quaternion a1 = a.rotation, b1 = b.rotation;
            a.rotation = Quaternion.Slerp(a0, a1, w);
            b.rotation = Quaternion.Slerp(b0, b1, w);
        }
    }
}
