using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-300)]
public sealed class RoofGame : MonoBehaviour
{
    public enum Phase { Title, Playing, Paused, Lost, Ending, Won }
    public RoofSpiderMotor motor;
    public RoofMouseLook look;
    public RoofWebSite[] sites;
    public RoofThreat threat;
    public RoofAudio sound;
    public RoofHUD hud;
    public Transform home;
    public Camera gameCamera;
    public Transform endingCamera, shadowSpider, shadowHuman;
    public Light stormLight;
    public int mealsRequired = 6;
    public Phase State { get; private set; }
    public int Meals { get; private set; }
    public int Silk { get; private set; } = 2;
    public float Elapsed { get; private set; }
    public string Prompt { get; private set; }
    public string Notice { get; private set; }
    public RoofWebSite Pending { get; private set; }
    public float BiteProgress { get; private set; }
    public float HomeDistance => RoofWebSite.Distance(motor.transform.position,home.position);
    public int ActiveWebs { get { int n=0; foreach(var site in sites) if(site.Woven)n++; return n; } }
    /// Whether the mouse is really captured. Swappable so tests can fake the browser's pointer lock.
#if UNITY_WEBGL && !UNITY_EDITOR
    // In a browser Cursor.lockState reports what was requested, not what the browser granted, so ask the page.
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern int RoofPointerLocked();
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void RoofWantPointerLock(int want);
    public static System.Func<bool> PointerLocked = () => RoofPointerLocked() == 1;
    static void WantPointerLock(bool want) => RoofWantPointerLock(want ? 1 : 0);
#else
    public static System.Func<bool> PointerLocked = () => Cursor.lockState == CursorLockMode.Locked;
    static void WantPointerLock(bool want) { }
#endif
    RoofWebSite biteSite;
    LineRenderer carriedThread;
    float lockHeld;
    bool lockSeen;
    float noticeTime, endingTime, defaultLight;
    bool warned;
    SpiderFollowCamera follow;

