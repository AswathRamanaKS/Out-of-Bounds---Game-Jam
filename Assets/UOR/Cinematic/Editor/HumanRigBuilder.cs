using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// Skins the static wojak.glb T-pose mesh onto the existing Human.fbx skeleton so its clips can drive it.
/// The skeleton is posed into a T-pose that matches the mesh, bindposes are taken there, and weights come
/// from distance to bone segments (restricted by body region so arms never grab torso vertices).
public static class HumanRigBuilder
{
    const string Dir = "Assets/UOR/Cinematic/Human/";
    public const string PrefabPath = Dir + "Human_Wojak.prefab";
    const float RigScale = 1.06f;

    static readonly string[] BoneNames =
    {
        "hips", "spine", "chest", "neck", "head",
        "shoulder.L", "upper_arm.L", "forearm.L", "hand.L",
        "shoulder.R", "upper_arm.R", "forearm.R", "hand.R",
        "thigh.L", "shin.L", "foot.L", "thigh.R", "shin.R", "foot.R",
    };

    [MenuItem("UOR/Cinematic/Build Human Prefab")]
    public static GameObject Build()
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Human/Human.fbx");
        var glb = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "wojak.glb");
        var root = new GameObject("Human_Wojak");
        var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        model.name = "Model";
        model.transform.SetParent(root.transform, false);
        model.transform.localScale = Vector3.one * RigScale;
        var oldBody = model.transform.Find("Human_Body");
        if (oldBody) Object.DestroyImmediate(oldBody.gameObject);
        var animator = model.GetComponent<Animator>();
        if (!animator) animator = model.AddComponent<Animator>();
        animator.runtimeAnimatorController = null;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var rig = model.transform.Find("Human_Rig");
        var bones = new Transform[BoneNames.Length];
        for (int i = 0; i < bones.Length; i++) bones[i] = Find(rig, BoneNames[i]);
        Transform B(string n) => bones[System.Array.IndexOf(BoneNames, n)];

        // --- T-pose matching the mesh (character faces +Z, left side is -X) ---
        Aim(B("hips"), Vector3.up);
        Aim(B("spine"), Vector3.up);
        Aim(B("chest"), Vector3.up);
        Aim(B("neck"), Vector3.up);
        Aim(B("head"), Vector3.up);
        foreach (var s in new[] { "L", "R" })
        {
            Vector3 side = s == "L" ? Vector3.left : Vector3.right;
            Aim(B("shoulder." + s), side);
            Aim(B("upper_arm." + s), side);
            Aim(B("forearm." + s), side);
            Aim(B("hand." + s), side);
            Aim(B("thigh." + s), Vector3.down);
            Aim(B("shin." + s), Vector3.down);
            Aim(B("foot." + s), new Vector3(0f, -0.35f, 1f).normalized);
        }

        // --- Mesh: wojak vertices, feet on the ground, centred on X ---
        var src = (GameObject)Object.Instantiate(glb);
        var mf = src.transform.Find("Object_3.002").GetComponent<MeshFilter>();
        var srcMesh = mf.sharedMesh;
        var sv = srcMesh.vertices;
        var world = new Vector3[sv.Length];
        float minY = float.MaxValue, minX = float.MaxValue, maxX = float.MinValue;
        for (int i = 0; i < sv.Length; i++)
        {
            world[i] = mf.transform.TransformPoint(sv[i]);
            minY = Mathf.Min(minY, world[i].y); minX = Mathf.Min(minX, world[i].x); maxX = Mathf.Max(maxX, world[i].x);
        }
        Vector3 shift = new Vector3(-(minX + maxX) * 0.5f, -minY, 0f);
        var sn = srcMesh.normals;
        var worldN = new Vector3[sn.Length];
        for (int i = 0; i < sv.Length; i++)
        {
            world[i] += shift;
            if (sn.Length == sv.Length) worldN[i] = mf.transform.TransformDirection(sn[i]).normalized;
        }

        var bodyGo = new GameObject("WojakBody");
        bodyGo.transform.SetParent(model.transform, false);
        var smr = bodyGo.AddComponent<SkinnedMeshRenderer>();

        var mesh = new Mesh { name = "Human_Wojak_Skinned" };
        mesh.indexFormat = srcMesh.indexFormat;
        var lv = new Vector3[world.Length];
        var ln = new Vector3[world.Length];
        for (int i = 0; i < world.Length; i++)
        {
            lv[i] = bodyGo.transform.InverseTransformPoint(world[i]);
            ln[i] = bodyGo.transform.InverseTransformDirection(worldN[i]).normalized;
        }
        mesh.vertices = lv;
        if (sn.Length == sv.Length) mesh.normals = ln;
        mesh.uv = srcMesh.uv;
        mesh.subMeshCount = srcMesh.subMeshCount;
        for (int s = 0; s < srcMesh.subMeshCount; s++) mesh.SetTriangles(srcMesh.GetTriangles(s), s);
        if (sn.Length != sv.Length) mesh.RecalculateNormals();

        // --- Bone segments in the bind pose ---
        var head = new Vector3[bones.Length];
        var tail = new Vector3[bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            head[i] = bones[i].position;
            string n = BoneNames[i];
            string child = n switch
            {
                "hips" => "spine", "spine" => "chest", "chest" => "neck", "neck" => "head",
                _ when n.StartsWith("shoulder") => "upper_arm" + n.Substring(8),
                _ when n.StartsWith("upper_arm") => "forearm" + n.Substring(9),
                _ when n.StartsWith("forearm") => "hand" + n.Substring(7),
                _ when n.StartsWith("thigh") => "shin" + n.Substring(5),
                _ when n.StartsWith("shin") => "foot" + n.Substring(4),
                _ => null,
            };
            float leafLen = n == "head" ? 0.27f : n.StartsWith("hand") ? 0.24f : 0.17f;
            tail[i] = child != null ? B(child).position : head[i] + bones[i].up * leafLen;
        }

        var weights = new BoneWeight[world.Length];
        var cand = new List<int>(8);
        var best = new (int bone, float w)[3];
        for (int v = 0; v < world.Length; v++)
        {
            Vector3 p = world[v];
            float ax = Mathf.Abs(p.x);
            string s = p.x < 0f ? "L" : "R";
            cand.Clear();
            if (p.y > 1.36f && ax > 0.21f)
            {
                Add(cand, "shoulder." + s); Add(cand, "upper_arm." + s); Add(cand, "forearm." + s); Add(cand, "hand." + s);
                if (ax < 0.3f) Add(cand, "chest");
            }
            else if (p.y < 0.86f)
            {
                Add(cand, "thigh." + s); Add(cand, "shin." + s); Add(cand, "foot." + s);
                if (p.y > 0.72f) Add(cand, "hips");
            }
            else
            {
                Add(cand, "hips"); Add(cand, "spine"); Add(cand, "chest"); Add(cand, "neck"); Add(cand, "head");
                if (p.y < 1.0f) Add(cand, "thigh." + s);
                if (p.y > 1.3f && ax > 0.12f) Add(cand, "shoulder." + s);
            }
            for (int k = 0; k < 3; k++) best[k] = (-1, 0f);
            foreach (int b in cand)
            {
                float d = SegmentDistance(p, head[b], tail[b]);
                float w = 1f / Mathf.Pow(d + 0.012f, 4f);
                for (int k = 0; k < 3; k++)
                {
                    if (w > best[k].w)
                    {
                        for (int j = 2; j > k; j--) best[j] = best[j - 1];
                        best[k] = (b, w);
                        break;
                    }
                }
            }
            float sum = 0f;
            for (int k = 0; k < 3; k++) if (best[k].bone >= 0) sum += best[k].w;
            var bw = new BoneWeight();
            if (best[0].bone >= 0) { bw.boneIndex0 = best[0].bone; bw.weight0 = best[0].w / sum; }
            if (best[1].bone >= 0) { bw.boneIndex1 = best[1].bone; bw.weight1 = best[1].w / sum; }
            if (best[2].bone >= 0) { bw.boneIndex2 = best[2].bone; bw.weight2 = best[2].w / sum; }
            weights[v] = bw;
        }
        mesh.boneWeights = weights;
        var bind = new Matrix4x4[bones.Length];
        for (int i = 0; i < bones.Length; i++) bind[i] = bones[i].worldToLocalMatrix * bodyGo.transform.localToWorldMatrix;
        mesh.bindposes = bind;
        mesh.RecalculateBounds();
        Object.DestroyImmediate(src);

        System.IO.Directory.CreateDirectory("Assets/UOR/Cinematic/Materials");
        AssetDatabase.DeleteAsset(Dir + "Human_Wojak_Skinned.asset");
        AssetDatabase.CreateAsset(mesh, Dir + "Human_Wojak_Skinned.asset");
        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/UOR/Cinematic/Materials/Human_Silhouette.mat");
        if (!mat)
        {
            mat = new Material(Shader.Find("UOR/HumanSilhouette"));
            AssetDatabase.CreateAsset(mat, "Assets/UOR/Cinematic/Materials/Human_Silhouette.mat");
        }
        smr.sharedMesh = mesh;
        smr.bones = bones;
        smr.rootBone = B("hips");
        smr.sharedMaterial = mat;
        smr.updateWhenOffscreen = true;
        smr.quality = SkinQuality.Bone4;
        smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

        // --- Actor component wired to the clips and bones ---
        var actor = root.AddComponent<HumanActor>();
        actor.animator = animator;
        actor.body = smr;
        var all = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Human/Human.fbx");
        string[] clipNames = { "Human_Walk", "Human_Idle", "Human_PushDoor", "Human_SitDown", "Human_SitIdle", "Human_LookAround" };
        actor.clips = new AnimationClip[clipNames.Length];
        foreach (var a in all)
            if (a is AnimationClip c && !c.name.StartsWith("__"))
            {
                int idx = System.Array.IndexOf(clipNames, c.name);
                if (idx >= 0) actor.clips[idx] = c;
            }
        actor.spine = B("spine"); actor.chest = B("chest"); actor.neck = B("neck"); actor.head = B("head");
        actor.upperArmR = B("upper_arm.R"); actor.forearmR = B("forearm.R"); actor.handR = B("hand.R");
        actor.upperArmL = B("upper_arm.L"); actor.forearmL = B("forearm.L"); actor.handL = B("hand.L");

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        return prefab;
    }

    static void Add(List<int> list, string bone) => list.Add(System.Array.IndexOf(BoneNames, bone));

    static void Aim(Transform t, Vector3 dir) => t.rotation = Quaternion.FromToRotation(t.up, dir) * t.rotation;

    static Transform Find(Transform root, string name)
    {
        if (root.name == name) return root;
        foreach (Transform c in root) { var f = Find(c, name); if (f) return f; }
        return null;
    }

    static float SegmentDistance(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-8f));
        return Vector3.Distance(p, a + ab * t);
    }
}
