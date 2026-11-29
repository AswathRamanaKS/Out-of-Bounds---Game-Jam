using UnityEngine;

public sealed class RoofAudio : MonoBehaviour
{
    public static float AmbientGain = .65f, EffectsGain = .8f;
    AudioSource ambient, effects;
    AudioClip room, weave, catchNote, foot, ending;
    public float AmbientVolume => ambient ? ambient.volume : 0;
    public void Begin()
    {
        if (ambient) return;
        ambient = gameObject.AddComponent<AudioSource>();
        effects = gameObject.AddComponent<AudioSource>();
        ambient.playOnAwake = effects.playOnAwake = false;
        room = Make("Rain at the window", 6, 0);
        weave = Make("Silk", .22f, 1);
        catchNote = Make("Caught", .45f, 2);
        foot = Make("Floor tremor", .7f, 3);
        ending = Make("A shared roof", 2.4f, 4);
        ambient.clip = room; ambient.loop = true; ambient.Play(); ApplyGain(false);
    }
    public void ApplyGain(bool paused)
    {
        if (!ambient) return;
        ambient.volume = .16f * AmbientGain * (paused ? .5f : 1);
        effects.volume = .55f * EffectsGain;
    }
    public void Play(int kind)
    {
        if (!effects) return;
        effects.pitch = kind == 0 ? Random.Range(.96f,1.04f) : 1;
        effects.PlayOneShot(kind == 0 ? weave : kind == 1 ? catchNote : kind == 2 ? foot : ending);
    }
    static AudioClip Make(string name, float length, int kind)
    {
        const int rate = 22050;
        var data = new float[(int)(rate * length)];
        var random = new System.Random(482 + kind);
        float filtered = 0;
        for (int i=0;i<data.Length;i++)
        {
            float t=(float)i/rate;
            filtered = .97f*filtered + .03f*((float)random.NextDouble()*2-1);
            float edge = Mathf.Min(1, Mathf.Min(t/.005f,(length-t)/.005f));
            float sample;
            if(kind==0) sample=filtered*.7f + Mathf.Sin(t*2*Mathf.PI*55)*.025f;
            else if(kind==3) sample=(filtered*6+Mathf.Sin(t*2*Mathf.PI*(65-25*t))*.6f)*Mathf.Exp(-t*7);
            else
            {
                float freq=kind==1?780+1100*t:kind==2?(t<.15f?660:t<.3f?880:1100):(t<.8f?261.6f:t<1.6f?329.6f:392);
                sample=Mathf.Sin(t*2*Mathf.PI*freq)*.3f*Mathf.Exp(-t*(kind==4?1:5));
            }
            data[i]=sample*edge;
        }
        var clip=AudioClip.Create(name,data.Length,1,rate,false); clip.SetData(data,0); return clip;
    }
    void OnDestroy()
    {
        foreach(var clip in new[]{room,weave,catchNote,foot,ending}) if(clip) Destroy(clip);
    }
}