    void Start()
    {
        Time.timeScale=1; follow=gameCamera.GetComponent<SpiderFollowCamera>();
        defaultLight=stormLight.intensity;
        threat.Strike += OnStrike;
        hud.Bind(this);
        carriedThread=MakeCarriedThread();
        SetState(Phase.Title);
    }
    void Update()
    {
        if(State==Phase.Ending) { UpdateEnding(Time.unscaledDeltaTime); return; }
        if(State==Phase.Playing && (Input.GetKeyDown(KeyCode.Escape) || LostPointerLock())) { Pause(); return; }
#if !UNITY_WEBGL || UNITY_EDITOR
        // A browser only re-captures the mouse on a click, so in WebGL Escape pauses but never resumes.
        if(State==Phase.Paused && Input.GetKeyDown(KeyCode.Escape)) { Resume(); return; }
#endif
        if((State==Phase.Won||State==Phase.Lost) && Input.GetKeyDown(KeyCode.R)) { Restart(); return; }
        if(State!=Phase.Playing) return;
        float dt=Time.deltaTime; Elapsed+=dt; noticeTime-=dt;
        if(noticeTime<=0) Notice="";
        foreach(var site in sites) if(site.Tick(dt)) { Tell(site.siteName+": a moth is caught."); sound.Play(1); }
        threat.Tick(dt,Elapsed);
        if(State!=Phase.Playing) return;
        if(threat.IsWarning && !warned) { sound.Play(2); warned=true; }
        if(!threat.IsWarning) warned=false;
        if(Input.GetKeyDown(KeyCode.Q)) { Pending=null; Tell("Thread released. Silk kept."); }
        ResolvePrompt();
        if(Input.GetKeyDown(KeyCode.E)) Interact();
        if(biteSite)
        {
            if(!Input.GetKey(KeyCode.E) || RoofWebSite.Distance(motor.transform.position,biteSite.Center)>2.4f)
            { BiteProgress=0; biteSite=null; }
            else { BiteProgress+=dt; if(BiteProgress>=.8f) { Collect(biteSite); biteSite=null; BiteProgress=0; } }
        }
        if(Meals>=mealsRequired && HomeDistance<2.2f) BeginEnding();
    }
    public void StartRun() { if(State!=Phase.Title)return; sound.Begin(); sound.Play(0); SetState(Phase.Playing); Tell("Find the two glowing anchors by the sheltered shelf.",7); }
    public void Pause() { if(State==Phase.Playing)SetState(Phase.Paused); }
    public void Resume() { if(State==Phase.Paused)SetState(Phase.Playing); }
    public void Restart() { Time.timeScale=1; SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); }
    public void ReturnToTitle() { Restart(); }
    void SetState(Phase phase)
    {
        State=phase;
        lockSeen=false; lockHeld=0;
        bool play=phase==Phase.Playing;
        motor.enabled=look.enabled=play;
        Time.timeScale=phase==Phase.Paused?0:1;
        Cursor.lockState=play?CursorLockMode.Locked:CursorLockMode.None; Cursor.visible=!play;
        WantPointerLock(play);
        sound.ApplyGain(phase==Phase.Paused);
        hud.RefreshState();
    }
    public bool StartThread(RoofWebSite site)
    {
        if(State!=Phase.Playing||!site||site.Woven||Silk<=0||ActiveWebs>=3 || RoofWebSite.Distance(motor.transform.position,site.anchorA.position)>2.1f)return false;
        Pending=site; sound.Play(0); Tell("Carry the thread to the second glowing anchor. E to finish; Q to cancel.",7); return true;
    }
    public bool FinishThread()
    {
        if(State!=Phase.Playing||!Pending||Silk<=0||ActiveWebs>=3||RoofWebSite.Distance(motor.transform.position,Pending.anchorB.position)>2.1f)return false;
        if(!Pending.Weave())return false;
        Silk--; Pending=null; sound.Play(0); Tell("Web ready. Explore while the silk catches a moth."); return true;
    }
    public bool Collect(RoofWebSite site)
    {
        if(State!=Phase.Playing||!site||RoofWebSite.Distance(motor.transform.position,site.Center)>2.4f||!site.Harvest())return false;
        Meals++; Silk=Mathf.Min(3,Silk+1); sound.Play(1);
        Tell(Meals>=mealsRequired?"Enough for tonight. Return to the shelter.":"A little less hungry. One silk restored.",6); return true;
    }
    public void Interact()
    {
        if(State!=Phase.Playing)return;
        if(Pending) { FinishThread(); return; }
        foreach(var site in sites) if(site.Caught&&RoofWebSite.Distance(motor.transform.position,site.Center)<2.4f) { biteSite=site; BiteProgress=0; return; }
        foreach(var site in sites) if(StartThread(site))return;
    }
    void ResolvePrompt()
    {
        if(!PointerLocked()) { Prompt="Click the house to steer with the mouse"; return; }
        Prompt=Meals>=mealsRequired?"Return to shelter  /  "+HomeDistance.ToString("0")+" m":"Explore the room. Glowing threads mark web anchors.";
        if(Pending) { Prompt=RoofWebSite.Distance(motor.transform.position,Pending.anchorB.position)<2.1f?"E  Finish web":"Carry silk to the second anchor  /  Q  Cancel"; return; }
        foreach(var s in sites)
        {
            if(s.Caught&&RoofWebSite.Distance(motor.transform.position,s.Center)<2.4f) { Prompt="Hold E  Eat the caught moth";return; }
            if(!s.Woven&&RoofWebSite.Distance(motor.transform.position,s.anchorA.position)<2.1f) { Prompt=Silk>0?"E  Begin web  /  "+s.risk:"Collect a moth to recover silk";return; }
        }
    }
    void OnStrike(Vector3 point,float radius)
    {
        sound.Play(2);
        foreach(var site in sites) if(RoofWebSite.Distance(point,site.Center)<=radius+1.4f && site.BreakWeb()) { Silk=Mathf.Min(3,Silk+1); Tell("A web was disturbed. Its silk is yours again."); }
        if(State==Phase.Playing && HomeDistance>threat.safeRadius && RoofWebSite.Distance(motor.transform.position,point)<=radius) { Pending=null; SetState(Phase.Lost); }
    }
    // Browsers release pointer lock on Escape without Unity always seeing the key, so a lost lock also pauses.
    // The lock must have held briefly first, so a refused re-lock after Resume does not bounce back to the menu.
    bool LostPointerLock()
    {
        if(PointerLocked()) { lockHeld+=Mathf.Min(Time.unscaledDeltaTime,.05f); if(lockHeld>=.25f) lockSeen=true; return false; } // capped: one hitch frame is not "held"
        lockHeld=0; return lockSeen;
    }
    LineRenderer MakeCarriedThread()
    {
        var line=new GameObject("Carried thread").AddComponent<LineRenderer>();
        line.sharedMaterial=sites[0].guide.sharedMaterial; line.positionCount=2; line.widthMultiplier=.035f;
        line.startColor=line.endColor=Color.Lerp(RoofPalette.Silk,Color.white,.35f);
        line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; line.receiveShadows=false; line.enabled=false;
        return line;
    }
    void LateUpdate()
    {
        bool show=Pending&&(State==Phase.Playing||State==Phase.Paused);
        carriedThread.enabled=show;
        if(show) { carriedThread.SetPosition(0,Pending.anchorA.position+Vector3.up*.05f); carriedThread.SetPosition(1,motor.transform.position); }
    }
    public void Tell(string text,float duration=4) { Notice=text; noticeTime=duration; }
    public void BeginEnding()
    {
        if(State!=Phase.Playing||Meals<mealsRequired||HomeDistance>=2.2f)return;
        SetState(Phase.Ending); endingTime=0; threat.ResetThreat(); follow.enabled=false;
        shadowSpider.gameObject.SetActive(true); shadowHuman.gameObject.SetActive(true); sound.Play(3);
    }
    void UpdateEnding(float dt)
    {
        endingTime+=dt;
        gameCamera.transform.position=Vector3.Lerp(gameCamera.transform.position,endingCamera.position,1-Mathf.Exp(-dt*2));
        gameCamera.transform.rotation=Quaternion.Slerp(gameCamera.transform.rotation,endingCamera.rotation,1-Mathf.Exp(-dt*2));
        bool flash=(endingTime>2&&endingTime<2.16f)||(endingTime>2.32f&&endingTime<2.48f)||(endingTime>5&&endingTime<5.22f);
        stormLight.intensity=flash?4.5f:defaultLight*.45f;
        shadowSpider.localScale=Vector3.one*Mathf.Lerp(1,1.12f,Mathf.Clamp01((endingTime-2)/2));
        shadowHuman.localRotation=Quaternion.Euler(0,0,Mathf.Lerp(0,-13,Mathf.Clamp01((endingTime-3)/2)));
        Prompt=endingTime<3?"A small life. An enormous shadow.":endingTime<6?"On the other side, someone is frightened too.":"Under one roof, we were both afraid.";
        if(endingTime>=10) { stormLight.intensity=defaultLight; SetState(Phase.Won); }
    }
    void OnApplicationFocus(bool focused) { if(!focused&&State==Phase.Playing)Pause(); }
    void OnDestroy() { if(threat)threat.Strike-=OnStrike; Time.timeScale=1; }
}
