using UnityEngine;

public class SpiderMovement : MonoBehaviour
{
    [Header("Axis Speed Multipliers")]
    
    // The [Range] attribute creates a slider in the Unity Inspector
    [Tooltip("Speed multiplier for movement along the X-axis (Left/Right).")]
    [Range(0f, 50f)] 
    public float speedX = 10f;

    [Tooltip("Speed multiplier for movement along the Z-axis (Forward/Backward).")]
    [Range(0f, 50f)] 
    public float speedZ = 10f;

    void Update()
    {
        // 1. Get input from the keyboard (WASD or Arrow Keys)
        // Horizontal = A/D or Left/Right arrows
        // Vertical = W/S or Up/Down arrows
        float inputX = Input.GetAxis("Horizontal");
        float inputZ = Input.GetAxis("Vertical");

        // 2. Calculate the movement amount for this frame
        // Multiplying by Time.deltaTime ensures the movement is smooth and frame-rate independent
        Vector3 movement = new Vector3(inputX * -speedX, 0f, inputZ * -speedZ) * Time.deltaTime;

        // 3. Apply the movement directly to the Transform's position
        transform.position += movement;
    }
}