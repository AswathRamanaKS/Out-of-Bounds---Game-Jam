using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Editor helpers for the Spider Traversal Lab. Results go to Logs/Traversal-*.txt.
public static class TraversalLabTools
{
    public const string LabScene = "Assets/Scenes/Spider_TraversalLab.unity";
    const string SourceScene = "Assets/Scenes/UnderOneRoof_Movement.unity";
    const string Art = "Assets/TraversalLab/Art";
    const int SpiderLayer = 2; // Ignore Raycast: surface probes never hit the spider itself

    [MenuItem("Traversal Lab/0  Dump spider rig")]
    static void DumpRig()
    {
        var root = GameObject.Find("voided_spider");
        var sb = new StringBuilder();
        if (!root) sb.AppendLine("voided_spider not found");
        else Walk(root.transform, 0, sb);
        File.WriteAllText(Path.GetFullPath("Logs/Traversal-rig.txt"), sb.ToString());
    }

    static void Walk(Transform t, int depth, StringBuilder sb)
    {
        sb.Append(new string(' ', depth * 2)).Append(t.name).Append($"  pos={t.position:F3} lrot={t.localEulerAngles:F1}");
        foreach (var c in t.GetComponents<Component>()) if (c && !(c is Transform)) sb.Append(" [").Append(c.GetType().Name).Append(']');
        sb.AppendLine();
        foreach (Transform child in t) Walk(child, depth + 1, sb);
    }

