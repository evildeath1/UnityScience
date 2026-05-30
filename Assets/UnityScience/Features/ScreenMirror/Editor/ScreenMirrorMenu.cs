using UnityEditor;
using UnityEngine;

/// <summary>
/// ScreenMirror 编辑器辅助：一键创建带 UnityScience/ScreenMirror 材质 + ScreenMirrorSurface 组件的镜面物体。
/// 菜单：Tools > UnityScience > Screen Mirror > Create Mirror Quad
/// </summary>
public static class ScreenMirrorMenu
{
    private const string MaterialDir = "Assets/UnityScience/Demos/Configs";

    [MenuItem("Tools/UnityScience/Screen Mirror/Create Mirror Quad")]
    public static void CreateMirrorQuad()
    {
        var shader = Shader.Find("UnityScience/ScreenMirror");
        if (shader == null)
        {
            EditorUtility.DisplayDialog("缺少 Shader",
                "找不到 Shader \"UnityScience/ScreenMirror\"，请确认 ScreenMirror Feature 已导入。", "好的");
            return;
        }

        var mat = GetOrCreateMaterial(shader);

        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "ScreenMirror";
        go.GetComponent<Renderer>().sharedMaterial = mat;
        go.AddComponent<ScreenMirrorSurface>();

        Selection.activeGameObject = go;
        Undo.RegisterCreatedObjectUndo(go, "Create Screen Mirror Quad");

        EditorUtility.DisplayDialog("提示",
            "已创建镜面 Quad。\n\n请确认 URP 的 UniversalRendererData 上已 Add Renderer Feature → ScreenMirrorRendererFeature，否则镜面不会显示。",
            "好的");
    }

    private static Material GetOrCreateMaterial(Shader shader)
    {
        if (!AssetDatabase.IsValidFolder(MaterialDir))
        {
            System.IO.Directory.CreateDirectory(MaterialDir);
            AssetDatabase.Refresh();   // 让 AssetDatabase 感知到新建文件夹，否则 CreateAsset 会失败
        }
        string path = $"{MaterialDir}/ScreenMirror.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;
        var mat = new Material(shader) { name = "ScreenMirror" };
        AssetDatabase.CreateAsset(mat, path);
        AssetDatabase.SaveAssets();
        return mat;
    }
}
