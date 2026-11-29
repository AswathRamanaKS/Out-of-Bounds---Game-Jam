using UnityEngine;

/// Test-course helper: gathers input once per frame, Esc pause/resume, R reset, mouse capture,
/// and a small on-screen readout of the controls and the spider's state.
[DefaultExecutionOrder(-500)]
public class TraversalLab : MonoBehaviour
{
    /// This frame's input as the spider sees it.
    public static TraversalInput Current;
    /// This frame's input before shots are blocked (tools like the WebBuilder read this).
    public static TraversalInput Raw;
    /// While true, mouse buttons (aim / zip / swing) don't reach the spider. Set by the WebBuilder
    /// in build mode, so the same click can never both place a web point and fire a line.
    public static bool BlockShots;
    /// Gets first say on Esc: return true to consume it (the WebBuilder cancels building), else Esc pauses.
    public static System.Func<bool> EscapeHandler;
    /// Raised by R / ResetSpider, so tools can clean up.
    public static event System.Action ResetPerformed;
    public static bool Paused { get; private set; }

    public SpiderTraversal spider;
    public SurfaceGait gait;
    public TraversalCamera view;
    public Transform startPoint;
    public bool showHelp = true;

    void OnDisable() { Paused = false; Time.timeScale = 1f; }

    void Update()
    {
        TraversalInput input;
        if (TraversalInput.Override.HasValue)
        {
            // Tests drive the spider: pressed/released flags and look last exactly one frame.
            input = TraversalInput.Override.Value;
            var next = input;
            next.ClearOneFrameFlags();
            TraversalInput.Override = next;
            if (input.cancelPressed) EscapeHandler?.Invoke();
        }
        else
        {
            input = TraversalInput.Read();
            bool escapeUsed = input.cancelPressed && !Paused && EscapeHandler != null && EscapeHandler();
            if (input.cancelPressed && !escapeUsed) { if (Paused) Resume(); else Pause(); }
            if (Paused)
            {
                Current = Raw = default;
                if (Input.GetMouseButtonDown(0)) Resume();
                return;
            }
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                // The first click only captures the mouse; it doesn't fire a web.
                input.look = Vector2.zero;
                input.firePressed = input.fireHeld = input.fireReleased = false;
                if (Input.GetMouseButtonDown(0)) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            }
            if (Input.GetKeyDown(KeyCode.R)) ResetSpider();
        }

        Raw = input;
        if (BlockShots) input.aimHeld = input.firePressed = input.fireHeld = input.fireReleased = false;
        Current = input;
    }

    public void Pause()
    {
        Paused = true;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Resume()
    {
        Paused = false;
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void ResetSpider()
    {
        Transform start = startPoint ? startPoint : transform; // in the player prefab: where the prefab was placed
        if (spider) spider.ResetTo(start.position, start.rotation);
        if (gait) gait.ResetFeet();
        if (view) view.Snap();
        ResetPerformed?.Invoke();
    }

    void OnGUI()
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true };
        if (Paused)
        {
            GUI.Box(new Rect(Screen.width * 0.5f - 160, Screen.height * 0.5f - 40, 320, 80), "");
            GUI.Label(new Rect(Screen.width * 0.5f - 140, Screen.height * 0.5f - 25, 300, 60),
                "<b>PAUSED</b>\nClick or press Esc to resume", style);
            return;
        }
        if (!showHelp || !spider) return;
        string state = spider.State == TraversalState.Line ? "Line / " + spider.Mode : spider.State.ToString();
        string text =
            "<b>Spider Traversal Lab</b>\n" +
            "Mouse look/steer · WASD move · Shift sprint · Ctrl/C crawl · Space jump\n" +
            "RMB aim · LMB tap = zip · LMB hold = swing · E rappel (W/S reel) · hold F wrap fly · B build web · Esc pause · R reset\n" +
            $"State: {state}   Speed: {spider.Velocity.magnitude:0.0}   Surface tilt: {Vector3.Angle(spider.Up, Vector3.up):0}°";
        if (!string.IsNullOrEmpty(spider.Notice)) text += $"\n<color=#ffcc66>{spider.Notice}</color>";
        GUI.Label(new Rect(16, 12, 900, 110), text, style);
    }
}
