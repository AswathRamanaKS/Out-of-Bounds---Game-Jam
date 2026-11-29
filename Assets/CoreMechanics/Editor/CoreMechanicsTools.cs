using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Builds the reusable prefabs (SpiderPlayer, Fly_PROXY) and the MechanicsLab demo scene.
/// Menu: Core Mechanics/1 Build prefabs and demo scene.
public static class CoreMechanicsTools
{
    public const string Root = "Assets/CoreMechanics";
    public const string PlayerPrefab = Root + "/Prefabs/SpiderPlayer.prefab";
    public const string FlyPrefab = Root + "/Prefabs/Fly_PROXY.prefab";
    public const string WebTrapPrefab = Root + "/Prefabs/WebTrap.prefab";
    public const string DemoScene = Root + "/Scenes/MechanicsLab_Demo.unity";
    const string LabScene = "Assets/Scenes/Spider_TraversalLab.unity";

    [MenuItem("Core Mechanics/1 Build prefabs and demo scene")]
    public static void BuildAll()
    {
        Directory(Root + "/Prefabs"); Directory(Root + "/Scenes"); Directory(Root + "/Art");
        BuildFlyPrefab();
        BuildWebTrapPrefab();
        BuildPlayerPrefab();
        BuildDemoScene();
        AssetDatabase.SaveAssets();
        Debug.Log("Core Mechanics: prefabs and demo scene built.");
    }

    static void Directory(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        Directory(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }

    static Material Mat(string name, string shader, Color color, bool emissive = false)
    {
        string path = $"{Root}/Art/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat) { mat = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(mat, path); }
        mat.color = color;
        if (emissive) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", color * 2f); }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    /// Placeholder fly: a dark body and two flapping wings. NOT final art (see README for the asset spec).
    static void BuildFlyPrefab()
    {
        var body = Mat("Fly_PROXY body", "Standard", new Color(0.12f, 0.12f, 0.14f));
        var wing = Mat("Fly_PROXY wing", "Sprites/Default", new Color(0.85f, 0.95f, 1f, 0.45f));
        var root = new GameObject("Fly_PROXY");
        root.layer = 2;
        var fly = root.AddComponent<FlyAgent>();
        var visual = new GameObject("Visual").transform;
        visual.SetParent(root.transform, false);
        Part(PrimitiveType.Sphere, "Body", visual, Vector3.zero, new Vector3(0.09f, 0.08f, 0.15f), body);
        Part(PrimitiveType.Sphere, "Head", visual, new Vector3(0f, 0.01f, 0.085f), Vector3.one * 0.07f, body);
        Transform Wing(string name, float side)
        {
            var hinge = new GameObject(name).transform;
            hinge.SetParent(visual, false);
            hinge.localPosition = new Vector3(0.03f * side, 0.035f, 0f);
            Part(PrimitiveType.Cube, "Blade", hinge, new Vector3(0.07f * side, 0f, -0.01f), new Vector3(0.13f, 0.004f, 0.06f), wing);
            return hinge;
        }
        fly.visual = visual;
        fly.leftWing = Wing("Wing_L", -1f);
        fly.rightWing = Wing("Wing_R", 1f);
        foreach (var t in root.GetComponentsInChildren<Transform>()) t.gameObject.layer = 2;
        PrefabUtility.SaveAsPrefabAsset(root, FlyPrefab);
        Object.DestroyImmediate(root);
    }

    static void BuildWebTrapPrefab()
    {
        var root = new GameObject("WebTrap");
        var trap = root.AddComponent<WebTrap>();
        trap.strandMaterial = Mat("Web strand", "Sprites/Default", new Color(1f, 1f, 1f, 0.6f));
        PrefabUtility.SaveAsPrefabAsset(root, WebTrapPrefab);
        Object.DestroyImmediate(root);
    }

    /// The player: spider rig + traversal + gait + web aim + camera + input host + fly-kit parts,
    /// taken from the traversal lab scene into one prefab with every reference inside it.
    /// Old disabled controllers from the original project are left out. The lab scene is not saved.
    static void BuildPlayerPrefab()
    {
        var scene = EditorSceneManager.OpenScene(LabScene, OpenSceneMode.Single);
        var spider = Object.FindFirstObjectByType<SpiderTraversal>();
        var lab = Object.FindFirstObjectByType<TraversalLab>();
        var view = Object.FindFirstObjectByType<TraversalCamera>();
        Transform goals = null;
        foreach (var g in scene.GetRootGameObjects()) if (g.name == "Goals") goals = g.transform;

        var root = new GameObject("SpiderPlayer");
        root.transform.position = spider.transform.position;
        var start = new GameObject("Start").transform;
        start.SetParent(root.transform, false);
        start.rotation = spider.transform.rotation;
        spider.transform.SetParent(root.transform, true);
        if (goals) goals.SetParent(root.transform, true);
        view.transform.SetParent(root.transform, true);
        lab.transform.SetParent(root.transform, true);
        lab.startPoint = start;

        // Leave out the original project's old (disabled) controllers so the prefab has no other dependencies.
        // (Several passes: a component can only go once nothing that requires it is left.)
        for (int pass = 0; pass < 4; pass++)
            foreach (var behaviour in root.GetComponentsInChildren<Behaviour>(true))
                if (behaviour && !behaviour.enabled && !(behaviour is Camera) && CanRemove(behaviour)) Object.DestroyImmediate(behaviour);
        foreach (var cc in root.GetComponentsInChildren<CharacterController>(true)) Object.DestroyImmediate(cc);

        var threat = spider.gameObject.AddComponent<FlyThreat>();
        threat.spider = spider;
        var harvester = spider.gameObject.AddComponent<WebHarvester>();
        harvester.origin = spider.transform;
        var builder = spider.gameObject.AddComponent<WebBuilder>();
        builder.origin = spider.transform;
        builder.view = view.GetComponent<Camera>();
        builder.strandMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Art/Web strand.mat");

        PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefab);
        // Discard the edits to the lab scene.
        EditorSceneManager.OpenScene(LabScene, OpenSceneMode.Single);
    }

    static bool CanRemove(Component component)
    {
        foreach (var other in component.GetComponents<Component>())
        {
            if (other == component || !other) continue;
            foreach (RequireComponent req in other.GetType().GetCustomAttributes(typeof(RequireComponent), true))
                if (req.m_Type0 == component.GetType() || req.m_Type1 == component.GetType() || req.m_Type2 == component.GetType())
                    return false;
        }
        return true;
    }

    static void BuildDemoScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var light = new GameObject("Directional Light").AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        light.shadows = LightShadows.Soft;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.45f, 0.47f, 0.5f);