    /// Copies the movement scene (the original is untouched), keeps only the spider rig, its foot
    /// targets, camera and light, swaps in the traversal components and builds the test course.
    [MenuItem("Traversal Lab/1  Build lab scene")]
    public static void BuildLab()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("[Traversal] Stop Play mode first."); return; }
        var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (active.isDirty && active.path != LabScene) { Debug.LogError("[Traversal] Save the open scene first."); return; }

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(LabScene)) AssetDatabase.DeleteAsset(LabScene);
        AssetDatabase.CopyAsset(SourceScene, LabScene);
        var scene = EditorSceneManager.OpenScene(LabScene, OpenSceneMode.Single);
        var keep = new[] { "voided_spider", "Goals", "Main Camera", "Directional Light" };
        foreach (var go in scene.GetRootGameObjects()) if (!keep.Contains(go.name)) Object.DestroyImmediate(go);
        if (!AssetDatabase.IsValidFolder(Art)) AssetDatabase.CreateFolder("Assets/TraversalLab", "Art");

        // Course and start point.
        var spawn = new GameObject("Spawn").transform;
        spawn.position = new Vector3(0f, 0.35f, -6f);
        spawn.rotation = Quaternion.Euler(0f, 180f, 0f); // the model faces -Z; this faces it toward the wall (+Z)
        BuildCourse();

        // Spider: old drivers are switched off (not removed); the leg IK is reused as-is.
        var spider = GameObject.Find("voided_spider");
        string[] oldDrivers = { "SpiderGait", "SpiderMovement", "RoofSpiderMotor", "SpiderBodyDynamics", "LegRayCast", "FabrikTrial2", "FabrikTrial3", "FabrikTrial4", "AngleCalculator" };
        foreach (var b in spider.GetComponentsInChildren<Behaviour>(true)) if (oldDrivers.Contains(b.GetType().Name)) b.enabled = false;
        foreach (var c in spider.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        SetLayer(spider, SpiderLayer);
        spider.transform.SetPositionAndRotation(spawn.position, spawn.rotation);

        var traversal = spider.AddComponent<SpiderTraversal>();
        traversal.visualBody = Find(spider.transform, "afj_122");
        var gait = spider.AddComponent<SurfaceGait>();
        gait.spider = traversal;
        string[] names = { "L1", "L2", "L3", "L4", "R1", "R2", "R3", "R4" };
        gait.legs = names.Select(n =>
        {
            var ik = Find(spider.transform, "leg_" + n).GetComponent<SpiderLegIK>();
            return new SurfaceGait.Leg { ik = ik, target = ik.target, home = Find(spider.transform, "HomeAnchor_" + n) };
        }).ToArray();

        var silk = MakeMaterial("Silk line", Shader.Find("Sprites/Default"), Color.white);
        var lineObject = new GameObject("Silk line");
        lineObject.transform.SetParent(spider.transform, false);
        lineObject.layer = SpiderLayer;
        var line = lineObject.AddComponent<LineRenderer>();
        line.positionCount = 2; line.widthMultiplier = 0.035f; line.sharedMaterial = silk;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; line.receiveShadows = false; line.enabled = false;

        var camera = Camera.main;
        foreach (var b in camera.GetComponents<Behaviour>()) if (b.GetType().Name == "SpiderFollowCamera" || b.GetType().Name == "RoofMouseLook") b.enabled = false;
        var view = camera.gameObject.AddComponent<TraversalCamera>();
        view.spider = traversal;
        view.minPitch = -60f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.32f, 0.36f, 0.42f);
        camera.farClipPlane = 250f;
        camera.nearClipPlane = 0.05f;

        var aim = spider.AddComponent<WebAim>();
        aim.spider = traversal; aim.viewCamera = camera; aim.line = line;
        aim.spinneret = Find(spider.transform, "abdomen5_74");
        traversal.view = view; traversal.aim = aim;

        var lab = new GameObject("Traversal Lab").AddComponent<TraversalLab>();
        lab.spider = traversal; lab.gait = gait; lab.view = view; lab.startPoint = spawn;

        var sun = GameObject.Find("Directional Light").GetComponent<Light>();
        sun.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
        sun.intensity = 1.15f; sun.color = new Color(1f, 0.97f, 0.92f); sun.shadows = LightShadows.Soft;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.68f);
        RenderSettings.ambientEquatorColor = new Color(0.45f, 0.47f, 0.5f);
        RenderSettings.ambientGroundColor = new Color(0.3f, 0.3f, 0.32f);
        RenderSettings.fog = false;
        RenderSettings.skybox = null;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[Traversal] Built " + LabScene);
    }

    static void BuildCourse()
    {
        var root = new GameObject("Course").transform;
        var grid = Shader.Find("TraversalLab/WorldGrid");
        var floor = MakeMaterial("Grid floor", grid, new Color(0.56f, 0.58f, 0.6f));
        var walls = MakeMaterial("Grid walls", grid, new Color(0.66f, 0.67f, 0.69f));
        var props = MakeMaterial("Grid props", grid, new Color(0.55f, 0.6f, 0.66f));
        var glow = MakeMaterial("Anchor glow", Shader.Find("Standard"), new Color(1f, 0.72f, 0.3f));
        glow.EnableKeyword("_EMISSION"); glow.SetColor("_EmissionColor", new Color(1f, 0.6f, 0.2f) * 1.6f);

        Box(root, "Floor", new Vector3(0f, -0.5f, 0f), new Vector3(60f, 1f, 70f), floor);
        // Wall that turns into a ceiling: floor -> wall -> ceiling underside -> outer edge -> slab top.
        Box(root, "Climb wall", new Vector3(0f, 4f, 14f), new Vector3(16f, 8f, 2f), walls);
        Box(root, "Ceiling slab", new Vector3(0f, 8.5f, 9f), new Vector3(16f, 1f, 12f), walls);
        // Outer ledges.
        Box(root, "Ledge block", new Vector3(-14f, 2f, 2f), new Vector3(6f, 4f, 6f), props);
        Box(root, "Low step", new Vector3(-14f, 0.75f, -3.5f), new Vector3(6f, 1.5f, 3f), props);
        // Slope and curve.
        var ramp = Box(root, "Ramp", new Vector3(13f, 1.2f, -2f), new Vector3(6f, 0.5f, 10f), props);
        ramp.transform.rotation = Quaternion.Euler(-16f, 0f, 0f);
        var drum = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        drum.name = "Curved drum";
        drum.transform.SetParent(root);
        // Half sunk into the floor: a smooth curved hump, radius 2.
        drum.transform.SetPositionAndRotation(new Vector3(13f, 0f, 10f), Quaternion.Euler(0f, 0f, 90f));
        drum.transform.localScale = new Vector3(4f, 4f, 4f);
        Object.DestroyImmediate(drum.GetComponent<Collider>());
        drum.AddComponent<MeshCollider>();
        drum.GetComponent<Renderer>().sharedMaterial = props;
        // Gap between two platforms with a beam overhead.
        Box(root, "Platform A", new Vector3(0f, 2f, -17f), new Vector3(8f, 4f, 6f), props);
        Box(root, "Platform B", new Vector3(0f, 2f, -30f), new Vector3(8f, 4f, 6f), props);
        Box(root, "Gap beam", new Vector3(0f, 9f, -23.5f), new Vector3(10f, 0.6f, 0.6f), walls);
        // A pillar near the start, to test the camera against obstacles.
        Box(root, "Pillar", new Vector3(5f, 3f, -3f), new Vector3(1.2f, 6f, 1.2f), walls);

        Anchor(root, glow, new Vector3(0f, 8.68f, -23.5f), Vector3.down);
        Anchor(root, glow, new Vector3(-3f, 8.68f, -23.5f), Vector3.down);
        Anchor(root, glow, new Vector3(0f, 7.98f, 6f), Vector3.down);
        Anchor(root, glow, new Vector3(-5f, 7.98f, 9f), Vector3.down);
        Anchor(root, glow, new Vector3(0f, 6f, 12.98f), Vector3.back);
        Anchor(root, glow, new Vector3(-14f, 4.02f, 2f), Vector3.up);
        Anchor(root, glow, new Vector3(0f, 4.02f, -30f), Vector3.up);
        Anchor(root, glow, new Vector3(13f, 2.02f, 10f), Vector3.up);
    }

    static GameObject Box(Transform parent, string name, Vector3 position, Vector3 size, Material material)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent);
        box.transform.position = position;
        box.transform.localScale = size;
        box.GetComponent<Renderer>().sharedMaterial = material;
        return box;
    }

    static void Anchor(Transform parent, Material glow, Vector3 position, Vector3 normal)
    {
        var anchor = new GameObject("Web anchor");
        anchor.transform.SetParent(parent);
        anchor.transform.SetPositionAndRotation(position, Quaternion.FromToRotation(Vector3.up, normal));
        var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.DestroyImmediate(orb.GetComponent<Collider>());
        orb.name = "Glow";
        orb.layer = SpiderLayer;
        orb.transform.SetParent(anchor.transform, false);
        orb.transform.localScale = Vector3.one * 0.32f;
        orb.GetComponent<Renderer>().sharedMaterial = glow;
        anchor.AddComponent<WebAnchor>().glow = orb.transform;
    }

    static Material MakeMaterial(string name, Shader shader, Color color)
    {
        string path = $"{Art}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
        material.shader = shader;
        material.color = color;
        EditorUtility.SetDirty(material);
        return material;
    }

    static Transform Find(Transform root, string name) =>
        root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

    static void SetLayer(GameObject go, int layer)
    {
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
    }
}
