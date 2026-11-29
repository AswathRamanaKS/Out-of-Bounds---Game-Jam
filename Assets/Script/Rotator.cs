using UnityEngine;

public class AlignObjectWithVector : MonoBehaviour
{
    public Transform goal;
    public Vector3 targetVector; // The vector you want to align with

    void Update()
    {
        targetVector = goal.position - transform.position;
        AlignXAxisWithVector(targetVector);
    }
    void AlignXAxisWithVector(Vector3 vector)
    {
        // Normalize the target vector
        vector.Normalize();

        // Find the rotation required to align the object's X axis with the vector
        // First, calculate the rotation that aligns the world X axis with the target vector
        Quaternion rotation = Quaternion.FromToRotation(Vector3.right, vector);

        // Apply the rotation to the object
        transform.rotation = rotation;
    }
}
