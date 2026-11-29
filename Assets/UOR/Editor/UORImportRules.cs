using UnityEditor;
using UnityEngine;

/// Import settings for the Blender exports in Assets/Art: house (static) and creatures (Generic rigs, clips).
public class UORImportRules : AssetPostprocessor
{
    const string House = "Assets/Art/House/";
    const string Creatures = "Assets/Art/Creatures/";

    void OnPreprocessModel()
    {
        bool house = assetPath.StartsWith(House), creature = assetPath.StartsWith(Creatures);
        if (!house && !creature) return;
        var mi = (ModelImporter)assetImporter;
        mi.bakeAxisConversion = true;
        mi.importCameras = false;
        mi.importLights = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        if (house)
        {
            mi.animationType = ModelImporterAnimationType.None;
            mi.importAnimation = false;
            mi.isReadable = true;   // mesh colliders on the house and garden
        }
        else
        {
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.importAnimation = true;
            mi.animationCompression = ModelImporterAnimationCompression.Optimal;
            mi.optimizeGameObjects = false;
        }
    }

    void OnPreprocessAnimation()
    {
        if (!assetPath.StartsWith(Creatures)) return;
        var mi = (ModelImporter)assetImporter;
        var clips = mi.defaultClipAnimations;
        if (clips == null || clips.Length == 0) return;
        foreach (var c in clips)
        {
            string n = ClipName(c.name);
            c.name = n;
            c.loopTime = IsLoop(n);
        }
        mi.clipAnimations = clips;
    }

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Art/")) return;
        var ti = (TextureImporter)assetImporter;
        string file = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
        if (file.Contains("palette"))
        {
            ti.filterMode = FilterMode.Point;
            ti.mipmapEnabled = false;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.wrapMode = TextureWrapMode.Clamp;
        }
        if (file.Contains("robin")) ti.alphaIsTransparency = true;
        ti.maxTextureSize = 1024;
    }

    public static string ClipName(string raw)
    {
        int bar = raw.LastIndexOf('|');
        return bar >= 0 ? raw.Substring(bar + 1) : raw;
    }

    public static bool IsLoop(string n)
    {
        if (n.Contains("turn") || n.Contains("start") || n.Contains("_end") || n.Contains("static")) return false;
        return n.EndsWith("Idle") || n.EndsWith("Walk") || n.EndsWith("Run") || n.EndsWith("Webbed") || n.EndsWith("Hop")
            || n.Contains("idle_A") || n.Contains("air_fly") || n.Contains("hop_1");
    }
}
