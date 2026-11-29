using UnityEngine;

/// <summary>Ground movement for the Under One Roof prototype; leaves leg solving to SpiderGait.</summary>
[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(CharacterController))]
public sealed class RoofSpiderMotor : MonoBehaviour
{
    [Min(0f)] public float walkSpeed = 3f;
    [Range(0.1f, 1f)] public float crawlMultiplier = 0.35f;
    [Min(1f)] public float sprintMultiplier = 1.65f;
    [Min(0.01f)] public float acceleration = 12f;
    [Min(0.01f)] public float braking = 18f;
    public float modelForwardYaw = 180f;
    public Transform cameraAnchor;
    public SpiderGait gait;

    public Vector3 PlanarVelocity { get; private set; }
    public bool IsCrawling { get; private set; }
    public bool IsSprinting { get; private set; }
    CharacterController controller;
    float verticalSpeed;

    void Awake() => controller = GetComponent<CharacterController>();

    void Update()
    {
        Move(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")),
            Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.C), Time.deltaTime,
            Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
    }

    public void Move(Vector2 input, bool crawl, float deltaTime, bool sprint = false)
    {
        if (deltaTime <= 0f || !controller || !controller.enabled) return;
        input = Vector2.ClampMagnitude(input, 1f);
        IsCrawling = crawl;
        IsSprinting = sprint && !crawl;
        if (gait) gait.LocomotionPace = IsSprinting ? sprintMultiplier : 1f;
        // Keys translate relative to the spider. Only mouse heading requests can turn it.
        Vector3 forward = transform.rotation * Quaternion.Euler(0f, -modelForwardYaw, 0f) * Vector3.forward;
        forward = Vector3.ProjectOnPlane(forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 direction = right * input.x + forward * input.y;
        float speedMultiplier = crawl ? crawlMultiplier : (IsSprinting ? sprintMultiplier : 1f);
        Vector3 desired = direction * walkSpeed * speedMultiplier;
        if (gait && gait.footLedTurning)
            desired *= Mathf.Lerp(1f, 0.35f, Mathf.Clamp01(Mathf.Abs(gait.HeadingError) / 75f));
        if (gait) desired *= gait.SupportSpeedScale;
        float rate = desired.sqrMagnitude < PlanarVelocity.sqrMagnitude ? braking : acceleration;
        PlanarVelocity = Vector3.MoveTowards(PlanarVelocity, desired, rate * deltaTime);

        if (controller.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
        verticalSpeed = Mathf.Max(verticalSpeed - 20f * deltaTime, -30f);
        Vector3 before = transform.position;
        CollisionFlags flags = controller.Move((PlanarVelocity + Vector3.up * verticalSpeed) * deltaTime);
        PlanarVelocity = Vector3.ProjectOnPlane((transform.position - before) / deltaTime, Vector3.up);
        if ((flags & CollisionFlags.Above) != 0 && verticalSpeed > 0f) verticalSpeed = 0f;
        if (cameraAnchor) cameraAnchor.position = transform.position;
    }

    void OnDisable()
    {
        PlanarVelocity = Vector3.zero;
        verticalSpeed = 0f;
        IsCrawling = false;
        IsSprinting = false;
        if (gait) gait.LocomotionPace = 1f;
    }
}
