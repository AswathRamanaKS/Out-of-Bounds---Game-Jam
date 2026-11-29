using System;
using UnityEngine;

// Claude's telegraphed-stomp contribution, integrated with floor height and household routes.
public sealed class RoofThreat : MonoBehaviour
{
    public Transform player, home, shoe;
    public RoofSpiderMotor motor;
    public Renderer warningDisc;
    public Transform[] disturbanceSpots;
    public float radius=2.2f, telegraphSeconds=2.6f, safeRadius=4f, floorY=-3.7f;
    public float firstDelay=30, startInterval=18, endInterval=10, rampSeconds=180;
    public bool IsWarning { get; private set; }
    public Vector3 StrikePoint { get; private set; }
    public float WarningProgress => IsWarning?Mathf.Clamp01(warnTimer/Mathf.Max(.01f,telegraphSeconds)):0;
    public event Action<Vector3,float> Strike;
    static readonly int ColorId=Shader.PropertyToID("_Color");
    MaterialPropertyBlock block;
    Color baseColor;
    float countdown,warnTimer,pulsePhase,retreatTimer=-1;
    int route;
    void Awake()
    {
        block=new MaterialPropertyBlock(); baseColor=warningDisc.sharedMaterial.GetColor(ColorId);
        foreach(var c in warningDisc.GetComponentsInChildren<Collider>(true))c.enabled=false;
        foreach(var c in shoe.GetComponentsInChildren<Collider>(true))c.enabled=false;
        ResetThreat();
    }
    public void ResetThreat()
    {
        IsWarning=false; warnTimer=pulsePhase=0;retreatTimer=-1;countdown=firstDelay;route=0;
        if(warningDisc)warningDisc.enabled=false;
        if(shoe)shoe.gameObject.SetActive(false);
    }
    public void Tick(float dt,float elapsed)
    {
        if(dt<=0)return;
        if(retreatTimer>=0&&shoe)
        {
            retreatTimer+=dt;float t=Mathf.Clamp01((retreatTimer-.2f)/.5f);
            shoe.position=StrikePoint+Vector3.up*Mathf.Lerp(0,6,Mathf.SmoothStep(0,1,t));
            if(t>=1){shoe.gameObject.SetActive(false);retreatTimer=-1;}
        }
        if(IsWarning)
        {
            warnTimer+=dt;float p=WarningProgress;
            pulsePhase+=dt*1.5f*Mathf.Lerp(1,2.5f,p);
            SetColor(.5f+.5f*Mathf.Sin(pulsePhase*2*Mathf.PI));
            if(shoe&&p>=.8f)
            {
                float t=(p-.8f)/.2f;shoe.gameObject.SetActive(true);
                shoe.position=StrikePoint+Vector3.up*Mathf.Lerp(6,0,t*t);
            }
            if(warnTimer>=telegraphSeconds)
            {
                IsWarning=false;warnTimer=0;
                countdown=Mathf.Lerp(startInterval,endInterval,Mathf.Clamp01(elapsed/rampSeconds));
                warningDisc.enabled=false;shoe.gameObject.SetActive(true);shoe.position=StrikePoint;retreatTimer=0;
                Strike?.Invoke(StrikePoint,radius);
            }
            return;
        }
        countdown-=dt;if(countdown>0)return;
        countdown=2;route++;
        if(player && !(motor&&motor.IsCrawling) && route%2==1 && !HitsHome(player.position)) BeginWarning(player.position);
        else if(disturbanceSpots!=null&&disturbanceSpots.Length>0) BeginWarning(disturbanceSpots[(route/2)%disturbanceSpots.Length].position);
    }
    public void BeginWarning(Vector3 point)
    {
        if(IsWarning||HitsHome(point))return;
        point.y=floorY;StrikePoint=point;IsWarning=true;warnTimer=pulsePhase=0;retreatTimer=-1;shoe.gameObject.SetActive(false);
        var t=warningDisc.transform;t.position=point+Vector3.up*.015f;
        var parent=t.parent?t.parent.lossyScale:Vector3.one;var s=t.localScale;
        s.x=radius*2/parent.x;s.z=radius*2/parent.z;t.localScale=s;
        SetColor(0);warningDisc.enabled=true;
    }
    public bool Contains(Vector3 point)=>RoofWebSite.Distance(point,StrikePoint)<=radius;
    bool HitsHome(Vector3 point)=>home&&RoofWebSite.Distance(point,home.position)<radius+safeRadius;
    void SetColor(float pulse)
    {
        float k=Mathf.Lerp(.75f,1,pulse);Color c=baseColor*k;
        block.SetColor(ColorId,c);warningDisc.SetPropertyBlock(block);
    }
}
