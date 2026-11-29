#if UNITY_EDITOR // Editor-only inspector: kept out of player builds
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(FabrikTrial1))]
public class FabrikTrial1Editor : Editor
{
    public override void OnInspectorGUI()
    {
        // Draw the default Inspector
        DrawDefaultInspector();

        // Get reference to the target script
        FabrikTrial1 fabrikTrial1 = (FabrikTrial1)target;

        // Add a button to the Inspector
        if (GUILayout.Button("Execute Funcik"))
        {
            fabrikTrial1.funcik(); // Call the function when the button is pressed
        }
    }
}
#endif
