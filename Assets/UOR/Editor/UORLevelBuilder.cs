using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Builds the playable garden level from the Blender exports (house + garden FBX, creature FBXs) and the
/// SpiderPlayer prefab, and makes the WebGL build. Re-run after any re-export from Blender.
public static class UORLevelBuilder
{
    /// House metres -> Unity units. The spider is ~0.12 house metres across.
    public const float S = 20f;
    public const string ScenePath = "Assets/UOR/Scenes/UOR_Garden.unity";
    const string MatDir = "Assets/UOR/Materials", AnimDir = "Assets/UOR/Animators";
    const string HouseFbx = "Assets/Art/House/UOR_House.fbx";
    const string PlayerPrefab = "Assets/CoreMechanics/Prefabs/SpiderPlayer.prefab";
    const string FlyPrefab = "Assets/CoreMechanics/Prefabs/Fly_PROXY.prefab";
    static readonly string[] NoCollider =
    {
        "Garden_GrassTufts", "Garden_FlowerBorder", "Ext_GlassShards", "Ext_GlassCracks", "Porch_HangingBasket",
        "Porch_Vine", "Porch_Clutter", "Porch_ShadePlants",
        // these get simple, gap-free colliders in AddCollisionProxies instead of their detailed mesh
        "Ext_KitchenFacade", "Ext_KitchenWindowGlass", "Garden_PorchDeck", "Garden_Fence", "Porch_Trellis",
        "Garden_TomatoBed", "Garden_VeggieBed", "Garden_Sunflowers", "Porch_PottedSunflower", "Porch_PottingBench",
        "Interior", "Front_Door",
    };

    static Transform world;
    static Matrix4x4 b2w;   // Blender (house metres) -> Unity world

