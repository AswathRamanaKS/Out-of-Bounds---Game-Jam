using System;
using System.IO;
using System.Threading.Tasks;
using TMPro;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// Editor-only helpers for Under One Roof: one-time scene polish, play-mode tests and WebGL builds.
/// Results are written to Logs/UnderOneRoof-tests.txt and Logs/UnderOneRoof-build.txt.
public static class UnderOneRoofTools
{
    const string ScenePath = "Assets/Scenes/UnderOneRoof_Game.unity";
    const string BackupPath = "Assets/Scenes/UnderOneRoof_Game_BeforeClaudePolish.unity";
    const string SilkPath = "Assets/UnderOneRoof/Art/10_Silk_thread.mat";
    const string TestKey = "UnderOneRoof.RunTests";
    static string TestLog => Path.GetFullPath("Logs/UnderOneRoof-tests.txt");
    static string BuildLog => Path.GetFullPath("Logs/UnderOneRoof-build.txt");

    // ------------------------------------------------------------------ polish

    [MenuItem("Under One Roof/1  Apply UI, silk and lighting polish")]
    static void ApplyPolish()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.path != ScenePath || scene.isDirty)
        {
            Debug.LogError("[UnderOneRoof] Stop Play mode and open a saved " + ScenePath + " first.");
            return;
        }
        if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(BackupPath)) AssetDatabase.CopyAsset(ScenePath, BackupPath);

        // Pause menu: Controls moves below the Restart button, sliders shift down to make room.
        var hud = UnityEngine.Object.FindFirstObjectByType<RoofHUD>(FindObjectsInactive.Include);
        var menu = (RectTransform)hud.menu.transform;
        SetTop(Child(menu, "Controls"), -556f);
        SetTop(Child(menu, "RAIN / AMBIENCE"), -640f);
        SetTop((RectTransform)hud.ambient.transform, -648f);
        SetTop(Child(menu, "SOUND EFFECTS"), -676f);
        SetTop((RectTransform)hud.effects.transform, -684f);
        FixSlider(hud.ambient);
        FixSlider(hud.effects);
        // Long headings ("A MOMENT OF STILLNESS") shrink to two lines instead of running into the rule below.
        hud.heading.textWrappingMode = TextWrappingModes.NoWrap; hud.heading.enableAutoSizing = true; hud.heading.fontSizeMin = 36; hud.heading.fontSizeMax = 66;
        EditorUtility.SetDirty(hud.heading);

        // Silk: unlit threads so webs read against the dark house.
        var silkMat = AssetDatabase.LoadAssetAtPath<Material>(SilkPath);
        if (!silkMat)
        {
            silkMat = new Material(Shader.Find("Sprites/Default")) { name = "Silk thread" };
            AssetDatabase.CreateAsset(silkMat, SilkPath);
        }
        Color silk = RoofPalette.Silk, bright = Color.Lerp(silk, Color.white, .35f);
        foreach (var site in UnityEngine.Object.FindObjectsByType<RoofWebSite>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            foreach (var line in site.silkVisual.GetComponentsInChildren<LineRenderer>(true))
                Thread(line, silkMat, bright, line.name.StartsWith("Radial") ? .06f : .04f);
            Thread(site.guide, silkMat, new Color(silk.r, silk.g, silk.b, .45f), .035f);
            foreach (var line in site.GetComponentsInChildren<LineRenderer>(true))
                if (line.name == "Silk anchor") Thread(line, silkMat, bright, .07f);
        }
        var home = GameObject.Find("Home silk");
        if (home) Thread(home.GetComponent<LineRenderer>(), silkMat, new Color(silk.r, silk.g, silk.b, .3f), .04f);

        // House materials: matte plaster, satin wood, glossy ceramic.
        Gloss("0_Oak", .32f); Gloss("1_Oak_edges", .28f); Gloss("2_Storm_plaster", .06f);
        Gloss("3_Painted_trim", .24f); Gloss("4_Ceramic", .72f); Gloss("6_Deep_shadow", .1f);

        // Lamp casts soft shadows; the WebGL quality tier (High) gets the same light and shadow budget as the Editor.
        var lamp = GameObject.Find("Lamp pool");
        if (lamp)
        {
            var light = lamp.GetComponent<Light>();
            light.shadows = LightShadows.Soft; light.shadowStrength = .65f;
            EditorUtility.SetDirty(light);
        }
        int previous = QualitySettings.GetQualityLevel();
        QualitySettings.SetQualityLevel(3, false);
        QualitySettings.pixelLightCount = 4; QualitySettings.shadowDistance = 45; QualitySettings.antiAliasing = 2;
        QualitySettings.shadows = UnityEngine.ShadowQuality.All;
        QualitySettings.SetQualityLevel(previous, false);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[UnderOneRoof] Polish applied. Backup: " + BackupPath);
    }

    static RectTransform Child(Transform parent, string name)
    {
        foreach (Transform child in parent) if (child.name == name) return (RectTransform)child;
        throw new Exception("Missing UI child: " + name);
    }

    static void SetTop(RectTransform rect, float y)
    {
        var p = rect.anchoredPosition; p.y = y; rect.anchoredPosition = p;
        EditorUtility.SetDirty(rect);
    }

    // The Slider drives the fill's x anchors from 0 to its value, so the fill must not keep its own size.
    static void FixSlider(Slider slider)
    {
        slider.direction = Slider.Direction.LeftToRight;
        var fill = slider.fillRect;
        fill.pivot = new Vector2(0, .5f); fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(slider.normalizedValue, 1);
        fill.sizeDelta = Vector2.zero; fill.anchoredPosition = Vector2.zero;
        var handle = slider.handleRect;
        handle.pivot = new Vector2(.5f, .5f); handle.anchorMin = new Vector2(slider.normalizedValue, 0); handle.anchorMax = new Vector2(slider.normalizedValue, 1);
        handle.sizeDelta = new Vector2(16, 14); handle.anchoredPosition = Vector2.zero;
        EditorUtility.SetDirty(fill); EditorUtility.SetDirty(handle); EditorUtility.SetDirty(slider);
    }

    static void Thread(LineRenderer line, Material material, Color color, float width)
    {
        if (!line) return;
        line.sharedMaterial = material; line.startColor = line.endColor = color; line.widthMultiplier = width;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; line.receiveShadows = false;
        EditorUtility.SetDirty(line);
    }

    static void Gloss(string asset, float value)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/UnderOneRoof/Art/" + asset + ".mat");
        if (!material) return;
        material.SetFloat("_Glossiness", value);
        EditorUtility.SetDirty(material);
    }

    // ------------------------------------------------------------------ tests

    [MenuItem("Under One Roof/2  Run play-mode tests")]
    static void RunTests()
    {
        if (EditorApplication.isPlaying || SceneManager.GetActiveScene().path != ScenePath)
        {
            Debug.LogError("[UnderOneRoof] Stop Play mode and open " + ScenePath + " first.");
            return;
        }
        File.WriteAllText(TestLog, "Under One Roof play-mode tests  " + DateTime.Now + "\n");
        SessionState.SetBool(TestKey, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void HookPlayMode() => EditorApplication.playModeStateChanged += OnPlayMode;

    static async void OnPlayMode(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(TestKey, false)) return;
        SessionState.SetBool(TestKey, false);
        try { await PlayTests(); Log("RESULT: PASS"); }
        catch (Exception e) { Log("RESULT: FAIL  " + e.Message + "\n" + e.StackTrace); }
        finally
        {
            RoofGame.PointerLocked = () => Cursor.lockState == CursorLockMode.Locked;
            EditorApplication.ExitPlaymode();
        }
    }

    static void Log(string line) { File.AppendAllText(TestLog, line + "\n"); Debug.Log("[UnderOneRoof] " + line); }
    static void Check(bool ok, string expectation) { if (!ok) throw new Exception("Expected: " + expectation); Log("ok   " + expectation); }

    static async Task PlayTests()
    {
        bool locked = true;
        RoofGame.PointerLocked = () => locked; // the Editor can't reproduce a browser's lock, so tests drive it

        var g = await FreshNight(null);
        Check(Time.timeScale == 1 && g.Meals == 0, "the first night starts fresh at normal speed");
        g.StartRun(); await Frames(2);
        Check(g.State == RoofGame.Phase.Playing, "Enter the house starts play");

        // Web marker sits on its anchor on screen.
        var site = g.sites[0];
        var cam = g.gameCamera;
        Vector3 ahead = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
        Place(g, site.anchorA.position - ahead * 5f);
        await Task.Delay(1200);
        var marker = g.hud.markers[0];
        Check(marker.gameObject.activeSelf, "the nearby anchor's marker is visible");
        var canvas = g.hud.GetComponent<Canvas>();
        Vector2 expected = cam.WorldToScreenPoint(site.anchorA.position + Vector3.up * 1.4f);
        Vector2 actual = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, marker.rectTransform.position);
        float error = Vector2.Distance(expected, actual);
        Check(error < 4f, $"the marker is drawn on its anchor (error {error:0.0}px)");

        // Pause menu layout and sliders.
        g.Pause(); await Frames(2); Canvas.ForceUpdateCanvases();
        var menu = (RectTransform)g.hud.menu.transform;
        var controls = Child(menu, "Controls");
        Check(g.hud.restart.gameObject.activeSelf, "Restart is shown in the pause menu");
        g.hud.heading.ForceMeshUpdate();
        Check(!g.hud.heading.isTextOverflowing && g.hud.heading.textInfo.lineCount <= 2, "the pause heading fits on two lines");
        Check(Bottom(menu, (RectTransform)g.hud.restart.transform) >= Top(menu, controls) + 4, "the Restart button clears the Controls text");
        var controlsText = controls.GetComponent<TMP_Text>();
        Check(controlsText.preferredHeight <= controls.rect.height + 1, "the Controls text fits its box");
        Check(Bottom(menu, controls) >= Top(menu, Child(menu, "RAIN / AMBIENCE")) + 4, "the Controls text clears the volume sliders");
        foreach (var slider in new[] { g.hud.ambient, g.hud.effects })
        {
            float keep = slider.value;
            foreach (float v in new[] { 0f, .5f, 1f })
            {
                slider.value = v; Canvas.ForceUpdateCanvases();
                var track = (RectTransform)slider.transform;
                Check(Mathf.Abs(slider.fillRect.rect.width - track.rect.width * v) < 1f && slider.fillRect.rect.height <= track.rect.height + .01f,
                    $"{slider.name} fill stays inside its track at {v:0.0}");
            }
            slider.value = keep;
        }
        g.Resume(); await Frames(2);

        // Browser pointer lock.
        locked = true; await Task.Delay(400); await Frames(20);
        locked = false; await Frames(3);
        Check(g.State == RoofGame.Phase.Paused, "losing the pointer lock (browser Escape) pauses");
        g.Resume(); await Frames(3); await Task.Delay(500);
        Check(g.State == RoofGame.Phase.Playing && g.Prompt.StartsWith("Click"), "after Resume without a lock the game waits for a click instead of re-pausing");
        locked = true; await Frames(2); locked = false; await Frames(3);
        Check(g.State == RoofGame.Phase.Playing, "a lock that drops after two frames (refused re-lock) does not pause");
        locked = true; await Task.Delay(400); await Frames(20);
        g.SendMessage("OnApplicationFocus", false); await Frames(1);
        Check(g.State == RoofGame.Phase.Paused, "losing window focus pauses");
        g.Resume(); await Frames(2);
        Check(g.State == RoofGame.Phase.Playing && !g.Prompt.StartsWith("Click"), "with the lock back, normal prompts return");

        // Codex's full loop test (weaving, resources, threat, six meals, home ending).
        await VerifyRoofLoop.Run();
        Check(g.State == RoofGame.Phase.Won, "the full night reaches Won");
        Check(Cursor.visible && Cursor.lockState == CursorLockMode.None, "the win screen frees the cursor");

        // Restart and a second run.
        var previous = g; previous.Restart();
        g = await FreshNight(previous);
        Check(g.State == RoofGame.Phase.Title && g.Meals == 0 && g.ActiveWebs == 0 && Time.timeScale == 1, "Restart reloads a fresh night");
        g.StartRun(); await Frames(2);
        Check(g.State == RoofGame.Phase.Playing, "the second run starts");
        Place(g, new Vector3(0, -3.7f, 10));
        await Task.Delay(800); // let the legs settle after the teleport
        g.motor.enabled = false; // stop its Update from braking with the (zero) real keyboard input
        Vector3 start = g.motor.transform.position;
        for (int i = 0; i < 60; i++) { g.motor.Move(new Vector2(0, 1), false, 1 / 60f); await Frames(1); }
        g.motor.enabled = true;
        Check(RoofWebSite.Distance(start, g.motor.transform.position) > .3f, "movement works on the second run");
        float yaw = g.look.Yaw; g.look.ApplyLook(new Vector2(10, 0));
        Check(Mathf.Abs(Mathf.DeltaAngle(yaw, g.look.Yaw)) > 1, "mouse look turns on the second run");

        // Carried thread and woven silk.
        site = g.sites[0];
        Place(g, site.anchorA.position);
        Check(g.StartThread(site), "a thread can be started on the second run");
        await Frames(2);
        var carried = GameObject.Find("Carried thread").GetComponent<LineRenderer>();
        Check(carried.enabled, "a silk thread trails from the anchor while weaving");
        Place(g, site.anchorB.position);
        Check(g.FinishThread(), "the thread can be finished");
        await Frames(2);
        Check(!carried.enabled && site.silkVisual.activeSelf, "the carried thread hides and the woven web shows");

        // Death and retry.
        Place(g, new Vector3(0, -3.7f, 10));
        g.threat.BeginWarning(g.motor.transform.position);
        Check(g.threat.IsWarning, "a footstep warning starts on the spider");
        await Task.Delay(3300);
        Check(g.State == RoofGame.Phase.Lost, "staying in the footstep shadow loses the night");
        Check(Cursor.visible && Cursor.lockState == CursorLockMode.None, "the loss screen frees the cursor");
        previous = g; previous.Restart();
        g = await FreshNight(previous);
        Check(g.State == RoofGame.Phase.Title && g.Meals == 0 && Time.timeScale == 1, "retry after a death restores a fresh night");
        g.StartRun(); await Frames(2);
        Check(g.State == RoofGame.Phase.Playing, "a third run starts after the death");
    }

    static async Task<RoofGame> FreshNight(RoofGame previous)
    {
        for (int i = 0; i < 1000; i++)
        {
            var g = UnityEngine.Object.FindFirstObjectByType<RoofGame>();
            if (g && g != previous && g.State == RoofGame.Phase.Title) { await Frames(3); return g; }
            await Task.Delay(10);
        }
        throw new Exception("No fresh RoofGame reached the title screen.");
    }

    static async Task Frames(int count)
    {
        int target = Time.frameCount + count;
        while (Time.frameCount < target) await Task.Delay(5);
    }

    static void Place(RoofGame g, Vector3 point)
    {
        var controller = g.motor.GetComponent<CharacterController>();
        controller.enabled = false; g.motor.transform.position = point + Vector3.up * .35f; controller.enabled = true;
        g.motor.cameraAnchor.position = g.motor.transform.position;
    }

    static float Top(RectTransform space, RectTransform rect) => Edge(space, rect, 1);
    static float Bottom(RectTransform space, RectTransform rect) => Edge(space, rect, 0);
    static float Edge(RectTransform space, RectTransform rect, int corner)
    {
        var corners = new Vector3[4]; rect.GetWorldCorners(corners); // 0 bottom-left, 1 top-left
        return space.InverseTransformPoint(corners[corner]).y;
    }

    // ------------------------------------------------------------------ review screenshots

    const string CaptureKey = "UnderOneRoof.Capture";

    [MenuItem("Under One Roof/5  Capture review screenshots")]
    static void CaptureShots()
    {
        if (EditorApplication.isPlaying || SceneManager.GetActiveScene().path != ScenePath) return;
        SessionState.SetBool(CaptureKey, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void HookCapture() => EditorApplication.playModeStateChanged += async change =>
    {
        if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(CaptureKey, false)) return;
        SessionState.SetBool(CaptureKey, false);
        RoofGame.PointerLocked = () => true;
        try
        {
            var g = await FreshNight(null);
            await Task.Delay(800); await ShotAndWait("1-title");
            g.StartRun(); await Frames(2);
            g.Pause(); await Task.Delay(600); await ShotAndWait("2-pause"); g.Resume();
            foreach (var site in new[] { g.sites[0], g.sites[2] })
            { Place(g, site.anchorA.position); g.StartThread(site); Place(g, site.anchorB.position); g.FinishThread(); }
            var lamp = g.sites[2];
            Place(g, lamp.anchorA.position); g.StartThread(g.sites[1]); // nothing near: harmless
            Vector3 ahead = Vector3.ProjectOnPlane(g.gameCamera.transform.forward, Vector3.up).normalized;
            Place(g, lamp.Center - ahead * 6f);
            await Task.Delay(1500); await ShotAndWait("3-lamp-web");
            var shelf = g.sites[0];
            ahead = Vector3.ProjectOnPlane(g.gameCamera.transform.forward, Vector3.up).normalized;
            Place(g, shelf.Center - ahead * 6f);
            await Task.Delay(1500); await ShotAndWait("4-shelf-web");
            Place(g, new Vector3(0, -3.7f, 8));
            var meal = g.sites[0]; meal.Tick(meal.catchSeconds); Place(g, meal.Center); g.Collect(meal); // earn silk back
            Place(g, g.sites[1].anchorA.position); g.StartThread(g.sites[1]);
            Place(g, g.sites[1].anchorA.position + new Vector3(1.6f, 0, 0));
            await Task.Delay(800); await ShotAndWait("5-carrying-thread");
            g.threat.BeginWarning(g.motor.transform.position + new Vector3(0, 0, 3)); await Task.Delay(2300); await ShotAndWait("6-footstep");
        }
        catch (Exception e) { Debug.LogError("[UnderOneRoof] capture failed: " + e); }
        finally
        {
            RoofGame.PointerLocked = () => Cursor.lockState == CursorLockMode.Locked;
            EditorApplication.ExitPlaymode();
        }
    };

    static void Shot(string name) => ScreenCapture.CaptureScreenshot(Path.GetFullPath("Logs/UnderOneRoof-shot-" + name + ".png"));
    static async Task ShotAndWait(string name) { Shot(name); await Frames(3); }

    // ------------------------------------------------------------------ builds

    [MenuItem("Under One Roof/3  Build WebGL and run (development)")]
    static void BuildDevelopment() => Build(true);

    [MenuItem("Under One Roof/4  Build WebGL and run (release)")]
    static void BuildRelease() => Build(false);

    static void Build(bool development)
    {
        if (EditorApplication.isPlaying) { Debug.LogError("[UnderOneRoof] Stop Play mode first."); return; }
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
        PlayerSettings.WebGL.exceptionSupport = development ? WebGLExceptionSupport.FullWithStacktrace : WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true; // works on hosts that don't send Content-Encoding
        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = development ? "Builds/WebGL-Dev" : "Builds/WebGL",
            target = BuildTarget.WebGL,
            options = BuildOptions.AutoRunPlayer | (development ? BuildOptions.Development : BuildOptions.None),
        };
        var summary = BuildPipeline.BuildPlayer(options).summary;
        File.AppendAllText(BuildLog, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {(development ? "development" : "release")}  {summary.result}  " +
            $"errors={summary.totalErrors} warnings={summary.totalWarnings} size={summary.totalSize / 1048576f:0.0}MB " +
            $"time={summary.totalTime:mm\\:ss}  {summary.outputPath}\n");
    }
}
