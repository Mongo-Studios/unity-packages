using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Utils.TexturePacking {
public static class MetallicSmoothnessPacker {

    private const string k_menuPath = "Assets/Pack Metallic Smoothness";
    private const string k_title = "Pack Metallic Smoothness";

    [MenuItem(k_menuPath, true)]
    private static bool Validate() {
        int count = Selection.objects.Length;
        return (count == 1 || count == 2) && Selection.objects.All(o => o is Texture2D);
    }

    [MenuItem(k_menuPath, false, 2000)]
    private static void Pack() {
        string metallicPath = null;
        string smoothnessPath;
        if (Selection.objects.Length == 1) {
            smoothnessPath = AssetDatabase.GetAssetPath(Selection.objects[0]);
            if (Contains(Path.GetFileName(smoothnessPath), "_metal")) {
                Fail("Select a smoothness/roughness texture, or both a metallic and a smoothness/roughness texture.");
                return;
            }
        } else {
            string pathA = AssetDatabase.GetAssetPath(Selection.objects[0]);
            string pathB = AssetDatabase.GetAssetPath(Selection.objects[1]);

            bool aIsMetal = Contains(Path.GetFileName(pathA), "_metal");
            bool bIsMetal = Contains(Path.GetFileName(pathB), "_metal");
            if (aIsMetal == bIsMetal) {
                Fail("Exactly one of the two textures must have \"Metal\" in its name.");
                return;
            }

            metallicPath = aIsMetal ? pathA : pathB;
            smoothnessPath = aIsMetal ? pathB : pathA;
        }
        bool isRoughness = Contains(Path.GetFileName(smoothnessPath), "_rough");

        Texture2D metallic = metallicPath != null ? Load(metallicPath) : null;
        Texture2D smoothness = Load(smoothnessPath);
        try {
            if (smoothness == null || (metallicPath != null && metallic == null)) {
                Fail("Only PNG and JPG source files are supported.");
                return;
            }
            if (metallic != null && (metallic.width != smoothness.width || metallic.height != smoothness.height)) {
                Fail($"Sizes differ: {metallic.width}x{metallic.height} vs {smoothness.width}x{smoothness.height}.");
                return;
            }

            Color32[] metallicPixels = metallic != null ? metallic.GetPixels32() : null;
            Color32[] smoothnessPixels = smoothness.GetPixels32();
            var packedPixels = new Color32[smoothnessPixels.Length];
            for (int i = 0; i < packedPixels.Length; i++) {
                byte m = metallicPixels != null ? metallicPixels[i].r : (byte)0;
                byte s = smoothnessPixels[i].r;
                packedPixels[i] = new Color32(m, m, m, isRoughness ? (byte)(255 - s) : s);
            }

            var packed = new Texture2D(smoothness.width, smoothness.height, TextureFormat.RGBA32, false, true);
            packed.SetPixels32(packedPixels);
            string outputPath = metallicPath != null
                ? GetOutputPath(metallicPath, "_metal")
                : GetOutputPath(smoothnessPath, isRoughness ? "_rough" : "_smooth");
            File.WriteAllBytes(outputPath, packed.EncodeToPNG());
            Object.DestroyImmediate(packed);

            AssetDatabase.ImportAsset(outputPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(outputPath);
            importer.sRGBTexture = false;
            importer.alphaIsTransparency = false;
            importer.SaveAndReimport();

            Object result = AssetDatabase.LoadAssetAtPath<Texture2D>(outputPath);
            Selection.activeObject = result;
            EditorGUIUtility.PingObject(result);
        } finally {
            if (metallic != null) Object.DestroyImmediate(metallic);
            if (smoothness != null) Object.DestroyImmediate(smoothness);
        }
    }

    internal static Texture2D Load(string assetPath) {
        string extension = Path.GetExtension(assetPath).ToLowerInvariant();
        if (extension != ".png" && extension != ".jpg" && extension != ".jpeg") return null;

        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
        texture.LoadImage(File.ReadAllBytes(assetPath));
        return texture;
    }

    internal static string GetOutputPath(string sourcePath, string token, string suffix = "_MetallicSmoothness") {
        string name = Path.GetFileNameWithoutExtension(sourcePath);
        int tokenIndex = name.IndexOf(token, StringComparison.OrdinalIgnoreCase);
        string prefix = (tokenIndex < 0 ? name : name.Substring(0, tokenIndex)).TrimEnd('_', '-', ' ', '.');
        if (prefix.Length == 0) {
            prefix = "Packed";
        }
        string directory = Path.GetDirectoryName(sourcePath).Replace('\\', '/');
        return $"{directory}/{prefix}{suffix}.png";
    }

    internal static bool Contains(string text, string value) {
        return text.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    internal static void Fail(string message, string title = k_title) {
        EditorUtility.DisplayDialog(title, message, "OK");
    }
}
}
