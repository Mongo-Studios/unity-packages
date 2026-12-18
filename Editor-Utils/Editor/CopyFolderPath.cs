using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Utils.EditorUtils {
// Project window context menu: copies the selected folder's path (or the containing folder of a selected asset,
// or the folder currently open in the right pane) to the clipboard, project-relative or absolute.
public static class CopyFolderPath {

    [MenuItem("Assets/Copy Folder Path (Absolute)", false, 2100)]
    private static void CopyAbsolute() => Copy(Path.GetFullPath(FileUtil.GetPhysicalPath(GetFolderPath())));
    
    [MenuItem("Assets/Copy Folder Path (Relative)", false, 2101)]
    private static void CopyRelative() => Copy(GetFolderPath());


    private static string GetFolderPath() {
        string path = AssetDatabase.GetAssetPath(Selection.activeObject);
        if (string.IsNullOrEmpty(path)) {
            // Right-click on empty space: fall back to the folder shown in the Project window (internal API).
            var method = typeof(ProjectWindowUtil).GetMethod("GetActiveFolderPath", BindingFlags.Static | BindingFlags.NonPublic);
            return method?.Invoke(null, null) as string ?? "Assets";
        }
        return AssetDatabase.IsValidFolder(path) ? path : Path.GetDirectoryName(path).Replace('\\', '/');
    }

    private static void Copy(string path) {
        EditorGUIUtility.systemCopyBuffer = path;
        Debug.Log($"Copied: {path}");
    }
}
}
