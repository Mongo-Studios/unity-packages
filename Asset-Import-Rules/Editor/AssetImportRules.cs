using System;
using System.IO;
using System.Linq;
using UnityEditor;

namespace Utils.AssetImportRules {
// Applies docs/ASSET_RULES.md (from the studio-docs repo) to new audio and textures. Only runs when the file has no .meta yet, so existing
// assets and settings changed by hand are never touched. Keep the names below in sync with that file.
public class AssetImportRules : AssetPostprocessor {

    private static readonly string[] s_ignoredFolders = { "Plugins", "ThirdParty" };
    private static readonly string[] s_colorSuffixes = { "_BaseColor", "_Color", "_Emission" };
    private static readonly string[] s_dataSuffixes = {
        "_Metallic", "_Smoothness", "_Roughness", "_AO", "_Height", "_Detail", "_MetallicSmoothness", "_MaskMap",
    };
    // Written by Unity's light baking, not by us.
    private static readonly string[] s_bakedPrefixes = { "Lightmap-", "ReflectionProbe-" };

    private string FileName => Path.GetFileNameWithoutExtension(assetPath);

    private void OnPreprocessAudio() {
        if (!ShouldProcess()) return;

        bool music = IsInFolder("Music");
        bool ambience = IsInFolder("Ambience");
        if (!music && !ambience) ((AudioImporter)assetImporter).forceToMono = true;

        string[] suffixes = music ? new[] { "_Music" } : ambience ? new[] { "_Amb" } : new[] { "_SFX", "_VO" };
        if (!HasSuffix(suffixes)) Warn(suffixes);
    }

    private void OnPreprocessTexture() {
        if (!ShouldProcess() || s_bakedPrefixes.Any(p => FileName.StartsWith(p, StringComparison.Ordinal))) return;

        var importer = (TextureImporter)assetImporter;
        if (HasSuffix("_Normal")) {
            importer.textureType = TextureImporterType.NormalMap;
        } else if (HasSuffix(s_colorSuffixes) || HasSuffix(s_dataSuffixes)) {
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = HasSuffix(s_colorSuffixes);
        } else if (HasSuffix("_UI")) {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = false;
        } else {
            Warn(s_colorSuffixes.Append("_Normal").Concat(s_dataSuffixes).Append("_UI").ToArray());
        }
    }

    private bool ShouldProcess() =>
        assetImporter.importSettingsMissing && assetPath.StartsWith("Assets/", StringComparison.Ordinal) && !s_ignoredFolders.Any(IsInFolder);

    private bool IsInFolder(string folder) =>
        assetPath.Split('/').SkipLast(1).Contains(folder, StringComparer.OrdinalIgnoreCase);

    private bool HasSuffix(params string[] suffixes) =>
        suffixes.Any(s => FileName.EndsWith(s, StringComparison.Ordinal));

    private void Warn(string[] suffixes) =>
        context.LogImportWarning($"\"{assetPath}\" should end with {string.Join(", ", suffixes)}. See docs/ASSET_RULES.md.");
}
}
