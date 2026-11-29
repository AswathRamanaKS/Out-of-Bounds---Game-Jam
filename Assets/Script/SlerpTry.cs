using UnityEngine;
using System.Collections;
using System.Collections.Generic;
public class CurveMovementCoroutine : MonoBehaviour
{
    public Transform startPoint;  // Starting point
    public Transform endPoint;    // Ending point
    public float curveHeight = 2f; // Height of the curve
    public float duration = 2f;    // Time to complete the movement
    public Vector3 axis = Vector3.up; // Axis of the curve (e.g., Vector3.up for Y-axis)

    private void Start()
    {
        // Start the coroutine to move along the curve
        StartCoroutine(MoveAlongCurve());
    }

    private IEnumerator MoveAlongCurve()
    {
        float elapsedTime = 0f;

        while (elapsedTime < duration)
        {
            // Increment elapsed time
            elapsedTime += Time.deltaTime;

            // Calculate normalized time (0 to 1)
            float t = Mathf.Clamp01(elapsedTime / duration);

            // Calculate the linear position between the two points
            Vector3 linearPosition = Vector3.Lerp(startPoint.position, endPoint.position, t);

            // Calculate the curved offset along the given axis
            float curveOffset = Mathf.Sin(t * Mathf.PI) * curveHeight;

            // Add the curve offset to the linear position along the specified axis
            Vector3 curvedPosition = linearPosition + axis.normalized * curveOffset;

            // Set the object's position
            transform.position = curvedPosition;

            // Wait for the next frame
            yield return null;
        }

        // Ensure the object ends exactly at the end point
        transform.position = endPoint.position;
    }
}




/*
using UnityEngine;

public class SlerpTry : MonoBehaviour
{
    public Transform pointA;  // The starting point
    public Transform pointB;  // The ending point
    public float speed = 1.0f; // Speed of interpolation

    private float startTime;
        
    void Start()
    {
        startTime = Time.time; // Initialize start time
    }

    void Update()
    {
        // Get the time between start and the current time
        float t = (Time.time - startTime) * speed;

        // Perform the spherical interpolation
        Vector3 slrp = Vector3.Slerp(pointA.position, pointB.position, t);
        transform.position = new Vector3(slrp.x,-slrp.z,0);

        // Optional: Reset the interpolation once it's done (t reaches or exceeds 1)
        if (t >= 1f)
        {
            startTime = Time.time; // Restart the interpolation
            Transform temp = pointA;
            pointA = pointB;
            pointB = temp;
        }
    }
}
*/
