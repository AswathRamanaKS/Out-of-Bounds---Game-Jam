using UnityEngine;

/// <summary>Mouse orbit input for the existing follow camera; gait owns physical turning.</summary>
[DefaultExecutionOrder(-200)]
[RequireComponent(typeof(SpiderFollowCamera))]
public sealed class RoofMouseLook : MonoBehaviour
{
    public RoofSpiderMotor motor;
    [Min(0.01f)] public float sensitivity = 2.2f;
    [Range(-10f, 75f)] public float pitch = 28f;
    [Min(1f)] public float distance = 6f;
    public bool invertY;
    [Min(1f)] public float maxLookDelta = 20f;
    public float Yaw { get; private set; }
    SpiderFollowCamera follow;
    bool hadLock;

    void Start()
    {
        follow = GetComponent<SpiderFollowCamera>();
        Yaw = motor.transform.eulerAngles.y - motor.modelForwardYaw;
        ApplyLook(Vector2.zero);
    }

    void Update()
    {
        if (!motor) return;
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            ReleaseCursor();
            return;
        }
        // A click makes pointer capture work in a browser as well as the Editor.
        if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            return;
        }
        if (!RoofGame.PointerLocked()) { hadLock = false; return; }
        // Browsers can report one huge jump right after capturing the pointer: skip that frame and clamp spikes.
        if (!hadLock) { hadLock = true; return; }
        var delta = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
        ApplyLook(new Vector2(Mathf.Clamp(delta.x, -maxLookDelta, maxLookDelta), Mathf.Clamp(delta.y, -maxLookDelta, maxLookDelta)));
    }

    public void ApplyLook(Vector2 mouseDelta)
    {
        if (!motor || !motor.cameraAnchor) return;
        if (!follow) follow = GetComponent<SpiderFollowCamera>();
        Yaw = Mathf.Repeat(Yaw + mouseDelta.x * sensitivity, 360f);
        pitch = Mathf.Clamp(pitch + mouseDelta.y * sensitivity * (invertY ? 1f : -1f), -10f, 70f);
        motor.cameraAnchor.rotation = Quaternion.Euler(0f, Yaw, 0f);
        follow.followDistance = distance * Mathf.Cos(pitch * Mathf.Deg2Rad);
        follow.followHeight = distance * Mathf.Sin(pitch * Mathf.Deg2Rad);
        if (motor.gait) motor.gait.RequestHeading(Yaw + motor.modelForwardYaw);
    }

    void OnApplicationFocus(bool focused) { if (!focused) ReleaseCursor(); }
    void OnDisable() => ReleaseCursor();
    static void ReleaseCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}
