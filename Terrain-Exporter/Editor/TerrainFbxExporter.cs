using UnityEditor;
using UnityEditor.Formats.Fbx.Exporter;
using UnityEngine;
using UnityEngine.Rendering;

namespace Utils.TerrainExport {
// Exports a terrain heightmap (or part of it) as an FBX mesh at the terrain's world position and size.
public class TerrainFbxExporter : ScriptableWizard {

    private const string k_title = "Export Terrain to FBX";
    private const string k_goMenuPath = "GameObject/Export Terrain to FBX...";
    private const string k_assetMenuPath = "Assets/Export Terrain to FBX...";

    [Tooltip("Use every Nth heightmap sample. 1 = full resolution.")]
    public int step = 1;
    [Tooltip("Area to export in terrain-local meters: X, Z (as Y), width, length (as H).")]
    public Rect region;

    private TerrainData m_data;
    private Vector3 m_position;
    private string m_name;

    [MenuItem(k_goMenuPath, true)]
    private static bool ValidateGameObject() {
        return Selection.activeGameObject != null && Selection.activeGameObject.GetComponent<Terrain>() != null;
    }

    [MenuItem(k_goMenuPath, false, 49)]
    private static void ExportGameObject(MenuCommand command) {
        // The hierarchy context menu calls this once per selected object.
        if (command.context != null && command.context != Selection.activeGameObject) return;
        var terrain = Selection.activeGameObject.GetComponent<Terrain>();
        Open(terrain.terrainData, terrain.GetPosition(), terrain.name);
    }

    [MenuItem(k_assetMenuPath, true)]
    private static bool ValidateAsset() {
        return Selection.activeObject is TerrainData;
    }

    [MenuItem(k_assetMenuPath, false, 2002)]
    private static void ExportAsset() {
        var data = (TerrainData)Selection.activeObject;
        Open(data, Vector3.zero, data.name);
    }

    private static void Open(TerrainData data, Vector3 position, string name) {
        if (data == null) {
            EditorUtility.DisplayDialog(k_title, "The terrain has no TerrainData.", "OK");
            return;
        }
        var wizard = DisplayWizard<TerrainFbxExporter>(k_title, "Export");
        wizard.m_data = data;
        wizard.m_position = position;
        wizard.m_name = name;
        wizard.region = new Rect(0, 0, data.size.x, data.size.z);
        wizard.OnWizardUpdate();
    }

    private void OnWizardUpdate() {
        isValid = m_data != null && step >= 1 && region.width > 0 && region.height > 0;
        if (m_data == null) return;
        Vector3 size = m_data.size;
        int res = m_data.heightmapResolution;
        helpString = $"Terrain {size.x} x {size.z} m, height {size.y} m, heightmap {res} x {res}.\n"
            + $"Exports about {Mathf.CeilToInt(region.width / size.x * (res - 1) / step) + 1} x "
            + $"{Mathf.CeilToInt(region.height / size.z * (res - 1) / step) + 1} vertices.";
    }

    private void OnWizardCreate() {
        if (m_data == null) return;
        string path = EditorUtility.SaveFilePanel(k_title, "", m_name + ".fbx", "fbx");
        if (string.IsNullOrEmpty(path)) return;

        int res = m_data.heightmapResolution;
        var cell = new Vector3(m_data.size.x / (res - 1), m_data.size.y, m_data.size.z / (res - 1));
        int x0 = Mathf.Clamp(Mathf.FloorToInt(region.xMin / cell.x), 0, res - 1);
        int z0 = Mathf.Clamp(Mathf.FloorToInt(region.yMin / cell.z), 0, res - 1);
        int x1 = Mathf.Clamp(Mathf.CeilToInt(region.xMax / cell.x), 0, res - 1);
        int z1 = Mathf.Clamp(Mathf.CeilToInt(region.yMax / cell.z), 0, res - 1);
        if (x1 <= x0 || z1 <= z0) {
            EditorUtility.DisplayDialog(k_title, "The region does not overlap the terrain.", "OK");
            return;
        }
        // Last row/column is clamped to x1/z1 so the region edge is always included.
        int w = (x1 - x0 + step - 1) / step + 1;
        int h = (z1 - z0 + step - 1) / step + 1;

        float[,] heights = m_data.GetHeights(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
        bool[,] solid = m_data.GetHoles(0, 0, m_data.holesResolution, m_data.holesResolution);

        var vertices = new Vector3[w * h];
        var normals = new Vector3[w * h];
        var uvs = new Vector2[w * h];
        for (int j = 0; j < h; j++) {
            int z = Mathf.Min(z0 + j * step, z1);
            for (int i = 0; i < w; i++) {
                int x = Mathf.Min(x0 + i * step, x1);
                var uv = new Vector2((float)x / (res - 1), (float)z / (res - 1));
                int k = j * w + i;
                vertices[k] = new Vector3(x * cell.x, heights[z - z0, x - x0] * cell.y, z * cell.z);
                normals[k] = m_data.GetInterpolatedNormal(uv.x, uv.y);
                uvs[k] = uv;
            }
        }

        var triangles = new System.Collections.Generic.List<int>((w - 1) * (h - 1) * 6);
        for (int j = 0; j < h - 1; j++) {
            for (int i = 0; i < w - 1; i++) {
                // ponytail: with step > 1 only the first heightmap cell of each quad decides the hole.
                if (!solid[Mathf.Min(z0 + j * step, z1 - 1), Mathf.Min(x0 + i * step, x1 - 1)]) continue;
                int a = j * w + i, b = a + 1, c = a + w, d = c + 1;
                triangles.AddRange(new[] { a, c, d, a, d, b });
            }
        }

        var mesh = new Mesh {
            name = m_name,
            indexFormat = vertices.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16,
            vertices = vertices,
            normals = normals,
            uv = uvs,
        };
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();

        var go = new GameObject(m_name) { hideFlags = HideFlags.HideAndDontSave };
        try {
            go.transform.position = m_position;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            if (ModelExporter.ExportObject(path, go) == null) {
                EditorUtility.DisplayDialog(k_title, "FBX export failed, see the console.", "OK");
                return;
            }
            EditorUtility.RevealInFinder(path);
        } finally {
            DestroyImmediate(go);
            DestroyImmediate(mesh);
        }
    }
}
}
