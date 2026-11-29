using System;
using System.Threading.Tasks;
using UnityEngine;

public static class VerifyRoofLoop
{
    static void Check(bool value,string message){if(!value)throw new Exception(message);}
    static void Place(RoofGame g,Vector3 point)
    {var cc=g.motor.GetComponent<CharacterController>();cc.enabled=false;g.motor.transform.position=point+Vector3.up*.35f;cc.enabled=true;g.motor.cameraAnchor.position=g.motor.transform.position;}
    public static async Task<object> Run()
    {
        var g=UnityEngine.Object.FindFirstObjectByType<RoofGame>();
        Check(g.State==RoofGame.Phase.Playing,"Need Playing state");
        g.enabled=false;g.motor.enabled=false;g.look.enabled=false;
        var site=g.sites[0];
        Place(g,new Vector3(0,-3.7f,10));Check(!g.StartThread(site),"Remote weave allowed");
        Place(g,site.anchorA.position);Check(g.StartThread(site),"Cannot begin thread");Check(g.Silk==2,"Starting consumes silk before completion");
        Check(!g.FinishThread(),"Remote endpoint accepted");
        Place(g,site.anchorB.position);Check(g.FinishThread(),"Cannot finish thread");Check(g.Silk==1&&site.Woven,"Weave resource mismatch");
        Check(!g.FinishThread(),"Duplicate finish accepted");
        site.Tick(site.catchSeconds-.1f);Check(!site.Caught,"Caught too early");site.Tick(.11f);Check(site.Caught,"Catch missed");
        Place(g,site.Center);Check(g.Collect(site),"Collect failed");Check(!g.Collect(site),"Double collection");Check(g.Meals==1&&g.Silk==2,"Meal reward incorrect");
        foreach(var s in new[]{g.sites[1],g.sites[2]}){Place(g,s.anchorA.position);Check(g.StartThread(s),"Start additional web failed");Place(g,s.anchorB.position);Check(g.FinishThread(),"Finish additional web failed");}
        Check(g.ActiveWebs==3,"Web limit state mismatch");
        g.Pause();Check(g.State==RoofGame.Phase.Paused&&Time.timeScale==0,"Pause failed");g.Resume();g.motor.enabled=false;g.look.enabled=false;Check(Time.timeScale==1,"Resume failed");
        float volume=RoofAudio.AmbientGain;RoofAudio.AmbientGain=0;g.sound.ApplyGain(false);Check(g.sound.AmbientVolume==0,"Audio slider gain failed");RoofAudio.AmbientGain=volume;g.sound.ApplyGain(false);
        g.threat.ResetThreat();g.threat.BeginWarning(g.home.position);Check(!g.threat.IsWarning,"Home is not safe");
        var point=g.sites[2].Center;g.threat.BeginWarning(point);Check(g.threat.IsWarning,"Warning missing");
        var captured=g.threat.StrikePoint;Place(g,g.home.position);g.threat.Tick(1,60);Check(g.threat.StrikePoint==captured,"Warning tracks player");
        int hits=0;Action<Vector3,float> onHit=(p,r)=>hits++;g.threat.Strike+=onHit;
        int silkBefore=g.Silk;g.threat.Tick(1.7f,60);g.threat.Tick(.1f,60);Check(hits==1,"Strike not exactly once");Check(!g.sites[2].Woven&&g.Silk==silkBefore+1,"Destroyed web refund failed");g.threat.Strike-=onHit;
        Place(g,site.Center);while(g.Meals<g.mealsRequired){site.Tick(site.catchSeconds);Check(g.Collect(site),"Cannot progress toward win");}
        Check(g.State==RoofGame.Phase.Playing,"Win before home");Place(g,g.home.position);g.BeginEnding();Check(g.State==RoofGame.Phase.Ending,"Ending failed");
        g.enabled=true;
        await Task.Delay(6500);
        ScreenCapture.CaptureScreenshot(System.IO.Path.GetFullPath("Logs/UnderOneRoof-ending.png"));
        await Task.Delay(5000);
        Check(g.State==RoofGame.Phase.Won,"Ending does not reach Won");
        return new {passed=true,checks="remote interaction, weave, duplicate prevention, timed catches, six meals, 3 webs, pause/resume, audio gain, safe home, fixed telegraph, single strike, silk refund, return home, ending",frame=Time.frameCount,state=g.State.ToString()};
    }
}
