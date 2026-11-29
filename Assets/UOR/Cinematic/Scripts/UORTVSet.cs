using UnityEngine;

/// The living-room TV. Once switched on it stays on: the screen and one point light slowly drift between
/// a few "programme" colours with a soft flicker, so the couch and the window side of the room glow.
/// It is the light source the insects (and the next objective) are about.
public class UORTVSet : MonoBehaviour
{
    public Renderer screen;
    public Light glow;
    public float glowIntensity = 2.2f;
    public Color offColor = new Color(0.03f, 0.04f, 0.045f);
    public Color[] programme =
    {
        new Color(0.55f, 0.72f, 1.0f), new Color(0.75f, 0.85f, 1.0f), new Color(0.45f, 0.62f, 0.95f),
        new Color(0.9f, 0.82f, 0.7f), new Color(0.5f, 0.8f, 0.85f),
    };
    public float sceneLength = 2.2f;

    public bool IsOn { get; private set; }
    float onTime;
    MaterialPropertyBlock block;
    static readonly int ColorId = Shader.PropertyToID("_Color");
    AudioSource source;
    AudioClip clickClip;

    void Start() { Apply(offColor, 0f); }

    public void TurnOn()
    {
        if (IsOn) return;
        IsOn = true;
        onTime = Time.time;
        if (glow) glow.gameObject.SetActive(true);
        if (!source) { source = gameObject.AddComponent<AudioSource>(); source.playOnAwake = false; source.spatialBlend = 0f; }
        clickClip ??= MakeClick();
        source.PlayOneShot(clickClip, 0.5f);
    }

    void Update()
    {
        if (!IsOn) return;
        float t = Time.time - onTime;
        // CRT warm-up: a bright pop, then settle.
        float warm = Mathf.Clamp01(t / 0.35f);
        float pop = t < 0.12f ? 1.6f : 1f;
        float s = Time.time / sceneLength;
        int i = Mathf.FloorToInt(s) % programme.Length;
        int j = (i + 1) % programme.Length;
        float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((s - Mathf.Floor(s) - 0.8f) / 0.2f));
        Color c = Color.Lerp(programme[i], programme[j], blend);
        float flicker = 0.82f + 0.18f * Mathf.PerlinNoise(Time.time * 3.1f, 0.37f) + 0.05f * Mathf.Sin(Time.time * 47f);
        Apply(Color.Lerp(offColor, c * pop, warm), glowIntensity * flicker * warm * pop);
    }

    void Apply(Color screenColor, float light)
    {
        if (screen)
        {
            block ??= new MaterialPropertyBlock();
            screen.GetPropertyBlock(block);
            block.SetColor(ColorId, screenColor);
            screen.SetPropertyBlock(block);
        }
        if (glow) { glow.intensity = light; glow.color = Color.Lerp(screenColor, Color.white, 0.25f); }
    }

    static AudioClip MakeClick()
    {
        const int rate = 22050; const float len = 0.7f;
        var d = new float[(int)(rate * len)];
        var rnd = new System.Random(3);
        for (int k = 0; k < d.Length; k++)
        {
            float t = (float)k / rate;
            float click = t < 0.006f ? 0.8f * (1f - t / 0.006f) : 0f;
            float hiss = ((float)rnd.NextDouble() * 2f - 1f) * 0.18f * Mathf.Exp(-t * 6f);
            float whine = Mathf.Sin(t * 2f * Mathf.PI * 7800f) * 0.03f * Mathf.Exp(-t * 3f);
            d[k] = click + hiss + whine;
        }
        var c = AudioClip.Create("TV on", d.Length, 1, rate, false); c.SetData(d, 0); return c;
    }
}
