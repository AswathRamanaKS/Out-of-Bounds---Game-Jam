using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// Builds (or rebuilds) everything the human intro needs in UOR_Garden under one root,
/// "Cinematic_HumanIntro", and wires it to UORGame. Re-running replaces the root; nothing else in the
/// scene is modified except UORGame's new references.
public static class HumanIntroSceneBuilder
{
    const string RootName = "Cinematic_HumanIntro";
    const string MatDir = "Assets/UOR/Cinematic/Materials/";
    public static readonly Vector3 TvPos = new Vector3(-326f, 0.5f, -170f);

    [MenuItem("UOR/Cinematic/Build Human Intro In Scene")]
    public static string Build()
    {
        var old = GameObject.Find(RootName);
        if (old) Object.DestroyImmediate(old);
        var root = new GameObject(RootName);
        var house = GameObject.Find("UOR_House").transform;

        // ---- Human -------------------------------------------------------------------------------------
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HumanRigBuilder.PrefabPath);
        var humanGo = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
        humanGo.name = "Human";
        humanGo.transform.localScale = Vector3.one * 20f;
        humanGo.transform.position = new Vector3(-101f, 0.5f, -275.6f);
        var actor = humanGo.GetComponent<HumanActor>();

        // ---- Front door from the house FBX, on a hinge ---------------------------------------------------
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/House/UOR_House.fbx");
        var doorSrc = fbx.transform.Find("Front_Door");
        var hinge = new GameObject("FrontDoor_Hinge").transform;
        hinge.SetParent(root.transform, false);
        var door = Object.Instantiate(doorSrc.gameObject);
        door.name = "Front_Door";
        door.transform.SetPositionAndRotation(house.TransformPoint(doorSrc.localPosition), house.rotation * doorSrc.localRotation);
        door.transform.localScale = Vector3.Scale(house.lossyScale, doorSrc.localScale);
        var doorBounds = door.GetComponent<Renderer>().bounds;
        door.transform.position += Vector3.up * (0.5f - doorBounds.min.y); // sits on the floor, not sunk into it
        doorBounds = door.GetComponent<Renderer>().bounds;
        hinge.position = new Vector3(doorBounds.max.x, 0.5f, doorBounds.center.z);
        door.transform.SetParent(hinge, true);
        var doorCol = door.AddComponent<BoxCollider>();