        var ground = Mat("Demo ground", "Standard", new Color(0.36f, 0.38f, 0.36f));
        var block = Mat("Demo block", "Standard", new Color(0.55f, 0.5f, 0.45f));
        var lamp = Mat("Demo lamp", "Standard", new Color(1f, 0.85f, 0.5f), emissive: true);
        var course = new GameObject("Course").transform;
        Box("Floor", course, new Vector3(0f, -0.5f, 0f), new Vector3(40f, 1f, 40f), ground);
        Box("Crate (perch)", course, new Vector3(-5f, 1f, 4f), new Vector3(2f, 2f, 2f), block);
        Box("Pillar", course, new Vector3(4f, 3f, -2f), new Vector3(1f, 6f, 1f), block);
        Box("Wall", course, new Vector3(0f, 2.5f, 12f), new Vector3(16f, 5f, 1f), block);
        Box("Post A", course, new Vector3(-1.35f, 1.5f, 5f), new Vector3(0.2f, 3f, 0.2f), block);
        Box("Post B", course, new Vector3(1.35f, 1.5f, 5f), new Vector3(0.2f, 3f, 0.2f), block);
        // Net corner: bare posts and a beam to spin player nets between (B, then three points).
        Box("Net post 1", course, new Vector3(-8f, 1.5f, -3f), new Vector3(0.3f, 3f, 0.3f), block);
        Box("Net post 2", course, new Vector3(-5f, 1.5f, -3f), new Vector3(0.3f, 3f, 0.3f), block);
        Box("Net post 3", course, new Vector3(-6.5f, 1.5f, 0f), new Vector3(0.3f, 3f, 0.3f), block);
        Box("Net beam", course, new Vector3(-6.5f, 3.15f, -3f), new Vector3(3.3f, 0.3f, 0.3f), block);

        var volume = new GameObject("Flight Volume").AddComponent<FlightVolume>();
        volume.transform.position = new Vector3(0f, 3f, 2f);
        volume.size = new Vector3(22f, 5f, 18f);

        var light2 = Box("Lamp", course, new Vector3(5f, 4.5f, 5f), Vector3.one * 0.5f, lamp);
        var lampZone = light2.AddComponent<FlyAttractor>();
        lampZone.radius = 1.6f; lampZone.weight = 2f;
        var perch = new GameObject("Perch zone").AddComponent<FlyAttractor>();
        perch.transform.position = new Vector3(-5f, 2.4f, 4f);
        perch.radius = 1.2f; perch.weight = 1.5f; perch.perch = true;

        var trapPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WebTrapPrefab);
        Place(trapPrefab, "Web between posts", new Vector3(0f, 1.6f, 5f), Quaternion.identity);
        Place(trapPrefab, "Web by the lamp", new Vector3(5f, 3.3f, 3.4f), Quaternion.Euler(0f, 30f, 0f));
        Place(trapPrefab, "Web by the pillar", new Vector3(2.6f, 2.2f, -2f), Quaternion.Euler(0f, 90f, 0f));

        var spawner = new GameObject("Fly Spawner").AddComponent<FlySpawner>();
        spawner.flyPrefab = AssetDatabase.LoadAssetAtPath<FlyAgent>(FlyPrefab);
        spawner.volume = volume;

        Place(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab), "SpiderPlayer", new Vector3(0f, 0.35f, -6f), Quaternion.identity);
        EditorSceneManager.SaveScene(scene, DemoScene);
    }

    static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    static void Place(GameObject prefab, string name, Vector3 pos, Quaternion rot)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetPositionAndRotation(pos, rot);
    }
}
