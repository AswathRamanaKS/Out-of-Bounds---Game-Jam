using System.Collections;
using UnityEngine;

/// Garden level flow: objective, the kitchen-window checkpoint, and getting caught (respawn at the last checkpoint).
/// After the window: explore the house to the front entrance, which plays the human intro (night falls),
/// then build a web by the living-room window, where the TV light draws insects.
public class UORGame : MonoBehaviour
{
    public static UORGame Instance { get; private set; }

    public TraversalLab lab;
    public SpiderTraversal spider;
    [Tooltip("TraversalLab.startPoint points here; moved to the kitchen when the window is reached.")]
    public Transform respawn;
    public Transform windowGoal;
    public float goalRadius = 2.5f;
    public Transform kitchenSpawn;

    [Header("House: entrance -> human intro -> web by the window")]
    public Transform entranceGoal;
    public float entranceRadius = 9f;
    public HumanIntroCinematic intro;
    public Transform webGoal;

    public bool ReachedWindow { get; private set; }
    public bool ReachedEntrance { get; private set; }
    public bool WebObjective { get; private set; }
    public int Catches { get; private set; }
    public bool Respawning { get; private set; }

    string message;
    float messageUntil, startTime, finishTime = -1f, caughtLock;
    GUIStyle big, small;

    void Awake() { Instance = this; }

    void Start()
    {
        startTime = Time.time;
        Show("Find a way into the house.\nThe kitchen window is broken...", 6f);
        if (intro) intro.Finished += OnIntroFinished;
    }

    public Vector3 SpiderPos => spider ? spider.transform.position : new Vector3(0f, -9999f, 0f);
    public bool CanBeCaught => spider && !Respawning && Time.time > caughtLock && !TraversalLab.Paused && !HumanIntroCinematic.Playing;

    void Update()
    {
        if (!ReachedWindow && windowGoal && spider && Vector3.Distance(SpiderPos, windowGoal.position) < goalRadius)
            ReachWindow();
        else if (ReachedWindow && !ReachedEntrance && entranceGoal && spider && Vector3.Distance(SpiderPos, entranceGoal.position) < entranceRadius)
            ReachEntrance();
    }

    void ReachWindow()
    {
        ReachedWindow = true;
        finishTime = Time.time - startTime;
        if (kitchenSpawn && respawn) respawn.SetPositionAndRotation(kitchenSpawn.position, kitchenSpawn.rotation);
        Show("CHECKPOINT\nYou slipped into the kitchen!", 7f);
    }

    void ReachEntrance()
    {
        ReachedEntrance = true;
        if (intro && !HumanIntroCinematic.HasPlayed) intro.Play();
        else OnIntroFinished();
    }

    void OnIntroFinished()
    {
        WebObjective = true;
        caughtLock = Time.time + 2f;
        Show("Night. The TV glow will draw insects to the living room.\nBuild a web by the living-room window.", 7f);
    }

    public void Caught(string by)
    {
        if (!CanBeCaught) return;
        Catches++;
        StartCoroutine(Respawn(by));
    }

    IEnumerator Respawn(string by)
    {
        Respawning = true;
        Show($"Caught by the {by}!", 2.2f);
        yield return new WaitForSeconds(1.0f);
        if (lab) lab.ResetSpider();
        foreach (var c in FindObjectsByType<UORCreature>(FindObjectsSortMode.None)) c.ResetCreature();
        caughtLock = Time.time + 2.0f;
        Respawning = false;
    }

    public void Show(string text, float seconds) { message = text; messageUntil = Time.time + seconds; }

    void OnGUI()
    {
        if (HumanIntroCinematic.Playing) return;
        if (big == null)
        {
            big = new GUIStyle(GUI.skin.label) { fontSize = 30, alignment = TextAnchor.MiddleCenter, richText = true, fontStyle = FontStyle.Bold };
            small = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.UpperCenter, richText = true };
        }
        float w = Screen.width;
        string goal = WebObjective
            ? $"<b>Goal:</b> build a web by the living-room window to catch insects drawn to the TV light  ·  caught {Catches}x"
            : ReachedWindow
            ? $"<b>Checkpoint reached</b>  ·  time {finishTime:0}s  ·  <b>Next:</b> explore the house — find the front entrance  ·  caught {Catches}x"
            : $"<b>Goal:</b> get in through the broken kitchen window  ·  caught {Catches}x";
        Shadowed(new Rect(0, Screen.height - 36, w, 30), goal, small);
        if (Time.time < messageUntil && !string.IsNullOrEmpty(message))
            Shadowed(new Rect(0, Screen.height * 0.32f, w, 110), message, big);
    }

    static void Shadowed(Rect r, string text, GUIStyle style)
    {
        var old = style.normal.textColor;
        style.normal.textColor = new Color(0, 0, 0, 0.7f);
        GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, style);
        style.normal.textColor = new Color(1f, 0.96f, 0.86f);
        GUI.Label(r, text, style);
        style.normal.textColor = old;
    }
}