        // ---- Materials -----------------------------------------------------------------------------------
        var toon = Shader.Find("UOR/Toon");
        Material M(string name, Color c)
        {
            string p = MatDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(toon); AssetDatabase.CreateAsset(m, p); }
            m.shader = toon; m.color = c;
            EditorUtility.SetDirty(m);
            return m;
        }
        Material U(string name, Color c)
        {
            string p = MatDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find("Unlit/Color")); AssetDatabase.CreateAsset(m, p); }
            m.shader = Shader.Find("Unlit/Color"); m.color = c;
            EditorUtility.SetDirty(m);
            return m;
        }
        var leather = M("Prop_BagLeather", new Color(0.24f, 0.15f, 0.1f));
        var leather2 = M("Prop_BagFlap", new Color(0.32f, 0.2f, 0.13f));
        var glass = M("Prop_BottleGlass", new Color(0.18f, 0.42f, 0.24f));
        var cap = M("Prop_Cap", new Color(0.8f, 0.75f, 0.6f));
        var plastic = M("Prop_RemotePlastic", new Color(0.09f, 0.09f, 0.1f));
        var red = M("Prop_Red", new Color(0.8f, 0.2f, 0.15f));
        var fridgeGreen = M("Prop_FridgeGreen", new Color(0.47f, 0.72f, 0.46f));
        var chrome = M("Prop_Chrome", new Color(0.82f, 0.85f, 0.86f));
        var fridgeInside = U("Prop_FridgeInside", new Color(0.78f, 0.88f, 0.95f));
        var shelf = M("Prop_FridgeShelf", new Color(0.86f, 0.92f, 0.96f));
        var wood = M("Prop_TVCabinet", new Color(0.46f, 0.29f, 0.17f));
        var tvBody = M("Prop_TVBody", new Color(0.36f, 0.5f, 0.49f));
        var tvDark = M("Prop_TVBezel", new Color(0.12f, 0.13f, 0.13f));
        var screen = U("Prop_TVScreen", new Color(0.03f, 0.04f, 0.045f));

        // ---- Bag, bottle, remote --------------------------------------------------------------------------
        var bag = new GameObject("Bag").transform; bag.SetParent(root.transform, false);
        Box("Body", bag, new Vector3(0f, 0f, 0f), new Vector3(8.5f, 6.5f, 2.8f), leather);
        Box("Flap", bag, new Vector3(0f, 1.6f, 1.45f), new Vector3(8.6f, 3.6f, 0.3f), leather2);
        Box("StrapL", bag, new Vector3(-3.2f, 4.6f, 0f), new Vector3(0.5f, 2.8f, 0.4f), leather2);
        Box("StrapR", bag, new Vector3(3.2f, 4.6f, 0f), new Vector3(0.5f, 2.8f, 0.4f), leather2);
        Box("StrapTop", bag, new Vector3(0f, 6.0f, 0f), new Vector3(6.9f, 0.5f, 0.4f), leather2);

        var bottle = new GameObject("Bottle").transform; bottle.SetParent(root.transform, false);
        Prim(PrimitiveType.Cylinder, "Body", bottle, new Vector3(0f, 0f, 0f), new Vector3(1.5f, 1.6f, 1.5f), glass);
        Prim(PrimitiveType.Cylinder, "Neck", bottle, new Vector3(0f, 2.3f, 0f), new Vector3(0.6f, 0.8f, 0.6f), glass);
        Prim(PrimitiveType.Cylinder, "Cap", bottle, new Vector3(0f, 3.2f, 0f), new Vector3(0.7f, 0.15f, 0.7f), cap);

        var remote = new GameObject("Remote").transform; remote.SetParent(root.transform, false);
        Box("Body", remote, Vector3.zero, new Vector3(1.3f, 0.6f, 3.8f), plastic);
        Box("Button", remote, new Vector3(0f, 0.35f, 1.2f), new Vector3(0.45f, 0.2f, 0.45f), red);

        // ---- Fridge: proxy door on a hinge, lit interior, cold light --------------------------------------
        var fridge = new GameObject("FridgeProxy").transform; fridge.SetParent(root.transform, false);
        var fHinge = new GameObject("FridgeDoor_Hinge").transform; fHinge.SetParent(fridge, false);
        fHinge.position = new Vector3(9.6f, 3f, 71.5f);
        Box("Door", fHinge, new Vector3(-1f, 23f, -17.25f), new Vector3(2f, 46f, 34.5f), fridgeGreen);
        Box("Handle", fHinge, new Vector3(-2.6f, 25f, -31.8f), new Vector3(1.2f, 14f, 1.2f), chrome);
        var interior = new GameObject("FridgeInterior").transform; interior.SetParent(fridge, false);
        Box("Back", interior, new Vector3(9.8f, 26f, 54.25f), new Vector3(0.4f, 45f, 34f), fridgeInside);
        foreach (float y in new[] { 15f, 30f, 41f })
            Box("Shelf", interior, new Vector3(9.0f, y, 54.25f), new Vector3(1.6f, 0.5f, 33f), shelf);
        Box("Milk", interior, new Vector3(8.6f, 34f, 46f), new Vector3(2.2f, 7f, 3f), shelf);
        Box("Jar", interior, new Vector3(8.7f, 18f, 64f), new Vector3(2f, 5f, 3.2f), red);
        Box("Box", interior, new Vector3(8.7f, 43.5f, 60f), new Vector3(2f, 4.5f, 7f), leather2);
        Box("Greens", interior, new Vector3(8.7f, 17.5f, 44f), new Vector3(2f, 4f, 6f), fridgeGreen);
        var fLight = NewLight("FridgeLight", fridge, new Vector3(4f, 28f, 48f), new Color(0.8f, 0.92f, 1f), 0f, 75f, LightRenderMode.ForcePixel);

        // ---- TV: cabinet + retro CRT facing the couch ------------------------------------------------------
        var tvRoot = new GameObject("TV_Set").transform; tvRoot.SetParent(root.transform, false);
        tvRoot.SetPositionAndRotation(TvPos, Quaternion.Euler(0f, 90f, 0f)); // local +Z faces the couch (east)
        Box("Cabinet", tvRoot, new Vector3(0f, 6f, 0f), new Vector3(30f, 12f, 14f), wood);
        Box("CabinetDoorL", tvRoot, new Vector3(-7.2f, 6f, 7.05f), new Vector3(13.5f, 9.5f, 0.3f), leather2);
        Box("CabinetDoorR", tvRoot, new Vector3(7.2f, 6f, 7.05f), new Vector3(13.5f, 9.5f, 0.3f), leather2);
        var tvBox = new GameObject("TV").transform; tvBox.SetParent(tvRoot, false);
        tvBox.localPosition = new Vector3(0f, 19.5f, 0f);
        Box("Body", tvBox, Vector3.zero, new Vector3(21f, 15f, 13f), tvBody);
        Box("Bezel", tvBox, new Vector3(-1.8f, 0f, 6.55f), new Vector3(15.5f, 12f, 0.3f), tvDark);
        var scr = Box("Screen", tvBox, new Vector3(-1.8f, 0f, 6.75f), new Vector3(13.6f, 10.2f, 0.2f), screen);
        Box("Knob1", tvBox, new Vector3(7.6f, 3f, 6.6f), new Vector3(1.6f, 1.6f, 0.6f), tvDark);
        Box("Knob2", tvBox, new Vector3(7.6f, -1f, 6.6f), new Vector3(1.6f, 1.6f, 0.6f), tvDark);
        var ant1 = Prim(PrimitiveType.Cylinder, "AntennaL", tvBox, new Vector3(-3f, 12.5f, -1f), new Vector3(0.25f, 5.5f, 0.25f), chrome);
        ant1.localRotation = Quaternion.Euler(0f, 0f, 25f);
        var ant2 = Prim(PrimitiveType.Cylinder, "AntennaR", tvBox, new Vector3(3f, 12.5f, -1f), new Vector3(0.25f, 5.5f, 0.25f), chrome);
        ant2.localRotation = Quaternion.Euler(0f, 0f, -25f);
        var tvLight = NewLight("TVGlow", tvBox, new Vector3(-1.8f, 0f, 9f), new Color(0.6f, 0.75f, 1f), 0f, 170f, LightRenderMode.ForcePixel);
        tvLight.transform.localPosition = new Vector3(-1.8f, 0f, 9f);
        tvLight.gameObject.SetActive(false);
        var tvSet = tvBox.gameObject.AddComponent<UORTVSet>();
        tvSet.screen = scr.GetComponent<Renderer>();
        tvSet.glow = tvLight;
        tvSet.glowIntensity = 2.3f;

        // ---- Night: warm practicals, rain outside --------------------------------------------------------
        var nightGo = new GameObject("Night"); nightGo.transform.SetParent(root.transform, false);
        var night = nightGo.AddComponent<UORNight>();
        var hall = NewLight("Night_HallLamp", nightGo.transform, new Vector3(-100f, 46f, -212f), new Color(1f, 0.72f, 0.45f), 1.15f, 95f, LightRenderMode.Auto);
        var living = NewLight("Night_DeskLamp", nightGo.transform, new Vector3(-186f, 31f, -130f), new Color(1f, 0.7f, 0.42f), 0.75f, 60f, LightRenderMode.Auto);
        var floorLamp = NewLight("Night_FloorLamp", nightGo.transform, new Vector3(-300f, 30f, -118f), new Color(1f, 0.66f, 0.4f), 0.6f, 95f, LightRenderMode.Auto);
        hall.gameObject.SetActive(false); living.gameObject.SetActive(false); floorLamp.gameObject.SetActive(false);
        var rainFront = Rain("Rain_Front", nightGo.transform, new Vector3(-150f, 150f, -305f), new Vector3(340f, 1f, 70f), 900);
        var rainBack = Rain("Rain_Garden", nightGo.transform, new Vector3(-80f, 150f, 230f), new Vector3(300f, 1f, 130f), 1100);
        night.moon = GameObject.Find("Sun")?.GetComponent<Light>();
        night.practicals = new[] { hall, living, floorLamp };
        night.dimAtNight = new Light[0];
        night.rain = new[] { rainFront, rainBack };

        // ---- Cinematic camera ----------------------------------------------------------------------------
        var gameplayCam = Camera.main;
        var camGo = new GameObject("CineCamera"); camGo.transform.SetParent(root.transform, false);
        var cam = camGo.AddComponent<Camera>();
        cam.enabled = false;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.025f, 0.035f, 0.07f);
        cam.nearClipPlane = 0.3f; cam.farClipPlane = 1200f;
        cam.allowHDR = gameplayCam ? gameplayCam.allowHDR : true;
        cam.allowMSAA = true;
        cam.depth = gameplayCam ? gameplayCam.depth + 1 : 1;
        night.cameras = new[] { gameplayCam, cam };

        // ---- Markers ---------------------------------------------------------------------------------------
        var entrance = Marker("Goal_Entrance", root.transform, new Vector3(-92f, 1f, -245f));
        var webGoal = Marker("Goal_LivingRoomWindow", root.transform, new Vector3(-264f, 34f, -264f));

        // ---- Director ---------------------------------------------------------------------------------------
        var director = root.AddComponent<HumanIntroCinematic>();
        director.human = actor;
        director.cineCamera = cam;
        director.gameplayCamera = gameplayCam;
        director.spiderRoot = GameObject.Find("SpiderPlayer")?.transform;
        director.lab = Object.FindFirstObjectByType<TraversalLab>();
        director.night = night;
        director.tv = tvSet;
        director.frontDoorHinge = hinge;
        director.bag = bag;
        director.bottle = bottle;
        director.remote = remote;
        director.fridgeDoorHinge = fHinge;
        director.fridgeProxy = fridge.gameObject;
        director.fridgeInterior = interior.gameObject;
        director.fridgeLight = fLight;

        // Props start hidden; the director shows them.
        bag.gameObject.SetActive(false);
        bottle.gameObject.SetActive(false);
        remote.gameObject.SetActive(false);
        fridge.gameObject.SetActive(false);

        // ---- Hook into the level flow -----------------------------------------------------------------------
        var game = Object.FindFirstObjectByType<UORGame>();
        if (game)
        {
            Undo.RecordObject(game, "Wire human intro");
            game.entranceGoal = entrance;
            game.intro = director;
            game.webGoal = webGoal;
            EditorUtility.SetDirty(game);
        }
        EditorSceneManager.MarkSceneDirty(root.scene);
        AssetDatabase.SaveAssets();
        return $"built: door bounds {doorBounds.min} -> {doorBounds.max}, hinge {hinge.position}, collider {doorCol.size}";
    }

    static Transform Box(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat)
        => Prim(PrimitiveType.Cube, name, parent, localPos, size, mat);

    static Transform Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return go.transform;
    }

    static Light NewLight(string name, Transform parent, Vector3 worldPos, Color c, float intensity, float range, LightRenderMode mode)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = worldPos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = c; l.intensity = intensity; l.range = range;
        l.shadows = LightShadows.None;
        l.renderMode = mode;
        return l;
    }

    static Transform Marker(string name, Transform parent, Vector3 pos)
    {
        var t = new GameObject(name).transform; t.SetParent(parent, false); t.position = pos; return t;
    }

    static ParticleSystem Rain(string name, Transform parent, Vector3 pos, Vector3 box, int rate)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.SetActive(false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.playOnAwake = true;
        main.startLifetime = 0.95f;
        main.startSpeed = 0f;
        main.startSize = 0.35f;
        main.startColor = new Color(0.62f, 0.72f, 0.9f, 0.32f);
        main.maxParticles = rate + 200;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.prewarm = true;
        var em = ps.emission; em.rateOverTime = rate;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = box;
        var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-8f, -4f); vel.y = new ParticleSystem.MinMaxCurve(-175f, -150f); vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.045f;
        r.lengthScale = 1f;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "Rain.mat");
        if (!mat)
        {
            mat = new Material(Shader.Find("Legacy Shaders/Particles/Alpha Blended"));
            mat.mainTexture = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
            AssetDatabase.CreateAsset(mat, MatDir + "Rain.mat");
        }
        r.sharedMaterial = mat;
        return ps;
    }
}
