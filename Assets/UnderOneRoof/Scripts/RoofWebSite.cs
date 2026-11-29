using UnityEngine;

public sealed class RoofWebSite : MonoBehaviour
{
    public string siteName;
    public string risk;
    public float catchSeconds = 18;
    public Transform anchorA, anchorB, insect;
    public GameObject silkVisual;
    public LineRenderer guide;
    public bool Woven { get; private set; }
    public bool Caught { get; private set; }
    public float CatchProgress => Woven ? Mathf.Clamp01(age / catchSeconds) : 0;
    public Vector3 Center => (anchorA.position + anchorB.position) * .5f;
    float age, flight;
    Vector3 insectSize;

    void Awake() { insectSize = insect.localScale; ResetWeb(); }
    public void ResetWeb() { Woven = Caught = false; age = 0; silkVisual.SetActive(false); }
    public bool Weave()
    {
        if (Woven) return false;
        Woven = true; age = 0; silkVisual.SetActive(true); return true;
    }
    public bool Harvest()
    {
        if (!Caught) return false;
        Caught = false; age = 0; return true;
    }
    public bool BreakWeb()
    {
        if (!Woven) return false;
        ResetWeb(); return true;
    }
    public bool Tick(float dt)
    {
        bool caughtNow = false;
        flight += dt;
        if (Woven && !Caught)
        {
            age += dt;
            if (age >= catchSeconds) { Caught = true; caughtNow = true; }
        }
        var center = Center + Vector3.up * .8f;
        insect.position = Caught ? center + Vector3.up * Mathf.Sin(flight * 15) * .035f
            : center + new Vector3(Mathf.Cos(flight * 1.3f) * 2.4f, .7f + Mathf.Sin(flight * 2) * .3f, Mathf.Sin(flight * 1.3f) * 1.4f);
        insect.localScale = insectSize * (1 + .12f * Mathf.Sin(flight * (Caught ? 14 : 30)));
        insect.rotation = Quaternion.Euler(0, -flight * 80, Caught ? 40 : 0);
        return caughtNow;
    }
    public static float Distance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x,a.z), new Vector2(b.x,b.z));
}
