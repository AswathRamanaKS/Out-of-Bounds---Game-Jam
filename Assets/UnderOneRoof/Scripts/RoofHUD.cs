using UnityEngine;
using TMPro;

public sealed class RoofHUD : MonoBehaviour
{
    public GameObject menu, gameplay;
    public TMP_Text heading, subtitle, buttonText, score, silk, objective, prompt, notice, warning, siteStatus, endingText;
    public UnityEngine.UI.Button primary, restart, title;
    public UnityEngine.UI.Slider ambient, effects;
    public UnityEngine.UI.Image bite, fade;
    public TMP_Text[] markers;
    RoofGame game;
    Canvas canvas;
    float fadeAge=1;
    public void Bind(RoofGame owner)
    {
        game=owner;
        canvas=GetComponentInParent<Canvas>().rootCanvas;
        primary.onClick.AddListener(()=> { if(game.State==RoofGame.Phase.Title)game.StartRun(); else if(game.State==RoofGame.Phase.Paused)game.Resume(); else game.Restart(); });
        restart.onClick.AddListener(game.Restart); title.onClick.AddListener(game.ReturnToTitle);
        ambient.value=RoofAudio.AmbientGain; effects.value=RoofAudio.EffectsGain;
        ambient.onValueChanged.AddListener(v=>{RoofAudio.AmbientGain=v;game.sound.ApplyGain(game.State==RoofGame.Phase.Paused);});
        effects.onValueChanged.AddListener(v=>{RoofAudio.EffectsGain=v;game.sound.ApplyGain(game.State==RoofGame.Phase.Paused);});
    }
    public void RefreshState()
    {
        var state=game.State;
        bool show=state==RoofGame.Phase.Title||state==RoofGame.Phase.Paused||state==RoofGame.Phase.Won||state==RoofGame.Phase.Lost;
        menu.SetActive(show); gameplay.SetActive(state==RoofGame.Phase.Playing);
        endingText.gameObject.SetActive(state==RoofGame.Phase.Ending);
        restart.gameObject.SetActive(state==RoofGame.Phase.Paused); title.gameObject.SetActive(false);
        heading.text=state==RoofGame.Phase.Title?"UNDER\nONE ROOF":state==RoofGame.Phase.Paused?"A MOMENT\nOF STILLNESS":state==RoofGame.Phase.Won?"ROOM FOR\nBOTH OF US":"TOO CLOSE.";
        subtitle.text=state==RoofGame.Phase.Title?"A small life in a very large house.\nWeave. Feed. Find your way home.":state==RoofGame.Phase.Paused?"The house can wait.":state==RoofGame.Phase.Won?"Under one roof, we were both afraid.\nSix meals. One more night.":"They never saw you.\nA new night is one thread away.";
        buttonText.text=state==RoofGame.Phase.Title?"ENTER THE HOUSE":state==RoofGame.Phase.Paused?"RESUME":"TRY ANOTHER NIGHT";
        fadeAge=0;
    }
    void Update()
    {
        if(!game)return;
        fadeAge+=Time.unscaledDeltaTime;
        fade.color=new Color(RoofPalette.Ink.r,RoofPalette.Ink.g,RoofPalette.Ink.b,Mathf.Max(0,.3f-fadeAge));
        endingText.text=game.Prompt;
        if(game.State!=RoofGame.Phase.Playing) { foreach(var marker in markers)marker.gameObject.SetActive(false); return; }
        score.text=game.Meals.ToString("00")+" <size=22>/ 06 MEALS</size>";
        silk.text="SILK  "+new string('|',game.Silk)+new string('.',3-game.Silk);
        objective.text=game.Meals>=game.mealsRequired?"RETURN TO THE SHELTER":"FEED BEFORE THE HOUSE WAKES";
        prompt.text=game.Prompt; notice.text=game.Notice;
        warning.text=game.threat.IsWarning?"FOOTSTEPS  —  MOVE OUT OF THE SHADOW":game.motor.IsCrawling?"MOVING QUIETLY":"";
        warning.color=game.threat.IsWarning?RoofPalette.Danger:RoofPalette.Silk;
        bite.fillAmount=game.BiteProgress/.8f;
        siteStatus.text="";
        for(int i=0;i<game.sites.Length;i++)
        {
            var site=game.sites[i];
            string status=site.Caught?"MOTH CAUGHT":site.Woven?Mathf.CeilToInt((1-site.CatchProgress)*site.catchSeconds)+"s":"UNWOVEN";
            siteStatus.text+=site.siteName.ToUpper()+"  <color=#A3E4DE>"+status+"</color>\n";
            Vector3 world=(game.Pending==site?site.anchorB.position:site.Caught?site.Center:site.anchorA.position)+Vector3.up*1.4f;
            Vector3 screen=game.gameCamera.WorldToScreenPoint(world);
            bool visible=screen.z>0 && screen.x>40&&screen.x<Screen.width-40&&screen.y>100&&screen.y<Screen.height-100;
            markers[i].gameObject.SetActive(visible);
            if(visible)
            {
                var area=(RectTransform)markers[i].rectTransform.parent;
                var uiCamera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
                if(RectTransformUtility.ScreenPointToLocalPointInRectangle(area,screen,uiCamera,out var local))
                    markers[i].rectTransform.anchoredPosition=local;
                markers[i].text=site.Caught?"MOTH":game.Pending==site?"FINISH THREAD":site.Woven?"":site.siteName+"\n<size=16>ANCHOR A</size>";
            }
        }
    }
}
