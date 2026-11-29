using UnityEngine;

/// Night state for the house: moonlight, dark-blue ambient and fog, warm practical lamps, rain outside,
/// lightning flashes and distant thunder. Everything is cheap (no extra shadow casters, synthesized audio).
public class UORNight : MonoBehaviour
{
    public static UORNight Instance { get; private set; }
    public bool IsNight { get; private set; }

    [Header("Scene")]
    public Light moon;                 // the existing Sun, repurposed
    public Light[] practicals;         // warm lamps switched on at night
    public Light[] dimAtNight;         // existing lights that stay on but dim
    public ParticleSystem[] rain;
    public Camera[] cameras;           // background colour follows the sky

    [Header("Night look")]
    public Color moonColor = new Color(0.52f, 0.62f, 0.98f);
    public float moonIntensity = 0.32f;
    public Color sky = new Color(0.085f, 0.11f, 0.19f), equator = new Color(0.055f, 0.065f, 0.11f), ground = new Color(0.03f, 0.03f, 0.045f);
    public Color fog = new Color(0.035f, 0.047f, 0.085f);
    public float fogStart = 140f, fogEnd = 620f;
    public Color background = new Color(0.025f, 0.035f, 0.07f);

    [Header("Ambient thunder after the intro")]
    public bool ambientStorm = true;
    public Vector2 thunderGap = new Vector2(22f, 40f);

    AudioSource rainSource, thunderSource;
    AudioClip rainClip, thunderClip;
    float flash, nextThunder, pendingThunder = -1f;
    float[] dimBase;

    void Awake() { Instance = this; }

    public void SetNight()
    {
        if (IsNight) return;
        IsNight = true;
        if (moon) { moon.color = moonColor; moon.intensity = moonIntensity; }
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = sky;
        RenderSettings.ambientEquatorColor = equator;
        RenderSettings.ambientGroundColor = ground;
        RenderSettings.fogColor = fog;
        RenderSettings.fogStartDistance = fogStart;
        RenderSettings.fogEndDistance = fogEnd;
        foreach (var c in cameras) if (c) { c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = background; }
        foreach (var l in practicals) if (l) l.gameObject.SetActive(true);
        dimBase = new float[dimAtNight.Length];
        for (int i = 0; i < dimAtNight.Length; i++) if (dimAtNight[i]) { dimAtNight[i].intensity *= 0.75f; dimBase[i] = dimAtNight[i].intensity; }
        foreach (var r in rain) if (r) { r.gameObject.SetActive(true); r.Play(); }

        rainSource = gameObject.AddComponent<AudioSource>();
        thunderSource = gameObject.AddComponent<AudioSource>();
        rainSource.playOnAwake = thunderSource.playOnAwake = false;
        rainClip = MakeRain();
        thunderClip = MakeThunder();
        rainSource.clip = rainClip; rainSource.loop = true; rainSource.volume = 0.22f; rainSource.Play();
        nextThunder = Time.time + Random.Range(thunderGap.x, thunderGap.y);
    }

    /// Lightning now, thunder after `delay` seconds.
    public void Lightning(float strength = 1f, float delay = 0.9f)
    {
        flash = Mathf.Max(flash, strength);
        pendingThunder = Time.time + delay;
    }

    void Update()
    {
        if (!IsNight) return;
        if (moon)
        {
            // A double-pulse flash decaying fast.
            float f = flash * (0.75f + 0.25f * Mathf.Sin(Time.time * 70f));
            moon.intensity = moonIntensity + f * 2.6f;
            moon.color = Color.Lerp(moonColor, new Color(0.85f, 0.9f, 1f), Mathf.Clamp01(flash));
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 4.5f);
        }
        if (pendingThunder > 0f && Time.time >= pendingThunder)
        {
            pendingThunder = -1f;
            thunderSource.pitch = Random.Range(0.85f, 1.05f);
            thunderSource.PlayOneShot(thunderClip, 0.55f);
        }
        if (ambientStorm && !HumanIntroCinematic.Playing && Time.time > nextThunder)
        {
            nextThunder = Time.time + Random.Range(thunderGap.x, thunderGap.y);
            Lightning(Random.Range(0.25f, 0.55f), Random.Range(1.2f, 2.6f));
        }
    }

    static AudioClip MakeRain()
    {
        const int rate = 22050; const float len = 4f;
        var data = new float[(int)(rate * len)];
        var rnd = new System.Random(71);
        float lp = 0f, hp = 0f, prev = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float n = (float)rnd.NextDouble() * 2f - 1f;
            lp = 0.82f * lp + 0.18f * n;           // soft hiss
            hp = 0.95f * (hp + lp - prev); prev = lp; // remove rumble
            float drop = rnd.NextDouble() < 0.0009 ? ((float)rnd.NextDouble() * 0.6f) : 0f;
            data[i] = hp * 0.55f + drop;
        }
        // Seamless loop: crossfade the ends.
        int x = rate / 10;
        for (int i = 0; i < x; i++) { float t = (float)i / x; data[i] = data[i] * t + data[data.Length - x + i] * (1f - t); }
        var c = AudioClip.Create("Night rain", data.Length, 1, rate, false); c.SetData(data, 0); return c;
    }

    static AudioClip MakeThunder()
    {
        const int rate = 22050; const float len = 4.5f;
        var data = new float[(int)(rate * len)];
        var rnd = new System.Random(5);
        float a = 0f, b = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / rate;
            float n = (float)rnd.NextDouble() * 2f - 1f;
            a = 0.985f * a + 0.015f * n; b = 0.96f * b + 0.04f * a;
            float env = Mathf.Min(1f, t / 0.25f) * Mathf.Exp(-t * 0.9f) * (0.75f + 0.25f * Mathf.Sin(t * 9f + Mathf.Sin(t * 3f) * 2f));
            data[i] = b * 9f * env;
        }
        var c = AudioClip.Create("Thunder", data.Length, 1, rate, false); c.SetData(data, 0); return c;
    }

    void OnDestroy()
    {
        if (rainClip) Destroy(rainClip);
        if (thunderClip) Destroy(thunderClip);
    }
}
