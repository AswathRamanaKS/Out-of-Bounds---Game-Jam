using UnityEngine;

/// One frame of player intent: read from keyboard and mouse, or supplied by tests through Override.
public struct TraversalInput
{
    public Vector2 move;          // WASD: x = strafe, y = forward/back
    public Vector2 look;          // mouse delta
    public bool sprint, crawl;
    public bool jumpPressed;      // Space
    public bool aimHeld;          // right mouse
    public bool firePressed, fireHeld, fireReleased; // left mouse
    public bool rappelPressed;    // E
    public bool interactHeld;     // F (hold): wrap a trapped fly — kept off E so it never starts a rappel
    public bool buildPressed;     // B: toggle web-building mode
    public bool cancelPressed;    // Esc: cancels web building first, otherwise pauses

    /// When set, the lab uses this instead of the keyboard and mouse. Pressed/released flags last one frame.
    public static TraversalInput? Override;

    public static TraversalInput Read()
    {
        return new TraversalInput
        {
            move = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")),
            look = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")),
            sprint = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift),
            crawl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.C),
            jumpPressed = Input.GetKeyDown(KeyCode.Space),
            aimHeld = Input.GetMouseButton(1),
            firePressed = Input.GetMouseButtonDown(0),
            fireHeld = Input.GetMouseButton(0),
            fireReleased = Input.GetMouseButtonUp(0),
            rappelPressed = Input.GetKeyDown(KeyCode.E),
            interactHeld = Input.GetKey(KeyCode.F),
            buildPressed = Input.GetKeyDown(KeyCode.B),
            cancelPressed = Input.GetKeyDown(KeyCode.Escape),
        };
    }

    public void ClearOneFrameFlags()
    {
        jumpPressed = firePressed = fireReleased = rappelPressed = buildPressed = cancelPressed = false;
        look = Vector2.zero;
    }
}