    [MenuItem("UOR/1 Build garden level")]
    public static void BuildLevel()
    {
        controllers.Clear(); cache.Clear();
        Directory.CreateDirectory(MatDir); Directory.CreateDirectory(AnimDir); Directory.CreateDirectory("Assets/UOR/Scenes");
        AssetDatabase.Refresh();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ---- world: house + garden
        world = new GameObject("World").transform;
        world.localScale = Vector3.one * S;
        var house = Spawn(HouseFbx, "UOR_House", world);
        house.transform.localPosition = Vector3.zero;
        Restyle(house);
        foreach (var mf in house.GetComponentsInChildren<MeshFilter>(true))
        {
            mf.gameObject.isStatic = true;
            if (NoCollider.Contains(mf.name) || !mf.sharedMesh) continue;
            mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        }
        SolveMapping(house.transform);
        AddCollisionProxies();
        SimplifyInterior(house.transform.Find("Interior"));
        var staticDoor = house.transform.Find("Front_Door");
        if (staticDoor) staticDoor.gameObject.SetActive(false);   // the intro builds a hinged copy

        Vector3 spawn = B(-0.35f, 21.9f, 0f);   // just inside the fence gap (the spawn marker sits outside the lawn)
        Vector3 window = Marker(house, "Entry_KitchenWindow");
        Vector3 sink = Marker(house, "Route_08_SinkCounter");
        Vector3 toGarden = Flat(spawn - window).normalized;

        // ---- light & atmosphere
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.92f, 0.80f);
        sun.intensity = 1.15f;
        sun.shadows = LightShadows.Hard;
        sun.shadowStrength = 0.75f;
        sun.shadowBias = 0.08f; sun.shadowNormalBias = 0.6f;
        Vector3 side = Vector3.Cross(Vector3.up, toGarden);
        sun.transform.rotation = Quaternion.LookRotation((-toGarden * 0.55f + side * 0.35f + Vector3.down * 0.85f).normalized);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.68f, 0.80f);
        RenderSettings.ambientEquatorColor = new Color(0.56f, 0.56f, 0.52f);
        RenderSettings.ambientGroundColor = new Color(0.34f, 0.32f, 0.27f);
        RenderSettings.skybox = null;
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.66f, 0.78f, 0.88f);
        RenderSettings.fogStartDistance = 120f; RenderSettings.fogEndDistance = 420f;
        var lamp = new GameObject("Kitchen lamp").AddComponent<Light>();
        lamp.type = LightType.Point; lamp.color = new Color(1f, 0.74f, 0.45f); lamp.intensity = 1.6f; lamp.range = S * 2.2f;
        lamp.transform.position = sink - toGarden * S * 0.4f + Vector3.up * S * 0.6f;
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.shadowDistance = 110f;
            QualitySettings.shadowCascades = 2;
            QualitySettings.shadows = ShadowQuality.HardOnly;
        }

        // ---- player
        var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab));
        player.name = "SpiderPlayer";
        player.transform.SetPositionAndRotation(spawn + Vector3.up * 0.8f, Quaternion.LookRotation(-(-toGarden), Vector3.up));
        var lab = player.GetComponentInChildren<TraversalLab>();
        var spider = player.GetComponentInChildren<SpiderTraversal>();
        if (spider) spider.jumpSpeed = 6f * 1.4142f;   // 2x the jump height of the kit default (6)
        var cam = player.GetComponentInChildren<Camera>();
        if (cam)
        {
            cam.farClipPlane = 1200f; cam.nearClipPlane = 0.05f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = RenderSettings.fogColor;
        }
        var view = player.GetComponentInChildren<TraversalCamera>();
        if (view)
        {
            view.minPitch = -84f;          // look nearly straight up (web anchors overhead)
            view.maxPitch = 78f;
            view.recenterDelay = 2.5f;     // don't snap back down right after looking up
            view.recenterSpeed = 25f;
            view.distance = 6.5f;
            view.collisionRadius = 0.4f;
        }
        var aim = player.GetComponentInChildren<WebAim>();
        if (aim && aim.line) aim.line.widthMultiplier = 0.14f;       // the silk must read at this distance
        var webBuilder = player.GetComponentInChildren<WebBuilder>();
        if (webBuilder)
        {
            webBuilder.reach = 26f; webBuilder.minSpan = 2f; webBuilder.maxSpan = 30f; webBuilder.minArea = 6f;
            webBuilder.netCapacity = 4; webBuilder.netEscapeTime = 30f; webBuilder.maxWebs = 4;
            webBuilder.previewWidth = 0.18f; webBuilder.markerSize = 1.1f;
        }
        var harvester = player.GetComponentInChildren<WebHarvester>();
        if (harvester) harvester.reach = 20f;   // nets here are a metre tall: wrap from the sill
        // spider model faces -Z (modelForwardYaw 180): its root looks away from where it walks.
        Quaternion faceHouse = Quaternion.LookRotation(toGarden, Vector3.up);
        if (spider) spider.transform.SetPositionAndRotation(spawn + Vector3.up * 0.8f, faceHouse);

        var game = new GameObject("Game").AddComponent<UORGame>();
        game.lab = lab; game.spider = spider;
        var respawn = new GameObject("Respawn").transform;
        respawn.SetPositionAndRotation(spawn + Vector3.up * 0.8f, faceHouse);
        respawn.SetParent(game.transform, true);
        if (lab) lab.startPoint = respawn;
        game.respawn = respawn;
        var goal = new GameObject("Goal_KitchenWindow").transform; goal.position = B(-4.33f, 7.45f, 1.56f); goal.SetParent(game.transform, true);
        game.windowGoal = goal; game.goalRadius = S * 0.2f;
        {
            Vector3 za = B(-5.75f, 7.05f, 1.40f), zb = B(-3.90f, 7.69f, 2.85f);
            var zone = new Bounds((za + zb) * 0.5f, Vector3.zero);
            zone.Encapsulate(za); zone.Encapsulate(zb);
            game.windowZone = zone;
        }
        var kitchen = new GameObject("Spawn_Kitchen").transform;
        kitchen.SetPositionAndRotation(sink + Vector3.up * 0.8f, Quaternion.LookRotation(toGarden, Vector3.up));
        kitchen.SetParent(game.transform, true);
        game.kitchenSpawn = kitchen;

        // ---- creatures
        var creatures = new GameObject("Creatures").transform;
        foreach (var n in new[] { "Threat_Mantis_1_TomatoTeepee", "Threat_Mantis_2_EastSunflowers", "Threat_Mantis_3_PorchSunflower" })
            AddMantis(house, creatures, n);
        AddGecko(house, creatures, "Gecko A (porch ceiling)", B(-6.15f, 8.05f, 3.555f), B(-6.15f, 13.1f, 3.555f), Vector3.down);
        AddGecko(house, creatures, "Gecko B (porch post)", Marker(house, "Patrol_Gecko_2_A"), Marker(house, "Patrol_Gecko_2_B"), -GardenAxis());
        AddGecko(house, creatures, "Gecko C (wall by drainpipe)", Marker(house, "Patrol_Gecko_3_A"), Marker(house, "Patrol_Gecko_3_B"), GardenAxis());
        AddMantis(house, creatures, null, B(-6.8f, 15.4f, 1.05f), "A");
        AddMantis(house, creatures, null, B(-4.2f, 15.4f, 1.25f), "C");
        AddMantis(house, creatures, null, B(-8.2f, 13.0f, 0.95f), "Hedge");
        AddGecko(house, creatures, "Gecko D (west fence)", B(-8.78f, 12.0f, 0.8f), B(-8.78f, 19.0f, 1.2f), (B(1f, 0f, 0f) - B(0f, 0f, 0f)).normalized);
        AddGecko(house, creatures, "Gecko E (east fence)", B(6.98f, 11.5f, 0.9f), B(6.98f, 16.0f, 0.6f), (B(-1f, 0f, 0f) - B(0f, 0f, 0f)).normalized);
        AddRobin(house, creatures, spawn);
        AddLawnHawk(house, creatures, spawn);
        AddHopper(creatures, B(1.6f, 18.4f, 0f));
        AddHopper(creatures, B(-5.2f, 19.8f, 0f), 1.0f);
        AddHopper(creatures, B(-2.6f, 12.4f, 0f), 1.0f);

        // ---- flies, anchors
        AddFlies(house);
        AddAnchors(house);
        AddNightInsects(game, player);

        // the human intro (Codex's cinematic) and the night state, wired into the level flow
        if (AssetDatabase.LoadAssetAtPath<GameObject>(HumanRigBuilder.PrefabPath)) HumanIntroSceneBuilder.Build();
        game.night = Object.FindFirstObjectByType<UORNight>();
        game.sun = sun;
        game.viewCamera = cam;

        // the ending: shadow reveal -> chase -> shelter repair -> realization
        var chase = game.gameObject.AddComponent<UORChase>();
        chase.game = game;
        chase.human = Object.FindFirstObjectByType<HumanActor>(FindObjectsInactive.Include);
        chase.night = game.night;
        chase.mainCamera = cam;
        chase.lab = lab;
        chase.ordinaryHuman = AddOrdinaryMan();
        game.chase = chase;
        if (WithPrologue) AddPrologue(game, spider);

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("UOR: garden level built -> " + ScenePath);
    }

    // ------------------------------------------------------------------ prologue (Domino Protocol opening)
    /// Set false to start straight in the garden (the pre-prologue game).
    const bool WithPrologue = true;

    static void AddPrologue(UORGame game, SpiderTraversal spider)
    {
        var root = new GameObject("Prologue (tree, bird, other spider)").transform;
        var bark = Mat("Prologue bark", new Color(0.36f, 0.24f, 0.15f));
        var leaf = Mat("Prologue leaves", new Color(0.24f, 0.45f, 0.2f));
        // two trees beyond the back fence, a gap between their branches, a flexible branch above the gap
        Limb(root, "Tree 1", new Vector3(-30f, 0f, 500f), new Vector3(-30f, 150f, 500f), 5f, bark);
        Limb(root, "Tree 2", new Vector3(90f, 0f, 500f), new Vector3(90f, 160f, 500f), 5f, bark);
        Limb(root, "Our branch", new Vector3(-30f, 110f, 500f), new Vector3(2f, 110f, 500f), 1.8f, bark);
        Limb(root, "Other spider's branch", new Vector3(90f, 110f, 500f), new Vector3(40f, 110f, 500f), 1.8f, bark);
        foreach (var c in new[] { new Vector3(-30f, 152f, 500f), new Vector3(90f, 162f, 500f), new Vector3(-12f, 128f, 506f), new Vector3(70f, 150f, 492f) })
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Sphere); b.name = "Leaves"; b.transform.SetParent(root, false);
            b.transform.position = c; b.transform.localScale = new Vector3(40f, 26f, 40f);
            b.GetComponent<Renderer>().sharedMaterial = leaf; Object.DestroyImmediate(b.GetComponent<Collider>());
        }
        var flex = new GameObject("Flexible branch (pivot)").transform; flex.SetParent(root, false); flex.position = new Vector3(90f, 128f, 500f);
        var flexLimb = Limb(flex, "Flexible branch", new Vector3(90f, 128f, 500f), new Vector3(12f, 128f, 500f), 1.6f, bark);
        PrologueAnchor(flex, new Vector3(18f, 126.4f, 500f));   // snaps the aim: the obvious place to swing from

        var pro = root.gameObject.AddComponent<UORPrologue>();
        pro.game = game; pro.spider = spider;
        pro.start = new GameObject("Prologue start").transform; pro.start.SetParent(root, false);
        pro.start.SetPositionAndRotation(new Vector3(-8f, 111.8f, 500f), Quaternion.LookRotation(Vector3.right));
        pro.flexBranch = flex; pro.flexCollider = flexLimb.GetComponent<Collider>();
        pro.gardenDrop = game.respawn;

        // the other spider: a copy of our spider's model, nothing that moves or thinks
        var other = Object.Instantiate(spider.gameObject, root);
        other.name = "Other spider";
        foreach (var mb in other.GetComponentsInChildren<Behaviour>(true)) if (!(mb is Animator)) Object.DestroyImmediate(mb);
        foreach (var c in other.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (var lr in other.GetComponentsInChildren<LineRenderer>(true)) Object.DestroyImmediate(lr);
        other.transform.SetPositionAndRotation(new Vector3(52f, 111.8f, 500f), Quaternion.LookRotation(Vector3.left));
        pro.otherSpider = other.transform;

        // the bird: the existing robin, perched on the flexible branch; a collider so silk can catch on it
        var bird = Creature(root, "Prologue bird", "Assets/Art/Creatures/Robin/Robin.fbx", out var anim);
        bird.position = new Vector3(66f, 130.5f, 500f);
        bird.gameObject.layer = 0;
        bird.gameObject.AddComponent<SphereCollider>().radius = 3f;
        pro.bird = bird; pro.birdAnim = anim;
        PrologueAnchor(bird, bird.position);   // silk snaps onto the bird too
        // ground under the trees, and the whole scene moved far from the house (out of sight, past the fog)
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cylinder); ground.name = "Prologue ground";
        ground.transform.SetParent(root, false); ground.transform.position = new Vector3(30f, -1f, 500f);
        ground.transform.localScale = new Vector3(900f, 1f, 900f);
        ground.GetComponent<Renderer>().sharedMaterial = Mat("Prologue grass", new Color(0.38f, 0.6f, 0.3f));
        root.position += new Vector3(6000f, 0f, 0f);
        pro.start.rotation = Quaternion.LookRotation(Vector3.left);   // the model faces -Z of its root: this faces the gap
    }

    static void PrologueAnchor(Transform parent, Vector3 at)
    {
        var a = new GameObject("Anchor (prologue)").transform;
        a.position = at; a.SetParent(parent, true); a.gameObject.layer = 2;
        var glow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.DestroyImmediate(glow.GetComponent<Collider>());
        glow.name = "Glow"; glow.layer = 2;
        glow.transform.SetParent(a, false); glow.transform.localScale = Vector3.one * 1.2f;
        glow.GetComponent<Renderer>().sharedMaterial = Mat("UOR Anchor glow", "Unlit/Color", new Color(1f, 0.82f, 0.4f));
        a.gameObject.AddComponent<WebAnchor>().glow = glow.transform;
    }

    static Transform Limb(Transform parent, string name, Vector3 a, Vector3 b, float radius, Material m)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); g.name = name;
        g.transform.SetParent(parent, true);
        g.transform.position = (a + b) * 0.5f;
        g.transform.rotation = Quaternion.FromToRotation(Vector3.up, b - a);
        g.transform.localScale = new Vector3(radius * 2f, (b - a).magnitude * 0.5f, radius * 2f);
        g.GetComponent<Renderer>().sharedMaterial = m;
        g.isStatic = false;
        return g.transform;
    }

    static Material Mat(string name, Color c)
    {
        string path = "Assets/UOR/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("UOR/Toon")); AssetDatabase.CreateAsset(m, path); }
        m.color = c; EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------ the ordinary man (ending)
    const string ManFbx = "Assets/Art/CartoonMan/Jake.fbx";

    /// The cartoon man shown after the realization. Light import (no blend shapes, small textures for WebGL),
    /// scaled to the silhouette's height, hidden until the ending.
    static Transform AddOrdinaryMan()
    {
        var mi = AssetImporter.GetAtPath(ManFbx) as ModelImporter;
        if (!mi) return null;
        bool dirty = false;
        if (mi.importBlendShapes) { mi.importBlendShapes = false; dirty = true; }
        if (mi.importAnimation) { mi.importAnimation = false; dirty = true; }
        if (dirty) mi.SaveAndReimport();
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art/CartoonMan" }))
        {
            var ti = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as TextureImporter;
            if (ti && ti.maxTextureSize != 512) { ti.maxTextureSize = 512; ti.SaveAndReimport(); }
        }
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ManFbx);
        if (!asset) return null;
        var man = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        man.name = "Ordinary man";
        var rs = man.GetComponentsInChildren<Renderer>();
        if (rs.Length > 0)
        {
            Bounds b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            if (b.size.y > 0.01f) man.transform.localScale *= 36f / b.size.y;   // the silhouette is ~36-40 units tall
        }
        TextureMan(rs);
        foreach (var r in rs) if (r.name.Contains("Eyelash") || r.name.Contains("Cornea") || r.name.Contains("Tear")) r.enabled = false;
        man.SetActive(false);
        return man.transform;
    }

    /// The FBX only links a few textures: give every material its diffuse map (toon-shaded like the house).
    static void TextureMan(Renderer[] rs)
    {
        const string dir = "Assets/Art/CartoonMan/";
        var map = new Dictionary<string, string>
        {
            { "lambert4", "PantsFabric" }, { "lambert5", "Waistband" }, { "lambert3SG", "lambert3SG" },
        };
        System.IO.Directory.CreateDirectory(dir + "Materials");
        var made = new Dictionary<string, Material>();
        foreach (var r in rs)
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (!mats[i]) continue;
                string name = mats[i].name;
                if (!made.TryGetValue(name, out var m))
                {
                    string texName = map.TryGetValue(name, out var t) ? t : name;
                    var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "textures/" + texName + "_Diffuse.jpeg")
                           ?? AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "textures/" + texName + "_Diffuse.png");
                    string path = dir + "Materials/" + name + ".mat";
                    m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (!m) { m = new Material(Shader.Find("UOR/Toon")); AssetDatabase.CreateAsset(m, path); }
                    // eyelash and cornea cards need alpha maps we don't use: hide them (they drew dark smudges round the eyes)
                    bool hidden = name.Contains("Eyelash") || name.Contains("Cornea");
                    m.shader = hidden ? Shader.Find("Sprites/Default") : Shader.Find("UOR/Toon");
                    m.mainTexture = hidden ? null : tex;
                    m.color = hidden ? new Color(0f, 0f, 0f, 0f) : Color.white;
                    EditorUtility.SetDirty(m);
                    made[name] = m;
                }
                mats[i] = m;
            }
            r.sharedMaterials = mats;
        }
        AssetDatabase.SaveAssets();
    }

    // ------------------------------------------------------------------ simple collision

    static Transform collision;

    static void Box(string name, Vector3 bMin, Vector3 bMax)
    {
        Vector3 a = b2w.MultiplyPoint3x4(bMin), b = b2w.MultiplyPoint3x4(bMax);
        var go = new GameObject(name);
        go.transform.SetParent(collision, false);
        go.transform.position = (a + b) * 0.5f;
        var bc = go.AddComponent<BoxCollider>();
        bc.size = new Vector3(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y), Mathf.Abs(a.z - b.z));
        go.isStatic = true;
    }

    /// A box in Unity world units (for trim pieces measured straight from the mesh).
    static void WBox(string name, Vector3 min, Vector3 max)
    {
        var go = new GameObject(name);
        go.transform.SetParent(collision, false);
        go.transform.position = (min + max) * 0.5f;
        go.AddComponent<BoxCollider>().size = max - min;
        go.isStatic = true;
    }

    /// A slab whose top face runs from a to b (world y,z), across x0..x1, solid behind it.
    /// Fills the hard corner under an overhang so the spider walks up a slope instead of wrapping a thin edge.
    static void Ramp(string name, float x0, float x1, Vector2 aYZ, Vector2 bYZ, float thickness)
    {
        Vector3 a = new Vector3((x0 + x1) * 0.5f, aYZ.x, aYZ.y), b = new Vector3(a.x, bYZ.x, bYZ.y);
        Vector3 along = (b - a).normalized;
        Vector3 face = Vector3.Cross(Vector3.right, along);           // the walkable side
        if (Vector3.Dot(face, Vector3.down) < 0f) face = -face;        // under an overhang it faces down/out
        var go = new GameObject(name);
        go.transform.SetParent(collision, false);
        go.transform.SetPositionAndRotation((a + b) * 0.5f - face * thickness * 0.5f, Quaternion.LookRotation(along, face));
        go.AddComponent<BoxCollider>().size = new Vector3(Mathf.Abs(x1 - x0), thickness, (b - a).magnitude);
        go.isStatic = true;
    }

    /// A round stalk/stake between two Blender points.
    static void Stalk(string name, Vector3 bFrom, Vector3 bTo, float radius)
    {
        Vector3 a = B(bFrom.x, bFrom.y, bFrom.z), b = B(bTo.x, bTo.y, bTo.z);
        var go = new GameObject(name);
        go.transform.SetParent(collision, false);
        go.transform.position = (a + b) * 0.5f;
        go.transform.rotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
        var c = go.AddComponent<CapsuleCollider>();
        c.direction = 1; c.radius = radius * S; c.height = (b - a).magnitude + 2f * radius * S;
        go.isStatic = true;
    }

    /// A flat disc (flower head) as a thin oriented box.
    static void Disc(string name, Vector3 bCenter, Vector3 bNormal, float radius)
    {
        Vector3 c = B(bCenter.x, bCenter.y, bCenter.z);
        Vector3 n = b2w.MultiplyVector(bNormal).normalized;
        var go = new GameObject(name);
        go.transform.SetParent(collision, false);
        go.transform.SetPositionAndRotation(c, Quaternion.FromToRotation(Vector3.up, n));
        var bc = go.AddComponent<BoxCollider>();
        bc.size = new Vector3(radius * 1.35f * S, 0.04f * S, radius * 1.35f * S);
        go.isStatic = true;
    }

    /// A teepee of stakes as one solid pyramid (convex), so the spider climbs it instead of falling between stakes.
    static void Teepee(string name, float cx, float cy)
    {
        var verts = new List<Vector3>();
        for (int k = 0; k < 4; k++)
        {
            float a = k * Mathf.PI * 0.5f + 0.6f;
            verts.Add(B(cx + 0.42f * Mathf.Cos(a), cy + 0.42f * Mathf.Sin(a), 0.34f));
        }
        verts.Add(B(cx, cy, 1.85f));
        var mesh = new Mesh { name = name };
        mesh.SetVertices(verts);
        mesh.SetTriangles(new[] { 0, 1, 4, 1, 2, 4, 2, 3, 4, 3, 0, 4, 0, 2, 1, 0, 3, 2 }, 0);
        mesh.RecalculateNormals();
        string path = $"Assets/UOR/Meshes/{name.Replace('.', '_')}.asset";
        Directory.CreateDirectory("Assets/UOR/Meshes");
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        var go = new GameObject(name);
        go.transform.SetParent(collision, false);
        var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = mesh; mc.convex = true;
        go.isStatic = true;
    }

    static void AddCollisionProxies()
    {
        collision = new GameObject("Collision (simple)").transform;
        // kitchen back wall around the broken window (one smooth slab, no siding ledges to snag on)
        Box("Ground floor slab", new Vector3(-19.6f, -13.25f, -0.6f), new Vector3(7.1f, 7.62f, 0.02f));
        Box("Wall left", new Vector3(-8.85f, 7.66f, -0.05f), new Vector3(-5.70f, 7.80f, 3.66f));
        Box("Wall right", new Vector3(-3.95f, 7.66f, -0.05f), new Vector3(7.05f, 7.80f, 3.66f));
        Box("Wall under window", new Vector3(-5.70f, 7.66f, -0.05f), new Vector3(-3.95f, 7.80f, 1.52f));
        Box("Wall over window", new Vector3(-5.70f, 7.66f, 2.78f), new Vector3(-3.95f, 7.80f, 3.66f));
        Box("Outside sill", new Vector3(-5.84f, 7.66f, 1.44f), new Vector3(-3.81f, 7.97f, 1.52f));
        // the way in: a ledge through the broken corner, from the sill to the kitchen side
        // the sill and window trim are a few cm thick: give them real volume so the spider
        // can climb from the wall onto the sill without falling off a paper-thin edge
        // a solid face from the bench top up to the sill front: floor -> wall -> top, no thin lip to wrap
        WBox("Under sill fill", new Vector3(-116.8f, 19.0f, 153.2f), new Vector3(-76.2f, 28.8f, 159.4f));
        WBox("Window casing left", new Vector3(-116.8f, 28.8f, 153.2f), new Vector3(-114.0f, 57.6f, 157.4f));
        WBox("Window casing right", new Vector3(-79.0f, 28.8f, 153.2f), new Vector3(-76.2f, 57.6f, 157.4f));
        WBox("Window head", new Vector3(-116.8f, 55.6f, 153.2f), new Vector3(-76.2f, 58.4f, 157.4f));
        Box("Window passage", new Vector3(-4.70f, 7.36f, 1.44f), new Vector3(-3.95f, 7.97f, 1.52f));
        // glass that is still there (thin boxes, solid from both sides)
        Box("Glass lower left", new Vector3(-5.70f, 7.71f, 1.52f), new Vector3(-4.70f, 7.73f, 2.13f));
        Box("Glass over the hole", new Vector3(-4.70f, 7.71f, 1.97f), new Vector3(-3.95f, 7.73f, 2.13f));
        Box("Window mullion", new Vector3(-5.70f, 7.68f, 2.13f), new Vector3(-3.95f, 7.78f, 2.22f));
        Box("Glass upper", new Vector3(-5.70f, 7.71f, 2.22f), new Vector3(-3.95f, 7.73f, 2.78f));
        // porch deck and step
        Box("Deck", new Vector3(-8.83f, 7.80f, -0.3f), new Vector3(7.03f, 10.55f, 0.18f));
        Box("Deck step", new Vector3(-8.55f, 10.55f, -0.3f), new Vector3(6.75f, 10.95f, 0.09f));
        // fences (gap in the north fence where the spider starts)
        Box("Fence west", new Vector3(-8.92f, 7.85f, 0f), new Vector3(-8.78f, 22.62f, 1.68f));
        Box("Fence east", new Vector3(6.98f, 7.85f, 0f), new Vector3(7.12f, 22.62f, 1.68f));
        Box("Fence north A", new Vector3(-8.85f, 22.53f, 0f), new Vector3(-0.50f, 22.67f, 1.68f));
        Box("Fence north B", new Vector3(-0.19f, 22.53f, 0f), new Vector3(7.05f, 22.67f, 1.68f));
        // trellis panel, potting bench, the pot stack next to it
        Box("Trellis", new Vector3(-3.88f, 7.80f, 0.95f), new Vector3(-3.02f, 7.91f, 3.35f));
        Box("Bench top", new Vector3(-6.5f, 7.80f, 0.90f), new Vector3(-3.1f, 8.5f, 0.95f));
        Box("Bench back", new Vector3(-6.5f, 7.80f, 0.95f), new Vector3(-3.1f, 7.88f, 1.13f));
        Box("Bench shelf", new Vector3(-6.5f, 7.80f, 0.42f), new Vector3(-3.1f, 8.5f, 0.46f));
        foreach (var x in new[] { -6.45f, -3.15f })
            foreach (var y in new[] { 7.85f, 8.45f })
                Box("Bench leg", new Vector3(x - 0.04f, y - 0.04f, 0.18f), new Vector3(x + 0.04f, y + 0.04f, 0.9f));
        Box("Pot stack", new Vector3(-3.62f, 8.03f, 0.95f), new Vector3(-3.28f, 8.37f, 1.33f));
        // porch sunflower: pot, curved stalk, head facing the window
        Box("Sunflower pot", new Vector3(-2.65f, 8.65f, 0.18f), new Vector3(-2.05f, 9.25f, 0.70f));
        Vector3 prev = new Vector3(-2.35f, 8.95f, 0.68f);
        foreach (float f in new[] { 0.35f, 0.65f, 0.85f, 1f })
        {
            var p = new Vector3(-2.35f - 0.8f * f * f, 8.95f - 0.65f * f * f, 0.68f + 1.8f * f);
            Stalk("Sunflower stalk", prev, p, 0.035f); prev = p;
        }
        Disc("Sunflower head", new Vector3(-3.21f, 8.18f, 2.46f), new Vector3(-0.06f, -0.12f, -0.02f), 0.24f);
        // raised beds, tomato teepees, garden sunflowers
        Box("Tomato bed", new Vector3(-7.6f, 14.5f, 0f), new Vector3(-3.4f, 16.3f, 0.4f));
        foreach (var cx in new[] { -6.8f, -5.5f, -4.2f })
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 0.5f + 0.6f;
                Stalk("Teepee stake", new Vector3(cx + 0.42f * Mathf.Cos(a), 15.4f + 0.42f * Mathf.Sin(a), 0.34f), new Vector3(cx + 0.04f * Mathf.Cos(a), 15.4f + 0.04f * Mathf.Sin(a), 1.87f), 0.022f);
            }
        Box("Veggie bed", new Vector3(1.6f, 13.9f, 0f), new Vector3(5.6f, 15.6f, 0.45f));
        var heads = new[] { (16.0f, 6.12f, 15.85f, 1.89f), (17.2f, 6.10f, 17.28f, 2.39f), (18.3f, 6.09f, 18.29f, 2.09f), (19.5f, 6.26f, 19.67f, 2.59f), (20.7f, 5.98f, 20.51f, 2.19f) };
        foreach (var h in heads)
        {
            Stalk("Garden sunflower", new Vector3(6.35f, h.Item1, 0f), new Vector3(h.Item2 + 0.05f, h.Item3, h.Item4), 0.04f);
            Disc("Garden sunflower head", new Vector3(h.Item2, h.Item3, h.Item4), new Vector3(-1f, 0f, -0.25f), 0.26f);
        }
    }

    // ------------------------------------------------------------------ interior collision

    /// The ripped interior is hundreds of separate pieces: their seams and gaps trap the spider.
    /// Big connected pieces (walls, floors, ceilings, longer than 2.5 house metres) keep exact collision;
    /// every smaller piece (furniture, frames, props) becomes one solid box, and crumbs are ignored.
    static readonly Bounds KitchenWindowFrame = new Bounds(new Vector3(-96.5f, 43f, 156f), new Vector3(60f, 34f, 12f));

    static void SimplifyInterior(Transform interior)
    {
        if (!interior) return;
        var mesh = interior.GetComponent<MeshFilter>().sharedMesh;
        var v = mesh.vertices; var tris = mesh.triangles;
        var key = new Dictionary<Vector3Int, int>(); var weld = new int[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var k = new Vector3Int(Mathf.RoundToInt(v[i].x * 2000f), Mathf.RoundToInt(v[i].y * 2000f), Mathf.RoundToInt(v[i].z * 2000f));
            if (!key.TryGetValue(k, out int w)) { w = key.Count; key[k] = w; }
            weld[i] = w;
        }
        var parent = new int[key.Count];
        for (int i = 0; i < parent.Length; i++) parent[i] = i;
        int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
        for (int t = 0; t < tris.Length; t += 3)
        {
            int a = Find(weld[tris[t]]), b = Find(weld[tris[t + 1]]), c = Find(weld[tris[t + 2]]);
            parent[b] = a; parent[Find(c)] = a;
        }
        var M = interior.localToWorldMatrix;
        var bounds = new Dictionary<int, Bounds>();
        var area = new Dictionary<int, float>();
        for (int t = 0; t < tris.Length; t += 3)
        {
            int r = Find(weld[tris[t]]);
            Vector3 w0 = M.MultiplyPoint3x4(v[tris[t]]), w1 = M.MultiplyPoint3x4(v[tris[t + 1]]), w2 = M.MultiplyPoint3x4(v[tris[t + 2]]);
            area[r] = (area.TryGetValue(r, out float ar) ? ar : 0f) + Vector3.Cross(w1 - w0, w2 - w0).magnitude * 0.5f;
            for (int j = 0; j < 3; j++)
            {
                Vector3 p = M.MultiplyPoint3x4(v[tris[t + j]]);
                if (bounds.TryGetValue(r, out var bb)) { bb.Encapsulate(p); bounds[r] = bb; } else bounds[r] = new Bounds(p, Vector3.zero);
            }
        }
        const float bigSize = 2.5f * S, crumb = 0.06f * S, minThick = 0.02f * S;
        var structure = new List<int>();
        var root = new GameObject("Interior collision").transform;
        root.SetParent(interior.parent, true);
        var boxes = new GameObject("Furniture boxes").transform; boxes.SetParent(root, false);
        int boxCount = 0;
        var isBig = new HashSet<int>();
        int hollow = 0;
        foreach (var kv in bounds)
        {
            Vector3 sz = kv.Value.size;
            // The kitchen window frame pokes out through the back wall as paper-thin planes (the spider
            // falls off them). The garden proxies already give the sill, casings and head real volume.
            if (KitchenWindowFrame.Contains(kv.Value.center) && kv.Value.max.z > 156.2f) continue;
            float max = Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z));
            if (max > bigSize) { isBig.Add(kv.Key); continue; }
            if (max < crumb) continue;
            // A box only where the piece really fills it. Window frames, chairs, lamps, arches would become
            // invisible walls, so they keep their exact shape (in the mesh collider with the walls).
            float min = Mathf.Min(sz.x, Mathf.Min(sz.y, sz.z)), mid = sz.x + sz.y + sz.z - max - min;
            float a = area[kv.Key];
            bool flat = min < 0.08f * S;
            bool sparse = flat ? a < 0.5f * max * mid : a < 0.2f * 2f * (sz.x * sz.y + sz.y * sz.z + sz.x * sz.z);
            if (sparse) { isBig.Add(kv.Key); hollow++; continue; }
            var go = new GameObject("Box"); go.transform.SetParent(boxes, false);
            go.transform.position = kv.Value.center;
            go.AddComponent<BoxCollider>().size = Vector3.Max(sz, Vector3.one * minThick);
            go.isStatic = true; boxCount++;
        }
        for (int t = 0; t < tris.Length; t += 3)
            if (isBig.Contains(Find(weld[tris[t]]))) { structure.Add(tris[t]); structure.Add(tris[t + 1]); structure.Add(tris[t + 2]); }
        var sm = new Mesh { name = "Interior_Structure", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        sm.vertices = v; sm.SetTriangles(structure, 0); sm.RecalculateBounds();
        Directory.CreateDirectory("Assets/UOR/Meshes");
        AssetDatabase.DeleteAsset("Assets/UOR/Meshes/Interior_Structure.asset");
        AssetDatabase.CreateAsset(sm, "Assets/UOR/Meshes/Interior_Structure.asset");
        var st = new GameObject("Walls and floors");
        st.transform.SetParent(root, false);
        st.transform.SetPositionAndRotation(interior.position, interior.rotation);
        st.transform.localScale = interior.lossyScale;
        st.transform.SetParent(root, true);
        st.AddComponent<MeshCollider>().sharedMesh = sm;
        st.isStatic = true;
        Debug.Log($"UOR interior collision: {isBig.Count - hollow} structural + {hollow} hollow pieces exact ({structure.Count / 3} tris), {boxCount} solid boxes");
    }

    // ------------------------------------------------------------------ night insects (web mission)

    static void AddNightInsects(UORGame game, GameObject player)
    {
        var volume = new GameObject("Living room flight volume").AddComponent<FlightVolume>();
        Vector3 a = B(-18.4f, -14.0f, 0.35f), b = B(-9.4f, -4.0f, 2.6f);
        volume.transform.position = (a + b) * 0.5f;
        volume.size = new Vector3(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y), Mathf.Abs(a.z - b.z));
        void Lure(string name, Vector3 at, float radius, float weight, bool perch)
        {
            var z = new GameObject(name).AddComponent<FlyAttractor>();
            z.transform.position = at; z.radius = radius; z.weight = weight; z.perch = perch; z.scope = volume;
            z.transform.SetParent(volume.transform, true);
        }
        Lure("Lure: TV glow", HumanIntroSceneBuilder.TvPos + Vector3.up * 20f, S * 0.6f, 5f, true);
        Lure("Lure: open window", B(-13.2f, -13.55f, 1.7f), S * 0.6f, 3f, false);
        Lure("Lure: window sill", B(-13.2f, -13.0f, 0.95f), S * 0.5f, 1.5f, true);
        var spawner = new GameObject("Night insects").AddComponent<FlySpawner>();
        spawner.flyPrefab = AssetDatabase.LoadAssetAtPath<FlyAgent>(FlyPrefab);
        spawner.volume = volume; spawner.poolSize = 14; spawner.maxActive = 10; spawner.spawnInterval = 1.2f;
        spawner.spawnOnStart = false;
        spawner.enabled = false;
        game.nightFlies = spawner;
        game.harvester = player.GetComponentInChildren<WebHarvester>();
        game.builder = player.GetComponentInChildren<WebBuilder>();
        game.fliesToCatch = 2;
        // the web spot: a big triangle across the living-room window opening (sill corners + top middle)
        var spot = new GameObject("Web spot (living-room window)").transform;
        var glow = Mat("UOR Web spot glow", "Unlit/Color", new Color(0.75f, 0.95f, 1f));
        Vector3[] corners = { B(-14.65f, -13.12f, 0.80f), B(-11.75f, -13.12f, 0.80f), B(-13.2f, -13.12f, 2.55f) };
        for (int i = 0; i < 3; i++)
        {
            var t = new GameObject("Web spot point " + (i + 1)).transform;
            t.SetParent(spot, false); t.position = corners[i];
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.name = "Glow"; g.layer = 2; g.transform.SetParent(t, false); g.transform.localScale = Vector3.one * 1.6f;
            g.GetComponent<Renderer>().sharedMaterial = glow;
            game.webSpot[i] = t;
        }
        var spotLight = new GameObject("Web spot light").AddComponent<Light>();
        spotLight.type = LightType.Point; spotLight.color = new Color(0.7f, 0.9f, 1f); spotLight.intensity = 0.8f; spotLight.range = 30f;
        spotLight.transform.SetParent(spot, false); spotLight.transform.position = (corners[0] + corners[1] + corners[2]) / 3f;
        game.webSpotRadius = 34f;
        var entry = new GameObject("Moth entry (outside the window)").transform;
        entry.position = B(-13.2f, -13.7f, 1.6f); entry.SetParent(spot, true);
        game.mothEntry = entry;
        game.mothGlow = Mat("UOR Moth glow", "Unlit/Color", new Color(1f, 0.95f, 0.7f));
    }

    // ------------------------------------------------------------------ creatures

    static Transform Creature(Transform parent, string name, string fbx, out Animator anim)
    {
        var root = new GameObject(name).transform;
        root.SetParent(parent, false);
        var model = Spawn(fbx, "Model", root);
        model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // the FBX models face -Z
        model.transform.localScale = Vector3.one * S;
        Restyle(model);
        anim = model.GetComponent<Animator>();
        if (!anim) anim = model.AddComponent<Animator>();
        anim.runtimeAnimatorController = Controller(Path.GetFileNameWithoutExtension(fbx), fbx);
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;
        foreach (var c in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        return root;
    }

    static void AddMantis(GameObject house, Transform parent, string marker, Vector3 at = default, string label = null)
    {
        Vector3 p = marker != null ? Marker(house, marker) : at;
        string n = label ?? marker.Substring(marker.LastIndexOf('_') + 1);
        var t = Creature(parent, "Mantis (" + n + ")", "Assets/Art/Creatures/Mantis/Mantis.fbx", out var anim);
        if (Physics.Raycast(p + Vector3.up * S * 0.08f, Vector3.down, out RaycastHit hit, S * 0.4f, ~(1 << 2))) p = hit.point;
        Vector3 look = Flat(NearestRoute(house, p) - p);
        t.SetPositionAndRotation(p, Quaternion.LookRotation(look.sqrMagnitude > 1e-4f ? look : Vector3.forward, Vector3.up));
        var ai = t.gameObject.AddComponent<MantisAI>(); ai.animator = anim; ai.scale = S; ai.displayName = "praying mantis";
        ai.detectRange = 0.65f; ai.strikeRange = 0.33f;
    }

    static void AddGecko(GameObject house, Transform parent, string name, Vector3 a, Vector3 b, Vector3 normal)
    {
        var t = Creature(parent, name, "Assets/Art/Creatures/Gecko/Gecko.fbx", out var anim);
        t.position = a;
        var pa = new GameObject("PatrolA").transform; pa.position = a; pa.SetParent(t.parent, true);
        var pb = new GameObject("PatrolB").transform; pb.position = b; pb.SetParent(t.parent, true);
        pa.name = name + " A"; pb.name = name + " B";
        var ai = t.gameObject.AddComponent<GeckoAI>(); ai.animator = anim; ai.scale = S; ai.displayName = "gecko";
        ai.pointA = pa; ai.pointB = pb; ai.surfaceNormal = normal;
    }

    static void AddRobin(GameObject house, Transform parent, Vector3 spawn)
    {
        var t = Creature(parent, "Robin (window guard)", "Assets/Art/Creatures/Robin/Robin.fbx", out var anim);
        var perch = Find(house.transform, "Threat_Bird_WindowPerch");
        var sill = Find(house.transform, "Threat_Bird_SillLanding");
        t.position = perch.position;
        var ai = t.gameObject.AddComponent<RobinAI>(); ai.animator = anim; ai.scale = S; ai.displayName = "robin";
        ai.perch = perch; ai.sill = sill; ai.lookOut = spawn;
    }

    static void AddLawnHawk(GameObject house, Transform parent, Vector3 spawn)
    {
        var t = Creature(parent, "Robin (lawn, birdhouse)", "Assets/Art/Creatures/Robin/Robin.fbx", out var anim);
        var perch = Find(house.transform, "WebAnchor_BirdhouseRoof");
        var land = new GameObject("Robin lawn landing").transform; land.position = B(0.2f, 17.0f, 0.0f); land.SetParent(t.parent, true);
        t.position = perch.position;
        var ai = t.gameObject.AddComponent<RobinAI>(); ai.animator = anim; ai.scale = S; ai.displayName = "robin";
        ai.perch = perch; ai.sill = land; ai.lookOut = B(-1.0f, 12.0f, 0f); ai.guardRadius = 1.4f;
    }

    static void AddHopper(Transform parent, Vector3 center, float radius = 1.6f)
    {
        var t = Creature(parent, "Orange bird (lawn)", "Assets/Art/Creatures/OrangeBird/OrangeBird.fbx", out var anim);
        t.position = center;
        var ai = t.gameObject.AddComponent<HopperBirdAI>(); ai.animator = anim; ai.scale = S; ai.displayName = "round little bird";
        ai.areaCenter = center; ai.areaRadius = radius;
    }

    static readonly Dictionary<string, RuntimeAnimatorController> controllers = new Dictionary<string, RuntimeAnimatorController>();

    static RuntimeAnimatorController Controller(string name, string fbx)
    {
        if (controllers.TryGetValue(fbx, out var made) && made) return made;
        string path = $"{AnimDir}/{name}.controller";
        AssetDatabase.DeleteAsset(path);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        var sm = ctrl.layers[0].stateMachine;
        var used = new HashSet<string>();
        foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>())
        {
            if (clip.name.StartsWith("__preview__") || !used.Add(clip.name)) continue;
            var st = sm.AddState(clip.name);
            st.motion = clip;
            if (clip.name.EndsWith("_Idle") || clip.name.EndsWith("land_idle_A0")) sm.defaultState = st;
        }
        controllers[fbx] = ctrl;
        return ctrl;
    }

    // ------------------------------------------------------------------ flies & anchors

    static void AddFlies(GameObject house)
    {
        var volume = new GameObject("Garden flight volume").AddComponent<FlightVolume>();
        Vector3 c = B(-0.9f, 15.2f, 1.2f);
        Vector3 ext = b2w.MultiplyVector(new Vector3(15.6f, 14.6f, 2.2f));
        volume.transform.position = c;
        volume.size = new Vector3(Mathf.Abs(ext.x), Mathf.Abs(ext.y), Mathf.Abs(ext.z));
        foreach (var t in house.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("FlyZone_")))
        {
            var z = new GameObject("Fly attractor " + t.name.Substring(8)).AddComponent<FlyAttractor>();
            z.transform.position = t.position; z.radius = S * 0.45f; z.weight = 3f; z.perch = true;
            z.transform.SetParent(volume.transform, true);
        }
        var spawner = new GameObject("Garden flies").AddComponent<FlySpawner>();
        spawner.flyPrefab = AssetDatabase.LoadAssetAtPath<FlyAgent>(FlyPrefab);
        spawner.volume = volume; spawner.poolSize = 18; spawner.maxActive = 14; spawner.spawnInterval = 0.8f;
    }

    static void AddAnchors(GameObject house)
    {
        var glowMat = Mat("UOR Anchor glow", "Unlit/Color", new Color(1f, 0.82f, 0.4f));
        foreach (var t in house.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("WebAnchor_")).ToList())
        {
            var a = new GameObject("Anchor " + t.name.Substring(10)).transform;
            a.position = t.position; a.SetParent(t, true);
            a.gameObject.layer = 2;
            Vector3 up = Vector3.up;
            float best = S * 0.2f;
            foreach (var d in new[] { Vector3.down, Vector3.up, Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                if (Physics.Raycast(t.position - d * 0.3f, d, out RaycastHit hit, best, ~(1 << 2)) && hit.distance < best) { best = hit.distance; up = hit.normal; }
            a.rotation = Quaternion.FromToRotation(Vector3.up, up);
            var glow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(glow.GetComponent<Collider>());
            glow.name = "Glow"; glow.layer = 2;
            glow.transform.SetParent(a, false); glow.transform.localScale = Vector3.one * S * 0.025f;
            glow.GetComponent<Renderer>().sharedMaterial = glowMat;
            a.gameObject.AddComponent<WebAnchor>().glow = glow.transform;
        }
    }

    // ------------------------------------------------------------------ materials

    static void Restyle(GameObject root)
    {
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = Toon(mats[i]);
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
    }

    static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

    static Material Toon(Material src)
    {
        if (!src) return src;
        string name = src.name;
        if (cache.TryGetValue(name, out var done) && done) return done;
        string lower = name.ToLowerInvariant();
        bool glass = lower.Contains("glass") && !lower.Contains("dark") || lower.Contains("crack");
        bool cut = lower.Contains("feather");
        string path = $"{MatDir}/{Safe(name)}.mat";
        var shader = Shader.Find(glass ? "UOR/Glass" : cut ? "UOR/ToonCutout" : "UOR/Toon");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        m.shader = shader;
        Texture tex = src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null;
        Color col = src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white;
        if (glass) m.SetColor("_Color", lower.Contains("crack") ? new Color(0.9f, 0.96f, 1f, 0.55f) : new Color(0.62f, 0.80f, 0.88f, 0.26f));
        else
        {
            m.SetTexture("_MainTex", tex);
            // Blender wrote linear base colours; show them as Blender did.
            m.SetColor("_Color", tex ? Color.white : new Color(col.r, col.g, col.b, 1f).gamma);
        }
        EditorUtility.SetDirty(m);
        cache[name] = m;
        return m;
    }

    static Material Mat(string name, string shader, Color c)
    {
        string path = $"{MatDir}/{Safe(name)}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
        m.color = c;
        return m;
    }

    static string Safe(string n) => string.Concat(n.Split(Path.GetInvalidFileNameChars())).Replace('|', '_');

    // ------------------------------------------------------------------ helpers

    static GameObject Spawn(string assetPath, string name, Transform parent)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (!asset) throw new System.Exception("Missing asset " + assetPath);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.name = name;
        go.transform.SetParent(parent, false);
        return go;
    }

    static Transform Find(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        throw new System.Exception("Marker not found: " + name);
    }

    static Vector3 Marker(GameObject house, string name) => Find(house.transform, name).position;
    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    static Vector3 NearestRoute(GameObject house, Vector3 p)
    {
        Vector3 best = p + Vector3.forward; float d = float.MaxValue;
        foreach (var t in house.GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("Route_") && Vector3.Distance(t.position, p) < d) { d = Vector3.Distance(t.position, p); best = t.position; }
        return best;
    }

    /// Blender coordinates of four markers -> their Unity positions gives the Blender-to-world mapping.
    static void SolveMapping(Transform house)
    {
        var known = new (string name, Vector3 b)[]
        {
            ("SpiderSpawn_Garden", new Vector3(-0.35f, 22.9f, 0.05f)),
            ("WebAnchor_PostE", new Vector3(6.8f, 13.4f, 3.3f)),
            ("Route_05_PottingBench", new Vector3(-4.7f, 8.2f, 0.97f)),
            ("WebAnchor_TreeBranchTip", new Vector3(-4.45f, 15.4f, 2.8f)),
        };
        Vector3[] u = known.Select(k => Find(house, k.name).position).ToArray();
        Vector3[] b = known.Select(k => k.b).ToArray();
        var U = Matrix4x4.identity; var Bm = Matrix4x4.identity;
        for (int i = 0; i < 3; i++) { U.SetColumn(i, u[i + 1] - u[0]); Bm.SetColumn(i, b[i + 1] - b[0]); }
        var M = U * Bm.inverse;
        Vector3 t = u[0] - M.MultiplyVector(b[0]);
        M.SetColumn(3, new Vector4(t.x, t.y, t.z, 1f));
        b2w = M;
    }

    /// Blender +Y (house -> garden), exactly.
    static Vector3 GardenAxis() => (B(0f, 1f, 0f) - B(0f, 0f, 0f)).normalized;

    static Vector3 B(float x, float y, float z) => b2w.MultiplyPoint3x4(new Vector3(x, y, z));

    // ------------------------------------------------------------------ WebGL

    [MenuItem("UOR/2 Build WebGL")]
    public static void BuildWebGL()
    {
        string log = "Logs/UOR-webgl-build.txt";
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
        { File.WriteAllText(log, "FAILED: WebGL build support is not installed in this Unity Editor."); return; }
        PlayerSettings.productName = "Under One Roof - Garden";
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.memorySize = 512;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Builds/WebGL_Garden",
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        });
        var s = report.summary;
        var lines = new List<string> { $"{s.result} in {s.totalTime} · size {s.totalSize / 1e6:0.0} MB · errors {s.totalErrors} warnings {s.totalWarnings}" };
        foreach (var step in report.steps)
            foreach (var m in step.messages)
                if (m.type == LogType.Error || m.type == LogType.Exception) lines.Add("ERROR: " + m.content);
        File.WriteAllLines(log, lines);
    }
}
