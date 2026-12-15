using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using P = Utils.TexturePacking.MetallicSmoothnessPacker;

namespace Utils.TexturePacking {
// Creates a URP Lit material from a base map, normal map and mask map (R = metallic, G = AO, A = smoothness).
public static class UrpLitMaterialCreator {

    private const string k_menuPath = "Assets/Create URP Lit Material";
    private const string k_title = "Create URP Lit Material";

    // Slot order: base map, normal map, mask map.
    private static readonly string[][] s_tokens = {
        new[] { "_base", "_albedo", "_diffuse", "_color", "_col" },
        new[] { "_normal", "_nrm", "_norm" },
        new[] { "_mask", "_metallicsmoothness" },
    };

    [MenuItem(k_menuPath, true)]
    private static bool Validate() {
        int count = Selection.objects.Length;
        return count >= 1 && count <= 3 && Selection.objects.All(o => o is Texture2D);
    }

    [MenuItem(k_menuPath, false, 2002)]
    private static void Create() {
        var paths = new string[3];
        var tokens = new string[3];
        foreach (Object o in Selection.objects) {
            string path = AssetDatabase.GetAssetPath(o);
            string file = Path.GetFileName(path);
            var match = s_tokens
                .SelectMany((ts, slot) => ts.Select(t => (slot, token: t, pos: P.LastIndex(file, t))))
                .OrderByDescending(m => m.pos).First();
            if (match.pos < 0 && AssetImporter.GetAtPath(path) is TextureImporter { textureType: TextureImporterType.NormalMap }) {
                match = (1, null, 0);
            }
            if (match.pos < 0) {
                P.Fail($"\"{file}\" must contain one of: _base/_albedo/_diffuse/_color, _normal/_nrm, _mask/_MetallicSmoothness.", k_title);
                return;
            }
            if (paths[match.slot] != null) {
                P.Fail($"\"{file}\" and \"{Path.GetFileName(paths[match.slot])}\" map to the same slot.", k_title);
                return;
            }
            paths[match.slot] = path;
            tokens[match.slot] = match.token;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) {
            P.Fail("URP Lit shader not found. Is the Universal Render Pipeline installed?", k_title);
            return;
        }

        if (paths[1] != null && AssetImporter.GetAtPath(paths[1]) is TextureImporter normalImporter
            && normalImporter.textureType != TextureImporterType.NormalMap) {
            normalImporter.textureType = TextureImporterType.NormalMap;
            normalImporter.SaveAndReimport();
        }

        var material = new Material(shader);
        if (paths[0] != null) {
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(paths[0]));
        }
        if (paths[1] != null) {
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(paths[1]));
            material.EnableKeyword("_NORMALMAP");
        }
        if (paths[2] != null) {
            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(paths[2]);
            material.SetTexture("_MetallicGlossMap", mask); // reads R = metallic, A = smoothness
            material.SetFloat("_Smoothness", 1f);           // multiplies the map's smoothness
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            if (tokens[2] == "_mask") {                     // a MetallicSmoothness map has metallic in G, not AO
                material.SetTexture("_OcclusionMap", mask); // reads G = AO
                material.EnableKeyword("_OCCLUSIONMAP");
            }
        }

        int namer = paths[0] != null ? 0 : paths[2] != null ? 2 : 1;
        string outputPath = tokens[namer] != null ? P.GetOutputPath(paths[namer], tokens[namer], "") : paths[namer];
        outputPath = AssetDatabase.GenerateUniqueAssetPath(Path.ChangeExtension(outputPath, ".mat"));
        AssetDatabase.CreateAsset(material, outputPath);

        Selection.activeObject = material;
        EditorGUIUtility.PingObject(material);
    }
}
}
