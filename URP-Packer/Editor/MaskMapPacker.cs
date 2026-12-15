using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using P = Utils.TexturePacking.MetallicSmoothnessPacker;

namespace Utils.TexturePacking {
// Packs into the HDRP / URP Terrain mask map layout: R = metallic, G = AO, B = detail mask, A = smoothness.
public static class MaskMapPacker {

    private const string k_menuPath = "Assets/Pack Mask Map";
    private const string k_title = "Pack Mask Map";

    // Per channel: name tokens and the value used when no texture is given.
    private static readonly string[][] s_tokens = {
        new[] { "_metal" },
        new[] { "_ao", "_occlusion" },
        new[] { "_detail", "_mask" },
        new[] { "_smooth", "_rough" },
    };
    private static readonly byte[] s_defaults = { 0, 255, 255, 128 };

    [MenuItem(k_menuPath, true)]
    private static bool Validate() {
        int count = Selection.objects.Length;
        return count >= 1 && count <= 4 && Selection.objects.All(o => o is Texture2D);
    }

    [MenuItem(k_menuPath, false, 2001)]
    private static void Pack() {
        var paths = new string[4];
        string prefixPath = null, prefixToken = null;
        foreach (Object o in Selection.objects) {
            string path = AssetDatabase.GetAssetPath(o);
            string file = Path.GetFileName(path);
            var match = s_tokens
                .SelectMany((tokens, c) => tokens.Select(t => (channel: c, token: t, pos: P.LastIndex(file, t))))
                .OrderByDescending(m => m.pos).First();
            if (match.pos < 0) {
                P.Fail($"\"{file}\" must contain one of: _metal, _ao/_occlusion, _detail/_mask, _smooth/_rough.", k_title);
                return;
            }
            int channel = match.channel;
            if (paths[channel] != null) {
                P.Fail($"\"{file}\" and \"{Path.GetFileName(paths[channel])}\" map to the same channel.", k_title);
                return;
            }
            paths[channel] = path;
            if (prefixPath == null) {
                prefixPath = path;
                prefixToken = match.token;
            }
        }
        bool isRoughness = paths[3] != null && P.IsRoughness(paths[3]);

        var textures = new Texture2D[4];
        try {
            for (int c = 0; c < 4; c++) {
                if (paths[c] == null) continue;
                textures[c] = P.Load(paths[c]);
                if (textures[c] == null) {
                    P.Fail("Only PNG and JPG source files are supported.", k_title);
                    return;
                }
            }
            Texture2D first = textures.First(t => t != null);
            if (textures.Any(t => t != null && (t.width != first.width || t.height != first.height))) {
                P.Fail("All textures must have the same size.", k_title);
                return;
            }

            Color32[][] pixels = textures.Select(t => t != null ? t.GetPixels32() : null).ToArray();
            var packed = new Color32[first.width * first.height];
            var v = new byte[4];
            for (int i = 0; i < packed.Length; i++) {
                for (int c = 0; c < 4; c++) {
                    v[c] = pixels[c] != null ? pixels[c][i].r : s_defaults[c];
                }
                if (isRoughness) v[3] = (byte)(255 - v[3]);
                packed[i] = new Color32(v[0], v[1], v[2], v[3]);
            }

            var output = new Texture2D(first.width, first.height, TextureFormat.RGBA32, false, true);
            output.SetPixels32(packed);
            string outputPath = P.GetOutputPath(prefixPath, prefixToken, "_MaskMap");
            File.WriteAllBytes(outputPath, output.EncodeToPNG());
            Object.DestroyImmediate(output);

            AssetDatabase.ImportAsset(outputPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(outputPath);
            importer.sRGBTexture = false;
            importer.alphaIsTransparency = false;
            importer.SaveAndReimport();

            Object result = AssetDatabase.LoadAssetAtPath<Texture2D>(outputPath);
            Selection.activeObject = result;
            EditorGUIUtility.PingObject(result);
        } finally {
            foreach (Texture2D t in textures) {
                if (t != null) Object.DestroyImmediate(t);
            }
        }
    }
}
}
