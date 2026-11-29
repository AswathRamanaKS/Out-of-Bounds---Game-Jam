using System;
using UnityEngine;

/// Lets the player wrap up a trapped fly: stand near it, with a clear line of sight, and HOLD the
/// interact key (F by default; deliberately not E, which is rappel). Shows a prompt and a progress bar.
///
/// Progress always needs a fresh, unbroken hold of `holdTime` on the same fly capture. It resets when
/// the key is released, the target changes (another fly, or the same fly escaped and was caught
/// again), the target leaves reach or line of sight, or the harvester is disabled. After a harvest
/// the key must be released before the next one starts.
public class WebHarvester : MonoBehaviour
{
    [Tooltip("Where reach and line of sight are measured from (the spider). Defaults to this transform.")]
    public Transform origin;
    public float reach = 2f;
    public float holdTime = 0.8f;
    [Tooltip("Require a clear line from the origin to the fly (no harvesting through walls).")]
    public bool requireLineOfSight = true;
    [Tooltip("What blocks the line of sight. The spider and flies are on layer 2 (Ignore Raycast) and never block.")]
    public LayerMask sightBlockers = ~(1 << 2);
    public bool showPrompt = true;

    public FlyAgent Candidate { get; private set; }
    public float Progress { get; private set; }

    public event Action<FlyAgent> Harvested;

    int candidateCapture = -1;
    bool needsRelease;

    void OnDisable() => ResetProgress();

    /// Drops the current target and any progress (also call this on a level reset).
    public void ResetProgress()
    {
        Progress = 0f;
        Candidate = null;
        candidateCapture = -1;
    }

    void Update()
    {
        Vector3 from = (origin ? origin : transform).position;
        bool held = TraversalLab.Current.interactHeld;
        if (!held) needsRelease = false;

        // Keep the current target while it stays valid; otherwise pick the nearest valid one.
        bool keep = Candidate && Candidate.Capture == candidateCapture && IsValid(Candidate, from);
        if (!keep)
        {
            FlyAgent next = FindNearest(from);
            if (next != Candidate || (next && next.Capture != candidateCapture)) Progress = 0f;
            Candidate = next;
            candidateCapture = next ? next.Capture : -1;
        }

        if (!held || needsRelease || !Candidate) { Progress = 0f; return; }
        Progress += Time.deltaTime / holdTime;
        if (Progress < 1f) return;

        Progress = 0f;
        needsRelease = true;
        FlyAgent fly = Candidate;
        if (fly.Trap && fly.Trap.TryHarvest(fly)) Harvested?.Invoke(fly);
        ResetProgress();
    }

    bool IsValid(FlyAgent fly, Vector3 from)
    {
        if (!fly || !fly.isActiveAndEnabled || fly.State != FlyState.Trapped || !fly.Trap) return false;
        Vector3 to = fly.transform.position;
        if (Vector3.Distance(from, to) > reach) return false;
        return !requireLineOfSight || !Physics.Linecast(from, to, sightBlockers, QueryTriggerInteraction.Ignore);
    }

    FlyAgent FindNearest(Vector3 from)
    {
        FlyAgent best = null;
        float bestDistance = float.MaxValue;
        foreach (var trap in WebTrap.All)
            foreach (var fly in trap.CaughtFlies)
            {
                if (!IsValid(fly, from)) continue;
                float d = Vector3.Distance(from, fly.transform.position);
                if (d < bestDistance) { best = fly; bestDistance = d; }
            }
        return best;
    }

    void OnGUI()
    {
        if (!showPrompt || !Candidate) return;
        float w = 220f, x = Screen.width * 0.5f - w * 0.5f, y = Screen.height * 0.62f;
        GUI.Label(new Rect(x, y, w, 24f), Progress > 0f ? "Wrapping..." : "Hold F to wrap the fly",
            new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15 });
        if (Progress > 0f)
        {
            GUI.Box(new Rect(x, y + 26f, w, 10f), GUIContent.none);
            GUI.DrawTexture(new Rect(x + 1f, y + 27f, (w - 2f) * Progress, 8f), Texture2D.whiteTexture);
        }
    }
}
